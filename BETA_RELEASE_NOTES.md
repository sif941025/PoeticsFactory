# Poetics Factory v0.0.83 Beta

## Route NPC dialogue from missing gear and safely reopen between purchases

- The first NPC dialogue option is now chosen from the first selected gear item that is actually missing from inventory, not simply the first enabled item. If the selected weapon is already owned but armor is missing, the vendor route now requests the armor/DoW option instead of opening the dedicated Weapons route.
- Pass the exact target Item ID through vendor navigation and use it after the character arrives at the NPC. This keeps route selection consistent with the automatic purchase queue.
- When the native shop closes after a verified purchase, the queue now sends the next target through the existing Lifestream/VNAV vendor-navigation controller. It no longer tries a direct NPC interaction from wherever the character happens to be standing.
- The purchase state machine waits while travel, VNAV approach or native shop-opening is active, then resumes against the reopened shop.
- Retain v0.0.82's Currency Exchange visibility priority, stale InclusionShop protection, exact Item ID purchase guard and transaction verification.

## Validation

Windows .NET 10 / Dalamud API 15 build and package verification runs for both Beta and Testing. In-game tests should cover: (1) an armor-only missing plan with an already-owned weapon, confirming the NPC selects DoW/Armor rather than Weapons; (2) a mixed weapon+armor plan, confirming weapon-first ordering remains; and (3) a purchase that closes the shop while the player is more than 4 yalms from the NPC, confirming VNAV re-approaches before the next interaction.
