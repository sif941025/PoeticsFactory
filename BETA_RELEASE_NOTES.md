# Poetics Factory v0.0.91 Beta

## Moogle Treasure Trove priority mode — Party Duty Finder only

- Adds a dedicated toggle in the Farming tab: **Prioritize Moogle Treasure Trove tomestones (Party Duty Finder only)**.
- When enabled, the selected farming mode is forced to Party Duty Finder. Starting automation through the UI or `/pf start npc` still uses Party Duty Finder while the mode is active.
- The Poetics purchase threshold, reserve, and selected gear planner are ignored. Reaching any Poetics total does not stop the current duty, prevent re-queueing, or start an exchange.
- All automatic gear-exchange and gear-purchase entry points are blocked while the mode is enabled, including manual start actions from the Gear / Exchange UI and the AutoDuty gear-exchange action.
- If an exchange workflow or purchase queue was running when the mode is enabled, it is stopped and no further purchase callbacks are sent. If the previous farming loop was paused for that exchange, Party Duty Finder is resumed automatically.
- If NPC Duty Support was already active when the mode is enabled, the current duty is allowed to finish. The controller switches to Party Duty Finder at the next safe point outside the NPC duty; it does not abruptly change modes in the middle of an instance.
- The user's gear selections, Poetics trigger, and reserve values are preserved. Turning the mode off restores the normal threshold-driven gear exchange behavior; start automation again or select the desired farming mode.
- If an AutoDuty leveling / gear handoff is already active, enabling Moogle mode is rejected rather than interrupting that separate workflow unsafely. The user's AutoDuty preferences are preserved; its watcher is only suspended while Moogle mode is active and resumes when the mode is turned off.

## Preserved behavior

- v0.0.90 Lifestream retry / deferred vendor route recovery and automatic farming handoff.
- v0.0.89 live Gear status vs. historical exchange result separation.
- v0.0.88 10 Hz state-machine scheduling, bounded cross-plugin IPC and managed-exception safe-stop recovery.
- v0.0.87 exact NPC item-level Weapons dialogue routing and strict live Item ID validation.
- Existing Party Finder Commence handling, duty automation safety gates and Skippy / BossMod integration.

## Validation

Windows .NET 10 / Dalamud API 15 Beta and Testing builds must pass. In-game checks:
1. Enable Moogle priority mode and confirm the selected farming mode is Party Duty Finder.
2. Start through the main button and `/pf start npc`; both must start Party Duty Finder while the mode is on.
3. Set current Poetics above the configured purchase trigger; the current duty must complete and the Party Duty Finder loop must requeue without opening the Gear exchange.
4. Try starting a manual gear exchange / purchase while the mode is on; the request must be rejected.
5. Disable Moogle mode and verify the normal Poetics threshold and gear exchange behavior returns.
