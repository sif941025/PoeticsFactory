using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace PoeticsFactory;

/// <summary>
/// Persists exchange profiles, performs localized game-data item search,
/// scans inventory, and exposes a guarded developer-only Item Exchange test path.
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
    private readonly Dictionary<uint, int> inventoryCounts = [];
    private DateTime nextInventoryRefreshUtc = DateTime.MinValue;
    private bool inventoryReadFailed;

    public string Status { get; private set; } = "Record an Event NPC vendor to create an exchange profile.";
    public string InventoryStatus { get; private set; } = "Inventory has not been scanned yet.";
    public string LanguageCode => catalog.LanguageCode;
    public bool IsLoggedIn => clientState.IsLoggedIn;
    public IReadOnlyList<ExchangeShopListing> ShopListings => shopReader.Listings;
    public string ShopStatus => shopReader.Status;
    public bool IsShopOpen => shopReader.IsShopOpen;
    public bool IsPurchaseConfirmationOpen => shopReader.IsPurchaseConfirmationOpen;
    public uint ShopCurrencyBalance => shopReader.CurrencyBalance;
    public IReadOnlyList<GameJobOption> Jobs => catalog.Jobs;

    public IReadOnlyList<ExchangeProfile> Profiles => configuration.ExchangeProfiles;

    public ExchangeProfile? SelectedProfile =>
        configuration.ExchangeProfiles.FirstOrDefault(x => x.Id == configuration.SelectedExchangeProfileId)
        ?? configuration.ExchangeProfiles.FirstOrDefault();

    public ExchangeProfileManager(
        PluginConfiguration configuration,
        IClientState clientState,
        ITargetManager targetManager,
        IPluginLog log,
        Action saveConfiguration,
        GameDataCatalog catalog,
        InclusionShopReader shopReader,
        PoeticsBalanceReader poeticsBalance)
    {
        this.configuration = configuration;
        this.clientState = clientState;
        this.targetManager = targetManager;
        this.log = log;
        this.saveConfiguration = saveConfiguration;
        this.catalog = catalog;
        this.shopReader = shopReader;
        this.poeticsBalance = poeticsBalance;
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

        var existing = configuration.ExchangeProfiles.FirstOrDefault(x =>
            x.TerritoryId == clientState.TerritoryType && x.NpcBaseId == target.BaseId);

        if (existing != null)
        {
            existing.NpcName = target.Name.TextValue;
            existing.Name = target.Name.TextValue;
            configuration.SelectedExchangeProfileId = existing.Id;
            Status = $"Selected existing vendor profile: {existing.Name}.";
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
            NpcName = npcName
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

        configuration.ExchangeProfiles.Remove(profile);
        configuration.SelectedExchangeProfileId = configuration.ExchangeProfiles.FirstOrDefault()?.Id ?? string.Empty;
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
        catalog.SearchItems(query, equipmentLevel, jobAbbreviation, slot, limit);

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
        var profile = SelectedProfile;
        var item = catalog.FindItem(itemId);
        if (profile == null || item == null)
        {
            message = profile == null ? "Record or select a vendor profile first." : "The selected item is not present in the current game data.";
            return false;
        }

        var existing = profile.Items.FirstOrDefault(x => x.ItemId == itemId);
        if (existing != null)
        {
            existing.Enabled = true;
            message = $"{item.Name} is already in this profile; it has been enabled.";
        }
        else
        {
            profile.Items.Add(new ExchangeItemEntry
            {
                ItemId = item.ItemId,
                ItemName = item.Name,
                TargetQuantity = item.IsEquipment ? 1 : 1,
                CurrencyItemId = profile.CurrencyItemId,
                CurrencyCostPerItem = FindShopListing(item.ItemId)?.CostPerItem is uint cost ? (int)Math.Min(int.MaxValue, cost) : 0,
                Enabled = true
            });
            message = $"Added {item.Name} to the selected exchange profile.";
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

    public string GetDeveloperPurchaseReadiness(ExchangeItemEntry entry)
    {
        if (!configuration.DeveloperModeEnabled)
            return "Blocked: Enable Developer Mode to run exchange tests.";
        if (!clientState.IsLoggedIn)
            return "Blocked: Log in to a character first.";
        if (!entry.Enabled)
            return "Blocked: Check this item in the purchase list first.";

        var profile = SelectedProfile;
        if (profile == null || entry.ItemId == 0 || !profile.Items.Contains(entry))
            return "Blocked: Select a valid vendor profile item first.";

        if (!TryRecordTargetIsSelectedVendor(out var vendorMessage))
            return $"Blocked: {vendorMessage}";
        if (!shopReader.IsShopOpen)
            return $"Blocked: {shopReader.Status}";
        if (shopReader.IsPurchaseConfirmationOpen)
            return "Waiting: Close or confirm the currently open purchase dialog before starting another test.";

        var missing = GetMissingCount(entry);
        if (missing <= 0)
            return "Complete: The target owned quantity has already been reached.";

        var listing = FindShopListing(entry.ItemId);
        if (listing == null)
            return "Blocked: This item is not on the currently visible exchange page. Select its category/subcategory in-game, then scan again.";
        if (listing.CostPerItem > int.MaxValue)
            return "Blocked: The exchange cost is outside the supported range.";

        var reserve = entry.CurrencyItemId == 28 ? configuration.PoeticsReserve : 0;
        var spendableCurrency = Math.Max(0L, (long)shopReader.CurrencyBalance - reserve);
        var maxByShop = listing.MaxAmount > 0 ? Math.Min(missing, listing.MaxAmount) : missing;
        var maxAffordable = listing.CostPerItem == 0
            ? maxByShop
            : (int)Math.Min(int.MaxValue, spendableCurrency / listing.CostPerItem);
        var requestQuantity = Math.Min(maxByShop, maxAffordable);

        if (requestQuantity <= 0)
        {
            var currencyName = catalog.FindItem(entry.CurrencyItemId)?.Name ?? $"currency {entry.CurrencyItemId}";
            return $"Blocked: Not enough {currencyName} after reserve. Available: {spendableCurrency:N0}; cost per item: {listing.CostPerItem:N0}.";
        }

        return requestQuantity < missing
            ? $"Ready: Request ×{requestQuantity} now; {missing - requestQuantity} will remain after this exchange."
            : $"Ready: Request ×{requestQuantity}.";
    }

    public bool TryRequestDeveloperPurchase(ExchangeItemEntry entry, out string message)
    {
        message = string.Empty;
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
        if (profile == null || entry.ItemId == 0 || !profile.Items.Contains(entry))
        {
            message = "Select a vendor profile and a game item first.";
            return false;
        }

        if (!entry.Enabled)
        {
            message = "Enable this item in the purchase list before testing it.";
            return false;
        }

        if (!TryRecordTargetIsSelectedVendor(out message))
            return false;

        RefreshInventory(clientState.IsLoggedIn, force: true);
        RefreshExchangeShop(force: true);

        if (shopReader.IsPurchaseConfirmationOpen)
        {
            message = "A purchase confirmation is already open. Finish or close it before requesting another exchange.";
            return false;
        }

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

        if (listing.CostPerItem > int.MaxValue)
        {
            message = "The exchange cost is outside the supported range.";
            return false;
        }

        var reserve = entry.CurrencyItemId == 28 ? configuration.PoeticsReserve : 0;
        var spendableCurrency = Math.Max(0L, (long)shopReader.CurrencyBalance - reserve);
        var maxByShop = listing.MaxAmount > 0 ? Math.Min(missing, listing.MaxAmount) : missing;
        var maxAffordable = listing.CostPerItem == 0
            ? maxByShop
            : (int)Math.Min(int.MaxValue, spendableCurrency / listing.CostPerItem);
        var requestQuantity = Math.Min(maxByShop, maxAffordable);

        if (requestQuantity <= 0)
        {
            var currencyName = catalog.FindItem(entry.CurrencyItemId)?.Name ?? $"currency {entry.CurrencyItemId}";
            message = $"Not enough {currencyName} after reserve. Available: {spendableCurrency:N0}; cost per item: {listing.CostPerItem:N0}.";
            return false;
        }

        if (!shopReader.TryRequestPurchaseConfirmation(entry.ItemId, requestQuantity, out message))
            return false;

        if (requestQuantity < missing)
            message += $" Remaining target gap after this exchange: {missing - requestQuantity}.";
        Status = message;
        return true;
    }

    public bool TryRecordTargetIsSelectedVendor(out string message)
    {
        message = string.Empty;
        var profile = SelectedProfile;
        if (profile == null)
        {
            message = "Select a vendor profile first.";
            return false;
        }

        var target = targetManager.Target;
        if (target == null || !target.IsValid() || target.ObjectKind != ObjectKind.EventNpc ||
            target.BaseId != profile.NpcBaseId || clientState.TerritoryType != profile.TerritoryId)
        {
            message = "Target the NPC saved in the selected profile before testing this exchange.";
            return false;
        }

        return true;
    }

    public bool IsDeveloperModeEnabled => configuration.DeveloperModeEnabled;

    public void SetDeveloperModeEnabled(bool enabled)
    {
        configuration.DeveloperModeEnabled = enabled;
        saveConfiguration();
    }

    public ExchangeItemEntry? FindProfileItem(uint itemId) =>
        SelectedProfile?.Items.FirstOrDefault(x => x.ItemId == itemId);

    public void RemoveProfileItem(uint itemId)
    {
        var entry = FindProfileItem(itemId);
        if (entry != null)
            RemoveItem(entry);
    }

    public bool TryRequestDeveloperListingPurchase(ExchangeShopListing listing, int quantity, out string message)
    {
        message = string.Empty;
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

        var required = liveListing.CostFor(quantity);
        var currencyItemId = SelectedProfile?.CurrencyItemId ?? 28u;
        var reserve = currencyItemId == 28 ? configuration.PoeticsReserve : 0;
        var spendableCurrency = Math.Max(0L, (long)shopReader.CurrencyBalance - reserve);
        if (required > spendableCurrency)
        {
            var currencyName = catalog.FindItem(currencyItemId)?.Name ?? $"currency {currencyItemId}";
            message = $"Not enough {currencyName} after reserve. Needed {required:N0}; spendable {spendableCurrency:N0}.";
            return false;
        }

        return shopReader.TryRequestPurchaseConfirmation(liveListing.ItemId, quantity, out message);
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
        foreach (var profile in configuration.ExchangeProfiles)
        {
            if (string.IsNullOrWhiteSpace(profile.Id))
                profile.Id = Guid.NewGuid().ToString("N");
            profile.Items ??= [];
            foreach (var entry in profile.Items)
            {
                if (entry.ItemId == 0)
                    entry.Enabled = false;
                if (entry.TargetQuantity < 1)
                    entry.TargetQuantity = 1;
            }
        }

        if (!configuration.ExchangeProfiles.Any(x => x.Id == configuration.SelectedExchangeProfileId))
            configuration.SelectedExchangeProfileId = configuration.ExchangeProfiles.FirstOrDefault()?.Id ?? string.Empty;
    }
}

internal sealed class ExchangeProfile
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public uint TerritoryId { get; set; }
    public uint NpcBaseId { get; set; }
    public string NpcName { get; set; } = string.Empty;
    public uint CurrencyItemId { get; set; } = 28;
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
