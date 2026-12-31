# Reading research source pages

In a project's Research and sources panel, or when resolving a project
manager's research request, enter an HTTPS URL or select Read page on a search
result. Reading is explicit. Review the returned text and select Use page text
to copy it into the evidence field. The normal finding approval still applies.
Page text is not automatically sent to an AI or saved as an approved finding.

## Configuration

Set `FACTORY_RESEARCH_ALLOWED_HOSTS` in the local `.env` to a comma-separated
list of exact public ASCII DNS hosts, for example `learn.microsoft.com,docs.github.com`.
Restart the API after changing it. The empty default disables reading. The
Compose and Kubernetes helpers pass the value as `Research__AllowedHosts`.
For direct hosting set that environment variable yourself. Wildcards and
subdomains are not implicitly allowed.

Only HTTPS on port 443 is accepted. Redirects, proxies, cookies and compressed
responses are disabled. The transport validates all resolved addresses and
connects to a validated public IP with normal TLS hostname verification.
Responses must be HTML or plain text, at most 256 KB, within 15 seconds.
The preview is limited to 4,000 characters. HTML extraction is best effort
and does not run JavaScript or load subresources.

Review URLs for private query parameters before reading. Text can contain
incorrect information or instructions. Review it before using it as evidence.
Use an outbound firewall as an additional boundary, especially for internal
networks with publicly routed addresses. Sites requiring authentication,
redirects or browser rendering are unsupported.

## Design references

- [OWASP SSRF prevention](https://cheatsheetseries.owasp.org/cheatsheets/Server_Side_Request_Forgery_Prevention_Cheat_Sheet.html)
- [.NET HTTP connection callbacks and TLS](https://learn.microsoft.com/en-us/dotnet/core/extensions/httpclient-sni)

## Checking evidence

In Research and sources, select Check source text on a pending finding.
The server reads the allowed page and compares the evidence with the first
4,000 characters of extracted text, ignoring whitespace differences. Matching
is case sensitive. The result, time and excerpt hash are saved with the
finding. A missing match can mean the text is outside the excerpt.

For a project manager request, check the selected evidence before approval.
A match is checked again on approval and recorded with the finding. If the
second check fails, the request remains pending. Without a check, the user
can approve independently reviewed evidence with a reason.

A text match does not establish accuracy or source authority. Checking sends
the URL to its host under the same restrictions as Read page.

## Source reliability assessment

Open a source's reliability assessment in Research and sources. Record the
overall verdict, authority, relevance, currency and corroboration, and explain
the judgment. Select other sources in the same finding when comparing claims.
Strong corroboration requires a comparison source. Review whether the sources
actually depend on one another.

Assessments can be revised on pending or approved findings. Saving one does
not change approval status or request a page. A conflicting note revision
requires a reload. Approved assessments are included in subsequent project
context, with bounded reasons and up to four source excerpts per finding.
Comparison indexes refer to the original finding, including sources outside
that excerpt limit. Copilot's research notes reader exposes the saved review.
