"""Linux lifecycle smoke test with a fake Docker CLI and a loopback API."""
import http.server
import json
import os
from pathlib import Path
import shutil
import socket
import subprocess
import tempfile
import threading
import time
import unittest


class NoJobs(http.server.BaseHTTPRequestHandler):
    def do_POST(self):
        self.send_response(204)
        self.end_headers()

    def log_message(self, *_):
        pass


@unittest.skipUnless(os.name == "posix" and os.environ.get("FACTORY_LOCAL_TEST_CLIENT"), "requires a built Linux client")
class SupervisorTest(unittest.TestCase):
    def test_install_start_stop_and_preserve_config(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            bundle = root / "bundle"
            (bundle / "stack").mkdir(parents=True)
            shutil.copytree(os.environ["FACTORY_LOCAL_TEST_CLIENT"], bundle / "client")
            (bundle / "bundle-version.txt").write_text("1.0.test")
            (bundle / "stack" / "compose.yaml").write_text("services: {}\n")
            server = http.server.ThreadingHTTPServer(("127.0.0.1", 0), NoJobs)
            thread = threading.Thread(target=server.serve_forever, daemon=True)
            thread.start()
            port = server.server_address[1]
            template = (Path(__file__).resolve().parents[2] / ".env.example").read_text()
            (bundle / "stack" / ".env.example").write_text(template.replace("API_PORT=8080", f"API_PORT={port}"))
            fake = root / "docker"
            fake.write_text('#!/bin/sh\nprintf "%s\\n" "$*" >> "$FACTORY_DOCKER_CALLS"\nexit 0\n')
            fake.chmod(0o755)
            home = root / "home"
            env = dict(os.environ, FACTORY_LOCAL_HOME=str(home), FACTORY_LOCAL_BUNDLE=str(bundle),
                       XDG_CONFIG_HOME=str(root / "config"), FACTORY_DOCKER_CALLS=str(root / "calls"),
                       PATH=str(root) + os.pathsep + os.environ["PATH"])
            exe = bundle / "client" / "Factory.Local"
            installed = home / "releases" / "1.0.test" / "client" / "Factory.Local"

            def run(binary, *args):
                return subprocess.run([str(binary), *args], env=env, stdout=subprocess.DEVNULL,
                                      stderr=subprocess.DEVNULL, timeout=60, check=True)

            try:
                run(exe, "install", "--no-autostart")
                deadline = time.monotonic() + 30
                log = home / "state" / "supervisor.log"
                while time.monotonic() < deadline:
                    if log.exists() and "Compose is ready." in log.read_text():
                        break
                    time.sleep(.2)
                else:
                    self.fail("Supervisor did not start: " + (log.read_text() if log.exists() else "no log"))
                config = home / "state" / ".env"
                original = config.read_text()
                self.assertIn("FACTORY_ADMIN_TOKEN=", original)
                run(installed, "stop")
                self.assertEqual(config.read_text(), original)
                self.assertIn("down", (root / "calls").read_text())
                run(installed, "uninstall")
                self.assertFalse((home / "current").exists())
            finally:
                server.shutdown()
                server.server_close()
                thread.join()


if __name__ == "__main__":
    unittest.main()
