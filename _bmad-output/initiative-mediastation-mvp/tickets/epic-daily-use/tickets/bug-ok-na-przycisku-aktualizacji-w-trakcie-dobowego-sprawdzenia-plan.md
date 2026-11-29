---
title: 'OK na przycisku aktualizacji w trakcie dobowego sprawdzenia pobiera nową wersję (DW-380)'
type: bugfix
ticket: '5'
created: '2026-11-29'
status: ready-for-dev
baseline_revision: 'ecbf26186d213f8e5b95d3287a169c8e7f43de5d'
route: full
route_source: pinned
risk: low
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: [oversized]
deferred: []
---

<intent-contract>

## Intent

**Problem:** `Updater` ma jedną bramkę `_busy` dla sprawdzenia i pobrania (`TryBegin`, `Updater.cs:161`). `DownloadUpdate` w trakcie sprawdzenia (do 30 s) daje `CommandFailed{UpdateDownloadFailed}` z powodem `busy`, a Home pokazuje „Nie udało się pobrać…” (DW-380). EXPERIENCE mówi: jedno OK kończy się nową wersją.

**Approach:** Decision (2026-11-29 (auto), Plan 14.5): pobranie przerywa trwające sprawdzenie. Pobranie ma własną bramkę. Sprawdzenie ma własny token anulowania, powiązany z `_disposed`. `Download` anuluje ten token i startuje od razu. Przerwane sprawdzenie nie wysyła `UpdateAvailable`, także gdy odpowiedź przyszła mimo anulowania. Powód wyboru: pobranie i tak pobiera świeży `releases/latest`, więc wynik sprawdzenia jest wtedy bez wartości; osobne bramki bez anulowania dałyby drugi GET i późne `UpdateAvailable`.

## Boundaries & Constraints

**Always:** Sprawdzenie w trakcie pobrania jest pomijane jak dziś (`updateCheckSkipped`, `busy`). Drugie pobranie w trakcie pobrania dostaje `CommandFailed{UpdateDownloadFailed}` z powodem `busy` jak dziś. Dwa sprawdzenia naraz: drugie pominięte jak dziś. `Dispose` anuluje każdą trwającą operację i czeka na obie (razem do 5 s); po `Dispose` sprawdzenie i pobranie nie dochodzą do transportu. Zła suma sha256 daje `UpdateChecksumMismatch` i brak folderu wersji. Nic nie przechodzi wyjątkiem przez port. Bez wyścigu: anulowanie i koniec sprawdzenia pod jedną blokadą, bez `ObjectDisposedException` i bez zakleszczenia.

**Never:** Zmiana EXPERIENCE, AD-17, kontraktów (`Contracts`), `web/`, `CommandRouter`, `CompositionRoot`. Zmiana logiki `Orchestrator.Update.cs` (już ignoruje `UpdateAvailable` w `downloading`); dozwolony tylko komentarz. Uruchamianie aplikacji, Edge, `tools/check-*` na żywo, testów `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| OK w trakcie sprawdzenia | `Check` czeka na `releases/latest`; potem `Download(7, Next)` | log `updateCheckCancelled {reason: download}`; pobranie biegnie; `UpdateStaged(Next, …)`; brak `CommandFailed` i `UpdateAvailable` | sprawdzenie bez `updateCheckFailed` |
| Późna odpowiedź sprawdzenia | transport sprawdzenia oddaje release mimo anulowania, gdy pobranie już biegnie | brak `UpdateAvailable`; log `updateCheckDropped {version, reason: download}`; pobranie kończy `UpdateStaged` | — |
| Sprawdzenie w trakcie pobrania | pobranie trzyma zip; `Check` | `updateCheckSkipped {reason: busy}` (bez zmian) | — |
| Dwa pobrania | pobranie trzyma zip; `Download(8)` | `CommandFailed(8, UpdateDownloadFailed)`, `busy` (bez zmian) | — |
| Dispose w trakcie sprawdzenia | sprawdzenie wisi; `Dispose` | nic nie wysłane, brak `updateCheckFailed` (bez zmian) | — |

</intent-contract>

## Code Map

- `src/MediaStation.App/Update/Updater.cs` -- `_busy`, `TryBegin`/`End` (:44, :161-163) zastąpić: obiekt blokady, `bool _downloading`, `CancellationTokenSource? _check` (nie-null, gdy sprawdzenie biegnie), `Task _checkTask`, `Task _downloadTask` w miejsce `_running` (:45). `Check` (:81): pod blokadą odmowa przy `_disposed`, `_downloading` lub `_check != null`, inaczej `_check = CreateLinkedTokenSource(_disposed.Token)`. `Download` (:108): pod blokadą odmowa `busy` przy `_disposed` lub `_downloading`; ustawia `_downloading` i woła `_check?.Cancel()` pod tą samą blokadą (log `updateCheckCancelled` po zwolnieniu). Koniec sprawdzenia: pod blokadą `_check = null` (tylko gdy to ten sam CTS), `Dispose` CTS po zwolnieniu. `Start` (:165): ścieżka błędu zwalnia właściwą bramkę. `FetchReleaseAsync` (:224): parametr tokenu zewnętrznego (sprawdzenie: token `_check`; pobranie: `_disposed.Token`); `cancelled`, gdy ten token anulowany, inaczej `timeout`. `CheckCoreAsync` (:180): przed `_post(UpdateAvailable)` (:216), gdy token sprawdzenia anulowany, log `updateCheckDropped` i brak wysyłki. `Dispose` (:140): czeka na `Task.WhenAll(_checkTask, _downloadTask)` do 5 s. Logika pobrania (:286-418) bez zmian.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Update.cs` -- tylko do odczytu: `OnUpdateAvailable` (:72) ignoruje ofertę w `downloading`/`applying`; `OnInstallUpdate` (:87) daje `DownloadUpdate` i `downloading`; `OnUpdateStaged` (:107) daje `ApplyUpdate` i `applying`.
- `tests/MediaStation.App.Tests/UpdaterTests.cs` -- `FakeTransport` (:825): dodać wstrzymanie tylko pierwszego `GetTextAsync` (TCS, w wariancie z tokenem i w wariancie, który ignoruje anulowanie). Wzorce: `A_check_while_a_download_runs_is_skipped_as_busy` (:347), `A_second_download_while_one_runs_is_refused_as_busy` (:767), `Dispose_during_a_check_posts_nothing_and_logs_no_failure` (:460); pomocnicze `Serve`, `PostedAsync<T>`, `LoggedAsync`, `_log.Messages()`.
- `tests/MediaStation.Core.Tests/OrchestratorUpdateTests.cs` -- `WithOffer`, `T0`, `TimerElapsed(UpdateCheckPolicy.TimerId)`; wzorzec `The_daily_timer_plans_the_next_one_and_sends_a_check_in_idle_and_failed_only` (:312).
- `web/shell/src/updateButton.ts` -- tylko do odczytu: faza `downloading` → „Pobieram aktualizację…”, `applying` → „Uruchamiam nową wersję…”; pokryte przez `updateButton.test.ts`, bez zmian.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-380 (:4153-4161), plik CRLF.

## Tasks & Acceptance

**Execution:**
- [ ] `tests/MediaStation.App.Tests/UpdaterTests.cs` -- najpierw: wstrzymanie pierwszego `GetTextAsync` w `FakeTransport`; test `A_download_during_a_check_cancels_the_check_and_is_staged` (wiersz 1 macierzy) i test `A_check_answer_after_a_download_started_posts_no_offer` (wiersz 2); uruchomić je przed zmianą `Updater.cs` (Verification) -- dowód, że padają przed poprawką.
- [ ] `src/MediaStation.App/Update/Updater.cs` -- bramki i anulowanie sprawdzenia jak w Code Map; zaktualizować komentarz klasy („one operation at a time” → pobranie przerywa sprawdzenie) -- DW-380.
- [ ] `tests/MediaStation.Core.Tests/OrchestratorUpdateTests.cs` -- test `An_install_during_the_daily_check_downloads_and_a_late_check_answer_does_not_change_the_offer`: oferta 0.0.1, timer dobowy daje `CheckForUpdate(0)`, `InstallUpdate` daje `DownloadUpdate` i `downloading`, `UpdateAvailable("0.0.1")` i `("0.0.2")` dają `Snapshot` i `Update` `null`, `UpdateStaged("0.0.1", …)` daje jedno `ApplyUpdate` i ślad `downloading` → `applying` -- kryteria 1 i 2 na stanie Home.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-380: `status: open` → `status: done 2026-11-29 (ticket 14.5)` i linia `Update 2026-11-29 (auto), Dev 14.5, ran on` z maszyną z polecenia AGENTS.md (jak `UM760 (MEDIASTATION, F7BSI, EliteMini Series)`), mechanizmem (pobranie przerywa sprawdzenie) i nazwami nowych testów; zachować CRLF -- Done when 8.

**Acceptance Criteria:**
- Given sprawdzenie biegnie, when przychodzi `DownloadUpdate`, then Updater wysyła `UpdateStaged` i nie wysyła `CommandFailed` z powodem `busy`, a Orchestrator przechodzi `downloading` → `applying` (Home: „Pobieram aktualizację…” → „Uruchamiam nową wersję…”).
- Given pobranie biegnie, when przerwane sprawdzenie kończy się z wynikiem, then nie ma `UpdateAvailable` z Updatera, a faza Orchestratora zostaje `downloading` bez nowej migawki.
- Given pobranie biegnie, when przychodzi drugie `DownloadUpdate` albo `CheckForUpdate`, then odpowiedź jest jak dziś (`busy`), a `A_second_download_while_one_runs_is_refused_as_busy` i `A_check_while_a_download_runs_is_skipped_as_busy` przechodzą bez zmian.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Verification

Plan napisany na UM760 (MEDIASTATION, F7BSI, EliteMini Series).

**Commands:**
- `dotnet build` (rozwiązanie) -- expected: exit 0, bez nowych ostrzeżeń.
- `dotnet test --filter "Category!=Desktop"`, raz -- expected: exit 0; nowe testy w `UpdaterTests` i `OrchestratorUpdateTests` przechodzą (znany flake DW-348 porównać z `master`).
- Dowód „pada przed poprawką”: najpierw tylko zmiana `UpdaterTests.cs`, przed zmianą `Updater.cs`: `dotnet test tests/MediaStation.App.Tests --filter "FullyQualifiedName~UpdaterTests&Category!=Desktop"` -- expected: exit różny od 0, czerwone są tylko dwa nowe testy (`CommandFailed` z powodem `busy`); zapisać polecenie, exit i commit bazy.
- `git diff --stat -- _bmad-output/initiative-mediastation-mvp/deferred-work.md` -- expected: kilka linii, nie cały plik (CRLF).

**Live (not-applicable: live checks off):**
- OK na przycisku aktualizacji na UM760 w trakcie dobowego sprawdzenia, z prawdziwym kanałem wydań -- `not-applicable`, powód `live checks off`; idzie do odbioru epiki na UM760.

## Auto Run Result

Status: ready-for-dev (HALT po planowaniu, zgodnie z wywołaniem `14.5 full. Halt after planning.`). Plan 14.5, 2026-11-29, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Baza `ecbf26186d213f8e5b95d3287a169c8e7f43de5d`. Decyzja mechanizmu (auto): pobranie przerywa trwające sprawdzenie (Intent → Approach).
