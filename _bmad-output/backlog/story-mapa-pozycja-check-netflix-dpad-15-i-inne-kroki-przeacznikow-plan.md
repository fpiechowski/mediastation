---
title: 'Mapa: pozycja `check-netflix-dpad#15` i inne kroki przełączników mają `run`, które je wybiera'
type: bugfix
ticket: '41'
created: '2026-12-22'
status: in-progress
baseline_revision: '174821ef6dae1887238a2ad7981c5cf8a71ef0a5'
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - tools/coverage-map.schema.md
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Traces:** REQ-01, REQ-02, REQ-03, REQ-04, REQ-05, REQ-06

**Problem:** Pozycja `check-netflix-dpad#15` ma `run` `tools/check-netflix-dpad.ps1` bez `-EpisodePrompts`. To wywołanie daje `STEP 15 NOT-APPLICABLE not-selected`, a skrypt biegu ocenia pozycję jako `fail not-selected` (AD-22, „Krok trybu, który nie biegnie”). Pierwszy żywy bieg z `live_run = true` da więc fałszywą czerwień (DW-505). Żaden strażnik nie łapie tego błędu mapy przed żywym biegiem.

**Approach:** Pozycja `#15` dostaje własne wywołanie `tools/check-netflix-dpad.ps1 -EpisodePrompts`. Test mapy `tools/test-coverage-map.ps1` dostaje tabelę reguł przełączników AD-22 i strażnika, który daje linię `FAIL <id>` z nazwą przełącznika, gdy `run` pozycji nie wybiera jej kroku. Strażnik biegnie w kroku bramki `coverage-map`.

## Boundaries & Constraints

**Always:**
- Maszyna: ALDER (`ALDER`, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`; polecenie z AGENTS.md, 2026-12-22).
- Pozycja z `needsPerson: true` jest poza regułą strażnika (REQ-04).
- Strażnik ocenia tylko wywołanie, które przeszło regułę prefiksu `tools/<check>.ps1` (jedna przyczyna, jedna linia, jak reguła scenariusza `check-osk-netflix`).
- Kod i teksty linii po angielsku, czysty ASCII (test `CoverageMapTestScriptTests.The_script_is_plain_ASCII...`). Kod działa w Windows PowerShell 5.1 i w pwsh 7 (self-test biegnie w obu edycjach).
- Mapa repo bez `-InventoryDir` daje tylko linie `no inventory for runner` (test `A_run_on_the_repository_map_without_an_inventory_folder...`): strażnik nie daje na nowej mapie żadnej linii.
- Wpis DW nowej pracy dostaje `DW-NEW-backlog-41-<k>`; DW-505 zachowuje numer.

**Never:**
- Nie zmieniaj `tools/live-run.ps1`, `tools/live-run/*` (backlog-39), `tools/check-netflix-dpad.ps1` i plików w `tools/check-netflix-dpad/`, `tools/MediaStation.Checks.psm1` i innych checków (backlog-42), testów BrowserHost (backlog-44). Nie zmieniaj tekstu AD-22, `AGENTS.md`, `fp-lead-core`, `_bmad/custom`.
- Nie wpisuj do repo numeru odcinka z konta (`-IntroEpisodeId`) (Notes ticketu).
- Nie dodawaj, nie zmieniaj i nie usuwaj pól `excluded` (backlog-40 dodaje je dla `check-osk-netflix#F5` i `check-netflix-dpad#17`). Nie zmieniaj pozycji innych niż `check-netflix-dpad#15` (ticket 46 też zmienia mapę).
- Nie uruchamiaj żywego checku, `tools/live-run.ps1` bez `-ShowPlan`/`-SelfTest`, aplikacji ani Edge z oknem. `live_run` zostaje `false`.
- Nie zmieniaj reguły „Jeden bieg na wywołanie” ani oceny `not-selected` w skrypcie biegu.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| REQ-04 | stara mapa | mapa z `174821ef` (`#15` z `run` `tools/check-netflix-dpad.ps1`) | linia `FAIL check-netflix-dpad#15: run does not select the step: the call has no -EpisodePrompts`, exit 1 | brak linii `syntax error`, `does not parse`, `not readable JSON` |
| REQ-01, REQ-04 | nowa mapa | `#15` z `run` `tools/check-netflix-dpad.ps1 -EpisodePrompts` | brak linii strażnika dla `#15` | — |
| REQ-04 | `needsPerson` | `#15` z gołym `run` i `needsPerson: true` | brak linii strażnika | — |
| REQ-04 | lista wywołań | `#15` z `run` [`... -EpisodePrompts`, `tools/check-netflix-dpad.ps1`] | `FAIL check-netflix-dpad#15: run element 2 does not select the step: the call has no -EpisodePrompts` | — |
| REQ-04 | prefiks i wielkość liter | `#15` z `run` `tools/check-netflix-dpad.ps1 -episodeprompts` | brak linii (PowerShell wiąże unikalny prefiks parametru bez wielkości liter) | — |
| REQ-04 | przełącznik usuwa krok | `check-home-s10#s10-shell-top` z `run` `... -InjectHome -SkipShellTop` | `FAIL check-home-s10#s10-shell-top: run does not select the step: the call has -SkipShellTopPass` | prefiks `-SkipShellTop` też się liczy |
| REQ-04 | lista celu | `check-home-s10#s10-shell-hung` z `run` `... -InjectHome -Targets edge` | `FAIL check-home-s10#s10-shell-hung: run does not select the step: -Targets of the call does not name shell-hung` | `-Targets shell-hung` i `-Targets:shell-hung,edge`: brak linii |
| REQ-04 | tryb `-Restore` | `check-home-s10#restore-edge` z `run` `tools/check-home-s10.ps1`; `check-home-s10#s10-shell-hung` z `run` `... -Restore` | odpowiednio `... the call has no -Restore` i `... the call has -Restore` | — |
| REQ-04 | fazy | `check-browserhost-e2e#tracer` z `run` `... -Phases reconnect` | `FAIL check-browserhost-e2e#tracer: run does not select the step: -Phases of the call does not name tracer` | `-Phases tracer,errors`: brak linii |
| REQ-04 | stand-in | `check-audio-tiles#start` z `... -NetflixStandIn`; `#web` z `... -MoonlightStandIn` | `... the call has -NetflixStandIn`; `... the call has -MoonlightStandIn` | `#start` z `-MoonlightStandIn`: brak linii |
| REQ-04 | tryb awarii | `check-audio-tiles#K` z gołym `run`; `#web` z `... -CrashRecovery` | `... the call has no -CrashRecovery`; `... the call has -CrashRecovery` | — |
| REQ-05 | plan biegu | nowa mapa, `tools/live-run.ps1 -ShowPlan` | `PLAN RUN tools/check-netflix-dpad.ps1 -EpisodePrompts`, `bad=0`, każdy tekst wywołania jeden raz; przed: `invocations=34 run=33 skip=1 bad=0 l5=2`, po: `invocations=35 run=34 skip=1 bad=0 l5=2` | — |

</intent-contract>

## Code Map

- `tools/coverage-map.json` -- pozycja `check-netflix-dpad#15` (ok. :1252-1257): `run` `tools/check-netflix-dpad.ps1` → `tools/check-netflix-dpad.ps1 -EpisodePrompts`. `reason` bez zmiany (już mówi, że krok biegnie tylko z `-EpisodePrompts`). Plik bez BOM, ASCII (DW-425).
- `tools/test-coverage-map.ps1:106-114` -- tabele reguł na górze skryptu (OSK, `$checksThatReadExcluded`); tu nowa tabela `$switchStepRules`.
- `tools/test-coverage-map.ps1:147-153` -- `Get-OskScenarioCall`: wzór czystej funkcji reguły; obok nowa `Get-SwitchRunProblem`.
- `tools/test-coverage-map.ps1:1085-1111` -- pętla `run` pozycji: reguła prefiksu, potem reguła scenariusza OSK, dla tekstu i dla każdego elementu listy. Tu strażnik przełączników, w tym samym miejscu co OSK.
- `tools/test-coverage-map.ps1:3-58` -- pomoc (`.DESCRIPTION`): zdanie o regule OSK w :16; obok zdanie o regule przełączników.
- `tools/test-coverage-map.ps1:1296+` (`Invoke-SelfTest`), :1447-1456 -- przypadki `Kind = 'copy'` z `Change` na kopii mapy repo (wzór: `osk-run-*`). `$itemOf` w :1306.
- `tools/coverage-map.schema.md:31` -- wiersz `run`: reguła scenariusza OSK i teksty jej linii; tu reguła przełączników i teksty jej linii.
- `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs` -- uruchamia `-SelfTest` i mapę repo w 5.1 i 7 (bez zmian; pilnuje ASCII i „tylko no inventory” na mapie repo).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:5381-5391` -- DW-505: `status: open` → `status: done 2026-12-22` i linia `Update`.
- Tylko do odczytu (fakty tabeli REQ-02): `tools/check-netflix-dpad.ps1:149-150`, `tools/check-netflix-dpad/steps-15-episode-prompts.ps1:149-180`, `tools/check-netflix-dpad/verdict.ps1:168-175`; `tools/check-home-s10.ps1:105`, `:114-116`, `:692-693`, `:760-766`, `:1896-1898`; `tools/check-browserhost-e2e.ps1:103`, `:141-145`, `:387`, `:395`; `tools/check-audio-tiles.ps1:116-118`, `:146`, `:469`, `:500`, `:1751-1752`; `tools/live-run/plan.ps1:75-141` (`Get-LiveRunPlan`, klucz wywołania to tekst `run`; lista po przecinku w `run` to `bad-run`); `tools/live-run.ps1:663-668` (self-test `dpad-step-15-*`).

## Tasks & Acceptance

**Execution:**
- [ ] `tools/test-coverage-map.ps1` -- dodaj tabelę `$switchStepRules`, funkcję `Get-SwitchRunProblem` i jej wywołanie w pętli `run` (:1085-1111) dla tekstu i dla każdego elementu listy, po regule prefiksu, bez pozycji z `needsPerson: true`; dopisz zdanie do `.DESCRIPTION` -- strażnik REQ-04. To jest tracer: zaraz po tej zmianie, przed zmianą mapy, uruchom polecenie 1 z `## Verification` na mapie z `174821ef` i zapisz linię `FAIL check-netflix-dpad#15: ...` w planie.
- [ ] `tools/coverage-map.json` -- `run` pozycji `check-netflix-dpad#15` = `tools/check-netflix-dpad.ps1 -EpisodePrompts`; żadnej innej zmiany -- REQ-01, REQ-03.
- [ ] `tools/test-coverage-map.ps1` -- przypadki self-testu (`Kind = 'copy'`) dla każdego wiersza macierzy REQ-04 (nazwy `switch-*`), czerwone z `Fail = @('<id>')`, `Text` z tekstem linii i `Has = @('MAPTEST FAIL: 1 problems')`, zielone z `Code = 0`, `NoFail = $true` -- dowód reguł bez żywego biegu.
- [ ] `tools/coverage-map.schema.md` -- w wierszu `run` (:31) dopisz regułę przełączników: tabela w teście mapy, prefiks parametru bez wielkości liter, wyjątek `needsPerson`, trzy teksty linii (forma tekstu i forma `run element <n>`) -- schemat podaje teksty linii testu mapy.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-505: `status: done 2026-12-22` i linia `Update 2026-12-22 (auto), Dev backlog-41, ran on <maszyna>: ...` z decyzją dla kroku 15 (`run` z `-EpisodePrompts` bez `-IntroEpisodeId`, osobne wywołanie), strażnikiem w teście mapy i odnośnikiem do backlog-41 (MED-154) -- REQ-06.
- [ ] plan -- zapisz każde polecenie z `## Verification` (polecenie, kod wyjścia, commit, ścieżka logu, czerwone testy) w `## Implementation Notes`.

**Acceptance Criteria:**
- REQ-01: WHEN skrypt biegu buduje plan z mapy, the system shall dać pozycji `check-netflix-dpad#15` wywołanie `tools/check-netflix-dpad.ps1 -EpisodePrompts`, które wybiera krok 15.
- REQ-02: The plan shall mieć tabelę przełączników (sekcja „Tabela przełączników (REQ-02)” niżej) z przełącznikiem, checkiem, krokami albo częściami, pozycjami, ich `run`, decyzją i powodem.
- REQ-03: WHEN test mapy biegnie na nowej mapie bez `-InventoryDir`, the system shall nie dać żadnej linii z `does not select the step`.
- REQ-04: WHEN test mapy biegnie na mapie z `174821ef`, the system shall dać linię `FAIL check-netflix-dpad#15: run does not select the step: the call has no -EpisodePrompts` i exit 1, bez linii błędu składni albo JSON.
- REQ-04: WHEN biegnie `tools/test-coverage-map.ps1 -SelfTest` w pwsh 7 i w Windows PowerShell 5.1, the system shall dać `SELFTEST PASS` z przypadkami `switch-*`.
- REQ-04: WHEN biegnie bramka, the system shall dać krok `coverage-map` PASS z nowym strażnikiem.
- REQ-05: WHEN biegnie `tools/live-run.ps1 -ShowPlan` na nowej mapie, the system shall dać `bad=0`, linię `PLAN RUN tools/check-netflix-dpad.ps1 -EpisodePrompts` i każdy tekst wywołania najwyżej raz.
- REQ-06: WHEN ticket się kończy, the system shall mieć DW-505 ze `status: done 2026-12-22`, odnośnikiem do backlog-41 i decyzją dla kroku 15.

## Tabela przełączników (REQ-02)

Fakty z kodu na `174821ef`. `n-s` = `NOT-APPLICABLE not-selected`.

| Przełącznik | Check | Kroki albo części | Pozycje mapy i ich `run` | Decyzja | Powód |
|---|---|---|---|---|---|
| `-EpisodePrompts` (dodaje krok) | `check-netflix-dpad` (`:149`) | 15; bez przełącznika `n-s` (`verdict.ps1:170`) | `#15`: `tools/check-netflix-dpad.ps1` | nowe `run`: `tools/check-netflix-dpad.ps1 -EpisodePrompts` | Bez `-IntroEpisodeId` część intro biegnie na odcinku karty (`steps-15:178-179`), a luka treści daje `NOT-APPLICABLE no-content` (`verdict.ps1:171-174`): wariant (1) z Notes. |
| `-IntroEpisodeId` (wartość, nie wybiera kroku) | `check-netflix-dpad` (`:150`) | część b kroku 15 (inny odcinek intro) | brak | bez zmiany | Check go nie wymaga; numer z konta nie idzie do repo (Notes); żaden config go nie ma (`live-run.config.json` ma tylko `-NonInteractive` dla preflight). |
| `-SkipShellTopPass` (AD-22: `-SkipShellTop`; usuwa krok) | `check-home-s10` (`:114`) | `s10-shell-top`; z przełącznikiem `n-s` (`:763`) | `#s10-shell-top`: `... -InjectHome` | bez zmiany | `run` nie ma przełącznika. |
| `-Targets` (lista, domyślnie wszystkie) | `check-home-s10` (`:105`) | `s10-shell-hung`, `s10-edge`, `s10-moonlight`, `s10-desktop`, `restore-*`; cel spoza listy `n-s` (z `-InjectHome`: `needs-person`) | `#s10-shell-hung`, `#s10-shell-top`: `... -InjectHome`; `#s10-edge`, `#s10-moonlight`, `#s10-desktop`: goły, `needsPerson`; `#restore-*`: `... -Restore` | bez zmiany | Żadne `run` nie ma `-Targets`; `-Restore` bez `-Targets` bierze wszystkie cele restore (`:1896-1898`). |
| `-Restore` (tryb) | `check-home-s10` (`:115`) | `restore-*` wymagają go, `s10-*` są z nim `n-s` (`:762`) | jak wyżej | bez zmiany | Każdy `run` wybiera tryb swojego kroku. |
| `-Phases` (lista, domyślnie wszystkie) | `check-browserhost-e2e` (`:103`) | `tracer`, `reconnect`, `errors`, `adopt`, `restart`; faza spoza listy `n-s` (`:387`, `:395`) | wszystkie 7 pozycji: `tools/check-browserhost-e2e.ps1` | bez zmiany | Brak `-Phases` = wszystkie fazy. |
| `-NetflixStandIn` (usuwa prawdziwą stronę) | `check-audio-tiles` (`:117`) | `start` (tylko strona web), `home`, `moonlight`, `web`, `end`; strona na stand-in `n-s` (`:469`, `:1751-1752`) | `#install`, `#start`, `#home`, `#moonlight`, `#web`, `#end`, `#isolation`: `tools/check-audio-tiles.ps1` | bez zmiany | `run` nie ma przełącznika. |
| `-MoonlightStandIn` (usuwa prawdziwą stronę) | `check-audio-tiles` (`:116`) | `home`, `moonlight`, `web`, `end` | jak wyżej | bez zmiany | `run` nie ma przełącznika. |
| `-CrashRecovery` (tryb) | `check-audio-tiles` (`:118`, `:146`) | `K`, `D`, `T` wymagają go; `start`, `home`, `moonlight`, `web`, `end` są z nim `n-s` | `#K`, `#D`, `#T`: `... -CrashRecovery`; reszta: goły | bez zmiany | Każdy `run` wybiera tryb swojego kroku. |

Wynik: jedna zła pozycja, `check-netflix-dpad#15` (zgodne z DW-505).

## Implementation Notes

- Machine: ALDER (`COMPUTERNAME` ALDER, board `B760 Pro RS/D4`, model `B760 Pro RS/D4`; 2026-12-22). Base `174821ef6dae1887238a2ad7981c5cf8a71ef0a5` is an ancestor of HEAD (`git merge-base --is-ancestor`, exit 0).
- `tools/test-coverage-map.ps1`: table `$switchStepRules` (rows: check, full switch name, kind `needs`/`forbids`/`lists`, steps, names), function `Get-SwitchRunProblem` (first broken rule of the table, as one text), call in the `run` loop for the text and for each element of a list, after the rule of the prefix and the OSK rule (one cause, one line), skipped for an item with `needsPerson: true`. Sentence in `.DESCRIPTION`. Rows follow the table "Tabela przełączników (REQ-02)" of this plan; `-Restore` forbids the `s10-*` steps and needs the `restore-*` steps; `-CrashRecovery` needs `K`, `D`, `T` and is forbidden for `start`, `home`, `moonlight`, `web`, `end`.
- Self-test: 23 cases `switch-*` (`Kind = 'copy'`), one for each row of the I/O matrix REQ-04 and extra negative cases (prefix and case of a switch, colon form, list with a space after the comma, a list in which each element selects, other check in `run` has one line, `-Targets` with another case of letters is red).
- `tools/coverage-map.json`: only `run` of `check-netflix-dpad#15` = `tools/check-netflix-dpad.ps1 -EpisodePrompts` (one line; file stays CRLF, no BOM, ASCII). No `excluded` field changed, no other item changed.
- `tools/coverage-map.schema.md`: switch rule and the three texts of its line added to the `run` row.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: DW-505 `status: done 2026-12-22` and an `Update` line with the decision for step 15 and the guard (REQ-06). No new DW entry so far.
- Review of the table against the checks (REQ-02/REQ-03): the only wrong item is `check-netflix-dpad#15`; every other item of the six switches selects its step.
- Tracer (command 1 of `## Verification`, before the change of the map): the old map of `174821ef` gives `FAIL check-netflix-dpad#15: run does not select the step: the call has no -EpisodePrompts` (exit 1, `MAPTEST FAIL: 59 problems`: 58 lines `no inventory for runner` and that one line; no line `syntax error`, `does not parse` or `not readable JSON`). The script of `174821ef` on the same map gives 58 problems and no line for `#15` (`%TEMP%\mediastation-briefs\backlog-41-baseline-tools\out.log`). Log: `%TEMP%\mediastation-briefs\backlog-41-dev-oldmap.log`.

## Plan Change Log

## Review Triage Log

## Design Notes

- **Osobne wywołanie dla kroku 15 (2026-12-22 (auto)).** `#15` dostaje własny `run`; pozostałe pozycje dpad zostają z gołym `run`. Bieg uruchamia więc dpad dwa razy (`Get-LiveRunPlan` grupuje po tekście `run`) i ocenia `#15` tylko z wywołania z `-EpisodePrompts`. Odrzucone: `-EpisodePrompts` w `run` wszystkich pozycji dpad (jedno wywołanie). Powody: krok 15 szuka na prawdziwym koncie i może rzucić wyjątek (`prompts-open: no episode number in the address`, `steps-15:164`), który w tym samym biegu zatrzymałby kroki 16, 17, `cleanup` i `end` i dał im fałszywy wynik; zmiana jednej linii mapy nie koliduje z backlog-40 (`excluded` w `#17`) i ticketem 46; self-test skryptu biegu już używa tego kształtu (`live-run.ps1:663-668`). Koszt: drugi bieg dpad w żywym biegu (czas, ruch na koncie bez przesunięcia pozycji poza krokiem 15).
- **Bez `-IntroEpisodeId` (2026-12-22 (auto)).** Wariant (1) z Notes: check daje krokowi wynik z powodem (`no-content`) bez tego parametru. Self-test biegu używa `-IntroEpisodeId 1` tylko na fałszywych liniach; mapa go nie bierze.
- **Strażnik w teście mapy (2026-12-22 (auto)).** Test mapy już ma regułę scenariusza OSK tego samego rodzaju i biegnie w bramce (krok `coverage-map`) oraz w `CoverageMapTestScriptTests` (5.1 i 7). Reguła to tabela (kopia logiki checków, jak tabela OSK), bo test mapy nie importuje checków. Zmiana przełącznika w checku zmienia tę tabelę w tym samym commicie (komentarz przy tabeli, z odnośnikiem do AD-22 „Krok trybu, który nie biegnie” i DW-505).
- **Zakres strażnika (2026-12-22 (auto)).** Sześć przełączników z listy AD-22 (z prawdziwą nazwą `-SkipShellTopPass`) oraz tryby `-Restore` i `-CrashRecovery`, bo dają ten sam fałszywy `fail not-selected` (AD-22: „Tryb to także przełącznik”). `-InjectHome` nie daje `not-selected` (daje `needs-person` pozycjom z `needsPerson`), więc nie ma wiersza.
- **Kształt tabeli.** Wiersz: `Check`, `Switch` (pełna nazwa parametru), `Kind` (`needs`, `forbids`, `lists`), `Steps` (dla `needs`/`forbids`: lista kroków; dla `lists`: krok → nazwa w liście). Przykład:

  ```powershell
  $switchStepRules = @(
      [pscustomobject]@{ Check = 'check-netflix-dpad'; Switch = 'EpisodePrompts'; Kind = 'needs'; Steps = @('15') }
      [pscustomobject]@{ Check = 'check-home-s10'; Switch = 'SkipShellTopPass'; Kind = 'forbids'; Steps = @('s10-shell-top') }
      [pscustomobject]@{ Check = 'check-browserhost-e2e'; Switch = 'Phases'; Kind = 'lists'; Names = @{ 'tracer' = 'tracer'; ... } }
  )
  ```
  Dla `check-home-s10` `lists`: `s10-<cel>` → `<cel>`, `restore-<cel>` → `<cel>` (bez `s10-shell-top`). Słownik porządkowy (`Dictionary[string,string]` z `StringComparer]::Ordinal`), bo `@{}` nie rozróżnia wielkości liter.
- **Parsowanie wywołania.** Tekst po `tools/<check>.ps1` dziel na białych znakach (skrypt biegu i tak odrzuca cudzysłów ze spacją). Token `-<nazwa>` albo `-<nazwa>:<wartość>` pasuje do przełącznika, gdy jego pełna nazwa zaczyna się od `<nazwa>` (OrdinalIgnoreCase, nazwa niepusta): tak PowerShell wiąże prefiks. Wartość listy: część po `:` albo następny token, gdy nie zaczyna się od `-`; dziel po przecinku, przytnij, porównuj porządkowo z wielkością liter (`check-home-s10` porównuje `-cnotcontains`; inna wielkość liter daje czerwień, kierunek bezpieczny). `lists` bez tokenu przełącznika: brak linii (domyślnie wszystko).
- **Teksty linii** (`<where>` = `run` albo `run element <n>`): `FAIL <id>: <where> does not select the step: the call has no -<Switch>` (`needs`), `... the call has -<Switch>` (`forbids`), `... -<Switch> of the call does not name <name>` (`lists`).

## Verification

**Commands:**
1. `cmd /c "git show 174821ef6dae1887238a2ad7981c5cf8a71ef0a5:tools/coverage-map.json > %TEMP%\mediastation-briefs\backlog-41-old-map.json"` (cmd zapisuje bajty bez zmiany; test mapy odrzuca BOM), potem `pwsh -NoProfile -File tools/test-coverage-map.ps1 -MapPath $env:TEMP\mediastation-briefs\backlog-41-old-map.json *> $env:TEMP\mediastation-briefs\backlog-41-dev-oldmap.log` -- expected: exit 1, linia `FAIL check-netflix-dpad#15: run does not select the step: the call has no -EpisodePrompts`, żadna linia `syntax error`, `does not parse` ani `not readable JSON`. Stan przed zmianą strażnika: ta sama mapa nie daje tej linii.
2. `pwsh -NoProfile -File tools/test-coverage-map.ps1` (nowa mapa, bez `-InventoryDir`) -- expected: exit 1 tylko z liniami `no inventory for runner` (tak jak test `A_run_on_the_repository_map_without_an_inventory_folder...`), żadna linia `does not select the step`.
3. `pwsh -NoProfile -File tools/test-coverage-map.ps1 -SelfTest` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1 -SelfTest` -- expected: exit 0, `SELFTEST PASS: <n> cases`, z przypadkami `switch-*`.
4. `pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan *> $env:TEMP\mediastation-briefs\backlog-41-dev-showplan-after.log` -- expected: exit 0, `PLAN RUN tools/check-netflix-dpad.ps1 -EpisodePrompts`, `PLAN invocations=35 run=34 skip=1 bad=0 l5=2`, każdy tekst `PLAN RUN` jeden raz. Linie przed: `%TEMP%\mediastation-briefs\backlog-41-plan-showplan-before.log` (plan stage, `174821ef`: `PLAN invocations=34 run=33 skip=1 bad=0 l5=2`, exit 0).
5. `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-41` raz, w tle, limit co najmniej 45 min (ok. 31 min na ALDER), log całości w pliku, który podaje brief etapu dev -- expected: `GATE PASS`, krok `coverage-map` PASS. Potem `pwsh -NoProfile -File tools/test-coverage-map.ps1 -InventoryDir $env:TEMP\mediastation-briefs\backlog-41-gate\inventory` -- expected: exit 0, `MAPTEST PASS`.

**Live (not-applicable: live checks off):**
- `pwsh -NoProfile -File tools/live-run.ps1` w żywym biegu z `live_run = true` (main checkout) -- pozycja `check-netflix-dpad#15` w `report.json` ma wynik `pass` albo `not-applicable` z powodem `no-content`, nie `fail not-selected`. not-applicable: live checks off.
- `pwsh -NoProfile -File tools/check-netflix-dpad.ps1 -EpisodePrompts -Manual` (człowiek) -- linia `STEP 15` ma `PASS` albo `NOT-APPLICABLE no-content`. not-applicable: live checks off.

## Auto Run Result

Status: ready-for-dev
