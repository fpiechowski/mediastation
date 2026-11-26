namespace MediaStation.Core.Cli;

/// <summary>
/// Kody wyjścia procesu <c>MediaStation.exe</c>: jeden słownik dla autora, smoke i przyszłego <c>--supervise</c>.
/// </summary>
/// <remarks>
/// Epiki dopisują kody swoich trybów (11.8 dopisało do smoke <c>CdpUnavailable</c>, <c>PortInUse</c> i <c>ProfileInUse</c>).
/// <c>1</c> zostaje na ogólną awarię, więc odrzucenie da się odróżnić od crasha; .NET przy nieobsłużonym wyjątku
/// zwraca <c>0xE0434352</c>, a nie 1. Wartość <c>4</c> należała do usuniętego kodu trybu bez implementacji i nie wraca,
/// żeby stary zapis nie zmienił znaczenia.
/// </remarks>
public enum ExitCode
{
    Ok = 0,

    /// <summary>Argumenty CLI niezgodne z <see cref="CliArgs"/>; proces kończy się przed configiem i mutexem.</summary>
    InvalidArguments = 2,

    /// <summary>Inna instancja MediaStation trzyma mutex; nowy proces nie otwiera okna.</summary>
    AlreadyRunning = 3,

    /// <summary>WebView2 albo pliki shella nie wystartowały; proces kończy się po komunikacie błędu.</summary>
    ShellStartFailed = 5,

    /// <summary>
    /// Config nie przeszedł walidacji w trybie bez ekranu błędu (<c>--calibrate-input</c>, <c>--smoke</c>); proces
    /// kończy się po wpisach <c>configError</c>, bez dalszej pracy trybu.
    /// </summary>
    ConfigInvalid = 6,

    /// <summary>
    /// InputHub trybu kalibracji nie wystartował albo nie domknął trybu w ograniczonym czasie; całą pracą tego
    /// trybu jest wejście, więc brak huba jest porażką, a nie degradacją jak w trybie głównym.
    /// </summary>
    InputHubFailed = 7,

    /// <summary>
    /// Przebieg <c>--smoke</c> nie przeszedł; powód jest we wpisie <c>smokeReport</c>, także gdy to tylko porażka
    /// zamknięcia przeglądarki po <c>hello</c>.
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
    /// <c>install.ps1</c>, which rewrites it.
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
}
