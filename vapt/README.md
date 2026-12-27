# Security testing

Run `python3 vapt/run.py` on Linux against the local test deployment. The default ZAP baseline performs passive analysis. Use `--active` only with an authorized, disposable test environment. Active scans can modify application data. The script accepts loopback targets only and requires Docker host networking.

The report contains alert names and counts. Raw responses are discarded. Authenticated API coverage and deeper manual assessment remain separate activities.
