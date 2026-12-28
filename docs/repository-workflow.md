# GitHub, features and contextual tools

Configure `GitHub__Token` on the API server with access to the selected
repositories and permissions for contents and pull requests. The existing
`Replicas__github__Token` is used as a fallback. Tokens remain on the server.

Import from Projects using an owner/repository and branch. Factory imports
UTF-8 text files, records the source commit and lists excluded files.
Imports are limited to 500 files, 1 MB per file and 10 MB in total. Binary
files, symlinks, submodules and common credential files are excluded. Review
the source for secrets before importing. GitHub Actions files, Git modules
and attributes cannot be changed through publication. Existing source files
are preserved when the scaffold is added.

After green verification and review, publish to a new branch and open a pull
request. The source branch must still point at the imported commit. If PR
creation fails after the branch is created, open the PR manually. Factory
never pushes directly to the source branch.

Features can specify `dependsOn` with feature IDs. Cycles and missing IDs
are rejected. Editorial autopilot schedules test and code work in dependency
order and verifies the complete project after each phase. Cross-feature
flows appear for each referenced feature in the plan.

## MCP and CLI

The authenticated `POST /api/mcp` endpoint implements stateless JSON-RPC
initialization, ping, tools/list and tools/call for read-only contextual tools.
Use the API admin bearer token. Tools respect the Copilot disabled-tool
settings. Supply `projectId` for project and quality tools. This endpoint
does not expose mutation proposals or a streaming transport.

The read-only CLI uses `FACTORY_URL` and `FACTORY_ADMIN_TOKEN` in the
environment. Examples follow.

```sh
python3 scripts/factory-cli.py projects
python3 scripts/factory-cli.py plan PROJECT_UUID
python3 scripts/factory-cli.py jobs PROJECT_UUID
```

Use HTTPS or loopback HTTP. Redirects are rejected.

## Research approval

The project workspace accepts findings with HTTPS source references and
evidence supplied by the operator. Leaving the finding empty requests a
synthesis from the configured analysis roles. The synthesis uses the supplied
evidence and does not fetch the URL. Approve or reject each finding with a
reason. Only approved findings enter editorial context. Source accuracy
remains the reviewer's responsibility.
