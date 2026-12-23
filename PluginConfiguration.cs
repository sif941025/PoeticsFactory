using Dalamud.Configuration;

namespace PoeticsFactory;

internal enum FarmingMode { NpcSupport = 0, PartyFinder = 1 }

internal sealed class PluginConfiguration : IPluginConfiguration
{
    public int Version { get; set; } = 14;
    public FarmingMode SelectedFarmingMode { get; set; } = FarmingMode.NpcSupport;
    public bool MoogleTomestonePriorityMode { get; set; } = false;
    public bool AutoAcceptDutyPop { get; set; } = true;
    public bool AutoAcceptRaiseEnabled { get; set; } = true;
    public bool AutoRefreshGearsetsWithStylist { get; set; } = false;
    public bool SkippyPublicDutySafetyEnabled { get; set; } = true;
    public bool SkippyRestorePending { get; set; }
    public bool SkippyWasEnabledBeforeTemporaryDisable { get; set; }
    public int RequeueDelaySeconds { get; set; } = 3;
    public bool AutoCommendationEnabled { get; set; } = true;
    public bool AutoMeleeLimitBreakEnabled { get; set; } = true;
    public bool EntryMessageEnabled { get; set; } = true;
    public string EntryMessage { get; set; } = "よろしくお願いします！";
    public bool CompletionMessageEnabled { get; set; } = true;
    public string CompletionMessage { get; set; } = "ありがとうございました！お疲れ様でした！";
    public bool AutoLeaveAfterDuty { get; set; } = true;
    public int ExitDelaySeconds { get; set; } = 15;
    public int PoeticsPurchaseThreshold { get; set; } = 1900;
    public int PoeticsReserve { get; set; } = 0;
    public List<ExchangeProfile> ExchangeProfiles { get; set; } = [];
    public string SelectedExchangeProfileId { get; set; } = string.Empty;
    public uint SelectedGearJobId { get; set; } = 19;
    public int SelectedGearLevel { get; set; } = 90;
    public string SelectedGearSlot { get; set; } = "All";
    public string GearSearchQuery { get; set; } = string.Empty;
    public bool ProtectOwnedGear { get; set; } = true;
    public bool AutoDutyLevelingModeConfirmed { get; set; }
    public bool AutomaticLevelingEnabled { get; set; }
    public int IntelligentLevelingRepairThresholdPercent { get; set; } = 50;
    public int AutomaticLevelingLastCompletedGearLevel { get; set; }
    public uint AutomaticLevelingLastCompletedJobId { get; set; }
    public string ExchangeItemSearchQuery { get; set; } = string.Empty;
    public bool RiskAcknowledged { get; set; }
}