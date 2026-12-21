# Poetics Factory v0.0.90 Beta

## Never leave the Poetics farming loop paused after an exhausted exchange pass

- When no checked Poetics gear is missing, the threshold handoff now resumes the previously active farming mode automatically instead of asking the player to edit the Gear planner and restart manually.
- When the exchange workflow has visited every configured vendor, any remaining items that were not present in the live shop are recorded as unavailable for this pass. The pass is marked exhausted and farming resumes; those items can be checked again on a later Poetics cycle.
- When a purchase stops because the next item costs more than the spendable Poetics balance, the existing shortfall recovery continues farming and calculates a later retry threshold. If the required target is beyond the 2,000 currency cap, farming still resumes while automatic exchange retries are suppressed to prevent an immediate loop.
- Lifestream teleport requests are now checked against the optional Lifestream.IsBusy IPC before sending. A busy or rejected teleport request is retried every five seconds, up to eight attempts / one minute.
- If Lifestream continues rejecting the next vendor transfer after the retry window, the unfinished vendor route is deferred to the next Poetics cycle. The previous NPC Duty Support or Party Duty Finder mode resumes automatically with a safe retry threshold; the exchange workflow no longer leaves farming permanently paused for a transient teleport rejection.
- Inventory-read failures, logout, missing required plugin dependencies and other safety-critical failures still pause instead of guessing or performing purchases against unverified state.

## Preserved behavior

- v0.0.89 live Gear status vs. historical exchange result separation.
- v0.0.88 10 Hz state-machine scheduling, bounded cross-plugin IPC and managed-exception safe-stop recovery.
- v0.0.87 exact NPC item-level Weapons dialogue routing and strict live Item ID validation.
- v0.0.86 repeatable Poetics threshold cycling.
- v0.0.85 persistent native Party Finder Commence handling.
- v0.0.84 partial-currency-shortfall recovery.

## Validation

Windows .NET 10 / Dalamud API 15 Beta and Testing builds must pass. In-game tests:
1. Reach a threshold with multiple vendor profiles; when Lifestream rejects one transfer, verify it retries and then returns to the previous farming mode if it still cannot transfer.
2. Reach a threshold with no missing checked gear and verify the previous farming mode resumes immediately.
3. Let the workflow visit all vendors with some targets unavailable in live offers; verify the exchange pass is marked exhausted and farming resumes.
4. Allow a purchase to stop on an exact Poetics shortfall and verify farming resumes with a non-looping retry threshold.
