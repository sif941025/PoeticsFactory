using System.Numerics;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace PoeticsFactory;

/// <summary>
/// Stores player-authored exchange routes and calculates inventory-aware purchase requirements.
/// This component deliberately does not perform purchases or interact with vendor UI.
/// </summary>
internal sealed class ExchangeProfileManager
{
    private readonly PluginConfiguration configuration;
    private readonly IClientState clientState;
    private readonly IObjectTable objectTable;
    private readonly ITargetManager targetManager;
    private readonly IPluginLog log;
    private readonly Action saveConfiguration;
    private readonly Dictionary<uint, int> inventoryCounts = [];
    private DateTime nextInventoryRefreshUtc = DateTime.MinValue;
    private bool inventoryReadFailed;

    public string Status { get; private set; } = "Record an Event NPC target to create an exchange profile.";
    public string InventoryStatus { get; private set; } = "Inventory has not been scanned yet.";

    public IReadOnlyList<ExchangeProfile> Profiles => configuration.ExchangeProfiles;

    public ExchangeProfile? SelectedProfile =>
        configuration.ExchangeProfiles.FirstOrDefault(x => x.Id == configuration.SelectedExchangeProfileId)
        ?? configuration.ExchangeProfiles.FirstOrDefault();

    public ExchangeProfileManager(
        PluginConfiguration configuration,
        IClientState clientState,
        IObjectTable objectTable,
        ITargetManager targetManager,
        IPluginLog log,
        Action saveConfiguration)
    {
        this.configuration = configuration;
        this.clientState = clientState;
        this.objectTable = objectTable;
        this.targetManager = targetManager;
        this.log = log;
        this.saveConfiguration = saveConfiguration;
        NormalizeProfiles();
    }

    public bool TryRecordTargetNpc(out string message)
    {
        message = string.Empty;
        if (!clientState.IsLoggedIn)
        {
            message = "Log in to a character before recording a vendor.";
            Status = message;
            return false;
        }

        var target = targetManager.Target;
        if (target == null || !target.IsValid() || target.ObjectKind != ObjectKind.EventNpc || target.BaseId == 0)
        {
            message = "Target an Event NPC vendor first. Battle NPCs, players and event objects are not valid vendor targets.";
            Status = message;
            return false;
        }

        var player = objectTable.LocalPlayer;
        if (player == null)
        {
            message = "Local player position is unavailable.";
            Status = message;
            return false;
        }

        var existing = configuration.ExchangeProfiles.FirstOrDefault(x =>
            x.TerritoryId == clientState.TerritoryType && x.NpcBaseId == target.BaseId);

        if (existing != null)
        {
            existing.NpcName = target.Name.TextValue;
            existing.NpcX = target.Position.X;
            existing.NpcY = target.Position.Y;
            existing.NpcZ = target.Position.Z;
            existing.ApproachX = player.Position.X;
            existing.ApproachY = player.Position.Y;
            existing.ApproachZ = player.Position.Z;
            configuration.SelectedExchangeProfileId = existing.Id;
            Status = $"Updated the recorded location for {existing.NpcName}.";
            saveConfiguration();
            message = Status;
            return true;
        }

        var npcName = string.IsNullOrWhiteSpace(target.Name.TextValue)
            ? $"NPC {target.BaseId}"
            : target.Name.TextValue;

        var profile = new ExchangeProfile
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = npcName,
            TerritoryId = clientState.TerritoryType,
            NpcBaseId = target.BaseId,
            NpcName = npcName,
            NpcX = target.Position.X,
            NpcY = target.Position.Y,
            NpcZ = target.Position.Z,
            ApproachX = player.Position.X,
            ApproachY = player.Position.Y,
            ApproachZ = player.Position.Z,
            ApproachRange = 2.5f
        };

        configuration.ExchangeProfiles.Add(profile);
        configuration.SelectedExchangeProfileId = profile.Id;
        Status = $"Recorded {npcName} in territory {profile.TerritoryId}.";
        saveConfiguration();
        message = Status;
        log.Information(
            "Recorded exchange vendor {NpcName} (BaseId {BaseId}) in territory {TerritoryId}.",
            npcName, target.BaseId, clientState.TerritoryType);
        return true;
    }

    public bool CaptureApproachPoint(out string message)
    {
        message = string.Empty;
        var profile = SelectedProfile;
        var player = objectTable.LocalPlayer;
        if (profile == null || player == null || !clientState.IsLoggedIn)
        {
            message = "Select an exchange profile and make sure a character is logged in.";
            Status = message;
            return false;
        }

        if (profile.TerritoryId != clientState.TerritoryType)
        {
            message = $"This profile belongs to territory {profile.TerritoryId}; current territory is {clientState.TerritoryType}.";
            Status = message;
            return false;
        }

        profile.ApproachX = player.Position.X;
        profile.ApproachY = player.Position.Y;
        profile.ApproachZ = player.Position.Z;
        saveConfiguration();
        Status = "Approach point updated from the current player position.";
        message = Status;
        return true;
    }

    public void SelectProfile(string id)
    {
        if (configuration.ExchangeProfiles.Any(x => x.Id == id))
        {
            configuration.SelectedExchangeProfileId = id;
            saveConfiguration();
        }
    }

    public bool RemoveSelectedProfile(out string message)
    {
        message = string.Empty;
        var profile = SelectedProfile;
        if (profile == null)
        {
            message = "There is no exchange profile to remove.";
            return false;
        }

        configuration.ExchangeProfiles.Remove(profile);
        configuration.SelectedExchangeProfileId = configuration.ExchangeProfiles.FirstOrDefault()?.Id ?? string.Empty;
        saveConfiguration();
        Status = $"Removed exchange profile: {profile.Name}.";
        message = Status;
        return true;
    }

    public ExchangeItemEntry AddItem()
    {
        var profile = SelectedProfile ?? CreateEmptyProfile();
        var entry = new ExchangeItemEntry
        {
            ItemId = 0,
            ItemName = "New item",
            TargetQuantity = 1,
            CurrencyItemId = 28,
            CurrencyCostPerItem = 0
        };
        profile.Items.Add(entry);
        saveConfiguration();
        return entry;
    }

    public void RemoveItem(ExchangeItemEntry entry)
    {
        var profile = SelectedProfile;
        if (profile == null)
            return;

        profile.Items.Remove(entry);
        saveConfiguration();
    }

    public void SaveChanges() => saveConfiguration();

    public void RefreshInventory(bool isLoggedIn, bool force = false)
    {
        var now = DateTime.UtcNow;
        if (!force && now < nextInventoryRefreshUtc)
            return;
        nextInventoryRefreshUtc = now.AddSeconds(2);

        if (!isLoggedIn)
        {
            inventoryCounts.Clear();
            InventoryStatus = "Log in to scan inventory.";
            return;
        }

        var itemIds = configuration.ExchangeProfiles
            .SelectMany(x => x.Items)
            .SelectMany(x => new[] { x.ItemId, x.CurrencyItemId })
            .Where(x => x > 0)
            .Distinct()
            .ToArray();

        try
        {
            unsafe
            {
                var inventory = InventoryManager.Instance();
                if (inventory == null)
                {
                    InventoryStatus = "Inventory manager is not available.";
                    return;
                }

                foreach (var itemId in itemIds)
                {
                    var count = inventory->GetInventoryItemCount(itemId, false, true, true);
                    inventoryCounts[itemId] = Math.Max(0, count);
                }
            }

            inventoryReadFailed = false;
            InventoryStatus = $"Scanned {itemIds.Length} item/currency IDs from inventory.";
        }
        catch (Exception ex)
        {
            InventoryStatus = "Inventory scan failed; purchase estimates may be incomplete.";
            if (!inventoryReadFailed)
                log.Warning(ex, "Could not scan exchange-profile inventory quantities.");
            inventoryReadFailed = true;
        }
    }

    public int GetOwnedCount(uint itemId) =>
        itemId > 0 && inventoryCounts.TryGetValue(itemId, out var count) ? count : 0;

    public int GetMissingCount(ExchangeItemEntry entry) =>
        entry.ItemId == 0 ? 0 : Math.Max(0, entry.TargetQuantity - GetOwnedCount(entry.ItemId));

    public long GetRequiredCurrency(ExchangeItemEntry entry) =>
        (long)GetMissingCount(entry) * Math.Max(0, entry.CurrencyCostPerItem);

    public long GetTotalRequiredCurrency(ExchangeProfile? profile, uint currencyItemId)
    {
        if (profile == null || currencyItemId == 0)
            return 0;

        return profile.Items
            .Where(x => x.CurrencyItemId == currencyItemId)
            .Sum(GetRequiredCurrency);
    }

    public bool TryNavigateToApproachPoint(DependencyMonitor dependencies, out string message)
    {
        message = string.Empty;
        var profile = SelectedProfile;
        if (profile == null)
        {
            message = "Select an exchange profile first.";
            return false;
        }

        if (!clientState.IsLoggedIn || clientState.TerritoryType != profile.TerritoryId)
        {
            message = $"Travel to territory {profile.TerritoryId} before using this route.";
            return false;
        }

        var player = objectTable.LocalPlayer;
        if (player == null)
        {
            message = "Local player position is unavailable.";
            return false;
        }

        var destination = new Vector3(profile.ApproachX, profile.ApproachY, profile.ApproachZ);
        if (Vector3.Distance(player.Position, destination) <= profile.ApproachRange)
        {
            message = "Already within the recorded approach range.";
            Status = message;
            return false;
        }

        return dependencies.TryVnavMoveCloseTo(destination, profile.ApproachRange, out message);
    }

    private ExchangeProfile CreateEmptyProfile()
    {
        var profile = new ExchangeProfile
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = "New exchange profile",
            TerritoryId = clientState.TerritoryType,
            NpcName = "Unassigned NPC",
            ApproachRange = 2.5f
        };
        configuration.ExchangeProfiles.Add(profile);
        configuration.SelectedExchangeProfileId = profile.Id;
        return profile;
    }

    private void NormalizeProfiles()
    {
        configuration.ExchangeProfiles ??= [];
        foreach (var profile in configuration.ExchangeProfiles)
        {
            if (string.IsNullOrWhiteSpace(profile.Id))
                profile.Id = Guid.NewGuid().ToString("N");
            profile.Items ??= [];
            profile.ApproachRange = Math.Clamp(profile.ApproachRange, 1f, 8f);
        }

        if (!configuration.ExchangeProfiles.Any(x => x.Id == configuration.SelectedExchangeProfileId))
            configuration.SelectedExchangeProfileId = configuration.ExchangeProfiles.FirstOrDefault()?.Id ?? string.Empty;
    }
}

internal sealed class ExchangeProfile
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public uint TerritoryId { get; set; }
    public uint NpcBaseId { get; set; }
    public string NpcName { get; set; } = string.Empty;
    public float NpcX { get; set; }
    public float NpcY { get; set; }
    public float NpcZ { get; set; }
    public float ApproachX { get; set; }
    public float ApproachY { get; set; }
    public float ApproachZ { get; set; }
    public float ApproachRange { get; set; } = 2.5f;
    public List<ExchangeItemEntry> Items { get; set; } = [];
}

internal sealed class ExchangeItemEntry
{
    public uint ItemId { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public int TargetQuantity { get; set; } = 1;
    public uint CurrencyItemId { get; set; } = 28;
    public int CurrencyCostPerItem { get; set; }
}
