# Research page reading review

Search results previously supplied snippets only. The new action reads a
selected URL after an explicit request and displays bounded plain text for
review. It does not automatically fetch results, invoke an AI or approve a
finding.

The transport permits configured HTTPS hosts, rejects nonpublic DNS answers
and connects to a validated address. Redirects and proxies are disabled.
Tests cover URL and address policy, mixed DNS answers, text extraction,
response limits and the browser selection flow.

Network tests use simulated HTTP responses. Live DNS, TLS, firewall policy
and provider sites require deployment verification. HTML extraction is
best effort and does not render JavaScript. Review deployment egress rules.
