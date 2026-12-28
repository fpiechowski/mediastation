---
title: 'Sonda dryfu i pomiar ekranów przechodzą bramę profili jednym kliknięciem'
type: feature
ticket: '65'
created: '2026-12-27'
status: built
baseline_revision: '4274c860e52b8937d31e17bf2a26782c6ac21343'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
context: ['{project-root}/AGENTS.md', '{project-root}/_bmad-output/backlog/story-sonda-dryfu-i-pomiar-ekranow-przechodza-brame-profili-jednym.md']
warnings: []
deferred:
  - summary: >-
      Tekst AD-19 i AD-23 po scaleniu backlog-65 dalej mówi „do zbudowania” i opisuje bramę jako `unexpected-screen`.
    evidence: |-
      architecture-mediastation.md, punkt „Brama profili” i AD-19 „jedno kliknięcie na bramie profili”; właściciel tekstu: Winston (bmad-agent-architect). Razem z dwoma komentarzami w `tools/drift-probe-screens.mjs`: DW-NEW-backlog-65-4.
    location: >-
      _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md:1505
    severity: low
  - summary: >-
      Strona limitu po kliknięciu, która w czasie 30 s przekieruje poza listę, daje `profile-gate left-paths` zamiast `could-not-run limit`.
    evidence: |-
      `passGate` sprawdza naruszenie przed oceną ostatniego odczytu (kolejność z planu). Rozstrzyga obserwacja na koncie, czy strona limitu przekierowuje. DW-NEW-backlog-65-1.
    location: >-
      tools/drift-probe-capture.mjs (passGate)
    severity: medium (unverified)
  - summary: >-
      `/browse` po kliknięciu może dać dwa równe odczyty przed pojawieniem się kart, a wtedy krok `modal` kończy bieg z `no-card`.
    evidence: |-
      Dobry stan z AD-23 nie wymaga karty. Rozstrzyga pierwszy bieg z bramą na koncie. DW-NEW-backlog-65-2.
    location: >-
      tools/drift-probe-capture.mjs (passGate)
    severity: medium (unverified)
  - summary: >-
      Na przewiniętej bramie punkt 5 kliknięcia sprawdza inne miejsce niż klikane; przy przewinięciu mniejszym niż pół kafelka metoda tego nie wykryje.
    evidence: |-
      Zmierzone w Edge headless: `DOM.getNodeForLocation` liczy punkt od początku dokumentu, a czworokąty i mysz od okna. Naprawa zmienia zamkniętą tabelę AD-19 (Winston). DW-NEW-backlog-65-3.
    location: >-
      tools/cdp.mjs (clickFirstProfile)
    severity: medium
---

<intent-contract>

## Intent

**Traces:** REQ-01, REQ-02, REQ-03, REQ-04, REQ-05, REQ-06, REQ-07, REQ-08, REQ-09, REQ-10, REQ-11, REQ-12, REQ-13, REQ-14, REQ-15, REQ-16, REQ-17

**Problem:** Sonda dryfu i pomiar ekranów (`tools/drift-probe-capture.mjs`) stają na bramie profili Netflix w kroku `browse` i dają `error unexpected-screen`. Pomiar nie rozpoznaje też prawdziwego znacznika bieżącego urządzenia.

**Approach:** Klient `Cdp` dostaje metodę bez argumentów `clickFirstProfile()`, która sama sprawdza bramę i wysyła jedno kliknięcie według zamkniętej tabeli AD-19. Przechwytywanie woła ją raz, w kroku `browse`, i daje wyniki z tabeli AD-23. `devicesFacts` rozpoznaje postać `device-list+<model>+current-device-badge+ANNOUNCE`.

## Boundaries & Constraints

**Always:**
- AD-19 („jedno kliknięcie na bramie profili”) i AD-23 („Brama profili”) wiążą. Inne polecenie, inny parametr albo inna liczba ramek to zmiana AD, a nie decyzja buildu: wtedy `Status: blocked`.
- `ACCOUNT_READ_COMMANDS` zostaje przy 8 poleceniach. `send` odrzuca `Input.*` jak dziś w każdym trybie.
- Licznik kliknięcia to stan modułu. Zużywa go pierwsze wywołanie metody, przed każdym odczytem i w każdym trybie, także gdy metoda odmówi. Nic go nie zeruje, także dla testu.
- `tools/cdp.d.mts` zmienia się w tym samym commicie co `tools/cdp.mjs`.
- Bieg nie otwiera `/watch`, nie odtwarza, nie wpisuje tekstu, nie loguje i nie zmienia konta. Kody wyjścia, słowa `result`, `allowedPaths`, plan sondy bez ścieżki urządzeń i usuwanie kopii profilu zostają.
- Prywatność: fixture i odpowiedzi CDP są napisane ręcznie, bez danych konta. Teksty błędów metody i `detail` bramy pochodzą z zamkniętej listy w kodzie, nigdy z odpowiedzi strony ani serwera.
- Maszyna planu: ALDER (`B760 Pro RS/D4`). Dev sprawdza maszynę jeszcze raz i zapisuje ją.
- Testy trzymają mutex `Local\MediaStation.Gate` i nie startują, gdy biegnie prawdziwa bramka.

**Never:**
- Żywy check, sonda, pomiar, `tools/live-run.ps1` bez `-SelfTest` albo `-ShowPlan`, start aplikacji, Edge z oknem, konto Netflix, testy Desktop, zmiana `live_run` albo `measure.done`.
- Otwarcie albo kopia czegokolwiek z `%LOCALAPPDATA%\MediaStation\drift-probe\`.
- Zmiana `tools/live-run/probe.ps1`, `tools/live-run/measure.ps1`, `tools/drift-probe.config.json`, `src/`, `web/page/edge/harness.ts`, `web/page/edge/website.edge.test.ts` (ticket 2.13), `tests/MediaStation.App.Tests/NativeAdoptionProcessTests.cs` (backlog-66), tekstu architektury i pliku ticketu. Potrzeba zmiany pliku spoza listy z Code Map daje `Status: blocked` z nazwą pliku.
- Części DW-544 o `settled` i o przedrostkach języka, DW-549, rejestracja zadania nocnego.
- Pełna bramka `tools/run-gates.ps1`: `gate not run: lead queues it`.

## I/O & Edge-Case Matrix

`P` to profil z fixture testu. „Zero wejścia” znaczy: serwer nie dostał żadnej ramki `Input.*`.

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| REQ-01, REQ-02, REQ-09 | Brama przechodzi | `browse` daje bramę, po kliknięciu `/browse` z `nav-home` | `captured`; `profiles.html` to brama, `browse.html` to ekran `browse`; brak nawigacji na `/ProfilesGate`; `counts` 5 z 5; `gate {seen: true, clicks: 1, word: null}` | brak |
| REQ-01 | Odstęp | zdarzenie load w chwili `t` | pierwszy `DOM.getDocument {depth: -1}` najwcześniej w `t + limits.gate`; domyślnie `LIMITS_MS.gate` = 8000 | brak zdarzenia load do terminu: `no-target`, metoda nie jest wołana |
| REQ-03, REQ-09 | Bez bramy w `browse` | brama tylko na `/ProfilesGate` | zero wejścia; wynik jak dziś; `gate {seen: false, clicks: 0, word: null}` | `/ProfilesGate` odesłane na `/browse`: `unexpected-screen`, jak dziś |
| REQ-04, REQ-05 | Punkt 1 | origin albo ścieżka inna niż `/browse` i `/ProfilesGate`, także `about:blank` i brak `documentURL` | odmowa `no-target`, zero wejścia | bieg: `error profile-gate`, `clicks` 0 |
| REQ-04, REQ-05 | Punkt 2 | brak znacznika bramy; osobno: link `nav-home`, `field-userLoginId`, każda klasa błędu | odmowa `no-target`, zero wejścia | jak wyżej |
| REQ-04, REQ-05 | Punkt 3 | brak kafelka; tylko `+add` i `+manage`; pierwszy kafelek z `disabled` albo `aria-disabled="true"`; inny kafelek bardziej na lewo | odmowa `no-target`, zero wejścia; metoda nie bierze następnego kafelka | jak wyżej |
| REQ-05 | Punkt 4 | zero albo dwa czworokąty; zerowy rozmiar; błąd odczytu | odmowa `no-target`, zero wejścia | jak wyżej |
| REQ-05 | Punkt 4, ruch | przesunięcie o 1 px; o 2 px; inny pierwszy kafelek w drugim odczycie | 1 px: kliknięcie; pozostałe: odmowa `moved` | jak wyżej |
| REQ-04, REQ-05 | Punkt 5 | w środku kafelka leży `+add`, `+manage` albo inny element; osobno: potomek albo pseudoelement kafelka | obcy element: `moved`, zero wejścia; element w kafelku: kliknięcie | jak wyżej |
| REQ-14 | Ramki | jedno kliknięcie, 4 kafelki | całe ramki równe tabeli AD-19: 2 × `DOM.getDocument`, 8 × `DOM.getContentQuads`, 1 × `DOM.getNodeForLocation`, 2 × `Input.dispatchMouseEvent`; bez `sessionId`; druga ramka myszy wychodzi przed odpowiedzią na pierwszą | brak |
| REQ-06, REQ-16 | Mysz pada | błąd albo brak odpowiedzi w 15 000 ms na `mousePressed` albo `mouseReleased` | błąd metody `click-failed`, bez ponowienia | bieg: `error profile-gate`, `clicks` 1 |
| REQ-16 | Drugie wywołanie | ten sam klient; nowy klient; nowy `openServiceProfile`; po odmowie; po błędzie | odmowa, zero ramek | brak |
| REQ-14 | Tryby | metoda w `account-manual`; metoda przed otwarciem bramki trybu; `Input.*` przez `send` przed metodą i po niej w `account-read` i `fixture` | odmowa przed wysłaniem | brak |
| REQ-06 | Brama zostaje | brama do terminu po kliknięciu | `error profile-gate`, `still-gate`, jedno kliknięcie | brak drugiej próby |
| REQ-07 | Brama wraca | brama w `modal`, `search`, `title` albo `devices`, także gdy `browse` nie miał bramy | `error profile-gate`, `gate-again`, bez nowego kliknięcia | zrzut jako `unexpected-<plik>` |
| REQ-08 | Inna strona | po kliknięciu syntetyczny ekran PIN bez znaczników bramy; nieznana strona; `/browse`, które nie dało dwóch równych odczytów | `error profile-gate`, `other-page`, jedno kliknięcie, zero tekstu | zrzut jako `unexpected-browse.html` |
| REQ-08 | Stop serwisu | po kliknięciu `limit`, konto w użyciu, strona logowania | `could-not-run limit` albo `no-session`; `gate {seen: true, clicks: 1, word: null}` | zrzut jak dziś |
| REQ-17 | Adres pośredni | po kliknięciu główna ramka na `/`, `/account/abc123` albo na innym originie | `error profile-gate`, `left-paths` ze ścieżką; nigdy `left-allowed-paths` | klient zamyka Edge, jak dziś |
| REQ-17 | Naruszenie poza kliknięciem | adres spoza listy przed kliknięciem albo w dalszym kroku | dzisiejsze `left-allowed-paths` | jak dziś |
| REQ-10 | Pliki | każdy przypadek `error` wyżej | żaden plik o nazwie z `screens.json` innej niż `profiles.html` nie ma bramy | brak |
| REQ-11 | Bieżące urządzenie | `data-uia="device-list+Smart TV+current-device-badge+ANNOUNCE"` w wierszu | `currentRows: 1`; dotychczasowe słowo z configu działa dalej | brak |
| REQ-12 | Brak aktywności | żaden wiersz nie ma znacznika aktywności | `occupiesScreen: unknown` | brak |
| REQ-13 | Prywatność | nazwa `P`, identyfikator `P` i tekst strony w fixture, w błędach serwera i w ścieżce | brak ich i brak `data-uia` kafelka w JSON, `detail`, stderr i tekście wyjątku; `/es-419/account/abc123` pokazane jako `/es-419/account/<id>` | brak |

</intent-contract>

## Code Map

Zmieniane pliki (lista zamknięta):

- `tools/cdp.mjs` -- klient. `send` (`:302`) ma w sobie wysłanie ramki, limit czasu i `pending`: wydziel tę część do prywatnej metody i wołaj ją z `send` i z `clickFirstProfile`. Wzór wyjścia poza `#check`: `Browser.close` w `#violate` (`:242`). `#check` (`:268`), `accountReadAllows` i `ACCOUNT_READ_COMMANDS` (`:60`) bez zmian. `accountReadAllows` przepuszcza `about:blank`, więc nie nadaje się do punktu 1.
- `tools/cdp.d.mts` -- typy klienta; `Cdp` od `:55`.
- `tools/drift-probe-capture.mjs` -- `LIMITS_MS` (`:40`), `shownPath` (`:58`), `devicesFacts` (`:190`), `violationVerdict` (`:272`), `readHtml` (`:301`), `runSteps` (`:316`), `finish` w `capture` (`:393`), `blank` (`:486`).
- `tools/drift-probe-capture.d.mts` -- `CaptureLimits`, `CaptureResult`.
- `tools/cdp.test.mjs` -- `fakeSocket` (`:28`), `startServer` (`:265`), `stubRead` (`:907`), zegar testu `context.mock.timers` (`:983`). Moduł jest już importowany jako `cdpModule`.
- `tools/drift-probe-capture.test.mjs` -- `startServer` (`:89`), `withRun` (`:183`), `FORBIDDEN` (`:714`), stała lista importów z `netflix-probe-common.mjs` (`:744`).
- `web/page/edge/cdp-profile-click.edge.test.ts` -- NOWY. Nazwa nie zaczyna się od `netflix`, więc nocna ocena świeżego zrzutu (`L3_FILTER` w `tools/drift-probe-assess.mjs`) go nie uruchamia.
- `web/page/drivers/netflix/fixtures/profiles.html` -- tylko gdy test tego wymaga. Ma cztery kafelki `profile-selector+tile-`, `+add` i `+manage`. Czyta go wiele testów L2 i L3. Domyślnie bez zmian.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- tylko linie `Update` w DW-567 (`:6118`) i DW-544 (`:5858`).
- Ten plan i metryki.

Tylko do odczytu:

- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- `:1153-1177` (AD-19, kliknięcie) i `:1505-1526` (AD-23, brama). Przeczytaj oba miejsca w całości.
- `tools/drift-probe-screens.mjs` -- `classifyPage`, `screenMarkers`; `ERROR_CLASSES` (`:41`) i `GATE_UIA` (`:42`) nie są eksportowane. Importuje `netflix-probe-common.mjs`, a ten importuje `cdp.mjs`, więc `cdp.mjs` nie może go importować (cykl).
- `tools/netflix-probe-common.mjs:350` -- `GATE_CLICK_MS` = 8000, tylko dla porównania w teście.
- `tools/live-run/probe.ps1` -- `Get-LiveRunProbeCaptureOutcome` buduje `error: capture <reason>: <detail>`; `$script:LiveRunProbeHomePath` przyjmuje przedrostek `es-419`.
- `web/page/edge/harness.ts` -- `launchEdge`, `openFixture`, `EdgeRun.port`, `EdgeRun.cdp`; `web/page/edge/fixture-cases.ts` -- `fixtureCase`; wzór pliku: `web/page/edge/netflix.edge.test.ts`.

## Tasks & Acceptance

**Execution:**
- [x] `tools/cdp.mjs`, `tools/cdp.d.mts` -- dodaj zamrożoną stałą `PROFILE_GATE` i metodę `clickFirstProfile()` według „Metoda klienta” w Design Notes; opisz ją w komentarzu na początku pliku i popraw tam zdania „No `Input.*`” trybu `account-read` i zdanie o myszy w `fixture` -- klient pilnuje kliknięcia, a nie wywołujący (REQ-04, REQ-05, REQ-14, REQ-16).
- [x] `web/page/edge/cdp-profile-click.edge.test.ts` -- dodaj przypadek L3 dla skali 1 i 1,5 według „Przypadek L3” -- zrób go zaraz po metodzie: tylko silnik pokaże, że odczyt i mysz mają tę samą skalę. Gdy skala się nie zgadza, zatrzymaj build z `Status: blocked` (zmiana AD-19).
- [x] `tools/cdp.test.mjs` -- dodaj testy L4 wierszy macierzy o metodzie, trybach, ramkach i liczniku oraz test źródeł: jedyne wywołanie `clickFirstProfile(` w `tools/**/*.{mjs,ps1}` poza `*.test.mjs` i definicją jest w `drift-probe-capture.mjs`, a żaden z tych plików nie importuje `cdp.mjs` z zapytaniem `?` -- drugi egzemplarz modułu dałby drugie kliknięcie.
- [x] `tools/drift-probe-capture.mjs`, `tools/drift-probe-capture.d.mts` -- dodaj przejście bramy, pole `gate`, limit `gate`, wyniki z tabeli AD-23 i nową regułę `shownPath` według „Bieg” -- REQ-01 do REQ-03, REQ-06 do REQ-10, REQ-13, REQ-17.
- [x] `tools/drift-probe-capture.mjs` (`devicesFacts`) -- uznaj wiersz za bieżący także wtedy, gdy cała wartość `data-uia` pasuje do `device-list+<model>+current-device-badge+ANNOUNCE`; `<model>` to co najmniej jeden dowolny znak, także spacja -- `uiaWords` dzieli wartość na spacjach, więc dziś jej nie widzi (REQ-11). Config i `occupiesScreen` bez zmian (REQ-12).
- [x] `tools/drift-probe-capture.test.mjs` -- dodaj testy wierszy macierzy o biegu, urządzeniach i prywatności; zmień istniejące testy według „Zmienione testy” -- pełne pokrycie tabeli AD-23.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- dopisz po jednej linii `Update 2026-12-<dd> (auto), backlog-65, ran on <maszyna>: …` do DW-567 i DW-544, z dowodem (nazwy testów) i odnośnikiem do backlog-65; `status: open` zostaje -- REQ-15. Treść: Notes ticketu, podział DW.
- [x] Ten plan -- zapisz w Implementation Notes czerwień nowych testów na starej logice, próbę mutacji i polecenia z kodami wyjścia -- dowód zastępuje żywy bieg.

**Acceptance Criteria:**
- REQ-01: WHEN nowe testy biegną na kodzie z bazy, każdy test nowego zachowania shall dać czerwoną asercję, a nie błąd importu ani `TypeError`.
- REQ-05: WHEN jeden z punktów 1–5 jest wyłączony w kopii kodu, co najmniej jeden test tego punktu shall być czerwony.
- REQ-13: WHEN bieg daje `error profile-gate`, `detail` shall zaczynać się od `<słowo>; clicks <0|1>`, tak że `evidence` skryptu biegu zaczyna się od `error: capture profile-gate: <słowo>; clicks <0|1>`.
- REQ-13: Każdy wynik narzędzia, także odmowa na wejściu i zły config, shall mieć pole `gate`.
- REQ-14: Typy w `tools/cdp.d.mts` shall opisywać metodę i stałą, a `npm run typecheck` shall być zielony na nowym przypadku L3.
- REQ-15: `git diff` pliku `deferred-work.md` shall pokazywać tylko dwie dodane linie.

## Implementation Notes

Etap dev (`bmad-build-auto`, 2026-12-27), ran on ALDER (`B760 Pro RS/D4`), worktree `loud-frost`. Implementacja w tej sesji, bez podagenta implementacji. Baza `07049828` jest przodkiem HEAD.

Pliki: `tools/cdp.mjs` i `tools/cdp.d.mts` (`PROFILE_GATE`, `clickFirstProfile()`), `tools/drift-probe-capture.mjs` i `.d.mts` (przejście bramy, pole `gate`, `LIMITS_MS.gate`, `shownPath`, znacznik w `devicesFacts`), `tools/cdp.test.mjs`, `tools/drift-probe-capture.test.mjs`, `web/page/edge/cdp-profile-click.edge.test.ts` (nowy), `deferred-work.md`. `profiles.html`, config sondy, `probe.ps1`, `measure.ps1` i `src/` bez zmian.

Decyzje (2026-12-27 (auto), Dev):

- `send` dzieli z metodą prywatne `#post` (ramka, limit czasu, `pending`); `#check` się nie zmienił.
- Warunek kliknięcia (tryb, bramka trybu, naruszenie, gniazdo) metoda sprawdza przed każdym poleceniem, a nie tylko na początku.
- Po odrzuceniu metody narzędzie najpierw sprawdza naruszenie; dopiero potem bierze słowo metody.
- Dobry stan po kliknięciu porównuje HTML i `documentURL` dwóch kolejnych odczytów.
- Linia DW-544 mówi też, że po kliknięciu `/browse` bez dwóch równych odczytów to `other-page` (z przeglądu).
- REQ-15 („tylko dwie dodane linie”) dotyczy linii `Update`. Wpisy `DW-NEW-backlog-65-1` i `-2` doszły z przeglądu według reguły DW briefu.

Niespodzianki:

- Przypadek L3 był najpierw czerwony (`point 5`, log `backlog-65-dev-test-1.log`). Przyczyna to nie skala: bundle strony, który wstrzykuje harness, trzyma `pointer-events: none` na całej stronie (`web/page/runtime/idle-cursor.ts`), więc w punkcie leży `<html>` (diagnostyka w `backlog-65-dev-test-4.log`, w obu skalach, plik testu usunięty, niecommitowany). Sonda i pomiar nie wstrzykują bundle. Decyzja (2026-12-28 (auto), Dev): przypadek zdejmuje arkusze bundle (`document.adoptedStyleSheets = []`) i przed kliknięciem sprawdza, że w środku pierwszego kafelka leży ten kafelek. Harness i metoda bez zmian.
- Pliki kodu mają w kopii roboczej CRLF (`core.autocrlf=true`), a nowy plik L3 i `deferred-work.md` mają LF. W indeksie wszystkie mają LF.
- Mutex bramki trzymały przez długi czas pełne bramki innych ticketów, więc przegląd (tylko lektura) poszedł przed pierwszym biegiem testów.

## Plan Change Log

## Review Triage Log

### 2026-12-27 — Review pass
- verdicts: 29 findings — high 0, medium 4, low 19, false 4, maybe-false 2
- findings:
  - `[low]` `[reject]` Blind 1: po padniętych odczytach werdykt pochodzi z ostatniego dobrego odczytu — tak każe plan („po terminie oceniaj ostatni odczyt”); traci się tylko diagnoza, a naprawa to nowa gałąź.
  - `[low]` `[patch]` Blind 2: linia `Update` w DW-544 nie mówi, że po kliknięciu `/browse` bez dwóch równych odczytów to twardy `other-page` — dopisane jedno zdanie do tej linii.
  - `[false]` `[reject]` Blind 3: `violation.message` z pełną ścieżką trafia do wyjątku — `errorVerdict` przy naruszeniu zawsze daje `violationVerdict` z `shownPath`, więc tekst nie wychodzi z narzędzia; `cdp.violation` się nie zmienił.
  - `[low]` `[reject]` Blind 4: `shownPath` nie zasłania nazwy bez cyfry, np. `/profiles/Testowy` — reguła maskowania pochodzi z ticketu (REQ-13) i AD-23; adresy Netflix z nazwą profilu nie są znane, a lista znanych słów zmienia tę regułę.
  - `[medium]` `[patch]` Blind 5: żaden test biegu nie ma naruszenia w czasie metody — dodany test (grupa z Verification gap 2).
  - `[low]` `[patch]` Blind 6: test kopii znaczników działa w jedną stronę, a komentarz mówi, że sprawdza zgodność — poprawiony komentarz.
  - `[low]` `[reject]` Blind 7: L3 emuluje skalę 1,5 i nie przewija bramy — tak każe plan; przewinięta brama daje bezpieczną odmowę `moved` i jest w Ryzykach.
  - `[low]` `[reject]` Blind 8: brama może się zmienić w czasie 8 s — kolejność zapisu i czekania oraz odmowa metody pochodzą z AD-23; brama nie znika sama.
  - `[low]` `[patch]` Blind 9: `#clickCommand` ma dwa nieużywane parametry — usunięte.
  - `[low]` `[patch]` Blind 10: komentarz `captureOrder` jest nieaktualny — poprawiony.
  - `[low]` `[defer]` Blind 11: tekst AD-19 i AD-23 po scaleniu dalej mówi „do zbudowania” — architektura należy do Winstona, poza zakresem ticketu.
  - `[maybe-false]` `[defer]` Edge 1: strona limitu po kliknięciu, a potem przekierowanie poza listę w czasie 30 s daje `left-paths` zamiast `limit` — kolejność „najpierw naruszenie” każe plan; rozstrzyga obserwacja na koncie, czy strona limitu przekierowuje (DW-NEW-backlog-65-1, średnia, niezweryfikowane).
  - `[maybe-false]` `[defer]` Edge 2: szkielet `/browse` z `nav-home` bez kart może dać dwa równe odczyty i potem `no-card` — dobry stan z AD-23 nie wymaga karty; rozstrzyga pierwszy bieg z bramą na koncie (DW-NEW-backlog-65-2, średnia, niezweryfikowane).
  - `[low]` `[reject]` Edge 3: po śmierci Edge pętla czyta do terminu i ocenia stary odczyt — ta sama przyczyna co Blind 1; czekanie ma limit.
  - `[low]` `[reject]` Edge 4: `/es-419/login` po kliknięciu to `left-paths`, nie `no-session` — wzorzec przedrostka jest starszy niż ta zmiana (`drift-probe-screens.mjs`), konto użytkownika nie ma `es-419`.
  - `[low]` `[reject]` Edge 5: drugi `load` w czasie 8 s skraca odstęp — przeładowanie bramy nie jest pokazane, a metoda sprawdza cel dwa razy.
  - `[low]` `[reject]` Edge 6: nazwa bez cyfry w ścieżce — jak Blind 4.
  - `[medium]` `[patch]` Verification gap 1: `moved` sprawdzone tylko przy ruchu w prawo — dodane przesunięcia o -2 px w x i o ±2 px w y.
  - `[medium]` `[patch]` Verification gap 2: brak testu biegu, w którym strona wychodzi poza listę przed odrzuceniem metody — dodany test z `/account/abc123` i z `/pl/login`.
  - `[medium]` `[patch]` Verification gap 3: limit 15 s poleceń odczytu metody nie ma testu — dodany test z zegarem testu dla trzech poleceń.
  - `[low]` `[patch]` Verification gap 4: brak testu strony członka ze znacznikiem bramy — dodany test biegu.
  - `[low]` `[reject]` Intent a: żaden test nie łączy biegu z prawdziwym Edge ani nie woła metody w `account-read` w Edge — plan definiuje L3 jako test metody, a żywy bieg jest zakazany.
  - `[low]` `[patch]` Intent b: na starym kodzie L3 daje `TypeError`, a nie czerwoną asercję — dodana asercja `typeof` przed wywołaniem.
  - `[low]` `[reject]` Intent c: nazwa w ścieżce — jak Blind 4.
  - `[low]` `[reject]` Intent d: żaden test nie podaje `probe.ps1` wyniku `profile-gate` — plik jest poza listą zmian; z lektury `probe.ps1:187` i `:215` przedrostek `evidence` się zgadza.
  - `[false]` `[reject]` Intent e1: nowe maskowanie zmienia też `detail` zwykłego `left-allowed-paths` — tego wymaga REQ-13.
  - `[false]` `[reject]` Intent e2: strona błędu Edge po kliknięciu to `left-paths` — plan mówi: każdy adres poza logowaniem daje `left-paths`.
  - `[false]` `[reject]` Intent e3: bez udanego odczytu nie ma pliku `unexpected-browse.html` — nie ma HTML do zapisania.
  - `[low]` `[reject]` Intent e4: import z `?` daje drugi licznik w tym samym procesie — licznik to stan modułu (intencja), a test źródeł pilnuje importów.

## Design Notes

### Metoda klienta

`PROFILE_GATE` (zamrożona, razem z tablicami): origin `https://www.netflix.com`; ścieżki `/browse` i `/ProfilesGate`; znaczniki `profile-gate-screen` i `profile-selector`; przedrostek kafelka `profile-selector+tile-`; `nav-home`; `field-userLoginId`; klasy `error-page`, `nfp-fatal-error-view`, `watch-video--error-view`; odstęp odczytów 500 ms; ruch 1 px; limit polecenia 15 000 ms. To kopia znaczników z `drift-probe-screens.mjs` (import dałby cykl). Test sprawdza przez `screenMarkers`, że każdy znacznik i każda klasa kopii działa też tam.

Kolejność w metodzie:

1. Zajmij licznik modułu. Gdy jest zajęty, odmów.
2. Odmów w `account-manual`, przy zamkniętej bramce trybu, przy naruszeniu i przy zamkniętym gnieździe.
3. Odczyt: `DOM.getDocument`, punkty 1–3 na drzewie, `DOM.getContentQuads` dla każdego kafelka w kolejności dokumentu, reszta punktu 3 i punkt 4.
4. Poczekaj 500 ms od końca pierwszego odczytu. Zrób drugi odczyt. Porównaj `backendNodeId` celu i osiem współrzędnych.
5. `x` i `y` to zaokrąglony środek z drugiego odczytu. Wyślij `DOM.getNodeForLocation`. Wynik musi być `backendNodeId` celu, jego potomka albo pseudoelementu (`children` i `pseudoElements` węzła). Inny węzeł to `moved`. Błąd tego polecenia to błąd odczytu, czyli `no-target`.
6. Wyślij obie ramki myszy bez czekania między nimi. Czekaj na obie odpowiedzi razem.

Metoda daje `Promise<void>`. Odrzuca błędem z polami `word` (`no-target`, `moved`, `click-failed`) i `clicks` (0 albo 1) i ze stałym tekstem, który nazywa niespełniony punkt. Błąd nie ma `cause` ani tekstu z serwera. Naruszenie w czasie metody też daje taki błąd, a wywołujący czyta wtedy najpierw `cdp.violation`.

Decyzje (2026-12-27 (auto), Plan):

- Odmowa drugiego wywołania i odmowa z kroku 2 mają słowo `no-target` i `clicks` 0, bo lista słów AD-23 jest zamknięta.
- Inny pierwszy kafelek w drugim odczycie to `moved`: oba odczyty są poprawne, ale cel się zmienił.
- Każdy kafelek, a nie tylko cel, musi mieć dokładnie jeden czworokąt o niezerowym rozmiarze. Bez środka innego kafelka nie ma dowodu punktu 3.
- Narzędzie czyta pola `word` i `clicks`, a nie `instanceof`: test podaje klienta ze świeżego egzemplarza modułu.

### Bieg

Brama to `classifyPage` `ok` oraz `gate` bez `member`. Sprawdź ją przed gałęzią `devices` i przed `stepVerdict`. `stepVerdict` się nie zmienia.

Krok `browse`:

1. Zapisz HTML jako `profiles.html`, dodaj wpis `profiles` do `screens`, ustaw `gate.seen`. Gdy plan testu nie ma kroku `profiles`, zapisz tylko plik.
2. Czekaj do `loadedAt + limits.gate`. Naruszenie w tym czasie to dzisiejsza reguła.
3. Zawołaj metodę. Zapisz `gate.clicks`.
4. Czytaj stronę co `limits.poll` do nowego terminu `limits.screen`. Koniec przed terminem dają tylko dwa kolejne równe odczyty dobrego stanu: ścieżka `/browse`, `classifyPage` `ok`, `member` bez `gate`. Adres czytaj z `documentURL` tej samej odpowiedzi `DOM.getDocument` (zmiana adresu w dokumencie nie daje `Page.frameNavigated`).
5. Dobry stan idzie dalej zwykłą ścieżką kroku: `browse.html`, wpis w `screens`, `browseHtml`.
6. Po terminie oceniaj ostatni odczyt w tej kolejności: naruszenie; `limit`, konto w użyciu, brak sesji (dzisiejszy `stepVerdict`); brama to `still-gate`; reszta to `other-page`.

Odczyt po kliknięciu może paść, bo dokument się zmienia między `DOM.getDocument` a `DOM.getOuterHTML`. To nie kończy biegu: pętla czyta dalej. Brak udanego odczytu do terminu to `other-page`.

Naruszenie, gdy `clicks` wynosi 1 i krok `browse` trwa: logowanie daje `no-session`, jak dziś; każdy inny adres daje `left-paths` ze ścieżką z `shownPath`. Dalsze kroki mają dzisiejszą regułę.

Gdy `gate.seen` jest prawdą, pętla pomija krok `profiles`. Przykład `detail`: `still-gate; clicks 1; the page is saved as unexpected-browse.html`.

`shownPath`: część z cyfrą albo dłuższa niż 24 znaki to `<id>`. Wyjątek to pierwsza część w postaci `^[a-z]{2}(-[a-z0-9]{2,3})?$` (bez względu na wielkość liter), bo `es-419` ma cyfry, a skrypt biegu rozpoznaje po niej brak sesji.

Decyzje (2026-12-27 (auto), Plan):

- Brak `Page.loadEventFired` do terminu daje `no-target` bez wołania metody. Warunek „8 s od zdarzenia load” nie jest wtedy spełniony, a kliknięcie na koncie potrzebuje warunku.
- Brama bez dwóch równych odczytów (`settled: false`) idzie dalej jak ustalona: tak dziś działa każdy krok, a metoda sama sprawdza stabilność celu. **Uchylone 2026-12-28 (auto), Review:** AD-23 pozwala kliknąć tylko, „gdy ustalona strona to brama”, więc taka brama daje `no-target` bez kliknięcia (`## Independent review`).
- `/browse` po kliknięciu bez dwóch równych odczytów to `other-page`. AD-23 mówi: jedyny dobry stan ma dwa równe odczyty. Tekst w `detail` odróżnia ten przypadek (`the screen did not settle`).
- `gate.seen` dotyczy bramy, która stanęła na drodze. Brama oczekiwana w kroku `profiles` daje `false`.

### Testy

- Świeży licznik w Node: `await import('./cdp.mjs?click=<n>')`. Test biegu podaje `open: fresh.openServiceProfile`. Nowe nazwy czytaj z przestrzeni nazw modułu, nie z importu po nazwie, i zacznij od asercji `typeof cdp.clickFirstProfile === 'function'`. Wtedy stary kod daje czerwoną asercję.
- Test odstępu mierzy pierwszy `DOM.getDocument {depth: -1}`, a nie mysz: metoda sama czeka 500 ms, więc mysz ukryłaby brak czekania. Testy biegu używają małego `limits.gate`, a osobna asercja sprawdza `LIMITS_MS.gate === GATE_CLICK_MS`.
- Brak odpowiedzi myszy sprawdzaj zegarem testu, bez czekania 15 s.
- Fałszywy serwer testu biegu musi dać `documentURL` w `DOM.getDocument` i osobną odpowiedź na `depth: -1`.
- Test REQ-12 jest strażnikiem i jest zielony także na starym kodzie. Zapisz go tak w dowodzie.

**Zmienione testy:** `R6-K8 (DW-528)` w `drift-probe-capture.test.mjs` (brama na `/search` to teraz `gate-again`, a na `/browse` kliknięcie), `R6-K11` (ścieżka `/watch/1` to teraz `/watch/<id>`), testy, które porównują cały wynik. Nie osłabiaj ich asercji.

### Przypadek L3

Jeden test w dwóch skalach. Każda skala ma własny Edge z `launchEdge` i klienta ze świeżego egzemplarza modułu:

1. `Emulation.setDeviceMetricsOverride` (`deviceScaleFactor` 1 albo 1,5) przez `run.cdp`, potem `openFixture` z `profiles.html`.
2. Licznik zdarzeń `click` w fazie przechwytywania na `document`.
3. `vi.resetModules()`, `await import('../../../tools/cdp.mjs')`, `Cdp.open` na adres strony z `/json/list` portu `run.port`, tryb `fixture`, `Fetch.enable` ze wzorcem `*`.
4. `clickFirstProfile()`. Oczekiwane: dokładnie jedno zaufane zdarzenie `click`, a jego cel to pierwszy kafelek albo element w nim.

Drugi klient jest potrzebny, bo `harness.ts` ma jeden egzemplarz modułu na plik, a licznik pozwala na jedno kliknięcie. Harness się nie zmienia, a `fixtureCase` dalej widzi podany plik.

### Ryzyka

- Układ prawdziwej bramy, skutek kliknięcia, adresy pośrednie i postać znacznika urządzenia są niesprawdzone na koncie. Pokaże je dopiero pomiar albo noc sondy. Każda pomyłka kończy się `error` bez drugiego kliknięcia.
- Billboard na `/browse` może nie dać dwóch równych odczytów w 30 s. Noc z bramą da wtedy `other-page`, a noc bez bramy da `captured` z `settled: false` (DW-544). To skutek AD-23, do decyzji Winstona po pierwszym biegu.
- Zgodność skali odczytu i myszy oraz praca drugiego klienta na tej samej stronie są niesprawdzone w etapie planu: mutex trzymała bramka innego ticketu. Sprawdza je drugie zadanie (L3).
- `DOM.getNodeForLocation` może liczyć punkt od początku dokumentu, a nie okna. Na przewiniętej bramie metoda wtedy odmówi (`moved`). Brama bez przewinięcia jest bezpieczna.

## Verification

Uruchamiaj z korzenia worktree, każde polecenie raz po ostatniej zmianie kodu. Zapisz polecenie, kod wyjścia i commit. Przed testami weź mutex `Local\MediaStation.Gate`; daj długie polecenia w tło. `npm ci` w `web/` jest zrobione.

**Commands:**
- `node --test tools/cdp.test.mjs` -- expected: kod 0, zero `skip`
- `node --test tools/drift-probe-assess.test.mjs tools/drift-probe-capture.test.mjs tools/drift-probe-screens.test.mjs tools/drift-probe-summary.test.mjs` -- expected: kod 0, zero `skip`
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest` -- expected: kod 0, `SELFTEST PASS`
- `npm run contracts` w `web/` -- expected: kod 0; potrzebny przed następnymi poleceniami
- `npm run build:shell` w `web/` -- expected: kod 0
- `npm run typecheck` w `web/` -- expected: kod 0
- `npm run test:edge` w `web/` -- expected: kod 0, nowy przypadek zielony w obu skalach; pełne wyjście w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\backlog-65-dev-test-<k>.log`
- `git diff --stat 07049828fafff130207806b004e79d20d09a3801` -- expected: tylko pliki z listy w Code Map
- Pełna bramka: `gate not run: lead queues it`

**Próba czerwieni i mutacji** (w kopii w folderze tymczasowym, nie w commicie):
- Nowe testy na `tools/cdp.mjs` i `tools/drift-probe-capture.mjs` z bazy -- expected: czerwone asercje; zapisz nazwy testów
- Kolejno wyłączony punkt 1, 2, 3, 4, 5, licznik i czekanie 8 s -- expected: za każdym razem czerwony test tego punktu

**Live (not-applicable: live checks off):**
- `tools/live-run.ps1 -Trigger probe` na koncie: brama przechodzi, `run.jsonl` ma `gate` z `clicks` 1. Status: `not-applicable`, powód `live checks off`.
- `tools/live-run.ps1 -Trigger measure -AllowLocked` na koncie: brama przechodzi, blok `measure` ma `currentRows` 1. Status: `not-applicable`, powód `live checks off`. O powtórce decyduje użytkownik.

### Zapis weryfikacji (Dev, ran on ALDER, `B760 Pro RS/D4`, 2026-12-27 i 2026-12-28)

Wszystkie biegi testów trzymały mutex `Local\MediaStation.Gate`. Logi: `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\backlog-65-dev-test-<k>.log`.

**Ostatni bieg po ostatniej zmianie kodu** (commit `deda93ad`; kod nie zmienił się po `ea54ef2c`):

| Polecenie | Kod | Wynik | `<k>` |
| --- | --- | --- | --- |
| `node --test tools/cdp.test.mjs` | 0 | 109 z 109, 0 `skip` | 7 |
| `node --test tools/drift-probe-assess.test.mjs tools/drift-probe-capture.test.mjs tools/drift-probe-screens.test.mjs tools/drift-probe-summary.test.mjs` | 0 | 175 z 175, 0 `skip` | 7 |
| `powershell … tools/live-run.ps1 -SelfTest` | 1 | 1 z 290 czerwony: `l5-dotnet-real-command-runs-under-mtp` (`no build`, DW-550: świeży worktree) | 7 |
| `dotnet build MediaStation.slnx` | 0 | 0 błędów, 11 ostrzeżeń | 8 |
| `powershell … tools/live-run.ps1 -SelfTest` (powtórka na tym samym kodzie) | 0 | `SELFTEST PASS: 290 cases` | 8 |
| `npm run contracts`, `npm run build:shell`, `npm run typecheck` (w `web/`) | 0 | | 7 |
| `npm run test:edge` (w `web/`) | 0 | 17 plików, 179 z 179; przypadek bramy zielony w skalach 1 i 1,5 | 7 |
| `git diff --stat 07049828fafff130207806b004e79d20d09a3801` | 0 | 9 plików: lista z Code Map | 7 |

Pełna bramka: `gate not run: lead queues it`.

**Czerwone biegi po drodze:**

- `k=1` (commit `a55697b3`): przypadek L3 `clickFirstProfile clicks the first profile tile of the gate once, at the scales 1 and 1.5` — `point 5` (przyczyna w Implementation Notes).
- `k=7`: `l5-dotnet-real-command-runs-under-mtp` (DW-550), zielony w `k=8`.
- `k=2` (testy klienta i biegu), `k=4` (diagnostyka L3), `k=5` (testy klienta i dwie mutacje), `k=6` (L3) są pomocnicze.

**Czerwień nowych testów na `tools/cdp.mjs` i `tools/drift-probe-capture.mjs` z bazy `07049828`** (`k=3`, w kopii w folderze tymczasowym; same asercje, bez `TypeError` i błędu importu):

- `cdp.test.mjs`, 14 czerwonych ze 109: `PROFILE_GATE (AD-19)`; `REQ-14` (ramki); `it clicks in fixture too`; `REQ-04, REQ-05`; `REQ-05, point 4`; `REQ-04, point 5`; `REQ-06` (błąd myszy); `REQ-04` (limit odczytu); `REQ-06` (limit myszy); `REQ-16`; `REQ-14` (tryby); `a page that leaves the list during the method`; `REQ-14` (`send` odrzuca `Input.*`); `AD-19` (test źródeł).
- `drift-probe-capture.test.mjs`, 18 czerwonych z 64: zmienione `R6-K8 (DW-528)` i `R6-K11`; `gate REQ-01, REQ-02, REQ-09`; `gate REQ-01`; `gate REQ-03, REQ-09`; `gate REQ-04, REQ-05`; `gate REQ-06, REQ-16`; `gate REQ-06`; `gate REQ-07`; dwa `gate REQ-08`; trzy `gate REQ-17`; `gate REQ-03` (strona członka); `gate REQ-02, REQ-11`; `gate REQ-11`; `gate REQ-13`.
- `gate REQ-12` to strażnik: zielony także na starym kodzie.
- Przypadku L3 nie uruchomiono na starym kodzie. Przed wywołaniem ma asercję `typeof`.

**Mutacje** (`k=3`, a dwie pierwsze niżej po wzmocnieniu testów `k=5`):

- Punkty 1, 2, 3 (aktywny kafelek; najbardziej lewy), 4 (jeden czworokąt; rozmiar; ruch), 5, licznik i czekanie 8 s: za każdym razem czerwony test tego punktu.
- Punkt 4 „ten sam kafelek” i limit czasu odczytu: w `k=3` pierwsza mutacja była zielona, a druga zawiesiła test. Testy wzmocnione (`a108bf9e`), w `k=5` obie czerwone.
- Testy z przeglądu: brak `assertInside` po błędzie metody i strona członka uznana za bramę — czerwone.

Audyt macierzy I/O: każdy wiersz ma test, który przeszedł w `k=7` („`/ProfilesGate` odesłane na `/browse`” pokrywa `R6-K8`).

### Merge of master 2026-12-28

Ran on ALDER (`B760 Pro RS/D4`, Windows 11 Home), worktree `loud-frost`.

- Commit merge'a: `38a6a0d28975787c488167077afe199b9f8b7614` (rodzice: `ccf58b8f` z brancha ticketu i `d1a7d881a2e179edbce065e804c826ee2cf202ee` z `master`).
- Jedyny plik z konfliktem: `_bmad-output/initiative-mediastation-mvp/deferred-work.md`, na końcu pliku.
- Rozwiązanie: obie strony zostały w całości. Najpierw jest DW-639 z `master`, bez zmian. Potem są wpisy `DW-NEW-backlog-65-1` do `-4` z brancha, z tymi samymi numerami tymczasowymi. Każdy wpis ma własne linie `owner:` i `status:`. Końce linii zostały LF.
- No review (no conflict outside `_bmad-output/`).
- No test and no gate (Backlog Lead's instruction of 2026-12-28; its merge gate checks the merged tree).

## Auto Run Result

Status: built

Etap dev (`bmad-build-auto`, `full`), 2026-12-27 i 2026-12-28, ran on ALDER (`B760 Pro RS/D4`), worktree `loud-frost`, gałąź `ticket/backlog-65-sonda-dryfu-i-pomiar-ekranow-przechodza-brame`, baza `07049828fafff130207806b004e79d20d09a3801`.

**Zmiana:** klient `Cdp` ma metodę `clickFirstProfile()` z zamkniętą tabelą AD-19. Sonda dryfu i pomiar wołają ją raz, w kroku `browse`, i dają wyniki z tabeli AD-23. `devicesFacts` rozpoznaje znacznik bieżącego urządzenia. `ACCOUNT_READ_COMMANDS` i `send` bez zmian.

**Pliki:**

- `tools/cdp.mjs`, `tools/cdp.d.mts` — `PROFILE_GATE`, `clickFirstProfile()`, prywatne `#post`.
- `tools/drift-probe-capture.mjs`, `.d.mts` — przejście bramy, pole `gate`, `LIMITS_MS.gate`, `shownPath`, znacznik urządzenia.
- `tools/cdp.test.mjs`, `tools/drift-probe-capture.test.mjs` — testy L4.
- `web/page/edge/cdp-profile-click.edge.test.ts` — przypadek L3 w skalach 1 i 1,5.
- `deferred-work.md` — linie `Update` w DW-567 i DW-544, nowe `DW-NEW-backlog-65-1` i `-2`.

**Przegląd (thorough, 29 uwag):**

- Poprawione: 3 wpisy `medium` (naruszenie w czasie metody; ruch tylko w jedną stronę; limit czasu odczytu) i 6 `low` (linia DW-544; komentarz o kopii znaczników; nieużywane parametry; komentarz `captureOrder`; strona członka; asercja `typeof` w L3).
- Odłożone: tekst AD-19 i AD-23 (`low`, Winston); strona limitu z przekierowaniem po kliknięciu (DW-NEW-backlog-65-1); szkielet `/browse` bez kart (DW-NEW-backlog-65-2).
- Odrzucone `low`: stary odczyt po padniętych odczytach (plan każe oceniać ostatni); nazwa bez cyfry w ścieżce (reguła z REQ-13 i AD-23); L3 nie przewija bramy (bezpieczna odmowa); brama zmienia się w 8 s (kolejność z AD-23); `/es-419/login` (starszy wzorzec); drugi `load` (niepokazany, metoda sprawdza cel dwa razy); brak testu end-to-end (żywy bieg zakazany); brak testu `probe.ps1` (plik poza listą); import z `?` (licznik to stan modułu).
- Odrzucone `false`: tekst naruszenia nie wychodzi z narzędzia; nowe maskowanie wymaga REQ-13; strona błędu Edge po kliknięciu to `left-paths` z planu; bez odczytu nie ma czego zapisać.

**Zalecenie kolejnego przeglądu:** `true` (poprawione 3 `medium`, 6 `low`). Niesprawdzone ryzyko: żaden test nie uruchamia biegu przechwytywania z bramą w prawdziwym Edge (L3 sprawdza samą metodę w trybie `fixture`), więc odczyt `/browse` po kliknięciu w `account-read` znamy tylko z fałszywego serwera CDP.

**Weryfikacja:** zielona; tabela w `## Verification`. Jeden czerwony przypadek samotestu z przyczyną spoza kodu (DW-550), zielony po `dotnet build`. `gate not run: lead queues it`. Pozycje Live: `not-applicable`, `live checks off`.

**Ryzyka:**

- Układ prawdziwej bramy, skutek kliknięcia, adresy pośrednie i postać znacznika urządzenia są niesprawdzone na koncie. Każda pomyłka kończy się `error` bez drugiego kliknięcia.
- Billboard na `/browse` może nie dać dwóch równych odczytów w 30 s (`other-page`).
- `DOM.getNodeForLocation` na przewiniętej bramie nie jest sprawdzone; skutkiem byłaby odmowa `moved`.

## Independent review

Przegląd `bmad-review` (soczewki adversarial, edge-case-hunter, verification-gap), 2026-12-28 (auto), ran on ALDER (`B760 Pro RS/D4`), worktree `loud-frost`. Treść: diff od bazy `07049828fafff130207806b004e79d20d09a3801` do `bbee883c`. Soczewki redakcyjne nie dotyczą kodu.

**Wynik:** 30 uwag: 10 poprawionych, 8 odłożonych, 12 odrzuconych. Commity: `417b050e` (kod i testy L4), `71918a16` (testy L3 i wpisy DW).

### Poprawione

- `medium` — Adversarial 3, Edge 2, Verification gap 2: narzędzie klikało także na bramie, która nie dała dwóch równych odczytów. AD-23 pozwala kliknąć tylko na ustalonej stronie. Teraz wynik to `no-target; clicks 0; the gate did not settle`, a brama jest w `profiles.html`. Uchyla to decyzję (auto) z etapu planu.
- `medium` — Verification gap 1: żaden test nie sprawdzał strony, która wychodzi poza listę w czasie odczytów metody, przed kliknięciem. Dodany test: `left-allowed-paths`, `clicks` 0. Zachowanie kodu było dobre.
- `medium` — Adversarial 11, Verification gap 3: cały krok `browse` nie biegł w prawdziwym Edge. Dodany przypadek L3: brama na `/ProfilesGate`, jedno kliknięcie, zmiana adresu i treści bez nowego `load`, dwa równe odczyty, `captured`. Przypadek działa w trybie `fixture`, a `Page.navigate` i `load` daje szew testu, więc tryb `account-read` na prawdziwej stronie zostaje niesprawdzony.
- `low` — Adversarial 4, Edge 5: po zamknięciu połączenia narzędzie czytało do końca 30 s i mogło podać `still-gate` ze starego odczytu. Teraz kończy od razu: `other-page; clicks 1; the connection to Edge closed after the click`.
- `low` — Verification gap 4: dodany przypadek L3 na przewiniętej bramie (odmowa, zero kliknięć).
- `low` — Adversarial 14: strażnik źródeł szuka teraz samej nazwy metody, także w plikach `.js`, `.ts`, `.mts` i `.psm1`.

### Odłożone

- `medium` — Adversarial 1, Edge 1, Edge 11: współrzędne punktu 5 na przewiniętej bramie, DW-NEW-backlog-65-3. Zmierzone w Edge headless: `DOM.getNodeForLocation` liczy od początku dokumentu, a czworokąty i mysz od okna. Zdania planu „na przewiniętej bramie metoda odmówi” są prawdziwe tylko dla przewinięcia większego niż pół kafelka. Naprawa to zmiana AD-19.
- `medium` (niezweryfikowane) — Adversarial 6, Edge 8: szkielet `/browse` bez kart, jest już w DW-NEW-backlog-65-2.
- `medium` (niezweryfikowane) — Edge 9: strona limitu z przekierowaniem, jest już w DW-NEW-backlog-65-1.
- `low` — Adversarial 15: nieaktualne komentarze w `drift-probe-screens.mjs` i stan w AD-19 i AD-23, DW-NEW-backlog-65-4. Pliki są poza listą zmian.
- `low` — Adversarial 7: `/es-419/login` po kliknięciu daje `left-paths`. Trzy reguły przedrostka języka są już w DW-544, a ten ticket ich nie zmienia.

### Odrzucone

- Edge 10: ta sama uwaga co Adversarial 7; śledzi ją DW-544.
- Adversarial 2 (środek kafelka poza oknem): silnik nie daje węzła dla punktu poza oknem, więc metoda odmawia. Zmierzone dla punktu nad oknem; punkt pod oknem nie był mierzony, a najgorszy skutek to kliknięcie bez efektu (`still-gate`).
- Adversarial 5, Edge 7 (billboard bez dwóch równych odczytów): AD-23 wprost żąda dwóch równych odczytów. Ryzyko jest w planie i w linii `Update` wpisu DW-544; rozstrzyga pierwszy bieg na koncie.
- Adversarial 8 (`clicks` 1, gdy gniazdo odrzuci ramkę): metoda sprawdza gniazdo w tej samej chwili, bez `await` przed wysłaniem. AD-23 liczy błąd myszy jako 1 kliknięcie, a zawyżona liczba jest bezpieczna.
- Adversarial 9 (jeden czworokąt dla każdego kafelka): punkt 3 AD-19 porównuje środki wszystkich kafelków, więc każdy musi mieć środek. Skutek to bezpieczna odmowa.
- Adversarial 10 (skala z emulacji): AD-19 żąda skali 1 i 1,5 w Edge headless, a start Edge należy do `harness.ts`, którego ticket nie zmienia.
- Adversarial 12 (termin sprawdzany między odczytami): tak działa każdy krok narzędzia; jedno polecenie ma własny limit 15 s.
- Adversarial 13 (nazwa bez cyfry w ścieżce): regułę maskowania ustala AD-23.
- Edge 3 (brama rysowana później niż 8 s po `load`): AD-23 liczy 8 s od `Page.loadEventFired`.
- Edge 4 (ponowny `load` w czasie 8 s): takiego przeładowania nikt nie widział. Metoda sprawdza cel dwa razy, a skutkiem jest `still-gate` bez drugiego kliknięcia.
- Edge 6 (ostatnie odczyty padają): plan każe oceniać ostatni udany odczyt. Najgorszy przypadek, zamknięte połączenie, jest poprawiony.

### Dowody

Pełny bieg na commicie `71918a16`, po ostatniej zmianie kodu. Logi: `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\backlog-65-review-test-<k>.log`. Biegi 1–4 trzymały mutex bramki, a 5 i 6 nie (tak każe brief).

| Polecenie | Kod | Wynik | `<k>` |
| --- | --- | --- | --- |
| `node --test tools/cdp.test.mjs` | 0 | 109 z 109, 0 `skip` | 4 |
| `node --test` dla czterech plików `tools/drift-probe-*.test.mjs` | 0 | 177 z 177, 0 `skip` | 4 |
| `tools/live-run.ps1 -SelfTest` | 0 | `SELFTEST PASS: 290 cases` | 4 |
| `npm run contracts`, `npm run build:shell`, `npm run typecheck` | 0 | | 4 |
| `npm run test:edge` | 0 | 17 plików, 181 z 181 | 4 |
| `powershell … tools/run-gates.ps1 -SelfTest` | 0 | `SELFTEST PASS (55 cases)` | 5 |
| `pwsh … tools/run-gates.ps1 -SelfTest` | 0 | `SELFTEST PASS (55 cases)` | 6 |

- Pełna bramka: `gate not run: lead queues it`.
- Czerwony po drodze (`k=1`): nowy przypadek `clickFirstProfile refuses a gate that is scrolled by more than a tile, with no click`. Test oczekiwał tylko słowa `moved`, a silnik nie dał węzła (`no-target`). Test przyjmuje teraz oba słowa; w `k=3` i `k=4` jest zielony.
- Pomiar współrzędnych: `k=1` i `k=2`, tymczasowy plik testu, usunięty i niecommitowany.
- Mutacje (`k=3`, w kopii w folderze tymczasowym): kliknięcie na nieustalonej bramie, dalsze czytanie po zamknięciu połączenia i `left-paths` bez warunku `clicks` 1. Każda daje czerwony nowy test, a kopia bez mutacji jest zielona.
- Pozycje Live: `not-applicable`, `live checks off`.
