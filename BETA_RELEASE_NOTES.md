# Poetics Factory v0.0.72 Beta

Public Beta hardening release for combat movement ownership.

- Retain the v0.0.71 fix for Party Finder auto-confirmation and correctly scoped Skippy safety gating.
- VNAV is allowed only before combat begins, for a single initial approach.
- If the game reports `ConditionFlag.InCombat` before the player reaches Boss approach range, stop the current VNAV-owned route immediately and release BossMod movement/actions.
- Latch VNAV off for the rest of the duty. Dodges, knockbacks, mechanics, distance changes, target changes and later cutscene/phase gates cannot initiate another VNAV Boss route.
- Later cutscene/phase gates still pause BossMod for safety, then restore BossMod after the existing party cutscene and Skippy checks without another VNAV approach.

Windows .NET 10 / Dalamud API 15 build and live-client verification are required.