## [0.0.76] - 2026-12-19 (Public Beta)

- Allow Poetics Factory to attach to an already-running The Porta Decumana Party Finder duty after a disconnect/reconnect or plugin reload. The previous in-duty guard incorrectly rejected every multiplayer party.
- In-duty attach is limited to the supported Porta Decumana instance and Party Finder mode, with no more than four human party members. Other duties and NPC Duty Support in a multiplayer party remain blocked.
- Attaching marks the current duty as already in progress, so the plugin does not issue another queue request, duplicate the entry greeting, or invoke Stylist gearset refresh while the party is fighting.
- Re-arm the BossMod movement/action gate and the Party Finder opening tank wait when attaching. Non-tanks still wait for tank engagement and post-barrier movement; existing cutscene and Skippy checks continue to apply.
- Keep the existing solo Porta Decumana continuation path unchanged.

## [0.0.75] - 2026-12-19 (Public Beta)

- Add a Guildhest Looper-style opening gate to multiplayer Party Finder only. Non-tank players remain stationary while BossMod global AI is paused and the separate VBM AI preset (including automatic targeting) is deactivated.
- Arm party tank movement tracking only after the tank enters combat or the Boss targets the tank; this is used as the in-game confirmation that the opening barrier has cleared. Capture a fresh tank-position baseline only after this signal.
- Do not use a timeout fallback if the party tank object is missing. Continue waiting rather than risk an early approach.
- After the tank advances from the post-barrier baseline, restore global AI and VBM AI while retaining the existing VNAV movement/action and party cutscene safety gates.
- Tank-role players do not enter the non-tank wait. NPC Duty Support mode is unchanged.
- Barrier detection is inferred from tank combat/Boss target state, not a direct visual query of the barrier object. Live multiplayer duty validation is required.

# Changelog

## [0.0.74] - 2026-12-19 (Public Beta)

- Fix automatic melee LB being blocked in valid Duty Finder/Party Finder instances because `ConditionFlag.BoundByDuty` was false while the plugin's own queue state reported the player in content.
- Scope The Porta Decumana using `IDutyState.ContentFinderCondition.RowId == 830`, with TerritoryType 348 as fallback; `BoundByDuty` is no longer required for this feature.
- Display the current duty row and territory if the feature is outside its target scope; include filled/maximum LB bar count while waiting for the first phase-one bar.
- Correct the phase-two UI description to say full party-size gauge (LB2 in this four-player duty), not LB3.
- Preserve the 3-second throttle, 900 ms movement-stability guard, BossMod handoff and shared-gauge duplicate-send latch. Live-client validation remains required.


## [0.0.73] - 2026-12-19 (Public Beta)

- Add optional automatic melee Limit Break for The Porta Decumana, enabled by default and configurable independently.
- Use the highest available melee LB during phase one when at least one full bar is ready; after detecting the intermission, reserve phase-two use for the actual Ultima hard-enrage cast and require the full party-size gauge (LB2 in this four-player duty).
- Resolve the Ultima cast through the English Action sheet instead of guessing a cast action ID.
- Throttle LB evaluation/dispatch attempts to once every 3 seconds. Require 900 ms of player position stability, BossMod combat-control ownership, no VNAV movement ownership, no cutscene and no ongoing player cast before dispatch.
- Verify shared party gauge consumption after dispatch and lock duplicate sends until gauge consumption or an 8-second timeout.
- Retain v0.0.72 VNAV stop-on-combat, Skippy safety and Party Finder commence/cutscene protections. Live-client verification required.


## [0.0.72] - 2026-12-19 (Public Beta)

- Harden VNAV movement ownership: if FFXIV reports `InCombat` before the initial VNAV approach reaches Boss range, stop the current route and hand movement/actions to BossMod immediately.
- VNAV remains disabled for the rest of the duty. Dodges, knockbacks, distance changes and later Boss phases cannot restart Boss pathfinding.
- Retain v0.0.71 Skippy safety-gate and Party Finder auto-confirm fixes. Live-client testing remains required.


## [0.0.71] - 2026-12-19 (Public Beta)

- Fix Party Finder auto-confirmation being blocked when Skippy safety is not required. Only block when `IsPublicDutySafetyRequired && !IsSafeForPublicDuty`.
- Make VNAV perform only one initial Boss approach per duty. After BossMod receives movement control, distance changes, dodges, knockbacks and later phases never re-enable VNAV pathing.
- Re-enable BossMod after subsequent party cutscene/phase safety gates without re-approaching the Boss. Preserve Skippy state handling, native cutscene checks and three-second grace.
- Retain the v0.0.70 Commence retry and native event validation. Live-client testing remains required.


## [0.0.70] - 2026-12-19 (Public Beta)

- Fix Party Finder auto-confirmation by retrying the live Commence button every 500 ms for up to five seconds while the ready popup remains visible.
- Re-fetch the current ContentsFinderConfirm addon/button on each attempt and wait for the button to become enabled.
- Harden native Commence dispatch: validate the owning addon's ButtonClick event, preserve its event payload, and pass initialized AtkEventData.
- Treat a click as an attempt only; acknowledge success through the Duty Finder Accepted queue state or an actual duty/area transition.
- Keep the v0.0.69 Skippy disable/restore integration and party cutscene/BossMod safety behavior unchanged. Live-client validation remains required.



## [0.0.69] - 2026-12-19 (Public Beta)

- Add optional Skippy integration for multiplayer Party Finder safety through its read-only `Skippy.IsEnabled` / `Skippy.GetConfig` IPC and documented `/skippy off` / `/skippy on` commands.
- Persist the original enabled state, verify Skippy is disabled before accepting a multiplayer duty, and restore it after leaving only when it was previously enabled. The restoration lease survives plugin reloads.
- If Skippy is absent, keep the native GroupManager cutscene gate. If it is present but IPC/command state cannot be verified, keep BossMod combat locked.
- Add a Leveling-tab setting/status panel and recommend Skippy as an optional plugin.
- Conservatively apply to every Party Finder group with multiple human players, including premade groups, because the public party API cannot reliably distinguish matched vs premade.
- Increase cutscene-clear grace to 3 seconds and re-check party state immediately before BossMod combat unlock. Stable remains unchanged.


## [0.0.68] - 2026-12-19 (Public Beta)

- Fix missing Level 90 Credendum weapons in the Gear planner by adding the direct-Poetics weapon/shield Item IDs 38691, 40090-40109 and 43632, alongside the existing 40110-40164 armor/accessory IDs.
- Add a combined **Weapons** filter that includes MainHand and OffHand/Shield. Keep the individual Main Hand and Off Hand filters.
- Keep the v0.0.67 Dalamud IGameInventory equipped-item detection and v0.0.66 AutoDuty natural Leveling-stop handoff.
- Public Beta package; live-client visibility and purchase validation are still required.


## [0.0.67] - 2026-12-17 (Testing)

- Use Dalamud IGameInventory as the primary equipped-item source, mapping GameInventoryItem.InventorySlot to gearset slots and comparing BaseItemId; resolve symbolic references through the backing native item address.
- Cross-check and fill with the native EquippedItems container and InventoryManager.EquippedItemsInventoryType.
- Use the unified equipped-slot map in gear planning, already-equipped checks, protected-slot checks, diagnostics and owned-count calculations.
- If the MainHand slot cannot be confirmed, abort the automatic gear plan instead of risking a duplicate purchase/equip action.
- Expand mismatch diagnostics with API/native snapshot counts, container state and exact equipped slot IDs.
- Display the actual assembly version in the plugin header instead of a hard-coded v0.0.62 label.
- Retain v0.0.66 AutoDuty natural Leveling-stop handoff and automatic Support/Trust restoration. Stable v0.0.52 unchanged.


## [0.0.66] - 2026-12-17 (Testing)

- Fix the AutoDuty Leveling → Poetics Factory handoff. Once Intelligent Leveling is armed and has observed an active AutoDuty loop, accept its natural transition to IsStopped=true / IsLooping=false when AutoDuty remains configured as Looping with Support/Trust duty mode.
- If the next level-eligible duty's required iLvl exceeds the unsynced live average and a supported upgrade plan exists, wait for the active duty and queue to clear, then adopt the stopped state and begin gear exchange without sending a duplicate AutoDuty.Stop.
- Preflight Stop/Run/SetConfig recovery IPCs while AutoDuty is still running. If the recovery path is unavailable, do not arm the handoff.
- Preserve the existing queue-pop rescue when Poetics Factory itself stops an active AutoDuty loop, the v0.0.65 EquippedItems scan, and the v0.0.64 automatic Support/Trust Leveling restore.
- Stable v0.0.52 unchanged. Windows build/package CI and live FFXIV integration testing required.


## [0.0.65] - 2026-12-17 (Testing)

- Fix equipment verification when the game inventory count includes an item already equipped but the scan of the 15 Inventory/Armoury containers cannot locate it.
- Scan EquippedItems by each item's native InventoryItem.Slot. If the planned item already occupies the target slot, mark the step complete; never move an item from EquippedItems as if it were in a bag.
- Add InventoryItem.ItemId fallback when GetItemId() returns zero after symbolic-link resolution.
- Report equipped slot matches and unlocated unequipped copy counts in diagnostics.
- Retain v0.0.64 AutoDuty automatic Support/Trust Leveling recovery. Stable v0.0.52 unchanged.


## [0.0.64] - 2026-12-17 (Testing)

- Restore AutoDuty's own automatic Leveling strategy after Poetics gear preparation instead of exposing manual Support/Trust party choices.
- Preflight Stop, Run, SetConfig, GetConfig, IsStopped, IsLooping and ContentHasPath IPCs before sending AutoDuty.Stop. If the installed AutoDuty cannot restore Leveling, do not stop it.
- Restore with a current-level eligible bootstrap territory, call AutoDuty.Run, then call AutoDuty.SetConfig("leveling", "Support") after Run because Run clears LevelingMode. AutoDuty then retains responsibility for choosing Support or Trust based on its own level/Trust roster logic.
- Read and enable AutoDuty's own PreferTrustOverSupportLeveling setting via SetConfig when needed, then verify the setting through GetConfig.
- Preserve v0.0.63 queue handoff, queue-pop race guards and adaptive EXP gear Item 52439 protection.
- Manual Resume now also restores the Support base mode if AutoDuty is already looping, without dispatching a duplicate Run.
- Windows .NET 10 build/package/Release CI passed on final code commit. Stable v0.0.52 unchanged. Live in-game behavior still requires user validation.


## [0.0.63] - 2026-12-17 (Testing)

- Fix the remaining manual AutoDuty gear-exchange path: it now uses the full AutoDuty.Stop IPC instead of `/ad pause`, waits for the route and QueueHelper to stop, and waits for Duty Finder queue withdrawal before opening vendor workflows.
- Add a race guard: if a duty starts while the stop is being confirmed, abandon the exchange and restart AutoDuty for the current duty instead of changing gear inside it.
- Make manual AutoDuty recovery idempotent by checking whether the loop is already running before sending AutoDuty.Run.
- Protect adaptive EXP leveling gear Item 52439 from automatic upgrade selection and replacement by Intelligent Leveling.
- Stable v0.0.52 remains unchanged. Windows build/package CI and live FFXIV validation are required.


## [0.0.62] - 2026-12-17 (Testing)

- Fix AutoDuty continuing to queue the next duty after Poetics Factory requested `/ad pause`. AutoDuty's pause command only changes its route Stage and pauses TaskManager; its independent ActiveHelper QueueHelper remains subscribed to Framework.Update and can continue registering the next duty.
- At the safe outside-duty handoff, Poetics Factory now invokes AutoDuty's public `AutoDuty.Stop` IPC, which sets Stage.Stopped and runs the full StopAndResetALL path, stopping all active helpers including QueueHelper. It then verifies `AutoDuty.IsStopped == true` and `AutoDuty.IsLooping == false` before opening the vendor exchange workflow.
- If a Duty Finder registration is still pending/queued/ready/accepted after AutoDuty stops, call `ContentsFinder.QueueInfo.CancelQueue()` no more than once every two seconds, and wait for the queue state to return to None. Abort safely if it does not clear within 15 seconds.
- Protect the queue-pop race: if the queue enters a duty between the outside-duty check and AutoDuty stop, restart AutoDuty in the current territory and let that duty finish normally; only then make a new safe handoff attempt.
- After all required gear is purchased/equipped and the live average iLvl meets the next level-eligible duty requirement, invoke AutoDuty's public `AutoDuty.Run(territoryType, 0, false)` IPC to restart the same configured Support/Trust duty mode. AutoDuty's `StopAndResetALL` does not clear its selected LevelingModeEnum, so the Leveling choice remains intact; the territory argument is refreshed from current job level + 1.
- If the restart IPC is unavailable or does not set `AutoDuty.IsLooping`, keep AutoDuty stopped and report the failure rather than claiming it resumed. The manual recovery button uses the same controlled restart path after an Intelligent Leveling failure.
- Preserve v0.0.60 incremental one-piece gear upgrades, live UIState average iLvl, adaptive Halone's Earring handling, per-item Poetics shortfall farming, and v0.0.61 native equip verification / Armoury Rings scan.
- The initial CI attempt exposed two unassigned out-variable errors and an IPC subscriber generic signature mismatch; these were corrected. Final Windows build/package CI, release upload and custom pluginmaster validation pending. In-game validation must confirm AutoDuty stops its queue helper and restarts with the selected Leveling mode.


## [0.0.61] - 2026-12-17 (Testing)

- Fix the false "planned item not present in inventory or Armoury Chest" state after an equipment move. The previous verifier indexed EquippedItems.Items[targetSlot] directly and could miss an item that had already moved into its native equipment slot.
- Verify the target slot through InventoryManager.GetInventorySlot(InventoryType.EquippedItems, targetGearsetSlot) and resolve the item's symbolic link and item flags before comparing IDs.
- Scan all relevant Armoury source containers using the container accessor and resolved item IDs. Add InventoryType.ArmoryRings, which stores both ring slots and was missing from the previous source list.
- Log the native MoveItemSlot result and report a more useful distinction when the game's inventory count sees an item but the container scan cannot locate it versus when no copy has been delivered.
- Preserve v0.0.60 incremental one-piece-at-a-time upgrades, next-level duty target selection, game-reported average iLvl as the overall baseline, and adaptive Halone's Earring (Item 52439) handling.
- Windows .NET 10 build/package/release succeeded in run 50043234181; custom pluginmaster validation succeeded in GuildhestLooper run 50043588252. Actual in-game purchase/equip/resume verification remains required.

# Changelog

## [0.0.60] - 2026-12-17 (Testing)

- Replace all-at-once average simulation with an incremental single-slot upgrade loop. When the game's live average iLvl is below the next duty requirement, find the best eligible Poetics replacement for the weakest equipped slot and return exactly one purchase/equip step.
- After each successful exchange, equip the item immediately, re-read the game's live average iLvl, and run the planner again. Continue piece by piece until the next leveling duty's requirement is met; a partial first upgrade is valid progress and must not be rejected because the remaining possible upgrades are still insufficient in aggregate.
- Use the game's live UIState.CurrentItemLevel as the sole overall average baseline. Per-slot Item sheet levels are used only to rank upgrades. Do not reconstruct or validate the full average by summing static sheet item levels.
- Account for dynamically scaled Halone's Earring (Item ID 52439): its static Item sheet iLvl is 690, while its effective item level varies with the character's current job level. Clamp its per-slot comparison value to the standard item-level tier for that character level.
- Select the upcoming leveling duty available at current job level + 1, preparing level 60/70/80/90 characters for the next level's duty using their current level's Poetics gear tier.
- Keep the safe AutoDuty handoff: if outside a duty and the next duty cannot queue due to low iLvl, pause immediately after the queue is clear; if already inside a duty, let it finish before pausing. Resume the same AutoDuty Leveling loop only when the live average meets the next-duty requirement.
- Keep currency shortfall handling per next item: farm The Porta Decumana until that specific item is affordable, exchange/equip it, then continue the incremental check.
- Retain the full game-data candidate scan, no-manual-checkbox purchase target fix, and automatic equipment verification.
- Windows build/package CI and custom pluginmaster validation pending. Live in-game exchange/equip/resume validation remains required.

# Changelog

## [0.0.59] - 2026-12-17 (Testing)

- Fix the equipped average iLvl reconstruction: do not assume `InventoryContainer.Items[arrayIndex]` is indexed by `RaptureGearsetModule.GearsetItemIndex`. Enumerate the EquippedItems container and map each live item by its native `InventoryItem.Slot` value.
- Resolve symbolic EquippedItems references through `InventoryItem.GetLinkedItem()` (up to four links), then call `GetItemId()` on the underlying item so item flags are applied; normalize HQ IDs before looking up the game Item sheet.
- Determine offhand presence from the actual native slot map and calculate the same 12 weighted active gear slots as AutoDuty (excluding the removed belt and soul crystal; double-weight main hand when no offhand exists).
- On a mismatch, show the weighted total, each equipped native slot's item ID, item level and weight so the remaining discrepancy can be diagnosed without guessing.
- Preserve the full-catalogue Poetics candidate scan and v0.0.57 safe between-duty AutoDuty pause / temporary automatic purchase target fixes.
- Windows build/package CI and custom pluginmaster validation are required before distribution; actual live slot mapping and average comparison need in-game verification.

# Changelog

## [0.0.58] - 2026-12-17 (Testing)

- Remove the interactive Gear picker's 100-row display cap from Intelligent Leveling candidate discovery. The automatic planner now scans every game-data item matching the active job and Poetics gear equip level before applying the supported-series filter.
- Replace the generic "no supported Poetics gear subset" status with a precise diagnostic: number of matching Poetics candidates, number of slots that can improve, each slot's current and target iLvl, total weighted gain available, gain required to reach the duty threshold, maximum reachable average iLvl, and slots without a better supported item.
- Report separately when the equipped-items container is not loaded, a current item cannot be resolved, or the game's average iLvl does not match the planner's reconstructed slot total. The planner continues to fail safely rather than issuing an incomplete purchase plan.
- Preserve v0.0.57 fixes: temporary automatic purchase targets are processed without manual Gear checkboxes, and AutoDuty is paused only after the current duty and queue have cleared.
- Windows build/package CI and custom repository metadata verification are required; actual inventory-specific diagnostics and in-game purchase/equip behavior still require FFXIV testing.

## [0.0.57] - 2026-12-17 (Testing)

- Fix the Intelligent Leveling purchase queue so temporary automatic gear targets are recognised throughout purchase processing, inventory verification and vendor shop reopening. Players no longer need to pre-check Intelligent Leveling items in the manual Gear planner.
- Do not issue AutoDuty /ad pause while the player is inside a duty. AutoDuty pause immediately freezes its current route and prevents its normal duty-exit handling; Intelligent Leveling now waits until the current duty finishes and the Duty Finder queue clears.
- Pause AutoDuty only during the safe between-duty window, then re-read the active job level and actual equipped average iLvl and rebuild the minimum-upgrade plan before starting vendor navigation.
- Preserve the complete sequence: calculate required Poetics gear, exchange across the built-in vendors, automatically equip each upgrade, verify the equipped slots and actual average iLvl, and resume the existing AutoDuty Leveling loop only after the requirement is met.
- If the duty-level requirement is already met after the current duty, keep AutoDuty running and skip the exchange.
- Build/package CI and custom plugin-repository metadata verification passed. Actual in-game navigation, vendor purchases, equipping and AutoDuty resume still require live validation.

## [0.0.55] - 2026-12-16 (Development)

- Replace level 50/60/70/80/90 milestone checks with a duty-driven Intelligent Leveling controller. It reads the active job's character level and the game's actual equipped average iLvl, then compares them with the minimum job level and minimum item level of AutoDuty's highest level-eligible leveling duty.
- Add a minimal-upgrade planner that filters Poetics gear by required equip level and active combat job, scores item-level improvement per equipment slot (including two-handed weapon weighting), and selects only enough upgrades to cross the required average iLvl.
- Add temporary per-run purchase targets that do not change the user's saved Gear planner checkbox selections or quantities. Existing vendor navigation, native purchase confirmation, currency deduction checks and inventory delivery verification remain in use.
- Automatically equip planned items from the inventory / Armoury Chest, verify each target slot, then re-read the game's average iLvl. Replan and repeat when the new average still does not meet the current duty requirement.
- When Poetics are insufficient, pause AutoDuty and farm The Porta Decumana (Lv.50) through the existing NPC Duty Support or Party Duty Finder loop until the calculated currency shortfall is covered.
- During Intelligent Leveling Poetics farming, inspect lowest equipped durability between duties and call AutoDuty's `/ad repair` helper at the configurable threshold (default 50%). Resume farming only after equipped durability reaches at least 99%.
- Add configuration version 10 and clarify the distinction between character level, gear equip level, item level and average item level.
- Automated build/CI and in-game validation are still required before treating this development branch as a tested release.

## [0.0.54] - 2026-12-16 (Testing)

- Fix Hismena DoM vendor routing for Poetics equipment shared with base magic classes. Thaumaturge (THM), Arcanist (ACN), Conjurer (CNJ), and Blue Mage (BLU) are included, preventing Augmented Shire Philosopher's Thighboots (Item ID 16381) from being sent to the DoW exchange page.
- Treat the exact live Currency Exchange Item ID as authoritative. When the radio component reports a stale selected state but the target offer is absent, retry the registered native tab event at most twice with a cooldown.
- Continue the purchase queue when one selected Currency Exchange item cannot be exposed. Record the skipped item and continue processing other selected gear instead of aborting the remaining batch.
- Remove the premature stop after a verified Currency Exchange purchase closes its parent shop. Reopen the same vendor's exchange for the next queued item, and advance the cursor only after inventory verification confirms the target quantity.
- Track skipped items across all vendor locations. A batch can continue purchasing other valid items, but any skipped selected item makes the final multi-vendor outcome Failed so AutoDuty is not resumed as though every required item had been acquired.
- Harden vendor navigation with a wider player-side approach point, bounded VNAV retries, NPC targetability waits, and nearby EventNpc/Base ID diagnostics when the expected vendor cannot be found. Enna's built-in Rhalgr's Reach map anchor remains unchanged.
- Build/package CI does not replace in-game validation. Verify Enna navigation, Hismena DoM routing, Armor/Accessories page switching, and every sequential purchase by checking both exact Poetics deduction and inventory increase.


## [0.0.53] - 2026-12-16 (Testing; superseded by 0.0.54)

- Add opt-in Automatic Leveling monitoring for the active combat job at level 50, 60, 70, 80 and 90 Poetics gear milestones.
- Persist the last completed gear milestone so the same level tier is not repeatedly processed.
- Add level- and job-specific gear-plan readiness checks and run the existing verified multi-vendor exchange only for the matching gear tier and active job.
- When missing gear is selected, request AutoDuty pause, wait for the current duty and queue to clear, then start the exchange workflow.
- Keep AutoDuty paused after exchange failures or insufficient currency; resume only through the existing verified completion / Stylist path or explicit user action.
- Add UI setup guidance: select the desired gear items at each gear level in advance, and keep the Gear planner job matched to the active combat job.
- This first implementation checks inventory ownership, not equipped average item level. Automatic farming of a Poetics shortfall is not included; insufficient currency safely stops the exchange for review.
- This branch is CI-only and does not publish a release or move the testing tag. Live in-game validation is required.


## [0.0.52] - 2026-12-16 (Testing)

- Add a global Gear planner action that clears selected items across every saved job, gear level, slot and vendor while preserving per-item target quantities.
- Group combat jobs by tank, healer, melee DPS, physical ranged DPS and magical ranged DPS.
- Fix solo Duty Support continuation when the game reports zero human party-list entries; multiplayer and other duties remain blocked.
- Show the detected ContentFinderCondition ID, TerritoryType ID and human-player count in the blocked status for diagnosis.
- Add an opt-in AutoDuty gear-exchange bridge using AutoDuty's public `/ad pause` and `/ad resume` commands and its `IsLooping` IPC. It only starts outside a duty and an active queue; the player must confirm AutoDuty is actively looping in Leveling mode because the current public IPC cannot read or switch that mode.
- After verified gear purchases, AutoDuty stays paused until Stylist reports a completed gearset refresh or the player equips items and presses Resume AutoDuty.

## [0.0.51] - 2026-12-16 (Testing)

- Fix solo Duty Support start detection: accept The Porta Decumana's TerritoryType ID when the current ContentFinderCondition ID is unset.
- Keep the one-human-player requirement; multiplayer and all other in-progress duties remain blocked.
- Add an in-duty diagnostic log with content ID, territory ID and human party count for future troubleshooting.
- Retain the v0.0.50 bulk gear selection, per-item remaining quantities and owned-gear protection.
- Live in-game confirmation of the Duty Support fallback remains pending.

## [0.0.50] - 2026-12-16 (Testing)

- Allow starting the farming loop during a verified solo run of The Porta Decumana; multiplayer duties and other in-progress duties remain blocked.
- Add select-all and clear-selection actions for the current Gear planner filters.
- Add a remaining-to-acquire quantity for each gear item. Verified inventory delivery reduces the remaining count automatically.
- Add default owned-gear protection: one copy for normal gear and up to two copies for rings. Players can turn it off and request extra copies.
- Preserve saved equipment targets during profile migration so quantities are not reset.
- CI build/package validation does not replace in-game validation of solo-duty continuation, quantities, bulk actions, duplicate protection and ring handling.

## [0.0.49] - 2026-12-16 (Testing)

- Replaced threshold-resume checks against user-facing status strings with explicit multi-vendor workflow outcomes: running, completed, no work, and failed.
- Threshold farming resumes only for the explicit completed or no-work outcomes; failures and cancellations continue to leave farming paused.
- Preserved the v0.0.48 farming loop and the v0.0.47 verified purchase core.
- CI build/package success still does not prove the live farm → threshold → multi-vendor exchange → resume loop; in-game validation remains required.

## [0.0.48] - 2026-12-15 (Testing)

- Fixed the missing continuation after a threshold-triggered multi-vendor gear exchange: the farming controller preserves the previously selected NPC Duty Support or Party Duty Finder mode, releases combat/TextAdvance/VNAV control during vendor travel, and resumes the same mode only after the exchange manager reports that every required vendor has completed.
- A threshold run with no checked missing gear is treated as a successful no-op and automatically resumes farming.
- If the exchange cannot start, fails at a vendor, or is manually cancelled, farming remains paused and reports the exchange state; it does not silently resume with unchecked/unpurchased gear.
- Added a threshold latch: after triggering, the threshold is not triggered again until the live Poetics balance falls below the configured threshold. This prevents an empty exchange from causing a farm/exchange loop after every duty.
- Preserved v0.0.47's validated Currency Exchange request, native confirmation, exact Poetics deduction and inventory-increase verification.

## [0.0.47] - 2026-12-15 (Testing)

- Fixed the Currency Exchange purchase-request gate seen in the user's in-game capture: the game opened the exact item-bearing purchase confirmation while `FireCallback()` returned `false`, but v0.0.46 treated that boolean as a definitive rejection and exited before the automatic confirmation state could run.
- Currency Exchange now records the `FireCallback()` return value for diagnostics but does not use it as the transaction result. The request advances to the existing live-confirmation state, which independently validates the expected item ID, localized item name, Poetics currency text and exact total cost before sending the registered native Yes-button event.
- The callback is still issued only once per purchase request. No automatic repeat of the purchase request was added. Existing bounded Yes-click retries remain gated on the same prompt staying open with no currency or inventory delta.
- Purchase success still requires both the exact Poetics deduction and the target inventory increase. The v0.0.46 native ButtonClick listener validation, full AtkEvent payload and non-null AtkEventData dispatch are retained.
- CI build/package success is not live-client proof. In-game validation is still required to confirm the prompt closes, Poetics decreases and the item enters inventory.

## [0.0.46] - 2026-12-15 (Testing)

- Restored the validated native button-event dispatcher from v0.0.42 after v0.0.44's simplified dispatcher caused a reproducible native crash in `AddonShopExchangeCurrency.ReceiveEvent`.
- The dispatcher now verifies the addon's ReceiveEvent virtual function, walks the button node's registered event chain, and accepts only one non-global `ButtonClick` whose listener belongs to the same addon and whose parameter is valid.
- Copies and preserves the complete `AtkEvent` payload, initializes `AtkEventData eventData = default`, and passes `&eventData` to the listener's `ReceiveEvent`. It no longer calls `addon->ReceiveEvent(...)` with the event data omitted.
- Retains the v0.0.45 `IFramework.Update` execution context and keeps `UiBuilder.Draw` limited to window rendering.
- This restores code that was removed during the v0.0.44 purchase-core cleanup; no NPC navigation, vendor selection, inventory/currency verification or purchasing features were removed in this fix.
- Build/package CI verifies compilation and packaging only. Live in-game validation is still required to confirm the Accessories page switch no longer crashes.

## [0.0.45] - 2026-12-15 (Testing)

- Moved all per-frame game-state work out of `UiBuilder.Draw` and onto Dalamud's `IFramework.Update` event: currency/inventory refresh, vendor travel, NPC/shop state machine, Currency Exchange page selection, purchase confirmation/verification, Stylist updates, vnavmesh ticking and duty automation.
- Kept `UiBuilder.Draw` strictly for `WindowSystem.Draw()`. Native addon event dispatch is no longer initiated from the plugin's ImGui rendering callback.
- This directly addresses the v0.0.44 crash trace: `AddonShopExchangeCurrency.ReceiveEvent` access violation while changing to the Accessories radio tab from the `UiBuilder.Draw` call stack.
- Preserved the v0.0.44 purchase validation, currency/inventory verification, bounded confirmation retry rules, vendor routing and all existing user settings.
- Build/package CI can verify compilation and packaging only. Live testing is still required to confirm the Accessories tab can be switched without crashing on the user's client and that purchases complete correctly.


## [0.0.44] - 2026-12-15 (Testing)

- Removed the separate Developer Tools window, Developer Mode gates, one-item test purchases, live-offer test buttons, VNAV diagnostic button, manual scan/refresh test controls and the unfinished Commands tab/configuration. Kept the production gear planner, vendor routing, automatic exchange and one manual selected-gear workflow action.
- Simplified purchases to one production state machine. The plugin now invokes the event already registered on the actual native button by passing that event pointer directly to the owning Addon's `ReceiveEvent`, matching the ECommons `ClickAddonButton` / Ocean Trip `AtkButtonClicker` call pattern. It no longer filters for `ButtonClick` only or uses a second callback fallback for SelectYesno.
- Added native-addon readiness gates (`LoadedState == Loaded` and `IsFullyLoaded()`) before dispatching Currency Exchange tab, SelectYesno Yes and Item Exchange confirmation events.
- Added bounded native Yes retries: at most three event dispatches, only while the same confirmation remains open and neither inventory nor Poetics has changed. Once either transaction signal moves, the plugin never sends another Yes click.
- Purchase success now requires both the target inventory count to increase by the requested quantity and the live Poetics balance to decrease by the exact expected total cost. A closed dialog or a function returning success alone is never counted as a purchase.
- The manual Gear action and the Poetics threshold now call the same production multi-vendor workflow. No test-only purchase state machine remains.
- CI success verifies compilation and package integrity only. Live in-game validation is still required to prove that FFXIV accepts the native Yes click and that both currency and inventory deltas match.

## [0.0.43] - 2026-12-15 (Testing)

- Fixed Currency Exchange page readiness detection for checked-gear workflows. After refreshing the live offer list, the exact target Item ID now takes precedence over the radio component's `IsSelected` flag; if the target row is present, the page is treated as ready and the purchase engine can start without another synthetic tab click.
- This addresses the v0.0.42 video trace where the Accessories page displayed eight offers and matched target Item ID 8930, but the vendor opener remained in its "waiting for the live offer list to refresh" state while the automatic purchase engine stayed idle.
- The native Yes-button event dispatch from v0.0.42 is retained unchanged. This release still requires in-game validation of the complete purchase and inventory increase.

## [0.0.42] - 2026-12-15 (Testing)

- Fixed the synthetic native click payload: v0.0.41 copied the registered `AtkEvent` but incorrectly cleared `NextEvent`, `StateFlags` and `ReturnFlags` before calling the addon's `ReceiveEvent`. These are native event fields and must remain intact for the addon's own click handler.
- The shared dispatcher now passes an unmodified copy of the exact registered `ButtonClick` event to its owning listener, matching active Dalamud plugin implementations. It still validates the specific enabled component, addon listener, event type, non-global state and unique event registration.
- Added detailed diagnostics for the registered event chain (event type, addon-listener match, global flag and parameter), selected node, component type, event parameter and state/return flags. This distinguishes a missing/ambiguous click registration from a dispatched click whose game action is not acknowledged.
- Applied the same unmodified-event dispatch to Currency Exchange Armor / Accessories radio buttons and the native SelectYesno Yes button.
- Keeps the v0.0.41 fixes: the purchase state machine does not require the NPC to remain targeted after a request, and it reopens the same vendor's exchange after a verified purchase when more queued items remain.
- Exact item ID/name/currency/total-price checks, zero-price rejection, Poetics reserve checks and post-purchase inventory verification remain in place. Purchase callbacks are not automatically resent.
- User confirmed manual mouse-clicking the same native confirmation successfully completes the purchase while plugin automation did not. This is direct evidence that the failure is in the plugin's synthetic click path, not the game transaction. v0.0.42 addresses the event-payload mutation; live validation remains required.

## [0.0.41] - 2026-12-15 (Testing)

## [0.0.39] - 2026-12-15 (Testing)

- Fixed the Currency Exchange confirmation parser to use the real item-bearing `AddonSelectYesno` layout: 16 AtkValues (the generic yes/no layout has 12), not the previously assumed 22.
- Validates the item-bearing marker at value 12, Item ID at value 14 and item name at value 15. Accepts the documented `Item ID + 500,000` collectible encoding only when the localized item name also matches the expected gear.
- Reads visible prompt text from the native `PromptText` node and supports the English Currency Exchange wording `Allagan tomestones of poetics` when the Item sheet's currency name is singular `Allagan Tomestone of Poetics`.
- Fixes the Yes-button dispatch: no longer requires the event type to be exactly `ButtonClick` or mutates a copied AtkEvent. It dispatches the event registered on the actual button node; if that fails, it uses native `SelectYesno.FireCallbackInt(0)` only after item, currency and exact cost checks all pass.
- Applies the same registered-event dispatch improvement to the Currency Exchange Armor / Accessories radio tabs, which can use event kinds other than `ButtonClick`.
- Preserves zero-price rejection, exact expected-price comparison, reserve checks and inventory-increase verification. A failed/mismatched confirmation is never auto-accepted.
- CI success verifies compilation and package integrity only. The user's live test must still verify that the 345-Poetics Armor prompt auto-confirms and inventory increases, then test Accessories separately.

## [0.0.38] - 2026-12-15 (Testing)

- Fixed the Currency Exchange page-resolution stall by reading both supported `ShopExchangeCurrency` AtkValue layouts: standard offsets `1066/456/1310` and the client variant shifted two values earlier `1064/454/1308`.
- The reader compares both candidate offer sets, prioritizes the exact expected Item ID, and scores remaining rows using live game item data and supported Poetics gear mappings. The selected layout's matching callback row index is retained for purchase.
- Currency Exchange status and Dalamud logs now report selected layout, expected Item ID, matching result, and scanned Item IDs/names/costs/callback rows.
- Vendor page-opening timeouts now include target Item ID and parsed live offers. Automatic purchasing stops with explicit diagnostics if a Currency Exchange target cannot be resolved; it no longer silently skips the item.
- Developer Tools now displays Vendor interaction, Purchase engine and Live shop reader states while the global checked-gear workflow runs.
- The v0.0.37 SelectYesno item/name/currency/price validation and zero-cost purchase guard remain in place.
- CI success verifies compilation and package integrity only. The user's current no-purchase scenario must be retested in-game to verify that the correct layout is selected and the transaction is completed.

## [0.0.37] - 2026-12-15 (Testing)

- Fixed the Currency Exchange purchase callback to use the game's observed argument types: `Int 0`, `UInt callback row`, `Int quantity`, with `close=true`. This replaces the previous UInt quantity and non-closing callback that could produce an invalid zero-cost confirmation.
- Added explicit zero-price and duplicate-row rejection to live Currency Exchange scanning and purchase requests. Suspicious zero-cost listings are not submitted.
- Added support for the actual Poetics Currency Exchange `SelectYesno` confirmation flow. Before clicking Yes, the plugin validates the 22-value dialog, expected item ID, localized item name, Poetics currency name and exact total cost against the live offer and requested quantity.
- A confirmation displaying zero Poetics, a different item, an unreadable prompt or a mismatched total is left untouched; the purchase state stops safely rather than confirming it.
- Button dispatch now requires the registered ButtonClick event to belong to the exact addon receiving it, including tab changes and confirmation buttons.
- Automatic purchases, Developer Mode one-item tests and the cross-vendor selected-gear workflow share the same verified confirmation path. Inventory increase is still required before a purchase is reported successful.
- CI success verifies compilation and package integrity only; the corrected live Currency Exchange callback and in-game purchase still require user testing.

## [0.0.36] - 2026-12-15 (Testing)

- Moved the global checked-gear multi-vendor test into the Developer Tools window, directly below the Developer Mode checkbox, with a prominent "TEST ALL CHECKED GEAR — ALL VENDORS" action.
- Displays the full gear-plan item/vendor counts, real-currency warning and live cross-vendor progress in the Developer Tools window; the action changes to a stop button while a workflow is running.
- Retains the Gear-tab entry point as a second location. The existing single-item saved-profile test and current-page live-offer tests remain available below.
- No purchase logic changed from v0.0.35. The multi-vendor workflow still uses real Poetics, respects the reserve, skips owned items and verifies inventory after purchase.
- CI success verifies compilation and package integrity; live-client interaction still needs the user's in-game test.

## [0.0.35] - 2026-12-15 (Testing)

- Implemented threshold-triggered gear exchange: after the current duty exits and no next duty is queued, the farming loop stops and the plugin builds a route from every enabled, missing item in the global Gear checklist.
- Added a cross-vendor workflow for Lv.50/60/70/80/90. It changes the selected built-in vendor, uses Lifestream and VNAV to reach the NPC, opens the correct Poetics shop, purchases the selected missing items, switches Weapons / Armor / Accessories or InclusionShop categories as required, and verifies each inventory increase.
- Added a Gear-tab Developer Mode action to run the same checked-gear exchange workflow immediately, without waiting for the Poetics threshold. The test still spends real Poetics, respects the configured reserve, and skips items already owned.
- Added workflow progress, per-vendor results, and a stop control. Conflicting single-item tests and farming starts are blocked while a cross-vendor exchange is active.
- The farming loop remains stopped after the exchange workflow finishes; the user must manually restart farming.
- CI success verifies compilation and package integrity only. The full multi-vendor workflow and Developer Mode selected-gear test still require live in-game validation on the user's client.

## [0.0.34] - 2026-12-15 (Testing)

- Fixed the vendor-opening path when a built-in vendor profile has no enabled purchase item: the plugin now resolves a representative augmented Poetics item for that vendor level solely to choose the shop route and open the NPC shop. The representative item is not added to the plan and is never purchased.
- Vendor navigation now selects the nearest matching **targetable** Event NPC, preventing an untargetable duplicate/alternate object from being chosen for the approach.
- Explicit vendor interactions now ignore target-mode filters, bypass the camera line-of-sight raycast after range validation, and retry up to four times while no vendor dialogue is open.
- Added interaction diagnostics for the hard-target result and native interaction return value. Live NPC/shop behavior still requires in-game confirmation on the user's client.

## [0.0.33] - 2026-12-15 (Testing)

- Hardened vendor-dialogue selection: levels 60/70/80/90 must match the exact requested item level and job/weapon route; legacy or ambiguous menu entries are rejected instead of falling back to a possibly incorrect offer.
- Retained Auriana's level-50 DoW/DoM route where the native menu has no separate item-level variants.
- Includes the five preconfigured Poetics gear vendors: Auriana (Lv.50 Ironworks, Mor Dhona), Hismena (Lv.60 Shire, Idyllshire), Enna (Lv.70 Scaevan, Rhalgr's Reach), Aymark (Lv.80 Cryptlurker, Eulmore), and Cihanti (Lv.90 Credendum, Radz-at-Han).
- Clarified the UI and documentation: normal automatic purchases and Developer Mode one-item tests click the native Exchange button once, then verify the inventory increase.
- CI build and package checks are required for this release. Hismena, Enna, Aymark and Cihanti still require live in-game validation on the user's client; a successful build does not count as an in-game test.

## [0.0.32] - 2026-12-15 (Testing)

- Vendor dialogue selection now matches the requested equipment's exact ItemLevel as well as its shop role.
- Hismena's legacy iLvl 240 options can no longer be mistaken for augmented Shire iLvl 270; Enna's iLvl 370 cannot be mistaken for Scaevan iLvl 400; Aymark's iLvl 500 cannot be mistaken for Cryptlurker iLvl 530; Cihanti's iLvl 630 cannot be mistaken for Credendum iLvl 660.
- Weapon items at levels 60/70/80/90 select the separate level-specific Weapons Poetics shop route; armor/accessories select the exact DoW or DoM route and then use the appropriate Currency Exchange page.
- Auriana's level 50 route retains the single DoW/DoM menu behavior.
- Retains v0.0.31 automatic Currency Exchange tab selection, Weapons -> Armor -> Accessories queue ordering, native Exchange button click, and inventory verification for Developer Tools tests and normal automatic purchases.

## [0.0.31] - 2026-12-15 (Testing)

- Developer Tools one-item tests now run a confirmation/verification state machine: capture the inventory baseline, request the native exchange dialog, click the actual native Exchange button through its registered UI event, and wait for the requested inventory increase.
- The native purchase confirmation is no longer left waiting for a manual click during a Developer Mode test. Tests remain one item at a time and are guarded against duplicate requests, concurrent normal purchasing, insufficient Poetics, stale offers, and missing inventory verification.
- Added automatic Currency Exchange page selection using the game's registered radio-button nodes: Weapons is the default page, Armor uses node 9, and Accessories uses node 10.
- Normal purchase queues are ordered Weapons -> Armor -> Accessories so the default page is handled first and the shared Currency Exchange UI only moves through the required subsequent tabs.
- All five built-in vendors now use one profile-aware initial item selection path, ordered by shop page and Item ID: Auriana (Ironworks), Hismena (Shire), Enna (Scaevan), Aymark (Cryptlurker), and Cihanti (Credendum).
- NPC dialogue routing chooses DoW or DoM from the selected equipment's job-category data and fails closed if a multi-option menu cannot be uniquely matched; it no longer picks the first Poetics option blindly.
- Verified the five vendor NPC Base IDs and their level-specific Poetics SpecialShop row links against game data. Live in-game validation for levels 60/70/80/90 is still required.

## [0.0.30] - 2026-12-15 (Testing)

- Added support for the separate `ShopExchangeCurrency` addon used by Poetics vendors such as Auriana. The previous reader only watched `InclusionShop`, so the visible Currency Exchange window was incorrectly reported as closed.
- Reads live Currency Exchange offers, item IDs, costs, row indexes and current currency balance using the Currency Exchange AtkValues layout.
- Manual Developer Tools tests now submit the Currency Exchange callback shape `(0, rowIndex, quantity)`; InclusionShop continues using its own `(14, rowIndex, quantity)` callback.
- Vendor shop opener now recognizes Currency Exchange and reports when the requested item is on another category tab. Select Weapons, Armor or Accessories in-game, then scan the current offers.
- Retains v0.0.29 always-accessible Developer Tools and broader manual testing for live Poetics equipment offers. Normal automatic purchasing remains restricted to the curated supported gear series; automatic Currency Exchange tab switching is not yet implemented.

## [0.0.29] - 2026-12-15 (Testing)

- The Developer Tools window can now be opened at all times from the Exchange tab; it is no longer hidden until Developer Mode has been enabled.
- Added a Developer Mode toggle inside the Developer Tools window itself. Test controls display a clear explanation while locked.
- Manual live-offer tests now accept any equipment item currently visible in a built-in Poetics vendor's live Item Exchange page, including accessories not yet included in the curated gear planner Item ID list.
- Live-offer test purchases remain restricted to built-in Poetics vendors and equipment. They open the game's native purchase confirmation for the user to review and confirm manually.
- The normal gear search, saved purchase lists and automatic purchasing remain restricted to the curated supported Poetics gear sets; the broader allowance applies only to explicit Developer Mode live-offer tests.
- Retains v0.0.28 safe player-side vendor approach and actual NPC interaction-range checks.

## [0.0.28] - 2026-12-15 (Testing)

- Fixed the v0.0.27 false-positive direct-interaction condition: being visible on screen no longer counts as being within NPC interaction range.
- Direct NPC interaction is attempted only within 4.0 yalms. The shop opener independently enforces the same range and reports the current distance when too far away.
- When farther away, VNAV now targets a short approach point 2.0 yalms from the NPC on the player's current side of the vendor counter, with a 0.4-yalm stop range, instead of routing to the NPC's actual position behind the counter.
- The final approach can be refined up to three times if a VNAV path ends but the NPC is still outside interaction range; it stops with an explicit message rather than routing around the back of the stall.
- The Developer Mode navigation diagnostic now uses the same front-side approach controller instead of pathing directly to the NPC's coordinates.
- Once the player is within direct-interaction range, the plugin interacts with the live NPC, opens the Poetics exchange, selects the exact InclusionShop category/subcategory and continues the existing verified purchase flow.

## [0.0.27] - 2026-12-15 (Testing)

- Vendor travel now attempts direct interaction immediately when the live NPC is on screen or within direct interaction range.
- VNAV is stopped as soon as the NPC becomes visible; the controller no longer insists on reaching the exact NPC position behind a vendor stall/counter.
- Direct interaction bypasses the line-of-sight check first, with a retry if the dialogue menu does not appear.
- Added live InclusionShop agent inspection using AgentInclusionShop data to find the exact category and subcategory containing each requested Item ID.
- Automatic purchase now switches categories and subcategories per saved item instead of skipping every item not on the currently visible page.
- Once the selected vendor's requested item page is open, normal mode automatically starts the saved Poetics purchase queue; Developer Mode retains manual purchase tests.
- Every purchase still goes through the game's native confirmation and an inventory-count verification before the queue proceeds.
- Auriana's travel anchor remains the user's nearby world position converted to Mor Dhona map coordinates (22.76207, 6.73461).

## [0.0.26] - 2026-12-15 (Testing)

- Adds an Open selected vendor's Poetics shop action to the Exchange tab and Developer Tools.
- Interacts with the selected built-in vendor NPC when within range, then reads the live SelectString/SelectIconString menu and selects the Poetics exchange option for the first enabled missing gear item.
- Chooses DoW, DoM, Other or Special Arms based on the selected equipment slot and job category.
- Retries interaction without line-of-sight checking if the first NPC interaction does not open a menu.
- Waits for the native InclusionShop window and live listing data before allowing the existing purchase tests.
- Keeps the native purchase confirmation safety step; this change does not bypass the game's confirmation dialog.
- Sets Auriana's travel anchor to the nearby player world position supplied by the user (63.04196, 31.288046, -737.54913), converted with Mor Dhona Map 25 to (22.76207, 6.73461). This is used to choose the nearest aetheryte; the final VNAV approach still targets Auriana's live NPC object.

## [0.0.25] - 2026-12-15 (Testing)

- Restricts the gear planner and Exchange search to the five supported augmented Poetics gear series: Ironworks, Shire, Scaevan, Cryptlurker and Credendum.
- Uses Allagan Tomestones of Poetics (currency item ID 28) as the only supported exchange currency.
- Rejects non-Poetics gear when adding items, requesting developer purchases, or running automatic purchases.
- Cleans saved profiles on load: retains valid Poetics gear, migrates it to the correct built-in vendor profile, and removes unsupported gear, other-currency entries and custom/obsolete vendor profiles.
- Removes custom vendor/profile UI so the Exchange workflow stays focused on the built-in Poetics vendors.

## [0.0.24] - 2026-12-15 (Testing)

- Replaced unreliable Aetheryte.Level position extraction with MapMarker-based position lookup, keyed by the aetheryte's DataKey row ID.
- Uses MapMarker DataType 3/4 and the referenced Map SizeFactor/offsets to derive reliable world positions for nearest-aetheryte selection.
- Adds diagnostic counts for valid and resolved aetherytes in territory 963, so missing data is visible in the log.
- Retains Lifestream travel and VNAV approach to the actual live vendor NPC.

## [0.0.23] - 2026-12-15 (Testing)

- Fixed nearest-aetheryte discovery: resolve Aetheryte.Level through Lumina's non-generic RowRef.TryGetValue<Level>() instead of looking for the generic ValueNullable property by reflection.
- Prevents valid standard aetherytes from being silently discarded, including Radz-at-Han in territory 963.
- Retains the v0.0.22 Lifestream transfer and live-NPC VNAV approach flow.

## [0.0.22] - 2026-12-15 (Testing)

- Added one-click travel to the selected built-in Poetics vendor using Lifestream to reach the nearest aetheryte in the destination territory.
- After arriving, locates the actual live Event NPC by Base ID and uses VNAV to approach within interaction range instead of pathing to approximate map coordinates.
- Waits for the destination navmesh and NPC object, and detects arrival, movement failure, timeout, logout, profile changes and manual stop.
- Added normal Exchange-tab controls to start and stop vendor travel.
- Updated the plugin version label, startup log and install manifest to v0.0.22.

## [0.0.21] - 2026-12-15 (Testing)

- Prefer the five built-in Poetics vendor profiles over older manually recorded profiles when the same known NPC is targeted.
- Preserve and migrate existing saved augmented Poetics gear selections into the built-in vendor profiles without requiring users to reselect items.

## [0.0.20] - 2026-12-15 (Testing)

- Added built-in Poetics vendor locations for Ironworks, Shire, Scaevan, Cryptlurker and Credendum equipment.
- Preconfigured the five primary Tomestone of Poetics exchange NPCs: Auriana, Hismena, Enna, Aymark and Cihanti. Each sells the matching standard gear family, including weapons, armor and accessories.
- Gear selections no longer require a manually recorded NPC; each item is routed to the correct built-in vendor profile by gear family and level.
- Added a stable game Item ID catalog for augmented Poetics gear so vendor routing works independently of the client display language; unaugmented legacy gear is excluded from direct-purchase candidates.
- Added built-in map positions and runtime conversion to world coordinates for nearest-aetheryte lookup through Lifestream.
- Preserved manually recorded custom vendor profiles for non-standard exchange items.

## [0.0.19] - 2026-12-15 (Testing)

- Prevents gear checkbox flicker when no vendor profile is selected by disabling selection and showing the required action.
- Keeps add/remove feedback visible instead of losing it on the next UI frame.
- Makes the complete item-name label clickable.

## [0.0.18] - 2026-12-15 (Testing)

- Keeps gear search results stable while adding or disabling selected equipment.
- Uses stable per-item checkbox IDs and displays item names independently of the checkbox control.
- Unchecking an item disables it in the saved gear plan instead of deleting the profile entry.

## [0.0.17] - 2026-12-15 (Testing)

- Fixed gear planner selection so the item name is part of the clickable checkbox label.
- Displays feedback when an item is added to or removed from the selected vendor profile.
- Groups gear search results by item level, highest item level first.

## [0.0.16] - 2026-12-15 (Testing)

- Removed Blue Mage from the standard combat-job gear planner because it is a limited job and does not use the normal Poetics gear progression.
- Added equipment item-level (iLvl) display alongside required character level in gear search results and item suggestions.
- Added a dedicated Developer Tools window, accessible when Developer Mode is enabled.
- Added developer execution controls to scan the live Item Exchange window, refresh game item data, test saved gear/profile entries, and request single-item live-offer confirmations.
- Developer exchange tests continue to use the game's native confirmation dialog and require manual in-game confirmation.

# Changelog

## [0.0.15] - 2026-12-15 (Testing)

- Added normal-mode automatic purchasing for enabled exchange-list items on the currently visible Item Exchange page.
- Automatically requests and confirms the native exchange dialog, then verifies an inventory increase before proceeding to the next purchase.
- Added safeguards for login, selected vendor identity, territory, live shop availability, currency reserve, quantity limits, timeouts and manual stop.
- Keeps Developer Mode separate: its individual test purchases still open the native confirmation without auto-confirming.
- Fixed configuration saves to retain schema version 6.


## [0.0.14] - 2026-12-15 (Testing)

- Removed NPC approach waypoint capture, VNAV navigation and VNAV stop-range controls from exchange profiles. Users walk to the vendor and open its exchange window themselves.
- Added localized item-name search sourced from the active game client language through Dalamud's game data services.
- Kept Item IDs internal to inventory and live-shop matching; no manual ID entry is required in the normal UI.
- Added gear planning filters for combat job, equipment level 50/60/70/80/90 and equipment slot, with per-item checkboxes.
- Equipment target quantity is fixed at one; non-equipment item targets remain configurable.
- Added an InclusionShop reader for the currently open Item Exchange page, including listing IDs, cost, owned quantity, maximum quantity and currency balance.
- Added Developer Mode to scan the visible exchange page and request the game's native purchase confirmation for a selected listing after validating the saved NPC target, live listing, inventory gap and available currency.
- Purchase confirmation is intentionally not auto-accepted in this first developer build. The user must review and confirm each transaction in-game.
- Inventory refreshes include equipped and Armory items and avoid redundant configuration writes when the live offer cost is unchanged.

## [0.0.13] - 2026-12-15 (Testing)

- Added persistent NPC exchange profiles, captured from a currently targeted Event NPC.
- Records Territory ID, NPC Base ID and position, plus a player-captured approach waypoint.
- Added per-profile item targets with item ID, target owned quantity, currency item ID and per-item cost.
- Added inventory-aware missing-quantity and currency-cost estimates.
- Inventory scans include bag inventory, equipped gear and Armory items to avoid planning duplicate gear purchases.
- Added manual VNAV navigation to the saved approach waypoint. Navigation does not interact with NPCs or purchase items.
- Added the v0.0.13 Exchange tab editor and profile selection/removal controls.

## [0.0.9] - 2026-12-15 (Testing)

- Replaced the unconditional TextAdvance `/at y` command with the public external-control IPC.
- TextAdvance dialogue skipping and cutscene skip confirmation are temporarily enabled only during an active farming loop.
- External control is released on stop, failed startup, logout, and plugin unload.
- All unspecified TextAdvance features remain under the user's own configuration.

## [0.0.8] - 2026-12-15 (Testing)

- Fixed the live Poetics balance showing 0 when the character holds tomestones.
- Reads Poetics item ID 28 through InventoryManager.GetInventoryItemCount instead of CurrencyManager.GetItemCount.
- Updated the in-window plugin version label to v0.0.8.

## [0.0.7] - 2026-12-15 (Testing)

- Fixed Duty Support getting stuck before VNAV because it has no normal player-party roster in GroupManager.
- Uses the local player's cutscene-related ConditionFlags in Duty Support, matching BossMod's handling of NPC support parties.
- Reads player-party data through GroupManager.GetGroup(false) and accounts for the local player if its group slot is not ready yet.
- Retains per-member cutscene flags for Party Duty Finder.


## [0.0.6] - 2026-12-15 (Testing)

- Added party-wide cutscene detection using the game's party-member cutscene flag.
- Added a phase-aware Boss approach gate that waits for party cutscenes and a short stable-clear period.
- Added VNAV hitbox-safe Boss approach and explicit BossMod movement/action suppression until VNAV reaches the Boss.
- Repeats the gate and approach when the Boss target changes or another party cutscene begins.
- Added Guildhest Looper's English/Japanese party entry greeting and completion-message presets.
- Added vnavmesh stop ticking so a deferred route stop completes after pathfinding finishes.


## [0.0.5] - 2026-12-15 (Testing)

- Fixed the bundled PoeticsFactory.json AssemblyVersion so it matches the compiled plugin DLL.
- Added CI checks that compare project, DLL, bundled manifest, and pluginmaster versions before publishing.
- Fixed configuration version migration so settings are saved as configuration schema v3.


## [0.0.4] - 2026-12-15 (Testing)

- Implemented a dedicated Duty Support registration loop for The Porta Decumana using the game's Dawn Story agent.
- Added automatic Commence prompt handling, completion, delayed exit, and re-registration for NPC mode.
- Kept NPC Duty Support and Party Duty Finder queue paths separate.
- Added optional NightmareXIV Stylist integration via /stylist all and Stylist.IsBusy IPC.
- Added manual Stylist refresh and optional pre-farming automatic gearset refresh.
- Added timeout handling to avoid endless NPC menu and registration retry loops.


## [0.0.3] - 2026-12-15 (Testing)

- Added automatic commendation selection based on party roles.
- Removed player-name targeting, priority lists, and commendation statistics.
- Added an enable/disable setting and live commendation status.
- Waits for the game's commendation candidate list and checks the selected candidate is consumed before confirming the vote.

## [0.0.2] - 2026-12-15 (Testing)

- Removed the remaining Chinese text from the plugin UI and installer metadata.
- Added a live current Poetics balance display using CurrencyManager and Poetics item ID 28.
- Implemented Party Duty Finder queueing for The Porta Decumana (ContentFinderCondition ID 830).
- Added automatic Duty Finder commence confirmation.
- Added duty completion handling, configurable delayed exit, and automatic re-queue.
- Added runtime checks for BossMod/VBM, vnavmesh, and TextAdvance before starting the party loop.
- Added start/stop controls and /pf start party /pf start npc command behavior.
- NPC Duty Support automation remains not implemented; /pf start npc reports that limitation.

## [0.0.1] - 2026-12-15 (Testing)

- Created Poetics Factory as an isolated subproject alongside Guildhest Looper.
- Added Dalamud API 15 / .NET 10 plugin manifest and project file.
- Added Guildhest Looper-style UI with Overview, Farming, Gear, Exchange, and Commands tabs.
- Added saved settings, including the 1,900 Poetics purchase threshold.
- Added the /pf command entry point.
- Added dependency monitoring for BossMod/VBM, vnavmesh, and TextAdvance.
- Added TextAdvance enable command dispatch when /at becomes available; TextAdvance is not disabled by this plugin.
- Retained role-based commendation settings while excluding player-priority targeting and statistics.
