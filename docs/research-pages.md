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
