# Acceptance and context verification

Date 2026-12-28

| Check | Result | Scope |
| --- | --- | --- |
| .NET 11 build | Passed | Entire solution, zero warnings and errors |
| xUnit | 97 passed | Acceptance decisions, budgets, platform merges, context indexes, Copilot, streaming and capability probes |
| API smoke | Passed | In-memory API workflow |
| React build | Passed | TypeScript and Vite |
| Vitest | 1 passed | Stage actions |
| Playwright | 20 passed | Project, settings, semantic search, Copilot voice and streaming, tools and existing flows |
| Guide captures | 4 passed | English and Italian semantic search and project presets |
| Python | 10 passed | Native and remote verification, bootstrap and local supervisor |

The tests use fake AI responses and browser speech recognition. Real provider
behavior, microphone permissions, native SDKs, Docker and Kubernetes require
separately provisioned environments. The GitHub Actions workflows cover the
container and cluster checks. The cost budget depends on configured token
caps, prices and provider usage reports.
