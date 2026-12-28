using MediaStation.Core.Cli;

namespace MediaStation.Core.Tests;

public class ExitCodeTests
{
    [Fact]
    public void Exit_codes_have_exactly_the_pinned_names_and_values()
    {
        (string Name, int Value)[] expected =
        [
            ("Ok", 0),
            ("InvalidArguments", 2),
            ("AlreadyRunning", 3),
            ("ShellStartFailed", 5),
            ("ConfigInvalid", 6),
            ("InputHubFailed", 7),
            ("SmokeFailed", 8),
            ("SuperviseChildStartFailed", 9),
            ("InstallInvalid", 10),
            ("ShellProcessFailed", 11),
            ("CdpUnavailable", 12),
            ("PortInUse", 13),
            ("ProfileInUse", 14),
            ("ApplyVersion", 15),
            ("ApplyVersionFailed", 16),
            ("CalibrationNoPress", 17),
            ("CalibrationSaveFailed", 18),
            ("RestartRequested", 19),
            ("NewerInstalled", 20),
            ("ShutdownFailed", 21),
            ("RegisterFailed", 22),
        ];

        var actual = Enum.GetValues<ExitCode>()
            .Select(code => (code.ToString(), (int)code))
            .ToArray();

        Assert.Equal(expected, actual);
    }
}
