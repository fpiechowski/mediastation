using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace MediaStation.Core.Contracts;

/// <summary>
/// Rejestr typów komunikatów przesyłanych w kopercie <c>{ v, type, payload }</c> (AD-16).
/// <c>type</c> to camelCase nazwy rekordu. Kolejne epiki dopisują tu swoje Intents, Commands i Events.
/// </summary>
public static class MessageTypes
{
    /// <summary>Wszystkie konkretne rekordy komunikatów.</summary>
    public static IReadOnlyList<Type> All { get; } =
    [
        typeof(Action),
        typeof(LaunchApp),
        typeof(CloseApp),
        typeof(RestartApp),
        typeof(InstallUpdate),
        typeof(ConfigRecovery),
        typeof(ChangeSetting),
        typeof(OpenTextField),
        typeof(CommitText),
        typeof(CancelText),
        typeof(TextTyped),
        typeof(RequestPrograms),
        typeof(ViewChanged),
        typeof(StartLearning),
        typeof(DecideLearning),
        typeof(SetInputMap),
        typeof(RawButtonObserved),
        typeof(RefreshHosts),
        typeof(OpenMoonlight),
        typeof(OpenLink),
        typeof(LaunchGame),
        typeof(EndGame),
        typeof(DisconnectGame),
        typeof(FindMoonlightProgram),
        typeof(InspectMoonlightProgram),
        typeof(UseMoonlightProgram),
        typeof(MoonlightProgramRead),
        typeof(MoonlightProgramInspected),
        typeof(ReadPrograms),
        typeof(ProgramsRead),
        typeof(SetInputRouting),
        typeof(SetManagedWindows),
        typeof(SendKey),
        typeof(SetAppRegistry),
        typeof(StartApp),
        typeof(StopApp),
        typeof(QuitGame),
        typeof(ProbeExisting),
        typeof(RenewSession),
        typeof(SendPageAction),
        typeof(SendPageBack),
        typeof(NavigateBack),
        typeof(SendPagePause),
        typeof(SendPagePrepareClose),
        typeof(SendPageOsk),
        typeof(ShowOsk),
        typeof(HideOsk),
        typeof(SetOskTarget),
        typeof(SendOskAction),
        typeof(FocusOskDone),
        typeof(SetLanguage),
        typeof(ReadAutostart),
        typeof(SetAutostart),
        typeof(CheckAvailability),
        typeof(ReadMoonlightStore),
        typeof(AskMoonlightComputers),
        typeof(ReadMoonlightGames),
        typeof(ActivateWindow),
        typeof(MinimizeWindow),
        typeof(ShowShell),
        typeof(ReportForeground),
        typeof(MuteProcessTree),
        typeof(UnmuteProcessTree),
        typeof(ForgetProcessTree),
        typeof(ClearStaleAudioMutes),
        typeof(ApplyUpdate),
        typeof(CheckForUpdate),
        typeof(DownloadUpdate),
        typeof(ApplyPreferenceChange),
        typeof(RepairConfig),
        typeof(RequestRestart),
        typeof(ScheduleTimer),
        typeof(CancelTimer),
        typeof(CommandCompleted),
        typeof(CommandFailed),
        typeof(OrchestratorStarted),
        typeof(SystemResumed),
        typeof(ApplyVersionRequested),
        typeof(UpdateAvailable),
        typeof(UpdateStaged),
        typeof(ReadinessReported),
        typeof(PreferencesChanged),
        typeof(AutostartRead),
        typeof(ClockFormatChanged),
        typeof(AvailabilityRead),
        typeof(MoonlightStoreRead),
        typeof(MoonlightComputerRead),
        typeof(MoonlightGamesRead),
        typeof(DisplayStateChanged),
        typeof(AppWindowAttached),
        typeof(ProcessExited),
        typeof(StreamWindowLost),
        typeof(GameQuitEnded),
        typeof(QuitWindowShown),
        typeof(CdpLost),
        typeof(PageVersionRejected),
        typeof(PageBackAnswered),
        typeof(PagePauseAnswered),
        typeof(PagePauseDropped),
        typeof(PageCloseReady),
        typeof(PagePrepareCloseDropped),
        typeof(PageSessionReady),
        typeof(PageHelloAccepted),
        typeof(PagePlaybackReported),
        typeof(PageTextFocusReported),
        typeof(PageScreenReported),
        typeof(PageMediaReported),
        typeof(BrowserVersionConfirmed),
        typeof(PageActionAnswered),
        typeof(TimerElapsed),
        typeof(ForegroundChanged),
        typeof(OskCloseRequested),
    ];

    private static readonly Dictionary<string, Type> ByName = BuildIndex(All);

    private static readonly Dictionary<Type, string> NamesByType = Invert(ByName);

    /// <summary>Nazwa <c>type</c> w kopercie dla zarejestrowanego rekordu.</summary>
    /// <exception cref="ArgumentException">Typ nie jest w rejestrze.</exception>
    public static string NameOf(Type type) =>
        NamesByType.TryGetValue(type, out var name)
            ? name
            : throw new ArgumentException($"Typ {type.FullName} nie jest zarejestrowany w {nameof(MessageTypes)}.", nameof(type));

    /// <summary>Rekord dla nazwy <c>type</c> z koperty.</summary>
    public static bool TryGet(string name, out Type type) => ByName.TryGetValue(name, out type!);

    internal static Dictionary<string, Type> BuildIndex(IEnumerable<Type> types)
    {
        ArgumentNullException.ThrowIfNull(types);

        var index = new Dictionary<string, Type>(StringComparer.Ordinal);
        var textFieldNames = Envelope.TextFieldTypes.Select(type => JsonNamingPolicy.CamelCase.ConvertName(type.Name)).ToHashSet(StringComparer.Ordinal);
        foreach (var type in types)
        {
            var name = JsonNamingPolicy.CamelCase.ConvertName(type.Name);
            if (name is Envelope.SnapshotType or Envelope.ReadyType or Envelope.SettingsType or Envelope.SettingResultType or Envelope.ProgramsType or Envelope.MoonlightType or Envelope.GameResultType or Envelope.LearningType || textFieldNames.Contains(name))
            {
                throw new InvalidOperationException(
                    $"Nazwa '{name}' jest zarezerwowana dla koperty mostu i nie może być w {nameof(MessageTypes)}.");
            }

            // Add rzuca przy duplikacie: dwie takie same nazwy w kopercie to błąd rejestru.
            index.Add(name, type);
        }

        return index;
    }

    private static Dictionary<Type, string> Invert(Dictionary<string, Type> byName)
    {
        var inverted = new Dictionary<Type, string>();
        foreach (var (name, type) in byName)
        {
            inverted.Add(type, name);
        }

        return inverted;
    }
}
