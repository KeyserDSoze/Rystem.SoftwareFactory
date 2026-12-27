# Operations and settings

## Local stack

Run `./scripts/start.sh` or `./scripts/start.ps1`. The first run creates a private .env. Set API_PORT, WEB_PORT and POSTGRES_PORT there to change host ports. Container ports remain internal. Stop with the matching stop script. The named database volume is retained.

Set FACTORY_OPENAI_KEY for the default secret ID `openai`. FACTORY_AI_HOST controls the single allowed host in Compose. For multiple hosts configure Ai__AllowedHosts__0, Ai__AllowedHosts__1 and corresponding Ai__Secrets__ID variables in the API environment. Only HTTPS endpoints are accepted. OpenAI-compatible and GitHub Models endpoints use bearer authentication. Azure OpenAI uses a resource root, deployment name, API version and api-key authentication. Model IDs and secret IDs are configured in Settings. Restart the API after changing environment variables.

GitHub replicas use an existing owner/repository target and a fixed software-factory.settings.json path. Google Drive and OneDrive use an existing file ID. Configure the respective token on the server. Tokens must have access to the target. Import replaces local settings after confirmation. Export overwrites the selected remote file. Replicas contain configuration and secret IDs, never the server's credentials. Refresh expiring OAuth tokens externally.

## Verification worker

Use a dedicated Linux host with Docker and Python 3. Set FACTORY_URL and FACTORY_RUNNER_TOKEN, then run `./scripts/start-runner.sh`. The image build downloads toolchains and dependencies. Runtime containers have no network. The preloaded dependency list is in docker/runner-cache. Extend and rebuild the image before testing projects with additional packages. The worker claims only jobs matching its capabilities. For native and mixed projects, follow [native worker setup](native-worker.md). Infrastructure errors stop autopilot until the worker is repaired.

## Optional platform services

Set FACTORY_GRAFANA_PASSWORD, FACTORY_BROKER_PASSWORD and FACTORY_REDIS_PASSWORD, then run

```bash
docker compose -f compose.yaml -f compose.platform.yaml --profile platform up --build -d
```

The overlay enables OTLP export to the collector, Tempo traces, Loki logs, Prometheus metrics and Grafana data sources. RabbitMQ, Redis and SeaweedFS are optional building blocks. The factory does not yet publish business events or use the cache and object store. The sample services are intended for a private development network. Configure authentication, TLS, backups and retention before production use.

## Cloudflare tunnel

Configure a named tunnel and its public hostname in Cloudflare. Point the service to `http://web:80`. Set CLOUDFLARE_TUNNEL_TOKEN in .env and run `docker compose --profile tunnel up -d`. Configure Cloudflare Access before publishing. Keep the token private. The API still requires its own bearer token.

## Kubernetes

Build and push the API and web images to a registry accessible to the cluster. Set FACTORY_API_IMAGE and FACTORY_WEB_IMAGE to the full image names. Set KUBE_CONTEXT to the intended current context and run `./scripts/deploy-kubernetes.sh`. The script creates secrets from .env, applies Kustomize manifests and waits for rollouts. Use `kubectl port-forward service/web 5173:80` for local access. API autoscaling requires metrics-server. PostgreSQL uses a persistent volume and needs independent backups.

The Ubuntu installation scripts require root and change the host. Review scripts/install-docker.sh before running it. For k3s, supply a pinned K3S_VERSION and the reviewed K3S_INSTALLER_SHA256 to scripts/install-kubernetes.sh. The installer is downloaded and checked before execution. Cluster tunnel configuration is in infra/kubernetes/tunnel.yaml and requires a separate secret.

## Browser overrides

Playwright normally uses its installed Chromium. Set FACTORY_CHROMIUM_PATH to an installed Chromium executable when the managed browser download is unavailable. Use a compatible browser version and verify the test results.
