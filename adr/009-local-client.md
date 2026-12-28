# Local supervisor

## Decision

Distribute a self-contained .NET supervisor for Windows, macOS and Linux.
The supervisor owns the existing Compose stack and a managed verification
worker. Installations are per user, with opt-in Pages access and login startup.
The supervisor never exposes a privileged control API or runs generated code
directly on the host.

## Consequences

Docker and Compose remain host prerequisites. Native SDK jobs require the
separately provisioned native workers described in docs/native-worker.md.
The first installation builds images and may take substantial time and disk
space. Release archives are currently unsigned. Checksums detect corruption
and do not establish publisher identity. Signing and notarization require
publisher credentials.
