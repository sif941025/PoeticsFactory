using System.Collections.Generic;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using Dalamud.Plugin.Services;

namespace PoeticsFactory;

/// <summary>
/// Optional Skippy safety integration for multiplayer Party Finder duties.
/// Skippy exposes read-only IPC, so documented commands temporarily disable
/// and re-enable the plugin without modifying the user's stored skip categories.
/// </summary>
internal sealed class SkippyIntegration : IDisposable
{
    private static readonly TimeSpan DisabledHookGrace = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan DutyExitGrace = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan CommenceReservationTimeout = TimeSpan.FromSeconds(30);

    private readonly ICommandManager commandManager;
    private readonly PluginConfiguration configuration;
    private readonly IPluginLog log;
    private readonly Action saveConfiguration;
    private readonly ICallGateSubscriber<bool> isEnabled;
    private readonly ICallGateSubscriber<Dictionary<string, bool>> getConfig;

    private bool originalEnabled;
    private bool ownsTemporaryDisable;
    private bool sawPublicDuty;
    private bool awaitingCommence;
    private bool restoreCommandSent;
    private bool safeForPublicDuty;
    private bool publicDutySafetyRequired;
    private int disableAttempts;
    private DateTime disableRequestedUtc = DateTime.MinValue;
    private DateTime disabledObservedUtc = DateTime.MinValue;
    private DateTime restoreRequestedUtc = DateTime.MinValue;
    private DateTime dutyExitUtc = DateTime.MinValue;
    private DateTime commenceReservationUtc = DateTime.MinValue;
    private DateTime nextIpcPollUtc = DateTime.MinValue;
    private DateTime nextEnsureSafetyPollUtc = DateTime.MinValue;

    public string Status { get; private set; } = "Skippy integration idle.";
    public bool IsSafeForPublicDuty => safeForPublicDuty;
    public bool IsPublicDutySafetyRequired => publicDutySafetyRequired;

    public SkippyIntegration(
        IDalamudPluginInterface pluginInterface,
        ICommandManager commandManager,
        PluginConfiguration configuration,
        IPluginLog log,
        Action saveConfiguration)
    {
        this.commandManager = commandManager;
        this.configuration = configuration;
        this.log = log;
        this.saveConfiguration = saveConfiguration;
        isEnabled = pluginInterface.GetIpcSubscriber<bool>("Skippy.IsEnabled");
        getConfig = pluginInterface.GetIpcSubscriber<Dictionary<string, bool>>("Skippy.GetConfig");

        if (configuration.SkippyRestorePending)
        {
            ownsTemporaryDisable = true;
            originalEnabled = configuration.SkippyWasEnabledBeforeTemporaryDisable;
            sawPublicDuty = true;
            Status = "Recovered a pending Skippy restoration lease; waiting until outside duty.";
            log.Warning("Recovered pending Skippy restore state after plugin reload. Previously enabled={WasEnabled}.",
                originalEnabled);
        }
    }

    public void Update(bool isLoggedIn, bool boundByDuty)
    {
        if (!isLoggedIn)
            return;

        if (boundByDuty)
        {
            if (ownsTemporaryDisable)
                sawPublicDuty = true;
            awaitingCommence = false;
            dutyExitUtc = DateTime.MinValue;
            VerifyOrMaintainDisabledState();
            return;
        }

        if (ownsTemporaryDisable && sawPublicDuty)
        {
            if (dutyExitUtc == DateTime.MinValue)
                dutyExitUtc = DateTime.UtcNow;
            if (DateTime.UtcNow - dutyExitUtc >= DutyExitGrace)
                RestorePreviousState();
            return;
        }

        if (ownsTemporaryDisable && awaitingCommence &&
            DateTime.UtcNow - commenceReservationUtc >= CommenceReservationTimeout)
            RestorePreviousState();
    }

    public void EnsureSafeForPartyDuty(
        bool isLoggedIn,
        bool isPartyFinderMode,
        bool dutyOrCommencePending,
        int humanPartyCount,
        out string message)
    {
        message = string.Empty;
        publicDutySafetyRequired =
            configuration.SkippyPublicDutySafetyEnabled &&
            isPartyFinderMode &&
            dutyOrCommencePending &&
            humanPartyCount > 1;

        if (!publicDutySafetyRequired)
        {
            nextEnsureSafetyPollUtc = DateTime.MinValue;
            message = Status;
            return;
        }

        // This method is called from the duty loop. Poll Skippy IPC at a bounded
        // rate instead of once per game frame while a ready-check is open or while
        // waiting for public-party safety to become verified.
        var now = DateTime.UtcNow;
        if (now < nextEnsureSafetyPollUtc)
        {
            message = Status;
            return;
        }
        nextEnsureSafetyPollUtc = now.AddMilliseconds(250);

        if (!isLoggedIn)
        {
            safeForPublicDuty = false;
            Status = "Waiting for login before checking Skippy.";
            message = Status;
            return;
        }

        if (safeForPublicDuty)
        {
            if (ownsTemporaryDisable && DateTime.UtcNow >= nextIpcPollUtc)
            {
                nextIpcPollUtc = DateTime.UtcNow.AddSeconds(1);
                try
                {
                    if (!isEnabled.HasFunction || isEnabled.InvokeFunc())
                    {
                        safeForPublicDuty = false;
                        disabledObservedUtc = DateTime.MinValue;
                        Status = "Skippy is active again during the duty; requesting temporary disable.";
                    }
                    else
                    {
                        message = Status;
                        return;
                    }
                }
                catch (Exception ex)
                {
                    safeForPublicDuty = false;
                    Status = "Could not re-check Skippy state; keeping BossMod combat locked.";
                    log.Warning(ex, "Failed to re-check Skippy during Party Finder duty.");
                    message = Status;
                    return;
                }
            }
            else
            {
                message = Status;
                return;
            }
        }

        var commandAvailable = commandManager.Commands.ContainsKey("/skippy");
        var ipcAvailable = isEnabled.HasFunction && getConfig.HasFunction;
        if (!commandAvailable && !ipcAvailable)
        {
            safeForPublicDuty = true;
            Status = "Skippy not installed — using Poetics Factory's native party cutscene gate.";
            message = Status;
            return;
        }

        if (!commandAvailable || !ipcAvailable)
        {
            safeForPublicDuty = false;
            Status = "Skippy is detected but its public IPC or /skippy command is unavailable. Combat remains locked.";
            message = Status;
            return;
        }

        try
        {
            if (!isEnabled.InvokeFunc())
            {
                if (ownsTemporaryDisable)
                {
                    if (disabledObservedUtc == DateTime.MinValue)
                        disabledObservedUtc = DateTime.UtcNow;
                    if (DateTime.UtcNow - disabledObservedUtc >= DisabledHookGrace)
                    {
                        safeForPublicDuty = true;
                        awaitingCommence = false;
                        sawPublicDuty = true;
                        Status = "Skippy is disabled and verified for this Party Finder duty.";
                    }
                }
                else
                {
                    originalEnabled = false;
                    safeForPublicDuty = true;
                    Status = "Skippy was already disabled by the player; Poetics Factory leaves it unchanged.";
                }
                message = Status;
                return;
            }

            var currentConfig = getConfig.InvokeFunc();
            if (currentConfig == null || !currentConfig.TryGetValue("IsEnabled", out var configEnabled) || !configEnabled)
            {
                safeForPublicDuty = false;
                Status = "Skippy returned an inconsistent configuration; combat remains locked.";
                message = Status;
                return;
            }

            if (!ownsTemporaryDisable)
            {
                originalEnabled = true;
                configuration.SkippyRestorePending = true;
                configuration.SkippyWasEnabledBeforeTemporaryDisable = true;
                saveConfiguration();
                ownsTemporaryDisable = true;
                awaitingCommence = true;
                commenceReservationUtc = DateTime.UtcNow;
                sawPublicDuty = false;
                disableAttempts = 0;
            }

            if (disableAttempts > 0 && DateTime.UtcNow - disableRequestedUtc < TimeSpan.FromSeconds(2))
            {
                message = Status;
                return;
            }

            if (disableAttempts >= 2)
            {
                safeForPublicDuty = false;
                Status = "Skippy did not confirm disabled state after two attempts. BossMod combat remains locked; check Skippy manually.";
                message = Status;
                return;
            }

            if (!commandManager.ProcessCommand("/skippy off"))
            {
                safeForPublicDuty = false;
                Status = "Dalamud could not dispatch /skippy off. BossMod combat remains locked.";
                message = Status;
                return;
            }

            disableAttempts++;
            disableRequestedUtc = DateTime.UtcNow;
            disabledObservedUtc = DateTime.MinValue;
            safeForPublicDuty = false;
            Status = "Sent /skippy off; waiting for Skippy.IsEnabled=false and a hook-disable grace period.";
            log.Information("Requested temporary Skippy disable for Party Finder duty. Attempt {Attempt}.", disableAttempts);
        }
        catch (Exception ex)
        {
            safeForPublicDuty = false;
            Status = "Skippy IPC/command failed. BossMod combat remains locked.";
            log.Warning(ex, "Could not disable Skippy for Party Finder duty.");
        }

        message = Status;
    }

    private void VerifyOrMaintainDisabledState()
    {
        if (!ownsTemporaryDisable || !isEnabled.HasFunction || DateTime.UtcNow < nextIpcPollUtc)
            return;

        nextIpcPollUtc = DateTime.UtcNow.AddSeconds(1);
        try
        {
            if (!isEnabled.InvokeFunc())
            {
                if (disabledObservedUtc == DateTime.MinValue)
                    disabledObservedUtc = DateTime.UtcNow;
                if (DateTime.UtcNow - disabledObservedUtc >= DisabledHookGrace)
                    safeForPublicDuty = true;
                return;
            }

            safeForPublicDuty = false;
            disabledObservedUtc = DateTime.MinValue;
        }
        catch (Exception ex)
        {
            safeForPublicDuty = false;
            log.Warning(ex, "Failed to verify Skippy remains disabled during Party Finder duty.");
            Status = "Could not verify Skippy state during duty; BossMod combat remains locked.";
        }
    }

    private void RestorePreviousState()
    {
        if (!ownsTemporaryDisable)
        {
            ClearLease();
            return;
        }

        if (!originalEnabled)
        {
            ClearLease();
            Status = "Duty ended — Skippy was originally disabled and remains disabled.";
            return;
        }

        try
        {
            if (!isEnabled.HasFunction || !commandManager.Commands.ContainsKey("/skippy"))
            {
                ClearLease();
                Status = "Duty ended — Skippy is no longer loaded; no restoration command was required.";
                return;
            }

            if (isEnabled.InvokeFunc())
            {
                ClearLease();
                Status = "Duty ended — Skippy is already enabled; previous state restored.";
                return;
            }

            if (!restoreCommandSent)
            {
                if (!commandManager.ProcessCommand("/skippy on"))
                {
                    Status = "Duty ended, but /skippy on could not be dispatched. Restore Skippy manually if desired.";
                    return;
                }

                restoreCommandSent = true;
                restoreRequestedUtc = DateTime.UtcNow;
                Status = "Duty ended — sent /skippy on; verifying the original enabled state.";
                return;
            }

            if (DateTime.UtcNow - restoreRequestedUtc >= TimeSpan.FromSeconds(3))
                Status = "Duty ended, but Skippy did not confirm re-enabling. Check /skippy manually.";
        }
        catch (Exception ex)
        {
            Status = "Duty ended, but Skippy could not be restored. Check /skippy manually.";
            log.Warning(ex, "Failed to restore Skippy after Party Finder duty.");
        }
    }

    private void ClearLease()
    {
        ownsTemporaryDisable = false;
        sawPublicDuty = false;
        awaitingCommence = false;
        restoreCommandSent = false;
        safeForPublicDuty = false;
        publicDutySafetyRequired = false;
        configuration.SkippyRestorePending = false;
        configuration.SkippyWasEnabledBeforeTemporaryDisable = false;
        saveConfiguration();
    }

    public void Dispose(bool isBoundByDuty)
    {
        if (!isBoundByDuty && ownsTemporaryDisable)
            RestorePreviousState();
        // When still inside a duty, retain the persisted lease until safely outside.
    }

    public void Dispose() => Dispose(false);
}
