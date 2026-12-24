---
title: 'Czerwony test L3 nazywa etap nawigacji i przyczynę zamknięcia CDP'
type: feature
ticket: '57'
created: '2026-12-24'
status: built
baseline_revision: '4afd3494188aa0cb842f990e83f79711cefe50a2'
route: full
route_source: pinned
risk: low
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Traces:** REQ-01, REQ-02, REQ-03, REQ-04, REQ-05

**Problem:** Dwie rzadkie czerwienie L3 (`cdp timeout: Page.navigate`, DW-492; `cdp closed`, DW-566) nie mówią, na którym etapie stanęła nawigacja ani czy proces Edge żył. Bez tego nie da się wybrać poprawki.

**Approach:** Harness L3 dodaje do swoich błędów fakty: etap nawigacji, czas od startu, kod zamknięcia gniazda, stan procesu, pid i wersję Edge. Klient `tools/cdp.mjs` tylko udostępnia kod zamknięcia; jego komunikaty zostają bez zmian.

## Boundaries & Constraints

**Always:**
- Maszyna: plan powstał na ALDER (`ALDER`, płyta `B760 Pro RS/D4`). Dev identyfikuje maszynę ponownie i zapisuje ją w planie.
- Komunikaty `cdp closed` i `cdp timeout: <metoda>` w `tools/cdp.mjs` zostają bez zmian, znak w znak: czytają je sondy.
- Błąd z faktami zaczyna się od starego tekstu. Dodany tekst nie ma adresu, tytułu ani treści strony.
- `send` dalej rzuca synchronicznie, gdy tryb odrzuca polecenie (AD-19).
- Linia `EDGE version=<x>` zostaje sama w swojej linii: bramka szuka jej wyrażeniem `(?m)^EDGE version=(\S+)[ \t\r]*$`.
- Zmiana API `cdp.mjs` zmienia `cdp.d.mts` w tym samym commicie (AD-19).

**Never:**
- Bez ponawiania testu, nawigacji lub polecenia. Bez zmiany `DEFAULTS` w `harness.ts`, `testTimeout`, `hookTimeout`, `ANSWER_LIMIT_MS` i limitów w `cdp.mjs`.
- Bez naprawy samej przyczyny, bez zmian workflow CI, bez wyboru wersji Edge.
- Nie dotykaj: `tools/MediaStation.Checks.psm1`, `tools/check-*.ps1`, `tools/run-gates.ps1`, `TestWait*.cs`, `BrowserHostTests.DocumentReload.cs`, `drift-probe-assess.test.mjs`, `RunGatesScriptTests.cs` (inne buildy). Gdy zmiana jest konieczna: `blocked`.
- Bez nowego AD i bez zmian w architekturze, AGENTS.md, `fp-*` i `_bmad/custom`.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| REQ-01 | Stop przed `Fetch.requestPaused` dokumentu | Zastępnik Edge nie wysyła zdarzenia ani odpowiedzi na `Page.navigate` | `openFixture` odrzuca po `loadTimeoutMs` | `cdp timeout: Page.navigate`, etap `no Fetch.requestPaused of the document`, ms od startu nawigacji |
| REQ-01 | Stop przed odpowiedzią na `Fetch.fulfillRequest` | Zdarzenie przyszło, brak odpowiedzi na `Fetch.fulfillRequest` | jak wyżej | etap `no answer to Fetch.fulfillRequest` |
| REQ-01 | Stop przed commitem | `Fetch.fulfillRequest` ma odpowiedź, brak `Page.frameNavigated` | jak wyżej | etap `no commit (Page.frameNavigated)` |
| REQ-01 | Commit przyszedł, brak odpowiedzi | `Page.frameNavigated` głównej ramki przyszło, brak odpowiedzi na `Page.navigate` | jak wyżej | etap `committed, no answer to Page.navigate` |
| REQ-01 | `Fetch.fulfillRequest` kończy się błędem | Odpowiedź z `error` | jak wyżej | etap `the answer to Fetch.fulfillRequest was an error` |
| REQ-02 | Koniec procesu | Gniazdo zamknięte kodem 1006, `exit` z kodem 7 po 100 ms | Oczekujące wywołanie odrzucone po `exit` | zaczyna się od `cdp closed`; ma `socket code 1006` i `exited with code 7` |
| REQ-02 | Żywy proces | Gniazdo zamknięte, brak `exit` | Odrzucone najpóźniej po `EXIT_AFTER_CLOSE_MS` | zaczyna się od `cdp closed`; ma kod gniazda i `alive` |
| REQ-02 | Wywołanie po zamknięciu | `send` na zamkniętym gnieździe | Odrzucone | ten sam tekst z faktami |
| REQ-02 | Klient bez harnessu (sondy) | Gniazdo zamknięte | `cdp.closeCode` ma kod; przed zamknięciem `null` | komunikat dokładnie `cdp closed` |
| REQ-03 | Błąd przed `Browser.getVersion` | Start Edge pada | Błąd ma pid | `version unknown`; gdy spawn nie dał pid: `pid unknown` |
| REQ-03 | Czerwona asercja testu | Test pada na `expect` | Log tego testu ma linie `EDGE version=<x>` i `EDGE pid=<n>` | No error expected |

</intent-contract>

## Code Map

- `tools/cdp.mjs:196-203` -- nasłuch `close` w konstruktorze `Cdp`; tu zapisz kod. `:300` i `:312` -- teksty `cdp closed` i `cdp timeout`, bez zmian. `Cdp.open` (`:142`) używa globalnego `WebSocket`, a harness globalnego `fetch`: test może podstawić oba przez `vi.stubGlobal`.
- `tools/cdp.d.mts:48-67` -- `CdpSocket` (zdarzenie ma dziś tylko `data`) i klasa `Cdp`.
- `tools/cdp.test.mjs:28-43` -- `fakeSocket`; `shut()` woła nasłuch z `{}`, więc kod jest wtedy `undefined`. `:101` -- test zamknięcia, wzór dla nowego. `:231` -- fałszywy serwer; `socket.write(Buffer.from([0x88, 0x02, hi, lo]))` wysyła ramkę zamknięcia z kodem.
- `web/page/edge/harness.ts`:
  - `:367-392` -- `exitInfo`, `exitState`, `exited`, `waitExit`; użyj `waitExit` ponownie.
  - `:395` `track` i `:403` `settle` -- wywołania bez `await`; `track` woła `client.send` po właściwości, więc nadpisanie działa.
  - `:414-463` `shutdown` -- bez zmian.
  - `:521` -- `Cdp.open`; tu nadpisz `client.send`.
  - `:525-566` -- decyzja `Fetch`; tu etap 1 → 2 → 3. `:569` -- `Page.frameNavigated`; tu commit.
  - `:647-649` -- wersja i linia `EDGE version=`.
  - `:687-716` `navigateAndLoad` -- start nawigacji i jej błąd; używa go `openFixture` i `openShell`.
  - `:734` `waitTargetClosed`, `:761` `waitMessage` -- własne limity i błędy po `client.closed`.
  - `:802-808` -- zewnętrzny `catch` startu.
- `web/page/edge/page-steps.ts:158-190` `advancePageClock` -- własny limit i `the CDP socket closed before Emulation.virtualTimeBudgetExpired`.
- `web/page/edge/harness.edge.test.ts:289-348` -- wzór: `vi.doMock('node:child_process')`, `vi.resetModules`, import harnessu, sprzątanie w `finally`. `:64` `delaySheet` i `netflix-errors.edge.test.ts:237` nadpisują `run.cdp.send`; ma to dalej działać.
- `tools/run-gates.ps1:928` (tylko odczyt) -- raport bierze ostatnią linię `EDGE version=` z logu.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:5299` (DW-492), `:6110` (DW-566). Plik ma LF; pliki kodu w drzewie mają CRLF. Po każdej edycji sprawdź `git diff --stat`.

## Tasks & Acceptance

**Execution:**
- [x] `tools/cdp.test.mjs` -- dodaj testy: `closeCode` jest `null` przed zamknięciem i ma kod po nim (stub i fałszywy serwer przez `Cdp.open`); komunikaty to dokładnie `cdp closed` i `cdp timeout: <metoda>` w każdym trybie -- kod jest nowy, a format dla sond jest strzeżony.
- [x] `web/page/edge/harness.edge.test.ts` -- dodaj `describe` „L3 harness: the diagnosis of a red test (backlog-57)” z zastępnikiem Edge (Design Notes) dla każdego wiersza macierzy REQ-01, REQ-02 i REQ-03 oraz dwa przypadki na prawdziwym Edge: `process.kill(run.pid)` i `run.cdp.close()` przy oczekującym `Runtime.evaluate` z `awaitPromise` -- uruchom je na starej logice i zapisz czerwień, zanim zmienisz kod.
- [x] `tools/cdp.mjs`, `tools/cdp.d.mts` -- dodaj `closeCode` (`number | null`), ustawiony w nasłuchu `close` przed odrzuceniem wywołań; `CdpSocket` dostaje `code?: number`; dopisz zdanie w komentarzu głowy -- harness potrzebuje kodu, sondy nie widzą zmiany.
- [x] `web/page/edge/harness.ts` -- dodaj fakty (`explain`), etap nawigacji, linię `EDGE pid=<n>` po `EDGE version=<x>` i pole `explain` w `EdgeRun`; użyj `explain` w `client.send`, `navigateAndLoad`, `settle`, `waitMessage`, `waitTargetClosed` i w `catch` startu; dopisz akapit w komentarzu głowy -- to jest diagnoza z REQ-01 do REQ-03.
- [x] `web/page/edge/page-steps.ts` -- w `advancePageClock` podaj błąd oczekiwania przez `run.explain` -- to jedyny błąd harnessu poza `harness.ts` z własnym tekstem zamknięcia.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- w DW-492 i DW-566 ustaw `status: done <data>` i dodaj linię `Update` z dowodem (commit, nazwy testów), maszyną i odnośnikiem do backlog-57 -- REQ-05. Zapisz też: nowa czerwień z nazwaną przyczyną dostaje nowy wpis.

**Acceptance Criteria:**
- REQ-01: WHEN mija limit `Page.navigate`, błąd `openFixture` i `openShell` SHALL nazywać etap, inny dla każdego z trzech zatrzymań, oraz czas od startu nawigacji i od startu Edge.
- REQ-02: WHEN gniazdo CDP zamyka się przy oczekującym wywołaniu, błąd harnessu SHALL zaczynać się od `cdp closed` i podawać kod gniazda oraz `exited with code <n>` albo `alive`.
- REQ-03: WHEN test L3 jest czerwony przez błąd harnessu, komunikat SHALL mieć pid i wersję Edge tego testu, bez adresu i treści strony; WHEN jest czerwony przez asercję, log tego testu SHALL mieć linie `EDGE version=` i `EDGE pid=`.
- REQ-04: Różnica ticketu SHALL nie mieć ponawiania testu ani nawigacji i SHALL nie zmieniać żadnej istniejącej wartości limitu.
- REQ-04: WHILE testy L3 są zielone, harness SHALL nie dodawać żadnego czekania; liczba i nazwy starych testów zostają bez zmian.
- REQ-05: WHEN ticket się kończy, DW-492 i DW-566 SHALL mieć `status: done` z datą, linię `Update` z dowodem i odnośnik do backlog-57.

## Implementation Notes

2026-12-24 (auto), etap dev, ran on ALDER (`ALDER`, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Implementacja: commit `22193bf2`. Pliki: `tools/cdp.mjs`, `tools/cdp.d.mts`, `tools/cdp.test.mjs`, `web/page/edge/harness.ts`, `web/page/edge/harness.edge.test.ts`, `web/page/edge/page-steps.ts`, `deferred-work.md` (DW-492, DW-566 `done`).

- `Browser.close` nie dostaje faktów ani czekania na `exit`: woła go sprzątanie, które ignoruje ten błąd (REQ-04).
- `waitMessage` i `waitTargetClosed` po końcu czekania nie opisują późniejszego zamknięcia gniazda (znacznik `ended`).
- `navigateAndLoad` opisuje każdy swój błąd (także `errorText` i limit `Page.loadEventFired`); etap dostaje tylko błąd samego `Page.navigate`.
- Zastępnik Edge w teście podstawia też `execFileSync`: `taskkill` jego pid to jego `exit`, więc żaden proces systemu nie jest zabijany.
- `EXIT_AFTER_CLOSE_MS` jest eksportowane dla testu. Kroki `shutdown` i wartości w `DEFAULTS` bez zmian.
- Po review (`988e03d4`): etap i czas nawigacji dopisuje opakowanie `send`, przed czekaniem na `exit`; `explain` czyta czas od startu Edge też przed czekaniem. `explain` dostają także `deliver`, `waitAnimationsAtRest`, zegar strony i błąd sprzątania.

## Plan Change Log

## Review Triage Log

### 2026-12-24 — Review pass
- verdicts: 18 findings — high 0, medium 1, low 10, false 7, maybe-false 0
- findings:
  - `[low]` `[patch]` Blind Hunter: czas nawigacji zawiera czekanie na `exit` — prawda: `send` czekał w `explain`, zanim `navigateAndLoad` czytał czas; etap i oba czasy są teraz czytane przed czekaniem (`harness.ts`), test „reads the stage and the times at the failure”.
  - `[low]` `[patch]` Blind Hunter: test kolejności `closeCode` nie może paść — prawda: handler obietnicy biegnie po całym nasłuchu; test czyta teraz kod wewnątrz `fail` (`cdp.test.mjs`).
  - `[false]` `[reject]` Blind Hunter: faza ładowania nie ma etapu — `Page.loadEventFired did not come` i `closed before Page.loadEventFired` wychodzą tylko po odpowiedzi na `Page.navigate` (kod czeka najpierw na nią), więc komunikat nazywa etap; REQ-01 dotyczy limitu `Page.navigate`.
  - `[low]` `[patch]` Blind Hunter: część czerwieni harnessu bez pid i wersji — własne błędy harnessu (`deliver failed`, `waitAnimationsAtRest failed`, zegar strony, `Edge cleanup failed`) idą teraz przez `explain`; błąd odpowiedzi Edge i wyjątek `evaluate` w teście przechodzą bez zmian (decyzja planu), a pid i wersja są w logu tego testu.
  - `[false]` `[reject]` Blind Hunter: `alive` opisuje tylko główny proces — REQ-02 pyta o stan procesu Edge i komunikat podaje go poprawnie; wykrywanie awarii renderera nie jest w ticketcie.
  - `[low]` `[patch]` Blind Hunter: nowe gałęzie bez testu — dodane testy: zamknięcie i limit ładowania, `errorText`, wyjątki strony, zegar strony, sprzątanie. Etap `Fetch.failRequest` zostaje bez testu: przez publiczne API dokument nawigacji jest zawsze serwowany.
  - `[false]` `[reject]` Blind Hunter: DW `done` przed bramką — bramkę biegnie Backlog Lead przed merge; czerwona bramka zostawia gałąź poza `master`, więc wpisy nie są tam zamknięte.
  - `[low]` `[patch]` Edge Case Hunter: czas nawigacji zawiera czekanie na `exit` — ta sama przyczyna i poprawka co w pierwszym wierszu.
  - `[low]` `[reject]` Edge Case Hunter: śmierć Edge w trakcie `Cdp.open` może dać `alive` — wąskie okno między `/json/list` a otwarciem gniazda; poprawka to nowa gałąź dla stanu, którego nikt nie widział.
  - `[low]` `[patch]` Edge Case Hunter: błąd odpowiedzi Edge i wyjątek strony bez faktów — grupa z czwartym wierszem (własne błędy harnessu poprawione, błędy Edge bez zmian).
  - `[medium]` `[patch]` Verification Gap: błędy ładowania po `Page.navigate` bez testu faktów — dodane testy zamknięcia i limitu `Page.loadEventFired` (stand-in odpowiada na `Page.navigate`).
  - `[low]` `[patch]` Verification Gap: czas nawigacji pasuje do dowolnej liczby — dodany test z wartościami obu czasów.
  - `[low]` `[patch]` Intent Alignment: komunikat asercji i błąd odpowiedzi Edge bez pid i wersji — grupa z czwartym wierszem; asercja i limit Vitest mają linie `EDGE version=` i `EDGE pid=` w logu testu (kryterium planu).
  - `[false]` `[reject]` Intent Alignment: stary tekst zawiera adresy i ścieżki — dodany tekst nie ma adresu ani treści; stare teksty istniały przed ticketem i zostają bez zmian.
  - `[low]` `[patch]` Intent Alignment: etap sprawdzony tylko na stand-in — dodany test na prawdziwym Edge („names the stage of a real Edge whose request of the document gets no answer”).
  - `[false]` `[reject]` Intent Alignment: log bramki niesprawdzony — log biegu `test:edge` ma linie `EDGE pid=` z reportera, a komunikaty błędów drukuje reporter (log biegu na starej logice).
  - `[false]` `[reject]` Intent Alignment: zakres szerszy niż trzy przypadki — etapy, czekania, `page-steps.ts` i `cdp.d.mts` są w zadaniach planu (AD-19).
  - `[false]` `[reject]` Intent Alignment: test dosłownych tekstów zielony na starej logice — to strażnik formatu sond, z założenia zielony przed i po zmianie.

## Design Notes

**Pomiar (2026-12-24, ALDER, headless Edge na `about:blank`, 3 biegi na przypadek).** Kod gniazda sam nie rozróżnia przypadków, a `exit` przychodzi po `close`:

| Zdarzenie | Kod gniazda | `exit` po `close` |
|---|---|---|
| `process.kill(pid)`, `taskkill /T /F` | 1006 | kod 1, po 17–34 ms |
| `Browser.close` | 1006 | kod 0, po 156–164 ms |
| `/json/close/<target>` | 1006 | brak w 1,5 s (proces żyje) |
| `cdp.close()` klienta | 1000 | brak w 1,5 s (proces żyje) |

**Decyzje (2026-12-24 (auto)):**
- Po zamknięciu gniazda `explain` czeka na `exit` najwyżej `EXIT_AFTER_CLOSE_MS = 2_000` (ponad 10 razy dłużej niż pomiar). Bez tego zabity Edge byłby opisany jako `alive`. To nie zmienia istniejącego limitu i działa tylko na ścieżce błędu, więc REQ-04 zachodzi. Zapamiętaj wynik czekania (`Promise`): harness czeka raz na bieg.
- Teksty w `cdp.mjs` zostają, a fakty dodaje harness. Powód: „Must not change: format błędów, którego używają sondy”.
- „Czas od startu” ma dwa odczytania, więc komunikat podaje oba: od startu nawigacji i od startu Edge.
- `EDGE pid=` to osobna linia, bo wzorzec bramki nie przyjmuje tekstu po wersji.

**Kształt.** `explain(error)` zwraca `Promise<Error>`: nowy błąd (podklasa `Error` bez własnej nazwy, z `cause`), a błąd już opisany zwraca bez zmian. `client.send` opisuje tylko błędy, które zaczynają się od `cdp closed` albo `cdp timeout:`; błąd odpowiedzi Edge przechodzi bez zmian. Przykłady:

```text
cdp timeout: Page.navigate; Edge pid 4242, version 159.0.4402.78, alive, 15321 ms after its start; navigation: no Fetch.requestPaused of the document, 15004 ms after its start
cdp closed; socket code 1006; Edge pid 4242, version 159.0.4402.78, exited with code 1, 8200 ms after its start
```

**Etap.** Jedna zmienna na bieg, ustawiana na początku `navigateAndLoad`. Pierwsze żądanie `Document` głównej sesji z adresem nawigacji daje `no answer to Fetch.fulfillRequest` (przy odmowie: `Fetch.failRequest`). Odpowiedź na nie daje `no commit`. `Page.frameNavigated` głównej ramki z tym adresem, po żądaniu, daje `committed`; późna odpowiedź `Fetch` nie cofa etapu. Etap dodaj tylko do błędu samego `Page.navigate`, nie do `errorText`.

**Zastępnik Edge w teście.** Bez nowego serwera WebSocket: `vi.doMock('node:child_process')` daje `spawn`, który zapisuje `DevToolsActivePort` w folderze z `--user-data-dir=` i zwraca `EventEmitter` z `pid`; `vi.stubGlobal` daje `fetch` (`/json/list`) i `WebSocket` (`EventTarget`, który odpowiada `{}` na każde polecenie oprócz zatrzymanego, a na `Browser.getVersion` podaje `product`). `Browser.close` zamyka gniazdo i emituje `exit`. `pid` ma być liczbą, której system nie używa (np. 999999996), bo `shutdown` może zabić drzewo tego pid. Podaj krótkie `loadTimeoutMs` (ok. 500 ms). Przypadek `alive` musi wysłać `exit` przed `run.close()`: inaczej sprzątanie zgłosi, że proces został. Wycisz `console.log` szpiegiem: inaczej wersja zastępnika trafi do raportu bramki jako ostatnia linia `EDGE version=`. W `finally` cofnij mocki i globalne.

**Prawdziwy Edge, przypadek `run.cdp.close()`.** Sprzątanie czeka wtedy `exitTimeoutMs` i dopiero potem zabija proces. Podaj w tym przypadku `exitTimeoutMs: 1_000` (domyślna wartość zostaje).

## Verification

Zapisz maszynę, polecenie, kod wyjścia i commit każdego biegu. Cały wynik pełnego biegu testów idzie do `%TEMP%\mediastation-briefs\backlog-57-dev-test-<k>.log`. Przed biegiem sprawdź, że nie trwa bramka (mutex `Local\MediaStation.Gate`, DW-494).

**Commands:**
- `dotnet build MediaStation.slnx`, potem w `web/` `npm run contracts` i `npm run build:shell` (zawiera `typecheck` obu projektów) -- expected: exit 0
- Stara logika, nowe testy: `node --test tools/cdp.test.mjs` i w `web/` `npm run build:page`, potem `npx vitest run --config vitest.edge.config.ts page/edge/harness.edge.test.ts` -- expected: nowe testy komunikatów czerwone na swoich asercjach, stare zielone
- `node --test tools/cdp.test.mjs` po zmianie -- expected: exit 0, bez `skipped` i `todo`
- `node --test tools/netflix-probe-common.test.mjs tools/drift-probe-capture.test.mjs` -- expected: exit 0 (sondy używają klienta)
- `npm test` w `web/` -- expected: exit 0
- `npm run test:edge` w `web/` (Edge `--headless=new` na fixture'ach) -- expected: exit 0; stare testy bez zmian; log ma `EDGE version=` i `EDGE pid=`
- `node --test tools/l3-mutation.test.mjs` -- expected: exit 0 (używa harnessu)
- `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~BrowserAutomationGuardTests&Category!=Desktop"` -- expected: exit 0 (skan `web/` i `tools/`)
- `git diff <baseline> -- web/page/edge tools` -- expected: bez ponawiania i bez zmiany istniejącej wartości limitu (REQ-04)
- `git diff --stat <baseline>` -- expected: tylko pliki z listy zadań i ten plan

**Bramka:** `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` -- gate not run: lead queues it.

**Live (not-applicable: live checks off):**
- Brak punktów żywych: ticket zmienia tylko harness L3 i klienta CDP narzędzi.

**Wyniki (etap dev, 2026-12-24, ran on ALDER, `B760 Pro RS/D4`):** mutex `Local\MediaStation.Gate` sprawdzony przed każdym biegiem testów.

| Polecenie | Exit | Commit | Wynik |
|---|---|---|---|
| `dotnet build MediaStation.slnx` | 0 | `4afd3494` + zmiany w `tools/`, `web/` (C# bez zmian) | 0 błędów |
| w `web/`: `npm run contracts` | 0 | `22193bf2` | |
| w `web/`: `npm run build:shell` (z `typecheck`) | 0 | `22193bf2` | |
| w `web/`: `npm run build:page` | 0 | `22193bf2` | |
| stara logika (`tools/cdp.mjs`, `cdp.d.mts`, `harness.ts`, `page-steps.ts` z `4afd3494`): `node --test tools/cdp.test.mjs` | 1 | nowe testy z `22193bf2` | 93 zielone, 2 czerwone (oba `closeCode`); test dosłownych tekstów zielony, bo strzeże starego formatu; `%TEMP%\mediastation-briefs\backlog-57-dev-test-1.log` |
| stara logika: w `web/` `npx vitest run --config vitest.edge.config.ts page/edge/harness.edge.test.ts` | 1 | nowe testy z `22193bf2` | 22 stare zielone, 15 nowych czerwonych na asercjach komunikatów; `%TEMP%\mediastation-briefs\backlog-57-dev-test-2.log` |
| `node --test tools/cdp.test.mjs` | 0 | `22193bf2` | 95/95, 0 skipped, 0 todo; `%TEMP%\mediastation-briefs\backlog-57-dev-test-3.log` |
| `node --test tools/netflix-probe-common.test.mjs tools/drift-probe-capture.test.mjs` | 0 | `22193bf2` | 140/140; `%TEMP%\mediastation-briefs\backlog-57-dev-test-4.log` |
| w `web/`: `npm test` | 0 | `22193bf2` | 64 pliki, 2477/2477; `%TEMP%\mediastation-briefs\backlog-57-dev-test-5.log` |
| w `web/`: `npm run test:edge`, bieg przerwany | brak | `22193bf2` | Nieważny: 2 min po starcie inny build zaczął bieg obciążający (CPU 100%, DW-494). Zatrzymany przez tę sesję. Przed zatrzymaniem 1 czerwony: `netflix-errors.edge.test.ts > L3 errors: limit.html > reports the screen limit as a root screen and does not reload` (`Hook timed out in 60000ms`, `afterEach` ze sprzątaniem Edge pod obciążeniem); `%TEMP%\mediastation-briefs\backlog-57-dev-test-6.log` |
| w `web/`: `npm run test:edge` | 0 | `22193bf2` | 9 plików, 127/127; 90 linii `EDGE version=` i 90 `EDGE pid=`; ostatnia `EDGE version=159.0.4402.78`; `%TEMP%\mediastation-briefs\backlog-57-dev-test-7.log` |
| `node --test tools/l3-mutation.test.mjs` | 0 | `22193bf2` | 6/6; `%TEMP%\mediastation-briefs\backlog-57-dev-test-8.log` |
| `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~BrowserAutomationGuardTests&Category!=Desktop"` | 0 | `22193bf2` | 29/29; `%TEMP%\mediastation-briefs\backlog-57-dev-test-9.log` |
| `git diff 4afd3494 -- web/page/edge tools` | 0 | `22193bf2` | bez ponawiania; nowy limit tylko `EXIT_AFTER_CLOSE_MS` na ścieżce błędu; istniejące wartości bez zmian (REQ-04) |
| `git diff --stat 4afd3494` | 0 | `22193bf2` + DW i plan | tylko pliki z listy zadań i ten plan |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` | brak | brak | gate not run: lead queues it |

**Po poprawkach review (ran on ALDER):**

| Polecenie | Exit | Commit | Wynik |
|---|---|---|---|
| `dotnet build MediaStation.slnx` | 0 | `988e03d4` | |
| w `web/`: `npm run contracts`, `npm run build:shell` | 0, 0 | `988e03d4` | |
| `node --test tools/cdp.test.mjs` | 0 | `988e03d4` | 95/95; `%TEMP%\mediastation-briefs\backlog-57-dev-test-10.log` |
| `node --test tools/netflix-probe-common.test.mjs tools/drift-probe-capture.test.mjs` | 0 | `988e03d4` | 140/140; `%TEMP%\mediastation-briefs\backlog-57-dev-test-11.log` |
| w `web/`: `npm test` | 0 | `988e03d4` | 2477/2477; `%TEMP%\mediastation-briefs\backlog-57-dev-test-12.log` |
| w `web/`: `npm run test:edge` | 1 | `988e03d4` | 134/135. Czerwony: `harness.edge.test.ts > L3 harness: the diagnosis of a red test (backlog-57) > adds the facts to a cleanup that fails` — błąd nowego testu (brak spacji w oczekiwanym tekście), poprawiony w `3c3815a3`; `%TEMP%\mediastation-briefs\backlog-57-dev-test-13.log` |
| `node --test tools/l3-mutation.test.mjs` | 0 | `988e03d4` | 6/6; `%TEMP%\mediastation-briefs\backlog-57-dev-test-14.log` |
| `dotnet test ... BrowserAutomationGuardTests&Category!=Desktop` | 0 | `988e03d4` | 29/29; `%TEMP%\mediastation-briefs\backlog-57-dev-test-15.log` |
| w `web/`: `npm run typecheck` | 0 | `3c3815a3` | |
| w `web/`: `npm run test:edge` | 0 | `3c3815a3` | 9 plików, 135/135; 91 linii `EDGE version=` i 91 `EDGE pid=`; ostatnia `EDGE version=159.0.4402.78`; `%TEMP%\mediastation-briefs\backlog-57-dev-test-16.log` |
| `dotnet test ... BrowserAutomationGuardTests&Category!=Desktop` | 0 | `3c3815a3` | 29/29; `%TEMP%\mediastation-briefs\backlog-57-dev-test-17.log` |
| `git diff 4afd3494 -- web/page/edge tools` | 0 | `3c3815a3` | bez ponawiania; istniejące limity bez zmian, nowy tylko `EXIT_AFTER_CLOSE_MS` (REQ-04) |
| `git diff --stat 4afd3494` | 0 | `3c3815a3` | 8 plików: z listy zadań, `deferred-work.md` i ten plan |

Czerwień z biegu przerwanego (`Hook timed out` w sprzątaniu pod obciążeniem): ta sama przyczyna co DW-484, bez nowego wpisu.

Punkty żywe: `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: built

Etap dev (`bmad-build-auto`, route `full`, review `thorough`), 2026-12-24, ran on ALDER (B760 Pro RS/D4, Windows 11 Home). Baza: `4afd3494188aa0cb842f990e83f79711cefe50a2`.

**Zmiana:** błędy harnessu L3 zaczynają się od starego tekstu i dodają kod zamknięcia gniazda, pid, wersję i stan procesu Edge oraz czas od startu. Błąd `Page.navigate` dodaje etap nawigacji i jej czas. Log każdego testu ma `EDGE pid=`. `tools/cdp.mjs` udostępnia `closeCode`; jego komunikaty bez zmian. Commity kodu: `22193bf2`, `988e03d4`, `3c3815a3`.

**Pliki:**
- `tools/cdp.mjs`, `tools/cdp.d.mts` — `closeCode`.
- `tools/cdp.test.mjs` — `closeCode` i dosłowne teksty błędów.
- `web/page/edge/harness.ts` — `explain`, etap nawigacji, `EDGE pid=`, `EdgeRun.explain`.
- `web/page/edge/page-steps.ts` — błędy kroków z faktami.
- `web/page/edge/harness.edge.test.ts` — testy na zastępniku Edge i na prawdziwym headless Edge.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` — DW-492 i DW-566 `done 2026-12-24`.

**Review** (4 soczewki, 18 znalezisk; wiersze w `## Review Triage Log`):
- Poprawione (wg werdyktu wpisu): medium 1 (brak testów błędów ładowania), low 5 (odczyt etapu po czekaniu; test kolejności `closeCode`; własne błędy harnessu bez faktów; brak testu wartości czasu; brak testu etapu na prawdziwym Edge).
- Odroczone: brak.
- Odrzucone: faza ładowania bez etapu (komunikat nazywa `Page.loadEventFired`); `alive` opisuje główny proces (tak chce REQ-02); DW `done` przed bramką (czerwona bramka nie merguje gałęzi); adresy w starym tekście (istniały przed ticketem); log bramki niesprawdzony (log `test:edge` ma linie `EDGE pid=`); szerszy zakres (jest w zadaniach planu); test tekstów zielony na starej logice (strażnik formatu); śmierć Edge w trakcie `Cdp.open` może dać `alive` (wąskie okno, poprawka to nowa gałąź bez dowodu).

Follow-up review: `false` (jeden wpis `patch` o werdykcie medium, żadnego high).

**Weryfikacja:** tabele w `## Verification`. Ostatnie biegi zielone. Bramka: gate not run: lead queues it.

**Ryzyka, które zostają:**
- Pełna bramka nie biegła na tej gałęzi.
- Na prawdziwym Edge sprawdzony jest etap `no answer to Fetch.fulfillRequest`; pozostałe etapy tylko na zastępniku.
- Błąd odpowiedzi Edge i wyjątek `evaluate` w teście nie mają faktów w komunikacie; pid i wersja są w logu testu.
- Przyczyna DW-492 i DW-566 nie jest naprawiona: nowa czerwień z nazwaną przyczyną dostaje nowy wpis.
