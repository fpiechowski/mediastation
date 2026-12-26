namespace MediaStation.App.Platform.System;

/// <summary>A running process with its image path and command line, the source of the adoption match of the Moonlight and native hosts.</summary>
internal readonly record struct ProcessCommandLine(int Pid, string ExecutablePath, string CommandLine);
