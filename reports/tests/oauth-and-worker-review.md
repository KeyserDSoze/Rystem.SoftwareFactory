# OAuth and verification worker review

## Findings and changes

| Area | Finding | Resolution |
| --- | --- | --- |
| Settings and repository connections | Provider tokens required manual configuration and could not be renewed by Factory. | Added administrator-initiated OAuth authorization, encrypted credential storage, one-use state, expiry, refresh serialization and local disconnect for GitHub, Google Drive and OneDrive. Existing server tokens remain a fallback. |
| Verification workers | Workers selected platforms from editable archive metadata. | The API now includes the project revision's platforms in the claimed job. Managed and native workers validate and use that list. Registered reports remain bound to the archive and checked against the project. |
| OAuth callback logging | Query strings can contain authorization codes. | Hosting request diagnostics are filtered and OAuth request tracing is excluded. Reverse proxies must also suppress callback query strings. |

## Verification

Automated tests cover authorization state, provider responses, refresh concurrency,
disconnect and worker platform selection. Browser tests cover the connection
controls. The guide captures document the settings screen.

Provider responses are simulated. Live consent requires registered applications
and an accessible callback. Native verification requires the corresponding
licensed tools and host environments. Run these checks on the target deployment
before treating provider and native integration as verified.
