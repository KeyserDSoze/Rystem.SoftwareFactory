# Research search providers

Public search supports Brave and Tavily. Configure server-side keys and an
explicit provider order. The default order is `brave`. Adding a Tavily key
alone does not authorize sending queries to Tavily.

| Local environment | API configuration |
| --- | --- |
| `FACTORY_BRAVE_SEARCH_KEY` | `Research:BraveToken` |
| `FACTORY_TAVILY_SEARCH_KEY` | `Research:TavilyToken` |
| `FACTORY_RESEARCH_PROVIDERS` | `Research:SearchProviders` |

For example, set the order to `brave,tavily` to allow a fallback. Only
configured providers in the list are shown. Unknown or duplicate names
are rejected. Compose and the Kubernetes secret helper pass these values to
the API. Restart or redeploy after changing them.

The search panel shows the configured order before sending a query. Review
the query for private information. The API checks that the submitted order
still matches the configuration. A change requires another review. The same
public query may be sent to each listed provider after a network error,
timeout, HTTP 401, 403, 408, 429 or server error, or an invalid response.
A rejected query and a successful empty result do not trigger fallback.
Requests can incur provider charges. Cancellation stops further attempts.

Results include the provider name and a bounded snippet. Selecting an
unchanged result can preserve its provider label in a research note. This
label is informational and can be supplied by a client. It does not verify
the source, its authenticity or its accuracy. Review the evidence and use
the existing page checks and human approval. Search does not automatically
fetch result URLs.

API references
[Brave Web Search](https://api-dashboard.search.brave.com/documentation/services/web-search)
and [Tavily Search](https://docs.tavily.com/documentation/api-reference/endpoint/search).
