using System;
using System.Collections.Generic;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using ActionMessage = MediaStation.Core.Contracts.Action;

namespace MediaStation.Core.Input;

/// <summary>
/// Gamepad mapping of <see cref="InputPolicy"/>: turns XInput snapshots into Actions on the hold grid shared with the
/// keyboard (<see cref="InputHolds"/>). The foreground gate comes from the policy as a delegate, so the probe is
/// asked at the same moment as before the split. Not thread-safe; it has the same single owner as the policy.
/// </summary>
internal sealed class GamepadPolicy
{
    private readonly InputRoutingState _routing;
    private readonly InputHolds _holds;
    private readonly Func<bool> _isForeign;
    private readonly List<(GamepadButton Button, ActionKind Kind)> _gamepadMappings = [];
    private readonly HashSet<GamepadButton> _gamepadHome = [];
    private readonly HashSet<GamepadButton> _pressed = [];
    private readonly HashSet<GamepadButton> _gamepadBaseline = [];
    private bool _homeEmitted;
    private bool _gamepadBaselinePending;

    internal GamepadPolicy(InputConfig config, InputRoutingState routing, InputHolds holds, Func<bool> isForeign)
    {
        _routing = routing;
        _holds = holds;
        _isForeign = isForeign;

        // Brak sekcji w configu daje domyślne mapowanie; null całej sekcji (niepoprawny JSON) nie może wywrócić huba.
        if (config.Gamepad is { } gamepad)
        {
            _gamepadMappings.AddRange(gamepad.Mappings());
        }

        foreach (var button in config.GamepadHome)
        {
            _gamepadHome.Add(button);
        }
    }

    /// <summary>The decision for one snapshot; see <see cref="InputPolicy.OnGamepad"/>.</summary>
    internal InputDecision Decide(GamepadSnapshot snapshot)
    {
        _pressed.Clear();
        foreach (var button in snapshot.Buttons)
        {
            _pressed.Add(button);
        }

        // Brak odczytu to nie „wszystkie przyciski zwolnione”: trzymania pada znikają bez Actions, a pierwsza
        // dostępna migawka po przerwie jest nowym stanem początkowym (bez krawędzi press i bez Home).
        if (!snapshot.Available)
        {
            DropGamepadState();
            return InputPolicy.PassDecision;
        }

        // Nad obcym oknem pad nie daje Actions (także `gamepadHome`); pierwsza migawka po powrocie jest nowym stanem
        // początkowym, więc przycisk wciśnięty podczas nieobecności nie daje krawędzi.
        if (_isForeign())
        {
            DropGamepadState();
            return InputPolicy.PassDecision;
        }

        if (_gamepadBaselinePending)
        {
            AdoptGamepadBaseline();
            return InputPolicy.PassDecision;
        }

        var actions = new List<ActionMessage>();
        EmitGamepadHome(snapshot.TimeMs, actions);
        ReleaseGamepadButtons(snapshot.TimeMs, actions);
        PressGamepadButtons(snapshot.TimeMs, actions);

        return actions.Count == 0 ? InputPolicy.PassDecision : new InputDecision(false, actions);
    }

    /// <summary>
    /// Brak odczytu pada: zrzuca trzymania pada (także czekający <c>long</c>) bez żadnej Action i uzbraja nowy
    /// stan początkowy dla pierwszej dostępnej migawki. Trzymania klawiatury zostają nietknięte.
    /// </summary>
    private void DropGamepadState()
    {
        List<HeldId>? gamepadHeld = null;
        foreach (var id in _holds.Held.Keys)
        {
            if (id.IsGamepad)
            {
                (gamepadHeld ??= []).Add(id);
            }
        }

        if (gamepadHeld is not null)
        {
            foreach (var id in gamepadHeld)
            {
                _holds.Held.Remove(id);
            }
        }

        if (_holds.Pending is { } pending && pending.Id.IsGamepad)
        {
            _holds.Pending = null;
        }

        _homeEmitted = false;
        _gamepadBaseline.Clear();
        _gamepadBaselinePending = true;
    }

    /// <summary>
    /// Pierwsza migawka po przerwie: bieżące przyciski stają się stanem początkowym, więc ich zwolnienie jest ciche,
    /// a ponowne naciśnięcie dopiero po zwolnieniu daje krawędź. Pełna kombinacja Home jest już „trzymana”, więc
    /// nie daje drugiego <c>home</c> po reconnect.
    /// </summary>
    private void AdoptGamepadBaseline()
    {
        _gamepadBaselinePending = false;
        _gamepadBaseline.Clear();

        foreach (var button in _pressed)
        {
            _gamepadBaseline.Add(button);
        }

        _homeEmitted = _gamepadHome.Count >= 2 && _gamepadHome.IsSubsetOf(_pressed);
    }

    /// <summary>
    /// Pełna kombinacja daje jedno <c>home</c>; zwolnienie choćby jednego składnika uzbraja kolejne złożenie.
    /// Home jest dostarczany w każdym wierszu AD-8, niezależnie od routingu.
    /// </summary>
    private void EmitGamepadHome(long timeMs, List<ActionMessage> actions)
    {
        if (_gamepadHome.Count < 2 || !_gamepadHome.IsSubsetOf(_pressed))
        {
            _homeEmitted = false;
            return;
        }

        if (_homeEmitted)
        {
            return;
        }

        _homeEmitted = true;
        actions.Add(new ActionMessage(ActionKind.Home, ActionPhase.Press, ActionSource.Gamepad, timeMs));
    }

    /// <summary>
    /// Zwolnienie zmapowanego przycisku pada: kończy siatkę i domyka czekający <c>long</c> jako <c>press</c>,
    /// zgodnie z decyzją naciśnięcia. Kolejność jest deterministyczna, bo przy jednym terminie long może czekać
    /// tylko jeden przycisk.
    /// </summary>
    private void ReleaseGamepadButtons(long timeMs, List<ActionMessage> actions)
    {
        _gamepadBaseline.RemoveWhere(button => !_pressed.Contains(button));

        List<HeldId>? released = null;
        foreach (var (id, _) in _holds.Held)
        {
            if (id.IsGamepad && !_pressed.Contains(id.Button))
            {
                (released ??= []).Add(id);
            }
        }

        if (released is null)
        {
            return;
        }

        released.Sort();
        foreach (var id in released)
        {
            if (!_holds.Held.Remove(id, out var held))
            {
                continue;
            }

            if (_holds.Pending is { } pending && pending.Id == id)
            {
                _holds.Pending = null;
                actions.Add(new ActionMessage(held.Kind, ActionPhase.Press, pending.Source, timeMs));
            }
        }
    }

    /// <summary>
    /// Krawędź naciśnięcia: przyciski kombinacji Home nie mają własnego mapowania (walidacja), a przycisk
    /// niezmapowany nie dostaje wpisu w trzymanych. Wiersz AD-8 decyduje, czy naciśnięcie daje Actions; gdy nie,
    /// wpis i tak pamięta decyzję do zwolnienia, ale nie uzbraja siatki ani terminu long.
    /// </summary>
    private void PressGamepadButtons(long timeMs, List<ActionMessage> actions)
    {
        // Jedno odczytanie kopii na migawkę: cała decyzja naciśnięć pochodzi z tego samego wiersza (AD-8).
        var routing = _routing.Current;

        foreach (var (button, kind) in _gamepadMappings)
        {
            if (!_pressed.Contains(button) || _gamepadHome.Contains(button) || _gamepadBaseline.Contains(button))
            {
                continue;
            }

            var id = HeldId.ForGamepad(button);
            if (_holds.Held.ContainsKey(id))
            {
                continue;
            }

            var producesActions = GamepadProducesActions(kind, routing);
            _holds.Held.Add(id, _holds.NewHeldKey(kind, ActionSource.Gamepad, timeMs, producesActions));
            if (!producesActions)
            {
                continue;
            }

            if (InputPolicy.RequiresLongPress(kind, routing))
            {
                if (_holds.Pending is not null)
                {
                    actions.Add(new ActionMessage(kind, ActionPhase.Press, ActionSource.Gamepad, timeMs));
                    continue;
                }

                _holds.Pending = _holds.NewPendingLong(id, kind, ActionSource.Gamepad, timeMs);
                continue;
            }

            actions.Add(new ActionMessage(kind, ActionPhase.Press, ActionSource.Gamepad, timeMs));
        }
    }

    /// <summary>
    /// Tabela AD-8 dla pada: pad nie ma połknięcia, więc wiersz decyduje tylko o tym, czy naciśnięcie daje Actions.
    /// <c>app</c> + <c>moonlight</c> daje wyłącznie Home, <c>app</c> + <c>native</c> przepuszcza D-pad i OK, a każdy
    /// inny wiersz (także <c>app</c> bez <c>appType</c>, jak dla klawiatury) daje Actions.
    /// </summary>
    private static bool GamepadProducesActions(ActionKind kind, InputRouting routing) =>
        routing.Mode != InputMode.App
        || (routing.AppType switch
        {
            AppType.Moonlight => kind == ActionKind.Home,
            AppType.Native => kind is not (ActionKind.Up or ActionKind.Down or ActionKind.Left or ActionKind.Right or ActionKind.Ok),
            _ => true,
        });
}
