using System;
using System.Collections.Generic;
using MediaStation.Core.Contracts;
using ActionMessage = MediaStation.Core.Contracts.Action;

namespace MediaStation.Core.Input;

/// <summary>
/// The <see cref="InputMode.Learning"/> mode of the policy (AD-28): a step of the learning of the remote. A press gives no Action. It gives one
/// <see cref="RawButtonObserved"/> answer, at its release, and the key is swallowed with its release. A key of the system passes to Windows and its
/// answer has no code. The one long press is the held Back, the way out of the step. A key that was held before the step is no answer: it keeps the
/// decision of its key-down.
/// </summary>
public sealed partial class InputPolicy
{
    // The presses of the step that wait for their release, by VK.
    private readonly Dictionary<int, LearningKey> _learningKeys = [];

    // The keys whose key-down passed to the application with no held entry, by VK, with the time of their last hook event.
    private readonly Dictionary<int, long> _passedDown = [];

    // The HID usage that can be the answer of the step: it waits for its release and for the correlation window.
    private HidAnswer? _hidAnswer;

    // The time of the last press or release of a key of the step: a usage that comes just after it is the report of that key.
    private long? _learningKeyMs;

    /// <summary>
    /// Whether the key of this key-down is still held since a key-down that passed: an autorepeat, not a new press. A key with no hook event for
    /// <see cref="HookSilenceMs"/> has lost its key-up (see <see cref="IsKeyboardHoldSilent"/>).
    /// </summary>
    private bool IsStillDown(KeyStroke key)
    {
        if (!_passedDown.TryGetValue(key.VirtualKey, out var seenMs))
        {
            return false;
        }

        if (key.TimeMs - seenMs > HookSilenceMs)
        {
            _passedDown.Remove(key.VirtualKey);
            return false;
        }

        _passedDown[key.VirtualKey] = key.TimeMs;
        return true;
    }

    private InputDecision OnLearningKey(KeyStroke key, HeldId id, InputRouting routing)
    {
        var map = _map.Current;
        if (key.Transition == KeyTransition.Up)
        {
            var passed = _passedDown.Remove(key.VirtualKey);
            if (_learningKeys.Remove(key.VirtualKey, out var pressed))
            {
                _learningKeyMs = key.TimeMs;
            }

            if (_holds.Release(id, out var held, out _))
            {
                // A key that was held before the step has no press of the step: it is no answer.
                return new InputDecision(held.Swallow, NoActions)
                {
                    Button = pressed is not null && pressed.LearnId == routing.LearnId
                        ? Observed(pressed.LearnId, ButtonSource.Key, key.VirtualKey, pressed.Known, ButtonPress.Short, pressed.System)
                        : null,
                };
            }

            return !passed && map.TryGetKey(key.VirtualKey, out _) && !IsForeign() ? new InputDecision(true, NoActions) : PassDecision;
        }

        if (_holds.TryGet(id, out var autorepeat))
        {
            if (!InputHolds.IsStale(autorepeat, key.TimeMs))
            {
                _holds.Touch(id);
                return new InputDecision(autorepeat.Swallow, NoActions);
            }

            _holds.Release(id, out _, out _);
        }

        if (IsStillDown(key))
        {
            return PassDecision;
        }

        // A usage that still waits when a key comes is the report of that key: the key is the answer (AD-8). It waits up to its release, so a key that
        // comes later than the window also takes it.
        _hidAnswer = null;

        ActionKind? known = map.TryGetKey(key.VirtualKey, out var kind) ? kind : null;
        var source = ResolveSource(key);
        if (IsForeign())
        {
            // The keys of a foreign window go to it (AD-8). The Home of the remote stays the way out.
            if (known == ActionKind.Home && source == ActionSource.Remote)
            {
                _holds.Hold(id, ActionKind.Home, source, key.TimeMs, true);
                return new InputDecision(true, [new ActionMessage(ActionKind.Home, ActionPhase.Press, source, key.TimeMs)]);
            }

            _passedDown[key.VirtualKey] = key.TimeMs;
            return PassDecision;
        }

        // A VK from 0xFF up is no key of its own, and the read of preferences.json skips it, so MediaStation cannot use it either.
        var system = known is null && (key.VirtualKey >= 0xFF || SystemButtons.IsSystemKey(key.VirtualKey));
        _learningKeyMs = key.TimeMs;
        _learningKeys[key.VirtualKey] = new LearningKey(routing.LearnId ?? 0, known, system);
        _holds.Hold(id, known ?? ActionKind.Back, source, key.TimeMs, !system);
        if (known == ActionKind.Back)
        {
            _holds.TryArmLong(id, ActionKind.Back, source, key.TimeMs);
        }

        return system ? PassDecision : new InputDecision(true, NoActions);
    }

    /// <summary>
    /// A usage of a HID button in the step. A usage that comes with a VK is answered by the key: a key that comes while the usage waits, a key of the
    /// step that is still held, or one that went down or up within the correlation window (AD-8). Every other usage waits: it answers at its release,
    /// not before the correlation window ends. Over a foreign window only Home acts, as out of the step.
    /// </summary>
    private InputDecision OnLearningHid(string deviceKey, string? signature, HidConsumerReport report, InputRouting routing)
    {
        _hidAnswer = null;
        ActionKind? known = _map.Current.TryGetHid(signature, report.Usage, out var kind) ? kind : null;
        if (IsForeign())
        {
            return known == ActionKind.Home
                ? new InputDecision(false, [new ActionMessage(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, report.TimeMs)])
                : PassDecision;
        }

        if (SystemButtons.IsCollidingUsage(report.Usage)
            || _learningKeys.Count > 0
            || (_learningKeyMs is { } keyMs && Math.Abs(report.TimeMs - keyMs) <= CorrelationWindowMs))
        {
            return PassDecision;
        }

        DateTimeOffset? longAt = known == ActionKind.Back ? _time.GetUtcNow().AddMilliseconds(_holds.LongPressMs) : null;
        _hidAnswer = new HidAnswer(deviceKey, report.Usage, report.TimeMs, routing.LearnId ?? 0, known, longAt, null);
        return PassDecision;
    }

    private InputDecision OnHidRelease(string deviceKey, long timeMs)
    {
        if (_hidAnswer is not { DueAt: null } answer || answer.DeviceKey != deviceKey)
        {
            return PassDecision;
        }

        var routing = _routing.Current;
        if (routing.Mode != InputMode.Learning || routing.LearnId != answer.LearnId)
        {
            _hidAnswer = null;
            return PassDecision;
        }

        var age = timeMs - answer.TimeMs;
        if (age < CorrelationWindowMs)
        {
            _hidAnswer = answer with { LongAt = null, DueAt = _time.GetUtcNow().AddMilliseconds(CorrelationWindowMs - age) };
            return PassDecision;
        }

        _hidAnswer = null;
        return new InputDecision(false, NoActions) { Button = Observed(answer, ButtonPress.Short) };
    }

    /// <summary>The deadlines of the step: the held Back and a HID answer that waited for the correlation window. Never an Action.</summary>
    private InputDecision OnLearningTimer(DateTimeOffset now, InputRouting routing)
    {
        if (_holds.TakeDueLong(now) is { } pending)
        {
            if (pending.Id.IsGamepad)
            {
                return new InputDecision(false, NoActions)
                {
                    Button = Observed(routing.LearnId ?? 0, null, 0, ActionKind.Back, ButtonPress.Long, false),
                };
            }

            // The answer of a held Back is the long one: its release gives nothing more.
            if (_learningKeys.Remove(pending.Id.Code, out var pressed) && pressed.LearnId == routing.LearnId)
            {
                return new InputDecision(false, NoActions)
                {
                    Button = Observed(pressed.LearnId, ButtonSource.Key, pending.Id.Code, ActionKind.Back, ButtonPress.Long, false),
                };
            }
        }

        if (_hidAnswer is { } answer && (answer.DueAt ?? answer.LongAt) is { } due && now >= due)
        {
            _hidAnswer = null;
            if (answer.LearnId == routing.LearnId)
            {
                return new InputDecision(false, NoActions)
                {
                    Button = Observed(answer, answer.DueAt is null ? ButtonPress.Long : ButtonPress.Short),
                };
            }
        }

        return PassDecision;
    }

    private static RawButtonObserved Observed(HidAnswer answer, ButtonPress press) =>
        Observed(
            answer.LearnId,
            ButtonSource.Hid,
            answer.Usage,
            answer.Known,
            press,
            answer.Known is null && SystemButtons.IsSystemUsage(answer.Usage));

    // The code of a key of the system does not leave the policy.
    private static RawButtonObserved Observed(long learnId, ButtonSource? source, int code, ActionKind? known, ButtonPress press, bool system) =>
        new(learnId, source, known, press, system) { Code = source is null || system ? null : code };

    /// <summary>A press of the step that waits for its release.</summary>
    private sealed record LearningKey(long LearnId, ActionKind? Known, bool System);

    /// <summary>
    /// A HID usage that waits to be the answer: <c>LongAt</c> while a held Back waits for its threshold, <c>DueAt</c> after a release that came
    /// inside the correlation window.
    /// </summary>
    private sealed record HidAnswer(
        string DeviceKey,
        int Usage,
        long TimeMs,
        long LearnId,
        ActionKind? Known,
        DateTimeOffset? LongAt,
        DateTimeOffset? DueAt)
    {
        // No code in a ToString() (E04-REQ-09).
        public override string ToString() => $"HidAnswer {{ LearnId = {LearnId}, Known = {Known} }}";
    }
}
