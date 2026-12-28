# OAuth connections

Software Factory can authorize GitHub, Google Drive and OneDrive for settings
replicas. GitHub authorization also supplies the GitHub repository workflow.
Connections belong to the whole Factory deployment. Only the administrator can
start or disconnect them. Existing server tokens remain a fallback when no
OAuth connection is stored. Disconnecting locally does not revoke consent at
the provider or remove a configured fallback token.

## Configure

Register a confidential web application with each provider. Set its callback
to the public API URL, for example
`https://factory.example/api/oauth/google/callback`. Use the corresponding
provider name `github`, `google` or `onedrive`. Loopback HTTP callbacks are
accepted for local development when the provider permits them.

Set these server environment variables before starting the API:

| Variable | Value |
| --- | --- |
| FACTORY_OAUTH_ENCRYPTION_KEY | Base64 encoding of 32 random bytes |
| FACTORY_OAUTH_GITHUB_CLIENT_ID | GitHub OAuth app client ID |
| FACTORY_OAUTH_GITHUB_CLIENT_SECRET | GitHub OAuth app client secret |
| FACTORY_OAUTH_GITHUB_REDIRECT_URI | Registered GitHub callback |
| FACTORY_OAUTH_GOOGLE_CLIENT_ID | Google web client ID |
| FACTORY_OAUTH_GOOGLE_CLIENT_SECRET | Google web client secret |
| FACTORY_OAUTH_GOOGLE_REDIRECT_URI | Registered Google callback |
| FACTORY_OAUTH_ONEDRIVE_CLIENT_ID | Microsoft web application ID |
| FACTORY_OAUTH_ONEDRIVE_CLIENT_SECRET | Microsoft application secret |
| FACTORY_OAUTH_ONEDRIVE_REDIRECT_URI | Registered Microsoft callback |

Compose and the Kubernetes secret helper pass these variables to the API.
For direct hosting use the matching `OAuth__EncryptionKey` and
`OAuth__{provider}__{ClientId|ClientSecret|RedirectUri}` settings.
`scripts/init-env.py` generates an encryption key for a new local .env.
Back up the key securely and use the same key on every API replica. Changing
it requires reconnecting existing accounts. Never put secrets in frontend
variables or commit them to Git.

The default scopes are GitHub `repo offline_access`, Google Drive
`https://www.googleapis.com/auth/drive`, and Microsoft Graph
`https://graph.microsoft.com/Files.ReadWrite offline_access`. These can grant
access beyond the settings file. Review provider consent and organization
policies. An operator can override the space-separated scopes with
`OAuth__{provider}__Scopes` in a direct API deployment. Google Drive
`drive.file` limits access to files authorized for the app and may not work
with an arbitrary existing file ID.

In Settings, select Authorize, open the authorization page and complete consent.
Return to Settings and refresh the connection status. Tokens are encrypted
with AES-256-GCM in the document store. The callback validates one-time state.
GitHub and Microsoft use PKCE. Refresh tokens rotate under a shared
revision-checked lease. If the provider rejects a refresh, authorize again.
The provider may require administrator consent or application verification.

Disable query-string logging for OAuth callbacks in the reverse proxy and
hosting layer. Callback URLs contain short-lived authorization codes. Local
disconnect removes stored credentials. Revoke the application's access in the
provider account to revoke the upstream grant.

## Provider references

- [GitHub OAuth authorization and refresh](https://docs.github.com/en/apps/oauth-apps/building-oauth-apps/authorizing-oauth-apps)
- [Google web server OAuth](https://developers.google.com/identity/protocols/oauth2/web-server)
- [Microsoft authorization code flow](https://learn.microsoft.com/en-us/entra/identity-platform/v2-oauth2-auth-code-flow)
