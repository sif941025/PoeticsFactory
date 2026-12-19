# Poetics Factory v0.0.81 Beta

## NPC weapon exchange: retry menu selection and wait for shop loading

- Fix the menu-selection latch that treated the first `FireCallback` dispatch as final. If the same NPC Poetics Weapons option remains visible, re-send that exact menu selection no more than 3 times, at 1.5-second intervals; record the native callback acknowledgement for diagnosis.
- Retry is bounded. If the menu does not advance after 3 attempts, stop sending callbacks and show the still-visible menu option and attempt count instead of leaving an apparently selected menu latched indefinitely.
- Expose whether the native `ShopExchangeCurrency` / `InclusionShop` addon is visible even before its AtkValue offer data is ready.
- While an exchange addon is visible but its listing data is not ready, wait for the shop reader. Do not interact with the NPC again, because a second interaction can dismiss the newly opened shop and reopen the dialogue.
- Once the exact requested weapon Item ID is present in the live Currency Exchange offers, mark the weapon shop ready immediately even if a stale NPC menu addon remains visible.
- Stop retrying NPC interaction once any NPC menu selection has been sent; only the bounded menu-selection retry is allowed during the rest of that vendor route.
- Expand vendor-route failure diagnostics with the last menu option, selection attempt count, Weapons route state, visible-addon state, parser status and actual live offers.

## Retained behavior

- Automatic weapon purchase still requires the exact requested Item ID in the live offers, followed by the normal native confirmation, Poetics deduction and inventory-delivery verification.
- Armor/accessory exchange, farming, AutoDuty handoff, Skippy safety, BossMod movement and automatic melee LB are unchanged.

## Validation

Windows .NET 10 / Dalamud API 15 build and package verification required. In-game test at Cihanti should confirm the `IL 660 Weapons` option advances without reopening the NPC dialogue, the shop remains open while its data loads, the exact weapon offer is detected, and the normal purchase workflow begins. If selection still fails, the plugin should stop after three attempts and expose the callback acknowledgement and offer-reader diagnostics.
