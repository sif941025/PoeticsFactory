# Development Workflow — Poetics Factory

## Before every task

- [ ] Read `AI_CONTEXT.md`, `docs/HANDOFF.md` and the latest section of `AI_LOG.md`.
- [ ] Confirm active branch and HEAD; main is the legacy v0.0.14 snapshot.
- [ ] Check PR #12 state, recent commits, Actions and release metadata.
- [ ] Inspect the relevant source and all callers before editing.
- [ ] Establish reproduction steps and acceptance criteria.

## Change policy

- Make the smallest safe change.
- Preserve existing behavior, configuration and migration compatibility.
- Do not remove diagnostics or test paths without confirming they are obsolete and checking dependencies.
- Do not change stable/testing distribution metadata casually.
- Do not treat CI green as proof of FFXIV runtime behavior.

## Purchase regression checklist

- [ ] Correct vendor and territory.
- [ ] Correct shop route and Armor/Accessories/Weapons tab.
- [ ] Exact live Item ID and localized name.
- [ ] Correct currency and non-zero exact unit/total price.
- [ ] Reserve and available balance respected.
- [ ] Existing inventory and target quantity correct.
- [ ] Native confirmation matches intended transaction.
- [ ] Retry is bounded; no duplicate confirm after transaction signals change.
- [ ] Inventory increases by expected amount.
- [ ] Poetics decreases by exact expected cost.
- [ ] A skipped item causes overall Failed outcome.
- [ ] AutoDuty remains paused after partial/failed exchange.

## Duty / integration regression checklist

- [ ] Party Duty Finder and NPC Duty Support paths tested separately.
- [ ] Solo in-duty start accepts only the intended duty and blocks multiplayer.
- [ ] TextAdvance IPC released on stop, startup failure, logout and unload.
- [ ] VNAV/BossMod movement ownership is never simultaneous.
- [ ] AutoDuty pause/exchange/resume follows verified outcome.
- [ ] Stylist optional integration cannot resume on incomplete gear acquisition.

## Build and release

- Verify .NET 10 and Dalamud API 15 setup.
- Run restore/build and relevant tests on the active branch.
- Verify project version, assembly version, plugin manifest and package version.
- Inspect complete GitHub Actions logs and packaged ZIP.
- Verify testing tag/release and GuildhestLooper mirror independently.
- Keep Stable and Testing channels separate.
- Update AI_LOG, HANDOFF, ROADMAP and changelog.
- Record live in-game tests separately from CI results.


## Latest version note — 2026-12-16
The mirror manifest currently lists Stable v0.0.52 and Testing v0.0.56. The versioned candidate branch is `feature/intelligent-leveling-duty-ilvl-controller`; verify its HEAD and current source before changing architecture or build assumptions. The v0.0.56 UI refresh is described in the mirror manifest; live game validation remains outstanding.
