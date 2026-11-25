namespace MediaStation.Core.Cli;

/// <summary>
/// Kody wyjścia procesu <c>MediaStation.exe</c>: jeden słownik dla autora, smoke i przyszłego <c>--supervise</c>.
/// </summary>
/// <remarks>
/// Epiki dopisują kody swoich trybów (epic-deploy-resilience dokłada do smoke <c>CdpUnavailable</c>, <c>PortInUse</c> i <c>ProfileInUse</c>).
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
    /// The supervisor (<c>--supervise</c>) could not start its child process (no file, access denied); the exception
    /// is in the <c>superviseChildStartFailed</c> entry. Restart with backoff is a separate entry of the epic.
    /// </summary>
    SuperviseChildStartFailed = 9,
}
