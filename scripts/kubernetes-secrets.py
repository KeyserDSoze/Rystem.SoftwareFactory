"""Apply Kubernetes secrets from the local .env without printing values."""
from pathlib import Path
import subprocess
import tempfile

root = Path(__file__).resolve().parents[1]
env = {}
for line in (root / ".env").read_text().splitlines():
    if line and not line.startswith("#") and "=" in line:
        key, value = line.split("=", 1)
        env[key] = value
required = ("FACTORY_DB_PASSWORD", "FACTORY_ADMIN_TOKEN", "FACTORY_RUNNER_TOKEN")
if any(not env.get(k) for k in required):
    raise SystemExit("Missing required local credentials.")
values = {
    "POSTGRES_PASSWORD": env["FACTORY_DB_PASSWORD"],
    "ConnectionStrings__Factory": "Host=postgres;Database=factory;Username=factory;Password=" + env["FACTORY_DB_PASSWORD"],
    "Security__AdminToken": env["FACTORY_ADMIN_TOKEN"],
    "Security__RunnerToken": env["FACTORY_RUNNER_TOKEN"],
    "Ai__AllowedHosts__0": env.get("FACTORY_AI_HOST", "api.openai.com"),
    "Ai__Secrets__openai": env.get("FACTORY_OPENAI_KEY", ""),
    "Research__BraveToken": env.get("FACTORY_BRAVE_SEARCH_KEY", ""),
    "Research__TavilyToken": env.get("FACTORY_TAVILY_SEARCH_KEY", ""),
    "Research__SearchProviders": env.get("FACTORY_RESEARCH_PROVIDERS") or "brave",
    "Research__AllowedHosts": env.get("FACTORY_RESEARCH_ALLOWED_HOSTS", ""),
    "Replicas__github__Token": env.get("FACTORY_GITHUB_TOKEN", ""),
    "Replicas__google__Token": env.get("FACTORY_GOOGLE_TOKEN", ""),
    "Replicas__onedrive__Token": env.get("FACTORY_ONEDRIVE_TOKEN", "")
}
values["OAuth__EncryptionKey"] = env.get("FACTORY_OAUTH_ENCRYPTION_KEY", "")
for provider in ("github", "google", "onedrive"):
    for setting in ("ClientId", "ClientSecret", "RedirectUri"):
        key = "FACTORY_OAUTH_" + provider.upper() + "_" + {
            "ClientId": "CLIENT_ID", "ClientSecret": "CLIENT_SECRET", "RedirectUri": "REDIRECT_URI"
        }[setting]
        values["OAuth__" + provider + "__" + setting] = env.get(key, "")
if env.get("FACTORY_PAGES_ORIGIN"):
    values["Cors__AllowedOrigins__0"] = env["FACTORY_PAGES_ORIGIN"]
with tempfile.NamedTemporaryFile(mode="w", encoding="utf-8") as file:
    for key, value in values.items():
        if "\n" in value or "\r" in value:
            raise SystemExit("Secret values must be single-line.")
        file.write(key + "=" + value + "\n")
    file.flush()
    manifest = subprocess.run(["kubectl", "create", "secret", "generic", "factory-secrets",
        "--from-env-file=" + file.name, "--dry-run=client", "-o", "yaml"], check=True, capture_output=True)
    subprocess.run(["kubectl", "apply", "-f", "-"], input=manifest.stdout, check=True)
