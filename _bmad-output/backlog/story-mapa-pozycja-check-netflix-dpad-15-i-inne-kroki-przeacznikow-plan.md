---
title: 'Mapa: pozycja `check-netflix-dpad#15` i inne kroki przełączników mają `run`, które je wybiera'
type: bugfix
ticket: '41'
created: '2026-12-22'
status: built
baseline_revision: '174821ef6dae1887238a2ad7981c5cf8a71ef0a5'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran:
  - blind-hunter
  - edge-case-hunter
  - verification-gap
  - intent-alignment
review_loop_iteration: 0
followup_review_recommended: true
context:
  - tools/coverage-map.schema.md
warnings: []
deferred:
  - summary: >-
      DW-NEW-backlog-41-1: brak testu planu biegu na mapie repo (`tools/live-run.ps1 -ShowPlan`) w bramce.
    evidence: |-
      Żaden krok bramki ani test xUnit nie buduje planu z mapy repo; self-testy `tools/live-run.ps1` używają fałszywej mapy. Późniejsza zmiana mapy może dać `bad-run` albo powtórzony tekst wywołania, który pokaże dopiero pierwszy żywy bieg.
    location: >-
      tools/live-run/plan.ps1, tools/live-run.ps1 (-ShowPlan), tools/run-gates.ps1
    severity: medium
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
- [x] `tools/test-coverage-map.ps1` -- dodaj tabelę `$switchStepRules`, funkcję `Get-SwitchRunProblem` i jej wywołanie w pętli `run` (:1085-1111) dla tekstu i dla każdego elementu listy, po regule prefiksu, bez pozycji z `needsPerson: true`; dopisz zdanie do `.DESCRIPTION` -- strażnik REQ-04. To jest tracer: zaraz po tej zmianie, przed zmianą mapy, uruchom polecenie 1 z `## Verification` na mapie z `174821ef` i zapisz linię `FAIL check-netflix-dpad#15: ...` w planie.
- [x] `tools/coverage-map.json` -- `run` pozycji `check-netflix-dpad#15` = `tools/check-netflix-dpad.ps1 -EpisodePrompts`; żadnej innej zmiany -- REQ-01, REQ-03.
- [x] `tools/test-coverage-map.ps1` -- przypadki self-testu (`Kind = 'copy'`) dla każdego wiersza macierzy REQ-04 (nazwy `switch-*`), czerwone z `Fail = @('<id>')`, `Text` z tekstem linii i `Has = @('MAPTEST FAIL: 1 problems')`, zielone z `Code = 0`, `NoFail = $true` -- dowód reguł bez żywego biegu.
- [x] `tools/coverage-map.schema.md` -- w wierszu `run` (:31) dopisz regułę przełączników: tabela w teście mapy, prefiks parametru bez wielkości liter, wyjątek `needsPerson`, trzy teksty linii (forma tekstu i forma `run element <n>`) -- schemat podaje teksty linii testu mapy.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-505: `status: done 2026-12-22` i linia `Update 2026-12-22 (auto), Dev backlog-41, ran on <maszyna>: ...` z decyzją dla kroku 15 (`run` z `-EpisodePrompts` bez `-IntroEpisodeId`, osobne wywołanie), strażnikiem w teście mapy i odnośnikiem do backlog-41 (MED-154) -- REQ-06.
- [x] plan -- zapisz każde polecenie z `## Verification` (polecenie, kod wyjścia, commit, ścieżka logu, czerwone testy) w `## Implementation Notes`.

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

- Maszyna: ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`; 2026-12-22). Baza `174821ef6dae1887238a2ad7981c5cf8a71ef0a5` jest przodkiem HEAD (`git merge-base --is-ancestor`, kod 0).
- `tools/test-coverage-map.ps1`: tabela `$switchStepRules` (wiersze: check, pełna nazwa przełącznika, rodzaj `needs`/`forbids`/`lists`, kroki, nazwy), funkcja `Get-SwitchRunProblem` (pierwsza złamana reguła tabeli jako jeden tekst), wywołanie w pętli `run` dla tekstu i dla każdego elementu listy, po regule prefiksu i regule OSK (jedna przyczyna, jedna linia), pominięte dla pozycji z `needsPerson: true`. Zdanie w `.DESCRIPTION`. Wiersze według tabeli „Tabela przełączników (REQ-02)” tego planu: `-Restore` wymaga kroków `restore-*` i zabrania kroków `s10-*`; `-CrashRecovery` wymaga `K`, `D`, `T` i jest zabroniony dla `start`, `home`, `moonlight`, `web`, `end`.
- Po przeglądzie dodane (patche, patrz `## Review Triage Log`): wiersze `check-supervise -Netflix` (kroki 12, 14) i `check-update -GitHub` (krok G); funkcja `Get-SwitchRuleTableProblems` (każdy przełącznik jest parametrem swojego checku wg AST, każdy krok ma pozycję w mapie, liczba nazw zgadza się z liczbą kroków) i dwa przypadki `switch-rule-table` oraz `switch-rule-table-typo-is-red`; zdanie, że strażnik nie sprawdza unikalności prefiksu; przypadki list dopasowane do parsera biegu (`switch-s10-targets-list-is-read`).
- Self-test: 27 przypadków `switch-*` (`Kind = 'copy'` albo `'inline'`): po jednym na wiersz macierzy REQ-04 i dodatkowe przypadki negatywne (prefiks i wielkość liter przełącznika, lista z drugim wywołaniem, inny check w `run` daje jedną linię, `-Targets` z inną wielkością liter jest czerwony, `check-supervise`, `check-update`, tabela i jej literówki).
- `tools/coverage-map.json`: tylko `run` pozycji `check-netflix-dpad#15` = `tools/check-netflix-dpad.ps1 -EpisodePrompts` (jedna linia; plik zostaje CRLF, bez BOM, ASCII). Żadne pole `excluded` ani inna pozycja się nie zmieniły.
- `tools/coverage-map.schema.md`: reguła przełączników i trzy teksty jej linii w wierszu `run`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: DW-505 `status: done 2026-12-22` i linia `Update` z decyzją dla kroku 15 i strażnikiem (REQ-06). Nowy wpis `DW-NEW-backlog-41-1` (brak testu planu biegu na mapie repo w bramce).
- Przegląd tabeli względem checków (REQ-02, REQ-03): jedyna zła pozycja to `check-netflix-dpad#15`; każda inna pozycja sześciu przełączników AD-22 oraz `-Netflix` i `-GitHub` wybiera swój krok.
- Parser wywołania biegu (`tools/live-run/plan.ps1`, `ConvertTo-LiveRunInvocation`) przyjmuje tylko stałe argumenty: lista po przecinku i zmienna (`-X:$true`) w `run` dają `bad-run`. W mapie wartość `-Targets` albo `-Phases` to więc jedna nazwa. Strażnik czyta też listę po przecinku i jej nie ocenia.
- Tracer (polecenie 1 z `## Verification`, przed zmianą mapy): stara mapa z `174821ef` daje `FAIL check-netflix-dpad#15: run does not select the step: the call has no -EpisodePrompts` (kod 1, `MAPTEST FAIL: 59 problems`: 58 linii `no inventory for runner` i ta jedna linia; brak linii `syntax error`, `does not parse`, `not readable JSON`). Skrypt z `174821ef` na tej samej mapie daje 58 problemów i żadnej linii dla `#15` (`%TEMP%\mediastation-briefs\backlog-41-baseline-tools\out.log`). Log: `%TEMP%\mediastation-briefs\backlog-41-dev-oldmap.log`.

## Plan Change Log

## Review Triage Log

### 2026-12-22 — Review pass
- verdicts: 29 findings — high 0, medium 6, low 12, false 11, maybe-false 0
- findings:
  - `[false]` `[reject]` (blind 1) krok 15 bez `-IntroEpisodeId` może dać `fail` — `Get-DpadStepVerdictReason` (`tools/check-netflix-dpad/verdict.ps1:168-175`): z `-EpisodePrompts` luka treści daje `no-content` (NOT-APPLICABLE), a nie `fail`; `fail` daje tylko prawdziwa luka, która nie jest w liście `no-content`.
  - `[false]` `[reject]` (blind 2) dpad biegnie dwa razy, brak zapisu kompromisu — Design Notes „Osobne wywołanie dla kroku 15 (2026-12-22 (auto))” zapisuje decyzję, odrzucony wariant i koszt (drugi bieg dpad).
  - `[medium]` `[patch]` (blind 3) tabela może się rozjechać z checkami (nikt nie sprawdza przełącznika ani kroków) — literówka w tabeli po cichu wyłącza strażnika dla kroku. Poprawka: `Get-SwitchRuleTableProblems` i przypadki `switch-rule-table`, `switch-rule-table-typo-is-red`.
  - `[low]` `[reject]` (blind 4) przełącznik z wartością fałsz (`-X:$false`) liczy się jako obecny — parser planu biegu odrzuca `$false` jako `bad-run` (argument nie jest stałą), a `-X:0` nikt nie wpisze do mapy; poprawka dodałaby gałąź do funkcji bez realnego przypadku.
  - `[low]` `[patch]` (blind 5) prefiks niejednoznaczny: PowerShell go odrzuca, strażnik przyjmuje — poprawka: zdanie w `.DESCRIPTION` i w schemacie, że strażnik nie sprawdza unikalności prefiksu i czyta tylko nazwę (zastosowana).
  - `[low]` `[reject]` (blind 6) reguła `lists` może odrzucić poprawne wartości (`all`, symbol zastępczy, zmienna) — parser planu biegu przyjmuje tylko stałe; błąd dałby fałszywą czerwień tylko dla formy, której mapa nie może mieć; `requirements` i `isolation` poza `-Phases` są w teście `switch-browserhost-steps-without-phase-name`.
  - `[low]` `[reject]` (blind 7) luki tabeli i nierówne testy (`K`, `D`, `T` ze stand-in, `-Restore` z `-SkipShellTopPass`, brak testu `run element` dla `forbids` i `lists`) — plan (REQ-02) nie każe reguł dla tych par; tekst `run element <n>` jest jedną linią kodu wspólną dla trzech rodzajów i ma test dla `needs`; tabela dostała test spójności (blind 3).
  - `[low]` `[patch]` (blind 8) `$Matches` zależne od kolejności i zbędne puste linie — usunięte dwie puste linie, dopisany komentarz przy `$switchStep`.
  - `[low]` `[reject]` (blind 9) długi akapit w schemacie, tekst AD-22 nie zmieniony — schemat ma jeden wiersz `run` z regułami OSK i listy w tym samym stylu; tekst AD-22 jest poza ticketem (Boundaries): trafia do `Open` uchwytu.
  - `[false]` `[reject]` (blind 10) wpis DW zamknięty z małym dowodem, plik ticketu poza diffem — wpis cytuje ticket i strażnika, dowody (kody, logi) są w `## Implementation Notes` i `## Verification`; plik ticketu zostaje bez zmian z zasady („Never write to a ticket file”).
  - `[low]` `[reject]` (edge 1) `-Restore:0` i `-X:$false` liczą się jako obecne — jak blind 4.
  - `[low]` `[patch]` (edge 2) prefiks niejednoznaczny (`-Moonlight` w `check-audio-tiles`) — jak blind 5.
  - `[false]` `[reject]` (edge 3) wartość listy jako `@('edge','chrome')` albo zmienna daje fałszywe „does not name” — parser planu biegu odrzuca taką wartość jako `bad-run` (`plan.ps1:57`), więc `run` jest zły z innej przyczyny, którą pokazuje `-ShowPlan`.
  - `[medium]` `[patch]` (edge 4) `check-supervise -Netflix` (kroki 12, 14) i `check-update -GitHub` (krok G) też dają `not-selected`, a tabela ich nie ma — mapa ma dziś te przełączniki w każdym `run`; usunięcie jednego dałoby `fail not-selected` bez linii strażnika (REQ-03 obejmuje każdy krok, nie tylko sześć z listy AD-22). Poprawka: dwa wiersze tabeli i przypadki `switch-supervise-without-netflix`, `switch-update-without-github`.
  - `[medium]` `[patch]` (edge 5) wiersz tabeli ze krokiem, który zniknął z `$Steps` checku, nie daje błędu — jak blind 3.
  - `[low]` `[patch]` (edge 6, claim) wpis DW-505 twierdzi, że przejrzano „pozostałe przełączniki”, a strażnik nie miał dwóch checków — po patchu edge 4 tabela ma wszystkie checki z `not-selected` od przełącznika; zdanie w DW-505 wymienia `-Netflix` i `-GitHub`.
  - `[low]` `[patch]` (edge 7, claim) schemat pisze „as PowerShell binds it”, a kod nie zna niejednoznaczności i pierwszeństwa nazwy dokładnej — jak blind 5 (zdanie w schemacie).
  - `[medium]` `[patch]` (verification-gap 1) wiersze tabeli nie są związane z mapą ani ze sobą (literówka w kroku, brak nazwy w `Names`) — jak blind 3; przypadek `switch-rule-table` sprawdza pozycję mapy, parametr (AST) i liczbę nazw, a `switch-rule-table-typo-is-red` pokazuje, że widzi cztery rodzaje literówek.
  - `[medium]` `[defer]` (verification-gap 2) REQ-05 (`tools/live-run.ps1 -ShowPlan` na mapie repo, `bad=0`, bez powtórzonego tekstu) nie ma automatycznego testu w bramce — luka istniała przed zmianą (żaden krok nie buduje planu z mapy repo); zmiana tylko dodaje wywołanie. Wpis `DW-NEW-backlog-41-1`. Poprawka wymaga `tools/live-run*` albo nowego kroku bramki, poza zakresem ticketu.
  - `[low]` `[reject]` (verification-gap 3, other) `-EpisodePrompts:$false` liczy się jako obecny — jak blind 4.
  - `[low]` `[reject]` (verification-gap 4, other) lista wartości bez przecinka (`-Targets edge chrome`) czytana jako jedna nazwa — PowerShell zwiąże `chrome` z innym parametrem pozycyjnym, a nie z `-Targets`; czerwień jest więc poprawna albo dotyczy formy, której nikt nie wpisze.
  - `[false]` `[reject]` (intent 1) odczyt „poprawka na poziomie planu biegu” (REQ-05) nie ma testu — poziom planu biegu jest poza ticketem (`tools/live-run*`); wynik `-ShowPlan` jest w `## Verification`; automatyczny test w bramce idzie do `DW-NEW-backlog-41-1` (jak verification-gap 2).
  - `[medium]` `[patch]` (intent 2) tabela jest ręczną kopią semantyki checków, bez porównania z nimi — jak blind 3 (porównanie z AST i mapą).
  - `[false]` `[reject]` (intent 3) tabela REQ-02 jest poza diffem — REQ-02 każe ją w planie („plan ma tabelę”); jest w sekcji „Tabela przełączników (REQ-02)”.
  - `[false]` `[reject]` (intent 4) brak dowodu, że inne pozycje sprawdzono z prawdziwym zachowaniem checków — tabela REQ-02 ma odnośniki do wierszy kodu checków (`check-home-s10.ps1:114-116`, `:763`, `check-audio-tiles.ps1:469`...), a po patchu edge 4 także `check-supervise` i `check-update`.
  - `[false]` `[reject]` (intent 5) nazwa `-SkipShellTop` z ticketu a `-SkipShellTopPass` w kodzie, dodane `-Restore` i `-CrashRecovery` — to prawdziwa nazwa parametru (`check-home-s10.ps1:114`), a tryby dają ten sam fałszywy `fail not-selected` (Design Notes „Zakres strażnika”); tekst AD-22 ma tu błąd, który idzie do `Open`.
  - `[false]` `[reject]` (intent 6) krok 15 wybrany wariantem (1) bez dowodu `no-content` — dowód to `verdict.ps1:168-175` (jak blind 1) i przypadek `dpad-step-15-*` w self-teście `live-run.ps1`.
  - `[false]` `[reject]` (intent 7) brak okablowania bramki i dowodu „czerwień na starej mapie” w diffie — krok `coverage-map` bramki biegnie `tools/test-coverage-map.ps1` (`tools/run-gates.ps1:201`); czerwień na starej mapie jest w `## Implementation Notes` i w poleceniu 1 z `## Verification`.
  - `[false]` `[reject]` (intent 8) strażnik idzie poza „krok bez swojego przełącznika” (rodzaje `forbids` i `lists`) — REQ-04 mówi o przełącznikach AD-22, które usuwają krok albo wybierają części (AD-22: „Tryb to także przełącznik”); Design Notes „Zakres strażnika” to zapisują.
- patche zastosowane: tabela spójności (`Get-SwitchRuleTableProblems`, 2 przypadki); wiersze `check-supervise` i `check-update` (2 przypadki); zdanie o unikalności prefiksu w `.DESCRIPTION` i schemacie; dwie puste linie usunięte; zdanie o parserze biegu (komentarz przy tabeli) i dopasowane przypadki list; zdanie w DW-505.
- defer: `DW-NEW-backlog-41-1` (medium).
- do `Open` uchwytu (poza zakresem): tekst AD-22 (`-SkipShellTop` → `-SkipShellTopPass`; strażnik w Binds; kolumna `-Restore`, `-CrashRecovery`, `-Netflix`, `-GitHub`) — właściciel: Winston (`bmad-agent-architect`) przez Initiative Lead.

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

**Zapis dev (ALDER, 2026-12-22; kod bez zmian od commita `cf69b1118e5986130e19196d1dc8328fffb6d543`; logi w `%TEMP%\mediastation-briefs\`):**
1. Stara mapa z `174821ef` (`backlog-41-dev-oldmap.log`): kod 1, `FAIL check-netflix-dpad#15: run does not select the step: the call has no -EpisodePrompts`, `MAPTEST FAIL: 59 problems` (58 linii `no inventory for runner` i ta jedna); brak `syntax error`, `does not parse`, `not readable JSON`. Skrypt z `174821ef` na tej mapie: 58 problemów, bez linii dla `#15`.
2. Nowa mapa bez `-InventoryDir` (`backlog-41-dev-newmap.log`): kod 1 tylko z liniami `no inventory for runner` (`MAPTEST FAIL: 58 problems`), 0 linii `does not select the step`.
3. `pwsh ... test-coverage-map.ps1 -SelfTest` (`backlog-41-dev-selftest7.log`): kod 0, `SELFTEST PASS: 203 cases`, 27 przypadków `switch-*` PASS. `powershell ... -SelfTest` (`backlog-41-dev-selftest51.log`): kod 0, `SELFTEST PASS: 203 cases`, 27 `switch-*` PASS.
4. `pwsh ... live-run.ps1 -ShowPlan` (`backlog-41-dev-showplan-after.log`): kod 0, `PLAN RUN tools/check-netflix-dpad.ps1 -EpisodePrompts`, `PLAN invocations=35 run=34 skip=1 bad=0 l5=2`, 0 powtórzonych tekstów `PLAN RUN`.
5. Self-testy bramki: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest`: kod 0, `SELFTEST PASS (55 cases)`, 376 s. `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest`: kod 0, `SELFTEST PASS (55 cases)`.
6. Pełna bramka `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-41`: **nie biegła**. Dwie próby (`backlog-41-dev-gate-1.log`, `-2.log`) i trzecia (`-3.log`) czekały na mutex `Local\MediaStation.Gate` (trzymają go bramki epiki 7) i zostały zabite przez Backlog Leada (rozkaz Program Leada: GATE HOLD do „gates frei”). Brak linii `DOTNET` i `RUNNER`, brak `GATE PASS` i `GATE FAIL`. Do zrobienia: jedna bramka po „gates frei” (po scaleniu `master` do gałęzi przez Backlog Leada), potem `pwsh -NoProfile -File tools/test-coverage-map.ps1 -InventoryDir <LogDir>\inventory` (oczekiwane `MAPTEST PASS`). Testy `dotnet test` i `npm test` biegną w bramce; osobnych pełnych przebiegów nie było, więc brak logów `backlog-41-dev-test-<k>.log` i brak czerwonych testów do zapisania.

**Live (not-applicable: live checks off)** — oba punkty wyżej bez zmian, `not-applicable`, powód `live checks off`.
## Auto Run Result

Status: in-review

Blocking condition: bramka (`tools/run-gates.ps1 -Ref backlog-41`) nie biegła: wstrzymanie bramki (GATE HOLD) z rozkazu Program Leada, do „gates frei”. Cała reszta pracy jest zrobiona i zatwierdzona.

- Zmiana: `run` pozycji `check-netflix-dpad#15` = `tools/check-netflix-dpad.ps1 -EpisodePrompts` (osobne wywołanie, bez `-IntroEpisodeId`); strażnik w `tools/test-coverage-map.ps1` (tabela `$switchStepRules`, `Get-SwitchRunProblem`, `Get-SwitchRuleTableProblems`, 27 przypadków `switch-*`), czerwony na mapie z `174821ef` na pozycji `check-netflix-dpad#15`, zielony na nowej; DW-505 `status: done 2026-12-22`.
- Pliki: `tools/coverage-map.json` (jedna linia), `tools/test-coverage-map.ps1`, `tools/coverage-map.schema.md`, `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (DW-505 zamknięty; nowy `DW-NEW-backlog-41-1`), ten plan.
- Przegląd (thorough, 4 soczewki): 29 uwag; patche: 2 wpisy medium (tabela spójności z AST i mapą; wiersze `check-supervise -Netflix` i `check-update -GitHub`) i 2 low (zdanie o unikalności prefiksu, puste linie); odroczone: 1 (`DW-NEW-backlog-41-1`, medium, brak testu `-ShowPlan` na mapie repo w bramce); odrzucone: 11 false i 12 low z powodami w `## Review Triage Log`.
- Zalecany przegląd następny: `true`. Ryzyko bez niezależnego przeglądu: `Get-SwitchRuleTableProblems`, dwa wiersze tabeli i ich przypadki powstały po przeglądzie (2 patche medium).
- Weryfikacja: patrz `## Verification`, „Zapis dev”. Pełna bramka czeka.
- Ryzyka: bramka nie dała `GATE PASS`; testy xUnit `CoverageMapTestScriptTests` (uruchamiają `test-coverage-map.ps1` na mapie repo w 5.1 i 7) nie biegły osobno; na mapie repo bez `-InventoryDir` test mapy daje tylko linie `no inventory for runner` (0 linii strażnika).
- Dla uchwytu: tekst AD-22 (`_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`) poza ticketem: `-SkipShellTop` → `-SkipShellTopPass`; strażnik w Binds; kolumny `-Restore`, `-CrashRecovery`, `-Netflix`, `-GitHub` (właściciel: Winston przez Initiative Leada).

## Independent review

Review backlog-41, 2026-12-22 (auto), ran on ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Skill `bmad-review`, pełny przegląd diffu `174821ef..d4d64fcd` (baza jest przodkiem HEAD, `git merge-base --is-ancestor`, kod 0). Soczewki: `adversarial`, `edge-case-hunter` (z planem jako `claims`), `verification-gap`; `structure` i `prose` nie dotyczą diffu kodu. Każda soczewka biegła w osobnym agencie i nie widziała wyników innych. Plan nie był źródłem zaufania: każdą uwagę sprawdziłem w kodzie.

### Triage

24 uwagi soczewek (adversarial A1-A16, edge-case-hunter E1-E6, verification-gap V1-V2) i 2 własne (te same co A1 i A11): patch 11, defer 4 (jeden wpis `DW-NEW-backlog-41-2`), reject 9; A3 i A7 mają część patch albo defer i część reject.

- `[patch]` A1 (i własna): front matter planu nie miał końca: `severity: medium---`. Teraz `severity: medium` i osobna linia `---`.
- `[patch]` A11 (i własna): `deferred-work.md` i ten plan nie miały końcowego znaku nowej linii (następny dopisany wpis DW skleiłby się ze `status: open`). Dodany.
- `[patch]` A10: linia `Update` DW-505 mówiła, że bez `-IntroEpisodeId` check daje wynik `no-content`. `Get-DpadStepVerdictReason` (`verdict.ps1:168-175`) daje `no-content` tylko dla znanych luk; inna luka daje `FAIL`. Zdanie poprawione: `PASS`, `NOT-APPLICABLE no-content` dla znanych luk albo `FAIL` dla innej luki.
- `[patch]` V2, E2, E5 (claim): `check-browserhost-e2e` zmienia fazy na małe litery (`check-browserhost-e2e.ps1:142`), a strażnik porównywał `-Phases` z wielkością liter: `-Phases Tracer` dawał fałszywą czerwień. Wiersz `-Phases` ma teraz `IgnoreCase = $true`, `Get-SwitchRunProblem` porównuje wtedy bez wielkości liter; `-Targets` (`check-home-s10`, `-cnotcontains`) zostaje porządkowy. Nowy przypadek `switch-browserhost-phases-case-ignored` (zielony); `switch-s10-targets-case-differs` dalej czerwony. Zdanie w Design Notes („inna wielkość liter daje czerwień, kierunek bezpieczny”) jest prawdziwe tylko dla `-Targets`.
- `[patch]` V1: przypadek `switch-dpad-15-with-episodeprompts` dawał mapie tę samą wartość, którą mapa repo już ma (powtórka `repo-copy`). Teraz `switch-dpad-15-with-episodeprompts-and-value` z `-EpisodePrompts -IntroEpisodeId 1` (forma z pomocy checku i z self-testu biegu).
- `[patch]` A13: nowe przypadki `switch-list-forbids-element`, `switch-list-lists-element` (tekst `run element 2` dla rodzajów `forbids` i `lists`), `switch-list-needs-person` (lista `run` z `needsPerson`) i `switch-s10-first-rule-wins` (`-Restore` z `-SkipShellTop`: linia pierwszej reguły tabeli, `-SkipShellTopPass`).
- `[patch]` A14: `Get-SwitchRuleTableProblems` gubił błąd składni i brak pliku checku (dawał mylącą linię „no parameter”). Teraz linie `tools/<check>.ps1 does not exist` i `tools/<check>.ps1 has a syntax error: ...`, bez linii parametru (jedna przyczyna, jedna linia); `switch-rule-table-typo-is-red` sprawdza brak pliku.
- `[patch]` A8, A3 (część tekstu), E6 (claim): schemat i `.DESCRIPTION` mówiły „as PowerShell binds it” i podawały listę po przecinku jako formę wartości. Teraz: uproszczenie wiązania PowerShell (bez unikalności prefiksu, bez pierwszeństwa dokładnej nazwy, bez wartości, bez wiązania przez pozycję); lista po przecinku jest czytana, ale skrypt biegu odrzuca ją jako `bad-run`; `-Phases` bez wielkości liter.
- `[defer]` A5, E1, E3, E4, A7 (część: dokładna nazwa innego parametru) → `DW-NEW-backlog-41-2` (low): tabela to ręczna kopia reguł checków (nowy przełącznik albo krok bez wiersza nie daje linii; zamiana `Names` przy tej samej liczbie przechodzi); strażnik nie czyta wartości wiązanej przez pozycję i nie rozwiązuje tokenu względem listy parametrów. Dziś żadna pozycja mapy nie ma takiej formy, a żaden przełącznik tabeli nie ma innego parametru, którego pełna nazwa jest jego prefiksem (sprawdzone na AST sześciu checków). Naprawa to nowa sonda AST, poza REQ ticketu.
- `[reject]` A2: DW-505 `done` przed bramką. Gałąź idzie do `master` dopiero po bramce, którą kolejkuje Lead; REQ-06 każe zamknąć wpis z końcem ticketu, a dowód mapy (stara czerwona, nowa zielona) jest niżej.
- `[reject]` A3 (reguła `bad-run` w teście mapy): to praca `DW-NEW-backlog-41-1` (test `-ShowPlan` na mapie repo w bramce); powtórzenie parsera `plan.ps1` w teście mapy dałoby trzecią kopię reguły. Tekst schematu poprawiony (patch wyżej).
- `[reject]` A4: tabela jest sprawdzana tylko w `-SelfTest`. Bramka biegnie ten self-test przez xUnit `CoverageMapTestScriptTests` (5.1 i 7), więc literówka w tabeli daje czerwień bramki.
- `[reject]` A6: `restore-chrome` z `-Restore` bez `-Targets` jest zielony, bo check bierze wtedy wszystkie cele restore (`check-home-s10.ps1:1896-1898`); reguła `lists` bez tokenu nie daje linii. Zgodne z checkiem i z tabelą REQ-02.
- `[reject]` A7 (`-X:$false`, `-Moonlight`, liczba ujemna): jak triage dev (blind 4, edge 1): parser biegu odrzuca `$false`; niejednoznaczny prefiks PowerShell zatrzymuje sam; tekst schematu mówi teraz, że to uproszczenie.
- `[reject]` A9: dpad biegnie dwa razy. `-ShowPlan` pokazuje kolejność: goły `tools/check-netflix-dpad.ps1` przed `... -EpisodePrompts`, a pozycje `#16`, `#17` mają wynik tylko z gołego wywołania, więc przesunięcie pozycji przez krok 15 ich nie dotyka. Koszt czasu jest w Design Notes.
- `[reject]` A12: `DW-NEW-backlog-41-<k>` to forma, którą każe brief; numer daje Lead przy scaleniu.
- `[reject]` A15: odnośniki wierszy w Code Map dotyczą `baseline_revision`; zadania są zrobione, a bramka nie jest zadaniem planu (wstrzymana, niżej).
- `[reject]` A16: tekst AD-22 jest poza ticketem; idzie do `Open` uchwytu (właściciel: Winston przez Initiative Leada), jak w triage dev.

### Weryfikacja (ALDER, 2026-12-22)

Logi w `%TEMP%\mediastation-briefs\`. Brak czerwonych testów.

1. `backlog-41-review-test-1.log`: `powershell ... tools/run-gates.ps1 -SelfTest`, zatrzymany przeze mnie po ok. 1 min (biegła bramka `7.3-review-4`; reguła kolejki bramek Backlog Leada). Bez wyniku; nie liczy się.
2. Stara mapa z `174821ef` (`-MapPath`, `backlog-41-review-test-3.log`): kod 1, `FAIL check-netflix-dpad#15: run does not select the step: the call has no -EpisodePrompts`, `MAPTEST FAIL: 59 problems`; brak `syntax error`, `does not parse`, `not readable JSON`.
3. Nowa mapa bez `-InventoryDir` (`backlog-41-review-test-4.log`): kod 1, `MAPTEST FAIL: 58 problems`, same linie `no inventory for runner`, 0 linii `does not select the step`.
4. `pwsh ... tools/test-coverage-map.ps1 -SelfTest` (`backlog-41-review-test-5.log`): kod 0, `SELFTEST PASS: 208 cases`, 32 przypadki `switch-*` PASS. `powershell ... -SelfTest` (`backlog-41-review-test-6.log`): kod 0, `SELFTEST PASS: 208 cases`.
5. `pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan` (`backlog-41-review-test-7.log`): kod 0, `PLAN RUN tools/check-netflix-dpad.ps1 -EpisodePrompts`, `PLAN invocations=35 run=34 skip=1 bad=0 l5=2`, 0 powtórzonych tekstów `PLAN RUN`.
6. Punkty 4 (5.1) i 5 skończyły się ok. 1 min po starcie bramki `7.3-merge` (13:09:27); oba zielone. Dalsze testy czekały na koniec bramki.
7. Self-testy bramki po końcu bramki `7.3-merge` (13:48:07): `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` (`backlog-41-review-test-8.log`): kod 0, `SELFTEST PASS (55 cases)`, 321 s. `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` (`backlog-41-review-test-9.log`): kod 0, `SELFTEST PASS (55 cases)`, 373 s. Bramka w `mediastation_worktrees\backlog-integration` ruszyła o 13:54:54, w czasie drugiego self-testu (13:54-14:00); self-test zielony, wpływ na tamtą bramkę (DW-494) ocenia Lead.
8. `dotnet test`: nie biegł (brak zmiany kodu .NET).

Pełna bramka (`tools/run-gates.ps1 -Ref backlog-41`): **gate not run: lead queues it**. Wstrzymana z rozkazu Program Leada; Backlog Lead biegnie ją po scaleniu 40 i 39.

**Live (not-applicable: live checks off)** — oba punkty `## Verification` bez zmian: `not-applicable`, powód `live checks off`.

## Ticket Lead note (2026-12-22)

The full gate did not run in the ticket build: the Backlog Lead queues it (gate queue rule) and runs it after the merges of backlog-40 and backlog-39, then records its result. Status set to `built` on this basis (auto).
