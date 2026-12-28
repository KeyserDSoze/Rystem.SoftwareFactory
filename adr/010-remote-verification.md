# ADR 010 Remote verification and source control

## Decision

Use outbound authenticated HTTP requests from registered PCs. Bind each lease
to a worker and validate the SHA-256 digest of a deterministic project archive.
Keep generated code off the API host. Run managed checks in restricted Docker
containers and native checks in disposable virtual machines. Store bounded
structured test results and map explicit flow markers to approved flows.

Publish reviewed GitHub changes to a new branch and pull request. Preserve the
imported base commit and reject stale branches and protected files.

## Consequences

Workers need independently provisioned runtimes and network access to the API.
HTTPS protects credentials and code in transit. A registered worker can submit
evidence and must be trusted. Containers share the host kernel. Native
templates and credentials need separate operational protection.
