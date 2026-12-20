# Poetics Factory v0.0.87 Beta

## Fix dedicated NPC weapon exchange routing across all Poetics tiers

- When a weapon is selected, prefer the vendor's exact item-level NPC dialogue option (for example, Hismena's "Allagan Tomestones of Poetics (IL 270 Weapons)") over a generic short "Weapons" category entry whenever the dedicated route is visible.
- A generic Weapons dialogue category is treated only as an intermediate menu step. It no longer sets the dedicated weapon-route latch by itself.
- The default Weapons tab in the native Currency Exchange window is never accepted as proof that the vendor's dedicated weapon exchange was opened.
- If the Currency Exchange page is parsed but does not contain the exact requested weapon Item ID, close it and return to the NPC dialogue. The plugin re-resolves the dedicated weapon route rather than waiting on an empty Weapons page or attempting to buy from it.
- The dedicated route is considered valid only after a dedicated NPC option is dispatched and, ultimately, the exact requested Item ID is present in the live offers. Purchase verification remains unchanged.

## Preserved behavior

- v0.0.86 repeatable Poetics farming / exchange threshold cycle.
- v0.0.85 direct native Party Finder Commence detection and persistent retries.
- v0.0.84 recovery after a partial exchange runs short of spendable Poetics.
- Existing Armor and Accessories page handling, vendor navigation, Skippy safety and BossMod safeguards.

## Validation

Windows .NET 10 / Dalamud API 15 Beta and Testing builds must pass. In-game test the level 60 Shire route at Hismena first: confirm it selects the NPC's "IL 270 Weapons" dialogue entry, closes any generic empty Weapons tab, then detects the exact target weapon Item ID in live offers. Repeat the same route check for Ironworks, Scaevan, Cryptlurker and Credendum weapon targets.
