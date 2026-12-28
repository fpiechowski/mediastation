using System;
using System.Collections.Generic;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Input;

/// <summary>
/// The local copy of the input map (AD-25): the Orchestrator writes it through <see cref="SetInputMap"/>, the Input thread reads it once per event, so a new
/// map lies between two events. Like <see cref="InputRoutingState"/>, the <c>lock</c> holds one reference assignment only, and the Input thread never waits
/// for the Orchestrator. The start map goes in the constructor, so the first key does not wait for a command.
/// </summary>
public sealed class InputMapState
{
    private readonly object _gate = new();
    private readonly InputConfig _input;
    private InputMap _current;

    public InputMapState(InputConfig input, IReadOnlyList<LearnedButton>? learned = null)
    {
        ArgumentNullException.ThrowIfNull(input);

        _input = input;
        _current = InputMap.Compose(input, learned ?? []);
    }

    public InputMap Current
    {
        get
        {
            lock (_gate)
            {
                return _current;
            }
        }
    }

    public void Apply(SetInputMap command)
    {
        ArgumentNullException.ThrowIfNull(command);

        var map = InputMap.Compose(_input, command.Learned);
        lock (_gate)
        {
            _current = map;
        }
    }
}
