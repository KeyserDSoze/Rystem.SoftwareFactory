# Quality checks

Run `python3 quality/run.py` after installing the SDK and npm dependencies. The script runs backend tests, the frontend build and frontend unit tests. Use `--full` to include NuGet and npm dependency audits and a locally installed Trivy filesystem scan. Check tool output separately for details. A successful audit command alone does not establish that there are no findings.

Reports are written to reports/quality. Playwright runs in CI and can be run separately as described in the root README. Roslyn warnings are treated as errors during builds.
