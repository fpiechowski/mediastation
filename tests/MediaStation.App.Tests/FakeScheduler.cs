using System.IO;

namespace MediaStation.App.Tests;

// A stand-in of the Task Scheduler COM object for the late-bound calls of the App. No test reads or changes a real task.
// The classes keep the two traits of the real service that the rules depend on: a definition is a copy until it is registered,
// and the collections count from 1.

internal sealed class FakeScheduler
{
    public const string TaskName = "MediaStation";

    /// <summary>The registered tasks of the root folder by name.</summary>
    public Dictionary<string, FakeDefinition> Tasks { get; } = new(StringComparer.OrdinalIgnoreCase) { [TaskName] = FakeDefinition.Installed() };

    /// <summary>The task <see cref="TaskName"/>, or <c>null</c> when there is none.</summary>
    public FakeDefinition? Task
    {
        get => Tasks.GetValueOrDefault(TaskName);
        set
        {
            if (value is null)
            {
                Tasks.Remove(TaskName);
            }
            else
            {
                Tasks[TaskName] = value;
            }
        }
    }

    /// <summary>Thrown by each run on demand.</summary>
    public Exception? RunFailure { get; set; }

    /// <summary>The names of the tasks that were run on demand.</summary>
    public List<string> Runs { get; } = [];

    /// <summary>Thrown by the next reads of the task: a service that does not answer.</summary>
    public Exception? ReadFailure { get; set; }

    /// <summary>Thrown by each registration: access denied.</summary>
    public Exception? RegisterFailure { get; set; }

    /// <summary>A registration that succeeds and changes nothing.</summary>
    public bool IgnoreRegistration { get; set; }

    /// <summary>Waits in <see cref="Connect"/>: a service that hangs.</summary>
    public ManualResetEventSlim? Gate { get; set; }

    public int Connects { get; private set; }

    public List<(string Name, int Flags, object? User, object? Password, int LogonType)> Registrations { get; } = [];

    /// <summary>The managed thread of each connect.</summary>
    public List<int> Threads { get; } = [];

    public object Create() => this;

    public FakeDefinition NewTask(int flags)
    {
        Assert.Equal(0, flags);
        return FakeDefinition.Empty();
    }

    public void Connect()
    {
        Gate?.Wait(TimeSpan.FromSeconds(30));
        Connects++;
        Threads.Add(Environment.CurrentManagedThreadId);
    }

    public FakeFolder GetFolder(string path)
    {
        Assert.Equal("\\", path);
        return new FakeFolder(this);
    }
}

internal sealed class FakeFolder(FakeScheduler scheduler)
{
    public FakeTask GetTask(string name)
    {
        if (scheduler.ReadFailure is { } failure)
        {
            throw failure;
        }

        // What the real scripting object gives for a task that is not there.
        return scheduler.Tasks.TryGetValue(name, out var task)
            ? new FakeTask(scheduler, name, task)
            : throw new FileNotFoundException("The system cannot find the file specified.") { HResult = unchecked((int)0x80070002) };
    }

    public void RegisterTaskDefinition(string name, FakeDefinition definition, int flags, object? user, object? password, int logonType)
    {
        if (scheduler.RegisterFailure is { } failure)
        {
            throw failure;
        }

        scheduler.Registrations.Add((name, flags, user, password, logonType));
        if (!scheduler.IgnoreRegistration)
        {
            scheduler.Tasks[name] = definition.Clone();
        }
    }
}

internal sealed class FakeTask(FakeScheduler scheduler, string name, FakeDefinition registered)
{
    public bool Enabled => registered.Settings.Enabled;

    public FakeDefinition Definition => registered.Clone();

    public void Run(object? parameters)
    {
        Assert.Null(parameters);
        if (scheduler.RunFailure is { } failure)
        {
            throw failure;
        }

        scheduler.Runs.Add(name);
    }
}

internal sealed class FakeDefinition
{
    public const int Boot = 8;
    public const int Logon = 9;

    public required FakeCollection<FakeAction> Actions { get; init; }

    public required FakeCollection<FakeTrigger> Triggers { get; init; }

    public required FakeSettings Settings { get; init; }

    public required FakePrincipal Principal { get; init; }

    /// <summary>The task as the install script registers it.</summary>
    public static FakeDefinition Installed(params FakeTrigger[] triggers) => new()
    {
        Actions = new([new FakeAction { Type = 0, Path = @"C:\app\0.3.0\MediaStation.exe", Arguments = "--supervise", WorkingDirectory = @"C:\app\0.3.0" }]),
        Triggers = new(triggers.Length > 0 ? [.. triggers] : [new FakeTrigger { Type = Logon, Enabled = true }]),
        Settings = new FakeSettings { Enabled = true, RestartCount = 3 },
        Principal = new FakePrincipal { UserId = @"PC\user", RunLevel = 0 },
    };

    /// <summary>A new definition, with the defaults of the scheduler that matter here.</summary>
    public static FakeDefinition Empty() => new()
    {
        Actions = new([], type => new FakeAction { Type = type }),
        Triggers = new([], type => new FakeTrigger { Type = type, Enabled = true }),
        Settings = new FakeSettings
        {
            Enabled = true,
            ExecutionTimeLimit = "PT72H",
            Priority = 7,
            DisallowStartIfOnBatteries = true,
            StopIfGoingOnBatteries = true,
        },
        Principal = new FakePrincipal(),
    };

    public FakeDefinition Clone() => new()
    {
        Actions = new([.. Actions.Items.Select(action => action.Clone())]),
        Triggers = new([.. Triggers.Items.Select(trigger => trigger.Clone())]),
        Settings = Settings.Clone(),
        Principal = Principal.Clone(),
    };
}

internal sealed class FakeCollection<T>(List<T> items, Func<int, T>? create = null)
{
    public List<T> Items { get; } = items;

    public int Count => Items.Count;

    public T this[int index] => Items[index - 1];

    public T Create(int type)
    {
        var item = create!(type);
        Items.Add(item);
        return item;
    }
}

internal sealed class FakeAction
{
    public int Type { get; set; }

    public string Path { get; set; } = string.Empty;

    public string Arguments { get; set; } = string.Empty;

    public string WorkingDirectory { get; set; } = string.Empty;

    public FakeAction Clone() => (FakeAction)MemberwiseClone();
}

internal sealed class FakeTrigger
{
    public int Type { get; set; }

    public bool Enabled { get; set; }

    public string UserId { get; set; } = string.Empty;

    public FakeTrigger Clone() => (FakeTrigger)MemberwiseClone();
}

internal sealed class FakeSettings
{
    public bool Enabled { get; set; }

    public int RestartCount { get; set; }

    public string ExecutionTimeLimit { get; set; } = string.Empty;

    public int Priority { get; set; }

    public bool DisallowStartIfOnBatteries { get; set; }

    public bool StopIfGoingOnBatteries { get; set; }

    public int MultipleInstances { get; set; }

    public FakeSettings Clone() => (FakeSettings)MemberwiseClone();
}

internal sealed class FakePrincipal
{
    public string UserId { get; set; } = string.Empty;

    public int RunLevel { get; set; }

    public int LogonType { get; set; }

    public FakePrincipal Clone() => (FakePrincipal)MemberwiseClone();
}
