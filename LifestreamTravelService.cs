using System.Numerics;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using Dalamud.Plugin.Services;
using Dalamud.Utility;
using Lumina.Excel;
using Lumina.Excel.Sheets;

namespace PoeticsFactory;

/// <summary>
/// Selects the nearest aetheryte to a recorded vendor position and asks Lifestream to teleport there.
/// </summary>
internal sealed class LifestreamTravelService
{
    private readonly IDalamudPluginInterface pluginInterface;
    private readonly IDataManager dataManager;
    private readonly IPluginLog log;
    private ICallGateSubscriber<uint, byte, bool>? teleport;
    private ICallGateSubscriber<bool>? isBusy;
    private List<AetheryteLocation> aetherytes = [];
    private bool loaded;

    public LifestreamTravelService(IDalamudPluginInterface pluginInterface, IDataManager dataManager, IPluginLog log)
    {
        this.pluginInterface = pluginInterface;
        this.dataManager = dataManager;
        this.log = log;
    }

    public bool IsLifestreamAvailable
    {
        get
        {
            try
            {
                teleport ??= pluginInterface.GetIpcSubscriber<uint, byte, bool>("Lifestream.Teleport");
                return teleport.HasFunction;
            }
            catch
            {
                return false;
            }
        }
    }

    public bool TryFindNearestAetheryte(uint territoryId, Vector3 destination, out uint aetheryteId, out string name, out float distance, out string message)
    {
        aetheryteId = 0;
        name = string.Empty;
        distance = float.MaxValue;
        message = string.Empty;
        EnsureLoaded();

        var nearest = aetherytes
            .Where(x => x.TerritoryId == territoryId)
            .Select(x => (Location: x, Distance: Vector2.Distance(
                new Vector2(x.Position.X, x.Position.Z),
                new Vector2(destination.X, destination.Z))))
            .OrderBy(x => x.Distance)
            .FirstOrDefault();

        if (nearest.Location == null)
        {
            message = $"No aetheryte with a known position was found in territory {territoryId}.";
            return false;
        }

        aetheryteId = nearest.Location.Id;
        name = nearest.Location.Name;
        distance = nearest.Distance;
        return true;
    }

    public bool TryFindNearestAetheryteFromMapCoordinates(
        uint territoryId,
        uint mapId,
        float mapX,
        float mapY,
        out uint aetheryteId,
        out string name,
        out float distance,
        out string message)
    {
        if (!TryResolveMapCoordinates(mapId, mapX, mapY, out var destination, out message))
        {
            aetheryteId = 0;
            name = string.Empty;
            distance = 0;
            return false;
        }

        return TryFindNearestAetheryte(
            territoryId, destination, out aetheryteId, out name, out distance, out message);
    }

    public bool TryTeleportToNearestAetheryte(uint territoryId, Vector3 destination, out string message)
    {
        message = string.Empty;
        if (!TryFindNearestAetheryte(territoryId, destination, out var id, out var name, out var distance, out message))
            return false;

        return RequestTeleport(territoryId, id, name, distance, out message);
    }

    public bool TryTeleportToNearestAetheryteFromMapCoordinates(
        uint territoryId,
        uint mapId,
        float mapX,
        float mapY,
        out string message)
    {
        message = string.Empty;
        if (!TryFindNearestAetheryteFromMapCoordinates(
                territoryId, mapId, mapX, mapY, out var id, out var name, out var distance, out message))
            return false;

        return RequestTeleport(territoryId, id, name, distance, out message);
    }

    private bool RequestTeleport(uint territoryId, uint id, string name, float distance, out string message)
    {
        message = string.Empty;
        try
        {
            teleport ??= pluginInterface.GetIpcSubscriber<uint, byte, bool>("Lifestream.Teleport");
            if (!teleport.HasFunction)
            {
                message = "Lifestream is not loaded or its Teleport IPC is unavailable.";
                return false;
            }

            // Lifestream exposes IsBusy separately from Teleport. Avoid sending a
            // request while it is already processing another route; the caller can
            // wait and retry instead of treating this as a permanent workflow failure.
            isBusy ??= pluginInterface.GetIpcSubscriber<bool>("Lifestream.IsBusy");
            if (isBusy.HasFunction && isBusy.InvokeFunc())
            {
                message = "Lifestream is busy with another travel task.";
                return false;
            }

            if (!teleport.InvokeFunc(id, 0))
            {
                message = $"Lifestream rejected the teleport request to {name}.";
                return false;
            }

            message = $"Lifestream accepted teleport to nearest aetheryte: {name} ({distance:F1} yalms from the vendor).";
            log.Information("Requested Lifestream teleport to nearest aetheryte {Name} ({Id}) for vendor territory {TerritoryId}; distance {Distance:F1}.",
                name, id, territoryId, distance);
            return true;
        }
        catch (Exception ex)
        {
            message = "Lifestream teleport IPC failed. Confirm that Lifestream is installed and loaded.";
            log.Warning(ex, "Could not request Lifestream teleport to aetheryte {AetheryteId}.", id);
            return false;
        }
    }

    private bool TryResolveMapCoordinates(uint mapId, float mapX, float mapY, out Vector3 position, out string message)
    {
        position = default;
        message = string.Empty;
        var map = dataManager.GetExcelSheet<Map>().FirstOrDefault(x => x.RowId == mapId);
        if (map.RowId == 0 || map.SizeFactor == 0)
        {
            message = $"Map data {mapId} is unavailable; cannot resolve the built-in vendor location.";
            return false;
        }

        // Reverse the same Map sheet transform used by Dalamud's MapLinkPayload.
        // Public preset coordinates rounded to one decimal need the standard +0.05
        // correction. Precise anchors (such as Auriana's world position supplied by
        // the user) retain their fractional coordinate and must not receive that offset.
        var scale = Convert.ToSingle(map.SizeFactor) / 100f;
        var x = MapCoordinateToWorld(mapX + DisplayRoundingCorrection(mapX), scale, Convert.ToSingle(map.OffsetX));
        var z = MapCoordinateToWorld(mapY + DisplayRoundingCorrection(mapY), scale, Convert.ToSingle(map.OffsetY));
        position = new Vector3(x, 0, z);
        return true;
    }

    private static float DisplayRoundingCorrection(float coordinate) =>
        MathF.Abs((coordinate * 10f) - MathF.Round(coordinate * 10f)) < 0.0001f ? 0.05f : 0f;

    private static float MapCoordinateToWorld(float coordinate, float scale, float offset)
    {
        var world = (((coordinate - 1f) * scale / 41f * 2048f) - 1024f) / scale;
        return world - offset;
    }

    private void EnsureLoaded()
    {
        if (loaded)
            return;

        // Aetheryte.Level does not provide a reliable world-position source across current
        // Lumina sheet schemas. Use the game's MapMarker sheet instead: DataType 3/4 rows
        // are keyed to Aetheryte row IDs and contain the exact aetheryte marker coordinates.
        // This is the same data path used by Aetheric Flow (Dalamud API 15).
        var markerPositions = new Dictionary<uint, (float X, float Y)>();
        foreach (var marker in dataManager.GetSubrowExcelSheet<MapMarker>().SelectMany(subrows => subrows))
        {
            if (marker.DataType is 3 or 4)
                markerPositions.TryAdd(marker.DataKey.RowId, (marker.X, marker.Y));
        }

        var rows = new List<AetheryteLocation>();
        var territory963Candidates = 0;
        var territory963Added = 0;

        foreach (var row in dataManager.GetExcelSheet<Aetheryte>())
        {
            if (!row.IsAetheryte || row.Invisible || row.Territory.RowId == 0)
                continue;

            if (row.Territory.RowId == 963)
                territory963Candidates++;

            if (!markerPositions.TryGetValue(row.RowId, out var marker))
                continue;

            var map = row.Map.ValueNullable;
            if (map == null || map.Value.SizeFactor == 0)
                continue;

            var sizeFactor = Convert.ToSingle(map.Value.SizeFactor);
            var mapX = MarkerToMapCoordinate(marker.X, sizeFactor);
            var mapY = MarkerToMapCoordinate(marker.Y, sizeFactor);
            var scale = sizeFactor / 100f;

            // Convert exact MapMarker coordinates back to world space. This allows the
            // existing 3D nearest-position selector to work for both built-in map positions
            // and manually recorded custom vendor world positions.
            var worldX = MapCoordinateToWorld(mapX, scale, Convert.ToSingle(map.Value.OffsetX));
            var worldZ = MapCoordinateToWorld(mapY, scale, Convert.ToSingle(map.Value.OffsetY));
            var name = row.PlaceName.ValueNullable?.Name.ExtractText() ?? $"Aetheryte {row.RowId}";

            rows.Add(new AetheryteLocation(
                row.RowId, row.Territory.RowId, name, new Vector3(worldX, 0, worldZ)));

            if (row.Territory.RowId == 963)
                territory963Added++;
        }

        aetherytes = rows;
        loaded = true;

        log.Information(
            "Loaded {Count} teleportable aetheryte positions from MapMarker data. Territory 963: {CandidateCount} candidates, {ResolvedCount} with known positions.",
            rows.Count, territory963Candidates, territory963Added);
    }

    private static float MarkerToMapCoordinate(float marker, float sizeFactor) =>
        (marker * 41f / 2048f / sizeFactor * 100f) + 1f;

    private sealed record AetheryteLocation(uint Id, uint TerritoryId, string Name, Vector3 Position);
}
