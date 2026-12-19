# Poetics Factory v0.0.82 Beta

## Protect the NPC-selected Weapons exchange page from stale menu and shop state

- Treat a visible native `ShopExchangeCurrency` addon as the active exchange context immediately, even if the addon is still initializing or its AtkValue offer list is not populated.
- Check Currency Exchange visibility changes before the 400 ms reader cache returns. This prevents the previous InclusionShop page snapshot from being mistaken for the newly opened weapon page.
- While Currency Exchange is visible but not ready, clear the old parsed listing state and do not parse or control a stale InclusionShop addon behind it.
- VendorShopOpener now waits whenever any native exchange window is visible but not yet parsed. A leftover SelectString / SelectIconString addon no longer permits another dialogue callback or InclusionShop category/subcategory selection during the shop transition.
- Keep the exact requested Item ID check as the only condition that marks a weapon exchange ready and allows purchase.
- Keep bounded NPC menu retries, existing currency / inventory transaction checks, and Armor / Accessories switching after the weapon item is resolved.

## Validation

Windows .NET 10 / Dalamud API 15 build and package validation runs automatically for this branch. Live-client testing at Cihanti is still required: confirm the NPC's Weapons option opens the weapon exchange, the page remains selected while the addon loads, the requested Item ID appears, and the purchase starts only after that exact live listing is detected. Also retest Armor and Accessories to confirm their normal page switching still works after weapon processing.
