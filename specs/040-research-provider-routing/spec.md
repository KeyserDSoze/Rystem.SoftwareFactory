# Research provider routing

## User story

As a project reviewer, I can see which search providers may receive my public
query and inspect the origin of a returned source.

## Acceptance

- Default to Brave only and permit an explicit ordered Brave and Tavily list.
- Require the reviewed provider order at dispatch.
- Fall back on recoverable provider errors and stop on cancellation, invalid
  queries or a successful empty result.
- Bound and validate source snippets and URLs. Keep provider keys server-side.
- Preserve informational attribution when an unchanged result is saved.
