---
title: 'backlog-66: test adopcji mierzy prawa procesu, a harness L3 nie zgłasza żądania zamkniętego okna'
type: bugfix
ticket: 66
created: '2026-12-27'
status: in-progress
baseline_revision: '3d54deec8510dfef605311b2cb70743f3316225a'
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
- [ ] `web/page/edge/harness.edge.test.ts` -- rozszerz `withStandIn` o jedno okno i dodaj przypadki z Design Notes. Uruchom je na niezmienionym `harness.ts` i zapisz czerwone nazwy z komunikatami asercji w `## Implementation Notes` -- BUG-04.
- [ ] `web/page/edge/harness.ts` -- w `attachOpened` śledź oba wywołania kanału okna według reguły z Design Notes. Dopisz regułę do komentarza `attachOpened` w `EdgeRun` -- BUG-02, BUG-03, BUG-05.
- [ ] `tests/MediaStation.App.Tests/NativeAdoptionProcessTests.cs` -- zmierz prawa procesu testu na początku testu (wzór z `ProcessElevationTests`) i podaj wynik w obu porównaniach. Nie używaj `ProcessElevation` do oczekiwanej wartości -- BUG-01.
- [ ] Plan, `## Implementation Notes` -- zapisz maszynę, komendy z `## Verification` z kodem wyjścia i commitem, oraz wynik dwóch mutacji -- BUG-04.

**Acceptance Criteria:**
- BUG-01: WHEN biegnie test adopcji, the oczekiwane `Elevated` w obu porównaniach shall być prawami procesu testu z `WindowsPrincipal`.
- BUG-02: WHEN okno strony znika przed odpowiedzią harnessu, the `run.errors` shall nie mieć wpisu o jego żądaniu ani o jego `Runtime.addBinding`, w obu kolejnościach zdarzeń.
- BUG-03: IF kanał zamyka się, a jego okno żyje, wywołanie przekracza limit albo Edge odpowiada błędem, THEN the `run.errors` shall mieć jeden wpis o tym wywołaniu.
- BUG-04: WHEN nowe przypadki biegną na starym harnessie, the przypadki BUG-02 shall być czerwone na asercji `run.errors`, a przypadki BUG-03 zielone. WHEN biegną na nowym harnessie, the wszystkie shall być zielone.
- BUG-05: The plan shall wymieniać inne miejsca z tą samą przyczyną, a diff shall poprawiać tylko je.
- The `git diff --stat <baseline_revision>` shall pokazywać tylko trzy pliki testów z listy zadań, plan i metryki.

## Implementation Notes

## Plan Change Log

## Review Triage Log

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

**Checked after the merge (nie blokuje):**
- BUG-01 z wartością `True`: potwierdza ją zielony bieg CI po pushu użytkownika, bo ALDER uruchamia testy bez praw administratora. Czerwony test na starym kodzie dowodzi tylko log biegu 52159626217.

**Live (not-applicable: live checks off):**
- Ticket nie ma punktów żywych: zmienia tylko testy i harness testów.

## Auto Run Result

Status: ready-for-dev

- Etap planu, ALDER (`B760 Pro RS/D4`), 2026-12-27, baza `87577744e3faf5cef1571af6e6de54d47896f33c`. Kod nie jest zmieniony i nie było pełnego biegu testów.
- Przyczyny potwierdza kod i log biegu CI 52159626217. Kolejności zdarzeń w prawdziwym Edge nie zmierzono, bo w tym czasie biegła bramka 2.13.
- `npm run contracts` (`dotnet test` z filtrem `Category=SchemaExport`, kod 0) i `npm run build:page` (kod 0) biegły o 21:43 w czasie tej bramki. To było wbrew briefowi.
