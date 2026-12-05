---
title: 'Strażnik L0: każdy żywy check ma $Steps, mapa ma wszystkie pozycje'
type: feature
ticket: 22
created: '2026-12-05'
status: built
baseline_revision: 'dfde13f5218e60b66c39b0c1b22f3165c5677026'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: ['{project-root}/tools/coverage-map.schema.md']
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** Test mapy (`tools/test-coverage-map.ps1`) czyta dziś tylko checki, które mają `$Steps`: check bez `$Steps` pomija bez linii (`$withoutSteps`, linia 791), nie sprawdza wywołania `Write-StepResult` dla każdego kroku, nie zna `$ExcludedSteps`, `Set-Variable` ani przypisań `$steps` poza deklaracją i nie wie, które checki są czyste. Self-test 6 checków browserhosta nie liczy linii `STEP` funkcją `Get-StepLineProblems`. Bez tego Done when 1, 3, 4 i 7 epiki nie mają strażnika.

**Approach:** Test mapy przechodzi na tryb ścisły (AD-22, strażnik L0 na AST, w tym samym parsowaniu pliku): czyste checki to wiersze `$pureCheckTable` z `tools/run-gates.ps1`, każdy inny `tools/check-*.ps1` to żywy check z regułami poniżej. Sześć checków browserhosta dostaje `Get-StepLineProblems` w istniejących przypadkach `steps:`, `check-browserhost-e2e` dostaje inną nazwę zmiennej lokalnej. DW-431, DW-433, DW-435 i DW-440 dostają linie `Update`, a test prawdziwego `-Restore` `check-home-s10` idzie do nowego wpisu DW.

## Boundaries & Constraints

**Always:**
- Kod, komentarze, wyjście skryptów i schemat po angielsku, ASD-STE100, tylko ASCII; `.ps1`, `.cs`, schemat: bez BOM, CRLF. `deferred-work.md`: UTF-8 bez BOM, LF, po polsku, kończy się `\n`. Skrypty działają w Windows PowerShell 5.1 i w pwsh 7.
- Nazwa `ExcludedSteps` w kodzie (reguła, self-test) jest zbudowana z dwóch części (`'Excluded' + 'Steps'`, jak `check-dpad-verdict.ps1:196`), więc `grep -rn ExcludedSteps tools` trafia tylko w komentarze i w dokumenty `.md`.
- **`tools/test-coverage-map.ps1` — lista czystych checków:** przed pętlą plików skrypt parsuje `<ToolsDir>\run-gates.ps1` (AST, nie uruchamia go) i czyta jedno przypisanie najwyższego poziomu `$pureCheckTable = @(...)`: każdy element to `[pscustomobject]@{ ... }` z kluczem `Check` o wartości stałego łańcucha. Problemy (`<where>` = `map`), każdy wyłącza reguły „żywy/czysty” w tym biegu (bez kaskady 35 linii), stare reguły biegną dalej:
  - `FAIL map: the gate script <path> does not exist; the pure checks are the rows of its $pureCheckTable`
  - `FAIL map: the gate script <path> has a syntax error: <message>`
  - `FAIL map: the gate script <path> has no literal $pureCheckTable at the top level (one assignment of @(...) of [pscustomobject]@{ Check = '<check>'; ... } rows with a constant Check)` (brak, dwa przypisania, element bez stałego `Check`).
  - Wiersz bez pliku: `FAIL <check>: the pure check is a row of $pureCheckTable but tools/<check>.ps1 does not exist` (po pętli plików, w kolejności tabeli).
- **Reguły żywego checku** (plik `check-*.ps1` o dobrej nazwie, bez wiersza w tabeli; ten sam AST co `$Steps`, jeden `ParseFile` na plik; plik z błędem składni dostaje tylko dzisiejszą linię błędu):
  - brak przypisania `$Steps` na najwyższym poziomie: `FAIL <check>: a live check must assign $Steps at the top level (the pure checks are the rows of $pureCheckTable in tools/run-gates.ps1)`. Zła deklaracja (dwa razy, nie literał, pusta) daje tylko dzisiejsze linie.
  - wywołanie `Set-Variable`, `New-Variable` (także `sv`, `set`, `nv`; nazwa bez wielkości liter) z nazwą `Steps` (stały łańcuch w `-Name`, `-Name:` albo pierwszy argument pozycyjny): `FAIL <check>: line <n> sets the variable Steps with <command>; a live check declares its steps only in the literal $Steps`.
  - każde przypisanie (także `+=`, z typem, z przedrostkiem `script:`, `global:`, `local:`, `private:`, nazwa bez wielkości liter) zmiennej `Steps`, które nie jest instrukcją najwyższego poziomu: `FAIL <check>: line <n> assigns $Steps again (in a function, a script block or a statement block); a live check assigns $Steps only in its declaration`. Parametr funkcji `$Steps` i zmienna pętli `foreach` nie są przypisaniem.
  - każdy krok z dobrej deklaracji ma w pliku co najmniej jedno wywołanie `Write-StepResult` z id tego kroku jako stałym łańcuchem (dowolny cudzysłów albo słowo nagie) w `-Id`, `-Id:` albo, bez parametru `-Id`, w pierwszym argumencie pozycyjnym; porównanie ordinalne; wywołanie z id w zmiennej się nie liczy. Inaczej: `FAIL <check>#<step>: the step has no call Write-StepResult -Id '<step>' in tools/<check>.ps1` (kroki w kolejności deklaracji).
  - check z parametrem skryptu `SelfTest` (blok `param` najwyższego poziomu, nazwa bez wielkości liter) ma wywołanie `Get-StepLineProblems` z parametrami `-Lines` i `-Steps` w swoim pliku albo w jednym z plików `check-*.ps1` z ToolsDir, które podaje stała lista `-Scripts @('<plik>.ps1', ...)` dowolnego wywołania w checku (wywołanie `run-check-selftests.ps1`: `check-netflix-dpad` → `check-dpad-verdict.ps1`, `check-osk-netflix` → `check-run-entries.ps1`). Inaczej: `FAIL <check>: the check has -SelfTest but no case counts its STEP lines (no call of Get-StepLineProblems with -Lines and -Steps in the check or in a script of its -Scripts list)`.
- **Reguła czystego checku:** przypisanie `$Steps` na najwyższym poziomie: `FAIL <check>: a pure check (a row of $pureCheckTable) must not assign $Steps at the top level`; jego kroki nie wchodzą do bijekcji (jak `$skipped`). `Set-Variable` i przypisania w funkcjach są w czystym checku dozwolone (`check-dpad-verdict.ps1:186`, `check-run-entries`).
- **Reguła każdego checku (żywego i czystego):** zmienna `ExcludedSteps` (`VariableExpressionAst`, każdy przedrostek, bez wielkości liter) albo `Set-Variable`/`New-Variable` tej nazwy: `FAIL <check>: line <n> uses the variable $ExcludedSteps; the map is the only owner of an exclusion (the field excluded, AD-22)`. Komentarz i tekst w łańcuchu nie są zmienną.
- Kolejność linii jednego checku: dzisiejsze linie deklaracji `$Steps` i `$desktopCases`, potem `ExcludedSteps`, `Set-Variable`, przypisania (w kolejności linii), brak `$Steps` albo `$Steps` w czystym checku, `-SelfTest`; linie `<check>#<step>` bez wywołania po bijekcji kroków. Linie `map` z tabeli przed liniami plików. Bijekcja kroków, klas i przypadków bez zmian; pozycja kroku żywego checku bez `$Steps` dalej daje `the item has no step in a $Steps declaration`.
- `gap` z `owner` i `reason`, `excluded` z `DW-<n>` i linia `MAP` zostają jak są (od 3.3; `Get-ItemProblems` 123–169); `gap` większe od 0 nie jest FAIL.
- **Self-test mapy** (`Invoke-SelfTest`): fixture `$fake` dostaje po jednym `Write-StepResult -Id '<k>' -Result PASS` dla kroków 1–6 (pomocnik, np. `$calls`), `$oneStep` i każdy inny tekst fixture z dobrą deklaracją `$Steps` dostają wywołania dla swoich kroków, tak że dzisiejsze przypadki mają ten sam kod i te same `Fail`, poza czterema z tabeli „zmienione”. Przypadek fixture dostaje w `<case>\tools` plik `run-gates.ps1` z `$pureCheckTable` z wierszami klucza `Pure` (domyślnie pusta lista `@()`); klucz `GateText` daje cały tekst tego pliku, `NoGate` go pomija. Klucz `TextOf = @{ '<where>' = '<text>' }` zmienia `Text` dla jednego miejsca. Przypadki `copy` i `text` czytają prawdziwy `tools\` (z prawdziwym `run-gates.ps1`).
- **Sześć checków browserhosta** (`adopt`, `cdp-reset`, `errors`, `reconnect`, `restart`, `tracer`): w istniejącym przypadku `steps: ...` (ten sam bieg dziecka) warunek PASS dostaje `@(Get-StepLineProblems -Lines <wyjście dziecka> -Steps $Steps).Count -eq 0`, a detal FAIL listę tych problemów. Liczba przypadków i to, co dziś sprawdzają, bez zmian.
- **`tools/check-browserhost-e2e.ps1`:** zmienna lokalna `$steps` w bloku `test` wiersza `R-restart` (285–295) dostaje nazwę `$transitions`; tekst problemu bez zmian.
- **`tools/check-dpad-verdict.ps1`:** komentarz 184–185 mówi, że test mapy w trybie ścisłym zabrania czystemu checkowi przypisania `$Steps` na najwyższym poziomie i dopuszcza `Set-Variable` (3.22).
- **`tools/coverage-map.schema.md`:** zdanie „does not check yet ... ticket 3.22” (sekcja „The STEP line”, ok. linia 120) i nawias o zmiennej lokalnej `$steps` (ok. 114) opisują reguły tego ticketu; nowa sekcja „Live and pure checks (ticket 3.22)” po „The STEP line”: źródło listy czystych checków, reguły i teksty FAIL z Always. Nagłówek `test-coverage-map.ps1`: linie 15–17 i 31 („Not checked yet”) opisują tryb ścisły; „Not checked yet” znika albo nie wymienia 3.22.
- **`tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs`:** `MinimumCases` 118 → 141, komentarz „ticket 3.22: 23 for the live and pure checks (strict mode), four cases of 3.3 changed in place”.
- **`_bmad-output/initiative-mediastation-mvp/deferred-work.md`:** linie `Update 2026-12-05 (auto), Dev 3.22, ran on <maszyna>: ...` pod DW-431, DW-433, DW-435, DW-440 (treść w Design Notes), status każdego `open`; nowy wpis `### DW-NEW-3.22-1: ...` (test prawdziwego `-Restore` `check-home-s10`, treść w Design Notes) na końcu pliku, w formacie wpisu DW-432.

**Never:**
- Bez zmiany tego, co kroki checków robią i sprawdzają (kod wyjścia, działania na aplikacji, kryteria PASS, linie `STEP` żywej ścieżki); bez poprawki DW-433, DW-435, DW-440 w kodzie checków (zmieniają kod wyjścia albo wynik kroku); bez szwu `-Io` i bez zmiany `check-home-s10.ps1`.
- Bez nowego kroku bramki, nowego pliku w `tools/`, nowego testu xUnit poza `MinimumCases`; bez zmiany `tools/run-gates.ps1`, `tools/MediaStation.Checks.psm1`, `tools/coverage-map.json`, `src/`, `web/`, `AGENTS.md`, architektury, `.github/`.
- Bez naprawy DW-429, DW-430, DW-432; bez pól `tracker_id`/`remote` i narzędzi trackera.
- Bez żywego checku, aplikacji, Edge z oknem, konta Netflix i testów `Desktop` (tylko `--filter "Category!=Desktop"`): live checks off.

## I/O & Edge-Case Matrix

**Mapa — zmienione przypadki** (`test-coverage-map.ps1 -SelfTest`; `fake` = `$fake` z wywołaniami; `nosteps` = `$noSteps`; `Fail` = jedyne miejsca linii FAIL):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `live-check-without-steps` (było `check-without-steps-needs-no-item`) | `check-fake` = fake, `check-nosteps` = nosteps, mapa fixture | kod 1, `Fail` = `check-nosteps`, `a live check must assign $Steps` | FAIL przypadku |
| `item-of-check-without-steps` | jak dziś, `Pure` = `check-nosteps` | kod 1, `Fail` = `check-nosteps#1`, `has no step in a $Steps declaration` | jw. |
| `steps-only-in-function` | `function Get-X { $Steps = @('1') }`, mapa jednej pozycji | kod 1, `Fail` = `check-fake` (`must assign $Steps`) i `check-fake#1` (`has no step`) | jw. |
| `steps-assigned-in-function` (było `steps-local-in-function`) | `function Get-X { $steps = @(1, 2) }` + fake | kod 1, `Fail` = `check-fake`, `assigns $Steps again` | jw. |

**Mapa — nowe przypadki** (23, wszystkie `fixture`, mapa `$fixtureMap`, o ile nie napisano inaczej; `pure` = plik `check-pure.ps1` z `Pure` = `check-pure`; `<nazwa>` = `ExcludedSteps`, w kodzie self-testu zbudowane z dwóch części):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `pure-check-without-steps-needs-no-item` | fake, `check-nosteps` = nosteps, `Pure` = `check-nosteps` | kod 0, bez FAIL | FAIL przypadku |
| `pure-check-with-steps` | fake, pure = `$Steps = @('1')` + wywołanie | kod 1, `Fail` = `check-pure`, `must not assign $Steps` | jw. |
| `pure-row-without-file` | fake, `Pure` = `check-gone` | kod 1, `Fail` = `check-gone`, `does not exist` | jw. |
| `no-gate-script` | fake, `NoGate` | kod 1, `Fail` = `map`, `does not exist; the pure checks` | jw. |
| `no-pure-table` | fake, `GateText` = `$otherTable = @()` | kod 1, `Fail` = `map`, `has no literal $pureCheckTable` | jw. |
| `pure-table-not-literal` | fake, `GateText` = `$x = 'check-a'` i `$pureCheckTable = @([pscustomobject]@{ Check = $x })` | kod 1, `Fail` = `map`, jw. | jw. |
| `gate-script-syntax-error` | fake, `GateText` = `$pureCheckTable = @(` | kod 1, `Fail` = `map`, `has a syntax error` | jw. |
| `step-without-call` | fake bez wywołania kroku `3` | kod 1, `Fail` = `check-fake#3`, `has no call Write-StepResult -Id '3'` | jw. |
| `step-call-with-variable-only` | jw. plus `foreach ($s in $Steps) { Write-StepResult -Id $s -Result PASS }` | kod 1, `Fail` = `check-fake#3` | jw. |
| `step-call-forms` | `$Steps` jak fake; krok 1: `function W { Write-StepResult -Id:'1' -Result PASS }`; krok 2: `Write-StepResult '2' PASS`; krok 3: `Write-StepResult -Result PASS -Id "3"`; kroki 4–6 jak fake | kod 0, bez FAIL | jw. |
| `step-call-case-differs` | `$Steps = @('a')`, `Write-StepResult -Id 'A' -Result PASS`; mapa `check-fake#a` covered | kod 1, `Fail` = `check-fake#a`, `has no call` | jw. |
| `excluded-steps-in-live-check` | fake + `$<nazwa> = @()` | kod 1, `Fail` = `check-fake`, `uses the variable $ExcludedSteps` | jw. |
| `excluded-steps-read-in-pure-check` | fake, pure = `if ($script:<nazwa>) { }` | kod 1, `Fail` = `check-pure`, jw. | jw. |
| `excluded-steps-in-comment-and-string` | fake + komentarz z `$<nazwa>`, `$n = 'Excluded' + 'Steps'`, łańcuch w apostrofach z `$<nazwa>` | kod 0, bez FAIL | jw. |
| `set-variable-steps-in-live-check` | fake + `Set-Variable -Name 'Steps' -Scope Script -Value @('1')` | kod 1, `Fail` = `check-fake`, `sets the variable Steps with Set-Variable` | jw. |
| `new-variable-steps-positional` | fake + `New-Variable Steps @('1')` | kod 1, `Fail` = `check-fake`, `sets the variable Steps with New-Variable` | jw. |
| `set-variable-steps-in-pure-check` | fake, pure = `Set-Variable -Name 'Steps' -Scope Script -Value @('1')` | kod 0, bez FAIL | jw. |
| `steps-assigned-in-statement-block` | fake + `if ($true) { $script:steps += @('7') }` | kod 1, `Fail` = `check-fake`, `assigns $Steps again` | jw. |
| `steps-parameter-in-function` | fake + `function F([string[]]$Steps) { $Steps.Count }` | kod 0, bez FAIL | jw. |
| `selftest-without-step-line-case` | `param([switch]$SelfTest)` + fake | kod 1, `Fail` = `check-fake`, `no case counts its STEP lines` | jw. |
| `selftest-with-step-line-case` | jw. plus `if ($SelfTest) { $p = Get-StepLineProblems -Lines @() -Steps $Steps }` | kod 0, bez FAIL | jw. |
| `selftest-delegated` | `check-fake`: `param([switch]$SelfTest)` + fake + `& (Join-Path $PSScriptRoot 'run-check-selftests.ps1') -Check 'check-fake' -Scripts @('check-helper.ps1')`; `check-helper.ps1` (`Pure`) z `Get-StepLineProblems -Lines @() -Steps @('1')` | kod 0, bez FAIL | jw. |
| `selftest-delegated-without-case` | jak `selftest-delegated`, `check-helper.ps1` bez `Get-StepLineProblems` | kod 1, `Fail` = `check-fake`, `no case counts its STEP lines` | jw. |

</intent-contract>

## Code Map

Numery linii na `dfde13f5218e60b66c39b0c1b22f3165c5677026`. Maszyna planu: ALDER (B760 Pro RS/D4, Windows 11 Home).

- `tools/test-coverage-map.ps1` (1187 linii, CRLF, ASCII): nagłówek 1–78 (reguły kroków 15–17, „Not checked yet” 31, „A gap ... is not a problem” 51); parametry 79–85 (`-ToolsDir` = folder checków, domyślnie folder skryptu); wzorce 92–115; `Get-ItemProblems` 123–169 (już: `a gap item needs an owner` 160, `excluded must be DW-<n>` 161); `Read-TopLevelList` 171–230 (wzór czytania literału i przedrostków; nie widzi `Set-Variable`); `Get-CheckDeclarations` 232–246 (jeden `ParseFile`; tu dochodzi AST dla nowych reguł — zwrócić AST albo wynik reguł); `Get-CoverageMapReport` ok. 692–849: pętla plików 780–795 (`$withoutSteps` 769/791 dziś nieużywany — tu reguła „żywy bez `$Steps`”), bijekcja kroków 796–810, klas 811–827, przypadków 828–843, linie wyjścia 844–848; `Invoke-SelfTest` 893–1184: fixture 906–912 (`$fixtureItems`, `$fake`, `$noSteps`, `$oneStep`), przypadki od ok. 951 (`gap-without-owner` 955, `check-without-steps-needs-no-item` 973, `item-of-check-without-steps` 974, `steps-local-in-function` 1010, `steps-only-in-function` 1011), zapis plików fixture 1109–1112, asercje 1151–1169.
- `tools/run-gates.ps1`: `$pureCheckTable` 180–190 (`[pscustomobject]@{ Check = '<check>'; Args = '...' }`, 7 wierszy: `check-checks-module`, `check-run-entries`, `check-dpad-verdict`, `check-watch-keys-prompt`, `check-dpad-title-steps`, `check-dpad-login-step`, `check-log-append`); wiersz `coverage-map` 163 (bez `-ToolsDir`). Tylko czytany.
- `tools/MediaStation.Checks.psm1`: `Write-StepResult` 1599–1612 (`-Id` pierwszy parametr; nie zna `$Steps`), `Get-StepLineProblems` 1614–1637 (`-Lines`, `-Steps`; pomija linie bez `STEP `). Tylko czytany.
- 28 żywych checków: każdy ma jedno `$Steps = @(...)` na najwyższym poziomie i dla każdego kroku literalne `Write-StepResult -Id '<id>'` (przegląd planu); `Get-StepLineProblems -Lines ... -Steps $Steps` mają: audio-tiles, browserhost-e2e, foreground-report, home-s10, hotfix-driver, install, moonlight-host, moonlight-return, native-tracer, netflix-pause, netflix-preflight, netflix-screens, release-package, shell-long-title, smoke, supervise, update; przez `-Scripts`: netflix-dpad (153: `check-dpad-verdict.ps1`, ma 444/691/731), osk-netflix (239: `check-run-entries.ps1`, ma 787); bez `-SelfTest`: browserhost-action, browserhost-reload, netflix-playback. Parametry funkcji `$Steps`: home-s10 718, osk-netflix 381, smoke 416 (dozwolone).
- Sześć checków bez `Get-StepLineProblems` (przypadek `steps:` z biegiem dziecka, porównanie z `@($Steps | ForEach-Object { "STEP $_ COULD-NOT-RUN" })`): `check-browserhost-tracer.ps1` (`Invoke-Case`, warunek ok. 190), `-adopt` (ok. 971–992), `-cdp-reset` (206–222, `$assert`), `-errors` (ok. 379–406), `-reconnect` (176–203), `-restart` (ok. 376–403). Każdy importuje moduł (`Import-Module ... MediaStation.Checks.psm1`).
- `tools/check-browserhost-e2e.ps1` 282–296: wiersz `R-restart`, `$steps` 285–294.
- `tools/check-dpad-verdict.ps1` 180–196: `$dpadStepList` 183, `Set-Variable` 186, komentarz 184–185, nazwa z dwóch części 196.
- `tools/coverage-map.schema.md` (120 linii, CRLF): sekcja „The STEP line” 112–120.
- `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs` (293 linie): komentarz 19–21, `MinimumCases` 22; testy na prawdziwym `tools\` (bieg na mapie repo, mapa z gap bez owner) dostają tryb ścisły bez zmiany.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (LF, ostatni numer DW-442): DW-431 4683, DW-433 4701, DW-435 4710, DW-440 4755; wzór wpisu DW-432 4692–4699; zamknięty wpis ma linię `Update <data> (auto): ...` po `status:`.
- Plan 3.19 (`story-kroki-i-mapa-check-home-s10-needsperson-plan.md`, frontmatter `deferred`, 19–25): zaległość „no test runs the real `-Restore` path to its end”.

## Tasks & Acceptance

**Execution:**
- [x] `tools/test-coverage-map.ps1` -- lista czystych checków z `$pureCheckTable`, reguły żywego, czystego i każdego checku, linie FAIL z Always, nagłówek; self-test: wywołania w fixture, klucze `Pure`/`GateText`/`NoGate`/`TextOf`, 4 zmienione i 23 nowe przypadki z I/O Matrix -- AD-22 (strażnik L0), ticket verify (1)–(3).
- [x] `tools/check-browserhost-adopt.ps1`, `-cdp-reset.ps1`, `-errors.ps1`, `-reconnect.ps1`, `-restart.ps1`, `-tracer.ps1` -- `Get-StepLineProblems` w przypadku `steps:` -- AD-22 („jedna linia `STEP` na krok”), reguła `-SelfTest`.
- [x] `tools/check-browserhost-e2e.ps1` -- `$steps` → `$transitions` w `R-restart` -- reguła przypisania `$Steps` (lint z 3.8, DW-431).
- [x] `tools/check-dpad-verdict.ps1` -- komentarz 184–185 -- tryb ścisły.
- [x] `tools/coverage-map.schema.md` -- sekcja „Live and pure checks (ticket 3.22)”, „The STEP line” -- schemat mówi, co test sprawdza.
- [x] `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs` -- `MinimumCases` 141 i komentarz -- nikt nie usunie przypadku bez czerwieni.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- 4 linie `Update`, wpis `DW-NEW-3.22-1` -- decyzje carry-over.
- [x] Ten plan -- liczby „po”, lista `gap` z właścicielami, zapis poleceń z kodem wyjścia i commitem, bramka -- dowód.

**Acceptance Criteria:**
- Given gałąź z tą zmianą, when `tools/test-coverage-map.ps1 -InventoryDir %TEMP%\mediastation-briefs\3.21-merge-gate\inventory` biegnie w pwsh i w 5.1, then exit 0, `MAP covered=2 live-only=252 gap=31`, `MAPTEST PASS`, zero linii FAIL (28 żywych checków i 7 czystych przechodzą w trybie ścisłym; brak pozycji bez statusu).
- Given ta sama gałąź, when `tools/test-coverage-map.ps1 -SelfTest` biegnie w pwsh i w 5.1, then exit 0, `SELFTEST PASS: 141 cases`, `PASS` dla każdego przypadku z I/O Matrix (także `gap-without-owner`), brak `PASS check-without-steps-needs-no-item` i `PASS steps-local-in-function`.
- Given kopia `tools\` w folderze tymczasowym (mapa repo, inwentarz `3.21-merge-gate`, `-ToolsDir` i `-MapPath` kopii), when w kopii (a) z `check-browserhost-reload.ps1` znika wywołanie `Write-StepResult -Id '2'`, (b) `check-smoke.ps1` dostaje na najwyższym poziomie `$<ExcludedSteps> = @()`, (c) `check-update.ps1` ma `$StepList =` w miejscu `$Steps =`, (d) z `check-browserhost-tracer.ps1` znika wywołanie `Get-StepLineProblems`, (e) `check-browserhost-e2e.ps1` ma znów `$steps` w `R-restart`, (f) wiersz `check-log-append` znika z `$pureCheckTable` kopii `run-gates.ps1` — każda mutacja osobno na świeżej kopii — then każda daje exit 1 i linie FAIL tylko tego checku (i jego pozycji), wśród nich: (a) `check-browserhost-reload#2: the step has no call`, (b) `check-smoke: ... $ExcludedSteps`, (c) `check-update: a live check must assign $Steps` i `check-update#<krok>: the item has no step` dla każdej pozycji, (d) `check-browserhost-tracer: ... no case counts its STEP lines`, (e) `check-browserhost-e2e: line <n> assigns $Steps again`, (f) `check-log-append: a live check must assign $Steps`; kopia bez mutacji: exit 0; foldery usunięte.
- Given ta sama gałąź, when `-SelfTest` sześciu checków browserhosta, `check-browserhost-e2e.ps1` i `check-dpad-verdict.ps1` biegnie w pwsh i w 5.1, then exit 0, linia końcowa „wszystko przeszło” danego skryptu, zero `CASE FAIL` i te same nazwy linii `CASE PASS` co bieg tego samego polecenia na `dfde13f` (dev uruchamia go raz przed pierwszą zmianą kodu i zapisuje log).
- Given ta sama gałąź, when `git grep -n ExcludedSteps -- tools`, then trafienia są tylko w komentarzach `.ps1` i w plikach `.md` (plan wypisuje każde).
- Given ta sama gałąź, when sprawdzić bajty zmienionych plików, then `.ps1`, `.cs` i schemat bez BOM, CRLF, tylko ASCII; `deferred-work.md` bez BOM, LF, kończy się `\n`; when `git diff dfde13f5218e60b66c39b0c1b22f3165c5677026 --stat`, then zmienione są tylko pliki z Tasks i ten plan.
- Given biegi z AC 1 i 2, when porównać czas z biegami planu (test mapy 8,0 s pwsh; `-SelfTest` mapy 41,2 s pwsh, 53,5 s 5.1, oba pod obciążeniem maszyny), then wzrost jest zapisany; wzrost ponad 3 s na bieg testu mapy i ponad 15 s na `-SelfTest` mapy plan zapisuje dla Epic Leada (nie porażka ticketu).
- Given ta sama gałąź po ostatnim commicie kodu, when bramka biegnie raz ze świeżym `-Ref` (z PowerShell), then `GATE PASS`, `PASS coverage-map`, `MAP covered=2 live-only=252 gap=31`, `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=14`, `RUNNER check passed=1348 failed=0 skipped=30`, `RUNNER selftest passed=5120 failed=0 skipped=0`, `DOTNET passed=6168 failed=0 skipped=0 desktopExcluded=110`, `CoverageMapTestScriptTests` zielone w `dotnet.jsonl`. `FAIL gate-mutex` albo istniejący folder: nowy `-Ref`. Gdy `master` zmienił liczby, plan zapisuje różnicę z powodem.

## Implementation Notes

Dev 3.22, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), 2026-12-05 (auto), baza `dfde13f5218e60b66c39b0c1b22f3165c5677026`. Commity kodu: `558c91aaa9714fd2e6a49f5c8d43f6427a081328` (reguły, sześć checków, e2e, schemat, xUnit), `5f954db7a98c89d8f9bbfeab7f9df4c7a588937b` (poprawki z przeglądu). Commity `deferred-work.md`: `ecd4768b8a19f0c3276aecb757e55e6c89dd21d0`, `e06dcdb1d5b59a7aa058440fde175e3630dc199f`.

- `tools/test-coverage-map.ps1` (AD-22, strażnik L0, w teście mapy; nowe funkcje `Read-CheckFile`, `Read-PureChecks`, `Get-VariableCommandNames`, `Get-StepResultId`, `Get-ConstantId`, `Get-ParameterValueNode`, `Get-ConstantStrings`, `Test-NamePrefix`):
  - Jeden `ParseFile` i jeden przegląd `FindAll` (zmienne, przypisania, polecenia) na plik; wynik analizy ma cache po ścieżce, długości i czasie pliku (`$checkAnalysisCache`), więc przypadki `copy` i `text` self-testu nie parsują `tools\` od nowa. Cache skraca `-SelfTest` o 17 s (pwsh) i 21 s (5.1), a bieg testu mapy na repo kosztuje +1,9 s (pomiary niżej).
  - Lista czystych checków z `$pureCheckTable` w `run-gates.ps1` folderu checków (AST). Problem z tym plikiem to jedna linia `FAIL map: ...` i wyłączenie reguł żywego i czystego checku w tym biegu; reguła `ExcludedSteps` biegnie zawsze. Gdy folder checków nie istnieje, nie ma linii o skrypcie bramki (jest tylko dzisiejsza linia o folderze).
  - Czysty check z przypisaniem `$Steps` na najwyższym poziomie trafia do `$skipped` i znika z `$declared` (jego kroki nie wchodzą do bijekcji).
  - Nazwy parametrów w poleceniach (`-Name`, `-Id`, `-Lines`, `-Steps`) czytam jako prefiksy bez wielkości liter, jak PowerShell; `-Scripts` tylko dokładnie. Wartość parametru, który bierze wartość (np. `-Scope Script`), nie jest pierwszym argumentem pozycyjnym.
  - Przypisanie `$Steps` po lewej stronie listy (`$a, $Steps = ...`) na najwyższym poziomie też jest „drugim przypisaniem” (deklaracja to tylko zwykła zmienna po lewej).
- Self-test: `$calls`, `$fakeCalls`; fixture `$fake`, `$oneStep` i inne dobre deklaracje mają wywołania `Write-StepResult`; klucze `Pure`, `GateText`, `NoGate`, `TextOf`; 4 przypadki zmienione i 23 nowe z I/O Matrix (razem 141). Po przeglądzie wzmocniłem istniejące przypadki bez zmiany ich liczby (dodatkowe linie wejścia i `Has` z numerami linii): `step-call-forms` (id po parametrze z wartością, liczba jako id), `set-variable-steps-in-live-check` (`-Scope Script Steps`, `sv -Name:Steps`), `steps-assigned-in-statement-block` (`$global:`, `$a, $Steps =`), `excluded-steps-in-live-check` (zmienna w łańcuchu w cudzysłowie), `no-gate-script` i `no-pure-table` (check bez `$Steps` obok: bez kaskady linii). Trzy mutacje kodu (pominięcie wartości parametru, brak liczby jako id, pusty zbiór czystych checków po problemie bramki) czerwienią te przypadki.
- Sześć checków browserhosta: `$lineProblems = @(Get-StepLineProblems -Lines <wyjście dziecka> -Steps $Steps)` w przypadku `steps:`; warunek PASS ma `-and $lineProblems.Count -eq 0`, detal FAIL listę problemów (`adopt` i `cdp-reset` w swojej formie `Assert-Case` / `& $assert`). Liczba przypadków bez zmian.
- `check-browserhost-e2e.ps1`: `$steps` → `$transitions` w wierszu `R-restart` (285–295). Ten plik ma w drzewie roboczym zakończenia linii LF, tak samo jak na `dfde13f` (jedyny z 35 checków); nie zmieniałem ich, żeby diff został o 16 linii.
- `check-dpad-verdict.ps1`: komentarz 184–186 opisuje tryb ścisły. `coverage-map.schema.md`: sekcja „Live and pure checks (ticket 3.22)” i poprawione zdania w „The STEP line”. `CoverageMapTestScriptTests.cs`: `MinimumCases` 141 i komentarz.
- `deferred-work.md`: linie `Update` pod DW-431, DW-433, DW-435, DW-440 (status `open`) i wpis `DW-NEW-3.22-1` na końcu (format DW-432).
- Zaskoczenia: (1) pierwszy bieg bramki (`-Ref 3.22-dev-1`) czekał na mutex, który trzymała bramka innej sesji; przerwałem go (`taskkill`), bo przegląd wymagał zmiany kodu, więc folder `3.22-dev-1-gate` jest z przerwanego biegu i bez wyniku. Bramka na końcowym kodzie: `-Ref 3.22-dev-2`. (2) Heredoc w tej powłoce zmniejszał podwójne ukośniki, więc zmiany plików z `\z` i `` `r`n `` robiłem narzędziem Edit.

## Plan Change Log

## Review Triage Log

### 2026-12-05 — Review pass
- verdicts: 29 findings — high 0, medium 0, low 23, false 6, maybe-false 0
- findings:
  - `[low]` `[patch]` (Blind Hunter 1) id kroku jako liczba bez cudzysłowu (`-Id 3`, `3 PASS`) nie był liczony jako stały łańcuch i dawał fałszywy `has no call` (głośny, ale sprzeczny ze schematem „any quote or a bare word”) — poprawka: `Get-ConstantId` czyta też stałą liczbową (kultura niezmienna); przypadek `step-call-forms` ma `-Id 5`.
  - `[false]` `[reject]` (Blind Hunter 2) reguła „drugie przypisanie `$Steps`” jest za szeroka dla lokalnego `$steps` w funkcji — kontrakt intencji nakazuje tę regułę (carry-over DW-431: zagnieżdżone `$steps`); uzasadnienie (zasłonięcie `$Steps` dla `Write-MissingSteps` i `Get-StepLineProblems`, zmiana zmiennej skryptu przez blok instrukcji) jest w Design Notes; na repo trafia jedna linia (`e2e:285`), a zmiana nazwy nie zmienia kroku.
  - `[low]` `[patch]` (Blind Hunter 3) dwa użycia zmiennej na jednej linii dają dwie identyczne linie `FAIL` i zawyżają liczbę problemów — poprawka: `Sort-Object -Unique` dla `ExcludedLines` i `Reassigned`.
  - `[low]` `[reject]` (Blind Hunter 4) lista parametrów z wartością jest zakodowana; `-ErrorAction Stop` przed nazwą daje złą nazwę pozycyjną — obejście wymaga celowego wymijania strażnika, żadne wywołanie w repo tak nie pisze, a poprawka dodaje listę parametrów wspólnych; pominięcie wartości parametru przypięte przypadkami (Verification Gap 1).
  - `[low]` `[reject]` (Blind Hunter 5) obejścia strażnika (`-Name @(...)`, nazwa obliczana, splatting, `Set-Item Variable:Steps`, `$ExecutionContext`) — strażnik chroni przed przypadkowym dryfem deklaracji, nie przed celowym wymijaniem; każda poprawka dodaje gałąź dla formy, której żaden check nie używa; granice L0 zapisane w Design Notes.
  - `[low]` `[reject]` (Blind Hunter 6) wywołania `Write-StepResult` szuka się tylko w pliku checku; wywołanie w pliku dołączanym kropką daje fałszywy `has no call` — głośny błąd z nazwą pliku; żaden żywy check nie dzieli plików (podział ma czysty `check-dpad-verdict`); intencja: „w pliku”.
  - `[low]` `[reject]` (Blind Hunter 7) wywołanie `Get-StepLineProblems` bez dowodu, że liczy linie tego checku (martwy kod, splatting, `-Scripts` przy dowolnym poleceniu) — ograniczenie zapisane w schemacie i w Design Notes („Ograniczenie L0”); dowód wymaga analizy przepływu danych, a to robi przegląd.
  - `[low]` `[patch]` (Blind Hunter 8) brak przypadków dla reguł ze schematu — poprawka części, która przypina rozgałęzienia kodu: aliasy `sv`, `-Name:`, `-Scope Script Steps`, `$global:Steps`, `$a, $Steps =`, zmienna w łańcuchu w cudzysłowie, check bez `$Steps` przy zepsutej bramce (w istniejących przypadkach; liczba 141 bez zmiany); reszta (kolejność linii jednego checku, żywy check z błędem składni, powtórzony wiersz tabeli, wiersz o innej wielkości liter) odrzucona: kolejność wynika z kodu, a reszta to formy, których bramka nie tworzy.
  - `[low]` `[reject]` (Blind Hunter 9) sześć prawie jednakowych bloków w self-testach browserhosta — Boundaries: bez zmiany `MediaStation.Checks.psm1` i bez nowego pliku; plan każe dokładnie te zmiany w sześciu plikach; wspólna funkcja to inny ticket.
  - `[low]` `[reject]` (Blind Hunter 10) uwagi do `deferred-work.md`: numer `DW-NEW-3.22-1` (brief nakazuje symbol zastępczy), numery linii w `location` (z planu), `owner` w DW-433, DW-435 i DW-440 nadal mówi „albo 3.22” (brief: owner bez zmian; decyzję zapisują linie `Update`, a Epic Lead dostaje to w `Open` uchwytu), „DW-433 bez aktualizacji” (fałsz: ma linię `Update`), hash commitu (zapisuję commity kodu, nie commit pliku) — bez poprawki.
  - `[low]` `[reject]` (Blind Hunter 11) tabela `$pureCheckTable` nie ma komentarza, że test mapy ją czyta — Boundaries: bez zmiany `tools/run-gates.ps1`; kontrakt jest w schemacie i w nagłówku testu mapy, a zły kształt daje głośną linię `FAIL map: ... no literal $pureCheckTable`.
  - `[low]` `[reject]` (Blind Hunter 12) długie zdania w schemacie i w komentarzach — kosmetyka; teksty zgodne ze stylem pliku; nie warto zmiany.
  - `[low]` `[patch]` (Edge Case Hunter 1) ta sama przyczyna co Blind Hunter 1 (liczba jako id) — ta sama poprawka `Get-ConstantId`, także dla pierwszego argumentu pozycyjnego.
  - `[low]` `[patch]` (Edge Case Hunter 2) zdanie schematu „the text of a string does not [count]” myli: zmienna w łańcuchu w cudzysłowie jest `VariableExpressionAst` i daje FAIL — poprawka: zdanie mówi o łańcuchu w apostrofach i o zmiennej w cudzysłowie; przypadek `excluded-steps-in-live-check` przypina linię.
  - `[low]` `[reject]` (Edge Case Hunter 3) `Set-Variable -Name @(Steps)` (`ArrayExpressionAst`) nie jest widziane — forma, której żaden check nie używa; ta sama przyczyna co Blind Hunter 5.
  - `[low]` `[reject]` (Edge Case Hunter 4) parametr wspólny z wartością przed nazwą — ta sama przyczyna co Blind Hunter 4.
  - `[low]` `[reject]` (Edge Case Hunter 5) nazwa polecenia z modułem (`Microsoft.PowerShell.Utility\Set-Variable`, `MediaStation.Checks\Write-StepResult`) — żaden check tak nie pisze; ta sama przyczyna co Blind Hunter 5; błąd dla `Write-StepResult` jest głośny.
  - `[low]` `[reject]` (Edge Case Hunter 6) `$Steps[0] = ...` (przypisanie do elementu) nie jest drugim przypisaniem — zmiana elementu zadeklarowanej listy w żywym checku nie występuje; poprawka dodaje gałąź dla `IndexExpressionAst`.
  - `[low]` `[reject]` (Edge Case Hunter 7) `Get-Variable`/`Remove-Variable` starej zmiennej przez nazwę — nikt nie czyta jej tak; ta sama przyczyna co Blind Hunter 5.
  - `[low]` `[patch]` (Edge Case Hunter 8) nazwa pliku z `-Scripts` szła do `Join-Path` przed sprawdzeniem wzorca; w 5.1 znak niedozwolony w ścieżce przerwałby raport — poprawka: wzorzec `check-*.ps1` najpierw, `continue` dla złej nazwy.
  - `[low]` `[patch]` (Verification Gap 1) pominięcie wartości parametru w `Get-VariableCommandNames` i `Get-StepResultId` nie ma przypadku (`-Scope Script Steps`, `-Result PASS 4`, `-Name:`, aliasy) — poprawka: wzmocnione `step-call-forms` i `set-variable-steps-in-live-check`; mutacja „bez pominięcia wartości” czerwieni oba.
  - `[low]` `[patch]` (Verification Gap 2) reguła „problem ze skryptem bramki wyłącza reguły żywego i czystego checku” nie ma przypadku z checkiem, który inaczej naruszyłby regułę — poprawka: `no-gate-script` i `no-pure-table` mają obok `check-nosteps`; mutacja „pusty zbiór czystych po problemie” czerwieni oba.
  - `[low]` `[reject]` (Verification Gap 3 (Other findings)) martwe wywołanie `Get-StepLineProblems` spełnia regułę `-SelfTest` — ograniczenie opisane w schemacie; ta sama przyczyna co Blind Hunter 7.
  - `[false]` `[reject]` (Intent Alignment 1) testy działają tylko na fixture, nie na repo — fałsz: przypadek `repo-copy` i kopie mapy repo czytają prawdziwy `tools\`, a test xUnit „A_run_on_the_repository_map_exits_0...” i krok `coverage-map` bramki biegną na repo (`MAP covered=2 live-only=252 gap=31`, `MAPTEST PASS`).
  - `[false]` `[reject]` (Intent Alignment 2) „`gap` bez właściciela daje FAIL” nie ma przypadku w diffie — fałsz: reguła i przypadek `gap-without-owner` są od 3.3 i zostają (AC 2 wymienia go); ticket nic nie dodaje poza liczbami.
  - `[false]` `[reject]` (Intent Alignment 3) `grep ExcludedSteps tools` trafia w schemat `.md` — AC 5 dopuszcza komentarze `.ps1` i pliki `.md`; w kodzie `.ps1` nazwa jest zbudowana z dwóch części.
  - `[low]` `[reject]` (Intent Alignment 4) wywołanie kroku sprawdzane w pliku, bez dowodu ścieżki wykonania, bez plików dołączanych — projekt L0 z intencji („w checku”); ta sama przyczyna co Blind Hunter 6 i 7.
  - `[false]` `[reject]` (Intent Alignment 5) gdy `run-gates.ps1` jest zepsuty, reguły „żywy bez `$Steps`” są wyłączone — tak każe kontrakt intencji (jedna linia `FAIL map: ...`, kod 1, bez kaskady 35 linii); przypadki `no-gate-script`, `no-pure-table`, `pure-table-not-literal`, `gate-script-syntax-error` to przypinają.
  - `[false]` `[reject]` (Intent Alignment 6) opis diffu wymienia aktualizacje „DW-258” i „DW-436” — fałsz: diff ma linie `Update` pod DW-431, DW-433, DW-435, DW-440 i wpis `DW-NEW-3.22-1`.

## Design Notes

**Decyzje (2026-12-05 (auto), Plan 3.22, ran on ALDER):**
- **Strażnik w teście mapy, nie w xUnit.** Ticket daje wybór. Test mapy już parsuje każdy `check-*.ps1` raz, zna `$Steps`, mapę i bijekcję i biegnie jako krok `coverage-map` bramki; nowe reguły to jeden przegląd AST już parsowanego pliku. Test xUnit powtórzyłby parsowanie i nie znałby mapy.
- **Lista czystych checków z tabeli bramki.** Ticket mówi „wszystkie poza 7 czystymi z tabeli bramki”; jedynym właścicielem tej listy jest `$pureCheckTable` w `tools/run-gates.ps1` (AD-20, linia 1116 architektury). Test mapy czyta ją z AST, bez drugiej kopii. Nowy czysty check w tabeli bez zmiany testu mapy przechodzi; żywy check bez `$Steps` czerwienieje. Wiersz tabeli bez pliku to FAIL, bo literówka w tabeli zrobiłaby z czystego checku żywy. Odrzucone: lista w teście mapy (druga kopia), pole w mapie (zmiana schematu, architektura).
- **„z `check-checks-module` włącznie”** czytam jako należące do 7 czystych: 35 plików − 7 = 28, a AD-22 mówi „`check-checks-module.ps1` nie deklaruje `$Steps`”. Odczyt nie zmienia wyniku, bo tabela bramki rozstrzyga.
- **`Set-Variable` w `check-dpad-verdict` (carry-over).** To czysty check: `Set-Variable` daje funkcjom wziętym z `check-netflix-dpad` listę kroków bez przypisania, które test mapy wziąłby za deklarację. W trybie ścisłym czysty check nie może przypisać `$Steps` na najwyższym poziomie, a `Set-Variable` ma dozwolone. W żywym checku `Set-Variable`/`New-Variable` nazwy `Steps` to FAIL: obeszłyby literał i bijekcję.
- **Zagnieżdżone `$steps` (carry-over, lint z 3.8, DW-431).** Nazwy zmiennych PowerShell nie mają wielkości liter, a przypisanie w bloku instrukcji (`if`, `foreach`, `try`) najwyższego poziomu zmienia `$Steps` skryptu; przypisanie w funkcji albo bloku skryptu zasłania `$Steps` dla `Write-MissingSteps` i `Get-StepLineProblems` w tym zakresie. Reguła: każde przypisanie `$Steps` w żywym checku poza deklaracją to FAIL. Na repo trafia tylko `check-browserhost-e2e.ps1:285` (zmienna lokalna, zmiana nazwy nie zmienia kroku); `check-browserhost-reload` ma od 3.8 `$j4Changes`. Parametr funkcji `$Steps` jest dozwolony: wartość przychodzi jawnie (`-Steps $Steps`).
- **Wywołanie `Write-StepResult` dla kroku** (AD-22: „Strażnik L0 (AST) sprawdza, że każdy krok z deklaracji ma w checku wywołanie tej funkcji”): tylko id jako stały łańcuch. Wywołania z id w zmiennej (`Write-MissingSteps`) nie liczą się, bo nie wiążą kroku z miejscem w kodzie. Wszystkie 28 checków ma dziś literalne wywołanie każdego kroku.
- **Przypadek „jedna linia `STEP` na krok”.** AD-22: self-test checku z `-SelfTest` sprawdza bieg na fałszywych faktach. Znak w AST: wywołanie `Get-StepLineProblems -Lines ... -Steps ...` w checku albo w skrypcie z jego listy `-Scripts` (netflix-dpad i osk-netflix mają przypadki kroków w czystych checkach). Sześć checków browserhosta porównuje dziś linie dokładnie, ale bez tej funkcji; dostają ją w tym samym przypadku `steps:` (bez nowego biegu dziecka), więc reguła jest jedna dla wszystkich. Ograniczenie L0: reguła nie dowodzi, że wywołanie liczy linie tego checku; to robi przegląd.
- **`$ExcludedSteps`** (AD-22: „mapa jest jedynym właścicielem wykluczenia”): zmienna w każdym checku, także czystym, to FAIL. Komentarze historii (`check-dpad-verdict.ps1:194`) zostają. Nazwa w kodzie reguły z dwóch części, jak w `check-dpad-verdict`, więc `git grep` znajduje tylko komentarze i dokumenty.
- **`gap`, `owner`, `reason`, `excluded`:** reguły są od 3.3 (`Get-ItemProblems`, przypadki `gap-without-owner`, `bad-owner`, `owner-on-covered`, test xUnit „bad map”). Ticket tu nic nie dodaje poza zapisem liczb. `gap=31` > 0 jest dozwolone do epic-luki-mapy.
- **DW-431 (carry-over, częściowo):** strażnik AST tego ticketu (wywołanie każdego kroku, `Get-StepLineProblems` w self-teście, zakaz drugiego przypisania `$Steps`) jest strażnikiem, który DW-431 wymienia. Ścieżki `PASS`, `FAIL`, `run aborted` i `lock` żywej części nadal nie mają biegu na fałszywych faktach: przypadek `lock` kosztuje 60–75 s na check i edycję, a szew `-Io` odrzucono. Linia `Update`: co zrobiono (reguły, 6 checków, `$transitions`), co zostaje; status `open`, owner bez zmian.
- **DW-433 (carry-over):** test ścieżki `finally` wymaga działającej aplikacji (action i reload nie mają `-SelfTest`, errors i restart mają tylko bieg „could not run”), a poprawka zmienia wynik kroku (problem z `finally` daje `FAIL` kroku zamiast `PASS`), czyli kryterium PASS (Boundaries epiki). Nie jest tani. Linia `Update` z tym powodem; status `open`; decyzja o poprawce dla Epic Leada (Open handoffu).
- **DW-435 i DW-440 (carry-over):** poprawka zmienia kod wyjścia (`exit 1` → `VERDICT could not run`, `exit 2`) albo wyjście bramki `-ForegroundApp`, a Boundaries epiki zabraniają zmiany kodu wyjścia. Werdykt żywego biegu nie jest zły: L7 czyta brak linii kroku jako `could-not-run` z powodem `no-step-line` (AD-22, linia 1233). Przypadek dziecka, który przypina `exit 1` bez linii `STEP`, przypiąłby błąd; kształt DW-440 przypina już przypadek `osk-entry-<powłoka>-web-foregroundapp-gate` (`steps=[]`). Linie `Update`; status `open`.
- **Test prawdziwego `-Restore` `check-home-s10` (3.19):** nie mieści się. Bieg dziecka `-Restore -Targets moonlight` z atrapą `-MediaStation` i `LOCALAPPDATA` w folderze tymczasowym dochodzi do `NoHost` i `Write-HomeSteps` (pomija Moonlight przed plikami i procesami), ale `Invoke-RestoreRun` (1869) przerywa bieg, gdy na maszynie działa proces `MediaStation`. Bramka biegnie też na UM760, gdzie aplikacja zwykle działa, więc przypadek byłby czerwony zależnie od maszyny; obejście wymaga szwu w checku (jak DW-431). Wpis `DW-NEW-3.22-1`.
- **Czas bramki:** bez nowego kroku. Przyrost: jeden parse `run-gates.ps1` i jeden przegląd AST każdego checku w kroku `coverage-map` (ułamek sekundy); `-SelfTest` mapy +23 przypadki fixture (szacunek +3–5 s na edycję w kroku `dotnet-test`); self-testy browserhosta: jedno wywołanie funkcji w istniejącym przypadku (bez nowego biegu dziecka).

**Liczby** (przed: biegi planu na `dfde13f` i `3.21-merge-gate.log`; „po” wypełnia dev, pomiary „po” dev niżej w tabeli „Po (dev)”):

| Co | Przed | Po (plan) |
|---|---|---|
| test mapy na repo | `MAP covered=2 live-only=252 gap=31`, `MAPTEST PASS`; 8,0 s (pwsh, pod obciążeniem) | to samo, zero FAIL |
| `-SelfTest` mapy | `SELFTEST PASS: 118 cases`; 41,2 s (pwsh), 53,5 s (5.1), pod obciążeniem | 118 − 0 + 23 = `SELFTEST PASS: 141 cases` (4 przypadki zmienione w miejscu) |
| bramka (`3.21-merge-gate.log`) | `GATE PASS`, `PASS coverage-map 23.5 s`, `PASS dotnet-test 497.9 s`, `PASS selftests 673.0 s`, `DOTNET passed=6168`, `RUNNER selftest passed=5120`, `RUNNER check passed=1348 ... skipped=30`, `CHECKS ... desktopExcluded=16 deferred=14`, `MAP covered=2 live-only=252 gap=31` | liczby bez zmian (przypadki self-testów checków bez zmian w liczbie; `CoverageMapTestScriptTests` to ta sama liczba testów) |

**`gap` z właścicielami** (mapa na `dfde13f`, 31 pozycji; każda ma `owner` i `reason`):
- `epic-luki-mapy` (15): `check-browserhost-cdp-reset#4`, `check-browserhost-reconnect#4`, `check-browserhost-restart#P3`, `check-browserhost-restart#P7`, `check-browserhost-errors#A`, `check-browserhost-action#2`, `check-browserhost-reload#3`, `check-install#2`, `check-install#3`, `check-install#6`, `check-hotfix-driver#2`, `check-update#2`, `check-supervise#2`, `check-supervise#6`, `check-moonlight-host#M3`.
- `epic-kontrakt-strony-headless` (16): `check-shell-long-title#all`, `check-netflix-screens#1`–`#8`, `check-netflix-playback#2`, `check-netflix-playback#5`, `check-netflix-dpad#3`, `#4`, `#5`, `#7`, `#12`.

**Linie `Update` w `deferred-work.md`** (dev wpisuje commit kodu i maszynę):
- DW-431: `Update 2026-12-05 (auto), Dev 3.22, ran on <maszyna>: test mapy (tryb ścisły) sprawdza na AST, że każdy krok z $Steps ma wywołanie Write-StepResult z literalnym id, że żywy check nie przypisuje $Steps drugi raz i nie używa Set-Variable, i że check z -SelfTest liczy linie STEP przez Get-StepLineProblems (sześć checków browserhosta dostało to w przypadku steps:). Ścieżki PASS, FAIL, run aborted i lock żywej części nadal nie mają biegu na fałszywych faktach (koszt lock, brak szwu -Io). Commit <sha>.`
- DW-433: `Update 2026-12-05 (auto), Dev 3.22: bez testu i bez poprawki. Test ścieżki finally wymaga działającej aplikacji, a poprawka zmienia wynik kroku (kryterium PASS, Boundaries epic-mapa-pokrycia). Decyzja o poprawce: Epic Lead.`
- DW-435: `Update 2026-12-05 (auto), Dev 3.22: bez poprawki. Poprawka zmienia kod wyjścia (Boundaries epic-mapa-pokrycia). Żywy bieg czyta brak linii kroku jako could-not-run z powodem no-step-line (AD-22), więc werdykt kroku nie jest zły; kod wyjścia jest dla człowieka.`
- DW-440: to samo co DW-435, plus: kształt przypina przypadek `osk-entry-<powłoka>-web-foregroundapp-gate` (`steps=[]`).

**Wpis `DW-NEW-3.22-1`** (format DW-432):
- tytuł: `Żaden test nie uruchamia prawdziwego -Restore check-home-s10 do końca (NoHost i koniec kroków przypięte tylko tekstem źródła i fałszywymi faktami).`
- origin: `3.22 (strażnik L0), 2026-12-05 (auto), Plan 3.22; ran on ALDER (B760 Pro RS/D4, Windows 11 Home); zaległość z planu 3.19 (deferred, medium)`
- location: `tools/check-home-s10.ps1` (`Invoke-RestoreRun`, sprawdzenie procesu `MediaStation` ok. linii 1869, wywołanie `Write-HomeSteps` ok. 1907)
- source_spec: ten plan (`## Design Notes`)
- severity: `medium`
- reason: przypadek dziecka `-Restore -Targets moonlight` z atrapą `-MediaStation` i `LOCALAPPDATA` w folderze tymczasowym dochodzi do `NoHost`, ale bieg przerywa się, gdy na maszynie działa proces `MediaStation` (UM760 w bramce); zmiana nazwy pola `Skipped` pokazałaby `restore-moonlight PASS` bez hosta Moonlight.
- owner: `epic-mapa-pokrycia (Epic Lead decyduje: szew w checku razem z DW-431 albo epic-zywy-bieg-raz-na-epike)`
- status: `open`

**Kody wyjścia przed i po:** test mapy 0/1 bez zmian (nowe linie FAIL); checki bez zmian; bramka bez zmian.

## Verification

Verification stage: off (`verification stage off`). Live checks: off.

**Commands:** (każde z kodem wyjścia i commitem w planie; pełne wyjście każdego biegu testów do `%TEMP%\mediastation-briefs\3.22-dev-test-<k>.log`, każdy czerwony test w planie)
- `pwsh -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1 -InventoryDir %TEMP%\mediastation-briefs\3.21-merge-gate\inventory` i to samo w `powershell` -- expected: AC 1 (czas).
- `pwsh` i `powershell ... tools/test-coverage-map.ps1 -SelfTest` -- expected: AC 2 (czas).
- Jednorazowy skrypt kopii (`%TEMP%\mediastation-briefs\3.22-neg.ps1`, log `3.22-dev-neg.log`): sześć mutacji z AC 3 i kopia bez zmian, w pwsh -- expected: AC 3.
- `pwsh` i `powershell ... tools/check-browserhost-<x>.ps1 -SelfTest` dla `adopt`, `cdp-reset`, `errors`, `reconnect`, `restart`, `tracer`, `e2e`, oraz `tools/check-dpad-verdict.ps1` -- expected: AC 4; bieg „przed” tych samych poleceń na `dfde13f` przed pierwszą zmianą kodu (logi `3.22-dev-base-<k>.log`), porównanie nazw `CASE PASS`.
- `git grep -n ExcludedSteps -- tools` -- expected: AC 5.
- Bajty i zakres: `uv run --no-project python %TEMP%\mediastation-briefs\3.18-bytes.py <pliki>`; `git diff dfde13f5218e60b66c39b0c1b22f3165c5677026 --stat` -- expected: AC 6.
- Przed bramką, po zmianie `.cs`, wolno raz: `dotnet test tests/MediaStation.Core.Tests --filter "FullyQualifiedName~CoverageMapTestScriptTests&Category!=Desktop"`.
- Bramka raz, po ostatnim commicie kodu, z PowerShell: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.22-dev-1 *> $env:TEMP\mediastation-briefs\3.22-dev-test-<k>.log` (folder `3.22-dev-1-gate` nie istnieje przed biegiem, DW-421; przy `FAIL gate-mutex` albo istniejącym folderze następny numer `-Ref`) -- expected: AC 8. Krok `dotnet-test` bramki to jedyny pełny `dotnet test` (`--filter "Category!=Desktop"`).

**Live (not-applicable: live checks off):**
- Żywe biegi 28 checków (linie `STEP` na prawdziwej maszynie, ścieżki `PASS`, `FAIL`, `run aborted`, `lock`, `finally` z DW-431 i DW-433): `not-applicable`, powód `live checks off`.
- Prawdziwy `-Restore` `check-home-s10` (DW-NEW-3.22-1): `not-applicable`, powód `live checks off`.

**Record of the runs (plan stage, ran on ALDER, B760 Pro RS/D4, Windows 11 Home, na `dfde13f5218e60b66c39b0c1b22f3165c5677026`):**

| Polecenie (jak uruchomione) | Exit | Wynik |
|---|---|---|
| `git merge-base --is-ancestor dfde13f5218e60b66c39b0c1b22f3165c5677026 HEAD` | 0 | worktree na bazie; drzewo czyste po `git add --refresh -- .`; gałąź `ticket/3.22-straznik-l0-kazdy-zywy-check-ma-steps-mapa-ma` |
| `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"` | 0 | `ALDER`, `B760 Pro RS/D4`, `B760 Pro RS/D4` |
| `pwsh ... tools/test-coverage-map.ps1 -InventoryDir %TEMP%\mediastation-briefs\3.21-merge-gate\inventory` (`3.22-plan-test-1.log`) | 0 | `MAP covered=2 live-only=252 gap=31`, `MAPTEST PASS` |
| to samo w `powershell` (`3.22-plan-test-2.log`) | 0 | jw. |
| to samo w `pwsh`, z pomiarem (`3.22-plan-test-3.log`) | 0 | jw., 8,0 s |
| `pwsh ... tools/test-coverage-map.ps1 -SelfTest` (`3.22-plan-test-4.log`) | 0 | `SELFTEST PASS: 118 cases`, 41,2 s |
| to samo w `powershell` (`3.22-plan-test-5.log`) | 0 | `SELFTEST PASS: 118 cases`, 53,5 s |
| odczyt `%TEMP%\mediastation-briefs\3.21-merge-gate.log` (bramka scalająca 3.21, baza) | 0 | `GATE PASS`, `PASS coverage-map 23.5 s`, `DOTNET passed=6168 failed=0 skipped=0 desktopExcluded=110`, `RUNNER selftest passed=5120`, `RUNNER check passed=1348 failed=0 skipped=30`, `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=14`, `MAP covered=2 live-only=252 gap=31` |
| `grep` po `tools/check-*.ps1`: `$Steps =` najwyższego poziomu, `Set-Variable.*Steps`, `Write-StepResult`, `ExcludedSteps` | 0 | 35 plików; 28 z `$Steps`; 7 bez (= wiersze `$pureCheckTable`); `Set-Variable` tylko `check-dpad-verdict.ps1:186`; `ExcludedSteps` tylko komentarz `check-dpad-verdict.ps1:194` |
| `grep` `Get-StepLineProblems` w `tools/check-*.ps1` | 0 | 17 żywych checków i czyste `check-dpad-verdict`, `check-run-entries`, `check-checks-module`; brak w 6 checkach browserhosta z `-SelfTest` |

Czasy planu mierzone przy obciążeniu maszyny (inne sesje); dev mierzy „przed” i „po” w tym samym biegu, gdy porównanie przekracza próg.

Etap planu nie zmienił kodu i nie uruchomił `dotnet test`, bramki, testów `Desktop` ani żywego checku.

**Record of the runs (dev stage, ran on ALDER, B760 Pro RS/D4, Windows 11 Home; commit kodu `558c91aaa9714fd2e6a49f5c8d43f6427a081328`, po poprawkach z przeglądu `5f954db7a98c89d8f9bbfeab7f9df4c7a588937b`; `e06dcdb1d5b59a7aa058440fde175e3630dc199f` ma ten sam kod; logi w `%TEMP%\mediastation-briefs\`):**

| Polecenie (jak uruchomione) | Commit | Exit | Wynik |
|---|---|---|---|
| `git merge-base --is-ancestor dfde13f5218e60b66c39b0c1b22f3165c5677026 HEAD` | `f288add` | 0 | worktree na bazie |
| `pwsh/powershell -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/check-browserhost-<x>.ps1 -SelfTest` dla `adopt`, `cdp-reset`, `errors`, `reconnect`, `restart`, `tracer`, `e2e` i `tools/check-dpad-verdict.ps1 -SelfTest` (`3.22-dev-base-*.log`, bieg „przed”) | `f288add` (kod = `dfde13f`) | 0 (16 biegów) | brak `CASE FAIL`; PASS: adopt 84, cdp-reset 7, e2e 52, errors 8, reconnect 6, restart 6, tracer 6, dpad-verdict 107 (w obu edycjach) |
| to samo po zmianach (`3.22-dev-after-*.log`; pliki checków równe `558c91aaa9714fd2e6a49f5c8d43f6427a081328`, bez zmian w `5f954db7a98c89d8f9bbfeab7f9df4c7a588937b`) | `558c91aaa9714fd2e6a49f5c8d43f6427a081328` | 0 (16 biegów) | brak `CASE FAIL`; te same nazwy linii `CASE PASS` co „przed” (porównanie `sort`, równe dla 16 par logów) |
| `pwsh ... tools/test-coverage-map.ps1 -InventoryDir %TEMP%\mediastation-briefs\3.21-merge-gate\inventory` (`3.22-dev-test-1.log`) | `5f954db7a98c89d8f9bbfeab7f9df4c7a588937b` | 0 | `MAP covered=2 live-only=252 gap=31`, `MAPTEST PASS`, zero `FAIL` |
| to samo w `powershell` (`3.22-dev-test-2.log`) | `5f954db7a98c89d8f9bbfeab7f9df4c7a588937b` | 0 | jw. |
| `pwsh ... tools/test-coverage-map.ps1 -SelfTest` (`3.22-dev-test-3.log`) | `5f954db7a98c89d8f9bbfeab7f9df4c7a588937b` | 0 | `SELFTEST PASS: 141 cases`, zero `FAIL` |
| to samo w `powershell` (`3.22-dev-test-4.log`) | `5f954db7a98c89d8f9bbfeab7f9df4c7a588937b` | 0 | `SELFTEST PASS: 141 cases` |
| `%TEMP%\mediastation-briefs\3.22-neg.ps1` w pwsh (`3.22-dev-neg.log`): kopia bez zmian i sześć mutacji (a)–(f) z AC 3 | `5f954db7a98c89d8f9bbfeab7f9df4c7a588937b` | 0 | kopia: exit 0, `MAPTEST PASS`; (a) `check-browserhost-reload#2: the step has no call`; (b) `check-smoke: line 145 uses the variable $` + nazwa starej zmiennej; (c) `check-update: a live check must assign $Steps` i 12 linii `check-update#<krok>: the item has no step`; (d) `check-browserhost-tracer: ... no case counts its STEP lines`; (e) `check-browserhost-e2e: line 285 assigns $Steps again`; (f) `check-log-append: a live check must assign $Steps`; każda mutacja exit 1 i linie tylko tego checku; `NEG bad=0`; foldery tymczasowe usunięte |
| `%TEMP%\mediastation-briefs\3.22-mut-selftest.ps1` (mutacje kodu testu mapy: pominięcie wartości parametru, liczba jako id, pusty zbiór czystych po problemie bramki) | `5f954db7a98c89d8f9bbfeab7f9df4c7a588937b` | 1 (zamierzone) | czerwone przypadki: `step-call-forms`, `set-variable-steps-in-live-check`; `step-call-forms`; `no-gate-script`, `no-pure-table` |
| `git grep -n ExcludedSteps -- tools` | `e06dcdb1d5b59a7aa058440fde175e3630dc199f` | 0 | `tools/check-dpad-verdict.ps1:195` (komentarz `.ps1`), `tools/coverage-map.schema.md:143` (plik `.md`); brak trafień w kodzie |
| `uv run --no-project python %TEMP%\mediastation-briefs\3.18-bytes.py <11 plików kodu>` | `5f954db7a98c89d8f9bbfeab7f9df4c7a588937b` | 0 | bez BOM, bez bajtów > 0x7F; CRLF w 10 plikach (`lf` = `crlf`); `check-browserhost-e2e.ps1` ma LF (jak na `dfde13f`, patrz Implementation Notes); `deferred-work.md`: bez BOM, LF, kończy się `\n` |
| `git diff dfde13f5218e60b66c39b0c1b22f3165c5677026 HEAD --stat` | `e06dcdb1d5b59a7aa058440fde175e3630dc199f` | 0 | 11 plików kodu i dokumentów z Tasks + `deferred-work.md` + ten plan; nic więcej |
| `dotnet test tests/MediaStation.Core.Tests --filter "FullyQualifiedName~CoverageMapTestScriptTests&Category!=Desktop"` (`3.22-dev-test-5.log`) | `5f954db7a98c89d8f9bbfeab7f9df4c7a588937b` | 0 | 11 testów, 0 czerwonych |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.22-dev-2` z PowerShell (`3.22-dev-test-6.log`; pierwszy bieg `3.22-dev-1` przerwany, patrz Implementation Notes) | `e06dcdb1d5b59a7aa058440fde175e3630dc199f` | 0 | `GATE PASS`; `PASS coverage-map 6.2 s`, `PASS dotnet-test 282.2 s`, `PASS selftests 486.2 s`; `MAP covered=2 live-only=252 gap=31`; `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=14`; `RUNNER check passed=1348 failed=0 skipped=30`; `RUNNER selftest passed=5120 failed=0 skipped=0`; `DOTNET passed=6168 failed=0 skipped=0 desktopExcluded=110`; `CoverageMapTestScriptTests` PASS w `dotnet.jsonl` (6 testów), zero `FAIL` w plikach inventarza |

Czerwone testy: brak w żadnym biegu końcowym. Wcześniejsze biegi robocze (`3.22-dev-selftest-try1.log`, `-try2.log`) były zielone; jedyne czerwone biegi to zamierzone mutacje wyżej.

**Po (dev)** (czasy na ALDER, pod obciążeniem innych sesji; „baza” = kopia `dfde13f` biegnąca w tych samych warunkach):

| Co | Baza (`dfde13f`) | Po (dev) | Zmiana |
|---|---|---|---|
| test mapy na repo, pwsh | 5,3 s | 7,2 s (dwa biegi) | +1,9 s (próg 3 s: bez przekroczenia) |
| test mapy na repo, 5.1 | — | 9,1 s | — |
| `-SelfTest` mapy, pwsh | 34,7 s | 17,6 s | −17,1 s (cache analizy pliku) |
| `-SelfTest` mapy, 5.1 | 47,4 s | 26,8 s | −20,6 s |
| bramka | `3.21-merge-gate.log`: `coverage-map 23.5 s`, `dotnet-test 497.9 s`, `selftests 673.0 s` | `coverage-map 6.2 s`, `dotnet-test 282.2 s`, `selftests 486.2 s` | liczby testów bez zmian; czasy zależą od obciążenia maszyny |

Wzrost na biegu testu mapy (+1,9 s) i na `-SelfTest` (−17 s, −21 s) mieści się w progach AC 7: nic dla Epic Leada do zapisania. Bieg bramki czekał na mutex bramki innej sesji (`waiting for Local\MediaStation.Gate`), więc jego czas ścienny nie jest miarą kroków.

**Końcowe `MAP covered=2 live-only=252 gap=31`** (bez zmian, `gap` > 0 dozwolone do epic-luki-mapy). Lista `gap` z właścicielami (mapa na `e06dcdb1d5b59a7aa058440fde175e3630dc199f`, 31 pozycji, każda ma `owner` i `reason`):
- `epic-luki-mapy` (15): `check-browserhost-cdp-reset#4`, `check-browserhost-reconnect#4`, `check-browserhost-restart#P3`, `check-browserhost-restart#P7`, `check-browserhost-errors#A`, `check-browserhost-action#2`, `check-browserhost-reload#3`, `check-install#2`, `check-install#3`, `check-install#6`, `check-hotfix-driver#2`, `check-update#2`, `check-supervise#2`, `check-supervise#6`, `check-moonlight-host#M3`.
- `epic-kontrakt-strony-headless` (16): `check-shell-long-title#all`, `check-netflix-screens#1`–`#8`, `check-netflix-playback#2`, `check-netflix-playback#5`, `check-netflix-dpad#3`, `#4`, `#5`, `#7`, `#12`.

Żywe pozycje (biegi 28 checków, prawdziwy `-Restore` `check-home-s10`): `not-applicable`, powód `live checks off` (etap weryfikacji wyłączony: `verification stage off`). Dev nie uruchomił żywego checku, aplikacji, Edge z oknem ani testów `Desktop`.

## Auto Run Result

Etap planu, status `ready-for-dev` (bmad-build-auto, `3.22 full. Halt after planning.`), 2026-12-05, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `dfde13f5218e60b66c39b0c1b22f3165c5677026`. Plan przeszedł bramkę READY FOR DEVELOPMENT po jednej poprawce (spójna liczba nowych przypadków self-testu mapy: 23, `MinimumCases` 141; jedna tabela nowych przypadków; jednoznaczny przypadek `step-call-forms`; AC 4 z biegiem „przed” na bazie). Workflow zatrzymał się po planowaniu, jak każe wywołanie.

Decyzje (auto), szczegóły w Design Notes: strażnik L0 w teście mapy (nie w xUnit); lista czystych checków z `$pureCheckTable` w `tools/run-gates.ps1` (AST); żywy check: `$Steps` wymagane, literalne `Write-StepResult -Id` dla każdego kroku, zakaz `Set-Variable`/`New-Variable` `Steps` i drugiego przypisania `$Steps`, check z `-SelfTest` ma `Get-StepLineProblems` (w pliku albo w skrypcie z `-Scripts`); czysty check: bez `$Steps` na najwyższym poziomie, `Set-Variable` dozwolone (`check-dpad-verdict`); `$ExcludedSteps` zakazane wszędzie; sześć checków browserhosta dostaje `Get-StepLineProblems` w przypadku `steps:`; `check-browserhost-e2e` `$steps` → `$transitions`; DW-431 częściowo (linia `Update`, `open`), DW-433, DW-435, DW-440 bez poprawki (zmiana kodu wyjścia albo wyniku kroku, Boundaries epiki; linie `Update`, `open`); test prawdziwego `-Restore` `check-home-s10` nie mieści się (proces `MediaStation` na maszynie przerywa bieg) → `DW-NEW-3.22-1`. Bez nowego kroku bramki.

Biegi planu: `%TEMP%\mediastation-briefs\3.22-plan-test-1..5.log` (wszystkie exit 0, czerwonych testów brak).

## Auto Run Result (dev)

Status `built`, bmad-build-auto `3.22 full`, etap dev, 2026-12-05, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `dfde13f5218e60b66c39b0c1b22f3165c5677026`, commity kodu `558c91aaa9714fd2e6a49f5c8d43f6427a081328` i `5f954db7a98c89d8f9bbfeab7f9df4c7a588937b`.

**Zmiana:** strażnik L0 w teście mapy (tryb ścisły): żywy check (nie wiersz `$pureCheckTable` z `run-gates.ps1`) musi mieć jedno `$Steps` na najwyższym poziomie, nie ma drugiego przypisania `$Steps` ani `Set-Variable`/`New-Variable` tej nazwy, ma literalne `Write-StepResult -Id '<krok>'` dla każdego kroku, a z `-SelfTest` ma wywołanie `Get-StepLineProblems -Lines -Steps` (w pliku albo w skrypcie z `-Scripts`); czysty check nie przypisuje `$Steps` na najwyższym poziomie; żaden check nie używa starej zmiennej wykluczenia. 28 żywych i 7 czystych checków przechodzi; `MAP covered=2 live-only=252 gap=31`.

**Pliki:** `tools/test-coverage-map.ps1` (reguły, cache analizy, self-test 141 przypadków), sześć `tools/check-browserhost-{adopt,cdp-reset,errors,reconnect,restart,tracer}.ps1` (`Get-StepLineProblems` w przypadku `steps:`), `tools/check-browserhost-e2e.ps1` (`$transitions`), `tools/check-dpad-verdict.ps1` (komentarz), `tools/coverage-map.schema.md` (sekcja „Live and pure checks (ticket 3.22)”), `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs` (`MinimumCases` 141), `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (linie `Update` DW-431/433/435/440, wpis `DW-NEW-3.22-1`), ten plan.

**Przegląd (thorough, cztery soczewki):** 29 znalezisk — high 0, medium 0, low 23, false 6, maybe-false 0. Poprawki (patch, wszystkie low, 6 wpisów): liczba jako id kroku, unikalne linie `FAIL`, zdanie schematu o zmiennej w łańcuchu, kolejność wzorca nazwy przed `Join-Path` w `-Scripts`, wzmocnione przypadki self-testu (wartość parametru, aliasy, `$global:`, `$a, $Steps =`, bramka zepsuta obok checku bez `$Steps`). Odrzucone: 21 wierszy (6 × false, 15 × low) z powodami w `## Review Triage Log` (obejścia celowe, granice L0, Boundaries, fałszywe odczyty diffu). Odroczone: brak (`deferred: []`).

**Follow-up review recommended:** `false` (żaden wpis `high`, zero wpisów `medium`; załatane: 6 × low).

**Weryfikacja:** tabela „Record of the runs (dev stage)” w `## Verification`: `GATE PASS` na `e06dcdb1d5b59a7aa058440fde175e3630dc199f` z `MAP covered=2 live-only=252 gap=31`, `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=14`, `RUNNER check passed=1348 failed=0 skipped=30`, `RUNNER selftest passed=5120 failed=0 skipped=0`, `DOTNET passed=6168 failed=0 skipped=0 desktopExcluded=110`; test mapy i `-SelfTest` w pwsh i 5.1 exit 0; sześć mutacji AC 3 czerwone zgodnie z oczekiwaniem; `-SelfTest` ośmiu skryptów w obu edycjach: te same linie `CASE PASS` co na bazie. Żywe pozycje: `not-applicable`, powód `live checks off`.

**Decyzje (auto) tego etapu:** strażnik w teście mapy (nie w xUnit); cache analizy po ścieżce, długości i czasie pliku (skraca self-test); poprawki z przeglądu bez zmiany liczby przypadków (141), przez wzmocnienie istniejących; `check-browserhost-e2e.ps1` zostaje z LF (jak na bazie).

**Ryzyka i sprawy dla Epic Leada (`Open`):** (1) DW-433, DW-435, DW-440 zostają `open`; ich pola `owner` nadal mówią „Epic Lead decyduje: osobny ticket albo 3.22” — po tym tickecie to „osobny ticket albo epic-luki-mapy”. (2) `DW-NEW-3.22-1` czeka na numer (Epic Lead albo Sofia) i na decyzję: szew w `check-home-s10.ps1` razem z DW-431, albo epic-zywy-bieg-raz-na-epike. (3) `gap` = 31 > 0 z właścicielami (`epic-luki-mapy` 15, `epic-kontrakt-strony-headless` 16). (4) Strażnik L0 nie dowodzi, że wywołanie `Get-StepLineProblems` liczy linie tego checku, ani że wywołanie `Write-StepResult` wykonuje się dla kroku (przegląd); nie widzi wywołań w plikach dołączanych kropką ani obejść przez `Set-Item Variable:` i podobne. (5) Nowy czysty check dodany do `$pureCheckTable` bez pliku to `FAIL`; zmiana kształtu tabeli (nie `[pscustomobject]@{ Check = '...' }`) wyłącza reguły w danym biegu z jedną linią `FAIL map`. (6) Bramka czekała na mutex innej sesji; pierwszy bieg `3.22-dev-1` przerwany przeze mnie (folder `3.22-dev-1-gate` bez wyniku).
