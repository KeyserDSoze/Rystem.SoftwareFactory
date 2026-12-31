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
