# ADR 020: Project choices before applying work

## Decision
An optional before-apply mode lets the project manager surface material choices
after review. Store the questions and user answers with the work run. Wait for
explicit resolution and Autopilot resumption. A nonrecommended answer requires
a new candidate and review. Allow one extra round at the configured round limit.

## Consequences
The default remains automatic. Independent acceptance, when configured,
must pass before the choice gate. A second nonrecommended answer after the
extra round exhausts the run. Call and cost budgets still apply. The model
decides whether a material choice exists. Per-round choices, standing guidance
and interruption of an in-flight call remain future work.
