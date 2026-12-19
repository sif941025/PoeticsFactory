## [0.0.78] - 2026-12-20 (Public Beta)

- Fix weapon exchange routing: the generic Currency Exchange Weapons tab is not treated as the dedicated weapon exchange.
- Close an open `ShopExchangeCurrency` window for weapon requests and resume NPC SelectString / SelectIconString dialogue handling.
- Process NPC dialogue menus before open-shop handling, choose the explicit Weapons category, and then resolve the exact Poetics / Item Level route.
- Route all Main Hand and Off Hand items to the Weapons dialogue option, including level 50 weapons.
- Mark the shop ready only when the requested weapon Item ID appears in the correct live Item Exchange listing.
- Refuse automatic weapon purchases when only the generic Currency Exchange UI is open; display a clear error rather than skipping or buying from the wrong page.
- Preserve armor/accessory Currency Exchange handling and all existing purchase verification safeguards. Live-client validation required.

## [0.0.77] - 2026-12-19 (Public Beta)

- Fix Poetics weapon exchanges for NPCs that present an intermediate category dialogue. Select the requested Weapons, Armor or Accessories category first, then resolve the exact Poetics tier/Item Level option before waiting for the live shop listing.
- Support generic NPC Poetics exchange parent entries that reveal a second category menu; retain exact tier matching and fail-closed behavior when a menu remains ambiguous.
- Harden the Party Finder Poetics purchase threshold handoff. After the configured threshold (default 1,900) is reached, finish the current duty and leave for the selected-gear exchange even when automatic leave is disabled.
- If a Party Finder duty exits without a completion event after the threshold was reached, start the exchange workflow once the player is confirmed outside the duty instead of stopping without the handoff.
- If no checked missing gear exists at the threshold, pause farming with an actionable message rather than silently restarting and continuing to accumulate Poetics.

undefined