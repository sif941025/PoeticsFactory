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
    public const uint CurrencyItemId = 28; // Allagan Tomestones of Poetics

    public static bool IsSupportedPoeticsGear(GameItemRecord? item) =>
        item is { IsEquipment: true, IsPoeticsSeries: true } && FindForItem(item) != null;

    // Primary Tomestone of Poetics exchange NPCs for the five standard gear families.
    // The game exchange tables confirm these vendors sell the corresponding weapons,
    // armor and accessories; the Token Exchange NPCs are not required for these items.
    private static readonly PoeticsVendorPreset[] Presets =
    [
        // Precise map anchor derived from the user's nearby player position:
        // world (63.04196, 31.288046, -737.54913) on Mor Dhona Map 25
        // resolves to map (22.76207, 6.73461), roughly one yalm from Auriana.
        new("poetics-50-auriana", 50, "Ironworks", PoeticsVendorRole.Any,
            "Auriana", 1008119, [], 156, 25, 22.76207f, 6.73461f, "Mor Dhona"),

        new("poetics-60-hismena", 60, "Shire", PoeticsVendorRole.Any,
            "Hismena", 1012228, [], 478, 257, 5.7f, 5.2f, "Idyllshire"),

        new("poetics-70-enna", 70, "Scaevan", PoeticsVendorRole.Any,
            "Enna", 1019450, [1036847], 635, 366, 13.9f, 11.6f, "Rhalgr's Reach"),

        new("poetics-80-aymark", 80, "Cryptlurker", PoeticsVendorRole.Any,
            "Aymark", 1027564, [1031408], 820, 498, 10.2f, 11.8f, "Eulmore"),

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
