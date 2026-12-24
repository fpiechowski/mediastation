using MediaStation.Core.Contracts;
using MediaStation.Core.Ports;

namespace MediaStation.Core.Tests;

/// <summary>The port of the start with Windows for a loop test with no scheduled task: it takes the commands and answers nothing.</summary>
internal sealed class SilentAutostartPort : IAutostartPort
{
    public void Read(ReadAutostart command)
    {
    }

    public void Set(SetAutostart command)
    {
    }
}
