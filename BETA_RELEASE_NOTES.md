# Poetics Factory v0.0.77 Beta

## NPC weapon and category exchange

- Support the NPC's multi-step Poetics dialogue: choose the requested Weapons, Armor or Accessories category when the NPC presents that intermediate menu, then choose the exact Poetics tier/Item Level route.
- If the NPC first presents a generic Poetics exchange entry, select that parent entry and continue with the newly exposed category menu.
- Keep exact Item Level matching for tier-specific routes. If the requested route is ambiguous or unavailable, the plugin refuses to guess and reports the visible menu entries.

## Automatic Poetics threshold handoff

- When the configured Poetics purchase threshold is reached (default 1,900), the Party Finder loop finishes the current duty and transitions to the multi-vendor exchange workflow.
- The threshold handoff now overrides the optional manual-leave preference, so a completed duty cannot remain open indefinitely while the plugin waits for the user to leave.
- If the territory transition happens without a duty-completion event, the threshold handoff still starts after the plugin confirms that the player has exited the duty.
- If there are no checked missing gear targets, farming is paused with a clear message instead of silently resuming and continuing toward the 2,000 cap.

## Safety and validation

- No new queue is submitted after the threshold is reached.
- The exchange workflow still purchases only enabled/missing gear and verifies both item delivery and Poetics deduction.
- Live-client validation is required for the NPC dialogue wording/category transition and the multiplayer Party Finder duty-exit handoff.
