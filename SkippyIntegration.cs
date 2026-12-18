using System.Collections.Generic;
using Dalamud.Game.Command;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using Dalamud.Plugin.Services;

namespace PoeticsFactory;

/// <summary>
/// Coordinates the optional Skippy plugin for random public-party duties.
///
/// Skippy intentionally exposes read-only IPC only. We read the original enabled
/// state and configuration before using Skippy's documented /skippy off command.
/// On duty exit, the documented /skippy on command is used only if Skippy was
/// enabled before we took ownership. No player configuration keys are edited.
/// </summary>
internal sealed class SkippyIntegration : IDisposable
{
    private readonly PluginConfiguration configuration;
    private readonly ICommandManager commandManager;
    private readonly IPluginLog log;
    private readonly Action saveConfiguration;
    private readonly ICallGateSubscriber<bool> isEnabled;
    private readonly ICallGateSubscriber<Dictionary<string, bool>> getConfig;

    private bool originalEnabled;
    private bool ownsTemporaryDisable;
    private bool sawPublicDuty;
    private uint publicDutyTerritory;
    private bool publicDutySafetyRequired;
    private bool safeForPublicDuty;
    private DateTime nextPollUtc = DateTime.MinValue;
    private DateTime safetyRequestedAtUtc = DateTime.MinValue;

    public string Status { get; private set; } = "Optional — Skippy public-party safety is idle.";
    public bool IsPublicDutySafetyRequired => publicDutySafetyRequired;
    public bool IsSafeForPublicDuty => safeForPublicDuty;
    public bool IsPublicDutySafetyActive => ownsTemporaryDisable;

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
    }

    /// <summary>
    /// Called every framework tick. Restoration is delayed until the player has
    /// left the public duty, preventing cutscene hooks from being re-enabled inside.
    /// </summary>
    public void Update(bool isLoggedIn, uint territoryType, bool boundByDuty)
    {
        if (!isLoggedIn)
        {
            nextPollUtc = DateTime.MinValue;
            return;
        }

        if (boundByDuty)
        {
            if (configuration.SkippyRestorePending)
                sawPublicDuty = true;
            return;
        }

        if (configuration.SkippyRestorePending || sawPublicDuty)
        {
            RestoreAfterPublicDuty();
            return;
        }

        publicDutySafetyRequired = false;
        safeForPublicDuty = false;
        ownsTemporaryDisable = false;
    }

    public void EnsureSafeForPartyDuty(
        bool isLoggedIn,
        bool boundByDuty,
        int humanPartyCount,
        bool isPartyFinderMode,
        bool isFourPersonPremadeAtQueueStart,
        out string message)
    {
        message = string.Empty;
        publicDutySafetyRequired =
            configuration.SkippyPublicDutySafetyEnabled &&
            isPartyFinderMode &&
            boundByDuty &&
            humanPartyCount > 1 &&
            !isFourPersonPremadeAtQueueStart;

        if (!publicDutySafetyRequired)
        {
            message = Status;
            return;
        }

        sawPublicDuty = true;
        if (!isLoggedIn)
        {
            safeForPublicDuty = false;
            Status = "Waiting for login before checking Skippy.";
            message = Status;
            return;
        }

        // Do not overwrite the original setting after our own /skippy off.
        if (configuration.SkippyRestorePending)
        {
            ownsTemporaryDisable = configuration.SkippyRestoreWasEnabled;
            VerifyTemporaryDisable(out message);
            return;
        }

        if (safeForPublicDuty)
        {
            message = Status;
            return;
        }

        if (DateTime.UtcNow < nextPollUtc)
        {
            message = Status;
            return;
        }
        nextPollUtc = DateTime.UtcNow.AddSeconds(1);

        try
        {
            if (!isEnabled.HasFunction)
            {
                // Skippy is optional; native GroupManager cutscene checks remain active.
                safeForPublicDuty = true;
                Status = "Skippy was not detected. Native party cutscene detection remains active.";
                message = Status;
                log.Information("Skippy not detected; continuing with native party cutscene safety.");
                return;
            }

            var enabledBefore = isEnabled.InvokeFunc();
            if (getConfig.HasFunction)
                _ = getConfig.InvokeFunc(); // Public read-only snapshot; no config mutation.

            if (!enabledBefore)
            {
                safeForPublicDuty = true;
                Status = "Skippy was already disabled before this public duty; its state is unchanged.";
                message = Status;
                return;
            }

            if (!commandManager.Commands.ContainsKey("/skippy"))
            {
                safeForPublicDuty = false;
                Status = "Skippy is enabled but /skippy is unavailable. Disable it manually before combat can continue.";
                message = Status;
                return;
            }

            configuration.SkippyRestorePending = true;
            configuration.SkippyRestoreWasEnabled = true;
            saveConfiguration(); // Persist before invoking the external toggle.

            ownsTemporaryDisable = true;
            commandManager.ProcessCommand("/skippy off");
            Status = "Requested /skippy off. Waiting for Skippy.IsEnabled to confirm it is disabled.";
            log.Information("Saved Skippy restore lease and requested temporary disable for a public-party duty.");
        }
        catch (Exception ex)
        {
            safeForPublicDuty = false;
            Status = "Skippy IPC/command failed. Combat remains locked until Skippy is disabled or the safety option is changed.";
            message = Status;
            log.Warning(ex, "Could not disable Skippy for a public-party duty.");
            return;
        }

        VerifyTemporaryDisable(out message);
    }

    private void VerifyTemporaryDisable(out string message)
    {
        message = Status;
        if (!configuration.SkippyRestorePending || !configuration.SkippyRestoreWasEnabled)
        {
            safeForPublicDuty = true;
            return;
        }

        try
        {
            if (!isEnabled.HasFunction)
            {
                safeForPublicDuty = false;
                Status = "Skippy state IPC is unavailable; the temporary disable cannot be verified.";
                message = Status;
                return;
            }

            if (!isEnabled.InvokeFunc())
            {
                safeForPublicDuty = true;
                ownsTemporaryDisable = true;
                Status = "Skippy disabled and verified for this public duty.";
                message = Status;
                return;
            }

            safeForPublicDuty = false;
            Status = "Waiting for Skippy to confirm its disabled state.";
            message = Status;
        }
        catch (Exception ex)
        {
            safeForPublicDuty = false;
            Status = "Could not verify Skippy disabled state. Combat remains locked.";
            message = Status;
            log.Warning(ex, "Could not verify Skippy.IsEnabled.");
        }
    }

    private void RestoreAfterPublicDuty()
    {
        if (!configuration.SkippyRestorePending)
        {
            ClearRuntimeState();
            return;
        }

        try
        {
            if (!configuration.SkippyRestoreWasEnabled)
            {
                ClearRestoreLease("Public duty ended — Skippy was already disabled and remains disabled.");
                return;
            }

            if (!isEnabled.HasFunction)
            {
                Status = "Public duty ended, but Skippy is not loaded. Its restore lease is retained.";
                return;
            }

            if (isEnabled.InvokeFunc())
            {
                ClearRestoreLease("Public duty ended — Skippy restored to its previous enabled state.");
                return;
            }

            if (!commandManager.Commands.ContainsKey("/skippy"))
            {
                Status = "Public duty ended, but /skippy is unavailable. Restore lease retained; enable Skippy manually.";
                return;
            }

            if (!restoreCommandIssued)
            {
                commandManager.ProcessCommand("/skippy on");
                restoreCommandIssued = true;
                restoreDeadlineUtc = DateTime.UtcNow.AddSeconds(5);
                Status = "Restoring Skippy to its previous enabled state; waiting for confirmation.";
                log.Information("Requested /skippy on after public duty exit.");
                return;
            }

            if (DateTime.UtcNow > restoreDeadlineUtc)
                Status = "Skippy did not confirm re-enabling. Restore lease retained; enable manually if needed.";
        }
        catch (Exception ex)
        {
            Status = "Public duty ended, but Skippy could not be restored. Restore lease retained.";
            log.Warning(ex, "Failed to restore Skippy after public duty.");
        }
    }

    private void ClearRestoreLease(string status)
    {
        configuration.SkippyRestorePending = false;
        configuration.SkippyRestoreWasEnabled = false;
        saveConfiguration();
        ClearRuntimeState();
        Status = status;
        log.Information("Cleared Skippy restore lease after state verification.");
    }

    private void ClearRuntimeState()
    {
        ownsTemporaryDisable = false;
        sawPublicDuty = false;
        safeForPublicDuty = false;
        publicDutySafetyRequired = false;
        restoreCommandIssued = false;
        nextPollUtc = DateTime.MinValue;
    }

  catch (Exception ex)
        {
            Status = "Public duty ended, but Skippy could not be restored. Check /skippy manually.";
            log.Warning(ex, "Failed to restore Skippy after public duty.");
        }
    }

    public void Dispose()
    {
        // Restore lease is persisted before the Skippy toggle. A later plugin
        // instance will restore only after the duty ends.
        if (configuration.SkippyRestorePending)
            log.Warning("Skippy restore lease remains pending; restoration will occur after leaving the duty.");
    }
}
