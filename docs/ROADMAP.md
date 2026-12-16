# Roadmap — Poetics Factory

> This is a working backlog, not a claim that items are currently broken. Reconcile against current Issues, PRs, source and in-game test results before changing status.

## Immediate verification

- [ ] Verify active branch HEAD and current version; README on default branch is an older snapshot.
- [ ] Review v0.0.44 purchase-state-machine implementation and latest CI run.
- [ ] Obtain live FFXIV validation of the native confirmation click and exact inventory/Poetics deltas.
- [ ] Verify cross-vendor exchange for all supported gear families and shop categories.
- [ ] Verify TextAdvance External Control acquire/release behavior in real sessions.
- [ ] Verify VNAV-to-BossMod movement hand-off and recovery on stop, timeout and logout.

## Reliability

- [ ] Add/maintain regression tests for transaction state transitions and retry guards.
- [ ] Add tests for stale offers, zero cost, mismatched confirmation, insufficient reserve and already-owned items.
- [ ] Ensure every asynchronous workflow has bounded timeouts and cancellation cleanup.
- [ ] Verify configuration migrations against real prior-version configuration samples.

## Maintenance

- [ ] Keep README, CHANGELOG, plugin manifest and release notes aligned.
- [ ] Keep dependency requirements and optional integrations accurate.
- [ ] Record supported game/API versions and known limitations.
- [ ] Convert confirmed regressions into reproducible tests or GitHub Issues.

## Status vocabulary

- `TODO`: not started.
- `IN_PROGRESS`: actively being implemented.
- `CI_PASS`: automated build/tests pass; not necessarily game-tested.
- `LIVE_TEST_REQUIRED`: requires in-game verification.
- `DONE`: acceptance criteria verified and evidence recorded.
