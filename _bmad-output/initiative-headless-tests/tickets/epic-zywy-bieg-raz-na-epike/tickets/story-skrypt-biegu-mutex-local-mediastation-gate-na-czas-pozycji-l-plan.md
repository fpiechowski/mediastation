---
title: 'Skrypt biegu: mutex Local\MediaStation.Gate na czas pozycji L5'
type: feature
ticket: '16'
created: '2026-12-21'
status: built
baseline_revision: '1b431986d10bbacc42026e8136ded7850cd321a1'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: []
deferred:
  - summary: >-
      DW-NEW-6.16-3: niestabilny test .NET (BrowserHostTests.ForeignDocument_without_hello_close_from_the_menu...) pada w pełnej bramce (navigateFailed), a sam przechodzi; druga bramka tego samego kodu padła na innym niestabilnym teście (TestWaitTests, DW-485).
    evidence: |-
      Bramka 6.16-review: DOTNET passed=6440 failed=1; ten test sam: exit 0. Bramka 6.16-lead: DOTNET passed=6440 failed=1 (TestWaitTests.AdvanceUntilAsync_fails_after_its_fake_time_limit_and_moves_the_clock_by_exactly_the_limit, "took 3.2 s" przy granicy 2 s); sam: exit 0. Gałąź nie zmienia src/ ani tests/. Bramka builda na a59bf74a: failed=0.
    location: >-
      tests/MediaStation.Core.Tests/BrowserHostTests.ForeignDocument.cs:271
    severity: medium
---

<intent-contract>

## Intent

**Problem:** Skrypt żywego biegu (`tools/live-run.ps1`) uruchamia dwa wywołania L5 (`l5-dotnet`: `dotnet test ... Category=Desktop`; `l5-cases`: `check-checks-module.ps1 -DesktopOnly`) bez mutexu bramki. Testy `Desktop` i przypadki pulpitu używają tych samych plików co bramka (`tools/run-gates.ps1`), więc bramka Leada w worktree może biec obok nich (AD-21, krok 5; Done when 6 epiki).

**Approach:** Na czas wywołań L5 potok (`Invoke-LiveRunPipeline`) bierze nazwany mutex bramki (`Local\MediaStation.Gate`), z tą samą regułą czekania co bramka, i zwalnia go zaraz po ostatnim wywołaniu L5 oraz w `finally`. Gdy mutex jest zajęty dłużej niż limit (parametr), pozycje L5 dostają `could-not-run busy`, a reszta biegu (checki) biegnie. Testy biorą mutex o nazwie testowej w drugim procesie.

## Boundaries & Constraints

**Always:**
- Wynik pozycji L5 po limicie to `could-not-run` z powodem `busy` (decyzja 1 w Design Notes), nigdy `fail` i nigdy `pass`.
- Reguła czekania jak w `Get-GateMutex` (`tools/run-gates.ps1:1025`): `WaitOne(0)`; gdy zajęty, jedna linia `waiting for <name>: ...` i `WaitOne(<limit ms>)`; `AbandonedMutexException` znaczy „wzięty”.
- Mutex trzyma ten sam wątek, który go wziął; potok bierze go i zwalnia w jednym wywołaniu `Invoke-LiveRunPipeline`.
- Mutex obejmuje oba wywołania L5 (blok L5 na początku planu): bierze go wywołanie L5, które biegnie pierwsze, po decyzji bezczynności i po locku; zwalnia go koniec ostatniego wywołania L5, przed pierwszym checkiem. Zwalnia go też `finally` potoku, także po wyjątku.
- Nazwa mutexu to obowiązkowy parametr potoku (`-GateMutexName`), jak szwy `-IdleFacts` i `-L5Invoker`: bez niego bieg kończy się na starcie (exit 2, `LIVE-RUN could-not-run none`). Stała `$script:LiveRunGateMutexName = 'Local\MediaStation.Gate'` jest dla prawdziwej ścieżki (wpis 17); test sprawdza, że jest równa domyślnej wartości `-MutexName` w `run-gates.ps1`.
- Testy (self-test i `-TestPipeline`) używają tylko nazw testowych `Local\MediaStation.Gate.LiveRunTest.<guid>`: bramka, która uruchamia self-test, trzyma prawdziwy mutex. `-TestPipeline` odmawia prawdziwej nazwy.
- Self-test biegnie w PowerShell 5.1 i 7 (bramka, krok `selftests`, przez `tools/run-all-check-selftests.ps1`).

**Never:**
- Żadnej zmiany `tools/run-gates.ps1`, `tools/run-all-check-selftests.ps1`, `tools/MediaStation.Checks.psm1` (powody: `busy` jest już na liście) ani tekstu architektury (zmiana AD idzie jako Open do Winstona przez Initiative Leada). Brak nowego kroku bramki.
- Żaden test nie bierze prawdziwego `Local\MediaStation.Gate`, nie uruchamia prawdziwego `dotnet test --filter "Category=Desktop"`, `-DesktopOnly`, aplikacji, Edge z oknem ani niczego na koncie Netflix.
- Nie w tym tickecie: prawdziwy invoker L5, worktree biegu, limit czasu wywołania, odmowa przy `live_run = false` (wpis 17); przełącznik `live_run` (wpis 18).
- Limit mutexu nie zatrzymuje biegu: nie ma zdarzenia `stop` z tego powodu i żadnego ponowienia w skrypcie (AD-21: ponowienie to decyzja Leada).

## I/O & Edge-Case Matrix

„Holder” = drugi proces, który bierze mutex o nazwie testowej. „Sonda” = drugi proces, który próbuje `WaitOne(0)` i mówi `free` albo `held`.

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Mutex wolny | brak holdera; mapa z klasą, przypadkiem i checkiem | zdarzenie `gateMutex` `acquire` `ok: true`, `waited: false`; oba wywołania L5 biegną; sonda w trakcie wywołania L5 mówi `held`; zdarzenie `release` przed zdarzeniem `invocation` checku; po biegu sonda mówi `free` | — |
| Mutex zajęty, krótki limit | holder trzyma (60 s), limit 0,05 min | pozycje L5 `could-not-run busy`, evidence `<key>: not run, the gate mutex <name> was held past <m> min (busy)`; szew L5 niewołany; check biegnie (`pass`); `acquire` `ok: false`; brak zdarzenia `stop`; werdykt `could-not-run`, exit 2 | — |
| Mutex zwolniony w trakcie czekania | holder trzyma 4 s i zwalnia; limit 0,5 min | linia `waiting for <name>`; `acquire` `ok: true`, `waited: true`; nowa decyzja bezczynności po czekaniu (zdarzenie `idleVerdict` z `after: gate-mutex-wait`); L5 biegnie; po biegu sonda `free` | — |
| Użytkownik wrócił w czasie czekania | jak wyżej, fakty decyzji po czekaniu: wejście po początku czekania | bieg staje (`busy`, faza `between-items`); pozycje L5 i checki `could-not-run busy`; szew L5 niewołany; po biegu sonda `free` | — |
| Mutex porzucony | holder bierze i kończy się bez zwolnienia | `acquire` `ok: true`, `abandoned: true`, linia `info: <name> was left ...`; L5 biegnie | — |
| Wyjątek w trakcie L5 | zegar rzuca po wywołaniu L5 (wyjątek wychodzi z pętli) | exit 2, ostatnia linia `LIVE-RUN could-not-run none`; po powrocie sonda mówi `free` | `finally` zwalnia mutex |
| Mutex nie powstaje | `New-Object System.Threading.Mutex` rzuca | jak „zajęty”: pozycje L5 `could-not-run busy`, evidence i zdarzenie `acquire` z `error` | bez wyjątku z potoku |
| Mapa bez pozycji `desktop:` | tylko checki; holder trzyma nazwę | brak zdarzenia `gateMutex`; checki biegną bez czekania | — |
| Brak nazwy | potok bez `-GateMutexName` | stop na starcie, exit 2, `live-run: the pipeline needs -GateMutexName ...` | — |
| `-TestPipeline` z prawdziwą nazwą | `-MutexName Local\MediaStation.Gate` (dowolna wielkość liter) | odmowa, exit 2, nic nie startuje | — |
| Skrypt bez mutexu (`-BreakRule gate-mutex`) | jak „Mutex wolny” | sonda w trakcie wywołania L5 mówi `free`: przypadek czerwony | — |
| Brak zwolnienia (`-BreakRule gate-mutex-release`) | jak „Wyjątek w trakcie L5” | sonda po biegu mówi `held`: przypadek czerwony | — |

</intent-contract>

## Code Map

- `tools/live-run/report.ps1` -- `Invoke-LiveRunPipeline` (l. 237): parametry l. 255-257 (dochodzą `-GateMutexName`, `-GateMutexWaitMinutes`), wymagane szwy l. 262-268 (wzór `throw` dla nazwy), pętla l. 305-418 (decyzja i lock dla `$index -eq 0` l. 311-333, decyzja między l. 334-345, gałąź L5 l. 370-382, `$previousEnded` l. 388), `finally` l. 424-432 (tu zwolnienie mutexu, po locku), wyniki l. 435-439 (`Get-LiveRunDesktopResults -Stopped`). Opis potoku l. 238-254 dostaje akapit o mutexie.
- `tools/live-run/plan.ps1:204` -- `New-LiveRunStoppedVerdict`: obiekt stopu `{ Reason; Ran; Cause }`; dochodzi pole `Gate` (tekst przyczyny) i evidence `<key>: not run, <Gate> (<reason>)`, gdy `Gate` jest niepuste. Plan wywołań (`Get-LiveRunPlan` l. 75, L5 na początku, `Kind` `l5-dotnet`/`l5-cases`, `Slot` `l5:<run>`) bez zmian.
- `tools/live-run/idle.ps1:122` -- `Invoke-LiveRunIdleDecision`: dochodzi przełącznik `-AfterWait`, który dodaje `AfterWait = $true` do kontekstu szwu faktów. Reszta bez zmian.
- `tools/live-run/l5.ps1` -- TYLKO odczyt: `Get-LiveRunDesktopResults` (l. 238) czyta `$Stopped[$call.Slot]` i woła `New-LiveRunStoppedVerdict`; przy zatrzymanym `dotnet` nie daje wierszy `no-map-item` (l. 304). Nic tu nie trzeba zmieniać, gdy potok poda słownik z wpisami mutexu.
- `tools/live-run/mutex.ps1` -- NOWY plik funkcji (dot-source w `live-run.ps1` po `lock.ps1`, ta sama osłona `InvocationName -ne '.'`).
- `tools/live-run.ps1` -- dot-source l. 134-140; `-BreakRule` ValidateSet l. 121 i opis l. 91-96 i l. 65; opis skryptu (`NOT in this ticket` l. 60-61, akapit L5 l. 52-58); `New-LiveRunFakeSeams` l. 224-365 (fakty l. 278-305: wybór `afterWait`; zwracany hashtable l. 364); `Invoke-FakePipeline` l. 1414 (dochodzi `-L5Invoker` do nadpisania szwu); `Invoke-PipelineChild` l. 741 (dochodzą dodatkowe argumenty); `$refuseCases` l. 1146; `idle-run-seams-are-required` l. 1811 (lista szwów + `GateMutexName`); `Invoke-BreakRuleCases` l. 2301; `Invoke-LiveRunSelfTest` l. 2315; blok `-TestPipeline` l. 2338-2372.
- `tools/run-gates.ps1` -- TYLKO odczyt: `-MutexName` l. 164 (domyślnie `Local\MediaStation.Gate`), `-MutexWaitMinutes` l. 165 (120), `Get-GateMutex` l. 1025-1039 (reguła czekania), `Start-MutexHolder` l. 1082-1092 (wzór holdera), przypadki `mutex-abandoned` i `logdir-mutex` (wzór testu). Recheck na bazie `1b431986`: od `0384cdfd` dwa commity (backlog-37 `b60f31dc`, backlog-38 `80175f33`) zmieniły plik, ale nie nazwę, nie `-MutexWaitMinutes` i nie `Get-GateMutex` (zmienione tylko argumenty dziecka self-testu).
- `tools/run-all-check-selftests.ps1` -- bez zmian: wykrywa `live-run.ps1` po nazwie (6.6), więc nowe przypadki wchodzą do bramki same, w 5.1 i 7.
- `tools/MediaStation.Checks.psm1:2010` -- TYLKO odczyt: `$script:StepReasons` zawiera `busy`.

## Tasks & Acceptance

**Execution:**
- [x] `tools/live-run/mutex.ps1` (nowy) -- `$script:LiveRunGateMutexName = 'Local\MediaStation.Gate'`; `Enter-LiveRunGateMutex -Name -WaitMinutes` (reguła `Get-GateMutex`; zwraca `Mutex`, `Held`, `Waited` (pierwsza próba nie wzięła), `Abandoned`, `WaitedS` (Stopwatch), `Error`; wyjątek tworzenia daje `Held $false` i `Error`; `-BreakRule gate-mutex`: `Held $true` bez mutexu); `Exit-LiveRunGateMutex -Handle` (`ReleaseMutex` i `Dispose`, gdy `Held` i jest mutex; zwraca `''` albo tekst błędu; `-BreakRule gate-mutex-release`: nic); `Get-LiveRunGateMutexNameOfGate -Path` (AST `run-gates.ps1`: domyślna wartość parametru `MutexName`, tylko odczyt) -- jedno źródło reguły mutexu dla potoku i self-testu.
- [x] `tools/live-run/plan.ps1` -- `New-LiveRunStoppedVerdict`: pole `Gate` obiektu stopu daje evidence `<key>: not run, <Gate> (<reason>)`; komentarz funkcji.
- [x] `tools/live-run/idle.ps1` -- `Invoke-LiveRunIdleDecision -AfterWait`: `AfterWait` w kontekście szwu; komentarz.
- [x] `tools/live-run/report.ps1` -- `Invoke-LiveRunPipeline`: `-GateMutexName` (obowiązkowy, `throw 'live-run: the pipeline needs -GateMutexName, the name of the gate mutex'`), `-GateMutexWaitMinutes` (`[ValidateRange(0, 1440)][double]`, domyślnie 60); w pętli dla wywołania L5: gdy mutex już przekroczył limit, wpis do osobnego słownika `$gateSkipped[$slot] = { Reason = 'busy'; Ran = $false; Cause = ''; Gate = '...' }` i `continue` (przed decyzją bezczynności); inaczej po decyzji (i locku przy `$index -eq 0`) i przed startem watcha: `Enter-LiveRunGateMutex` (tylko raz), zdarzenie `gateMutex` (`action: acquire`, `name`, `ok`, `waited`, `waitedS`, `abandoned`, `waitMinutes`, `error`); `Held $false`: wpis `$gateSkipped`, `$previousEnded` = czas początku czekania (po review; pierwotnie: końca), `continue`; `Waited $true`: decyzja `Invoke-LiveRunIdleDecision -Phase 'between-items' -PreviousEndedAt <początek czekania> -AfterWait`, `Data['after'] = 'gate-mutex-wait'`; niebezczynna: stop jak decyzja między pozycjami. Po ostatnim uruchamialnym wywołaniu L5 (wywołanie biegło albo stop): `Exit-LiveRunGateMutex` i zdarzenie `gateMutex` `action: release`. `finally`: zwolnienie, gdy jeszcze trzymany (zdarzenie w `try { } catch { }`). `Get-LiveRunDesktopResults -Stopped` dostaje słownik `$stopped` plus `$gateSkipped`; zdarzenie `stop` liczy tylko `$stopped`. Opis potoku.
- [x] `tools/live-run.ps1` -- dot-source `mutex.ps1`; parametry skryptu `-MutexName` (domyślnie `''`) i `-MutexWaitMinutes` (`[ValidateRange(0, 1440)][double]`, 60) z opisem `.PARAMETER`; `-BreakRule` + `gate-mutex`, `gate-mutex-release` (ValidateSet, opis); `New-LiveRunFakeSeams`: sekcja specyfikacji `gateMutex` { `name`, `waitMinutes` } (domyślnie nazwa `Local\MediaStation.Gate.LiveRunTest.<guid N>` i 0,05 min) i `afterWait` (fakty decyzji po czekaniu; brak = bezczynny), zwracane `GateMutexName` i `GateMutexWaitMinutes`, opis formatu; `-TestPipeline`: `-MutexName` niepuste nadpisuje nazwę, `-MutexWaitMinutes` podane nadpisuje limit; nazwa równa `$script:LiveRunGateMutexName` (`-ieq`) to odmowa przed potokiem (exit 2, nic nie startuje); opis skryptu: akapit mutexu (AD-21 krok 5 i 6), z „NOT in this ticket” znika „the gate mutex (16)”.
- [x] `tools/live-run.ps1` (self-test) -- pomocnicze: `Start-LiveRunMutexHolder -Name -HoldSeconds -Release -Folder` (dziecko tej samej edycji przez `Start-Process` z `-EncodedCommand`, plik sygnału, czeka do 30 s, wzór `Start-MutexHolder`) i `Get-LiveRunMutexProbe -Name` (dziecko z `WaitOne(0)`; `free` po wzięciu i zwolnieniu, także po `AbandonedMutexException`; inaczej `held`); holder zatrzymany w `finally` przypadku. Nowa funkcja `Invoke-GateMutexCases` (w procesie, przez `Invoke-FakePipeline`; biegnie też z `-BreakRule`) z przypadkami: `gate-mutex-name-is-the-gate-one`, `gate-mutex-held-during-l5-call` (wiersz „Mutex wolny”), `gate-mutex-held-l5-could-not-run-busy`, `gate-mutex-wait-then-taken`, `gate-mutex-user-returned-during-wait`, `gate-mutex-abandoned-is-taken`, `gate-mutex-released-after-exception`, `gate-mutex-cannot-be-made` (przypadek najpierw tworzy `System.Threading.EventWaitHandle` o nazwie testowej, więc konstruktor mutexu o tej nazwie rzuca `WaitHandleCannotBeOpenedException` w 5.1 i 7; uchwyt zdarzenia zamknięty w `finally`), `gate-mutex-not-taken-without-l5`; `idle-run-seams-are-required` dostaje `GateMutexName`; w `Invoke-ProcessCases`: `pipeline-gate-mutex-held` (dziecko `-TestPipeline` z `-MutexName <test> -MutexWaitMinutes 0.05` i holderem: raport jak wiersz „Mutex zajęty”) i wiersz odmowy `gate-mutex-name` w `$refuseCases`; `Invoke-BreakRuleCases`: `gate-mutex` -> `gate-mutex-held-during-l5-call`, `gate-mutex-release` -> `gate-mutex-released-after-exception`.

**Acceptance Criteria:**
- Given drugi proces trzyma mutex o nazwie testowej, when dziecko `tools/live-run.ps1 -TestPipeline -MutexName <test> -MutexWaitMinutes 0.05` biegnie na fałszywej mapie z pozycjami `desktop:` i checkiem, then `report.json` ma pozycje L5 `could-not-run` z powodem `busy`, check `pass`, ostatnia linia to `LIVE-RUN could-not-run <ścieżka>`, exit 2.
- Given `tools/live-run.ps1 -SelfTest` w pwsh 7 i w Windows PowerShell 5.1, when biegnie, then każdy przypadek `gate-mutex-*` i `pipeline-gate-mutex-held` ma `CASE PASS`, a wynik to `SELFTEST PASS`, exit 0.
- Given `-BreakRule gate-mutex` albo `gate-mutex-release`, when self-test biegnie jako dziecko, then dziecko kończy się exit 1 z `CASE FAIL` przypadku tej reguły (`break-rule-gate-mutex-is-red`, `break-rule-gate-mutex-release-is-red` zielone).
- Given dziecko `-TestPipeline -MutexName Local\MediaStation.Gate`, when startuje, then odmawia (exit 2, `LIVE-RUN could-not-run none`) i nie startuje żadnego checku.
- Given cała gałąź, when `tools/run-gates.ps1 -Ref 6.16`, then ostatnia linia to `GATE PASS`, `MAP covered=33 live-only=252 gap=0` (`gap` 0, `covered` nie maleje), krok `selftests` ma `live-run` w 5.1 i 7.

## Implementation Notes

Dev 6.16, 2026-12-21, ALDER. Baza `1b431986` (`git merge-base --is-ancestor` exit 0). Commity: `f432f6b2` (kod), `a59bf74a` (poprawki z review i log triage).

- Nowy `tools/live-run/mutex.ps1`: `Enter-LiveRunGateMutex`, `Exit-LiveRunGateMutex`, `Get-LiveRunGateMutexNameOfGate` (AST `run-gates.ps1`, tylko odczyt), `Test-LiveRunRealGateMutexName` (dodane po review), stała `$script:LiveRunGateMutexName`.
- `report.ps1`: parametry `-GateMutexName` (wymagany, `throw` bez niego) i `-GateMutexWaitMinutes` (60); mutex bierze pierwsze wywołanie L5, które biegnie, po decyzji i locku; zwalnia go początek pierwszej iteracji niebędącej L5 (zdarzenie `release` przed `invocation` checku), stop, koniec pętli i `finally` po locku. Po limicie: słownik `$gateSkipped` (powód `busy`, pole `Gate`), brak zdarzenia `stop`, brak drugiego czekania.
- `plan.ps1`: `Gate` w obiekcie stopu; `idle.ps1`: `-AfterWait`.
- `live-run.ps1`: parametry `-MutexName`, `-MutexWaitMinutes`, `-BreakRule gate-mutex|gate-mutex-release`, sekcje szwu `gateMutex` i `afterWait`, odmowa prawdziwej nazwy w `-TestPipeline` (też bez `Local\` i z fałszywej specyfikacji), holder i sonda jako drugie procesy, 11 nowych przypadków `gate-mutex-*`, `pipeline-gate-mutex-held`, 4 wiersze odmowy (w istniejącym przypadku odmów), 2 reguły `-BreakRule` z przypadkami `break-rule-*-is-red`.
- Odstępstwo od Design Notes 5 (po review, `(auto)`): po nieudanym czekaniu `$previousEnded` to początek czekania, nie koniec. Powód: watch wejścia nie biegł w czasie czekania (do 60 min); decyzja przed pierwszym checkiem liczy wejście od początku czekania, jak po czekaniu, które wzięło mutex. Wiersze macierzy bez zmian.
- Czas self-testu (pwsh 7): baza 116 s, po zmianie 169 s; Windows PowerShell 5.1 po zmianie 197 s (bazy 5.1 nie mierzono). Liczba przypadków: 181 → 195.
- Powód `busy` (decyzja 1) jest na liście modułu Checks; `run-gates.ps1`, `run-all-check-selftests.ps1` i `MediaStation.Checks.psm1` bez zmian (`git diff 1b431986` puste).
- Open (nie dla tego ticketu): AD-21 krok 5 (mutex i powód `busy`) i AD-22 (znaczenie `busy`: mutex bramki; zdarzenie `gateMutex`) czekają na Winstona przez Initiative Leada.

## Plan Change Log

## Review Triage Log

### 2026-12-21 — Review pass
- verdicts: 30 findings — high 0, medium 5, low 13, false 12, maybe-false 0
- findings:
  - Blind Hunter (11):
  - `[low]` `[patch]` odmowa nazwy `-MutexName` obchodzona przez nazwę bez `Local\` (ta sama nazwa sesji) i przez nazwę z fałszywej specyfikacji — `Test-LiveRunRealGateMutexName` (mutex.ps1) odmawia obu, z każdą wielkością liter i spacjami; nowe wiersze odmowy `gate-mutex-name-no-prefix`, `gate-mutex-name-in-the-fake-spec` i sprawdzenie funkcji w `gate-mutex-name-is-the-gate-one`.
  - `[medium]` `[patch]` po nieudanym czekaniu check biegnie na decyzji, która liczy wejście od końca czekania (`$previousEnded = & $Clock`), więc wejście osoby w czasie czekania (do 60 min bez watch) jest niewidoczne — poprawka: `$previousEnded = $waitStarted` (jak po czekaniu, które wzięło mutex); odstępstwo od zdania w Design Notes 5 (`$previousEnded` = koniec czekania), powód: R4; sprawdza to kontekst decyzji w `gate-mutex-held-l5-could-not-run-busy`.
  - `[false]` `[reject]` odwrócenie kolejności lock i mutex (bramka mogłaby czekać na foreground.lock trzymany przez bieg) — `tools/check-checks-module.ps1` ma „no real foreground.lock” (przypadki pulpitu biegną na tymczasowym pliku), a testy `Desktop` i `run-gates.ps1` nie czytają foreground.lock (szukanie w `tests/`, `src/`, `tools/run-gates.ps1`: 0 trafień); kolejność lock → mutex to AD-21 krok 5.
  - `[low]` `[reject]` reguła czekania skopiowana, a pilnowana tylko nazwa — reguła mieszka w `Get-GateMutex` (`run-gates.ps1`), a ticket zakazuje zmiany tego pliku; wyjęcie jej do wspólnego pliku zmieniłoby `run-gates.ps1` albo moduł Checks; mało prawdopodobne w codziennej pracy.
  - `[medium]` `[patch]` testy czasowe mogą być niestabilne pod obciążeniem (holder 4 s, próg `$seconds -gt 20`) — holder w `gate-mutex-wait-then-taken` i `gate-mutex-user-returned-during-wait` trzyma 8 s; z `gate-mutex-not-taken-without-l5` zdjęty warunek czasu (zostają zdarzenia i linia `waiting for`).
  - `[low]` `[reject]` różne kształty obiektu stopu (`{ Reason; Ran }` bez `Cause`/`Gate`) — wzór już istnieje w 3 miejscach pętli z 6.11, strict mode jest wyłączony w całym `tools/live-run*`, brak nazwanej szkody.
  - `[low]` `[patch]` luki w pokryciu — dodane `gate-mutex-abandoned-while-waiting` i `gate-mutex-released-with-only-l5-items`; bez przypadku zostają: błąd `ReleaseMutex` (nie da się wywołać w jednym wątku), rzut czytnika faktów po czekaniu (łapie go `Invoke-LiveRunIdleDecision`, jak dla innych decyzji) i `ValidateRange` (robi go PowerShell).
  - `[low]` `[patch]` cytowanie w holderze i sondzie (apostrof w nazwie profilu psuje tekst dziecka) — apostrofy w nazwie i w ścieżce sygnału podwojone.
  - `[low]` `[reject]` `-MutexName` i `-MutexWaitMinutes` bez efektu poza `-TestPipeline` oraz mylący opis — opisane jako „Test only” w `.PARAMETER`; brak szkody (jak `-IdleFakePath`).
  - `[low]` `[patch]` brak opisu zdarzeń `gateMutex` i pola `after` poza komentarzami oraz odwołanie „decision 3 of the plan” — komentarz przepisany bez odwołania do planu; opis zdarzeń zostaje w nagłówku `live-run.ps1` i w komentarzu potoku; lista zdarzeń w AD-21/22 to Open dla Winstona.
  - `[low]` `[reject]` surowy tekst wyjątku w evidence (nowe linie, tekst maszyny) — kosmetyka; tekst z .NET to jedno zdanie, JSON go zniesie.
  - Edge Case Hunter (8):
  - `[medium]` `[patch]` to samo co wyżej: decyzja przed pierwszym checkiem po nieudanym czekaniu liczy wejście od końca czekania — jeden wpis z drugim wierszem Blind Hunter (`$previousEnded = $waitStarted`).
  - `[false]` `[reject]` prawdziwy czytnik faktów może nie dać `InputReadAt` dla `AfterWait` — `Get-IdleFacts` (moduł Checks l. 554) podaje `InputReadAt` przy każdym odczycie; czytnik nie czyta `AfterWait`, decyzja ma fazę `between-items`.
  - `[low]` `[patch]` obejście odmowy nazwą bez prefiksu lub z fałszywej specyfikacji — ten sam wpis co pierwszy wiersz Blind Hunter.
  - `[false]` `[reject]` `$isL5` jako „inny rodzaj niż check” — pętla od 6.15 traktuje każdy rodzaj inny niż `check` jako wywołanie L5 (gałąź `else`), a plan (`plan.ps1`) tworzy tylko `l5-dotnet` i `l5-cases`.
  - `[low]` `[reject]` obiekt stopu po czekaniu bez `Cause`/`Gate` — ten sam wpis co wiersz o kształtach obiektu stopu.
  - `[false]` `[reject]` `ParseFile` rzuca dla braku pliku — przypadek `gate-mutex-name-is-the-gate-one` woła funkcję na pliku, którego nie ma, i dostaje `''`; funkcja jest tylko w self-teście.
  - `[low]` `[reject]` zły `waitMinutes` w specyfikacji — test only; błąd kończy `-TestPipeline` komunikatem `live-run: ...` i exit 2.
  - `[low]` `[reject]` `ToString('0.####')` pokazuje 0 dla bardzo małego limitu — kosmetyka evidence, limit poniżej 0,00005 min nie ma zastosowania.
  - Verification Gap (3):
  - `[medium]` `[patch]` gałąź `AbandonedMutexException` w czekaniu bez testu — dodany `gate-mutex-abandoned-while-waiting` (holder 6 s bez zwolnienia, uchwyt w tym procesie, `acquire` `ok` `abandoned` `waited` wszystkie `true`, linia `info:`).
  - `[medium]` `[patch]` luka wejścia po upływie limitu — ten sam wpis co drugi wiersz Blind Hunter.
  - `[low]` `[reject]` brak przypadku błędu `ReleaseMutex` — nie da się go wywołać w jednym wątku; ścieżka ma ten sam kształt co zdarzenie `lock` release.
  - Intent Alignment (8):
  - `[false]` `[reject]` mutex na blok L5, nie na pozycję — decyzja 3 w Design Notes: pozycje `desktop:` są oceniane z dwóch wspólnych wywołań, pojedynczej pozycji nie da się uruchomić osobno.
  - `[false]` `[reject]` prawdziwa ścieżka skryptu nie jest podłączona — „Nie w tym tickecie” w intencji planu: prawdziwy invoker L5, nazwa w wywołaniu biegu i limit to wpis 17.
  - `[false]` `[reject]` „builder czyta ją stamtąd” tylko w self-teście — builder odczytał nazwę z `run-gates.ps1`, a przypadek `gate-mutex-name-is-the-gate-one` pilnuje zgodności z AST; stała w czasie biegu to decyzja 6.
  - `[false]` `[reject]` test „tego samego skryptu” pokrywa w dziecku tylko mutex zajęty — decyzja 8: przypadki wzięcia i czekania biegną w procesie (potrzebują szwów), dziecko `-TestPipeline` ma wiersz „zajęty”; „po zwolnieniu bierze mutex” pokrywa `gate-mutex-wait-then-taken`.
  - `[false]` `[reject]` powód `busy`, nie `gate-mutex` — decyzja 1 (auto) w Design Notes, powód jest na liście AD-22.
  - `[false]` `[reject]` dodatki poza intencją (decyzja bezczynności po czekaniu, błąd tworzenia jako `busy`, pole `Gate`) — decyzje 4 i 7 w Design Notes, z datą i (auto).
  - `[false]` `[reject]` przypadek ujemny przez `-BreakRule`, nie przez skrypt bez mutexu — wzór self-testu (15 reguł od 6.6); `gate-mutex` wyłącza branie mutexu i sonda widzi `free`.
  - `[false]` `[reject]` recheck `run-gates.ps1` na `master` — `git diff 1b431986 -- tools/run-gates.ps1` jest pusty, nazwa i `Get-GateMutex` są te same.
  - Poprawki (patch): `report.ps1` (`$previousEnded = $waitStarted`, komentarze), `mutex.ps1` (`Test-LiveRunRealGateMutexName`), `live-run.ps1` (odmowa nazw, cytowanie, czasy holderów, 2 nowe przypadki, 2 nowe wiersze odmowy, kontekst decyzji w szwie faktów).

## Design Notes

Maszyna planu: ALDER (`ALDER`, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`), 2026-12-21; baza `1b431986` (`git merge-base --is-ancestor` exit 0). Gałąź jeszcze `worktree/ageless-lynx` (nazwę zmienia Lead).

Decyzje (2026-12-21 (auto), Plan 6.16):

1. **Powód: `busy`, nie `gate-mutex`.** AD-22 („Powody od 6.22”): `busy` znaczy zasób w użyciu, wynik `COULD-NOT-RUN`, a Lead ponawia go w następnym oknie bezczynności (AD-21). Mutex trzymany przez bramkę to zasób w użyciu (te same pliki), a bramka kończy się sama, więc ponowienie ma sens. `gate-mutex` nie jest na liście AD-22 i byłby nowym powodem (zmiana AD); `busy` jest też w `$script:StepReasons`. Evidence nazywa mutex, więc człowiek odróżnia go od innego `busy`. Open dla Winstona: lista znaczeń `busy` w AD-22 dostaje „mutex bramki”.
2. **Limit domyślny: 60 min** (`-GateMutexWaitMinutes`, w skrypcie `-MutexWaitMinutes`). Bramka trwa ok. 19-23 min na ALDER (AGENTS.md), więc limit obejmuje jeden bieg bramki z zapasem; dłuższa kolejka bramek daje `busy` i ponowienie Leada. Wpis 17 może podać inną wartość.
3. **Jeden mutex na cały blok L5.** Wywołania L5 biegną jako pierwsze (6.15, Design Notes 4), więc mutex obejmuje oba i nie przepuszcza bramki między nimi. Po limicie nie ma drugiego czekania dla drugiego wywołania L5.
4. **Decyzja bezczynności po czekaniu.** Czekanie może trwać do limitu, a watch wejścia nie biegnie w tym czasie. Bez nowej decyzji testy pulpitu mogłyby wystartować przy użytkowniku (R4). Decyzja ma fazę `between-items` (bez sygnału `lock`: skrypt trzyma lock) i próg „brak wejścia od początku czekania”. Biegnie tylko wtedy, gdy pierwsza próba nie wzięła mutexu.
5. **Limit to nie stop biegu.** Verify (1): reszta biegu biegnie. Czas `$previousEnded` = początek czekania (zmiana po review builda, 2026-12-21 (auto); pierwotnie: koniec czekania), więc decyzja przed pierwszym checkiem liczy wejście od początku czekania: watch wejścia nie biegł w czasie czekania.
6. **Nazwa obowiązkowa w potoku.** Domyślna nazwa w potoku byłaby prawdziwą nazwą, a bramka, która uruchamia self-test, trzyma prawdziwy mutex: przypadek potoku czekałby wtedy na bramkę. Szwy fałszywe dają nazwę testową; stała z prawdziwą nazwą jest dla wpisu 17, a przypadek `gate-mutex-name-is-the-gate-one` pilnuje, że jest równa nazwie z `run-gates.ps1` (AST, bez zmiany tego pliku).
7. **Porzucony mutex** jest wzięty, jak w bramce. **Błąd tworzenia** mutexu daje to samo co zajęty (`busy`, kierunek bezpieczny).
8. **Test w procesie z drugim procesem.** Przypadki `-BreakRule` biegną tylko w przypadkach w procesie (`Invoke-BreakRuleCases` nie uruchamia `Invoke-ProcessCases`), więc przypadki mutexu biegną w procesie self-testu (`Invoke-FakePipeline`), a holder i sonda to drugie procesy. Przypadek wyjątku: zegar przypadku rzuca po wywołaniu L5 (szew L5 przypadku ustawia flagę), bo `$callEnded = & $Clock` jest poza `try` wywołania, więc wyjątek dochodzi do `finally`. Jeden przypadek dziecka `-TestPipeline` sprawdza parametry skryptu.

Koszt czasu: ok. 10 procesów holdera i sondy na edycję i ok. 3 s czekania na przypadek z limitem; w bramce self-test biegnie w 2 edycjach i w 2 nowych dzieciach `-BreakRule`. Builder zapisuje czas self-testu przed zmianą i po niej.

Wzór holdera (tekst polecenia dziecka, przez `-EncodedCommand`):

```powershell
$m = New-Object System.Threading.Mutex($false, '<name>'); [void]$m.WaitOne()
Set-Content -LiteralPath '<signal>' -Value held; Start-Sleep -Seconds <n>
# with -Release: $m.ReleaseMutex()
```

## Verification

**Commands:**
- `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` -- expected: exit 0, `SELFTEST PASS: <n> cases`, z przypadkami `gate-mutex-*`, `pipeline-gate-mutex-held`, `break-rule-gate-mutex-is-red`, `break-rule-gate-mutex-release-is-red`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest` -- expected: to samo w 5.1.
- `pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan` -- expected: exit 0, bez zmian względem bazy (dwie linie `PLAN L5`, `l5=2`).
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` (raz, wyjście do logu w `%TEMP%\mediastation-briefs\`) -- expected: exit 0, 0 failed.
- `tools/run-gates.ps1 -Ref 6.16` (w tle, limit 45 min lub więcej) -- expected: `GATE PASS`, `MAP covered=33 live-only=252 gap=0`, `selftests` z `live-run` w 5.1 i 7.
- `git diff 1b431986 -- tools/run-gates.ps1 tools/run-all-check-selftests.ps1 tools/MediaStation.Checks.psm1` -- expected: puste.
- `git diff --stat` po każdej edycji -- expected: tylko linie ticketu.

**Live (not-applicable: live checks off):**
- Prawdziwy bieg `tools/live-run.ps1` z L5 obok prawdziwej bramki Leada (`Local\MediaStation.Gate`) na pulpicie -- not-applicable, live checks off (ścieżkę biegu podłącza wpis 17).

## Auto Run Result

**Dev 6.16, 2026-12-21, ALDER** (`B760 Pro RS/D4`). Baza `1b431986d10bbacc42026e8136ded7850cd321a1`; ostatni commit kodu `a59bf74a`.

**Podsumowanie.** Potok biegu (`Invoke-LiveRunPipeline`) bierze mutex `Local\MediaStation.Gate` (nazwa jako wymagany parametr `-GateMutexName`) na czas bloku L5: pierwsze wywołanie L5, które biegnie, po decyzji bezczynności i locku; zwolnienie przed pierwszym checkiem, przy stopie, na końcu pętli i w `finally`. Po limicie (`-GateMutexWaitMinutes`, 60) pozycje `desktop:` mają `could-not-run busy` z evidence, które nazywa mutex i limit; checki biegną; brak zdarzenia `stop`. Po czekaniu, które wzięło mutex, jest nowa decyzja bezczynności (`after: gate-mutex-wait`). `-TestPipeline` odmawia prawdziwej nazwy.

**Pliki.** `tools/live-run/mutex.ps1` (nowy: Enter/Exit, nazwa z AST `run-gates.ps1`, test prawdziwej nazwy); `tools/live-run/report.ps1` (potok); `tools/live-run/plan.ps1` (pole `Gate` w stopie); `tools/live-run/idle.ps1` (`-AfterWait`); `tools/live-run.ps1` (parametry, szwy, odmowa, holder i sonda, przypadki, `-BreakRule gate-mutex` i `gate-mutex-release`). Plan: ten plik.

**Review (thorough, 4 soczewki, 30 wierszy).** Patche: 6 wpisów (po nieudanym czekaniu decyzja liczy wejście od początku czekania [medium]; odmowa nazwy bez `Local\` i z fałszywej specyfikacji [low]; czasy holderów i próg czasu w teście [medium]; dwa nowe przypadki: porzucony mutex w czekaniu [medium] i mapa samych pozycji L5 [low]; cytowanie apostrofu [low]; komentarz [low]). Odroczone: 0. Odrzucone: 12 `false` (np. odwrócenie lock/mutex: `check-checks-module` nie czyta prawdziwego foreground.lock) i 13 `low` z uzasadnieniem w `## Review Triage Log`.

**Zalecenie dalszego review: `true`.** Spatchowano 3 wpisy `medium` na pierwszym przejściu. Niezweryfikowane ryzyko: zmiana `$previousEnded` na początek czekania (odstępstwo od Design Notes 5) jest sprawdzona tylko przez kontekst decyzji w przypadku `gate-mutex-held-l5-could-not-run-busy`, nie przez bieg, w którym wejście osoby naprawdę zatrzymuje checki po nieudanym czekaniu.

**Weryfikacja (ALDER; commit `a59bf74a`, chyba że zapisano inaczej).**
- `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest`: exit 0, `SELFTEST PASS: 195 cases` (181 w bazie), 169 s (baza 116 s); log `6.16-dev-selftest-4-pwsh7.log`. Z przypadkami `gate-mutex-*`, `pipeline-gate-mutex-held`, `break-rule-gate-mutex-is-red`, `break-rule-gate-mutex-release-is-red`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest`: exit 0, `SELFTEST PASS: 195 cases`, 197 s; log `6.16-dev-selftest-4-ps51.log`.
- `pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan`: exit 0, wynik identyczny z bazą (`PLAN invocations=34 run=33 skip=1 bad=0 l5=2`, dwie linie `PLAN L5`).
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` (raz, commit `f432f6b2`; kod .NET bez zmian): exit 0, 6441 passed, 0 failed; log `6.16-dev-test-1.log`.
- `git diff 1b431986 -- tools/run-gates.ps1 tools/run-all-check-selftests.ps1 tools/MediaStation.Checks.psm1`: puste.
- `tools/run-gates.ps1 -Ref 6.16` (tło, 1841 s): `GATE PASS`, `MAP covered=33 live-only=252 gap=0`, `DOTNET passed=6441 failed=0 skipped=0 desktopExcluded=110`, `selftests` z `PASS live-run [5.1]` i `PASS live-run [7]`; log `6.16-dev-gate-1.log`. Brak czerwonych kroków.
- Live (not-applicable: live checks off): prawdziwy bieg `tools/live-run.ps1` z L5 obok prawdziwej bramki Leada — `not-applicable`, powód `live checks off` (ścieżkę biegu podłącza wpis 17).
- Macierz I/O: każdy wiersz ma przypadek, który biegł i przeszedł (wolny, zajęty, zwolniony w czasie czekania, użytkownik wrócił, porzucony, wyjątek, nie powstaje, mapa bez `desktop:`, brak nazwy, odmowa prawdziwej nazwy, dwie reguły `-BreakRule`).

**Ryzyka i Open.** (1) AD-21 krok 5 i AD-22 (znaczenie `busy`: mutex bramki; zdarzenie `gateMutex`; pole `after` zdarzenia `idleVerdict`) czekają na Winstona przez Initiative Leada; architektury nie ruszano. (2) Odstępstwo od Design Notes 5, opisane wyżej. (3) Wpis 17 podaje prawdziwą nazwę (`$script:LiveRunGateMutexName`) i limit w wywołaniu biegu.

## Independent review

**Review 6.16, 2026-12-21, ALDER** (`ALDER`, płyta `B760 Pro RS/D4`). Skill `bmad-review`, pełny review (soczewki: adversarial, edge-case-hunter, verification-gap; `claims` = ten plan, tylko dla edge-case-hunter). Diff `1b431986..7e843845` (baza = `master`, `git merge-base --is-ancestor 1b431986 HEAD` exit 0). `also_consider`: zmiana `$previousEnded` po nieudanym czekaniu i pozycje `verify` ticketu.

**Ocena ryzyka z `also_consider`.** Kod jest dobry: po nieudanym czekaniu decyzja przed pierwszym checkiem dostaje `-PreviousEndedAt` = początek czekania, a `Get-LiveRunBetweenThreshold` liczy próg `InputReadAt - PreviousEndedAt`, więc wejście w czasie czekania daje `busy` i stop. Test tego nie dowodził: fałszywy zegar kroczy o 1 s na wywołanie (czekanie nie dodaje czasu), a fałszywe fakty liczą `InputReadAt` względem `PreviousEndedAt`, więc próg był zawsze 60 s. Asercja kontekstu w `gate-mutex-held-l5-could-not-run-busy` nie łapie np. przeniesienia `$waitStarted` za `Enter-LiveRunGateMutex`. Patch: dwa przypadki z prawdziwym zegarem (niżej); mutacja (przeniesienie `$waitStarted` za `Enter`) zaczerwieniła dokładnie te dwa przypadki.

**Pozycje ticketu (description i verify).** Nazwa: `$script:LiveRunGateMutexName` = domyślne `-MutexName` z AST `run-gates.ps1` (przypadek `gate-mutex-name-is-the-gate-one`); reguła czekania: kopia `Get-GateMutex` (`WaitOne(0)`, linia `waiting for`, `WaitOne(limit)`, porzucony = wzięty), bez testu zgodności (DW-NEW-6.16-2). Po limicie: `could-not-run busy`, nigdy `fail` (przypadki `gate-mutex-held-l5-could-not-run-busy`, `pipeline-gate-mutex-held`, `gate-mutex-cannot-be-made`). `finally` po wyjątku: `gate-mutex-released-after-exception` (sonda drugiego procesu `free`). Pozycje nie-L5 biegną przy zajętym mutexie: check `pass` w tych samych przypadkach. Skrypt bez mutexu czerwony: `-BreakRule gate-mutex` i `gate-mutex-release` (`break-rule-gate-mutex-is-red`, `break-rule-gate-mutex-release-is-red`). `git diff 1b431986 -- tools/run-gates.ps1 tools/run-all-check-selftests.ps1 tools/MediaStation.Checks.psm1`: puste (też po patchach).

### Triage

Patch:
- `[patch]` verification-gap 1, adversarial 1 i 15: brak biegu, w którym wejście w czasie czekania zatrzymuje bieg; asercja kontekstu zależy tylko od kolejności wywołań zegara. Nowe przypadki w `Invoke-GateMutexCases` (prawdziwy zegar `-Clock { [datetime]::UtcNow }`, nowy klucz faktów fałszywych `inputReadNow`: `InputReadAt` = chwila decyzji): `gate-mutex-input-during-failed-wait-stops-checks` (holder 60 s, limit 0,1 min, wejście 2 s przed decyzją przed checkiem: stop `between-items` `busy`, check `could-not-run busy`, próg co najmniej 4 s) i `gate-mutex-input-during-wait-stops-l5` (holder 8 s, wejście 2 s przed decyzją po czekaniu: stop, brak wywołań L5, próg co najmniej 5 s, sonda po biegu `free`).
- `[patch]` edge-case-hunter 1 i 7: `$releaseGate` ustawiał `Released` przed `Exit-LiveRunGateMutex`; stop skryptu między tymi liniami zostawiłby mutex bez zwolnienia w `finally`. Flaga jest teraz ustawiana po zwolnieniu (`Exit` ustawia `Held = $false`, więc drugie wywołanie nic nie robi).
- `[patch]` verification-gap 2, adversarial 8 (część): komentarz `mutex.ps1` mówił, że plik „tylko czyta” regułę z `run-gates.ps1`; to kopia, czytana jest tylko nazwa. Komentarz poprawiony.
- `[patch]` edge-case-hunter 6, adversarial 2 (część): Design Notes 5 i punkt `report.ps1` w Tasks mówiły „koniec czekania”, kod używa początku. Tekst planu poprawiony, z datą i (auto).

Defer:
- `[defer]` adversarial 3 i 4, edge-case-hunter 3: jedno `WaitOne` do 60 min bez przerwania; bieg trzyma foreground.lock w czasie czekania. DW-NEW-6.16-1 (wpis 17 i Winston, AD-21 krok 5).
- `[defer]` adversarial 8 i 9: reguła czekania bez testu zgodności z `Get-GateMutex`; tekst bramki „another gate run holds it”. DW-NEW-6.16-2 (`run-gates.ps1` poza ticketem).

Reject:
- `[reject]` adversarial 2 (część: znacznik `after` w decyzji po nieudanym czekaniu): zdarzenie `gateMutex` `acquire` `ok: false` stoi w run.jsonl tuż przed tą decyzją, więc przyczyna długiego przedziału jest widoczna; nowe pole zmienia schemat zdarzenia (AD-21/22, Winston).
- `[reject]` adversarial 5 (zawieszone L5 trzyma mutex bez końca): limit czasu wywołania to wpis 17 („Nie w tym tickecie” w planie); dziś nie ma prawdziwego invokera L5.
- `[reject]` adversarial 6 (błąd tworzenia mutexu jako `busy`): decyzja 7 w Design Notes (auto), kierunek bezpieczny; evidence niesie tekst błędu.
- `[reject]` adversarial 7 (cały bieg `could-not-run`, gdy pominięto tylko L5): werdykt biegu i ponowienie to reguły AD-21/22 (decyzja Leada), nie ten ticket.
- `[reject]` adversarial 10 (cichy błąd `ReleaseMutex`, powinowactwo wątku tylko z konwencji): potok bierze i zwalnia mutex w jednym wywołaniu na jednym wątku (Boundaries); błąd daje zdarzenie `release` `ok: false`; tego samego kształtu jest zwolnienie locka.
- `[reject]` adversarial 11 (czasy holderów pod obciążeniem): już zmienione w review builda (8 s); bramka przeszła z nimi w 5.1 i 7.
- `[reject]` adversarial 12 (domyślne 60 dla `-MutexWaitMinutes` bez efektu poza `-TestPipeline`): opisane jako „Test only”, jak `-IdleFakePath`; ten sam wiersz odrzucony w review builda.
- `[reject]` adversarial 13, edge-case-hunter 4 (odmowa nazwy jako lista zakazów; `Session\<id>\MediaStation.Gate`): przełącznik tylko testowy; przypadki biorą nazwy `Local\MediaStation.Gate.LiveRunTest.<guid>`; inna pisownia wymaga celowego wpisania przez osobę.
- `[reject]` adversarial 14 (decyzja po czekaniu bez sygnału `lock`): sygnał `lock` to stan `foreground.lock` (`Get-ForegroundLockState`), który trzyma sam bieg; decyzja 4 w Design Notes.
- `[reject]` edge-case-hunter 2 (stop między powrotem `WaitOne` a przypisaniem uchwytu): okno jednej instrukcji; koniec procesu zostawia mutex porzucony, a bramka bierze porzucony mutex („porzucony = wzięty”).
- `[reject]` edge-case-hunter 5 (próg kilku sekund po błędzie tworzenia albo limicie 0): to ten sam próg `between-items` co po krótkim wywołaniu; zachowanie zgodne z AD-21.
- `[defer]` niestabilny test .NET w bramce review (niżej): DW-NEW-6.16-3.

### Weryfikacja (ALDER, commit `e24b8e9c`, chyba że zapisano inaczej)

- Mutacja (tymczasowo `$waitStarted` za `Enter-LiveRunGateMutex` w `report.ps1`, potem `git checkout`): `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` exit 1, `SELFTEST FAIL: 2 of 197 cases`, czerwone dokładnie `gate-mutex-input-during-failed-wait-stops-checks` i `gate-mutex-input-during-wait-stops-l5`; log `%TEMP%\mediastation-briefs\6.16-review-test-1-mutation.log`.
- `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest`: exit 0, `SELFTEST PASS: 197 cases` (195 w buildzie); log `6.16-review-test-2-selftest-pwsh7.log`. Brak czerwonych.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest`: exit 0, `SELFTEST PASS: 197 cases`; log `6.16-review-test-3-selftest-ps51.log`. Brak czerwonych.
- `git diff 1b431986 -- tools/run-gates.ps1 tools/run-all-check-selftests.ps1 tools/MediaStation.Checks.psm1`: puste. `git diff --stat 1b431986..HEAD -- src tests`: puste.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 6.16-review` (tło, ok. 30 min): exit 1, ostatnia linia `GATE FAIL`; log `%TEMP%\mediastation-briefs\6.16-review-gate.log`. Jedyny czerwony krok: `FAIL dotnet-test`, jedyny czerwony test: `failed: MediaStation.Core.Tests.BrowserHostTests.ForeignDocument_without_hello_close_from_the_menu_logs_the_dropped_prepare_close_as_info` (`Actual: navigateFailed`). `DOTNET passed=6440 failed=1 skipped=0 desktopExcluded=110`; `RUNNER dotnet passed=3812 failed=1 skipped=0`, `RUNNER selftest passed=5334 failed=0 skipped=0`, `RUNNER check passed=1836 failed=0 skipped=16`; `MAP covered=33 live-only=252 gap=0`; `PASS selftests` (z `live-run` w 5.1 i 7). Gałąź nie zmienia kodu .NET; bramka builda na `a59bf74a` dała `DOTNET passed=6441 failed=0`.
- Ten sam test sam: `dotnet test tests/MediaStation.Core.Tests --filter "Category!=Desktop&FullyQualifiedName~ForeignDocument_without_hello_close_from_the_menu"`: exit 0, 1 passed; log `6.16-review-test-4-single-dotnet.log`. Bramki nie powtórzono (zasada briefu: bez ponowienia, które ukrywa niestabilny test); decyzja o ponowieniu jest Ticket Leada.
- `tools/run-gates.ps1 -SelfTest`: nie uruchomiony, `run-gates.ps1` bez zmian.
- Live (not-applicable: live checks off): prawdziwy bieg z L5 obok bramki Leada — `not-applicable`, powód `live checks off`.

**Wynik review:** patche kodu i testów zweryfikowane (self-testy zielone w 5.1 i 7, mutacja łapana); bramka czerwona przez jeden test .NET spoza zmiany, więc status `blocked` do decyzji Ticket Leada.