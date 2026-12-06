---
title: 'Strażnik L0: zakazane frameworki i lista 15 plików z ClientWebSocket (DW-404)'
type: feature
ticket: '13'
created: '2026-12-06'
status: ready-for-dev
baseline_revision: 'd504595d759670def1206febd27540f91cf4e274'
route: full
route_source: pinned
risk: low
review: ''
review_source: ''
lenses_ran: []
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
- [ ] `tests/MediaStation.Core.Tests/BrowserAutomationGuardTests.cs` -- nowa klasa: tablica słów, lista DW-404, wyjątek nazwany, skan plików repo, dwie czyste funkcje reguł, dwa testy repo z kontrolą skanu, test listy (najwyżej 15, bez powtórzeń, wyjątek poza listą), testy w pamięci dla każdego wiersza macierzy -- Done when 3, AD-19, verify (1)-(3).
- [ ] `tests/MediaStation.Core.Tests/BrowserHostTests.Cdp.cs` -- usunąć `No_playwright_package_in_any_project_or_web_package` -- jedna reguła w jednym miejscu.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- linia `Update` w DW-404 -- verify (4).

**Acceptance Criteria:**
- Given gałąź ze zmianą na ALDER, when biegnie `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~BrowserAutomationGuardTests"`, then kod 0, `failed: 0`, `skipped: 0`, a wśród wykonanych są oba testy repo i przypadki ujemne z macierzy (nazwy w planie).
- Given ta sama gałąź i tymczasowy plik `tools/zz-guard-probe.ps1` z `ClientWebSocket` w drzewie roboczym, when biegnie test repo reguły (b), then test jest czerwony, a komunikat ma `tools/zz-guard-probe.ps1`; po usunięciu pliku test jest zielony (sprawdzenie ręczne dev, plik nie trafia do commita).
- Given ta sama gałąź, when biegnie `grep -rl ClientWebSocket tools | sort`, then wynik to 15 plików listy i `tools/MediaStation.Checks.psm1`, równy liście w planie i w teście.
- Given ta sama gałąź, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.13`, then kod 0 i ostatnia linia `GATE PASS`; krok `dotnet-test` biegnie z `--filter "Category!=Desktop"`, linia `DOTNET` ma `failed=0 skipped=0`.
- Given ta sama gałąź, when czytam wpis DW-404 w `deferred-work.md`, then ma linię `Update 2026-12-06 (auto), Dev 4.13 …` z odsyłaczem do ticketu 4.13, `status: open` i ten sam `owner`; pozostały tekst wpisu bez zmian (`git diff` pokazuje tylko dodaną linię).

## Implementation Notes

## Plan Change Log

## Review Triage Log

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

## Auto Run Result

### Etap plan (bmad-build-auto, route `full`, „Halt after planning”), ALDER, 2026-12-06

- Status: `ready-for-dev`. Plan spełnia standard Ready for Development; bramka planu sprawdzona po zapisie.
- Baza: `d504595d759670def1206febd27540f91cf4e274` (przodek `HEAD`, sprawdzone `git merge-base --is-ancestor`). Maszyna: ALDER (`B760 Pro RS/D4`).
- Bieg bazowy: istniejący strażnik zielony (`4.13-plan-test-1.log`). Kod produktu bez zmian.
- `followup_review_recommended` zostaje `false` (ustawia go tylko Finalize etapu 4).
- Decyzje `(auto)` w `## Design Notes`: usunięcie starego testu, import jako specyfikator, pełny tekst `*.csproj` i `package.json`, skan od korzenia z listą pomijanych folderów, rozszerzenia reguły `ClientWebSocket`.
