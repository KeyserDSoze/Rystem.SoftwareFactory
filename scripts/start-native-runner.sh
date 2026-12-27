#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
: "${FACTORY_RUNNER_TOKEN:?Set the distinct runner token first}"
: "${FACTORY_NATIVE_CONFIG:?Set the path to the native runner configuration}"
if python3 -c 'import json,os,sys; sys.exit(not json.load(open(os.environ["FACTORY_NATIVE_CONFIG"])).get("managed", False))'; then
  docker build -f docker/runner.Dockerfile -t "${FACTORY_RUNNER_IMAGE:-software-factory-runner:local}" .
fi
exec python3 scripts/native_runner.py
