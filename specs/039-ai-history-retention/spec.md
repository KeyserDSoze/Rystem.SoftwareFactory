# AI history retention

## User story

As an administrator, I can inspect and explicitly remove old AI history while
preserving active requests and retaining an audit receipt.

## Acceptance

- Preview at most 100 records older than a chosen 30–3,650 day period.
- Exclude active, unknown and recent records and usage linked to active requests.
- Require individual selection, a typed confirmation and matching revisions.
- Recheck eligibility on the server and commit deletion and receipt atomically.
- Provide no automatic deletion and no deletion of project data.
