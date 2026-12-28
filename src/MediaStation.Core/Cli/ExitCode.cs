namespace MediaStation.Core.Cli;

/// <summary>
/// The exit codes of the <c>MediaStation.exe</c> process: one dictionary for the author modes, <c>--smoke</c>, <c>--check-config</c>, <c>--supervise</c>
/// and <c>--apply-version</c>.
/// </summary>
/// <remarks>
/// Each epic adds the codes of its modes: 11.8 added <c>CdpUnavailable</c>, <c>PortInUse</c> and <c>ProfileInUse</c>
/// to <c>--smoke</c>, and the deploy epic added the codes 9 to 16 for the supervisor, the shell, <c>--smoke</c> and the version switch;
/// backlog-4 added 17 and 18 for <c>--calibrate-input --pick-keyboard</c>.
/// <c>1</c> stays free for a general failure, so a deliberate rejection can be told from a crash: .NET returns <c>0xE0434352</c>
/// for an unhandled exception, not 1. The value <c>4</c> belonged to a code of a mode that was never implemented and was removed;
/// it is not used again, so that an old record does not change its meaning.
/// </remarks>
public enum ExitCode
{
    Ok = 0,

    /// <summary>The CLI arguments do not match <see cref="CliArgs"/>; the process ends before the config and the mutex.</summary>
    InvalidArguments = 2,

    /// <summary>Another MediaStation instance holds the mutex; the new process does not open a window.</summary>
    AlreadyRunning = 3,

    /// <summary>
    /// WebView2 or the shell files did not start. Without a supervisor the process ends after an error dialog; under <c>--supervise</c>
    /// there is no dialog (see <c>ShellStartFailure</c>) and the supervisor restarts the process, because the code is not an intended one.
    /// </summary>
    ShellStartFailed = 5,

    /// <summary>
    /// The config did not pass validation in a mode without an error screen (<c>--calibrate-input</c>, <c>--smoke</c>); the process
    /// ends after the <c>configError</c> entries, with no further work of the mode. A missing file is an error only for <c>--calibrate-input</c>:
    /// <c>--smoke</c> takes its built-in value (AD-24). <c>--check-config</c> also returns it, for an unreadable or invalid file of the checked
    /// folder and for a named folder that does not exist; it writes no <c>configError</c> entries, one stdout line per error instead.
    /// </summary>
    ConfigInvalid = 6,

    /// <summary>
    /// The InputHub of the calibration mode did not start, or did not end the mode in a limited time; the whole work of this
    /// mode is the input, so a missing hub is a failure, not a degradation as in the main mode.
    /// </summary>
    InputHubFailed = 7,

    /// <summary>
    /// A <c>--smoke</c> run did not pass; the reason is in the <c>smokeReport</c> entry, also when it is only a failure to close
    /// the browser after <c>hello</c>.
    /// </summary>
    SmokeFailed = 8,

    /// <summary>
    /// Reserved. Until 11.2 the supervisor (<c>--supervise</c>) returned it when it could not start its child process
    /// (no file, access denied). Since 11.2 a failed start is logged (<c>superviseChildStartFailed</c>) and retried with a
    /// backoff, so a run never returns it; the value keeps its meaning so that an old record is not misread.
    /// </summary>
    SuperviseChildStartFailed = 9,

    /// <summary>
    /// <c>..\install.json</c> exists but is unreadable or invalid (AD-17). The process writes no log entry at all (it has no
    /// data root to write it to) and the supervisor does not restart it: a restart cannot repair the file. The repair is
    /// <c>install.ps1</c>, which rewrites it. <c>--check-config</c> without a folder returns it too, with one stdout line, when it cannot
    /// resolve the data root; <c>--check-config &lt;folder&gt;</c> does not read <c>install.json</c>.
    /// </summary>
    InstallInvalid = 10,

    /// <summary>
    /// The shell's WebView2 failed while the app was running and a <c>Reload</c> did not bring it back (or the WebView2 browser
    /// process itself died, or the shell document failed to load after it had loaded once). The process logs <c>shellFailed</c>
    /// and exits, with no dialog; the supervisor (<c>--supervise</c>) restarts it, because the code is not an intended one.
    /// </summary>
    ShellProcessFailed = 11,

    /// <summary>
    /// <c>--smoke</c> only: the browser started but its CDP endpoint did not answer (plan C trigger, AD-1); the source is the
    /// <see cref="Contracts.ErrorCode.CdpUnavailable"/> of the failed start command. The supervised child never returns it, so the supervisor
    /// would restart it, as for any code that is not an intended one.
    /// </summary>
    CdpUnavailable = 12,

    /// <summary>
    /// <c>--smoke</c> only: the <c>cdpPort</c> of the tile was already in use before the browser started; the source is the
    /// <see cref="Contracts.ErrorCode.PortInUse"/> of the failed start command. The supervisor would restart it (see <see cref="CdpUnavailable"/>).
    /// </summary>
    PortInUse = 13,

    /// <summary>
    /// <c>--smoke</c> only: another browser already ran on the profile of the tile; the source is the
    /// <see cref="Contracts.ErrorCode.ProfileInUse"/> of the failed start command. The supervisor would restart it (see <see cref="CdpUnavailable"/>).
    /// </summary>
    ProfileInUse = 14,

    /// <summary>
    /// The supervised child ended on purpose to apply another version (ticket 11.11, AD-17): the request (the name of the version) is in
    /// <c>staging\handoff-&lt;supervisorPid&gt;.json</c>. The supervisor does the handoff and ends with <see cref="Ok"/>; when the handoff
    /// fails it restarts the same version like after any failure.
    /// </summary>
    ApplyVersion = 15,

    /// <summary>
    /// <c>--apply-version</c> only: the target was rejected or no running child took the request in time. The supervised child never
    /// returns it.
    /// </summary>
    ApplyVersionFailed = 16,

    /// <summary>
    /// <c>--calibrate-input --pick-keyboard</c> only: no HID Consumer button of the remote came before the mode ended (60 s, or a physical Esc).
    /// <c>input.json</c> is unchanged and the reason is in the <c>calibrationPickFailed</c> entry. The mode never runs under the supervisor.
    /// </summary>
    CalibrationNoPress = 17,

    /// <summary>
    /// <c>--calibrate-input --pick-keyboard</c> only: the pressed button could not be saved. <c>KeyboardButtonMapping.Apply</c> refused it
    /// (no <c>remote</c> device of that signature, a key that already holds another Action, a result that fails the schema) or the read or the write of
    /// <c>input.json</c> failed. <c>input.json</c> is unchanged and the reason is in the <c>calibrationPickFailed</c> entry.
    /// </summary>
    CalibrationSaveFailed = 18,

    /// <summary>
    /// The supervised child ended on purpose after a choice on the config error screen (AD-24, ticket 4.4). Outside a probation the supervisor starts
    /// it again at once and counts no failed start. Without a supervisor the code only ends the process.
    /// </summary>
    RestartRequested = 19,

    /// <summary>
    /// <c>--register --check</c> only (AD-32): the scheduled task runs a newer version than this exe. Nothing changed. The installer stops.
    /// </summary>
    NewerInstalled = 20,

    /// <summary>
    /// <c>--shutdown</c> only (AD-32): a MediaStation process of the install folder still runs after the kill; the log entry names it.
    /// </summary>
    ShutdownFailed = 21,

    /// <summary>
    /// <c>--register</c> only (AD-32): a step failed. The scheduled task is as it was before, because the task is the last step.
    /// </summary>
    RegisterFailed = 22,
}
