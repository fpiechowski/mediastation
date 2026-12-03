---
title: 'Tracer: schemat mapy, Write-StepResult i krok check-release-package'
type: feature
ticket: 2
created: '2026-12-03'
status: built
baseline_revision: 'f908a10bc49c23217897f1f2d53ff14963285c42'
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
      No fake-run case of check-release-package fails step 4, 5 or 6 (wrong ProductVersion or FileVersion, --version timeout, exit code or stdout, a log problem), and none checks the -Pids and -Since that step 6 passes to the log reader.
    evidence: |-
      The nine `steps:` cases fail only steps 1, 2 and 3. The logic of steps 4-6 moved from script scope into Invoke-ReleaseCheck behind the -Io seam, so the seam makes such cases cheap. The dev stage ran all of these paths once in an uncommitted probe in both editions (wrong ProductVersion, wrong FileVersion, FileVersion not a number, --version timeout, exit code 3, wrong stdout, a log problem, Expand throws, no exe): each gave the expected STEP lines and exit 1. No committed test keeps them. The I/O matrix of this ticket has nine rows and the acceptance criteria name `SELFTEST PASS: 27 cases` and 9 lines `PASS steps:`, so adding cases means a change of those numbers.
    location: >-
      tools/check-release-package.ps1 (Invoke-SelfTest, cases `steps: ...`)
    severity: medium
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
- [x] `tools/MediaStation.Checks.psm1` -- dodać `Write-StepResult` (`-Id`, `-Result` z `ValidateSet`, `-Reason` domyślnie `''`, opcjonalny `-Ledger` typu `System.Collections.Generic.HashSet[string]`: dodaje `-Id`, a drugi zapis tego samego `-Id` rzuca wyjątek) i `Get-StepLineProblems` (`-Lines [string[]]`, `-Steps [string[]]`; linie bez prefiksu `STEP ` pomija; zwraca problem dla kroku bez linii, kroku z 2+ liniami, linii niezadeklarowanego kroku i linii `STEP` w złym kształcie albo ze złym powodem); jedna prywatna lista powodów i jedna funkcja walidacji dla obu; obie na liście `Export-ModuleMember` -- jedno miejsce formatu linii `STEP` (AD-22).
- [x] `tools/check-checks-module.ps1` -- dopisać obie nazwy do `$moved`; nowe przypadki `write-step-result-forms` (5 form: `PASS`, `FAIL`, `NOT-APPLICABLE no-hardware:hdcp`, `NOT-APPLICABLE needs-person`, `COULD-NOT-RUN` bez powodu; dokładny tekst przez `Get-HostText`), `write-step-result-bad-reason` (`dark`, `no-hardware:`, `PASS` z `limit`, `FAIL` z `lock`: każdy rzuca i nic nie wypisuje), `write-step-result-bad-id` (`''`, `'1 2'`), `write-step-result-ledger` (drugi zapis `-Id` rzuca), `step-line-problems` (dobre wyjście 0; brak, podwójna, niezadeklarowana, zła linia: po jednym problemie); punkt w nagłówku -- verify (2).
- [x] `tools/check-release-package.ps1` -- `$Steps = @('1', '2', '3', '4', '5', '6')` na górnym poziomie po imporcie modułu; bieg żywy w funkcji `Invoke-ReleaseCheck` (`-Version`, `-Zip`, `-LogsDir`, `-Io`), która zwraca 0/1/2, a górny poziom robi `exit (Invoke-ReleaseCheck ...)`; szew `-Io` według Design Notes; w każdym kroku `Write-StepResult -Id '<n>' -Result ... -Ledger $ledger`; uzupełnienie brakujących linii (krok w toku `FAIL`, dalsze `COULD-NOT-RUN`; could-not-run: wszystkie `COULD-NOT-RUN`) przed linią `VERDICT`; `Stop-CouldNotRun` usunąć, gdy nic go nie woła; nagłówek: akapit o liniach `STEP` i o nowych przypadkach self-testu -- (c) wpisu.
- [x] `tools/check-release-package.ps1` -- w `Invoke-SelfTest` 9 przypadków z macierzy (prefiks nazwy `steps: `), każdy uruchamia `Invoke-ReleaseCheck` z fałszywym `-Io` i `6>&1`, sprawdza wynik, oczekiwane linie `STEP` i `Get-StepLineProblems` = 0; przypadek ujemny modyfikuje wyjście `steps: all pass` -- verify (1). Linie `STEP` biegów w self-teście nie idą na konsolę (przechwycone).
- [x] `tools/coverage-map.json` -- obiekt `{ "schemaVersion": 1, "items": [...] }` z 6 pozycjami według Design Notes -- (d) wpisu.
- [x] `tools/coverage-map.schema.md` -- opis schematu (angielski): pola, typy, kiedy są wymagane, zakaz innych pól, format `id`, `tests` (`<runner>:<id>`, zamknięta lista runnerów z AD-22), `run`; zdanie, że test mapy (3.3) to sprawdza; odnośnik do AD-22 -- (a) wpisu.

**Acceptance Criteria:**
- Given gałąź z tą zmianą, when `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-release-package.ps1 -SelfTest` i `pwsh -NoProfile -File tools/check-release-package.ps1 -SelfTest` biegną, then każdy kończy się exit 0 i linią `SELFTEST PASS: 27 cases`, a 9 linii `PASS steps: ...` jest w wyjściu.
- Given gałąź z tą zmianą, when `check-checks-module.ps1 -NoDesktop` biegnie w 5.1 i w pwsh, then exit 0, `All module cases passed.`, w wyjściu `PASS import` i 5 linii `PASS write-step-result-*`/`PASS step-line-problems`.
- Given `tools/coverage-map.json`, when go parsują 5.1, pwsh i Node, then każdy widzi 6 pozycji o `id` `check-release-package#1`..`#6`, każda ma `status`, każda `live-only`/`gap` ma `reason` i `run`, nie ma `gap` bez `owner`.
- Given gałąź z tą zmianą, when `dotnet test MediaStation.slnx --filter "Category!=Desktop"` i bramka biegną, then oba exit 0 (0 failed, 0 skipped; `GATE PASS`).

## Implementation Notes

Etap dev, 2026-12-03, ran on ALDER (B760 Pro RS/D4). Baza `f908a10`, commit kodu `20eb51307b357040dfe1685c3f4f6b6a084acd3d`.

**Pliki:**
- `tools/MediaStation.Checks.psm1` -- `Write-StepResult`, `Get-StepLineProblems`, prywatne `Get-StepFieldProblems` (jedna walidacja pól linii `STEP` dla obu) i dwie prywatne listy (`$script:StepResults`, `$script:StepReasons`); obie funkcje publiczne są na liście `Export-ModuleMember`.
- `tools/check-checks-module.ps1` -- obie nazwy w `$moved`; przypadki `write-step-result-forms`, `write-step-result-bad-reason`, `write-step-result-bad-id`, `write-step-result-ledger`, `step-line-problems`; punkt w nagłówku. Przypadki nie są w `$desktopCases`.
- `tools/check-release-package.ps1` -- `$Steps = @('1'..'6')`; szew `New-ReleaseCheckIo` (hashtable bloków, 11 członków); `Invoke-ReleaseCheck -Version -Zip -LogsDir -Io` zwraca 0/1/2; górny poziom robi `exit` z ostatniej liczby wyniku. `Stop-CouldNotRun` (z `exit`) usunięty; w jego miejsce lokalna `Write-CouldNotRun` w `Invoke-ReleaseCheck` (zwraca 2, nie wychodzi). 9 przypadków `steps: ...` w `Invoke-SelfTest` (SELFTEST: 18 → 27 przypadków). Nagłówek opisuje linie `STEP` i nowe przypadki.
- `tools/coverage-map.json` -- 6 pozycji `check-release-package#1..6` (`#1`, `#4`, `#5` `live-only`; `#2`, `#3`, `#6` `covered`) według Design Notes.
- `tools/coverage-map.schema.md` -- opis schematu (angielski), odnośnik do AD-22.

**Decyzje dev (auto, 2026-12-03):**
- Krok `1` ma jedno wywołanie `Write-StepResult -Id '1'`, bez wczesnego zapisu przy braku paczki: gdy wyjątek przerywa bieg w kroku `1`, uzupełnienie (`Write-MissingSteps`) daje `STEP 1 FAIL`, bo `$current = '1'`. Dzięki temu każdy krok ma w pliku jedno wywołanie z literałem (warunek strażnika AST 3.3/3.22). Uzupełnienie używa `-Id $step` (zmienna), więc nie liczy się jako drugie wywołanie literału.
- Nowa funkcja `Write-CouldNotRun` zamiast starej `Stop-CouldNotRun`, bo reguła self-testu modułu wymaga `exit` albo `throw` w każdej funkcji o nazwie `Stop-*`; nowa funkcja nie kończy procesu, tylko zwraca 2.
- `-Result` ma `ValidateSet` (bez rozróżnienia wielkości liter) i dodatkowe sprawdzenie `-cnotcontains`, więc `pass` małymi literami też rzuca (przypadek `write-step-result-bad-reason`).
- Funkcje modułu zwracają `$problems.ToArray()` bez przecinka: wzór `return , ...` z `New-Found` zawinąłby tablicę przy `@(...)` (błąd `System.String[]` w komunikacie wyjątku wyszedł w pierwszym biegu).
- Szew `-Io`: blok `ReadBytes` zwraca zwykłą tablicę bajtów; `Invoke-ReleaseCheck` rzutuje wynik na `[byte[]]@(...)`. Bloki sfałszowanych faktów w self-teście to domknięcia (`GetNewClosure`) z własnymi kopiami wartości.
- Domyślny szew nie wykonuje nic nowego: te same wywołania co przed zmianą. Sprawdziłem go poza biegiem checku na zipie z `%TEMP%` i na `dotnet --version` w 5.1 i w pwsh (bez aplikacji, bez Edge, bez konta): `HasDotnet`, `FileExists`, `ResolvePath`, `ReadBytes`, `GetHash`, `GetEntries`, `Expand`, `GetVersionInfo` (cmd.exe), `RunVersion` (kod wyjścia, stdout, `Pid`), `GetLogProblems`.
- Żywego biegu checku (`-Version` bez `-SelfTest`) nie uruchomiłem: live checks off.

**Audyt macierzy I/O:** każdy z 9 wierszy ma przypadek `steps: ...` w `Invoke-SelfTest` (nazwy zgodne z macierzą); każdy sprawdza kod wyjścia, dokładną listę linii `STEP`, początek linii `VERDICT`, że linie `STEP` stoją przed `VERDICT`, `Get-StepLineProblems` = 0 oraz (dla dwóch wierszy) linię `STOPPED:`. Wszystkie biegły i przeszły w obu edycjach (`PASS steps: ...` x9 w obu logach).
**Poprawki po przeglądzie (patch, commit `972d695d285a7a5ba8ed29ad0d0db66d35fb20e4`):** kotwica `\z` w wzorach `id` i powodu; licznik `Get-StepLineProblems` z porównaniem porządkowym (wielkość liter); `Write-MissingSteps -InProgress` zamiast odczytu `$current` przez zasięg dynamiczny; `New-FakeIo` rzuca, gdy jego członkowie różnią się od prawdziwego szwu; pętla po wszystkich 9 powodach w `write-step-result-forms` i przypadki `"1`n"`, `"no-hardware:hdcp`n"` oraz `STEP 1B` w self-teście modułu; zdanie o `excluded` w schemacie. Liczby się nie zmieniły: `SELFTEST PASS: 27 cases`, 5 nowych przypadków modułu.
## Plan Change Log

## Review Triage Log

### 2026-12-03 — Review pass
- verdicts: 27 findings — high 0, medium 4, low 17, false 6, maybe-false 0
- findings:
  - `[low]` `[reject]` Blind Hunter: krok 6 daje `STEP 6 PASS`, gdy krok 5 nie uruchomił `--version` (brak exe) — dzisiejszy kod też drukował `PASS 6 ...` na tej ścieżce; plan (Boundaries) wymaga `PASS`, gdy krok nie ma problemów; bez exe kroki 3, 4 i 5 są `FAIL`, więc werdykt jest `FAIL`; zmiana kryterium PASS jest poza intencją
  - `[medium]` `[defer]` Blind Hunter: bieg na fałszywych faktach nie ma przypadków `FAIL` dla kroków 4, 5, 6 — prawda, tylko kroki 1–3 mają przypadek; macierz ma 9 wierszy i AC liczą 27 przypadków, więc dodanie przypadków zmienia liczby planu; dev uruchomił te ścieżki raz w sondzie bez commitu (obie edycje, wynik zgodny); wpis w `deferred`
  - `[false]` `[reject]` Blind Hunter: `steps: step 2 fails` może padać z innego powodu — `$hash` w self-teście to `'ab12' * 16`, tyle samo co fałszywy `GetHash`; krok 2 pada na regule „lower-case hex” (wiersz macierzy: `.sha256` z wielkimi literami)
  - `[low]` `[reject]` Blind Hunter: mapa (`live-only` dla 1, 4, 5; brak pozycji `1b`; krok 6 przez test `dotnet:`; nazwy `selftest:`) — wybory zapisane w Design Notes (auto) 2026-12-03 i w opisie wpisu; podkrok `1b` należy do kroku `1` (AD-22); nazwy `selftest:` są dokładnie nazwami `Assert-Case`; brief nakazuje je zachować
  - `[low]` `[patch]` Blind Hunter: schemat pisze, że wynik pozycji z `excluded` to `excluded`, a linia `STEP` nie zna takiego wyniku — poprawka: zdanie w `tools/coverage-map.schema.md` mówi, że wynik `excluded` daje skrypt żywego biegu, a check drukuje `PASS` albo `FAIL`
  - `[low]` `[reject]` Blind Hunter: lista powodów luźna (`lock`/`locked`/`busy`), pusty powód dozwolony, lista w dwóch miejscach — lista jest z AD-22; pusty powód to decyzja 2 planu (Design Notes); lista w schemacie to opis, nie drugi kod; brak nazwanej szkody
  - `[low]` `[patch]` Blind Hunter: `Write-CouldNotRun` ustawia `$current` lokalnie i działa tylko przez zasięg dynamiczny — poprawka: `Write-MissingSteps -InProgress <krok>` jako parametr; zgrupowane z wierszem „Other findings” Verification Gap
  - `[low]` `[reject]` Blind Hunter: `Get-StepLineProblems` nie sprawdza `$Steps`, brak części przypadków brzegowych, `StartsWith` z kulturą w pomocniku testu — `$Steps` to literał checku; brakujące przypadki (`STEP 1`, podwójna spacja, dodatkowe pola) kończą w „zły kształt” (regex); `'STEP '` jest ASCII, więc kultura nie ma znaczenia; brak nazwanej szkody
  - `[false]` `[reject]` Blind Hunter: linie `STEP` tylko na `Write-Host`, nie w `Note` — AD-22: „skrypt żywego biegu czyta tylko linie `STEP`” z wyjścia checku; `Note` pisze plik dowodu, to inna rzecz
  - `[false]` `[reject]` Blind Hunter: mapa i schemat bez walidatora, `id` dwuznaczne — walidator to test mapy (3.3, poza zakresem: „Bez testu mapy”); `desktop:check-checks-module#<przypadek>` ma prefiks `desktop:`, więc nie koliduje z `<check>#<krok>`
  - `[low]` `[reject]` Blind Hunter: `RunVersion` nie zwalnia obiektu `Process` i na limicie zabija tylko proces główny — to samo robił kod przed zmianą (`Kill()` bez `Dispose`); Boundaries: bez zmiany tego, co krok robi; `--version` nie tworzy procesów potomnych
  - `[low]` `[patch]` Edge Case Hunter: wzór `$` w `Get-StepFieldProblems` przyjmuje `id` lub powód z końcowym LF — poprawka: kotwica `\z` (id i powód), przypadki `"1`n"` i `"no-hardware:hdcp`n"` w self-teście modułu
  - `[low]` `[patch]` Edge Case Hunter: licznik w `Get-StepLineProblems` to hashtable bez rozróżniania wielkości liter, więc `STEP 1B` liczy się jako krok `1b` — poprawka: `Dictionary[string,int]` z `StringComparer.Ordinal`; przypadek `STEP 1B` w `step-line-problems`
  - `[low]` `[reject]` Edge Case Hunter: krok 6 `PASS` bez uruchomienia — jak pierwszy wiersz (ta sama przyczyna)
  - `[low]` `[reject]` Edge Case Hunter: linia z końcowym CR jest uznana za zły kształt — wyjście `6>&1` i `Write-Host` nie dają CR; protokół każe jedną spację i nic więcej; luźniejszy parser złamałby kontrakt formatu
  - `[low]` `[reject]` Edge Case Hunter (claim, low): „bez zmiany tego, co kroki sprawdzają” a krok 6 `PASS` po `FAIL` kroku 5 — jak pierwszy wiersz; dzisiejszy kod miał ten sam wynik kroku 6
  - `[low]` `[reject]` Verification Gap: pozycja `#6` jest `covered` testem tekstu (`CompositionRootStartupOrderTests`), który nie widzi wpisu w logu — decyzja 3 w Design Notes planu (auto) i brief („follow them”); test pilnuje kolejności `--version` przed logiem; skutek ogranicza się do etykiety w mapie; pytanie do Epic Leada w handoffie (`Open`)
  - `[medium]` `[defer]` Verification Gap: żaden przypadek nie psuje kroku 4, 5 ani 6 i nie sprawdza `-Pids`/`-Since` kroku 6 — ta sama przyczyna co drugi wiersz; wpis w `deferred`
  - `[medium]` `[patch]` Verification Gap: prawdziwy szew `New-ReleaseCheckIo` nie jest sprawdzony względem fałszywego — poprawka: `New-FakeIo` rzuca, gdy jego członkowie różnią się od `New-ReleaseCheckIo` albo `-Override` ma nieznanego członka; dev uruchomił też wszystkie bloki prawdziwego szwu (zip z `%TEMP%`, `dotnet --version`) w obu edycjach
  - `[low]` `[patch]` Verification Gap: tylko część powodów z listy ma przypadek dodatni — poprawka: pętla po 9 powodach w `write-step-result-forms` (każdy drukuje się z `NOT-APPLICABLE` i `COULD-NOT-RUN`, każdy rzuca z `PASS` i `FAIL`)
  - `[low]` `[patch]` Verification Gap (inne): `Write-CouldNotRun` i zasięg dynamiczny `$current` — zgrupowane z siódmym wierszem, ta sama poprawka
  - `[false]` `[reject]` Verification Gap (inne): `steps: step 2 fails` nie ćwiczy niezgodności skrótu — wiersz macierzy każe użyć wielkich liter w `.sha256`; niezgodność skrótu ma przypadek `sha256: a hash that is not the real one`
  - `[low]` `[reject]` Intent Alignment: mapa nie ma sprawdzającego jej testu w tym tickecie — test mapy to 3.3 (intencja: „Nie dodaje testu mapy”); parsowanie mapy w 5.1, pwsh i Node uruchomił dev (verify 3)
  - `[medium]` `[patch]` Intent Alignment: prawdziwe bloki szwu i wyjście z `exit` nie są ćwiczone przez test — ta sama poprawka co szew (zgodność członków) i sonda dev; wynik 0/1/2 testują przypadki `steps:` przez `Invoke-ReleaseCheck`
  - `[false]` `[reject]` Intent Alignment: przypadek ujemny testuje licznik na zmienionych kopiach wyjścia, a nie bieg — to wiersz 9 macierzy planu; podwójna linia z biegu jest niemożliwa, bo `-Ledger` rzuca
  - `[low]` `[reject]` Intent Alignment: pozycja `#6` przez `dotnet:` a nie `selftest:` — decyzja 3 Design Notes; AD-22 dopuszcza runner `dotnet`
  - `[false]` `[reject]` Intent Alignment: dodatki poza opisem (`-Ledger`, `schemaVersion`, `run`, `Get-StepLineProblems`) — wszystkie są w planie (Tasks, Design Notes, Boundaries)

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

**Record of the runs (dev stage, ran on ALDER, B760 Pro RS/D4; commit `20eb51307b357040dfe1685c3f4f6b6a084acd3d`; logi w `%TEMP%\mediastation-briefs\`):**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-release-package.ps1 -SelfTest` (5.1) -- exit 0, `SELFTEST PASS: 27 cases`, 9 linii `PASS steps: ...` (`3.2-dev-release-powershell-final.log`).
- `pwsh -NoProfile -File tools/check-release-package.ps1 -SelfTest` -- exit 0, `SELFTEST PASS: 27 cases`, 9 linii `PASS steps: ...` (`3.2-dev-release-pwsh-final.log`).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` (5.1) -- exit 0, `All module cases passed.`, `PASS import`, 4 linie `PASS write-step-result-*` i `PASS step-line-problems`, `NODESKTOP excluded=15` (`3.2-dev-checks-powershell-final.log`).
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- te same wyniki (`3.2-dev-checks-pwsh-final.log`).
- Parsowanie mapy: `pwsh`, `powershell` (5.1) i `node` -- każde exit 0, `items=6 bad=0`. Plik: ASCII, bez BOM.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- exit 0, total 5910, failed 0, skipped 0, bez czerwonych testów (`3.2-dev-test-1.log`; jeden bieg na stan kodu).
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.2-dev` -- exit 0, `DOTNET passed=5910 failed=0 skipped=0 desktopExcluded=110`, `CHECKS runs=14 failed=0 desktopExcluded=30`, `GATE PASS` (`3.2-dev-gate.log`). Bieg czekał na mutex `Local\MediaStation.Gate` (inny bieg bramki go trzymał) i potem poszedł; nie było `FAIL gate-mutex`.
- Żywy bieg `tools/check-release-package.ps1 -Version 0.0.0-test.1`: `not-applicable`, powód `live checks off` (etap weryfikacji też wyłączony).

**Record of the runs po poprawkach przeglądu (dev stage, ran on ALDER, B760 Pro RS/D4; stan kodu = commit `972d695d285a7a5ba8ed29ad0d0db66d35fb20e4`; to jest stan końcowy, bieg powyżej na `20eb513` jest poprzednim stanem kodu):**
- `check-release-package.ps1 -SelfTest` w 5.1 i w pwsh -- oba exit 0, `SELFTEST PASS: 27 cases` (`3.2-dev-release-powershell-final2.log`, `3.2-dev-release-pwsh-final2.log`).
- `check-checks-module.ps1 -NoDesktop` w 5.1 i w pwsh -- oba exit 0, `All module cases passed.` (`3.2-dev-checks-powershell-final2.log`, `3.2-dev-checks-pwsh-final2.log`).
- Sonda ścieżek `FAIL` kroków 4–6 (bez commitu, obie edycje, fałszywy szew): zły `ProductVersion`, zły `FileVersion`, `FileVersion` nie liczba, limit `--version`, kod wyjścia 3, zły stdout, problem z logiem, wyjątek `Expand`, brak exe -- w każdym przypadku oczekiwane linie `STEP` i kod 1 (`3.2-dev-fail-probe.ps1`).
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- exit 0, total 5910, failed 0, skipped 0, bez czerwonych testów (`3.2-dev-test-2.log`).
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.2-dev-2` -- exit 0, `DOTNET passed=5910 failed=0 skipped=0 desktopExcluded=110`, `CHECKS runs=14 failed=0 desktopExcluded=30`, `GATE PASS` (`3.2-dev-gate-2.log`; świeży `-Ref`, bo `3.2-dev` zużył pierwszy bieg). Bieg czekał na mutex `Local\MediaStation.Gate` i poszedł; nie było `FAIL gate-mutex`.

## Auto Run Result

Status: built. Etap dev (bmad-build-auto, `3.2 full`, review `thorough`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `f908a10bc49c23217897f1f2d53ff14963285c42`, końcowy commit kodu `972d695d285a7a5ba8ed29ad0d0db66d35fb20e4` (pierwszy commit kodu `20eb51307b357040dfe1685c3f4f6b6a084acd3d`).

**Zmiana:** moduł ma `Write-StepResult` (linia `STEP`, zamknięta lista powodów, opcjonalny `-Ledger`) i `Get-StepLineProblems` (licznik linii względem `$Steps`); `check-release-package.ps1` deklaruje `$Steps`, drukuje jedną linię `STEP` na krok w każdej ścieżce biegu (bieg żywy jest w `Invoke-ReleaseCheck` z szwem `-Io`), a jego self-test ma 9 przypadków `steps: ...` na fałszywych faktach (27 przypadków razem); `tools/coverage-map.json` ma 6 pozycji `check-release-package#1..6`; `tools/coverage-map.schema.md` opisuje schemat.

**Pliki:** `tools/MediaStation.Checks.psm1` (dwie funkcje publiczne, jedna prywatna, eksport), `tools/check-checks-module.ps1` (`$moved`, 5 przypadków, nagłówek), `tools/check-release-package.ps1` (`$Steps`, szew, `Invoke-ReleaseCheck`, 9 przypadków, nagłówek), `tools/coverage-map.json` (nowy), `tools/coverage-map.schema.md` (nowy), plan.

**Przegląd (thorough, 4 soczewki):** 27 ustaleń: high 0, medium 4, low 17, false 6. Poprawione (patch): 6 wpisów (1 medium: zgodność szwu fałszywego z prawdziwym; 5 low: kotwica `\z`, wielkość liter w liczniku, `Write-MissingSteps -InProgress`, pętla po powodach, zdanie o `excluded` w schemacie). Odroczone (defer): 1 wpis medium (przypadki `FAIL` kroków 4–6 w self-teście checku; w `deferred`). Odrzucone: wszystkie pozostałe, z powodem w `## Review Triage Log` (m.in. krok 6 `PASS` bez uruchomienia: zgodne z dzisiejszym kodem; pozycja `#6` przez test `dotnet:`: decyzja 3 Design Notes).

**Weryfikacja:** self-testy checku i modułu w 5.1 i pwsh, parsowanie mapy w 5.1, pwsh i Node, `dotnet test` (5910 zielonych, 0 pominiętych) i bramka (`GATE PASS`) na końcowym stanie kodu; polecenia, kody wyjścia, commity i logi są w `## Verification`. Żywy bieg checku: `not-applicable`, powód `live checks off`.

**Follow-up review:** `followup_review_recommended: false`. Poprawki: 1 medium, 5 low, 0 high.

**Ryzyka resztkowe:** prawdziwy szew `New-ReleaseCheckIo` biegł tylko w sondzie na zipie z `%TEMP%` i na `dotnet --version`, a nie na prawdziwej paczce (live checks off): pierwszy żywy bieg `check-release-package.ps1 -Version ...` w żywym biegu epiki jest jego pierwszym pełnym użyciem. Pozycja `#6` mapy jest `covered` testem tekstu, który nie widzi wpisu w logu (decyzja 3 planu): Epic Lead może ją zmienić na `live-only` w 3.3. Przypadki `FAIL` kroków 4–6 nie mają stałego testu (wpis `deferred`).