using MediaStation.App.Config;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;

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
                }, childLog);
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

    // Names, bytes and both times of every file and folder.
    private static string[] Stamps(string folder) =>
    [
        .. Directory.GetFileSystemEntries(folder, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Select(path => $"{path}|{(File.Exists(path) ? Convert.ToBase64String(File.ReadAllBytes(path)) : "dir")}|{File.GetLastWriteTimeUtc(path):O}|{File.GetCreationTimeUtc(path):O}"),
    ];
}
