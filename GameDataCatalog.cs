using Dalamud.Game;
using Dalamud.Plugin.Services;
using Dalamud.Utility;
using Lumina.Excel.Sheets;

namespace PoeticsFactory;

internal sealed class GameDataCatalog
{
    private static readonly HashSet<uint> CombatJobIds =
    [
        // Blue Mage (36) is a limited job and is intentionally excluded from the standard gear planner.
        19, 20, 21, 22, 23, 24, 25, 27, 28, 30, 31, 32, 33, 34, 35, 37, 38, 39, 40, 41, 42
    ];

    private static readonly string[] SlotProperties =
    [
        "MainHand", "OffHand", "Head", "Body", "Gloves", "Legs", "Feet",
        "Ears", "Neck", "Wrists", "FingerL", "FingerR"
    ];

    private readonly IDataManager dataManager;
    private readonly IPluginLog log;
    private List<GameItemRecord> items = [];
    private List<GameJobOption> jobs = [];
    private ClientLanguage loadedLanguage = (ClientLanguage)(-1);
    private bool loaded;

    public GameDataCatalog(IDataManager dataManager, IPluginLog log)
    {
        this.dataManager = dataManager;
        this.log = log;
    }

    public IReadOnlyList<GameJobOption> Jobs
    {
        get
        {
            EnsureLoaded();
            return jobs;
        }
    }

    public string LanguageCode => dataManager.Language.ToString();

    public void Refresh()
    {
        loaded = false;
        EnsureLoaded(force: true);
    }

    public GameItemRecord? FindItem(uint itemId)
    {
        EnsureLoaded();
        return items.FirstOrDefault(x => x.ItemId == itemId);
    }

    /// <summary>
    /// Returns a representative augmented Poetics item for a vendor level. This is used
    /// only to open the vendor's menu when the user has not saved an enabled purchase item
    /// for that level; it is never inserted into the purchase plan.
    /// </summary>
    public GameItemRecord? FindRepresentativePoeticsGear(int equipLevel)
    {
        EnsureLoaded();
        var candidates = items
            .Where(x => x.EquipLevel == equipLevel && PoeticsVendorCatalog.IsSupportedPoeticsGear(x))
            .ToArray();

        return candidates
            .Where(x => x.Slots.Contains("Body"))
            .OrderBy(x => x.ItemId)
            .FirstOrDefault()
            ?? candidates.OrderBy(x => x.ItemId).FirstOrDefault();
    }

    /// <summary>
    /// Returns every game-data item compatible with an equipment level and combat job.
    /// Unlike the interactive item search, the leveling planner must not truncate its
    /// candidate set to the UI's 100-row display limit.
    /// </summary>
    public IReadOnlyList<GameItemRecord> SearchAllEquipmentItems(
        int equipmentLevel,
        string jobAbbreviation)
    {
        EnsureLoaded();
        return items
            .Where(item =>
                (equipmentLevel <= 0 || item.EquipLevel == equipmentLevel) &&
                (string.IsNullOrEmpty(jobAbbreviation) || item.AllJobs || item.JobAbbreviations.Contains(jobAbbreviation)))
            .OrderByDescending(item => item.IsPoeticsSeries)
            .ThenByDescending(item => item.ItemLevel)
            .ThenBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
    }

    public IReadOnlyList<GameItemRecord> SearchItems(
        string query,
        int equipmentLevel = 0,
        string jobAbbreviation = "",
        string slot = "",
        int limit = 20)
    {
        EnsureLoaded();
        var normalized = (query ?? string.Empty).Trim();
        if (normalized.Length == 0 && equipmentLevel == 0 && string.IsNullOrEmpty(slot))
            return [];

        var results = items.Where(item =>
            (equipmentLevel <= 0 || item.EquipLevel == equipmentLevel) &&
            (string.IsNullOrEmpty(slot) ||
             (string.Equals(slot, "Weapons", StringComparison.Ordinal)
                 ? item.Slots.Any(x => x is "MainHand" or "OffHand")
                 : item.Slots.Contains(slot))) &&
            (string.IsNullOrEmpty(jobAbbreviation) || item.AllJobs || item.JobAbbreviations.Contains(jobAbbreviation)) &&
            (normalized.Length == 0 || item.Name.Contains(normalized, StringComparison.CurrentCultureIgnoreCase)))
            .OrderByDescending(item => item.IsPoeticsSeries)
            // Group identical item levels together, highest item level first.
            .ThenByDescending(item => item.ItemLevel)
            .ThenBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
            .Take(Math.Clamp(limit, 1, 100))
            .ToArray();

        return results;
    }

    private void EnsureLoaded(bool force = false)
    {
        if (!force && loaded && loadedLanguage == dataManager.Language)
            return;

        var nextItems = new List<GameItemRecord>();
        var nextJobs = new List<GameJobOption>();

        try
        {
            foreach (var row in dataManager.GetExcelSheet<Item>())
            {
                var id = row.RowId;
                if (id == 0)
                    continue;

                var name = ItemUtil.GetItemName(id, false, dataManager.Language).ToString().Trim();
                if (string.IsNullOrWhiteSpace(name))
                    continue;

                var itemType = row.GetType();
                var level = Convert.ToInt32(itemType.GetProperty("LevelEquip")?.GetValue(row) ?? 0);
                var itemLevel = ReadReferenceRowId(itemType.GetProperty("LevelItem")?.GetValue(row));
                var slotRow = ResolveExcelReference(itemType.GetProperty("EquipSlotCategory")?.GetValue(row));
                var slots = ReadEnabledFlags(slotRow, SlotProperties);

                var jobRow = ResolveExcelReference(itemType.GetProperty("ClassJobCategory")?.GetValue(row));
                var jobFlags = jobRow == null
                    ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                    : ReadEnabledFlagNames(jobRow);

                var seriesRow = ResolveExcelReference(itemType.GetProperty("ItemSeries")?.GetValue(row));
                var seriesName = ReadTextProperty(seriesRow, "Name");
                // Stable Item IDs identify the augmented Poetics sets regardless of client language.
                // Do not classify unaugmented legacy pieces as direct Poetics shop offers.
                var isPoeticsSeries = PoeticsGearItemCatalog.Contains(id);

                nextItems.Add(new GameItemRecord(
                    id,
                    name,
                    level,
                    itemLevel,
                    slots,
                    jobFlags,
                    jobFlags.Contains("All"),
                    seriesName,
                    isPoeticsSeries));
            }

            foreach (var row in dataManager.GetExcelSheet<ClassJob>())
            {
                if (!CombatJobIds.Contains(row.RowId))
                    continue;

                var abbreviation = ReadTextProperty(row, "Abbreviation");
                var name = ReadTextProperty(row, "Name");
                if (string.IsNullOrWhiteSpace(abbreviation))
                    continue;

                nextJobs.Add(new GameJobOption(row.RowId, abbreviation, string.IsNullOrWhiteSpace(name) ? abbreviation : name));
            }

            items = nextItems;
            jobs = nextJobs.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            loadedLanguage = dataManager.Language;
            loaded = true;
            log.Information(
                "Loaded {ItemCount} localized item rows and {JobCount} combat jobs from the game data ({Language}).",
                items.Count, jobs.Count, loadedLanguage);
        }
        catch (Exception ex)
        {
            loaded = false;
            log.Error(ex, "Could not load localized item and job data from the game sheets.");
            throw;
        }
    }

    private static int ReadReferenceRowId(object? reference)
    {
        if (reference == null)
            return 0;

        var rowId = reference.GetType().GetProperty("RowId")?.GetValue(reference);
        if (rowId != null)
            return Convert.ToInt32(rowId);

        var resolved = ResolveExcelReference(reference);
        var resolvedRowId = resolved?.GetType().GetProperty("RowId")?.GetValue(resolved);
        return resolvedRowId == null ? 0 : Convert.ToInt32(resolvedRowId);
    }

    private static object? ResolveExcelReference(object? reference)
    {
        if (reference == null)
            return null;

        var type = reference.GetType();
        return type.GetProperty("Value")?.GetValue(reference)
               ?? type.GetProperty("Row")?.GetValue(reference);
    }

    private static HashSet<string> ReadEnabledFlags(object? row, IEnumerable<string> knownFlags)
    {
        var enabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (row == null)
            return enabled;

        foreach (var name in knownFlags)
        {
            var value = row.GetType().GetProperty(name)?.GetValue(row);
            if (value != null && Convert.ToBoolean(value))
                enabled.Add(name);
        }

        return enabled;
    }

    private static HashSet<string> ReadEnabledFlagNames(object row)
    {
        var enabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in row.GetType().GetProperties())
        {
            if (property.PropertyType != typeof(bool))
                continue;

            if (property.GetValue(row) is true)
                enabled.Add(property.Name);
        }

        return enabled;
    }

    private static string ReadTextProperty(object? row, string propertyName)
    {
        if (row == null)
            return string.Empty;

        var value = row.GetType().GetProperty(propertyName)?.GetValue(row);
        return value?.ToString()?.Trim() ?? string.Empty;
    }
}

internal sealed record GameJobOption(uint Id, string Abbreviation, string Name);

internal sealed record GameItemRecord(
    uint ItemId,
    string Name,
    int EquipLevel,
    int ItemLevel,
    HashSet<string> Slots,
    HashSet<string> JobAbbreviations,
    bool AllJobs,
    string ItemSeries,
    bool IsPoeticsSeries)
{
    public bool IsEquipment => Slots.Count > 0;

    public string DisplayName =>
        IsEquipment
            ? $"{Name}  ·  iLvl {ItemLevel}  ·  Lv.{EquipLevel}  ·  {string.Join("/", Slots)}"
            : Name;
}
