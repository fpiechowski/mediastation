---
title: 'Deterministyczny test sondy Moonlight (A_probe_racing_a_start)'
type: bugfix
ticket: '15'
created: '2026-12-03'
status: ready-for-dev
baseline_revision: ''
route: full
route_source: pinned
risk: low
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

**Problem:** `MoonlightHostTests.A_probe_racing_a_start_gives_one_session_and_no_process_start` (`tests/MediaStation.Core.Tests/MoonlightHostTests.cs:1632-1665`) czeka na czas (`Task.Delay(20)` dwa razy, pętla `Task.Delay(2)` tylko na `CommandCompleted`) i robi `Stop` po wyścigu. Moonlight nie ma deterministycznego testu poprawki `424e2e0` (DW-395, wspólny `ProcessAppHost<TSession>`). Sonda planu (ran on ALDER, B760 Pro RS/D4, 2026-12-03) ustaliła przyczynę czerwieni z DW-415: to DW-395. Na kodzie sprzed `424e2e0` (plik `ProcessAppHost.cs` z `424e2e0^` w kopii roboczej, bez commitu) ten test był czerwony w 1 z 24 biegów (3 tury po 8 równolegle) z tym samym komunikatem co w DW-415: `The start did not complete.` w linii 1647. Na `0268d49` (z poprawką) ta sama konfiguracja dała 0 z 24. Obie czerwienie z DW-415 (merge check 2.2, bieg 3 z 5 ticketu 2.11) były przed merge 2.12 (`b7e0a2c`) na `master`. Zostaje wada testu: czeka na czas, a przy porażce startu czeka 15 s, zanim powie, co się stało.

**Approach:** Ten sam wzór co 2.12 dla Native, tylko w `MoonlightHostTests.cs`: (a) test wyścigu czeka na stan (fakt końcowy polecenia 1), bez `Task.Delay` i bez `Stop`; (b) nowy test z blokadą pierwszego listowania procesów (odpowiednik `BlockFirstImagePaths` z Native) przypina fallback, na którym opiera się poprawka. `src/` bez zmian (błąd produktu już naprawiony). DW-415 dostaje przyczynę i `status: done`.

## Boundaries & Constraints

**Always:** Kod i komentarze po angielsku; plan i wpis DW po polsku. Testy czekają na stan (fakt, zdarzenie), nie na czas; budżet `Wait` (10 s) zostaje tylko jako siatka bezpieczeństwa. Nowe elementy `Rig` są opt-in (domyślnie wyłączone), więc `MoonlightQuitLoopTests` i `MoonlightFailedStartLoopTests`, które używają `MoonlightHostTests.Rig`, nie zmieniają zachowania. `deferred-work.md` zachowuje CRLF. Commit po ścieżkach. Testy .NET tylko z filtrem `Category!=Desktop`.

**Never:** Zmiana `src/` (cofnięcie `424e2e0` tylko w kopii roboczej dla dowodu, potem `git checkout --`); zmiana `MoonlightQuitLoopTests.cs`, `MoonlightFailedStartLoopTests.cs`, `NativeAppHostTests.cs`; naprawa 21 miejsc z DW-420; `Stop` w testach wyścigu (DW-408 zostaje otwarty); edycja innych wpisów `deferred-work.md` niż DW-415; `Task.Delay` jako synchronizacja w dwóch testach ticketu; uruchamianie aplikacji, Edge, `tools/check-*`, testów `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Wyścig, dowolna kolejność wątków | `Client(LivePid)`, `Probe` i `Start(1)` w `Task.Run` | jeden `CommandCompleted(1)`; każdy `AppWindowAttached` równy `(AppId, LivePid + 1, LivePid, Adopted: true)`, ich liczba 1..2; `Starts`, `PostedCloses`, `QuitStarts` puste; brak `appLaunch`; klient żyje | `CommandFailed(1)` kończy czekanie od razu z listą faktów (dawny DW-395) |
| Sonda kończy się po `CommandCompleted(1)` | jak wyżej | asercje nadal prawdziwe: sonda nie startuje, nie zamyka, nie kończy polecenia, daje najwyżej jeden `AppWindowAttached` tego klienta | — |
| Start trzymany w listowaniu procesów, sonda adoptuje pierwsza | `BlockFirstProcessListing`, `Start(1)`, po wejściu startu `Probe`, potem zwolnienie | `Posted == [Attached(LivePid+1, LivePid, true), Attached(LivePid+1, LivePid, true), CommandCompleted(1)]`; `Starts`, `PostedCloses` puste; klient żyje | — |

</intent-contract>

## Code Map

- `tests/MediaStation.Core.Tests/MoonlightHostTests.cs:1632-1665` -- test wyścigu do przepisania (100 rund; `Task.Delay(2)` w 1648, `Task.Delay(20)` w 1651 i 1660, `Stop` w 1658). Komentarz `<summary>` mówi o „one quit on stop”: zmienić.
- `tests/MediaStation.Core.Tests/MoonlightHostTests.cs:1668-2150` -- `Rig` (używany też przez `MoonlightQuitLoopTests.cs:139` i `MoonlightFailedStartLoopTests.cs:124`). `ListProcesses` (1969-1978) już liczy `_listings` przez `Interlocked.Increment`: tu wstawić blokadę. `WaitPosted` (1924) i `WaitLog` (1910) to wzór czekania z `Wait`. `Client(pid)` (1880) daje proces i okno `pid + 1` klasy SDL. `Posted`, `Starts`, `PostedCloses`, `QuitStarts` już są.
- `tests/MediaStation.Core.Tests/MoonlightHostTests.cs:31, 33, 1231, 1233` -- `Wait` (10 s), `Ct`, `LivePid = 300`, `ProbeCommand()`.
- `tests/MediaStation.Core.Tests/NativeAppHostTests.cs:702-756` (wzór testów a i b), `:829-834` (`BlockFirstImagePaths`, `ImagePathsEntered`, `ReleaseImagePaths`), `:961-973` (`WaitCompleted`), `:994-1000` (blokada pierwszego wywołania). Tylko do czytania.
- `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs:189, 281-286` -- start woła `TryReportExisting` z `TryAdopt`, które woła `_processParents()`, potem `_processes()` (jedyne użycie `_processes`, linia 284). `ProbeCore` (145-166): `ProbeOwnSession`, potem to samo `TryAdopt`. Bez zmian.
- `src/MediaStation.App/Hosts/ProcessAppHost.cs:95-110, 134-140` -- `Start` i `Probe` biegną w `Task.Run`, więc blokada w rigu nie blokuje wątku testu. `:368-413` `TryReportExisting` (poprawka `424e2e0`, fallback 403-406). Bez zmian.
- `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj` -- źródła `src/MediaStation.App` są dołączone przez `Compile Include`, więc `dotnet build tests/MediaStation.Core.Tests` buduje cofnięty `ProcessAppHost.cs`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:4512-4519` -- DW-415 do zamknięcia; wzór linii `Update`: DW-414 (tuż wyżej).

## Tasks & Acceptance

**Execution:**
- [ ] `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` (`Rig`) -- dodać opt-in: `BlockFirstProcessListing` (bool), `ProcessListingEntered` i `ReleaseProcessListing` (`ManualResetEventSlim`); w `ListProcesses`: gdy flaga jest ustawiona i to pierwsze wywołanie (wartość z istniejącego `Interlocked.Increment`), ustawić `ProcessListingEntered` i czekać na `ReleaseProcessListing.Wait(Wait)`. Dodać `WaitCompleted(long cmdId)`: czeka na `CommandCompleted` o tym `cmdId`; gdy pojawi się `CommandFailed` o tym `cmdId` albo minie `Wait`, `Assert.Fail` z listą faktów -- daje odpowiednik seamu z Native i szybką, czytelną porażkę zamiast 15 s.
- [ ] `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` (test a) -- przepisać `A_probe_racing_a_start_gives_one_session_and_no_process_start`: 100 rund; `var client = rig.Client(LivePid)`; `Probe` i `Start(1)` w `Task.Run`, `Task.WhenAll`, `await rig.WaitCompleted(1)`; asercje z wiersza 1 macierzy (w tym `Assert.False(client.HasExited)`, `Assert.Empty(rig.QuitStarts)`); bez `Task.Delay`, bez `Stop`, bez własnej pętli z `deadline`. Nowy `<summary>` jak w Native (asercje prawdziwe przy każdej kolejności i przy sondzie, która skończy się później).
- [ ] `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` (test b) -- nowy `A_probe_that_adopts_while_a_start_is_searching_gives_the_start_that_session_and_no_process_start`: `new Rig { BlockFirstProcessListing = true }`, `Client(LivePid)`, `Start(1)`, `Assert.True(rig.ProcessListingEntered.Wait(Wait, Ct))`, `Probe(ProbeCommand())`, `await rig.WaitPosted(1)`, `ReleaseProcessListing.Set()`, `await rig.WaitCompleted(1)`; asercje z wiersza 3 macierzy.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- tylko DW-415: `status: done 2026-12-03` (data dnia zmiany) i linia `Update <data> (auto), Dev 2.15 (epic-bramka-i-ci), ran on <maszyna z komendy AGENTS.md>: zamknięte. Przyczyna ustalona: ...` z przyczyną z Intent (DW-395, czerwienie przed `b7e0a2c`, sonda planu 1 z 24 na `424e2e0^` i 0 z 24 na `0268d49`), commitem testów i dowodem (kody biegów klasy i pełnych biegów). Zachować CRLF.

**Acceptance Criteria:**
- Given gałąź ticketu, when klasa `MoonlightHostTests` biegnie 5 razy bez zmiany kodu między biegami, then każdy bieg ma kod 0; plan ma 5 kodów i commit.
- Given gałąź ticketu, when pełny `dotnet test MediaStation.slnx --filter "Category!=Desktop"` biegnie 5 razy z rzędu bez zmiany kodu, then każdy bieg ma kod 0; plan ma 5 kodów, ścieżki logów i nazwę każdego czerwonego testu z jego DW (np. DW-420).
- Given diff testów ticketu, when czytam dwa testy ticketu, then nie mają `Task.Delay` ani `Stop`, a czekają na fakt (`WaitCompleted`, `WaitPosted`, `ProcessListingEntered`).
- Given `ProcessAppHost.cs` z `424e2e0^` w kopii roboczej (bez commitu), when biegną test (b) i stres testu (a), then plan zapisuje wynik każdego z kodem i komunikatem, a `git status` po przywróceniu pliku jest czysty (uzasadnienie w Design Notes).
- Given diff gałęzi względem `0268d494a17798d3366493ba2077636cb5159003`, when czytam `git diff --stat`, then zmienione są tylko `MoonlightHostTests.cs`, `deferred-work.md` i ten plan.
- Given `deferred-work.md`, when czytam DW-415, then ma przyczynę, commit testów, `status: done` z datą i linię `Update`; inne wpisy bez zmian.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

**Czerwień na starej logice (Verify 3).** Deterministycznej czerwieni na kodzie sprzed `424e2e0` nie da się wymusić istniejącym interfejsem. Stara szczelina leżała między dwoma odczytami mapy sesji w `TryReportExisting`: `ReportAdoptedSession` (sesji brak, wyjście bez wywołania rigu) i `lock { ContainsKey }`. Między nimi nie ma żadnego seamu (procesy, okna, czas, log), a `_gate` jest prywatny. Ten sam wniosek ma plan 2.12 dla Native. Test (b) przypina fallback (linie 403-406), który istniał przed poprawką, więc na `424e2e0^` też jest zielony: dowodzi drogi, na której stoi poprawka, nie samej szczeliny. Dowód przez istniejący interfejs: test (a) pod stresem. Sonda planu: stary test na `424e2e0^` 1 z 24 czerwony (`The start did not complete.`, linia 1647, log `%TEMP%\mediastation-briefs\2.15-plan-probe-old-stress-2-7.log`), 10 biegów pojedynczych zielonych (`2.15-plan-probe-old-<k>.log`); na `0268d49` 0 z 24 (`2.15-plan-probe-head-stress-<t>-<p>.log`). Dev powtarza stres z nowym testem (a): na `424e2e0^` oczekiwana czerwień w części biegów, teraz od razu z `CommandFailed 1` w liście faktów zamiast 15 s; 0 czerwonych nie łamie ticketu, ale zapisać je trzeba.

**Rig.** Ticket wyklucza „wspólnego pomocnika (rig)”, gdy zmienia go też ticket 13. `MoonlightHostTests.Rig` leży w pliku ticketu, a ticket 13 (2.13, `a510447`) zmienił tylko `MoonlightQuitLoopTests.cs` i jest scalony (`4fd920a`, przed bazą). Decision (2026-12-03 (auto), Plan 2.15): opt-in w `Rig` jest w zakresie; bez niego nie ma wariantu z blokadą, którego żąda ticket. Nazwa `BlockFirstProcessListing`, bo seam Moonlight to lista procesów z linią komend (`ListProcesses`), nie ścieżki obrazów z Native.

```csharp
var call = Interlocked.Increment(ref _listings);
if (BlockFirstProcessListing && call == 1)
{
    ProcessListingEntered.Set();
    ReleaseProcessListing.Wait(Wait);
}
```

## Verification

**Commands:** (z katalogu worktree; każdy wpis w `## Implementation Notes`: komenda, kod wyjścia, commit, maszyna)
- `dotnet build MediaStation.slnx` -- expected: kod 0, 0 błędów.
- `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~MoonlightHostTests&Category!=Desktop"`, 5 razy, bez zmiany kodu -- expected: kod 0 w każdym.
- Dowód starej logiki: `git show 424e2e0^:src/MediaStation.App/Hosts/ProcessAppHost.cs > src/MediaStation.App/Hosts/ProcessAppHost.cs`, `dotnet build tests/MediaStation.Core.Tests`; potem test (b) raz (`--no-build --filter "FullyQualifiedName~MoonlightHostTests.A_probe_that_adopts_while_a_start_is_searching&Category!=Desktop"`) i stres testu (a): 3 tury po 8 równolegle tego samego `dotnet test --no-build` z filtrem `FullyQualifiedName~MoonlightHostTests.A_probe_racing_a_start_gives_one_session_and_no_process_start&Category!=Desktop`; potem `git checkout -- src/MediaStation.App/Hosts/ProcessAppHost.cs` i `git status --short` -- expected: wynik (b) i liczba czerwonych biegów (a) z komunikatem zapisane; drzewo czyste.
- Stres testu (a) na gałęzi z poprawką, ta sama konfiguracja (po przebudowie) -- expected: 0 czerwonych z 24.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"`, 5 razy z rzędu bez zmiany kodu; całe wyjście biegu k do `%TEMP%\mediastation-briefs\2.15-dev-test-<k>.log` -- expected: kod 0 w każdym (wyjątek od reguły „raz”: cel ticketu); czerwony test innego DW nazwać z jego DW.
- `git diff --stat 0268d494a17798d3366493ba2077636cb5159003` -- expected: tylko pliki z kryterium diffu.

**Live (not-applicable: live checks off):**
- Sonda adopcji Moonlight w trakcie startu na żywym kliencie nie zamyka klienta i nie startuje drugiego -- `not-applicable`, powód `live checks off`; pokrywają to testy `MoonlightHostTests` i odbiór epiki na UM760.

## Auto Run Result

Status: ready-for-dev (Plan 2.15, 2026-12-03 (auto), ran on ALDER: komputer `ALDER`, płyta `B760 Pro RS/D4`). Baza worktree `0268d494a17798d3366493ba2077636cb5159003` sprawdzona (`git merge-base --is-ancestor`, kod 0). Zatrzymanie po planowaniu, zgodnie z poleceniem.

**Ustalenie:** czerwień z DW-415 to DW-395 (już naprawiony w `424e2e0`). Sonda planu na `ProcessAppHost.cs` z `424e2e0^` (kopia robocza, przywrócona, drzewo czyste): stary test wyścigu 10 z 10 pojedynczych biegów kod 0, stres 3 x 8 równolegle: 1 z 24 kod 2 (`The start did not complete.`, `MoonlightHostTests.cs:1647`). Na `0268d49` ten sam stres: 0 z 24. Logi: `%TEMP%\mediastation-briefs\2.15-plan-probe-*.log`. Pełnego `dotnet test` w planowaniu nie uruchamiano (brak logów `2.15-plan-test-<k>.log`).

**Decyzje (auto):** opt-in w `MoonlightHostTests.Rig` (`BlockFirstProcessListing`, `WaitCompleted`) jest w zakresie, bo ticket 13 nie zmienił rigu i jest scalony; Verify (3): deterministycznej czerwieni na starym kodzie nie da się wymusić (brak seamu między dwoma odczytami), dowodem jest stres testu (a) i test (b) przez istniejący interfejs (Design Notes). `src/` bez zmian.
