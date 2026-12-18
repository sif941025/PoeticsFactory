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
    private readonly IDalamudPluginInterface pluginInterface;
    private readonly PluginConfiguration configuration;
    private readonly ICommandManager commandManager;
    private readonly IPluginLog log;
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
        PluginConfiguration configuration,
        IPluginLog log)
    {
        this.pluginInterface = pluginInterface;
        this.configuration = configuration;
        this.log = log;
        commandManager = pluginInterface.GetIpcSubscriber<ICommandManager>("Skippy.__unused") is { } 
            ? throw new InvalidOperationException("Unexpected Skippy IPC bootstrap.")
            : throw new InvalidOperationException("ICommandManager must be passed by the plugin constructor.");
        isEnabled = pluginInterface.GetIpcSubscriber<bool>("Skippy.IsEnabled");
        getConfig = pluginInterface.GetIpcSubscriber<Dictionary<string, bool>>("Skippy.GetConfig");
    }

    public SkippyIntegration(
        IDalamudPluginInterface pluginInterface,
        ICommandManager commandManager,
        PluginConfiguration configuration,
        IPluginLog log)
    {
        this.pluginInterface = pluginInterface;
        this.commandManager = commandManager;
        this.configuration = configuration;
        this.log = log;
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
            // Keep a safety lease across a logout while in-duty state was active.
            // The next login poll decides whether restoration is safe.
            if (!sawPublicDuty)
                nextPollUtc = DateTime.MinValue;
            return;
        }

        if (boundByDuty)
        {
            if (ownsTemporaryDisable)
            {
                sawPublicDuty = true;
                publicDutyTerritory = territoryType;
                safeForPublicDuty = true;
                Status = "Skippy is temporarily disabled for this public duty; party cutscenes will not be skipped by Skippy.";
            }
            return;
        }

        if (sawPublicDuty && ownsTemporaryDisable)
        {
            RestoreAfterPublicDuty();
            return;
        }

        if (!ownsTemporaryDisable)
            safeForPublicDuty = false;
    }

    public void EnsureSafeForPartyDuty(
        bool isLoggedIn,
        uint territoryType,
        bool boundByDuty,
        int humanPartyCount,
        out string message)
    {
        message = string.Empty;
        publicDutySafetyRequired =
            configuration.SkippyPublicDutySafetyEnabled &&
            boundByDuty &&
            humanPartyCount > 1;

        if (!publicDutySafetyRequired)
        {
            if (!boundByDuty && sawPublicDuty && ownsTemporaryDisable)
                RestoreAfterPublicDuty();
            message = Status;
            return;
        }

        if (safeForPublicDuty && ownsTemporaryDisable)
        {
            message = Status;
            return;
        }

        if (!isLoggedIn)
        {
            safeForPublicDuty = false;
            Status = "Waiting for login before checking Skippy.";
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
            if (!isEnabled.HasFunction || !getConfig.HasFunction)
            {
                safeForPublicDuty = false;
                Status = "Skippy is not detected or its public IPC is unavailable. Combat remains locked for this public duty.";
                message = Status;
                return;
            }

            originalEnabled = isEnabled.InvokeFunc();
            var originalConfig = getConfig.InvokeFunc();
            if (originalConfig == null || !originalConfig.ContainsKey("IsEnabled"))
            {
                safeForPublicDuty = false;
                Status = "Skippy returned an incomplete configuration. Combat remains locked for this public duty.";
                message = Status;
                return;
            }

            if (!originalEnabled)
            {
                ownsTemporaryDisable = false;
                sawPublicDuty = true;
                publicDutyTerritory = territoryType;
                safeForPublicDuty = true;
                Status = "Skippy was already disabled before this public duty; its state is unchanged.";
                message = Status;
                return;
            }

            if (!commandManager.Commands.ContainsKey("/skippy"))
            {
                safeForPublicDuty = false;
                Status = "Skippy IPC responded, but its /skippy command is not registered. Combat remains locked.";
                message = Status;
                return;
            }

            commandManager.ProcessCommand("/skippy off");
            ownsTemporaryDisable = true;
            sawPublicDuty = true;
            publicDutyTerritory = territoryType;
            safeForPublicDuty = false;
            safetyRequestedAtUtc = DateTime.UtcNow;
            Status = "Requested /skippy off. Waiting for Skippy.IsEnabled to confirm that the cutscene hooks are disabled.";
            log.Information(
                "Public-party safety: saved Skippy enabled={OriginalEnabled}; requested temporary disable for territory {TerritoryType}.",
                originalEnabled, territoryType);
            message = Status;
        }
        catch (Exception ex)
        {
            safeForPublicDuty = false;
            Status = "Skippy IPC/command failed. Combat remains locked for this public duty.";
            message = Status;
            log.Warning(ex, "Could not disable Skippy for a random public-party duty.");
        }

        // On subsequent ticks, verify the disabled state instead of trusting the command dispatch.
        if (ownsTemporaryDisable && !safeForPublicDuty &&
            DateTime.UtcNow - safetyRequestedAtUtc >= TimeSpan.FromMilliseconds(500))
        {
            try
            {
                if (!isEnabled.InvokeFunc())
                {
                    safeForPublicDuty = true;
                    Status = "Skippy disabled and verified for the public duty.";
                    log.Information("Skippy disabled state verified through Skippy.IsEnabled.");
                }
            }
            catch (Exception ex)
            {
                Status = "Could not verify Skippy disabled state. Combat remains locked.";
                log.Warning(ex, "Could not verify Skippy.IsEnabled after the temporary disable.");
            }
        }
    }

    private void RestoreAfterPublicDuty()
    {
        if (!ownsTemporaryDisable)
        {
            sawPublicDuty = false;
            safeForPublicDuty = false;
            return;
        }

        try
        {
            if (!originalEnabled)
            {
                ownsTemporaryDisable = false;
            }
            else if (commandManager.Commands.ContainsKey("/skippy"))
            {
                commandManager.ProcessCommand("/skippy on");
                ownsTemporaryDisable = false;
                log.Information("Restored Skippy after public duty because it was enabled before Poetics Factory took temporary control.");
            }
            else
            {
                Status = "Public duty ended, but /skippy is unavailable. Skippy remains disabled; enable it manually if desired.";
                log.Warning(Status);
                return;
            }

            sawPublicDuty = false;
            safeForPublicDuty = false;
            publicDutySafetyRequired = false;
            Status = originalEnabled
                ? "Public duty ended — restored Skippy to its previously enabled state."
                : "Public duty ended — Skippy was already disabled and remains disabled.";
        }
        catch (Exception ex)
        {
            Status = "Public duty ended, but Skippy could not be restored. Check /skippy manually.";
            log.Warning(ex, "Failed to restore Skippy after public duty.");
        }
    }

    public void Dispose()
    {
        // Do not restore cutscene-skipping hooks while still inside a duty.
        // The next login/territory poll restores only after the duty has ended.
        if (ownsTemporaryDisable && !sawPublicDuty)
            RestoreAfterPublicDuty();
    }
}
