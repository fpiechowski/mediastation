using System;
using System.Collections.Generic;
using MediaStation.Core.Config;
using MediaStation.Core.Supervise;

namespace MediaStation.Core.Cli;

/// <summary>Tryb pracy wybrany z argumentów CLI; <see cref="LogName"/> trafia do wpisów logu.</summary>
public abstract record CliMode
{
    private CliMode()
    {
    }

    /// <summary>Nazwa trybu w logu: <c>run</c>, <c>smoke</c>, <c>calibrateInput</c>, <c>supervise</c>, <c>version</c>, <c>applyVersion</c>, <c>checkConfig</c>, <c>register</c>, <c>shutdown</c> albo <c>launch</c>.</summary>
    public abstract string LogName { get; }

    /// <summary>Zwykły start: config, snapshot i okno shella.</summary>
    public sealed record Run : CliMode
    {
        public override string LogName => "run";
    }

    /// <summary>Smoke test wskazanej aplikacji (AD-13); <paramref name="AppId"/> spełnia <see cref="AppIdRule"/>.</summary>
    public sealed record Smoke(string AppId) : CliMode
    {
        public override string LogName => "smoke";
    }

    /// <summary>
    /// Kalibracja wejścia (AD-8, AD-13): tylko-log surowych kodów urządzenia <c>remote</c>, bez mapowania. With <paramref name="PickKeyboard"/>
    /// (<c>--pick-keyboard</c>) the mode ends on the first remote button that comes as an HID Consumer report and saves it as the Keyboard button.
    /// </summary>
    public sealed record CalibrateInput(bool PickKeyboard = false) : CliMode
    {
        public override string LogName => "calibrateInput";
    }

    /// <summary>
    /// The minimal parent process (AD-2): starts a child from the same exe, waits for it and passes on its exit code.
    /// It holds no instance mutex, reads no config and loads no WebView2. <paramref name="RollbackTo"/> is the name of the version
    /// folder a supervisor started by a handoff came from (ticket 11.11); null for the supervisor the task starts.
    /// </summary>
    public sealed record Supervise(string? RollbackTo = null) : CliMode
    {
        public override string LogName => "supervise";
    }

    /// <summary>
    /// <c>--apply-version &lt;path&gt;</c> (ticket 11.11): ask the running child to switch to the version folder at <paramref name="Path"/>
    /// and wait until it took the request. The author's way to apply a version without the Updater. It holds no instance mutex and opens no window.
    /// </summary>
    public sealed record ApplyVersion(string Path) : CliMode
    {
        public override string LogName => "applyVersion";
    }

    /// <summary>
    /// Print the version of the exe on stdout and exit with <see cref="ExitCode.Ok"/> (ticket 11.10): the Updater and the
    /// release check read it. It holds no instance mutex, reads no <c>install.json</c>, writes no log entry and opens no window.
    /// </summary>
    public sealed record Version : CliMode
    {
        public override string LogName => "version";
    }

    /// <summary>
    /// <c>--check-config [&lt;directory&gt;]</c> (backlog-34, rule P7 of the release strategy): read the three technical files and <c>preferences.json</c>, check them with
    /// <c>ConfigValidation</c> and <c>PreferencesReader</c>, print the errors and warnings on stdout and exit with <see cref="ExitCode.Ok"/> or <see cref="ExitCode.ConfigInvalid"/>.
    /// <paramref name="Directory"/> is the folder to read; null reads the <c>config\</c> of the installed app. It holds no instance mutex,
    /// writes no log entry, writes nothing in the folder and opens no window.
    /// </summary>
    public sealed record CheckConfig(string? Directory) : CliMode
    {
        public override string LogName => "checkConfig";
    }

    /// <summary>
    /// <c>--register [--check] [--data-root &lt;directory&gt;] [--task-name &lt;name&gt;] [--autostart on|off]</c> (AD-32): make the data folders,
    /// <c>install.json</c>, the "Apps" entry, the Start menu shortcut and, last, the scheduled task for the version folder of the exe.
    /// With <paramref name="Check"/> the mode only compares the version of the task with its own and changes nothing.
    /// A null value means that the argument was not given. It holds no instance mutex and opens no window.
    /// </summary>
    public sealed record Register(bool Check = false, string? DataRoot = null, string? TaskName = null, bool? Autostart = null) : CliMode
    {
        public override string LogName => "register";
    }

    /// <summary><c>--shutdown</c> (AD-32): end the supervisors and the app of the install folder. It holds no instance mutex and opens no window.</summary>
    public sealed record Shutdown : CliMode
    {
        public override string LogName => "shutdown";
    }

    /// <summary><c>--launch</c> (AD-32): run the scheduled task of the installation. The Start menu shortcut uses it. It holds no instance mutex and opens no window.</summary>
    public sealed record Launch : CliMode
    {
        public override string LogName => "launch";
    }
}

/// <summary>Wynik <see cref="CliArgs.Parse"/>: rozpoznany tryb albo polski powód odrzucenia.</summary>
public abstract record CliParseResult
{
    private CliParseResult()
    {
    }

    public sealed record Parsed(CliMode Mode) : CliParseResult;

    public sealed record Invalid(string Reason) : CliParseResult;
}

/// <summary>
/// Czysty parser argumentów CLI (AD-3: bez I/O). Rozpoznaje dokładnie te kształty, z rozróżnianiem wielkości liter:
/// brak argumentów → <see cref="CliMode.Run"/>; <c>--calibrate-input</c> i <c>--calibrate-input --pick-keyboard</c> → <see cref="CliMode.CalibrateInput"/>
/// (<c>--pick-keyboard</c> anywhere else is an unknown or an extra argument);
/// <c>--smoke &lt;appId&gt;</c> → <see cref="CliMode.Smoke"/>; <c>--supervise</c> i <c>--supervise --rollback-to &lt;wersja&gt;</c> → <see cref="CliMode.Supervise"/>; <c>--apply-version &lt;ścieżka&gt;</c> → <see cref="CliMode.ApplyVersion"/>; <c>--check-config</c> i <c>--check-config &lt;folder&gt;</c> → <see cref="CliMode.CheckConfig"/>; <c>--version</c> → <see cref="CliMode.Version"/>; <c>--register [--check] [--data-root &lt;folder&gt;] [--task-name &lt;nazwa&gt;] [--autostart on|off]</c> (opcje w dowolnej kolejności, każda najwyżej raz) → <see cref="CliMode.Register"/>; <c>--shutdown</c> → <see cref="CliMode.Shutdown"/>; <c>--launch</c> → <see cref="CliMode.Launch"/>. Każdy inny kształt to <see cref="CliParseResult.Invalid"/>
/// z polskim powodem. <c>appId</c> musi spełniać <see cref="AppIdRule"/>, tak jak <c>id</c> w <c>apps.json</c>, więc
/// <c>--smoke " "</c> nie jest trybem; to, czy taka aplikacja jest w <c>apps.json</c>, sprawdza dopiero tryb Smoke.
/// </summary>
public static class CliArgs
{
    public const string SmokeFlag = "--smoke";

    public const string CalibrateInputFlag = "--calibrate-input";

    /// <summary>The only flag of <see cref="CalibrateInputFlag"/>; it is not a mode, so it is valid only as the second argument right after it.</summary>
    public const string PickKeyboardFlag = "--pick-keyboard";

    public const string SuperviseFlag = "--supervise";

    public const string VersionFlag = "--version";

    public const string RollbackToFlag = "--rollback-to";

    public const string ApplyVersionFlag = "--apply-version";

    public const string CheckConfigFlag = "--check-config";

    public const string RegisterFlag = "--register";

    public const string ShutdownFlag = "--shutdown";

    public const string LaunchFlag = "--launch";

    /// <summary>Options of <see cref="RegisterFlag"/>; none of them is a mode.</summary>
    public const string CheckFlag = "--check";

    public const string DataRootFlag = "--data-root";

    public const string TaskNameFlag = "--task-name";

    public const string AutostartFlag = "--autostart";

    private const string MissingAppIdReason = "brak appId po --smoke";
    private const string EmptyAppIdReason = "appId nie może być pusty";
    private const string AppIdStartsWithDashReason = "appId nie może zaczynać się od '-'";
    private const string DuplicateModeReason = "tryb podano więcej niż raz";

    public static CliParseResult Parse(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);

        if (args.Count == 0)
        {
            return new CliParseResult.Parsed(new CliMode.Run());
        }

        if (args[0] == CalibrateInputFlag)
        {
            if (args.Count == 1)
            {
                return new CliParseResult.Parsed(new CliMode.CalibrateInput());
            }

            if (args[1] != PickKeyboardFlag)
            {
                return new CliParseResult.Invalid(ExtraArgumentReason(args, 1));
            }

            if (args.Count == 2)
            {
                return new CliParseResult.Parsed(new CliMode.CalibrateInput(PickKeyboard: true));
            }

            return new CliParseResult.Invalid(ExtraArgumentReason(args, 2));
        }

        if (args[0] == SuperviseFlag)
        {
            if (args.Count == 1)
            {
                return new CliParseResult.Parsed(new CliMode.Supervise());
            }

            if (args[1] != RollbackToFlag)
            {
                return new CliParseResult.Invalid(ExtraArgumentReason(args, 1));
            }

            if (args.Count == 2)
            {
                return new CliParseResult.Invalid("missing version after --rollback-to");
            }

            if (!VersionFolder.IsValidName(args[2]))
            {
                return new CliParseResult.Invalid($"--rollback-to needs a version name such as 1.2.3, not \"{args[2]}\"");
            }

            return args.Count == 3
                ? new CliParseResult.Parsed(new CliMode.Supervise(args[2]))
                : new CliParseResult.Invalid(ExtraArgumentReason(args, 3));
        }

        if (args[0] == ApplyVersionFlag)
        {
            if (args.Count == 1)
            {
                return new CliParseResult.Invalid("missing path after --apply-version");
            }

            var path = args[1];
            if (IsModeFlag(path))
            {
                return new CliParseResult.Invalid(DuplicateModeReason);
            }

            if (string.IsNullOrWhiteSpace(path) || path[0] == '-')
            {
                return new CliParseResult.Invalid("--apply-version needs a path to a version folder");
            }

            return args.Count == 2
                ? new CliParseResult.Parsed(new CliMode.ApplyVersion(path))
                : new CliParseResult.Invalid(ExtraArgumentReason(args, 2));
        }

        if (args[0] == CheckConfigFlag)
        {
            if (args.Count == 1)
            {
                return new CliParseResult.Parsed(new CliMode.CheckConfig(null));
            }

            var folder = args[1];
            if (IsModeFlag(folder))
            {
                return new CliParseResult.Invalid(DuplicateModeReason);
            }

            if (string.IsNullOrWhiteSpace(folder) || folder[0] == '-')
            {
                return new CliParseResult.Invalid("--check-config needs a path to a config folder");
            }

            return args.Count == 2
                ? new CliParseResult.Parsed(new CliMode.CheckConfig(folder))
                : new CliParseResult.Invalid(ExtraArgumentReason(args, 2));
        }

        if (args[0] == VersionFlag)
        {
            return args.Count == 1
                ? new CliParseResult.Parsed(new CliMode.Version())
                : new CliParseResult.Invalid(ExtraArgumentReason(args, 1));
        }

        if (args[0] == SmokeFlag)
        {
            if (args.Count == 1)
            {
                return new CliParseResult.Invalid(MissingAppIdReason);
            }

            var appId = args[1];
            if (IsModeFlag(appId))
            {
                return new CliParseResult.Invalid(DuplicateModeReason);
            }

            if (string.IsNullOrEmpty(appId))
            {
                return new CliParseResult.Invalid(EmptyAppIdReason);
            }

            if (appId[0] == '-')
            {
                return new CliParseResult.Invalid(AppIdStartsWithDashReason);
            }

            if (!AppIdRule.IsValid(appId))
            {
                return new CliParseResult.Invalid($"appId „{appId}” nie jest w kebab-case (np. „netflix”, „plex-htpc”)");
            }

            return args.Count == 2
                ? new CliParseResult.Parsed(new CliMode.Smoke(appId))
                : new CliParseResult.Invalid(ExtraArgumentReason(args, 2));
        }

        if (args[0] == RegisterFlag)
        {
            return ParseRegister(args);
        }

        if (args[0] == ShutdownFlag)
        {
            return args.Count == 1
                ? new CliParseResult.Parsed(new CliMode.Shutdown())
                : new CliParseResult.Invalid(ExtraArgumentReason(args, 1));
        }

        if (args[0] == LaunchFlag)
        {
            return args.Count == 1
                ? new CliParseResult.Parsed(new CliMode.Launch())
                : new CliParseResult.Invalid(ExtraArgumentReason(args, 1));
        }

        return new CliParseResult.Invalid(UnknownArgumentReason(args[0]));
    }

    private static CliParseResult ParseRegister(IReadOnlyList<string> args)
    {
        var mode = new CliMode.Register();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 1; index < args.Count; index++)
        {
            var option = args[index];
            if (option is not (CheckFlag or DataRootFlag or TaskNameFlag or AutostartFlag))
            {
                return new CliParseResult.Invalid(IsModeFlag(option) ? DuplicateModeReason : $"unknown --register option: {option}");
            }

            if (!seen.Add(option))
            {
                return new CliParseResult.Invalid($"{option} given more than once");
            }

            if (option == CheckFlag)
            {
                mode = mode with { Check = true };
                continue;
            }

            if (++index == args.Count)
            {
                return new CliParseResult.Invalid($"missing value after {option}");
            }

            var value = args[index];
            switch (option)
            {
                case DataRootFlag when WindowsPaths.IsFullyQualified(value):
                    mode = mode with { DataRoot = value };
                    break;
                case DataRootFlag:
                    return new CliParseResult.Invalid($"--data-root needs a fully qualified path, not \"{value}\"");
                case TaskNameFlag when !string.IsNullOrWhiteSpace(value) && value[0] != '-' && value.IndexOfAny(['\\', '/']) < 0:
                    mode = mode with { TaskName = value };
                    break;
                case TaskNameFlag:
                    return new CliParseResult.Invalid($"--task-name needs the name of a task in the root folder, not \"{value}\"");
                case AutostartFlag when value is "on" or "off":
                    mode = mode with { Autostart = value == "on" };
                    break;
                default:
                    return new CliParseResult.Invalid($"--autostart needs on or off, not \"{value}\"");
            }
        }

        return new CliParseResult.Parsed(mode);
    }

    /// <summary>True for the flag that selects a mode: a second one is "the mode given twice".</summary>
    private static bool IsModeFlag(string arg) =>
        arg is SmokeFlag or CalibrateInputFlag or SuperviseFlag or VersionFlag or ApplyVersionFlag or CheckConfigFlag or RegisterFlag or ShutdownFlag or LaunchFlag;

    private static string ExtraArgumentReason(IReadOnlyList<string> args, int index) =>
        IsModeFlag(args[index]) || args[index] == RollbackToFlag
            ? DuplicateModeReason
            : $"nadmiarowy argument: {args[index]}";

    private static string UnknownArgumentReason(string arg) => $"nieznany argument: {arg}";
}
