using System.Diagnostics;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Party;
using Dalamud.Game.Command;
using Dalamud.Game.DutyState;
using Dalamud.Game.Text;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace PoeticsFactory;

public sealed class Plugin : IDalamudPlugin
{
    private const string CommandName = "/pf";
    private readonly IDalamudPluginInterface pluginInterface;
    private readonly ICommandManager commandManager;
    private readonly IChatGui chatGui;
    private readonly IPluginLog log;
    private readonly IFramework framework;
    private readonly IDutyState dutyState;
    private readonly IClientState clientState;
    private readonly ICondition condition;
    private readonly WindowSystem windowSystem = new("PoeticsFactory");
    private readonly PluginConfiguration configuration;
    private readonly DependencyMonitor dependencies;
    private readonly StylistIntegration stylist;
    private readonly PoeticsBalanceReader poeticsBalance;
    private readonly GameDataCatalog gameDataCatalog;
    private readonly InclusionShopReader inclusionShopReader;
    private readonly ExchangeProfileManager exchangeProfiles;
    private readonly DutyAutomationController automation;
    private readonly SkippyIntegration skippyIntegration;
    private readonly MainWindow mainWindow;
    private DateTime nextDependencyRefreshUtc = DateTime.MinValue;
    private DateTime nextCoreUpdateUtc = DateTime.MinValue;
    private DateTime nextStylistUpdateUtc = DateTime.MinValue;
    private DateTime nextSkippyUpdateUtc = DateTime.MinValue;
    private DateTime nextFrameworkRetryUtc = DateTime.MinValue;
    private DateTime nextSlowUpdateDiagnosticUtc = DateTime.MinValue;

    // Non-rendering integrations are state-machine driven; 10 Hz is sufficient for
    // duty transitions and native UI work, while ready-check and purchase controllers
    // keep their own finer retry timers. Optional IPC integrations are polled slower.
    private static readonly TimeSpan CoreUpdateInterval = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan StylistUpdateInterval = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan SkippyUpdateInterval = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan FrameworkExceptionBackoff = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan SlowUpdateDiagnosticCooldown = TimeSpan.FromSeconds(10);

    public string Name => "Poetics Factory";

    public Plugin(
        IDalamudPluginInterface pluginInterface,
        ICommandManager commandManager,
        IChatGui chatGui,
        IPluginLog log,
        IFramework framework,
        ICondition condition,
        IGameGui gameGui,
        IClientState clientState,
        IDutyState dutyState,
        ISigScanner sigScanner,
        IObjectTable objectTable,
        ITargetManager targetManager,
        IPartyList partyList,
        IDataManager dataManager,
        IGameInventory gameInventory)
    {
        this.pluginInterface = pluginInterface;
        this.commandManager = commandManager;
        this.chatGui = chatGui;
        this.log = log;
        this.framework = framework;
        this.clientState = clientState;
        this.dutyState = dutyState;
        this.condition = condition;

        configuration = pluginInterface.GetPluginConfig() as PluginConfiguration ?? new PluginConfiguration();
        configuration.AutoDutyLevelingModeConfirmed = false; // Reconfirm this runtime mode on every plugin load.
        configuration.PoeticsPurchaseThreshold = Math.Clamp(configuration.PoeticsPurchaseThreshold, 0, 2000);
        configuration.PoeticsReserve = Math.Clamp(configuration.PoeticsReserve, 0, 2000);
        configuration.RequeueDelaySeconds = Math.Clamp(configuration.RequeueDelaySeconds, 1, 120);
        configuration.ExitDelaySeconds = Math.Clamp(configuration.ExitDelaySeconds, 0, 300);
        configuration.IntelligentLevelingRepairThresholdPercent = Math.Clamp(configuration.IntelligentLevelingRepairThresholdPercent, 0, 99);

        if (configuration.Version < 2)
        {
            configuration.AutoLeaveAfterDuty = true;
            configuration.ExitDelaySeconds = 15;
        }

        if (configuration.Version < 4)
        {
            // v0.0.6 adds party message settings; keep existing farming and gear options intact.
            configuration.Version = 4;
        }

        if (configuration.Version < 5)
        {
            configuration.ExchangeProfiles ??= [];
            configuration.SelectedExchangeProfileId ??= string.Empty;
            configuration.Version = 6;
        }

        if (configuration.Version < 6)
        {
            configuration.SelectedGearLevel = 90;
            configuration.SelectedGearSlot = "All";
            configuration.GearSearchQuery ??= string.Empty;
            configuration.Version = 6;
            SaveConfiguration();
        }

        if (configuration.Version < 7)
        {
            // v0.0.20 adds built-in Poetics vendor profiles while preserving existing exchange lists.
            configuration.ExchangeProfiles ??= [];
            configuration.Version = 9;
            SaveConfiguration();
        }

        if (configuration.Version < 8)
        {
            // v0.0.52 requires a fresh confirmation before controlling an AutoDuty loop.
            configuration.AutoDutyLevelingModeConfirmed = false;
            configuration.Version = 8;
            SaveConfiguration();
        }

        if (configuration.Version < 9)
        {
            configuration.AutomaticLevelingEnabled = false;
            configuration.AutomaticLevelingLastCompletedGearLevel = 0;
            configuration.Version = 9;
            SaveConfiguration();
        }

        if (configuration.Version < 10)
        {
            configuration.IntelligentLevelingRepairThresholdPercent =
                Math.Clamp(configuration.IntelligentLevelingRepairThresholdPercent, 0, 99);
            configuration.Version = 11;
            SaveConfiguration();
        }

        if (configuration.Version < 11)
        {
            configuration.SkippyPublicDutySafetyEnabled = true;
            configuration.Version = 11;
            SaveConfiguration();
        }

        if (configuration.Version < 12)
        {
            configuration.AutoMeleeLimitBreakEnabled = true;
            configuration.Version = 12;
            SaveConfiguration();
        }

        if (configuration.Version < 13)
        {
            configuration.MoogleTomestonePriorityMode = false;
            configuration.Version = 13;
            SaveConfiguration();
        }

        if (configuration.Version < 14)
        {
            configuration.AutoAcceptRaiseEnabled = true;
            configuration.Version = 14;
            SaveConfiguration();
        }

        // Reconfirm this runtime mode on every plugin load.
        configuration.AutoDutyLevelingModeConfirmed = false;

        // Blue Mage (ClassJob row 36) is not supported by the standard Poetics gear planner.
        if (configuration.SelectedGearJobId == 36)
        {
            configuration.SelectedGearJobId = 19;
            SaveConfiguration();
        }

        dependencies = new DependencyMonitor(pluginInterface, log);
        dependencies.Refresh();
        stylist = new StylistIntegration(pluginInterface, commandManager, log);
        poeticsBalance = new PoeticsBalanceReader(log);
        var travelService = new LifestreamTravelService(pluginInterface, dataManager, log);
        gameDataCatalog = new GameDataCatalog(dataManager, log);
        var levelingDutyRequirements = new LevelingDutyRequirementCatalog(dataManager, pluginInterface);
        inclusionShopReader = new InclusionShopReader(gameGui, log, gameDataCatalog);
        var vendorShopOpener = new VendorShopOpener(clientState, objectTable, gameGui, log, gameDataCatalog, inclusionShopReader);
        var vendorNavigation = new VendorNavigationController(
            clientState, objectTable, travelService, dependencies, vendorShopOpener, log);
        exchangeProfiles = new ExchangeProfileManager(
            configuration, gameInventory, clientState, targetManager, log, SaveConfiguration,
            gameDataCatalog, inclusionShopReader, poeticsBalance, travelService, dependencies, vendorNavigation, vendorShopOpener);
        var commendation = new AutoCommendation(sigScanner, partyList, objectTable, clientState, log, Print);
        skippyIntegration = new SkippyIntegration(pluginInterface, commandManager, configuration, log, SaveConfiguration);
        automation = new DutyAutomationController(
            dependencies,
            configuration,
            condition,
            gameGui,
            objectTable,
            targetManager,
            clientState,
            dutyState,
            dataManager,
            log,
            commendation,
            stylist,
            partyList,
            poeticsBalance,
            exchangeProfiles,
            levelingDutyRequirements,
            skippyIntegration,
            pluginInterface,
            commandManager,
            SaveConfiguration);

        mainWindow = new MainWindow(configuration, dependencies, automation, poeticsBalance, stylist, exchangeProfiles, SaveConfiguration);
        windowSystem.AddWindow(mainWindow);

        commandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "Poetics Factory: /pf, /pf status, /pf start npc, /pf start party, /pf stop, /pf help"
        });

        dutyState.DutyCompleted += OnDutyCompleted;
        framework.Update += OnFrameworkUpdate;
        pluginInterface.UiBuilder.Draw += DrawUI;
        pluginInterface.UiBuilder.OpenMainUi += OpenMainUi;
        pluginInterface.UiBuilder.OpenConfigUi += OpenMainUi;
        log.Information("Poetics Factory v0.0.92 loaded. Game-state automation is throttled to 10 Hz; BossMod AI IPC is cached between phase changes, Skippy/Stylist polling is rate-limited, and unexpected managed update errors trigger a safety stop.");
    }

    /// <summary>
    /// Runs game-state polling, navigation and native addon interactions on the game's
    /// framework update thread. These operations must not execute from UiBuilder.Draw,
    /// which is reserved for rendering plugin windows.
    /// </summary>
    private void OnFrameworkUpdate(IFramework framework)
    {
        var now = DateTime.UtcNow;
        if (now < nextFrameworkRetryUtc)
            return;

        try
        {
            if (now >= nextDependencyRefreshUtc)
            {
                dependencies.Refresh();
                stylist.RefreshStatus();
                nextDependencyRefreshUtc = now.AddSeconds(3);
            }

            // These readers already have internal 750 ms / 2 s caches.
            poeticsBalance.Update(clientState.IsLoggedIn);
            exchangeProfiles.RefreshInventory(clientState.IsLoggedIn);

            if (now >= nextCoreUpdateUtc)
            {
                nextCoreUpdateUtc = now.Add(CoreUpdateInterval);
                var updateStarted = Stopwatch.GetTimestamp();

                exchangeProfiles.RefreshExchangeShop();
                exchangeProfiles.TickVendorTravel();
                exchangeProfiles.TickVendorShopOpener();
                exchangeProfiles.TickAutomaticPurchase();
                exchangeProfiles.TickGearExchangeWorkflow();
                dependencies.TickVnav();
                automation.Update();

                var elapsed = Stopwatch.GetElapsedTime(updateStarted);
                if (elapsed >= TimeSpan.FromMilliseconds(80) &&
                    now >= nextSlowUpdateDiagnosticUtc)
                {
                    nextSlowUpdateDiagnosticUtc = now.Add(SlowUpdateDiagnosticCooldown);
                    log.Warning(
                        "Poetics Factory's 10 Hz game-state update took {ElapsedMs:F1} ms. Duty={InDuty}; automation={AutomationStatus}; exchange={ExchangeStatus}.",
                        elapsed.TotalMilliseconds,
                        condition[ConditionFlag.BoundByDuty],
                        automation.Status,
                        exchangeProfiles.GearWorkflowStatus);
                }
            }

            if (now >= nextStylistUpdateUtc)
            {
                nextStylistUpdateUtc = now.Add(StylistUpdateInterval);
                stylist.Update();
            }

            if (now >= nextSkippyUpdateUtc)
            {
                nextSkippyUpdateUtc = now.Add(SkippyUpdateInterval);
                skippyIntegration.Update(clientState.IsLoggedIn, condition[ConditionFlag.BoundByDuty]);
            }
        }
        catch (Exception ex)
        {
            // Never let an unexpected managed exception keep a movement/combat lease
            // or an automatic purchase queue running. Back off before retrying the
            // framework loop, and restore integrations best-effort.
            nextFrameworkRetryUtc = DateTime.UtcNow.Add(FrameworkExceptionBackoff);
            log.Error(ex,
                "Unexpected exception in Poetics Factory framework update. Automation and exchange are being stopped for safety; retrying the update loop after {BackoffSeconds}s.",
                FrameworkExceptionBackoff.TotalSeconds);

            try { automation.Stop("Safety stop: an unexpected Poetics Factory update error occurred. Check Dalamud.log before restarting."); }
            catch (Exception cleanupException) { log.Error(cleanupException, "Could not stop automation after a framework update error."); }

            try { exchangeProfiles.StopGearExchangeWorkflow("Safety stop after an unexpected framework update error."); }
            catch (Exception cleanupException) { log.Error(cleanupException, "Could not stop the gear exchange workflow after a framework update error."); }

            try { exchangeProfiles.StopAutomaticPurchase("Safety stop after an unexpected framework update error."); }
            catch (Exception cleanupException) { log.Error(cleanupException, "Could not stop automatic purchasing after a framework update error."); }

            try { exchangeProfiles.StopVendorTravel(); }
            catch (Exception cleanupException) { log.Error(cleanupException, "Could not stop vendor travel after a framework update error."); }

            try { exchangeProfiles.StopVendorShopOpener(); }
            catch (Exception cleanupException) { log.Error(cleanupException, "Could not stop the vendor shop opener after a framework update error."); }

            try { dependencies.RequestStopVnav(); }
            catch (Exception cleanupException) { log.Error(cleanupException, "Could not request VNAV stop after a framework update error."); }

            try { dependencies.RestoreCombat(); }
            catch (Exception cleanupException) { log.Error(cleanupException, "Could not restore BossMod after a framework update error."); }

            try { dependencies.EndTextAdvanceControl(); }
            catch (Exception cleanupException) { log.Error(cleanupException, "Could not release TextAdvance control after a framework update error."); }
        }
    }

    /// <summary>
    /// Draw callback is intentionally limited to ImGui/window rendering.
    /// </summary>
    private void DrawUI()
    {
        windowSystem.Draw();
    }

    private void OpenMainUi() => mainWindow.IsOpen = true;

    private void SaveConfiguration()
    {
        try
        {
            configuration.Version = 11;
            pluginInterface.SavePluginConfig(configuration);
        }
        catch (Exception ex)
        {
            log.Error(ex, "Failed to save Poetics Factory configuration.");
            Print("[Poetics Factory] Could not save settings. See the Dalamud log.");
        }
    }

    private void OnCommand(string command, string args)
    {
        var parts = (args ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0 || parts[0].Equals("ui", StringComparison.OrdinalIgnoreCase))
        {
            OpenMainUi();
            return;
        }

        switch (parts[0].ToLowerInvariant())
        {
            case "help":
                Print("Commands: /pf | /pf status | /pf start npc | /pf start party | /pf stop");
                break;
            case "status":
                dependencies.Refresh();
                poeticsBalance.Update(clientState.IsLoggedIn, force: true);
                Print($"Poetics: {poeticsBalance.Display}; Automation: {automation.Status}; BossMod: {dependencies.BossModStatus}; vnavmesh: {dependencies.VnavStatus}; TextAdvance: {dependencies.TextAdvanceStatus}; Stylist: {stylist.Status}");
                break;
            case "start":
                if (parts.Length < 2 ||
                    (!parts[1].Equals("npc", StringComparison.OrdinalIgnoreCase) &&
                     !parts[1].Equals("party", StringComparison.OrdinalIgnoreCase)))
                {
                    Print("Usage: /pf start npc  OR  /pf start party");
                    return;
                }

                configuration.SelectedFarmingMode = parts[1].Equals("npc", StringComparison.OrdinalIgnoreCase)
                    ? FarmingMode.NpcSupport : FarmingMode.PartyFinder;
                SaveConfiguration();
                automation.Start(configuration.SelectedFarmingMode);
                OpenMainUi();
                break;
            case "stop":
                automation.Stop("Stopped by user.");
                Print("Automation stopped.");
                break;
            case "gear":
            case "exchange":
                OpenMainUi();
                break;
            default:
                Print("Unknown command. Use /pf help.");
                break;
        }
    }

    private void OnDutyCompleted(IDutyStateEventArgs args) => automation.OnDutyCompleted();

    private void Print(string message)
    {
        try
        {
            chatGui.Print(new XivChatEntry { Type = XivChatType.Echo, Message = message });
        }
        catch (Exception ex)
        {
            log.Debug(ex, "Could not print a Poetics Factory Echo message.");
        }
    }

    public void Dispose()
    {
        dutyState.DutyCompleted -= OnDutyCompleted;
        framework.Update -= OnFrameworkUpdate;
        pluginInterface.UiBuilder.Draw -= DrawUI;
        pluginInterface.UiBuilder.OpenMainUi -= OpenMainUi;
        pluginInterface.UiBuilder.OpenConfigUi -= OpenMainUi;
        commandManager.RemoveHandler(CommandName);
        automation.Stop("Plugin unloaded.");
        exchangeProfiles.StopVendorTravel();
        exchangeProfiles.StopVendorShopOpener();
        skippyIntegration.Dispose(condition[ConditionFlag.BoundByDuty]);
        dependencies.Dispose();
        log.Information("Poetics Factory unloaded.");
    }
}
