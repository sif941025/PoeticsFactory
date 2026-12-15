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
        // Public vendor coordinates are shown to one decimal place, so add the
        // standard +0.05 correction before converting back to game world coordinates.
        var scale = Convert.ToSingle(map.SizeFactor) / 100f;
        var x = MapCoordinateToWorld(mapX + 0.05f, scale, Convert.ToSingle(map.OffsetX));
        var z = MapCoordinateToWorld(mapY + 0.05f, scale, Convert.ToSingle(map.OffsetY));
        position = new Vector3(x, 0, z);
        return true;
    }

    private static float MapCoordinateToWorld(float coordinate, float scale, float offset)
    {
        var world = (((coordinate - 1f) * scale / 41f * 2048f) - 1024f) / scale;
        return world - offset;
    }

    private void EnsureLoaded()
    {
        if (loaded)
            return;

        var rows = new List<AetheryteLocation>();
        foreach (var row in dataManager.GetExcelSheet<Aetheryte>())
        {
            if (!row.IsAetheryte || row.Territory.RowId == 0)
                continue;

            var position = ReadLevelPosition(row);
            if (position == null)
                continue;

            var name = row.PlaceName.ValueNullable?.Name.ExtractText() ?? $"Aetheryte {row.RowId}";
            rows.Add(new AetheryteLocation(row.RowId, row.Territory.RowId, name, position.Value));
        }

        aetherytes = rows;
        loaded = true;
        log.Information("Loaded {Count} aetherytes with world positions for nearest-vendor travel.", rows.Count);
    }

    private static Vector3? ReadLevelPosition(Aetheryte row)
    {
        foreach (var levelRef in row.Level)
        {
            try
            {
                // Aetheryte.Level is exposed as a non-generic RowRef by current Lumina.
                // Its data is accessed through GetValueOrDefault<T>/TryGetValue<T>, not
                // through the generic RowRef<T>.ValueNullable property. The old reflection
                // path silently returned null for every untyped reference and discarded
                // otherwise valid aetherytes such as Radz-at-Han (territory 963).
                var reference = (RowRef)levelRef;
                if (!reference.TryGetValue<Level>(out var level))
                    continue;

                return new Vector3(
                    Convert.ToSingle(level.X),
                    Convert.ToSingle(level.Y),
                    Convert.ToSingle(level.Z));
            }
            catch
            {
                // A missing or incompatible level reference only excludes this candidate.
            }
        }

        return null;
    }

    private sealed record AetheryteLocation(uint Id, uint TerritoryId, string Name, Vector3 Position);
}
