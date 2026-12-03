---
title: 'Tracer: schemat mapy, Write-StepResult i krok check-release-package'
type: feature
ticket: 2
created: '2026-12-03'
status: ready-for-dev
baseline_revision: 'f908a10bc49c23217897f1f2d53ff14963285c42'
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

**Problem:** Żaden `tools/check-*.ps1` nie deklaruje kroków (`$Steps`) i nie wypisuje linii `STEP`, a `tools/coverage-map.json` nie istnieje (AD-22). Skrypt żywego biegu i test mapy (3.3) nie mają więc czego czytać.

**Approach:** Pierwsza połowa tracera (AD-22) na jednym checku. Moduł dostaje `Write-StepResult` (linia `STEP` z zamkniętą listą powodów) i `Get-StepLineProblems` (licznik linii `STEP` względem deklaracji). `tools/check-release-package.ps1` dostaje `$Steps = @('1'..'6')`, jedną linię `STEP` na krok w każdej ścieżce biegu i szew (seam) faktów, na którym self-test uruchamia bieg na fałszywych faktach. `tools/coverage-map.json` dostaje 6 pozycji `check-release-package#1..6`, a jego schemat opisuje osobny plik.

## Boundaries & Constraints

**Always:**
- Kod, komentarze i wyjście skryptów po angielsku, ASD-STE100. Oba skrypty działają w Windows PowerShell 5.1 i w pwsh 7.
- Linia kroku: `STEP <id> <wynik>` albo `STEP <id> <wynik> <powód>`, jedna spacja między polami. `<id>` to element `$Steps` (`1`..`6`), nie `id` mapy; `id` mapy to `check-release-package#<id>`.
- Wynik: `PASS`, `FAIL`, `NOT-APPLICABLE`, `COULD-NOT-RUN`. Powód jest opcjonalny i dozwolony tylko przy `NOT-APPLICABLE` i `COULD-NOT-RUN`. Lista powodów: `no-hardware:<rodzaj>` (`<rodzaj>` pasuje do `^[a-z0-9][a-z0-9-]*$`), `limit`, `no-session`, `no-profile`, `lock`, `busy`, `locked`, `user-returned`, `needs-person`. Powód spoza listy, powód przy `PASS`/`FAIL`, puste albo złe `<id>` (wzór `^[0-9A-Za-z][0-9A-Za-z-]*$`) i inny wynik dają wyjątek (`throw`), a nie linię.
- Każda ścieżka biegu checku (PASS, FAIL, could-not-run, wyjątek w kroku) wypisuje dokładnie jedną linię `STEP` na każdy element `$Steps`, przed linią `VERDICT`. Każdy krok ma w checku jedno wywołanie z literałem: `Write-StepResult -Id '<n>' ...` (strażnik AST z 3.3/3.22 tego szuka).
- Wynik kroku z linii `STEP`: `PASS`, gdy krok nie ma problemów; `FAIL`, gdy ma. Podkrok `1b zip name` należy do kroku `1`: `STEP 1` jest `FAIL`, gdy `1 package` albo `1b zip name` ma problem. Gdy bieg kończy się przed krokiem, krok w toku bez linii dostaje `FAIL`, a każdy następny `COULD-NOT-RUN` (bez powodu). Ścieżka could-not-run (zła `-Version`, brak `dotnet`, brak pliku `-Zip`) daje `COULD-NOT-RUN` każdemu krokowi bez linii.
- Wyjście dla człowieka zostaje: linie `PASS <krok>`, `FAIL <krok>`, `  PROBLEM: ...`, `STOPPED: ...`, `VERDICT PASS`, `VERDICT FAIL: <n> problems`, `VERDICT could not run: <powód>`, kody wyjścia 0/1/2, wywołanie z `release.yml` (`-SelfTest`, potem `-Version ... -Zip ...`).
- Domyślny szew wykonuje dokładnie dzisiejsze wywołania (`Get-Command dotnet`, `Invoke-ToolScript package.ps1`, `Test-Path`, `Resolve-Path`, `ReadAllBytes`, `Get-FileHash`, `ZipFile.OpenRead`, `ExtractToDirectory`, `VersionInfo`, proces `--version` z limitem 30 s i `Kill`, `Get-UserLogStartProblems`).
- `tools/coverage-map.json`: JSON, tylko ASCII, bez BOM; parsuje się w 5.1 (`ConvertFrom-Json`), w pwsh i w Node (`JSON.parse`).
- Nowy wpis w `deferred-work.md` nie dostaje numeru: nagłówek i każde cytowanie to `DW-NEW-3.2-<k>` (k od 1).

**Never:**
- Bez zmiany tego, co kroki 1–6 robią i sprawdzają (kryteria PASS, kod wyjścia, tekst problemów).
- Bez testu mapy, bez kroku bramki, bez zmiany `tools/run-gates.ps1` i `Invoke-MapStep` (3.3). Bez `Write-CaseResult` i bez zmiany formatu linii przypadków (`PASS <nazwa>`) w self-testach (3.4, 3.7–3.19).
- Bez `$Steps` i linii `STEP` w innych checkach; bez zmian w `.github/workflows/*.yml`, `AGENTS.md`, architekturze, `_bmad/custom/*`.
- Bez żywego biegu checku (`-Version` bez `-SelfTest`): live checks off.

## I/O & Edge-Case Matrix

Przypadki self-testu `check-release-package.ps1` na fałszywych faktach (szew `-Io`, bez plików, bez procesów). Każdy wiersz sprawdza też `Get-StepLineProblems -Lines <wyjście> -Steps $Steps` = 0 problemów.

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `steps: all pass` | `-Version 1.2.3`, bez `-Zip`; fałszywe fakty: build exit 0, zip jest, dobry `.sha256`, pełna lista wpisów, wersje 1.2.3/1.2.3.0, `--version` exit 0 i `1.2.3`, log bez problemów | `STEP 1 PASS` … `STEP 6 PASS`, `VERDICT PASS`, wynik 0 | Brak |
| `steps: step 2 fails` | jak wyżej, `.sha256` z wielkimi literami | `STEP 2 FAIL`, pozostałe `PASS`, wynik 1 | Brak |
| `steps: zip name` | `-Zip other.zip` (plik „jest”), `.sha256` z nazwą `other.zip`, reszta faktów jak w `steps: all pass` | `STEP 1 FAIL` (podkrok `1b zip name`), 2–6 `PASS`, wynik 1 | Brak |
| `steps: no package` | build exit 1 | `STEP 1 FAIL`, 2–6 `COULD-NOT-RUN`, `STOPPED: ...`, wynik 1 | Brak |
| `steps: a step throws` | lista wpisów zipu rzuca wyjątek | 1–2 `PASS`, `STEP 3 FAIL`, 4–6 `COULD-NOT-RUN`, wynik 1 | Brak |
| `steps: no dotnet` | bez `-Zip`, `dotnet` brak | 1–6 `COULD-NOT-RUN`, `VERDICT could not run: ...`, wynik 2 | Brak |
| `steps: no zip at -Zip` | `-Zip` do pliku, którego nie ma | 1–6 `COULD-NOT-RUN`, wynik 2 | Brak |
| `steps: bad version` | `-Version v1.2` | 1–6 `COULD-NOT-RUN`, wynik 2 | Brak |
| `steps: counter catches a bad output` (ujemny) | wyjście z `steps: all pass` bez linii `STEP 4`; z podwójną `STEP 2`; z dodatkową `STEP 7 PASS`; z `STEP 5 NOT-APPLICABLE dark` | `Get-StepLineProblems` daje problem dla każdej z 4 zmian (brak, podwójna, niezadeklarowana, zła linia) | Przypadek pada, gdy licznik nie widzi zmiany |

</intent-contract>

## Code Map

- `tools/check-release-package.ps1` -- cały check (264 linie). Bieg żywy to kod na górnym poziomie (linie 143–264) z `Add-Step` (148–153), `Stop-CouldNotRun` z `exit 2` (57) i `try/catch/finally` (160–259). Kroki: 1 (161–181, z podkrokiem `1b zip name` w 181), 2 (183–189), 3 (191–195), 4 (197–216), 5 (218–245), 6 (247–250). `Invoke-SelfTest` (95–139) z `Assert-Case`/`Assert-One`; 18 przypadków, linia `SELFTEST PASS: <n> cases`. Funkcje czyste `Get-Sha256FileProblems`, `Get-ZipEntryProblems`, `Test-Semver` -- bez zmian.
- `tools/MediaStation.Checks.psm1` -- moduł. Nowe funkcje stoją przed `Export-ModuleMember` (linia 1608) i są na jego liście. Wzór funkcji czystej z dokumentacją w komentarzu: `Complete-Step` (1565; inna rzecz niż linia `STEP`, nie ruszać). Moduł nie ma `exit` (reguła self-testu modułu).
- `tools/check-checks-module.ps1` -- self-test modułu. `$moved` (linia 142) to lista oczekiwanych eksportów (przypadek `import`, 686–688) i nazw, których żaden inny skrypt nie definiuje: dopisać `Write-StepResult` i `Get-StepLineProblems`. `Report -Name -Ok -Detail` (156), `Get-HostText` (162) czyta `Write-Host` przez `6>&1`; wzór użycia: przypadki `Complete-Step` (1109–1111). Nowe przypadki nie należą do `$desktopCases` (149–154). Nagłówek (`.DESCRIPTION`) wylicza przypadki: dopisać jeden punkt.
- `tools/run-gates.ps1`, `tools/run-all-check-selftests.ps1` -- bez zmian. Bramka uruchamia self-test checku i `check-checks-module.ps1 -NoDesktop` w obu edycjach; czyta tylko kody wyjścia i linię `NODESKTOP`.
- `.github/workflows/release.yml:65-67` i `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs:284-335,377` -- czytają nazwę skryptu i `-SelfTest` przed `-Zip`; parametry checku zostają.
- Testy dla pozycji mapy: `MediaStation.Core.Tests.CompositionRootStartupOrderTests.The_version_request_is_answered_before_install_json_is_read` (`--version` kończy się przed logiem; krok 6).
- `tools/adr-*.md` -- wzór pliku dokumentacji w `tools/` (angielski).

## Tasks & Acceptance

**Execution:**
- [ ] `tools/MediaStation.Checks.psm1` -- dodać `Write-StepResult` (`-Id`, `-Result` z `ValidateSet`, `-Reason` domyślnie `''`, opcjonalny `-Ledger` typu `System.Collections.Generic.HashSet[string]`: dodaje `-Id`, a drugi zapis tego samego `-Id` rzuca wyjątek) i `Get-StepLineProblems` (`-Lines [string[]]`, `-Steps [string[]]`; linie bez prefiksu `STEP ` pomija; zwraca problem dla kroku bez linii, kroku z 2+ liniami, linii niezadeklarowanego kroku i linii `STEP` w złym kształcie albo ze złym powodem); jedna prywatna lista powodów i jedna funkcja walidacji dla obu; obie na liście `Export-ModuleMember` -- jedno miejsce formatu linii `STEP` (AD-22).
- [ ] `tools/check-checks-module.ps1` -- dopisać obie nazwy do `$moved`; nowe przypadki `write-step-result-forms` (5 form: `PASS`, `FAIL`, `NOT-APPLICABLE no-hardware:hdcp`, `NOT-APPLICABLE needs-person`, `COULD-NOT-RUN` bez powodu; dokładny tekst przez `Get-HostText`), `write-step-result-bad-reason` (`dark`, `no-hardware:`, `PASS` z `limit`, `FAIL` z `lock`: każdy rzuca i nic nie wypisuje), `write-step-result-bad-id` (`''`, `'1 2'`), `write-step-result-ledger` (drugi zapis `-Id` rzuca), `step-line-problems` (dobre wyjście 0; brak, podwójna, niezadeklarowana, zła linia: po jednym problemie); punkt w nagłówku -- verify (2).
- [ ] `tools/check-release-package.ps1` -- `$Steps = @('1', '2', '3', '4', '5', '6')` na górnym poziomie po imporcie modułu; bieg żywy w funkcji `Invoke-ReleaseCheck` (`-Version`, `-Zip`, `-LogsDir`, `-Io`), która zwraca 0/1/2, a górny poziom robi `exit (Invoke-ReleaseCheck ...)`; szew `-Io` według Design Notes; w każdym kroku `Write-StepResult -Id '<n>' -Result ... -Ledger $ledger`; uzupełnienie brakujących linii (krok w toku `FAIL`, dalsze `COULD-NOT-RUN`; could-not-run: wszystkie `COULD-NOT-RUN`) przed linią `VERDICT`; `Stop-CouldNotRun` usunąć, gdy nic go nie woła; nagłówek: akapit o liniach `STEP` i o nowych przypadkach self-testu -- (c) wpisu.
- [ ] `tools/check-release-package.ps1` -- w `Invoke-SelfTest` 9 przypadków z macierzy (prefiks nazwy `steps: `), każdy uruchamia `Invoke-ReleaseCheck` z fałszywym `-Io` i `6>&1`, sprawdza wynik, oczekiwane linie `STEP` i `Get-StepLineProblems` = 0; przypadek ujemny modyfikuje wyjście `steps: all pass` -- verify (1). Linie `STEP` biegów w self-teście nie idą na konsolę (przechwycone).
- [ ] `tools/coverage-map.json` -- obiekt `{ "schemaVersion": 1, "items": [...] }` z 6 pozycjami według Design Notes -- (d) wpisu.
- [ ] `tools/coverage-map.schema.md` -- opis schematu (angielski): pola, typy, kiedy są wymagane, zakaz innych pól, format `id`, `tests` (`<runner>:<id>`, zamknięta lista runnerów z AD-22), `run`; zdanie, że test mapy (3.3) to sprawdza; odnośnik do AD-22 -- (a) wpisu.

**Acceptance Criteria:**
- Given gałąź z tą zmianą, when `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-release-package.ps1 -SelfTest` i `pwsh -NoProfile -File tools/check-release-package.ps1 -SelfTest` biegną, then każdy kończy się exit 0 i linią `SELFTEST PASS: 27 cases`, a 9 linii `PASS steps: ...` jest w wyjściu.
- Given gałąź z tą zmianą, when `check-checks-module.ps1 -NoDesktop` biegnie w 5.1 i w pwsh, then exit 0, `All module cases passed.`, w wyjściu `PASS import` i 5 linii `PASS write-step-result-*`/`PASS step-line-problems`.
- Given `tools/coverage-map.json`, when go parsują 5.1, pwsh i Node, then każdy widzi 6 pozycji o `id` `check-release-package#1`..`#6`, każda ma `status`, każda `live-only`/`gap` ma `reason` i `run`, nie ma `gap` bez `owner`.
- Given gałąź z tą zmianą, when `dotnet test MediaStation.slnx --filter "Category!=Desktop"` i bramka biegną, then oba exit 0 (0 failed, 0 skipped; `GATE PASS`).

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

**Szew `-Io`** (hashtable bloków skryptu; domyślny tworzy funkcja, np. `New-ReleaseCheckIo`, z dzisiejszych wywołań; wzór szwu w repo: `Test-LockOwnerAlive -StartSource`, DW-202). Członkowie: `HasDotnet {}`, `BuildPackage {param($Version,$OutDir)}` (wynik `Invoke-ToolScript`), `FileExists {param($Path)}`, `ResolvePath {param($Path)}`, `ReadBytes {param($Path)}`, `GetHash {param($Path)}`, `GetEntries {param($Zip)}` (z `Add-Type` kompresji), `Expand {param($Zip,$Dest)}`, `GetVersionInfo {param($Exe)}` (`ProductVersion`, `FileVersion`), `RunVersion {param($Exe,$WorkDir)}` (`Pid`, `TimedOut`, `ExitCode`, `Stdout`, `Stderr`; limit 30 s i `Kill` wewnątrz, `finally` zabija proces, gdy żyje), `GetLogProblems {param($LogsDir,$Since,$Pids)}`. Krok 6 sprawdza log, gdy `RunVersion` się odbył (dziś: `$versionProcess` nie jest `$null`). `finally` biegu usuwa `$tmp` jak dziś (tylko gdy istnieje). Nazwy członków może zmienić dev; zestaw faktów i wywołania domyślne nie.

**Kształt kroku** (szkic):

```powershell
$current = '2'
...
Add-Step '2 sha256' $problems
Write-StepResult -Id '2' -Result $(if (@($problems).Count) { 'FAIL' } else { 'PASS' }) -Ledger $ledger
```

**Pozycje mapy** (`run` = `tools/check-release-package.ps1 -Version 0.0.0-test.1`, z `.EXAMPLE`):

| `id` | `status` | `tests` / `reason` |
|---|---|---|
| `#1` | `live-only` | builds the package with tools/package.ps1 (dotnet publish, minutes); no test runs package.ps1, ReleaseWorkflowTests reads only its text; release.yml runs the check with -Zip before it publishes |
| `#2` | `covered` | 12 nazw `selftest:check-release-package#sha256: <przypadek>` (dokładne nazwy z `Assert-Case`/`Assert-One`, linie 112–124) |
| `#3` | `covered` | 4 nazwy `selftest:check-release-package#entries: <przypadek>` (linie 127–130) |
| `#4` | `live-only` | reads ProductVersion and FileVersion of the published MediaStation.exe; only a real publish makes that file |
| `#5` | `live-only` | starts the published MediaStation.exe --version; the printed version comes from the build of the package |
| `#6` | `covered` | `dotnet:MediaStation.Core.Tests.CompositionRootStartupOrderTests.The_version_request_is_answered_before_install_json_is_read` |

**Schemat (pola pozycji):** `id` (string, wymagane, unikalne; `<check>#<krok>`, `desktop:<klasa>`, `desktop:check-checks-module#<przypadek>`), `status` (wymagane: `covered|live-only|gap`), `tests` (niepusta tablica przy `covered`, brak przy innych), `reason` (wymagane przy `live-only` i `gap`, opcjonalne przy `covered`), `owner` (wymagane przy `gap`: epika `epic-<slug>` albo ref ticketu), `excluded` (opcjonalne, `DW-<n>`), `needsPerson` (opcjonalne, tylko `true`), `run` (wymagane przy `live-only` i `gap`; plik checku od korzenia repo i parametry, bez kroku). Inne pola są niedozwolone.

**Decyzje (2026-12-03 (auto), Plan 3.2, ran on ALDER):**
- `<id>` w linii `STEP` to krok z `$Steps`, bo AD-22 mówi „linia kroku … kroki w literale `$Steps`”, a `id` mapy dodaje nazwę checku.
- Powód tylko przy `NOT-APPLICABLE` i `COULD-NOT-RUN`: lista AD-22 opisuje, czemu krok nie biegł albo nie dotyczy; przy `PASS`/`FAIL` nie ma znaczenia. Powód jest opcjonalny, bo lista nie ma pozycji „wcześniejszy krok przerwał bieg”.
- Pozycja `#6` jest `covered` przez test `dotnet:`, a nie `selftest:`: AD-22 dopuszcza runner `dotnet`, a test tekstu pilnuje, że `--version` kończy się przed logiem.
- Nazwy `selftest:` to dzisiejsze nazwy przypadków (ze spacjami i dwukropkami). Ticket, który je zmieni (migracja `CASE`, 3.7–3.19), zmienia też mapę. Sprawdzenie nazw w inwentarzu robi 3.5.
- Plik mapy to obiekt z `schemaVersion` i `items`, nie goła tablica: miejsce na zmianę schematu bez zmiany czytelników.

## Verification

**Commands:** (każdą zapisać w planie z kodem wyjścia i commitem; logi w `%TEMP%\mediastation-briefs\`)
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-release-package.ps1 -SelfTest` -- expected: exit 0, `SELFTEST PASS: 27 cases`.
- `pwsh -NoProfile -File tools/check-release-package.ps1 -SelfTest` -- expected: exit 0, `SELFTEST PASS: 27 cases`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` i `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- expected: exit 0, `All module cases passed.`, nowe przypadki `PASS`.
- Parsowanie mapy, każde z exit 0 i wyjściem `items=6 bad=0`:
  - `pwsh -NoProfile -Command "$m = [IO.File]::ReadAllText('tools/coverage-map.json') | ConvertFrom-Json; $i = @($m.items); $bad = @($i | Where-Object { -not $_.status -or ($_.status -ne 'covered' -and (-not $_.reason -or -not $_.run)) -or ($_.status -eq 'gap' -and -not $_.owner) -or ($_.id -notmatch '^check-release-package#[1-6]$') }); 'items=' + $i.Count + ' bad=' + $bad.Count; if ($bad.Count -or $i.Count -ne 6) { exit 1 }"`
  - to samo z `powershell -NoProfile -Command ...` (5.1);
  - `node -e "const m=JSON.parse(require('fs').readFileSync('tools/coverage-map.json','utf8'));const bad=m.items.filter(i=>!i.status||(i.status!=='covered'&&(!i.reason||!i.run))||(i.status==='gap'&&!i.owner)||!/^check-release-package#[1-6]$/.test(i.id));console.log('items='+m.items.length+' bad='+bad.length);process.exit(bad.length||m.items.length!==6?1:0)"`.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- expected: exit 0, 0 failed, 0 skipped. Całe wyjście do pliku z briefu etapu (np. `%TEMP%\mediastation-briefs\3.2-dev-test-<k>.log`); ścieżkę i każdy czerwony test zapisać w planie. Jeden bieg na stan kodu.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.2-dev *> $env:TEMP\mediastation-briefs\3.2-dev-gate.log` -- raz, przez dev, na końcu, po ostatnim commicie kodu; świeży `-Ref` (folder `%TEMP%\mediastation-briefs\3.2-dev-gate` nie istnieje przed biegiem; gdy istnieje, inny `-Ref`) -- expected: exit 0, ostatnia linia `GATE PASS`. `FAIL gate-mutex` to could-not-run, nie czerwień: zapisać i powtórzyć później raz.

**Live (not-applicable: live checks off):**
- Żywy bieg `tools/check-release-package.ps1 -Version 0.0.0-test.1` (kroki 1–6 na prawdziwej paczce, linie `STEP` z prawdziwego biegu): `not-applicable`, powód `live checks off`; etap weryfikacji też jest wyłączony (`verification stage off`).

**Record of the runs (plan stage, ran on ALDER, B760 Pro RS/D4):** etap planu nie uruchomił testów ani bramki (tylko czytanie kodu), więc brak plików `3.2-plan-test-<k>.log`.

## Auto Run Result

Status: ready-for-dev. Etap planu (bmad-build-auto, `3.2 full. Halt after planning.`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `f908a10bc49c23217897f1f2d53ff14963285c42`. Plan spełnia standard Ready for Development; bieg zatrzymany po planowaniu zgodnie z poleceniem. Testy nie biegły (etap planu). Decyzje `(auto)` są w `## Design Notes`.
