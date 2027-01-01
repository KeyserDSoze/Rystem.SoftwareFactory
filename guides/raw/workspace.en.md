# Software Factory — Workspace guide

## Open the workspace

The Projects page shows the current projects and the autopilot stages. Select **New project** to enter a name, brief, platforms and an optional suite.

![Projects workspace](../images/projects-en.png)

## Connect and configure AI

Open Settings and enter the administrator token supplied by your operator. Add an integration with its endpoint, model and secret ID. Enter integration IDs in priority order for each task. A role can override its task's AI route.

![Settings and AI routing](../images/settings-en.png)

## Design and build

Open a project and run autopilot. Review the features, acceptance criteria and test flows. Edit the design when needed, then approve it. Review and approve the scaffold before generating tests.

Queue verification at the red and green stages. Refresh the project to see the worker's result. A failed verification can be repaired and rerun. Download the archive to inspect generated files and evidence.

## Copilot and teams

Open Copilot from the header to ask about the current page or selected project. Inspect proposed changes and apply, reject or undo them. In AI teams, configure roles, model priorities and task squads. The project workflow shows the squad plan and completed AI checkpoints.

Autopilot can pause for design and scaffold approval. Set the AI call and repair limits before starting it.

Copilot starts with tools for the current page. It can discover other enabled tools for the selected context. Proposals still require your approval.

![AI teams](../images/teams-en.png)

![Copilot panel](../images/copilot-en.png)

## Reusable team presets

In AI teams, create a preset or a variation that inherits its parent. Override
only the fields you need. Save settings, then open a project and select
**Project team presets** to choose a lineup for each activity. The team work
plan shows the resolved roles. Existing runs keep their original lineup.

![Project team presets](../images/team-presets-en.png)

## Project team workspace

Start an activity from the project workflow or select a feature. Inspect the
candidate, reviewer findings and project manager decision. Apply a passing
candidate when ready. The version history compares files and restores revisions.

In AI teams, add catalog roles and assign them to activities. The project
manager decides whether work proceeds. Settings shows provider usage and
optional model limits and prices. Context search and decision memory are
available in the project workspace.

![Software role catalog](../images/team-catalog-en.png)

![Project team workspace](../images/work-en.png)

## Operating notes

The verification worker must be running. Native verification requires a separately provisioned native worker. Keep access tokens private and use HTTPS for remote access.

## Remote verification PCs

In Settings, register a PC with its installed platforms. Copy the one-time
token and install the worker using the release client. The PC polls the API
over HTTPS and runs managed tests in an isolated Docker container. Native
platforms require the dedicated VM worker.

![Verification PCs](../images/workers-en.png)

In Quality & tests, select a project and expand the individual results.
Flow coverage links test names marked with `[flow:FLOW-ID]` to the approved
flows. Unmapped flows are shown.

![Quality results](../images/quality-en.png)

See the repository's remote verification guide for installation and recovery.

## Design forks

Before scaffolding, open **Design forks and merge** to create an alternative.
Preview it on the parent and select a version for each conflict. Applying the
merge resets design approval. Dependencies and test flows are validated again.

![Design merge preview](../images/design-merge-en.png)

## Project forks and review votes

In a scaffolded project, expand **Project forks and merge** to create a branch
from a saved revision. Open the fork to edit it. Preview incoming files on the
parent, resolve conflicts and apply the merge. Merge tests and verify the
failing result before merging implementation files.

![Merge preview](../images/merge-en.png)

Project team profiles can also require reviewer scores and criterion thresholds.
The project manager cannot approve a candidate that fails these thresholds. Native
function calling can be enabled per AI integration when supported.

## Specialist consultations and research

In AI teams, add consultant role IDs to a project team profile and set the
maximum research requests. The work record shows each consultant's advice.
When the project manager requests evidence, review the public query before sending
it. Select a source, enter your finding and approve it with a reason, or
decline the request. Resume Autopilot after resolving the request.

![Project manager research request](../images/research-en.png)

Public search requires an optional server-side Brave Search key. Sources
can also be entered manually. Check source text to compare a snippet with the allowed page excerpt. Review the source’s reliability before approval. A matched project manager check is repeated on approval.

## Acceptance teams and budgets

In AI teams, expand a reusable preset to configure its acceptance team and
budget. The project manager decides after the independent reviewers. The work
session shows the acceptance decision and cost reservations when applicable.
Before the first design candidate, you can select brainstorming ideas in the
work session. Pause Autopilot before saving a selection.

## Semantic code search

Configure an embedding model in Settings and select its integration. In a
project, build the index after reviewing the data sent to the provider.
Search can include current indexes in the same software suite. Enable semantic
context in Settings to use it in AI tasks. Rebuild the index after changes.

![Semantic code search](../images/semantic-en.png)

Copilot supports browser dictation and read-aloud where available. Dictation
fills the message for review before sending.

## OAuth connections

Configure provider clients and a shared encryption key on the API server.
In Settings, select Authorize and open the authorization page. After consent,
return to Settings and refresh the status. Disconnect removes the local OAuth
credentials. Static server tokens may still be configured as a fallback.

![OAuth connections](../images/oauth-en.png)

## Copilot squad streaming

For a Copilot squad, enable native tools and streaming on at least one of
the final role's AI targets. Earlier roles prepare internal advice in order.
Streaming begins when they finish. The router can retry or use a later
target before any text is shown. Failures after output begins are reported
without replay. Additional calls may incur provider costs. Proposals still
require your approval.

![Copilot streaming](../images/copilot-squad-en.png)

## AI checkpoints

Changing an AI route alone reuses completed squad checkpoints for the same project revision and request. A new revision or changed prompt creates a new checkpoint.

The history shows the integration, configured model and provider of the successful attempt. Older entries may have no source.

![Project checkpoints](../images/checkpoints-en.png)

## Reading source pages

In Research and sources, enter a public HTTPS URL and select Read URL, or choose Read page on a search result. The server must allow the host. Review the preview and select Use page text to copy it into the evidence field. Approval remains a separate step.

![Source preview](../images/research-page-en.png)

## Before applying a project choice

Enable User choices → Before applying when starting Autopilot. If the project manager asks a question, answer it in the team workspace and resume. Choosing another option requests a new candidate and review.

![Project choices](../images/project-choices-en.png)

Choose Each review round to review material choices after each manager decision. A different answer requests a new candidate.

![User choices / Scelte utente](../images/round-choices-en.png)

Open Standing project guidance to update preferences. Changes apply at the next step. Guidance history shows the revisions used. An in-flight call keeps its original guidance. Do not include secrets.

![Project guidance / Guida del progetto](../images/project-guidance-en.png)

## Copilot project guidance

Open Copilot on a project and ask to update its standing guidance. Expand
Preview changes to compare the saved text with the proposal. Apply or reject
it explicitly. Undo restores the previous text if no later edit has occurred.
The new guidance is used from the next work step.

![Copilot guidance proposal](../images/copilot-guidance-en.png)

## Project team proposals in Copilot

Ask Copilot to change a project team preset. Open Preview changes to compare
the selected activities. Apply or reject the proposal. Undo is available until
another selection is saved. Existing runs keep their original lineup.

![Project team selection proposal](../images/copilot-team-selection-en.png)

## Global presets in Copilot

Open AI teams or Settings and ask Copilot to change a global team preset or
default. Preview the changed sections, then apply or reject the proposal.
Undo is available until settings change. Removing a preset may require
updating project selections.

![Global preset proposal](../images/copilot-preset-catalog-en.png)

## Project stakeholders

In the project team workspace, open Project stakeholders to add fictional
roles, goals and constraints. Save the list to use it from the next work
step. The stakeholder history in a run shows the revisions used. Avoid
personal data and secrets. Copilot can propose a replacement for approval.
Expand Preview changes before applying or rejecting it. Undo requires that
the list has not been edited since.

![Project stakeholders](../images/project-stakeholders-en.png)

## Artifact review

Select an artifact in the project and highlight text in Artifact text.
Choose Annotate selection to add a comment. Reply, resolve or reopen a thread
from Review threads. Set Thread status to Open, Later, Handled or Dismissed. If the file changes, the old thread is marked outdated.
Copilot can propose a comment for approval. Undo is available while the
approved thread has no further changes.

![Artifact review](../images/artifact-review-en.png)

## Filter and update review threads

Open Project review threads. Filter by artifact, status or tag, then choose
Select page or Select all matching. Choose a new status and update the
selection. At most 100 threads can be changed together. A conflicting edit
leaves the entire batch unchanged. Copilot can propose the same changes for
review and undo while all affected threads remain unchanged.

Each bulk update checks the selected thread revisions together. If a
revision has changed, the entire update is rejected. Reload the threads
before selecting them again.

![Review batches](../images/annotation-batch-en.png)

## AI request traces

Open Settings and expand Request traces. Select a request to inspect its
targets and attempts. A retry is marked when the router plans another attempt.
A sent attempt reached the HTTP client. Streaming can fall back before output.
The list shows the latest 200 requests, including embedding batches.

![AI request traces](../images/ai-request-traces-en.png)

An interrupted request shows the last heartbeat and recovery time. A pending
attempt may have reached the provider. Its outcome is unknown and recovery
does not retry it.

![Interrupted request](../images/ai-trace-recovery-en.png)


## Inspect AI routing in Copilot

Open Settings or AI teams and ask Copilot to explain a task route. The routing
reader shows ordered targets, model capabilities and role overrides. It also
shows the analysis route used when the Copilot route is empty. Ask for a route
change to review the proposal before applying it. In Settings, the Copilot
tools list lets you disable the routing reader.

![AI routing tool setting](../images/copilot-ai-routing-en.png)

## Review decisions in Copilot

Select a project and ask Copilot to explain its review criteria or the project
manager's decisions. The criteria show the policy for a new run. Saved decisions
show the verdict and score for each round. Ask for a decision note to record a
topic, state and reason. Apply or reject the proposal. Undo removes an applied
note from future context. Work verdicts stay unchanged.

![Project decision proposal](../images/copilot-project-decision-en.png)

## Assisted version review

In Version history select a starting revision and a comparison revision.
Choose a changed file to inspect both versions. Enter instructions to request
an AI explanation or propose regeneration of an eligible test or source file.
Review the proposal before applying it. Verification must be repeated after
changes. Stop Autopilot before applying or undoing.

![Version review](../images/version-review-en.png)

## Regenerate a file in Copilot

Select a project and ask Copilot to compare revisions or regenerate an
existing source or test file from an earlier revision. Regeneration sends
both file versions and your instructions to the implementation provider.
Preview the proposal before applying it. You can reject or undo the change
while the project revision remains unchanged.

![Copilot file proposal](../images/copilot-version-review-en.png)

## Manage AI history retention

In Settings, expand AI history retention. Choose a retention period and
preview eligible records. Select individual records and type the confirmation
phrase to delete them. The operation is permanent and may remove checkpoint
links. Back up records you need first. Active requests are protected.

![AI history retention](../images/ai-history-retention-en.png)

## Search provider order

The public source search shows the configured provider order before sending a
query. A recoverable failure can send the same query to the next provider.
Review the query for private information. Results show their search provider.
The server must explicitly enable Tavily and its key for fallback.

## Saved autopilot defaults

Set the options in Workflow and select Save autopilot defaults. Reload defaults
to discard local edits and load the saved values. Copilot can propose changes
for approval. Existing sessions keep their original options. Starting uses
the displayed values, including unsaved edits.

![Autopilot defaults](../images/autopilot-preferences-en.png)

## Source reliability assessment

Open a source assessment in Research and sources. Rate authority, relevance,
currency and corroboration, select comparison sources and record your reason.
The verdict is a reviewer judgment. Saving it does not approve the finding.

![Source reliability assessment](../images/research-assessment-en.png)

## Model tokenizers

In Settings, choose chat and embedding tokenizers independently. Automatic
recognizes selected model names. For a custom deployment, select the matching
encoding when known. Usage shows the estimation method. Chat framing remains
an estimate.

![Model tokenizers / Tokenizer dei modelli](../images/model-tokenizers-en.png)

## Copilot settings and costs

Open Settings and Copilot. Choose the cost suggestion or ask for usage by
model or day. The reader reports retained attempts and distinguishes missing
prices and tokens. It cannot change budgets or credentials.

![Copilot settings](../images/copilot-settings-insights-en.png)

## Evaluate existing work

In the project team workspace, expand Evaluate existing work, select a saved
deliverable and start an evaluation. Inspect the recorded verdict and findings
in the session. Evaluation cannot apply changes.

![Project evaluation](../images/project-evaluation-en.png)

## Complete a saved design

In the project team workspace, select Complete design when a design awaits
approval. Choose a feature scope to add subfeatures there. Existing fields
and order are preserved. Review and approve the proposed additions.

![Design completion](../images/design-completion-en.png)

## Resolve design findings

Open a completed design evaluation for the current revision. Select the findings
to address and create a resolution proposal. Inspect the independent review
before applying the proposal. The original evaluation stays available.

![Design findings](../images/design-resolution-en.png)

## Complete design fields

While a design awaits approval, select Complete design fields to propose
additional acceptance criteria, test flows or dependencies. Existing entries
and feature structure are preserved. Review the proposal before applying it.

![Design field completion](../images/design-field-completion-en.png)

## Refine or rewrite a design

Select the project or feature scope, open Refine or rewrite design, and enter
an objective. Refinement preserves feature structure. Rewrite can reorganize
features while retaining their IDs. Review the proposal before applying it.

![Design revision](../images/design-revision-en.png)

## Work on selected files

When scaffold, tests or code await verification, open Work on selected files.
Filter and select saved files, then evaluate, append, refine or rewrite them.
For refinement and rewrite, describe the objective. Open a current evaluation
to select findings and the files to resolve. Review the proposal before applying
it. Run the required verification again in the normal workflow.

![Selected-file work](../images/artifact-work-en.png)
