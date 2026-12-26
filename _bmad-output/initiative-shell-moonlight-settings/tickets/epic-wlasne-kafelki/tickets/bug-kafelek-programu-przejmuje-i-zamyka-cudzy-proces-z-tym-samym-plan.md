---
title: 'Kafelek programu przejmuje i zamyka cudzy proces z tym samym plikiem exe'
type: bugfix
ticket: '11'
created: '2026-12-26'
status: ready-for-dev
baseline_revision: ''
route: full
route_source: pinned
risk: high
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-mediastation-mvp/deferred-work.md
  - src/MediaStation.App/Hosts/Native/NativeAppHost.cs
  - src/MediaStation.App/Hosts/ProcessAppHost.cs
  - tests/MediaStation.Core.Tests/NativeAppHostTests.cs
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Traces:** E02-REQ-13, E02-REQ-16, INV-5, INV-7, INV-8

**Problem:** NativeAppHost przejmuje działający proces po samej ścieżce `exe`. Kafelek może więc przejąć okno innego kafelka, przeglądarkę, klienta Moonlight albo pulpit Windows, a zamknięcie, ukrycie albo usunięcie kafelka kończy całe drzewo tego procesu (DW-604).

**Approach:** Host przejmuje proces tylko wtedy, gdy ma on tę samą ścieżkę `exe` i tę samą listę argumentów co wpis i nie należy do nikogo innego. Host dostaje listę procesów z linią poleceń, a czysta reguła wybiera z niej kandydatów.

## Boundaries & Constraints

**Always:**
- INV-5, INV-7, INV-8. Reguły AD-10, AD-26, AD-27 i AD-31 z `master` obowiązują. Odczyt `elevated` po adopcji (AD-26) zostaje bez zmian.
- Ścieżka `exe` porównuje się jak dziś: pełna ścieżka z `NativeExe`, bez różnicy wielkości liter. Argumenty porównują się dokładnie i w kolejności. Brak `args` we wpisie znaczy pustą listę.
- Linię poleceń procesu dzieli `CommandLineToArgvW`. Pierwszy element to program i nie bierze udziału w porównaniu.
- Ta sama reguła działa przy probe i przy starcie, dla wpisu z `apps.json` i z `ownApps`.
- Odrzucony kandydat nie daje faktu ani wpisu w logu. Linia poleceń cudzego procesu nigdy nie idzie do logu.
- Wątpliwość rozstrzyga się na stronę „nie przejmuj” (decyzja biletu, 2026-12-26).
- `hitl` zostaje `false`. Testy .NET idą tylko z filtrem `Category!=Desktop`.

**Never:**
- Zmiana kolejności przełączania aplikacji, startu programu i zamykania procesu, który uruchomiła MediaStation.
- Zmiana adopcji w `Hosts/Browser/` i `Hosts/Moonlight/`, także `MoonlightCli.SplitCommandLine`.
- DW-605, DW-606, DW-607, DW-608, DW-609 (backlog). Programy ze Sklepu (2.7). Nowe okna strony (2.8).
- Nowe pole w konfiguracji, w kontrakcie Shella albo w `AppWindowAttached`.
- Live checki, sondy, start aplikacji, Edge z oknem i konto Netflix.

## I/O & Edge-Case Matrix

Wpis i proces mają w każdym wierszu tę samą ścieżkę `exe`, a proces ma okno. „Nie przejmuje” znaczy: probe milczy, a start uruchamia program jak dotąd (BUG-05).

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| BUG-01 (E02-REQ-16) | Inne argumenty | Wpis `--fullscreen --tv`, proces `--profile x` | Nie przejmuje | — |
| BUG-01 (E02-REQ-16) | Inna kolejność albo wielkość liter | Proces `--tv --fullscreen` albo `--Fullscreen --tv` | Nie przejmuje | — |
| BUG-01 (E02-REQ-16) | Argumenty tylko po jednej stronie | Wpis z `args`, proces bez; i odwrotnie | Nie przejmuje | — |
| BUG-01 (E02-REQ-16) | Spacja i cudzysłów | Proces A: `two words` bez cudzysłowu, czyli dwa argumenty. Proces B: dokładnie argumenty wpisu | Przejmuje B, choć A ma niższy pid | — |
| BUG-01 (E02-REQ-13) | Zamknięcie kafelka | Działa tylko proces z innymi argumentami; probe, potem Stop | Proces żyje, nie ma `WM_CLOSE` | — |
| BUG-02 | Brak linii poleceń | Linia pusta, brak wiersza z WMI albo podział się nie udał | Nie przejmuje | Bez wyjątku i bez wpisu |
| BUG-03 | Edge z profilem MediaStation | `--user-data-dir` w folderze profili; wpis ma identyczne `args` | Nie przejmuje | — |
| BUG-03 (INV-7) | Edge z innym profilem | `--user-data-dir` poza folderem profili, te same `args` | Przejmuje | — |
| BUG-03 | Klient Moonlight | `Moonlight.exe` bez argumentów, rejestr ma wpis `moonlight` | Nie przejmuje | — |
| BUG-03 (INV-7) | Klient Moonlight bez wpisu | Ten sam proces, rejestr bez `moonlight`, także po nowym `SetAppRegistry` | Przejmuje | — |
| BUG-04 | Pulpit | `explorer.exe` bez argumentów, pid okna powłoki | Nie przejmuje | — |
| BUG-04 | Pulpit nieznany | Windows nie podaje okna powłoki | Nie przejmuje żadnego `explorer.exe` | — |
| BUG-04 | MediaStation i przodek | Proces własny, `MediaStation.exe` z innego folderu, rodzic albo dalszy przodek | Nie przejmuje | Pętla w mapie rodziców nie zawiesza hosta |
| BUG-06 (INV-5) | Ten sam program | Ta sama ścieżka i te same argumenty, proces niczyj | Przejmuje, z `Adopted: true`; start nie uruchamia drugiej instancji | — |
| BUG-06 | Procesy pomocnicze | Korzeń pasuje, jego dziecko ma to samo `exe` i inne argumenty | Przejmuje korzeń z oknem z drzewa | — |

</intent-contract>

## Code Map

Numery linii są z bazy `0b120d32`.

**App, do zmiany** (`src/MediaStation.App/`)
- `Hosts/Native/NativeAppHost.cs` -- `_apps` i `SetRegistry` (:48, :89), konstruktor (:54), `TryAdopt` (:147), `MatchingRoots` (:158). Sonda (`ProbeCore`) i start (`StartCoreAsync`) idą przez to samo `TryAdopt`, więc jedna zmiana obejmuje obie drogi. Opis klasy mówi dziś „a live process of the file”.
- `Platform/System/ProcessCommandLines.cs` -- `All()` zwraca `ProcessCommandLine(Pid, ExecutablePath, CommandLine)` i pomija wiersz bez ścieżki albo bez linii poleceń. To gotowe źródło listy; używa go MoonlightHost. Popraw tylko opis.
- `Platform/System/ProcessCommandLine.cs`, `ProcessImagePaths.cs` -- popraw opisy. `ProcessImagePaths` zostaje dla `VersionFolderStore`.
- `Hosts/Programs/AppsFolderReader.cs:80` -- `SplitArguments` ma dziś jedyne wywołanie `CommandLineToArgv`. Podział przechodzi do wspólnej funkcji.
- `Platform/System/NativeMethods.txt` -- jest `CommandLineToArgv`, `LocalFree`, `GetWindowThreadProcessId`; brakuje `GetShellWindow`.
- `CompositionRoot.cs:726-741` -- `CreateNativeHost`.

**App, tylko do odczytu**
- `Hosts/ProcessAppHost.cs:340` -- `TryAdopt` bierze pierwszy korzeń z oknem; bez zmian. `Hosts/Moonlight/MoonlightCli.cs:38` -- `DefaultExecutable`.
- `Platform/System/ProcessRoots.cs` -- `TryFullPath`, `Topmost`. `Platform/Window/WindowTreePicker.cs` -- `Descendants` (korzeń i potomkowie, odporne na pętle).
- `Hosts/Browser/BrowserLaunch.cs:21` -- `ProfileArgument("")` daje `--user-data-dir=`. `src/MediaStation.Core/Supervise/VersionFolder.cs:13` -- `ExeName`.

**Testy**
- `tests/MediaStation.Core.Tests/` nie ma CsWin32 ani WMI; włącza pliki App pojedynczo (`Compile Include`). `NativeAppHostTests.Rig` (:1159) ma `Images`, `Adoptable` i `ImagePaths`; z `Rig` korzystają też `NativeAppLoopTests`, `HostSessionRaceTests` i `ProgramRunTests`.
- `tests/MediaStation.App.Tests/` ma CsWin32, `System.Management` i własny `NativeMethods.txt`, też z pojedynczymi plikami. Nie ma jeszcze `NativeAppHost` i jego bazy.
- `CompositionRootStartupOrderTests.cs:209` wymaga, żeby `NativeExe.Find, ProcessElevation.Read);` kończyły wywołanie konstruktora.

## Tasks & Acceptance

**Execution:** (kolejność jest ważna; ścieżka, której nie ma w repo, to nowy plik)

Krok 1, szwy bez reguły:
- [ ] `src/MediaStation.App/Hosts/Native/NativeAdoption.cs` -- dodaj rekord `ForeignProcesses(string ProfilesDir, string MoonlightClient, int OwnPid, Func<int?> DesktopShellPid)` i czystą funkcję `Roots`, na razie z samym porównaniem ścieżki (dzisiejsze `MatchingRoots`) -- reguła ma jedno miejsce i nie zna Win32.
- [ ] `src/MediaStation.App/Hosts/Native/NativeAppHost.cs` -- zamień `imagePaths` na `processes` (`ProcessCommandLine`); dodaj `splitArguments: Func<string, IReadOnlyList<string>?>` i `ForeignProcesses`, oba przed `findExe`; trzymaj wpisy `native` i fakt „jest wpis `moonlight`” w jednym obiekcie podmienianym w `SetRegistry` -- host dostaje wszystkie dane, a jeszcze ich nie używa.
- [ ] `src/MediaStation.App/Platform/System/WindowsCommandLine.cs` -- `Arguments(string? commandLine)`: lista bez programu z `CommandLineToArgvW`; `null` dla pustej linii i dla błędu -- pusta linia w tej funkcji Windows daje ścieżkę własnego procesu, więc trzeba ją odrzucić wcześniej.
- [ ] `src/MediaStation.App/Hosts/Programs/AppsFolderReader.cs` -- `SplitArguments` woła `WindowsCommandLine.Arguments("x " + arguments) ?? []` -- wpis z listy i proces dzieli ten sam kod.
- [ ] `src/MediaStation.App/Platform/Window/DesktopShell.cs`, `Platform/System/NativeMethods.txt` -- `ProcessId()`: pid właściciela okna z `GetShellWindow`; `null`, gdy okna nie ma -- wskazuje proces pulpitu.
- [ ] `src/MediaStation.App/CompositionRoot.cs` -- podaj `ProcessCommandLines.All`, `WindowsCommandLine.Arguments` i `new ForeignProcesses(Paths.Profiles, config.Settings.MoonlightExe ?? MoonlightCli.DefaultExecutable(programFiles), Environment.ProcessId, DesktopShell.ProcessId)` -- prawdziwe źródła.
- [ ] `src/MediaStation.App/Platform/System/ProcessCommandLine.cs`, `ProcessCommandLines.cs`, `ProcessImagePaths.cs` -- popraw opisy: kto czyta które źródło -- opis mówi prawdę.

Krok 2, testy czerwone:
- [ ] `tests/MediaStation.Core.Tests/NativeAppHostTests.cs`, `MediaStation.Core.Tests.csproj` -- `Rig` podaje procesy z linią poleceń, domyślnie z argumentami wpisu; dodaj testy z tabeli w Design Notes; dotychczasowe testy zachowują nazwy i sens -- wiersze macierzy.
- [ ] `tests/MediaStation.App.Tests/NativeAdoptionProcessTests.cs`, `MediaStation.App.Tests.csproj`, `NativeMethods.txt` -- test na prawdziwym procesie bez okna (Design Notes) i testy `WindowsCommandLine` oraz `DesktopShell` -- sprawdzenie ponad kryteria, ryzyko high.
- [ ] `tests/MediaStation.Core.Tests/CompositionRootStartupOrderTests.cs` -- sprawdź cztery prawdziwe źródła w `CreateNativeHost` -- zgubiony argument nie może przejść testów.
- [ ] Ten plan, `## Verification` -- uruchom nowe testy na kodzie z kroku 1; zapisz nazwę i komunikat asercji każdego czerwonego testu -- BUG-07.

Krok 3, poprawka:
- [ ] `src/MediaStation.App/Hosts/Native/NativeAdoption.cs`, `NativeAppHost.cs` -- dodaj reguły BUG-01 do BUG-04 do `Roots`; popraw opis klasy hosta -- wszystkie nowe testy są zielone.

Krok 4, dokumenty:
- [ ] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- AD-10, „Adopcja sierot przy starcie”: dodaj regułę `native`; AD-31, „Program Windows”: dodaj zdanie o argumentach i cudzych procesach z odwołaniem do AD-10; AD-26, „Granice wykrywania”: dodaj „ani linii poleceń”. Każda zmiana ma `[zbudowane, ticket 2.11, <data> (auto)]` -- dokument opisuje kod.
- [ ] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/.memlog.md` -- jeden wpis `(event)` o tej poprawce -- reguła „Budowa poprawia AD sama”.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-604: `status: done <data>` i `resolution` z commitem i nazwami testów -- wzór: DW-390.

**Acceptance Criteria:**
- **BUG-01:** WHEN NativeAppHost szuka działającego procesu (probe albo start), NativeAppHost shall przejąć proces tylko wtedy, gdy ma tę samą ścieżkę `exe` i tę samą listę argumentów co wpis.
- **BUG-02:** IF NativeAppHost nie może odczytać linii poleceń kandydata, THEN NativeAppHost shall nie przejmować tego procesu.
- **BUG-03-A:** NativeAppHost shall nie przejmować procesu, który ma `--user-data-dir` w folderze profili MediaStation.
- **BUG-03-B:** WHILE rejestr ma wpis `moonlight`, NativeAppHost shall nie przejmować procesu klienta Moonlight.
- **BUG-04-A:** NativeAppHost shall nie przejmować procesu MediaStation ani żadnego jego przodka.
- **BUG-04-B:** NativeAppHost shall nie przejmować procesu powłoki pulpitu Windows.
- **BUG-05-A:** WHEN żaden kandydat nie spełnia BUG-01 do BUG-04 przy starcie, NativeAppHost shall uruchomić program z wpisu.
- **BUG-05-B:** WHEN żaden kandydat nie spełnia BUG-01 do BUG-04 przy probe, NativeAppHost shall nie wysłać faktu i nie zapisać wpisu w logu.
- **BUG-06:** WHEN działający proces spełnia BUG-01 do BUG-04, NativeAppHost shall wysłać `AppWindowAttached` z `Adopted: true` i nie uruchomić drugiego procesu.
- **BUG-07:** WHEN nowe testy z kolumny „czerwony” biegną na kodzie z kroku 1, każdy shall paść asercją; po kroku 3 każdy shall przejść.
- **E02-REQ-13:** WHEN Stop dotyczy kafelka, który nie przejął procesu, NativeAppHost shall nie wysłać `WM_CLOSE` i nie zabić żadnego procesu.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

Wszystkie decyzje: 2026-12-26 (auto), Plan 2.11. Maszyna: ALDER (`$env:COMPUTERNAME` = ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`, Windows 11 Home).

**Reguła.** `Roots` zostawia proces, który przechodzi wszystkie punkty, a potem bierze `ProcessRoots.Topmost`:
1. Ścieżka obrazu jest równa ścieżce wpisu.
2. `splitArguments(CommandLine)` nie jest `null` i jest równe `args` wpisu (`SequenceEqual`, porządkowo).
3. Żaden argument nie jest `--user-data-dir=<ścieżka>` ze ścieżką w `ProfilesDir`. Nazwa przełącznika i ścieżka porównują się bez różnicy wielkości liter, po `TryFullPath`. Reguła bierze każdy podfolder, a nie listę `appId`, bo profil usuniętej strony też należy do MediaStation.
4. Gdy rejestr ma `moonlight`: ścieżka obrazu jest inna niż klient Moonlight, z dowolnymi argumentami.
5. Nazwa pliku jest inna niż `VersionFolder.ExeName`, a `WindowTreePicker.Descendants(pid, parents)` nie zawiera `OwnPid`. Drugi warunek obejmuje proces własny i wszystkich przodków, także supervisor.
6. Pid jest inny niż `DesktopShellPid()`. Gdy pid pulpitu jest nieznany, odpada każdy `explorer.exe`. Taki stan jest możliwy tuż po zalogowaniu, gdy MediaStation startuje przed pulpitem.

Zapytaj o pulpit raz na wyszukiwanie i tylko wtedy, gdy punkt 1 i 2 dały kandydata.

**Pomiar (ALDER, tylko odczyt).** Okno powłoki należy do `C:\WINDOWS\Explorer.EXE`, a jego linia poleceń nie ma argumentów, więc BUG-01 sam go nie chroni. Zapytanie WMI z linią poleceń trwa 41–51 ms, a bez niej 31–46 ms. Z 232 procesów 68 ma ścieżkę i każdy z nich ma też linię poleceń.

**Podział argumentów.** `MoonlightCli.SplitCommandLine` ma inną regułę dla podwójnego cudzysłowu, więc produkcja używa `CommandLineToArgvW`. `MediaStation.Core.Tests` nie ma CsWin32. Dlatego podział jest szwem: `Rig` używa tam `MoonlightCli.SplitCommandLine` bez pierwszego elementu, a prawdziwą funkcję sprawdza `MediaStation.App.Tests`.

**Testy hosta.** Każda reguła 3–6 potrzebuje wpisu z argumentami identycznymi jak w procesie. Inaczej test przechodzi przez samo BUG-01 i niczego nie dowodzi.

| Test w `NativeAppHostTests` | Kryterium | Na kodzie z kroku 1 |
| --- | --- | --- |
| `Probe_leaves_a_process_with_other_arguments_alone` (inne, inna kolejność, inna wielkość liter, tylko wpis, tylko proces) | BUG-01, BUG-05-B | czerwony |
| `Start_beside_a_process_with_other_arguments_starts_the_program` | BUG-01, BUG-05-A | czerwony |
| `Stop_does_not_close_a_process_with_other_arguments` | E02-REQ-13 | czerwony |
| `The_process_with_the_same_arguments_with_spaces_and_quotes_is_the_one_adopted` (dwa procesy) | BUG-01, BUG-06 | czerwony |
| `A_process_without_a_readable_command_line_is_not_adopted` (pusta linia, podział daje `null`) | BUG-02 | czerwony |
| `A_browser_with_a_profile_of_MediaStation_is_not_adopted` (`msedge.exe`) | BUG-03-A | czerwony |
| `The_Moonlight_client_is_not_adopted_while_the_registry_has_a_moonlight_entry` | BUG-03-B | czerwony |
| `The_desktop_is_not_adopted` (`explorer.exe`: pid pulpitu, pulpit nieznany) | BUG-04-B | czerwony |
| `MediaStation_and_its_ancestors_are_not_adopted` (własny, inny folder, rodzic, dziadek, pętla w mapie) | BUG-04-A | czerwony |
| `A_process_that_belongs_to_nobody_else_is_adopted` (Edge z innym profilem, Moonlight bez wpisu, drugi `explorer.exe`) | BUG-06 | zielony |
| `The_root_is_adopted_when_its_helper_has_other_arguments` | BUG-06 | zielony |

`Matching_roots_are_the_matching_pids_whose_parent_does_not_match` przechodzi na `NativeAdoption.Roots` i zostaje zielony.

**Test na prawdziwym procesie** (`MediaStation.App.Tests`, bez cechy `Desktop`):
- Dołącz do projektu `NativeAppHost.cs` i pliki, których potrzebuje, w tym `ProcessAppHost.cs`, `SystemHostProcess.cs`, `ProcessCommandLines.cs` i `Win32ProcessSnapshot.cs`. `NativeMethods.txt` tego projektu dostaje `GetShellWindow` i symbole `CreateToolhelp32Snapshot` z listy App.
- Pierwszy host uruchamia kopię `powershell.exe` z folderu ze spacją w nazwie, ze skryptem, który czeka na stdin. Szew startu ustawia tylko `CreateNoWindow` i przekierowanie stdin, a potem woła `SystemHostProcess.Start`. Argumenty: `one`, `two words`, `--path=C:\a b\`, `say "hi"`.
- Fałszywe jest tylko `IWindowApi`: podaje jedno okno z pid tego procesu.
- Nowy host z tym samym wpisem (jak po restarcie MediaStation) i z prawdziwymi źródłami przejmuje ten pid. Host z wpisem, który różni się jednym argumentem, milczy; ta asercja jest czerwona na kodzie z kroku 1.
- Test sprawdza też wprost: `WindowsCommandLine.Arguments` na linii z WMI daje listę argumentów wpisu.
- `finally` kończy proces i usuwa folder.

`WindowsCommandLine`: `null`, pusty tekst i same spacje dają `null`; linia bez argumentów daje pustą listę. `DesktopShell.ProcessId()` daje `null` albo pid żywego procesu `explorer`.

**Tekst reguły dla AD-10:** „Proces programu `native` host przejmuje tylko wtedy, gdy ma tę samą ścieżkę `exe` i tę samą listę argumentów co wpis (podział `CommandLineToArgvW`, porównanie dokładne). Host pomija proces bez czytelnej linii poleceń, proces z profilem z `profiles\`, klienta Moonlight, gdy rejestr ma wpis `moonlight`, MediaStation z przodkami i pulpit Windows. Ta sama reguła działa przed startem programu.”

**Przyjęte granice:**
- Dwa kafelki z tym samym `exe` i tymi samymi `args` dalej dzielą jeden proces (BUG-06: „jak dotąd”). To ten sam program, więc zamknięcie jednego kafelka zamyka go też dla drugiego.
- Program, który po starcie zmienia własną linię poleceń albo oddaje pracę procesowi z innymi argumentami, nie zostanie przejęty (założenie biletu). Wynik to druga instancja albo `Failed`.
- Gdy Windows użyje ponownie pid zmarłego przodka MediaStation, host może uznać obcy proces za przodka i go nie przejąć. To bezpieczna strona.

**Ryzyka.** Zachowanie zmienionego kodu bez testu, self-testu i symulatora: prawdziwy pulpit, prawdziwy Edge z profilem i prawdziwy klient Moonlight jako kandydaci; testy sprawdzają te reguły na danych, a źródła (WMI, okno powłoki) osobno. Program z prawami administratora, którego linii poleceń Windows nie podaje, nie był mierzony.

## Verification

Maszyna planu: ALDER. Dev zapisuje maszynę jeszcze raz. Etap planu nie uruchomił builda ani testów repo.

**Commands:**
- `dotnet test tests/MediaStation.Core.Tests --filter "FullyQualifiedName~NativeAppHostTests&Category!=Desktop"` na kodzie z kroku 1 -- expected: padają asercją dokładnie testy z kolumny „czerwony”; zapisz nazwy i komunikaty.
- `dotnet test tests/MediaStation.App.Tests --filter "FullyQualifiedName~NativeAdoptionProcessTests&Category!=Desktop"` na kodzie z kroku 1 -- expected: pada asercja o wpisie z jednym innym argumentem; zapisz komunikat.
- `dotnet build MediaStation.slnx` -- expected: kod 0, bez nowych ostrzeżeń w zmienionych plikach.
- `dotnet test --filter "Category!=Desktop"` -- expected: 0 błędów; całe wyjście w `%TEMP%\mediastation-briefs\2.11-dev-test-<k>.log`.
- `git diff --stat 0b120d323c090436328a96fb01cf26ba79dcee9b -- src/MediaStation.App/Hosts/Browser src/MediaStation.App/Hosts/Moonlight src/MediaStation.App/Hosts/ProcessAppHost.cs src/MediaStation.Core web` -- expected: puste wyjście.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.11`, w tle, z limitem co najmniej 60 min -- expected: ostatnia linia `GATE PASS`.

**Live (not-applicable: live checks off):**
- `not-applicable`, `live checks off`: na UM760 dodaj z listy dwa programy z tym samym `exe` i różnymi argumentami, uruchom pierwszy, potem drugi. Drugi kafelek nie pokazuje okna pierwszego, a zamknięcie drugiego nie zamyka pierwszego.
- `not-applicable`, `live checks off`: dodaj kafelek z `explorer.exe`, uruchom go i zamknij. Pulpit i pasek zadań Windows zostają.
- `not-applicable`, `live checks off`: uruchom Netflix, potem uruchom i zamknij kafelek Microsoft Edge. Netflix działa dalej.
- `not-applicable`, `live checks off`: uruchom program z kafelka i uruchom ponownie MediaStation. Kafelek ma stan „W tle”, a OK wraca do tego samego okna bez drugiej instancji.
- `not-applicable`, `live checks off`: `tools/check-native-tracer.ps1` (R1–R3, adopcja po restarcie); uruchamia go tylko żywy bieg.

Te punkty są best-effort w akceptacji epiki na UM760.

## Auto Run Result

Status: ready-for-dev

Etap plan, 2026-12-26, ALDER (płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`, Windows 11 Home). Baza `0b120d323c090436328a96fb01cf26ba79dcee9b` jest przodkiem `HEAD` (kod 0). Etap zmienił tylko ten plik. Nie było przebiegu testów, więc nie ma logu `2.11-plan-test-<k>.log` ani czerwonych testów do zapisania.
