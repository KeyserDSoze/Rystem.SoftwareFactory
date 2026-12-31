# Copilot and AI teams

Copilot opens from the workspace header. Its context follows the current page and, when selected, the project and artifact. Conversations are stored by page and project. A new conversation starts with the current context.

## Tools

Copilot has an allowlisted tool catalog. The model receives the tools relevant to the page first and can request other enabled tools when their scope permits. Settings lists every tool and lets the administrator disable it. Tool preferences are included in settings replicas.

| Context | Available operations |
| --- | --- |
| Projects and suites | List projects and suites |
| Project | Read summary, feature flows, an artifact or autopilot status; propose design, approval or files |
| Quality | Read verification results for the selected project |
| Settings and AI teams | Read the role and squad plan; propose changes to roles and squads |

Project and team changes become proposals. Inspect the preview and explicitly apply or reject it. Applied proposals can be undone while their target revision remains unchanged. Concurrent edits invalidate a proposal. File changes are restricted to the paths and stages permitted by the domain. Copilot cannot execute commands or generated code.

Each turn is limited to six tool rounds. Configure the `copilot` route in AI routing. If it is empty, the analysis route is used. A Copilot squad runs its configured roles and rounds for each tool round, so this can require multiple model calls. Interactive conversations are excluded from project checkpoints. Individual role targets and the provider fallback rules also apply to workflow tasks. Copilot can send project context and selected file content to the configured provider.

## Squads and autopilot

AI teams lets you define roles, assign ordered model targets and group roles by task into squads. A squad runs its roles in order for the configured number of rounds. Without a squad, matching roles run once in their configured order. Completed role responses are checkpointed and reused for identical inputs after an interruption.

The project workspace shows the execution plan and completed checkpoints. Autopilot can pause for design and scaffold approval, cap AI calls and limit repair attempts. Verification still requires the separate worker. A stopped or failed session can resume with its existing limits. The call budget counts completed checkpoints for the project since the session started; provider attempts and failed calls are not billed or counted by this limit.

The UI and workflows are adapted for software generation. They do not import the GhostWriterFramework application or reproduce its UI pixel for pixel.

## Project tools

For a selected project, Copilot can search files, list paths, inspect a feature, compare a saved revision, read decision memory and inspect project work runs and context estimates. Conversations retain recent messages and a bounded summary of older messages.

## Page contracts and native tools

Each workspace page has a server-defined list of preferred tools and English
and Italian suggestions. Suggestions fill the message field. The global tool
catalog remains subject to page scope and the administrator's tool preferences.

Enable **Native tools** on an integration only when its OpenAI-compatible or
Azure OpenAI endpoint supports function calling. A single-role, single-round
Copilot can then exchange structured tool calls and results with the provider.
The loop is bounded to six rounds and 24 calls. Multi-role or multi-round squads
use the JSON tool protocol. An integration without native tools remains usable
for the ordinary workflow. Native tool proposals still wait for approval.

Copilot can propose a change to one existing feature during design or propose
AI task routes using existing integration IDs. In Settings or AI teams, ask
Copilot to inspect AI routing first. The reader shows configured and effective
routes, active role overrides and model capabilities without endpoints or secret
identifiers. Results are paged by integration and role override. Inspect the
before and after settings before applying a route proposal.

## Additional project tools and voice

Copilot can inspect the resolved team plan and saved revisions, search an opted-in
semantic index, and propose platform changes before scaffolding. Platform
proposals require the same approval and revision checks as other proposals.

Supported browsers offer explicit dictation and read-aloud controls. Dictation
fills the message field without sending it. The browser may use its own remote
speech service. Microphone permission and browser support are required.

## Streaming

Enable native tool calling and native tool streaming on at least one target
of the final Copilot role when its endpoint supports OpenAI-style streaming
with usage. The user enables streamed replies in Copilot. Tool calls remain scoped
and proposals still wait for approval. A failed stream is not saved as a
completed conversation. Streaming retries transient failures and tries later
eligible targets before output begins. After output begins, failures are
reported without replay. Retries can incur additional provider costs.

## Squad streaming

For a configured Copilot squad, roles run in their configured order for each
round. All steps before the last produce internal advice using their own AI
targets. The final role receives that advice and streams the response with the
usual scoped tools and approval gates. At least one of its targets must
enable native tools and streaming. Streaming starts after the preliminary calls
finish.

Drafts do not execute tools and are not saved as conversation messages. Each
draft is an additional provider call and may incur costs. Context and draft
sizes are bounded. A failed draft or stream leaves the turn unsaved. Streaming
uses the final role's ordered targets until output begins. Use standard replies
when no final-role target supports streaming.

## Contextual discovery

Each turn starts with the current page's tools and the global project and
suite lists. The model can call `tools_of` with a page or subject in English
or Italian. The next call receives up to twelve matching definitions.
Discovery uses only tools allowed by the selected context and tool settings.
It does not persist across turns. JSON, native and streamed replies use the
same directory. The six-round limit and proposal approval still apply.

The [page comparison](copilot-pages.md) lists the reference screens and their
Factory equivalents or remaining gaps.

## Project guidance and Autopilot

On a selected project, Copilot can read standing guidance and the Autopilot
plan. It can propose replacing or clearing guidance. Preview the old and new
text, then apply or reject the proposal. Undo is available until another
guidance edit occurs. A conflicting edit requires a fresh proposal.

Guidance changes apply at the next work step. If the guidance editor contains
an unsaved draft, it preserves the draft and asks you to reload when ready.
Do not put secrets in guidance.

## Project team selections

Copilot can read project preset selections and the available resolved
profiles. Ask it to propose a replacement selection for review. Preview,
apply, reject or undo the change in Copilot. Omitted activities use the global
default. An empty selection clears all project overrides.

Changes affect new work runs. Existing runs retain their lineup. A concurrent
selection edit prevents applying or undoing an older proposal. The project
selector preserves an unsaved draft and offers a reload.

## Global team preset catalog

On Settings or AI teams, Copilot can read preset definitions, effective
profiles, defaults and role IDs. The catalog lists 12 summaries per page.
Ask for an individual preset to read its full definition and effective profile.
Copilot can propose complete preset upserts,
explicit removals and changes to individual default activities. A null default
clears the selection. Preview the changed sections before applying or
rejecting. Undo requires unchanged settings.

Validation checks inheritance, roles, thresholds and default references.
Removing a preset can leave project overrides referencing it. Review those
projects before starting new work. Existing runs retain their lineup.

## Project stakeholders

On a project, Copilot can read the current fictional stakeholder personas and
propose a replacement list. Preview the changes, then apply or reject them.
Undo requires that no later stakeholder edit has been saved. The next work
step uses the new personas and records the revision in the run history.

## Artifact review comments

On a project, Copilot can read up to eight review threads, optionally for
the selected artifact. Ask it to propose a comment with an exact quote and
UTF-16 offset. Preview and approve or reject it. Undo withdraws the comment
only while the thread remains unchanged. A changed project revision invalidates
a pending proposal.

Copilot can also propose changing one thread's status to open, later, handled
or dismissed. Apply and undo check the thread revision. A reply or another
status change prevents undo of an older proposal.

Copilot can filter by path, status and tag, and page through eight thread
summaries at a time. Ask for a status change on selected IDs or matching
threads. Preview every change before approval. Up to 100 threads can be
updated together. Any intervening edit prevents the whole apply or undo.

## Review criteria and decision memory

In a selected project, ask Copilot to explain the effective review and
acceptance criteria for an activity. The reader resolves the project preset,
global default or built-in team used for a new run. Existing runs retain their
original lineup. Ask for manager decisions to inspect verdicts, actions and
reviewer scores. Select a run and round for details and use the returned offsets
to read further pages.

Copilot can propose a decision memory note with a topic, state and reason.
Review it before applying. Reject leaves it out of memory. Undo removes an
applied note from future context while preserving the proposal history.
These notes do not change a work verdict or bypass acceptance gates.
