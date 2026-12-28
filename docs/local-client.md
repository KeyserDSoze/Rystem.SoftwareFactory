# Software Factory Local

The local client installs a per-user supervisor and starts the existing Docker
Compose stack on loopback. It also processes .NET and React verification jobs
inside the same restricted Docker containers used by the Linux worker.
Native iOS, Android, Unreal and Blender jobs require the separate native worker
in [native-worker.md](native-worker.md). The supervisor does not install SDKs
or execute generated code directly on the host.

[Installation bootstrap](bootstrap.md) can install missing Docker prerequisites with platform-specific scripts.

## Install

1. Install Docker with Compose and start its engine. Ensure your user can run
   `docker info` and `docker compose version`. On macOS and Windows the
   container engine must support Linux containers.
2. Open the [installation portal](https://keyserdsoze.github.io/Rystem.SoftwareFactory/install.html).
   Select your OS and CPU architecture if detection is incorrect. Download the
   matching ZIP from the repository release and verify it against SHA256SUMS.
3. Extract the archive. On Linux and macOS run `./install.sh`. On Windows run
   `.\client\Factory.Local.exe install` in PowerShell from the extracted folder.
   Add `--allow-pages` to allow the GitHub Pages origin to call the local API.
4. The client copies the bundle into the user data directory, creates private
   credentials, registers login startup and starts Compose. The first run builds
   images and can take several minutes. Use the installed executable with
   `status` to find the workspace URL and log path. Run `open` to open the
   workspace with a one-time URL fragment carrying the local token. The
   workspace removes the fragment immediately and keeps the token in the
   browser session.

The downloaded archives are currently unsigned. On macOS, Gatekeeper may
require an explicit user decision. Only install releases from the project and
verify the checksum. SHA-256 checksums from the same release do not authenticate
the publisher. Do not bypass operating system security controls.

## Commands

| Command | Behavior |
| --- | --- |
| `install` | Install or switch to the bundle version and enable login startup |
| `install --no-autostart` | Install without login startup |
| `install --allow-pages` | Allow the specific GitHub Pages origin through API CORS |
| `start` | Start the supervisor |
| `status` | Show supervisor state, workspace URL and log location |
| `open` | Open the local workspace with the local session token |
| `config` | Print the private environment file path |
| `stop` | Stop the supervisor and Compose services, retaining the database volume |
| `uninstall` | Remove login startup and stop services, retaining configuration, files and the database volume |

The installed client is under the user data directory in `releases/<version>/client`.
On Windows this is Local AppData/SoftwareFactory, on macOS it is
~/Library/Application Support/SoftwareFactory, and on Linux it is
`$XDG_DATA_HOME/software-factory` or `~/.local/share/software-factory`.
Use the full path to run commands. After uninstall, remove retained files and
the `software-factory-local` Docker volume only if you intend to delete data.
Back up the database before deleting the volume.

## Startup and updates

Windows uses the current user's Run registry key. macOS uses a per-user
LaunchAgent. Linux uses a systemd user service where available, with desktop
autostart as a fallback. These start at login. Docker must be available to that
user. The supervisor retries while the engine starts and writes a local log.
System-wide boot services and installing Docker require separate administration.

Install a newer verified bundle to switch versions. The existing environment
file and named database volume are preserved. Older bundles remain available
for recovery. There is no unattended download or signature-based update
mechanism. Reinstall an older bundle only after checking database compatibility
and taking a backup.

## Network and security

The local web and API ports bind to 127.0.0.1. Change host ports in the file
printed by `config` and restart the client. API authentication uses distinct
administrator and runner tokens. Never share the environment file or a
handoff URL. The Pages origin is disabled by default. When enabled, a browser
may ask for local network permission. Enter the loopback API URL and admin
token in Pages connection settings. The Pages site is public and hosts no API.
For remote access, configure Cloudflare Access and a tunnel separately.

Docker access can grant substantial control over the host. Run this supervisor
only on a trusted machine. Generated code is verified in restricted containers
without network access or the Docker socket. Containers share the host kernel,
so use dedicated workers for untrusted workloads. The AI router still requires
configured providers and credentials. Local LLM support is not included.
