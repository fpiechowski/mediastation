using System;
using System.Collections.Generic;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using ActionMessage = MediaStation.Core.Contracts.Action;

namespace MediaStation.Core.Input;

/// <summary>
/// The hold grid shared by the keyboard and the gamepad in <see cref="InputPolicy"/>: held entries, the single
/// pending <c>long</c> deadline and the <c>repeat</c> grid, all timed on the injected <see cref="TimeProvider"/>
/// (AD-14). It is the only owner of the single-<c>long</c> rule and of releasing entries: the collections are private
/// and callers use the operations below (DW-223). Not thread-safe; it has the same single owner as the policy
/// (the Input thread).
/// </summary>
internal sealed class InputHolds
{
    private readonly TimeProvider _time;
    private readonly int _repeatDelayMs;
    private readonly int _repeatIntervalMs;

    // Held keys and gamepad buttons, keyed by their identity.
    private readonly Dictionary<HeldId, HeldKey> _held = [];

    // The single pending long press, or null.
    private PendingLong? _pending;

    // The last routing mode the grid saw; null until the first event.
    private InputMode? _mode;

    internal InputHolds(TimeProvider time, int longPressMs, int repeatDelayMs, int repeatIntervalMs)
    {
        _time = time;
        LongPressMs = longPressMs;
        _repeatDelayMs = repeatDelayMs;
        _repeatIntervalMs = repeatIntervalMs;
    }

    /// <summary>The <c>timing.longPressMs</c> threshold from the config.</summary>
    internal int LongPressMs { get; }

    /// <summary>Najbliższy termin: próg long-press albo najbliższy <c>repeat</c>; <c>null</c>, gdy nic nie czeka.</summary>
    internal DateTimeOffset? NextDeadline
    {
        get
        {
            var next = _pending?.Deadline;
            foreach (var held in _held.Values)
            {
                if (held.NextRepeatAt is { } at && (next is null || at < next))
                {
                    next = at;
                }
            }

            return next;
        }
    }

    /// <summary>The entry of a held key or button, if there is one.</summary>
    internal bool TryGet(HeldId id, out HeldKey held) => _held.TryGetValue(id, out held!);

    /// <summary>Whether the key or button has an entry.</summary>
    internal bool Contains(HeldId id) => _held.ContainsKey(id);

    /// <summary>
    /// An entry whose key-down is older than <see cref="InputPolicy.MaxRepeatHoldMs"/> at <paramref name="timeMs"/> is
    /// stale: its key-up was lost (secure desktop, UAC, unplugged keyboard, removed hook), so a new key-down starts a
    /// new press. A really held key with system autorepeat gives a new press every <see cref="InputPolicy.MaxRepeatHoldMs"/>.
    /// </summary>
    internal static bool IsStale(HeldKey held, long timeMs) => timeMs - held.DownTimeMs > InputPolicy.MaxRepeatHoldMs;

    /// <summary>Starts the entry of a key or button that just went down (see <see cref="NewHeldKey"/>).</summary>
    internal void Begin(HeldId id, ActionKind kind, ActionSource source, long downTimeMs, bool swallow) =>
        _held[id] = NewHeldKey(kind, source, downTimeMs, swallow);

    /// <summary>
    /// Starts an entry that never repeats: a key or button of a learning step (AD-28). Its release and autorepeat still follow
    /// <paramref name="swallow"/>, also after the step ended.
    /// </summary>
    internal void Hold(HeldId id, ActionKind kind, ActionSource source, long downTimeMs, bool swallow) =>
        _held[id] = new HeldKey(kind, source, downTimeMs, null, 0, null, swallow, LastSeenAt: _time.GetUtcNow());

    /// <summary>
    /// Arms the single pending <c>long</c> for the entry of <paramref name="id"/>, with the deadline
    /// <see cref="LongPressMs"/> from now on the provider clock. Returns <c>false</c> when another long press already
    /// waits (AD-8: one long deadline, so a second OK held in parallel gets <c>press</c> at once).
    /// </summary>
    internal bool TryArmLong(HeldId id, ActionKind kind, ActionSource source, long downTimeMs)
    {
        if (_pending is not null)
        {
            return false;
        }

        _pending = new PendingLong(id, kind, source, downTimeMs, _time.GetUtcNow().AddMilliseconds(LongPressMs));
        return true;
    }

    /// <summary>
    /// Removes the entry of <paramref name="id"/> together with its waiting <c>long</c>. <paramref name="released"/>
    /// is the long press that was waiting for this entry, if any; the caller decides whether it becomes a
    /// <c>press</c> (key-up, button release) or is dropped (stale entry).
    /// </summary>
    internal bool Release(HeldId id, out HeldKey held, out PendingLong? released)
    {
        released = null;
        if (!_held.Remove(id, out held!))
        {
            return false;
        }

        if (_pending is { } pending && pending.Id == id)
        {
            released = pending;
            _pending = null;
        }

        return true;
    }

    /// <summary>The waiting <c>long</c> when its deadline has passed at <paramref name="now"/>; it is taken out.</summary>
    internal PendingLong? TakeDueLong(DateTimeOffset now)
    {
        if (_pending is not { } pending || now < pending.Deadline)
        {
            return null;
        }

        _pending = null;
        return pending;
    }

    /// <summary>
    /// Releases every gamepad entry whose button is not pressed (<paramref name="isPressed"/> is <c>false</c>), in a
    /// deterministic order. Each result carries the long press that waited for the released entry.
    /// </summary>
    internal IReadOnlyList<ReleasedHold> ReleaseGamepadIf(Func<GamepadButton, bool> isPressed)
    {
        List<HeldId>? released = null;
        foreach (var id in _held.Keys)
        {
            if (id.IsGamepad && !isPressed(id.Button))
            {
                (released ??= []).Add(id);
            }
        }

        if (released is null)
        {
            return [];
        }

        released.Sort();
        var result = new List<ReleasedHold>(released.Count);
        foreach (var id in released)
        {
            if (Release(id, out var held, out var longPress))
            {
                result.Add(new ReleasedHold(held, longPress));
            }
        }

        return result;
    }

    /// <summary>Drops every gamepad entry and its waiting <c>long</c> without any Action; keyboard entries stay.</summary>
    internal void DropGamepad()
    {
        List<HeldId>? gamepad = null;
        foreach (var id in _held.Keys)
        {
            if (id.IsGamepad)
            {
                (gamepad ??= []).Add(id);
            }
        }

        if (gamepad is null)
        {
            return;
        }

        foreach (var id in gamepad)
        {
            Release(id, out _, out _);
        }
    }

    /// <summary>
    /// Marks the keyboard entry of <paramref name="id"/> as seen now: the system autorepeat of a held key is a hook event, so
    /// it proves the hook still delivers (DW-6). Does nothing when the entry is gone.
    /// </summary>
    internal void Touch(HeldId id)
    {
        if (_held.TryGetValue(id, out var held))
        {
            _held[id] = held with { LastSeenAt = _time.GetUtcNow() };
        }
    }

    /// <summary>
    /// Whether a keyboard entry has seen no hook event for longer than <paramref name="silenceMs"/> at <paramref name="now"/>:
    /// a held key gives system autorepeat all the time, so a silent entry means a lost key-up or a lost hook (DW-6).
    /// Gamepad entries do not count: XInput is polled, not hooked.
    /// </summary>
    internal bool HasSilentKeyboard(DateTimeOffset now, int silenceMs)
    {
        foreach (var (id, held) in _held)
        {
            if (!id.IsGamepad && (now - held.LastSeenAt).TotalMilliseconds > silenceMs)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Drops every keyboard entry and the <c>long</c> that waits for one of them, without any Action (a hook that was
    /// registered again has lost the key-ups of the old one, DW-6); gamepad entries stay, because XInput does not lose a release.
    /// </summary>
    internal void DropKeyboard()
    {
        List<HeldId>? keyboard = null;
        foreach (var id in _held.Keys)
        {
            if (!id.IsGamepad)
            {
                (keyboard ??= []).Add(id);
            }
        }

        if (keyboard is null)
        {
            return;
        }

        foreach (var id in keyboard)
        {
            Release(id, out _, out _);
        }
    }

    /// <summary>
    /// Brings the grid in line with the routing <paramref name="mode"/> before anything is armed (AD-8, DW-6): when the
    /// mode differs from the last one seen, the <c>repeat</c> grids and the waiting <c>long</c> of keys pressed in the
    /// previous mode end without emission. The entries stay, so a key-up and system autorepeat follow the decision
    /// of their key-down. The one exception is the waiting <c>long</c> of a Home from the hook: it is the same in every
    /// mode, so it stays and a key-up before the threshold still gives <c>press</c> (AD-8, "Zmiana trybu w trakcie trzymania").
    /// </summary>
    internal void SyncMode(InputMode mode)
    {
        if (_mode == mode)
        {
            return;
        }

        var first = _mode is null;
        _mode = mode;
        if (first)
        {
            return;
        }

        // A learning step has no Home long: a Home held into it is not the Windows key (AD-28).
        if (_pending is not { Kind: ActionKind.Home, Id.IsGamepad: false } || mode == InputMode.Learning)
        {
            _pending = null;
        }

        List<HeldId>? withGrid = null;
        foreach (var (id, held) in _held)
        {
            if (held.NextRepeatAt is not null || held.RepeatEndsAt is not null)
            {
                (withGrid ??= []).Add(id);
            }
        }

        if (withGrid is null)
        {
            return;
        }

        foreach (var id in withGrid)
        {
            _held[id] = _held[id] with { NextRepeatAt = null, RepeatEndsAt = null };
        }
    }

    /// <summary>
    /// After the <c>long</c> of a held OK was emitted in the <c>osk</c> mode, arms the <c>repeat</c> grid on its entry (AD-8, "Przytrzymanie w `osk`", ticket 8.16):
    /// the first <c>repeat</c> comes one interval after the long deadline and the nth is stamped key-down + <c>longPressMs</c> + n · <c>repeatIntervalMs</c>. The grid
    /// ends like the grid of an arrow (key-up, <see cref="SyncMode"/>, <see cref="InputPolicy.MaxRepeatHoldMs"/> from the key-down), because it is the same grid.
    /// Does nothing when the entry is gone, its press was not swallowed or the interval is not positive.
    /// </summary>
    internal void ArmRepeatAfterLong(PendingLong emitted)
    {
        ArgumentNullException.ThrowIfNull(emitted);

        if (_repeatIntervalMs <= 0
            || !_held.TryGetValue(emitted.Id, out var held)
            || !held.Swallow
            || held.NextRepeatAt is not null)
        {
            return;
        }

        var downAt = emitted.Deadline.AddMilliseconds(-LongPressMs);
        _held[emitted.Id] = held with
        {
            NextRepeatAt = emitted.Deadline.AddMilliseconds(_repeatIntervalMs),
            RepeatIndex = 0,
            RepeatEndsAt = downAt.AddMilliseconds(InputPolicy.MaxRepeatHoldMs),
            FirstRepeatOffsetMs = LongPressMs + _repeatIntervalMs,
        };
    }

    /// <summary>
    /// Wpis trzymanego klawisza albo przycisku pada: repeat uzbraja się tylko dla strzałek należących do MediaStation
    /// (klawisz połknięty, pad w wierszu dającym Actions) i dodatnich progów z configu, a decyzja naciśnięcia zostaje
    /// w <c>Swallow</c> na zwolnienie i autorepeat.
    /// </summary>
    internal HeldKey NewHeldKey(ActionKind kind, ActionSource source, long downTimeMs, bool swallow)
    {
        var now = _time.GetUtcNow();
        if (!swallow || !IsRepeatable(kind) || _repeatDelayMs <= 0 || _repeatIntervalMs <= 0)
        {
            return new HeldKey(kind, source, downTimeMs, null, 0, null, swallow, LastSeenAt: now);
        }

        return new HeldKey(
            kind,
            source,
            downTimeMs,
            now.AddMilliseconds(_repeatDelayMs),
            0,
            now.AddMilliseconds(InputPolicy.MaxRepeatHoldMs),
            swallow,
            LastSeenAt: now);
    }

    /// <summary>
    /// Only the arrows get <c>repeat</c> from the key-down; Back, Home and Keyboard stay at one Action, and OK gets <c>repeat</c> only after its <c>long</c> in the
    /// <c>osk</c> mode (<see cref="ArmRepeatAfterLong"/>).
    /// </summary>
    internal static bool IsRepeatable(ActionKind kind) =>
        kind is ActionKind.Up or ActionKind.Down or ActionKind.Left or ActionKind.Right;

    /// <summary>
    /// Jeden <c>repeat</c> na każdy klucz, którego termin minął. Spóźniony timer przeskakuje siatkę do najnowszego
    /// minionego terminu (bez serii po zacięciu wątku), a przekroczenie <see cref="InputPolicy.MaxRepeatHoldMs"/> kończy siatkę
    /// bez emisji i zostawia wpis do key-up. A stale entry is released only by the next key-down (<see cref="IsStale"/>).
    /// </summary>
    internal void CollectRepeats(DateTimeOffset now, List<ActionMessage> actions)
    {
        List<HeldId>? due = null;
        foreach (var (id, held) in _held)
        {
            if (held.NextRepeatAt is { } nextRepeatAt && now >= nextRepeatAt)
            {
                (due ??= []).Add(id);
            }
        }

        if (due is null)
        {
            return;
        }

        // Kolejność deterministyczna: najwcześniejszy termin, a przy remisie źródło i kod (VK albo przycisk pada).
        due.Sort((left, right) =>
        {
            var order = _held[left].NextRepeatAt!.Value.CompareTo(_held[right].NextRepeatAt!.Value);
            return order != 0 ? order : left.CompareTo(right);
        });

        foreach (var id in due)
        {
            var held = _held[id];
            if (held.NextRepeatAt is not { } nextRepeatAt)
            {
                continue;
            }

            if (held.RepeatEndsAt is { } endsAt && now >= endsAt)
            {
                _held[id] = held with { NextRepeatAt = null, RepeatEndsAt = null };
                continue;
            }

            // Ile terminów siatki minęło poza bieżącym; jeden repeat z najnowszego z nich.
            var missed = (long)(now - nextRepeatAt).TotalMilliseconds / _repeatIntervalMs;
            var index = held.RepeatIndex + (int)missed;
            actions.Add(new ActionMessage(
                held.Kind,
                ActionPhase.Repeat,
                held.Source,
                held.DownTimeMs + (held.FirstRepeatOffsetMs ?? _repeatDelayMs) + (index * (long)_repeatIntervalMs)));

            var following = nextRepeatAt.AddMilliseconds((missed + 1) * _repeatIntervalMs);
            var finished = held.RepeatEndsAt is { } limit && following >= limit;
            _held[id] = held with
            {
                NextRepeatAt = finished ? null : following,
                RepeatEndsAt = finished ? null : held.RepeatEndsAt,
                RepeatIndex = index + 1,
            };
        }
    }
}

/// <summary>
/// Tożsamość trzymanego wejścia: klawiatura (VK z hooka) albo pad (przycisk XInput), żeby jedna siatka
/// <c>repeat</c>/<c>long</c> obsługiwała oba źródła. <see cref="IComparable{T}"/> daje deterministyczną kolejność
/// przy remisie terminów.
/// </summary>
internal readonly record struct HeldId(int Family, int Code) : IComparable<HeldId>
{
    private const int KeyboardFamily = 0;
    private const int GamepadFamily = 1;

    public static HeldId ForKeyboard(int virtualKey) => new(KeyboardFamily, virtualKey);

    public static HeldId ForGamepad(GamepadButton button) => new(GamepadFamily, (int)button);

    public bool IsGamepad => Family == GamepadFamily;

    public GamepadButton Button => (GamepadButton)Code;

    public int CompareTo(HeldId other) =>
        Family != other.Family ? Family.CompareTo(other.Family) : Code.CompareTo(other.Code);
}

/// <summary>An entry removed by <see cref="InputHolds.ReleaseGamepadIf"/> and the <c>long</c> that waited for it.</summary>
internal readonly record struct ReleasedHold(HeldKey Held, PendingLong? Long);

/// <summary>Jeden czekający long-press: kind, source, czas naciśnięcia i termin na <see cref="TimeProvider"/>.</summary>
internal sealed record PendingLong(
    HeldId Id,
    ActionKind Kind,
    ActionSource Source,
    long DownTimeMs,
    DateTimeOffset Deadline);

/// <summary>
/// Jeden trzymany klawisz albo przycisk pada: kind i source z naciśnięcia (repeat dziedziczy je bez nowej
/// korelacji), decyzja naciśnięcia oraz siatka repeat — termin następnego <c>repeat</c>, jego indeks 0-based
/// i termin końca siatki (<see cref="InputPolicy.MaxRepeatHoldMs"/>). Wpisy bez repeat mają <c>null</c> w terminach i służą
/// tylko do prowadzenia zwolnienia za decyzją naciśnięcia (dla klawiatury także do połykania autorepeatu systemu).
/// <paramref name="FirstRepeatOffsetMs"/> is the offset of the first <c>repeat</c> from the key-down; <c>null</c> means <c>timing.repeatDelayMs</c> (an arrow),
/// and an OK whose grid was armed after its <c>long</c> has <c>longPressMs</c> + <c>repeatIntervalMs</c>.
/// <paramref name="LastSeenAt"/> is the provider time of the last hook event of the key (its key-down or an autorepeat): the hook watchdog
/// reads it to tell a held key from a lost key-up (DW-6).
/// </summary>
internal sealed record HeldKey(
    ActionKind Kind,
    ActionSource Source,
    long DownTimeMs,
    DateTimeOffset? NextRepeatAt,
    int RepeatIndex,
    DateTimeOffset? RepeatEndsAt,
    bool Swallow,
    long? FirstRepeatOffsetMs = null,
    DateTimeOffset LastSeenAt = default);
