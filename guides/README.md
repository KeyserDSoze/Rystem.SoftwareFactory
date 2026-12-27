# Guide generation

Sources live in `raw/` and screenshots in `images/`. Playwright captures the workspace with synthetic, unauthenticated data. The renderer produces self-contained HTML and PDF in `dist/`.

Install the frontend and test dependencies as described in the root README. From the repository root, install the Python guide dependencies in a virtual environment and run

```bash
cd tests/frontend
PW_DISABLE_TS_ESM=1 npx playwright test -c playwright.guides.config.ts
cd ../..
python3 -m pip install -r guides/requirements.txt
python3 -m playwright install chromium
python3 guides/build_guides.py --language all
```

Choose `--language en`, `it` or `all`. Review screenshots before publishing. The guide captures use the unauthenticated workspace.
