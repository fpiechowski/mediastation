using System;
using System.Collections.Generic;
using System.Linq;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.App.Platform.Audio;

/// <summary>Wynik jednego skanu sesji audio.</summary>
/// <param name="Unavailable">Usługa audio nie odpowiedziała (enumeracja rzuciła); reguła zostaje bez zmian.</param>
/// <param name="Unresolved">Jest sesja, której PID nie ma jeszcze w migawce procesów, więc nie wiadomo, do czyjego drzewa należy.</param>
/// <param name="SessionsPerRoot">Liczba sesji w drzewie każdego korzenia reguły.</param>
internal sealed record SweepResult(bool Unavailable, bool Unresolved, IReadOnlyDictionary<int, int> SessionsPerRoot);

/// <summary>
/// Silnik AudioRoutera (AD-15) bez wątków i bez COM: trzyma <see cref="AudioRule"/>, przypisuje sesje do drzew po
/// łańcuchu PID i trzyma ich wyciszenie zgodne z regułą w obie strony: przy każdym skanie czyta rzeczywisty stan
/// (<c>ISimpleAudioVolume</c> z zapasem w <c>IChannelAudioVolume</c>: wyciszona = wszystkie kanały 0) i poprawia
/// różnicę, także gdy ktoś zmienił sesję w mikserze. Koniec reguły odcisza każdą sesję przypisaną do drzewa.
/// Wołany wyłącznie z wątku AudioRoutera; nie rzuca.
/// </summary>
internal sealed class AudioRouterEngine : IDisposable
{
    /// <summary>Źródło wpisów logu AudioRoutera.</summary>
    public const string Src = "audio";

    /// <summary><c>AUDCLNT_E_DEVICE_INVALIDATED</c>: the session's audio device was removed, disabled or reset.</summary>
    internal const int DeviceInvalidatedHResult = unchecked((int)0x88890004);

    private readonly Func<IAudioSessionBackend> _backendFactory;
    private readonly Func<IReadOnlyList<KeyValuePair<int, int>>> _processSnapshot;
    private readonly ILog _log;
    private readonly AudioMuteJournal? _journal;
    private readonly IProcessIdentitySource? _identities;
    private readonly AudioRule _rule = new();
    private readonly Dictionary<string, Assigned> _assigned = new(StringComparer.Ordinal);
    private readonly Dictionary<int, int> _absentMuted = [];
    private readonly HashSet<(string Key, string Msg)> _reported = [];
    private readonly HashSet<string> _invalidated = new(StringComparer.Ordinal);
    private IAudioSessionBackend? _backend;
    private bool _unavailableLogged;
    private bool _dropBackendAfterSweep;

    /// <param name="journal">The journal of the processes this engine muted (AD-5); <c>null</c> means none, so no file and no cleanup.</param>
    /// <param name="identities">Who a pid is now, for the cleanup of the journal of an earlier instance; needed with <paramref name="journal"/>.</param>
    public AudioRouterEngine(
        Func<IAudioSessionBackend> backendFactory,
        Func<IReadOnlyList<KeyValuePair<int, int>>> processSnapshot,
        ILog log,
        AudioMuteJournal? journal = null,
        IProcessIdentitySource? identities = null)
    {
        ArgumentNullException.ThrowIfNull(backendFactory);
        ArgumentNullException.ThrowIfNull(processSnapshot);
        ArgumentNullException.ThrowIfNull(log);

        _backendFactory = backendFactory;
        _processSnapshot = processSnapshot;
        _log = log;
        _journal = journal;
        _identities = identities;
    }

    /// <summary>Czy istnieje jakakolwiek reguła (także „odcisz”).</summary>
    public bool AnyRule => _rule.Roots.Count > 0;

    /// <summary>Czy silnik trzyma sesje przypisane do drzew (do odciszenia po końcu reguły, także gdy odciszenie nie powiodło się).</summary>
    public bool HasAssignedSessions => _assigned.Count > 0;

    /// <summary>Czy port ma planować okresowy skan: istnieje reguła albo przypisana sesja.</summary>
    public bool NeedsSweeping => AnyRule || HasAssignedSessions;

    /// <summary>Czy ostatni skan zostawił sesję bez przypisania (PID jeszcze nieznany w migawce procesów).</summary>
    public bool LastSweepUnresolved { get; private set; }

    /// <summary>
    /// Zapisuje regułę drzewa i od razu ją stosuje. Zwraca <c>null</c> dla sukcesu albo
    /// <see cref="ErrorCode.AudioUnavailable"/>; reguła zostaje zapisana także wtedy, więc kolejny skan ją zastosuje.
    /// </summary>
    public ErrorCode? Execute(AudioCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        int rootPid;
        bool muted;
        switch (command)
        {
            case MuteProcessTree mute:
                (rootPid, muted) = (mute.RootPid, true);
                break;
            case UnmuteProcessTree unmute:
                (rootPid, muted) = (unmute.RootPid, false);
                break;
            case ForgetProcessTree forget:
                return Forget(forget);
            case ClearStaleAudioMutes:
                return ClearStaleMutes();
            default:
                return ErrorCode.Unexpected;
        }

        if (rootPid <= 0)
        {
            _log.Warn(Src, "audioRuleIgnored", new Dictionary<string, object?>
            {
                ["cmdId"] = command.CmdId,
                ["rootPid"] = rootPid,
            });
            return null;
        }

        _rule.Set(rootPid, muted);
        var result = Sweep();
        if (result.Unavailable)
        {
            return ErrorCode.AudioUnavailable;
        }

        _log.Info(Src, "audioRuleApplied", new Dictionary<string, object?>
        {
            ["rootPid"] = rootPid,
            ["muted"] = muted,
            ["sessions"] = result.SessionsPerRoot.GetValueOrDefault(rootPid),
        });
        return null;
    }

    /// <summary>
    /// Usuwa regułę korzenia po końcu procesu: kolejny skan odciszy sesje przypisane do drzewa, a nowy proces z tym
    /// samym PID nie dostanie wyciszenia. Brak reguły nie jest błędem.
    /// </summary>
    private ErrorCode? Forget(ForgetProcessTree command)
    {
        if (command.RootPid <= 0)
        {
            _log.Warn(Src, "audioRuleIgnored", new Dictionary<string, object?>
            {
                ["cmdId"] = command.CmdId,
                ["rootPid"] = command.RootPid,
            });
            return null;
        }

        _rule.Remove(command.RootPid);
        var result = Sweep();
        if (result.Unavailable)
        {
            return ErrorCode.AudioUnavailable;
        }

        _log.Info(Src, "audioRuleForgotten", new Dictionary<string, object?>
        {
            ["rootPid"] = command.RootPid,
        });
        return null;
    }

    /// <summary>
    /// Skan sesji wszystkich aktywnych urządzeń: sesje drzew z regułą wracają do stanu z reguły (także po zmianie
    /// w mikserze), a sesje drzew, których reguła się skończyła, są odciszane. Nie rzuca.
    /// </summary>
    public SweepResult Sweep()
    {
        var result = SweepCore();
        LastSweepUnresolved = result.Unresolved;
        if (!result.Unavailable)
        {
            // The journal writes only when the set of muted processes changed; a scan without a change writes nothing.
            ForgetAbsentPidsWithoutMuteRule();
            _journal?.Update(MutedPids());
        }

        return result;
    }

    /// <summary>
    /// Drops the pids of <c>_absentMuted</c> whose root no longer has a mute rule (the rule unmuted or ended), so <see cref="MutedPids"/> and the journal no longer
    /// hold them. Changes state; call it before <see cref="MutedPids"/> where the journal is updated after a scan.
    /// </summary>
    private void ForgetAbsentPidsWithoutMuteRule()
    {
        foreach (var (pid, root) in _absentMuted.ToArray())
        {
            if (_rule.IsMuted(root) != true)
            {
                _absentMuted.Remove(pid);
            }
        }
    }

    /// <summary>
    /// Pids whose mute this engine holds (AD-5): those with a session assigned to a rule that mutes, and those it muted whose session went away from the
    /// mixer (DW-321). A process can live on after its session is gone, and Windows may remember the mute, so the entry stays until the rule unmutes or ends.
    /// Read only: it changes nothing; <see cref="ForgetAbsentPidsWithoutMuteRule"/> does the removal.
    /// </summary>
    private HashSet<int> MutedPids()
    {
        return _assigned.Values.Where(entry => entry.Value && entry.Pid > 0).Select(entry => entry.Pid).Concat(_absentMuted.Keys).ToHashSet();
    }

    private SweepResult SweepCore()
    {
        IReadOnlyList<IAudioSession> sessions;
        try
        {
            _backend ??= _backendFactory();
            sessions = _backend.Enumerate();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Backend trzyma uchwyty COM usługi, która mogła paść: następna próba tworzy go od nowa.
            DropBackend();
            if (!_unavailableLogged)
            {
                _unavailableLogged = true;
                _log.Warn(Src, "audioUnavailable", error: ex);
            }

            return new SweepResult(true, false, new Dictionary<int, int>());
        }

        _unavailableLogged = false;
        _dropBackendAfterSweep = false;
        try
        {
            return Apply(sessions);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "audioSweepFailed", ex);
            return new SweepResult(false, false, new Dictionary<int, int>());
        }
        finally
        {
            foreach (var session in sessions)
            {
                ReleaseHandle(session);
            }

            if (_dropBackendAfterSweep)
            {
                DropBackend();
            }
        }
    }

    /// <summary>Koniec wszystkich reguł (wyjście z aplikacji nie zostawia przeglądarki bez dźwięku): odciszenie przypisanych sesji i zwolnienie backendu.</summary>
    public void Dispose()
    {
        UnmuteAll();
        DropBackend();
    }

    /// <summary>
    /// Ends every rule and unmutes the assigned sessions, without releasing the backend: the last chance before the process dies (AD-5) and the first half
    /// of <see cref="Dispose"/>. Returns <c>true</c> when no assigned session is left, <c>false</c> when the audio service did not answer or a session
    /// could not be unmuted. Does not throw.
    /// </summary>
    public bool UnmuteAll()
    {
        // Also a rule without a session yet goes: a session that appears in the last moments must not be muted again.
        foreach (var root in _rule.Roots.ToArray())
        {
            _rule.Remove(root);
        }

        if (_assigned.Count == 0)
        {
            // No session to unmute, but a pid held after its session went away leaves the journal with the rules.
            if (_absentMuted.Count > 0)
            {
                _absentMuted.Clear();
                _journal?.Update(MutedPids());
            }

            return true;
        }

        var result = Sweep();
        return !result.Unavailable && _assigned.Count == 0;
    }

    /// <summary>
    /// The cleanup of the mutes an earlier instance left in the journal (AD-5), once per process and after the adoption window, when the trees with a rule
    /// are known. A live process outside every rule tree gets its sessions unmuted; one inside a tree with a rule stays (the rule holds its mute); one that is gone,
    /// or whose pid another process has taken, is reported and not repaired. Sessions of processes outside the journal are not touched: they belong to the user.
    /// </summary>
    private ErrorCode? ClearStaleMutes()
    {
        if (_journal is null || _identities is null)
        {
            return null;
        }

        // The service is asked before the journal is taken, so a failed enumeration leaves the entries in the file for the next instance.
        IReadOnlyList<IAudioSession> sessions;
        try
        {
            _backend ??= _backendFactory();
            sessions = _backend.Enumerate();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            DropBackend();
            _log.Warn(Src, "audioUnavailable", error: ex);
            return ErrorCode.AudioUnavailable;
        }

        var entries = _journal.TakeStale();
        int cleared = 0, kept = 0, unrecoverable = 0;
        try
        {
            var parents = ReadParents();
            foreach (var entry in entries)
            {
                try
                {
                    var identity = _identities.TryGet(entry.Pid);
                    if (identity is null || identity.StartTime != entry.StartTime)
                    {
                        unrecoverable++;
                        _log.Warn(Src, "audioStaleMuteUnrecoverable", new Dictionary<string, object?> { ["exe"] = entry.Exe });
                        continue;
                    }

                    if (_rule.Governing(entry.Pid, parents) is { } root)
                    {
                        kept++;
                        _log.Info(Src, "audioStaleMuteKeptByRule", new Dictionary<string, object?>
                        {
                            ["pid"] = entry.Pid,
                            ["rootPid"] = root,
                        });
                        continue;
                    }

                    var unmuted = 0;
                    foreach (var session in sessions.Where(candidate => candidate.Pid == entry.Pid))
                    {
                        if (TryUnmute(session, remembered: null))
                        {
                            unmuted++;
                        }
                    }

                    cleared++;
                    _log.Info(Src, "audioStaleMuteCleared", new Dictionary<string, object?>
                    {
                        ["pid"] = entry.Pid,
                        ["sessions"] = unmuted,
                    });
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    // A session that went away between the enumeration and the call (a lost device): this entry cannot be repaired now, and the others still get their turn.
                    unrecoverable++;
                    _log.Warn(Src, "audioStaleMuteUnrecoverable", new Dictionary<string, object?> { ["exe"] = entry.Exe }, ex);
                }
            }
        }
        finally
        {
            foreach (var session in sessions)
            {
                ReleaseHandle(session);
            }
        }

        _log.Info(Src, "audioStaleMuteCleanup", new Dictionary<string, object?>
        {
            ["entries"] = entries.Count,
            ["cleared"] = cleared,
            ["kept"] = kept,
            ["unrecoverable"] = unrecoverable,
        });
        _journal.CompleteCleanup();
        return null;
    }

    private SweepResult Apply(IReadOnlyList<IAudioSession> sessions)
    {
        var parents = ReadParents();

        // Korzeń martwego procesu nie obejmuje już niczego, a jego PID mógłby wrócić do obcego procesu. Sesje w rejestrze
        // zostają: pętla niżej odciszy je (reguły korzenia już nie ma), więc przeżywający potomek nie zostaje wyciszony na zawsze.
        _rule.PruneDead(parents);

        var present = new HashSet<string>(StringComparer.Ordinal);
        var lost = new HashSet<string>(StringComparer.Ordinal);
        var perRoot = new Dictionary<int, int>();
        var unresolved = false;
        foreach (var session in sessions)
        {
            present.Add(session.Key);
            try
            {
                var governing = _rule.Governing(session.Pid, parents);
                if (governing is { } root)
                {
                    perRoot[root] = perRoot.GetValueOrDefault(root) + 1;
                }
                else if (session.Pid > 0 && !parents.ContainsKey(session.Pid) && AnyRule)
                {
                    unresolved = true;
                }

                _assigned.TryGetValue(session.Key, out var entry);
                if (governing is { } enforcedRoot && _rule.IsMuted(enforcedRoot) is { } desired)
                {
                    Enforce(session, enforcedRoot, desired, entry);
                }
                else if (entry is not null && _rule.IsMuted(entry.Root) is null)
                {
                    // Tylko koniec reguły korzenia; chwilowa luka w migawce procesów nie odcisza sesji pod regułą.
                    Unassign(session, entry);
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // The session may have gone between the enumeration and the call. One entry per session and message while it stays
                // enumerated, and for a device loss one entry per loss, without a flood during the once-per-second sweep.
                if (ex.HResult == DeviceInvalidatedHResult)
                {
                    // Its device went away (S42: USB audio behind a hub dropped off the bus): a named reason, not a failure.
                    // Every sweep with a loss drops the backend, whatever the log says: a removed device loses its manager anyway, but
                    // an endpoint that stays active after a reset would keep a stale one, so the next sweep starts from a fresh
                    // enumerator and managers. The info entry is written once per loss: the mark ends in a sweep where the session
                    // did not throw this, so a later loss is a new one with a new entry.
                    _dropBackendAfterSweep = true;
                    lost.Add(session.Key);
                    if (_invalidated.Add(session.Key))
                    {
                        Report(session, "audioSessionInvalidated", "deviceInvalidated", error: null, level: LogLevel.Info);
                    }
                }
                else
                {
                    ReportOnce(session, "audioSessionFailed", ex.GetType().Name, ex);
                }
            }
        }

        foreach (var stale in _assigned.Keys.Where(key => !present.Contains(key)).ToArray())
        {
            // DW-321: the session left the mixer, the process may not have, so its mute stays in the journal until the rule ends or unmutes.
            if (_assigned[stale] is { Value: true, Pid: > 0 } muted)
            {
                _absentMuted[muted.Pid] = muted.Root;
            }

            _assigned.Remove(stale);
        }

        // A pid with a session in the registry again is ruled by that session's state, so it is not held on its own.
        foreach (var entry in _assigned.Values)
        {
            _absentMuted.Remove(entry.Pid);
        }

        _invalidated.IntersectWith(lost);
        _reported.RemoveWhere(entry => !present.Contains(entry.Key));
        return new SweepResult(false, unresolved, perRoot);
    }

    /// <summary>
    /// Doprowadza sesję do wartości reguły. Różnica względem rzeczywistego stanu u sesji, którą poprzedni skan zostawił
    /// zgodną z regułą, to zmiana z zewnątrz (jeden wpis <c>audioSessionOverridden</c> na sesję i wartość reguły);
    /// pierwsze przypisanie albo zmiana wartości reguły to zwykłe zastosowanie.
    /// </summary>
    private void Enforce(IAudioSession session, int root, bool desired, Assigned? entry)
    {
        var simple = session.TryGetMute();
        float[]? levels = null;
        bool actual;
        if (simple is { } mutedNow)
        {
            actual = mutedNow;
        }
        else
        {
            levels = session.TryGetChannelVolumes();
            if (levels is not { Length: > 0 })
            {
                ReportOnce(session, "audioSessionSkipped", "noVolumeInterface", error: null, root);
                return;
            }

            actual = levels.All(level => level == 0f);
        }

        var sameRule = entry is not null && entry.Value == desired;
        var overridden = sameRule && actual != desired;
        if (sameRule && !overridden)
        {
            entry!.Root = root;
            return;
        }

        var remembered = entry?.Levels;
        if (actual != desired)
        {
            if (simple is not null)
            {
                session.TrySetMute(desired);
            }
            else if (desired)
            {
                if (!session.TrySetChannelVolumes(new float[levels!.Length]))
                {
                    return;
                }

                // Poziomy zapamiętane od nowa także po podniesieniu kanałów z zewnątrz.
                remembered = levels;
                if (!overridden)
                {
                    _log.Info(Src, "audioChannelFallback", new Dictionary<string, object?>
                    {
                        ["rootPid"] = root,
                        ["pid"] = session.Pid,
                    });
                }
            }
            else
            {
                if (!session.TrySetChannelVolumes(RestoredLevels(remembered, levels!.Length)))
                {
                    return;
                }

                remembered = null;
            }
        }

        var reported = overridden && (entry?.OverrideReported ?? false);
        if (overridden && !reported)
        {
            _log.Info(Src, "audioSessionOverridden", new Dictionary<string, object?>
            {
                ["rootPid"] = root,
                ["pid"] = session.Pid,
                ["muted"] = desired,
            });
            reported = true;
        }
        else if (!overridden && desired && actual != desired)
        {
            _log.Info(Src, "audioSessionMuted", new Dictionary<string, object?>
            {
                ["rootPid"] = root,
                ["pid"] = session.Pid,
            });
        }

        _assigned[session.Key] = new Assigned(root, session.Pid, desired, desired ? remembered : null) { OverrideReported = reported };
    }

    /// <summary>
    /// Koniec reguły drzewa sesji: odciszenie (jeśli jest wyciszona, także przez kogoś innego) i wypisanie z rejestru.
    /// Przy porażce wyjątek zostawia sesję w rejestrze do następnego skanu.
    /// </summary>
    private void Unassign(IAudioSession session, Assigned entry)
    {
        TryUnmute(session, entry.Levels);
        _assigned.Remove(session.Key);
    }

    /// <summary>
    /// Unmutes the session if it is muted, whoever muted it: by <c>ISimpleAudioVolume</c>, or by channels at 0 (back to <paramref name="remembered"/>,
    /// or to 1.0 without them). Returns whether the session was muted and the call succeeded.
    /// </summary>
    private static bool TryUnmute(IAudioSession session, float[]? remembered)
    {
        var simple = session.TryGetMute();
        if (simple is { } muted)
        {
            return muted && session.TrySetMute(false);
        }

        return session.TryGetChannelVolumes() is { Length: > 0 } levels
            && levels.All(level => level == 0f)
            && session.TrySetChannelVolumes(RestoredLevels(remembered, levels.Length));
    }

    /// <summary>Poziomy do przywrócenia: zapamiętane sprzed wyciszenia albo 1.0, gdy ich brak (np. po awarii poprzedniej instancji).</summary>
    private static float[] RestoredLevels(float[]? remembered, int count) =>
        remembered is { Length: > 0 } && remembered.Length == count ? remembered : Enumerable.Repeat(1f, count).ToArray();

    private IReadOnlyDictionary<int, int> ReadParents()
    {
        try
        {
            return ProcessTreeMatcher.ToParentMap(_processSnapshot());
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Warn(Src, "audioProcessSnapshotFailed", error: ex);
            return new Dictionary<int, int>();
        }
    }

    /// <summary>
    /// One entry per session and <paramref name="msg"/> while the session stays enumerated (<c>audioSessionSkipped</c>,
    /// <c>audioSessionFailed</c>); each message has its own mark, so one of them does not silence the other.
    /// </summary>
    private void ReportOnce(IAudioSession session, string msg, string reason, Exception? error, int? root = null)
    {
        if (_reported.Add((session.Key, msg)))
        {
            Report(session, msg, reason, error, root);
        }
    }

    /// <summary>Writes one session entry with its <c>pid</c>, <c>reason</c> and, when given, <c>rootPid</c>.</summary>
    private void Report(IAudioSession session, string msg, string reason, Exception? error, int? root = null, LogLevel level = LogLevel.Warn)
    {
        var data = new Dictionary<string, object?>
        {
            ["pid"] = session.Pid,
            ["reason"] = reason,
        };
        if (root is { } rootPid)
        {
            data["rootPid"] = rootPid;
        }

        _log.Write(level, Src, msg, data, error);
    }

    private void DropBackend()
    {
        var backend = _backend;
        _backend = null;
        if (backend is null)
        {
            return;
        }

        try
        {
            backend.Dispose();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Warn(Src, "audioBackendDisposeFailed", error: ex);
        }
    }

    private static void ReleaseHandle(IAudioSession session)
    {
        try
        {
            session.Dispose();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Zwolnienie uchwytu COM nie może zepsuć skanu.
            _ = ex;
        }
    }

    /// <summary>
    /// Sesja przypisana do drzewa z regułą: korzeń, ostatnia wymuszona wartość reguły, poziomy kanałów sprzed
    /// wyciszenia (tylko w pamięci; <c>null</c> przy zwykłym wyciszeniu) i znacznik zgłoszonego nadpisania.
    /// </summary>
    private sealed record Assigned(int Root, int Pid, bool Value, float[]? Levels)
    {
        public int Root { get; set; } = Root;

        public bool OverrideReported { get; init; }
    }
}
