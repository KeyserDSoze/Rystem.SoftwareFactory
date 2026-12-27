#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
docker build -f docker/api.Dockerfile -t "${FACTORY_API_IMAGE:-software-factory-api:local}" .
docker build -f docker/web.Dockerfile -t "${FACTORY_WEB_IMAGE:-software-factory-web:local}" .
