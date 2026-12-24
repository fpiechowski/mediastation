using System;
using System.Collections.Generic;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Supervise;

namespace MediaStation.App.Config;

/// <summary>
/// The gate of the writes in <c>config\</c> (AD-24): the readiness signal, then the open of the writes, then <see cref="ReadinessReported"/>, once. After a
/// failed signal the gate reads the probation file once and <see cref="ReadinessDecision"/> says whether the writes open without the signal
/// (<c>warn preferencesWritesOpenedWithoutSignal</c>) or stay closed until the process ends (<c>warn preferencesWritesHeld</c>). The home screen and
/// <see cref="Attach"/> can come in either order; the steps run at the second one. Both calls come on the UI thread, so there is no lock.
/// </summary>
/// <param name="installedVersion">The version folder of an installed exe; <c>null</c> without <c>install.json</c>, and then nobody reads the probation file.</param>
/// <param name="readProbation">The text of the probation file, <c>null</c> without a file. The gate never writes or deletes it (AD-17).</param>
internal sealed class ReadinessGate(Func<bool> signal, string? installedVersion, Func<string?> readProbation, ILog log)
{
    private System.Action? _openWrites;
    private Action<IOrchestratorMessage>? _post;
    private bool _decided;
    private bool _ready;
    private bool _done;

    /// <summary>The home screen reached the page.</summary>
    public void OnHomeScreen()
    {
        if (!_decided)
        {
            Decide();
        }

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

    private void Decide()
    {
        _decided = true;
        var signalled = signal();
        var probation = signalled || installedVersion is null ? new ProbationRead.None() : Probation();
        var decision = ReadinessDecision.Resolve(signalled, installedVersion, probation);
        switch (decision.Gate)
        {
            case WriteGate.Held:
                log.Warn(ConfigLoader.Src, "preferencesWritesHeld", new Dictionary<string, object?> { ["reason"] = decision.HeldReason });
                return;
            case WriteGate.OpenWithoutSignal:
                log.Warn(ConfigLoader.Src, "preferencesWritesOpenedWithoutSignal");
                break;
        }

        _ready = true;
    }

    private ProbationRead Probation()
    {
        try
        {
            if (readProbation() is not { } text)
            {
                return new ProbationRead.None();
            }

            return ProbationFile.Parse(text) switch
            {
                RequestParse<ProbationRecord>.Parsed parsed => new ProbationRead.Parsed(parsed.Value),
                RequestParse<ProbationRecord>.Invalid invalid => new ProbationRead.Unreadable(invalid.Reason),
                _ => new ProbationRead.Unreadable("unknown"),
            };
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return new ProbationRead.Unreadable("readFailed", ex);
        }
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
