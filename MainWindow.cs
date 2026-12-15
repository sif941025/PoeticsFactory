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
    private readonly Action openDeveloperWindow;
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
        Action saveConfiguration,
        Action openDeveloperWindow)
        : base("Poetics Factory")
    {
        this.configuration = configuration;
        this.dependencies = dependencies;
        this.automation = automation;
        this.poeticsBalance = poeticsBalance;
        this.stylist = stylist;
        this.exchangeProfiles = exchangeProfiles;
        this.saveConfiguration = saveConfiguration;
        this.openDeveloperWindow = openDeveloperWindow;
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
            if (ImGui.BeginTabItem("Overview")) { DrawOverviewTab(); ImGui.EndTabItem(); }
            if (ImGui.BeginTabItem("Farming")) { DrawFarmingTab(); ImGui.EndTabItem(); }
            if (ImGui.BeginTabItem("Gear")) { DrawGearTab(); ImGui.EndTabItem(); }
            if (ImGui.BeginTabItem("Exchange")) { DrawExchangeTab(); ImGui.EndTabItem(); }
            if (ImGui.BeginTabItem("Commands")) { DrawCommandsTab(); ImGui.EndTabItem(); }
            ImGui.EndTabBar();
        }

        ImGui.Separator();
        ImGui.TextDisabled("Poetics Factory  •  /pf  •  Settings are saved automatically.");
    }

    private void DrawHeader()
    {
        ImGui.TextColored(AccentColor, "POETICS FACTORY");
        ImGui.SameLine();
        ImGui.TextDisabled("v0.0.40  |  TESTING");
        ImGui.Text("Tomestone farming and exchange manager");
        ImGui.Separator();
    }

    private void DrawPoeticsPanel()
    {
        ImGui.BeginChild("##PoeticsBalance", new Vector2(0, 64), true, ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse);
        ImGui.TextDisabled("CURRENT ALLAGAN TOMESTONES OF POETICS");
        var current = poeticsBalance.Current;
        ImGui.TextColored(AccentColor, current.HasValue
            ? current.Value.ToString("N0", CultureInfo.InvariantCulture) + " / 2,000"
            : "Unavailable");
        ImGui.EndChild();
    }

    private void DrawRuntimePanel()
    {
        ImGui.BeginChild("##RuntimePanel", new Vector2(0, 100), true);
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
        ImGui.TextWrapped(automation.Status);
        ImGui.EndChild();
    }

    private void DrawDependencyPanel()
    {
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var cardWidth = Math.Max(120f, (ImGui.GetContentRegionAvail().X - spacing) / 2f);
        DrawDependencyCard("##BossModCard", cardWidth, "BOSSMOD — COMBAT", dependencies.BossModReady, dependencies.BossModStatus);
        ImGui.SameLine();
        DrawDependencyCard("##VnavCard", 0, "VNAVMESH — NAVIGATION", dependencies.VnavReady, dependencies.VnavStatus);

        ImGui.BeginChild("##TextAdvanceCard", new Vector2(0, 66), true, ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse);
        ImGui.TextDisabled("TEXTADVANCE — DIALOGUE");
        ImGui.TextColored(dependencies.TextAdvanceReady ? GoodColor : WarningColor,
            dependencies.TextAdvanceReady ? "IPC READY" : "UNAVAILABLE");
        ImGui.TextWrapped(dependencies.TextAdvanceStatus);
        ImGui.EndChild();

        if (!dependencies.AutomationDependenciesReady)
        {
            ImGui.Spacing();
            ImGui.TextColored(WarningColor, "Required dependency notice");
            ImGui.TextWrapped("BossMod/VBM, vnavmesh and TextAdvance must be installed, enabled, and loaded before starting the automation loop.");
        }
    }

    private static void DrawDependencyCard(string id, float width, string title, bool ready, string status)
    {
        ImGui.BeginChild(id, new Vector2(width, 82), true, ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse);
        ImGui.TextDisabled(title);
        ImGui.TextColored(ready ? GoodColor : WarningColor, ready ? "READY" : "UNAVAILABLE");
        ImGui.TextWrapped(status);
        ImGui.EndChild();
    }

    private static void DrawSection(string title, string description)
    {
        ImGui.TextColored(AccentColor, title);
        ImGui.TextDisabled(description);
        ImGui.Separator();
    }

    private void DrawOverviewTab()
    {
        ImGui.Spacing();
        DrawSection("At a glance", "Current character currency and automation settings.");
        DrawInfoRow("Current Poetics", poeticsBalance.Display);
        DrawInfoRow("Farming mode", configuration.SelectedFarmingMode == FarmingMode.NpcSupport ? "NPC Duty Support" : "Party Duty Finder");
        DrawInfoRow("Purchase trigger", configuration.PoeticsPurchaseThreshold.ToString("N0", CultureInfo.InvariantCulture) + " / 2,000");
        DrawInfoRow("Poetics reserve", configuration.PoeticsReserve.ToString("N0", CultureInfo.InvariantCulture));
        DrawInfoRow("Gear strategy", configuration.GearStrategy == GearPurchaseStrategy.LevelingUpgrade ? "Leveling upgrade" : "Collection");

        ImGui.Spacing();
        DrawSection("Automation risk notice", "Third-party automation can carry account and service-rule risks.");
        ImGui.TextWrapped("Poetics Factory is an unofficial third-party plugin. Automated gameplay may violate the game's rules or policies and may result in penalties. Use it only if you understand and accept these risks.");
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
        DrawSection("Farming mode", "Choose how to farm The Porta Decumana.");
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

        ImGui.Spacing();
        DrawSection("Shared farming settings", "These options apply to both NPC Duty Support and Party Duty Finder.");
        var autoAccept = automation.AutoAcceptDutyPop;
        if (ImGui.Checkbox("Automatically accept the Duty Finder confirmation", ref autoAccept))
            automation.AutoAcceptDutyPop = autoAccept;

        var autoCommendation = automation.AutoCommendationEnabled;
        if (ImGui.Checkbox("Automatically commend a party member by role", ref autoCommendation))
            automation.AutoCommendationEnabled = autoCommendation;
        ImGui.TextDisabled(automation.CommendationStatus);

        var autoLeave = automation.AutoLeaveAfterDuty;
        if (ImGui.Checkbox("Automatically leave after duty completion", ref autoLeave))
            automation.AutoLeaveAfterDuty = autoLeave;

        var exitDelay = automation.ExitDelaySeconds;
        ImGui.SetNextItemWidth(180);
        if (ImGui.InputInt("Leave delay (seconds)", ref exitDelay))
            automation.ExitDelaySeconds = exitDelay;
        ImGui.TextDisabled("The countdown begins after the game reports duty completion.");

        var requeueDelay = automation.RequeueDelaySeconds;
        ImGui.SetNextItemWidth(180);
        if (ImGui.InputInt("Re-queue delay (seconds)", ref requeueDelay))
            automation.RequeueDelaySeconds = requeueDelay;
        ImGui.TextDisabled("Minimum 1 second · Maximum 120 seconds.");

        ImGui.Spacing();
        DrawSection("NPC Duty Support", "Uses the in-game Duty Support menu to register The Porta Decumana with its fixed NPC party.");
        ImGui.TextWrapped("You must be outside a duty and not grouped with other players. The plugin opens the Duty Support list, selects The Porta Decumana, registers for duty, and handles the Commence prompt.");
        ImGui.TextDisabled("Automatic commendation is only applicable to Party Duty Finder runs.");

        ImGui.Spacing();
        DrawSection("Boss approach sequence", "The plugin waits for every player in the party to leave cutscenes before moving.");
        ImGui.TextWrapped("BossMod movement and actions stay paused while party cutscenes are active. VNAV then approaches the current Boss to a hitbox-safe range. Only after VNAV stops does BossMod regain movement and combat actions. The same gate runs again for a new Boss phase or another party cutscene.");

        ImGui.Spacing();
        DrawSection("Party messages", "Optional player-party messages, using the same greeting presets as Guildhest Looper. Sent after the party cutscenes have ended.");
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
        ImGui.TextDisabled("Messages are sent to party chat with a randomized 1–3 second entry delay.");
    }

    private void DrawGearTab()
    {
        ImGui.Spacing();
        DrawSection("Poetics management", "The default purchase trigger is 1,900 to reduce the chance of reaching the 2,000 cap.");
        ImGui.TextDisabled("Current balance: " + poeticsBalance.Display);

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
            foreach (var job in jobs)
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

        ImGui.TextDisabled($"Item names are read from the game's {exchangeProfiles.LanguageCode} data tables. Item IDs remain internal.");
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

            if (ImGui.BeginChild("##GearPlanCandidates", new Vector2(0, 250), true))
            {
                if (candidates.Count == 0)
                {
                    ImGui.TextDisabled("No items match this job, level, slot and search text. Try another slot or a shorter name.");
                }

                ImGui.TextDisabled("Built-in Poetics vendors are preconfigured. No NPC recording or manual vendor selection is needed for gear planning.");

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
                            if (exchangeProfiles.AddOrSelectItem(item.ItemId, out var message))
                                gearSelectionFeedback = message;
                            else
                                gearSelectionFeedback = message;
                        }
                        else
                        {
                            exchangeProfiles.SetProfileItemEnabled(item.ItemId, false);
                            gearSelectionFeedback = $"Disabled {item.Name} in the selected gear plan.";
                        }
                    }
                    ImGui.SameLine();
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
        ImGui.TextWrapped("Equipment targets are always one per item. Each selection is automatically assigned to the built-in NPC profile that sells that gear series. Item IDs remain internal.");

        ImGui.Spacing();
        DrawSection("Selected gear exchange", "When the Poetics trigger is reached, farming stops after the current duty and the plugin travels to every vendor needed for the checked items. It switches Weapons, Armor and Accessories pages automatically, purchases missing gear and verifies inventory.");
        ImGui.TextWrapped(exchangeProfiles.GearWorkflowStatus);

        var gearDeveloperMode = exchangeProfiles.IsDeveloperModeEnabled;
        ImGui.BeginDisabled(exchangeProfiles.IsGearWorkflowRunning);
        if (ImGui.Checkbox("Developer Mode — unlock direct checked-gear test", ref gearDeveloperMode))
            exchangeProfiles.SetDeveloperModeEnabled(gearDeveloperMode);
        ImGui.EndDisabled();

        if (exchangeProfiles.IsGearWorkflowRunning)
        {
            if (ImGui.Button("Stop selected gear exchange", new Vector2(260, 30)))
                exchangeProfiles.StopGearExchangeWorkflow();
        }
        else
        {
            ImGui.BeginDisabled(automation.IsRunning || !gearDeveloperMode || !exchangeProfiles.IsLoggedIn);
            if (ImGui.Button("Developer test: exchange all checked gear", new Vector2(330, 32)))
            {
                if (!exchangeProfiles.StartGearExchangeWorkflow(developerMode: true, out var result))
                    gearSelectionFeedback = result;
            }
            ImGui.EndDisabled();
            if (!gearDeveloperMode)
                ImGui.TextDisabled("Enable Developer Mode to run a checked-gear test immediately without waiting for the Poetics trigger.");
            else
                ImGui.TextColored(WarningColor, "The test uses real Poetics and purchases every checked item you do not already own. It can visit multiple vendor locations.");
        }

        ImGui.Spacing();
        DrawSection("Purchase strategy", "The selected strategy is saved independently from the currency threshold.");
        if (ImGui.RadioButton("Leveling upgrade — buy only gear that improves the current job", configuration.GearStrategy == GearPurchaseStrategy.LevelingUpgrade))
        {
            configuration.GearStrategy = GearPurchaseStrategy.LevelingUpgrade;
            saveConfiguration();
        }
        if (ImGui.RadioButton("Collection — follow the manually checked item list", configuration.GearStrategy == GearPurchaseStrategy.Collection))
        {
            configuration.GearStrategy = GearPurchaseStrategy.Collection;
            saveConfiguration();
        }

        ImGui.Spacing();
        DrawSection("Stylist integration", "Optional gear manager integration with NightmareXIV Stylist.");
        var autoStylist = configuration.AutoRefreshGearsetsWithStylist;
        if (ImGui.Checkbox("Update all gearsets with Stylist before starting a farming loop", ref autoStylist))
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
        ImGui.TextDisabled("Stylist controls its own item selection and re-equipping preferences. This integration only requests /stylist all and waits for its IsBusy IPC.");
    }

        private void DrawExchangeTab()
    {
        ImGui.Spacing();
        DrawSection("Poetics-only equipment exchange", "Only the five supported augmented Poetics gear series (Ironworks, Shire, Scaevan, Cryptlurker and Credendum) can be selected or purchased. Gear requiring scrips, seals or other currencies is excluded.");

        var developerMode = exchangeProfiles.IsDeveloperModeEnabled;
        ImGui.BeginDisabled(exchangeProfiles.IsGearWorkflowRunning);
        if (ImGui.Checkbox("Developer Mode — enable direct exchange tests", ref developerMode))
            exchangeProfiles.SetDeveloperModeEnabled(developerMode);
        ImGui.EndDisabled();
        ImGui.SameLine();
        if (ImGui.Button("Open Developer Tools", new Vector2(210, 27)))
            openDeveloperWindow();

        if (developerMode)
            ImGui.TextColored(WarningColor, "Developer Mode is enabled. Each one-item test clicks the game's native Exchange button once, then verifies the inventory increase.");
        else
            ImGui.TextDisabled("Developer Tools are always available; enable Developer Mode inside the window to unlock test actions.");

        ImGui.TextDisabled("Standard Poetics vendors are already included.");
        ImGui.TextWrapped(exchangeProfiles.Status);

        var profiles = exchangeProfiles.Profiles;
        if (profiles.Count == 0)
        {
            ImGui.Spacing();
            ImGui.TextDisabled("Built-in vendor data could not be loaded. Check the Dalamud log.");
            DrawExchangeDeveloperPanel(developerMode);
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
            DrawExchangeDeveloperPanel(developerMode);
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

        if (developerMode)
        {
            ImGui.Spacing();
            DrawSection("VNAV navigation diagnostic", "Test the same safe approach used by vendor travel: VNAV targets the player-side interaction point and stops before the vendor counter. Lifestream teleport is intentionally not triggered by this test.");
            ImGui.BeginDisabled(automation.IsRunning);
            if (ImGui.Button("Test walk to targeted vendor (VNAV)", new Vector2(300, 30)))
            {
                if (!exchangeProfiles.TryStartVendorNavigationTest(out var result))
                    ImGui.SetTooltip(result);
            }
            ImGui.SameLine();
            if (ImGui.Button("Stop test movement", new Vector2(170, 30)))
                exchangeProfiles.StopVendorNavigationTest();
            ImGui.EndDisabled();
            ImGui.TextWrapped(exchangeProfiles.VendorNavigationStatus);
            ImGui.TextDisabled($"VNAV: {dependencies.VnavStatus}");
        }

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
        DrawSection("Purchase list", "Choose the quantity you want to own. Equipment is restricted to one copy. Costs update from the currently open Item Exchange page.");

        ImGui.Spacing();
        DrawSection("Automatic Poetics purchasing", "Automatically switches InclusionShop categories for supported Poetics gear, requests the native exchange confirmation, and verifies each inventory increase. Currency Exchange Weapons, Armor and Accessories tabs are selected automatically in purchase order.");
        ImGui.BeginDisabled(developerMode || exchangeProfiles.IsAutomaticPurchaseRunning || !exchangeProfiles.IsShopOpen);
        if (ImGui.Button("Start automatic purchasing", new Vector2(240, 30)))
        {
            if (!exchangeProfiles.StartAutomaticPurchase(out var result))
                ImGui.SetTooltip(result);
        }
        ImGui.EndDisabled();
        ImGui.SameLine();
        ImGui.BeginDisabled(!exchangeProfiles.IsAutomaticPurchaseRunning);
        if (ImGui.Button("Stop purchasing", new Vector2(160, 30)))
            exchangeProfiles.StopAutomaticPurchase("Stopped by user.");
        ImGui.EndDisabled();
        ImGui.TextWrapped(exchangeProfiles.AutomaticPurchaseStatus);
        ImGui.TextDisabled("The plugin reads live offers from Currency Exchange and InclusionShop. Automatic purchasing selects Currency Exchange tabs in Weapons → Armor → Accessories order and selects InclusionShop categories/subcategories by item.");

        ImGui.TextDisabled(exchangeProfiles.InventoryStatus);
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

            if (developerMode)
                ImGui.TextDisabled($"Internal Item ID: {entry.ItemId}");

            var item = exchangeProfiles.FindItem(entry.ItemId);
            if (item?.IsEquipment == true)
            {
                entry.TargetQuantity = 1;
                ImGui.TextDisabled("Equipment quantity: 1 (fixed)");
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

            ImGui.BeginDisabled(!developerMode || !enabled || missing <= 0 || listing == null);
            if (ImGui.Button("Test purchase ×1 (auto-confirm)", new Vector2(260, 27)))
            {
                if (!exchangeProfiles.TryRequestDeveloperPurchase(entry, out var result))
                    ImGui.SetTooltip(result);
            }
            ImGui.EndDisabled();

            if (ImGui.Button("Remove item"))
            {
                exchangeProfiles.RemoveItem(entry);
                ImGui.PopID();
                break;
            }

            ImGui.PopID();
        }

        DrawExchangeDeveloperPanel(developerMode);
    }

    private void DrawExchangeDeveloperPanel(bool developerMode)
    {
        ImGui.Spacing();
        DrawSection("Developer tools", "Scan the game's currently open Item Exchange offers. This never guesses a category or subcategory; change the page in-game, then scan again.");

        ImGui.BeginDisabled(!developerMode);
        if (ImGui.Button("Scan current Item Exchange window", new Vector2(260, 30)))
        {
            exchangeProfiles.RefreshExchangeShop(force: true);
            exchangeProfiles.RefreshInventory(exchangeProfiles.IsLoggedIn, force: true);
        }
        ImGui.EndDisabled();

        ImGui.TextWrapped(exchangeProfiles.ShopStatus);
        ImGui.TextDisabled($"Purchase confirmation open: {(exchangeProfiles.IsPurchaseConfirmationOpen ? "YES" : "NO")}");

        if (exchangeProfiles.ShopListings.Count > 0)
        {
            ImGui.TextColored(AccentColor, $"Current page offers: {exchangeProfiles.ShopListings.Count} · Currency balance: {exchangeProfiles.ShopCurrencyBalance:N0}");
            if (developerMode)
            {
                var maxRows = Math.Min(exchangeProfiles.ShopListings.Count, 24);
                for (var i = 0; i < maxRows; i++)
                {
                    var listing = exchangeProfiles.ShopListings[i];
                    ImGui.PushID($"shop-test-{listing.ItemId}");
                    ImGui.Text($"{listing.Name}  ·  {listing.CostPerItem:N0} each  ·  owned {listing.Owned:N0}");
                    ImGui.SameLine();
                    if (ImGui.SmallButton("Test ×1"))
                    {
                        if (!exchangeProfiles.TryRequestDeveloperListingPurchase(listing, 1, out var result))
                            ImGui.SetTooltip(result);
                    }
                    ImGui.PopID();
                }
            }
        }

        if (exchangeProfiles.IsPurchaseConfirmationOpen)
        {
            ImGui.TextColored(WarningColor, "The native purchase confirmation is open. Poetics Factory will click Exchange once, then verify the resulting inventory increase.");
        }

        ImGui.TextDisabled("Poetics Factory clicks the native Exchange button once and verifies the inventory automatically; no second manual click is required.");
    }

        private void DrawCommandsTab()
    {
        ImGui.Spacing();
        DrawSection("Custom command hooks", "Commands are user-defined; Poetics Factory does not include AutoDuty-specific integrations.");
        ImGui.Text("After gear upgrade");
        var gearCommands = configuration.AfterGearUpgradeCommands;
        ImGui.SetNextItemWidth(-1);
        if (ImGui.InputTextMultiline("##AfterGearCommands", ref gearCommands, 4096, new Vector2(-1, 90)))
        {
            configuration.AfterGearUpgradeCommands = gearCommands;
            saveConfiguration();
        }
        ImGui.TextDisabled("Enter one command per line. Commands will be dispatched in order in a later workflow build.");

        ImGui.Spacing();
        ImGui.Text("After the entire workflow completes");
        var completionCommands = configuration.AfterWorkflowCompleteCommands;
        ImGui.SetNextItemWidth(-1);
        if (ImGui.InputTextMultiline("##AfterWorkflowCommands", ref completionCommands, 4096, new Vector2(-1, 90)))
        {
            configuration.AfterWorkflowCompleteCommands = completionCommands;
            saveConfiguration();
        }
        var delay = configuration.CommandDelaySeconds;
        ImGui.SetNextItemWidth(180);
        if (ImGui.InputInt("Delay before running commands (seconds)", ref delay))
        {
            configuration.CommandDelaySeconds = Math.Clamp(delay, 0, 120);
            saveConfiguration();
        }
        ImGui.TextDisabled("Command execution will be enabled when the workflow hand-off module is implemented.");
    }
}
