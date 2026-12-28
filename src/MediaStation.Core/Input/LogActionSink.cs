using System;
using System.Collections.Generic;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;
using ActionMessage = MediaStation.Core.Contracts.Action;

namespace MediaStation.Core.Input;

/// <summary>
/// Adapter tylko-log konsumenta Actions i porażek InputHubu (AD-13): każde <see cref="Deliver"/> zostawia wpis
/// <c>action {kind, phase, source}</c>, a każde <see cref="Report"/> — <c>inputHubError {operation[, errorCode]}</c>.
/// Exception (ticket 8.13): while the routing is in the <c>osk</c> mode an Action of a panel key (arrows, OK, Back) leaves no
/// entry, because the sequence of their <c>kind</c> from the starting focus spells the typed text; the panel logs what it did itself (<c>oskActionApplied</c>).
/// Wpisy nie niosą <c>tsMono</c> ani surowych kodów (<c>vk</c>, <c>scan</c>, <c>usage</c>); te należą wyłącznie
/// do trybu <c>--calibrate-input</c>. Nie decyduje o niczym i nie rzuca wyjątku z powodu zapisu.
/// </summary>
public sealed class LogActionSink : IActionSink, IInputHubErrorSink
{
    /// <summary>Źródło wpisów logu wejścia (jak <c>InputHubRoutingPort.Src</c>).</summary>
    public const string Src = "input";

    private readonly ILog _log;
    private readonly InputRoutingState? _routing;

    /// <param name="log">The log of the entries.</param>
    /// <param name="routing">The local copy of the routing; <c>null</c> means an <c>action</c> entry in every mode.</param>
    public LogActionSink(ILog log, InputRoutingState? routing = null)
    {
        ArgumentNullException.ThrowIfNull(log);

        _log = log;
        _routing = routing;
    }

    /// <summary>Loguje jedną Action; kolejność kluczy jest kolejnością pól w logu: <c>kind</c>, <c>phase</c>, <c>source</c>.</summary>
    public void Deliver(ActionMessage action)
    {
        ArgumentNullException.ThrowIfNull(action);

        // The mode is read at the moment the pump delivers the Action (one reference under a lock, no wait on the Orchestrator).
        if (_routing?.Current.Mode == InputMode.Osk
            && action.Kind is (ActionKind.Up or ActionKind.Down or ActionKind.Left or ActionKind.Right or ActionKind.Ok or ActionKind.Back))
        {
            return; // the panel's own entry says what it did; a direction sequence would spell the text
        }

        _log.Info(Src, "action", new Dictionary<string, object?>
        {
            ["kind"] = action.Kind,
            ["phase"] = action.Phase,
            ["source"] = action.Source,
        });
    }

    /// <summary>A button of a learning step leaves no entry: it is a code of a button (E04-REQ-09).</summary>
    public void Observe(RawButtonObserved button) => ArgumentNullException.ThrowIfNull(button);

    /// <summary>Loguje porażkę huba; klucz <c>errorCode</c> jest pomijany, gdy operacja go nie zwróciła.</summary>
    public void Report(InputHubError error)
    {
        ArgumentNullException.ThrowIfNull(error);

        var data = new Dictionary<string, object?>
        {
            ["operation"] = error.Operation,
        };

        // Jawnie pomijamy klucz: JsonLinesLog serializuje wartość null w słowniku jako `"errorCode": null`.
        if (error.ErrorCode is { } errorCode)
        {
            data["errorCode"] = errorCode;
        }

        // The result of the release that came with a failed clip (DW-294); omitted when the operation has none.
        if (error.Released is { } released)
        {
            data["released"] = released;
        }

        _log.Error(Src, "inputHubError", data: data);
    }
}
