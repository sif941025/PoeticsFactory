# Current Development Handoff — Poetics Factory

**Last initialized:** 2026-12-16  
**Repository:** `sif941025/PoeticsFactory`  
**Branch:** `test/v0.0.21-vnav-vendor-approach`  
**Observed changelog version:** `0.0.44` (2026-12-15)  
**Important:** Re-check branch HEAD, version and latest Actions before relying on these values.

## Current known state

The active-branch changelog records v0.0.44 as a testing build. It describes removal of separate developer-only purchase controls in favor of one production purchase state machine, native registered-event dispatch, readiness checks, bounded confirmation retries, and success verification using both inventory and Poetics balance changes.

The README on `main` describes `main` as an older v0.0.14 snapshot. It must not be treated as the active source branch without first reconciling branches.

## Primary acceptance gate

**Live in-game validation is still required.** CI build/package success does not establish that FFXIV accepts the native confirmation event or that the expected inventory and currency deltas occur.

## Next actions

1. Inspect current branch HEAD and confirm the implementation still matches CHANGELOG v0.0.44.
2. Inspect the latest GitHub Actions run and its complete logs.
3. Review purchase state-machine code and event dispatch path for regressions.
4. Run a controlled in-game test with a single selected missing item and record:
   - vendor and shop category,
   - item ID/name,
   - expected unit/total Poetics,
   - inventory before/after,
   - Poetics before/after,
   - confirmation dialog behavior,
   - plugin log excerpt.
5. If single-item transaction passes, test the multi-vendor queue and stop/recovery behavior.
6. Update this handoff with exact commit, test evidence and remaining blockers.

## Known constraints

- Do not claim automatic purchasing works solely because CI passed.
- The transaction must not confirm zero-price or mismatched dialogs.
- Never send another confirmation after inventory or currency starts changing.
- Preserve reserve and already-owned-item protections.
- Keep TextAdvance ownership scoped and release it on every termination path.
- Do not use old README details from `main` as proof of active-branch behavior.

## Session update template

```markdown
## YYYY-MM-DD — <task>
- Branch / commit:
- Goal:
- Changes:
- Build:
- Automated tests:
- In-game test:
- Evidence (Actions / PR / logs):
- Remaining risks:
- Next step:
```
