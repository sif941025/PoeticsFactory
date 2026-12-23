using System.Numerics;
using Dalamud.Game;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.Command;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Party;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Enums;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Group;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace PoeticsFactory;

internal sealed unsafe class DutyAutomationController
{
    private enum IntelligentLevelingPhase
    {
        Idle,
        WaitingForDutyExit,
        StoppingAutoDuty,
        Exchanging,
        FarmingPoetics,
        Repairing,
        Equipping,
        Verifying,
        Failed
    }

    private const uint PortaDecumanaContentId = 830;
    private const uint PortaDecumanaTerritoryId = 348;
    private const byte PartyMemberInCutsceneFlag = 0x10;
    private static readonly TimeSpan PhaseMinimumWait = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan CutsceneClearGrace = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan MeleeLimitBreakRetryInterval = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan MeleeLimitBreakMovementQuietPeriod = TimeSpan.FromMilliseconds(900);
    private static readonly TimeSpan MeleeLimitBreakConfirmationTimeout = TimeSpan.FromSeconds(8);
    private const float MeleeLimitBreakMovementThresholdSquared = 0.04f;
    private static readonly TimeSpan PartyFinderCommenceRetryInterval = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan PartyFinderCommenceSlowRetryInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan PartyFinderCommenceRetryWindow = TimeSpan.FromSeconds(15);
    private const int MaximumPartyFinderFastCommenceAttempts = 30;
    private static readonly TimeSpan CommenceClickDiagnosticInterval = TimeSpan.FromSeconds(5);
    private readonly IDalamudPluginInterface pluginInterface;
    private readonly ICommandManager commandManager;
    private readonly DependencyMonitor dependencies;
    private readonly PluginConfiguration configuration;
    private readonly ICondition condition;
    private readonly IGameGui gameGui;
    private readonly IObjectTable objectTable;
    private readonly ITargetManager targetManager;
    private readonly IClientState clientState;
    private readonly IDutyState dutyState;
    private readonly IDataManager dataManager;
    private readonly IPluginLog log;
    private readonly AutoCommendation commendation;
    private readonly StylistIntegration stylist;
    private readonly IPartyList partyList;
    private readonly PoeticsBalanceReader poeticsBalance;
    private readonly ExchangeProfileManager exchangeProfiles;
    private readonly LevelingDutyRequirementCatalog levelingDutyRequirements;
    private readonly SkippyIntegration skippyIntegration;

    private bool enabled;
    private FarmingMode activeMode;
    private bool waitingForStylist;
    private bool npcRegisterSubmitted;
    private DateTime npcFlowStartedUtc = DateTime.MinValue;
    private DateTime lastNpcMenuRequestUtc = DateTime.MinValue;
    private DateTime lastNpcRegisterAttemptUtc = DateTime.MinValue;
    private DateTime npcCommenceClickedAtUtc = DateTime.MinValue;
    private DateTime nextNpcSupportAttemptUtc = DateTime.MinValue;
    private bool wasInDuty;
    private bool dutyCompleted;
    private bool stopAfterCurrentDuty;
    private bool thresholdTriggerSuppressed;
    private bool resumeAfterGearExchange;
    private bool moogleModeSwitchPending;
    private int poeticsRetryPurchaseThreshold;

    private bool autoDutyPausedForGearExchange;
    private bool autoDutyStoppedForIntelligentLeveling;
    private uint intelligentResumeTerritoryTypeId;
    private DateTime autoDutyStopRequestedUtc = DateTime.MinValue;
    private DateTime lastDutyFinderCancelAttemptUtc = DateTime.MinValue;
    private bool autoDutyStylistRefreshRequested;
    private bool manualAutoDutyStopPending;
    private bool automaticLevelingAutoDutyWasObservedRunning;
    private bool intelligentAutoDutyStopWasRequested;
    private bool automaticLevelingPauseRequested;
    private bool automaticLevelingExchangeStarted;
    private int automaticLevelingTargetGearLevel;
    private DateTime nextAutomaticLevelingPollUtc = DateTime.MinValue;
    private IntelligentLevelingPhase intelligentLevelingPhase;
    private LevelingDutyRequirement? intelligentTargetDuty;
    private IReadOnlyList<GearUpgradeStep> intelligentGearPlan = [];
    private int intelligentEquipCursor;
    private int intelligentEquipAttemptsForCurrentStep;
    private DateTime intelligentNextActionUtc = DateTime.MinValue;
    private DateTime intelligentPhaseStartedUtc = DateTime.MinValue;
    private int intelligentFarmTargetPoetics;
    private FarmingMode intelligentFarmMode;
    private bool intelligentFarmTargetReached;
    private bool intelligentRepairInProgress;
    private int intelligentRepairInitialDurability;
    private DateTime intelligentRepairStartedUtc = DateTime.MinValue;
    private bool stoppingIntelligentFarmInternally;
    private FarmingMode resumeFarmingMode;
    private bool commenceClicked;
    private DateTime lastQueueRequestUtc = DateTime.MinValue;
    private DateTime requeueAtUtc = DateTime.MinValue;
    private DateTime lastConfirmAttemptUtc = DateTime.MinValue;
    private DateTime nextRaiseAcceptAttemptUtc = DateTime.MinValue;
    private bool raiseAcceptanceDispatched;
    private DateTime commenceRetryStartedUtc = DateTime.MinValue;
    private int commenceRetryAttempts;
    private bool commenceRetryExhausted;
    private DateTime lastCommenceClickDiagnosticUtc = DateTime.MinValue;
    private DateTime leaveAtUtc = DateTime.MinValue;
    private DateTime lastLeaveAttemptUtc = DateTime.MinValue;
    private DateTime nextCombatCheckUtc = DateTime.MinValue;
    private ulong phaseBossTargetId;
    private bool phaseApproachUnlocked;
    private DateTime phaseWaitStartedUtc = DateTime.MinValue;
    private DateTime lastPartyCutsceneUtc = DateTime.MinValue;
    private DateTime bossMissingSinceUtc = DateTime.MinValue;
    private int partyMemberCount;
    private int partyMembersInCutscene;
    private DateTime entryMessageSendAtUtc = DateTime.MinValue;
    private bool entryMessageSentThisDuty;
    private ulong lastForcedBossTargetId;
    private ulong vnavApproachTargetId;
    private bool vnavApproachCompleted;
    private bool vnavInitialApproachCompletedThisDuty;
    private bool bossModControlReleasedForCurrentPhase;
    private bool partyOpeningWaitPending;
    private bool partyOpeningAiPaused;
    private bool partyOpeningTankTrackingArmed;
    private bool partyOpeningTankInitialPositionCaptured;
    private ulong partyOpeningTankObjectId;
    private Vector3 partyOpeningTankInitialPosition;
    private DateTime vnavNextAttemptUtc = DateTime.MinValue;
    private DateTime vnavMoveStartedAtUtc = DateTime.MinValue;
    private DateTime nextMeleeLimitBreakAttemptUtc = DateTime.MinValue;
    private DateTime lastMeleeLimitBreakMovementUtc = DateTime.MinValue;
    private Vector3 lastMeleeLimitBreakPosition;
    private bool hasMeleeLimitBreakPosition;
    private bool portaPhaseOneTransitionObserved;
    private bool portaIntermissionPending;
    private bool portaPhaseTwoActive;
    private bool portaPhaseTwoLimitBreakSpent;
    private bool portaPhaseTwoGaugeWasFullDuringUltimaCast;
    private ulong lastPortaBossObjectId;
    private uint pendingMeleeLimitBreakActionId;
    private ushort pendingMeleeLimitBreakGaugeUnits;
    private DateTime pendingMeleeLimitBreakSinceUtc = DateTime.MinValue;
    private bool pendingMeleeLimitBreakWasPhaseTwo;
    private bool loggedUltimaActionLookupFailure;

    public bool IsRunning => enabled;
    public FarmingMode ActiveFarmingMode => activeMode;
    public string Status { get; private set; } = "Stopped";

    /// <summary>
    /// Enables an exchange-free Party Duty Finder loop for Moogle Treasure Trove farming.
    /// Existing NPC Support runs are allowed to finish before the loop switches to Party Finder.
    /// </summary>
    public bool SetMoogleTomestonePriorityMode(bool enabled)
    {
        if (!enabled)
        {
            configuration.MoogleTomestonePriorityMode = false;
            moogleModeSwitchPending = false;
            saveConfiguration();
            Status = "Moogle Treasure Trove priority mode disabled.";
            log.Information("Moogle Treasure Trove priority mode disabled.");
            return true;
        }

        if (intelligentLevelingPhase != IntelligentLevelingPhase.Idle ||
            autoDutyPausedForGearExchange ||
            manualAutoDutyStopPending)
        {
            Status = "Cannot enable Moogle priority while the AutoDuty gear / leveling handoff is active. Finish or cancel that workflow first.";
            return false;
        }

        var hadActiveFarmingSession = this.enabled || resumeAfterGearExchange;
        configuration.MoogleTomestonePriorityMode = true;
        configuration.SelectedFarmingMode = FarmingMode.PartyFinder;
        // AutoDuty Leveling is a separate workflow. Its watcher is suspended by
        // Update() while this mode is active; preserve the user's AutoDuty preferences.
        saveConfiguration();

        poeticsRetryPurchaseThreshold = 0;
        thresholdTriggerSuppressed = false;
        stopAfterCurrentDuty = false;

        // Cancel any in-progress gear workflow or manual purchase before the new mode
        // becomes active. A previously-open shop may remain visible, but no more
        // purchase callbacks will be issued by Poetics Factory.
        if (exchangeProfiles.IsGearWorkflowRunning)
            exchangeProfiles.StopGearExchangeWorkflow("Stopped because Moogle Treasure Trove priority mode was enabled; automatic gear purchases are disabled.");
        if (exchangeProfiles.IsAutomaticPurchaseRunning)
            exchangeProfiles.StopAutomaticPurchase("Stopped because Moogle Treasure Trove priority mode was enabled; automatic gear purchases are disabled.");
        resumeAfterGearExchange = false;

        if (IsRunning && activeMode == FarmingMode.PartyFinder)
        {
            moogleModeSwitchPending = false;
            Status = "Moogle Treasure Trove priority is active. Party Duty Finder will continue without Poetics gear exchanges.";
            log.Information("Enabled Moogle Treasure Trove priority during an active Party Duty Finder farm.");
            return true;
        }

        if (IsRunning && activeMode == FarmingMode.NpcSupport)
        {
            moogleModeSwitchPending = true;
            Status = "Moogle priority enabled. The current NPC Duty Support run will finish; the next run will switch to Party Duty Finder.";
            log.Information("Enabled Moogle priority during NPC Duty Support; deferring the mode switch until the current duty has ended.");
            return true;
        }

        moogleModeSwitchPending = false;
        if (hadActiveFarmingSession)
        {
            if (!Start(FarmingMode.PartyFinder))
            {
                Status = $"Moogle priority is enabled, but Party Duty Finder could not be started automatically: {Status}";
                log.Warning("Could not resume Party Duty Finder after enabling Moogle priority: {Reason}", Status);
                return false;
            }

            Status = "Moogle Treasure Trove priority is active. Resumed Party Duty Finder without gear exchanges.";
            return true;
        }

        Status = "Moogle Treasure Trove priority is enabled. Start automation to begin Party Duty Finder; Poetics and gear settings will be ignored.";
        log.Information("Enabled Moogle Treasure Trove priority. The selected farming mode is forced to Party Duty Finder.");
        return true;
    }
    public int EffectivePoeticsPurchaseThreshold => EffectivePoeticsPurchaseThresholdValue;
    private int EffectivePoeticsPurchaseThresholdValue =>
        poeticsRetryPurchaseThreshold > 0
            ? Math.Max(configuration.PoeticsPurchaseThreshold, poeticsRetryPurchaseThreshold)
            : configuration.PoeticsPurchaseThreshold;
    public string AutoDutyGearStatus { get; private set; } = "Enable the AutoDuty Leveling confirmation to use this integration.";
    public bool AutoDutyGearExchangeActive => autoDutyPausedForGearExchange;
    public bool CanResumeAutoDuty =>
        autoDutyPausedForGearExchange &&
        !enabled &&
        !exchangeProfiles.IsGearWorkflowRunning &&
        !stylist.IsUpdatePending &&
        !manualAutoDutyStopPending &&
        intelligentLevelingPhase is IntelligentLevelingPhase.Idle or IntelligentLevelingPhase.Failed;
    public string AutomaticLevelingStatus { get; private set; } = "Automatic Leveling is disabled.";
    public string AutoMeleeLimitBreakStatus { get; private set; } = "Automatic melee Limit Break is enabled for The Porta Decumana.";

    public bool AutoMeleeLimitBreakEnabled
    {
        get => configuration.AutoMeleeLimitBreakEnabled;
        set
        {
            configuration.AutoMeleeLimitBreakEnabled = value;
            saveConfiguration();
            AutoMeleeLimitBreakStatus = value
                ? "Automatic melee Limit Break enabled — one attempt at most every 3 seconds."
                : "Automatic melee Limit Break disabled.";
            if (!value)
                ClearPendingMeleeLimitBreak();
        }
    }

    public bool AutoAcceptDutyPop
    {
        get => configuration.AutoAcceptDutyPop;
        set { configuration.AutoAcceptDutyPop = value; saveConfiguration(); }
    }

    public bool AutoAcceptRaiseEnabled
    {
        get => configuration.AutoAcceptRaiseEnabled;
        set
        {
            configuration.AutoAcceptRaiseEnabled = value;
            saveConfiguration();
            AutoAcceptRaiseStatus = value
                ? "Automatic party resurrection acceptance enabled."
                : "Automatic party resurrection acceptance disabled.";
        }
    }

    public string AutoAcceptRaiseStatus { get; private set; } =
        "Automatically accepts a verified resurrection prompt while dead inside a duty.";

    public int RequeueDelaySeconds
    {
        get => configuration.RequeueDelaySeconds;
        set { configuration.RequeueDelaySeconds = Math.Clamp(value, 1, 120); saveConfiguration(); }
    }

    public bool AutoLeaveAfterDuty
    {
        get => configuration.AutoLeaveAfterDuty;
        set { configuration.AutoLeaveAfterDuty = value; saveConfiguration(); }
    }

    public int ExitDelaySeconds
    {
        get => configuration.ExitDelaySeconds;
        set { configuration.ExitDelaySeconds = Math.Clamp(value, 0, 300); saveConfiguration(); }
    }

    public bool AutoCommendationEnabled
    {
        get => configuration.AutoCommendationEnabled;
        set { configuration.AutoCommendationEnabled = value; saveConfiguration(); }
    }

    public string CommendationStatus => activeMode == FarmingMode.NpcSupport ? "Not applicable to NPC Duty Support." : commendation.Status;

    public bool EntryMessageEnabled
    {
        get => configuration.EntryMessageEnabled;
        set { configuration.EntryMessageEnabled = value; saveConfiguration(); }
    }

    public string EntryMessage
    {
        get => configuration.EntryMessage;
        set { configuration.EntryMessage = NormalizeChatText(value); saveConfiguration(); }
    }

    public bool CompletionMessageEnabled
    {
        get => configuration.CompletionMessageEnabled;
        set { configuration.CompletionMessageEnabled = value; saveConfiguration(); }
    }

    public string CompletionMessage
    {
        get => configuration.CompletionMessage;
        set { configuration.CompletionMessage = NormalizeChatText(value); saveConfiguration(); }
    }

    private readonly Action saveConfiguration;

    public string SkippySafetyStatus => skippyIntegration.Status;

    public DutyAutomationController(
        DependencyMonitor dependencies,
        PluginConfiguration configuration,
        ICondition condition,
        IGameGui gameGui,
        IObjectTable objectTable,
        ITargetManager targetManager,
        IClientState clientState,
        IDutyState dutyState,
        IDataManager dataManager,
        IPluginLog log,
        AutoCommendation commendation,
        StylistIntegration stylist,
        IPartyList partyList,
        PoeticsBalanceReader poeticsBalance,
        ExchangeProfileManager exchangeProfiles,
        LevelingDutyRequirementCatalog levelingDutyRequirements,
        SkippyIntegration skippyIntegration,
        IDalamudPluginInterface pluginInterface,
        ICommandManager commandManager,
        Action saveConfiguration)
    {
        this.pluginInterface = pluginInterface;
        this.commandManager = commandManager;
        this.dependencies = dependencies;
        this.configuration = configuration;
        this.condition = condition;
        this.gameGui = gameGui;
        this.objectTable = objectTable;
        this.targetManager = targetManager;
        this.clientState = clientState;
        this.dutyState = dutyState;
        this.dataManager = dataManager;
        this.log = log;
        this.commendation = commendation;
        this.stylist = stylist;
        this.partyList = partyList;
        this.poeticsBalance = poeticsBalance;
        this.exchangeProfiles = exchangeProfiles;
        this.levelingDutyRequirements = levelingDutyRequirements;
        this.skippyIntegration = skippyIntegration;
        this.saveConfiguration = saveConfiguration;
    }

    public bool StartAutoDutyGearExchange()
    {
        if (configuration.MoogleTomestonePriorityMode)
        {
            AutoDutyGearStatus = "AutoDuty gear exchange is disabled while Moogle Treasure Trove priority mode is active.";
            return false;
        }

        if (!configuration.AutoDutyLevelingModeConfirmed)
        {
            AutoDutyGearStatus = "Confirm that AutoDuty is actively running in Leveling mode before starting this exchange.";
            return false;
        }

        if (!clientState.IsLoggedIn)
        {
            AutoDutyGearStatus = "Log in before starting the AutoDuty gear exchange.";
            return false;
        }

        if (enabled || resumeAfterGearExchange || autoDutyPausedForGearExchange ||
            exchangeProfiles.IsGearWorkflowRunning)
        {
            AutoDutyGearStatus = "Another farming or gear exchange workflow is already active.";
            return false;
        }

        if (condition[ConditionFlag.BoundByDuty])
        {
            AutoDutyGearStatus = "Finish the current duty before starting the AutoDuty gear exchange.";
            return false;
        }

        var contentsFinder = ContentsFinder.Instance();
        if (contentsFinder == null || contentsFinder->QueueInfo.QueueState != ContentsFinderQueueState.None)
        {
            AutoDutyGearStatus = "AutoDuty or Duty Finder still has an active queue. Wait until you are outside the duty queue.";
            return false;
        }

        try
        {
            var isLooping = pluginInterface.GetIpcSubscriber<bool>("AutoDuty.IsLooping");
            if (!isLooping.HasFunction || !isLooping.InvokeFunc())
            {
                AutoDutyGearStatus = "AutoDuty is not running a loop. Start AutoDuty in Leveling mode first.";
                return false;
            }
        }
        catch (Exception ex)
        {
            AutoDutyGearStatus = "AutoDuty status IPC is unavailable. Check that AutoDuty is enabled and loaded.";
            log.Warning(ex, "Could not read AutoDuty.IsLooping before the gear exchange.");
            return false;
        }

        if (!TryPrepareAutoDutyLevelingRecovery(out var recoveryCapabilityMessage))
        {
            AutoDutyGearStatus = $"AutoDuty was not stopped. {recoveryCapabilityMessage}";
            return false;
        }

        var player = objectTable.LocalPlayer;
        var nextDuty = player == null
            ? null
            : levelingDutyRequirements.FindHighestLevelEligibleDuty(Math.Min((int)player.Level + 1, 100));
        if (nextDuty == null || nextDuty.TerritoryTypeId == 0)
        {
            AutoDutyGearStatus = "Could not determine the next Leveling duty. AutoDuty was not stopped and no exchange was started.";
            return false;
        }

        try
        {
            // /ad pause only pauses the route; AutoDuty's independent QueueHelper can
            // continue registering duties. Stop the complete AutoDuty loop instead.
            var stop = pluginInterface.GetIpcSubscriber<object>("AutoDuty.Stop");
            if (!stop.HasAction)
                throw new InvalidOperationException("AutoDuty.Stop IPC is unavailable.");
            stop.InvokeAction();

            autoDutyStoppedForIntelligentLeveling = true;
            intelligentResumeTerritoryTypeId = nextDuty.TerritoryTypeId;
            autoDutyPausedForGearExchange = true;
            manualAutoDutyStopPending = true;
            autoDutyStopRequestedUtc = DateTime.UtcNow;
            lastDutyFinderCancelAttemptUtc = DateTime.MinValue;
            autoDutyStylistRefreshRequested = false;

            AutoDutyGearStatus = "Stopping AutoDuty and its queue helper. Waiting for the Duty Finder queue to withdraw before starting the gear exchange.";
            log.Information(
                "Manual AutoDuty gear exchange requested a full AutoDuty.Stop for next Leveling duty {DutyName} (territory {TerritoryType}). Exchange is blocked until AutoDuty is stopped and the queue is clear.",
                nextDuty.Name, nextDuty.TerritoryTypeId);
            return true;
        }
        catch (Exception ex)
        {
            AutoDutyGearStatus = "Could not stop AutoDuty safely. No gear exchange was started.";
            log.Warning(ex, "Could not dispatch AutoDuty.Stop before the manual gear exchange.");
            return false;
        }
    }

    public bool ResumeAutoDutyAfterGearExchange()
    {
        if (enabled)
        {
            AutoDutyGearStatus = "Stop the current Poetics Factory farming loop before resuming AutoDuty.";
            return false;
        }

        if (!autoDutyPausedForGearExchange)
        {
            AutoDutyGearStatus = "AutoDuty is not paused by the Poetics Factory gear exchange.";
            return false;
        }

        if (exchangeProfiles.IsGearWorkflowRunning)
        {
            AutoDutyGearStatus = "Wait for the gear exchange to finish before resuming AutoDuty.";
            return false;
        }

        if (stylist.IsUpdatePending)
        {
            AutoDutyGearStatus = "Wait for Stylist to finish updating gearsets before resuming AutoDuty.";
            return false;
        }

        var currentContentsFinder = ContentsFinder.Instance();
        if (currentContentsFinder == null ||
            currentContentsFinder->QueueInfo.QueueState != ContentsFinderQueueState.None)
        {
            AutoDutyGearStatus = "Withdraw the active Duty Finder queue before resuming AutoDuty.";
            return false;
        }

        try
        {
            if (autoDutyStoppedForIntelligentLeveling)
            {
                var stoppedStateAvailable = TryGetAutoDutyStoppedState(out _, out _, out var stoppedStateMessage);
                if (!stoppedStateAvailable)
                {
                    AutoDutyGearStatus = $"Could not verify AutoDuty state before restoring Leveling: {stoppedStateMessage}";
                    return false;
                }

                var resumeTerritory = intelligentResumeTerritoryTypeId;
                if (resumeTerritory == 0)
                {
                    var player = objectTable.LocalPlayer;
                    var target = player == null
                        ? null
                        : levelingDutyRequirements.FindHighestLevelEligibleDuty(Math.Min((int)player.Level, 100));
                    resumeTerritory = target?.TerritoryTypeId ?? 0;
                }

                var restartMessage = "Could not determine the current-level Leveling bootstrap duty.";
                if (resumeTerritory == 0 || !TryRestartAutoDutyLeveling(resumeTerritory, out restartMessage))
                {
                    AutoDutyGearStatus = resumeTerritory == 0
                        ? "Could not determine a current-level Leveling bootstrap duty; AutoDuty remains stopped."
                        : restartMessage;
                    return false;
                }
            }
            else
            {
                commandManager.ProcessCommand("/ad resume");
            }

            if (automaticLevelingTargetGearLevel > 0 &&
                exchangeProfiles.WorkflowOutcome is ExchangeProfileManager.GearWorkflowOutcome.Completed or ExchangeProfileManager.GearWorkflowOutcome.NoWork)
            {
                configuration.AutomaticLevelingLastCompletedGearLevel = Math.Max(
                    configuration.AutomaticLevelingLastCompletedGearLevel, automaticLevelingTargetGearLevel);
                saveConfiguration();
            }
            if (automaticLevelingTargetGearLevel > 0 &&
                exchangeProfiles.WorkflowOutcome is not ExchangeProfileManager.GearWorkflowOutcome.Completed and not ExchangeProfileManager.GearWorkflowOutcome.NoWork)
            {
                configuration.AutomaticLevelingEnabled = false;
                AutomaticLevelingStatus = "Automatic Leveling was disabled after a manual resume from an unsuccessful exchange. Resolve the gear/currency issue, then enable it again.";
                saveConfiguration();
            }
            automaticLevelingPauseRequested = false;
            automaticLevelingExchangeStarted = false;
            automaticLevelingTargetGearLevel = 0;
            autoDutyPausedForGearExchange = false;
            autoDutyStoppedForIntelligentLeveling = false;
            intelligentAutoDutyStopWasRequested = false;
            automaticLevelingAutoDutyWasObservedRunning = true;
            manualAutoDutyStopPending = false;
            intelligentResumeTerritoryTypeId = 0;
            autoDutyStylistRefreshRequested = false;
            intelligentLevelingPhase = IntelligentLevelingPhase.Idle;
            intelligentTargetDuty = null;
            intelligentGearPlan = [];
            intelligentEquipCursor = 0;
            intelligentFarmTargetPoetics = 0;
            intelligentFarmTargetReached = false;
            intelligentRepairInProgress = false;
            AutoDutyGearStatus = "AutoDuty automatic Leveling restored. AutoDuty will choose Support or Trust according to its level and Trust availability.";
            log.Information("Resumed AutoDuty after the Poetics gear exchange.");
            return true;
        }
        catch (Exception ex)
        {
            AutoDutyGearStatus = "Could not resume AutoDuty. Use /ad resume after checking the AutoDuty window.";
            log.Warning(ex, "Could not dispatch /ad resume after the Poetics gear exchange.");
            return false;
        }
    }

    private void UpdateAutoDutyGearExchange()
    {
        if (configuration.MoogleTomestonePriorityMode)
            return;

        if (intelligentLevelingPhase != IntelligentLevelingPhase.Idle)
            return;

        if (!autoDutyPausedForGearExchange)
            return;

        if (manualAutoDutyStopPending)
        {
            UpdateManualAutoDutyStopHandoff();
            return;
        }

        if (exchangeProfiles.IsGearWorkflowRunning)
            return;

        if (exchangeProfiles.WorkflowOutcome == ExchangeProfileManager.GearWorkflowOutcome.NoWork)
        {
            AutoDutyGearStatus = "No missing checked gear needed a purchase. Resuming AutoDuty.";
            ResumeAutoDutyAfterGearExchange();
            return;
        }

        if (exchangeProfiles.WorkflowOutcome == ExchangeProfileManager.GearWorkflowOutcome.Failed)
        {
            AutoDutyGearStatus = $"Gear exchange failed. Review the exchange status, then resume AutoDuty when ready. {exchangeProfiles.GearWorkflowStatus}";
            return;
        }

        if (exchangeProfiles.WorkflowOutcome != ExchangeProfileManager.GearWorkflowOutcome.Completed)
            return;

        if (!configuration.AutoRefreshGearsetsWithStylist)
        {
            AutoDutyGearStatus = "Gear exchange completed. Equip the new items, then resume AutoDuty.";
            return;
        }

        if (!autoDutyStylistRefreshRequested)
        {
            if (!stylist.TryBeginUpdateAll(out var message))
            {
                AutoDutyGearStatus = $"Gear exchange completed. Equip the new items manually, then resume AutoDuty. {message}";
                return;
            }

            autoDutyStylistRefreshRequested = true;
            AutoDutyGearStatus = stylist.Status;
            return;
        }

        if (stylist.IsUpdatePending)
        {
            AutoDutyGearStatus = stylist.Status;
            return;
        }

        if (stylist.Status.Contains("finished updating gearsets", StringComparison.OrdinalIgnoreCase))
        {
            AutoDutyGearStatus = "Stylist refreshed the gearsets. Resuming AutoDuty Leveling.";
            ResumeAutoDutyAfterGearExchange();
            return;
        }

        AutoDutyGearStatus = $"Check the gearsets, then resume AutoDuty when ready. {stylist.Status}";
    }

    private void UpdateManualAutoDutyStopHandoff()
    {
        var now = DateTime.UtcNow;
        var contentsFinder = ContentsFinder.Instance();
        var queueState = contentsFinder == null
            ? ContentsFinderQueueState.None
            : contentsFinder->QueueInfo.QueueState;

        // If the queue pops into a duty during the stop handoff, do not exchange
        // gear inside the duty. Restore AutoDuty for the current territory instead.
        if (condition[ConditionFlag.BoundByDuty] || queueState == ContentsFinderQueueState.InContent)
        {
            var currentTerritory = clientState.TerritoryType;
            var restartMessage = "Could not restart AutoDuty in the duty that just started.";
            manualAutoDutyStopPending = false;
            if (currentTerritory != 0 && TryRestartAutoDutyLeveling(currentTerritory, out restartMessage))
            {
                autoDutyPausedForGearExchange = false;
                autoDutyStoppedForIntelligentLeveling = false;
                intelligentResumeTerritoryTypeId = 0;
                AutoDutyGearStatus = $"A duty entered during the stop handoff. AutoDuty was restarted for the current duty; no gear exchange was started. {restartMessage}";
            }
            else
            {
                AutoDutyGearStatus = $"A duty entered during the stop handoff. No gear exchange was started and AutoDuty remains stopped. {restartMessage}";
            }
            log.Warning("Cancelled manual gear exchange because a duty entered during AutoDuty stop handoff.");
            return;
        }

        if (queueState != ContentsFinderQueueState.None)
        {
            if (contentsFinder != null &&
                now - lastDutyFinderCancelAttemptUtc >= TimeSpan.FromSeconds(2))
            {
                contentsFinder->QueueInfo.CancelQueue();
                lastDutyFinderCancelAttemptUtc = now;
                log.Information("Requested Duty Finder queue withdrawal during manual AutoDuty gear handoff. Queue state: {QueueState}.", queueState);
            }

            if (now - autoDutyStopRequestedUtc > TimeSpan.FromSeconds(15))
            {
                manualAutoDutyStopPending = false;
                AutoDutyGearStatus = $"AutoDuty stopped, but the Duty Finder queue did not clear ({queueState}). No gear exchange was started. Withdraw the queue manually before retrying.";
                log.Warning("Manual AutoDuty gear exchange timed out waiting for queue withdrawal. Queue state: {QueueState}.", queueState);
                return;
            }

            AutoDutyGearStatus = $"AutoDuty stopped. Waiting for the Duty Finder queue to withdraw ({queueState}); gear exchange has not started.";
            return;
        }

        if (!TryGetAutoDutyStoppedState(out var isStopped, out var isLooping, out var stateMessage))
        {
            if (now - autoDutyStopRequestedUtc > TimeSpan.FromSeconds(15))
            {
                manualAutoDutyStopPending = false;
                AutoDutyGearStatus = $"Could not verify AutoDuty stopped state. No gear exchange was started. {stateMessage}";
            }
            else
            {
                AutoDutyGearStatus = $"Waiting to verify that AutoDuty and its queue helper have stopped. {stateMessage}";
            }
            return;
        }

        if (!isStopped || isLooping)
        {
            if (now - autoDutyStopRequestedUtc > TimeSpan.FromSeconds(8))
            {
                manualAutoDutyStopPending = false;
                AutoDutyGearStatus = "AutoDuty did not confirm its stopped state. No gear exchange was started; use AutoDuty's own controls to verify it is stopped.";
                log.Warning("AutoDuty did not enter its stopped state after the manual gear exchange stop request.");
            }
            else
            {
                AutoDutyGearStatus = "Waiting for AutoDuty route and active queue helper to stop. Gear exchange is blocked.";
            }
            return;
        }

        if (!exchangeProfiles.StartGearExchangeWorkflow(out var message))
        {
            manualAutoDutyStopPending = false;
            AutoDutyGearStatus = $"AutoDuty stopped, but the gear exchange could not start: {message}";
            ResumeAutoDutyAfterGearExchange();
            return;
        }

        manualAutoDutyStopPending = false;
        AutoDutyGearStatus = "AutoDuty and its queue helper are stopped; Duty Finder queue is clear. Exchanging the checked gear. AutoDuty's automatic Support/Trust leveling settings are preserved.";
        log.Information("Started manual Poetics gear exchange only after AutoDuty stop and queue withdrawal were verified.");
    }

    private void UpdateAutomaticLeveling()
    {
        if (configuration.MoogleTomestonePriorityMode)
            return;

        var phaseActive = intelligentLevelingPhase != IntelligentLevelingPhase.Idle;
        if (!phaseActive && !configuration.AutomaticLevelingEnabled)
        {
            automaticLevelingAutoDutyWasObservedRunning = false;
            return;
        }

        if (intelligentLevelingPhase == IntelligentLevelingPhase.Failed)
            return;

        if (!clientState.IsLoggedIn)
        {
            AutomaticLevelingStatus = phaseActive
                ? "Waiting for character login. AutoDuty remains paused until the intelligent workflow can continue."
                : "Waiting for character login.";
            return;
        }

        var now = DateTime.UtcNow;
        if (intelligentLevelingPhase == IntelligentLevelingPhase.Idle)
        {
            if (!configuration.AutoDutyLevelingModeConfirmed)
            {
                automaticLevelingAutoDutyWasObservedRunning = false;
                AutomaticLevelingStatus = "Confirm in this plugin that AutoDuty is configured for Leveling while its loop is active. Poetics Factory will then watch for the Leveling loop to end.";
                return;
            }

            if (now < nextAutomaticLevelingPollUtc)
                return;
            nextAutomaticLevelingPollUtc = now.AddSeconds(3);

            var player = objectTable.LocalPlayer;
            if (player == null)
            {
                AutomaticLevelingStatus = "Waiting for local player data.";
                return;
            }

            var characterLevel = (int)player.Level;
            var jobId = player.ClassJob.RowId;
            var activeJob = exchangeProfiles.Jobs.FirstOrDefault(job => job.Id == jobId);
            if (activeJob == null)
            {
                AutomaticLevelingStatus = $"The active combat job (ID {jobId}) is not available in the game-data catalogue.";
                return;
            }

            if (!TryGetAutoDutyLevelingConfiguration(out var levelingModeMessage))
            {
                AutomaticLevelingStatus = $"Waiting for confirmed AutoDuty Leveling configuration. {levelingModeMessage}";
                return;
            }

            if (!TryGetAutoDutyStoppedState(out var autoDutyStopped, out var autoDutyLooping, out var autoDutyStateMessage))
            {
                AutomaticLevelingStatus = $"Could not read AutoDuty's run state. {autoDutyStateMessage}";
                return;
            }

            if (autoDutyLooping && !automaticLevelingAutoDutyWasObservedRunning)
            {
                // Verify the complete recovery path while AutoDuty is still running,
                // not only after it has naturally stopped. This prevents a one-way
                // handoff if Run/SetConfig becomes unavailable after the stop.
                if (!TryPrepareAutoDutyLevelingRecovery(out var initialRecoveryMessage))
                {
                    AutomaticLevelingStatus = $"AutoDuty is still running, but automatic gear handoff is not armed. {initialRecoveryMessage}";
                    return;
                }

                automaticLevelingAutoDutyWasObservedRunning = true;
                log.Information("Observed active AutoDuty Leveling and preflighted its full stop/recovery IPC path. Natural-stop gear handoff is armed.");
            }
            else if (!autoDutyLooping && !autoDutyStopped)
            {
                AutomaticLevelingStatus = "AutoDuty is transitioning between states. Waiting before evaluating the gear handoff.";
                return;
            }
            else if (autoDutyStopped && !automaticLevelingAutoDutyWasObservedRunning)
            {
                AutomaticLevelingStatus = "Waiting to observe AutoDuty Leveling running. Once its loop ends because the next duty's iLvl requirement is not met, Poetics Factory can take over automatically.";
                return;
            }

            var autoDutyLevelingEnded = autoDutyStopped && !autoDutyLooping;
            var targetDuty = levelingDutyRequirements.FindHighestLevelEligibleDuty(Math.Min(characterLevel + 1, 100));
            if (targetDuty == null)
            {
                AutomaticLevelingStatus = $"Job Lv.{characterLevel} ({activeJob.Name}): no supported next-level AutoDuty Leveling duty requirement is available.";
                return;
            }

            // While inside a duty, FFXIV applies level sync to equipped gear.
            // UIState.CurrentItemLevel therefore reports the sync-capped average,
            // while the Item sheet scan below reads the underlying unsynced item levels.
            // Do not compare those two different representations or build a purchase plan
            // from the duty-synced value. Defer all iLvl evaluation until AutoDuty exits
            // the duty and the Duty Finder queue is clear.
            if (condition[ConditionFlag.BoundByDuty])
            {
                // AutoDuty can complete its Leveling loop while the last registered duty
                // is still active. Keep the handoff pending until that duty exits; never
                // plan gear from the duty-synced average item level.
                intelligentAutoDutyStopWasRequested = false;
                intelligentTargetDuty = targetDuty;
                intelligentGearPlan = [];
                intelligentEquipCursor = 0;
                intelligentEquipAttemptsForCurrentStep = 0;
                intelligentNextActionUtc = DateTime.MinValue;
                intelligentPhaseStartedUtc = now;
                intelligentLevelingPhase = IntelligentLevelingPhase.WaitingForDutyExit;
                AutoDutyGearStatus = $"Waiting to evaluate unsynced gear for {targetDuty.Name}.";
                AutomaticLevelingStatus =
                    $"{targetDuty.Name}: the current duty applies level sync, so the displayed average iLvl {exchangeProfiles.CurrentAverageItemLevel} is temporarily reduced. The plugin will recalculate after the duty ends and sync is removed; no gear will be purchased from the synced value.";
                log.Information(
                    "Intelligent Leveling deferred gear evaluation until after the active duty because the game may be reporting a level-synced average. Target duty {DutyName}, required iLvl {RequiredItemLevel}.",
                    targetDuty.Name, targetDuty.RequiredItemLevel);
                return;
            }

            var currentAverageItemLevel = exchangeProfiles.CurrentAverageItemLevel;
            if (currentAverageItemLevel <= 0)
            {
                AutomaticLevelingStatus = "Waiting for the game to report the currently equipped average item level.";
                return;
            }

            if (currentAverageItemLevel >= targetDuty.RequiredItemLevel)
            {
                AutomaticLevelingStatus = autoDutyLevelingEnded
                    ? $"{activeJob.Name} Lv.{characterLevel} · next duty {targetDuty.Name}: live average iLvl {currentAverageItemLevel} meets the requirement ({targetDuty.RequiredItemLevel}). AutoDuty's Leveling loop has ended, but no Poetics gear exchange is required."
                    : $"{activeJob.Name} Lv.{characterLevel} · next duty {targetDuty.Name}: live average iLvl {currentAverageItemLevel} meets the requirement ({targetDuty.RequiredItemLevel}). AutoDuty continues without an exchange.";
                return;
            }

            if (characterLevel < 50)
            {
                AutomaticLevelingStatus =
                    $"{targetDuty.Name} requires iLvl {targetDuty.RequiredItemLevel}, but Poetics gear upgrades begin at equip level 50. AutoDuty remains in control.";
                return;
            }

            var plan = exchangeProfiles.BuildMinimalGearUpgradePlan(
                characterLevel, activeJob.Abbreviation, targetDuty.RequiredItemLevel);
            if (plan.Count == 0)
            {
                AutomaticLevelingStatus =
                    $"{targetDuty.Name} requires iLvl {targetDuty.RequiredItemLevel}; current average is {currentAverageItemLevel}. {exchangeProfiles.GearPlanDiagnostic} AutoDuty is left running.";
                return;
            }

            if (enabled || resumeAfterGearExchange || autoDutyPausedForGearExchange ||
                exchangeProfiles.IsGearWorkflowRunning)
            {
                AutomaticLevelingStatus = "Waiting for another Poetics Factory workflow to finish before controlling AutoDuty.";
                return;
            }

            try
            {
                // AutoDuty can stop its Leveling loop when it cannot register the next
                // duty because the live average iLvl is too low. If this plugin observed
                // that same Leveling loop running earlier, it can safely adopt the stopped
                // state and take over the gear preparation.
                if (!autoDutyLooping && !autoDutyLevelingEnded)
                {
                    AutomaticLevelingStatus = "AutoDuty has not reached a confirmed Leveling stop state. No gear handoff was started.";
                    return;
                }

                if (!TryPrepareAutoDutyLevelingRecovery(out var recoveryCapabilityMessage))
                {
                    AutomaticLevelingStatus = $"AutoDuty remains in control. {recoveryCapabilityMessage}";
                    return;
                }

                // Do not hand off while the character is inside a duty.
                // At the outside-duty point, the full StopAndReset path is used
                // because /ad pause does not stop AutoDuty's independent QueueHelper.
                intelligentTargetDuty = targetDuty;
                intelligentGearPlan = plan;
                intelligentEquipCursor = 0;
                intelligentEquipAttemptsForCurrentStep = 0;
                intelligentNextActionUtc = DateTime.MinValue;
                intelligentPhaseStartedUtc = now;
                intelligentAutoDutyStopWasRequested = false;
                intelligentLevelingPhase = IntelligentLevelingPhase.WaitingForDutyExit;
                AutoDutyGearStatus = autoDutyLevelingEnded
                    ? $"AutoDuty Leveling ended. Poetics Factory is taking over to prepare gear for {targetDuty.Name}."
                    : $"Intelligent Leveling detected a gear requirement for {targetDuty.Name}.";
                AutomaticLevelingStatus =
                    $"Next duty {targetDuty.Name} requires iLvl {targetDuty.RequiredItemLevel}; live average is {currentAverageItemLevel}. Poetics Factory will stop AutoDuty, upgrade gear, then restore AutoDuty Leveling. AutoDuty will choose Support or Trust using its own level and preference settings.";
                log.Information(
                    "Intelligent Leveling scheduled a safe between-duty AutoDuty handoff for {DutyName}: job level {CharacterLevel}, average iLvl {CurrentItemLevel}, required iLvl {RequiredItemLevel}, planned slots {SlotCount}. AutoDuty's Support/Trust selection remains its own responsibility.",
                    targetDuty.Name, characterLevel, currentAverageItemLevel, targetDuty.RequiredItemLevel, plan.Count);
            }
            catch (Exception ex)
            {
                AutomaticLevelingStatus = "Could not stop AutoDuty safely. No intelligent gear workflow was started.";
                log.Warning(ex, "Intelligent Leveling could not dispatch /ad pause.");
            }

            return;
        }

        switch (intelligentLevelingPhase)
        {
            case IntelligentLevelingPhase.WaitingForDutyExit:
            {
                var contentsFinder = ContentsFinder.Instance();
                var queueState = contentsFinder == null
                    ? ContentsFinderQueueState.None
                    : contentsFinder->QueueInfo.QueueState;

                if (condition[ConditionFlag.BoundByDuty])
                {
                    AutomaticLevelingStatus =
                        $"The current duty is still active ({intelligentTargetDuty?.Name ?? "AutoDuty Leveling"}). Its displayed average may be level-synced; gear will be evaluated only after leaving the duty.";
                    return;
                }

                if (condition[ConditionFlag.BetweenAreas])
                {
                    AutomaticLevelingStatus = "Waiting for the duty transition to finish before pausing AutoDuty.";
                    return;
                }

                if (queueState == ContentsFinderQueueState.InContent)
                {
                    AutomaticLevelingStatus = "A duty has just started. AutoDuty will be allowed to finish it before the gear handoff.";
                    return;
                }

                PauseAutoDutyAtSafeExchangePoint();
                return;
            }

            case IntelligentLevelingPhase.StoppingAutoDuty:
            {
                var contentsFinder = ContentsFinder.Instance();
                var queueState = contentsFinder == null
                    ? ContentsFinderQueueState.None
                    : contentsFinder->QueueInfo.QueueState;

                if (condition[ConditionFlag.BoundByDuty] || queueState == ContentsFinderQueueState.InContent)
                {
                    if (!intelligentAutoDutyStopWasRequested)
                    {
                        AutomaticLevelingStatus = "AutoDuty's Leveling loop had already ended, but a duty is still active. Waiting for that duty to finish before exchanging gear.";
                        return;
                    }

                    // A queue can pop between the last outside-duty check and a Stop
                    // command issued by Poetics Factory. Restart the current territory
                    // so AutoDuty can finish this duty normally.
                    var currentTerritory = clientState.TerritoryType;
                    if (TryRestartAutoDutyLeveling(currentTerritory, out var restartMessage))
                    {
                        autoDutyStoppedForIntelligentLeveling = false;
                        intelligentAutoDutyStopWasRequested = false;
                        autoDutyPausedForGearExchange = false;
                        intelligentResumeTerritoryTypeId = intelligentTargetDuty?.TerritoryTypeId ?? currentTerritory;
                        intelligentLevelingPhase = IntelligentLevelingPhase.WaitingForDutyExit;
                        AutomaticLevelingStatus = $"A duty entered just as AutoDuty was stopping. {restartMessage} Let this duty finish before the gear exchange.";
                        return;
                    }

                    FailIntelligentLeveling(
                        $"A duty entered during the AutoDuty handoff and AutoDuty could not be restarted to finish it. {restartMessage}");
                    return;
                }

                if (condition[ConditionFlag.BetweenAreas])
                {
                    AutomaticLevelingStatus = "AutoDuty's route is stopped. Waiting for the area transition to finish before exchanging gear.";
                    return;
                }

                if (queueState != ContentsFinderQueueState.None)
                {
                    if (now - autoDutyStopRequestedUtc > TimeSpan.FromSeconds(15))
                    {
                        FailIntelligentLeveling(
                            $"AutoDuty has stopped, but the Duty Finder queue did not clear after cancellation (state: {queueState}). No exchange was started; verify the in-game queue before retrying.");
                        return;
                    }

                    if (contentsFinder != null &&
                        (lastDutyFinderCancelAttemptUtc == DateTime.MinValue ||
                         now - lastDutyFinderCancelAttemptUtc >= TimeSpan.FromSeconds(2)))
                    {
                        contentsFinder->QueueInfo.CancelQueue();
                        lastDutyFinderCancelAttemptUtc = now;
                        log.Information("Requested Duty Finder queue cancellation while AutoDuty is stopped. Queue state: {QueueState}.", queueState);
                    }

                    AutomaticLevelingStatus =
                        $"AutoDuty's route and queue helper are stopped. Waiting for the Duty Finder queue to withdraw ({queueState}).";
                    return;
                }

                if (!TryGetAutoDutyStoppedState(out var isStopped, out var isLooping, out var stateMessage))
                {
                    FailIntelligentLeveling($"Could not verify AutoDuty's stopped state. {stateMessage}");
                    return;
                }

                if (!isStopped || isLooping)
                {
                    if (now - autoDutyStopRequestedUtc > TimeSpan.FromSeconds(8))
                    {
                        FailIntelligentLeveling("AutoDuty did not enter its stopped state after the stop request. No vendor workflow was started.");
                        return;
                    }

                    AutomaticLevelingStatus = "Waiting for AutoDuty to stop its route and active queue helper.";
                    return;
                }

                autoDutyPausedForGearExchange = true;
                AutomaticLevelingStatus = "AutoDuty and its active queue helper are stopped. Starting the Poetics gear exchange.";
                log.Information(
                    "Confirmed AutoDuty stopped before Intelligent Leveling exchange. Target duty {DutyName}, territory {TerritoryType}.",
                    intelligentTargetDuty?.Name ?? "Unknown", intelligentResumeTerritoryTypeId);
                StartIntelligentGearExchange();
                return;
            }

            case IntelligentLevelingPhase.Exchanging:
            {
                if (exchangeProfiles.IsGearWorkflowRunning)
                {
                    AutomaticLevelingStatus =
                        $"Exchanging the minimum required gear for {intelligentTargetDuty?.Name}. {exchangeProfiles.GearWorkflowStatus}";
                    return;
                }

                if (exchangeProfiles.WorkflowOutcome == ExchangeProfileManager.GearWorkflowOutcome.Failed)
                {
                    if (exchangeProfiles.RequiredCurrencyShortfall > 0)
                    {
                        StartIntelligentPoeticsFarm();
                        return;
                    }

                    FailIntelligentLeveling(
                        $"Intelligent gear exchange failed; AutoDuty remains paused. {exchangeProfiles.GearWorkflowStatus}");
                    return;
                }

                if (exchangeProfiles.WorkflowOutcome is ExchangeProfileManager.GearWorkflowOutcome.Completed
                    or ExchangeProfileManager.GearWorkflowOutcome.NoWork)
                {
                    intelligentLevelingPhase = IntelligentLevelingPhase.Equipping;
                    intelligentPhaseStartedUtc = now;
                    intelligentNextActionUtc = now;
                    intelligentEquipCursor = 0;
                    intelligentEquipAttemptsForCurrentStep = 0;
                    AutomaticLevelingStatus = "Exchange phase finished. Automatically equipping the selected upgrades and checking the real average iLvl.";
                    AutoDutyGearStatus = AutomaticLevelingStatus;
                    return;
                }

                return;
            }

            case IntelligentLevelingPhase.FarmingPoetics:
                if (!enabled)
                    FailIntelligentLeveling("The Poetics farming loop stopped before reaching the required currency amount. AutoDuty remains paused.");
                return;

            case IntelligentLevelingPhase.Repairing:
            {
                var durability = GetLowestEquippedDurabilityPercent();
                if (now - intelligentRepairStartedUtc < TimeSpan.FromSeconds(2))
                {
                    AutomaticLevelingStatus = $"AutoDuty repair started at {intelligentRepairInitialDurability}% durability. Waiting for gear repair.";
                    return;
                }

                if (durability >= 99)
                {
                    intelligentRepairInProgress = false;
                    intelligentLevelingPhase = IntelligentLevelingPhase.FarmingPoetics;
                    intelligentPhaseStartedUtc = now;
                    if (!Start(intelligentFarmMode))
                    {
                        FailIntelligentLeveling($"Repair completed, but The Porta Decumana farming loop could not resume: {Status}");
                        return;
                    }

                    AutomaticLevelingStatus = $"Gear durability restored to {durability}%. Resumed The Porta Decumana farming.";
                    return;
                }

                if (now - intelligentRepairStartedUtc > TimeSpan.FromMinutes(10))
                {
                    FailIntelligentLeveling($"AutoDuty repair did not reach 99% durability within 10 minutes (currently {durability}%). Check AutoDuty's repair settings and remain paused.");
                    return;
                }

                AutomaticLevelingStatus = durability < 0
                    ? "AutoDuty repair is running. Waiting for equipped durability data."
                    : $"AutoDuty repair is running — lowest equipped durability {durability}%.";
                return;
            }

            case IntelligentLevelingPhase.Equipping:
            {
                if (intelligentEquipCursor >= intelligentGearPlan.Count)
                {
                    intelligentLevelingPhase = IntelligentLevelingPhase.Verifying;
                    intelligentPhaseStartedUtc = now;
                    intelligentNextActionUtc = now.AddSeconds(2);
                    AutomaticLevelingStatus = "All planned equip actions were issued. Waiting for the game to recalculate average item level.";
                    return;
                }

                var step = intelligentGearPlan[intelligentEquipCursor];
                if (exchangeProfiles.IsGearUpgradeEquipped(step))
                {
                    intelligentEquipCursor++;
                    intelligentEquipAttemptsForCurrentStep = 0;
                    intelligentNextActionUtc = now.AddMilliseconds(300);
                    AutomaticLevelingStatus = $"Equipped {intelligentEquipCursor}/{intelligentGearPlan.Count} planned item(s).";
                    return;
                }

                if (now < intelligentNextActionUtc)
                    return;

                exchangeProfiles.RefreshInventory(clientState.IsLoggedIn, force: true);
                if (intelligentEquipAttemptsForCurrentStep >= 3)
                {
                    FailIntelligentLeveling(
                        $"Could not verify equip of Item ID {step.ItemId} in {step.SheetSlotName}. AutoDuty remains paused; inspect the item and gearset.");
                    return;
                }

                if (!exchangeProfiles.TryEquipGearUpgrade(step, out var equipMessage))
                {
                    if (now - intelligentPhaseStartedUtc > TimeSpan.FromSeconds(45))
                        FailIntelligentLeveling($"Automatic equip failed: {equipMessage} AutoDuty remains paused.");
                    else
                        AutomaticLevelingStatus = $"Waiting for planned item {step.ItemId} to appear in inventory. {equipMessage}";
                    return;
                }

                intelligentEquipAttemptsForCurrentStep++;
                intelligentNextActionUtc = now.AddSeconds(2);
                AutomaticLevelingStatus =
                    $"Equipping {intelligentEquipCursor + 1}/{intelligentGearPlan.Count}: {step.SheetSlotName}, iLvl {step.TargetItemLevel}. Waiting for the game to confirm the slot change.";
                return;
            }

            case IntelligentLevelingPhase.Verifying:
            {
                if (now < intelligentNextActionUtc)
                    return;

                var player = objectTable.LocalPlayer;
                var currentLevel = player == null ? 0 : (int)player.Level;
                var activeJob = player == null
                    ? null
                    : exchangeProfiles.Jobs.FirstOrDefault(job => job.Id == player.ClassJob.RowId);
                if (activeJob == null)
                {
                    FailIntelligentLeveling("Could not identify the active job during final iLvl verification. AutoDuty remains paused.");
                    return;
                }

                var latestDuty = levelingDutyRequirements.FindHighestLevelEligibleDuty(Math.Min(currentLevel + 1, 100));
                if (latestDuty != null)
                    intelligentTargetDuty = latestDuty;

                var actualAverage = exchangeProfiles.CurrentAverageItemLevel;
                var requiredAverage = intelligentTargetDuty?.RequiredItemLevel ?? 0;
                if (actualAverage >= requiredAverage && requiredAverage > 0)
                {
                    ResumeAutoDutyAfterIntelligentLeveling(
                        $"Verified average iLvl {actualAverage} meets {intelligentTargetDuty!.Name}'s requirement ({requiredAverage}).");
                    return;
                }

                var nextPlan = exchangeProfiles.BuildMinimalGearUpgradePlan(
                    currentLevel, activeJob.Abbreviation, requiredAverage);
                if (nextPlan.Count == 0)
                {
                    FailIntelligentLeveling(
                        $"After equipping, average iLvl is {actualAverage}, still below {intelligentTargetDuty?.Name}'s requirement ({requiredAverage}). {exchangeProfiles.GearPlanDiagnostic} AutoDuty remains paused.");
                    return;
                }

                intelligentGearPlan = nextPlan;
                intelligentEquipCursor = 0;
                intelligentEquipAttemptsForCurrentStep = 0;
                intelligentPhaseStartedUtc = now;
                AutomaticLevelingStatus =
                    $"Actual average iLvl is {actualAverage}, still below {intelligentTargetDuty?.Name} ({requiredAverage}). Recalculating the smallest additional upgrade plan.";
                StartIntelligentGearExchange();
                return;
            }

            case IntelligentLevelingPhase.Idle:
            case IntelligentLevelingPhase.Failed:
            default:
                return;
        }
    }

    private void PauseAutoDutyAtSafeExchangePoint()
    {
        var player = objectTable.LocalPlayer;
        if (player == null)
        {
            AutomaticLevelingStatus = "Waiting for local player data before preparing the gear exchange.";
            return;
        }

        var characterLevel = (int)player.Level;
        var activeJob = exchangeProfiles.Jobs.FirstOrDefault(job => job.Id == player.ClassJob.RowId);
        if (activeJob == null)
        {
            CancelPendingIntelligentLeveling(
                $"The active combat job (ID {player.ClassJob.RowId}) is not available. AutoDuty remains running; no gear exchange was started.");
            return;
        }

        var targetDuty = levelingDutyRequirements.FindHighestLevelEligibleDuty(Math.Min(characterLevel + 1, 100));
        if (targetDuty == null)
        {
            CancelPendingIntelligentLeveling(
                $"No supported AutoDuty Leveling duty requirement is available for {activeJob.Name} Lv.{characterLevel}. AutoDuty remains running.");
            return;
        }

        var currentAverageItemLevel = exchangeProfiles.CurrentAverageItemLevel;
        if (currentAverageItemLevel <= 0)
        {
            AutomaticLevelingStatus = "Waiting for the game to report the equipped average iLvl before preparing the exchange.";
            return;
        }

        if (currentAverageItemLevel >= targetDuty.RequiredItemLevel)
        {
            CancelPendingIntelligentLeveling(
                $"{activeJob.Name} Lv.{characterLevel}: average iLvl {currentAverageItemLevel} already meets {targetDuty.Name} ({targetDuty.RequiredItemLevel}). AutoDuty continues.");
            return;
        }

        if (characterLevel < 50)
        {
            CancelPendingIntelligentLeveling(
                $"{activeJob.Name} Lv.{characterLevel} is below Poetics gear equip level 50. AutoDuty continues without a gear exchange.");
            return;
        }

        // A duty may grant a level while the player is finishing it. Rebuild the
        // minimum-upgrade plan at the safe exchange point using the latest job level
        // and actual average iLvl, not the values captured before that duty.
        var latestPlan = exchangeProfiles.BuildMinimalGearUpgradePlan(
            characterLevel, activeJob.Abbreviation, targetDuty.RequiredItemLevel);
        if (latestPlan.Count == 0)
        {
            CancelPendingIntelligentLeveling(
                $"{targetDuty.Name} requires iLvl {targetDuty.RequiredItemLevel}; current average is {currentAverageItemLevel}. {exchangeProfiles.GearPlanDiagnostic} AutoDuty continues.");
            return;
        }

        try
        {
            if (!TryGetAutoDutyStoppedState(out var autoDutyIsStopped, out var autoDutyIsLooping, out var autoDutyStateMessage))
            {
                CancelPendingIntelligentLeveling(
                    $"Could not verify AutoDuty before the gear handoff. No exchange was started. {autoDutyStateMessage}");
                return;
            }

            var autoDutyAlreadyStopped = autoDutyIsStopped && !autoDutyIsLooping;
            if (!autoDutyIsLooping &&
                !(autoDutyAlreadyStopped && automaticLevelingAutoDutyWasObservedRunning))
            {
                CancelPendingIntelligentLeveling(
                    "AutoDuty is neither running nor a previously observed Leveling loop that has naturally stopped. No exchange was started.");
                return;
            }

            if (!TryPrepareAutoDutyLevelingRecovery(out var recoveryCapabilityMessage))
            {
                CancelPendingIntelligentLeveling(
                    $"AutoDuty remains running because its automatic Leveling recovery path is unavailable. {recoveryCapabilityMessage}");
                return;
            }

            intelligentTargetDuty = targetDuty;
            intelligentGearPlan = latestPlan;
            intelligentResumeTerritoryTypeId = targetDuty.TerritoryTypeId;
            intelligentEquipCursor = 0;
            intelligentEquipAttemptsForCurrentStep = 0;
            intelligentNextActionUtc = DateTime.MinValue;
            intelligentPhaseStartedUtc = DateTime.UtcNow;
            autoDutyStopRequestedUtc = DateTime.UtcNow;
            lastDutyFinderCancelAttemptUtc = DateTime.MinValue;

            // AutoDuty's public Stop IPC sets Stage.Stopped. That runs StopAndResetALL,
            // which aborts the route TaskManager and stops every ActiveHelper, including
            // the independent QueueHelper Framework.Update task. Unlike /ad pause,
            // this prevents the next duty from being registered while we exchange gear.
            if (autoDutyIsLooping)
            {
                var stop = pluginInterface.GetIpcSubscriber<object>("AutoDuty.Stop");
                if (!stop.HasAction)
                    throw new InvalidOperationException("AutoDuty.Stop IPC is unavailable.");
                stop.InvokeAction();
                intelligentAutoDutyStopWasRequested = true;
                AutomaticLevelingStatus =
                    $"Stopping AutoDuty and its active queue helper before upgrading gear for {targetDuty.Name} (iLvl {targetDuty.RequiredItemLevel}).";
                log.Information("Requested AutoDuty.Stop for an active Leveling loop before gear handoff.");
            }
            else
            {
                intelligentAutoDutyStopWasRequested = false;
                AutomaticLevelingStatus =
                    $"AutoDuty's Leveling loop already ended. Adopting the stopped state and starting the gear handoff for {targetDuty.Name} (iLvl {targetDuty.RequiredItemLevel}).";
                log.Information("Adopted the naturally stopped AutoDuty Leveling loop for gear handoff; no duplicate Stop was sent.");
            }

            autoDutyStoppedForIntelligentLeveling = true;
            autoDutyPausedForGearExchange = true;
            intelligentLevelingPhase = IntelligentLevelingPhase.StoppingAutoDuty;
            AutoDutyGearStatus = AutomaticLevelingStatus;
            log.Information(
                "Intelligent Leveling requested a full AutoDuty stop (including active queue helpers) for {DutyName}: job level {CharacterLevel}, average iLvl {CurrentItemLevel}, required iLvl {RequiredItemLevel}, next territory {TerritoryType}, planned slots {SlotCount}.",
                targetDuty.Name, characterLevel, currentAverageItemLevel, targetDuty.RequiredItemLevel,
                targetDuty.TerritoryTypeId, latestPlan.Count);
        }
        catch (Exception ex)
        {
            CancelPendingIntelligentLeveling(
                "Could not stop AutoDuty safely through its public Stop IPC. No gear exchange was started.");
            log.Warning(ex, "Intelligent Leveling could not dispatch AutoDuty.Stop.");
        }
    }

    private bool TryGetAutoDutyLevelingConfiguration(out string message)
    {
        message = string.Empty;
        try
        {
            var getConfig = pluginInterface.GetIpcSubscriber<string, string>("AutoDuty.GetConfig");
            if (!getConfig.HasFunction)
            {
                message = "AutoDuty.GetConfig IPC is unavailable.";
                return false;
            }

            var autoDutyMode = getConfig.InvokeFunc("Meta.AutoDutyModeEnum");
            var dutyMode = getConfig.InvokeFunc("Meta.DutyModeEnum");
            var isLoopingMode = string.Equals(autoDutyMode, "Looping", StringComparison.OrdinalIgnoreCase);
            var isLevelingDutyMode =
                string.Equals(dutyMode, "Support", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(dutyMode, "Trust", StringComparison.OrdinalIgnoreCase);

            if (!isLoopingMode || !isLevelingDutyMode)
            {
                message = $"AutoDuty must remain configured for Leveling (AutoDutyMode=Looping and DutyMode=Support/Trust). Current values: AutoDutyMode={autoDutyMode}, DutyMode={dutyMode}.";
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            message = $"Could not read AutoDuty's Leveling configuration: {ex.Message}";
            log.Warning(ex, "Could not verify AutoDuty's configured Leveling mode.");
            return false;
        }
    }

    private bool TryPrepareAutoDutyLevelingRecovery(out string message)
    {
        message = string.Empty;
        try
        {
            var stop = pluginInterface.GetIpcSubscriber<object>("AutoDuty.Stop");
            var run = pluginInterface.GetIpcSubscriber<uint, int, bool, object>("AutoDuty.Run");
            var setConfig = pluginInterface.GetIpcSubscriber<string, object, object>("AutoDuty.SetConfig");
            var getConfig = pluginInterface.GetIpcSubscriber<string, string>("AutoDuty.GetConfig");
            var stopped = pluginInterface.GetIpcSubscriber<bool>("AutoDuty.IsStopped");
            var looping = pluginInterface.GetIpcSubscriber<bool>("AutoDuty.IsLooping");
            var contentHasPath = pluginInterface.GetIpcSubscriber<uint, bool>("AutoDuty.ContentHasPath");

            if (!stop.HasAction || !run.HasAction || !setConfig.HasAction ||
                !getConfig.HasFunction || !stopped.HasFunction || !looping.HasFunction ||
                !contentHasPath.HasFunction)
            {
                message = "This AutoDuty installation does not expose all required Stop/Run/SetConfig/GetConfig/status/path IPCs. Update AutoDuty before starting the gear handoff; no stop command was sent.";
                return false;
            }

            var autoDutyMode = getConfig.InvokeFunc("Meta.AutoDutyModeEnum");
            if (!string.Equals(autoDutyMode, "Looping", StringComparison.OrdinalIgnoreCase))
            {
                message = $"AutoDuty is configured as '{autoDutyMode}', not Looping. Select AutoDuty Leveling first; no stop command was sent.";
                return false;
            }

            var autoDutyDutyMode = getConfig.InvokeFunc("Meta.DutyModeEnum");
            if (!string.Equals(autoDutyDutyMode, "Support", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(autoDutyDutyMode, "Trust", StringComparison.OrdinalIgnoreCase))
            {
                message = $"AutoDuty's duty mode is '{autoDutyDutyMode}', not Support/Trust Leveling. No handoff was started.";
                return false;
            }

            var preferTrustText = getConfig.InvokeFunc("Meta.PreferTrustOverSupportLeveling");
            if (!bool.TryParse(preferTrustText, out var preferTrust))
            {
                message = "Could not read AutoDuty's PreferTrustOverSupportLeveling setting. No stop command was sent.";
                return false;
            }

            if (!preferTrust)
            {
                // This is AutoDuty's own switch which makes its Leveling loop prefer
                // Trust after the Support-eligible duties pass level 70. Set it through
                // AutoDuty's config IPC, not by implementing a separate mode selector.
                setConfig.InvokeAction("Meta.PreferTrustOverSupportLeveling", "True");
                preferTrustText = getConfig.InvokeFunc("Meta.PreferTrustOverSupportLeveling");
                if (!bool.TryParse(preferTrustText, out preferTrust) || !preferTrust)
                {
                    message = "AutoDuty's PreferTrustOverSupportLeveling setting could not be enabled. No stop command was sent.";
                    return false;
                }

                log.Information("Enabled AutoDuty Meta.PreferTrustOverSupportLeveling through its public SetConfig IPC.");
            }

            message = "AutoDuty Stop/Run/SetConfig IPCs are available; Looping mode is active and AutoDuty's automatic Trust preference is enabled.";
            return true;
        }
        catch (Exception ex)
        {
            message = $"Could not verify AutoDuty's automatic Leveling recovery capability: {ex.Message}. No stop command was sent.";
            log.Warning(ex, "Could not preflight AutoDuty Leveling recovery IPCs.");
            return false;
        }
    }

    private bool TryGetAutoDutyStoppedState(out bool isStopped, out bool isLooping, out string message)
    {
        isStopped = false;
        isLooping = false;
        message = string.Empty;
        try
        {
            var stopped = pluginInterface.GetIpcSubscriber<bool>("AutoDuty.IsStopped");
            var looping = pluginInterface.GetIpcSubscriber<bool>("AutoDuty.IsLooping");
            if (!stopped.HasFunction || !looping.HasFunction)
            {
                message = "AutoDuty.IsStopped or AutoDuty.IsLooping IPC is unavailable.";
                return false;
            }

            isStopped = stopped.InvokeFunc();
            isLooping = looping.InvokeFunc();
            return true;
        }
        catch (Exception ex)
        {
            message = ex.Message;
            log.Warning(ex, "Could not query AutoDuty stopped/looping state.");
            return false;
        }
    }

    private uint ResolveAutoDutyLevelingBootstrapTerritory(uint fallbackTerritoryTypeId)
    {
        if ((condition[ConditionFlag.BoundByDuty] ||
             (ContentsFinder.Instance() != null &&
              ContentsFinder.Instance()->QueueInfo.QueueState == ContentsFinderQueueState.InContent)) &&
            clientState.TerritoryType != 0)
            return clientState.TerritoryType;

        var player = objectTable.LocalPlayer;
        if (player != null)
        {
            var currentLevelDuty = levelingDutyRequirements.FindHighestLevelEligibleDuty(
                Math.Clamp((int)player.Level, 15, 100));
            if (currentLevelDuty != null && currentLevelDuty.TerritoryTypeId != 0)
                return currentLevelDuty.TerritoryTypeId;
        }

        return fallbackTerritoryTypeId;
    }

    private bool TryRestartAutoDutyLeveling(uint territoryTypeId, out string message)
    {
        message = string.Empty;
        try
        {
            if (!TryPrepareAutoDutyLevelingRecovery(out message))
                return false;

            var stopped = pluginInterface.GetIpcSubscriber<bool>("AutoDuty.IsStopped");
            var looping = pluginInterface.GetIpcSubscriber<bool>("AutoDuty.IsLooping");
            var run = pluginInterface.GetIpcSubscriber<uint, int, bool, object>("AutoDuty.Run");
            var setConfig = pluginInterface.GetIpcSubscriber<string, object, object>("AutoDuty.SetConfig");
            var getConfig = pluginInterface.GetIpcSubscriber<string, string>("AutoDuty.GetConfig");
            var contentHasPath = pluginInterface.GetIpcSubscriber<uint, bool>("AutoDuty.ContentHasPath");

            var isAlreadyLooping = looping.InvokeFunc();
            var isStopped = stopped.InvokeFunc();
            var bootstrapTerritory = ResolveAutoDutyLevelingBootstrapTerritory(territoryTypeId);
            if (bootstrapTerritory == 0 || !contentHasPath.InvokeFunc(bootstrapTerritory))
            {
                message = $"AutoDuty has no known leveling path for the current-level bootstrap territory ({bootstrapTerritory}). AutoDuty remains stopped.";
                return false;
            }

            if (!isAlreadyLooping)
            {
                if (!isStopped)
                {
                    message = "AutoDuty is neither confirmed stopped nor looping. Refusing to dispatch a second Run command.";
                    return false;
                }

                // AutoDuty.Run sets AutoDutyModeEnum=Looping, whose setter clears
                // LevelingModeEnum. Pass a real current-level territory to bootstrap
                // Plugin.Run, then restore the Leveling base mode immediately below.
                run.InvokeAction(bootstrapTerritory, 0, false);
            }

            // IMPORTANT: do this after Run. AutoDuty's public Run IPC clears
            // LevelingModeEnum before invoking Plugin.Run. The special "leveling"
            // SetConfig path restores DutyMode.Support and LevelingMode.Support;
            // AutoDuty's own loop then applies PreferTrustOverSupportLeveling and
            // chooses Trust_Solo when its next duty is above level 70 and Trust can run.
            setConfig.InvokeAction("leveling", "Support");

            var dutyMode = getConfig.InvokeFunc("Meta.DutyModeEnum");
            var trustPreference = getConfig.InvokeFunc("Meta.PreferTrustOverSupportLeveling");
            var isLoopingAfterRestore = looping.InvokeFunc();
            var isStoppedAfterRestore = stopped.InvokeFunc();
            if (!isLoopingAfterRestore || isStoppedAfterRestore)
            {
                message = "AutoDuty Run/Leveling configuration was dispatched, but IsLooping/IsStopped did not confirm an active loop.";
                return false;
            }

            if (!string.Equals(dutyMode, "Support", StringComparison.OrdinalIgnoreCase))
            {
                message = $"AutoDuty restarted, but its base DutyMode is '{dutyMode}' instead of Support. The gear exchange is complete; check AutoDuty's configuration.";
                return false;
            }

            if (!bool.TryParse(trustPreference, out var preferTrust) || !preferTrust)
            {
                message = "AutoDuty restarted, but PreferTrustOverSupportLeveling is not enabled. AutoDuty may remain on Support above level 70.";
                return false;
            }

            message = $"AutoDuty Leveling is running from its current-level duty bootstrap (territory {bootstrapTerritory}). Support is the base mode; AutoDuty retains responsibility for switching to Trust above level 70 when Trust can run.";
            log.Information(
                "Restored AutoDuty automatic Leveling through Run then SetConfig(leveling=Support). Bootstrap territory {TerritoryType}; current loop {AlreadyLooping}; PreferTrustOverSupportLeveling={PreferTrust}.",
                bootstrapTerritory, isAlreadyLooping, preferTrust);
            return true;
        }
        catch (Exception ex)
        {
            message = $"Could not restore AutoDuty automatic Leveling: {ex.Message}";
            log.Warning(ex, "Could not restore AutoDuty automatic Leveling through Run/SetConfig.");
            return false;
        }
    }

    private void CancelPendingIntelligentLeveling(string reason)
    {
        intelligentLevelingPhase = IntelligentLevelingPhase.Idle;
        intelligentTargetDuty = null;
        intelligentGearPlan = [];
        intelligentEquipCursor = 0;
        intelligentEquipAttemptsForCurrentStep = 0;
        autoDutyPausedForGearExchange = false;
        autoDutyStoppedForIntelligentLeveling = false;
        intelligentAutoDutyStopWasRequested = false;
        intelligentResumeTerritoryTypeId = 0;
        nextAutomaticLevelingPollUtc = DateTime.UtcNow.AddSeconds(5);
        AutoDutyGearStatus = reason;
        AutomaticLevelingStatus = reason;
        log.Information("Intelligent Leveling did not take control of AutoDuty: {Reason}", reason);
    }

    private void StartIntelligentGearExchange()
    {
        if (intelligentTargetDuty == null || intelligentGearPlan.Count == 0)
        {
            FailIntelligentLeveling("The intelligent gear plan is empty. AutoDuty remains paused for review.");
            return;
        }

        if (exchangeProfiles.StartIntelligentGearExchangeWorkflow(intelligentGearPlan, out var message))
        {
            intelligentLevelingPhase = IntelligentLevelingPhase.Exchanging;
            intelligentPhaseStartedUtc = DateTime.UtcNow;
            AutomaticLevelingStatus = $"Automatic Poetics exchange started for {intelligentGearPlan.Count} required slot upgrade(s). {message}";
            AutoDutyGearStatus = AutomaticLevelingStatus;
            return;
        }

        if (exchangeProfiles.WorkflowOutcome == ExchangeProfileManager.GearWorkflowOutcome.NoWork)
        {
            intelligentLevelingPhase = IntelligentLevelingPhase.Equipping;
            intelligentPhaseStartedUtc = DateTime.UtcNow;
            intelligentNextActionUtc = DateTime.UtcNow;
            intelligentEquipCursor = 0;
            intelligentEquipAttemptsForCurrentStep = 0;
            AutomaticLevelingStatus = "All required upgrades are already owned. Equipping them without buying duplicates.";
            return;
        }

        if (exchangeProfiles.RequiredCurrencyShortfall > 0)
        {
            StartIntelligentPoeticsFarm();
            return;
        }

        FailIntelligentLeveling($"Could not start the intelligent multi-vendor exchange: {message}");
    }

    private void StartIntelligentPoeticsFarm()
    {
        poeticsBalance.Update(clientState.IsLoggedIn, force: true);
        if (!poeticsBalance.Current.HasValue)
        {
            FailIntelligentLeveling("Poetics balance could not be read. Automatic farming was not started; AutoDuty remains paused.");
            return;
        }

        var current = (int)poeticsBalance.Current.Value;
        var shortfall = exchangeProfiles.RequiredCurrencyShortfall;
        if (shortfall <= 0)
        {
            FailIntelligentLeveling("The exchange stopped without a verified currency shortfall. AutoDuty remains paused for review.");
            return;
        }

        var target = (int)Math.Min(2000L, (long)current + shortfall);
        if (target <= current)
        {
            FailIntelligentLeveling("Poetics is already at the 2,000 cap, but the vendor still reports insufficient spendable currency. Review the reserve or exchange price.");
            return;
        }

        intelligentFarmTargetPoetics = target;
        intelligentFarmMode = configuration.SelectedFarmingMode;
        intelligentFarmTargetReached = false;
        intelligentRepairInProgress = false;
        stopAfterCurrentDuty = false;
        intelligentLevelingPhase = IntelligentLevelingPhase.FarmingPoetics;

        var intelligentFarmModeName = intelligentFarmMode == FarmingMode.NpcSupport
            ? "NPC Duty Support"
            : "Party Duty Finder";
        AutomaticLevelingStatus =
            $"Insufficient Poetics. Automatically farming The Porta Decumana ({intelligentFarmModeName}): current {current}, target {target} after reserve.";
        Status = AutomaticLevelingStatus;
        log.Information(
            "Intelligent Leveling is farming The Porta Decumana for Poetics. Current {Current}, shortfall {Shortfall}, target {Target}, mode {Mode}.",
            current, shortfall, target, intelligentFarmMode);

        if (!Start(intelligentFarmMode))
            FailIntelligentLeveling($"Could not start The Porta Decumana Poetics farming loop: {Status}");
    }

    private void FinishIntelligentPoeticsFarmAndExchange(string reason)
    {
        if (enabled)
        {
            stoppingIntelligentFarmInternally = true;
            Stop(reason);
            stoppingIntelligentFarmInternally = false;
        }

        intelligentFarmTargetReached = true;
        intelligentFarmTargetPoetics = 0;
        stopAfterCurrentDuty = false;
        intelligentRepairInProgress = false;
        intelligentLevelingPhase = IntelligentLevelingPhase.WaitingForDutyExit;
        intelligentPhaseStartedUtc = DateTime.UtcNow;
        AutomaticLevelingStatus = $"{reason} Restarting the verified multi-vendor exchange.";
        StartIntelligentGearExchange();
    }

    private bool TryStartIntelligentRepair(DateTime now)
    {
        var threshold = Math.Clamp(configuration.IntelligentLevelingRepairThresholdPercent, 0, 99);
        if (threshold <= 0)
            return false;

        var durability = GetLowestEquippedDurabilityPercent();
        if (durability < 0 || durability > threshold)
            return false;

        if (!commandManager.Commands.Keys.Any(key =>
                string.Equals(key, "/ad", StringComparison.OrdinalIgnoreCase)))
        {
            FailIntelligentLeveling("AutoDuty's /ad command is unavailable, so automatic repair cannot start. AutoDuty remains paused.");
            return true;
        }

        stoppingIntelligentFarmInternally = true;
        Stop($"Pausing The Porta Decumana loop for automatic repair ({durability}% durability).");
        stoppingIntelligentFarmInternally = false;

        intelligentRepairInitialDurability = durability;
        intelligentRepairStartedUtc = now;
        intelligentRepairInProgress = true;
        intelligentLevelingPhase = IntelligentLevelingPhase.Repairing;
        try
        {
            commandManager.ProcessCommand("/ad repair");
            AutomaticLevelingStatus =
                $"Durability reached {durability}% (repair trigger {threshold}%). Requested AutoDuty's own repair helper; farming will resume after durability verification.";
            log.Information(
                "Intelligent Leveling paused Porta Decumana farming at {Durability}% durability and dispatched /ad repair.",
                durability);
        }
        catch (Exception ex)
        {
            FailIntelligentLeveling("Could not start AutoDuty repair. AutoDuty remains paused.");
            log.Warning(ex, "Intelligent Leveling could not dispatch /ad repair.");
        }

        return true;
    }

    private int GetLowestEquippedDurabilityPercent()
    {
        var inventory = InventoryManager.Instance();
        if (inventory == null)
            return -1;

        var equipped = inventory->GetInventoryContainer(InventoryType.EquippedItems);
        if (equipped == null || !equipped->IsLoaded)
            return -1;

        var minimum = 100f;
        var found = false;
        for (ushort slot = 0; slot < equipped->Size; slot++)
        {
            var item = equipped->Items[slot];
            if (item.ItemId == 0)
                continue;

            found = true;
            minimum = Math.Min(minimum, item.Condition / 300f);
        }

        return found ? Math.Clamp((int)MathF.Floor(minimum), 0, 100) : -1;
    }

    private void ResumeAutoDutyAfterIntelligentLeveling(string reason)
    {
        try
        {
            var player = objectTable.LocalPlayer;
            var latestDuty = player == null
                ? intelligentTargetDuty
                : levelingDutyRequirements.FindHighestLevelEligibleDuty(Math.Min((int)player.Level + 1, 100));
            var territoryTypeId = latestDuty?.TerritoryTypeId ?? intelligentResumeTerritoryTypeId;
            var restartMessage = "Could not determine the next AutoDuty Leveling territory.";
            if (territoryTypeId == 0 || !TryRestartAutoDutyLeveling(territoryTypeId, out restartMessage))
            {
                FailIntelligentLeveling(
                    territoryTypeId == 0
                        ? "Gear requirement passed, but the next AutoDuty Leveling territory could not be determined. AutoDuty remains stopped."
                        : $"Gear requirement passed, but AutoDuty could not be restarted. {restartMessage}");
                return;
            }

            autoDutyPausedForGearExchange = false;
            autoDutyStoppedForIntelligentLeveling = false;
            intelligentAutoDutyStopWasRequested = false;
            automaticLevelingAutoDutyWasObservedRunning = true;
            intelligentResumeTerritoryTypeId = 0;
            automaticLevelingPauseRequested = false;
            automaticLevelingExchangeStarted = false;
            automaticLevelingTargetGearLevel = 0;
            autoDutyStylistRefreshRequested = false;
            intelligentLevelingPhase = IntelligentLevelingPhase.Idle;
            intelligentTargetDuty = null;
            intelligentGearPlan = [];
            intelligentEquipCursor = 0;
            intelligentFarmTargetPoetics = 0;
            intelligentFarmTargetReached = false;
            intelligentRepairInProgress = false;
            AutoDutyGearStatus = "AutoDuty automatic Leveling restored after verified gear upgrades. Support/Trust selection remains controlled by AutoDuty.";
            AutomaticLevelingStatus = reason;
            log.Information("Resumed AutoDuty after Intelligent Leveling verification: {Reason}", reason);
        }
        catch (Exception ex)
        {
            FailIntelligentLeveling("Gear verification passed, but AutoDuty could not be restarted through its Run IPC. AutoDuty remains stopped.");
            log.Warning(ex, "Could not resume AutoDuty after Intelligent Leveling.");
        }
    }

    private void FailIntelligentLeveling(string reason)
    {
        if (enabled)
        {
            stoppingIntelligentFarmInternally = true;
            Stop(reason);
            stoppingIntelligentFarmInternally = false;
        }

        intelligentLevelingPhase = IntelligentLevelingPhase.Failed;
        AutoDutyGearStatus = reason;
        AutomaticLevelingStatus = reason;
        log.Warning("Intelligent Leveling stopped and AutoDuty remains paused: {Reason}", reason);
    }

    public bool Start(FarmingMode mode)
    {
        if (configuration.MoogleTomestonePriorityMode)
        {
            mode = FarmingMode.PartyFinder;
            if (configuration.SelectedFarmingMode != FarmingMode.PartyFinder)
            {
                configuration.SelectedFarmingMode = FarmingMode.PartyFinder;
                saveConfiguration();
            }
        }

        if (exchangeProfiles.IsGearWorkflowRunning)
        {
            Status = "Cannot start farming while the selected-gear exchange workflow is running.";
            return false;
        }

        if (enabled)
        {
            Status = "Automation is already running.";
            return false;
        }

        if (!configuration.RiskAcknowledged)
        {
            Status = "Acknowledge the automation risk notice on the Overview tab before starting.";
            return false;
        }

        if (!clientState.IsLoggedIn)
        {
            Status = "Cannot start while logged out.";
            return false;
        }

        if (condition[ConditionFlag.BetweenAreas])
        {
            Status = "Wait for area loading to finish before starting the loop.";
            return false;
        }

        var contentsFinder = ContentsFinder.Instance();
        var queueState = contentsFinder == null ? ContentsFinderQueueState.None : contentsFinder->QueueInfo.QueueState;
        var gameMain = GameMain.Instance();
        var currentContentId = gameMain == null ? 0 : gameMain->CurrentContentFinderConditionId;
        var currentTerritoryId = clientState.TerritoryType;
        var inDuty = condition[ConditionFlag.BoundByDuty] || queueState == ContentsFinderQueueState.InContent;
        var humanPartyCount = partyList.Count(member => member.ContentId != 0);
        var isPortaDecumana =
            currentContentId == PortaDecumanaContentId ||
            currentTerritoryId == PortaDecumanaTerritoryId;
        var continuingSoloPortaDecumana =
            inDuty &&
            isPortaDecumana &&
            humanPartyCount <= 1;
        var continuingPartyPortaDecumana =
            inDuty &&
            isPortaDecumana &&
            mode == FarmingMode.PartyFinder &&
            humanPartyCount <= 4;
        var continuingPortaDecumana =
            continuingSoloPortaDecumana || continuingPartyPortaDecumana;

        if (inDuty && !continuingPortaDecumana)
        {
            Status = !isPortaDecumana
                ? $"Cannot attach to this duty. Only The Porta Decumana is supported (ContentFinderCondition {currentContentId}, TerritoryType {currentTerritoryId})."
                : mode == FarmingMode.PartyFinder
                    ? $"Cannot attach to The Porta Decumana because the human party size is outside the supported light-party range (0–4; current {humanPartyCount})."
                    : $"Cannot attach to an existing multiplayer duty in NPC Duty Support mode. Select Party Duty Finder to resume a current player-party run (human players {humanPartyCount}).";
            log.Information(
                "Blocked in-duty farming start. Mode {Mode}; ContentFinderCondition {ContentId}; TerritoryType {TerritoryId}; human party members {HumanPartyCount}.",
                mode, currentContentId, currentTerritoryId, humanPartyCount);
            return false;
        }

        if (mode == FarmingMode.NpcSupport && humanPartyCount > 1)
        {
            Status = "Duty Support requires you to leave your current player party first.";
            return false;
        }

        dependencies.Refresh();
        if (!dependencies.AutomationDependenciesReady)
        {
            Status = "Cannot start: a required plugin is unavailable. Check the dependency cards.";
            log.Warning("Start blocked. BossMod: {BossMod}; vnavmesh: {Vnav}; TextAdvance: {TextAdvance}.",
                dependencies.BossModStatus, dependencies.VnavStatus, dependencies.TextAdvanceStatus);
            return false;
        }

        if (!dependencies.TryBeginTextAdvanceControl(out var textAdvanceMessage))
        {
            Status = $"Cannot start: {textAdvanceMessage}";
            return false;
        }

        if (!dependencies.TryEnableCombat(out var combatMessage))
        {
            dependencies.EndTextAdvanceControl();
            Status = $"Cannot start: {combatMessage}";
            return false;
        }

        if (!TrySuppressBossModForApproach(out var suppressionMessage))
        {
            dependencies.RestoreCombat();
            dependencies.EndTextAdvanceControl();
            Status = $"Cannot start safely: {suppressionMessage}";
            log.Warning("Start blocked because BossMod could not be held until the VNAV approach completes: {Reason}", suppressionMessage);
            return false;
        }

        activeMode = mode;
        enabled = true;
        // Every fresh farming run starts a new threshold cycle. A previous cycle's
        // suppression must not hide a balance that is already above the trigger.
        thresholdTriggerSuppressed = false;
        wasInDuty = continuingPortaDecumana;
        dutyCompleted = false;
        stopAfterCurrentDuty = false;
        resumeAfterGearExchange = false;
        commenceClicked = false;
        ResetCommenceRetryState();
        waitingForStylist = false;
        npcRegisterSubmitted = false;
        npcFlowStartedUtc = DateTime.UtcNow;
        lastNpcMenuRequestUtc = DateTime.MinValue;
        lastNpcRegisterAttemptUtc = DateTime.MinValue;
        npcCommenceClickedAtUtc = DateTime.MinValue;
        nextNpcSupportAttemptUtc = DateTime.MinValue;
        lastQueueRequestUtc = DateTime.MinValue;
        requeueAtUtc = DateTime.MinValue;
        leaveAtUtc = DateTime.MinValue;
        lastLeaveAttemptUtc = DateTime.MinValue;
        nextCombatCheckUtc = DateTime.UtcNow.AddSeconds(3);
        entryMessageSendAtUtc = DateTime.MinValue;
        entryMessageSentThisDuty = continuingPortaDecumana;
        ResetBossPhaseState();
        commendation.ResetDuty();

        // Attach to the supported duty already in progress after reconnect/reload.
        // Never queue a second duty or run gearset refresh from inside the instance.
        if (continuingPortaDecumana)
        {
            BeginBossPhaseGate(DateTime.UtcNow, 0, "attached to an existing Porta Decumana duty");
            if (!enabled)
                return false;

            if (!BeginPartyOpeningTankWait(out var openingWaitReason))
            {
                Stop($"Stopped: could not safely restore the current duty's opening gate. {openingWaitReason}");
                return false;
            }
        }

        if (configuration.AutoRefreshGearsetsWithStylist && !continuingPortaDecumana)
        {
            if (!stylist.TryBeginUpdateAll(out var stylistMessage))
            {
                enabled = false;
                dependencies.RestoreCombat();
                dependencies.EndTextAdvanceControl();
                Status = $"Cannot start: {stylistMessage}";
                return false;
            }

            waitingForStylist = true;
            Status = "Waiting for Stylist to finish its gearset update before farming.";
        }
        else if (continuingPartyPortaDecumana)
        {
            Status = "Reattached to the current multiplayer Party Finder run of The Porta Decumana. No new queue will be created.";
        }
        else if (continuingSoloPortaDecumana)
        {
            Status = "Continuing the current solo run of The Porta Decumana.";
        }
        else
        {
            Status = mode == FarmingMode.NpcSupport
                ? "Ready — opening Duty Support for The Porta Decumana."
                : "Ready — queueing The Porta Decumana through Duty Finder.";
        }

        log.Information("{Mode} farming loop started{CurrentDuty}. BossMod: {Message}",
            mode == FarmingMode.NpcSupport ? "NPC Duty Support" : "Party Duty Finder",
            continuingPartyPortaDecumana
                ? " by attaching to the current multiplayer duty"
                : continuingSoloPortaDecumana ? " inside the current solo duty" : string.Empty,
            combatMessage);
        return true;
    }

    public void Stop(string reason)
    {
        // An explicit stop during intelligent Poetics farming must not silently resume AutoDuty.
        resumeAfterGearExchange = false;
        poeticsRetryPurchaseThreshold = 0;
        if (!stoppingIntelligentFarmInternally &&
            intelligentLevelingPhase == IntelligentLevelingPhase.FarmingPoetics)
        {
            intelligentLevelingPhase = IntelligentLevelingPhase.Failed;
            AutomaticLevelingStatus = $"Poetics farming stopped: {reason} AutoDuty remains paused.";
            AutoDutyGearStatus = AutomaticLevelingStatus;
        }

        if (!enabled)
        {
            Status = reason;
            return;
        }

        enabled = false;
        wasInDuty = false;
        dutyCompleted = false;
        entryMessageSendAtUtc = DateTime.MinValue;
        entryMessageSentThisDuty = false;
        dependencies.RequestStopVnav();
        commenceClicked = false;
        ResetCommenceRetryState();
        waitingForStylist = false;
        npcRegisterSubmitted = false;
        lastQueueRequestUtc = DateTime.MinValue;
        requeueAtUtc = DateTime.MinValue;
        leaveAtUtc = DateTime.MinValue;
        lastLeaveAttemptUtc = DateTime.MinValue;
        ResetBossPhaseState();
        dependencies.RestoreCombat();
        dependencies.EndTextAdvanceControl();
        Status = reason;
        log.Information("Automation stopped: {Reason}", reason);
    }

    public void OnDutyCompleted()
    {
        if (!enabled || !wasInDuty || dutyCompleted)
            return;

        MarkDutyCompleted("Dalamud duty completion event");
    }

    public void Update()
    {
        // Unconscious is the game's local-player death condition. While dead inside
        // a duty, suspend every other automation branch until the resurrection prompt
        // is accepted or the player is otherwise revived.
        if (condition[ConditionFlag.BoundByDuty] && condition[ConditionFlag.Unconscious])
        {
            if (configuration.AutoAcceptRaiseEnabled)
                UpdateRaiseAcceptance();
            return;
        }

        nextRaiseAcceptAttemptUtc = DateTime.MinValue;
        raiseAcceptanceDispatched = false;

        if (!configuration.MoogleTomestonePriorityMode)
        {
            UpdateAutoDutyGearExchange();
            UpdateAutomaticLeveling();
        }

        // Moogle priority cancels any pending Poetics exchange handoff. This is also
        // a startup safeguard in case the mode was enabled before a previous handoff
        // completed and the controller was reloaded.
        if (configuration.MoogleTomestonePriorityMode && resumeAfterGearExchange)
        {
            resumeAfterGearExchange = false;
            stopAfterCurrentDuty = false;
            thresholdTriggerSuppressed = false;
            poeticsRetryPurchaseThreshold = 0;
        }

        // Continue monitoring the exchange after farming has released its game controls.
        if (resumeAfterGearExchange)
        {
            if (!clientState.IsLoggedIn)
            {
                Status = "Paused after Poetics threshold — waiting for character login before farming can resume.";
                return;
            }

            if (exchangeProfiles.IsGearWorkflowRunning)
            {
                Status = $"Poetics threshold reached — exchanging checked gear. {exchangeProfiles.GearWorkflowStatus}";
                return;
            }

            var exchangeFinished =
                exchangeProfiles.WorkflowOutcome == ExchangeProfileManager.GearWorkflowOutcome.Completed ||
                exchangeProfiles.WorkflowOutcome == ExchangeProfileManager.GearWorkflowOutcome.NoWork;
            if (exchangeFinished)
            {
                poeticsBalance.Update(clientState.IsLoggedIn, force: true);
                // A completed exchange ends the old threshold cycle. Re-arm now,
                // even when the remaining balance is still above the configured
                // threshold. The missing-gear guard prevents an empty repeat purchase.
                thresholdTriggerSuppressed = false;
                poeticsRetryPurchaseThreshold = 0;
                var mode = resumeFarmingMode;
                resumeAfterGearExchange = false;
                log.Information(
                    "Poetics exchange phase finished; resuming the previous {Mode} farming mode. Current Poetics: {Poetics}.",
                    mode == FarmingMode.NpcSupport ? "NPC Duty Support" : "Party Duty Finder",
                    poeticsBalance.Current?.ToString() ?? "unavailable");

                if (!Start(mode))
                {
                    Status = $"Exchange finished, but farming could not resume automatically: {Status}";
                    log.Warning("Automatic farming resume failed after gear exchange: {Reason}", Status);
                }
                else
                {
                    Status = $"Gear exchange finished. Resumed {mode} farming.";
                }
                return;
            }

            if (exchangeProfiles.WorkflowOutcome == ExchangeProfileManager.GearWorkflowOutcome.Failed &&
                exchangeProfiles.RequiredCurrencyShortfall > 0)
            {
                ResumeFarmingAfterDeferredExchange(
                    $"The next selected item needs {exchangeProfiles.RequiredCurrencyShortfall:N0} more Poetics.",
                    exchangeProfiles.RequiredCurrencyShortfall);
                return;
            }

            if (exchangeProfiles.WorkflowOutcome == ExchangeProfileManager.GearWorkflowOutcome.Failed &&
                (exchangeProfiles.IsDeferredVendorTravelFailure || exchangeProfiles.IsExchangePassExhausted))
            {
                var reason = exchangeProfiles.IsDeferredVendorTravelFailure
                    ? "Lifestream could not complete the next vendor transfer after bounded retries; remaining vendors were deferred."
                    : "Every configured vendor was checked for this exchange pass; unavailable items were deferred to a later cycle.";
                ResumeFarmingAfterDeferredExchange(reason, minimumAdditionalPoetics: 100);
                return;
            }

            Status = $"Farming remains paused because the gear exchange did not complete. {exchangeProfiles.GearWorkflowStatus}";
            return;
        }

        if (!enabled)
            return;

        if (!clientState.IsLoggedIn)
        {
            Status = "Paused — waiting for character login.";
            return;
        }

        if (activeMode == FarmingMode.PartyFinder && condition[ConditionFlag.BoundByDuty])
        {
            var humanPartyCount = partyList.Count(member => member.ContentId != 0);
            skippyIntegration.EnsureSafeForPartyDuty(clientState.IsLoggedIn, true, true, humanPartyCount, out _);
        }

        var now = DateTime.UtcNow;

        if (waitingForStylist)
        {
            if (stylist.IsUpdatePending)
            {
                Status = stylist.Status;
                return;
            }

            waitingForStylist = false;
            if (stylist.Status.Contains("timed out", StringComparison.OrdinalIgnoreCase) ||
                stylist.Status.Contains("IPC failed", StringComparison.OrdinalIgnoreCase))
            {
                Stop($"Stopped: Stylist update could not be verified. {stylist.Status}");
                return;
            }

            Status = activeMode == FarmingMode.NpcSupport
                ? "Stylist update finished — preparing Duty Support."
                : "Stylist update finished — preparing Duty Finder.";
        }

        if (now >= nextCombatCheckUtc)
        {
            if (!dependencies.EnsureCombat(out var reason))
            {
                Stop($"Stopped: BossMod is no longer ready. {reason}");
                return;
            }
            nextCombatCheckUtc = now.AddSeconds(3);
        }

        var contentsFinder = ContentsFinder.Instance();
        var queueState = contentsFinder == null ? ContentsFinderQueueState.None : contentsFinder->QueueInfo.QueueState;

        if (condition[ConditionFlag.BetweenAreas])
        {
            if (activeMode == FarmingMode.PartyFinder && commenceRetryStartedUtc != DateTime.MinValue)
            {
                log.Information("Duty Finder Commence acknowledged by the area transition.");
                ResetCommenceRetryState();
            }

            Status = "Loading area...";
            return;
        }

        var inDuty = condition[ConditionFlag.BoundByDuty] || queueState == ContentsFinderQueueState.InContent;

        // An NPC Support run already in progress is allowed to finish. As soon as the
        // character is safely outside it, replace the NPC loop with Party Duty Finder.
        if (moogleModeSwitchPending && !inDuty && !wasInDuty &&
            queueState == ContentsFinderQueueState.None &&
            !condition[ConditionFlag.InDutyQueue])
        {
            moogleModeSwitchPending = false;
            Stop("Current NPC Duty Support run ended. Switching to Party Duty Finder for Moogle Treasure Trove priority.");
            if (!Start(FarmingMode.PartyFinder))
                Status = $"Moogle priority remains enabled, but Party Duty Finder could not start: {Status}";
            else
                Status = "Moogle Treasure Trove priority active — Party Duty Finder resumed. Poetics gear exchange is disabled.";
            return;
        }

        // The native ready-check addon is the strongest signal that the player has
        // an actionable Commence prompt. Do not rely exclusively on QueueState.Ready
        // or WaitingForDutyFinder: those states can briefly lag behind the visible UI.
        if (activeMode == FarmingMode.PartyFinder &&
            AutoAcceptDutyPop &&
            !inDuty &&
            queueState != ContentsFinderQueueState.Accepted)
        {
            var liveCommenceAddon = gameGui.GetAddonByName<AddonContentsFinderConfirm>("ContentsFinderConfirm", 1);
            if (liveCommenceAddon != null && liveCommenceAddon->IsVisible)
            {
                TryAcceptDutyPop(now);
                return;
            }
        }

        var intelligentFarmActive = intelligentLevelingPhase == IntelligentLevelingPhase.FarmingPoetics;
        if (intelligentFarmActive &&
            intelligentFarmTargetPoetics > 0 &&
            poeticsBalance.Current.HasValue &&
            poeticsBalance.Current.Value >= intelligentFarmTargetPoetics &&
            !stopAfterCurrentDuty)
        {
            stopAfterCurrentDuty = true;
            intelligentFarmTargetReached = true;
            AutomaticLevelingStatus =
                $"Poetics farming target reached ({poeticsBalance.Current.Value}/{intelligentFarmTargetPoetics}). Finishing the current duty before exchanging.";
            log.Information(
                "Intelligent Leveling Poetics target reached at {Current}/{Target}; no further Porta Decumana run will be queued.",
                poeticsBalance.Current.Value, intelligentFarmTargetPoetics);
        }

        // Re-arm only after the verified manual Poetics threshold exchange lowers the balance.
        if (!intelligentFarmActive && thresholdTriggerSuppressed && EffectivePoeticsPurchaseThreshold > 0 &&
            poeticsBalance.Current.HasValue &&
            poeticsBalance.Current.Value < EffectivePoeticsPurchaseThreshold)
        {
            thresholdTriggerSuppressed = false;
            log.Information("Poetics threshold re-armed after balance fell below {Threshold}.",
                EffectivePoeticsPurchaseThreshold);
        }

        // Finish only the duty already queued/in progress after reaching the configured Poetics trigger.
        if (!configuration.MoogleTomestonePriorityMode &&
            !intelligentFarmActive && !stopAfterCurrentDuty && !thresholdTriggerSuppressed &&
            exchangeProfiles.HasMissingSelectedGear &&
            EffectivePoeticsPurchaseThreshold > 0 &&
            poeticsBalance.Current.HasValue &&
            poeticsBalance.Current.Value >= EffectivePoeticsPurchaseThreshold)
        {
            stopAfterCurrentDuty = true;
            thresholdTriggerSuppressed = true;
            Status = $"Poetics threshold reached ({poeticsBalance.Current.Value}/{EffectivePoeticsPurchaseThreshold}). Finishing the current duty, then leaving for automatic gear exchange.";
            log.Information("Poetics purchase threshold reached: {Current}/{Threshold}. No further duty will be queued; the current run will hand off to gear exchange on exit.",
                poeticsBalance.Current.Value, EffectivePoeticsPurchaseThreshold);
        }

        if (stopAfterCurrentDuty && !inDuty && !wasInDuty && queueState == ContentsFinderQueueState.None)
        {
            if (intelligentFarmActive)
                FinishIntelligentPoeticsFarmAndExchange("Poetics target reached. The Porta Decumana loop stopped before another duty.");
            else
                StopFarmingAndStartGearExchange("Poetics purchase trigger reached. Farming stopped before another duty.");
            return;
        }

        // The farm loop pauses between duties to repair instead of queueing with worn gear.
        if (intelligentFarmActive && !inDuty && !wasInDuty &&
            queueState == ContentsFinderQueueState.None && !stopAfterCurrentDuty &&
            TryStartIntelligentRepair(now))
            return;

        if (inDuty)
        {
            if (!wasInDuty)
            {
                wasInDuty = true;
                dutyCompleted = false;
                commenceClicked = false;
                ResetCommenceRetryState();
                npcRegisterSubmitted = false;
                leaveAtUtc = DateTime.MinValue;
                commendation.ResetDuty();
                BeginBossPhaseGate(now, 0, "duty entry");
                if (!enabled)
                    return;
                if (!BeginPartyOpeningTankWait(out var openingWaitReason))
                {
                    Stop($"Stopped: could not safely pause BossMod for the party opening tank wait. {openingWaitReason}");
                    return;
                }
                entryMessageSentThisDuty = false;
                entryMessageSendAtUtc = DateTime.MinValue;
                Status = activeMode == FarmingMode.NpcSupport
                    ? "Duty Support run entered — waiting for party cutscenes before VNAV."
                    : "Party duty entered — waiting for party cutscenes before VNAV.";
                log.Information("Entered The Porta Decumana through {Mode}.",
                    activeMode == FarmingMode.NpcSupport ? "Duty Support" : "Duty Finder");
            }

            UpdateScheduledEntryMessage(now);

            if (activeMode == FarmingMode.PartyFinder && !dutyCompleted && commendation.HasCandidates)
                MarkDutyCompleted("Commendation candidates became available");

            if (dutyCompleted)
                UpdatePostDuty(now);
            else
                UpdateBossPhaseApproach(now);
            return;
        }

        if (wasInDuty)
        {
            wasInDuty = false;
            commendation.ResetDuty();
            if (!dutyCompleted)
            {
                if (moogleModeSwitchPending && configuration.MoogleTomestonePriorityMode)
                {
                    moogleModeSwitchPending = false;
                    Stop("The previous NPC Duty Support run ended without a completion signal. Switching to Party Duty Finder for Moogle Treasure Trove priority.");
                    if (!Start(FarmingMode.PartyFinder))
                        Status = $"Moogle priority remains enabled, but Party Duty Finder could not start: {Status}";
                    return;
                }

                if (stopAfterCurrentDuty)
                {
                    // Some Party Finder clears do not expose a completion event before
                    // the territory transition. Once outside, honor the explicit Poetics
                    // threshold handoff instead of stopping without starting the exchange.
                    log.Warning("Duty exited without a completion signal after the Poetics threshold was reached; handing off to the gear exchange workflow.");
                    if (intelligentFarmActive)
                        FinishIntelligentPoeticsFarmAndExchange("Poetics target reached. The current duty exited without a completion event.");
                    else
                        StopFarmingAndStartGearExchange("Poetics purchase threshold reached. The current duty exited without a completion event.");
                    return;
                }

                Stop("Duty ended without a completion signal. Loop paused to avoid re-queueing after an unexpected exit.");
                return;
            }

            dutyCompleted = false;
            commenceClicked = false;
            ResetCommenceRetryState();
            npcRegisterSubmitted = false;
            StopBossApproachAndHoldForNextDuty();
            if (stopAfterCurrentDuty)
            {
                if (intelligentLevelingPhase == IntelligentLevelingPhase.FarmingPoetics)
                    FinishIntelligentPoeticsFarmAndExchange("Poetics target reached. The current Porta Decumana run finished.");
                else
                    StopFarmingAndStartGearExchange("Poetics purchase trigger reached. Current duty finished; farming will not re-queue.");
                return;
            }
            npcFlowStartedUtc = now;
            lastNpcMenuRequestUtc = DateTime.MinValue;
            lastNpcRegisterAttemptUtc = DateTime.MinValue;
            npcCommenceClickedAtUtc = DateTime.MinValue;
            nextNpcSupportAttemptUtc = DateTime.MinValue;
            leaveAtUtc = DateTime.MinValue;
            lastLeaveAttemptUtc = DateTime.MinValue;
            lastQueueRequestUtc = DateTime.MinValue;
            requeueAtUtc = now.AddSeconds(RequeueDelaySeconds);
            Status = $"Duty completed. Re-queueing in {RequeueDelaySeconds}s.";
            log.Information("The Porta Decumana completed. Next registration attempt in {Delay}s.", RequeueDelaySeconds);
            return;
        }

        if (activeMode == FarmingMode.NpcSupport)
        {
            if (npcRegisterSubmitted)
            {
                if (commenceClicked)
                {
                    if (now - npcCommenceClickedAtUtc > TimeSpan.FromSeconds(75))
                    {
                        Stop("Duty Support commencement was accepted but the duty did not start within 75 seconds.");
                        return;
                    }

                    Status = "Commence accepted — waiting to enter The Porta Decumana.";
                    return;
                }

                if (IsCommenceConfirmationVisible())
                {
                    if (AutoAcceptDutyPop)
                    {
                        Status = "Duty Support registered — accepting the Commence prompt.";
                        TryAcceptDutyPop(now);
                    }
                    else
                    {
                        Status = "Duty Support registered — accept the Commence prompt manually.";
                    }
                    return;
                }

                if (now - lastNpcRegisterAttemptUtc < TimeSpan.FromSeconds(45))
                {
                    Status = "Waiting for Duty Support to open the Commence confirmation.";
                    return;
                }

                npcRegisterSubmitted = false;
                commenceClicked = false;
                npcFlowStartedUtc = now;
                lastNpcMenuRequestUtc = DateTime.MinValue;
                Status = "Duty Support did not open a confirmation. Retrying registration.";
                log.Warning("Duty Support registration confirmation did not appear within 45 seconds; retrying.");
            }

            if (requeueAtUtc > now)
            {
                var remaining = Math.Max(0, (int)Math.Ceiling((requeueAtUtc - now).TotalSeconds));
                Status = $"Re-queueing in {remaining}s.";
                return;
            }

            QueueNpcSupport(now);
            return;
        }

        if (queueState == ContentsFinderQueueState.Ready || condition[ConditionFlag.WaitingForDutyFinder])
        {
            if (activeMode == FarmingMode.PartyFinder)
            {
                var humanPartyCount = partyList.Count(member => member.ContentId != 0);
                skippyIntegration.EnsureSafeForPartyDuty(
                    clientState.IsLoggedIn,
                    true,
                    true,
                    humanPartyCount,
                    out var skippyMessage);
                if (skippyIntegration.IsPublicDutySafetyRequired && !skippyIntegration.IsSafeForPublicDuty)
                {
                    Status = $"Waiting for Skippy cutscene safety before commencing the multiplayer duty. {skippyMessage}";
                    return;
                }
            }

            if (AutoAcceptDutyPop)
            {
                Status = "Duty matched — waiting for the commence button.";
                TryAcceptDutyPop(now);
            }
            else
            {
                Status = "Duty matched — accept manually.";
            }
            return;
        }

        if (queueState is ContentsFinderQueueState.Pending or ContentsFinderQueueState.Queued or ContentsFinderQueueState.Accepted
            || condition[ConditionFlag.InDutyQueue])
        {
            if (activeMode == FarmingMode.PartyFinder && queueState == ContentsFinderQueueState.Accepted &&
                commenceRetryStartedUtc != DateTime.MinValue)
            {
                log.Information("Duty Finder acknowledged Commence with queue state Accepted after {Attempts} click attempt(s).", commenceRetryAttempts);
                ResetCommenceRetryState();
            }

            commenceClicked = false;
            Status = queueState == ContentsFinderQueueState.Accepted
                ? "Accepted — waiting to enter the duty."
                : "Queued for The Porta Decumana.";
            lastQueueRequestUtc = DateTime.MinValue;
            return;
        }

        if (requeueAtUtc > now)
        {
            var remaining = Math.Max(0, (int)Math.Ceiling((requeueAtUtc - now).TotalSeconds));
            Status = $"Re-queueing in {remaining}s.";
            return;
        }

        if (lastQueueRequestUtc != DateTime.MinValue && now - lastQueueRequestUtc < TimeSpan.FromSeconds(20))
        {
            Status = "Queue request sent — waiting for Duty Finder.";
            return;
        }

        QueuePortaDecumana(now);
    }

    private void ResumeFarmingAfterDeferredExchange(string reason, int minimumAdditionalPoetics)
    {
        poeticsBalance.Update(clientState.IsLoggedIn, force: true);
        if (!poeticsBalance.Current.HasValue)
        {
            Status = $"{reason} Farming could not resume because the current Poetics balance could not be read safely.";
            log.Warning("Could not resume farming after a deferred gear exchange because the Poetics balance is unavailable.");
            return;
        }

        const long poeticsCurrencyCap = 2000;
        var currentPoetics = (long)poeticsBalance.Current.Value;
        var configuredThreshold = configuration.PoeticsPurchaseThreshold;
        var requestedRetryTarget = Math.Max(
            (long)configuredThreshold,
            currentPoetics + Math.Max(1, minimumAdditionalPoetics));
        var cannotReachHigherRetryTarget =
            configuredThreshold <= 0 ||
            currentPoetics >= poeticsCurrencyCap ||
            requestedRetryTarget > poeticsCurrencyCap;

        poeticsRetryPurchaseThreshold = cannotReachHigherRetryTarget
            ? 0
            : (int)requestedRetryTarget;
        thresholdTriggerSuppressed = false;
        var mode = resumeFarmingMode;
        resumeAfterGearExchange = false;

        log.Warning(
            "Deferring the unfinished gear exchange and resuming {Mode} farming. Reason: {Reason}; current Poetics {Current}; configured threshold {ConfiguredThreshold}; retry target {RetryTarget}; suppress until balance falls below threshold={Suppress}.",
            mode, reason, currentPoetics, configuredThreshold,
            cannotReachHigherRetryTarget ? poeticsCurrencyCap : requestedRetryTarget,
            cannotReachHigherRetryTarget);

        if (!Start(mode))
        {
            Status = $"{reason} Could not resume {mode} farming automatically: {Status}";
            log.Warning("Automatic farming resume after a deferred gear exchange failed: {Reason}", Status);
            return;
        }

        // Start() initializes a fresh farming cycle. If the currency is already at
        // the cap or the next safe retry target cannot be reached, suppress an
        // immediate vendor retry loop while still allowing the duty farm to continue.
        if (cannotReachHigherRetryTarget)
        {
            poeticsRetryPurchaseThreshold = 0;
            thresholdTriggerSuppressed = true;
            Status = $"{reason} Resumed {mode} farming. Automatic exchange retry is held until Poetics falls below the configured trigger because no higher safe retry target is available within the {poeticsCurrencyCap:N0} cap.";
        }
        else
        {
            Status = $"{reason} Resumed {mode} farming. The remaining selected gear will be retried when Poetics reaches {requestedRetryTarget:N0}.";
        }
    }

    private void StopFarmingAndStartGearExchange(string reason)
    {
        if (configuration.MoogleTomestonePriorityMode)
        {
            stopAfterCurrentDuty = false;
            thresholdTriggerSuppressed = false;
            poeticsRetryPurchaseThreshold = 0;
            resumeAfterGearExchange = false;
            Status = "Moogle Treasure Trove priority is active. Skipping Poetics gear exchange and continuing Party Duty Finder.";
            if (!enabled)
                Start(FarmingMode.PartyFinder);
            log.Information("Skipped a Poetics gear handoff because Moogle Treasure Trove priority is enabled.");
            return;
        }

        resumeFarmingMode = activeMode;
        Stop(reason);
        resumeAfterGearExchange = true;

        if (!exchangeProfiles.StartGearExchangeWorkflow(out var message))
        {
            if (exchangeProfiles.WorkflowOutcome == ExchangeProfileManager.GearWorkflowOutcome.NoWork)
            {
                // No checked items remain missing. Keep the cycle alive: Update()
                // consumes the NoWork outcome and resumes the previous farming mode.
                Status = $"{reason} No checked Poetics gear remains missing. Returning to the previous farming mode.";
                log.Information("Poetics threshold reached with no missing checked gear; resuming the previous farming mode instead of pausing.");
                return;
            }

            Status = $"{reason} Farming remains paused because automatic gear exchange could not start: {message}";
            log.Warning("Poetics trigger reached, but the multi-vendor gear exchange workflow did not start; farming remains paused: {Reason}", message);
            return;
        }

        Status = $"{reason} {message}";
        log.Information("Poetics trigger reached; started the selected multi-vendor gear exchange workflow. Farming will resume after verified completion.");
    }

    private void QueueNpcSupport(DateTime now)
    {
        if (now < nextNpcSupportAttemptUtc)
            return;

        nextNpcSupportAttemptUtc = now.AddMilliseconds(500);

        if (now - npcFlowStartedUtc > TimeSpan.FromSeconds(75))
        {
            Stop("Duty Support did not become ready within 75 seconds. Check that The Porta Decumana is unlocked and available in the Duty Support menu.");
            return;
        }

        var agent = AgentDawnStory.Instance();
        if (agent == null)
        {
            Status = "Duty Support agent is not available yet.";
            return;
        }

        if (!agent->IsAddonReady() || agent->Data == null)
        {
            if (now - lastNpcMenuRequestUtc >= TimeSpan.FromSeconds(5))
            {
                var rapture = RaptureAtkModule.Instance();
                if (rapture == null)
                {
                    Status = "Cannot open Duty Support: game UI module is unavailable.";
                    return;
                }

                rapture->OpenDawnStory(PortaDecumanaContentId);
                lastNpcMenuRequestUtc = now;
                Status = "Opening the Duty Support selection menu...";
                log.Information("Requested the Duty Support menu for ContentFinderCondition {Id}.", PortaDecumanaContentId);
            }
            return;
        }

        var selectedIndex = agent->Data->ContentData.SelectedContentEntry;
        var entryCount = agent->Data->ContentData.ContentEntryCount;
        if (selectedIndex >= entryCount || selectedIndex >= 80)
        {
            Status = "Duty Support menu is loading its duty list...";
            return;
        }

        var selectedDutyId = agent->Data->ContentData.ContentEntries[selectedIndex].ContentFinderConditionId;
        if (selectedDutyId != PortaDecumanaContentId)
        {
            if (now - lastNpcMenuRequestUtc >= TimeSpan.FromSeconds(2))
            {
                var rapture = RaptureAtkModule.Instance();
                if (rapture == null)
                {
                    Status = "Cannot select The Porta Decumana: game UI module is unavailable.";
                    return;
                }

                rapture->OpenDawnStory(PortaDecumanaContentId);
                lastNpcMenuRequestUtc = now;
                Status = "Selecting The Porta Decumana in Duty Support...";
            }
            return;
        }

        if (now - lastNpcRegisterAttemptUtc < TimeSpan.FromSeconds(10))
            return;

        agent->RegisterForDuty();
        npcRegisterSubmitted = true;
        lastNpcRegisterAttemptUtc = now;
        Status = "Registered for The Porta Decumana — waiting for the Commence prompt.";
        log.Information("Submitted Duty Support registration for The Porta Decumana.");
    }

    private bool IsCommenceConfirmationVisible()
    {
        var addon = gameGui.GetAddonByName<AddonContentsFinderConfirm>("ContentsFinderConfirm", 1);
        return addon != null && addon->IsReady && addon->IsVisible && addon->CommenceButton != null;
    }

    private void MarkDutyCompleted(string source)
    {
        if (dutyCompleted)
            return;

        dutyCompleted = true;
        leaveAtUtc = DateTime.UtcNow.AddSeconds(ExitDelaySeconds);
        entryMessageSendAtUtc = DateTime.MinValue;
        if (activeMode == FarmingMode.PartyFinder)
            SendConfiguredPartyMessage(CompletionMessageEnabled, CompletionMessage, "duty-completion");
        StopBossApproachAndHoldForNextDuty();
        Status = AutoLeaveAfterDuty || stopAfterCurrentDuty
            ? $"Duty complete — leaving in {ExitDelaySeconds}s."
            : "Duty complete — waiting for manual exit.";
        log.Information("Duty completion detected from {Source}.", source);
    }

    private void UpdatePostDuty(DateTime now)
    {
        if (activeMode == FarmingMode.PartyFinder && AutoCommendationEnabled && !commendation.VotedThisDuty && commendation.HasCandidates)
        {
            if (commendation.TryVote(out var voteMessage))
                log.Information("Automatic commendation confirmed: {Message}.", voteMessage);
            else if (!string.IsNullOrWhiteSpace(voteMessage))
                log.Debug("Automatic commendation status: {Message}.", voteMessage);
        }

        // A reached Poetics threshold must hand over to the vendor workflow.
        // Do not let the optional manual-leave preference strand an automatic farm.
        if (!AutoLeaveAfterDuty && !stopAfterCurrentDuty)
        {
            Status = "Duty complete — waiting for manual exit.";
            return;
        }

        if (leaveAtUtc == DateTime.MinValue)
            leaveAtUtc = now.AddSeconds(ExitDelaySeconds);

        if (now < leaveAtUtc)
        {
            var remaining = Math.Max(0, (int)Math.Ceiling((leaveAtUtc - now).TotalSeconds));
            Status = $"Duty complete — leaving in {remaining}s.";
            return;
        }

        if (condition[ConditionFlag.InCombat] || condition[ConditionFlag.WatchingCutscene])
        {
            Status = "Leave timer elapsed — waiting for combat/cutscene to finish.";
            return;
        }

        if (now - lastLeaveAttemptUtc < TimeSpan.FromSeconds(2))
            return;

        lastLeaveAttemptUtc = now;
        if (GameMain.ExecuteCommand(819))
        {
            Status = "Leave request sent — waiting for duty exit.";
            return;
        }

        Status = "Game did not accept the leave request — retrying.";
        log.Warning("GameMain.ExecuteCommand(819) failed; duty leave will be retried.");
    }

    private void UpdateBossPhaseApproach(DateTime now)
    {
        var humanPartyCount = partyList.Count(member => member.ContentId != 0);
        skippyIntegration.EnsureSafeForPartyDuty(
            clientState.IsLoggedIn,
            activeMode == FarmingMode.PartyFinder,
            condition[ConditionFlag.BoundByDuty],
            humanPartyCount,
            out var skippySafetyMessage);

        // This gate runs before any Boss target lock or VNAV request. It may
        // release only the temporary global-AI pause after tank departure; the
        // existing action/movement gates remain active until the normal handoff.
        if (!UpdatePartyOpeningTankWait())
            return;

        if (skippyIntegration.IsPublicDutySafetyRequired && !skippyIntegration.IsSafeForPublicDuty)
        {
            if (!TrySuppressBossModForApproach(out var suppressMessage))
            {
                Stop($"Stopped: could not pause BossMod while Skippy safety was unavailable. {suppressMessage}");
                return;
            }

            Status = $"Waiting for Skippy public-party cutscene safety. {skippySafetyMessage}";
            return;
        }

        var partyState = ReadPartyCutsceneState();
        if (!partyState.IsReady)
        {
            if (!TrySuppressBossModForApproach(out var reason))
            {
                Stop($"Stopped: could not pause BossMod while party state was unavailable. {reason}");
                return;
            }

            Status = "Waiting for the game's party-member cutscene state...";
            return;
        }

        partyMemberCount = partyState.PlayerCount;
        partyMembersInCutscene = partyState.InCutsceneCount;
        if (condition[ConditionFlag.WatchingCutscene])
            partyMembersInCutscene = Math.Max(1, partyMembersInCutscene);

        if (partyMembersInCutscene > 0)
        {
            if (portaPhaseOneTransitionObserved && !portaPhaseTwoActive)
                portaIntermissionPending = true;

            if (phaseApproachUnlocked)
                BeginBossPhaseGate(now, phaseBossTargetId, "party cutscene detected");
            else
                lastPartyCutsceneUtc = now;

            if (!TrySuppressBossModForApproach(out var reason))
            {
                Stop($"Stopped: could not pause BossMod while party cutscenes were playing. {reason}");
                return;
            }

            Status = $"Waiting for party cutscenes: {partyMembersInCutscene}/{partyMemberCount} player(s) still watching.";
            return;
        }

        var boss = FindBossCandidate();
        if (boss == null)
        {
            if (portaPhaseOneTransitionObserved && !portaPhaseTwoActive)
                portaIntermissionPending = true;

            if (!TrySuppressBossModForApproach(out var reason))
            {
                Stop($"Stopped: could not pause BossMod while waiting for the Boss. {reason}");
                return;
            }

            if (phaseApproachUnlocked)
            {
                if (bossMissingSinceUtc == DateTime.MinValue)
                    bossMissingSinceUtc = now;

                if (now - bossMissingSinceUtc >= TimeSpan.FromSeconds(1.5))
                    BeginBossPhaseGate(now, 0, "Boss target disappeared");
            }

            Status = "Waiting for a targetable Boss...";
            return;
        }

        bossMissingSinceUtc = DateTime.MinValue;
        TrackPortaDecumanaPhase(boss);
        if (phaseBossTargetId != boss.GameObjectId)
            BeginBossPhaseGate(now, boss.GameObjectId, "new Boss phase target");

        if (!phaseApproachUnlocked)
        {
            if (!TrySuppressBossModForApproach(out var reason))
            {
                Stop($"Stopped: could not pause BossMod before the VNAV approach. {reason}");
                return;
            }

            var minimumWaitComplete = now - phaseWaitStartedUtc >= PhaseMinimumWait;
            var cutsceneClear = now - lastPartyCutsceneUtc >= CutsceneClearGrace;
            if (!minimumWaitComplete || !cutsceneClear)
            {
                var minimumRemaining = Math.Max(0, (int)Math.Ceiling((PhaseMinimumWait - (now - phaseWaitStartedUtc)).TotalSeconds));
                var clearRemaining = Math.Max(0, (int)Math.Ceiling((CutsceneClearGrace - (now - lastPartyCutsceneUtc)).TotalSeconds));
                Status = $"Party cutscenes clear — stabilizing before VNAV (phase wait {minimumRemaining}s, clear {clearRemaining}s).";
                return;
            }

            phaseApproachUnlocked = true;
            if (activeMode == FarmingMode.PartyFinder && !entryMessageSentThisDuty &&
                entryMessageSendAtUtc == DateTime.MinValue)
                ScheduleEntryMessage(now);

            log.Information("Party cutscene gate cleared for Boss {Name} (ObjectId {ObjectId}); VNAV approach may begin.",
                boss.Name.TextValue, boss.GameObjectId);
        }

        LockBossTarget(boss);
        UpdateVnavBossApproach(now, boss);
        UpdateAutomaticMeleeLimitBreak(now, boss);
    }

    private bool BeginPartyOpeningTankWait(out string message)
    {
        message = string.Empty;
        partyOpeningWaitPending = false;
        partyOpeningAiPaused = false;
        partyOpeningTankTrackingArmed = false;
        partyOpeningTankInitialPositionCaptured = false;
        partyOpeningTankObjectId = 0;
        partyOpeningTankInitialPosition = Vector3.Zero;

        // NPC Duty Support retains its existing cutscene/phase gate unchanged.
        if (activeMode != FarmingMode.PartyFinder)
            return true;

        var player = objectTable.LocalPlayer;
        if (player != null && player.ClassJob.Value.Role == 1)
        {
            // The tank's own character does not enter the non-tank opening wait.
            return dependencies.SetOpeningAiPaused(false, out message);
        }

        partyOpeningWaitPending = true;
        if (!dependencies.SetOpeningAiPaused(true, out message))
        {
            partyOpeningWaitPending = false;
            return false;
        }

        partyOpeningAiPaused = true;
        Status = player == null
            ? "Waiting for local player data before checking the party opening barrier."
            : "Waiting for the opening barrier; BossMod global AI and VBM AI auto-target are paused.";
        log.Information(
            "Party Finder non-tank opening gate armed. BossMod global AI and the separate VBM AI auto-target preset are paused until the party tank engages and advances.");
        return true;
    }

    private bool UpdatePartyOpeningTankWait()
    {
        if (!partyOpeningWaitPending || activeMode != FarmingMode.PartyFinder)
            return true;

        var player = objectTable.LocalPlayer;
        if (player == null)
        {
            Status = "Waiting for local player data before checking the party opening barrier.";
            return false;
        }

        if (player.ClassJob.Value.Role == 1)
        {
            if (partyOpeningAiPaused && !dependencies.SetOpeningAiPaused(false, out var resumeForTankMessage))
            {
                Stop($"Stopped: BossMod could not be restored for the tank role. {resumeForTankMessage}");
                return false;
            }

            partyOpeningAiPaused = false;
            partyOpeningWaitPending = false;
            partyOpeningTankTrackingArmed = false;
            partyOpeningTankInitialPositionCaptured = false;
            Status = "Tank role detected — normal Boss approach gate.";
            return true;
        }

        if (!partyOpeningAiPaused)
        {
            if (!dependencies.SetOpeningAiPaused(true, out var pauseMessage))
            {
                Stop($"Stopped: BossMod could not be paused for the party opening tank wait. {pauseMessage}");
                return false;
            }

            partyOpeningAiPaused = true;
        }

        var partyTank = objectTable
            .OfType<IPlayerCharacter>()
            .Where(member => member.GameObjectId != player.GameObjectId && member.ClassJob.Value.Role == 1)
            .OrderBy(member => Vector3.DistanceSquared(member.Position, player.Position))
            .FirstOrDefault();

        if (partyTank == null)
        {
            Status = "Waiting for the party tank to appear";
            return false;
        }

        var boss = FindBossCandidate();
        if (boss != null && targetManager.Target?.GameObjectId == boss.GameObjectId)
        {
            targetManager.Target = null;
            lastForcedBossTargetId = 0;
        }

        if (!partyOpeningTankTrackingArmed)
        {
            // Match Guildhest Looper's verified signal: the tank entering combat
            // or the Boss targeting it confirms that the opening barrier has cleared.
            var tankHasEngaged =
                partyTank.StatusFlags.HasFlag(StatusFlags.InCombat) ||
                (boss != null && boss.TargetObjectId == partyTank.GameObjectId);

            if (!tankHasEngaged)
            {
                Status = "Waiting for the opening barrier to clear before tracking the party tank";
                return false;
            }

            partyOpeningTankTrackingArmed = true;
            partyOpeningTankObjectId = partyTank.GameObjectId;
            partyOpeningTankInitialPosition = partyTank.Position;
            partyOpeningTankInitialPositionCaptured = true;
            log.Information(
                "Opening barrier clear confirmed by party tank engagement. Started tracking tank {Name} from position ({X:F2}, {Y:F2}, {Z:F2}).",
                partyTank.Name.TextValue,
                partyTank.Position.X,
                partyTank.Position.Y,
                partyTank.Position.Z);
            Status = "Opening barrier cleared; tracking party tank movement";
            return false;
        }

        if (!partyOpeningTankInitialPositionCaptured || partyOpeningTankObjectId != partyTank.GameObjectId)
        {
            partyOpeningTankObjectId = partyTank.GameObjectId;
            partyOpeningTankInitialPosition = partyTank.Position;
            partyOpeningTankInitialPositionCaptured = true;
            log.Information("Reacquired party tank {Name} for opening movement tracking.", partyTank.Name.TextValue);
        }

        var tankDisplacement = Vector3.Distance(partyTank.Position, partyOpeningTankInitialPosition);
        var tankHasAdvanced = false;
        if (boss != null)
        {
            var tankBossDistance = Vector3.Distance(partyTank.Position, boss.Position);
            var playerBossDistance = Vector3.Distance(player.Position, boss.Position);
            tankHasAdvanced =
                tankDisplacement >= 1.25f ||
                tankBossDistance + 1.5f < playerBossDistance ||
                tankBossDistance <= boss.HitboxRadius + 6f;
        }
        else
        {
            tankHasAdvanced = tankDisplacement >= 1.25f;
        }

        if (!tankHasAdvanced)
        {
            Status = "Waiting for the party tank to start moving";
            return false;
        }

        // Restore the AI preset/global AI, but keep attacks disabled while the
        // existing VNAV or party cutscene gate still owns the action handoff.
        if (!dependencies.SetOpeningAiPaused(false, out var resumeMessage))
        {
            Status = $"Party tank advanced, but BossMod AI could not be resumed: {resumeMessage}";
            log.Warning("Party tank departure was detected, but BossMod opening AI could not be resumed: {Reason}", resumeMessage);
            return false;
        }

        partyOpeningAiPaused = false;
        partyOpeningWaitPending = false;
        Status = "Party tank started moving; beginning Boss approach";
        log.Information(
            "Party tank {Name} advanced ({Displacement:F1}y from the post-barrier baseline); restored BossMod global AI and VBM AI. Existing cutscene/action/movement gates remain active until the normal VNAV handoff.",
            partyTank.Name.TextValue,
            tankDisplacement);
        return true;
    }

    private PartyCutsceneState ReadPartyCutsceneState()
    {
        var localInCutscene = IsLocalPlayerInCutscene();
        var manager = GroupManager.Instance();

        // Duty Support is not represented as a normal player party in GroupManager.
        // BossMod uses PlayerState/ConditionFlags for the local player in this mode because
        // GetPartyMemberByEntityId returns null even for the local player.
        if (manager == null)
            return activeMode == FarmingMode.NpcSupport
                ? new PartyCutsceneState(true, 1, localInCutscene ? 1 : 0)
                : default;

        var group = manager->GetGroup(false);
        if (group == null)
            return activeMode == FarmingMode.NpcSupport
                ? new PartyCutsceneState(true, 1, localInCutscene ? 1 : 0)
                : default;

        var memberCount = Math.Clamp((int)group->MemberCount, 0, 8);
        if (memberCount == 0)
        {
            // NPC Duty Support contains one human player and NPC companions, not a player
            // group. Falling back to the local player's event flags prevents a permanent gate.
            return activeMode == FarmingMode.NpcSupport
                ? new PartyCutsceneState(true, 1, localInCutscene ? 1 : 0)
                : default;
        }

        var playerCount = 0;
        var inCutsceneCount = 0;
        var localMemberFound = false;
        var localContentId = 0UL;
        var playerState = PlayerState.Instance();
        if (playerState != null && playerState->IsLoaded)
            localContentId = playerState->ContentId;

        for (var i = 0; i < memberCount; i++)
        {
            var member = group->GetPartyMemberByIndex(i);
            if (member == null || member->ContentId == 0)
                continue;

            playerCount++;
            var isLocalPlayer = localContentId != 0 && member->ContentId == localContentId;
            if (isLocalPlayer)
                localMemberFound = true;

            if ((member->Flags & PartyMemberInCutsceneFlag) != 0 ||
                (isLocalPlayer && localInCutscene))
                inCutsceneCount++;
        }

        // The local character may not yet have a GroupManager slot while the instance is
        // initializing. Account for it separately so the local cutscene state is never lost.
        if (!localMemberFound)
        {
            playerCount++;
            if (localInCutscene)
                inCutsceneCount++;
        }

        return new PartyCutsceneState(playerCount > 0, playerCount, inCutsceneCount);
    }

    private bool IsLocalPlayerInCutscene()
    {
        return condition[ConditionFlag.OccupiedInCutSceneEvent] ||
               condition[ConditionFlag.WatchingCutscene] ||
               condition[ConditionFlag.WatchingCutscene78] ||
               condition[ConditionFlag.Occupied33] ||
               condition[ConditionFlag.OccupiedInQuestEvent];
    }


    private void TrackPortaDecumanaPhase(IBattleNpc boss)
    {
        if (portaPhaseTwoActive || boss.MaxHp == 0)
            return;

        var hpRatio = (float)boss.CurrentHp / boss.MaxHp;
        if (hpRatio <= 0.25f)
            portaPhaseOneTransitionObserved = true;

        var bossChanged = lastPortaBossObjectId != 0 && boss.GameObjectId != lastPortaBossObjectId;
        if (portaIntermissionPending && (bossChanged || hpRatio >= 0.80f))
        {
            portaPhaseTwoActive = true;
            portaIntermissionPending = false;
            portaPhaseTwoLimitBreakSpent = false;
            portaPhaseTwoGaugeWasFullDuringUltimaCast = false;
            ClearPendingMeleeLimitBreak();
            log.Information(
                "Detected The Porta Decumana phase-two Ultima Weapon after the phase-one intermission. Automatic melee Limit Break is now reserved for the Ultima hard-enrage cast.");
        }

        lastPortaBossObjectId = boss.GameObjectId;
    }

    private void UpdateAutomaticMeleeLimitBreak(DateTime now, IBattleNpc boss)
    {
        var player = objectTable.LocalPlayer;
        if (player == null)
        {
            AutoMeleeLimitBreakStatus = "Waiting for the local player.";
            return;
        }

        // Sample position on every framework update. BossMod does not expose a public
        // dodge-state flag through the IPC used here, so movement stability is a
        // conservative signal for avoiding LB dispatch during active dodging.
        var currentPosition = player.Position;
        if (!hasMeleeLimitBreakPosition)
        {
            lastMeleeLimitBreakPosition = currentPosition;
            lastMeleeLimitBreakMovementUtc = now;
            hasMeleeLimitBreakPosition = true;
        }
        else
        {
            if (Vector3.DistanceSquared(currentPosition, lastMeleeLimitBreakPosition) >
                MeleeLimitBreakMovementThresholdSquared)
                lastMeleeLimitBreakMovementUtc = now;

            lastMeleeLimitBreakPosition = currentPosition;
        }

        if (!configuration.AutoMeleeLimitBreakEnabled)
        {
            AutoMeleeLimitBreakStatus = "Automatic melee Limit Break disabled.";
            return;
        }

        // BoundByDuty is not consistently set for every Duty Finder/Party Finder
        // entry even while the game is already in the instance. The main automation
        // accepts QueueState.InContent as an in-duty signal, so use Dalamud's actual
        // duty row first and the exact Porta Decumana territory as a fallback.
        var currentDutyId = dutyState.ContentFinderCondition.RowId;
        var currentTerritoryId = clientState.TerritoryType;
        var isPortaDecumana =
            currentDutyId == PortaDecumanaContentId ||
            currentTerritoryId == PortaDecumanaTerritoryId;

        if (!clientState.IsLoggedIn || !isPortaDecumana)
        {
            AutoMeleeLimitBreakStatus =
                $"Waiting for The Porta Decumana (duty ID {currentDutyId}, territory {currentTerritoryId}).";
            return;
        }

        if (!IsMeleeDpsJob(player.ClassJob.RowId))
        {
            AutoMeleeLimitBreakStatus = "Waiting for a melee DPS job. Tanks, healers, ranged and caster jobs never trigger Limit Break.";
            return;
        }

        if (!condition[ConditionFlag.InCombat] || !boss.IsTargetable || boss.IsDead || boss.MaxHp == 0)
        {
            AutoMeleeLimitBreakStatus = "Waiting for an active, targetable Boss in combat.";
            return;
        }

        if (!phaseApproachUnlocked ||
            !bossModControlReleasedForCurrentPhase ||
            dependencies.VnavOwnsMovement ||
            dependencies.VnavIsMoving)
        {
            AutoMeleeLimitBreakStatus = "Waiting for BossMod to own combat movement; Limit Break remains locked during VNAV/phase handoff.";
            return;
        }

        if (IsLocalPlayerInCutscene())
        {
            AutoMeleeLimitBreakStatus = "Waiting for the local cutscene/event to finish.";
            return;
        }

        var limitBreak = LimitBreakController.Instance();
        if (limitBreak == null || limitBreak->IsPvP || limitBreak->BarUnits == 0 || limitBreak->BarCount == 0)
        {
            AutoMeleeLimitBreakStatus = "Limit Break gauge is not available.";
            return;
        }

        var maximumBars = Math.Clamp((int)limitBreak->BarCount, 1, 3);
        var availableBars = Math.Clamp((int)(limitBreak->CurrentUnits / limitBreak->BarUnits), 0, maximumBars);

        // The gauge is party-shared. A drop after a previous dispatch confirms that
        // a player/NPC spent it; do not race them with another native command.
        if (portaPhaseTwoActive &&
            portaPhaseTwoGaugeWasFullDuringUltimaCast &&
            availableBars < maximumBars)
        {
            portaPhaseTwoLimitBreakSpent = true;
            ClearPendingMeleeLimitBreak();
            AutoMeleeLimitBreakStatus = "Phase-two LB3 gauge was spent by the party; no duplicate Limit Break will be sent.";
            return;
        }

        if (pendingMeleeLimitBreakActionId != 0)
        {
            if (limitBreak->CurrentUnits < pendingMeleeLimitBreakGaugeUnits)
            {
                if (pendingMeleeLimitBreakWasPhaseTwo)
                    portaPhaseTwoLimitBreakSpent = true;

                ClearPendingMeleeLimitBreak();
                AutoMeleeLimitBreakStatus = "Limit Break gauge decreased after the previous dispatch; shared gauge use confirmed.";
                return;
            }

            // UseAction returning true only confirms dispatch/queueing. Keep a pending
            // latch until gauge consumption is observed or the acknowledgement window
            // expires; this prevents re-dispatching the same LB every three seconds.
            if (now - pendingMeleeLimitBreakSinceUtc < MeleeLimitBreakConfirmationTimeout)
            {
                AutoMeleeLimitBreakStatus = "Waiting for the previous Limit Break dispatch to resolve; duplicate sends are locked.";
                return;
            }

            log.Warning(
                "Melee LB action {ActionId} did not consume the shared gauge within {Timeout}s; clearing its pending latch for a later throttled retry.",
                pendingMeleeLimitBreakActionId, MeleeLimitBreakConfirmationTimeout.TotalSeconds);
            ClearPendingMeleeLimitBreak();
        }

        // No more than one action evaluation/dispatch attempt every three seconds.
        if (now < nextMeleeLimitBreakAttemptUtc)
            return;

        nextMeleeLimitBreakAttemptUtc = now + MeleeLimitBreakRetryInterval;

        var inUltimaEnrageCast = IsUltimaHardEnrageCast(boss);
        var isPhaseTwo = portaPhaseTwoActive || inUltimaEnrageCast;
        if (inUltimaEnrageCast && !portaPhaseTwoActive)
        {
            portaPhaseTwoActive = true;
            log.Information("Detected the Ultima hard-enrage cast directly; treating the current encounter as phase two.");
        }

        int requestedLimitBreakLevel;
        if (isPhaseTwo)
        {
            if (!inUltimaEnrageCast)
            {
                AutoMeleeLimitBreakStatus = "Phase two detected — waiting for the Ultima hard-enrage cast. Earlier phase-two LB is intentionally held.";
                return;
            }

            if (portaPhaseTwoLimitBreakSpent)
            {
                AutoMeleeLimitBreakStatus = "Phase-two Limit Break has already been spent by the party.";
                return;
            }

            if (availableBars < maximumBars)
            {
                AutoMeleeLimitBreakStatus = "Ultima hard-enrage detected — waiting for the full LB gauge (" +
                    availableBars + "/" + maximumBars + " bars).";
                return;
            }

            portaPhaseTwoGaugeWasFullDuringUltimaCast = true;
            requestedLimitBreakLevel = maximumBars;
        }
        else
        {
            // Do not stop phase-one LB just because the boss crossed the low-HP
            // threshold; continue until the actual intermission is observed.
            if (portaIntermissionPending || availableBars < 1)
            {
                AutoMeleeLimitBreakStatus = portaIntermissionPending
                    ? "Phase-one intermission detected — waiting for the phase-two Ultima hard-enrage."
                    : $"Waiting for at least one full Limit Break bar ({availableBars}/{maximumBars}).";
                return;
            }

            requestedLimitBreakLevel = Math.Min(availableBars, 3);
        }

        if (player.IsCasting)
        {
            AutoMeleeLimitBreakStatus = "Player is already casting; delaying Limit Break to avoid overlapping an action.";
            return;
        }

        if (now - lastMeleeLimitBreakMovementUtc < MeleeLimitBreakMovementQuietPeriod)
        {
            AutoMeleeLimitBreakStatus = "Player movement has not settled — delaying Limit Break to avoid interfering with BossMod dodging.";
            return;
        }

        var actionManager = ActionManager.Instance();
        if (actionManager == null)
        {
            AutoMeleeLimitBreakStatus = "Action manager is unavailable; will recheck in 3 seconds.";
            return;
        }

        var nativePlayer = (Character*)player.Address;
        var actionId = limitBreak->GetActionId(nativePlayer, (byte)(requestedLimitBreakLevel - 1));
        if (actionId == 0)
        {
            AutoMeleeLimitBreakStatus = "The game did not return the melee LB" + requestedLimitBreakLevel +
                " action for this job.";
            return;
        }

        var actionStatus = actionManager->GetActionStatus(ActionType.Action, actionId, boss.GameObjectId);
        if (actionStatus != 0)
        {
            AutoMeleeLimitBreakStatus = "Melee LB" + requestedLimitBreakLevel +
                " is not currently usable (status " + actionStatus + "); rechecking in 3 seconds.";
            return;
        }

        var dispatched = actionManager->UseAction(ActionType.Action, actionId, boss.GameObjectId);
        if (!dispatched)
        {
            AutoMeleeLimitBreakStatus = "The game rejected the melee LB" + requestedLimitBreakLevel +
                " dispatch; rechecking in 3 seconds.";
            log.Debug("Melee LB{Level} dispatch was rejected by ActionManager; the next attempt is throttled for 3 seconds.",
                requestedLimitBreakLevel);
            return;
        }

        pendingMeleeLimitBreakActionId = actionId;
        pendingMeleeLimitBreakGaugeUnits = limitBreak->CurrentUnits;
        pendingMeleeLimitBreakSinceUtc = now;
        pendingMeleeLimitBreakWasPhaseTwo = isPhaseTwo;
        AutoMeleeLimitBreakStatus = "Melee LB" + requestedLimitBreakLevel +
            " dispatched; waiting for shared gauge confirmation. Duplicate sends are locked.";
        log.Information(
            "Dispatched melee LB{Level} against The Porta Decumana Boss {BossName} (ObjectId {ObjectId}); action retries are throttled to 3 seconds.",
            requestedLimitBreakLevel, boss.Name.TextValue, boss.GameObjectId);
    }

    private bool IsUltimaHardEnrageCast(IBattleNpc boss)
    {
        if (!boss.IsCasting || boss.CastActionId == 0 || boss.MaxHp == 0 ||
            (float)boss.CurrentHp / boss.MaxHp > 0.35f)
            return false;

        try
        {
            var action = dataManager.GetExcelSheet<Lumina.Excel.Sheets.Action>(ClientLanguage.English)
                .GetRow(boss.CastActionId);
            return action.RowId == boss.CastActionId &&
                   string.Equals(action.Name.ToString(), "Ultima", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex)
        {
            if (!loggedUltimaActionLookupFailure)
            {
                loggedUltimaActionLookupFailure = true;
                log.Warning(ex, "Could not resolve the English Action sheet row for the Ultima hard-enrage cast; phase-two Limit Break will stay locked unless the cast can be identified.");
            }

            return false;
        }
    }

    private static bool IsMeleeDpsJob(uint classJobId)
    {
        // MNK 20, DRG 22, NIN 30, SAM 34, RPR 39 and VPR 41.
        return classJobId is 20 or 22 or 30 or 34 or 39 or 41;
    }

    private void ClearPendingMeleeLimitBreak()
    {
        pendingMeleeLimitBreakActionId = 0;
        pendingMeleeLimitBreakGaugeUnits = 0;
        pendingMeleeLimitBreakSinceUtc = DateTime.MinValue;
        pendingMeleeLimitBreakWasPhaseTwo = false;
    }

    private IBattleNpc? FindBossCandidate()
    {
        return objectTable
            .OfType<IBattleNpc>()
            .Where(npc =>
                npc.IsTargetable &&
                !npc.IsDead &&
                npc.MaxHp > 0 &&
                npc.BattleNpcKind is not (
                    BattleNpcSubKind.BNpcPart or
                    BattleNpcSubKind.Pet or
                    BattleNpcSubKind.Buddy or
                    BattleNpcSubKind.Player or
                    BattleNpcSubKind.RaceChocobo or
                    BattleNpcSubKind.LovmMinion or
                    BattleNpcSubKind.NpcPartyMember))
            .OrderByDescending(npc => npc.MaxHp)
            .ThenBy(npc => npc.CurrentDistance)
            .FirstOrDefault();
    }

    private void LockBossTarget(IBattleNpc boss)
    {
        var bossId = boss.GameObjectId;
        if (targetManager.Target?.GameObjectId == bossId)
        {
            lastForcedBossTargetId = bossId;
            return;
        }

        targetManager.Target = boss;
        if (lastForcedBossTargetId != bossId)
            log.Information("Boss target lock acquired: {Name} (max HP: {MaxHp}, object ID: {ObjectId}).",
                boss.Name.TextValue, boss.MaxHp, bossId);

        lastForcedBossTargetId = bossId;
    }

    private void BeginBossPhaseGate(DateTime now, ulong bossId, string reason)
    {
        if (dependencies.VnavOwnsMovement)
            dependencies.RequestStopVnav();

        phaseBossTargetId = bossId;
        phaseApproachUnlocked = false;
        bossModControlReleasedForCurrentPhase = false;
        phaseWaitStartedUtc = now;
        lastPartyCutsceneUtc = now;
        bossMissingSinceUtc = DateTime.MinValue;
        lastForcedBossTargetId = 0;
        ResetVnavApproachState();

        if (!TrySuppressBossModForApproach(out var message))
        {
            log.Error("Could not suppress BossMod for phase gate ({Reason}): {Message}", reason, message);
            Stop($"Stopped: BossMod could not be safely paused for {reason}. {message}");
            return;
        }

        log.Information("Started Boss approach gate for {Reason}; target object ID: {ObjectId}.", reason, bossId);
        Status = $"Waiting for party cutscenes before approaching Boss (phase target {bossId}).";
    }

    private bool TrySuppressBossModForApproach(out string message)
    {
        if (!dependencies.SetVnavMovementSuppressed(true, out message))
            return false;

        if (!dependencies.SetVnavActionsSuppressed(true, out message))
            return false;

        return true;
    }

    private bool TryReleaseBossModToCombat(out string message)
    {
        if (!dependencies.SetVnavMovementSuppressed(false, out message))
            return false;

        if (!dependencies.SetVnavActionsSuppressed(false, out message))
            return false;

        return true;
    }

    private void StopBossApproachAndHoldForNextDuty()
    {
        if (dependencies.VnavOwnsMovement)
            dependencies.RequestStopVnav();

        _ = TrySuppressBossModForApproach(out _);
        if (partyOpeningAiPaused && !dependencies.SetOpeningAiPaused(false, out var openingResumeMessage))
            log.Warning("Duty ended while the party opening AI was paused, and BossMod could not be fully restored yet: {Reason}", openingResumeMessage);
        ResetBossPhaseState();
    }

    private void ResetBossPhaseState()
    {
        phaseBossTargetId = 0;
        phaseApproachUnlocked = false;
        phaseWaitStartedUtc = DateTime.MinValue;
        lastPartyCutsceneUtc = DateTime.MinValue;
        bossMissingSinceUtc = DateTime.MinValue;
        partyMemberCount = 0;
        partyMembersInCutscene = 0;
        lastForcedBossTargetId = 0;
        vnavInitialApproachCompletedThisDuty = false;
        bossModControlReleasedForCurrentPhase = false;
        partyOpeningWaitPending = false;
        partyOpeningAiPaused = false;
        partyOpeningTankTrackingArmed = false;
        partyOpeningTankInitialPositionCaptured = false;
        partyOpeningTankObjectId = 0;
        partyOpeningTankInitialPosition = Vector3.Zero;
        ResetMeleeLimitBreakDutyState();
        ResetVnavApproachState();
    }

    private void ResetMeleeLimitBreakDutyState()
    {
        nextMeleeLimitBreakAttemptUtc = DateTime.MinValue;
        lastMeleeLimitBreakMovementUtc = DateTime.MinValue;
        lastMeleeLimitBreakPosition = Vector3.Zero;
        hasMeleeLimitBreakPosition = false;
        portaPhaseOneTransitionObserved = false;
        portaIntermissionPending = false;
        portaPhaseTwoActive = false;
        portaPhaseTwoLimitBreakSpent = false;
        portaPhaseTwoGaugeWasFullDuringUltimaCast = false;
        lastPortaBossObjectId = 0;
        ClearPendingMeleeLimitBreak();
        AutoMeleeLimitBreakStatus = configuration.AutoMeleeLimitBreakEnabled
            ? "Automatic melee Limit Break enabled — one attempt at most every 3 seconds."
            : "Automatic melee Limit Break disabled.";
    }

    private void ResetVnavApproachState()
    {
        vnavApproachTargetId = 0;
        vnavApproachCompleted = false;
        vnavNextAttemptUtc = DateTime.MinValue;
        vnavMoveStartedAtUtc = DateTime.MinValue;
    }

    private void UpdateVnavBossApproach(DateTime now, IBattleNpc boss)
    {
        if (phaseBossTargetId != boss.GameObjectId)
            return;

        // If combat begins before the initial approach reaches range, stop the
        // current VNAV route and hand movement back to BossMod immediately.
        if (!vnavInitialApproachCompletedThisDuty && condition[ConditionFlag.InCombat])
        {
            vnavInitialApproachCompletedThisDuty = true;
            log.Information("Combat began before the initial VNAV approach completed; VNAV is disabled for the rest of this duty.");
        }

        // VNAV owns only the first approach of this duty. After BossMod receives
        // combat control, mechanics, dodges, knockbacks and distance changes must
        // never trigger another route toward the Boss. Later phase gates may pause
        // BossMod, but restore it after safety checks without starting another VNAV path.
        if (vnavInitialApproachCompletedThisDuty)
        {
            if (dependencies.VnavOwnsMovement)
            {
                dependencies.RequestStopVnav();
                if (dependencies.VnavOwnsMovement)
                {
                    Status = "Stopping an unexpected VNAV route; BossMod combat movement remains in control.";
                    return;
                }
            }

            if (bossModControlReleasedForCurrentPhase)
                return;

            if (!TryReleaseBossModToCombat(out var phaseReleaseMessage))
            {
                Status = $"Boss phase is ready, but BossMod control could not be restored: {phaseReleaseMessage}";
                return;
            }

            bossModControlReleasedForCurrentPhase = true;
            vnavApproachCompleted = true;
            Status = "BossMod controls combat movement — VNAV will not re-approach during this duty.";
            log.Information("Restored BossMod movement for Boss {Name}; the duty-wide VNAV approach lock remains active.", boss.Name.TextValue);
            return;
        }

        var player = objectTable.LocalPlayer;
        if (player == null)
        {
            Status = "VNAV waiting for local player data";
            return;
        }

        var bossId = boss.GameObjectId;
        if (vnavApproachTargetId != bossId)
        {
            if (dependencies.VnavOwnsMovement)
            {
                dependencies.RequestStopVnav();
                if (dependencies.VnavOwnsMovement)
                {
                    Status = "VNAV is stopping the previous route before switching Boss targets.";
                    return;
                }
            }

            vnavApproachTargetId = bossId;
            vnavApproachCompleted = false;
            vnavNextAttemptUtc = now;
            vnavMoveStartedAtUtc = DateTime.MinValue;
            log.Information("VNAV approach target changed to {Name} (ObjectId {ObjectId}).", boss.Name.TextValue, bossId);
        }

        var stopRange = Math.Clamp(boss.HitboxRadius + player.HitboxRadius + 1.25f, 3f, 8f);
        var distance = Vector3.Distance(player.Position, boss.Position);

        if (distance <= stopRange + 0.75f)
        {
            if (dependencies.VnavOwnsMovement)
            {
                dependencies.RequestStopVnav();
                if (dependencies.VnavOwnsMovement)
                {
                    Status = "VNAV is stopping at the Boss approach range.";
                    return;
                }
            }

            if (activeMode == FarmingMode.PartyFinder)
            {
                var finalPartyState = ReadPartyCutsceneState();
                if (!finalPartyState.IsReady || finalPartyState.InCutsceneCount > 0 || IsLocalPlayerInCutscene())
                {
                    BeginBossPhaseGate(now, bossId, "final party cutscene recheck before combat release");
                    Status = !finalPartyState.IsReady
                        ? "Combat remains paused because party cutscene state could not be verified."
                        : $"Combat remains paused: {finalPartyState.InCutsceneCount} party member(s) are still in a cutscene.";
                    return;
                }

                var stableFor = now - lastPartyCutsceneUtc;
                if (stableFor < CutsceneClearGrace || now - phaseWaitStartedUtc < PhaseMinimumWait)
                {
                    _ = TrySuppressBossModForApproach(out _);
                    Status = $"Final cutscene safety wait: {Math.Max(0, (int)Math.Ceiling((CutsceneClearGrace - stableFor).TotalSeconds))}s stable-clear buffer remaining.";
                    return;
                }
            }

            if (skippyIntegration.IsPublicDutySafetyRequired && !skippyIntegration.IsSafeForPublicDuty)
            {
                _ = TrySuppressBossModForApproach(out _);
                Status = $"BossMod remains paused until Skippy safety is verified. {skippyIntegration.Status}";
                return;
            }

            if (!TryReleaseBossModToCombat(out var releaseMessage))
            {
                Status = $"At Boss range, but BossMod combat could not be released: {releaseMessage}";
                return;
            }

            vnavApproachCompleted = true;
            vnavInitialApproachCompletedThisDuty = true;
            bossModControlReleasedForCurrentPhase = true;
            Status = "At Boss approach range — BossMod actions and movement are now enabled. VNAV approach is locked for the rest of this duty.";
            log.Information("VNAV approach complete for Boss {Name}; BossMod combat control released.", boss.Name.TextValue);
            return;
        }

        if (vnavApproachCompleted)
            return;

        if (dependencies.VnavOwnsMovement && dependencies.VnavIsMoving)
        {
            Status = $"VNAV approaching Boss ({distance:F1}y away); BossMod actions are paused.";
            return;
        }

        if (dependencies.VnavOwnsMovement && !dependencies.VnavIsMoving)
        {
            if (vnavMoveStartedAtUtc != DateTime.MinValue && now - vnavMoveStartedAtUtc < TimeSpan.FromSeconds(2))
            {
                Status = "VNAV is preparing the Boss route...";
                return;
            }

            dependencies.ForgetOwnedVnavMovement();
            vnavNextAttemptUtc = now.AddSeconds(2);
            log.Warning("VNAV route ended before reaching the Boss; a new path request will be attempted.");
        }

        if (dependencies.VnavIsMoving)
        {
            Status = "VNAV is busy with another route; waiting before approaching the Boss.";
            return;
        }

        if (now < vnavNextAttemptUtc)
            return;

        if (!dependencies.VnavNavmeshReady)
        {
            Status = "Waiting for VNAV navmesh to load for this duty.";
            vnavNextAttemptUtc = now.AddSeconds(1);
            return;
        }

        if (!TrySuppressBossModForApproach(out var suppressMessage))
        {
            Stop($"Stopped: BossMod could not be paused before VNAV movement. {suppressMessage}");
            return;
        }

        if (dependencies.TryVnavMoveCloseTo(boss.Position, stopRange, out var moveMessage))
        {
            vnavMoveStartedAtUtc = now;
            Status = $"VNAV navigating to Boss ({distance:F1}y away).";
            log.Information("Started VNAV approach to Boss {Name}; stop range {Range:F1}y.", boss.Name.TextValue, stopRange);
        }
        else
        {
            Status = $"VNAV could not start Boss pathfinding: {moveMessage}";
            log.Warning("VNAV could not start Boss approach: {Reason}", moveMessage);
            vnavNextAttemptUtc = now.AddSeconds(3);
        }
    }

    private void ScheduleEntryMessage(DateTime now)
    {
        if (!EntryMessageEnabled || string.IsNullOrWhiteSpace(NormalizeChatText(EntryMessage)))
        {
            entryMessageSendAtUtc = DateTime.MinValue;
            return;
        }

        var delaySeconds = Random.Shared.Next(1, 4);
        entryMessageSendAtUtc = now.AddSeconds(delaySeconds);
        log.Information("Scheduled the duty-entry party message in {Delay}s.", delaySeconds);
    }

    private void UpdateScheduledEntryMessage(DateTime now)
    {
        if (entryMessageSendAtUtc == DateTime.MinValue || now < entryMessageSendAtUtc)
            return;

        entryMessageSendAtUtc = DateTime.MinValue;
        entryMessageSentThisDuty = true;
        SendConfiguredPartyMessage(EntryMessageEnabled, EntryMessage, "duty-entry");
    }

    private void SendConfiguredPartyMessage(bool isEnabled, string message, string eventName)
    {
        if (!isEnabled)
            return;

        var normalized = NormalizeChatText(message);
        if (string.IsNullOrWhiteSpace(normalized))
            return;

        if (NativeChatSender.TrySendPartyMessage(normalized, log))
            log.Information("Sent configured party message for {EventName}.", eventName);
    }

    private static string NormalizeChatText(string value)
        => (value ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ').Trim();

    private readonly record struct PartyCutsceneState(bool IsReady, int PlayerCount, int InCutsceneCount);

    private void QueuePortaDecumana(DateTime now)
    {
        var contentsFinder = ContentsFinder.Instance();
        if (contentsFinder == null)
        {
            lastQueueRequestUtc = now;
            Status = "Cannot queue: Duty Finder is not ready.";
            return;
        }

        contentsFinder->IsUnrestrictedParty = false;
        contentsFinder->IsExplorerMode = false;
        uint conditionId = PortaDecumanaContentId;
        contentsFinder->QueueInfo.QueueDuties(&conditionId, 1, 0);
        lastQueueRequestUtc = now;
        Status = "Duty Finder queue request sent for The Porta Decumana.";
        log.Information("Queued ContentFinderCondition {ConditionId} (The Porta Decumana).", PortaDecumanaContentId);
    }

    private void TryAcceptDutyPop(DateTime now)
    {
        var isPartyFinder = activeMode == FarmingMode.PartyFinder;
        var minimumAttemptInterval = isPartyFinder
            ? (commenceRetryExhausted ? PartyFinderCommenceSlowRetryInterval : PartyFinderCommenceRetryInterval)
            : TimeSpan.FromMilliseconds(750);

        if (commenceClicked || now - lastConfirmAttemptUtc < minimumAttemptInterval)
            return;

        lastConfirmAttemptUtc = now;
        var addon = gameGui.GetAddonByName<AddonContentsFinderConfirm>("ContentsFinderConfirm", 1);
        if (addon == null || !addon->IsReady || !addon->IsVisible || addon->CommenceButton == null)
        {
            if (isPartyFinder && commenceRetryAttempts > 0)
                Status = "Commence click dispatched — waiting for Duty Finder to acknowledge the queue transition.";
            return;
        }

        var button = addon->CommenceButton;
        if (!button->IsEnabled || button->AtkComponentBase.OwnerNode == null)
        {
            if (isPartyFinder)
                Status = "Duty Finder Commence prompt is visible, but the button is not enabled yet; waiting without consuming the retry window.";
            return;
        }

        if (isPartyFinder)
        {
            var humanPartyCount = partyList.Count(member => member.ContentId != 0);
            skippyIntegration.EnsureSafeForPartyDuty(
                clientState.IsLoggedIn,
                true,
                true,
                humanPartyCount,
                out var skippyMessage);
            if (skippyIntegration.IsPublicDutySafetyRequired && !skippyIntegration.IsSafeForPublicDuty)
            {
                Status = $"Waiting for Skippy cutscene safety before accepting the duty. {skippyMessage}";
                return;
            }

            // Start the retry clock only after at least one native click was actually
            // dispatched. Addon loading, a disabled button, Skippy preparation, or an
            // unavailable native event must not consume the player's ready-check time.
            // After the fast retry budget, keep trying at a slower cadence as long as
            // Duty Finder continues to present the live Commence prompt.
            if (!commenceRetryExhausted &&
                commenceRetryAttempts > 0 &&
                (now - commenceRetryStartedUtc >= PartyFinderCommenceRetryWindow ||
                 commenceRetryAttempts >= MaximumPartyFinderFastCommenceAttempts))
            {
                commenceRetryExhausted = true;
                Status = "Duty Finder has not acknowledged Commence yet; continuing automatic retries every second while the prompt remains open.";
                log.Warning(
                    "Duty Finder Commence was not acknowledged after {Attempts} successful native click dispatch(es) over {Elapsed:F1}s. Continuing slower retries while the live prompt remains available.",
                    commenceRetryAttempts,
                    (now - commenceRetryStartedUtc).TotalSeconds);
            }
        }

        if (!ClickCommenceButton(addon, button))
        {
            if (isPartyFinder)
            {
                Status = commenceRetryExhausted
                    ? $"Duty Finder Commence click is not dispatching yet; continuing to retry while the prompt remains open ({commenceRetryAttempts} successful dispatches so far)."
                    : $"Duty Finder Commence button is ready but its native click event is unavailable; retrying ({commenceRetryAttempts}/{MaximumPartyFinderFastCommenceAttempts}).";
            }
            return;
        }

        if (isPartyFinder)
        {
            if (commenceRetryStartedUtc == DateTime.MinValue)
                commenceRetryStartedUtc = now;

            commenceRetryAttempts++;
            Status = commenceRetryExhausted
                ? $"Commence click sent ({commenceRetryAttempts}); continuing slower retries until Duty Finder accepts or closes the prompt."
                : $"Commence click sent ({commenceRetryAttempts}/{MaximumPartyFinderFastCommenceAttempts}); waiting for Duty Finder acceptance.";
            log.Information(
                "Dispatched Duty Finder Commence click attempt {Attempt}; waiting for queue state Accepted or duty entry.",
                commenceRetryAttempts);
            return;
        }

        // Keep Duty Support's existing one-click behavior. Party Finder marks success
        // only after the queue state or actual duty transition is observed.
        commenceClicked = true;
        if (activeMode == FarmingMode.NpcSupport)
            npcCommenceClickedAtUtc = now;
        Status = "Commence clicked — waiting to enter The Porta Decumana.";
        log.Information("Clicked the Duty Support Commence button.");
    }

    private void ResetCommenceRetryState()
    {
        lastConfirmAttemptUtc = DateTime.MinValue;
        commenceRetryStartedUtc = DateTime.MinValue;
        commenceRetryAttempts = 0;
        commenceRetryExhausted = false;
        lastCommenceClickDiagnosticUtc = DateTime.MinValue;
    }


    private void UpdateRaiseAcceptance()
    {
        var now = DateTime.UtcNow;
        if (now < nextRaiseAcceptAttemptUtc)
            return;

        nextRaiseAcceptAttemptUtc = now.AddMilliseconds(500);

        if (raiseAcceptanceDispatched)
        {
            AutoAcceptRaiseStatus = "Resurrection Yes was dispatched — waiting for the prompt to close or the character to revive.";
            return;
        }

        var addon = gameGui.GetAddonByName<AddonSelectYesno>("SelectYesno", 1);
        var unit = (AtkUnitBase*)addon;
        if (unit == null || !unit->IsVisible)
        {
            // The prior prompt was dismissed; permit a later, distinct party Raise.
            raiseAcceptanceDispatched = false;
            AutoAcceptRaiseStatus = "Dead inside a duty — waiting for the party resurrection prompt.";
            return;
        }

        if (!unit->IsReady ||
            unit->UldManager.LoadedState != AtkLoadState.Loaded ||
            !unit->IsFullyLoaded() ||
            addon->PromptText == null)
        {
            AutoAcceptRaiseStatus = "Resurrection dialog is loading — waiting before interacting.";
            return;
        }

        var prompt = SeString.Parse(addon->PromptText->NodeText.AsSpan()).TextValue;
        if (!IsResurrectionPrompt(prompt))
        {
            // Do not accept unrelated prompts such as returning to the start point.
            AutoAcceptRaiseStatus = $"Dead inside a duty — ignoring a non-resurrection prompt: {prompt}";
            return;
        }

        var yesButton = (AtkComponentButton*)addon->YesButton;
        if (yesButton == null ||
            !yesButton->IsEnabled ||
            yesButton->AtkComponentBase.OwnerNode == null)
        {
            AutoAcceptRaiseStatus = "Resurrection prompt detected — waiting for its Yes button to become available.";
            return;
        }

        if (!ClickNativePromptButton(unit, yesButton))
        {
            AutoAcceptRaiseStatus = "Resurrection prompt detected, but its native Yes click is not ready; retrying.";
            log.Warning("Could not dispatch the native Yes event for the verified party resurrection prompt: {Prompt}", prompt);
            return;
        }

        raiseAcceptanceDispatched = true;
        AutoAcceptRaiseStatus = "Accepted the party resurrection prompt; waiting for the character to stand up.";
        nextRaiseAcceptAttemptUtc = now.AddSeconds(2);
        log.Information("Accepted a verified party resurrection prompt while dead inside a duty. Prompt: {Prompt}", prompt);
    }

    private static bool IsResurrectionPrompt(string prompt)
    {
        if (string.IsNullOrWhiteSpace(prompt))
            return false;

        var normalized = prompt.ToLowerInvariant();
        return normalized.Contains("resurrect", StringComparison.Ordinal) ||
               normalized.Contains("resurrection", StringComparison.Ordinal) ||
               normalized.Contains("raise", StringComparison.Ordinal) ||
               normalized.Contains("revive", StringComparison.Ordinal) ||
               normalized.Contains("ressusc", StringComparison.Ordinal) ||
               normalized.Contains("wiederbeleb", StringComparison.Ordinal) ||
               normalized.Contains("aufersteh", StringComparison.Ordinal) ||
               prompt.Contains("蘇生", StringComparison.Ordinal) ||
               prompt.Contains("復活", StringComparison.Ordinal) ||
               prompt.Contains("復甦", StringComparison.Ordinal);
    }

    private bool ClickNativePromptButton(AtkUnitBase* unit, AtkComponentButton* button)
    {
        if (unit == null ||
            !unit->IsReady ||
            !unit->IsVisible ||
            unit->UldManager.LoadedState != AtkLoadState.Loaded ||
            !unit->IsFullyLoaded() ||
            button == null ||
            !button->IsEnabled ||
            button->AtkComponentBase.OwnerNode == null ||
            unit->AtkEventListener.VirtualTable == null ||
            unit->AtkEventListener.VirtualTable->ReceiveEvent == null)
            return false;

        var node = &button->AtkComponentBase.OwnerNode->AtkResNode;
        if ((node->NodeFlags & NodeFlags.Visible) == 0)
            return false;

        AtkEvent* selectedEvent = null;
        var currentEvent = node->AtkEventManager.Event;
        var examined = 0;
        while (currentEvent != null && examined++ < 64)
        {
            var listenerMatches = currentEvent->Listener == (AtkEventListener*)unit;
            var isGlobal = currentEvent->State.StateFlags.HasFlag(AtkEventStateFlags.IsGlobalEvent);
            if (currentEvent->State.EventType == AtkEventType.ButtonClick &&
                listenerMatches &&
                currentEvent->Param <= int.MaxValue &&
                !isGlobal)
            {
                if (selectedEvent != null)
                    return false;

                selectedEvent = currentEvent;
            }

            currentEvent = currentEvent->NextEvent;
        }

        if (selectedEvent == null)
            return false;

        var click = *selectedEvent;
        AtkEventData eventData = default;
        selectedEvent->Listener->ReceiveEvent(
            AtkEventType.ButtonClick,
            checked((int)click.Param),
            &click,
            &eventData);
        return true;
    }

    private bool ClickCommenceButton(AddonContentsFinderConfirm* addon, AtkComponentButton* button)
    {
        var unit = (AtkUnitBase*)addon;
        if (unit == null ||
            !unit->IsReady ||
            !unit->IsVisible ||
            unit->UldManager.LoadedState != AtkLoadState.Loaded ||
            !unit->IsFullyLoaded() ||
            button == null ||
            !button->IsEnabled ||
            button->AtkComponentBase.OwnerNode == null ||
            unit->AtkEventListener.VirtualTable == null ||
            unit->AtkEventListener.VirtualTable->ReceiveEvent == null)
            return false;

        var ownerNode = button->AtkComponentBase.OwnerNode;
        var node = &ownerNode->AtkResNode;
        if ((node->NodeFlags & NodeFlags.Visible) == 0)
            return false;

        AtkEvent* selectedEvent = null;
        var currentEvent = node->AtkEventManager.Event;
        var examined = 0;
        var eventDiagnostics = new List<string>();

        // Replay only the ButtonClick registered to this addon, preserving the event
        // payload and supplying initialized AtkEventData to the native listener.
        while (currentEvent != null && examined++ < 64)
        {
            var listenerMatches = currentEvent->Listener == (AtkEventListener*)unit;
            var isGlobal = currentEvent->State.StateFlags.HasFlag(AtkEventStateFlags.IsGlobalEvent);
            eventDiagnostics.Add(
                $"{currentEvent->State.EventType}/listener={listenerMatches}/global={isGlobal}/param={currentEvent->Param}");

            if (currentEvent->State.EventType == AtkEventType.ButtonClick &&
                listenerMatches &&
                currentEvent->Param <= int.MaxValue &&
                !isGlobal)
            {
                if (selectedEvent != null)
                {
                    if (DateTime.UtcNow - lastCommenceClickDiagnosticUtc >= CommenceClickDiagnosticInterval)
                    {
                        lastCommenceClickDiagnosticUtc = DateTime.UtcNow;
                        log.Warning(
                            "Commence button has multiple matching native ButtonClick events. Addon {AddonId}, node {NodeId}; events: {Events}",
                            unit->Id,
                            node->NodeId,
                            string.Join(" | ", eventDiagnostics));
                    }
                    return false;
                }

                selectedEvent = currentEvent;
            }

            currentEvent = currentEvent->NextEvent;
        }

        if (selectedEvent == null)
        {
            if (DateTime.UtcNow - lastCommenceClickDiagnosticUtc >= CommenceClickDiagnosticInterval)
            {
                lastCommenceClickDiagnosticUtc = DateTime.UtcNow;
                log.Warning(
                    "No usable native ButtonClick was registered for Commence. Addon {AddonId}, node {NodeId}; events: {Events}",
                    unit->Id,
                    node->NodeId,
                    string.Join(" | ", eventDiagnostics));
            }
            return false;
        }

        var click = *selectedEvent;
        AtkEventData eventData = default;
        selectedEvent->Listener->ReceiveEvent(
            AtkEventType.ButtonClick,
            checked((int)click.Param),
            &click,
            &eventData);
        return true;
    }
}
