#!/usr/bin/env bash
set -euo pipefail
if [[ $EUID -ne 0 ]]; then echo "Run as root on Ubuntu with docker.io and docker-compose-v2 available." >&2; exit 1; fi
apt-get update
apt-get install -y docker.io docker-compose-v2
systemctl enable --now docker
docker compose version
