---
title: 'Testy z wyczekiwaniem na zegarze ściany: limit czasu testowego (DW-463)'
type: chore
ticket: '2'
created: '2026-12-11'
status: ready-for-dev
baseline_revision: ''
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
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
- [ ] Zapisz `baseline_revision` (pełny SHA z `git rev-parse HEAD`) przed pierwszą zmianą kodu.
- [ ] `tests/MediaStation.Core.Tests/TestWait.cs` (nowy, nazwa do wyboru Deva) -- jedna stała strażnika zawieszenia (30 s) i wspólne pętle: czekanie na zegarze ściany z szwem `Func<DateTime>` (wersja sync i async) oraz przesuwanie sztucznego zegara do limitu czasu sztucznego -- jedno miejsce limitu i jeden test ujemny na pętlę zamiast kopii w każdej klasie.
- [ ] `tests/MediaStation.Core.Tests/TestWaitTests.cs` (nowy) -- testy ujemne wspólnych pętli: warunek `() => false` kończy pętlę ściany błędem przy szwie, który skacze ponad strażnika (test trwa < 1 s); pętla sztucznego zegara kończy się po `limit` czasu sztucznego i zegar przesunął się dokładnie o `limit`; pętla sztucznego zegara przesuwa cały odcinek na „wolnej maszynie” (szew skacze o 1 s na odczyt) -- wymaganie (2) ticketu.
- [ ] `MoonlightHostTests.cs` -- `Wait` → strażnik 30 s (ze wspólnej stałej); `Rig.WaitLog`/`WaitPosted`/`WaitCompleted` i pętle `:492`, `:1414`, `:1804` przez wspólne pętle albo na stałej; `WaitLog_fails_when_the_wall_clock_of_the_rig_passes_its_limit`: skok szwu większy niż strażnik (nazwa testu bez zmian) -- DW-463 (do 19 s pod obciążeniem).
- [ ] `BrowserHostTests.cs` -- `Wait` → strażnik 30 s; `Eventually` przez wspólną pętlę ściany -- DW-463; obejmuje wszystkie pomocniki rodziny, `WaitAsync(Wait)` i `.Stop.cs:170/175`.
- [ ] `BrowserHostTests.Cdp.cs:339-343`, `BrowserHostTests.Restart.cs:358-362` -- pętla 40 kroków: przed każdym krokiem czekaj (strażnik ściany) na zarejestrowaną sondę hosta (`h.Time.HasTimerDueAt(now + 100 ms)`) albo na fakt, potem przesuń 100 ms; limit 4 s czasu sztucznego zostaje -- koniec pętli nie zależy od szybkości puli wątków.
- [ ] `MoonlightAppModeLoopTests.cs`, `MoonlightQuitLoopTests.cs` -- `WaitFor` → wspólna pętla ściany (strażnik 30 s); `AdvanceUntil` → limit czasu sztucznego (domyślnie `MoonlightHostTests.Rig.AdvanceLimit`) -- DW-466, DW-434.
- [ ] `MoonlightFailedStartLoopTests.cs`, `NativeAppLoopTests.cs` -- `WaitFor` → wspólna pętla ściany; w `AdvanceUntil(done, limit)` część po zamrożeniu zegara → strażnik 30 s; `NativeAppLoopTests.cs:37` → strażnik -- DW-434.
- [ ] `NativeAppHostTests.cs` -- `Rig`: szew `WallClock`, `Wait` → strażnik 30 s dla `WaitLog`/`WaitPosted`/`WaitCompleted`/`ImagePathsEntered`; `AdvanceUntil(done, limit?)` z limitem czasu sztucznego (`AdvanceLimit` z najdłuższego budżetu hosta natywnego, zapisany w Implementation Notes); `ReleaseImagePaths.Wait` wg Code Map; nowy test ujemny `AdvanceUntil_fails_with_an_assertion_after_its_fake_time_limit` (nowa nazwa w tej klasie) -- DW-434.
- [ ] `HostSessionRaceTests.cs` -- `NativeWorld.WaitStopInProgress` przez wspólną pętlę ściany -- DW-463.
- [ ] `tools/check-checks-module.ps1` -- reguła czysta (funkcja w skrypcie) dla przypadku DW-470: dostaje odpowiedź nawigacji, rekordy holds i origin; zwraca problemy dla: braku odpowiedzi, pustego `errorText`, rekordu `hold` (albo dowolnego rekordu) o URL innego originu. Przypadek `fetch-interceptor-live-lets-another-origin-through` używa reguły zamiast `$otherMs -lt 1000` (`otherMs` zostaje tylko w szczegółach). Nowe przypadki czyste (nowe nazwy, np. `other-origin-rule-*`) dowodzą czerwieni: rekord `hold` innego originu, pusty `errorText`, brak odpowiedzi; jeden przypadek zielony: wolny NXDOMAIN bez rekordu -- DW-470, wymaganie (4).
- [ ] Biegi pod obciążeniem (komenda w Verification), 5 biegów, wynik i czasy w Implementation Notes; gdy pozostawiona granica (macierz, ostatni wiersz) jest czerwona, popraw ją wg macierzy i powtórz 5 biegów.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-463, DW-466, DW-470, DW-434: `status: done` z datą dnia zmiany (format `YYYY-MM-DD`, jak `done 2026-12-04` w DW-420) i linia `Update` z tą datą, `(auto), Dev 5.2, ran on ALDER (B760 Pro RS/D4, Windows 11 Home): ...` z commitem i wynikiem; nowy wpis `### DW-NEW-5.2-1: ...` (severity low, owner `backlog`) z listą miejsc poza zakresem z Code Map -- zamyka część „sprawdzić inne klasy” z DW-463.
- [ ] W Implementation Notes: lista przejrzanych miejsc (zmienione / zostawione z powodem / delegacja do pomocnika z testem ujemnym) i wynik grepu z Verification.

**Acceptance Criteria:**
- Given gałąź po zmianie, when `rg` z Verification przeszukuje zmienione pliki, then w zmienionych miejscach nie ma limitu zegara ściany krótszego niż 30 s, a każde trafienie to wspólna stała strażnika albo miejsce z listy „zostawione z powodem”.
- Given warunek, który nigdy się nie spełni, when test ujemny woła każdą zmienioną pętlę (bezpośrednio albo przez pomocnik, który do niej deleguje), then test kończy się błędem z nazwą warunku w mniej niż 2 s czasu ściany.
- Given 40 procesów pętli CPU na ALDER, when zmienione klasy biegną 5 razy, then każdy bieg kończy się kodem 0, a plan ma czas i liczbę testów każdego biegu.
- Given `tools/check-checks-module.ps1 -NoDesktop` w `powershell.exe` i w `pwsh`, when biegnie, then oba biegi kończą się kodem 0, przypadek `fetch-interceptor-live-lets-another-origin-through` ma `CASE PASS`, a nowe przypadki ujemne reguły mają `CASE PASS` (reguła zwraca problem dla wstrzymanego żądania).
- Given gałąź po zmianie, when biegnie `dotnet test --filter "Category!=Desktop"` i `tools/run-gates.ps1 -Ref 5.2`, then oba są zielone, a log bramki kończy się `GATE PASS`.
- Given `deferred-work.md`, when Dev kończy, then DW-463, DW-466, DW-470 i DW-434 mają `status: done` i linię `Update` z wynikiem, a `DW-NEW-5.2-1` istnieje.

## Implementation Notes

## Plan Change Log

## Review Triage Log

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

**Live (not-applicable: live checks off):**
- Żywe checki `tools/check-*` (bez `-SelfTest`), aplikacja na UM760, Edge z oknem: `not-applicable`, powód `live checks off`. Ticket nie zmienia kodu produktu ani checków; odbiór epiki na UM760 robi użytkownik.

## Auto Run Result

Status: ready-for-dev (halt after planning, 2026-12-11, Plan 5.2, ran on ALDER (B760 Pro RS/D4)). Testy nie biegły w tej sesji: plan tylko.
