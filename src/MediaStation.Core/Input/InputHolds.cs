using System;
using System.Collections.Generic;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using ActionMessage = MediaStation.Core.Contracts.Action;

namespace MediaStation.Core.Input;

/// <summary>
/// The hold grid shared by the keyboard and the gamepad in <see cref="InputPolicy"/>: held entries, the single
/// pending <c>long</c> deadline and the <c>repeat</c> grid, all timed on the injected <see cref="TimeProvider"/>
/// (AD-14). Not thread-safe; it has the same single owner as the policy (the Input thread).
/// </summary>
internal sealed class InputHolds
{
    private readonly TimeProvider _time;
    private readonly int _repeatDelayMs;
    private readonly int _repeatIntervalMs;

    internal InputHolds(TimeProvider time, int longPressMs, int repeatDelayMs, int repeatIntervalMs)
    {
        _time = time;
        LongPressMs = longPressMs;
        _repeatDelayMs = repeatDelayMs;
        _repeatIntervalMs = repeatIntervalMs;
    }

    /// <summary>The <c>timing.longPressMs</c> threshold from the config.</summary>
    internal int LongPressMs { get; }

    /// <summary>Held keys and gamepad buttons, keyed by their identity.</summary>
    internal Dictionary<HeldId, HeldKey> Held { get; } = [];

    /// <summary>The single pending long press, or <c>null</c>.</summary>
    internal PendingLong? Pending { get; set; }

    /// <summary>Najbliższy termin: próg long-press albo najbliższy <c>repeat</c>; <c>null</c>, gdy nic nie czeka.</summary>
    internal DateTimeOffset? NextDeadline
    {
        get
        {
            var next = Pending?.Deadline;
            foreach (var held in Held.Values)
            {
                if (held.NextRepeatAt is { } at && (next is null || at < next))
                {
                    next = at;
                }
            }

            return next;
        }
    }

    /// <summary>A pending long press whose deadline is <see cref="LongPressMs"/> from now on the provider clock.</summary>
    internal PendingLong NewPendingLong(HeldId id, ActionKind kind, ActionSource source, long downTimeMs) =>
        new(id, kind, source, downTimeMs, _time.GetUtcNow().AddMilliseconds(LongPressMs));

    /// <summary>
    /// Wpis trzymanego klawisza albo przycisku pada: repeat uzbraja się tylko dla strzałek należących do MediaStation
    /// (klawisz połknięty, pad w wierszu dającym Actions) i dodatnich progów z configu, a decyzja naciśnięcia zostaje
    /// w <c>Swallow</c> na zwolnienie i autorepeat.
    /// </summary>
    internal HeldKey NewHeldKey(ActionKind kind, ActionSource source, long downTimeMs, bool swallow)
    {
        if (!swallow || !IsRepeatable(kind) || _repeatDelayMs <= 0 || _repeatIntervalMs <= 0)
        {
            return new HeldKey(kind, source, downTimeMs, null, 0, null, swallow);
        }

        var now = _time.GetUtcNow();
        return new HeldKey(
            kind,
            source,
            downTimeMs,
            now.AddMilliseconds(_repeatDelayMs),
            0,
            now.AddMilliseconds(InputPolicy.MaxRepeatHoldMs),
            swallow);
    }

    /// <summary><c>repeat</c> mają wyłącznie strzałki; OK, Back, Home i Keyboard zostają przy jednej Action.</summary>
    internal static bool IsRepeatable(ActionKind kind) =>
        kind is ActionKind.Up or ActionKind.Down or ActionKind.Left or ActionKind.Right;

    /// <summary>
    /// Jeden <c>repeat</c> na każdy klucz, którego termin minął. Spóźniony timer przeskakuje siatkę do najnowszego
    /// minionego terminu (bez serii po zacięciu wątku), a przekroczenie <see cref="InputPolicy.MaxRepeatHoldMs"/> kończy siatkę
    /// bez emisji i zostawia wpis w <c>Held</c> do key-up.
    /// </summary>
    internal void CollectRepeats(DateTimeOffset now, List<ActionMessage> actions)
    {
        List<HeldId>? due = null;
        foreach (var (id, held) in Held)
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
            var order = Held[left].NextRepeatAt!.Value.CompareTo(Held[right].NextRepeatAt!.Value);
            return order != 0 ? order : left.CompareTo(right);
        });

        foreach (var id in due)
        {
            var held = Held[id];
            if (held.NextRepeatAt is not { } nextRepeatAt)
            {
                continue;
            }

            if (held.RepeatEndsAt is { } endsAt && now >= endsAt)
            {
                Held[id] = held with { NextRepeatAt = null, RepeatEndsAt = null };
                continue;
            }

            // Ile terminów siatki minęło poza bieżącym; jeden repeat z najnowszego z nich.
            var missed = (long)(now - nextRepeatAt).TotalMilliseconds / _repeatIntervalMs;
            var index = held.RepeatIndex + (int)missed;
            actions.Add(new ActionMessage(
                held.Kind,
                ActionPhase.Repeat,
                held.Source,
                held.DownTimeMs + _repeatDelayMs + (index * (long)_repeatIntervalMs)));

            var following = nextRepeatAt.AddMilliseconds((missed + 1) * _repeatIntervalMs);
            var finished = held.RepeatEndsAt is { } limit && following >= limit;
            Held[id] = held with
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
/// </summary>
internal sealed record HeldKey(
    ActionKind Kind,
    ActionSource Source,
    long DownTimeMs,
    DateTimeOffset? NextRepeatAt,
    int RepeatIndex,
    DateTimeOffset? RepeatEndsAt,
    bool Swallow);
