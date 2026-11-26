using System.Collections.Generic;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Orchestrator;

public sealed partial class Orchestrator
{
    /// <summary>
    /// A request to switch to another installed version (AD-17, ticket 11.11): one <see cref="ApplyUpdate"/> in every state, no state
    /// change and no snapshot. What may be applied is the executor's decision (it knows the install root); the Orchestrator only
    /// keeps every Command on its own path (AD-3). The Updater (ticket 14) adds <c>UpdateStaged</c> next to this arm.
    /// </summary>
    private OrchestratorResult OnApplyVersionRequested(ApplyVersionRequested requested) =>
        new([new ApplyUpdate(NextCmdId(), requested.Path)], null);
}
