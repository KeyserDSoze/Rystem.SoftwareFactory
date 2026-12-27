#!/usr/bin/env bash
set -euo pipefail
: "${K3S_VERSION:?Set a pinned k3s version, for example vX.Y.Z+k3s1}"
: "${K3S_INSTALLER_SHA256:?Set the reviewed SHA-256 of https://get.k3s.io}"
if [[ $EUID -ne 0 ]]; then echo "Run as root on the intended cluster host." >&2; exit 1; fi
installer=$(mktemp)
trap 'rm -f "$installer"' EXIT
curl -fsSL https://get.k3s.io -o "$installer"
echo "$K3S_INSTALLER_SHA256  $installer" | sha256sum --check
INSTALL_K3S_VERSION="$K3S_VERSION" sh "$installer"
