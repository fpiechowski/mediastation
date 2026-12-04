---
title: 'Write-CaseResult: jedna linia CASE w self-testach i czystych checkach'
type: feature
ticket: 4
created: '2026-12-04'
status: built
baseline_revision: '072fc448eb4e2fb0c6b0e46e3348924334c64ef0'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred:
  - summary: >-
      Nic nie sprawdza, ze linie CASE SKIP zgadzaja sie z NODESKTOP excluded=<n> i z gałęziami bez Edge i bez pwsh (DW-NEW-3.4-1).
    evidence: |-
      Bramka czyta tylko ostatnia linie NODESKTOP; usuniecie petli CASE SKIP nie zmienia zadnego wyniku. Przed zmiana tez nic tego nie liczylo.
    location: >-
      tools/check-checks-module.ps1, tools/check-run-entries.ps1
    severity: medium
---

<intent-contract>

## Intent

**Problem:** Self-testy i czyste checki wypisują przypadki w różnych formatach (`PASS <nazwa>`, `FAIL <nazwa>: <szczegół>`, `SKIP <nazwa>: <powód>`, w `check-run-entries` kolumny `PASS <wariant> <nazwa> got=[..] expect=[..]`, w `check-log-append` brak linii przypadku). AD-20 („Self-testy”) i AD-22 („Inwentarz bramki”) wymagają jednej linii `CASE PASS|FAIL|SKIP <przypadek>` z jednej funkcji modułu, bo z niej 3.5 zbuduje `cases.jsonl`.

**Approach:** Moduł dostaje `Write-CaseResult` (jedno miejsce formatu linii `CASE`, z walidacją pól i opcjonalnym `-Ledger`). 7 czystych checków z tabeli bramki wypisuje każdy przypadek tylko przez nią: lokalne funkcje `Report` zostają (ta sama sygnatura), ale ich ciało woła `Write-CaseResult`; bezpośrednie linie `PASS`/`FAIL`/`SKIP` też przechodzą na nią. Wspólnej funkcji pomocniczej self-testów w module nie ma (sprawdzone), więc nie ma czego zmieniać poza checkami.

## Boundaries & Constraints

**Always:**
- Kod, komentarze i wyjście po angielsku, ASD-STE100, tylko ASCII. Każdy zmieniony skrypt działa w Windows PowerShell 5.1 i w pwsh 7.
- Linia przypadku: `CASE PASS <przypadek>`, `CASE FAIL <przypadek>` albo `CASE SKIP <przypadek>: <powód>`, jedna spacja między polami. `SKIP` zawsze z powodem; `PASS` i `FAIL` bez powodu. Szczegół porażki (`-Detail`, tylko przy `FAIL`) idzie w liniach pod linią `CASE`, każda z wcięciem 4 spacji, nigdy w linii `CASE`.
- Pole niepoprawne daje wyjątek (`throw "Write-CaseResult: ..."`) i żadnej linii: pusta nazwa, nazwa z białym znakiem na początku albo końcu, nazwa z CR albo LF; wynik spoza `PASS|FAIL|SKIP` (wielkość liter ma znaczenie); `SKIP` bez powodu albo z powodem pustym po `Trim`; powód przy `PASS`/`FAIL`; powód z `:`, CR, LF albo białym znakiem na początku lub końcu; `-Detail` przy `PASS`/`SKIP`; drugi zapis tej samej nazwy z tym samym `-Ledger` (porównanie porządkowe).
- Zmienia się tylko format linii: każdy przypadek sprawdza to samo i ma ten sam wynik co przed zmianą. Kody wyjścia, linie `edition:`, `info:`, `KNOWN RED`, `NODESKTOP excluded=<n>`, `FAILED: <n> ...` i linie końcowe `All ... passed.` zostają.
- Każdy z 7 checków: w biegu każdy przypadek ma dokładnie jedną linię `CASE` (każdy check przekazuje własny `-Ledger`), a wyjście nie ma linii zaczynającej się od `PASS `, `FAIL `, `SKIP ` ani `ok `. Liczba linii `CASE` w każdej edycji równa się kolumnie „po” tabeli w Design Notes: liczba linii przypadków przed zmianą, plus 7 nowych przypadków `write-case-result-*` w `check-checks-module` i jedna linia `log-append`.
- Nazwy przypadków zostają; wyjątki tylko według Design Notes (`check-run-entries`: `<wariant>/<nazwa>`; `check-log-append`: jeden przypadek `log-append`; linie przerwania biegu: `parse`, `extract`, `list`, `setup`).
- `tools/run-all-check-selftests.ps1` zostaje jedynym wejściem self-testów; czyta tylko kody wyjścia, więc działa z linią `CASE` i ze starymi formatami (okres przejściowy, 3.7–3.19).
- Nowy wpis w `deferred-work.md` nie dostaje numeru: nagłówek i każde cytowanie to `DW-NEW-3.4-<k>` (k od 1).

**Never:**
- Bez zmiany self-testów żywych checków (`check-release-package`, `check-netflix-*`, `check-browserhost-*` i reszta z `-SelfTest`): ich format zmieniają 3.7–3.19.
- Bez nowego kroku bramki, bez zmiany tabeli kroków, `Invoke-GateStep`, raportu ani self-testu `tools/run-gates.ps1` (wolno tylko zdanie nagłówka o liniach `-NoDesktop`); bez inwentarza i `cases.jsonl` (3.5), bez liczenia pominięć (3.6), bez podziału listy `$desktopCases` (3.21).
- Bez zmian w `tools/coverage-map.json`, `tools/test-coverage-map.ps1`, `.github/workflows/*.yml`, `_bmad/custom/*`, `AGENTS.md`, architekturze. DW-425 (kodowanie mapy, właściciel 3.5) zostaje otwarte.
- Bez zmiany programu C# `tools/MediaStation.LogAppendCheck` (linie `OK:` zostają).
- Bez żywego checku, aplikacji i Edge z oknem: live checks off.

## I/O & Edge-Case Matrix

Nowe przypadki `tools/check-checks-module.ps1` (biegną zawsze, także z `-NoDesktop`; wyjście przez `Get-HostText` z `6>&1`). „Rzuca” = wyjątek z prefiksem `Write-CaseResult:` i zero linii wyjścia.

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `write-case-result-forms` | `PASS` `a-case`; `FAIL` `a-case` bez `-Detail`; `FAIL` `a-case` z `-Detail "one`ntwo"`; `SKIP` `a-case` z `-NoDesktop`; `SKIP` z `deferred DW-409`; `PASS` `sha256: a case with spaces` | dokładnie: `CASE PASS a-case`; `CASE FAIL a-case`; `CASE FAIL a-case`, `    one`, `    two`; `CASE SKIP a-case: -NoDesktop`; `CASE SKIP a-case: deferred DW-409`; `CASE PASS sha256: a case with spaces` | Brak |
| `write-case-result-skip-needs-reason` | `SKIP` bez `-Reason`; z `''`; z `'  '` | każde rzuca | Przypadek pada, gdy coś wypisze |
| `write-case-result-bad-reason` | `PASS` z `limit`; `FAIL` z `x`; `SKIP` z `a: b`; z `"x`n"`; z `' x'` | każde rzuca | jw. |
| `write-case-result-bad-name` | `''`; `' x'`; `'x '`; `"a`nb"`; `"x`r"` | każde rzuca | jw. |
| `write-case-result-bad-result` | `pass`; `OK`; `SKIPPED` | każde rzuca | jw. |
| `write-case-result-detail` | `PASS` z `-Detail 'x'`; `SKIP` z `-NoDesktop` i `-Detail 'x'` | każde rzuca | jw. |
| `write-case-result-ledger` | jeden `HashSet[string]`: `a`, `b`, `A`, potem znów `a` | trzy linie `CASE PASS a`, `CASE PASS b`, `CASE PASS A`; czwarte wywołanie rzuca i nic nie wypisuje | jw. |

</intent-contract>

## Code Map

- `tools/MediaStation.Checks.psm1` -- sekcja linii `STEP` (1576–1637: `$script:StepResults`, `Get-StepFieldProblems`, `Write-StepResult` z `ValidateSet` plus `-cnotcontains`, `-Ledger`, kotwice `\z`) to wzór. Nowa sekcja `CASE` stoi po niej, przed `Read-CheckLog`; `Write-CaseResult` dopisać do `Export-ModuleMember` (1671). Moduł nie ma `exit`.
- `tools/check-checks-module.ps1` -- `$moved` (142): dopisać `Write-CaseResult` (przypadek `import`, 686–689, porównuje eksporty z `$moved`). `Report` (157–161) jest używany od linii 172, a moduł importuje się dopiero w 686: na górze (po 142) dodać `Import-Module $modulePath -Function Write-CaseResult -DisableNameChecking`. Linia 170: `SKIP {0}: -NoDesktop` → `Write-CaseResult -Result SKIP -Reason '-NoDesktop'` z `-Ledger`. Linie 1401–1402 (`SKIP fetch-interceptor-live: msedge.exe not found` / `port 9228 is busy`, jedna linia na 7 przypadków) → po jednej linii `CASE SKIP <przypadek>: <powód>` dla każdego z 7 przypadków `fetch-interceptor-*` z `$desktopCases` (biegnie tylko bez `-NoDesktop`). `Get-HostText` (164) i wzór przypadków `write-step-result-*` (szukać po nazwie) do kopiowania. Przypadek `nodesktop-cases-named` (175) szuka `-Name '<nazwa>'` w wywołaniach `Report`, więc `Report` zostaje z parametrem `-Name`. `.DESCRIPTION`: „Prints PASS/FAIL per case” (6), linie `SKIP` (84, 122, 128) i nowy punkt o przypadkach `write-case-result-*`. Fikstury z tekstem `PASS case` (574–584, `selftest-runner-*`) to treść fałszywych checków: bez zmian.
- `tools/check-run-entries.ps1` -- `Report` (99–102) z `-Variant -Name -Got -Expect`: przypadek `<wariant>/<nazwa>`, przy `FAIL` szczegół `got=[..] expect=[..]`; bezpośrednie linie 176–177 (`single-source`), 191–192 (`through-other-starts-callers`), 197 (`last-screen-targets`, tylko `FAIL`); linia 766 (`SKIP entry  pwsh is not installed...`) → `CASE SKIP entry/osk-entry-pwsh-<n>: pwsh is not installed` dla każdego z 4 `$entryCases`. Tryb `-Baseline` (782–795) woła `Report` z wariantem = rewizja: nazwy zostają różne. Moduł już importowany (62).
- `tools/check-dpad-verdict.ps1` -- import modułu (57); linie przerwania 64 (`parse`), 68 (`extract`), 175 (`list`); `Report` (178–182).
- `tools/check-watch-keys-prompt.ps1`, `tools/check-dpad-title-steps.ps1` -- nie importują modułu (definiują własne zaślepki `Note`, `Add-Jsonl`, ...; `tools/check-self-test-stubs.psd1`). Dodać import tylko tej funkcji: `Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Function Write-CaseResult -DisableNameChecking`, po `$ErrorActionPreference` (106 / 72). `Report` (114–119 / 76–82); `check-dpad-title-steps` linia 101 (`setup`) musi stać po imporcie.
- `tools/check-dpad-login-step.ps1` -- import (52), `Report` (56–62).
- `tools/check-log-append.ps1` -- 12 linii: `dotnet build`, `dotnet run` programu `tools/MediaStation.LogAppendCheck` (C#, linie `OK:`/`FAIL:` po polsku, bez nazw przypadków). Jeden przypadek `log-append` z kodu wyjścia.
- `tools/run-all-check-selftests.ps1` -- czyta tylko kody wyjścia (`Invoke-TimedChild`, `Write-RunVerdict`); tylko zdanie w `.DESCRIPTION`.
- `tools/run-gates.ps1:48-49` -- nagłówek kroku 8 opisuje linie `SKIP <case>: -NoDesktop`; bramka czyta tylko kod wyjścia i `NODESKTOP excluded=<n>` (`Get-NoDesktopCount`, 250), więc zmienia się tylko to zdanie. `RunGatesScriptTests` nie czyta tego zdania.
- `tools/coverage-map.schema.md:42-43` -- runnery `selftest` i `check` opisują nazwę „po `PASS `”.
- Żaden test xUnit nie czyta wyjścia tych 7 checków (`git grep` w `tests/`); bramka uruchamia je w kroku `<check> [5.1|7]`.

## Tasks & Acceptance

**Execution:**
- [ ] `tools/MediaStation.Checks.psm1` -- sekcja `CASE` (komentarz: format, AD-20 „Self-testy”, jedno miejsce formatu); `Write-CaseResult -Name -Result -Reason -Detail -Ledger` według Boundaries i Design Notes; prywatna walidacja pól; eksport -- AD-20, verify (1).
- [ ] `tools/check-checks-module.ps1` -- `$moved`; import funkcji na górze; `Report` przez `Write-CaseResult` (z `$caseLedger`); linie `SKIP` (170, 1401–1402); 7 przypadków macierzy; nagłówek -- verify (1), (2).
- [ ] `tools/check-run-entries.ps1`, `tools/check-dpad-verdict.ps1`, `tools/check-watch-keys-prompt.ps1`, `tools/check-dpad-title-steps.ps1`, `tools/check-dpad-login-step.ps1` -- `Report` i bezpośrednie linie przypadków przez `Write-CaseResult` z jednym `$caseLedger` na skrypt; import, gdzie go nie ma; zdanie w nagłówku (`.DESCRIPTION`) o linii `CASE` -- verify (2).
- [ ] `tools/check-log-append.ps1` -- import funkcji; przypadek `log-append` według Design Notes; kod wyjścia bez zmian -- verify (2).
- [ ] `tools/run-all-check-selftests.ps1` -- zdanie w `.DESCRIPTION`: runner czyta tylko kody wyjścia, więc linia `CASE` i stare formaty działają tak samo (okres przejściowy do 3.7–3.19) -- verify (3).
- [ ] `tools/run-gates.ps1` -- tylko zdanie nagłówka (48–49): `CASE SKIP <case>: -NoDesktop` -- spójność opisu.
- [ ] `tools/coverage-map.schema.md` -- `selftest` i `check`: nazwa z linii `CASE <wynik> <przypadek>` (`Write-CaseResult`); dla self-testów żywych checków do ich ticketu (3.7–3.19) nazwa po `PASS ` -- spójność schematu z formatem.

**Acceptance Criteria:**
- Given gałąź z tą zmianą, when `check-checks-module.ps1 -NoDesktop` biegnie w 5.1 i w pwsh, then każdy bieg ma exit 0, `All module cases passed.`, linie `CASE PASS write-case-result-*` (7) i `CASE PASS import`, 15 linii `CASE SKIP <przypadek>: -NoDesktop`, ostatnią przed werdyktem linię `NODESKTOP excluded=15` i żadnej linii zaczynającej się od `PASS `, `FAIL ` ani `SKIP `.
- Given gałąź z tą zmianą, when każdy z 7 czystych checków biegnie (jak w bramce) w 5.1 i w pwsh, then każdy bieg ma exit 0, liczbę linii `CASE ` z tabeli „po” w Design Notes, żadnej powtórzonej nazwy przypadku i żadnej linii zaczynającej się od `PASS `, `FAIL `, `SKIP ` ani `ok `.
- Given gałąź z tą zmianą, when `tools/run-all-check-selftests.ps1` biegnie w 5.1 i w pwsh, then każdy bieg ma exit 0 i linię `SELFTESTS PASS`.
- Given gałąź z tą zmianą, when `dotnet test MediaStation.slnx --filter "Category!=Desktop"` i pełna bramka biegną, then oba mają exit 0 (0 failed, 0 skipped; `CHECKS runs=14 failed=0 desktopExcluded=30`, ostatnia linia `GATE PASS`).

## Implementation Notes

Dev, ran on ALDER (B760 Pro RS/D4). Baza `072fc448` jest przodkiem HEAD. Commity kodu: `f37fb7bc6135c8b94379011a5b66597d4bc9396c` (funkcja i 7 checków), `9ae59169b7c2e8131f7492140cc99e12efedfd2f` (`run-check-selftests.ps1`), `2f6a16f013e5e0e5c8f92e131242c7e3717a42f8` (poprawki przeglądu).

Pliki: `tools/MediaStation.Checks.psm1` (sekcja `CASE`: `Get-CaseFieldProblems` prywatna, `Write-CaseResult` wyeksportowana), `tools/check-checks-module.ps1` (`$moved`, import samej funkcji, `$caseLedger`, `Report`, linie `SKIP`, 7 przypadków `write-case-result-*`, opis), `tools/check-run-entries.ps1`, `tools/check-dpad-verdict.ps1`, `tools/check-watch-keys-prompt.ps1`, `tools/check-dpad-title-steps.ps1`, `tools/check-dpad-login-step.ps1`, `tools/check-log-append.ps1`, `tools/run-all-check-selftests.ps1` i `tools/run-gates.ps1` (tylko zdania opisu), `tools/coverage-map.schema.md` (wiersz `selftest`), `tools/run-check-selftests.ps1` (patrz niżej).

**Odstępstwa od planu (auto, 2026-12-04):**
- **`tools/run-check-selftests.ps1` zmieniony (poza listą planu).** Plan mówi, że tylko `run-all-check-selftests.ps1` czyta kody wyjścia. To prawda dla tego runnera, ale `check-netflix-dpad -SelfTest` i `check-osk-netflix -SelfTest` wołają `run-check-selftests.ps1`, a ten czyta linie `^PASS ` i `^FAIL ` pięciu czystych checków (`check-run-entries`, `check-dpad-verdict`, `check-watch-keys-prompt`, `check-dpad-title-steps`, `check-dpad-login-step`). Po zmianie formatu pierwszy bieg `run-all-check-selftests.ps1` dał 4 czerwone biegi (`check-netflix-dpad` i `check-osk-netflix` w obu edycjach: `exit 0 but no PASS case, so nothing was tested`), log `3.4-dev-selftests-51.log` z tego biegu został nadpisany biegiem po poprawce. Poprawka: `run-check-selftests.ps1` czyta `^(CASE )?PASS ` i `^(CASE )?FAIL `, a linie z wcięciem pod `FAIL` wypisuje pod nim. Samych `-SelfTest` żywych checków nie zmieniałem (Never zostaje). Ticket Lead może to odrzucić; wtedy AC 3 nie przejdzie.
- **`check-run-entries -Baseline`:** wariant to `<rewizja>/<skrypt>`, nie sama rewizja, bo ta sama rewizja uruchamia `Invoke-Cases` osiem razy z tymi samymi nazwami i `-Ledger` rzuciłby wyjątek. Tryb jest informacyjny i nie biegnie w bramce.
- **`Write-CaseResult` bez `ValidateSet`:** wynik sprawdza `-cnotcontains`. `ValidateSet` ignoruje wielkość liter i rzuca bez prefiksu `Write-CaseResult:`, a macierz wymaga prefiksu.
- **`check-log-append`** ma własny `-Ledger` (jedna linia, ale zgodnie z Boundaries).

**Zdarzenie przy weryfikacji:** pierwszy bieg `check-checks-module.ps1` w moim skrypcie pętli poszedł bez `-NoDesktop` w pwsh (błąd rozwinięcia tablicy argumentów w skrypcie, nie w checku). Bieg wykonał przypadki pulpitu (okno WinForms, zrzut ekranu, Edge `--headless=new` na porcie 9228); dwa z nich padły (`save-evidence-physical-pixels`: ekran 3840x2160, zrzut 1920x1080; `fetch-interceptor-live`: Edge nie wstał) i bieg dał exit 1. Nie jest to bieg na koncie Netflix. Został powtórzony z `-NoDesktop`. Wyniki z tego biegu bez `-NoDesktop` nie wchodzą do dowodu.

## Plan Change Log

## Review Triage Log

### 2026-12-04 — Review pass
- verdicts: 21 findings — high 0, medium 1, low 14, false 6, maybe-false 0
- findings:
  - `[low]` `[patch]` (Blind, Edge, Verification-gap) `run-check-selftests.ps1` gubi szczegół `FAIL`, gdy skrypt kończy się kodem 0 — szczegół jest teraz w liniach pod `CASE FAIL`, a gałąź `$code -ne 0` drukuje je tylko przy błędnym kodzie; poprawka: linie z wcięciem 4 spacji po linii `FAIL` są wypisywane zawsze (`2f6a16f`).
  - `[low]` `[patch]` (Blind, Edge) `-Detail` z samotnym `CR` nie jest dzielony na linie — poprawka: podział `\r\n|\r|\n` (`2f6a16f`).
  - `[low]` `[patch]` (Edge, Intent) `check-log-append` nie przekazuje `-Ledger`, a Boundaries każą — poprawka: własny `$caseLedger` (`2f6a16f`).
  - `[low]` `[reject]` (Blind, Verification-gap, Intent) `-Detail` złożony z samych spacji drukuje linię z samymi spacjami — brak realnego skutku (szczegół to tekst dla człowieka), poprawka dodałaby gałąź.
  - `[low]` `[reject]` (Blind) tabulator, NEL i U+2028 w nazwie albo powodzie nie są odrzucane — plan wymienia tylko CR, LF i biały znak na brzegach; nazwy w checkach są stałe i ASCII.
  - `[false]` `[reject]` (Blind) powtórzona nazwa w `check-run-entries` przerwie bieg — oba biegi (5.1, pwsh) dały 235 linii `CASE` i 235 unikalnych nazw (`3.4-dev-after-check-run-entries-*.log`).
  - `[false]` `[reject]` (Blind) mapa `coverage-map.json` zawiera nazwy przypadków `check-run-entries` — `git grep`: mapa ma wpisy `selftest:` tylko dla `check-release-package` (self-test żywego checku, bez zmian).
  - `[false]` `[reject]` (Edge) `-Ledger` z porównywaczem bez rozróżniania wielkości liter zepsuje porządkowość — domyślny porównywacz `HashSet[string]` jest porządkowy, a każdy check tworzy go jawnie z `StringComparer::Ordinal`.
  - `[false]` `[reject]` (Edge) `Import-Module -Function Write-CaseResult` uruchamia szczyt modułu i może zepsuć self-testy ze stubami — wszystkie trzy self-testy (`check-watch-keys-prompt`, `check-dpad-title-steps`, `check-dpad-login-step`) przeszły w obu edycjach, a `check-checks-module` pilnuje listy zaślepek.
  - `[false]` `[reject]` (Blind) `fetch-interceptor-body-file-is-an-optional-parameter` może być raportowany jako pominięty bez Edge — nie: to przypadek z `$desktopCases`, który przed zmianą też wchodził do gałęzi Edge; liczba 7 linii `CASE SKIP` odpowiada 7 nazwom `fetch-interceptor-*` na liście.
  - `[false]` `[reject]` (Edge) `catch` w `check-dpad-verdict` wywoła `Report` z tą samą nazwą po wyjątku z `Report` — wyjątek z `Write-CaseResult` kończy skrypt z czytelnym komunikatem, a nie z cichym wynikiem; przypadek wymaga błędu w samym skrypcie.
  - `[low]` `[reject]` (Edge) `check-log-append`: brak `try/catch` wokół `dotnet` i `$LASTEXITCODE` równe `$null` — zachowanie sprzed zmiany jest to samo (`exit $LASTEXITCODE` bez osłony); poprawka rozszerzyłaby zakres.
  - `[low]` `[reject]` (Edge) nazwa `fetch-interceptor-live` w `catch` leży poza `$desktopCases` — nazwa istniała przed zmianą (`FAIL fetch-interceptor-live`), zmienił się tylko format linii.
  - `[medium]` `[defer]` (Verification-gap) brak asercji, że `-NoDesktop` drukuje tyle linii `CASE SKIP ...: -NoDesktop`, ile mówi `NODESKTOP excluded=<n>`; a także brak asercji na gałęzie `msedge.exe not found` i `pwsh is not installed` — pre-existing (przed zmianą też nic tego nie liczyło); nowy przypadek zmieniłby liczbę przypadków w tabeli planu, a `run-gates.ps1` jest w Never. Właściciel: 3.6 (liczenie pominięć) — zapisane jako `DW-NEW-3.4-1`.
  - `[low]` `[reject]` (Blind) `run-gates.ps1` zmienione tylko w opisie, bramka czyta tylko `NODESKTOP excluded=<n>` — tak chce plan (Never: bez zmiany bramki).
  - `[low]` `[reject]` (Blind) nowe przypadki nie pokrywają `FAIL` z pustym szczegółem, CRLF w szczególe i `SKIP` z nazwą zawierającą `: ` — macierz planu to lista wierszy; `forms` pokrywa `sha256: a case with spaces` z `PASS`; reszta to dodatkowe przypadki, które zmieniłyby liczby „po”.
  - `[low]` `[reject]` (Blind) nagłówki innych skryptów nadal mówią „PASS/FAIL” i brak listy migracji — dotyczy self-testów żywych checków, które migrują tickety 3.7 do 3.19.
  - `[low]` `[reject]` (Blind) `run-all-check-selftests.ps1` nie liczy pominięć — to praca 3.6 (Never).
  - `[low]` `[reject]` (Blind) `Get-CaseFieldProblems` nie jest wyeksportowana — celowo: jedno miejsce formatu to `Write-CaseResult`.
  - `[low]` `[reject]` (Intent) rozbieżność poziomów (test funkcji, a nie biegu checku) — bieg każdego z 7 checków w obu edycjach policzono poleceniem z `## Verification` (liczby w rekordzie); stałe asercje na biegu przychodzą z 3.5.
  - `[low]` `[reject]` (Intent) odstępstwa poza planem (`run-check-selftests.ps1`, wariant `-Baseline`, `coverage-map.schema.md`) — opisane w Implementation Notes; pierwsze jest konieczne dla AC 3.

## Design Notes

**Szkic funkcji:**

```powershell
function Write-CaseResult {
    param([string]$Name = '', [ValidateSet('PASS', 'FAIL', 'SKIP')][string]$Result,
          [string]$Reason = '', [string]$Detail = '', [System.Collections.Generic.HashSet[string]]$Ledger = $null)
    # validate all fields first (throw 'Write-CaseResult: ...'), then the ledger, then print
    if ($Result -ceq 'SKIP') { Write-Host "CASE SKIP ${Name}: $Reason" } else { Write-Host "CASE $Result $Name" }
    if ($Detail.Length -gt 0) { foreach ($line in $Detail -split "\r?\n") { Write-Host ('    ' + $line) } }
}
```

Linia `SKIP` jest jednoznaczna: powód nie ma `:`, więc czytelnik (3.5) dzieli linię na ostatnim `: `, także gdy nazwa ma `: ` (nazwy self-testów `check-release-package`). Wzór kształtu: `^CASE (PASS|FAIL) (\S(?:.*\S)?)\z` i `^CASE SKIP (\S(?:.*\S)?): ([^:\s](?:[^:\r\n]*[^:\s])?)\z`.

**`Report` w checkach** (kształt dla 5 checków z `Report -Name -Ok -Detail`):

```powershell
$caseLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
function Report {
    param([string]$Name, [bool]$Ok, [string]$Detail = '')
    if ($Ok) { Write-CaseResult -Name $Name -Result PASS -Ledger $caseLedger }
    else { $script:failures++; Write-CaseResult -Name $Name -Result FAIL -Detail $Detail -Ledger $caseLedger }
}
```

`$Detail` pusty przy `FAIL` daje samą linię `CASE FAIL`. `-Ledger` musi być tym samym obiektem w całym skrypcie (zmienna skryptu, tworzona przed pierwszym `Report`).

**Decyzje (2026-12-04 (auto), Plan 3.4, ran on ALDER):**
- Powód `SKIP` to tekst, a nie zamknięta lista (`-NoDesktop`, `deferred DW-409`). Powód: `check-checks-module` bez `-NoDesktop` pomija 7 przypadków Edge z powodem `msedge.exe not found` albo `port 9228 is busy`, a `check-run-entries` 4 przypadki z powodem `pwsh is not installed`. Zamknięta lista zmieniłaby ich wynik na `FAIL`, a ticket zabrania zmiany wyniku. Zakaz innych powodów w bramce (AD-20, „Pominięcia każdego runnera”) to praca 3.6 na inwentarzu. Powód bez `:` daje jednoznaczną linię.
- `-Detail` tylko przy `FAIL`, w osobnych liniach z wcięciem: linia `CASE` ma tylko wynik i nazwę (AD-20), a szczegół zostaje dla człowieka. `check-run-entries` traci `got=[..] expect=[..]` przy `PASS` (wartości są wtedy równe).
- `-Ledger` jak w `Write-StepResult`: drugi zapis tej samej nazwy rzuca, więc „dokładnie jedna linia `CASE` na przypadek” pilnuje sam bieg checku. Bazowe biegi nie mają powtórzonych nazw (sprawdzone na logach).
- `check-run-entries`: przypadek to `<wariant>/<nazwa>` (np. `steps/reopen-open-back`, `entry/osk-entry-powershell-web`), bo tryb `-Baseline` uruchamia te same nazwy drugi raz z wariantem = rewizja; trzy bezpośrednie linie zostają bez wariantu (`single-source`, `through-other-starts-callers`, `last-screen-targets`).
- Linie przerwania biegu (`FAIL parse:`, `FAIL extract:`, `FAIL list:` w `check-dpad-verdict`, `FAIL setup:` w `check-dpad-title-steps`) to przypadki `parse`, `extract`, `list`, `setup` z `FAIL`; biegną tylko przy błędzie, więc liczby zielonego biegu się nie zmieniają.
- `check-log-append` to jeden przypadek `log-append` (program C# kończy się na pierwszej porażce; linie `OK:` to szczegół, nie przypadki). Skrypt zapisuje kod wyjścia `dotnet build` albo `dotnet run`, potem `Write-CaseResult` (`PASS` przy 0, `FAIL` z `-Detail 'dotnet build exited <n>'` albo `'dotnet run exited <n>'`), potem `exit` z tym kodem. Liczba „przed”: 0 linii, 1 przypadek bez linii; „po”: 1 linia.
- `Import-Module ... -Function Write-CaseResult` w checkach bez importu i na górze `check-checks-module`: import tylko tej funkcji nie zasłania zaślepek checków i nie zmienia przypadku `import` (ten robi później `Import-Module -Force` całego modułu).
- Bez nowego testu xUnit: żaden test nie czyta wyjścia tych checków, a bieg w bramce i `-Ledger` dają dowód; strażnik inwentarza przychodzi z 3.5.

**Liczby przypadków** (linie przypadków jednego zielonego biegu; „przed” na bazie `072fc44`, ran on ALDER, logi `%TEMP%\mediastation-briefs\3.4-plan-before-<check>-<51|7>.log`; „po” = liczba linii `CASE `):

| Check (tak jak w bramce) | Przed: linie przypadków (5.1 = 7) | Po: linie `CASE ` (5.1 = 7) |
|---|---|---|
| `check-checks-module -NoDesktop` | 174 (`PASS` 159, `SKIP` 15) | 181 (`PASS` 166 = 159 + 7 nowych `write-case-result-*`, `SKIP` 15) |
| `check-run-entries` | 235 (`PASS`) | 235 |
| `check-dpad-verdict` | 74 | 74 |
| `check-watch-keys-prompt` | 72 | 72 |
| `check-dpad-title-steps` | 45 | 45 |
| `check-dpad-login-step` | 13 | 13 |
| `check-log-append` | 0 linii (1 przypadek z kodu wyjścia; 5 linii `OK:` programu C#) | 1 (`CASE PASS log-append`) |

Każdy bazowy bieg: exit 0, zero `FAIL`, zero powtórzonych nazw, zero linii `ok `. Jedyna różnica liczb to 7 nowych przypadków modułu i jawna linia `log-append`.

## Verification

**Commands:** (każde z kodem wyjścia i commitem w planie; logi w `%TEMP%\mediastation-briefs\`)
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` i to samo w `pwsh` -- expected: exit 0, `All module cases passed.`, 7 linii `CASE PASS write-case-result-*`, `CASE PASS import`, 15 linii `CASE SKIP ...: -NoDesktop`, `NODESKTOP excluded=15`.
- Każdy z 7 czystych checków w 5.1 i w pwsh, wyjście do `%TEMP%\mediastation-briefs\3.4-dev-after-<check>-<51|7>.log` (`check-checks-module` z `-NoDesktop`), potem licznik, wpisany wprost w sesji pwsh (nie w `-Command "..."` innego shella, bo ten rozwinie `$`): `Get-ChildItem $env:TEMP\mediastation-briefs\3.4-dev-after-*.log | ForEach-Object { $l = Get-Content $_.FullName; $c = @($l | Where-Object { $_ -clike 'CASE *' }); $n = @($c | ForEach-Object { $_ -creplace '^CASE (PASS|FAIL) ', '' -creplace '^CASE SKIP (.+): [^:]+$', '$1' }); $old = @($l | Where-Object { $_ -cmatch '^(PASS|FAIL|SKIP|ok) ' }); '{0} case={1} unique={2} old={3}' -f $_.Name, $c.Count, @($n | Sort-Object -Unique -CaseSensitive).Count, $old.Count }` -- expected: dla każdego pliku `case` = liczba „po” z tabeli, `unique` = `case`, `old=0`; każdy bieg exit 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-all-check-selftests.ps1` i `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` -- expected: exit 0, `SELFTESTS PASS`.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- expected: exit 0, 0 failed, 0 skipped. Całe wyjście do `%TEMP%\mediastation-briefs\3.4-dev-test-<k>.log`; ścieżkę i każdy czerwony test zapisać w planie. Jeden bieg na stan kodu.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.4-dev *> $env:TEMP\mediastation-briefs\3.4-dev-gate.log` -- raz, na końcu, po ostatnim commicie kodu; świeży `-Ref` (folder `%TEMP%\mediastation-briefs\3.4-dev-gate` nie istnieje przed biegiem; gdy istnieje, inny `-Ref`, DW-421) -- expected: exit 0, `CHECKS runs=14 failed=0 desktopExcluded=30`, `MAP covered=2 live-only=4 gap=0`, ostatnia linia `GATE PASS`. `FAIL gate-mutex` to could-not-run: zapisać, poczekać i powtórzyć raz z nowym `-Ref`.

**Live (not-applicable: live checks off):**
- Bieg `tools/check-checks-module.ps1` bez `-NoDesktop` (8 przypadków pulpitu i 7 przypadków Edge, w tym linie `CASE SKIP fetch-interceptor-*: msedge.exe not found|port 9228 is busy`): `not-applicable`, powód `live checks off` (okno WinForms i zrzut ekranu to pulpit). Etap weryfikacji też wyłączony.

**Record of the runs (plan stage, ran on ALDER, B760 Pro RS/D4, na `072fc448eb4e2fb0c6b0e46e3348924334c64ef0`):** 7 czystych checków w obu edycjach (bez zmian kodu, tylko liczby „przed”), logi `%TEMP%\mediastation-briefs\3.4-plan-before-<check>-<51|7>.log`. Etap planu nie uruchomił `dotnet test`, `npm test` ani bramki, więc brak plików `3.4-plan-test-<k>.log`.
- 14 biegów (7 checków x 5.1 i pwsh 7), polecenie `<host> -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/<check>.ps1` (`check-checks-module` z `-NoDesktop`): każdy exit 0. Czasy na ALDER: `check-checks-module` 40/37 s, `check-run-entries` 16/15 s, `check-dpad-verdict` 3/3 s, `check-watch-keys-prompt` 115/110 s, `check-dpad-title-steps` 6/6 s, `check-dpad-login-step` 7/7 s, `check-log-append` 5/3 s. Zero czerwonych przypadków.

## Auto Run Result

Status: ready-for-dev. Etap planu (bmad-build-auto, `3.4 full`, `Halt after planning.`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `072fc448eb4e2fb0c6b0e46e3348924334c64ef0` (przodek HEAD). Plan przeszedł bramkę READY FOR DEVELOPMENT po jednej poprawce zdania o liczbach (Boundaries). Bez zmian kodu, bez `dotnet test`, bez bramki; tylko 14 biegów bazowych 7 czystych checków (liczby „przed”, wszystkie exit 0).

**Decyzje (auto):** powód `SKIP` to tekst bez `:` (nie zamknięta lista), bo zamknięta lista zmieniłaby wynik 11 przypadków poza bramką; `-Detail` tylko przy `FAIL`, w liniach pod linią `CASE`; `-Ledger` w każdym checku; `check-run-entries` nazywa przypadek `<wariant>/<nazwa>`; `check-log-append` to jeden przypadek `log-append`; linie przerwania biegu to przypadki `parse`, `extract`, `list`, `setup`; import samej funkcji (`-Function Write-CaseResult`) w checkach bez importu; bez nowego testu xUnit. Szczegóły i powody: `## Design Notes`.

### Dev (bmad-build-auto, `3.4 full`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), 2026-12-04

Status: built. Baza `072fc448eb4e2fb0c6b0e46e3348924334c64ef0`. Commity kodu: `f37fb7bc6135c8b94379011a5b66597d4bc9396c`, `9ae59169b7c2e8131f7492140cc99e12efedfd2f`, `2f6a16f013e5e0e5c8f92e131242c7e3717a42f8` (kod i testy; plan i `deferred-work.md` w ostatnim commicie dokumentów).

**Zmiana:** `Write-CaseResult` (jedno miejsce formatu `CASE PASS|FAIL|SKIP`, walidacja, `-Ledger`, szczegół `FAIL` w liniach z wcięciem) w `tools/MediaStation.Checks.psm1`; 7 czystych checków wypisuje każdy przypadek tylko przez nią; 7 nowych przypadków `write-case-result-*`; linie `SKIP` (`-NoDesktop`, brak Edge, port zajęty, brak pwsh) po jednej na przypadek; `run-check-selftests.ps1` czyta też `CASE`. Zmiana opisów w `run-all-check-selftests.ps1`, `run-gates.ps1`, `coverage-map.schema.md`.

**Przegląd (4 soczewki, `review: thorough`):** 21 uwag. Poprawki (patch): 3 (szczegół `FAIL` w `run-check-selftests.ps1`, samotny `CR` w szczególe, `-Ledger` w `check-log-append`), wszystkie `low`. Odroczone: 1 (`DW-NEW-3.4-1`, `medium`, właściciel 3.6). Odrzucone: 17, każda z powodem w `## Review Triage Log`. `followup_review_recommended: false` (zero poprawek `high`, zero `medium`).

**Odstępstwa i zdarzenie:** `run-check-selftests.ps1` zmieniony poza listą planu (konieczne dla AC 3, patrz Implementation Notes); wariant `-Baseline` to `<rewizja>/<skrypt>`; bieg `check-checks-module` bez `-NoDesktop` w pwsh przez pomyłkę w moim skrypcie pętli (okno i zrzut ekranu, bez konta Netflix; wynik odrzucony, powtórzony z `-NoDesktop`).

**Ryzyka:** brak asercji na liczbę linii `CASE SKIP` (`DW-NEW-3.4-1`); gałęzie bez Edge i bez pwsh nie biegły (ALDER ma oba), sprawdzone tylko przez inspekcję.

## Verification record (dev, final run on `2f6a16f013e5e0e5c8f92e131242c7e3717a42f8`, ran on ALDER)

Wszystkie biegi na commicie `2f6a16f` (kod tools identyczny z HEAD). Logi w `%TEMP%\mediastation-briefs\`.

| Polecenie | Kod wyjścia | Wynik |
|---|---|---|
| `powershell -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` (5.1) i to samo w `pwsh` | 0 / 0 | `All module cases passed.`; `CASE` 181 (PASS 166, SKIP 15), `CASE PASS write-case-result-*` 7, `CASE PASS import` 1, `NODESKTOP excluded=15` tuż przed werdyktem; `old=0` |
| `tools/check-run-entries.ps1` (5.1 / pwsh) | 0 / 0 | 235 linii `CASE`, 235 unikalnych, `old=0` |
| `tools/check-dpad-verdict.ps1` | 0 / 0 | 74 / 74 unikalne, `old=0` |
| `tools/check-watch-keys-prompt.ps1` | 0 / 0 | 72 / 72, `old=0` |
| `tools/check-dpad-title-steps.ps1` | 0 / 0 | 45 / 45, `old=0` |
| `tools/check-dpad-login-step.ps1` | 0 / 0 | 13 / 13, `old=0` |
| `tools/check-log-append.ps1` | 0 / 0 | 1 (`CASE PASS log-append`), `old=0` |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-all-check-selftests.ps1` i `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` | 0 / 0 | `SELFTESTS PASS: 25 checks x 2 editions + node --test (2 files)`, 0 failed runs (logi `3.4-dev-selftests-51.log`, `-7.log`) |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` | 0 | 6077 passed, 0 failed, 0 skipped; log `%TEMP%\mediastation-briefs\3.4-dev-test-2.log`; czerwone testy: brak |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.4-dev-2` | 0 | `DOTNET passed=6077 failed=0 skipped=0 desktopExcluded=110`, `CHECKS runs=14 failed=0 desktopExcluded=30`, `MAP covered=2 live-only=4 gap=0`, ostatnia linia `GATE PASS`; log `3.4-dev-gate-2.log` |
| `pwsh -NoProfile -File tools/check-run-entries.ps1 -Baseline 0fab374` (informacyjny) | 0 | bez wyjątku `-Ledger`; 24 `CASE FAIL` starych kopii (informacyjne, jak przed zmianą) |

Liczby „po” z Design Notes zgadzają się w obu edycjach (181, 235, 74, 72, 45, 13, 1). Uwaga: kolumna `case` w poleceniu liczącym dla `check-checks-module` to 181, w tym 15 linii `CASE SKIP`.

Wcześniejsze biegi na starszych stanach kodu (nie dowód końcowy): pierwszy `dotnet test` na `9ae59169` (`3.4-dev-test-1.log`, 6077 passed, 0 failed, 0 skipped) i pierwsza bramka `3.4-dev-gate.log` (`GATE PASS`); pierwszy bieg `run-all-check-selftests.ps1` na `f37fb7b` był czerwony (4 biegi, `check-netflix-dpad` i `check-osk-netflix`), przyczyna i poprawka w Implementation Notes.

**Live (not-applicable: live checks off):** bieg `check-checks-module.ps1` bez `-NoDesktop` (8 przypadków pulpitu, 7 przypadków Edge): `not-applicable`, powód `live checks off`. Jeden przypadkowy bieg bez `-NoDesktop` w pwsh opisano w Implementation Notes (nie jest dowodem).
