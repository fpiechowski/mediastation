---
title: 'Silnik fokusu: rzędy, modal, powtarzanie i kursor'
type: 'feature'
ticket: '9'
created: '2026-10-31'
status: done
baseline_revision: 'cc08d348346b62e3438d46a5c2d0ac6c826aee49'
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
deferred: []
---

<intent-contract>

## Intent

**Problem:** Fokus chodzi tylko po kartach jednego rzędu. Góra i dół nic nie robią, karta za krawędzią ekranu jest nieosiągalna, otwarty modal zdejmuje ring, a przyciski modalu nie mają fokusu. Żywy pomiar pokazuje też, że surowe klawisze działają na stronie: strzałka przewija o 40 px, Tab przenosi fokus Netflixa, Enter otwiera link, Escape zamyka modal. Kursor nie jest chowany.

**Approach:** Silnik fokusu PageRuntime dostaje ruch `move(rows, key)` po rzędach od drivera, razem z przewijaniem karuzeli przez przycisk rzędu. Driver daje rzędy strony albo, przy otwartym modalu, wyłącznie rzędy modalu z przyciskami akcji na pierwszym miejscu. PageRuntime połyka surowe klawisze nawigacji poza `/watch` i polem tekstowym oraz chowa kursor w bezruchu konstruowanym arkuszem. Maszyna planowania: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`).

## Boundaries & Constraints

**Always:**
- Selektory Netflixa są tylko w `web/page/drivers/netflix/` i w narzędziach kontroli. Silnik zna wyłącznie rzędy i elementy (AD-6).
- `action` nie ma fazy, więc każde powtórzenie to zwykłe naciśnięcie: bez bufora, bez kolejki, bez osobnej gałęzi „trzymane”.
- Ring to dalej inline `box-shadow` z tokenu, promień elementu, fallback `4px`. Bez skali, bez nowego węzła DOM, bez `el.focus()`. Ruch nie zmienia rozmiaru ani układu kart. Dokładnie jeden element ma ring.
- Przy otwartym modalu żaden cel spoza modalu nie dostaje fokusu.
- Mysz nigdy nie jest połykana: zdarzenia wskaźnika tylko się obserwuje. Kursor chowa wyłącznie arkusz, bez nowego węzła DOM.
- Klawisz z Ctrl, Alt albo Meta, klawisz spoza listy i klawisz nad polem tekstowym przechodzą bez zmian.
- Żywa kontrola działa na kopii profilu i kopii instalacji, czeka na `foreground.lock`, sprząta i przywraca `apps.json` w `finally`. Nie odtwarza tytułu i nie klika `add-to-my-list` ani oceny.
- Tytuły, nazwy profili i adresy nie trafiają do repo ani do `measurements.jsonl`. Fixture'y powstają ze zrzutu przez `sanitize-fixture.mjs`.

**Never:**
- `Runtime.enable`, nowy global na stronie, `SW_HIDE`, nowa metoda CDP w produkcie. `Input.dispatchKeyEvent` tylko w narzędziu kontroli.
- Nagłówek, pole wyszukiwania i siatka wyników (wpis 10). Fokus na profilu i na głównej akcji `limit`/`error` (wpis 11). `back` (wpis 12). Klawisze `/watch` (wpis 13). `textFocus` (wpis 20). Animacja 150 ms ringu.
- Automatyczny ring na `/browse` przed pierwszym klawiszem. Pierwsza strzałka stawia go jak we wpisie 7.
- Zmiany plików ticketów i `deferred-work.md`. Oznaczanie ticketu jako `done`.

## I/O & Edge-Case Matrix

| Scenariusz | Stan / wejście | Oczekiwane | Obsługa błędów |
|---|---|---|---|
| Dół, góra | Fokus w rzędzie `n` | Ring w sąsiednim rzędzie z widoczną kartą, najbliżej w poziomie (środki `x`), wiersz przewinięty | Brak |
| Góra w pierwszym, dół w ostatnim | Skrajny rząd | Ring stoi, `handled` | Brak |
| Rząd bez widocznej karty | Następny rząd ma same karty poza ekranem | Pomija go, idzie dalej | Żaden nie ma: ring stoi |
| Prawo w rzędzie | Następna karta na ekranie | Ring na niej, bez kliku w przycisk | Brak |
| Prawo za krawędzią | Następna karta poza ekranem, przycisk `right` ma szerokość > 0 | Jeden klik przycisku, ring od razu na następnej karcie | Brak |
| Lewo za krawędzią | Poprzednia karta poza ekranem, przycisk `left` ma szerokość > 0 | Jeden klik przycisku, ring na poprzedniej karcie | Brak |
| Granica rzędu | Przycisk szerokości 0 albo brak następnej karty | Ring stoi, bez kliku | Brak |
| W trakcie przewijania | Strzałka w ciągu 1000 ms od kliku przycisku | Ruch po oknie docelowym (te karty, które będą na ekranie), bez drugiego kliku | Na końcu okna ring stoi |
| Seria strzałek | 20 × `right` po rzędzie 13 kart | Ring idzie kolejno, okno po oknie; zawsze jeden ring, zawsze `handled` | Brak |
| Góra, dół w trakcie przewijania | Rząd animuje | Ruch do sąsiedniego rzędu | Brak |
| Karta wypadła z DOM | Ring na odłączonym elemencie, rząd jest | Strzałka stawia ring w tym rzędzie najbliżej starego `x`, bez przesunięcia | Rząd też znikł: pierwszy rząd |
| Ring poza ekranem | Karta z ringiem przesunięta myszą | Strzałka stawia ring na pierwszej widocznej w rzędzie, a bez widocznych w pierwszym rzędzie z widoczną | Brak |
| Modal otwarty | `screen` zmienia się na `modal` albo `title` | Ring na `play-button`, ring z karty zdjęty, karta z OK zapamiętana | Bez przycisku: pierwsza strzałka stawia ring |
| Modal: lewo, prawo | Rząd akcji | Kolejno `play-button`, `add-to-my-list`, `thumbs-rate-button`, `audio-toggle-*`, `previewModal-closebtn`, krawędź stoi | Brak |
| Modal: dół, góra | Pod spodem `dropdown-toggle`, `titleCard--container`, `section-expand` | Rzędy według `top`, ruch jak na stronie; góra z pierwszego rzędu treści wraca na akcje | Brak |
| Modal: zakres | Dowolna strzałka | Ring tylko w modalu; `add-to-my-list` z wnętrza karty i `titleCard` z `tabindex="-1"` nie są celem | Brak |
| Modal: OK | Ring na przycisku | Dokładnie jeden `click()`, ring zostaje, a gdy element zniknął, następna strzałka stawia go od nowa | Brak |
| OK z ringiem pod modalem | Ring na karcie poza modalem, modal już w DOM | Ring w modalu, bez kliku | Brak |
| Zamknięcie modalu | `screen` na `browse` albo `search`, karta z OK na ekranie | Ring od razu na tej karcie | Karty brak: bez ringu do klawisza |
| Surowy klawisz | Strzałki, Enter, Escape, Tab, Spacja, Backspace, PageUp, PageDown, Home, End, poza `/watch` | `preventDefault`, stop propagacji w fazie capture na `window`, ring i strona bez zmian (`keydown`, `keypress`, `keyup`) | Brak |
| Surowy klawisz: wyjątki | Na `/watch`; cel to `input`, `textarea`, `select`, `contenteditable`; z Ctrl, Alt, Meta; inny klawisz | Przechodzi | Brak |
| Bez drivera | `browserhost-sample` | Klawisze przechodzą, `action` loguje jak dziś | Brak |
| Kursor: start | `pointer: blocked` | Ukryty od startu, bez nowego węzła DOM | Brak `CSSStyleSheet`: runtime i `action` działają dalej |
| Kursor: ruch | `mousemove` z innym `screenX`/`screenY`, `mousedown`, `wheel` | Widoczny, po 3000 ms bez ruchu znów ukryty | Brak |
| Kursor: sztuczny ruch | `mousemove` z tymi samymi współrzędnymi (Chromium po zmianie układu) | Bez zmiany, licznik bezruchu nie startuje od nowa | Brak |
| Kursor: `allowed` | `pointer: allowed` w `apps.json` | Bez arkusza i bez nasłuchu | Brak |
| Kursor: arkusz zgubiony | Strona nadpisała `adoptedStyleSheets` | Następne ukrycie dokłada go znów | Brak |
| Mysz | Klik na karcie | Zdarzenie dochodzi do strony, `defaultPrevented` false | Brak |

</intent-contract>

## Code Map

- `web/page/runtime/focus.ts` -- silnik. `current`, `set` zostają; `step` wypada na rzecz `move`. Wzór zapisu stylu i `FOCUS_RING` bez zmian.
- `web/page/runtime/focus.test.ts` -- testy `step` przechodzą na `move`. Test zgodności z `DESIGN.md` zostaje.
- `web/page/runtime/driver.ts` -- `DriverApi` bez `viewportWidth`; `ServiceDriver` dostaje `onScreen(screen, api)` i `passesRawKeys(context)`.
- `web/page/runtime/runtime.ts:45-93` -- wywołania nowych modułów; `action` przekazuje `{document, focus}`. `PageConfig` dostaje `pointer?: 'blocked' | 'allowed'`.
- `web/page/runtime/screen.ts:39-43` -- `report` po `send` woła `onScreen` drivera, w `try/catch`: wyjątek nie może zatrzymać obserwatora.
- `web/page/runtime/runtime.test.ts`, `bundle.test.ts`, `bundle.dom.test.ts`, `screen.test.ts` -- atrapy drivera dostają nowe metody. `bundle.test.ts` ma okno bez DOM z `service: netflix`, więc start kursora nie może rzucić.
- `web/page/drivers/netflix/driver.ts:6-8,43-113` -- `visibleCards` i `firstRowWithCards` przechodzą do silnika; zostają selektory, budowa rzędów, OK, pamięć `clicked`.
- `web/page/drivers/netflix/driver.test.ts` -- testy `/browse`. Zmieniają się trzy: „wiersz z fokusem traci karty” (ring idzie do pierwszego rzędu z widoczną kartą), „pamięć działa raz” (wraca na ostatnią pozycję w rzędzie), „góra, dół z fokusem” (ruch między rzędami).
- `web/page/drivers/netflix/fixtures/modal.html`, `title.html` -- wynik `sanitize-fixture.mjs` z dumpów `%LOCALAPPDATA%\MediaStation\logs\fixture-dump-20261031-124848\03-modal.html`, `05-title-url.html` po rozszerzeniu list. `screens.test.ts` ma dalej przechodzić.
- `web/scripts/sanitize-fixture.mjs:12-43`, `web/page/drivers/netflix/fixture-guard.ts:33-80` -- nowe `data-uia`: `add-to-my-list`, `thumbs-rate-button`, `audio-toggle-muted`, `audio-toggle-unmuted`, `dropdown-toggle`, `titleCard--container`, `section-expand`. Limit 8 kart obejmuje też `titleCard--container`, liczone w modalu. `sanitize-fixture.test.ts` pilnuje zgodności list.
- `src/MediaStation.App/Hosts/Browser/BrowserLaunch.cs:206`, `BrowserHost.Launch.cs:174`, `tests/MediaStation.Core.Tests/BrowserHostTests.Launch.cs:35-59` -- parametr `pointer` w configu skryptu; `WebApp.Pointer` istnieje (`AppsConfig.cs:62`). Wartość `blocked` albo `allowed`.
- `tools/check-netflix-dpad.ps1` -- rozszerzyć, bez nowego pliku. Krok 5 zmienia oczekiwanie: ring w modalu na `play-button`, po zamknięciu ring wraca na kartę od razu.
- `architecture-mediastation/architecture-mediastation.md:157-159` -- AD-6: `move`, `onScreen`, `passesRawKeys`, reguły. `architecture-mediastation/.memlog.md`.

**Pomiar (sonda planowania, surowe CDP bez `Runtime.enable`, Edge 156.0.4314.50, kopia profilu, 1920×1080, `devicePixelRatio` 2, 2026-10-31, UM760). Bez odtwarzania.**
- Start: 7 wierszy. Rząd 1: 2 karty, przyciski szerokości 0. Pozostałe 13-15 kart, 7 w ekranie (x = 60, co 256, szerokość 248), ósma na x = 1853, `right` szerokości 28 przy `opacity: 0`, `left` szerokości 0 aż do pierwszego przewinięcia.
- Karuzela to `transform` na przodku karty, a `overflow: clip visible` nie jest kontenerem przewijania: `scrollIntoView` karty poza ekranem nie zmienia `x` (1853 → 1853). Działa tylko klik przycisku, także przy `opacity: 0`.
- Klik `right`: 7 kart dalej, animacja JS: x0 = 60, -119, -180, -759, -861, -1305, -1540, -1664, -1720, -1733 w 0-811 ms, stabilnie od ~810 ms. Stare elementy kart zostają w tej samej kolejności DOM (13 → 22 kart po ~1 s, doklejone po obu stronach), a po drugim kliku dalekie z lewej znikają.
- Rząd zapętla się: 14 kolejnych kliknięć daje stale `firstVisibleIdx: 8`, `lastVisibleIdx: 14`, 23 karty, przycisk zostaje. Końca rzędu z przewijaniem nie ma; granica istnieje tylko bez przycisku.
- Wiersze dochodzą leniwie: `scrollIntoView` ostatniego: 7 → 23 → 31 → 47 → 48 i koniec. Ostatni: `scrollY` 11184.
- Modal: `position: absolute`, wysokość 2222, przewija okno. Pierwsze 8 elementów w chwili pojawienia się, `play-button` i zamknięcie od razu. Kolejność DOM: `a[play-button]` (`role=link`, promień 0, x = 483, y = 506), `add-to-my-list`, `thumbs-rate-button`, `audio-toggle-unmuted`, `span[previewModal-closebtn]` (`role=button`, y = 68).
- Film: `titleCard--container` (`role=button`) po 3 w wierszu, 6 z `tabindex=0`, 19 z `-1` schowanych pod `section-expand`; każda ma własny `add-to-my-list`. Serial: `dropdown-toggle` (`aria-haspopup`), 10 × `titleCard--container` odcinków, po jednej w wierszu, szerokość 947, potem 4 × karta, `section-expand`. `episode-selector` opakowuje.
- Surowe klawisze przez `Input.dispatchKeyEvent`: `ArrowDown` przesuwa o 40 px, także przy modalu, `Tab` przenosi `activeElement` po nawigacji, `Enter` otwiera link z fokusem, `Escape` zamyka modal.
- `new CSSStyleSheet()` + `adoptedStyleSheets`: `cursor` karty `none`, po `disabled` `pointer`, a po 4 s arkusz jest dalej, bez nowego węzła.

## Tasks & Acceptance

**Execution:**
- [x] `web/page/runtime/focus.ts` -- `FocusRow`, `move(rows, key)`, `isInView(el)`, okno przewijania, kotwica, według Design Notes. -- Silnik należy do PageRuntime.
- [x] `web/page/runtime/driver.ts`, `screen.ts`, `runtime.ts` -- nowe wywołania, `pointer` w `PageConfig`. -- API drivera.
- [x] `web/page/runtime/raw-keys.ts`, `raw-keys.test.ts` (nowe) -- `ignoreRawKeys(win, passes)`. -- Surowe klawisze.
- [x] `web/page/runtime/idle-cursor.ts`, `idle-cursor.test.ts` (nowe) -- `hideIdleCursor(win)`, `IDLE_CURSOR_MS = 3000`. -- Kursor.
- [x] `web/page/drivers/netflix/driver.ts` -- rzędy strony i modalu, `onScreen`, `passesRawKeys`. -- Logika serwisu.
- [x] `web/scripts/sanitize-fixture.mjs`, `web/page/drivers/netflix/fixture-guard.ts`, `fixtures/modal.html`, `fixtures/title.html` -- nowe wartości, fixture'y z narzędzia. -- Modal na fixture'ach.
- [x] `web/page/runtime/focus.test.ts`, `web/page/drivers/netflix/driver.test.ts` i nowy `web/page/drivers/netflix/focus-modal.test.ts` -- wszystkie wiersze macierzy na `browse.html` i `modal.html`, z rozmiarami podstawionymi na podstawie pozycji; brak zmiany układu: te same węzły i `outerHTML` bez atrybutu `style`. -- `verify` ticketu.
- [x] `web/page/runtime/bundle.dom.test.ts` -- bundle na jsdom: `down`, surowa strzałka bez skutku, bez nowych kluczy `window`. -- Dowód na artefakcie.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserLaunch.cs`, `BrowserHost.Launch.cs`, `tests/MediaStation.Core.Tests/BrowserHostTests.Launch.cs` -- `pointer` w configu, z testem obu wartości. -- `pointer: allowed` z `apps.json` działa.
- [x] `tools/check-netflix-dpad.ps1` -- żywa kontrola według Design Notes. -- `verify` ticketu.
- [x] `architecture-mediastation/architecture-mediastation.md`, `.memlog.md` -- AD-6 i pomiary; `(decision)`, `(event)`. -- Spine zgodny z kodem.
- [x] Mutacje według Verification, oblane testy w Implementation Notes. -- Dowód, że testy coś pilnują.

**Acceptance Criteria:**
- Given opublikowana aplikacja z sesją Netflixa, when na `/browse` padają dół, góra i ponad 7 × prawo w rzędzie z przyciskiem, then sonda widzi ring w sąsiednich rzędach i na kolejnych kartach po przewinięciu karuzeli, jeden naraz, z tokenem, bez zmiany rozmiaru karty.
- Given rząd z przyciskiem, when strzałka w prawo jest trzymana ponad 3 s, then liczba `pageActionDelivered` zgadza się z `repeat`, a po puszczeniu ring jest jeden, na ekranie, w tym samym rzędzie i dalej niż ósma karta.
- Given karta z ringiem, when pada OK, then po otwarciu modalu ring stoi na `play-button`, a strzałki chodzą po akcjach i treści modalu, ani razu poza nim, co sprawdza sonda po każdym klawiszu.
- Given modal zamknięty przyciskiem, when mija 1 s, then ring stoi na klikniętej karcie bez klawisza.
- Given strona poza `/watch`, when sonda wysyła zaufane `ArrowDown`, `Tab`, `Enter` przez własne `Input.dispatchKeyEvent`, a przy modalu `Escape`, then `scrollY`, `activeElement`, adres i modal się nie zmieniają.
- Given mysz w bezruchu dłużej niż 3 s, when kontrola czyta `GetCursorInfo`, then `hCursor` to 0; po ruchu `mouse_event` kursor jest widoczny, a po kolejnych 3 s znów ukryty.
- Given kursor ukryty, when `mouse_event` klika kartę, then otwiera się jej modal, więc fizyczna mysz działa.
- Given brak sesji, `limit` albo brak rzędu z przyciskiem, when biegnie kontrola, then kod 2 z powodem, a plan zapisuje „nie dotyczy”.
- Given usługa bez drivera, when biegną `tools/check-browserhost-action.ps1` i `tools/check-browserhost-e2e.ps1`, then PASS.
- Given `tools/check-netflix-screens.ps1`, when biegnie po tej zmianie, then PASS.
- Given `npm run build:page`, when czytelnik otwiera `web/page/dist/runtime.js`, then plik ma `add-to-my-list`, nie ma treści fixture'a ani `__msDeliver`.
- Given `git diff <baseline_revision> --stat`, when czytelnik go przegląda, then pliki ticketów poza tym planem są bez zmian, a `src/` obejmuje tylko `BrowserLaunch.cs` i `BrowserHost.Launch.cs`.

## Implementation Notes

Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), zidentyfikowane 2026-10-31 przed pracą. `MediaStation-PauseMeasure` w stanie `Ready`, `foreground.lock` brak.

**Decyzje wykonawcze w granicach planu.**
- `watchScreens(win, driver, focus, send)`: `focus` to nowy parametr, bo `onScreen` dostaje `{document, focus}`.
- `onScreen` stawia ring w modalu tylko przy `modal` i `title`, a nie przy samej obecności modalu. Ekran `error` z modalem w DOM nie może dać fokusu (wpis 11).
- `isInView` sprawdza też `isConnected`. Przeglądarka daje odłączonemu elementowi szerokość 0, a podstawione rozmiary w jsdom nie.
- Oczyszczanie liczy osobny kubełek kart dla modalu, wspólny dla `-card` i `titleCard--container`. Karta ponad limit wypada razem ze swoim `add-to-my-list`.
- Fixture'y `modal.html` i `title.html` to ten sam film: 5 akcji, 6 kart z `tabindex=0`, 2 z `-1`, `section-expand`. `dropdown-toggle` serialu nie ma w tych zrzutach, więc test dokłada go w DOM. Żywa kontrola trafiła na oba rodzaje modalu.
- `focus-modal.test.ts` rozłącza obserwatory po każdym teście: okno jsdom jest wspólne, a obserwator poprzedniego runtime rysował drugi ring. `driver.test.ts` tego nie potrzebuje, bo nie czeka na timery.
- Kontrola, nazwy kroków: numery z Design Notes przechodzą na 1-10. `3a` to 3, `3b` to 4, `4` to 5, `5` i `5a` to 6, `5b` to 7, `6` to 8, `7` to 9, `8` to 10.
- Kontrola, indeks karty: Netflix dokleja karty po obu stronach, więc numer w DOM skacze. Sonda porównuje odległość od poprzedniego ringu i od oznaczonej karty, liczoną w DOM danej chwili. Odniesienia do elementów są w recorderze na `console.info`, bez nowego klucza `window`.
- Kontrola, dalej niż ósma karta: karta startowa znika z DOM po drugim kliku przycisku, więc `fromMark` bywa puste, co samo znaczy ponad 8 kart. Tak było we wszystkich przebiegach. Dowód niezależny od tego: 23 powtórzenia w 3100 ms i ring na ekranie po puszczeniu.
- Kontrola, ponad plan: klawisz kontrolny `Shift` przez ten sam `Input.dispatchKeyEvent` dochodzi do licznika strony, więc zero `keydown` nie wynika z tego, że klawisze sondy nie docierają. Przed kliknięciem myszą kursor stoi 4 s w rogu okna, bo nieruchomy nad kartą otwiera podgląd Netflixa.
- Kontrola, mysz: krok sprawdza też jeden ring na `play-button` po otwarciu modalu kliknięciem.

**Dowody (kod końcowy).**
- `npm ci`: kod 0.
- `dotnet build MediaStation.slnx -c Release`: 0 ostrzeżeń, 0 błędów.
- `dotnet test MediaStation.slnx -c Release --no-build`: 1843 z 1843, 0 pominiętych.
- `npm test`: 811 z 811, 24 pliki. `npm run typecheck`, `npm run build:page`: kod 0.
- `web/page/dist/runtime.js`: ma `add-to-my-list`, nie ma `__msDeliver`, `Tytuł`, `findForbidden`, `browse-page-sections`.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`: kod 0, `page\runtime.js` ma `add-to-my-list`.
- `git diff <baseline_revision> --stat`: `src/` to tylko `BrowserLaunch.cs` i `BrowserHost.Launch.cs`. Pliki ticketów poza tym planem i `deferred-work.md` bez zmian.
- `tools/check-netflix-dpad.ps1`: kod 0, `logs\netflix-dpad-evidence-20261031-155029`. Rząd docelowy 1 z 7. Trzymane 3100 ms: 23 powtórzenia, 24 `pageActionDelivered`, RTT `evaluate` p50 2,27 ms, max 28,81 ms z 28 próbek, ostatnie dostarczenie 46 ms przed puszczeniem, ruch po 500 ms 0. Surowe klawisze: `keydown` strony 0, kontrolny 1, `scrollY` 745 bez zmian, ten sam `activeElement` i adres. Kursor: `hCursor` 0 w bezruchu, 65567 po ruchu, znów 0. Mysz: modal otwarty, bez `/watch`. `measurements.jsonl` bez `jbv=`, adresu i tytułu.
- `tools/check-netflix-screens.ps1`: kod 0 w ostatnim przebiegu, `logs\netflix-screens-evidence-20261031-155138`. **Wynik przerywany:** ten sam kod produktu 3 PASS i 2 FAIL, zawsze krok `watch-history-back` (`modal` bez chwilowego `browse`). Bundle z `baseline_revision` na tej samej instalacji: 2 PASS i 3 FAIL, ten sam powód, więc nie wywołuje tego ta zmiana. Próbki są małe. Wpis w `deferred`.
- `tools/check-browserhost-action.ps1`: kod 0, `logs\browserhost-action-evidence-20261031-155252`.
- `tools/check-browserhost-e2e.ps1`: kod 0, 5 faz, 11 pass, 0 fail, 0 skipped, `logs\browserhost-e2e-20261031-155310\report.jsonl`.
- Po przebiegach: kopii profilu i kopii instalacji brak, `apps.json.restore-bak` brak, `MediaStation` nie działa.
- Zrzuty obejrzane na przebiegu `netflix-dpad-evidence-20261031-152542`, tym samym kodzie produktu: `ring-row.png` i `ring-modal.png` mają biały obrys z ciemną obwódką, cały na karcie i na przycisku `Play`. `mouse.png` ma ring na `Play`, a kliknięta karta pod modalem ma dodatkowo jasną obwódkę. To nie jest ring: końcowa kontrola widzi jeden ring na `play-button`, a `activeElement` (`a`) nie ma inline `box-shadow`, `outline` ani `:focus-visible`. Jej źródła nie ustalono; to prawdopodobnie styl strony po prawdziwym kliknięciu.

**Nie dotyczy na tym etapie.** TV i fizyczny pilot sprawdza odbiór epiki. `pointer: allowed` ma testy jednostkowe i test C#, a żywej kontroli nie przeszedł, bo plan jej nie wymaga.

**Mutacje: 17 z 17 oblanych, kod przywrócony, testy znów przechodzą.**

| Mutacja | Oblane | Przykład |
|---|---|---|
| `up`/`down` bez pomijania rzędu bez widocznych kart | 3 | `focus.test.ts`: pomija rząd bez widocznej karty |
| Wybór w sąsiednim rzędzie bez najbliższego `x` | 8 | `focus.test.ts`: najbliższy środek x, nie ten sam indeks |
| Klik przycisku także, gdy następna karta jest na ekranie | 10 | `focus.test.ts`: prawo na karcie widocznej, bez przycisku |
| Drugi klik w trakcie przewijania | 2 | `focus.test.ts`: ruch po oknie docelowym, bez drugiego kliku |
| Ring nie idzie na `next` przy przewijaniu | 9 | `focus.test.ts`: ring od razu na następnej karcie |
| Modal: cel spoza modalu | 37 | `driver.test.ts`: otwarty modal bez celów |
| Modal: `add-to-my-list` z karty jako cel | 5 | `focus-modal.test.ts`: akcje kolejno |
| Modal: `tabindex="-1"` jako cel | 4 | `focus-modal.test.ts`: wiersze po top z tolerancją 8 px |
| `ok` zdejmuje ring w modalu | 2 | `focus-modal.test.ts`: OK na akcji, ring zostaje |
| Surowy klawisz bez `stopImmediatePropagation` | 43 | `bundle.dom.test.ts`: surowa strzałka bez skutku |
| Surowy klawisz połyka też pole tekstowe | 4 | `raw-keys.test.ts`: nad polem input przechodzi |
| Surowy klawisz połyka na `/watch` | 5 | `driver.test.ts`: /watch przechodzi |
| `mousemove` bez porównania współrzędnych | 2 | `idle-cursor.test.ts`: sztuczny mousemove |
| Kursor bez terminu 3000 ms | 6 | `idle-cursor.test.ts`: po IDLE_CURSOR_MS znów go chowa |
| `allowed` ignorowane | 1 | `runtime.test.ts`: pointer allowed, bez arkusza i nasłuchu |
| `preventDefault` na zdarzeniu myszy | 4 | `idle-cursor.test.ts`: zdarzenia myszy dochodzą do strony |
| `scale` w ringu | 1 | `focus.test.ts`: ring zmienia tylko box-shadow i promień |

## Plan Change Log

- Ring poza ekranem. Design Notes, pkt 2 mówi o najbliższym `x` kotwicy, a macierz o pierwszej widocznej karcie w rzędzie. Macierz należy do intent contract, więc wygrywa: karta w DOM, ale poza ekranem daje pierwszą widoczną, a karta odłączona najbliższy stary `x`. Zapis w AD-6.
- `tools/check-netflix-screens.ps1` jest przerywany także na bundle'u z `baseline_revision`. Narzędzia nie ma w Code Map, więc zostaje bez zmian, z wpisem w `deferred`. Kryterium „PASS” jest spełnione tylko częścią przebiegów, nie każdym.

- Koordynator, po przeglądzie, zastępuje drugi wpis tego rejestru: `tools/check-netflix-screens.ps1` jest zmienione, bo plan ma je w Verification i w kryteriach. `browse` w kroku `watch-history-back` jest opcjonalne, a kontrola czeka tylko na `modal`. Inny wpis w tym miejscu dalej oblewa przebieg. Oba przebiegi występują: `browse`, `modal` oraz sam `modal`.
- Koordynator: pozycje `deferred` z implementacji usunięte, bo obie są rozstrzygnięte i trafiłyby do ledgera jako otwarte: przerywany FAIL narzędzia (wpis wyżej) i `x` kotwicy w animacji (`slots`).
- Przegląd: ponad Code Map dochodzi menu sezonów (`dropdown-menu`, `dropdown-menu-item`), bo bez niego pilot nie wybierze sezonu, a J1 tego wymaga. Dochodzą też `slots` i kotwice per rząd w silniku oraz zamknięcie modalu przez OK w żywej kontroli.
- `BrowserHostTests.Support.cs`: `Harness` dostaje opcjonalny parametr `app`, potrzebny testowi `Pointer` na poziomie hosta. Poza listą plików z Code Map, bez zmiany zachowania.
- Przegląd kontrolny: rzędy otwartego menu sezonów to toggle i pozycje, a nie same pozycje, bo jedynym wyjściem bez Back był wybór sezonu. Z toggle w menu wchodzi się teraz tylko strzałką w dół. Poza Code Map: komentarz w `web/page/runtime/main.ts` i test w `web/page/runtime/screen.test.ts`, bez zmiany zachowania.

## Review Triage Log

### 2026-10-31 — Review pass
- verdicts: 40 findings — high 0, medium 9, low 25, false 4, maybe-false 2
- findings:
  - `[low]` `[patch]` Blind: memlog i plan mówią, że narzędzie ekranów zostało bez zmian — potwierdzone; memlog poprawiony, plan rozstrzyga Plan Change Log.
  - `[low]` `[patch]` Blind: kryterium PASS nie ma dowodu na zmienionym narzędziu — potwierdzone; 4 przebiegi z kodem 0 w Verification.
  - `[medium]` `[patch]` Blind: „dalej niż ósma karta” nigdy nie było porównane, bo `fromMark` było puste, a wynik oznaczenia szedł do `[void]` — potwierdzone; nieudane oznaczenie to problem, puste `fromMark` przechodzi tylko przy odłączonej karcie, test serii sprawdza dokładną kartę.
  - `[medium]` `[patch]` Blind: modal nadpisuje kotwicę strony, więc strzałka po zamknięciu skacze na pierwszy rząd — potwierdzone odczytem `place` i `enter`; kotwice per rząd i test z prawdziwym modalem.
  - `[low]` `[reject]` Blind: `onScreen` tylko przy zmianie pary, więc `title` przed modalem albo modal zastąpiony modalem zostaje bez ringu do klawisza — prawda, ale klawisz stawia ring bez kliknięcia, a poprawka to stan modalu w driverze i wołanie przy każdym sprawdzeniu, sprzeczne z wierszem macierzy o zniknięciu elementu.
  - `[medium]` `[patch]` Blind: `vertically` czyta `x` karty w animacji — potwierdzone, pomiar pokazuje przelot ~1800 px; `slots` ze stanu spoczynku, test kolumny w trzech chwilach animacji.
  - `[low]` `[reject]` Blind: klawisz między OK a modalem zużywa `clicked`, a drugie OK klika ponownie — prawda, ale okno ma 120-144 ms, drugi klik tej samej karty nic nie psuje, a poprawka to nowy stan oczekiwania.
  - `[medium]` `[patch]` Blind: menu sezonów nie ma celów, a surowe klawisze są połknięte — potwierdzone pomiarem; rzędy z `dropdown-menu-item`, po OK ring na przycisku, żywy krok przeszedł.
  - `[low]` `[patch]` Blind: brak testu `pointer` na poziomie hosta — potwierdzone; `Pointer_from_the_app_reaches_the_page_config`, mutacja na sztywne `Blocked` go oblewa.
  - `[low]` `[patch]` Blind: AD-8 mówi o podpowiedzi tylko dla Shella — potwierdzone; AD-8 i wiersz tabeli nazywają PageRuntime.
  - `[low]` `[reject]` Blind: wyjątki surowych klawiszy (`/watch`, pole) bez żywego sprawdzenia — prawda, ale testy je pokrywają, a żywe użycie mają `verify` wpisów 10 i 13, które te ścieżki budują.
  - `[low]` `[reject]` Blind: wyjątek `onScreen` znika bez śladu — prawda, tak samo jak `recognizeScreen`; rzadkie, a poprawka to nowy kanał logu.
  - `[low]` `[reject]` Blind: klawisze i kursor tylko w głównej ramce, bez zapisu — prawda, ale Netflix nie prowadzi nawigacji przez ramki, a `start` z wpisu 6 działa tak od początku.
  - `[low]` `[patch]` Blind: brak zrzutu ringu na treści modalu — potwierdzone; `ring-modal-content.png`, obejrzany, ring cały na odcinku.
  - `[low]` `[patch]` Blind: słabe asercje testu zniknięcia elementu i końca „modal serialu” — potwierdzone; przypięte do `thumbs-rate-button` i `previewModal-closebtn`.
  - `[medium]` `[patch]` Edge: `focus.ts`, góra i dół w animacji — ta sama poprawka co wiersz Blind (`slots`).
  - `[low]` `[reject]` Edge: `driver.ts`, klawisz po OK przed modalem — ten sam powód co wiersz Blind.
  - `[medium]` `[patch]` Edge: menu sezonów — ta sama poprawka co wiersz Blind.
  - `[maybe-false]` `[reject]` Edge: po `section-expand` karty mogą mieć dalej `tabindex=-1` — na serialu pomiar daje 14 → 17, wszystkie `0`. Film niezmierzony; rozstrzyga klik na filmie, a nawet wtedy szkodą byłyby tylko dalsze propozycje, czyli `low`.
  - `[medium]` `[patch]` Edge: modal nadpisuje kotwicę — ta sama poprawka co wiersz Blind.
  - `[maybe-false]` `[reject]` Edge: strona nadpisuje `adoptedStyleSheets` przy nieruchomej myszy — pomiar: strona nie ma arkuszy (0 przed nami), a po 4 s nasz jest; rozstrzygnęłaby strona, która je podmienia, a skutek to widoczny kursor, czyli `low`.
  - `[low]` `[reject]` Edge: rząd bez widocznych kart między ringiem a celem daje fałszywy FAIL kontroli — prawda, ale wszystkie zmierzone rzędy mają widoczne karty, a porażka jest głośna.
  - `[low]` `[patch]` Edge: memlog o narzędziu ekranów — ta sama poprawka co wiersz Blind.
  - `[medium]` `[patch]` Gap: testy „ostatniej pozycji” używają modalu bez celów — nowy test z prawdziwym modalem bez OK, stare testy mają tytuły o pustym modalu.
  - `[low]` `[patch]` Gap: nic nie pilnuje `clicked = null` po przywróceniu — nowy test bez klawisza między modalami; mutacja go oblewa.
  - `[low]` `[patch]` Gap: brak `Allowed` przez hosta — ta sama poprawka co wiersz Blind.
  - `[low]` `[patch]` Gap, inne: dokumenty o narzędziu ekranów — ta sama poprawka co wiersz Blind.
  - `[medium]` `[patch]` Gap, inne: kotwica to też wada zachowania — ta sama poprawka co wiersz Blind.
  - `[low]` `[reject]` Intent: `npm test` nie pokazuje kursora ani układu na prawdziwej stronie — prawda, jsdom nie ma układu ani kursora; dowód jest w żywej kontroli (`GetCursorInfo`, prostokąty).
  - `[low]` `[reject]` Intent: test myszy na bundlu biegnie bez nasłuchu kursora, bo jsdom nie ma `replaceSync` — prawda, ale `idle-cursor.test.ts` to pokrywa, a żywy klik `mouse_event` otwiera modal.
  - `[low]` `[reject]` Intent: trzymana strzałka stoi na końcu okna do 1 s — to wiersz macierzy; przy 120 ms giną 1-2 powtórzenia na stronę, a bieg dalej trwa.
  - `[low]` `[reject]` Intent: zakres surowych klawiszy (wyjątki z planu, też bramka i logowanie) — prawda, ale hook i tak połyka te klawisze w `app` + `web`, więc nic się nie cofa.
  - `[false]` `[reject]` Intent: kursor ukryty od startu to więcej niż „w bezruchu” — AD-8 definiuje `blocked` jako ukryty w bezruchu i widoczny po ruchu, a bez ruchu od startu to właśnie bezruch.
  - `[false]` `[reject]` Intent: nieruchomy kursor otwiera podgląd Netflixa — pomiar: kursor na środku ekranu, przewinięcie 4 rzędów, 0 `mousemove`, 0 `mouseover`, 0 podglądów; podgląd daje tylko prawdziwy ruch nad kartę.
  - `[low]` `[reject]` Intent: góra z treści modalu trafia geometrycznie, np. na `add-to-my-list` — prawda, macierz mówi tylko „wraca na akcje”, a OK na tym przycisku wymaga świadomego klawisza; poprawka to osobna gałąź.
  - `[false]` `[reject]` Intent: `div[role=dialog]` nie jest modalem — pomiar wpisu 7: stale jest taki element bez `data-uia`, więc po `role` nie wolno rozpoznawać.
  - `[false]` `[reject]` Intent: pole tekstowe po OK nie jest zrobione — `description` wpisu 10 to zleca.
  - `[low]` `[patch]` Intent: OK na akcji modalu tylko w jsdom — potwierdzone; żywa kontrola zamyka modal przez `right` i OK. Część o `pointer: allowed` na żywo zostaje jako ryzyko.
  - `[low]` `[patch]` Intent: AD-8 — ta sama poprawka co wiersz Blind.
  - `[low]` `[patch]` Intent: dokumenty przeczą diffowi — ta sama poprawka co wiersz Blind.

### 2026-10-31 — Review pass
- verdicts: 56 findings — high 0, medium 1, low 47, false 3, maybe-false 5
- findings:
  - `[low]` `[reject]` Blind: OK klika kartę z ringiem, która wyszła poza ekran — prawda przy karuzeli przesuniętej myszą, ale to rzadkie połączenie myszy z pilotem, a poprawka wymaga nowego API silnika, bo w trakcie przewijania ring legalnie stoi poza ekranem.
  - `[maybe-false]` `[reject]` Blind: stała lista `ACTIONS` pomija `thumbs-up/down/wayup` i `add-to-remind-me` — rozstrzygnąłby pomiar DOM po OK na ocenie, a tej plan zabrania w żywej kontroli. Nawet gdyby tak było, klawisz stawia ring od nowa, a przycisków oceny i przypomnienia nie ma w J1, więc to `low`.
  - `[low]` `[patch]` Blind: otwarte menu sezonów nie ma wyjścia poza wyborem — potwierdzone; rzędy to teraz toggle i pozycje, a OK na toggle zamyka menu, także na żywo.
  - `[low]` `[patch]` Blind: test „modal serialu” używa układu filmu — potwierdzone; test ma odcinki szerokości 947, po jednym w wierszu, i kartę niżej.
  - `[low]` `[patch]` Blind: OK na treści modalu nie ma żadnego testu — potwierdzone; testy OK na `titleCard--container` i `section-expand`.
  - `[low]` `[patch]` Blind: narzędzia fixture'ów gubią `aria-expanded` i role menu — potwierdzone; obie listy je przyjmują, test na oczyszczonym otwartym menu.
  - `[low]` `[reject]` Blind: po zamknięciu modalu otwartego bez OK ring znika mimo „Nigdy nie znika” — prawda, ale macierz planu to opisuje („Karty brak: bez ringu do klawisza”), a pierwszy klawisz stawia ring bez kliku; poprawka to nowa gałąź dla rzadkiej ścieżki.
  - `[maybe-false]` `[reject]` Blind: powrót z `/watch` gubi kotwice i `clicked` — rozstrzygnąłby pomiar przebudowy `/browse` po Back, który należy do wpisu 12. Skutek to ring na innym rzędzie, czyli `low`.
  - `[low]` `[patch]` Blind: krok 6 nie sprawdza stanu po każdym klawiszu — potwierdzone; `Assert-Ring` i `inModal` na krawędzi, po OK na toggle i w drodze do zamknięcia.
  - `[low]` `[patch]` Blind: przy modalu kontrola nie porównuje `activeElement` i adresu — potwierdzone; porównuje, na żywo `sameActive` i `sameHref` true.
  - `[low]` `[patch]` Blind: nikt nie oglądał ringu na pozycji menu — potwierdzone; zrzut `ring-season-item.png`, obejrzany. Lista ucina ring po bokach, zostają paski u góry i u dołu. To ryzyko w Auto Run Result, bo pełny obrys wymaga wariantu ringu w silniku.
  - `[low]` `[patch]` Blind: nieaktualny nagłówek kontroli ekranów — potwierdzone; opisuje dwie tolerancje.
  - `[low]` `[patch]` Blind: nieużywane `$repeatDelayMs` i `$repeatIntervalMs` — potwierdzone grepem; usunięte.
  - `[low]` `[patch]` Blind: kontrakt `onScreen` przeczy `resend` — potwierdzone; komentarz i AD-6 poprawione, test sprawdza wołanie po `resend`.
  - `[low]` `[patch]` Blind: komentarz kroku 9 przeczy pomiarowi, a podgląd pod myszą nie jest modalem — komentarz poprawiony. Podgląd odrzucony: wymaga jednoczesnej myszy i pilota, a poprawka potrzebuje pomiaru i selektora.
  - `[false]` `[reject]` Blind: `isTextField` myli pola w shadow DOM — `ignoreRawKeys` działa tylko przy driverze, a jedyny to Netflix, którego pole wyszukiwania w fixture'ach to zwykły `input` bez shadow root.
  - `[low]` `[reject]` Edge: `driver.ts:149`, modal przed akcjami — wiersz macierzy („Bez przycisku: pierwsza strzałka stawia ring”), a pomiar daje `play-button` od razu.
  - `[low]` `[reject]` carried Edge: `driver.ts:149`, `title` przed modalem — zapis z poprzedniego przeglądu, kod ten sam.
  - `[low]` `[reject]` Edge: `driver.ts:122-125`, OK usuwa element — wiersz macierzy „Modal: OK”, klawisz stawia ring od nowa; test dodany przy `section-expand`.
  - `[maybe-false]` `[patch]` Edge: `driver.ts:72`, otwarty toggle bez pozycji — stanu nie zmierzono, ale ta sama poprawka co menu sezonów go usuwa: ring zostaje na toggle, a OK zamyka menu; test dodany.
  - `[low]` `[reject]` Edge: `driver.ts:120-122`, OK poza ekranem — ten sam powód co wiersz Blind.
  - `[low]` `[reject]` carried Edge: `driver.ts:132-138`, klawisz między OK a modalem — zapis z poprzedniego przeglądu, kod ten sam.
  - `[maybe-false]` `[reject]` Edge: `focus.ts:108`, karta okna podmieniona przed terminem — pomiar mówi, że znikają tylko dalekie karty po drugim kliku; rozstrzygnęłoby śledzenie DOM przy przewijaniu w lewo. Skutek to jedno potknięcie ringu, czyli `low`.
  - `[low]` `[reject]` Edge: `focus.ts:13`, animacja dłuższa niż `PAGE_MS` pod obciążeniem — pomiar ma 190 ms zapasu, a poprawka to odczyty stabilności i limit; skutkiem jest ring na pierwszej widocznej karcie, nie błąd.
  - `[low]` `[reject]` Edge: `focus.ts:177-182`, klik zignorowany albo inny skok — nie występuje w pomiarze (zawsze 7 kart), a poprawka to nowy timer; następny klawisz stawia ring.
  - `[low]` `[reject]` carried Edge: `runtime.ts:50`, tylko główna ramka — zapis z poprzedniego przeglądu, kod ten sam.
  - `[false]` `[reject]` Edge: `raw-keys.ts:13-16`, shadow DOM — ten sam powód co wiersz Blind.
  - `[low]` `[patch]` Edge: `sanitize-fixture.mjs:68-74`, `aria-expanded` — ta sama poprawka co wiersz Blind.
  - `[low]` `[reject]` carried Edge: `check-netflix-dpad.ps1:655-659`, rząd bez widocznych kart — zapis z poprzedniego przeglądu, kod ten sam.
  - `[low]` `[patch]` Edge: `check-netflix-dpad.ps1:727-732`, martwe zmienne — ta sama poprawka co wiersz Blind.
  - `[low]` `[patch]` Edge: `check-netflix-dpad.ps1`, krawędź, OK na toggle, droga do zamknięcia — ta sama poprawka co wiersz Blind.
  - `[medium]` `[patch]` Gap: OK na akcji modalu nie pilnuje pamięci karty — nowy test przez OK na zamknięciu; mutacja zapisu `clicked` go oblewa.
  - `[low]` `[patch]` Gap: najnowsza kotwica po powrocie do rzędu — nowy test A, B, A i modal; mutacja bez `anchors.delete` go oblewa.
  - `[low]` `[patch]` Gap: ponowne `onScreen` z ringiem w modalu — nowy test zmiany `modal` na `title` i odwrotnie; mutacja bez warunku go oblewa.
  - `[low]` `[patch]` Gap: testy kubełka modalu nic nie sprawdzają — test ma samotne karty poza wierszem; mutacja selektora go oblewa.
  - `[low]` `[patch]` Gap: OK na akcji sprawdzane przy zamkniętym menu — test otwiera menu; mutacja warunku `MENU_ITEM` go oblewa.
  - `[low]` `[patch]` Gap, inne: `main.ts:9` wskazuje zły wiersz — komentarz nazywa test, a nie numer wiersza.
  - `[low]` `[patch]` Gap, inne: tytuł testu serialu — ta sama poprawka co wiersz Blind.
  - `[maybe-false]` `[patch]` Gap, inne: toggle bez pozycji — ta sama poprawka co wiersz Edge.
  - `[low]` `[patch]` Gap, inne: `aria-expanded` w `CLOSED_ATTRIBUTES` — ta sama poprawka co wiersz Blind.
  - `[low]` `[reject]` carried Intent: `npm test` nie pokazuje kursora ani układu — zapis z poprzedniego przeglądu.
  - `[low]` `[reject]` carried Intent: test myszy na bundlu bez nasłuchu kursora — zapis z poprzedniego przeglądu.
  - `[low]` `[reject]` Intent: karuzela w serii strzałek to model z pomiaru — prawda, a prawdziwą karuzelę sprawdza żywa kontrola; jsdom nie ma układu.
  - `[low]` `[reject]` carried Intent: zakres surowych klawiszy, także bramka i logowanie — zapis z poprzedniego przeglądu.
  - `[low]` `[reject]` Intent: `raw-keys` nie sprawdza `isTrusted` — prawda, ale żadna zmierzona ścieżka Netflixa nie steruje sobą sztucznymi klawiszami, a warunek byłby dodatkową gałęzią bez pokazanej szkody.
  - `[low]` `[reject]` carried Intent: wyjątki surowych klawiszy bez żywego sprawdzenia — zapis z poprzedniego przeglądu.
  - `[low]` `[reject]` carried Intent: wynik serii zależy od tempa, ring stoi na końcu okna — zapis z poprzedniego przeglądu.
  - `[low]` `[reject]` Intent: na żywo odległość trzymanej strzałki bywa wnioskowana — karta znika z DOM dopiero po drugim kliku, czyli po ponad 8 kartach, a test jednostkowy przypina dokładną kartę.
  - `[low]` `[reject]` carried Intent: góra z treści modalu trafia geometrycznie — zapis z poprzedniego przeglądu.
  - `[false]` `[reject]` carried Intent: kursor ukryty od startu to nie „w bezruchu” — zapis z poprzedniego przeglądu, AD-8 tak to definiuje.
  - `[low]` `[reject]` Intent: AD-6 i AD-8 zmienia ten sam diff, bez bramki — prawda, ale AD-6 jest w Code Map, a każda zmiana ma zapis w `.memlog.md`, więc widać ją przy odbiorze; poprawka to zmiana procesu.
  - `[low]` `[patch]` Intent: OK na `titleCard` nie pada na żadnej powierzchni — ta sama poprawka co wiersz Blind o treści modalu, w jsdom; na żywo tytułu nie wolno uruchamiać.
  - `[low]` `[reject]` Intent: dodatki ponad tekst ticketu — każdy ma źródło w macierzy albo w Plan Change Log, a menu sezonów wymaga J1.
  - `[low]` `[reject]` Intent: opcjonalne `browse` luzuje dowód 7.8 — prawda, ale pomiar ma oba przebiegi, a inny wpis w tym miejscu dalej oblewa kontrolę.
  - `[low]` `[reject]` Intent: granice rzędów nie są sprawdzane na żywo — `verify` przypisuje je do `npm test`, gdzie mają testy.
  - `[low]` `[reject]` Intent: `title.html` to ten sam film co `modal.html`, a serial buduje test — zapisane w Implementation Notes, a żywa kontrola trafia na oba rodzaje modalu.

## Design Notes

**Silnik.** Driver buduje rzędy przy każdej akcji, więc silnik nie trzyma odniesień do DOM poza kartą z ringiem, kotwicą i oknem przewijania.

```ts
export interface FocusRow {
  key: Element;                        // tożsamość rzędu między akcjami
  items: readonly HTMLElement[];       // kolejność dokumentu, także poza ekranem
  page?(delta: -1 | 1): boolean;       // klik przewijania; false, gdy nie ma dokąd
}
```

`move(rows, key)`:
1. `inView(row)` = `paging` rzędu, gdy trwa, a inaczej `items` z `width > 0`, `left >= 0`, `right <= innerWidth`.
2. Ring na liście i widoczny: pkt 3 albo 4. Inaczej: kotwica `{key, x}` wskazuje rząd z widocznym elementem, to najbliższy `x` w nim; bez niej pierwszy widoczny w pierwszym rzędzie, który go ma. Bez przesunięcia. Wszystkie puste: `set(null)`.
3. `left`/`right`: `next = items[i + delta]`. `next` w `inView`: `set(next)`. Trwa `paging` albo brak `next`: stoi. Inaczej `row.page?.(delta)` zwraca `true`: zapis okna, `set(next)`. W przeciwnym razie stoi.
4. `up`/`down`: od `index + delta` w tym kierunku pierwszy rząd z niepustym `inView`, element o najbliższym środku `x`. Bez rzędu stoi.

Okno: `n` = liczba elementów `inView` przed kliknięciem; dla `right` `items.slice(i+1, i+1+n)`, dla `left` `items.slice(max(0, i-n), i)`. `WeakMap<Element, {until, window}>`, `until = win.performance.now() + PAGE_MS`, `PAGE_MS = 1000` (pomiar: stabilnie od ~810 ms). Okno z odłączonym elementem albo po terminie wypada, a dalej liczy się geometrię. Kotwica zapisuje się w `set` przy elemencie z listy rzędów, czyli `move` przekazuje `key`. `set(el)` zostaje dla drivera, a kotwicy nie rusza. `scrollIntoView({block:'center', inline:'nearest'})` zostaje, bo nie rusza karuzeli (pomiar) i przewija wiersz oraz modal w oknie. `FocusWindow` dostaje `innerWidth` i `performance`.

`isInView(el)` to pkt 1 bez `paging`, dla pamięci `clicked`.

**Driver.**

```ts
const ACTIONS = '[data-uia="play-button"], [data-uia="add-to-my-list"], [data-uia="thumbs-rate-button"], [data-uia^="audio-toggle"], [data-uia="previewModal-closebtn"]';
const CONTENT = '[data-uia="dropdown-toggle"], [data-uia="titleCard--container"]:not([tabindex="-1"]), [data-uia="section-expand"]';
const CARD_ITEM = '[data-uia="titleCard--container"]';
```

Rzędy modalu: pierwszy to `ACTIONS` bez elementów wewnątrz `CARD_ITEM`, `key: modal`, bez `page`. Dalej `CONTENT` pogrupowane po `getBoundingClientRect().top` z tolerancją 8 px, `key` to pierwszy element grupy. Rzędy strony: `ROW`, `key: section`, `items` to `CARD`, `page` klika `carousel-hawkins-{left|right}-button`, gdy jego `width > 0`.

`onAction`:
- `modal = querySelector(MODAL)`. `focused` = `current()`, a przy modalu tylko, gdy `modal.contains(current())`.
- `ok` z `focused`: `click()`. Przy modalu ring zostaje. Bez modalu `clicked = focused`, `set(null)`, jak we wpisie 7.
- Bez modalu, `focused === null`, `clicked` na ekranie (`isInView`): `set(clicked)`, `clicked = null`, koniec. Tak jak dziś.
- `ok` bez `focused`: wejście jak strzałka, bez kliku (`move(rows, 'up')`, które nie mając ringu na liście, stawia pierwszy).
- Reszta: `move(rows, key)`.

`onScreen(screen, api)`: gdy modal jest, a ring nie jest w nim, `move(modalRows, 'up')`. Gdy modalu nie ma, `name` to `browse` albo `search`, ringu nie ma, a `clicked` na ekranie: `set(clicked)`, `clicked = null`. `screen.ts` woła to tylko przy zmianie pary. `title`, `modal`, `browse` przy zamknięciu karty przechodzi przez ten sam warunek.

`passesRawKeys({ location })`: ścieżka bez prefiksu języka pasuje do `WATCH_PATH`. Prawdziwy obszar `/watch` należy do wpisu 13, a tu ma zostać nietknięty.

**Surowe klawisze `raw-keys.ts`.** `win.addEventListener(type, handler, true)` dla `keydown`, `keypress`, `keyup`. Skrypt startowy biegnie przed stroną, więc ten listener jest pierwszy. `handler`: klawisz w zbiorze i bez modyfikatora, cel nie jest polem tekstowym (`isContentEditable`, `localName` w `input|textarea|select`), `passes()` zwraca `false`: `preventDefault()` i `stopImmediatePropagation()`. Tylko przy driverze.

**Kursor `idle-cursor.ts`.** `const sheet = new win.CSSStyleSheet(); sheet.replaceSync('* { cursor: none !important; }')`, `document.adoptedStyleSheets` z dopisanym arkuszem przy każdym ukryciu, gdy go nie ma, a pokazanie to `sheet.disabled = true`. Całość w `try/catch` przy starcie: brak API nie może zatrzymać runtime. Listenery `mousemove`, `mousedown`, `wheel` na `win`, capture, `passive`, bez `preventDefault`. `mousemove` z tymi samymi `screenX`, `screenY` co ostatnio nic nie robi. Pierwszy `mousemove` po starcie zapisuje pozycję jako punkt odniesienia i też nic nie robi, bo Chromium wysyła go bez ruchu. `setTimeout` jak w `screen.ts`.

Działa dla każdej usługi `web` z `pointer` różnym od `allowed`, także bez drivera, bo AD-8 mówi o `app` + `web`.

**Żywa kontrola, rozszerzenie `tools/check-netflix-dpad.ps1`.** `GetCursorInfo`, `SetCursorPos`, `mouse_event` przez P/Invoke. Stan sondy dostaje: liczbę elementów z ringiem w całym dokumencie (`[style*="box-shadow"]` porównane z tokenem), `data-uia` elementu z ringiem, czy jest w modalu, `scrollY`, `activeElement`, numer karty w rzędzie, `scrollWidth`.
- Wybór: pierwszy rząd z widocznym przyciskiem `right` (szerokość > 0), a bez niego kod 2. Do niego idą strzałki `down`.
- 3a. `down` do tego rzędu, `up` o jeden, `down` wraca. Każdy: ring o jeden rząd dalej, `x` karty bliski poprzedniemu, ta sama szerokość kart.
- 3b. 8 × `right` co 300 ms: indeks rośnie o 1, po pierwszym przejściu za krawędź `left` przycisku ma szerokość > 0. Po 1200 ms ring jest na ekranie. 8 × `left`: ring wraca na poprzednią stronę.
- 4. Trzymana strzałka przez co najmniej 3 s na tym rzędzie: `repeat` zgadza się z `pageActionDelivered`, jeden ring, na ekranie po 1200 ms od puszczenia, karta inna niż wyjściowa, `scrollWidth` bez zmian.
- 5. OK: po 2 s ring na `play-button`, w modalu. `right` po akcjach do `previewModal-closebtn`, po każdym: ring w modalu, `data-uia` w oczekiwanej kolejności (bez `thumbs-rate` i `add-to-my-list`, gdy ich nie ma), bez OK. `left` z powrotem na `play-button`. `down`: ring na `titleCard--container` albo `dropdown-toggle`, `scrollY` się zmienia, a element jest w ekranie. `up` wraca. OK nie pada w tym kroku, poza zamknięciem kliknięciem sondy.
- 5a. Zaufane klawisze sondy przy modalu (`Escape`, `ArrowDown`): modal zostaje, `scrollY` bez zmian. Sonda zamyka modal, po 1 s ring na klikniętej karcie, bez klawisza.
- 5b. `ArrowDown`, `Tab`, `Enter` przez własne `Input.dispatchKeyEvent`, na `/browse`: `scrollY`, `activeElement`, `location.href` bez zmian. Kontrola zapisuje, że odebrany `keydown` na stronie to 0.
- 6. Kursor: `SetCursorPos` na środek okna, 4 s bez ruchu: `GetCursorInfo.hCursor` to 0. `mouse_event` przesuwa o 5 px: po 300 ms `hCursor` różny od 0. Po 4 s znów 0. Zapis w `measurements.jsonl`.
- 7. Mysz: `SetCursorPos` na środek widocznej karty, `mouse_event` lewy przycisk: do 8 s `jbv` i modal. Zrzut `mouse.png`, zamknięcie sondą. Karta to ta z rzędu pod ringiem, a tytuł się nie odtwarza.
- 8. `Home`, jak dotąd. Zrzuty `ring-row.png`, `ring-modal.png`.

Kod 0 = PASS, 1 = FAIL, 2 = nie dotyczy z powodem. Numery kart i `jbv` nie trafiają do dowodów poza tym, co jest dziś.

## Verification

Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), zidentyfikowane 2026-10-31. Zadanie `MediaStation-PauseMeasure` jest w stanie `Ready`, a `foreground.lock` brak. Sondy planowania zostawiały kopię profilu w `%TEMP%`, bo Edge nie zdążał się zamknąć. Kopie są usunięte ręcznie, a po przebiegach nie ma żadnej.

**Commands:**
- `npm ci` w `web/` -- kod 0.
- `dotnet build MediaStation.slnx -c Release` -- 0 ostrzeżeń, 0 błędów.
- `dotnet test MediaStation.slnx -c Release --no-build` -- wszystko przechodzi, 0 pominiętych.
- `npm test`, `npm run typecheck`, `npm run build:page` w `web/` -- kod 0.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` -- kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` -- kod 0 albo 2 z powodem w planie.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-screens.ps1` -- kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-action.ps1` -- kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-e2e.ps1` -- kod 0.

**Mutacje (każda ma oblać właściwy test, kod przywrócony):** `up`/`down` bez pomijania rzędu bez widocznych kart; wybór w sąsiednim rzędzie bez najbliższego `x`; klik przycisku także, gdy następna karta jest na ekranie; drugi klik w trakcie przewijania; ring nie idzie na `next` przy przewijaniu; modal: cel spoza modalu; modal: `add-to-my-list` z karty jako cel; modal: `tabindex="-1"` jako cel; `ok` zdejmuje ring w modalu; surowy klawisz bez `stopImmediatePropagation`; surowy klawisz połyka też pole tekstowe; surowy klawisz połyka na `/watch`; `mousemove` bez porównania współrzędnych; kursor bez terminu 3000 ms; `allowed` ignorowane; `preventDefault` na zdarzeniu myszy; `scale` w ringu.

**Manual checks (if no CLI):**
- Obejrzeć `ring-row.png`, `ring-modal.png`, `mouse.png`: biały obrys z ciemną obwódką, cały na karcie i na przycisku modalu. TV i fizyczny pilot sprawdza odbiór epiki.

**Weryfikacja końcowa koordynatora, po poprawkach z przeglądu (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-10-31, świeża publikacja).** Ta tabela zastępuje liczby z Implementation Notes. `foreground.lock` nie istniał przed przebiegami. Fizyczny pilot i TV: niedostępne w tym przebiegu, sprawdza je odbiór epiki.

| Polecenie | Wynik |
|---|---|
| `npm ci`, `npm test`, `npm run typecheck`, `npm run build:page` w `web/` | kody 0; 24 pliki, 835 testów przechodzi |
| `dotnet build MediaStation.slnx -c Release` | kod 0; 0 ostrzeżeń, 0 błędów |
| `dotnet test MediaStation.slnx -c Release --no-build` | kod 0; 1844 przechodzi, 0 pominiętych |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0 |
| `tools/check-netflix-dpad.ps1` | kod 0, PASS, 2 przebiegi: `netflix-dpad-evidence-20261031-162637` (serial bez menu sezonów, krok ma „nie dotyczy”), `-163256` (krok menu sezonów przeszedł) |
| `tools/check-netflix-screens.ps1` | kod 0, PASS, 4 przebiegi na zmienionym narzędziu; ostatni `netflix-screens-evidence-20261031-162758`. Wcześniejsze: `-160117`, `-160346` z `browse`, `modal`, a `-160232` z samym `modal` |
| `tools/check-browserhost-action.ps1` | kod 0, PASS; `browserhost-action-evidence-20261031-162913` |
| `tools/check-browserhost-e2e.ps1` | kod 0, 5 faz, 11 pass, 0 fail, 0 skipped; `browserhost-e2e-20261031-162932` |
| `git diff --stat <baseline_revision> -- src` | tylko `BrowserHost.Launch.cs`, `BrowserLaunch.cs` |

Przebieg `162637`: trzymane 3100 ms, 23 `repeat`, 24 `pageActionDelivered`, RTT `evaluate` p50 2,13 ms, max 17,97 ms z 28 próbek. Oznaczona karta wypadła z DOM (`markConnected: false`), więc ring przeszedł co najmniej przez dwie strony; po puszczeniu jeden ring, na ekranie, rząd bez zmian. Surowe klawisze: `keydown` strony 0, kontrolny 1, `scrollY` 745 bez zmian, ten sam `activeElement` i adres. Kursor: `hCursor` 0, po ruchu 65567, znów 0. OK na `previewModal-closebtn` zamyka modal, a ring wraca na kliknięty `standard-card` bez klawisza. Klik `mouse_event` otwiera modal, bez `/watch`. Przebieg `163256`, menu sezonów: `opened` true, `closed` true, ring na `dropdown-toggle`, `watch` false.

Po przebiegach nie ma działającego MediaStation, kopii profilu ani `apps.json.restore-bak`.

Zrzuty obejrzane. `ring-row.png`: biały obrys z ciemną obwódką na karcie, układ rzędu bez zmian. `ring-modal.png`: ring na `Play` w modalu. `ring-modal-content.png`: ring cały na odcinku, bez przycięcia. Zrzuty zostają poza repo, w `%LOCALAPPDATA%\MediaStation\logs`, bo pokazują tytuły.

**Sondy przeglądu (surowe CDP bez `Runtime.enable`, kopia profilu, bez odtwarzania).** Menu sezonów: `aria-expanded="true"` na przycisku, `ul[data-uia="dropdown-menu"][role=menu]`, `li[data-uia="dropdown-menu-item"][role=menuitem]`, `tabindex=0`, zwykły `click()` wybiera sezon i zamyka listę. `section-expand` na serialu: 14 → 17 kart, wszystkie `tabindex=0`. Kursor nieruchomy na środku, przewinięcie 4 rzędów: 0 `mousemove`, 0 `mouseover`, 0 podglądów.

**Mutacje przeglądu: 8 z 8 oblanych, kod przywrócony.** Najnowsza kotwica w ogóle zamiast wśród podanych rzędów; żywy `x` zamiast `slots`; `slots` bez wyrównania w lewo; `clicked` bez zerowania; pozycje menu nie są rzędami; reguła menu bez warunku `aria-expanded`; brak ringu na przycisku po OK; `Pointer` na sztywno `Blocked`.

**Weryfikacja przeglądu kontrolnego, po poprawkach (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-10-31, świeża publikacja).** Ta tabela zastępuje liczby z tabeli wyżej. `foreground.lock` nie istniał przed przebiegami, a `MediaStation-PauseMeasure` było w stanie `Ready`. Fizyczny pilot i TV: niedostępne w tym przebiegu, sprawdza je odbiór epiki.

| Polecenie | Wynik |
|---|---|
| `npm ci`, `npm test`, `npm run typecheck`, `npm run build:page` w `web/` | kody 0; 24 pliki, 847 testów przechodzi |
| `dotnet build MediaStation.slnx -c Release` | kod 0; 0 ostrzeżeń, 0 błędów |
| `dotnet test MediaStation.slnx -c Release --no-build` | kod 0; 1844 przechodzi, 0 pominiętych |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0; `page\runtime.js` ma `add-to-my-list` |
| `tools/check-netflix-dpad.ps1` | kod 0, PASS; `netflix-dpad-evidence-20261031-165719`, serial z menu sezonów |
| `tools/check-netflix-screens.ps1` | kod 0, PASS; `netflix-screens-evidence-20261031-165840` |
| `tools/check-browserhost-action.ps1` | kod 0, PASS; `browserhost-action-evidence-20261031-170014` |
| `tools/check-browserhost-e2e.ps1` | kod 0, 5 faz, 11 pass, 0 fail, 0 skipped; `browserhost-e2e-20261031-170033` |
| `git diff --stat <baseline_revision> -- src` | tylko `BrowserHost.Launch.cs`, `BrowserLaunch.cs` |
| `web/page/dist/runtime.js` | ma `add-to-my-list`; nie ma `__msDeliver`, `Tytuł`, `findForbidden`, `browse-page-sections` |

Przebieg `165719`: trzymane 3100 ms, 23 `repeat`, 24 `pageActionDelivered`, RTT `evaluate` p50 2,56 ms, max 12,32 ms z 28 próbek, ruch po 500 ms 0. Menu sezonów: `opened`, `closedWithoutChoice`, `closed` true, ring na `dropdown-toggle`, `watch` false. Surowe klawisze przy modalu: modal zostaje, `scrollY` 0, ten sam `activeElement` i adres, ring bez zmian. Na `/browse`: `keydown` strony 0, kontrolny 1, `scrollY` 745 bez zmian. Kursor: `hCursor` 0, po ruchu 65567, znów 0. OK na `previewModal-closebtn` zamyka modal, a ring wraca na kliknięty `standard-card` bez klawisza. Klik `mouse_event` otwiera modal, bez `/watch`. `measurements.jsonl` bez `jbv=` i adresu.

Po przebiegach nie ma działającego MediaStation ani `apps.json.restore-bak`.

Zrzuty obejrzane, z przebiegu `165719`. `ring-row.png`: biały obrys z ciemną obwódką, cały na karcie. `ring-modal.png`: ring cały na `Play`. `mouse.png`: `Play` z ringiem, biały na białym przycisku, a kliknięta karta pod modalem ma jasną obwódkę opisaną w Implementation Notes. `ring-season-item.png`: **ring przycięty po bokach przez listę**, widoczne paski u góry i u dołu pozycji. Zrzuty zostają poza repo, w `%LOCALAPPDATA%\MediaStation\logs`, bo pokazują tytuły.

**Mutacje przeglądu kontrolnego: 11 z 11 oblanych, kod przywrócony.** OK w modalu zapisuje `clicked`; kotwica bez przeniesienia na koniec; `onScreen` bez warunku ringu w modalu; modal bez własnego kubełka kart; OK na akcji przy otwartym menu idzie na toggle; toggle poza rzędami otwartego menu; OK na treści modalu zdejmuje ring; oczyszczanie gubi `aria-expanded`; oczyszczanie gubi role menu; strażnik odrzuca `aria-expanded`; `resend` bez `onScreen`.

## Auto Run Result

Status: built. Maszyna: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`). To drugi, kontrolny przegląd. Ticket nie jest oznaczony jako `done`: robi to orkiestrator. Pilota i TV nie było, więc sprawdza je odbiór epiki.

**Podsumowanie.** Fokus na Netfliksie chodzi w czterech kierunkach po rzędach i kartach, a za krawędzią ekranu przewija karuzelę. Przy otwartym modalu fokus zostaje w nim: najpierw akcje, potem treść, a przy otwartym menu toggle i sezony. Po zamknięciu modalu ring wraca na kliknięty tytuł. Surowe klawisze nawigacji nie działają poza `/watch` i polem tekstowym. Kursor znika po 3 s bezruchu, a mysz działa normalnie, także przy `pointer: allowed` z `apps.json`, które zostawia kursor widoczny. Ten przegląd dodał wyjście z menu sezonów bez wyboru.

**Pliki całej zmiany.**
- `web/page/runtime/focus.ts`, `focus.test.ts` -- `move`, `isInView`, okno przewijania, `slots`, kotwice per rząd.
- `web/page/runtime/raw-keys.ts`, `raw-keys.test.ts` -- połykanie surowych klawiszy nawigacji.
- `web/page/runtime/idle-cursor.ts`, `idle-cursor.test.ts` -- kursor w bezruchu przez konstruowany arkusz.
- `web/page/runtime/driver.ts`, `screen.ts`, `runtime.ts` z testami, `bundle.dom.test.ts` -- `onScreen`, `passesRawKeys`, `pointer`, dowód na bundlu.
- `web/page/runtime/main.ts` -- komentarz nazywa test zamiast numeru wiersza.
- `web/page/drivers/netflix/driver.ts`, `driver.test.ts`, `focus-modal.test.ts` -- rzędy strony, modalu i menu sezonów.
- `web/scripts/sanitize-fixture.mjs`, `web/page/drivers/netflix/fixture-guard.ts`, `sanitize-fixture.test.ts`, `fixtures/modal.html`, `fixtures/title.html` -- nowe wartości, otwarte menu w oczyszczaniu, fixture'y ze zrzutu.
- `src/MediaStation.App/Hosts/Browser/BrowserLaunch.cs`, `BrowserHost.Launch.cs`, `tests/MediaStation.Core.Tests/BrowserHostTests.Launch.cs`, `BrowserHostTests.Support.cs` -- `pointer` w configu strony.
- `tools/check-netflix-dpad.ps1` -- żywa kontrola całego zakresu, stan po każdym klawiszu w modalu, wyjście z menu bez wyboru.
- `tools/check-netflix-screens.ps1` -- `browse` opcjonalne w `watch-history-back`, nagłówek zgodny z kodem.
- `architecture-mediastation/architecture-mediastation.md`, `.memlog.md` -- AD-6, AD-8, zapis decyzji i pomiarów.

**Wyniki przeglądu.** 56 zgłoszeń: 0 high, 1 medium, 47 low, 3 false, 5 maybe-false. Bez `intent_gap`, `bad_plan` i odroczeń. Każde zgłoszenie ma wiersz w Review Triage Log.
- Poprawione: 17 wpisów, 1 medium (test pamięci karty przy zamknięciu pilotem) i 16 low.
- Odrzucone jako `low`, z powodem w Triage Log: OK na karcie poza ekranem (2 wiersze); brak ringu po zamknięciu modalu otwartego bez OK; modal przed akcjami; OK usuwający element; karta poza terminem `PAGE_MS`; klik o innym skoku; model karuzeli; `isTrusted`; wnioskowana odległość trzymanej strzałki; AD-6 i AD-8 bez bramki; dodatki ponad ticket; opcjonalne `browse`; granice rzędów na żywo; fixture'y z jednego filmu.
- Przeniesione bez zmian z poprzedniego przeglądu jako `low`: `title` przed modalem; klawisz między OK a modalem; tylko główna ramka; rząd bez widocznych kart w kontroli; `npm test` a kursor i układ; test myszy na bundlu; zakres surowych klawiszy; wyjątki bez żywego sprawdzenia; zależność serii od tempa; góra z treści modalu.
- Odrzucone jako `maybe-false`: lista `ACTIONS` a ocena i przypomnienie; powrót z `/watch`; karta okna podmieniona przed terminem. Dwa dalsze wiersze `maybe-false` o pustym menu usunęła poprawka menu.
- Odrzucone jako `false`: shadow DOM (2 wiersze); kursor ukryty od startu.

**Follow-up review: nie.** Przebieg kontrolny poprawił 0 high, 1 medium i 16 low, a kolejny przegląd zaleca się tu tylko po poprawce `high`.

**Weryfikacja.** Tabela przeglądu kontrolnego w Verification: 847 testów `web`, 1844 testy .NET, build, typecheck, publikacja, cztery żywe kontrole z kodem 0, 11 mutacji.

**Ryzyka, które zostają.**
- TV, fizyczny pilot i dystans 3 m sprawdza odbiór epiki. Kontrole używają `keybd_event`, kopii profilu i monitora tej maszyny.
- Ring na pozycji menu sezonów jest przycięty po bokach przez listę: widać paski u góry i u dołu. Pozycję da się rozpoznać, ale to nie jest pełny `focus-ring-injected`. Do oceny z 3 m przy odbiorze.
- Pozycja „See All Episodes” jest w menu widoczna, a nie sprawdzono, czy pilot na nią trafia.
- Przyciski rozwinięcia oceny i `add-to-remind-me` nie są celem fokusu, a stanu po OK na ocenie nie mierzono, bo kontrola nie klika oceny.
- OK na karcie poza ekranem otwiera ją, gdy karuzelę przesunęła mysz.
- `pointer: allowed` ma testy, ale nie ma żywego przebiegu.
- Wyjątki surowych klawiszy na `/watch` i nad polem tekstowym nie są sprawdzone na żywo. Sprawdzą je `verify` wpisów 10 i 13.
- Back przy otwartym menu sezonów rozstrzyga wpis 12: wg jego reguły zamknie cały modal.
- OK na `titleCard` w modalu zostawia nowy modal bez ringu do pierwszego klawisza, a ten klawisz stawia ring bez kliku. Na żywo OK na treści modalu nie pada, bo kontrola nie uruchamia tytułu.
- `section-expand` na filmie nie jest zmierzone, więc dalsze propozycje mogą być nieosiągalne.
- Kontrole otwierały modale na prawdziwym koncie na kopii profilu, a modal sam gra podgląd. Wpływu podglądu na historię konta nie mierzono. Krok menu sezonów zależy od karty, więc część przebiegów ma „nie dotyczy”.
- Node 24.20.0 jest poniżej `engines` (>=24.22.0); npm tylko ostrzega.

