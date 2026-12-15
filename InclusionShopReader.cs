using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace PoeticsFactory;

internal sealed class InclusionShopReader
{
    private const string ShopAddonName = "InclusionShop";
    private const string CurrencyShopAddonName = "ShopExchangeCurrency";
    private const string ConfirmAddonName = "ShopExchangeItemDialog";

    // ShopExchangeCurrency is the separate "Currency Exchange" UI used by
    // Auriana and the other Poetics vendors. Its live rows are not InclusionShop rows.
    private const int CurrencyEntryCountValueIndex = 4;
    private const int CurrencyBalanceValueIndex = 86;
    private const int CurrencyItemIdStartIndex = 1066;
    private const int CurrencyCostStartIndex = 456;
    private const int CurrencyRowIndexStartIndex = 1310;
    private const int EntryCountValueIndex = 298;
    private const int FirstEntryValueIndex = 300;
    private const int EntryStride = 18;
    private const int InclusionCurrencyBalanceValueIndex = 297;
    private const int ItemIdOffset = 0;
    private const int OwnedOffset = 4;
    private const int CostOffset = 11;
    private const int MaxAmountOffset = 14;
    private const int FlagsOffset = 15;
    private const int IndexOffset = 16;
    private const int CanSelectAmountFlag = 0x2;
    private const int MaxVisibleEntries = 60;

    private readonly IGameGui gameGui;
    private readonly IPluginLog log;
    private readonly GameDataCatalog catalog;
    private DateTime nextScanUtc = DateTime.MinValue;
    private ExchangeShopKind shopKind;

    private enum ExchangeShopKind { None, InclusionShop, CurrencyExchange }

    public bool IsCurrencyExchangeShop => shopKind == ExchangeShopKind.CurrencyExchange;
    public string Status { get; private set; } = "Open an NPC Item Exchange window to scan its offers.";
    public uint CurrencyBalance { get; private set; }
    public bool IsShopOpen { get; private set; }
    public bool IsPurchaseConfirmationOpen { get; private set; }
    public IReadOnlyList<ExchangeShopListing> Listings { get; private set; } = [];

    public InclusionShopReader(IGameGui gameGui, IPluginLog log, GameDataCatalog catalog)
    {
        this.gameGui = gameGui;
        this.log = log;
        this.catalog = catalog;
    }

    public bool Refresh(bool force = false)
    {
        if (!force && DateTime.UtcNow < nextScanUtc)
            return IsShopOpen;

        nextScanUtc = DateTime.UtcNow.AddMilliseconds(400);
        unsafe
        {
            var currencyAddon = gameGui.GetAddonByName<AtkUnitBase>(CurrencyShopAddonName, 1);
            if (currencyAddon != null && currencyAddon->IsVisible &&
                currencyAddon->IsReady &&
                currencyAddon->UldManager.LoadedState == AtkLoadState.Loaded &&
                currencyAddon->IsFullyLoaded())
            {
                var count = currencyAddon->AtkValues == null || currencyAddon->AtkValuesCount <= CurrencyEntryCountValueIndex
                    ? -1
                    : (int)currencyAddon->AtkValues[CurrencyEntryCountValueIndex].UInt;
                var lastRequiredIndex = count <= 0 ? CurrencyRowIndexStartIndex :
                    CurrencyRowIndexStartIndex + Math.Min(count, MaxVisibleEntries) - 1;
                if (count < 0 || currencyAddon->AtkValuesCount <= lastRequiredIndex)
                {
                    IsShopOpen = false;
                    Listings = [];
                    CurrencyBalance = 0;
                    shopKind = ExchangeShopKind.None;
                    Status = "Currency Exchange window is visible, but its offer data is not ready.";
                }
                else
                {
                    IsShopOpen = true;
                    shopKind = ExchangeShopKind.CurrencyExchange;
                    CurrencyBalance = currencyAddon->AtkValues[CurrencyBalanceValueIndex].UInt;
                    var entryCount = Math.Min(count, MaxVisibleEntries);
                    var results = new List<ExchangeShopListing>(entryCount);
                    for (var i = 0; i < entryCount; i++)
                    {
                        var itemId = currencyAddon->AtkValues[CurrencyItemIdStartIndex + i].UInt;
                        if (itemId == 0)
                            continue;

                        var item = catalog.FindItem(itemId);
                        var name = item?.Name ?? $"Unknown item {itemId}";
                        var cost = currencyAddon->AtkValues[CurrencyCostStartIndex + i].UInt;
                        var rowIndex = currencyAddon->AtkValues[CurrencyRowIndexStartIndex + i].UInt;
                        results.Add(new ExchangeShopListing(
                            (int)rowIndex, itemId, name, 0, cost, 99, true));
                    }

                    Listings = results;
                    Status = $"Currency Exchange detected — {results.Count} offers on the currently selected category.";
                }
            }
            else
            {
                var addon = gameGui.GetAddonByName<AtkUnitBase>(ShopAddonName, 1);
                if (addon == null || !addon->IsVisible || !addon->IsReady ||
                    addon->UldManager.LoadedState != AtkLoadState.Loaded || !addon->IsFullyLoaded())
                {
                    IsShopOpen = false;
                    Listings = [];
                    CurrencyBalance = 0;
                    shopKind = ExchangeShopKind.None;
                    Status = "No supported exchange window is open. Open the vendor's Currency Exchange or Item Exchange page.";
                }
                else if (addon->AtkValues == null || addon->AtkValuesCount <= EntryCountValueIndex)
                {
                    IsShopOpen = false;
                    Listings = [];
                    shopKind = ExchangeShopKind.None;
                    Status = "Item Exchange window is open, but its data array is not ready.";
                }
                else
                {
                    IsShopOpen = true;
                    shopKind = ExchangeShopKind.InclusionShop;
                    CurrencyBalance = addon->AtkValues[InclusionCurrencyBalanceValueIndex].UInt;
                    var entryCount = Math.Min((int)addon->AtkValues[EntryCountValueIndex].UInt, MaxVisibleEntries);
                    var results = new List<ExchangeShopListing>(entryCount);

                    for (var i = 0; i < entryCount; i++)
                    {
                        var baseIndex = FirstEntryValueIndex + (i * EntryStride);
                        var requiredIndex = baseIndex + IndexOffset;
                        if (addon->AtkValuesCount <= requiredIndex)
                            break;

                        var itemId = addon->AtkValues[baseIndex + ItemIdOffset].UInt;
                        if (itemId == 0)
                            continue;

                        var item = catalog.FindItem(itemId);
                        var name = item?.Name ?? $"Unknown item {itemId}";
                        var owned = addon->AtkValues[baseIndex + OwnedOffset].UInt;
                        var cost = addon->AtkValues[baseIndex + CostOffset].UInt;
                        var maxAmount = addon->AtkValues[baseIndex + MaxAmountOffset].UInt;
                        var flags = addon->AtkValues[baseIndex + FlagsOffset].UInt;
                        var rowIndex = addon->AtkValues[requiredIndex].UInt;

                        results.Add(new ExchangeShopListing(
                            (int)rowIndex,
                            itemId,
                            name,
                            (int)Math.Min(int.MaxValue, owned),
                            cost,
                            (int)Math.Min(int.MaxValue, maxAmount),
                            (flags & CanSelectAmountFlag) != 0));
                    }

                    Listings = results;
                    Status = $"Item Exchange detected — {results.Count} offers on the currently selected category.";
                }
            }

            var confirm = gameGui.GetAddonByName<AtkUnitBase>(ConfirmAddonName, 1);
            IsPurchaseConfirmationOpen = confirm != null && confirm->IsVisible && confirm->IsReady;
        }

        return IsShopOpen;
    }

    /// <summary>
    /// Finds the selected gear item in the live InclusionShop agent data and switches
    /// the category/subcategory to the exact page that contains it. This avoids guessing
    /// UI tab numbers and works across vendor gear families and job categories.
    /// </summary>
    public unsafe bool TrySelectItemPage(uint itemId, out bool selectionChanged, out string message)
    {
        selectionChanged = false;
        message = string.Empty;

        if (IsCurrencyExchangeShop)
        {
            message = "This vendor uses the Currency Exchange window. Select the Weapons, Armor or Accessories category in-game, then scan the visible offers.";
            return false;
        }

        var agent = AgentInclusionShop.Instance();
        if (agent == null || agent->Data == null)
        {
            message = "The InclusionShop agent data is not available yet.";
            return false;
        }

        var data = agent->Data;
        if (!data->IsShopReady || data->CategoryCount == 0)
        {
            message = "The InclusionShop category data is still loading.";
            return false;
        }

        var foundCategoryIndex = -1;
        var foundSubCategoryIndex = -1;

        for (var categoryIndex = 0; categoryIndex < 30; categoryIndex++)
        {
            var category = data->Categories[categoryIndex];
            if (category.SubCategories == null || category.SubCategoryCount == 0)
                continue;

            for (var subCategoryIndex = 0; subCategoryIndex < category.SubCategoryCount; subCategoryIndex++)
            {
                var subCategory = category.SubCategories[subCategoryIndex];
                var found = false;
                for (var itemIndex = 0; itemIndex < subCategory.ItemCount; itemIndex++)
                {
                    var shopItem = subCategory.Items[itemIndex];
                    if (shopItem.GiveItemId[0] == itemId || shopItem.GiveItemId[1] == itemId)
                    {
                        found = true;
                        break;
                    }
                }

                if (!found)
                    continue;

                foundCategoryIndex = categoryIndex;
                foundSubCategoryIndex = subCategoryIndex;
                break;
            }

            if (foundCategoryIndex >= 0)
                break;
        }

        if (foundCategoryIndex < 0)
        {
            message = $"Item {itemId} was not found in this vendor's live InclusionShop data.";
            return false;
        }

        // CategoryIndexMap maps the visible category selector to the backing Categories array.
        var visibleCategoryIndex = -1;
        for (var visibleIndex = 0; visibleIndex < data->CategoryCount; visibleIndex++)
        {
            if (data->CategoryIndexMap[visibleIndex] == foundCategoryIndex)
            {
                visibleCategoryIndex = visibleIndex;
                break;
            }
        }

        if (visibleCategoryIndex < 0)
        {
            message = $"The category containing item {itemId} is not exposed by the current vendor menu.";
            return false;
        }

        if (data->SelectedCategoryIndex != visibleCategoryIndex)
        {
            agent->SelectCategory((byte)visibleCategoryIndex);
            selectionChanged = true;
            message = $"Selected InclusionShop category {visibleCategoryIndex} for item {itemId}.";
            log.Information("Selected InclusionShop category {CategoryIndex} for item {ItemId}.",
                visibleCategoryIndex, itemId);
            return true;
        }

        // SubCategoryIndexMap maps the visible subcategory tabs to the backing
        // Category.SubCategories array. The first tab can be the empty placeholder.
        var visibleSubCategoryIndex = -1;
        for (var visibleIndex = 0; visibleIndex < data->VisibleSubCategoryCount; visibleIndex++)
        {
            if (data->SubCategoryIndexMap[visibleIndex] == foundSubCategoryIndex)
            {
                visibleSubCategoryIndex = visibleIndex;
                break;
            }
        }

        if (visibleSubCategoryIndex < 0)
        {
            message = $"The subcategory containing item {itemId} is not currently exposed by the selected category.";
            return false;
        }

        if (data->SelectedSubCategoryIndex != foundSubCategoryIndex)
        {
            if (!data->SelectSubCategory((byte)visibleSubCategoryIndex))
            {
                message = $"The game rejected subcategory selection for item {itemId}.";
                return false;
            }

            selectionChanged = true;
            message = $"Selected InclusionShop subcategory {visibleSubCategoryIndex} for item {itemId}.";
            log.Information("Selected InclusionShop subcategory {SubCategoryIndex} (tab {TabIndex}) for item {ItemId}.",
                foundSubCategoryIndex, visibleSubCategoryIndex, itemId);
            return true;
        }

        message = $"The correct InclusionShop category/subcategory for item {itemId} is already selected.";
        return true;
    }

    public bool TryRequestPurchaseConfirmation(uint itemId, int quantity, out string message)
    {
        message = string.Empty;
        if (quantity <= 0)
        {
            message = "Quantity must be greater than zero.";
            return false;
        }

        Refresh(force: true);
        if (!IsShopOpen)
        {
            message = "Open the NPC Item Exchange window first.";
            return false;
        }

        var listing = Listings.FirstOrDefault(x => x.ItemId == itemId);
        if (listing == null)
        {
            message = "The selected item is not present on the currently visible exchange page.";
            return false;
        }

        if (quantity > listing.MaxAmount && listing.MaxAmount > 0)
        {
            message = $"The game currently limits this offer to {listing.MaxAmount} per exchange.";
            return false;
        }

        try
        {
            unsafe
            {
                if (shopKind == ExchangeShopKind.CurrencyExchange)
                {
                    var addon = gameGui.GetAddonByName<AtkUnitBase>(CurrencyShopAddonName, 1);
                    if (addon == null || !addon->IsVisible || !addon->IsReady ||
                        addon->UldManager.LoadedState != AtkLoadState.Loaded || !addon->IsFullyLoaded())
                    {
                        message = "The Currency Exchange window closed before the request could be sent.";
                        return false;
                    }

                    // ShopExchangeCurrency uses callback (0, row index, quantity).
                    var values = stackalloc AtkValue[3];
                    values[0] = new AtkValue { Type = AtkValueType.Int, Int = 0 };
                    values[1] = new AtkValue { Type = AtkValueType.UInt, UInt = (uint)listing.Index };
                    values[2] = new AtkValue { Type = AtkValueType.UInt, UInt = (uint)quantity };
                    addon->FireCallback(3, values);
                }
                else
                {
                    var addon = gameGui.GetAddonByName<AtkUnitBase>(ShopAddonName, 1);
                    if (addon == null || !addon->IsVisible || !addon->IsReady)
                    {
                        message = "The Item Exchange window closed before the request could be sent.";
                        return false;
                    }

                    // InclusionShop's selection callback is event 14 with the listing index and quantity.
                    var values = stackalloc AtkValue[3];
                    values[0] = new AtkValue { Type = AtkValueType.Int, Int = 14 };
                    values[1] = new AtkValue { Type = AtkValueType.UInt, UInt = (uint)listing.Index };
                    values[2] = new AtkValue { Type = AtkValueType.UInt, UInt = (uint)quantity };
                    addon->FireCallback(3, values);
                }
            }

            message = $"Requested the in-game confirmation for {listing.Name} × {quantity}. Review the native dialog before confirming.";
            Status = message;
            log.Information("Opened Item Exchange confirmation for {ItemId} x{Quantity}.", itemId, quantity);
            return true;
        }
        catch (Exception ex)
        {
            message = "Could not open the native Item Exchange confirmation.";
            Status = message;
            log.Warning(ex, "Failed to request an Item Exchange purchase confirmation for item {ItemId}.", itemId);
            return false;
        }
    }

    public bool TryConfirmPurchaseDialog(out string message)
    {
        message = string.Empty;
        try
        {
            unsafe
            {
                var addon = gameGui.GetAddonByName<AtkUnitBase>(ConfirmAddonName, 1);
                if (addon == null || !addon->IsVisible || !addon->IsReady ||
                    addon->UldManager.LoadedState != AtkLoadState.Loaded)
                {
                    message = "The native exchange confirmation dialog is not ready.";
                    return false;
                }

                var values = stackalloc AtkValue[1];
                values[0] = default;
                values[0].Type = AtkValueType.Int;
                values[0].Int = 0;
                addon->FireCallback(1, values);
                addon->Close(true);
            }

            message = "Automatically confirmed the native exchange dialog.";
            log.Information("Automatically confirmed the native Item Exchange dialog.");
            return true;
        }
        catch (Exception ex)
        {
            message = "Could not confirm the native Item Exchange dialog.";
            log.Warning(ex, "Failed to confirm the native Item Exchange dialog.");
            return false;
        }
    }
}

internal sealed record ExchangeShopListing(
    int Index,
    uint ItemId,
    string Name,
    int Owned,
    uint CostPerItem,
    int MaxAmount,
    bool CanSelectAmount)
{
    public long CostFor(int quantity) => (long)Math.Max(0, quantity) * CostPerItem;
}
