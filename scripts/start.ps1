$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')
python scripts/init-env.py
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
docker compose up --build -d
exit $LASTEXITCODE
