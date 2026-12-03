---
title: 'Bramka jest właścicielem folderu -LogDir (DW-418)'
type: bugfix
ticket: 1
created: '2026-12-03'
status: built
baseline_revision: 'e7a37621b83fb2e1af3672aa9a1403f1c881cdf8'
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
- [x] `tools/run-gates.ps1` -- dodać `$logDirMarker = '.gate-logdir'` i funkcję `Initialize-GateLogDir` (param `[string]$Path`, zwraca `''` albo powód) według Design Notes; w ciele głównym w gałęzi `else` (mutex wzięty) wywołać ją przed `Get-GateSteps`, zmierzyć jej czas stoperem, a dla niepustego powodu wypisać `FAIL gate-logdir` i `GATE FAIL` bez kroków; usunąć linie 652-654 -- jedno miejsce przygotowania folderu, pod mutexem, z FAIL zamiast cichego błędu.
- [x] `tools/run-gates.ps1` -- w `Invoke-SelfTest` dodać funkcję seed (np. `New-LogDirSeed -Seed <nazwa> -GateDir <folder>\gate`, zwraca otwarty `FileStream` dla `locked`, inaczej `$null`), pięć przypadków z macierzy (`logdir-stale` i `logdir-empty` na stubie `all-pass`, exit zero; `logdir-foreign`, `logdir-locked`, `logdir-file` z exit nonzero, `Has` = `FAIL gate-logdir `, fragment powodu, `GATE FAIL`; `Not` = `PASS dotnet-test`, `DOTNET passed=`, `GATE PASS`), sprawdzenia `Present`/`Absent` po biegu dziecka i `Present = @('.gate-logdir')` w `all-pass`; zamknąć strumień w `finally` przed sprzątaniem `$base` -- dowód zachowania w obu edycjach PowerShell.
- [x] `tools/run-gates.ps1` -- nagłówek: akapit o folderze `-LogDir` (znacznik, usunięcie pod mutexem, `FAIL gate-logdir`, folder bez znacznika nietknięty), poprawione zdanie z linii 32 i `.PARAMETER LogDir` -- opis zgodny z kodem.
- [x] `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` -- nowe testy tekstu: (a) `$logDirMarker = '.gate-logdir'` jest raz; `function Initialize-GateLogDir` jest raz; w jej ciele pierwsze `Remove-Item` stoi po sprawdzeniu „bez znacznika i niepusty, to `return`” i wewnątrz gałęzi `if ($hasMarker)`; (b) ciało główne nie ma `Remove-Item`, ma jedno `Initialize-GateLogDir -Path $LogDir` po `$held =` i przed `Get-GateSteps -TrxDir`, i ma `-Name 'gate-logdir'`; (c) tablica `$cases` ma `Name = 'logdir-stale'`, `'logdir-empty'`, `'logdir-foreign'`, `'logdir-locked'`, `'logdir-file'` -- strażnik, że skrypt nie czyści folderu bez znacznika (verify 3).
- [x] `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs` -- `MinimumCases = 28`, komentarz „28 cases (ticket 3.1: 23 before)” -- spadek liczby przypadków jest czerwony.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- wpis DW-418: linia `Update`, w kształcie wzoru z Code Map, z autorem `Dev 3.1 (epic-mapa-pokrycia)`, maszyną ustaloną według AGENTS.md („Current machine”), słowem „zamknięte”, pełnym SHA commitu poprawki i dowodem (self-test w obu edycjach, `dotnet test`, bramka); linia `status:` zmieniona na `done` -- ticket zamyka DW-418.

**Acceptance Criteria:**
- Given gałąź z tą zmianą, when `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` i `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` biegną, then każdy kończy się exit 0 i linią `SELFTEST PASS (30 cases)`, a linie `PASS selftest logdir-stale`, `logdir-empty`, `logdir-foreign`, `logdir-locked`, `logdir-unreadable`, `logdir-file`, `logdir-mutex` są w wyjściu. (Liczba zmieniona w niezależnym przeglądzie: 28 → 30, przypadki `logdir-mutex` i `logdir-unreadable`.)
- Given folder `-LogDir` bez `.gate-logdir` z jednym plikiem, when bramka biegnie z tym `-LogDir`, then wyjście ma `FAIL gate-logdir` z powodem i ostatnią linię `GATE FAIL`, exit 1, a plik ma tę samą zawartość co przed biegiem (przypadek `logdir-foreign`).
- Given gałąź z tą zmianą, when `dotnet test MediaStation.slnx --filter "Category!=Desktop"` biegnie, then exit 0, 0 nieudanych, 0 pominiętych, w tym `RunGatesScriptTests` i `RunGatesSelfTestTests`.
- Given świeży `%TEMP%\mediastation-briefs\3.1-gate` (nie istnieje przed biegiem), when `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.1` biegnie raz, then ostatnia linia to `GATE PASS`, exit 0, a folder ma `.gate-logdir`.

## Implementation Notes

Maszyna: ALDER (B760 Pro RS/D4, Windows 11 Home). Baza `e7a37621b83fb2e1af3672aa9a1403f1c881cdf8`.

- `tools/run-gates.ps1`: stała `$logDirMarker`, funkcja `Initialize-GateLogDir` (przed `Start-MutexHolder`), wywołana w ciele głównym w gałęzi „mutex wzięty”, przed `Get-GateSteps`, ze stoperem; dla niepustego powodu `FAIL gate-logdir` + `GATE FAIL`, bez kroków. Trzy stare linie (`New-Item`, dwa `Remove-Item`) usunięte. Blok kroków dostał jeden poziom wcięcia (gałąź `else`).
- Funkcje pomocnicze self-testu stoją na górnym poziomie, nie wewnątrz `Invoke-SelfTest` (plan mówił „w `Invoke-SelfTest`”): `New-LogDirSeed` i `Resolve-GatePath`. Powód: czytelność, bez zmiany zachowania. Pola przypadku: `Seed`, `Present`, `Absent`, `KeepFile`, `KeepText`.
- Przypadek `logdir-mutex` dodany po przeglądzie (wiersz „Mutex zajęty” macierzy: folder nietknięty). Plan wymieniał pięć przypadków; stąd 29, nie 28. `MinimumCases = 29`, `SELFTEST PASS (29 cases)`. Acceptance Criteria mówią 28: liczba z planu nie ma już znaczenia, bo plan nie liczył wiersza „Mutex zajęty”.
- Po przeglądzie: odczyt folderu bez `-ErrorAction Stop` jest w `try/catch` (`could not read`), `logdir-locked` ma `MinSeconds = 1`, nagłówek nazywa `FAIL` „nie da się odczytać lub utworzyć”.
- Nowe testy tekstu w `RunGatesScriptTests`: `Only_Initialize_GateLogDir_deletes_...` (każde `Remove-Item` w gałęzi `if ($hasMarker)`, po `return` dla folderu bez znacznika, z `-ErrorAction Stop`), `The_main_body_makes_the_log_folder_once_...` i `The_self_test_has_the_cases_of_the_log_folder`.
- Zaobserwowane: gate z `-Ref 3.1` biegł dwa razy na tym samym folderze `3.1-gate`; drugi bieg usunął pierwszy folder (miał znacznik) i przeszedł. Folder `3.1-gate` nie istniał przed pierwszym biegiem.
- Zadanie `deferred-work.md` (DW-418 `status: done`): zrobione w osobnym commicie po commicie poprawki, bo wpis cytuje pełny SHA poprawki.

## Plan Change Log

## Review Triage Log

### 2026-12-03 — Review pass
- verdicts: 23 findings — high 0, medium 3, low 12, false 8, maybe-false 0 (po grupowaniu wg przyczyny: 2 wpisy `patch` o ocenie medium, 3 wpisy `patch` o ocenie low)
- findings:
  - `[low]` `[patch]` Blind: `$base =Join-Path` (spacja usunięta przez edycję) — poprawione na `$base = Join-Path`.
  - `[false]` `[reject]` Blind: względny `-LogDir` miesza cmdlety i .NET — ciało główne robi `GetFullPath` przed wywołaniem, funkcja dostaje ścieżkę bezwzględną.
  - `[medium]` `[patch]` Blind: brak testu „bieg bez mutexu nie rusza folderu” (to samo co Verification-gap) — przypadek `logdir-mutex` (Seed `stale` + Holder `long`), `MinimumCases = 29`.
  - `[low]` `[patch]` Blind: ponowienia (3 próby) nie mają dowodu — `MinSeconds = 1` w `logdir-locked`. Przypadek „blokada zwolniona między próbami” odrzucony jako zbyt złożony.
  - `[low]` `[reject]` Blind: testy tekstu kruche — to celowy strażnik kształtu (verify 3); poprawka dodałaby złożoność, a skutek jest tylko czerwony test.
  - `[low]` `[reject]` Blind: `Remove-Item -Recurse` i dowiązania (junction) — plan: folder bramki nie ma dowiązań, skrypt ich nie tworzy; strażnik wymagałby nowych gałęzi.
  - `[low]` `[reject]` Blind: opis `selftests` w nagłówku — opis zgadza się ze skutkiem (folder jest nowy), nic nie wprowadza w błąd.
  - `[low]` `[patch]` Blind: ścieżka `could not make` nie ma opisu w nagłówku — dodane zdanie.
  - `[false]` `[reject]` Blind: usuwanie dowodów poprzedniego biegu bez opcji zachowania — to cel ticketu (AD-20).
  - `[false]` `[reject]` Blind: błąd zapisu znacznika zostawia niespójny stan — po `CreateDirectory` folder jest pusty, a pusty folder bez znacznika jest dozwolony.
  - `[false]` `[reject]` Blind: `-LogPath ''` bez asercji formatu — ten sam kształt co `gate-mutex`; przypadki sprawdzają `FAIL gate-logdir ` i przebiegły.
  - `[medium]` `[patch]` Edge: `Get-ChildItem` bez `-ErrorAction Stop` — folder nieczytelny liczył się jako pusty i dostawał znacznik (następny bieg skasowałby obcy folder). Naprawa: `try/catch`, `could not read`.
  - `[low]` `[patch]` Edge: `Get-ChildItem` w pętli kasowania bez `Stop` — dodane `-ErrorAction Stop` (ta sama zmiana).
  - `[low]` `[reject]` Edge: `$base =` — duplikat pierwszego wiersza, już poprawiony.
  - `[low]` `[reject]` Edge: dowiązanie z znacznikiem — jak wyżej (junction), mało prawdopodobne.
  - `[low]` `[reject]` Edge: nic nie sprawdza, że `$trxDir` leży w `$LogDir` — oba ścieżki są liczone z `Join-Path $LogDir`, jedno miejsce w ciele głównym.
  - `[false]` `[reject]` Edge: wywołujący ze starym `-LogDir` dostaje `FAIL` — zamierzone w planie (Design Notes, „Jednorazowe przejście”).
  - `[medium]` `[patch]` Verification-gap: wiersz „Mutex zajęty” macierzy bez testu uruchomieniowego — to samo co wiersz 3 Blind; przypadek `logdir-mutex`.
  - `[low]` `[reject]` Verification-gap, Other: `$base =` — duplikat.
  - `[low]` `[reject]` Verification-gap, Other: test nazw przypadków nie uruchamia nic — zamierzone; uruchomienie robi `RunGatesSelfTestTests`.
  - `[false]` `[reject]` Intent: `RunGatesSelfTestTests` biegnie tylko w pwsh — verify (2) wymaga 5.1, a ten bieg zrobiono ręcznie (zapisane w Verification).
  - `[false]` `[reject]` Intent: DW-418 nie jest zamknięty w diffie — zamykany w osobnym commicie z pełnym SHA poprawki, zgodnie z planem.
  - `[false]` `[reject]` Intent: stary folder bez znacznika daje `FAIL` — zamierzone, opisane w Design Notes i w `Open`.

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
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` -- expected: exit 0, ostatnia linia `SELFTEST PASS (30 cases)` (28 w pierwotnym planie).
- `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` -- expected: exit 0, ostatnia linia `SELFTEST PASS (30 cases)` (28 w pierwotnym planie).
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- expected: exit 0, 0 failed, 0 skipped. Całe wyjście każdego pełnego biegu do pliku, który podaje brief etapu (np. `%TEMP%\mediastation-briefs\3.1-dev-test-<k>.log`); ścieżkę i nazwę każdego czerwonego testu zapisać w planie.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.1 *> $env:TEMP\mediastation-briefs\3.1-dev-gate.log`, raz, po wszystkich zmianach -- expected: exit 0, ostatnia linia `GATE PASS`, `DOTNET ... failed=0 skipped=0`; przed biegiem sprawdzić, że `%TEMP%\mediastation-briefs\3.1-gate` nie istnieje albo ma `.gate-logdir`.

Każdą komendę zapisać w planie z kodem wyjścia i commitem, na którym biegła.

**Live (not-applicable: live checks off):**
- Brak pozycji żywych w tym tickecie: bramka nie uruchamia aplikacji, Edge ani konta. Każda pozycja żywa jest `not-applicable`, powód `live checks off`.

**Record of the runs (dev stage, ran on ALDER; logs in `%TEMP%\mediastation-briefs\`):**

Commity: poprawka `3add0b81028670137e10c3cbffb761b06fe54369`, łatki po przeglądzie `e72b39beaac44eaa2fc94976ce2a9a5cbdc0ab02`. Pierwsze trzy biegi niżej biegły na drzewie roboczym z poprawką przed commitem `3add0b8` (kod identyczny z tym commitem); po łatkach każdy bieg powtórzono na `e72b39b`.

| Komenda | Commit | Kod wyjścia | Wynik |
|---|---|---|---|
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` (5.1) | drzewo przed `3add0b8` | 0 | `SELFTEST PASS (28 cases)`, log `3.1-dev-selftest-51.log` |
| `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` | drzewo przed `3add0b8` | 0 | `SELFTEST PASS (28 cases)`, log `3.1-dev-selftest-7.log` |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` | drzewo przed `3add0b8` | 0 | total 5910, failed 0, skipped 0; log `3.1-dev-test-1.log`; czerwonych testów brak |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.1` (folder `3.1-gate` nie istniał) | `3add0b8` | 0 | `DOTNET passed=5910 failed=0 skipped=0 desktopExcluded=110`, `CHECKS runs=14 failed=0`, `GATE PASS`; log `3.1-dev-gate-run1.log`; folder ma `.gate-logdir` |
| 5.1 `-SelfTest` (po łatkach) | `e72b39b` | 0 | `SELFTEST PASS (29 cases)`, w tym `logdir-stale`, `logdir-empty`, `logdir-foreign`, `logdir-locked`, `logdir-file`, `logdir-mutex`; log `3.1-dev-selftest2-51.log` |
| pwsh 7 `-SelfTest` (po łatkach) | `e72b39b` | 0 | `SELFTEST PASS (29 cases)`; log `3.1-dev-selftest2-7.log` |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` (po łatkach) | `e72b39b` | 0 | total 5910, failed 0, skipped 0; log `3.1-dev-test-2.log`; czerwonych testów brak |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.1` (folder miał `.gate-logdir`, usunięty i zrobiony na nowo) | `e72b39b` | 0 | `DOTNET passed=5910 failed=0 skipped=0 desktopExcluded=110`, `CHECKS runs=14 failed=0`, `GATE PASS`; log `3.1-dev-gate.log` |

Uwagi: pierwszej komendy z listy (`dotnet test tests/MediaStation.Core.Tests ... FullyQualifiedName~RunGates`) nie uruchomiono osobno; pełny bieg `dotnet test` zawiera te testy i przeszedł (zasada: jeden pełny bieg na stan kodu). Liczba przypadków self-testu to 29, nie 28 z planu (przypadek `logdir-mutex` z przeglądu). Bieg `-Ref 3.1` na końcu zrobiono dwa razy, bo między nimi zmienił się kod (łatki). Pozycje żywe: `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: built. Dev stage (bmad-build-auto, `3.1 full`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `e7a37621b83fb2e1af3672aa9a1403f1c881cdf8`.

**Zmiana:** `tools/run-gates.ps1` jest właścicielem folderu `-LogDir`. Pod mutexem, przed pierwszym krokiem, `Initialize-GateLogDir` usuwa folder ze znacznikiem `.gate-logdir`, potem tworzy folder i znacznik. Folder niepusty bez znacznika nie jest ruszany: `FAIL gate-logdir` z powodem, `GATE FAIL`, żaden krok nie biegnie. To samo dla pliku zajętego (3 próby co 500 ms), folderu nieczytelnego i ścieżki, która jest plikiem. DW-418 zamknięty w `deferred-work.md`.

**Pliki:**
- `tools/run-gates.ps1`: funkcja i stała, wywołanie w ciele głównym, pola i 6 nowych przypadków self-testu, nagłówek.
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs`: 3 nowe testy tekstu (reguła znacznika, ciało główne, przypadki self-testu).
- `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs`: `MinimumCases = 29`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: DW-418 `status: done` z linią `Update`.

**Przegląd (thorough, 4 soczewki):** 23 znaleziska; łatki: 2 wpisy medium (przypadek `logdir-mutex`; odczyt folderu z `-ErrorAction Stop`) i 3 low (`$base =` bez spacji, `MinSeconds = 1`, zdanie w nagłówku). Odrzucone: 8 `false` i 7 `low` z powodami w `## Review Triage Log`. Odroczone: 0.

**Follow-up review recommended: true** (dwa wpisy medium załatane w pierwszym przebiegu). Niezweryfikowane ryzyko: gałąź `could not read` (folder, którego nie da się wylistować) nie ma przypadku self-testu; jest tylko w kodzie i w teście tekstu. Dowód uruchomieniowy wymagałby folderu bez prawa odczytu.

**Open:** brak decyzji do podjęcia. Na ALDER jest 17 starych folderów `%TEMP%\mediastation-briefs\<ref>-gate` bez znacznika; bieg z takim `-Ref` da `FAIL gate-logdir` (zamierzone); folderów innych refów nie usuwano.

## Independent review

Review 3.1 (`bmad-review`, pełny przegląd: soczewki adversarial, edge-case-hunter, verification-gap), 2026-12-03 (auto), ran on ALDER (B760 Pro RS/D4, Windows 11 Home). Diff gałęzi `ticket/3.1-bramka-jest-wlascicielem-folderu-logdir-dw-418` względem bazy `aeff50822afa54ca73f0b1dc7717b60a9e8a591a` (commity `3add0b8`, `e72b39b`, `9264767`); `claims` = ten plan. `## Review Triage Log` wyżej nie był podstawą oceny.

**Decyzja (auto), 2026-12-03:** folder `-LogDir` ze znacznikiem nie jest usuwany w całości. Skrypt usuwa całą jego zawartość poza znacznikiem; folder i znacznik zostają, a znacznik jest zapisywany na nowo. Skutek dla liczb bramki jest ten sam (żaden plik starego biegu nie zostaje), a znikają trzy błędy: powłoka z bieżącym folderem `-LogDir` blokowała usunięcie folderu przy każdym biegu, folder w stanie „delete pending” psuł `CreateDirectory`, a `Remove-Item $Path -Recurse` usuwał znacznik przed folderem (komentarz „the marker last” był nieprawdziwy). Intencja („usuwa go na starcie … tworzy folder na nowo”) mówi o usunięciu folderu; to jest odstępstwo w sposobie, nie w skutku.

**Triage (26 znalezisk: VG = verification-gap, E = edge-case-hunter, A = adversarial):**
- `[patch]` E1, E2, E8, A4, A5: usuwanie samego folderu (delete pending, bieżący folder powłoki, znacznik nie był ostatni) — decyzja wyżej.
- `[patch]` E3: porażka usuwania liczona po pustym `Message` — flaga `$deleteFailed`.
- `[patch]` E5, A10: `KeepFile` przechodził, gdy pliku nie było albo był folderem — teraz to problem przypadku.
- `[patch]` VG1, A12 (część), A8: gałąź `could not read` bez przypadku uruchomieniowego (ryzyko z `## Auto Run Result`) — nowy seed `unreadable` (reguła ACL Deny `ListDirectory` dla bieżącego użytkownika, zdejmowana w `finally` przed sprawdzeniem plików) i przypadek `logdir-unreadable`: `FAIL gate-logdir`, `could not read`, znacznik nie powstaje, `foreign.txt` nietknięty. Ten przypadek potwierdza też, że `Test-Path -PathType Container` widzi folder bez prawa listowania (A8 nie zachodzi). `MinimumCases = 30`, nazwa w `The_self_test_has_the_cases_of_the_log_folder`.
- `[patch]` A11: `MinSeconds = 1` nie dowodził ponowień — powód ma teraz `after 3 tries`, a `logdir-locked` sprawdza ten tekst.
- `[patch]` A3: powód dla obcego folderu kazał go usunąć (agent w trybie auto mógłby to zrobić) — teraz: „give another -LogDir, or examine it and delete it by hand if it is a gate folder from before ticket 3.1”.
- `[patch]` E7, A15: `Join-Path(` bez spacji (łatka z pierwszego przeglądu była niepełna) — przywrócone `Join-Path (`.
- `[patch]` E9: AC i komendy planu mówiły `28 cases` — teraz 30, z adnotacją.
- `[defer]` A2: wytyczne Leadów (`fp-lead-core.toml`, `ticket-builds.md`) nie znają `FAIL gate-logdir` — DW-NEW-3.1-1 (brief zabrania zmian w `fp-lead-core.toml`).
- `[defer]` E4, A6: dowiązania w 5.1 przy `Remove-Item -Recurse` — DW-NEW-3.1-2.
- `[defer]` A16: okno ponowień około 1 s — DW-NEW-3.1-3.
- `[reject]` A1: stare foldery `<ref>-gate` bez znacznika dają `FAIL` — zamierzone (Design Notes, „Jednorazowe przejście”); instrukcja dla Leadów w DW-NEW-3.1-1.
- `[reject]` A7: pusty folder bez znacznika zostaje przejęty — decyzja planu (Boundaries, „Pusty folder bez znacznika jest dozwolony”); znacznik mówi, że folder należy do bramki.
- `[reject]` A9: dwa biegi z różnym `-MutexName` na tym samym `-LogDir` — `-MutexName` to parametr self-testu; AD-20 wymaga jednego mutexu bramki.
- `[reject]` A13, A14: testy tekstu kruche i nie widzą innych sposobów usuwania — verify (3) wymaga testu tekstu; zachowanie pilnują przypadki uruchomieniowe (`logdir-*` w obu edycjach).
- `[reject]` E6: wyjątek w `New-LogDirSeed` przerywa self-test — skutek to czerwony self-test (brak `SELFTEST PASS`), nie fałszywa zieleń.
- `[reject]` A12 (część): brak przypadku „dwa biegi pod rząd” — `logdir-stale` daje ten sam stan, a etap dev zrobił dwa prawdziwe biegi na `3.1-gate`.

**Zmiany:** commit `e624eb34296f7692ea883a90679f025af1926503` (`tools/run-gates.ps1`, `RunGatesScriptTests.cs`, `RunGatesSelfTestTests.cs`); plan i `deferred-work.md` (DW-418: linia `Update`; DW-NEW-3.1-1 … 3) w commicie dokumentacji po nim.

**Weryfikacja (ran on ALDER; logi w `%TEMP%\mediastation-briefs\`):**

| Komenda | Commit | Kod wyjścia | Wynik |
|---|---|---|---|
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` (5.1) | drzewo = `e624eb3` | 0 | `SELFTEST PASS (30 cases)`, w tym 7 przypadków `logdir-*`; log `3.1-review-selftest-51.log` |
| `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` | drzewo = `e624eb3` | 0 | `SELFTEST PASS (30 cases)`; log `3.1-review-selftest-7.log`; po obu biegach brak folderów `run-gates-selftest-*` w `%TEMP%` (reguła ACL zdjęta) |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` | drzewo = `e624eb3` | 0 | total 5910, failed 0, skipped 0; log `3.1-review-test-1.log`; czerwonych testów brak |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.1-review` (folder `3.1-review-gate` nie istniał) | `e624eb3` | 0 | `DOTNET passed=5910 failed=0 skipped=0 desktopExcluded=110`, `CHECKS runs=14 failed=0 desktopExcluded=30`, ostatnia linia `GATE PASS`; log `3.1-review-gate.log`; folder ma `.gate-logdir` |

Verify wpisu `id = 1`: (1) zielone; (2) przypadki „stary plik znika” (`logdir-stale`), „folder bez znacznika nietknięty, `FAIL gate-logdir`” (`logdir-foreign`), „plik zajęty, `FAIL gate-logdir`, żaden krok nie biegnie” (`logdir-locked`) PASS w 5.1 i pwsh; (3) `Only_Initialize_GateLogDir_deletes_...` zielony; (4) `GATE PASS`. Pozycje żywe: `not-applicable`, powód `live checks off`. Foldery `<ref>-gate` innych refów nie były ruszane.