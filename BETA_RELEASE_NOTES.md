# Poetics Factory v0.0.74 Beta

Fix automatic melee Limit Break being incorrectly blocked by the duty-scope check.

- Root cause: v0.0.73 required `ConditionFlag.BoundByDuty` to be true. The automation's existing duty detection also accepts Duty Finder/Party Finder `QueueState.InContent`, so the LB controller could reject a valid active duty while the player was already fighting The Porta Decumana.
- Identify The Porta Decumana via `IDutyState.ContentFinderCondition.RowId == 830`, with exact `IClientState.TerritoryType == 348` as fallback. `BoundByDuty` is no longer required for this scope check.
- Show the current duty row and territory in the blocked-scope status, and display the current filled/maximum LB bar count when waiting for the first phase-one bar.
- Correct the UI explanation: phase two waits for the full party-size gauge; the expected full-gauge melee action in this four-player duty is LB2, not LB3.
- Preserve the 3-second attempt throttle, 900 ms movement-stability guard, BossMod movement ownership check and shared-gauge pending-action latch.

## Validation

Windows .NET 10 / Dalamud API 15 build and package verification required. Live testing must confirm that Duty Finder/Party Finder now passes the scope gate, phase-one LB fires once the first gauge bar is full, and phase-two waits for the full light-party gauge and Ultima hard-enrage cast.
