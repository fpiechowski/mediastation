using System;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Orchestrator;

public sealed partial class Orchestrator
{
    /// <summary>
    /// Fakt <c>playback</c> (AD-7, R14): zapamiętuje tytuł w każdym <c>state</c> faktu, a <c>title: null</c> go kasuje. Snapshot idzie tylko przy zmianie, więc rytm 30 s nie podnosi <c>rev</c>.
    /// Późny fakt aplikacji, która nie działa albo się zamyka, nic nie zmienia. Fakt nie daje komend ani zmiany stanu.
    /// </summary>
    private OrchestratorResult OnPagePlayback(PagePlaybackReported reported)
    {
        if (!_appsById.TryGetValue(reported.AppId, out var app)
            || app.State is not (AppLifecycleState.Starting or AppLifecycleState.Foreground or AppLifecycleState.Background)
            || string.Equals(app.ContentTitle, reported.Playback.Title, StringComparison.Ordinal))
        {
            return OrchestratorResult.None;
        }

        app.ContentTitle = reported.Playback.Title;
        return new OrchestratorResult([], Snapshot());
    }

    /// <summary>
    /// Kasuje tytuł, gdy treść mogła się zmienić bez faktu: nowa sesja albo odpowiedź na <c>pause</c> bez pozycji: strona bez <c>&lt;video&gt;</c> albo poza adresem odtwarzania usługi z <c>holdsPause</c> (AD-7). Linia bez tytułu to bezpieczny kierunek, bo nazywa tylko to, co jest wstrzymane.
    /// Zwraca, czy coś skasował, a więc czy krok potrzebuje snapshotu.
    /// </summary>
    private bool ForgetContentTitle(string appId)
    {
        if (!_appsById.TryGetValue(appId, out var app) || app.ContentTitle is null)
        {
            return false;
        }

        app.ContentTitle = null;
        return true;
    }
}
