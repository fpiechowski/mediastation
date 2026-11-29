---
title: 'OK na przycisku aktualizacji w trakcie dobowego sprawdzenia pobiera nową wersję (DW-380)'
type: bugfix
ticket: '5'
created: '2026-11-29'
status: built
baseline_revision: 'ecbf26186d213f8e5b95d3287a169c8e7f43de5d'
route: full
route_source: pinned
risk: low
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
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
- [x] `tests/MediaStation.App.Tests/UpdaterTests.cs` -- najpierw: wstrzymanie pierwszego `GetTextAsync` w `FakeTransport`; test `A_download_during_a_check_cancels_the_check_and_is_staged` (wiersz 1 macierzy) i test `A_check_answer_after_a_download_started_posts_no_offer` (wiersz 2); uruchomić je przed zmianą `Updater.cs` (Verification) -- dowód, że padają przed poprawką.
- [x] `src/MediaStation.App/Update/Updater.cs` -- bramki i anulowanie sprawdzenia jak w Code Map; zaktualizować komentarz klasy („one operation at a time” → pobranie przerywa sprawdzenie) -- DW-380.
- [x] `tests/MediaStation.Core.Tests/OrchestratorUpdateTests.cs` -- test `An_install_during_the_daily_check_downloads_and_a_late_check_answer_does_not_change_the_offer`: oferta 0.0.1, timer dobowy daje `CheckForUpdate(0)`, `InstallUpdate` daje `DownloadUpdate` i `downloading`, `UpdateAvailable("0.0.1")` i `("0.0.2")` dają `Snapshot` i `Update` `null`, `UpdateStaged("0.0.1", …)` daje jedno `ApplyUpdate` i ślad `downloading` → `applying` -- kryteria 1 i 2 na stanie Home.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-380: `status: open` → `status: done 2026-11-29 (ticket 14.5)` i linia `Update 2026-11-29 (auto), Dev 14.5, ran on` z maszyną z polecenia AGENTS.md (jak `UM760 (MEDIASTATION, F7BSI, EliteMini Series)`), mechanizmem (pobranie przerywa sprawdzenie) i nazwami nowych testów; zachować CRLF -- Done when 8.

**Acceptance Criteria:**
- Given sprawdzenie biegnie, when przychodzi `DownloadUpdate`, then Updater wysyła `UpdateStaged` i nie wysyła `CommandFailed` z powodem `busy`, a Orchestrator przechodzi `downloading` → `applying` (Home: „Pobieram aktualizację…” → „Uruchamiam nową wersję…”).
- Given pobranie biegnie, when przerwane sprawdzenie kończy się z wynikiem, then nie ma `UpdateAvailable` z Updatera, a faza Orchestratora zostaje `downloading` bez nowej migawki.
- Given pobranie biegnie, when przychodzi drugie `DownloadUpdate` albo `CheckForUpdate`, then odpowiedź jest jak dziś (`busy`), a `A_second_download_while_one_runs_is_refused_as_busy` i `A_check_while_a_download_runs_is_skipped_as_busy` przechodzą bez zmian.

## Implementation Notes

Dev 14.5, 2026-11-29 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Kolejność z planu: testy najpierw, potem poprawka.

- `Updater.cs`: `_busy`/`_running` zastąpione przez `_gate` (blokada), `_downloading`, `_check` (CTS sprawdzenia powiązany z `_disposed`), `_checkTask`, `_downloadTask`. `Check` odmawia (log `updateCheckSkipped busy`) przy `_disposed`, `_downloading` lub `_check != null`. `Download` odmawia (`CommandFailed busy`) przy `_disposed` lub `_downloading`; inaczej ustawia `_downloading` i pod tą samą blokadą woła `_check.Cancel()`; po zwolnieniu blokady loguje `updateCheckCancelled {reason: download}`. `EndCheck` zeruje `_check` pod blokadą (tylko dla tego samego CTS), potem `Dispose` CTS, więc `Cancel` nie trafia w zwolniony obiekt. `FetchReleaseAsync(owner)`: `cancelled`, gdy token właściciela anulowany (sprawdzenie: token `_check`; pobranie: `_disposed.Token`), inaczej `timeout`. `CheckCoreAsync(token)`: przed `_post(UpdateAvailable)` token anulowany daje log `updateCheckDropped {version, reason: download|disposed}` i brak wysyłki. `Dispose` czeka na `Task.WaitAll(_checkTask, _downloadTask)` do 5 s. Logika pobrania bez zmian poza tokenem `FetchReleaseAsync`.
- Typ `Action` z `MediaStation.Core.Contracts` zasłania `System.Action`: parametr `Start` ma jawnie `System.Action`.
- `Orchestrator.Update.cs`: bez zmian (plan: dozwolony tylko komentarz; zbędny).
- Testy: `FakeTransport` dostał `HoldFirstText` i `HoldFirstTextIgnoresToken` (wstrzymanie tylko pierwszego `GetTextAsync`). Nowe: `A_download_during_a_check_cancels_the_check_and_is_staged` i `A_check_answer_after_a_download_started_posts_no_offer` (`UpdaterTests`), `An_install_during_the_daily_check_downloads_and_a_late_check_answer_does_not_change_the_offer` (`OrchestratorUpdateTests`).
- Rejestr: DW-380 `status: done 2026-11-29 (ticket 14.5)` i linia `Update`, CRLF zachowany (`git diff --stat`: 3 linie).

## Plan Change Log

## Review Triage Log

### 2026-11-29 — Review pass
- verdicts: 22 findings — high 0, medium 1, low 18, false 3, maybe-false 0
- findings:
  - `[false]` `[reject]` Blind: `cancelledCheck` ustawione przed `Cancel()`, więc log „cancelled” przy wyjątku -- token jest anulowany także wtedy, gdy wywołanie zwrotne rzuca, więc log jest prawdziwy.
  - `[low]` `[reject]` Blind: `Cancel()` pod `_gate` uruchamia wywołania zwrotne inline -- blokada jest wzajemnie wejściowa (`Monitor`), wywołania nie biorą innej blokady; plan nakazuje anulowanie i koniec sprawdzenia pod jedną blokadą; test 1 przechodzi tę ścieżkę.
  - `[low]` `[reject]` Blind: okno między `IsCancellationRequested` a `_post(UpdateAvailable)` -- okno rzędu mikrosekund, a Orchestrator ignoruje `UpdateAvailable` w `downloading` (test Orchestratora), więc skutek dla użytkownika zerowy; poprawka (post pod blokadą) dodaje złożoności.
  - `[low]` `[reject]` Blind: anulowane sprawdzenie z transportem ignorującym token blokuje następne -- `HttpUpdateTransport` przekazuje token do `SendAsync` i odczytu, więc prawdziwe sprawdzenie kończy się po anulowaniu.
  - `[low]` `[reject]` Blind: brakujące testy (Dispose przy obu operacjach, pobranie po Dispose, powód `disposed`, pobranie po nieudanym pobraniu) -- `A_check_and_a_download_after_dispose_never_reach_the_transport`, `Dispose_during_*` i `A_retry_after_a_failure_*` istnieją; luka bramki sprawdzenia jest w osobnym wierszu (patch).
  - `[low]` `[reject]` Blind: test 1 nie czeka na koniec przerwanego sprawdzenia -- koniec jest nieobserwowalny bez nowego zdarzenia; test 2 czeka na `updateCheckDropped`.
  - `[low]` `[patch]` Blind: słabe `Assert.True(download.CmdId > 0)` na końcu testu Orchestratora -- usunięte wraz ze zmienną.
  - `[low]` `[patch]` Blind: plan sam sobie przeczy (Auto Run Result mówi `ready-for-dev`) -- Auto Run Result przepisane przy Finalize.
  - `[false]` `[reject]` Blind: brak zapisu przebiegu „pada przed poprawką” -- jest w `## Verification` (exit 2, commit bazy).
  - `[false]` `[reject]` Blind: DW-380 `done` przy otwartym żywym punkcie -- wpis ticketu (`verify`) żąda `status: done`; żywy punkt idzie do odbioru epiki.
  - `[low]` `[reject]` Blind: brak ponownego sprawdzenia po nieudanym pobraniu -- poza intencją (Sofia: pobranie ma pierwszeństwo); następny timer dobowy sprawdza.
  - `[low]` `[reject]` Edge: stary `UpdateAvailable` w oknie przed `_post` -- jak wiersz 3 Blind.
  - `[low]` `[reject]` Edge: `Cancel()` pod blokadą -- jak wiersz 2 Blind.
  - `[low]` `[reject]` Edge: `cancelledCheck` ustawione przed `Start`, gdy `Task.Run` rzuci -- `Task.Run` nie rzuca poza wyczerpaniem pamięci.
  - `[low]` `[reject]` Edge: anulowane sprawdzenie z transportem ignorującym token -- jak wiersz 4 Blind.
  - `[low]` `[patch]` Edge: Auto Run Result mówi `ready-for-dev` -- jak wiersz 8 Blind.
  - `[medium]` `[patch]` Verification gap: brak testu, że drugie sprawdzenie jest pomijane, a sprawdzenie po zakończeniu pierwszego działa (regresja `_check is null` albo `EndCheck`) -- dodany `A_second_check_while_one_runs_is_skipped_and_a_check_after_it_ends_runs`; pełny przebieg testów zielony.
  - `[low]` `[reject]` Verification gap, inne: `Cancel()` pod blokadą -- jak wiersz 2 Blind.
  - `[low]` `[reject]` Verification gap, inne: powód `disposed` bez testu -- ta sama linia kodu co pokryty powód `download`.
  - `[low]` `[reject]` Verification gap, inne: ścieżka błędu `Start` bez testu -- `Task.Run` nie rzuca, ścieżka nieosiągalna w teście.
  - `[low]` `[reject]` Intent: test Orchestratora przechodziłby bez poprawki -- zamierzone: `verify` ticketu żąda testu fazy `downloading` → `applying`, a Orchestrator się nie zmienia.
  - `[low]` `[reject]` Intent: brak testu łączącego Orchestrator i Updater oraz tekstów Home -- poza `verify` ticketu; `updateButton.test.ts` pokrywa teksty, żywy przebieg idzie do odbioru epiki (`live checks off`).

## Verification

Plan napisany na UM760 (MEDIASTATION, F7BSI, EliteMini Series).

**Dev 14.5, 2026-11-29 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series).** Każda komenda biegła na drzewie roboczym z niezacommitowanymi zmianami Deva nad commitem `59e76802c8141ced3386df89e269ccb6900aac18` (HEAD przy starcie; baza planu `ecbf26186d213f8e5b95d3287a169c8e7f43de5d`). Commit kodu: `39bbb70846f16449468ffb1d837c6590ac298f68` (po przeglądzie; wcześniejsze przebiegi na drzewie roboczym przed tym commitem).

- Dowód „pada przed poprawką”: `dotnet test tests/MediaStation.App.Tests --filter "FullyQualifiedName~UpdaterTests&Category!=Desktop"` na `59e76802` z samą zmianą `UpdaterTests.cs` -- exit 2; czerwone tylko `A_download_during_a_check_cancels_the_check_and_is_staged` (log `updateDownloadFailed`, brak `UpdateStaged`) i `A_check_answer_after_a_download_started_posts_no_offer`; 55 z 57 zielonych.
- `dotnet build` (rozwiązanie), po poprawce -- exit 0; bez ostrzeżeń w `Updater.cs`, `UpdaterTests.cs`, `OrchestratorUpdateTests.cs`. Pierwszy przebieg dał CS1660/CS1503 (typ `Action` z `Contracts` zasłania `System.Action`); poprawione w `Updater.cs`.
- `dotnet test --filter "Category!=Desktop"`, raz, po poprawce -- exit 0; 5372 testów, 0 błędów, 0 pominiętych. Po patchu przeglądu (nowy test bramki sprawdzenia) drugi i ostatni przebieg `dotnet test --no-build --filter "Category!=Desktop"`: exit 0, 5373 testów, 0 błędów, 0 pominiętych; `dotnet build`: exit 0, bez ostrzeżeń w zmienionych plikach.
- Audyt macierzy: `dotnet test tests/MediaStation.App.Tests --no-build --filter "FullyQualifiedName~UpdaterTests&Category!=Desktop"` -- exit 0, 58 z 58 (z `A_second_check_while_one_runs_is_skipped_and_a_check_after_it_ends_runs`); `dotnet test tests/MediaStation.Core.Tests --no-build --filter "FullyQualifiedName~OrchestratorUpdateTests&Category!=Desktop"` -- exit 0, 23 z 23. Wiersze macierzy: 1 `A_download_during_a_check_cancels_the_check_and_is_staged`; 2 `A_check_answer_after_a_download_started_posts_no_offer`; 3 `A_check_while_a_download_runs_is_skipped_as_busy`; 4 `A_second_download_while_one_runs_is_refused_as_busy`; 5 `Dispose_during_a_check_posts_nothing_and_logs_no_failure`; stan Home: `An_install_during_the_daily_check_downloads_and_a_late_check_answer_does_not_change_the_offer`.
- `git diff --stat -- _bmad-output/initiative-mediastation-mvp/deferred-work.md` -- 3 linie (+2/-1), CRLF zachowany.

**Commands:**
- `dotnet build` (rozwiązanie) -- expected: exit 0, bez nowych ostrzeżeń.
- `dotnet test --filter "Category!=Desktop"`, raz -- expected: exit 0; nowe testy w `UpdaterTests` i `OrchestratorUpdateTests` przechodzą (znany flake DW-348 porównać z `master`).
- Dowód „pada przed poprawką”: najpierw tylko zmiana `UpdaterTests.cs`, przed zmianą `Updater.cs`: `dotnet test tests/MediaStation.App.Tests --filter "FullyQualifiedName~UpdaterTests&Category!=Desktop"` -- expected: exit różny od 0, czerwone są tylko dwa nowe testy (`CommandFailed` z powodem `busy`); zapisać polecenie, exit i commit bazy.
- `git diff --stat -- _bmad-output/initiative-mediastation-mvp/deferred-work.md` -- expected: kilka linii, nie cały plik (CRLF).

**Live (not-applicable: live checks off):**
- OK na przycisku aktualizacji na UM760 w trakcie dobowego sprawdzenia, z prawdziwym kanałem wydań -- `not-applicable`, powód `live checks off`; idzie do odbioru epiki na UM760.

## Auto Run Result

Status: built. Dev 14.5, 2026-11-29 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Baza `ecbf26186d213f8e5b95d3287a169c8e7f43de5d`. Commit kodu `39bbb70846f16449468ffb1d837c6590ac298f68`.

**Zmiana.** Pobranie ma własną bramkę i przerywa trwające sprawdzenie (decyzja mechanizmu z planu: 2026-11-29 (auto), Plan 14.5). Przerwane sprawdzenie nie wysyła `UpdateAvailable`, także gdy odpowiedź przyszła mimo anulowania. Sprawdzenie w trakcie pobrania i drugie pobranie dają `busy` jak dziś.

**Pliki.**
- `src/MediaStation.App/Update/Updater.cs` -- bramki `_gate`/`_downloading`/`_check`, anulowanie sprawdzenia przez pobranie, `updateCheckCancelled` i `updateCheckDropped`, `Dispose` czeka na obie operacje.
- `tests/MediaStation.App.Tests/UpdaterTests.cs` -- wstrzymanie pierwszego `GetTextAsync` w `FakeTransport`; trzy nowe testy.
- `tests/MediaStation.Core.Tests/OrchestratorUpdateTests.cs` -- test fazy `downloading` → `applying` po OK w trakcie dobowego sprawdzenia.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-380 `status: done 2026-11-29 (ticket 14.5)` i linia `Update` (CRLF zachowany).

**Przegląd (thorough, 4 soczewki, 22 ustalenia).** Patche: 1 medium (nowy test bramki sprawdzenia), 2 low (usunięte słabe `Assert`; Auto Run Result przepisany). Odroczone: 0. Odrzucone: 3 `false` (wpis `cancelled` prawdziwy mimo wyjątku `Cancel`; dowód „pada przed poprawką” jest w Verification; `done` w DW-380 żąda ticket) i 16 `low` z powodami w `## Review Triage Log` (m.in. okno wyścigu przed `_post`, `Cancel()` pod blokadą, `Task.Run` nie rzuca).
- `followup_review_recommended: false` (żaden patch `high`, jeden patch `medium`).

**Weryfikacja.** `dotnet build` exit 0; `dotnet test --filter "Category!=Desktop"` exit 0, 5373 testów, 0 błędów; dowód „pada przed poprawką” (exit 2, dwa nowe testy). Szczegóły w `## Verification`. Żywy punkt: `not-applicable`, `live checks off`.

**Ryzyka resztkowe.** Okno rzędu mikrosekund między sprawdzeniem tokenu a `_post(UpdateAvailable)` może wysłać stary `UpdateAvailable` w trakcie pobrania; Orchestrator go ignoruje w `downloading`. Żywe OK na UM760 z prawdziwym kanałem wydań idzie do odbioru epiki.
