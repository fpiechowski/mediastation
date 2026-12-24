using Microsoft.Extensions.Time.Testing;
using MediaStation.App.Config;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Supervise;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>Ticket 1.1 (E01-REQ-04): a new version that reads the config, tries to write and dies before readiness leaves <c>config\</c> as it was.</summary>
public partial class SupervisorRunTests
{
    [Fact]
    public async Task Three_failed_starts_of_a_child_that_tries_to_write_leave_the_config_folder_byte_for_byte()
    {
        var root = Directory.CreateTempSubdirectory("ms-rollback-").FullName;
        try
        {
            var config = Path.Combine(root, "config");
            Directory.CreateDirectory(config);
            var fixtures = new DirectoryInfo(AppContext.BaseDirectory);
            while (!File.Exists(Path.Combine(fixtures.FullName, "MediaStation.slnx")))
            {
                fixtures = fixtures.Parent!;
            }

            foreach (var file in ConfigPreflight.RequiredFiles)
            {
                File.Copy(Path.Combine(fixtures.FullName, "tests", "fixtures", "config-v0.3.0", file), Path.Combine(config, file));
            }

            var before = Stamps(config);
            var failures = 0;
            var childLog = new RecordingLog();
            void Child()
            {
                var load = ConfigLoader.Load(config, childLog);
                using var store = new PreferencesStore(config, load.HasTechnicalFile, load.Loaded, message =>
                {
                    if (message is CommandFailed)
                    {
                        Interlocked.Increment(ref failures);
                    }
                }, childLog, new FakeTimeProvider());
                store.Apply(new ApplyPreferenceChange(1, load.Result.Config!.InitialPreferences!));
            }

            var time = new CountingTimeProvider();
            var launcher = new FakeLauncher(Step.Exit(1), Step.Exit(1), Step.Exit(1)) { BeforeStart = Child };
            var handoff = new FakeHandoff();
            var log = new RecordingLog();

            var run = await RunTwoFailuresThen(launcher, log, time, handoff, new FakeRejected());

            Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
            Assert.Contains("superviseRolledBack", log.Messages());
            Assert.Equal(3, failures);
            Assert.Equal(before, Stamps(config));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // Ticket 1.5 (AD-24): the signal of the child fails. In the probation the gate holds the writes, so three starts end in a rollback that finds
    // `config\` as it was. The supervisor writes the probation file, and the child reads it.
    [Fact]
    public async Task A_child_on_probation_with_a_failed_signal_writes_nothing_and_is_rolled_back()
    {
        var home = HomeOfBefore();
        try
        {
            var before = Stamps(home);
            var probation = new FakeProbation();
            var childLog = new RecordingLog();
            var time = new CountingTimeProvider();
            var launcher = new FakeLauncher(Step.Exit(1), Step.Exit(1), Step.Exit(1)) { BeforeStart = () => ChildWithAFailedSignal(home, childLog, probation.Read) };
            var log = new RecordingLog();

            var run = Run(launcher, log, time, CancellationToken.None, rollbackTo: Previous, probation: probation);
            await AdvanceThroughFailure(time, log, launcher, failures: 1, expectedStarts: 2);
            await AdvanceThroughFailure(time, log, launcher, failures: 2, expectedStarts: 3);

            Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
            Assert.Contains("superviseRolledBack", log.Messages());
            Assert.Equal(3, childLog.Messages().Count(msg => msg == "preferencesWritesHeld"));
            Assert.Equal(before, Stamps(home));
        }
        finally
        {
            Directory.Delete(home, recursive: true);
        }
    }

    // Outside the probation there is no rollback, so the gate opens without the signal: the child lives past the limit of readiness and its write is on disk.
    [Fact]
    public async Task A_child_outside_the_probation_with_a_failed_signal_lives_and_writes()
    {
        var home = HomeOfBefore();
        try
        {
            var probation = new FakeProbation();
            var childLog = new RecordingLog();
            var time = new CountingTimeProvider();
            var gate = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            var launcher = new FakeLauncher(Step.Wait(gate)) { BeforeStart = () => ChildWithAFailedSignal(home, childLog, probation.Read) };
            var log = new RecordingLog();

            var run = Run(launcher, log, time, CancellationToken.None, probation: probation);
            await WaitUntil(() => launcher.Children.Count == 1);
            time.Advance(RollbackPolicy.ReadinessTimeout + TimeSpan.FromSeconds(1));

            Assert.False(run.IsCompleted);
            Assert.False(launcher.Children[0].Killed);
            Assert.Contains("preferencesWritesOpenedWithoutSignal", childLog.Messages());
            Assert.True(File.Exists(Path.Combine(home, Preferences.FileName)));
            gate.SetResult(0);
            Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        }
        finally
        {
            Directory.Delete(home, recursive: true);
        }
    }

    private static string HomeOfBefore()
    {
        var home = Directory.CreateTempSubdirectory("ms-probation-").FullName;
        var fixtures = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(fixtures.FullName, "MediaStation.slnx")))
        {
            fixtures = fixtures.Parent!;
        }

        foreach (var file in ConfigPreflight.RequiredFiles)
        {
            File.Copy(Path.Combine(fixtures.FullName, "tests", "fixtures", "config-v0.3.0", file), Path.Combine(home, file));
        }

        return home;
    }

    // A child of the installed version 1.2.3: it reads the config, shows the home screen with a failed signal and sends the migration to the store.
    private static void ChildWithAFailedSignal(string home, RecordingLog childLog, Func<string?> readProbation)
    {
        var load = ConfigLoader.Load(home, childLog);
        var orchestrator = new CoreOrchestrator(load.Result.Config!, new FakeTimeProvider());
        using var store = new PreferencesStore(home, load.HasTechnicalFile, load.Loaded, _ => { }, childLog, new FakeTimeProvider());
        var gate = new ReadinessGate(static () => false, DefaultInstall.CurrentVersion, readProbation, childLog);
        gate.Attach(store.OpenWrites, message =>
        {
            foreach (var command in orchestrator.Handle(message).Commands)
            {
                store.Apply((ApplyPreferenceChange)command);
            }
        });
        gate.OnHomeScreen();
    }

    // Names, bytes and both times of every file and folder.
    private static string[] Stamps(string folder) =>
    [
        .. Directory.GetFileSystemEntries(folder, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Select(path => $"{path}|{(File.Exists(path) ? Convert.ToBase64String(File.ReadAllBytes(path)) : "dir")}|{File.GetLastWriteTimeUtc(path):O}|{File.GetCreationTimeUtc(path):O}"),
    ];
}
