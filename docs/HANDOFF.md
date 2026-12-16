# Current Development Handoff — Poetics Factory

**Updated:** 2026-12-16  
**Repository:** `sif941025/PoeticsFactory`  
**Active source branch:** `fix/vendor-navigation-and-multi-purchase-v0.0.54`  
**Source HEAD (canonical AI_LOG):** `2775b25dd8364511c63d9e2a9e0d98b933d1231c`  
**PR:** #12 — Open / Draft / not merged; base `staging/poetics-v0.0.52-gear-solo-autoduty`.

## Version status

| Channel | Version | Status |
|---|---:|---|
| Stable Install/Update | 0.0.52 | Remains current stable |
| Testing | 0.0.54 | Latest testing release; do not call stable |

Testing release: https://github.com/sif941025/PoeticsFactory/releases/tag/testing-v0.0.54  
Package: https://github.com/sif941025/PoeticsFactory/releases/download/testing-v0.0.54/poetics-factory-latest.zip  
Package SHA-256 recorded in AI_LOG: `39439472b382ef5f648f3a27974ef0893e513b9d4125b88da8a878b4e4589fc8`.

## CI and distribution verification

- Poetics Factory workflow run `49765926919`: **success**. Restore/build, manifest/DLL verification, package creation, artifact upload, testing tag move and GitHub Release upload all passed.
- Actions artifact `PoeticsFactory-v0.0.54`: 134,326 bytes; SHA-256 `6574932ebbbc7e1546830b00dfeef984f18989e740f0601ce1d068ebc7f72f07`.
- GuildhestLooper mirror/channel verification run `49766517440`: **success**. Stable and Testing metadata are validated independently.
- The current stable channel was not replaced by v0.0.54.

## v0.0.54 changes

- Correct Hismena DoM route for shared magic-class gear by including THM, ACN, CNJ and BLU classification.
- Treat exact live Currency Exchange Item ID as authoritative; retry stale tab state with bounded native tab events.
- Continue processing later selected gear when an individual offer is unavailable; track skipped items and return Failed overall.
- Reopen the same vendor shop for subsequent queued items after a verified purchase.
- Harden Enna/vendor approach with wider player-side clearance, bounded VNAV retries, NPC targetability waits and nearby EventNpc/Base ID diagnostics.
- Retains v0.0.53 Automatic Leveling behavior and limitations.

## Outstanding live-client validation

CI is not game validation. Next test in FFXIV:

1. Enna navigation in Rhalgr's Reach; capture updated plugin/Dalamud logs if NPC resolution or approach fails.
2. Hismena DoM route for Item ID 16381 (Augmented Shire Philosopher's Thighboots).
3. Currency Exchange Armor and Accessories tab switching.
4. Sequential purchases of at least two items from the same vendor.
5. Multi-vendor purchase queue and skipped-item failure outcome.
6. Verify every purchase by both exact Poetics deduction and inventory count increase.
7. Automatic Leveling: verify milestone trigger, AutoDuty pause, exchange, and safe resume. Remember it checks inventory ownership rather than equipped average item level; it does not automatically farm Poetics shortfall.
8. Confirm AutoDuty remains paused after partial/failed exchange.

## Important branch warning

PoeticsFactory `main` and its `PoeticsFactory.csproj` remain the older v0.0.14 embedded snapshot. Do not build or edit `main` as if it were the active v0.0.54 implementation. Use the active source branch above and inspect its current HEAD. `AI_LOG.md` on main is the canonical development history.

## Next action

Continue live testing of v0.0.54 before starting another broad feature change. Record exact game result, item IDs, currency/inventory before-and-after values, logs and screenshots. If a defect is confirmed, fix it on the active source branch, rerun CI, update the testing package and mirror metadata, and refresh this handoff.

## Session update template

```markdown
## YYYY-MM-DD — <task>
- Branch / commit:
- PR:
- Goal:
- Changes:
- Build / Actions:
- Automated tests:
- In-game test:
- Evidence:
- Remaining risks:
- Next step:
```
