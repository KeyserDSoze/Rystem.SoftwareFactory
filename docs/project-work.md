# Project team and decisions

Software Factory keeps a persistent work record for design, scaffold, tests,
implementation and review. The guided workspace and Autopilot share this
workflow. Generated code still requires red and green verification.

## Team

The software role catalog includes the project manager, product owner,
business analyst, stakeholder representative, architect, UX/UI designer,
platform developers, artist, QA, security, DevOps, data, documentation and
support specialists. Brainstormers and functional analysts are also available
in the default roles. Add catalog roles in AI teams, then assign them to task
squads or project team profiles. Each role can use its own ordered AI targets.
Catalog roles do not join default squads automatically.

[Reusable team presets](team-presets.md) support inheritance and per-project selection.

A project team profile selects the lead contributor, independent reviewers,
project manager, optional consultants, round limit and scoring thresholds.
The project manager assesses findings, decides whether work proceeds and
can request another round. A passing decision cannot bypass configured review
thresholds or accepted major and critical findings. A human can apply a passing
candidate in the workspace. Autopilot can apply it when automatic application
is enabled. Design and scaffold gates can also pause Autopilot.

Each completed step, candidate, finding and decision is saved. Revisions and
leases protect concurrent writes. The AI call budget counts logical steps.
Provider fallback attempts and failed requests can incur additional costs.

## Context and research

Context ranks project files and decisions against a query and estimates token
usage. The estimate uses a character heuristic. Project decisions retain their
reasons and are available to later runs. Tool results and generated content
remain untrusted.

A profile can assign up to six consultants and allow up to three research
requests. Consultants independently advise the lead and project manager.
A research request pauses the run for human review. Review the public query
before sending it to the configured search providers, or enter a source
manually. Record a finding and approve it with a reason, or decline the request.
Search snippets require human verification. Resume Autopilot after resolution.
Configure server-side keys and the explicit provider order as described in
[research search providers](research-providers.md). Keys stay on the server.

## Versions and merges

Every project change saves the preceding revision. Restore requires the current
revision and stopped Autopilot. A candidate can be forked and reviewed again.

Before scaffolding, fork a ready or approved design and preview a three-way
merge. Independent top-level feature subtrees merge automatically. Concurrent
changes to the same subtree and incompatible feature ordering require a choice.
The merged design is validated for dependencies and flow references, and
approval is reset. Independent platform changes merge automatically. If the combined selection is empty, choose a platform set explicitly.

After scaffolding, file forks support three-way line merges. Resolve overlapping
changes explicitly. Merge tests and verify red before merging implementation.
File merges invalidate affected verification. Both merge types check revisions
and require stopped Autopilot when applying. Snapshots can contain sensitive
project content and require the same access and retention controls as projects.

## Compatibility

Existing stored runs and settings can still be read. The API retains the old
route aliases for existing clients. New responses use the project-team field
names, including `projectManager` and `projectTeamProfiles`.

## Brainstorming selection

Before the first design candidate, pause Autopilot and select the ideas to
include. All ideas are used by default. Saving a selection checks the work
revision. Candidate forks remain available for alternative designs.

See [semantic context](semantic-context.md) for optional indexed retrieval.

For an explicitly requested source page, configure the allowed hosts and use
Read page in the research panel. Review the extracted text before selecting
it as evidence. See [research page reading](research-pages.md).

## Choices before applying a candidate

When starting Autopilot, select Before applying under User choices to let the
project manager ask about material alternatives. The run waits in the project
team workspace. Confirm the recommendations or select an alternative or custom
answer. A different answer requests a new candidate and review. Resume
Autopilot after answering. One extra round is available at the round limit,
subject to the call and cost budgets.

Automatic is the default. The project manager may ask no questions. Independent
acceptance must pass before this gate. Choose Each review round to ask after a manager decision, including a
revision decision. Recommended answers preserve that verdict. Other answers
request a new candidate. Independent acceptance still follows the manager.
Standing guidance is described below. Interruption behavior is described in the final section.

The team work plan estimates logical calls for the configured normal rounds.
It excludes provider retries and the optional extra user-directed round.

## Standing project guidance

Open Standing project guidance in the project team workspace to save or clear
up to 8,000 characters of project preferences. Use Reload guidance to fetch
the latest revision after a conflict. Reloading discards the local draft after
confirmation. Do not include secrets.

Each team step reads the latest saved guidance before calling the provider.
A change during a call takes effect on the next step. The work session records
the text, revision, phase and first call using each revision in Guidance history.
Failed steps do not record a completed use. Forks start a new history and use
the current guidance. Legacy direct generation also reads the latest guidance
at each step. Guidance is sent to configured AI providers and cannot guarantee
that a model follows it.

## Interrupting work

Cancel a running team step from the workspace, or stop Autopilot to pause its
session. The server watches the stored state and signals the provider's
cancellation token. A cancelled work run stays cancelled. Stopping Autopilot
keeps the work run at its last saved step so it can be resumed.

Providers must cooperate to stop promptly. A provider that ignores cancellation
can continue remotely and incur charges. Late responses are discarded when the
run or session ownership has changed. A new attempt waits for the previous
work lease to be released. Stopping cannot undo work already saved or external
effects already performed.

## Decision notes from Copilot

A project-scoped Copilot proposal can record a topic, state and reason in
decision memory. Apply or reject the note explicitly. Undo removes an applied
note from future context and retains its proposal history. Work verdicts and
acceptance gates remain unchanged. The review criteria reader shows the
effective policy for new runs. Saved run decisions retain their original
lineup and review scores.
