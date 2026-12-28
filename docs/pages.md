# GitHub Pages

GitHub Pages hosts the static frontend only. Run the API, database and verification workers separately. The Pages site is public unless the repository and GitHub plan support a different visibility configuration.

1. In the repository, open **Settings → Pages → Build and deployment**, then select **GitHub Actions**.
2. In **Settings → Secrets and variables → Actions → Variables**, set `FACTORY_PAGES_ENABLED` to `true` to deploy on pushes to `main`. The workflow also supports a manual run with **publish** selected.
3. Optionally set `FACTORY_PUBLIC_API_URL` to the public HTTPS address of the API. Without it, enter the URL in the connection settings in the browser. Do not put tokens in repository variables or frontend build variables.
4. Configure the API's allowed origin to `https://keyserdsoze.github.io` through `FACTORY_PAGES_ORIGIN` in the Compose environment, then recreate the API. On Kubernetes, update the corresponding API secret and roll out the deployment. The origin contains no repository path.
5. Protect the API with HTTPS and an appropriate access layer. Enter the administrator token in the browser connection settings. The token is retained for the session and bound to the configured API URL.

The workflow builds and uploads the Pages artifact on each push to `main`. Deployment is skipped until enabled or manually requested. The default base path is the repository name. Set `FACTORY_PAGES_BASE` to a slash-delimited path such as `/` for a custom domain.

If the API is behind Cloudflare Access, configure its cross-origin and authentication policies for the Pages origin. Browser access must be verified against the actual deployment.

The [local installation portal](https://keyserdsoze.github.io/Rystem.SoftwareFactory/install.html) detects the platform and links to the latest local-client release. The release workflow publishes the archives and SHA256SUMS from main. Pages can connect to a local API only after explicit CORS opt-in and browser permission where required.
