---
title: "Driver rozpoznaje ekrany Netflixa na oczyszczonych fixture'ach DOM"
type: 'feature'
ticket: '8'
created: '2026-10-31'
status: done
baseline_revision: '2ccaeadadf4ae841d5b0a88009739c52094deb30'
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
      Zmiana ekranu bez mutacji `childList` (sam adres, klasa albo tekst w miejscu) nie budzi sprawdzenia, więc host może zachować stary ekran, a `error` może nie przejść w `limit`.
    evidence: |-
      Obserwator ma tylko `childList` i `subtree`. Żaden zmierzony przejazd tego nie pokazał, a kontrola obejmuje też zmiany w jednym dokumencie. Rozstrzyga log `pageScreen` z odbioru epiki, w tym prawdziwy ekran `limit`.
    location: >-
      web/page/runtime/screen.ts:69
    severity: medium (unverified)
  - summary: >-
      Na `/watch/1` po `error` strona zgłasza jeszcze raz `watch`, czyli `root` zmienia się z `true` na `false`, a przyczyna nie jest ustalona.
    evidence: |-
      Sekwencja żywej kontroli ma `watch`, `error`, `watch`, a kontrola toleruje dokładnie ten wpis. Możliwe, że to zejście widoku błędu przy nawigacji sondy. Rozstrzyga odtworzenie bez `location.assign`, najlepiej przy regule Back we wpisie 12, bo tam `root` decyduje o wyjściu.
    location: >-
      web/page/drivers/netflix/driver.ts (recognizeScreen); tools/check-netflix-screens.ps1 (watch-bad-id); wpis 12
    severity: medium (unverified)
  - summary: >-
      Prawdziwy ekran `limit` nie jest zmierzony, więc limit w trakcie gry przy obecnym `video` i bez znanej klasy błędu da `watch`, a inne zdanie da `error`.
    evidence: |-
      `limit.html` i zdania limitu są odtworzeniem z S2, S4 i wzorca runnera. Kontrola zapisuje `limit: nie dotyczy`. Rozstrzyga prawdziwy ekran `limit` w odbiorze epiki.
    location: >-
      web/page/drivers/netflix/driver.ts:21,62; web/page/drivers/netflix/fixtures/limit.html
    severity: medium (unverified)
  - summary: >-
      Zmierzony jest tylko pierwszy z 4 profili konta, więc profil lądujący na innej ścieżce, np. dziecięcy, dałby `null`, a po 10 s `error`, root, na zdrowej stronie.
    evidence: |-
      Oba narzędzia klikają pierwszy kafelek, a `BROWSE_PATH` zna tylko `/browse`, `/latest` i `/games`. Nie wiadomo, czy inny profil ląduje poza nimi. Rozstrzyga odczyt `pageScreen` po wyborze pozostałych profili w odbiorze epiki; tu bez pomiaru, bo wybór innego profilu może zmienić ostatnio używany profil konta.
    location: >-
      web/page/drivers/netflix/driver.ts (BROWSE_PATH); tools/check-netflix-screens.ps1 (Wait-Browse); tools/netflix-dump-screens.mjs (capture)
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Problem:** Strona nie mówi hostowi, na jakim jest ekranie, a `PageProtocol.Parse` odrzuca wszystko poza `hello`, więc Back, fokus na profilu i główna akcja (wpisy 9-12) nie mają na czym się oprzeć. Fixture `/browse` jest pisany ręcznie, a strażnik nie spotkał prawdziwego zrzutu (DW-82, DW-83).

**Approach:** Driver `netflix` rozpoznaje osiem ekranów z DOM i ścieżki, PageRuntime obserwuje zmiany i wysyła `screen{name, root}`, a host przyjmuje rekord Core i loguje `pageScreen`. Fixture'y powstają z realnych zrzutów narzędziem oczyszczającym, a strażnik zaostrza się po przeglądzie tych zrzutów. Maszyna planowania: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`).

## Boundaries & Constraints

**Always:**
- `screen` to rekord Core `PageScreen(PageScreenName Name, bool Root)` ze schematem i typem TS (AD-16); payload czyta `ContractJson.ReadOptions`, więc zła wielkość liter, liczba i brak pola dają `payload`.
- `id` w `screen` musi być `null`, jak w `hello`; inaczej powód `id`.
- Komunikat idzie tylko przy zmianie pary `name` + `root`, po `hello` tego dokumentu, a powrót z bfcache wysyła bieżący ekran jeszcze raz.
- `root` jest `true` dokładnie dla `browse`, `profiles`, `limit`, `error` (R4).
- Selektory Netflixa są tylko w `web/page/drivers/netflix/` i w narzędziach kontroli. Runtime nie zna nazw ekranów poza fallbackiem `{name:'error', root:true}`.
- Surowe zrzuty leżą poza repo, w `%LOCALAPPDATA%\MediaStation\logs\fixture-dump-*`. Do repo trafia tylko wynik narzędzia oczyszczającego.
- `limit` i `error` są odtworzone ręcznie i oznaczone w pliku (ticket), a ich zgodność sprawdza odbiór epiki.
- Żywa kontrola działa na własnej kopii profilu i kopii instalacji, czeka na `foreground.lock`, sprząta i przywraca `apps.json` w `finally`.

**Never:**
- `Runtime.enable`, nowy global, `SW_HIDE`, nowa metoda CDP w produkcie.
- Przekazywanie `screen` do Orchestratora, `session.PageAnswered()` na `screen` (stary dokument nie może skończyć czekania po reloadzie).
- Fokus zależny od ekranu (wpisy 9-11), `back` i `backResult` (wpis 12), `playback` (wpisy 15-16).
- Tytuły, nazwy profili, identyfikatory i adresy w repo, w logu i w `measurements.jsonl`.
- W żywej kontroli `/watch` na tytule spoza kart `progress-card`, bo nowy tytuł trafiłby do historii konta.
- Zmiany plików ticketów i `deferred-work.md`. Oznaczanie ticketu jako `done`.

## I/O & Edge-Case Matrix

| Scenariusz | Stan / wejście | Oczekiwane | Obsługa błędów |
|---|---|---|---|
| Bramka profili | `profiles.html`, `/browse` | `profiles`, root | Brak |
| Strona główna | `browse.html`, `/browse`; też `/browse/genre/83`, `/browse/my-list`, `/latest`, `/games` z `nav-home` | `browse`, root | Brak |
| Modal | `modal.html`, `/browse?jbv=1`; też nad `/search` | `modal`, nie root | Brak |
| Karta tytułu | `title.html`, `/title/1`, modal w DOM | `title`, nie root | Brak |
| Wyszukiwanie | `search.html`, `/search?q=a` | `search`, nie root | Brak |
| Odtwarzacz | `watch.html`, `/watch/1`; też widok ładowania `watch-video-loading-view` | `watch`, nie root | Brak |
| Limit | `limit.html`, `/watch/1`, tekst po polsku lub angielsku w widoku błędu; też sam tekst w `body` na `/watch` bez `video` | `limit`, root | Brak |
| Błąd | `error.html`, `.error-page.not-found`, `.nfp-fatal-error-view` | `error`, root | Brak |
| Logowanie | `login.html`, `/pl/login` | `recognizeScreen` daje `null`, po 10 s `error`, root | Brak |
| Prefiks języka | `/pl/browse`, `/pl-pl/watch/1` | Jak bez prefiksu | Brak |
| Ładowanie | `/browse` bez `nav-home` i bramki | Brak komunikatu do 10 s | Rozpoznanie przed terminem kasuje czekanie |
| Serie zmian DOM | Wiele mutacji w 100 ms | Jedno sprawdzenie, jeden komunikat | Brak |
| Ten sam ekran | Mutacja bez zmiany ekranu | Brak komunikatu | Brak |
| Wyjątek drivera | `recognizeScreen` rzuca | Jak `null`, runtime żyje, `action` działa | `try/catch` w obserwatorze |
| Usługa bez drivera | `browserhost-sample` | Bez obserwatora, bez `screen` | Brak |
| Bfcache | `pageshow` z `persisted` | `hello`, potem bieżący `screen` | Brak |
| Host: dobry `screen` | Koperta v1, `id: null` | Log `pageScreen {appId, name, root}`, Info | Brak |
| Host: zły kształt | `name` spoza listy, `"Browse"`, brak `root`, `root: "x"`, `payload: null` | `pageMessageRejected {reason: payload}`, sesja działa | Brak |
| Host: `id` | `screen` z `id: "7"` | `pageMessageRejected {reason: id}` | Brak |
| Host: inny typ | `playback` | `pageMessageRejected {reason: type}` | Brak |
| Strażnik | Prawdziwy tytuł lub id w `class`, `id`, `data-uia`, `role`, `aria-labelledby`, `href`, komentarzu | Lista naruszeń nie jest pusta | Czysty fixture: pusta |
| Oczyszczanie | Zrzut z tytułem w każdym atrybucie i tekście | Wynik bez tych ciągów, przechodzi strażnika | Brak |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Contracts/PageMessages.cs:48-110` -- `Parse`; nowa gałąź `screen` po `ReadEnvelope`, `PageMessageResult` dostaje `PageScreen? Screen = null` (bez zmiany pozycji `Hello`, `Reason`, `Version`). Stała `ScreenType`. Rekord `PageScreen`, enum `PageScreenName` (kolejność jak AD-7).
- `src/MediaStation.Core/Contracts/ContractJson.cs:121` -- dodać `typeof(PageScreen)` do eksportu; zaktualizować komentarz. `ReadOptions` (linia 41) ma ścisły enum; zwrócony `JsonException` łapać przy payloadzie i zamieniać na `payload`, bo zewnętrzny `catch` daje `unparsable`.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs:91-112` -- gałąź przed `Hello`: `_log.Info(Src, "pageScreen", {appId, name, root})`, `name` w postaci z protokołu (camelCase). Bez `PageAnswered`.
- `tests/MediaStation.Core.Tests/BrowserHostTests.PageMessages.cs:33,146-150` -- wiersz 33 oczekuje `type` dla `screen`, teraz `payload`; `playback` zostaje `type`. Wzór testu hosta: `Hello_from_the_page_is_logged_with_webdriver` (`h.Transport.PushBinding`, `h.WaitLog`).
- `tests/MediaStation.Core.Tests/CoreMessageContractTests.cs:664,823` -- lista plików schematów i test kształtu: dopisać `page-screen.schema.json`, `PageScreen`, `name,root`. Wzór reload: `BrowserHostTests.DocumentReload.cs`.
- `web/page/runtime/driver.ts` -- dopisać `recognizeScreen({ document, location }): PageScreen | null` jako wymagane; `web/page/runtime/runtime.ts:61-87` -- po `hello()` start obserwatora, gdy jest driver, a `pageshow` z `persisted` wysyła ekran ponownie; `PageWindow` dostaje `location` i `MutationObserver`.
- `web/page/runtime/runtime.test.ts`, `bundle.test.ts:37-45`, `bundle.dom.test.ts`, `web/page/drivers/netflix/driver.test.ts` -- atrapy okna i drivera dostają nowe pola. `bundle.test.ts` używa okna bez DOM z `service: netflix`.
- `web/page/drivers/netflix/driver.ts` -- selektory ticketu 7 zostają; dokleić `recognizeScreen`. `web/page/drivers/netflix/driver.test.ts` -- testy ruchu fokusu czytają `browse.html`, dopasować do nowego pliku, nie osłabiając asercji.
- `web/page/drivers/netflix/fixture-guard.ts:5-17`, `fixture-guard.test.ts` -- zaostrzenie według Design Notes; testy 76-79, 97-103 i `wzorzec %s` trzeba przepisać pod nowe listy.
- `web/page/drivers/netflix/fixtures/browse.html` -- zastąpić wynikiem narzędzia.
- `web/page/drivers/netflix/manifest.json` -- `driverVersion` bez zmian.
- `tools/check-netflix-dpad.ps1:1-430` -- wzór kontroli: `Wait-ForegroundLock`, `Copy-Profile`, `Start-Run`, `Get-RunEntries`, `Invoke-PageEvaluate`, `Wait-Browse`, `Set-Front`, sprzątanie, kody 0/1/2. Bez zmian zachowania.
- `tools/pause-measure.ps1:186-192` -- wzorzec `limit`; przenieść do JS w tej samej treści.
- `architecture-mediastation/architecture-mediastation.md` -- AD-6 linia 157 (API drivera), AD-7 tabela i nowy punkt o `screen`, AD-13 linia „Każdy plik ... fixtures” (zrzuty i narzędzie). `architecture-mediastation/.memlog.md`.

**Pomiar DOM (sonda planowania, surowe CDP bez `Runtime.enable`, Edge, kopia profilu, 2026-10-31, UM760). Zrzuty: `%LOCALAPPDATA%\MediaStation\logs\fixture-dump-20261031-124848` (`01-entry`, `02-browse`, `03-modal`, `05-title-url`, `06-search-results`, `07-genre`, `08-mylist`, `10-unknown-path`, `11-watch-bad-id`, `12-title-bad-id`, `13-signed-out`), `-125356` (`20-latest`, `21-games`), `-130130` (`22-watch-playing`, `23-watch-paused`).**
- Bramka: `/browse`, `div[data-uia="profile-gate-screen"]`, `div[data-uia="profile-selector"]`, 4 × `button[data-uia^="profile-selector+tile-"]`, bez `nav-home`.
- Strony członka mają `a[data-uia="nav-home"]`, a `navigation` i `navigation+logo` są też na bramce, więc tylko `nav-home` je odróżnia. `/browse`, `/browse/genre/N`, `/browse/my-list`, `/games` mają `browse-page-sections`; `/latest` go nie ma (`slider`, `title-card-container`).
- `/browse?jbv=N`: `div[data-uia="modal-motion-container-DETAIL_MODAL"]`. `/title/N`: ten sam modal nad stroną główną. `/title/1` (zły id) przekierowuje na `/browse`.
- `/search?q=a`: `div[data-uia="search-page"]`, `section[data-uia="gallery"]`, karty `/search?q&jbv`, input `navigation+actions+search+input`.
- `/watch/N`: `div[data-uia="watch-video"]`. W ładowaniu `watch-video-loading-view`, `nfplayer-exit`, bez `video`. W grze `watch-video-player-view-minimized`, `player`, `video-canvas`, `control-*`, `timeline`, `video`.
- Błąd prawdziwy: `/definitely-not-a-page` → `/NotFound`, `div[data-uia="page-404"] .error-page.not-found`, kod `NSES-404`; `/watch/1` → `.watch-video--error-view .error-page.player`, kod `UI3003`. Klasy `.error-page--content`, `--body`, `--buttons`, `--errorCode`. Treść po angielsku, choć konto jest w PL (`lang="en-PL"`).
- Logowanie: `/pl/login`, `input[data-uia="field-userLoginId"]`, `field-password`, `continue-button`, bez `nav-home`; `data-uia` stopki niesie polskie zdania, np. `Centrum pomocy-footer-link`.
- W zrzutach zdrowych ekranów nie ma `.error-page`, `.nfp-fatal-error-view` ani `.watch-video--error-view`. Jest `grecaptcha-error` na logowaniu, więc wzorzec `[class*="error"]` odpada.
- Treści wrażliwe w atrybutach: `navigation+profile-menu+switch-profile-<id>` w `data-uia`, `/account/profile/transfer/<token>` w `href`, adres w `data-uia` elementu `script`, `:r9:` w `id`.
- **Pułapka:** w oknie zasłoniętym `document.visibilityState` to `hidden`, a odtwarzacz stoi w `watch-video-loading-view` ponad 120 s (dwa przebiegi); `Page.bringToFront` tego nie zmienił. Z `--disable-features=CalculateNativeWinOcclusion` wideo gotowe po 2,1 s. Ta flaga należy do sondy, nie do produktu.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Contracts/PageMessages.cs`, `ContractJson.cs` -- `PageScreenName`, `PageScreen`, `ScreenType`, gałąź w `Parse`, pole `Screen`, eksport schematu. -- Kontrakt AD-16.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs` -- log `pageScreen`. -- Host przyjmuje `screen`.
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests.PageMessages.cs`, `CoreMessageContractTests.cs`, `BrowserHostTests.DocumentReload.cs` -- wiersze macierzy hosta, kształt schematu, `screen` nie kończy czekania po reloadzie. -- `verify` ticketu.
- [x] `web/page/runtime/screen.ts` (nowy), `driver.ts`, `runtime.ts` -- obserwator według Design Notes. -- Wysyłka po każdej zmianie.
- [x] `web/page/runtime/screen.test.ts` (nowy) -- seria mutacji, duplikat, termin 10 s, skasowanie terminu, wyjątek drivera, bfcache, kolejność po `hello`, brak obserwatora bez drivera; `vi.useFakeTimers`. -- Macierz.
- [x] `web/page/drivers/netflix/driver.ts` -- `recognizeScreen` według Design Notes. -- Logika serwisu.
- [x] `tools/netflix-dump-screens.mjs` (nowy) -- sonda z planowania jako narzędzie: kopia profilu, surowe CDP, zrzuty do `logs\fixture-dump-<ts>`, sprzątanie, flaga okluzji, `foreground.lock`, tylko karta `progress-card` na `/watch`. Wynik na stdout bez tytułów. Źródło: Design Notes. -- Zrzut powtarzalny po zmianie DOM (AD-13, hotfix drivera).
- [x] `web/scripts/sanitize-fixture.mjs` (nowy) -- lista dozwolona według Design Notes, czysta funkcja `sanitizeFixture(window, html, { screen, date })` i CLI. -- Oczyszczanie pod strażnika.
- [x] `web/page/drivers/netflix/fixtures/{profiles,browse,modal,title,search,watch,login}.html` -- wynik CLI na zrzutach planowania; `limit.html`, `error.html` odtworzone ręcznie, z komentarzem-znacznikiem. -- Fixture'y ticketu.
- [x] `web/page/drivers/netflix/driver.test.ts` lub nowy `screens.test.ts` (`// @vitest-environment jsdom`) -- przypadek na każdy ekran i `root` na fixture'ach oraz wiersze macierzy z kodu. `sanitize-fixture.test.ts` (exclude w tsconfig) -- wiersz `Oczyszczanie`. -- `verify` ticketu.
- [x] `web/page/drivers/netflix/fixture-guard.ts`, `fixture-guard.test.ts` -- zaostrzenie; zapis wyniku przeglądu zrzutów w Implementation Notes (liczby, bez nazw). -- DW-82, DW-83.
- [x] `web/page/runtime/bundle.dom.test.ts` -- bundle na jsdom: po mutacji fixture'a idzie `screen` przez binding, bez nowych kluczy `window`. -- Dowód na artefakcie.
- [x] `tools/check-netflix-screens.ps1` (nowy) -- żywa kontrola według Design Notes. -- `verify` ticketu.
- [x] `architecture-mediastation/architecture-mediastation.md`, `.memlog.md` -- AD-6 `recognizeScreen`; AD-7 wiersz `screen`, reguła 10 s, `root`, log `pageScreen`, fallback; AD-13 narzędzia fixture'ów; `(decision)` i `(event)`. -- Spine zgodny z kodem.
- [x] Mutacje według Verification, oblane testy w Implementation Notes. -- Dowód, że testy coś pilnują.

**Acceptance Criteria:**
- Given opublikowana aplikacja z sesją Netflixa, when kontrola przechodzi kolejno bramkę, `/browse`, modal, `/title`, `/search`, `/watch`, `/watch/1`, nieznaną ścieżkę i stronę logowania na kopii, then log ma `pageScreen` z oczekiwanymi `name` i `root` w tej kolejności, bez `pageMessageRejected`, bez `error` na zdrowych ekranach i bez dwóch takich samych wpisów pod rząd.
- Given brak sesji albo ekran `limit` przy starcie, when biegnie kontrola, then kod 2 z powodem, a plan zapisuje „nie dotyczy”.
- Given brak karty `progress-card`, when kontrola dochodzi do `/watch`, then krok ma „nie dotyczy” z powodem, a żaden tytuł nie startuje.
- Given `limit`, when kończy się kontrola, then wynik ma `limit: nie dotyczy` z powodem (nie da się wywołać bez nadzoru), a sprawdzenie przechodzi do odbioru epiki.
- Given `npm run build:page`, when czytelnik otwiera `web/page/dist/runtime.js`, then plik ma selektor `profile-gate-screen`, nie ma treści fixture'a ani nazwy zdarzenia transportu.
- Given `dotnet publish`, when czytelnik przegląda `page\`, then nie ma katalogu `fixtures`.
- Given usługa bez drivera, when biegną `tools/check-browserhost-action.ps1` i `tools/check-browserhost-e2e.ps1`, then PASS, a log nie ma `pageScreen` ani `pageMessageRejected`.
- Given `tools/check-netflix-dpad.ps1`, when biegnie po tej zmianie, then PASS, a ring i modal działają na realnej stronie jak we wpisie 7.
- Given `git diff <baseline_revision> --stat`, when czytelnik go przegląda, then pliki ticketów poza tym planem są bez zmian, a `src/` obejmuje tylko `PageMessages.cs`, `ContractJson.cs` i `BrowserHost.PageMessages.cs`.

## Implementation Notes

Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), zidentyfikowane 2026-10-31 przed pracą. `foreground.lock` nie było w trakcie żadnego przebiegu.

**Przegląd zrzutów (DW-82, DW-83).** 15 zrzutów planowania, 252 tytuły (`aria-label` kart, `alt` obrazów w modalu, co najmniej 5 znaków), 4 nazwy profili, dopasowanie całego słowa bez wielkości liter, tytuły też jako slug.

| Atrybut | Tytuły | Nazwy profili |
|---|---|---|
| `id` | 0 | 0 |
| `class` | 0 | 0 |
| `data-uia` | 0 | 27 |
| `role` | 0 | 0 |
| `aria-labelledby` | 0 | 0 |
| `href` | 0 | 0 |
| komentarze | 0 | 0 |

- 27 trafień to 3 rodzaje elementów `navigation+…`. Żaden nie ma się na liście oczyszczania, a najdłuższy (70 znaków) nie przechodzi też `ALLOWED_UIA`.
- Kafelki bramki nie mają `aria-label`, wbrew Design Notes: nazwa profilu jest w tekście kafelka i stamtąd przegląd ją bierze. Oczyszczanie i tak daje `aria-label="Profil <n>"`.
- Zaostrzenie zostaje, choć tytułów nie znaleziono: zrzuty mają w tych atrybutach identyfikatory, adresy i zdania, a kolejny zrzut może mieć tytuł.

**Decyzje wykonawcze w granicach planu.**
- Strażnik: `role` to `button|dialog|link`, czyli wszystko, co jest w fixture'ach. `data-uia` to zamknięta lista, zob. Plan Change Log.
- Oczyszczanie: rodzaj karty jest z listy (`progress`, `standard`, `episodic`, `ranked`, `cloud-game`), a nieznany sufiks `-card` zamienia się na `standard-card`. Przyciski odtwarzacza są z listy zmierzonych wartości; zrzuty pokazują jeden wariant głośności, `control-volume-medium`, więc tylko on jest na liście, a inny wypada.
- Oczyszczanie: pierwszym węzłem jest komentarz, przed `<!doctype html>`. `class` i `id` wypadają w całości, bo elementy z klasami błędu ma tylko ręczny `limit.html` i `error.html`. Wiersze mają w zrzucie `aria-labelledby`, a nie `aria-label`; wynik ma zawsze `Wiersz <n>`.
- Fixture'y: `watch.html` z `-130130/22-watch-playing`, reszta z `-124848`. `sanitize-fixture.test.ts` leży w `web/page/drivers/netflix/`, bo `include` Vitesta obejmuje tylko `page/**` i `shell/src/**`.
- `runtime.test.ts`: `reads` to teraz `['document']`, a nie `[]`, bo obserwator podaje sam `document` przy starcie. Treść i `innerWidth` nadal czyta dopiero akcja.
- `driver.test.ts` przechodzi na nowym `browse.html` bez zmian: rząd z 2 kartami `progress-card` i rząd z 8 kartami.

**Dowody (kod końcowy).**
- `npm ci`: kod 0. Node 24.20.0, a `engines` chce >=24.22.0; npm tylko ostrzega.
- `dotnet build MediaStation.slnx -c Release`: 0 ostrzeżeń, 0 błędów, eksport daje `page-screen`.
- `dotnet test MediaStation.slnx -c Release --no-build`: 1841 z 1841, 0 pominiętych.
- `npm test`: 530 z 530, 21 plików. `npm run typecheck`, `npm run build:page`: kod 0.
- `web/page/dist/runtime.js`: ma `profile-gate-screen`, nie ma `__msDeliver`, `Tytuł`, `findForbidden`, `browse-page-sections`.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`: kod 0, `page\runtime.js` ma `profile-gate-screen`, `page\` bez `fixtures` i bez `.html`.
- `git diff <baseline_revision> --stat`: `src/` to tylko `PageMessages.cs`, `ContractJson.cs`, `BrowserHost.PageMessages.cs`. Pliki ticketów poza tym planem i `deferred-work.md` bez zmian.
- `tools/check-netflix-screens.ps1`: kod 0 w dwóch ostatnich przebiegach, dowód `logs\netflix-screens-evidence-20261031-140102`. Sekwencja równa oczekiwanej: `profiles`, `browse`, `modal`, `browse`, `modal`, `browse`, `title`, `modal`, `browse`, `search`, `browse`, `watch`, `browse`, `watch`, `error`, `watch`, `browse`, `error`, `browse`, `error`. `pageMessageRejected` 0, `webdriver` false, `pageHello` 11, powtórzeń 0, `visibilityState` `visible`, `video` jest. Pierwszy `pageScreen` 196-204 ms po `pageHello`, `error` na logowaniu 10115-10123 ms po `pageHello`. Karta `progress-card` była, bramka była. `limit: nie dotyczy`, bo nie da się go wywołać bez nadzoru; przechodzi do odbioru epiki. Bez kopii profilu, procesu i `.restore-bak` po przebiegu.
- `tools/netflix-dump-screens.mjs`: kod 0, `logs\fixture-dump-20261031-132553`, wyjście bez tytułów. Świeży zrzut po oczyszczaniu różni się od fixture'ów tylko `tabindex`, `video` billboardu i przyciskami odtwarzacza schowanymi bez ruchu myszy, więc `watch.html` zostaje z planowania.
- `tools/check-netflix-dpad.ps1`: kod 0, `logs\netflix-dpad-evidence-20261031-132808`.
- `tools/check-browserhost-action.ps1`: kod 0, `logs\browserhost-action-evidence-20261031-132840`.
- `tools/check-browserhost-e2e.ps1`: kod 0, 5 faz, 11 pass, 0 fail, 0 skipped, `logs\browserhost-e2e-20261031-132904\report.jsonl`.
- Log tych przebiegów: `pageScreen` tylko dla `netflix-screens-check` i `netflix-dpad-check`. `pageMessageRejected` 3 razy, wszystkie `browserhost-check`, `reason: version`, `v: 2`: to własne wstrzyknięcie `v: 2` fazy `R-version` z `tools/check-browserhost-restart.ps1`. Innego `pageMessageRejected` nie ma.

**Mutacje: 13 z 13 oblanych, kod przywrócony, testy znów przechodzą.**

| Mutacja | Oblane testy (przykład) |
|---|---|
| Kolejność błąd i bramka | `screens.test.ts`: błąd wygrywa z bramką (2) |
| `title` bez warunku ścieżki | `screens.test.ts`: `browse.html`, `modal.html`, `search.html` (33) |
| `root` odwrócony na `modal` | `screens.test.ts`, `bundle.dom.test.ts` (9) |
| Brak normalizacji prefiksu | `screens.test.ts`: `/pl/browse jak bez prefiksu` (6) |
| Brak `if (!member) return null` | `screens.test.ts`: `/browse bez nav-home i bez bramki` (3) |
| Fallback `error` bez terminu | `screen.test.ts`: cisza do terminu (6) |
| Wysyłka bez porównania | `screen.test.ts`: mutacja bez zmiany ekranu (3) |
| Brak `try/catch` | `screen.test.ts`: wyjątek drivera, `action` działa (2) |
| `screen` bez porównania `id` | `Bad_page_messages_are_rejected_with_a_reason` |
| `Parse` z `Options` | `Bad_page_messages_are_rejected_with_a_reason` |
| `PageAnswered` na `screen` | `Document_screen_during_the_wait_is_logged_and_does_not_end_it` |
| Strażnik bez listy `class` | `fixture-guard.test.ts`: `class: wartość spoza listy` (3) |
| Oczyszczanie bez zamiany `href` | `sanitize-fixture.test.ts`: wynik bez ciągów, numer zamiast id (2) |

**Otwarte i ryzyka.**
- `limit` nie jest zmierzony: zdania w `limit.html` to odtworzenie z S2, S4 i wzorca runnera. Prawdziwy tekst i struktura czekają na odbiór epiki, a ekran z innym tekstem da `error` zamiast `limit`.
- Na `/watch/1` strona po `error` zgłasza jeszcze `watch`, zanim dokument zniknie (oba przebiegi, nie wiadomo czemu). Dziś host tylko loguje. Wpisy 9-12 muszą to uwzględnić, gdy zaczną czytać `root` z tego ekranu.
- Kontrole otwierały `/watch` tytułu z karty `progress-card` na tym samym koncie: kilka razy po kilka sekund, więc pozycja tego tytułu mogła się przesunąć. Nowy tytuł nie wystartował.

## Plan Change Log

- Kontrola, krok 7: między `/watch/1`, `/definitely-not-a-page` i krokiem 8 idzie powrót na `/browse`. Bez tego trzy `error` z osobnych dokumentów stałyby pod rząd, choć każdy dokument liczy od nowa, a kryterium mówi o braku dwóch takich samych wpisów pod rząd. Kontrola liczy duplikat w obrębie dokumentu (rozdziela `pageHello`) i zapisuje też `repeatsAcrossDocuments`, w ostatnich przebiegach 0.
- Kontrola, sekwencja (po przeglądzie): równa oczekiwanej, z jedną tolerancją: `watch`, root false, tuż obok `error` kroku `watch-bad-id`. Każde inne dodatkowe wejście, także `error` poza krokami, które go oczekują, to Problem.
- Kontrola, kroki 3 i 4 (po przeglądzie): zmiany w jednym dokumencie, czyli drugie otwarcie karty z `history.back()` i zamknięcie karty tytułu przyciskiem. Zamknięcie na `/title` daje w 3 z 3 przebiegów `title`, `modal`, `browse`: adres przechodzi na `/browse`, a modal zostaje w DOM do końca animacji. Reguła Design Notes nazywa to poprawnie `modal`, więc sekwencja oczekuje tego wpisu, a driver zostaje bez zmian.
- Kontrola (po przeglądzie): brak `pageHello` albo `cdpConnected` to kod 1, a `limit` w trakcie czekania to kod 2 z zapisem `limitSeen` w `measurements.jsonl`.
- Strażnik (po przeglądzie, zamiast kształtu z Design Notes): `data-uia` to zamknięta lista wartości, które zostawia oczyszczanie, plus wzorzec `carousel-row-section-<n>`. Lista jest szersza niż same fixture'y o `episodic-card`, `ranked-card`, `cloud-game-card`, `control-play-pause-play`, `watch-video-loading-view` i `nfplayer-exit`, żeby świeży zrzut przechodził. Komentarz przyjmuje tylko nazwy ekranów i ścieżki `/browse`, `/watch`, `/title`, `/search`.
- `recognizeScreen` (po przeglądzie): tekst `body` na `/watch` bez `video` pomija `script`, `style` i `noscript`, bez klonowania, bo klon `img` pobierałby obraz.
- `tools/netflix-dump-screens.mjs` (po przeglądzie): odmawia, gdy port 9433 już odpowiada.
- Macierz `Strażnik`, wartość `href`: test oczekuje naruszenia dla `/browse/my-list`, bo wzorzec z Design Notes już go nie ma, a stary test miał go w normie.
- Kontrola, kroki 5 i 6 (przegląd uzupełniający): dochodzą trasy w jednym dokumencie, dowód to niezmieniona liczba `pageHello`. `nav-home` z `search`, ikona z wpisaną wartością, karta, przycisk odtwarzania w modalu i `history.back()`. Pomiar: wyjście z tak otwartego `watch` daje `browse`, a po 162-193 ms `modal`, bo wpis historii ma `?jbv=`, więc sekwencja oczekuje obu wpisów i zamknięcia modalu przyciskiem. Driver zostaje bez zmian: oba wpisy nazywają to, co jest na stronie.
- Strażnik, komentarz (przegląd uzupełniający): znacznik `Zrzut oczyszczony` nie przyjmuje już `limit` i `error`, bo oczyszczanie usuwa klasy, po których driver rozpoznaje widok błędu. Test wymaga też znacznika właściwego pochodzenia w pierwszej linii każdego fixture'a.
- `sanitize-fixture.mjs` (przegląd uzupełniający): eksportuje `KEPT_UIA`, `CONTROLS` i `CARD_KINDS`, żeby test przepuścił każdą wartość przez strażnika. To skrypt deweloperski, poza bundlem.

## Review Triage Log

### 2026-10-31 — Review pass
- verdicts: 51 findings — high 0, medium 13, low 25, false 7, maybe-false 6
- findings:
  - `[low]` `[patch]` Blind: strażnik ciasteczek w narzędziu zrzutu porównuje ścieżkę ustawioną przez siebie, a portu 9433 nikt nie sprawdza — potwierdzone odczytem; narzędzie odmawia, gdy port odpowiada, a próba z atrapą serwera dała kod 2.
  - `[medium]` `[patch]` Blind: tekst limitu z `body.textContent` obejmuje `script` — `body` ma dzieci `script` według zrzutu; odczyt pomija `script`, `style`, `noscript`, z testami.
  - `[medium]` `[patch]` Blind: strażnik przepuszcza tytuł i id w `data-uia` i komentarzu — potwierdzone, łamie wiersz macierzy `Strażnik`; zamknięta lista `data-uia` i zamknięte pola komentarza, z testami.
  - `[medium]` `[patch]` Blind: `CONTROL` w oczyszczaniu przyjmuje dowolny sufiks — potwierdzone w `sanitize-fixture.mjs:46`; zamknięta lista z pomiaru, z testem.
  - `[medium]` `[patch]` Blind: prawdziwy `limit` w kroku 6 daje FAIL — potwierdzone, a epika każe tu „nie dotyczy”; kod 2 i zapis `limitSeen`. Ponowne czytanie blokady odrzucone: przebieg trwa ok. 1 min.
  - `[medium]` `[patch]` Blind: `Test-Subsequence` toleruje każdy dodatkowy ekran, a `error` jest liczony tylko przed krokiem 7 — potwierdzone; porównanie równe z jedną nazwaną tolerancją, sprawdzone na 8 próbkach.
  - `[low]` `[patch]` Blind: nagłówek kontroli obiecuje wyjątek dla wylogowania, którego kod nie ma — zdanie usunięte.
  - `[low]` `[reject]` Blind: surowe zrzuty bez retencji — prawda, ale leżą lokalnie na maszynie właściciela konta, a sprzątanie to nowa funkcja; zapisane w ryzykach.
  - `[low]` `[reject]` Blind: nieudane czekanie w narzędziu zrzutu daje kod 0 — prawda, ale zły ekran w fixture oblewa `screens.test.ts`, więc szkoda jest mała, a poprawka to nowa logika.
  - `[maybe-false]` `[defer]` Blind: obserwator może nie zauważyć przejścia `error` w `limit` — ekran nie jest zmierzony; rozstrzyga odbiór, pozycja `deferred`.
  - `[low]` `[reject]` Blind: fallback `error` nie odróżnia się od prawdziwego błędu — prawda, ale ticket każe zgłaszać go właśnie jak `error`, a nowe pole to nowa powierzchnia.
  - `[low]` `[reject]` Blind: cztery kopie wzorca limitu bez testu zgodności — prawda, ale kopie w narzędziach decydują tylko o „nie dotyczy”, a porównanie składni PowerShell i JS to nowa logika; zapisane w ryzykach.
  - `[maybe-false]` `[defer]` Blind: przeskok `error`, `watch` na `/watch/1` bez przyczyny i właściciela — przyczyna nieustalona; pozycja `deferred` wskazuje wpis 12.
  - `[low]` `[patch]` Blind: kontrola prawie nie sprawdza zmian w jednym dokumencie — dodane zamknięcie karty tytułu przyciskiem i `history.back()` z modalu.
  - `[low]` `[reject]` Blind: brak dowodu przeglądu fixture'ów — poprawka to edycja tego planu; przegląd wykonany i zapisany w Verification.
  - `[medium]` `[patch]` Edge: `script` w tekście limitu — ta sama poprawka co wiersz Blind.
  - `[maybe-false]` `[defer]` Edge: limit w trakcie gry przy obecnym `video` daje `watch` — struktura nie jest zmierzona; pozycja `deferred`.
  - `[false]` `[reject]` Edge: strona członka na nieznanej ścieżce daje `error` po 10 s — to reguła ticketu dla ekranu nierozpoznanego, a ścieżki z menu (`/browse`, `/latest`, `/games`) są rozpoznane.
  - `[maybe-false]` `[defer]` Edge: zmiana adresu, klasy albo tekstu bez `childList` nie budzi sprawdzenia — zmierzone przejścia działają; pozycja `deferred`.
  - `[medium]` `[patch]` Edge: 8-cyfrowy id w `data-uia` — ta sama poprawka co wiersz Blind o strażniku.
  - `[medium]` `[patch]` Edge: slug tytułu w komentarzu — ta sama poprawka co wiersz Blind o strażniku.
  - `[medium]` `[patch]` Edge: `control-<slug>` w oczyszczaniu — ta sama poprawka co wiersz Blind.
  - `[low]` `[reject]` Edge: CLI oczyszczania milczy przy innej postaci ścieżki — działa przy zwykłym uruchomieniu z repo, a wymaga junction albo nazwy 8.3; poprawka to dodatkowa normalizacja.
  - `[low]` `[patch]` Edge: port 9433 zajęty przed startem — ta sama poprawka co wiersz Blind.
  - `[low]` `[reject]` Edge: zawieszone CDP albo Ctrl+C zostawia kopię profilu — rzadkie, a poprawka to terminy i obsługa sygnału w narzędziu ręcznym.
  - `[low]` `[reject]` Edge: nieudane czekanie w zrzucie — ten sam powód co wiersz Blind.
  - `[low]` `[reject]` Edge: pomiar bierze blokadę w trakcie przebiegu — przebieg trwa ok. 1 min, a zadanie startuje ręcznie, jak we wpisie 7.
  - `[medium]` `[patch]` Edge: brak `pageHello` daje kod 2 i ukrywa regresję — potwierdzone w linii 496; brak `pageHello` i `cdpConnected` to teraz kod 1.
  - `[medium]` `[patch]` Edge: dodatkowy `error` po kroku 7 przechodzi — ta sama poprawka co wiersz Blind o sekwencji.
  - `[low]` `[reject]` Edge: przebieg przez północ UTC — ok. 1 min i powtórka rozstrzyga, jak we wpisie 7.
  - `[low]` `[reject]` Edge: roszczenie o braku dwóch takich samych wpisów, a między dokumentami tylko zapis — przebiegi mają 0 takich par, a nowy dokument słusznie liczy od nowa; poprawka to edycja tego planu.
  - `[low]` `[reject]` Edge: PASS kontroli `action` i e2e nie dowodzi braku `pageScreen` i `pageMessageRejected` — sprawdzone osobno: dowody `action` mają 0 `pageScreen`, a odrzucenia w logu to celowe `reason: version`; poprawka to edycja kryterium w tym planie.
  - `[medium]` `[patch]` Gap: test serii nie pilnuje throttle, a debounce przechodzi — nowy test: mutacje co 50 ms przez 1000 ms.
  - `[medium]` `[patch]` Gap: część alternatyw `LIMIT` bez testu — pięć nowych wierszy tabeli.
  - `[low]` `[patch]` Gap: tytuł testu i komentarz „DOM dopiero przy akcji” nie opisują kodu — przeformułowane.
  - `[low]` `[patch]` Gap, inne: komentarz `LIMIT_SENTENCES` mówi „tylko do `limit.html`” — komentarz mówi teraz, co robi kod.
  - `[low]` `[patch]` Gap, inne: nagłówek kontroli o wylogowaniu — ta sama poprawka co wiersz Blind.
  - `[low]` `[reject]` Intent: testy fixture'ów pokazują głównie zgodność drivera z listą oczyszczania — prawda, a prawdziwą stronę sprawdza żywa kontrola.
  - `[false]` `[reject]` Intent: `title.html` i `modal.html` różnią się tylko ścieżką — pomiar pokazał ten sam modal w obu, więc ścieżka decyduje zgodnie z projektem, a nie przez przypadek.
  - `[low]` `[reject]` Intent: sześć nazw dociera na drut tylko w żywym przebiegu — kod wysyłki nie zależy od nazwy, a żywa kontrola je obejmuje.
  - `[low]` `[reject]` Intent: logowanie sprawdzone dwiema połowami, złączonymi tylko żywo — żywy pomiar daje `error` po ok. 10,1 s, a test łączony dublowałby obie połowy.
  - `[maybe-false]` `[defer]` Intent: „po każdej zmianie” tylko dla `childList` — ta sama pozycja `deferred` co wiersz Edge.
  - `[maybe-false]` `[defer]` Intent: `watch`, `error`, `watch` — ta sama pozycja `deferred` co wiersz Blind; tolerancja zawężona poprawką sekwencji.
  - `[false]` `[reject]` Intent: `limit` to odtworzenie — ticket właśnie to zleca i przenosi sprawdzenie do odbioru.
  - `[false]` `[reject]` Intent: `error` da się wywołać, a fixture jest ręczny — ticket każe odtworzyć oba ręcznie, a żywa kontrola dodatkowo mierzy prawdziwe strony błędu.
  - `[low]` `[patch]` Intent: zdania limitu działają w każdym pliku — ta sama poprawka komentarza co wiersz Gap.
  - `[low]` `[reject]` Intent: pochodzenie fixture'a opisuje sam plik — prawda, ale surowe zrzuty nie mogą trafić do repo, więc nie ma z czym porównać.
  - `[false]` `[reject]` Intent: AD-7 i kontrola wymieniają w odbiorze tylko `limit` — nota epiki z linii 102 obejmuje też `error`, a plan nazywa oba.
  - `[false]` `[reject]` Intent: log nazywa się `pageScreen`, a ticket mówi `screen` — to konwencja `pageHello`, a treść jest ta sama.
  - `[false]` `[reject]` Intent: zmiany w AD-6, AD-7, AD-13 poza tekstem ticketu — ticket wskazuje te AD, a stare zdania przestałyby być prawdą.
  - `[low]` `[reject]` Intent: zrzut nie używa harnessu spike'a — ta sama metoda surowego `eval`, a harness nie ma komendy zrzutu i wymaga Playwrighta; opisane w planie.

### 2026-10-31 — Review pass (follow-up)
- verdicts: 52 findings — high 0, medium 4, low 36, false 9, maybe-false 3
- findings:
  - `[low]` `[reject]` Blind: DW-82 i DW-83 mają nadal `status: open` — prawda, ale polecenie tego przebiegu i sekcja Never oddają ledger orkiestratorowi; rozstrzygnięcie zapisane w Auto Run Result.
  - `[low]` `[patch]` Blind: listy strażnika i oczyszczania to osobne kopie bez testu zgodności — potwierdzone, usunięcie `nfplayer-exit` przechodziło; `sanitize-fixture.test.ts` przepuszcza każdą wartość list przez `findForbidden`.
  - `[low]` `[reject]` Blind: strażnik nie sprawdza nazw elementów, nazw atrybutów ani doctype — prawda z odczytu `findForbidden`, ale tytuł nie trafia do nazwy elementu ani atrybutu w zrzucie strony, a poprawka to nowe zamknięte listy.
  - `[low]` `[patch]` Blind: AD-13 podaje fałszywy powód ręcznego `error.html`, a narzędzia przyjmują oczyszczony `limit` i `error` — potwierdzone, kontrola wywołuje prawdziwe strony błędu; AD-13 poprawione, strażnik odrzuca taki znacznik.
  - `[low]` `[patch]` Blind: test `driver rozpoznaje stronę po oczyszczeniu` nie woła drivera — potwierdzone; tabela `recognizeScreen` na świeżym wyniku oczyszczania.
  - `[medium]` `[patch]` Blind: kontrola nie obejmuje głównej trasy do odtwarzacza w jednym dokumencie — potwierdzone, `/watch`, `/search` i powroty szły przez `location.assign`; kroki 5 i 6 dostały trasy w jednym dokumencie, z dowodem `pageHello`.
  - `[low]` `[reject]` Blind: host przyjmuje parę `browse`, root false — prawda, ale jedynym nadawcą jest driver z tabelą `satisfies`, host tylko loguje, a poprawka pilnowałaby stanu, którego nikt nie pokazał.
  - `[low]` `[patch]` Blind: Home w kroku 9 bez sprawdzenia pierwszego planu — potwierdzone; ta sama bramka co przed OK w kroku 1.
  - `[low]` `[patch]` Blind: czas logowania bez górnej granicy i od złego `pageHello` — potwierdzone; `pageHello` tuż przed wpisem, zakres 9000-13000 ms.
  - `[low]` `[reject]` Blind: narzędzie zrzutu nie odtwarza `watch.html` bez ruchu myszy — prawda, ale dotyczy tylko kolejnego zrzutu, testy ekranów nie czytają `control-*`, a ruch myszy wymaga pomiaru czasu chowania przycisków.
  - `[low]` `[reject]` Blind: krok 6 zapisuje `visibility` i `video`, ale nie ocenia — prawda, jednak `watch` z widoku ładowania to poprawne rozpoznanie, a fakty są w dowodach; wszystkie przebiegi mają `visible` i `video`.
  - `[low]` `[reject]` Blind: odrzucone wiersze mówią „zapisane w ryzykach”, a w ryzykach ich nie ma — poprawka to edycja tego planu; oba ryzyka są w Auto Run Result.
  - `[maybe-false]` `[defer]` Blind: zmierzony jest tylko pierwszy profil — nie wiadomo, czy inny profil ląduje poza `/browse`; rozstrzyga odczyt `pageScreen` po wyborze pozostałych profili, pozycja `deferred`.
  - `[low]` `[reject]` Edge: po powrocie CDP w tym samym dokumencie `last` przesunął się bez dostarczenia — prawda, ale host nie trzyma ekranu, więc skutkiem jest brak linii logu, a poprawka to nowy komunikat host → strona.
  - `[low]` `[reject]` Edge: po bfcache uzbrojony termin kończy się przed upływem 10 s — prawda, ale DOM przywróconej strony jest już narysowany, a 10 s chroni zimny start; następny komunikat poprawia wynik.
  - `[low]` `[patch]` Edge: `/Browse` i `/Watch/1` dają `null`, bo tylko prefiks ignoruje wielkość liter — potwierdzone; flaga `i` w czterech wzorcach, z testami.
  - `[low]` `[patch]` Edge: tekst widoku błędu obejmuje `script` i tylko pierwsze dopasowanie — potwierdzone dla `script`; `pageText` zamiast `textContent`, z testami. Część o dalszym dopasowaniu zostaje: `.watch-video--error-view` otacza `.error-page`, więc pierwszy pasujący element ma cały tekst widoku.
  - `[low]` `[reject]` Edge: tytuł w nazwie elementu, atrybutu albo doctype — ten sam powód co wiersz Blind.
  - `[low]` `[patch]` Edge: CLI przyjmuje `--screen error` i `limit` na zrzucie widoku błędu — potwierdzone, klasy wypadają; ta sama poprawka strażnika co wiersz Blind o AD-13, więc `npm test` odrzuca taki plik.
  - `[medium]` `[patch]` Edge: `limit` w przerwie między czekaniami daje FAIL zamiast kodu 2 — potwierdzone, epika każe tu „nie dotyczy”; `Wait-Screen` liczy `limit` od startu przebiegu, a przed werdyktem jest ostatnie sprawdzenie. Dowód na kopii bundla: kod 2.
  - `[low]` `[reject]` Edge: `modal` przy zamknięciu `/title` może nie zdążyć się pojawić — prawda co do czasu, ale wszystkie zmierzone przebiegi go mają, a poprawka to druga tolerancja w porównaniu; w razie wystąpienia kontrola zgłasza to głośno.
  - `[low]` `[patch]` Edge: Home bez sprawdzenia pierwszego planu — ta sama poprawka co wiersz Blind.
  - `[low]` `[reject]` Edge: przebieg przez północ UTC — carried: ok. 1 min i powtórka rozstrzyga, jak we wpisie 7.
  - `[low]` `[patch]` Edge: `-ScreenSeconds` 5-9 krótsze niż 10 s fallbacku — potwierdzone; `ValidateRange(15, 120)`.
  - `[low]` `[reject]` Edge: Ctrl+C albo błąd startu Edge zostawia kopię profilu — carried: rzadkie, a poprawka to obsługa sygnału w narzędziu ręcznym.
  - `[low]` `[reject]` Edge: brak terminu na odpowiedź CDP w narzędziu zrzutu — carried: ten sam wiersz o zawieszonym CDP.
  - `[low]` `[reject]` Edge: nieudane czekanie w zrzucie daje kod 0 — carried: zły ekran w fixture oblewa `screens.test.ts`.
  - `[medium]` `[patch]` Gap: strażnik nie ma testu komentarza przed doctype, gdzie stoi znacznik każdego fixture'a — trzy nowe przypadki; mutacja korzenia obchodu teraz oblewa 2 testy.
  - `[low]` `[patch]` Gap: test nazwany od rozpoznania nie uruchamia drivera — ta sama poprawka co wiersz Blind; mutacja `KEPT_UIA` teraz oblewa `driver rozpoznaje profiles po oczyszczeniu`.
  - `[low]` `[reject]` Gap, inne: `copyOf` kopiuje nazwę elementu ze zrzutu — ten sam powód co wiersz Blind o nazwach elementów.
  - `[medium]` `[patch]` Intent: „po każdej zmianie” a granica dokumentu — ta sama poprawka co wiersz Blind o trasie do odtwarzacza.
  - `[low]` `[reject]` Intent: DW-84 mówi, że kontrola obejmuje zmiany w jednym dokumencie, a to tylko część — prawda przed tą poprawką, a sama poprawka to edycja ledgera, który należy do orkiestratora.
  - `[maybe-false]` `[defer]` Intent: `watch`, `error`, `watch` na `/watch/1` i tolerancja w kontroli — carried: ta sama pozycja `deferred` (DW-85).
  - `[false]` `[reject]` Intent: zamknięcie karty daje przejściowy `modal` — modal jest wtedy w DOM, a reguła nazywa to poprawnie; opisane w Plan Change Log.
  - `[false]` `[reject]` Intent: fallback daje `error` na każdej nierozpoznanej stronie — carried: to reguła ticketu.
  - `[false]` `[reject]` Intent: host nie trzyma ekranu, więc wpisy 9-12 nie mają na czym się oprzeć — sekcja Never tego zakazuje, a wpisy 9-11 pracują na stronie, gdzie driver ma `recognizeScreen`.
  - `[low]` `[reject]` Intent: przez binding na jsdom idą tylko `browse` i `modal`, a logowanie jest złączone tylko żywo — carried: kod wysyłki nie zależy od nazwy, a żywy pomiar to łączy.
  - `[low]` `[reject]` Intent: `limit` nie przechodzi drutem w żadnym teście ani przebiegu — carried: ten sam wiersz, a host ma test na `limit`.
  - `[low]` `[patch]` Intent: strażnik nie wymaga znacznika pochodzenia — potwierdzone; test czyta pierwszą linię każdego fixture'a, mutacja `limit.html` go oblewa.
  - `[low]` `[reject]` Intent: test oczyszczania ma zmyślony zrzut, a łańcucha nie da się sprawdzić w repo — carried: surowe zrzuty nie mogą trafić do repo.
  - `[low]` `[reject]` Intent: oczyszczanie zostawia wartości, których szuka driver — carried: prawdziwą stronę sprawdza żywa kontrola.
  - `[low]` `[patch]` Intent: przesłanka `error` w AD-13 — ta sama poprawka co wiersz Blind o AD-13.
  - `[false]` `[reject]` Intent: AD-7, memlog i kontrola wymieniają w odbiorze tylko `limit` — carried: nota epiki obejmuje też `error`, a plan nazywa oba.
  - `[false]` `[reject]` Intent: diff dopisuje DW-84 do DW-86 wbrew Never — te linie dopisał orkiestrator z pola `deferred` (`origin: spec-deferred`), a commit budowy `16182f7` ich nie ma.
  - `[low]` `[reject]` Intent: bfcache tylko na atrapach, a `resend` przy `null` nic nie wysyła od razu — prawda, a test to przypina; `error` wraca najpóźniej po 10 s, a host tylko loguje.
  - `[false]` `[reject]` Intent: selektory w `sanitize-fixture.mjs` poza katalogiem drivera — to narzędzie z listy zadań planu, poza bundlem.
  - `[false]` `[reject]` Intent: `/watch/1` a zakaz `/watch` poza `progress-card` — zakaz chroni historię konta, zły id nie jest tytułem, a kryterium przyjęcia każe ten krok.
  - `[false]` `[reject]` Intent: AD-6 zmienia „DOM dopiero przy akcji” — zapis zgadza się z kodem, a treść nadal czyta dopiero akcja albo sprawdzenie ekranu.
  - `[low]` `[patch]` Intent: zdania limitu działają w każdym fixture'ze — carried: komentarz strażnika mówi to wprost, bez nowej poprawki.
  - `[low]` `[reject]` Intent: nowa sonda zamiast harnessu spike'a — carried: ta sama metoda, a harness nie ma komendy zrzutu.
  - `[maybe-false]` `[defer]` Intent: wykrywanie tylko przez `childList` — carried: ta sama pozycja `deferred` (DW-84); nowe trasy w jednym dokumencie przeszły, a sam adres bez mutacji pozostaje niezmierzony.
  - `[false]` `[reject]` Intent: `limit.html` i `error.html` są ręczne — carried: ticket właśnie to zleca.

## Design Notes

**Reguła rozpoznania (pierwsze dopasowanie).** `path` = `location.pathname` bez prefiksu `/^\/[a-z]{2}(-[a-z]{2})?(?=\/|$)/i`, pusta ścieżka to `/`.

```ts
const ERROR = '.error-page, .nfp-fatal-error-view, .watch-video--error-view';
const GATE = '[data-uia="profile-gate-screen"], [data-uia="profile-selector"]';
const LIMIT = /too many (people|devices|screens)|more (devices|screens)|in use on (too many|another)|zbyt wiel\p{L}* (os|urządz|ekran)|zbyt dużo (os|urządz|ekran)|limit (ekran|urządze)/iu;

const err = document.querySelector(ERROR);
if (err) return LIMIT.test(err.textContent ?? '') ? LIMIT_SCREEN : ERROR_SCREEN;
if (/^\/watch(\/|$)/.test(path) && !document.querySelector('video') && LIMIT.test(document.body?.textContent ?? '')) return LIMIT_SCREEN;
if (document.querySelector(GATE)) return PROFILES;
if (/^\/watch(\/|$)/.test(path) && document.querySelector('[data-uia="watch-video"]')) return WATCH;
const modal = !!document.querySelector(MODAL), member = !!document.querySelector('a[data-uia="nav-home"]');
if (/^\/title(\/|$)/.test(path) && (modal || member)) return TITLE;
if (modal) return MODAL_SCREEN;
if (!member) return null;
if (/^\/search(\/|$)/.test(path)) return SEARCH;
if (/^\/(browse|latest|games)(\/|$)/.test(path)) return BROWSE;
return null;
```

Tekst `body` czytany jest tylko na `/watch` bez `video`, czyli w ładowaniu i na ekranie, którego struktury nie znamy. Tytuł zawierający zdanie limitu może dać chwilowe `limit` w ładowaniu; to rzadkie i znika po starcie `video`.

**Obserwator `web/page/runtime/screen.ts`.** `watchScreens(win, driver, send)`. `SCREEN_CHECK_MS = 100`, `UNRECOGNIZED_AFTER_MS = 10_000`, oba eksportowane.
- `new win.MutationObserver(schedule).observe(win.document, { childList: true, subtree: true })`: `document` istnieje przed `documentElement`, a skrypt startowy biegnie przed stroną, więc konstruktor jest natywny. Bez `attributes` i `characterData`, żeby napisy i pasek postępu nie budziły sprawdzenia częściej, niż muszą.
- `schedule`: bez trwającego timera ustawia `setTimeout(check, SCREEN_CHECK_MS)`. Pierwsze `schedule` zaraz po starcie.
- `check`: wynik drivera w `try/catch`, wyjątek znaczy `null`. Ekran: kasuje timer terminu, wysyła, gdy para różni się od ostatniej. `null`: bez trwającego timera terminu ustawia `setTimeout` na `UNRECOGNIZED_AFTER_MS`, który sprawdza jeszcze raz i przy `null` wysyła `{name:'error', root:true}`.
- `resend`: zapomina ostatnią parę i woła `check`.

10 s, bo zimny start `/browse` musi zdążyć narysować bramkę, a późne `error` nic nie psuje: `error` jest `root` jak bramka i `browse`, a następny komunikat je poprawia. Kontrola zapisuje zmierzony czas pierwszego `pageScreen` od startu. Wyjścia poza obserwator nie ma: host tylko loguje.

**Strażnik: wynik DW-82 i DW-83 w planowaniu.** Prawdziwy zrzut ma w atrybutach strukturalnych identyfikatory i zdania (lista wyżej), więc zwolnienia zostają zaostrzone do list wartości.
- `data-uia`: `^[A-Za-z0-9_+-]{1,64}$`, bez ciągu 12 lub więcej wielkich liter pod rząd (identyfikator profilu), bez spacji i adresów. `profile-selector+tile-` tylko bez sufiksu, co pilnuje istniejąca reguła surowego tekstu.
- `class`: każdy token z listy `CLASS_TOKENS`: `error-page`, `not-found`, `player`, `watch-video`, `watch-video--error-view`, `watch-video--loading-view`, `nfp-fatal-error-view` i `error-page--*` z pomiaru.
- `id`: tylko `appMountPoint`. `aria-labelledby` wypada z listy budowy, więc idzie przez tekst i pada.
- `role`, `type`, `lang`, `tabindex`, `aria-hidden`, `aria-modal`: zamknięte zbiory wartości: role z fixture'ów, `button|text|password|submit`, `pl|en`, `-1|0`, `true|false`.
- `href`: `^/(browse|latest|games|search|login|title/\d{1,4}|watch/\d{1,4})?(\?(jbv|q)=\d{1,4})?$`.
- Komentarz cały pasuje do `^Odtworzone ręcznie ze struktury \S+, \d{4}-\d{2}-\d{2}; treść to zastępniki\.$` albo `^Zrzut oczyszczony: [a-z]+, \d{4}-\d{2}-\d{2}\.$`.
- Tekst: `ALLOWED_TEXT` plus dwa jawne zdania limitu dla `limit.html`: `Zbyt wiele osób korzysta teraz z Twojego konta.` i `Too many people are using your account right now.` Inne zdania padają.

Wykonawca sprawdza na zrzutach planowania, czy tytuły (wartości `aria-label` kart i modalu) i nazwy profili (`aria-label` kafelków) występują w `id`, `class`, `data-uia`, `role`, `aria-labelledby`, `href`, komentarzach. W notatkach zapisuje tylko liczby trafień na atrybut.

**Oczyszczanie `sanitize-fixture.mjs`.** Lista dozwolona, a nie usuwanie: nowy dokument buduje się z elementów wybranych ze zrzutu, a wszystko inne wypada, przy czym dzieci wybranych elementów przechodzą do najbliższego wybranego przodka.
- Zachowane `data-uia`: `navigation`, `navigation+group+items`, `nav-home`, `nav-series`, `navigation+actions+search+icon`, `navigation+actions+search+input+container`, `navigation+actions+search+input`, `home-page`, `browse-page-sections`, `carousel-row-section-<n>`, `carousel-scroller`, `carousel-hawkins-left-button`, `carousel-hawkins-right-button`, `*-card`, `modal-motion-container-DETAIL_MODAL`, `previewModal-closebtn`, `play-button`, `profile-gate-screen`, `profile-selector`, `profile-selector+tile-*`, `profile-selector+add`, `profile-gate-screen+manage`, `search-page`, `gallery`, `watch-video`, `watch-video-loading-view`, `nfplayer-exit`, `player`, `video-canvas`, `control-*`, `timeline`, `field-userLoginId`, `field-password`, `continue-button`. Oraz element `video` bez atrybutów.
- `profile-selector+tile-<id>` zamienia na `profile-selector+tile-`.
- Limity: 3 pierwsze wiersze, 8 kart w wierszu, 8 kart galerii, po 4 kafelki profilu.
- Atrybuty: tylko `data-uia` i wartości z zamkniętych zbiorów strażnika. `aria-label` karty → `Tytuł <n>`, wiersza → `Wiersz <n>`, przycisku → `Przycisk <n>`, kafelka → `Profil <n>`. `href` karty → `/browse?jbv=<n>`, `play-button` → `/watch/<n>`, reszty brak; `n` to numer kolejny, nie id.
- Tekst wypada w całości. Pierwszym węzłem jest `<!-- Zrzut oczyszczony: <screen>, <date>. -->`, `html lang="pl"`.

`browse.html` z narzędzia ma zachować układ potrzebny testom ruchu: rząd z 2 kartami `progress-card` i rząd z 8 kartami. Zrzut `02-browse` ma ten układ w dwóch pierwszych wierszach z kartami; gdy nie, test pobiera wiersze po liczbie kart.

**`limit.html` i `error.html`.** Znacznik `<!-- Odtworzone ręcznie ze struktury /watch, 2026-10-31; treść to zastępniki. -->`. Struktura z `11-watch-bad-id`: `watch-video` > `watch-video--error-view` > `error-page player` > `error-page--content` > `h1`, `error-page--content--body`, `error-page--content--buttons` > `a[href="/"][tabindex="-1"]` > `button[type="button"]` z `Akcja 1`. `limit.html` ma w `h1` jedno z dozwolonych zdań limitu, a to zdanie jest odtworzeniem z S2, S4 i wzorca runnera, nie zmierzonym tekstem Netflixa.

**Żywa kontrola `tools/check-netflix-screens.ps1`.** Szkielet jak `check-netflix-dpad.ps1` (kopia pomocników, jak w poprzednich kontrolach): Windows PowerShell, port 9239, kafelek `netflix-screens-check`, profil `profiles\netflix-screens-check`, plik bez bajtów spoza ASCII, wyniki w `logs\netflix-screens-evidence-<ts>\measurements.jsonl`. Kroki, każdy przez `Invoke-PageEvaluate` z `location.assign` albo kliknięciem sondy, z oczekiwaniem do 30 s na nowy wpis `pageScreen`:
1. Start przez OK na kafelku (`Set-Front`), pierwszy `pageHello`, potem `profiles`, root `true`. Bez bramki: krok „nie dotyczy”.
2. Kliki sondy bramki → `browse`, root `true`. Zapis czasu pierwszego `pageScreen` od `pageHello`.
3. Klik `a[data-uia="progress-card"]`, a bez niej pierwszej karty → `modal`, root `false`. Klik `previewModal-closebtn` → `browse`.
4. `/title/<jbv>` → `title`, root `false`. Powrót na `/browse`.
5. `/search?q=a` → `search`, root `false`. Powrót na `/browse`.
6. Tylko przy karcie `progress-card`: `/watch/<jbv>` → `watch`, root `false`, odczyt `document.visibilityState` i obecności `video`, po 3 s `/browse` → `browse`. Bez karty: „nie dotyczy”.
7. `/watch/1` → `error`, root `true`. `/definitely-not-a-page` → `error`, root `true`.
8. `Network.clearBrowserCookies` krótkim połączeniem sondy, tylko na tej kopii (strażnik nazwy profilu), `/browse` → `error`, root `true`, po ok. 10 s, na stronie logowania.
9. `Home`. Na koniec: pełna sekwencja `name` i `root` w `measurements.jsonl`, bez duplikatów pod rząd, bez `error` przed krokiem 7, `pageMessageRejected` 0, `webdriver` false, poziomy logu bez `warn` i `error` poza `appIconMissing` i oczekiwanymi po wylogowaniu. `limit: nie dotyczy`, bo nie da się go wywołać bez nadzoru.

Kod 0 = PASS, 1 = FAIL, 2 = nie dotyczy z powodem. Jbv nie trafia do pliku dowodów.

## Verification

Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), zidentyfikowane 2026-10-31. `web/node_modules` i `publish` nie istnieją w tym worktree. Zadanie `MediaStation-PauseMeasure` istnieje w stanie `Ready`, a `foreground.lock` brak.

**Commands:**
- `npm ci` w `web/` -- kod 0.
- `dotnet build MediaStation.slnx -c Release` -- 0 ostrzeżeń, 0 błędów. Eksport schematu daje `page-screen`.
- `dotnet test MediaStation.slnx -c Release --no-build` -- wszystko przechodzi, 0 pominiętych.
- `npm test`, `npm run typecheck`, `npm run build:page` w `web/` -- kod 0.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` -- kod 0, `page\runtime.js` ma `profile-gate-screen`, bez `fixtures`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-screens.ps1` -- kod 0 albo 2 z powodem w planie.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` -- kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-action.ps1` -- kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-e2e.ps1` -- kod 0.

**Mutacje (każda ma oblać właściwy test, kod przywrócony):** kolejność błąd i bramka zamieniona; `title` bez warunku ścieżki; `root` odwrócony na jednym ekranie; brak normalizacji prefiksu; brak `if (!member) return null`; fallback `error` bez terminu; wysyłka bez porównania z poprzednią; brak `try/catch`; `screen` bez porównania `id`; `Parse` z `Options` zamiast `ReadOptions`; `PageAnswered` na `screen`; strażnik bez listy `class`; oczyszczanie bez zamiany `href`.

**Manual checks (if no CLI):**
- Przejrzeć każdy plik `fixtures/*.html`: brak treści z konta. TV, fizyczny pilot i prawdziwy ekran `limit` sprawdza odbiór epiki.

**Weryfikacja końcowa koordynatora, po poprawkach z przeglądu (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-10-31, świeża publikacja).** Ta tabela zastępuje wcześniejsze liczby. `foreground.lock` nie istniał przed przebiegami. Fizyczny pilot, TV i prawdziwy `limit`: niedostępne w tym przebiegu, sprawdza je odbiór epiki.

| Polecenie | Wynik |
|---|---|
| `npm ci`, `npm test`, `npm run typecheck`, `npm run build:page` w `web/` | kody 0; 21 plików, 546 testów przechodzi |
| `dotnet build MediaStation.slnx -c Release` | kod 0; 0 błędów |
| `dotnet test MediaStation.slnx -c Release --no-build` | kod 0; 1841 przechodzi, 0 pominiętych |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0; `page\runtime.js` ma `profile-gate-screen`, w `page\` 0 plików `.html` |
| `tools/check-netflix-screens.ps1` | kod 0, PASS; `netflix-screens-evidence-20261031-140406` |
| `tools/check-netflix-dpad.ps1` | kod 0, PASS; `netflix-dpad-evidence-20261031-140504` |
| `tools/check-browserhost-action.ps1` | kod 0, PASS; `browserhost-action-evidence-20261031-140536` |
| `tools/check-browserhost-e2e.ps1` | kod 0, 5 faz, 11 pass, 0 fail, 0 skipped; `browserhost-e2e-20261031-140554` |
| `git diff --stat <baseline_revision> -- src` | tylko `PageMessages.cs`, `ContractJson.cs`, `BrowserHost.PageMessages.cs` |

Po przebiegach nie ma działającego MediaStation, kopii profilu ani `apps.json.restore-bak`.

**Przegląd ręczny fixture'ów:** wszystkie `aria-label` to `Profil`, `Przycisk`, `Tytuł` albo `Wiersz` z numerem, wszystkie `href` to `/`, `/browse?jbv=<n>` albo `/watch/<n>`, a `data-uia` to wyłącznie nazwy budowy strony. Brak adresów, e-maili i treści z konta.

**Weryfikacja po przeglądzie uzupełniającym (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-10-31, świeża publikacja).** Ta tabela zastępuje wcześniejsze liczby. `foreground.lock` nie istniał przed przebiegami, a zadanie `MediaStation-PauseMeasure` było w stanie `Ready`. Fixture'y nie zmieniły się w tym przebiegu, więc przegląd ręczny wyżej obowiązuje. Fizyczny pilot, TV i prawdziwy `limit`: niedostępne bez nadzoru, sprawdza je odbiór epiki. Zrzutów ekranu nie ma, bo ticket nie ma kryteriów wizualnych: dowodem są asercje na logu JSONL.

| Polecenie | Wynik |
|---|---|
| `npm ci`, `npm test`, `npm run typecheck`, `npm run build:page` w `web/` | kody 0; 21 plików, 622 testy przechodzą |
| `dotnet build MediaStation.slnx -c Release` | kod 0; 0 błędów |
| `dotnet test MediaStation.slnx -c Release --no-build` | kod 0; 1841 przechodzi, 0 pominiętych |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0; `page\runtime.js` ma `profile-gate-screen`, w `page\` 0 plików `.html` i 0 katalogów `fixtures` |
| `web/page/dist/runtime.js` | ma `profile-gate-screen`; nie ma `__msDeliver`, `Tytuł`, `findForbidden`, `browse-page-sections` |
| `tools/check-netflix-screens.ps1` | kod 0, PASS, 3 przebiegi po poprawce sekwencji; ostatni `netflix-screens-evidence-20261031-144333` |
| `tools/check-netflix-dpad.ps1` | kod 0, PASS; `netflix-dpad-evidence-20261031-144458` |
| `tools/check-browserhost-action.ps1` | kod 0, PASS; `browserhost-action-evidence-20261031-144536` |
| `tools/check-browserhost-e2e.ps1` | kod 0, 5 faz, 11 pass, 0 fail, 0 skipped; `browserhost-e2e-20261031-144559\report.jsonl` |
| `git diff --stat <baseline_revision> -- src` | tylko `PageMessages.cs`, `ContractJson.cs`, `BrowserHost.PageMessages.cs` |

Asercje `measurements.jsonl` we wszystkich 3 przebiegach: `sameDocument` true dla `search` i `watch`, `visibility` `visible`, `video` true, `pageMessageRejected` 0, `pageHello` 10, 0 powtórzeń, 0 problemów, pierwszy `pageScreen` 168-231 ms, `error` na logowaniu 10070-10079 ms. Sekwencja: `profiles`, `browse`, `modal`, `browse`, `modal`, `browse`, `title`, `modal`, `browse`, `search`, `browse`, `search`, `browse`, `watch`, `browse`, `modal`, `watch`, `browse`, `modal`, `browse`, `watch`, `error`, `watch`, `browse`, `error`, `browse`, `error`.

Pierwszy przebieg po dopisaniu tras w jednym dokumencie dał kod 1 (`netflix-screens-evidence-20261031-143341`): `modal` po wyjściu z `watch` nie był w oczekiwanej sekwencji. Oczekiwanie poprawione według pomiaru, a kontrola sprawdza to teraz przy każdym przebiegu.

**Mutacje przeglądu uzupełniającego: 14 z 14 oblanych, kod przywrócony, `npm test` znów przechodzi.** Korzeń obchodu strażnika od `documentElement`; oczyszczanie bez `profile-gate-screen` i `profile-selector`; strażnik bez `nfplayer-exit`; strażnik bez `ranked-card`; tekst widoku błędu przez `textContent`; `WATCH_PATH` bez `i`; `BROWSE_PATH` bez `i`; znacznik przyjmujący oczyszczony `limit` i `error`; `limit.html` ze znacznikiem oczyszczonego; strażnik bez listy `data-uia`; `id` bez listy; komentarz bez listy; `control-*` bez listy; sufiks `-card` bez zamiany. Pięć ostatnich dotyczy ryzyka nazwanego przez pierwszy przegląd.

**Gałęzie kontroli na kopii publikacji z poprawionym `runtime.js`, poza repo:** `limit` w trakcie czekania: kod 2 (`netflix-screens-evidence-20261031-144012`). `limit` w przerwie między czekaniami: kod 2 (`-144050`). Brak `pageHello`: kod 1 (`-144131`). Po przebiegach nie ma działającego MediaStation, kopii profilu ani `apps.json.restore-bak`.

## Auto Run Result

Status: built. Maszyna: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`). Przebieg to przegląd uzupełniający. Ticket nie jest oznaczony jako `done`: robi to orkiestrator.

**Podsumowanie.** Driver `netflix` rozpoznaje osiem ekranów, a PageRuntime wysyła `screen{name, root}` po każdej zmianie wykrytej w DOM. Ekran nierozpoznany, np. logowanie, po 10 s zgłasza się jak `error`. `PageProtocol.Parse` przyjmuje `screen`, a host loguje `pageScreen` i nic więcej z nim nie robi. Fixture'y powstają z prawdziwych zrzutów przez listę dozwoloną, `limit` i `error` są odtworzone ręcznie i oznaczone, a strażnik jest zaostrzony po przeglądzie zrzutów. Ten przebieg dołożył żywy dowód na zmiany w jednym dokumencie i poprawił 12 wpisów z przeglądu.

**Pliki (cała zmiana):**
- `src/MediaStation.Core/Contracts/PageMessages.cs`, `ContractJson.cs` -- rekord `PageScreen`, gałąź w `Parse`, eksport schematu.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs` -- log `pageScreen`, bez `PageAnswered`.
- `tests/MediaStation.Core.Tests/BrowserHostTests.PageMessages.cs`, `BrowserHostTests.DocumentReload.cs`, `CoreMessageContractTests.cs` -- przyjęcie, log, odrzucenia, schemat, brak końca czekania po reloadzie.
- `web/page/runtime/screen.ts`, `screen.test.ts` -- obserwator ekranów i jego testy.
- `web/page/runtime/driver.ts`, `runtime.ts`, `runtime.test.ts`, `bundle.test.ts`, `bundle.dom.test.ts` -- API drivera, start obserwatora, dowód na bundlu.
- `web/page/drivers/netflix/driver.ts`, `screens.test.ts` -- reguła rozpoznania; w tym przebiegu ścieżki bez względu na wielkość liter i tekst widoku błędu bez `script`.
- `web/page/drivers/netflix/fixture-guard.ts`, `fixture-guard.test.ts` -- zamknięte listy; w tym przebiegu znacznik bez oczyszczonego `limit` i `error`, testy komentarza przed doctype i znacznika pochodzenia.
- `web/page/drivers/netflix/fixtures/*.html` -- dziewięć fixture'ów, bez zmian w tym przebiegu.
- `web/scripts/sanitize-fixture.mjs`, `web/page/drivers/netflix/sanitize-fixture.test.ts`, `web/tsconfig.json` -- oczyszczanie; w tym przebiegu eksport list i testy rozpoznania oraz zgodności ze strażnikiem.
- `tools/netflix-dump-screens.mjs` -- powtarzalny zrzut ekranów na kopii profilu.
- `tools/check-netflix-screens.ps1` -- żywa kontrola; w tym przebiegu trasy w jednym dokumencie, `limit` od startu przebiegu, bramka przed Home, czas logowania w zakresie, `ValidateRange(15, 120)`.
- `architecture-mediastation/architecture-mediastation.md`, `.memlog.md` -- AD-6, AD-7, AD-13; w tym przebiegu powód ręcznego `error.html` i pomiar tras w jednym dokumencie.
- `deferred-work.md` -- DW-84 do DW-86 dopisał orkiestrator; ten przebieg ich nie zmieniał, a jedynie zatwierdził w commicie, bo krok końcowy wymaga czystego drzewa.

**Wyniki przeglądu uzupełniającego.** 52 zgłoszenia: 0 high, 4 medium, 36 low, 9 false, 3 maybe-false. Bez `intent_gap` i `bad_plan`.
- Poprawione wpisy: 3 medium (trasy w jednym dokumencie w kontroli, `limit` w przerwie między czekaniami, test komentarza przed doctype) i 9 low (zgodność list strażnika i oczyszczania, AD-13 i znacznik `limit`/`error`, test rozpoznania po oczyszczeniu, bramka przed Home, czas logowania, wielkość liter w ścieżce, `script` w widoku błędu, `ValidateRange`, wymagany znacznik pochodzenia).
- Odroczone: 1 nowa pozycja `medium (unverified)`: zmierzony tylko pierwszy profil. Pozycje DW-84 i DW-85 przeniesione bez zmian.
- Odrzucone jako `low`, nowe:
  - DW-82 i DW-83 otwarte: ledger należy do orkiestratora;
  - nazwy elementów, atrybutów i doctype w strażniku (3 wiersze): tytuł tam nie trafia, a poprawka to nowe listy;
  - para `browse`, root false w hoście: jedynym nadawcą jest driver, a host tylko loguje;
  - `watch.html` a ruch myszy: dotyczy tylko kolejnego zrzutu i wymaga pomiaru;
  - krok 6 bez oceny `visibility` i `video`: `watch` z ładowania to poprawne rozpoznanie;
  - wiersze „zapisane w ryzykach”: poprawka to edycja planu, a ryzyka są niżej;
  - `last` po przerwie CDP: skutkiem jest brak linii logu;
  - termin po bfcache i `resend` przy `null` (2 wiersze): `error` wraca najpóźniej po 10 s;
  - `modal` przy zamknięciu `/title` może nie zdążyć: wszystkie przebiegi go mają, a porażka byłaby głośna;
  - DW-84 a zakres kontroli: poprawka to edycja ledgera.
- Odrzucone jako `low`, przeniesione z pierwszego przeglądu (9 wierszy): północ UTC, Ctrl+C, zawieszone CDP, nieudane czekanie w zrzucie, drut na jsdom, `limit` poza drutem, zmyślony zrzut w teście, wartości drivera a oczyszczanie, sonda zamiast harnessu. Powody w Triage Log.
- Odrzucone jako `false` (9): przejściowy `modal`, fallback `error`, brak stanu ekranu w hoście, odbiór `limit` i `error`, DW-84 do DW-86 a Never, selektory w `sanitize-fixture.mjs`, `/watch/1` a zakaz `/watch`, AD-6, ręczne `limit` i `error`.

**Follow-up review: nie.** Na przeglądzie uzupełniającym kolejny wynika tylko z poprawionego `high`, a tu poprawiono 0 high, 3 medium, 9 low. Ryzyko nazwane przez pierwszy przegląd jest sprawdzone: listy strażnika i oczyszczania przeszły przez mutacje, a gałęzie kontroli `limit` i brak `pageHello` zaszły na kopii publikacji.

**Weryfikacja.** Tabela wyżej: 622 testy `web`, 1841 testów .NET, build, typecheck, publikacja, cztery żywe kontrole z kodem 0, 14 mutacji, 3 gałęzie kontroli. Żywa sekwencja objęła `profiles`, `browse`, `modal`, `title`, `search`, `watch` i `error`, także na stronie logowania.

**Dla orkiestratora:**
- DW-82 i DW-83 są rozstrzygnięte: przegląd zrzutów i zamknięte listy strażnika. Statusów w ledgerze nie zmieniałem.
- Nowa pozycja `deferred` czeka na wpis do ledgera.
- Niezatwierdzone dopiski DW-84 do DW-86 weszły do commitu tego przebiegu bez zmiany treści, bo krok końcowy wymaga czystego drzewa.

**Ryzyka, które zostają:**
- Prawdziwy `limit` nie jest zmierzony, a inne zdanie Netflixa da `error`. Odbiór epiki ma sprawdzić `limit` i `error` wobec prawdziwych ekranów.
- Zmierzony jest tylko pierwszy z 4 profili.
- Wyjście z `watch` przez historię daje `browse` na 162-193 ms, a potem `modal`. Reguła Back we wpisie 12 musi to uwzględnić, bo `browse` jest `root`. Zamknięcie karty na `/title` daje `title`, `modal`, `browse`, a na `/watch/1` po `error` pada jeszcze `watch`.
- Sam adres, klasa albo tekst bez mutacji `childList` nie budzi sprawdzenia (DW-84). Trasy z ponownym rysowaniem przeszły, a takiej zmiany nikt nie zmierzył.
- Kontrole otwierały `/watch` na karcie `progress-card` na prawdziwym koncie, teraz dwa razy w przebiegu, po kilka sekund, więc pozycja tego tytułu mogła się przesunąć. Nowy tytuł nie wystartował.
- Surowe zrzuty z tytułami i nazwami profili leżą lokalnie w `%LOCALAPPDATA%\MediaStation\logs\fixture-dump-*`, poza repo i bez retencji. Wzorzec limitu ma cztery kopie bez testu zgodności, a kopie w narzędziach decydują tylko o „nie dotyczy”.
- Strażnik nie sprawdza nazw elementów, nazw atrybutów ani doctype.
- Świeży zrzut odtwarzacza nie ma `control-*` bez ruchu myszy, więc `watch.html` zostaje z planowania.
- TV i fizyczny pilot sprawdza odbiór epiki. Node 24.20.0 jest poniżej `engines` (>=24.22.0); npm tylko ostrzega.

