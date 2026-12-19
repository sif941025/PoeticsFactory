# Poetics Factory v0.0.79 Beta

## Fix weapon exchange window closing immediately

- Root cause: after the NPC's explicit `Allagan Tomestones of Poetics (IL xxx Weapons)` menu option was selected, the game could open the correct weapon list using the same `ShopExchangeCurrency` addon as the generic Currency Exchange page. v0.0.78 treated every `ShopExchangeCurrency` window as stale and closed it immediately.
- Track whether the NPC's explicit Weapons category / Poetics weapon-tier / exact weapon-name option was selected during the current vendor route.
- Once that NPC route is selected, keep the resulting `ShopExchangeCurrency` window open and inspect its live offers. Only mark the shop ready when the exact requested Item ID appears.
- Continue closing a pre-existing Currency Exchange window when no NPC Weapons route has been selected and the requested weapon is not present.
- Reuse an already-open Currency Exchange window when its live offer list already contains the exact requested weapon, rather than closing and reopening it.
- Add timeout diagnostics that report whether the NPC Weapons route was selected, the last menu option and the live shop offer list.

## Safety and retained behavior

- Automatic purchasing remains blocked until the exact requested weapon appears in the live shop listings; no purchase is made from an empty or unrelated page.
- Armor and accessory Currency Exchange routing and all transaction verification remain unchanged.
- Poetics farming, AutoDuty Leveling, Skippy cutscene safety, BossMod movement ownership and automatic melee Limit Break remain unchanged.

## Validation

Windows .NET 10 / Dalamud API 15 build and package verification required. In-game test should confirm the NPC's IL660 Weapons dialogue selection opens and leaves its associated `ShopExchangeCurrency` window open, then the exact requested weapon is detected in live offers. Also verify a stale empty Currency Exchange window is still dismissed before a weapon route begins.
