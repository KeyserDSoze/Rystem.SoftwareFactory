# Software Factory

Software Factory helps design software, generate a DDD scaffold, write tests first and implement features with configurable AI roles. A suite groups related projects.

## Development

- Read adr/, docs/ and the relevant specs/ before changing behavior.
- Use Domain, Business, Infrastructures and Applications layers. Keep domain rules independent of frameworks.
- Follow TDD with xUnit for .NET, Playwright for browser flows and the platform tools documented in docs/platforms.md.
- Use GitHub Spec Kit from .agents/skills and .specify/. Update specs, plans and tasks with the implementation.
- Map each feature and cross-feature scenario to tests. Record results in reports/ and document limitations.
- Keep secrets out of source, logs, screenshots and reports. Never execute generated code directly on the API host.
- Keep Docker, Kubernetes, scripts and configuration in sync. Host ports must be configurable.
- Update English and Italian guide sources. Capture screenshots through Playwright and rebuild PDFs.

## Commands

- `dotnet test Rystem.SoftwareFactory.slnx`
- `npm ci --prefix src/frontend` and `npm ci --prefix tests/frontend`
- `npm run build --prefix src/frontend` and `npm test --prefix src/frontend`
- `PW_DISABLE_TS_ESM=1 npm exec --prefix tests/frontend -- playwright test`
- `./scripts/start.sh` for the local Compose stack
