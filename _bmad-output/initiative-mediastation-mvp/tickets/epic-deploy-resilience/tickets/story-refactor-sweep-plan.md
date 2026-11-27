---
title: 'Refactor sweep'
type: 'refactor'
ticket: '19'
created: '2026-11-27'
status: 'built'
baseline_revision: 'f18daa605a8428a18907f993965ac3aaf54008bd'
route: 'full'
route_source: 'pinned'
risk: 'low'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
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

Dev 11.19, 2026-11-27 (auto), maszyna UM760 (MEDIASTATION, F7BSI, EliteMini Series). Baza `f18daa6`, kod w commicie `d1715bf`.

**Lista przeniesień z uzasadnieniem (usunięte kopie: 26 definicji, dodane do modułu: 9).**

| Co | Skąd (kopie) | Dokąd | Uzasadnienie |
|----|--------------|-------|--------------|
| `Get-FileState` | `check-moonlight-return.ps1`, `check-audio-tiles.ps1` (bez wywołań) | moduł | ciała identyczne; DW-353 |
| `Get-LastRule` | `check-moonlight-return.ps1`, `check-audio-tiles.ps1` | moduł | ciała identyczne |
| `Get-RunMark` | `check-audio-tiles.ps1` | `Get-Mark -App $app` (moduł, 11.21) | to samo wyrażenie; `$app` było zmienną skryptu, teraz parametr; 2 wywołania |
| `Test-PortListening` | `check-smoke.ps1` | `Test-TcpPortListening` (moduł) | ciała identyczne; 1 wywołanie |
| `Get-ShellHandle` | `check-browserhost-adopt.ps1` | `Get-ManagedShellHandle` (moduł) | ciała identyczne; 1 wywołanie |
| `New-Found` | `check-install`, `check-supervise`, `check-smoke`, `check-hotfix-driver`, `check-update` | moduł | jedna linia, identyczna (5 kopii) |
| `Get-EdgeExe`, `Get-CheckEdgeExe` | `check-hotfix-driver.ps1`, `check-supervise.ps1` | `Get-CheckEdgeExe` (moduł) | te same ciała, różne nazwy; 1 wywołanie w hotfix, 2 w supervise |
| `Get-FreePort` | `check-update.ps1`, `check-shell-long-title.ps1` | moduł | ciała identyczne |
| `Complete-Step` | `check-install`, `check-supervise`, `check-hotfix-driver`, `check-update` | moduł z `-Failures` (ostatni parametr) | wersje install i update to wersja supervise bez `-Status`; z pustym `-Status` wynik ten sam; 42 wywołania dostały `-Failures $failures` |
| `Read-CheckLog` | `check-supervise.ps1`, `check-hotfix-driver.ps1` | moduł z `-Folder` | ciała identyczne poza `$checkLogsDir`, który wchodzi parametrem (nie `Context.LogsDir`, bo ten ustawia się później); 7 wywołań |
| `Save-RunLog`, `Save-Slice` | `check-smoke.ps1`, `check-update.ps1` | `Save-RunLog -EvidenceDir` (moduł) | ciała identyczne poza nazwą; `$utf8` skryptu to to samo kodowanie co `$script:Utf8` modułu |
| `Start-TestTask` | `check-install.ps1`, `check-supervise.ps1` | moduł z `-TaskName` | ciała identyczne poza `$taskName`; 14 wywołań |
| `Normalize` / `Replace('/', '\\').TrimEnd('\\')` | `ApplyVersionTarget`, `SupervisorHandoff`, `SupervisorRun`, `VersionFolderStore` | `VersionFolder.NormalizeRoot` | wyrażenie to samo, 4 kopie |
| `"MediaStation"` | `VersionFolderStore` | `VersionFolder.ProcessName` | jedna stała |
| zapis `.tmp` + `File.Move(overwrite)` | `ApplyVersionMode`, `ApplyUpdateExecutor`, `RejectedVersionsFile` | `AtomicFile.WriteAllText` | `File.WriteAllText` bez kodowania pisze UTF-8 bez BOM, tak samo jak `UTF8Encoding(false)`, więc bajty są te same; `CreateDirectory` zostaje u wywołującego |
| `.partial-` / `.stale-` | `Updater` (2 nazwy, 1 regex) | stałe `PartialKind`, `StaleKind`, `LeftoverFolderName` | regex zbudowany z tych stałych ma ten sam tekst |
| opisy `ExitCode` | `ExitCode.cs` | angielskie `///` | diff tylko komentarze; wartości i kolejność bez zmian |

**Kopie, które zostają, i powód.**
- `check-smoke.ps1`: `Complete-Step` zmienione na `Complete-SmokeStep` (parametry `-Reason`, `-Status`, `$notApplicable`; inna funkcja, a `single-source` oznaczyłaby starą nazwę).
- `check-install.ps1`: `Save-RunSlices` (inny kształt niż `Save-RunLog`).
- `VersionFolderStore.Busy` (`path.Replace('/', '\\')` bez `TrimEnd`): inne wyrażenie, nie kopia. `CompositionRoot.cs:748` zostaje (nie zamienia `/`).
- `SupervisorRun.ReadRejected` i `Updater.ReadRejected`: różna polityka błędów. Wyrażenia regularne wersji w `install.ps1`, `package.ps1`, `release.yml` zostają; `install.ps1` dostał tylko komentarz z odnośnikiem do `VersionFolder.IsValidName`.
- Reszta z listy „Never”: `Stop-CouldNotRun`, `Problem`, `Get-RestoreProblems` (dwie różne funkcje o tej nazwie), `Assert-Case`/`Assert-One`/`Expect`/`Score`/`Drop`/`MutateLine`, `Get-Foreground`, `Read-CheckLogLines`, `Get-Transitions`, `Wait-State`, `Get-ForegroundPid`.
- `Get-ShellHandle` (9 kopii), `Get-Foreground` (12) i `Get-FileDigest` (1) w kontrolach spoza dziewięciu: DW-361.

**Wyjątki od planu.** (1) `Complete-Step` w module ma `-Failures` jako ostatni parametr, żeby kolejność pozycyjna starych parametrów została. (2) `AtomicFile.WriteAllText` nie tworzy katalogu: dwa miejsca tworzą go przed `try`, trzecie przed zapisem, więc kolejność kroków jest ta sama. (3) Opis `VersionFolder` mówi, że `-notmatch` w skryptach ignoruje wielkość liter (`release.yml` ma `-cnotmatch`), bo plan wymieniał „wielkość liter” jako różnicę.

**Przegląd `ExitCode`.** Wartości 0, 2, 3, 5–16 rosną bez powtórzeń i bez zmiany kolejności; 1 (ogólna awaria) i 4 (usunięty kod) zostają wolne celowo, co mówi `<remarks>`; `ExitCodeTests` przypina nazwy i wartości i przechodzi bez zmiany. Zmieniły się tylko komentarze `///`.

**Rejestr.** DW-353 `done` z `resolution`; nowe DW-354–DW-360 (7 odroczonych pozycji planów bez wpisu) i DW-361 (kopie poza listą). Sprawdzono, że DW-114 (zablokowana nawigacja) to inny przypadek niż DW-354 (nawigacja w tym samym dokumencie). Reszta wpisów z listy briefu zostaje otwarta albo poza zakresem, jak w Design Notes.

**Wyniki weryfikacji (UM760).**
- `dotnet test MediaStation.slnx`: HEAD i baza `f18daa6` po 5415 zielonych, 0 porażek, 1 pominięty (opt-in DW-301); lista testów ta sama; `git diff --stat f18daa6 HEAD -- tests/` pokazuje tylko `MediaStation.App.Tests.csproj` (+1 wiersz). Znanych wahań w tym przebiegu nie było.
- Lista `warn` produktu (skrypt z Verification, `git show <rev>:<plik>`): baza i HEAD identyczne, 92 nazwy (242 i 243 pliki `.cs`; nowy to `AtomicFile.cs`).
- `-SelfTest` dziewięciu kontroli (`install`, `supervise`, `audio-tiles`, `smoke`, `hotfix-driver`, `update`, `browserhost-adopt`, `moonlight-return`, `shell-long-title`) w 5.1 i pwsh 7, baza i HEAD: kod 0 i identyczne wiersze `PASS` (18 par plików identycznych).
- `check-checks-module.ps1` w 5.1 i pwsh 7: exit 0, z 10 nowymi przypadkami (`file-state`, `last-rule`, `new-found`, `check-edge-exe`, `free-port`, `complete-step`, `check-log-entries`, `check-log-no-folder`, `run-log-saved`, `start-test-task-missing`). Dowód czerwieni `single-source`: z dopisanym `function New-Found { }` w `check-smoke.ps1` exit 1 i `FAIL single-source: ... check-smoke.ps1:991 New-Found`; po cofnięciu skrót pliku ten sam.
- `git grep` definicji z AC: każda z dziewięciu nazw ma jedną definicję, w module; pięć starych nazw i `Get-ShellHandle` nie występują w dziewięciu plikach kontroli.
- `npm run contracts` i `npm test` w `web/`: 2069 testów zielonych; `git diff --stat f18daa6 HEAD -- web/ _bmad/` puste.
- Parser `ParseFile` w 5.1 i pwsh 7 na każdym zmienionym pliku `tools/`: 0 błędów.

## Plan Change Log

## Review Triage Log

### 2026-11-27 — Review pass
- verdicts: 23 findings — high 0, medium 0, low 12, false 7, maybe-false 4
- findings:
  - `[low]` `[patch]` Blind 1 and Edge 1: `Complete-Step` has `-Failures` optional, so a caller without it throws on `.Add` after the record is written — real for a future caller (all 60 current calls pass it); fixed: `[Parameter(Mandatory)][AllowEmptyCollection()]` (an empty list must stay allowed).
  - `[false]` `[reject]` Blind 2: `Complete-SmokeStep` is a near-copy — it has `-Reason`, `-Status` and `$notApplicable` handling that the module function does not; the plan decided to keep it under another name.
  - `[false]` `[reject]` Blind 3: no test of `AtomicFile` — `VersionFolderStoreTests` (overwrite, no `.tmp` left, no BOM, old text kept on failure) and `ApplyUpdateExecutorTests` cover it through its callers (Verification Gap read them); a new product test is excluded by the plan.
  - `[low]` `[reject]` Blind 4 and Edge 4: `<path>.tmp` stays after a failed move and the `.tmp` name is fixed — the three copies did the same; a cleanup is a behaviour change, and a stale `.tmp` is overwritten by the next write.
  - `[low]` `[reject]` Blind 5: no flush or `File.Replace` for a power cut — the same as the copies; behaviour change.
  - `[low]` `[reject]` Blind 6: `NormalizeRoot` edge cases (`C:\`, empty) — the expression is byte-identical to the four copies and `ApplyVersionTargetTests`, `SupervisorHandoffTests` and `VersionFolderStoreTests` pin the slash and trailing-separator cases; no new product test.
  - `[low]` `[reject]` Blind 7: `NormalizeRoot` and `ProcessName` placement in `VersionFolder` — cosmetic; the plan names `VersionFolder` as the home.
  - `[false]` `[reject]` Blind 8: name rule drift between `install.ps1` and `VersionFolder` — the differences are the plan's `Never` and are now written in both comments; `package.ps1` and `release.yml` keep their own regex and are named in the `VersionFolder` doc.
  - `[low]` `[reject]` Blind 9 and Verification Gap 1: no test ties `LeftoverFolderName` to the sweep regex — `Guid.ToString("N")` gives 32 lower-case hex characters, which the regex matches (read); the constants are shared now, so only the guid format could drift, and a new product test is excluded.
  - `[low]` `[patch]` Blind 10 and Edge 5: the `ExitCode` remark said the updater added codes 9 to 16 — the updater has no code; fixed: "the supervisor, the shell, `--smoke` and the version switch". The translation of the descriptions is the plan's task and AGENTS.md gives code comments in English.
  - `[low]` `[patch]` Blind 11: DW-361 listed only 4 files for 12 `Get-Foreground` copies — fixed: all 12 files named. The origin `Dev 11.19` stays; each entry names its source ticket in `source_spec`.
  - `[false]` `[reject]` Edge 2: a forced `-Status` with problems gives a `pass` record — the old `check-supervise.ps1` copy did the same and the module function is that copy.
  - `[false]` `[reject]` Edge 3: `Read-CheckLog -Folder ''` throws — the old copies threw on the same `Test-Path` with an empty `$checkLogsDir`, and the scripts set it before any call.
  - `[false]` `[reject]` Edge 6: DW-353 `status: done` instead of `closed` — the register uses `done <date>` for a fixed entry (all of its other fixed entries).
  - `[maybe-false]` `[reject]` Verification Gap 2: DW-354 is not verified or tested — a new open entry for a deferred item of 11.4, its severity is marked "unverified", and it changes behaviour.
  - `[false]` `[reject]` Intent 1: `staging` and the rejected list are not centralised in `install.ps1` — the plan found them already in one place in C# (`DataPaths`, `RejectedVersions`); `install.ps1` copies the literals as an oracle.
  - `[maybe-false]` `[reject]` Intent 2: 9 `Get-ShellHandle`, 12 `Get-Foreground` and 1 `Get-FileDigest` copies remain in other checks — recorded as DW-361 with the reason (checks that must not run live, a script-specific `Add-Type` type).
  - `[maybe-false]` `[patch]` Intent 3: no written result of the `ExitCode` review — values 0, 2, 3, 5–16 ascend with no repeat, 1 and 4 are free on purpose (the `<remarks>` say why); written into Implementation Notes.
  - `[maybe-false]` `[reject]` Intent 4: the call sites of the live drivers (`-Failures`, `-Folder`, `-TaskName`, `-EvidenceDir`) are not reached by `-SelfTest` — they are the E2E stage (`check-install`, `check-update`, `check-supervise`), as the plan's Verification says; each call was read in the diff and the old names are gone.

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

Status: built (Dev 11.19, 2026-11-27, ran on UM760: MEDIASTATION, F7BSI, EliteMini Series). Commits `d1715bf` (zmiana) i `5ce33a9` (poprawki przeglądu); baza `f18daa605a8428a18907f993965ac3aaf54008bd`.

**Zmiana.** `VersionFolder.NormalizeRoot` i `ProcessName` zastąpiły 4 kopie normalizacji katalogu instalacji i literał nazwy procesu; `AtomicFile.WriteAllText` zastąpił 3 zapisy `.tmp` + `Move`; `Updater` buduje nazwy `.partial-`/`.stale-` i regex sprzątania z dwóch stałych; opisy `ExitCode` po angielsku (wartości i kolejność bez zmian); dziewięć funkcji (`Get-FileState`, `Get-LastRule`, `New-Found`, `Get-CheckEdgeExe`, `Get-FreePort`, `Complete-Step`, `Read-CheckLog`, `Save-RunLog`, `Start-TestTask`) w `MediaStation.Checks.psm1` z 10 przypadkami w `check-checks-module.ps1`; kopie usunięte z 9 kontroli; rejestr: DW-353 `done`, nowe DW-354–DW-361.

**Pliki.** `src/MediaStation.Core/Supervise/VersionFolder.cs`, `ApplyVersionTarget.cs`, `SupervisorHandoff.cs`, `SupervisorRun.cs`, `src/MediaStation.Core/Cli/ExitCode.cs`, `src/MediaStation.App/Supervise/AtomicFile.cs` (nowy), `ApplyVersionMode.cs`, `ApplyUpdateExecutor.cs`, `VersionFolderStore.cs`, `src/MediaStation.App/Update/Updater.cs`, `tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj` (link nowego pliku), `tools/MediaStation.Checks.psm1`, `tools/check-checks-module.ps1`, `tools/check-{install,supervise,audio-tiles,smoke,hotfix-driver,update,browserhost-adopt,moonlight-return,shell-long-title}.ps1`, `tools/install.ps1` (komentarz), `_bmad-output/initiative-mediastation-mvp/deferred-work.md`.

**Przegląd (thorough, 4 soczewki).** 23 ustalenia: 0 high, 0 medium, 12 low, 7 false, 4 maybe-false. Poprawki (3, wszystkie low): `Complete-Step -Failures` obowiązkowy z pustą listą dozwoloną; zdanie w `<remarks>` `ExitCode` o źródle kodów 9–16; lista 12 plików `Get-Foreground` w DW-361; plus zapis wyniku przeglądu `ExitCode` w Implementation Notes. Odroczone: 0. Odrzucone (z powodem w Review Triage Log): kopia `Complete-SmokeStep` (inna funkcja, decyzja planu), brak nowych testów produktu dla `AtomicFile`, `NormalizeRoot` i nazw `Updater` (plan zakazuje nowych testów produktu; istniejące testy pokrywają), `.tmp` po nieudanym `Move` i brak flush (zachowanie kopii, zmiana zachowania), różnice reguł nazwy w skryptach (zostają celowo), `status: done` w rejestrze (konwencja rejestru), pozostałe kopie `Get-ShellHandle`/`Get-Foreground`/`Get-FileDigest` (DW-361), wywołania w żywych kontrolach (etap E2E).

**Zalecenie przeglądu następczego:** `followup_review_recommended: false` (0 poprawek high, 0 medium).

**Weryfikacja (UM760).** `dotnet test MediaStation.slnx` na HEAD `d1715bf` i bazie: po 5415 zielonych, 0 porażek, 1 pominięty (opt-in DW-301); po poprawkach przeglądu (zmiana: komentarze `///` i atrybut parametru PowerShell) `dotnet build` czysty i `ExitCodeTests` zielone. `git diff --stat f18daa6 HEAD -- tests/`: tylko `MediaStation.App.Tests.csproj`. Lista `warn` produktu: identyczna na bazie i HEAD (92 nazwy). `-SelfTest` dziewięciu kontroli w 5.1 i pwsh 7, baza vs HEAD: kod 0, identyczne wiersze (18 par). `check-checks-module.ps1` i `check-run-entries.ps1` w 5.1 i pwsh 7: exit 0 (także po poprawkach). `run-all-check-selftests.ps1` na ostatnim HEAD `5ce33a9`: 5.1 `SELFTESTS PASS: 24 checks x 2 editions, 430.0 s`, pwsh 7 `SELFTESTS PASS ... 408.8 s`, 0 nieudanych przebiegów. `npm run contracts` i `npm test` w `web/`: 2069 zielonych. `git diff --stat f18daa6 HEAD -- web/ _bmad/` puste. Dowód czerwieni `single-source` z dopisanym `function New-Found { }` w `check-smoke.ps1`: exit 1. Parser: 0 błędów w obu edycjach. Znanych wahań testów (DW-344, DW-348, `ForegroundTextSinkNotepadTests`, `OskWindowCornerHoverTests`) w przebiegach nie było.

**Ryzyka resztkowe.** Wywołania w żywych kontrolach `check-install`, `check-update`, `check-supervise` (nowe parametry `-Failures`, `-Folder`, `-TaskName`, `-EvidenceDir`) nie są objęte `-SelfTest`; pokrywa je etap E2E (`## Verification`, E2E). Kopie `Get-ShellHandle`, `Get-Foreground`, `Get-FileDigest` w innych kontrolach zostają (DW-361).
## E2E checks

Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series). HEAD `a4cc0af7e65c9208ba13f4bb4b3b4ca6ab4a01e2` (kod w `5ce33a9`), baza `f18daa6` (worktree `%TEMP%\ms-1119-baseline`). Czas: 2026-11-27, 15:32-16:03. Sesja E2E (fp-e2e, próba 1) była jedyną na maszynie; żaden proces spoza kontroli nie został zatrzymany; nic nie zainstalowano w `%LOCALAPPDATA%\Programs\MediaStation`.

Każda kontrola biegła na HEAD i na bazie, po kolei, przez `%TEMP%\ms-1119-e2e\run.ps1` (hash `%LOCALAPPDATA%\MediaStation\config` przez `Get-FolderHash` przed i po każdym przebiegu; zbiorczy zapis: `%TEMP%\ms-1119-e2e\summary.txt`, wyjścia: `<head|base>-check-*.txt`). Hash `config\` we wszystkich 10 przebiegach: `AD105C3C400168A24B3DBA634A2F0F8B352280087C06943C49DA235B7B7C7EF0` przed i po (bez zmiany).

| # | Co dowodzi | Polecenie | Wynik | Dowód |
|---|-----------|-----------|-------|-------|
| 1 | Zmiany C# (`VersionFolder.NormalizeRoot`, `AtomicFile`, `Updater`) i nowe wywołania `Complete-Step -Failures`, `Start-TestTask -TaskName` w `check-install` działają jak na bazie | `tools/check-install.ps1` (HEAD i baza) | pass: HEAD exit 0 `VERDICT PASS`, kroki 1-7 pass; baza exit 0 `VERDICT PASS`, te same kroki | `%LOCALAPPDATA%\MediaStation\logs\e2e1119-{head,base}-check-install` (`steps.jsonl`) |
| 2 | Lokalny serwer; `AtomicFile` (`apply-version.request.json`, lista odrzuconych), nazwy `.partial-`/`.stale-` w `Updater`, `Save-RunLog -EvidenceDir` w `check-update` | `tools/check-update.ps1` (HEAD i baza) | pass: HEAD exit 0 `VERDICT PASS`, kroki 1-3, A, B, C, R, S, D, Z pass; baza to samo | `...\e2e1119-{head,base}-check-update` |
| 3 | Supervisor, przełączenie wersji i wycofanie pod `--supervise`; `Read-CheckLog -Folder`, `Complete-Step`, `Start-TestTask` w `check-supervise` | `tools/check-supervise.ps1` (bez `-Netflix`), 2 przebiegi na HEAD i 2 na bazie | pass (równość z bazą): wszystkie 4 przebiegi exit 1 `VERDICT FAIL`. Krok 9 (run L) pada w każdym z 4 przebiegów, także na bazie; kroki 1-8, 10-13, 15, 16 przechodzą w przebiegach 1 (HEAD) i różnie w pozostałych po obu stronach (patrz niżej) | `...\e2e1119-{head,base,head2,base2}-check-supervise` |
| 4 | `Get-Mark -App $app`, `Get-LastRule`, usunięte `Get-FileState` w `check-audio-tiles` | `tools/check-audio-tiles.ps1 -NetflixStandIn -MoonlightStandIn -Cycles 2` (HEAD i baza) | pass: oba exit 2, `VERDICT not applicable: stand-ins requested; stand-in assertions passed` (9 przełączeń, `rule=ok`) | `...\e2e1119-{head,base}-check-audio-tiles`, `audio-tiles.jsonl` |
| 5 | Nazwy wpisów `warn` z logów aplikacji tych kontroli bez zmiany | `Select-String` poziomu `warn` w `*.jsonl` każdego folderu dowodów, posortowane z liczbą | pass: zbiór nazw taki sam na HEAD i bazie dla każdej kontroli: install `appIconMissing, instanceRejected`; update `appIconMissing, commandFailed, updateCheckFailed, updateChecksumMismatch`; audio-tiles `appIconMissing`; supervise `appIconMissing, appStateChanged, debugCrashScheduled, instanceRejected, superviseRollback, supervisorChildExited, webViewProcessFailed`, a `updateCheckFailed` tylko w przebiegu 2 po obu stronach (DW-351, HTTP 403 GitHub; wyłączone jawnie). Liczby wpisów różnią się tylko tam, gdzie liczba dzieci zależy od wyścigu kroku 9 (np. `appIconMissing` 27 vs 28) | te same foldery |
| 6 | Bez przebiegu na żywo (zgodnie z Verification): `check-moonlight-return` (DW-349), `check-smoke` (żywy Netflix), `check-hotfix-driver`, `check-browserhost-adopt`, `check-shell-long-title` | n/d | not-applicable: pokryte `-SelfTest` i przypadkami modułu z etapu dev | Implementation Notes |

**Krok 9 (run L) w `check-supervise` — nie regresja tej zmiany.** Oczekiwano: pass (jak w opisie kontroli). Zaobserwowano na HEAD i na bazie tak samo: `PROBLEM: the supervisor did not end within 60 s of the child closing`, `LastTaskResult , expected 0`, `supervisor: 7 supervisorChildExited entries for 7 children, expected 6`, `child N: 0 readySignaled entries, expected 1`. To znana niestabilna kontrola kroku 9 (DW-323; opis wyścigu `snapshotPublished` przed upadkiem powłoki w planach 11.5 i 11.9). Tu pada 4 razy na 4, po obu stronach, więc przyczyna leży w kontroli lub maszynie, nie w diffie (przypuszczenie). Pozostałe różnice między przebiegami to wahania po obu stronach: baza przebieg 1 padła jeszcze w krokach 10 i 13, baza przebieg 2 w krokach 8, 11, 13, 15; HEAD przebieg 2 w krokach 11 (`updateCheckFailed`, DW-351), 13, 15; HEAD przebieg 1 tylko w kroku 9. Dla nowych wywołań (`Complete-Step -Failures`, `Read-CheckLog -Folder`, `Start-TestTask -TaskName`) HEAD wykonał wszystkie kroki 1-16 bez błędu parametru i bez wyjątku.

E2E verdict: pass
