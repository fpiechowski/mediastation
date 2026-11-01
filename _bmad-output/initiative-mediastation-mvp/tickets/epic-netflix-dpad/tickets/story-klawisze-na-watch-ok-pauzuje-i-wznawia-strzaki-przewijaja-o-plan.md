---
title: 'Klawisze na `/watch`: OK pauzuje i wznawia, strzałki przewijają o 10 s'
type: 'feature'
ticket: '13'
created: '2026-10-31'
status: done
baseline_revision: 'cc8f832836cd7e18eea035dcdf1d4b338fea65cf'
route: 'full'
route_source: 'auto'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter','edge-case-hunter','verification-gap','intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: ['oversized']
deferred:
  - summary: >-
      Jeden przebieg kontroli z siedmiu przerwał się w kroku 13b bez `pageScreen browse` w 8 s po Back na `/title`, a przyczyna jest nieznana.
    evidence: |-
      `netflix-dpad-evidence-20261031-223315`, pusta lista ekranów. Krok 13 się nie zmienił, a kolejne przebiegi przeszły. Rozstrzygnie kolejne wystąpienie z logiem aplikacji albo Back na karcie przy odbiorze na UM760.
    location: >-
      tools/check-netflix-dpad.ps1, krok 13b
    severity: medium (unverified)
  - summary: >-
      OK na `play-button` karty tytułu z `progress-card` uruchomiło odcinek od 0, a wejście adresem `/watch/<jbv>` wznawia od zapisanej pozycji.
    evidence: |-
      Jeden przebieg, `netflix-dpad-evidence-20261101-000340`, `watch-keys-a` `t: 0`. Nie wiadomo, czy odcinek miał wcześniej zapisaną pozycję, ani czy to zachowanie Netflixa, czy skutek wcześniejszego kroku kontroli. Rozstrzygnie pilot przy odbiorze: tytuł w trakcie, OK na `play-button`, start od zapisanej pozycji. Gdyby startował od 0, produkt traciłby pozycję na głównej ścieżce.
    location: >-
      web/page/drivers/netflix/driver.ts, OK w modalu
    severity: medium (unverified)
  - summary: >-
      Przebieg kontroli przez północ UTC oblewa krok wybudzenia, bo `Get-RunEntries` czyta tylko najnowszy plik logu.
    evidence: |-
      `netflix-dpad-evidence-20261031-235855`: `no cdpReconnected`, choć wpis jest w `mediastation-2026-11-01.jsonl` o 00:00:24, a start procesu w pliku z poprzedniego dnia. Kod sprzed tego ticketu. Fałszywy FAIL raz na dobę przez ok. 8 min.
    location: >-
      tools/check-netflix-dpad.ps1, Get-RunEntries
    severity: low
---

<intent-contract>

## Intent

**Problem:** Na `/watch` pilot nic nie robi: `action` nie ma tam gałęzi w driverze, a w `src` nie ma żadnego `Input.dispatchKeyEvent`. Nie da się z pilota zapauzować ani przewinąć.

**Approach:** Driver na `watch` zamienia `ok`, `left`, `right` na prośbę `trustedKey` do hosta, a host wykonuje przez CDP tylko klawisze z zamkniętej listy (`Space`, `ArrowLeft`, `ArrowRight`), bo strona jest cudza i sama może wołać binding. Maszyna planowania: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`).

## Boundaries & Constraints

**Always:**
- Każdy `trustedKey` spoza listy jest odrzucony i zalogowany, bez wysyłki CDP. Wartość `key` spoza listy nie trafia do logu, bo pochodzi ze strony.
- Lista jest zamknięta i porównywana dokładnie (`Ordinal`). Jedno źródło listy, w hoście.
- Jeden `trustedKey` to para `keyDown` + `keyUp`, a pary nie przeplatają się także przy trzymanej strzałce, nawet gdy odpowiedzi CDP się spóźniają.
- Trzymana strzałka przewija kolejno: każda `action` (`press` i `repeat`) to jeden `trustedKey`. `ok` idzie tylko z `press`, co już zapewnia `PageKeyOf`.
- Host nie czeka na odpowiedź CDP w callbacku zdarzeń, bo biegnie on na pętli odbioru tej samej sesji (`CdpSession`).
- `PageTrustedKey` to rekord Core ze schematem i typem TS (AD-16). Payload czyta `ContractJson.ReadOptions`. `id` koperty musi być `null`.
- Driver woła tylko `DriverApi.trustedKey`, bez bindingu i CDP (AD-6). Mapowanie klawiszy na akcje żyje w driverze.
- Żywa kontrola: kopia profilu i instalacji, czeka na `foreground.lock`, sprząta w `finally`, a `/watch` wyłącznie na tytule z `progress-card`. Przewinięcia wracają w sumie do punktu wyjścia, żeby nie przesuwać pozycji konta.

**Never:**
- `Runtime.enable`, nowa metoda CDP, nowy global na stronie, `SW_HIDE`.
- Sterowanie odtwarzaczem przez `video.play()`, `video.pause()`, `video.currentTime` ani kliki w kontrolki odtwarzacza. Selektory Netflixa poza `web/page/drivers/netflix/`.
- `Escape`, `f`, `Enter`, `m`, litery i modyfikatory na liście, nawet jako „przyda się później”.
- Pomijanie czołówki i następny odcinek (wpis 14), `pause` przy opuszczeniu (wpis 17), `resume`, fakt `playback` (kolejne wpisy), pełny ekran.
- Bufor, ponawianie albo Event do Orchestratora dla `trustedKey`. Zmiany `InputPolicy` i `Orchestrator`.
- Zmiany plików ticketów i `deferred-work.md`. Oznaczanie ticketu jako `done`.

## I/O & Edge-Case Matrix

| Scenariusz | Stan / wejście | Oczekiwane | Obsługa błędów |
|---|---|---|---|
| OK na `watch` | `action ok`, `WATCH_VIEW` w DOM | Jeden `trustedKey {key: Space}`, 0 klików, ring bez zmian | Brak |
| Strzałka na `watch` | `action left` / `right` | Jeden `trustedKey {key: ArrowLeft}` / `{key: ArrowRight}` | Brak |
| Trzymana strzałka | N kolejnych `action right` | N `trustedKey`, po jednym na `action` | Brak |
| Góra i dół na `watch` | `action up` / `down` | 0 `trustedKey`, 0 ruchu ringu, 0 klików | Brak |
| `/watch` przed `WATCH_VIEW` | Adres `/watch/1`, `recognizeScreen` `null`, `reported` nie `error` ani `limit` | Żaden klawisz nic nie robi: 0 `trustedKey`, 0 ruchu ringu | Brak |
| `limit`, `error` na `/watch` | Fixture błędu albo `reported` `error` | Jak dotąd: ring na głównej akcji, OK ją klika, 0 `trustedKey` | Brak |
| Inne ekrany | `browse`, `modal`, `title`, `search`, `profiles` | Jak dotąd, 0 `trustedKey` | Brak |
| Usługa bez drivera | `action` | Jak dotąd, 0 `trustedKey` | Brak |
| Klawisz z listy | `Space`, `ArrowLeft`, `ArrowRight` | Dwa `Input.dispatchKeyEvent` z parametrami z Design Notes, `trustedKeyDispatched {appId, key}` | Brak |
| Klawisz spoza listy | `Escape`, `f`, `Enter`, `ArrowUp`, `space`, ` `, pusty, 1000 znaków | 0 wysyłek CDP, Warn `trustedKeyRejected {appId, reason: notAllowed}`, wartość nie w logu | Brak |
| Zła koperta | `id` niepuste, payload bez `key`, `key` nie string, `key: null` | `pageMessageRejected {reason}` (`id`, `payload`), 0 wysyłek | Brak |
| Dwa klawisze szybko po sobie | Odpowiedzi CDP wstrzymane | Kolejność wysyłki: down, up, down, up | Brak |
| Brak kanału | `session.Channel` `null` | Warn `trustedKeyDropped {appId, key, reason: noChannel}`, bez bufora | Brak |
| Błąd CDP | Odpowiedź z `error` albo zamknięta sesja | Warn `trustedKeyDropped {appId, key, reason: sendFailed}`, treść błędu poza logiem, pętla odbioru żyje | Brak |
| Zdarzenie starej sesji | `bindingCalled` z podmienionej sesji | Nic (`IsCurrent`) | Brak |
| Odpowiedź na czekanie po reloadzie | `trustedKey` przy czekaniu po reloadzie | Nie kończy czekania (bez `PageAnswered`), jak `screen` | Brak |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Contracts/PageMessages.cs` -- `TrustedKeyType`, `Parse` (`:89-111`, kolejność powodów bez zmian), `ReadBackResult:154` jako wzór odczytu, nowy rekord `PageTrustedKey(string Key)`, pole `TrustedKey` w `PageMessageResult:257`. `ContractJson.cs:113,121` -- eksport schematu.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.TrustedKeys.cs` (nowy) -- lista i wysyłka, według Design Notes. `BrowserHost.PageMessages.cs:99-115` -- wzór gałęzi `screen` i `backResult` w `OnBindingCalled`. `BrowserHost.Transport.cs:75-109` -- wzór odczytu `session.Channel` i powodów, bez zmian w tym pliku. `CdpSession.cs:101` -- `_sendGate`, kolejność wysyłki. Bez zmian `CdpSession.ForbiddenMethods`.
- `web/page/runtime/driver.ts` -- `DriverApi.trustedKey`. `web/page/runtime/runtime.ts:60-71` -- `api`, `bridge.send`. Fałszywe `DriverApi` w `web/page/runtime/*.test.ts` dostają pole, bo inaczej typecheck odpada. `web/contracts/generated/*` jest git-ignored i powstaje z `npm run contracts:generate`.
- `web/page/drivers/netflix/driver.ts:233` -- `onAction`, nowa gałąź po `soleTargets`, przed `modal`. `:331-335` -- rozpoznanie ekranu w `onBack` wydzielić do wspólnego helpera. `:40` -- `WATCH_VIEW`. `:1-5`, `:360` -- komentarze „należy do wpisu 13” do poprawy. `raw-keys.ts:19-29` -- tylko do odczytu: `passesRawKeys` przepuszcza zaufane klawisze na `/watch`, a poza nim połyka.
- Wzory testów: `web/page/drivers/netflix/back.test.ts:1-40` (cały runtime na fixture), `web/page/runtime/bundle.dom.test.ts`, `tests/MediaStation.Core.Tests/BrowserHostTests.PageMessages.cs:130,250`, `BrowserHostTests.Transport.cs`, `BrowserHostTests.Support.cs:459-505` (`HoldMethod` wstrzymuje odpowiedź), `BrowserHostTests.Cdp.cs:479` (strażnik literału), `CoreMessageContractTests.cs:656,703,860`.
- `tools/check-netflix-dpad.ps1` -- nowy krok po `=== 13. back ===`. Wzory: wejście na `/watch` z `progress-card` `:1967-1994`, trzymanie `:1317-1345`, `Get-RunEntries:285`, `Invoke-PageEvaluate:429`, `Open-Address:865`, `Wait-PageScreen:880`, `Confirm-Recorder:860`, `$allowed:193`. Nagłówek `:1-105`, numeracja `14`, `15` i odwołania do nich.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md:83,172,209` -- AD-1, AD-6, AD-7. `.memlog.md` obok -- `(decision)`, `(event)`.

**Pomiary, na których plan stoi.** S6: zaufany `Input.dispatchKeyEvent` działa w odtwarzaczu Netflixa dla `Space` i strzałek. Parametry klawiszy: `spike/harness/drivers.mjs:82-123`. Powtarzanie akcji: po 400 ms co 120 ms (`input.json`, `Timing`), więc trzymanie daje ok. 8 `action`/s.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Contracts/*` -- `PageTrustedKey`, stała `trustedKey`, odczyt w `Parse`, eksport schematu. -- AD-7, AD-16.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost.TrustedKeys.cs`, `BrowserHost.PageMessages.cs` -- lista, wysyłka, wpisy logu. -- Host wykonuje i odrzuca (AD-1, AD-4).
- [x] `web/page/runtime/driver.ts`, `runtime.ts` -- `trustedKey` w `DriverApi`. -- Driver bez bindingu (AD-6).
- [x] `web/page/drivers/netflix/driver.ts` -- gałąź `watch`, wspólny helper ekranu, komentarze. -- Mapowanie należy do drivera.
- [x] `web/page/drivers/netflix/watch-keys.test.ts` (nowy), `web/page/runtime/runtime.test.ts`, `web/page/runtime/bundle.dom.test.ts` -- wiersze strony z macierzy przez cały runtime, koperta z `id: null`, artefakt bundla. -- `verify` ticketu.
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests.TrustedKeys.cs` (nowy), `CoreMessageContractTests.cs`, `BrowserHostTests.Cdp.cs` -- wiersze hosta z macierzy, dokładne parametry, lista, schemat, koperty, strażnik literału `"Input.dispatchKeyEvent"`: dokładnie jeden plik `src`. -- `verify` ticketu.
- [x] `tools/check-netflix-dpad.ps1` -- krok `watch keys` według Design Notes, nagłówek, numeracja, `$allowed`. -- Żywy dowód z `verify`.
- [x] `architecture-mediastation/architecture-mediastation.md`, `.memlog.md` -- AD-1: `Input.dispatchKeyEvent` tylko z listy; AD-6: `DriverApi.trustedKey`, reguła `watch`; AD-7: `trustedKey`, wpisy logu, pomiary. -- Spine zgodny z kodem.
- [x] Mutacje według Verification, oblane testy w Implementation Notes. -- Dowód, że testy coś pilnują.

**Acceptance Criteria:**
- Given opublikowana aplikacja na `/watch` tytułu z `progress-card`, when pilot daje OK, then `video.paused` zmienia się w obie strony, a pozycja przy pauzie stoi.
- Given ten sam ekran, when pilot daje prawo albo lewo, then `currentTime` zmienia się o ~10 s we właściwą stronę, a log ma jedno `trustedKeyDispatched` na klawisz.
- Given ten sam ekran, when pilot trzyma prawo przez ok. 1,2 s, then `currentTime` rośnie o co najmniej 3 przewinięcia, a liczba `trustedKeyDispatched` równa się liczbie `action` tego przebiegu.
- Given ten sam ekran, when pilot daje górę albo dół, then `video.paused` i pozycja bez zmian, 0 nowych `trustedKeyDispatched`, 0 ringów.
- Given ten sam ekran, when strona sama woła binding z `trustedKey {key: Escape}`, then log ma `trustedKeyRejected`, a licznik `keydown` strony się nie zmienia.
- Given brak sesji, `limit` albo brak `progress-card`, when biegnie kontrola, then niedostępny krok ma powód w dowodach, a kod wyjścia jest zgodny z nagłówkiem kontroli.
- Given `tools/check-netflix-screens.ps1`, `tools/check-browserhost-action.ps1` i `tools/check-browserhost-e2e.ps1`, when biegną po tej zmianie, then PASS.
- Given `git diff <baseline_revision> --stat`, when czytelnik go przegląda, then pliki ticketów poza tym planem, `src/MediaStation.Core/Input/`, `src/MediaStation.Core/Orchestrator/` i `web/page/runtime/focus.ts` są bez zmian.

## Implementation Notes

Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), Edge. `foreground.lock` i zadanie `MediaStation-PauseMeasure` nie istniały.

**Poza Code Map, bo inaczej się nie kompiluje:** `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj` linkuje pliki hosta po jednym, więc dostał wpis `BrowserHost.TrustedKeys.cs`. Wiersz `noChannel` testuje odbicie na świeżej `Session`: na drodze zdarzenia `IsCurrent` sprawdza to samo tuż wcześniej, więc wyścigu ze Stopem nie da się wywołać z transportu.

**Krok 14:** `Open-Address` czyta ciszę dokumentu, a klawisze odtwarzacza są tu oczekiwane, więc krok najpierw sprawdza, że `keydown` równa się liczbie `trustedKeyDispatched` tego dokumentu (22 = 22), a potem zeruje licznik na stronie.

**Mutacje (każda oblała test, kod przywrócony):**

| Mutacja | Oblane testy |
|---|---|
| `Escape` na liście | `Trusted_key_list_holds_exactly_the_keys_of_the_player`, `Key_outside_the_list_is_rejected_without_cdp_and_its_value_stays_out_of_the_log`, `Request_during_the_wait_after_a_reload_does_not_end_it` |
| Porównanie listy niewrażliwe na wielkość liter | `Key_outside_the_list_is_rejected_...` |
| `await` między `keyDown` a `keyUp` | `Pairs_do_not_interleave_with_replies_held_and_the_loop_stays_alive`, `Each_request_is_one_pair_in_order_of_arrival`, `Cdp_error_reply_is_dropped_once_...`, `Session_closing_with_the_replies_outstanding_...` |
| Wartość `key` w `trustedKeyRejected` | `Key_outside_the_list_is_rejected_...` |
| `PageAnswered` po `trustedKey` | `Request_during_the_wait_after_a_reload_does_not_end_it` |
| `Parse` przyjmuje `trustedKey` z niepustym `id` | `Bad_page_messages_are_rejected_with_a_reason`, `Bad_envelope_is_rejected_with_its_reason_and_sends_nothing` |
| `up` wysyła `trustedKey` | `watch-keys.test.ts`: `up: nic...`, `ring, który przeszedł...`; `bundle.dom.test.ts`: `action z wyrażenia hosta na watch...` |
| `ok` wysyła `ArrowRight` | `watch-keys.test.ts`: `ok: jeden trustedKey Space...`, `adres z prefiksem języka`, `ring, który przeszedł...`; `bundle.dom.test.ts` jak wyżej |
| Gałąź `watch` bez warunku `WATCH_VIEW` | `watch-keys.test.ts`: `świeży dokument`, `reported browse`, `znika widok odtwarzacza` |
| Gałąź `watch` przed `soleTargets` | `watch-keys.test.ts`: `reported profiles, kafelki jeszcze w DOM...` |

**Dowody:** `dotnet build` 0 ostrzeżeń, 0 błędów; `dotnet test` 2010 z 2010, 0 pominiętych; `npm test` 28 plików, `npm run typecheck`, `npm run build:page`, `dotnet publish` kod 0. `tools/check-netflix-dpad.ps1` kod 0, `netflix-dpad-evidence-20261031-231130`, `summary.watchKeysRan` `true`. `check-netflix-screens`, `check-browserhost-action`, `check-browserhost-e2e` kod 0. Po tym przebiegu zmienił się tylko tekst werdyktu kontroli, więc kod kroków jest ten sam. `watch-keys.png` obejrzany: odtwarzacz na pauzie, bez ringu.

**Pomiary kroku 14:** na pauzie prawo +9,23 do +9,95 s, a lewo -10,18 do -11,93 s od miejsca lądowania, bo przewinięcie ląduje na klatce kluczowej. W grze skok 9,0-9,5 i -10,5 do -10,9 s ponad upływ. Trzymane 1200 ms: 8 `action`, 8 `trustedKeyDispatched`, najwyżej 25,5, 25,9 i 33,0 s ponad upływ w trzech przebiegach, po N razy lewo wynik -10,05 do +3,37 s od startu. Wysyłka hosta jest kompletna, a przewinięcia skleja i gubi odtwarzacz: szereg czasu ma w `measurements.jsonl` etap `watch-keys-held-series`.

**Ryzyka do odbioru epiki:**
- Trzymana strzałka przewija 3-4 razy, a nie 8 razy na 1,2 s. To zachowanie odtwarzacza, a nie hosta, ale użytkownik to odczuje.
- Pozycja konta zjechała w kolejnych przebiegach kontroli z ok. 371 s do 349-358 s, bo N razy lewo nie cofa trzymania dokładnie. Mieści się w ±15 s na przebieg z Design Notes, ale kumuluje się przy powtórkach.
- Jeden przebieg z siedmiu przerwał się w kroku 13b (`no pageScreen browse within 8 s` po Back na `/title`, pusta lista ekranów, `netflix-dpad-evidence-20261031-223315`). Krok 13 się nie zmienił, a kolejne przebiegi przeszły. Przyczyna nieznana, a `deferred-work.md` jest poza tym planem.
- Fizyczny pilot i TV: nie dotyczy na tym etapie, sprawdza je odbiór epiki.

**Sprostowanie koordynatora:** zadanie `MediaStation-PauseMeasure` istnieje, w stanie `Ready`, co sprawdzono przed każdą serią żywych kontroli; `foreground.lock` nie istniał. Liczby z sekcji „Dowody” i „Pomiary” sprzed przeglądu zastępuje Verification.

## Plan Change Log

Obie zmiany dotyczą progów żywej kontroli, a nie zachowania produktu, i wynikają z pomiaru.

- **Design Notes c, tolerancja przewinięcia na pauzie: ±3 s zamiast ±2,5 s.** Przewinięcie ląduje na klatce kluczowej. Przebieg `netflix-dpad-evidence-20261031-223856`: t0 358,72, prawo 368,08, lewo 356,15, czyli 2,57 s od t0. ±3 s to tolerancja z kroku e.
- **Design Notes f, trzymana strzałka: co najmniej 21 s ponad upływ zamiast 30 s, liczone w szczycie szeregu czasu.** Kryterium akceptacji to „co najmniej 3 przewinięcia”, a odtwarzacz daje 3 przewinięcia po ok. 9 s albo skleja dwa w jeden skok (9,24 + 17,59 s), więc 30 s oblewało poprawny przebieg, a skoków nie da się policzyć pojedynczo. 21 s to 3 × (10 - 3) s. Szczyt, bo przestój po przewinięciu liczy się jako upływ. Reszta kroku f bez zmian: N `action` = N `trustedKeyDispatched`, N >= 4, powrót w ±15 s.

- **Po przeglądzie, Design Notes c i e: granice klatki kluczowej zamiast symetrycznej tolerancji.** Przebieg `netflix-dpad-evidence-20261031-233446` oblał inny tytuł, z klatkami co 9,68 s: jedno lewo dało -19,31 s przy `keydown` +1. Przewinięcie ląduje na klatce w celu albo przed nim, więc prawo: do przodu i najwyżej 10,5 s, lewo: do tyłu o 9,5-21 s od miejsca lądowania, z tolerancją na początek tytułu. Zastępuje ±3 s wyżej.
- **Po przeglądzie, Design Notes f: powrót w pętli zamkniętej do 10 s od t0 zamiast N razy lewo.** Zastępuje ±15 s wyżej. Krok kończy do 10 s od początku, więc pozycja konta może się o tyle przesunąć.
- **Po przeglądzie, Design Notes f: co najmniej 3 skoki w szeregu czasu zamiast 21 s.** Przebieg `netflix-dpad-evidence-20261101-001735` miał 3 skoki 6,92, 6,79 i 3,08 s, razem 16,57 s, bo blisko początku odcinka klatki są rzadkie. Sekundy nie liczą przewinięć. Skok ponad 10 s liczy się za więcej, co zgadza się z wcześniejszymi przebiegami (9,16 + 17,5 s to 3). Zastępuje 21 s wyżej.
- **Po przeglądzie, wejście na `/watch`: spróbowane przez OK na `play-button` i wycofane.** Przegląd wskazał, że użytkownik wchodzi przyciskiem, więc krok 14 przeszedł na `/title`, a pierwszy klawisz stawia tam ring, bo `pageScreen title` może przyjść przed modalem. Przebieg `netflix-dpad-evidence-20261101-000340` przeszedł, ale odcinek ruszył od 0 na prawdziwym koncie, podczas gdy adres wznawiał w 8 z 8 przebiegów. Krok wrócił do `/watch/<jbv>` z Design Notes, a ten przebieg zostaje jednorazowym dowodem ścieżki przycisku.

## Review Triage Log

### 2026-11-01 — Review pass
- verdicts: 37 findings — high 0, medium 1, low 32, false 2, maybe-false 2
- findings:
  - `[low]` `[reject]` Blind: `trustedKey` bez warunku pierwszego planu — prawda, ale driver wysyła go tylko po `action`, a ta idzie tylko na pierwszym planie, więc zostaje cudzy skrypt albo wyścig OK z Home. Poprawka to Event do Orchestratora albo nowy stan w hoście, czego ticket nie wymaga. Ryzyko w Auto Run Result.
  - `[low]` `[reject]` Blind: brak limitu częstości — prawda, ale ta sama pętla strony zalewa log już dziś przez `pageMessageRejected`, a skrypt Netflixa nie zna bindingu; poprawka to nowy mechanizm.
  - `[low]` `[reject]` Blind: brak terminu czekania na CDP — prawda przy zawieszonym rendererze, tak samo jak w `DeliverAsync`; sesja zamknięta kończy te zadania, a poprawka to nowy timer.
  - `[low]` `[patch]` Blind: test „tekst limitu zniknął” nic nie usuwa — test doprowadza do tego stanu, sprawdza ring i klik przycisku.
  - `[low]` `[patch]` Blind: 21 s nie dowodzi 3 przewinięć — liczenie skoków w szeregu czasu, a próg okazał się też za wysoki (`001735`).
  - `[low]` `[patch]` Blind: nagłówek mówi, że pozycja konta się nie rusza — powrót w pętli zamkniętej, nagłówek mówi „do 10 s”.
  - `[low]` `[reject]` Blind: brak warunku na koniec tytułu — prawda, ale `progress-card` przy samym końcu jest rzadki, a poprawka to nowa gałąź. Ryzyko w Auto Run Result.
  - `[low]` `[patch]` Blind: `trustedKeyRejected` dozwolony przez cały przebieg — w kroku 15 dokładnie 1 przy `watchKeysRan`, a bez niego 0.
  - `[low]` `[patch]` Blind: 14a rzuca bez `Stop-IfBlocked` — dodane przed oba `throw`.
  - `[low]` `[reject]` Blind: krok 14 wchodzi adresem, a nie przyciskiem — sprawdzone jednym przebiegiem (`000340`: klawisze działają w dokumencie tytułu, bez ringu), a stałe wejście przyciskiem wycofane, bo odcinek ruszył od 0 na prawdziwym koncie. Plan Change Log.
  - `[low]` `[reject]` Blind: nic nie wiąże `WATCH_KEYS` z `TrustedKeys`, a bez karty kontrola daje PASS — pierwsze łapie krok 14, drugie mówi werdykt i `summary.watchKeysRan`; wspólny fixture to nowy plik na rzadką pomyłkę.
  - `[maybe-false]` `[defer]` Blind: przerwa w kroku 13b bez wpisu w ledgerze — przyczyna nieznana, krok bez zmian, jedna próbka; w frontmatterze `deferred`.
  - `[low]` `[reject]` Blind: trzymana strzałka bez decyzji o tempie — odtwarzacz bierze przewinięcie co ok. 0,6 s, więc tempo po stronie drivera nie doda ani jednego. Ryzyko w Auto Run Result.
  - `[low]` `[reject]` Edge: `BrowserHost.TrustedKeys.cs:29-48`, klawisz strony w tle — ten sam powód co wiersz Blind.
  - `[low]` `[reject]` Edge: `:29-47`, pętla strony — ten sam powód co wiersz Blind.
  - `[low]` `[reject]` Edge: `:59-61`, brak odpowiedzi CDP — ten sam powód co wiersz Blind.
  - `[low]` `[reject]` Edge: `:59-72`, `keyDown` przeszedł, a `keyUp` nie — tylko przy zamknięciu sesji w środku pary, a skutkiem jest mylący wpis; poprawka to rozdzielenie czekania i nowy powód.
  - `[low]` `[reject]` Edge: `driver.ts:203-208,262-266`, `reported` `watch` poza `/watch` — okno krótkie, bo strona członka rozpoznaje się od razu, a skutkiem jest klawisz bez działania; poprawka to dodatkowy warunek na rzadki stan.
  - `[low]` `[patch]` Edge: `watch-keys.test.ts:269-276` — ta sama poprawka co wiersz Blind.
  - `[low]` `[patch]` Edge: `check-netflix-dpad.ps1`, pozycja przy początku lub końcu tytułu — początek: tolerancja przy 0 s, co wystąpiło na żywo (`000340`), i powrót w pętli; koniec tytułu bez zmian, jak w wierszu Blind.
  - `[low]` `[patch]` Edge: `trustedKeyRejected` po 14g — ta sama poprawka co wiersz Blind.
  - `[low]` `[patch]` Edge: 21 s i werdykt — ta sama poprawka co wiersz Blind.
  - `[low]` `[patch]` Edge: `limit` po `pageScreen watch` — ta sama poprawka co wiersz Blind.
  - `[low]` `[patch]` Gap: nic nie obciąża `_sendGate` — `FakeTransport.PendingWrite` i `Pairs_keep_their_order_when_the_first_write_is_pending`.
  - `[low]` `[patch]` Gap: 21 s a „co najmniej 3” — ta sama poprawka co wiersz Blind.
  - `[low]` `[patch]` Gap: test „tekst limitu zniknął” — ta sama poprawka co wiersz Blind.
  - `[low]` `[reject]` Gap, inne: `trustedKey` przechodzi przez kolejkę `bridge.send` — prawda, ale warunek `WATCH_VIEW` wymaga wyrenderowanego odtwarzacza, a binding jest dodawany przy nawigacji, więc spóźniony klawisz jest mało prawdopodobny; osobna droga to nowy kod.
  - `[low]` `[reject]` Intent: testy automatyczne nie sięgają `video.paused` i `currentTime` — to podział z `verify` ticketu: stan odtwarzacza sprawdza przebieg na żywo.
  - `[low]` `[reject]` Intent: trzymanie daje 3-4 przewinięcia, a nie 8 — ten sam powód co wiersz Blind; decyzja epiki „kolejno o 10 s” do oceny przy odbiorze.
  - `[medium]` `[patch]` Intent: AD-6 „Bez `video.play()`” przeczy AD-5:139 i EXPERIENCE:162 — AD-6 mówi teraz, że tu OK to `Space`, a ścieżkę `video.play()` po opuszczeniu aplikacji rozstrzyga wpis 17. Inaczej wpis 17 dostałby sprzeczny spine.
  - `[low]` `[reject]` Intent: bramka tylko po stronie strony — ten sam powód co wiersz Blind o pierwszym planie.
  - `[false]` `[reject]` Intent: log odrzucenia nie nazywa klawisza — ticket każe odrzucić i zalogować, a oba się dzieją; wartość poza logiem to reguła planu i test.
  - `[false]` `[reject]` Intent: cisza góry i dołu zależy od hooka poza diffem — krok 14c mierzy to na żywo: `keydown`, `t` i `paused` bez zmian.
  - `[low]` `[reject]` Intent: J2 z Home i powrotem poza dowodami — należy do `verify` wpisu 17.
  - `[low]` `[reject]` Intent: wiersz AD-7 zawężony do trzech klawiszy — zgodne z zamkniętą listą, a rozszerzenie to poprawka AD-1.
  - `[low]` `[reject]` Intent: „bez bufora” a kolejka strony — ten sam powód co wiersz Gap.
  - `[maybe-false]` `[defer]` Intent: niezawodność kontroli, krok 13b — ten sam wpis `deferred` co wiersz Blind.

## Design Notes

**Kontrakt.** `public sealed record PageTrustedKey(string Key);`. `key` to string, a nie enum, żeby klawisz spoza listy przeszedł `Parse` i dostał własne odrzucenie w hoście. `PageMessageResult` dostaje `PageTrustedKey? TrustedKey`. Pusty string przechodzi `Parse` i odpada na liście.

**Host.** Internal, żeby testy czytały listę.
```csharp
internal readonly record struct TrustedKeyDef(string Key, string Code, int Vk, string? Text);
internal static readonly IReadOnlyDictionary<string, TrustedKeyDef> TrustedKeys = new Dictionary<string, TrustedKeyDef>(StringComparer.Ordinal)
{
    ["Space"] = new(" ", "Space", 32, " "),
    ["ArrowLeft"] = new("ArrowLeft", "ArrowLeft", 37, null),
    ["ArrowRight"] = new("ArrowRight", "ArrowRight", 39, null),
};
```
`OnBindingCalled`: `parsed.TrustedKey` przed `hello`, bez `PageAnswered`. Spoza listy: Warn `trustedKeyRejected`. Z listy: wysyłka startuje synchronicznie na pętli odbioru, a czeka poza nią:
```csharp
var down = cdp.SendAsync("Input.dispatchKeyEvent", keyDown);
var up = cdp.SendAsync("Input.dispatchKeyEvent", keyUp);
await Task.WhenAll(down, up).ConfigureAwait(false);
```
Bez `await` między parą, bo inaczej dwie pary się przeplotą. Literał tylko raz w `src`, więc stała albo metoda pomocnicza. `keyDown`: `type` to `keyDown` z `text` i `unmodifiedText` dla `Space`, a `rawKeyDown` bez nich dla strzałek; dalej `key`, `code`, `windowsVirtualKeyCode`, `nativeVirtualKeyCode`, `modifiers: 0`. `keyUp` bez tekstu. Bez `autoRepeat`, bo `action` nie ma fazy. Wyjątek `CdpException` albo `OperationCanceledException` daje `trustedKeyDropped {reason: sendFailed}`, a zadanie nie kończy się wyjątkiem. Inny wyjątek: `browserCommandFailed` jak w `DeliverActionAsync`.

**Strona.**
```ts
// DriverApi
/** Prośba o zaufany klawisz; host wykona tylko klawisz z zamkniętej listy (AD-7). */
trustedKey(key: string): void;
// runtime.ts
trustedKey(key) { bridge.send('trustedKey', { key } satisfies PageTrustedKey); },
```

**Driver.** Helper `screenName(document)` to pierwsze trzy linie `onBack` bez zmiany zachowania: `recognizeScreen`, wyjątek adresu `/watch`, `reported ?? 'error'`. Gałąź w `onAction` po `soleTargets`, przed `modal`:
```ts
const WATCH_KEYS: Partial<Record<PageAction['key'], string>> = { ok: 'Space', left: 'ArrowLeft', right: 'ArrowRight' };
if (screenName(document) === 'watch') {
  const trusted = WATCH_KEYS[key];
  // Bez widoku odtwarzacza nie ma czego pauzować, a klawisz trafiłby w ładującą się stronę.
  if (trusted !== undefined && document.querySelector(WATCH_VIEW)) trustedKey(trusted);
  return;
}
```
`onAction` dostaje `trustedKey` z `api`. Ring zostaje nietknięty: odtwarzacz nie ma fokusu wstrzykniętego. `Space`, a nie `video.pause()`: to ten sam kanał co strzałki, a ticket i EXPERIENCE mówią o klawiszach przepuszczonych do odtwarzacza. Gdyby na żywo `Space` nie zmieniał `video.paused`, to `intent_gap`, a nie cichy fallback.

**Krok żywej kontroli, `tools/check-netflix-dpad.ps1`, nowy krok 14 po Back (Home to 15, restart 16).** Wejście jak 13d: `progress-card`, `Open-Address "/watch/$jbv"`, `pageScreen watch`, `Confirm-Recorder`. Bez karty wpis „nie dotyczy” w dowodach, bez zmiany kodu wyjścia, a `summary.watchKeysRan` i werdykt to mówią. `limit` to `Stop-NotApplicable`. Sonda czyta tylko `{paused, t, readyState, rings, keydown}`, a do `measurements.jsonl` idą liczby i boole.
- a. Do 30 s: `video`, `readyState >= 3`, `paused` `false`, `t` rośnie. Inaczej Problem z tym stanem.
- b. OK: do 3 s `paused` `true`, `trustedKeyDispatched {key: Space}` +1, `keydown` +1. Przez 2 s `t` stoi (±0,5 s).
- c. Na pauzie prawo: do 5 s `t` = t0 + 10 (±2,5). Lewo: do 5 s t0 (±2,5). `paused` nadal `true`. Góra i dół: bez zmian `t` i `paused`, 0 nowych `trustedKeyDispatched`, `rings` 0.
- d. OK: do 3 s `paused` `false`, `t` rośnie.
- e. W trakcie grania prawo: skok o ~10 s ponad upływ czasu (±3 s). Lewo z powrotem.
- f. Trzymane prawo 1200 ms, `Send-KeyUp` w `finally`: N = nowe `action` prawo, `trustedKeyDispatched {key: ArrowRight}` = N, N >= 4, a po ustaniu `t` wyższe o co najmniej 30 s ponad upływ. Do dowodów N i przyrost. Potem N razy lewo co 200 ms, a wynik ma być w ±15 s od punktu wyjścia ponad upływ.
- g. Sonda woła `window.__msBridge` z kopertą `trustedKey {key: 'Escape'}`: `trustedKeyRejected` +1, `keydown` bez zmian, `pageScreen` bez nowego. `$allowed` dostaje `trustedKeyRejected`, a krok pilnuje liczby: dokładnie 1 w przebiegu.
- h. `Open-BrowseWithCards`, czyli wyjście z odtwarzacza przed Home.
Zrzut `watch-keys.png` po b. Zrzuty zostają poza repo.

Kod 0 = PASS, 1 = FAIL, 2 = nie dotyczy z powodem. Bez fizycznego pilota i TV: sprawdza je odbiór epiki.

## Verification

Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), zidentyfikowane 2026-10-31 poleceniem z AGENTS.md. Przed żywymi kontrolami sprawdzić `foreground.lock` (kontrola sama czeka).

**Commands:**
- `npm ci`, `npm run contracts:generate`, `npm test`, `npm run typecheck`, `npm run build:page` w `web/` -- kod 0.
- `dotnet build MediaStation.slnx -c Release` -- 0 ostrzeżeń, 0 błędów.
- `dotnet test MediaStation.slnx -c Release --no-build` -- wszystko przechodzi, 0 pominiętych.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` -- kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` -- kod 0 albo 2 z powodem w planie.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-screens.ps1` -- kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-action.ps1` -- kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-e2e.ps1` -- kod 0.

**Mutacje (każda ma oblać właściwy test, kod przywrócony):** `Escape` na liście; porównanie listy niewrażliwe na wielkość liter; `await` między `keyDown` a `keyUp`; wartość `key` w `trustedKeyRejected`; `PageAnswered` po `trustedKey`; `up` wysyła `trustedKey`; `ok` wysyła `ArrowRight`; gałąź `watch` bez warunku `WATCH_VIEW`; gałąź `watch` przed `soleTargets`; `Parse` przyjmuje `trustedKey` z niepustym `id`.

**Manual checks (if no CLI):**
- Obejrzeć `watch-keys.png`: odtwarzacz na pauzie, bez ringu. Fizyczny pilot i TV sprawdza odbiór epiki.

**Weryfikacja koordynatora, po poprawkach z przeglądu (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-01, świeża publikacja).** Ta tabela zastępuje liczby z Implementation Notes. `foreground.lock` nie istniał, a `MediaStation-PauseMeasure` było w stanie `Ready`.

| Polecenie | Wynik |
|---|---|
| `npm ci`, `npm run contracts:generate`, `npm test`, `npm run typecheck`, `npm run build:page` w `web/` | kody 0; 28 plików, 1036 testów przechodzi |
| `dotnet build MediaStation.slnx -c Release` | kod 0; 0 błędów |
| `dotnet test MediaStation.slnx -c Release --no-build` | kod 0; 2011 przechodzi, 0 pominiętych |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0 |
| `tools/check-netflix-dpad.ps1` | kod 0, PASS; `netflix-dpad-evidence-20261101-002557`, `watchKeysRan: true` |
| `tools/check-netflix-screens.ps1` | kod 0, PASS |
| `tools/check-browserhost-action.ps1` | kod 0, PASS; `browserhost-action-evidence-20261101-001248` |
| `tools/check-browserhost-e2e.ps1` | kod 0, 5 faz, 11 pass, 0 fail, 0 skipped; `browserhost-e2e-20261101-001306` |

Po tych testach zmieniały się tylko `tools/check-netflix-dpad.ps1` i dokumenty, a ostatnie uruchomienie kontroli obejmuje ostateczny skrypt. Kolejność prób kontroli: `233446` FAIL (progi przy klatkach co 9,68 s), `235101` FAIL (ring na `/title` bez klawisza, tylko w wycofanym wejściu), `235855` FAIL (przebieg przez północ UTC), `000340` PASS (wejście przez `play-button`, wycofane), `001735` FAIL (próg 21 s), `002557` PASS.

Dowody końcowego przebiegu z `measurements.jsonl`: OK zmienia `paused` w obie strony, a `t` na pauzie stoi. Na pauzie prawo +7,18 s, lewo -11,18 s od miejsca lądowania. W grze prawo +3,2 s, lewo -11,33 s ponad upływ. Trzymane 1200 ms: 8 `action`, 8 `trustedKeyDispatched`, 3 skoki. Powrót: 1 naciśnięcie, 0,37 s od początku kroku. `trustedKey {key: Escape}` ze strony: `trustedKeyRejected` 1, `keydown` bez zmian. Zrzut `watch-keys.png` obejrzany: odtwarzacz na pauzie, bez ringu. Skoki różnią się między tytułami, bo lądują na klatce kluczowej: `verify` mówi o ~10 s, a pojedyncze prawo dało w całej serii 3,08-9,95 s.

Audyt macierzy: każdy z 16 wierszy ma test, który biegł i przeszedł (`BrowserHostTests.TrustedKeys.cs`, `BrowserHostTests.PageMessages.cs`, `watch-keys.test.ts`). Mutacje: 10 z Implementation Notes oblało testy przed przeglądem; poprawki z przeglądu nie zmieniły `src` ani kodu `web/page` poza testami, więc listy nie powtórzono. Nie wykonane na żywo, bo nie wystąpiły: gałęzie kodu 2 w kroku 14 i ścieżka bez `progress-card`.

## Auto Run Result

Status: built. Maszyna: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`). Ticket nie jest oznaczony jako `done`: robi to orkiestrator.

**Podsumowanie.** Na `watch` OK przełącza pauzę i odtwarzanie, a lewo i prawo przewijają przez `trustedKey`, także przy trzymanej strzałce; góra i dół nic nie robią. Host wysyła `Input.dispatchKeyEvent` tylko dla `Space`, `ArrowLeft` i `ArrowRight`, parami, które się nie przeplatają, a każdy inny klawisz odrzuca i loguje bez jego wartości.

**Pliki.**
- `src/MediaStation.Core/Contracts/*` -- `PageTrustedKey`, odczyt w `Parse`, eksport schematu.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.TrustedKeys.cs` (nowy), `BrowserHost.PageMessages.cs` -- lista, wysyłka, wpisy logu.
- `web/page/runtime/{driver,runtime}.ts` -- `DriverApi.trustedKey`.
- `web/page/drivers/netflix/driver.ts` -- gałąź `watch`, wspólny `screenName`.
- `tests/MediaStation.Core.Tests/*`, `web/page/drivers/netflix/watch-keys.test.ts`, `web/page/runtime/*.test.ts` -- macierz, lista, kolejność wysyłki, strażnik literału, artefakt bundla.
- `tools/check-netflix-dpad.ps1` -- krok 14, Home to 15, restart 16.
- `architecture-mediastation/architecture-mediastation.md`, `.memlog.md` -- AD-1, AD-6, AD-7, pomiary.

**Wyniki przeglądu.** 37 zgłoszeń: 0 high, 1 medium, 32 low, 2 false, 2 maybe-false. Bez `intent_gap` i `bad_plan`. Każde zgłoszenie ma wiersz w Review Triage Log, z powodem odrzucenia.
- Poprawione: 1 wpis `medium` (AD-6 przeczył AD-5) i wpisy `low`: test `limit`, próg trzymania, nagłówek o pozycji konta, tolerancja przy początku tytułu, `trustedKeyRejected` na koniec przebiegu, `Stop-IfBlocked` w 14a, test zapełnionego `_sendGate`.
- Odroczone: krok 13b (z przeglądu) oraz, z weryfikacji, start od 0 przez `play-button` i przebieg przez północ UTC. Wszystkie w `deferred`.
- Odrzucone jako `low`: brak warunku pierwszego planu, limitu częstości i terminu CDP; koniec tytułu; wejście przyciskiem w każdym przebiegu; wiązanie `WATCH_KEYS` z listą; tempo trzymania; częściowa para klawiszy; `reported` `watch` poza `/watch`; kolejka `bridge.send`; testy poza powierzchnią odtwarzacza; J2; wiersz AD-7.
- Odrzucone jako `false`: wartość klawisza w logu odrzucenia; cisza góry i dołu.

**Follow-up review: nie.** Pierwszy przebieg, poprawiony 0 high i 1 wpis medium, a próg to high albo dwa medium.

**Weryfikacja.** Tabela w Verification: 2011 testów .NET, 1036 testów `web`, build, typecheck, publikacja, cztery żywe kontrole z kodem 0, obejrzany `watch-keys.png`.

**Ryzyka, które zostają.**
- Żywe kontrole działają na prawdziwym koncie, choć na kopii profilu. Przebieg `000340` uruchomił odcinek od 0 i zostawił tam pozycję ok. 25 s, a wcześniejsze przebiegi przesunęły pozycje dwóch innych tytułów o ok. 15-30 s wstecz. Czy pierwszy z nich nadpisał wcześniejszą pozycję, nie wiadomo. Tytuły są na zrzutach `watch-keys.png` poza repo.
- OK na `play-button` może startować od 0 (`deferred`). Do sprawdzenia pilotem przy odbiorze.
- Pojedyncze przewinięcie to nie zawsze 10 s: prawo 3,08-9,95 s, lewo do 19,31 s, bo odtwarzacz ląduje na klatce kluczowej. Użytkownik może to zauważyć.
- Trzymana strzałka daje ok. jedno przewinięcie na 0,6 s, a nie 8 na sekundę. Do oceny przy odbiorze wobec decyzji epiki „kolejno o 10 s”.
- Wpis 17 musi rozstrzygnąć OK po pauzie z `pause`: AD-5 nazywa `video.play()`, a tu OK to `Space`. S8 mówi, że po długiej pauzie działa `video.play()`; `Space` po długiej pauzie nie jest zmierzony.
- Strona może sama poprosić o klawisz z listy także w tle, co odrzucono jako `low`.
- Fizyczny pilot, TV i prawdziwy `limit`: odbiór epiki. Kontrola wstrzykuje klawisze przez `keybd_event`.
