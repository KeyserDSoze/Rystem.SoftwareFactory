# AI history retention verification

xUnit covers eligibility, active-request protection, confirmation, stale
revisions and atomic receipts in memory. The PostgreSQL CI job exercises
transactional deletion and rollback in an isolated schema. Playwright covers
selection, typed confirmation and a stale-preview conflict with simulated
services. No production history is deleted by these tests.
