using System.Collections.Generic;

namespace MediaStation.Core.Contracts;

/// <summary>
/// Command of the Orchestrator to the availability port (AD-4, AD-31): look for the program file of every <c>native</c> entry and for Microsoft Edge. The port
/// takes the entries from the last <see cref="SetAppRegistry"/>, so no path is in this contract. The only answer is <see cref="AvailabilityRead"/>; after an
/// error there is none.
/// </summary>
public sealed record CheckAvailability(long CmdId) : Command(CmdId);

/// <summary>
/// What the port found for the command <see cref="CmdId"/> (AD-31): <see cref="EdgeMissing"/> when Microsoft Edge is not installed, and the ids of the
/// <c>native</c> entries whose program file does not exist. A file that the port cannot read counts as present.
/// </summary>
public sealed record AvailabilityRead(long CmdId, bool EdgeMissing, IReadOnlyList<string> MissingPrograms) : Event;
