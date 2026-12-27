# 006 — Native verification

## Decision

Use platform-specific starters and disposable Tart VMs for native verification. Workers advertise capabilities and only claim projects they can fully verify. Mixed projects use the existing Docker verifier for managed platforms and a separate VM for each native platform.

## Consequences

VM templates must be provisioned and maintained on Apple Silicon. Host-only networking and pinned SSH keys reduce exposure. Native SDK licensing and hardware constraints remain operator responsibilities. Infrastructure errors stop automatic repairs and require an operator to retry after fixing the worker.
