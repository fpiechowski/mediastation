---
title: 'MoonlightQuitLoopTests czekają na wpis quit (wyścig DW-405)'
type: bugfix
ticket: '13'
created: '2026-12-03'
status: built
baseline_revision: '42a3b03ead747b7a944e0ef51900314dbfc292c3'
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

**Problem:** Cztery testy `MoonlightQuitLoopTests` wołają `AdvanceUntil` zaraz po `CloseApp` i `WaitForState(Stopping)`. `MoonlightHost` zatrzymuje sesję na wątku z puli (`Task.Run`), więc zegar testu może przesunąć się o kilka kroków po 0,1 s, zanim host odczyta `quitStartedAt`. Test `An_answer_in_the_quit_log_and_a_client_that_waits_for_quit_leave_stopping_after_about_a_second` był przez to czerwony w pełnej bramce (`stopped after 00:00:01.6000000`, granica `< 1.6 s`; DW-414).

**Approach:** Każdy z czterech testów czeka na wpis logu `moonlightQuit` przed `AdvanceUntil`, jak `2e3024d` w `MoonlightHostTests` (DW-405). Ten wpis host pisze po odczycie zegara i po starcie `quit`. Asercje zostają bez zmian. Wynik `grep` tego kształtu w innych klasach Moonlight idzie do planu; trafienia w `MoonlightHostTests.cs` idą do nowego wpisu DW.

## Boundaries & Constraints

**Always:**
- Zmieniasz tylko `tests/MediaStation.Core.Tests/MoonlightQuitLoopTests.cs`, wpis DW-414 (status i `Update`), jeden nowy wpis DW na końcu `deferred-work.md` i ten plan.
- Czekanie na wpis jest synchroniczne, jak reszta fixture (`Thread.Sleep`, bez `async`), z tym samym limitem 10 s co `WaitFor`.
- Testy .NET tylko z `--filter "Category!=Desktop"`. Pełny bieg każdej komendy zapisz w logu `%TEMP%\mediastation-briefs\2.13-<etap>-test-<k>.log` (etap i k z briefu sesji); ścieżkę i nazwę każdego czerwonego testu wpisz do `## Implementation Notes`.

**Never:**
- Nie luzuj asercji (granice `1.6 s`, `3 s`, `36 s`, `5 s` zostają).
- Nie edytuj `src/`, `MoonlightHostTests.cs` (własność ticketu 2.15, także jego `Rig` i `FakeProcess`), `AGENTS.md`, `_bmad/custom/*`, `.agents/skills/*`, `.nimbalyst/trackers/*`.
- Nie dodawaj cechy `Desktop` do klasy.
- Nie powtarzaj pełnej bramki po czerwieni; czerwony flaky test dostaje wpis DW (pierwszy wolny numer na `master`).
- Bez live checków (`tools/check-*` poza `-SelfTest`), bez aplikacji, bez Edge z oknem, nic na koncie Netflix.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Wątek `Stop` spóźniony | `CloseApp`, stan `Stopping` opublikowany, host jeszcze nie odczytał zegara | Test nie przesuwa zegara, aż w logu jest `moonlightQuit`; czas `took` liczony od tego samego punktu co host | Brak wpisu w 10 s: `TimeoutException` z listą wpisów logu |
| Odpowiedź hosta w logu `quit` (test linii 99) | `QuitAnswerAfter = 1 s`, `RootExitsWhenQuitEnds` | `1 s <= took < 1.6 s`, przyczyna `ProcessExited`, jeden `moonlightQuitAnswered` | Bez zmian asercji |
| Klient ignoruje `quit` i `WM_CLOSE` (test linii 52) | `QuitRootExitsAfter = null`, `IgnoreClose` | `35 s <= took < 36 s`, jeden kill, `moonlightQuitTimedOut` | Bez zmian asercji |

</intent-contract>

## Code Map

- `tests/MediaStation.Core.Tests/MoonlightQuitLoopTests.cs` -- jedyny plik kodu do zmiany. Wywołania `AdvanceUntil` w liniach 38, 62, 86, 111, każde po `Loop.Post(new CloseApp(AppId))` i `WaitForState(Stopping)`. Fixture ma synchroniczne `WaitFor(Func<bool>, string)` (linie 182-194, limit 10 s, `Thread.Sleep(5)`) i dostęp do `Rig.Log.Entries`. Dodaj do fixture metodę `WaitLog(string msg)` na `WaitFor` (`Rig.Log.Entries.Any(e => e.Msg == msg)`), wzór nazwy z `MoonlightHostTests.Rig.WaitLog` (linia 1910, ale tamta jest `async`; nie wołaj jej z testu synchronicznego).
- `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs:347-349` -- `quitStartedAt` i `clock` czytane przed `StartQuit`; wpis `moonlightQuit` (linia 528) host pisze po udanym `_startProcess`, czyli po odczycie zegara. Tylko do odczytu. We wszystkich czterech testach `quit` startuje (`QuitReturnsNull` domyślnie `false`, sesja ma okno i żywy korzeń), więc wpis zawsze się pojawia.
- `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs:506-510` -- `_dispatch` przed `_publish`: gdy test widzi `Stopping`, `StopApp` jest już w hoście, ale wątek z puli mógł jeszcze nie ruszyć. Tylko do odczytu.
- `tests/MediaStation.Core.Tests/MoonlightHostTests.cs:763-768` -- wzór poprawki `2e3024d` (komentarz + `await rig.WaitLog("moonlightQuit")` przed `AdvanceUntil`). Tylko do odczytu.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- wpis DW-414 (linia ok. 4502, `status: open`); wzór zamknięcia: `Update` w DW-405 (linia ok. 4426). Na `master` ostatni numer to DW-419 (sprawdzone 2026-12-03); nowy wpis bierze pierwszy wolny numer na `master` w chwili zapisu.
- `tools/run-gates.ps1` -- pełna bramka, `-Ref 2.13`, logi w `%TEMP%\mediastation-briefs\2.13-gate\`.

Wynik `grep` kształtu (planowanie, na `42a3b03`), komenda:
`rg -n -U '(new CloseApp|Port\.Stop)\([^\n]*\n(\s*[^\n]*WaitForState[^\n]*\n)?\s*(await )?(fixture|rig)\.Advance(Until|For)' tests/MediaStation.Core.Tests --glob '*Moonlight*.cs'`
- `MoonlightQuitLoopTests.cs`: 38, 62, 86, 111 (4 trafienia, naprawia ten ticket).
- `MoonlightHostTests.cs`: 401, 460, 480, 509, 532, 585, 621, 646, 681, 706, 739, 802, 828, 847, 887, 915, 931, 954, 987, 1006, 1071 (21 trafień; linia 768 ma już `WaitLog`). Plik należy do ticketu 2.15: nie edytujesz, trafienia idą do nowego wpisu DW.
- `MoonlightFailedStartLoopTests.cs`, `MoonlightCliTests.cs`, `OrchestratorMoonlightAdoptionTests.cs`, `OrchestratorMoonlightReturnTests.cs`: 0 trafień (`CloseApp` w `MoonlightFailedStartLoopTests` linie 47 i 85 idzie do `WaitForState(NotRunning)`, bez `AdvanceUntil`).

## Tasks & Acceptance

**Execution:**
- [x] `tests/MediaStation.Core.Tests/MoonlightQuitLoopTests.cs` -- przed zmianą uruchom klasę raz na bazie (komenda 1 z `## Verification`) i zapisz wynik. Potem dodaj do `Fixture` metodę `WaitLog(string msg)` na `WaitFor` z komunikatem `the {msg} log entry`. W każdym z czterech testów wstaw `fixture.WaitLog("moonlightQuit");` między `WaitForState(AppLifecycleState.Stopping)` a `AdvanceUntil`, z komentarzem w stylu `2e3024d` (Stop runs on the thread pool; wait until the host has read its clock and started quit before the fake clock moves, DW-405/DW-414). Asercje bez zmian. -- usuwa wyścig odczytu zegara.
- [x] `tests/MediaStation.Core.Tests/MoonlightQuitLoopTests.cs` -- uruchom grep z `## Verification` po zmianie i zapisz wynik w `## Implementation Notes` (oczekiwane: 0 trafień w tym pliku, 21 w `MoonlightHostTests.cs`). -- dowód kryterium 5 ticketu.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- nowy wpis na końcu pliku, pierwszy wolny numer na `master` (`git show master:_bmad-output/initiative-mediastation-mvp/deferred-work.md | grep -o '^### DW-[0-9]*' | sort -t- -k2 -n | tail -1`, plus 1): 21 trafień kształtu w `MoonlightHostTests.cs` (lista linii z grep), `origin` ticket 2.13 z datą i `ran on ALDER`, `severity: low` (te testy nie mają asercji czasu od `Stop` jak `MoonlightQuitLoopTests`; do sprawdzenia, które z nich zależą od czasu), `owner: epic-bramka-i-ci`, `status: open`. Potem DW-414: `status: done` i linia `Update` w formacie DW-405: data dnia zapisu, `(auto), Dev 2.13 (epic-bramka-i-ci), ran on` i maszyna sprawdzona komendą z AGENTS.md ("Current machine"), dalej przyczyna, poprawką (commit), dowodem (5 z 5, bramka) i numerem nowego wpisu. Inne wpisy bez zmian. -- kryteria 5 i 6 ticketu.

**Acceptance Criteria:**
- Given baza `42a3b03`, when plan zapisuje dowód czerwieni, then `## Implementation Notes` ma nazwę testu `An_answer_in_the_quit_log_and_a_client_that_waits_for_quit_leave_stopping_after_about_a_second` i komunikat `stopped after 00:00:01.6000000` z pełnej bramki retro na `ced37ca`, plus kod wyjścia `git diff --quiet ced37ca 42a3b03 -- src tests tools` równy 0 (ten sam kod co baza), plus wynik jednego biegu klasy na bazie przed zmianą (zielony albo czerwony, z komunikatem).
- Given zmieniony test, when klasę uruchamiasz 5 razy bez zmiany kodu między biegami, then każdy bieg kończy się kodem 0, a kody są w planie.
- Given zmieniony test, when biegnie pełna bramka `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.13` (jeden bieg), then raport kończy się `GATE PASS`, a linia `DOTNET` ma `failed=0 skipped=0`; przy czerwieni plan zapisuje nazwę testu, a czerwony flaky test spoza ticketu dostaje wpis DW, bez drugiego biegu.
- Given gotowa zmiana, when uruchamiasz `git diff --stat 42a3b03ead747b7a944e0ef51900314dbfc292c3`, then widać tylko `MoonlightQuitLoopTests.cs`, `deferred-work.md` i ten plan; `src/` bez zmian.
- Given `deferred-work.md` po zmianie, when czytasz DW-414 i nowy wpis, then DW-414 ma `status: done` i `Update` z datą, a nowy wpis ma listę 21 linii z `MoonlightHostTests.cs` i `status: open`.

## Implementation Notes

Dev 2.13, 2026-12-03 (auto), ran on ALDER (COMPUTERNAME ALDER, board B760 Pro RS/D4). Render skilla: `render_skill.py` dał `[WinError 5]`, `tools/render-skill-retry.py` przeszedł. Baza `42a3b03ead747b7a944e0ef51900314dbfc292c3` zachowana w `baseline_revision`. Logi w `%TEMP%\mediastation-briefs\`.

**Zmiana** (commit `a5104476c11aee886d244d05e8c49df52306b6af`, tylko `tests/MediaStation.Core.Tests/MoonlightQuitLoopTests.cs`, 11 dopisanych linii): `Fixture.WaitLog(string msg)` na `WaitFor` z komunikatem `the {msg} log entry`; w czterech testach (dawne linie 38, 62, 86, 111) `fixture.WaitLog("moonlightQuit");` z komentarzem między `WaitForState(Stopping)` a `AdvanceUntil`. Asercje bez zmian, `src/` bez zmian.

**Dowód czerwieni** (kryterium 1):
- Test `MediaStation.Core.Tests.MoonlightQuitLoopTests.An_answer_in_the_quit_log_and_a_client_that_waits_for_quit_leave_stopping_after_about_a_second`, komunikat `stopped after 00:00:01.6000000`: z pełnej bramki retro na `ced37ca` (cytat w DW-414 i w retro).
- `git diff --quiet ced37ca 42a3b03ead747b7a944e0ef51900314dbfc292c3 -- src tests tools`: kod 0 (kod biegu retro = kod bazy).
- Jeden bieg klasy na bazie przed zmianą (komenda 1, HEAD `5767b58b1fe36af100bd19ca687cb42e62f8d57e`): kod 0, 4 z 4 zielone, wyścig nie wystąpił w tym biegu. Log: `%TEMP%\mediastation-briefs\2.13-dev-test-0.log`. Czerwonych testów w żadnym biegu tego etapu nie było, więc nie ma czerwonej nazwy do wpisania poza czerwienią retro wyżej.

**Grep kształtu po zmianie** (kryterium 5): 0 trafień w `MoonlightQuitLoopTests.cs`; 21 w `MoonlightHostTests.cs`, linie 401, 460, 480, 509, 532, 585, 621, 646, 681, 706, 739, 802, 828, 847, 887, 915, 931, 954, 987, 1006, 1071 (to samo co w planowaniu; `-o` drukuje też linię `CloseApp`/`Stop`, stąd pary 400-401 itd.); 0 w innych klasach Moonlight. Trafienia z `MoonlightHostTests.cs` są w DW-420.

**Ryzyko resztkowe** z Design Notes: nie zaszło. Wszystkie 5 biegów i bramka zielone; żaden `took` w przedziale 1,6–2 s.

**Numer DW:** `git show master:…/deferred-work.md` na `42a3b03` (HEAD `master`): ostatni `DW-419`, więc nowy wpis to `DW-420` (sprawdzone ponownie tuż przed zapisem, 2026-12-03). DW-414: `status: done` z `Update`.

**Sprawdzenie Matrix Test Audit:** wiersze matrycy: (1) wątek `Stop` spóźniony: pokryty przez cztery testy z `WaitLog` (brak wpisu w 10 s daje `TimeoutException` z listą logu przez `WaitFor`); (2) test linii 99 (`An_answer_in_the_quit_log_…`) biegł w każdym z 6 biegów klasy i w bramce; (3) test linii 52 (`A_client_that_ignores_quit_and_wm_close_is_gone_after_thirty_five_seconds_…`) tak samo. Każdy z 4 testów biegł (`total: 4`, `failed: 0` w logach 0–5).

## Plan Change Log

## Review Triage Log

## Design Notes

Dlaczego wpis `moonlightQuit`, a nie stan `Stopping`: pętla publikuje `Stopping` po `_dispatch`, ale `Stop` hosta biegnie przez `Task.Run`; `WaitForState` nie mówi, że host odczytał zegar. Wpis `moonlightQuit` host pisze w `StartQuit` po `quitStartedAt` i `clock` (`MoonlightHost.cs:347-349`, `528`), więc od niego zegar testu i hosta liczą od tego samego punktu. Fake `quit` też zapisuje `_quitStartedAt` przed tym wpisem.

Wzór (styl jak `2e3024d`, test synchroniczny):

```csharp
fixture.Loop.Post(new CloseApp(AppId));
fixture.WaitForState(AppLifecycleState.Stopping);
// Stop runs on the thread pool: wait until the host has read its clock and started quit before the fake clock moves (DW-405, DW-414).
fixture.WaitLog("moonlightQuit");
fixture.AdvanceUntil(() => fixture.State == AppLifecycleState.NotRunning);
```

Ryzyko resztkowe (nie zakres ticketu): po odpowiedzi `quit` pętla potrzebuje kilku ms realnego czasu na `NotRunning`, a `AdvanceUntil` dalej przesuwa zegar co ok. 5 ms. Granica `1.6 s` daje 5 kroków zapasu. Jeśli 5 z 5 albo bramka pokaże czerwień z `took` w przedziale 1,6–2 s po tej poprawce, zapisz to w planie i w nowym wpisie DW; asercji nie luzuj.

Decyzje (2026-12-03 (auto), Plan 2.13): (1) Trafienia w `MoonlightHostTests.cs` idą do jednego nowego wpisu DW, bo ticket mówi „inne wpisuje do DW”, a ten plik należy do ticketu 2.15; nowy wpis na końcu pliku nie zmienia numeracji ani innych wpisów. (2) Dowód czerwieni na bazie to bieg retro na `ced37ca` (kod `src`, `tests`, `tools` identyczny z bazą, `git diff --stat` pusty) plus jeden bieg klasy przed zmianą; wymuszony wyścig (zajęcie puli wątków) odrzucony, bo opóźnia też odpytywanie hosta po poprawce i nie izoluje przyczyny.

## Verification

**Commands:**
- `dotnet test tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&FullyQualifiedName~MediaStation.Core.Tests.MoonlightQuitLoopTests"` -- przed zmianą: jeden bieg na bazie, wynik do planu; po zmianie: 5 biegów bez zmiany kodu, każdy kod 0, 4 testy zielone.
- `git diff --quiet ced37ca 42a3b03ead747b7a944e0ef51900314dbfc292c3 -- src tests tools` -- expected: kod 0 (baza ma kod biegu retro).
- `rg -n -U '(new CloseApp|Port\.Stop)\([^\n]*\n(\s*[^\n]*WaitForState[^\n]*\n)?\s*(await )?(fixture|rig)\.Advance(Until|For)' tests/MediaStation.Core.Tests --glob '*Moonlight*.cs'` -- expected: 0 trafień w `MoonlightQuitLoopTests.cs`, 21 w `MoonlightHostTests.cs`.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.13` -- expected: `GATE PASS`, `DOTNET ... failed=0 skipped=0`; jeden bieg (ok. 15 min), bez powtórki po czerwieni.
- `git diff --stat 42a3b03ead747b7a944e0ef51900314dbfc292c3` -- expected: tylko `MoonlightQuitLoopTests.cs`, `deferred-work.md`, ten plan.

Każdą komendę zapisz w `## Implementation Notes`: komenda, kod wyjścia, commit, ścieżka logu.

**Rekord komend** (Dev 2.13, 2026-12-03, ran on ALDER; `Live checks: off`, `Verification stage: off`; testy .NET z `--filter "Category!=Desktop"`):

| # | Komenda | Kod | Commit | Log |
|---|---------|-----|--------|-----|
| 1 | `dotnet test tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&FullyQualifiedName~MediaStation.Core.Tests.MoonlightQuitLoopTests"` (przed zmianą, baza) | 0 (4 z 4) | `5767b58b1fe36af100bd19ca687cb42e62f8d57e` | `%TEMP%\mediastation-briefs\2.13-dev-test-0.log` |
| 2 | ta sama komenda, 5 biegów po zmianie, bez zmiany kodu między biegami | 0, 0, 0, 0, 0 (4 z 4 w każdym) | `a5104476c11aee886d244d05e8c49df52306b6af` | `%TEMP%\mediastation-briefs\2.13-dev-test-1.log` ... `2.13-dev-test-5.log` |
| 3 | `git diff --quiet ced37ca 42a3b03ead747b7a944e0ef51900314dbfc292c3 -- src tests tools` | 0 | `5767b58b1fe36af100bd19ca687cb42e62f8d57e` | (brak wyjścia) |
| 4 | `rg -n -U '(new CloseApp\|Port\.Stop)\(...' tests/MediaStation.Core.Tests --glob '*Moonlight*.cs'` (komenda z kroku Verification) | 0 | `a5104476c11aee886d244d05e8c49df52306b6af` | 0 trafień w `MoonlightQuitLoopTests.cs`, 21 w `MoonlightHostTests.cs` (linie w Implementation Notes) |
| 5 | `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.13` (jeden bieg) | 0: `GATE PASS`, `DOTNET passed=5886 failed=0 skipped=0 desktopExcluded=110`, `CHECKS runs=14 failed=0 desktopExcluded=30` | `a5104476c11aee886d244d05e8c49df52306b6af` (kod testów i narzędzi; potem tylko dokumenty) | `%TEMP%\mediastation-briefs\2.13-dev-gate-console.log`, `%TEMP%\mediastation-briefs\2.13-gate\` |
| 6 | `git diff --stat 42a3b03ead747b7a944e0ef51900314dbfc292c3` | 0: trzy pliki: `MoonlightQuitLoopTests.cs` (+11), `deferred-work.md` (+12, -1), ten plan; `src/` bez zmian | drzewo robocze przed commitem dokumentów | (brak logu) |

Kryteria: (1) czerwień na `ced37ca` i kod 0 komendy 3, bieg bazy zielony: spełnione; (2) 5 z 5 kodów 0: spełnione; (3) `GATE PASS`, `failed=0 skipped=0`, jeden bieg: spełnione; (4) trzy pliki: spełnione; (5) DW-414 `done` z `Update`, DW-420 z 21 liniami i `status: open`: spełnione.

**Live (not-applicable: live checks off):**
- Brak punktów żywych w tickecie; zamknięcie kafelka `moonlight` na żywym kliencie Moonlight i hoście Sunshine: `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: built. Dev 2.13, 2026-12-03, ran on ALDER (B760 Pro RS/D4). Poprawka testu: commit `a5104476c11aee886d244d05e8c49df52306b6af`. Klasa 5 z 5 zielona, pełna bramka `GATE PASS` (`failed=0 skipped=0`), DW-414 `done`, nowy wpis DW-420 (21 miejsc w `MoonlightHostTests.cs`, ticket 2.15). Punkty żywe `not-applicable` (live checks off). Poprzedni wpis tej sekcji (Plan 2.13, ready-for-dev) zastąpiony.
