using System.Numerics;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using Dalamud.Plugin.Services;
using Dalamud.Utility;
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

    public bool TryTeleportToNearestAetheryte(uint territoryId, Vector3 destination, out string message)
    {
        message = string.Empty;
        if (!TryFindNearestAetheryte(territoryId, destination, out var id, out var name, out var distance, out message))
            return false;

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
        try
        {
            foreach (var levelRef in row.Level)
            {
                var level = levelRef.GetType().GetProperty("ValueNullable")?.GetValue(levelRef);
                if (level == null)
                    continue;

                var type = level.GetType();
                var x = type.GetProperty("X")?.GetValue(level);
                var y = type.GetProperty("Y")?.GetValue(level);
                var z = type.GetProperty("Z")?.GetValue(level);
                if (x == null || y == null || z == null)
                    continue;

                return new Vector3(Convert.ToSingle(x), Convert.ToSingle(y), Convert.ToSingle(z));
            }
        }
        catch
        {
            // A missing level position only excludes this aetheryte from nearest-position selection.
        }

        return null;
    }

    private sealed record AetheryteLocation(uint Id, uint TerritoryId, string Name, Vector3 Position);
}
