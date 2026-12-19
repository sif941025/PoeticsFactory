using System.Globalization;
using System.Text.RegularExpressions;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI;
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
    // Some client versions expose ShopExchangeCurrency item/cost/callback arrays
    // two AtkValue slots earlier. Keep both layouts and select by target Item ID
    // and the amount of valid game-item data rather than assuming one client layout.
    private const int CurrencyItemIdFallbackStartIndex = 1064;
    private const int CurrencyCostFallbackStartIndex = 454;
    private const int CurrencyRowIndexFallbackStartIndex = 1308;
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
    private bool lastCurrencyAddonVisible;
    private ExchangeShopKind shopKind;
    private uint preferredCurrencyItemId;
    private uint currencyPageSelectionItemId;
    private int currencyPageSelectionAttempts;
    private DateTime nextCurrencyPageSelectionUtc = DateTime.MinValue;
    private const int MaximumCurrencyPageSelectionAttempts = 2;

    private enum ExchangeShopKind { None, InclusionShop, CurrencyExchange }

    public bool IsCurrencyExchangeShop => shopKind == ExchangeShopKind.CurrencyExchange;

    // An addon can be visible while its AtkValue data is still being populated.
    // The vendor opener must not interact with the NPC again during that interval,
    // because a second interaction can dismiss/replace the shop that just appeared.
    public bool HasVisibleExchangeWindow
    {
        get
        {
            unsafe
            {
                var currencyAddon = gameGui.GetAddonByName<AtkUnitBase>(CurrencyShopAddonName, 1);
                var itemExchangeAddon = gameGui.GetAddonByName<AtkUnitBase>(ShopAddonName, 1);
                return currencyAddon != null && currencyAddon->IsVisible ||
                       itemExchangeAddon != null && itemExchangeAddon->IsVisible;
            }
        }
    }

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
        unsafe
        {
            var currencyAddon = gameGui.GetAddonByName<AtkUnitBase>(CurrencyShopAddonName, 1);
            var currencyAddonVisible = currencyAddon != null && currencyAddon->IsVisible;
            var currencyVisibilityChanged = currencyAddonVisible != lastCurrencyAddonVisible;
            lastCurrencyAddonVisible = currencyAddonVisible;

            // Do not return a cached InclusionShop snapshot on the same frame that
            // ShopExchangeCurrency becomes visible. That stale snapshot could cause
            // AgentInclusionShop to switch categories while the new weapon page loads.
            if (!force && DateTime.UtcNow < nextScanUtc && !currencyVisibilityChanged)
                return IsShopOpen;

            nextScanUtc = DateTime.UtcNow.AddMilliseconds(400);

            if (currencyAddonVisible &&
                currencyAddon->IsReady &&
                currencyAddon->UldManager.LoadedState == AtkLoadState.Loaded &&
                currencyAddon->IsFullyLoaded())
            {
                var count = currencyAddon->AtkValues == null || currencyAddon->AtkValuesCount <= CurrencyEntryCountValueIndex
                    ? -1
                    : (int)currencyAddon->AtkValues[CurrencyEntryCountValueIndex].UInt;
                var lastRequiredIndex = count <= 0 ? CurrencyRowIndexStartIndex :
                    Math.Max(
                        CurrencyRowIndexStartIndex,
                        CurrencyRowIndexFallbackStartIndex) + Math.Min(count, MaxVisibleEntries) - 1;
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

                    var standard = ReadCurrencyExchangeListings(
                        currencyAddon,
                        entryCount,
                        CurrencyItemIdStartIndex,
                        CurrencyCostStartIndex,
                        CurrencyRowIndexStartIndex,
                        "standard +0");
                    var shifted = ReadCurrencyExchangeListings(
                        currencyAddon,
                        entryCount,
                        CurrencyItemIdFallbackStartIndex,
                        CurrencyCostFallbackStartIndex,
                        CurrencyRowIndexFallbackStartIndex,
                        "shifted -2");

                    var standardHasTarget = preferredCurrencyItemId > 0 &&
                                            standard.Any(x => x.ItemId == preferredCurrencyItemId);
                    var shiftedHasTarget = preferredCurrencyItemId > 0 &&
                                           shifted.Any(x => x.ItemId == preferredCurrencyItemId);
                    var standardScore = ScoreCurrencyExchangeListings(standard);
                    var shiftedScore = ScoreCurrencyExchangeListings(shifted);

                    var useShifted = shiftedHasTarget && !standardHasTarget ||
                                     shiftedHasTarget == standardHasTarget && shiftedScore > standardScore;
                    Listings = useShifted ? shifted : standard;
                    var selectedLayout = useShifted ? "shifted -2 (1064/454/1308)" : "standard +0 (1066/456/1310)";
                    var targetStatus = preferredCurrencyItemId == 0
                        ? "no target item supplied"
                        : (Listings.Any(x => x.ItemId == preferredCurrencyItemId)
                            ? $"target {preferredCurrencyItemId} matched"
                            : $"target {preferredCurrencyItemId} not found");
                    Status = $"Currency Exchange detected — {Listings.Count} offers on the currently selected category; layout {selectedLayout}; {targetStatus}.";

                    log.Information(
                        "Currency Exchange layout scan: entries {EntryCount}; standard rows {StandardCount} score {StandardScore} target {StandardHasTarget}; shifted rows {ShiftedCount} score {ShiftedScore} target {ShiftedHasTarget}; selected {SelectedLayout}; expected Item ID {ExpectedItemId}. Offers: {Offers}",
                        entryCount,
                        standard.Count, standardScore, standardHasTarget,
                        shifted.Count, shiftedScore, shiftedHasTarget,
                        selectedLayout, preferredCurrencyItemId,
                        string.Join(" | ", Listings.Select(x => $"{x.ItemId}:{x.Name}@{x.CostPerItem}/row{x.Index}")));
                }
            }
            else if (currencyAddonVisible)
            {
                // The Currency Exchange window owns the UI as soon as it is visible,
                // even while its native addon/AtkValues are still initializing.
                // Never fall through to a stale InclusionShop addon in this state.
                IsShopOpen = false;
                Listings = [];
                CurrencyBalance = 0;
                shopKind = ExchangeShopKind.None;
                Status = "Currency Exchange window is visible but its native UI is still loading; ignoring any stale InclusionShop window.";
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
                    preferredCurrencyItemId = 0;
                    currencyPageSelectionItemId = 0;
                    currencyPageSelectionAttempts = 0;
                    nextCurrencyPageSelectionUtc = DateTime.MinValue;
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
                    preferredCurrencyItemId = 0;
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

            var itemConfirm = gameGui.GetAddonByName<AtkUnitBase>(ConfirmAddonName, 1);
            var yesNoConfirm = gameGui.GetAddonByName<AddonSelectYesno>("SelectYesno", 1);
            var yesNoConfirmBase = (AtkUnitBase*)yesNoConfirm;
            var currencyConfirm = gameGui.GetAddonByName<AtkUnitBase>("ShopExchangeCurrencyDialog", 1);
            IsPurchaseConfirmationOpen =
                itemConfirm != null && itemConfirm->IsVisible && itemConfirm->IsReady ||
                yesNoConfirmBase != null && yesNoConfirmBase->IsVisible && yesNoConfirmBase->IsReady ||
                currencyConfirm != null && currencyConfirm->IsVisible && currencyConfirm->IsReady;
        }

        return IsShopOpen;
    }

    private unsafe List<ExchangeShopListing> ReadCurrencyExchangeListings(
        AtkUnitBase* addon,
        int entryCount,
        int itemIdStartIndex,
        int costStartIndex,
        int rowIndexStartIndex,
        string layoutName)
    {
        var results = new List<ExchangeShopListing>(entryCount);
        var seenItemIds = new HashSet<uint>();
        var seenCallbackRows = new HashSet<uint>();

        for (var i = 0; i < entryCount; i++)
        {
            var itemId = addon->AtkValues[itemIdStartIndex + i].UInt;
            if (itemId == 0)
                continue;

            var item = catalog.FindItem(itemId);
            var name = item?.Name ?? $"Unknown item {itemId}";
            var cost = addon->AtkValues[costStartIndex + i].UInt;
            var rowIndex = addon->AtkValues[rowIndexStartIndex + i].UInt;

            if (cost == 0 || rowIndex >= 122 ||
                !seenItemIds.Add(itemId) || !seenCallbackRows.Add(rowIndex))
            {
                log.Warning(
                    "Rejected suspicious Currency Exchange row {VisibleRow} in {Layout}: item {ItemId}, cost {Cost}, callback row {CallbackRow}.",
                    i, layoutName, itemId, cost, rowIndex);
                continue;
            }

            results.Add(new ExchangeShopListing(
                (int)rowIndex, itemId, name, 0, cost, 99, true));
        }

        return results;
    }

    private int ScoreCurrencyExchangeListings(IReadOnlyList<ExchangeShopListing> listings)
    {
        var score = listings.Count;
        foreach (var listing in listings)
        {
            var item = catalog.FindItem(listing.ItemId);
            if (item == null)
                continue;

            score += 10;
            if (item.IsEquipment)
                score += 100;
            if (PoeticsVendorCatalog.IsSupportedPoeticsGear(item))
                score += 1000;
        }

        return score;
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
            return TrySelectCurrencyExchangeItemPage(itemId, out selectionChanged, out message);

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

    /// <summary>
    /// Selects the correct native Currency Exchange tab for a Poetics equipment item.
    /// Weapons are the default page; the shared FFXIV ShopExchangeCurrency layout uses
    /// registered radio nodes 9 (Armor) and 10 (Accessories).
    /// </summary>
    public unsafe bool TrySelectCurrencyExchangeItemPage(
        uint itemId,
        out bool selectionChanged,
        out string message)
    {
        selectionChanged = false;
        message = string.Empty;

        if (!IsCurrencyExchangeShop)
        {
            message = "The Currency Exchange window is not the active shop.";
            return false;
        }

        // Remember the exact planned item so Refresh can select the correct client
        // AtkValue layout if both the standard and shifted arrays contain plausible rows.
        preferredCurrencyItemId = itemId;
        Refresh(force: true);

        var item = catalog.FindItem(itemId);
        if (item is not { IsEquipment: true })
        {
            message = $"Item {itemId} is not a recognized equipment row.";
            return false;
        }

        // Weapons are the native default page. Queue ordering keeps weapons first,
        // followed by armor and accessories, so the workflow only moves forward through
        // the two selectable tabs. If a weapon is requested after changing tabs, the
        // caller must reopen the vendor exchange to restore its native default page.
        var isAccessory = item.Slots.Any(x => x is "Ears" or "Neck" or "Wrists" or "FingerL" or "FingerR");
        var isArmor = item.Slots.Any(x => x is "Head" or "Body" or "Gloves" or "Legs" or "Feet");
        var tabNodeId = isAccessory ? 10u : isArmor ? 9u : 0u;

        // The freshly parsed live offer list is authoritative: if the exact planned
        // Item ID is already present, the correct page is open even when the native
        // radio component's IsSelected flag has not caught up with the visible UI.
        // This prevents repeatedly dispatching the tab click and never marking the
        // vendor shop ready after the target offer has already appeared.
        if (tabNodeId != 0 && Listings.Any(x => x.ItemId == itemId))
        {
            currencyPageSelectionItemId = 0;
            currencyPageSelectionAttempts = 0;
            nextCurrencyPageSelectionUtc = DateTime.MinValue;
            message = $"The current Currency Exchange {(isAccessory ? "Accessories" : "Armor")} page already contains {item.Name}.";
            log.Information(
                "Currency Exchange page is ready for item {ItemId} ({ItemName}); the exact live offer is present, so no additional radio click is needed.",
                itemId, item.Name);
            return true;
        }

        if (tabNodeId == 0)
        {
            if (Listings.Any(x => x.ItemId == itemId))
            {
                message = $"The Weapons page already contains {item.Name}.";
                return true;
            }

            message = $"The Weapons page is the default Currency Exchange page, but {item.Name} is not currently listed. Reopen this vendor's exchange to reset the default page before purchasing weapons.";
            return false;
        }

        var addon = gameGui.GetAddonByName<AtkUnitBase>(CurrencyShopAddonName, 1);
        if (!IsAddonFullyLoaded(addon))
        {
            message = "The Currency Exchange addon is not fully loaded yet.";
            return false;
        }

        var node = addon->GetNodeById(tabNodeId);
        if (node == null || !node->IsVisible())
        {
            message = $"The Currency Exchange tab node {tabNodeId} is not visible.";
            return false;
        }

        var radio = node->GetAsAtkComponentRadioButton();
        if (radio == null || !radio->AtkComponentButton.IsEnabled)
        {
            message = $"The Currency Exchange tab for {(isAccessory ? "Accessories" : "Armor")} is not ready.";
            return false;
        }

        if (currencyPageSelectionItemId != itemId)
        {
            currencyPageSelectionItemId = itemId;
            currencyPageSelectionAttempts = 0;
            nextCurrencyPageSelectionUtc = DateTime.MinValue;
        }

        // The radio's IsSelected flag can be stale while the live offer list still
        // belongs to the previous category. Do not treat that flag as proof that this
        // item is exposed. Re-dispatch the registered native event at most twice,
        // with a cooldown, then let the purchase queue record this item as unavailable
        // and continue with the remaining selected items.
        if (DateTime.UtcNow < nextCurrencyPageSelectionUtc)
        {
            message = $"Waiting for the Currency Exchange {(isAccessory ? "Accessories" : "Armor")} page to expose {item.Name} after selection attempt {currencyPageSelectionAttempts}/{MaximumCurrencyPageSelectionAttempts}.";
            return true;
        }

        if (currencyPageSelectionAttempts >= MaximumCurrencyPageSelectionAttempts)
        {
            message = $"The Currency Exchange {(isAccessory ? "Accessories" : "Armor")} tab was selected {currencyPageSelectionAttempts} times, but the live offer list still does not contain {item.Name}.";
            return false;
        }

        var selectedBeforeClick = radio->IsSelected;
        if (!TryClickNativeButton(addon, (AtkComponentButton*)radio, ComponentType.RadioButton))
        {
            message = $"Could not dispatch the native ButtonClick event for the Currency Exchange {(isAccessory ? "Accessories" : "Armor")} tab.";
            log.Warning(
                "Currency Exchange tab ButtonClick dispatch failed for item {ItemId}; node {NodeId}, selected={Selected}, enabled={Enabled}.",
                itemId, tabNodeId, selectedBeforeClick, radio->AtkComponentButton.IsEnabled);
            return false;
        }

        currencyPageSelectionAttempts++;
        nextCurrencyPageSelectionUtc = DateTime.UtcNow.AddMilliseconds(1200);
        selectionChanged = true;
        message = $"Dispatched Currency Exchange {(isAccessory ? "Accessories" : "Armor")} tab selection for {item.Name} (attempt {currencyPageSelectionAttempts}/{MaximumCurrencyPageSelectionAttempts}); waiting for the live offer list to refresh.";
        log.Information(
            "Dispatched Currency Exchange tab ButtonClick for item {ItemId} ({ItemName}); node {NodeId}, selected before click={Selected}, attempt {Attempt}/{MaximumAttempts}.",
            itemId, item.Name, tabNodeId, selectedBeforeClick,
            currencyPageSelectionAttempts, MaximumCurrencyPageSelectionAttempts);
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

        if (listing.CostPerItem == 0)
        {
            message = $"The live offer for {listing.Name} has a zero price. No purchase request was sent.";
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

                    // Match the observed native ShopExchangeCurrency callback:
                    // (Int 0, UInt row index, Int quantity), with close=true.
                    // The amount is an Int; using UInt can produce an invalid zero-cost prompt.
                    var values = stackalloc AtkValue[3];
                    values[0] = new AtkValue { Type = AtkValueType.Int, Int = 0 };
                    values[1] = new AtkValue { Type = AtkValueType.UInt, UInt = (uint)listing.Index };
                    values[2] = new AtkValue { Type = AtkValueType.Int, Int = quantity };
                    // The Currency Exchange callback can open the native item-bearing SelectYesno
                    // dialog even when FireCallback returns false. Its bool is therefore diagnostic,
                    // not a transaction result. Let the purchase state machine inspect the live
                    // confirmation dialog and validate its item ID, name, currency and exact cost.
                    var callbackAccepted = addon->FireCallback(3, values, true);
                    log.Information(
                        "Currency Exchange purchase callback issued for item {ItemId} x{Quantity}, row {RowIndex}; FireCallback returned {CallbackAccepted}. Waiting for live confirmation validation.",
                        itemId, quantity, listing.Index, callbackAccepted);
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



    private static unsafe bool IsAddonFullyLoaded(AtkUnitBase* addon) =>
        addon != null &&
        addon->IsVisible &&
        addon->IsReady &&
        addon->UldManager.LoadedState == AtkLoadState.Loaded &&
        addon->IsFullyLoaded();

    /// <summary>
    /// Replays the unique ButtonClick registered on the native button.
    /// Uses the original v0.0.42 dispatch contract: validate the owning listener,
    /// preserve the complete AtkEvent payload, and pass a non-null AtkEventData
    /// structure to the listener's ReceiveEvent implementation.
    /// </summary>
    private unsafe bool TryClickNativeButton(
        AtkUnitBase* addon,
        AtkComponentButton* button,
        ComponentType expectedType = ComponentType.Button)
    {
        if (!IsAddonFullyLoaded(addon) || button == null || !button->IsEnabled ||
            button->GetComponentType() != expectedType || button->OwnerNode == null ||
            addon->AtkEventListener.VirtualTable == null ||
            addon->AtkEventListener.VirtualTable->ReceiveEvent == null)
            return false;

        var node = &button->OwnerNode->AtkResNode;
        if ((node->NodeFlags & NodeFlags.Visible) == 0)
            return false;

        AtkEvent* selectedEvent = null;
        var registeredEvent = node->AtkEventManager.Event;
        var attempts = 0;
        var eventDiagnostics = new List<string>();

        // The button node can contain a linked list of events. Only replay the
        // ButtonClick owned by this addon, never an unrelated/global event.
        while (registeredEvent != null && attempts++ < 64)
        {
            var listenerMatches = registeredEvent->Listener == (AtkEventListener*)addon;
            var isGlobal = registeredEvent->State.StateFlags.HasFlag(AtkEventStateFlags.IsGlobalEvent);
            eventDiagnostics.Add(
                $"{registeredEvent->State.EventType}/listener={listenerMatches}/global={isGlobal}/param={registeredEvent->Param}");

            if (registeredEvent->State.EventType == AtkEventType.ButtonClick &&
                listenerMatches &&
                registeredEvent->Param <= int.MaxValue &&
                !isGlobal)
            {
                if (selectedEvent != null)
                {
                    log.Warning(
                        "Native ButtonClick is ambiguous for addon {AddonId}, node {NodeId}, component {ComponentType}. Events: {Events}",
                        addon->Id, node->NodeId, expectedType, string.Join(" | ", eventDiagnostics));
                    return false;
                }

                selectedEvent = registeredEvent;
            }

            registeredEvent = registeredEvent->NextEvent;
        }

        if (selectedEvent == null)
        {
            log.Warning(
                "No usable native ButtonClick was registered for addon {AddonId}, node {NodeId}, component {ComponentType}. Events: {Events}",
                addon->Id, node->NodeId, expectedType, string.Join(" | ", eventDiagnostics));
            return false;
        }

        // Preserve NextEvent, StateFlags and ReturnFlags exactly as registered.
        // IMPORTANT: ReceiveEvent's fifth native argument is AtkEventData*.
        // It must point to a valid structure; omitting it passes null and can crash
        // AddonShopExchangeCurrency.ReceiveEvent while handling this radio click.
        var click = *selectedEvent;
        AtkEventData eventData = default;

        log.Information(
            "Dispatching native ButtonClick for addon {AddonId}, node {NodeId}, component {ComponentType}, param {Param}, state flags {StateFlags}, return flags {ReturnFlags}; event data is initialized.",
            addon->Id, node->NodeId, expectedType, click.Param, click.State.StateFlags, click.State.ReturnFlags);

        selectedEvent->Listener->ReceiveEvent(
            AtkEventType.ButtonClick,
            checked((int)click.Param),
            &click,
            &eventData);
        return true;
    }

    public bool TryConfirmPurchaseDialog(
        uint expectedItemId,
        int expectedQuantity,
        long expectedCurrencyCost,
        string expectedCurrencyName,
        out string message)
    {
        message = string.Empty;
        if (expectedItemId == 0 || expectedQuantity <= 0 || expectedCurrencyCost <= 0 ||
            string.IsNullOrWhiteSpace(expectedCurrencyName))
        {
            message = "Purchase confirmation was rejected because the expected item, quantity, or currency cost is invalid.";
            return false;
        }

        try
        {
            unsafe
            {
                // The native item-bearing SelectYesno layout is the 16-value
                // CollectibleAtkValues layout. The generic dialog only has 12 values;
                // it is not valid to require 22 values here.
                var yesNo = gameGui.GetAddonByName<AddonSelectYesno>("SelectYesno", 1);
                var yesNoBase = (AtkUnitBase*)yesNo;
                if (yesNoBase != null && IsAddonFullyLoaded(yesNoBase))
                {
                    var addon = yesNoBase;
                    if (addon->AtkValues == null || addon->AtkValuesCount <= 15)
                    {
                        message = $"Rejected a non-item SelectYesno layout ({addon->AtkValuesCount} values); expected the 16-value item-bearing layout.";
                        return false;
                    }

                    var values = addon->AtkValues;
                    if (!TryReadNonNegativeUInt(values[12], out var itemBearingMarker) || itemBearingMarker == 0 ||
                        !TryReadNonNegativeUInt(values[14], out var dialogItemId))
                    {
                        message = $"Rejected an unrecognized item-bearing SelectYesno layout. Values: [12]={values[12].Type}, [14]={values[14].Type}.";
                        return false;
                    }

                    var prompt = yesNo->PromptText != null
                        ? SeString.Parse(yesNo->PromptText->NodeText.AsSpan()).TextValue
                        : ReadAtkString(values, 0);
                    var promptItemName = ReadAtkString(values, 15);
                    var expectedItemName = catalog.FindItem(expectedItemId)?.Name;
                    var normalizedExpectedName = NormalizeConfirmationText(expectedItemName ?? string.Empty);
                    var normalizedPromptName = NormalizeConfirmationText(promptItemName);

                    if (string.IsNullOrWhiteSpace(expectedItemName) ||
                        normalizedExpectedName.Length == 0 ||
                        !normalizedPromptName.Contains(normalizedExpectedName, StringComparison.Ordinal))
                    {
                        message = $"Rejected confirmation for an unexpected item name. Expected {expectedItemName ?? expectedItemId.ToString()}, received '{promptItemName}'.";
                        log.Warning(
                            "Rejected SelectYesno item-name mismatch for expected item {ItemId}: expected '{ExpectedName}', received '{PromptItemName}'.",
                            expectedItemId, expectedItemName, promptItemName);
                        return false;
                    }

                    // ClientStructs documents collectible item IDs as item ID + 500,000.
                    // Accept either representation, but only after the exact localized
                    // item name also matched the expected item.
                    var encodedCollectibleItemId = expectedItemId + 500_000u;
                    if (dialogItemId != expectedItemId && dialogItemId != encodedCollectibleItemId)
                    {
                        message = $"Rejected a different item confirmation. Expected Item ID {expectedItemId} (or encoded {encodedCollectibleItemId}); dialog reports {dialogItemId}.";
                        log.Warning(
                            "Rejected SelectYesno Item ID mismatch: expected {ExpectedItemId}, encoded {EncodedItemId}, dialog {DialogItemId}.",
                            expectedItemId, encodedCollectibleItemId, dialogItemId);
                        return false;
                    }

                    if (!TryReadConfirmationCost(prompt, expectedCurrencyName, out var displayedCost))
                    {
                        message = $"Rejected the confirmation because its currency or price could not be verified. Prompt: {prompt}";
                        log.Warning(
                            "Rejected unverified exchange confirmation for item {ItemId}: prompt={Prompt}, expected currency={CurrencyName}.",
                            expectedItemId, prompt, expectedCurrencyName);
                        return false;
                    }

                    if (displayedCost != expectedCurrencyCost)
                    {
                        message = $"Rejected {expectedItemName}: the game prompt says {displayedCost:N0} {expectedCurrencyName}, but the live offer says {expectedCurrencyCost:N0}. No purchase was confirmed.";
                        log.Warning(
                            "Rejected exchange confirmation price mismatch for item {ItemId}: prompt cost {PromptCost}, live offer cost {ExpectedCost}, quantity {Quantity}.",
                            expectedItemId, displayedCost, expectedCurrencyCost, expectedQuantity);
                        return false;
                    }

                    var button = yesNo->YesButton;
                    if (button == null || !button->IsEnabled || button->OwnerNode == null ||
                        (button->OwnerNode->AtkResNode.NodeFlags & NodeFlags.Visible) == 0)
                    {
                        message = "The matching native Yes button is not visible or enabled yet.";
                        return false;
                    }

                    // Use only the event registered on YesButton. There is no secondary
                    // callback path: the purchase action has one native click mechanism.
                    if (!TryClickNativeButton(addon, (AtkComponentButton*)button, ComponentType.Button))
                    {
                        message = "The matching Yes button is not fully ready or has no registered native click event.";
                        log.Warning(
                            "SelectYesno Yes click could not be dispatched for item {ItemId} ({ItemName}); dialog Item ID {DialogItemId}.",
                            expectedItemId, expectedItemName, dialogItemId);
                        return false;
                    }
                    const string clickMethod = "native YesButton event";

                    message = $"Verified {expectedItemName} × {expectedQuantity} at {displayedCost:N0} {expectedCurrencyName}; invoked {clickMethod}.";
                    log.Information(
                        "Invoked SelectYesno Yes for item {ItemId} ({ItemName}) x{Quantity} at {Cost} {Currency} using {ClickMethod}; raw dialog Item ID {DialogItemId}.",
                        expectedItemId, expectedItemName, expectedQuantity, displayedCost, expectedCurrencyName, clickMethod, dialogItemId);
                    return true;

                }

                // Keep support for the separate non-Gilshop item exchange dialog.
                var itemDialog = gameGui.GetAddonByName<AddonShopExchangeItemDialog>(ConfirmAddonName, 1);
                var itemDialogBase = (AtkUnitBase*)itemDialog;
                if (itemDialog != null && IsAddonFullyLoaded(itemDialogBase))
                {
                    var button = itemDialog->ExchangeButton;
                    if (button == null || !button->IsEnabled || button->OwnerNode == null)
                    {
                        message = "The native Item Exchange button is not available or enabled.";
                        return false;
                    }

                    if (!TryClickNativeButton(
                            (AtkUnitBase*)itemDialog,
                            (AtkComponentButton*)button,
                            ComponentType.Button))
                    {
                        message = "Could not dispatch the native Item Exchange button event.";
                        return false;
                    }

                    message = "Clicked the native Item Exchange confirmation button.";
                    log.Information("Clicked native ShopExchangeItemDialog Exchange button.");
                    return true;
                }

                var currencyDialog = gameGui.GetAddonByName<AtkUnitBase>("ShopExchangeCurrencyDialog", 1);
                if (currencyDialog != null && currencyDialog->IsVisible && currencyDialog->IsReady)
                {
                    message = "The game opened ShopExchangeCurrencyDialog, which requires a separately validated quantity layout. It was left untouched.";
                    return false;
                }
            }

            message = "The native exchange confirmation dialog is not ready.";
            return false;
        }
        catch (Exception ex)
        {
            message = "Could not confirm the native exchange dialog.";
            log.Warning(ex, "Failed to confirm the native Item Exchange purchase for item {ItemId}.", expectedItemId);
            return false;
        }
    }

    private static bool TryReadNonNegativeUInt(AtkValue value, out uint result)
    {
        result = 0;
        switch (value.Type)
        {
            case AtkValueType.UInt:
                result = value.UInt;
                return true;
            case AtkValueType.Int when value.Int >= 0:
                result = (uint)value.Int;
                return true;
            default:
                return false;
        }
    }

    private static string NormalizeConfirmationText(string value) =>
        new(value.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

    private static unsafe string ReadAtkString(AtkValue* values, int index)
    {
        if (values == null || index < 0)
            return string.Empty;

        var value = values[index];
        if (value.Type == AtkValueType.WideString)
            return value.WideString == null
                ? string.Empty
                : System.Runtime.InteropServices.Marshal.PtrToStringUni((nint)value.WideString) ?? string.Empty;

        if (value.Type is not (AtkValueType.String or AtkValueType.ManagedString or AtkValueType.ConstString) ||
            value.String.Value == null)
            return string.Empty;

        var length = 0;
        while (length < 2048 && value.String.Value[length] != 0)
            length++;

        return length == 2048
            ? string.Empty
            : SeString.Parse(new ReadOnlySpan<byte>(value.String.Value, length)).TextValue;
    }

    private static bool TryReadConfirmationCost(string prompt, string currencyName, out long cost)
    {
        cost = 0;
        if (string.IsNullOrWhiteSpace(prompt) || !ContainsExpectedCurrency(prompt, currencyName))
            return false;

        // English Currency Exchange prompts pluralize "Tomestone", while the Item
        // sheet commonly provides the singular currency name. Extract the amount
        // immediately after "Exchange" so the currency wording cannot consume it.
        var exchangeMatch = Regex.Match(
            prompt,
            @"\bExchange\s+([0-9][0-9,.' \u00A0\u202F]*)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (exchangeMatch.Success)
        {
            var digits = new string(exchangeMatch.Groups[1].Value.Where(char.IsAsciiDigit).ToArray());
            return long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out cost);
        }

        // Fallback for localized prompts whose leading verb is not the English word
        // "Exchange". Currency validation above must pass and exactly one amount must exist.
        var matches = Regex.Matches(prompt, @"[0-9]+(?:[,.' \u00A0\u202F][0-9]{3})*");
        if (matches.Count != 1)
            return false;

        var fallbackDigits = new string(matches[0].Value.Where(char.IsAsciiDigit).ToArray());
        return long.TryParse(fallbackDigits, NumberStyles.None, CultureInfo.InvariantCulture, out cost);
    }

    private static bool ContainsExpectedCurrency(string prompt, string currencyName)
    {
        var normalizedPrompt = NormalizeConfirmationText(prompt);
        var normalizedCurrency = NormalizeConfirmationText(currencyName);
        if (normalizedCurrency.Length > 0 &&
            normalizedPrompt.Contains(normalizedCurrency, StringComparison.Ordinal))
            return true;

        // English item sheet uses "Allagan Tomestone of Poetics"; the exchange prompt
        // uses "Allagan tomestones of poetics". Allow the grammatical plural only.
        var englishCurrencyPattern = Regex.Replace(
            Regex.Escape(currencyName),
            "Tomestone",
            "Tomestones?",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (englishCurrencyPattern.Length > 0 &&
            Regex.IsMatch(prompt, englishCurrencyPattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            return true;

        return normalizedPrompt.Contains("ALLAGANTOMESTONESOFPOETICS", StringComparison.Ordinal);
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
