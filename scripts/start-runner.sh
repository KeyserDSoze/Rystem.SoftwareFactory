#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
: "${FACTORY_RUNNER_TOKEN:?Set the distinct runner token first}"
docker build -f docker/runner.Dockerfile -t "${FACTORY_RUNNER_IMAGE:-software-factory-runner:local}" .
exec python3 scripts/runner.py
