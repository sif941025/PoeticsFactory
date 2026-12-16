# AI Development Context — Poetics Factory

> Read this file first, then read `docs/HANDOFF.md`, `docs/ARCHITECTURE.md`, and the relevant source files before making changes.

## Repository and source-of-truth

- Repository: https://github.com/sif941025/PoeticsFactory
- Active development branch at handoff creation: `test/v0.0.21-vnav-vendor-approach`
- Default branch: `main`. The README on `main` explicitly describes it as an older v0.0.14 snapshot. Do not assume `main` is the active implementation.
- Observed active-branch changelog version: `v0.0.44` (2026-12-15). Verify the branch head, project version, manifest and latest release before every task; this file can become stale.
- GitHub repository and current checked-out branch are authoritative. Chat history is supporting context only.

## Product purpose

Dalamud plugin for the FFXIV The Porta Decumana Poetics farming workflow. Supports Party Duty Finder and NPC Duty Support modes, farming thresholds/reserves, gear planning, vendor routing, Poetics exchange, and optional integrations.

## Current known technical baseline

- Dalamud API 15; target framework `net10.0-windows`.
- Build prerequisites: Windows, .NET 10 SDK and Dalamud SDK/development libraries.
- Runtime integrations documented in README: BossMod/VBM, vnavmesh, TextAdvance External Control IPC; NightmareXIV Stylist is optional. AutoDuty is not a dependency.
- Commands documented: `/pf`, `/pf status`, `/pf start npc`, `/pf start party`, `/pf stop`.
- Current changelog describes a production purchase state machine and multi-vendor exchange workflow. Do not infer that live game transactions are proven merely because CI passes.

## Critical safety and compatibility constraints

1. Never delete, replace, or simplify existing behavior without tracing all callers and documenting the reason.
2. Before purchase actions, validate vendor identity, live offer/item ID, localized item name where available, currency, exact unit/total cost, quantity, reserve threshold, inventory baseline and current dialog.
3. Never submit a zero-price, mismatched, ambiguous, stale or unreadable offer.
4. Do not retry a purchase confirmation blindly. Once currency or inventory changes, do not send another confirmation.
5. Purchase success must be based on verified inventory increase and expected Poetics balance decrease, not merely a callback return value or closed dialog.
6. Keep NPC Duty Support and Party Duty Finder paths distinct where their game APIs/party state differ.
7. Keep TextAdvance control temporary and scoped: acquire only during the intended active loop and release on stop, failed startup, logout and plugin unload. Do not overwrite unrelated user settings.
8. Keep VNAV/BossMod ownership hand-off explicit; avoid simultaneous movement control.
9. A successful build/package is not proof of live-client correctness. Label live tests separately.
10. Do not commit credentials, OTP secrets, account data, personal logs or unredacted crash dumps.

## Required workflow for every task

1. Confirm repository, branch, HEAD commit and working tree assumptions.
2. Read this file, `docs/HANDOFF.md`, relevant architecture notes, current source and recent commits/PRs.
3. Reproduce or identify the issue before editing.
4. Trace the complete execution path and dependent modules. Prefer the smallest safe change.
5. Preserve existing behavior and configuration compatibility; add migration only when necessary.
6. Build and run relevant tests/CI. Inspect the actual logs, not just the green/red badge.
7. Review the diff for unintended deletions, API mismatches and packaging/version drift.
8. Update `docs/HANDOFF.md`, `docs/ROADMAP.md` and `CHANGELOG.md` when the task changes status or behavior.
9. Report exact commit/PR, changed files, build/test result, live-test requirements and known risks.

## Build commands

```powershell
dotnet restore PoeticsFactory.csproj
dotnet build PoeticsFactory.csproj -c Release
```

Confirm the actual project path and workflow files in the active branch before running commands.

## Communication contract

- Be concise but technically complete.
- Do not claim a fix, release, upload or test succeeded unless the corresponding GitHub/tool result confirms it.
- Separate facts, hypotheses and unverified assumptions.
- If blocked, state the exact missing evidence or permission; do not fabricate logs or source contents.
