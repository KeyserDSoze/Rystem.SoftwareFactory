# Remote verification specification

A registered PC polls the Factory API over HTTPS, downloads the exact project
revision as a ZIP and verifies it in an isolated runtime. The API accepts a
result only for the matching worker, lease and archive digest. Test names,
statuses and platforms are visible in Quality. Test names containing
`[flow:FLOW-ID]` are linked to approved flows. Missing links remain visible.

Repository import preserves the source commit and excludes binary and
sensitive files. Publishing requires reviewed green evidence and creates a new
branch and optionally a pull request. Protected files and a changed source
branch prevent publication.

Feature dependencies must exist and be acyclic. Project team autopilot processes
tests and implementation in dependency order, then requests whole-project
verification. Read-only contextual tools are available through MCP and the CLI.
