namespace MediaStation.Core.Contracts;

/// <summary>
/// Command of the Orchestrator to the port of the scheduled task (AD-4, AD-32): read the start with Windows. The only answer is
/// <see cref="AutostartRead"/>.
/// </summary>
public sealed record ReadAutostart(long CmdId) : Command(CmdId);

/// <summary>
/// Command of the Orchestrator to the port of the scheduled task (E01-REQ-11): give the "at logon" trigger the value <see cref="Enabled"/>. The port
/// answers with <see cref="AutostartRead"/> and then with one <see cref="CommandCompleted"/>, when the task says <see cref="Enabled"/>, or one
/// <see cref="CommandFailed"/> with <see cref="ErrorCode.AutostartFailed"/>.
/// </summary>
public sealed record SetAutostart(long CmdId, bool Enabled) : Command(CmdId);

/// <summary>What the scheduled task says now, read for the command <see cref="CmdId"/> (E01-REQ-11).</summary>
public sealed record AutostartRead(long CmdId, bool? Enabled, AutostartProblem? Problem) : Event;

/// <summary>The hour format of Windows after a change of the regional settings (E01-REQ-13).</summary>
public sealed record ClockFormatChanged(ClockFormat Clock) : Event;
