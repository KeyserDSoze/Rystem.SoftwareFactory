"""Read-only Software Factory CLI. Credentials are read from the environment."""
import argparse
import json
import os
from urllib.parse import urlparse
from urllib.request import HTTPRedirectHandler, Request, build_opener


class NoRedirect(HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        raise ValueError("Redirects are disabled.")


def endpoint(value):
    url = urlparse(value)
    if (not url.hostname or url.username or url.password or url.query or url.fragment or
            not (url.scheme == "https" or (url.scheme == "http" and url.hostname in ("localhost", "127.0.0.1", "::1")))):
        raise ValueError("Use HTTPS or loopback HTTP.")
    return value.rstrip("/")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--url", default=os.environ.get("FACTORY_URL", "http://127.0.0.1:8080"))
    sub = parser.add_subparsers(dest="command", required=True)
    sub.add_parser("projects")
    sub.add_parser("suites")
    for command in ("project", "jobs", "plan", "context"):
        p = sub.add_parser(command)
        p.add_argument("id")
    args = parser.parse_args()
    from uuid import UUID
    path = "/" + args.command
    if args.command in ("projects", "suites"):
        pass
    else:
        project = str(UUID(args.id))
        suffix = {"project": "", "jobs": "/jobs", "plan": "/feature-plan", "context": "/context"}[args.command]
        path = "/projects/" + project + suffix
    token = os.environ.get("FACTORY_ADMIN_TOKEN")
    if not token:
        parser.error("Set FACTORY_ADMIN_TOKEN.")
    request = Request(endpoint(args.url) + "/api" + path, headers={"Authorization": "Bearer " + token})
    with build_opener(NoRedirect()).open(request, timeout=60) as response:
        print(json.dumps(json.load(response), indent=2, ensure_ascii=False))


if __name__ == "__main__":
    main()
