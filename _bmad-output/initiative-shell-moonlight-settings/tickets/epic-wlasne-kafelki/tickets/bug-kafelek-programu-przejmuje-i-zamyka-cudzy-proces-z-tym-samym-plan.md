---
title: 'Kafelek programu przejmuje i zamyka cudzy proces z tym samym plikiem exe'
type: bugfix
ticket: '11'
created: '2026-12-26'
status: built
baseline_revision: '26c7949a41a840e8d8acd1ba4ecf7f4d2bef0961'
route: full
route_source: pinned
risk: high
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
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
- [x] `src/MediaStation.App/Hosts/Native/NativeAdoption.cs` -- dodaj rekord `ForeignProcesses(string ProfilesDir, string MoonlightClient, int OwnPid, Func<int?> DesktopShellPid)` i czystą funkcję `Roots`, na razie z samym porównaniem ścieżki (dzisiejsze `MatchingRoots`) -- reguła ma jedno miejsce i nie zna Win32.
- [x] `src/MediaStation.App/Hosts/Native/NativeAppHost.cs` -- zamień `imagePaths` na `processes` (`ProcessCommandLine`); dodaj `splitArguments: Func<string, IReadOnlyList<string>?>` i `ForeignProcesses`, oba przed `findExe`; trzymaj wpisy `native` i fakt „jest wpis `moonlight`” w jednym obiekcie podmienianym w `SetRegistry` -- host dostaje wszystkie dane, a jeszcze ich nie używa.
- [x] `src/MediaStation.App/Platform/System/WindowsCommandLine.cs` -- `Arguments(string? commandLine)`: lista bez programu z `CommandLineToArgvW`; `null` dla pustej linii i dla błędu -- pusta linia w tej funkcji Windows daje ścieżkę własnego procesu, więc trzeba ją odrzucić wcześniej.
- [x] `src/MediaStation.App/Hosts/Programs/AppsFolderReader.cs` -- `SplitArguments` woła `WindowsCommandLine.Arguments("x " + arguments) ?? []` -- wpis z listy i proces dzieli ten sam kod.
- [x] `src/MediaStation.App/Platform/Window/DesktopShell.cs`, `Platform/System/NativeMethods.txt` -- `ProcessId()`: pid właściciela okna z `GetShellWindow`; `null`, gdy okna nie ma -- wskazuje proces pulpitu.
- [x] `src/MediaStation.App/CompositionRoot.cs` -- podaj `ProcessCommandLines.All`, `WindowsCommandLine.Arguments` i `new ForeignProcesses(Paths.Profiles, config.Settings.MoonlightExe ?? MoonlightCli.DefaultExecutable(programFiles), Environment.ProcessId, DesktopShell.ProcessId)` -- prawdziwe źródła.
- [x] `src/MediaStation.App/Platform/System/ProcessCommandLine.cs`, `ProcessCommandLines.cs`, `ProcessImagePaths.cs` -- popraw opisy: kto czyta które źródło -- opis mówi prawdę.

Krok 2, testy czerwone:
- [x] `tests/MediaStation.Core.Tests/NativeAppHostTests.cs`, `MediaStation.Core.Tests.csproj` -- `Rig` podaje procesy z linią poleceń, domyślnie z argumentami wpisu; dodaj testy z tabeli w Design Notes; dotychczasowe testy zachowują nazwy i sens -- wiersze macierzy.
- [x] `tests/MediaStation.App.Tests/NativeAdoptionProcessTests.cs`, `MediaStation.App.Tests.csproj`, `NativeMethods.txt` -- test na prawdziwym procesie bez okna (Design Notes) i testy `WindowsCommandLine` oraz `DesktopShell` -- sprawdzenie ponad kryteria, ryzyko high.
- [x] `tests/MediaStation.Core.Tests/CompositionRootStartupOrderTests.cs` -- sprawdź cztery prawdziwe źródła w `CreateNativeHost` -- zgubiony argument nie może przejść testów.
- [x] Ten plan, `## Verification` -- uruchom nowe testy na kodzie z kroku 1; zapisz nazwę i komunikat asercji każdego czerwonego testu -- BUG-07.

Krok 3, poprawka:
- [x] `src/MediaStation.App/Hosts/Native/NativeAdoption.cs`, `NativeAppHost.cs` -- dodaj reguły BUG-01 do BUG-04 do `Roots`; popraw opis klasy hosta -- wszystkie nowe testy są zielone.

Krok 4, dokumenty:
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- AD-10, „Adopcja sierot przy starcie”: dodaj regułę `native`; AD-31, „Program Windows”: dodaj zdanie o argumentach i cudzych procesach z odwołaniem do AD-10; AD-26, „Granice wykrywania”: dodaj „ani linii poleceń”. Każda zmiana ma `[zbudowane, ticket 2.11, <data> (auto)]` -- dokument opisuje kod.
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/.memlog.md` -- jeden wpis `(event)` o tej poprawce -- reguła „Budowa poprawia AD sama”.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-604: `status: done <data>` i `resolution` z commitem i nazwami testów -- wzór: DW-390.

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

Etap dev, 2026-12-26, ALDER (`$env:COMPUTERNAME` = ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`, Windows 11 Home).

**Decyzje (auto):**
- Reguły 3, 4 i nazwę `MediaStation.exe` `Roots` sprawdza raz na wpisie, a nie na każdym procesie. Każdy kandydat ma ścieżkę i argumenty wpisu, więc odpowiedź jest dla wszystkich taka sama.
- Folder `profiles\` sam też liczy się jako profil MediaStation (wątpliwość na stronę „nie przejmuj”).
- Test na prawdziwym procesie usuwa swój folder z ponowieniami. Po `KillTree` Windows trzymał plik `powershell.exe` przez chwilę, a `Directory.Delete` rzucał `UnauthorizedAccessException`, który przykrywał asercję.
- `Rig` zachował nazwy `ImagePathCalls`, `BlockFirstImagePaths` i `ImagePathsThrow`, bo korzysta z nich `NativeAppLoopTests`. Dotyczą teraz listy procesów.

**Pliki:** nowe `NativeAdoption.cs`, `WindowsCommandLine.cs`, `DesktopShell.cs`, `NativeAdoptionProcessTests.cs`; zmienione `NativeAppHost.cs`, `AppsFolderReader.cs`, `CompositionRoot.cs`, `NativeMethods.txt` (App i App.Tests), trzy opisy w `Platform/System/`, `NativeAppHostTests.cs`, `CompositionRootStartupOrderTests.cs`, dwa pliki `.csproj` testów, `architecture-mediastation.md`, `.memlog.md`.

**Czerwone testy (BUG-07), kod z kroku 1, baza `26c7949a`:**
- `NativeAppHostTests` (log `%TEMP%\mediastation-briefs\2.11-dev-test-1.log`): 101 testów, 22 czerwone, dokładnie wiersze „czerwony” z tabeli w Design Notes. Każdy padł asercją:
  - `Assert.Empty() Failure: Collection was not empty` z faktem `AppWindowAttached { …, Adopted = True }`: `Probe_leaves_a_process_with_other_arguments_alone` (5 wierszy), `A_browser_with_a_profile_of_MediaStation_is_not_adopted` (4), `A_process_without_a_readable_command_line_is_not_adopted` (2), `The_Moonlight_client_is_not_adopted_while_the_registry_has_a_moonlight_entry`, `The_desktop_is_not_adopted` (2).
  - `MediaStation_and_its_ancestors_are_not_adopted` (5): komunikat `<przypadek>: AppWindowAttached { …, Adopted = True }`.
  - `Start_beside_a_process_with_other_arguments_starts_the_program`: `Assert.Single() Failure: The collection was empty`.
  - `Stop_does_not_close_a_process_with_other_arguments`: `Assert.Empty() Failure: Collection was not empty`, `[7001]` (poszło `WM_CLOSE`).
  - `The_process_with_the_same_arguments_with_spaces_and_quotes_is_the_one_adopted`: `Assert.Equal() Failure: Collections differ`, przejęty pid 700 zamiast 710.
- `NativeAdoptionProcessTests` (log `2.11-dev-test-5.log`): 8 testów, 1 czerwony, `A_new_host_adopts_the_running_program_by_its_path_and_arguments`: `Assert.Empty() Failure: Collection was not empty`, host z jednym innym argumentem dał `AppWindowAttached { …, Adopted = True }`. Logi 2 i 3 to błąd kompilacji (brak `using System.IO`), a log 4 to błąd usuwania folderu; nie liczą się jako dowód.

**Pełne przebiegi testów:**
- `%TEMP%\mediastation-briefs\2.11-dev-test-6.log`: 7492 testów, 2 czerwone, oba z kodu testów tego ticketu, oba poprawione:
  - `MediaStation.Core.Tests.DesktopTraitGuardTests.Every_app_test_class_whose_file_uses_a_desktop_api_has_the_Desktop_trait` — literał `notepad.exe` w nowym teście App; zmieniony na `program.exe`.
  - `MediaStation.Core.Tests.NativeAppLoopTests.A_quick_ok_after_a_restart_over_a_live_app_adopts_it_and_starts_no_second_instance` — `Rig` miał wpis z innymi argumentami niż pętla, więc host słusznie nie przejął procesu; `Rig` dostaje wpis pętli.
- `2.11-dev-test-7.log`: 7492/7492.
- `2.11-dev-test-10.log` (po poprawkach z przeglądu, commit `75fe450f`): 7496/7496.

**Po przeglądzie (poprawki w `75fe450f`):** reguła odrzuca też przodków powłoki pulpitu (`A_program_that_started_the_desktop_is_not_adopted`, czerwony przed poprawką: `2.11-dev-test-9.log`, 105 testów, 1 czerwony); test klienta Moonlight i nazw `explorer.exe` oraz `MediaStation.exe` z inną wielkością liter; AD-10 i AD-26 doprecyzowane.

## Plan Change Log

## Review Triage Log

### 2026-12-26 — Review pass
- verdicts: 30 findings — high 0, medium 2, low 23, false 5, maybe-false 0
- findings:
  - `[low]` `[patch]` (blind) DW-604 ma dalej `status: open` — zamknięcie wpisu jest zadaniem planu; idzie po commicie kodu, z jego SHA.
  - `[low]` `[reject]` (blind) Ścieżka programu bez cudzysłowu i ze spacją nie pasuje — host i Windows uruchamiają programy z cudzysłowem; taki proces musiałby uruchomić obcy skrypt. Wynik to druga instancja, którą ticket przyjmuje (Notes, Sofia), a poprawka dodaje drugą regułę podziału obok `CommandLineToArgvW` z intencji.
  - `[medium]` `[patch]` (blind) Przodek pulpitu i przodek klienta Moonlight nie są chronione — dla pulpitu prawda: Stop zabija drzewo, więc program, który uruchomił pulpit, zabrałby pasek zadań. Poprawione: reguła odrzuca proces, którego drzewo ma pid pulpitu; test `A_program_that_started_the_desktop_is_not_adopted` padał przed poprawką (log `2.11-dev-test-9.log`). Część o Moonlight bez zmian: klient uruchomiony przez program z kafelka należy do drzewa tego programu, tak jak po starcie z kafelka. Łańcucha rodziców na prawdziwym Windows nikt nie zmierzył (live checks off).
  - `[low]` `[reject]` (blind) Program, który oddaje pracę (`explorer.exe`, `msedge.exe`), po odrzuceniu przejęcia kończy jako `Failed` — intencja wyklucza zmianę startu, a ticket przyjmuje `Failed` zamiast zamkniętego cudzego procesu (Notes, Sofia).
  - `[false]` `[reject]` (blind) Strażnik profilu zna tylko `--user-data-dir=` — argumenty wpisu i procesu muszą być identyczne, a MediaStation startuje przeglądarkę z `--user-data-dir=`; wpis z inną pisownią nie pasuje do jej procesu.
  - `[low]` `[patch]` (blind) AD-26 przedstawia niezmierzone zachowanie jako zbudowane — zdanie rozdzielone: brak ścieżki ma pomiar, a brak linii poleceń jest osobnym zdaniem o zbudowanej regule.
  - `[low]` `[patch]` (blind) AD-10 nie ma przyjętych granic ani reguł o `MediaStation.exe` i nieznanym pulpicie — dopisane w AD-10.
  - `[low]` `[reject]` (blind) Testy negatywne mogą przejść bez sprawdzenia, bo czekają stały czas — to wzór tego pliku testów (`Settled`), a na kodzie z kroku 1 padły wszystkie czerwone wiersze; sygnał końca sondy wymagałby nowego szwu w produkcji.
  - `[low]` `[reject]` (blind) Inni właściciele są testowani głównie przez probe — probe i start idą przez to samo `TryAdopt`, a start ma test dla innych argumentów.
  - `[low]` `[reject]` (blind) Test pulpitu przechodzi bez asercji, gdy `ProcessId()` daje `null` — stałe `null` prowadzi tylko na bezpieczną stronę (żaden `explorer.exe` nie jest przejęty).
  - `[low]` `[reject]` (blind) Test composition root pada nieczytelnie, gdy brakuje znacznika — test i tak pada; dotyczy tylko komunikatu dla programisty.
  - `[low]` `[reject]` (blind) Antywirus może zablokować kopię `powershell.exe` — trzy przebiegi na ALDER przeszły ten test; poprawka wymaga osobnego programu pomocniczego.
  - `[false]` `[reject]` (blind) Jeden start czyta dwa różne rejestry — `TryAdopt` idzie synchronicznie zaraz po odczycie wpisu, a nowszy fakt o wpisie `moonlight` jest tym, którego żąda BUG-03-B.
  - `[medium]` `[patch]` (edge) Proces jest przodkiem powłoki pulpitu — ta sama przyczyna i ta sama poprawka co w wierszu o przodku pulpitu.
  - `[low]` `[reject]` (edge) Ścieżka bez cudzysłowu ze spacją — jak w wierszu `blind` o tym samym.
  - `[low]` `[reject]` (edge) Dwa kafelki z tym samym `exe` i `args` dzielą proces — BUG-06 każe przejąć proces, który spełnia BUG-01 do BUG-04; to ten sam program, a adopcja po ścieżce robiła to już przed zmianą.
  - `[low]` `[patch]` (verification-gap) Nie ma testu klienta Moonlight, gdy wpis i ustawienia różnią się wielkością liter — test używa teraz ścieżki wpisu wielkimi literami.
  - `[low]` `[patch]` (verification-gap) Nazwy `explorer.exe` i `MediaStation.exe` mają testy tylko w jednej pisowni — dodane wiersze `Explorer.EXE` i `mediastation.EXE`.
  - `[low]` `[reject]` (intent) Dwa kafelki z tym samym programem — jak w wierszu `edge`.
  - `[low]` `[reject]` (intent) Reguła sprawdza proces, a Stop zabija drzewo — dla pulpitu poprawione; program z kafelka, który sam uruchomił Moonlight albo przeglądarkę, ma je w swoim drzewie także po zwykłym starcie.
  - `[low]` `[reject]` (intent) Istniejącej sesji host nie sprawdza ponownie — sesja należy już do kafelka, a ponowne sprawdzenie porzuciłoby działający program.
  - `[false]` `[reject]` (intent) Przodek jest rozpoznany tylko przez żywy łańcuch rodziców — `KillTree` idzie tym samym łańcuchem, więc bez niego Stop też nie dochodzi do MediaStation.
  - `[false]` `[reject]` (intent) Testy Core dzielą linię inaczej niż produkcja — test w App.Tests prowadzi prawdziwy host z `WindowsCommandLine` na prawdziwym procesie.
  - `[low]` `[reject]` (intent) Reguły BUG-03 i BUG-04 nie mają testu na prawdziwych procesach — intencja wyklucza live checki.
  - `[low]` `[reject]` (intent) Test pulpitu kończy się wcześniej bez okna powłoki — jak w wierszu `blind`.
  - `[low]` `[reject]` (intent) Composition root jest sprawdzony wyrażeniem na źródle — to przyjęty sposób dla `CompositionRoot`, który bez okna nie działa.
  - `[low]` `[reject]` (intent) BUG-05-A ma test startu tylko dla innych argumentów — jak w wierszu `blind`.
  - `[low]` `[reject]` (intent) E02-REQ-13 (Stop) ma test tylko dla innych argumentów — odrzucony kandydat nie tworzy sesji, a testy probe sprawdzają, że host nie wysyła faktu.
  - `[low]` `[reject]` (intent) Asercje negatywne czekają stały czas — jak w wierszu `blind`.
  - `[false]` `[reject]` (intent) BUG-07 nie da się sprawdzić z diffu — czerwone przebiegi są w `## Implementation Notes`.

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

**Wyniki (etap dev, 2026-12-26, ALDER):**

| Polecenie | Kod | Commit | Wynik |
| --- | --- | --- | --- |
| `dotnet test tests/MediaStation.Core.Tests --filter "FullyQualifiedName~NativeAppHostTests&Category!=Desktop"` | 2 | `26c7949a` + kod z kroku 1 | 101 testów, 22 czerwone (`2.11-dev-test-1.log`) |
| `dotnet test tests/MediaStation.App.Tests --filter "FullyQualifiedName~NativeAdoptionProcessTests&Category!=Desktop"` | 2 | `26c7949a` + kod z kroku 1 | 8 testów, 1 czerwony (`2.11-dev-test-5.log`) |
| `dotnet build MediaStation.slnx` | 0 | `75fe450f` | 0 błędów, 19 ostrzeżeń, żadne w zmienionych plikach (`2.11-dev-build-2.log`) |
| `dotnet test --filter "Category!=Desktop"` | 0 | `75fe450f` | 7496/7496 (`2.11-dev-test-10.log`) |
| `git diff --stat 0b120d323c090436328a96fb01cf26ba79dcee9b -- src/MediaStation.App/Hosts/Browser src/MediaStation.App/Hosts/Moonlight src/MediaStation.App/Hosts/ProcessAppHost.cs src/MediaStation.Core web` | 0 | `75fe450f` | puste wyjście |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.11` | 0 | `89ab1f4f` | `GATE PASS`, 37 min wall, 2240 s kroków (`2.11-dev-gate-1.log`) |

**Live (not-applicable: live checks off):**
- `not-applicable`, `live checks off`: na UM760 dodaj z listy dwa programy z tym samym `exe` i różnymi argumentami, uruchom pierwszy, potem drugi. Drugi kafelek nie pokazuje okna pierwszego, a zamknięcie drugiego nie zamyka pierwszego.
- `not-applicable`, `live checks off`: dodaj kafelek z `explorer.exe`, uruchom go i zamknij. Pulpit i pasek zadań Windows zostają.
- `not-applicable`, `live checks off`: uruchom Netflix, potem uruchom i zamknij kafelek Microsoft Edge. Netflix działa dalej.
- `not-applicable`, `live checks off`: uruchom program z kafelka i uruchom ponownie MediaStation. Kafelek ma stan „W tle”, a OK wraca do tego samego okna bez drugiej instancji.
- `not-applicable`, `live checks off`: gdy działa kafelek Moonlight, uruchom i zamknij kafelek programu, który wskazuje ten sam `Moonlight.exe`. Moonlight działa dalej. (przegląd)
- `not-applicable`, `live checks off`: uruchom program z prawami administratora, potem uruchom ponownie MediaStation. Kafelek nie przejmuje programu bez czytelnej linii poleceń, a cudzy proces działa dalej. (przegląd)
- `not-applicable`, `live checks off`: `tools/check-native-tracer.ps1` (R1–R3, adopcja po restarcie); uruchamia go tylko żywy bieg.

Te punkty są best-effort w akceptacji epiki na UM760.

## Auto Run Result

Status: built

Etap dev, 2026-12-26, ALDER (`$env:COMPUTERNAME` = ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`, Windows 11 Home). Poprawka: `75fe450f`.

**Zmiana:** host programu `native` przejmuje działający proces tylko z tą samą ścieżką `exe` i tą samą listą argumentów co wpis. Pomija proces bez czytelnej linii poleceń, profile przeglądarki MediaStation, klienta Moonlight przy wpisie `moonlight`, MediaStation z przodkami i pulpit Windows z przodkami (DW-604).

**Pliki:**
- `Hosts/Native/NativeAdoption.cs` (nowy) — reguła wyboru procesów, bez wywołań Windows.
- `Hosts/Native/NativeAppHost.cs` — lista procesów z linią poleceń i wywołanie reguły.
- `Platform/System/WindowsCommandLine.cs` (nowy) — podział linii poleceń przez `CommandLineToArgvW`.
- `Platform/Window/DesktopShell.cs` (nowy) — pid powłoki pulpitu.
- `Hosts/Programs/AppsFolderReader.cs` — używa wspólnego podziału.
- `CompositionRoot.cs`, `NativeMethods.txt` — prawdziwe źródła i `GetShellWindow`.
- `ProcessCommandLine.cs`, `ProcessCommandLines.cs`, `ProcessImagePaths.cs` — opisy.
- `tests/` — testy reguły, test na prawdziwym procesie, sprawdzenie composition root.
- `architecture-mediastation.md`, `.memlog.md`, `deferred-work.md` — AD-10, AD-26, AD-31 i zamknięcie DW-604.

**Przegląd (thorough, 4 soczewki, 30 uwag):**
- Poprawki: 1 wpis `medium` (przodek powłoki pulpitu) i 5 wpisów `low` (DW-604, AD-26, AD-10, test klienta Moonlight, testy nazw plików).
- Odroczone: nic.
- Odrzucone jako `false` (5): pisownia `--user-data-dir` (argumenty muszą być identyczne); dwa rejestry w jednym starcie (nowszy fakt jest właściwy); łańcuch rodziców (`KillTree` idzie tym samym łańcuchem); podział linii w testach Core (App.Tests sprawdza produkcyjny); BUG-07 (czerwone przebiegi są w planie).
- Odrzucone jako `low` (18 wierszy): ścieżka bez cudzysłowu ze spacją (2; ticket przyjmuje drugą instancję); program oddający pracę kończy `Failed` (intencja wyklucza zmianę startu); dwa kafelki z tym samym programem (2; BUG-06 każe przejąć); dzieci programu z kafelka należą do jego drzewa; istniejąca sesja bez ponownego sprawdzenia (porzuciłaby program); stały czas w testach negatywnych (2; wzór pliku testów); probe i start mają jedno `TryAdopt` (3, w tym Stop); test pulpitu bez okna powłoki (2; bezpieczna strona); composition root sprawdzany na źródle i jego komunikat (2; przyjęty sposób); antywirus (test przeszedł na ALDER); brak testu na żywych programach (live checks off).

**Follow-up review recommendation:** true. Żaden test, self-test ani symulator nie uruchamia tych zachowań zmienionego kodu: prawdziwy pulpit i łańcuch jego przodków, prawdziwy Edge z profilem i prawdziwy klient Moonlight jako kandydaci oraz linia poleceń programu z prawami administratora. Poprawione wpisy: `high` 0, `medium` 1, `low` 5.

**Weryfikacja:** tabela w `## Verification`. `dotnet build` z kodem 0, `dotnet test --filter "Category!=Desktop"` 7496/7496, `GATE PASS` na `89ab1f4f`. Punkty żywe: `not-applicable`, `live checks off`.

**Ryzyka, które zostają:**
- Dwa kafelki z tym samym `exe` i `args` dzielą jeden proces.
- Program, który zmienia własną linię poleceń albo oddaje pracę procesowi z innymi argumentami, nie jest przejęty.
- Zachowania wymienione w rekomendacji follow-up sprawdzi akceptacja epiki na UM760.

## Independent review

2026-12-26, sesja „Review 2.11”, ALDER (`$env:COMPUTERNAME` = ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Skill `bmad-review`, soczewki `adversarial` (14 uwag), `edge-case-hunter` (8) i `verification-gap` (4). Zakres: diff `0b120d32...ac0887fe`; plan dostała tylko soczewka `edge-case-hunter`. Poprawki: `642ab2ef`.

**Wynik: 26 uwag: 11 patch, 0 defer, 15 reject.** Uwagi o tej samej przyczynie stoją w jednym wierszu.

**Patch**
- `[medium]` (adversarial, edge, verification-gap; 3 uwagi) Pusta migawka procesów wyłącza ochronę przodków. `Win32ProcessSnapshot.ParentMap` zwraca pustą listę, gdy Windows nie da migawki, więc przodek MediaStation albo pulpitu przechodził jako kandydat. Teraz `Roots` nie daje nic, gdy migawka nie zawiera MediaStation. Test `Without_the_process_tree_there_are_no_roots` padał przed poprawką.
- `[medium]` (adversarial, edge; 2 uwagi) Reguła usuwała obcy korzeń przed wyborem korzeni, więc jego proces potomny z tą samą linią poleceń stawał się korzeniem i Stop kończył część cudzego programu. Teraz wybór korzeni jest pierwszy. Test `A_helper_of_a_foreign_root_is_not_a_root` (3 wiersze) padał przed poprawką.
- `[medium]` (adversarial, verification-gap; 2 uwagi) Test pulpitu przechodził, gdy `DesktopShell.ProcessId()` zawsze dawał `null`. Test pyta teraz Windows o okno powłoki i wymaga pid, gdy ono jest. Sprawdza też regułę na prawdziwym pulpicie, tylko odczytem.
- `[medium]` (verification-gap) Żaden test nie zależał od prawdziwej mapy rodziców. Test na prawdziwym procesie stawia teraz uruchomiony program w roli MediaStation i sprawdza, że proces testu, czyli jego rodzic, nie jest korzeniem. Ma też kontrolę pozytywną.
- `[low]` (adversarial) Komentarz „no owner here” w `NativeAppHost` był nieprawdziwy dla dwóch kafelków z tym samym programem. Komentarz poprawiony; samo dzielenie procesu to przyjęta granica (BUG-06, AD-10).
- `[low]` (adversarial) Komentarz „the program starts beside it” pomijał program z jedną instancją. Komentarz poprawiony; stan `Failed` przyjmuje ticket (Notes, Sofia).
- `[low]` (adversarial) Punkty żywe nie miały klienta Moonlight ani programu z prawami administratora. Dopisane w `## Verification`, „Live”.

**Reject**
- (adversarial, edge, verification-gap; 3 uwagi) Ponownie użyty pid zmarłego rodzica pulpitu daje fałszywego przodka. Skutek jest rzadki i po bezpiecznej stronie: druga instancja, a nie zamknięty cudzy proces. Naprawa wymaga czasu startu każdego procesu w migawce, z której korzystają też inne hosty.
- (adversarial, edge, oraz `claim` z edge; 3 uwagi) Ścieżka programu bez cudzysłowu i ze spacją. Powód z przeglądu dev był nieścisły: taką linię może dać także wpis autostartu, a nie tylko skrypt. Odrzucone z innego powodu: BUG-01 każe dzielić linię regułą Windows, a sam program dostaje wtedy tę samą, inną listę argumentów. Ticket przyjmuje drugą instancję.
- (adversarial, edge; 2 uwagi) Inna pisownia ścieżki profilu albo klienta: `-user-data-dir`, junction, nazwa 8.3. Argumenty wpisu i procesu muszą być identyczne, a MediaStation zawsze startuje przeglądarkę z `--user-data-dir=<profiles>`, więc jej proces nie przejdzie w innej pisowni. Dla klienta Moonlight trzeba dwóch różnych pisowni jednego pliku w ustawieniach i we wpisie. Nazwy ścieżek host porównuje tak samo w całym kodzie.
- (adversarial, `claim` z edge; 2 uwagi) Adoptowana sesja nie jest porównywana po `setProgram`. Kafelek z żywą adoptowaną sesją jest w stanie `Background`, a wtedy OK wraca do okna i nie wysyła `StartApp` (`Orchestrator.Launch.cs:54`). AD-25 mówi, że okno starego programu zostaje.
- (edge) Rodzic z tym samym `exe` i innymi argumentami ma proces potomny, który pasuje do wpisu. Taki proces spełnia BUG-01 do BUG-04, więc BUG-06 każe go przejąć.
- (adversarial) Brak wpisu w logu o odrzuconym kandydacie. BUG-05-B i kontrakt intencji zabraniają tego wpisu.
- (adversarial) Dwa odczyty `_registry` w jednym szukaniu. Nowsza wartość `moonlight` jest właściwa dla BUG-03-B, a nowszy wpis nie zmienia trwającego startu.
- (adversarial) Stały czas w testach negatywnych. To wzór tego pliku testów, a czerwone przebiegi dowodzą, że testy wykrywają błąd. Nowe testy z tego przeglądu wołają `Roots` wprost, bez czekania.
- (adversarial) Dwa podziały linii poleceń. Ticket zabrania zmiany hosta Moonlight, a produkcyjny podział sprawdza test na prawdziwym procesie, także ze spacją i cudzysłowem.

**Decyzja szersza niż BUG-04 (przodkowie powłoki pulpitu): utrzymana.** Stop kończy całe drzewo, więc bez niej zamknięcie kafelka mogłoby zamknąć pulpit. Decyzja jest teraz zapisana w `Notes` ticketu.

**Dalej bez testu:** prawdziwy Edge z profilem MediaStation, prawdziwy klient Moonlight i linia poleceń programu z prawami administratora. Należą do akceptacji epiki na UM760.

**Weryfikacja (ALDER, kod z `642ab2ef`):**

| Polecenie | Kod | Wynik |
| --- | --- | --- |
| `NativeAppHostTests` przed poprawką | 2 | 109 testów, 4 czerwone: `Without_the_process_tree_there_are_no_roots` (`Assert.Empty() Failure: Collection was not empty`) i 3 wiersze `A_helper_of_a_foreign_root_is_not_a_root` (`<przypadek>: 701`) (`2.11-review-test-1.log`) |
| `NativeAdoptionProcessTests` przed poprawką | 0 | 8/8; nowe asercje zamykają luki w testach, a nie błąd (`2.11-review-test-2.log`) |
| `NativeAppHostTests` po poprawce | 0 | 109/109 (`2.11-review-test-3.log`) |
| `NativeAdoptionProcessTests` po poprawce | 0 | 8/8 (`2.11-review-test-4.log`) |
| `dotnet build MediaStation.slnx` | 0 | 0 błędów, żadnego ostrzeżenia w zmienionych plikach (`2.11-review-build-1.log`) |
| `dotnet test --filter "Category!=Desktop"` | 0 | 7500/7500 (`2.11-review-test-5.log`) |
| `git diff --stat 0b120d32… -- Hosts/Browser Hosts/Moonlight ProcessAppHost.cs MediaStation.Core web` | 0 | puste wyjście |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.11` | 0 | `GATE PASS`, 2250 s wall, 2248 s kroków (`2.11-review-gate-2.log`) |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` (5.1) | 0 | `SELFTEST PASS (55 cases)` (`2.11-review-gate-selftest-51.log`) |
| `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` (7) | 0 | `SELFTEST PASS (55 cases)` (`2.11-review-gate-selftest-7.log`) |

Punkty żywe: `not-applicable`, `live checks off`.
