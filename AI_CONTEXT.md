# AI Development Context — Poetics Factory

> Read this file first, then `docs/HANDOFF.md`, `AI_LOG.md`, `docs/ARCHITECTURE.md` and the relevant source files.

## Source of truth (verified 2026-12-16)

- Repository: https://github.com/sif941025/PoeticsFactory
- Default branch: `main`; this branch is a legacy embedded snapshot (project version 0.0.14), not the active plugin implementation.
- Active source branch: `fix/vendor-navigation-and-multi-purchase-v0.0.54`.
- Active source HEAD recorded in the canonical AI_LOG: `2775b25dd8364511c63d9e2a9e0d98b933d1231c`.
- Current testing release: `v0.0.54`, tag `testing-v0.0.54`.
- Current stable manifest channel: `v0.0.52`. Do not describe v0.0.54 as stable.
- PR #12 is Open / Draft / not merged; base `staging/poetics-v0.0.52-gear-solo-autoduty`.
- Canonical detailed history: `AI_LOG.md` on `main`. Read its latest active development state before coding.
- Latest v0.0.54 build/package/release workflow: run `49765926919`, succeeded. Artifact `PoeticsFactory-v0.0.54`, SHA-256 `6574932ebbbc7e1546830b00dfeef984f18989e740f0601ce1d068ebc7f72f07`.
- GuildhestLooper mirror/channel verification run `49766517440` succeeded, as recorded in AI_LOG.

## Product

Dalamud plugin for FFXIV The Porta Decumana Poetics farming. Supports Party Duty Finder and NPC Duty Support, gear planning, Poetics exchange, vendor routing, optional AutoDuty bridge, TextAdvance IPC and optional Stylist integration.

## Current technical baseline

- Dalamud API 15; .NET 10; target `net10.0-windows`.
- Active v0.0.54 includes v0.0.53 Automatic Leveling groundwork plus v0.0.54 fixes for Hismena DoM routing, Currency Exchange page selection, multi-item purchase continuation, skipped-item outcome tracking and Enna/vendor navigation diagnostics.
- v0.0.54 is a Testing release. v0.0.52 remains the stable Install/Update channel.
- Live FFXIV validation remains incomplete; CI success is not proof of runtime behavior.

## Critical invariants

1. Never assume `main` contains the active source. Verify branch and HEAD before every change.
2. Never remove existing functionality without tracing callers and dependencies.
3. Validate vendor, territory, exact Item ID/name, currency, non-zero exact price, quantity, reserve, inventory and native confirmation before purchase.
4. Never retry a purchase blindly. Once currency or inventory changes, do not dispatch another confirmation.
5. Count purchase success only after expected inventory increase and exact Poetics decrease.
6. If any selected item is skipped, report the workflow as Failed; do not resume AutoDuty as if all selected gear was acquired.
7. Keep Duty Support and Party Duty Finder paths distinct where game API behavior differs.
8. Keep TextAdvance external control temporary and release on stop, failure, logout and unload.
9. Do not let VNAV and BossMod simultaneously own movement; preserve explicit hand-off.
10. Keep AutoDuty paused after failed/partial exchange. Resume only through the verified completion path or explicit user action.
11. Do not commit credentials, OTP/account data, unredacted logs or crash dumps.

## Required workflow

- Read `AI_LOG.md` and `docs/HANDOFF.md`; inspect current source branch, PR, recent commits and Actions.
- Reproduce/trace the issue; make the smallest safe change.
- Preserve config compatibility and existing features.
- Build/test and inspect full logs; review diff for accidental deletions.
- Separate CI evidence from live-client evidence.
- Update `AI_LOG.md`, `docs/HANDOFF.md`, `docs/ROADMAP.md` and changelog after meaningful changes.
- Report branch, commit, PR, build/test result, live-test status and next step.
