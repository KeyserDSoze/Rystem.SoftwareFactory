#!/bin/sh
# Software Factory bootstrap for macOS and Linux. Run as the intended user.
set -eu
yes=0
only=0
autostart=1
pages=0
docker_group=0
for arg in "$@"; do
  case "$arg" in
    --yes) yes=1 ;;
    --prerequisites-only) only=1 ;;
    --no-autostart) autostart=0 ;;
    --allow-pages) pages=1 ;;
    --docker-group) docker_group=1 ;;
    --help|-h)
      echo 'Usage: ./install.sh [--yes] [--prerequisites-only] [--no-autostart] [--allow-pages] [--docker-group]'
      exit 0 ;;
    *) echo "Unknown option: $arg" >&2; exit 2 ;;
  esac
done
say() { printf '%s\n' "$*"; }
die() { printf 'Software Factory: %s\n' "$*" >&2; exit 1; }
confirm() {
  [ "$yes" -eq 1 ] && return 0
  [ -r /dev/tty ] || die 'Confirmation needs a terminal. Use --yes to authorize the described system changes.'
  printf '%s [y/N] ' "$1" > /dev/tty
  IFS= read -r answer < /dev/tty || die 'Confirmation cancelled.'
  case "$answer" in y|Y|yes|YES) return 0 ;; *) die 'Cancelled by user.' ;; esac
}
as_root() {
  if [ "$(id -u)" = 0 ]; then "$@"
  else
    command -v sudo >/dev/null 2>&1 || die 'sudo is required for system changes.'
    sudo "$@"
  fi
}
os=$(uname -s)
case "$os" in Linux|Darwin) ;; *) die 'Use install.ps1 on Windows.' ;; esac
if [ "$(id -u)" = 0 ] && [ "$only" -ne 1 ]; then
  die 'Run as the intended user without sudo. The script requests sudo only when needed.'
fi
case "$(uname -m)" in
  x86_64|amd64) arch=x64 ;;
  arm64|aarch64) arch=arm64 ;;
  *) die 'Only x64 and ARM64 are supported.' ;;
esac
if [ "$os" = Darwin ]; then
  platform=osx
  if [ "$(sysctl -n hw.optional.arm64 2>/dev/null || true)" = 1 ]; then arch=arm64; fi
  PATH="$HOME/.docker/bin:/Applications/Docker.app/Contents/Resources/bin:$PATH"
else
  platform=linux
fi
export PATH
tmp=''
mounted=0
cleanup() {
  if [ "$mounted" -eq 1 ]; then
    if ! hdiutil detach "$tmp/mount" >/dev/null 2>&1; then
      printf 'Could not detach the Docker image. Temporary files remain at %s.\n' "$tmp" >&2
      return
    fi
  fi
  if [ -n "$tmp" ] && [ -d "$tmp" ]; then rm -rf "$tmp"; fi
}
trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM
temp_dir() { [ -n "$tmp" ] || tmp=$(mktemp -d "${TMPDIR:-/tmp}/factory-install.XXXXXXXX"); }
linux_distro() {
  [ -r /etc/os-release ] || die 'Cannot identify this Linux distribution.'
  . /etc/os-release
  distro=${ID:-}
  case "$distro" in ubuntu|debian|fedora) ;; *)
    die 'Automatic Docker installation supports Ubuntu, Debian and Fedora. Install Docker with Compose using your distribution instructions, then rerun.' ;;
  esac
}
apt_install() {
  as_root apt-get -y --no-remove install "$@"
}
install_linux_docker() {
  linux_distro
  confirm "Install Docker Engine and Compose from Docker's official repository on $distro? This changes system packages."
  temp_dir
  if [ "$distro" = ubuntu ] || [ "$distro" = debian ]; then
    suite=${UBUNTU_CODENAME:-${VERSION_CODENAME:-}}
    case "$suite" in ''|*[!a-z0-9._-]*) die 'Unsupported distribution codename.' ;; esac
    dpkg_arch=$(dpkg --print-architecture)
    case "$dpkg_arch" in amd64|arm64) ;; *) die 'Unsupported Docker package architecture.' ;; esac
    as_root apt-get update
    apt_install ca-certificates curl gnupg
    curl -fsSL --proto '=https' --proto-redir '=https' "https://download.docker.com/linux/$distro/gpg" -o "$tmp/docker.asc"
    fingerprint=$(gpg --batch --show-keys --with-colons "$tmp/docker.asc" 2>/dev/null | awk -F: '$1=="fpr" {print $10; exit}')
    case "$fingerprint" in
      9DC858229FC7DD38854AE2D88D81803C0EBFCD88|060A61C51B558A7F742B77AAC52FEB6B621E9F35) ;;
      *) die 'Docker signing key fingerprint is unexpected. Check the official Docker installation instructions.' ;;
    esac
    if ! grep -R -F -q "download.docker.com/linux/$distro" /etc/apt/sources.list /etc/apt/sources.list.d 2>/dev/null; then
      as_root install -m 0755 -d /etc/apt/keyrings
      as_root install -m 0644 "$tmp/docker.asc" /etc/apt/keyrings/software-factory-docker.asc
      printf 'Types: deb\nURIs: https://download.docker.com/linux/%s\nSuites: %s\nComponents: stable\nArchitectures: %s\nSigned-By: /etc/apt/keyrings/software-factory-docker.asc\n' "$distro" "$suite" "$dpkg_arch" > "$tmp/docker.sources"
      as_root install -m 0644 "$tmp/docker.sources" /etc/apt/sources.list.d/software-factory-docker.sources
      as_root apt-get update
    fi
    if command -v docker >/dev/null 2>&1; then
      # Preserve an existing engine. The package manager must not remove packages.
      apt_install docker-compose-plugin
    else
      apt_install docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin
    fi
  else
    as_root dnf -y install ca-certificates curl gnupg2
    curl -fsSL --proto '=https' --proto-redir '=https' https://download.docker.com/linux/fedora/gpg -o "$tmp/docker.asc"
    fingerprint=$(gpg --batch --show-keys --with-colons "$tmp/docker.asc" 2>/dev/null | awk -F: '$1=="fpr" {print $10; exit}')
    case "$fingerprint" in
      060A61C51B558A7F742B77AAC52FEB6B621E9F35|9DC858229FC7DD38854AE2D88D81803C0EBFCD88) ;;
      *) die 'Docker signing key fingerprint is unexpected. Check the official Docker installation instructions.' ;;
    esac
    as_root rpm --import "$tmp/docker.asc"
    if ! grep -R -F -q 'download.docker.com/linux/fedora' /etc/yum.repos.d 2>/dev/null; then
      if ! dnf config-manager --help >/dev/null 2>&1; then
        as_root dnf -y install dnf5-plugins || as_root dnf -y install dnf-plugins-core
      fi
      if ! as_root dnf config-manager addrepo --from-repofile https://download.docker.com/linux/fedora/docker-ce.repo; then
        as_root dnf config-manager --add-repo https://download.docker.com/linux/fedora/docker-ce.repo
      fi
    fi
    if command -v docker >/dev/null 2>&1; then as_root dnf -y install docker-compose-plugin
    else as_root dnf -y install docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin
    fi
  fi
}
install_mac_docker() {
  confirm 'Download and install Docker Desktop from Docker? Administrator approval may be required. Review Docker Desktop licensing on first launch.'
  command -v curl >/dev/null 2>&1 || die 'curl is required.'
  temp_dir
  case "$arch" in arm64) vendor_arch=arm64 ;; x64) vendor_arch=amd64 ;; esac
  curl -fL --proto '=https' --proto-redir '=https' "https://desktop.docker.com/mac/main/$vendor_arch/Docker.dmg" -o "$tmp/Docker.dmg"
  mkdir "$tmp/mount"
  hdiutil attach -nobrowse -readonly -mountpoint "$tmp/mount" "$tmp/Docker.dmg" >/dev/null
  mounted=1
  codesign --verify --deep --strict -R 'anchor apple generic and identifier "com.docker.docker" and certificate leaf[subject.OU] = "9BNSXJN65R"' "$tmp/mount/Docker.app" ||
    die 'Docker Desktop signature could not be verified.'
  as_root "$tmp/mount/Docker.app/Contents/MacOS/install"
  hdiutil detach "$tmp/mount" >/dev/null
  mounted=0
}
docker_ready() {
  command -v docker >/dev/null 2>&1 && docker compose version >/dev/null 2>&1 && docker info >/dev/null 2>&1
}
if ! docker_ready; then
  if [ "$os" = Darwin ]; then
    if [ ! -d /Applications/Docker.app ]; then install_mac_docker; fi
    if ! docker_ready; then
      confirm 'Start Docker Desktop now? You may need to review its terms in the app.'
      open -a Docker
      i=0
      while ! docker_ready && [ "$i" -lt 120 ]; do sleep 5; i=$((i + 1)); done
    fi
  else
    if ! command -v docker >/dev/null 2>&1 || ! docker compose version >/dev/null 2>&1; then
      install_linux_docker
    fi
    if ! docker_ready && command -v systemctl >/dev/null 2>&1 && systemctl cat docker.service >/dev/null 2>&1; then
      if ! systemctl is-active --quiet docker; then
        confirm 'Enable and start the system Docker service?'
        as_root systemctl enable --now docker
      fi
    fi
    if ! docker_ready && command -v docker >/dev/null 2>&1 && docker compose version >/dev/null 2>&1 &&
       [ -z "${DOCKER_HOST:-}" ] && command -v systemctl >/dev/null 2>&1 &&
       systemctl is-active --quiet docker 2>/dev/null &&
       ! id -nG | tr ' ' '\n' | grep -qx docker; then
      if [ "$docker_group" -eq 1 ] || [ "$yes" -eq 0 ]; then
        [ "$(id -u)" != 0 ] || die 'Run as the intended user to configure Docker group membership.'
        confirm 'Add your user to the docker group? This grants root-equivalent access to the host.'
        as_root usermod -aG docker "$(id -un)"
        die 'Log out and back in to activate Docker group membership, then rerun this script.'
      fi
    fi
  fi
fi
docker_ready || die 'Docker or Compose is not ready. Check Docker Desktop terms, daemon permissions or your rootless configuration, then rerun. On Linux --docker-group grants root-equivalent access.'
say 'Docker and Compose are ready.'
[ "$only" -eq 0 ] || exit 0

bundle_dir=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
if [ ! -x "$bundle_dir/client/Factory.Local" ]; then
  if ! command -v curl >/dev/null 2>&1 || ! command -v unzip >/dev/null 2>&1; then
    [ "$os" = Linux ] || die 'curl and unzip are required.'
    linux_distro
    confirm 'Install curl, unzip and certificate tools to download the client?'
    case "$distro" in
      ubuntu|debian) as_root apt-get update; apt_install ca-certificates curl unzip ;;
      fedora) as_root dnf -y install ca-certificates curl unzip ;;
    esac
  fi
  temp_dir
  api='https://api.github.com/repos/KeyserDSoze/Rystem.SoftwareFactory/releases?per_page=30'
  curl -fsSL --proto '=https' --proto-redir '=https' "$api" -o "$tmp/releases.json"
  tag=$(grep '"tag_name": "factory-local-v' "$tmp/releases.json" | head -n 1 | sed 's/.*"tag_name": "\([^"]*\)".*/\1/')
  case "$tag" in factory-local-v[0-9]* ) ;; *) die 'No local release found. Download a bundle from the releases page.' ;; esac
  case "$tag" in *[!a-zA-Z0-9.-]*) die 'Invalid release tag.' ;; esac
  asset="software-factory-local-$platform-$arch.zip"
  base="https://github.com/KeyserDSoze/Rystem.SoftwareFactory/releases/download/$tag"
  curl -fsSL --proto '=https' --proto-redir '=https' "$base/$asset" -o "$tmp/$asset"
  curl -fsSL --proto '=https' --proto-redir '=https' "$base/SHA256SUMS" -o "$tmp/SHA256SUMS"
  expected=$(awk -v name="$asset" '$2 == name {print $1; exit}' "$tmp/SHA256SUMS")
  case "$expected" in ''|*[!a-fA-F0-9]*) die 'Missing or invalid checksum.' ;; esac
  [ "${#expected}" -eq 64 ] || die 'Invalid checksum length.'
  if command -v sha256sum >/dev/null 2>&1; then actual=$(sha256sum "$tmp/$asset" | awk '{print $1}')
  else actual=$(shasum -a 256 "$tmp/$asset" | awk '{print $1}'); fi
  [ "$expected" = "$actual" ] || die 'Archive checksum does not match.'
  mkdir "$tmp/bundle"
  unzip -q "$tmp/$asset" -d "$tmp/bundle"
  bundle_dir="$tmp/bundle"
  [ -x "$bundle_dir/client/Factory.Local" ] || die 'The downloaded client is missing.'
fi
set --
[ "$autostart" -eq 1 ] || set -- "$@" --no-autostart
[ "$pages" -eq 0 ] || set -- "$@" --allow-pages
"$bundle_dir/client/Factory.Local" install "$@"
