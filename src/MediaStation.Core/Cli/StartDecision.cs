using System;
using System.Collections.Generic;
using MediaStation.Core.Config;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Cli;

/// <summary>
/// Czysta decyzja startu (AD-3): argumenty → tryb, mutex sprawdzany dopiero po poprawnym parse (poza supervisorem, który go nie bierze), a komunikaty
/// i kody wyjścia odpowiadają wierszom macierzy I/O. App tylko wykonuje decyzję: loguje i kończy proces.
/// </summary>
public abstract record StartDecision
{
    private StartDecision()
    {
    }

    /// <summary>Tryb główny: config, snapshot i okno shella.</summary>
    public sealed record Run : StartDecision;

    /// <summary>
    /// Kalibracja wejścia (AD-13): sam InputHub bez okna i bez UI, log wyłącznie surowych kodów urządzenia
    /// <c>remote</c>, zamknięcie po 60 s albo Esc z klawiatury. With <paramref name="PickKeyboard"/> the mode ends on the first remote
    /// button that comes as an HID Consumer report and saves it to <c>input.json</c> as the Keyboard button.
    /// </summary>
    public sealed record CalibrateInput(bool PickKeyboard = false) : StartDecision;

    /// <summary>
    /// Smoke test aplikacji (AD-13): prawdziwy BrowserHost i driver do <c>hello</c>, bez shella i Orchestratora,
    /// zakończony wpisem <c>smokeReport</c> i kodem wyjścia.
    /// </summary>
    public sealed record Smoke(string AppId) : StartDecision;

    /// <summary>
    /// The supervisor (AD-2): a parent with no instance mutex, config or WebView2; starts a child from its own
    /// version folder and passes on its exit code.
    /// </summary>
    public sealed record Supervise(string? RollbackTo = null) : StartDecision;

    /// <summary>
    /// <c>--apply-version &lt;path&gt;</c> (ticket 11.11): leave the request for the running child and wait for it. No instance mutex: the child holds it.
    /// </summary>
    public sealed record ApplyVersion(string Path) : StartDecision;

    /// <summary>
    /// <c>--version</c> (ticket 11.10): print the version and exit with <see cref="ExitCode.Ok"/>. App runs it before
    /// <c>install.json</c>, the log and the mutex (see <see cref="IsVersionRequest"/>); this arm keeps the mode from
    /// falling through to <see cref="Run"/>.
    /// </summary>
    public sealed record ReportVersion : StartDecision;

    /// <summary>
    /// <c>--check-config [&lt;folder&gt;]</c> (backlog-34): read the config files, print the errors and exit. App runs it before <c>install.json</c>
    /// of the regular start, the log and the mutex (see <see cref="TryGetCheckConfig"/>); this arm keeps the mode from falling through to <see cref="Run"/>.
    /// </summary>
    public sealed record CheckConfig(string? Directory) : StartDecision;

    /// <summary>Zakończenie procesu z wpisem logu <paramref name="Msg"/> i kodem <paramref name="Code"/>.</summary>
    public sealed record Exit(
        ExitCode Code,
        LogLevel Level,
        string Msg,
        IReadOnlyDictionary<string, object?> Data) : StartDecision;

    /// <summary>
    /// Rozstrzyga start bez I/O: <paramref name="tryAcquireInstance"/> (mutex w App) jest wołane wyłącznie po
    /// poprawnym parse, więc złe argumenty nie blokują się na działającej instancji. Never called for
    /// <see cref="CliMode.Supervise"/> (AD-2: the supervisor holds no mutex, so that its child can take it), <see cref="CliMode.ApplyVersion"/> (the running child holds it),
    /// <see cref="CliMode.Version"/> and <see cref="CliMode.CheckConfig"/> (both are read-only queries that work beside a running instance).
    /// </summary>
    public static StartDecision Decide(IReadOnlyList<string> args, Func<bool> tryAcquireInstance)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(tryAcquireInstance);

        var parsed = CliArgs.Parse(args);
        if (parsed is CliParseResult.Invalid invalid)
        {
            return new Exit(
                ExitCode.InvalidArguments,
                LogLevel.Error,
                "invalidArguments",
                new Dictionary<string, object?> { ["reason"] = invalid.Reason });
        }

        var mode = ((CliParseResult.Parsed)parsed).Mode;
        if (mode is CliMode.Supervise supervise)
        {
            return new Supervise(supervise.RollbackTo);
        }

        if (mode is CliMode.ApplyVersion applyVersion)
        {
            return new ApplyVersion(applyVersion.Path);
        }

        if (mode is CliMode.Version)
        {
            return new ReportVersion();
        }

        if (mode is CliMode.CheckConfig checkConfig)
        {
            return new CheckConfig(checkConfig.Directory);
        }

        if (!tryAcquireInstance())
        {
            return new Exit(
                ExitCode.AlreadyRunning,
                LogLevel.Warn,
                "instanceRejected",
                new Dictionary<string, object?> { ["mode"] = mode.LogName });
        }

        // Jawne ramię każdego trybu: nowy tryb bez ramienia nie może po cichu otworzyć shella.
        return mode switch
        {
            CliMode.Run => new Run(),
            CliMode.CalibrateInput calibrate => new CalibrateInput(calibrate.PickKeyboard),
            CliMode.Smoke smoke => new Smoke(smoke.AppId),
            _ => throw new InvalidOperationException($"Tryb {mode.LogName} nie ma decyzji startu."),
        };
    }

    /// <summary>
    /// True only for a valid <c>--check-config [&lt;folder&gt;]</c> argument list; <paramref name="directory"/> is then the folder, or null for the form
    /// without one. App checks it in <c>Start</c> right after <c>--version</c>, before it reads <c>install.json</c>, so the check has no side effect
    /// (no log entry, no mutex, no window) and runs while MediaStation runs. A wrong shape returns false and ends in <see cref="Exit"/> from <see cref="Decide"/>.
    /// </summary>
    public static bool TryGetCheckConfig(IReadOnlyList<string> args, out string? directory)
    {
        ArgumentNullException.ThrowIfNull(args);

        if (CliArgs.Parse(args) is CliParseResult.Parsed { Mode: CliMode.CheckConfig check })
        {
            directory = check.Directory;
            return true;
        }

        directory = null;
        return false;
    }

    /// <summary>
    /// True only for the exact argument list <c>["--version"]</c>. App checks it first in <c>Start</c>, before it reads
    /// <c>install.json</c>, so the version query has no side effect (no log entry, no mutex, no window).
    /// </summary>
    public static bool IsVersionRequest(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);

        return CliArgs.Parse(args) is CliParseResult.Parsed { Mode: CliMode.Version };
    }

    /// <summary>
    /// True only for the main mode (<see cref="CliMode.Run"/>: no arguments, the supervised child and a start without a supervisor).
    /// App then calls <c>DisableProcessWindowsGhosting</c> once, before the first window of the process (AD-8, AD-15; DW-31): a shell that does
    /// not answer for about 5 s then gets no <c>dwm</c> ghost window on top of it, so the low-level keyboard hook still sees Home. The other
    /// modes (supervise, calibrate, smoke, apply-version, version, check-config) and invalid arguments never open the shell, so they leave the API alone.
    /// </summary>
    public static bool DisablesWindowGhosting(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);

        return CliArgs.Parse(args) is CliParseResult.Parsed { Mode: CliMode.Run };
    }

    /// <summary>
    /// Kod zakończenia trybu <c>--calibrate-input</c> po odczycie configu (AD-11): tryb nie ma ekranu błędu, więc
    /// każde naruszenie walidacji kończy proces kodem <see cref="ExitCode.ConfigInvalid"/> bez logowania kodów,
    /// a poprawny config daje <see cref="ExitCode.Ok"/>. Decyzja w Core (AD-3), App tylko ją wykonuje.
    /// </summary>
    public static ExitCode CalibrationExit(ConfigResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        return result.Config is null ? ExitCode.ConfigInvalid : ExitCode.Ok;
    }
}
