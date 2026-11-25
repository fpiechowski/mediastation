using System;

namespace MediaStation.App.Platform.Audio;

/// <summary>Who a pid is right now: the creation time and the full image path of its process (AD-15).</summary>
internal sealed record ProcessIdentity(DateTimeOffset StartTime, string Exe);

/// <summary>Reads the identity of a live process; <c>null</c> when it is gone or cannot be opened. Never throws.</summary>
internal interface IProcessIdentitySource
{
    ProcessIdentity? TryGet(int pid);
}
