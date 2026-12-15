namespace PoeticsFactory;

internal enum PoeticsVendorRole
{
    Any = 0,
    ArmorAndAccessories = 1,
    Weapons = 2
}

internal sealed record PoeticsVendorPreset(
    string Key,
    int GearLevel,
    string GearSeries,
    PoeticsVendorRole Role,
    string VendorName,
    uint NpcBaseId,
    uint[] AdditionalNpcBaseIds,
    uint TerritoryId,
    uint MapId,
    float MapX,
    float MapY,
    string LocationName)
{
    public bool MatchesNpc(uint npcBaseId) =>
        NpcBaseId == npcBaseId || AdditionalNpcBaseIds.Contains(npcBaseId);
}

internal static class PoeticsVendorCatalog
{
    // Coordinates are map coordinates from the live FFXIV game data / vendor listings.
    // Territory and Map row IDs are stable game-data keys; world coordinates are resolved
    // from the client's Map sheet at runtime rather than storing rounded world positions.
    private static readonly PoeticsVendorPreset[] Presets =
    [
        new("poetics-50-auriana", 50, "Ironworks", PoeticsVendorRole.Any,
            "Auriana", 1008119, [], 156, 25, 22.7f, 6.6f, "Mor Dhona"),

        new("poetics-60-hismena", 60, "Shire", PoeticsVendorRole.Any,
            "Hismena", 1012228, [], 478, 257, 5.7f, 5.2f, "Idyllshire"),

        new("poetics-70-enna", 70, "Scaevan", PoeticsVendorRole.ArmorAndAccessories,
            "Enna", 1019450, [1036847], 635, 366, 13.9f, 11.6f, "Rhalgr's Reach"),
        new("poetics-70-eschina", 70, "Scaevan", PoeticsVendorRole.Weapons,
            "Eschina", 1019451, [1036846], 635, 366, 13.9f, 11.8f, "Rhalgr's Reach"),

        new("poetics-80-aymark", 80, "Cryptlurker", PoeticsVendorRole.ArmorAndAccessories,
            "Aymark", 1027564, [1031408], 820, 498, 10.2f, 11.8f, "Eulmore"),
        new("poetics-80-fathard", 80, "Cryptlurker", PoeticsVendorRole.Weapons,
            "Fathard", 1027565, [], 820, 498, 10.2f, 11.7f, "Eulmore"),

        new("poetics-90-cihanti", 90, "Credendum", PoeticsVendorRole.Any,
            "Cihanti", 1037301, [], 963, 694, 10.8f, 10.4f, "Radz-at-Han")
    ];

    public static IReadOnlyList<PoeticsVendorPreset> All => Presets;

    public static PoeticsVendorPreset? FindByKey(string key) =>
        Presets.FirstOrDefault(x => string.Equals(x.Key, key, StringComparison.Ordinal));

    public static PoeticsVendorPreset? FindByNpc(uint territoryId, uint npcBaseId) =>
        Presets.FirstOrDefault(x => x.TerritoryId == territoryId && x.MatchesNpc(npcBaseId));

    public static PoeticsVendorPreset? FindForItem(GameItemRecord item)
    {
        if (!item.IsEquipment || !item.IsPoeticsSeries)
            return null;

        var candidates = Presets.Where(x => x.GearLevel == item.EquipLevel).ToArray();
        if (candidates.Length == 0)
            return null;

        if (candidates.Any(x => x.Role == PoeticsVendorRole.Any))
            return candidates.First(x => x.Role == PoeticsVendorRole.Any);

        var isWeaponOrShield = item.Slots.Contains("MainHand") || item.Slots.Contains("OffHand");
        var requiredRole = isWeaponOrShield
            ? PoeticsVendorRole.Weapons
            : PoeticsVendorRole.ArmorAndAccessories;
        return candidates.FirstOrDefault(x => x.Role == requiredRole);
    }
}
