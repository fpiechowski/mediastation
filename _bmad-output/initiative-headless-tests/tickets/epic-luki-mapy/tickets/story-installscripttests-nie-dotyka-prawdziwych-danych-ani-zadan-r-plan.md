---
title: 'InstallScriptTests nie dotyka prawdziwych danych ani zadań (retro R2)'
type: chore
ticket: '10'
created: '2026-12-12'
status: built
baseline_revision: 'b6d169c7f55849a7e506fd1a9a5ff86c690c5a77'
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
deferred: []
---

<intent-contract>

## Intent

**Problem:** Strażnik prawdziwych danych w `InstallScriptTests` (retro epic-luki-mapy, D3) sprawdza tylko, czy cztery foldery `%LOCALAPPDATA%\MediaStation\{config,data,profiles,logs}` istnieją. Zapis pliku w prawdziwym korzeniu danych albo w `%LOCALAPPDATA%\Programs\MediaStation` przechodzi test. Zaślepki obejmują tylko pięć poleceń zadania: nowe `Start-/Unregister-ScheduledTask` albo `schtasks` w `tools/install.ps1` dotknęłoby prawdziwego Task Scheduler z testu jednostkowego.

**Approach:** (a) Każdy bieg `install.ps1` w teście robi migawkę obu prawdziwych korzeni (lista wpisów, rozmiar pliku, czas zapisu) przed biegiem i po nim; różnica to czerwony test z listą zmian. (b) Sterownik definiuje zaślepkę dla każdego innego polecenia modułu `ScheduledTasks` i dla `schtasks`/`schtasks.exe`; zaślepka pisze `STUB GUARD` na stderr i kończy proces kodem 99. Nowy test na kopii `install.ps1` z dopisanym poleceniem pokazuje kod 99. Mapa: tylko `reason` sześciu pozycji, które wskazują te testy.

## Boundaries & Constraints

**Always:**
- Zmieniane pliki: `tests/MediaStation.Core.Tests/InstallScriptTests.cs`, `tools/coverage-map.json` (tylko `reason` sześciu pozycji z Code Map), ten plan. Przy odroczeniu `medium`/`high` także `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (nagłówek `### DW-NEW-5.10-<k>: <title>`, k od 1).
- Nazwy czterech testów, które mapa wskazuje, zostają bez zmian (`tests` i `status` w mapie bez zmian; pozycje zostają `covered`). Nowe testy mają nowe nazwy i nie idą do mapy.
- Strażnik korzeni porównuje po każdym biegu procesu PowerShell, także po biegu z kodem 99 i z kodem różnym od 0, przed innymi asercjami biegu, więc wyciek daje komunikat strażnika.
- Zaślepka spoza piątki kończy proces przez `[Environment]::Exit(99)`, nie przez `throw`: `install.ps1` łapie wyjątki kroku 5 (`try/catch`, `tools/install.ps1:154-164`) i zamieniłby je na kod 1.
- Pliki: UTF-8 bez BOM; `InstallScriptTests.cs` i `coverage-map.json` mają CRLF, `deferred-work.md` ma LF; wcięcie jak w pliku. Mapa: ASCII, kolejność pól `id`, `status`, `tests`, `reason`. Po każdej edycji `git diff --stat` (tylko twoje linie; edycje narzędziem Edit albo PowerShell, bez `sed -i` i heredoc; AGENTS.md, „Known pitfalls”).
- Mutacje M1 i M3 tylko w kopii roboczej testu; `git restore` przed commitem. Marker M1 usunięty po biegu.
- Każde czekanie na warunek przez `TestWait` (ten ticket nie planuje nowych czekań; limit procesu `Limit` 2 min zostaje).

**Never:**
- Bez zmiany `tools/install.ps1`, `src/` (szew nie jest potrzebny), `tools/check-*.ps1`, `tools/run-gates.ps1`, `tools/test-coverage-map.ps1`, architektury. Nic dla DW-410. Bez nowego projektu.
- Test nigdy nie pisze do prawdziwych korzeni i nie woła prawdziwego Task Scheduler. Stały test strażnika migawki działa na folderze tymczasowym.
- Nie uruchamiać `MediaStation.exe`, żywych checków, Edge z oknem ani testów `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Dobry bieg | cztery testy mapy, pwsh i powershell | migawka obu korzeni po biegu = przed; dzisiejsze asercje bez zmian | brak |
| Korzeń nie istnieje | `%LOCALAPPDATA%\Programs\MediaStation` brak (ALDER) | migawka „brak” przed i po; równe | powstanie korzenia = zmiana `added .` |
| Wyciek (M1) | dziecko zapisuje `leak-5.10.txt` w prawdziwym `%LOCALAPPDATA%\MediaStation` | czerwień; komunikat nazywa edycję, korzeń i wpisy: `added leak-5.10.txt`, `changed .` | marker usunięty po biegu |
| Polecenie spoza piątki | kopia `install.ps1` z linią `Start-ScheduledTask -TaskName $TaskName`, `Unregister-ScheduledTask -TaskName $TaskName -Confirm:$false` albo `schtasks /Run /TN $TaskName` po linii `Register-ScheduledTask` | kod 99; stderr ma `STUB GUARD: install.ps1 called <nazwa>`; korzenie bez zmian | asercja, że kopia różni się od oryginału (kotwica znaleziona) |
| Moduł bez polecenia z piątki albo pusta lista | `Get-Command -Module ScheduledTasks` nie daje któregoś z pięciu | sterownik: `STUB GUARD` i kod 99 przed `install.ps1` | brak cichego przejścia |
| Nazwa nie trafia w zaślepkę | `Get-Command <nazwa>` daje coś innego niż funkcję sterownika | kod 99 jak dziś (pętla strażnika obejmuje wszystkie nazwy, `schtasks` i `schtasks.exe`) | brak |
| Strażnik migawki (stały test) | folder tymczasowy: nowy plik, usunięty plik, zmieniony czas zapisu, zmieniony rozmiar, nowy podfolder; brak korzenia → korzeń | każda zmiana na liście różnic z właściwą ścieżką względną; brak zmian → lista pusta | brak |
| M3: bez zaślepek | kopia robocza testu: sterownik bez definicji zaślepek spoza piątki | nowy test czerwony (kod 1 zamiast 99, nieistniejące zadanie o losowej nazwie) | lista zadań przed i po równa |

</intent-contract>

## Code Map

Maszyna planu: ALDER (host `ALDER`, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`), baza `b6d169c7f55849a7e506fd1a9a5ff86c690c5a77`.

- `tests/MediaStation.Core.Tests/InstallScriptTests.cs` -- jedyny plik kodu. `:10-16` `<summary>` klasy (poprawić: strażnik korzeni i zaślepki wszystkich poleceń modułu). `:21-24` `TaskCommands` (piątka; zostaje). `:30-53` `Driver`: `:39-43` pięć zaślepek, `:44-47` pętla strażnika (kod 99), `:51` `& $InstallScript @a`. `:61/66`, `:75/89`, `:98/103`, `:112/129` wywołania `SnapshotRealDataRoot`/`AssertRealDataRootUnchanged` w ciałach testów (usunąć: strażnik przechodzi do `Install`). `:208-222` stary strażnik (tylko `Directory.Exists`; zastąpić). `:225-282` `Install(bool withDataRoot)`: dodać parametr ścieżki skryptu (domyślnie `tools/install.ps1` z repo) oraz migawkę przed startem i porównanie po końcu procesu. `:132-143` `FindRepoRoot`. `:145` `Run(ExitCode, Lines)` (stdout + stderr razem).
- `tools/install.ps1` -- tylko do odczytu. Domyślny `-InstallRoot` `:49` (`Join-Path $env:LOCALAPPDATA 'Programs\MediaStation'`), krok 3 `:122` (`$env:LOCALAPPDATA\MediaStation`), krok 5 `:154-164` (`try/catch` → kod 1), jedna linia `[void](Register-ScheduledTask -TaskName $TaskName ...)` w `:161` (kotwica kopii), `exit 0` w `:166`.
- Moduł `ScheduledTasks` (zmierzone na ALDER w obu hostach, 2026-12-12): 19 poleceń, wszystkie `Function`: `Disable-ScheduledTask, Enable-ScheduledTask, Export-ScheduledTask, Get-ClusteredScheduledTask, Get-ScheduledTask, Get-ScheduledTaskInfo, New-ScheduledTask, New-ScheduledTaskAction, New-ScheduledTaskPrincipal, New-ScheduledTaskSettingsSet, New-ScheduledTaskTrigger, Register-ClusteredScheduledTask, Register-ScheduledTask, Set-ClusteredScheduledTask, Set-ScheduledTask, Start-ScheduledTask, Stop-ScheduledTask, Unregister-ClusteredScheduledTask, Unregister-ScheduledTask`. `Get-Command -Module ScheduledTasks` trwa ok. 0,3-0,4 s.
- Prawdziwe korzenie na ALDER (tylko odczyt, 2026-12-12): `%LOCALAPPDATA%\MediaStation` ma 309 wpisów (`config` 4, `logs` 21, `webview2` 281; bez `data` i `profiles`), ostatni zapis 2026-10-24, mimo bramek z 2026-12-12; odczyt drzewa ok. 40 ms. `%LOCALAPPDATA%\Programs\MediaStation` nie istnieje. Ścieżki w teście: `Environment.GetFolderPath(SpecialFolder.LocalApplicationData)` (znany folder, nie zmienna środowiska) + `DataRootResolution.DefaultFolderName` oraz + `Programs\MediaStation`.
- `tools/coverage-map.json` -- sześć pozycji z testami `InstallScriptTests`: `check-install#2` (ok. `:500`), `check-install#3` (`:508`), `check-hotfix-driver#2` (`:555`), `check-update#2` (`:611`), `check-supervise#2` (`:721`), `check-supervise#6` (`:747`). Tylko `reason` (tekst w Design Notes). Dziś `MAP covered=33 live-only=252 gap=0`; po zmianie to samo.
- `tools/run-gates.ps1` -- tylko do odczytu; `-Ref`, `-LogDir`; krok `dotnet-test` = `dotnet test MediaStation.slnx --filter "Category!=Desktop"`; inwentarz `<LogDir>\inventory\dotnet.jsonl`.
- `tests/MediaStation.Core.Tests/TestWait.cs`, `LoopbackCdpServer` -- nie są potrzebne (brak czekań na warunek, brak CDP).

## Tasks & Acceptance

**Execution:**
- [x] `tests/MediaStation.Core.Tests/InstallScriptTests.cs` -- (a) migawka: `internal static SortedDictionary<string, string> SnapshotTree(string root)` (klucz: ścieżka względna, `.` dla korzenia; wartość: `dir|<LastWriteTimeUtc ticks>` albo `file|<Length>|<ticks>`; brak korzenia → pusty słownik; `EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0, IgnoreInaccessible = false }`) i `internal static List<string> CompareTrees(before, after)` (`added <p>`, `removed <p>`, `changed <p>`, porządek ordinal). `Install` robi migawkę obu korzeni przed `Process.Start` i po końcu procesu, i od razu `Assert.True(różnic brak, "<edition>: the run changed the real <root>: <lista>")`. Stare `SnapshotRealDataRoot`/`AssertRealDataRootUnchanged` i ich wywołania w ciałach testów usunięte -- D3, verify (1), (3).
- [x] `tests/MediaStation.Core.Tests/InstallScriptTests.cs` -- (b) `Driver`: przed definicją zaślepek lista `$module = @(Get-Command -Module ScheduledTasks | ForEach-Object Name)`; gdy brak w niej którejś z piątki → `STUB GUARD` i `exit 99`. Jeden literał bloku w pliku sterownika (`$deny = { [Console]::Error.WriteLine("STUB GUARD: install.ps1 called $($MyInvocation.MyCommand.Name), which the test does not allow"); [Environment]::Exit(99) }`) przypisany przez `Set-Item -LiteralPath "function:script:<nazwa>"` każdej nazwie z `$module` spoza piątki oraz `schtasks` i `schtasks.exe`. Pętla strażnika (`:44-47`) sprawdza wszystkie nazwy z `$module` plus `schtasks` i `schtasks.exe` (funkcja, `ScriptBlock.File` = plik sterownika). Gdy `Set-Item` nie zachowa `ScriptBlock.File` w którymś hoście, sprawdzić zamiast tego tożsamość bloku (`[object]::ReferenceEquals($c.ScriptBlock, $deny)`) i zapisać to w Implementation Notes -- D3 (b), verify (2).
- [x] `tests/MediaStation.Core.Tests/InstallScriptTests.cs` -- (c) nowy `[Theory]` `A_task_command_outside_the_five_stubs_stops_the_install_with_the_guard_code(string host, string edition, string line)`, 6 wierszy: `pwsh`/`powershell` × linie z macierzy. Kopia `install.ps1` w folderze sceny pod tą samą nazwą pliku, linia wstawiona po jedynej linii zawierającej `Register-ScheduledTask -TaskName $TaskName` (asercja: dokładnie jedna taka linia, kopia różna od oryginału); bieg z `-DataRoot`. Asercje: kod 99; linia `STUB GUARD: install.ps1 called <nazwa>` (`Start-ScheduledTask`, `Unregister-ScheduledTask`, `schtasks`); strażnik korzeni z `Install` zielony -- verify (2).
- [x] `tests/MediaStation.Core.Tests/InstallScriptTests.cs` -- (d) nowy `[Fact]` `The_tree_snapshot_sees_added_removed_and_changed_entries` na folderze tymczasowym (sprzątanie w `finally`): brak korzenia → utworzenie daje `added .`; potem nowy plik, nowy podfolder, usunięty plik, zmieniony rozmiar, `File.SetLastWriteTimeUtc` → każda zmiana na liście z właściwą ścieżką; dwie migawki bez zmian → lista pusta -- stały dowód logiki strażnika bez dotykania prawdziwych danych.
- [x] `tests/MediaStation.Core.Tests/InstallScriptTests.cs` -- `<summary>` klasy: strażnik obu korzeni po każdym biegu i zaślepki kodu 99 dla reszty modułu i `schtasks`.
- [x] `tools/coverage-map.json` -- do `reason` sześciu pozycji dopisać zdanie z Design Notes; `status` i `tests` bez zmian -- mapa mówi, co test wyklucza.
- [x] Mutacje M1 i M3 -- w kopii roboczej, każda z filtrem z AC 1; zapis w `## Verification` (komenda, kod, czerwony test, komunikat asercji); potem `git restore`, usunięcie markera M1 i `git diff --stat` bez mutacji.
- [x] ten plan, `## Verification` -- zapis każdej komendy: komenda, kod wyjścia, commit, ścieżka logu, czerwone testy; czas bramki i różnica od 1208 s.

**Acceptance Criteria:**
- Given gałąź, when `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~InstallScriptTests&Category!=Desktop"`, then kod 0, 15 passed (8 dzisiejszych + 6 + 1), 0 skipped.
- Given mutacja M1 (kopia robocza `Driver`: przed `& $InstallScript @a` linia `[System.IO.File]::WriteAllText((Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'MediaStation\leak-5.10.txt'), 'leak')`), when filtr z AC 1, then kod różny od 0, czerwone wiersze `InstallScriptTests.A_good_install_with_DataRoot_makes_the_version_folder_install_json_and_the_data_folders_only_in_the_data_root` (i pozostałe testy z biegiem), a komunikat zawiera `the run changed the real` i `added leak-5.10.txt`; po `git restore` i usunięciu markera kod 0.
- Given mutacja M3 (kopia robocza `Driver` bez definicji zaślepek spoza piątki i bez ich sprawdzenia w pętli), when filtr `FullyQualifiedName~InstallScriptTests.A_task_command_outside&Category!=Desktop`, then kod różny od 0, czerwone wiersze tego testu (kod biegu różny od 99: 1 dla poleceń modułu, 0 dla `schtasks`); lista zadań `Get-ScheduledTask | ForEach-Object { $_.TaskPath + $_.TaskName }` przed i po równa.
- Given migawka PowerShell obu prawdziwych korzeni (`Get-ChildItem -Recurse -Force`: ścieżka, rozmiar, `LastWriteTimeUtc`, plus czas zapisu korzenia) i lista zadań jak wyżej przed biegiem z AC 1, when bieg się kończy, then obie migawki równe (verify (3)).
- Given gałąź, when `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 5.10 -LogDir %TEMP%\mediastation-briefs\5.10-gate` biegnie w tle (limit ≥ 45 min), then `GATE PASS`, kod 0, `DOTNET ... failed=0`, `MAP covered=33 live-only=252 gap=0`, `MAPTEST PASS`, `dotnet.jsonl` ma rekord `PASS` dla czterech nazw z mapy; plan zapisuje czas bramki (ścienny i suma kroków) i różnicę od 1208 s.
- Given gałąź, when `git diff b6d169c7f55849a7e506fd1a9a5ff86c690c5a77 -- tools/coverage-map.json`, then zmienione są tylko sześć linii `reason`; when `git diff --stat b6d169c7f55849a7e506fd1a9a5ff86c690c5a77 -- src tools/install.ps1 tools/check-*.ps1 tools/run-gates.ps1 tools/test-coverage-map.ps1`, then wynik pusty.

## Implementation Notes

Etap dev (2026-12-12, ALDER `B760 Pro RS/D4`; baza `b6d169c7`; commity kodu `72a12df2`, `6dd14881`). Zmienione pliki: `tests/MediaStation.Core.Tests/InstallScriptTests.cs`, `tools/coverage-map.json` (tylko `reason` sześciu pozycji, sześć linii), ten plan. `src/`, `tools/install.ps1`, `tools/check-*.ps1`, `tools/run-gates.ps1`, `tools/test-coverage-map.ps1`: bez zmian.

- (a) `SnapshotTree`/`CompareTrees`/`RealRoots` jako `internal static` w klasie testu. `Scene.Install` robi migawkę obu korzeni przed `Start` i porównuje po końcu procesu, przed asercjami biegu; `Start` to dawne ciało `Install`. Stare `SnapshotRealDataRoot`/`AssertRealDataRootUnchanged` i ich wywołania usunięte. Klucze migawki używają `/` jako separatora (wynik niezależny od platformy). Brak korzenia daje pustą migawkę, więc jego powstanie to `added .`.
- (b) Sterownik: `$module` z `Get-Command -Module ScheduledTasks -ErrorAction SilentlyContinue` (przed definicjami zaślepek; puste albo bez któregoś z pięciu → `STUB GUARD` i kod 99), jeden literał `$deny`, `Set-Item -LiteralPath "function:script:$n"` dla reszty modułu, `schtasks`, `schtasks.exe`. Pętla strażnika sprawdza wszystkie te nazwy i `ScriptBlock.File` = plik sterownika: `Set-Item` zachowuje `ScriptBlock.File` w obu hostach (testy zielone w `pwsh` i `powershell`), więc zapasowa kontrola tożsamości bloku nie była potrzebna.
- (c) Nowy `[Theory]` z 8 wierszami (nie 6, patrz review): `pwsh`/`powershell` × `Start-ScheduledTask`, `Unregister-ScheduledTask`, `schtasks`, `schtasks.exe`. Kopia `install.ps1` w `<scena>\install-script-copy\install.ps1` (ten sam bajtowo plik z jedną linią więcej po jedynej linii z `Register-ScheduledTask -TaskName $TaskName`; asercje: dokładnie jedna kotwica, kopia różna od oryginału). `install.ps1` jest czystym ASCII bez BOM, więc odczyt i zapis jako UTF-8 zachowują bajty.
- (d) Nowy `[Fact]` `The_tree_snapshot_sees_added_removed_and_changed_entries` na folderze tymczasowym.
- Liczba testów: 17 passed (8 dzisiejszych + 8 + 1), nie 15 jak w AC 1: review dodał dwa wiersze `schtasks.exe` (trzy wiersze `patch` w `## Review Triage Log`). Różnica od AC 1 jest świadoma; mutacja M3 daje przez to 8 czerwonych wierszy zamiast 6.
- Uwaga dla Ticket Leada: strażnik porównuje całe drzewo obu prawdziwych korzeni (Design Notes, drugie ustalenie). Działająca aplikacja MediaStation tego samego użytkownika, która pisze logi do `%LOCALAPPDATA%\MediaStation`, da czerwień tych testów z listą zmienionych wpisów. Na ALDER drzewo nie zmieniło się podczas pracy (migawka PowerShell przed i po biegu z AC 1: równa).

## Plan Change Log

## Review Triage Log

### 2026-12-12 — Review pass
- verdicts: 23 findings — high 0, medium 0, low 21, false 2, maybe-false 0
- findings:
  - `[low]` `[reject]` (blind) Porównanie prawdziwych korzeni może dać czerwień z powodu zapisu przez inny proces (aplikacja, równoległa klasa testów) — decyzja planu (Design Notes, drugie ustalenie): czerwień z nazwanym wpisem jest lepsza niż cichy wyciek; `LocalApplicationData` dotyka w repo tylko `CompositionRoot.cs` (inni lensi to sprawdzili), a drzewo na ALDER nie zmieniło się podczas pracy; poprawka (lista wyjątków) przeczy intencji „porównana po biegu”. Uwaga w handoffie.
  - `[low]` `[reject]` (blind) Brak testu negatywnego dla `Install` (wyciek) — M1 i M1b (jednorazowe, w `## Verification`) pokazują czerwień obu korzeni z nazwą wpisu; stały test nie może pisać do prawdziwych danych (Design Notes, czwarte ustalenie); poprawka wymaga nowego helpera i zmiany liczby testów ponad plan.
  - `[low]` `[reject]` (blind) Strażnik omija wywołania z pełną ścieżką, `ScheduledTasks\Start-ScheduledTask`, `Start-Process schtasks`, CIM, COM — intencja (b) nazywa polecenia modułu i `schtasks`; reszta poza zakresem, komentarz klasy mówi dokładnie to, co robi kod.
  - `[low]` `[patch]` (blind) Test (c) próbkuje trzy nazwy, bez `schtasks.exe` — poprawka: dwa wiersze `schtasks.exe` (zob. wiersz gap 2); zgrupowane z wierszami edge 5 i gap 2.
  - `[low]` `[reject]` (blind) Dwie ścieżki `exit 99` sterownika („moduł bez polecenia”, „nie funkcja sterownika”) bez testu — nie do wywołania bez zmiany modułu systemowego; kod głośno kończy się na sytuacji, której nikt nie pokazał.
  - `[low]` `[reject]` (blind) Test kopii zależy od układu `install.ps1` (kotwica, `$PSScriptRoot`, `$TaskName`) — kotwica ma asercję „dokładnie jedna”, `install.ps1` nie używa `$PSScriptRoot` (przeczytane), `$TaskName` to parametr skryptu; zmiana układu daje głośną czerwień.
  - `[low]` `[reject]` (blind) Komunikat wycieku bez wyjścia biegu — komunikat ma korzeń i listę wpisów (to jest dowód); format zapisany w M1; dopisanie wyjścia to poprawka kosmetyczna.
  - `[low]` `[reject]` (blind) Zakres prawdziwych miejsc wąski (APPDATA, rejestr), powielona stała `Programs\MediaStation` — intencja nazywa dwa korzenie; stała jest sprawdzana zielonym biegiem i M1b (prawdziwy korzeń `Programs\MediaStation` daje `added .`).
  - `[low]` `[reject]` (blind) Mapa: nowe testy poza `tests`, to samo zdanie w pięciu `reason`, wzmianka o strażniku przy pozycjach z innym tematem — plan i intencja: nazwy w mapie bez zmian, nowe testy nie idą do mapy, zmienia się tylko `reason`; każdy test z pozycji przechodzi przez sterownik ze strażnikiem.
  - `[low]` `[reject]` (blind) Koszt i skrajne przypadki migawki (junction, ACL, plik otwarty przez inny proces) — migawka ok. 40 ms na ALDER, 2 × 17 biegów; `IgnoreInaccessible = false` głośno kończy test (zamierzone, w komentarzu).
  - `[low]` `[reject]` (edge) To samo co pierwszy wiersz blind (zapis przez inny proces) — jak wyżej.
  - `[false]` `[reject]` (edge) `FileNotFound`/`UnauthorizedAccess` między `EnumerateFileSystemInfos` a `file.Length` — `FileInfo` z wyliczania niesie dane z `FindNextFile` (rozmiar i czas z pamięci podręcznej), `Length` nie robi nowego I/O; folder nieczytelny kończy test głośno z nazwą (zamierzone).
  - `[low]` `[reject]` (edge) Czerwień z timeoutu pomija strażnik korzeni — `Start` rzuca z komunikatem o timeoucie; drugi komunikat zasłoniłby pierwszy; poprawka dodaje gałąź.
  - `[low]` `[reject]` (edge) To samo co trzeci wiersz blind (obejścia strażnika) — jak wyżej.
  - `[low]` `[patch]` (edge) 14 nazw odrzucanych, test próbkuje 3: brakuje `schtasks.exe` i innych nazw modułu — poprawka: wiersze `schtasks.exe` (commit `6dd14881`); pozostałe nazwy idą tą samą ścieżką `$denied` co `Start-`/`Unregister-`, więc kolejne wiersze nic nie dodają.
  - `[low]` `[reject]` (edge) Kotwica na pierwszej linii instrukcji z backtickiem — dziś jednolinijkowa (`install.ps1:161`); zmiana układu daje błąd parsowania i kod 1 zamiast 99: głośna czerwień.
  - `[false]` `[reject]` (edge) Zapis kopii różni się od oryginału poza dodaną linią (kodowanie) — `install.ps1` ma 0 bajtów powyżej 127, bez BOM; odczyt i zapis UTF-8 zachowują bajty (sprawdzone).
  - `[low]` `[reject]` (edge) Pętla strażnika bierze `Select-Object -First 1` zamiast `-All` — funkcja ma pierwszeństwo przed aplikacją i cmdletem w rozwiązywaniu nazw; pierwszy wynik to ten, który wywoła `install.ps1`.
  - `[low]` `[reject]` (gap 1) Okablowanie strażnika korzeni (`RealRoots`, pętla w `Install`) bez testu, który je uruchamia na zmianie — jak wiersz „Brak testu negatywnego” (blind): M1 i M1b zapisane w planie.
  - `[low]` `[patch]` (gap 2) `schtasks.exe` zabroniony, ale żaden test go nie woła — poprawka: dwa wiersze `schtasks.exe` w `[Theory]` (`pwsh`, `powershell`); 17 passed, `5.10-dev-test-2.log`; M3 powtórzona: 8 czerwonych wierszy, w tym `schtasks.exe` z kodem 0.
  - `[low]` `[reject]` (gap, inne) Działająca aplikacja może dać czerwień — jak pierwszy wiersz.
  - `[low]` `[reject]` (gap, inne) `IgnoreInaccessible = false` i koszt dwóch przejść drzewa na bieg — jak wiersz o koszcie migawki.
  - `[low]` `[reject]` (intent) Verify (1) wykonane jako mutacja zapisana w planie, nie jako stały test — zgodne z Design Notes (czwarte ustalenie) i z intencją: verify (1) mówi „mutacja ... daje czerwony test (nazwa testu i komunikat asercji w planie)”.

## Design Notes

Decyzja (2026-12-12 (auto), plan 5.10): strażnik korzeni porównuje po każdym biegu w `Install`, nie raz na test. Każdy bieg (także pierwszy z dwóch w testach powtórnej instalacji i bieg z kodem 99) ma wtedy własny dowód, a komunikat strażnika poprzedza asercje biegu. Migawka obejmuje całe drzewo obu korzeni z czasem zapisu i rozmiarem, bo `install.ps1` tworzy tylko brakujące foldery: na maszynie z danymi wyciek może nic nie utworzyć, ale zapis pliku zmienia listę i czasy.

Decyzja (2026-12-12 (auto), plan 5.10): porównanie bez wyjątków dla `logs\` i `webview2\`. Na ALDER drzewo nie zmieniło się od 2026-10-24 mimo bramek z 2026-12-12, więc żaden test bramki tam nie pisze. Skutek: działająca aplikacja MediaStation tego samego użytkownika (kiosk na UM760) pisze logi i daje czerwień tych testów z listą zmienionych wpisów. Czerwień z nazwanym wpisem jest lepsza niż cichy wyciek; zostaje jako uwaga w handoffie.

Decyzja (2026-12-12 (auto), plan 5.10): verify (2) staje się stałym testem (c) na kopii w folderze sceny, a nie jednorazową mutacją: kopia nie zmienia pliku w repo, a bramka pilnuje strażnika przy każdym biegu. Mutacja M3 pokazuje, że test (c) widzi brak zaślepek. W M3 polecenia trafiają w prawdziwy Task Scheduler, ale na zadanie o losowej nazwie, którego nie ma, więc nic nie zmieniają; lista zadań przed i po to dowód.

Decyzja (2026-12-12 (auto), plan 5.10): M1 to jednorazowa mutacja w kopii roboczej, bo stały test nie może pisać do prawdziwych danych. Stały test (d) sprawdza logikę migawki na folderze tymczasowym. Utworzenie i usunięcie markera M1 zmienia czas zapisu prawdziwego `%LOCALAPPDATA%\MediaStation`; to jedyna zmiana, a migawka z AC 4 jest robiona wokół zielonego biegu, nie wokół M1.

Decyzja (2026-12-12 (auto), plan 5.10): zmiana `src/` nie jest potrzebna; `tools/install.ps1` bez zmian (ticket). Mapa zmienia tylko `reason` (opcja z opisu ticketu), bo dzisiejszy tekst mówi o jednej zaślepce rejestracji i nie mówi o strażniku.

Szkic sterownika (fragment, 5–10 linii):
```powershell
$five = 'New-ScheduledTaskAction', 'New-ScheduledTaskTrigger', 'New-ScheduledTaskPrincipal', 'New-ScheduledTaskSettingsSet', 'Register-ScheduledTask'
$module = @(Get-Command -Module ScheduledTasks | ForEach-Object Name)
foreach ($n in $five) { if ($module -notcontains $n) { [Console]::Error.WriteLine("STUB GUARD: the ScheduledTasks module has no $n"); exit 99 } }
$deny = { [Console]::Error.WriteLine("STUB GUARD: install.ps1 called $($MyInvocation.MyCommand.Name), which the test does not allow"); [Environment]::Exit(99) }
$denied = @($module | Where-Object { $five -notcontains $_ }) + 'schtasks', 'schtasks.exe'
foreach ($n in $denied) { Set-Item -LiteralPath "function:script:$n" -Value $deny }
```

Dopisek do `reason` sześciu pozycji (angielski, ASCII; po dzisiejszym tekście, przed nim `; `): `each run also fails when it changes the real data root or the default install root under LOCALAPPDATA (the file list, sizes and write times before and after the run) or calls any other command of the ScheduledTasks module or schtasks (the driver stops it with exit code 99)`.

## Verification

Każdy pełny bieg testów: całe wyjście do `%TEMP%\mediastation-briefs\5.10-<etap>-test-<k>.log` (albo ścieżki z briefu etapu); w planie ścieżka, kod wyjścia, commit i nazwa każdego czerwonego testu.

**Commands:**
- `dotnet build MediaStation.slnx` -- expected: kod 0, bez nowych ostrzeżeń w `InstallScriptTests.cs`.
- Migawka korzeni i lista zadań (AC 4), potem filtr z AC 1, potem migawka i lista -- expected: kod 0, 15 passed, 0 skipped; migawki i listy równe.
- Mutacje M1 i M3 z filtrami z AC 2 i AC 3 -- expected: jak AC 2 i AC 3, z komunikatem asercji w planie; po `git restore` `git diff --stat` bez mutacji; marker `leak-5.10.txt` usunięty (`Test-Path` = `False`).
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 5.10 -LogDir %TEMP%\mediastation-briefs\5.10-gate` w tle, limit ≥ 45 min (ok. 20 min), czekać w tej samej turze do `GATE PASS`/`GATE FAIL`; `Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue` w tej samej komendzie -- expected: AC 5. Krok `dotnet-test` bramki to pełny `dotnet test --filter "Category!=Desktop"`; jego log skopiować do pliku logu testów etapu. Etap dev zapisuje czas bramki: ścienny i suma kroków, różnica od 1208 s (Notes epiki 2026-12-12). `FAIL gate-mutex` = could-not-run, nie czerwień.
- `Select-String` na `<LogDir>\inventory\dotnet.jsonl` dla czterech nazw z mapy -- expected: 4 rekordy `PASS`.
- Dwa `git diff` z AC 6 -- expected: jak AC 6.

**Live (not-applicable: live checks off):**
- `tools/check-install.ps1` krok 2 i 3, `tools/check-hotfix-driver.ps1` krok 2, `tools/check-update.ps1` krok 2, `tools/check-supervise.ps1` krok 2 i 6 (prawdziwy `install.ps1` z prawdziwym Task Scheduler): `not-applicable`, powód `live checks off`; etap weryfikacji też wyłączony.

**Record (plan, ALDER `B760 Pro RS/D4`, 2026-12-12, baza `b6d169c7f55849a7e506fd1a9a5ff86c690c5a77`):**
- Maszyna: `ALDER`, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`.
- `git merge-base --is-ancestor b6d169c7f55849a7e506fd1a9a5ff86c690c5a77 HEAD`: kod 0; gałąź `ticket/5.10-installscripttests-nie-dotyka-prawdziwych-danych-ani`; `git add --refresh -- .` kod 0, `git status --short` pusty; HEAD `b6d169c7f55849a7e506fd1a9a5ff86c690c5a77`.
- `Get-Command -Module ScheduledTasks` w `pwsh` i `powershell`: te same 19 nazw, typ `Function`.
- Prawdziwe korzenie (tylko odczyt): jak w Code Map.
- Pliki docelowe: `InstallScriptTests.cs` i `coverage-map.json` CRLF bez BOM; `deferred-work.md` LF bez BOM (sprawdzone bajtowo).
- Pełnych biegów testów w etapie planu nie było (brak logów `5.10-plan-test-<k>.log`).

**Dev record (ALDER `B760 Pro RS/D4`, 2026-12-12, baza `b6d169c7f55849a7e506fd1a9a5ff86c690c5a77`; logi w `%TEMP%\mediastation-briefs\`):**
- `dotnet build MediaStation.slnx` -- kod 0, 0 błędów, 16 ostrzeżeń (żadne nowe w sensie błędów; dwa CA1416 `WindowsIdentity` w `InstallScriptTests.cs` istniały przed zmianą), commit `cda82dc9` + zmiany robocze (potem `72a12df2`).
- Migawka PowerShell obu prawdziwych korzeni i listy zadań (`5.10-snap.ps1`) przed i po `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~InstallScriptTests&Category!=Desktop"` -- kod 0, 15 passed, 0 skipped (log `5.10-dev-test-1.log`, kod w stanie `cda82dc9` + zmiany robocze, zacommitowane jako `72a12df2`); migawki równe (`fc`: no differences; 509 linii).
- Ten sam filtr po review (dwa wiersze `schtasks.exe`) -- kod 0, 17 passed, 0 skipped, log `5.10-dev-test-2.log`, commit `6dd14881`.
- M1 (kopia robocza: zapis `leak-5.10.txt` w prawdziwym `%LOCALAPPDATA%\MediaStation` przed `& $InstallScript @a`), filtr z AC 1 -- kod 2, 14 czerwonych (8 testów z biegiem w obu hostach, w tym `A_good_install_with_DataRoot_makes_the_version_folder_install_json_and_the_data_folders_only_in_the_data_root` i 6 wierszy `A_task_command_outside_...`); komunikaty: `Windows PowerShell 5.1: the run changed the real C:\Users\fpiec\AppData\Local\MediaStation: changed ., added leak-5.10.txt` i `PowerShell 7: ... changed leak-5.10.txt` (drugi bieg widzi plik już dodany przez pierwszy); log `5.10-dev-m1.log`. Marker usunięty (`Test-Path` = `False`), `git restore`, `git diff --stat` bez mutacji.
- M1b (jak M1, ale do `%LOCALAPPDATA%\Programs\MediaStation`, który nie istniał) z filtrem `...A_good_install_with_DataRoot` -- kod 2, 2 czerwone: `the run changed the real C:\Users\fpiec\AppData\Local\Programs\MediaStation: added ., added leak-5.10.txt`; korzeń i marker usunięte po biegu (`Test-Path` = `False`), `git restore`; log `5.10-dev-m1b.log`.
- M3 (kopia robocza: sterownik bez `$deny`, `$denied` i pętli `Set-Item`, pętla strażnika tylko po piątce), filtr `FullyQualifiedName~InstallScriptTests.A_task_command_outside&Category!=Desktop` -- przed dodaniem wierszy `schtasks.exe`: kod 2, 6 czerwonych; po: kod 2, 8 czerwonych (`log 5.10-dev-m3.log`, `5.10-dev-m3b.log`): kod biegu 1 dla `Start-ScheduledTask` i `Unregister-ScheduledTask` (`install: registering task '...' failed: The system cannot find the file specified.` / `No MSFT_ScheduledTask objects found ...`), 0 dla `schtasks` i `schtasks.exe`; komunikat asercji `a call of <nazwa> must end the process with the guard code 99`. Lista zadań przed i po równa (`fc`: no differences). `git restore`, `git diff --stat` bez mutacji.
- Bramka 1 (`pwsh -NoProfile -File tools/run-gates.ps1 -Ref 5.10 -LogDir %TEMP%\mediastation-briefs\5.10-gate`, commit `6dd14881`/`315f5edc`): przerwana wraz z sesją (log kończy się bez `GATE PASS`/`GATE FAIL`); nie liczy się.
- Bramka 2 (`-LogDir ...\5.10-gate-2`, commit `315f5edc`, ok. 12:30-12:50): kod 1, `GATE FAIL`: `dotnet-test` (1 czerwony: `TestWaitTests.AdvanceUntilAsync_fails_after_its_fake_time_limit_and_moves_the_clock_by_exactly_the_limit`, 2,3 s, `DOTNET passed=6416 failed=1`) i `check-checks-module [7]` (`CASE FAIL fetch-interceptor-live-body-file-answers`, `errorText '', title ''`). Oba poza zakresem tego ticketu (pliki nietknięte). Każdy z nich osobno: `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~TestWaitTests&Category!=Desktop"` kod 0, 8 passed (`5.10-dev-test-3.log`); `pwsh tools/check-checks-module.ps1 -NoDesktop` kod 0 (`5.10-dev-ccm7.log`). Traktowane jako niestabilność pod obciążeniem (zob. `Open` w handoffie), nie jako DW tego ticketu.
- Bramka 3 (`-LogDir ...\5.10-gate-3`, commit `315f5edc`, 12:52:12-13:12:12): kod 0, **`GATE PASS`**. Czas ścienny 1200 s (baza 1208 s, różnica -8 s); `dotnet-test` 153,8 s, `selftests` ok. 8 min. Ostatnie linie: `DOTNET passed=6417 failed=0 skipped=0 desktopExcluded=110`, `RUNNER dotnet passed=3807 failed=0 skipped=0`, `RUNNER vitest passed=2476 failed=0 skipped=0`, `RUNNER vitest-edge passed=111 failed=0 skipped=0`, `RUNNER node passed=131 failed=0 skipped=0`, `RUNNER selftest passed=5138 failed=0 skipped=0`, `RUNNER check passed=1454 failed=0 skipped=16`, `MAP covered=33 live-only=252 gap=0`, `MAPTEST PASS`. Log testów kroku `dotnet-test`: `5.10-dev-test-4.log` (0 czerwonych).
- `dotnet.jsonl` bramki 3: rekordy `PASS` dla czterech nazw z mapy (`rows=2` każda), oraz `PASS` dla `A_task_command_outside_...` (`rows=8`) i `The_tree_snapshot_...` (`rows=1`).
- `git diff b6d169c7 --stat -- tools/coverage-map.json`: 6 linii `reason` (6 insertions, 6 deletions). `git diff --stat b6d169c7 -- src tools/install.ps1 tools/check-*.ps1 tools/run-gates.ps1 tools/test-coverage-map.ps1`: pusty.
- Czerwone testy w ostatnim pełnym biegu (bramka 3): brak. W bramce 2: dwa powyższe.

## Auto Run Result

Etap dev (2026-12-12, ALDER `B760 Pro RS/D4`, route `full`, risk `medium`, review `thorough`): status `built`. Blok etapu planu (`ready-for-dev`) zastąpiony tym wpisem.

**Zmiana:** `InstallScriptTests.Install` robi migawkę całego drzewa (wpisy, rozmiary, czasy zapisu) prawdziwego `%LOCALAPPDATA%\MediaStation` i `%LOCALAPPDATA%\Programs\MediaStation` przed biegiem i po nim, przed innymi asercjami biegu; różnica to czerwień z listą (`added`/`removed`/`changed`). Sterownik zastępuje każde inne polecenie modułu `ScheduledTasks`, `schtasks` i `schtasks.exe` zaślepką, która kończy proces kodem 99 (`[Environment]::Exit`). Nowe testy: `[Theory]` na kopii `install.ps1` (8 wierszy) i `[Fact]` na migawce w folderze tymczasowym. Mapa: tylko `reason` sześciu pozycji.

**Pliki:** `tests/MediaStation.Core.Tests/InstallScriptTests.cs` (strażnik, zaślepki, dwa nowe testy), `tools/coverage-map.json` (sześć linii `reason`), ten plan. Commity: `72a12df2` (kod i mapa), `6dd14881` (wiersze `schtasks.exe` z review), `47506683` i `315f5edc` (plan).

**Review (thorough, 4 lensy):** 23 uwagi: patches 3 (wiersze `schtasks.exe`, jedna poprawka), defer 0, odrzucone 20 z zapisanym powodem (zob. `## Review Triage Log`). `followup_review_recommended: false` (żaden patch `high`/`medium`).

**Weryfikacja:** zob. `## Verification`. Bramka 3: `GATE PASS`, 1200 s (baza 1208 s). AC 1 daje 17 passed, nie 15 (dwa wiersze z review). Pozycje żywe: `not-applicable`, powód `live checks off`.

**Ryzyka:** strażnik porównuje całe drzewo prawdziwych korzeni, więc działająca aplikacja MediaStation tego samego użytkownika (zapis logów) da czerwień z nazwanym wpisem. Bramka 2 miała dwa niezwiązane, niestabilne czerwone (`TestWaitTests.AdvanceUntilAsync_fails_after_its_fake_time_limit_...`, `check-checks-module [7]` `fetch-interceptor-live-body-file-answers`), zielone osobno i w bramce 3.