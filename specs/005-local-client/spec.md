# Local installation

Provide a per-user Windows, macOS and Linux installation of Software Factory.
A local supervisor starts the existing Compose stack, serves the workspace on
loopback and processes managed verification jobs using isolated Docker containers.
Users explicitly install the client and can enable login startup. Native SDK
verification remains on separately provisioned workers.

## Acceptance criteria

- Preserve credentials and data across restarts and upgrades.
- Detect platform and architecture, and offer manual downloads in the Pages portal.
- Check Docker and Compose, start and stop services, report health and keep local logs.
- Register and remove per-user login startup using platform facilities.
- Open the local workspace with a one-time fragment handoff of the local API token.
- Publish platform archives and checksums from main through GitHub Actions.
- Test configuration, path handling and browser handoff.
