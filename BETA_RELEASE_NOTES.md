# Poetics Factory v0.0.88 Beta

## Reduce per-frame cross-plugin IPC and add recovery safeguards

- Run the game-state, vendor, purchase and duty automation state machines at 10 Hz instead of once per framework frame. Existing internal retry timers remain authoritative: Party Finder Commence retries, purchase-confirmation retries and NPC dialogue retry intervals retain their own cadence.
- Poll optional integrations at bounded rates: Skippy safety at up to 4 Hz and Stylist busy state at up to 2 Hz.
- Cache successfully verified BossMod AI configuration values during repeated phase-gate updates. The controller reuses the verified state instead of reading the same BossMod IPC fields every frame; the normal 3-second combat preflight still forces a fresh check so changes made outside Poetics Factory are detected.
- Add a slow-update diagnostic when the 10 Hz state-machine tick exceeds 80 ms (rate-limited to one warning per 10 seconds), including duty, automation and gear-exchange status.
- Add a managed-exception safety boundary around the framework update. An unexpected exception triggers best-effort stop of farming, gear exchange, vendor navigation and VNAV, restores BossMod controls, releases TextAdvance control, and backs off before retrying the update loop.

## Preserved behavior

- v0.0.87 dedicated item-level NPC Weapons routing and strict live Item ID validation.
- v0.0.86 repeatable Poetics threshold cycling and effective-threshold diagnostics.
- v0.0.85 direct native Party Finder Commence detection and persistent retries.
- v0.0.84 recovery after a partial exchange runs short of spendable Poetics.

## Important diagnostic scope

This release reduces known high-frequency IPC work and adds exception recovery. It does not establish that a game client crash, T-pose, GPU reset, or Chrome crash was caused by Poetics Factory. Those symptoms still require the corresponding FFXIV/Dalamud logs and Windows reliability / event records to identify their source.

## Validation

Windows .NET 10 / Dalamud API 15 Beta and Testing builds must pass. In-game validation should confirm stable Party Finder commence handling, combat-phase BossMod ownership, vendor exchange, and Stylist completion with no repeated high-frequency IPC or slow-update warnings.
