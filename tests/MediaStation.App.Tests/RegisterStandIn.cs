using System.IO;
using System.Text.Json;
using MediaStation.App.Setup;
using MediaStation.Core.Cli;
using MediaStation.Core.Tests;

namespace MediaStation.App.Tests;

/// <summary>The scheduled task as <see cref="RegisterStandIn"/> keeps it between two processes.</summary>
internal sealed record StandInTask(string Path, string Arguments, string WorkingDirectory, bool Enabled, string UserId);

/// <summary>
/// The installed <c>MediaStation.exe</c> of the tests of <c>tools/install.ps1</c> (ticket 6.2): when <see cref="FolderVariable"/> is set, the exe of
/// this test project runs the real <see cref="RegisterMode"/> with its own arguments, as the program in <see cref="ExeVariable"/> (the same startup
/// hook as <see cref="SupervisorStandIn"/>). The account is the folder of the test: its local data, its registry hive, its Start menu and a fake
/// Task Scheduler that lives in <see cref="SchedulerFile"/>. Without the variable it does nothing.
/// </summary>
internal static class RegisterStandIn
{
    public const string FolderVariable = "MEDIASTATION_TEST_REGISTER_STANDIN";

    /// <summary>The path of the program that the script wanted to start.</summary>
    public const string ExeVariable = "MEDIASTATION_TEST_REGISTER_EXE";

    /// <summary>Set to a number: the stand-in ends with this code and does nothing else.</summary>
    public const string ExitVariable = "MEDIASTATION_TEST_REGISTER_EXIT";

    public const string SchedulerFile = "scheduler.json";

    /// <summary>One line per start: the arguments as a JSON array.</summary>
    public const string CallsFile = "calls.jsonl";

    /// <summary>The "local application data" of the account of the test, below its folder.</summary>
    public const string LocalAppDataFolder = "localappdata";

    internal static void Start()
    {
        var folder = Environment.GetEnvironmentVariable(FolderVariable);
        if (!string.IsNullOrEmpty(folder))
        {
            Environment.Exit(Run(folder));
        }
    }

    public static Dictionary<string, StandInTask> ReadTasks(string folder)
    {
        var path = Path.Combine(folder, SchedulerFile);
        return File.Exists(path) ? JsonSerializer.Deserialize<Dictionary<string, StandInTask>>(File.ReadAllText(path))! : [];
    }

    public static void WriteTasks(string folder, Dictionary<string, StandInTask> tasks) =>
        File.WriteAllText(Path.Combine(folder, SchedulerFile), JsonSerializer.Serialize(tasks));

    private static int Run(string folder)
    {
        var args = Environment.GetCommandLineArgs().Skip(1).ToArray();
        File.AppendAllText(Path.Combine(folder, CallsFile), JsonSerializer.Serialize(args) + "\n");
        if (Environment.GetEnvironmentVariable(ExitVariable) is { Length: > 0 } forced)
        {
            return int.Parse(forced, System.Globalization.CultureInfo.InvariantCulture);
        }

        if (CliArgs.Parse(args) is not CliParseResult.Parsed { Mode: CliMode.Register options })
        {
            Console.Error.WriteLine($"the stand-in takes only --register, not: {string.Join(' ', args)}");
            return (int)ExitCode.InvalidArguments;
        }

        var scheduler = new FakeScheduler { Task = null };
        foreach (var (name, task) in ReadTasks(folder))
        {
            var definition = FakeDefinition.Installed(new FakeTrigger { Type = FakeDefinition.Logon, Enabled = task.Enabled, UserId = task.UserId });
            var action = definition.Actions.Items[0];
            (action.Path, action.Arguments, action.WorkingDirectory) = (task.Path, task.Arguments, task.WorkingDirectory);
            scheduler.Tasks[name] = definition;
        }

        using var hive = new SetupHive(Path.Combine(folder, "hive.dat"));
        var ports = new RegisterPorts(
            scheduler.Create,
            hive.Root,
            Path.Combine(folder, "menu"),
            Path.Combine(folder, LocalAppDataFolder),
            System.Security.Principal.WindowsIdentity.GetCurrent().Name,
            _ => new RecordingLog(),
            Console.Error);
        var code = RegisterMode.Run(options, Path.GetDirectoryName(Environment.GetEnvironmentVariable(ExeVariable))!, informationalVersion: null, ports);

        WriteTasks(folder, scheduler.Tasks.ToDictionary(
            pair => pair.Key,
            pair =>
            {
                var action = pair.Value.Actions.Items[0];
                var trigger = pair.Value.Triggers.Items[0];
                return new StandInTask(action.Path, action.Arguments, action.WorkingDirectory, trigger.Enabled, trigger.UserId);
            }));
        return (int)code;
    }
}
