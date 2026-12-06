---
title: 'Strażnik L0: zakazane frameworki i lista 15 plików z ClientWebSocket (DW-404)'
type: feature
ticket: '13'
created: '2026-12-06'
status: built
baseline_revision: 'd504595d759670def1206febd27540f91cf4e274'
route: full
route_source: pinned
risk: low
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

**Problem:** Strażnik AD-19 (L0) jest dziś słaby: `No_playwright_package_in_any_project_or_web_package` (`tests/MediaStation.Core.Tests/BrowserHostTests.Cdp.cs:521-535`) szuka tylko słowa `playwright`, tylko w `*.csproj` z `src`, `tests`, `tools` i w `web/package.json`. Nic nie pilnuje, że lista 15 plików w `tools/` z własnym `ClientWebSocket` (DW-404) nie rośnie (Done when 3 epiki).

**Approach:** Nowa klasa testów L0 `BrowserAutomationGuardTests` (nowy plik, bez cechy `Desktop`) z dwiema regułami jako czystymi funkcjami tekstu plików: (a) zakazane frameworki w `*.csproj`, w `package.json` poza `spike/` i w importach `tools/**/*.mjs` i `web/**/*.ts`; (b) pliki `tools/` z `ClientWebSocket` tylko z listy DW-404 albo wyjątek nazwany `tools/MediaStation.Checks.psm1`. Testy w pamięci dowodzą, że reguły łapią błąd; dwa testy na repo są zielone. Stary test znika (nowy go obejmuje). DW-404 dostaje linię `Update`.

## Boundaries & Constraints

**Always:**
- Słowa zakazane (jedna tablica): `playwright`, `puppeteer`, `webdriverio`, `selenium`, `@vitest/browser`. Porównanie bez wielkości liter (`OrdinalIgnoreCase`).
- Pliki repo: przejście od korzenia repo; pomijane foldery: każdy na dowolnej głębokości o nazwie `bin`, `obj`, `node_modules`, `dist`; na poziomie korzenia każdy, którego nazwa zaczyna się od `.` albo `_` (`.git`, `.claude`, `.agents`, `_bmad`, `_bmad-output`) oraz `nimbalyst-local`; każdy folder z atrybutem `ReparsePoint` (junction). Ścieżki względne z `/`.
- Reguła (a), trzy źródła:
  - każdy plik `*.csproj`: tekst pliku zawiera słowo;
  - każdy plik o nazwie dokładnie `package.json`, którego ścieżka nie zaczyna się od `spike/`: tekst pliku zawiera słowo. `package-lock.json` nie jest czytany (Vitest ma tam opcjonalnego peera `@vitest/browser-playwright`, AD-19);
  - każdy plik `tools/**/*.mjs` i `web/**/*.ts` (także `*.d.ts`): specyfikator modułu zawiera słowo. Specyfikator to tekst w `'…'` albo `"…"` po `from`, po `import` (import bez nazw), w `import(…)` i w `require(…)`; import na kilka linii też (`from` stoi przy specyfikatorze). Słowo poza specyfikatorem (komentarz, zwykły literał) nie jest trafieniem, bo komentarze wymieniają te słowa (np. „bez Playwrighta”); wzorzec importu w komentarzu jest trafieniem (strażnik zawodzi w stronę czerwieni).
- Komunikat reguły (a): jedna linia na trafienie `<ścieżka>: <słowo>`; wszystkie w jednym błędzie z odsyłaczem `AD-19`.
- Reguła (b): pliki `tools/**` z rozszerzeniem `.ps1`, `.psm1`, `.psd1` albo `.cs` (te, które mogą utworzyć `System.Net.WebSockets.ClientWebSocket`), tekst zawiera `ClientWebSocket` (`OrdinalIgnoreCase`, bo PowerShell nie rozróżnia wielkości liter w nazwach typów; komentarz też się liczy, jak w `grep`). Plik spoza listy DW-404 i spoza wyjątku to błąd; komunikat ma ścieżkę każdego takiego pliku i wskazówkę: `Connect-CdpPage`/`Invoke-Cdp` z `tools/MediaStation.Checks.psm1` (AD-19, „CDP w PowerShell”), DW-404.
- Lista DW-404 (stała, 15 ścieżek, dokładnie z ticketu): `tools/bug23-monitor.ps1`, `tools/check-browserhost-action.ps1`, `tools/check-browserhost-adopt.ps1`, `tools/check-browserhost-cdp-reset.ps1`, `tools/check-browserhost-reconnect.ps1`, `tools/check-browserhost-reload.ps1`, `tools/check-checks-module.ps1`, `tools/check-netflix-dpad/helpers.ps1`, `tools/check-netflix-pause.ps1`, `tools/check-netflix-playback.ps1`, `tools/check-netflix-screens.ps1`, `tools/check-shell-long-title.ps1`, `tools/check-supervise.ps1`, `tools/check-update.ps1`, `tools/pause-measure.ps1`. Wyjątek nazwany (osobna stała z powodem „wspólny klient”): `tools/MediaStation.Checks.psm1`.
- Plik z listy bez `ClientWebSocket` (przeszedł na klienta wspólnego) nie jest błędem. Lista nie rośnie: test pilnuje, że ma najwyżej 15 wpisów, bez powtórzeń, a wyjątek nie jest na liście. Komentarz przy liście mówi, że wpis może tylko zniknąć.
- Testy repo mają kontrolę skanu, żeby pusty skan nie był zielony: (a) widzi `src/MediaStation.App/MediaStation.App.csproj`, `web/package.json`, `tools/cdp.mjs` i co najmniej jeden plik `web/**/*.ts`, a `spike/package.json` jest pominięty; (b) widzi `ClientWebSocket` w `tools/MediaStation.Checks.psm1`.
- Kod, komentarze, nazwy testów i komunikaty po angielsku; nowy plik `.cs` w UTF-8 i CRLF jak sąsiednie pliki testów.

**Never:**
- Migracja któregokolwiek z 15 plików albo zmiana `tools/**` (ticket i Boundaries epiki).
- Zmiana `ConfigurationPlaceGuardTests.cs` i plików ticketów 4.19 i 4.9 (biegną obok); wspólny plik testów C# z 4.19.
- Zmiana architektury, innych ticketów, bramki i jej kroków; wpis DW-410.
- Zmiana tekstu starszych wpisów DW: DW-404 dostaje tylko nową linię `Update` na końcu wpisu.
- Czytanie `web/package-lock.json` albo `node_modules`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `*.csproj` z frameworkiem | w pamięci `src/New/New.csproj` z `<PackageReference Include="Microsoft.Playwright" />` | problem `src/New/New.csproj: playwright` | błąd testu z nazwą pliku |
| `package.json` z frameworkiem | `tools/x/package.json` z `"puppeteer": "1.0.0"` | problem `tools/x/package.json: puppeteer` | jak wyżej |
| import w `.mjs` | `tools/x.mjs` z `import { Builder } from 'selenium-webdriver';` | problem `tools/x.mjs: selenium` | jak wyżej |
| import w `.ts` | `web/x.ts` z `import { page } from '@vitest/browser/context';` | problem `web/x.ts: @vitest/browser` | jak wyżej |
| inne formy importu | `import 'playwright';`, `await import("puppeteer")`, `require('webdriverio')`, `export * from 'playwright-core'`, import na kilka linii, `// import x from 'playwright'` | każda forma daje problem | jak wyżej |
| `spike/` | `spike/package.json` z `"playwright-core"` | brak problemu | — |
| słowo w komentarzu `.mjs`/`.ts` | `// no Playwright here` i `const s = 'selenium';` bez importu | brak problemu | — |
| `package-lock.json` | `web/package-lock.json` z `@vitest/browser-playwright` | plik nieczytany, brak problemu | — |
| 16. plik z `ClientWebSocket` | lista 15 + moduł + `tools/new-check.ps1` z `[System.Net.WebSockets.ClientWebSocket]::new()` | problem z `tools/new-check.ps1` | błąd testu z nazwą pliku |
| plik zniknął z listy | 14 z 15 plików z `ClientWebSocket`, moduł | brak problemu | — |
| wyjątek nazwany | `tools/MediaStation.Checks.psm1` z `ClientWebSocket` | brak problemu | — |
| inne rozszerzenie i małe litery | `tools/x.md` z `ClientWebSocket`; `tools/y.ps1` z `clientwebsocket` | `.md` bez problemu; `.ps1` daje problem | — |

</intent-contract>

## Code Map

- `tests/MediaStation.Core.Tests/BrowserAutomationGuardTests.cs` (nowy) -- klasa `BrowserAutomationGuardTests`, bez cechy `Desktop`. Wzór budowy: `DesktopTraitGuardTests.cs` i `ConfigurationPlaceGuardTests.cs` (komentarz `<summary>` z ticketem i AD; czyste funkcje tekstu; testy w pamięci; `ReadScannedFiles`/`Walk` z pomijanymi folderami w `ConfigurationPlaceGuardTests.cs:836-870`). Kopiuj wzór, nie importuj: `ConfigurationPlaceGuardTests.cs` zmienia ticket 4.19. Czyste funkcje, np. `FindForbiddenFrameworks(IEnumerable<(string Path, string Text)>)` i `FindNewWebSocketClients(...)`, zwracają listę problemów. Testy repo: `No_browser_automation_framework_in_any_project_package_or_import` i `No_new_ClientWebSocket_file_in_tools_outside_the_DW_404_list` (nazwy w planie; dev może je doprecyzować i zapisuje końcowe nazwy w Implementation Notes). Korzeń repo jak `FindRepoRoot` w `CheckInventoryTests.cs:186` (szukanie w górę pliku `MediaStation.slnx`).
- `tests/MediaStation.Core.Tests/BrowserHostTests.Cdp.cs:521-535` -- usunąć metodę `No_playwright_package_in_any_project_or_web_package` (nowy test ją obejmuje). Nagłówek sekcji `// ── Granice AD-1 w repo` (519) i reszta sekcji zostają; `RepoRoot()` (`BrowserHostTests.cs:179`) używają inne testy, nie ruszać. Plik w CRLF.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:4410-4417` -- wpis DW-404; nowa linia po `status: open` (4417), przed pustą linią: `Update 2026-12-06 (auto), Dev 4.13 (epic-kontrakt-strony-headless), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): …` z nazwą testu strażnika, regułą „lista nie rośnie, plik może z niej zniknąć”, wyjątkiem `tools/MediaStation.Checks.psm1` i zdaniem: migracja plików przy okazji zmian innych ticketów; status `open`, właściciel bez zmian. Plik w LF.
- Stan na bazie (ALDER, `d504595d`): `grep -rl ClientWebSocket tools` daje 16 plików: 15 z listy i `tools/MediaStation.Checks.psm1`; `grep -ril` daje te same 16; poza `.ps1`/`.psm1` brak trafień. Żadne słowo zakazane nie stoi w śledzonych `*.csproj`, `package.json` (poza `spike/package.json`: `playwright-core`), `tools/**/*.mjs` (14 plików) ani `web/**/*.ts` (100 plików). Śledzone `*.csproj`: 9 (`src/MediaStation.App`, `src/MediaStation.Core`, `tests/MediaStation.App.Tests`, `tests/MediaStation.Core.Tests`, `tools/MediaStation.LogAppendCheck`, `tools/audio-probe`, `tools/hook-probe`, `tools/osk-overlay-probe`, `tools/sdl-app-standin`); `package.json`: `web/` i `spike/`.
- Inwentarz i mapa: `tools/` i `tools/coverage-map.json` nie wskazują nazwy starego testu (`git grep No_playwright` trafia tylko w `_bmad-output` i w `BrowserHostTests.Cdp.cs`), więc usunięcie go nie psuje mapy. Nowe testy biegną w kroku `dotnet-test` bramki.

## Tasks & Acceptance

**Execution:**
- [x] `tests/MediaStation.Core.Tests/BrowserAutomationGuardTests.cs` -- nowa klasa: tablica słów, lista DW-404, wyjątek nazwany, skan plików repo, dwie czyste funkcje reguł, dwa testy repo z kontrolą skanu, test listy (najwyżej 15, bez powtórzeń, wyjątek poza listą), testy w pamięci dla każdego wiersza macierzy -- Done when 3, AD-19, verify (1)-(3).
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests.Cdp.cs` -- usunąć `No_playwright_package_in_any_project_or_web_package` -- jedna reguła w jednym miejscu.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- linia `Update` w DW-404 -- verify (4).

**Acceptance Criteria:**
- Given gałąź ze zmianą na ALDER, when biegnie `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~BrowserAutomationGuardTests"`, then kod 0, `failed: 0`, `skipped: 0`, a wśród wykonanych są oba testy repo i przypadki ujemne z macierzy (nazwy w planie).
- Given ta sama gałąź i tymczasowy plik `tools/zz-guard-probe.ps1` z `ClientWebSocket` w drzewie roboczym, when biegnie test repo reguły (b), then test jest czerwony, a komunikat ma `tools/zz-guard-probe.ps1`; po usunięciu pliku test jest zielony (sprawdzenie ręczne dev, plik nie trafia do commita).
- Given ta sama gałąź, when biegnie `grep -rl ClientWebSocket tools | sort`, then wynik to 15 plików listy i `tools/MediaStation.Checks.psm1`, równy liście w planie i w teście.
- Given ta sama gałąź, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.13`, then kod 0 i ostatnia linia `GATE PASS`; krok `dotnet-test` biegnie z `--filter "Category!=Desktop"`, linia `DOTNET` ma `failed=0 skipped=0`.
- Given ta sama gałąź, when czytam wpis DW-404 w `deferred-work.md`, then ma linię `Update 2026-12-06 (auto), Dev 4.13 …` z odsyłaczem do ticketu 4.13, `status: open` i ten sam `owner`; pozostały tekst wpisu bez zmian (`git diff` pokazuje tylko dodaną linię).

## Implementation Notes

Dev 4.13, attempt 1, ALDER (B760 Pro RS/D4, Windows 11 Home), 2026-12-06. Code commit `a3aa77df5f4ae5442cd49bd3de387c5a24d34ca4`.

- New file `tests/MediaStation.Core.Tests/BrowserAutomationGuardTests.cs` (UTF-8, CRLF, no `Desktop` trait). Final names of the repo tests: `No_browser_automation_framework_in_any_project_package_or_import`, `No_new_ClientWebSocket_file_in_tools_outside_the_DW_404_list`, `The_DW_404_list_has_at_most_15_entries_with_no_duplicates_and_without_the_exception`. The two pure rule functions are `FindForbiddenFrameworks` and `FindNewWebSocketClients`. Both repo tests have the scan control of the contract.
- The walk reads only candidate files (`*.csproj`, `package.json`, `tools/**/*.mjs`, `web/**/*.ts`, and `.ps1`/`.psm1`/`.psd1`/`.cs` in `tools/`) and skips the folders of the contract. The matrix has no row for the walk, so one test (`The_walk_reads_only_the_candidate_files_and_leaves_out_the_skipped_folders`) builds a temp tree with `bin`, `obj`, `node_modules`, `dist`, root folders `.claude`, `_bmad`, `_bmad-output`, `nimbalyst-local`, a `package-lock.json` and a junction made with `mklink /J`, and checks which files it reads.
- Matrix rows and their tests: `*.csproj` -> `Csproj_with_a_forbidden_framework_is_reported`; `package.json` -> `Package_json_with_a_forbidden_framework_is_reported`; `.mjs` import -> `Mjs_import_of_a_forbidden_framework_is_reported`; `.ts` import -> `Ts_import_of_a_forbidden_framework_is_reported`; other import forms -> `Every_import_form_of_a_forbidden_framework_is_reported` (8 cases, `.mjs` and `.ts` each); `spike/` -> `Package_json_under_spike_is_not_reported`; word in comment or literal -> `Forbidden_word_outside_a_module_specifier_is_not_reported`; `package-lock.json` -> `Package_lock_json_is_not_read`; 16th file -> `A_16th_file_with_ClientWebSocket_is_reported_with_its_name`; file left the list -> `A_file_that_left_the_list_is_not_an_error`; named exception -> `The_named_exception_is_not_reported`; other extension and case -> `Another_extension_is_ignored_and_the_type_name_is_read_without_case`. Extra: `Npm_script_that_runs_a_forbidden_framework_is_reported`, `Import_in_a_d_ts_file_is_reported`, `A_clean_project_package_and_import_are_not_reported`, `One_line_per_hit_and_every_hit_is_in_one_message`, `A_listed_file_without_ClientWebSocket_is_not_an_error`, `A_file_outside_tools_is_not_in_the_scope_of_rule_b`.
- `BrowserHostTests.Cdp.cs`: the old method `No_playwright_package_in_any_project_or_web_package` is removed (CRLF kept; `git diff --stat` shows only its 16 lines). `deferred-work.md`: one `Update` line added at the end of DW-404 (`git diff` shows that one line, the file is LF). No `DW-NEW-4.13-<k>` entry: nothing was deferred by the build itself.
- Open point from the plan, kept: AD-19 does not say which file kinds rule (b) reads; the guard reads `.ps1`, `.psm1`, `.psd1` and `.cs` in `tools/`.
- No surprises: the rules were green on the repo at the first run.

## Plan Change Log

## Review Triage Log

### 2026-12-06 — Review pass
- verdicts: 29 findings — high 0, medium 0, low 12, false 17, maybe-false 0
- findings:
  - Blind Hunter
    - `[false]` `[reject]` Stale list entries stay allowed — the contract says a listed file without `ClientWebSocket` is not an error (matrix row "plik zniknął z listy").
    - `[low]` `[reject]` "Never add" not enforced beyond `<= 15`; `NotEmpty(SharedClientReason)` proves nothing — the contract asks for "at most 15, no duplicates, exception not on the list"; a swapped entry shows in the diff of the list; pinning the set is more than a direct fix.
    - `[false]` `[reject]` Rule (b) reads too few file types and clients, a comment counts — the contract fixes `.ps1`/`.psm1`/`.psd1`/`.cs`, the type name and the comment rule (Design Notes, (auto) 2026-12-06).
    - `[low]` `[reject]` Rule (a) misses entry points (`*.props`, `.tsx`, backtick specifiers, more words) — `git ls-files` has no `Directory.*.props`, `*.targets` or `nuget.config`; a `.tsx` import of a framework needs a `package.json` dependency that rule (a) reads; the ticket names `*.ts`; the fix widens the contract.
    - `[false]` `[reject]` `bin`/`obj`/`node_modules`/`dist` skipped at any depth; `spike/**/*.csproj` still read — both are in the contract.
    - `[false]` `[reject]` Walk test Windows-only; temp folders may leak; `FindRepoRoot` duplicated — the repo is Windows-only (WPF), the plan says to copy the pattern, the test cleans up in `finally`.
    - `[false]` `[reject]` Some tests check setup (`Assert.Equal(Length - 1, Count - 1)`) — a redundant assertion with no wrong outcome; the rule is proven by the same test's second assertion.
    - `[false]` `[reject]` Whole-file text match in `*.csproj` and `package.json` has no escape hatch — chosen on purpose (Design Notes), as the old test did.
    - `[low]` `[reject]` Removal of the old test is not tied to its references — the architecture (`architecture-mediastation.md:1062`) still says "Dziś test `No_playwright_package_in_any_project_or_web_package` sprawdza tylko pierwsze słowo"; the intent forbids a change of the architecture; the stale sentence goes under `Open` in the handoff. The section header stays above `Forbidden_cdp_literal_is_absent_from_app_sources`, which still belongs to it.
  - Edge Case Hunter
    - `[low]` `[reject]` Cap is a constant, not tied to the current count — same claim and answer as Blind Hunter 2.
    - `[false]` `[reject]` Listed path with no `ClientWebSocket` or deleted file stays allowed — same as Blind Hunter 1 (by contract).
    - `[low]` `[reject]` Reference forms other than `from`/`import`/`require(` (`/// <reference>`, `vi.mock`, `provider: 'playwright'`) are not matched — the contract lists the forms; a real use needs a `package.json` dependency, which rule (a) reads.
    - `[low]` `[reject]` Only `tools/**/*.mjs` and `web/**/*.ts` are scanned for imports — same as Blind Hunter 4.
    - `[false]` `[reject]` `Directory.Packages.props`, `*.props`, `*.targets` are not read — `git ls-files` shows none of them.
    - `[low]` `[reject]` Locked or unreadable file makes the repo test throw — the guard runs in step 1 of the gate, before `npm ci`; a retry would add complexity for a case that no one met.
    - `[low]` `[reject]` Generated folders other than `bin`/`obj`/`dist` (`web/coverage`, `web/build`) are walked — the skip list is in the contract; no such folder is tracked; only a `.ts` file with a forbidden specifier would hit.
    - `[low]` `[reject]` `DoesNotContain(problems, spike/…)` after `Count == 0` is vacuous — the spike skip is proven by `Package_json_under_spike_is_not_reported` and the walk test reads `spike/package.json`.
    - `[low]` `[reject]` Architecture line 1062 names the removed test — same as Blind Hunter 9.
  - Verification Gap
    - `[low]` `[reject]` `.tsx` files (11 under `web/shell/src`) are not scanned and no test pins it — same as Blind Hunter 4; the ticket names `web/**/*.ts`.
    - `[false]` `[reject]` Listed files that no longer exist keep their slot — same as Blind Hunter 1.
    - `[false]` `[reject]` Junction test needs `cmd.exe` — same as Blind Hunter 6.
    - `[false]` `[reject]` Positive note (list equals `grep`; removal loses nothing) — no defect claimed.
  - Intent Alignment (descriptive; each divergence is logged)
    - `[false]` `[reject]` Rule (b) surface is narrower than `grep -rl` (4 extensions, skipped folders, case-insensitive) — in the contract; both give the same 16 files today.
    - `[false]` `[reject]` Rule (a) reads the specifier only, and `@vitest/browser-playwright` also reports `playwright` — in the contract and in the Theory.
    - `[false]` `[reject]` Nothing counts list versus files — the contract says the list can only shrink.
    - `[low]` `[reject]` The old test is deleted, the architecture still names it — same as Blind Hunter 9.
    - `[false]` `[reject]` Negative cases run in memory on pure functions — what the intent asks (verify 1 and 2).
    - `[false]` `[reject]` DW-404 line has no link to the ticket file — it names `Dev 4.13 (epic-kontrakt-strony-headless)`, as the plan says.
    - `[false]` `[reject]` Named exception is a constant plus a reason string — as the contract says.
## Design Notes

- Decyzja (2026-12-06 (auto), Plan 4.13, ALDER): stary test `No_playwright_package_in_any_project_or_web_package` znika, a nie zostaje obok. Nowa reguła (a) obejmuje jego zakres (słowo `playwright` w każdym `*.csproj` i w `web/package.json`), więc dwa testy tej samej reguły w dwóch plikach byłyby dublem. `BrowserHostTests.Cdp.cs` nie jest plikiem ticketów 4.19 i 4.9.
- Decyzja (2026-12-06 (auto)): import czytany jako specyfikator modułu, nie jako tekst pliku. Pliki `tools/cdp.mjs` i harness L3 opisują w komentarzach brak Playwrighta; tekst pliku dałby fałszywą czerwień. Słowo w specyfikatorze (`selenium-webdriver`, `@playwright/test`, `playwright-core`, `@vitest/browser-playwright`) to trafienie, bo każda paczka tej rodziny jest zakazana. Import w komentarzu (`// import x from 'playwright'`) też trafia: strażnik zawodzi w stronę czerwieni.
- Decyzja (2026-12-06 (auto)): `*.csproj` i `package.json` czytane jako cały tekst (jak stary test): skrypt npm albo `<Exec>` z `npx playwright` też jest naruszeniem AD-19.
- Decyzja (2026-12-06 (auto)): skan od korzenia repo z listą pomijanych folderów, a nie z listą `src`, `tests`, `tools`, `web`: nowy folder najwyższego poziomu z `package.json` albo `*.csproj` wpada pod regułę sam. Foldery agentów (`.claude` z junctions, `.agents`, `_bmad`, `_bmad-output`, `nimbalyst-local`) nie są produktem.
- Decyzja (2026-12-06 (auto)): reguła (b) czyta tylko `.ps1`, `.psm1`, `.psd1` i `.cs`. `ClientWebSocket` to typ .NET; w `.md` (ADR w `tools/`) nazwa w opisie nie jest klientem. AD-19 nie mówi o rozszerzeniach; to zapis w `Open` handoffu, bez zmiany architektury.
- Szkic (wzór, nie kod do skopiowania):
  ```csharp
  private static readonly Regex Specifier = new(
      @"(?:\bfrom\s*|\bimport\s*\(?\s*|\brequire\s*\(\s*)(?<q>['""])(?<spec>[^'""\r\n]+)\k<q>",
      RegexOptions.CultureInvariant);
  ```
- Czas bramki: nowy krok nie powstaje; `dotnet-test` dostaje jeden przejazd po plikach repo (setki plików tekstowych, poniżej 1 s) i kilkanaście przypadków w pamięci.

## Verification

**Commands:**
- `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~BrowserAutomationGuardTests"` -- expected: kod 0, `failed: 0`, `skipped: 0`; nazwy wykonanych testów w planie; zapis do `4.13-dev-test-<k>.log`.
- `grep -rl ClientWebSocket tools | sort` -- expected: 16 linii, równe liście DW-404 plus `tools/MediaStation.Checks.psm1`.
- `git grep -n No_playwright_package_in_any_project_or_web_package -- src tests tools web` -- expected: brak trafień.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.13` -- expected: kod 0, `GATE PASS`; jedyny pełny bieg `dotnet test` z `--filter "Category!=Desktop"`; zapisać czas bramki (baza epiki 1026 s, ostatni pomiar 1087 s na 4.12).
- `git diff --stat d504595d759670def1206febd27540f91cf4e274` -- expected: tylko `tests/MediaStation.Core.Tests/BrowserAutomationGuardTests.cs`, `tests/MediaStation.Core.Tests/BrowserHostTests.Cdp.cs`, `_bmad-output/initiative-mediastation-mvp/deferred-work.md` i ten plan.

**Manual checks (if no CLI):**
- Plik próbny `tools/zz-guard-probe.ps1` z `ClientWebSocket`: test repo reguły (b) czerwony z nazwą pliku; po usunięciu zielony. Plik nie trafia do commita.

**Live (not-applicable: live checks off):**
- Brak pozycji żywych: ticket nie zmienia aplikacji, skryptów `tools/` ani przeglądarki. Każdy żywy check: `not-applicable`, powód `live checks off`.

**Plan run record (Plan 4.13, ALDER, commit `d504595d759670def1206febd27540f91cf4e274`):**
- `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~No_playwright_package_in_any_project_or_web_package"`: kod 0, 10 s, `total: 1`, `failed: 0`, `skipped: 0`. Log: `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.13-plan-test-1.log`. Brak czerwonych testów.
- `grep -rl ClientWebSocket tools | sort`: 16 plików (15 z listy DW-404 i `tools/MediaStation.Checks.psm1`); `grep -ril` ten sam wynik.
- `git grep -il` każdego słowa zakazanego w `*.csproj`, `*package.json`, `tools/**/*.mjs`, `web/**/*.ts`: jedyne trafienie `spike/package.json` (`playwright`).

**Dev run record (Dev 4.13, ALDER, code commit `a3aa77df5f4ae5442cd49bd3de387c5a24d34ca4`; verification stage off, live checks off):**
- `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~BrowserAutomationGuardTests"`: exit 0, `total: 29`, `failed: 0`, `skipped: 0`. Log: `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.13-dev-test-1.log`. Tests run: the 3 repo tests, the 8 cases of `Every_import_form_of_a_forbidden_framework_is_reported` and the in-memory tests named in Implementation Notes. No red test.
- Probe of AC 2 (file `tools/zz-guard-probe.ps1` with `ClientWebSocket`, not committed, removed after): `dotnet test ... --filter "FullyQualifiedName~No_new_ClientWebSocket_file_in_tools_outside_the_DW_404_list" --no-build` with the file: exit 2, `failed: 1`, the message names `tools/zz-guard-probe.ps1` (log `4.13-dev-test-2.log`; red test `No_new_ClientWebSocket_file_in_tools_outside_the_DW_404_list`, expected). After removal: exit 0, `total: 1`, `failed: 0` (log `4.13-dev-test-3.log`).
- `grep -rl ClientWebSocket tools | sort`: 16 files, the 15 of the DW-404 list and `tools/MediaStation.Checks.psm1`; equal to the list in the test.
- `git grep -n No_playwright_package_in_any_project_or_web_package -- src tests tools web`: no hits (exit 1).
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.13`: exit 0, last line `GATE PASS`; log `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.13-dev-test-4.log`. `DOTNET passed=6327 failed=0 skipped=0 desktopExcluded=110`; step `dotnet-test` 149.5 s (the only full `dotnet test`, filter `Category!=Desktop`). Wall time 2636 s, of which about 28 min the run waited for the mutex `Local\MediaStation.Gate` (another gate run, 4.19m, held it); the steps themselves took about 950 s (epic baseline 1026 s; 4.12: 1087 s). No red test.
- `git diff --stat d504595d759670def1206febd27540f91cf4e274 HEAD` (without the epic folder): see `## Auto Run Result`, stage dev.
- Live items: `not-applicable`, reason `live checks off` / `verification stage off`.
## Auto Run Result

### Etap plan (bmad-build-auto, route `full`, „Halt after planning”), ALDER, 2026-12-06

- Status: `ready-for-dev`. Plan spełnia standard Ready for Development; bramka planu sprawdzona po zapisie.
- Baza: `d504595d759670def1206febd27540f91cf4e274` (przodek `HEAD`, sprawdzone `git merge-base --is-ancestor`). Maszyna: ALDER (`B760 Pro RS/D4`).
- Bieg bazowy: istniejący strażnik zielony (`4.13-plan-test-1.log`). Kod produktu bez zmian.
- `followup_review_recommended` zostaje `false` (ustawia go tylko Finalize etapu 4).
- Decyzje `(auto)` w `## Design Notes`: usunięcie starego testu, import jako specyfikator, pełny tekst `*.csproj` i `package.json`, skan od korzenia z listą pomijanych folderów, rozszerzenia reguły `ClientWebSocket`.

### Etap dev (bmad-build-auto, route `full`, review `thorough`), ALDER, 2026-12-06

- Summary: new L0 guard `BrowserAutomationGuardTests` with the two rules of AD-19 and DW-404 as pure functions of the file texts, in-memory tests for every row of the matrix, two repo tests with scan controls and a list test; the old test `No_playwright_package_in_any_project_or_web_package` is removed; DW-404 has the `Update` line. No product code and no file of `tools/` changed.
- Files changed (base `d504595d`, code commit `a3aa77df5f4ae5442cd49bd3de387c5a24d34ca4`):
  - `tests/MediaStation.Core.Tests/BrowserAutomationGuardTests.cs`: new, 29 test cases.
  - `tests/MediaStation.Core.Tests/BrowserHostTests.Cdp.cs`: the old test removed (16 lines).
  - `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: one `Update` line under DW-404.
  - This plan: tasks ticked, notes, run record, triage log.
- `git diff --stat d504595d… HEAD` without the epic folder:
 .../initiative-mediastation-mvp/deferred-work.md   |   1 +
 .../BrowserAutomationGuardTests.cs                 | 527 +++++++++++++++++++++
 .../BrowserHostTests.Cdp.cs                        |  16 -
 3 files changed, 528 insertions(+), 16 deletions(-)
- Review: lenses `blind-hunter`, `edge-case-hunter`, `verification-gap`, `intent-alignment`; 29 findings, high 0, medium 0, low 12, false 17, maybe-false 0. Patches applied: 0. Deferred: 0 (no `DW-NEW-4.13-<k>` entry). Rejected: all 29, each with its reason in `## Review Triage Log` (main reasons: the contract fixes the file kinds, the forms of import and the skip list; a framework import needs a `package.json` dependency that rule (a) reads; the stale sentence in the architecture is outside this ticket).
- Follow-up review recommendation: `false` (no patch; patched counts: high 0, medium 0, low 0).
- Verification: see the dev run record in `## Verification` (guard tests 29/29, AC 2 probe red then green, `grep` 16 files, `git grep` no hits, gate `GATE PASS`, `DOTNET passed=6327 failed=0 skipped=0`). Live items `not-applicable` (`live checks off`, `verification stage off`).
- Residual risks: (1) rule (a) does not read `web/**/*.tsx` (11 files in `web/shell/src`), `*.mts` or `*.js` imports; the ticket names `web/**/*.ts`, and a framework must still be in a `package.json`. (2) The architecture `architecture-mediastation.md:1062` still says that the test `No_playwright_package_in_any_project_or_web_package` checks only the first word; it needs a one-line update by the architecture owner. (3) The list can swap an entry at the same count; a reviewer sees it in the diff.