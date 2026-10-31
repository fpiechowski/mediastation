---
title: 'Tracer: D-pad przesuwa fokus po `/browse`, a OK otwiera kartę'
type: 'feature'
ticket: '7'
created: '2026-10-31'
status: done
baseline_revision: 'f59c2a99856cfbf3a73369c8e52bc06247fc8557'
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
      Rozjazd wersji Vitest: `web/package.json` ma 5.0.4, a Stack 5.0.5, i nie ma tego w ledgerze.
    evidence: |-
      Memlog epiki zostawił to dla sweepu, ale `deferred-work.md` nie ma takiego wpisu, więc sweep może tego nie podjąć. Istniało przed tą zmianą.
    location: >-
      web/package.json; architecture-mediastation/architecture-mediastation.md, Stack
    severity: low
  - summary: >-
      Zastój wątku strony na `/watch` nadal nie jest zmierzony, więc akcje z trzymanej strzałki mogą tam wykonać się naraz.
    evidence: |-
      Pozycja przeniesiona z wpisu 6. Na `/browse` RTT w czterech przebiegach to p50 1,7-2,4 ms i max 2,75-150 ms, a dostarczenia kończą się przed puszczeniem klawisza. Wpis 7 nie odtwarza tytułu, żeby nie zapisywać historii konta. Rozstrzyga pomiar RTT przy trzymanej strzałce na `/watch` we wpisie 13.
    location: >-
      src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs (DeliverActionAsync); wpis 13
    severity: medium (unverified)
  - summary: >-
      Strażnik fixture'ów zwalnia z listy dozwolonej `class`, `id` i dalszy ciąg komentarza po znaczniku, a nie spotkał jeszcze prawdziwego zrzutu.
    evidence: |-
      Tytuł w `id` albo w komentarzu po `Odtworzone ręcznie` przejdzie, o ile nie pasuje do wzorca surowego tekstu. Nie wiadomo, czy zrzut Netflixa ma tam taką treść. Rozstrzyga przegląd pierwszego zrzutu we wpisie 8; wtedy też okaże się, czy lista atrybutów i wzorzec `href` nie są za ciasne.
    location: >-
      web/page/drivers/netflix/fixture-guard.ts; wpis 8
    severity: medium (unverified)
  - summary: >-
      Strażnik fixture'ów nie sprawdza też wartości `data-uia`, `aria-labelledby`, `role`, `type`, `lang`, `tabindex`, `aria-hidden` i `aria-modal`, a `href` przyjmuje dowolną ścieżkę małymi literami. DW-82 wymienia tylko `class`, `id` i komentarz.
    evidence: |-
      `STRUCTURAL_ATTRIBUTES` przepuszcza każdą wartość tych atrybutów, o ile nie pasuje do wzorca surowego tekstu, a `ALLOWED_HREF` przyjmuje np. `/tytul-filmu`. Nie wiadomo, czy zrzut Netflixa ma tam tytuł albo nazwę profilu. Rozstrzyga przegląd pierwszego zrzutu we wpisie 8.
    location: >-
      web/page/drivers/netflix/fixture-guard.ts:10,15; wpis 8
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Problem:** Wpis 6 dostarcza `action` do strony, ale handler tylko loguje, więc pilot niczego na Netfliksie nie rusza, bundle nie ma drivera, a repo nie ma fixture'a DOM ani strażnika jego treści.

**Approach:** PageRuntime przekazuje `action` ServiceDriverowi `netflix` wybranemu po `config.service`. Silnik fokusu w runtime rysuje `focus-ring-injected` na karcie, driver daje selektory i mapę klawiszy: lewo i prawo chodzą po widocznych kartach jednego rzędu, OK klika kartę z fokusem. Testy biegną w jsdom na pierwszym fixture `/browse`, który przechodzi test strażnika. Maszyna planowania: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`).

## Boundaries & Constraints

**Always:**
- Driver używa wyłącznie API PageRuntime: bez CDP, bez `__ms*`, bez bindingu (AD-6). Selektory Netflixa są tylko w `web/page/drivers/netflix/`.
- Runtime i driver czytają DOM przez przekazane okno (`win.document`, `win.innerWidth`, `win.getComputedStyle`), nigdy przez globale, i dopiero przy `action`: skrypt startowy biegnie przed `documentElement`.
- Podświetlenie to dokładnie `box-shadow` z tokenu `focus-ring-injected`, inline na elemencie, z `important`. Promień bierze z elementu, a przy zerowym ustawia fallback tokenu. Bez `transform`, skali, cienia, nowego węzła DOM i bez `el.focus()`. Zejście z karty przywraca poprzednie wartości stylu inline.
- Wartości ringu w kodzie mają test zgodności z `DESIGN.md`.
- Fixture ma tylko treść z listy dozwolonej strażnika. Strażnik sprawdza każdy plik `web/page/drivers/netflix/fixtures/*.html`, także przyszłe.
- Żywa kontrola działa na własnej kopii `profiles\netflix` i kopii instalacji, czeka na `foreground.lock`, a kopię profilu i `apps.json` sprząta i przywraca w `finally`. Wybór profilu to klik sondy tylko w tej kopii.
- Tytuły, nazwy profili i adresy nie trafiają do repo ani do `measurements.jsonl`. Zrzuty ekranu leżą poza repo, w `%LOCALAPPDATA%\MediaStation\logs`.

**Never:**
- `Runtime.enable`, nowy global na stronie, `SW_HIDE`.
- Góra i dół między rzędami, przewijanie karuzeli, zawężenie fokusu do modalu, ignorowanie surowych klawiszy, kursor (wpis 9). Nagłówek i wyszukiwanie (wpis 10). Fokus na profilu (wpis 11). Rozpoznawanie ekranów, komunikat `screen`, zmiana `PageProtocol.Parse`, kolejne fixture'y (wpis 8). `back` (wpis 12). Klawisze `/watch` (wpis 13).
- Zmiany w `src/`, `InputPolicy` i w plikach ticketów. Oznaczanie ticketu jako `done`.
- Odtwarzanie tytułu w żywej kontroli (historia oglądania konta).

## I/O & Edge-Case Matrix

| Scenariusz | Stan / wejście | Oczekiwane | Obsługa błędów |
|---|---|---|---|
| Pierwsza strzałka | `service: netflix`, brak fokusu, dowolna z czterech strzałek | Ring na pierwszej widocznej karcie pierwszego rzędu z widoczną kartą, wiersz przewinięty `scrollIntoView({block:'center'})`, wynik `handled` | Brak |
| Prawo i lewo | Fokus na karcie `i` | Ring na `i±1`, tylko jeden element ma ring, poprzedni odzyskuje styl inline | Brak |
| Krawędź | Fokus na pierwszej lub ostatniej widocznej karcie | Ring stoi, `handled` | Brak |
| Karta poza ekranem | Karta z `right > innerWidth`, `left < 0` albo `width: 0` | Nie jest celem | Brak |
| Góra, dół z fokusem | Fokus na karcie | Ring stoi, `handled` | Brak |
| OK z fokusem | Ring na karcie | Dokładnie jeden `click()` na tej karcie | Brak |
| OK bez fokusu | Brak fokusu, karty są | Ring na pierwszej karcie, bez `click()` | Brak |
| Otwarty modal | `[data-uia="modal-motion-container-DETAIL_MODAL"]` w DOM | Strzałka i OK bez kliknięcia i bez ruchu, ring zdjęty, `handled` | Po zamknięciu modalu strzałka stawia ring |
| Karta usunięta | Karta z fokusem ma `isConnected: false` | Strzałka działa jak bez fokusu, OK tylko stawia ring | Bez wyjątku |
| Brak kart | Ekran bez rzędów (`profiles`, `watch`) | Nic się nie dzieje, `handled` | Bez wyjątku |
| Promień | Karta z `border-radius: 12px`; karta z `0px` | Bez zmiany promienia; inline `4px`, przywrócone po zejściu | Brak |
| Układ | Ring założony i zdjęty | Te same dzieci i węzły DOM, brak `transform` | Brak |
| Zły `payload` | Klucz spoza pięciu | Rzut, wynik `error`, driver niewywołany | Istniejący handler |
| Wyjątek drivera | `onAction` rzuca | Wynik `error`, następna akcja działa | `bridge.deliver` |
| Usługa bez drivera | `service: browserhost-sample`, `constructor` | `console.info('[MediaStation] action <key>')`, `handled` | Brak |
| Netflix bez śladu | `service: netflix` | Brak wywołania `console.info` | Brak |
| Bundle | IIFE z fixture'em i wyrażeniem hosta | Ring po `up`, ruch po `right`, klik po `ok`, bez nowych kluczy `window` | Brak |
| Strażnik | Każdy rodzaj zabronionej treści z Design Notes | Lista naruszeń nie jest pusta | Czysty fixture: pusta |

</intent-contract>

## Code Map

- `web/page/runtime/runtime.ts:37-74` -- `start`, handler `action` (linie 66-71): tu dochodzi wybór drivera. `ACTION_KEYS` zostaje. `Object.hasOwn` chroni przed `constructor` w `config.service`.
- `web/page/runtime/main.ts` -- wejście bundla, dokleić rejestr `{ netflix: netflixDriver }`. `web/scripts/build-page.mjs` bez zmian: esbuild sam dołącza driver.
- `web/page/runtime/bridge.ts:121-152` -- `deliver`, wyjątek handlera daje `error`. Nie zmieniać. `envelope.ts` nie zmieniać.
- `web/page/runtime/runtime.test.ts:8-40` -- fałszywe okno bez DOM; `config.service` to tam `netflix`, a testy logu oczekują `console.info`, więc przejść na `browserhost-sample` tam, gdzie test dotyczy logu.
- `web/page/runtime/bundle.test.ts` -- `service: 'netflix'`, asercja `[MediaStation] action up` przejdzie na usługę bez drivera. Plik jest w `exclude` tsconfig, bo używa API Node.
- `web/page/drivers/netflix/manifest.json` -- `driverVersion` zostaje `0.0.0` (test `BrowserHostTests.PageMessages.cs:89` to osobny przykład, ale zmiana nie jest potrzebna). `web/.../manifest.json` trafia do publish przez `MediaStation.App.csproj:65`; fixture'y nie trafiają (glob na `manifest.json`).
- `web/vitest.config.ts` -- zostaje `environment: 'node'`, jsdom wybiera komentarz `// @vitest-environment jsdom` w pliku testu. Uaktualnić komentarz.
- `web/tsconfig.json` -- `types: ["vite/client"]` daje `?raw` i `import.meta.glob`, więc testy drivera nie potrzebują API Node. `include` obejmuje `page`.
- `web/package.json` -- wersje przypięte dokładnie. Rozjazd Vitest 5.0.4 ze Stack 5.0.5 zostaje dla sweepu.
- `tools/check-browserhost-action.ps1` -- wzór całego skryptu kontroli: `Wait-ForegroundLock`, kopia instalacji, `Get-RunEntries`, `Invoke-PageEvaluate`, `Install-Recorder`, `Save-Evidence`, sprzątanie, kody 0/1/2. Dalej ma dawać PASS, bo `browserhost-sample` nie ma drivera. Bez zmian.
- `tools/pause-measure.ps1:131-152,172-179,446-452` -- wykrywanie ekranu (`limit`, `login`, gate) i kopia profilu robocopy z wykluczeniami (`$ExcludedProfileDirs`).
- `architecture-mediastation/architecture-mediastation.md` -- AD-6 linie 151-162, AD-7 wiersz „Handler `action`”, AD-13 Tests linia 382, Stack linie 502-520. `architecture-mediastation/.memlog.md`.
- `ux-mediastation/DESIGN.md:28,27,97,139-146` -- `focus: '#FFFFFF'`, `focus-halo: '#0F1012'`, `injected-fallback: 4px`, `css: 'box-shadow: 0 0 0 5px {colors.focus}, 0 0 0 8px {colors.focus-halo}'`.

**Pomiar DOM `/browse` (sonda planowania, Edge na kopii profilu, 1920×1080, 2026-10-31, UM760).**
- Wiersz: `section[data-uia="carousel-row-section-1"]`, kolejne numery w kolejności dokumentu. 7 wierszy i 80 kart wyrenderowanych na starcie.
- Wewnątrz: `div[data-uia="carousel-scroller"]` (`overflow: clip visible`), przyciski `button[data-uia="carousel-hawkins-left-button"]`, `...-right-button`, w wierszu z 2 kartami o `rect` 0.
- Karta: `a[data-uia="progress-card"]` albo `a[data-uia="standard-card"]`, `href="/browse?…"`, `tabindex="-1"`, `aria-label` = tytuł, `display: flex`, `border-radius: 12px`, w środku `div`, `div`, `img`. Rozstaw 8 px, więc ring 8 px mieści się w odstępie.
- Pierwszy wiersz bywa „kontynuuj” z 2 kartami, x = 60 i 316, y = 987 przy wysokości 1080, więc dolna krawędź jest pod ekranem; `scrollIntoView({block:'center'})` dało y = 470. Drugi wiersz ma 13 kart, a ósma ma x = 1853, szerokość 248, więc wychodzi poza ekran.
- `a.click()` otwiera modal: `location.search` dostaje `jbv`, w DOM pojawia się `div[data-uia="modal-motion-container-DETAIL_MODAL"][role="dialog"]`, zamyka go `[data-uia="previewModal-closebtn"]`. Na stronie stale jest też inny `div[role="dialog"][aria-modal="true"]` bez `data-uia`, więc po `role` nie wolno rozpoznawać modalu.
- Gate: `button[data-uia^="profile-selector+tile-"]`, pierwszy klik zaraz po pojawieniu się ekranu nie zadziałał, drugi po 8 s przeszedł. Przyczyny nie zmierzono; ekran ma splash `profile-gate-splash-screen`.

## Tasks & Acceptance

**Execution:**
- [x] `web/package.json`, `web/package-lock.json` -- `jsdom` `30.1.3` w `devDependencies`, przypięty dokładnie, przez `npm install -D -E`. -- Środowisko DOM dla testów drivera.
- [x] `web/page/runtime/focus.ts` (nowy) -- `createFocusEngine(win)` z `current()`, `set(el | null)`, `step(targets, delta)` według Design Notes; stałe ringu z komentarzem wskazującym token. -- Silnik fokusu należy do PageRuntime (AD-6).
- [x] `web/page/runtime/driver.ts` (nowy) -- typy `ServiceDriver { onAction(key, api) }`, `DriverApi { document, viewportWidth(), focus }`. -- Jedyne API drivera.
- [x] `web/page/runtime/runtime.ts`, `main.ts` -- trzeci parametr `start(config, win, drivers = {})`; handler po walidacji woła driver, a bez drivera loguje jak dziś. Zaktualizować nagłówki plików; `PageWindow` dostaje część DOM. -- Przekazanie `action`, brak śladu na Netfliksie.
- [x] `web/page/drivers/netflix/driver.ts` (nowy) -- selektory i mapa klawiszy według Design Notes. -- Logika serwisu.
- [x] `web/page/drivers/netflix/fixtures/browse.html` (nowy) -- minimalny dokument według Design Notes. -- Pierwszy fixture.
- [x] `web/page/drivers/netflix/fixture-guard.ts`, `fixture-guard.test.ts` (nowe) -- `findForbidden(html): string[]` i każdy plik z `import.meta.glob('./fixtures/*.html', {query:'?raw', import:'default', eager:true})`; tabela naruszeń i niepusta lista plików. -- Repo jest publiczne.
- [x] `web/page/runtime/focus.test.ts`, `web/page/drivers/netflix/driver.test.ts` (nowe, `// @vitest-environment jsdom`) -- wiersze macierzy na fixture'e, `getBoundingClientRect` podstawiony na podstawie pozycji karty, `scrollIntoView` podstawiony (jsdom ich nie ma), zgodność stałych ringu z `DESIGN.md` (`?raw`). -- Macierz.
- [x] `web/page/runtime/runtime.test.ts`, `bundle.test.ts` -- usługa bez drivera loguje, `netflix` nie woła `console.info`, wyjątek drivera daje `error`; nowy `web/page/runtime/bundle.dom.test.ts` (`exclude` w tsconfig jak `bundle.test.ts`): bundle na `window` z jsdom i fixture'em, wyrażenie hosta z `tools/fixtures/page-deliver-expression.txt` (`up`, `id: t-1`) i własne dla `right` oraz `ok`. -- Dowód na artefakcie.
- [x] `web/vitest.config.ts`, `web/tsconfig.json` -- komentarz i `exclude`. -- Spójność konfiguracji.
- [x] `tools/check-netflix-dpad.ps1` (nowy) -- żywa kontrola według Design Notes. -- `verify` ticketu.
- [x] `architecture-mediastation/architecture-mediastation.md`, `.memlog.md` -- Stack: wiersz jsdom; AD-13 Tests: jsdom dla testów page bundle na fixture'ach, Shell dalej bez DOM i bez Testing Library; AD-6: `onAction` i inline `box-shadow`; AD-7 „Handler `action`”: przekazanie driverowi, `console.info` tylko bez drivera, wyniki pomiaru RTT; `(decision)` i `(event)` w memlogu. -- `Stack i AD-13 Tests zapisują środowisko DOM`.
- [x] Mutacje według Verification, oblane testy w Implementation Notes. -- Dowód, że testy coś pilnują.

**Acceptance Criteria:**
- Given opublikowana aplikacja na tym komputerze z sesją Netflixa, when na `/browse` padają strzałka, prawo i lewo, then log ma `pageActionDelivered` z tymi klawiszami, a sonda widzi ring z wartościami tokenu na kolejnych kartach jednego rzędu, jeden naraz, bez zmiany rozmiaru i pozycji karty w poziomie.
- Given ring na karcie, when pada OK, then `location.search` ma `jbv` i w DOM jest `modal-motion-container-DETAIL_MODAL`.
- Given modal zamknięty sondą, when pada strzałka, then ring wraca na kartę.
- Given brak sesji, `limit` albo nieodczytany stan strony, when biegnie kontrola, then kod 2 z powodem, a plan zapisuje „nie dotyczy”.
- Given `service` bez drivera, when biegnie `tools/check-browserhost-action.ps1`, then PASS jak w wpisie 6.
- Given strona Netflixa, when padają akcje, then `console.info` nie dostaje wiersza `[MediaStation]`, a `keydown` na stronie to 0.
- Given dodany do `fixtures/` plik ze skryptem, adresem e-mail albo tytułem spoza listy dozwolonej, when biegnie `npm test`, then test pada.
- Given `npm run build:page`, when czytelnik otwiera `web/page/dist/runtime.js`, then plik ma selektor `carousel-row-section` i nie ma treści fixture'a.
- Given `git diff <baseline_revision> --stat`, when czytelnik go przegląda, then `src/`, `tests/` i pliki ticketów poza tym planem są bez zmian.

## Implementation Notes

Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), 2026-10-31, Edge, Node 24.20.0. Pomiar pauzy nie biegł (`foreground.lock` brak).

**Dowody.**
- `npm ci`, `npm run typecheck`, `npm run build:page` -- kod 0. `npm test` -- 18 plików, 322 testy, wszystkie zielone. `dist/runtime.js` ma `carousel-row-section`, nie ma `browse-page-sections` ani `jbv=`.
- `dotnet build MediaStation.slnx -c Release` -- 0 ostrzeżeń, 0 błędów. `dotnet test --no-build` -- 1802 przechodzą, 0 pominiętych.
- `dotnet publish` -- kod 0, `page\runtime.js` ma driver, katalogu `fixtures` nie ma.
- `tools/check-netflix-dpad.ps1` -- kod 0, dwa przebiegi, dowody `logs\netflix-dpad-evidence-20261031-113854` i `-114447`. Ring na indeksach 0, 1, 0 wiersza `carousel-row-section-1`, jedna karta, `transform: none`, promień 12 px, x i rozmiar bez zmian. OK: `jbv` i modal po 131-139 ms, zero ringów. Po zamknięciu sondą `right` przywraca ring. `[MediaStation]` 0, `keydown` 0, `webdriver` false, bez `warn` i `error` poza `appIconMissing`. Gate: 2 kliki sondy.
- Trzymana strzałka 1030 ms: 6 `repeat`, 7 `pageActionDelivered`, indeks stoi. RTT `evaluate` p50 1,7-2,1 ms, max 3,5-4,0 ms na 10 próbkach. Ostatnie dostarczenie 29-32 ms przed puszczeniem klawisza. Zastoju na `/browse` nie ma.
- `tools/check-browserhost-action.ps1` i `tools/check-browserhost-e2e.ps1` -- kod 0.
- `git diff --stat <baseline_revision> -- src tests` -- pusto. Kopia profilu i kopia instalacji usunięte, `apps.json` przywrócony.
- Zrzuty obejrzane: `ring.png` ma biały obrys z ciemną obwódką na pierwszej karcie, `opened.png` otwarty modal bez ringu.

**Kod 2.** Sesja na tym komputerze jest ważna, więc gałęzie braku sesji i `limit` nie zaszły na żywo: `Get-Screen` sprawdzone na faktach podstawionych (login, limit po angielsku i po polsku, error, gate, browse, inny). Zajęty port 9238 dał na żywo kod 2 z powodem.

**Mutacje, każda oblała testy, kod przywrócony.**
- Ring bez zdjęcia poprzedniego: 9 testów, m.in. `tylko jeden element ma ring`.
- `click` przy OK bez fokusu: 2, `OK bez fokusu stawia ring i nie klika`.
- Brak filtra `right <= viewportWidth`: 2, `karta poza ekranem (right > innerWidth)`.
- Brak warunku modalu: 7, `otwarty modal`.
- Driver przy złym `payload`: 3, `zły payload ... driver niewywołany`.
- `console.info` także na `netflix`: 8, `action ... console.info milczy`.
- `border-radius` ustawiony zawsze: 2, `promień 12px zostaje`.
- `scale` w `transform`: 1, `układ: te same węzły, brak transform`.
- Strażnik bez listy dozwolonej tekstu: 6, `tekst spoza listy`.
- Strażnik bez `script`: 1, `element script`.
- Dodany `fixtures/zz-mutation.html` ze skryptem, adresem e-mail albo tytułem spoza listy: po 1, `./fixtures/zz-mutation.html jest czysty`.

**Ryzyka.** Otwarty modal sam startuje podgląd wideo. Kontrola nie odtwarza tytułu, ale wpływu podglądu na historię konta nie mierzono. Pozycje `deferred` wpisu 6 rozstrzygnięte w kodzie: `console.info` tylko bez drivera, zastój na `/browse` nie występuje; `/watch` zostaje dla wpisu 13.

**Weryfikacja końcowa koordynatora, po poprawkach z przeglądu (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-10-31, świeża publikacja).** Ta tabela zastępuje wcześniejsze liczby. `foreground.lock` nie istniał przed przebiegami.

| Polecenie | Wynik |
|---|---|
| `npm ci`, `npm test`, `npm run typecheck`, `npm run build:page` w `web/` | 18 plików, 345 testów przechodzi; kody 0 |
| `dotnet build MediaStation.slnx -c Release` | 0 ostrzeżeń, 0 błędów |
| `dotnet test MediaStation.slnx -c Release --no-build` | 1802 przechodzi, 0 pominiętych |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0 |
| `tools/check-netflix-dpad.ps1` | kod 0, PASS; `netflix-dpad-evidence-20261031-121018` (przed poprawkami też PASS: `-115259`) |
| `tools/check-browserhost-action.ps1` | kod 0, PASS; `browserhost-action-evidence-20261031-121050` |
| `tools/check-browserhost-e2e.ps1` | kod 0, 5 faz, 11 pass, 0 fail, 0 skipped; `browserhost-e2e-20261031-121108` |
| `git diff --stat <baseline_revision> -- src tests` | pusto |

Przebieg `121018`: ring na indeksach 0, 1, 0, po zamknięciu modalu wraca na indeks 1, czyli klikniętą kartę. OK: modal i `jbv` po 120 ms, `jbv` równe karcie z fokusem, zero ringów. `[MediaStation]` 0, `keydown` 0, `webdriver` false. Trzymana strzałka 1030 ms: 6 `repeat`, 7 `pageActionDelivered`. Po przebiegach nie ma działającego MediaStation, kopii profilu ani `apps.json.restore-bak`.

RTT `evaluate` z czterech przebiegów, po 9-10 próbek: p50 1,7-2,4 ms, max 2,75-150 ms. Ostatnie dostarczenie 12-32 ms przed puszczeniem klawisza. Jeden skok do 150 ms nie opóźnił dostarczeń, ale 10 próbek nie wyklucza dłuższych zastojów.

Zrzuty obejrzane. `ring.png`: biały obrys z ciemną obwódką na pierwszej karcie, cały pierścień widoczny. `opened.png` z `121018`: ring stał na drugiej karcie i otworzył się jej tytuł, bez ringu. Na tym zrzucie widać napis dialogowy, więc podgląd w modalu naprawdę gra.

## Plan Change Log

- Driver po `cur.click()` woła też `focus.set(null)`. Design Notes pokazują samo `click()`, a krok 5 kontroli i wiersz macierzy o modalu wymagają zera ringów przy otwartym modalu, który pojawia się dopiero po kliku. Ring zostałby pod modalem do następnego klawisza. Skutek: gdy klik niczego nie otworzy, kolejna strzałka stawia ring na pierwszej karcie.
- `main.ts` ma lokalne `start`, które domyka rejestr, i wywołanie `start(__msPageConfig, window);`, bo `BrowserHostTests.Launch.cs:71` wymaga tego tekstu, a `tests/` ma zostać bez zmian. `start(config, win, drivers)` w `runtime.ts` jest jak w planie.
- `web/vitest.config.ts`, ponad komentarz: `server.fs.allow` na katalog `DESIGN.md`, bo Vite odmawia `?raw` spoza `web/`, oraz `experimental.fsModuleCache: false`, bo z pamięcią `import.meta.glob` nie widział nowego fixture'a i strażnik przechodził.
- Strażnik zabrania też elementu `template`: jego treść nie należy do dokumentu, więc lista dozwolona by jej nie objęła.
- Kontrola czyta wartość ringu z `web/page/runtime/focus.ts`, a przed zrzutem `opened.png` czeka 1,5 s na koniec animacji modalu.

## Review Triage Log

Przegląd po wdrożeniu, wszystkie pozycje naprawione. Dowody w Implementation Notes są sprzed tych poprawek; pełną weryfikację i żywe kontrole po nich robi koordynator.
- Strażnik: każdy atrybut spoza listy budowy strony przechodzi `ALLOWED_TEXT`, `href` ma wzorzec, komentarz musi zaczynać się od znacznika.
- Strażnik czyta pliki z dysku, także podkatalogi, inne rozszerzenia i inne usługi. `experimental.fsModuleCache` usunięty, co zastępuje trzecią pozycję Plan Change Log w tej części. Test jest w `exclude` tsconfig.
- Driver pamięta kartę klikniętą przez OK: pierwszy klawisz po zamknięciu modalu wraca na nią, bez kliku. Zastępuje skutek opisany w pierwszej pozycji Plan Change Log, gdy karta jest nadal widoczna.
- Silnik: `border-radius` zapisany tylko przy fallbacku, `0%` też dostaje fallback. Test porównuje narysowaną wartość z tokenem.
- `main.ts`: komentarz, dlaczego lokalne `start` zostaje.
- Kontrola: nieodczytany stan przy dwóch oczekiwaniach daje kod 2, klawisze idą tylko przy potwierdzonym pierwszym planie, `$script:app` przeżywa wyjątek w `Start-Run`, krok 5 porównuje `jbv` karty z `location.search`, `Assert-Ring` sprawdza promień, opis mówi o podglądzie w modalu.

### 2026-10-31 — Review pass
- verdicts: 51 findings — high 0, medium 7, low 35, false 9, maybe-false 0
- findings:
  - `[false]` `[reject]` Blind: `bundle.dom.test.ts` łapie klucze `window` dopiero po starcie, więc nie wykryje globala ze startu — taki global oblewa `bundle.test.ts`, „owinięty jak w hoście”, który bierze klucze przed uruchomieniem.
  - `[medium]` `[patch]` Blind: tytuł lub nazwa profilu przechodzi w komentarzu, `data-*`, `aria-description` i w `href` — potwierdzone odczytem `fixture-guard.ts`; każdy atrybut spoza listy budowy strony przechodzi listę dozwoloną, `href` ma wzorzec, komentarz musi zaczynać się od znacznika.
  - `[low]` `[patch]` Blind: zakres strażnika węższy niż AD-13 (inna usługa, inne rozszerzenia, podkatalogi) — test czyta dysk po wszystkich `page/drivers/**/fixtures`, a plik inny niż `.html` go oblewa.
  - `[low]` `[reject]` Blind: klawisz między `click()` a modalem stawia ring na pierwszej karcie — prawda, ale okno ma 120-144 ms, a klik innej karty wymaga trzech OK w tym czasie; poprawka to nowy stan oczekiwania.
  - `[medium]` `[patch]` Blind: po OK ginie pozycja, więc zamknięcie modalu wraca na pierwszą kartę — potwierdzone, dotyczy każdego zamknięcia; driver pamięta klikniętą kartę, a żywy przebieg daje indeks 1 po zamknięciu.
  - `[low]` `[reject]` Blind: zmiana selektorów nie jest widoczna w logu, bo brak kart daje `handled` — prawda, ale rzadkie, kontrola to wykrywa, a poprawka wymaga komunikatu page → host, który plan przypisuje wpisowi 8.
  - `[low]` `[reject]` Blind: selektory skopiowane do `check-netflix-dpad.ps1`, brak testu granicy, `DriverApi` daje cały `Document` — sonda musi sama patrzeć na DOM, a rozjazd kończy się głośnym FAIL; test granicy to nowa logika.
  - `[low]` `[patch]` Blind: krok OK nie dowodzi, że otwarła się karta z fokusem — krok 5 porównuje `jbv` karty z `location.search`, bez zapisu numeru; zrzut też to pokazuje.
  - `[low]` `[patch]` Blind: `Assert-Ring` nie sprawdza promienia, a trzymana strzałka nie sprawdza ruchu — promień sprawdzany; ruch w serii odrzucony, bo należy do `verify` wpisu 9, a wiersz ma tu 2 karty.
  - `[low]` `[patch]` Blind: nieodczytany stan daje kod 1 zamiast 2 — potwierdzone w `Wait-For` i kliku bramki; oba miejsca liczą to jako `unread` i kończą kodem 2.
  - `[low]` `[patch]` Blind: przywrócenie `border-radius` kasuje cudze longhandy — zapis i przywrócenie tylko przy fallbacku, z testem.
  - `[low]` `[reject]` Blind: dowody na Node 24.20.0 poniżej `engines` — ten sam stan maszyny co w poprzednich wpisach, nic nie padło, a wersja jest zapisana; poprawka to edycja planu tej budowy.
  - `[low]` `[defer]` Blind: rozjazd Vitest 5.0.4 ze Stack 5.0.5 bez wpisu w ledgerze — istniał przed tą zmianą; pozycja `deferred`.
  - `[low]` `[patch]` Blind: opis kontroli mówi „No title is ever played”, a modal sam startuje podgląd — opis poprawiony. Wpływ podglądu na historię konta nie jest zmierzony, zapisany w ryzykach.
  - `[low]` `[reject]` Blind: brak animacji 150 ms — prawda i zapisane w Design Notes; `transition` to dodatkowy styl na cudzym elemencie, a ruch fokusu działa bez niego.
  - `[low]` `[patch]` Blind: lokalne `start` w `main.ts` wygląda na zbędne — jednowierszowy komentarz wskazuje `BrowserHostTests.Launch.cs:71`.
  - `[low]` `[reject]` Edge: klawisz między `click()` a modalem — ten sam przypadek co wiersz Blind.
  - `[low]` `[reject]` Edge: OK klika kartę ukrytą lub przewiniętą — do wpisu 9 kartę przesuwa tylko mysz, więc rzadkie, a poprawka to nowy strażnik.
  - `[low]` `[reject]` Edge: góra lub dół, gdy karta wypadła z widocznych, skacze na pierwszą — ten sam warunek; poprawka to nowa gałąź.
  - `[low]` `[patch]` Edge: `release` nadpisuje styl `border-radius` strony — ta sama poprawka co wiersz Blind.
  - `[low]` `[reject]` Edge: strona przepisuje `style` karty, a ring znika — pomiar pokazał karty bez atrybutu `style`, więc rzadkie, a poprawka to ponowne nakładanie.
  - `[low]` `[patch]` Edge: promień `0%` bez fallbacku — warunek `parseFloat(radius) === 0`, z testem.
  - `[low]` `[patch]` Edge: `import.meta.glob` nie obejmuje innej usługi i podkatalogów — ta sama poprawka co wiersz zakresu.
  - `[low]` `[patch]` Edge: `//` w atrybucie innym niż `href` — takie atrybuty przechodzą teraz listę dozwoloną.
  - `[low]` `[patch]` Edge: klawisze idą do dowolnego okna, gdy okno aplikacji nie jest na pierwszym planie — teraz wyjątek przed klawiszem.
  - `[low]` `[patch]` Edge: to samo dla shella przed pierwszym OK — czekanie do 5 s i wyjątek.
  - `[low]` `[reject]` Edge: pomiar pauzy bierze blokadę w trakcie kontroli — kontrola trwa ok. 1 min, a zadanie startuje ręcznie; poprawka to nowa logika.
  - `[low]` `[patch]` Edge: wyjątek w `Start-Run` zostawia aplikację, bo ścieżka 8.3 omija przeszukanie — potwierdzone, `TEMP` ma tu `UYTKOW~1`; `$script:app` ustawiane od razu po starcie.
  - `[low]` `[reject]` Edge: przebieg przez północ UTC — ok. 1 min i powtórka rozstrzyga; poprawka to nowa logika.
  - `[medium]` `[patch]` Edge: roszczenie, że tytuł spoza listy zawsze oblewa test — ta sama poprawka co wiersz Blind o strażniku.
  - `[low]` `[patch]` Edge: roszczenie o kodzie 2 przy nieodczytanym stanie — ta sama poprawka co wiersz Blind.
  - `[medium]` `[patch]` Gap: `npm test` nie porównuje narysowanego ringu z tokenem — test porównuje wartość na elemencie z sondą na `FOCUS_RING`.
  - `[medium]` `[patch]` Gap: strażnik nie wie, że glob pominął plik — test czyta dysk, a flaga `fsModuleCache` usunięta; sprawdzone czterema złymi plikami przy włączonej pamięci.
  - `[low]` `[patch]` Gap, inne: longhand `border-radius` — ta sama poprawka co wiersz Blind.
  - `[medium]` `[patch]` Gap, inne: lista dozwolona pomija komentarze i inne atrybuty — ta sama poprawka co wiersz Blind o strażniku.
  - `[low]` `[patch]` Gap, inne: AD-13 mówi o każdej usłudze, a glob tylko o `netflix` — test obejmuje teraz wszystkie usługi.
  - `[low]` `[reject]` Intent: fixture pisany ręcznie, a AD-13 mówi o zapisanych — ticket tego nie rozstrzyga, struktura pochodzi z pomiaru, a fixture'y ze zrzutu buduje wpis 8.
  - `[false]` `[reject]` Intent: log nie dowodzi przekazania driverowi — `verify` mówi o przekazanym `action`, czyli `pageActionDelivered`, a ruch ringu widzi sonda.
  - `[false]` `[reject]` Intent: rejestr z `main.ts` działa tylko w testach bundla — to właśnie jest artefakt, a test wykonuje go z wyrażeniem hosta.
  - `[low]` `[reject]` Intent: filtr widoczności biegnie na podstawionej geometrii, a żywo tylko 2 karty — jsdom nie ma układu; karty poza ekranem dotyczą wpisu 9.
  - `[low]` `[reject]` Intent: zgodność fixture'a z driverem wynika z jednego pomiaru — prawda, ale żywa kontrola sprawdza selektory na prawdziwej stronie; szerszy pomiar daje wpis 8.
  - `[false]` `[reject]` Intent: `npm test` nie pokazuje otwarcia karty — `verify` przypisuje otwartą kartę sondzie, a ta przechodzi.
  - `[false]` `[reject]` Intent: wejście przez `keybd_event`, nie pilot — `AGENTS.md` przypisuje pilota i TV odbiorowi epiki.
  - `[false]` `[reject]` Intent: przycięcie ringu tylko argumentowane — `ring.png` pokazuje cały pierścień na karcie.
  - `[low]` `[reject]` Intent: AD-6 przepisane, choć ticket o to nie prosi — bundle musi mieć wartości, więc stare zdanie było niewykonalne; zmiana jest w memlogu, a zgodności pilnuje test.
  - `[false]` `[reject]` Intent: AD-7 poza referencjami — zapis z wpisu 6 zapowiada to przekazanie, a stary tekst przestałby być prawdą.
  - `[false]` `[reject]` Intent: R2 tylko częściowo, a blokada modalu wchodzi we wpis 9 — R2 pokrywają też wpisy 9 i 10, a bez blokady OK kliknęłoby kartę pod modalem.
  - `[medium]` `[patch]` Intent: czyszczenie ringu po OK zaczyna od pierwszej karty, gdy klik nic nie otworzy — ta sama poprawka co wiersz Blind o pozycji.
  - `[low]` `[reject]` Intent: trzymana strzałka na 2 kartach nie pokazuje postępu — serię sprawdza `verify` wpisu 9.
  - `[false]` `[reject]` Intent: pomiar RTT, ścieżka bez drivera i konfiguracja poza `verify` — RTT i `console.info` zleca `deferred` wpisu 6, ścieżka trzyma kontrolę wpisu 6 bez zmian, a `fs.allow` jest potrzebne testowi zgodności z `DESIGN.md`.
  - `[low]` `[reject]` Intent: gałęzie braku sesji i `limit` tylko na podstawionych faktach — wymagałyby wylogowania konta albo zajęcia ekranów, więc odrzucone; zapisane w ryzykach.

### 2026-10-31 — Review pass
- verdicts: 49 findings — high 0, medium 3, low 34, false 9, maybe-false 3
- findings:
  - `[low]` `[patch]` Blind: polski wzorzec `limit` nie pasuje pod Windows PowerShell — potwierdzone sondą: `Get-Screen` z kontroli pod 5.1 i stroną kodową 1250 dawał `error` na polskim zdaniu o urządzeniach, więc po 60 s kod 2 z mylącym powodem. Wiersz wzorca skopiowany z `tools/pause-measure.ps1:191`; ta sama sonda daje teraz `limit`, a plik nie ma bajtów spoza ASCII.
  - `[medium]` `[patch]` Blind: kontrola nie wymusza powrotu ringu na klikniętą kartę — potwierdzone, po modalu sprawdzana była tylko liczba ringów. Dodane porównanie `jbv` karty z ringiem; PASS na prawdziwym bundlu, FAIL na bundlu bez pamięci.
  - `[low]` `[reject]` Blind: brak progu na opóźnienie ostatniego dostarczenia, a porównanie indeksu stoi na krawędzi rzędu — prawda, wartość jest tylko zapisywana; próg to nowa decyzja bez danych, a serię sprawdza `verify` wpisu 9.
  - `[low]` `[patch]` Blind: testy powrotu nie wychodzą z pierwszego rzędu, a komentarz mówi o drugim — potwierdzone w `driver.test.ts`. Komentarz poprawiony, nowy test z kartą w drugim rzędzie oblewa mutacja `document.querySelector(ROW)`.
  - `[low]` `[reject]` Blind: klawisz między `click()` a modalem gubi pozycję i zostawia ring pod modalem — prawda, gałąź jest nowa, bo ring wraca teraz na klikniętą kartę; okno ma 120-144 ms (w tym przebiegu 131 ms), a poprawka to nowy stan oczekiwania.
  - `[low]` `[patch]` Blind: fallback promienia czyta tylko pierwszy róg — potwierdzone, `0px 12px 12px 0px` dawał 4 px, a zejście usuwało skrót razem z inline longhandem. Warunek sprawdza wszystkie rogi, z testami.
  - `[low]` `[patch]` Blind: rejestr driverów nie jest związany z katalogami usług — potwierdzone, usługa bez wpisu daje `handled` bez działania, a AD-6 nazywało sam katalog przepisem. AD-6 mówi teraz o wpisie w rejestrze; test rejestru odrzucony, bo MVP nie ma drugiej usługi, a `browserhost-sample` celowo nie ma drivera.
  - `[low]` `[reject]` Blind: lokalne `start` w `main.ts` bez zapisanego sprzątania — komentarz i Plan Change Log je tłumaczą, więc nikt się na tym nie potknie; sprzątanie to zmiana asercji C# i aliasu.
  - `[low]` `[reject]` Blind: DW-77 i DW-78 zostają otwarte — prawda, ale wywołanie zabrania zmieniać wpisy ledgera, a ich statusem rządzi orkiestrator; przekazane w Auto Run Result.
  - `[low]` `[reject]` Blind: DW-81 i DW-82 straciły `severity` — prawda, plan ma `medium (unverified)`, a ledger nic; poprawka to edycja tego planu i wpisów ledgera; przekazane w Auto Run Result.
  - `[maybe-false]` `[defer]` Blind: DW-82 pomija część tego, co przepuszcza strażnik — kod zwalnia więcej atrybutów niż wpis, a `href` przyjmuje ścieżkę małymi literami. Rozstrzyga przegląd pierwszego zrzutu we wpisie 8; nowa pozycja `deferred`, `medium (unverified)`.
  - `[low]` `[patch]` Blind: strażnik patrzy tylko w katalogi o nazwie dokładnie `fixtures` — potwierdzone; teraz każdy HTML pod `page/drivers`, a katalog bez względu na wielkość liter. Zły plik w `dumps/` oblewa test.
  - `[low]` `[reject]` Blind: brak animacji 150 ms bez trwałego zapisu — carried prawda i zapisane w Design Notes; `transition` to dodatkowy styl na cudzym elemencie, a ruch fokusu działa bez niego.
  - `[low]` `[patch]` Blind: komentarz w `bundle.dom.test.ts` mówi o zwykłym cudzysłowie, a kod używa escape'a — potwierdzone; komentarz ma znów escape.
  - `[low]` `[patch]` Blind: `$GateClicks` i `$gateClicks` to ta sama zmienna, bo PowerShell nie rozróżnia wielkości liter — potwierdzone; wynik nazywa się `$gateClicksUsed`, a limit został nietknięty.
  - `[low]` `[patch]` Edge: polskie słowa wzorca `limit` pod Windows PowerShell — ta sama poprawka co wiersz Blind.
  - `[low]` `[reject]` Edge: klawisz po `click()`, a przed modalem; trzecie OK klika ponownie — ten sam przypadek co wiersz Blind; trzy OK musiałyby paść w ok. 130 ms.
  - `[low]` `[patch]` Edge: promień z zerowym tylko pierwszym rogiem — ta sama poprawka co wiersz Blind.
  - `[low]` `[reject]` Edge: strona przepisuje `style` karty, a ring znika — carried pomiar pokazał karty bez atrybutu `style`, więc rzadkie, a poprawka to ponowne nakładanie.
  - `[medium]` `[patch]` Edge: ring wraca na inną kartę, a kontrola liczy tylko ringi — ta sama poprawka co wiersz Blind.
  - `[low]` `[reject]` Edge: pomiar pauzy bierze blokadę w trakcie kontroli — carried kontrola trwa ok. 1 min, a zadanie startuje ręcznie; poprawka to nowa logika.
  - `[low]` `[reject]` Edge: przebieg przez północ UTC — carried ok. 1 min i powtórka rozstrzyga; poprawka to nowa logika.
  - `[low]` `[patch]` Edge: zrzut HTML poza katalogiem `fixtures` — ta sama poprawka co wiersz Blind.
  - `[maybe-false]` `[defer]` Edge: tytuł lub nazwa profilu w `data-uia`, `aria-labelledby`, `role`, `type` albo `lang` — ta sama pozycja `deferred` co wiersz Blind.
  - `[low]` `[patch]` Edge: `Tytuł 81234567` i ścieżka ze słowami przechodzą wzorce — potwierdzone. Numer w `ALLOWED_TEXT` ma teraz do 4 cyfr, jak `jbv`, z testem; ścieżka trafia do pozycji `deferred`, bo prawdziwych tras rozstrzyga pierwszy zrzut.
  - `[low]` `[reject]` Edge: roszczenie o kodzie 2, a po `/browse` nieodczytany stan albo późny `limit` daje kod 1 — prawda, ale wynik `run aborted` z powodem nie udaje PASS, okno trwa ok. 1 min, a klasyfikacja wyjątków mogłaby ukryć prawdziwą awarię; zapisane w ryzykach.
  - `[low]` `[reject]` Edge: roszczenie, że zadanie nadal mówi o `import.meta.glob` — prawda, ale poprawka to edycja tego planu, a pierwszy wpis Triage Log zapisuje zmianę.
  - `[false]` `[reject]` Edge: roszczenie, że `vitest.config.ts` zmienia tylko komentarz i `exclude` — trzecia pozycja Plan Change Log zapisuje `server.fs.allow`, więc czytelnik planu tego nie przeoczy.
  - `[low]` `[patch]` Gap: pamięć klikniętej karty działa raz, a nie ma na to testu — mutacja bez `clicked = null` przechodziła; nowy test ją oblewa.
  - `[medium]` `[patch]` Gap: żywa kontrola nie sprawdza powrotu na klikniętą kartę — ta sama poprawka co wiersz Blind.
  - `[low]` `[patch]` Gap, inne: promień z pierwszym rogiem zerowym — ta sama poprawka co wiersz Blind.
  - `[low]` `[patch]` Gap, inne: komentarz o drugim rzędzie nie zgadza się z kodem — ta sama poprawka co wiersz Blind.
  - `[false]` `[reject]` Intent: log nie dowodzi przekazania driverowi — carried `verify` mówi o przekazanym `action`, czyli `pageActionDelivered`, a ruch ringu widzi sonda.
  - `[low]` `[reject]` Intent: filtr widoczności biegnie na podstawionej geometrii, a żywo tylko 2 karty — carried jsdom nie ma układu; karty poza ekranem dotyczą wpisu 9.
  - `[false]` `[reject]` Intent: narysowany ring ocenia tylko człowiek na zrzucie — sonda czyta na żywej karcie wartość tokenu, promień, `transform` i geometrię, a obejrzenie `ring.png` to kontrola ręczna z planu, wykonana w tym przebiegu.
  - `[false]` `[reject]` Intent: `npm test` nie pokazuje otwarcia karty — carried `verify` przypisuje otwartą kartę sondzie, a ta przechodzi.
  - `[low]` `[reject]` Intent: bundle ma driver Netflixa także na `browserhost-sample`, a AD-6 mówi o jednym ServiceDriverze — prawda, ale to tylko strona testowa, która drivera nie wywołuje; osobne bundle to zmiana builda dla usługi, której MVP nie ma.
  - `[low]` `[reject]` Intent: fixture pisany ręcznie, a AD-13 mówi o zapisanych — carried ticket tego nie rozstrzyga, struktura pochodzi z pomiaru, a fixture'y ze zrzutu buduje wpis 8.
  - `[low]` `[reject]` Intent: zgodność fixture'a z driverem wynika z jednego pomiaru — carried prawda, ale żywa kontrola sprawdza selektory na prawdziwej stronie; szerszy pomiar daje wpis 8.
  - `[maybe-false]` `[defer]` Intent: strażnik sprawdzony tylko na przypadkach syntetycznych, a zwolnień jest więcej niż w DW-82 — ta sama pozycja `deferred` co wiersz Blind.
  - `[low]` `[reject]` Intent: „nie dotyczy” obejmuje więcej niż brak sesji (`limit`, brak `pageHello`, bramka, brak kart, mniej niż 2 karty) — prawda, a plan i AC zapisują te przypadki. Kod 2 zawsze drukuje powód, więc nie uchodzi za PASS, a inna mapa werdyktów to więcej niż poprawka.
  - `[low]` `[reject]` Intent: zmiana selektorów przy ważnej sesji daje kod 2, nie FAIL — prawda, więc wcześniejsze zdanie o głośnym FAIL dotyczy tylko rozjazdu drivera i sondy. Rzadkie, a plan zapisuje brak kart jako kod 2; zapisane w ryzykach.
  - `[low]` `[reject]` Intent: gałęzie braku sesji i `limit` tylko na podstawionych faktach — carried wymagałyby wylogowania konta albo zajęcia ekranów, więc odrzucone; zapisane w ryzykach.
  - `[false]` `[reject]` Intent: zasięg to tylko pierwszy rząd z widoczną kartą — ticket mówi „po kartach jednego rzędu”, a góra i dół to wpis 9.
  - `[false]` `[reject]` Intent: własny kafelek, kopia profilu i `keybd_event` to nie ścieżka użytkownika — carried `AGENTS.md` przypisuje pilota i TV odbiorowi epiki, a epika nakazuje własną kopię profilu.
  - `[low]` `[reject]` Intent: AD-6 przepisane, choć ticket o to nie prosi — carried bundle musi mieć wartości, więc stare zdanie było niewykonalne; zmiana jest w memlogu, a zgodności pilnuje test.
  - `[false]` `[reject]` Intent: rzędy i blokada modalu są w driverze, a wpis 9 daje je PageRuntime — silnik jest jeden (`focus.ts`), driver daje mu listę celów, jak zapisuje AD-6, a selektory muszą zostać w driverze. Podział na wpis 9 to sprawa wpisu 9.
  - `[false]` `[reject]` Intent: w diffie są rzeczy spoza intencji — carried RTT i `console.info` zleca `deferred` wpisu 6, bez blokady OK kliknęłoby kartę pod modalem, a `fs.allow` jest potrzebne testowi zgodności z `DESIGN.md`. Powrót na kartę to poprawka przeglądu, a DW-80 do DW-82 dopisał orkiestrator.
  - `[false]` `[reject]` Intent: wyniki żywe są tylko w memlogu i AD-7, a dowody poza repo — pełny zapis jest w Implementation Notes i Verification tego planu, którego ta soczewka nie dostaje, a zrzuty mają zostać poza repo, bo pokazują tytuły.

## Design Notes

**Silnik i driver.** Driver zna selektory, a silnik tylko listę celów.

```ts
// driver.ts (netflix)
const ROW = '[data-uia^="carousel-row-section"]';
const CARD = 'a[data-uia$="-card"]';
const MODAL = '[data-uia="modal-motion-container-DETAIL_MODAL"]';
onAction(key, { document, viewportWidth, focus }) {
  if (document.querySelector(MODAL)) { focus.set(null); return; }
  const cur = focus.current();
  if (key === 'ok' && cur) { cur.click(); return; }
  // widoczne: width > 0, left >= 0, right <= viewportWidth()
  // cele: widoczne karty wiersza `cur.closest(ROW)`, a bez fokusu pierwszy wiersz z widoczną kartą
  const delta = key === 'right' ? 1 : key === 'left' ? -1 : 0;
  focus.step(targets, delta); // brak bieżącego na liście: pierwszy cel, bez przesunięcia
}
```

`current()` zwraca `null`, gdy element ma `isConnected: false`. Ręczny `set(null)` przywraca styl. `step` przy pustej liście zdejmuje ring. `step` z `delta: 0` i bieżącym na liście nic nie zmienia. `set` woła `scrollIntoView({block:'center', inline:'nearest'})` tylko przy zmianie elementu.

Styl: `el.style.setProperty('box-shadow', RING, 'important')`, a przed tym zapis `getPropertyValue` i `getPropertyPriority` dla `box-shadow` i `border-radius`. `border-radius` inline dostaje `4px` tylko, gdy `getComputedStyle(el).borderRadius` to `''` albo `0px`.

Inline `box-shadow` jest dosłownie tokenem. Nakładka `position: fixed` potrzebowałaby węzła w DOM strony i śledzenia przewijania, a `overflow: clip visible` przodka nie tnie ringu w pionie, bo x = 60 i odstęp 8 px mieszczą go w poziomie. `el.focus()` odpada, bo klik działa bez niego (S6, `spike/helpers/s7.mjs:9`), a ring jest jedynym widocznym fokusem. Animacji 150 ms tu nie ma.

**Bez drivera.** `drivers[config.service]`, przez `Object.hasOwn`. Usługa spoza rejestru, czyli `browserhost-sample`, loguje `console.info` jak we wpisie 6, więc `tools/check-browserhost-action.ps1` nie zmienia się. Netflix nie zostawia tego wiersza. To rozstrzyga pozycję `deferred` wpisu 6 o `console.info`.

**Fixture.** `<!doctype html><html lang="pl"><body>` i `div[data-uia="browse-page-sections"]` z dwoma `section`: pierwszy z 2 kartami `progress-card`, drugi z 8 kartami `standard-card`. Struktura jak w pomiarze (scroller, przyciski z `tabindex="-1"`, karta z `href="/browse?jbv=<n>"`, `tabindex="-1"`, `aria-label="Tytuł <n>"`), z pierwszym komentarzem `<!-- Odtworzone ręcznie ze struktury /browse, 2026-10-31; treść to zastępniki. -->`. Bez `img`, `class`, `id`, `style`, `svg`. Modal nie należy do fixture'a; testy dodają `div` z `data-uia` w kodzie.

**Strażnik `findForbidden`.** Zwraca nazwane naruszenia.
- Elementy: `script`, `style`, `noscript`, `iframe`, `object`, `embed`, `link`, `meta`, `base`.
- Atrybuty: `on*`, `style`, `src`, `srcset`, `poster`.
- Tekst surowego pliku, bez rozróżniania wielkości liter: `authurl`, `reactcontext`, `falcorcache`, `\besn\b`, `nfcdie`, `memberguid`, `userguid`, `ownerguid`, `profile-selector+tile-[a-z0-9]`, `switch-profile-`, `https?://`, `//` w `href`, `data:`, `javascript:`, adres e-mail, `nflxso`, `nflxext`, ciąg `{"`.
- Lista dozwolona: każdy węzeł tekstu (bez komentarzy) i każdy `aria-label`, `alt`, `title`, `placeholder`, `value` pasuje do `^(Tytuł|Wiersz|Przycisk|Profil|Akcja) \d+$`. Prawdziwa nazwa profilu i prawdziwy tytuł nie przejdą więc nawet bez znanej listy nazw. Komentarz HTML nie może mieć adresów ani wzorców z listy tekstu, co pokrywa skan surowego pliku.
- Parsowanie: `DOMParser` z jsdom.

**Żywa kontrola `tools/check-netflix-dpad.ps1`.** Windows PowerShell, bez elewacji, port 9238, kafelek `netflix-dpad-check` (`service: netflix`, Edge), profil `profiles\netflix-dpad-check` to kopia `profiles\netflix` robocopy z wykluczeniami runnera, kopia instalacji z publish. Harness wyłączony. Sonda to krótkie połączenia `Runtime.evaluate`, bez `Runtime.enable`. Kod 2, gdy: `foreground.lock` żyje po terminie, MediaStation działa, port zajęty, `profiles\netflix` w użyciu albo brak.

1. Start OK na kafelku, `pageHello {service: netflix, webdriver: false}`. Gate: klik sondy w `button[data-uia^="profile-selector+tile-"]`, do 8 prób co 8 s (kopia, nie wybór produktu). Login albo `limit` (reguły `Get-ScreenFromFacts`): kod 2 z powodem. Brak `a[data-uia$="-card"]` po 60 s: kod 2.
2. Rejestr na opakowaniu `console.info`, jak we wpisie 6. Odczyt stanu sondy: indeks karty z ringiem w wierszu (porównanie `style.boxShadow` z wartością tokenu), `data-uia` wiersza, x, szerokość i wysokość karty, liczba kart z ringiem, `transform`, liczba widocznych kart. Bez tytułów.
3. `right`: ring na indeksie 0. Zrzut `ring.png`. Drugi `right`: indeks 1, gdy są 2 widoczne karty, inaczej błąd. `left`: indeks 0. Każdy: jeden nowy `pageActionDelivered {key}`, jedna karta z ringiem, ten sam `data-uia` wiersza, rozmiar i x bez zmian, `transform: none`.
4. Trzymana strzałka (`right`, czas jak we wpisie 6): liczba `repeat` zgadza się z `pageActionDelivered`, indeks po 500 ms od puszczenia się nie zmienia. W trakcie sonda próbkuje RTT `evaluate` co 100 ms (własne połączenie) i zapisuje max i p50. Opóźnienie ostatniego `pageActionDelivered` względem puszczenia klawisza, z pola czasu logu. To odpowiedź `/browse` na pozycję `deferred` o zastoju; `/watch` przechodzi do wpisu 13, bo odtwarzanie zapisuje historię konta.
5. OK: nowy `pageActionDelivered {ok}`, do 8 s `location.search` ma `jbv` i jest `MODAL`, zero kart z ringiem. Zrzut `opened.png`. `right` przy modalu: zero kart z ringiem. Sonda klika `previewModal-closebtn`, modal znika do 8 s, `right`: ring wraca.
6. `Home`: `foreground>background`. Na koniec: `[MediaStation]` w rejestrze 0, `keydown` 0, `navigator.webdriver` `false`, poziomy logu bez `warn` i `error` poza `appIconMissing`.

Dowody: `logs\netflix-dpad-evidence-<ts>` (`measurements.jsonl`, zrzuty). Kod 0 = PASS, 1 = FAIL, 2 = nie dotyczy z powodem.

## Verification

Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), zidentyfikowane 2026-10-31. `web/node_modules` i `publish` nie istnieją w tym worktree.

**Commands:**
- `npm ci` w `web/` -- kod 0, po dodaniu jsdom.
- `dotnet build MediaStation.slnx -c Release` -- 0 ostrzeżeń, 0 błędów.
- `dotnet test MediaStation.slnx -c Release --no-build` -- wszystko przechodzi, 0 pominiętych.
- `npm test` i `npm run typecheck` w `web/` -- kod 0.
- `npm run build:page` w `web/` -- kod 0, `page/dist/runtime.js` ma `carousel-row-section`.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` -- kod 0, `page\runtime.js` ma driver.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` -- kod 0, albo 2 z powodem w planie.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-action.ps1` -- kod 0: bez drivera nic się nie zmieniło.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-e2e.ps1` -- kod 0.
- `git diff --stat <baseline_revision> -- src tests` -- pusto.

**Mutacje (każda ma oblać właściwy test, kod przywrócony):** ring na kolejnym elemencie bez zdjęcia poprzedniego; `click` przy OK bez fokusu; brak filtra `right <= viewportWidth`; brak warunku modalu; driver wywołany przy złym `payload`; `console.info` także na `netflix`; `border-radius` ustawiony zawsze; `scale` w `transform` dodane do ringu; strażnik bez listy dozwolonej tekstu; strażnik bez `script`.

**Manual checks (if no CLI):**
- Obejrzeć `ring.png` i `opened.png` z dowodów: biały obrys z ciemną obwódką na karcie, otwarty modal. TV i fizyczny pilot sprawdza odbiór epiki.

**Przebieg po poprawkach przeglądu uzupełniającego (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-10-31, świeża publikacja).** Ta tabela zastępuje liczby z Implementation Notes. `foreground.lock` nie istniał przed przebiegami. Fizyczny pilot i TV: niedostępne w tym przebiegu, sprawdza je odbiór epiki.

| Polecenie | Wynik |
|---|---|
| `npm ci`, `npm test`, `npm run typecheck`, `npm run build:page` w `web/` | kody 0; 18 plików, 350 testów przechodzi; `dist/runtime.js` ma `carousel-row-section`, nie ma `browse-page-sections` ani `jbv=` |
| `dotnet build MediaStation.slnx -c Release` | kod 0; 0 ostrzeżeń, 0 błędów |
| `dotnet test MediaStation.slnx -c Release --no-build` | kod 0; 1802 przechodzi, 0 nie przechodzi |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0; `page\runtime.js` ma driver, katalogu `fixtures` nie ma |
| `tools/check-netflix-dpad.ps1` | kod 0, PASS; `netflix-dpad-evidence-20261031-123633` |
| `tools/check-browserhost-action.ps1` | kod 0, PASS; `browserhost-action-evidence-20261031-123721` |
| `tools/check-browserhost-e2e.ps1` | kod 0, 5 faz, 11 pass, 0 fail, 0 skipped; `browserhost-e2e-20261031-123738` |
| `git diff --stat <baseline_revision> -- src tests` | pusto |

Asercje z `measurements.jsonl` przebiegu `123633`: `summary.problems` puste, `notApplicable` puste, `[MediaStation]` 0, `keydown` 0, `webdriver` false. `right-after-modal`: 1 ring, indeks 1, wiersz `carousel-row-section-1`, a `jbv` karty z ringiem równe klikniętej. OK: modal i `jbv` po 131 ms. Trzymana strzałka 1030 ms: 6 `repeat`, 7 `pageActionDelivered`, RTT p50 1,95 ms, max 22,39 ms na 10 próbkach, ostatnie dostarczenie 13,5 ms przed puszczeniem klawisza, czyli w zakresie zapisanym w AD-7. Plik nie ma adresów ani `jbv=`. Po przebiegach nie ma działającego MediaStation, kopii profilu ani `apps.json.restore-bak`.

Zrzuty, obejrzane, poza repo: `%LOCALAPPDATA%\MediaStation\logs\netflix-dpad-evidence-20261031-123633\ring.png` ma biały obrys z ciemną obwódką na pierwszej karcie, cały pierścień widoczny. `opened.png` w tym samym katalogu ma otwarty modal klikniętej drugiej karty, bez ringu; napisy dialogowe pokazują, że podgląd gra.

**Mutacje tego przeglądu, każda oblała wskazany test, kod przywrócony:**
- `clicked = null` usunięte: `pamięć klikniętej karty działa raz`.
- `remembered.closest(ROW)` zamienione na pierwszy rząd: `kliknięta karta w drugim rzędzie`.
- Warunek promienia na samym `parseFloat`: `zerowy tylko pierwszy róg`.
- `\d{1,4}` w `ALLOWED_TEXT` na `\d+`: `tekst spoza listy: Tytuł 81234567`.
- `dumps/zz.html` ze skryptem pod `page/drivers`: `netflix\dumps\zz.html jest czysty`.
- Żywa kontrola na bundlu bez pamięci karty: kod 1, `right after the modal: the ring is not on the clicked card`, indeks 0, `netflix-dpad-evidence-20261031-124107`. Bundle przywrócony, hash równy publikacji.

**Powtarzalna sonda wzorca `limit`:** wiersze `Get-Screen` z kontroli uruchomione przez `powershell.exe` 5.1.26100 przy stronie kodowej 1250. Przed poprawką polskie zdanie o urządzeniach dawało `error`, po poprawce trzy polskie zdania i angielskie dają `limit`, a tekst obcy `error`. Skrypt nie ma bajtów spoza ASCII, parser 5.1 zgłasza 0 błędów.

## Auto Run Result

Status: built, przegląd uzupełniający. Maszyna: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`). Ticket nie jest oznaczony jako `done`: robi to orkiestrator.

**Podsumowanie.** Na `/browse` Netflixa strzałki stawiają i przesuwają `focus-ring-injected` po widocznych kartach jednego rzędu, a OK otwiera kartę z fokusem. PageRuntime przekazuje `action` driverowi wybranemu po `config.service`, a Netflix nie zostawia wiersza `console.info`. Bundle zawiera driver. Stack i AD-13 zapisują jsdom. Pierwszy fixture `/browse` jest w repo razem ze strażnikiem, który sprawdza pliki na dysku. Ten przegląd zamknął luki w dowodach i kilka drobnych błędów; zachowanie na karcie się nie zmieniło poza promieniem o mieszanych rogach.

**Pliki całej zmiany (`*` = zmienione w tym przeglądzie):**
- `web/page/runtime/focus.ts` `*` -- silnik fokusu i ring jako inline `box-shadow`; fallback promienia sprawdza wszystkie rogi.
- `web/page/runtime/driver.ts` -- API drivera.
- `web/page/runtime/runtime.ts`, `main.ts` -- wybór drivera po usłudze, rejestr w bundlu.
- `web/page/drivers/netflix/driver.ts` -- selektory, mapa klawiszy, pamięć klikniętej karty.
- `web/page/drivers/netflix/fixtures/browse.html` -- pierwszy fixture, ze zastępnikami.
- `web/page/drivers/netflix/fixture-guard.ts` `*` -- reguły strażnika; numer w tekście ma do 4 cyfr.
- `web/page/drivers/netflix/fixture-guard.test.ts` `*` -- skan dysku obejmuje każdy HTML pod `page/drivers`.
- `web/page/drivers/netflix/driver.test.ts` `*`, `web/page/runtime/focus.test.ts` `*`, `bundle.dom.test.ts` `*` -- macierz; nowe testy pamięci karty i promienia, poprawione komentarze.
- `web/page/runtime/runtime.test.ts`, `bundle.test.ts` -- usługa bez drivera, Netflix bez śladu.
- `web/package.json`, `package-lock.json` -- `jsdom` 30.1.3.
- `web/vitest.config.ts`, `web/tsconfig.json` -- `fs.allow` dla `DESIGN.md`, `exclude` testów z API Node.
- `tools/check-netflix-dpad.ps1` `*` -- żywa kontrola; wymusza powrót na klikniętą kartę, wzorzec `limit` z escape'ami, zmienna bez kolizji.
- `architecture-mediastation/architecture-mediastation.md` `*`, `.memlog.md` `*` -- AD-6, AD-7, AD-13, Stack; AD-6 mówi o wpisie w rejestrze.
- `deferred-work.md` -- DW-80 do DW-82 dopisane przez orkiestratora; ten przegląd zatwierdza je bez zmian.

**Wyniki przeglądu.** 49 zgłoszeń: 0 high, 3 medium, 34 low, 9 false, 3 maybe-false. Bez `intent_gap` i `bad_plan`.

- Poprawione: 17 wierszy, po grupowaniu 1 wpis medium (powrót na kartę w żywej kontroli) i 9 wpisów low (wzorzec `limit`, pierwszy róg promienia, zakres strażnika, test i komentarz drugiego rzędu, test pamięci karty, numer w tekście strażnika, AD-6 o rejestrze, komentarz o escape, kolizja `$GateClicks`).
- Odroczone: 3 wiersze, 1 wpis: strażnik zwalnia więcej atrybutów i ścieżek, niż mówi DW-82 (medium, unverified).
- Odrzucone jako `low` (20 wierszy):
  - brak progu na ostatnie dostarczenie: próg to nowa decyzja bez danych;
  - klawisz między `click()` a modalem (2 wiersze): okno ok. 130 ms, a poprawka to nowy stan;
  - lokalne `start` w `main.ts`: komentarz je tłumaczy, a sprzątanie zmienia asercję C#;
  - DW-77 i DW-78 otwarte: wywołanie zabrania zmian w ledgerze;
  - DW-81 i DW-82 bez `severity`: poprawka to edycja planu i ledgera;
  - brak animacji 150 ms, carried: zapisany, a ruch fokusu działa bez niej;
  - przepisany `style` karty, carried: pomiar pokazał karty bez tego atrybutu;
  - blokada w trakcie kontroli i północ UTC, carried (2 wiersze): przebieg trwa ok. 1 min;
  - kod 1 przy nieodczytanym stanie po `/browse`: nie udaje PASS, a klasyfikacja wyjątków mogłaby ukryć awarię;
  - zadanie planu mówi o `import.meta.glob`: poprawka to edycja tego planu;
  - podstawiona geometria, fixture pisany ręcznie, jeden pomiar, AD-6 przepisane i gałęzie kodu 2 na podstawionych faktach, carried (5 wierszy): powody jak w pierwszym przeglądzie;
  - driver Netflixa w bundlu `browserhost-sample`: tylko strona testowa, a osobne bundle to zmiana builda;
  - szeroki kod 2 i zmiana selektorów dająca kod 2 (2 wiersze): plan to zapisuje, a powód jest drukowany.
- Odrzucone jako `false` (9): `server.fs.allow` jest w Plan Change Log; log i przekazanie driverowi, carried; ring tylko na zrzucie; otwarcie w `npm test`, carried; zasięg jednego rzędu; ścieżka użytkownika, carried; rzędy i modal w driverze; rzeczy spoza intencji, carried; dowody poza repo.

**Follow-up review: nie.** Przegląd uzupełniający poprawił 0 high, 1 medium, 9 low, a nowy przegląd zaleca tylko poprawiony `high`.

**Weryfikacja.** Tabela w `## Verification`: 350 testów `web`, 1802 testy .NET, build 0/0, typecheck, publikacja, żywa kontrola na Netfliksie, kontrola `action` i e2e 11/11. Nowa asercja żywej kontroli przechodzi na prawdziwym bundlu i oblewa bundle bez pamięci karty.

**Dla orkiestratora:**
- DW-78 jest rozstrzygnięty w kodzie (Netflix bez `console.info`), a DW-77 dla `/browse` (pozostaje `/watch`, czyli DW-81). Nie zmieniałem ich statusów.
- DW-81 i DW-82 nie mają `severity`, choć plan podaje `medium (unverified)`, czyli format z instrukcji przeglądu. Nowa pozycja `deferred` ma tę samą wartość i może stracić ją tak samo. Sweep z progiem `severity` może je pominąć.

**Ryzyka, które zostają:**
- Otwarty modal sam gra podgląd. Kontrola otwiera go na prawdziwym koncie, choć na kopii profilu; wpływu na historię oglądania nie zmierzono.
- Selektory pochodzą z jednego konta i jednego dnia. Żywo przeszły tylko 2 karty, bo pierwszy wiersz ma ich tyle.
- Do wpisu 12 nic nie zamyka modalu z pilota, więc po OK trzeba użyć Home. Do wpisu 9 fokus nie wychodzi poza pierwszy wiersz.
- Kod 2 przy braku sesji i `limit` sprawdzono tylko na podstawionych faktach. Nieodczytany stan albo `limit` po wejściu na `/browse` daje kod 1, a zmiana selektorów Netflixa przy ważnej sesji daje kod 2 z powodem, nie FAIL.
- Strażnik nie spotkał prawdziwego zrzutu, a jego zwolnienia rozstrzyga wpis 8.
- `fixture-guard.test.ts` jest poza `tsc`, bo używa API Node.
- TV i fizyczny pilot sprawdza odbiór epiki. Netflix na Chrome pozostaje niezmierzony.

