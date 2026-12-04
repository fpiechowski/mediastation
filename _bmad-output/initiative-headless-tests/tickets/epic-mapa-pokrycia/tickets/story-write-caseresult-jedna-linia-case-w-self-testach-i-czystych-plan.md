---
title: 'Write-CaseResult: jedna linia CASE w self-testach i czystych checkach'
type: feature
ticket: 4
created: '2026-12-04'
status: ready-for-dev
baseline_revision: '072fc448eb4e2fb0c6b0e46e3348924334c64ef0'
route: full
route_source: pinned
risk: medium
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

## Plan Change Log

## Review Triage Log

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
