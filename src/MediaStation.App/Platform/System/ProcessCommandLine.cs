namespace MediaStation.App.Platform.System;

/// <summary>A running process with its image path and command line (ticket 10.7: the source of the Moonlight adoption match).</summary>
internal readonly record struct ProcessCommandLine(int Pid, string ExecutablePath, string CommandLine);
