# Poetics Factory v0.0.78 Beta

## Dedicated NPC weapon exchange

- Fix the weapon purchase flow so it does not treat the generic `ShopExchangeCurrency` Currency Exchange window's Weapons tab as the weapon exchange.
- When a weapon is requested and Currency Exchange is open, close that generic window and resume the NPC interaction/dialogue route.
- Prioritize an active `SelectString` / `SelectIconString` NPC menu before processing any open shop window. Select the explicit Weapons exchange category, then resolve the exact Poetics / Item Level route from the next dialogue.
- Route every Main Hand and Off Hand item through the Weapons NPC dialogue option, including level 50 weapons; do not fall back to DoW/DoM armor categories for weapons.
- The shop opener only marks a weapon shop ready after the actual requested Item ID appears in the correct live Item Exchange listing.
- Add a fail-closed guard to automatic purchasing: if a weapon request reaches the generic Currency Exchange UI, do not inspect its Weapons tab or skip the item as unavailable; stop with a clear diagnostic.

## Retained behavior

- Preserve armor/accessory Currency Exchange selection and existing multi-vendor, inventory, currency deduction and purchase-confirmation checks.
- Preserve Poetics farming, AutoDuty Leveling, Skippy cutscene safety, BossMod movement ownership and automatic melee Limit Break.

## Validation

Windows .NET 10 / Dalamud API 15 build and package verification required. In-game testing must confirm that a weapon request dismisses the generic Currency Exchange screen, selects the NPC's explicit Weapons dialogue option, opens the dedicated weapon list, and purchases only after the exact Item ID is present.
