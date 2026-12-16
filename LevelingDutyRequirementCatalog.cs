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
    private static readonly HashSet<uint> AutoDutyLevelingTerritoryIds =
    [
        1036, 1037, 1039, 1041, 1303, 1042, 1330, 1331,
        1367, 1144, 1145, 837, 821, 823, 836, 822,
        952, 969, 970, 974, 978, 1167, 1193, 1194, 1198, 1208,
        // Level 50-61 alternatives used by AutoDuty when its Porta Decumana
        // skip-cutscene path is not available. The gear gate uses the highest
        // level-eligible supported duty regardless of which path AutoDuty picks.
        1048, 1043, 1366, 1064, 1065, 1066, 1109, 1142
    ];

    private readonly IDataManager dataManager;
    private IReadOnlyList<LevelingDutyRequirement> duties = [];
    private bool loaded;

    public LevelingDutyRequirementCatalog(IDataManager dataManager)
    {
        this.dataManager = dataManager;
    }

    public LevelingDutyRequirement? FindHighestLevelEligibleDuty(int characterLevel)
    {
        EnsureLoaded();

        if (characterLevel < 15 || characterLevel >= 100)
            return null;

        return duties
            .Where(duty => duty.RequiredJobLevel <= characterLevel && duty.RequiredItemLevel > 0)
            .OrderBy(duty => duty.RequiredJobLevel)
            .ThenBy(duty => duty.RequiredItemLevel)
            .LastOrDefault();
    }

    private void EnsureLoaded()
    {
        if (loaded)
            return;

        var rows = new List<LevelingDutyRequirement>();
        foreach (var row in dataManager.GetExcelSheet<ContentFinderCondition>())
        {
            if (row.TerritoryType.ValueNullable == null)
                continue;

            var territoryId = row.TerritoryType.Value.RowId;
            if (!AutoDutyLevelingTerritoryIds.Contains(territoryId))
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

        duties = rows
            .GroupBy(duty => duty.TerritoryTypeId)
            .Select(group => group
                .OrderBy(duty => duty.RequiredJobLevel)
                .ThenBy(duty => duty.RequiredItemLevel)
                .First())
            .ToArray();

        loaded = true;
    }
}

internal sealed record LevelingDutyRequirement(
    uint TerritoryTypeId,
    uint ContentFinderConditionId,
    string Name,
    int RequiredJobLevel,
    int RequiredItemLevel);
