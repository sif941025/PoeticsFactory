using System.Numerics;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin.Services;

namespace PoeticsFactory;

/// <summary>
/// Travels to a configured Poetics vendor. Lifestream handles territory transfer.
/// VNAV approaches a safe point on the player's side of the vendor, never the NPC's
/// position behind a counter. Direct interaction is attempted only inside game range.
/// </summary>
internal sealed class VendorNavigationController
{
    private enum NavigationPhase
    {
        Idle,
        WaitingForTeleportRequest,
        WaitingForTerritory,
        WaitingForVendorObject,
        MovingToVendor,
        OpeningShop,
        Completed
    }

    private const float DirectInteractionRange = 4.0f;
    // Keep the VNAV target on the customer side, with enough clearance for vendors
    // whose collision/hitbox extends behind the counter (notably Enna in Rhalgr's Reach).
    private const float ApproachPointOffset = 3.0f;
    private const float ApproachStopRange = 0.6f;
    private const int MaximumApproachAttempts = 5;
    private const int MaximumTeleportRequestAttempts = 8;
    private static readonly TimeSpan TeleportRequestRetryInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan TeleportRequestRetryWindow = TimeSpan.FromSeconds(60);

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
    private DateTime nextApproachRetryUtc = DateTime.MinValue;
    private DateTime nextVendorSearchDiagnosticUtc = DateTime.MinValue;
    private int approachAttempts;
    private float lastApproachStartDistance;
    private uint requestedItemId;
    private int teleportRequestAttempts;
    private DateTime nextTeleportRequestRetryUtc = DateTime.MinValue;

    // True only when the Lifestream IPC rejected a retryable teleport request and
    // the bounded retry window expired. The farming controller can safely defer the
    // remaining vendor route until the next Poetics threshold instead of staying paused.
    public bool LastFailureWasTeleportRequestRejected { get; private set; }

    public bool IsRunning => phase is NavigationPhase.WaitingForTeleportRequest
        or NavigationPhase.WaitingForTerritory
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

    public bool TryStart(ExchangeProfile profile, out string message) =>
        TryStart(profile, 0, out message);

    public bool TryStart(ExchangeProfile profile, uint itemId, out string message)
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
        requestedItemId = itemId;
        vendorBaseId = profile.NpcBaseId;
        additionalVendorBaseIds = profile.AdditionalNpcBaseIds?.ToArray() ?? [];
        vendorName = string.IsNullOrWhiteSpace(profile.NpcName) ? profile.Name : profile.NpcName;
        approachAttempts = 0;
        lastApproachStartDistance = float.MaxValue;
        nextApproachRetryUtc = DateTime.MinValue;
        nextVendorSearchDiagnosticUtc = DateTime.MinValue;
        teleportRequestAttempts = 0;
        nextTeleportRequestRetryUtc = DateTime.MinValue;
        LastFailureWasTeleportRequestRejected = false;

        if (clientState.TerritoryType == profile.TerritoryId)
        {
            phase = NavigationPhase.WaitingForVendorObject;
            deadlineUtc = DateTime.UtcNow.AddSeconds(90);
            Status = $"In {profile.LocationName}; locating {vendorName}...";
            message = Status;
            TryBeginApproach(profile);
            return true;
        }

        if (!TryRequestTeleport(profile, out message))
        {
            if (!IsRetryableTeleportRejection(message))
            {
                Status = message;
                return false;
            }

            teleportRequestAttempts = 1;
            phase = NavigationPhase.WaitingForTeleportRequest;
            deadlineUtc = DateTime.UtcNow.Add(TeleportRequestRetryWindow);
            nextTeleportRequestRetryUtc = DateTime.UtcNow.Add(TeleportRequestRetryInterval);
            Status = $"Lifestream did not accept the route to {profile.LocationName} yet ({teleportRequestAttempts}/{MaximumTeleportRequestAttempts}). Waiting 5 seconds before retrying. {message}";
            message = Status;
            log.Warning(
                "Lifestream rejected the first vendor teleport request for {VendorName}; the exchange workflow will wait and retry up to {MaximumAttempts} times instead of failing immediately. Reason: {Reason}",
                vendorName, MaximumTeleportRequestAttempts, message);
            return true;
        }

        teleportRequestAttempts = 1;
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

        if (phase == NavigationPhase.WaitingForTeleportRequest)
        {
            if (clientState.TerritoryType == selectedProfile.TerritoryId)
            {
                phase = NavigationPhase.WaitingForVendorObject;
                deadlineUtc = now.AddSeconds(90);
                Status = $"Arrived in {selectedProfile.LocationName}; locating {vendorName}...";
                return;
            }

            if (now >= deadlineUtc)
            {
                LastFailureWasTeleportRequestRejected = true;
                Stop($"Lifestream kept rejecting the teleport request to {selectedProfile.LocationName} after {teleportRequestAttempts} attempts. The remaining vendor purchases are deferred until the next Poetics exchange cycle.");
                return;
            }

            if (now < nextTeleportRequestRetryUtc)
            {
                var retrySeconds = Math.Max(1, (int)Math.Ceiling((nextTeleportRequestRetryUtc - now).TotalSeconds));
                Status = $"Waiting to retry Lifestream for {selectedProfile.LocationName} in {retrySeconds}s ({teleportRequestAttempts}/{MaximumTeleportRequestAttempts} attempts).";
                return;
            }

            if (teleportRequestAttempts >= MaximumTeleportRequestAttempts)
            {
                LastFailureWasTeleportRequestRejected = true;
                Stop($"Lifestream kept rejecting the teleport request to {selectedProfile.LocationName} after {teleportRequestAttempts} attempts. The remaining vendor purchases are deferred until the next Poetics exchange cycle.");
                return;
            }

            if (TryRequestTeleport(selectedProfile, out var retryMessage))
            {
                phase = NavigationPhase.WaitingForTerritory;
                deadlineUtc = now.AddMinutes(3);
                Status = $"Lifestream accepted the route to {selectedProfile.LocationName} after {teleportRequestAttempts + 1} attempts. Waiting for the destination territory...";
                log.Information(
                    "Lifestream accepted the deferred vendor route to {VendorName} after {Attempts} attempts.",
                    vendorName, teleportRequestAttempts + 1);
                return;
            }

            if (!IsRetryableTeleportRejection(retryMessage))
            {
                Stop($"Lifestream could not continue the route to {selectedProfile.LocationName}: {retryMessage}");
                return;
            }

            teleportRequestAttempts++;
            nextTeleportRequestRetryUtc = now.Add(TeleportRequestRetryInterval);
            Status = $"Lifestream is not ready to teleport to {selectedProfile.LocationName}; retry {teleportRequestAttempts}/{MaximumTeleportRequestAttempts} in 5 seconds. {retryMessage}";
            log.Warning(
                "Lifestream rejected vendor teleport request for {VendorName}, attempt {Attempt}/{MaximumAttempts}; will retry. Reason: {Reason}",
                vendorName, teleportRequestAttempts, MaximumTeleportRequestAttempts, retryMessage);
            return;
        }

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
            if (now >= nextApproachRetryUtc)
                TryBeginApproach(selectedProfile);
            return;
        }

        if (phase == NavigationPhase.MovingToVendor)
        {
            var vendor = FindVendor();
            var player = objectTable.LocalPlayer;
            if (vendor == null || player == null)
                return;

            var distance = Vector3.Distance(player.Position, vendor.Position);
            if (distance <= DirectInteractionRange)
            {
                if (!vendor.IsTargetable)
                {
                    dependencies.RequestStopVnav();
                    phase = NavigationPhase.WaitingForVendorObject;
                    nextApproachRetryUtc = now.AddSeconds(1);
                    Status = $"Within {distance:F1} yalms of {vendorName}; waiting for the vendor NPC to become interactable...";
                    return;
                }

                if (TryOpenShopDirectly(selectedProfile, distance))
                {
                    dependencies.RequestStopVnav();
                    phase = NavigationPhase.OpeningShop;
                    deadlineUtc = now.AddSeconds(30);
                    return;
                }

                Status = $"Within {distance:F1} yalms of {vendorName}, but direct interaction did not start: {vendorShopOpener.Status}";
                return;
            }

            if (!dependencies.VnavIsMoving)
            {
                if (approachAttempts < MaximumApproachAttempts)
                {
                    Status = $"VNAV stopped {distance:F1} yalms from {vendorName}; retrying the player-side approach ({approachAttempts + 1}/{MaximumApproachAttempts})...";
                    StartFrontSideApproach(vendor, player, distance);
                    return;
                }

                Stop($"VNAV could not reach an interaction point for {vendorName}. Last distance: {distance:F1} yalms; attempts: {approachAttempts}. The plugin refused to route behind the vendor counter.");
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
        requestedItemId = 0;
        Status = reason;
        log.Information("Vendor travel stopped: {Reason}", reason);
    }

    private void TryBeginApproach(ExchangeProfile profile)
    {
        var vendor = FindVendor();
        if (vendor == null)
        {
            Status = $"Waiting for {vendorName} to appear in the nearby object list...";
            if (DateTime.UtcNow >= nextVendorSearchDiagnosticUtc)
            {
                nextVendorSearchDiagnosticUtc = DateTime.UtcNow.AddSeconds(10);
                var playerPosition = objectTable.LocalPlayer?.Position ?? Vector3.Zero;
                var nearby = objectTable
                    .Where(obj => obj != null && obj.IsValid() && obj.ObjectKind == ObjectKind.EventNpc)
                    .Select(obj => new
                    {
                        Object = obj,
                        Distance = Vector3.Distance(obj.Position, playerPosition)
                    })
                    .OrderBy(x => x.Distance)
                    .Take(10)
                    .Select(x => $"{x.Object.Name} [BaseId {x.Object.BaseId}, {x.Distance:F1} yalms, targetable={x.Object.IsTargetable}]");
                log.Warning(
                    "Vendor {VendorName} is not in the object table in territory {TerritoryId}. Expected BaseIds: {BaseId}/{AdditionalBaseIds}. Nearby EventNpcs: {NearbyNpcs}",
                    vendorName, clientState.TerritoryType, vendorBaseId,
                    string.Join(",", additionalVendorBaseIds), string.Join(" | ", nearby));
            }
            nextApproachRetryUtc = DateTime.UtcNow.AddSeconds(1);
            return;
        }

        var player = objectTable.LocalPlayer;
        if (player == null)
        {
            Status = "Waiting for the local player object...";
            return;
        }

        var distance = Vector3.Distance(player.Position, vendor.Position);
        if (distance <= DirectInteractionRange && vendor.IsTargetable)
        {
            if (TryOpenShopDirectly(profile, distance))
            {
                phase = NavigationPhase.OpeningShop;
                deadlineUtc = DateTime.UtcNow.AddSeconds(30);
                Status = vendorShopOpener.Status;
                return;
            }

            Status = $"You are {distance:F1} yalms from {vendorName}, but direct interaction did not start: {vendorShopOpener.Status}";
            nextApproachRetryUtc = DateTime.UtcNow.AddSeconds(1);
            return;
        }

        if (distance <= DirectInteractionRange && !vendor.IsTargetable)
        {
            Status = $"You are within interaction range of {vendorName}; waiting for the NPC to become targetable...";
            nextApproachRetryUtc = DateTime.UtcNow.AddSeconds(1);
            return;
        }

        StartFrontSideApproach(vendor, player, distance);
    }

    private void StartFrontSideApproach(IGameObject vendor, IGameObject player, float distance)
    {
        if (!dependencies.VnavReady)
        {
            Status = "vnavmesh is not loaded. Waiting for its movement IPC...";
            phase = NavigationPhase.WaitingForVendorObject;
            nextApproachRetryUtc = DateTime.UtcNow.AddSeconds(1);
            return;
        }

        if (!dependencies.VnavNavmeshReady)
        {
            Status = "Waiting for the destination navmesh to finish loading...";
            phase = NavigationPhase.WaitingForVendorObject;
            nextApproachRetryUtc = DateTime.UtcNow.AddSeconds(1);
            return;
        }

        if (dependencies.VnavIsMoving)
        {
            Status = "Waiting for the current VNAV route to finish before starting the vendor approach...";
            phase = NavigationPhase.WaitingForVendorObject;
            nextApproachRetryUtc = DateTime.UtcNow.AddSeconds(1);
            return;
        }

        // Put the destination on the side of the NPC facing the player. This aims for
        // the open customer walkway in front of a counter/stall, not the NPC's collision
        // position behind the counter. Recompute from the player's current position if
        // an additional short approach is needed.
        var fromVendorToPlayer = new Vector3(
            player.Position.X - vendor.Position.X,
            0,
            player.Position.Z - vendor.Position.Z);

        if (fromVendorToPlayer.LengthSquared() < 0.01f)
        {
            Status = $"Player and {vendorName} positions overlap; waiting for a safe front-side approach vector.";
            phase = NavigationPhase.WaitingForVendorObject;
            nextApproachRetryUtc = DateTime.UtcNow.AddSeconds(1);
            return;
        }

        var direction = Vector3.Normalize(fromVendorToPlayer);
        var approachPoint = new Vector3(
            vendor.Position.X + direction.X * ApproachPointOffset,
            vendor.Position.Y,
            vendor.Position.Z + direction.Z * ApproachPointOffset);

        approachAttempts++;
        lastApproachStartDistance = distance;
        if (!dependencies.TryVnavMoveCloseTo(approachPoint, ApproachStopRange, out var message))
        {
            if (approachAttempts >= MaximumApproachAttempts)
            {
                Status = $"Could not start the front-side approach for {vendorName} after {approachAttempts} attempts: {message}";
                phase = NavigationPhase.Idle;
                log.Warning("Could not start front-side vendor approach to {VendorName} after {AttemptCount} attempts: {Reason}",
                    vendorName, approachAttempts, message);
                return;
            }

            Status = $"VNAV rejected the front-side approach for {vendorName} ({approachAttempts}/{MaximumApproachAttempts}); retrying: {message}";
            phase = NavigationPhase.WaitingForVendorObject;
            nextApproachRetryUtc = DateTime.UtcNow.AddSeconds(1.5);
            log.Warning("VNAV rejected front-side vendor approach to {VendorName} on attempt {Attempt}/{MaximumAttempts}: {Reason}",
                vendorName, approachAttempts, MaximumApproachAttempts, message);
            return;
        }
        phase = NavigationPhase.MovingToVendor;
        deadlineUtc = DateTime.UtcNow.AddSeconds(60);
        Status = $"Moving to the player-side interaction point for {vendorName} ({distance:F1} yalms away). VNAV will stop before the counter.";
        log.Information(
            "Started front-side approach for {VendorName}: player-to-NPC {Distance:F1} yalms, approach point ({X:F2}, {Y:F2}, {Z:F2}), attempt {Attempt}.",
            vendorName, distance, approachPoint.X, approachPoint.Y, approachPoint.Z, approachAttempts);
    }

    private bool TryOpenShopDirectly(ExchangeProfile profile, float distance)
    {
        string message;
        var started = requestedItemId > 0
            ? vendorShopOpener.TryStart(profile, requestedItemId, out message)
            : vendorShopOpener.TryStartForProfile(profile, out message);
        if (!started)
        {
            Status = $"At {distance:F1} yalms from {vendorName}, but direct interaction failed: {message}";
            return false;
        }

        log.Information("Direct vendor interaction started for {VendorName} at {Distance:F1} yalms.",
            vendorName, distance);
        Status = message;
        return true;
    }

    private IGameObject? FindVendor()
    {
        var playerPosition = objectTable.LocalPlayer?.Position ?? Vector3.Zero;
        var eventNpcs = objectTable
            .Where(obj => obj != null && obj.IsValid() && obj.ObjectKind == ObjectKind.EventNpc)
            .ToArray();

        // Prefer stable game-data IDs. Enna has appeared under more than one Base ID
        // across client data variants; if neither configured ID is present, fall back
        // to the exact built-in NPC name rather than remaining idle at the aetheryte.
        var idMatch = eventNpcs
            .Where(obj => obj.BaseId == vendorBaseId || additionalVendorBaseIds.Contains(obj.BaseId))
            .OrderBy(obj => Vector3.DistanceSquared(obj.Position, playerPosition))
            .FirstOrDefault();
        if (idMatch != null)
            return idMatch;

        var nameMatch = eventNpcs
            .Where(obj => string.Equals(obj.Name.ToString(), vendorName, StringComparison.OrdinalIgnoreCase))
            .OrderBy(obj => Vector3.DistanceSquared(obj.Position, playerPosition))
            .FirstOrDefault();

        if (nameMatch != null && DateTime.UtcNow >= nextVendorSearchDiagnosticUtc)
        {
            nextVendorSearchDiagnosticUtc = DateTime.UtcNow.AddSeconds(10);
            log.Warning(
                "Vendor {VendorName} was not found by configured Base IDs {BaseId}/{AdditionalBaseIds} in territory {TerritoryId}; recovered the NPC by exact name. Actual BaseId={ActualBaseId}, distance={Distance:F1} yalms.",
                vendorName, vendorBaseId, string.Join(",", additionalVendorBaseIds),
                clientState.TerritoryType, nameMatch.BaseId,
                Vector3.Distance(nameMatch.Position, playerPosition));
        }

        return nameMatch;
    }

    private bool TryRequestTeleport(ExchangeProfile profile, out string message)
    {
        if (profile.MapId > 0)
        {
            return travelService.TryTeleportToNearestAetheryteFromMapCoordinates(
                profile.TerritoryId, profile.MapId, profile.MapX, profile.MapY, out message);
        }

        if (profile.NpcPositionX != 0 || profile.NpcPositionY != 0 || profile.NpcPositionZ != 0)
        {
            return travelService.TryTeleportToNearestAetheryte(
                profile.TerritoryId, profile.NpcPosition, out message);
        }

        message = "This vendor has no saved position.";
        return false;
    }

    private static bool IsRetryableTeleportRejection(string message) =>
        message.StartsWith("Lifestream rejected the teleport request", StringComparison.OrdinalIgnoreCase) ||
        message.StartsWith("Lifestream is busy", StringComparison.OrdinalIgnoreCase);

    private string PhaseDescription() => phase switch
    {
        NavigationPhase.WaitingForTeleportRequest => $"waiting to retry Lifestream teleport for {vendorName}",
        NavigationPhase.WaitingForTerritory => "waiting for Lifestream to finish the territory transfer",
        NavigationPhase.WaitingForVendorObject => $"waiting for {vendorName} to appear",
        NavigationPhase.MovingToVendor => $"moving to the player-side interaction point for {vendorName}",
        NavigationPhase.OpeningShop => $"opening {vendorName}'s Poetics exchange",
        _ => "processing the route"
    };
}
