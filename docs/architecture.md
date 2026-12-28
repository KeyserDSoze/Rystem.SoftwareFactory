# Architecture

## Bounded responsibilities

Domains holds projects, suites, feature flows, settings and stage transitions. Business orchestrates the workflow, generates scaffolds and manages leased verification jobs. Infrastructures implements PostgreSQL storage, AI calls and settings replicas. Applications exposes the authenticated HTTP API. The React workspace calls the API through the web proxy.

A project revision is checked on every write. Concurrent edits return HTTP 409. Settings are a single versioned document. PostgreSQL uses a JSONB document table with a composite key and an atomic revision check.

## Workflow

Draft → DesignReady → DesignApproved → ScriptReady → ScriptApproved → TestsReady → RedVerified → CodeReady → GreenVerified → Reviewed.

Design and scaffold approvals are explicit in guided mode. Full autopilot is an opt-in background session that approves these stages automatically, queues verification and respects the configured repair limit. Stopping a session takes effect after the current step. A worker records red and green evidence against the exact project revision. A failed job can be repaired and queued again. The archive contains the generated files, test evidence and AI review when available.

## Trust boundaries

AI responses are untrusted data. Paths are validated before storage and export. The API never runs generated commands. The Linux worker runs generated code inside a network-isolated container with read-only root, resource limits and no Docker socket. Native verification uses disposable host-only Tart VMs with pinned SSH host keys. The queue checks worker capabilities before leasing a job. Containers share the host kernel, so use a dedicated worker host for untrusted workloads. The worker token can submit evidence and must be protected.

## Remote workers and repositories

Registered workers poll the API over HTTPS and receive a revision-bound
archive and lease. The API validates the worker identity and archive digest
when it receives structured results. See [remote verification](remote-verification.md).
Feature dependencies are validated before design approval and drive the
editorial Autopilot order. GitHub import and publication use a server-side
credential and preserve the source commit. See
[repository workflow](repository-workflow.md).
