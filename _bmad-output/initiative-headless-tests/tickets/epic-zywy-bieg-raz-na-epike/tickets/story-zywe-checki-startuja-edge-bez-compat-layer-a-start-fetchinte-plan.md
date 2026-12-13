---
title: 'Żywe checki startują Edge bez __COMPAT_LAYER, a Start-FetchInterceptor wymaga jednej strony (DW-476, DW-467)'
type: bugfix
ticket: '9'
created: '2026-12-13'
status: built
baseline_revision: '8cd48c0b3f518341e0987dfb36604ea6ff9a7707'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran:
  - blind-hunter
  - edge-case-hunter
  - verification-gap
  - intent-alignment
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings:
  - multiple-goals
deferred: []
---

<intent-contract>

## Intent

**Problem:** (a) DW-476: `Start-CheckBrowser` w module checków (używają go `check-hotfix-driver`, `check-supervise`, `check-smoke`, `check-browserhost-adopt`) i `tools/check-shell-long-title.ps1:277` startują Edge przez `Start-Process` ze środowiskiem wywołującego. Na ALDER powłoka może mieć `__COMPAT_LAYER=DetectorsAppHealth`; z tą zmienną Edge startuje sam siebie jeszcze raz, a pierwszy proces kończy z kodem 0, więc pierwszy żywy bieg padnie. (b) DW-467: od 4.6 `Start-FetchInterceptor` wybiera cel przez `Select-CdpPageTarget` (`about:blank` pierwsze). Gdy Edge ma kartę `about:blank` i stronę serwisu, interceptor trzyma żądania złej karty bez błędu.

**Approach:** (a) Moduł dostaje czystą funkcję, która buduje środowisko dziecka bez `__COMPAT_LAYER` w każdej wielkości liter nazwy, i funkcję startu, która usuwa tę zmienną z procesu tylko na czas `Start-Process` (wzór `Start-HeadlessEdgeProcess` z 4.25). `Start-CheckBrowser` i `check-shell-long-title.ps1` startują Edge tylko przez nią. (b) Moduł dostaje czystą regułę „dokładnie jedna strona poza `edge://` i `devtools://` albo błąd”; skrypt interceptora używa jej zamiast `Select-CdpPageTarget`. Przypadki bramki bez Edge sprawdzają obie reguły i ich użycie.

## Boundaries & Constraints

**Always:**
- Maszyna planu: ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Baza `8cd48c0b` (`git merge-base --is-ancestor 8cd48c0b HEAD`: exit 0). 6.1-6.6, 6.22 i 6.23 są scalone na tej bazie.
- Zmienna znika tylko na czas startu: po wywołaniu środowisko procesu wywołującego jest takie samo jak przed nim (ta sama wartość, gdy była; brak, gdy jej nie było). Start przez `Start-Process`, nigdy przez `ProcessStartInfo` z `UseShellExecute = $false` (dziecko nie może trzymać potoku wywołującego; przegląd 4.25, DW-478).
- Porównanie nazwy zmiennej bez wielkości liter (`OrdinalIgnoreCase`), na całej nazwie: `__COMPAT_LAYER_X` i `X__COMPAT_LAYER` zostają.
- Reguła celu interceptora: liczą się tylko cele z `type` równym `page` (wielkość liter się liczy, jak w `Select-CdpPageTarget`), z `url` typu string, który nie zaczyna się od `edge://` ani `devtools://` (porównanie `Ordinal`). Dokładnie jeden taki cel to wybór; zero albo więcej niż jeden to błąd z tekstem `no single page target` i liczbami celów i stron. Interceptor dalej ponawia odczyt `/json/list` co ok. 200 ms do swojego limitu (lista w trakcie startu Edge może się zmieniać), a dopiero po limicie rzuca błąd.
- Nazwy i logika istniejących przypadków bez zmian, w tym `fetch-interceptor-live-lets-another-origin-through` (DW-470), `edge-start-drops-compat-layer`, `edge-start-holds-no-caller-pipe`, `select-cdp-page-target-*`, `start-check-browser-refuses-*`. Nowe przypadki stoją obok, z nowymi nazwami. Liczba linii `CASE` nie maleje.
- Kodowanie i końce linii bez zmian: pliki `tools/` mają w drzewie CRLF (`i/lf w/crlf`), tylko ASCII, bez BOM; `deferred-work.md` ma LF (`eol=lf`). Edycja narzędziem PowerShell albo skryptem; po każdej edycji `git diff --stat` (AGENTS.md, „Known pitfalls”).
- Komentarze i teksty w kodzie po angielsku, ASD-STE100. Komentarz nad `Start-FetchInterceptor` (`MediaStation.Checks.psm1:1201`) mówi dziś „the page target Select-CdpPageTarget picks”: popraw go.
- Testy nie startują aplikacji MediaStation, Edge z oknem ani niczego na koncie Netflix; nie piszą do prawdziwego `%LOCALAPPDATA%\MediaStation` (strażnik 5.10). Edge `--headless=new` w 7 przypadkach Edge modułu zostaje (AD-18, AD-19).
- `.NET`: tylko `dotnet test --filter "Category!=Desktop"` (krok bramki); ticket nie zmienia kodu .NET.

**Never:**
- Bez zmian w `Select-CdpPageTarget`, `tools/fixtures/cdp-targets.json`, `tools/cdp.mjs`, `tools/cdp.test.mjs`, `web/page/edge/harness.ts` i `Start-HeadlessEdgeProcess` w `tools/check-checks-module.ps1` (DW-475 zostaje w backlogu).
- Bez zmiany linii `type=page` w `Start-CheckBrowser` (`MediaStation.Checks.psm1:1170`, czekanie na `about:blank`): należy do DW-468 (migracja DW-404, epic-nocna-sonda-dryfu). Bez zamykania DW-468.
- Bez zmian w `AGENTS.md` (pułapka `__COMPAT_LAYER` znika we wpisie 20) i w architekturze (poprawka AD-19 to Open dla Winstona).
- Bez zmian w żywych checkach poza `check-shell-long-title.ps1` (ich `Remove-Item Env:\__COMPAT_LAYER` zostaje), w `tools/live-run.ps1` (szew `Get-LiveRunDefaultInvoker`, wpis 17) i w `tools/run-gates.ps1`. Bez nowego kroku bramki.
- Bez żywego checku, bez prawdziwego biegu `check-shell-long-title.ps1` (tylko `-SelfTest`), bez aplikacji i konta (live checks off). Bez testów `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| środowisko z każdą formą nazwy | fałszywy słownik (`Ordinal`): `PATH=p`, `__COMPAT_LAYER=DetectorsAppHealth`, `__compat_layer=a`, `__Compat_Layer=b`, `MS_COMPAT_PROBE=reached`, `__COMPAT_LAYER_X=keep`, `X__COMPAT_LAYER=keep` | nowy słownik z 4 wpisami: `PATH`, `MS_COMPAT_PROBE`, `__COMPAT_LAYER_X`, `X__COMPAT_LAYER`, z tymi samymi nazwami i wartościami; słownik wejścia bez zmian | — |
| środowisko bez zmiennej | `PATH=p`, `TEMP=t` | kopia równa wejściu (2 wpisy) | — |
| środowisko procesu | `[Environment]::GetEnvironmentVariables()` (Hashtable) | wynik bez `__COMPAT_LAYER`, liczba wpisów = wejście minus 0 albo 1 | — |
| start dziecka | proces ma `__Compat_Layer=DetectorsAppHealth` (nazwa mieszana) i `MS_COMPAT_PROBE=reached`; `Start-CheckChildProcess` startuje skrypt tej edycji zamiast Edge | dziecko widzi `__COMPAT_LAYER <absent>` i `MS_COMPAT_PROBE=reached`; po wywołaniu proces ma `__COMPAT_LAYER=DetectorsAppHealth` | — |
| potok wywołującego | dziecko tej edycji z wyjściem w potoku startuje `PING.EXE` (ok. 30 s) przez `Start-CheckChildProcess` i kończy | potok zamyka się w 20 s, a PING jeszcze działa | — |
| jedna strona | cele: `page about:blank` | wybór tego celu (ten sam `webSocketDebuggerUrl`) | — |
| jedna strona serwisu | cele: `page https://www.netflix.com/browse` | wybór tego celu | — |
| `about:blank` i strona serwisu | cele: `page about:blank`, `page https://www.netflix.com/browse` | błąd `no single page target among 2 targets (2 pages ...)` | wywołujący nie zgaduje |
| zero stron | `[]`, `$null`, same `service_worker` / `background_page` | błąd `no single page target` | — |
| strony, które się nie liczą | `page edge://sync-confirmation-dialog/`, `page devtools://devtools/...`, `Page about:blank` (inna wielkość `type`), `page` z `url` `$null`, `iframe`, plus `page about:blank` | wybór ostatniego `page about:blank` | — |
| tylko strony `edge://` | `page edge://newtab/` | błąd `no single page target` | — |
| lista z tekstu JSON | tekst `/json/list` z jedną stroną, `ConvertFrom-Json` w tej edycji (5.1 daje tablicę jako jeden obiekt) | wybór tej strony | — |
| interceptor na fałszywej liście | `Start-FetchInterceptor -Port <fałszywy serwer> -TargetWaitSeconds 1`, serwer zwraca `about:blank` i stronę serwisu | wyjątek z tekstem `no single page target`; proces interceptora skończył się; nic nie zostaje | — |
| interceptor, zero stron | fałszywy serwer zwraca `[]` | wyjątek z tekstem `no single page target` | — |
| interceptor, jedna strona | fałszywy serwer zwraca jedną stronę z `webSocketDebuggerUrl` na zamknięty port loopback | wyjątek bez tekstu `no single page target` (wybór przeszedł, połączenie WebSocket padło); proces skończył się | — |

</intent-contract>

## Code Map

- `tools/MediaStation.Checks.psm1:1145-1184` -- `Start-CheckBrowser`. Zamień tylko `Start-Process -FilePath $EdgeExe -ArgumentList (Join-CheckCommandLine -Arguments $browserArguments) -PassThru` (`:1159`) na `Start-CheckChildProcess` z tymi samymi argumentami, bez `-WindowStyle` (okno Edge jak dziś). Reszta funkcji bez zmian (odmowy, czekanie `:1167-1174` z filtrem DW-468, sprzątanie). Komentarz nagłówka: jedno zdanie o starcie bez `__COMPAT_LAYER` (DW-476).
- `tools/MediaStation.Checks.psm1` (nowe, obok `Start-CheckBrowser`) -- `Get-CheckChildEnvironment -Environment <IDictionary>`: czysta; zwraca nowy `Dictionary[string,string]` (`StringComparer.Ordinal`) z każdym wpisem wejścia poza nazwą równą `__COMPAT_LAYER` przy `OrdinalIgnoreCase`; nie zmienia wejścia. `Start-CheckChildProcess -FilePath -ArgumentList [-WindowStyle]`: bierze `[Environment]::GetEnvironmentVariables()`, woła `Get-CheckChildEnvironment`, zapisuje i usuwa z procesu każdą nazwę, której wynik nie ma (`Remove-Item -LiteralPath "Env:\<name>"`; nie `SetEnvironmentVariable` z `$null`: pwsh 7 ustawia wtedy pustą wartość, komentarz `check-checks-module.ps1:395-396`), startuje `Start-Process -PassThru` (z `-WindowStyle` tylko, gdy podany), w `finally` przywraca zapisane wartości; zwraca proces. Wzór: `Start-HeadlessEdgeProcess` (`check-checks-module.ps1:385-403`), którego nie zmieniasz.
- `tools/MediaStation.Checks.psm1` (nowe, obok `Select-CdpPageTarget` `:1125-1144`) -- `Select-SinglePageTarget -Targets <object[]>`: reguła z Boundaries; rozwija listę jak `Select-CdpPageTarget` (`ForEach-Object { $_ }`, `$null` to pusta lista, element `$null` się nie liczy); błąd `Select-SinglePageTarget: no single page target among <n> targets (<m> pages outside edge:// and devtools://)`; zwraca obiekt celu bez zmian.
- `tools/MediaStation.Checks.psm1:1199-1326` -- `Start-FetchInterceptor`. W skrypcie dziecka (`@'...'@`, `:1221-1313`): `:1234` `Select-CdpPageTarget` → `Select-SinglePageTarget`; `:1236` tekst `throw "no single page target on port ${Port}: $why"`; `:1229` limit z nowego parametru dziecka `[int]$TargetWaitSeconds = 10`. Funkcja dostaje `[int]$TargetWaitSeconds = 10` i przekazuje go w `$processArguments` (`:1316`); czekanie 15 s na plik gotowości (`:1319`) bez zmian. Komentarz `:1200-1208` na nową regułę i parametr.
- `tools/MediaStation.Checks.psm1:1841` -- `Export-ModuleMember`: dopisz `Get-CheckChildEnvironment`, `Start-CheckChildProcess`, `Select-SinglePageTarget`.
- `tools/check-shell-long-title.ps1:277` -- `Start-Process -FilePath $Edge -PassThru -WindowStyle Hidden -ArgumentList @(...)` → `Start-CheckChildProcess -FilePath $Edge -WindowStyle Hidden -ArgumentList @(...)` (te same argumenty). Moduł jest już importowany (`:42`). Self-test (`:77-156`) bez zmian: jego dziecko zatrzymuje się przed Edge.
- `tools/check-checks-module.ps1:187` -- `$moved`: dopisz trzy nowe nazwy (przypadek `import` `:1228-1232` porównuje eksport z `$moved`; reguła `single-source` `:749` pilnuje, że żaden `tools/*.ps1` ich nie definiuje).
- `tools/check-checks-module.ps1:2234-2256` -- miejsce nowych przypadków (a): po `start-check-browser-refuses-*`. Wzory: `edge-start-drops-compat-layer` `:2392-2430` (skrypt zastępczy tej edycji, nazwa mieszana, przywrócenie w `finally`), `edge-start-holds-no-caller-pipe` `:2432-2470` (potok; tu dziecko importuje moduł zamiast tekstu funkcji z AST). AST: `$moduleAst` `:1255`; plik `check-shell-long-title.ps1` parsuj osobno. Reguła AST jako lokalna czysta funkcja (np. `Get-ChildStartProblems -Ast -FunctionName`) z przypadkiem reguły na krótkich źródłach, jak `module-calls-exported-rule` `:1264-1271`.
- `tools/check-checks-module.ps1:2276-2326` -- miejsce nowych przypadków (b): po `select-cdp-page-target-*`; tabela inline w skrypcie, nie w `cdp-targets.json`. Przypadki interceptora na fałszywym serwerze obok `fetch-interceptor-missing-body-file-throws-at-once` (`:2530-2537`). Fałszywy serwer: lokalna funkcja w `check-checks-module.ps1` (`TcpListener` na loopback, port 0, w runspace: przyjmuje połączenia w pętli, czyta żądanie do pustej linii, odpowiada `HTTP/1.1 200`, `Content-Type: application/json`, `Content-Length`, `Connection: close`, stałym tekstem listy; stop przez `Stop()` listenera i `Dispose()` runspace w `finally`). Nie `HttpListener` (prefiks na `127.0.0.1` może wymagać rezerwacji URL).
- `tools/check-checks-module.ps1:5-160` -- opis przypadków w nagłówku: dopisz nowe nazwy z jednym zdaniem każda (ticket 6.9, DW-476, DW-467).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:5075` (DW-476), `:4987` (DW-467), `:5094` (DW-478), `:5066` (DW-475) -- Update w każdym (Tasks).
- Tylko do odczytu: `tools/check-home-s10.ps1:1497` startuje `msedge --new-window` w Edge użytkownika bez zdejmowania zmiennej i bez czekania na proces; ponowny start Edge nie psuje tego kroku, więc wpis go nie zmienia.

## Tasks & Acceptance

**Execution:**
- [x] `tools/MediaStation.Checks.psm1` -- `Get-CheckChildEnvironment`, `Start-CheckChildProcess`, `Start-CheckBrowser` przez nią, `Select-SinglePageTarget`, skrypt interceptora na nowej regule z `-TargetWaitSeconds`, eksport, komentarze -- prace (a), (b).
- [x] `tools/check-shell-long-title.ps1` -- start Edge przez `Start-CheckChildProcess` -- praca (a).
- [x] `tools/check-checks-module.ps1` -- `$moved`; nagłówek; nowe przypadki (nazwy wiążące, dev może dopisać więcej): `check-child-environment-drops-compat-layer` (wiersze 1-3 macierzy; także słownik wejścia bez zmian), `check-child-start-drops-compat-layer` (wiersz 4; bez Edge), `check-child-start-holds-no-caller-pipe` (wiersz 5), `check-child-start-wiring` (AST na prawdziwych plikach: w `Start-CheckBrowser` i w całym `check-shell-long-title.ps1` brak `Start-Process`, `saps`, `start` i wywołania metody `Start`, jest wywołanie `Start-CheckChildProcess`; `Start-CheckChildProcess` woła `Get-CheckChildEnvironment`), `check-child-start-wiring-rule` (ta sama reguła na krótkich źródłach: start przez `Start-Process` daje 1 problem, przez `Start-CheckChildProcess` 0, funkcja startu bez `Get-CheckChildEnvironment` 1), `select-single-page-target-<wiersz>` (wiersze 6-12 macierzy, każdy osobno), `fetch-interceptor-refuses-blank-and-a-service-page`, `fetch-interceptor-refuses-no-page`, `fetch-interceptor-takes-the-one-page` (wiersze 13-15) -- verify (1), (2).
- [x] Próba i mutacje (bez commitu): `check-checks-module.ps1 -NoDesktop` w obu edycjach; `run-all-check-selftests.ps1`; mutacje m1-m4 z Verification, każda cofnięta (`git checkout -- tools`, `git diff --stat -- tools` puste) -- verify (1), (2), ujemne.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- Update (format jak Update 6.23, `ran on ALDER (B760 Pro RS/D4, Windows 11 Home)`): DW-476 `owner: epic-zywy-bieg-raz-na-epike` (decyzja z Notes z 2026-12-11 i 2026-12-12), `status: done` z wynikiem (funkcje, przypadki, commit); DW-467 `status: done` z wynikiem (reguła, przypadki, `Select-CdpPageTarget` i tabela bez zmian); DW-478: Update z wynikiem porównania `Start-CheckChildProcess` ze `Start-HeadlessEdgeProcess` w przeglądzie step-04 tego buildu (dev dodaje `Start-HeadlessEdgeProcess`, bez zmian, do zakresu przeglądu jako tekst do porównania): brak wady wzoru → `status: done`; wada → `status: open` z nią; DW-475: Update „moduł ma czwartą kopię reguły (`Get-CheckChildEnvironment`, 6.9), bez wielkości liter”, `status: open`. DW-468 bez zmian -- verify (3).
- [x] Bramka raz po wszystkich commitach (`tools/run-gates.ps1 -Ref 6.9`, w tle, limit ≥ 45 min) -- verify (4).
- [x] Plan -- Implementation Notes: commity, baza i wynik liczby `CASE`, mutacje, logi, czerwone testy w trakcie -- verify (1)-(4).

**Acceptance Criteria:**
- Given drzewo po zmianach, when `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i ta sama komenda w `powershell` 5.1, then exit 0, `CASE PASS` dla każdej nowej nazwy z Tasks oraz dla `import`, `single-source`, `module-calls-exported`, `edge-start-drops-compat-layer`, `edge-start-holds-no-caller-pipe`, `start-check-browser-refuses-*`, `select-cdp-page-target-*` i 7 przypadków Edge (`fetch-interceptor-live-*`, `fetch-interceptor-body-file-is-an-optional-parameter`); liczba linii `CASE` ≥ baza + liczba nowych przypadków (baza z biegu na `8cd48c0b`; 6.23 zapisało 261).
- Given drzewo po zmianach, when `pwsh -NoProfile -File tools/run-all-check-selftests.ps1`, then `SELFTESTS PASS` (w tym `check-shell-long-title.ps1 -SelfTest` w obu edycjach).
- Given mutacja m1 (`Start-CheckBrowser` znowu przez `Start-Process`), when moduł, then `CASE FAIL check-child-start-wiring`; m2 (`Get-CheckChildEnvironment` porównuje z wielkością liter), then `CASE FAIL check-child-environment-drops-compat-layer` i `check-child-start-drops-compat-layer`; m3 (skrypt interceptora znowu przez `Select-CdpPageTarget`), then `CASE FAIL fetch-interceptor-refuses-blank-and-a-service-page`; m4 (`Start-CheckChildProcess` bez przywrócenia w `finally`), then `CASE FAIL check-child-start-drops-compat-layer`.
- Given gałąź po zmianach, when `git diff --stat 8cd48c0b -- tools/fixtures/cdp-targets.json tools/cdp.mjs tools/cdp.test.mjs web/page/edge/harness.ts AGENTS.md tools/live-run.ps1 tools/run-gates.ps1 _bmad-output/initiative-mediastation-mvp/architecture-mediastation`, then puste; a `git diff 8cd48c0b -- tools/MediaStation.Checks.psm1` nie ma zmienionej linii w `Select-CdpPageTarget` ani w linii czekania `Start-CheckBrowser` z filtrem `$_.type -eq 'page'` (`:1170` na bazie).
- Given gałąź po zmianach, when bramka raz, then ostatnia linia `GATE PASS`, `DOTNET ... failed=0`, `MAP covered=<a> live-only=<b> gap=0` z `covered` ≥ 33.

## Implementation Notes

Etap dev (bmad-build-auto, trasa `full`, próba 1), ran on ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, Windows 11 Home), 2026-12-13, baza `8cd48c0b` (`git merge-base --is-ancestor 8cd48c0b HEAD`: exit 0). Powłoka agenta nie miała `__COMPAT_LAYER`.

Commity: `866d57245786b935c198c51edc3dc292207223cf` (kod i 18 przypadków), `fe6f5d6f7889b343613591e74f8a262d7ebd6303` (poprawki z przeglądu, jeden przypadek więcej, dziennik przeglądu).

Zmiany:
- `tools/MediaStation.Checks.psm1`: `Select-SinglePageTarget`, `Get-CheckChildEnvironment`, `Start-CheckChildProcess` (eksportowane); `Start-CheckBrowser` startuje Edge przez `Start-CheckChildProcess`; skrypt interceptora używa `Select-SinglePageTarget` z parametrem `-TargetWaitSeconds` (`[ValidateRange(1, 10)]`, domyślnie 10) i rzuca `no single page target on port <n>: ...`.
- `tools/check-shell-long-title.ps1:277`: start Edge przez `Start-CheckChildProcess`.
- `tools/check-checks-module.ps1`: `$moved` (3 nazwy), nagłówek, 19 nowych przypadków: `check-child-environment-drops-compat-layer`, `check-child-start-drops-compat-layer`, `check-child-start-holds-no-caller-pipe`, `check-child-start-wiring`, `check-child-start-wiring-rule`, `select-single-page-target-*` (9 wierszy tabeli) i `select-single-page-target-from-json`, `fetch-interceptor-refuses-blank-and-a-service-page`, `fetch-interceptor-refuses-no-page`, `fetch-interceptor-takes-the-one-page`, `fetch-interceptor-waits-for-the-list-to-settle` (ostatni dodany po przeglądzie).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: DW-476 (owner → `epic-zywy-bieg-raz-na-epike`, `done`), DW-467 `done`, DW-478 `done` (porównanie we wpisie), DW-475 Update (czwarta kopia reguły, `open`). DW-468 bez zmian.

Decyzje (2026-12-13 (auto)):
- Reguła AST `Get-ChildStartProblems` liczy tylko statyczne wywołania metody `Start` (np. `[System.Diagnostics.Process]::Start`). Plan mówił o „wywołaniu metody `Start`”, ale `tools/check-shell-long-title.ps1:252` ma `$listener.Start()` (serwer HTTP), który nie startuje procesu; reguła na całym pliku byłaby od razu czerwona.
- Przypadki (a) stoją po `edge-start-holds-no-caller-pipe` (tam jest już `$edgeOnlyHost`), przypadki tabeli (b) po `select-cdp-page-target-from-json`, przypadki interceptora przed `Invoke-EdgeHeadlessCases`. Układ w pliku inny niż w Code Map, nazwy bez zmian.
- Wiersz 3 macierzy (środowisko procesu) sprawdza, że wynik nie ma żadnej formy nazwy i ma tyle wpisów, ile wejście minus wpisy tej nazwy.
- Plik `AGENTS.md` bez zmian (pułapka zostaje do wpisu 20); AD-19 nie ruszone.
- Pierwszy bieg samotestów (`run-all-check-selftests.ps1`) padł tylko na `node --test`: `l3-mutation.test.mjs` nie znalazł `web/node_modules` (świeży worktree). Po `npm ci` i `npm run contracts` w `web/` bieg dał `SELFTESTS PASS`.

Liczba linii `CASE` modułu (`-NoDesktop`): baza na `8cd48c0b` 263 (255 PASS, 8 SKIP), po zmianach 282 (274 PASS, 8 SKIP) w pwsh 7 i w 5.1, 0 FAIL.

Mutacje (w tymczasowych worktree z commitu `866d5724`, drzewo gałęzi bez zmian): m1 -> `CASE FAIL check-child-start-wiring`; m2 -> `CASE FAIL check-child-environment-drops-compat-layer` i `check-child-start-drops-compat-layer`; m3 -> `CASE FAIL fetch-interceptor-refuses-blank-and-a-service-page`; m4 -> `CASE FAIL check-child-start-drops-compat-layer`. Logi: `%TEMP%\mediastation-briefs\6.9-dev-mutation-m1.log` ... `m4.log`.

Czerwone testy w trakcie: pierwszy bieg `node --test` w samotestach (opis wyżej).

Bramka 1 (`tools/run-gates.ps1 -Ref 6.9` na `9a9553ed`, log `%TEMP%\mediastation-briefs\6.9-dev-test-1.log`, logi kroków `%TEMP%\mediastation-briefs\6.9-gate\`), `GATE FAIL`, dwie czerwienie:
- `dotnet-test`: `MediaStation.Core.Tests.TestWaitTests.AdvanceUntilAsync_fails_after_its_fake_time_limit_and_moves_the_clock_by_exactly_the_limit` (`TestWaitTests.cs:69`, „took 00:00:02.89”, limit ściany 2 s) — czerwień spoza kodu ticketu (ticket nie zmienia kodu .NET), opisana w DW-494 (`deferred-work.md`); bramka 2 na tym samym kodzie.
- `check-checks-module [5.1]`, przypadek `fetch-interceptor-refuses-blank-and-a-service-page`: `Exception calling "ReadAllText" ... The process cannot access the file '...fetch-interceptor.err.txt' because it is being used by another process`. To kod ticketu: `Start-FetchInterceptor` czytał plik błędów przez `ReadAllText` (współdzielenie `Read`), gdy dziecko skończyło się szybko (`HasExited` prawda, a uchwyt zapisu jeszcze otwarty). Nowe przypadki przechodzą tę ścieżkę przy każdym biegu, więc wyścig, który istniał wcześniej, wyszedł. Poprawka: odczyt przez `FileStream` z `FileShare.ReadWrite | Delete` (`tools/MediaStation.Checks.psm1`, `Start-FetchInterceptor`); moduł po poprawce w pwsh 7 i 5.1: exit 0, 282 linie `CASE`, 0 FAIL.

## Plan Change Log

## Review Triage Log

### 2026-12-13 — Review pass
- verdicts: 34 findings — high 0, medium 1, low 26, false 7, maybe-false 0
- findings:
  - `[low]` `[reject]` Blind Hunter 1: `Remove-Item ... -ErrorAction SilentlyContinue` nie sprawdza, czy zmienna zniknęła — `Remove-Item Env:` na istniejącej zmiennej nie zawodzi, a przypadek `check-child-start-drops-compat-layer` byłby czerwony (mutacja m4 pokazuje, że widzi stan procesu); strażnik z `throw` to nowa gałąź na stan, którego nikt nie pokazał.
  - `[low]` `[reject]` Blind Hunter 2: pusta wartość zmiennej nie wraca po starcie — usuwane są tylko formy `__COMPAT_LAYER`; pusta wartość działa jak brak zmiennej, a wzór 4.25 (`Start-HeadlessEdgeProcess`) robi to samo; poprawka dodaje gałąź.
  - `[low]` `[patch]` Blind Hunter 3: brak testu ścieżki błędu i pusty `-ArgumentList` — `Start-Process` odrzuca pustą listę; poprawka: lista idzie dalej tylko, gdy jest niepusta (`$null -ne $ArgumentList -and $ArgumentList.Count -gt 0`), komentarz funkcji to mówi. Test ścieżki błędu: nie dodany, bo `finally` jest budową funkcji, a mutacja m4 sprawdza przywrócenie.
  - `[low]` `[reject]` Blind Hunter 4: kopia `Start-HeadlessEdgeProcess` w module — wzór w dwóch plikach jest decyzją planu (Never: bez zmian w `Start-HeadlessEdgeProcess`); czwarta kopia reguły idzie do DW-475.
  - `[false]` `[reject]` Blind Hunter 5: „jeden wątek” słabe dla skryptów — jedyne inne wątki to runspace'y serwera HTTP (`check-shell-long-title.ps1:252-275`, serwer fałszywej listy), które nie startują procesów.
  - `[low]` `[reject]` Blind Hunter 6: reguła okablowania obejmuje mało — zakres to dwa miejsca z DW-476 (plan, Tasks); szersza reguła (`Invoke-Item`, `New-Object Process`) to nowa złożoność bez znanego wywołującego.
  - `[low]` `[reject]` Blind Hunter 7: wyścig po `Fetch.enable`, brak ponownego sprawdzenia — wybór jednej strony przy starcie to projekt interceptora sprzed ticketu; DW-467 prosi o regułę wyboru.
  - `[low]` `[reject]` Blind Hunter 8: komunikat błędu daje tylko liczby — tekst ustala macierz I/O planu; liczby wystarczą do odczytu, lista URL to nowa powierzchnia.
  - `[low]` `[patch]` Blind Hunter 9: `-TargetWaitSeconds` bez walidacji — 0 daje pusty powód, a wartość powyżej ok. 12 przegrywa z 15 s czekaniem na plik gotowości; poprawka: `[ValidateRange(1, 10)]` na parametrze funkcji.
  - `[low]` `[reject]` Blind Hunter 10: luki w tabeli reguły (pusty `url`, `Edge://`, `chrome://`) — wiersze 6-12 macierzy są pokryte; reguła porównuje tylko dwa prefiksy (`Ordinal`), więc te wiersze nie zmieniają reguły.
  - `[low]` `[reject]` Blind Hunter 11: przypadki mogą być wolne lub niestałe — `fetch-interceptor-*` trwają kilka sekund, okno 20 s potoku jest takie jak w przypadku 4.25, a pierwszy odczyt listy nie zależy od limitu 1 s; bez dowodu niestałości (oba biegi 5.1 i 7 zielone).
  - `[low]` `[patch]` Blind Hunter 12: nieścisłości w komentarzach — nagłówek mówił „4 formy” nazwy, a przypadek ma 3; poprawione. Reszta fałszywa: „older than Select-CdpPageTarget” to fakt historyczny (`815b82a9` przed 4.6), `AGENTS.md` zostaje wg Boundaries, pusta linia przed komentarzem jest.
  - `[low]` `[reject]` Edge Case Hunter 1: cichy błąd `Remove-Item` — jak Blind Hunter 1.
  - `[low]` `[reject]` Edge Case Hunter 2: pusta wartość nie wraca — jak Blind Hunter 2.
  - `[low]` `[patch]` Edge Case Hunter 3: `-ArgumentList $null` lub `@()` idzie do `Start-Process` — ta sama przyczyna i poprawka co Blind Hunter 3.
  - `[low]` `[patch]` Edge Case Hunter 4: `-TargetWaitSeconds` 0 lub powyżej ok. 12 — ta sama przyczyna i poprawka co Blind Hunter 9.
  - `[low]` `[reject]` Edge Case Hunter 5: wywołujący z `about:blank` i kartą serwisu (np. `check-browserhost-adopt`) dostaje błąd po limicie — to zamierzone zachowanie DW-467 (błąd zamiast złej karty); żywe checki są wyłączone, pierwszy żywy bieg to sprawdzi (tekst DW-467).
  - `[low]` `[reject]` Edge Case Hunter 6: reguła okablowania nie widzi `& $edge`, `Start-Job`, wywołań z prefiksem modułu — jak Blind Hunter 6.
  - `[low]` `[reject]` Edge Case Hunter 7: błędy składni `check-shell-long-title.ps1` giną w `[ref]$null` — ten sam plik ma `-SelfTest` w `run-all-check-selftests.ps1` (czerwony przy błędzie składni); wzór `module-calls-exported` robi tak samo.
  - `[low]` `[reject]` Edge Case Hunter 8: serwer fałszywej listy może się zawiesić na kliencie bez żądania — klientem jest tylko interceptor tego przypadku i zawsze wysyła pełne żądanie; `Stop-FakeTargetList` czeka najwyżej 5 s.
  - `[low]` `[reject]` Edge Case Hunter 9: `Get-CimInstance` tuż po `Stop-Process` może widzieć proces — w przypadkach proces kończy się sam (błąd wyboru lub WebSocket), a funkcja czeka na `HasExited`; oba biegi zielone.
  - `[low]` `[reject]` Edge Case Hunter 10: porównanie z `Start-HeadlessEdgeProcess` (DW-478) — trzy luki wzoru (cichy błąd `Remove-Item`, pusta wartość, inne wątki) są nieosiągalne dla obecnych wywołujących (jedna zmienna, jeden wątek, jedna nazwa); wynik dla DW-478: brak wady wzoru, której wywołujący mogą dotknąć; `status: done`.
  - `[low]` `[reject]` Edge Case Hunter 11: twierdzenie „środowisko jak przed wywołaniem” przy pustej wartości — jak Blind Hunter 2.
  - `[false]` `[reject]` Edge Case Hunter 12: usunięte pierwszeństwo `about:blank` w interceptorze — to treść DW-467 („dokładnie jedna strona albo błąd”).
  - `[medium]` `[patch]` Verification Gap 1: `-TargetWaitSeconds` i ponawianie odczytu listy bez dowodu — usunięcie przekazania parametru lub zamiana pętli na jeden odczyt nie zmienia żadnego przypadku; poprawka: przypadki odmowy kończą się w mniej niż 9 s (z domyślnym 10 s byłyby czerwone) i nowy `fetch-interceptor-waits-for-the-list-to-settle` (lista z dwiema stronami, potem z jedną).
  - `[low]` `[patch]` Verification Gap 2: trzy komentarze w `check-checks-module.ps1` mówią, że interceptor wybiera przez `Select-CdpPageTarget` — poprawione (nagłówek, `Invoke-EdgeHeadlessCases`, komentarz `-BodyFile`).
  - `[low]` `[reject]` Verification Gap 3 (inne): `pause-measure.ps1` i `check-home-s10.ps1` startują Edge bez zdjęcia zmiennej — poza DW-476 (dwa wskazane miejsca; Never: bez zmian w innych żywych checkach), pomiar pauzy nie jest planowany od 7.24, a `check-home-s10.ps1` jest opisany w Code Map.
  - `[low]` `[patch]` Verification Gap 4 (inne): `fetch-interceptor-takes-the-one-page` przechodzi przy każdej awarii dziecka bez tekstu `no single page target` — poprawka: błąd ma też zawierać `ConnectAsync`.
  - `[low]` `[reject]` Verification Gap 5 (inne): nieudane pobranie `/json/list` w interceptorze daje „0 targets” — kod sprzed ticketu (`catch { $targets = @() }`), tekst błędu mówi o braku strony, co jest prawdą dla pustej listy.
  - `[false]` `[reject]` Intent Alignment 1: wywołujący → funkcja startu → czysta funkcja, o jeden krok dalej niż tekst Verify — Design Notes planu opisuje ten układ (5.1 nie ma `Start-Process -Environment`); przypadek ujemny `check-child-start-wiring-rule` ma też sprawdzenie, że funkcja startu wywołuje czystą.
  - `[false]` `[reject]` Intent Alignment 2: reguła w nowej wyeksportowanej funkcji, nie „lokalnie” — `Select-CdpPageTarget` i tabela bez zmian; plan wybrał czystą funkcję modułu, bo skrypt dziecka importuje moduł (Design Notes).
  - `[false]` `[reject]` Intent Alignment 3: DW-476, DW-467 i DW-478 nie są zamknięte w diffie — wpisy `deferred-work.md` to osobne zadanie Tasks, commitowane po przeglądzie.
  - `[false]` `[reject]` Intent Alignment 4: reguła ma szczegóły ponad tekst intencji (wielkość liter `type`, `url` jako string, ponawianie, `-TargetWaitSeconds`) — te szczegóły to Boundaries planu.
  - `[false]` `[reject]` Intent Alignment 5: Edge nie jest uruchamiany w żadnym przypadku — `live checks off`; dowód to zastępczy skrypt tej edycji i fałszywy serwer listy.

## Design Notes

Funkcja startu, a nie sama funkcja środowiska: Windows PowerShell 5.1 nie ma `Start-Process -Environment` (jest dopiero w 7.4), więc środowisko dziecka da się ustawić tylko przez środowisko procesu w chwili startu. Czysta funkcja daje testowalną regułę (fałszywy słownik może mieć dwie formy nazwy, środowisko Windows nie), a `Start-CheckChildProcess` stosuje ją w jednym miejscu dla obu wywołujących. Skrypt ma jeden wątek, więc żaden inny start nie widzi luki.

```powershell
$saved = @{}
foreach ($name in @($current.Keys)) { if (-not $child.ContainsKey([string]$name)) { $saved[$name] = $current[$name]; Remove-Item -LiteralPath "Env:\$name" -ErrorAction SilentlyContinue } }
try { return Start-Process @startArguments -PassThru }
finally { foreach ($name in $saved.Keys) { [Environment]::SetEnvironmentVariable([string]$name, [string]$saved[$name]) } }
```

Parametr `-TargetWaitSeconds` to szew testu: przy domyślnych 10 s dziecko na złej liście kończy się po ok. 10 s plus start i import modułu, blisko 15 s czekania funkcji, więc przypadek na fałszywym serwerze byłby niestały. Z wartością 1 dziecko kończy się szybko, a wywołujący checki dalej mają 10 s. Reguła wyboru jest czystą funkcją modułu, bo skrypt dziecka importuje moduł (`-ModulePath`) i przypadki tabeli biegną bez procesu.

Stare zachowanie przed 4.6 (commit `815b82a9`): `type -eq 'page'` bez `devtools://`, dokładnie jedna albo ponowienie, a po 10 s `no single page target on port $Port`. Nowa reguła wyklucza też `edge://` (okno synchronizacji świeżego profilu w Edge 158, DW-409), jak opis wpisu.

## Verification

**Commands:**
- `git merge-base --is-ancestor 8cd48c0b HEAD` -- expected: exit 0.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` na `8cd48c0b` przed zmianą (baza liczby `CASE`, log `%TEMP%\mediastation-briefs\6.9-dev-base-module.log`) -- expected: exit 0.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` po zmianach -- expected: exit 0, AC 1.
- `pwsh -NoProfile -File tools/run-all-check-selftests.ps1 -OutputDir %TEMP%\mediastation-briefs\6.9-dev-selftests` -- expected: exit 0, `SELFTESTS PASS`.
- Mutacje m1-m4 (AC 3), każda na drzewie po zmianach, potem `git checkout -- tools` i `git diff --stat -- tools` puste -- expected: czerwone przypadki z AC 3.
- `git diff --stat 8cd48c0b -- <ścieżki z AC 4>` -- expected: puste.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 6.9` w tle, limit ≥ 45 min, całe wyjście do `%TEMP%\mediastation-briefs\6.9-dev-test-<k>.log` (`dotnet test --filter "Category!=Desktop"` jest jego krokiem 1, raz) -- expected: `GATE PASS`, `DOTNET ... failed=0`, `MAP ... gap=0`, `covered` ≥ 33 (baza: `MAP covered=33 live-only=252 gap=0`, czas ok. 1200 s na ALDER).

**Record of runs (dev stage, ran on ALDER, 2026-12-13):**
- `git merge-base --is-ancestor 8cd48c0b HEAD`: exit 0 (na `dbba2b4b`).
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` na bazie (drzewo bez zmian kodu): exit 0, 263 linie `CASE` (255 PASS, 8 SKIP), log `%TEMP%\mediastation-briefs\6.9-dev-base-module.log`.
- Ten sam przypadek po zmianach: na `866d5724` pwsh 7 exit 0 i 5.1 exit 0, po poprawkach z przeglądu (drzewo przed `fe6f5d6f`) oba exit 0 z 282 liniami `CASE` (274 PASS, 8 SKIP, 0 FAIL), po poprawce odczytu pliku błędów (drzewo przed `4eaa6208`) oba exit 0, 282 linie `CASE`, 0 FAIL. Logi: `6.9-dev-mod7.log`, `6.9-dev-mod51.log`, `6.9-dev-mod7b.log`, `6.9-dev-mod51b.log`, `6.9-dev-mod7c.log`, `6.9-dev-mod51c.log` w `%TEMP%\mediastation-briefs\`.
- `pwsh -NoProfile -File tools/run-all-check-selftests.ps1 -OutputDir %TEMP%\mediastation-briefs\6.9-dev-selftests`: bieg 1 na `866d5724`: exit 1, jedyna czerwień `node --test` (brak `web/node_modules`; test `l3-mutation.test.mjs`); po `npm ci` i `npm run contracts` w `web/` bieg 2 na `866d5724`: exit 0, `SELFTESTS PASS: 26 checks x 2 editions + node --test (5 files), 523.0 s`. Krok `selftests` bramki 2 na `4eaa6208`: PASS (517 s). Logi: `6.9-dev-selftests.log`, `6.9-dev-npm-ci.log`, `6.9-dev-contracts.log`.
- Mutacje m1-m4 na `866d5724` w tymczasowych worktree (drzewo gałęzi bez zmian, `git diff --stat -- tools` puste): każda exit 1 z czerwienią z AC 3 i bez innej: m1 `check-child-start-wiring`; m2 `check-child-environment-drops-compat-layer` i `check-child-start-drops-compat-layer`; m3 `fetch-interceptor-refuses-blank-and-a-service-page`; m4 `check-child-start-drops-compat-layer`. Logi: `6.9-dev-mutation-m1.log` ... `m4.log`.
- `git diff --stat 8cd48c0b -- tools/fixtures/cdp-targets.json tools/cdp.mjs tools/cdp.test.mjs web/page/edge/harness.ts AGENTS.md tools/live-run.ps1 tools/run-gates.ps1 _bmad-output/initiative-mediastation-mvp/architecture-mediastation`: puste (na `4eaa6208`); `git diff 8cd48c0b -- tools/MediaStation.Checks.psm1` nie zmienia `Select-CdpPageTarget` ani linii czekania `Start-CheckBrowser` z `type -eq 'page'`.
- `tools/run-gates.ps1 -Ref 6.9`: bramka 1 na `9a9553ed`, `GATE FAIL` (log `6.9-dev-test-1.log`): `TestWaitTests.AdvanceUntilAsync_fails_after_its_fake_time_limit_and_moves_the_clock_by_exactly_the_limit` (DW-494, czerwień spoza kodu ticketu) i `check-checks-module [5.1]` `fetch-interceptor-refuses-blank-and-a-service-page` (kod ticketu, poprawiony w `4eaa6208`, opis w Implementation Notes). Bramka 2 na `4eaa6208`: `GATE PASS` (log `%TEMP%\mediastation-briefs\6.9-dev-test-2.log`, logi kroków `%TEMP%\mediastation-briefs\6.9-gate\`).
  - `DOTNET passed=6439 failed=0 skipped=0 desktopExcluded=110`
  - `RUNNER dotnet passed=3812 failed=0 skipped=0`, `RUNNER vitest passed=2476 failed=0 skipped=0`, `RUNNER vitest-edge passed=112 failed=0 skipped=0`, `RUNNER node passed=131 failed=0 skipped=0`, `RUNNER selftest passed=5322 failed=0 skipped=0`, `RUNNER check passed=1600 failed=0 skipped=16`
  - `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`, `MAP covered=33 live-only=252 gap=0`, ostatnia linia `GATE PASS`.
- Audyt macierzy I/O: wiersze 1-3 w `check-child-environment-drops-compat-layer`, wiersz 4 w `check-child-start-drops-compat-layer`, wiersz 5 w `check-child-start-holds-no-caller-pipe`, wiersze 6-12 w `select-single-page-target-*` i `-from-json`, wiersze 13-15 w `fetch-interceptor-refuses-blank-and-a-service-page`, `-refuses-no-page` i `-takes-the-one-page`; każdy przypadek ma `CASE PASS` w obu edycjach (bramka 2).

**Live (not-applicable: live checks off):**
- `tools/check-hotfix-driver.ps1`, `tools/check-supervise.ps1`, `tools/check-smoke.ps1`, `tools/check-browserhost-adopt.ps1` na ALDER w powłoce z `__COMPAT_LAYER=DetectorsAppHealth`: Edge z `Start-CheckBrowser` żyje (brak `Edge exited (code 0)`), a interceptor trzyma żądanie karty checku -- `not-applicable`, powód `live checks off`.
- Prawdziwy bieg `tools/check-shell-long-title.ps1` (Edge headless na zbudowanym Shell) w powłoce z tą zmienną -- `not-applicable`, powód `live checks off`.
- Żywy Edge z kartą `about:blank` i stroną serwisu: interceptor rzuca `no single page target` zamiast trzymać złą kartę -- `not-applicable`, powód `live checks off`.

## Auto Run Result

Etap dev (bmad-build-auto, trasa `full`, próba 1), ran on ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`, Windows 11 Home), 2026-12-13, baza `8cd48c0b`. Status `built`.

**Zmiana.** Moduł checków startuje przeglądarki checków bez `__COMPAT_LAYER` i wybiera cel interceptora przez regułę „dokładnie jedna strona albo błąd”.
- `tools/MediaStation.Checks.psm1`: `Get-CheckChildEnvironment` (czysta, cała nazwa, każda wielkość liter), `Start-CheckChildProcess` (zmienna zdjęta z procesu tylko na czas `Start-Process`, przywrócona w `finally`), `Select-SinglePageTarget`; `Start-CheckBrowser` startuje przez `Start-CheckChildProcess`; interceptor używa `Select-SinglePageTarget` z `-TargetWaitSeconds` (1-10) i czyta plik błędów dziecka ze współdzieleniem odczytu; eksport trzech funkcji.
- `tools/check-shell-long-title.ps1`: start Edge przez `Start-CheckChildProcess`.
- `tools/check-checks-module.ps1`: `$moved`, nagłówek, 19 nowych przypadków (liczba linii `CASE` 263 → 282).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: DW-476 (owner → `epic-zywy-bieg-raz-na-epike`) i DW-467 `done`, DW-478 `done`, DW-475 Update (czwarta kopia reguły, `open`); DW-468 bez zmian.

**Przegląd** (thorough, 4 soczewki, 34 ustalenia: high 0, medium 1, low 26, false 7). Poprawione (6 grup): medium — brak dowodu na `-TargetWaitSeconds` i ponawianie (limit czasu w przypadkach odmowy i nowy przypadek `fetch-interceptor-waits-for-the-list-to-settle`); low — pusty `-ArgumentList` nie idzie do `Start-Process`, `[ValidateRange(1, 10)]` na `-TargetWaitSeconds`, nagłówek „3 formy”, trzy nieaktualne komentarze o `Select-CdpPageTarget`, `fetch-interceptor-takes-the-one-page` wymaga `ConnectAsync`. Odrzucone: 26 low i 7 false z uzasadnieniem w `## Review Triage Log` (m.in. cichy błąd `Remove-Item`, pusta wartość zmiennej, szerszy zasięg reguły okablowania, `pause-measure.ps1`, luki tabeli). Odroczone: żadne (`deferred: []`; brak wpisu `DW-NEW-6.9-<k>`).

**Zalecenie przeglądu następczego:** `followup_review_recommended: false` (poprawiono 1 medium i 5 low, 0 high).

**Weryfikacja:** zapis poleceń w `## Verification`, „Record of runs”. Moduł w pwsh 7 i 5.1: exit 0, 282 linie `CASE`, 0 FAIL. Samotesty: `SELFTESTS PASS`. Mutacje m1-m4 czerwone tak, jak mówi AC 3. Bramka 2 na `4eaa6208`: ostatnia linia `GATE PASS`, `DOTNET passed=6439 failed=0 skipped=0`, `RUNNER check passed=1600 failed=0 skipped=16`, `MAP covered=33 live-only=252 gap=0`. Punkty żywe: `not-applicable`, powód `live checks off`.

**Czerwień bramki 1:** `TestWaitTests.AdvanceUntilAsync_fails_after_its_fake_time_limit_...` to DW-494 (limit ściany 2 s, spoza kodu ticketu); drugą czerwień (`fetch-interceptor-refuses-blank-and-a-service-page` w 5.1: wyścig przy odczycie pliku błędów dziecka) poprawiono w `4eaa6208`.

**Ryzyka resztkowe:**
- Poprawka odczytu pliku błędów (`4eaa6208`) powstała po przeglądzie i nie przeszła soczewek; sprawdza ją bramka 2 i oba biegi modułu.
- Przypadki odmowy interceptora mają próg czasu 9 s (domyślne czekanie ma 10 s); bardzo obciążona maszyna może go przekroczyć.
- Żaden przypadek nie startuje prawdziwego Edge ani żywego checku; zachowanie z `__COMPAT_LAYER` w powłoce i z kartą `about:blank` plus stroną serwisu sprawdzi pierwszy żywy bieg.
- Wywołujący interceptora w żywych checkach (`check-browserhost-adopt`, `check-hotfix-driver`, `check-supervise`) dostaną błąd zamiast wyboru, gdy Edge ma dwie strony: zamierzone przez DW-467.

**Open dla Ticket Leada:** (1) AD-19 (architektura, `:1086`) mówi, że `Start-CheckBrowser` i `check-shell-long-title.ps1` dostają regułę `__COMPAT_LAYER` z DW-476; po scaleniu 6.9 to zdanie jest nieaktualne: poprawka dla Winstona przez Initiative Leada. (2) Pułapka `__COMPAT_LAYER` w `AGENTS.md` zostaje do wpisu 20. (3) Szew `Get-LiveRunDefaultInvoker` w `tools/live-run.ps1` dalej przekazuje zmienną dzieciom (6.6, Open 3; wpis 17). (4) `tools/pause-measure.ps1` (`ProcessStartInfo`) i `tools/check-home-s10.ps1:1497` startują Edge bez zdejmowania zmiennej; poza zakresem DW-476, bez wpisu DW (pomiar pauzy nie jest planowany od 7.24).