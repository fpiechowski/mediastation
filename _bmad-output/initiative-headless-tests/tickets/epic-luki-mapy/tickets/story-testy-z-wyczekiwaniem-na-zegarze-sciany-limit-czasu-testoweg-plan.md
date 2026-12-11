---
title: 'Testy z wyczekiwaniem na zegarze ściany: limit czasu testowego (DW-463)'
type: chore
ticket: '2'
created: '2026-12-11'
status: built
baseline_revision: '8041c296a50c8eb8866b9042018e8f1015d47fab'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** Pomocniki czekania w testach .NET (`Eventually`, `WaitFor`, `WaitLog`, `WaitPosted`, `AdvanceUntil` i pętle w treści testów) kończą się limitem zegara ściany 10–20 s. Pod obciążeniem bramki (równoległe części self-testu) czas ściany rośnie 2–3 razy i test daje przypadkową czerwień, która zatrzymuje scalenie niezwiązanego ticketu (DW-463, DW-466, DW-434). Przypadek `fetch-interceptor-live-lets-another-origin-through` w `tools/check-checks-module.ps1` ma górną granicę `otherMs -lt 1000` na zegarze ściany (DW-470).

**Approach:** Pomocnik, którego warunek zależy od przesuwania sztucznego zegara, kończy się limitem czasu testowego (wzór: `MoonlightHostTests.Rig.AdvanceUntil` z DW-420). Pomocnik, który czeka na prawdziwą pracę wątków, dostaje limit zegara ściany nie krótszy niż 30 s; ten limit to tylko strażnik zawieszenia. Przypadek DW-470 sprawdza zdarzenia (odpowiedź nawigacji z błędem, brak wstrzymania w pliku holds), nie czas ściany.

## Boundaries & Constraints

**Always:**
- Tylko kod testów i `tools/check-checks-module.ps1`. Kod produktu (`src/`) i `tools/MediaStation.Checks.psm1` bez zmian.
- Nazwy istniejących testów i przypadków bez zmian (mapa i listy je wskazują). Nowe testy i nowe przypadki mają nowe nazwy.
- Każdy zmieniony limit zegara ściany ma co najmniej 30 s i jest w jednym miejscu (stała albo pomocnik), nie w literałach w wielu plikach.
- Każdy zmieniony pomocnik kończy się błędem w skończonym czasie, gdy warunek nigdy się nie spełni; dowód to test ujemny, który biegnie szybko (szew zegara, jak `Rig.WallClock`), albo delegacja do pomocnika, który ma taki test (lista w Implementation Notes).
- Testy biegną bez pulpitu: `dotnet test --filter "Category!=Desktop"`. Pliki ASCII/UTF-8 i końce linii jak w pliku przed zmianą (CRLF zostaje CRLF).
- Edytuj tylko pliki tego ticketu: ticket 5.5 buduje się w tym samym czasie.

**Never:**
- Nie zmieniaj `tools/coverage-map.json`, `tools/run-gates.ps1`, `RunGatesSelfTestTests` (`MaxParallelParts`) ani architektury. Zdanie AD, którego plan potrzebuje, idzie do `Open` w handoffie.
- Nie zmieniaj niczego dla DW-410.
- Nie poluzowuj asercji o czasie sztucznym (np. `Elapsed < X` po `Time.GetUtcNow()`): to zachowanie produktu.
- Nie usuwaj górnej granicy, która dowodzi zachowania produktu (np. odrzucenie bez połączenia), bez dowodu czerwieni pod obciążeniem (patrz macierz).
- Nie uruchamiaj żywych checków, aplikacji, Edge z oknem ani testów `Category=Desktop`. Edge `--headless=new` w `check-checks-module.ps1 -NoDesktop` jest dozwolony.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Wolna maszyna, warunek się spełnia | 40 procesów pętli CPU (2 × 20 rdzeni logicznych ALDER), klasy z listy | Testy zielone; limit czasu testowego nie zależy od szybkości maszyny; strażnik 30 s nie mija | Brak błędu |
| Warunek nigdy się nie spełni (pomocnik sztucznego zegara) | `AdvanceUntil(() => false, limit)` | Błąd asercji po `limit` czasu sztucznego; sztuczny zegar przesunięty dokładnie o `limit` | `Assert.Fail` z „did not hold within” albo równoważnym tekstem |
| Warunek nigdy się nie spełni (pomocnik zegara ściany) | `Eventually`/`WaitFor`/`WaitLog` z szwem zegara, który skacze ponad strażnika | Błąd przy pierwszym albo drugim sprawdzeniu, test trwa poniżej 1 s | `Assert.Fail`/`TimeoutException` z nazwą warunku |
| DW-470: inny origin przechodzi | NXDOMAIN `https://other.mediastation.invalid/` wolny (np. 3 s) | Przypadek zielony: odpowiedź jest, `errorText` niepusty, brak rekordu `hold` dla tego originu | Brak błędu |
| DW-470: inny origin wstrzymany | Reguła dostaje rekord `hold` innego originu albo pusty `errorText` albo brak odpowiedzi (limit `Invoke-LiveCdp` 30 s) | Reguła zwraca problem; przypadek czerwony | `CASE FAIL` z opisem problemu |
| Górna granica dowodzi zachowania produktu | `Reconnect.cs:532` (`< 1 s`), `Cdp.cs:227` (`< 8 s`) | Zostają; gdy któraś jest czerwona w biegach pod obciążeniem, Dev zmienia ją na najmniejszą granicę, która nadal dowodzi zachowania, i zapisuje to | Zapis w Implementation Notes |

</intent-contract>

## Code Map

Ścieżki od `tests/MediaStation.Core.Tests/`, chyba że podano inaczej. Maszyna inwentarza: ALDER (B760 Pro RS/D4), baza `6c65f3dd`.

- `MoonlightHostTests.cs` -- WZÓR. `Rig` (`:2256`): `WallClock` (`:2297`, szew `Func<DateTime>`), `AdvanceLimit` 2 min (`:2300`), `AdvanceUntil(done, limit?)` (`:2573`, tylko czas sztuczny, krok 100 ms, `Task.Delay(2)`), `AdvanceFor` (`:2590`), `WaitLog`/`WaitPosted`/`WaitCompleted` (`:2511`/`:2525`/`:2543`, `WallClock() + Wait`). `Wait` = 10 s (`:31`) → strażnik 30 s. Testy pomocników: `AdvanceFor_moves_the_fake_clock_whatever_the_speed_of_the_machine` (`:37`), `AdvanceUntil_fails_with_an_assertion_after_its_fake_time_limit` (`:51`), `WaitLog_fails_when_the_wall_clock_of_the_rig_passes_its_limit` (`:64`, skok szwu 30 s na odczyt: musi być większy niż nowy strażnik, np. strażnik + 1 s). Pętle w treści na `Wait`: `SpinUntil` (`:492`), odczyt widoczności (`:1414`), `ProbeAndSettle` (`:1804`).
- `BrowserHostTests.cs` -- `Wait` 10 s (`:36`), `Eventually` (`:165-177`, `DateTime.UtcNow + Wait`, `Task.Delay(10)`, bez sztucznego zegara). Około 165 wywołań bezpośrednich i wszystkie pomocniki rodziny przez `Eventually`: `Harness.WaitPosted`/`WaitSessionReady`/`WaitLog` (`BrowserHostTests.Support.cs:230-238`), `J4Pump.Feed` (`Support.cs:377-388`), `Drop`, `Adopt`, `StepToAttempt` (`:64`, `:136`, `:77-87`) i pomocniki w `.DocumentReload`, `.Transport`, `.Osk`, `.Pause`, `.Smoke`, `.AdoptionProbe`, `.ForeignDocument`, `.Renew`, `.TrustedKeys`, `.Restart`. Wszystkie czekają na prawdziwą pracę wątków → tylko strażnik zegara ściany. `Task.WaitAsync(Wait, Ct)` (14 miejsc: `.Cdp.cs:99`, `.Reconnect.cs:566-567`, `.Smoke.cs` 11 miejsc) i `ManualResetEventSlim.Wait(Wait, Ct)` (`.Stop.cs:170`, `:175`; oba zwalniane jawnie) biorą ten sam `Wait`.
- `BrowserHostTests.Support.cs:20-33` -- `TimerRecordingTime : FakeTimeProvider`, `HasTimerDueAt(DateTimeOffset)` (wpisy nie znikają, ale termin każdego kroku jest inny). `Harness.Time`, `Harness.T0`.
- `BrowserHostTests.Cdp.cs:339-343` i `BrowserHostTests.Restart.cs:358-362` -- pętle `for (i < 40 && Posted.Count == 0) { Task.Delay(5); Time.Advance(100 ms); }`. Sonda okna hosta ma `PollInterval` 100 ms (`src/MediaStation.App/Hosts/Browser/BrowserHost.Launch.cs:16`, `:226`). Pod obciążeniem krok sztucznego zegara może minąć, zanim host zarejestruje następne `Task.Delay`, a 40 kroków mija bez sondy. W `.Cdp.cs:346` test przesuwa potem zegar do `T0 + 14,9 s`, więc limit czasu sztucznego (4 s) jest częścią testu i zostaje.
- `BrowserHostTests.Cdp.cs:221-227` -- `CancelAfter(1 s)` i `< 8 s`: dowód, że łączenie respektuje anulowanie. `BrowserHostTests.Reconnect.cs:527-532` -- Theory ×5, `< 1 s`: dowód odrzucenia bez łączenia. `.Reconnect.cs:543` `CancelAfter(5 s)`. Zostają (macierz, ostatni wiersz).
- `MoonlightAppModeLoopTests.cs` -- `Fixture` na `MoonlightHostTests.Rig` (`:90`). `WaitFor` (`:134-146`, 10 s ściany, `Thread.Sleep(5)`) → strażnik 30 s. `AdvanceUntil` (`:149-162`, 20 s ściany, krok 100 ms) → limit czasu sztucznego (warunek zależy od sztucznego zegara). Test DW-466: `A_swap_of_the_qt_and_sdl_windows...` (`:62`).
- `MoonlightQuitLoopTests.cs` -- `Fixture` (`:130`, `Rig` `:139`). `WaitFor` (`:193`, 10 s) → strażnik. `AdvanceUntil` (`:208`, 20 s ściany) → limit czasu sztucznego; test `:54` potrzebuje 35 s czasu sztucznego, więc limit nie krótszy niż `Rig.AdvanceLimit`. 4 wywołania (`:40`, `:66`, `:92`, `:119`).
- `MoonlightFailedStartLoopTests.cs` -- `WaitFor` (`:158`, 10 s) → strażnik. `AdvanceUntil(done, limit)` (`:177`): przesuwa zegar do `limit`, potem czeka na zegarze ściany (20 s), żeby wątek hosta skończył; zostaje sztuczny limit, a część ściany → strażnik 30 s.
- `NativeAppLoopTests.cs` -- `Fixture` na `NativeAppHostTests.Rig`. `WaitFor` (`:125`, 10 s) → strażnik. `AdvanceUntil(done, limit)` (`:144`, ten sam kształt co FailedStart, 20 s) → strażnik 30 s dla części ściany. `rig.ImagePathsEntered.Wait(TimeSpan.FromSeconds(10), ...)` (`:37`) → strażnik.
- `NativeAppHostTests.cs` -- własny `Rig` (`:770`), `Wait` 10 s (`:26`), bez szwu `WallClock`. `WaitLog` (`:917`), `WaitPosted` (`:931`), `WaitCompleted` (`:962`) → strażnik 30 s z szwem zegara. `AdvanceUntil(Func<bool>)` (`:946`, 10 s ściany, krok 100 ms) → limit czasu sztucznego jak w Moonlight `Rig` (8 wywołań: `:92`, `:155`, `:177`, `:196`, `:233`, `:251`, `:290`, `:308`, oraz przez `HostSessionRaceTests`). Domyślny limit ustal z najdłuższego budżetu hosta natywnego, którego te testy potrzebują (z zapasem, jak „3 × StopBudget” w Moonlight); zapisz go. `ImagePathsEntered.Wait(Wait, Ct)` (`:690`, `:713`) → strażnik. `ReleaseImagePaths.Wait(Wait)` w szwie (`:1000`): sprawdź, że każdy test, który blokuje szew, zwalnia go (`:694`, `:716`); wtedy strażnik 30 s, inaczej zostaje 10 s z powodem.
- `HostSessionRaceTests.cs` -- `NativeWorld.WaitStopInProgress` (`:236-244`, 10 s ściany) → strażnik. `MoonlightWorld.WaitStopInProgress` (`:289`) = `rig.WaitLog` (strażnik z `Rig`). `AdvanceUntil` obu światów (`:230`, `:279`) deleguje do rigów.
- `tools/check-checks-module.ps1` -- przypadki Edge headless w `Invoke-EdgeHeadlessCases` (`:382-469`), lista `$edgeHeadlessCases` (`:208-209`, nazwy bez zmian). DW-470: `:436-439` (`$otherMs -lt 1000`, nawigacja na `https://other.mediastation.invalid/`). `Invoke-LiveCdp` (`:414-430`, limit tokenu 30 s). Interceptor: `Start-FetchInterceptor -DelayMs 1500` (`:407`), plik holds (`Read-FetchHolds`, `:440`), `Get-FetchHoldProblems` (`:441`). Wzór przypadków czystych z udawanymi rekordami: `New-Hold` i `fetch-hold-problems-*` (`:2100-2115`), `fetch-paused-action-continue-another-origin` (`:1885-1900`). Wynik przypadku: `Report -Name ... -Ok ...` (`:214-218`). Druga granica ściany `wait-held` (`:1336`, `< 10 s` przy oczekiwaniu 0 min) zostaje: mierzy brak czekania, zapas duży, poza zakresem DW-470.
- `tools/MediaStation.Checks.psm1:1186-1309` -- tylko do czytania: `Get-FetchPausedAction`, interceptor. Rekord holds powstaje po odpowiedzi na `continueRequest`/`fulfillRequest` (`:1276-1285`). Interceptor nie ma ścieżki „wstrzymaj, potem kontynuuj”: wstrzymanie kończy `fulfillRequest` (nawigacja bez błędu) albo brak odpowiedzi.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-434 (`:4585`), DW-463 (`:4928`), DW-466 (`:4960`), DW-470 (`:4997`): `status` i linia `Update`.
- Poza zakresem (pliki spoza listy ticketu; zostają, lista do nowego wpisu DW): `tests/MediaStation.App.Tests/ApplyVersionRequestWatcherTests.cs:42` (10 s), `MessageOnlyWindow.cs:49`, `OskWindowHarnessTests.cs:419`, `:435` (5 s), `PowerNotificationsHarnessTests.cs:282` (5 s), `ApplyVersionModeTests.cs:82` (10 s), `SystemEventsDisplayChangeSourceTests.cs:54`, `WindowManagerProbeHarnessTests.cs:34` (5 s), `tests/MediaStation.Core.Tests/OrchestratorLoopTests.cs:2188` (10 s), `OrchestratorLoopAdoptionWindowTests.cs:21` (10 s), `SupervisorRunTests.cs:522` (`Patience`).
- Regex DW-434 (`deadline[^\n]*\n(?:[^\n]*\n){0,8}?[^\n]*Time\.Advance\(`) daje fałszywe trafienia w nazwach i komentarzach rodziny `BrowserHostTests` (`.Cdp.cs:248`, `:268`, `:489`, `:503`, `.DocumentReload.cs:358`, `.ForeignDocument.cs:1025`, `.Reconnect.cs:137`, `.Smoke.cs:286`, `:432`, `.Transport.cs:680`) i w `MoonlightHostTests.cs:2576` (termin czasu sztucznego). Do grepu w planie użyj wzoru z `UtcNow` (Verification).

## Tasks & Acceptance

**Execution:**
- [x] Zapisz `baseline_revision` (pełny SHA z `git rev-parse HEAD`) przed pierwszą zmianą kodu.
- [x] `tests/MediaStation.Core.Tests/TestWait.cs` (nowy, nazwa do wyboru Deva) -- jedna stała strażnika zawieszenia (30 s) i wspólne pętle: czekanie na zegarze ściany z szwem `Func<DateTime>` (wersja sync i async) oraz przesuwanie sztucznego zegara do limitu czasu sztucznego -- jedno miejsce limitu i jeden test ujemny na pętlę zamiast kopii w każdej klasie.
- [x] `tests/MediaStation.Core.Tests/TestWaitTests.cs` (nowy) -- testy ujemne wspólnych pętli: warunek `() => false` kończy pętlę ściany błędem przy szwie, który skacze ponad strażnika (test trwa < 1 s); pętla sztucznego zegara kończy się po `limit` czasu sztucznego i zegar przesunął się dokładnie o `limit`; pętla sztucznego zegara przesuwa cały odcinek na „wolnej maszynie” (szew skacze o 1 s na odczyt) -- wymaganie (2) ticketu.
- [x] `MoonlightHostTests.cs` -- `Wait` → strażnik 30 s (ze wspólnej stałej); `Rig.WaitLog`/`WaitPosted`/`WaitCompleted` i pętle `:492`, `:1414`, `:1804` przez wspólne pętle albo na stałej; `WaitLog_fails_when_the_wall_clock_of_the_rig_passes_its_limit`: skok szwu większy niż strażnik (nazwa testu bez zmian) -- DW-463 (do 19 s pod obciążeniem).
- [x] `BrowserHostTests.cs` -- `Wait` → strażnik 30 s; `Eventually` przez wspólną pętlę ściany -- DW-463; obejmuje wszystkie pomocniki rodziny, `WaitAsync(Wait)` i `.Stop.cs:170/175`.
- [x] `BrowserHostTests.Cdp.cs:339-343`, `BrowserHostTests.Restart.cs:358-362` -- pętla 40 kroków: przed każdym krokiem czekaj (strażnik ściany) na zarejestrowaną sondę hosta (`h.Time.HasTimerDueAt(now + 100 ms)`) albo na fakt, potem przesuń 100 ms; limit 4 s czasu sztucznego zostaje -- koniec pętli nie zależy od szybkości puli wątków.
- [x] `MoonlightAppModeLoopTests.cs`, `MoonlightQuitLoopTests.cs` -- `WaitFor` → wspólna pętla ściany (strażnik 30 s); `AdvanceUntil` → limit czasu sztucznego (domyślnie `MoonlightHostTests.Rig.AdvanceLimit`) -- DW-466, DW-434.
- [x] `MoonlightFailedStartLoopTests.cs`, `NativeAppLoopTests.cs` -- `WaitFor` → wspólna pętla ściany; w `AdvanceUntil(done, limit)` część po zamrożeniu zegara → strażnik 30 s; `NativeAppLoopTests.cs:37` → strażnik -- DW-434.
- [x] `NativeAppHostTests.cs` -- `Rig`: szew `WallClock`, `Wait` → strażnik 30 s dla `WaitLog`/`WaitPosted`/`WaitCompleted`/`ImagePathsEntered`; `AdvanceUntil(done, limit?)` z limitem czasu sztucznego (`AdvanceLimit` z najdłuższego budżetu hosta natywnego, zapisany w Implementation Notes); `ReleaseImagePaths.Wait` wg Code Map; nowy test ujemny `AdvanceUntil_fails_with_an_assertion_after_its_fake_time_limit` (nowa nazwa w tej klasie) -- DW-434.
- [x] `HostSessionRaceTests.cs` -- `NativeWorld.WaitStopInProgress` przez wspólną pętlę ściany -- DW-463.
- [x] `tools/check-checks-module.ps1` -- reguła czysta (funkcja w skrypcie) dla przypadku DW-470: dostaje odpowiedź nawigacji, rekordy holds i origin; zwraca problemy dla: braku odpowiedzi, pustego `errorText`, rekordu `hold` (albo dowolnego rekordu) o URL innego originu. Przypadek `fetch-interceptor-live-lets-another-origin-through` używa reguły zamiast `$otherMs -lt 1000` (`otherMs` zostaje tylko w szczegółach). Nowe przypadki czyste (nowe nazwy, np. `other-origin-rule-*`) dowodzą czerwieni: rekord `hold` innego originu, pusty `errorText`, brak odpowiedzi; jeden przypadek zielony: wolny NXDOMAIN bez rekordu -- DW-470, wymaganie (4).
- [x] Biegi pod obciążeniem (komenda w Verification), 5 biegów, wynik i czasy w Implementation Notes; gdy pozostawiona granica (macierz, ostatni wiersz) jest czerwona, popraw ją wg macierzy i powtórz 5 biegów.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-463, DW-466, DW-470, DW-434: `status: done` z datą dnia zmiany (format `YYYY-MM-DD`, jak `done 2026-12-04` w DW-420) i linia `Update` z tą datą, `(auto), Dev 5.2, ran on ALDER (B760 Pro RS/D4, Windows 11 Home): ...` z commitem i wynikiem; nowy wpis `### DW-NEW-5.2-1: ...` (severity low, owner `backlog`) z listą miejsc poza zakresem z Code Map -- zamyka część „sprawdzić inne klasy” z DW-463.
- [x] W Implementation Notes: lista przejrzanych miejsc (zmienione / zostawione z powodem / delegacja do pomocnika z testem ujemnym) i wynik grepu z Verification.

**Acceptance Criteria:**
- Given gałąź po zmianie, when `rg` z Verification przeszukuje zmienione pliki, then w zmienionych miejscach nie ma limitu zegara ściany krótszego niż 30 s, a każde trafienie to wspólna stała strażnika albo miejsce z listy „zostawione z powodem”.
- Given warunek, który nigdy się nie spełni, when test ujemny woła każdą zmienioną pętlę (bezpośrednio albo przez pomocnik, który do niej deleguje), then test kończy się błędem z nazwą warunku w mniej niż 2 s czasu ściany.
- Given 40 procesów pętli CPU na ALDER, when zmienione klasy biegną 5 razy, then każdy bieg kończy się kodem 0, a plan ma czas i liczbę testów każdego biegu.
- Given `tools/check-checks-module.ps1 -NoDesktop` w `powershell.exe` i w `pwsh`, when biegnie, then oba biegi kończą się kodem 0, przypadek `fetch-interceptor-live-lets-another-origin-through` ma `CASE PASS`, a nowe przypadki ujemne reguły mają `CASE PASS` (reguła zwraca problem dla wstrzymanego żądania).
- Given gałąź po zmianie, when biegnie `dotnet test --filter "Category!=Desktop"` i `tools/run-gates.ps1 -Ref 5.2`, then oba są zielone, a log bramki kończy się `GATE PASS`.
- Given `deferred-work.md`, when Dev kończy, then DW-463, DW-466, DW-470 i DW-434 mają `status: done` i linię `Update` z wynikiem, a `DW-NEW-5.2-1` istnieje.

## Implementation Notes

Dev 5.2, 2026-12-11 (auto), ran on ALDER (B760 Pro RS/D4, Windows 11 Home, 20 rdzeni logicznych). Commity kodu: `4dbdaca5bd71701854297f4817edde5983b8d1d6` i poprawki po przeglądzie `1e485bbaaf3bb34e26393832f408e994da8622ad` (baza `8041c296a50c8eb8866b9042018e8f1015d47fab`).

**Co powstało.** `tests/MediaStation.Core.Tests/TestWait.cs`: stała `HangGuard` (30 s, jedno miejsce limitu zegara ściany), `FakeStep` (100 ms) i pięć pętli: `UntilAsync` i `Until` (czekanie na pracę wątków, szew `Func<DateTime>`), `AdvanceUntilAsync` i `AdvanceUntil` (limit czasu sztucznego, wzór `Rig.AdvanceUntil` z DW-420), `AdvanceUntilLimit` (zegar staje przed limitem, potem tylko strażnik ściany; dla klas, które muszą zatrzymać zegar przed terminem `Starting`). `TestWaitTests.cs`: 8 testów ujemnych (nowe nazwy).

**Decyzje (auto).**
- Pętle klas `*LoopTests` kończą się teraz `Assert.Fail` (`FailException`) zamiast `TimeoutException`; żaden test nie łapie `TimeoutException` (grep).
- `NativeAppHostTests.Rig.AdvanceLimit` = 1 min czasu sztucznego: 3 × najdłuższy budżet hosta natywnego (okno 20 s, `HostWindow.Timeout` obcina do 20 s; zatrzymanie 5 s + 5 s). Moonlight zostaje przy 2 min (`Rig.AdvanceLimit`).
- `NativeAppHostTests.Rig` dostał szew `WallClock` (jak Moonlight) i `AdvanceUntil(done, limit?)`; `HostSessionRaceTests.NativeWorld.WaitStopInProgress` używa tego szwu.
- `ReleaseImagePaths.Wait(Wait)` w szwie i `ReleaseProcessListing.Wait(Wait)`: każdy test, który blokuje szew, zwalnia go jawnie (`NativeAppHostTests` `:694`, `:716`; `NativeAppLoopTests` `:41` i `Dispose`; `MoonlightHostTests` `:2196`), więc strażnik 30 s działa tylko przy awarii testu.
- Pętle 40 kroków (`BrowserHostTests.Cdp.cs`, `.Restart.cs`): przed każdym krokiem 100 ms test czeka (`Eventually`, strażnik 30 s) na timer hosta na `now + 100 ms` (`HasTimerDueAt`) albo na fakt; limit 40 kroków = 4 s czasu sztucznego zostaje.
- `WaitLog_fails_when_the_wall_clock_of_the_rig_passes_its_limit`: skok szwu = `Wait + 1 s` (nie stałe 30 s), więc test zależy od strażnika, nie od liczby.

**Lista przejrzanych miejsc.**
- Zmienione, limit ściany ≥ 30 s z jednej stałej: `BrowserHostTests.Wait` i `Eventually` (z nimi `Harness.WaitPosted/WaitSessionReady/WaitLog`, `J4Pump.Feed`, `Drop`, `Adopt`, `StepToAttempt`, pomocniki `.DocumentReload`, `.Transport`, `.Osk`, `.Pause`, `.Smoke`, `.AdoptionProbe`, `.ForeignDocument`, `.Renew`, `.TrustedKeys`, `.Restart`), `WaitAsync(Wait, Ct)` (`.Cdp.cs:99`, `.Reconnect.cs:566-567`, `.Smoke.cs` 11 miejsc) i `Wait(Wait, Ct)` (`.Stop.cs:170`, `:175`); `MoonlightHostTests` (`Wait`, `Rig.WaitLog/WaitPosted/WaitCompleted`, `SpinUntil`, odczyt widoczności, `ProbeAndSettle`, `ProcessListingEntered/ReleaseProcessListing`); `NativeAppHostTests` (`Rig.WaitLog/WaitPosted/WaitCompleted`, `ImagePathsEntered`, `ReleaseImagePaths`); `HostSessionRaceTests.NativeWorld.WaitStopInProgress`; `MoonlightAppModeLoopTests`, `MoonlightQuitLoopTests`, `MoonlightFailedStartLoopTests`, `NativeAppLoopTests` (`WaitFor`, `AdvanceUntil`, `ImagePathsEntered.Wait`).
- Zmienione na limit czasu sztucznego: `MoonlightHostTests.Rig.AdvanceUntil` (deleguje do `TestWait`), `NativeAppHostTests.Rig.AdvanceUntil`, `Fixture.AdvanceUntil` w `MoonlightAppModeLoopTests` i `MoonlightQuitLoopTests`; `AdvanceUntilLimit` w `MoonlightFailedStartLoopTests` i `NativeAppLoopTests` (część ściany = strażnik 30 s).
- Zostawione z powodem: `BrowserHostTests.Reconnect.cs:527-532` (`< 1 s`, dowód odrzucenia bez łączenia: zachowanie produktu, zielone w 5 biegach pod obciążeniem); `BrowserHostTests.Cdp.cs:221-227` (`CancelAfter(1 s)` i `< 8 s`, dowód, że łączenie respektuje anulowanie; zielone pod obciążeniem); `BrowserHostTests.Reconnect.cs:543` (`CancelAfter(5 s)` przerywa tylko próbę połączenia z zamkniętym portem; wynik `null` jest taki sam z anulowaniem i bez); stałe `Task.Delay(20-300)` po `Settled` i w `Thread.Sleep(200)` to czas ustalania, nie limity; `Task.Delay(Timeout.InfiniteTimeSpan, token)` to wstrzymanie fałszywego łącznika; asercje na czasie sztucznym (`Elapsed < X` po `Time.GetUtcNow()`) bez zmian (zachowanie produktu).
- Poza zakresem (lista w `DW-NEW-5.2-1`, severity low): `MediaStation.App.Tests` (7 plików) i `OrchestratorLoopTests.cs:2188`, `OrchestratorLoopAdoptionWindowTests.cs:21`, `SupervisorRunTests.cs:522`.

**Wynik grepu z Verification** (`rg` na zmienionych plikach, wzór `UtcNow\s*\+|UtcNow\.Add(Seconds|Milliseconds)|FromSeconds\((1?\d|2\d)\)`): każde trafienie to albo wartość czasu sztucznego (`Time.Advance`, `AdvanceFor`, konstruktor `Rig`, asercje `Elapsed`), albo miejsce „zostawione z powodem” powyżej, albo `TimeSpan.FromSeconds(1)` jako skok szwu lub limit testu ujemnego w `TestWaitTests`/`MoonlightHostTests`/`NativeAppHostTests`. Limit zegara ściany wspólnych pętli to `now() + HangGuard` w `TestWait.cs` (30 s). Żaden limit zegara ściany w zmienionych miejscach nie jest krótszy niż 30 s. Dodatkowy grep zegara ściany (`DateTime.UtcNow|CancelAfter|.Wait(|WaitAsync(|Thread.Sleep|Task.Delay(`) potwierdza listę wyżej.

**Mapa wymagań macierzy I/O na testy.**
- Wolna maszyna, warunek się spełnia: 5 biegów pod obciążeniem (niżej).
- Pomocnik sztucznego zegara, warunek nigdy: `TestWaitTests.AdvanceUntilAsync_fails_after_its_fake_time_limit_and_moves_the_clock_by_exactly_the_limit`, `AdvanceUntil_fails_...`, `MoonlightHostTests.AdvanceUntil_fails_with_an_assertion_after_its_fake_time_limit`, `NativeAppHostTests.AdvanceUntil_fails_with_an_assertion_after_its_fake_time_limit`; `AdvanceUntilLimit_stops_the_clock_before_its_limit_and_fails_on_the_wall_clock_when_the_condition_never_holds` (klasy `FailedStart` i `NativeAppLoop`); `AdvanceUntil_moves_the_whole_span_on_a_slow_machine`.
- Pomocnik zegara ściany, warunek nigdy: `TestWaitTests.UntilAsync_fails_with_the_name_of_the_condition_when_the_wall_clock_passes_the_guard`, `Until_fails_...`, `MoonlightHostTests.WaitLog_fails_when_the_wall_clock_of_the_rig_passes_its_limit`, `NativeAppHostTests.WaitPosted_fails_when_the_wall_clock_of_the_rig_passes_its_limit`; wszystkie pomocniki rodziny delegują do `TestWait.UntilAsync`/`Until`.
- DW-470: `other-origin-rule-accepts-an-error-reply-and-no-record-of-the-origin` (zielony), `other-origin-rule-refuses-a-held-request`, `-a-continued-request`, `-an-empty-error-text`, `-no-answer`, `-a-cdp-error` (czerwień dla wstrzymanego żądania, odpowiedzi bez błędu, braku odpowiedzi i błędu CDP).
- Górne granice produktu (`Reconnect.cs:532`, `Cdp.cs:227`): zielone w 5 biegach pod obciążeniem, bez zmian.

**Biegi pod obciążeniem** (40 procesów `pwsh` z pustą pętlą, komenda z Verification, commit `1e485bba` po poprawkach z przeglądu, filtr klas z ticketu; logi `%TEMP%\mediastation-briefs\5.2-dev-load-<k>.log`):

| Bieg | Kod | Czas | Testy | Czerwone |
|------|-----|------|-------|----------|
| 1 | 0 | 105 s | 1191 | 0 |
| 2 | 0 | 108 s | 1191 | 0 |
| 3 | 0 | 104 s | 1191 | 0 |
| 4 | 0 | 105 s | 1191 | 0 |
| 5 | 0 | 104 s | 1191 | 0 |

Bez obciążenia ten sam filtr: kod 0, 102 s, 1191 testów (`5.2-dev-test-1.log`). Pełny `dotnet test --filter "Category!=Desktop"`: kod 0, 191 s, `5.2-dev-test-2.log` (6387 testów w ostatnim podsumowaniu, 0 czerwonych). Czerwone testy: brak.

**Zaskoczenia.** (1) Pierwsza próba konwersji nowych plików na CRLF zapisała puste pliki `TestWait.cs` i `TestWaitTests.cs` w korzeniu worktree (zła ścieżka robocza .NET); usunięte przed commitem, commit ich nie zawiera. (2) `tools/check-checks-module.ps1` nie wymaga zmiany listy przypadków: nowe przypadki reguły mają nowe nazwy poza `$edgeHeadlessCases`.

## Plan Change Log

## Review Triage Log

### 2026-12-11 — Review pass
- verdicts: 22 findings — high 0, medium 0, low 14, false 8, maybe-false 0
- findings:
  - `[false]` `[reject]` blind: pętle `TestWait.AdvanceUntil*` mogą wyprzedzić wątek hosta, więc test pada wcześniej niż dawny limit ściany — ticket każe użyć limitu czasu testowego jak `Rig.AdvanceUntil` z DW-420 (ten wzór biega w bramce od 2026-12-04); 5 biegów pod obciążeniem (5 × 1191 testów) i bramka na `1e485bba` zielone.
  - `[low]` `[patch]` blind: testy ujemne `TestWaitTests` mierzą czas ściany do 10 s — limit pętli sztucznego zegara obniżony do 1 s, granica do 2 s (AC 2).
  - `[low]` `[reject]` blind: test „strażnik nie krótszy niż 30 s” porównuje stałą z samą sobą — zamierzony pomnik wymagania (1); poprawka dodałaby tylko złożoność.
  - `[low]` `[patch]` blind: `WaitCompleted` w `MoonlightHostTests` sprawdza `CommandFailed` przed `CommandCompleted` — przywrócona dawna kolejność (Completed pierwszy).
  - `[false]` `[reject]` blind: `TimeoutException` zmieniony na `FailException` bez dowodu, że nikt go nie łapie — `grep TimeoutException` w `tests/` trafia tylko w `OrchestratorLoopTests.cs:2193` (rzut, nie `catch`); klasy z listy nie łapią go.
  - `[false]` `[reject]` blind: DW-463/466 oznaczone `done`, choć „inne klasy” nie są zmienione — zakres ticketu wyłącza je z intencji (pliki z listy), a miejsca mają wpis `DW-NEW-5.2-1`.
  - `[low]` `[patch]` blind: wpis `DW-NEW-5.2-1` nie mówi, które pliki `App.Tests` mają ślad `Desktop` — dopisane (tylko `OskWindowHarnessTests`, `WindowManagerProbeHarnessTests`). Brak końcowego nowego wiersza pliku DW istniał wcześniej: odrzucone.
  - `[low]` `[patch]` blind: `Get-OtherOriginProblems` milczy przy nieparsowalnym originie i czyta `result.errorText` bez obsługi odpowiedzi z `error` — dodane dwa problemy i przypadek `other-origin-rule-refuses-a-cdp-error`.
  - `[low]` `[patch]` blind: nazwa przypadku `other-origin-rule-accepts-a-slow-name-lookup` sugeruje czas, którego reguła nie zna — zmieniona na `...-accepts-an-error-reply-and-no-record-of-the-origin`.
  - `[false]` `[reject]` blind: brak górnej granicy dla zawieszonego `Page.navigate` — `Invoke-LiveCdp` ma token 30 s, który rzuca wyjątek i daje `CASE FAIL fetch-interceptor-live`; wstrzymane żądanie kończy się też regułą.
  - `[low]` `[reject]` blind: zdublowane warianty sync i async w `TestWait` — dwie krótkie pętle, wspólny kod wymagałby `GetAwaiter().GetResult()` w testach wątkowych; niewarte złożoności.
  - `[low]` `[reject]` blind: drobne uwagi o dokumentacji (`AdvanceLimit` 1 min i 2 min bez wspólnej stałej, `HasTimerDueAt` po dokładnym terminie, 40 × 30 s strażnika) — każda ma opis w komentarzu albo kończy się głośnym błędem; brak nazwanej szkody.
  - `[false]` `[reject]` edge: `HasTimerDueAt(next)` może nigdy nie być prawdziwe w pętli 40 kroków — wtedy `Eventually` kończy się strażnikiem 30 s z komunikatem (głośna awaria); host rejestruje `Task.Delay(100 ms)` na `now + 100 ms`, jak w `StepToAttempt`; zielone w 5 biegach pod obciążeniem.
  - `[false]` `[reject]` edge: `TimerRecordingTime.CreateTimer` czyta zegar osobno przed `base.CreateTimer` — zegar przesuwa tylko wątek testu, który właśnie czeka na ten timer, więc odczyty nie rozjeżdżają się; kod sprzed ticketu.
  - `[false]` `[reject]` edge: pętle `AdvanceUntil*` wyprzedzają wolny wątek hosta (ten sam zarzut co pierwszy wiersz) — odrzucone z tym samym dowodem.
  - `[low]` `[patch]` edge: `WaitCompleted` — kolejność Completed/Failed (ten sam defekt co wyżej) — poprawione razem z nim.
  - `[false]` `[reject]` edge: `TimeoutException` → `FailException` (ten sam zarzut co wyżej) — odrzucone z tym samym dowodem.
  - `[low]` `[patch]` edge: AC 2 wymaga błędu w mniej niż 2 s, a testy pętli sztucznego zegara mierzą do 10 s — poprawione (limit 1 s, granica 2 s).
  - `[low]` `[patch]` edge: odpowiedź CDP z `error` bez `result` — dodany problem i przypadek (jak wyżej).
  - `[low]` `[reject]` intent-alignment: dowód ujemny leży na pomocnikach wspólnych (`TestWait`) i na wybranych pomocnikach klas, nie na każdym cienkim opakowaniu — wymaganie (2) dopuszcza delegację do pomocnika z testem ujemnym; lista w Implementation Notes.
  - `[low]` `[reject]` intent-alignment: czerwień DW-470 dowodzą przypadki czystej reguły, nie przypadek na żywym interceptorze — interceptor nie ma ścieżki „wstrzymaj i kontynuuj”, a żywe pozycje to `not-applicable` (live checks off); reguła jest wpięta w przypadek, który biegnie w obu edycjach (CASE PASS).
  - `[low]` `[reject]` intent-alignment: dowód biegów, bramki i grepu leży poza diffem — zamierzone (wymaganie: wynik w planie); tabela w `## Verification`.
## Design Notes

Dlaczego dwa rodzaje limitu: limit czasu sztucznego jest możliwy tylko wtedy, gdy pętla sama przesuwa sztuczny zegar (`AdvanceUntil`). Warunki `Eventually`/`WaitFor`/`WaitLog` czekają na wątki hosta (fakty, log, timery); ich czas zależy od puli wątków, więc jedyny limit to strażnik zawieszenia. Strażnik nie wydłuża zielonego biegu: pętla kończy się, gdy warunek się spełni.

Szkic wspólnej pętli (forma do wyboru Deva):

```csharp
internal static class TestWait
{
    public static readonly TimeSpan HangGuard = TimeSpan.FromSeconds(30);

    public static async Task Until(Func<bool> condition, string what, Func<DateTime>? wallClock = null, CancellationToken ct = default)
    {
        var now = wallClock ?? (() => DateTime.UtcNow);
        var deadline = now() + HangGuard;
        while (!condition())
        {
            if (now() > deadline) Assert.Fail($"Timed out waiting for {what}.");
            await Task.Delay(5, ct);
        }
    }
}
```

Pętla 40 kroków (`.Cdp.cs:339`): przesuwaj sztuczny zegar dopiero, gdy host ma zarejestrowaną sondę na `now + 100 ms` (`TimerRecordingTime.HasTimerDueAt`), jak robi `StepToAttempt`. Wtedy każdy krok daje jedną sondę, a 4 s czasu sztucznego to 40 sond niezależnie od obciążenia.

DW-470: interceptor nie ma ścieżki „wstrzymaj, potem kontynuuj” (`MediaStation.Checks.psm1:1292-1307`). Wstrzymane żądanie kończy się `fulfillRequest` (nawigacja bez błędu, pusty `errorText`) albo brakiem odpowiedzi (limit `Invoke-LiveCdp` 30 s). Rekord `hold` w pliku holds powstaje po odpowiedzi Edge na `fulfillRequest`, czyli przed końcem nawigacji. Dlatego zdarzenia (odpowiedź, `errorText`, rekordy) wystarczą bez czasu ściany.

## Verification

Maszyna: ALDER (host `ALDER`, płyta `B760 Pro RS/D4`, 20 rdzeni logicznych). Każdy pełny bieg testów: cały wynik do `%TEMP%\mediastation-briefs\5.2-dev-test-<k>.log` (albo ścieżki z briefu Deva); ścieżka i nazwy czerwonych testów w Implementation Notes. Każdą komendę zapisz z kodem wyjścia i commitem.

**Commands:**
- `dotnet build MediaStation.slnx` -- expected: kod 0, bez nowych ostrzeżeń.
- `dotnet test --project tests/MediaStation.Core.Tests --filter "(FullyQualifiedName~TestWaitTests|FullyQualifiedName~BrowserHostTests|FullyQualifiedName~MoonlightHostTests|FullyQualifiedName~MoonlightAppModeLoopTests|FullyQualifiedName~MoonlightQuitLoopTests|FullyQualifiedName~MoonlightFailedStartLoopTests|FullyQualifiedName~NativeAppHostTests|FullyQualifiedName~NativeAppLoopTests|FullyQualifiedName~HostSessionRaceTests)&Category!=Desktop"` -- expected: kod 0 (bez obciążenia).
- Obciążenie (PowerShell; `$filter` = filtr z komendy powyżej): `$load = 1..40 | ForEach-Object { Start-Process pwsh -ArgumentList '-NoProfile','-Command','while ($true) { }' -WindowStyle Hidden -PassThru }; try { 1..5 | ForEach-Object { $sw = [Diagnostics.Stopwatch]::StartNew(); dotnet test --project tests/MediaStation.Core.Tests --filter $filter *> "$env:TEMP\mediastation-briefs\5.2-dev-load-$_.log"; "run $_ exit=$LASTEXITCODE s=$([int]$sw.Elapsed.TotalSeconds)" } } finally { $load | Stop-Process -Force -ErrorAction SilentlyContinue }` -- expected: 5 × `exit=0`; czasy i liczby testów w Implementation Notes.
- `rg -n "UtcNow\s*\+|UtcNow\.Add(Seconds|Milliseconds)|FromSeconds\((1?\d|2\d)\)" tests/MediaStation.Core.Tests/BrowserHostTests*.cs tests/MediaStation.Core.Tests/Moonlight*Tests.cs tests/MediaStation.Core.Tests/NativeApp*Tests.cs tests/MediaStation.Core.Tests/HostSessionRaceTests.cs tests/MediaStation.Core.Tests/TestWait*.cs` -- expected: każde trafienie wyjaśnione w Implementation Notes (strażnik, czas sztuczny, granica zostawiona z powodem, czas nie-limitu).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` -- expected: kod 0, `CASE PASS fetch-interceptor-live-lets-another-origin-through`, `CASE PASS` nowych przypadków reguły.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- expected: jak wyżej.
- `dotnet test --filter "Category!=Desktop"` -- expected: kod 0.
- `tools/run-gates.ps1 -Ref 5.2` (w tle, limit co najmniej 45 min; około 23 min) -- expected: `GATE PASS`. `FAIL gate-mutex` = could-not-run, nie czerwień.

**Record of the commands (Dev 5.2, ran on ALDER (B760 Pro RS/D4), 2026-12-11):**

| Komenda | Kod | Commit | Wynik |
|---------|-----|--------|-------|
| `dotnet build MediaStation.slnx` | 0 | `4dbdaca5`, `1e485bba` | 0 błędów, bez nowych ostrzeżeń w zmienionych plikach |
| `dotnet test --project tests/MediaStation.Core.Tests --filter "(…klasy ticketu…)&Category!=Desktop"` (bez obciążenia) | 0 | `4dbdaca5` | 1191 testów, 0 czerwonych, 102 s; log `5.2-dev-test-1.log` |
| 5 biegów tego filtra pod 40 procesami pętli CPU | 5 × 0 | `1e485bba` | 5 × 1191 testów, 0 czerwonych, 104-108 s na bieg (pierwsza seria na `4dbdaca5`: te same wyniki); logi `5.2-dev-load-1..5.log` |
| `rg` z wzorem `UtcNow` (zmienione pliki) | 0 | `4dbdaca5` | trafienia wyjaśnione w Implementation Notes |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` | 0 | `1e485bba` | `CASE PASS` przypadku `fetch-interceptor-live-lets-another-origin-through` i 6 przypadków `other-origin-rule-*`, 70 s; log `5.2-dev-checks-ps51.log` |
| `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` | 0 | `1e485bba` | to samo, PowerShell 7.7.1; log `5.2-dev-checks-pwsh.log` |
| `dotnet test --filter "Category!=Desktop"` | 0 | `4dbdaca5` | 6387 testów, 0 czerwonych, 191 s; log `5.2-dev-test-2.log` |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 5.2` | 0 | `1e485bba` | `GATE PASS`: `DOTNET passed=6387 failed=0`, `CHECKS runs=14 failed=0`; około 27 min wraz z oczekiwaniem; log `5.2-dev-gate.log` |

Czerwone testy w żadnym biegu: brak. Pełne biegi `dotnet test` po poprawkach z przeglądu (`1e485bba` zmienia tylko `TestWaitTests` i jedną gałąź `WaitCompleted` w `MoonlightHostTests`) pokrywa bramka na `1e485bba` (`DOTNET passed=6387`).
**Live (not-applicable: live checks off):**
- Żywe checki `tools/check-*` (bez `-SelfTest`), aplikacja na UM760, Edge z oknem: `not-applicable`, powód `live checks off`. Ticket nie zmienia kodu produktu ani checków; odbiór epiki na UM760 robi użytkownik.

## Auto Run Result

Status: built (Dev 5.2, 2026-12-11, ran on ALDER (B760 Pro RS/D4)).

**Zmiana.** Nowy `TestWait` (jedna stała strażnika 30 s i wspólne pętle) i `TestWaitTests` (8 testów). Czekania na pracę wątków w `BrowserHostTests*`, `MoonlightHostTests`, `NativeAppHostTests`, `HostSessionRaceTests` i czterech klasach `*LoopTests` mają strażnika zegara ściany 30 s; pętle przesuwające sztuczny zegar kończą się limitem czasu testowego (`AdvanceUntilLimit` dla dwóch klas, które zatrzymują zegar przed terminem). Pętle 40 kroków w `.Cdp.cs` i `.Restart.cs` czekają na sondę hosta. `tools/check-checks-module.ps1`: reguła `Get-OtherOriginProblems` zamiast `otherMs -lt 1000` i 6 przypadków czystych `other-origin-rule-*`. `deferred-work.md`: DW-434, 463, 466, 470 `status: done 2026-12-11`, nowy `DW-NEW-5.2-1` (low, owner `backlog`).

**Pliki:** `tests/MediaStation.Core.Tests/TestWait.cs`, `TestWaitTests.cs` (nowe); `BrowserHostTests.cs`, `.Cdp.cs`, `.Restart.cs`, `MoonlightHostTests.cs`, `MoonlightAppModeLoopTests.cs`, `MoonlightQuitLoopTests.cs`, `MoonlightFailedStartLoopTests.cs`, `NativeAppHostTests.cs`, `NativeAppLoopTests.cs`, `HostSessionRaceTests.cs`; `tools/check-checks-module.ps1`; `_bmad-output/initiative-mediastation-mvp/deferred-work.md`. Commity: `4dbdaca5`, `1e485bba` (kod), `67070afa` (dokumenty), plus commit planu na końcu.

**Przegląd (thorough, 4 soczewki):** 22 uwagi: high 0, medium 0, low 14, false 8, maybe-false 0. Poprawione (patch, wszystkie low): kolejność w `WaitCompleted`, granice czasu testów ujemnych, reguła DW-470 (origin nieparsowalny, błąd CDP), nazwa przypadku, opis `DW-NEW-5.2-1`. Odrzucone z powodem: w `## Review Triage Log`. Odroczone: brak (żadna uwaga medium/high), `deferred: []` zgadza się z jednym wpisem `DW-NEW-5.2-1` o severity low.

**followup_review_recommended: false** (zero patchy high, zero medium).

**Weryfikacja:** tabela w `## Verification`; bramka `GATE PASS` na `1e485bba`; pozycje żywe `not-applicable` (live checks off).

**Ryzyka resztkowe:** miejsca z DW-NEW-5.2-1 mają nadal limity 5-10 s; limit czasu sztucznego 1-2 min wymaga, żeby wątek hosta nadążał krokami po 2-5 ms ściany (zielone w 5 biegach pod 40 procesami CPU).