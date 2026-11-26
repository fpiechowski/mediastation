---
title: 'Hotfix drivera: podmiana pliku w page/ bieżącej wersji i „Uruchom ponownie” bez reinstalacji, nieznany cel z diagnozą hotfixu'
type: 'feature'
ticket: '9'
created: '2026-11-26'
status: 'in-progress'
baseline_revision: '036b8043c88cecf92320a04b0d17312468b0622f'
route: 'full'
route_source: 'pinned'
risk: 'medium'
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

**Problem:** Done when 3 epiki (AD-13, „Hotfix drivera”) nie ma dowodu na żywo ani procedury: nikt nie sprawdził, że podmiana pliku w `page/` zainstalowanej wersji i „Uruchom ponownie” z AppMenu dają nowy bundle bez reinstalacji i bez restartu supervisora. DW-207 jest otwarty: nowy cel z poprawionego drivera daje dziś `pageMessageRejected {reason: payload}` bez śladu, że to sprawa hotfixu.

**Approach:** Nowa kontrola `tools/check-hotfix-driver.ps1` na izolowanej instalacji (wpis 1) ze stand-inem `web` podmienia `page\runtime.js` i manifest drivera, wysyła Restart jak pilot i sprawdza log, pliki i pid. Procedura hotfixu po angielsku w `docs/driver-hotfix.md`. Lista celów w page bundle z testem strażnikiem Core ↔ bundle, a nieznany cel daje jeden wpis `pageMessageRejected` z diagnozą wskazującą hotfix. Kontrakty się nie zmieniają.

## Boundaries & Constraints

**Always:**
- Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series), ustalona komendą z AGENTS.md 2026-11-26.
- Kontrola pisze tylko w swoim `<tmp>` (`<LocalApplicationData>\Temp\ms-check-hotfix-<ts>-<pid>`), instaluje przez `tools/package.ps1` i `tools/install.ps1 -Package -InstallRoot <tmp>\install -DataRoot <tmp>\data -TaskName MediaStation-Check-<ts>-<pid>` (decyzja Winstona, AD-17, d582b88), startuje własnym zadaniem (`Start-ScheduledTask`), zatrzymuje tylko swoje procesy (`Stop-ProcessesUnder $tmp`, `Stop-FetchInterceptor` po pid) i wyrejestrowuje tylko swoje zadanie.
- Preflight przed czymkolwiek: `Wait-ForegroundLock -LockWaitMinutes 30` (wzór `$r = …; if ($r) { … }`), mutex `Local\MediaStation.SingleInstance`, brak `MediaStation.exe`, hash `config\` użytkownika, `Get-TrustSnapshot`, port 9232 wolny i spoza `apps.json` użytkownika. Każdy zły warunek: `VERDICT could not run` i exit 2, nic nie zbudowane.
- Kody wyjścia: 0 PASS, 1 FAIL, 2 could not run. `-SelfTest` bez aplikacji, przeglądarki i konta.
- Re-use helperów `tools/MediaStation.Checks.psm1`; nie redefiniować ich nazw (reguła AST `check-checks-module.ps1`).
- Teksty w `docs/`, komentarze, nazwy i wyjście skryptu po angielsku; plan i wpisy BMad po polsku (`languages.toml`, ASD-STE100).
- Wszystkie wpisy `hitl = false`.

**Never:**
- Instalacja do `%LOCALAPPDATA%\Programs\MediaStation`, zapis `config\` użytkownika, cudze zadania i procesy, certyfikaty, polityki Edge, flagi przeglądarki hosta.
- Przechwytywanie pierwszego `Page.navigate` hosta po restarcie (AD-13, „Bez wyścigu”).
- Zmiana `PageActionTarget`, schematów kontraktów ani typów generowanych (AD-13, AD-16); host, który przyjmuje nieznany cel.
- Zmiana `architecture-mediastation.md` (czytają ją inne sesje).
- Prawdziwy Netflix w tej kontroli.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Nieznany cel | `actionResult {target: "newTarget"}` | jeden `pageMessageRejected` warn `{appId, reason: "unknownTarget", hint}`; `hint` = `a driver hotfix cannot add a target: return 'other' until a Core release adds it (docs/driver-hotfix.md)`; bez `pageActionResult` i bez `PageActionAnswered`; wartość celu nie trafia do logu | — |
| Zły kształt | `target` liczba, brak `target`, dodatkowe pole | `reason: "payload"` jak dziś, bez `hint` | — |
| Znany cel | `{target: "panel"}` | `pageActionResult` jak dziś | — |
| Driver zwraca cel spoza listy | fałszywy driver w runtime → `"newTarget"` | odpowiedź `actionResult` z tą samą wartością (host daje diagnozę) i jedna linia `console.warn` `[MediaStation] actionResult: target outside the Core list; a driver hotfix returns 'other'` | — |
| Hotfix na żywo | bieg kontroli (Code Map, „Przebieg”) | `pageHello.driverVersion` = `0.0.0-hotfix.<ts>+runtime.<ts>`, te same: katalog wersji, hash exe, pid supervisora i dziecka | FAIL z nazwanym problemem, dowody zostają |
| Restart odrzucony | `intentIgnored` albo brak `background>stopping {cause: RestartApp}` w 10 s | jedna ponowna próba po 3 s, potem FAIL z powodem | — |
| Brak `hello` ze znacznikiem | 60 s po Restart | FAIL `no pageHello with the hotfix marker within 60 s` | dowody zostają |

</intent-contract>

## Code Map

- `src/MediaStation.App/Hosts/Browser/BrowserHost.Launch.cs:152-176` -- `LoadPageAssets` czyta `page\runtime.js` i `page\drivers\<service>\manifest.json` z dysku przy każdym `StartCoreAsync`; bez zmian. Restart z AppMenu to pełny stop i nowy Edge (`BrowserHost.Stop.cs:110-134` `KillTree`), w procesie dziecka: mutex i supervisor nie biorą udziału.
- `src/MediaStation.App/Hosts/Browser/BrowserLaunch.cs:198-210` -- `BuildInitScript`: plik w `(function (__msPageConfig) {…})({…, driverVersion})`; `driverVersion` z manifestu.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Cdp.cs:59-85` -- po `Page.navigate` z `errorText`: warn `pageNavigateFailed {appId, url, errorText}`, potem `cdpConnected {driverVersion}`; start i tak kończy się `CommandCompleted`.
- `src/MediaStation.Core/Contracts/PageMessages.cs:242-254` -- `ReadActionResult`: tu rozróżnić obiekt z jednym polem `target` typu string spoza enumu (`Rejected("unknownTarget")`) od reszty (`payload`). Enum `:457-500` i rekord `:507` bez zmian.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs:317-322` -- `RejectPageMessage`: przy `unknownTarget` dodać pole `hint` (stała w kodzie).
- `tests/MediaStation.Core.Tests/BrowserHostTests.ActionResult.cs:60-82` -- `Bad_action_result_is_rejected_with_a_reason` (`"Home"`, `"Card"` przechodzą na `unknownTarget`), `Bad_action_result_envelope_is_rejected_with_the_reason_without_an_entry`; `Action_result_schema_names_the_closed_list_of_targets` zostaje bez zmian. Wzór czytania pliku web z testu C#: `Page_config_parameter_matches_the_bundle_entry` (`BrowserHostTests.Launch.cs:77`).
- `tests/MediaStation.Core.Tests/BrowserHostTests.cs:28,50` -- harness z `PageDir`/`RuntimePath` dla testu ponownego odczytu plików.
- `web/page/runtime/runtime.ts:150-157` -- odpowiedź `actionResult`; wzór listy: `ACTION_KEYS: Record<PageAction['key'], true>` (`:66`).
- `web/page/runtime/main.ts:7-12` -- `declare const __msPageConfig`; `start(__msPageConfig, window);` musi zostać dosłownie.
- `web/scripts/build-page.mjs` -- esbuild IIFE bez minifikacji do `web/page/dist/runtime.js` (`npm run build:page`).
- `tools/MediaStation.Checks.psm1` -- `Set-CheckContext`, `Note`, `Wait-For`, `Get-RunEntries`, `Get-PreflightReason` (:765), `Get-FolderHash`, `Invoke-ToolScript` (:798), `Find-SupervisorPair` (:849), `Get-TaskProblems`, `Get-InstallJsonProblems`, `Write-CheckConfig` (:927), `Get-UserLogStartProblems`, `Write-SlowPageDriver` (:1017, `driverVersion '0.0.0'`), `Get-SlowPageOrigin`, `Start-CheckBrowser` (:1070), `Start-FetchInterceptor` (:1124, odpowiedź HTML wpisana na stałe w `:1171`), `Stop-FetchInterceptor`, `Read-FetchHolds`, `Get-TrustSnapshot`/`Get-TrustProblems`, `Send-ShellTileKey` (:702), `Send-AppMenuKey` (:713), `Save-Evidence`, `Add-Jsonl`, `Set-ChecksPSModulePath` (przed `Get-FileHash`, DW-182). Eksport `:1392`.
- `tools/check-supervise.ps1:1004-1074,1596-1660,1762-` -- wzór układu `<tmp>`, pakietu i instalacji, helperów logu (`Read-CheckLog`, `Split-SupervisorRuns`), biegu F (kafelek `web` z `Write-SlowPageDriver -AppDir $versionDir`, `Start-CheckBrowser` i przechwytujący przed zadaniem) i sprzątania w `finally`.
- `tools/check-netflix-pause.ps1:1709-1725` -- `Open-TileMenu`: długie OK `HoldMs = longPressMs + 300` (z `input.json` `timing.longPressMs`), czekanie na `action {kind: ok, phase: long}`, pierwsza pozycja to „Uruchom ponownie”. Restart działa tylko z `Background` albo `Failed` (`Orchestrator.Stop.cs:23`); adopcja daje `Background` (`Orchestrator.Attach.cs` `OnAdopt`).
- `tools/check-checks-module.ps1` -- reguły AST i przypadek `slow-page-driver-matches-fixture`; dopisać przypadek nowego parametru przechwytującego.
- Porty `cdpPort` muszą być w 9220–9239 (`ConfigValidation`); zajęte: 9222–9224, 9228, 9230, 9231, 9233–9239. Kontrola bierze 9232.
- Pułapki z 11.1/11.2/11.5: `$env:TEMP` bywa ścieżką 8.3, profil ma „Ż” (używać `GetFolderPath('LocalApplicationData')`, porównań bez wielkości liter); adopcja to `appAdopted`; `probeExisting`/`adoptionProbed` mogą przyjść po `pageSessionReady` (czekać do 15 s); `hello` może wyprzedzić `pageNavigated`; jeden log dla wszystkich biegów.

## Tasks & Acceptance

**Execution:**
- [ ] `src/MediaStation.Core/Contracts/PageMessages.cs` -- w `ReadActionResult` przy `JsonException`: obiekt z dokładnie jednym polem `target` typu string daje `Rejected("unknownTarget")`, reszta `payload` -- diagnoza DW-207 bez zmiany kontraktu.
- [ ] `src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs` -- `RejectPageMessage` przy `unknownTarget` loguje też `hint` (tekst z macierzy), nadal jeden wpis -- jedna diagnoza wskazująca hotfix.
- [ ] `web/page/runtime/action-targets.ts` (nowy) -- `export const ACTION_TARGETS = { none: true, ring: true, card: true, header: true, field: true, modalAction: true, modalContent: true, tile: true, screenAction: true, player: true, prompt: true, overlay: true, panel: true, other: true } as const satisfies Record<PageActionResult['target'], true>;` (kolejność enumu) -- lista celów w bundle; `typecheck` pilnuje zgodności z typem generowanym.
- [ ] `tests/MediaStation.Core.Tests/BrowserHostTests.ActionResult.cs` -- zaktualizować przypadki `"Home"`/`"Card"`; nowe testy: wiersze macierzy (nieznany cel: jeden warn z `hint`, bez wartości celu w logu, bez `pageActionResult`; zły kształt: `payload` bez `hint`); strażnik `Page_bundle_action_targets_match_the_core_list`: czyta `web/page/runtime/action-targets.ts`, klucze w kolejności równe `Enum.GetValues<PageActionTarget>()` w camelCase -- strażnik Core ↔ bundle.
- [ ] `tests/MediaStation.Core.Tests/BrowserHostTests.Launch.cs` -- test: start, stop, podmiana `runtime.js` i `driverVersion` manifestu w `PageDir`, drugi start: skrypt startowy ma nową treść, `cdpConnected.driverVersion` nowy -- dowód ścieżki hotfixu w teście (pominąć, jeśli taki test już jest; nazwać go w Implementation Notes).
- [ ] `web/page/runtime/runtime.ts` -- przed `reply('actionResult', …)`: cel spoza `ACTION_TARGETS` (`Object.hasOwn`) daje jedną linię `console.warn` (tekst z macierzy); odpowiedź bez zmian -- lista trafia do `runtime.js`, autor hotfixu widzi przyczynę.
- [ ] `web/page/runtime/action-result.test.ts` -- fałszywy driver z celem spoza listy: odpowiedź z tą wartością i jeden `console.warn`; znany cel bez ostrzeżenia.
- [ ] `tools/MediaStation.Checks.psm1` -- `Start-FetchInterceptor -BodyFile <path>` (opcjonalny; bez niego obecna strona); skrypt przechwytującego czyta plik raz przy starcie. Opisać w komentarzu funkcji.
- [ ] `tools/fixtures/hotfix-standin.html` (nowy) -- mała strona testowa stand-inu (tytuł `hotfix stand-in`, bez skryptów).
- [ ] `tools/check-checks-module.ps1` -- przypadek: `-BodyFile` w liście argumentów procesu przechwytującego, bez niego wartość domyślna.
- [ ] `tools/check-hotfix-driver.ps1` (nowy) -- kontrola według „Przebieg” w Design Notes; parametry `-SelfTest`, `-LockWaitMinutes 30`, `-EvidenceDir`; dowody w `%LOCALAPPDATA%\MediaStation\logs\hotfix-driver-evidence-<ts>\` (`steps.jsonl`, `package-output.txt`, `install-output.txt`, `fetch-holds.jsonl`, `check-data-logs\`). Czyste funkcje: `Get-HotfixedRuntime -Content -Marker` (wiersz znacznika po wiodącym `"use strict";`, jeśli jest, inaczej na początku), `Get-HotfixRunProblems -Entries -Facts` (ocena biegu).
- [ ] `tools/fixtures/check-hotfix-driver.fixture.jsonl` (nowy) -- syntetyczny log udanego biegu dla `-SelfTest`; self-test: bieg wzorcowy 0 problemów i mutacje z dokładnie jednym problemem (stary znacznik w `hello` po Restart, brak `hello`, nowy wpis `start`, inny pid supervisora albo dziecka, inny hash exe, drugi katalog wersji, brak `background>stopping {cause: RestartApp}`, nieoczekiwany `warn`, dwa `pageNavigateFailed`); `Get-HotfixedRuntime` z i bez `"use strict";`.
- [ ] `docs/driver-hotfix.md` (nowy, angielski, ASD-STE100) -- procedura: kiedy; wersja zainstalowana (`version` ostatniego wpisu `start` i katalog o tej nazwie); `git checkout v<version>`, jedna poprawka drivera, nigdy z `master`; w `web/`: `npm ci`, `npm run contracts` (kontrakt zainstalowanego Core), `npm run typecheck`, `npm test`, `npm run build:page`; nowy `driverVersion` w manifeście; kopia zapasowa starych plików; kopia `web/page/dist/runtime.js` do `<versionDir>\page\runtime.js` i manifestu do `<versionDir>\page\drivers\<service>\manifest.json`; „Uruchom ponownie” z AppMenu; sprawdzenie `pageHello.driverVersion` w logu; supervisora nie zatrzymywać; `--smoke` tylko po zatrzymaniu MediaStation (mutex); zastępstwa `other`/`null`/`null` i diagnoza `pageMessageRejected {reason: unknownTarget}`; wycofanie (stare pliki i Restart); poprawka trafia też do repo, bo następna aktualizacja ją nadpisze; kontrola `tools/check-hotfix-driver.ps1`.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-207: wiersz `Update 2026-11-26 (auto), budowa 11.9: …` (strażnik, diagnoza, procedura) i `status: done 2026-11-26`.

**Acceptance Criteria:**
- Given drzewo tej gałęzi na UM760, when `dotnet test MediaStation.slnx`, then 0 błędów, a zielone są strażnik `Page_bundle_action_targets_match_the_core_list`, testy nieznanego celu i test ponownego odczytu plików; when w `ACTION_TARGETS` zabraknie jednej wartości (próba lokalna, cofnięta), then strażnik jest czerwony.
- Given `web/` po `npm run contracts`, when `npm run typecheck` i `npm test`, then exit 0, z testem celu spoza listy.
- Given eksport schematów (`npm run contracts:export` w `web/`) na `036b8043c88cecf92320a04b0d17312468b0622f` (w osobnym `git worktree` albo przed zmianą) i na HEAD, when porównane hashe plików `web/contracts/schema/*.schema.json`, then są identyczne (hotfix i ta budowa nie zmieniają kontraktów), a `Action_result_schema_names_the_closed_list_of_targets` przechodzi bez zmiany.
- Given `tools/check-hotfix-driver.ps1 -SelfTest` w PowerShell 5.1 i w `pwsh`, when uruchomiony, then exit 0, każdy przypadek `PASS`.
- Given żywy bieg kontroli (E2E), when kończy się, then `VERDICT PASS`, exit 0, a dowody pokazują: `pageHello` ze znacznikiem po Restart, ten sam katalog wersji i hash exe, ten sam pid supervisora i dziecka, zero nowych wpisów `start`, hash `config\` użytkownika bez zmian, brak `Programs\MediaStation` stworzonego przez kontrolę, brak zadań `MediaStation-Check-*` i procesów pod `<tmp>` po końcu.
- Given `docs/driver-hotfix.md`, when czytany, then zawiera każdy krok z zadania, po angielsku, w zdaniach ASD-STE100.

## Implementation Notes

Dev 11.9, 2026-11-26 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Wszystkie zadania wykonane w tej sesji, bez podagenta.

**Pliki:**
- `src/MediaStation.Core/Contracts/PageMessages.cs`: `ReadActionResult` daje `unknownTarget` dla obiektu z dokładnie jednym polem `target` typu string spoza enumu (`IsOnlyStringTarget`); reszta zostaje `payload`.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs`: `RejectPageMessage` dopisuje `hint` (stała `UnknownTargetHint`) tylko przy `unknownTarget`; nadal jeden wpis, bez wartości celu.
- `web/page/runtime/action-targets.ts` (nowy), `web/page/runtime/runtime.ts` (`console.warn` przy celu spoza listy; `PageWindow.console.warn` jest opcjonalne, żeby fałszywe okna w innych testach nadal się kompilowały), `web/page/runtime/action-result.test.ts`.
- `tests/MediaStation.Core.Tests/BrowserHostTests.ActionResult.cs`: `"Home"`, `"Card"`, `"card,ring"` przechodzą na `unknownTarget`; nowe testy `Unknown_action_target_is_one_warn_with_the_hotfix_hint_and_without_the_value`, `Bad_action_result_shape_is_payload_without_a_hint`, strażnik `Page_bundle_action_targets_match_the_core_list`.
- `tests/MediaStation.Core.Tests/BrowserHostTests.Launch.cs`: nowy test `Changed_runtime_and_manifest_on_disk_reach_the_next_start_without_a_rebuild` (takiego testu nie było).
- `tools/MediaStation.Checks.psm1`: `Start-FetchInterceptor -BodyFile`; `tools/check-checks-module.ps1`: dwa przypadki (żywy: stand-in z pliku; statyczny: opcjonalny parametr w skrypcie przechwytującego); `tools/fixtures/hotfix-standin.html`.
- `tools/check-hotfix-driver.ps1`, `tools/fixtures/check-hotfix-driver.fixture.jsonl` (nowe), `docs/driver-hotfix.md` (nowy), `deferred-work.md` (DW-207 `done 2026-11-26`).

**Odchylenia od planu (auto):**
- Wpis `appLaunch` hosta przeglądarki ma pole `pid` (proces uruchomiony), nie `rootPid`, więc ocena porównuje `pid` z korzeniem starej przeglądarki (`OldRootPid`) i wymaga jednego `appLaunch` po Restart.
- Wiersz znacznika w `runtime.js` idzie po wiodącym `"use strict";` także wtedy, gdy przed nim stoi wiersz komentarza `//`, bo tak zaczyna się prawdziwy bundle z `npm run build:page` (sprawdzone w node: owinięty jak w hoście, `driverVersion` dostaje `+runtime.<ts>`).
- Ocena `Get-HotfixRunProblems` nie liczy drugi raz `warn` z listy wpisów zakazanych po Restart (jeden problem na wpis); `intentIgnored` z `RestartApp` jest dozwolony raz (ponowna próba).
- Nie otwarto nowej pozycji DW.

**Dowody (UM760):** `dotnet test MediaStation.slnx`, `npm run contracts` + `typecheck` + `npm test` (2025 testów web), `check-checks-module.ps1` i `check-run-entries.ps1` w 5.1 i `pwsh`, `check-hotfix-driver.ps1 -SelfTest` w 5.1 i `pwsh` (35 przypadków), eksport schematów na `036b8043c88cecf92320a04b0d17312468b0622f` (osobny `git worktree`) i na HEAD: 69 plików, hashe identyczne. Żywy bieg kontroli to etap E2E.

## Plan Change Log

## Review Triage Log

### 2026-11-26 — Review pass
- verdicts: 33 findings — high 0, medium 1, low 26, false 6, maybe-false 0
- patched: 7 rows (medium 1, low 6); deferred: 0; the rest rejected
- findings:
  - `[low]` `[reject]` Blind: the hint "a driver hotfix cannot add a target" is also shown for a typo such as `"Card"` — the text is fixed by the I/O matrix of the intent contract; the doc explains the replacement.
  - `[false]` `[reject]` Blind: the rejected action is never answered (`PageActionAnswered`) — the matrix requires no `PageActionAnswered`; that fact is for `--smoke` only, and the delivery result of the action still arrives.
  - `[low]` `[reject]` Blind: `console.warn` omits the value of the target — the line is fixed by the matrix; adding the value is more than a direct correction and no caller needs it.
  - `[low]` `[reject]` Blind: `console.warn` is not rate limited — a hotfix author sees one line per action; a guard adds state for a developer-only message.
  - `[low]` `[reject]` Blind: `PageWindow.console.warn` is optional — kept so that the fake windows of the other tests compile; a real window always has `console.warn`.
  - `[low]` `[reject]` Blind: the guard test reads TypeScript with a regex — a changed shape makes `Assert.Equal` fail loudly; only a rewrite of the object breaks it.
  - `[low]` `[reject]` Blind: magic index `Sent[2]` and `Posted.Count` in the new C# tests — the tests beside them use the same indexes (`Happy_path_launches_...`).
  - `[false]` `[reject]` Blind: `IsOnlyStringTarget` overwrites `isString` on each property — `count == 1` gates the result, so the value of the one property is the one used.
  - `[low]` `[reject]` Blind: DW-207 is `done` before the live proof, and the plan header is stale — the plan task orders `status: done`; the E2E stage proves the live part, and Finalize rewrites `## Auto Run Result

Status: built (Dev 11.9, 2026-11-26, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)). Etap E2E (`tools/check-hotfix-driver.ps1` na żywo) jeszcze nie biegł.

**Zmiana:** nieznany cel `actionResult` daje jeden wpis `warn pageMessageRejected {appId, reason: unknownTarget, hint}` ze wskazaniem `docs/driver-hotfix.md` (bez wartości celu, bez `pageActionResult` i bez `PageActionAnswered`); zły kształt zostaje `payload`. Lista celów w page bundle (`web/page/runtime/action-targets.ts`) ma strażnika Core ↔ bundle, a runtime strony pisze jedną linię `console.warn`, gdy driver zwraca cel spoza listy. Test jednostkowy dowodzi, że zmiana `runtime.js` i manifestu na dysku dociera do następnego startu. Nowa kontrola `tools/check-hotfix-driver.ps1` (z `-SelfTest`, fixture i funkcjami `Get-HotfixedRuntime`, `Get-HotfixRunProblems`), `Start-FetchInterceptor -BodyFile`, procedura w `docs/driver-hotfix.md`, DW-207 `done`. Kontrakty, schematy i typy generowane bez zmian.

**Pliki:** `src/MediaStation.Core/Contracts/PageMessages.cs`, `src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs`, `web/page/runtime/{action-targets,runtime,action-result.test}.ts`, `tests/MediaStation.Core.Tests/BrowserHostTests.{ActionResult,Launch}.cs`, `tools/MediaStation.Checks.psm1`, `tools/check-checks-module.ps1`, `tools/check-hotfix-driver.ps1`, `tools/fixtures/{check-hotfix-driver.fixture.jsonl,hotfix-standin.html}`, `docs/driver-hotfix.md`, `deferred-work.md`, ten plan.

**Przegląd (4 soczewki, 33 uwagi):** poprawki 7 wierszy w 6 łatach (1 medium: budżet 60 s liczony od `background>stopping`; 6 low: test pustego `runtime.js` przed zapisem, `errorText` jedynego dozwolonego `pageNavigateFailed`, dwie nowe mutacje self-testu, walidacja `-BodyFile`, luki w dokumencie); odroczone 0; odrzucone 26 z powodami w `## Review Triage Log` (6 `false`, 20 `low`).

**Follow-up review recommended:** `false`. Poprawiono 1 wpis `medium` i 6 `low`, żaden `high`, więc próg (jeden `high` albo dwa `medium`) nie jest osiągnięty.

**Weryfikacja (UM760):** `dotnet test MediaStation.slnx`: 4715 testów, 4708 zaliczonych, 7 pominiętych, 0 błędów (przed łatami przeglądu; łaty dotykają tylko `tools/`, dokumentu i planu). `npm run contracts`, `typecheck`, `npm test`: 0 błędów, 2025 testów. Strażnik `Page_bundle_action_targets_match_the_core_list` czerwony po usunięciu `panel` z `ACTION_TARGETS` (próba lokalna, cofnięta). Eksport schematów na `036b8043c88cecf92320a04b0d17312468b0622f` (osobny `git worktree`) i na HEAD: 69 plików, hashe identyczne. `check-checks-module.ps1`, `check-run-entries.ps1`: exit 0 w 5.1 i `pwsh`, po łatach przeglądu też. `check-hotfix-driver.ps1 -SelfTest`: 38 przypadków, exit 0 w 5.1 i `pwsh`. `npm run build:page` i przepuszczenie `dist/runtime.js` przez `Get-HotfixedRuntime` w node: `driverVersion` dostaje `+runtime.<ts>`.

**Ryzyka:** (1) Po Restart `hello` musi przyjść ze strony błędu sieci (`chrome-error://`); gdy żywy bieg tego nie da, E2E zapisuje `fail` z dowodem, a decyzję podejmuje Ticket lead. (2) Pola logu (`appStateChanged` `starting>foreground`, `cause` `RestartApp`, `appLaunch.pid`) wzięte z kodu, nie z żywego logu; pierwszy żywy bieg może je skorygować. (3) Fizyczny pilot i prawdziwy Netflix po hotfixie: not applicable na bieżącej maszynie, do zbiorczego odbioru na UM760.

## E2E checks

Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series). HEAD: 617ecdfe9e62972865447e4b5a26a5b465f21462. Data: 2026-11-26. Próba 1.

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| Żywy bieg: hotfix `runtime.js` i manifestu, Restart z AppMenu, `pageHello` ze znacznikiem, ten sam katalog wersji, hash exe i pidy | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-hotfix-driver.ps1` | fail (exit 1) | wyjście poniżej; kontrola przerwała się w preflight, nic nie zbudowano ani nie zainstalowano |
| Inne pozycje `verify` (hash `config\`, brak `Programs\MediaStation`, brak zadań i procesów) | — | could-not-run | zależą od żywego biegu, który się nie zaczął |
| Prawdziwy Netflix po hotfixie, fizyczny pilot | — | not-applicable | best-effort, do zbiorczego odbioru na UM760 |

### fail: żywy bieg kontroli

- Oczekiwane: preflight przechodzi, kontrola buduje pakiet, instaluje go do `<tmp>` i robi bieg z hotfixem; `VERDICT PASS`, exit 0.
- Zaobserwowane (exit 1, wyjątek PowerShell, nie `VERDICT`):
  `Test-TcpPortListening : The term 'Test-TcpPortListening' is not recognized as the name of a cmdlet, function, script file, or operable program.` w `tools\check-hotfix-driver.ps1:378` (`if (Test-TcpPortListening -Port $Port) { Stop-CouldNotRun ... }`). Ta sama nazwa jest użyta w linii 563.
- Przyczyna (domysł, potwierdzony odczytem): funkcja jest zdefiniowana w `tools/MediaStation.Checks.psm1:1042`, ale nie ma jej na liście `Export-ModuleMember` (linia 1400); `-SelfTest` nie wchodzi w preflight, więc nie wykrył braku. Poprawka: dodać `Test-TcpPortListening` do eksportu modułu (potem sprawdzić, czy `check-checks-module.ps1` nie ma reguły przeciw temu).
- Skutki uboczne: brak. Po biegu nie ma zadań `MediaStation-Check-*`, katalogów `ms-check-hotfix*` w `Temp` ani procesu `MediaStation.exe`; `config\` użytkownika nie ruszony.
- Gałąź „hotfix na żywo” (Code Map, „Przebieg”) nie zaszła: nie ma dowodu `pageHello` po Restart.

E2E verdict: fail
