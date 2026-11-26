using System;
using System.Collections.Generic;
using MediaStation.Core.Input;
using MediaStation.Core.Logging;

namespace MediaStation.App.Platform.Input;

/// <summary>
/// Result of registering the hooks again: whether the new keyboard hook and the new mouse hook are in place (<c>false</c>: the old one stays).
/// </summary>
internal readonly record struct HookReregistration(bool KeyboardHook, bool MouseHook);

/// <summary>
/// The hook watchdog of <see cref="InputHub"/> (AD-8, DW-6) without Win32. A held key gives system autorepeat all the time, and the hook sees it, so a
/// keyboard entry of the target that sees no hook event for <see cref="InputPolicy.HookSilenceMs"/> means a lost key-up (session lock, UAC) or a lost hook.
/// <see cref="Tick"/> asks the target that; when it says so, <see cref="Reregister"/> registers the hooks again through the delegate of the hub and
/// resets the hook state of the target, so no VK stays trapped to the end of the process. Both run on the Input thread from <c>WM_TIMER</c>, never in a hook
/// callback (a callback does not log and does not wait, AD-8). It emits no Action and never throws: a failure of the delegate or of the target is a
/// <c>hookCallback</c> report. The entry <c>inputHookReregistered {reason, keyboardHook, mouseHook}</c> carries no key code.
/// </summary>
internal sealed class HookWatchdog
{
    /// <summary>The <c>reason</c> of a registration that the silence of a held key caused.</summary>
    internal const string SilentHoldReason = "silentHold";

    private readonly IInputTarget _target;
    private readonly TimeProvider _time;
    private readonly Func<HookReregistration> _reregister;
    private readonly ILog? _log;
    private readonly Action<string, int?> _report;

    /// <param name="target">The input target whose keyboard holds the watchdog watches and whose hook state it resets.</param>
    /// <param name="time">The clock of the target's deadlines (AD-14).</param>
    /// <param name="reregister">The hub's registration of the new hooks before the old ones are removed; it says what became of each.</param>
    /// <param name="log">The log of the <c>inputHookReregistered</c> entry; <c>null</c> writes none.</param>
    /// <param name="report">The hub's failure report (operation, Win32 error code), used for a delegate or a target that throws.</param>
    internal HookWatchdog(
        IInputTarget target,
        TimeProvider time,
        Func<HookReregistration> reregister,
        ILog? log,
        Action<string, int?> report)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(reregister);
        ArgumentNullException.ThrowIfNull(report);

        _target = target;
        _time = time;
        _reregister = reregister;
        _log = log;
        _report = report;
    }

    /// <summary>One watchdog period: registers the hooks again when a keyboard hold has been silent for too long.</summary>
    internal void Tick()
    {
        try
        {
            if (!_target.IsKeyboardHoldSilent(_time.GetUtcNow()))
            {
                return;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _report(InputHubOperations.HookCallback, null);
            return;
        }

        Reregister(SilentHoldReason);
    }

    /// <summary>
    /// Registers the hooks again and resets the hook state of the target, in this order: the new hooks stand before the target forgets what the old ones
    /// told it. A new hook that fails leaves the old one, and the reset happens anyway. One <c>warn</c> entry says why and what became of each hook.
    /// </summary>
    internal void Reregister(string reason)
    {
        var registration = new HookReregistration(false, false);
        try
        {
            registration = _reregister();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _report(InputHubOperations.HookCallback, null);
        }

        try
        {
            _target.ResetHookState();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _report(InputHubOperations.HookCallback, null);
        }

        try
        {
            _log?.Warn("input", "inputHookReregistered", new Dictionary<string, object?>
            {
                ["reason"] = reason,
                ["keyboardHook"] = registration.KeyboardHook,
                ["mouseHook"] = registration.MouseHook,
            });
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The log is not a part of the decision: its failure must not reach the timer handler.
        }
    }
}
