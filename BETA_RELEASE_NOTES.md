# Poetics Factory v0.0.86 Beta

## Fix the repeatable Poetics farming / gear exchange cycle

- Re-arm the configured Poetics threshold after a successful gear exchange, even when the remaining currency balance is still above the configured threshold. Starting a new farming run also starts a fresh threshold cycle.
- The threshold handoff now checks whether at least one enabled, supported Poetics gear target is still missing from inventory. If the selected gear plan is already complete, farming continues instead of repeatedly traveling to vendors for an empty purchase.
- The Overview tab now shows the effective next exchange threshold. When a shortfall-recovery threshold temporarily exceeds the configured value, both values are shown so a player can see why the next exchange is waiting.
- Keep the v0.0.84 shortfall-recovery logic: resume the previous farming mode and retry the remaining checked gear at a safe threshold.
- Keep the v0.0.85 direct native Commence prompt detection and persistent Party Finder retries.

## Expected cycle

1. Farm The Porta Decumana until the effective Poetics threshold is reached.
2. Finish the current duty and stop queueing.
3. Exchange enabled gear that is still missing.
4. Resume the previous farming mode after the exchange finishes.
5. Repeat only while enabled Poetics gear remains missing.

## Validation

Windows .NET 10 / Dalamud API 15 Beta and Testing builds must pass. In-game test: with a 1,000 threshold and missing selected gear, confirm farming stops at/above 1,000, purchases checked missing gear, resumes farming, and starts a new cycle when the next exchange threshold is reached. Also verify that no empty vendor trip occurs after all selected items are owned.
