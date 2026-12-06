---
title: 'tools/cdp.mjs: tryb account-read i pomocnik profilu serwisu'
type: feature
ticket: '12'
created: '2026-12-06'
status: built
baseline_revision: '45de57947e947228c7076939f317aee83de94910'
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

**Problem:** `tools/cdp.mjs` zna tylko tryby `fixture` i `account-manual`; tryb `account-read` (AD-19, sonda dryfu i pomiar ekranów) jest odrzucany jako nieznany. Nie ma też pomocnika, który startuje Edge na kopii profilu serwisu z portem 0 i daje klienta tylko w trybie konta. Kopia profilu (`sourceProfile`, `EXCLUDED_DIRS`, robocopy) stoi w `tools/netflix-probe-common.mjs` i jest powtórzona w `tools/netflix-dump-screens.mjs` (Done when 3 epiki).

**Approach:** Klient dostaje tryb `account-read` z bramką `Page.enable`, listą dozwolonych ścieżek pod jednym originem i strażnikiem nawigacji głównej ramki, który przy adresie spoza listy zamyka Edge i daje wynik `error`. Kopia profilu przechodzi bez zmiany zachowania do nowego modułu `tools/service-profile.mjs`. Pomocnik `openServiceProfile` w `tools/cdp.mjs` startuje Edge (`--remote-debugging-port=0`, `DevToolsActivePort`) i zwraca klienta tylko w trybie `account-read` albo `account-manual`. Testy biegną na fałszywym serwerze CDP i fałszywym starcie Edge, bez przeglądarki.

## Boundaries & Constraints

**Always:**
- Tryb `account-read` ma opcje `origin` (origin `https://`, np. `https://www.netflix.com`) i `allowedPaths` (niepusta tablica ścieżek od `/`). Obie są obowiązkowe w `account-read` i zabronione w innych trybach; `trustedKeys` zostaje opcją tylko `fixture`. Zła opcja to błąd przed otwarciem gniazda (jak dziś).
- Reguła adresu (jedna funkcja eksportowana, `accountReadAllows(url, { origin, allowedPaths })`): `about:blank` przechodzi zawsze. Inny adres przechodzi, gdy jego origin jest równy `origin`, a `pathname` jest równy wpisowi listy albo, dla wpisu z końcem `/*`, zaczyna się od części przed `*` i ma po niej co najmniej jeden znak. Query i hash nie mają znaczenia. Adres, którego `URL` nie parsuje, nie przechodzi.
- `account-read` w `#check`: `Runtime.enable` odrzucony (AD-1, jak dziś); każde `Input.*` odrzucone; `Page.disable` i `Target.createTarget` odrzucone zawsze; do odpowiedzi bez błędu na własne `Page.enable` bez `sessionId` wychodzi tylko `Page.enable` (stany bramki jak w `fixture`: `closed`, `waiting`, `open`); `Page.navigate` z `sessionId` odrzucony, a bez niego tylko na adres, który przechodzi regułę. Odrzucone polecenie rzuca w `send`, zanim ramka wyjdzie.
- Strażnik `account-read` (słuchacze klienta rejestrowane w konstruktorze, przed słuchaczami wołającego; tylko zdarzenia bez `sessionId`): `Page.frameNavigated` z `frame.parentId === undefined` zapisuje id głównej ramki i sprawdza `frame.url`; `Page.navigatedWithinDocument` sprawdza `url`, gdy `frameId` jest id głównej ramki albo gdy id głównej ramki jeszcze nie jest znane; `Page.windowOpen` sprawdza `url`. Ramka podrzędna i zdarzenie z `sessionId` nic nie robią.
- Adres spoza listy: klient ustawia `cdp.violation = { result: 'error', event, url, message }` (tylko pierwszy raz), odrzuca wszystkie wywołania w toku i każde późniejsze `send` błędem z `message` (`AD-19: account-read left its allowed paths: ...`), wysyła `Browser.close` z pominięciem `#check` i zamyka gniazdo po odpowiedzi albo po 2000 ms. `cdp.closed` się rozstrzyga. Poza `account-read` `cdp.violation` to zawsze `null`.
- Pomocnik `openServiceProfile({ mode, options, source, edgePath, tempRoot, limits, launcher })` w `tools/cdp.mjs`: tryb inny niż `account-read` i `account-manual` (także `fixture`) oraz zła opcja klienta to błąd, zanim powstanie kopia i zanim wystartuje proces. Potem: brak `edgePath` albo `source` to błąd bez kopii; kopia do `mkdtempSync(join(tempRoot ?? tmpdir(), 'ms-service-profile-'))`; start Edge z `serviceEdgeArguments(copy)`; port z linii 1 pliku `DevToolsActivePort` kopii (dodatnia liczba, plik z co najmniej 2 liniami, jak `web/page/edge/harness.ts:365-388`); cel strony przez `selectPageTarget` na `/json/list`; `Cdp.open(url, mode, options, { timeoutMs })`. Każde czekanie ma limit (`limits.portFileTimeoutMs`, `limits.targetTimeoutMs`, domyślnie 30 000 ms) i kończy się też przy wyjściu procesu. Błąd każdego kroku po starcie sprząta proces i kopię, zanim rzuci.
- Wynik pomocnika: `{ cdp, profileDir, port, close }`. `close()` zamyka klienta, zabija drzewo procesu Edge (`taskkill /PID <pid> /T /F`), usuwa kopię (`rmSync` z ponowieniami) i zwraca `true`, gdy kopii już nie ma. Przy `cdp.violation` pomocnik sam zabija drzewo procesu Edge (zapas dla `Browser.close`).
- Flagi Edge w jednym miejscu (AD-23): `SERVICE_EDGE_FLAGS` = `--no-first-run`, `--no-default-browser-check`, `--autoplay-policy=no-user-gesture-required`, `--kiosk`, `--mute-audio`, `--disable-features=CalculateNativeWinOcclusion`; `serviceEdgeArguments(dir)` = `--user-data-dir=<dir>`, `--remote-debugging-port=0`, te flagi, `about:blank`. Test L4 pilnuje listy.
- `launcher` (`{ copy, spawn, killTree }`) jest tylko dla testów; domyślne to `copyServiceProfile`, `spawn` z `node:child_process` (`stdio: 'ignore'`, bez `__COMPAT_LAYER` w `env`, jak `startSession`) i `taskkill`.
- `tools/service-profile.mjs` przejmuje bez zmiany wartości `dataRoot`, `sourceProfile`, `EDGE` i `EXCLUDED_DIRS` oraz robocopy: `robocopyArguments(source, destination)` daje dokładnie dzisiejszą listę (`/E /XJ /R:1 /W:1 /NFL /NDL /NJH /NJS /NP /XD <EXCLUDED_DIRS> /XF lockfile SingletonLock SingletonCookie SingletonSocket`), a `copyServiceProfile` rzuca `robocopy exit code <n>` przy kodzie `null` albo `>= 8`. `netflix-probe-common.mjs` eksportuje te nazwy dalej, więc importy sond się nie zmieniają.
- Kod, komentarze, nazwy testów i komunikaty po angielsku; pliki `.mjs` w UTF-8 bez BOM i z dzisiejszymi końcami linii.

**Never:**
- Start Edge, `account-read` albo `account-manual` na koncie lub na kopii profilu użytkownika (live checks off); test nie startuje przeglądarki.
- Zmiana `web/page/**` (ticket 4.9 biegnie obok), `tools/osk-overlay-probe/**` (własny klient, DW-213, DW-225), architektury, innych ticketów, bramki i jej kroków.
- Przeniesienie sond `netflix-*` i `netflix-dump-screens.mjs` na pomocnik albo na port 0: ich start, porty i tryb `account-manual` zostają.
- Wpis DW-410 (budżet bramki).
- Nowa zależność npm.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Nawigacja na ścieżkę z listy | `origin: 'https://www.netflix.com'`, `allowedPaths: ['/browse', '/title/*']`; po bramce `Page.navigate` na `/browse?jbv=1` i `/title/80100172` | Serwer dostaje oba polecenia; `violation === null` | — |
| Nawigacja spoza listy | `Page.navigate` na `/watch/1`, `/title/`, `https://evil.test/browse`, `nie-url` | Rzut `AD-19` w `send`; serwer nie widzi ramki | błąd synchroniczny |
| `location.href` spoza listy | `Runtime.evaluate("location.href='https://evil.test/'")`; serwer wysyła `Page.frameNavigated` głównej ramki z tym adresem | `Browser.close` dochodzi do serwera; gniazdo się zamyka; `violation.result === 'error'`, `violation.event === 'Page.frameNavigated'`; `send` po tym odrzucony | wywołania w toku odrzucone tym błędem |
| `history.pushState` spoza listy | `Page.navigatedWithinDocument` głównej ramki na `/watch/1` | jak wyżej, `event === 'Page.navigatedWithinDocument'` | jak wyżej |
| Ramka podrzędna i inna sesja | `frameNavigated` z `parentId`, `navigatedWithinDocument` innej ramki po znanej głównej, zdarzenie z `sessionId` | klient otwarty, `violation === null` | — |
| Okno spoza listy | `Page.windowOpen` z `url` spoza listy | jak przy `location.href`, `event === 'Page.windowOpen'` | jak wyżej |
| Przed bramką | `account-read` przed odpowiedzią na `Page.enable` | wychodzi tylko `Page.enable`; reszta rzuca `AD-19` | błąd synchroniczny |
| Pomocnik w trybie `fixture` | `openServiceProfile({ mode: 'fixture' })` | odrzucenie; `copy` i `spawn` nie wołane | odrzucona obietnica |
| Pomocnik, droga dobra | fałszywy `launcher` pisze `DevToolsActivePort` z portem fałszywego serwera | klient w żądanym trybie; argumenty = `serviceEdgeArguments(kopia)`; `close()` woła `killTree(pid)` i usuwa kopię | — |
| Edge wychodzi przed plikiem portu | fałszywy proces emituje `exit` | odrzucenie z `exited` w treści; kopii nie ma | sprzątanie przed rzutem |

</intent-contract>

## Code Map

- `tools/cdp.mjs` -- klient `Cdp`: `CDP_MODES` (linia 23), `checkModeAndOptions` (39-47), stany bramki w konstruktorze (88) i w `send` (171-182), `#check` (122-138) z regułą „nowy tryb ma własną regułę” (128-129). Tu: tryb `account-read`, strażnik, `violation`, `accountReadAllows`, `SERVICE_EDGE_FLAGS`, `serviceEdgeArguments`, `openServiceProfile`. Komentarz nagłówka (1-22) opisuje trzy tryby i pomocnik; zdanie „comes with ticket 12” znika. Reguły `fixture` i `account-manual` bez zmian.
- `tools/cdp.d.mts` -- typy: `CdpMode` z `'account-read'`, `CdpOptions` z `origin` i `allowedPaths`, `Cdp.violation`, `accountReadAllows`, `SERVICE_EDGE_FLAGS`, `serviceEdgeArguments`, `openServiceProfile` i typy jego argumentu i wyniku. `web/page/edge/harness.ts:24` importuje stąd `Cdp` i `selectPageTarget`; `npm run typecheck` to sprawdza.
- `tools/service-profile.mjs` (nowy) -- `dataRoot`, `sourceProfile`, `EDGE`, `EXCLUDED_DIRS`, `EXCLUDED_FILES`, `robocopyArguments`, `copyServiceProfile`; wartości z `tools/netflix-probe-common.mjs:12-19` i `:244-245`.
- `tools/netflix-probe-common.mjs` -- linie 12, 16, 17, 19 (stałe) i 244-245 (robocopy w `startSession`): import i eksport dalej z `service-profile.mjs`, `startSession` woła `copyServiceProfile(sourceProfile, session.copy)`. Reszta pliku (port, `--kiosk`, `account-manual`, `stopSession`, `refuseOnBlocks`) bez zmian; komentarz nagłówka wskazuje nowy moduł.
- `tools/netflix-dump-screens.mjs:54-59` -- lokalne `copyProfile(destination)` woła `copyServiceProfile(sourceProfile, destination)`; import z linii 19 bez `EXCLUDED_DIRS`, jeśli plik go już nie używa. Nic więcej.
- `tools/cdp.test.mjs` -- stub gniazda (17-32), fałszywy serwer `startServer` (217-288): dostaje `emit(event)` (zdarzenie do klienta), `onCommand(method, fn)` (zdarzenia po poleceniu, np. `frameNavigated` po `Runtime.evaluate`) i odpowiedzi HTTP `/json/list` i `/json/version` (cel `page` na `about:blank` z `webSocketDebuggerUrl` na ten serwer). Testy na liście trybów (34, 110-122, 299-311) zmieniają oczekiwany tekst na `fixture, account-read, account-manual`; `account-read` znika z list złych trybów.
- `web/vitest.edge.config.ts:8` -- `server.fs.allow` ma `../tools`, więc import `service-profile.mjs` z `cdp.mjs` działa w `npm run test:edge` (środowisko `node`); nie zmieniać.
- `web/page/edge/harness.ts:363-411` -- tylko wzór czytania `DevToolsActivePort` i czekania na `/json/list`; nie zmieniać.
- `tools/osk-overlay-probe/run.mjs:44-47` -- własne kopie stałych; nie zmieniać (DW-213, DW-225).
- Bramka: `tools/run-all-check-selftests.ps1:194` biega `node --test` na każdym `tools/*.test.mjs` i pisze raport JUnit do inwentarza `node`; nowe testy w `cdp.test.mjs` wchodzą tam same. Mapa pokrycia nie wskazuje testów `cdp.test.mjs`, więc zmiana nazw testów jej nie psuje.

## Tasks & Acceptance

**Execution:**
- [x] `tools/service-profile.mjs` -- nowy moduł ze stałymi i robocopy, wartości przeniesione bez zmian -- jedno miejsce kopii profilu serwisu (ticket, AD-19).
- [x] `tools/netflix-probe-common.mjs`, `tools/netflix-dump-screens.mjs` -- import i eksport dalej z `service-profile.mjs`, robocopy przez `copyServiceProfile`; komentarze -- bez zmiany zachowania sond.
- [x] `tools/cdp.mjs` -- tryb `account-read` (opcje, bramka `Page.enable`, `#check`, strażnik, `violation`), `accountReadAllows`, `SERVICE_EDGE_FLAGS`, `serviceEdgeArguments`, `openServiceProfile`; komentarz nagłówka -- Done when 3, AD-19, AD-23.
- [x] `tools/cdp.d.mts` -- typy nowych eksportów i opcji -- `npm run typecheck` zielone.
- [x] `tools/cdp.test.mjs` -- rozszerzenie fałszywego serwera; przypadki każdego wiersza macierzy; tabela `accountReadAllows`; opcje `account-read` (brak, złe, w złym trybie) bez połączenia z serwerem; pomocnik w trybie `fixture` i nieznanym (`copy` i `spawn` nie wołane), droga dobra w `account-read` i `account-manual`, Edge wychodzi przed plikiem portu, brak źródła, `violation` zabija drzewo procesu; lista `SERVICE_EDGE_FLAGS` i `serviceEdgeArguments`; `robocopyArguments` równe dzisiejszej liście; `copyServiceProfile` na folderach tymczasowych (prawdziwy robocopy, bez przeglądarki): `Default\Preferences` skopiowany, `Default\Cache\x` i `lockfile` nie -- verify (1), (2).

**Acceptance Criteria:**
- Given gałąź ze zmianą na ALDER, when biegnie `node --test tools/cdp.test.mjs`, then kod 0, `fail 0`, `skipped 0`, a raport ma przypadki trybu `account-read`: `Input.*` odrzucone, `Page.navigate` spoza listy odrzucony, `location.href` spoza listy zamyka klienta z wynikiem `error`, `Page.navigatedWithinDocument` spoza listy zamyka klienta, adres z listy przechodzi.
- Given ta sama gałąź, when biegnie przypadek pomocnika w trybie `fixture`, then obietnica jest odrzucona, a fałszywe `copy` i `spawn` mają 0 wywołań.
- Given ta sama gałąź, when biegnie `node --test "tools/*.test.mjs"`, then kod 0 i `fail 0`; liczba testów jest większa niż 81 (baza planu).
- Given ta sama gałąź, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.12`, then kod 0 i `GATE PASS`; krok `dotnet-test` biegnie z `--filter "Category!=Desktop"`, a `RUNNER node` ma `failed=0 skipped=0`.
- Given ta sama gałąź, when biegnie `git grep -n -e "EXCLUDED_DIRS = " -e "sourceProfile = join" -- tools ':(exclude)tools/osk-overlay-probe'`, then jedyne trafienia są w `tools/service-profile.mjs`.

## Implementation Notes

Etap dev (bmad-build-auto, route `full`, ALDER, 2026-12-06). Commit kodu: `226bf263f20eb86bfc1b4145f3ed09041e10b4b4`.

- `tools/service-profile.mjs` (nowy): `EDGE`, `dataRoot`, `sourceProfile`, `EXCLUDED_DIRS` (wartości bez zmian), `EXCLUDED_FILES`, `robocopyArguments`, `copyServiceProfile`. `netflix-probe-common.mjs` importuje i eksportuje dalej cztery nazwy, a `startSession` woła `copyServiceProfile`; `netflix-dump-screens.mjs` ma `copyProfile` jako wywołanie `copyServiceProfile`. `lockPath` zostaje w `netflix-probe-common.mjs` (używa `dataRoot`).
- `tools/cdp.mjs`: tryb `account-read` (`origin`, `allowedPaths`, bramka `Page.enable`, strażnik trzech zdarzeń, `violation`, `Browser.close` z pominięciem `#check` i zamknięcie gniazda po odpowiedzi albo po 2000 ms), `accountReadAllows`, `SERVICE_EDGE_FLAGS`, `serviceEdgeArguments`, `openServiceProfile`. `checkModeAndOptions` zwraca teraz `{ trustedKeys, allow }`.
- Decyzje wykonawcze (2026-12-06 (auto), Dev 4.12): (1) Pomocnik usuwa `DevToolsActivePort` z kopii przed startem Edge: kopia robocopy zabrałaby plik źródła (aplikacja chodzi na stałym porcie) i stary port przeszedłby za port tego startu. Lista robocopy zostaje bez zmian. (2) Walidacja `allowedPaths` jest ostrzejsza niż tekst planu: wpis bez `/` na początku, z `?` lub `#`, albo z `*` poza końcowym `/*` to błąd opcji (inaczej `*` w środku byłby po cichu literalny). (3) `origin` musi być równy `new URL(origin).origin` (bez ścieżki i bez końcowego `/`). (4) Komunikat naruszenia ma origin i ścieżkę bez query (query może nosić identyfikator konta); `violation.url` ma adres w całości. (5) Zabicie drzewa procesu przy naruszeniu idzie po `cdp.closed` (zapas dla `Browser.close`), raz. (6) Adres strony błędu (`chrome-error://`) w głównej ramce to naruszenie (fail-closed).
- Testy: `tools/cdp.test.mjs` z 26 do 55 przypadków (tabela `accountReadAllows`, opcje, bramka, `Input.*`, `Page.navigate`, strażnik na stubie i na fałszywym serwerze, timer 2000 ms na zegarze testowym, pomocnik: tryb `fixture` i nieznany, droga dobra w obu trybach, wyjście Edge, błąd startu, błąd kopii, limity czekań, gniazdo bez otwarcia, zabicie drzewa po naruszeniu; `robocopyArguments`, `copyServiceProfile` na prawdziwym robocopy). Fałszywy serwer ma `emit`, `onCommand`, `targets`, HTTP `/json/list` i `/json/version`.
- Końce linii: pliki `.mjs`/`.d.mts` w CRLF jak w repo (edytowane jako LF, przywrócone do CRLF; `git diff --stat` pokazuje tylko własne linie).

## Plan Change Log

## Review Triage Log

### 2026-12-06 — Review pass
- verdicts: 34 findings — high 0, medium 3, low 27, false 4, maybe-false 0
- findings (Blind Hunter B, Edge Case Hunter E, Verification Gap G, Intent Alignment I):
  - `[medium]` `[patch]` B1 `violation.url` keeps the query — real: `#violate` stored the raw address, the probes print no addresses; fix: `violation.url` is the origin and path only (`describeUrl`); test with `?token=secret#frag`, commit `8b044cca`.
  - `[low]` `[patch]` B2 `describeUrl` of a `data:` address shows its body — real; fix: the scheme only for an address without an origin; test added.
  - `[low]` `[patch]` B3 the guard detects and closes, it does not prevent — real gap in the header; comment added to `cdp.mjs`.
  - `[low]` `[reject]` B4 the command filter is a deny-list — the contract of the ticket fixes the rule set (no `Input.*`, list for `Page.navigate`); `account-manual` is as open on the same account; an allow-list adds branches and a new design.
  - `[low]` `[reject]` B5 popups and other targets not watched; a blank `window.open()` is a violation — the limit is in the header of the contract; the blank popup fails closed and is unlikely on the pages of the list.
  - `[low]` `[patch]` B6 `Browser.close` on the page socket is not proven on a real Edge — real, and live checks are off; comment says a caller of `Cdp.open` alone must end the process itself; the helper has the spare kill (grouped with E3).
  - `[low]` `[patch]` B7 `killTree` after the child exited may meet a reused pid — the kill after the exit also ends orphaned children, so it stays; the double kill (violation, then `close()`) is the real part: the tree is ended once (grouped with E4).
  - `[low]` `[patch]` B8 a restored copy of the session may hold other pages — the copy rule is unchanged by the ticket; the selected page target is now refused when it stands outside the list (grouped with E1); other restored targets stay unwatched (limit of the mode).
  - `[low]` `[patch]` B9 the flag list is still inline in `startSession` and the dump probe — real; the plan keeps the probes' start; the comments of `cdp.mjs` now say so, and the follow-up is under Open (grouped with E13, G1).
  - `[low]` `[reject]` B10 a port file with an empty second line passes; `targetTimeoutMs` is used twice — the contract says "at least 2 lines" as `harness.ts:365-388`; the second limit belongs to the socket open, so each wait has its own limit.
  - `[low]` `[reject]` B11 types: no `.d.mts` for `service-profile.mjs`, `args` required, flat options — only `.mjs` files import the module; `npm run typecheck` is green; the flat bag is the shape of the existing `CdpOptions`.
  - `[low]` `[reject]` B12 userinfo in the address passes; `chrome-error://` is a violation — the origin rule is the contract; the error page fails closed (decision 6 in Implementation Notes).
  - `[low]` `[patch]` B13 a Polish comment in `netflix-dump-screens.mjs`; `assert.deepEqual` on a number — real; the comment is English and the check is `assert.equal`. `spawnSync` is still used in both probes (no dead import); the `cdp.pending.size` check of the stub stays (it pins that the `Browser.close` call waits for its answer).
  - `[low]` `[patch]` E1 a page that already stands outside the list when the guard starts is never checked — real; `openServiceProfile` refuses a page target outside the list for `account-read`; test with three addresses.
  - `[false]` `[reject]` E2 the spare kill waits on `cdp.closed`, so a hung Edge is never killed — the client closes the socket itself after 2000 ms (`#violate` timer), so `closed` settles.
  - `[low]` `[patch]` E3 `Browser.close` alone may leave the page running — see B6.
  - `[low]` `[patch]` E4 double kill on a stale pid — see B7; one `kill` closure with a flag.
  - `[low]` `[reject]` E5 `killTree` or `cdp.close` may throw in the cleanup — nothing in the default code throws there (`spawnSync`, `ws.close`); a try/catch adds branches for a case nobody showed.
  - `[low]` `[reject]` E6 the copy stays when the caller never calls `close()` after a violation — `close()` is the contract of the result; the doc of `openServiceProfile` says so.
  - `[false]` `[reject]` E7 Edge exits after `/json/list` and the open waits for `targetTimeoutMs` — a refused connection fails `Cdp.open` at once (`ws error`).
  - `[medium]` `[patch]` E8 the raw query in `violation.url` — see B1.
  - `[low]` `[reject]` E9 an `allowedPaths` entry with a space, non-ASCII or `..` never matches — a wrong list gives refusals, not a leak; the fix is more validation for a case that Netflix paths do not have.
  - `[false]` `[reject]` E10 `Page.enable` with a `sessionId` or a second one goes out before the gate — the contract: only `Page.enable` goes out, and only its own, without `sessionId`, opens the gate (the same as the `Fetch.enable` of `fixture`; stub test pins it).
  - `[low]` `[reject]` E11 a blank `Page.windowOpen` is a violation — see B5.
  - `[low]` `[reject]` E12 the port file parse — see B10.
  - `[low]` `[patch]` E13 the flag list of `startSession` — see B9.
  - `[low]` `[patch]` G1 the flag list "in one place" is not true for the probes, no test ties them — see B9; the probes' start is a plan decision, so the comments say what is true and the follow-up goes under Open.
  - `[low]` `[reject]` G2 (other) userinfo passes — see B12.
  - `[medium]` `[patch]` G3 (other) the raw query in `violation.url` — see B1.
  - `[low]` `[reject]` G4 (other) the title of the first test names only `account-manual` for `Input.*` — wording; the test asserts `Runtime.enable` for every mode.
  - `[low]` `[reject]` I1 "closes Edge" is shown with a fake `killTree` and a fake server only — live checks are off; the live item stays `not-applicable`.
  - `[low]` `[reject]` I2 the one rule of port 0 and the flags is defined, not yet used by the probes — plan decision (Design Notes); goes under Open.
  - `[false]` `[reject]` I3 the `location.href` test scripts the event of the server — the ticket asks for it ("fałszywy serwer CDP"); a real page is a live check.
  - `[low]` `[reject]` I4 additions beyond the text of the ticket (`origin`, `/*`, `Page.windowOpen`, the gate) — decisions of the plan (`(auto)` in Design Notes), not of this diff.

## Design Notes

- Decyzja (2026-12-06 (auto), Plan 4.12, ALDER): AD-19 mówi o „ścieżkach z listy dozwolonej”, ale nie mówi o originie ani o formie wpisu. Sama ścieżka przepuściłaby `https://evil.test/browse`, więc tryb ma też `origin`. Wpis z `/*` daje ścieżki z identyfikatorem (np. `/title/<id>`). Wartość listy dla Netflixa ustala epic-nocna-sonda-dryfu (ticket). Pytanie o zapis w AD-19 idzie do `Open` handoffu.
- Decyzja (2026-12-06 (auto)): bramka `Page.enable` w `account-read`. Bez `Page.enable` przeglądarka nie wysyła `Page.frameNavigated`, więc strażnik byłby ślepy, a `Runtime.evaluate` z `location.href` przeszedłby bez śladu. Ten sam wzór co bramka `Fetch.enable` w `fixture`.
- Decyzja (2026-12-06 (auto)): `Target.createTarget` i `Page.windowOpen`. Nowy cel jest poza strażnikiem głównej ramki, więc klient go nie otwiera, a okno otwarte przez stronę spoza listy jest naruszeniem. Okno z listy przechodzi; nawigacji w nim klient nie widzi (granica trybu, zapis w komentarzu).
- Pomocnik jest w `tools/cdp.mjs`, bo AD-23 każe trzymać listę flag sondy i pomiaru w tym pliku pod strażą testu L4. Flagi: AD-1 z `--kiosk` plus `--mute-audio` i `--disable-features=CalculateNativeWinOcclusion` (AD-23, „Przeglądarka”). Dziś pomocnika nie woła żaden kod; użyje go epic-nocna-sonda-dryfu.
- `launcher` zamiast startu przeglądarki w teście: ticket każe testować pomocnik na fałszywym serwerze CDP. Fałszywy `spawn` czyta `--user-data-dir=` z argumentów, pisze tam `DevToolsActivePort` (`<port fałszywego serwera>\n/devtools/browser/fake`) i zwraca `EventEmitter` z `pid`. `edgePath` w teście to `process.execPath` (plik istnieje).
- Sondy `netflix-*` i `netflix-dump-screens.mjs` zostają przy stałych portach (9433 i port sondy) i przy własnym starcie Edge. AD-19 wiąże regułę portu 0 także z „ręcznym zrzutem”; przeniesienie sond na pomocnik to zmiana żywego zachowania, której nie można sprawdzić przy live checks off. Idzie do `Open` jako dalsza praca.
- Szkic strażnika (wzór, nie kod do skopiowania):
  ```js
  this.on('Page.frameNavigated', ({ frame }, sessionId) => {
    if (sessionId !== undefined || frame?.parentId !== undefined) return;
    this.mainFrameId = frame.id;
    this.#watch('Page.frameNavigated', frame.url);
  });
  ```
- Czas bramki: nowy krok nie powstaje; `node --test` dostaje około 25 przypadków na fałszywym serwerze i jeden bieg robocopy na małym folderze, rząd 1-2 s. Baza `node --test "tools/*.test.mjs"`: 16,3 s na ALDER.

## Verification

**Commands:**
- `node --test tools/cdp.test.mjs` -- expected: kod 0, `fail 0`, `skipped 0`; zapis do `4.12-dev-test-<k>.log`.
- `node --test "tools/*.test.mjs"` -- expected: kod 0, `fail 0`, więcej niż 81 testów.
- `npm run contracts`, potem `npm run typecheck` w `web/` -- expected: kod 0 (typy `cdp.d.mts`).
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.12` -- expected: kod 0, `GATE PASS`; jedyny pełny bieg `dotnet test MediaStation.slnx --filter "Category!=Desktop"`, `npm test` i `npm run test:edge`; zapisać czas bramki (baza epiki 1026 s, ostatni pomiar 1093 s na 4.8).
- `git grep -n -e "EXCLUDED_DIRS = " -e "sourceProfile = join" -- tools ':(exclude)tools/osk-overlay-probe'` -- expected: trafienia tylko w `tools/service-profile.mjs`.
- `git diff --stat 45de57947e947228c7076939f317aee83de94910` -- expected: tylko `tools/cdp.mjs`, `tools/cdp.d.mts`, `tools/cdp.test.mjs`, `tools/service-profile.mjs`, `tools/netflix-probe-common.mjs`, `tools/netflix-dump-screens.mjs` i ten plan.

**Live (not-applicable: live checks off):**
- Start Edge na kopii profilu serwisu przez `openServiceProfile` w trybie `account-read` i `account-manual`, port z `DevToolsActivePort`, zamknięcie Edge przy adresie spoza listy: `not-applicable`, powód `live checks off` (etap weryfikacji też wyłączony).
- Sondy `netflix-*` i `netflix-dump-screens.mjs` na koncie po przeniesieniu kopii profilu: `not-applicable`, powód `live checks off`; dowód zastępczy to test równości `robocopyArguments` i test `copyServiceProfile` na folderach tymczasowych.

**Plan run record (Plan 4.12, ALDER, commit `45de57947e947228c7076939f317aee83de94910`):**
- `node --test "tools/*.test.mjs"` przed `npm ci`: kod 1, 16,3 s; czerwone: `a renamed selector in a fixture gives a red result: the tracer case fails on the screen`, `the same copy without the change is green`, `a folder without a file with probe: true gives 0 executed cases on every probe file` (`tools/l3-mutation.test.mjs`: świeży worktree bez `web/node_modules` i bez `host-literals.json`). Log: `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.12-plan-test-1.log`.
- `npm ci` i `npm run contracts` w `web/`: kod 0 i kod 0.
- `node --test "tools/*.test.mjs"` po nich: kod 0, 16,3 s, `tests 81`, `pass 81`, `fail 0`, `skipped 0`. Log: `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.12-plan-test-2.log`. Brak czerwonych testów.

**Dev run record (Dev 4.12, ALDER, 2026-12-06):** kod w commitach `226bf263f20eb86bfc1b4145f3ed09041e10b4b4` (wdrożenie) i `8b044cca6c15184a963db6a9fa13795ef105b07e` (poprawki recenzji); poniższe biegi 4-6 na tym drugim.
- `node --test tools/cdp.test.mjs` na `226bf263`: kod 0, `tests 55`, `pass 55`, `fail 0`, `skipped 0`. Log: `C:UserspiecAppDataLocalTempmediastation-briefs.12-dev-test-1.log`. Po poprawkach recenzji kod 0, `tests 57`, `pass 57` (dwa biegi pod rząd).
- `node --test "tools/*.test.mjs"` na `226bf263`: kod 0, `tests 110`, `fail 0`, `skipped 0`, 16,2 s. Log: `C:UserspiecAppDataLocalTempmediastation-briefs.12-dev-test-2.log`.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.12` na `226bf263`: przerwany celowo po kroku 8 (`npm-test-edge`), wszystkie kroki do tego miejsca `PASS`; przerwany, bo recenzja kazała zmienić kod, więc bieg nie dałby dowodu dla końcowego kodu. Log: `C:UserspiecAppDataLocalTempmediastation-briefs.12-dev-test-3.log`. Brak czerwonych testów.
- `node --test "tools/*.test.mjs"` na `8b044cca`: kod 0, `tests 112`, `pass 112`, `fail 0`, `skipped 0`, 16,2 s (baza 81). Log: `C:UserspiecAppDataLocalTempmediastation-briefs.12-dev-test-4.log`. `npm run contracts` kod 0, `npm run typecheck` w `web/` kod 0.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.12` na `8b044cca`: kod 0, `GATE PASS`, 1087 s (baza epiki 1026 s, ostatni pomiar 1093 s na 4.8). `dotnet-test` z `--filter "Category!=Desktop"`, `DOTNET passed=6299 failed=0 skipped=0 desktopExcluded=110`; `RUNNER node passed=112 failed=0 skipped=0`, `RUNNER vitest-edge passed=22 failed=0 skipped=0`, `RUNNER vitest passed=2476`, `RUNNER selftest passed=5120`. Log: `C:UserspiecAppDataLocalTempmediastation-briefs.12-dev-test-5.log`. Brak czerwonych testów.
- `git grep -n -e "EXCLUDED_DIRS = " -e "sourceProfile = join" -- tools ':(exclude)tools/osk-overlay-probe'`: trafienia tylko w `tools/service-profile.mjs`.
- `git diff --stat 45de57947e947228c7076939f317aee83de94910`: `tools/cdp.mjs`, `tools/cdp.d.mts`, `tools/cdp.test.mjs`, `tools/service-profile.mjs`, `tools/netflix-probe-common.mjs`, `tools/netflix-dump-screens.mjs` i ten plan.
- Wiersze macierzy I/O: nawigacja z listy i spoza listy, `location.href`, `history.pushState`, ramka podrzędna i inna sesja, okno spoza listy, przed bramką, pomocnik w `fixture`, droga dobra, Edge wychodzi przed plikiem portu: każdy ma przypadek w `tools/cdp.test.mjs` i każdy przeszedł w biegach 4 i 6.
- Live (not-applicable: live checks off): oba punkty `not-applicable`, powód `live checks off`, etap weryfikacji wyłączony.

## Auto Run Result

### Etap plan (bmad-build-auto, route `full`, „Halt after planning”), ALDER, 2026-12-06

- Status: `ready-for-dev`. Plan spełnia standard Ready for Development; bramka planu sprawdzona po zapisie.
- Baza: `45de57947e947228c7076939f317aee83de94910` (przodek `HEAD`, sprawdzone `git merge-base --is-ancestor`). Maszyna: ALDER (`B760 Pro RS/D4`).
- Bieg bazowy: `node --test "tools/*.test.mjs"` kod 0, 81 testów (`4.12-plan-test-2.log`) po `npm ci` i `npm run contracts` w `web/`; pierwszy bieg czerwony z powodu środowiska (`4.12-plan-test-1.log`, szczegóły w `## Verification`). Kod produktu bez zmian.
- `followup_review_recommended` zostaje `false` (reguła nadpisania skilla: ustawia go tylko Finalize etapu 4).
- Decyzje `(auto)` w `## Design Notes`: `origin` i wpis `/*` listy `account-read`, bramka `Page.enable`, `Target.createTarget` i `Page.windowOpen`, pomocnik w `tools/cdp.mjs` (AD-23), sondy `netflix-*` bez zmiany startu.

### Etap dev (bmad-build-auto, route `full`), ALDER, 2026-12-06

- Status: `built`. `followup_review_recommended: false`: jedna poprawka `medium` (adres z query w `violation.url`), reszta `low`.
- Zmiana: tryb `account-read` w `tools/cdp.mjs` (opcje, bramka `Page.enable`, strażnik, `violation`), `accountReadAllows`, `SERVICE_EDGE_FLAGS`, `serviceEdgeArguments`, `openServiceProfile`; nowy `tools/service-profile.mjs` z kopią profilu przeniesioną bez zmiany zachowania; sondy `netflix-*` i `netflix-dump-screens.mjs` używają `copyServiceProfile`; typy w `tools/cdp.d.mts`; `tools/cdp.test.mjs` z 26 do 57 przypadków.
- Pliki: `tools/cdp.mjs` (klient, tryb, pomocnik), `tools/cdp.d.mts` (typy), `tools/cdp.test.mjs` (testy), `tools/service-profile.mjs` (kopia profilu), `tools/netflix-probe-common.mjs` i `tools/netflix-dump-screens.mjs` (import i `copyServiceProfile`).
- Recenzja (4 soczewki, 34 wiersze): poprawki: 8 wpisów z 15 wierszy (jedna `medium`: `violation.url` bez query; `low`: tylko schemat dla adresu bez originu, komentarze nagłówka o „wykrywa i zamyka” i o braku dowodu `Browser.close` na żywym Edge, jedno zabicie drzewa, odmowa strony poza listą przy starcie pomocnika, komentarze o liście flag sond, angielski komentarz i `assert.equal`), odroczone 0 (nowy wpis DW nie powstał), odrzucone 19 wierszy (4 `false`, 15 `low`) z powodami w `## Review Triage Log`, w tym 4 `false`.
- Weryfikacja: biegi 1-6 w `## Verification`; bramka `GATE PASS` na `8b044cca`.
- Ryzyka resztkowe: `Browser.close` na gnieździe strony i zabicie drzewa nie były sprawdzone na żywym Edge (live checks off); `allowedPaths` z kodowanymi znakami nie zadziała (odmowa, nie wyciek); restore sesji w kopii nie jest kontrolowany poza wybranym celem strony.
- Open (dla Ticket Leada): (1) AD-19 nie mówi o originie ani o formie wpisu listy (`origin`, wpis `/*`, decyzja `(auto)` w Design Notes): trzeba uzupełnić zapis w AD-19. (2) Sondy `netflix-*` i `netflix-dump-screens.mjs` zostają przy stałych portach, własnym starcie Edge i własnej liście flag (te same flagi co `SERVICE_EDGE_FLAGS`): przeniesienie na pomocnik i port 0 to praca epic-nocna-sonda-dryfu. (3) Sesje: żadnej nie uruchomiono poza czterema soczewkami recenzji (blind-hunter, edge-case-hunter, verification-gap, intent-alignment).
