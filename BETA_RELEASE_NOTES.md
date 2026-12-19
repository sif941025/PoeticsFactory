# Poetics Factory v0.0.80 Beta

## NPC weapon exchange: preserve the selected shop and permit exact-item purchase

- Fix the false-close bug after selecting the NPC's explicit `Allagan Tomestones of Poetics (IL xxx Weapons)` menu option. The game may use the same native `ShopExchangeCurrency` addon for the correct NPC-selected weapon list; the plugin remembers the NPC Weapons route and preserves the resulting window.
- Close a pre-existing Currency Exchange window only when no NPC Weapons route has been selected and the requested weapon is not already present. Reuse an already-open shop if the exact requested Item ID is visible.
- Fix the automatic-purchase start guard: a weapon is allowed on `ShopExchangeCurrency` only if its exact requested Item ID is in the currently visible offers.
- Fix the purchase tick guard with the same exact-item rule. If the target weapon is missing from the active Currency Exchange list, stop with the visible offers in the diagnostic instead of trying to purchase from the wrong page.
- Purchase remains fail-closed. The target Item ID must be present before the normal native confirmation, currency deduction and inventory-delivery checks can proceed.

## Retained behavior

- Armor and accessory Currency Exchange selection is unchanged.
- Existing item quantity, inventory, currency deduction, native confirmation and transaction verification safeguards remain.
- Poetics farming, AutoDuty Leveling, Skippy cutscene safety, BossMod movement ownership and automatic melee Limit Break are unchanged.

## Validation

Windows .NET 10 / Dalamud API 15 build and package verification required. In-game test at Cihanti should select the requested `IL 660 Weapons` NPC option, keep the resulting ShopExchangeCurrency window open, find the exact Dark Knight weapon Item ID, and permit purchase. An unrelated empty Currency Exchange window must still be rejected. Also verify the purchase state machine does not stop when the exact target weapon is present, but does stop when it is absent.
