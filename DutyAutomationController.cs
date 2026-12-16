using System.Numerics;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.Command;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Party;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Enums;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Group;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace PoeticsFactory;

internal sealed unsafe class DutyAutomationController
{
    private const uint PortaDecumanaContentId = 830;
    private const uint PortaDecumanaTerritoryId = 348;
    private const byte PartyMemberInCutsceneFlag = 0x10;
    private static readonly TimeSpan PhaseMinimumWait = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan CutsceneClearGrace = TimeSpan.FromSeconds(1.5);
    private readonly IDalamudPluginInterface pluginInterface;
    private readonly ICommandManager commandManager;
    private readonly DependencyMonitor dependencies;
    private readonly PluginConfiguration configuration;
    private readonly ICondition condition;
    private readonly IGameGui gameGui;
    private readonly IObjectTable objectTable;
    private readonly ITargetManager targetManager;
    private readonly IClientState clientState;
    private readonly IPluginLog log;
    private readonly AutoCommendation commendation;
    private readonly StylistIntegration stylist;
    private readonly IPartyList partyList;
    private readonly PoeticsBalanceReader poeticsBalance;
    private readonly ExchangeProfileManager exchangeProfiles;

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
    private bool autoDutyPausedForGearExchange;
    private bool autoDutyStylistRefreshRequested;
    private bool automaticLevelingPauseRequested;
    private bool automaticLevelingExchangeStarted;
    private int automaticLevelingTargetGearLevel;
    private DateTime nextAutomaticLevelingPollUtc = DateTime.MinValue;
    private FarmingMode resumeFarmingMode;
    private bool commenceClicked;
    private DateTime lastQueueRequestUtc = DateTime.MinValue;
    private DateTime requeueAtUtc = DateTime.MinValue;
    private DateTime lastConfirmAttemptUtc = DateTime.MinValue;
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
    private DateTime vnavNextAttemptUtc = DateTime.MinValue;
    private DateTime vnavMoveStartedAtUtc = DateTime.MinValue;

    public bool IsRunning => enabled;
    public string Status { get; private set; } = "Stopped";
    public string AutoDutyGearStatus { get; private set; } = "Enable the AutoDuty Leveling confirmation to use this integration.";
    public bool AutoDutyGearExchangeActive => autoDutyPausedForGearExchange;
    public bool CanResumeAutoDuty => autoDutyPausedForGearExchange && !exchangeProfiles.IsGearWorkflowRunning && !stylist.IsUpdatePending;
    public string AutomaticLevelingStatus { get; private set; } = "Automatic Leveling is disabled.";

    public bool AutoAcceptDutyPop
    {
        get => configuration.AutoAcceptDutyPop;
        set { configuration.AutoAcceptDutyPop = value; saveConfiguration(); }
    }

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

    public DutyAutomationController(
        DependencyMonitor dependencies,
        PluginConfiguration configuration,
        ICondition condition,
        IGameGui gameGui,
        IObjectTable objectTable,
        ITargetManager targetManager,
        IClientState clientState,
        IPluginLog log,
        AutoCommendation commendation,
        StylistIntegration stylist,
        IPartyList partyList,
        PoeticsBalanceReader poeticsBalance,
        ExchangeProfileManager exchangeProfiles,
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
        this.log = log;
        this.commendation = commendation;
        this.stylist = stylist;
        this.partyList = partyList;
        this.poeticsBalance = poeticsBalance;
        this.exchangeProfiles = exchangeProfiles;
        this.saveConfiguration = saveConfiguration;
    }

    public bool StartAutoDutyGearExchange()
    {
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

        try
        {
            commandManager.ProcessCommand("/ad pause");
        }
        catch (Exception ex)
        {
            AutoDutyGearStatus = "Could not pause AutoDuty. No gear exchange was started.";
            log.Warning(ex, "Could not dispatch /ad pause before the AutoDuty gear exchange.");
            return false;
        }

        autoDutyPausedForGearExchange = true;
        autoDutyStylistRefreshRequested = false;
        if (!exchangeProfiles.StartGearExchangeWorkflow(out var message))
        {
            AutoDutyGearStatus = $"AutoDuty was paused, but the gear exchange did not start: {message}";
            ResumeAutoDutyAfterGearExchange();
            return false;
        }

        AutoDutyGearStatus = "AutoDuty paused. Exchanging the checked gear across the required Poetics vendors.";
        log.Information("Paused AutoDuty outside duty and started the selected Poetics gear exchange.");
        return true;
    }

    public bool ResumeAutoDutyAfterGearExchange()
    {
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

        try
        {
            commandManager.ProcessCommand("/ad resume");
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
            autoDutyStylistRefreshRequested = false;
            AutoDutyGearStatus = "AutoDuty resumed. Its Leveling mode remains controlled by AutoDuty.";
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
        if (!autoDutyPausedForGearExchange || exchangeProfiles.IsGearWorkflowRunning)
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

    private void UpdateAutomaticLeveling()
    {
        if (!configuration.AutomaticLevelingEnabled && !automaticLevelingPauseRequested)
            return;

        if (!configuration.AutoDutyLevelingModeConfirmed)
        {
            AutomaticLevelingStatus = "Confirm that AutoDuty is actively running in Leveling mode before enabling automatic gear checks.";
            return;
        }

        if (!clientState.IsLoggedIn)
        {
            AutomaticLevelingStatus = "Waiting for character login.";
            return;
        }

        var now = DateTime.UtcNow;
        if (now < nextAutomaticLevelingPollUtc)
            return;
        nextAutomaticLevelingPollUtc = now.AddSeconds(2);

        var player = objectTable.LocalPlayer;
        if (player == null)
        {
            AutomaticLevelingStatus = "Waiting for local player data.";
            return;
        }

        var level = (int)player.Level;
        var gearLevel = level >= 90 ? 90 : level >= 80 ? 80 : level >= 70 ? 70 : level >= 60 ? 60 : level >= 50 ? 50 : 0;
        if (gearLevel == 0)
        {
            AutomaticLevelingStatus = $"Character level {level}: Poetics gear milestones begin at level 50.";
            return;
        }

        var jobId = player.ClassJob.RowId;
        var activeJob = exchangeProfiles.Jobs.FirstOrDefault(job => job.Id == jobId);
        if (activeJob == null)
        {
            AutomaticLevelingStatus = $"The active combat job (ID {jobId}) is not available in the Gear planner catalogue.";
            return;
        }

        var jobAbbreviation = activeJob.Abbreviation;
        if (configuration.SelectedGearJobId != jobId)
        {
            AutomaticLevelingStatus = $"Current job ID {jobId} does not match the Gear planner job ID {configuration.SelectedGearJobId}. Select the current job in the Gear tab.";
            return;
        }

        if (configuration.AutomaticLevelingLastCompletedJobId != jobId)
        {
            configuration.AutomaticLevelingLastCompletedJobId = jobId;
            configuration.AutomaticLevelingLastCompletedGearLevel = 0;
            saveConfiguration();
        }

        if (gearLevel <= configuration.AutomaticLevelingLastCompletedGearLevel &&
            automaticLevelingTargetGearLevel == 0)
        {
            AutomaticLevelingStatus = $"Level {level}: the level {gearLevel} gear milestone has already been processed.";
            return;
        }

        if (automaticLevelingTargetGearLevel == 0)
        {
            if (!exchangeProfiles.HasSelectedGearForLevel(gearLevel, jobAbbreviation))
            {
                AutomaticLevelingStatus = $"Level {level}: no level {gearLevel} Poetics gear is selected. Select the desired {gearLevel} gear in the Gear planner; selections are retained per level.";
                return;
            }

            if (!exchangeProfiles.HasMissingGearForLevel(gearLevel, jobAbbreviation))
            {
                AutomaticLevelingStatus = $"Level {level}: all selected level {gearLevel} gear is already in inventory. No purchase is needed; confirm the gear is equipped before continuing. Equipped item level is not yet inspected by this version.";
                return;
            }

            if (enabled || resumeAfterGearExchange || autoDutyPausedForGearExchange ||
                exchangeProfiles.IsGearWorkflowRunning)
            {
                AutomaticLevelingStatus = "Waiting for other Poetics Factory automation to finish.";
                return;
            }

            try
            {
                var isLooping = pluginInterface.GetIpcSubscriber<bool>("AutoDuty.IsLooping");
                if (!isLooping.HasFunction || !isLooping.InvokeFunc())
                {
                    AutomaticLevelingStatus = "AutoDuty is not currently looping. Start AutoDuty Leveling, then automatic gear checks can proceed.";
                    return;
                }

                commandManager.ProcessCommand("/ad pause");
                automaticLevelingPauseRequested = true;
                automaticLevelingTargetGearLevel = gearLevel;
                AutoDutyGearStatus = $"AutoDuty pause requested for the level {gearLevel} gear milestone.";
                AutomaticLevelingStatus = $"Level {level}: AutoDuty pause requested. Waiting for the current duty and queue to clear.";
                log.Information("Automatic Leveling reached gear milestone {GearLevel}; requested AutoDuty pause.", gearLevel);
            }
            catch (Exception ex)
            {
                AutomaticLevelingStatus = "Could not pause AutoDuty. Automatic gear exchange was not started.";
                log.Warning(ex, "Automatic Leveling could not dispatch /ad pause.");
                return;
            }
        }

        if (!automaticLevelingPauseRequested || automaticLevelingTargetGearLevel == 0)
            return;

        if (condition[ConditionFlag.BoundByDuty] || condition[ConditionFlag.BetweenAreas])
        {
            AutomaticLevelingStatus = $"AutoDuty is paused for level {automaticLevelingTargetGearLevel} gear. Waiting until outside the duty and area transition.";
            return;
        }

        var contentsFinder = ContentsFinder.Instance();
        if (contentsFinder == null || contentsFinder->QueueInfo.QueueState != ContentsFinderQueueState.None)
        {
            AutomaticLevelingStatus = $"AutoDuty is paused for level {automaticLevelingTargetGearLevel} gear. Waiting for the duty queue to clear.";
            return;
        }

        if (automaticLevelingExchangeStarted)
        {
            if (exchangeProfiles.IsGearWorkflowRunning)
                AutomaticLevelingStatus = $"Exchanging level {automaticLevelingTargetGearLevel} gear. {exchangeProfiles.GearWorkflowStatus}";
            else if (exchangeProfiles.WorkflowOutcome == ExchangeProfileManager.GearWorkflowOutcome.Failed)
                AutomaticLevelingStatus = $"Level {automaticLevelingTargetGearLevel} exchange failed; AutoDuty remains paused. {exchangeProfiles.GearWorkflowStatus}";
            else if (exchangeProfiles.WorkflowOutcome == ExchangeProfileManager.GearWorkflowOutcome.Completed)
                AutomaticLevelingStatus = $"Level {automaticLevelingTargetGearLevel} exchange completed. {AutoDutyGearStatus}";
            return;
        }

        if (exchangeProfiles.IsGearWorkflowRunning)
            return;

        autoDutyPausedForGearExchange = true;
        if (!exchangeProfiles.StartGearExchangeWorkflow(out var message, automaticLevelingTargetGearLevel, jobAbbreviation))
        {
            automaticLevelingExchangeStarted = true;
            if (exchangeProfiles.WorkflowOutcome == ExchangeProfileManager.GearWorkflowOutcome.NoWork)
            {
                AutomaticLevelingStatus = $"No missing level {automaticLevelingTargetGearLevel} gear remains. Resuming AutoDuty.";
                ResumeAutoDutyAfterGearExchange();
                return;
            }

            AutoDutyGearStatus = $"AutoDuty is paused, but the level {automaticLevelingTargetGearLevel} gear exchange could not start: {message}";
            AutomaticLevelingStatus = AutoDutyGearStatus;
            log.Warning("Automatic Leveling gear exchange did not start: {Reason}", message);
            return;
        }

        automaticLevelingExchangeStarted = true;
        AutomaticLevelingStatus = $"Level {automaticLevelingTargetGearLevel} gear exchange started. {exchangeProfiles.GearWorkflowStatus}";
        AutoDutyGearStatus = AutomaticLevelingStatus;
    }

    public bool Start(FarmingMode mode)
    {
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

        if (inDuty && !continuingSoloPortaDecumana)
        {
            Status = humanPartyCount > 1
                ? "Cannot start inside a multiplayer duty. Finish or leave the duty first."
                : $"In-duty start could not verify The Porta Decumana as a solo run (ContentFinderCondition {currentContentId}, TerritoryType {currentTerritoryId}, human players {humanPartyCount}).";
            log.Information(
                "Blocked in-duty farming start. ContentFinderCondition {ContentId}; TerritoryType {TerritoryId}; human party members {HumanPartyCount}.",
                currentContentId, currentTerritoryId, humanPartyCount);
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
        wasInDuty = continuingSoloPortaDecumana;
        dutyCompleted = false;
        stopAfterCurrentDuty = false;
        resumeAfterGearExchange = false;
        commenceClicked = false;
        waitingForStylist = false;
        npcRegisterSubmitted = false;
        npcFlowStartedUtc = DateTime.UtcNow;
        lastNpcMenuRequestUtc = DateTime.MinValue;
        lastNpcRegisterAttemptUtc = DateTime.MinValue;
        npcCommenceClickedAtUtc = DateTime.MinValue;
        nextNpcSupportAttemptUtc = DateTime.MinValue;
        lastQueueRequestUtc = DateTime.MinValue;
        requeueAtUtc = DateTime.MinValue;
        lastConfirmAttemptUtc = DateTime.MinValue;
        leaveAtUtc = DateTime.MinValue;
        lastLeaveAttemptUtc = DateTime.MinValue;
        nextCombatCheckUtc = DateTime.UtcNow.AddSeconds(3);
        entryMessageSendAtUtc = DateTime.MinValue;
        entryMessageSentThisDuty = continuingSoloPortaDecumana;
        ResetBossPhaseState();
        commendation.ResetDuty();

        if (configuration.AutoRefreshGearsetsWithStylist)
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
            continuingSoloPortaDecumana ? " inside the current solo duty" : string.Empty,
            combatMessage);
        return true;
    }

    public void Stop(string reason)
    {
        // An explicit user stop always cancels a pending automatic post-exchange resume.
        resumeAfterGearExchange = false;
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
        waitingForStylist = false;
        npcRegisterSubmitted = false;
        lastQueueRequestUtc = DateTime.MinValue;
        requeueAtUtc = DateTime.MinValue;
        lastConfirmAttemptUtc = DateTime.MinValue;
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
        UpdateAutoDutyGearExchange();
        UpdateAutomaticLeveling();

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
                var threshold = configuration.PoeticsPurchaseThreshold;
                if (threshold > 0 && poeticsBalance.Current.HasValue &&
                    poeticsBalance.Current.Value < threshold)
                    thresholdTriggerSuppressed = false;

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
            Status = "Loading area...";
            return;
        }

        var inDuty = condition[ConditionFlag.BoundByDuty] || queueState == ContentsFinderQueueState.InContent;

        // Re-arm only after the verified exchange lowers Poetics below the threshold.
        if (thresholdTriggerSuppressed && configuration.PoeticsPurchaseThreshold > 0 &&
            poeticsBalance.Current.HasValue &&
            poeticsBalance.Current.Value < configuration.PoeticsPurchaseThreshold)
        {
            thresholdTriggerSuppressed = false;
            log.Information("Poetics threshold re-armed after balance fell below {Threshold}.",
                configuration.PoeticsPurchaseThreshold);
        }

        // Finish only the duty already queued/in progress after reaching the configured Poetics trigger.
        if (!stopAfterCurrentDuty && !thresholdTriggerSuppressed &&
            configuration.PoeticsPurchaseThreshold > 0 &&
            poeticsBalance.Current.HasValue &&
            poeticsBalance.Current.Value >= configuration.PoeticsPurchaseThreshold)
        {
            stopAfterCurrentDuty = true;
            thresholdTriggerSuppressed = true;
            log.Information("Poetics purchase threshold reached: {Current}/{Threshold}. No further duty will be queued.",
                poeticsBalance.Current.Value, configuration.PoeticsPurchaseThreshold);
        }

        if (stopAfterCurrentDuty && !inDuty && !wasInDuty && queueState == ContentsFinderQueueState.None)
        {
            StopFarmingAndStartGearExchange("Poetics purchase trigger reached. Farming stopped before another duty.");
            return;
        }
        if (inDuty)
        {
            if (!wasInDuty)
            {
                wasInDuty = true;
                dutyCompleted = false;
                commenceClicked = false;
                npcRegisterSubmitted = false;
                leaveAtUtc = DateTime.MinValue;
                commendation.ResetDuty();
                BeginBossPhaseGate(now, 0, "duty entry");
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
                Stop("Duty ended without a completion signal. Loop paused to avoid re-queueing after an unexpected exit.");
                return;
            }

            dutyCompleted = false;
            commenceClicked = false;
            npcRegisterSubmitted = false;
            StopBossApproachAndHoldForNextDuty();
            if (stopAfterCurrentDuty)
            {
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

    private void StopFarmingAndStartGearExchange(string reason)
    {
        resumeFarmingMode = activeMode;
        Stop(reason);
        resumeAfterGearExchange = true;

        if (!exchangeProfiles.StartGearExchangeWorkflow(out var message))
        {
            if (exchangeProfiles.WorkflowOutcome == ExchangeProfileManager.GearWorkflowOutcome.NoWork)
            {
                Status = $"{reason} No checked gear is missing; resuming farming.";
                log.Information("Poetics threshold reached, but all checked gear is already owned. Farming will resume without repeating this threshold trigger.");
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
        Status = AutoLeaveAfterDuty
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

        if (!AutoLeaveAfterDuty)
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
        ResetVnavApproachState();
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

            if (!TryReleaseBossModToCombat(out var releaseMessage))
            {
                Status = $"At Boss range, but BossMod combat could not be released: {releaseMessage}";
                return;
            }

            vnavApproachCompleted = true;
            Status = "At Boss approach range — BossMod actions and movement are now enabled.";
            log.Information("VNAV approach complete for Boss {Name}; BossMod combat control released.", boss.Name.TextValue);
            return;
        }

        if (vnavApproachCompleted && distance > stopRange + 2f)
            vnavApproachCompleted = false;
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
        if (commenceClicked || now - lastConfirmAttemptUtc < TimeSpan.FromMilliseconds(750))
            return;

        lastConfirmAttemptUtc = now;
        var addon = gameGui.GetAddonByName<AddonContentsFinderConfirm>("ContentsFinderConfirm", 1);
        if (addon == null || !addon->IsReady || !addon->IsVisible || addon->CommenceButton == null)
            return;

        var button = addon->CommenceButton;
        if (!button->IsEnabled || button->AtkComponentBase.OwnerNode == null)
            return;

        if (!ClickCommenceButton(addon, button))
            return;

        commenceClicked = true;
        if (activeMode == FarmingMode.NpcSupport)
            npcCommenceClickedAtUtc = now;
        Status = "Commence clicked — waiting to enter The Porta Decumana.";
        log.Information("Clicked the Duty Finder Commence button.");
    }

    private static bool ClickCommenceButton(AddonContentsFinderConfirm* addon, AtkComponentButton* button)
    {
        var ownerNode = button->AtkComponentBase.OwnerNode;
        if (ownerNode == null)
            return false;

        var currentEvent = ownerNode->AtkResNode.AtkEventManager.Event;
        while (currentEvent != null)
        {
            if (currentEvent->State.EventType == AtkEventType.ButtonClick)
            {
                ((AtkUnitBase*)addon)->ReceiveEvent(
                    currentEvent->State.EventType,
                    (int)currentEvent->Param,
                    currentEvent,
                    null);
                return true;
            }
            currentEvent = currentEvent->NextEvent;
        }
        return false;
    }
}
