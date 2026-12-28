# Rystem Software Factory

Software Factory turns a software brief into a feature hierarchy, a project scaffold, tests and implementation artifacts. Software suites group related projects. An AI router assigns ordered model targets to tasks and individual roles.

## Getting started

Install Docker with Compose and Python 3. Then run

```bash
./scripts/start.sh
```

Open http://127.0.0.1:5173 or the port configured in .env. The script creates .env with random local credentials on first use. Enter FACTORY_ADMIN_TOKEN in Settings → Connection. Configure an AI integration and route each task to an integration ID. The default OpenAI-compatible endpoint is https://api.openai.com/v1. Set FACTORY_OPENAI_KEY in .env and recreate the API after changing server credentials.

To verify generated projects, install Docker on a trusted worker host. Set FACTORY_URL to the API's HTTPS address or its loopback address, and FACTORY_RUNNER_TOKEN to the distinct token from .env. Run `./scripts/start-runner.sh`. The worker builds its image and polls the verification queue. Only the worker invokes Docker for generated code. The Linux worker supports .NET and React. For iOS, Android, Unreal and Blender, configure the [native worker](docs/native-worker.md) on a dedicated Apple Silicon host.

## Workflow

1. Create a project or group projects into a software suite.
2. Run autopilot to brainstorm and refine features, acceptance criteria and test flows. Review or edit the design before approval.
3. Approve the generated scaffold and specifications.
4. Generate tests, queue a red verification and inspect its evidence.
5. Generate code after red verification, queue green verification and review the result. Failed verifications can be repaired with AI and rerun.
6. Download the project archive. The archive contains the current files and test evidence.

For unattended operation, select **Start full autopilot** and set the repair limit. This mode approves the design and scaffold automatically, queues verification, and retries failed steps up to the limit. The verification worker must be running. Stop takes effect after the current step.

AI output requires review. A passing test run covers only the tests that actually ran. Native profiles include starter projects and test adapters. Their execution requires provisioned VM templates and platform SDKs. Native toolchains must be validated on the configured host before use.

## Copilot and deployment

The workspace includes a contextual Copilot, configurable AI squads and an Autopilot with approval gates, call limits and checkpoints. See [Copilot and AI teams](docs/copilot.md). Proposals require explicit approval.

The [GitHub Pages workflow](docs/pages.md) builds the static frontend on every push to main. Enable Pages and the deployment variable to publish. The API and workers run separately.

## Project team and decisions

The project team includes analysts, developers, reviewers and specialists. The
project manager decides whether work proceeds. Configure roles, AI targets,
review thresholds and research in the workspace. Inspect candidates, decisions,
context, version history and AI usage. See [Project team](docs/project-work.md),
[AI usage](docs/ai-usage.md) and [GhostWriter comparison](docs/parity.md).

## Development

Install .NET SDK 11.0.101, Node.js 24 and Python 3.

```bash
dotnet test Rystem.SoftwareFactory.slnx
npm ci --prefix src/frontend
npm ci --prefix tests/frontend
npm run build --prefix src/frontend
npm test --prefix src/frontend
cd tests/frontend
npx playwright install chromium
PW_DISABLE_TS_ESM=1 npx playwright test
```

Use `Storage__UseMemory=true`, `Security__AdminToken` and a local API URL on port 8080 for a standalone development API. PostgreSQL is the default for deployed environments.

## Documentation

- [Architecture](docs/architecture.md)
- [Operations and settings](docs/operations.md)
- [Platform support](docs/platforms.md)
- [Native worker setup](docs/native-worker.md)
- [Test flows](docs/test-flows.md)
- [Guides](guides/README.md)
- [Quality reports](reports/README.md)
- [Architecture decisions](adr/001-architecture.md)
- [Specifications](specs/001-factory-foundation/spec.md)

## Security

The API requires an administrator token. The runner uses a separate token. Keep .env private and use HTTPS outside loopback. Configure Cloudflare Access or equivalent identity protection before exposing a tunnel. Generated code is untrusted. Run the worker on a dedicated, patched host with a restricted Docker daemon and no production credentials.

## Local installation

Install the per-user Windows, macOS or Linux client from the [download portal](https://keyserdsoze.github.io/Rystem.SoftwareFactory/install.html). See [Software Factory Local](docs/local-client.md) for startup, security and updates.

The [bootstrap scripts](docs/bootstrap.md) can prepare Docker and Compose on supported systems.

## Remote verification and GitHub

Register verification PCs in Settings and inspect individual results and flow
coverage in Quality. The [remote verification guide](docs/remote-verification.md)
covers HTTPS transfer, installation, startup and isolation. The
[repository workflow](docs/repository-workflow.md) covers GitHub import,
reviewed pull requests, contextual MCP and the CLI.
