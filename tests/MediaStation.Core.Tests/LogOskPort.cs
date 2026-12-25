using System;
using System.Collections.Generic;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;

namespace MediaStation.App.Platform.Window;

/// <summary>
/// Log-only adapter of the on-screen keyboard port, a test double since ticket 8.4 put the window behind the real port (<c>WindowOskPort</c>): every command leaves one entry
/// <c>oskCommand {type, cmdId, showId, targetKind, appId?, hwnd?}</c> and has no side effect. It does not pretend to be the
/// executor, so it sends no <see cref="CommandCompleted"/>. <c>targetKind</c>, <c>appId</c> and <c>hwnd</c> come from <see cref="ShowOsk"/>; an Action of
/// <see cref="SendOskAction"/> leaves no <c>kind</c> and no <c>phase</c>, as in the real port (ticket 8.13, AD-13). There is no text in a command and none in an entry (AD-9).
/// </summary>
public sealed class LogOskPort : IOskPort
{
    /// <summary>Source of the keyboard log entries.</summary>
    public const string Src = "osk";

    private readonly ILog _log;

    public LogOskPort(ILog log)
    {
        ArgumentNullException.ThrowIfNull(log);

        _log = log;
    }

    /// <inheritdoc />
    public void Show(ShowOsk command)
    {
        ArgumentNullException.ThrowIfNull(command);

        var data = Entry(command, command.ShowId);
        data["targetKind"] = command.Target.Kind;
        if (command.Target.AppId is { } appId)
        {
            data["appId"] = appId;
        }

        if (command.Target.Hwnd is { } hwnd)
        {
            data["hwnd"] = hwnd;
        }

        _log.Info(Src, "oskCommand", data);
    }

    /// <inheritdoc />
    public void Hide(HideOsk command)
    {
        ArgumentNullException.ThrowIfNull(command);

        _log.Info(Src, "oskCommand", Entry(command, command.ShowId));
    }

    /// <inheritdoc />
    public void SetTarget(SetOskTarget command)
    {
        ArgumentNullException.ThrowIfNull(command);

        var data = Entry(command, command.ShowId);
        data["targetKind"] = command.Target.Kind;
        if (command.Target.AppId is { } appId)
        {
            data["appId"] = appId;
        }

        _log.Info(Src, "oskCommand", data);
    }

    /// <inheritdoc />
    public void Deliver(SendOskAction command)
    {
        ArgumentNullException.ThrowIfNull(command);

        _log.Info(Src, "oskCommand", Entry(command, command.ShowId));
    }

    /// <inheritdoc />
    public void FocusDone(FocusOskDone command)
    {
        ArgumentNullException.ThrowIfNull(command);

        _log.Info(Src, "oskCommand", Entry(command, command.ShowId));
    }

    /// <inheritdoc />
    public void SetLanguage(SetLanguage command)
    {
        ArgumentNullException.ThrowIfNull(command);

        _log.Info(Src, "oskCommand", new Dictionary<string, object?>
        {
            ["type"] = command.GetType().Name,
            ["cmdId"] = command.CmdId,
            ["language"] = command.Language,
        });
    }

    private static Dictionary<string, object?> Entry(Command command, long showId) => new()
    {
        ["type"] = command.GetType().Name,
        ["cmdId"] = command.CmdId,
        ["showId"] = showId,
    };
}
