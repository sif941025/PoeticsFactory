using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Dalamud.Utility;
using Lumina.Excel.Sheets;

namespace PoeticsFactory;

/// <summary>
/// Mirrors AutoDuty's supported Leveling duty territory list, but deliberately
/// evaluates the duty's minimum job level independently of its minimum item level.
/// This lets the plugin identify the next level-eligible duty that gear must satisfy.
/// </summary>
internal sealed class LevelingDutyRequirementCatalog
{
    // TerritoryType IDs used by AutoDuty's current LevelingHelper.LevelingDuties list.
    private static readonly HashSet<uint> AutoDutyCommonLevelingTerritoryIds =
    [
        1036, 1037, 1039, 1041, 1303, 1042, 1330, 1331,
        1367, 1144, 1145, 837, 821, 823, 836, 822,
        952, 969, 970, 974, 978, 1167, 1193, 1194, 1198, 1208
    ];

    private static readonly uint[] PortaDecumanaPathTerritoryIds = [1048];
    private static readonly uint[] AlternativeLevel50To61TerritoryIds =
        [1043, 1366, 1064, 1065, 1066, 1109, 1142];

    private readonly IDataManager dataManager;
    private readonly IDalamudPluginInterface pluginInterface;
    private IReadOnlyList<LevelingDutyRequirement> portaPathDuties = [];
    private IReadOnlyList<LevelingDutyRequirement> alternativePathDuties = [];
    private bool portaPathLoaded;
    private bool alternativePathLoaded;
    private bool cachedUsePortaPath;
    private DateTime nextPathDetectionUtc = DateTime.MinValue;

    public LevelingDutyRequirementCatalog(IDataManager dataManager, IDalamudPluginInterface pluginInterface)
    {
        this.dataManager = dataManager;
        this.pluginInterface = pluginInterface;
    }

    /// <summary>
    /// Keep the level 50-61 branch aligned with AutoDuty's LevelingHelper:
    /// use Porta Decumana when SkipCutscene is loaded or Skippy currently
    /// enables the MSQ Roulette skip category; otherwise use Castrum and the
    /// level 51-61 leveling dungeons.
    /// </summary>
    private bool ShouldUsePortaDecumanaPath()
    {
        var now = DateTime.UtcNow;
        if (now < nextPathDetectionUtc)
            return cachedUsePortaPath;

        nextPathDetectionUtc = now.AddSeconds(10);
        var skipCutsceneLoaded = pluginInterface.InstalledPlugins.Any(plugin =>
            plugin.IsLoaded &&
            (string.Equals(plugin.InternalName, "SkipCutscene", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(plugin.Name, "SkipCutscene", StringComparison.OrdinalIgnoreCase)));

        if (skipCutsceneLoaded)
        {
            cachedUsePortaPath = true;
            return true;
        }

        try
        {
            var isSkippyEnabled = pluginInterface.GetIpcSubscriber<bool>("Skippy.IsEnabled");
            var getSkippyConfig = pluginInterface.GetIpcSubscriber<Dictionary<string, bool>>("Skippy.GetConfig");
            cachedUsePortaPath = isSkippyEnabled.HasFunction &&
                                 getSkippyConfig.HasFunction &&
                                 isSkippyEnabled.InvokeFunc() &&
                                 getSkippyConfig.InvokeFunc().TryGetValue("SkipMSQRoulette", out var skipMsqRoulette) &&
                                 skipMsqRoulette;
        }
        catch
        {
            // The public Skippy IPC may not be available on older plugin builds.
            // Fall back to AutoDuty's non-Porta leveling route rather than assuming
            // that cutscene skipping is active.
            cachedUsePortaPath = false;
        }

        return cachedUsePortaPath;
    }

    public LevelingDutyRequirement? FindHighestLevelEligibleDuty(int characterLevel)
    {
        if (characterLevel < 15 || characterLevel >= 100)
            return null;

        var usePortaPath = ShouldUsePortaDecumanaPath();
        EnsureLoaded(usePortaPath);
        var duties = usePortaPath ? portaPathDuties : alternativePathDuties;

        return duties
            .Where(duty => duty.RequiredJobLevel <= characterLevel && duty.RequiredItemLevel > 0)
            .OrderBy(duty => duty.RequiredJobLevel)
            .ThenBy(duty => duty.RequiredItemLevel)
            .LastOrDefault();
    }

    private void EnsureLoaded(bool usePortaPath)
    {
        if ((usePortaPath && portaPathLoaded) || (!usePortaPath && alternativePathLoaded))
            return;

        var allowedTerritoryIds = AutoDutyCommonLevelingTerritoryIds.ToHashSet();
        foreach (var territoryId in usePortaPath
                     ? PortaDecumanaPathTerritoryIds
                     : AlternativeLevel50To61TerritoryIds)
            allowedTerritoryIds.Add(territoryId);

        var rows = new List<LevelingDutyRequirement>();
        foreach (var row in dataManager.GetExcelSheet<ContentFinderCondition>())
        {
            if (row.TerritoryType.ValueNullable == null)
                continue;

            var territoryId = row.TerritoryType.Value.RowId;
            if (!allowedTerritoryIds.Contains(territoryId))
                continue;

            var name = row.Name.ToDalamudString().TextValue;
            if (string.IsNullOrWhiteSpace(name))
                name = $"Territory {territoryId}";

            rows.Add(new LevelingDutyRequirement(
                territoryId,
                row.RowId,
                name,
                row.ClassJobLevelRequired,
                (int)row.ItemLevelRequired));
        }

        var loadedDuties = rows
            .GroupBy(duty => duty.TerritoryTypeId)
            .Select(group => group
                .OrderBy(duty => duty.RequiredJobLevel)
                .ThenBy(duty => duty.RequiredItemLevel)
                .First())
            .ToArray();

        if (usePortaPath)
        {
            portaPathDuties = loadedDuties;
            portaPathLoaded = true;
        }
        else
        {
            alternativePathDuties = loadedDuties;
            alternativePathLoaded = true;
        }
    }
}

internal sealed record LevelingDutyRequirement(
    uint TerritoryTypeId,
    uint ContentFinderConditionId,
    string Name,
    int RequiredJobLevel,
    int RequiredItemLevel);
