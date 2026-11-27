---
title: 'tools/package.ps1 przywraca projekt testów przed dotnet publish, żeby kontrole pakujące nie padały w checkoucie bez świeżego restore (RM1 z retro)'
type: 'bugfix'
ticket: 22
created: '2026-11-27'
status: 'built'
baseline_revision: 'cad7a7e94f8413480bdcb6d5e462610cae7891d8'
route: 'full'
route_source: 'pinned'
risk: 'low'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad/custom/languages.toml'
warnings: ['oversized']
deferred: []
---

<intent-contract>

## Intent

**Problem:** Target `BuildWeb` w `src/MediaStation.App/MediaStation.App.csproj:86` buduje `MediaStation.Core.Tests` zadaniem MSBuild w przebiegu publish, a `dotnet publish src/MediaStation.App` przywraca tylko App i Core. W checkoucie bez świeżego restore testów `tools/package.ps1` pada (CS0246 `YamlDotNet` przy starym `project.assets.json`, NETSDK1004 bez niego), więc `check-install`, `check-update`, `check-supervise`, `check-hotfix-driver`, `check-audio-tiles` i `check-release-package` (bez `-Zip`) dają fałszywy FAIL (retro L-F, RM1).

**Approach:** `tools/package.ps1` uruchamia `dotnet restore` projektu `tests\MediaStation.Core.Tests\MediaStation.Core.Tests.csproj` przed `dotnet publish` i kończy się kodem 1, gdy restore padnie. Test w `ReleaseWorkflowTests` pilnuje, że każdy projekt z zadania `MSBuild` w `BuildWeb` jest przywracany w `package.ps1` przed publish. Jedno zdanie w `docs/release.md`.

## Boundaries & Constraints

**Always:**
- Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series), ustalona komendą z AGENTS.md 2026-11-27 w sesji Plan 11.22. Dev i E2E ustalają maszynę sami i zapisują ją w swoich wpisach.
- Decyzja 2026-11-27 (auto), Plan 11.22: mechanizm to osobny `dotnet restore` projektu testów w `package.ps1`, nie `Restore` w zadaniu `MSBuild` targetu `BuildWeb`. Powody: NuGet nie wspiera `Restore` i `Build` w jednej ewaluacji projektu (importy `obj\*.nuget.g.props` są czytane przy ewaluacji, przed restore); restore w targecie biegłby też przy buildzie solucji i ścigałby się o `obj/` projektu testów (komentarz nad `BuildWeb`, „nigdy osobny proces budujący”); zakres wpisu to `package.ps1`.
- Zawartość paczki i wynik `release.yml` bez zmiany: `release.yml` biegnie `dotnet test` przed pakowaniem, więc tam restore jest no-op. `.github/workflows/release.yml` i `MediaStation.App.csproj` bez zmian.
- `package.ps1` zachowuje kontrakt wywołujących: ostatnia linia wyjścia to pełna ścieżka zipu; kody 0 i 1 jak dziś; Windows PowerShell 5.1 i pwsh 7.
- Teksty w `docs/`, komentarze i wyjście skryptu po angielsku; plan po polsku. `deferred-work.md` ma końce linii CRLF: zachowaj je.
- P1 z retro: dev, zanim ustawi `built`, uruchamia na żywo `tools/check-install.ps1` po usunięciu `obj/` projektu testów w tym worktree i zapisuje wynik w planie. Werdyktem zostaje E2E.
- P2 z retro: krok weryfikacji, który nie sprawdził żadnego obiektu (zero plików, zero testów, zero wpisów, filtr bez trafienia), ma werdykt `could-not-run`, nie `pass`; wpis podaje liczbę sprawdzonych obiektów.
- `hitl = false`.

**Never:**
- Instalacja do `%LOCALAPPDATA%\Programs\MediaStation`, zapis `config\` użytkownika i profili, prawdziwe zadania harmonogramu, zatrzymywanie cudzych procesów `MediaStation.exe`.
- Push, tagi, `gh release`.
- Zmiana kontroli `tools/check-*.ps1`: `check-smoke.ps1 -Publish` i `check-browserhost-e2e.ps1 -Publish` wołają `dotnet publish` same i mają tę samą lukę (dają could-not-run, nie FAIL); to idzie do DW-362, nie do tego wpisu.
- Restore całej solucji (`MediaStation.slnx`) albo projektu `MediaStation.App.Tests`: publish buduje tylko `MediaStation.Core.Tests`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Świeży worktree | brak `tests/MediaStation.Core.Tests/obj/` | `package.ps1` exit 0, zip i `.sha256`, ostatnia linia = ścieżka zipu | — |
| Brak assets | `obj/project.assets.json` usunięty | exit 0 jak wyżej, `project.assets.json` znowu jest | — |
| Stary assets | assets sprzed 11.10 (bez `YamlDotNet`) | restore odświeża assets, exit 0 | — |
| Testy przywrócone | po `dotnet test` (jak w `release.yml`) | restore no-op, ta sama lista plików publish | — |
| Restore pada | np. brak sieci i pakietu w cache | exit 1, stderr `package.ps1: dotnet restore of tests\MediaStation.Core.Tests failed (exit <n>)`, brak publish i zipu | `Stop-Package` przed publish |

</intent-contract>

## Code Map

- `tools/package.ps1:55-57` -- tu wstaw restore, przed `& dotnet publish`: `& dotnet restore (Join-Path $repoRoot 'tests\MediaStation.Core.Tests\MediaStation.Core.Tests.csproj')`, potem `if ($LASTEXITCODE -ne 0) { Stop-Package ... }`. Bez `-r`: zadanie `MSBuild` usuwa `RuntimeIdentifier`, więc testy budują się bez RID. Komentarz po angielsku: dlaczego (publish buduje ten projekt przez `BuildWeb` i przywraca tylko App i Core). Zaktualizuj `.DESCRIPTION` (restore przed publish; exit 1 też przy błędzie restore). Reszta skryptu bez zmian.
- `src/MediaStation.App/MediaStation.App.csproj:69,85-86` -- tylko odczyt: `MediaStationCoreTestsProject` = `$(MediaStationRepoRoot)tests\MediaStation.Core.Tests\MediaStation.Core.Tests.csproj`, zadanie `<MSBuild Projects="$(MediaStationCoreTestsProject)" ...>` w targecie `BuildWeb`. Nie zmieniaj.
- `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs:172-193` -- wzór strażnika źródła `package.ps1` (`File.ReadAllText`, `IndexOf`, `FindRepoRoot()`). Nowy test obok.
- `docs/release.md:47-59` -- sekcja „Build the package on a PC”; tu jedno zdanie.
- `.github/workflows/release.yml:49-50,64-67` -- tylko odczyt: `dotnet test` Core przed krokiem `Package`.
- `tools/check-install.ps1:377-385` -- krok 1 woła `package.ps1` przez `Invoke-ToolScript`, wyjście idzie do `package-output.txt` w folderze dowodów. Nie zmieniaj.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:3773` -- wzór wpisu (DW-361); DW-362 dopisz na końcu pliku, CRLF.

## Tasks & Acceptance

**Execution:**
- [ ] `tools/package.ps1` -- restore projektu testów przed publish i `Stop-Package` przy błędzie, `.DESCRIPTION` -- poprawka RM1.
- [ ] `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs` -- nowy `[Fact]`: z `MediaStation.App.csproj` (XML) weź każdy element `MSBuild` targetu `BuildWeb` i rozwiń jego `Projects` przez właściwość z `PropertyGroup` do ścieżki względnej repo; co najmniej jeden taki projekt (zero = porażka testu, P2); dla każdego `package.ps1` zawiera `dotnet restore` z tą ścieżką (separator `\`), przed `& dotnet publish`, a między nimi jest sprawdzenie `$LASTEXITCODE` ze `Stop-Package` -- strażnik wiersza „Restore pada” i dryfu, gdy `BuildWeb` zacznie budować inny projekt.
- [ ] `docs/release.md` -- w „Build the package on a PC” jedno zdanie: `package.ps1` przywraca `tests/MediaStation.Core.Tests` przed publish, bo publish buduje ten projekt (eksport schematów w `BuildWeb`), a sam przywraca tylko App i Core; ręczny `dotnet restore` nie jest potrzebny.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-362 w formacie DW-361: `check-smoke.ps1 -Publish` (l. 801-805) i `check-browserhost-e2e.ps1 -Publish` (l. 635-639) wołają `dotnet publish` bez restore testów; w checkoucie bez restore dają could-not-run. Do zrobienia: restore przed publish albo wywołanie `package.ps1`; bieg na żywo `check-browserhost-*` dopiero po DW-322. `origin: Dev 11.22`, `severity: low`, `owner: epic-deploy-resilience`, `status: open`.

**Acceptance Criteria:**
- Given ten worktree przed zmianą (brak `tests/MediaStation.Core.Tests/obj/`), when dev uruchamia `tools/package.ps1` z `baseline_revision`, then exit 1, a wyjście ma NETSDK1004 albo CS0246 (odtworzenie błędu). Gdy `obj/` już jest, krok ma werdykt `could-not-run` z powodem.
- Given zmiana wdrożona i `tests/MediaStation.Core.Tests/obj/project.assets.json` usunięty, when biegnie `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-install.ps1`, then `VERDICT PASS`, exit 0, krok `1 package` pass, bez ręcznego `dotnet restore`.
- Given folder publish z nowego `package.ps1` i folder z samego `dotnet publish` (to samo polecenie publish co w `package.ps1`, ta sama wersja, inny `-o`; dokładne polecenie w Verification), when porównuję listy `<ścieżka względna> <długość>` wszystkich plików, then `Compare-Object` jest puste, a liczba plików > 0.
- Given nowy test, when w `package.ps1` restore stoi po `dotnet publish` (mutacja na chwilę, potem cofnięta), then nowy test pada; po cofnięciu przechodzi.

## Implementation Notes

Dev 11.22, 2026-11-27, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series).

**Zmienione pliki:**
- `tools/package.ps1`: przed `& dotnet publish` jest `$coreTestsProject = Join-Path $repoRoot 'tests\MediaStation.Core.Tests\MediaStation.Core.Tests.csproj'`, `& dotnet restore $coreTestsProject` i `if ($LASTEXITCODE -ne 0) { Stop-Package "dotnet restore of tests\MediaStation.Core.Tests failed (exit $LASTEXITCODE)" }`; komentarz po angielsku podaje powód i brak `-r`; `.DESCRIPTION` opisuje restore i exit 1 przy jego błędzie.
- `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs`: nowy `[Fact]` `The_packaging_script_restores_every_project_that_the_BuildWeb_target_builds_before_it_publishes` (+ pomocnik `Expand`, `using System.Xml.Linq`). Czyta elementy `MSBuild` targetu `BuildWeb` z `MediaStation.App.csproj`, rozwija `$(Właściwość)` z `PropertyGroup` (`MediaStationRepoRoot` = pusty, więc ścieżka jest względna do repo), wymaga co najmniej jednego projektu (P2) i dla każdego sprawdza w `package.ps1`: zmienna z `Join-Path $repoRoot '<ścieżka>'`, `& dotnet restore $<zmienna>` przed `& dotnet publish` i `if ($LASTEXITCODE -ne 0) { Stop-Package` pomiędzy.
- `docs/release.md`: jedno zdanie o restore w „Build the package on a PC” (i wzmianka o błędzie restore lub publish w zdaniu o kodzie 1).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: DW-362 (9 linii, CRLF zachowane; `git diff --numstat`: 9 dodanych, 0 usuniętych).

**Decyzje:**
- Mechanizm bez zmian względem planu: osobny `dotnet restore` (auto, decyzja Plan 11.22).
- Test sprawdza tekst `package.ps1` (jak strażnik z 11.10), bo `package.ps1` wymaga prawdziwego publish. Zachowanie dowodzą bieg z AC 1-3 i P1 poniżej.
- `release.yml` i `MediaStation.App.csproj`: bez zmian (`git diff` pusty).

**Dowody (UM760, baseline `cad7a7e94f8413480bdcb6d5e462610cae7891d8`):**
- AC 1, odtworzenie błędu: `tests/MediaStation.Core.Tests/obj` nie istniało; `tools/package.ps1` na kodzie bazowym dało exit 1, `NETSDK1004` (brak `project.assets.json`) i `package.ps1: dotnet publish failed (exit 1)`.
- `package.ps1` po zmianie, Windows PowerShell 5.1 (z `obj/` bez `project.assets.json`): exit 0, 33 s, ostatnia linia = ścieżka zipu, `.sha256` obok (108 B), `project.assets.json` znowu jest.
- To samo w `pwsh` po ponownym usunięciu `project.assets.json`: exit 0, 14 s, zip i `.sha256`; drugi bieg: „Projekty aktualne na potrzeby przywrócenia” (restore no-op, wiersz „Testy przywrócone”).
- AC 3, zawartość: lista `<ścieżka względna> <długość>` folderu z `package.ps1` (5.1 i pwsh) i folderu z samego `dotnet publish` (to samo polecenie, `-o` w `ms-pkg-11.22-ref`): 426 plików w każdym, `Compare-Object` puste. Rozmiary zipów różnią się między biegami (66,5 MB i 68,6 MB) przy tych samych listach plików i długości; zip nie jest powtarzalny bajt w bajt, a skład paczki jest bez zmiany.
- AC 4, mutacja: restore przeniesiony za sprawdzenie `MediaStation.exe` (po publish) → `ReleaseWorkflowTests` 13 uruchomionych, 1 pada; po cofnięciu (zapis oryginalnych bajtów, `git diff --stat` = 11 dodanych, 3 usunięte) 13 z 13 przechodzi.
- `dotnet test` (Core.Tests, całość): 5065 uruchomionych, 5065 zielonych, 0 pominiętych, 0 niepowodzeń; żadnych znanych niestabilnych testów nie trzeba było powtarzać.
- P1, na żywo: po `Remove-Item tests/MediaStation.Core.Tests/obj/project.assets.json` `tools/check-install.ps1` → exit 0, `VERDICT PASS`, kroki 1-7 pass (1 package 20 s, całość 46 s); `package-output.txt` w `%LOCALAPPDATA%\MediaStation\logs\install-evidence-20261127155949` ma linię „Przywrócono element ...MediaStation.Core.Tests.csproj”; `project.assets.json` znowu jest. Hash SHA-256 listy plików `%LOCALAPPDATA%\MediaStation\config` (7 plików, `D573EBE4…32AA4`) i `profiles` (12306 plików, `C214FFAA…37FE`) taki sam przed i po; `config\` w worktree nie istnieje. Brak procesu `MediaStation.exe` przed i po, brak zadań `MediaStation-Check-*`. Werdyktem zostaje E2E.
- `git diff cad7a7e -- .github/workflows/release.yml src/MediaStation.App/MediaStation.App.csproj`: puste.
- Merge checks: `check-checks-module.ps1` i `check-run-entries.ps1` exit 0 w 5.1 i pwsh (`All module cases passed.`, `All Get-RunEntries cases passed.`); `run-all-check-selftests.ps1` w 5.1 i w pwsh: `SELFTESTS PASS: 24 checks x 2 editions` (406.9 s i 408.7 s, 0 failed runs).

## Plan Change Log

## Review Triage Log

### 2026-11-27 — Review pass
- verdicts: 19 findings — high 0, medium 0, low 14, false 5, maybe-false 0 (patch: 3 wpisy po grupowaniu, wszystkie low: strażnik testu, DW-362, docs)
- lenses: blind-hunter, edge-case-hunter, verification-gap, intent-alignment; diff `cad7a7e..` bez plików planu
- findings:
  - `[false]` `[reject]` Blind 1: komentarz o braku `-r` bez dowodu — `MediaStation.App.csproj:86` ma `RemoveProperties="RuntimeIdentifier;SelfContained;..."`, a biegi `package.ps1` (5.1, pwsh) i `check-install` przeszły exit 0 bez `-r` w restore.
  - `[low]` `[reject]` Blind 2: `MediaStationRepoRoot` = pusty, brak obsługi `Condition` i `g.Last()` — każda inna postać (`$(`, inna ścieżka) kończy test głośno komunikatem, a csproj nie ma warunków na tych właściwościach; poprawka dodałaby rozgałęzienia parsera MSBuild.
  - `[low]` `[patch]` Blind 3: kontrola kodu wyjścia nie jest związana z własnym restore przy dwóch projektach — poprawione: test wymaga linii `if ($LASTEXITCODE -ne 0) { Stop-Package` bezpośrednio po linii restore danego projektu (regex, `^…\n…`); mutacja `if ($false)` → test pada.
  - `[low]` `[patch]` Blind 4: test zależy od dokładnego tekstu i widzi komentarze — część o komentarzach i prefiksach nazw poprawiona (wywołania liczone tylko na początku linii, `\b` po nazwie zmiennej; mutacja `# & dotnet restore` → test pada); zależność od pisowni zostaje jak w strażniku 11.10 (świadomy wybór, `package.ps1` nie da się uruchomić w teście).
  - `[low]` `[reject]` Blind 5: test nie widzi projektów budowanych przez `Exec` — `Exec` w `BuildWeb` to `dotnet test --no-build --no-restore`, nic nie buduje; scenariusz nieosiągalny dziś, a poprawka to nowa gałąź parsera.
  - `[low]` `[patch]` Blind 6: DW-362 — trzy zarzuty; błędne twierdzenie „could-not-run, nie FAIL” poprawione (patrz Verification Gap 1); odroczenie poprawki kontroli wynika z zakresu wpisu (kontrole `check-*` poza 11.22, brak biegu na żywo `check-browserhost-*` przed DW-322); numery linii jak w DW-361.
  - `[low]` `[patch]` Blind 7: `docs/release.md` nie wymienia błędu restore w opisie kodu 1 — dopisane „when the restore or the publish fails”; luka `check-smoke -Publish` należy do DW-362, nie do docs.
  - `[low]` `[patch]` Edge 1: komentarz lub prefiks nazwy zmiennej spełnia strażnika — poprawione razem z Blind 4.
  - `[low]` `[patch]` Edge 2: wspólna kontrola po ostatnim restore zastępuje kontrolę pierwszego — poprawione razem z Blind 3.
  - `[low]` `[patch]` Edge 3: kontrola `Stop-Package` w komentarzu lub z dala od restore — poprawione razem z Blind 3 (musi być linią zaraz po restore).
  - `[low]` `[reject]` Edge 4: `;` lub `@(item)` w `Projects` — lista `;` da niedopasowaną ścieżkę i test padnie z komunikatem; `@(` nie występuje w csproj; poprawka to nowa logika rozbioru.
  - `[low]` `[reject]` Edge 5: warunkowe właściwości i `Directory.Build.props` — jak Blind 2.
  - `[low]` `[reject]` Edge 6: projekt budowany przez `Exec` — jak Blind 5.
  - `[false]` `[reject]` Edge 7 (claim): Notes mówiły „dwa zdania”, a Tasks „jedno” — po patchu docs ma jedno zdanie o restore i wzmiankę w zdaniu o kodzie 1; poprawiłem własny zapis w Implementation Notes (opis faktu, nie zmiana planu).
  - `[low]` `[patch]` Verification Gap 1 (other): DW-362 twierdzi, że obie kontrole dają `could-not-run`; `check-browserhost-e2e.ps1:638` dopisuje do `$preflight`, a `Get-Verdict` (l. 328) daje `fail` — poprawiony tekst `reason` w DW-362 (smoke: `could-not-run`, browserhost-e2e: FAIL z preflightu).
  - `[false]` `[reject]` Intent 1: test czyta tekst, nie uruchamia skryptu — restore stoi w głównej ścieżce skryptu bez warunku i bez funkcji, więc „nigdy niewywołany restore” nie występuje; zachowanie dowodzą biegi `package.ps1` i `check-install`, a strażnik pilnuje kolejności (plan, wiersz „Restore pada”).
  - `[low]` `[reject]` Intent 2: sprzężenie z pisownią tekstu — jak Blind 4.
  - `[false]` `[reject]` Intent 3: inne wywołania `dotnet publish` (`check-smoke -Publish`, `check-browserhost-e2e -Publish`) — zakres wpisu to `package.ps1`; luka jest w DW-362.
  - `[false]` `[reject]` Intent 4: wariant `Restore` w MSBuild — decyzja (auto) Plan 11.22 z powodami w Boundaries; nie wada zmiany.
## Verification

**Commands:**
- Przed zmianą kodu, w tym worktree: `Test-Path tests/MediaStation.Core.Tests/obj` (oczekiwane `False`), potem `powershell -NoProfile -ExecutionPolicy Bypass -File tools/package.ps1 -Version 0.0.0-check.1122 -OutDir $env:TEMP\ms-pkg-11.22-base` -- expected: exit 1, NETSDK1004 albo CS0246 w wyjściu; usuń `$env:TEMP\ms-pkg-11.22-base`.
- Po zmianie: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/package.ps1 -Version 0.0.0-check.1122 -OutDir $env:TEMP\ms-pkg-11.22` oraz to samo w `pwsh -NoProfile -File` -- expected: exit 0, ostatnia linia = ścieżka zipu, `.sha256` obok, `obj/project.assets.json` testów jest.
- Porównanie zawartości: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained -p:Version=0.0.0-check.1122 -p:IncludeSourceRevisionInInformationalVersion=false -o $env:TEMP\ms-pkg-11.22-ref\publish`, potem lista `<ścieżka względna> <Length>` obu folderów (`[IO.Directory]::EnumerateFiles`, jak w `package.ps1`) i `Compare-Object` -- expected: puste, liczba plików > 0 i zapisana; usuń oba foldery tymczasowe.
- `dotnet test` -- expected: zielone, `ReleaseWorkflowTests` z nowym testem przechodzą (liczba uruchomionych > 0); porażki prawdziwego Notepada tylko w `ForegroundTextSinkNotepadTests` zapisane, nie blokują. Mutacja z ostatniego AC -- expected: nowy test pada, po cofnięciu przechodzi.
- Na żywo (P1): `Remove-Item tests/MediaStation.Core.Tests/obj/project.assets.json`, potem `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-install.ps1` -- expected: `VERDICT PASS`, exit 0; zapisz folder dowodów `install-evidence-<ts>`. Exit 2 (preflight: zajęty lock, mutex, działająca MediaStation) to `could-not-run` z powodem, nie pass; cudzych procesów nie zatrzymuj.
- `git diff <baseline_revision> -- .github/workflows/release.yml src/MediaStation.App/MediaStation.App.csproj` -- expected: puste.
- Merge checks (zmiana `tools/*.ps1`): `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1` w PowerShell 5.1 i pwsh 7, oraz `tools/run-all-check-selftests.ps1` w obu edycjach -- expected: każde exit 0, `SELFTESTS PASS`.
- `git status --short` -- expected: tylko zmienione pliki z Tasks, bez `artifacts/` i plików tymczasowych.

**E2E (fp-e2e stage):**
- `Remove-Item tests/MediaStation.Core.Tests/obj/project.assets.json`, potem `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-install.ps1` -- expected: `VERDICT PASS`, exit 0, krok `1 package` pass; `package-output.txt` w folderze dowodów ma linię restore projektu testów przed publish.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-release-package.ps1 -Version 0.0.0-test.1` -- expected: `VERDICT PASS`, exit 0 (ten sam wynik co krok `Check the package` w `release.yml`).
- Świeży worktree (best-effort): `git worktree add --detach $env:TEMP\ms-wt-11.22 HEAD`, tam `powershell -NoProfile -ExecutionPolicy Bypass -File tools/package.ps1 -Version 0.0.0-check.1122 -OutDir $env:TEMP\ms-pkg-11.22-wt` -- expected: exit 0 bez ręcznego restore; potem `git worktree remove --force $env:TEMP\ms-wt-11.22` i usunięcie folderu paczki.
- Nie dotyczy: pełna kontrola na UM760 z głównego checkoutu należy do zbiorczego odbioru (wpis `verify`).

## Auto Run Result

- 2026-11-27, Plan 11.22, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): `bmad-build-auto` z `11.22 full. Halt after planning.`; plan przeszedł bramkę READY FOR DEVELOPMENT, status `ready-for-dev`.
- Decyzja 2026-11-27 (auto): mechanizm to osobny `dotnet restore` projektu `tests\MediaStation.Core.Tests` w `tools/package.ps1` przed `dotnet publish`, nie `Restore` w zadaniu `MSBuild` targetu `BuildWeb` (powody w Boundaries).
- Decyzja 2026-11-27 (auto): `check-smoke.ps1 -Publish` i `check-browserhost-e2e.ps1 -Publish` z tą samą luką idą do nowego DW-362 (dev go dopisuje), nie do tego wpisu.
- Stan wyjściowy: worktree bez `tests/MediaStation.Core.Tests/obj/`, czyste drzewo na `cad7a7e94f8413480bdcb6d5e462610cae7891d8`, brak procesu `MediaStation.exe`, `foreground.lock` wolny. Sesja planu nie budowała niczego, więc dev może odtworzyć błąd (pierwsze AC) w tym worktree.

### Dev 11.22 — wynik (2026-11-27, ran on UM760: MEDIASTATION, F7BSI, EliteMini Series)
- Zmiana: `tools/package.ps1` przywraca projekt `tests\MediaStation.Core.Tests` (`dotnet restore`, bez `-r`) przed `dotnet publish` i kończy się kodem 1 z `Stop-Package`, gdy restore padnie; `.DESCRIPTION` to opisuje.
- Pliki: `tools/package.ps1` (restore + komentarz + opis); `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs` (nowy strażnik: każdy projekt z zadań `MSBuild` targetu `BuildWeb` jest przywracany przed publish, z kontrolą kodu wyjścia w następnej linii; zero projektów = porażka testu, P2); `docs/release.md` (zdanie o restore i o kodzie 1); `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (DW-362, CRLF zachowane, 9 dodanych linii); plan.
- Przegląd (thorough, 4 soczewki): 19 findings, 0 high, 0 medium, 14 low, 5 false; 3 wpisy patch (wzmocnienie strażnika regexem na początku linii z kontrolą w następnej linii; poprawka błędnego twierdzenia w DW-362 o `check-browserhost-e2e -Publish`: daje FAIL z preflightu, nie `could-not-run`; zdanie o kodzie 1 w docs), 0 defer, odrzucone: Blind 1, 2, 5; Edge 4-7; Intent 1-4 z powodami w Review Triage Log.
- Follow-up review recommended: `false` (patched: 0 high, 0 medium, 3 low).
- Weryfikacja: AC 1 odtworzony (exit 1, NETSDK1004); `package.ps1` exit 0 w 5.1 i pwsh, ostatnia linia = zip, `.sha256` obok, `project.assets.json` odtworzony; zawartość publish 426 plików, `Compare-Object` puste względem samego `dotnet publish`; `dotnet test` 5065 z 5065 zielonych (przed patchami przeglądu), po patchach `ReleaseWorkflowTests` 13 z 13; mutacje (restore po publish, restore w komentarzu, `if ($false)`) → test pada, po cofnięciu przechodzi; P1 `check-install.ps1` na żywo po usunięciu `project.assets.json`: exit 0, `VERDICT PASS`, hash `config\` i `profiles\` bez zmiany; `git diff` `release.yml` i `MediaStation.App.csproj` puste; merge checks (`check-checks-module`, `check-run-entries`, `run-all-check-selftests`) w 5.1 i pwsh: exit 0, `SELFTESTS PASS`.
- Ryzyka resztkowe: strażnik czyta tekst skryptu (jak strażnik 11.10), więc zmiana pisowni wymaga zmiany testu; zip nie jest powtarzalny bajt w bajt (rozmiary 66,5 i 68,6 MB przy tych samych 426 plikach i długościach), bez wpływu na skład; luka `check-smoke -Publish` i `check-browserhost-e2e -Publish` w DW-362; sformułowanie „dają could-not-run, nie FAIL” w Boundaries/Never planu (kontrakt intencji, tylko do odczytu) jest nieścisłe dla `check-browserhost-e2e`, poprawione w DW-362.
## E2E checks

Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series). HEAD: `b77472b4a42f7bd0c288361dcbaa45bcdc2d82ac`. Czas: 2026-11-27, 16:19-16:23. Etap E2E 11.22, próba 1. Przed startem: drzewo czyste, brak procesu `MediaStation.exe`, brak zadań `MediaStation*`, `foreground.lock` nie istnieje.

| Scenariusz | Polecenie / działanie | Wynik | Dowód |
|---|---|---|---|
| `package.ps1` w checkoucie bez `obj/` testów, przez `check-install` | usunięty cały `tests\MediaStation.Core.Tests\obj` (był: `Debug`, `Release`, `project.assets.json` i inne; usunięcie obejmuje więcej niż sam `project.assets.json`), potem `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-install.ps1` | pass: exit 0, 50 s, `VERDICT PASS`, kroki 1-7 pass (1 package 24 s). Sprawdzone obiekty: 7 kroków | `%LOCALAPPDATA%\MediaStation\logs\install-evidence-20261127162026`; `package-output.txt` ma „Przywrócono element ...tests\MediaStation.Core.Tests\MediaStation.Core.Tests.csproj”, a po nim restore App i Core, potem publish; `obj\project.assets.json` znowu jest |
| Ten sam krok co w `release.yml` | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-release-package.ps1 -Version 0.0.0-test.1` | pass: exit 0, 22 s, `VERDICT PASS`, kroki 1-6 pass (6 kroków) | wyjście skryptu, zip w folderze tymczasowym kontroli (kontrola sama go sprząta) |
| Świeży worktree, jak z `git worktree add` | `git worktree add --detach $env:TEMP\ms-wt-11.22 HEAD` (tam `obj` testów nie istniał: `Test-Path` = False), `tools/package.ps1 -Version 0.0.0-check.1122 -OutDir $env:TEMP\ms-pkg-11.22-wt` | pass: exit 0, 26 s, ostatnia linia = ścieżka zipu, zip 66 501 240 B i `.sha256` 108 B, `obj\project.assets.json` testów powstał (True) | wyjście polecenia; worktree i paczka usunięte, `git worktree list` bez wpisu |
| `config\` użytkownika nietknięte | hash SHA-256 listy `<ścieżka> <hash pliku>` w `%LOCALAPPDATA%\MediaStation\config` przed i po obu kontrolach | pass: 7 plików, `D5-73-EB-E4…32-2F-EC-03-C2-02-B5-00-35-E3-2A-A4` przed i po, takie same | `%TEMP%\e2e1122-config-before.txt`; `config\` w worktree nie istnieje |
| Brak śladów po kontroli | liczba procesów `MediaStation.exe` i zadań `MediaStation*` po biegu | pass: 0 i 0 | wyjście polecenia |

Gałąź „restore pada” (exit 1, brak publish i zipu) nie wystąpiła na żywo: restore się udał w każdym biegu, a awarii sieci nie wywoływano. To gałąź kodu, którą pilnuje tylko strażnik tekstu `ReleaseWorkflowTests` (zielony w kroku build; nie uruchamiany ponownie tutaj). Instalacji do `%LOCALAPPDATA%\Programs\MediaStation` i prawdziwych zadań harmonogramu nie było: `check-install` używa własnego korzenia danych i zadania testowego, które sam usuwa (krok 7 cleanup: pass).

E2E verdict: pass