---
title: 'Deterministyczny test sondy Moonlight (A_probe_racing_a_start)'
type: bugfix
ticket: '15'
created: '2026-12-03'
status: built
baseline_revision: 'b307d312da45802ee35f9f966e4dbbd722ff824c'
route: full
route_source: pinned
risk: low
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

Dev 2.15, 2026-12-03 (auto), ran on ALDER (B760 Pro RS/D4, Windows 11 Home). Baza `0268d494a17798d3366493ba2077636cb5159003` jest przodkiem HEAD (`git merge-base --is-ancestor`, kod 0). Baseline planu `b307d312da45802ee35f9f966e4dbbd722ff824c`. Logi w `%TEMP%\mediastation-briefs\`.

**Pliki:** `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` (commit testów `fb5417f9003415689e3256c0576c0f8ae06bcae7`): `Rig.BlockFirstProcessListing`, `ProcessListingEntered`, `ReleaseProcessListing` (opt-in, domyślnie wyłączone, blokada pierwszego wywołania `ListProcesses`), `Rig.WaitCompleted(cmdId)` (czeka na `CommandCompleted`, `Assert.Fail` z listą faktów przy `CommandFailed` tego `cmdId` albo po `Wait`), przepisany `A_probe_racing_a_start_gives_one_session_and_no_process_start` (100 rund, bez `Task.Delay`, bez `Stop`, bez własnej pętli `deadline`), nowy `A_probe_that_adopts_while_a_start_is_searching_gives_the_start_that_session_and_no_process_start`. `deferred-work.md`: tylko DW-415 (`status: done 2026-12-03`, linia `Update`, CRLF zachowany). `src/` bez zmian.

**Komendy (kod wyjścia; commit):**

| Komenda | Kod | Commit |
|---|---|---|
| `dotnet build MediaStation.slnx` | 0, 0 błędów | zmiany testów przed `fb5417f` |
| `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~MoonlightHostTests&Category!=Desktop"` bieg 1, 2, 3, 4, 5 (logi `2.15-dev-class-<k>.log`) | 0, 0, 0, 0, 0 (98 testów w każdym, 0 nieudanych, 0 pominiętych) | `fb5417f` |
| Stary kod: `ProcessAppHost.cs` z `424e2e0^` w kopii roboczej, `dotnet build tests/MediaStation.Core.Tests` (kod 0), test (b) `--no-build` (log `2.15-dev-old-b.log`) | 0 (1 z 1 zielony; fallback istniał przed poprawką, Design Notes) | kopia robocza na `fb5417f`, bez commitu |
| Stary kod: stres testu (a) 3 tury po 8 równolegle `--no-build` (logi `2.15-dev-old-stress-<t>-<p>.log`) | 0 z 24 czerwonych (24 x kod 0); sonda planu miała 1 z 24 z `The start did not complete.` (linia 1647) | kopia robocza na `fb5417f`, bez commitu |
| `git checkout -- src/MediaStation.App/Hosts/ProcessAppHost.cs`, `git status --short` | 0; `src/` czyste | — |
| Gałąź z poprawką: stres testu (a) 3 x 8 po przebudowie (logi `2.15-dev-head-stress-<t>-<p>.log`) | 0 z 24 czerwonych (24 x kod 0) | `fb5417f` |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` bieg 1, 2, 3, 4, 5 (logi `2.15-dev-test-<k>.log`) | 0, 0, 0, 0, 0 (5887 testów, 0 nieudanych, 0 pominiętych w każdym); czerwonych testów brak, więc brak nazw i DW | `fb5417f` |

**Verify (3):** test (b) przypina fallback i jest zielony także na `424e2e0^`, więc nie jest czerwoną asercją na starej logice. Stara szczelina leży między dwoma odczytami mapy sesji bez żadnego seamu (Design Notes), a stres testu (a) na starym kodzie dał w tym biegu 0 z 24 czerwonych (w sondzie planu 1 z 24). Plan podaje powód i pokazuje test przez istniejący interfejs, jak wymaga ticket. Komunikat czerwonego biegu: sonda planu, `The start did not complete.`, linia 1647 starego testu (`%TEMP%\mediastation-briefs\2.15-plan-probe-old-stress-2-7.log`). Nowy test wyścigu w razie takiej porażki kończy się od razu z `CommandFailed 1` i listą faktów (nie po 15 s).

**Macierz I/O:** wiersz 1 i 2 pokrywa `A_probe_racing_a_start...` (bieg w klasie 5 z 5 i w pełnych biegach), wiersz 3 pokrywa test (b) (1 z 1 w każdym biegu klasy).

**Live (not-applicable: live checks off):** sonda adopcji Moonlight w trakcie startu na żywym kliencie -- `not-applicable`, powód `live checks off`.

**Review:** poprawka po przeglądzie dotyczy tylko DW-415 (zdanie o teście (b) na `424e2e0^`); kod testów po `fb5417f` bez zmian, więc pięć biegów klasy i pełnych zostaje ważne.

## Plan Change Log

## Review Triage Log

### 2026-12-03 — Review pass
- verdicts: 16 rows (findings with the same claim from several lenses share a row) — high 0, medium 1, low 9, false 4, maybe-false 2
- findings:
  - `[medium]` `[patch]` Blind: test (b) nie jest czerwony na `424e2e0^`; DW-415 sugeruje, że pilnuje poprawki (to samo: edge-case 4, verification-gap „Other” 3) — prawda: test (b) przeszedł na `424e2e0^` (kod 0), fallback istniał przed poprawką; zdanie w DW poprawione, wynik zapisany w Implementation Notes.
  - `[low]` `[reject]` Blind: test wyścigu stracił sprawdzenie „jedna sesja” przez `Stop` (to samo: edge-case 1, verification-gap główny, intent-alignment) — intent wyklucza `Stop` po wyścigu (DW-408 zostaje otwarty), a pokrycie `Stop` po adopcji ma osobne testy; guard `TryAdopt` poza zakresem intent.
  - `[low]` `[reject]` Blind: asercje czytają migawkę, sonda może jeszcze biec (to samo: intent-alignment) — asercje są prawdziwe przy każdej kolejności (dokumentuje `<summary>`), sonda nie ma sygnału końca w interfejsie; wzór jak w Native z 2.12; poprawka dodałaby nowy seam.
  - `[low]` `[reject]` Blind: test (b) ma mniej asercji niż stary (`appLaunch`, `QuitStarts`) — `Starts` i `PostedCloses` puste już wykluczają start i zamknięcie, a `QuitStarts` powstaje tylko po zamknięciu; wiersz 3 macierzy ich nie wymienia.
  - `[low]` `[reject]` Blind: zablokowane listowanie trwa `Wait` przy porażce testu, wynik `Wait` ignorowany (to samo: edge-case 3, verification-gap „Other” 2) — ten sam wzór ma Native (`NativeAppHostTests.cs:994-1000`); koszt to najwyżej 10 s przy czerwonym teście.
  - `[low]` `[reject]` Blind: `BlockFirstProcessListing` bez `volatile` — flaga jest ustawiana w inicjalizatorze przed startem wątków; nie ma ścieżki, na której ktoś ją zmienia później.
  - `[low]` `[reject]` Blind: `WaitCompleted` powiela `WaitPosted`/`WaitLog` — ta sama forma w Native; wspólny pomocnik poza zakresem (zmiana pomocnika Rig).
  - `[false]` `[reject]` Blind: wpis DW zamknięty przed końcem przeglądu, `lenses_ran` wypełnione, hash może się zestarzeć — status `done` wymaga Verify (5) ticketu; `lenses_ran` zapisuje protokół kroku 4; commit testów leży na gałęzi i jest scalany bez zmiany skrótu; styl wpisu jak DW-414.
  - `[low]` `[reject]` Edge: sonda połyka wyjątek (`ProbeSafe`), brak asercji na `LogLevel.Error` — nie pokazano ścieżki, na której sonda rzuca w tym scenariuszu; asercja mogłaby czerwienieć od dozwolonych błędów.
  - `[maybe-false]` `[reject]` Verification-gap: strażnik `TryAdopt` „pierwsza rejestracja wygrywa” nie jest przypięty testem po usunięciu ogona `Stop` — sprawdzenie wymagałoby `Stop` w teście (b); intent wyklucza `Stop` po wyścigu i nie wymaga pokrycia strażnika; luka pre-existing (ogon starego testu łapał ją tylko losowo); poza intent.
  - `[false]` `[reject]` Verification-gap „Other”: test (b) przypina fallback poprawnie — potwierdzenie, nie wada.
  - `[false]` `[reject]` Intent: seam `BlockFirstProcessListing` różni się od `BlockFirstImagePaths` — Moonlight listuje procesy z linią komend, nie ścieżki obrazów (Design Notes, Rig); intent mówi „wariant z blokadą” i „jak w 2.12”.
  - `[low]` `[patch]` Intent: DW mówi „przypina fallback”, a stres starego kodu nie dał czerwieni, brak wyniku (b) w DW — ten sam fakt co wiersz 1; zdanie o `424e2e0^` dopisane do DW-415.
  - `[maybe-false]` `[reject]` Intent: wiersz weryfikacji (3) bez czerwonej asercji w pierwszej gałęzi — ticket dopuszcza drugą gałąź (powód i test przez istniejący interfejs); plan i Implementation Notes ją podają.
  - `[false]` `[reject]` Intent: przyczyna czerwieni to DW-395, nie czas — zgodne z sondą planu; test zostaje poprawiony także za czekanie na czas.
  - `[low]` `[reject]` Intent: `WaitCompleted` używa `Task.Delay(5)` do odpytywania — to czekanie na stan z siatką bezpieczeństwa `Wait`, nie synchronizacja czasem testu; Verify (2) dotyczy ciał testów.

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

### Dev 2.15 (2026-12-03 (auto), ran on ALDER): built

Status: built.

**Zmiana:** test wyścigu sondy i startu Moonlight czeka na stan (`Rig.WaitCompleted`), bez `Task.Delay` i `Stop`; nowy test z `Rig.BlockFirstProcessListing` przypina fallback, na którym stoi poprawka `424e2e0`; DW-415 zamknięty z przyczyną (DW-395).

**Pliki:**
- `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` — opt-in w `Rig`, `WaitCompleted`, dwa testy (commit `fb5417f9003415689e3256c0576c0f8ae06bcae7`).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` — tylko DW-415: `status: done 2026-12-03` i `Update`.
- ten plan — Implementation Notes, Review Triage Log, ten wpis.

**Przegląd (4 soczewki: blind-hunter, edge-case-hunter, verification-gap, intent-alignment):** 16 wierszy: patch 2 (oba o tym samym: zdanie w DW-415 o teście (b) na `424e2e0^`; medium i low, bez zmiany kodu testów), odroczone 0, odrzucone 14 z powodami w Review Triage Log. Najważniejsze odrzucenia: ogon `Stop` w teście wyścigu (intent go wyklucza, DW-408 zostaje otwarty); migawka przy sondzie, która jeszcze biegnie (asercje prawdziwe przy każdej kolejności, brak seamu); `BlockFirstProcessListing` bez `volatile` i bez `finally` (ten sam wzór co Native).

**followup_review_recommended:** `false` (poprawiono 1 medium i 1 low z tego samego powodu; 0 high, mniej niż 2 medium).

**Weryfikacja (komendy, kody, commity w Implementation Notes):** `dotnet build MediaStation.slnx` kod 0; klasa `MoonlightHostTests` 5 z 5 kod 0 (98 testów); pełny `dotnet test MediaStation.slnx --filter "Category!=Desktop"` 5 z 5 kod 0 (5887 testów, 0 nieudanych, 0 pominiętych; logi `%TEMP%\mediastation-briefs\2.15-dev-test-<k>.log`); stres nowego testu (a) 3 x 8: 0 z 24 czerwonych; stary kod (`424e2e0^`): test (b) zielony, stres (a) 0 z 24 (sonda planu 1 z 24); `src/` po przywróceniu czysty. Punkty żywe: `not-applicable`, powód `live checks off`.

**Ryzyka resztkowe:** test (b) nie wykryje cofnięcia `424e2e0` (zielony także na starym kodzie; szczeliny nie da się wymusić istniejącym interfejsem). Strażnik `TryAdopt` „pierwsza rejestracja wygrywa” nie ma testu z `Stop` po adopcji (intent wyklucza `Stop` po wyścigu; DW-408 otwarty). DW-420 (21 miejsc) poza zakresem.
