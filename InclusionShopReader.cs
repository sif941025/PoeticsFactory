using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace PoeticsFactory;

internal sealed class InclusionShopReader
{
    private const string ShopAddonName = "InclusionShop";
    private const string ConfirmAddonName = "ShopExchangeItemDialog";
    private const int EntryCountValueIndex = 298;
    private const int FirstEntryValueIndex = 300;
    private const int EntryStride = 18;
    private const int CurrencyBalanceValueIndex = 297;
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
            var addon = gameGui.GetAddonByName<AtkUnitBase>(ShopAddonName, 1);
            if (addon == null || !addon->IsVisible || !addon->IsReady ||
                addon->UldManager.LoadedState != AtkLoadState.Loaded || !addon->IsFullyLoaded())
            {
                IsShopOpen = false;
                Listings = [];
                CurrencyBalance = 0;
                Status = "Item Exchange window is not open. Manually interact with the vendor first.";
            }
            else if (addon->AtkValues == null || addon->AtkValuesCount <= EntryCountValueIndex)
            {
                IsShopOpen = false;
                Listings = [];
                Status = "Item Exchange window is open, but its data array is not ready.";
            }
            else
            {
                IsShopOpen = true;
                CurrencyBalance = addon->AtkValues[CurrencyBalanceValueIndex].UInt;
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

            var confirm = gameGui.GetAddonByName<AtkUnitBase>(ConfirmAddonName, 1);
            IsPurchaseConfirmationOpen = confirm != null && confirm->IsVisible && confirm->IsReady;
        }

        return IsShopOpen;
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
                var addon = gameGui.GetAddonByName<AtkUnitBase>(ShopAddonName, 1);
                if (addon == null || !addon->IsVisible || !addon->IsReady)
                {
                    message = "The Item Exchange window closed before the request could be sent.";
                    return false;
                }

                // InclusionShop uses callback event 0 with the row index and quantity.
                // Keep the fourth value initialized because the native callback expects four arguments.
                var values = stackalloc AtkValue[4];
                values[0] = default;
                values[1] = default;
                values[2] = default;
                values[3] = default;
                values[0].Type = AtkValueType.Int;
                values[0].Int = 0;
                values[1].Type = AtkValueType.UInt;
                values[1].UInt = (uint)listing.Index;
                values[2].Type = AtkValueType.Int;
                values[2].Int = quantity;
                if (!addon->FireCallback(4, values, true))
                {
                    message = "The game rejected the Item Exchange purchase request.";
                    return false;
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
                if (!addon->FireCallback(1, values, true))
                {
                    message = "The game rejected the exchange confirmation callback.";
                    return false;
                }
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
