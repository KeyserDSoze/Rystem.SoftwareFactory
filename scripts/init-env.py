"""Create local credentials without overwriting an existing configuration."""
from pathlib import Path
import secrets

path = Path(__file__).resolve().parents[1] / ".env"
if path.exists():
    print(".env already exists; leaving it unchanged.")
else:
    template = (path.parent / ".env.example").read_text()
    for key in ("FACTORY_DB_PASSWORD", "FACTORY_ADMIN_TOKEN", "FACTORY_RUNNER_TOKEN", "FACTORY_GRAFANA_PASSWORD", "FACTORY_BROKER_PASSWORD", "FACTORY_REDIS_PASSWORD"):
        template = template.replace(key + "=\n", key + "=" + secrets.token_hex(32) + "\n")
    with path.open("x") as output:
        output.write(template)
    path.chmod(0o600)
    print("Created .env with local secrets.")
