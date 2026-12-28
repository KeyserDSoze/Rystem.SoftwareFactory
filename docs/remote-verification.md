# Remote verification

## Connection and trust

The API queues a revision when verification is requested or autopilot reaches
the red or green stage. A registered PC makes outbound HTTPS requests. No
inbound port is required on the PC.

1. In Settings, register a PC with its installed capabilities. Copy the token
   immediately. It is shown once and only its hash is stored by Factory.
2. The worker posts to `/api/worker/jobs/claim`. The API returns a lease only
   when the PC supports all project platforms.
3. The worker downloads `/api/worker/jobs/{id}/archive?lease=...`. The response
   includes `X-Factory-Sha256`. The worker checks the digest and size before
   running the ZIP.
4. Managed tests run in a Docker container without network access, with a
   read-only root, dropped capabilities, resource limits and a read-only
   archive mount. Native tests use disposable Tart VMs and pinned SSH keys.
5. The PC posts the results to `/api/worker/jobs/{id}/complete`. The API checks
   the worker, lease, project revision and digest. Quality shows the summary,
   individual checks, platform and flow mappings. Reports contain at most
   1,000 checks. Missing flow mappings are shown explicitly.

The token authorizes verification, not project editing. Revoking a PC blocks
subsequent requests. A worker is trusted to report honestly. A checksum
protects package integrity in transit and does not attest to the host or test
execution. Use dedicated hosts for untrusted code. Docker containers share the
host kernel. Do not mount credentials or the Docker socket into generated
workloads.

## Install a managed PC

Download the matching release ZIP and verify its SHA256SUMS. Docker with Compose
and a working Docker daemon are required. To prepare Docker using the bundled
bootstrap, run `install.ps1 -PrerequisitesOnly` on Windows or
`./install.sh --prerequisites-only` on macOS and Linux. Follow the platform's
administrator and restart prompts. The bundle contains a self-contained
client and the trusted runner build context. The first run builds the runner
image and downloads its dependencies. Generated projects execute offline using
the cached dependencies in that image. Additional dependencies require an
updated trusted image.

On Windows, extract the ZIP, open PowerShell in its directory and set the
connection for the current process.

```powershell
$env:FACTORY_WORKER_URL = 'https://factory.example.com'
$secret = Read-Host 'Worker token' -AsSecureString
$env:FACTORY_WORKER_TOKEN = [System.Net.NetworkCredential]::new('', $secret).Password
.\client\Factory.Local.exe worker-install
Remove-Item Env:FACTORY_WORKER_TOKEN
```

On macOS or Linux, extract the ZIP and run

```sh
export FACTORY_WORKER_URL=https://factory.example.com
read -r -s FACTORY_WORKER_TOKEN
export FACTORY_WORKER_TOKEN
./client/Factory.Local worker-install
unset FACTORY_WORKER_TOKEN
```

Use a shell supporting `read -s` for the hidden prompt. The installer stores
the credential in the per-user Factory data directory and registers login
startup. On Unix the configuration is restricted to the user. On Windows it
inherits the user's application-data permissions. Protect the account and
backup location. The worker starts at login, after Docker is available.
Use `worker` with the same environment variables for a foreground run.
Use `worker-uninstall` to remove startup and the stored credential. Stop
manually launched processes with Ctrl+C. Revoke the credential in Factory
when retiring the PC.

HTTPS is required for remote hosts. Loopback HTTP is allowed for development.
The explicit `--allow-insecure-http` option permits remote HTTP for isolated
testing and exposes both credentials and code to network observers. Never use
it over an untrusted network. A Cloudflare Tunnel can publish the API via HTTPS.
Configure the tunnel, access policy and firewall on the host. A Pages site is
static and cannot run the API or worker.

## Native workers

Use the [native worker guide](native-worker.md) for Tart, Xcode, Android,
Unreal and Blender. Set `FACTORY_WORKER_URL` and `FACTORY_WORKER_TOKEN` to
use a registered worker with `scripts/native_runner.py`. The configuration
must include every selected platform. The managed client handles .NET and React
only.

## Platform selection

The API sends the selected platforms with each claimed job, using the
project revision rather than the archive's editable metadata. Both managed and
native workers use this selection. Upgrade the API and workers together.
Older API versions omit the field, so newer workers fall back to the archive
for compatibility. Registered workers also submit structured test evidence
that the API checks against the project platforms and archive checksum.

## Recovery

Check the worker's local state logs and Docker availability. A lost lease
expires after five hours. Infrastructure failures do not count as expected
failing tests. Requeue a verification after fixing the host. The legacy shared
runner token remains available for existing installations and should be
rotated or disabled when migrating to registered workers.
