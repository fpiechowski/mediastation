using System;
using System.Collections.Generic;
using MediaStation.Core.Config;

namespace MediaStation.Core.Cli;

/// <summary>Tryb pracy wybrany z argumentów CLI; <see cref="LogName"/> trafia do wpisów logu.</summary>
public abstract record CliMode
{
    private CliMode()
    {
    }

    /// <summary>Nazwa trybu w logu: <c>run</c>, <c>smoke</c>, <c>calibrateInput</c>, <c>supervise</c> albo <c>version</c>.</summary>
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

    /// <summary>Kalibracja wejścia (AD-8, AD-13): tylko-log surowych kodów urządzenia <c>remote</c>, bez mapowania.</summary>
    public sealed record CalibrateInput : CliMode
    {
        public override string LogName => "calibrateInput";
    }

    /// <summary>
    /// The minimal parent process (AD-2): starts a child from the same exe, waits for it and passes on its exit code.
    /// It holds no instance mutex, reads no config and loads no WebView2.
    /// </summary>
    public sealed record Supervise : CliMode
    {
        public override string LogName => "supervise";
    }

    /// <summary>
    /// Print the version of the exe on stdout and exit with <see cref="ExitCode.Ok"/> (ticket 11.10): the Updater and the
    /// release check read it. It holds no instance mutex, reads no <c>install.json</c>, writes no log entry and opens no window.
    /// </summary>
    public sealed record Version : CliMode
    {
        public override string LogName => "version";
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
/// Czysty parser argumentów CLI (AD-3: bez I/O). Rozpoznaje dokładnie pięć kształtów, z rozróżnianiem wielkości liter:
/// brak argumentów → <see cref="CliMode.Run"/>; <c>--calibrate-input</c> → <see cref="CliMode.CalibrateInput"/>;
/// <c>--smoke &lt;appId&gt;</c> → <see cref="CliMode.Smoke"/>; <c>--supervise</c> → <see cref="CliMode.Supervise"/>; <c>--version</c> → <see cref="CliMode.Version"/>. Każdy inny kształt to <see cref="CliParseResult.Invalid"/>
/// z polskim powodem. <c>appId</c> musi spełniać <see cref="AppIdRule"/>, tak jak <c>id</c> w <c>apps.json</c>, więc
/// <c>--smoke " "</c> nie jest trybem; to, czy taka aplikacja jest w <c>apps.json</c>, sprawdza dopiero tryb Smoke.
/// </summary>
public static class CliArgs
{
    public const string SmokeFlag = "--smoke";

    public const string CalibrateInputFlag = "--calibrate-input";

    public const string SuperviseFlag = "--supervise";

    public const string VersionFlag = "--version";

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
            return args.Count == 1
                ? new CliParseResult.Parsed(new CliMode.CalibrateInput())
                : new CliParseResult.Invalid(ExtraArgumentReason(args, 1));
        }

        if (args[0] == SuperviseFlag)
        {
            return args.Count == 1
                ? new CliParseResult.Parsed(new CliMode.Supervise())
                : new CliParseResult.Invalid(ExtraArgumentReason(args, 1));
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
            if (appId is SmokeFlag or CalibrateInputFlag or SuperviseFlag or VersionFlag)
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

        return new CliParseResult.Invalid(UnknownArgumentReason(args[0]));
    }

    private static string ExtraArgumentReason(IReadOnlyList<string> args, int index) =>
        args[index] is SmokeFlag or CalibrateInputFlag or SuperviseFlag or VersionFlag
            ? DuplicateModeReason
            : $"nadmiarowy argument: {args[index]}";

    private static string UnknownArgumentReason(string arg) => $"nieznany argument: {arg}";
}
