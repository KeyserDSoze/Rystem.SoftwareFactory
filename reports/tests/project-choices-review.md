# Project choices review

The reference supports author choices per round or before applying a unit.
Factory now supports an optional before-apply gate for project team work.
The project manager can surface alternatives and a recommendation. A user
can confirm the recommendation or request a new candidate with another answer.

Tests cover waiting, explicit resumption, stale revisions, invalid questions,
and the single extra round. Browser coverage checks the choice form and
submission. Automatic mode keeps its previous behavior.

This does not implement standing guidance or interruption of an in-flight
provider call. A manager may return no choices when it sees none. Live model
behavior still needs validation with configured providers.
