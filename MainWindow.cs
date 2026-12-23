using System.Globalization;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace PoeticsFactory;

internal sealed class MainWindow : Window
{
    private static readonly Vector4 AccentColor = new(0.48f, 0.72f, 1.00f, 1f);
    private static readonly Vector4 GoodColor = new(0.35f, 0.86f, 0.52f, 1f);
    private static readonly Vector4 WarningColor = new(1.00f, 0.66f, 0.25f, 1f);
    private static readonly Vector4 MutedColor = new(0.62f, 0.66f, 0.73f, 1f);

    private readonly PluginConfiguration configuration;
    private readonly DependencyMonitor dependencies;
    private readonly DutyAutomationController automation;
    private readonly PoeticsBalanceReader poeticsBalance;
    private readonly StylistIntegration stylist;
    private readonly ExchangeProfileManager exchangeProfiles;
    private readonly Action saveConfiguration;
    private string gearCandidateCacheKey = string.Empty;
    private IReadOnlyList<GameItemRecord> gearCandidateCache = Array.Empty<GameItemRecord>();
    private string gearSelectionFeedback = string.Empty;

    public MainWindow(
        PluginConfiguration configuration,
        DependencyMonitor dependencies,
        DutyAutomationController automation,
        PoeticsBalanceReader poeticsBalance,
        StylistIntegration stylist,
        ExchangeProfileManager exchangeProfiles,
        Action saveConfiguration)
        : base("Poetics Factory")
    {
        this.configuration = configuration;
        this.dependencies = dependencies;
        this.automation = automation;
        this.poeticsBalance = poeticsBalance;
        this.stylist = stylist;
        this.exchangeProfiles = exchangeProfiles;
        this.saveConfiguration = saveConfiguration;
        Size = new Vector2(760, 760);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void Draw()
    {
        DrawHeader();
        DrawPoeticsPanel();
        DrawRuntimePanel();
        DrawDependencyPanel();

        if (ImGui.BeginTabBar("##PoeticsFactoryTabs"))
        {
            if (ImGui.BeginTabItem("Leveling")) { DrawLevelingTab(); ImGui.EndTabItem(); }
            if (ImGui.BeginTabItem("Overview")) { DrawOverviewTab(); ImGui.EndTabItem(); }
            if (ImGui.BeginTabItem("Farming")) { DrawFarmingTab(); ImGui.EndTabItem(); }
            if (ImGui.BeginTabItem("Gear")) { DrawGearTab(); ImGui.EndTabItem(); }
            if (ImGui.BeginTabItem("Exchange")) { DrawExchangeTab(); ImGui.EndTabItem(); }
            ImGui.EndTabBar();
        }
    }

    private void DrawHeader()
    {
        ImGui.TextColored(AccentColor, "POETICS FACTORY");
        ImGui.SameLine();
        var version = typeof(MainWindow).Assembly.GetName().Version;
        var versionText = version == null ? "unknown" : $"{version.Major}.{version.Minor}.{Math.Max(0, version.Build)}";
        ImGui.TextDisabled($"v{versionText}  |  TESTING");
        ImGui.SameLine();
        ImGui.TextDisabled(configuration.MoogleTomestonePriorityMode
            ? "MOOGLE TREASURE TROVE · PARTY DUTY FINDER ONLY"
            : "Poetics · Gear · Leveling");
        ImGui.Separator();
    }

    private void DrawPoeticsPanel()
    {
        ImGui.BeginChild("##PoeticsBalance", new Vector2(0, 54), true, ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse);
        ImGui.TextDisabled("CURRENT ALLAGAN TOMESTONES OF POETICS");
        var current = poeticsBalance.Current;
        ImGui.TextColored(AccentColor, current.HasValue
            ? current.Value.ToString("N0", CultureInfo.InvariantCulture) + " / 2,000"
            : "Unavailable");
        ImGui.EndChild();
    }

    private void DrawRuntimePanel()
    {
        ImGui.BeginChild("##RuntimePanel", new Vector2(0, 64), true, ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse);
        ImGui.TextColored(automation.IsRunning ? GoodColor : MutedColor,
            automation.IsRunning ? "AUTOMATION ACTIVE" : "AUTOMATION STOPPED");
        ImGui.SameLine();
        if (automation.IsRunning)
        {
            if (ImGui.Button("Stop automation", new Vector2(160, 30)))
                automation.Stop("Stopped by user.");
        }
        else if (ImGui.Button("Start selected mode", new Vector2(160, 30)))
        {
            automation.Start(configuration.SelectedFarmingMode);
        }
        ImGui.SameLine();
        ImGui.TextDisabled(automation.Status);
        ImGui.EndChild();
    }

    private void DrawDependencyPanel()
    {
        var allReady = dependencies.AutomationDependenciesReady;
        var summary = allReady ? "Ready" : "Needs attention";
        if (!ImGui.CollapsingHeader($"Dependencies · {summary}"))
            return;

        DrawDependencyStatus("BossMod / VBM", dependencies.BossModReady, dependencies.BossModStatus);
        DrawDependencyStatus("vnavmesh", dependencies.VnavReady, dependencies.VnavStatus);
        DrawDependencyStatus("TextAdvance", dependencies.TextAdvanceReady, dependencies.TextAdvanceStatus);

        if (!allReady)
        {
            ImGui.Spacing();
            ImGui.TextColored(WarningColor, "Install, enable and load the missing dependencies before starting farming automation.");
        }
    }

    private static void DrawDependencyStatus(string name, bool ready, string status)
    {
        ImGui.TextDisabled(name);
        ImGui.SameLine(150);
        ImGui.TextColored(ready ? GoodColor : WarningColor, ready ? "Ready" : "Unavailable");
        if (!ready && !string.IsNullOrWhiteSpace(status))
            ImGui.TextWrapped(status);
    }

    private static void DrawSection(string title, string description)
    {
        ImGui.TextColored(AccentColor, title);
        if (!string.IsNullOrWhiteSpace(description) && ImGui.IsItemHovered())
            ImGui.SetTooltip(description);
        ImGui.Separator();
    }

    private void DrawOverviewTab()
    {
        ImGui.Spacing();
        DrawSection("At a glance", "Current character currency and automation settings.");
        DrawInfoRow("Current Poetics", poeticsBalance.Display);
        DrawInfoRow("Farming mode", configuration.SelectedFarmingMode == FarmingMode.NpcSupport ? "NPC Duty Support" : "Party Duty Finder");
        var configuredThreshold = configuration.PoeticsPurchaseThreshold;
        var effectiveThreshold = automation.EffectivePoeticsPurchaseThreshold;
        var triggerDisplay = configuration.MoogleTomestonePriorityMode
            ? "Disabled — Moogle Treasure Trove priority"
            : effectiveThreshold == configuredThreshold
                ? $"{configuredThreshold.ToString("N0", CultureInfo.InvariantCulture)} / 2,000"
                : $"{effectiveThreshold.ToString("N0", CultureInfo.InvariantCulture)} / 2,000 (configured {configuredThreshold.ToString("N0", CultureInfo.InvariantCulture)}; shortfall recovery)";
        DrawInfoRow("Next exchange trigger", triggerDisplay);
        DrawInfoRow("Missing selected gear", configuration.MoogleTomestonePriorityMode
            ? "Ignored while Moogle priority is active"
            : exchangeProfiles.HasMissingSelectedGear ? "Yes" : "No");
        DrawInfoRow("Poetics reserve", configuration.PoeticsReserve.ToString("N0", CultureInfo.InvariantCulture));

        ImGui.Spacing();
        DrawSection("Automation risk", "Third-party automation may violate the game's rules or policies.");
        ImGui.TextWrapped("Unofficial third-party automation may carry account risks. Use at your own discretion.");
        var acknowledged = configuration.RiskAcknowledged;
        if (ImGui.Checkbox("I understand the risks and accept responsibility for my use", ref acknowledged))
        {
            configuration.RiskAcknowledged = acknowledged;
            saveConfiguration();
        }
    }

    private static void DrawInfoRow(string label, string value)
    {
        ImGui.TextDisabled(label);
        ImGui.SameLine(190);
        ImGui.Text(value);
    }

    private void DrawFarmingTab()
    {
        ImGui.Spacing();
        DrawSection("Moogle Treasure Trove priority", "Use Party Duty Finder only. Poetics balance, selected gear, and gear collection progress will not interrupt farming or trigger equipment purchases.");
        var mooglePriority = configuration.MoogleTomestonePriorityMode;
        if (ImGui.Checkbox("Prioritize Moogle Treasure Trove tomestones (Party Duty Finder only)", ref mooglePriority))
        {
            if (!automation.SetMoogleTomestonePriorityMode(mooglePriority))
                ImGui.TextWrapped(automation.Status);
        }

        if (configuration.MoogleTomestonePriorityMode)
        {
            ImGui.TextColored(GoodColor, "ACTIVE — Party Duty Finder is forced; automatic Poetics gear exchange and purchases are disabled.");
            ImGui.TextWrapped(automation.Status);
            DrawInfoRow("Poetics threshold", "Ignored");
            DrawInfoRow("Gear collection planner", "Saved, but not used in this mode");
        }

        ImGui.Spacing();
        DrawSection("Farming mode", configuration.MoogleTomestonePriorityMode
            ? "Moogle priority mode forces Party Duty Finder."
            : "Choose how to farm The Porta Decumana.");
        if (configuration.MoogleTomestonePriorityMode)
        {
            ImGui.TextColored(AccentColor, "Party Duty Finder (required)");
        }
        else
        {
            if (ImGui.RadioButton("NPC Duty Support", configuration.SelectedFarmingMode == FarmingMode.NpcSupport))
            {
                configuration.SelectedFarmingMode = FarmingMode.NpcSupport;
                saveConfiguration();
            }
            ImGui.SameLine();
            if (ImGui.RadioButton("Party Duty Finder", configuration.SelectedFarmingMode == FarmingMode.PartyFinder))
            {
                configuration.SelectedFarmingMode = FarmingMode.PartyFinder;
                saveConfiguration();
            }
        }

        ImGui.Spacing();
        DrawSection("Duty settings", "Shared settings for NPC Duty Support and Party Duty Finder.");
        var autoAccept = automation.AutoAcceptDutyPop;
        if (ImGui.Checkbox("Auto-accept duty", ref autoAccept))
            automation.AutoAcceptDutyPop = autoAccept;

        var autoAcceptRaise = automation.AutoAcceptRaiseEnabled;
        if (ImGui.Checkbox("Automatically accept party resurrection", ref autoAcceptRaise))
            automation.AutoAcceptRaiseEnabled = autoAcceptRaise;
        ImGui.TextDisabled(automation.AutoAcceptRaiseStatus);

        var autoLeave = automation.AutoLeaveAfterDuty;
        if (ImGui.Checkbox("Leave duty automatically", ref autoLeave))
            automation.AutoLeaveAfterDuty = autoLeave;

        ImGui.SetNextItemWidth(150);
        var exitDelay = automation.ExitDelaySeconds;
        if (ImGui.InputInt("Leave delay (seconds)", ref exitDelay))
            automation.ExitDelaySeconds = exitDelay;

        ImGui.SetNextItemWidth(150);
        var requeueDelay = automation.RequeueDelaySeconds;
        if (ImGui.InputInt("Re-queue delay (seconds)", ref requeueDelay))
            automation.RequeueDelaySeconds = requeueDelay;

        var autoCommendation = automation.AutoCommendationEnabled;
        if (ImGui.Checkbox("Auto-commend a party member", ref autoCommendation))
            automation.AutoCommendationEnabled = autoCommendation;
        if (configuration.SelectedFarmingMode == FarmingMode.PartyFinder)
            ImGui.TextDisabled(automation.CommendationStatus);

        var autoMeleeLimitBreak = automation.AutoMeleeLimitBreakEnabled;
        if (ImGui.Checkbox("Automatically use melee Limit Break in The Porta Decumana", ref autoMeleeLimitBreak))
            automation.AutoMeleeLimitBreakEnabled = autoMeleeLimitBreak;
        ImGui.TextDisabled(automation.AutoMeleeLimitBreakStatus);
        ImGui.TextWrapped("Phase one: use the highest available melee LB once at least one bar is ready. Phase two: hold LB until Ultima's hard-enrage cast and the full party-size gauge (LB2 in this four-player duty). The controller retries no more than once every 3 seconds and waits for player movement to settle before sending the action.");

        if (ImGui.CollapsingHeader("Duty automation details"))
        {
            if (configuration.SelectedFarmingMode == FarmingMode.NpcSupport)
            {
                ImGui.TextWrapped("NPC Duty Support starts The Porta Decumana with its fixed NPC party. Start outside a duty and without a player group.");
            }
            else
            {
                ImGui.TextDisabled("Automatic commendation applies only to Party Duty Finder runs.");
            }

            ImGui.Spacing();
            ImGui.TextColored(AccentColor, "Boss approach");
            ImGui.TextWrapped("BossMod waits for party cutscenes to end. VNAV approaches the boss to a hitbox-safe range; BossMod resumes movement and combat only after VNAV stops.");
        }

        if (ImGui.CollapsingHeader("Party chat messages"))
        {
            var entryEnabled = automation.EntryMessageEnabled;
            if (ImGui.Checkbox("Send a greeting when entering a duty", ref entryEnabled))
                automation.EntryMessageEnabled = entryEnabled;
            var entryMessage = automation.EntryMessage;
            ImGui.SetNextItemWidth(-1);
            if (ImGui.InputText("Entry message", ref entryMessage, 256))
                automation.EntryMessage = entryMessage;

            var completionEnabled = automation.CompletionMessageEnabled;
            if (ImGui.Checkbox("Send a thank-you message when the duty completes", ref completionEnabled))
                automation.CompletionMessageEnabled = completionEnabled;
            var completionMessage = automation.CompletionMessage;
            ImGui.SetNextItemWidth(-1);
            if (ImGui.InputText("Completion message", ref completionMessage, 256))
                automation.CompletionMessage = completionMessage;

            if (ImGui.Button("Apply English"))
            {
                automation.EntryMessage = "Hello! Thanks in advance!";
                automation.CompletionMessage = "Thanks for the run! Good game, everyone!";
            }
            ImGui.SameLine();
            if (ImGui.Button("Apply Japanese"))
            {
                automation.EntryMessage = "よろしくお願いします！";
                automation.CompletionMessage = "ありがとうございました！お疲れ様でした！";
            }
            ImGui.TextDisabled("Messages are sent after party cutscenes, with a randomized 1–3 second entry delay.");
        }
    }

    private static string GetJobRoleLabel(uint jobId) => jobId switch
    {
        19 or 21 or 32 or 37 => "Tank",
        24 or 28 or 33 or 40 => "Healer",
        20 or 22 or 30 or 34 or 39 or 41 => "Melee DPS",
        23 or 31 or 38 => "Physical Ranged DPS",
        25 or 27 or 35 or 42 => "Magical Ranged DPS",
        _ => "Other"
    };

    private void DrawGearTab()
    {
        ImGui.Spacing();
        DrawSection("Poetics management", "The default purchase trigger is 1,900 to reduce the chance of reaching the 2,000 cap.");
        ImGui.TextDisabled("Current balance: " + poeticsBalance.Display);
        if (configuration.MoogleTomestonePriorityMode)
            ImGui.TextColored(GoodColor, "Moogle priority is active: this planner is preserved, but its automatic gear exchange and purchase triggers are disabled.");

        var threshold = configuration.PoeticsPurchaseThreshold;
        ImGui.SetNextItemWidth(180);
        if (ImGui.InputInt("Start purchase at Poetics", ref threshold))
        {
            configuration.PoeticsPurchaseThreshold = Math.Clamp(threshold, 0, 2000);
            saveConfiguration();
        }

        var reserve = configuration.PoeticsReserve;
        ImGui.SetNextItemWidth(180);
        if (ImGui.InputInt("Keep this many Poetics in reserve", ref reserve))
        {
            configuration.PoeticsReserve = Math.Clamp(reserve, 0, 2000);
            saveConfiguration();
        }

        ImGui.Spacing();
        DrawSection("Gear collection planner", "Choose a job, gear level and slot. Check any Poetics item; the plugin automatically saves it under the correct built-in exchange NPC for that gear series.");

        var jobs = exchangeProfiles.Jobs;
        var selectedJob = jobs.FirstOrDefault(x => x.Id == configuration.SelectedGearJobId);
        var jobPreview = selectedJob == null ? "Select a job" : $"{selectedJob.Name} ({selectedJob.Abbreviation})";
        ImGui.SetNextItemWidth(300);
        if (ImGui.BeginCombo("Combat job", jobPreview))
        {
            foreach (var role in new[] { "Tank", "Healer", "Melee DPS", "Physical Ranged DPS", "Magical Ranged DPS", "Other" })
            {
                var roleJobs = jobs
                    .Where(job => string.Equals(GetJobRoleLabel(job.Id), role, StringComparison.Ordinal))
                    .OrderBy(job => job.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ToArray();
                if (roleJobs.Length == 0)
                    continue;

                ImGui.TextDisabled(role);
                foreach (var job in roleJobs)
                {
                    var isSelected = job.Id == configuration.SelectedGearJobId;
                    if (ImGui.Selectable($"{job.Name} ({job.Abbreviation})", isSelected))
                    {
                        configuration.SelectedGearJobId = job.Id;
                        saveConfiguration();
                    }
                    if (isSelected)
                        ImGui.SetItemDefaultFocus();
                }
            }
            ImGui.EndCombo();
        }

        var gearLevels = new[] { 50, 60, 70, 80, 90 };
        ImGui.SetNextItemWidth(180);
        if (ImGui.BeginCombo("Poetics gear level", $"Level {configuration.SelectedGearLevel}"))
        {
            foreach (var level in gearLevels)
            {
                var isSelected = configuration.SelectedGearLevel == level;
                if (ImGui.Selectable($"Level {level}", isSelected))
                {
                    configuration.SelectedGearLevel = level;
                    saveConfiguration();
                }
                if (isSelected)
                    ImGui.SetItemDefaultFocus();
            }
            ImGui.EndCombo();
        }

        var slotOptions = new[]
        {
            ("All", "All equipment slots"),
            ("Weapons", "Weapons (Main Hand + Off Hand / Shield)"),
            ("MainHand", "Main Hand"),
            ("OffHand", "Off Hand / Shield"),
            ("Head", "Head"),
            ("Body", "Body"),
            ("Gloves", "Hands"),
            ("Legs", "Legs"),
            ("Feet", "Feet"),
            ("Ears", "Earrings"),
            ("Neck", "Necklace"),
            ("Wrists", "Bracelets"),
            ("FingerL", "Ring")
        };
        var selectedSlotLabel = slotOptions.FirstOrDefault(x => x.Item1 == configuration.SelectedGearSlot).Item2;
        if (string.IsNullOrWhiteSpace(selectedSlotLabel))
            selectedSlotLabel = "All equipment slots";
        ImGui.SetNextItemWidth(220);
        if (ImGui.BeginCombo("Equipment slot", selectedSlotLabel))
        {
            foreach (var slot in slotOptions)
            {
                var isSelected = configuration.SelectedGearSlot == slot.Item1;
                if (ImGui.Selectable(slot.Item2, isSelected))
                {
                    configuration.SelectedGearSlot = slot.Item1;
                    saveConfiguration();
                }
                if (isSelected)
                    ImGui.SetItemDefaultFocus();
            }
            ImGui.EndCombo();
        }

        var gearQuery = configuration.GearSearchQuery;
        ImGui.SetNextItemWidth(-1);
        if (ImGui.InputText("Filter item names (current client language)", ref gearQuery, 128))
        {
            configuration.GearSearchQuery = gearQuery;
            saveConfiguration();
        }

        var protectOwnedGear = configuration.ProtectOwnedGear;
        if (ImGui.Checkbox("Limit already owned gear (one copy; rings up to two)", ref protectOwnedGear))
        {
            configuration.ProtectOwnedGear = protectOwnedGear;
            saveConfiguration();
        }
        if (selectedJob == null)
        {
            ImGui.TextColored(WarningColor, "The current client job sheet did not return a combat job list.");
        }
        else
        {
            // Keep the candidate snapshot stable while the user changes profile selection.
            // Rebuild only when the actual search criteria or client language changes.
            var requestedSlot = configuration.SelectedGearSlot == "All" ? string.Empty : configuration.SelectedGearSlot;
            var candidateKey = string.Join("|",
                configuration.GearSearchQuery,
                configuration.SelectedGearLevel.ToString(CultureInfo.InvariantCulture),
                selectedJob.Abbreviation,
                requestedSlot,
                exchangeProfiles.LanguageCode);
            if (!string.Equals(candidateKey, gearCandidateCacheKey, StringComparison.Ordinal))
            {
                gearCandidateCache = exchangeProfiles.SearchItems(
                        configuration.GearSearchQuery,
                        configuration.SelectedGearLevel,
                        selectedJob.Abbreviation,
                        requestedSlot,
                        100)
                    .Where(exchangeProfiles.CanPlanItem)
                    .ToArray();
                gearCandidateCacheKey = candidateKey;
            }

            var candidates = gearCandidateCache;

            ImGui.TextDisabled($"{candidates.Count} item(s) match the current filters.");
            ImGui.BeginDisabled(candidates.Count == 0);
            if (ImGui.Button("Select all shown"))
            {
                exchangeProfiles.AddOrSelectItems(candidates.Select(item => item.ItemId), out var message);
                gearSelectionFeedback = message;
            }
            ImGui.SameLine();
            if (ImGui.Button("Clear shown selections"))
            {
                var cleared = exchangeProfiles.SetProfileItemsEnabled(candidates.Select(item => item.ItemId), false);
                gearSelectionFeedback = $"Cleared {cleared} selection(s) from the current filtered list.";
            }
            ImGui.EndDisabled();

            if (ImGui.Button("Clear all selections"))
            {
                var cleared = exchangeProfiles.ClearAllProfileItemSelections();
                gearSelectionFeedback = $"Cleared {cleared} selection(s) across all jobs, levels, slots and vendors.";
            }

            if (ImGui.BeginChild("##GearPlanCandidates", new Vector2(0, 250), true))
            {
                if (candidates.Count == 0)
                {
                    ImGui.TextDisabled("No items match this job, level, slot and search text. Try Weapons, All equipment slots, or a shorter name.");
                }

                foreach (var item in candidates)
                {
                    var existing = exchangeProfiles.FindProfileItem(item.ItemId);
                    var checkedState = existing?.Enabled == true;
                    ImGui.PushID((int)item.ItemId);

                    // The item name is part of the checkbox label, so the full label is clickable.
                    if (ImGui.Checkbox(item.Name, ref checkedState))
                    {
                        if (checkedState)
                        {
                            exchangeProfiles.AddOrSelectItem(item.ItemId, out var message);
                            gearSelectionFeedback = message;
                        }
                        else
                        {
                            exchangeProfiles.SetProfileItemEnabled(item.ItemId, false);
                            gearSelectionFeedback = $"Disabled {item.Name} in the selected gear plan.";
                        }
                    }

                    var existingEntry = exchangeProfiles.FindProfileItem(item.ItemId);
                    var remainingQuantity = existingEntry == null ? 1 : exchangeProfiles.GetMissingCount(existingEntry);
                    var ownedQuantity = exchangeProfiles.GetOwnedCount(item.ItemId);
                    ImGui.SameLine();
                    ImGui.TextDisabled("To acquire");
                    ImGui.SameLine();
                    ImGui.SetNextItemWidth(72);
                    ImGui.BeginDisabled(existingEntry?.Enabled != true);
                    if (ImGui.InputInt("##RemainingQuantity", ref remainingQuantity) && existingEntry != null)
                        exchangeProfiles.SetRemainingQuantity(existingEntry, remainingQuantity);
                    ImGui.EndDisabled();
                    ImGui.SameLine();
                    ImGui.TextDisabled($"Owned {ownedQuantity}");

                    ImGui.TextDisabled($"iLvl {item.ItemLevel} · Req. Lv.{item.EquipLevel} · {string.Join("/", item.Slots)}");
                    ImGui.SameLine();
                    ImGui.TextDisabled($"→ {exchangeProfiles.GetVendorSummary(item)}");
                    if (!string.IsNullOrWhiteSpace(item.ItemSeries))
                    {
                        ImGui.SameLine();
                        ImGui.TextDisabled($"[{item.ItemSeries}]");
                    }
                    ImGui.PopID();
                }

                if (!string.IsNullOrWhiteSpace(gearSelectionFeedback))
                    ImGui.TextColored(GoodColor, gearSelectionFeedback);
                ImGui.EndChild();
            }
        }

        ImGui.TextDisabled($"Saved gear plan: {exchangeProfiles.PlannedItemCount} item(s) across {exchangeProfiles.PlannedVendorCount} vendor location(s).");
        ImGui.Spacing();
        DrawSection("Current farming status", "Live farming / Duty Finder state. This is separate from the result of the previous gear exchange.");
        if (automation.IsRunning)
        {
            ImGui.TextColored(GoodColor, "AUTOMATION ACTIVE");
            DrawInfoRow("Farming mode", automation.ActiveFarmingMode == FarmingMode.NpcSupport
                ? "NPC Duty Support"
                : "Party Duty Finder");
            var farmingStatus = automation.Status;
            if (automation.ActiveFarmingMode == FarmingMode.PartyFinder &&
                farmingStatus.StartsWith("Queued for The Porta Decumana", StringComparison.OrdinalIgnoreCase))
            {
                DrawInfoRow("Duty Finder", "Queued — waiting for a match");
                ImGui.TextWrapped("Duty registration has been sent successfully. The plugin is waiting for Duty Finder to match a party; no Commence prompt is expected until a match is found.");
                ImGui.TextDisabled(farmingStatus);
            }
            else if (automation.ActiveFarmingMode == FarmingMode.PartyFinder &&
                     farmingStatus.StartsWith("Accepted", StringComparison.OrdinalIgnoreCase))
            {
                DrawInfoRow("Duty Finder", "Accepted — waiting to enter the instance");
                ImGui.TextDisabled(farmingStatus);
            }
            else
            {
                ImGui.TextWrapped(farmingStatus);
            }
        }
        else if (exchangeProfiles.IsGearWorkflowRunning)
        {
            ImGui.TextColored(WarningColor, "GEAR EXCHANGE ACTIVE");
            ImGui.TextWrapped(exchangeProfiles.GearWorkflowStatus);
        }
        else
        {
            ImGui.TextColored(MutedColor, "FARMING STOPPED");
            ImGui.TextWrapped(automation.Status);
        }

        var configuredThreshold = configuration.PoeticsPurchaseThreshold;
        var effectiveThreshold = automation.EffectivePoeticsPurchaseThreshold;
        var nextTrigger = effectiveThreshold == configuredThreshold
            ? $"{configuredThreshold.ToString("N0", CultureInfo.InvariantCulture)}"
            : $"{effectiveThreshold.ToString("N0", CultureInfo.InvariantCulture)} (configured {configuredThreshold.ToString("N0", CultureInfo.InvariantCulture)}; shortfall recovery)";
        DrawInfoRow("Current Poetics", poeticsBalance.Display);
        DrawInfoRow("Next exchange trigger", nextTrigger);
        DrawInfoRow("Missing selected gear", exchangeProfiles.HasMissingSelectedGear ? "Yes" : "No");

        ImGui.Spacing();
        DrawSection("Last gear exchange result", "Historical result of the most recent exchange attempt. It does not indicate whether farming is currently running.");
        if (exchangeProfiles.WorkflowOutcome == ExchangeProfileManager.GearWorkflowOutcome.Failed &&
            exchangeProfiles.RequiredCurrencyShortfall > 0)
        {
            ImGui.TextColored(WarningColor, $"Previous exchange paused: insufficient Poetics (short by {exchangeProfiles.RequiredCurrencyShortfall:N0}).");
            ImGui.TextWrapped(exchangeProfiles.GearWorkflowStatus);
            if (automation.IsRunning)
                ImGui.TextColored(GoodColor, "The previous exchange has handed control back to farming.");
        }
        else if (exchangeProfiles.WorkflowOutcome == ExchangeProfileManager.GearWorkflowOutcome.Completed)
        {
            ImGui.TextColored(GoodColor, "Previous exchange completed and inventory verification passed.");
            ImGui.TextWrapped(exchangeProfiles.GearWorkflowStatus);
        }
        else if (exchangeProfiles.WorkflowOutcome == ExchangeProfileManager.GearWorkflowOutcome.NoWork)
        {
            ImGui.TextDisabled("No exchange was needed for the last attempt.");
            ImGui.TextWrapped(exchangeProfiles.GearWorkflowStatus);
        }
        else if (exchangeProfiles.WorkflowOutcome == ExchangeProfileManager.GearWorkflowOutcome.Failed)
        {
            ImGui.TextColored(WarningColor, "Previous exchange did not complete.");
            ImGui.TextWrapped(exchangeProfiles.GearWorkflowStatus);
        }
        else
        {
            ImGui.TextDisabled("No previous gear exchange result.");
        }

        if (exchangeProfiles.IsGearWorkflowRunning)
        {
            if (ImGui.Button("Stop selected gear exchange", new Vector2(260, 30)))
                exchangeProfiles.StopGearExchangeWorkflow();
        }
        else
        {
            ImGui.BeginDisabled(automation.IsRunning || !exchangeProfiles.IsLoggedIn);
            if (ImGui.Button("Start selected-gear exchange", new Vector2(300, 34)))
            {
                if (!exchangeProfiles.StartGearExchangeWorkflow(out var result))
                    gearSelectionFeedback = result;
                else
                    gearSelectionFeedback = result;
            }
            ImGui.EndDisabled();
            ImGui.TextColored(WarningColor, "This spends Poetics on every missing item in your selected list.");
        }

        if (ImGui.CollapsingHeader("Skippy public-party cutscene safety"))
        {
            var skippySafetyEnabled = configuration.SkippyPublicDutySafetyEnabled;
            if (ImGui.Checkbox("Temporarily disable Skippy during Party Finder duties", ref skippySafetyEnabled))
            {
                configuration.SkippyPublicDutySafetyEnabled = skippySafetyEnabled;
                saveConfiguration();
            }

            ImGui.TextWrapped("Recommended when queueing with strangers. Poetics Factory reads Skippy's public IPC, saves whether it was enabled, sends /skippy off and verifies the disabled state before accepting a multiplayer duty. It restores Skippy after leaving. Skippy's IPC is read-only, so this temporarily disables the entire Skippy plugin rather than editing one skip category.");
            ImGui.TextWrapped("Safety is conservative: it applies to all Party Finder groups with multiple human players, including premade groups, because the public party API does not expose a reliable matched-party vs premade flag.");
            ImGui.TextWrapped(automation.SkippySafetyStatus);
            ImGui.BulletText("Optional plugin recommendation: Skippy — https://github.com/BoxuChan/Skippy");
            ImGui.TextWrapped("Dalamud repository: https://raw.githubusercontent.com/BoxuChan/Hako/main/repo.json");
        }

        if (ImGui.CollapsingHeader("Stylist gearset integration"))
        {
            var autoStylist = configuration.AutoRefreshGearsetsWithStylist;
            if (ImGui.Checkbox("Refresh all gearsets before farming", ref autoStylist))
            {
                configuration.AutoRefreshGearsetsWithStylist = autoStylist;
                saveConfiguration();
            }
            ImGui.TextWrapped(stylist.Status);
            ImGui.BeginDisabled(!stylist.IsAvailable || stylist.IsUpdatePending || automation.IsRunning);
            if (ImGui.Button("Update all gearsets now", new Vector2(220, 28)))
            {
                if (!stylist.TryBeginUpdateAll(out var message))
                    ImGui.SetTooltip(message);
            }
            ImGui.EndDisabled();
        }
    }

    private void DrawLevelingTab()
    {
        ImGui.Spacing();
        DrawSection("AutoDuty", "Poetics Factory watches AutoDuty's Leveling loop. When AutoDuty naturally stops because the next duty needs better gear, Poetics Factory takes over the gear exchange and then restores Leveling.");

        var confirmed = configuration.AutoDutyLevelingModeConfirmed;
        if (ImGui.Checkbox("Confirm AutoDuty is configured for Leveling (confirm while running)", ref confirmed))
        {
            configuration.AutoDutyLevelingModeConfirmed = confirmed;
            saveConfiguration();
        }
        ImGui.TextColored(confirmed ? GoodColor : WarningColor,
            confirmed ? "AutoDuty Leveling handoff armed" : "Set AutoDuty to Leveling, start its loop, then confirm here. Poetics Factory watches for the loop to stop.");

        ImGui.Spacing();
        DrawSection("Intelligent Leveling", "Automatically calculates and buys only the Poetics upgrades needed for the next eligible AutoDuty duty.");

        var enabled = configuration.AutomaticLevelingEnabled;
        ImGui.BeginDisabled(!configuration.AutoDutyLevelingModeConfirmed);
        if (ImGui.Checkbox("Enable Intelligent Leveling", ref enabled))
        {
            configuration.AutomaticLevelingEnabled = enabled;
            saveConfiguration();
        }
        ImGui.EndDisabled();

        ImGui.TextColored(enabled ? GoodColor : MutedColor, enabled ? "Intelligent Leveling enabled" : "Intelligent Leveling disabled");
        if (!string.IsNullOrWhiteSpace(automation.AutomaticLevelingStatus))
            ImGui.TextWrapped(automation.AutomaticLevelingStatus);

        if (ImGui.CollapsingHeader("Repair settings"))
        {
            var repairThreshold = configuration.IntelligentLevelingRepairThresholdPercent;
            ImGui.SetNextItemWidth(300);
            if (ImGui.SliderInt("Repair when lowest durability reaches (%)", ref repairThreshold, 0, 90))
            {
                configuration.IntelligentLevelingRepairThresholdPercent = Math.Clamp(repairThreshold, 0, 90);
                saveConfiguration();
            }
            ImGui.TextDisabled("0 disables automatic repair. Uses AutoDuty /ad repair and its existing repair preferences.");
        }

        if (ImGui.CollapsingHeader("How Intelligent Leveling works"))
        {
            ImGui.TextWrapped("The plugin observes AutoDuty's Leveling loop after you confirm it. If AutoDuty naturally stops because no next duty can be registered at the current average iLvl, Poetics Factory checks the next level-eligible duty, waits until you are outside any duty and queue, then takes over the gear exchange.");
            ImGui.TextWrapped("When Poetics are insufficient, Poetics Factory farms The Porta Decumana (Lv.50) in the selected NPC or Party mode, repairs between runs when needed, and retries. Once the required average iLvl is verified, it restores AutoDuty's built-in Support/Trust Leveling mode.");
            ImGui.TextDisabled("Character Level, gear Equip Level, item Item Level and equipped Average iLvl are evaluated separately.");
        }

        if (ImGui.CollapsingHeader("Manual AutoDuty gear exchange"))
        {
            ImGui.TextDisabled("This uses the checked items in the Gear planner. Intelligent Leveling uses its own minimum-upgrade plan.");
            ImGui.BeginDisabled(!configuration.AutoDutyLevelingModeConfirmed || automation.IsRunning || !exchangeProfiles.IsLoggedIn || automation.AutoDutyGearExchangeActive);
            if (ImGui.Button("Pause AutoDuty and exchange selected gear", new Vector2(330, 32)))
                automation.StartAutoDutyGearExchange();
            ImGui.EndDisabled();

            ImGui.BeginDisabled(!automation.CanResumeAutoDuty);
            if (ImGui.Button("Resume AutoDuty", new Vector2(220, 30)))
                automation.ResumeAutoDutyAfterGearExchange();
            ImGui.EndDisabled();

            if (!string.IsNullOrWhiteSpace(automation.AutoDutyGearStatus))
                ImGui.TextWrapped(automation.AutoDutyGearStatus);
        }
    }

    private void DrawExchangeTab()
    {
        ImGui.Spacing();
        DrawSection("Poetics-only equipment exchange", "Only the five supported augmented Poetics gear series (Ironworks, Shire, Scaevan, Cryptlurker and Credendum) can be selected or purchased. Gear requiring scrips, seals or other currencies is excluded.");

        ImGui.TextDisabled("Standard Poetics vendors are already included.");
        ImGui.TextWrapped(exchangeProfiles.Status);

        var profiles = exchangeProfiles.Profiles;
        if (profiles.Count == 0)
        {
            ImGui.Spacing();
            ImGui.TextDisabled("Built-in vendor data could not be loaded. Check the Dalamud log.");
            DrawExchangeStatus();
            return;
        }

        ImGui.Spacing();
        DrawSection("Vendor locations", "Built-in vendors are listed first. When you target one and open its shop, the matching vendor profile is selected automatically.");
        if (ImGui.BeginListBox("##ExchangeProfiles", new Vector2(-1, Math.Min(130, 28f * profiles.Count + 8))))
        {
            foreach (var profile in profiles)
            {
                var selected = exchangeProfiles.SelectedProfile?.Id == profile.Id;
                var label = profile.IsBuiltInPreset
                    ? $"Lv.{profile.GearLevel} · {profile.Name} · {profile.LocationName}"
                    : $"{profile.Name}  ·  Territory {profile.TerritoryId}  ·  NPC {profile.NpcBaseId}";
                if (ImGui.Selectable(label, selected))
                    exchangeProfiles.SelectProfile(profile.Id);
            }
            ImGui.EndListBox();
        }

        var selectedProfile = exchangeProfiles.SelectedProfile;
        if (selectedProfile == null)
        {
            DrawExchangeStatus();
            return;
        }

        ImGui.Spacing();
        DrawSection("Vendor profile", "The location is built into the plugin. Travel approaches a short interaction point on the player's side of the vendor counter, then interacts only when the NPC is actually within range.");

        ImGui.TextDisabled($"Built-in Poetics vendor: Level {selectedProfile.GearLevel} · {selectedProfile.LocationName}");

        ImGui.TextDisabled($"Vendor: {selectedProfile.NpcName}  ·  Base ID: {selectedProfile.NpcBaseId}");
        ImGui.TextDisabled($"Territory: {selectedProfile.TerritoryId}");
        if (selectedProfile.MapId > 0)
            ImGui.TextDisabled($"Preset map position: ({selectedProfile.MapX:F2}, {selectedProfile.MapY:F2}) · {selectedProfile.MapId}");
        else if (selectedProfile.NpcPositionX != 0 || selectedProfile.NpcPositionY != 0 || selectedProfile.NpcPositionZ != 0)
            ImGui.TextDisabled("Custom vendor position recorded from the targeted NPC.");
        if (exchangeProfiles.TryGetNearestVendorAetheryte(out var nearestAetheryte, out var nearestDistance, out var travelMessage))
            ImGui.TextDisabled($"Nearest aetheryte: {nearestAetheryte} · {nearestDistance:F1} yalms from vendor");
        else
            ImGui.TextDisabled($"Nearest aetheryte: unavailable — {travelMessage}");

        ImGui.Spacing();
        DrawSection("Open selected Poetics shop", "At the selected vendor, the plugin interacts with the live NPC, chooses the exact Poetics route for the selected item's job role and item level, and selects the matching category in Currency Exchange or InclusionShop. Ambiguous or mismatched item-level routes are rejected.");
        ImGui.BeginDisabled(automation.IsRunning || exchangeProfiles.IsVendorShopOpening || exchangeProfiles.IsShopOpen);
        if (ImGui.Button("Open selected vendor's Poetics shop", new Vector2(300, 32)))
        {
            if (!exchangeProfiles.TryOpenSelectedVendorShop(out var result))
                ImGui.SetTooltip(result);
        }
        ImGui.EndDisabled();
        ImGui.SameLine();
        ImGui.BeginDisabled(!exchangeProfiles.IsVendorShopOpening);
        if (ImGui.Button("Stop shop opening", new Vector2(160, 32)))
            exchangeProfiles.StopVendorShopOpener();
        ImGui.EndDisabled();
        ImGui.TextWrapped(exchangeProfiles.VendorShopOpeningStatus);

        ImGui.Spacing();
        DrawSection("Travel to selected vendor", "Lifestream handles the aetheryte transfer. VNAV approaches a point on the player's side of the vendor, not the NPC's position behind the counter. The plugin interacts only inside actual NPC interaction range; screen visibility alone does not stop movement.");
        ImGui.BeginDisabled(automation.IsRunning || exchangeProfiles.IsVendorNavigationRunning);
        if (ImGui.Button("Travel to selected vendor", new Vector2(260, 32)))
        {
            if (!exchangeProfiles.TryStartVendorTravel(out var result))
                ImGui.SetTooltip(result);
        }
        ImGui.EndDisabled();
        ImGui.SameLine();
        ImGui.BeginDisabled(!exchangeProfiles.IsVendorNavigationRunning);
        if (ImGui.Button("Stop travel", new Vector2(140, 32)))
            exchangeProfiles.StopVendorTravel();
        ImGui.EndDisabled();
        ImGui.TextWrapped(exchangeProfiles.VendorTravelStatus);

        ImGui.TextDisabled("Vendor profiles are fixed to the built-in Poetics exchange NPCs; other vendor currencies are not supported.");

        ImGui.Spacing();
        DrawSection("Search Poetics equipment", "Only equipment directly exchangeable with Allagan Tomestones of Poetics appears here. Items requiring other currencies are filtered out.");

        var itemSearch = configuration.ExchangeItemSearchQuery;
        ImGui.SetNextItemWidth(-1);
        if (ImGui.InputText("Search item name", ref itemSearch, 128))
        {
            configuration.ExchangeItemSearchQuery = itemSearch;
            saveConfiguration();
        }

        if (!string.IsNullOrWhiteSpace(configuration.ExchangeItemSearchQuery))
        {
            var suggestions = exchangeProfiles.SearchItems(configuration.ExchangeItemSearchQuery, limit: 12);
            if (ImGui.BeginChild("##ExchangeItemSearchResults", new Vector2(0, 150), true))
            {
                if (suggestions.Count == 0)
                    ImGui.TextDisabled("No matching game item names. Check the spelling or current client language.");

                foreach (var item in suggestions)
                {
                    if (ImGui.Selectable(item.DisplayName))
                    {
                        if (!exchangeProfiles.AddOrSelectItem(item.ItemId, out var message))
                            ImGui.SetTooltip(message);
                        configuration.ExchangeItemSearchQuery = string.Empty;
                        saveConfiguration();
                    }
                }
                ImGui.EndChild();
            }
        }

        ImGui.Spacing();
        DrawSection("Purchase list", "For gear, set the remaining quantity to acquire. The owned-gear protection is controlled in the Gear planner.");

        ImGui.Spacing();
        var totalPoetics = exchangeProfiles.GetTotalRequiredCurrency(selectedProfile, 28);
        ImGui.TextColored(AccentColor, $"Estimated Poetics needed: {totalPoetics:N0}");
        ImGui.TextDisabled($"Current Poetics: {exchangeProfiles.GetOwnedCount(28):N0}  ·  Reserve: {configuration.PoeticsReserve:N0}");

        for (var index = 0; index < selectedProfile.Items.Count; index++)
        {
            var entry = selectedProfile.Items[index];
            ImGui.PushID(index);
            ImGui.Separator();

            var enabled = entry.Enabled;
            if (ImGui.Checkbox("Buy this item", ref enabled))
                exchangeProfiles.SetItemEnabled(entry, enabled);
            ImGui.SameLine();
            ImGui.Text(exchangeProfiles.GetCurrentItemName(entry));

            var item = exchangeProfiles.FindItem(entry.ItemId);
            if (item?.IsEquipment == true)
            {
                var remainingQuantity = exchangeProfiles.GetMissingCount(entry);
                ImGui.SetNextItemWidth(150);
                if (ImGui.InputInt("Remaining to acquire", ref remainingQuantity))
                    exchangeProfiles.SetRemainingQuantity(entry, remainingQuantity);
            }
            else
            {
                var targetQuantity = entry.TargetQuantity;
                ImGui.SetNextItemWidth(150);
                if (ImGui.InputInt("Target owned quantity", ref targetQuantity))
                    exchangeProfiles.SetTargetQuantity(entry, targetQuantity);
            }

            var owned = exchangeProfiles.GetOwnedCount(entry.ItemId);
            var missing = exchangeProfiles.GetMissingCount(entry);
            var listing = exchangeProfiles.FindShopListing(entry.ItemId);
            if (listing != null)
            {
                ImGui.TextDisabled($"Owned: {owned:N0}  ·  Missing: {missing:N0}  ·  Cost: {listing.CostPerItem:N0} Poetics each  ·  Estimated: {exchangeProfiles.GetRequiredCurrency(entry):N0}");
            }
            else
            {
                ImGui.TextDisabled($"Owned: {owned:N0}  ·  Missing: {missing:N0}  ·  Not on the currently visible exchange page");
            }

            if (ImGui.Button("Remove item"))
            {
                exchangeProfiles.RemoveItem(entry);
                ImGui.PopID();
                break;
            }

            ImGui.PopID();
        }

        DrawExchangeStatus();
    }



    private void DrawExchangeStatus()
    {
        ImGui.Spacing();
        DrawSection("Live exchange status", "Current native shop and inventory data used by the production purchase engine.");
        ImGui.TextWrapped(exchangeProfiles.ShopStatus);
        ImGui.TextDisabled(exchangeProfiles.InventoryStatus);
        ImGui.TextDisabled($"Shop open: {(exchangeProfiles.IsShopOpen ? "YES" : "NO")}  ·  Confirmation open: {(exchangeProfiles.IsPurchaseConfirmationOpen ? "YES" : "NO")}  ·  Poetics in shop: {exchangeProfiles.ShopCurrencyBalance:N0}");
        ImGui.TextWrapped(exchangeProfiles.AutomaticPurchaseStatus);
        if (exchangeProfiles.IsAutomaticPurchaseRunning && ImGui.Button("Stop purchasing", new Vector2(160, 30)))
            exchangeProfiles.StopAutomaticPurchase("Stopped by user.");
    }

}
