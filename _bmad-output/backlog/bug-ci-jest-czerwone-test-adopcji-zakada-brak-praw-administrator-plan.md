---
title: 'backlog-66: test adopcji mierzy prawa procesu, a harness L3 nie zgłasza żądania zamkniętego okna'
type: bugfix
ticket: 66
created: '2026-12-27'
status: built
baseline_revision: '3d54deec8510dfef605311b2cb70743f3316225a'
route: full
route_source: pinned
risk: low
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
context: []
warnings: []
deferred:
  - summary: >-
      DW-NEW-backlog-66-1: tools/probe-moonlight.ps1 zatrzymuje drzewo z jednego odczytu i liczy dzieci atrapy bez czasu startu; tools/run-gates.ps1 zatrzymuje drzewo z jednego odczytu.
    evidence: |-
      Ten sam kod co w probe-tiles.ps1 przed poprawką. Brak czasu startu dał reprodukowaną czerwień w probe-tiles.ps1.
    location: >-
      tools/probe-moonlight.ps1 (Get-ProbeTreeIds, Stop-ProbeTree, odczyt dzieci około wiersza 1262)
    severity: medium
---

<intent-contract>

## Intent

**Traces:** BUG-01, BUG-02, BUG-03, BUG-04, BUG-05

**Problem:** Bieg CI 52159626217 ma dwa czerwone testy, choć produkt działa poprawnie. Test adopcji oczekuje na sztywno `Elevated = False`, a runner ma prawa administratora. Harness L3 zapisuje w `run.errors` żądanie okna, które zamknęło się przed odpowiedzią.

**Approach:** Test adopcji mierzy prawa własnego procesu. Harness pomija błąd `cdp closed` na kanale okna tylko wtedy, gdy główny kanał potwierdzi, że to okno znikło. Każdy inny błąd kanału zostaje w `run.errors`.

## Boundaries & Constraints

**Always:**
- Reguła działa w obu kolejnościach: kanał okna zamyka się przed `Target.targetDestroyed` albo po nim.
- `settle()` czeka też na rozstrzygnięcie tej reguły.
- Tekst wpisu, który zostaje, jest bez zmian: `<co>: <błąd>`.
- Pliki w kopii roboczej mają CRLF. Po każdej edycji `git diff --stat` pokazuje tylko linie ticketu.
- Kod, komentarze i nazwy testów są po angielsku. Plan jest po polsku.

**Never:**
- Bez wyciszenia testu, ponowień, pominięcia na CI i filtra po nazwie `favicon`.
- Bez zmian w `src/`, `tools/`, `.github/` i `web/page/edge/website.edge.test.ts` (ten plik zmienia ticket 2.13). Gdy potrzebna jest zmiana innego pliku, zatrzymaj pracę jako `blocked` i nazwij plik.
- Bez procesu z podniesionymi prawami, testów Desktop, żywych checków, aplikacji, Edge z oknem, konta Netflix i pełnej bramki.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| BUG-01 | Proces testu bez praw administratora | ALDER | oba fakty mają `Elevated: false` | brak błędu |
| BUG-01 | Proces testu z prawami administratora | runner CI | oba fakty mają `Elevated: true` | brak błędu |
| BUG-02 | Kanał zamyka się pierwszy | wstrzymane żądanie, `close` kanału, potem `Target.targetDestroyed` | `run.errors` jest puste po `settle()` | błąd `cdp closed` pominięty |
| BUG-02 | Okno znika pierwsze | wstrzymane żądanie, `Target.targetDestroyed`, potem `close` kanału | `run.errors` jest puste po `settle()` | błąd `cdp closed` pominięty |
| BUG-03 | Okno żyje, kanał się zamyka | `close` kanału; znika tylko inne okno | jeden wpis `opened page <adres>: cdp closed` | wpis powstaje po limicie czekania |
| BUG-03 | Wywołanie przekracza limit | brak odpowiedzi, potem okno znika | jeden wpis `... cdp timeout: Fetch.failRequest` | wpis powstaje od razu i zostaje |
| BUG-03 | Edge odpowiada błędem | odpowiedź z `error`, potem okno znika | jeden wpis z tekstem błędu Edge | wpis powstaje od razu i zostaje |

</intent-contract>

## Code Map

Numery wierszy są z bazy `87577744`.

- `tests/MediaStation.App.Tests/NativeAdoptionProcessTests.cs:53,67` -- dwa porównania z `false` na sztywno. Host dostaje prawdziwe `ProcessElevation.Read` (wiersz 172), a program dziedziczy prawa procesu testu.
- `tests/MediaStation.App.Tests/ProcessElevationTests.cs:12` -- wzór pomiaru: `WindowsIdentity` i `WindowsPrincipal.IsInRole`. Tylko do odczytu.
- `web/page/edge/harness.ts:501` (`track`) -- zapisuje błąd każdego wywołania, na które harness nie czeka. Używa go też główny kanał: nie zmieniaj go.
- `web/page/edge/harness.ts:766` i `:925` -- `destroyed` i `waitTargetClosed(targetId, timeoutMs)`. `waitTargetClosed` kończy się od razu, gdy okno już znikło. Odrzuca po limicie albo po zamknięciu głównego kanału. Użyj go ponownie.
- `web/page/edge/harness.ts:955` (`attachOpened`) -- dwa śledzone wywołania na kanale okna: odpowiedź na żądanie (987) i `Runtime.addBinding` po nawigacji (990). Kanał nie przechodzi przez `explain`, więc jego błąd ma dokładny tekst `cdp closed`.
- `tools/cdp.mjs:204,305` -- źródło tekstu `cdp closed`, także dla wysłania po zamknięciu. Tylko do odczytu.
- `web/page/edge/harness.edge.test.ts:448-610` (`withStandIn`) -- namiastka Edge z backlog-57: `spawn`, `fetch` i `WebSocket` bez procesu. Dziś zna jeden kanał i stałą listę `/json/list`.

**BUG-05, przegląd miejsc z tą samą przyczyną (2026-12-27):**

| Przyczyna | Wynik |
|---|---|
| Prawa procesu na sztywno | Innych miejsc nie ma. Prawdziwego `ProcessElevation.Read` używają tylko `NativeAdoptionProcessTests` i `ProcessElevationTests`, a ten drugi już mierzy prawa. Testy w `MediaStation.Core.Tests` podają wartość z namiastki. Bieg CI z prawami administratora miał 8077 zielonych, 1 czerwony i 0 pominiętych testów. |
| Śledzone wywołanie na kanale okna | Jest jedno inne miejsce: `Runtime.addBinding` po nawigacji okna (wiersz 990). Ten ticket je poprawia. |
| Śledzone wywołania głównego kanału (702, 720, 721, 746, 747, 764, 780) | Inna przyczyna: główny kanał nie zamyka się z oknem. Bez zmian. |

## Tasks & Acceptance

**Execution:**
- [x] `web/page/edge/harness.edge.test.ts` -- rozszerz `withStandIn` o jedno okno i dodaj przypadki z Design Notes. Uruchom je na niezmienionym `harness.ts` i zapisz czerwone nazwy z komunikatami asercji w `## Implementation Notes` -- BUG-04.
- [x] `web/page/edge/harness.ts` -- w `attachOpened` śledź oba wywołania kanału okna według reguły z Design Notes. Dopisz regułę do komentarza `attachOpened` w `EdgeRun` -- BUG-02, BUG-03, BUG-05.
- [x] `tests/MediaStation.App.Tests/NativeAdoptionProcessTests.cs` -- zmierz prawa procesu testu na początku testu (wzór z `ProcessElevationTests`) i podaj wynik w obu porównaniach. Nie używaj `ProcessElevation` do oczekiwanej wartości -- BUG-01.
- [x] Plan, `## Implementation Notes` -- zapisz maszynę, komendy z `## Verification` z kodem wyjścia i commitem, oraz wynik dwóch mutacji -- BUG-04.
- [x] `tools/probe-tiles.ps1`, `Stop-ProbeTree` -- czytaj listę procesów ponownie po każdym zatrzymaniu. Zakończ tylko po pełnym odczycie zrobionym po śmierci korzenia, który nie ma dziecka. Po limicie czasu napisz linię `PROBLEM` -- BUG-06.
- [x] `tools/probe-tiles.ps1`, `Start-ProbeStandIn` -- licz tylko dzieci, które wystartowały po rodzicu -- BUG-07.
- [x] `tools/probe-tiles.ps1`, self-test -- dodaj przypadki z podłożonym odczytem. W przypadkach z atrapą napisz, który proces został -- BUG-06, BUG-07, BUG-08.
- [x] Plan -- zapisz dowód, komendy z kodem wyjścia i commitem oraz to, czego nie udowodniono.

**Acceptance Criteria:**
- BUG-01: WHEN biegnie test adopcji, the oczekiwane `Elevated` w obu porównaniach shall być prawami procesu testu z `WindowsPrincipal`.
- BUG-02: WHEN okno strony znika przed odpowiedzią harnessu, the `run.errors` shall nie mieć wpisu o jego żądaniu ani o jego `Runtime.addBinding`, w obu kolejnościach zdarzeń.
- BUG-03: IF kanał zamyka się, a jego okno żyje, wywołanie przekracza limit albo Edge odpowiada błędem, THEN the `run.errors` shall mieć jeden wpis o tym wywołaniu.
- BUG-04: WHEN nowe przypadki biegną na starym harnessie, the przypadki BUG-02 shall być czerwone na asercji `run.errors`, a przypadki BUG-03 zielone. WHEN biegną na nowym harnessie, the wszystkie shall być zielone.
- BUG-05: The plan shall wymieniać inne miejsca z tą samą przyczyną, a diff shall poprawiać tylko je.
- BUG-06: IF odczyt listy procesów zawodzi albo nie ma w nim dziecka, THEN the `Stop-ProbeTree` shall zakończyć dziecko po następnym odczycie. IF żaden odczyt nie działa albo proces zostaje na liście, THEN the `Stop-ProbeTree` shall napisać linię `PROBLEM`.
- BUG-07: WHEN atrapa szuka dzieci rodzica, the lista shall nie mieć procesu starszego od rodzica.
- BUG-08: WHEN przypadek z atrapą jest czerwony, the jego opis shall podać rolę (`parent` albo `child`), nazwę i pid każdego procesu, który został.
- The commity etapu dev #2 (od `0ae6aef1`) shall zmieniać tylko `tools/probe-tiles.ps1`, plan i wpisy odłożone. Commity etapu dev #1 zmieniają tylko trzy pliki testów, plan i metryki.

## Implementation Notes

- Maszyna: ALDER (płyta `B760 Pro RS/D4`), 2026-12-28. Etap dev, baza etapu `3d54deec8510dfef605311b2cb70743f3316225a`.
- Zmienione pliki: `web/page/edge/harness.ts`, `web/page/edge/harness.edge.test.ts`, `tests/MediaStation.App.Tests/NativeAdoptionProcessTests.cs`. Commity kodu: `bc795abb`, `47af58f7` (poprawki z przeglądu: komentarz przy `GONE_AFTER_CLOSE_MS`, jeden przełącznik błędu `errorOn` w namiastce).
- Reguła i przypadki są takie, jak w Design Notes. Prawdziwy Edge (`159.0.4402.78`) w `npm run test:edge` nie dał innego błędu okna.
- BUG-04, stary `harness.ts` (z `3d54deec`): trzy przypadki czerwone na asercji `run.errors`, każdy z komunikatem `AssertionError: expected [ Array(1) ] to deeply equal []`:
  - `has no error for a request when the channel closes before Target.targetDestroyed` -- wpis `opened page https://site.l3.invalid/favicon.ico: cdp closed`;
  - `has no error for a request when Target.targetDestroyed comes before the close of the channel` -- ten sam wpis;
  - `has no error for the binding after a navigation of a window that goes away` -- wpis `addBinding after navigation of the opened page: cdp closed`.
  Trzy przypadki BUG-03 były zielone. Na nowym harnessie 6 z 6 jest zielonych.
- Mutacja „bez czekania" (`if (!destroyed.has(targetId)) throw error;`): czerwone przypadki 1 i 3, cztery zielone.
- Mutacja „pomiń każde `cdp closed`": czerwony przypadek 4 (`keeps the error of a channel that closes while its window lives`), pięć zielonych.
- Decyzja (2026-12-28 (auto)): wszystkie komendy biegły w jednym skrypcie pod jednym przejęciem mutexa `Local\MediaStation.Gate`. Stary harness i mutacje były tymczasową zmianą `harness.ts`, którą skrypt cofnął; drzewo po biegu było czyste.
- Czekanie na mutex: od 2026-12-27 21:59 do 2026-12-28 00:45 (bramki innych ticketów). Pierwszy start skryptu skończył się po 90 min błędem `gate mutex busy`; drugi start przeszedł.

### Dev #2 (ALDER, `B760 Pro RS/D4`, 2026-12-28)

- Zmieniony plik kodu: `tools/probe-tiles.ps1`. Commity: `faddb00b`, `8c4f9bbe` (poprawki z przeglądu). Liczba przypadków self-testu: z 69 na 76. Żaden inny plik jej nie przypina.
- **Przyczyna czerwieni bramki (reprodukcja w Windows PowerShell 5.1.26100.10248):** `Start-ProbeStandIn` brał za dziecko atrapy każdy proces z `ParentProcessId` równym pid nowego `wscript`. Windows używa pid ponownie. Żywy proces, którego dawny, już martwy rodzic miał ten pid, trafiał więc na listę. `Stop-ProbeTree` słusznie go nie zatrzymywał, bo jest starszy od korzenia, i przypadek widział `left 1`. Poprawka: lista ma tylko dzieci z czasem startu nie wcześniejszym niż start rodzica.
- Dowód: pętla tylko przypadku Ctrl+C na kodzie z `0ae6aef1` (skrypt `%TEMP%\mediastation-briefs\backlog-66-dev2-repro.ps1`, atrapy `wscript.exe`, 4 procesy po 300 s pod mutexem bramki). 1738 iteracji, 5 czerwonych, w żadnej błędu w runspace. Obcy procesy, które zostały: `msedge.exe` z poprzedniego dnia (3 razy), `chrome.exe` (raz), węzły MSBuild `dotnet.exe` (raz, `left 4`). Logi: `backlog-66-dev2-repro-1.log` do `-4.log`.
- **Nie udowodniono:** że o 03:19 w bramce zostaje taki sam obcy proces. Log bramki nie mówi, który proces zostaje. Objaw się zgadza: `ran True, ended False, left 1`, bez błędów.
- **Podejrzenie z send-backu nie ma potwierdzenia:** dziennik `Microsoft-Windows-WMI-Activity/Operational` od 03:00 do 03:30 nie ma nieudanego zapytania `Win32_Process`. Ponowne użycie pid w `Get-ProbeAlive` i przerwanie `finally` przez zatrzymanie runspace nie wystąpiły w 1738 iteracjach.
- **Druga wada, pokazana tylko podłożonym błędem:** `Stop-ProbeTree` czytał listę raz z `-ErrorAction SilentlyContinue`. Nieudany albo niepełny odczyt zostawiał dziecko bez słowa. Poprawka: kolejne odczyty i linia `PROBLEM`. W prawdziwym biegu tego nie zaobserwowano.
- Decyzja (2026-12-28 (auto)): odczyt bez procesu, który czyta (`$PID`), jest niepełny. Pełny odczyt bez dziecka liczy się dopiero po śmierci korzenia. Limit `TreeLimitMs` (5 s) nie liczy się dla dwóch pierwszych odczytów.

## Plan Change Log

### 2026-12-28 — Send-back 1: czerwona bramka scalenia (etap dev #2)
- Wyzwalacz: `probe-tiles [5.1]`, `cleanup-after-a-stop-writes-no-report`, `left 1` na `0ae6aef1`. Źródło: `backlog-66-sendback-1.md` i `backlog-66-dev-2.md` w `%TEMP%\mediastation-briefs\`.
- Zmiana (2026-12-28, Backlog Lead): zakres obejmuje `tools/probe-tiles.ps1`. Linia „Bez zmian w `tools/`" z `<intent-contract>` nie dotyczy tego jednego pliku. Kontraktu nie zmieniam. Doszły zadania i kryteria BUG-06, BUG-07 i BUG-08.
- Decyzja (2026-12-28 (auto)): plan miał status `built`, a brief każe dodać pracę. Dlatego etap idzie przez implementację i przegląd tylko tej pracy (baza `0ae6aef1`), nie przez nowy przegląd całego ticketu. `baseline_revision` zostaje bez zmian.
- KEEP: zmiany etapu dev #1 (test adopcji, harness L3) zostają bez zmian.

## Review Triage Log

### 2026-12-28 — Review pass
- verdicts: 20 findings — high 0, medium 0, low 15, false 5, maybe-false 0
- findings:
  - `[low]` `[reject]` BH-1: błąd żywego okna trafia do `run.errors` do 5 s później -- komentarz przy `track` już wymaga `settle()`, a jedyny wołający `attachOpened` (`website.edge.test.ts`) woła `settle()` przed odczytem.
  - `[low]` `[patch]` BH-2: „pod limitem `settle`" nie jest pewne przy małym `loadTimeoutMs` -- komentarz przy `GONE_AFTER_CLOSE_MS` mówi teraz o domyślnym limicie (15 s). Kod bez zmian: test z mniejszym limitem i tak jest czerwony.
  - `[low]` `[reject]` BH-3: wpis nie mówi, dlaczego został -- `<intent-contract>` wymaga tekstu wpisu bez zmian, a poprawka dodaje kod.
  - `[low]` `[reject]` BH-4: żaden test nie trzyma błędu `addBinding` żywego okna -- oba wywołania idą przez jeden `trackOpened`, a przypadek 4 go sprawdza; poprawka to nowy przypadek.
  - `[low]` `[reject]` BH-5: brak kolejności „okno znika, potem limit albo błąd Edge" -- kod przepuszcza każdy tekst inny niż `cdp closed` przed czekaniem; poprawka to nowy przypadek.
  - `[low]` `[reject]` BH-6: brak testu zamknięcia głównego kanału w czasie czekania -- każde odrzucenie `waitTargetClosed` idzie tym samym `catch`; poprawka to nowy przypadek.
  - `[low]` `[reject]` BH-7: przypadek żywego okna trwa 5 s -- poprawka dodaje parametr startu.
  - `[low]` `[patch]` BH-8: namiastka ma dwie drogi do tego samego (`refuse` i `errorOn`) -- usunięte `refuse`; wiersz `STOPS` używa `errorOn: 'Fetch.fulfillRequest'`.
  - `[false]` `[reject]` BH-9: `IsInRole` mierzy co innego niż `TokenElevation` -- ticket każe użyć wzoru `ProcessElevationTests`; ten test porównuje obie wartości i był zielony na runnerze z prawami administratora (bieg 52159626217: jeden czerwony test, adopcji).
  - `[low]` `[reject]` BH-10: pomiar praw jest skopiowany -- dwie linie według wzoru z ticketu; wspólny helper to więcej niż prosta poprawka.
  - `[false]` `[reject]` BH-11: komentarz przy regule nie mówi o niezmierzonym błędzie Edge -- taki błąd zostaje wpisem (BUG-03), a ryzyko jest zapisane w Design Notes.
  - `[low]` `[patch]` EC-1: `loadTimeoutMs` do 5000 ms i zamknięty kanał żywego okna: `settle` kończy się przed wpisem -- ta sama poprawka komentarza co BH-2; test i tak jest czerwony.
  - `[low]` `[reject]` EC-2: okno żyje przy zamknięciu kanału, a znika w ciągu 5 s: błąd kanału jest pominięty -- wymaga zbiegu dwóch zdarzeń; sprawdzenie listy `/json/list` dodaje kod i może widzieć zamykane okno jako żywe (czerwony BUG-02).
  - `[false]` `[reject]` IA-1: CI jest zielone dopiero po pushu -- ticket zapisuje to jako sprawdzenie po scaleniu.
  - `[false]` `[reject]` IA-2: `Elevated = True` nie ma dowodu na ALDER -- ticket zapisuje to jako sprawdzenie po scaleniu.
  - `[false]` `[reject]` IA-3: obie kolejności wymusza tylko namiastka -- prawdziwy Edge biegnie w przypadku okna w `website.edge.test.ts` (zielony), a BUG-04 wymaga wymuszonej kolejności.
  - `[low]` `[reject]` IA-4: AC2 nie ma limitu czasu, a harness czeka 5 s -- limit jest konieczny (BUG-03); opóźnienie zdarzenia o 5 s wymaga zatrzymanego runnera.
  - `[low]` `[patch]` IA-5: wpis przychodzi później, a przy `loadTimeoutMs` pod 5 s `settle` rzuca pierwszy -- ta sama poprawka komentarza co BH-2.
  - `[low]` `[reject]` IA-6: przypadki BUG-03 używają tylko żądania -- jak BH-4.
  - `[low]` `[reject]` IA-7: limit i błąd Edge tylko w jednej kolejności -- jak BH-5.

### 2026-12-28 — Review pass (dev #2, diff `tools/probe-tiles.ps1` od `0ae6aef1`)
- verdicts: 31 findings — high 0, medium 13, low 17, false 1, maybe-false 0
- findings:
  - `[medium]` `[patch]` BH-1: odczyt bez dziecka, zrobiony przed śmiercią korzenia, kończył pętlę -- koniec wymaga teraz `$ended` przed odczytem.
  - `[medium]` `[patch]` BH-2: przypadek `read-lacks-child` był czerwony na pierwszej wersji -- potwierdzone biegiem (`reads 1`, `left 1`); ta sama poprawka co BH-1.
  - `[low]` `[patch]` BH-3: sukces nie sprawdzał śmierci korzenia -- ta sama poprawka; linia `it did not end`.
  - `[low]` `[reject]` BH-4: linia `PROBLEM` nie zmienia `STEP cleanup` -- dzieci Edge łapie pętla po profilu; poprawka dodaje wynik i gałąź.
  - `[low]` `[reject]` BH-5: ciche wyjście, gdy korzeń już nie żyje -- zachowanie sprzed zmiany („A process that ended is left alone”), nie zależy od odczytu listy.
  - `[low]` `[reject]` BH-6: ponowne użycie pid martwego pośrednika gubi wnuka -- wymaga użycia tego samego pid w ciągu jednej pętli.
  - `[medium]` `[patch]` BH-7: `WaitForExit` mógł zużyć cały limit bez drugiego odczytu -- limit liczy się od trzeciego odczytu; zawieszone zapytanie WMI bez zmian (żaden odczyt skryptu nie ma limitu).
  - `[low]` `[reject]` BH-8: linia `PROBLEM` nie niesie wyjątku -- tekst mówi teraz „cannot be read whole”; typ wyjątku to nowy stan i kod.
  - `[low]` `[patch]` BH-9: przypadki nie sprawdzały, że podłożony odczyt zadziałał -- warunek `ListReads -ge 2`.
  - `[low]` `[patch]` BH-10: komentarz „children first” był nieprawdziwy -- usunięty.
  - `[medium]` `[defer]` BH-11: `probe-moonlight.ps1` i `run-gates.ps1` mają tę samą wadę -- DW-NEW-backlog-66-1; brief zabrania zmieniać te pliki.
  - `[medium]` `[patch]` EC-1: jak BH-1.
  - `[low]` `[patch]` EC-2: korzeń, który nie kończy się, dawał ciche wyjście -- jak BH-3.
  - `[medium]` `[patch]` EC-3: limit mógł paść po zatrzymaniu bez nowego odczytu -- sprawdzenie limitu jest po odczycie i przed zatrzymaniem.
  - `[medium]` `[patch]` EC-4: pierwszy przebieg mógł zużyć limit -- jak BH-7.
  - `[low]` `[reject]` EC-5: zawieszone zapytanie WMI blokuje sprzątanie -- jak każdy odczyt CIM skryptu, także przed zmianą.
  - `[low]` `[reject]` EC-6: pośrednik znika przed następnym odczytem i gubi wnuka -- wymaga nieudanego pierwszego odczytu i trzech poziomów naraz.
  - `[low]` `[reject]` EC-7: jak BH-4.
  - `[low]` `[reject]` EC-8: `StopId` w pętli po profilu może przekroczyć `GoneLimitMs` -- tylko gdy odczyt listy nie działa; poprawka dodaje gałąź.
  - `[medium]` `[patch]` EC-9: kryterium BUG-06 niespełnione -- jak BH-1.
  - `[low]` `[patch]` EC-10: jak BH-3.
  - `[medium]` `[patch]` VG-1: żaden przypadek nie miał wnuka po zniknięciu rodzica -- przypadek `stop-finds-a-grandchild-whose-parent-is-gone`.
  - `[medium]` `[patch]` VG-2: żaden przypadek nie miał części listy -- przypadek `stop-does-not-trust-a-part-of-the-list`.
  - `[low]` `[patch]` VG-3: tekst „który proces został” nie był sprawdzany -- sprawdza go gałąź `no-read` i `part-of-list`.
  - `[medium]` `[patch]` VG-4: jak BH-1.
  - `[medium]` `[patch]` VG-5: jak EC-3.
  - `[medium]` `[patch]` IA-1: jak BH-1.
  - `[low]` `[patch]` IA-2: przypadki pokazywały mechanizm, nie przyczynę, przez zatrzymanie runspace -- reprodukcja przypadku Ctrl+C (Implementation Notes).
  - `[low]` `[reject]` IA-3: inne podejrzenia nie są poprawione -- nie wystąpiły w 1738 iteracjach; opis przypadku nazywa teraz proces, który został.
  - `[low]` `[patch]` IA-4: linia `PROBLEM` nie trafiała do opisu przypadku Ctrl+C -- opis ją pokazuje; wpływ na `STEP` jak BH-4.
  - `[false]` `[reject]` IA-5: przypadek o starszym procesie testuje atrapę, nie zatrzymanie -- atrapa jest tu przyczyną czerwieni, więc to właściwa powierzchnia.

## Design Notes

**Reguła (2026-12-27 (auto)).** Tylko dokładny tekst `cdp closed` może oznaczać zamknięte okno. Dowodem jest `Target.targetDestroyed` tego okna na głównym kanale. Harness czeka na dowód najwyżej 5 s (`GONE_AFTER_CLOSE_MS = 5_000`): to mniej niż limit `settle()` (15 s), a opóźnienie płaci tylko prawdziwy błąd. Wartości nie zmierzono; ma zapas na obciążony runner.

```ts
// A call on the channel of the window: `cdp closed` is no error when the window itself went away (either event may come first).
const trackOpened = (call: Promise<unknown>, what: string): void =>
  track(
    call.catch(async (error: unknown) => {
      if (message(error) !== 'cdp closed') throw error;
      await waitTargetClosed(targetId, GONE_AFTER_CLOSE_MS).catch(() => {
        throw error;
      });
    }),
    what,
  );
```

**Namiastka (2026-12-27 (auto)).** Nowe przypadki używają `withStandIn`, nie prawdziwego Edge: tylko ona wymusza obie kolejności. Drogę z prawdziwym Edge sprawdza istniejący przypadek okna w `website.edge.test.ts`. Namiastka potrzebuje:
- drugiego gniazda, rozpoznanego po adresie; `socket` zostaje gniazdem głównym;
- wejścia okna na listę `/json/list` i zdarzenia `Target.targetCreated` dopiero po starcie. Okno obecne przy starcie jest w `knownPages` i `attachOpened` go nie znajdzie;
- wysłania zdarzenia na wybrany kanał i zamknięcia samego kanału okna;
- komendy, na którą odpowiada błędem (dziś `refuse` działa tylko dla `Fetch.fulfillRequest`).

Bez `openWebsite` harness odrzuca każde żądanie okna, więc wstrzymana komenda to `Fetch.failRequest` (`silent`). Uruchom z `keepOpenedPages: true`. Dla `cdp closed` podaj też `loadTimeoutMs: 15_000`, bo domyślne 500 ms namiastki kończy `settle()` przed limitem 5 s.

**Przypadki** w nowym `describe('L3 harness: a window that went away (backlog-66)')`:
1. Żądanie, kanał zamyka się pierwszy. Między `close` i `Target.targetDestroyed` oddaj pętlę zdarzeń (`setImmediate`), aby harness obsłużył zamknięcie.
2. Żądanie, okno znika pierwsze. Poczekaj na `waitTargetClosed` tego okna, potem zamknij kanał.
3. `Runtime.addBinding` po nawigacji okna, kanał zamyka się pierwszy. Test najpierw sam wysyła `Runtime.addBinding` i dostaje odpowiedź; dopiero potem namiastka milczy.
4. Kanał zamyka się, okno żyje, znika okno o innym `targetId`: jeden wpis.
5. Limit wywołania, potem okno znika: wpis zostaje. Czekaj na wpis przez `vi.waitFor`.
6. Błąd Edge, potem okno znika: wpis zostaje.

Oczekiwany komunikat na starym harnessie (1–3): `AssertionError: expected [ Array(1) ] to deeply equal []`, z wpisem `...: cdp closed`.

**Dwie mutacje** nowego `harness.ts`, każda uruchomiona raz tylko na nowym `describe`, potem cofnięta:
- bez czekania (sprawdzenie `destroyed.has(targetId)` od razu): przypadki 1 i 3 są czerwone;
- pominięcie każdego `cdp closed`: przypadek 4 jest czerwony.

**Ryzyko.** Nie zmierzono, czy prawdziwy Edge może odpowiedzieć błędem na żądanie okna w trakcie zamykania. Log CI pokazuje tylko `cdp closed`. Taki błąd zostaje wpisem (BUG-03). Gdy pojawi się w `npm run test:edge`, nie poszerzaj reguły: zatrzymaj pracę jako `blocked` i podaj tekst błędu.

## Verification

Zapisz maszynę (`ALDER` albo inna) komendą z `AGENTS.md`. Nie zaczynaj testów, gdy biegnie prawdziwa bramka (mutex `Local\MediaStation.Gate`). Wynik każdego pełnego biegu zapisz do `%TEMP%\mediastation-briefs\backlog-66-dev-test-<k>.log`. Pełne biegi wykonaj raz, po ostatniej zmianie kodu.

**Commands:**
- w `web/`: `npm run contracts`, potem `npm run build:page` i `npm run build:shell` -- expected: kod 0
- w `web/`: `npx vitest run --config vitest.edge.config.ts page/edge/harness.edge.test.ts -t "backlog-66"` na starym `harness.ts` -- expected: przypadki 1–3 czerwone na asercji, 4–6 zielone
- ta sama komenda na nowym `harness.ts` -- expected: 6 zielonych
- w `web/`: `npm run typecheck` -- expected: kod 0
- w `web/`: `npm test` -- expected: kod 0
- w `web/`: `npm run test:edge` -- expected: kod 0, w tym przypadek `a window that the page opened ...`
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- expected: kod 0, w tym `A_new_host_adopts_the_running_program_by_its_path_and_arguments`
- `tools/run-gates.ps1` -- zapisz: `gate not run: lead queues it`

**Wyniki (ALDER, 2026-12-28, commit `47af58f7`, po poprawkach z przeglądu):** logi są w `%TEMP%\mediastation-briefs\`. Pierwszy bieg na `bc795abb` dał te same liczby (status w `backlog-66-dev-verify-run1.log`, pełne logi `backlog-66-dev-test-1.log` do `-3.log`, czerwonych testów brak).

| Komenda | Kod | Wynik | Log |
|---|---|---|---|
| `npm run contracts` (w `web/`) | 0 | -- | `backlog-66-dev-contracts.log` |
| `npm run build:page` (w `web/`) | 0 | -- | `backlog-66-dev-build-page.log` |
| `npm run build:shell` (w `web/`) | 0 | -- | `backlog-66-dev-build-shell.log` |
| `npx vitest run --config vitest.edge.config.ts page/edge/harness.edge.test.ts -t backlog-66`, stary `harness.ts` | 1 | 3 czerwone, 3 zielone (oczekiwane) | `backlog-66-dev-red.log` |
| ta sama komenda, nowy `harness.ts` | 0 | 6 zielonych | `backlog-66-dev-green.log` |
| ta sama komenda, mutacja „bez czekania" | 1 | 2 czerwone (oczekiwane) | `backlog-66-dev-mutation-1.log` |
| ta sama komenda, mutacja „pomiń każde `cdp closed`" | 1 | 1 czerwony (oczekiwane) | `backlog-66-dev-mutation-2.log` |
| `npm run typecheck` (w `web/`) | 0 | -- | `backlog-66-dev-typecheck.log` |
| `npm test` (w `web/`) | 0 | 2870 z 2870, czerwonych brak | `backlog-66-dev-test-4.log` |
| `npm run test:edge` (w `web/`) | 0 | 184 z 184, w tym `a window that the page opened ...`, czerwonych brak | `backlog-66-dev-test-5.log` |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` | 0 | 8163 z 8163, 0 pominiętych, czerwonych brak | `backlog-66-dev-test-6.log` |

`tools/run-gates.ps1`: gate not run: lead queues it.

**Checked after the merge (nie blokuje):**
- BUG-01 z wartością `True`: potwierdza ją zielony bieg CI po pushu użytkownika, bo ALDER uruchamia testy bez praw administratora. Czerwony test na starym kodzie dowodzi tylko log biegu 52159626217.

**Live (not-applicable: live checks off):**
- Ticket nie ma punktów żywych: zmienia tylko testy, harness testów i self-test sondy.

**Dev #2 (ALDER, 2026-12-28).** Każdy bieg self-testu trzyma mutex `Local\MediaStation.Gate`. Logi są w `%TEMP%\mediastation-briefs\`.

| Komenda | Commit | Kod | Wynik | Log |
|---|---|---|---|---|
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/probe-tiles.ps1 -SelfTest` | `8c4f9bbe` | 0 | `SELFTEST PASS (76 cases)` | `backlog-66-dev2-selftest-5.1.log` |
| `pwsh -NoProfile -ExecutionPolicy Bypass -File tools/probe-tiles.ps1 -SelfTest` | `8c4f9bbe` | 0 | `SELFTEST PASS (76 cases)` | `backlog-66-dev2-selftest-7.log` |
| ta sama komenda 5.1 na kopii z `Stop-ProbeTree` i odczytem atrapy z `0ae6aef1` | `8c4f9bbe` + stare części | 1 | `SELFTEST FAIL (7 of 76 cases)`: 7 nowych czerwonych (oczekiwane), 69 starych zielonych | `backlog-66-dev2-selftest-red-5.1.log` |
| pętla przypadku Ctrl+C, stary kod (5.1, 4 procesy po 300 s) | `0ae6aef1` | 0 | 1738 iteracji, 5 z procesem, który został | `backlog-66-dev2-repro-1.log` do `-4.log` |
| ta sama pętla, nowy kod (4 procesy po 150 s) | `8c4f9bbe` | 0 | 760 iteracji, 0 z procesem, który został | `backlog-66-dev2-new-repro-1.out.txt` do `-4.out.txt` |

Czerwony `stand-in-takes-no-process-older-than-its-parent` na starym kodzie: `started 3, left 1`. To ten sam objaw, co w bramce. Testy .NET i web nie biegły ponownie: etap zmienia tylko `tools/probe-tiles.ps1` (brief). `tools/run-gates.ps1`: gate not run: lead queues it.

## Auto Run Result

Status: built

**Zmiana etapu dev #2** (ALDER, `B760 Pro RS/D4`, 2026-12-28), po czerwonej bramce scalenia:
- Przyczyna `left 1` w `cleanup-after-a-stop-writes-no-report`: atrapa liczyła jako swoje dziecko obcy, starszy proces z ponownie użytym pid rodzica. Udowodniona reprodukcją w Windows PowerShell 5.1. Nie udowodniono, że o 03:19 zostaje taki sam proces.
- `Start-ProbeStandIn` liczy tylko dzieci, które wystartowały po rodzicu.
- `Stop-ProbeTree` czyta listę ponownie po zatrzymaniu i pisze `PROBLEM`, gdy nie ma dowodu, że dziecko nie żyje (wada pokazana tylko podłożonym błędem).
- Opis czerwonego przypadku z atrapą podaje rolę, nazwę i pid procesu, który został.

**Pliki:** `tools/probe-tiles.ps1` (poprawka, 7 nowych przypadków); `deferred-work.md` (DW-NEW-backlog-66-1); plan.

**Przegląd** (thorough: blind-hunter, edge-case-hunter, verification-gap, intent-alignment): 31 znalezisk, high 0, medium 13, low 17, false 1.
- Poprawione (grupy): koniec pętli zależał od odczytu sprzed śmierci korzenia albo sprzed zatrzymania (`medium`); brak przypadku z wnukiem (`medium`); brak przypadku z częścią listy (`medium`); pięć grup `low` (warunek na użycie podłożonego odczytu, komentarz, sprawdzenie tekstu o procesie, linia `PROBLEM` w opisie przypadku Ctrl+C, dowód przez reprodukcję).
- Odłożone: BH-11, DW-NEW-backlog-66-1.
- Odrzucone: powody są w `## Review Triage Log` (BH-4, BH-5, BH-6, BH-8, EC-5 do EC-8, IA-3, IA-5).
- Przegląd uzupełniający: tak (`followup_review_recommended: true`). Poprawki: high 0, medium 3, low 5.

**Ryzyka niesprawdzone:**
- Żaden przypadek nie uruchamia gałęzi `it did not end` linii `PROBLEM` (korzeń, którego `Stop-Process` nie kończy).
- Przyczyna czerwieni z 03:19 jest wnioskiem z reprodukcji: log bramki nie podaje procesu.
- Pętla na nowym kodzie (760 iteracji) jest krótsza niż na starym. Dowodem poprawki jest przypadek z podłożonym starszym procesem.

## Earlier dev attempt 1

**Zmiana** (ALDER, `B760 Pro RS/D4`, 2026-12-28):
- Test adopcji mierzy prawa własnego procesu przez `WindowsPrincipal` i podaje wynik w obu porównaniach.
- Harness L3 pomija `cdp closed` na kanale okna tylko wtedy, gdy główny kanał potwierdzi `Target.targetDestroyed` tego okna, w obu kolejnościach. Każdy inny błąd kanału zostaje w `run.errors`.

**Pliki:**
- `tests/MediaStation.App.Tests/NativeAdoptionProcessTests.cs` -- oczekiwane `Elevated` to prawa procesu testu.
- `web/page/edge/harness.ts` -- `trackOpened` i limit `GONE_AFTER_CLOSE_MS` dla obu wywołań kanału okna.
- `web/page/edge/harness.edge.test.ts` -- namiastka z jednym oknem i sześć przypadków `backlog-66`; `refuse` zastąpione przez `errorOn`.

**Przegląd** (thorough: blind-hunter, edge-case-hunter, verification-gap, intent-alignment): 20 znalezisk, high 0, medium 0, low 15, false 5.
- Poprawione (dwie przyczyny, obie `low`): komentarz o limicie czekania (BH-2, EC-1, IA-5); jeden przełącznik błędu w namiastce (BH-8).
- Odłożone: nic.
- Odrzucone: BH-1 (wołający woła `settle()`); BH-3 (tekst wpisu jest bez zmian z woli planu); BH-4 i IA-6 (jeden `trackOpened` dla obu wywołań); BH-5 i IA-7 (inny tekst niż `cdp closed` przechodzi przed czekaniem); BH-6 (jeden `catch` dla każdego odrzucenia); BH-7 (poprawka dodaje parametr); BH-9 (wzór z ticketu, zielony na runnerze z prawami administratora); BH-10 (dwie linie według wzoru); BH-11 (błąd Edge zostaje wpisem z woli BUG-03); EC-2 (zbieg dwóch zdarzeń, poprawka psuje kolejność BUG-02); IA-1 i IA-2 (sprawdzenie po scaleniu); IA-3 (prawdziwy Edge biegnie w `website.edge.test.ts`); IA-4 (limit jest konieczny).
- Przegląd uzupełniający po etapie dev #1: nie był potrzebny. Poprawki: high 0, medium 0, low 2.

**Weryfikacja:** tabela w `## Verification`, commit `47af58f7`: `npm run typecheck` kod 0, `npm test` 2870 z 2870, `npm run test:edge` 184 z 184, `dotnet test` 8163 z 8163; nowe przypadki czerwone na starym harnessie (1-3) i zielone na nowym; obie mutacje wykryte. `tools/run-gates.ps1`: gate not run: lead queues it. Punkty żywe: brak (`live checks off`).

**Ryzyka:**
- `Elevated = True` potwierdzi dopiero bieg CI po pushu użytkownika.
- Nie zmierzono, czy prawdziwy Edge może odpowiedzieć błędem zamiast `cdp closed`, gdy okno się zamyka. Taki błąd zostaje wpisem. `npm run test:edge` go nie pokazał.
- Limit 5 s nie jest zmierzony.

**Etap planu** (2026-12-27, baza `87577744e3faf5cef1571af6e6de54d47896f33c`): `npm run contracts` i `npm run build:page` biegły o 21:43 w czasie bramki 2.13, wbrew briefowi.

## Independent review

Etap przeglądu, 2026-12-28, ALDER (`B760 Pro RS/D4`). Skill `bmad-review`, diff `master...263e2869`, baza `87577744`. Soczewki: `adversarial` (A), `edge-case-hunter` (E), `verification-gap` (V). Soczewki redakcyjne nie biegły, bo treść to kod. Poprawki są w `tools/probe-tiles.ps1` i w tekście DW-NEW-backlog-66-1.

**Wynik:** 29 znalezisk: 14 `patch`, 0 `defer`, 15 `reject`.

**Poprawione:**
- `[medium]` A2: dziecko, które pokazał dopiero odczyt po limicie, nie dostawało zatrzymania. Zatrzymanie jest teraz przed sprawdzeniem limitu. Skutek: linia `PROBLEM` może nazwać dziecko, które właśnie się skończyło, bo po nim nie ma już odczytu.
- `[medium]` A4, E1, E11: `STEP cleanup` mógł być `PASS` obok linii `PROBLEM`. Pętla po profilu nie widzi dzieci helpera i aplikacji ze Sklepu, więc powód odrzucenia BH-4 był błędny. Flaga `$script:TreeLeft` daje teraz `FAIL` tego kroku.
- `[low]` A5, E6, V1: nowy przypadek uruchamia gałąź `it did not end`. Ryzyko z `## Auto Run Result` jest zamknięte.
- `[low]` A6, E5: `it did not end` zastępowało listę dzieci. Linia podaje teraz wszystkie powody.
- `[low]` A9: przypadek Ctrl+C wymaga braku linii `PROBLEM`. Dwa inne przypadki sprzątania łapią ją przez `STEP cleanup`.
- `[low]` V2: nowy przypadek z limitem 0 dla dwóch pierwszych odczytów.
- `[low]` V3: nowy przypadek z pid dziecka, który ma potem obcy proces.
- `[low]` A13, E13: DW-NEW-backlog-66-1 nazywał przyczynę czerwonej bramki udowodnioną. Tekst mówi teraz, że to wniosek z reprodukcji.

**Odrzucone:**
- A1 (pełny odczyt po śmierci korzenia bez żywego dziecka): nie ma dowodu, że taki odczyt istnieje; drugi czysty odczyt wydłuża każde zatrzymanie.
- A3, E2, E12 (nieudany pierwszy odczyt, pośrednik kończy się sam, wnuk żyje): wymaga trzech zdarzeń naraz. Granica zostaje: brak linii `PROBLEM` nie jest dowodem dla takiego wnuka.
- A7 (nieudany ostatni odczyt nie podaje znanych pid): te procesy dostały już zatrzymanie, a linia `PROBLEM` jest.
- A8, E3, E4 (ponownie użyty pid martwego pośrednika): wymaga użycia tego samego pid w ciągu jednej pętli.
- E7 (zawieszone zapytanie WMI): żaden odczyt skryptu nie ma limitu, także przed zmianą.
- E8 (pętla po profilu przekracza `GoneLimitMs`): tylko gdy odczyt listy nie działa; skutkiem jest dłuższe sprzątanie.
- A10, E10 (odczyt `errors` bez `settle()`): przypadek z oknem w `website.edge.test.ts` woła `settle()` przed odczytem.
- A11 (limit `settle` poniżej 5 s): test i tak jest czerwony, a komentarz podaje tę granicę.
- A12 (zamknięcie obu kanałów): każde odrzucenie `waitTargetClosed` idzie tym samym `catch`, który sprawdza przypadek żywego okna.
- E9 (kanał żywego okna pada, a okno znika w ciągu 5 s): zbieg dwóch zdarzeń; krótszy odstęp psuje BUG-02 na obciążonym runnerze.

**Weryfikacja (po poprawkach, logi w `%TEMP%\mediastation-briefs\`):**

| Komenda | Kod | Wynik | Log |
|---|---|---|---|
| `powershell ... -File tools/probe-tiles.ps1 -SelfTest` (mutex) | 0 | `SELFTEST PASS (81 cases)` | `backlog-66-review-selftest-5.1.log` |
| `pwsh ... -File tools/probe-tiles.ps1 -SelfTest` (mutex) | 0 | `SELFTEST PASS (81 cases)` | `backlog-66-review-selftest-7.log` |
| self-test 5.1 na kopii ze `Stop-ProbeTree` z `263e2869` (mutex) | 1 | 2 z 81 czerwone (oczekiwane): `cleanup-fails-when-a-child-can-still-run`, `stop-ends-a-child-that-only-the-last-read-shows` | `backlog-66-review-selftest-red-5.1.log` |
| `powershell ... -File tools/run-gates.ps1 -SelfTest` | 0 | `SELFTEST PASS (55 cases)` | `backlog-66-review-gates-5.1.log` |
| `pwsh ... -File tools/run-gates.ps1 -SelfTest` | 0 | `SELFTEST PASS (55 cases)` | `backlog-66-review-gates-7.log` |

Trzy pozostałe nowe przypadki są zielone także na kodzie z `263e2869`: opisują zachowanie, które już było. Testy .NET i web nie biegły: ten etap nie zmienia ich kodu. `tools/run-gates.ps1 -Ref`: gate not run: lead queues it. Punkty żywe: `not-applicable` (`live checks off`).

**Nadal nieudowodnione:** proces, który został w bramce o 03:19 (log go nie podaje), oraz `Elevated = True` przed zielonym biegiem CI.
