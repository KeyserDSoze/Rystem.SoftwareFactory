#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
: "${KUBE_CONTEXT:?Set KUBE_CONTEXT to the intended cluster context}"
current=$(kubectl config current-context)
if [[ "$current" != "$KUBE_CONTEXT" ]]; then echo "Current context is $current; switch to $KUBE_CONTEXT first." >&2; exit 1; fi
python3 scripts/init-env.py
python3 scripts/kubernetes-secrets.py
kubectl apply -k infra/kubernetes
if [[ -n "${FACTORY_API_IMAGE:-}" ]]; then kubectl set image deployment/factory-api "api=$FACTORY_API_IMAGE"; fi
if [[ -n "${FACTORY_WEB_IMAGE:-}" ]]; then kubectl set image deployment/factory-web "web=$FACTORY_WEB_IMAGE"; fi
kubectl rollout status deployment/factory-api --timeout=180s
kubectl rollout status deployment/factory-web --timeout=180s
