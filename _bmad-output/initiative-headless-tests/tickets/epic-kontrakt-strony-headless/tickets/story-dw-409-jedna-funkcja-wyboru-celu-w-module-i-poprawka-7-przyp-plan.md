---
title: 'DW-409: jedna funkcja wyboru celu w module i poprawka 7 przypadków Edge (port 0)'
type: bugfix
ticket: '6'
created: '2026-12-06'
status: built
baseline_revision: 'ba3f8fcdfdb3b0cd45fafc95cfdba836157676f7'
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

**Problem:** Siedem przypadków Edge headless w `tools/check-checks-module.ps1` jest czerwonych (DW-409): filtr celu `type -eq 'page'` bez `devtools://` widzi w Edge 158 dwie strony (`edge://sync-confirmation-dialog/` i `about:blank`), a ten sam filtr stoi w procesie przechwytywacza `Start-FetchInterceptor` modułu. Przypadki biorą też stały port 9228 i mają `SKIP` przy zajętym porcie, a nie ma sposobu, żeby uruchomić same te przypadki bez przypadków pulpitu.

**Approach:** Dodać do `tools/MediaStation.Checks.psm1` jedną funkcję `Select-CdpPageTarget` z regułą `selectPageTarget` z `tools/cdp.mjs` i użyć jej w przechwytywaczu i w bloku przypadków Edge. Przypadki biorą `--remote-debugging-port=0` i port z pliku `DevToolsActivePort`. Nowy przełącznik `-EdgeOnly` uruchamia tylko te 7 przypadków. Lista odroczona i bramka zostają bez zmian (ticket 7).

## Boundaries & Constraints

**Always:**
- Reguła `Select-CdpPageTarget -Targets <lista>` (jak `tools/cdp.mjs:30-36`): liczy się tylko cel z `type` równym `page` (wielkość liter ma znaczenie). Wygrywa pierwszy z `url` równym `about:blank`. Bez niego wygrywa pierwszy, którego `url` jest tekstem i nie zaczyna się od `edge://` ani `devtools://` (porównanie `Ordinal`). Brak takiego celu, lista pusta albo `$null` to wyjątek z liczbą celów i liczbą celów `page`. Funkcja zwraca obiekt celu bez zmian (z `webSocketDebuggerUrl`). Działa na wyniku `ConvertFrom-Json` z `/json/list` w 5.1 i w 7.
- Funkcja jest eksportowana z modułu i jest na liście `$moved` w `check-checks-module.ps1` (przypadek `import` porównuje eksporty z tą listą).
- Przechwytywacz (skrypt w `Start-FetchInterceptor`) wybiera cel tylko przez `Select-CdpPageTarget`; pętla czekania (10 s, przerwa 200 ms) zostaje; po limicie wyjątek z portem i komunikatem funkcji.
- Blok przypadków Edge: Edge z flagami jak dziś, tylko `--remote-debugging-port=0` zamiast `--remote-debugging-port=9228`. Port to linia 1 pliku `<profil>\DevToolsActivePort`, czytana w `Wait-For` (limit 20 s; plik w trakcie zapisu to „jeszcze nie”). Ten port idzie do `/json/list` i do `Start-FetchInterceptor -Port`. Cel połączenia testu to wynik `Select-CdpPageTarget`. Sprawdzenie „port zajęty” (`$livePortBusy`) i jego `SKIP` znikają.
- Blok przypadków Edge jest jedną funkcją skryptu (np. `Invoke-EdgeHeadlessCases`), wołaną w zwykłym biegu w tym samym miejscu co dziś i w biegu `-EdgeOnly`. Wywołania `Report -Name '<przypadek>'` siedmiu przypadków zostają w gałęzi, którą `-NoDesktop` omija (`if ($NoDesktop) { } elseif … else { … }`), więc przypadek `nodesktop-cases-in-branch` przechodzi.
- Nowa stała lista `$edgeHeadlessCases` (literał `@(...)` 7 nazw) to źródło nazw dla `-EdgeOnly` i dla linii braku Edge. `$deferredEdgeCases` zostaje bez zmian (te same 7 nazw, ta sama postać literału na początku linii, bo czyta ją `RunGatesScriptTests`). Nowy przypadek (np. `edge-cases-list`, biegnie zawsze poza `-EdgeOnly`): każda nazwa `$deferredEdgeCases` jest w `$edgeHeadlessCases`, a każda nazwa `$edgeHeadlessCases` ma wywołanie `Report -Name '<nazwa>'` w AST skryptu.
- `-EdgeOnly`: skrypt wypisuje linię `edition`, ładuje cały moduł, uruchamia tylko funkcję przypadków Edge i kończy werdyktem jak dziś (`FAILED: <n> problem(s)` i kod 1 albo `All module cases passed.` i kod 0). Bez przypadków pulpitu, bez strażnika AST, bez innych przypadków. Każda z 7 nazw ma dokładnie jedną linię `CASE`; nazwa bez linii po biegu dostaje `CASE FAIL` z powodem „no result”. Brak `msedge.exe` pod `-EdgeOnly` to `CASE FAIL` każdej z 7 nazw z powodem `msedge.exe not found`, nie `SKIP`.
- `-EdgeOnly` razem z `-NoDesktop`: linia z powodem i kod 1, bez linii `CASE`.
- Zwykły bieg i bieg `-NoDesktop` bez zmian wyniku poza tym ticketem: `-NoDesktop` dalej daje 7 linii `CASE SKIP <przypadek>: deferred DW-409`, `NODESKTOP excluded=8` i `DEFERRED excluded=7`; zwykły bieg bez Edge dalej daje `SKIP` z powodem `msedge.exe not found` (zmiana na FAIL to ticket 7).
- Opis w nagłówku skryptu (`.DESCRIPTION`, `.PARAMETER`, `.EXAMPLE`) i komentarze zgadzają się z kodem: port 0, `DevToolsActivePort`, `Select-CdpPageTarget`, `-EdgeOnly`; bez słowa o porcie 9228 przy `fetch-interceptor-live-*`.
- Oba pliki zostają ASCII, CRLF, bez BOM (5.1 czyta plik bez BOM jako ANSI). Edycje przez narzędzie PowerShell albo skrypt w pliku; po każdej edycji `git diff --stat` (AGENTS.md, „Known pitfalls”).

**Never:**
- Zmiana `tools/run-gates.ps1`, jego testów (`RunGatesScriptTests`, `RunGatesSelfTestTests`), opróżnienie `$deferredEdgeCases`, zmiana `$allowedSkipReasons`, pola `deferred=`, zaślepek self-testu bramki i wpisu DW-409 (ticket 7). Wpis DW-410.
- Zmiana `Start-CheckBrowser` (warunek „jedna strona na `about:blank`” to warunek adopcji przez host, AD-13; patrz Design Notes), `tools/cdp.mjs`, `tools/cdp.d.mts`, plików `web/` (ticket 4.4 biegnie obok), `tools/coverage-map.json`, `tools/test-coverage-map.ps1`.
- Przejście innych skryptów z listy DW-404 na nową funkcję (wiersz Deferred „15 plików”). DW-464, DW-465.
- Nowa flaga Edge, Edge z oknem, konto Netflix, żywy check `tools/check-*`, aplikacja MediaStation, przypadki pulpitu (bieg `check-checks-module.ps1` bez `-NoDesktop` i bez `-EdgeOnly`), testy `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Wybór: okno synchronizacji | `page edge://sync-confirmation-dialog/`, `page about:blank` | cel `about:blank` | — |
| Wybór: `about:blank` wygrywa | `page https://a.example/`, `page about:blank` | cel `about:blank` | — |
| Wybór: bez `about:blank` | `page devtools://devtools/x`, `page edge://newtab/`, `page https://a.example/` | cel `https://a.example/` (pomija `devtools://` i `edge://`) | — |
| Wybór: cele nie-`page` | `background_page chrome-extension://…`, `service_worker …`, `page about:blank` | cel `about:blank` | — |
| Wybór: `url` nie tekst | `page` bez `url`, `page https://b.example/` | cel `https://b.example/` | — |
| Wybór: z JSON | tekst JSON listy jak `/json/list` (3 cele) po `ConvertFrom-Json`, w 5.1 i 7 | ten sam cel co dla obiektów | — |
| Wybór: bez strony | `@()`; `$null`; tylko `background_page`/`service_worker`; tylko `page` `edge://` i `devtools://` | — | wyjątek z liczbą celów |
| `-EdgeOnly`, Edge jest | ALDER, Edge 158 | 7 linii `CASE PASS`, 0 `CASE SKIP`, 0 `CASE FAIL`, brak linii przypadków `$desktopCases`, kod 0; po biegu żaden `msedge.exe` z `check-fetch-live-` w linii poleceń | — |
| `-EdgeOnly`, brak Edge | `ProgramFiles`, `ProgramFiles(x86)`, `LOCALAPPDATA` procesu wskazują pusty katalog | 7 linii `CASE FAIL` z `msedge.exe not found`, 0 `CASE SKIP`, kod 1 | — |
| `-EdgeOnly -NoDesktop` | oba przełączniki | linia z powodem, 0 linii `CASE`, kod 1 | — |
| `-NoDesktop` | bramka | jak dziś: 8 × `SKIP …: -NoDesktop`, 7 × `SKIP …: deferred DW-409`, `NODESKTOP excluded=8`, `DEFERRED excluded=7`, plus nowe przypadki wyboru celu i `edge-cases-list` jako `CASE PASS` | — |
| Drugi przechwytywacz | strona testu po nawigacjach (już nie `about:blank`) i okno `edge://sync-confirmation-dialog/` | cel to strona testu (druga reguła), przypadek `body-file-answers` przechodzi | — |
| Brak `DevToolsActivePort` w 20 s | Edge nie pisze pliku | wyjątek w bloku; `CASE FAIL fetch-interceptor-live` (jak dziś przy błędzie), sprzątanie w `finally` | — |

</intent-contract>

## Code Map

- `tools/MediaStation.Checks.psm1` -- moduł (1711 linii, CRLF, ASCII). Dodać `Select-CdpPageTarget` obok pomocników CDP (po `Get-CdpJson`, `:1114-1123`). `Start-FetchInterceptor` `:1179-1306`: skrypt przechwytywacza importuje moduł (`:1204`), a pętla wyboru celu `:1207-1216` ma dziś filtr DW-409 i `$pages.Count -eq 1`; zamienić na `Select-CdpPageTarget`, poprawić komentarz `:1181` („the one `page` target”). `Export-ModuleMember` w `:1711` (jedna długa linia): dopisać nazwę. `Start-CheckBrowser` `:1125-1164` (ten sam filtr w `:1150`): nie zmieniać. `Get-CheckEdgeExe` `:1546-1555` ('' gdy brak Edge): użyć w bloku Edge zamiast własnej listy ścieżek (`check-checks-module.ps1:1617-1621`). `Wait-For` `:91-102`.
- `tools/check-checks-module.ps1` -- self-test modułu (1945 linii, CRLF, ASCII; nazwa z polską literą w `$temp` przez `[char]0x0105`). `param([switch]$NoDesktop)` `:147`; `$moved` `:151` (dopisać `Select-CdpPageTarget`); listy `$desktopCases`/`$deferredEdgeCases` `:160-172` (dodać `$edgeHeadlessCases` obok); `Report` `:174-178` (`$script:failures`); linia `edition` i `SKIP` pod `-NoDesktop` `:297-301` (tu wejście `-EdgeOnly` i odmowa obu przełączników); strażnik AST `Get-NoDesktopBranchProblems` `:238-295` i jego przypadki `:303-340` (bez zmian); pełny import modułu `:848-860`; `$slowOrigin` `:1550` (jedna definicja, dostępna dla `-EdgeOnly`); blok Edge `:1616-1703` (port `:1622-1626`, `$livePages` `:1637-1642`, `Wait-For` `:1643`, `Start-FetchInterceptor -Port` `:1646`, `:1687`, połączenie `:1650`) przenieść do funkcji; werdykt `:1938-1945`; nagłówek `:81-85`, `:124-136`, `:141-146`. Przypadki wyboru celu dopisać jako zwykłe przypadki (poza gałęziami `-NoDesktop`), np. przy przypadkach `fetch-paused-action-*` `:1549-1566`.
- `tools/cdp.mjs:25-36` -- wzór reguły i komentarz („the PowerShell module gets the same rule in ticket 6; change both together”). Tylko do odczytu.
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs:199-236` -- czyta literał `^\$deferredEdgeCases = @\(` z tekstu skryptu; `:312` -- wiersz `check-checks-module` w tabeli bramki ma argument `-NoDesktop`. Nie zmieniać; literał listy odroczonej zostaje.
- `tools/test-coverage-map.ps1` -- czyta `$desktopCases` z AST (bijekcja z `desktop:check-checks-module#<przypadek>`). Nowa lista `$edgeHeadlessCases` nie ma pozycji `desktop:`; nie zmieniać.
- `tools/run-gates.ps1` -- uruchamia `check-checks-module.ps1 -NoDesktop` w 5.1 i 7, liczy `CASE SKIP` z powodami `-NoDesktop` i `deferred DW-409`. Nie zmieniać.
- `tools/check-hotfix-driver.ps1`, `tools/check-smoke.ps1`, `tools/check-supervise.ps1`, `tools/check-browserhost-adopt.ps1` -- żywe checki, które wołają `Start-FetchInterceptor`/`Start-CheckBrowser`; nie zmieniać, nie uruchamiać (live checks off).

## Tasks & Acceptance

**Execution:**
- [x] `tools/MediaStation.Checks.psm1` -- dodać `Select-CdpPageTarget` według Always (komentarz: reguła DW-409, ta sama co `selectPageTarget` w `tools/cdp.mjs`, zmieniać razem); eksport w `Export-ModuleMember`; pętla celu przechwytywacza na nowej funkcji, komentarz `Start-FetchInterceptor` poprawiony. -- jedna funkcja wyboru celu (AD-19 „CDP w PowerShell”), przechwytywacz nie pada na dwóch stronach.
- [x] `tools/check-checks-module.ps1` -- `param([switch]$NoDesktop, [switch]$EdgeOnly)`; `Select-CdpPageTarget` w `$moved`; `$edgeHeadlessCases`; przypadki wyboru celu z I/O Matrix (wiersze „Wybór”, np. `select-cdp-page-target-*`) i `edge-cases-list`; blok Edge jako funkcja z portem 0, `DevToolsActivePort`, `Get-CheckEdgeExe` i `Select-CdpPageTarget`, bez `$livePortBusy`; wejście `-EdgeOnly` i odmowa `-EdgeOnly -NoDesktop`; nagłówek i komentarze zgodne z kodem. -- verify (1), (2), (3).
- [x] `_bmad-output/.../story-dw-409-…-plan.md` -- zapis komend, kodów wyjścia, commitu i logów w `## Verification`; czas biegu `-EdgeOnly` w obu edycjach (dane dla ticketu 7, AD-20 „Czas bramki”). -- dowód.

**Acceptance Criteria:**
- Given gałąź z całą zmianą na ALDER, when biegnie `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` i to samo w `pwsh`, then kod 0 w obu, każdy przypadek `select-cdp-page-target-*` i `edge-cases-list` ma `CASE PASS`, a linie `NODESKTOP excluded=8`, `DEFERRED excluded=7` i 7 linii `CASE SKIP <przypadek>: deferred DW-409` są jak w biegu bazowym.
- Given ALDER z Edge 158 (headless, profil tymczasowy, bez konta), when biegnie `tools/check-checks-module.ps1 -EdgeOnly` w 5.1 i w `pwsh`, then w każdej edycji kod 0, 7 linii `CASE PASS` dokładnie z nazwami `$edgeHeadlessCases`, 0 linii `CASE SKIP`, 0 `CASE FAIL`, żadnej linii `SKIP fetch-interceptor-live`, żadnej linii z nazwą przypadku `$desktopCases`, a po biegu `@(Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" | Where-Object CommandLine -like '*check-fetch-live-*').Count` = 0.
- Given proces `pwsh` z `ProgramFiles`, `ProgramFiles(x86)` i `LOCALAPPDATA` ustawionymi na pusty katalog tymczasowy, when biegnie w nim `tools/check-checks-module.ps1 -EdgeOnly`, then kod 1, 7 linii `CASE FAIL` z `msedge.exe not found` i 0 `CASE SKIP`; plik repo bez zmian.
- Given ten sam skrypt, when biegnie z `-EdgeOnly -NoDesktop`, then kod 1 i 0 linii `CASE`.
- Given gałąź z całą zmianą, when biegnie `git grep -n "9228" -- tools/check-checks-module.ps1`, then każde trafienie leży w przypadkach `check-browser-arguments-match-source` i `start-check-browser-refuses-*` (argumenty przeglądarki kontroli), żadne w funkcji przypadków Edge ani w opisie `fetch-interceptor-live-*`.
- Given gałąź z całą zmianą, when biegnie `git grep -nE "StartsWith\('devtools://'\)" -- tools/MediaStation.Checks.psm1 tools/check-checks-module.ps1`, then jedyne trafienie to `Start-CheckBrowser` w module.
- Given gałąź z całą zmianą na ALDER, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.6`, then `GATE PASS`, kod 0, `PASS dotnet-test` (filtr `Category!=Desktop`), `PASS check-checks-module [5.1]` i `[7]`, a linia `CHECKS` ma `failed=0 desktopExcluded=16 deferred=14` (lista odroczona i jej linie `SKIP` bez zmian).

## Implementation Notes

- Maszyna: ALDER (B760 Pro RS/D4, Windows 11 Home), 2026-12-06. Baza `ba3f8fcdfdb3b0cd45fafc95cfdba836157676f7`; plan na `8416f3a`. W świeżym worktree brakowało ignorowanego przez git `_bmad/custom/config.user.toml` (`tickets.py find` kończył się błędem „no active initiative”): skopiowany z głównego checkoutu (plik poza gitem).
- `tools/MediaStation.Checks.psm1`: `Select-CdpPageTarget` (reguła `selectPageTarget` z `tools/cdp.mjs`; `ForEach-Object { $_ }` rozwija listę, którą 5.1 podaje jako jeden obiekt); eksport; skrypt przechwytywacza woła ją w pętli 10 s (po limicie wyjątek `no page target on port <port>: <komunikat funkcji>`); komentarz `Start-FetchInterceptor`. `Start-CheckBrowser` bez zmian (decyzja planu, AD-13).
- `tools/check-checks-module.ps1`: `param([switch]$NoDesktop, [switch]$EdgeOnly)`; `Select-CdpPageTarget` w `$moved`; nowa lista `$edgeHeadlessCases` (7 nazw) i `$slowOrigin` na górze (jedna definicja); funkcje `Get-LiveEdgeTargets`, `Wait-DevToolsActivePort` (port z linii 1 pliku, w `Wait-For` 20 s; plik bez drugiej linii to „jeszcze nie”) i `Invoke-EdgeHeadlessCases` (`-MissingEdgeIsFailure`); wywołanie w zwykłym biegu w tym samym miejscu co dawny blok (gałąź `if ($NoDesktop) { } elseif … else`, więc `nodesktop-cases-in-branch` przechodzi). Wejście `-EdgeOnly` (po linii `edition`) i odmowa `-EdgeOnly -NoDesktop`. Nowe przypadki: `select-cdp-page-target-*` (8 wyborów, `-from-json`, 4 odmowy), `devtools-active-port-*` (7), `edge-cases-list`, `edge-only-refuses-nodesktop`, `edge-only-without-edge-fails`. Nagłówek (`.DESCRIPTION`, `.PARAMETER`, `.EXAMPLE`) zgodny z kodem; `9228` zostaje tylko w przypadkach parametrów przeglądarki kontroli.
- Zmiana wobec szkicu planu: dodane `devtools-active-port-*` i dwa przypadki kontraktu `-EdgeOnly` (dziecko tej samej edycji), bo wiersze „Brak `DevToolsActivePort` w 20 s”, „`-EdgeOnly`, brak Edge” i „`-EdgeOnly -NoDesktop`” I/O Matrix musiały mieć test, a nie tylko ręczny bieg (Matrix Test Audit). Wiersz „`-EdgeOnly`, Edge jest” ma test tylko w komendzie planu (startuje Edge, więc nie wchodzi do bramki).
- Zapis ASCII, CRLF, bez BOM sprawdzony po każdej edycji (bajty); edycje skryptem z pliku (`%TEMP%\mediastation-briefs\4.6-dev-edit-*.ps1`, poza repo).
- Bramka (`run-gates.ps1 -Ref 4.6`) była dwa razy zatrzymana przeze mnie (taskkill procesów z `-Ref 4.6`), bo zmieniałem skrypt, który ona uruchamia; wynik liczy się z biegu 21 na końcowym drzewie. Bieg 21 czekał na `Local\MediaStation.Gate` (bramka biletu 4.4 w innym worktree).

## Plan Change Log

## Review Triage Log

### 2026-12-06 — Review pass
- verdicts: 23 findings — high 0, medium 0, low 11, false 12, maybe-false 0
- findings:
  - `[false]` `[reject]` (Blind Hunter 1) `Get-CheckEdgeExe` może zwrócić `$null`, więc `$liveEdge -eq ''` nie złapie braku Edge — funkcja zwraca `''` (`MediaStation.Checks.psm1`, `Get-CheckEdgeExe`), a bieg bez Edge (log 20) daje 7 × `CASE FAIL … msedge.exe not found`.
  - `[false]` `[reject]` (Blind Hunter 2) `Wait-DevToolsActivePort -Seconds 0.3` może zaokrąglić się do 0 — `Wait-For` ma `[double]$Seconds`; przypadki `devtools-active-port-file-with-two-lines` i `-crlf` przechodzą na 0,3 s.
  - `[low]` `[reject]` (Blind Hunter 3) test i przechwytywacz wybierają cel osobno, drugi `about:blank` mógłby się pojawić między wyborami — headless Edge sam nie otwiera kart; wiele przebiegów (logi 3, 4, 10, 11, 17, 18) bez rozjazdu; poprawka to nowy parametr `Start-FetchInterceptor` (więcej niż prosta poprawka).
  - `[low]` `[reject]` (Blind Hunter 4) brak sprawdzenia `webSocketDebuggerUrl` — reguła ma być ta sama co w `cdp.mjs`, a ticket każe zwrócić cel bez zmian; cel strony z `/json/list` ma pole; poprawka rozjechałaby obie reguły.
  - `[low]` `[reject]` (Blind Hunter 5) nic nie pilnuje zgodności reguły z `cdp.mjs` — komentarze w obu plikach każą zmieniać razem; test zgodności wymaga Node w self-teście modułu i dotyka `cdp.mjs` (Never); poza zakresem ticketu.
  - `[false]` `[reject]` (Blind Hunter 6) dwie listy z tymi samymi nazwami — to decyzja planu (Design Notes): ticket 4.7 opróżnia `$deferredEdgeCases`, a `-EdgeOnly` dalej potrzebuje nazw; zgodność pilnuje `edge-cases-list`.
  - `[false]` `[reject]` (Blind Hunter 7) „jedna linia CASE na nazwę” a dodatkowy `fetch-interceptor-live` w `catch` — dodatkowy przypadek ma własną nazwę poza 7; każda z 7 nazw ma jedną linię (`-EdgeOnly` uzupełnia `no result`). Zwykły bieg bez uzupełnienia to zakres planu.
  - `[low]` `[reject]` (Blind Hunter 8) `Wait-DevToolsActivePort` nie sprawdza `HasExited` procesu Edge — skutek to 20 s oczekiwania w rzadkim błędzie startu; poprawka to nowy parametr.
  - `[false]` `[reject]` (Blind Hunter 9) odmowa `-EdgeOnly -NoDesktop` bez linii `CASE` i brak zmian w `run-gates.ps1` — to wymaganie planu (wiersz „`-EdgeOnly -NoDesktop`”); `run-gates.ps1` jest w Never.
  - `[false]` `[reject]` (Blind Hunter 10) inne kopie wyboru celu i stary komunikat — `git grep "no single page target"` w `tools tests web src` nie trafia nigdzie; `Start-CheckBrowser` zostaje (decyzja planu, AD-13); migracja skryptów z listy DW-404 jest poza zakresem.
  - `[low]` `[reject]` (Blind Hunter 11) cienkie przypadki wyboru (dwa `about:blank`, `Edge://`, `chrome-error://`) — reguła jest tak samo prosta jak w `cdp.mjs`; dodatkowe przypadki nie pilnują nowej gałęzi kodu.
  - `[false]` `[reject]` (Blind Hunter 12) uwagi o formacie (brak pustej linii, pusta linia po `try {`) — przed `function Start-CheckBrowser` jest pusta linia, w `Invoke-EdgeHeadlessCases` nie ma pustej linii po `try {` (sprawdzone w pliku).
  - `[low]` `[reject]` (Edge Case Hunter 1) wyścig wyboru celu między testem a przechwytywaczem — jak Blind Hunter 3.
  - `[low]` `[reject]` (Edge Case Hunter 2) wyjątek poza `try` (np. `Get-CheckEdgeExe`) kończy skrypt przed uzupełnieniem `no result` — skutek to też kod wyjścia ≠ 0 z błędem na ekranie; funkcje nie rzucają w zwykłych warunkach.
  - `[low]` `[reject]` (Edge Case Hunter 3) licznik w komunikacie wyjątku pomija wpisy `$null` — `/json/list` nie zwraca wpisów `$null`; różnica dotyczy tylko tekstu błędu.
  - `[low]` `[patch]` (Verification Gap 1) kontrakt `-EdgeOnly` (odmowa z `-NoDesktop`, `CASE FAIL` bez Edge) bez testu — dodane `edge-only-refuses-nodesktop` i `edge-only-without-edge-fails` (dziecko tej samej edycji; bez Edge w dziecku przez puste `ProgramFiles`, `ProgramFiles(x86)` i `LOCALAPPDATA`); oba `CASE PASS` w 5.1 i 7 (logi 15, 16).
  - `[low]` `[reject]` (Verification Gap 2) skrypt przechwytywacza (pętla wyboru) sprawdza tylko żywy Edge, a bramka go nie uruchamia — luka jest krótka: ticket 4.7 wprowadza 7 przypadków do bramki; do tego czasu pilnuje ich `-EdgeOnly` (logi 17, 18); test z zaślepką serwera `/json/list` to nowa infrastruktura i 10 s czekania w bramce.
  - `[false]` `[reject]` (Verification Gap, inne 1) `Start-CheckBrowser` ma własną regułę „jedna strona na `about:blank`” — decyzja planu (Design Notes, AD-13: warunek przed adopcją przez host).
  - `[false]` `[reject]` (Verification Gap, inne 2) ADR mówi, że brak `msedge.exe` ma być FAIL, a zwykły bieg daje `SKIP` — zgodne z planem do ticketu 4.7 (jego opis (b)); pod `-EdgeOnly` jest FAIL.
  - `[false]` `[reject]` (Intent Alignment a) zmiana skryptu przechwytywacza wykracza poza wąskie czytanie — bez niej 7 przypadków nie przejdzie w Edge 158 (dwie strony: `edge://sync-confirmation-dialog/` i `about:blank`); to wymaganie Verify (2) i tytułu „jedna funkcja wyboru celu w module”.
  - `[false]` `[reject]` (Intent Alignment b) bramka drukuje nowe linie `CASE PASS` (`select-cdp-page-target-*`, `edge-cases-list` i inne) — plan (I/O Matrix, wiersz `-NoDesktop`) wymaga ich; linie `SKIP … deferred DW-409`, `NODESKTOP excluded=8` i `DEFERRED excluded=7` bez zmian (logi 15, 16).
  - `[low]` `[reject]` (Intent Alignment c) test i przechwytywacz wybierają cel osobno — jak Blind Hunter 3.
  - `[false]` `[reject]` (Intent Alignment d) brak Edge to `SKIP` w zwykłym biegu i `FAIL` w `-EdgeOnly` — zgodne z planem (Design Notes, 2026-12-06 (auto)); ticket 4.7 zmienia zwykły bieg.

## Design Notes

- Sonda (Plan 4.6, 2026-12-06, ALDER B760 Pro RS/D4, Edge 158.0.4370.61; skrypt poza repo `%TEMP%\mediastation-briefs\4.6-plan-probe\probe.ps1`, log `probe-2.log`; flagi przypadków z `--remote-debugging-port=0`, 5.1 i 7): `DevToolsActivePort` po 223–243 ms (linia 1: port, linia 2: `/devtools/browser/<id>`). Po ok. 0,37 s `/json/list` ma jedną `page` `about:blank`, 4 `background_page` i 3 `service_worker` wbudowanych rozszerzeń. Od ok. 1 s do końca (5 s) dochodzi `page edge://sync-confirmation-dialog/`, pierwsza na liście. DW-409 jest więc odtworzony także na `.61` (Plan 4.3 widział jedną stronę, bo patrzył przed 1 s). Po `taskkill /T /F` 0 procesów, katalog usunięty. Wniosek: dzisiejszy `Wait-For … Count -eq 1` może złapać okno przed 1 s, ale przechwytywacz startuje później i widzi dwie strony.
- Decision (2026-12-06 (auto), Plan 4.6): `Start-CheckBrowser` zostaje przy warunku „jedna strona `page` na `about:blank`”. To warunek przed adopcją przeglądarki przez MediaStation (AD-13), a host (`src/MediaStation.App/Hosts/Browser/CdpTargets.cs`) odrzuca tylko `devtools://`; luźniejszy warunek ukryłby przed hostem stan z dwiema stronami. AD-19 mówi „Moduł i nowy kod używają jej od epiki 4”; ta różnica idzie do Winstona (Open).
- Decision (2026-12-06 (auto), Plan 4.6): sposób uruchomienia samych 7 przypadków to przełącznik `-EdgeOnly`, na wzór `-DesktopOnly` z AD-22 (seed dla przypadków pulpitu, jeszcze nie zbudowany). AD-20 i AD-22 nie nazywają przełącznika dla przypadków Edge.
- Decision (2026-12-06 (auto), Plan 4.6): brak `msedge.exe` pod `-EdgeOnly` to FAIL (AD-19: brak Edge to nie pominięcie), bo bieg tylko z `SKIP` dałby kod 0 bez dowodu. W zwykłym biegu i w bramce zostaje `SKIP` do ticketu 7, który zmienia to w bramce (jego opis (b), verify (3)).
- Decision (2026-12-06 (auto), Plan 4.6): `$edgeHeadlessCases` to osobny literał, bo ticket 7 opróżnia `$deferredEdgeCases`, a `-EdgeOnly` dalej potrzebuje nazw. Strażnik AST (`Get-NoDesktopBranchProblems`) tej listy nie czyta; zgodność obu list i wywołania `Report` sprawdza przypadek `edge-cases-list`.
- Szkic funkcji (szczegóły należą do dev):
  ```powershell
  function Select-CdpPageTarget {
      param([object[]]$Targets)
      $all = @($Targets | Where-Object { $null -ne $_ })
      $pages = @($all | Where-Object { [string]$_.type -ceq 'page' })
      $found = $pages | Where-Object { $_.url -is [string] -and $_.url -ceq 'about:blank' } | Select-Object -First 1
      if ($null -eq $found) { $found = $pages | Where-Object { $_.url -is [string] -and -not $_.url.StartsWith('edge://', [StringComparison]::Ordinal) -and -not $_.url.StartsWith('devtools://', [StringComparison]::Ordinal) } | Select-Object -First 1 }
      if ($null -eq $found) { throw "Select-CdpPageTarget: no page target among $($all.Count) targets ($($pages.Count) of type page)" }
      return $found
  }
  ```

## Verification

**Commands:**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` i `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- expected: kod 0; `CASE PASS` dla `select-cdp-page-target-*`, `edge-cases-list`, `import`, `nodesktop-cases-in-branch`; `NODESKTOP excluded=8`, `DEFERRED excluded=7`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -EdgeOnly` i to samo w `pwsh` -- expected: kod 0, 7 × `CASE PASS`, 0 `SKIP`/`FAIL`; zapisać czas biegu każdej edycji. Headless Edge na profilu tymczasowym bez konta to L4, nie żywy check (AD-18, AD-19).
- Po biegach `-EdgeOnly`: `@(Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" | Where-Object CommandLine -like '*check-fetch-live-*').Count` -- expected: `0`.
- `pwsh -NoProfile -Command "$e = Join-Path $env:TEMP ('no-edge-' + [guid]::NewGuid()); New-Item -ItemType Directory $e | Out-Null; $env:ProgramFiles = $e; ${env:ProgramFiles(x86)} = $e; $env:LOCALAPPDATA = $e; & ./tools/check-checks-module.ps1 -EdgeOnly; exit $LASTEXITCODE"` -- expected: kod 1, 7 × `CASE FAIL` z `msedge.exe not found`, 0 `CASE SKIP`.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -EdgeOnly -NoDesktop` -- expected: kod 1, 0 linii `CASE`.
- `git grep -n "9228" -- tools/check-checks-module.ps1` i `git grep -nE "StartsWith\('devtools://'\)" -- tools/MediaStation.Checks.psm1 tools/check-checks-module.ps1` -- expected: jak w AC.
- `git diff --stat ba3f8fcdfdb3b0cd45fafc95cfdba836157676f7 -- tools` -- expected: tylko `tools/MediaStation.Checks.psm1` i `tools/check-checks-module.ps1`; oba pliki dalej CRLF, ASCII, bez BOM.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.6` -- expected: `GATE PASS`, kod 0. Bramka sama biegnie `dotnet test MediaStation.slnx --filter "Category!=Desktop"` raz (krok `dotnet-test`), więc osobnego `dotnet test` nie ma. `tools/run-gates.ps1` bez zmian, więc bez `-SelfTest` bramki.
- Każdy pełny bieg testów: całe wyjście do `%TEMP%\mediastation-briefs\4.6-<etap>-test-<k>.log`; ścieżkę, kod wyjścia, commit i nazwę każdego czerwonego testu zapisać w planie.

**Record (plan, ALDER B760 Pro RS/D4, Windows 11 Home, 2026-12-06, baza `ba3f8fcdfdb3b0cd45fafc95cfdba836157676f7`):**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop`: kod 0, 41 s; 167 `CASE PASS`, 15 `CASE SKIP` (8 `-NoDesktop`, 7 `deferred DW-409`), 0 `CASE FAIL`, `NODESKTOP excluded=8`, `DEFERRED excluded=7`; całe wyjście `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.6-plan-test-1.log`. Brak czerwonych testów.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop`: kod 0, 36 s; te same liczby; `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.6-plan-test-2.log`. Brak czerwonych testów.
- Sonda headless Edge (poza repo, nie test): wynik w Design Notes, log `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.6-plan-probe\probe-2.log` (`probe-1.log`: ten sam bieg z błędem wypisu listy w sondzie).

**Record (dev, ALDER B760 Pro RS/D4, Windows 11 Home, 2026-12-06, baza `ba3f8fcdfdb3b0cd45fafc95cfdba836157676f7`; końcowe drzewo = commit kodu `815b82a9961b53fa6030e4e4e0d6e90403bb214c`; logi w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`):**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop`: kod 0, 52 s; 190 `CASE PASS`, 15 `CASE SKIP` (8 `-NoDesktop`, 7 `deferred DW-409`), 0 `CASE FAIL`; `NODESKTOP excluded=8`, `DEFERRED excluded=7`; `4.6-dev-test-15.log`. Bazowo 167 PASS w 41 s; ostatni bieg szedł obok bramki biletu 4.4.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop`: kod 0, 46 s; te same liczby; `4.6-dev-test-16.log`.
- `powershell … -File tools/check-checks-module.ps1 -EdgeOnly`: kod 0, 7 s; 7 `CASE PASS` z nazwami `$edgeHeadlessCases`, 0 `SKIP`, 0 `FAIL`, brak linii `SKIP fetch-interceptor-live` i brak nazw `$desktopCases`; `4.6-dev-test-17.log`. `pwsh … -EdgeOnly`: kod 0, 10 s; tak samo; `4.6-dev-test-18.log`. Czas dla ticketu 4.7 (AD-20, „Czas bramki”): 7–10 s na jeden bieg `-EdgeOnly`, jeden start Edge.
- Po biegach `-EdgeOnly`: `@(Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" | Where-Object CommandLine -like '*check-fetch-live-*').Count` = `0`.
- `pwsh … -EdgeOnly -NoDesktop`: kod 1, 0 linii `CASE`, linia `FAILED: -EdgeOnly and -NoDesktop cannot be used together…`; `4.6-dev-test-19.log`.
- `pwsh` z `ProgramFiles`, `ProgramFiles(x86)` i `LOCALAPPDATA` na pusty katalog, `-EdgeOnly`: kod 1, 7 × `CASE FAIL` z `msedge.exe not found`, 0 `CASE SKIP`; `4.6-dev-test-20.log`. To samo z pliku w przypadku `edge-only-without-edge-fails` (obie edycje).
- `git grep -n "9228" -- tools/check-checks-module.ps1`: 4 trafienia, wszystkie w `check-browser-arguments-match-source` i `start-check-browser-refuses-*`. `git grep -nE "StartsWith\('devtools://'\)" -- tools/MediaStation.Checks.psm1 tools/check-checks-module.ps1`: jedno trafienie, `Start-CheckBrowser`.
- `git diff --stat ba3f8fcdfdb3b0cd45fafc95cfdba836157676f7 -- tools`: tylko `tools/MediaStation.Checks.psm1` i `tools/check-checks-module.ps1`; oba CRLF, ASCII, bez BOM (bajty).
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.6`: `GATE PASS`; `PASS dotnet-test` 127,0 s (filtr `Category!=Desktop`), `PASS check-checks-module [5.1]` 44,4 s i `[7]` 39,2 s, `PASS selftests` 484,8 s, linia `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=14`; `4.6-dev-test-21.log`. Czerwonych testów nie było w żadnym biegu.
- Logi pośrednie na wcześniejszych stanach drzewa: `4.6-dev-test-1` do `-6` (pierwsza wersja), `-8` do `-13` (po `Wait-DevToolsActivePort`), `-14` (bramka zatrzymana przeze mnie przed łatką po przeglądzie); `-7` pusty (bramka zatrzymana). Bez czerwonych testów w ukończonych biegach.
**Live (not-applicable: live checks off):**
- Żywe checki, które wołają `Start-FetchInterceptor` (`check-hotfix-driver`, `check-smoke`, `check-supervise`): `not-applicable`, powód `live checks off`. Przypadki pulpitu `check-checks-module.ps1` (bieg bez `-NoDesktop` i bez `-EdgeOnly`): `not-applicable`, powód `live checks off`. Headless Edge w `-EdgeOnly` to L4, nie żywy check.

## Auto Run Result

Status: ready-for-dev. Etap plan (bmad-build-auto, route `full`, `Halt after planning.`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `ba3f8fcdfdb3b0cd45fafc95cfdba836157676f7`, 2026-12-06.

- Plan sprawdzony wobec standardu „Ready for Development”: zadania z plikami i akcjami, kolejność według zależności (moduł, potem self-test), AC w Given/When/Then na wyjściu `check-checks-module.ps1` (5.1 i 7), `git grep` i bramce, bez TBD.
- Ticket sprawdzony wobec AD-19, AD-20 i AD-22 (stan 2026-12-06): zgodny. Braki tekstu AD: (1) AD-20 i AD-22 nie nazywają sposobu uruchomienia samych przypadków Edge headless (AD-22 ma seed `-DesktopOnly` tylko dla pulpitu); plan wybiera `-EdgeOnly` (auto). (2) AD-19 mówi, że moduł używa jednej funkcji wyboru celu, a `Start-CheckBrowser` zostaje przy warunku „jedna strona na `about:blank`”, bo to warunek adopcji przez host (AD-13, `CdpTargets.cs` odrzuca tylko `devtools://`); decyzja (auto) w Design Notes.
- Sonda headless Edge na ALDER odtworzyła DW-409 na Edge 158.0.4370.61: od ok. 1 s `/json/list` ma `page edge://sync-confirmation-dialog/` obok `about:blank` (Design Notes).
- Testy bazowe: `check-checks-module.ps1 -NoDesktop` kod 0 w 5.1 (41 s) i w 7 (36 s), 0 `CASE FAIL`, logi `4.6-plan-test-1.log` i `4.6-plan-test-2.log`. Kod produktu bez zmian.
- `followup_review_recommended: false` (ustawia go tylko Finalize kroku 4). `warnings`: brak.

---

Status: built. Etap dev (bmad-build-auto, route `full`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `ba3f8fcdfdb3b0cd45fafc95cfdba836157676f7`, 2026-12-06.

- Zmiana: jedna funkcja `Select-CdpPageTarget` w module (reguła `selectPageTarget` z `tools/cdp.mjs`), użyta przez przechwytywacz; 7 przypadków Edge headless w funkcji `Invoke-EdgeHeadlessCases` na `--remote-debugging-port=0` i `DevToolsActivePort`, bez `$livePortBusy`; przełącznik `-EdgeOnly`; lista `$edgeHeadlessCases`; 23 nowe przypadki self-testu (wybór celu, port z pliku, lista, kontrakt `-EdgeOnly`).
- Pliki: `tools/MediaStation.Checks.psm1` (funkcja wyboru celu, przechwytywacz, eksport); `tools/check-checks-module.ps1` (przełącznik, lista, funkcje, przypadki, nagłówek); ten plan.
- Przegląd (4 soczewki, 23 uwagi): patche 1 (testy kontraktu `-EdgeOnly`, low); odroczone 0; odrzucone 22, każda z powodem w `## Review Triage Log`. `deferred` w planie puste; nowych wpisów DW brak.
- `followup_review_recommended: false` (jedyny patch miał grade low).
- Weryfikacja: komendy z `## Verification` na końcowym drzewie, wszystkie zielone (rekord „dev” wyżej). Pozycje żywe (`check-hotfix-driver`, `check-smoke`, `check-supervise`, przypadki pulpitu): `not-applicable`, powód `live checks off`.
- Ryzyka resztkowe: (1) skrypt przechwytywacza sprawdza tylko żywy Edge (`-EdgeOnly`), bramka go nie uruchamia do ticketu 4.7. (2) Brak testu zgodności reguły z `tools/cdp.mjs` (komentarze każą zmieniać razem). (3) Test i przechwytywacz wybierają cel osobno; headless Edge nie otwiera dodatkowych kart, więc wyścig nie wystąpił w żadnym biegu.
- Open dla Winstona (tekst AD): AD-20 i AD-22 nie nazywają przełącznika, który uruchamia same przypadki Edge (plan wybrał `-EdgeOnly`); AD-19 mówi, że moduł używa jednej funkcji wyboru celu, a `Start-CheckBrowser` zostaje przy warunku „jedna strona na `about:blank`” (AD-13).