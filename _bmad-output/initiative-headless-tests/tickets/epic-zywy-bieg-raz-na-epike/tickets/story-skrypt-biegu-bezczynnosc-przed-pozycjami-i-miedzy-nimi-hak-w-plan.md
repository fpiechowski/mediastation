---
title: 'Skrypt biegu: bezczynność przed pozycjami i między nimi, hak wejścia LL (user-returned), wpis idleVerdict'
type: feature
ticket: '11'
created: '2026-12-13'
status: built
baseline_revision: '12c431b9f4f0f18251d49bb190ca17c3fd358cdf'
route: full
route_source: pinned
risk: high
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 1
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: []
deferred:
  - summary: 'DW-NEW-6.11-1: Realne wejście nie zatrzymuje procesu checku; zatrzymanie należy do invokera wpisu 17'
    evidence: 'Potok ocenia wywołanie po jego końcu (`Stop` obserwatora po wyniku invokera); check przerwany wejściem człowieka biegnie do końca albo do limitu czasu. Obserwator ma `Peek()` dla invokera z limitem czasu.'
    location: 'tools/live-run/report.ps1 (Invoke-LiveRunPipeline), tools/live-run/idle.ps1 (New-LiveRunInputHookWatch, Peek)'
    severity: medium
  - summary: 'DW-NEW-6.11-2: Pozycja, która zostawia MediaStation, pełny ekran albo żądanie ekranu, zatrzymuje bieg jako busy'
    evidence: 'Między wywołaniami pomijany jest tylko sygnał lock (AD-21, decyzja (a) DW-511); stan zostawiony przez wywołanie daje następnej decyzji busy, a reszta wywołań dostaje could-not-run busy.'
    location: 'tools/live-run/report.ps1 (Invoke-LiveRunPipeline, decyzja between-items)'
    severity: medium
  - summary: 'DW-NEW-6.11-3: Hak LL nie ma testu na pulpicie: offsety flag, flagi SendInput i ruch kursora przez SetCursorPos są niezweryfikowane'
    evidence: 'Self-test sprawdza mapowanie flag na liczbach i kompilację typu haka; hak nigdy nie startuje bez pulpitu (wpis 14).'
    location: 'tools/live-run/idle.ps1 (MediaStationLiveRun.InputHook, ConvertTo-LiveRunInputEvent)'
    severity: medium
---

<intent-contract>

## Intent

**Problem:** Potok `Invoke-LiveRunPipeline` (6.8) uruchamia pozycje biegu jedną po drugiej i nie pyta, czy ktoś używa komputera. `Get-IdleVerdict` (6.10) istnieje w module, ale nikt go nie woła: nie ma decyzji przed pierwszą pozycją, decyzji między pozycjami, słuchania wejścia w trakcie pozycji ani wpisu `idleVerdict` w `run.jsonl`. Bez tego żywy bieg może biec przy użytkowniku (R4, Done when 2 epiki, AD-21 „Między pozycjami i w trakcie pozycji”).

**Approach:** Nowy plik funkcji `tools/live-run/idle.ps1`: czyste decyzje (flagi zdarzeń LL na `injected`, realne wejście z listy zdarzeń, próg między pozycjami od końca poprzedniej pozycji, decyzja bezczynności z obsługą błędu odczytu) i cienka warstwa Win32 (hak LL i czytnik faktów dla wpisu 17). Potok dostaje szwy: fakty bezczynności, config maszyny, obserwator wejścia i lock. Zatrzymanie biegu daje każdemu wywołaniu, które nie biegło, powód zatrzymania (`busy`, `locked`, `user-returned`), a `Get-LiveRunItemResults` (plan.ps1) zamienia to na `could-not-run` pozycji. Każda decyzja to zdarzenie `idleVerdict`. Testy biegną na fałszywych faktach, fałszywym obserwatorze i fałszywym locku, w pamięci i w dziecku `-TestPipeline`.

## Boundaries & Constraints

**Always:**
- Maszyna planu: ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Baza `12c431b9` (`git merge-base --is-ancestor 12c431b9f4f0f18251d49bb190ca17c3fd358cdf HEAD`: exit 0). 6.1-6.10, 6.22 i 6.23 są scalone na tej bazie.
- „Pozycja biegu” w AD-21 to jedno wywołanie planu, które biegnie (`Runs`), bo skrypt uruchamia wywołania, a nie pozycje mapy; pozycje mapy z tym samym `run` biegną razem (AD-22, „Jeden bieg na wywołanie”). Decyzja (2026-12-13 (auto)).
- Decyzję bezczynności podejmuje tylko `Get-IdleVerdict` z modułu (bez kopii). Lista powodów i wynik powodu są z modułu (`$script:StepReasons`: `busy`, `locked`, `user-returned` już są). Bilet nie dodaje powodu.
- Kolejność w potoku (AD-21, kroki 2, 3, 5, 6): `start`, retencja, plan, decyzja przed pierwszym wywołaniem (z sygnałem `lock`), wzięcie locka (szew), wywołania po kolei z decyzją przed każdym następnym (`-BetweenItems`), obserwator wejścia wokół każdego wywołania, zwolnienie locka w `finally`, raport.
- Między wywołaniami próg sygnału `input` to `InputReadAt` z faktów minus koniec poprzedniego wywołania, w pełnych sekundach w dół (DW-511 b, komentarz `Get-IdleFacts`). Brak `InputReadAt` albo wynik ≤ 0 daje próg 0, a `Get-IdleVerdict` daje wtedy `input:unreadable` (bezpieczny kierunek).
- Zatrzymanie biegu: wywołania, które nie biegły, dostają powód zatrzymania; ich pozycje dostają `could-not-run` z tym powodem. Pozycje `needsPerson` zostają `not-applicable needs-person`, pozycje `bad-run` zostają `fail bad-run`. Werdykt i kod wyjścia liczy dalej `Get-LiveRunVerdict` (6.8).
- Decyzja o realnym wejściu to czysta funkcja na zdarzeniach z flagą `injected`. Hak tylko zapisuje surowe zdarzenia (rodzaj, flagi, czas) i nie decyduje.
- Każde wywołanie `Get-IdleVerdict` i każda decyzja obserwatora to jedno zdarzenie `idleVerdict` w `run.jsonl` z polami AD-21 (Design Notes).
- Szwy faktów i obserwatora są w `Invoke-LiveRunPipeline` obowiązkowe: brak szwu to błąd skryptu (`LIVE-RUN could-not-run none`, kod 2), nigdy cichy prawdziwy odczyt ani prawdziwy hak w teście. Szew locka ma domyślnie brak działania do wpisu 12.
- `-TestPipeline` zawsze podaje fałszywe szwy: z pliku `-IdleFakePath` albo, bez niego, fakty „wszystko bezczynne”, brak zdarzeń wejścia i brak locka. Istniejące przypadki potoku nie zmieniają wyniku.
- PowerShell 5.1 i 7. C# w `Add-Type` w składni C# 5 (bez `?.`, `$"..."`, członków `=>`), jak typ `IdleNative` modułu.
- Nowe pliki i edycje: CRLF, tylko ASCII, strażnik dot-source w linii 1 (jak `plan.ps1` i `report.ps1`).
- Testy piszą tylko do folderu tymczasowego; nie piszą do prawdziwego `%LOCALAPPDATA%\MediaStation` i nie czytają prawdziwego `foreground.lock` (strażnik 5.10).

**Never:**
- Żadnej zmiany `tools/MediaStation.Checks.psm1` (`Get-IdleVerdict`, `Get-IdleFacts`, `Read-IdleMachineConfig`, `$script:StepReasons`), `tools/check-checks-module.ps1`, `tools/run-gates.ps1`, `tools/run-all-check-selftests.ps1`, `tools/coverage-map.*`, `tools/live-run.config.json`, `AGENTS.md`, `_bmad/custom/*`, architektury. Nowy krok bramki: nie (self-test skryptu już jest w kroku `selftests` w obu edycjach).
- Prawdziwy `foreground.lock` (zapis, `MS_FOREGROUND_LOCK_OWNER`) to wpis 12. Prawdziwa ścieżka bez przełączników zostaje `exit 2` z tekstem `built by entry 17`; odmowa `live_run`, worktree biegu, limit czasu wywołania i zatrzymanie procesu checku to wpis 17.
- Żaden test nie instaluje prawdziwego haka LL, nie woła prawdziwego `Get-IdleFacts` w potoku i nie czeka na prawdziwe wejście. Hak nie ma testu bez pulpitu: jego prawdziwy bieg to przypadek pulpitu (`-DesktopOnly` dopiero we wpisie 14), którego build nie uruchamia.
- Bez pomijania sygnałów między wywołaniami poza `lock` (DW-511 a, decyzja w Design Notes). Bez decyzji o DW-500..504 (żaden nie dotyczy tego biletu).
- Bez żywego checku, aplikacji, Edge i konta Netflix.

## I/O & Edge-Case Matrix

Fakty jak w `Get-IdleFacts` (6.10). „Bezczynne” = fakty, dla których `Get-IdleVerdict` daje `idle`. Plan z dwoma wywołaniami A i B (każde z jedną pozycją `live-only`), chyba że wiersz mówi inaczej.

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Wszystko bezczynne | 2 decyzje bezczynne (przed A, między A i B), brak zdarzeń wejścia, lock przyjęty | A i B biegną, lock wzięty raz i zwolniony raz; werdykt z linii `STEP`; 2 zdarzenia `idleVerdict` z fazą `before-first-item` i `between-items` oraz 2 z fazą `during-item` | — |
| `busy` przed pierwszym | decyzja 1 `busy` (np. `display-required` true) | żadne wywołanie nie biegnie (licznik 0), lock nie wzięty, pozycje A i B `could-not-run busy`, werdykt `could-not-run`, kod 2, ostatnia linia `LIVE-RUN could-not-run <ścieżka report.json>` | — |
| `locked` przed pierwszym | decyzja 1 `NotificationState` 1 | jak wyżej, powód `locked` | — |
| `lock` zajęty przed pierwszym | decyzja 1 z `LockState` `held` | `busy` (sygnał `lock` liczy się przed pierwszym) | — |
| Lock odmówiony | decyzja 1 bezczynna, szew locka zwraca `$false` albo rzuca | żadne wywołanie nie biegnie, A i B `could-not-run busy`, zdarzenie `lock` z `ok: false`, brak zwolnienia | wyjątek szwu nie przerywa potoku |
| `busy` między | decyzja 1 bezczynna, decyzja 2 `busy` | A biegnie, B nie; pozycja B `could-not-run busy`; lock zwolniony raz; kod 2 (albo 1, gdy A ma `fail`) | — |
| `locked` między | decyzja 2 `NotificationState` 1 | jak wyżej, powód `locked` | — |
| Lock między | decyzja 2 z `LockState` `held` | sygnał pominięty (`-BetweenItems`): B biegnie | — |
| Próg od końca | koniec A = T; decyzja 2: `InputReadAt` = T+60 s, `InputIdleS` 70 | próg 60 s, `idle`; B biegnie (próg configu 30 min nie liczy się) | — |
| Wejście po końcu | decyzja 2: `InputReadAt` = T+60 s, `InputIdleS` 50 | `busy` z `input`; B nie biegnie | — |
| Brak `InputReadAt` | decyzja 2 bez `InputReadAt` albo `InputReadAt` < T | próg 0, `input:unreadable`, `busy` | — |
| Realne wejście w trakcie | zdarzenia A: klawiatura `flags` 0 | pozycja A `could-not-run user-returned` (także gdy A ma `FAIL`), B nie biegnie i ma `could-not-run user-returned`, lock zwolniony, kod 2 | — |
| Wstrzyknięte w trakcie | zdarzenia A: klawiatura `flags` 0x10, mysz `flags` 0x01 | A ocenione z linii `STEP`; B biegnie | — |
| Flagi | klawiatura 0x10, 0x12, 0x00, 0x01; mysz 0x01, 0x03, 0x00, 0x10; rodzaj nieznany; brak flag | `injected`: true, true, false, false; true, true, false, false; false; false | nieznane = realne (bezpieczny kierunek) |
| Obserwator nie startuje | szew `Start` rzuca przed B | B nie biegnie, pozycja B `could-not-run busy`, `idleVerdict` z fazą `during-item` i `reasons` `input-hook:unreadable` | — |
| Błąd odczytu faktów | szew faktów rzuca albo config `$null` | decyzja `busy` z `reasons` `idle-check:error` (albo `config`), komunikat w zdarzeniu | nigdy wyjątek potoku |
| Bez wywołań | plan bez wywołań `Runs` (pusta mapa, same `needsPerson`) | brak decyzji, brak locka, wynik jak dziś | — |
| `bad-run` przy `busy` | mapa z pozycją `bad-run`, decyzja 1 `busy` | pozycja `bad-run` `fail bad-run`, reszta `could-not-run busy`, werdykt `red`, kod 1 | — |
| Wyjątek w trakcie | lock wzięty, potem wyjątek skryptu | lock zwolniony w `finally`, `LIVE-RUN could-not-run none`, kod 2 | zdarzenie `error` |
| Przypadek ujemny | `-BreakRule injected` | `CASE FAIL input-verdict-real-and-injected`, kod 1 | — |

</intent-contract>

## Code Map

- `tools/live-run/report.ps1:233-304` -- `Invoke-LiveRunPipeline`: tu wchodzi przepływ. Pętla wywołań `:265-278` (`& $Invoker $scriptPath $arguments`, zdarzenie `invocation`), wyniki `:280` (`Get-LiveRunItemResults`), raport `:284-293`, `catch` `:295-303` (kod 2, `LIVE-RUN could-not-run none`). Szwy dziś: `-Invoker`, `-Clock`, `-Machine`, `-Sha`; `& $emit <nazwa> <dane>` pisze zdarzenie przez `Write-LiveRunEvent` (`:193-203`, pola `ts`, `runId`, `event`). Nie zmieniaj werdyktu, retencji, raportu ani linii `RESULT`.
- `tools/live-run/plan.ps1:191-244` -- `Get-LiveRunItemResults -Items -Plan -Output`. Dodaj opcjonalny `-Stopped` (słownik porządkowy, klucz wywołania -> `{ Reason; Evidence }`): wywołanie z tego słownika daje każdej swojej pozycji (z `run` i bez `run`, `:219-239`) werdykt `could-not-run <powód>` ze stanem `stopped`, bez czytania linii. Bez `-Stopped` wyniki bez zmian. `ConvertTo-LiveRunExcluded` (`:176-184`) zostawia taki werdykt bez zmiany; ranga `$script:LiveRunRank` (`:24`) bez zmian.
- `tools/live-run/idle.ps1` -- NOWY plik (Tasks). Wzór nagłówka i strażnika: `tools/live-run/plan.ps1:1-24`.
- `tools/live-run.ps1:88-111` -- parametry i dot-source (`plan.ps1`, `report.ps1`, `verdict.ps1`); dodaj dot-source `idle.ps1`, parametr `-IdleFakePath` i nowe wartości `-BreakRule` (`ValidateSet` `:92`). `-TestPipeline` `:1010-1042`: przekaż fałszywe szwy do potoku (`:1032`). Pomoc `:1-87`: synopsis i opis z ticketem 6.11, usuń 11 z listy „NOT in this ticket” (`:38-40`), opisz `-IdleFakePath` i nowe `-BreakRule`. Ścieżka bez przełączników `:1048-1049` bez zmian (przypadek `no-switch-exit-2-and-nothing-starts`).
- `tools/live-run.ps1` self-test: `Invoke-RuleCases` `:229-525` (w pamięci, biegnie też pod `-BreakRule`), `Invoke-ProcessCases` `:627-977` (dzieci, folder tymczasowy, licznik `LIVE_RUN_FAKE_COUNT`, fałszywe checki `:632-638`), `Invoke-PipelineChild` `:535-549`, `Get-PipelineProblems` `:551-625`, `Invoke-BreakRuleCases` `:979-988` (słownik reguła -> przypadek), `Invoke-LiveRunSelfTest` `:990-1007`. Dwa przypadki wołają potok w procesie bez nowych szwów: `pipeline-seams-and-an-invoker-that-throws` (`:925`) i `pipeline-late-failure-writes-an-error-event` (`:959`); dodaj im fałszywe szwy (bezczynne fakty, brak zdarzeń), wynik bez zmian.
- `Get-PipelineProblems` sprawdza, że każda pozycja ma `STEP ` w `evidence` (`:599`) i że jest zdarzenie `invocation` (`:618`). Dla nowych przypadków dodaj parametr (np. `-StoppedIds`), który dla tych pozycji sprawdza dowód zatrzymania zamiast linii `STEP`, a przy zerze wywołań nie wymaga zdarzenia `invocation`; stare przypadki sprawdzają to samo co dziś.
- `tools/MediaStation.Checks.psm1:538-664` -- `Get-IdleVerdict -Facts -Config [-InputThresholdS] [-BetweenItems]` (wynik: `idle`, `result`, `reason`, `reasons`, `inputIdleS`, `notificationState`, `xinput`, `displayRequired`, `processes`); `:457-536` `Get-IdleFacts [-Config] [-LockPath] [-XInputWindowS 60]` (pole `InputReadAt`, odczyt po oknie XInput); `:403-455` `Read-IdleMachineConfig [-Path] [-ComputerName]`. Wszystkie eksportowane; tylko do odczytu. `Add-Jsonl` i `Write-CaseResult` też z modułu.
- `tools/check-checks-module.ps1:762` -- reguła `single-source`: żadna funkcja w `tools/*.ps1` nie ma nazwy funkcji modułu. Nazwy w `idle.ps1` zaczynaj od `LiveRun` (np. `Get-LiveRunInputVerdict`), nigdy `Get-IdleVerdict`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:5412` -- DW-511 (`status: open`): dostaje linię `update:` i `status: closed` (Tasks).
- Stan `master` `12c431b9` z handoffów 6.10 i 6.23 (dev sprawdza i zapisuje w Implementation Notes przed zmianą): `live-run.ps1 -SelfTest` 96 przypadków w 5.1 i 7; `-ShowPlan` `PLAN invocations=32 run=31 skip=1 bad=0` (z 6.6; mogło się zmienić); bramka `MAP covered=33 live-only=252 gap=0`, `check-checks-module -NoDesktop` 333 `CASE`, czas bramki ok. 1200 s na ALDER.

## Tasks & Acceptance

**Execution:**
- [x] `tools/live-run/idle.ps1` -- nowy plik (CRLF, ASCII, strażnik dot-source). Czyste: `ConvertTo-LiveRunInputEvent -Kind -Flags [-Time]` (`keyboard`: `injected` = bit `0x10` `LLKHF_INJECTED`; `mouse`: bit `0x01` `LLMHF_INJECTED`; inny rodzaj = realne); `Get-LiveRunInputVerdict -Events` (`RealInput` bool, `Real`, `Injected` liczby, `First` pierwsze realne albo `$null`; zdarzenie bez `injected` typu bool = realne); `Get-LiveRunBetweenThreshold -InputReadAt -PreviousEndedAt` (pełne sekundy w dół, 0 przy braku albo ≤ 0); `Invoke-LiveRunIdleDecision -Facts <scriptblock> -Config -Phase -PreviousEndedAt -Next` (woła szew faktów z kontekstem `{ Phase; PreviousEndedAt; Index }`, potem `Get-IdleVerdict` z `-BetweenItems` i progiem dla fazy `between-items`; wyjątek szwu = wynik `busy` z `reasons` `idle-check:error` i komunikatem; zwraca werdykt i dane zdarzenia `idleVerdict`). `$script:LiveRunBrokenRule` psuje: `injected` (flaga czytana odwrotnie w `Get-LiveRunInputVerdict`), `between-threshold` (próg z configu zamiast od końca). Cienka warstwa (bez testu bez pulpitu poza kompilacją): `Get-LiveRunInputHookType` (leniwy `Add-Type` typu C#, np. `MediaStationLiveRun.InputHook`: wątek tła z `SetWindowsHookEx` `WH_KEYBOARD_LL` 13 i `WH_MOUSE_LL` 14, pętla `GetMessage`, wywołanie zwrotne tylko kolejkuje rodzaj, flagi (`KBDLLHOOKSTRUCT.flags` offset 8, `MSLLHOOKSTRUCT.flags` offset 12) i czas, `CallNextHookEx`; `Start()` rzuca, gdy hak nie powstał; `Stop()` wysyła `WM_QUIT` 0x12, zdejmuje haki, zwraca zdarzenia; `Peek()` daje zdarzenia do tej chwili dla wpisu 17), `New-LiveRunInputHookWatch` (szew `@{ Start; Stop }` na tym typie), `New-LiveRunIdleFactsReader -LockPath` (szew faktów na `Get-IdleFacts`). Komentarz nagłówka: AD-21, ticket 6.11, hak nie ma testu bez pulpitu (wpis 14), zatrzymanie checku przy realnym wejściu to wpis 17. -- AD-21; jedno miejsce decyzji.
- [x] `tools/live-run/plan.ps1` -- `Get-LiveRunItemResults -Stopped` (Code Map). Dowód pozycji zatrzymanej: `<klucz>: not run, the run stopped (<powód>)`, a dla wywołania z realnym wejściem `<klucz>: real input during the invocation (user-returned)`. -- wynik pozycji bez kopii reguł.
- [x] `tools/live-run/report.ps1` -- `Invoke-LiveRunPipeline`: parametry `-IdleFacts` (scriptblock), `-IdleConfig` (obiekt), `-InputWatch` (`@{ Start; Stop }`, każdy dostaje klucz wywołania), `-Lock` (`@{ Acquire; Release }`, domyślnie `Acquire` = `$true`, `Release` = nic; komentarz: wpis 12). Brak `-IdleFacts` albo `-InputWatch` = wyjątek na starcie (kod 2). Przepływ z Boundaries; zdarzenia `idleVerdict`, `lock` (`action` `acquire`/`release`, `ok`, `error`) i `stop` (`phase`, `reason`, `keys` niewywołanych); `-Stopped` do `Get-LiveRunItemResults`; zwolnienie locka w `finally` (także po wyjątku), tylko gdy wzięty. `$script:LiveRunBrokenRule` psuje: `idle-before-first` (decyzja przed pierwszym ignorowana), `idle-between` (decyzja między ignorowana). Bez wywołań `Runs` nie ma decyzji ani locka. -- AD-21 kroki 2, 3, 5, 6.
- [x] `tools/live-run.ps1` -- dot-source `idle.ps1`; `-IdleFakePath` (tylko test, czytany tylko z `-TestPipeline`; format w Design Notes); funkcja fałszywych szwów z pliku albo domyślnych (bezczynne fakty, brak zdarzeń, brak locka); `-BreakRule` przyjmuje `injected`, `between-threshold`, `idle-before-first`, `idle-between` (`-TestPipeline` dalej odmawia `-BreakRule`); pomoc z Code Map. -- szew testu bez prawdziwego haka i faktów.
- [x] `tools/live-run.ps1` (`-SelfTest`) -- przypadki z macierzy (nazwy wiążące, dev może dopisać więcej). W `Invoke-RuleCases` (w pamięci; przypadki potoku w procesie z fałszywym invokerem, zegarem, faktami, obserwatorem i lockiem we własnym folderze tymczasowym usuwanym w `finally`, bez procesu potomnego): `input-event-flags`, `input-verdict-real-and-injected`, `idle-between-threshold-since-end`, `idle-decision-error-is-busy`, `idle-run-all-idle`, `idle-run-busy-before-first-item`, `idle-run-locked-before-first-item`, `idle-run-lock-signal-before-first-item`, `idle-run-lock-refused`, `idle-run-busy-between-items`, `idle-run-locked-between-items`, `idle-run-lock-signal-skipped-between-items`, `idle-run-input-after-end-is-busy`, `idle-run-real-input-during-item`, `idle-run-injected-input-during-item`, `idle-run-watch-cannot-start`, `idle-run-no-invocation-no-decision`, `idle-run-bad-run-with-busy`, `idle-run-lock-released-on-error`, `idle-run-events-have-ad21-fields`. W `Invoke-ProcessCases` (kompilacja raz, poza dziećmi `-BreakRule`): `input-hook-type-compiles` (tylko `Get-LiveRunInputHookType` i obecność metod `Start`, `Stop`, `Peek`; `Start` nie jest wołane, hak nie powstaje); oraz (dziecko `-TestPipeline -IdleFakePath`, fałszywe checki, fałszywy lock jako plik w folderze tymczasowym z dziennikiem `acquire`/`release`): `pipeline-busy-before-first-item` (kod 2, ostatnia linia `LIVE-RUN could-not-run <ścieżka>`, licznik checków 0, dziennik locka pusty, plik locka nie istnieje, `idleVerdict` w `run.jsonl`), `pipeline-busy-between-items` (pierwszy check biegnie, drugi nie, dziennik `acquire`,`release`, plik locka nie istnieje po biegu), `pipeline-real-input-during-item`, `pipeline-injected-input-during-item`. W `Invoke-BreakRuleCases`: `injected` -> `input-verdict-real-and-injected`, `between-threshold` -> `idle-between-threshold-since-end`, `idle-before-first` -> `idle-run-busy-before-first-item`, `idle-between` -> `idle-run-busy-between-items`. Dwa istniejące przypadki w procesie dostają fałszywe szwy (Code Map). -- verify (1), (2), (3).
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- (1) DW-511: linia `update: 2026-12-13 (auto), ticket 6.11; ran on ALDER ...` z decyzjami (a), (b), (c) z Design Notes i `status: closed`. (2) Nowy wpis `### DW-NEW-6.11-1: Realne wejście nie zatrzymuje procesu checku; zatrzymanie należy do invokera wpisu 17` (severity medium, owner `epic-zywy-bieg-raz-na-epike` (wpis 17), dowód: potok ocenia wywołanie po jego końcu; obserwator ma `Peek()` dla invokera z limitem czasu). (3) Nowy wpis `### DW-NEW-6.11-2: Pozycja, która zostawia MediaStation, pełny ekran albo żądanie ekranu, zatrzymuje bieg jako busy` (severity medium, owner `epic-zywy-bieg-raz-na-epike`, dowód: decyzja (a) DW-511, sprawdzić w pierwszym żywym biegu; naprawa w sprzątaniu checku). Te same placeholdery na początku `summary` dwóch pozycji `deferred` planu. -- ryzyko resztkowe.
- [x] Bramka raz po wszystkich commitach (`tools/run-gates.ps1 -Ref 6.11`, w tle, limit ≥ 45 min, czekaj w tej samej turze) -- verify (4).
- [x] Plan -- Implementation Notes (stan `master` przed zmianą, liczba przypadków self-testu przed i po, commity), Verification z każdym poleceniem, kodem wyjścia i commitem, ścieżki logów i nazwy czerwonych testów. -- rekord dla Epic Leada (etap weryfikacji wyłączony).

**Acceptance Criteria:**
- Given drzewo po zmianach, when `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest`, then exit 0, `SELFTEST PASS: <n> cases` z `<n>` = baza + nowe przypadki, a `CASE PASS` jest dla każdej nazwy z Tasks i dla każdego przypadku z bazy.
- Given `tools/live-run.ps1 -SelfTest -BreakRule <r>` dla `r` w `injected`, `between-threshold`, `idle-before-first`, `idle-between`, when biegnie w pwsh 7, then kod 1 i `CASE FAIL` przypadku z Tasks.
- Given fałszywe fakty `busy` dla pierwszej decyzji w pliku `-IdleFakePath`, when dziecko `-TestPipeline` biegnie w 5.1 i 7, then kod 2, ostatnia linia stdout `LIVE-RUN could-not-run <ścieżka>`, istniejący `report.json` z pozycjami `could-not-run` `busy`, żaden fałszywy check nie biegnie, fałszywy lock nie powstaje, a `run.jsonl` ma zdarzenie `idleVerdict` z polami AD-21 i fazą `before-first-item`.
- Given gałąź po zmianach, when `git diff --stat 12c431b9 -- tools/MediaStation.Checks.psm1 tools/check-checks-module.ps1 tools/run-gates.ps1 tools/run-all-check-selftests.ps1 tools/coverage-map.json tools/coverage-map.schema.md tools/live-run.config.json AGENTS.md _bmad/custom _bmad-output/initiative-mediastation-mvp/architecture-mediastation`, then puste.
- Given self-test i bramka na tej gałęzi, when się kończą, then lista katalogów `%LOCALAPPDATA%\MediaStation\live-runs` (albo jego brak) i plik `%LOCALAPPDATA%\MediaStation\pause-measure\foreground.lock` (albo jego brak) są takie same jak przed nimi.
- Given gałąź, when bramka raz, then ostatnia linia `GATE PASS`, `DOTNET ... failed=0`, `MAP covered=<a> live-only=<b> gap=0` z `covered` ≥ 33, a krok `selftests` ma wiersz `live-run` w 5.1 i 7.

## Implementation Notes

Dev stage (bmad-build-auto, trasa `full`, review `thorough`), ran on ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`), 2026-12-13. Baza `12c431b9f4f0f18251d49bb190ca17c3fd358cdf`.

- Stan `master` przed zmianą (sprawdzony na bazie): `live-run.ps1 -SelfTest` 96 przypadków (exit 0, log `%TEMP%\mediastation-briefs\6.11-dev-liverun-base.log`); `-ShowPlan` `PLAN invocations=32 run=31 skip=1 bad=0`. Po zmianach: 130 przypadków w 5.1 i 7 (34 nowe przypadki).
- Commity: `92410c17` (kod: `idle.ps1`, `plan.ps1`, `report.ps1`, `live-run.ps1`) i `e2010cde` (patche po review, DW-511 i DW-NEW-6.11-1..3, log triage'u).
- Odchylenia od planu (bez zmiany zachowania):
  - `-Stopped` w `Get-LiveRunItemResults` niesie `{ Reason; Ran; Cause }`, a nie `{ Reason; Evidence }` z Code Map. Dowód tekstowy składa `plan.ps1` w jednym miejscu (`New-LiveRunStoppedVerdict`); `Cause` to klucz wywołania, które widziało wejście albo zatrzymało bieg (dowód reszty wywołań je nazywa).
  - Seam `-InputWatch` ma też `Peek` (dla wpisu 17), a `Invoke-LiveRunPipeline` nie woła go.
  - Przypadek `idle-facts-reader-reads-facts` (czytnik faktów czyta maszynę tylko do odczytu, ścieżka locka nie istnieje) jest w `Invoke-ProcessCases`, raz, poza dziećmi `-BreakRule`.
  - `Write-LiveRunEvent` iteruje `GetEnumerator()` zamiast `.Keys`: pole `keys` zdarzenia `stop` zasłaniało `.Keys` tablicy mieszającej (błąd znaleziony przy dev, naprawiony tu).
  - Hak LL (`MediaStationLiveRun.InputHook`) jest tylko kompilowany i sprawdzany na obecność metod; nie startuje bez pulpitu (wpis 14). Offsety flag i flagi `SendInput`/`SetCursorPos` są niezweryfikowane (DW-NEW-6.11-3).
- Decyzje (auto) bez zmian z Design Notes: pozycja biegu = wywołanie planu; (a), (b), (c) z DW-511 wpisane do DW-511 (`status: closed`).
- Czyste funkcje i szwy testowe: `-IdleFakePath` czytany tylko z `-TestPipeline`; stan fałszywych szwów w `$script:LiveRunFakeSeam`.

## Plan Change Log

## Review Triage Log

### 2026-12-13 — Review pass
- verdicts: 29 findings (po rozbiciu zbiorczych punktów) — high 0, medium 5, low 17, false 4, maybe-false 3
- lenses: blind-hunter (16 wierszy; punkt 13 rozbity na cztery), edge-case-hunter (10), verification-gap (6), intent-alignment (5 rozbieżności). Review bez zmiany kodu przez recenzentów; triage w tej sesji, na dysku, nie na opisach recenzentów.
- findings:
  - `[medium]` `[defer]` blind-hunter 1 (razem z intent-alignment 1: ocena po końcu wywołania, nie w trakcie) — realne wejście nie zatrzymuje procesu checku, `Peek()` nie jest nigdzie wołany — zgodne z planem (Design Notes): zatrzymanie procesu należy do invokera z limitem czasu (wpis 17); zapisane jako DW-NEW-6.11-1.
  - `[low]` `[patch]` blind-hunter 2 — `DW-NEW-6.11-1` w nagłówku `idle.ps1` to numer tymczasowy, który Epic Lead zmieni przy scaleniu, więc komentarz by się zestarzał — usunięte z komentarza (zostaje „entry 17”).
  - `[low]` `[reject]` blind-hunter 3 (razem z edge-case-hunter 6) — pad nie jest słuchany w trakcie wywołania (tylko hak klawiatury i myszy) — bilet i AD-21 opisują hak LL; naprawa to próbkowanie XInput wokół wywołania (nowa logika i parametry), a pad między wywołaniami łapie okno 60 s następnej decyzji; mała szansa na pad na stacji multimedialnej w czasie checku.
  - `[medium]` `[patch]` blind-hunter 4 (razem z verification-gap 2, `medium`) — wyjątek z `Stop` obserwatora daje wywołanie `could-not-run busy` z `Ran`, a ścieżka nie ma testu — dodany szew `stopFails` i przypadek `idle-run-watch-cannot-be-read` (kod 2, dowód „could not be watched”, zdarzenie `input-hook:unreadable`, `stop` z kluczem B, lock zwolniony). Grupa: najwyższy werdykt `medium`.
  - `[false]` `[reject]` blind-hunter 5 — nieudane `Release` nie zmienia werdyktu, a lock zostaje — nie dzieje się: zdarzenie `lock` ma `ok: false` i `error`; plik locka procesu, który się zakończył, `Get-IdleVerdict` czyta jako `dead` (wolny), więc następny bieg nie jest zablokowany; prawdziwy lock to wpis 12.
  - `[low]` `[reject]` blind-hunter 6 (razem z edge-case-hunter 5) — po 200000 zdarzeniach w jednym wywołaniu doliczane jest zdarzenie `overflow`, które liczy się jako realne — fałszywe `user-returned` wymaga 200000 zdarzeń hooka w jednym wywołaniu; kierunek bezpieczny (patrz plan: sygnał nieczytelny to `busy`); naprawa wymaga decyzji po zapisanych rekordach (nowa logika w C#).
  - `[low]` `[reject]` blind-hunter 7 — `thresholdS` zdarzenia jest liczony drugi raz (`Get-LiveRunConfigThresholdS`), a nie brany z werdyktu — `Get-IdleVerdict` nie zwraca progu i moduł jest poza zakresem biletu (Never: bez zmian `MediaStation.Checks.psm1`); rozjazd dotyczyłby tylko pola `thresholdS` w logu, nie decyzji.
  - `[low]` `[patch]` blind-hunter 8 (razem z edge-case-hunter 10 i intent-alignment 4) — przypadek `idle-facts-reader-reads-facts` czyta prawdziwą maszynę (tylko odczyt, okno pada 0 s, ścieżka locka nieistniejąca) i biegnie w każdym dziecku `-BreakRule` — przeniesiony do `Invoke-ProcessCases` (raz, poza dziećmi `-BreakRule`); nagłówek `-SelfTest` mówi, że jeden przypadek czyta fakty maszyny.
  - `[low]` `[reject]` blind-hunter 9 — stan szwów testowych leży w jednej zmiennej `$script:LiveRunFakeSeam` — każdy przypadek buduje własny zestaw szwów przed uruchomieniem potoku i nie trzyma dwóch naraz; naprawa (domknięcia) psuje się na rozwiązywaniu funkcji skryptu w `GetNewClosure`; koszt większy niż zysk, kod testowy.
  - `[low]` `[reject]` blind-hunter 10 — powtórzony blok zatrzymania w pętli (5 razy po 3 linie) i szwy testowe w skrypcie produkcyjnym — preferencja stylu; bilet każe trzymać fałszywe szwy w `tools/live-run.ps1` (`-IdleFakePath`), a refaktor pętli to zmiana większa niż poprawka.
  - `[medium]` `[defer]` blind-hunter 11 — sygnały poza `lock` liczone między wywołaniami mogą zatrzymać bieg z powodu samego biegu (MediaStation, pełny ekran) — decyzja (a) DW-511 w planie: fałszywe `busy` ponawia Lead, fałszywe `idle` dałoby bieg przy użytkowniku; zapisane jako DW-NEW-6.11-2.
  - `[low]` `[reject]` blind-hunter 12 — zatrzymanie nie jest widoczne w `report.json` — pola raportu to AD-22 (6.8) i bilet ich nie zmienia; każda pozycja ma `could-not-run` z powodem, a `run.jsonl` ma zdarzenie `stop`.
  - `[maybe-false]` `[reject]` blind-hunter 13a — `LLKHF_LOWER_IL_INJECTED` (0x02) ustawione samo jest traktowane jako realne — Windows ustawia przy tym także `LLKHF_INJECTED`, więc samo 0x02 się nie zdarza; rozstrzygnąłby pomiar na pulpicie (ujęty w DW-NEW-6.11-3); wynik, gdyby prawda, `low` (zła flaga zatrzymuje bieg, kierunek bezpieczny).
  - `[low]` `[reject]` blind-hunter 13b (razem z edge-case-hunter 1) — wejście między odczytem faktów a startem haka nie jest widziane — okno to sekundy (odczyt procesów, UDP, lock); kolejność kroków to AD-21 (decyzja, lock, bieg z hakiem), a trwałe wejście łapie następna decyzja; zmiana kolejności zmienia AD-21.
  - `[low]` `[reject]` blind-hunter 13c — zaokrąglenie progu w dół wpuszcza wejście z pierwszej sekundy po końcu wywołania — dokładnie to zapisuje DW-511 (b) („w pełnych sekundach w dół”), okno poniżej 1 s; kierunek progu jest w planie i w komentarzu `Get-IdleFacts`.
  - `[low]` `[patch]` blind-hunter 13d — asercja „czytnik faktów jest blokiem skryptu” sprawdzała typ tylko jednego z dwóch czytników — sprawdza oba (`-LockPath` i bez).
  - `[low]` `[reject]` edge-case-hunter 2 — wejście z hosta streamu (Sunshine, Moonlight, RDP) ma flagę `injected`, więc nie daje `user-returned` — bilet rozróżnia wejście po fladze; sesję streamu między wywołaniami łapie sygnał `process` (`streamHost` w configu maszyny), poza zakresem biletu.
  - `[maybe-false]` `[defer]` edge-case-hunter 3 (razem z verification-gap 4: offsety struktur i flagi niezweryfikowane) — ruch kursora przez `SetCursorPos` może nie mieć `LLMHF_INJECTED`, a offsety 8 i 12 nie mają testu na prawdziwym zdarzeniu — rozstrzyga tylko przypadek pulpitu (wpis 14); gdyby prawda, `medium`; zapisane jako DW-NEW-6.11-3 z oznaczeniem nieweryfikowane. Grupa: ta sama przyczyna (hak nie ma testu na pulpicie).
  - `[maybe-false]` `[reject]` edge-case-hunter 4 (razem z verification-gap 5) — `Start` po 5 s albo `Stop` po 3 s zostawia wątek haka — nie da się pokazać bez prawdziwego haka i pulpitu; instalacja haka trwa milisekundy; wynik, gdyby prawda, `low`.
  - `[low]` `[patch]` edge-case-hunter 7 — Design Notes mówią, że dowód reszty wywołań „nazywa wywołanie, które widziało wejście”, a dowód dawał tylko własny klucz — wpis `Stopped` ma pole `Cause`; dowód brzmi `<klucz>: not run, the run stopped (<powód>) at <klucz wywołania z wejściem>`; test w `idle-run-real-input-during-item`, `idle-run-watch-cannot-be-read` i `idle-stopped-items-of-every-kind`.
  - `[low]` `[reject]` edge-case-hunter 8 — Code Map mówi `{ Reason; Evidence }`, a kod ma `{ Reason; Ran; Cause }` — poprawka to zmiana tego planu; rozbieżność opisana w Implementation Notes (dowód składa `plan.ps1`, w jednym miejscu).
  - `[false]` `[reject]` edge-case-hunter 9 — w diffie nie ma zmiany `deferred-work.md` — diff do review wyłączał `_bmad-output`; wpisy DW-511 i DW-NEW-6.11-1..3 powstały w tej samej sesji i są w commicie z tym logiem.
  - `[low]` `[patch]` verification-gap 1 — wynik `Get-LiveRunItemResults -Stopped` dla pozycji `covered` bez `run` nie miał testu — przypadek `idle-stopped-items-of-every-kind` (pozycja z `run`, `covered` bez `run`, `excluded`, wywołanie, które biegło; dowód z `Ran`, `Cause`).
  - `[medium]` `[patch]` verification-gap 3 — `idle-run-lock-released-on-error` przechodzi też, gdy zwolnienie locka jest po pętli, a nie w `finally` — przypadek `idle-run-lock-and-hook-released-on-error-in-loop`: zegar rzuca wyjątek, gdy obserwator już biegnie; lock zwolniony, obserwator zatrzymany, `LIVE-RUN could-not-run none`, kod 2.
  - `[low]` `[patch]` verification-gap (Other) — pozycja `excluded` na zatrzymanym wywołaniu omija `ConvertTo-LiveRunExcluded`, bez testu — ta kolejność jest zamierzona (kierunek bezpieczny: zatrzymane wywołanie to `could-not-run`, nie znany czerwony krok); objęta przypadkiem `idle-stopped-items-of-every-kind` (`check-fake-a#3`).
  - `[medium]` `[defer]` intent-alignment 1 — ocena wejścia po końcu wywołania (C2), nie przerwanie w trakcie (C1) — jak blind-hunter 1: DW-NEW-6.11-1.
  - `[false]` `[reject]` intent-alignment 2 — po realnym wejściu bieg staje, a reszta wywołań dostaje `user-returned`, czego bilet nie mówi — to decyzja planu (Design Notes, 2026-12-13 (auto)): użytkownik wrócił, następne okno to ponowienie Leada; spójne z (b), gdzie `busy` też kończy bieg.
  - `[low]` `[reject]` intent-alignment 3 — `-BreakRule injected` odwraca flagę w `Get-LiveRunInputVerdict`, a nie bity w `ConvertTo-LiveRunInputEvent` — bilet wskazuje funkcję decyzji na zdarzeniach z flagą; dekodowanie bitów ma tabelę dodatnią (`input-event-flags`, 10 wierszy).
  - `[false]` `[reject]` intent-alignment 5 — lista pól zdarzenia `idleVerdict` to czytanie AD-21 przez dev, a `InputReadAt` w testach jest sztuczny — AD-21 (linia 1246 architektury) wymienia `idle`, `reasons`, `inputIdleS`, `notificationState`, `xinput`, `displayRequired`, `processes`: wszystkie są w zdarzeniu (plus `phase`, `next`, `result`, `reason`, `thresholdS`, `error` z planu); `InputReadAt` dostarcza `Get-IdleFacts` (testy 6.10).
- patche (po review): usunięty numer DW z komentarza, `Cause` w `Stopped`, szew `stopFails` i 3 nowe przypadki (`idle-stopped-items-of-every-kind`, `idle-run-watch-cannot-be-read`, `idle-run-lock-and-hook-released-on-error-in-loop`), przypadek czytnika faktów przeniesiony do `Invoke-ProcessCases`, asercja obu czytników. Self-test po patchach: 130 przypadków w 5.1 i 7.

## Design Notes

Decyzje (2026-12-13 (auto), etap planu):
- DW-511 (a): między wywołaniami pomijany jest tylko sygnał `lock` (AD-21 dosłownie). Skrypt nie zamyka tego, co otworzyło wywołanie, bo tego nie wie. Fałszywe `busy` (check zostawił MediaStation, okno na pełnym ekranie albo żądanie ekranu) daje `could-not-run busy`, który Lead ponawia; fałszywe `idle` dałoby bieg przy użytkowniku. Zdarzenie `idleVerdict` nazywa sygnał (`processes`, `notificationState`, `displayRequired`), więc ticket naprawczy wie, który check nie sprząta. Ryzyko resztkowe: DW-NEW-6.11-2. MediaStation uruchomiony przez pozycję jest tym samym przypadkiem.
- DW-511 (b): próg między wywołaniami = `Get-LiveRunBetweenThreshold` (`InputReadAt` minus koniec poprzedniego wywołania z `-Clock`), przekazany do `Get-IdleVerdict -InputThresholdS`. Wejście wstrzyknięte przez wywołanie zmienia `GetLastInputInfo`, ale tylko przed jego końcem, więc nie daje `busy`.
- DW-511 (c): sygnał `lock` przed pierwszym wywołaniem to wskazówka; lock bierze szew `Acquire` po werdykcie `idle` (wpis 12 robi z niego zapis create-new). `Acquire` = `$false` albo wyjątek daje zatrzymanie z powodem `busy` przed pierwszym wywołaniem.
- Realne wejście kończy wywołanie jako `user-returned` także przy linii `FAIL` (wejście użytkownika mogło zepsuć krok). Po nim bieg się zatrzymuje: użytkownik wrócił, a następne okno to ponowienie Leada. Reszta wywołań też dostaje `user-returned` (jedna przyczyna, jeden powód; dowód nazywa wywołanie, które widziało wejście).
- Wywołanie trwa do końca także po realnym wejściu: zatrzymanie procesu checku należy do invokera z limitem czasu wywołania (wpis 17; DW-NEW-6.11-1). Do wpisu 17 prawdziwa ścieżka nie biegnie (`exit 2`).
- Obserwator, który nie może wystartować (brak haka, np. sesja bez pulpitu), daje `busy` przed tym wywołaniem: sygnał, którego nie da się odczytać, daje `busy` (AD-21).
- Bez wywołań `Runs` nie ma decyzji i locka: nic nie dotyka maszyny, a przypadek `pipeline-no-items-is-green` zostaje.

Zdarzenie `idleVerdict` (`run.jsonl`), pola w tej kolejności: `phase` (`before-first-item`, `between-items`, `during-item`), `next` albo `invocation` (klucz wywołania), `idle`, `result`, `reason`, `reasons`, `inputIdleS`, `notificationState`, `xinput`, `displayRequired`, `processes` (pola AD-21 z `Get-IdleVerdict`), `thresholdS` (próg użyty dla `input`; przed pierwszym: `InputIdleMinutes * 60` albo `null`), `error` (komunikat albo `null`). Faza `during-item`: `idle` = brak realnego wejścia, `reasons` = `user-returned` albo `input-hook:unreadable` albo puste, `result`/`reason` = `idle`/`''`, `could-not-run`/`user-returned` albo `busy`/`busy`, pola faktów `null`, dodatkowo `realInput`, `injectedInput`, `firstRealInput` (`kind`, `flags`).

Plik `-IdleFakePath` (tylko test, JSON):

```json
{ "config": { "InputIdleMinutes": 30, "Process": "list", "Processes": ["MediaStation"], "StreamHost": null },
  "decisions": [ { "InputIdleS": 4000, "NotificationState": 5, "XInput": [[-1],[-1],[-1],[-1]], "DisplayRequired": false,
                   "Processes": ["explorer"], "StreamSession": null, "LockState": "free", "inputReadAfterEndS": 60 } ],
  "input": [ [ { "kind": "keyboard", "flags": 16 } ], [] ],
  "watchFails": [],
  "lock": { "path": "<temp>\\fake.lock", "log": "<temp>\\lock-log.txt", "refuse": false } }
```

`decisions[i]` to fakty i-tej decyzji (brak wpisu = bezczynne); `InputReadAt` = koniec poprzedniego wywołania + `inputReadAfterEndS` (domyślnie 60) w fazie `between-items`, inaczej chwila odczytu. `input[k]` to zdarzenia k-tego wywołania, które biegnie; `watchFails` to numery wywołań, przy których `Start` rzuca. `lock` brak = brak locka; `Acquire` tworzy plik `path` (`CreateNew`, `$false` gdy istnieje albo `refuse`) i dopisuje `acquire` do `log`; `Release` usuwa plik i dopisuje `release`.

## Verification

**Zapis wykonania (dev, ALDER, commit `e2010cde` jeśli niżej nie podano inaczej; etap weryfikacji wyłączony, to jest jedyny dowód):**
- `git merge-base --is-ancestor 12c431b9f4f0f18251d49bb190ca17c3fd358cdf HEAD` -- exit 0.
- `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` na bazie `12c431b9` -- exit 0, 96 przypadków (log `6.11-dev-liverun-base.log`).
- `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` -- exit 0, `SELFTEST PASS: 130 cases` (log `6.11-dev-liverun-pwsh.log`).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest` -- exit 0, `SELFTEST PASS: 130 cases` (log `6.11-dev-liverun-ps51.log`).
- `-SelfTest -BreakRule injected` -- exit 1, `CASE FAIL input-verdict-real-and-injected` (+ 2 przypadki potoku); `between-threshold` -- exit 1, `CASE FAIL idle-between-threshold-since-end`; `idle-before-first` -- exit 1, `CASE FAIL idle-run-busy-before-first-item`; `idle-between` -- exit 1, `CASE FAIL idle-run-busy-between-items` (logi `6.11-dev-break-<r>.log`).
- `pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan` -- exit 0, `PLAN invocations=32 run=31 skip=1 bad=0` (jak na bazie).
- `pwsh -NoProfile -File tools/run-all-check-selftests.ps1 -List` -- exit 0, jest wiersz `live-run`.
- `git diff --stat 12c431b9 -- <ścieżki z AC 4>` -- puste, exit 0.
- `%LOCALAPPDATA%\MediaStation\live-runs` i `pause-measure\foreground.lock` -- nie istnieją przed ani po self-teście i bramce.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 6.11` (w tle, jeden bieg, ok. 1340 s) -- exit 0, ostatnia linia `GATE PASS`; `DOTNET passed=6440 failed=0 skipped=0 desktopExcluded=110`; `RUNNER dotnet passed=3813 failed=0`, `vitest passed=2476 failed=0`, `vitest-edge passed=112 failed=0`, `node passed=131 failed=0`, `selftest passed=5334 failed=0`, `check passed=1724 failed=0 skipped=16`; `CHECKS runs=14 failed=0`; `MAP covered=33 live-only=252 gap=0`. Czerwonych testów: brak. Log: `%TEMP%\mediastation-briefs\6.11-dev-test-1.log` (krok `selftests` PASS 595,5 s; `live-run` w nim przez `run-all-check-selftests.ps1`, 5.1 i 7).
- Pozycje Live: `not-applicable`, powód `live checks off` (hak LL na pulpicie, `Get-IdleFacts` w żywym biegu, pozycja zostawiająca stan). Etap weryfikacji: wyłączony (`verification stage off`).

**Commands:**
- `git merge-base --is-ancestor 12c431b9f4f0f18251d49bb190ca17c3fd358cdf HEAD` -- expected: exit 0.
- `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` na bazie przed zmianą (liczba przypadków, log `%TEMP%\mediastation-briefs\6.11-dev-liverun-base.log`) -- expected: exit 0.
- `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest` po zmianach (logi `6.11-dev-liverun-pwsh.log`, `6.11-dev-liverun-ps51.log`) -- expected: AC 1.
- `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest -BreakRule <r>` dla `injected`, `between-threshold`, `idle-before-first`, `idle-between` -- expected: AC 2 (te same biegi są też przypadkami `break-rule-*` self-testu).
- `pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan` -- expected: exit 0, linia `PLAN invocations=...` jak na bazie (plan bez zmian).
- Lista `%LOCALAPPDATA%\MediaStation\live-runs` i stan `foreground.lock` przed i po self-teście i bramce -- expected: AC 5.
- `git diff --stat 12c431b9 -- <ścieżki z AC 4>` -- expected: puste.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 6.11` w tle, limit ≥ 45 min, całe wyjście do `%TEMP%\mediastation-briefs\6.11-dev-test-<k>.log` (`dotnet test --filter "Category!=Desktop"` i `check-checks-module.ps1 -NoDesktop` w obu edycjach są jego krokami, raz) -- expected: AC 6 (baza `MAP covered=33 live-only=252 gap=0`, czas ok. 1200 s na ALDER).

**Live (not-applicable: live checks off):**
- Prawdziwy hak LL na ALDER: klawisz i ruch myszy człowieka w trakcie wywołania dają `could-not-run user-returned`, a `SendInput` testu nie -- `not-applicable`, powód `live checks off`; to przypadek pulpitu, który dodaje wpis 14 (`-DesktopOnly`), a build go nie uruchamia.
- Prawdziwy `Get-IdleFacts` między wywołaniami żywego biegu (okno 60 s) i decyzja z progiem od końca wywołania -- `not-applicable`, powód `live checks off`; pierwszy żywy bieg (po wpisie 17 i `live_run = true`, decyzja użytkownika).
- Pozycja, która zostawia MediaStation albo pełny ekran (DW-NEW-6.11-2) -- `not-applicable`, powód `live checks off`.

## Auto Run Result

Etap dev (bmad-build-auto, trasa `full`, review `thorough`), ran on ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`), 2026-12-13. Baza `12c431b9f4f0f18251d49bb190ca17c3fd358cdf`. Status: `built`. Commity: `92410c17`, `e2010cde` (+ commit planu z tym wynikiem). Self-test `live-run` 96 -> 130 przypadków w 5.1 i 7; cztery reguły `-BreakRule` dają exit 1; bramka `GATE PASS` (`DOTNET passed=6440 failed=0`, `MAP covered=33 live-only=252 gap=0`). Review thorough (4 soczewki): 29 findings, 5 patchy, 3 deferred (DW-NEW-6.11-1..3, medium), reszta odrzucona z powodem w `## Review Triage Log`. DW-511 zamknięty. Pozycje Live `not-applicable` (live checks off).