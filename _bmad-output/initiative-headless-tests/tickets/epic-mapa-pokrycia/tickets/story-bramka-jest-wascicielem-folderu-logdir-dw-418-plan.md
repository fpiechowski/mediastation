---
title: 'Bramka jest właścicielem folderu -LogDir (DW-418)'
type: bugfix
ticket: 1
created: '2026-12-03'
status: ready-for-dev
baseline_revision: ''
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

**Problem:** `tools/run-gates.ps1` czyści dziś tylko `<LogDir>\trx` i `<LogDir>\selftests`, z `$ErrorActionPreference = 'Continue'` i bez sprawdzenia wyniku. Plik starego biegu (np. zajęty TRX albo stary `check-netflix-pause-*.out.txt`) zostaje i wchodzi do liczb bramki (DW-418). Następne tickety epiki zapisują inwentarz do `<LogDir>\inventory\`, więc liczby muszą pochodzić tylko z plików tego biegu (AD-20, „Folder `-LogDir`”).

**Approach:** Skrypt zostaje właścicielem całego folderu `-LogDir`. Pod mutexem, przed pierwszym krokiem, nowa funkcja `Initialize-GateLogDir` usuwa folder, ale tylko folder z plikiem znacznika `.gate-logdir`; potem tworzy folder na nowo i zapisuje znacznik. Folder bez znacznika, który nie jest pusty, zostaje nietknięty. Gdy folderu nie da się przygotować, bieg drukuje `FAIL gate-logdir` z powodem i `GATE FAIL`, a żaden krok nie biegnie.

## Boundaries & Constraints

**Always:**
- Kolejność: mutex, potem folder. Bez mutexu (`FAIL gate-mutex`) skrypt nie dotyka folderu.
- Usuwanie folderu jest tylko w `Initialize-GateLogDir`, tylko gdy znacznik istnieje. Znacznik jest usuwany ostatni: najpierw dzieci folderu poza znacznikiem, potem folder. Gdy plik jest zajęty, znacznik zostaje, a następny bieg może folder wyczyścić.
- Każde `Remove-Item` i tworzenie folderu oraz znacznika z `-ErrorAction Stop` (albo metoda .NET, która rzuca wyjątek) w `try/catch`; skrypt ma `$ErrorActionPreference = 'Continue'`, więc bez tego błąd byłby cichy.
- `FAIL gate-logdir` ma ten sam kształt co `FAIL gate-mutex`: `Write-StepVerdict -Name 'gate-logdir' ... -Ok $false -Reason <powód> -LogPath ''`, potem `Write-Host 'GATE FAIL'`, exit 1, bez linii `DOTNET` i `CHECKS`.
- Pusty folder bez znacznika jest dozwolony: skrypt zapisuje w nim znacznik i biegnie dalej.
- `tools/run-gates.ps1` zostaje czystym ASCII (test `The_script_is_plain_ASCII_...`). Kod i komentarze po angielsku, styl ASD-STE100.
- Skrypt działa w Windows PowerShell 5.1 i w pwsh 7 (self-test w obu).

**Never:**
- Nie usuwać folderu bez znacznika, który nie jest pusty, ani jego części; nie zapisywać w nim znacznika.
- Bez nowych kroków bramki, bez plików inwentarza, bez `<LogDir>\inventory\` (tickety 3.5, 3.6).
- Bez zmiany domyślnego `-LogDir` (`RUNNER_TEMP` z AD-20 i DW-416 to ticket CI, 3.25), bez zmian w `ci.yml`, `release.yml`, `_bmad/custom/fp-lead-core.toml`, `AGENTS.md` i architekturze.
- Bez rozpoznawania „starego folderu bramki bez znacznika” po nazwach plików: to osłabiłoby regułę znacznika.
- Bez zmiany tego, co robią i sprawdzają istniejące kroki.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Brak folderu | `-LogDir` nie istnieje | Skrypt tworzy folder i `.gate-logdir`; kroki biegną jak dziś | Brak |
| Stary bieg (`logdir-stale`) | Folder ma `.gate-logdir`, `stale-old-run.txt`, `inventory\stale.json` i `trx\Old\net10.0_x64\old.trx` z wynikiem `Failed` | Stare pliki znikają; znacznik jest; `DOTNET passed=3 failed=0 skipped=0`, `GATE PASS`, exit 0 | Brak |
| Pusty bez znacznika (`logdir-empty`) | Folder istnieje, pusty, bez `.gate-logdir` | Skrypt zapisuje znacznik; `GATE PASS`, exit 0 | Brak |
| Obcy folder (`logdir-foreign`) | Folder bez `.gate-logdir` z plikiem `foreign.txt` | `FAIL gate-logdir` z powodem: ścieżka, brak `.gate-logdir`, folder niepusty; `GATE FAIL`, exit 1; `foreign.txt` jest, znacznika nie ma, nie ma `dotnet-test.log` | Powód mówi, co zrobić: usunąć folder albo dać inny `-LogDir` |
| Plik zajęty (`logdir-locked`) | Folder z `.gate-logdir` i `trx\Old\locked.trx` otwartym z `FileShare.None` przez proces self-testu | Po 3 próbach (co 500 ms) `FAIL gate-logdir` z powodem `could not delete <LogDir>: <komunikat wyjątku>`; `GATE FAIL`, exit 1; znacznik zostaje; nie ma `dotnet-test.log` | Żaden krok nie biegnie |
| Ścieżka to plik (`logdir-file`) | `-LogDir` wskazuje istniejący plik | `FAIL gate-logdir` z powodem `could not make <LogDir>: <komunikat>`; `GATE FAIL`, exit 1; plik nietknięty | Ta sama gałąź co każda porażka tworzenia folderu lub znacznika |
| Mutex zajęty | Inny bieg trzyma mutex do końca czasu | `FAIL gate-mutex` jak dziś; folder nietknięty | Bez zmian |

</intent-contract>

## Code Map

- `tools/run-gates.ps1:632-681` -- ciało główne. Linie 652-654 (`New-Item ... $LogDir -Force` i dwa `Remove-Item` dla `$trxDir`, `$selftestsDir`) zastępuje wywołanie `Initialize-GateLogDir -Path $LogDir`. Gałąź `if (-not $held)` (linie 646-650) to wzór dla `FAIL gate-logdir`. Po zmianie w ciele głównym (tekst po `if ($SelfTest) { exit (Invoke-SelfTest) }`) nie ma żadnego `Remove-Item`.
- `tools/run-gates.ps1:469-483` -- `Get-GateMutex`; nowa funkcja `Initialize-GateLogDir` stoi obok (przed `Start-MutexHolder`), a stała `$logDirMarker = '.gate-logdir'` przy innych stałych na górze (obok `$dw217Line`, linie 97-99).
- `tools/run-gates.ps1:371-383` -- `Write-StepVerdict`; użyć jej bez zmian.
- `tools/run-gates.ps1:526-628` -- `Invoke-SelfTest`: tablica `$cases` (linie 530-557), pętla z holderem mutexu (571-599), sprawdzenia wyniku (601-610), sprzątanie `$base` (624). Nowe pola przypadku: `Seed` (`stale|empty|foreign|locked|file`), `Present` i `Absent` (ścieżki względem `<folder>\gate`). Wzór pól opcjonalnych: `$case.PSObject.Properties['GoneFile']`.
- `tools/run-gates.ps1:1-81` -- nagłówek. Zdanie w linii 32 („the script clears <LogDir>\selftests before step 1”) i `.PARAMETER LogDir` (58-59) opisują dzisiejsze czyszczenie; dopasować do nowego.
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` -- testy tekstu skryptu; `ReadScript()`, wzór wycinania ciała funkcji w `The_self_test_of_the_gate_does_not_call_...` (linie 114-119).
- `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs:14-15` -- `MinimumCases = 23` i komentarz; uruchamia `pwsh ... run-gates.ps1 -SelfTest`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- wpis `### DW-418` (`status: open`, linia Update Winstona). Wzór zamknięcia: linia `Update <data> (auto), Dev <ref> (...), ran on <maszyna>: zamknięte. ...` i `status: done`.
- Nie zmieniać: `Get-TrxCounts`, `Get-PauseOutputProblems`, `Get-GateSteps`, tabel kroków, `Invoke-EdgeStep`, `Invoke-MapStep`, `tools/run-all-check-selftests.ps1` (tworzy `-OutputDir` sam), testów workflowów.

## Tasks & Acceptance

**Execution:**
- [ ] `tools/run-gates.ps1` -- dodać `$logDirMarker = '.gate-logdir'` i funkcję `Initialize-GateLogDir` (param `[string]$Path`, zwraca `''` albo powód) według Design Notes; w ciele głównym w gałęzi `else` (mutex wzięty) wywołać ją przed `Get-GateSteps`, zmierzyć jej czas stoperem, a dla niepustego powodu wypisać `FAIL gate-logdir` i `GATE FAIL` bez kroków; usunąć linie 652-654 -- jedno miejsce przygotowania folderu, pod mutexem, z FAIL zamiast cichego błędu.
- [ ] `tools/run-gates.ps1` -- w `Invoke-SelfTest` dodać funkcję seed (np. `New-LogDirSeed -Seed <nazwa> -GateDir <folder>\gate`, zwraca otwarty `FileStream` dla `locked`, inaczej `$null`), pięć przypadków z macierzy (`logdir-stale` i `logdir-empty` na stubie `all-pass`, exit zero; `logdir-foreign`, `logdir-locked`, `logdir-file` z exit nonzero, `Has` = `FAIL gate-logdir `, fragment powodu, `GATE FAIL`; `Not` = `PASS dotnet-test`, `DOTNET passed=`, `GATE PASS`), sprawdzenia `Present`/`Absent` po biegu dziecka i `Present = @('.gate-logdir')` w `all-pass`; zamknąć strumień w `finally` przed sprzątaniem `$base` -- dowód zachowania w obu edycjach PowerShell.
- [ ] `tools/run-gates.ps1` -- nagłówek: akapit o folderze `-LogDir` (znacznik, usunięcie pod mutexem, `FAIL gate-logdir`, folder bez znacznika nietknięty), poprawione zdanie z linii 32 i `.PARAMETER LogDir` -- opis zgodny z kodem.
- [ ] `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` -- nowe testy tekstu: (a) `$logDirMarker = '.gate-logdir'` jest raz; `function Initialize-GateLogDir` jest raz; w jej ciele pierwsze `Remove-Item` stoi po sprawdzeniu „bez znacznika i niepusty, to `return`” i wewnątrz gałęzi `if ($hasMarker)`; (b) ciało główne nie ma `Remove-Item`, ma jedno `Initialize-GateLogDir -Path $LogDir` po `$held =` i przed `Get-GateSteps -TrxDir`, i ma `-Name 'gate-logdir'`; (c) tablica `$cases` ma `Name = 'logdir-stale'`, `'logdir-empty'`, `'logdir-foreign'`, `'logdir-locked'`, `'logdir-file'` -- strażnik, że skrypt nie czyści folderu bez znacznika (verify 3).
- [ ] `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs` -- `MinimumCases = 28`, komentarz „28 cases (ticket 3.1: 23 before)” -- spadek liczby przypadków jest czerwony.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- wpis DW-418: linia `Update`, w kształcie wzoru z Code Map, z autorem `Dev 3.1 (epic-mapa-pokrycia)`, maszyną ustaloną według AGENTS.md („Current machine”), słowem „zamknięte”, pełnym SHA commitu poprawki i dowodem (self-test w obu edycjach, `dotnet test`, bramka); linia `status:` zmieniona na `done` -- ticket zamyka DW-418.

**Acceptance Criteria:**
- Given gałąź z tą zmianą, when `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` i `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` biegną, then każdy kończy się exit 0 i linią `SELFTEST PASS (28 cases)`, a linie `PASS selftest logdir-stale`, `logdir-empty`, `logdir-foreign`, `logdir-locked`, `logdir-file` są w wyjściu.
- Given folder `-LogDir` bez `.gate-logdir` z jednym plikiem, when bramka biegnie z tym `-LogDir`, then wyjście ma `FAIL gate-logdir` z powodem i ostatnią linię `GATE FAIL`, exit 1, a plik ma tę samą zawartość co przed biegiem (przypadek `logdir-foreign`).
- Given gałąź z tą zmianą, when `dotnet test MediaStation.slnx --filter "Category!=Desktop"` biegnie, then exit 0, 0 nieudanych, 0 pominiętych, w tym `RunGatesScriptTests` i `RunGatesSelfTestTests`.
- Given świeży `%TEMP%\mediastation-briefs\3.1-gate` (nie istnieje przed biegiem), when `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.1` biegnie raz, then ostatnia linia to `GATE PASS`, exit 0, a folder ma `.gate-logdir`.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

Kształt funkcji (szkic, nie gotowy kod):

```powershell
function Initialize-GateLogDir {
    param([string]$Path)
    $markerPath = Join-Path $Path $logDirMarker
    if (Test-Path -LiteralPath $Path -PathType Container) {
        $hasMarker = Test-Path -LiteralPath $markerPath -PathType Leaf
        $children = @(Get-ChildItem -LiteralPath $Path -Force)
        if (-not $hasMarker -and $children.Count -gt 0) { return '<Path> has no .gate-logdir file and is not empty: ...' }
        if ($hasMarker) { # up to 3 attempts, 500 ms apart: children except the marker, then the folder
            ... Remove-Item -LiteralPath <child or $Path> -Recurse -Force -ErrorAction Stop ...
            # on the last failed attempt: return 'could not delete <Path>: <exception message>'
        }
    }
    try { [void][System.IO.Directory]::CreateDirectory($Path); [System.IO.File]::WriteAllText($markerPath, '<one ASCII line>') }
    catch { return 'could not make <Path>: <exception message>' }
    return ''
}
```

- Ścieżka, która jest plikiem, nie potrzebuje osobnej gałęzi: `Test-Path -PathType Container` daje false, a `CreateDirectory` rzuca wyjątek. Ta sama gałąź łapie brak uprawnień.
- Ponowienia (3 próby co 500 ms) chronią przed chwilowym uchwytem (indeksator, antywirus, „directory not empty” w 5.1); przypadek `logdir-locked` trwa przez to około 1 s dłużej.
- Jednorazowe przejście: foldery `%TEMP%\mediastation-briefs\<ref>-gate` z biegów sprzed tego ticketu nie mają znacznika (na ALDER jest ich 17, np. `ci-gate`, `2.14-gate`). Bieg z takim `-Ref` da `FAIL gate-logdir` z powodem, który nazywa folder. To jest zamierzone (reguła znacznika); folder trzeba usunąć ręcznie albo użyć nowego `-Ref`. Na czystym runnerze GitHub nic się nie zmienia.
- Folder bramki nie ma dowiązań (junction); skrypt ich nie tworzy, więc `Remove-Item -Recurse` ich nie spotyka.
- Czas bramki: brak nowego kroku; usunięcie folderu to ułamek sekundy.

## Verification

**Commands:**
- `dotnet test tests/MediaStation.Core.Tests --filter "Category!=Desktop&FullyQualifiedName~RunGates"` -- expected: exit 0, nowe testy tekstu i `RunGatesSelfTestTests` zielone.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` -- expected: exit 0, ostatnia linia `SELFTEST PASS (28 cases)`.
- `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` -- expected: exit 0, ostatnia linia `SELFTEST PASS (28 cases)`.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- expected: exit 0, 0 failed, 0 skipped. Całe wyjście każdego pełnego biegu do pliku, który podaje brief etapu (np. `%TEMP%\mediastation-briefs\3.1-dev-test-<k>.log`); ścieżkę i nazwę każdego czerwonego testu zapisać w planie.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.1 *> $env:TEMP\mediastation-briefs\3.1-dev-gate.log`, raz, po wszystkich zmianach -- expected: exit 0, ostatnia linia `GATE PASS`, `DOTNET ... failed=0 skipped=0`; przed biegiem sprawdzić, że `%TEMP%\mediastation-briefs\3.1-gate` nie istnieje albo ma `.gate-logdir`.

Każdą komendę zapisać w planie z kodem wyjścia i commitem, na którym biegła.

**Live (not-applicable: live checks off):**
- Brak pozycji żywych w tym tickecie: bramka nie uruchamia aplikacji, Edge ani konta. Każda pozycja żywa jest `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: ready-for-dev. Etap planu (bmad-build-auto, `3.1 full. Halt after planning.`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `aeff50822afa54ca73f0b1dc7717b60a9e8a591a`. Bez testów i bez bramki w tym etapie (brief). Ryzyko `medium` z wpisu, bez podniesienia: znacznik chroni obce foldery, a self-test pokrywa każdą gałąź.
