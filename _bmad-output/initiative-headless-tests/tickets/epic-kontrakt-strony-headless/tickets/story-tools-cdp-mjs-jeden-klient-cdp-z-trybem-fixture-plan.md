---
title: 'tools/cdp.mjs: jeden klient CDP z trybem fixture'
type: refactor
ticket: '2'
created: '2026-12-06'
status: ready-for-dev
baseline_revision: 'c0290e9e05bb0130d8d603db42bde1f770b34b8e'
route: full
route_source: pinned
risk: medium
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

**Problem:** Klient `Cdp` stoi w `tools/netflix-probe-common.mjs` i ma jedną regułę dla wszystkich (bez `Runtime.enable`, bez `Input.*`). AD-19 wymaga jednego modułu `tools/cdp.mjs` z obowiązkowym trybem, a harness L3 (ticket 3) potrzebuje trybu `fixture`, który nie wypuszcza żadnego żądania strony przed `Fetch.enable` ze wzorcem `*`.

**Approach:** Przenieść klienta do `tools/cdp.mjs` z deklaracją typów obok, dodać obowiązkowy tryb (`fixture`, `account-manual`) z regułami AD-19, przepiąć wszystkie importy na nowy moduł z trybem `account-manual` i dodać test L4 `tools/cdp.test.mjs` z fałszywym serwerem WebSocket.

## Boundaries & Constraints

**Always:**
- Klient zawsze odrzuca `Runtime.enable`, w każdym trybie i dla każdej sesji (`sessionId` lub bez).
- Tryb to obowiązkowy argument `Cdp.open(url, mode, options)` i `new Cdp(ws, mode, options)`. Lista trybów: `fixture`, `account-manual`. Brak trybu, tryb spoza listy (także `account-read` przed ticketem 12) to błąd przed otwarciem gniazda.
- `account-manual` zachowuje dzisiejsze reguły: odrzuca `Runtime.enable` i każde `Input.*`; reszta jak dziś.
- `fixture`: dopóki brama jest zamknięta, klient przyjmuje tylko `Fetch.enable` z poprawnym wzorcem (patrz tabela). Brama otwiera się, gdy `Fetch.enable` z poprawnym wzorcem wysłane bez `sessionId` dostanie odpowiedź bez błędu. Potem `Input.dispatchKeyEvent` tylko z `params.code` z listy `options.trustedKeys`; inne `Input.*` odrzucone.
- Polecenie odrzucone nie wysyła ramki: rzuca synchronicznie (`throw` w `send`, jak dzisiejszy strażnik), więc serwer nie widzi ramki.
- Sondy, zrzut ekranów i `probe-slow-netflix.mjs` robią na koncie to samo co dziś: jedyna zmiana to import i argument `'account-manual'`.
- Bez nowej zależności npm (AD-19: wbudowany `WebSocket` Node 24). Fałszywy serwer w teście to `node:http` + `node:crypto`.

**Never:**
- Tryb `account-read`, lista ścieżek, nasłuch `Page.frameNavigated` (ticket 12). Funkcja wyboru celu `page` (ticket 3). Harness L3, `host-literals.json` (tickety 1, 3).
- Migracja `tools/osk-overlay-probe/run.mjs` (własny klient, wysyła `Input.insertText`; DW-213, DW-225, poza tym ticketem).
- Re-eksport `Cdp` z `netflix-probe-common.mjs`: jedno źródło, każdy konsument importuje z `./cdp.mjs`.
- Żywe biegi sond `netflix-*`, `probe-slow-netflix.mjs`, `netflix-dump-screens.mjs`, Edge z oknem, konto Netflix.
- Zmiana wpisu DW-410 (budżet bramki) i tekstu starszych wpisów DW.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Brak trybu | `Cdp.open(url)`, `new Cdp(ws)` | brak połączenia; serwer nie dostaje połączenia | `open` zwraca odrzucony promise, konstruktor rzuca `Error` z listą trybów |
| Tryb spoza listy | `'bogus'`, `'account-read'`, `''` | jak wyżej | jak wyżej |
| `trustedKeys` w `account-manual` albo nie tablica napisów w `fixture` | `new Cdp(ws, 'account-manual', { trustedKeys: [...] })`, `{ trustedKeys: 'Space' }` | brak klienta | konstruktor rzuca |
| `Runtime.enable` | każdy tryb, z `sessionId` i bez, także w `fixture` po otwarciu bramy | brak ramki | `send` rzuca (komunikat z `AD-1`) |
| `Input.*` w `account-manual` | `Input.dispatchKeyEvent`, `Input.insertText` | brak ramki | `send` rzuca |
| `account-manual` zwykłe polecenie | `Page.navigate`, `Network.clearBrowserCookies` | ramka wysłana, odpowiedź rozwiązuje promise | jak dziś |
| `fixture` przed `Fetch.enable` | `Page.navigate`, `Page.enable` jako pierwsze polecenie | brak ramki | `send` rzuca |
| `fixture` w czasie oczekiwania na odpowiedź `Fetch.enable` | `Page.navigate` przed odpowiedzią | brak ramki | `send` rzuca |
| `fixture` happy path | `Fetch.enable {patterns:[{urlPattern:'*'}]}` → odpowiedź OK → `Page.navigate` | obie ramki wysłane, `navigate` rozwiązany | brak |
| `fixture` błędny wzorzec | `Fetch.enable` bez `patterns`, bez wpisu `urlPattern:'*'`, wpis `'*'` z `resourceType` albo z `requestStage:'Response'` | brak ramki | `send` rzuca (brama i po otwarciu: zmiana wzorców też odrzucona) |
| `fixture` odpowiedź błędu na `Fetch.enable` | serwer odpowiada `error` | promise odrzucony, brama zostaje zamknięta | następne `Page.navigate` rzuca |
| `fixture` `Fetch.enable` z `sessionId` | brama zamknięta | ramka wysłana, ale brama się nie otwiera | następne polecenie inne niż `Fetch.enable` rzuca |
| `fixture` `Fetch.disable` | każdy stan | brak ramki | `send` rzuca |
| `fixture` klawisz | `Input.dispatchKeyEvent {code:'Space'}` przy `trustedKeys:['Space']` po otwarciu bramy | ramka wysłana | brak |
| `fixture` klawisz spoza listy | `code:'Backspace'`, brak `trustedKeys`, `Input.dispatchMouseEvent`, `Input.insertText` | brak ramki | `send` rzuca |

</intent-contract>

## Code Map

- `tools/netflix-probe-common.mjs:147-232` -- sekcja `// ── CDP` i klasa `Cdp` (`open`, konstruktor, `on`, `send` z `sessionId`/`timeoutMs`, `evaluate`, `close`, `closed`). Przenieść całość do `tools/cdp.mjs` bez zmiany zachowania poza trybem. Linia 195 to dzisiejszy strażnik. Komentarz nagłówka (linie 1-5: „the raw CDP client”) poprawić.
- `tools/netflix-probe-common.mjs:349` -- `startSession`: `Cdp.open(target.webSocketDebuggerUrl)` → dodać `'account-manual'` (AD-19: pomocnik kopii profilu zwraca tylko `account-read` albo `account-manual`). `read`, `waitFor`, `openBrowse` używają tylko `cdp.evaluate`/`cdp.send`: bez zmian.
- `tools/netflix-dump-screens.mjs:19` (import `Cdp`) i `:217` (`Cdp.open`) -- import z `./cdp.mjs`, tryb `'account-manual'`. Wysyła `Page.*`, `Network.clearBrowserCookies`: dozwolone w `account-manual`.
- `tools/probe-slow-netflix.mjs:3` (komentarz), `:43` (import), `:284` (`Cdp.open(url)` w `openCdp`) -- import z `./cdp.mjs`, tryb `'account-manual'`. Klient na przeglądarce kiosku przez `--port`, `Target.*` z `sessionId`: dozwolone.
- `tools/netflix-watch-bar-probe.mjs`, `tools/netflix-watch-panel-probe.mjs` -- nie importują `Cdp` (używają `startSession`): bez zmian.
- `tools/netflix-probe-common.test.mjs:10` (import `Cdp`) i `:370-447` (`fakeSocket` i 5 testów `Cdp`) -- przenieść testy do `tools/cdp.test.mjs` z trybem; usunąć `Cdp` z importu.
- `tools/probe-slow-netflix.test.mjs` -- wstrzykuje własny `openCdp`; nie importuje `Cdp`. Bez zmian, ma zostać zielony.
- `tools/run-all-check-selftests.ps1:148` -- bramka (krok `selftests`) bierze każdy `tools/*.test.mjs` sama; nowy plik wchodzi bez zmiany skryptu. Inwentarz `node.jsonl` dostaje nowe nazwy testów; `tools/coverage-map.json` nie wskazuje testów `Cdp`, więc przeniesienie nie psuje mapy.
- `web/tsconfig.json` -- `moduleResolution: bundler`, TypeScript 6.0.3. Sprawdzone na ALDER: import `../tools/cdp.mjs` nie widzi `cdp.d.ts` (TS7016), widzi `cdp.d.mts`.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.TrustedKeys.cs:21-35` -- nazwy kluczy części strony (`Space`, `ArrowLeft`, `ArrowRight`) to też ich `code`; `OskKeys` (`Backspace`) to nie część strony. Tylko do odczytu.
- Nie zmieniać: `tools/osk-overlay-probe/run.mjs`, `spike/`, `tools/run-gates.ps1`, `tools/coverage-map.json`, kod C#.

## Tasks & Acceptance

**Execution:**
- [ ] `tools/cdp.mjs` -- nowy moduł: klasa `Cdp` przeniesiona z `netflix-probe-common.mjs` i eksport `CDP_MODES` (`['fixture', 'account-manual']`). Konstruktor `(ws, mode, options = {})` sprawdza tryb i opcje przed czymkolwiek; `static open(url, mode, options)` sprawdza je przed `new WebSocket` i wtedy zwraca odrzucony promise. `send` sprawdza regułę trybu przed `readyState` i przed nadaniem `id`; w `fixture` śledzi stan bramy (zamknięta / czeka na `id` odpowiedzi / otwarta). Komentarz nad klasą opisuje tryby, AD-19 i to, że `account-read` dochodzi w tickecie 12. -- jedno źródło klienta (AD-19, DW-213).
- [ ] `tools/cdp.d.mts` -- deklaracje: `CdpMode = 'fixture' | 'account-manual'`, `CdpOptions { trustedKeys?: readonly string[] }`, `CdpSocket` (minimalny interfejs: `readyState`, `send`, `close`, `addEventListener`), klasa `Cdp` (`open`, konstruktor, `on`, `send` z `{ sessionId?, timeoutMs? }`, `evaluate`, `close`, `closed: Promise<void>`), `CDP_MODES`. Bez odwołań do typów DOM ani `@types/node`. -- typy dla `web/` (ticket 3); nazwa `.d.mts`, bo TS nie czyta `.d.ts` dla modułu `.mjs` (Design Notes).
- [ ] `tools/netflix-probe-common.mjs` -- usunąć klasę i sekcję CDP; `import { Cdp } from './cdp.mjs'`; `startSession` z `'account-manual'`; poprawić komentarz nagłówka. -- verify (3).
- [ ] `tools/netflix-dump-screens.mjs`, `tools/probe-slow-netflix.mjs` -- import `Cdp` z `./cdp.mjs`, `Cdp.open(..., 'account-manual')`, komentarz linii 3 `probe-slow-netflix.mjs` wskazuje `cdp.mjs`. -- sondy działają jak dziś.
- [ ] `tools/netflix-probe-common.test.mjs` -- usunąć `Cdp` z importu i blok `:370-447`. -- testy klienta mają jeden dom.
- [ ] `tools/cdp.test.mjs` -- (a) przeniesione 5 testów `fakeSocket` (z trybem `account-manual`; test strażnika rozszerzony na oba tryby); (b) fałszywy serwer WebSocket w pliku testu: `http.createServer` na `127.0.0.1:0`, obsługa `upgrade` (nagłówek `Sec-WebSocket-Accept` z SHA-1), odczyt maskowanych ramek tekstowych klienta (długość 7-bit i 16-bit), wysyłka niemaskowanych ramek tekstowych, zapis każdego odebranego polecenia, odpowiedź `{ id, result: {} }` albo `{ id, error }` dla metod wskazanych przez test, licznik połączeń; zamknięcie serwera w `after`/`finally`; (c) przypadki z I/O Matrix przez prawdziwe `Cdp.open` na tym serwerze: każdy z dwóch trybów łączy się i dostaje odpowiedź, każdy przypadek ujemny sprawdza wyjątek i brak ramki po stronie serwera (dla braku trybu: zero połączeń). -- verify (1).

**Acceptance Criteria:**
- Given `tools/cdp.test.mjs`, when biegnie `node --test tools/cdp.test.mjs`, then wynik jest zielony i raport zawiera przypadki: brak trybu, tryb spoza listy (`account-read`), `Runtime.enable` w obu trybach, `Input.dispatchKeyEvent` w `account-manual`, polecenie w `fixture` przed `Fetch.enable`, happy path każdego trybu przez fałszywy serwer.
- Given gałąź z całą zmianą, when biegnie `node --test tools/*.test.mjs`, then wynik jest zielony, a pliki `netflix-probe-common.test.mjs` i `probe-slow-netflix.test.mjs` mają razem 39 testów (44 w biegu bazowym minus 5 przeniesionych do `cdp.test.mjs`), wszystkie zielone.
- Given gałąź z całą zmianą, when biegnie `grep -n "class Cdp" tools/netflix-probe-common.mjs`, then nie ma trafień, a `grep -n "export class Cdp" tools/cdp.mjs` ma jedno.
- Given gałąź z całą zmianą, when `grep -rn "Cdp.open(" tools/*.mjs` (poza `cdp.mjs` i `cdp.test.mjs`), then każde wywołanie ma drugi argument `'account-manual'`, i `grep -rn "netflix-probe-common.mjs'" tools/*.mjs` nie pokazuje importu `Cdp`.
- Given plik `.ts` poza repo, który importuje `<repo>/tools/cdp.mjs` przez ścieżkę absolutną, when `tsc` z `web/node_modules` biegnie z opcjami `web/tsconfig.json` (`strict`, `moduleResolution bundler`), then `Cdp.open(url, 'fixture', { trustedKeys: ['Space'] })` daje kod 0, a `Cdp.open(url, 'bogus')` i `Cdp.open(url)` dają błąd typu.
- Given gałąź z całą zmianą na ALDER, when biegnie bramka `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.2`, then raport ma `GATE PASS` (w tym `PASS dotnet-test` z filtrem `Category!=Desktop` i `PASS selftests` z nowym plikiem w `node --test`).

## Implementation Notes

Stan bazowy (plan, ALDER, `c0290e9e05bb0130d8d603db42bde1f770b34b8e`): `node --test tools/*.test.mjs` → kod 0, 44 testy, 44 pass, 0 fail, 0 skip; całe wyjście: `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.2-plan-test-1.log`. Brak czerwonych testów.

## Plan Change Log

## Review Triage Log

## Design Notes

- Decision (2026-12-06 (auto), Plan 4.2, ALDER): plik typów to `tools/cdp.d.mts`, nie `tools/cdp.d.ts` z tekstu ticketu i AD-19. Pomiar: TypeScript 6.0.3 z `moduleResolution: bundler` dla `import ... from '../tools/cdp.mjs'` szuka `cdp.d.mts`; z samym `cdp.d.ts` daje TS7016 (kod 2), z `cdp.d.mts` kod 0. Cel ticketu („typy dla `web/` obok modułu”) wybiera `.d.mts`.
- Decision (2026-12-06 (auto), Plan 4.2): lista zaufanych klawiszy to `options.trustedKeys`, tablica nazw klawiszy części strony (jak klucze `TrustedKeys` hosta: `Space`, `ArrowLeft`, `ArrowRight`). Klient porównuje ją z `params.code` polecenia `Input.dispatchKeyEvent`; dla każdego klawisza strony nazwa = `code`. Ticket 3 bierze nazwy z `trustedPageKeys` w `host-literals.json` (ticket 1). Brak listy w `fixture` = żaden klawisz.
- Decision (2026-12-06 (auto), Plan 4.2): brama `fixture` jest jedna na klienta i otwiera ją tylko `Fetch.enable` bez `sessionId` (cel klienta, czyli strona, którą wybiera ticket 3). Poprawny wzorzec: `patterns` ma wpis `{ urlPattern: '*' }` bez `resourceType` (każdy typ zasobu, AD-19) i z `requestStage` pustym albo `'Request'` (z `'Response'` żądanie wychodzi przed pauzą). Każde `Fetch.enable` w `fixture` musi mieć taki wzorzec, a `Fetch.disable` jest odrzucone, bo oba otworzyłyby ruch po bramie.
- Odrzucenie to synchroniczny `throw` w `send`, jak dziś (testy `assert.throws`). `Cdp.open` z błędnym trybem zwraca odrzucony promise, bo wołający i tak robią `await`.
- Szkic sprawdzenia w `send`:
  ```js
  if (method === 'Runtime.enable') throw new Error('AD-1: Runtime.enable is never sent');
  if (this.mode === 'account-manual' && method.startsWith('Input.')) throw new Error('AD-19: account-manual sends no Input.*');
  if (this.mode === 'fixture') this.#checkFixture(method, params, sessionId); // gate, patterns, trusted keys
  ```

## Verification

**Commands:**
- `node --test tools/cdp.test.mjs` -- expected: kod 0, `fail 0`, `skipped 0`, przypadki z AC 1.
- `node --test tools/*.test.mjs` -- expected: kod 0, `fail 0`, `skipped 0`, `todo 0`.
- `grep -n "class Cdp" tools/netflix-probe-common.mjs` -- expected: brak trafień (kod 1); `grep -n "export class Cdp" tools/cdp.mjs` -- jedno trafienie.
- `grep -rn "Cdp.open(" tools/*.mjs` -- expected: poza `cdp.mjs` i `cdp.test.mjs` każde wywołanie z `'account-manual'`.
- `npm ci` w `web/` (gdy brak `web/node_modules`), potem sprawdzenie typów z AC 5: plik tymczasowy w `%TEMP%` i `node web/node_modules/typescript/bin/tsc --noEmit --strict --target es2022 --module esnext --moduleResolution bundler --skipLibCheck <plik>` -- expected: kod 0 dla poprawnego wywołania, błąd typu (kod 2) dla `'bogus'` i braku trybu.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.2` -- expected: `GATE PASS`, kod 0; bramka sama biegnie `dotnet test MediaStation.slnx --filter "Category!=Desktop"` raz (krok `dotnet-test`), więc osobnego `dotnet test` nie ma. Zapisać czas biegu, linie `RUNNER node` i `DOTNET`.
- Każdy pełny bieg testów: całe wyjście do pliku logu według reguły briefu etapu; ścieżkę i nazwę każdego czerwonego testu zapisać w planie, z kodem wyjścia i commitem.

**Live (not-applicable: live checks off):**
- Sondy `netflix-watch-bar-probe.mjs`, `netflix-watch-panel-probe.mjs`, `netflix-dump-screens.mjs` i `probe-slow-netflix.mjs` na koncie Netflix po zmianie importu: `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: ready-for-dev. Etap planu (bmad-build-auto, route `full`, „Halt after planning”), ran on ALDER (B760 Pro RS/D4), baza `c0290e9e05bb0130d8d603db42bde1f770b34b8e`. Kod nie zmieniony. Bieg bazowy `node --test tools/*.test.mjs`: kod 0, 44/44, log `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.2-plan-test-1.log`.
