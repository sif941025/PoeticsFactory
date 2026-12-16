# Roadmap — Poetics Factory

Status reflects the v0.0.54 handoff as of 2026-12-16. Reconcile against current source, PR and live test evidence before changing status.

## Immediate — reconcile and validate v0.0.56

- [ ] Test Enna NPC resolution and VNAV approach; collect diagnostics on failure.
- [ ] Test Hismena DoM route for shared magic-class gear, especially Item ID 16381.
- [ ] Test Currency Exchange Armor / Accessories page switching.
- [ ] Test sequential purchase of multiple items from one vendor.
- [ ] Test multi-vendor queue, skipped-item tracking and Failed outcome.
- [ ] Verify every purchase using exact Poetics decrease and inventory increase.
- [ ] Test AutoDuty pause and safe resume after fully completed exchange.
- [ ] Confirm AutoDuty remains paused after skipped/failed exchange.

## v0.0.56 version / documentation alignment
- [ ] Confirm `testing-v0.0.56` GitHub Release exists and contains the expected ZIP.
- [ ] Find the v0.0.56 Actions run and verify build, package, tag and release steps.
- [ ] Reconcile `PoeticsFactory.csproj` 0.0.56 with README/CHANGELOG still showing 0.0.55 on the candidate branch.
- [ ] Update canonical `AI_LOG.md` with the current branch, commit, PR, release and in-game test state.

## Automatic Leveling validation

- [ ] Verify job-specific milestones at levels 50, 60, 70, 80 and 90.
- [ ] Verify saved completed-milestone state prevents repeated processing.
- [ ] Verify selected gear plan and ownership checks before exchange.
- [ ] Verify insufficient Poetics stops safely; no automatic shortfall farming is implemented.
- [ ] Verify ownership-based checks are not misrepresented as equipped average item-level checks.
- [ ] Verify Stylist completion / manual resume behavior.

## Reliability and maintenance

- [ ] Add regression tests for transaction retries, zero-price rejection, stale offer, wrong confirmation and partial batch.
- [ ] Add tests for VNAV transient rejection and missing/non-targetable NPC.
- [ ] Add tests for AutoDuty pause/resume on Completed, NoWork and Failed outcomes.
- [ ] Keep README, CHANGELOG, plugin manifest and testing release synchronized.
- [ ] Keep stable v0.0.52 and testing v0.0.54 metadata separate until an intentional stable release.

## Status vocabulary

- `TODO`: not started.
- `IN_PROGRESS`: implementation underway.
- `CI_PASS`: automated build/package passed; not necessarily game-tested.
- `LIVE_TEST_REQUIRED`: requires in-game validation.
- `DONE`: acceptance criteria verified with evidence.
