---
title: 'Refactor sweep'
type: 'refactor'
ticket: '19'
created: '2026-11-27'
status: 'ready-for-dev'
baseline_revision: 'f18daa605a8428a18907f993965ac3aaf54008bd'
route: 'full'
route_source: 'pinned'
risk: 'low'
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: ['oversized']
deferred: []
---

<intent-contract>

## Intent

**Problem:** Epika zostawiła kopie kodu: normalizację katalogu instalacji w czterech miejscach supervisora i Updatera, zapis atomowy w trzech, nazwy folderów `.partial-`/`.stale-` w trzech miejscach `Updater`, około 20 kopii funkcji w kontrolach `tools/check-*.ps1` (DW-353 i inne) oraz opisy `ExitCode`, które nie mówią już prawdy (np. „przyszłe `--supervise`”).

**Approach:** Przenieść każdą kopię do jednego miejsca (`VersionFolder` w Core, mały helper w App, `tools/MediaStation.Checks.psm1`), poprawić opisy `ExitCode` i komentarz reguły wersji w `install.ps1`, zamknąć DW-353 i zapisać w rejestrze odroczone pozycje planów, które nie mają jeszcze wpisu. Bez zmiany zachowania produktu, kontroli ani testów.

## Boundaries & Constraints

**Always:**
- Maszyna: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), ustalona poleceniem z AGENTS.md 2026-11-27.
- Każde przeniesienie zachowuje zachowanie co do bajtu: ten sam wynik, te same wiersze wyjścia, te same parametry pozycyjne. Gdy dwie kopie różnią się choć jednym szczegółem (kodowanie, `TrimEnd`, kształt wyniku, zmienna skryptu), kopia zostaje i jej powód idzie do Implementation Notes.
- Funkcja modułu nie czyta zmiennej wywołującego (nagłówek `MediaStation.Checks.psm1`): stan wchodzi parametrem.
- Przed dodaniem nazwy do `$moved` sprawdzić `git grep -nE "^\s*function\s+<Nazwa>\b" -- tools`: każda definicja poza modułem jest identyczna i zastąpiona albo przeniesienie odpada.
- Każda przeniesiona funkcja: wpis w `$moved` (`tools/check-checks-module.ps1:105`), w `Export-ModuleMember` (`MediaStation.Checks.psm1:1511`), punkt `.DESCRIPTION`, przypadek w bloku pomocników modułu (od l. 638, wzór sekcji 11.21 l. 888–950) i komentarz `Moved from ... (ticket 11.19)`.
- `deferred-work.md` ma CRLF: commit przez `git -c core.autocrlf=false`, diff pokazuje tylko nowe wiersze. Wolne numery od DW-354. Commit po ścieżkach, nigdy `git add -A`, bez push.

**Never:**
- Żadna zmiana wartości ani nazw `ExitCode`, reguł `ShouldRestart`, wyrażeń regularnych wersji w `install.ps1`, `package.ps1`, `release.yml` (`\d`, `$`, `-notmatch` zostają), porównań wersji (`Ordinal` vs `OrdinalIgnoreCase`), czytników listy odrzuconych (`SupervisorRun.ReadRejected` i `Updater.ReadRejected` mają różną politykę błędów), `CompositionRoot.cs:748` (nie zamienia `/`).
- Żaden nowy ani zmieniony test produktu (`tests/`); nowe przypadki tylko w `tools/check-checks-module.ps1`.
- Bez modułu dla `install.ps1` i `package.ps1`: działają same z checkoutu, nie ma ich w zipie.
- Bez przenoszenia: `Stop-CouldNotRun` (reguła `module-has-no-exit`, reguły blokady), `Problem` (sondy reguł l. 180, 191), `Get-RestoreProblems` (ta sama nazwa, inna funkcja w `check-netflix-pause.ps1:303`), `Assert-Case`/`Assert-One`/`Expect`/`Score`/`Drop`/`MutateLine` (zagnieżdżone, czytają `$script:`), `Get-Foreground` (potrzebny nowy typ `Add-Type`, strażnik `-as [type]` l. 39–45), `Read-CheckLogLines` i `Save-RunSlices` (inny kształt), `Get-Transitions`/`Wait-State`/`Get-ForegroundPid` (różne).
- Wpisy rejestru, które zmieniają zachowanie, zostają otwarte (Design Notes); bez ich naprawy.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Ścieżka z `/` i końcowym `\` | `C:/x/MediaStation\` w `ApplyVersionTarget`, `SupervisorHandoff`, `SupervisorRun`, `VersionFolderStore` | ten sam wynik `C:\x\MediaStation` co przed zmianą | istniejące testy tych klas bez zmian |
| Plik żądania `apply-version.request.json` | zapis przez helper | najpierw `<plik>.tmp`, potem `Move` z nadpisaniem; watcher widzi tylko nazwę końcową | gdy kopia ma inne kodowanie lub krok, zostaje |
| `Get-Mark -App $app` w `check-audio-tiles.ps1` | wywołania l. 831 i 880 | ten sam znacznik co `Get-RunMark` | `-SelfTest` bez zmian wierszy `PASS` |
| Nazwa przeniesiona zdefiniowana jeszcze gdzieś w `tools/` | np. `Get-FreePort` w `check-shell-long-title.ps1:115` | kopia zastąpiona (identyczna) albo nazwa nie trafia do `$moved` | reguła `single-source` czerwona przy pominięciu |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Supervise/VersionFolder.cs` -- reguła nazwy wersji (`IsValidName`, `\z`, `[0-9]`), `ExeName`; doc „same rule as tools/install.ps1” jest nieprawdziwy (różnice `\d`, `$`, wielkość liter). Dom dla `NormalizeRoot` i `ProcessName`. Core: bez `System.IO.Path` (AD-3).
- `src/MediaStation.Core/Supervise/ApplyVersionTarget.cs:78`, `SupervisorHandoff.cs:65`, `SupervisorRun.cs:358`, `src/MediaStation.App/Supervise/VersionFolderStore.cs:107` -- cztery kopie `Replace('/', '\\').TrimEnd('\\')`.
- `src/MediaStation.App/Supervise/VersionFolderStore.cs:111` -- literał nazwy procesu `"MediaStation"`.
- `src/MediaStation.App/Supervise/ApplyVersionMode.cs:74-76`, `ApplyUpdateExecutor.cs:83-85`, `VersionFolderStore.cs:139-141` (`RejectedVersionsFile`, UTF-8 bez BOM) -- trzy kopie zapisu `.tmp` + `File.Move(overwrite)`. `ApplyVersionRequestWatcher.cs:58` zależy od przyrostka `.tmp`.
- `src/MediaStation.App/Update/Updater.cs:369,456,498` -- nazwy `.<v>.partial-<guid>`, `.<v>.stale-<guid>` i regex sprzątania.
- `tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj:79-99` -- pliki App linkowane po jednym (`<Compile Include … Link>`): nowy plik App trzeba tu dopisać.
- Już jedno miejsce, bez zmian: `DataPaths.Staging`, `DataPaths.RejectedVersions`, `RejectedVersions.FileName`, `HandoffRequest.FileName`, `ApplyVersionRequest.FileName`, `InstallFileReader.FileName`, `DataRootResolution`.
- `src/MediaStation.Core/Cli/ExitCode.cs` -- wartości 0, 2, 3, 5–16 rosnąco, bez powtórzeń (`ExitCodeTests` przypina nazwy i wartości). Opis typu mówi „przyszłego `--supervise`”, `<remarks>` wymienia tylko 11.8, `ShellStartFailed` mówi „po komunikacie błędu” (pod `--supervise` nie ma okna, `ShellStartFailure.cs`), opisy 2–8 po polsku.
- `src/MediaStation.Core/Supervise/SupervisorBackoff.cs:19-27` -- opis `ShouldRestart` zgodny z kodami; bez zmian.
- `tools/install.ps1:73` -- regex paczki; tylko komentarz.
- `tools/MediaStation.Checks.psm1` -- już ma `Test-TcpPortListening` (l. 1084), `Get-ManagedShellHandle` (l. 735), `Get-Mark` (l. 1497); `Export-ModuleMember` l. 1511; `$script:Utf8` bez BOM.
- `tools/check-checks-module.ps1` -- `$moved` l. 105, `single-source` 131–169, `import` 589–593 (eksporty = `Set-CheckContext` + `$moved`, `-ceq`), przypadki od 638.
- Kopie do przeniesienia (plik:linia):
  - `Get-FileState`: `check-audio-tiles.ps1:139` (nie wywoływana, usunąć), `check-moonlight-return.ps1:292` (DW-353).
  - `Get-RunMark`: `check-audio-tiles.ps1:800` → `Get-Mark -App $app` w l. 831, 880 (DW-353).
  - `Get-LastRule`: `check-audio-tiles.ps1:133`, `check-moonlight-return.ps1:100`.
  - `Test-PortListening`: `check-smoke.ps1:310` → `Test-TcpPortListening`.
  - `Get-ShellHandle`: `check-browserhost-adopt.ps1:260` → `Get-ManagedShellHandle`.
  - `New-Found`: `check-install.ps1:337`, `check-supervise.ps1:1547`, `check-smoke.ps1:172`, `check-hotfix-driver.ps1:327`, `check-update.ps1:725`.
  - `Get-EdgeExe` (`check-hotfix-driver.ps1:371`) i `Get-CheckEdgeExe` (`check-supervise.ps1:420`) → jedna `Get-CheckEdgeExe`.
  - `Get-FreePort`: `check-update.ps1:727`, `check-shell-long-title.ps1:115`.
  - `Complete-Step`: `check-hotfix-driver.ps1:319`, `check-supervise.ps1:1539` (z `-Status`), `check-install.ps1:329`, `check-update.ps1:717` → `-Failures`; `check-smoke.ps1:174` jest inna (`-Reason`, `$notApplicable`): zostaje w skrypcie pod nazwą `Complete-SmokeStep` (definicja i wszystkie wywołania), bo inaczej `single-source` ją oznaczy.
  - `Read-CheckLog`: `check-hotfix-driver.ps1:329`, `check-supervise.ps1:1549` → `-Folder` (nie `Context.LogsDir`: ustawiany później).
  - `Save-RunLog` (`check-smoke.ps1:186`) i `Save-Slice` (`check-update.ps1:933`) → jedna `Save-RunLog -EvidenceDir`.
  - `Start-TestTask`: `check-install.ps1:356`, `check-supervise.ps1:1592` → `-TaskName`.
- Bez kopii do przeniesienia: `check-release-package.ps1`, `check-native-tracer.ps1`, `run-all-check-selftests.ps1` (l. 105 kopiuje `Set-ChecksPSModulePath` celowo: nie importuje modułu), `run-check-selftests.ps1` (bez importu z założenia).

## Tasks & Acceptance

**Execution:**
- [ ] `src/MediaStation.Core/Supervise/VersionFolder.cs` -- dodać `NormalizeRoot(string)` (dokładnie `Replace('/', '\\').TrimEnd('\\')`) i `ProcessName = "MediaStation"`; doc reguły: zamiast „same rule” wymienić znane różnice z `install.ps1`, `package.ps1`, `release.yml` (zostają celowo) -- jedno miejsce reguły i normalizacji.
- [ ] `src/MediaStation.Core/Supervise/ApplyVersionTarget.cs`, `SupervisorHandoff.cs`, `SupervisorRun.cs`, `src/MediaStation.App/Supervise/VersionFolderStore.cs` -- zastąpić kopie przez `VersionFolder.NormalizeRoot`, `VersionFolderStore:111` przez `VersionFolder.ProcessName` -- usunięcie kopii.
- [ ] `src/MediaStation.App/Supervise/AtomicFile.cs` (nowy) i trzy miejsca zapisu -- `WriteAllText(path, text)` z `.tmp` + `Move(overwrite)`, tylko dla kopii o tym samym kodowaniu i krokach; dopisać plik do `MediaStation.App.Tests.csproj` -- usunięcie kopii.
- [ ] `src/MediaStation.App/Update/Updater.cs` -- nazwy `.partial-`/`.stale-` jako prywatne stałe użyte w trzech miejscach; regex zbudowany z nich daje ten sam tekst -- jedna definicja.
- [ ] `src/MediaStation.Core/Cli/ExitCode.cs` -- tylko opisy, po angielsku: typ (słownik `MediaStation.exe` dla autora, smoke, `--supervise`, `--apply-version`; kody epiki 9–16), `<remarks>` (1 ogólna awaria, 4 wycofane), `ShellStartFailed` (bez okna pod `--supervise`); kolejność i wartości bez zmian -- przegląd `ExitCode`.
- [ ] `tools/install.ps1` -- komentarz przy l. 73: źródło reguły to `VersionFolder.IsValidName`, różnice zostają celowo -- odnośnik do jednego miejsca.
- [ ] `tools/MediaStation.Checks.psm1` -- dodać `Get-FileState`, `Get-LastRule`, `New-Found`, `Get-CheckEdgeExe`, `Get-FreePort`, `Complete-Step -Failures`, `Read-CheckLog -Folder`, `Save-RunLog -EvidenceDir`, `Start-TestTask -TaskName`; eksporty -- jedna kopia.
- [ ] `tools/check-install.ps1`, `check-supervise.ps1`, `check-audio-tiles.ps1`, `check-smoke.ps1`, `check-hotfix-driver.ps1`, `check-update.ps1`, `check-browserhost-adopt.ps1`, `check-moonlight-return.ps1`, `check-shell-long-title.ps1` -- usunąć kopie, wywołania z nowymi parametrami, `Get-RunMark` → `Get-Mark -App $app`, `Save-Slice` → `Save-RunLog -EvidenceDir`, `Get-EdgeExe` → `Get-CheckEdgeExe`, lokalna `Complete-Step` w `check-smoke.ps1` → `Complete-SmokeStep` -- jedna kopia.
- [ ] `tools/check-checks-module.ps1` -- nazwy w `$moved`, punkty `.DESCRIPTION`, po jednym przypadku na funkcję (zielony i brzegowy) -- reguły modułu.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-353 `status: closed` z `resolution` (11.19); nowe wpisy DW-354–DW-360 dla odroczonych pozycji planów bez wpisu (Design Notes, lista B) i DW-361 dla kopii poza listą (`Get-ShellHandle` ×8, `Get-Foreground` ×9, `Get-FileDigest`); `owner: epic-deploy-resilience`, `status: open`; CRLF -- rejestr.
- [ ] ten plan -- lista przeniesień z uzasadnieniem i liczbą usuniętych kopii w Implementation Notes.

**Acceptance Criteria:**
- Given baza `f18daa6` i HEAD, when `dotnet test MediaStation.slnx` biegnie na obu, then liczba testów i wynik każdego projektu są te same, a `git diff --stat f18daa6 -- tests/` pokazuje tylko `MediaStation.App.Tests.csproj` (link nowego pliku).
- Given polecenie listy `warn` z Verification, when biegnie na bazie i na HEAD, then oba wyniki są identyczne.
- Given każda zmieniona kontrola, when `-SelfTest` biegnie w 5.1 i pwsh 7 na bazie i na HEAD, then kod wyjścia i wiersze `PASS` są te same.
- Given HEAD, when biegnie `git grep -nE "^\s*function\s+(Get-FileState|Get-LastRule|New-Found|Get-CheckEdgeExe|Get-FreePort|Complete-Step|Read-CheckLog|Save-RunLog|Start-TestTask|Get-RunMark|Test-PortListening|Get-ShellHandle|Get-EdgeExe|Save-Slice)\b" -- tools`, then każda z dziewięciu pierwszych nazw ma jedną definicję, w module, a pięciu ostatnich nie ma w żadnym z dziewięciu plików kontroli z Execution (kopie bazy: lista w Code Map).
- Given dopisana `function New-Found { }` w `check-smoke.ps1`, when biegnie `check-checks-module.ps1`, then reguła `single-source` jest czerwona; po cofnięciu exit 0 i diff dopisku pusty.
- Given HEAD, when biegnie `ExitCodeTests`, then przechodzi bez zmiany pliku testu, a `git diff f18daa6 -- src/MediaStation.Core/Cli/ExitCode.cs` zmienia tylko komentarze `///`.
- Given `deferred-work.md` po commicie, when biegnie `git -c core.autocrlf=false diff f18daa6 -- <plik>`, then są tylko wiersze tego wpisu, z CRLF.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

**Decyzje (2026-11-27 (auto), Plan 11.19).** Reguła: tylko sprzątanie, bez zmiany zachowania. Wpisy rejestru z listy briefu:
- DW-321: zmiana dziennika wyciszeń (defekt) — otwarte.
- DW-325, DW-326, DW-327, DW-328: `owner: architecture` (AD-2, AD-17) — poza zakresem.
- DW-330: nowy Event `UpdateWithdrawn`, zmiana kontraktu — otwarte.
- DW-331, DW-332: `owner: architecture`, nowe pole snapshotu — poza zakresem.
- DW-333: nowy sygnał watchdoga (AD-8) — otwarte.
- DW-334, DW-335: dokumenty AD-9 i DESIGN, `owner` Winston i Sally — poza zakresem.
- DW-336, DW-338: zmiana zachowania OSK — otwarte.
- DW-337, DW-340, DW-343: nowe kroki kontroli z żywym przebiegiem — otwarte.
- DW-341, DW-342, DW-345, DW-346: nowe reguły lub przypadki kontroli — otwarte.
- DW-344, DW-348: poprawka niestabilnego testu zmienia test — otwarte.
- DW-347: zmiana kontroli scalenia — otwarte.
- DW-349, DW-350, DW-351: zmiana zachowania kontroli (izolacja, tożsamość okna, lista `warn`) — otwarte.
- DW-352: podział czeka na DW-349 (warunek wpisu) — otwarte.
- DW-353: przeniesienie kopii bez zmiany zachowania — w zakresie, zamknąć.
- DW-322, DW-323 (otwarte, spoza listy briefu): zmiana zachowania kontroli — otwarte. DW-339: `epic-netflix-player`, poza zakresem.

**Odroczone pozycje planów 1–18, 20, 21.** Wszystkie 13 zmieniają zachowanie. A) z wpisem: 11.3 → DW-321, 11.11 `--apply-version` → DW-327, 11.12 → DW-328, 11.13 → DW-329, 11.14 → DW-332. 11.8 (`check-smoke.ps1 -SelfTest` poza kontrolą scalenia): rozwiązane przez `run-all-check-selftests.ps1` z 11.18, bez wpisu. B) bez wpisu, nowe DW-354–DW-360: 11.4 nawigacja w tym samym dokumencie czyści `ready` (`ShellBridge.OnNavigationStarting`); 11.9 krok 7 `check-hotfix-driver.ps1` (skrypt init na stronie `chrome-error`); 11.11 `StartSupervisor` bez `CREATE_BREAKAWAY_FROM_JOB`; 11.11 nowy supervisor pada od razu, zadanie zostaje przepięte (`TryHandoff`); 11.11 `RegisterTaskDefinition` z `TASK_LOGON_INTERACTIVE_TOKEN` i COM bez zwolnienia; 11.16 DPI `rcMonitor` drugiego monitora (`Win32MonitorLookup`); 11.17 próbki `elementFromPoint` same mogą dać hover (`Measure-AfterCloseSamples`). Przed dopisaniem sprawdzić rejestr po lokalizacji, żeby nie dublować.

**Wspólne miejsce.** `staging` i lista odrzuconych mają już jedno miejsce w C# (`DataPaths`, `RejectedVersions`); kontrole kopiują literały celowo jako wyrocznie testów i zostają.

## Verification

**Commands:**
- `dotnet test MediaStation.slnx` na HEAD i na bazie (`git worktree add --detach "$env:TEMP\ms-1119-baseline" f18daa605a8428a18907f993965ac3aaf54008bd`, `dotnet restore MediaStation.slnx` w nim) -- 0 porażek, te same liczby; znane wahania (DW-344, DW-348, `ForegroundTextSinkNotepadTests`, `OskWindowCornerHoverTests`) zapisać z nazwą i powtórką.
- Lista `warn` produktu: dla rewizji `f18daa6` i HEAD skrypt PowerShell czyta każdy `src/**/*.cs` przez `git show <rev>:<path>`, wyciąga regexem `(?s)\.Warn\(\s*[^,()]+,\s*([^,()]+?)\s*[,)]` drugi argument (literał albo wyrażenie) oraz wiersze z `LogLevel.Warn`, sortuje z liczbą -- oba wyniki identyczne (zapisać liczbę nazw).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-<x>.ps1 -SelfTest` i `pwsh -NoProfile -File tools/check-<x>.ps1 -SelfTest` dla `install`, `supervise`, `audio-tiles`, `smoke`, `hotfix-driver`, `update`, `browserhost-adopt`, `moonlight-return`, `shell-long-title` na bazie i HEAD -- ten sam kod i te same wiersze `PASS`.
- Kontrole scalenia (`workflow.merge_checks`): `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1`, to samo z `tools/check-run-entries.ps1`, `pwsh -NoProfile -File tools/check-checks-module.ps1`, `pwsh -NoProfile -File tools/check-run-entries.ps1` -- każde exit 0; `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-all-check-selftests.ps1` i `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` -- każde exit 0, `SELFTESTS PASS` (ok. 7 min). Gałąź nie zmienia `web/`, więc kontrola scalenia `npm` nie dotyczy.
- `npm run contracts`, potem `npm test` w `web/` na HEAD (wymóg `verify`) -- exit 0, ta sama liczba testów co w ostatnim zielonym przebiegu bazy (`f18daa6`).
- Dowód czerwieni `single-source` z AC; parser `ParseFile` pod 5.1 i 7 na każdym zmienionym pliku `tools/` -- 0 błędów.
- `git diff --stat f18daa6 -- web/ _bmad/` -- puste.

**E2E (fp-e2e stage):**
- Baza (worktree `%TEMP%\ms-1119-baseline` po `dotnet restore`) i HEAD: `check-install.ps1`, `check-update.ps1` (lokalny serwer), `check-supervise.ps1` (bez `-Netflix`) i `check-audio-tiles.ps1 -NetflixStandIn -MoonlightStandIn -Cycles 2`. Dla każdej pary: ten sam kod wyjścia i rodzaj `VERDICT`; posortowana lista nazw wpisów `warn` z logu aplikacji danej kontroli (folder dowodów) ta sama na bazie i HEAD. Hash `%LOCALAPPDATA%\MediaStation\config` (`Get-FolderHash`) przed i po każdym przebiegu ten sam.
- Znana czerwień: `check-supervise.ps1` z `updateCheckFailed` (HTTP 403 GitHub, DW-351) jest wyłączona jawnie, gdy wystąpi; inne problemy nadal sądzone.
- Bez przebiegu na żywo: `check-moonlight-return.ps1` (DW-349), `check-smoke.ps1` (żywy Netflix), `check-hotfix-driver.ps1`, `check-browserhost-adopt.ps1`, `check-shell-long-title.ps1` -- pokryte `-SelfTest` i przypadkami modułu; zmiana C# pokryta `check-install`, `check-update`, `check-supervise`.
- Dowód `verify`: lista przeniesień z uzasadnieniem (`git grep` definicji na bazie i HEAD z liczbą usuniętych kopii) i obie listy `warn` (statyczna i z przebiegów).
- Do zbiorczego odbioru na UM760: nic nowego.

## Auto Run Result

Status: ready-for-dev (Plan 11.19, 2026-11-27, ran on UM760: MEDIASTATION, F7BSI, EliteMini Series). Przebieg zatrzymany po planowaniu na polecenie briefu (`Halt after planning.`). Baza `f18daa605a8428a18907f993965ac3aaf54008bd`, drzewo czyste na starcie. Zakres: z 28 wpisów rejestru z listy briefu w zakresie jest tylko DW-353; 13 odroczonych pozycji planów zmienia zachowanie (7 bez wpisu dostaje DW-354–DW-360). Ostrzeżenie `oversized`: plan ma ok. 2000 słów z powodu listy decyzji i mapy kopii.
