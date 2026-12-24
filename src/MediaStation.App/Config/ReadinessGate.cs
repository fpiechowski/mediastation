using System.Collections.Generic;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.App.Config;

/// <summary>
/// The gate of the writes in <c>config\</c> (AD-24): the readiness signal, then the open of the writes, then <see cref="ReadinessReported"/>, once. A signal
/// that failed keeps the writes closed until the process ends (<c>warn preferencesWritesHeld</c>). The home screen and <see cref="Attach"/> can come in
/// either order; the steps run at the second one. Both calls come on the UI thread, so there is no lock.
/// </summary>
internal sealed class ReadinessGate(Func<bool> signal, ILog log)
{
    private System.Action? _openWrites;
    private Action<IOrchestratorMessage>? _post;
    private bool _ready;
    private bool _done;

    /// <summary>The home screen reached the page.</summary>
    public void OnHomeScreen()
    {
        if (!signal())
        {
            log.Warn(ConfigLoader.Src, "preferencesWritesHeld");
            return;
        }

        _ready = true;
        Run();
    }

    /// <summary>Gives the steps, after the start of the loop: its first message is <see cref="OrchestratorStarted"/>.</summary>
    public void Attach(System.Action openWrites, Action<IOrchestratorMessage> post)
    {
        ArgumentNullException.ThrowIfNull(openWrites);
        ArgumentNullException.ThrowIfNull(post);

        _openWrites = openWrites;
        _post = post;
        Run();
    }

    private void Run()
    {
        if (!_ready || _done || _openWrites is not { } openWrites || _post is not { } post)
        {
            return;
        }

        _done = true;
        openWrites();
        post(new ReadinessReported());
    }
}
