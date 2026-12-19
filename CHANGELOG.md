## [0.0.77] - 2026-12-19 (Public Beta)

- Fix Poetics weapon exchanges for NPCs that present an intermediate category dialogue. Select the requested Weapons, Armor or Accessories category first, then resolve the exact Poetics tier/Item Level option before waiting for the live shop listing.
- Support generic NPC Poetics exchange parent entries that reveal a second category menu; retain exact tier matching and fail-closed behavior when a menu remains ambiguous.
- Harden the Party Finder Poetics purchase threshold handoff. After the configured threshold (default 1,900) is reached, finish the current duty and leave for the selected-gear exchange even when automatic leave is disabled.
- If a Party Finder duty exits without a completion event after the threshold was reached, start the exchange workflow once the player is confirmed outside the duty instead of stopping without the handoff.
- If no checked missing gear exists at the threshold, pause farming with an actionable message rather than silently restarting and continuing to accumulate Poetics.

undefined