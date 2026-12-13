---
title: 'Skrypt biegu: plan wywołań run i ocena pozycji z linii STEP (jedno wywołanie raz, powód obowiązkowy)'
type: feature
ticket: '6'
created: '2026-12-13'
status: built
baseline_revision: '3c34d3a88e0bb1812c666d50d98b2a3670bce520'
route: full
route_source: pinned
risk: high
review: thorough
review_source: pinned
lenses_ran:
  - blind-hunter
  - edge-case-hunter
  - verification-gap
  - intent-alignment
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: []
deferred:
  - summary: >-
      DW-NEW-6.6-1: pozycja check-netflix-dpad#15 ma run bez -EpisodePrompts, więc pierwszy żywy bieg da jej fail not-selected (naprawa w mapie, przed live_run = true).
    evidence: |-
      Przypadki dpad-step-15-without-episode-prompts i dpad-step-15-with-episode-prompts w tools/live-run.ps1 -SelfTest: STEP 15 NOT-APPLICABLE not-selected w wywołaniu z mapy daje fail not-selected, a wywołanie z -EpisodePrompts -IntroEpisodeId 1 w run daje pass. Wpis w deferred-work.md.
    location: >-
      tools/coverage-map.json (check-netflix-dpad#15), tools/live-run/plan.ps1
    severity: medium
---

<intent-contract>

## Intent

**Problem:** AD-22 („Jeden bieg na wywołanie”, „Powód obowiązkowy”, „Krok trybu, który nie biegnie”, L7) mówi, jak żywy bieg wybiera wywołania `run` z mapy i jak ocenia pozycję z linii `STEP`, ale `tools/live-run.ps1` nie istnieje. Bez tej reguły bieg uruchomi check kilka razy, pominie tryby (DW-436, DW-441, DW-449), zaczeka na człowieka (DW-437) albo przyjmie „nie dotyczy” bez powodu jako zielone.

**Approach:** Nowy szkielet `tools/live-run.ps1` z `-SelfTest` i plik czystych funkcji `tools/live-run/plan.ps1` (dot-source, jak `tools/check-netflix-dpad/verdict.ps1`): plan wywołań z mapy, uruchomienie każdego wywołania raz przez szew (w teście fałszywy check, który drukuje zadane linie `STEP`) i ocena każdej pozycji tylko z linii wywołań jej `run`, z wynikiem najgorszym z listy. `Get-SelfTestChecks` dostaje jedną nazwaną pozycję `live-run.ps1`, więc krok `selftests` bramki uruchamia self-test bez zmiany `tools/run-gates.ps1`.

## Boundaries & Constraints

**Always:**
- Maszyna: ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, sprawdzone 2026-12-13 na starcie planu). Baza `3c34d3a8` (6.1-6.5, 6.22, 6.23 scalone; tryb ścisły powodu włączony domyślnie).
- Listę powodów i parę „powód → wynik” skrypt bierze z modułu (`Get-StepReasonResult`, `Get-StepFieldProblems` w `tools/MediaStation.Checks.psm1`). Skrypt nie ma własnej kopii listy.
- Skrypt czyta tylko linie `STEP`. Kod wyjścia checku nie wpływa na wynik pozycji.
- Wynik pozycji: `pass`, `fail`, `not-applicable` albo `could-not-run`, z powodem przy trzech ostatnich, gdy go ma. `not-selected` nigdy nie jest wynikiem `not-applicable`. Wynik nie zmienia `status` pozycji (`mapStatus` = `status` z mapy).
- Testy czytają fałszywą kopię mapy w folderze tymczasowym, nie `tools/coverage-map.json`. Fałszywy check to mały skrypt w folderze tymczasowym. Żaden test nie pisze do prawdziwego `%LOCALAPPDATA%\MediaStation` (strażnik 5.10).
- Kod, komentarze i wyjście skryptu po angielsku, ASCII (jak inne skrypty `tools/`). Plan i wpisy DW po polsku.
- Każdy nowy przypadek ma przypadek ujemny.

**Never:**
- Bez żywego checku, aplikacji, Edge i konta Netflix: live checks off. Bez `-DesktopOnly`, bez testów `Category=Desktop`.
- Bez pracy innych wpisów: pole `excluded` nie działa (wpis 7; pozycja z `excluded` jest oceniana jak każda inna), bez `run.jsonl`, `report.json`, linii `LIVE-RUN` i retencji (wpis 8), bez sprawdzenia bezczynności i haka LL (wpis 11), bez `foreground.lock` i `MS_FOREGROUND_LOCK_OWNER` (wpis 12), bez źródeł L5 z TRX i `CASE` (wpis 15), bez mutexu bramki (wpis 16), bez odmowy `live_run = false`, worktree biegu i budowy (wpis 17), bez limitu czasu wywołania (wpis 17).
- Bez ponowień: skrypt nie ponawia żadnego wyniku (ponowienie według powodu to sprawa Leada, AD-21).
- Bez zmiany `tools/run-gates.ps1`, `tools/coverage-map.json`, `tools/coverage-map.schema.md`, `tools/test-coverage-map.ps1`, modułu i checków. Bez nowego kroku bramki.
- Bez `Invoke-Expression` na tekście `run`.

## I/O & Edge-Case Matrix

Wywołanie = tekst `run` z mapy (tożsamość wywołania, porównanie porządkowe po przycięciu spacji na końcach). Pozycja `desktop:*` nie należy do tego wpisu (wpis 15).

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Plan: jedno wywołanie, kilka pozycji | trzy pozycje `live-only` z tym samym `run` | plan ma to wywołanie raz; fałszywy check biegnie raz (licznik wywołań = 1) | brak |
| Plan: kolejność mapy | pozycje z `run` A, B, A, C (i lista [C, D]) | plan A, B, C, D (pierwsze wystąpienie w kolejności pozycji i elementów listy) | brak |
| Plan: tylko `covered` | wywołanie, które nazywa tylko pozycja `covered` z `run` | nie ma go w planie | brak |
| Plan: same `needsPerson` | wszystkie pozycje wywołania mają `needsPerson: true` | wywołanie nie biegnie (licznik 0); każda jego pozycja `not-applicable needs-person` | brak |
| `needsPerson` w biegnącym wywołaniu | pozycja `needsPerson` obok innych pozycji tego `run` | wywołanie biegnie; pozycja `needsPerson` dostaje `not-applicable needs-person` bez względu na swoją linię | brak |
| Dodatkowe argumenty | `run` `tools/check-netflix-preflight.ps1`, wiersz w `tools/live-run.config.json` | check dostaje `-NonInteractive`; tożsamość wywołania zostaje tekstem z mapy; argument już obecny nie jest dodany drugi raz | brak |
| Kod wyjścia checku | fałszywy preflight drukuje 5 linii i kończy się kodem 1 | wyniki pozycji tylko z linii (`sound` `not-applicable needs-person`, reszta z linii) | brak |
| Linia `PASS` / `FAIL` | `STEP 3 PASS`, `STEP 4 FAIL` | `pass`, `fail` (bez powodu) | brak |
| Powody wpisu 23 | `STEP 5 NOT-APPLICABLE no-content`, `STEP 6 COULD-NOT-RUN foreground-refused`, `STEP 7 COULD-NOT-RUN no-build` | `not-applicable no-content`, `could-not-run foreground-refused`, `could-not-run no-build` | brak |
| Brak linii kroku | wywołanie `run` pozycji nie drukuje jej kroku (albo check nie istnieje) | `could-not-run no-step-line` | brak |
| Brak powodu | `STEP 8 NOT-APPLICABLE` albo `STEP 8 COULD-NOT-RUN` | `fail no-reason`; licznik wywołań zostaje 1 (bez ponowienia) | błąd checku |
| Zła linia | powód spoza listy, para niezgodna z modułem (`COULD-NOT-RUN no-content`), powód przy `PASS`, dwie linie tego samego kroku w jednym wywołaniu | `fail bad-step-line` | błąd checku, decyzja (auto) w Design Notes |
| Zły `run` | `run`, którego parser nie rozkłada na ścieżkę i stałe argumenty (np. `$x`, `;`, potok) | wywołanie nie biegnie; jego pozycje `fail bad-run` | błąd mapy |
| Linie spoza `run` pozycji | pozycja z `run` A; wywołanie B tego samego checku drukuje jej krok jako `FAIL` | wynik pozycji tylko z A; linia z B pominięta | brak |
| Lista `run`: najgorszy | pozycja z `run` [A, B]; A daje `PASS`, B `COULD-NOT-RUN busy` | `could-not-run busy`; kolejność: `fail` > `could-not-run` > `not-applicable` > `pass`; przy remisie powód i dowód z pierwszego wywołania listy | brak |
| `not-selected` w `run` pozycji | wywołanie z `run` pozycji drukuje `STEP x NOT-APPLICABLE not-selected` | `fail not-selected` (błąd mapy, bez ponowienia) | błąd mapy |
| `not-selected` spoza `run` | inne wywołanie tego checku drukuje krok pozycji jako `not-selected` | nie wpływa na pozycję | brak |
| Krok 15 dpad bez `-EpisodePrompts` | pozycja `check-netflix-dpad#15` z `run` `tools/check-netflix-dpad.ps1`; linia `STEP 15 NOT-APPLICABLE not-selected` | `fail not-selected` | błąd mapy |
| Krok 15 dpad z `-EpisodePrompts` | `run` pozycji `tools/check-netflix-dpad.ps1 -EpisodePrompts -IntroEpisodeId 1` drukuje `STEP 15 PASS`; wywołanie bez parametru (z innych pozycji) drukuje `STEP 15 NOT-APPLICABLE not-selected` | `pass`; linia `not-selected` pominięta | brak |
| `covered` z `run` | pozycja `covered` z `run` A (A w planie dzięki pozycji `live-only`); A daje jej krokowi `not-selected` | `fail not-selected`, `mapStatus` `covered` | brak |
| `covered` bez `run` | pozycja `covered` bez `run`; plan ma wywołania tego samego checku (`tools/<check>.ps1`) | wynik najgorszy z linii tych wywołań; linie `not-selected` pominięte; bez żadnej linii `could-not-run no-step-line`; `FAIL` daje `fail` | brak |
| `covered` poza planem | pozycja `covered`, której check nie ma wywołania w planie (dziś `check-shell-long-title#all`) | brak wyniku: pozycja nie należy do biegu (raport to wpis 8) | brak |
| Runner: nazwana pozycja | folder z `live-run.ps1` z `[switch]$SelfTest` | `-List` wymienia `live-run` po checkach; bieg uruchamia jego `-SelfTest` w 5.1 i 7 | brak |
| Runner: przypadek ujemny | folder z `live-run.ps1` bez `[switch]$SelfTest` | linia `FAIL live-run: ... has no [switch]$SelfTest parameter`, `SELFTESTS FAIL`, kod 1 (także z `-List`) | czerwień |
| Bez `-SelfTest` i `-ShowPlan` | `tools/live-run.ps1` bez przełączników | linia o tym, że żywy bieg buduje wpis 17; kod 2; żaden check nie biegnie | brak |

</intent-contract>

## Code Map

- `tools/MediaStation.Checks.psm1:1596-1659` -- protokół `STEP`: `$script:StepReasons` (12 powodów), `$script:NotApplicableReasons`, `Get-StepReasonResult` (powód → `NOT-APPLICABLE`/`COULD-NOT-RUN`/''), `Get-StepFieldProblems -Id -Result -Reason -RequireReason` (pola jednej linii, z parą). Użyj ich do walidacji linii; nie zmieniaj modułu. Regex linii jak w `Get-StepLineProblems:1673`: `^STEP ([^ ]*) ([^ ]*)(?: ([^ ]+))?$`.
- `tools/check-netflix-dpad/verdict.ps1:1` -- wzorzec pliku funkcji: strażnik `if ($MyInvocation.InvocationName -ne '.') { throw ... }` i czyste funkcje. Ten sam kształt dla `tools/live-run/plan.ps1`.
- `tools/run-all-check-selftests.ps1:62-75` -- `Get-SelfTestChecks`: AST `ParamBlock`, `[switch]$SelfTest`, tylko `check-*.ps1`. Dodaj nazwaną pozycję `live-run.ps1` (po checkach) i problem, gdy plik jest bez przełącznika; `:140-147` `-List` i pusta lista; nagłówek `:6-10` mówi „a file that is not check-* does not count” → dopisz wyjątek. Runner czyta tylko kod wyjścia dziecka (`Invoke-TimedChild`).
- `tools/run-gates.ps1:200` -- krok `selftests` woła runner; `:954-955` inwentarz `cases.jsonl` czyta tylko pliki `^(check-[a-z0-9-]+)-(5\.1|7)\.out\.txt`, więc linie `CASE` z `live-run-*.out.txt` nie wchodzą do inwentarza (dobrze: mapa nie ma `selftest:live-run`). Bez zmian; DW-448 nie dotyczy.
- `tools/check-checks-module.ps1:1081-1184` -- przypadki `selftest-runner-*` na fiksturach w folderze tymczasowym (`Invoke-SelfTestRunner`, `$fixtureFiles`). Dopisz dwa przypadki (nazwana pozycja z przełącznikiem; bez przełącznika: kod 1) i `live-run` w `$mustList` przypadku `selftest-runner-real-tools:1179`. Reguły pliku dla każdego `tools/*.ps1` (parsowanie, brak definicji przeniesionych nazw modułu, `module-calls-exported`, reguły funkcji stopu) obejmą też `tools/live-run.ps1`: nie definiuj w nim nazw funkcji modułu i wołaj tylko eksportowane.
- `tools/coverage-map.json` (fakty na `3c34d3a8`) -- 285 pozycji: `covered` 33, `live-only` 252 (w tym 18 `desktop:`), `gap` 0; żadna `covered` nie ma `run`; żadna lista `run`; `excluded` 0; `needsPerson`: `check-browserhost-cdp-reset#3`, `check-netflix-preflight#sound`, `check-home-s10#s10-edge`, `#s10-moonlight`, `#s10-desktop`. Plan z prawdziwej mapy: 32 wywołania, 31 biegnie, 1 nie biegnie (`tools/check-home-s10.ps1`, same `needsPerson`). `check-netflix-dpad#15` ma `run` `tools/check-netflix-dpad.ps1` (bez `-EpisodePrompts`). `check-shell-long-title#all` (`covered`) nie ma wywołania w planie. Mapy nie zmieniaj.
- `tools/coverage-map.schema.md:31` -- wiersz `run`: tekst albo lista, prefiks `tools/<check>.ps1`, wynik najgorszy. Tylko do odczytu.
- `tools/check-netflix-preflight.ps1:26,158,196,208` -- `-NonInteractive`: bez pytania krok `sound` to `NOT-APPLICABLE needs-person`, kod 1.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (LF, polski) -- DW-432 `:4701`, DW-436 `:4730`, DW-437 `:4740`, DW-441 `:4777`, DW-449 `:4865` (numery linii to wskazówki). Format Update jak w istniejących wpisach: `Update 2026-12-13 (auto), <kto>, ran on ALDER (B760 Pro RS/D4, Windows 11 Home): ...` i linia `status:`.
- `tests/MediaStation.Core.Tests/CheckInventoryTests.cs:23` -- wylicza tylko `tools/check-*.ps1`; `live-run.ps1` go nie dotyczy (bez zmian).

## Tasks & Acceptance

**Execution:**
- [x] `tools/live-run.config.json` -- nowy: `{ "schemaVersion": 1, "extraArguments": [ { "script": "tools/check-netflix-preflight.ps1", "add": [ "-NonInteractive" ] } ] }` (DW-437). Wpis 11 dopisze sekcje maszyn (AD-21, „Config maszyny”); ten wpis nie dodaje żadnej.
- [x] `tools/live-run/plan.ps1` -- nowy plik czystych funkcji (strażnik dot-source): `ConvertTo-LiveRunInvocation` (AST `Parser.ParseInput`: jedna komenda, pierwszy element to ścieżka `tools/...ps1`, reszta to `CommandParameterAst` albo stałe; inaczej problem → `bad-run`), `Get-LiveRunPlan -Items -ExtraArguments` (wywołania w kolejności mapy, pozycje każdego, `Runs`/`SkipReason`, argumenty z dodatkami; pomija `desktop:*`), `Get-LiveRunStepVerdict -Lines -Step -InItemRun` (wynik jednego wywołania dla jednego kroku), `Get-LiveRunWorst`, `Get-LiveRunItemResults -Items -Plan -Output` (wynik, powód, `mapStatus`, dowód: tekst wywołania i linia). Reguły według I/O Matrix i Design Notes; zmienna `$script:LiveRunBrokenRule` wyłącza jedną regułę (`no-reason`, `worst-of-list`, `not-selected`) tylko dla przypadków ujemnych -- jeden plik reguł, czytany przez skrypt i self-test.
- [x] `tools/live-run.ps1` -- skrypt: `param([switch]$SelfTest, [switch]$ShowPlan, [ValidateSet('', 'no-reason', 'worst-of-list', 'not-selected')][string]$BreakRule = '', [string]$MapPath, [string]$ConfigPath, [string]$Root)`; import modułu jak inne checki; dot-source `live-run/plan.ps1`; `Invoke-LiveRunPlan -Plan -Root -Invoker` (szew: domyślnie dziecko tej samej edycji `-NoProfile -NonInteractive -ExecutionPolicy Bypass -File <Root>\<script> <args>`, wyjście 2>&1 jako linie; każde wywołanie z `Runs` raz). Domyślnie `-Root` to folder nad `$PSScriptRoot`, `-MapPath` to `<Root>\tools\coverage-map.json`, `-ConfigPath` to `<Root>\tools\live-run.config.json`. `-ShowPlan`: czyta mapę i config, drukuje jedną linię na wywołanie w kolejności planu: `PLAN RUN <ścieżka skryptu> <argumenty z dodatkami>` / `PLAN SKIP needs-person <run>` / `PLAN BAD-RUN <run>` i `PLAN invocations=<n> run=<a> skip=<b> bad=<c>`, nic nie uruchamia, kod 0. Bez przełączników: linia `live-run: the live run is built by entry 17; use -SelfTest or -ShowPlan`, kod 2. Pomoc (`<# .SYNOPSIS ... #>`) po angielsku, z AD-21/AD-22 i granicami wpisów 7, 8, 11-17.
- [x] `tools/live-run.ps1` (`-SelfTest`) -- przypadki z I/O Matrix na fałszywej mapie, fałszywym configu i fałszywych checkach w folderze tymczasowym (`<tmp>\tools\check-fake-*.ps1`, każdy dopisuje swoje argumenty do pliku licznika w `<tmp>` i drukuje linie zależne od argumentów), linie `CASE` przez `Write-CaseResult`, `SELFTEST PASS|FAIL: <n> cases`, kod 0/1. Przypadek preflight czyta wiersz z prawdziwego `tools/live-run.config.json`. Przypadki ujemne reguł: self-test (bez `-BreakRule`) uruchamia siebie jako dziecko z każdym `-BreakRule` i wymaga kodu 1 od każdego (`break-rule-<name>-is-red`); dziecko z `-BreakRule` nie uruchamia tych przypadków. Przypadki `-ShowPlan` na fałszywej mapie (liczby, kod 0, licznik 0) i bez przełączników (kod 2, licznik 0). Folder tymczasowy usunięty w `finally`.
- [x] `tools/run-all-check-selftests.ps1` -- `Get-SelfTestChecks`: po plikach `check-*` nazwana pozycja `live-run.ps1` (ta sama reguła AST); plik bez przełącznika daje problem: linia `FAIL live-run: tools/live-run.ps1 has no [switch]$SelfTest parameter`, kod 1 przy biegu i przy `-List`. Brak pliku: nic. Nagłówek i komentarz.
- [x] `tools/check-checks-module.ps1` -- przypadki `selftest-runner-named-live-run` (fikstura z `check-a.ps1` i `live-run.ps1` z przełącznikiem: `-List` = `check-a,live-run`, bieg `PASS live-run [5.1]` i `[7]`, kod 0) i `selftest-runner-named-live-run-no-switch` (kod 1 przy biegu i `-List`, linia `FAIL live-run`); `live-run` w `$mustList`. Opis przypadków w nagłówku (`:36`).
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- Update z wynikiem (SHA, przypadki self-testu) w DW-432 (decyzja: osobne wywołania, duplikat przyjęty na pierwsze biegi, czas zmierzy pierwszy bieg; `status: open`), DW-436, DW-441, DW-449 (`status: closed`, po wpisach 5 i 6), DW-437 (`-NonInteractive` z configu, wynik tylko z linii; `status: closed`). Nowy wpis `### DW-NEW-6.6-1: Pozycja check-netflix-dpad#15 ma run bez -EpisodePrompts, więc pierwszy żywy bieg da jej fail not-selected.` (severity medium, owner epic-zywy-bieg-raz-na-epike, przed `live_run = true`; naprawa w mapie: osobne `run` z `-EpisodePrompts -IntroEpisodeId <n>` albo `needsPerson`; ten sam typ ryzyka dla przełączników z AD-22: `-SkipShellTop`/`-Targets` `check-home-s10`, `-Phases` `check-browserhost-e2e`, `-NetflixStandIn`/`-MoonlightStandIn` `check-audio-tiles`, gdy check drukuje ich kroki jako `not-selected` w wywołaniu z mapy) i ten sam placeholder w `deferred` planu.

**Acceptance Criteria:**
- Given gałąź ze zmianą, when `tools/run-all-check-selftests.ps1 -List` biegnie na prawdziwym `tools/`, then lista zawiera `live-run`, a bieg runnera ma wiersze `PASS live-run [5.1]` i `PASS live-run [7]`.
- Given `tools/live-run.ps1 -SelfTest` w `powershell` i `pwsh`, when biegnie, then kod 0, `SELFTEST PASS`, każdy wiersz I/O Matrix ma przypadek `CASE PASS`, a przypadki `break-rule-no-reason-is-red`, `break-rule-worst-of-list-is-red`, `break-rule-not-selected-is-red` są `PASS`.
- Given `tools/live-run.ps1 -SelfTest -BreakRule <name>` dla każdej z trzech reguł, when biegnie, then kod 1 i co najmniej jeden `CASE FAIL` przypadku tej reguły.
- Given `tools/live-run.ps1 -ShowPlan` na prawdziwej mapie, when biegnie, then kod 0 i linia `PLAN invocations=32 run=31 skip=1 bad=0` (liczby z mapy na bazie gałęzi; inna liczba po zmianie mapy na `master` jest zapisana w planie z powodem), a `PLAN RUN` dla preflight ma `-NonInteractive`.
- Given wspólny `verify` epiki, when dev kończy, then `dotnet test --filter "Category!=Desktop"` zielone, `tools/check-checks-module.ps1 -NoDesktop` zielone w 5.1 i 7, jedna bramka `GATE PASS` z `MAP covered=33 live-only=252 gap=0` (`covered` nie maleje).
- Given `deferred-work.md`, when dev kończy, then DW-432, DW-436, DW-437, DW-441, DW-449 mają Update z wynikiem, DW-436, DW-437, DW-441 i DW-449 mają `status: closed`, a `DW-NEW-6.6-1` jest wpisem i pozycją `deferred` planu.

## Implementation Notes

Dev 6.6 (bmad-build-auto, trasa `full`), 2026-12-13, ALDER (B760 Pro RS/D4, Windows 11 Home), baza `3c34d3a88e0bb1812c666d50d98b2a3670bce520`. Live checks off, verification stage off.

**Pliki:**
- `tools/live-run/plan.ps1` -- nowy, czyste funkcje (strażnik dot-source): `ConvertTo-LiveRunInvocation` (AST: jedna komenda, ścieżka `tools/<nazwa>.ps1`, stałe argumenty bez białych znaków i cudzysłowów; inaczej problem), `Get-LiveRunPlan`, `Get-LiveRunStepVerdict`, `Get-LiveRunWorst`, `Get-LiveRunItemResults`; `$script:LiveRunBrokenRule` wyłącza jedną regułę tylko dla przypadków ujemnych.
- `tools/live-run.ps1` -- nowy: `-SelfTest` (51 przypadków), `-ShowPlan`, `-BreakRule`, `Invoke-LiveRunPlan` (szew `-Invoker`, domyślnie dziecko tej samej edycji), bez przełączników: kod 2.
- `tools/live-run.config.json` -- nowy, jeden wiersz: `-NonInteractive` dla `tools/check-netflix-preflight.ps1`.
- `tools/run-all-check-selftests.ps1` -- `Get-SelfTestChecks` bierze po checkach plik `live-run.ps1` po nazwie (ta sama reguła AST, wspólna funkcja `Test-HasSelfTestSwitch`); `Get-SelfTestProblems`: plik bez przełącznika to linia `FAIL live-run: tools/live-run.ps1 has no [switch]$SelfTest parameter`, `SELFTESTS FAIL` i kod 1, także z `-List`. Nagłówek dopisany.
- `tools/check-checks-module.ps1` -- przypadki `selftest-runner-named-live-run` i `selftest-runner-named-live-run-no-switch`, `live-run` w `$mustList`, opis w nagłówku.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- Update w DW-432 (`open`), DW-436, DW-437, DW-441, DW-449 (`closed`) i nowy wpis `DW-NEW-6.6-1`.

**Decyzje (auto), 2026-12-13:**
- `Get-StepFieldProblems` (nazwany w planie) nie jest eksportowany z modułu, a reguła `module-calls-exported` zabrania skryptom wołać nieeksportowanych funkcji. Skrypt woła więc eksportowane `Get-StepLineProblems -Lines @(<linia>) -Steps @(<krok>)`; pusty powód przy `NOT-APPLICABLE` i `COULD-NOT-RUN` skrypt rozpoznaje sam przed tym wywołaniem (to `fail no-reason`, nie `bad-step-line`), bo `Get-StepLineProblems` czyta tryb z modułu. Lista powodów i para „powód → wynik” zostają tylko w module; moduł bez zmian.
- Linia kroku jest przypisana do kroku po drugim polu (`^STEP ([^ ]+)`); linia `STEP`, której nie da się przypisać do żadnego kroku, nie wpływa na pozycje.
- Do planu wchodzi pozycja `live-only` albo `gap` (zdanie ticketu; `gap` ma dziś 0 pozycji). Pozycja `covered` z `run` jest oceniana, gdy jej wywołanie jest w planie dzięki takiej pozycji.
- `-ShowPlan` na prawdziwej mapie: `PLAN invocations=32 run=31 skip=1 bad=0`; to samo co liczby planu.
- Argument z `run`, który ma białe znaki albo cudzysłów, albo jest listą (`a,b`), albo zmienną, to `bad-run` (bezpieczny kierunek; prawdziwa mapa ma 0 takich).

**Zdanie dla Winstona (Open handoffu):** plan dodaje dwa wyniki pozycji poza AD-22: `bad-step-line` i `bad-run` (oba `fail`, bez ponowienia), obok `no-step-line` i `no-reason`.

**Weryfikacja (ALDER, B760 Pro RS/D4, Windows 11 Home; kod na commicie `20e79ef87fe1c0ddcfd516ee48a76a597395bb14`, DW na `c0adce06eee862ba4f28854187f699bac1588318`; live checks off):**

| Polecenie | Kod | Wynik |
|-----------|-----|-------|
| `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` | 0 | `SELFTEST PASS: 51 cases`, 0 `CASE FAIL`, 6 s; log `%TEMP%\mediastation-briefs\6.6-dev-livesst-7.log` |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest` | 0 | `SELFTEST PASS: 51 cases`, 6 s; log `...\6.6-dev-livesst-51.log` |
| `tools/live-run.ps1 -SelfTest -BreakRule no-reason` / `worst-of-list` / `not-selected` | 1, 1, 1 | `CASE FAIL no-reason`; `CASE FAIL worst-of-list` (+2); `CASE FAIL not-selected-in-run` (+2) |
| `pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan` | 0 | `PLAN invocations=32 run=31 skip=1 bad=0`; `PLAN RUN tools/check-netflix-preflight.ps1 -NonInteractive` |
| `pwsh -NoProfile -File tools/run-all-check-selftests.ps1 -List` | 0 | lista zawiera `live-run` |
| `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` | 0 | 0 `CASE FAIL`, `selftest-runner-named-live-run` i `-no-switch` `PASS`; log `...\6.6-dev-checks-module-final-pwsh.log` |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` | 0 | to samo; log `...\6.6-dev-checks-module-final-powershell.log` |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` | 0 | 6439 passed, 0 failed (przed łatkami review, na `734b2baa` z plikami planu; log `%TEMP%\mediastation-briefs\6.6-dev-test-1.log`, 0 czerwonych testów); to samo w kroku `dotnet-test` bramki na końcowym kodzie |
| `tools/run-gates.ps1 -Ref 6.6` (w tle, limit 60 min, ok. 21 min) | 0 | `GATE PASS`, log `%TEMP%\mediastation-briefs\6.6-dev-gate.log`; `DOTNET passed=6439 failed=0 skipped=0 desktopExcluded=110`, `RUNNER dotnet passed=3812`, `vitest passed=2476`, `vitest-edge passed=112`, `node passed=131`, `selftest passed=5322 failed=0`, `check passed=1562 failed=0 skipped=16`, `MAP covered=33 live-only=252 gap=0`; krok `selftests` ma `live-run-5.1.out.txt` i `live-run-7.out.txt` (`%TEMP%\mediastation-briefs\6.6-gate\selftests\`) |

Czerwone testy: brak. Wszystkie pozycje `Live (not-applicable: live checks off)`: not-applicable, powód „live checks off” (prawdziwy bieg `tools/live-run.ps1` i prawdziwy `check-netflix-preflight.ps1 -NonInteractive` pod skryptem).

## Plan Change Log

## Review Triage Log

### 2026-12-13 — Review pass
- verdicts: 36 findings — high 0, medium 3, low 16, false 17, maybe-false 0
- findings:
  - Blind Hunter:
    - `[low]` `[reject]` znany czerwony `check-netflix-dpad#15` zostaje w mapie, a wpis DW jest otwarty — mapy nie zmienia ten wpis (Never: `tools/coverage-map.json`); naprawa i właściciel są w `DW-NEW-6.6-1`, a bramka ma ten sam warunek (przed `live_run = true`)
    - `[false]` `[reject]` lista przełączników w `DW-NEW-6.6-1` jest przypuszczeniem — treść jest wprost ze zdania ticketu (AD-22, „Krok trybu, który nie biegnie”) i wpis nazywa ją ryzykiem tego samego typu, nie listą błędów
    - `[medium]` `[patch]` brak self-testu na prawdziwej mapie (bad=0 trzymało się tylko ręcznego `-ShowPlan`) — dopisany przypadek `plan-real-map-has-no-bad-run-and-no-unplanned-item` (0 `bad-run`, każda pozycja `live-only`/`gap` w planie, `desktop:*` poza planem); wspólna przyczyna z wierszem Verification Gap 1 i wierszem Intent Alignment 1
    - `[low]` `[reject]` `Get-LiveRunDefaultInvoker` nie usuwa `__COMPAT_LAYER` — to szew używany dziś tylko z fałszywymi checkami; zmienna dotyczy Edge w żywym biegu (live checks off), a obejście jest do czasu DW-476; pierwszy żywy bieg buduje wpis 17 (zdanie w Open)
    - `[low]` `[reject]` zmiana procesu (`bad-run`, `bad-step-line`) nie ma wpisu poza kodem — trafia do Open handoffu i do Implementation Notes (Epic Lead przekazuje Winstonowi); schemat mapy jest poza zakresem (Never)
    - `[false]` `[reject]` `-List` miesza linie `FAIL` z nazwami — to jest wymóg ticketu („kod 1 także z -List”); jedyny konsument `-List` to ten runner i jego przypadki
    - `[low]` `[patch]` wyszukiwanie wywołania w `Get-LiveRunItemResults` było bez rozróżniania wielkości liter (`@{}`), a plan jest porządkowy — słownik porządkowy, przypadek `item-results-keep-the-case-of-the-run-text`; wspólna przyczyna z Edge Case 1
    - `[false]` `[reject]` ciche braki wyników (`covered` poza planem, krok bez `#`) — to wiersz „covered poza planem” I/O Matrix (brak wyniku; raport to wpis 8); id mapy zawsze ma `#` (test mapy)
    - `[low]` `[patch]` SHA i liczba przypadków w wpisach DW — SHA wskazuje wcześniejszy commit, ale po łatkach kod się zmienił, więc przy Finalize wpisy dostają SHA ostatniego commitu kodu i liczbę przypadków `SELFTEST PASS` (51); wspólna przyczyna z Edge Case 9
    - `[false]` `[reject]` duplikat faz `e2e` bez limitu kosztu — decyzja (auto) jest w tickecie („duplikat jest przyjęty na pierwsze biegi, czas zmierzy pierwszy bieg”)
    - `[false]` `[reject]` komunikat kodu 2 i przypadek na jego treść — komunikat i kod 2 są w I/O Matrix („linia o tym, że żywy bieg buduje wpis 17; kod 2”)
    - `[false]` `[reject]` koszt bramki niezmierzony — self-test trwa 6 s w 5.1 i w pwsh 7 (limit kroku `selftests` 25 min na wszystkie), czas jest w planie
    - `[false]` `[reject]` pisownia ASCII nagłówków AD-22 w komentarzach — kod i komentarze są ASCII z reguły ticketu
    - `[low]` `[reject]` brak przypadków wejścia (ścieżka z `\`, kodowanie wyjścia dziecka) — ścieżka z `\` jest `bad-run` (bezpieczny kierunek), a wyjście checków jest ASCII; poprawka to nowe gałęzie bez znanego przypadku
  - Edge Case Hunter:
    - `[low]` `[patch]` wyszukiwanie wywołania bez rozróżniania wielkości liter — jak wiersz Blind Hunter 7 (słownik porządkowy)
    - `[low]` `[patch]` pusty element `add` albo wiersz bez `add` dopisałby pusty argument — pusty element jest pominięty, przypadek `extra-argument-empty-add-is-skipped`
    - `[low]` `[reject]` wyjątek szwu przerwie cały bieg — domyślny szew woła proces z `ErrorActionPreference = Continue` i nie rzuca przy braku pliku; obsługa błędów biegu to wpis 17 (limit czasu, robota biegu)
    - `[low]` `[patch]` mapa bez `items` albo z inną wersją schematu daje pusty plan i kod 0 — `Read-LiveRunMap` rzuca, przypadek `map-and-config-of-another-schema-are-refused`
    - `[low]` `[reject]` pozycja `covered` z `needsPerson` poza planem dostaje wynik — wiersz I/O Matrix: pozycja `needsPerson` zawsze `not-applicable needs-person`; mapa nie ma takiej pozycji
    - `[false]` `[reject]` uwagi „gap” a Implementation Notes — kod jest zgodny z opisem ticketu (`live-only` albo `gap`); notatka w planie była nieścisła, poprawka to edycja planu (Implementation Notes poprawione przy Finalize bez zmiany kodu)
    - `[low]` `[reject]` linia `STEP  3 PASS` (dwie spacje) znika i daje `no-step-line` — `Write-StepResult` modułu nie wydrukuje takiej linii (rzuca), więc to błąd checku, który Lead i tak zobaczy jako `could-not-run`; poprawka to nowa gałąź dla niezgłoszonego przypadku
    - `[false]` `[reject]` brak linii w jednym wywołaniu ukryty przez `PASS` w innym przy `covered` bez `run` — to wiersz „covered bez run” I/O Matrix („wynik najgorszy z linii tych wywołań”)
    - `[low]` `[patch]` „46 przypadków” a skrypt drukuje inną liczbę — liczba w wpisach DW i w notatkach poprawiana przy Finalize na wydrukowaną (wspólna przyczyna z Blind Hunter 9)
    - `[low]` `[reject]` pozycja `needsPerson` poza planem — to samo co wiersz Edge Case 5
    - `[false]` `[reject]` `check-netflix-dpad#15` w prawdziwej mapie — zapisane w `DW-NEW-6.6-1` i w `deferred` planu
  - Verification Gap:
    - `[medium]` `[patch]` prawdziwa mapa nie biegnie przez parser i plan w żadnym teście — jak wiersz Blind Hunter 3 (przypadek na prawdziwej mapie)
    - `[low]` `[patch]` odrzucenie innej wersji schematu configu nie ma przypadku — przypadek `map-and-config-of-another-schema-are-refused` (config schemaVersion 2 rzuca)
    - `[false]` `[reject]` uwaga: `#15` pinuje reguła, nie wiersz prawdziwej mapy — śledzone w `DW-NEW-6.6-1`
    - `[low]` `[reject]` uwaga: przypadek `selftest-runner-named-live-run` zależy od liczby checków fiksutry — taki sam wzorzec mają istniejące przypadki `selftest-runner-*`
  - Intent Alignment Auditor:
    - `[medium]` `[patch]` oczekiwanie ticketu żyje przy prawdziwej mapie, a przypadki ćwiczą tylko fałszywe — jak wiersz Blind Hunter 3
    - `[false]` `[reject]` „bez ponowienia” trzyma się z konstrukcji (skrypt nie ma kodu ponowienia) — AD-21/AD-22 mówią właśnie, że skrypt nie ponawia; przypadek liczy wywołania (licznik 1)
    - `[false]` `[reject]` wynik `sound` pochodzi z reguły `needsPerson` mapy, a nie z linii — wiersz I/O Matrix („kod wyjścia”): pozycja `needsPerson` zawsze `not-applicable needs-person`; fałszywy preflight drukuje też linię
    - `[false]` `[reject]` wynik z linii (nie z tabeli powód → wynik w skrypcie) — plan: „Skrypt nie ma własnej kopii listy”, a para jest sprawdzana przez moduł (`Get-StepLineProblems`)
    - `[false]` `[reject]` reguły ujemne przez `-BreakRule` w funkcjach produkcyjnych — wymóg planu (AC 3 i zadanie `-SelfTest`)
    - `[false]` `[reject]` wykrycie `live-run` przez bramkę sprawdzane na fiksturach — AC 1 woła `-List` na prawdziwym `tools/` (przypadek `selftest-runner-real-tools`, `live-run` w `$mustList`) i `PASS live-run` w obu edycjach (bramka)
    - `[false]` `[reject]` dodatki poza tekstem ticketu (`bad-run`, `bad-step-line`, parser stałych, `desktop:*`) — decyzja Ticket Leada 2026-12-13 (auto) i plan; trafiają do Open handoffu

## Design Notes

**Decyzje (auto), 2026-12-13, plan 6.6:**
- **Plik funkcji:** `tools/live-run/plan.ps1` (podfolder jak `check-netflix-dpad/`), bo wpisy 7, 8, 11, 15-17 dopisują do skryptu i nazywają „plik funkcji”. Reguły czyta tylko on; self-test woła te same funkcje.
- **Pozycje `desktop:*`** nie wchodzą do planu tego wpisu (źródła L5 z TRX i `CASE` to wpis 15); `-ShowPlan` ich nie liczy.
- **`covered` bez `run`** (wszystkie 33 dziś): wynik z planowanych wywołań tego samego checku (`run` zaczyna się od `tools/<check>.ps1`), najgorszy z nich; linie `not-selected` pominięte (pozycja nie ma `run`, który mógłby być błędny). AD-22, „Żywy bieg”: „skrypt ocenia każdy krok, który check wykonał, bez względu na status”. `covered` z `run`: jak `live-only`. Pozycja bez żadnego wywołania w planie nie ma wyniku.
- **`needsPerson`:** pozycja zawsze `not-applicable needs-person` (AD-22, „Żywy bieg”), także gdy jej wywołanie biegnie z powodu innych pozycji.
- **Nowe powody skryptu** (wynik pozycji, nie powód linii `STEP`, więc nie w `$script:StepReasons`): `bad-step-line` (linia, którą `Get-StepFieldProblems` odrzuca z innego powodu niż brak powodu, albo druga linia kroku w jednym wywołaniu) i `bad-run` (tekst `run`, którego parser nie rozkłada). Oba `fail`, bez ponowienia, kierunek bezpieczny jak `no-reason`. AD-22 zna tylko `no-step-line` i `no-reason`: zdanie dla Winstona w handoffie (Open).
- **Dodatkowe argumenty:** klucz to ścieżka skryptu (pierwszy element `run`), wartości dopisane na końcu, gdy ich nie ma. Plik `tools/live-run.config.json` (seed AD-21); wpis 11 doda sekcje maszyn.
- **DW-432:** pięć checków browserhosta i `check-browserhost-e2e` to osobne wywołania (reguła AD-22); bez kodu specjalnego.
- **DW-437 zamknięty:** problem (czekanie na `Read-Host`, kod 1) rozwiązuje wiersz configu i czytanie tylko linii.

**Kształt wyniku pozycji** (wpis 8 zapisze go do `report.json`):

```powershell
[pscustomobject]@{ Id = 'check-netflix-dpad#15'; MapStatus = 'live-only'; Result = 'fail'; Reason = 'not-selected'
                   Evidence = 'tools/check-netflix-dpad.ps1: STEP 15 NOT-APPLICABLE not-selected' }
```

**Fałszywy check** (wzór; dev może zmienić):

```powershell
param([switch]$EpisodePrompts, [int]$IntroEpisodeId = 0, [switch]$NonInteractive)
Add-Content -LiteralPath $env:LIVE_RUN_FAKE_COUNT -Value ("check-fake-dpad " + (@($PSBoundParameters.Keys) -join ' '))
if ($EpisodePrompts) { 'STEP 15 PASS' } else { 'STEP 15 NOT-APPLICABLE not-selected' }
'STEP 3 PASS'; exit 1
```

Zmienną środowiskową licznika ustawia self-test dla swoich dzieci (szew `Invoker` przekazuje środowisko procesu).

**Dwa poziomy przypadków i czas:** przypadki reguł (linie, lista, `not-selected`, `covered`, powody) wołają `Get-LiveRunItemResults` na wyjściu w pamięci (tablica „tekst wywołania → linie”), bez procesu. Kilka przypadków końcowych uruchamia fałszywe checki jako dzieci (licznik „raz”, `needsPerson` nie biegnie, dodatkowe argumenty, kod wyjścia 1, `-ShowPlan`, bez przełączników). Dziecko z `-BreakRule` uruchamia tylko przypadki reguł. Cel: self-test poniżej 120 s w jednej edycji, bo krok `selftests` bramki ma limit 25 min na wszystkie self-testy.

**PowerShell 5.1:** `ConvertFrom-Json` daje `Object[]` dla listy `run`, a `string` dla tekstu: normalizuj przez `@($item.run)`. Wyjście dziecka w 5.1: czytaj linie, przytnij `\r`.

## Verification

Maszyna: ALDER. Każde polecenie raz; pełne wyjście każdego pełnego biegu testów do `%TEMP%\mediastation-briefs\6.6-plan-test-<k>.log` (k liczy biegi; ścieżka i nazwa każdego czerwonego testu do `## Implementation Notes`). Każde polecenie w planie z kodem wyjścia i SHA, na którym biegło.

**Commands:**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest` i to samo w `pwsh` -- expected: kod 0, `SELFTEST PASS`, przypadki `break-rule-*-is-red` `PASS`.
- `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest -BreakRule no-reason` (i `worst-of-list`, `not-selected`) -- expected: kod 1 każdy.
- `pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan` -- expected: kod 0, `PLAN invocations=32 run=31 skip=1 bad=0`, preflight z `-NonInteractive`.
- `pwsh -NoProfile -File tools/run-all-check-selftests.ps1 -List` -- expected: kod 0, zawiera `live-run`.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` -- expected: kod 0, 0 `CASE FAIL`, nowe przypadki `selftest-runner-named-live-run*` `PASS`.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- expected: 0 failed.
- `tools/run-gates.ps1` (w tle, limit co najmniej 45 min, czekaj na `GATE PASS`/`GATE FAIL`) -- expected: `GATE PASS`, `MAP covered=33 live-only=252 gap=0`, krok `selftests` z `live-run` w obu edycjach.
- `git diff --stat` po każdej edycji pliku CRLF -- expected: tylko własne linie (AGENTS.md, „Known pitfalls”).

**Live (not-applicable: live checks off):**
- Prawdziwy bieg `tools/live-run.ps1` na prawdziwych checkach (plan 31 wywołań) -- not-applicable, reason „live checks off”; skrypt bez przełączników w tym wpisie i tak kończy się kodem 2.
- Prawdziwy `tools/check-netflix-preflight.ps1 -NonInteractive` pod skryptem (DW-437) -- not-applicable, reason „live checks off”.

## Auto Run Result

Dev (bmad-build-auto, trasa `full`), 2026-12-13, ALDER (B760 Pro RS/D4, Windows 11 Home), baza `3c34d3a88e0bb1812c666d50d98b2a3670bce520`. Status `built`. Live checks off, verification stage off.

**Zmiana:** nowy `tools/live-run.ps1` (`-SelfTest`, `-ShowPlan`, `-BreakRule`; bez przełączników kod 2) i `tools/live-run/plan.ps1` (czyste reguły AD-22: plan wywołań w kolejności mapy, każde `run` raz, ocena pozycji tylko z linii `STEP` wywołań jej `run`, najgorszy z listy, `no-step-line`, `no-reason`, `not-selected`, `needsPerson`, `bad-step-line`, `bad-run`). `tools/live-run.config.json` dopisuje `-NonInteractive` do `check-netflix-preflight` (DW-437). Runner self-testów bierze `live-run.ps1` po nazwie, a plik bez `[switch]$SelfTest` jest czerwony także z `-List`.

**Pliki:**
- `tools/live-run.ps1`, `tools/live-run/plan.ps1`, `tools/live-run.config.json` -- nowe.
- `tools/run-all-check-selftests.ps1` -- nazwana pozycja `live-run`, `Get-SelfTestProblems`.
- `tools/check-checks-module.ps1` -- przypadki `selftest-runner-named-live-run*`, `live-run` w `$mustList`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- Update w DW-432 (`open`), DW-436, DW-437, DW-441, DW-449 (`closed`), nowy `DW-NEW-6.6-1`.
- Commity: `734b2baa` (kod), `22e82d1a` (DW, plan), `b6164084` (`gap` w planie), `20e79ef8` (łatki review), `c0adce06` (DW cytują ostatni commit kodu).

**Review (4 soczewki, 36 znalezisk: high 0, medium 3, low 16, false 17):** łatki zastosowane: 5 wpisów po zgrupowaniu, medium 1 i low 4 (prawdziwa mapa w self-teście; słownik porządkowy wywołań; pusty element `add`; schemat mapy i configu; SHA i liczba przypadków w DW). Odroczone: 0 nowych (`DW-NEW-6.6-1` jest z planu: medium, `deferred` planu). Odrzucone: 20 `false` i `low` z powodem w `## Review Triage Log` (m.in. `__COMPAT_LAYER` w szwie: żywy bieg buduje wpis 17; komunikat kodu 2 i `-List` z linią `FAIL`: wymóg ticketu).

**Rekomendacja review niezależnego:** `followup_review_recommended: false` (pierwszy przebieg: 0 łatek `high`, 1 wpis `medium` załatany).

**Ryzyka:** (1) pierwszy żywy bieg da `fail not-selected` pozycji `check-netflix-dpad#15` (DW-NEW-6.6-1; naprawa w mapie). (2) Szew domyślny nie usuwa `__COMPAT_LAYER` (DW-476); wpis 17 ma to uwzględnić. (3) `bad-step-line` i `bad-run` są poza AD-22: Epic Lead przekazuje Winstonowi. (4) Gałąź worktree ma nazwę `worktree/molten-lotus`, nie `ticket/6.6-...` (zmiana nazwy to sprawa Epic Leada).
