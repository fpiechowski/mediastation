---
title: 'Checki PowerShell wybierają cel strony CDP jedną regułą modułu'
type: bugfix
ticket: '59'
created: '2026-12-24'
status: built
baseline_revision: 'd06a106d19d06a6903d12fb8c1ac3a0645d3f936'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred:
  - summary: >-
      DW-NEW-backlog-59-1: Start-FetchInterceptor odrzuca stronę edge://newtab/, a przypadek 9a check-browserhost-adopt.ps1 startuje go na tej stronie.
    evidence: |-
      Start-FetchInterceptor wybiera cel przez Select-SinglePageTarget, która nie liczy adresów edge:// (przypadek select-single-page-target-only-edge-pages). Bieg na żywo: not-applicable (live checks off).
    location: >-
      tools/MediaStation.Checks.psm1 (Start-FetchInterceptor), tools/check-browserhost-adopt.ps1 (przypadek 9a)
    severity: medium
  - summary: >-
      AD-19 „CDP w PowerShell” i punkt o Start-CheckBrowser w architekturze nie znają Select-SinglePageTarget, Select-PageTargets ani reguły own-page-filter.
    evidence: |-
      architecture-mediastation.md, ok. :1119-1120, mówi o jednej funkcji wyboru Select-CdpPageTarget i o własnej regule Start-CheckBrowser. Po backlog-59 tekst jest nieaktualny. Plik nie należy do tego ticketu (właściciel tekstu: bmad-agent-architect).
    location: >-
      _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md:1119
    severity: low
  - summary: >-
      DW-NEW-backlog-59-2: tools/bug23-monitor.ps1 bierze pierwszy cel page i może wziąć okno edge://.
    evidence: |-
      Wait-CdpPage bierze pierwszy cel type równy page z webSocketDebuggerUrl (DW-409). Plik nie jest checkiem, więc reguła own-page-filter go nie czyta.
    location: >-
      tools/bug23-monitor.ps1 (Wait-CdpPage, ok. :1493)
    severity: low
---

<intent-contract>

## Intent

**Problem:** Edge 158 na świeżym profilu ma drugą stronę `edge://sync-confirmation-dialog/`. Własne kopie starego filtru celu (`type` równy `page`, adres bez `devtools://`) w `Start-CheckBrowser` i w checkach PowerShell widzą wtedy dwie strony i dają fałszywą czerwień (DW-468).

**Approach:** Każde takie miejsce woła funkcję wyboru celu z `tools/MediaStation.Checks.psm1`. Reguła AST w `tools/check-checks-module.ps1` odrzuca każdy nowy własny filtr. Ticket zamyka DW-468.

## Boundaries & Constraints

**Always:**
- Dwie zwykłe strony dalej są błędem tam, gdzie były nim przed zmianą. Brak strony dalej jest błędem albo pustą listą, jak przed zmianą.
- Czekanie: ta sama pętla, ten sam limit. Wyjątek reguły nie kończy czekania.
- Check adopcji dalej widzi stronę nowej karty `edge://newtab/` jako stronę przeglądarki (krok 7 i przypadek 9a).
- Tekst `expected one page target, found <n>.` w `check-browserhost-cdp-reset.ps1` zostaje.
- Każdy przypadek działa w Windows PowerShell 5.1 i w pwsh 7. Pliki `tools/*.ps1` i `*.psm1` zostają CRLF bez BOM, `deferred-work.md` zostaje LF.

**Never:**
- Zmiana `Select-CdpPageTarget` i `Select-SinglePageTarget` (także ciała), kroków i linii `STEP`, tabeli `tools/fixtures/cdp-targets.json`, plików `tools/*.mjs`.
- Migracja własnych klientów CDP w checkach (DW-404). Kod pobrania `/json/list` w checkach zostaje.
- Zmiana `src/`, `tests/`, `web/`, `tools/check-update.ps1` (obok biegnie ticket 1.5), architektury, `AGENTS.md`, skilli `fp-*`, `_bmad/custom`.
- Zmiana `Start-FetchInterceptor` (przypadek 9a z nową kartą: nowy wpis DW).
- Żywy check, aplikacja, Edge z oknem, konto Netflix, pełna bramka `run-gates.ps1 -Ref`.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| BUG-01 | Gotowość `Start-CheckBrowser` | `edge://sync-confirmation-dialog/` i `about:blank` | gotowa | — |
| BUG-01 | Gotowość, zła lista | dwie zwykłe strony; jedna strona inna niż `about:blank`; tylko `edge://`; pusta lista | niegotowa | wyjątek reguły daje `$false` |
| BUG-02 | Miejsce z jedną stroną | okno synchronizacji i strona serwisu | strona serwisu (jej `webSocketDebuggerUrl` albo `url`) | — |
| BUG-02 | Miejsce z jedną stroną | dwie zwykłe strony; brak strony | brak wyniku | wyjątek |
| BUG-02 | Miejsce z listą (`cdp-reset`, `reconnect`) | okno synchronizacji i 0, 1 albo 2 zwykłe strony | lista 0, 1 albo 2 stron, bez okna `edge://` | bez wyjątku |
| BUG-02 | Check adopcji, nowa karta | okno synchronizacji i `edge://newtab/` | strona `edge://newtab/` | — |
| BUG-02 | Check adopcji, dwie strony | `edge://newtab/` i strona serwisu | brak wyniku | wyjątek `expected one page target ... found 2` |
| BUG-03 | Czekanie | pierwsza odpowiedź: pusta lista; druga: okno synchronizacji i `about:blank` | drugi odczyt daje stronę | pierwszy wyjątek nie kończy pętli |
| BUG-04 | Własny filtr | nowy filtr `page` w checku, w pliku pomocniczym albo w innej funkcji modułu | przypadek reguły czerwony, z plikiem, linią i funkcją | — |
| BUG-04 | Nazwany wyjątek | wyjątek bez dodatniego warunku na adres Shella; wyjątek, którego filtru już nie ma | przypadek reguły czerwony | — |

</intent-contract>

## Code Map

Spis miejsc z biegu próbnej reguły AST na Base `406375c689fc5d6dedbfcfbb5420bf378e944147` (ALDER, 51 plików, ten sam wynik w 5.1 i w 7): 17 filtrów.

| # | Miejsce przed (Base) | Funkcja | Po zmianie |
|---|---|---|---|
| 1 | `tools/MediaStation.Checks.psm1:1573` | `Start-CheckBrowser` | `Select-SinglePageTarget`, adres `-ceq 'about:blank'` |
| 2 | `tools/check-browserhost-action.ps1:210` | `Get-PageWebSocket` | `Select-SinglePageTarget` |
| 3 | `tools/check-browserhost-adopt.ps1:320` | `Get-PageTarget` | `Select-PageTargets -IncludeNewTab`, dalej licznik i `throw` |
| 4 | `tools/check-browserhost-cdp-reset.ps1:333` | `Get-PageTargets` | `Select-PageTargets` |
| 5 | `tools/check-browserhost-reconnect.ps1:135` | `Get-PageTargets` | `Select-PageTargets` |
| 6 | `tools/check-browserhost-reload.ps1:194` | `Get-PageWebSocket` | `Select-SinglePageTarget` |
| 7 | `tools/check-netflix-dpad/helpers.ps1:78` | `Get-PageWebSocket` | `Select-SinglePageTarget` |
| 8 | `tools/check-netflix-pause.ps1:2162` | `Get-PageWebSocket` | `Select-SinglePageTarget` |
| 9 | `tools/check-netflix-playback.ps1:271` | `Get-PageWebSocket` | `Select-SinglePageTarget` |
| 10 | `tools/check-netflix-screens.ps1:241` | `Get-PageWebSocket` | `Select-SinglePageTarget` |
| 11 | `tools/check-supervise.ps1:583` | `Get-CheckPageUrl` | `Select-SinglePageTarget` |
| 12 | `tools/check-supervise.ps1:594` | `Invoke-CheckPageEvaluate` | `Select-SinglePageTarget` |
| 13 | `tools/check-shell-long-title.ps1:291` | pętla skryptu | `Select-CdpPageTarget` (spoza listy ticketu) |
| 14 | `tools/check-netflix-pause.ps1:2218` | `Read-ShellTile` | bez zmian, nazwany wyjątek reguły |
| 15 | `tools/check-update.ps1:1073` | `Get-ShellPage` | bez zmian, nazwany wyjątek reguły |
| 16 | `tools/MediaStation.Checks.psm1:1471` | `Select-CdpPageTarget` | bez zmian, reguła modułu |
| 17 | `tools/MediaStation.Checks.psm1:1492` | `Select-SinglePageTarget` | bez zmian, reguła modułu |

- `tools/MediaStation.Checks.psm1` -- `Select-SinglePageTarget` `:1482-1496` (wzór dla nowej funkcji), `Get-CdpJson` `:1450` (nie jest eksportowana), `Start-CheckBrowser` `:1547-1587` (warunek `Wait-For` `:1570-1577` ma już `try/catch`), lista `Export-ModuleMember` to jedna długa linia `:2447`.
- `tools/MediaStation.Checks.psm1:2130` `Get-StopReason` -- żaden tekst `expected one page target` nie ma wiersza w tabeli, więc wynik to `FAIL` bez powodu. Nowy tekst reguły też nie ma wiersza: linie `STEP` zostają takie same.
- `tools/check-browserhost-adopt.ps1` -- `Get-PageTarget` zasila `Get-PageWebSocket` `:325` i `Get-PageUrl` `:327`. Krok 7 (`:1305-1331`) i 9a (`:1477`, `Set-ForeignPage -Url 'edge://newtab/'`) czekają na adres `edge://newtab/`. Wywołania w pętlach mają `try/catch` (`:471`, `:575`, `:1305`, `:1319`).
- `tools/check-browserhost-reconnect.ps1` -- `:290-293` wymaga jednej strony; `:307` czeka bez `try` na drugą stronę, a `:314` zapisuje listę. Dlatego lista, a nie `Select-SinglePageTarget`. `Get-PageTargets` woła też `New-CdpClient` `:125`.
- `tools/check-browserhost-cdp-reset.ps1` -- `:401-403` i `:451-452` liczą strony same.
- `tools/check-supervise.ps1:2795` -- czekanie z `try/catch` wokół `Get-CheckPageUrl`.
- `tools/check-checks-module.ps1` -- `Report` `:428`; `$moved` `:266`; tabela `$singleRows` i `New-CdpTarget` `:3416-3451`; atrapa serwera `Start-FakeTargetList`/`Stop-FakeTargetList` `:3847-3885` (k-te żądanie dostaje k-ty tekst); `Get-WiringRuleProblems` `:4354` (mutacje tekstu prawdziwego checku); koniec reguł AST `:5783`; opis przypadków w pomocy `:116-132` i `:225-232`. Plik sam jest w zakresie reguły.
- `tests/MediaStation.Core.Tests/BrowserAutomationGuardTests.cs` -- liczy pliki z `ClientWebSocket`. Lista plików się nie zmienia. Nie zmieniać.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:5070` -- wpis DW-468. Wzór zamknięcia: DW-545 (`status: done 2026-12-24` i linia `Update` z `zamknięte przez backlog-56 (...), commit kodu <sha>`).

## Tasks & Acceptance

**Execution:**
- [x] `tools/check-checks-module.ps1` -- najpierw dodaj przypadki i regułę z Design Notes, bez zmiany kodu checków; dodaj `Select-PageTargets` do `$moved`; uruchom raz i zapisz czerwone przypadki -- dowód, że nowe przypadki łapią starą logikę
- [x] `tools/MediaStation.Checks.psm1` -- dodaj i wyeksportuj `Select-PageTargets [-IncludeNewTab]`; warunek gotowości `Start-CheckBrowser` woła `Select-SinglePageTarget` w swoim `try/catch`; popraw komentarz `Start-CheckBrowser` -- BUG-01, BUG-03
- [x] `tools/check-browserhost-action.ps1`, `tools/check-browserhost-reload.ps1`, `tools/check-netflix-dpad/helpers.ps1`, `tools/check-netflix-pause.ps1`, `tools/check-netflix-playback.ps1`, `tools/check-netflix-screens.ps1` -- `Get-PageWebSocket`: linie filtru i licznika zastąp wywołaniem `Select-SinglePageTarget` -- BUG-02
- [x] `tools/check-supervise.ps1` -- to samo w `Get-CheckPageUrl` i `Invoke-CheckPageEvaluate` -- BUG-02, BUG-03
- [x] `tools/check-browserhost-cdp-reset.ps1`, `tools/check-browserhost-reconnect.ps1` -- `Get-PageTargets` zwraca `@(Select-PageTargets ...)`; wywołania bez zmian -- BUG-02
- [x] `tools/check-browserhost-adopt.ps1` -- `Get-PageTarget`: filtr to `Select-PageTargets -IncludeNewTab`; licznik i `throw` zostają; krótki komentarz podaje powód (nowa karta w kroku 7 i 9a) -- BUG-02
- [x] `tools/check-shell-long-title.ps1` -- pętla: `$target = Select-CdpPageTarget -Targets (Invoke-RestMethod ...)` w tym samym `try/catch`; komentarz o rozwijaniu listy usuń, bo funkcja modułu ją rozwija -- BUG-02, BUG-03
- [x] `tools/check-checks-module.ps1` -- dopisz nowe przypadki do opisu w pomocy; uruchom ponownie w obu edycjach -- BUG-04
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- zamknij DW-468; dodaj `DW-NEW-backlog-59-1` i `DW-NEW-backlog-59-2` (Design Notes); pierwszy wpis daj też do `deferred` tego planu -- BUG-05
- [x] ten plan -- w Implementation Notes zapisz spis miejsc po zmianie (wynik reguły: plik, linia, funkcja), czerwony i zielony bieg z poleceniem, kodem wyjścia i commitem -- dowód

**Acceptance Criteria:**
- BUG-01: WHEN `Start-CheckBrowser` ocenia listę z `edge://sync-confirmation-dialog/` i `about:blank`, the system shall uznać przeglądarkę za gotową na `about:blank`.
- BUG-02: WHEN check szuka strony w miejscu 1-13 ze spisu, the system shall wybrać cel funkcją modułu.
- BUG-02: IF lista ma dwie zwykłe strony, THEN the system shall dać ten sam rodzaj wyniku co przed zmianą (wyjątek, a w miejscach 4 i 5 listę dwóch stron).
- BUG-03: WHILE lista nie ma jeszcze strony, the system shall ponawiać odczyt do dotychczasowego limitu miejsca.
- BUG-04: WHEN biegnie `check-checks-module.ps1 -NoDesktop`, the system shall sprawdzić każdy `tools/check-*.ps1`, każdy `*.ps1` w folderach `tools/check-*/` i moduł.
- BUG-04: IF taki plik ma własny filtr celu `page` poza regułami modułu i nazwanymi wyjątkami, THEN the system shall dać `CASE FAIL` z plikiem, linią i funkcją.
- BUG-05: WHEN ticket się kończy, the system shall mieć we wpisie DW-468 `status: done` z datą i linię `Update` z dowodem i odnośnikiem do backlog-59.

## Implementation Notes

Dev backlog-59, 2026-12-24, ran on ALDER (`B760 Pro RS/D4`, Windows 11 Home). Implementacja w tej sesji, bez subagenta (route `full`).

**Commity:** `08e876c958ac155c708f5c442b075dc8562ec279` (moduł, checki, przypadki i reguła), `e62a2b8b047e52b9854594da7046b223d077b5da` (tylko `check-checks-module.ps1`: asercja na tekst problemu z plikiem, linią i funkcją, z audytu macierzy BUG-04), `2f631cd9c89df1f6885103445fc91f3b8eed2829` (poprawki z przeglądu: przypadek `supervise-evaluate` i kolejność linii w DW-468).

**Spis filtrów po zmianie** (funkcja `Find-PageFilters` reguły, 51 plików, pwsh 7):
- `tools/MediaStation.Checks.psm1:1471` `Select-CdpPageTarget`, `:1492` `Select-SinglePageTarget`, `:1505` `Select-PageTargets` (reguły modułu).
- `tools/check-netflix-pause.ps1:2216` `Read-ShellTile` i `tools/check-update.ps1:1073` `Get-ShellPage` (nazwane wyjątki).
- Wywołania funkcji modułu w miejscach z Code Map 1-13: moduł `Start-CheckBrowser` (`:1586`), `check-browserhost-action.ps1:210`, `-adopt.ps1:321`, `-cdp-reset.ps1:333`, `-reconnect.ps1:135`, `-reload.ps1:194`, `check-netflix-dpad/helpers.ps1:78`, `check-netflix-pause.ps1:2162`, `-playback.ps1:271`, `-screens.ps1:241`, `check-supervise.ps1:583` i `:592`, `check-shell-long-title.ps1:290`.

**Uwagi:**
- Czerwony bieg przed zmianą checków (nowe przypadki na starym kodzie): 43 problemy, czyli `import` (czyta `$moved`), `select-page-targets-*` (11), `check-browser-ready-*` z oknem synchronizacji (2), `page-target-site-*` z oknem synchronizacji (27), `own-page-filter` (13 filtrów) i `own-page-filter-rule`. Żaden inny przypadek nie był czerwony.
- `check-browser-ready-*`: atrapa `Get-CdpJson` działa, bo blok warunku jest zbudowany z tekstu AST i uruchomiony z bloku literalnego skryptu, także przez `Wait-For` modułu.
- `sed` w Git Bash zapisał `MediaStation.Checks.psm1` z LF; przywrócone CRLF bez BOM przed commitem (`git ls-files --eol`: `w/crlf` dla wszystkich zmienionych `tools/`).

## Plan Change Log

## Review Triage Log

### 2026-12-24 — Review pass
- verdicts: 26 findings — high 0, medium 1, low 16, false 6, maybe-false 3
- findings:
  - `[low]` `[patch]` BH: linia `Update` z zamknięciem DW-468 stoi przed starszymi liniami, więc ostatnia linia wpisu mówi „zostaje `open`” — potwierdzone w pliku (linia backlog-56 kończy się „Wpis zostaje `open`”). Poprawka: linia przeniesiona na koniec wpisu DW-468.
  - `[low]` `[defer]` BH: AD-19 jest sprzeczne z kodem i nic tego nie zapisuje — tekst architektury jest nieaktualny, plik nie należy do ticketu; wpis w `deferred` i punkt `Open` w handoffie.
  - `[false]` `[reject]` BH: gotowość `Start-CheckBrowser` jest luźniejsza niż trzeba (`about:blank` i `edge://newtab/`) — to zamierzona reguła modułu (strona `edge://` nie jest zwykłą stroną, BUG-01); Edge kiosk startuje z `about:blank`, żadna ścieżka nie otwiera tam nowej karty przed gotowością.
  - `[maybe-false]` `[reject]` BH: check adopcji nie widzi innych stron `edge://` niż `edge://newtab/` — obserwacja w repo to `edge://newtab/` (komentarze checku, 2026-11-11); rozstrzygnąłby żywy bieg kroku 7 na innej wersji Edge. Gdyby prawda, to low: check kończy się głośnym błędem.
  - `[low]` `[reject]` BH: reguła `own-page-filter` nie widzi `.Equals`, `switch`, indeksu, zmiennej ani braku filtru — wszystkie 17 kopii w repo to porównania `-eq`, a plan definiuje te dwa kształty; wykrywanie kolejnych to nowe gałęzie.
  - `[low]` `[reject]` BH: reguła nie czyta here-stringów, podfolderów `check-*` i `tools/live-run` — dziś nie ma tam kopii (skrypt interceptora woła `Select-SinglePageTarget`, podfolderów brak); czytanie here-stringów to osobny parser.
  - `[low]` `[reject]` BH: straż nazwanych wyjątków jest słaba (`-eq $false`, filtr `foreach`/`if`) — są dwa wyjątki, oba z `Where-Object` i dodatnim `-match`; taki zapis jest mało prawdopodobny, a poprawka to nowe warunki.
  - `[low]` `[reject]` BH: komunikaty błędów nie mają już portu — port jest w parametrach checku, a komunikat podaje liczbę celów i stron; dopisanie portu to owijka w ośmiu miejscach.
  - `[low]` `[patch]` BH: `page-target-site-supervise-evaluate-*` nie odróżnia wybranego celu (każdy socket na porcie 1) — potwierdzone; wybór okna synchronizacji też dałby `GetResult`. Poprawka: okno synchronizacji w listach ma `webSocketDebuggerUrl` `http://`, więc jego wybór kończy się błędem `ConnectAsync`.
  - `[low]` `[reject]` BH: BUG-03 ma przypadek tylko w dwóch miejscach — pętle w `check-supervise` i w adopcji nie zmieniły się i mają `try/catch`; test niezmienionych pętli to nowy kod.
  - `[maybe-false]` `[reject]` BH: `probe-tiles.ps1` kończy czekanie przy dowolnej stronie `page` — rozstrzygnąłby bieg sondy na świeżym profilu; gdyby prawda, to low: sonda dla człowieka, dalsze kroki szukają strony po znaczniku.
  - `[low]` `[reject]` BH: predykat strony jest zapisany trzy razy — plan zabrania zmiany ciał dwóch starych funkcji, a zgodność pilnuje przypadek `select-page-targets-agrees-with-single`. Komentarz o „obu funkcjach” mówi o `selectPageTarget` i `Select-CdpPageTarget` i jest poprawny.
  - `[low]` `[reject]` ECH: reguła przepuszcza `.Equals`, `switch` i zmienną — ta sama przyczyna i ten sam powód co wyżej.
  - `[low]` `[reject]` ECH: `-match` na `$ShellHost` może stać w innej instrukcji niż filtr — ta sama przyczyna co słaba straż wyjątków; dziś oba warunki stoją w tym samym bloku `Where-Object`.
  - `[maybe-false]` `[reject]` ECH: nowa karta pod innym adresem `edge://` niż `edge://newtab/` — jak uwaga BH o adopcji; dokładny adres to decyzja (auto) planu.
  - `[low]` `[reject]` IA: BUG-01 testuje tylko blok `-Condition`, nie całą funkcję — cała funkcja startuje Edge z oknem, a tego build nie robi (live checks off).
  - `[low]` `[reject]` IA: wywołujący, którzy sami liczą strony (`cdp-reset`, `reconnect`), nie są uruchomieni — ich kod się nie zmienił, a lista z funkcji jest przetestowana dla 0, 1 i 2 stron.
  - `[low]` `[reject]` IA: ponawianie testowane tylko w dwóch pętlach — ta sama przyczyna co uwaga BH o BUG-03.
  - `[low]` `[reject]` IA: BUG-04 jest węższe niż dosłowny tekst (kształty, dwa wyjątki, pliki poza `check-*`) — wyjątki i kształty to decyzje (auto) planu; `bug23-monitor.ps1` ma wpis `DW-NEW-backlog-59-2`.
  - `[false]` `[reject]` IA: reprodukcja na prawdziwym Edge nie biegła — żywe punkty są `not-applicable` z decyzji użytkownika (live checks off).
  - `[low]` `[reject]` IA: trzy selektory powtarzają predykat — ta sama przyczyna co uwaga BH o trzech zapisach.
  - `[false]` `[reject]` IA: `check-shell-long-title` woli teraz `about:blank` — to zamierzone (decyzja 3 planu): stary filtr mógł wziąć okno synchronizacji.
  - `[false]` `[reject]` IA: inne miejsca ignorują każdą stronę `edge://` — to reguła modułu, której wymaga ticket (BUG-02).
  - `[medium]` `[defer]` IA: przypadek 9a startuje `Start-FetchInterceptor`, który odrzuca `edge://newtab/` — błąd sprzed zmiany; już jest w `deferred` i w `DW-NEW-backlog-59-1`, bez drugiego wpisu.
  - `[false]` `[reject]` IA: pełna bramka nie biegła — brief: „gate not run: lead queues it”.
  - `[false]` `[reject]` IA: `deferred-work.md` i plan nie były scommitowane — stan w środku biegu; commit jest częścią przeglądu i finalizacji.

## Design Notes

**Decyzje (2026-12-24 (auto), Plan backlog-59):**

1. **Nowa funkcja `Select-PageTargets`.** Dwa checki potrzebują listy stron, a check adopcji potrzebuje nowej karty. `Select-SinglePageTarget` daje tylko jedną stronę i odrzuca każdy adres `edge://`, a jej zachowanie nie może się zmienić. Funkcja zwraca każdy cel `page` (wielkość liter się liczy), którego `url` jest tekstem i nie zaczyna się od `edge://` ani `devtools://` (Ordinal). Z `-IncludeNewTab` liczy się też `edge://newtab/`. Nie rzuca wyjątku. Listę rozwija jak wzór (`ForEach-Object { $_ }`, 5.1).
2. **Bez refaktoru dwóch starych funkcji.** Ich ciała zostają, więc diff sam dowodzi granicy ticketu. Przypadek zgodności pilnuje, że nowa funkcja i `Select-SinglePageTarget` mają tę samą regułę.
3. **`check-shell-long-title.ps1` dostaje regułę modułu.** Filtr patrzy tylko na `type` i bierze pierwszą stronę, więc może wziąć okno synchronizacji. Edge startuje tam na `about:blank`, a `Select-CdpPageTarget` woli ten adres.
4. **`Get-ShellPage` i `Read-ShellTile` to nazwane wyjątki.** Filtr podaje szukany adres (`-match` na `$ShellHost`), więc strona `edge://` nie przejdzie i wady DW-468 tam nie ma. Funkcje modułu wybierają kartę bez znajomości adresu, więc nie pasują. `check-update.ps1` zostaje bez zmian.

**Reguła AST** (`own-page-filter`, próba na Base dała dokładnie 17 miejsc). Trafienie to jedno z dwóch:
- `BinaryExpressionAst` (nie `-and`, `-or`, `-xor`), w którym jedna strona ma dostęp do pola `type`, a druga stałą tekstową `page` (bez wielkości liter, po usunięciu `^` i `$`);
- `CommandAst` `Where-Object`, `where` albo `?` ze słowami `type` i `page` (`Where-Object type -eq page`).

Dozwolone: w module funkcje `Select-CdpPageTarget`, `Select-SinglePageTarget`, `Select-PageTargets`; poza modułem tabela dwóch wyjątków `plik|funkcja` z powodem. Wyjątek działa tylko wtedy, gdy ten sam blok filtru ma `-match` na `.url` z `$ShellHost` po prawej stronie. Każdy wyjątek musi mieć dokładnie jedno trafienie. Reguła musi przeczytać co najmniej 45 plików (dziś 51).

**Przypadki ujemne** (`own-page-filter-rule`):
- stary filtr wstawiony przez `Get-WiringRuleProblems` do `check-browserhost-action.ps1` i do `check-netflix-dpad/helpers.ps1`;
- krótkie źródła: `Where-Object type -eq page`, `'page' -ceq [string]$_.type`, `-in @('page')`, `-match '^page$'`, filtr w obcej funkcji modułu, wyjątek bez warunku na adres, wyjątek w innej funkcji;
- źródła, które mają przejść: `$_.data.type -eq 'ShowShell'`, `$x.type -eq 'native' -and $y -eq 'page'`.

**Przypadki zachowania** (bez Edge, w obu edycjach):
- `select-page-targets-*`: tabela list. Zgodność: na każdym wierszu `$singleRows` jedna strona z `Select-PageTargets` to ten sam cel co z `Select-SinglePageTarget`, a inna liczba stron to jego błąd.
- `check-browser-ready-*`: blok `-Condition` jedynego `Wait-For` w `Start-CheckBrowser` wzięty z AST i uruchomiony z atrapą `Get-CdpJson`. Próba na Base: dla okna synchronizacji i `about:blank` stary blok daje `$false`.
- `page-target-site-*`: funkcja każdego miejsca 2-12 wzięta z AST pliku i uruchomiona na `Start-FakeTargetList`. Listy: okno i strona, dwie strony, brak strony; dla adopcji także nowa karta. `Invoke-CheckPageEvaluate`: `webSocketDebuggerUrl` wskazuje zamknięty port, więc dobry wybór kończy się błędem połączenia, a nie błędem reguły.
- `page-target-site-shell-long-title`: pętla `while` wzięta z AST. Pierwsza odpowiedź to pusta lista, druga to okno synchronizacji przed `about:blank`.

Brak funkcji, bloku albo pętli w pliku to `CASE FAIL`, a nie pominięcie i nie przerwanie skryptu.

**Nowe wpisy DW** (`owner: backlog`):
- `DW-NEW-backlog-59-1`, medium: `Start-FetchInterceptor` odrzuca `edge://newtab/`, a przypadek 9a `check-browserhost-adopt.ps1` startuje go właśnie na tej stronie (`:1477-1481`). Gdy `/json/list` podaje `edge://newtab/` (UM760, 2026-11-11), bieg kończy się w 9a błędem `no single page target`. Dowód z kodu: przypadek `select-single-page-target-only-edge-pages`. Bieg na żywo: `not-applicable` (live checks off).
- `DW-NEW-backlog-59-2`, low: `tools/bug23-monitor.ps1:1493` bierze pierwszy cel `page` i może wziąć okno `edge://`. Plik nie jest checkiem, więc reguła go nie czyta. (`tools/pause-measure.ps1:471` i `:609` podają szukany adres, więc nie mają tej wady).

## Verification

Maszyna planu: ALDER (`B760 Pro RS/D4`). Przed biegiem testów sprawdź, że nie ma mutexa `Local\MediaStation.Gate` (DW-494).

**Commands:**
- `npm run contracts` w `web/`, potem `dotnet build MediaStation.slnx` -- expected: kod 0
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` na nowych przypadkach i starych checkach -- expected: kod 1; czerwone `own-page-filter`, `check-browser-ready-*` z oknem synchronizacji, `page-target-site-*` z oknem synchronizacji; żaden stary przypadek nie jest czerwony poza tymi, które czytają `$moved`
- `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` po zmianie, w tle, limit 45 min -- expected: `SELFTESTS PASS`, kod 0
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` po zmianie -- expected: `All module cases passed.`, kod 0 w obu
- `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` (krok `check-checks-module` bramki się zmienia) -- expected: kod 0
- `dotnet test --filter "Category!=Desktop"` raz, całe wyjście do pliku logu z briefu etapu -- expected: 0 czerwonych
- `git diff --stat 406375c689fc5d6dedbfcfbb5420bf378e944147` -- expected: tylko pliki z zadań i pliki ticketu; liczba linii zgodna ze zmianą (CRLF bez zmian)
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` -- gate not run: lead queues it

**Zapis biegów Dev (ALDER, 2026-12-24):**
- `npm run contracts` w `web/` -- kod 0, na `d06a106d`.
- `dotnet build MediaStation.slnx` -- kod 0 (0 błędów), na `d06a106d`.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` na nowych przypadkach i starych checkach -- kod 1, `FAILED: 43 problem(s)`, na `d06a106d` plus nowe przypadki w drzewie roboczym; log `%TEMP%\mediastation-briefs\backlog-59-dev-module-red.log`.
- `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` -- kod 0, `SELFTESTS PASS: 29 checks x 2 editions + node --test (10 files)`, na `08e876c9`.
- `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` -- kod 0, `SELFTEST PASS (55 cases)`, na `08e876c9`.
- `dotnet test --filter "Category!=Desktop"` -- kod 0, 6572 testy, 0 czerwonych, na `08e876c9`; log `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\backlog-59-dev-test-1.log`.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- kod 0, `All module cases passed.`, 479 `CASE PASS`, na `e62a2b8b`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` -- kod 0, `All module cases passed.`, 479 `CASE PASS`, na `e62a2b8b`.
- `git diff --stat 406375c689fc5d6dedbfcfbb5420bf378e944147` -- tylko pliki ticketu i plan.
- `tools/run-gates.ps1 -Ref <ref>` -- gate not run: lead queues it.
- Po poprawkach z przeglądu, na `2f631cd9`: `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- kod 0, 479 `CASE PASS`, 0 `CASE FAIL`.
- Po poprawkach, na `2f631cd9`: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` -- kod 0, 479 `CASE PASS`, 0 `CASE FAIL`.
- Po poprawkach, na `2f631cd9`: `dotnet test --filter "Category!=Desktop"` -- kod 0, 6572 testy, 0 czerwonych; log `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\backlog-59-dev-test-2.log`.
- Commity po `08e876c9` zmieniają w `tools/` tylko `check-checks-module.ps1`, którego nie uruchamiają self-testy checków ani `run-gates -SelfTest`, więc tych dwóch biegów nie powtórzono.
- Przed biegami testów sprawdzano mutex `Local\MediaStation.Gate`; inne bramki wstrzymywały biegi kilka razy, żaden bieg nie szedł obok bramki w chwili startu.

**Live (not-applicable: live checks off):**
- `tools/check-browserhost-action.ps1`, `-adopt`, `-cdp-reset`, `-reconnect`, `-reload` na świeżym profilu Edge 158 lub nowszego: żaden bieg nie kończy się tekstem `expected one page target` ani `no single page target`, gdy przeglądarka ma okno `edge://sync-confirmation-dialog/`.
- `tools/check-browserhost-adopt.ps1`, krok 7: po `VK_BROWSER_HOME` zapis `foreign-document` ma origin nowej karty.
- `tools/check-supervise.ps1`, krok 10 (bieg F), `tools/check-hotfix-driver.ps1` i `tools/check-smoke.ps1`: `Start-CheckBrowser` kończy się w 20 s przy otwartym oknie synchronizacji.
- `tools/check-netflix-dpad.ps1`, `-pause`, `-playback`, `-screens`: strona Netflixa jest znaleziona przy otwartym oknie synchronizacji.
- `tools/check-shell-long-title.ps1`: `STEP all PASS`.

## Auto Run Result

Status: built

**Zmiana.** `Start-CheckBrowser` i checki PowerShell biorą cel strony CDP funkcją modułu, więc okno `edge://sync-confirmation-dialog/` świeżego profilu nie jest drugą stroną. Nowa funkcja `Select-PageTargets [-IncludeNewTab]`. Reguła AST `own-page-filter` odrzuca nowy własny filtr. DW-468 ma `status: done 2026-12-24`. Maszyna: ALDER (`B760 Pro RS/D4`).

**Pliki:**
- `tools/MediaStation.Checks.psm1` -- `Select-PageTargets`, warunek gotowości `Start-CheckBrowser` przez `Select-SinglePageTarget`.
- `tools/check-checks-module.ps1` -- przypadki `select-page-targets-*`, `check-browser-ready-*`, `page-target-site-*`, reguła `own-page-filter` i jej przypadek ujemny, opis w pomocy.
- `tools/check-browserhost-action.ps1`, `-reload.ps1`, `check-netflix-dpad/helpers.ps1`, `check-netflix-pause.ps1`, `-playback.ps1`, `-screens.ps1`, `check-supervise.ps1` -- `Select-SinglePageTarget`.
- `tools/check-browserhost-cdp-reset.ps1`, `-reconnect.ps1` -- `Select-PageTargets`.
- `tools/check-browserhost-adopt.ps1` -- `Select-PageTargets -IncludeNewTab`.
- `tools/check-shell-long-title.ps1` -- `Select-CdpPageTarget`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-468 zamknięty, `DW-NEW-backlog-59-1` (medium) i `DW-NEW-backlog-59-2` (low).

**Przegląd** (thorough: blind-hunter, edge-case-hunter, verification-gap, intent-alignment): 26 uwag, high 0, medium 1, low 16, false 6, maybe-false 3. Szczegóły i powody w `## Review Triage Log`.
- Poprawione (2, low): kolejność linii `Update` w DW-468; przypadek `page-target-site-supervise-evaluate-*` odróżnia teraz wybór okna synchronizacji.
- Odłożone (2): luka przypadku 9a adopcji (medium, błąd sprzed zmiany, `DW-NEW-backlog-59-1`); nieaktualny tekst AD-19 (low, `deferred`).
- Odrzucone low (14): kształty filtru, których reguła nie widzi (`.Equals`, `switch`, zmienna; dwie uwagi i jedna z audytu) -- kopie w repo to `-eq`; here-stringi i pliki poza `check-*` -- dziś bez kopii; słaba straż wyjątków (dwie uwagi) -- dwa wyjątki z `Where-Object`; brak portu w komunikacie -- port jest w parametrach checku; niezmienione pętle czekania bez przypadku (dwie uwagi); potrójny zapis predykatu (dwie uwagi) -- plan zabrania zmiany starych funkcji, zgodność ma przypadek; tylko blok warunku `Start-CheckBrowser` -- cała funkcja startuje Edge z oknem; wywołujący, którzy liczą strony -- kod bez zmian.
- Odrzucone maybe-false (3), gdyby prawda to low: inny adres nowej karty niż `edge://newtab/` (dwie uwagi); czekanie `probe-tiles.ps1` na dowolną stronę.
- Odrzucone false (6): luźniejsza gotowość `Start-CheckBrowser` (reguła modułu); brak biegu na prawdziwym Edge (live checks off); `long-title` woli `about:blank` (decyzja planu); ignorowanie stron `edge://` (wymóg ticketu); brak pełnej bramki (brief); niescommitowane pliki (stan w środku biegu).

**Ponowny przegląd:** nie jest zalecany (`false`): poprawiono tylko dwie uwagi low.

**Weryfikacja** (polecenia, kody i commity w `## Verification`): czerwony bieg na starych checkach (43 problemy); po zmianie `check-checks-module.ps1 -NoDesktop` zielony w pwsh 7 i 5.1 (479 przypadków), `run-all-check-selftests.ps1` zielony (29 checków x 2 edycje i `node --test`), `run-gates.ps1 -SelfTest` zielony (55), `dotnet test --filter "Category!=Desktop"` zielony (6572). Pełna bramka: gate not run: lead queues it. Punkty żywe: `not-applicable` (live checks off).

**Ryzyka:**
- Żaden check nie biegł na żywym Edge 158; dowody to listy CDP z fałszywego serwera i funkcje wzięte z AST.
- Przypadek 9a `check-browserhost-adopt.ps1` prawdopodobnie nadal pada na żywo (`DW-NEW-backlog-59-1`).
- `bmad-build-auto` jest przestarzały; następca to `bmad-agent-dev` (Amelia) w trybie auto.
