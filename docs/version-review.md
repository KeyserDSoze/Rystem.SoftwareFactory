# Version review

In Version history select a starting snapshot and a second revision or the
current project. The comparison lists added, removed and modified files.
Select a file to inspect both versions. Enter instructions and select Explain
comparison to request an AI assessment. The request sends change metadata and
the selected file to the configured analysis provider.

For a modified file under src/ or tests/, select Propose file regeneration.
The configured implementation provider receives both versions and the
instructions. The proposal is saved for review. Apply, reject or undo it in
Version history. A changed project revision requires a new proposal. Stop
Autopilot before applying or undoing. A test change requires red and green
verification again. An implementation change requires green verification and
review again, and is available only with existing red evidence.

Files over 60,000 characters and sensitive paths cannot be sent to AI through
this workflow. Review file contents for secrets before requesting AI work.
The generated file is not executed by the API.

## Copilot and MCP

In a selected project, ask Copilot to compare revisions or inspect a file.
The version reader returns up to three changed paths per page. With a path,
it returns up to 350 UTF-16 characters per revision. Follow nextOffset to
continue. The reader accepts from, optional to, path and offset. The current
revision is used when to is omitted.

Ask Copilot to propose regeneration of one existing src or tests file using
an earlier revision. This makes an additional request to the configured
implementation provider and can incur costs. Review the preview and apply,
reject or undo it in Copilot. The request requires the current revision and
stops if Autopilot is active or verification gates are incompatible.

Read-only MCP exposes version_review with the same project scope. It cannot
request regeneration or apply proposals. Both tools can be disabled in
Copilot settings. Sensitive path checks cannot detect secrets in file contents.
