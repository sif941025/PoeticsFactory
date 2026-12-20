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
/// Opens the selected built-in Poetics vendor and selects the exact InclusionShop
/// category/subcategory for a requested item. A visible NPC is interacted with
/// immediately; VNAV is not required to reach a point behind the vendor counter.
/// </summary>
internal sealed unsafe class VendorShopOpener
{
    private const float MaxInteractDistance = 4f;
    private const int MaximumNpcMenuSelectionAttempts = 3;
    private static readonly TimeSpan NpcMenuSelectionRetryInterval = TimeSpan.FromMilliseconds(1500);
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
    private uint requestedItemId;
    private string requestedItemName = "selected Poetics gear";
    private string vendorName = "Poetics vendor";
    private DateTime deadlineUtc;
    private DateTime nextMenuActionUtc;
    private DateTime nextInteractionRetryUtc;
    private ulong vendorGameObjectId;
    private int interactionAttempts;
    private string lastSelectedMenu = string.Empty;
    private int menuSelectionAttempts;
    private DateTime nextMenuSelectionRetryUtc = DateTime.MinValue;
    private string lastPageStatus = string.Empty;
    // Distinguish a stale/generic Currency Exchange window from the same native
    // shop addon opened after the NPC's explicit Poetics Weapons route was selected.
    private bool weaponExchangeRouteSelected;

    public bool IsRunning => phase != OpenPhase.Idle;
    public bool ShopReady { get; private set; }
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

    public bool IsNpcVisible(IGameObject npc)
    {
        if (npc == null || !npc.IsValid())
            return false;

        var targetSystem = TargetSystem.Instance();
        if (targetSystem == null)
            return false;

        var nativeNpc = (FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject*)npc.Address;
        return targetSystem->IsObjectOnScreen(nativeNpc);
    }

    public bool TryStartForProfile(ExchangeProfile profile, out string message)
    {
        var entry = profile.Items
            .Where(x => x.Enabled && x.ItemId > 0 && PoeticsVendorCatalog.IsSupportedPoeticsGear(catalog.FindItem(x.ItemId)))
            .OrderBy(x => GetCurrencyExchangePageOrder(x.ItemId))
            .ThenBy(x => x.ItemId)
            .FirstOrDefault();

        if (entry != null)
            return TryStart(profile, entry.ItemId, out message);

        // Opening a vendor is also a navigation/interaction test. Do not silently skip
        // the actual NPC interaction just because the user has not populated that
        // vendor's purchase list yet. Use a known item from the relevant augmented
        // Poetics series to select the correct vendor menu route, but never add or buy it.
        var representativeItem = catalog.FindRepresentativePoeticsGear(profile.GearLevel);
        if (representativeItem == null)
        {
            message = $"No enabled purchase item exists for {profile.NpcName}, and no representative Poetics item could be resolved for gear level {profile.GearLevel}.";
            Status = message;
            return false;
        }

        if (!TryStart(profile, representativeItem.ItemId, out message))
            return false;

        Status = $"No enabled gear is saved for {profile.NpcName}; using {representativeItem.Name} only to open the shop. It will not be added to the purchase list or purchased.";
        message = Status;
        log.Information(
            "No enabled purchase entry for {VendorName}; using representative item {ItemId} ({ItemName}) only to open the shop.",
            profile.NpcName, representativeItem.ItemId, representativeItem.Name);
        return true;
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

        if (IsRunning)
        {
            message = "A vendor shop-opening sequence is already running.";
            return false;
        }

        var item = catalog.FindItem(itemId);
        if (!PoeticsVendorCatalog.IsSupportedPoeticsGear(item))
        {
            message = "Select a supported Poetics equipment item before opening its exchange category.";
            Status = message;
            return false;
        }

        var isWeaponRequest = IsWeaponItem(item!);
        var shopAlreadyOpen = shopReader.Refresh(force: true) && shopReader.IsShopOpen;
        var existingWeaponOfferIsVisible = isWeaponRequest &&
                                           shopAlreadyOpen &&
                                           shopReader.IsCurrencyExchangeShop &&
                                           shopReader.Listings.Any(x => x.ItemId == itemId);
        if (isWeaponRequest && shopAlreadyOpen && shopReader.IsCurrencyExchangeShop &&
            !existingWeaponOfferIsVisible)
        {
            if (!TryCloseCurrencyExchangeForWeapon(out var closeMessage))
            {
                message = closeMessage;
                Status = message;
                return false;
            }

            shopAlreadyOpen = false;
            log.Information(
                "Closed a Currency Exchange window that did not contain the requested weapon before opening the NPC's Poetics Weapons dialogue for {ItemId} ({ItemName}) at {VendorName}.",
                itemId, item!.Name, profile.NpcName);
        }
        else if (existingWeaponOfferIsVisible)
        {
            log.Information(
                "Reusing the already-open NPC-selected Weapons exchange because the exact requested Item ID {ItemId} ({ItemName}) is present in its live offers.",
                itemId, item!.Name);
        }

        IGameObject? npc = null;
        var distance = 0f;
        var menuAlreadyOpen = TryReadMenu(out _, out _);

        if (!shopAlreadyOpen && !menuAlreadyOpen)
        {
            if (clientState.TerritoryType != profile.TerritoryId)
            {
                message = $"Travel to {profile.LocationName} first. Current territory: {clientState.TerritoryType}; vendor territory: {profile.TerritoryId}.";
                Status = message;
                return false;
            }

            npc = objectTable
                .Where(x => x != null && x.IsValid() && x.IsTargetable &&
                            x.ObjectKind == ObjectKind.EventNpc && profile.MatchesNpc(x.BaseId))
                .OrderBy(x => Vector3.Distance(x.Position, objectTable.LocalPlayer?.Position ?? x.Position))
                .FirstOrDefault();

            if (npc == null)
            {
                message = $"{profile.NpcName} was not found in the nearby object list. Use vendor travel first.";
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

            distance = Vector3.Distance(player.Position, npc.Position);
            var nativeNpc = (FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject*)npc.Address;
            var targetSystem = TargetSystem.Instance();
            if (targetSystem == null)
            {
                message = "The game's TargetSystem is unavailable.";
                Status = message;
                return false;
            }

            if (distance > MaxInteractDistance)
            {
                message = $"{profile.NpcName} is {distance:F1} yalms away. Visibility alone is not interaction range; use Travel to selected vendor to approach the customer side of the counter.";
                Status = message;
                return false;
            }

            try
            {
                // This is an explicit vendor action, so ignore target-mode filters and
                // bypass the camera/line-of-sight raycast. Range was validated above.
                var hardTargetSet = targetSystem->SetHardTarget(nativeNpc, true, false, 0);
                var interactionResult = targetSystem->InteractWithObject(nativeNpc, false);
                log.Information(
                    "Vendor interaction request for {VendorName}: BaseId {BaseId}, ObjectId {ObjectId}, hard target set {HardTargetSet}, native result 0x{InteractionResult:X}.",
                    profile.NpcName, npc.BaseId, npc.GameObjectId, hardTargetSet, interactionResult);
            }
            catch (Exception ex)
            {
                message = $"Could not interact with {profile.NpcName}.";
                Status = message;
                log.Warning(ex, "Could not interact with Poetics vendor {VendorName}.", profile.NpcName);
                return false;
            }
        }

        profileId = profile.Id;
        territoryId = profile.TerritoryId;
        weaponExchangeRouteSelected = existingWeaponOfferIsVisible;
        requestedItemId = itemId;
        requestedItemName = item!.Name;
        vendorName = profile.NpcName;
        ShopReady = false;
        deadlineUtc = DateTime.UtcNow.AddSeconds(25);
        nextMenuActionUtc = DateTime.MinValue;
        nextInteractionRetryUtc = DateTime.UtcNow.AddSeconds(2.5);
        vendorGameObjectId = npc?.GameObjectId ?? 0;
        interactionAttempts = shopAlreadyOpen ? 0 : 1;
        lastSelectedMenu = string.Empty;
        menuSelectionAttempts = 0;
        nextMenuSelectionRetryUtc = DateTime.MinValue;
        lastPageStatus = string.Empty;
        phase = OpenPhase.WaitingForMenuOrShop;

        Status = shopAlreadyOpen
            ? $"Item Exchange is already open. Finding the live page for {requestedItemName}..."
            : $"Interacted directly with {vendorName} ({distance:F1} yalms). Waiting for its Poetics exchange menu...";
        message = Status;
        log.Information(
            "Started direct Poetics vendor interaction for {VendorName}, item {ItemId} ({ItemName}), distance {Distance:F1}, visible {Visible}.",
            vendorName, itemId, requestedItemName, distance, npc != null && IsNpcVisible(npc));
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
        var requestedItem = catalog.FindItem(requestedItemId);
        var isWeaponRequest = requestedItem != null && IsWeaponItem(requestedItem);
        nint menuAddon = 0;
        List<string> menuEntries = [];
        var hasNpcMenu = DateTime.UtcNow >= nextMenuActionUtc &&
                         TryReadMenu(out menuAddon, out menuEntries);

        // The exact requested offer in the live native shop is stronger evidence
        // than a stale SelectString addon that can remain visible during the UI
        // transition. Accept the shop immediately once that Item ID is present.
        if (isWeaponRequest &&
            shopReader.IsCurrencyExchangeShop &&
            shopReader.Listings.Any(x => x.ItemId == requestedItemId))
        {
            phase = OpenPhase.Idle;
            ShopReady = true;
            weaponExchangeRouteSelected = true;
            Status = $"Opened {vendorName}'s NPC-selected Weapons exchange for {requestedItemName}; exact Item ID {requestedItemId} is present in {shopReader.Listings.Count} live offers.";
            lastSelectedMenu = string.Empty;
            menuSelectionAttempts = 0;
            nextMenuSelectionRetryUtc = DateTime.MinValue;
            log.Information(
                "Weapon exchange is ready for {VendorName}: exact requested Item ID {ItemId} ({ItemName}) is present in live Currency Exchange offers. Ignoring stale NPC menu visibility.",
                vendorName, requestedItemId, requestedItemName);
            return;
        }

        // The native addon can become visible a short time before its offer AtkValues
        // are ready. Do not mistake this transition for a failed NPC interaction:
        // a second InteractWithObject here can dismiss the shop and reopen the dialogue.
        if (shopReader.HasVisibleExchangeWindow && !shopReader.IsShopOpen)
        {
            // A stale SelectString/SelectIconString addon can remain visible while
            // the exchange window replaces it. The native exchange window takes
            // priority: do not dispatch another menu callback or category switch
            // until its own offer data has been parsed.
            Status = $"The native exchange window is visible but its offer data is still loading. Waiting without NPC menu actions or category changes. Reader: {shopReader.Status}";
            if (DateTime.UtcNow >= deadlineUtc)
                Stop($"The exchange window remained visible but its offer data did not become ready for {requestedItemName}. Reader: {shopReader.Status}");
            return;
        }

        // ShopExchangeCurrency is also the native UI that can appear AFTER the NPC's
        // explicit "Allagan Tomestones of Poetics (... Weapons)" dialogue route.
        // Close it only when no Weapons route has been selected in this session.
        // Once that NPC route has been selected, this same addon is the expected
        // weapon shop context and must be inspected instead of immediately closed.
        if (isWeaponRequest &&
            shopReader.IsCurrencyExchangeShop &&
            !shopReader.Listings.Any(x => x.ItemId == requestedItemId))
        {
            // Never accept the default Weapons tab as the dedicated NPC route.
            // The exact requested Item ID must be present in the live offers.
            // Close an empty/wrong page even if a stale NPC menu is still visible
            // or a previous generic category callback was dispatched.
            if (!TryCloseCurrencyExchangeForWeapon(out var closeMessage))
            {
                Stop(closeMessage);
                return;
            }

            weaponExchangeRouteSelected = false;
            lastSelectedMenu = string.Empty;
            menuSelectionAttempts = 0;
            nextMenuSelectionRetryUtc = DateTime.MinValue;
            nextMenuActionUtc = DateTime.MinValue;
            if (!hasNpcMenu)
                nextInteractionRetryUtc = DateTime.UtcNow.AddMilliseconds(500);

            Status = $"Rejected the empty/default Weapons page at {vendorName}; reopening the NPC dialogue for the dedicated {requestedItemName} exchange. The exact Item ID must appear before purchase.";
            log.Warning(
                "Rejected an empty or incorrect Currency Exchange Weapons page for {VendorName}: requested Item ID {ItemId} ({ItemName}) is not in live offers. Returning to the NPC dialogue. Offers: {Offers}",
                vendorName, requestedItemId, requestedItemName,
                shopReader.Listings.Count == 0
                    ? "none"
                    : string.Join(" | ", shopReader.Listings.Select(x => $"{x.ItemId}:{x.Name}")));
        }

        if (shopReader.IsShopOpen)
        {
            if (shopReader.IsCurrencyExchangeShop)
            {
                if (shopReader.TrySelectCurrencyExchangeItemPage(
                        requestedItemId, out var currencyTabChanged, out var currencyTabMessage))
                {
                    if (currencyTabChanged)
                    {
                        Status = currencyTabMessage;
                        nextMenuActionUtc = DateTime.UtcNow.AddMilliseconds(450);
                        return;
                    }

                    shopReader.Refresh(force: true);
                    if (shopReader.Listings.Any(x => x.ItemId == requestedItemId))
                    {
                        phase = OpenPhase.Idle;
                        ShopReady = true;
                        Status = weaponExchangeRouteSelected
                            ? $"Opened {vendorName}'s NPC-selected Weapons exchange for {requestedItemName}. {shopReader.Listings.Count} live offers detected."
                            : $"Opened {vendorName}'s Currency Exchange and selected the page containing {requestedItemName}. {shopReader.Listings.Count} live offers detected.";
                        log.Information(
                            "Opened Currency Exchange for {VendorName}; item {ItemId} is visible on the selected tab with {OfferCount} live offers.",
                            vendorName, requestedItemId, shopReader.Listings.Count);
                        return;
                    }
                }

                if (DateTime.UtcNow >= deadlineUtc)
                {
                    var offers = shopReader.Listings.Count == 0
                        ? "none"
                        : string.Join(" | ", shopReader.Listings.Select(x => $"{x.ItemId}:{x.Name} ({x.CostPerItem}, row {x.Index})"));
                    var reason = $"Timed out selecting the Currency Exchange page for {requestedItemName} (expected Item ID {requestedItemId}; NPC Weapons route selected: {weaponExchangeRouteSelected}). {currencyTabMessage} Reader: {shopReader.Status} Parsed offers: {offers}";
                    log.Warning(
                        "Currency Exchange page did not resolve expected item {ItemId} ({ItemName}) for {VendorName}. Reader status: {ReaderStatus}. Parsed offers: {Offers}",
                        requestedItemId, requestedItemName, vendorName, shopReader.Status, offers);
                    Stop(reason);
                    return;
                }

                Status = $"Selecting Currency Exchange page for {requestedItemName} (Item ID {requestedItemId}): {currencyTabMessage}. {shopReader.Status}";
                return;
            }

            if (shopReader.TrySelectItemPage(requestedItemId, out var selectionChanged, out var selectionMessage))
            {
                if (!string.Equals(selectionMessage, lastPageStatus, StringComparison.Ordinal))
                {
                    lastPageStatus = selectionMessage;
                    Status = selectionMessage;
                }

                if (selectionChanged)
                {
                    nextMenuActionUtc = DateTime.UtcNow.AddMilliseconds(350);
                    return;
                }

                shopReader.Refresh(force: true);
                if (shopReader.Listings.Any(x => x.ItemId == requestedItemId))
                {
                    phase = OpenPhase.Idle;
                    ShopReady = true;
                    Status = $"Opened {vendorName}'s Item Exchange and selected the page containing {requestedItemName}. {shopReader.Listings.Count} live offers detected.";
                    log.Information(
                        "Opened Poetics Item Exchange for {VendorName}; item {ItemId} is visible in {OfferCount} live offers.",
                        vendorName, requestedItemId, shopReader.Listings.Count);
                    return;
                }

                Status = $"Selected the InclusionShop page for {requestedItemName}; waiting for its live listing to refresh...";
            }
            else
            {
                Status = $"Item Exchange is open; resolving the category/subcategory for {requestedItemName}: {selectionMessage}";
            }

            if (DateTime.UtcNow >= deadlineUtc)
                Stop($"Timed out selecting the InclusionShop page for {requestedItemName}. {Status}");
            return;
        }

        if (hasNpcMenu)
        {
            var addon = menuAddon;
            var entries = menuEntries;
            var item = catalog.FindItem(requestedItemId);
            if (item == null)
            {
                Status = $"Could not resolve game data for {requestedItemName}; refusing to guess a vendor menu option.";
                return;
            }

            // Prefer the dedicated item-level Weapons dialogue option over a
            // generic "Weapons" category entry. The default Weapons tab inside
            // Currency Exchange is not the same thing as Hismena/Enna/etc.'s
            // "Poetics (IL xxx Weapons)" NPC route.
            var requestedCategory = GetExchangeCategory(item);
            var isWeapon = IsWeaponItem(item);
            var normalizedRequestedName = isWeapon ? NormalizeMenuItemName(item.Name) : string.Empty;
            var directWeaponOptions = isWeapon
                ? entries
                    .Select((entry, index) => (entry, index))
                    .Where(x =>
                    {
                        var normalizedEntry = NormalizeMenuItemName(x.entry);
                        return normalizedRequestedName.Length > 0 &&
                               normalizedEntry.Contains(normalizedRequestedName, StringComparison.Ordinal);
                    })
                    .ToArray()
                : [];
            var exactWeaponPoeticsOptions = isWeapon
                ? entries
                    .Select((entry, index) => (entry, index))
                    .Where(x => IsPoeticsMenuOption(x.entry) &&
                                IsWeaponExchangeMenuOption(x.entry) &&
                                ContainsExactNumber(x.entry, item.ItemLevel))
                    .ToArray()
                : [];
            var dedicatedWeaponOptionVisible =
                directWeaponOptions.Length > 0 || exactWeaponPoeticsOptions.Length > 0;

            var categoryOptions = entries
                .Select((entry, index) => (entry, index))
                .Where(x => IsSimpleExchangeCategoryOption(x.entry, requestedCategory))
                .ToArray();

            if (categoryOptions.Length > 1 && !dedicatedWeaponOptionVisible)
            {
                Status = $"Multiple {requestedCategory} category options appeared in {vendorName}'s dialogue. Refusing to guess. Options: {string.Join(" | ", categoryOptions.Select(x => x.entry))}";
                log.Warning("Ambiguous {Category} category menu for {VendorName}, item {ItemId}.",
                    requestedCategory, vendorName, requestedItemId);
                return;
            }

            // A plain Weapons entry can be an intermediate NPC category, but it is
            // never latched as the final weapon route. The exact item-level option
            // must be selected on a later dialogue page and verified against live offers.
            if (categoryOptions.Length == 1 && !dedicatedWeaponOptionVisible)
            {
                var selectedCategory = categoryOptions[0];
                TrySelectNpcMenuOption(
                    addon,
                    selectedCategory.entry,
                    selectedCategory.index,
                    $"NPC {requestedCategory} intermediate category");
                return;
            }

            // Some NPCs reveal a dedicated weapon list after a parent dialogue menu.
            if (isWeapon)
            {
                if (directWeaponOptions.Length > 1)
                {
                    Status = $"Multiple weapon dialogue entries match {requestedItemName}. Refusing to guess. Options: {string.Join(" | ", directWeaponOptions.Select(x => x.entry))}";
                    log.Warning("Ambiguous direct weapon menu entries for item {ItemId} ({ItemName}) at {VendorName}.",
                        requestedItemId, requestedItemName, vendorName);
                    return;
                }

                if (directWeaponOptions.Length == 1)
                {
                    var chosenWeapon = directWeaponOptions[0];
                    if (TrySelectNpcMenuOption(
                            addon,
                            chosenWeapon.entry,
                            chosenWeapon.index,
                            $"Exact weapon {requestedItemName} from the NPC's dedicated Weapons list"))
                    {
                        weaponExchangeRouteSelected = true;
                        log.Information(
                            "Dispatched dedicated NPC weapon list option for item {ItemId} ({ItemName}) at {VendorName}: {MenuOption}.",
                            requestedItemId, requestedItemName, vendorName, chosenWeapon.entry);
                    }
                    return;
                }
            }

            var poeticsOptions = entries
                .Select((entry, index) => (entry, index))
                .Where(x => IsPoeticsMenuOption(x.entry))
                .ToArray();

            if (poeticsOptions.Length == 0)
            {
                Status = $"Vendor dialogue detected; waiting for a supported Poetics exchange or category option. Visible options: {string.Join(" | ", entries.Take(8))}";
            }
            else
            {
                var expectedRole = isWeapon
                    ? "Weapons"
                    : IsMagicJobItem(item) ? "DoM" : "DoW";

                var matchingOptions = poeticsOptions
                    .Where(x => x.entry.Contains(expectedRole, StringComparison.OrdinalIgnoreCase))
                    .ToArray();
                var levelSpecificOptions = matchingOptions
                    .Where(x => ContainsExactNumber(x.entry, item.ItemLevel))
                    .ToArray();

                (string entry, int index)? selected = null;
                var selectedDescription = string.Empty;
                if (levelSpecificOptions.Length == 1)
                {
                    selected = levelSpecificOptions[0];
                    selectedDescription = $"exact {expectedRole} Poetics exchange (iLvl {item.ItemLevel})";
                }
                else if (levelSpecificOptions.Length > 1)
                {
                    Status = $"Multiple {expectedRole} Poetics routes match iLvl {item.ItemLevel} for {requestedItemName}. Refusing to guess. Options: {string.Join(" | ", levelSpecificOptions.Select(x => x.entry))}";
                    log.Warning("Ambiguous Poetics vendor menu for {ItemName} (iLvl {ItemLevel}, role {Role}).",
                        requestedItemName, item.ItemLevel, expectedRole);
                    return;
                }
                else if (item.EquipLevel == 50 &&
                         matchingOptions.Length == 1 &&
                         !ContainsExplicitItemLevel(matchingOptions[0].entry))
                {
                    selected = matchingOptions[0];
                    selectedDescription = $"{expectedRole} Poetics exchange";
                }
                else
                {
                    var genericExchangeOptions = poeticsOptions
                        .Where(x => IsGenericPoeticsMenuOption(x.entry))
                        .ToArray();
                    if (genericExchangeOptions.Length == 1)
                    {
                        selected = genericExchangeOptions[0];
                        selectedDescription = "intermediate Poetics exchange menu";
                    }
                    else
                    {
                        var visible = matchingOptions.Length == 0
                            ? poeticsOptions.Select(x => x.entry)
                            : matchingOptions.Select(x => x.entry);
                        Status = genericExchangeOptions.Length > 1
                            ? $"Multiple generic Poetics exchange entries appeared for {requestedItemName}. Refusing to guess. Options: {string.Join(" | ", genericExchangeOptions.Select(x => x.entry))}"
                            : $"No exact {expectedRole} Poetics route for {requestedItemName} (iLvl {item.ItemLevel}). Refusing to select a legacy or ambiguous offer. Matching options: {string.Join(" | ", visible)}";
                        log.Warning(
                            "No unique Poetics vendor route for {ItemName} (iLvl {ItemLevel}, role {Role}); generic route count {GenericCount}.",
                            requestedItemName, item.ItemLevel, expectedRole, genericExchangeOptions.Length);
                        return;
                    }
                }

                if (selected.HasValue)
                {
                    var chosen = selected.Value;
                    var dedicatedWeaponRoute =
                        isWeapon &&
                        IsWeaponExchangeMenuOption(chosen.entry) &&
                        (ContainsExactNumber(chosen.entry, item.ItemLevel) ||
                         (item.EquipLevel == 50 && !ContainsExplicitItemLevel(chosen.entry)));

                    var callbackAccepted = TrySelectNpcMenuOption(
                        addon,
                        chosen.entry,
                        chosen.index,
                        $"{selectedDescription}: {chosen.entry}");
                    if (dedicatedWeaponRoute && callbackAccepted)
                    {
                        weaponExchangeRouteSelected = true;
                        log.Information(
                            "Dispatched dedicated NPC Poetics Weapons route for item {ItemId} ({ItemName}) at {VendorName}: {MenuOption}. The resulting shop must contain the exact Item ID.",
                            requestedItemId, requestedItemName, vendorName, chosen.entry);
                    }
                    return;
                }
            }
        }
        // Retry transient interaction failures, but never fire another interact while a
        // vendor dialogue is already on screen. This matters after zone transitions and
        // when the NPC becomes targetable a moment after the player arrives.
        if (interactionAttempts < 4 &&
            DateTime.UtcNow >= nextInteractionRetryUtc &&
            string.IsNullOrEmpty(lastSelectedMenu) &&
            menuSelectionAttempts == 0 &&
            !shopReader.HasVisibleExchangeWindow &&
            !TryReadMenu(out _, out _))
        {
            var npc = objectTable.SearchById(vendorGameObjectId);
            if (npc != null && npc.IsValid() && npc.IsTargetable && npc.ObjectKind == ObjectKind.EventNpc)
            {
                var nativeNpc = (FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject*)npc.Address;
                var targetSystem = TargetSystem.Instance();
                if (targetSystem != null)
                {
                    var hardTargetSet = targetSystem->SetHardTarget(nativeNpc, true, false, 0);
                    var interactionResult = targetSystem->InteractWithObject(nativeNpc, false);
                    interactionAttempts++;
                    nextInteractionRetryUtc = DateTime.UtcNow.AddSeconds(2.5);
                    Status = $"No menu response from {vendorName}; interaction retry {interactionAttempts}/4 (target set: {hardTargetSet}, native result: 0x{interactionResult:X}).";
                    log.Information(
                        "Retried Poetics vendor interaction {Attempt}/4 for {VendorName}: hard target set {HardTargetSet}, native result 0x{InteractionResult:X}.",
                        interactionAttempts, vendorName, hardTargetSet, interactionResult);
                    return;
                }
            }

            interactionAttempts++;
            nextInteractionRetryUtc = DateTime.UtcNow.AddSeconds(2.5);
            return;
        }

        if (DateTime.UtcNow >= deadlineUtc)
        {
            var offers = shopReader.Listings.Count == 0
                ? "none"
                : string.Join(" | ", shopReader.Listings.Select(x => $"{x.ItemId}:{x.Name} (row {x.Index}, cost {x.CostPerItem})"));
            Stop(
                $"Timed out opening {vendorName}'s exchange for {requestedItemName}. Last NPC option: {lastSelectedMenu}; menu selection attempts: {menuSelectionAttempts}/{MaximumNpcMenuSelectionAttempts}; NPC Weapons route selected: {weaponExchangeRouteSelected}; shop open: {shopReader.IsShopOpen}; reader: {shopReader.Status}; live offers: {offers}.");
            return;
        }

        if (string.IsNullOrEmpty(lastSelectedMenu))
            Status = $"Waiting for {vendorName}'s dialogue/menu; direct interaction was attempted.";
        else
            Status = $"Selected {lastSelectedMenu}; waiting for the Item Exchange window...";
    }

    public void Stop(string reason = "Vendor shop opening stopped.")
    {
        phase = OpenPhase.Idle;
        ShopReady = false;
        menuSelectionAttempts = 0;
        nextMenuSelectionRetryUtc = DateTime.MinValue;
        Status = reason;
        log.Information("Vendor shop opener stopped: {Reason}", reason);
    }

    private bool TrySelectNpcMenuOption(nint addonAddress, string entry, int index, string description)
    {
        var now = DateTime.UtcNow;
        if (shopReader.HasVisibleExchangeWindow && !shopReader.IsShopOpen)
        {
            Status = $"The native exchange window is visible while the NPC menu remains on screen. Waiting for its offer data instead of sending another dialogue callback. Reader: {shopReader.Status}";
            return false;
        }

        if (!string.Equals(entry, lastSelectedMenu, StringComparison.Ordinal))
        {
            lastSelectedMenu = entry;
            menuSelectionAttempts = 0;
            nextMenuSelectionRetryUtc = DateTime.MinValue;
        }

        if (menuSelectionAttempts >= MaximumNpcMenuSelectionAttempts)
        {
            Status =
                $"NPC menu option '{entry}' is still visible after {menuSelectionAttempts} selection attempts. The game has not advanced to the exchange shop; automatic re-interaction is paused to avoid reopening the same dialogue endlessly.";
            return false;
        }

        if (now < nextMenuSelectionRetryUtc)
        {
            Status =
                $"Waiting for the NPC to advance after selecting '{entry}' ({menuSelectionAttempts}/{MaximumNpcMenuSelectionAttempts} attempts sent)...";
            return false;
        }

        var callbackAccepted = FireMenu(addonAddress, index);
        menuSelectionAttempts++;
        nextMenuActionUtc = now.AddMilliseconds(500);
        nextMenuSelectionRetryUtc = now + NpcMenuSelectionRetryInterval;
        Status = callbackAccepted
            ? $"Sent NPC menu selection for {description} (attempt {menuSelectionAttempts}/{MaximumNpcMenuSelectionAttempts}). Waiting for the game to advance to the exchange shop..."
            : $"NPC menu callback was not acknowledged for {description} (attempt {menuSelectionAttempts}/{MaximumNpcMenuSelectionAttempts}). Will retry only if the same menu remains visible.";

        log.Information(
            "NPC menu selection dispatched for {VendorName}: {MenuOption} (option index {OptionIndex}), attempt {Attempt}/{MaximumAttempts}, callback accepted={CallbackAccepted}.",
            vendorName, entry, index, menuSelectionAttempts, MaximumNpcMenuSelectionAttempts, callbackAccepted);
        return callbackAccepted;
    }

    private static bool ContainsExactNumber(string text, int number)
    {
        if (number <= 0)
            return false;

        var token = number.ToString(System.Globalization.CultureInfo.InvariantCulture);
        for (var index = 0; (index = text.IndexOf(token, index, StringComparison.Ordinal)) >= 0; index += token.Length)
        {
            var beforeIsBoundary = index == 0 || !char.IsDigit(text[index - 1]);
            var end = index + token.Length;
            var afterIsBoundary = end >= text.Length || !char.IsDigit(text[end]);
            if (beforeIsBoundary && afterIsBoundary)
                return true;
        }

        return false;
    }

    private static bool ContainsExplicitItemLevel(string text)
    {
        var consecutiveDigits = 0;
        foreach (var character in text)
        {
            consecutiveDigits = char.IsDigit(character) ? consecutiveDigits + 1 : 0;
            if (consecutiveDigits >= 3)
                return true;
        }

        return false;
    }

    private static bool IsMagicJobItem(GameItemRecord item)
    {
        // ClassJobCategory rows can include the original base classes as well as
        // their combat jobs. Shire Philosopher gear, for example, is shared by
        // THM / ACN / BLM / SMN / RDM / BLU / PCT. Omitting THM and ACN routes
        // those items into Hismena's DoW page, where their Item IDs do not exist.
        // CNJ is included for the healer-side DoM gear family.
        var magicJobs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "CNJ", "THM", "ACN",
            "WHM", "SCH", "AST", "SGE",
            "BLM", "SMN", "RDM", "BLU", "PCT"
        };

        return item.JobAbbreviations.Any(magicJobs.Contains);
    }


    private static bool IsWeaponItem(GameItemRecord item) =>
        item.Slots.Any(x => x is "MainHand" or "OffHand");

    private static bool IsWeaponExchangeMenuOption(string value) =>
        ContainsCategoryWord(value, "weapon") ||
        value.Contains("武器", StringComparison.Ordinal);

    private static string NormalizeMenuItemName(string value) =>
        new(value.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

    private bool TryCloseCurrencyExchangeForWeapon(out string message)
    {
        message = string.Empty;
        var addon = gameGui.GetAddonByName<AtkUnitBase>("ShopExchangeCurrency", 1);
        if (addon == null || !addon->IsVisible || !addon->IsReady)
            return true;

        var closed = addon->Close(true);
        shopReader.Refresh(force: true);
        if (shopReader.IsCurrencyExchangeShop)
        {
            message = "The generic Currency Exchange window is still open, so the dedicated NPC weapon exchange cannot be opened safely. Close the Currency Exchange manually and retry.";
            log.Warning(
                "Could not close the generic Currency Exchange window before opening the dedicated weapon dialogue. Close returned {CloseResult}; reader: {ReaderStatus}.",
                closed, shopReader.Status);
            return false;
        }

        log.Information(
            "Closed the generic ShopExchangeCurrency addon before resolving the dedicated weapon exchange dialogue (Close returned {CloseResult}).",
            closed);
        return true;
    }

    private static string GetExchangeCategory(GameItemRecord item)
    {
        if (item.Slots.Any(x => x is "MainHand" or "OffHand"))
            return "Weapons";
        if (item.Slots.Any(x => x is "Ears" or "Neck" or "Wrists" or "FingerL" or "FingerR"))
            return "Accessories";
        return "Armor";
    }

    private static bool IsSimpleExchangeCategoryOption(string value, string category)
    {
        var text = value.Trim();
        if (text.Length == 0 || text.Length > 80 ||
            text.Contains("Poetics", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("Tomestone", StringComparison.OrdinalIgnoreCase) ||
            ContainsExplicitItemLevel(text))
            return false;

        // The NPC may label the category as "Weapons", "Exchange Weapons" or
        // "Purchase Weapons". Match the category word inside a short menu entry,
        // not only when the entire label equals the tab name.
        return category switch
        {
            "Weapons" => ContainsCategoryWord(text, "weapon") || text.Contains("武器", StringComparison.Ordinal),
            "Armor" => ContainsCategoryWord(text, "armor") ||
                       ContainsCategoryWord(text, "armour") ||
                       text.Contains("防具", StringComparison.Ordinal),
            "Accessories" => ContainsCategoryWord(text, "accessor") ||
                             text.Contains("アクセサリー", StringComparison.Ordinal) ||
                             text.Contains("飾品", StringComparison.Ordinal) ||
                             text.Contains("饰品", StringComparison.Ordinal),
            _ => false
        };
    }

    private static bool ContainsCategoryWord(string text, string token)
    {
        for (var index = 0; (index = text.IndexOf(token, index, StringComparison.OrdinalIgnoreCase)) >= 0; index += token.Length)
        {
            var beforeIsBoundary = index == 0 || !char.IsLetter(text[index - 1]);
            var end = index + token.Length;
            var afterIsBoundary = end >= text.Length || !char.IsLetter(text[end]);
            if (beforeIsBoundary && afterIsBoundary)
                return true;
        }

        return false;
    }

    private bool IsGenericPoeticsMenuOption(string value)
    {
        if (!IsPoeticsMenuOption(value) || ContainsExplicitItemLevel(value))
            return false;

        return !new[]
        {
            "Weapons", "Weapon", "DoW", "DoM", "Special Arms", "Other",
            "Accessories", "Armor", "Armour"
        }.Any(token => value.Contains(token, StringComparison.OrdinalIgnoreCase));
    }

    private bool IsPoeticsMenuOption(string value)
    {
        var currencyName = catalog.FindItem(PoeticsVendorCatalog.CurrencyItemId)?.Name ?? "Allagan Tomestone of Poetics";
        var pluralName = currencyName.Replace("Tomestone", "Tomestones", StringComparison.OrdinalIgnoreCase);
        return value.Contains("Poetics", StringComparison.OrdinalIgnoreCase) ||
               value.Contains(currencyName, StringComparison.OrdinalIgnoreCase) ||
               value.Contains(pluralName, StringComparison.OrdinalIgnoreCase);
    }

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
                entries.Add(entryPointer == null
                    ? string.Empty
                    : MemoryHelper.ReadSeStringNullTerminated((nint)entryPointer).TextValue.Trim());
            }

            addon = (nint)unit;
            return true;
        }

        return false;
    }

    private static bool FireMenu(nint addonAddress, int index)
    {
        var addon = (AtkUnitBase*)addonAddress;
        if (addon == null || !addon->IsVisible || !addon->IsReady)
            return false;

        var values = stackalloc AtkValue[1];
        values[0] = default;
        values[0].Type = AtkValueType.Int;
        values[0].Int = index;
        return addon->FireCallback(1, values, true);
    }
}
