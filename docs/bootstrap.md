# Installation bootstrap

The [installation portal](https://keyserdsoze.github.io/Rystem.SoftwareFactory/install.html)
offers standalone PowerShell and shell scripts. Download and review the script
before running it. The same scripts are included in each client archive.

## Windows

Run ` .\install.ps1 ` from PowerShell in the downloaded script's directory.
The script checks Docker and Compose. If needed, it uses Windows Package Manager
to install Docker Desktop and offers to install or update WSL. Windows may
request administrator approval or a restart. Rerun after restarting. Docker
Desktop may require accepting its terms in the application. Windows App
Installer and hardware virtualization must be available.

## macOS and Linux

Run `sh ./install.sh` from the directory containing the script. It detects the
processor architecture and downloads the matching client release when no
bundled client is present.

On macOS the script downloads Docker Desktop from Docker's official download
service, verifies the application signature, and invokes Docker's installer
with administrator approval. Review the vendor terms on first launch.

On Ubuntu, Debian and Fedora it can install Docker Engine and Compose from the
official Docker repository. Existing package conflicts are not removed
automatically. Other distributions need a separately installed Docker engine
and Compose. For a rootful Linux engine, access to the Docker socket is often
restricted. The optional `--docker-group` adds the current user to the Docker
group after confirmation. This grants root-equivalent access. Log out and back
in before rerunning. Rootless Docker can be configured independently.

Run as the intended user, without sudo. The script requests sudo only for
system changes. It never silently accepts Docker Desktop terms.

## Options

| Shell | PowerShell | Effect |
| --- | --- | --- |
| `--prerequisites-only` | `-PrerequisitesOnly` | Prepare Docker and Compose without installing the client |
| `--yes` | `-Yes` | Approve the script's described changes without its own prompts |
| `--no-autostart` | `-NoAutostart` | Do not register login startup |
| `--allow-pages` | `-AllowPages` | Allow the GitHub Pages origin to connect to the local API |
| `--docker-group` | — | Grant Linux Docker group access, requiring a new login |

Administrator prompts, package-manager agreements and vendor license prompts
remain under the operating system and vendor's control. The scripts download
the client from the project's release and check its SHA-256 against the
release's SHA256SUMS. A checksum from the same release detects corruption and
does not authenticate an unsigned client.

## Scope

The client includes its .NET runtime. Docker builds the API and frontend and
runs PostgreSQL and the managed verification environment. Native SDKs such as
Xcode, Unreal and Blender, optional Kubernetes and Cloudflare, and AI provider
credentials are configured separately. See [local-client.md](local-client.md)
and [native-worker.md](native-worker.md).

Official installation references are available from
[Docker Desktop for Windows](https://docs.docker.com/desktop/setup/install/windows-install/),
[Docker Desktop for Mac](https://docs.docker.com/desktop/setup/install/mac-install/),
[Ubuntu](https://docs.docker.com/engine/install/ubuntu/),
[Debian](https://docs.docker.com/engine/install/debian/) and
[Fedora](https://docs.docker.com/engine/install/fedora/).
