using System.Numerics;
using Dalamud.Game.Inventory;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;

namespace PoeticsFactory;

/// <summary>
/// Persists exchange profiles, performs localized game-data item search,
/// scans inventory, and coordinates guarded automatic Item Exchange purchases.
/// </summary>
internal sealed unsafe class ExchangeProfileManager
{
    private readonly PluginConfiguration configuration;
    private readonly IGameInventory gameInventory;
    private readonly IClientState clientState;
    private readonly ITargetManager targetManager;
    private readonly IPluginLog log;
    private readonly Action saveConfiguration;
    private readonly GameDataCatalog catalog;
    private readonly InclusionShopReader shopReader;
    private readonly PoeticsBalanceReader poeticsBalance;
    private readonly LifestreamTravelService travelService;
    private readonly DependencyMonitor dependencies;
    private readonly VendorNavigationController vendorNavigation;
    private readonly VendorShopOpener vendorShopOpener;
    private readonly Dictionary<uint, int> inventoryCounts = [];
    private DateTime nextInventoryRefreshUtc = DateTime.MinValue;
    private bool inventoryReadFailed;

    private enum AutomaticPurchasePhase
    {
        Idle,
        WaitingForConfirmation,
        WaitingForInventory
    }

    private enum GearWorkflowPhase
    {
        Idle,
        Traveling,
        Purchasing,
        Advancing
    }

    /// <summary>
    /// Stable machine-readable outcome for threshold-driven continuation.
    /// User-facing status text remains descriptive and may change independently.
    /// </summary>
    public enum GearWorkflowOutcome
    {
        NotStarted,
        Running,
        Completed,
        NoWork,
        Failed
    }

    private bool automaticPurchaseRunning;
    private string automaticPurchaseProfileId = string.Empty;
    private List<uint> automaticPurchaseQueue = [];
    private readonly List<string> automaticPurchaseUnavailable = [];
    private int automaticPurchaseCursor;
    private uint automaticPurchaseItemId;
    private int automaticPurchaseQuantity;
    private long automaticPurchaseExpectedCost;
    private int automaticPurchaseBaselineCount;
    private uint? automaticPurchaseBaselinePoetics;
    private int automaticPurchaseClickAttempts;
    private DateTime nextAutomaticPurchaseClickRetryUtc;
    private DateTime automaticPurchaseDeadlineUtc;
    private DateTime nextAutomaticPurchaseTickUtc;
    private AutomaticPurchasePhase automaticPurchasePhase;
    private int automaticPurchaseSuccessCount;
    private uint automaticPurchasePageSwitchItemId;
    private DateTime automaticPurchasePageSwitchDeadlineUtc;
    private bool vendorShopReadyHandled;

    private bool gearWorkflowRunning;
    private GearWorkflowPhase gearWorkflowPhase;
    private List<string> gearWorkflowVendorIds = [];
    private HashSet<uint>? gearWorkflowAllowedItemIds;
    private int gearWorkflowVendorCursor;
    private string gearWorkflowStartError = string.Empty;
    private int gearWorkflowCompletedVendorCount;
    private bool gearWorkflowHadSkippedItems;
    private Dictionary<uint, int>? gearWorkflowTargetQuantities;
    private readonly List<string> gearWorkflowVendorResults = [];

    public bool IsAutomaticPurchaseRunning => automaticPurchaseRunning;
    public bool IsGearWorkflowRunning => gearWorkflowRunning;
    public GearWorkflowOutcome WorkflowOutcome { get; private set; } = GearWorkflowOutcome.NotStarted;
    public int RequiredCurrencyShortfall { get; private set; }
    /// <summary>True after every configured vendor for this exchange pass has been visited.</summary>
    public bool IsExchangePassExhausted { get; private set; }
    /// <summary>True when the remaining vendor route was deferred after Lifestream rejected a teleport request.</summary>
    public bool IsDeferredVendorTravelFailure { get; private set; }
    public int CurrentAverageItemLevel => UIState.Instance() == null ? 0 : UIState.Instance()->CurrentItemLevel;
    public string GearPlanDiagnostic { get; private set; } = "No Intelligent Leveling gear plan has been calculated.";
    public string GearWorkflowStatus { get; private set; } = "No gear exchange workflow has been started.";
    public string AutomaticPurchaseStatus { get; private set; } = "Automatic purchasing is idle.";
    public string Status { get; private set; } = "Built-in Poetics vendor locations are ready. No manual NPC recording is required for standard Poetics gear.";
    public string InventoryStatus { get; private set; } = "Inventory has not been scanned yet.";
    public bool IsVendorNavigationRunning => vendorNavigation.IsRunning;
    public string VendorTravelStatus => vendorNavigation.Status;
    public bool IsVendorShopOpening => vendorShopOpener.IsRunning;
    public string VendorShopOpeningStatus => vendorShopOpener.Status;
    public string LanguageCode => catalog.LanguageCode;
    public bool IsLoggedIn => clientState.IsLoggedIn;
    public IReadOnlyList<ExchangeShopListing> ShopListings => shopReader.Listings;
    public string ShopStatus => shopReader.Status;
    public bool IsShopOpen => shopReader.IsShopOpen;
    public bool IsPurchaseConfirmationOpen => shopReader.IsPurchaseConfirmationOpen;
    public uint ShopCurrencyBalance => shopReader.CurrencyBalance;
    public IReadOnlyList<GameJobOption> Jobs => catalog.Jobs;

    public IReadOnlyList<ExchangeProfile> Profiles => configuration.ExchangeProfiles
        .OrderBy(x => x.IsBuiltInPreset ? 0 : 1)
        .ThenBy(x => x.GearLevel)
        .ThenBy(x => x.VendorRole)
        .ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
        .ToArray();

    public ExchangeProfile? SelectedProfile =>
        configuration.ExchangeProfiles.FirstOrDefault(x => x.Id == configuration.SelectedExchangeProfileId)
        ?? Profiles.FirstOrDefault();

    public int PlannedItemCount => configuration.ExchangeProfiles
        .SelectMany(x => x.Items)
        .Where(x => x.ItemId > 0 && x.Enabled)
        .Select(x => x.ItemId)
        .Distinct()
        .Count();

    public int PlannedVendorCount => configuration.ExchangeProfiles
        .Count(x => x.Items.Any(i => i.ItemId > 0 && i.Enabled));

    /// <summary>
    /// True when at least one checked item in the built-in Poetics vendor profiles
    /// is still missing. Threshold farming must not stop for an empty/already-owned plan.
    /// </summary>
    public bool HasMissingSelectedGear => Profiles
        .Where(profile => profile.IsBuiltInPreset &&
                          profile.CurrencyItemId == PoeticsVendorCatalog.CurrencyItemId)
        .SelectMany(profile => profile.Items)
        .Any(entry => entry.Enabled &&
                      IsSupportedPoeticsEntry(entry) &&
                      GetMissingCount(entry) > 0);

    private const uint ProtectedAdaptiveLevelingGearItemId = 52439;

    private static bool IsProtectedAdaptiveLevelingGear(uint itemId) =>
        itemId == ProtectedAdaptiveLevelingGearItemId;

    public bool CanPlanItem(GameItemRecord item) => PoeticsVendorCatalog.IsSupportedPoeticsGear(item);

    /// <summary>
    /// Selects the smallest number of supported augmented Poetics pieces that can
    /// mathematically close the current average-item-level gap. Character equip level,
    /// per-item item level and displayed average item level remain separate inputs.
    /// </summary>
    public IReadOnlyList<GearUpgradeStep> BuildMinimalGearUpgradePlan(
        int characterLevel,
        string jobAbbreviation,
        int requiredAverageItemLevel)
    {
        GearPlanDiagnostic = "Finding the next Poetics gear piece to upgrade.";

        IReadOnlyList<GearUpgradeStep> Reject(string reason)
        {
            GearPlanDiagnostic = reason;
            log.Warning("Intelligent Leveling gear planner: {Diagnostic}", reason);
            return [];
        }

        if (characterLevel < 50)
            return Reject($"Job level {characterLevel} is below Poetics gear equip level 50.");
        if (requiredAverageItemLevel <= 0)
            return Reject($"The target duty item-level requirement is invalid ({requiredAverageItemLevel}).");

        // The game's live average is authoritative. Do not reconstruct the whole
        // average from Item sheet rows: some equipped items (for example Halone's
        // Earring, Item 52439) have a level-scaled effective item level that differs
        // from the static Item.LevelItem row.
        var currentAverage = CurrentAverageItemLevel;
        if (currentAverage <= 0)
            return Reject("The game has not reported the equipped average item level yet.");
        if (currentAverage >= requiredAverageItemLevel)
        {
            GearPlanDiagnostic = $"Current live average iLvl {currentAverage} already meets the target {requiredAverageItemLevel}.";
            return [];
        }

        var equipLevelTier = characterLevel >= 90 ? 90 :
            characterLevel >= 80 ? 80 :
            characterLevel >= 70 ? 70 :
            characterLevel >= 60 ? 60 : 50;

        var allJobCandidates = catalog.SearchAllEquipmentItems(equipLevelTier, jobAbbreviation);
        var candidates = allJobCandidates
            .Where(item => !IsProtectedAdaptiveLevelingGear(item.ItemId))
            .Where(PoeticsVendorCatalog.IsSupportedPoeticsGear)
            .Where(item => item.ItemLevel > 0)
            .ToArray();
        if (candidates.Length == 0)
            return Reject(
                $"The game-data scan found {allJobCandidates.Count} equipment row(s) for {jobAbbreviation} at equip level {equipLevelTier}, but none matched the supported augmented Poetics gear catalogue.");

        var inventory = InventoryManager.Instance();
        if (inventory == null)
            return Reject($"Found {candidates.Length} supported Poetics item(s), but the game inventory manager is unavailable.");

        var slots = new[]
        {
            (RaptureGearsetModule.GearsetItemIndex.MainHand, "MainHand"),
            (RaptureGearsetModule.GearsetItemIndex.OffHand, "OffHand"),
            (RaptureGearsetModule.GearsetItemIndex.Head, "Head"),
            (RaptureGearsetModule.GearsetItemIndex.Body, "Body"),
            (RaptureGearsetModule.GearsetItemIndex.Hands, "Gloves"),
            (RaptureGearsetModule.GearsetItemIndex.Legs, "Legs"),
            (RaptureGearsetModule.GearsetItemIndex.Feet, "Feet"),
            (RaptureGearsetModule.GearsetItemIndex.Ears, "Ears"),
            (RaptureGearsetModule.GearsetItemIndex.Neck, "Neck"),
            (RaptureGearsetModule.GearsetItemIndex.Wrists, "Wrists"),
            (RaptureGearsetModule.GearsetItemIndex.RingLeft, "FingerL"),
            (RaptureGearsetModule.GearsetItemIndex.RingRight, "FingerR")
        };

        // Use Dalamud's supported inventory snapshot first, with a native
        // EquippedItems cross-check/fallback. Never plan against an empty or
        // unreadable equipment snapshot: that could buy a weapon already worn.
        var equippedItemIdsBySlot = ReadEquippedItemsByNativeSlot(inventory, out var equippedDiagnostic);
        var equippedItemLevelsBySlot = new Dictionary<int, int>();
        var activeSlotIndices = slots.Select(x => (int)x.Item1).ToHashSet();

        var mainHandIndex = (int)RaptureGearsetModule.GearsetItemIndex.MainHand;
        if (!equippedItemIdsBySlot.ContainsKey(mainHandIndex))
            return Reject($"Could not confirm the equipped main-hand slot. No gear purchase will be planned from an incomplete equipment scan. {equippedDiagnostic}");

        foreach (var nativeSlotIndex in activeSlotIndices)
        {
            if (!equippedItemIdsBySlot.TryGetValue(nativeSlotIndex, out var itemId) || itemId == 0)
                continue;

            var item = catalog.FindItem(itemId);
            if (item == null)
                return Reject($"Could not resolve equipped Item ID {itemId} from the game Item sheet (slot {nativeSlotIndex}). {equippedDiagnostic}");

            // Halone's Earring (52439) displays a static Item sheet level of 690,
            // but its effective stats/item level scale with the character's level.
            var currentSlotItemLevel = item.ItemId == 52439
                ? Math.Min(item.ItemLevel, GetStandardTierItemLevelCap(characterLevel, nativeSlotIndex))
                : item.ItemLevel;
            equippedItemLevelsBySlot[nativeSlotIndex] = currentSlotItemLevel;
        }

        var offHandIndex = (int)RaptureGearsetModule.GearsetItemIndex.OffHand;
        var hasOffHand = equippedItemIdsBySlot.TryGetValue(offHandIndex, out var offHandItemId) &&
                         offHandItemId != 0;

        var possibleUpgrades = new List<(GearUpgradeStep Step, int CurrentItemLevel, int WeightedGain)>();
        var slotsWithoutUpgrade = new List<string>();

        foreach (var (gearsetSlot, sheetSlot) in slots)
        {
            var slotIndex = (int)gearsetSlot;
            var currentItemId = equippedItemIdsBySlot.GetValueOrDefault(slotIndex);
            var currentSlotItemLevel = equippedItemLevelsBySlot.GetValueOrDefault(slotIndex);
            if (IsProtectedAdaptiveLevelingGear(currentItemId))
            {
                slotsWithoutUpgrade.Add($"{sheetSlot}: protected adaptive leveling item {currentItemId}, iLvl {currentSlotItemLevel}");
                continue;
            }

            var best = candidates
                .Where(item => item.Slots.Contains(sheetSlot))
                .Where(item => item.ItemLevel > currentSlotItemLevel)
                .OrderByDescending(item => item.ItemLevel)
                .ThenBy(item => item.ItemId)
                .FirstOrDefault();

            if (best == null)
            {
                slotsWithoutUpgrade.Add($"{sheetSlot}: item {currentItemId}, iLvl {currentSlotItemLevel}");
                continue;
            }

            var weight = gearsetSlot == RaptureGearsetModule.GearsetItemIndex.MainHand && !hasOffHand
                ? 2
                : 1;
            var weightedGain = (best.ItemLevel - currentSlotItemLevel) * weight;
            possibleUpgrades.Add((
                new GearUpgradeStep(best.ItemId, sheetSlot, slotIndex, best.ItemLevel),
                currentSlotItemLevel,
                weightedGain));
        }

        if (possibleUpgrades.Count == 0)
        {
            var equippedSummary = string.Join("; ", slotsWithoutUpgrade);
            return Reject(
                $"The live average is {currentAverage}, below the duty requirement {requiredAverageItemLevel}, but no equipped slot has a higher supported Poetics replacement for {jobAbbreviation} / equip Lv.{equipLevelTier}. Supported candidates: {candidates.Length}. Current slots: {equippedSummary}");
        }

        // Upgrade one slot at a time. The next decision is based on the game's
        // actual average after the item is equipped, not a simulated sum of static
        // Item sheet values. This supports dynamic-level items and avoids rejecting
        // partial progress when one purchase alone cannot close the entire gap.
        var nextUpgrade = possibleUpgrades
            .OrderByDescending(x => x.WeightedGain)
            .ThenBy(x => x.CurrentItemLevel)
            .ThenByDescending(x => x.Step.TargetItemLevel)
            .ThenBy(x => x.Step.ItemId)
            .First();

        GearPlanDiagnostic =
            $"Next upgrade: {nextUpgrade.Step.SheetSlotName} item {nextUpgrade.Step.ItemId}, iLvl {nextUpgrade.CurrentItemLevel} → {nextUpgrade.Step.TargetItemLevel} (+{nextUpgrade.WeightedGain} weighted). Live average {currentAverage}; target {requiredAverageItemLevel}. {possibleUpgrades.Count} slot(s) can still improve. Buy/equip this one piece, then re-read the live average and plan again.";
        log.Information("Intelligent Leveling next-piece plan: {Diagnostic}", GearPlanDiagnostic);

        return [nextUpgrade.Step];
    }

    private static int GetStandardTierItemLevelCap(int characterLevel, int nativeSlotIndex)
    {
        var isMainHand = nativeSlotIndex == (int)RaptureGearsetModule.GearsetItemIndex.MainHand;
        return characterLevel switch
        {
            >= 100 => isMainHand ? 795 : 790,
            >= 90 => isMainHand ? 665 : 660,
            >= 80 => isMainHand ? 535 : 530,
            >= 70 => isMainHand ? 405 : 400,
            >= 60 => isMainHand ? 275 : 270,
            _ => isMainHand ? 135 : 130
        };
    }

    private static bool TryResolveInventoryItemId(InventoryItem* inventoryItem, out uint itemId)
    {
        itemId = 0;
        if (inventoryItem == null)
            return false;

        var resolvedItem = inventoryItem;
        var linkDepth = 0;
        while (resolvedItem != null && resolvedItem->IsSymbolic && linkDepth < 4)
        {
            resolvedItem = resolvedItem->GetLinkedItem();
            linkDepth++;
        }

        if (resolvedItem == null || resolvedItem->IsSymbolic)
            return false;

        itemId = NormalizeItemId(resolvedItem->GetItemId());
        if (itemId == 0)
            itemId = NormalizeItemId(resolvedItem->ItemId);
        return itemId > 0;
    }

    private static bool TryGetGameInventoryItemId(GameInventoryItem item, out uint itemId)
    {
        itemId = 0;
        if (item.IsEmpty)
            return false;

        // Resolve the backing native inventory item first so symbolic links are
        // followed exactly as they are in the native EquippedItems container.
        var address = item.Address;
        if (address != 0 &&
            TryResolveInventoryItemId((InventoryItem*)address, out itemId))
            return true;

        itemId = NormalizeItemId(item.BaseItemId);
        return itemId > 0;
    }

    /// <summary>
    /// Reads equipped gear using Dalamud's public IGameInventory API first,
    /// keyed by GameInventoryItem.InventorySlot (GearsetItemIndex values).
    /// The native EquippedItems container fills missing slots and resolves
    /// symbolic links if the public snapshot did not expose the item ID.
    /// </summary>
    private Dictionary<int, uint> ReadEquippedItemsByNativeSlot(
        InventoryManager* inventory,
        out string diagnostic)
    {
        var equippedBySlot = new Dictionary<int, uint>();
        var apiEntryCount = 0;
        var apiOccupiedCount = 0;
        var apiResolvedCount = 0;
        var apiReadError = string.Empty;
        var nativeContainerLoaded = false;
        var nativeContainerSize = 0;
        var nativeContainerType = InventoryType.EquippedItems;

        try
        {
            var snapshot = gameInventory.GetInventoryItems(GameInventoryType.EquippedItems);
            apiEntryCount = snapshot.Length;
            foreach (var equippedItem in snapshot)
            {
                if (equippedItem.IsEmpty)
                    continue;

                apiOccupiedCount++;
                if (!TryGetGameInventoryItemId(equippedItem, out var itemId) || itemId == 0)
                    continue;

                apiResolvedCount++;
                equippedBySlot[(int)equippedItem.InventorySlot] = itemId;
            }
        }
        catch (Exception ex)
        {
            apiReadError = ex.Message;
            log.Warning(ex, "Dalamud IGameInventory could not read EquippedItems.");
        }

        if (inventory != null)
        {
            nativeContainerType = inventory->EquippedItemsInventoryType;
            if (nativeContainerType == InventoryType.Invalid)
                nativeContainerType = InventoryType.EquippedItems;

            var types = new HashSet<InventoryType>
            {
                InventoryType.EquippedItems,
                nativeContainerType
            };

            foreach (var type in types)
            {
                var container = inventory->GetInventoryContainer(type);
                if (container == null || !container->IsLoaded)
                    continue;

                nativeContainerLoaded = true;
                nativeContainerSize = Math.Max(nativeContainerSize, container->Size);
                for (var arrayIndex = 0; arrayIndex < container->Size; arrayIndex++)
                {
                    var equippedItem = container->GetInventorySlot(arrayIndex);
                    if (equippedItem == null)
                        continue;

                    var slotIndex = (int)equippedItem->Slot;
                    if (slotIndex is < 0 or > 13 || equippedBySlot.ContainsKey(slotIndex))
                        continue;

                    if (TryResolveInventoryItemId(equippedItem, out var itemId) && itemId > 0)
                        equippedBySlot[slotIndex] = itemId;
                }
            }
        }

        diagnostic =
            $"IGameInventory EquippedItems entries={apiEntryCount}, occupied={apiOccupiedCount}, resolved={apiResolvedCount}; " +
            $"native type={nativeContainerType}, loaded={nativeContainerLoaded}, size={nativeContainerSize}, " +
            $"resolved gear slots={equippedBySlot.Count}" +
            (string.IsNullOrWhiteSpace(apiReadError) ? string.Empty : $"; API error={apiReadError}");
        return equippedBySlot;
    }

    private bool TryGetEquippedItemIdInNativeSlot(
        InventoryManager* inventory,
        int nativeSlotIndex,
        out uint itemId)
    {
        var equipped = ReadEquippedItemsByNativeSlot(inventory, out _);
        return equipped.TryGetValue(nativeSlotIndex, out itemId);
    }

    private List<int> FindEquippedNativeSlots(InventoryManager* inventory, uint itemId)
    {
        if (itemId == 0)
            return [];

        var equipped = ReadEquippedItemsByNativeSlot(inventory, out _);
        return equipped
            .Where(pair => pair.Value == itemId)
            .Select(pair => pair.Key)
            .OrderBy(slot => slot)
            .ToList();
    }

    public bool IsGearUpgradeEquipped(GearUpgradeStep step)
    {
        var inventory = InventoryManager.Instance();
        return TryGetEquippedItemIdInNativeSlot(
                   inventory,
                   step.TargetGearsetSlotIndex,
                   out var equippedItemId) &&
               equippedItemId == step.ItemId;
    }

    public bool TryEquipGearUpgrade(GearUpgradeStep step, out string message)
    {
        message = string.Empty;
        if (IsProtectedAdaptiveLevelingGear(step.ItemId))
        {
            message = $"Item {step.ItemId} is protected adaptive leveling gear and cannot be automatically equipped over another item.";
            log.Warning("Blocked an automatic equip request for protected adaptive leveling item {ItemId}.", step.ItemId);
            return false;
        }

        if (IsGearUpgradeEquipped(step))
        {
            message = $"Already equipped: {step.ItemId} in {step.SheetSlotName}.";
            return true;
        }

        var inventory = InventoryManager.Instance();
        if (inventory == null)
        {
            message = "Inventory manager is unavailable; cannot equip the planned item.";
            return false;
        }

        var hasCurrentSlotItem = TryGetEquippedItemIdInNativeSlot(
            inventory,
            step.TargetGearsetSlotIndex,
            out var currentSlotItemId);
        if (hasCurrentSlotItem && IsProtectedAdaptiveLevelingGear(currentSlotItemId))
        {
            message = $"Target slot {step.SheetSlotName} contains protected adaptive leveling item {currentSlotItemId}; automatic replacement was blocked.";
            log.Warning("Blocked automatic replacement of protected adaptive leveling item {ItemId} in slot {Slot}.",
                currentSlotItemId, step.SheetSlotName);
            return false;
        }

        InventoryType[] sourceContainers =
        [
            InventoryType.Inventory1, InventoryType.Inventory2,
            InventoryType.Inventory3, InventoryType.Inventory4,
            InventoryType.ArmoryMainHand, InventoryType.ArmoryOffHand,
            InventoryType.ArmoryHead, InventoryType.ArmoryBody,
            InventoryType.ArmoryHands, InventoryType.ArmoryLegs,
            InventoryType.ArmoryFeets, InventoryType.ArmoryEar,
            InventoryType.ArmoryNeck, InventoryType.ArmoryWrist,
            InventoryType.ArmoryRings
        ];

        var scannedContainers = 0;
        var unresolvedSymbolicItems = 0;
        foreach (var containerType in sourceContainers)
        {
            var container = inventory->GetInventoryContainer(containerType);
            if (container == null || !container->IsLoaded)
                continue;

            scannedContainers++;
            for (ushort slot = 0; slot < container->Size; slot++)
            {
                // GetInventorySlot is preferred over directly indexing Items.
                var inventoryItem = container->GetInventorySlot(slot);
                if (inventoryItem == null)
                    continue;

                if (!TryResolveInventoryItemId(inventoryItem, out var sourceItemId))
                {
                    if (inventoryItem->IsSymbolic)
                        unresolvedSymbolicItems++;
                    continue;
                }

                if (sourceItemId != step.ItemId)
                    continue;

                var moveResult = inventory->MoveItemSlot(
                    containerType,
                    slot,
                    InventoryType.EquippedItems,
                    (ushort)step.TargetGearsetSlotIndex,
                    true);

                var gearsetModule = RaptureGearsetModule.Instance();
                if (gearsetModule != null && gearsetModule->CurrentGearsetIndex >= 0)
                    gearsetModule->UpdateGearset(gearsetModule->CurrentGearsetIndex);

                log.Information(
                    "Requested equip of item {ItemId} from {SourceContainer}[{SourceSlot}] to equipment slot {TargetSlot}; MoveItemSlot result {MoveResult}.",
                    step.ItemId, containerType, slot, step.TargetGearsetSlotIndex, moveResult);

                message =
                    $"Equip request sent: item {step.ItemId} → {step.SheetSlotName} (inventory move result {moveResult}). Waiting for the game to confirm the slot change.";
                return true;
            }
        }

        // Cross-check the same game inventory counter used by the purchase workflow.
        // If it sees an item but the container scan cannot locate it, report a scan
        // mismatch rather than falsely claiming that the exchange did not deliver it.
        var equippedMap = ReadEquippedItemsByNativeSlot(inventory, out var equippedScanDiagnostic);
        var equippedSlots = equippedMap
            .Where(pair => pair.Value == step.ItemId)
            .Select(pair => pair.Key)
            .OrderBy(slot => slot)
            .ToList();
        if (equippedMap.TryGetValue(step.TargetGearsetSlotIndex, out var targetSlotItemId) &&
            targetSlotItemId == step.ItemId)
        {
            message = $"Item {step.ItemId} is already equipped in {step.SheetSlotName} (gearset slot {step.TargetGearsetSlotIndex}).";
            return true;
        }

        var gameOwnedCount = inventory->GetInventoryItemCount(
            step.ItemId, false, checkEquipped: true, checkArmory: true);
        var equippedSummary = equippedSlots.Count > 0
            ? $" Matching equipped slot(s): {string.Join(", ", equippedSlots)}."
            : string.Empty;
        var unequippedCount = Math.Max(0, gameOwnedCount - equippedSlots.Count);

        message = gameOwnedCount > 0
            ? $"Game inventory count={gameOwnedCount} for Item {step.ItemId}, but no match was found in {scannedContainers} loaded bag/Armoury containers. Equipped match count={equippedSlots.Count}.{equippedSummary} Unlocated unequipped copies={unequippedCount}. {equippedScanDiagnostic} Unresolved symbolic bag entries={unresolvedSymbolicItems}."
            : $"Item {step.ItemId} is not reported in inventory or Armoury Chest. {equippedScanDiagnostic} The exchange may not have delivered it yet.";
        return false;
    }

    private static uint NormalizeItemId(uint itemId) =>
        itemId >= 1_000_000 ? itemId - 1_000_000 : itemId;

    private int GetUnequippedOwnedCount(uint itemId)
    {
        var equippedCount = FindEquippedNativeSlots(InventoryManager.Instance(), itemId).Count;
        return Math.Max(0, GetOwnedCount(itemId) - equippedCount);
    }

    /// <summary>
    /// Builds a temporary purchase target from the chosen upgrade slots without
    /// changing saved Gear tab checkbox states or quantities.
    /// </summary>
    public bool StartIntelligentGearExchangeWorkflow(
        IReadOnlyList<GearUpgradeStep> steps,
        out string message)
    {
        message = string.Empty;
        RequiredCurrencyShortfall = 0;
        if (steps.Count == 0)
        {
            WorkflowOutcome = GearWorkflowOutcome.NoWork;
            GearWorkflowStatus = "The intelligent gear plan contains no required upgrades.";
            message = GearWorkflowStatus;
            return false;
        }

        RefreshInventory(clientState.IsLoggedIn, force: true);
        if (inventoryReadFailed)
        {
            WorkflowOutcome = GearWorkflowOutcome.Failed;
            message = "Inventory could not be read safely; no intelligent gear purchase was started.";
            GearWorkflowStatus = message;
            return false;
        }

        var targetQuantities = new Dictionary<uint, int>();
        foreach (var group in steps.GroupBy(step => step.ItemId))
        {
            var desiredCopies = group.Count();
            var owned = GetOwnedCount(group.Key);
            var alreadyAvailable = GetUnequippedOwnedCount(group.Key);
            var additionalCopies = Math.Max(0, desiredCopies - alreadyAvailable);
            var item = catalog.FindItem(group.Key);
            if (item == null)
                continue;

            var target = owned + additionalCopies;
            if (configuration.ProtectOwnedGear && item.IsEquipment)
                target = Math.Min(target, GetOwnedEquipmentLimit(item));
            targetQuantities[group.Key] = Math.Clamp(target, 0, 999);

            var vendor = PoeticsVendorCatalog.FindForItem(item);
            var profile = vendor == null
                ? null
                : configuration.ExchangeProfiles.FirstOrDefault(x =>
                    x.IsBuiltInPreset && string.Equals(x.VendorKey, vendor.Key, StringComparison.Ordinal));
            if (profile == null)
            {
                WorkflowOutcome = GearWorkflowOutcome.Failed;
                message = $"No built-in Poetics vendor profile exists for {item.Name}.";
                GearWorkflowStatus = message;
                return false;
            }

            if (!profile.Items.Any(entry => entry.ItemId == item.ItemId))
            {
                profile.Items.Add(new ExchangeItemEntry
                {
                    ItemId = item.ItemId,
                    ItemName = item.Name,
                    TargetQuantity = 1,
                    CurrencyItemId = PoeticsVendorCatalog.CurrencyItemId,
                    CurrencyCostPerItem = 0,
                    Enabled = false
                });
            }
        }

        saveConfiguration();
        if (targetQuantities.Count == 0)
        {
            WorkflowOutcome = GearWorkflowOutcome.Failed;
            message = "The intelligent gear plan contained no valid Poetics items.";
            GearWorkflowStatus = message;
            return false;
        }

        return StartGearExchangeWorkflow(
            out message,
            gearLevelFilter: null,
            jobAbbreviationFilter: string.Empty,
            targetQuantities: targetQuantities);
    }

    public bool HasSelectedGearForLevel(int gearLevel, string jobAbbreviation)
    {
        var allowedItemIds = SearchItems(string.Empty, gearLevel, jobAbbreviation, limit: 100)
            .Select(item => item.ItemId)
            .ToHashSet();
        return Profiles
            .Where(profile => profile.IsBuiltInPreset &&
                              profile.GearLevel == gearLevel &&
                              profile.CurrencyItemId == PoeticsVendorCatalog.CurrencyItemId)
            .SelectMany(profile => profile.Items)
            .Any(entry => entry.Enabled && allowedItemIds.Contains(entry.ItemId) && IsSupportedPoeticsEntry(entry));
    }

    public bool HasMissingGearForLevel(int gearLevel, string jobAbbreviation)
    {
        var allowedItemIds = SearchItems(string.Empty, gearLevel, jobAbbreviation, limit: 100)
            .Select(item => item.ItemId)
            .ToHashSet();
        return Profiles
            .Where(profile => profile.IsBuiltInPreset &&
                              profile.GearLevel == gearLevel &&
                              profile.CurrencyItemId == PoeticsVendorCatalog.CurrencyItemId)
            .SelectMany(profile => profile.Items)
            .Any(entry => entry.Enabled && allowedItemIds.Contains(entry.ItemId) &&
                          IsSupportedPoeticsEntry(entry) && GetMissingCount(entry) > 0);
    }

    public string GetVendorSummary(GameItemRecord item)
    {
        var preset = PoeticsVendorCatalog.FindForItem(item);
        return preset == null ? "No built-in Poetics vendor mapping" : $"{preset.VendorName} · {preset.LocationName}";
    }

    public ExchangeProfileManager(
        PluginConfiguration configuration,
        IGameInventory gameInventory,
        IClientState clientState,
        ITargetManager targetManager,
        IPluginLog log,
        Action saveConfiguration,
        GameDataCatalog catalog,
        InclusionShopReader shopReader,
        PoeticsBalanceReader poeticsBalance,
        LifestreamTravelService travelService,
        DependencyMonitor dependencies,
        VendorNavigationController vendorNavigation,
        VendorShopOpener vendorShopOpener)
    {
        this.configuration = configuration;
        this.gameInventory = gameInventory;
        this.clientState = clientState;
        this.targetManager = targetManager;
        this.log = log;
        this.saveConfiguration = saveConfiguration;
        this.catalog = catalog;
        this.shopReader = shopReader;
        this.poeticsBalance = poeticsBalance;
        this.travelService = travelService;
        this.dependencies = dependencies;
        this.vendorNavigation = vendorNavigation;
        this.vendorShopOpener = vendorShopOpener;
        NormalizeProfiles();
    }

    public bool TryRecordTargetNpc(out string message)
    {
        message = string.Empty;
        if (!clientState.IsLoggedIn)
        {
            message = "Log in to a character before recording a vendor.";
            Status = message;
            return false;
        }

        var target = targetManager.Target;
        if (target == null || !target.IsValid() || target.ObjectKind != ObjectKind.EventNpc || target.BaseId == 0)
        {
            message = "Target an Event NPC vendor first. Battle NPCs, players and event objects are not valid vendor targets.";
            Status = message;
            return false;
        }

        var existing = configuration.ExchangeProfiles
            .OrderByDescending(x => x.IsBuiltInPreset)
            .FirstOrDefault(x => x.TerritoryId == clientState.TerritoryType && x.MatchesNpc(target.BaseId));

        if (existing != null)
        {
            if (!existing.IsBuiltInPreset)
            {
                existing.NpcName = target.Name.TextValue;
                existing.Name = target.Name.TextValue;
            }
            existing.NpcPositionX = target.Position.X;
            existing.NpcPositionY = target.Position.Y;
            existing.NpcPositionZ = target.Position.Z;
            configuration.SelectedExchangeProfileId = existing.Id;
            Status = existing.IsBuiltInPreset
                ? $"Recognized built-in Poetics vendor: {existing.NpcName} — {existing.Name}."
                : $"Selected existing custom vendor profile: {existing.Name}.";
            saveConfiguration();
            message = Status;
            return true;
        }

        var npcName = string.IsNullOrWhiteSpace(target.Name.TextValue)
            ? $"NPC {target.BaseId}"
            : target.Name.TextValue;

        var profile = new ExchangeProfile
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = npcName,
            TerritoryId = clientState.TerritoryType,
            NpcBaseId = target.BaseId,
            NpcName = npcName,
            NpcPositionX = target.Position.X,
            NpcPositionY = target.Position.Y,
            NpcPositionZ = target.Position.Z
        };

        configuration.ExchangeProfiles.Add(profile);
        configuration.SelectedExchangeProfileId = profile.Id;
        Status = $"Recorded {npcName} (NPC Base ID {profile.NpcBaseId}) in territory {profile.TerritoryId}.";
        saveConfiguration();
        message = Status;
        log.Information(
            "Recorded exchange vendor {NpcName} (BaseId {BaseId}) in territory {TerritoryId}.",
            npcName, target.BaseId, clientState.TerritoryType);
        return true;
    }

    public void SelectProfile(string id)
    {
        if (configuration.ExchangeProfiles.Any(x => x.Id == id))
        {
            configuration.SelectedExchangeProfileId = id;
            saveConfiguration();
        }
    }

    public bool RemoveSelectedProfile(out string message)
    {
        message = string.Empty;
        var profile = SelectedProfile;
        if (profile == null)
        {
            message = "There is no exchange profile to remove.";
            return false;
        }

        if (profile.IsBuiltInPreset)
        {
            message = "Built-in Poetics vendor locations are managed by the plugin and cannot be removed.";
            return false;
        }

        configuration.ExchangeProfiles.Remove(profile);
        configuration.SelectedExchangeProfileId = Profiles.FirstOrDefault()?.Id ?? string.Empty;
        saveConfiguration();
        Status = $"Removed exchange profile: {profile.Name}.";
        message = Status;
        return true;
    }

    public IReadOnlyList<GameItemRecord> SearchItems(
        string query,
        int equipmentLevel = 0,
        string jobAbbreviation = "",
        string slot = "",
        int limit = 20) =>
        catalog.SearchItems(query, equipmentLevel, jobAbbreviation, slot, 100)
            .Where(PoeticsVendorCatalog.IsSupportedPoeticsGear)
            .Take(Math.Clamp(limit, 1, 100))
            .ToArray();

    public GameItemRecord? FindItem(uint itemId) => catalog.FindItem(itemId);

    public ExchangeItemEntry AddItem()
    {
        var profile = SelectedProfile ?? CreateEmptyProfile();
        var entry = new ExchangeItemEntry
        {
            ItemId = 0,
            ItemName = string.Empty,
            TargetQuantity = 1,
            CurrencyItemId = profile.CurrencyItemId,
            CurrencyCostPerItem = 0,
            Enabled = true
        };
        profile.Items.Add(entry);
        saveConfiguration();
        return entry;
    }

    public bool AddOrSelectItem(uint itemId, out string message) =>
        AddOrSelectItemCore(itemId, persist: true, out message);

    public int AddOrSelectItems(IEnumerable<uint> itemIds, out string message)
    {
        var selected = 0;
        foreach (var itemId in itemIds.Where(x => x > 0).Distinct())
            if (AddOrSelectItemCore(itemId, persist: false, out _))
                selected++;

        if (selected > 0)
            saveConfiguration();

        message = selected == 0
            ? "No supported Poetics gear was selected in this filtered list."
            : $"Selected {selected} item(s) from the current filtered list.";
        return selected;
    }

    private bool AddOrSelectItemCore(uint itemId, bool persist, out string message)
    {
        message = string.Empty;
        var item = catalog.FindItem(itemId);
        if (item == null)
        {
            message = "The selected item is not present in the current game data.";
            return false;
        }

        var preset = PoeticsVendorCatalog.FindForItem(item);
        if (!PoeticsVendorCatalog.IsSupportedPoeticsGear(item) || preset == null)
        {
            message = $"{item.Name} is not in the supported Allagan Tomestones of Poetics gear sets. Gear purchased with other currencies is excluded.";
            return false;
        }

        var targetProfile = configuration.ExchangeProfiles.FirstOrDefault(x => x.IsBuiltInPreset && x.VendorKey == preset.Key);
        if (targetProfile == null)
        {
            message = $"The built-in Poetics vendor profile for {preset.GearSeries} could not be initialized.";
            return false;
        }

        var existingProfile = configuration.ExchangeProfiles.FirstOrDefault(x => x.Items.Any(i => i.ItemId == itemId));
        var existing = existingProfile?.Items.FirstOrDefault(x => x.ItemId == itemId);
        if (existing != null)
        {
            if (existingProfile != targetProfile)
            {
                existingProfile!.Items.Remove(existing);
                targetProfile.Items.Add(existing);
            }
            existing.Enabled = true;
            existing.ItemName = item.Name;
            message = $"Enabled {item.Name} → {preset.VendorName} ({preset.LocationName}).";
        }
        else
        {
            targetProfile.Items.Add(new ExchangeItemEntry
            {
                ItemId = item.ItemId,
                ItemName = item.Name,
                TargetQuantity = 1,
                CurrencyItemId = PoeticsVendorCatalog.CurrencyItemId,
                CurrencyCostPerItem = FindShopListing(item.ItemId)?.CostPerItem is uint cost
                    ? (int)Math.Min(int.MaxValue, cost)
                    : 0,
                Enabled = true
            });
            message = $"Added {item.Name} → {preset.VendorName} ({preset.LocationName}).";
        }

        if (persist)
            saveConfiguration();
        return true;
    }

    public void SetItemEnabled(ExchangeItemEntry entry, bool enabled)
    {
        entry.Enabled = enabled;
        saveConfiguration();
    }

    public void SetTargetQuantity(ExchangeItemEntry entry, int quantity)
    {
        var item = catalog.FindItem(entry.ItemId);
        entry.TargetQuantity = item?.IsEquipment == true
            ? Math.Clamp(quantity, 0, 999)
            : Math.Clamp(quantity, 1, 999);
        saveConfiguration();
    }

    public void SetRemainingQuantity(ExchangeItemEntry entry, int remainingQuantity)
    {
        var owned = GetOwnedCount(entry.ItemId);
        var item = catalog.FindItem(entry.ItemId);
        var maximumTarget = 999;
        if (configuration.ProtectOwnedGear && item is { IsEquipment: true })
            maximumTarget = GetOwnedEquipmentLimit(item);
        var maximumRemaining = Math.Max(0, Math.Min(999 - Math.Min(owned, 999), maximumTarget - owned));
        entry.TargetQuantity = Math.Clamp(owned + Math.Clamp(remainingQuantity, 0, maximumRemaining), 0, 999);
        saveConfiguration();
    }

    public void RemoveItem(ExchangeItemEntry entry)
    {
        var profile = SelectedProfile;
        if (profile == null)
            return;

        profile.Items.Remove(entry);
        saveConfiguration();
    }

    public string GetCurrentItemName(ExchangeItemEntry entry) =>
        catalog.FindItem(entry.ItemId)?.Name ?? entry.ItemName;

    public bool IsEquipment(ExchangeItemEntry entry) =>
        catalog.FindItem(entry.ItemId)?.IsEquipment ?? false;

    public void SaveChanges() => saveConfiguration();

    public void RefreshExchangeShop(bool force = false)
    {
        shopReader.Refresh(force);
        if (shopReader.IsShopOpen)
        {
            // During a multi-vendor route the current target may still be the previous
            // NPC until Lifestream finishes zoning. Do not let stale target auto-detection
            // overwrite the vendor profile that the workflow deliberately selected.
            if (!gearWorkflowRunning)
                TrySelectProfileForCurrentTarget();

            var changed = false;
            foreach (var profile in configuration.ExchangeProfiles)
            foreach (var entry in profile.Items)
            {
                var listing = FindShopListing(entry.ItemId);
                if (listing == null)
                    continue;

                var cost = (int)Math.Min(int.MaxValue, listing.CostPerItem);
                if (entry.CurrencyCostPerItem == cost)
                    continue;

                entry.CurrencyCostPerItem = cost;
                changed = true;
            }

            if (changed)
                saveConfiguration();
        }
    }

    public ExchangeShopListing? FindShopListing(uint itemId) =>
        shopReader.Listings.FirstOrDefault(x => x.ItemId == itemId);

    public int GetOwnedCount(uint itemId) =>
        itemId > 0 && inventoryCounts.TryGetValue(itemId, out var count) ? count : 0;

    public int GetMissingCount(ExchangeItemEntry entry)
    {
        if (entry.ItemId == 0)
            return 0;

        var owned = GetOwnedCount(entry.ItemId);
        var target = gearWorkflowTargetQuantities != null &&
                     gearWorkflowTargetQuantities.TryGetValue(entry.ItemId, out var plannedTarget)
            ? Math.Clamp(plannedTarget, 0, 999)
            : Math.Clamp(entry.TargetQuantity, 0, 999);
        var item = catalog.FindItem(entry.ItemId);
        if (configuration.ProtectOwnedGear && item is { IsEquipment: true })
            target = Math.Min(target, GetOwnedEquipmentLimit(item));

        return Math.Max(0, target - owned);
    }

    private static int GetOwnedEquipmentLimit(GameItemRecord item) =>
        item.Slots.Any(slot => slot is "FingerL" or "FingerR") ? 2 : 1;

    public long GetRequiredCurrency(ExchangeItemEntry entry)
    {
        var listing = FindShopListing(entry.ItemId);
        var cost = listing?.CostPerItem ?? (uint)Math.Max(0, entry.CurrencyCostPerItem);
        return (long)GetMissingCount(entry) * cost;
    }

    public long GetTotalRequiredCurrency(ExchangeProfile? profile, uint currencyItemId)
    {
        if (profile == null || currencyItemId == 0)
            return 0;

        return profile.Items
            .Where(x => x.Enabled && x.CurrencyItemId == currencyItemId)
            .Sum(GetRequiredCurrency);
    }

    public void RefreshInventory(bool isLoggedIn, bool force = false)
    {
        var now = DateTime.UtcNow;
        if (!force && now < nextInventoryRefreshUtc)
            return;
        nextInventoryRefreshUtc = now.AddSeconds(2);

        if (!isLoggedIn)
        {
            inventoryCounts.Clear();
            InventoryStatus = "Log in to scan inventory.";
            return;
        }

        var itemIds = configuration.ExchangeProfiles
            .SelectMany(x => x.Items)
            .Select(x => x.ItemId)
            .Concat(shopReader.Listings.Select(x => x.ItemId))
            .Append(28u)
            .Where(x => x > 0)
            .Distinct()
            .ToArray();

        try
        {
            unsafe
            {
                var inventory = InventoryManager.Instance();
                if (inventory == null)
                {
                    inventoryReadFailed = true;
                    InventoryStatus = "Inventory manager is not available.";
                    return;
                }

                foreach (var itemId in itemIds)
                {
                    var count = inventory->GetInventoryItemCount(itemId, false, true, true);
                    inventoryCounts[itemId] = Math.Max(0, count);
                }
            }

            inventoryReadFailed = false;
            InventoryStatus = $"Scanned {itemIds.Length} item IDs from inventory, including equipped and Armory gear.";
        }
        catch (Exception ex)
        {
            InventoryStatus = "Inventory scan failed; purchase estimates may be incomplete.";
            if (!inventoryReadFailed)
                log.Warning(ex, "Could not scan exchange-profile inventory quantities.");
            inventoryReadFailed = true;
        }
    }

    public bool StartAutomaticPurchase(out string message) =>
        gearWorkflowRunning
            ? RejectGearWorkflowConflict(out message)
            : StartAutomaticPurchaseCore(out message);

    private bool RejectGearWorkflowConflict(out string message)
    {
        message = "A multi-vendor gear exchange workflow is already running.";
        return false;
    }

    private bool IsAutomaticPurchaseTarget(ExchangeItemEntry entry) =>
        entry.Enabled || (gearWorkflowTargetQuantities?.ContainsKey(entry.ItemId) ?? false);

    private bool StartAutomaticPurchaseCore(out string message)
    {
        message = string.Empty;
        if (configuration.MoogleTomestonePriorityMode)
        {
            message = "Automatic gear purchases are disabled while Moogle Treasure Trove priority mode is active.";
            AutomaticPurchaseStatus = message;
            return false;
        }
        if (!clientState.IsLoggedIn)
        {
            message = "Log in before starting automatic purchases.";
            return false;
        }

        if (automaticPurchaseRunning)
        {
            message = "Automatic purchasing is already running.";
            return false;
        }

        if (!TryRecordTargetIsSelectedVendor(out message))
            return false;

        RefreshInventory(clientState.IsLoggedIn, force: true);
        if (inventoryReadFailed)
        {
            message = "Inventory could not be read safely; automatic purchasing was not started.";
            AutomaticPurchaseStatus = message;
            return false;
        }

        RefreshExchangeShop(force: true);
        if (!shopReader.IsShopOpen)
        {
            message = "Open the selected vendor's Item Exchange window before starting.";
            return false;
        }

        if (shopReader.IsPurchaseConfirmationOpen)
        {
            message = "Close the existing purchase confirmation before starting automatic purchasing.";
            return false;
        }

        var profile = SelectedProfile;
        if (profile == null || !profile.IsBuiltInPreset || profile.CurrencyItemId != PoeticsVendorCatalog.CurrencyItemId)
        {
            message = "Automatic purchasing is restricted to the built-in Poetics vendors and Allagan Tomestones of Poetics.";
            AutomaticPurchaseStatus = message;
            return false;
        }

        // Currency Exchange opens on Weapons by default. Keep the purchase queue in
        // Weapons -> Armor -> Accessories order so the shared native shop only needs
        // to switch forward through node 9 and node 10 during a complete gear plan.
        automaticPurchaseQueue = profile.Items
            .Where(x => IsAutomaticPurchaseTarget(x) &&
                        (gearWorkflowAllowedItemIds == null || gearWorkflowAllowedItemIds.Contains(x.ItemId)) &&
                        IsSupportedPoeticsEntry(x) && GetMissingCount(x) > 0)
            .OrderBy(x => GetCurrencyExchangePageOrder(x.ItemId))
            .ThenBy(x => x.ItemId)
            .Select(x => x.ItemId)
            .Distinct()
            .ToList();

        if (automaticPurchaseQueue.Count == 0)
        {
            message = "There are no enabled items missing from your inventory.";
            AutomaticPurchaseStatus = message;
            return false;
        }

        var queuedWeapon = automaticPurchaseQueue
            .Select(catalog.FindItem)
            .FirstOrDefault(item => item != null && item.Slots.Any(slot => slot is "MainHand" or "OffHand"));
        if (shopReader.IsCurrencyExchangeShop &&
            queuedWeapon != null &&
            !shopReader.Listings.Any(x => x.ItemId == queuedWeapon.ItemId))
        {
            message = $"Cannot start the weapon purchase: {queuedWeapon.Name} (Item ID {queuedWeapon.ItemId}) is not present in the current Currency Exchange offer list. Select the NPC's Poetics Weapons route first; no purchase will be attempted from an unrelated or empty page.";
            AutomaticPurchaseStatus = message;
            log.Warning("Refused to start weapon purchase because the active Currency Exchange listing does not contain requested item {ItemId} ({ItemName}). Offers: {Offers}",
                queuedWeapon.ItemId, queuedWeapon.Name,
                string.Join(" | ", shopReader.Listings.Select(x => $"{x.ItemId}:{x.Name}")));
            return false;
        }

        automaticPurchaseProfileId = profile.Id;
        automaticPurchaseCursor = 0;
        automaticPurchaseItemId = 0;
        automaticPurchaseBaselineCount = 0;
        automaticPurchaseBaselinePoetics = null;
        automaticPurchaseClickAttempts = 0;
        nextAutomaticPurchaseClickRetryUtc = DateTime.MinValue;
        automaticPurchaseSuccessCount = 0;
        automaticPurchaseUnavailable.Clear();
        automaticPurchasePageSwitchItemId = 0;
        automaticPurchasePageSwitchDeadlineUtc = DateTime.MinValue;
        automaticPurchasePhase = AutomaticPurchasePhase.Idle;
        automaticPurchaseRunning = true;
        nextAutomaticPurchaseTickUtc = DateTime.UtcNow;
        AutomaticPurchaseStatus = $"Automatic purchasing started — {automaticPurchaseQueue.Count} selected item(s) to check.";
        message = AutomaticPurchaseStatus;
        log.Information("Automatic exchange purchasing started for profile {ProfileId} with {ItemCount} item(s).",
            automaticPurchaseProfileId, automaticPurchaseQueue.Count);
        return true;
    }

    public void StopAutomaticPurchase(string reason = "Stopped by user.")
    {
        if (!automaticPurchaseRunning)
            return;

        automaticPurchaseRunning = false;
        automaticPurchasePhase = AutomaticPurchasePhase.Idle;
        AutomaticPurchaseStatus = reason;
        log.Information("Automatic exchange purchasing stopped: {Reason}", reason);
    }

    public void TickAutomaticPurchase()
    {
        if (!automaticPurchaseRunning || DateTime.UtcNow < nextAutomaticPurchaseTickUtc)
            return;

        if (!clientState.IsLoggedIn)
        {
            StopAutomaticPurchase("Stopped because the character logged out.");
            return;
        }

        // The vendor target is validated before the purchase queue starts. Once a
        // request has been sent, FFXIV may clear/change the target while replacing the
        // shop with SelectYesno. Do not let that UI transition abort confirmation or
        // inventory verification. Keep the queue bound to the profile ID captured at start.
        var profile = configuration.ExchangeProfiles.FirstOrDefault(x => x.Id == automaticPurchaseProfileId);
        if (profile == null || profile.Id != automaticPurchaseProfileId ||
            !profile.IsBuiltInPreset || profile.CurrencyItemId != PoeticsVendorCatalog.CurrencyItemId)
        {
            StopAutomaticPurchase("Stopped because the selected vendor is not a built-in Poetics exchange profile.");
            return;
        }

        RefreshExchangeShop(force: true);

        // The Currency Exchange callback can close or replace the shop addon while
        // the native SelectYesno prompt is open. Confirmation and inventory phases
        // must keep running even when the parent shop window is no longer visible.
        var now = DateTime.UtcNow;
        if (automaticPurchasePhase == AutomaticPurchasePhase.WaitingForConfirmation)
        {
            if (shopReader.IsPurchaseConfirmationOpen)
            {
                var currencyName = catalog.FindItem(PoeticsVendorCatalog.CurrencyItemId)?.Name ?? string.Empty;
                if (shopReader.TryConfirmPurchaseDialog(
                        automaticPurchaseItemId,
                        automaticPurchaseQuantity,
                        automaticPurchaseExpectedCost,
                        currencyName,
                        out var confirmMessage))
                {
                    automaticPurchaseClickAttempts++;
                    automaticPurchasePhase = AutomaticPurchasePhase.WaitingForInventory;
                    automaticPurchaseDeadlineUtc = now.AddSeconds(12);
                    nextAutomaticPurchaseClickRetryUtc = now.AddMilliseconds(1500);
                    nextAutomaticPurchaseTickUtc = now.AddMilliseconds(300);
                    AutomaticPurchaseStatus =
                        $"Native Yes click sent ({automaticPurchaseClickAttempts}/3). Waiting for prompt closure, Poetics deduction and inventory delivery.";
                    log.Information(
                        "Dispatched native Yes click attempt {Attempt}/3 for item {ItemId} ({ItemName}), expected cost {Cost} Poetics.",
                        automaticPurchaseClickAttempts, automaticPurchaseItemId,
                        catalog.FindItem(automaticPurchaseItemId)?.Name ?? automaticPurchaseItemId.ToString(),
                        automaticPurchaseExpectedCost);
                }
                else if (now >= automaticPurchaseDeadlineUtc)
                {
                    StopAutomaticPurchase($"Stopped before confirming purchase: {confirmMessage}");
                }
                else
                {
                    AutomaticPurchaseStatus = $"Waiting for a fully loaded purchase confirmation: {confirmMessage}";
                    nextAutomaticPurchaseTickUtc = now.AddMilliseconds(300);
                }
                return;
            }

            if (now >= automaticPurchaseDeadlineUtc)
            {
                StopAutomaticPurchase("Stopped: the game's native purchase confirmation did not appear.");
                return;
            }

            nextAutomaticPurchaseTickUtc = now.AddMilliseconds(200);
            return;
        }

        if (automaticPurchasePhase == AutomaticPurchasePhase.WaitingForInventory)
        {
            RefreshExchangeShop(force: true);
            var confirmationStillOpen = shopReader.IsPurchaseConfirmationOpen;
            RefreshInventory(clientState.IsLoggedIn, force: true);
            poeticsBalance.Update(clientState.IsLoggedIn, force: true);
            if (inventoryReadFailed || !automaticPurchaseBaselinePoetics.HasValue || !poeticsBalance.Current.HasValue)
            {
                StopAutomaticPurchase("Stopped because inventory or Poetics balance could not be read for transaction verification.");
                return;
            }

            var currentCount = GetOwnedCount(automaticPurchaseItemId);
            var itemDelta = Math.Max(0, currentCount - automaticPurchaseBaselineCount);
            var poeticsSpent = (long)automaticPurchaseBaselinePoetics.Value - poeticsBalance.Current.Value;
            var itemDelivered = itemDelta >= automaticPurchaseQuantity;
            var currencyDeducted = poeticsSpent >= automaticPurchaseExpectedCost;

            // Retry only if the same confirmation remains open and neither transaction
            // signal has moved. Never send another Yes after a currency or inventory delta.
            if (confirmationStillOpen &&
                !itemDelivered &&
                !currencyDeducted &&
                automaticPurchaseClickAttempts < 3 &&
                now >= nextAutomaticPurchaseClickRetryUtc)
            {
                var currencyName = catalog.FindItem(PoeticsVendorCatalog.CurrencyItemId)?.Name ?? string.Empty;
                if (shopReader.TryConfirmPurchaseDialog(
                        automaticPurchaseItemId,
                        automaticPurchaseQuantity,
                        automaticPurchaseExpectedCost,
                        currencyName,
                        out var retryMessage))
                {
                    automaticPurchaseClickAttempts++;
                    nextAutomaticPurchaseClickRetryUtc = now.AddMilliseconds(1500);
                    AutomaticPurchaseStatus =
                        $"Purchase prompt is still open; resent native Yes ({automaticPurchaseClickAttempts}/3). Verifying transaction.";
                    log.Warning(
                        "Purchase prompt remained open with no inventory/currency delta. Retried native Yes event {Attempt}/3 for item {ItemId}.",
                        automaticPurchaseClickAttempts, automaticPurchaseItemId);
                }
                else
                {
                    AutomaticPurchaseStatus = $"Waiting to retry native Yes: {retryMessage}";
                    nextAutomaticPurchaseClickRetryUtc = now.AddMilliseconds(500);
                }
            }

            if (itemDelivered && currencyDeducted)
            {
                automaticPurchaseSuccessCount++;
                var itemName = catalog.FindItem(automaticPurchaseItemId)?.Name ?? automaticPurchaseItemId.ToString();
                AutomaticPurchaseStatus =
                    $"Purchased {itemName}. Inventory +{itemDelta}; Poetics -{poeticsSpent:N0}. Both transaction checks passed.";
                log.Information(
                    "Purchase verified for item {ItemId}: inventory {Baseline}->{Current} (+{ItemDelta}); Poetics {PoeticsBefore}->{PoeticsAfter} (-{PoeticsSpent}); native Yes attempts {Attempts}.",
                    automaticPurchaseItemId, automaticPurchaseBaselineCount, currentCount, itemDelta,
                    automaticPurchaseBaselinePoetics.Value, poeticsBalance.Current.Value, poeticsSpent,
                    automaticPurchaseClickAttempts);
                // The inventory scan above is the authoritative delivery signal. Advance
                // the queue only when the requested owned quantity has actually been met;
                // if the item was acquired in batches, keep the cursor on this item.
                var verifiedEntry = profile.Items.FirstOrDefault(x =>
                    x.ItemId == automaticPurchaseItemId && IsAutomaticPurchaseTarget(x));
                if (verifiedEntry != null && GetMissingCount(verifiedEntry) <= 0)
                {
                    automaticPurchaseCursor++;
                    log.Information(
                        "Advanced automatic purchase queue after verified delivery of item {ItemId}; next queue index {QueueIndex}/{QueueCount}.",
                        automaticPurchaseItemId, automaticPurchaseCursor, automaticPurchaseQueue.Count);
                }

                automaticPurchasePhase = AutomaticPurchasePhase.Idle;
                nextAutomaticPurchaseTickUtc = now.AddMilliseconds(500);
                return;
            }

            if (now >= automaticPurchaseDeadlineUtc)
            {
                var itemName = catalog.FindItem(automaticPurchaseItemId)?.Name ?? automaticPurchaseItemId.ToString();
                var reason = confirmationStillOpen
                    ? $"Stopped: SelectYesno stayed open after {automaticPurchaseClickAttempts} native Yes attempts. Inventory change: +{itemDelta}; Poetics change: {poeticsSpent:N0}. No purchase was counted."
                    : $"Stopped: the confirmation closed but the transaction did not fully verify for {itemName}. Inventory change: +{itemDelta}; Poetics change: {poeticsSpent:N0}.";
                StopAutomaticPurchase(reason);
                return;
            }

            AutomaticPurchaseStatus = confirmationStillOpen
                ? $"Waiting for native purchase response ({automaticPurchaseClickAttempts}/3). Inventory +{itemDelta}; Poetics -{Math.Max(0, poeticsSpent):N0}."
                : $"Confirmation closed; verifying transaction. Inventory +{itemDelta}; Poetics -{Math.Max(0, poeticsSpent):N0}.";
            nextAutomaticPurchaseTickUtc = now.AddMilliseconds(400);
            return;
        }

        if (!shopReader.IsShopOpen)
        {
            // Currency Exchange's native purchase callback may close the parent shop
            // after the confirmation is accepted. If this vendor still has selected
            // items queued, reopen its exchange for the next item instead of ending the
            // entire all-checked-gear workflow after the first purchase.
            if (vendorNavigation.IsRunning || vendorShopOpener.IsRunning)
            {
                AutomaticPurchaseStatus = $"Reopening {profile.NpcName}'s exchange before the next selected item: {VendorTravelStatus} {VendorShopOpeningStatus}";
                nextAutomaticPurchaseTickUtc = now.AddMilliseconds(300);
                return;
            }

            while (automaticPurchaseCursor < automaticPurchaseQueue.Count)
            {
                var nextItemId = automaticPurchaseQueue[automaticPurchaseCursor];
                var nextEntry = profile.Items.FirstOrDefault(x => x.ItemId == nextItemId && IsAutomaticPurchaseTarget(x));
                if (nextEntry == null || GetMissingCount(nextEntry) <= 0)
                {
                    automaticPurchaseCursor++;
                    continue;
                }

                if (!IsSupportedPoeticsEntry(nextEntry))
                {
                    StopAutomaticPurchase($"Stopped: {nextEntry.ItemName} is not supported Poetics-currency equipment.");
                    return;
                }

                vendorShopReadyHandled = false;
                if (!vendorNavigation.TryStart(profile, nextItemId, out var reopenMessage))
                {
                    StopAutomaticPurchase(
                        $"Stopped after the previous purchase because {profile.NpcName}'s exchange could not be reopened for {catalog.FindItem(nextItemId)?.Name ?? nextEntry.ItemName}: {reopenMessage}");
                    return;
                }

                AutomaticPurchaseStatus = $"Reapproaching {profile.NpcName} to reopen the exchange for {catalog.FindItem(nextItemId)?.Name ?? nextEntry.ItemName}...";
                log.Information(
                    "Restarted vendor navigation to reopen {VendorName}'s Poetics exchange for queued item {ItemId} after the previous confirmation closed the shop.",
                    profile.NpcName, nextItemId);
                nextAutomaticPurchaseTickUtc = now.AddMilliseconds(300);
                return;
            }

            // The remaining queue contains no missing enabled items. Let the normal
            // completion block below record the verified batch count.
        }

        while (automaticPurchaseCursor < automaticPurchaseQueue.Count)
        {
            var itemId = automaticPurchaseQueue[automaticPurchaseCursor];
            var entry = profile.Items.FirstOrDefault(x => x.ItemId == itemId && IsAutomaticPurchaseTarget(x));
            if (entry == null || GetMissingCount(entry) <= 0)
            {
                automaticPurchaseCursor++;
                continue;
            }

            if (!IsSupportedPoeticsEntry(entry))
            {
                StopAutomaticPurchase($"Stopped: {entry.ItemName} is not supported Poetics-currency equipment.");
                return;
            }

            var item = catalog.FindItem(itemId);
            var listing = FindShopListing(itemId);
            if (shopReader.IsCurrencyExchangeShop &&
                item != null &&
                item.Slots.Any(slot => slot is "MainHand" or "OffHand") &&
                listing == null)
            {
                var offers = string.Join(" | ", shopReader.Listings.Select(x =>
                    $"{x.ItemId}:{x.Name} ({x.CostPerItem}, row {x.Index})"));
                StopAutomaticPurchase(
                    $"Stopped: the active Currency Exchange offer list does not contain requested weapon {item.Name} (Item ID {itemId}). The NPC Weapons route may not have been selected or the shop has not loaded the correct offers. Live offers: {offers}");
                return;
            }
            if (listing == null)
            {
                if (automaticPurchasePageSwitchItemId != itemId)
                {
                    automaticPurchasePageSwitchItemId = itemId;
                    automaticPurchasePageSwitchDeadlineUtc = now.AddSeconds(6);
                }

                if (shopReader.TrySelectItemPage(itemId, out var pageChanged, out var pageMessage))
                {
                    listing = FindShopListing(itemId);
                    if (listing == null)
                    {
                        if (now >= automaticPurchasePageSwitchDeadlineUtc)
                        {
                            if (shopReader.IsCurrencyExchangeShop)
                            {
                                var offers = string.Join(" | ", shopReader.Listings.Select(x =>
                                    $"{x.ItemId}:{x.Name} ({x.CostPerItem}, row {x.Index})"));
                                var currencyUnavailableName = $"{item?.Name ?? entry.ItemName} (Item ID {itemId})";
                                if (!automaticPurchaseUnavailable.Contains(currencyUnavailableName, StringComparer.Ordinal))
                                    automaticPurchaseUnavailable.Add(currencyUnavailableName);
                                gearWorkflowHadSkippedItems |= gearWorkflowRunning;
                                log.Warning(
                                    "Skipping unavailable Currency Exchange item {ItemId} ({ItemName}) after page selection timeout; continuing with the remaining queue. Reader: {ReaderStatus}. Offers: {Offers}",
                                    itemId, item?.Name ?? entry.ItemName, shopReader.Status, offers);
                                automaticPurchasePageSwitchItemId = 0;
                                automaticPurchasePageSwitchDeadlineUtc = DateTime.MinValue;
                                automaticPurchaseCursor++;
                                continue;
                            }

                            var unavailableName = item?.Name ?? entry.ItemName;
                            if (!automaticPurchaseUnavailable.Contains(unavailableName, StringComparer.Ordinal))
                                automaticPurchaseUnavailable.Add(unavailableName);
                            gearWorkflowHadSkippedItems |= gearWorkflowRunning;
                            automaticPurchasePageSwitchItemId = 0;
                            automaticPurchaseCursor++;
                            continue;
                        }

                        AutomaticPurchaseStatus = pageChanged
                            ? $"Switching Item Exchange category/subcategory for {item?.Name ?? entry.ItemName}..."
                            : $"Waiting for {item?.Name ?? entry.ItemName} to appear on its selected exchange page...";
                        nextAutomaticPurchaseTickUtc = now.AddMilliseconds(350);
                        return;
                    }
                }
                else
                {
                    if (now >= automaticPurchasePageSwitchDeadlineUtc)
                    {
                        if (shopReader.IsCurrencyExchangeShop)
                        {
                            var offers = string.Join(" | ", shopReader.Listings.Select(x =>
                                $"{x.ItemId}:{x.Name} ({x.CostPerItem}, row {x.Index})"));
                            var currencyUnavailableName = $"{item?.Name ?? entry.ItemName} (Item ID {itemId})";
                            if (!automaticPurchaseUnavailable.Contains(currencyUnavailableName, StringComparer.Ordinal))
                                automaticPurchaseUnavailable.Add(currencyUnavailableName);
                                gearWorkflowHadSkippedItems |= gearWorkflowRunning;
                            log.Warning(
                                "Skipping Currency Exchange item {ItemId} ({ItemName}) because its tab could not be resolved; continuing with the remaining queue. Selection: {SelectionMessage}. Reader: {ReaderStatus}. Offers: {Offers}",
                                itemId, item?.Name ?? entry.ItemName, pageMessage, shopReader.Status, offers);
                            automaticPurchasePageSwitchItemId = 0;
                            automaticPurchasePageSwitchDeadlineUtc = DateTime.MinValue;
                            automaticPurchaseCursor++;
                            continue;
                        }

                        var unavailableName = item?.Name ?? entry.ItemName;
                        if (!automaticPurchaseUnavailable.Contains(unavailableName, StringComparer.Ordinal))
                            automaticPurchaseUnavailable.Add(unavailableName);
                        gearWorkflowHadSkippedItems |= gearWorkflowRunning;
                        automaticPurchasePageSwitchItemId = 0;
                        automaticPurchaseCursor++;
                        continue;
                    }

                    AutomaticPurchaseStatus = $"Finding the InclusionShop page for {item?.Name ?? entry.ItemName}: {pageMessage}";
                    nextAutomaticPurchaseTickUtc = now.AddMilliseconds(350);
                    return;
                }
            }

            automaticPurchasePageSwitchItemId = 0;
            automaticPurchasePageSwitchDeadlineUtc = DateTime.MinValue;

            if (listing.CostPerItem == 0 || listing.CostPerItem > int.MaxValue)
            {
                StopAutomaticPurchase($"Stopped: the live exchange price for {listing.Name} is zero or outside the supported range. No purchase request was sent.");
                return;
            }

            var missing = GetMissingCount(entry);
            var quantity = listing.CanSelectAmount
                ? Math.Min(missing, listing.MaxAmount > 0 ? listing.MaxAmount : 99)
                : 1;
            quantity = Math.Max(1, quantity);

            var reserve = entry.CurrencyItemId == 28 ? configuration.PoeticsReserve : 0;
            var spendableCurrency = Math.Max(0L, (long)shopReader.CurrencyBalance - reserve);
            var requiredCurrency = listing.CostFor(quantity);
            if (requiredCurrency > spendableCurrency)
            {
                RequiredCurrencyShortfall = (int)Math.Clamp(requiredCurrency - spendableCurrency, 1L, int.MaxValue);
                var currencyName = catalog.FindItem(entry.CurrencyItemId)?.Name ?? "exchange currency";
                StopAutomaticPurchase($"Stopped: insufficient {currencyName}. Needed {requiredCurrency:N0}; spendable {spendableCurrency:N0} after reserve.");
                return;
            }

            RefreshInventory(clientState.IsLoggedIn, force: true);
            poeticsBalance.Update(clientState.IsLoggedIn, force: true);
            if (inventoryReadFailed || !poeticsBalance.Current.HasValue)
            {
                StopAutomaticPurchase("Stopped because inventory or the current Poetics balance could not be read before the purchase.");
                return;
            }

            automaticPurchaseItemId = itemId;
            automaticPurchaseQuantity = quantity;
            automaticPurchaseExpectedCost = requiredCurrency;
            automaticPurchaseBaselineCount = GetOwnedCount(itemId);
            automaticPurchaseBaselinePoetics = poeticsBalance.Current.Value;
            automaticPurchaseClickAttempts = 0;
            nextAutomaticPurchaseClickRetryUtc = DateTime.MinValue;

            if (!shopReader.TryRequestPurchaseConfirmation(itemId, quantity, out var requestMessage))
            {
                StopAutomaticPurchase($"Stopped: could not request {listing.Name} × {quantity}. {requestMessage}");
                return;
            }

            automaticPurchasePhase = AutomaticPurchasePhase.WaitingForConfirmation;
            automaticPurchaseDeadlineUtc = now.AddSeconds(10);
            nextAutomaticPurchaseTickUtc = now.AddMilliseconds(200);
            AutomaticPurchaseStatus = $"Requested {listing.Name} × {quantity}; waiting for the native confirmation dialog.";
            return;
        }

        automaticPurchaseRunning = false;
        automaticPurchasePhase = AutomaticPurchasePhase.Idle;
        var unavailableSummary = automaticPurchaseUnavailable.Count == 0
            ? string.Empty
            : $" Skipped {automaticPurchaseUnavailable.Count} selected item(s) that were not exposed by the live vendor exchange: {string.Join(", ", automaticPurchaseUnavailable.Take(5))}{(automaticPurchaseUnavailable.Count > 5 ? "…" : string.Empty)}.";
        AutomaticPurchaseStatus = $"Automatic purchasing finished. Verified {automaticPurchaseSuccessCount} purchase batch(es).{unavailableSummary}";
        log.Information("Automatic exchange purchasing finished. Verified {SuccessCount} batch(es); {UnavailableCount} selected item(s) were not on the visible shop page.",
            automaticPurchaseSuccessCount, automaticPurchaseUnavailable.Count);
    }

    /// <summary>
    /// Starts the production multi-vendor exchange for every checked Poetics item still
    /// missing. Used by both the Poetics threshold and the manual Gear action.
    /// </summary>
    public bool StartGearExchangeWorkflow(
        out string message,
        int? gearLevelFilter = null,
        string jobAbbreviationFilter = "",
        IReadOnlyDictionary<uint, int>? targetQuantities = null)
    {
        message = string.Empty;
        if (configuration.MoogleTomestonePriorityMode)
        {
            message = "Automatic Poetics gear exchange is disabled while Moogle Treasure Trove priority mode is active.";
            WorkflowOutcome = GearWorkflowOutcome.Failed;
            GearWorkflowStatus = message;
            return false;
        }
        WorkflowOutcome = GearWorkflowOutcome.NotStarted;
        RequiredCurrencyShortfall = 0;
        IsExchangePassExhausted = false;
        IsDeferredVendorTravelFailure = false;
        gearWorkflowTargetQuantities = targetQuantities?.ToDictionary(pair => pair.Key, pair => pair.Value);

        if (!clientState.IsLoggedIn)
        {
            WorkflowOutcome = GearWorkflowOutcome.Failed;
            message = "Log in before starting the gear exchange workflow.";
            GearWorkflowStatus = message;
            return false;
        }

        if (gearWorkflowRunning || automaticPurchaseRunning ||
            vendorNavigation.IsRunning || vendorShopOpener.IsRunning)
        {
            WorkflowOutcome = GearWorkflowOutcome.Failed;
            message = "Another vendor navigation or purchase operation is already running.";
            GearWorkflowStatus = message;
            return false;
        }

        RefreshInventory(clientState.IsLoggedIn, force: true);
        if (inventoryReadFailed)
        {
            WorkflowOutcome = GearWorkflowOutcome.Failed;
            message = "Inventory could not be read safely; no exchange route was started.";
            GearWorkflowStatus = message;
            return false;
        }

        RefreshExchangeShop(force: true);
        if (shopReader.IsPurchaseConfirmationOpen)
        {
            WorkflowOutcome = GearWorkflowOutcome.Failed;
            message = "Close the existing native purchase confirmation before starting another gear exchange.";
            GearWorkflowStatus = message;
            return false;
        }

        var allowedItemIds = targetQuantities != null
            ? targetQuantities.Keys.ToHashSet()
            : string.IsNullOrWhiteSpace(jobAbbreviationFilter)
                ? null
                : SearchItems(string.Empty, gearLevelFilter ?? 0, jobAbbreviationFilter, limit: 100)
                    .Select(item => item.ItemId)
                    .ToHashSet();
        gearWorkflowAllowedItemIds = allowedItemIds;

        gearWorkflowVendorIds = Profiles
            .Where(profile => profile.IsBuiltInPreset &&
                              profile.CurrencyItemId == PoeticsVendorCatalog.CurrencyItemId &&
                              (!gearLevelFilter.HasValue || profile.GearLevel == gearLevelFilter.Value) &&
                              profile.Items.Any(entry =>
                                  IsAutomaticPurchaseTarget(entry) &&
                                  (allowedItemIds == null || allowedItemIds.Contains(entry.ItemId)) &&
                                  IsSupportedPoeticsEntry(entry) &&
                                  GetMissingCount(entry) > 0))
            .OrderBy(profile => profile.GearLevel)
            .Select(profile => profile.Id)
            .ToList();

        if (gearWorkflowVendorIds.Count == 0)
        {
            WorkflowOutcome = GearWorkflowOutcome.NoWork;
            IsExchangePassExhausted = true;
            gearWorkflowAllowedItemIds = null;
            gearWorkflowTargetQuantities = null;
            message = targetQuantities == null
                ? "No checked Poetics gear is missing from your inventory. Check items in the Gear planner first."
                : "All planned intelligent gear upgrades are already in inventory; no purchase is required.";
            GearWorkflowStatus = message;
            return false;
        }

        gearWorkflowRunning = true;
        WorkflowOutcome = GearWorkflowOutcome.Running;
        gearWorkflowPhase = GearWorkflowPhase.Traveling;
        gearWorkflowVendorCursor = 0;
        gearWorkflowStartError = string.Empty;
        gearWorkflowCompletedVendorCount = 0;
        gearWorkflowHadSkippedItems = false;
        gearWorkflowVendorResults.Clear();
        vendorShopReadyHandled = false;

        GearWorkflowStatus = $"Selected-gear exchange started — {gearWorkflowVendorIds.Count} vendor location(s) contain missing target gear.";
        log.Information(
            "Started production multi-vendor Poetics gear exchange for {VendorCount} vendor location(s).",
            gearWorkflowVendorIds.Count);

        if (!StartNextGearExchangeVendor(out message))
        {
            IsDeferredVendorTravelFailure = vendorNavigation.LastFailureWasTeleportRequestRejected;
            StopGearExchangeWorkflow($"Could not start the first vendor route: {message}");
            return false;
        }

        message = GearWorkflowStatus;
        return true;
    }

    public void StopGearExchangeWorkflow(string reason = "Gear exchange workflow stopped by user.")
    {
        if (!gearWorkflowRunning)
        {
            WorkflowOutcome = GearWorkflowOutcome.Failed;
            GearWorkflowStatus = reason;
            return;
        }

        if (automaticPurchaseRunning)
            StopAutomaticPurchase(reason);

        if (vendorNavigation.IsRunning)
            vendorNavigation.Stop(reason);

        if (vendorShopOpener.IsRunning || vendorShopOpener.ShopReady)
            vendorShopOpener.Stop(reason);

        gearWorkflowRunning = false;
        WorkflowOutcome = GearWorkflowOutcome.Failed;
        gearWorkflowPhase = GearWorkflowPhase.Idle;
        gearWorkflowVendorIds.Clear();
        gearWorkflowAllowedItemIds = null;
        gearWorkflowTargetQuantities = null;
        gearWorkflowStartError = string.Empty;
        vendorShopReadyHandled = false;
        GearWorkflowStatus = reason;
        log.Information("Stopped multi-vendor gear exchange workflow: {Reason}", reason);
    }

    /// <summary>
    /// Advances the cross-vendor workflow. Call after the individual automatic-purchase
    /// tick so a completed purchase batch can safely start the next vendor route.
    /// </summary>
    public void TickGearExchangeWorkflow()
    {
        if (!gearWorkflowRunning)
            return;

        if (!clientState.IsLoggedIn)
        {
            StopGearExchangeWorkflow("Stopped because the character logged out.");
            return;
        }

        switch (gearWorkflowPhase)
        {
            case GearWorkflowPhase.Traveling:
                if (vendorNavigation.IsRunning)
                {
                    GearWorkflowStatus = $"Vendor {gearWorkflowVendorCursor + 1}/{gearWorkflowVendorIds.Count}: {VendorTravelStatus}";
                    return;
                }

                if (vendorShopOpener.IsRunning)
                {
                    GearWorkflowStatus = $"Vendor {gearWorkflowVendorCursor + 1}/{gearWorkflowVendorIds.Count}: {VendorShopOpeningStatus}";
                    return;
                }

                if (!vendorShopOpener.ShopReady || !shopReader.IsShopOpen || !vendorShopReadyHandled)
                {
                    IsDeferredVendorTravelFailure |= vendorNavigation.LastFailureWasTeleportRequestRejected;
                    var liveOffers = shopReader.Listings.Count == 0
                        ? "none"
                        : string.Join(" | ", shopReader.Listings.Select(x =>
                            $"{x.ItemId}:{x.Name} (row {x.Index}, cost {x.CostPerItem})"));
                    StopGearExchangeWorkflow(
                        $"Vendor route ended without opening the exchange shop. Travel: {VendorTravelStatus} Shop opener: {VendorShopOpeningStatus} Exchange addon visible: {shopReader.HasVisibleExchangeWindow}; parsed shop open: {shopReader.IsShopOpen}; reader: {shopReader.Status}; live offers: {liveOffers}");
                    return;
                }

                if (!string.IsNullOrWhiteSpace(gearWorkflowStartError))
                {
                    if (string.Equals(
                            gearWorkflowStartError,
                            "There are no enabled items missing from your inventory.",
                            StringComparison.Ordinal))
                    {
                        gearWorkflowVendorResults.Add($"{SelectedProfile?.NpcName ?? "Vendor"}: all checked items were already owned on arrival.");
                        gearWorkflowCompletedVendorCount++;
                        gearWorkflowPhase = GearWorkflowPhase.Advancing;
                        return;
                    }

                    StopGearExchangeWorkflow($"Could not start purchases at {SelectedProfile?.NpcName ?? "the current vendor"}: {gearWorkflowStartError}");
                    return;
                }

                if (automaticPurchaseRunning)
                {
                    gearWorkflowPhase = GearWorkflowPhase.Purchasing;
                    GearWorkflowStatus = $"Purchasing checked gear at {SelectedProfile?.NpcName ?? "the current vendor"}: {AutomaticPurchaseStatus}";
                    return;
                }

                StopGearExchangeWorkflow("The vendor shop opened, but its purchase sequence did not start.");
                return;

            case GearWorkflowPhase.Purchasing:
                if (automaticPurchaseRunning)
                {
                    GearWorkflowStatus = $"Vendor {gearWorkflowVendorCursor + 1}/{gearWorkflowVendorIds.Count}: {AutomaticPurchaseStatus}";
                    return;
                }

                if (AutomaticPurchaseStatus.StartsWith("Automatic purchasing finished", StringComparison.Ordinal))
                {
                    gearWorkflowCompletedVendorCount++;
                    gearWorkflowVendorResults.Add($"{SelectedProfile?.NpcName ?? "Vendor"}: {AutomaticPurchaseStatus}");
                    GearWorkflowStatus = $"Completed vendor {gearWorkflowCompletedVendorCount}/{gearWorkflowVendorIds.Count}: {AutomaticPurchaseStatus}";
                    gearWorkflowPhase = GearWorkflowPhase.Advancing;
                    return;
                }

                StopGearExchangeWorkflow($"Purchase sequence stopped at {SelectedProfile?.NpcName ?? "the current vendor"}: {AutomaticPurchaseStatus}");
                return;

            case GearWorkflowPhase.Advancing:
                if (vendorNavigation.IsRunning || vendorShopOpener.IsRunning)
                {
                    GearWorkflowStatus = $"Finishing the current vendor transition: {VendorTravelStatus}";
                    return;
                }

                gearWorkflowVendorCursor++;
                if (!StartNextGearExchangeVendor(out var nextMessage))
                {
                    IsDeferredVendorTravelFailure |= vendorNavigation.LastFailureWasTeleportRequestRejected;
                    StopGearExchangeWorkflow($"Could not continue to the next Poetics vendor: {nextMessage}");
                }
                return;
        }
    }

    private uint FindFirstMissingTargetItemId(ExchangeProfile profile) =>
        profile.Items
            .Where(entry =>
                IsAutomaticPurchaseTarget(entry) &&
                (gearWorkflowAllowedItemIds == null || gearWorkflowAllowedItemIds.Contains(entry.ItemId)) &&
                IsSupportedPoeticsEntry(entry) &&
                GetMissingCount(entry) > 0)
            .OrderBy(entry => GetCurrencyExchangePageOrder(entry.ItemId))
            .ThenBy(entry => entry.ItemId)
            .Select(entry => entry.ItemId)
            .FirstOrDefault();

    private bool StartNextGearExchangeVendor(out string message)
    {
        message = string.Empty;

        while (gearWorkflowVendorCursor < gearWorkflowVendorIds.Count)
        {
            var profileId = gearWorkflowVendorIds[gearWorkflowVendorCursor];
            var profile = configuration.ExchangeProfiles.FirstOrDefault(x => x.Id == profileId);
            if (profile == null)
            {
                gearWorkflowVendorCursor++;
                continue;
            }

            // Choose the NPC dialogue route from the first item that is actually
            // missing, not merely the first enabled item. An already-owned weapon
            // must not force the vendor into its Weapons-only route when the queue
            // contains armor or accessories.
            var firstMissingItemId = FindFirstMissingTargetItemId(profile);
            if (firstMissingItemId == 0)
            {
                gearWorkflowVendorCursor++;
                continue;
            }

            configuration.SelectedExchangeProfileId = profile.Id;
            saveConfiguration();

            // Clear the previous vendor's ready state before beginning Lifestream travel.
            // Otherwise the previous open shop could be mistaken for the next vendor's shop.
            vendorShopReadyHandled = false;
            gearWorkflowStartError = string.Empty;
            vendorShopOpener.Stop("Preparing the next Poetics vendor route.");

            if (!vendorNavigation.TryStart(profile, firstMissingItemId, out message))
                return false;

            gearWorkflowPhase = GearWorkflowPhase.Traveling;
            GearWorkflowStatus = $"Vendor {gearWorkflowVendorCursor + 1}/{gearWorkflowVendorIds.Count}: travelling to {profile.NpcName} ({profile.Name}, Lv.{profile.GearLevel}) — {message}";
            log.Information(
                "Started multi-vendor gear route {Current}/{Total} to {VendorName} ({ProfileName}, Lv.{GearLevel}) for first missing item {ItemId} ({ItemName}).",
                gearWorkflowVendorCursor + 1, gearWorkflowVendorIds.Count, profile.NpcName, profile.Name, profile.GearLevel,
                firstMissingItemId, catalog.FindItem(firstMissingItemId)?.Name ?? "unknown item");
            return true;
        }

        gearWorkflowRunning = false;
        IsExchangePassExhausted = true;
        WorkflowOutcome = gearWorkflowHadSkippedItems
            ? GearWorkflowOutcome.Failed
            : GearWorkflowOutcome.Completed;
        gearWorkflowPhase = GearWorkflowPhase.Idle;
        gearWorkflowVendorIds.Clear();
        gearWorkflowAllowedItemIds = null;
        gearWorkflowTargetQuantities = null;
        gearWorkflowStartError = string.Empty;
        vendorShopReadyHandled = false;
        var vendorSummary = gearWorkflowVendorResults.Count == 0
            ? string.Empty
            : $" Results: {string.Join(" | ", gearWorkflowVendorResults)}";
        GearWorkflowStatus = gearWorkflowHadSkippedItems
            ? $"Gear exchange pass exhausted: all configured vendors were checked, but one or more selected items were not available in the live shop this round. Farming can resume and the remaining items will be checked on a later Poetics cycle. Visited {gearWorkflowCompletedVendorCount} vendor location(s).{vendorSummary}"
            : $"Gear exchange workflow completed. Visited {gearWorkflowCompletedVendorCount} vendor location(s).{vendorSummary}";
        log.Information(
            "Multi-vendor gear exchange reached the end across {VendorCount} vendor(s); skipped items present={HadSkippedItems}.",
            gearWorkflowCompletedVendorCount, gearWorkflowHadSkippedItems);
        message = GearWorkflowStatus;
        return true;
    }

    public bool TryTravelToSelectedVendorNearestAetheryte(out string message)
    {
        message = string.Empty;
        var profile = SelectedProfile;
        if (profile == null)
        {
            message = "Select a vendor profile first.";
            return false;
        }

        if (profile.MapId > 0)
            return travelService.TryTeleportToNearestAetheryteFromMapCoordinates(
                profile.TerritoryId, profile.MapId, profile.MapX, profile.MapY, out message);

        if (profile.NpcPositionX == 0 && profile.NpcPositionY == 0 && profile.NpcPositionZ == 0)
        {
            message = "This custom vendor has no recorded position. Target it and use Record current target NPC.";
            return false;
        }

        return travelService.TryTeleportToNearestAetheryte(profile.TerritoryId, profile.NpcPosition, out message);
    }

    public bool TryGetNearestVendorAetheryte(out string name, out float distance, out string message)
    {
        name = string.Empty;
        distance = 0;
        message = string.Empty;
        var profile = SelectedProfile;
        if (profile == null)
        {
            message = "Select a vendor profile first.";
            return false;
        }

        if (profile.MapId > 0)
            return travelService.TryFindNearestAetheryteFromMapCoordinates(
                profile.TerritoryId, profile.MapId, profile.MapX, profile.MapY,
                out _, out name, out distance, out message);

        if (profile.NpcPositionX == 0 && profile.NpcPositionY == 0 && profile.NpcPositionZ == 0)
        {
            message = "This custom vendor has no recorded position.";
            return false;
        }

        return travelService.TryFindNearestAetheryte(
            profile.TerritoryId, profile.NpcPosition, out _, out name, out distance, out message);
    }

    public bool TryOpenSelectedVendorShop(out string message)
    {
        var profile = SelectedProfile;
        if (profile == null || !profile.IsBuiltInPreset)
        {
            message = "Select one of the built-in Poetics vendor profiles first.";
            return false;
        }

        RefreshInventory(clientState.IsLoggedIn, force: true);
        if (inventoryReadFailed)
        {
            message = "Inventory could not be read safely; the vendor route was not started.";
            return false;
        }

        var requestedItemId = FindFirstMissingTargetItemId(profile);
        return requestedItemId > 0
            ? vendorShopOpener.TryStart(profile, requestedItemId, out message)
            : vendorShopOpener.TryStartForProfile(profile, out message);
    }

    public void TickVendorShopOpener()
    {
        vendorShopOpener.Tick(SelectedProfile);

        if (!vendorShopOpener.ShopReady)
        {
            vendorShopReadyHandled = false;
            return;
        }

        if (vendorShopReadyHandled)
            return;

        vendorShopReadyHandled = true;

        if (gearWorkflowRunning)
        {
            if (!automaticPurchaseRunning &&
                !StartAutomaticPurchaseCore(out var workflowMessage))
            {
                gearWorkflowStartError = workflowMessage;
                AutomaticPurchaseStatus = $"Gear workflow could not start purchases at {SelectedProfile?.NpcName ?? "the current vendor"}: {workflowMessage}";
                log.Information("Gear workflow purchase start rejected at {VendorName}: {Reason}.",
                    SelectedProfile?.NpcName ?? "unknown vendor", workflowMessage);

                if (string.Equals(
                        workflowMessage,
                        "There are no enabled items missing from your inventory.",
                        StringComparison.Ordinal))
                    gearWorkflowPhase = GearWorkflowPhase.Advancing;
            }
            else if (automaticPurchaseRunning)
            {
                gearWorkflowPhase = GearWorkflowPhase.Purchasing;
                GearWorkflowStatus = $"Purchasing checked gear at {SelectedProfile?.NpcName ?? "the current vendor"}: {AutomaticPurchaseStatus}";
            }

            return;
        }

        if (!automaticPurchaseRunning && !StartAutomaticPurchase(out var message))
        {
            AutomaticPurchaseStatus = $"Poetics shop opened, but automatic purchasing did not start: {message}";
            log.Information("Poetics shop opened, but automatic purchasing did not start: {Reason}", message);
        }
    }

    public void StopVendorShopOpener() => vendorShopOpener.Stop();

    public bool TryStartVendorTravel(out string message)
    {
        var profile = SelectedProfile;
        if (profile == null)
        {
            message = "Select a vendor profile first.";
            return false;
        }

        RefreshInventory(clientState.IsLoggedIn, force: true);
        if (inventoryReadFailed)
        {
            message = "Inventory could not be read safely; vendor travel was not started.";
            return false;
        }

        var requestedItemId = FindFirstMissingTargetItemId(profile);
        return vendorNavigation.TryStart(profile, requestedItemId, out message);
    }

    public void StopVendorTravel() => vendorNavigation.Stop();

    public void TickVendorTravel() => vendorNavigation.Tick(SelectedProfile);

    public bool TryRecordTargetIsSelectedVendor(out string message)
    {
        message = string.Empty;
        var target = targetManager.Target;
        if (target == null || !target.IsValid() || target.ObjectKind != ObjectKind.EventNpc)
        {
            message = "Target the Poetics exchange NPC before purchasing.";
            return false;
        }

        var profile = configuration.ExchangeProfiles
            .OrderByDescending(x => x.IsBuiltInPreset)
            .FirstOrDefault(x => x.TerritoryId == clientState.TerritoryType && x.MatchesNpc(target.BaseId));
        if (profile == null)
        {
            message = "The targeted NPC is not one of the preconfigured Poetics vendors or a saved custom vendor. Use Record current target NPC only for a custom vendor.";
            return false;
        }

        if (configuration.SelectedExchangeProfileId != profile.Id)
        {
            configuration.SelectedExchangeProfileId = profile.Id;
            saveConfiguration();
        }

        return true;
    }

    private void TrySelectProfileForCurrentTarget()
    {
        var target = targetManager.Target;
        if (target == null || !target.IsValid() || target.ObjectKind != ObjectKind.EventNpc)
            return;

        var profile = configuration.ExchangeProfiles
            .OrderByDescending(x => x.IsBuiltInPreset)
            .FirstOrDefault(x => x.TerritoryId == clientState.TerritoryType && x.MatchesNpc(target.BaseId));
        if (profile != null && configuration.SelectedExchangeProfileId != profile.Id)
        {
            configuration.SelectedExchangeProfileId = profile.Id;
            saveConfiguration();
            Status = $"Automatically selected {profile.NpcName} — {profile.Name}.";
        }
    }

    public ExchangeItemEntry? FindProfileItem(uint itemId) =>
        configuration.ExchangeProfiles.SelectMany(x => x.Items).FirstOrDefault(x => x.ItemId == itemId);

    public void RemoveProfileItem(uint itemId)
    {
        var profile = configuration.ExchangeProfiles.FirstOrDefault(x => x.Items.Any(i => i.ItemId == itemId));
        var entry = profile?.Items.FirstOrDefault(x => x.ItemId == itemId);
        if (entry == null || profile == null)
            return;

        profile.Items.Remove(entry);
        saveConfiguration();
    }

    public void SetProfileItemEnabled(uint itemId, bool enabled)
    {
        SetProfileItemsEnabled([itemId], enabled);
    }

    public int SetProfileItemsEnabled(IEnumerable<uint> itemIds, bool enabled)
    {
        var changed = 0;
        foreach (var itemId in itemIds.Where(x => x > 0).Distinct())
        {
            var entry = FindProfileItem(itemId);
            if (entry == null || entry.Enabled == enabled)
                continue;

            entry.Enabled = enabled;
            changed++;
        }

        if (changed > 0)
            saveConfiguration();
        return changed;
    }

    public int ClearAllProfileItemSelections()
    {
        var changed = 0;
        foreach (var entry in configuration.ExchangeProfiles.SelectMany(profile => profile.Items))
        {
            if (!entry.Enabled)
                continue;

            entry.Enabled = false;
            changed++;
        }

        if (changed > 0)
            saveConfiguration();
        return changed;
    }

    private int GetCurrencyExchangePageOrder(uint itemId)
    {
        var item = catalog.FindItem(itemId);
        if (item == null)
            return 3;

        if (item.Slots.Any(x => x is "MainHand" or "OffHand"))
            return 0;
        if (item.Slots.Any(x => x is "Head" or "Body" or "Gloves" or "Legs" or "Feet"))
            return 1;
        if (item.Slots.Any(x => x is "Ears" or "Neck" or "Wrists" or "FingerL" or "FingerR"))
            return 2;
        return 3;
    }

    private bool IsSupportedPoeticsEntry(ExchangeItemEntry entry)
    {
        if (entry.CurrencyItemId != PoeticsVendorCatalog.CurrencyItemId)
            return false;

        var item = catalog.FindItem(entry.ItemId);
        return PoeticsVendorCatalog.IsSupportedPoeticsGear(item);
    }

    private ExchangeProfile CreateEmptyProfile()
    {
        var profile = new ExchangeProfile
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = "New exchange profile",
            TerritoryId = clientState.TerritoryType,
            NpcName = "Unassigned NPC"
        };
        configuration.ExchangeProfiles.Add(profile);
        configuration.SelectedExchangeProfileId = profile.Id;
        return profile;
    }

    private void NormalizeProfiles()
    {
        configuration.ExchangeProfiles ??= [];
        var originalProfiles = configuration.ExchangeProfiles.ToArray();
        foreach (var profile in originalProfiles)
        {
            if (string.IsNullOrWhiteSpace(profile.Id))
                profile.Id = Guid.NewGuid().ToString("N");
            profile.Items ??= [];
            profile.AdditionalNpcBaseIds ??= [];
        }

        var changed = false;
        var builtInProfiles = new Dictionary<string, ExchangeProfile>(StringComparer.Ordinal);
        foreach (var preset in PoeticsVendorCatalog.All)
        {
            var profile = originalProfiles.FirstOrDefault(x => string.Equals(x.VendorKey, preset.Key, StringComparison.Ordinal))
                          ?? originalProfiles.FirstOrDefault(x => string.Equals(x.Id, preset.Key, StringComparison.Ordinal));
            if (profile == null)
            {
                profile = new ExchangeProfile { Id = preset.Key, VendorKey = preset.Key };
                changed = true;
            }

            profile.IsBuiltInPreset = true;
            profile.VendorKey = preset.Key;
            profile.Name = $"{preset.GearSeries} · {preset.VendorName}";
            profile.GearLevel = preset.GearLevel;
            profile.VendorRole = preset.Role;
            profile.NpcName = preset.VendorName;
            profile.LocationName = preset.LocationName;
            profile.NpcBaseId = preset.NpcBaseId;
            profile.AdditionalNpcBaseIds = preset.AdditionalNpcBaseIds;
            profile.TerritoryId = preset.TerritoryId;
            profile.MapId = preset.MapId;
            profile.MapX = preset.MapX;
            profile.MapY = preset.MapY;
            profile.CurrencyItemId = PoeticsVendorCatalog.CurrencyItemId;
            builtInProfiles[preset.Key] = profile;
        }

        // Re-route every saved selection through the strict Poetics gear whitelist.
        // Eligible equipment is moved to its built-in Poetics vendor; all other-currency
        // gear, non-equipment items, and custom/obsolete vendor entries are discarded.
        var savedEntries = originalProfiles
            .SelectMany(profile => profile.Items.Select(entry => (SourceProfile: profile, Entry: entry)))
            .ToArray();
        var removedCount = 0;
        var migratedCount = 0;
        foreach (var profile in builtInProfiles.Values)
            profile.Items.Clear();

        foreach (var saved in savedEntries)
        {
            var sourceProfile = saved.SourceProfile;
            var entry = saved.Entry;
            if (entry.ItemId == 0)
            {
                removedCount++;
                continue;
            }

            var item = catalog.FindItem(entry.ItemId);
            var preset = item == null ? null : PoeticsVendorCatalog.FindForItem(item);
            if (item == null || !PoeticsVendorCatalog.IsSupportedPoeticsGear(item) || preset == null ||
                !builtInProfiles.TryGetValue(preset.Key, out var destination) || destination == null)
            {
                removedCount++;
                continue;
            }

            if (entry.CurrencyItemId != PoeticsVendorCatalog.CurrencyItemId)
            {
                entry.CurrencyCostPerItem = 0;
                changed = true;
            }

            entry.CurrencyItemId = PoeticsVendorCatalog.CurrencyItemId;
            entry.ItemName = item.Name;
            var normalizedTargetQuantity = Math.Clamp(entry.TargetQuantity, 0, 999);
            if (entry.TargetQuantity != normalizedTargetQuantity)
            {
                entry.TargetQuantity = normalizedTargetQuantity;
                changed = true;
            }

            var duplicate = destination.Items.FirstOrDefault(x => x.ItemId == entry.ItemId);
            if (duplicate == null)
            {
                destination.Items.Add(entry);
            }
            else
            {
                duplicate.Enabled |= entry.Enabled;
                var mergedTargetQuantity = Math.Max(duplicate.TargetQuantity, normalizedTargetQuantity);
                if (duplicate.TargetQuantity != mergedTargetQuantity)
                {
                    duplicate.TargetQuantity = mergedTargetQuantity;
                    changed = true;
                }
                duplicate.CurrencyItemId = PoeticsVendorCatalog.CurrencyItemId;
                if (duplicate.CurrencyCostPerItem <= 0)
                    duplicate.CurrencyCostPerItem = entry.CurrencyCostPerItem;
                changed = true;
            }

            if (!string.Equals(sourceProfile.Id, destination.Id, StringComparison.Ordinal))
                migratedCount++;
        }

        if (removedCount > 0 || migratedCount > 0 ||
            originalProfiles.Length != builtInProfiles.Count ||
            originalProfiles.Any(x => !x.IsBuiltInPreset))
            changed = true;

        configuration.ExchangeProfiles = builtInProfiles.Values
            .OrderBy(x => x.GearLevel)
            .ToList();

        if (!configuration.ExchangeProfiles.Any(x => x.Id == configuration.SelectedExchangeProfileId))
        {
            configuration.SelectedExchangeProfileId =
                configuration.ExchangeProfiles.FirstOrDefault()?.Id ?? string.Empty;
            changed = true;
        }

        if (changed)
        {
            saveConfiguration();
            log.Information(
                "Enforced Poetics-only gear planning: retained {ItemCount} supported equipment item(s), removed {RemovedCount} unsupported or non-Poetics item(s), migrated {MigratedCount} item(s) to built-in vendors.",
                configuration.ExchangeProfiles.Sum(x => x.Items.Count), removedCount, migratedCount);
        }
    }
}

internal sealed class ExchangeProfile
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsBuiltInPreset { get; set; }
    public string VendorKey { get; set; } = string.Empty;
    public int GearLevel { get; set; }
    public PoeticsVendorRole VendorRole { get; set; }
    public string LocationName { get; set; } = string.Empty;
    public uint TerritoryId { get; set; }
    public uint NpcBaseId { get; set; }
    public uint[] AdditionalNpcBaseIds { get; set; } = [];
    public string NpcName { get; set; } = string.Empty;
    public float NpcPositionX { get; set; }
    public float NpcPositionY { get; set; }
    public float NpcPositionZ { get; set; }
    public Vector3 NpcPosition => new(NpcPositionX, NpcPositionY, NpcPositionZ);
    public uint MapId { get; set; }
    public float MapX { get; set; }
    public float MapY { get; set; }
    public bool MatchesNpc(uint npcBaseId) => NpcBaseId == npcBaseId || AdditionalNpcBaseIds.Contains(npcBaseId);
    public uint CurrencyItemId { get; set; } = PoeticsVendorCatalog.CurrencyItemId;
    public List<ExchangeItemEntry> Items { get; set; } = [];
}

internal sealed class ExchangeItemEntry
{
    public uint ItemId { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public int TargetQuantity { get; set; } = 1;
    public uint CurrencyItemId { get; set; } = 28;
    public int CurrencyCostPerItem { get; set; }
    public bool Enabled { get; set; } = true;
}
