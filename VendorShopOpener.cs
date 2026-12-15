using System.Numerics;
using Dalamud.Game.ClientState.Objects.Enums;
using ObjectKind = Dalamud.Game.ClientState.Objects.Enums.ObjectKind;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Memory;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace PoeticsFactory;

/// <summary>
/// Opens the selected built-in Poetics vendor's native Item Exchange page.
/// It interacts with the live NPC and selects the Poetics menu route for the
/// first enabled item that is still missing from inventory.
/// </summary>
internal sealed unsafe class VendorShopOpener
{
    private const float MaxInteractDistance = 8f;
    private enum OpenPhase { Idle, WaitingForMenuOrShop }

    private readonly IClientState clientState;
    private readonly IObjectTable objectTable;
    private readonly IGameGui gameGui;
    private readonly IPluginLog log;
    private readonly GameDataCatalog catalog;
    private readonly InclusionShopReader shopReader;

    private OpenPhase phase;
    private string profileId = string.Empty;
    private uint territoryId;
    private string vendorName = "Poetics vendor";
    private string requestedCategory = "DoW";
    private DateTime deadlineUtc;
    private DateTime nextMenuActionUtc;
    private DateTime nextInteractionRetryUtc;
    private ulong vendorGameObjectId;
    private int interactionAttempts;
    private string lastSelectedMenu = string.Empty;

    public bool IsRunning => phase != OpenPhase.Idle;
    public string Status { get; private set; } = "Vendor shop opener is idle.";

    public VendorShopOpener(
        IClientState clientState,
        IObjectTable objectTable,
        IGameGui gameGui,
        IPluginLog log,
        GameDataCatalog catalog,
        InclusionShopReader shopReader)
    {
        this.clientState = clientState;
        this.objectTable = objectTable;
        this.gameGui = gameGui;
        this.log = log;
        this.catalog = catalog;
        this.shopReader = shopReader;
    }

    public bool TryStart(ExchangeProfile profile, uint itemId, out string message)
    {
        message = string.Empty;
        if (!clientState.IsLoggedIn)
        {
            message = "Log in before opening a vendor shop.";
            Status = message;
            return false;
        }

        if (!profile.IsBuiltInPreset || profile.CurrencyItemId != PoeticsVendorCatalog.CurrencyItemId)
        {
            message = "Only the built-in Poetics vendors can be opened by this action.";
            Status = message;
            return false;
        }

        if (shopReader.Refresh(force: true) && shopReader.IsShopOpen)
        {
            Status = shopReader.Listings.Count > 0
                ? $"Item Exchange is already open with {shopReader.Listings.Count} live offers."
                : "Item Exchange is open, but no live offers were read. Scan again and inspect the Dalamud log.";
            message = Status;
            return true;
        }

        if (IsRunning)
        {
            message = "A vendor shop-opening sequence is already running.";
            return false;
        }

        if (clientState.TerritoryType != profile.TerritoryId)
        {
            message = $"Travel to {profile.LocationName} first. Current territory: {clientState.TerritoryType}; vendor territory: {profile.TerritoryId}.";
            Status = message;
            return false;
        }

        var item = catalog.FindItem(itemId);
        if (!PoeticsVendorCatalog.IsSupportedPoeticsGear(item))
        {
            message = "Select a supported Poetics equipment item before opening its exchange category.";
            Status = message;
            return false;
        }

        requestedCategory = ResolveExchangeCategory(item!);
        var npc = objectTable
            .Where(x => x != null && x.IsValid() && x.IsTargetable &&
                        x.ObjectKind == ObjectKind.EventNpc && profile.MatchesNpc(x.BaseId))
            .OrderBy(x => Vector3.Distance(x.Position, objectTable.LocalPlayer?.Position ?? x.Position))
            .FirstOrDefault();

        if (npc == null)
        {
            message = $"{profile.NpcName} was not found in the nearby object table. Use Travel to selected vendor first.";
            Status = message;
            return false;
        }

        var player = objectTable.LocalPlayer;
        if (player == null)
        {
            message = "The local player object is not available.";
            Status = message;
            return false;
        }

        var distance = Vector3.Distance(player.Position, npc.Position);
        if (distance > MaxInteractDistance)
        {
            message = $"{profile.NpcName} is {distance:F1} yalms away. Walk closer or use vendor travel first.";
            Status = message;
            return false;
        }

        try
        {
            var nativeNpc = (FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject*)npc.Address;
            var targetSystem = TargetSystem.Instance();
            if (targetSystem == null)
            {
                message = "The game's TargetSystem is unavailable.";
                Status = message;
                return false;
            }

            targetSystem->SetHardTarget(nativeNpc, false, false, 0);
            // The return value is not a reliable indicator of whether the client opened
            // the NPC conversation. Watch for the resulting menu/shop and retry without
            // line-of-sight checking if the first interaction receives no response.
            targetSystem->InteractWithObject(nativeNpc, true);
        }
        catch (Exception ex)
        {
            message = $"Could not interact with {profile.NpcName}.";
            Status = message;
            log.Warning(ex, "Could not interact with Poetics vendor {VendorName}.", profile.NpcName);
            return false;
        }

        profileId = profile.Id;
        territoryId = profile.TerritoryId;
        vendorName = profile.NpcName;
        deadlineUtc = DateTime.UtcNow.AddSeconds(18);
        nextMenuActionUtc = DateTime.MinValue;
        nextInteractionRetryUtc = DateTime.UtcNow.AddSeconds(2.5);
        vendorGameObjectId = npc.GameObjectId;
        interactionAttempts = 1;
        lastSelectedMenu = string.Empty;
        phase = OpenPhase.WaitingForMenuOrShop;
        Status = $"Interacted with {vendorName}. Waiting for its Poetics exchange menu ({requestedCategory})...";
        message = Status;
        log.Information(
            "Requested interaction with Poetics vendor {VendorName} (BaseId {BaseId}) at distance {Distance:F1}; requested category {Category}.",
            vendorName, npc.BaseId, distance, requestedCategory);
        return true;
    }

    public void Tick(ExchangeProfile? selectedProfile)
    {
        if (phase == OpenPhase.Idle)
            return;

        if (!clientState.IsLoggedIn)
        {
            Stop("Stopped because the character logged out.");
            return;
        }

        if (selectedProfile == null || selectedProfile.Id != profileId ||
            clientState.TerritoryType != territoryId)
        {
            Stop("Stopped because the selected vendor profile or territory changed.");
            return;
        }

        shopReader.Refresh();
        if (shopReader.IsShopOpen)
        {
            if (shopReader.Listings.Count > 0)
            {
                phase = OpenPhase.Idle;
                Status = $"Opened {vendorName}'s Item Exchange — {shopReader.Listings.Count} live offers detected. You can scan and test an exchange.";
                log.Information("Opened Poetics Item Exchange for {VendorName}; detected {OfferCount} live offers.",
                    vendorName, shopReader.Listings.Count);
            }
            else
            {
                Status = "Item Exchange window is open, but no offers have been parsed yet. Press Scan shop and inventory.";
            }
            return;
        }

        var menuVisible = false;
        if (DateTime.UtcNow >= nextMenuActionUtc &&
            TryReadMenu(out var addon, out var entries))
        {
            menuVisible = true;
            var poeticsOptions = entries
                .Select((entry, index) => (entry, index))
                .Where(x => IsPoeticsMenuOption(x.entry))
                .ToArray();

            if (poeticsOptions.Length == 0)
            {
                Status = $"Vendor menu detected, but no Poetics exchange option matched. Menu: {string.Join(" | ", entries.Take(8))}";
                return;
            }

            var categoryOption = poeticsOptions.FirstOrDefault(x => MatchesCategory(x.entry, requestedCategory));
            if (categoryOption == default && poeticsOptions.Length != 1)
            {
                Status = $"Found Poetics options, but could not safely identify {requestedCategory}. Menu: {string.Join(" | ", poeticsOptions.Select(x => x.entry))}";
                return;
            }

            var selected = categoryOption == default ? poeticsOptions[0] : categoryOption;
            if (!string.Equals(selected.entry, lastSelectedMenu, StringComparison.Ordinal))
            {
                FireMenu(addon, selected.index);
                lastSelectedMenu = selected.entry;
                nextMenuActionUtc = DateTime.UtcNow.AddMilliseconds(800);
                Status = $"Selected vendor menu: {selected.entry}. Waiting for Item Exchange...";
                log.Information("Selected Poetics vendor menu option {MenuOption} for {VendorName}.",
                    selected.entry, vendorName);
                return;
            }
        }

        if (!menuVisible && string.IsNullOrEmpty(lastSelectedMenu) &&
            interactionAttempts == 1 && DateTime.UtcNow >= nextInteractionRetryUtc)
        {
            var npc = objectTable.SearchById(vendorGameObjectId);
            if (npc != null && npc.IsValid() && npc.ObjectKind == ObjectKind.EventNpc &&
                Vector3.Distance(objectTable.LocalPlayer?.Position ?? npc.Position, npc.Position) <= MaxInteractDistance)
            {
                var nativeNpc = (FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject*)npc.Address;
                var targetSystem = TargetSystem.Instance();
                if (targetSystem != null)
                {
                    targetSystem->SetHardTarget(nativeNpc, false, false, 0);
                    targetSystem->InteractWithObject(nativeNpc, false);
                }
                Status = $"No menu response from {vendorName}; retrying interaction without the line-of-sight check...";
                log.Information("Retried interaction with Poetics vendor {VendorName} without line-of-sight checking.", vendorName);
            }
            else
            {
                Status = $"Waiting for {vendorName}'s menu; the NPC is no longer within interaction range.";
            }

            interactionAttempts = 2;
            nextInteractionRetryUtc = DateTime.UtcNow.AddSeconds(3);
            return;
        }

        if (DateTime.UtcNow >= deadlineUtc)
        {
            Stop($"Timed out opening {vendorName}'s Item Exchange. Open its Poetics service manually, then press Scan shop and inventory.");
            return;
        }

        if (string.IsNullOrEmpty(lastSelectedMenu))
            Status = $"Waiting for {vendorName}'s dialogue/menu. Requested Poetics category: {requestedCategory}.";
        else
            Status = $"Selected {lastSelectedMenu}; waiting for the Item Exchange window...";
    }

    public void Stop(string reason = "Vendor shop opening stopped.")
    {
        phase = OpenPhase.Idle;
        Status = reason;
        log.Information("Vendor shop opener stopped: {Reason}", reason);
    }

    private string ResolveExchangeCategory(GameItemRecord item)
    {
        if (item.Slots.Any(x => x is "Ears" or "Neck" or "Wrists" or "FingerL" or "FingerR"))
            return "Other";

        if (item.Slots.Contains("MainHand") || item.Slots.Contains("OffHand"))
            return "Special Arms";

        var magicJobs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "WHM", "SCH", "AST", "SGE", "BLM", "SMN", "RDM", "PCT"
        };
        if (item.Name.Contains(" of Healing", StringComparison.OrdinalIgnoreCase) ||
            item.Name.Contains(" of Casting", StringComparison.OrdinalIgnoreCase) ||
            item.JobAbbreviations.Any(magicJobs.Contains))
            return "DoM";

        return "DoW";
    }

    private bool IsPoeticsMenuOption(string value)
    {
        var currencyName = catalog.FindItem(PoeticsVendorCatalog.CurrencyItemId)?.Name ?? "Allagan Tomestone of Poetics";
        var pluralName = currencyName.Replace("Tomestone", "Tomestones", StringComparison.OrdinalIgnoreCase);
        return value.Contains("Poetics", StringComparison.OrdinalIgnoreCase) ||
               value.Contains(currencyName, StringComparison.OrdinalIgnoreCase) ||
               value.Contains(pluralName, StringComparison.OrdinalIgnoreCase);
    }

    private static bool MatchesCategory(string value, string category) =>
        value.Contains(category, StringComparison.OrdinalIgnoreCase);

    private bool TryReadMenu(out nint addon, out List<string> entries)
    {
        addon = 0;
        entries = [];
        foreach (var name in new[] { "SelectIconString", "SelectString" })
        {
            var unit = gameGui.GetAddonByName<AtkUnitBase>(name, 1);
            if (unit == null || !unit->IsVisible || !unit->IsReady ||
                unit->UldManager.LoadedState != AtkLoadState.Loaded)
                continue;

            var popup = name == "SelectString"
                ? &((AddonSelectString*)unit)->PopupMenu.PopupMenu
                : &((AddonSelectIconString*)unit)->PopupMenu.PopupMenu;
            if (popup == null || popup->EntryCount <= 0)
                continue;

            var count = Math.Min((int)popup->EntryCount, 32);
            for (var i = 0; i < count; i++)
            {
                var entryPointer = popup->EntryNames[i].Value;
                if (entryPointer == null)
                {
                    entries.Add(string.Empty);
                    continue;
                }

                entries.Add(MemoryHelper.ReadSeStringNullTerminated((nint)entryPointer).TextValue.Trim());
            }

            addon = (nint)unit;
            return true;
        }

        return false;
    }

    private static void FireMenu(nint addonAddress, int index)
    {
        var addon = (AtkUnitBase*)addonAddress;
        if (addon == null || !addon->IsVisible || !addon->IsReady)
            return;

        var values = stackalloc AtkValue[1];
        values[0] = default;
        values[0].Type = AtkValueType.Int;
        values[0].Int = index;
        addon->FireCallback(1, values, true);
    }
}
