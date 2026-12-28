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
/// In a step of the learning of the remote (<see cref="InputMode.Learning"/>) the pad gives no Action: the pad cannot be learned, and only its
/// held Back ends the step (AD-28).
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
        // One read of the copy per snapshot: the whole decision comes from the same row (AD-8). The grid is brought in
        // line with the mode first, so a hold started in the previous mode has lost its repeat grid and long press.
        var routing = _routing.Current;
        _holds.SyncMode(routing.Mode);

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
        EmitGamepadHome(snapshot.TimeMs, routing, actions);
        ReleaseGamepadButtons(snapshot.TimeMs, routing, actions);
        PressGamepadButtons(snapshot.TimeMs, routing, actions);

        return actions.Count == 0 ? InputPolicy.PassDecision : new InputDecision(false, actions);
    }

    /// <summary>
    /// Brak odczytu pada: zrzuca trzymania pada (także czekający <c>long</c>) bez żadnej Action i uzbraja nowy
    /// stan początkowy dla pierwszej dostępnej migawki. Trzymania klawiatury zostają nietknięte.
    /// </summary>
    private void DropGamepadState()
    {
        _holds.DropGamepad();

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
    /// Home jest dostarczany w każdym wierszu AD-8, niezależnie od routingu. A step of the learning takes the combination with no <c>home</c>, and the
    /// combination held out of the step gives none either.
    /// </summary>
    private void EmitGamepadHome(long timeMs, InputRouting routing, List<ActionMessage> actions)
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
        if (routing.Mode != InputMode.Learning)
        {
            actions.Add(new ActionMessage(ActionKind.Home, ActionPhase.Press, ActionSource.Gamepad, timeMs));
        }
    }

    /// <summary>
    /// Zwolnienie zmapowanego przycisku pada: kończy siatkę i domyka czekający <c>long</c> jako <c>press</c>,
    /// zgodnie z decyzją naciśnięcia. Kolejność jest deterministyczna, bo przy jednym terminie long może czekać
    /// tylko jeden przycisk.
    /// </summary>
    private void ReleaseGamepadButtons(long timeMs, InputRouting routing, List<ActionMessage> actions)
    {
        _gamepadBaseline.RemoveWhere(button => !_pressed.Contains(button));

        foreach (var released in _holds.ReleaseGamepadIf(_pressed.Contains))
        {
            if (released.Long is { } pending && routing.Mode != InputMode.Learning)
            {
                actions.Add(new ActionMessage(released.Held.Kind, ActionPhase.Press, pending.Source, timeMs));
            }
        }
    }

    /// <summary>
    /// Krawędź naciśnięcia: przyciski kombinacji Home nie mają własnego mapowania (walidacja), a przycisk
    /// niezmapowany nie dostaje wpisu w trzymanych. Wiersz AD-8 decyduje, czy naciśnięcie daje Actions; gdy nie,
    /// wpis i tak pamięta decyzję do zwolnienia, ale nie uzbraja siatki ani terminu long.
    /// </summary>
    private void PressGamepadButtons(long timeMs, InputRouting routing, List<ActionMessage> actions)
    {
        foreach (var (button, kind) in _gamepadMappings)
        {
            if (!_pressed.Contains(button) || _gamepadHome.Contains(button) || _gamepadBaseline.Contains(button))
            {
                continue;
            }

            var id = HeldId.ForGamepad(button);
            if (_holds.Contains(id))
            {
                continue;
            }

            if (routing.Mode == InputMode.Learning)
            {
                _holds.Begin(id, kind, ActionSource.Gamepad, timeMs, false);
                if (kind == ActionKind.Back)
                {
                    _holds.TryArmLong(id, kind, ActionSource.Gamepad, timeMs);
                }

                continue;
            }

            var producesActions = GamepadProducesActions(kind, routing);
            _holds.Begin(id, kind, ActionSource.Gamepad, timeMs, producesActions);
            if (!producesActions)
            {
                continue;
            }

            if (InputPolicy.RequiresLongPress(kind, routing))
            {
                // One long deadline (AD-8): a second OK held in parallel gets press at once.
                if (!_holds.TryArmLong(id, kind, ActionSource.Gamepad, timeMs))
                {
                    actions.Add(new ActionMessage(kind, ActionPhase.Press, ActionSource.Gamepad, timeMs));
                }

                continue;
            }

            actions.Add(new ActionMessage(kind, ActionPhase.Press, ActionSource.Gamepad, timeMs));
        }
    }

    /// <summary>
    /// Tabela AD-8 dla pada: pad nie ma połknięcia, więc wiersz decyduje tylko o tym, czy naciśnięcie daje Actions.
    /// <c>app</c> + <c>moonlight</c> daje wyłącznie Home, <c>app</c> + <c>native</c>/<c>website</c> przepuszcza D-pad i OK, a każdy
    /// inny wiersz (także <c>app</c> bez <c>appType</c>, jak dla klawiatury) daje Actions.
    /// </summary>
    private static bool GamepadProducesActions(ActionKind kind, InputRouting routing) =>
        routing.Mode != InputMode.App
        || (routing.AppType switch
        {
            AppType.Moonlight => kind == ActionKind.Home,
            AppType.Native or AppType.Website => kind is not (ActionKind.Up or ActionKind.Down or ActionKind.Left or ActionKind.Right or ActionKind.Ok),
            _ => true,
        });
}
