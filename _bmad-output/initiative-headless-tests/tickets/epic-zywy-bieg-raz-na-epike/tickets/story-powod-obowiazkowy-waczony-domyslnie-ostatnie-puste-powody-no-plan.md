---
title: 'Powód obowiązkowy włączony domyślnie: ostatnie puste powody NOT-APPLICABLE i COULD-NOT-RUN w checkach i przypadkach bramki (DW-450, DW-452)'
type: refactor
ticket: 22
created: '2026-12-12'
status: built
baseline_revision: 'db7213a8b8c9d73fa417329664c678f14a072ad0'
route: full
route_source: pinned
risk: high
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 1
followup_review_recommended: true
context: []
warnings: []
deferred:
  - id: DW-NEW-6.22-1
    severity: medium
    summary: Kody powodów lock, busy, not-selected i no-profile znaczą w części checków coś innego niż w AD-22
  - id: DW-NEW-6.22-2
    severity: low
    summary: Krok zatrzymany jako NOT-APPLICABLE daje krokom po nim COULD-NOT-RUN z tym samym powodem
  - id: DW-NEW-6.22-3
    severity: medium
    summary: Write-StepResult rzuca wyjątek zamiast pisać FAIL, gdy dynamiczny NOT-APPLICABLE albo COULD-NOT-RUN nie ma powodu
  - id: DW-NEW-6.22-4
    severity: low
    summary: Luki testów trybu ścisłego (prawdziwe teksty stopów, krok 14 supervise, catch instalacji audio-tiles, teksty preflightu e2e)
  - id: DW-NEW-6.22-5
    severity: low
    summary: Stopy środowiska i sprzętu dają FAIL każdego kroku (brak builda, brak klienta Moonlight, cdp-reset, -InjectHome z edge)
---

<intent-contract>

## Intent

**Problem:** Moduł przyjmuje dziś pusty powód przy `NOT-APPLICABLE` i `COULD-NOT-RUN` (tryb „reason required” z 6.1 jest domyślnie wyłączony). 23 z 25 checków z `-SelfTest` drukuje albo przypina takie linie (części, które nie biegły, kroki trybu, którego wywołanie nie wybrało, kroki po przerwie, kopie `Write-MissingSteps`), a dwa przypadki bramki tego oczekują. Dopóki tak jest, skrypt biegu (6.6) nie może ufać modułowi, a AD-22 („Powód obowiązkowy”) nie działa.

**Approach:** Każda linia bez powodu dostaje wynik i powód według jednej reguły (tabela niżej): wybór wywołania → `NOT-APPLICABLE not-selected` (nowy członek `$script:StepReasons`); zasób, którego zabrakło → `COULD-NOT-RUN` z powodem z listy; stan treści albo czasu, którego check nie wybiera → dotychczasowe słowo wyniku z powodem `busy`; konto bez bramki profili → `no-profile`; wszystko inne → `FAIL`. Kroki bez wyniku po przerwie idą przez `Write-UnfinishedSteps` modułu. Na końcu, gdy cały spis jest zielony w trybie ścisłym, wartość domyślna trybu zmienia się na `$true`.

## Boundaries & Constraints

**Always:**
- Maszyna planu: ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Baza `db7213a8` (`git merge-base --is-ancestor db7213a8 HEAD`: exit 0).
- Kod wyjścia i tekst `VERDICT` każdego checku bez zmian; zmieniają się tylko linie `STEP` (tak jak w 6.2 i 6.3). Linia `STEP FAIL` obok `VERDICT could not run` / `not applicable` jest dozwolona (decyzja 6.2).
- Zasada słowa wyniku: gdy powód z listy pasuje, słowo wyniku zostaje takie jak dziś i dostaje powód; gdy żaden nie pasuje, linia to `FAIL` (kierunek bezpieczny AD-22). Wyjątki to wiersze tabeli „tekst → wynik i powód” niżej, które zmieniają słowo (np. tekst `(foreground lock)` → `COULD-NOT-RUN lock`).
- Kroki bez wyniku po przerwie albo po zatrzymaniu: semantyka `Write-UnfinishedSteps` (krok w toku `FAIL`; inne kroki `COULD-NOT-RUN <powód>` z powodem z listy, a bez powodu `FAIL`). Lokalna funkcja może zostać, tylko gdy w każdej ścieżce wywołuje `Write-UnfinishedSteps` albo drukuje powód z listy.
- `not-selected` pochodzi tylko z parametrów wywołania (`-Target`, `-ForegroundApp`, `-CrashRecovery`, tryb `-Restore`, `-Targets`, `-SkipShellTop`, `-Netflix`, `-GitHub`, `-Phases`, `-NoSilentShellRaise`, `-EpisodePrompts`, żądany zastępnik), nigdy z faktów biegu, więc bieg żywy i self-test dają te same linie. Tryb wybrany, który nie może wystartować, nigdy nie daje `not-selected`.
- Każda zmiana w ustalonej kolejności commitów (Design Notes, „Kolejność commitów”); po każdym commicie self-testy zmienionych checków zielone w obu edycjach, a `check-checks-module.ps1 -NoDesktop` zielone (tryb jeszcze wyłączony). Przełącznik domyślny `$true` to ostatni commit kodu, dopiero gdy próba ścisła całego spisu jest zielona.
- Kodowanie i końce linii plików bez zmian (CRLF, bez BOM, tylko ASCII w `tools/`). Edycja narzędziem PowerShell albo skryptem; po każdej edycji `git diff --stat` (AGENTS.md, „Known pitfalls”).
- Komentarze, nagłówki `.DESCRIPTION` i teksty po angielsku, ASD-STE100, zgodne z nowym zachowaniem (wiele nagłówków mówi dziś „COULD-NOT-RUN with no reason”: popraw je w plikach, które zmieniasz).
- Testy nie startują aplikacji MediaStation, Edge z oknem ani niczego na koncie Netflix; nie piszą do prawdziwego `%LOCALAPPDATA%\MediaStation` (strażnik 5.10).
- Nazwy istniejących przypadków bez zmian (także `browserhost-action-could-not-run`, `browserhost-reload-could-not-run`); zmieniają się oczekiwania, nowe przypadki stoją obok.

**Never:**
- Żaden nowy powód poza `not-selected` (`no-content`, `foreground-refused`, `no-hardware:moonlight-client`, `no-hardware:edge` to propozycje w Open, nie kod).
- Bez zmian: `tools/coverage-map.json` (pozycje mapy), `tools/test-coverage-map.ps1`, `tools/run-gates.ps1`, nazwy i liczba cudzych przypadków `check-checks-module.ps1`. Brak nowego kroku bramki.
- Nie zmieniaj wywołań `Stop-CouldNotRun` w `check-netflix-dpad.ps1` (6.2: bez `-StepReason` drukują już `FAIL`; przypadek `stop-step-reasons` w `check-dpad-verdict.ps1` liczy 17) ani w osk (przypadek w `check-run-entries.ps1` liczy 28). Praca (b) z opisu wpisu jest więc zrobiona przez 6.2.
- Nie zmieniaj `Get-SuperviseStepReason` (`check-supervise.ps1:1223`, poza regułą `stop-reason-copies`; jego przypadki `no Edge has no reason`, `no pageHello has no reason` zostają). Pusty wynik tej funkcji zamienia wywołujący (tabela).
- Nie zmieniaj reguły `$own` scenariusza w `Get-OskStepResults` (6.5 kopiuje ją w teście mapy) ani tekstów `Stop-NotApplicable`.
- Nie przenoś liczby zmienionych wywołań do testu; tylko do planu.
- Bez żywego checku, aplikacji i konta (live checks off). Nie uruchamiaj testów `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| tryb domyślny włączony | `Write-StepResult -Id 1 -Result NOT-APPLICABLE` (bez przełącznika) | wyjątek `Write-StepResult: the result NOT-APPLICABLE needs a reason ...`, nic nie drukuje | wywołujący ma błąd |
| linia bez powodu | `Get-StepLineProblems -Lines 'STEP 1 COULD-NOT-RUN' -Steps 1` (bez przełącznika) | 1 problem `... needs a reason ...` | — |
| jawne wyłączenie w teście | `$script:StepReasonRequired = $false` w `try`, `finally` przywraca `$true` | `STEP 1 NOT-APPLICABLE` drukowane, 0 problemów | tylko przypadek bramki |
| `not-selected` | `Write-StepResult -Id 1 -Result NOT-APPLICABLE -Reason not-selected` | `STEP 1 NOT-APPLICABLE not-selected`, `Get-StepLineProblems` 0 problemów (także z `-RequireReason`) | — |
| scenariusz niewybrany (osk) | `-Target web`, dowolny wynik | każdy krok `F*` i `M*`: `NOT-APPLICABLE not-selected` | — |
| tryb wybrany bez startu (osk) | `-Target foreground`, `foreground.lock` zajęty | kroki `F*`: `COULD-NOT-RUN lock`; web i `M*`: `not-selected` | przypadek ujemny: kroki `F*` nie mają `not-selected` |
| przerwa bez powodu | krok w toku `k`, brak powodu | `k` i kroki po nim `FAIL` (było `COULD-NOT-RUN`) | exit, `VERDICT` bez zmian |
| zatrzymanie przed biegiem, zasób zajęty | `MediaStation is already running`, `port N is already listening`, `A browser already holds ...`, `something listens on port` | każdy krok `COULD-NOT-RUN busy` | exit 2 bez zmian |
| zatrzymanie przed biegiem, brak pliku | `MediaStation.exe not found`, `no page\runtime.js`, `no sample driver`, `apps.json does not exist`, `msedge.exe not found`, `dotnet is not on the PATH`, `no zip`, zła `-Version` | każdy krok `FAIL` (było `COULD-NOT-RUN`) | exit 2 bez zmian; `Get-NoExeProblems` oczekuje `FAIL` |
| tekst z tabeli 6.22 | `the gate has 2 tiles, so no tile 3` | `NOT-APPLICABLE no-profile` (był `FAIL` po 6.3) | — |
| tekst spoza tabeli | `no results of /search within 20 s ...`, `M2: Ctrl+N opened no empty field`, `the profile gate is still showing ...` | `FAIL` (bez zmian) | nazwany w Open |

</intent-contract>

## Code Map

- `tools/MediaStation.Checks.psm1:1596-1604` -- nagłówek linii `STEP`, `$script:StepReasons` (8 powodów), `$script:StepReasonRequired = $false`. Dopisz `not-selected`; na końcu `$true` i nowy opis (bez zdania „An empty reason ... is accepted only while the mode ... is off (the default ...)”). Komentarze funkcji `Get-StepFieldProblems`, `Write-StepResult`, `Get-StepLineProblems` (1606-1668) mówią o trybie: popraw je.
- `tools/MediaStation.Checks.psm1:1670-1700` -- `Get-StopReason`, tabela 15 wierszy (`Prefix` albo `Pattern`). Dopisz 4 wiersze (Design Notes, „Nowe wiersze”). Pierwszy pasujący wiersz wygrywa.
- `tools/MediaStation.Checks.psm1:1702-1725` -- `Write-UnfinishedSteps` (gotowe; użyj w checkach).
- `tools/check-checks-module.ps1:1639-1641` -- przypadek `step-reason-mode-default` (dziś oczekuje `$false`) stoi przed przypadkami linii `STEP` celowo; `:1643-1664` `write-step-result-forms` drukuje `STEP 5 COULD-NOT-RUN` bez powodu; `:1772-1915` przypadki 6.1 (`Get-StepAttempt`, `Set-StepReasonRequired`, `write-step-result-reason-optional`, `write-step-result-require-reason-setting`, tabela `Get-StopReason` `:1842-1850`, `Write-UnfinishedSteps` z `finally { Set-StepReasonRequired -Value $false }` w `:1825` i `:1915`); `:2618-2642` `Get-NoExeProblems` (oczekuje `STEP <id> COULD-NOT-RUN`); `:2856-2889` przypadki playback (`no episode and no film` przypina `NOT-APPLICABLE` bez powodu); `:2891-2958` reguła `stop-reason-copies` (R2 czyta tylko wiersze `Prefix` tabeli; `.StartsWith` stałej z prefiksem tabeli w checku to problem). Przypadek dziecka `home-s10-inject-refusal` (czerwony w próbie ścisłej).
- `tools/check-browserhost-{action,adopt,errors,reconnect,reload,restart,tracer}.ps1` -- lokalne `Write-MissingSteps` (`-InProgress ''`, `-Reason ''`; adopt ma `-Except`) i `Stop-CouldNotRun` (`-StepReason ''`); wywołania bez `-StepReason`: action :321-342, adopt :1007-1028, errors :439-450, reconnect :233-243, reload :308-318, restart :433-442, tracer :220-234; koniec biegu: action :572, adopt :1593, errors :583, reconnect :399, reload :538, restart :664, tracer :420. Wynik w wyrażeniu bez powodu: action :465 (`elseif (-not $minimizedHit) { 'COULD-NOT-RUN' }`), reload :431 (`-not $hit`), :508 (`-not $silentHit`). Przypięte: adopt :985, errors :399, reconnect :196, restart :396, tracer :183 (`"STEP $_ COULD-NOT-RUN"`).
- `tools/check-browserhost-cdp-reset.ps1:233-244, 319-349, 360-398, 211-223` -- `Write-MissingSteps` bez parametrów (zawsze `COULD-NOT-RUN` bez powodu), `trap`, zatrzymania, kroki 4-6 po problemie; przypadek `steps: a run that could not start`.
- `tools/check-browserhost-e2e.ps1:351-379, 514-527, 720-745, 823` -- `Write-SuiteSteps` bez powodu (preflight → wszystko `COULD-NOT-RUN`; faza niewybrana przez `-Phases` → `NOT-APPLICABLE`; fazy po końcu → `COULD-NOT-RUN`; `requirements` → `COULD-NOT-RUN`); przypadki `preflight failed`, `phases not selected`, `run aborted in errors`.
- `tools/check-release-package.ps1:181-221, 299-307, 410-421, 460` -- zagnieżdżone `Write-MissingSteps` (`-InProgress` bez powodu) i `Write-CouldNotRun`; `$noRun` (6× `COULD-NOT-RUN`). `:460` wstrzykuje `'STEP 5 NOT-APPLICABLE dark'` jako złą linię: zostaje zła.
- `tools/check-netflix-dpad/verdict.ps1:184` (`elseif ($partial) { $result = 'NOT-APPLICABLE'; $why = '' }`), fakty: `NoGate` (steps-01-02 :69), `WatchKeysNotApplicable` (steps-14 :236, :476), `EpisodePrompts`/`PromptGaps` (steps-15 :158-255), `LoginGap` (steps-16-17 :66); wywołanie `check-netflix-dpad.ps1:508`. Przypięte w `tools/check-dpad-verdict.ps1:420-424` i `:709` (`record-steps`).
- `tools/check-netflix-pause.ps1` -- części: 5b :2696, 7 :2781, 8 :2819, 8b :2863, 9c2 :3193 (`$stepResults[...] = 'NOT-APPLICABLE'`, druk `Write-RunSteps` :901-951); przypadki `:1588-1599` (teksty `no title with`, `a skip or next-episode button` oczekują `FAIL`), `:1591` (`steps: the parts that did not run`), przypadek wiringu `:1631-1633` (prawa strona dokładnie `'NOT-APPLICABLE'`).
- `tools/check-netflix-playback.ps1:798-799` (bez epizodu 2-4, bez filmu 5), `Write-RunSteps` :195; brak `-SelfTest`, przypadki w `check-checks-module.ps1:2868`.
- `tools/check-netflix-screens.ps1:749` (krok 1 bez bramki), `:868` (krok 6 bez karty postępu); przypadek `:606`.
- `tools/check-netflix-preflight.ps1:156` (`window` → `COULD-NOT-RUN` bez `appWindowAttached`); przypadek `:251`.
- `tools/check-audio-tiles.ps1` -- `Write-RunSteps` :471/:494 (`$stepsNotApplicable` z :140: bez `-CrashRecovery` K, D, T; z nim start, home, moonlight, web, end); `Get-PassStepResult` :453/:463 (strona z żądanym zastępnikiem → `NOT-APPLICABLE` z `''`); `:1753` (`install` `COULD-NOT-RUN` z `$script:couldNotRunStep` = `''`); przypadki :737, :804-827, :745.
- `tools/check-home-s10.ps1:699-771` -- `Get-HomeStepResults`: :754 inny tryb, :755 `-SkipShellTop`, :756-758 cel spoza `-Targets` (powód `needs-person` tylko dla celu pominiętego przez `-InjectHome`), :760 `-CouldNotRun` z pustym `$Reason` (odmowa :1934), :765 krok nieosiągnięty; przypadki `$stepCase` :1061, `$stepString` :1230, :1083-1107, :1256-1259; wiring :1206 (`none@$null -ne $injectPlan.Refusal`) zostaje.
- `tools/check-osk-netflix.ps1:366-428` -- `Get-OskStepResults`: :413 kroki niewybranego scenariusza, :420 `-PartNotApplicable`; dodania części: :2149 (5b), :2276 (6b), :2347 (6c, foreground lock), :2471, :2560 (6d), :2793 (4 reopen); `tools/check-osk-netflix/foreground.ps1:556-560` (F4, foreground lock), `:628-658` (F5; :639 foreground lock), `tools/check-osk-netflix/moonlight-ui.ps1:295-296` (M3). Teksty zatrzymania F1 `foreground.ps1:403`, F4 :606, F5 :705, M1 `moonlight-ui.ps1:249`.
- `tools/check-run-entries.ps1` -- `Get-OskExpectedLines` :772-781 (:777 inne scenariusze `'NOT-APPLICABLE'`), `Test-OskStepCase` :783-793, przypadki :807-855 (części :808, :835, :849), `Get-EntrySteps` :1002-1005 (dzieci `<id>:NOT-APPLICABLE`, parser łączy części `:`; :993), wiring :897 (11 `$stepsNotApplicable.Add`), :955 (28 `Stop-CouldNotRun`).
- `tools/check-foreground-report.ps1:105-133, 599-602, 698` -- `Write-RunSteps`: :124 brak znacznika → `$Reason` (`''`), :131 krok zaczęty, niezakończony → `COULD-NOT-RUN`, :133 `-NoSilentShellRaise` → krok 2 `COULD-NOT-RUN`; przypadki :192, :195, :218.
- `tools/check-native-tracer.ps1:155-177, 441-452, 789` -- jw. (:170, :177); przypadki :399, :419.
- `tools/check-hotfix-driver.ps1:98-114, 481-484, 693` -- :114; `Edge is not installed`, `port N is a cdpPort in the apps.json of the user`; przypadki :370-371.
- `tools/check-install.ps1:101-117, 700` -- :117 tylko koniec biegu; przypadki :375-376. Reguła D4 wiringu (`check-checks-module.ps1:2644+`) czyta `Save-StepResult` i powody install, hotfix, update.
- `tools/check-moonlight-host.ps1:547-568, 1469-1473, 1746` -- :568; przypadki :868, :871, :878.
- `tools/check-moonlight-return.ps1:312-328, 778-814, 1075` -- :328; przypadki :520-521, :568, :573.
- `tools/check-supervise.ps1` -- `Write-RunSteps` :1237/:1260 (bez `-Netflix` kroki 12 i 14 z `$stepsNotApplicable` :190); :2619 krok 11 `COULD-NOT-RUN` bez powodu; `Get-SuperviseStepReason` :1223 zwraca `''` dla :2515 (10, `Edge is not installed`), :2633 i :2824 (`not requested (-Netflix)`), :2641, :2696, :2824 (`step 12 did not run ...: <skip>`), :2889; przypadki :1818-1827, :1875.
- `tools/check-update.ps1:109-161, 1392` -- `Write-RunSteps` :141 (G bez `-GitHub`), :142 krok niezaczęty; przypadki :769-775, :811.
- `tools/check-smoke.ps1`, `tools/check-shell-long-title.ps1` -- czyste (próba ścisła zielona); bez zmian.
- `tools/coverage-map.schema.md:120` -- lista powodów linii `STEP`: dopisz `not-selected` i zdanie, że powód jest obowiązkowy przy tych dwóch wynikach (ASCII, bez BOM; pozycje mapy bez zmian).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:4873` (DW-450, `status: done`), `:4893` (DW-452, `open`) -- linie Update.

## Tasks & Acceptance

**Execution:**
- [x] `tools/MediaStation.Checks.psm1` -- C1: dopisz `not-selected` na końcu `$script:StepReasons`; dopisz 4 wiersze `Get-StopReason` (Design Notes); popraw komentarz tabeli. Tryb zostaje `$false`. -- `not-selected` i teksty z tabeli wpisu mają jedno miejsce.
- [x] `tools/check-checks-module.ps1` -- C1: nowy przypadek `write-step-result-not-selected` (Write-StepResult drukuje `STEP 1 NOT-APPLICABLE not-selected` i `STEP 2 COULD-NOT-RUN not-selected`, bez i z `-RequireReason`; `Get-StepLineProblems` 0 problemów; ujemnie: `Not-Selected` i `not-selected ` rzucają); w tabeli `Get-StopReason` (`:1842+`) wiersze 4 nowych par i ujemne (`the gate has many tiles` → `FAIL`, `F2: x (foreground lock)` → `FAIL`, `no title with room` → `FAIL`). -- verify (1b) modułu; każdy wiersz ma przypadek ujemny.
- [x] `tools/check-browserhost-{action,adopt,errors,reconnect,reload,restart,tracer}.ps1`, `tools/check-browserhost-cdp-reset.ps1`, `tools/check-browserhost-e2e.ps1`, `tools/check-release-package.ps1`, `tools/check-checks-module.ps1` (`Get-NoExeProblems`) -- C2: kroki bez wyniku przez `Write-UnfinishedSteps` (albo lokalna funkcja, która go woła); zatrzymania zasobu zajętego z `-StepReason 'busy'`; wynik w wyrażeniu action :465, reload :431, :508 → `COULD-NOT-RUN busy`; e2e: faza niewybrana `NOT-APPLICABLE not-selected`, preflight zajęty `COULD-NOT-RUN busy`, inny preflight, fazy po końcu i `requirements` po wczesnym końcu `FAIL`; przypięte oczekiwania na nowe linie; `Get-NoExeProblems` oczekuje `STEP <id> FAIL` dla każdego kroku (komentarz :2619 też). -- prace (a) i (e).
- [x] `tools/check-netflix-dpad/verdict.ps1`, `tools/check-dpad-verdict.ps1`, `tools/check-netflix-pause.ps1`, `tools/check-netflix-playback.ps1`, `tools/check-netflix-screens.ps1`, `tools/check-netflix-preflight.ps1`, `tools/check-audio-tiles.ps1`, `tools/check-checks-module.ps1` (przypadki playback) -- C3: części i teksty według tabeli „tekst → wynik i powód”; przypadki i wiring pause (:1631-1633) na nowe wartości. -- prace (b) (zrobiona przez 6.2, tylko zapis) i (d).
- [x] `tools/check-osk-netflix.ps1`, `tools/check-osk-netflix/foreground.ps1`, `tools/check-osk-netflix/moonlight-ui.ps1`, `tools/check-run-entries.ps1`, `tools/check-home-s10.ps1`, `tools/check-checks-module.ps1` (`home-s10-inject-refusal`) -- C4: `not-selected` dla kroków niewybranego scenariusza, trybu i celu; części osk z powodem (tabela); `check-run-entries` oczekuje `NOT-APPLICABLE not-selected` w `Get-OskExpectedLines` i w `Get-EntrySteps` (`<id>:NOT-APPLICABLE:not-selected`), części z powodem; nowe przypadki obok: `foreground: a held lock` (`-Target foreground` z `CouldNotRun`/`lock` → kroki `F*` `COULD-NOT-RUN lock`, nie `not-selected`; inne `not-selected`) jeśli nie ma równoważnego; home-s10: przypadek ujemny „tryb wybrany, który nie startuje” (restore z `CouldNotRun` i powodem z listy → kroki `restore-*` z tym powodem, `s10-*` `not-selected`). Liczniki wiringu (:897, :955) zmieniaj tylko, gdy zmieniasz te wywołania. -- praca (c), verify (1b).
- [x] `tools/check-foreground-report.ps1`, `tools/check-native-tracer.ps1`, `tools/check-hotfix-driver.ps1`, `tools/check-install.ps1`, `tools/check-moonlight-host.ps1`, `tools/check-moonlight-return.ps1`, `tools/check-supervise.ps1`, `tools/check-update.ps1` -- C5: część „niezaczęte / zaczęte, niezakończone” lokalnego `Write-RunSteps` przez semantykę `Write-UnfinishedSteps`; parametry wyboru (`-NoSilentShellRaise`, `-Netflix`, `-GitHub`) → `not-selected`; supervise: krok 11 bez wyniku `FAIL`, pusty `Get-SuperviseStepReason` → `FAIL`, krok 14 po pominiętym 12 bierze parę kroku 12 (powód 12 albo `FAIL`); zajęte (`MediaStation is already running` :602, `port N is a cdpPort ...` :484) → `busy`; przypięte oczekiwania. Reguła D4 wiringu zostaje zielona. -- pliki spoza listy wpisu, znalezione spisem.
- [x] Próba ścisła (bez commitu): ustaw lokalnie `$script:StepReasonRequired = $true`, uruchom `tools/run-all-check-selftests.ps1` i self-testy zmienionych checków; oczekiwane: każdy check `PASS` w 5.1 i 7. Cofnij (`git checkout -- tools/MediaStation.Checks.psm1`), `git diff --stat` bez modułu. Czerwony check wraca do swojego commitu. -- dowód, że przełącznik nie czerwieni bramki.
- [x] `tools/MediaStation.Checks.psm1`, `tools/check-checks-module.ps1`, `tools/coverage-map.schema.md` -- C6 (ostatni commit kodu): `$script:StepReasonRequired = $true`; nowy opis (tryb włączony; wyłączony tylko jawnie, w przypadku bramki, żaden check go nie używa); `step-reason-mode-default` oczekuje `$true` (komunikat: `the default of StepReasonRequired is '<v>' (<type>), expected the bool True`); nowe przypadki `write-step-result-reason-default-on` (bez przełącznika i bez ustawienia `Write-StepResult` z pustym powodem przy `NOT-APPLICABLE` i `COULD-NOT-RUN` rzuca `Write-StepResult: the result <r> needs a reason ...` i nic nie drukuje) i `step-line-problems-reason-default-on` (`Get-StepLineProblems` bez przełącznika zgłasza 1 problem `... needs a reason ...` na linię `STEP 1 NOT-APPLICABLE` i na `STEP 1 COULD-NOT-RUN`); `write-step-result-reason-optional` zostaje przypadkiem ujemnym (3): `Set-StepReasonRequired $false` w `try`, `finally` przywraca `$true`, linie bez powodu drukowane; `write-step-result-forms` krok 5 z powodem (`STEP 5 COULD-NOT-RUN limit`); każdy `finally { Set-StepReasonRequired -Value $false }` przywraca `$true`; przypadek `write-step-result-require-reason-setting` sprawdza po `finally`, że tryb jest znowu włączony; komentarz :1639 i :1772 zgodny; schemat :120. -- verify (2), (3).
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- C7: Update w DW-450 (część linii bez powodu i tryb ścisły zamknięte przez 6.22) i w DW-452 (kopie `Write-MissingSteps` browserhosta i `check-release-package` zastąpione; zostają szew wyniku kroku, porządek po biegu i `Get-SuperviseStepReason` poza regułą). Format jak Update 6.3 (`ran on ALDER (B760 Pro RS/D4, Windows 11 Home)`). -- Pliki wpisu.
- [x] Plan -- zapisz w Implementation Notes: listę zmienionych miejsc i liczbę zmienionych wywołań na plik (spis AST z Verification), tabelę „tekst → wynik i powód” z faktycznymi miejscami, wyniki próby ścisłej, logi testów. -- verify (1), (6).

**Acceptance Criteria:**
- Given drzewo po C6, when `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i ta sama komenda w `powershell` 5.1, then exit 0, linie `CASE PASS step-reason-mode-default`, `CASE PASS write-step-result-reason-default-on`, `CASE PASS step-line-problems-reason-default-on`, `CASE PASS write-step-result-reason-optional`, `CASE PASS write-step-result-not-selected`, `CASE PASS browserhost-action-could-not-run`, `CASE PASS browserhost-reload-could-not-run`, a liczba linii `CASE` nie maleje względem bazy.
- Given drzewo po C6 z wartością domyślną cofniętą na `$false` (mutacja, cofnięta), when ta sama komenda, then czerwone są dokładnie `step-reason-mode-default`, `write-step-result-reason-default-on` i `step-line-problems-reason-default-on`.
- Given drzewo po C6, when `tools/run-all-check-selftests.ps1` (po `npm ci` i `npm run contracts` w `web/`), then `SELFTESTS PASS` dla 25 checków × 2 edycje i `node --test`.
- Given self-testy osk (przez `check-run-entries`), audio-tiles i home-s10, when każdy wybór parametrów z przypadków, then każdy krok niewybranego scenariusza, trybu albo celu ma `NOT-APPLICABLE not-selected`, a przypadek trybu wybranego, który nie startuje, ma powód przyczyny albo `FAIL` i żadnej linii `not-selected` w swoich krokach (mutacja: usunięcie `not-selected` z listy modułu czerwieni te self-testy).
- Given drzewo po C6, when spis AST z Verification, then 0 wywołań `Write-StepResult` ze stałym `-Result 'NOT-APPLICABLE'|'COULD-NOT-RUN'` i bez `-Reason` (albo z `-Reason ''`) w `tools/check-*.ps1`, `tools/check-netflix-dpad/*.ps1`, `tools/check-osk-netflix/*.ps1`.
- Given gałąź po C7, when `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 6.22` (raz, w tle, limit ≥ 45 min), then ostatnia linia `GATE PASS`, `DOTNET ... failed=0`, `MAP covered=33 live-only=252 gap=0` (`covered` nie mniej niż 33).

## Implementation Notes

Dev (bmad-build-auto, próba 1), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), 2026-12-12/13. Baza `db7213a8`. Commity (angielskie komunikaty, po ścieżkach):

| Commit | Zakres |
|---|---|
| `f85a59d7` C1 | `not-selected` na liście powodów, 4 wiersze `Get-StopReason`, przypadek `write-step-result-not-selected`, tabela `get-stop-reason-table` (23 teksty, 19 wierszy) |
| `0e3a5810` C2 | browserhost (action, adopt, cdp-reset, e2e, errors, reconnect, reload, restart, tracer), release-package, `Get-NoExeProblems` (`STEP <id> FAIL`) |
| `3ea7665b` C3 | dpad (`verdict.ps1`, `check-dpad-verdict.ps1`), pause, playback, screens, preflight, audio-tiles, przypadki playback |
| `ee414a70` C4 | osk-netflix (+ `foreground.ps1`), `check-run-entries`, home-s10 |
| `65364117` C5 | foreground-report, native-tracer, hotfix-driver, install, moonlight-host, moonlight-return, supervise, update |
| `dcd12334` C6 | `StepReasonRequired = $true`, opis, przypadki trybu, schemat |
| `8ce1923b` | przypadki `*-reason-default-on` przed pierwszym przełączeniem trybu (mutacja m1) |

**Reguła w lokalnych `Write-RunSteps` (C5 i wcześniej).** Krok z wynikiem `NOT-APPLICABLE` albo `COULD-NOT-RUN` bez powodu to `FAIL`. Krok bez znaku początku i bez `-Reason` to `FAIL`; z `-Reason` (`lock`, `busy`) to `COULD-NOT-RUN <powód>`. Krok, który zaczął i nie skończył, to `FAIL`. Parametr wyboru daje `NOT-APPLICABLE not-selected`: supervise 12 i 14 bez `-Netflix`, update G bez `-GitHub`, foreground-report krok 2 z `-NoSilentShellRaise`, osk niewybrany scenariusz, home-s10 drugi tryb i cel poza `-Targets` i `-SkipShellTop`, audio-tiles bez `-CrashRecovery`, e2e faza poza `-Phases`, dpad 15 bez `-EpisodePrompts`. Krok 14 supervise po pominiętym kroku 12 bierze parę kroku 12 (powód albo `FAIL`). Zajęty zasób (`MediaStation is already running`, port zajęty, `port N is a cdpPort ...`, mutex, Notepad) daje `COULD-NOT-RUN busy`.

**Tabela „tekst → wynik i powód” (po zmianie).** Miejsca podane funkcją; numery linii zmieniły się z planem.

| Tekst albo sytuacja | Miejsce | Wynik i powód |
|---|---|---|
| `the gate has N tile(s), so ...` | `Get-StopReason` (moduł), dpad, pause, playback | `NOT-APPLICABLE no-profile` |
| `a skip or next-episode button is showing ...`, `no title with N s left ...` | `Get-StopReason`, pause | `NOT-APPLICABLE busy` |
| `F1/F4/F5/M1: ... (foreground lock)` | `Get-StopReason`, osk | `COULD-NOT-RUN lock`; część `6c` z blokadą: `COULD-NOT-RUN lock` (`<id>:lock` w `Get-OskStepResults`, najpierw sprawdza się `<id>`) |
| część osk, której treść albo czas nie dał (`5b`, `6b`, `6d`, `7`, F5, M3) | `Get-OskStepResults` | `NOT-APPLICABLE busy` |
| stan treści w dpad 14, 15, 17, pause 5b, 7, 8, 8b, 9c2, playback 2-5, screens 6 | `verdict.ps1`, pause, playback, screens | `NOT-APPLICABLE busy` (propozycja `no-content` w Open) |
| konto bez bramki profili | dpad krok 2, screens krok 1 | `NOT-APPLICABLE no-profile` |
| niewybrany scenariusz, tryb, cel albo część | osk, home-s10, audio-tiles, e2e, supervise, update, foreground-report, dpad 15 | `NOT-APPLICABLE not-selected` |
| `stand-in requested` (strona, o którą prosiło wywołanie) | audio-tiles `Get-PassStepResult` | `NOT-APPLICABLE not-selected` |
| brak wejścia w oknie minimalizacji | browserhost action, reload | `COULD-NOT-RUN busy` |
| zasób zajęty przed biegiem | browserhost, e2e preflight, foreground-report, native-tracer, hotfix-driver, install, moonlight-host, moonlight-return, supervise, update | `COULD-NOT-RUN busy` |
| `lock` przed biegiem | wszystkie checki z `Stop-CouldNotRun` | `COULD-NOT-RUN lock` |
| brak pliku albo programu (`MediaStation.exe not found` i reszta wiersza planu), Edge, klient Moonlight, `elevation refused`, `no results of /search`, `M2: Ctrl+N ...`, `the profile gate ...`, `no pageHello` w supervise 12 i 14, krok 11 supervise bez wyniku | `Stop-CouldNotRun` bez `-StepReason`, `Get-StopReason` bez wiersza | `FAIL` |

**Spis AST po C6** (komenda z `## Verification`; wynik w `%TEMP%\mediastation-briefs\6.22-dev-census.txt`). 306 wywołań `Write-StepResult` w 29 plikach (`tools/check-*.ps1`, `tools/check-netflix-dpad/*.ps1`, `tools/check-osk-netflix/*.ps1`). `NO-REASON`: 0 w checkach; 3 trafienia, wszystkie w `tools/check-checks-module.ps1` (dwa w przypadku `write-step-result-reason-optional` z trybem wyłączonym w `try/finally`, jedno w przypadku ujemnym `write-step-result-require-reason-setting` po `finally`; numery linii z biegu przed commitem `8ce1923b`): to przypadki ujemne modułu, nie checki. `DYNAMIC` 278: wynik i powód idą ze słownika `$result`/`$why` lokalnego `Write-RunSteps` (powód: stała `lock`/`busy`/`not-selected` albo wiersz `Get-StopReason`, pusty powód daje `FAIL`), z `Write-UnfinishedSteps` albo z `Save-StepResult`. Wywołań z `DYNAMIC` na plik: audio-tiles 10, browserhost action 4, adopt 10, cdp-reset 6, e2e 7, errors 6, reconnect 5, reload 2, restart 8, tracer 7, checks-module 14, foreground-report 3, home-s10 9, hotfix-driver 9, install 8, moonlight-host 13, moonlight-return 6, native-tracer 7, dpad 20, pause 22, playback 7, preflight 5, screens 10, osk 38, release-package 6, shell-long-title 1, smoke 6, supervise 17, update 12.

**Linie diffu na plik (baza..HEAD, `git diff --numstat`).** Moduł +12 −5; check-checks-module +82 −28; audio-tiles +22 −21; action +15 −15; adopt +12 −18; cdp-reset +8 −11; e2e +36 −26; errors +10 −15; reconnect +11 −15; reload +15 −17; restart +10 −14; tracer +11 −15; dpad-verdict +12 −11; foreground-report +22 −16; home-s10 +26 −23; hotfix-driver +11 −9; install +9 −7; moonlight-host +9 −8; moonlight-return +12 −10; native-tracer +20 −15; `verdict.ps1` +8 −2; pause +8 −8; playback +2 −2; preflight +4 −4; screens +3 −3; osk +15 −7; `osk/foreground.ps1` +2 −0; release-package +8 −10; run-entries +11 −8; supervise +32 −23; update +17 −15; schemat +1 −1.

**Próba ścisła (bez commitu), po C5.** `$script:StepReasonRequired = $true` lokalnie, `pwsh -NoProfile -File tools/run-all-check-selftests.ps1 -OutputDir %TEMP%\mediastation-briefs\6.22-dev-strict`, log `%TEMP%\mediastation-briefs\6.22-dev-test-1.log`: `SELFTESTS PASS: 25 checks x 2 editions + node --test (5 files), 484.4 s (0 failed runs)`. `check-checks-module.ps1 -NoDesktop` z trybem ścisłym było czerwone tylko na `step-reason-mode-default` i wyjątku w `write-step-result-forms` (krok 5 bez powodu); oba naprawia C6 (log `6.22-dev-strict-module.log`). Zmiana trybu nie została cofnięta: jest treścią C6.

**Czerwone testy w trakcie.** C4: `check-run-entries` przypadek `osk-steps/web: a lock entry of another step does not reach a part` (log `6.22-dev-c4-check-osk-netflix-pwsh.log`); przyczyna: `<id>:lock` bez `<id>` dawało `COULD-NOT-RUN lock`; poprawka w `Get-OskStepResults` (najpierw `<id>`), potem `6.22-dev-c4b-*` zielone. Mutacja m1 przy pierwszym biegu dała 1 czerwony przypadek zamiast 3 (`finally` pierwszego przełączenia przywracał `$true`); przypadki `*-reason-default-on` przeniesione przed pierwsze przełączenie (commit `8ce1923b`).

**Mutacje po C6 (każda cofnięta, `git diff --stat` puste).** m1 (`StepReasonRequired = $false`): czerwone dokładnie `step-reason-mode-default`, `write-step-result-reason-default-on`, `step-line-problems-reason-default-on` (log `6.22-dev-mut-m1.log`). m2 (`not-selected` poza `$script:StepReasons`): moduł exit 1 (wyjątek `the reason 'not-selected' is not on the list` po `step-reason-mode-default`), osk exit 1 (41 `CASE FAIL`), audio-tiles exit 1 (wyjątek), home-s10 exit 1 (25 `CASE FAIL`) (logi `6.22-dev-mut-m2-*.log`). m3 (wiersz `a skip or next-episode button is showing` usunięty): `get-stop-reason-table` czerwony, pause `-SelfTest` exit 1, 2 `CASE FAIL` (logi `6.22-dev-mut-m3-*.log`).

**Moduł po C6.** `check-checks-module.ps1 -NoDesktop`: `pwsh` exit 0, 250 linii `CASE`; `powershell` 5.1 exit 0, 250 linii `CASE` (baza 246; logi `6.22-dev-c6b-module-pwsh.log`, `-powershell.log`). `CASE PASS` dla `step-reason-mode-default`, `write-step-result-reason-default-on`, `step-line-problems-reason-default-on`, `write-step-result-reason-optional`, `write-step-result-not-selected`, `browserhost-action-could-not-run`, `browserhost-reload-could-not-run`. `git grep -n "is accepted only while the mode" -- tools/MediaStation.Checks.psm1`: brak wyniku.

**Open (dla Initiative Leada).** Zob. `## Open`. Bez zmian względem planu: propozycje Winstona (`no-content`, `foreground-refused`, `no-hardware:moonlight-client`, `no-hardware:edge`, powód dla braku wyniku budowy), krok 15 dpad w mapie bez `-EpisodePrompts` (6.6 / mapa), `elevation refused`. Nowe: `check-foreground-report` przy `-NoSilentShellRaise` daje krok 2 `NOT-APPLICABLE not-selected`, choć wybór jest pośredni (liczba kroków z cichym podniesieniem jest faktem biegu); jeśli Winston to odrzuci, to `FAIL` jednej linii.

## Plan Change Log

## Review Triage Log

### 2026-12-13 — Review pass
- verdicts: 33 findings — high 0, medium 8, low 19, false 6, maybe-false 0
- lenses: Blind Hunter (14), Edge Case Hunter (6), Verification Gap (6), Intent Alignment (7 rozbieżności z raportu opisowego, po jednym wierszu). Diff: `%TEMP%\mediastation-briefs\6.22-dev-review.diff` (bez `_bmad-output`), baza `db7213a8`..`94947587`.
- findings:
  - `[low]` `[patch]` Blind Hunter 1: literówka `chnck` w `.SYNOPSIS` reconnect, restart, tracer — poprawione na `check`.
  - `[low]` `[reject]` Blind Hunter 2: `busy` dla stanu treści i czasu — intencja każe `busy` (tabela planu, „stan treści albo czasu”); propozycja `no-content` jest w Open.
  - `[false]` `[reject]` Blind Hunter 3: „prawdziwe porażki zmiękczone” w pause — wiersze `Get-StopReason` `a skip or next-episode button` i `no title with N s left` to wiersze tabeli planu (`NOT-APPLICABLE busy`); `FAIL` z 6.3 był stanem pośrednim, który plan zmienia.
  - `[low]` `[reject]` Blind Hunter 4: `not-selected` przy `-NoSilentShellRaise` — intencja wymienia `-NoSilentShellRaise` wśród parametrów wywołania; wątpliwość jest w Open.
  - `[false]` `[reject]` Blind Hunter 5: `STEP FAIL` obok `VERDICT could not run` — dozwolone przez decyzję 6.2 (Boundaries, „Always”).
  - `[false]` `[reject]` Blind Hunter 6: `COULD-NOT-RUN not-selected` przechodzi — zadanie C1 planu wymaga tego przypadku (`STEP 2 COULD-NOT-RUN not-selected`); lista powodów AD-22 jest płaska.
  - `[low]` `[reject]` Blind Hunter 7: brak statycznej straży przy włączeniu trybu — spis AST i próba ścisła są w Verification; plan zabrania przenosić liczby do testu; straż `busy-stop-wiring` dodana osobno (wiersz VG 1).
  - `[medium]` `[patch]` Blind Hunter 8: wyrażenie regularne `$preflightBusy` w e2e bez przypadku — wyniesione do `Test-PreflightBusy`, cztery przypadki `preflight busy: ...` przypinają teksty.
  - `[low]` `[patch]` Blind Hunter 9: znacznik `<id>:lock` bez testu okablowania — przypadek `wiring: every part that the foreground lock stopped has the lock marker` w `check-run-entries` (3 z 3); projekt znacznika bez zmian.
  - `[low]` `[reject]` Blind Hunter 10: powód `busy` nadawany po id kroku w `Write-RunSteps` pause, playback, screens — tabela planu każe `busy` dla każdej części tych checków; nowy krok `NOT-APPLICABLE` w nich to zmiana, która i tak dotyka tabeli; poprawka to refaktor.
  - `[low]` `[patch]` Blind Hunter 11: dwa komentarze niezgodne z kodem (`home-s10` „by mistake”, komentarz `step-reason-mode-default`) — poprawione.
  - `[low]` `[reject]` Blind Hunter 12: dokumentacja nie wszędzie (nagłówki, `AD-22`, linie >300 znaków) — schemat zmieniony; AD-22 należy do Winstona (Open); listy `PASS|FAIL|COULD-NOT-RUN` w nagłówkach są nadal prawdziwe jako lista słów wyniku.
  - `[false]` `[reject]` Blind Hunter 13: `window` w preflight dpad `FAIL` — wiersz planu: brak `appWindowAttached` (preflight `window`) → `FAIL`.
  - `[low]` `[reject]` Blind Hunter 14: brak przypadku mieszanej strony w audio-tiles `Get-PassStepResult` — kolejność wyboru pokrywają przypadki `both sides requested` i `no-hardware`; dodanie przypadku to nowa praca, nie poprawka.
  - `[medium]` `[patch]` Edge Case Hunter 1: `check-browserhost-adopt` zatrzymanie `$preflight` bez `-StepReason` — dodane `-StepReason 'busy'`.
  - `[medium]` `[patch]` Edge Case Hunter 2: nagłówek adopt mówi `busy` dla działającego MediaStation, a zatrzymanie nie miało powodu — ta sama przyczyna co wiersz 1, naprawione razem.
  - `[medium]` `[patch]` Edge Case Hunter 3: e2e, faza niewybrana przy zatrzymaniu preflightu dawała `FAIL` albo `busy` — `Write-SuiteSteps` daje fazie spoza `-Phases` `NOT-APPLICABLE not-selected` także po zatrzymaniu; dwa nowe przypadki `preflight ... with phases not selected`.
  - `[low]` `[reject]` Edge Case Hunter 4: `not-selected` z faktu biegu (`undecided`) — ten sam wątek co Blind Hunter 4.
  - `[low]` `[patch]` Edge Case Hunter 5: literówka `chnck` — naprawiona z wierszem Blind Hunter 1.
  - `[low]` `[reject]` Edge Case Hunter 6: nagłówki cdp-reset, errors, reload mówią `PASS|FAIL|COULD-NOT-RUN` — lista słów wyniku jest nadal prawdziwa; zero szkody.
  - `[medium]` `[patch]` Verification Gap 1: wycięcie `-StepReason 'busy'` z zatrzymania zasobu zajętego nie jest wykrywane — reguła `busy-stop-wiring` (AST, wszystkie `tools/check-*.ps1`) i przypadek mutacji `busy-stop-wiring-rule` (`check-native-tracer.ps1`).
  - `[medium]` `[patch]` Verification Gap 2: znaczniki `<id>:lock` w osk bez testu — przypadek okablowania w `check-run-entries` (próba: usunięcie znacznika w F4 daje czerwony przypadek, cofnięte).
  - `[low]` `[reject]` Verification Gap 3: supervise 11, 12, 14 i `catch` audio-tiles bez testu okablowania — `Write-RunSteps` ma przypadki dla każdej pary; wyrażenia są jednowierszowe; test okablowania to nowa praca, nie poprawka.
  - `[medium]` `[patch]` Verification Gap 4: `$preflightBusy` e2e bez testu — naprawione razem z Blind Hunter 8.
  - `[low]` `[patch]` Verification Gap 5: literówka `chnck` — naprawiona.
  - `[low]` `[reject]` Verification Gap 6: nagłówki z `PASS|FAIL|COULD-NOT-RUN` — jak Edge Case Hunter 6.
  - `[low]` `[reject]` Intent Alignment 1: oczekiwania intencji żyją na wydruku żywego biegu, a testy karmią funkcje sztucznymi faktami — to model testów tego repo przy wyłączonych żywych checkach; luki wskazane przez inne soczewki są załatane wierszami wyżej.
  - `[low]` `[reject]` Intent Alignment 2: reguła „po przyczynie” a „po warstwie wydruku” — jak Blind Hunter 10.
  - `[medium]` `[patch]` Intent Alignment 3: adopt, zatrzymanie `$preflight` bez `busy` — jak Edge Case Hunter 1.
  - `[low]` `[reject]` Intent Alignment 4: `not-selected` z faktu biegu — jak Blind Hunter 4.
  - `[false]` `[reject]` Intent Alignment 5: lokalne kopie reguły zamiast wywołań `Write-UnfinishedSteps` — Boundaries dopuszczają lokalną funkcję o tej samej semantyce („Always”, punkt 3).
  - `[low]` `[reject]` Intent Alignment 6: zmienione nazwy istniejących przypadków (audio-tiles, foreground-report, pause) — stare nazwy opisywały dawne zachowanie (`has no code`, `could not run`) i po zmianie byłyby fałszywe; żaden czytnik nie czyta tych nazw (bramka zielona, mapa `gap=0`); odstępstwo od Boundaries zapisane tu i w Auto Run Result.
  - `[false]` `[reject]` Intent Alignment 7: dodatkowe wiersze `Get-StopReason` i brak wiersza dla `no results of /search` — cztery wiersze są w tabeli planu; `no results of /search` ma zostać `FAIL`, co daje brak wiersza.

## Design Notes

**Spis na bazie (plan, ALDER, 2026-12-12; log `%TEMP%\mediastation-briefs\6.22-plan-test-1.log`).** Próba ścisła bez commitu: `$script:StepReasonRequired = $true` lokalnie, `pwsh -File tools/run-all-check-selftests.ps1 -OutputDir %TEMP%\mediastation-briefs\6.22-plan-exp`, potem `pwsh -File tools/check-checks-module.ps1 -NoDesktop`; moduł cofnięty (`git checkout`). Wynik: `SELFTESTS FAIL`, czerwone 23 checki w obu edycjach (audio-tiles, browserhost-adopt, -cdp-reset, -e2e, -errors, -reconnect, -restart, -tracer, foreground-report, home-s10, hotfix-driver, install, moonlight-host, moonlight-return, native-tracer, netflix-dpad, netflix-pause, netflix-preflight, netflix-screens, osk-netflix, release-package, supervise, update); zielone smoke i shell-long-title. `node --test` czerwony tylko przez brak `web/node_modules` w nowym worktree (`vitest not found ... run npm ci in web/`), nie przez ten wpis. `check-checks-module.ps1 -NoDesktop`: exit 1 po 98 liniach `CASE` (czerwone `home-s10-inject-refusal`, `step-reason-mode-default`; potem wyjątek w `write-step-result-forms`, reszta nie biegła). `check-browserhost-action` i `-reload` nie mają `-SelfTest`: ich linie sprawdza `Get-NoExeProblems`. Statyczny spis (dwa przeglądy plików) dał miejsca z Code Map; liczby wywołań na plik zapisuje dev po zmianie.

**Reguła i tabela „tekst → wynik i powód”** (decyzja 2026-12-12 (auto), plan 6.22, na regule wpisu i AD-22):

| Tekst albo sytuacja | Miejsca | Dziś | Po 6.22 |
|---|---|---|---|
| krok scenariusza, trybu, celu albo części wywołania, której parametry nie wybrały | osk :413; audio-tiles `$stepsNotApplicable`; home-s10 :754, :755, :756-758 (bez `needs-person`); e2e faza spoza `-Phases`; supervise 12 i 14 bez `-Netflix` (także `not requested (-Netflix)` z `Get-SuperviseStepReason`); update G bez `-GitHub`; foreground-report 2 z `-NoSilentShellRaise`; dpad 15 bez `-EpisodePrompts` | `NOT-APPLICABLE` / `COULD-NOT-RUN` bez powodu | `NOT-APPLICABLE not-selected` |
| `stand-in requested`: strona, dla której wywołanie poprosiło o zastępnik | audio-tiles `Get-PassStepResult` :463 | `NOT-APPLICABLE` bez powodu | `NOT-APPLICABLE not-selected` (prawdziwej strony wywołanie nie wybrało); ten sam tekst ze strony bez żądania zostaje `FAIL` (:745) |
| cel pominięty przez `-InjectHome` | home-s10 :756-758 | `NOT-APPLICABLE needs-person` | bez zmian |
| `the gate has N tile(s), so ...` | dpad steps-01-02 :98, pause :2025, playback :380 | `FAIL` (6.2/6.3) | `NOT-APPLICABLE no-profile` (wiersz modułu) |
| konto bez bramki profili | dpad krok 2 (`NoGate`), screens krok 1 :749 | `NOT-APPLICABLE` bez powodu | `NOT-APPLICABLE no-profile` |
| `a skip or next-episode button is showing ...`, `no title with N s left ...` | pause :2210, :2583, :2604, :2667, :2518 | `FAIL` (6.3) | `NOT-APPLICABLE busy` (wiersze modułu); propozycja `no-content` |
| stan treści albo czasu, którego check nie wybiera (część nie biegła): brak karty postępu, brak epizodu albo filmu, brak przerwy w oknie, wideo grywalne przed klawiszem, brak powrotu w czasie, luka podpowiedzi, Netflix pokazał bramkę zamiast logowania | dpad 14, 15 (z `-EpisodePrompts` i luką), 17 (`LoginGap`); pause 5b, 7, 8, 8b, 9c2; playback 2-5; screens 6; osk 5b, 6b, 6d, 4 reopen, F5 (:628, :657), M3 | `NOT-APPLICABLE` bez powodu | `NOT-APPLICABLE busy`; propozycja `no-content` |
| tekst z `(foreground lock)` (zatrzymanie albo część) | osk F1 :403, F4 :606, F5 :705, M1 :249 (zatrzymania, wiersz modułu); 6c :2347, F4 :556, F5 :639 (części) | zatrzymanie `FAIL` (6.3), część `NOT-APPLICABLE` bez powodu | `COULD-NOT-RUN lock`; propozycja `foreground-refused` |
| brak wejścia w oknie minimalizacji / żaden przebieg nie trafił w okno | browserhost-action :465, reload :431, :508 | `COULD-NOT-RUN` bez powodu | `COULD-NOT-RUN busy`; propozycja `no-content` |
| zasób zajęty przed biegiem: `MediaStation is already running`, `[Pp]ort N is already listening`, `A browser already holds ...`, `something listens on port`, `port N is a cdpPort in the apps.json of the user` | browserhost (action, adopt, errors, reconnect, reload, restart, tracer), e2e preflight, foreground-report :602, hotfix-driver :484 | `COULD-NOT-RUN` bez powodu | `COULD-NOT-RUN busy` |
| brak pliku albo programu, którego wymaga check: `MediaStation.exe not found`, `no page\runtime.js`, `no sample driver` / manifest, `apps.json` / `input.json does not exist`, osierocony backup, `input.json has no key`, `start URL unreachable`, `msedge.exe not found`, `Edge is not installed` (także supervise 10 i 12), `Moonlight.exe not found`, `no moonlight entry ...`, `the Moonlight client was not found`, `dotnet is not on the PATH`, `no zip`, zła `-Version`, `the stand-in did not build`, `dotnet publish failed` | browserhost, e2e, release-package, foreground-report, native-tracer, hotfix-driver, moonlight-host, moonlight-return, osk (już `FAIL`), audio-tiles (już `FAIL`) | `COULD-NOT-RUN` bez powodu albo `FAIL` | `FAIL` (decyzja 6.2/6.3: brak `-StepReason` → `FAIL`); propozycje `no-hardware:moonlight-client`, `no-hardware:edge` |
| porażka produktu albo nieoczekiwany stan: `expected one MediaStation process`, `expected one connection`, `expected one page target`, `elevation refused`, `the elevated step wrote no result`, `trap`, brak `appWindowAttached` (preflight `window`), `the profile could not be copied`, `no pageHello` (supervise 12, 14), krok 11 supervise bez wyniku, odmowa `-InjectHome` z obcym celem (home-s10 :1934, :760), `no results of /search`, `M2: Ctrl+N opened no empty field`, `the profile gate is still showing ...`, `no progress-card on /browse ...`, `no card with a jbv`, `the video does not play ...` | cdp-reset, preflight, supervise, home-s10, osk, pause, playback, screens, audio-tiles | `COULD-NOT-RUN` / `NOT-APPLICABLE` bez powodu albo `FAIL` | `FAIL` |
| kroki bez wyniku po przerwie albo po zatrzymaniu bez powodu (krok w toku i kroki po nim) | koniec biegu każdego checku z lokalnym `Write-MissingSteps` / `Write-RunSteps`; cdp-reset 4-6; e2e fazy po końcu i `requirements`; home-s10 :765; release-package :307 | `COULD-NOT-RUN` bez powodu | `FAIL`; z powodem z listy `COULD-NOT-RUN <powód>` (semantyka `Write-UnfinishedSteps`) |
| krok 14 supervise po pominiętym kroku 12 (`step 12 did not run ...: <skip>`) | supervise :2824 | `NOT-APPLICABLE` bez powodu | ta sama para co krok 12 (`not-selected`, powód z listy) albo `FAIL` |

**Nowe wiersze `Get-StopReason`** (po wierszach dzisiejszych, przed `FAIL` produktu nie ma kolizji):
`@{ Pattern = '^the gate has [0-9]+ tiles?, so '; Result = 'NOT-APPLICABLE'; Reason = 'no-profile' }`,
`@{ Prefix = 'a skip or next-episode button is showing'; Result = 'NOT-APPLICABLE'; Reason = 'busy' }`,
`@{ Pattern = '^no title with [0-9]+ s left '; Result = 'NOT-APPLICABLE'; Reason = 'busy' }`,
`@{ Pattern = '^(F1|F4|F5|M1): .*\(foreground lock\)'; Result = 'COULD-NOT-RUN'; Reason = 'lock' }`.
Wiersz `Prefix` wchodzi do reguły R2 `stop-reason-copies`: żaden check nie może mieć `.StartsWith('a skip or next-episode button is showing ...')`; sprawdź regułę po C1 (dziś pause porównuje tekst, nie `StartsWith`). Części osk z `(foreground lock)` dostają `lock` przez ten sam test tekstu (np. `-cmatch '\(foreground lock\)'`) albo przez `Get-StopReason`, gdy wzór pasuje; inne części osk `busy`.

**Dlaczego `MediaStation.exe not found` daje `FAIL`, a nie linię z powodem (odstępstwo od wskazówki (e) wpisu).** Żaden powód listy nie opisuje brakującego wyniku budowy, a 6.2 i 6.3 dały już `FAIL` temu samemu tekstowi w dpad, osk, smoke, pause, screens i playback. Jeden tekst ma jeden wynik we wszystkich checkach; `Get-NoExeProblems` oczekuje więc `STEP <id> FAIL`. Nazwy przypadków zostają.

**Dlaczego brak klienta Moonlight i brak Edge zostają `FAIL`.** AD-22 („Krok trybu, który nie biegnie”) pozwala na `no-hardware:<rodzaj>` dla trybu bez klienta Moonlight, ale 6.3 dał `FAIL` w osk, a 6.2 w audio-tiles. Zmiana jednego checku rozjechałaby teksty; zmiana czterech to decyzja dla Winstona (Open). Edge jest częścią produktu na każdej maszynie, więc jego brak to zepsute środowisko.

**`busy` dla stanu treści i czasu.** Wpis każe `busy` dla dwóch tekstów stanu treści; ta sama rodzina (check nie wybiera treści konta ani chwili, w której zdarzenie trafi w okno) dostaje ten sam powód, a słowo wyniku zostaje jak dziś (`NOT-APPLICABLE` części, `COULD-NOT-RUN` browserhosta). `FAIL` dawałby czerwony żywy bieg przy każdym koncie bez karty postępu. Każde takie miejsce jest w Open z propozycją `no-content`.

**Kolejność commitów** (ticket jest duży; jeśli sesja Dev się skończy, następna zaczyna od ostatniego commitu): C1 moduł (`not-selected`, wiersze) i jego przypadki → C2 browserhost, e2e, release-package, `Get-NoExeProblems` → C3 netflix (dpad, pause, playback, screens, preflight) i audio-tiles → C4 osk, `check-run-entries`, home-s10 → C5 foreground-report, native-tracer, hotfix-driver, install, moonlight-host, moonlight-return, supervise, update → próba ścisła (bez commitu) → C6 tryb domyślny `$true`, przypadki trybu, schemat → bramka → C7 `deferred-work.md` i zapis planu. Po C1-C5 tryb jest wyłączony, więc każdy commit zostawia bramkę zieloną. Przed C6 próba ścisła musi dać `SELFTESTS PASS`; bez tego C6 nie powstaje, a sesja oddaje `blocked` z listą czerwonych checków.

**Przykład wzoru dla lokalnego `Write-RunSteps` (C5).**
```powershell
# done steps keep their result; the rest goes through the module rule
$unfinished = @($Steps | Where-Object { -not $Ledger.Contains($_) -and -not $notSelected.Contains($_) })
foreach ($id in $notSelected) { Write-StepResult -Id $id -Result 'NOT-APPLICABLE' -Reason 'not-selected' -Ledger $Ledger }
Write-UnfinishedSteps -Steps $unfinished -Ledger $Ledger -InProgress $inProgress -Reason $Reason
```
Strażnik L0 (`tools/test-coverage-map.ps1:1148`) chce stałego `Write-StepResult -Id '<krok>'` dla każdego kroku w checku: istniejące wywołania ze stałym `-Id` zostają.

## Verification

**Commands:**
- `npm ci` i `npm run contracts` w `web/` (raz, przed pierwszym runnerem) -- expected: exit 0 (bez tego `node --test` jest czerwony na `vitest not found`).
- Po każdym commicie C1-C5: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/<check>.ps1 -SelfTest` i `pwsh -NoProfile -File tools/<check>.ps1 -SelfTest` dla każdego zmienionego checku z `-SelfTest`; `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- expected: exit 0.
- Próba ścisła (bez commitu): lokalnie `$script:StepReasonRequired = $true`, `pwsh -NoProfile -File tools/run-all-check-selftests.ps1 -OutputDir $env:TEMP\mediastation-briefs\6.22-dev-strict` > log, potem `git checkout -- tools/MediaStation.Checks.psm1` -- expected: `SELFTESTS PASS`; `git diff --stat` nie pokazuje modułu.
- Po C6: `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` -- expected: exit 0, linie `CASE PASS` z Acceptance Criteria, liczba linii `CASE` nie mniejsza niż na bazie (zapisz obie liczby).
- Po C6: `pwsh -NoProfile -File tools/run-all-check-selftests.ps1 -OutputDir $env:TEMP\mediastation-briefs\6.22-dev-selftests` -- expected: `SELFTESTS PASS`.
- Mutacje po C6 (każda cofnięta, `git diff --stat` po cofnięciu): (m1) `$script:StepReasonRequired = $false` → czerwone dokładnie `step-reason-mode-default`, `write-step-result-reason-default-on`, `step-line-problems-reason-default-on`; (m2) `not-selected` usunięty z `$script:StepReasons` → czerwone `write-step-result-not-selected` i self-testy osk (przez `check-netflix-dpad -SelfTest`/`check-osk-netflix -SelfTest`), audio-tiles, home-s10; (m3) jeden wiersz `busy` z `Get-StopReason` usunięty → czerwony przypadek tabeli i self-test pause.
- Spis AST po C6 (zapisz wynik i liczby w Implementation Notes):
  ```powershell
  $files = @(Get-ChildItem tools -Filter 'check-*.ps1') + @(Get-ChildItem tools/check-netflix-dpad, tools/check-osk-netflix -Filter '*.ps1')
  foreach ($f in $files) {
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($f.FullName, [ref]$null, [ref]$null)
    foreach ($c in $ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ceq 'Write-StepResult' }, $true)) {
      $e = @($c.CommandElements); $res = $null; $rea = $null
      for ($i = 1; $i -lt $e.Count - 1; $i++) { if ($e[$i] -is [System.Management.Automation.Language.CommandParameterAst]) { if ($e[$i].ParameterName -ceq 'Result') { $res = $e[$i + 1] }; if ($e[$i].ParameterName -ceq 'Reason') { $rea = $e[$i + 1] } } }
      $const = $res -is [System.Management.Automation.Language.StringConstantExpressionAst]
      $noRea = $null -eq $rea -or ($rea -is [System.Management.Automation.Language.StringConstantExpressionAst] -and $rea.Value.Length -eq 0)
      if ($const -and @('NOT-APPLICABLE', 'COULD-NOT-RUN') -ccontains $res.Value -and $noRea) { 'NO-REASON {0}:{1}' -f $f.Name, $c.Extent.StartLineNumber }
      elseif (-not $const) { 'DYNAMIC {0}:{1}' -f $f.Name, $c.Extent.StartLineNumber }
    }
  }
  ```
  -- expected: 0 linii `NO-REASON`; dla każdej linii `DYNAMIC` w Implementation Notes jedno zdanie, skąd pochodzi powód (słownik z `Get-StopReason`, `not-selected`, `Write-UnfinishedSteps`, stała).
- `git grep -n "is accepted only while the mode" -- tools/MediaStation.Checks.psm1` -- expected: brak wyniku (opis „puste dozwolone” usunięty).
- Bramka raz po C7: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 6.22` w tle, limit ≥ 45 min (ok. 1200 s na ALDER plus czekanie na mutex), cały wynik do `%TEMP%\mediastation-briefs\6.22-dev-test-<k>.log` -- expected: ostatnia linia `GATE PASS`; `DOTNET passed=<n> failed=0` (bramka biegnie z `--filter "Category!=Desktop"`); `MAP covered=33 live-only=252 gap=0` (`covered` ≥ 33); zapisz w planie liczby linii `DOTNET`, `RUNNER`, `MAP`.
- `dotnet test --filter "Category!=Desktop"` biegnie w bramce; osobno tylko po zmianie kodu .NET (ten wpis go nie zmienia).

**Live (not-applicable: live checks off):**
- Żywy bieg każdego zmienionego checku na ALDER albo UM760 (`tools/check-*.ps1` bez `-SelfTest`), który pokazałby nowe linie `STEP` na prawdziwym koncie i pulpicie: `not-applicable`, powód `live checks off`. Dowodem są self-testy, próba ścisła, spis AST i bramka.
- Przypadki pulpitu `check-checks-module.ps1` (bez `-NoDesktop`) i testy `Category=Desktop`: `not-applicable`, powód `live checks off`.

### Verification records (dev, ALDER, 2026-12-13)

- Self-testy po C2-C5 i po poprawkach przeglądu: `check-*.ps1 -SelfTest` w `pwsh` i `powershell` (5.1) dla każdego zmienionego checku, exit 0. Po poprawkach przeglądu (commit `e49a4bf3`): adopt 84, reconnect 6, restart 6, tracer 6, e2e 59, home-s10 117, osk-netflix 321, netflix-dpad 518 przypadków, exit 0 w obu edycjach (`6.22-rev-summary.txt`).
- `check-checks-module.ps1 -NoDesktop`: exit 0 w `pwsh` i `powershell`, 252 linie `CASE` w obu (po poprawkach przeglądu).
- Próba ścisła: `SELFTESTS PASS` (`6.22-dev-test-1.log`), moduł cofnięty.
- Spis AST: 0 linii `NO-REASON`; linie `DYNAMIC` opisane w Implementation Notes.
- Mutacje m1, m2, m3: czerwone jak w planie, każda cofnięta, `git diff --stat` czysty (logi `6.22-dev-mut-m*.log`).
- Bramka 1 na drzewie `94947587`: `GATE PASS` (`6.22-dev-test-2.log`). Bramka 2 na drzewie końcowym `16cded98` (po poprawkach przeglądu; poprawki dotykają checków, przypadków i dokumentu): `GATE PASS`, 1202 s (`6.22-dev-test-3.log`).
  - `DOTNET passed=6417 failed=0 skipped=0 desktopExcluded=110`
  - `RUNNER dotnet passed=3807`, `vitest passed=2476`, `vitest-edge passed=112`, `node passed=131`, `selftest passed=5224`, `check passed=1516 skipped=16`, wszystkie `failed=0`
  - `MAP covered=33 live-only=252 gap=0`
- Brama biegła dwa razy (raz przed przeglądem, raz po), bo poprawki przeglądu zmieniły kod testów po pierwszym przebiegu.
- Żywe pozycje: `not-applicable`, powód `live checks off`.

### Merge of master 2026-12-13

Dev, bieg 2 (scalenie `master`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), 2026-12-13. Baza `db7213a8` (`git merge-base --is-ancestor db7213a8 HEAD`: exit 0). Epika odesłała zbudowany ticket, bo `master` nie scalał się bez konfliktu w `deferred-work.md`.

**Scalenie 1: `master` (`105f5993`) → commit `78eff2bf`.**
- Konflikt był w jednym pliku: `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (lista w `%TEMP%\mediastation-briefs\6.22-dev-2-conflicts.txt`). Oba boki dopisywały wpisy na końcu pliku.
- Rozwiązanie: oba bloki zostają. Najpierw wpisy gałęzi `DW-NEW-6.22-1..5` (symbole zastępcze bez numerów, treść bez zmian), po pustej linii wpisy mastera `DW-493` i `DW-494` (bez zmian). Usunięte tylko znaczniki konfliktu i linia bazy `||||||| db7213a8`. Pozostałe zmiany mastera w tym pliku (dopiski `Update 2026-12-12` i status `DW-416` z backlog-37) scaliły się same.
- Kontrola przed commitem: `git diff --name-only --diff-filter=U` puste (po `git add`), `git diff --check` puste, `git grep` znaczników w tym pliku puste. Plik ma końcówki LF przed i po (`git ls-files --eol`: `i/lf w/lf`), brak znaków CR.
- Przegląd nie biegł: jedyny plik z konfliktem leży w `_bmad-output/`. Master dołożył też, bez konfliktu, zmiany spoza `_bmad-output/` (backlog-37: `tools/run-gates.ps1`, `.github/workflows/ci.yml` i `release.yml`, `docs/release.md`, cztery pliki testów .NET w `tests/MediaStation.Core.Tests`). Żadna z nich nie dotyka plików ticketu 6.22 (`tools/check-*`, `tools/MediaStation.Checks.psm1`).

**Scalenie 2: `master` `0b997dbb` (tylko AD-21 i AD-22 w `architecture-mediastation.md`) → commit `6ed154bf`.** Bez konfliktu, 1 plik (`_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`, 14 dodanych i 5 usuniętych linii). `git rev-parse master` = `0b997dbb7d05a7a8241adebf6c5bfb75da340f2d`. Nowych powodów AD-22 (`no-content`, `foreground-refused`, brak builda) 6.22 nie dodaje i nie zmienia kodu checków: bierze je ticket 6.23. `DW-NEW-6.22-1` i `-5` zostają bez zmian. Przegląd nie biegł z tego samego powodu (tylko `_bmad-output/`).

**Komendy** (logi `%TEMP%\mediastation-briefs\6.22-dev-2-test-<k>.log`, skrypt `6.22-dev-2-run.ps1`, wyniki `6.22-dev-2-results.txt`). Wszystkie biegły raz, na drzewie scalenia 1 (`78eff2bf`); scalenie 2 zmienia tylko plik architektury, więc nie wpływa na te wyniki. Bramka (`tools/run-gates.ps1`) nie biegła, bo biegnie ją Epic Lead na scalonym drzewie.
- k=1: `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` — exit 0, 252 linie `CASE` (baza 252).
- k=2: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` — exit 0, 252 linie `CASE` (baza 252).
- k=3: `pwsh -NoProfile -File tools/run-all-check-selftests.ps1 -OutputDir ...6.22-dev-2-selftests` — exit 0, `SELFTESTS PASS: 25 checks x 2 editions + node --test (5 files), 484.1 s (0 failed runs)`. Tryb ścisły jest od C6 domyślny, więc to jest też próba ścisła.
- k=4: `dotnet test --filter "Category!=Desktop"` — exit 0, `total: 6439`, `succeeded: 6439`, `failed: 0`, `skipped: 0`. To objęło testy .NET z backlog-37 z mastera.
- Spis AST (komenda z `## Verification`, bez logu pliku): 3 trafienia `NO-REASON`, wszystkie w `tools/check-checks-module.ps1` (przypadki ujemne modułu, jak w Implementation Notes), 278 `DYNAMIC`, 50 plików. To samo co przed scaleniem; `tools/check-checks-module.ps1` nie zmienił się w scaleniu (`git diff --stat` puste).
- `git grep -n "is accepted only while the mode" -- tools/MediaStation.Checks.psm1`: brak wyniku (exit 1), zgodnie z oczekiwaniem.
- Nie biegły: `npm ci` i `npm run contracts` (żadne polecenie z listy powyżej nie czyta `web/`), mutacje m1–m3 (zmieniają moduł `MediaStation.Checks.psm1`, którego scalenie nie dotknęło; wynik z 2026-12-13 stoi) i bramka (patrz wyżej). Żywe pozycje: `not-applicable`, powód `live checks off`.

## Open

- Dla Winstona (przez Initiative Leada, zmiana AD-22): `no-content` (dziś `busy`: stan treści i czasu, lista w tabeli), `foreground-refused` (dziś `lock` dla tekstów `(foreground lock)`; `lock` znaczy `foreground.lock` skryptu), `no-hardware:moonlight-client` (dziś `FAIL` w osk, audio-tiles, moonlight-host, moonlight-return; AD-22 dopuszcza ten wzór dla trybu bez klienta), `no-hardware:edge` (dziś `FAIL`), powód dla brakującego wyniku budowy (`MediaStation.exe not found`, dziś `FAIL`).
- Dla 6.6 / mapy: `check-netflix-dpad#15` ma w mapie `run` `tools/check-netflix-dpad.ps1` bez `-EpisodePrompts`, więc po 6.22 krok 15 w tym wywołaniu ma `not-selected`, a reguła 6.6 da pozycji `fail` (błąd mapy). Poprawka mapy (`run` z `-EpisodePrompts -IntroEpisodeId`, albo `needsPerson`) nie należy do 6.22 (pozycje mapy bez zmian).
- Tekst `elevation refused` (cdp-reset) daje `FAIL`; jeśli Winston uzna odmowę UAC za `needs-person`, to zmiana jednej linii.

## Auto Run Result

Dev stage (bmad-build-auto, route `full`, review `thorough`), ran on ALDER (B760 Pro RS/D4), 2026-12-13, base `db7213a8`. Status: built.

**Summary.** The mandatory reason is on by default: `$script:StepReasonRequired = $true` in `tools/MediaStation.Checks.psm1`. NOT-APPLICABLE and COULD-NOT-RUN with an empty reason are now FAIL. 29 check files (and the module) now give every such step a reason: `not-selected` for steps the parameters left out, `busy`, `lock`, `no-profile` from `Get-StopReason` rows, and `Write-UnfinishedSteps`. Commits: C1 `f85a59d7`, C2 `0e3a5810`, C3 `3ea7665b`, C4 `ee414a70`, C5 `65364117`, C6 `dcd12334`, `8ce1923b` (default-on cases ahead of the first mode switch), `94947587` (notes, DW-450 and DW-452 updates), review patches `e49a4bf3`, triage log `16cded98`.

**Files changed.** `tools/MediaStation.Checks.psm1`, `tools/check-checks-module.ps1`, 29 `tools/check-*.ps1` and `tools/check-netflix-dpad`, `tools/check-osk-netflix` files, `tools/check-run-entries.ps1`, `tools/coverage-map.schema.md`, `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (DW-450 done, DW-452 open), this plan.

**Review.** Thorough, four lenses, one pass: 33 findings, high 0, medium 8, low 19, false 6. Patched: 8 medium and 5 low (busy stop reasons in adopt and e2e, `not-selected` for unselected e2e phases, wiring guards `busy-stop-wiring` and the `:lock` marker case, a typo, stale comments). Rejected: the rest, each with a reason in the Triage Log. Deferred: none; no `DW-NEW-6.22-<k>` entries.

**Follow-up review recommended: yes.** Eight patched medium entries passed the limit of two. Patches are test, wiring and comment changes; each has a red case or a self-test behind it.

**Verification.** See "Verification records": self-tests green in both editions, module 252 cases green, strict probe `SELFTESTS PASS`, AST census 0 `NO-REASON`, three mutations red, gate `GATE PASS` twice (final tree `16cded98`), `DOTNET passed=6417 failed=0`, `MAP covered=33 live-only=252 gap=0`. Live items: not-applicable, `live checks off`.

**Residual risks.** A live-only path that no self-test reaches can still throw on a real run; the AST census found none. Proposals for new reasons and the map fix for dpad step 15 are under Open. Renamed self-test case names (audio-tiles, foreground-report, pause) are a known departure from Boundaries.

## Independent review

Etap Review (bmad-review), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), 2026-12-13, baza `db7213a8`. Przegląd niezależny: Review Triage Log tego planu nie był wejściem. Lenses: adversarial (15 ustaleń), edge-case-hunter (12), verification-gap (7); razem 34, po złączeniu nakładek 20 tematów. Diff: `%TEMP%\mediastation-briefs\6.22-review-diff.patch` (bez `_bmad-output`).

### Triage

**patch (4):**
- verification-gap 1: reguła `stop-reason-copies` (`Get-StopRuleCopies`) czytała tylko stały `NOT-APPLICABLE` bez powodu; stały `COULD-NOT-RUN` bez powodu (np. `check-browserhost-action.ps1`, `-reload.ps1`, bez `-SelfTest`) rzuciłby wyjątek w żywym biegu. Teraz czyta oba wyniki; mutacja R4. Commit `3c7a18cf`.
- verification-gap 2, adversarial 10, edge-case 10: reguła `busy-stop-wiring` nie czytała folderów `check-netflix-dpad` i `check-osk-netflix` (preflight w `foreground.ps1`, `moonlight-ui.ps1`), tekstów `is in use;` (profil Netflix w 6 checkach) i `is a cdpPort`, a `-StepReason` czytała z tekstu źródła. Teraz czyta oba foldery (próg 30 plików), oba teksty i wartość stałej; mutacja B2. Próba w pamięci: usunięcie `-StepReason 'busy'` w `foreground.ps1`, `check-smoke.ps1`, `check-netflix-pause.ps1` daje po 1 problemie, tekst czysty 0. Commit `3c7a18cf`.
- edge-case 4: ten sam stop „port is a cdpPort in the apps.json of the user” daje `COULD-NOT-RUN busy` w `check-hotfix-driver.ps1` i FAIL w `check-smoke.ps1`. Smoke dostał `-StepReason 'busy'`. Commit `3c7a18cf`.
- edge-case 1 i 12: komentarz kroku 14 w `check-supervise.ps1` mówił tylko o kroku 12, który nie biegł; po FAIL kroku 12 krok 14 też jest FAIL. Komentarz nazywa teraz ten przypadek (zachowanie bez zmian, zgodne z regułą „brak powodu → FAIL”). Commit `3c7a18cf`.

**defer (5, w `deferred-work.md`):**
- DW-NEW-6.22-1 (medium): kody `lock`, `busy`, `not-selected`, `no-profile` poza znaczeniem AD-22 (adversarial 3, 4, 5, 7, 8; edge-case 3, 8, 9, 11; verification-gap 7). Wymaga decyzji AD-22 (Winston); część propozycji jest już w Open.
- DW-NEW-6.22-2 (low): stop NOT-APPLICABLE daje krokom po nim COULD-NOT-RUN (adversarial 6, edge-case 2).
- DW-NEW-6.22-3 (medium): `Write-StepResult` rzuca wyjątek zamiast FAIL na dynamicznym NA/CNR bez powodu (adversarial 12).
- DW-NEW-6.22-4 (low): luki testów: prawdziwe teksty stopów przez `Get-StopReason`, `$h2Code` supervise, catch audio-tiles, teksty preflightu e2e, stop z tekstem w zmiennej (verification-gap 3, 4, 5, 6; reszta verification-gap 2, edge-case 10).
- DW-NEW-6.22-5 (low): stopy środowiska i sprzętu dają FAIL (adversarial 9; edge-case 5, 6, 7).

**reject (6):**
- adversarial 1 (STEP FAIL obok `VERDICT PASS` w supervise): Boundaries „Always”: kod wyjścia i `VERDICT` bez zmian, zmieniają się tylko linie STEP (decyzja 6.2).
- adversarial 2 (krok 11 FAIL obok `VERDICT could not run`): ta sama decyzja 6.2; Boundaries dopuszczają STEP FAIL obok `could not run`.
- adversarial 11 (`isolation` FAIL w preflight e2e z innym tekstem niż busy): reguła ticketu „brak pasującego powodu → FAIL” (I/O matrix); nowe powody idą przez DW-NEW-6.22-5.
- adversarial 13 (kolejność przypadków default-on): przypadki stoją przed pierwszym przełączeniem trybu (`8ce1923b`), a mutacja m1 (`$false`) robi je czerwonymi; nic więcej nie trzeba.
- adversarial 14 (audio-tiles: zastępca jednej strony daje cały krok `not-selected`): wynik NOT-APPLICABLE dla zastępcy był przed 6.22; 6.22 dodaje tylko powód.
- adversarial 15 (czytniki starych linii STEP): narzędzia czytają linie biegu, który same uruchomiły; nie ma czytnika archiwum STEP w `tools/`.

### Verification (Review, ALDER)

- `check-checks-module.ps1 -NoDesktop`: `pwsh` exit 0, 252 linie `CASE`, 0 `CASE FAIL` (`6.22-review-test-1.log`); `powershell` 5.1 exit 0, 252 / 0 (`6.22-review-test-2.log`). `busy-stop-wiring`, `busy-stop-wiring-rule`, `stop-reason-copies`, `stop-reason-copies-rule`: PASS w obu.
- `check-smoke.ps1 -SelfTest`: exit 0 w obu edycjach, „All self-test cases passed.” (`6.22-review-test-3.log`, `-4.log`).
- `check-supervise.ps1 -SelfTest`: exit 0 w obu edycjach, `SELFTEST PASS: 328 cases` (`6.22-review-test-5.log`, `-6.log`).
- `run-gates.ps1 -SelfTest`: `powershell` 5.1 exit 0, `SELFTEST PASS (52 cases)` (`6.22-review-gate-selftest-ps51.log`); `pwsh` exit 0, `SELFTEST PASS (52 cases)` (`6.22-review-gate-selftest-pwsh.log`).
- Bramka raz, `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 6.22-review` na drzewie `3c7a18cf` (zmiany kodu przeglądu; potem tylko dokumenty): exit 0, ostatnia linia `GATE PASS` (`6.22-review-merge-gate.log`). `DOTNET passed=6417 failed=0 skipped=0 desktopExcluded=110`; `RUNNER dotnet passed=3807`, `vitest passed=2476`, `vitest-edge passed=112`, `node passed=131`, `selftest passed=5224`, `check passed=1516 skipped=16`, wszystkie `failed=0`; `MAP covered=33 live-only=252 gap=0`. Brak czerwonych testów.
- Żywe pozycje i przypadki Desktop: `not-applicable`, powód `live checks off`.
