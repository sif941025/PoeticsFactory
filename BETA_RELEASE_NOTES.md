# Poetics Factory v0.0.69 Beta

Public Beta build with optional Skippy Party Finder cutscene safety.

- Before a multiplayer Party Finder duty is commenced, Poetics Factory queries Skippy's public state, temporarily disables Skippy through its documented command, and verifies it is disabled.
- Restores the previous enabled state after duty exit.
- If Skippy is missing, the native GroupManager cutscene gate remains active.
- BossMod remains locked if the Skippy state cannot be verified.

See `.github/workflows/publish-beta.yml` for the reproducible Windows .NET 10 / Dalamud API 15 build and release.
