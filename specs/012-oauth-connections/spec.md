# OAuth connections

Administrators can connect and disconnect GitHub, Google Drive and OneDrive
from Settings after configuring confidential clients on the API. The API
keeps encrypted tokens and refreshes them when needed. A callback must validate
single-use state and cannot restore a disconnected or superseded connection.
Concurrent refreshes must not rotate the same token twice. Existing static
server tokens remain available as a fallback. The frontend never receives tokens.
