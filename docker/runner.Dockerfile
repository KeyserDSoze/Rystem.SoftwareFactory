FROM node:24-bookworm-slim AS node
FROM mcr.microsoft.com/dotnet/sdk:11.0
USER root
RUN apt-get update && apt-get install -y --no-install-recommends python3 ca-certificates && rm -rf /var/lib/apt/lists/*
COPY --from=node /usr/local/bin/node /usr/local/bin/node
COPY --from=node /usr/local/lib/node_modules /usr/local/lib/node_modules
RUN ln -s /usr/local/lib/node_modules/npm/bin/npm-cli.js /usr/local/bin/npm && ln -s /usr/local/lib/node_modules/npm/bin/npx-cli.js /usr/local/bin/npx
ENV NUGET_PACKAGES=/opt/nuget NPM_CONFIG_CACHE=/opt/npm-cache PLAYWRIGHT_BROWSERS_PATH=/opt/browsers DOTNET_CLI_TELEMETRY_OPTOUT=1
COPY docker/runner-cache/ /opt/cache/
RUN dotnet restore /opt/cache/Cache.csproj && npm install --prefix /opt/cache/web --no-audit --no-fund && npm install --prefix /opt/cache/e2e --no-audit --no-fund && /opt/cache/e2e/node_modules/.bin/playwright install --with-deps chromium && rm -rf /opt/cache/web/node_modules /opt/cache/e2e/node_modules
COPY scripts/verify-container.py /opt/factory/verify.py
RUN chmod -R a+rX /opt/nuget /opt/npm-cache /opt/browsers /opt/factory && mkdir -p /input /work && chmod 1777 /work
USER 10001:10001
WORKDIR /work
ENTRYPOINT ["python3", "/opt/factory/verify.py"]
