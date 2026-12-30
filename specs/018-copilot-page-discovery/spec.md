# Copilot page tool discovery

## Goal
Give the Copilot the current page's tools first. Allow discovery of other
available tools by subject in English or Italian in all response modes.

## Acceptance
- Global tools and the page's tools are initially visible.
- Discovery is bounded and adds only tools allowed by context and settings.
- Native, streamed and JSON turns use the same discovery rules.
- A new turn starts with the page's tools. Proposals still require approval.
