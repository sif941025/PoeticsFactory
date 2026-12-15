using System.Numerics;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace PoeticsFactory;

/// <summary>
/// Persists exchange profiles, performs localized game-data item search,
/// scans inventory, and coordinates guarded automatic and developer Item Exchange purchases.
/// </summary>
internal sealed class ExchangeProfileManager
{
    private readonly PluginConfiguration configuration;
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

    private enum DeveloperPurchasePhase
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

    private DeveloperPurchasePhase developerPurchasePhase;
    private uint developerPurchaseItemId;
    private int developerPurchaseQuantity;
    private int developerPurchaseBaselineCount;
    private long developerPurchaseExpectedCost;
    private DateTime developerPurchaseDeadlineUtc;
    private DateTime nextDeveloperPurchaseTickUtc;

    private bool automaticPurchaseRunning;
    private string automaticPurchaseProfileId = string.Empty;
    private List<uint> automaticPurchaseQueue = [];
    private readonly List<string> automaticPurchaseUnavailable = [];
    private int automaticPurchaseCursor;
    private uint automaticPurchaseItemId;
    private int automaticPurchaseQuantity;
    private long automaticPurchaseExpectedCost;
    private int automaticPurchaseBaselineCount;
    private DateTime automaticPurchaseDeadlineUtc;
    private DateTime nextAutomaticPurchaseTickUtc;
    private AutomaticPurchasePhase automaticPurchasePhase;
    private int automaticPurchaseSuccessCount;
    private uint automaticPurchasePageSwitchItemId;
    private DateTime automaticPurchasePageSwitchDeadlineUtc;
    private bool vendorShopReadyHandled;

    private bool gearWorkflowRunning;
    private bool gearWorkflowDeveloperMode;
    private GearWorkflowPhase gearWorkflowPhase;
    private List<string> gearWorkflowVendorIds = [];
    private int gearWorkflowVendorCursor;
    private string gearWorkflowStartError = string.Empty;
    private int gearWorkflowCompletedVendorCount;
    private readonly List<string> gearWorkflowVendorResults = [];

    public bool IsAutomaticPurchaseRunning => automaticPurchaseRunning;
    public bool IsGearWorkflowRunning => gearWorkflowRunning;
    public string GearWorkflowStatus { get; private set; } = "No gear exchange workflow has been started.";
    public string AutomaticPurchaseStatus { get; private set; } = "Automatic purchasing is idle.";
    public bool IsDeveloperPurchaseRunning => developerPurchasePhase != DeveloperPurchasePhase.Idle;
    public string DeveloperPurchaseStatus { get; private set; } = "Developer purchase test is idle.";

    public string Status { get; private set; } = "Built-in Poetics vendor locations are ready. No manual NPC recording is required for standard Poetics gear.";
    public string InventoryStatus { get; private set; } = "Inventory has not been scanned yet.";
    public string VendorNavigationStatus { get; private set; } = "Vendor navigation test has not been run.";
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

    public bool CanPlanItem(GameItemRecord item) => PoeticsVendorCatalog.IsSupportedPoeticsGear(item);

    public string GetVendorSummary(GameItemRecord item)
    {
        var preset = PoeticsVendorCatalog.FindForItem(item);
        return preset == null ? "No built-in Poetics vendor mapping" : $"{preset.VendorName} · {preset.LocationName}";
    }

    public ExchangeProfileManager(
        PluginConfiguration configuration,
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

    public bool AddOrSelectItem(uint itemId, out string message)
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
            message = preset == null
                ? $"Enabled {item.Name} in custom vendor profile {targetProfile.Name}."
                : $"Enabled {item.Name} → {preset.VendorName} ({preset.LocationName}).";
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
            message = preset == null
                ? $"Added {item.Name} to custom vendor profile {targetProfile.Name}."
                : $"Added {item.Name} → {preset.VendorName} ({preset.LocationName}).";
        }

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
        entry.TargetQuantity = item?.IsEquipment == true ? 1 : Math.Clamp(quantity, 1, 999);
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

    public void RefreshGameData()
    {
        catalog.Refresh();
        Status = $"Game item catalog refreshed ({catalog.LanguageCode}).";
    }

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

    public int GetMissingCount(ExchangeItemEntry entry) =>
        entry.ItemId == 0 ? 0 : Math.Max(0, entry.TargetQuantity - GetOwnedCount(entry.ItemId));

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

    public bool TryRequestDeveloperPurchase(ExchangeItemEntry entry, out string message)
    {
        message = string.Empty;
        if (gearWorkflowRunning)
        {
            message = "A selected-gear exchange workflow is already running.";
            return false;
        }

        if (!configuration.DeveloperModeEnabled)
        {
            message = "Enable Developer Mode before using direct exchange tests.";
            return false;
        }

        if (!clientState.IsLoggedIn)
        {
            message = "Log in before testing an exchange.";
            return false;
        }

        var profile = SelectedProfile;
        if (profile == null || entry.ItemId == 0)
        {
            message = "Select a vendor profile and a game item first.";
            return false;
        }

        if (!IsSupportedPoeticsEntry(entry))
        {
            message = "Only supported equipment purchased with Allagan Tomestones of Poetics can be exchanged by Poetics Factory.";
            return false;
        }

        if (!TryRecordTargetIsSelectedVendor(out message))
            return false;

        RefreshInventory(clientState.IsLoggedIn, force: true);
        RefreshExchangeShop(force: true);
        var missing = GetMissingCount(entry);
        if (missing <= 0)
        {
            message = "The target quantity is already owned; no exchange is needed.";
            return false;
        }

        var listing = FindShopListing(entry.ItemId);
        if (listing == null)
        {
            message = "The selected item is not on the currently open Item Exchange page. Select its category/subcategory in the game window, then scan again.";
            return false;
        }

        if (listing.CostPerItem == 0 || listing.CostPerItem > int.MaxValue)
        {
            message = "The live exchange price is zero or outside the supported range. No purchase was requested.";
            return false;
        }

        var cost = listing.CostFor(missing);
        var currencyBalance = shopReader.CurrencyBalance;
        var reserve = entry.CurrencyItemId == 28 ? configuration.PoeticsReserve : 0;
        var spendableCurrency = Math.Max(0L, (long)currencyBalance - reserve);
        if (cost > spendableCurrency)
        {
            var currencyName = catalog.FindItem(entry.CurrencyItemId)?.Name ?? $"currency {entry.CurrencyItemId}";
            message = $"Not enough {currencyName} after reserve. Needed {cost:N0}; spendable {spendableCurrency:N0}.";
            return false;
        }

        if (!TryStartDeveloperPurchase(entry.ItemId, missing, out message))
            return false;

        Status = message;
        return true;
    }

    public bool StartAutomaticPurchase(out string message) =>
        gearWorkflowRunning
            ? RejectGearWorkflowConflict(out message)
            : StartAutomaticPurchaseCore(allowDeveloperMode: false, out message);

    private bool RejectGearWorkflowConflict(out string message)
    {
        message = "A multi-vendor gear exchange workflow is already running.";
        return false;
    }

    private bool StartAutomaticPurchaseCore(bool allowDeveloperMode, out string message)
    {
        message = string.Empty;
        if (!clientState.IsLoggedIn)
        {
            message = "Log in before starting automatic purchases.";
            return false;
        }

        if (configuration.DeveloperModeEnabled && !allowDeveloperMode)
        {
            message = "Turn off Developer Mode before starting normal automatic purchasing.";
            return false;
        }

        if (!configuration.DeveloperModeEnabled && allowDeveloperMode)
        {
            message = "Enable Developer Mode before running the selected-gear test.";
            return false;
        }

        if (automaticPurchaseRunning)
        {
            message = "Automatic purchasing is already running.";
            return false;
        }

        if (developerPurchasePhase != DeveloperPurchasePhase.Idle)
        {
            message = "A Developer Mode purchase test is still running.";
            return false;
        }

        if (!TryRecordTargetIsSelectedVendor(out message))
            return false;

        RefreshInventory(clientState.IsLoggedIn, force: true);
        if (developerPurchasePhase != DeveloperPurchasePhase.Idle)
        {
            message = "A Developer Mode purchase test is still running.";
            return false;
        }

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
            .Where(x => x.Enabled && IsSupportedPoeticsEntry(x) && GetMissingCount(x) > 0)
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

        automaticPurchaseProfileId = profile.Id;
        automaticPurchaseCursor = 0;
        automaticPurchaseItemId = 0;
        automaticPurchaseBaselineCount = 0;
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
        // Require an open shop only while idle and preparing the next purchase.
        if (!shopReader.IsShopOpen && automaticPurchasePhase == AutomaticPurchasePhase.Idle)
        {
            StopAutomaticPurchase("Stopped because the Item Exchange window was closed before the next purchase.");
            return;
        }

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
                    automaticPurchasePhase = AutomaticPurchasePhase.WaitingForInventory;
                    automaticPurchaseDeadlineUtc = now.AddSeconds(12);
                    nextAutomaticPurchaseTickUtc = now.AddMilliseconds(500);
                    AutomaticPurchaseStatus = $"Confirmed {catalog.FindItem(automaticPurchaseItemId)?.Name ?? automaticPurchaseItemId.ToString()}; waiting for inventory verification.";
                }
                else if (now >= automaticPurchaseDeadlineUtc)
                {
                    StopAutomaticPurchase($"Stopped: {confirmMessage}");
                }
                else
                {
                    nextAutomaticPurchaseTickUtc = now.AddMilliseconds(300);
                    AutomaticPurchaseStatus = $"Waiting to confirm purchase: {confirmMessage}";
                }
                return;
            }

            if (now >= automaticPurchaseDeadlineUtc)
            {
                StopAutomaticPurchase("Stopped: the game's purchase confirmation dialog did not appear.");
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
            if (inventoryReadFailed)
            {
                StopAutomaticPurchase("Stopped because inventory could not be read for purchase verification.");
                return;
            }

            var currentCount = GetOwnedCount(automaticPurchaseItemId);
            if (currentCount > automaticPurchaseBaselineCount)
            {
                automaticPurchaseSuccessCount++;
                var itemName = catalog.FindItem(automaticPurchaseItemId)?.Name ?? automaticPurchaseItemId.ToString();
                AutomaticPurchaseStatus = $"Purchased {itemName}; inventory count {automaticPurchaseBaselineCount} → {currentCount}.";
                automaticPurchasePhase = AutomaticPurchasePhase.Idle;
                nextAutomaticPurchaseTickUtc = now.AddMilliseconds(500);
                return;
            }

            if (now >= automaticPurchaseDeadlineUtc)
            {
                var itemName = catalog.FindItem(automaticPurchaseItemId)?.Name ?? automaticPurchaseItemId.ToString();
                var reason = confirmationStillOpen
                    ? $"Stopped: the native Yes callback was invoked, but the SelectYesno prompt remained open and no inventory increase was detected for {itemName}. The game did not acknowledge the purchase."
                    : $"Stopped: the native confirmation closed, but no inventory increase was detected for {itemName}. Check the game message log and available inventory space.";
                StopAutomaticPurchase(reason);
                return;
            }

            AutomaticPurchaseStatus = confirmationStillOpen
                ? $"Native Yes callback was invoked, but the SelectYesno prompt is still open for {catalog.FindItem(automaticPurchaseItemId)?.Name ?? automaticPurchaseItemId.ToString()}; waiting for the game response."
                : $"Waiting for inventory verification: {currentCount}/{automaticPurchaseBaselineCount + automaticPurchaseQuantity}.";
            nextAutomaticPurchaseTickUtc = now.AddMilliseconds(500);
            return;
        }

        if (!shopReader.IsShopOpen)
        {
            // Currency Exchange's native purchase callback may close the parent shop
            // after the confirmation is accepted. If this vendor still has selected
            // items queued, reopen its exchange for the next item instead of ending the
            // entire all-checked-gear workflow after the first purchase.
            if (vendorShopOpener.IsRunning)
            {
                AutomaticPurchaseStatus = $"Reopening {profile.NpcName}'s exchange before the next selected item...";
                nextAutomaticPurchaseTickUtc = now.AddMilliseconds(300);
                return;
            }

            while (automaticPurchaseCursor < automaticPurchaseQueue.Count)
            {
                var nextItemId = automaticPurchaseQueue[automaticPurchaseCursor];
                var nextEntry = profile.Items.FirstOrDefault(x => x.ItemId == nextItemId && x.Enabled);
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
                if (!vendorShopOpener.TryStart(profile, nextItemId, out var reopenMessage))
                {
                    StopAutomaticPurchase(
                        $"Stopped after the previous purchase because {profile.NpcName}'s exchange could not be reopened for {catalog.FindItem(nextItemId)?.Name ?? nextEntry.ItemName}: {reopenMessage}");
                    return;
                }

                AutomaticPurchaseStatus = $"Reopening {profile.NpcName}'s exchange for {catalog.FindItem(nextItemId)?.Name ?? nextEntry.ItemName}...";
                log.Information(
                    "Reopening {VendorName}'s Poetics exchange for queued item {ItemId} after the previous confirmation closed the shop.",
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
            var entry = profile.Items.FirstOrDefault(x => x.ItemId == itemId && x.Enabled);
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
            if (item?.IsEquipment == true && entry.TargetQuantity != 1)
            {
                entry.TargetQuantity = 1;
                saveConfiguration();
            }

            var listing = FindShopListing(itemId);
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
                                StopAutomaticPurchase(
                                    $"Stopped: the selected Currency Exchange page did not expose {item?.Name ?? entry.ItemName} (Item ID {itemId}). {shopReader.Status} Offers: {offers}");
                                return;
                            }

                            var unavailableName = item?.Name ?? entry.ItemName;
                            if (!automaticPurchaseUnavailable.Contains(unavailableName, StringComparer.Ordinal))
                                automaticPurchaseUnavailable.Add(unavailableName);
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
                            StopAutomaticPurchase(
                                $"Stopped: the selected Currency Exchange page could not be resolved for {item?.Name ?? entry.ItemName} (Item ID {itemId}). {pageMessage} {shopReader.Status} Offers: {offers}");
                            return;
                        }

                        var unavailableName = item?.Name ?? entry.ItemName;
                        if (!automaticPurchaseUnavailable.Contains(unavailableName, StringComparer.Ordinal))
                            automaticPurchaseUnavailable.Add(unavailableName);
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
                var currencyName = catalog.FindItem(entry.CurrencyItemId)?.Name ?? "exchange currency";
                StopAutomaticPurchase($"Stopped: insufficient {currencyName}. Needed {requiredCurrency:N0}; spendable {spendableCurrency:N0} after reserve.");
                return;
            }

            RefreshInventory(clientState.IsLoggedIn, force: true);
            if (inventoryReadFailed)
            {
                StopAutomaticPurchase("Stopped because inventory could not be read before the next purchase.");
                return;
            }

            automaticPurchaseItemId = itemId;
            automaticPurchaseQuantity = quantity;
            automaticPurchaseExpectedCost = requiredCurrency;
            automaticPurchaseBaselineCount = GetOwnedCount(itemId);

            if (!shopReader.TryRequestPurchaseConfirmation(itemId, quantity, out var requestMessage))
            {
                StopAutomaticPurchase($"Stopped: could not request {listing.Name} × {quantity}. {requestMessage}");
                return;
            }

            automaticPurchasePhase = AutomaticPurchasePhase.WaitingForConfirmation;
            automaticPurchaseDeadlineUtc = now.AddSeconds(8);
            nextAutomaticPurchaseTickUtc = now.AddMilliseconds(200);
            AutomaticPurchaseStatus = $"Requested {listing.Name} × {quantity}; waiting for the native confirmation dialog.";
            return;
        }

        automaticPurchaseRunning = false;
        automaticPurchasePhase = AutomaticPurchasePhase.Idle;
        var unavailableSummary = automaticPurchaseUnavailable.Count == 0
            ? string.Empty
            : $" Not found in this vendor's live InclusionShop catalogue: {string.Join(", ", automaticPurchaseUnavailable.Take(5))}{(automaticPurchaseUnavailable.Count > 5 ? "…" : string.Empty)}.";
        AutomaticPurchaseStatus = $"Automatic purchasing finished. Verified {automaticPurchaseSuccessCount} purchase batch(es).{unavailableSummary}";
        log.Information("Automatic exchange purchasing finished. Verified {SuccessCount} batch(es); {UnavailableCount} selected item(s) were not on the visible shop page.",
            automaticPurchaseSuccessCount, automaticPurchaseUnavailable.Count);
    }

    /// <summary>
    /// Starts a complete exchange run for every checked Poetics item that is not already
    /// owned. The workflow visits each required built-in vendor in gear-level order.
    /// Developer Mode uses the same guarded purchase state machine, but requires an
    /// explicit user click and remains separate from threshold-triggered purchasing.
    /// </summary>
    public bool StartGearExchangeWorkflow(bool developerMode, out string message)
    {
        message = string.Empty;

        if (configuration.DeveloperModeEnabled != developerMode)
        {
            message = developerMode
                ? "Enable Developer Mode before testing the checked gear list."
                : "Disable Developer Mode before starting threshold-based automatic purchasing.";
            GearWorkflowStatus = message;
            return false;
        }

        if (!clientState.IsLoggedIn)
        {
            message = "Log in before starting the gear exchange workflow.";
            GearWorkflowStatus = message;
            return false;
        }

        if (gearWorkflowRunning || automaticPurchaseRunning ||
            developerPurchasePhase != DeveloperPurchasePhase.Idle ||
            vendorNavigation.IsRunning || vendorShopOpener.IsRunning)
        {
            message = "Another vendor navigation or purchase operation is already running.";
            GearWorkflowStatus = message;
            return false;
        }

        RefreshInventory(clientState.IsLoggedIn, force: true);
        if (inventoryReadFailed)
        {
            message = "Inventory could not be read safely; no exchange route was started.";
            GearWorkflowStatus = message;
            return false;
        }

        RefreshExchangeShop(force: true);
        if (shopReader.IsPurchaseConfirmationOpen)
        {
            message = "Close the existing native purchase confirmation before starting another gear exchange.";
            GearWorkflowStatus = message;
            return false;
        }

        gearWorkflowVendorIds = Profiles
            .Where(profile => profile.IsBuiltInPreset &&
                              profile.CurrencyItemId == PoeticsVendorCatalog.CurrencyItemId &&
                              profile.Items.Any(entry =>
                                  entry.Enabled &&
                                  IsSupportedPoeticsEntry(entry) &&
                                  GetMissingCount(entry) > 0))
            .OrderBy(profile => profile.GearLevel)
            .Select(profile => profile.Id)
            .ToList();

        if (gearWorkflowVendorIds.Count == 0)
        {
            message = "No checked Poetics gear is missing from your inventory. Check items in the Gear planner first.";
            GearWorkflowStatus = message;
            return false;
        }

        gearWorkflowRunning = true;
        gearWorkflowDeveloperMode = developerMode;
        gearWorkflowPhase = GearWorkflowPhase.Traveling;
        gearWorkflowVendorCursor = 0;
        gearWorkflowStartError = string.Empty;
        gearWorkflowCompletedVendorCount = 0;
        gearWorkflowVendorResults.Clear();
        vendorShopReadyHandled = false;

        var modeLabel = developerMode ? "Developer Mode test" : "Poetics threshold exchange";
        GearWorkflowStatus = $"{modeLabel} started — {gearWorkflowVendorIds.Count} vendor location(s) contain checked gear to exchange.";
        log.Information(
            "Started {WorkflowMode} for {VendorCount} Poetics vendor(s); developer mode {DeveloperMode}.",
            modeLabel, gearWorkflowVendorIds.Count, developerMode);

        if (!StartNextGearExchangeVendor(out message))
        {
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
        gearWorkflowPhase = GearWorkflowPhase.Idle;
        gearWorkflowVendorIds.Clear();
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
                    StopGearExchangeWorkflow(
                        $"Vendor route ended without opening the exchange shop. Travel: {VendorTravelStatus} Shop: {VendorShopOpeningStatus}");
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
                    StopGearExchangeWorkflow($"Could not continue to the next Poetics vendor: {nextMessage}");
                return;
        }
    }

    private bool StartNextGearExchangeVendor(out string message)
    {
        message = string.Empty;

        while (gearWorkflowVendorCursor < gearWorkflowVendorIds.Count)
        {
            var profileId = gearWorkflowVendorIds[gearWorkflowVendorCursor];
            var profile = configuration.ExchangeProfiles.FirstOrDefault(x => x.Id == profileId);
            if (profile == null ||
                !profile.Items.Any(entry => entry.Enabled && IsSupportedPoeticsEntry(entry) && GetMissingCount(entry) > 0))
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

            if (!vendorNavigation.TryStart(profile, out message))
                return false;

            gearWorkflowPhase = GearWorkflowPhase.Traveling;
            GearWorkflowStatus = $"Vendor {gearWorkflowVendorCursor + 1}/{gearWorkflowVendorIds.Count}: travelling to {profile.NpcName} ({profile.Name}, Lv.{profile.GearLevel}) — {message}";
            log.Information(
                "Started multi-vendor gear route {Current}/{Total} to {VendorName} ({ProfileName}, Lv.{GearLevel}).",
                gearWorkflowVendorCursor + 1, gearWorkflowVendorIds.Count, profile.NpcName, profile.Name, profile.GearLevel);
            return true;
        }

        gearWorkflowRunning = false;
        gearWorkflowPhase = GearWorkflowPhase.Idle;
        gearWorkflowVendorIds.Clear();
        gearWorkflowStartError = string.Empty;
        vendorShopReadyHandled = false;
        var vendorSummary = gearWorkflowVendorResults.Count == 0
            ? string.Empty
            : $" Results: {string.Join(" | ", gearWorkflowVendorResults)}";
        GearWorkflowStatus = $"Gear exchange workflow completed. Visited {gearWorkflowCompletedVendorCount} vendor location(s).{vendorSummary}";
        log.Information("Multi-vendor gear exchange workflow completed across {VendorCount} vendor(s).", gearWorkflowCompletedVendorCount);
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

        return vendorShopOpener.TryStartForProfile(profile, out message);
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
                !StartAutomaticPurchaseCore(gearWorkflowDeveloperMode, out var workflowMessage))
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

        if (configuration.DeveloperModeEnabled)
        {
            AutomaticPurchaseStatus = "Poetics shop is open. Developer Mode is enabled; use the selected-gear test button or Developer Tools.";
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

        return vendorNavigation.TryStart(profile, out message);
    }

    public void StopVendorTravel() => vendorNavigation.Stop();

    public void TickVendorTravel() => vendorNavigation.Tick(SelectedProfile);

    public bool TryStartVendorNavigationTest(out string message)
    {
        message = string.Empty;
        VendorNavigationStatus = "Validating the selected Poetics vendor...";

        if (!configuration.DeveloperModeEnabled)
        {
            message = "Enable Developer Mode before running the VNAV navigation test.";
            VendorNavigationStatus = message;
            return false;
        }

        if (!clientState.IsLoggedIn)
        {
            message = "Log in before testing vendor navigation.";
            VendorNavigationStatus = message;
            return false;
        }

        if (!TryRecordTargetIsSelectedVendor(out message))
        {
            VendorNavigationStatus = message;
            return false;
        }

        var profile = SelectedProfile;
        if (profile == null || profile.TerritoryId != clientState.TerritoryType)
        {
            message = "The selected vendor profile is not in the current territory.";
            VendorNavigationStatus = message;
            return false;
        }

        if (!vendorNavigation.TryStart(profile, out message))
        {
            VendorNavigationStatus = message;
            log.Warning("Vendor navigation diagnostic was rejected: {Reason}", message);
            return false;
        }

        VendorNavigationStatus = vendorNavigation.Status;
        log.Information("Started safe front-side vendor navigation diagnostic: {Message}", message);
        return true;
    }

    public void StopVendorNavigationTest()
    {
        vendorNavigation.Stop("Vendor navigation diagnostic stopped by user.");
        VendorNavigationStatus = vendorNavigation.Status;
        log.Information("Vendor navigation test stop requested.");
    }

    public bool TryRecordTargetIsSelectedVendor(out string message)
    {
        message = string.Empty;
        var target = targetManager.Target;
        if (target == null || !target.IsValid() || target.ObjectKind != ObjectKind.EventNpc)
        {
            message = "Target the Poetics exchange NPC before testing this exchange.";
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

    public bool IsDeveloperModeEnabled => configuration.DeveloperModeEnabled;

    public void SetDeveloperModeEnabled(bool enabled)
    {
        if (gearWorkflowRunning)
            return;

        if (enabled && automaticPurchaseRunning)
            StopAutomaticPurchase("Stopped because Developer Mode was enabled.");

        configuration.DeveloperModeEnabled = enabled;
        saveConfiguration();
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
        var entry = FindProfileItem(itemId);
        if (entry == null)
            return;

        entry.Enabled = enabled;
        saveConfiguration();
    }

    public bool TryRequestDeveloperListingPurchase(ExchangeShopListing listing, int quantity, out string message)
    {
        message = string.Empty;
        if (gearWorkflowRunning)
        {
            message = "A selected-gear exchange workflow is already running.";
            return false;
        }

        if (!configuration.DeveloperModeEnabled)
        {
            message = "Enable Developer Mode before using direct exchange tests.";
            return false;
        }

        if (!TryRecordTargetIsSelectedVendor(out message))
            return false;

        RefreshInventory(clientState.IsLoggedIn, force: true);
        RefreshExchangeShop(force: true);
        var liveListing = FindShopListing(listing.ItemId);
        if (liveListing == null || liveListing.Index != listing.Index)
        {
            message = "The visible Item Exchange offers changed. Scan the window again before testing.";
            return false;
        }

        if (quantity <= 0 || (liveListing.MaxAmount > 0 && quantity > liveListing.MaxAmount))
        {
            message = $"Quantity must be between 1 and {Math.Max(1, liveListing.MaxAmount)}.";
            return false;
        }

        var currentProfile = SelectedProfile;
        var liveItem = catalog.FindItem(liveListing.ItemId);
        if (currentProfile == null || !currentProfile.IsBuiltInPreset ||
            currentProfile.CurrencyItemId != PoeticsVendorCatalog.CurrencyItemId)
        {
            message = "Live-offer tests are restricted to the built-in Allagan Tomestones of Poetics vendors.";
            return false;
        }

        // Developer live-offer testing is intentionally broader than the normal gear
        // planner: any equipment currently listed in the selected Poetics exchange page
        // can be tested, including accessories not yet present in the planner's curated
        // five-series Item ID catalog. Normal saved/automatic purchases remain whitelisted.
        if (liveItem is not { IsEquipment: true })
        {
            message = "Developer live-offer tests are limited to equipment. Select an armor piece, weapon or accessory from the current Poetics exchange page.";
            return false;
        }

        if (liveListing.CostPerItem == 0)
        {
            message = "The live exchange price is zero. No purchase was requested.";
            return false;
        }

        var required = liveListing.CostFor(quantity);
        var currencyItemId = PoeticsVendorCatalog.CurrencyItemId;
        var reserve = configuration.PoeticsReserve;
        var spendableCurrency = Math.Max(0L, (long)shopReader.CurrencyBalance - reserve);
        if (required > spendableCurrency)
        {
            var currencyName = catalog.FindItem(currencyItemId)?.Name ?? $"currency {currencyItemId}";
            message = $"Not enough {currencyName} after reserve. Needed {required:N0}; spendable {spendableCurrency:N0}.";
            return false;
        }

        return TryStartDeveloperPurchase(liveListing.ItemId, quantity, out message);
    }

    private bool TryStartDeveloperPurchase(uint itemId, int quantity, out string message)
    {
        message = string.Empty;
        if (developerPurchasePhase != DeveloperPurchasePhase.Idle)
        {
            message = "Another Developer Mode purchase test is already waiting for confirmation or inventory verification.";
            return false;
        }

        if (automaticPurchaseRunning)
        {
            message = "Stop normal automatic purchasing before starting a Developer Mode test.";
            return false;
        }

        RefreshInventory(clientState.IsLoggedIn, force: true);
        if (inventoryReadFailed)
        {
            message = "Inventory could not be read safely; the test purchase was not requested.";
            return false;
        }

        RefreshExchangeShop(force: true);
        if (!shopReader.IsShopOpen || shopReader.IsPurchaseConfirmationOpen)
        {
            message = shopReader.IsPurchaseConfirmationOpen
                ? "Close the existing exchange confirmation before starting another test."
                : "Open the selected Poetics vendor's exchange window before testing.";
            return false;
        }

        var listing = FindShopListing(itemId);
        if (listing == null)
        {
            message = "The requested item is no longer present on the current exchange page. Scan the shop again.";
            return false;
        }

        if (quantity <= 0 || (listing.MaxAmount > 0 && quantity > listing.MaxAmount))
        {
            message = $"Quantity must be between 1 and {Math.Max(1, listing.MaxAmount)}.";
            return false;
        }

        if (listing.CostPerItem == 0)
        {
            message = "The live exchange price is zero. No purchase was requested.";
            return false;
        }

        var reserve = configuration.PoeticsReserve;
        var spendable = Math.Max(0L, (long)shopReader.CurrencyBalance - reserve);
        var required = listing.CostFor(quantity);
        if (required > spendable)
        {
            message = $"Not enough Poetics after reserve. Needed {required:N0}; spendable {spendable:N0}.";
            return false;
        }

        var baseline = GetOwnedCount(itemId);
        if (!shopReader.TryRequestPurchaseConfirmation(itemId, quantity, out var requestMessage))
        {
            message = requestMessage;
            return false;
        }

        developerPurchaseItemId = itemId;
        developerPurchaseQuantity = quantity;
        developerPurchaseExpectedCost = required;
        developerPurchaseBaselineCount = baseline;
        developerPurchaseDeadlineUtc = DateTime.UtcNow.AddSeconds(10);
        nextDeveloperPurchaseTickUtc = DateTime.UtcNow.AddMilliseconds(200);
        developerPurchasePhase = DeveloperPurchasePhase.WaitingForConfirmation;
        DeveloperPurchaseStatus = $"Requested {listing.Name} × {quantity}. Waiting for the native confirmation; Poetics Factory will press Exchange and verify inventory.";
        message = DeveloperPurchaseStatus;
        log.Information("Developer test purchase requested for item {ItemId} x{Quantity}; baseline inventory {Baseline}.",
            itemId, quantity, baseline);
        return true;
    }

    public void TickDeveloperPurchase()
    {
        if (developerPurchasePhase == DeveloperPurchasePhase.Idle ||
            DateTime.UtcNow < nextDeveloperPurchaseTickUtc)
            return;

        var now = DateTime.UtcNow;
        if (!clientState.IsLoggedIn)
        {
            StopDeveloperPurchase("Stopped because the character logged out.");
            return;
        }

        RefreshInventory(clientState.IsLoggedIn, force: true);
        if (inventoryReadFailed)
        {
            StopDeveloperPurchase("Stopped because inventory could not be read for test-purchase verification.");
            return;
        }

        var currentCount = GetOwnedCount(developerPurchaseItemId);
        var expectedCount = developerPurchaseBaselineCount + developerPurchaseQuantity;
        if (currentCount >= expectedCount)
        {
            DeveloperPurchaseStatus = $"Verified test purchase: {catalog.FindItem(developerPurchaseItemId)?.Name ?? developerPurchaseItemId.ToString()} × {developerPurchaseQuantity}. Inventory {developerPurchaseBaselineCount} → {currentCount}.";
            log.Information("Developer test purchase verified for item {ItemId}: {Baseline} -> {Current}.",
                developerPurchaseItemId, developerPurchaseBaselineCount, currentCount);
            developerPurchasePhase = DeveloperPurchasePhase.Idle;
            return;
        }

        if (developerPurchasePhase == DeveloperPurchasePhase.WaitingForConfirmation)
        {
            shopReader.Refresh(force: true);
            if (shopReader.IsPurchaseConfirmationOpen)
            {
                var currencyName = catalog.FindItem(PoeticsVendorCatalog.CurrencyItemId)?.Name ?? string.Empty;
                if (shopReader.TryConfirmPurchaseDialog(
                        developerPurchaseItemId,
                        developerPurchaseQuantity,
                        developerPurchaseExpectedCost,
                        currencyName,
                        out var confirmMessage))
                {
                    developerPurchasePhase = DeveloperPurchasePhase.WaitingForInventory;
                    developerPurchaseDeadlineUtc = now.AddSeconds(15);
                    nextDeveloperPurchaseTickUtc = now.AddMilliseconds(500);
                    DeveloperPurchaseStatus = $"Confirmed {catalog.FindItem(developerPurchaseItemId)?.Name ?? developerPurchaseItemId.ToString()}; waiting for the inventory count to increase.";
                    log.Information("Auto-confirmed Developer Mode purchase of item {ItemId} x{Quantity}.",
                        developerPurchaseItemId, developerPurchaseQuantity);
                }
                else if (now >= developerPurchaseDeadlineUtc)
                {
                    StopDeveloperPurchase($"Could not click the native Exchange button: {confirmMessage}");
                }
                else
                {
                    DeveloperPurchaseStatus = $"Waiting for native confirmation button: {confirmMessage}";
                    nextDeveloperPurchaseTickUtc = now.AddMilliseconds(300);
                }

                return;
            }

            if (now >= developerPurchaseDeadlineUtc)
            {
                StopDeveloperPurchase("Stopped because the native purchase confirmation dialog did not appear.");
                return;
            }

            DeveloperPurchaseStatus = "Waiting for the native exchange confirmation dialog...";
            nextDeveloperPurchaseTickUtc = now.AddMilliseconds(200);
            return;
        }

        shopReader.Refresh(force: true);
        var developerConfirmationStillOpen = shopReader.IsPurchaseConfirmationOpen;
        if (now >= developerPurchaseDeadlineUtc)
        {
            var itemName = catalog.FindItem(developerPurchaseItemId)?.Name ?? developerPurchaseItemId.ToString();
            var reason = developerConfirmationStillOpen
                ? $"The native Yes callback was invoked, but the SelectYesno prompt remained open and no inventory increase was detected for {itemName}."
                : $"The native confirmation closed, but no inventory increase was detected for {itemName}. Check the game message log and available inventory space.";
            StopDeveloperPurchase(reason);
            return;
        }

        DeveloperPurchaseStatus = developerConfirmationStillOpen
            ? $"Native Yes callback was invoked, but the SelectYesno prompt is still open for {catalog.FindItem(developerPurchaseItemId)?.Name ?? developerPurchaseItemId.ToString()}; waiting for the game response."
            : $"Waiting for inventory verification: {currentCount}/{expectedCount}.";
        nextDeveloperPurchaseTickUtc = now.AddMilliseconds(500);
    }

    private void StopDeveloperPurchase(string reason)
    {
        developerPurchasePhase = DeveloperPurchasePhase.Idle;
        DeveloperPurchaseStatus = reason;
        log.Information("Developer test purchase stopped: {Reason}", reason);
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
            entry.TargetQuantity = 1;

            var duplicate = destination.Items.FirstOrDefault(x => x.ItemId == entry.ItemId);
            if (duplicate == null)
            {
                destination.Items.Add(entry);
            }
            else
            {
                duplicate.Enabled |= entry.Enabled;
                duplicate.TargetQuantity = 1;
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
