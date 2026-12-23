## [0.0.92] - 2026-12-23 (Public Beta)

- Fix Lv.70 Enna vendor discovery after teleport: keep Base ID matching as the primary path, then recover the exact built-in Event NPC by name when the configured primary / alternate IDs are absent. Log the recovered live Base ID and distance instead of waiting indefinitely at the destination aetheryte.
- Add automatic party resurrection acceptance while the local character is unconscious inside a duty. The controller only clicks a fully loaded native Yes button when the SelectYesno prompt text positively identifies a resurrection; unrelated prompts such as returning to the start point remain untouched.
- Add a persisted setting, enabled by default, to turn automatic party resurrection acceptance on or off.

## [0.0.91] - 2026-12-21 (Public Beta)

- Add Moogle Treasure Trove priority mode for Party Duty Finder only. The selected mode is forced to Party Duty Finder, and Poetics balance / purchase thresholds no longer interrupt the duty farm.
- Disable automatic gear exchange and gear purchases while Moogle priority is active, including manual Gear / Exchange actions and AutoDuty gear-exchange startup.
- If a gear exchange / purchase workflow was active when the mode is enabled, stop it and resume the previous paused farm as Party Duty Finder. An active NPC Duty Support run is allowed to finish before switching modes.
- Preserve gear selections, Poetics threshold and reserve settings; disabling the mode restores normal threshold-driven gear exchange behavior.
- Reject enabling Moogle mode while the separate AutoDuty leveling / gear handoff is active rather than interrupting that workflow.

## [0.0.90] - 2026-12-21 (Public Beta)

- Resume the previous NPC Duty Support or Party Duty Finder mode when no checked Poetics gear remains missing; do not leave threshold farming paused for a NoWork result.
- Mark a multi-vendor exchange pass exhausted after every configured vendor has been visited. If some selected items are not available in the live vendor offers for this pass, retain the diagnostic and resume farming so the items can be checked again at a later Poetics threshold.
- Preserve the existing insufficient-currency recovery and ensure farming still resumes when the calculated next purchase target would exceed the 2,000 Poetics cap; suppress automatic exchange retries until the balance falls below the configured trigger to avoid an immediate loop.
- Check Lifestream's optional IsBusy IPC before teleporting. Busy or rejected Lifestream teleport requests are retried every five seconds, up to eight attempts / one minute.
- If the next vendor transfer is still rejected after bounded retries, defer the remaining vendor route to the next Poetics cycle and automatically resume the previous farming mode with a safe retry threshold instead of leaving automation permanently paused.
- Keep safety-critical pauses for logout, unreadable inventory, missing dependencies and other states where purchases or navigation cannot be verified safely.

## [0.0.89] - 2026-12-21 (Public Beta)

- Separate the live farming state from the previous gear-exchange outcome in the Gear tab. Display whether automation is active, the active farming mode, and the current controller status independently from the last exchange result.
- Clearly label Party Duty Finder's queued state as "Queued — waiting for a match" and explain that the Commence prompt appears only after a match is found.
- Keep an insufficient-Poetics result under "Last gear exchange result" so it is not mistaken for the current automation state. When farming has resumed, explicitly show that control has returned to farming.
- Display the current Poetics balance, effective next exchange threshold and missing-selected-gear state in the Gear tab.
- No Duty Finder queue, Commence, farming or exchange state-machine behavior is changed by this UI clarification.

## [0.0.88] - 2026-12-20 (Public Beta)

- Throttle game-state and duty automation processing to 10 Hz rather than every framework frame; preserve the existing internal retry timers for Commence, purchase confirmations and NPC dialogue.
- Limit Skippy public-duty safety IPC polling to 250 ms and Stylist busy-state IPC polling to 500 ms.
- Cache verified BossMod AI configuration states between repeated phase-gate updates. Force a fresh check during the existing 3-second combat preflight to detect external changes.
- Log rate-limited diagnostics when the 10 Hz automation tick exceeds 80 ms, including duty, automation and exchange state.
- Catch unexpected managed exceptions at the framework-update boundary, stop active automation/exchange/navigation, and best-effort restore BossMod, VNAV and TextAdvance ownership with a 5-second retry backoff.

## [0.0.87] - 2026-12-20 (Public Beta)

- Prefer the exact item-level NPC Weapons dialogue option over a generic "Weapons" menu entry for all supported Poetics vendor tiers. A generic category is treated only as an intermediate menu and never marks the dedicated route as selected.
- Reject the default/empty Currency Exchange Weapons page when the exact requested weapon Item ID is not in the live offers. Close the page and return to NPC dialogue instead of waiting on or accepting the wrong shop.
- Mark a dedicated NPC weapon route only after its NPC callback is actually dispatched; the exact requested Item ID must still appear in live offers before the shop is accepted and purchasing can proceed.

## [0.0.86] - 2026-12-20 (Public Beta)

- Fix threshold suppression persisting across successful gear exchanges when the remaining Poetics balance stayed at or above the configured trigger. Every resumed farming run now begins a fresh threshold cycle, and successful exchanges re-arm the threshold unconditionally.
- Gate automatic threshold handoff on the existence of at least one enabled, supported Poetics gear item that is still missing from inventory. Once the selected gear plan is complete, farming can continue without repeated empty vendor trips.
- Show the effective next exchange threshold in the Overview tab. When a currency-shortfall recovery threshold is higher than the configured purchase value, display both values rather than implying the configured threshold is the only active trigger.

## [0.0.85] - 2026-12-20 (Public Beta)

- Start the Party Finder Commence retry timer only after the native ButtonClick event has actually been dispatched. Addon loading, a disabled button, Skippy readiness and missing native event data no longer consume the confirmation time budget.
- Extend the fast retry phase to 15 seconds / 30 successful native click dispatches, then continue slower one-second automatic retries while the live Commence prompt remains open instead of abandoning it after five seconds.
- Inspect a visible native `ContentsFinderConfirm` prompt directly as an additional trigger rather than relying only on queue-state flags that may briefly lag behind the UI.
- Keep queue state Accepted or actual duty entry as the only success confirmation; a dispatched click is never treated as a successful join.
- Throttle repeated diagnostics for missing or ambiguous native ButtonClick events to keep logs readable during retries.

## [0.0.84] - 2026-12-20 (Public Beta)

- When a threshold-triggered multi-vendor gear exchange partially succeeds and then stops due to insufficient spendable Poetics, automatically resume the previous farming mode instead of leaving automation paused.
- Refresh the currency balance and calculate a retry threshold that covers both the configured Poetics purchase threshold and the exact remaining shortfall, including the configured reserve. This prevents immediate vendor retry loops when the balance is still above the normal threshold.
- Re-enter the normal threshold handoff after enough Poetics have been farmed, allowing the remaining selected gear to be purchased in a later exchange pass.
- Keep farming paused with a clear diagnostic if the balance cannot be verified or the required retry target exceeds the 2,000 Poetics cap.

## [0.0.83] - 2026-12-20 (Public Beta)

- Choose the vendor NPC dialogue route from the first enabled item that is actually missing, using the same Weapons → Armor → Accessories priority as the purchase queue. Already-owned weapons can no longer force an armor-only plan into the NPC's Weapons route.
- Carry the exact requested Item ID through VendorNavigationController so the NPC menu is resolved for the intended missing item after Lifestream/VNAV travel.
- When a Currency Exchange purchase closes the native shop between queued items, restart VendorNavigationController for the next item instead of calling InteractWithObject immediately from the player's current position.
- Wait for the active vendor navigation / approach / shop-opening phases before continuing the purchase queue. This avoids failing when the player is outside the 4-yalm direct interaction range after a purchase.
- Preserve the v0.0.82 native ShopExchangeCurrency visibility lock, stale InclusionShop protection, exact Item ID purchase gate, and transaction verification.

## [0.0.82] - 2026-12-20 (Public Beta)

- Give the native `ShopExchangeCurrency` window priority as soon as it becomes visible, even before the addon or its offer data is fully loaded.
- Detect Currency Exchange visibility transitions before the reader's 400 ms cache throttle, so an old InclusionShop snapshot cannot be reused on the frame the weapon exchange window appears.
- While Currency Exchange is visible but not ready, clear stale parsed offers and do not fall back to a still-visible InclusionShop addon.
- Make VendorShopOpener wait on any visible-but-unparsed exchange window, even when a stale SelectString / SelectIconString menu remains visible. No further NPC menu callback or InclusionShop category/subcategory switch is sent during this transition.
- Preserve exact requested Item ID gating, NPC Weapons route state, bounded menu retries and the existing purchase confirmation, Poetics deduction and inventory-delivery verification.
- Armor and accessory page changes remain available after the current vendor's weapon queue item is resolved. Live-client validation required.

## [0.0.81] - 2026-12-20 (Public Beta)

- Retry an NPC Poetics Weapons menu selection when the same menu remains visible. Send at most 3 callbacks at 1.5-second intervals and record the native callback acknowledgement instead of permanently latching the first attempted click.
- Stop automatic NPC re-interaction after any dialogue selection has been sent.
- Expose visibility of the native `ShopExchangeCurrency` / `InclusionShop` addons even before their offer data is ready.
- Wait for visible-but-not-ready exchange addons instead of re-interacting with the NPC, preventing the new shop from being dismissed/replaced by a repeated interaction.
- Accept the weapon shop as ready immediately when the exact requested Item ID appears in live offers, even if a stale NPC menu is still visible.
- Include selected menu option, click attempt count, route flag, addon visibility, reader state and actual offers in vendor-route failure diagnostics.
- Keep exact Item ID purchase gate and native confirmation/currency/inventory transaction verification. Armor/accessory flow unchanged. Live-client validation required.

## [0.0.80] - 2026-12-20 (Public Beta)

- Keep the native `ShopExchangeCurrency` window open after the NPC's explicit Poetics Weapons route is selected; the game can use this same addon for the correct weapon offers.
- Close a pre-existing Currency Exchange window only when no NPC Weapons route has been selected and the requested weapon Item ID is not present. Reuse an already-open shop if the exact target offer is visible.
- Fix automatic purchase startup so it accepts a weapon only when its exact Item ID appears in the currently visible Currency Exchange offers.
- Fix the purchase tick guard with the same exact-item check. Stop with the live offer list in the diagnostic if the requested weapon is absent.
- Require exact Item ID visibility before native purchase confirmation and retain currency/inventory transaction verification.
- Armor/accessory handling and all unrelated farming/combat automation remain unchanged. Live-client validation required.

## [0.0.79] - 2026-12-20 (Public Beta)

- Fix automatic closing of the correct `ShopExchangeCurrency` weapon shop after selecting the NPC's explicit `Allagan Tomestones of Poetics (IL xxx Weapons)` route.
- Track the NPC Weapons menu selection. When that route has been selected, preserve the resulting Currency Exchange addon and inspect its live offer list instead of treating it as an unrelated/stale generic window.
- Continue closing a pre-existing Currency Exchange window only when there is no selected NPC Weapons route and the exact requested weapon is not already visible.
- Reuse an already-open exchange window when the exact requested weapon Item ID is present.
- Improve timeout diagnostics with the selected NPC menu item, route-state flag and live listing information.
- Purchase remains fail-closed until the exact requested Item ID appears in the active shop list. Armor/accessory flow and transaction checks are unchanged. Live-client validation required.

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