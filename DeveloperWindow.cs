using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace PoeticsFactory;

internal sealed class DeveloperWindow : Window
{
    private static readonly Vector4 AccentColor = new(0.48f, 0.72f, 1.00f, 1f);
    private static readonly Vector4 WarningColor = new(1.00f, 0.66f, 0.25f, 1f);

    private readonly ExchangeProfileManager exchangeProfiles;
    private string lastActionMessage = "No developer action has been run yet.";

    public DeveloperWindow(ExchangeProfileManager exchangeProfiles)
        : base("Poetics Factory — Developer Tools")
    {
        this.exchangeProfiles = exchangeProfiles;
        Size = new Vector2(760, 680);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void Draw()
    {
        ImGui.TextColored(AccentColor, "DEVELOPER EXECUTION CONSOLE");
        ImGui.TextDisabled("Direct test actions for the currently open NPC Item Exchange window.");
        ImGui.Separator();

        var developerMode = exchangeProfiles.IsDeveloperModeEnabled;
        ImGui.BeginDisabled(exchangeProfiles.IsGearWorkflowRunning);
        if (ImGui.Checkbox("Enable Developer Mode — unlock test purchases", ref developerMode))
            exchangeProfiles.SetDeveloperModeEnabled(developerMode);
        ImGui.EndDisabled();

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.TextColored(AccentColor, "GLOBAL CHECKED-GEAR TEST");
        ImGui.TextWrapped(
            $"Run every enabled item in the Gear checklist across all required Poetics vendors. " +
            $"Saved plan: {exchangeProfiles.PlannedItemCount} item(s) across {exchangeProfiles.PlannedVendorCount} vendor location(s). " +
            "Items already owned are skipped.");

        if (exchangeProfiles.IsGearWorkflowRunning)
        {
            if (ImGui.Button("STOP ALL-VENDOR GEAR TEST", new Vector2(300, 34)))
                exchangeProfiles.StopGearExchangeWorkflow();
        }
        else
        {
            ImGui.BeginDisabled(
                !developerMode ||
                !exchangeProfiles.IsLoggedIn ||
                exchangeProfiles.IsAutomaticPurchaseRunning ||
                exchangeProfiles.IsDeveloperPurchaseRunning ||
                exchangeProfiles.IsVendorNavigationRunning ||
                exchangeProfiles.IsVendorShopOpening);
            if (ImGui.Button("TEST ALL CHECKED GEAR — ALL VENDORS", new Vector2(390, 36)))
            {
                if (!exchangeProfiles.StartGearExchangeWorkflow(developerMode: true, out var result))
                    lastActionMessage = result;
                else
                    lastActionMessage = result;
            }
            ImGui.EndDisabled();
        }

        ImGui.TextWrapped(exchangeProfiles.GearWorkflowStatus);
        if (exchangeProfiles.IsGearWorkflowRunning ||
            exchangeProfiles.IsAutomaticPurchaseRunning ||
            exchangeProfiles.IsVendorShopOpening)
        {
            ImGui.TextWrapped($"Vendor interaction: {exchangeProfiles.VendorShopOpeningStatus}");
            ImGui.TextWrapped($"Purchase engine: {exchangeProfiles.AutomaticPurchaseStatus}");
            ImGui.TextWrapped($"Live shop reader: {exchangeProfiles.ShopStatus}");
        }
        ImGui.TextColored(WarningColor, "This test spends real Allagan Tomestones of Poetics. It respects your reserve, skips owned items, and stops on a failed purchase or route.");

        ImGui.Spacing();
        ImGui.Separator();

        if (!developerMode)
        {
            ImGui.TextColored(WarningColor, "Developer Mode is disabled. Enable the checkbox above to unlock the test controls.");
            ImGui.TextWrapped("The window is always available. Enabling Developer Mode unlocks one-item test purchases; Poetics Factory will click the native Exchange button and verify that the item enters your inventory.");
            return;
        }

        ImGui.TextColored(WarningColor, "Test purchases can use any equipment offer currently visible in the selected built-in Poetics vendor's exchange. Poetics Factory automatically clicks the native Exchange button once, then verifies the inventory increase.");
        ImGui.Spacing();

        ImGui.BeginDisabled(exchangeProfiles.IsVendorShopOpening || exchangeProfiles.IsShopOpen);
        if (ImGui.Button("Open selected vendor's Poetics shop", new Vector2(280, 32)))
        {
            if (!exchangeProfiles.TryOpenSelectedVendorShop(out var result))
                lastActionMessage = result;
            else
                lastActionMessage = result;
        }
        ImGui.EndDisabled();
        ImGui.SameLine();
        ImGui.BeginDisabled(!exchangeProfiles.IsVendorShopOpening);
        if (ImGui.Button("Stop opening", new Vector2(130, 32)))
            exchangeProfiles.StopVendorShopOpener();
        ImGui.EndDisabled();
        ImGui.TextWrapped(exchangeProfiles.VendorShopOpeningStatus);

        if (ImGui.Button("Scan shop and inventory", new Vector2(210, 32)))
        {
            exchangeProfiles.RefreshExchangeShop(force: true);
            exchangeProfiles.RefreshInventory(exchangeProfiles.IsLoggedIn, force: true);
            lastActionMessage = "Shop and inventory scan requested.";
        }
        ImGui.SameLine();
        if (ImGui.Button("Refresh game item data", new Vector2(210, 32)))
        {
            exchangeProfiles.RefreshGameData();
            lastActionMessage = exchangeProfiles.Status;
        }

        ImGui.TextWrapped(exchangeProfiles.ShopStatus);
        ImGui.TextDisabled(exchangeProfiles.InventoryStatus);
        ImGui.TextDisabled($"Shop open: {(exchangeProfiles.IsShopOpen ? "YES" : "NO")}  ·  Confirmation open: {(exchangeProfiles.IsPurchaseConfirmationOpen ? "YES" : "NO")}  ·  Currency balance: {exchangeProfiles.ShopCurrencyBalance:N0}");
        ImGui.TextWrapped(lastActionMessage);
        if (exchangeProfiles.IsGearWorkflowRunning || exchangeProfiles.IsAutomaticPurchaseRunning)
            ImGui.TextDisabled("Single-item Developer Purchase state is separate; the global checked-gear test uses the shared Automatic Purchase engine shown above.");
        else
            ImGui.TextWrapped(exchangeProfiles.DeveloperPurchaseStatus);

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.TextColored(AccentColor, "SAVED GEAR / ITEM EXECUTION");
        ImGui.TextDisabled("Select a saved vendor profile. Each action re-checks the target NPC, live shop offer, inventory gap and available currency before requesting the game's confirmation dialog.");

        var profiles = exchangeProfiles.Profiles;
        var selectedProfile = exchangeProfiles.SelectedProfile;
        var preview = selectedProfile?.Name ?? "No saved vendor profile";
        ImGui.SetNextItemWidth(360);
        if (ImGui.BeginCombo("Vendor profile", preview))
        {
            foreach (var profile in profiles)
            {
                var selected = selectedProfile?.Id == profile.Id;
                if (ImGui.Selectable(profile.Name, selected))
                    exchangeProfiles.SelectProfile(profile.Id);
                if (selected)
                    ImGui.SetItemDefaultFocus();
            }
            ImGui.EndCombo();
        }

        selectedProfile = exchangeProfiles.SelectedProfile;
        if (selectedProfile == null || selectedProfile.Items.Count == 0)
        {
            ImGui.TextDisabled("No saved items in this profile. Add gear in the Gear tab or add items in the Exchange tab.");
        }
        else
        {
            var hasProfileItems = ImGui.BeginChild("##DeveloperProfileItems", new Vector2(0, 220), true);
            if (hasProfileItems)
            {
                foreach (var entry in selectedProfile.Items)
                {
                if (entry.ItemId == 0)
                    continue;

                var item = exchangeProfiles.FindItem(entry.ItemId);
                var name = exchangeProfiles.GetCurrentItemName(entry);
                var listing = exchangeProfiles.FindShopListing(entry.ItemId);
                var owned = exchangeProfiles.GetOwnedCount(entry.ItemId);
                var missing = exchangeProfiles.GetMissingCount(entry);

                ImGui.PushID($"profile-item-{entry.ItemId}");
                ImGui.Text(name);
                ImGui.SameLine();
                ImGui.TextDisabled(item?.IsEquipment == true ? "EQUIPMENT" : "ITEM");
                ImGui.TextDisabled($"Enabled: {(entry.Enabled ? "YES" : "NO")}  ·  Owned: {owned}  ·  Missing: {missing}");

                if (listing != null)
                    ImGui.TextDisabled($"Live offer: {listing.CostPerItem:N0} currency each · Max per exchange: {listing.MaxAmount}");
                else
                    ImGui.TextDisabled("Live offer: not on the currently visible category/subcategory.");

                ImGui.BeginDisabled(exchangeProfiles.IsDeveloperPurchaseRunning || !entry.Enabled || missing <= 0 || listing == null);
                if (ImGui.Button("Request exchange for this item", new Vector2(260, 27)))
                {
                    var success = exchangeProfiles.TryRequestDeveloperPurchase(entry, out var result);
                    lastActionMessage = result;
                    if (!success)
                        ImGui.SetTooltip(result);
                }
                ImGui.EndDisabled();
                ImGui.Separator();
                    ImGui.PopID();
                }
            }
            ImGui.EndChild();
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.TextColored(AccentColor, "LIVE OFFER TESTS");
        ImGui.TextDisabled("These controls test one equipment offer from the current page. Poetics Factory opens the native confirmation, clicks Exchange, and verifies the acquired item automatically.");

        if (exchangeProfiles.ShopListings.Count == 0)
        {
            ImGui.TextDisabled("No live offers detected. Open an NPC Item Exchange window and press Scan shop and inventory.");
        }
        else
        {
            var hasLiveOffers = ImGui.BeginChild("##DeveloperLiveOffers", new Vector2(0, 190), true);
            if (hasLiveOffers)
            {
                foreach (var listing in exchangeProfiles.ShopListings)
                {
                ImGui.PushID($"live-offer-{listing.ItemId}");
                ImGui.Text($"{listing.Name}  ·  {listing.CostPerItem:N0} each  ·  owned {listing.Owned:N0}");
                ImGui.SameLine();
                ImGui.BeginDisabled(exchangeProfiles.IsDeveloperPurchaseRunning || !exchangeProfiles.IsShopOpen);
                if (ImGui.SmallButton("Test exchange ×1"))
                {
                    var success = exchangeProfiles.TryRequestDeveloperListingPurchase(listing, 1, out var result);
                    lastActionMessage = result;
                    if (!success)
                        ImGui.SetTooltip(result);
                }
                ImGui.EndDisabled();
                    ImGui.PopID();
                }
            }
            ImGui.EndChild();
        }

        ImGui.Spacing();
        ImGui.TextDisabled("After a test request, Poetics Factory confirms the game's native Exchange dialog and verifies the acquired item count automatically. No second manual click or rescan is required.");
    }
}
