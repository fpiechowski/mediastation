using System.Collections.Generic;
using MediaStation.Core.Logging;
using MediaStation.Core.Supervise;
using MediaStation.Core.Update;

namespace MediaStation.App.Update;

/// <summary>
/// The decision at start whether this process checks for updates (AD-17, ticket 11.13): the gate of <see cref="UpdateGate"/> and the endpoint of <see cref="UpdateEndpoint"/>, with one log entry for
/// the outcome. <c>null</c> means the Orchestrator gets <c>updateChecks: false</c> and no <see cref="Updater"/> is built, so nothing asks the network.
/// </summary>
public static class UpdaterSetup
{
    private const string Disabled = "updateChecksDisabled";

    public static UpdateEndpoint? Resolve(InstallContext? install, bool devServer, string? repo, string? apiOverride, ILog log)
    {
        if (UpdateGate.Reason(install, devServer) is { } reason)
        {
            log.Info(Updater.Src, Disabled, new Dictionary<string, object?> { ["reason"] = reason });
            return null;
        }

        var resolved = UpdateEndpoint.Resolve(repo, apiOverride);
        if (resolved is not RequestParse<UpdateEndpoint>.Parsed { Value: var endpoint })
        {
            log.Warn(Updater.Src, Disabled, new Dictionary<string, object?> { ["reason"] = ((RequestParse<UpdateEndpoint>.Invalid)resolved).Reason });
            return null;
        }

        if (endpoint.IsOverride)
        {
            log.Info(Updater.Src, "updateApiOverride", new Dictionary<string, object?> { ["api"] = endpoint.LatestUrl });
        }

        return endpoint;
    }
}
