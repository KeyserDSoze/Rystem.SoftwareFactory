# Native verification

| Check | Result | Scope |
| --- | --- | --- |
| xUnit | 15 passed | Workflow, capability matching and native scaffolds |
| Python | 4 passed | Archive validation, result classification and mocked VM lifecycle |
| Blender 4.3.2 | Passed | Trusted starter scene test and an intentionally failing assertion |

The Blender harness was exercised with trusted local fixtures. Tart, Xcode, Android emulation and Unreal were not available in the verification environment. Validate those integrations on provisioned native hosts before relying on them. Docker and Kubernetes deployment and external providers also require a configured environment.
