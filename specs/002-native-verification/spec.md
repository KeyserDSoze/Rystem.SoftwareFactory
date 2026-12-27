# Native verification

## Requirements

- Generate starter projects and tests for selected native platforms.
- Route verification to workers that support every selected platform.
- Run native tests in disposable VMs with pinned SSH keys and host-only networking.
- Record failing assertions separately from infrastructure failures.
- Generate browser guide screenshots before rendering project PDFs.

## Acceptance

- A worker without the required capabilities cannot claim a job.
- A missing tool or test report cannot satisfy the red stage.
- A native assertion failure can satisfy red and a passing run can satisfy green.
- The worker deletes its VM clone after success or failure.
