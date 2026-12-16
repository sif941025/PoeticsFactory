# Current Development Handoff — Poetics Factory

**Updated:** 2026-12-16  
**Repository:** `sif941025/PoeticsFactory`  
**Latest versioned source candidate:** `feature/intelligent-leveling-duty-ilvl-controller` (project version 0.0.56)  
**Source HEAD:** re-fetch the candidate branch HEAD before editing; the canonical AI_LOG pointer is stale.  
**PR:** v0.0.54 PR #12 is historical/superseded. Find and verify the current PR for the v0.0.56 branch before editing.

## Version status

| Channel | Version | Status |
|---|---:|---|
| Stable Install/Update | 0.0.52 | Current stable channel in mirror manifest |
| Testing | 0.0.56 | Current Testing channel in mirror manifest; not stable |

Testing release: https://github.com/sif941025/PoeticsFactory/releases/tag/testing-v0.0.56
Testing package: https://github.com/sif941025/PoeticsFactory/releases/download/testing-v0.0.56/poetics-factory-latest.zip
The mirror manifest declares TestingAssemblyVersion `0.0.56.0` and points to this asset. Verify the release asset and matching Actions run before reporting checksum or build details.

## CI and distribution verification

- Poetics Factory workflow run `49765926919`: **success**. Restore/build, manifest/DLL verification, package creation, artifact upload, testing tag move and GitHub Release upload all passed.
- Actions artifact `PoeticsFactory-v0.0.54`: 134,326 bytes; SHA-256 `6574932ebbbc7e1546830b00dfeef984f18989e740f0601ce1d068ebc7f72f07`.
- GuildhestLooper mirror/channel verification run `49766517440`: **success**. Stable and Testing metadata are validated independently.
- The current stable channel was not replaced by v0.0.54.

## v0.0.56 current distribution note

The GuildhestLooper mirror manifest describes v0.0.56 as a UI refresh: AutoDuty / Intelligent Leveling becomes the first tab; the header and dependency status are simplified; section explanations move to tooltips; repair settings, automation details, manual gear exchange, Stylist and party messages are grouped into expandable sections. It retains the v0.0.55 duty-driven iLvl gating, minimal Poetics upgrades, Porta Decumana fallback farming and AutoDuty repair integration.

The candidate source branch `feature/intelligent-leveling-duty-ilvl-controller` has `PoeticsFactory.csproj` version `0.0.56`, but its README and CHANGELOG still display v0.0.55. Treat this as a documentation/version mismatch to reconcile. The mirror manifest reports build/package validation passed; no v0.0.56 Actions run ID or asset checksum has yet been independently verified in this handoff.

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

PoeticsFactory `main` and its `PoeticsFactory.csproj` remain the older v0.0.14 embedded snapshot. Do not build or edit `main` as if it were the active plugin implementation. The v0.0.56 versioned candidate is `feature/intelligent-leveling-duty-ilvl-controller`; verify its current HEAD, source files, PR and Actions before making changes. `AI_LOG.md` on main still describes v0.0.54 and is stale relative to the mirror manifest.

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


## 2026-12-16 latest-version correction
The previous handoff incorrectly called v0.0.54 the latest Testing version. Re-reading `GuildhestLooper/main/pluginmaster.json` shows TestingAssemblyVersion `0.0.56.0` and DownloadLinkTesting targeting `testing-v0.0.56`; Stable Install/Update remains v0.0.52. The v0.0.56 manifest changelog describes the UI refresh. Do not install .54 as latest; use the .56 Testing link after verifying its release asset. Reconcile README/CHANGELOG version strings (still .55 on the candidate branch) and update canonical AI_LOG.
