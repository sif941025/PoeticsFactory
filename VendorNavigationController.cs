using System.Numerics;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin.Services;

namespace PoeticsFactory;

/// <summary>
/// Travels to a configured Poetics vendor. Lifestream handles territory transfer.
/// As soon as the live NPC is visible or within direct-interaction range, the controller
/// stops VNAV and opens the NPC shop directly instead of routing to a point behind a stall.
/// VNAV is only used to reveal/approach the vendor when it is not yet visible or interactable.
/// </summary>
internal sealed class VendorNavigationController
{
    private enum NavigationPhase
    {
        Idle,
        WaitingForTerritory,
        WaitingForVendorObject,
        MovingToVendor,
        OpeningShop,
        Completed
    }

    private const float InteractionRange = 2.5f;
    private const float DirectInteractionRange = 8f;
    private const float ArrivalTolerance = 3.5f;
    private readonly IClientState clientState;
    private readonly IObjectTable objectTable;
    private readonly LifestreamTravelService travelService;
    private readonly DependencyMonitor dependencies;
    private readonly VendorShopOpener vendorShopOpener;
    private readonly IPluginLog log;
    private NavigationPhase phase;
    private string profileId = string.Empty;
    private uint vendorBaseId;
    private uint[] additionalVendorBaseIds = [];
    private string vendorName = "Poetics vendor";
    private DateTime deadlineUtc;

    public bool IsRunning => phase is NavigationPhase.WaitingForTerritory
        or NavigationPhase.WaitingForVendorObject
        or NavigationPhase.MovingToVendor
        or NavigationPhase.OpeningShop;

    public string Status { get; private set; } = "Vendor travel has not been started.";

    public VendorNavigationController(
        IClientState clientState,
        IObjectTable objectTable,
        LifestreamTravelService travelService,
        DependencyMonitor dependencies,
        VendorShopOpener vendorShopOpener,
        IPluginLog log)
    {
        this.clientState = clientState;
        this.objectTable = objectTable;
        this.travelService = travelService;
        this.dependencies = dependencies;
        this.vendorShopOpener = vendorShopOpener;
        this.log = log;
    }

    public bool TryStart(ExchangeProfile profile, out string message)
    {
        message = string.Empty;
        if (!clientState.IsLoggedIn)
        {
            message = "Log in before starting vendor travel.";
            Status = message;
            return false;
        }

        if (IsRunning)
        {
            message = "Vendor travel is already running. Stop it before starting another route.";
            return false;
        }

        if (profile.NpcBaseId == 0)
        {
            message = "This vendor profile has no NPC Base ID, so its destination cannot be identified.";
            Status = message;
            return false;
        }

        profileId = profile.Id;
        vendorBaseId = profile.NpcBaseId;
        additionalVendorBaseIds = profile.AdditionalNpcBaseIds?.ToArray() ?? [];
        vendorName = string.IsNullOrWhiteSpace(profile.NpcName) ? profile.Name : profile.NpcName;

        if (clientState.TerritoryType == profile.TerritoryId)
        {
            phase = NavigationPhase.WaitingForVendorObject;
            deadlineUtc = DateTime.UtcNow.AddSeconds(90);
            Status = $"In {profile.LocationName}; looking for a visible {vendorName}...";
            message = Status;
            TryBeginApproach(profile);
            return true;
        }

        bool teleportAccepted;
        if (profile.MapId > 0)
        {
            teleportAccepted = travelService.TryTeleportToNearestAetheryteFromMapCoordinates(
                profile.TerritoryId, profile.MapId, profile.MapX, profile.MapY, out message);
        }
        else if (profile.NpcPositionX != 0 || profile.NpcPositionY != 0 || profile.NpcPositionZ != 0)
        {
            teleportAccepted = travelService.TryTeleportToNearestAetheryte(
                profile.TerritoryId, profile.NpcPosition, out message);
        }
        else
        {
            message = "This custom vendor has no saved position. Record the vendor while targeting it first.";
            Status = message;
            return false;
        }

        if (!teleportAccepted)
        {
            Status = message;
            return false;
        }

        phase = NavigationPhase.WaitingForTerritory;
        deadlineUtc = DateTime.UtcNow.AddMinutes(3);
        Status = $"Lifestream accepted the route to {profile.LocationName}. Waiting for the destination territory...";
        message = Status;
        log.Information("Vendor travel started for {VendorName} (BaseId {BaseId}) to territory {TerritoryId}.",
            vendorName, vendorBaseId, profile.TerritoryId);
        return true;
    }

    public void Tick(ExchangeProfile? selectedProfile)
    {
        if (!IsRunning)
            return;

        if (!clientState.IsLoggedIn)
        {
            Stop("Vendor travel stopped because the character logged out.");
            return;
        }

        if (selectedProfile == null || selectedProfile.Id != profileId)
        {
            Stop("Vendor travel stopped because the selected vendor profile changed.");
            return;
        }

        if (phase == NavigationPhase.OpeningShop)
        {
            if (vendorShopOpener.IsRunning)
            {
                Status = vendorShopOpener.Status;
                return;
            }

            phase = NavigationPhase.Completed;
            Status = vendorShopOpener.ShopReady
                ? vendorShopOpener.Status
                : $"Direct vendor interaction did not open the shop: {vendorShopOpener.Status}";
            return;
        }

        var now = DateTime.UtcNow;
        if (now >= deadlineUtc)
        {
            Stop($"Vendor travel timed out while {PhaseDescription()}.");
            return;
        }

        if (phase == NavigationPhase.WaitingForTerritory)
        {
            if (clientState.TerritoryType != selectedProfile.TerritoryId)
                return;

            phase = NavigationPhase.WaitingForVendorObject;
            deadlineUtc = now.AddSeconds(90);
            Status = $"Arrived in {selectedProfile.LocationName}; locating {vendorName}...";
        }

        if (phase == NavigationPhase.WaitingForVendorObject)
        {
            TryBeginApproach(selectedProfile);
            return;
        }

        if (phase == NavigationPhase.MovingToVendor)
        {
            var vendor = FindVendor();
            var player = objectTable.LocalPlayer;
            if (vendor != null && player != null)
            {
                var distance = Vector3.Distance(player.Position, vendor.Position);

                // Stop pathing as soon as the NPC becomes visible. A vendor behind a
                // counter/stall is an interaction target, not a navmesh destination.
                if ((distance <= DirectInteractionRange || vendorShopOpener.IsNpcVisible(vendor)) &&
                    TryOpenShopDirectly(selectedProfile, vendor, distance))
                {
                    dependencies.RequestStopVnav();
                    phase = NavigationPhase.OpeningShop;
                    deadlineUtc = now.AddSeconds(30);
                    return;
                }

                if (distance <= ArrivalTolerance)
                {
                    dependencies.RequestStopVnav();
                    phase = NavigationPhase.Completed;
                    Status = $"Arrived near {vendorName}, but no enabled Poetics item was available to open a shop automatically.";
                    return;
                }
            }

            if (!dependencies.VnavOwnsMovement || !dependencies.VnavIsMoving)
            {
                Stop("VNAV stopped before the vendor became visible. Check the route and try again.");
            }
        }
    }

    public void Stop(string reason = "Vendor travel stopped by user.")
    {
        if (dependencies.VnavOwnsMovement)
            dependencies.RequestStopVnav();

        if (vendorShopOpener.IsRunning)
            vendorShopOpener.Stop(reason);

        phase = NavigationPhase.Idle;
        Status = reason;
        log.Information("Vendor travel stopped: {Reason}", reason);
    }

    private void TryBeginApproach(ExchangeProfile profile)
    {
        var vendor = FindVendor();
        if (vendor == null)
        {
            Status = $"Waiting for {vendorName} to appear in the nearby object list...";
            return;
        }

        var player = objectTable.LocalPlayer;
        if (player == null)
        {
            Status = "Waiting for the local player object...";
            return;
        }

        var distance = Vector3.Distance(player.Position, vendor.Position);
        if ((distance <= DirectInteractionRange || vendorShopOpener.IsNpcVisible(vendor)) &&
            TryOpenShopDirectly(profile, vendor, distance))
        {
            phase = NavigationPhase.OpeningShop;
            deadlineUtc = DateTime.UtcNow.AddSeconds(30);
            Status = vendorShopOpener.Status;
            return;
        }

        if (distance <= ArrivalTolerance)
        {
            phase = NavigationPhase.Completed;
            Status = $"Already beside {vendorName}, but the shop could not be opened: {vendorShopOpener.Status}";
            return;
        }

        if (!dependencies.VnavReady)
        {
            Status = "vnavmesh is not loaded. Waiting for its movement IPC...";
            return;
        }

        if (!dependencies.VnavNavmeshReady)
        {
            Status = "Waiting for the destination navmesh to finish loading...";
            return;
        }

        if (dependencies.VnavIsMoving)
        {
            Status = "Waiting for the current VNAV route to finish before starting the short vendor approach...";
            return;
        }

        if (!dependencies.TryVnavMoveCloseTo(vendor.Position, InteractionRange, out var message))
        {
            Status = $"Could not approach {vendorName}: {message}";
            phase = NavigationPhase.Idle;
            log.Warning("Could not start vendor approach to {VendorName}: {Reason}", vendorName, message);
            return;
        }

        phase = NavigationPhase.MovingToVendor;
        deadlineUtc = DateTime.UtcNow.AddSeconds(90);
        Status = $"VNAV is moving toward {vendorName} only until the NPC is visible (currently {distance:F1} yalms away).";
        log.Information("Started limited VNAV approach to {VendorName} at distance {Distance:F1} yalms.",
            vendorName, distance);
    }

    private bool TryOpenShopDirectly(ExchangeProfile profile, IGameObject vendor, float distance)
    {
        var entry = profile.Items.FirstOrDefault(x => x.Enabled && x.ItemId > 0);
        if (entry == null)
        {
            Status = $"No enabled gear is saved for {vendorName}; cannot choose an exchange page.";
            return false;
        }

        if (!vendorShopOpener.TryStart(profile, entry.ItemId, out var message))
        {
            Status = $"Direct interaction attempt for {vendorName} failed at {distance:F1} yalms: {message}";
            return false;
        }

        log.Information(
            "Direct vendor interaction started for {VendorName} at {Distance:F1} yalms; VNAV final approach skipped.",
            vendorName, distance);
        Status = message;
        return true;
    }

    private IGameObject? FindVendor()
    {
        foreach (var obj in objectTable)
        {
            if (obj == null || !obj.IsValid() || obj.ObjectKind != ObjectKind.EventNpc)
                continue;

            if (obj.BaseId == vendorBaseId || additionalVendorBaseIds.Contains(obj.BaseId))
                return obj;
        }

        return null;
    }

    private string PhaseDescription() => phase switch
    {
        NavigationPhase.WaitingForTerritory => "waiting for Lifestream to finish the territory transfer",
        NavigationPhase.WaitingForVendorObject => $"waiting for {vendorName} to appear",
        NavigationPhase.MovingToVendor => $"moving only until {vendorName} is visible",
        NavigationPhase.OpeningShop => $"opening {vendorName}'s Poetics exchange",
        _ => "processing the route"
    };
}
