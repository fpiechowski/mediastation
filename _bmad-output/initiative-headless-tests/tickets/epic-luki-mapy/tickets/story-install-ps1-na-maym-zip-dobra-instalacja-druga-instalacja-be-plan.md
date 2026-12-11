---
title: 'install.ps1 na małym zip: dobra instalacja, druga instalacja, bez -DataRoot, naprawa install.json'
type: feature
ticket: '5'
created: '2026-12-11'
status: built
baseline_revision: '6c65f3ddc27592d5beed25dca61764813fee5d10'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
context: []
warnings: []
deferred:
  - summary: >-
      DW-NEW-5.5-1: Testy install.ps1 nie biegną na błędnych i uszkodzonych stanach instalacji.
    evidence: |-
      InstallScriptTests sprawdza tylko dobre biegi i jedną złą zawartość install.json; brak błędu zapisu, folderu bez exe, uciętego JSON, względnego -DataRoot.
    location: >-
      tests/MediaStation.Core.Tests/InstallScriptTests.cs, tools/install.ps1
    severity: low
  - summary: >-
      DW-NEW-5.5-2: Dobry bieg install.ps1 w teście nie sprawdza strumienia błędów.
    evidence: |-
      Test łączy stdout i stderr i nie wykryje ostrzeżenia na stderr przy dobrym biegu.
    location: >-
      InstallScriptTests.cs (Scene.Install, AssertGoodInstall)
    severity: low
  - summary: >-
      DW-NEW-5.5-3: Strażnik zaślepek w teście install.ps1 nie wykrywa wywołań z nazwą modułu.
    evidence: |-
      Wywołanie ScheduledTasks\Register-ScheduledTask ominęłoby zaślepkę i zarejestrowałoby prawdziwe zadanie; dziś install.ps1 tak nie woła.
    location: >-
      InstallScriptTests.cs (stała Driver, pętla STUB GUARD)
    severity: low
---

<intent-contract>

## Intent

**Problem:** Sześć pozycji mapy pokrycia ma status `gap`: `check-install#2`, `check-install#3`, `check-hotfix-driver#2`, `check-update#2`, `check-supervise#2` i `check-supervise#6`. Żaden test bramki nie uruchamia dobrego `tools/install.ps1`: dziś self-test `check-install` uruchamia go tylko na złych paczkach, a `DataRootResolutionTests` i `InstallFileReaderTests` czytają `install.json` z atrap.

**Approach:** Nowa klasa xUnit `InstallScriptTests` w `tests/MediaStation.Core.Tests/` uruchamia prawdziwy `tools/install.ps1` w PowerShell 7 i w Windows PowerShell 5.1. Każdy bieg idzie na małym zip z pustym `MediaStation.exe`, przez skrypt-sterownik z funkcjami-zaślepkami pięciu poleceń zadania, z `LOCALAPPDATA` procesu potomnego w folderze tymczasowym. Cztery testy sprawdzają pliki i foldery dla przypadków (a), (b), (c). Sześć pozycji mapy dostaje `covered` z nazwami tych testów i `reason` o części żywej (kształt zadania w Task Scheduler, AD-18). `tools/install.ps1` zostaje bez zmian.

## Boundaries & Constraints

**Always:**
- Każdy bieg `install.ps1` idzie przez sterownik z zaślepkami: `New-ScheduledTaskAction`, `New-ScheduledTaskTrigger`, `New-ScheduledTaskPrincipal`, `New-ScheduledTaskSettingsSet`, `Register-ScheduledTask`. Sterownik przed wywołaniem `install.ps1` sprawdza, że każda z pięciu nazw wskazuje funkcję z jego własnego pliku (`(Get-Command <n>).CommandType -eq 'Function'` i `.ScriptBlock.File -eq $PSCommandPath`). W przeciwnym razie kończy kodem 99 i nie woła `install.ps1`.
- Proces potomny dostaje `LOCALAPPDATA` = `<tmp>\localappdata` w każdym przypadku, nie tylko bez `-DataRoot`. Test zawsze podaje `-InstallRoot <tmp>\...` i nazwę zadania `MediaStation-InstallTest-<guid>`.
- Każdy test sprawdza pliki i foldery, nie tylko kod wyjścia. Każdy test sprawdza też, że prawdziwy `%LOCALAPPDATA%\MediaStation` (z procesu testu) się nie zmienił: istnienie folderów `config`, `data`, `profiles`, `logs` przed biegiem i po nim jest takie samo.
- Plik `install.json` sprawdza też czytnik aplikacji: `DataRootResolution.Resolve(new InstallFile.Text(<tekst>), <tmp>\localappdata)` z `MediaStation.Core.Install`.
- Teoria w dwóch edycjach, jak `CoverageMapTestScriptTests`: `[InlineData("pwsh", "PowerShell 7")]` i `[InlineData("powershell", "Windows PowerShell 5.1")]`. Limit czasu procesu 2 min, potem `Kill(entireProcessTree: true)` i błąd testu.
- Folder `<tmp>` = `Path.GetTempPath()` + `install-script-<guid>`; usuwany w `finally`. Sterownik zapisany do `<tmp>` jako ASCII, UTF-8 bez BOM.
- Mapa: plik zostaje ASCII bez BOM, wcięcie 2 spacje, kolejność pól `id`, `status`, `tests`, `reason`. Pozycja `covered` nie ma `owner` ani `run` (jak 18 dzisiejszych pozycji `covered`).

**Never:**
- Nie uruchamiać `tools/install.ps1` bez sterownika z zaślepkami (także ręcznie w czasie dev). Nie dotykać prawdziwego Task Scheduler (także odczytu `Get-ScheduledTask`) ani prawdziwych folderów instalacji i danych.
- Nie zmieniać `tools/install.ps1`, checków `tools/check-*.ps1`, `src/`, architektury ani niczego dla DW-410. Nie zmieniać plików ticketu 2 (`BrowserHostTests*.cs`, `HostSessionRaceTests.cs`, `Moonlight*Tests.cs`, `NativeApp*Tests.cs`, `tools/check-checks-module.ps1`).
- Nie zmieniać nazw testów, które mapa już wskazuje. Nie dawać klasie cechy `Desktop`.
- Nie uruchamiać żywych checków, aplikacji ani Edge.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| (a) dobra instalacja z `-DataRoot` | pusty `<tmp>`; `-Package <tmp>\MediaStation-0.0.0-test.1-win-x64.zip -InstallRoot <tmp>\install -DataRoot <tmp>\data -TaskName <n>` | kod 0; `<tmp>\install\0.0.0-test.1\MediaStation.exe`; `install.json` = `schemaVersion` 1, `dataRoot` = `<tmp>\data`, `taskName` = `<n>`; `Resolve` = `Resolved(<tmp>\data, InstallInfo(<n>))`; cztery foldery w `<tmp>\data`; żaden z czterech w folderze wersji ani w `<tmp>\install`; brak `<tmp>\localappdata\MediaStation`; brak `.0.0.0-test.1.partial-*` i `install.json.tmp`; zaślepki: jeden `Register-ScheduledTask` z `TaskName` = `<n>`, `New-ScheduledTaskAction` z `Execute` = exe w folderze wersji, `Argument` = `--supervise`, `WorkingDirectory` = folder wersji | wyjście procesu w komunikacie asercji |
| (b1) druga instalacja tej samej wersji | stan po (a); `LastWriteTimeUtc` exe = 2001-01-01; te same argumenty | kod 0; linia wyjścia zawiera `already installed`; czas exe bez zmian; `install.json` i `Resolve` jak w (a); druga rejestracja w zaślepce | jak wyżej |
| (b2) bez `-DataRoot` | pusty `<tmp>`; bez `-DataRoot` | kod 0; `install.json` bez pola `dataRoot`, z `taskName`; `Resolve` = `Resolved(<tmp>\localappdata\MediaStation, InstallInfo(<n>))`; cztery foldery w `<tmp>\localappdata\MediaStation` | jak wyżej |
| (c) naprawa złego `install.json` | stan po (a); `install.json` = `{"schemaVersion":2}` (`Resolve` = `Invalid`, sprawdzone przed naprawą); te same argumenty | kod 0; `already installed`; `install.json` i `Resolve` jak w (a); exe zachowany | jak wyżej |
| zaślepka nie działa | polecenie zadania nie wskazuje funkcji sterownika | sterownik: kod 99, linia `STUB GUARD: ...` na stderr; `install.ps1` nie biegnie | test czerwony z tym komunikatem |

</intent-contract>

## Code Map

- `tools/install.ps1` -- tylko do odczytu. Parametry 47-52 (`-InstallRoot` domyślnie z `$env:LOCALAPPDATA`); nazwa paczki i wersja 74-78 (regex `^MediaStation-(\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?)-win-x64\.zip$`); exe w korzeniu zip 82-91; „already installed” 101-103; folder `.partial-<guid>` 106-117; korzeń danych 122 (`$env:LOCALAPPDATA\MediaStation` bez `-DataRoot`); `install.json` przez `.tmp` 136-150; zadanie 154-164 (pięć poleceń wprost). Błąd: `Stop-Install` pisze `install: <powód>` na stderr i `exit 1`. `exit` w skrypcie wywołanym przez `&` kończy tylko ten skrypt i ustawia `$LASTEXITCODE`.
- `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs:209-251` -- wzór uruchomienia hosta PowerShell (`ProcessStartInfo`, `ArgumentList`, `-NoProfile -NonInteractive -ExecutionPolicy Bypass -File`, odczyt strumieni po `WaitForExit`, `Kill(entireProcessTree: true)`); `FindRepoRoot` 281-292 (szuka `MediaStation.slnx`). Skopiować do nowej klasy jako prywatne metody; tego pliku nie zmieniać.
- `src/MediaStation.Core/Install/DataRootResolution.cs` -- `DataRootResolution.Resolve(InstallFile, string)`, rekordy `Resolved(string DataRoot, InstallInfo? Install)`, `InstallInfo(string? TaskName)`, `Invalid`. Core.Tests ma `ProjectReference` do Core; linkowanie nie jest potrzebne.
- `tests/MediaStation.Core.Tests/DataRootResolutionTests.cs` -- istniejąca teoria `An_invalid_file_is_invalid_and_never_falls_back_to_the_default` (exit 10 na złym pliku, na atrapach); jej nazwa idzie do `check-supervise#6`.
- `tools/coverage-map.json` -- sześć pozycji `gap` z `owner: epic-luki-mapy`. Dziś `MAP covered=18 live-only=252 gap=15`; po zmianie `covered=24 live-only=252 gap=9`. `check-install#6` i luki innych ticketów zostają.
- `tools/coverage-map.schema.md` -- reguły (tylko do odczytu): `dotnet:Namespace.Class.Method`, teoria = jedna nazwa; nazwa musi być w inwentarzu bramki jako PASS.
- `tools/test-coverage-map.ps1` -- parametry `-MapPath`, `-InventoryDir`; do przypadku ujemnego na kopii mapy.
- `tools/run-gates.ps1` -- bramka; `-Ref`, `LogDir` domyślnie `%TEMP%\mediastation-briefs\<Ref>-gate`, inwentarz w `<LogDir>\inventory\dotnet.jsonl` (format: `{"runner":"dotnet","test":"MediaStation.Core.Tests.<Klasa>.<Metoda>","result":"PASS","rows":<n>}`, sprawdzony w `kontrakt-final2-gate`).
- `tools/check-install.ps1:15-23`, `tools/check-supervise.ps1:15,30-31`, `tools/check-update.ps1:19-20`, `tools/check-hotfix-driver.ps1:14` -- treść kroków (tylko do odczytu), źródło `reason`.

## Tasks & Acceptance

**Execution:**
- [x] `tests/MediaStation.Core.Tests/InstallScriptTests.cs` -- nowa klasa `MediaStation.Core.Tests.InstallScriptTests` z czterema teoriami (dwie edycje każda): `A_good_install_with_DataRoot_makes_the_version_folder_install_json_and_the_data_folders_only_in_the_data_root` (a), `A_second_install_of_the_same_version_is_already_installed_and_keeps_the_exe` (b1), `An_install_without_DataRoot_writes_install_json_without_dataRoot_and_the_folders_in_the_default_data_root` (b2), `An_install_over_an_installed_version_repairs_a_bad_install_json` (c). Pomocniki: budowa zip (`ZipFile.Open(..., Create)`, jeden pusty wpis `MediaStation.exe`), zapis sterownika, bieg hosta z `Environment["LOCALAPPDATA"]`, odczyt rekordów zaślepek, migawka prawdziwego `%LOCALAPPDATA%\MediaStation`. Asercje według macierzy I/O; komunikat asercji ma edycję, kod wyjścia i wyjście procesu -- zamyka sześć luk jednym harnessem.
- [x] `tools/coverage-map.json` -- sześć pozycji: `status` `covered`, `tests`, nowy `reason`, bez `owner` i `run` (treść w Design Notes) -- luki zamknięte w tym samym tickecie co test.
- [x] `_bmad-output/initiative-headless-tests/tickets/epic-luki-mapy/tickets/story-install-ps1-na-maym-zip-dobra-instalacja-druga-instalacja-be-plan.md` (`## Verification`) -- zapis każdej komendy (komenda, kod wyjścia, commit, ścieżka logu, nazwy czerwonych testów).

**Acceptance Criteria:**
- Given gałąź z nową klasą, when `dotnet test tests/MediaStation.Core.Tests --filter "Category!=Desktop&FullyQualifiedName~InstallScriptTests"`, then kod 0 i 8 testów passed (4 teorie × 2 edycje), 0 skipped.
- Given bieg testów, when testy się skończą, then istnienie `config`, `data`, `profiles`, `logs` w prawdziwym `%LOCALAPPDATA%\MediaStation` jest takie jak przed biegiem, a każda rejestracja zadania jest rekordem zaślepki w `<tmp>` z nazwą `MediaStation-InstallTest-<guid>` i exe w `<tmp>`.
- Given gałąź, when `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 5.5` biegnie w tle (limit ≥ 45 min), then `GATE PASS`, kod 0, krok `coverage-map` ma linię `MAP covered=24 live-only=252 gap=9` i `MAPTEST PASS`, a `dotnet.jsonl` ma rekord `PASS` z `rows` 2 dla każdej z czterech nowych nazw.
- Given kopia mapy w `%TEMP%`, w której jedna nowa nazwa `dotnet:` jest zmieniona na `dotnet:MediaStation.Core.Tests.InstallScriptTests.No_such_test`, when `tools/test-coverage-map.ps1 -MapPath <kopia> -InventoryDir <LogDir bramki>\inventory`, then kod 1 i linia `FAIL <id>: ... is not in the inventory` dla tej pozycji.
- Given gałąź, when `git diff --stat 6c65f3ddc27592d5beed25dca61764813fee5d10 -- tools/install.ps1 tools/check-*.ps1 src`, then wynik pusty.

## Implementation Notes

- Dev 5.5, ALDER, 2026-12-11. Pliki: `tests/MediaStation.Core.Tests/InstallScriptTests.cs` (nowy: sterownik z zaślepkami, klasa `Scene`, cztery teorie po dwie edycje), `tools/coverage-map.json` (sześć pozycji `gap` -> `covered`, bez `owner` i `run`). `tools/install.ps1`, `src/`, `tools/check-*.ps1` bez zmian.
- Błąd własny w pierwszym biegu: kolejność wpisów w folderze instalacji w asercji (porządkowo `0.0.0-test.1` stoi przed `install.json`); poprawiona w asercji, kod produkcyjny bez zmian.
- Błąd własny w skrypcie edycji mapy: w PowerShell `@(@($a), $x + 'y')` łączy tablice zamiast tekstów, więc `reason` pozycji `check-update#2` i `check-supervise#2` nie dostały zdania o własnym `config` checku. Wykryte w przeglądzie (E9), poprawione.
- Zaślepki zapisują wartości parametrów jako tekst; test sprawdza je po przeglądzie (patrz Review Triage Log).

## Plan Change Log

## Review Triage Log

### 2026-12-11 — Review pass
- verdicts: 20 rows (a row groups findings of different lenses with one root; 4 lenses reported 8 + 10 + 1 + 6 items) — high 0, medium 2, low 16, false 2, maybe-false 0; patches 4, rejected 16
- findings:
  - `[medium]` `[patch]` (verification-gap, Blind 3, Edge 7) Parametry zadania (`ExecutionTimeLimit`, `Priority`, `MultipleInstances`, przełączniki baterii, `LogonType`, `RunLevel`, `AtLogOn`, `UserId`/`User`, `-Force`) są w rekordach zaślepek, ale żadna asercja ich nie czyta; zmiana w `install.ps1` przeszłaby na zielono, a żywy check jest wyłączony — poprawka: `AssertStubs` sprawdza te wartości; `reason` w mapie mówi, że żywy check zostaje dla tego, co zapisuje Task Scheduler.
  - `[medium]` `[patch]` (Edge 9) `reason` pozycji `check-update#2` i `check-supervise#2` jest identyczny z `check-install#2`, bez zdania o własnym `config` i starcie nadzorcy, które przewidywały Design Notes — poprawka: dopisane oba zdania (przyczyna: błąd mojego skryptu edycji, patrz Implementation Notes).
  - `[low]` `[patch]` (Edge 1, Edge 8, Blind 5 część) Test (c) nie sprawdza, że exe po naprawie jest zachowany, choć macierz mówi „exe zachowany” — poprawka: czas zapisu exe ustawiony na 2001-01-01 przed naprawą i sprawdzony po niej.
  - `[low]` `[patch]` (Blind 2) Odczyt `install.json` przez `File.ReadAllText` ukrywa BOM — poprawka: asercja na surowych bajtach, bez BOM.
  - `[low]` `[reject]` (Blind 1, Edge 2, Intent) Migawka prawdziwego korzenia danych sprawdza tylko istnienie czterech folderów — to wymaga macierz planu i AC 2; dowód dodatni (dane i zaślepki w `<tmp>`, brak `<tmp>\localappdata\MediaStation` z `-DataRoot`) jest w każdym teście; część o `GetFolderPath` jest fałszywa: `install.ps1` czyta `$env:LOCALAPPDATA` (`tools/install.ps1` sekcja 3), a wyścig z innym testem (Edge 2) nie istnieje: jedyny test, który wymienia `LocalApplicationData`, czyta tekst źródła (`CompositionRootStartupOrderTests.cs:262`).
  - `[false]` `[reject]` (Blind 6 część) Usunięcie `owner` i `run` w pozycjach `covered` — tak wygląda 18 istniejących pozycji `covered` i tak każe schemat; `DataRootResolutionTests.An_invalid_file_is_invalid_and_never_falls_back_to_the_default` istnieje (`tests/MediaStation.Core.Tests/DataRootResolutionTests.cs`), nazwę sprawdza też krok `coverage-map` bramki.
  - `[false]` `[reject]` (Blind 6 część) „Test (c) powinien być pod `check-install#3`” — krok 3 checku to druga instalacja, nie naprawa; naprawa należy do `check-supervise#6` (Design Notes).
  - `[low]` `[reject]` (Blind 4) Strażnik pilnuje tylko pięciu poleceń; inne `*-ScheduledTask*` trafiłyby do prawdziwego Task Scheduler — `install.ps1` ich nie woła, a zmiana skryptu przejdzie przez ten test i jego przegląd; guard dla poleceń, których nikt nie woła, to dodatkowa złożoność.
  - `[low]` `[reject]` (Blind 5, Intent) Wąski zestaw uszkodzeń `install.json` (tylko `schemaVersion` 2), brak wersji bez exe i drugiej wersji — macierz planu wymienia dokładnie ten przypadek; reszta to inne bilety.
  - `[low]` `[reject]` (Blind 6 część) Ten sam `reason` w kilku pozycjach może się rozjechać — pozycje mają jedno `id` każda i schemat nie ma odwołań; mała szansa i koszt większy niż zysk.
  - `[low]` `[reject]` (Blind 7, Edge 3, Edge 4, Edge 5, Edge 6) Brak strażnika platformy, `Kill` bez try/catch, wyciek folderu przy wyjątku w konstruktorze, brak ponowienia kasowania, kolejność stdout/stderr — tak samo robi `CoverageMapTestScriptTests`; bramka działa tylko na Windows; ryzyko małe, poprawki dodają gałęzie.
  - `[low]` `[reject]` (Blind 8) Powtórzone dane teorii — ten sam wzór co `CoverageMapTestScriptTests`; `MemberData` nie daje nic poza kosmetyką.
  - `[low]` `[reject]` (Edge 10) `reason` `check-supervise#6` nie wymienia `CompositionRootStartupOrderTests` — ten test czyta tekst źródła i dowodzi kolejności startu, nie wyniku 10; wynik 10 zostaje w żywym checku z powodem AD-18; zmiana nie zmienia tego, co mapa mówi.
  - `[low]` `[reject]` (Intent) Opis rozbieżności: pozycje `check-update#2` i `check-supervise#2` są oparte na powierzchni pliku skryptu, nie na konsumentach (Updater, nadzorca) — decyzja planu z 2026-12-11 (auto) i opis ticketu; `reason` mówi, co zostaje w żywym checku.
  - `[low]` `[reject]` (Intent) Dwie edycje PowerShell i czytnik `DataRootResolution` to rozszerzenie względem opisu — plan tak każe (Always); poprawia dowód.
  - `[low]` `[reject]` (Intent) Punkt Verify (3) „wspólny verify ticketów 1 i 3-6” nie jest w diffie — to komendy bramki, zapisane w `## Verification`.
  - `[low]` `[reject]` (Intent) Odwołanie do rejestru zadań jest pośrednie (strażnik zaślepek) — plan tak każe i sonda planu pokazała 0 prawdziwych zadań.
  - `[low]` `[reject]` (Blind 5 część) „Exe zachowany” sprawdzane czasem zapisu, nie treścią — exe jest pusty z założenia planu; czas wstecz ustawiony na 2001 wykrywa nadpisanie.
  - `[low]` `[reject]` (Blind 8 część, Edge) Dwie wartości `Limit` i kod 2 min w teście — pasuje do macierzy planu.
  - `[low]` `[reject]` (Blind 7 część) Koszt czasu ośmiu zimnych startów PowerShell — test trwa 6 s (`5.5-dev-test-3.log`), to nie problem.
  - `[low]` `[reject]` (Blind 7 część) Zgubione wyjście po timeoucie — wyjątek mówi, że drzewo procesów zatrzymano; przy zawieszeniu i tak nie ma pełnych strumieni.

## Design Notes

Decyzja (2026-12-11 (auto), plan 5.5): pozycja, która obejmuje kształt zadania, dostaje `covered` z `reason` o części żywej, nie `live-only`. Podstawa: odświeżenie epiki z 2026-12-11 („pozycja `covered` może mieć `reason` o części żywej”) i cel epiki `gap=0`. Krok checku ma jedno `id`, więc nie da się go podzielić na część plikową i część zadania.

Decyzja (2026-12-11 (auto), plan 5.5): `LOCALAPPDATA` procesu potomnego jest w `<tmp>` w każdym przypadku. Przypadki z `-DataRoot` dowodzą wtedy także, że nic nie trafia do domyślnego korzenia (`<tmp>\localappdata\MediaStation` nie istnieje).

Nowe `tests` i `reason` w mapie (prefiks nazw: `dotnet:MediaStation.Core.Tests.InstallScriptTests.`):
- `check-install#2`, `check-hotfix-driver#2`, `check-update#2`, `check-supervise#2`: test (a). `reason`: test uruchamia `tools/install.ps1` z `-DataRoot` na małym zip w PowerShell 5.1 i 7 i sprawdza folder wersji, `install.json` (także czytnikiem `DataRootResolution`) i cztery foldery danych; rejestrację zadania zastępuje zaślepka, więc zarejestrowane zadanie (wyzwalacz, akcja, principal, limit, priorytet) wymaga prawdziwego Task Scheduler i zostaje w żywym checku (AD-18). Dla `check-supervise#2` dodać, że własny `config` checku i start nadzorcy zostają w żywym checku; dla `check-update#2`, że własny `config` checku zostaje w żywym checku.
- `check-install#3`: testy (b1) i (b2). `reason`: zaślepka zadania jak wyżej (AD-18).
- `check-supervise#6`: test (c) i `dotnet:MediaStation.Core.Tests.DataRootResolutionTests.An_invalid_file_is_invalid_and_never_falls_back_to_the_default`. `reason`: wynik zadania 10 i brak procesu folderu wymagają prawdziwego Task Scheduler i aplikacji (AD-18).
- Teksty `reason` po angielsku, ASCII (jak reszta mapy).

Sterownik (wzór, sprawdzony sondą planu w obu edycjach):

```powershell
param([string]$InstallScript, [string]$StubLog, [string]$Package, [string]$InstallRoot, [string]$DataRoot = '', [string]$TaskName)
function Register-ScheduledTask { param($TaskName, $Action, $Trigger, $Principal, $Settings, [switch]$Force) Write-StubRecord 'Register-ScheduledTask' $PSBoundParameters; [pscustomobject]@{ stub = 'task' } }
# ... cztery New-ScheduledTask* tak samo; Write-StubRecord dopisuje JSON z wartościami jako tekst do $StubLog
foreach ($n in <pięć nazw>) { $c = Get-Command $n; if ($c.CommandType -ne 'Function' -or $c.ScriptBlock.File -ne $PSCommandPath) { [Console]::Error.WriteLine("STUB GUARD: $n ..."); exit 99 } }
$a = @{ Package = $Package; InstallRoot = $InstallRoot; TaskName = $TaskName }; if ($DataRoot -ne '') { $a.DataRoot = $DataRoot }
& $InstallScript @a
exit $LASTEXITCODE
```

Splat tablicą haszującą, nie tablicą tekstów: tekst `-Package` w tablicy idzie jako wartość pozycyjna. Ścieżki w asercjach porównywać porządkowo z tekstem, który test podał (bez normalizacji 8.3).

## Verification

Maszyna: ALDER (`B760 Pro RS/D4`, Windows 11 Home), sprawdzona 2026-12-11 w sesji planu. Każdy pełny bieg testów: całe wyjście do `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\5.5-<etap>-test-<k>.log`; w planie ścieżka, kod wyjścia, commit i nazwa każdego czerwonego testu.

**Commands:**
- `dotnet test tests/MediaStation.Core.Tests --filter "Category!=Desktop&FullyQualifiedName~InstallScriptTests"` -- expected: kod 0, 8 passed, 0 skipped; zapisać czas.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 5.5` w tle, limit ≥ 45 min (około 23 min) -- expected: `GATE PASS`, kod 0; `MAP covered=24 live-only=252 gap=9`; `dotnet test --filter "Category!=Desktop"` biegnie w kroku `dotnet-test`, więc osobnego pełnego `dotnet test` nie ma. `FAIL gate-mutex` = could-not-run, nie czerwień.
- Przypadek ujemny mapy (AC 4) na inwentarzu tej bramki -- expected: kod 1, `FAIL <id>: ... is not in the inventory`.
- `Select-String` na `<LogDir>\inventory\dotnet.jsonl` dla `InstallScriptTests` -- expected: 4 rekordy `PASS`, `rows` 2.
- `git diff --stat 6c65f3ddc27592d5beed25dca61764813fee5d10 -- tools/install.ps1 tools/check-*.ps1 src` -- expected: pusto.

**Live (not-applicable: live checks off):**
- `tools/check-install.ps1` kroki 2 i 3, `tools/check-hotfix-driver.ps1` krok 2, `tools/check-update.ps1 -GitHub` krok 2, `tools/check-supervise.ps1 -Netflix` kroki 2 i 6 (prawdziwy Task Scheduler, wynik zadania 10): `not-applicable`, powód `live checks off`.

**Record (plan, ALDER B760 Pro RS/D4, 2026-12-11, baza `6c65f3ddc27592d5beed25dca61764813fee5d10`):**
- Sonda wykonalności (nie test, poza repo): `pwsh -NoProfile -ExecutionPolicy Bypass -File %TEMP%\mediastation-briefs\5.5-plan-probe\run-probe.ps1 -Repo <worktree>`, kod 0, 3,8 s, log `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\5.5-plan-probe\probe-1.log`. W PowerShell 7.7.1 i 5.1.26100: osłona zaślepek `ok`; (a), (b1), (c), (b2) kod 0 z oczekiwanymi plikami i `install.json`; czas exe zachowany; 20 rekordów zaślepek, żadnego prawdziwego zadania; prawdziwy `%LOCALAPPDATA%\MediaStation` przed i po: `config=True data=False profiles=False logs=True`. Zmiana `tools/install.ps1` nie jest potrzebna.
- Pełnych biegów testów w planie nie było.

**Record (dev, ALDER B760 Pro RS/D4, 2026-12-11/12):**
- `dotnet test tests/MediaStation.Core.Tests --filter "Category!=Desktop&FullyQualifiedName~InstallScriptTests"`: bieg 1 (commit `f4ce245b`, przed poprawką asercji kolejności wpisów) kod 2, 8 czerwonych (`InstallScriptTests`, wszystkie 8 wierszy teorii), log `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\5.5-dev-test-1.log`; bieg 2 (po poprawce) kod 0, 8 passed, 0 skipped, 7,9 s, log `5.5-dev-test-2.log`; bieg 3 (commit `1b78bced`, po przeglądzie) kod 0, 8 passed, 0 skipped, 6,3 s, log `5.5-dev-test-3.log`.
- Bramka 1 (`pwsh -NoProfile -File tools/run-gates.ps1 -Ref 5.5`, commit `1b78bced`, 19:07): `GATE FAIL`; jedyny czerwony krok `npm-test-edge` (12 testów L3 w `netflix-browsing.edge.test.ts` i `netflix-detail.edge.test.ts`, "Edge cleanup failed"), więc `coverage-map` też FAIL (brak rekordów vitest-edge). Przyczyna: bilet 5.2 uruchamiał w tym samym czasie testy obciążeniowe na tej maszynie (decyzja Epic Leada 2026-12-11 (auto)); nie kod tego biletu. Log `5.5-dev-gate-console.log`.
- Bramka 2 (tak samo, po końcu bramki 5.2, bez `__COMPAT_LAYER`, commit `1b78bced`, start 23:54, koniec 00:14): `GATE PASS`, kod 0. `DOTNET passed=6385 failed=0 skipped=0 desktopExcluded=110`; `RUNNER dotnet passed=3782`, `vitest passed=2476`, `vitest-edge passed=111`, `node passed=131`, `selftest passed=5120`, `check passed=1430 skipped=16` (wszystkie `failed=0`); `MAP covered=24 live-only=252 gap=9`. Log `5.5-dev-gate-2-console.log`.
- `dotnet.jsonl` bramki 2: cztery rekordy `InstallScriptTests` `PASS`, `rows` 2.
- Przypadek ujemny mapy (kopia z jedną nazwą zmienioną na `InstallScriptTests.No_such_test`, `-InventoryDir` bramki 2): kod 1, `FAIL check-supervise#6: the test "dotnet:MediaStation.Core.Tests.InstallScriptTests.No_such_test" is not in the inventory`, `MAPTEST FAIL: 1 problems`.
- `git diff --stat 6c65f3dd -- tools/install.ps1 tools/check-*.ps1 src`: pusto.
- Żywe pozycje (`check-install` kroki 2 i 3, `check-hotfix-driver` krok 2, `check-update -GitHub` krok 2, `check-supervise -Netflix` kroki 2 i 6): `not-applicable`, powód `live checks off`.

### Merge of master 2026-12-12

Maszyna: ALDER (`B760 Pro RS/D4`, Windows 11 Home). Sesja `Dev 5.5 #2`, bez skilla. Powód: Epic Lead nie mógł zmergować gałęzi, bo `master` poszedł do przodu (bilet 5.2, merge `9f137a22`).

- Baza `6c65f3dd` jest przodkiem HEAD (`git merge-base --is-ancestor`, kod 0). Gałąź przed merge: `3d673c19`, czysta.
- `git merge --no-edit master`: konflikt. Commit merge: `a9854782cea8508aa1277a16f0eb24da13f3a4f1`.
- Plik konfliktów (`C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\5.5-dev-2-conflicts.txt`) ma jeden plik:
  - `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: obie strony dopisały na końcu pliku. Rozwiązanie: wpis `DW-479` z `master` bez zmian, po nim puste wiersze i trzy wpisy gałęzi `DW-NEW-5.5-1`..`3` bez zmian i bez numeracji. `git diff master` pokazuje tylko dodane wpisy 5.5 i znak końca wiersza po `DW-479`.
  - `build-metrics.jsonl` (epic-luki-mapy) scalił się sam.
- Koniec merge: `git diff --name-only --diff-filter=U` nic nie wypisuje; `git grep -n -E "^(<<<<<<<|>>>>>>>)( |$)"` nie znajduje znacznika.
- Bez przeglądu: konflikty tylko w `_bmad-output/`.
- `dotnet test tests/MediaStation.Core.Tests --filter "Category!=Desktop&FullyQualifiedName~InstallScriptTests"` (na commicie merge `a9854782`): kod 0, 8 passed, 0 failed, 0 skipped, 5,0 s, log `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\5.5-dev-2-test-1.log`.
- Pełna bramka nie biegła (zgodnie z zadaniem: biegnie ją Epic Lead na scalonym drzewie).

## Auto Run Result

Status: ready-for-dev (halt po planowaniu, zgodnie z wywołaniem `5.5 full. Halt after planning.`). Maszyna: ALDER. Plan przeszedł bramkę READY FOR DEVELOPMENT po jednej poprawce (usunięte AC, które wskazywało na kod zamiast na wynik). Brak warunku blokującego.

## Independent review

Przegląd niezależny (`bmad-review`, pełny: soczewki adversarial, edge-case-hunter, verification-gap; editorial pominięte, bo treść to diff kodu), sesja „Review 5.5”, ALDER (`B760 Pro RS/D4`, Windows 11 Home), 2026-12-12. Diff `6c65f3dd..1b78bced` bez planu; `claims` = ten plan, tylko dla edge-case-hunter. Soczewki zgłosiły 13 + 5 + 2 pozycje. Wiersz łączy pozycje o tej samej przyczynie. Decyzje: (auto).

**Triage:**
- `[patch]` (adversarial 6, edge 1, verification-gap 1) `reason` pozycji `check-supervise#6` mówił, że `DataRootResolutionTests.An_invalid_file_is_invalid_and_never_falls_back_to_the_default` sprawdza wyjście 10. Ten test sprawdza tylko wynik `Invalid` czytnika. Poprawka: `reason` mówi, że test sprawdza `Invalid` na atrapach, a wyjście 10 przed logiem, wynik zadania 10 i brak procesu zostają w żywym checku (AD-18).
- `[patch]` (adversarial 4, verification-gap 2) `UserId` principal sprawdzany tylko jako niepusty, a `User` wyzwalacza tylko względem jakiegoś principal. Poprawka: oba równe `WindowsIdentity.GetCurrent().Name` procesu testu (ten sam użytkownik co proces potomny, `install.ps1:155`).
- `[patch]` (adversarial 3) Nic nie sprawdzało, że `Register-ScheduledTask` dostaje obiekty czterech innych zaślepek. Poprawka: `Action`, `Trigger`, `Principal`, `Settings` równe `@{stub=action}`, `@{stub=trigger}`, `@{stub=principal}`, `@{stub=settings}`.
- `[patch]` (adversarial 9) Edycja hosta nie była sprawdzana; inny `pwsh` na PATH dawałby fałszywe „5.1 i 7” w mapie. Poprawka: sterownik pisze rekord `PSHost` z `$PSVersionTable.PSVersion.Major`; test: `pwsh` ≥ 7, `powershell` = 5, jeden rekord na bieg.
- `[patch]` (edge 4) Ostatnia linia stdout zlewała się z pierwszą linią stderr. Poprawka: `output + "\n" + error`.
- `[patch]` (edge 5) `GetInt32` rzuca wyjątek dla liczby spoza Int32 zamiast dać asercję z wyjściem. Poprawka: `TryGetInt32`.
- `[defer]` (adversarial 7, 8, 13) Brak przypadków błędnych i uszkodzonych: błąd zapisu `install.json` przed zadaniem, folder wersji bez exe, pozostały `.tmp`, ucięty JSON, ścieżki względne, ze spacją i z polską literą. Poza macierzą planu → DW-NEW-5.5-1.
- `[defer]` (adversarial 12) Dobry bieg nie sprawdza stderr; asercja „stderr pusty” wymaga najpierw sprawdzenia rekordów CLIXML w 5.1 → DW-NEW-5.5-2.
- `[defer]` (adversarial 2) Strażnik nie wykrywa wywołań z nazwą modułu (`ScheduledTasks\Register-ScheduledTask`); `install.ps1` dziś tak nie woła → DW-NEW-5.5-3.
- `[reject]` (adversarial 1, edge 2) Migawka prawdziwego korzenia danych sprawdza tylko istnienie folderów. Izolację dowodzi wynik dodatni: (b2) robi cztery foldery w `<tmp>\localappdata\MediaStation`, więc `LOCALAPPDATA` potomka jest w `<tmp>`; przypadki z `-DataRoot` podają bezwzględne `-InstallRoot` i `-DataRoot`, a brak `<tmp>\localappdata\MediaStation` jest sprawdzany. Migawka to wymóg AC 2, nie jedyny dowód.
- `[reject]` (adversarial 5) Podział kroku na `covered` i `live-only` — krok checku ma jedno `id`; decyzja planu 2026-12-11 (auto) w Design Notes i odświeżenie epiki pozwalają `covered` z `reason` o części żywej.
- `[reject]` (edge 3) `$StubLog` przez zakres dynamiczny — `install.ps1` nie ma tej zmiennej; `$script:` w funkcji wołanej z `install.ps1` wskazałby zakres `install.ps1`, więc poprawka nie jest pewniejsza.
- `[reject]` (adversarial 10) Ciche `Dispose` — ten sam wzór co `CoverageMapTestScriptTests`; poprzedni przegląd odrzucił to samo (Edge 5).
- `[reject]` (adversarial 11) Czas i limit 2 min — klasa trwa około 5 s (`5.5-review-test-1.log`); bramka 20 min jak bramka 2 planu.

**Weryfikacja (ALDER, 2026-12-12):**
- `dotnet test tests/MediaStation.Core.Tests --filter "Category!=Desktop&FullyQualifiedName~InstallScriptTests"` po poprawkach: kod 0, 8 passed, 0 failed, 0 skipped, 5,1 s; log `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\5.5-review-test-1.log`.
- Bramka `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 5.5` (w tle, bez `__COMPAT_LAYER`, 00:19–00:39, drzewo = commit `b915e2f9`; bramka 5.2 nie biegła): `GATE PASS`, kod 0. `DOTNET passed=6385 failed=0 skipped=0 desktopExcluded=110`; `RUNNER dotnet passed=3782`, `vitest passed=2476`, `vitest-edge passed=111`, `node passed=131`, `selftest passed=5120`, `check passed=1430 skipped=16` (wszystkie `failed=0`); `PASS coverage-map`, `MAP covered=24 live-only=252 gap=9`. Log `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\5.5-review-gate.log`.
- `dotnet.jsonl` tej bramki: cztery rekordy `InstallScriptTests` `PASS`, `rows` 2.
- `git diff --stat 6c65f3dd -- tools/install.ps1 tools/check-*.ps1 src tools/run-gates.ps1`: pusto; self-testy bramki niepotrzebne.
- Żywe pozycje: `not-applicable`, powód `live checks off`.
