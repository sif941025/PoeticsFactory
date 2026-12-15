# Poetics Factory — Development State

> Last reviewed: 2026-12-15 (Asia/Taipei)
> Repository: https://github.com/sif941025/PoeticsFactory
> This file is the cross-chat handoff source of truth. Read it before changing code, then update it after each meaningful implementation or test milestone.

## 1. Current baseline

- Default branch: `main`
- Latest reviewed commit: `a2fa2422b94482ffbcc7f73b3635a25ee7a8c941`
- Current testing version: `0.0.14`
- Plugin project: `PoeticsFactory.csproj`
- Target framework: `net10.0-windows`
- Dalamud SDK/API: 15
- Manifest: `PoeticsFactory.json`, AssemblyVersion `0.0.14.0`
- Latest related GitHub Actions run inspected: run #51, completed successfully.
- Important: successful CI build/package validation does **not** prove the plugin works in a live FFXIV client. The exchange workflow still needs live-client validation.

## 2. Project purpose

Poetics Factory automates The Porta Decumana Poetics farming workflow for Party Duty Finder and NPC Duty Support. It also plans Poetics gear acquisition and provides NPC Item Exchange profile management.

Core integrations:
- BossMod/VBM for combat behavior and AI.
- vnavmesh for navigation.
- TextAdvance external-control IPC for dialogue/cutscene handling during an active workflow.
- Optional NightmareXIV Stylist gearset refresh.
- Dalamud game data and inventory services for localized item search and ownership counts.

## 3. Current implemented exchange functionality

Relevant source files:
- `MainWindow.cs`
- `ExchangeProfileManager.cs`
- `InclusionShopReader.cs`
- `GameDataCatalog.cs`
- `PluginConfiguration.cs`

Current behavior confirmed from source:
1. A vendor profile records an Event NPC's Territory ID and NPC Base ID.
2. The player walks to the vendor and opens the Item Exchange window manually. The old saved waypoint / VNAV approach controls have been removed from this exchange flow.
3. Item names are searched using the active client language. Item IDs remain internal.
4. The purchase list contains per-item enabled checkboxes and target quantities. Equipment target quantity is fixed at one.
5. The plugin scans inventory through InventoryManager, including equipped and Armory items.
6. The shop reader reads only the currently visible Item Exchange category/subcategory.
7. Developer Mode can request the game's native purchase-confirmation dialog for an item. The user must inspect and confirm the transaction in-game; confirmation is not automatically accepted.
8. A per-item test button and per-visible-listing `Test ×1` controls exist in the current developer UI.

Current constraints:
- The selected vendor must still be the current targeted Event NPC, and the territory must match the saved profile.
- The desired item must be present on the currently visible exchange page; changing the shop category requires another scan.
- The current test path is not a complete batch purchasing feature.
- The README and changelog explicitly state that automatic batch purchasing and automatic confirmation are not implemented.

## 4. Outstanding work from the latest user testing

### P0 — Diagnose and fix Developer Mode purchase tests

User-reported symptoms:
- The selected item visibly exists in the in-game shop, but the plugin does not allow the purchase.
- A purchase/test control appears disabled (greyed out).
- In another test, pressing the expected control did not cause the exchange to proceed.
- The user had difficulty finding the developer controls in the UI.

Source-level findings that must be addressed:
- In `MainWindow.cs`, the per-item test button is disabled when any of these is true: Developer Mode is off, the item is unchecked, the inventory gap is zero, or no matching listing is found on the current shop page.
- The code does not present a clear, persistent reason next to the disabled button. Add explicit reason/status text so the user can see exactly which precondition failed.
- The Developer tools panel is drawn after the entire item list. Move or duplicate its entry point near the top of the Exchange tab so it is discoverable without scrolling through every item.
- `ExchangeProfileManager.TryRequestDeveloperPurchase` refreshes inventory and shop data, validates the saved target NPC, checks missing quantity and currency/reserve, then asks the game to open the native confirmation dialog.
- `InclusionShopReader.cs` currently relies on fixed addon AtkValue offsets: currency balance index 297, entry count index 298, first entry index 300, stride 18, and per-entry field offsets. It requests purchase confirmation through callback action value 14. These runtime assumptions must be verified in the live client before being treated as correct.

Required implementation approach:
1. Make every precondition visible: login state, current target NPC match, territory match, shop-open state, selected page listing match, enabled checkbox, owned/missing count, currency balance, reserve, and requested quantity.
2. Add a clear scan result showing the number of offers detected and the matched selected items, not just a generic success message.
3. Add diagnostic logging for the selected item's Item ID, matched shop row/index, listing quantity limit, cost, inventory count, and the exact rejection reason. Avoid dumping unrelated or excessive client data.
4. Verify the current FFXIV client's addon values and callback behavior against a real live exchange page. Do not change offsets or callback values speculatively.
5. Ensure a successful request visibly reports that the native confirmation was opened; distinguish this from a completed purchase. After the user confirms in-game, rescan inventory and verify the owned count increased.

### P1 — Execute the checked items from Developer Mode

User requirement:
- Developer Mode should offer an obvious way to test the items already checked in the selected profile, rather than requiring the user to discover and click an obscure control for each listing.

Expected behavior to implement:
- Add a clearly labeled action such as `Test checked items`.
- Process only enabled/checked entries in the selected vendor profile.
- For each entry, validate that it is on the visible shop page, calculate the remaining amount, enforce the shop's maximum amount and available currency/reserve, and report skipped items with specific reasons.
- Do not silently claim a purchase completed when only a native confirmation dialog was requested.
- Until a safe multi-confirmation flow is proven in-game, request at most one native confirmation at a time and wait for the user's confirmation plus inventory rescan before advancing. Never queue several dialogs or guess that a transaction completed.

### P1 — Automatic exchange when Poetics reaches the configured threshold/cap

User requirement:
- When the Poetics amount reaches the configured purchase threshold / would otherwise overflow, the workflow should exchange the user-selected checked items.

Important distinction:
- This is the normal farming automation feature, not the same as Developer Mode.
- It is not implemented in v0.0.14. Current source exposes item planning and manual test requests, but no complete automated purchase controller.
- Design it as a guarded state machine: threshold reached → pause/finish current duty safely → verify saved vendor and correct location → open/scan the appropriate exchange page → select a checked item with a remaining quantity → validate spendable currency and shop limits → request one native transaction → verify inventory and currency delta → continue or stop safely.
- Define deterministic item priority and behavior when a selected item is unavailable, already owned, unaffordable, or not on the current page.
- Do not add blind UI clicking or assume the shop page is the correct one. The plugin must have reliable page/category navigation or clearly ask the user to select the page.
- Preserve a configurable reserve and avoid purchasing unselected items.

## 5. Safety and reliability rules for this repository

- Do not overwrite or regress the last working testing build.
- Work on a dedicated feature/fix branch; keep changes narrowly scoped.
- Read the latest source and this file before implementation. Do not assume a previous chat's local code matches GitHub.
- Do not bump the plugin version for every small edit. Bump project, manifest, in-plugin display, changelog, and release metadata together when preparing a new testing build.
- Build with Windows, .NET 10 SDK and Dalamud SDK 15.
- Validate the DLL/manifest/project version consistency and inspect the GitHub Actions result.
- CI success is necessary but not sufficient. Record live-client results separately.
- Never describe a native purchase-confirmation request as a completed purchase.
- After each milestone, update this file with commit SHA, version, build result, tested client language, shop page/vendor, exact test steps, observed result, and any remaining defect.

## 6. Suggested next task

Start with P0: fix Developer Mode discoverability and disabled-state diagnostics, then validate the live Item Exchange reader and native confirmation callback. Do not implement automatic bulk purchasing until the one-item request and post-purchase inventory verification are reliable.

## 7. Handoff prompt for a new chat

"Continue Poetics Factory from the GitHub repository. Read DEVELOPMENT_STATE.md first, inspect the latest main/working branch and relevant source files, verify the current branch and commit, then continue the highest-priority unfinished task. Do not assume CI success means live-client success. Update DEVELOPMENT_STATE.md after the implementation and test milestone."
