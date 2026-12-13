---
title: 'Żywe checki startują Edge bez __COMPAT_LAYER, a Start-FetchInterceptor wymaga jednej strony (DW-476, DW-467)'
type: bugfix
ticket: '9'
created: '2026-12-13'
status: ready-for-dev
baseline_revision: '8cd48c0b3f518341e0987dfb36604ea6ff9a7707'
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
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
- [ ] `tools/MediaStation.Checks.psm1` -- `Get-CheckChildEnvironment`, `Start-CheckChildProcess`, `Start-CheckBrowser` przez nią, `Select-SinglePageTarget`, skrypt interceptora na nowej regule z `-TargetWaitSeconds`, eksport, komentarze -- prace (a), (b).
- [ ] `tools/check-shell-long-title.ps1` -- start Edge przez `Start-CheckChildProcess` -- praca (a).
- [ ] `tools/check-checks-module.ps1` -- `$moved`; nagłówek; nowe przypadki (nazwy wiążące, dev może dopisać więcej): `check-child-environment-drops-compat-layer` (wiersze 1-3 macierzy; także słownik wejścia bez zmian), `check-child-start-drops-compat-layer` (wiersz 4; bez Edge), `check-child-start-holds-no-caller-pipe` (wiersz 5), `check-child-start-wiring` (AST na prawdziwych plikach: w `Start-CheckBrowser` i w całym `check-shell-long-title.ps1` brak `Start-Process`, `saps`, `start` i wywołania metody `Start`, jest wywołanie `Start-CheckChildProcess`; `Start-CheckChildProcess` woła `Get-CheckChildEnvironment`), `check-child-start-wiring-rule` (ta sama reguła na krótkich źródłach: start przez `Start-Process` daje 1 problem, przez `Start-CheckChildProcess` 0, funkcja startu bez `Get-CheckChildEnvironment` 1), `select-single-page-target-<wiersz>` (wiersze 6-12 macierzy, każdy osobno), `fetch-interceptor-refuses-blank-and-a-service-page`, `fetch-interceptor-refuses-no-page`, `fetch-interceptor-takes-the-one-page` (wiersze 13-15) -- verify (1), (2).
- [ ] Próba i mutacje (bez commitu): `check-checks-module.ps1 -NoDesktop` w obu edycjach; `run-all-check-selftests.ps1`; mutacje m1-m4 z Verification, każda cofnięta (`git checkout -- tools`, `git diff --stat -- tools` puste) -- verify (1), (2), ujemne.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- Update (format jak Update 6.23, `ran on ALDER (B760 Pro RS/D4, Windows 11 Home)`): DW-476 `owner: epic-zywy-bieg-raz-na-epike` (decyzja z Notes z 2026-12-11 i 2026-12-12), `status: done` z wynikiem (funkcje, przypadki, commit); DW-467 `status: done` z wynikiem (reguła, przypadki, `Select-CdpPageTarget` i tabela bez zmian); DW-478: Update z wynikiem porównania `Start-CheckChildProcess` ze `Start-HeadlessEdgeProcess` w przeglądzie step-04 tego buildu (dev dodaje `Start-HeadlessEdgeProcess`, bez zmian, do zakresu przeglądu jako tekst do porównania): brak wady wzoru → `status: done`; wada → `status: open` z nią; DW-475: Update „moduł ma czwartą kopię reguły (`Get-CheckChildEnvironment`, 6.9), bez wielkości liter”, `status: open`. DW-468 bez zmian -- verify (3).
- [ ] Bramka raz po wszystkich commitach (`tools/run-gates.ps1 -Ref 6.9`, w tle, limit ≥ 45 min) -- verify (4).
- [ ] Plan -- Implementation Notes: commity, baza i wynik liczby `CASE`, mutacje, logi, czerwone testy w trakcie -- verify (1)-(4).

**Acceptance Criteria:**
- Given drzewo po zmianach, when `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i ta sama komenda w `powershell` 5.1, then exit 0, `CASE PASS` dla każdej nowej nazwy z Tasks oraz dla `import`, `single-source`, `module-calls-exported`, `edge-start-drops-compat-layer`, `edge-start-holds-no-caller-pipe`, `start-check-browser-refuses-*`, `select-cdp-page-target-*` i 7 przypadków Edge (`fetch-interceptor-live-*`, `fetch-interceptor-body-file-is-an-optional-parameter`); liczba linii `CASE` ≥ baza + liczba nowych przypadków (baza z biegu na `8cd48c0b`; 6.23 zapisało 261).
- Given drzewo po zmianach, when `pwsh -NoProfile -File tools/run-all-check-selftests.ps1`, then `SELFTESTS PASS` (w tym `check-shell-long-title.ps1 -SelfTest` w obu edycjach).
- Given mutacja m1 (`Start-CheckBrowser` znowu przez `Start-Process`), when moduł, then `CASE FAIL check-child-start-wiring`; m2 (`Get-CheckChildEnvironment` porównuje z wielkością liter), then `CASE FAIL check-child-environment-drops-compat-layer` i `check-child-start-drops-compat-layer`; m3 (skrypt interceptora znowu przez `Select-CdpPageTarget`), then `CASE FAIL fetch-interceptor-refuses-blank-and-a-service-page`; m4 (`Start-CheckChildProcess` bez przywrócenia w `finally`), then `CASE FAIL check-child-start-drops-compat-layer`.
- Given gałąź po zmianach, when `git diff --stat 8cd48c0b -- tools/fixtures/cdp-targets.json tools/cdp.mjs tools/cdp.test.mjs web/page/edge/harness.ts AGENTS.md tools/live-run.ps1 tools/run-gates.ps1 _bmad-output/initiative-mediastation-mvp/architecture-mediastation`, then puste; a `git diff 8cd48c0b -- tools/MediaStation.Checks.psm1` nie ma zmienionej linii w `Select-CdpPageTarget` ani w linii czekania `Start-CheckBrowser` z filtrem `$_.type -eq 'page'` (`:1170` na bazie).
- Given gałąź po zmianach, when bramka raz, then ostatnia linia `GATE PASS`, `DOTNET ... failed=0`, `MAP covered=<a> live-only=<b> gap=0` z `covered` ≥ 33.

## Implementation Notes

## Plan Change Log

## Review Triage Log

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

**Live (not-applicable: live checks off):**
- `tools/check-hotfix-driver.ps1`, `tools/check-supervise.ps1`, `tools/check-smoke.ps1`, `tools/check-browserhost-adopt.ps1` na ALDER w powłoce z `__COMPAT_LAYER=DetectorsAppHealth`: Edge z `Start-CheckBrowser` żyje (brak `Edge exited (code 0)`), a interceptor trzyma żądanie karty checku -- `not-applicable`, powód `live checks off`.
- Prawdziwy bieg `tools/check-shell-long-title.ps1` (Edge headless na zbudowanym Shell) w powłoce z tą zmienną -- `not-applicable`, powód `live checks off`.
- Żywy Edge z kartą `about:blank` i stroną serwisu: interceptor rzuca `no single page target` zamiast trzymać złą kartę -- `not-applicable`, powód `live checks off`.

## Auto Run Result

Etap planu (bmad-build-auto, trasa `full`, `Halt after planning.`), ran on ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`, Windows 11 Home), 2026-12-13, baza `8cd48c0b` (`git merge-base --is-ancestor 8cd48c0b HEAD`: exit 0). Plan spełnia standard Ready for Development; ostrzeżenie `multiple-goals` (prace (a) i (b) wpisu dają się dostarczyć osobno; wpis łączy je celowo). Etap planu nie zmienia kodu i nie uruchamia testów; nie powstał wpis `DW-NEW-6.9-<k>`.

Open dla Ticket Leada: (1) AD-19 (architektura, `:1086`) mówi, że `Start-CheckBrowser` i `check-shell-long-title.ps1` dostają regułę `__COMPAT_LAYER` z DW-476; po scaleniu 6.9 zdanie o żywych checkach, które przekazują zmienną, jest nieaktualne: poprawka dla Winstona przez Initiative Leada. (2) Pułapka `__COMPAT_LAYER` w `AGENTS.md` zostaje do wpisu 20. (3) Szew `Get-LiveRunDefaultInvoker` w `tools/live-run.ps1` dalej przekazuje zmienną dzieciom (6.6, Open 3; wpis 17).
