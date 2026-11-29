using System;
using System.Collections.Generic;
using MediaStation.Core.Input;
using MediaStation.Core.Logging;

namespace MediaStation.App.Platform.Input;

/// <summary>
/// Result of registering the hooks again: whether the new keyboard hook and the new mouse hook are in place (<c>false</c>: the old one stays), and the Win32
/// error code of each hook that failed (<c>null</c>: none known).
/// </summary>
internal readonly record struct HookReregistration(bool KeyboardHook, bool MouseHook, int? KeyboardError = null, int? MouseError = null);

/// <summary>
/// The hook watchdog of <see cref="InputHub"/> (AD-8, DW-6, DW-333) without Win32. A held key gives system autorepeat all the time, and the hook sees it, so a
/// keyboard entry of the target that sees no hook event for <see cref="InputPolicy.HookSilenceMs"/> means a lost key-up (session lock, UAC) or a lost hook.
/// <see cref="Tick"/> asks the target that; when it says so, <see cref="Reregister"/> registers the hooks again through the delegate of the hub and
/// resets the hook state of the target, so no VK stays trapped to the end of the process. The system also removes a hook without a word when its callback
/// is too slow, and then no key is held and nothing goes silent (DW-333): so <see cref="Tick"/> registers both hooks again without any condition every
/// <see cref="HookRefreshMs"/>, through the same delegate (the new hook before the old one is removed), with no reset of the input state and no log entry
/// on success. All of it runs on the Input thread from <c>WM_TIMER</c>, never in a hook callback (a callback does not log and does not wait, AD-8). It emits
/// no Action and never throws: a failure of the delegate or of the target is a <c>hookCallback</c> report, and a new hook that fails is one report of its
/// operation for each change from working to failing. The entry <c>inputHookReregistered {reason, keyboardHook, mouseHook}</c> carries no key code.
/// </summary>
internal sealed class HookWatchdog
{
    /// <summary>The <c>reason</c> of a registration that the silence of a held key caused.</summary>
    internal const string SilentHoldReason = "silentHold";

    /// <summary>
    /// The period of the unconditional registration of both hooks, in ms (AD-8, DW-333): the system removes a hook whose callback is too slow without a word,
    /// and a hook that is gone shows no silence while no key is held, so the watchdog does not wait for one.
    /// </summary>
    internal const int HookRefreshMs = 10_000;

    private readonly IInputTarget _target;
    private readonly TimeProvider _time;
    private readonly Func<HookReregistration> _reregister;
    private readonly ILog? _log;
    private readonly Action<string, int?> _report;
    private DateTimeOffset _lastRegistration;
    private bool _keyboardFailing;
    private bool _mouseFailing;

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
        _lastRegistration = time.GetUtcNow();
    }

    /// <summary>
    /// Tells the watchdog how the hooks stand after the hub installed them at the start: the refresh period counts from now, and a hook that already failed
    /// (the mouse hook only degrades, AD-8) is not reported a second time when its first refresh fails too. The hub reported that failure itself.
    /// </summary>
    internal void Installed(HookReregistration installation)
    {
        _lastRegistration = _time.GetUtcNow();
        _keyboardFailing = !installation.KeyboardHook;
        _mouseFailing = !installation.MouseHook;
    }

    /// <summary>
    /// One watchdog period: registers the hooks again and resets the hook state when a keyboard hold has been silent for too long, and otherwise registers
    /// them again without a reset when <see cref="HookRefreshMs"/> has passed since the last registration. Both conditions in one tick give one registration.
    /// A target that throws does not stop the refresh (it does not depend on the target), and a clock that stepped back counts as due, so the period never
    /// waits for the clock to catch up.
    /// </summary>
    internal void Tick()
    {
        try
        {
            if (_target.IsKeyboardHoldSilent(_time.GetUtcNow()))
            {
                Reregister(SilentHoldReason);
                return;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _report(InputHubOperations.HookCallback, null);
        }

        var sinceLast = (_time.GetUtcNow() - _lastRegistration).TotalMilliseconds;
        if (sinceLast >= HookRefreshMs || sinceLast < 0)
        {
            RegisterHooks();
        }
    }

    /// <summary>
    /// Registers the hooks again and resets the hook state of the target, in this order: the new hooks stand before the target forgets what the old ones
    /// told it. A new hook that fails leaves the old one, and the reset happens anyway. One <c>warn</c> entry says why and what became of each hook.
    /// </summary>
    internal void Reregister(string reason)
    {
        var registration = RegisterHooks();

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

    /// <summary>
    /// The one place that registers the hooks again, for both reasons: the delegate of the hub, the start of the next refresh period (a failed or throwing
    /// try counts too, so a failing hook is tried every <see cref="HookRefreshMs"/>, not every tick), and the report of a hook that changed from working to
    /// failing. A delegate that throws is a <c>hookCallback</c> report and leaves the failure state as it was.
    /// </summary>
    private HookReregistration RegisterHooks()
    {
        var registration = new HookReregistration(false, false);
        _lastRegistration = _time.GetUtcNow();
        try
        {
            registration = _reregister();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _report(InputHubOperations.HookCallback, null);
            return registration;
        }

        ReportTransition(InputHubOperations.KeyboardHook, registration.KeyboardHook, registration.KeyboardError, ref _keyboardFailing);
        ReportTransition(InputHubOperations.MouseHook, registration.MouseHook, registration.MouseError, ref _mouseFailing);
        return registration;
    }

    private void ReportTransition(string operation, bool installed, int? errorCode, ref bool failing)
    {
        if (installed)
        {
            failing = false;
            return;
        }

        if (failing)
        {
            return;
        }

        failing = true;
        _report(operation, errorCode);
    }
}
