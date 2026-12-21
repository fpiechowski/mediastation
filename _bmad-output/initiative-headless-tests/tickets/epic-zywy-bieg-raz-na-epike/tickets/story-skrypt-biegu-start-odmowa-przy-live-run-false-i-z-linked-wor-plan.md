---
title: 'Skrypt biegu: start (odmowa przy live_run=false i z linked worktree), własny worktree na master, pętla pozycji'
type: feature
ticket: '17'
created: '2026-12-21'
status: built
baseline_revision: 'adf8a6e34d08c6a389ab39cbc283f611c51fca91'
route: full
route_source: pinned
risk: high
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Traces:** R3, R4

**Problem:** `tools/live-run.ps1` bez przełącznika testowego kończy się dziś `exit 2` z tekstem `built by entry 17`. Potok (`Invoke-LiveRunPipeline`) ma szwy bezczynności, locka, L5 i mutexu, ale nic nie podłącza ich prawdziwych wersji: brak odmowy przy `live_run = false` i przy starcie z linked worktree, brak worktree biegu na `master` z buildem, brak limitu czasu wywołania i zatrzymania checku przy realnym wejściu (AD-21 kroki 1, 3, 4, 5, 6, 7; DW-513, DW-506, DW-518, DW-519).

**Approach:** Nowy plik funkcji `tools/live-run/start.ps1` daje prawdziwą ścieżkę: odmowa (przełącznik, linked worktree), SHA `master`, mapa i config z tego SHA (`git show`), potok z prawdziwymi szwami i nowym szwem `-Prepare` (worktree biegu i build po locku). Wywołania checków, L5 i kroków budowy idą przez jeden runner procesu z limitem czasu i zatrzymaniem drzewa procesów. Polecenia budowy to szew; test całości biegnie na tymczasowym repo git, fałszywych poleceniach budowy i fałszywych checkach.

## Boundaries & Constraints

**Always:**
- R3, R4. Kolejność prawdziwej ścieżki: (0) parametry i para `-Trigger`/`-Scope`, (1) odmowa: najpierw przełącznik, potem linked worktree, (2) SHA `refs/heads/master`, mapa i config z tego SHA, (3) potok: decyzja bezczynności, lock, `-Prepare` (worktree biegu i build), decyzja po buildzie, [mutex dla L5], wywołania po kolei, zwolnienie mutexu, locka i haka w `finally`, raport.
- Skrypt czyta tylko klucz `live_run` w sekcji `[workflow]` pliku `<repo>\_bmad\custom\fp-lead-core.toml` (plik roboczy checkoutu skryptu). Wartość `true` (gołe `true` TOML, opcjonalny komentarz `#`) to jedyne „włączone”. Brak pliku, brak klucza, inna wartość, klucz dwa razy albo klucz poza `[workflow]` = wyłączone. Klucza `live_checks` skrypt nigdy nie czyta.
- Odmowa nie wykonuje nic: brak decyzji bezczynności, locka, worktree, builda, folderu raportu i `run.jsonl`. Wyjście: linia `REFUSED <reason>: <detail>`, ostatnia linia `LIVE-RUN could-not-run none`, kod 2. Powody: `live-run-off`, `worktree`.
- Checkout skryptu jest linked worktree, gdy `--git-dir` i `--git-common-dir` (`git rev-parse --path-format=absolute`) różnią się. Brak odpowiedzi gita = `worktree` (kierunek bezpieczny).
- Każde wywołanie `git` z `start.ps1` biegnie bez zmiennych `GIT_*` procesu (zdjęte na czas wywołania, przywrócone w `finally`; DW-506).
- Worktree biegu: `%LOCALAPPDATA%\MediaStation\live-runs\tree`, odłączony (`--detach`), dokładnie na SHA z kroku 2; build tylko w nim. Folder, który istnieje i nie jest worktree tego repo, zostaje nietknięty (`no-build`).
- Błąd kroku budowy, brak `MediaStation.exe` po publish albo HEAD drzewa różny od SHA: stop biegu z powodem `no-build` (każda pozycja `could-not-run no-build`, zdarzenie `stop` z `phase: build`).
- Checki biegną z `-Root` = worktree biegu, katalog roboczy = worktree biegu, ze zmienną `MS_FOREGROUND_LOCK_OWNER` (seam locka 6.12), bez `__COMPAT_LAYER` (DW-476, `Start-CheckChildProcess`).
- Każde wywołanie (check, L5, krok budowy) ma limit czasu; po limicie albo przy realnym wejściu (`Peek` haka) runner zatrzymuje całe drzewo procesu i zwraca linie, które ma, plus jedną linię `live-run: ...` (nie `STEP`). Brakujące kroki dają jak dziś `could-not-run no-step-line`; realne wejście daje jak dziś `user-returned`.
- Testy: tylko foldery w `[IO.Path]::GetTempPath()`, tylko nazwy mutexu testowe, fałszywe szwy bezczynności, wejścia i L5. Self-test biegnie w PowerShell 5.1 i 7.
- Strict reason mode jest włączony: każde `could-not-run` pozycji ma powód z listy modułu (`no-build`, `busy`, `user-returned`, `no-step-line` z reguł skryptu).

**Never:**
- Żaden test nie uruchamia prawdziwego biegu, nie pisze pod `%LOCALAPPDATA%\MediaStation`, nie bierze `Local\MediaStation.Gate`, nie uruchamia `npm`, `dotnet publish`, `dotnet test --filter "Category=Desktop"`, `-DesktopOnly`, aplikacji, Edge z oknem ani niczego na koncie Netflix.
- Brak zmiany `_bmad/custom/fp-lead-core.toml` (klucz `live_run` dodaje wpis 18), `AGENTS.md` (wpis 20), skilli `fp-*` (wpis 19), `tools/run-gates.ps1` (tekst bramki z DW-519 i DW-448: wpis 21, Design Notes 9), architektury (Open dla Winstona).
- Brak zmiany reguł planu i oceny (`plan.ps1`, `l5.ps1` poza invokerem), `-TestPipeline`, `-ShowPlan`, `tools/pause-measure.ps1`. Plan dla `probe` i `measure` to epic-nocna-sonda-dryfu.
- Skrypt nie ponawia niczego i nie usuwa folderu, który nie jest worktree biegu.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| R3 | Przełącznik wyłączony | toml bez klucza; `live_run = false`; `live_run = "true"`; `live_run = True`; klucz poza `[workflow]`; klucz dwa razy; brak pliku | `REFUSED live-run-off: <detail>`, ostatnia linia `LIVE-RUN could-not-run none`, kod 2; brak locka, drzewa, folderu raportu; szwy budowy, checków i L5 niewołane | — |
| R3 | `live_checks` nie włącza biegu | `live_checks = true`, `live_run = false` | jak wyżej (`live-run-off`); z `-BreakRule live-run-key` przypadek czerwony | — |
| R3 | Start z linked worktree | toml `live_run = true`; checkout = `git worktree add` tymczasowego repo | `REFUSED worktree: ...`, kod 2, nic nie startuje; z `-BreakRule worktree-check` przypadek czerwony | brak gita / nie repo = `worktree` |
| R3 | Pełny bieg na fałszywych | tymczasowe repo (główny checkout), `live_run = true`, mapa: zielony check, check z `STEP 1 FAIL`, pozycje `desktop:`; fałszywe kroki budowy (kod 0, publish tworzy `MediaStation.exe`) | drzewo utworzone na SHA `master`; `report.json`: `sha` = SHA `master`, check zielony `pass`, drugi `fail`, werdykt `red`, kod 1, ostatnia linia `LIVE-RUN red <path>`; checki biegły z drzewa (ich `$PSScriptRoot` i katalog roboczy w drzewie, nie w repo); check widzi `MS_FOREGROUND_LOCK_OWNER` = pid skryptu i lock `own`; po biegu brak pliku locka, sonda mutexu `free`, zmienna przywrócona | — |
| R3 | Drzewo już jest | drugi bieg po nowym commicie na `master`; w drzewie śmieć (`web/node_modules/x`, zmieniony plik śledzony) | HEAD drzewa = nowy SHA; śmieć usunięty (`checkout --force`, `clean -ffdx`) | — |
| R3 | Folder drzewa obcy | folder istnieje, nie jest worktree repo | pozycje `could-not-run no-build`, folder nietknięty | — |
| R3 | Krok budowy pada | `npm-ci` kod 1 | następne kroki niewołane; zdarzenie `build` `ok: false`; `stop` `phase: build`; każda pozycja `could-not-run no-build`; lock zwolniony; szwy checków i L5 niewołane; kod 2; z `-BreakRule build-stop` przypadek czerwony | — |
| R3 | Publish bez exe | `dotnet-publish` kod 0, brak `MediaStation.exe` | jak „krok budowy pada” | — |
| R4 | Użytkownik wrócił w czasie builda | fakty decyzji `after: build` z wejściem | `idleVerdict` z `after: build`; stop `between-items` `busy`; brak wywołań; lock zwolniony | — |
| R3 | Wyjątek po buildzie | zegar rzuca po pierwszym wywołaniu | kod 2, `LIVE-RUN could-not-run none`; brak pliku locka; sonda mutexu `free`; zmienna `MS_FOREGROUND_LOCK_OWNER` przywrócona | `finally` |
| R3 | Limit czasu wywołania | fałszywy check śpi dłużej niż limit i ma wnuka | drzewo procesu zatrzymane (wnuk nie żyje); linie mają `live-run: ... time limit ...`; z `-BreakRule call-limit` przypadek czerwony | — |
| R4 | Realne wejście w trakcie wywołania | `StopWhen` (Peek) daje realne wejście | drzewo zatrzymane przed końcem; potok: `could-not-run user-returned`; z `-BreakRule input-stop` przypadek czerwony | — |
| R3 | `__COMPAT_LAYER` i `GIT_*` | rodzic ma `__COMPAT_LAYER` i `GIT_DIR` | dziecko runnera nie widzi `__COMPAT_LAYER`; `git` z `start.ps1` czyta tymczasowe repo mimo `GIT_DIR`; rodzic ma obie zmienne z powrotem | — |
| R3 | Zły wywołujący | brak `-Trigger`, zła para, parametr testowy (`-MapPath`, `-Root`, `-ReportRoot`, `-IdleFakePath`, `-MutexName`, `-BreakRule`) bez przełącznika testowego | `live-run: ...` na stderr, `LIVE-RUN could-not-run none`, kod 2; nic nie czytane poza parametrami | — |
| R3 | Strażnik `-TestStart` | ścieżka specyfikacji poza `GetTempPath()` albo pod `%LOCALAPPDATA%\MediaStation`, repo = to repo albo z `tools\live-run.ps1`, prawdziwa nazwa mutexu, `-BreakRule` | odmowa, kod 2, nic nie startuje | — |
| R3 | Czekanie na mutex w plasterkach (DW-518) | holder trzyma, limit 0,05 min | wynik jak dziś (`could-not-run busy`); uchwyt ma `Slices` ≥ 3 | — |

</intent-contract>

## Code Map

- `tools/live-run.ps1` -- skrypt (CRLF, ASCII). Nagłówek l. 1-131 (akapit `NOT in this ticket` l. 68-69 i zdanie „Without -SelfTest ... exits 2”: do przepisania); `param` l. 133-148 (`-BreakRule` ValidateSet l. 137; dochodzą `-TestStart`, `-StartSpecPath`); dot-source l. 151-159 (dochodzi `live-run\start.ps1` po `mutex.ps1`); `New-LiveRunFakeSeams` l. 243-403 (wybór faktów `afterWait` l. 318: dochodzi `afterBuild`); `Invoke-LiveRunChild` l. 454; przypadek `no-switch-exit-2-and-nothing-starts` l. 990-991 (oczekuje `built by entry 17`: zmienić na odmowę parametrów); `Invoke-FakePipeline` l. 1496; holder i sonda mutexu l. 2180-2218 (reuse); `Test-GateMutexCaseWanted` l. 2220 (wzór filtra pod `-BreakRule`); `Invoke-BreakRuleCases` l. 2798; `Invoke-LiveRunSelfTest` l. 2813; koniec skryptu l. 2836-2885 (tu ścieżka prawdziwa zamiast `built by entry 17`).
- `tools/live-run/report.ps1:237` -- `Invoke-LiveRunPipeline`: parametry l. 262-265 (dochodzi `-Prepare`), gałąź `$index -eq 0` l. 338-360 (po locku: `-Prepare`, zdarzenie `build`, decyzja po buildzie), stop l. 334 i 477-480 (`phase` może być `build`). `Get-LiveRunSha` l. 182 tylko gdy `-Sha` niepodane (prawdziwa ścieżka zawsze podaje). `Test-LiveRunTriggerScope` l. 76, `Format-LiveRunLine` l. 140, `Get-LiveRunTestPipelineRefusal` l. 148 (wzór strażnika).
- `tools/live-run/idle.ps1:123` -- `Invoke-LiveRunIdleDecision`: dochodzi `-After` (`''`, `gate-mutex-wait`, `build`), w kontekście `After`; `AfterWait` zostaje (= `After -ceq 'gate-mutex-wait'`). `New-LiveRunInputHookWatch` l. 370 (`Peek` dla runnera), `New-LiveRunIdleFactsReader` l. 399 (prawdziwy szew faktów, `-LockPath`). Nagłówek l. 21-23 (zdanie o invokerze wpisu 17).
- `tools/live-run/l5.ps1:71` -- `Get-LiveRunDefaultL5Invoker`: dziś `& $command.Path` bez limitu; przejść na runner procesu z limitem i `StopWhen`. `Get-LiveRunL5Command` l. 54 bez zmian (`dotnet` rozwiązać przez `Get-Command dotnet -CommandType Application`).
- `tools/live-run/lock.ps1:94` -- `New-LiveRunLockSeam -Path`: prawdziwa ścieżka = `Context.LockPath` modułu, odczyt `& (Get-Module MediaStation.Checks) { $script:Context.LockPath }` (bez kopii ścieżki).
- `tools/live-run/mutex.ps1:42` -- `Enter-LiveRunGateMutex`: `WaitOne([int]($WaitMinutes*60*1000))` l. 58 zamienić na plasterki (DW-518); dochodzi pole `Slices`. `$script:LiveRunGateMutexName` l. 15 (prawdziwa nazwa). `Get-LiveRunGateMutexNameOfGate` l. 29 (wzór AST dla DW-519).
- `tools/live-run/plan.ps1:204` -- `New-LiveRunStoppedVerdict`: pole `Gate` daje evidence `<key>: not run, <Gate> (<reason>)`; reuse dla tekstu przyczyny `no-build` (bez zmiany pliku).
- `tools/MediaStation.Checks.psm1:1509` -- `Start-CheckChildProcess`: dochodzą opcjonalne `-WorkingDirectory`, `-RedirectStandardOutput`, `-RedirectStandardError`, `-NoNewWindow` (przekazane do `Start-Process` tylko gdy podane). `Get-CheckChildEnvironment` l. 1495, `Get-ForegroundLockEnvOwner` l. 360, `Read-IdleMachineConfig -Path` l. 429, `$script:StepReasons` l. 2010 (`no-build`, `busy`, `user-returned` są). Bez innych zmian.
- `tools/run-gates.ps1:1025` -- TYLKO odczyt: `Get-GateMutex` (AST dla testu zgodności reguły, DW-519).
- `tools/check-browserhost-e2e.ps1:782` i `tools/check-browserhost-action.ps1:87` -- TYLKO odczyt: polecenie publish (`dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`) i ścieżka exe (`src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe`).
- `web/package.json` -- TYLKO odczyt: skrypty `contracts`, `build:page`.
- `tools/run-all-check-selftests.ps1` -- bez zmian (wykrywa `live-run.ps1` po nazwie, 6.6).
- `_bmad/custom/fp-lead-core.toml` -- TYLKO odczyt przez skrypt; klucz `live_run` w `[workflow]` dodaje wpis 18 (`workflow.live_run`).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-506 (l. ok. 5364), DW-513 (ok. 5435), DW-518 (5485), DW-519 (5495): aktualizacja stanu.

## Tasks & Acceptance

**Execution:**
- [x] `tools/MediaStation.Checks.psm1` -- `Start-CheckChildProcess`: cztery opcjonalne parametry z Code Map; komentarz. Bez innej zmiany.
- [x] `tools/live-run/idle.ps1` -- `-After` w `Invoke-LiveRunIdleDecision`; nagłówek l. 21-23: zatrzymanie procesu robi `Invoke-LiveRunProcess` (`start.ps1`).
- [x] `tools/live-run/report.ps1` -- `Invoke-LiveRunPipeline -Prepare` (opcjonalny scriptblock): przy `$index -eq 0` po wzięciu locka: czas startu, wywołanie, zdarzenie `build` (`ok`, `sha`, `tree`, `steps` z `name`, `exitCode`, `seconds`, `timedOut`, `error`); nie `Ok` → `stopPhase = 'build'`, `stopReason = 'no-build'`, obiekt stopu z `Gate` = tekst przyczyny; `Ok` → decyzja `between-items` od startu builda z `-After 'build'`, `Data['after'] = 'build'`, niebezczynna = stop jak między pozycjami. Bez `-Prepare` zachowanie bez zmian. Komentarz potoku (bez „entry 17”).
- [x] `tools/live-run/mutex.ps1` -- DW-518: czekanie `WaitOne(min(1000 ms, reszta))` w pętli do limitu, licznik `Slices`, ten sam wynik reguły (porzucony = wzięty w każdym plasterku, jedna linia `waiting for`); `Get-LiveRunMutexRuleProblems -Ast` (czysta: funkcja ma `WaitOne(0)` w `try` z `catch [System.Threading.AbandonedMutexException]`, drugie `WaitOne` w takim `try`, tekst `waiting for {0}: `) -- DW-519, zgodność z `Get-GateMutex` bez zmiany bramki.
- [x] `tools/live-run/start.ps1` (nowy, CRLF, ASCII, strażnik dot-source jak `mutex.ps1`) -- tracer bullet najpierw (odmowa end to end), potem reszta: (1) `Read-LiveRunSwitch -Path` → `{ On; Detail }` (reguły z Always; `-BreakRule live-run-key` czyta drugi klucz, tekst klucza złożony tak, by nie stał w pliku dosłownie); (2) `Invoke-LiveRunGit -Arguments` → `{ ExitCode; Lines }` (zmienne `GIT_*` zdjęte na czas wywołania); (3) `Get-LiveRunCheckoutKind -GitDir -CommonDir` (czysta: `main`/`linked`/`unknown`; `-BreakRule worktree-check`: `linked` jako `main`) i `Read-LiveRunGitDirs -Root`; (4) `Get-LiveRunRealPaths -LocalAppData` (czysta: `ReportRoot` = `<L>\MediaStation\live-runs`, `Tree` = `<ReportRoot>\tree`); (5) `ConvertTo-LiveRunCommandLine -Arguments` (cytowanie argumentów ze spacją lub cudzysłowem, reguła MSVCRT); (6) `Invoke-LiveRunProcess -Path -Arguments -WorkingDirectory -TimeoutMinutes [-StopWhen]` → `{ Lines; ExitCode; TimedOut; Stopped }`: `Start-CheckChildProcess` z przekierowaniem do plików tymczasowych (nie potoków: DW-478), odpytanie co 250 ms, zatrzymanie `taskkill.exe /PID <pid> /T /F`, linia `live-run: the call passed its time limit of <m> min; its process tree was stopped` albo `live-run: real input during the call; its process tree was stopped`, pliki czytane po końcu i usunięte (`-BreakRule call-limit`: limit ignorowany; `input-stop`: `StopWhen` ignorowany); (7) `New-LiveRunCheckInvoker -WorkingDirectory -TimeoutMinutes -InputWatch` (szew `-Invoker` potoku: host tej samej edycji, `-NoProfile -NonInteractive -ExecutionPolicy Bypass -File`; `StopWhen` = `Peek` haka → `Get-LiveRunInputVerdict().RealInput`; watch bez `Peek` = brak zatrzymania); (8) `Get-LiveRunBuildSteps -Tree` (czysta: `npm-ci`, `npm-contracts`, `npm-build-page` przez `$env:ComSpec /d /c npm ...` w `<Tree>\web`; `dotnet-publish` jak w Code Map, w `<Tree>`); (9) `Invoke-LiveRunPrepare -RepoRoot -Tree -Sha -StepRunner -StepTimeoutMinutes` → `{ Ok; Sha; Steps; Error }`: drzewo (zarejestrowane i jest: `checkout --detach --force <sha>`, `clean -ffdx`; zarejestrowane i brak: `worktree prune`, potem `add`; brak: `worktree add --detach <tree> <sha>`; obce: błąd bez zmian), HEAD drzewa = SHA, kroki po kolei do pierwszego błędu, na końcu exe; (10) `Get-LiveRunStartRefusal` i `Invoke-LiveRunStart -Trigger -Scope -RepoRoot -Tree -ReportRoot -Seams -StepRunner [-Clock] [-CallTimeoutMinutes 30] [-StepTimeoutMinutes 30]` (kolejność z Always; SHA `rev-parse --verify refs/heads/master^{commit}`; mapa i config przez `git show <sha>:tools/...` do `Read-LiveRunMap`/`Read-LiveRunConfig` w wersji z tekstem; `IdleConfig` z seamów albo `Read-IdleMachineConfig` na pliku tymczasowym z tekstu configu; potok z `-Root <Tree>`, `-Sha`, `-Prepare`, `-Invoker`); (11) `Get-LiveRunTestStartRefusal` (strażnik z macierzy). -- jedno miejsce prawdziwej ścieżki; szwy dla testu.
- [x] `tools/live-run/l5.ps1` -- `Get-LiveRunDefaultL5Invoker -Root -TimeoutMinutes -InputWatch` przez `Invoke-LiveRunProcess` (katalog roboczy `-Root`); komentarz.
- [x] `tools/live-run.ps1` -- dot-source `start.ps1`; `Read-LiveRunMap` i `Read-LiveRunConfig` (l. 165, 173) dostają `-Text` (treść z `git show`; te same reguły co dla pliku); `-TestStart` i `-StartSpecPath` (specyfikacja JSON: `repoRoot`, `tree`, `reportRoot`, `lockPath`, `idle` = spec `New-LiveRunFakeSeams` z `lock.real = true`, `build` = { `<krok>`: { `lines`, `exit`, `exe` } }, `callTimeoutMinutes`); `-BreakRule` + `live-run-key`, `worktree-check`, `build-stop`, `call-limit`, `input-stop` (ValidateSet, opis); `New-LiveRunFakeSeams`: klucz `afterBuild`; koniec skryptu: bez przełącznika = prawdziwa ścieżka (parametry testowe bez przełącznika testowego = odmowa; realne szwy: `New-LiveRunIdleFactsReader -LockPath`, `New-LiveRunInputHookWatch`, `New-LiveRunLockSeam`, `Get-LiveRunDefaultL5Invoker`, `$script:LiveRunGateMutexName`, limit mutexu 60, runner kroków = `Invoke-LiveRunProcess`); nagłówek: opis startu, usunięte `NOT in this ticket` i „starts nothing and exits 2”, `.PARAMETER Trigger`/`Scope` dla prawdziwego biegu; komentarze „entry 17” w `report.ps1`, `lock.ps1`, `mutex.ps1`, `l5.ps1`, `idle.ps1` nazywają funkcję, która to robi.
- [x] `tools/live-run.ps1` (self-test) -- `New-LiveRunTestRepo` (tymczasowe repo: `git init -b master`, `-c user.name -c user.email -c core.hooksPath=`, pliki: `_bmad/custom/fp-lead-core.toml`, `tools/coverage-map.json`, `tools/live-run.config.json`, `tools/check-fake-green.ps1` i `tools/check-fake-red.ps1` (drukują `STEP 1 PASS|FAIL`, `ROOT <$PSScriptRoot>`, `CWD <pwd>`, `OWNER <MS_FOREGROUND_LOCK_OWNER>`, stan locka, `COMPAT <__COMPAT_LAYER>`)); grupa `Invoke-StartCases` (w procesie; pod `-BreakRule` tylko przypadek reguły, wzór `Test-GateMutexCaseWanted`) z przypadkiem na każdy wiersz macierzy i na `Get-LiveRunBuildSteps` (lista kroków; `web/package.json` tego checkoutu ma `contracts` i `build:page`); `gate-mutex-wait-in-slices`, `gate-mutex-rule-is-the-gate-one` (AST obu funkcji, plus krótki zły tekst → problem); w `Invoke-ProcessCases` dzieci `-TestStart`: `start-child-live-run-off`, `start-child-linked-worktree`, `start-child-full-run-red`; wiersze odmowy strażnika `-TestStart`; `no-switch-exit-2-and-nothing-starts` na nowy tekst; `Invoke-BreakRuleCases` + 5 reguł.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- linie `update: 2026-12-21 (auto), ticket 6.17; ran on ALDER ...`: DW-506, DW-513, DW-518 (`status: done`, z decyzją Design Notes 8); DW-519 (część reguły: done; tekst bramki: owner wpis 21 razem z DW-448, `status: open`). Nowe wpisy tylko z review (`DW-NEW-6.17-<k>`).
- [x] (moved to the Epic Lead, 2026-12-21 (auto): the store is `nimbalyst`, so `tickets.py note` refuses in a worktree; the Epic Lead adds the note through the tracker in the main checkout) `tickets.py note` (`uv run _bmad/method/scripts/tickets.py --project-root <worktree> note epic-zywy-bieg-raz-na-epike 18 "6.17: tools/live-run.ps1 reads only live_run under [workflow] of _bmad/custom/fp-lead-core.toml, as a bare true or false; any other form is off"`) -- notka dla wpisu 18 (miejsce i forma klucza); wpis w Implementation Notes.

**Acceptance Criteria:**
- R3: WHEN `tools/live-run.ps1 -Trigger epic -Scope epic-zywy-bieg-raz-na-epike` biegnie w tym worktree (toml bez `live_run`), the script shall wypisać `REFUSED live-run-off: ...`, zakończyć się kodem 2 z ostatnią linią `LIVE-RUN could-not-run none` i nie utworzyć `%LOCALAPPDATA%\MediaStation\live-runs\tree` ani pliku locka.
- R3: WHEN `pwsh` 7 i Windows PowerShell 5.1 uruchamiają `tools/live-run.ps1 -SelfTest`, the script shall dać `SELFTEST PASS`, kod 0, z `CASE PASS` każdego przypadku `start-*`, `process-runner-*`, `gate-mutex-wait-in-slices`, `gate-mutex-rule-is-the-gate-one` oraz `break-rule-live-run-key-is-red`, `break-rule-worktree-check-is-red`, `break-rule-build-stop-is-red`, `break-rule-call-limit-is-red` i `break-rule-input-stop-is-red`.
- R3: WHEN `tools/run-gates.ps1 -Ref 6.17` biegnie na gałęzi, the gate shall dać `GATE PASS` i `MAP covered=33 live-only=252 gap=0` (`gap` 0, `covered` bez spadku), z `live-run` w krokach `selftests` 5.1 i 7.
- R3: WHEN `pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan` biegnie, the script shall dać wynik równy bazie (`PLAN invocations=34 run=33 skip=1 bad=0 l5=2`).

## Implementation Notes

**Dev 6.17, 2026-12-21, ALDER** (`B760 Pro RS/D4`, Windows 11 Home). Baza `adf8a6e3`. Commity: `c7e70317` (kod, self-test, aktualizacje DW), `6457c98a` (Review Triage Log), `5a74f27b` (poprawka zmiennych środowiska po pierwszej czerwonej bramce).

- Nowy `tools/live-run/start.ps1` (przełącznik `live_run`, git bez `GIT_*`, rodzaj checkoutu, drzewo biegu, kroki budowy, runner `Invoke-LiveRunProcess`, `Invoke-LiveRunStart`, szwy prawdziwe, strażnik `-TestStart`). Zmiany w `live-run.ps1` (parametry, `-TestStart`, prawdziwa ścieżka, 226 do 227 przypadków), `report.ps1` (`-Prepare`, zdarzenie `build`, decyzja po buildzie), `idle.ps1` (`-After`), `mutex.ps1` (plasterki 1 s, `Slices`, `Get-LiveRunMutexRuleProblems`), `l5.ps1` (runner procesu), `lock.ps1` (komentarz), `MediaStation.Checks.psm1` (`Start-CheckChildProcess`: cztery parametry opcjonalne).
- (auto) Odmowa sprawdza przełącznik przed rodzajem checkoutu; powody `live-run-off` i `worktree`. Odpowiedź gita, której nie ma, jest `worktree`.
- (auto) Drzewo biegu leży w `<ReportRoot>\tree`; folder, który nie jest worktree repozytorium, i zarejestrowany folder bez `.git` nie są ruszane (`no-build`). Zarejestrowane drzewo bez folderu wraca przez `worktree add --force --detach` (bez `worktree prune`, które dotyka wszystkich worktree repo).
- (auto) Zmienne środowiska zdejmuje się przez `Remove-Item Env:\...`, nie przez `[Environment]::SetEnvironmentVariable($nazwa, $null)`: w pwsh 7 to zostawia zmienną pustą (dziecko widzi `GIT_*`). Pierwsza bramka była przez to czerwona w `live-run [7]` (5 przypadków; 5.1 zielone); poprawka `5a74f27b`, bramka druga zielona. Przyczyna leżała w moim kodzie, więc nie ma wpisu DW.
- Po review: `.git` w drzewie, `GIT_*` zdejmowane też dla dzieci runnera (`GITENV 0` w fałszywym checku), `.gitignore` w repo testowym (dowód na `-x`), strażnik `-TestStart` z repo skryptu w temp i przypadkami na każdy klucz spec, przypadek konfiguracji z commitu, limit 0,15 min w przypadku `process-runner-call-limit`, czyszczenie `MS_FOREGROUND_LOCK_OWNER` na czas grupy `Invoke-StartCases`.
- `tickets.py note` dla wpisu 18 NIE wykonano: `uv run _bmad/method/scripts/tickets.py ... note epic-zywy-bieg-raz-na-epike 18 "..."` zwraca `{"error": "store is nimbalyst: add the note through the store, not this script"}`. Notka (miejsce i forma klucza: tylko `live_run` pod `[workflow]` w `_bmad/custom/fp-lead-core.toml`, goła `true` lub `false`, każda inna forma to wyłączony) idzie do `Open` w handoffie: dodaje ją sesja w głównym checkoucie przez narzędzia trackera (AGENTS.md, „Sessions”: tracker tylko w głównym checkoucie).
- `deferred-work.md`: DW-506, DW-513, DW-518 `status: done 2026-12-21`; DW-519 część reguły zamknięta, tekst bramki w `open` z ownerem wpis 21 razem z DW-448. Nowe wpisy DW: brak (żadne znalezisko review medium/high nie zostało otwarte), więc `deferred: []`.
- `git diff adf8a6e3 -- tools/run-gates.ps1 _bmad/custom/fp-lead-core.toml AGENTS.md .agents` puste. `git grep -n "entry 17\|entry 14" -- tools` bez trafień.
## Plan Change Log

## Review Triage Log

**Przegląd 2026-12-21, ALDER.** Jeden niezależny recenzent (agent bez kontekstu dev, tylko odczyt, diff względem `adf8a6e3` plus nowy `start.ps1`). Trasa `full`, ryzyko `high`. Ocena: brak znalezisk `high`; 10 znalezisk (4 medium, 3 low-medium, 3 low). Wynik po triage: 8 poprawionych, 2 pominięte (low). Żadne znalezisko medium/high nie zostaje otwarte, więc `deferred` jest puste i nie ma wpisu `DW-NEW-6.17-<k>`.

| # | Waga | Znalezisko | Decyzja |
|---|------|------------|---------|
| 1 | medium | `checkout --force` i `clean -ffdx` na folderze drzewa bez sprawdzenia, że to jego własny worktree | poprawione: `Invoke-LiveRunPrepare` wymaga pliku `.git` w drzewie, inaczej `no-build` i folder nietknięty |
| 2 | medium | dzieci runnera (checki, npm, publish, L5) dziedziczą `GIT_*` | poprawione: `Invoke-LiveRunProcess` zdejmuje `GIT_*` na czas startu dziecka i przywraca; fałszywy check drukuje `GITENV <n>` i w `start-full-run-on-fakes` musi być 0 |
| 3 | medium | `-x` w `clean -ffdx` bez dowodu | poprawione: repo testowe ma `.gitignore` z `node_modules/`, więc śmieć `web\node_modules\x` jest ignorowany i znika tylko przy `-x` (`start-existing-tree-is-put-on-the-new-sha`) |
| 4 | medium | dwie reguły strażnika `-TestStart` nie mogą zczerwienieć | poprawione: repo skryptu w teście leży w temp; przypadki `repoRoot is this repository`, `repoRoot holds tools\live-run.ps1`, `idle.lock.path`, `idle.lock.log`, `buildLog`, `idle.gateMutex.name` |
| 5 | low-medium | `git worktree prune` działa na całe repo | poprawione: bez `prune`; zarejestrowane drzewo bez folderu wraca przez `worktree add --force --detach` (sprawdzone ręcznie i przypadkiem z usuniętym folderem) |
| 6 | low-medium | test AST nie czyta ciała `catch` ani kolejności `WaitOne` | pominięte (low): test pilnuje obecności reguły, ze złym `catch` nadal zielony; zostaje w DW-519 (część „tekst bramki” i tak idzie do wpisu 21 z DW-448) |
| 7 | low-medium | prawdziwa ścieżka konfiguracji (`git show`, plik tymczasowy, `Read-IdleMachineConfig`) bez przypadku | poprawione: `start-reads-the-idle-config-of-the-commit` (z sekcją maszyny: bieg; bez sekcji: `busy`, kod 2, nic nie startuje) |
| 8 | low | limit 0,1 min i pułap 18 s kruche pod obciążeniem | poprawione: limit 0,15 min, pułapy 25 s i 19 s |
| 9 | low | wyjście dziecka czytane jako UTF-8 (strona kodowa OEM) i stdout przed stderr | pominięte (low): sądzą tylko linie `STEP`, ASCII; wynik nie zależy od kolejności |
| 10 | low | self-test pod żywym biegiem (zmienna `MS_FOREGROUND_LOCK_OWNER`) | poprawione: `Invoke-StartCases` czyści zmienną na czas grupy i przywraca w `finally` |

Po poprawkach pełny `-SelfTest` biegnie od nowa (pwsh 7 i 5.1); wyniki w `## Verification`.

## Design Notes

Maszyna planu: ALDER (`ALDER`, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`), 2026-12-21; baza `adf8a6e3` (`git merge-base --is-ancestor` exit 0); git 2.45.1. Plan nie uruchamiał testów.

Decyzje (2026-12-21 (auto), Plan 6.17):

1. **Odmowa bez raportu.** AD-21 krok 1 i verify (1): „nic nie jest wykonane”. Folder raportu jest pod `%LOCALAPPDATA%\MediaStation`, więc odmowa go nie tworzy. Powód stoi w linii `REFUSED <reason>: <detail>` na stdout przed linią `LIVE-RUN`; żadna inna linia nie zaczyna się od `LIVE-RUN `. `live-run-off` i `worktree` to powody skryptu, nie kroku: nie wchodzą do `$script:StepReasons`. Najpierw przełącznik, potem worktree (kolejność AD-21).
2. **Czytnik przełącznika bez parsera TOML.** Windows PowerShell 5.1 nie ma parsera TOML. Czytnik zna tylko nagłówki sekcji i linie `klucz = wartość` w `[workflow]`. Każda niepewność to „wyłączone” (kierunek bezpieczny). Wpis 18 dostaje notkę (`tickets.py note`).
3. **SHA i mapa z `master` na starcie.** SHA z `refs/heads/master` (wspólne repo, nie HEAD checkoutu). Mapa i config z `git show <sha>:...` przed potokiem, bo plan pozycji powstaje przed decyzją bezczynności, a drzewo dopiero po locku. Drzewo dostaje ten sam SHA, więc plan, checki i raport (`sha`) mówią o jednym commicie. Kod skryptu biegnie z checkoutu, z którego go uruchomiono (AD-21: z głównego checkoutu).
4. **`-Prepare` w potoku po locku.** AD-21: bezczynność, lock, worktree, pozycje. Lock chroni drzewo przed drugim biegiem (drugi bieg widzi lock w decyzji). Build trwa minuty bez haka wejścia, więc po nim jest decyzja `between-items` od startu builda (`after: build`), jak po czekaniu na mutex (6.16). Bez `-Prepare` (wszystkie przypadki 6.6-6.16) potok jest bez zmian.
5. **`no-build` dla każdego błędu drzewa i builda.** AD-22: `no-build` to brak wyjścia builda, Lead go nie ponawia. Błąd `npm ci` przez sieć jest przejściowy, ale zostaje `no-build` (Open dla Winstona). Brak `refs/heads/master` albo błąd `git show` to błąd skryptu (`live-run: ...`, kod 2), nie pozycja.
6. **Drzewo czyste przy każdym biegu.** `checkout --detach --force` i `clean -ffdx`: brak starych `node_modules`, `bin`, `obj` i plików generowanych. Koszt: pełny `npm ci` i `dotnet publish` przy każdym biegu (minuty). Folder obcy zostaje (skrypt nie usuwa danych, których nie zna).
7. **Jeden runner procesu.** Checki, L5 i kroki budowy idą przez `Invoke-LiveRunProcess` (DW-513: zatrzymanie przy realnym wejściu; limit czasu, 30 min domyślnie dla wywołania i kroku). Przekierowanie do plików, nie do potoków: przeżyty proces wnuka trzymałby potok (DW-478). Start przez `Start-CheckChildProcess` modułu: jedno miejsce reguły `__COMPAT_LAYER` (DW-476; 6.9 Open 3). Argumenty jako jeden cytowany ciąg, bo `Start-Process -ArgumentList` łączy elementy spacją bez cytowania. Wywołanie po limicie daje brak linii `STEP` → `could-not-run no-step-line` (reguła AD-22 bez zmian).
8. **DW-518: kolejność lock → build → mutex zostaje, czekanie w plasterkach.** Lock trzyma cały bieg z założenia (AD-21), więc czekanie na mutex nie zmienia czasu, w którym inni czekają. Limit 60 min jest poniżej limitu `Wait-ForegroundLock` (240 min). Plasterki po 1 s dają przerwanie (Ctrl+C) bez zmiany wyniku. Open dla Winstona: AD-21 krok 5.
9. **DW-519: test AST, bez zmiany `run-gates.ps1`.** Notes epiki (2026-12-11): ticket, który zmienia `tools/run-gates.ps1`, bierze też DW-448. Zmiana tekstu bramki („another gate run or live run holds it”) jest kosmetyczna, a DW-448 dodałby testy odczytu `dotnet --version` do biletu o wysokim ryzyku. Część „reguła” zamyka `gate-mutex-rule-is-the-gate-one`; część „tekst” idzie do wpisu 21 razem z DW-448.
10. **`-TestStart` zamiast podmiany prawdziwej ścieżki.** Prawdziwa ścieżka przyjmuje tylko `-Trigger` i `-Scope`; każdy parametr testowy bez przełącznika testowego to odmowa (nikt nie przekieruje prawdziwego biegu). Przypadek dziecka z prawdziwą ścieżką (bez przełącznika) jest tylko jeden: brak `-Trigger` (odmowa przed odczytem tomla), bo self-test może biec w głównym checkoucie z `live_run = true`. Pełny bieg w teście idzie przez `-TestStart` i tę samą funkcję `Invoke-LiveRunStart`, z gitem na prawdziwym tymczasowym repo i fałszywymi krokami budowy.
11. **`probe` i `measure`** biegną dziś na tym samym planie mapy; ich plan daje epic-nocna-sonda-dryfu.
12. **Komentarze „desktop case of entry 14”** usunął już 6.15 (`git log -S`: dodane w `92410c17`, usunięte w `fe07f96b`); dziś stoi „DW-515”. Dev sprawdza `git grep -n "entry 14" -- tools/live-run.ps1 tools/live-run` (brak trafień) i nie zmienia tych linii.
13. **Koszt czasu bramki.** Nowe przypadki tworzą repo git i procesy (ok. 30-90 s na edycję) plus 5 dzieci `-BreakRule`. Grupa startu pod obcą regułą nie biegnie. Dev zapisuje czas self-testu przed i po zmianie w obu edycjach.

Specyfikacja `-TestStart` (przykład):

```json
{ "repoRoot": "%TEMP%\\lr-start-x\\repo", "tree": "%TEMP%\\lr-start-x\\tree", "reportRoot": "%TEMP%\\lr-start-x\\reports",
  "lockPath": "%TEMP%\\lr-start-x\\foreground.lock", "callTimeoutMinutes": 1,
  "idle": { "lock": { "real": true }, "l5": { "caseLines": ["CASE PASS c-pass"] } },
  "build": { "npm-ci": { "exit": 0 }, "dotnet-publish": { "exit": 0, "exe": true } } }
```

## Verification

**Commands:**
- `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` -- expected: exit 0, `SELFTEST PASS: <n> cases` (bazowo 197), czas przed i po; log `%TEMP%\mediastation-briefs\6.17-dev-selftest-<k>-pwsh7.log`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest` -- expected: to samo w 5.1; log `...-ps51.log`.
- `pwsh -NoProfile -File tools/live-run.ps1 -Trigger epic -Scope epic-zywy-bieg-raz-na-epike` -- expected: exit 2, `REFUSED live-run-off: ...`, ostatnia linia `LIVE-RUN could-not-run none`; potem `Test-Path "$env:LOCALAPPDATA\MediaStation\live-runs\tree"` = `False` (gdy było `False` przed).
- `pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan` -- expected: exit 0, `PLAN invocations=34 run=33 skip=1 bad=0 l5=2`.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- expected: exit 0 (zmiana `Start-CheckChildProcess`).
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` (raz) -- expected: exit 0, 0 failed; log `%TEMP%\mediastation-briefs\6.17-dev-test-<k>.log`, nazwy czerwonych testów w planie.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 6.17` (w tle, limit 45 min lub więcej) -- expected: `GATE PASS`, `MAP covered=33 live-only=252 gap=0`, `PASS live-run [5.1]` i `[7]`.
- `git diff adf8a6e3 -- tools/run-gates.ps1 _bmad/custom/fp-lead-core.toml AGENTS.md .agents` -- expected: puste.
- `git diff --stat` po każdej edycji pliku CRLF -- expected: tylko linie ticketu.
**Results (dev, 2026-12-21, ALDER `B760 Pro RS/D4`):**
- `pwsh -File tools/live-run.ps1 -SelfTest`: pierwszy przebieg po kodzie (log `6.17-dev-selftest-2-pwsh7.log`) exit 1, 1 z 226 (`start-existing-tree-is-put-on-the-new-sha`: dwa foldery biegu; poprawka w `Invoke-StartRun`); przebieg po poprawce (log `6.17-dev-selftest-3-pwsh7.log`) exit 0, `SELFTEST PASS: 226 cases`. Baza miała 197 przypadków; baza w pwsh 7 dała 1 czerwony (`no-switch-exit-2-and-nothing-starts`, oczekiwał tekstu `built by entry 17`; zmieniony na odmowę parametrów) przy `SELFTEST FAIL: 1 of 197` (log `6.17-dev-selftest-1-pwsh7.log`). Czas jednego pełnego przebiegu około 30 do 50 min (pętla 24 reguł `-BreakRule`, każda to dziecko z pełnym self-testem); dwa przebiegi równolegle (pwsh 7 i 5.1) około 35 min. Po review: 227 przypadków.
- `powershell -File tools/live-run.ps1 -SelfTest` (5.1): `SELFTEST PASS: 226 cases` (log `6.17-dev-selftest-3-ps51.log`), exit 0.
- Wszystkie przypadki `start-*`, `process-runner-*`, `gate-mutex-wait-in-slices`, `gate-mutex-rule-is-the-gate-one` i `break-rule-live-run-key-is-red`, `break-rule-worktree-check-is-red`, `break-rule-build-stop-is-red`, `break-rule-call-limit-is-red`, `break-rule-input-stop-is-red` mają `CASE PASS`.
- `pwsh -File tools/live-run.ps1 -Trigger epic -Scope epic-zywy-bieg-raz-na-epike`: exit 2, `REFUSED live-run-off: live_run is not set in [workflow] of ...fp-lead-core.toml`, ostatnia linia `LIVE-RUN could-not-run none`; `Test-Path "$env:LOCALAPPDATA\MediaStation\live-runs\tree"` = `False` przed i po; brak pliku locka.
- `pwsh -File tools/live-run.ps1 -ShowPlan`: exit 0, `PLAN invocations=34 run=33 skip=1 bad=0 l5=2`.
- `pwsh -File tools/check-checks-module.ps1 -NoDesktop`: exit 0, `All module cases passed.` (log `6.17-dev-checks-module.log`).
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` (raz): exit 0, `total: 6441 failed: 0 succeeded: 6441 skipped: 0`, czerwonych testów brak (log `6.17-dev-test-1.log`).
- `git diff adf8a6e3 -- tools/run-gates.ps1 _bmad/custom/fp-lead-core.toml AGENTS.md .agents`: puste.
- Bramka 1 (`tools/run-gates.ps1 -Ref 6.17`, commit `c7e70317`, log `6.17-dev-gate.log`): `GATE FAIL`, krok `selftests` `live-run [7]`: 5 z 227 przypadków (`start-full-run-on-fakes`, `start-exception-after-build-gives-everything-back`, `start-reads-the-idle-config-of-the-commit`, `pipeline-real-lock-child-sees-own`, `start-child-full-run-red`); przyczyna w moim kodzie (pusta zmienna po `SetEnvironmentVariable($nazwa, $null)` w pwsh 7), nie z zewnątrz.
- Bramka 2 (`tools/run-gates.ps1 -Ref 6.17`, commit `5a74f27b`, log `6.17-dev-gate-2.log`): `GATE PASS`; `MAP covered=33 live-only=252 gap=0`; `DOTNET passed=6441 failed=0 skipped=0 desktopExcluded=110`; `RUNNER dotnet passed=3813`, `vitest passed=2476`, `vitest-edge passed=112`, `node passed=175`, `selftest passed=5334`, `check passed=1836 skipped=16` (wszystkie `failed=0`); krok `selftests` 1214,7 s; `live-run` w obu edycjach `SELFTEST PASS: 227 cases`.

**Live (not-applicable: live checks off):**
- Prawdziwy bieg `tools/live-run.ps1 -Trigger epic -Scope <epika>` z `live_run = true` z głównego checkoutu: drzewo pod `%LOCALAPPDATA%\MediaStation\live-runs\tree`, prawdziwy `npm ci` i `dotnet publish`, prawdziwe checki, L5 obok bramki, hak LL -- not-applicable, live checks off (także `live_run` nie istnieje do wpisu 18 i zostaje `false` do końca epiki 6).
- Zatrzymanie prawdziwego checku przy realnym wejściu człowieka -- not-applicable, live checks off (DW-515: hak bez testu na pulpicie).

## Auto Run Result

Status: built

**Dev 6.17, 2026-12-21, ALDER** (`B760 Pro RS/D4`). Baza `adf8a6e3`, trasa `full`, ryzyko `high`. Commity `c7e70317`, `6457c98a`, `5a74f27b`. `GATE PASS` (bramka 2, `MAP covered=33 live-only=252 gap=0`, `DOTNET passed=6441 failed=0`, `live-run` 5.1 i 7: 227 przypadków). Review niezależny: 10 znalezisk, 8 poprawionych, 2 pominięte (low); `deferred: []`. Żywe pozycje: not-applicable, live checks off. Otwarte: notka `tickets.py note` dla wpisu 18 niewykonana (store `nimbalyst`), do dodania z głównego checkoutu; AD-21 krok 5 (kolejność lock, build, mutex) do Winstona.