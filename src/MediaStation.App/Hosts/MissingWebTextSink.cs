using System;
using System.Collections.Generic;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;

namespace MediaStation.App.Hosts;

/// <summary>
/// Text sink <c>web</c> for a run whose <c>web</c> host types nothing (AD-9): no BrowserHost, or a host that is no text sink (the dev harness). A character of
/// the on-screen keyboard has nowhere to go, so each one is a <c>warn</c> with the app and the reason <c>noTextSink</c>, never with the text (AD-9, AD-13).
/// Never throws and never blocks.
/// </summary>
internal sealed class MissingWebTextSink : IWebTextSink
{
    private readonly ILog _log;

    public MissingWebTextSink(ILog log)
    {
        ArgumentNullException.ThrowIfNull(log);
        _log = log;
    }

    /// <inheritdoc />
    public void InsertText(string appId, string text)
    {
        _log.Warn("browser", "textInsertDropped", new Dictionary<string, object?>
        {
            ["appId"] = appId,
            ["reason"] = "noTextSink",
        });
    }

    /// <inheritdoc />
    public void DeleteBackward(string appId)
    {
        _log.Warn("browser", "textInsertDropped", new Dictionary<string, object?>
        {
            ["appId"] = appId,
            ["reason"] = "noTextSink",
        });
    }
}
