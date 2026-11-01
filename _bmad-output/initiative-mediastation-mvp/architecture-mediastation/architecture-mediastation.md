---
name: 'MediaStation MVP'
type: architecture-spine
purpose: build-substrate
altitude: initiative
paradigm: 'hexagonal (ports & adapters) z jednowątkowym actor core (Orchestrator jako single-writer)'
scope: 'MediaStation MVP: pełnoekranowy shell TV na Windows 11 (UM760), sterowanie Netflixem w Edge przez CDP, wejście z pilota/klawiatury/gamepada, audio focus, Moonlight, aplikacje natywne, „Do oceny”'
status: final
created: '2026-10-16'
updated: '2026-11-01'
binds: [brief-mediastation, forge-filmweb-rating-prompt, ux-mediastation]
sources:
  - ../brief-mediastation/brief-mediastation.md
  - ../brief-mediastation/addendum.md
  - ../research-browser-control-for-streaming-services/research-browser-control-for-streaming-services.md
  - ../research-browser-control-for-streaming-services/imports/spike-results-um760.md
  - ../forge-filmweb-rating-prompt/forge-filmweb-rating-prompt.md
  - ../ux-mediastation/EXPERIENCE.md
  - ../ux-mediastation/DESIGN.md
  - ../change-mediastation/change-mediastation.md
  - ../spec-mediastation/spec-mediastation.md
  - ../change-osk-everywhere-github-update/change-osk-everywhere-github-update.md
  - ../../../spike/
companions: []
---

# Architecture Spine: MediaStation MVP

## Design Paradigm

**Hexagonal (ports & adapters) z jednowątkowym actor core.** `Orchestrator` to jedyny writer stanu sesji. Wykonawcy (AppHosts, WindowManager, AudioRouter, InputHub, SystemEvents, Store, Updater) implementują porty: wykonują komendy i raportują fakty jako zdarzenia, ale niczego nie decydują. Shell UI jest widokiem: wysyła intencje i renderuje snapshot stanu.

| Warstwa | Gdzie | Zawiera |
| --- | --- | --- |
| Core | `src/MediaStation.Core` (`net10.0`, bez referencji do Windows) | Orchestrator, stan sesji, polityki (`RatingPolicy`, `BackPolicy`), wszystkie kontrakty: Actions, Intents, Commands, Events, view-model, protokół strony, schematy konfiguracji i `data/`, `ErrorCode` |
| Platform (adaptery portów) | `src/MediaStation.App/Platform/*` | Win32 interop: Input, Window, Audio, System |
| Hosts (adaptery portów) | `src/MediaStation.App/Hosts/*` | BrowserHost (CDP), MoonlightHost, NativeAppHost |
| Store / Config / Update | `src/MediaStation.App/Store`, `Config`, `Update` | pliki JSON; sprawdzanie i pobieranie release'ów (AD-17) |
| Shell | `src/MediaStation.App/Shell` + `web/shell` | host WPF + WebView2, UI w React |
| Page bundle | `web/page/runtime` + `web/page/drivers/<service>` | PageRuntime + ServiceDriver wstrzykiwane do strony serwisu |

```mermaid
flowchart LR
  subgraph App["MediaStation.App (net10.0-windows)"]
    IH["InputHub<br/>wątek hook LL + Raw Input + XInput"]
    SE["SystemEvents<br/>power, procesy"]
    AH["AppHosts<br/>BrowserHost / MoonlightHost / NativeAppHost"]
    WM["WindowManager"]
    AR["AudioRouter"]
    ST["Store + Config"]
    UP["Updater<br/>GitHub Releases"]
    SH["Shell host<br/>WPF + WebView2"]
  end
  subgraph Core["MediaStation.Core (net10.0)"]
    O(("Orchestrator"))
  end
  IH -- Action --> O
  SE -- Event --> O
  AH -- Event --> O
  ST -- Event --> O
  UP -- Event --> O
  SH -- Intent --> O
  O -- Command --> AH
  O -- Command --> WM
  O -- Command --> AR
  O -- Command --> ST
  O -- Command --> UP
  O -- "SetInputRouting" --> IH
  O -- "ViewModel snapshot<br/>Action (tryb shell)" --> SH
  AH <-. "CDP ws://127.0.0.1 / bridge" .-> PB["Page bundle<br/>PageRuntime + ServiceDriver"]
```

Strzałki to jedyne dozwolone kierunki zależności i komunikacji. Wykonawca nigdy nie woła innego wykonawcy bezpośrednio.

## Invariants & Rules

### AD-1: Mechanizm sterowania przeglądarką: B (hybryda D3) [ADOPTED]

- **Binds:** BrowserHost, page bundle, smoke test
- **Prevents:** powrót do Playwrighta, spatial navigation albo flag, które zmieniają DRM, jakość lub ślad automatyzacji
- **Rule:**
  - BrowserHost uruchamia `msedge.exe`/`chrome.exe` z flagami `--user-data-dir=<profiles\<appId>> --remote-debugging-port=<cdpPort> --no-first-run --no-default-browser-check --autoplay-policy=no-user-gesture-required`, plus jedną flagą trybu okna: **`--kiosk`** (spike 6.1, UM760, Edge 156.0.4314.42). Okno zajmuje cały monitor bez ramki, paska tytułu, zakładek i paska adresu (także po najechaniu na górną krawędź). `f` włącza pełny ekran HTML, `Escape` go wyłącza i nie wychodzi z kiosku. `ShowWindow(SW_MINIMIZE)` i `SW_RESTORE` wystarczają (bez `SW_HIDE`): odtwarzanie biegnie w zminimalizowanym oknie, a po przywróceniu okno znów pokrywa monitor. Okno na wierzch nadal wynosi WindowManager (`SetForegroundWindow` z odblokowaniem, S10), bo okno zasłonięte przez inną aplikację zgłasza `visibilityState=hidden`, a Netflix wtedy nie startuje odtwarzania (wyjątek: reload na `/watch`, AD-10, „Wyjątek od AD-5”). Kiosk zamyka się przez `CloseMainWindow` bez błędów. Odrzucone: `--app` (okno 945×1012 z paskiem tytułu, `f` i `Escape` przełączają między małym oknem a pełnym ekranem, nie do trybu pełnoekranowego) i `--start-fullscreen` (najechanie na górną krawędź odsłania zakładki i pasek adresu, po poprzednim zamknięciu, także przez `CloseMainWindow`, pojawia się dymek „Przywróć strony”). DRM i jakość: w pomiarze (jedno konto, jeden tytuł, jeden monitor, bez HDR) Netflix grał 1920×1080 w każdym z trzech trybów. System kluczy zmienił się z PlayReady (HEVC) na Widevine `SW_SECURE_DECODE` (H.264) w trakcie spike'a, także w tym samym trybie `--app`, więc nie da się go przypisać fladze, a przyczyna zmiany nie jest ustalona (szczegóły w planie spike'a 6.1). Smoke (AD-13) loguje system kluczy przy każdym przebiegu.
  - Steruje surowym CDP po WebSocket. Lista metod jest zamknięta, a nowa metoda wymaga poprawki tego AD: `Page.enable`, `Page.navigate`, `Page.addScriptToEvaluateOnNewDocument`, `Runtime.addBinding` ponawiany po każdej nawigacji głównej ramki, `Runtime.evaluate` (warunki niżej), `Input.dispatchKeyEvent`, `Input.insertText`, `Browser.getVersion`, a po reconnecie i przy adopcji także `Page.getFrameTree` i warunkowy `Page.reload` (AD-10).
  - **`Runtime.evaluate` tylko jako transport AD-7 [decyzja 2026-10-31, spike wpis 4 epic-netflix-dpad]:** wyłącznie do komunikatów host → page (AD-7), jedno wyrażenie w jednym pliku hosta (`BrowserHost.Transport.cs`, literał pilnuje test), z parametrami `expression`, `returnByValue: true`, `silent: true`, bez `userGesture` i `includeCommandLineAPI`. Nie służy do odczytu strony ani do sterowania nią z hosta.
  - **`Page.reload` tylko po dowodzie [decyzja 2026-10-30, DW-56; rozszerzenie 2026-10-31]:** najwyżej raz na reconnect i tylko wtedy, gdy `Page.getFrameTree` pokaże inny dokument głównej ramki, a przy adopcji najwyżej raz i tylko wtedy, gdy pytanie stroną przez transport AD-7 zwróci `null` (AD-10). Nigdy bezwarunkowo po reconnecie ani przy adopcji, bo przerwałby zdrową stronę i odtwarzanie. Obie metody działają bez `Runtime.enable`, a `navigator.webdriver` zostaje `false` po reloadzie (sonda, ran on UM760, Edge 156.0.4314.50, flagi AD-1 bez `--kiosk`: `probes/dw56-frame-tree-probe.mjs`).
  - **Dowód `Runtime.evaluate` bez `Runtime.enable` (sonda, ran on UM760, Edge 156.0.4314.50, flagi AD-1 z `--kiosk` i `--mute-audio`, Netflix i strona lokalna):** na `/watch` 30 z 30 prób `handled` przy oknie widocznym (`visible`, mediana RTT 1,35 ms, maksimum 2,45 ms) i zminimalizowanym (`hidden`, `IsIconic`, mediana 1,24 ms, maksimum 2,90 ms), `navigator.webdriver=false`. Po 6 min 15 s grania w ukryciu poszło tylko `pause`, a po kolejnych 6 min 15 s pauzy w ukryciu po 5 pingów na kandydata i jedna `action`: wszystkie `handled`, `navigator.webdriver=false`. Przed tymi komunikatami sonda odczytywała stan strony i mierzyła timery, a przed `pause` także sprawdzała ruch pozycji, więc pierwszy komunikat na nietkniętą stronę po długim ukryciu nie jest zmierzony. W tym czasie wystąpiło zwykłe dławienie timerów ok. 1 s (łańcuch sześciu timerów po 100 ms: 5,96 s i 5,94 s), a intensywne do 1 min nie. Zmierzono tylko Edge; Chrome niezmierzony. `probes/transport-probe.mjs`, `probes/transport-results-netflix.json`, `probes/transport-results-local.json`.
  - **`Input.dispatchKeyEvent` tylko z zamkniętej listy [story 7.13, wpis 13]:** tylko klawisze `Space`, `ArrowLeft` i `ArrowRight` z listy w `BrowserHost.TrustedKeys.cs`, jedynym pliku z tym literałem (pilnuje test). Strona jest cudza i sama może wołać binding, więc klawisz spoza listy nie idzie do przeglądarki. Rozszerzenie listy to poprawka tego AD.
  - Zakazane: `Runtime.enable`, Playwright, `--enable-spatial-navigation`, flagi Playwrighta, `--remote-allow-origins`, nasłuch poza `127.0.0.1`.
  - Plan awaryjny C (rozszerzenie) uruchamiamy, gdy przeglądarka zablokuje `--remote-debugging-port` dla niestandardowych profili albo serwis zacznie reagować na CDP. Przejście zmienia tylko most (AD-6).

### AD-2: Jeden proces aplikacji, .NET 10 + WebView2, dedykowane wątki

- **Binds:** all
- **Prevents:** drugi proces z IPC i osobnym cyklem życia; logika natywna w JS; Home zależny od wątku UI; dwie instancje z dwoma hookami i dwoma klientami CDP
- **Rule:**
  - Logika MediaStation działa w jednym procesie `MediaStation.exe` (C#, .NET 10 LTS). WPF jest wyłącznie pustym hostem okna dla WebView2, a UI powstaje w HTML/TS.
  - Jedyny dodatkowy proces to ten sam exe w trybie `--supervise`: minimalny rodzic, który restartuje dziecko po awarii z backoffem i wykonuje przełączenie wersji z rollbackiem (AD-17). Nie ma żadnej innej logiki.
  - Wątki:
    - **UI**: WebView2 i WPF;
    - **Input**: hook `WH_KEYBOARD_LL` + Raw Input + XInput, z własną pętlą komunikatów, nigdy w wątku UI;
    - **Orchestrator**: jedna kolejka, przetwarzanie sekwencyjne;
    - I/O: async (CDP, procesy, pliki).
  - Named mutex wymusza jedną instancję, także dla `--smoke` (AD-13).
  - Zawieszony UI nie może blokować Home.

### AD-3: Orchestrator jest jedynym właścicielem stanu sesji

- **Binds:** all
- **Prevents:** dwóch właścicieli „aktywnej aplikacji”, wyścigi Home, crash i wybudzenia, decyzje podejmowane w hostach albo w UI
- **Rule:**
  - Tylko Orchestrator mutuje:
    - aktywną aplikację;
    - stan cyklu życia każdej aplikacji (AD-10);
    - audio focus;
    - tryb wejścia (`shell` / `app` / `osk`);
    - kolejkę „Do oceny”.
  - Wszystko inne trafia do Orchestratora jako Event, Action albo Intent przez jego kolejkę, a z niego wychodzi jako Command.
  - Polityki (`RatingPolicy`, `BackPolicy`, wybór przy Home) to czyste funkcje w Core, bez I/O.
  - `MediaStation.Core` nie referuje Win32, WebView2, WPF ani systemu plików. Granicę egzekwują referencje projektów.

### AD-4: Wykonawcy wykonują i raportują fakty

- **Binds:** AppHosts, WindowManager, AudioRouter, InputHub, SystemEvents, Store
- **Prevents:** ukryte decyzje produktowe w warstwie Windows lub CDP; nieskorelowane wyniki
- **Rule:**
  - Każdy Command ma `cmdId`. Wykonawca odpowiada `CommandCompleted{cmdId}` albo `CommandFailed{cmdId, errorCode}` (`ErrorCode` to enum w Core) i raportuje fakty jako Events (`ProcessExited`, `CdpLost`, `ForegroundChanged`…).
  - Wykonawca nie zmienia aktywnej aplikacji, nie wycisza z własnej inicjatywy, nie wywołuje innych wykonawców i nie przepuszcza wyjątków przez granicę portu. Utrzymywanie reguły audio zadanej Commandem (poprawka zmian z miksera, AD-5) nie jest własną inicjatywą.
  - Tylko BrowserHost rozmawia z CDP: jeden klient CDP na przeglądarkę.

### AD-5: Kolejność przy przełączaniu aplikacji

- **Binds:** Orchestrator, AppHosts, WindowManager, AudioRouter
- **Prevents:** dźwięk z tła, okno ukryte zamiast zminimalizowanego, utrata licencji przy wznowieniu; dwie sekwencje przełączania (Home/kafelek i Alt+Tab) o różnych skutkach; stan audio rozjechany z mikserem Windows (cisza mimo odciszenia, tło grające ze streamem)
- **Rule:**
  - Opuszczanie aplikacji: `pause` (web, przez stronę) → `mute` drzewa procesów → `minimize`. **Nigdy `SW_HIDE`** dla przeglądarki [ADOPTED]. `minimize` nie aktywuje innego okna (`SW_SHOWMINNOACTIVE`), więc nie kradnie okna wybranego przez użytkownika i nie wywołuje fałszywego `ForegroundChanged`. `mute` i `minimize` nie czekają na stronę dłużej niż termin potwierdzenia `pause` z AD-14 [decyzja 2026-10-31, spike wpis 4 epic-netflix-dpad]. **Shell i routing nie czekają [story 7.17, wpis 17]:** przy opuszczeniu `web` od razu idą `pause`, termin, `ShowShell` (poza przełączeniem z zewnątrz) i routing, a stan aplikacji zmienia się od razu, więc strona nigdy nie opóźnia ekranu głównego. `mute` i `minimize` powstają przy decyzji i wychodzą po wyniku albo terminie. Nowa decyzja w czekaniu (Home, `LaunchApp`, `CloseApp`, `RestartApp`, wybudzenie, `CdpLost`, `PageVersionRejected`) najpierw je wypuszcza, a dopiero potem wydaje swoje komendy, więc powrót tej samej aplikacji kończy się oknem na wierzchu i dźwiękiem. `ProcessExited` je kasuje. Moonlight i native zachowują kolejność `mute`, `minimize`, `ShowShell`, routing, bez `pause` i terminu. `pause` nie idzie w `Starting`, przy kompensacji spóźnionego okna i przy `EnterFailed`.
  - **Zamykanie aplikacji:** `unmute` drzewa → `prepareClose` / zamknięcie (AD-10). Windows zapamiętuje wyciszenie sesji aplikacji i nowa instancja je dziedziczy, także poza MediaStation, więc wyciszenie musi zniknąć, zanim zniknie proces. Zamknięcie MediaStation odcisza każde drzewo z regułą.
  - Aktywacja: `restore` → foreground z odblokowaniem (Alt lub `AttachThreadInput`) [ADOPTED] → `unmute`.
  - **Przełączenie z zewnątrz [decyzja 2026-10-27, odbiór epiki 5 na UM760, U2/DW-44]:** ustalona zmiana foreground (AD-15) uruchamia tę samą sekwencję bez kroków okiennych, które użytkownik już wykonał. Właściciel `shell`: opuszczenie aplikacji `Foreground` (`pause` → `mute` → `minimize`, bez `ShowShell`), tryb `shell`. Właściciel `app` X w `Background`: opuszczenie poprzedniej aplikacji `Foreground` (jeśli jest), potem aktywacja X bez `restore` i bez foreground (`unmute`, tryb `app`). W trybie `osk` przełączenie z zewnątrz zaczyna się od `HideOsk` (i `osk{active:false}` dla strony, AD-7, AD-9), tak jak Home, więc tekst nie trafi do nowego okna na wierzchu. Wznowienie odtwarzania nadal robi użytkownik.
  - Wznowienie odtwarzania nie jest automatyczne: robi je użytkownik przez OK. Ścieżka: `action{ok}` (AD-8), który driver na zapauzowanym `/watch` zamienia na `video.play()`. Przy `page-error` driver przeładowuje `/watch/<id>` przez stronę, a pauzę przywraca PageRuntime, więc ta reguła obowiązuje bez wyjątku: odcinek stoi do OK na pozycji pamiętanej przez Netflixa (`reloadPaused`, AD-6) [story 7.18]. Wideo może ruszyć na chwilę, zanim trzymanie je zatrzyma (pomiar: 2 z 86 próbek w `Background`), a słuch należy do odbioru epiki. Jedyny wyjątek to cichy reload z DW-56 (AD-10); jego skutek w `Background` jest zmierzony, ale ocena należy do odbioru epic-netflix-dpad.
  - Audio: słychać tylko aktywną aplikację. AudioRouter wycisza całe drzewo procesów od `rootPid` (AD-15), z `IChannelAudioVolume` jako fallbackiem, i ponawia regułę, gdy w drzewie powstanie nowa sesja audio.
  - **Reguła audio to stan docelowy i wygrywa z mikserem Windows [decyzja 2026-10-27, odbiór epiki 5 na UM760, U3/DW-45]:**
    - flaga wyciszenia każdej sesji w drzewie z regułą jest równa regule, w obie strony. `UnmuteProcessTree` odcisza każdą sesję drzewa, także wyciszoną poza AudioRouterem (mikser, poprzednia instancja; zastępuje „odciszam tylko to, co sam wyciszyłem” z DW-37);
    - każdy skan odczytuje rzeczywisty stan sesji drzew z regułą i poprawia różnicę. Skan idzie przy każdej komendzie, przy powiadomieniu o nowej sesji i urządzeniu oraz okresowo co ~1 s, dopóki istnieje jakakolwiek reguła. Okres jest gwarancją (zmiana w mikserze cofnięta w ok. 1 s), a powiadomienia o zmianie głośności sesji mogą go tylko skracać;
    - własne zmiany AudioRouter ustawia z własnym GUID-em kontekstu zdarzenia, a powiadomienia z tym GUID-em nie wywołują skanu, więc nie ma pętli;
    - poprawka sesji zmienionej z zewnątrz daje wpis `audioSessionOverridden{ rootPid, pid, muted }` (raz na sesję i wartość reguły, bez zalewu logu, gdy aplikacja sama przestawia swoją sesję), a nie Event Core: to utrzymanie reguły zadanej Commandem, nie decyzja wykonawcy (AD-4). Skan działa na wątku AudioRoutera (AD-2, AD-14);
    - **fallback `IChannelAudioVolume`** (sesja bez `ISimpleAudioVolume`): „wyciszona” znaczy wszystkie kanały = 0. AudioRouter pamięta poziomy sprzed wyciszenia tylko w pamięci, a przy odciszeniu bez zapamiętanych poziomów (np. po awarii poprzedniej instancji) ustawia kanały na 1.0. Zmianę takiej sesji z zewnątrz zgłasza `OnChannelVolumeChanged`, nie `OnSimpleVolumeChanged`;
    - **koniec reguły odcisza:** gdy reguła drzewa znika (`ForgetProcessTree`, śmierć korzenia, zamknięcie MediaStation), AudioRouter raz odcisza każdą sesję ostatnio przypisaną do tego drzewa, więc przeżywający potomek nie zostaje wyciszony na zawsze. Po awarii MediaStation wyciszenie odziedziczone przez nową instancję aplikacji poprawia reguła następnej instancji (adopcja, aktywacja); poza MediaStation to zaakceptowane ryzyko (Deferred);
    - callbacki powiadomień Core Audio tylko zlecają skan wątkowi AudioRoutera i niczego nie blokują;
    - poziom głośności sesji, głośność systemu (endpoint) i sesje spoza drzew z regułą (dźwięki systemu, obce aplikacje) należą do użytkownika i AudioRouter ich nie dotyka. Wyciszenie aktywnej aplikacji w mikserze wraca w ok. 1 s; do ściszenia służy głośność systemu.
  - Moonlight startuje z `--display-mode borderless --mute-on-focus-loss` [ADOPTED], a AudioRouter i tak obejmuje go regułą.

### AD-6: Page bundle = PageRuntime + ServiceDriver, niezależny od transportu [ADOPTED hedge]

- **Binds:** web/page, BrowserHost, kolejne serwisy
- **Prevents:** logika serwisu w C#, kod zależny od CDP w driverze, dwa silniki fokusu
- **Rule:**
  - Do strony trafia jeden plik IIFE (vanilla TS, bez frameworka): wspólny **PageRuntime** (silnik fokusu, własne podświetlenie, `bridge.send/receive`, buforowanie komunikatów do czasu pojawienia się bindingu, nasłuch `<video>` i `focusin`) + jeden **ServiceDriver** (selektory, rozpoznawanie ekranów, reguła Back, metadane playera, ekran profili i limitu, bezpieczna strona przed zamknięciem).
  - Driver komunikuje się wyłącznie przez API PageRuntime, nigdy przez CDP ani `window.__*` hosta. PageRuntime wybiera go po `config.service` z rejestru w `main.ts` i woła `onAction(key, api)` i `onBack(api)` z jednym `DriverApi { document, focus, history, navigate(path), reloadPaused(path), trustedKey(key) }`, gdzie `focus` to silnik fokusu z `current()`, `set(el | null)`, `move(rows, key)` i `isInView(el)`, `history` to `length` i `back()` okna, `navigate` to `location.assign` okna, `reloadPaused` to nowy dokument pod ścieżką, który stoi do OK (reguła `page-error` niżej), a `trustedKey` to prośba do hosta o zaufany klawisz (AD-7), bez bindingu i CDP po stronie drivera. Ekran rozpoznaje `recognizeScreen({ document, location })`, które zwraca `{ name, root }` albo `null`, gdy strona się ładuje albo ekranu nie zna. Po wysłaniu `screen`, czyli przy zmianie pary `name` + `root` i przy powrocie z bfcache, także z tą samą parą, runtime woła `onScreen(screen, api)`, a wyjątek nie zatrzymuje obserwatora. Driver, który ma opcjonalne `onTick(api)`, dostaje je co 250 ms, a opcjonalne `playbackInfo({ document, location })` podaje metadane faktu `playback` (reguła niżej). Opcjonalne `holdsPause({ document, location })` mówi, czy to adres odtwarzania, na którym wideo rusza samo, więc po `pause` runtime je zatrzymuje (AD-7); w Netfliksie to `/watch`. Opcjonalne `closePath({ document, location })` mówi, dokąd przejść przed zamknięciem aplikacji, albo daje `null`, gdy ten adres już jest bezpieczny (AD-7); w Netfliksie adres `/browse`, `/latest` i `/games` daje `null`, a reszta `/browse`. Ścieżka należy do drivera, a znacznik i odpowiedź do PageRuntime [story 7.19]. `passesRawKeys({ document, location })` mówi, czy bieżący ekran sam obsługuje surowe klawisze. Opcjonalne `onOskClosed(api)` po `osk{active:false}` zdejmuje fokus DOM z pola i stawia ring tam, gdzie usługa ma wyniki, a bez tej metody fokus pola zostaje [story 7.20]. DOM jest czytany z przekazanego okna i dopiero przy akcji albo sprawdzeniu ekranu, bo skrypt startowy biegnie przed `documentElement`.
  - **Silnik zna rzędy i elementy, driver zna selektory.** Driver buduje rzędy przy każdej akcji: `FocusRow { key, items, page?(delta) }`, gdzie `key` to tożsamość rzędu między akcjami, `items` są w kolejności dokumentu, także poza ekranem, a `page` to klik przewijania. Silnik trzyma z DOM tylko element z ringiem, ostatnie `x` każdego rzędu i okna przewijania. Widoczny element ma szerokość > 0 i mieści się w poziomie w oknie; pionu silnik nie sprawdza, bo przewija wiersz do środka. Reguły `move`:
    - lewo, prawo: następny element w rzędzie. Poza ekranem: jeden `page(delta)` i ring od razu na nim, a przez `PAGE_MS` = 1000 ms (pomiar: animacja stabilna od ~810 ms) rząd liczy się jako okno docelowe, czyli karty, które będą na ekranie, bez drugiego kliku. Karta okna jest w ruchu, więc jej `x` to miejsce, na którym stanie, zapisane przed kliknięciem. Bez przycisku albo bez następnego: stoi;
    - góra, dół: najbliższy rząd w tym kierunku z widocznym elementem, element o najbliższym środku `x`, a bez takiego rzędu stoi;
    - ring spoza listy albo poza ekranem tylko stawia ring, bez przesunięcia. Bez ringu na liście liczy się najnowsze `x` wśród podanych rzędów, więc modal nie gubi pozycji na stronie: najbliżej tego `x` w tym rzędzie, także gdy element wypadł z DOM. Element jest, ale poza ekranem: pierwszy widoczny w jego rzędzie. Inaczej pierwszy widoczny w pierwszym rzędzie, który go ma, a bez niego ring znika;
    - `action` nie ma fazy, więc powtórzenie trzymanego klawisza to zwykłe naciśnięcie: bez bufora, kolejki i osobnej gałęzi.
    - **`suspend` [story 7.20].** Runtime, a nie driver, zawiesza silnik przy otwartej OSK: `suspend(true)` zdejmuje ring i przywraca styl sprzed niego, `set` i `move` nic wtedy nie robią, także z kotwicami, a `current()` daje `null`. Jedno miejsce obejmuje `onScreen`, `onTick` i każdy przyszły driver. `DriverApi.focus` zostaje bez tej metody, a wznowienie nie stawia ringu samo.
  - **Modal.** Przy otwartym modalu rzędy to wyłącznie rzędy modalu, z przyciskami akcji na pierwszym miejscu, więc nic spoza niego nie dostaje fokusu. Otwarcie modalu stawia ring na pierwszej akcji przez `onScreen`, bez klawisza, a zamknięcie wraca na kartę klikniętą przez OK, gdy jest na ekranie. Otwarte menu sezonów (`dropdown-toggle` z `aria-expanded="true"`) zawęża rzędy do toggle i pozycji `dropdown-menu-item` pod nim, po jednym w rzędzie. OK na pozycji klika ją i stawia ring na toggle, bo klik zamyka menu, a OK na toggle zamyka menu bez wyboru, więc pilot ma wyjście bez zmiany sezonu. W Netfliksie karuzela to `transform` na przodku karty, więc przewija ją tylko klik przycisku, także przy `opacity: 0`, a `scrollIntoView` jej nie rusza. Rząd się zapętla, więc koniec rzędu istnieje tylko bez przycisku.
  - **Nagłówek i wyszukiwarka.** Bez modalu rzędy strony to, od góry: nagłówek (`a[data-uia^="nav-"]`, ikona i pole wyszukiwania, bez `visibility: hidden`, bo ukryty element zachowuje rozmiar), propozycje `/search`, rzędy karuzeli i wiersze `gallery`; propozycje i `gallery` są podzielone na wiersze po `top` z tolerancją 8 px. Logo, dzwonek, profil dzieci, menu profilu i `submit` nie są celem: otwierają popupy bez celów albo dublują inne. Bez ringu na liście driver podaje rzędy w kolejności: karuzele, wyniki, propozycje, nagłówek, więc na dokumencie bez kotwicy pierwszy klawisz trafia w pierwszą kartę, a strona członka bez kart (`/latest`) i tak da się obsłużyć. Gdy kotwica już jest, silnik bierze najnowszą wśród tych rzędów, także w nagłówku.
  - **Fokus DOM pola.** Ring nad polem nie daje mu fokusu. Jedyne `focus()` w produkcie to OK na polu z ringiem, gdy pole go nie ma. OK na ikonie to `click()`, po którym Netflix sam odsłania pole i daje mu fokus, a ring od razu staje na polu. Po ruchu ringu ze strzałki albo z OK w roli wejścia (OK bez ringu) pole z fokusem DOM i bez ringu dostaje `blur()`; ring stojący na polu niczego nie zmienia, a OK, które klika, i `onScreen` tego `blur()` nie robią, z jednym wyjątkiem: ring postawiony na jedynym celu bramki, `limit` albo `error`, także przez `onScreen`, zdejmuje fokus z pola. OK na linku klika i zostawia ring, a na karcie wyników działa jak na karcie strony.
  - **Autofokus Netflixa.** Świeży dokument `/search?q=` Netflix sam fokusuje w polu (pomiar: `focusin` około 1 s od startu dokumentu). Pierwszy `screen` dokumentu równy `search` zdejmuje ten fokus przez `blur()` i nie stawia ringu do klawisza. Zmiana z `browse` na `search` w trakcie wpisywania nie jest pierwszym ekranem, więc pole zostaje. Kolejność nie jest wymuszona, więc `textFocus` znosi obie [story 7.20]: `focusin` przed pierwszym `screen` to chwilowy fokus zdjęty przez ten `blur`, bo fakt czeka do końca pierwszego `onScreen` i nic nie idzie, a `focusin` po pierwszym `screen` to prawdziwe `true`, które zostawia polu fokus do pierwszej strzałki. W epic-osk to automatyczna klawiatura na świeżym `/search?q=` bez OK: decyzja tamtej epiki i wiersz do jej handoffu.
  - PageRuntime ignoruje surowe zdarzenia D-pada z klawiatury. Nawigację steruje wyłącznie przez `action` (AD-7, AD-8). Usługa z driverem połyka w fazie capture na `window` (`keydown`, `keypress`, `keyup`; `preventDefault` i `stopImmediatePropagation`) strzałki, Enter, Escape, Tab, Spację, Backspace, PageUp, PageDown, Home i End, bo pomiar pokazał, że inaczej przewijają stronę, przenoszą jej fokus, otwierają link i zamykają modal. Listener jest pierwszy, bo skrypt startowy biegnie przed stroną. Przechodzą: klawisz z Ctrl, Alt albo Meta, inny klawisz, klawisz nad `input`, `textarea`, `select` albo `contenteditable` oraz ekran, na którym `passesRawKeys` daje `true` (w Netfliksie `/watch`). Usługa bez drivera niczego nie połyka.
  - Kursor (AD-8, `pointer` różny od `allowed`, także bez drivera): PageRuntime chowa go od startu i po 3000 ms bezruchu konstruowanym arkuszem `* { cursor: none !important; }` w `adoptedStyleSheets`, bez nowego węzła DOM. `pointer` dochodzi w configu skryptu. Pokazują go `mousemove` z inną pozycją na ekranie, `mousedown` i `wheel`; `mousemove` bez ruchu, który Chromium wysyła po zmianie układu, nic nie robi. Mysz nie jest połykana: te zdarzenia tylko się obserwuje. Brak API zostawia kursor widoczny, a runtime działa dalej.
  - **Zamknięcie OSK w Netfliksie [story 7.20].** `onOskClosed`: główna akcja `limit` i `error` albo kafelki bramki przez te same jedyne cele, a inaczej `blur()` pola i zapomnienie klikniętej karty. Przy modalu rzędy modalu, bez modalu pierwsza karta `gallery` na ekranie przez `set`, a nie `move`, bo najnowsza kotwica rzędu po ponownym wyszukiwaniu trafiłaby w stare `x`; bez kart zwykłe rzędy, czyli z kotwicą z powrotem na pole. `blur()`, bo OK na polu z fokusem nic nie robi, więc OSK nie otworzyłaby się ponownie. Pole tekstowe, styl i zawieszenie ringu należą do PageRuntime, a selektory i wyniki do drivera. `onScreen` na `limit` albo `error` zdejmuje fokus z pola także przy otwartej OSK, bo reguła „Fokus DOM pola” nie zna OSK, a pole tego ekranu i tak jest za błędem.
  - Własne podświetlenie rysuje według tokenu `focus-ring-injected` z DESIGN.md: biały obrys z ciemną obwódką i promieniem elementu docelowego (`getComputedStyle`, fallback z tokenu), bez skali i bez zmiany layoutu strony. Rysuje je silnik fokusu PageRuntime jako inline `box-shadow` z `important`, bez nowego węzła DOM i bez `el.focus()`, a zejście z elementu przywraca poprzedni styl inline. Źródłem wartości jest DESIGN.md; stałe w `web/page/runtime/focus.ts` pilnuje test zgodności.
  - Ekran `profiles`: driver fokusuje ostatnio używany profil (fallback: pierwszy) i nigdy go nie wybiera. Wybór należy do użytkownika. Sposób zapamiętania ostatniego profilu to wewnętrzna sprawa drivera. W Netfliksie DOM nie oznacza ostatniego profilu, więc driver zapisuje `data-uia` klikniętego kafelka w `localStorage` strony: listener `click` w fazie capture na `document` obejmuje OK i fizyczną mysz jedną ścieżką, a brak `localStorage` daje pierwszy kafelek. Ta wartość zawiera identyfikator profilu, więc zostaje na stronie i nie trafia do logów, dowodów ani fixture'ów. Ring staje przy `onScreen` bez klawisza. Jedyne cele to kafelki, w jednym rzędzie: `profile-selector+add` i `profile-gate-screen+manage` nimi nie są. Jedyny `click()` kafelka to OK na kafelku z ringiem; klawisz, także OK, bez ringu na kafelku tylko stawia ring, a ring użytkownika na kafelku zostaje przy powrocie z bfcache. Wejście na bramkę kasuje pamięć klikniętej karty, bo po wyborze profilu to inna strona.
  - Ekrany `limit` i `error`: MediaStation nie dodaje własnego UI. Driver stawia fokus na głównej akcji ekranu (np. „Spróbuj ponownie”), przy `onScreen`, bez klawisza i bez kliku, a główna akcja jest wtedy jedynym celem, więc strzałki stoją, a OK klika ją tylko z ringiem na niej. W Netfliksie to pierwszy `.error-page--content--buttons button`, gdy jest na ekranie; poza ekranem ekran nie ma głównej akcji, bo drugi przycisk prowadzi na zewnętrzny adres. Pierwszy widoczny przycisk elementu błędu liczy się tylko, gdy `--buttons` nie ma przycisku. Ta gałąź ma pierwszeństwo przed otwartym modalem. Wyjście z `profiles`, `limit` albo `error` na ekran bez takich celów zdejmuje ring, więc OK nie kliknie przycisku odtwarzacza ani treści. Nierozpoznana strona po terminie to `error` (AD-7), więc driver pamięta ostatni `screen`: na logowaniu główną akcją jest `continue-button`, a poza nim pierwszy widoczny przycisk strony. Na stronie członka (`nav-home`) nie ma głównej akcji, bo w treści jest `play-video-button`, więc zostają zwykłe rzędy. Nie są celem: druga akcja ekranu (pomoc Netflixa na zewnętrznym adresie), linki, w tym logo, które jest pierwszym `a` w dokumencie. `error` bez przycisku nie ma ringu do klawisza, a klawisz daje zwykłe rzędy.
  - **Reguła `page-error` [story 7.18].** Decyzja i selektory należą do drivera, a znacznik i trzymanie do PageRuntime. Netflix woła `reloadPaused(document.location.pathname)` w `onScreen`, gdy `screen` to `error`, `recognizeScreen` też daje `error`, czyli jest element błędu, a adres to `/watch/<id>`. Nie woła go na `limit`, na `error` poza takim adresem ani na `error` z terminu. Ring na głównej akcji i tak staje, bo reload może odmówić. `reloadPaused` zapisuje w `sessionStorage` znacznik `{ path, at, pending }` i robi `location.replace`, a nie `location.assign`, bo bez dodatkowego wpisu historii Back z przeładowanego `watch` nie wraca na adres błędu z parametrami, którego dokument nie ma znacznika i mógłby ruszyć bez OK; przejście nie jest nowym komunikatem ani metodą CDP, a host i Orchestrator nie znają przyczyny, więc bez UI i bez zmiany stanu kafelka. Odmawia, zwracając `false` bez przejścia, gdy ten sam `path` przeładował się mniej niż 10 min temu albo zapis się nie udał, bo bez znacznika odcinek ruszyłby sam. Znacznik ma jedno miejsce, więc blokada obejmuje ten sam adres dwa razy z rzędu: A, B, A w ciągu 10 min znów przeładowuje A. Najwyżej 6 reloadów na godzinę na adres obowiązuje tylko w tym przypadku, bez innego adresu pomiędzy. Nowy proces przeglądarki zaczyna bez znacznika, a zły znacznik to jego brak. `currentTime` nie jest zapisywane, a `video.play()` po reloadzie nie pada: pozycję pamięta Netflix, a wznawia OK.
  - **Reguła Back [story 7.12, wpis 12].** `onBack` zwraca `true`, gdy ekran obsłużył Back, a `false` tylko na ekranie `root`, co wynika z `SCREENS[name].root`. Ekran to `recognizeScreen`, potem ostatni `screen`, a bez obu `error`, więc nierozpoznany dokument wychodzi na Home. Wyjątek: adres `/watch` przed pojawieniem się widoku odtwarzacza liczy się jak `watch`, chyba że ostatni `screen` to `error` albo `limit`, bo inaczej tytuł ładowałby się dalej za shellem. W Netfliksie: `watch` to `history.back()`, a przy `history.length <= 1` `navigate('/browse')`; `modal` i `title` zdejmują ring i klikają `previewModal-closebtn`, a bez niego `navigate('/browse')`; modal znika z DOM ok. 1 s po kliku, więc OK w tym czasie nie kliknie `play-button`, a `onScreen` `browse` wraca na kartę (przejście `title` → `modal` stawia ring z powrotem, ale `/title` otwiera tylko adres); `search` zdejmuje fokus z pola i ring, zapomina kartę i klika `nav-home`, a bez niego `navigate('/browse')`. Bez `Escape` i `trustedKey`.
  - **Reguła `watch` [story 7.13, wpis 13].** Mapowanie klawiszy żyje w driverze: `ok` to `Space`, `left` to `ArrowLeft`, `right` to `ArrowRight`, a `up` i `down` nic nie robią. Ekran to ten sam wynik co w regule Back, więc adres `/watch` przed widokiem odtwarzacza też liczy się jak `watch`, ale bez `WATCH_VIEW` żaden klawisz nic nie robi, bo trafiłby w ładującą się stronę. Widoczny przycisk pominięcia albo następnego odcinka idzie według reguły przycisków [story 7.14] poniżej, a reszta tej reguły dotyczy `watch` bez takiego przycisku. Gałąź stoi po celach `profiles`, `limit` i `error`, więc te ekrany działają na `/watch` jak dotąd. Ring zostaje nietknięty, bo odtwarzacz nie ma fokusu wstrzykniętego. Tutaj OK na grającym wideo to `Space`, bez klików w kontrolki odtwarzacza i bez `video.currentTime`: to klawisze przepuszczone do odtwarzacza, którego `passesRawKeys` nie połyka. OK na zatrzymanym wideo (`video.paused`, nie `ended`) to `video.play()` z AD-5, bez `trustedKey`, a odrzucone `play()` nie wychodzi na stronę i daje `Space`, bo kolejne OK trafiłoby w tę samą gałąź [story 7.17]; `ended` i brak `<video>` zostają przy `Space`. Gdyby `Space` przestał pauzować, to brak w intencji, a nie cichy fallback.
  - **Reguła przycisków na `watch` [story 7.14, wpis 14].** `ServiceDriver` ma opcjonalne `onTick(api)`: `watchScreens` woła je co 250 ms (`TICK_MS`), tylko gdy driver je ma, a wyjątek połyka. Powód z pomiaru: przycisk trafia do DOM z `visibility: hidden`, a pokazuje go zmiana klasy kontenera, bez mutacji `childList`, a obserwator z `attributes` budziłyby na `/watch` pasek postępu i napisy. Netflix: cel to widoczny `[data-uia^="player-skip-"]` albo `[data-uia^="next-episode-seamless-button"]` wewnątrz `WATCH_VIEW`, gdzie widoczny znaczy `isInView` i obliczone `visibility` różne od `hidden`. Celem nie są `control-next` ani `control-episodes`, bo widać je przez cały odcinek, ani `watch-credits-seamless-button`. Ring staje na przycisku bez klawisza i bez kliku, a poza `watch` tik kończy się na porównaniu ostatniego `screen`. Stan czytany jest też przy każdej akcji: OK przy widocznym przycisku to `prompt.click()` zamiast `Space`, a przy ukrytym `Space`. Lewo i prawo dalej przewijają, a góra i dół nic nie robią. Pierwszeństwo `limit` i `error` bez zmian. Ring schodzi tylko z przycisku, który postawił driver, a wyjście z `watch` też go zdejmuje; ring z innego źródła stoi jak dotąd, dopóki nie pojawi się przycisk. Na czas `focus.set` `scrollIntoView` przycisku nic nie robi, bo przewijanie do środka przesuwało cały odtwarzacz o 45 px (pomiar 2026-11-01, Edge 156, UM760, dowody 20261101-011545), a przycisk i tak jest na ekranie. Pomiar: odliczanie uruchamia następny odcinek po 5-10 s, a `.click()` na napisach usuwa oba przyciski i następny odcinek nie startuje. Zmierzone na żywo: przycisk następnego odcinka, z kliknięciem zatrzymanym przez sondę. Czołówka i sam start następnego odcinka należą do odbioru epiki.
  - **Metadane `playback` [story 7.15, wpis 15].** Metadane podaje driver, a `state`, `position` i `duration` czyta PageRuntime z `<video>` (`web/page/runtime/playback.ts`), więc runtime nie zna Netflixa. `playbackInfo` zwraca `{ title, kind, videoId, seriesId, season, episode, lastInSeason, failed }` albo `null`, gdy nic nie gra albo metadanych nie ma, a `failed` to ekran błędu usługi, którego nie widać w `<video>`. Metoda jest opcjonalna jak `onTick`: driver bez niej nie ma obserwatora ani timera, a wyjątek liczy się jak `null`. Netflix czyta nieudokumentowany model `window.netflix.appContext.state.playerApp.getState().videoPlayer.videoMetadata[<id z adresu>]._metadataObject.video`, w głównym świecie, w `try/catch`, tylko na adresie `/watch/<id>`, więc podgląd na `/browse` i w modalu nie daje faktu. `type: movie` to `film`, `type: show` to `episode`, a inny `type`, np. zwiastun, to `null`, bo `film` zgadnięty przy serialu dałby fałszywy klucz w `RatingPolicy`. Przy odcinku `title` to tytuł serialu (AD-12), `seriesId` to `video.id`, `videoId` to `currentEpisode`, a bez niego id z adresu, `season` i `episode` to `seq` sezonu i odcinka z `seasons`, a `lastInSeason` to największe `seq` w tym sezonie. Odcinek bez wpisu albo bez poprawnego `seq` daje te trzy pola `null`. Bez fallbacku z DOM: `[data-uia="video-title"]` jest tylko przy widocznych kontrolkach, a po 4 s gry i na pauzie bez ruchu myszy go nie ma (pomiar 2026-11-01, Edge 156, UM760). Znane ograniczenia: sezon w trakcie emisji daje `lastInSeason: true` przy ostatnim dostępnym odcinku, bo model nie mówi o niewyemitowanych, a zmiana tego API odcina wszystkie fakty po cichu, bo bez `kind` nic nie idzie; zobaczy to `tools/check-netflix-playback.ps1`.
  - Nowy serwis = katalog `web/page/drivers/<service>/` z `manifest.json` (`service`, dopasowanie URL-i, start URL, wersja drivera). Start URL istnieje tylko tutaj. Kod hosta się nie zmienia, ale driver trzeba dopisać do rejestru w `main.ts`, bo bez wpisu akcja kończy się `handled` i nic nie robi.

### AD-7: Protokół strony v1

- **Binds:** PageRuntime, BrowserHost, Orchestrator, RatingPolicy
- **Prevents:** niezgodne kształty i jednostki komunikatów; spóźniona odpowiedź mieszająca się z nową; zawieszona strona blokująca wyjście
- **Rule:**
  - Koperta: `{ v: 1, type, id?, payload }`. Host odrzuca inny major `v`: loguje i oznacza kafelek stanem błędu.
  - Każdy komunikat host → page ma `id`, a odpowiedź go powtarza. Odpowiedź z nieaktualnym `id` jest ignorowana.
  - Pola opcjonalne są zawsze obecne: brak wartości to `null`, a nie pominięte pole.
  - **Transport host → page [decyzja 2026-10-31, spike wpis 4 epic-netflix-dpad]:** zdarzenie w głównym świecie, dostarczane przez `Runtime.evaluate` (AD-1), bez `Runtime.enable` i bez nowego globala.
    - **Punkt wejścia:** PageRuntime rejestruje w domknięciu bundla listener zdarzenia o nazwie `config.deliverEvent`. Wartość to `__msDeliver`, a dochodzi w configu skryptu (`BrowserLaunch.BuildInitScript`), więc nie ma jej w bundlu. Zdarzenie z obiektem `detail` dostaje `detail.result = deliver(detail.json)`, a zdarzenie bez niego nic nie robi. Skrypt startowy biegnie przed skryptami strony, więc strona nie podsłucha tej nazwy przez łatkę `addEventListener`. Granice tej ochrony: łatka `dispatchEvent` albo `CustomEvent` widzi nazwę i kopertę i może dać fałszywy `null`, ich natywność sprawdzono raz, na `/watch`, a strona znająca nazwę może sfałszować komunikat, co nie daje jej nic ponad to, co już ma przez `__msBridge`.
    - **Wyrażenie hosta:** `(()=>{const d={json:<json>,result:null};window.dispatchEvent(new CustomEvent('__msDeliver',{detail:d}));return d.result;})()`. `<json>` to literał stringu JS z tekstem koperty, czyli `JSON.stringify(JSON.stringify(koperta))`, jak w sondzie; obiekt dałby `invalid` w `parseInbound`.
    - **`id` unikatowe także między uruchomieniami MediaStation** (np. losowy prefiks procesu): dokument przeżywa restart, a `deliver` pamięta ostatnie 64 `id`, więc licznik od nowa dałby `duplicate` i brak pauzy.
    - **Koperta `type: probe`:** pytanie o obecność PageRuntime przy adopcji (AD-10), bez handlera i bez odpowiedzi. Wynik `unhandled` znaczy, że PageRuntime jest. Sonda sprawdzała obecność kopertą `ping` z handlerem (`handled`).
    - **Handler `action` [story 7.6, wpis 6; story 7.7, wpis 7]:** przekazuje klawisz ServiceDriverowi usługi. Tylko usługa bez drivera loguje na stronie, przez `console.info('[MediaStation] action <key>')` czytane w chwili wywołania, więc Netflix nie zostawia tego wiersza. Zły `payload` i wyjątek drivera rzucają, więc wynik to `error`, a następna akcja działa. Nie ma komunikatu page → host dla logu, więc dowodem po stronie hosta jest wynik `handled`, czyli wpis `pageActionDelivered`; każdy inny wynik, `null`, błąd CDP i brak kanału dają `pageActionDropped {reason}`, bez bufora i bez ponawiania. Wartość spoza znanego zbioru to `unexpected`, więc treść strony nie trafia do logu. Pomiar na `/browse` (`tools/check-netflix-dpad.ps1`, UM760, Edge, trzymana strzałka 1030 ms, 7 dostarczeń): RTT `Runtime.evaluate` z czterech przebiegów po 9-10 próbek: p50 1,7-2,4 ms, max 2,75-150 ms, ostatni `pageActionDelivered` 12-32 ms przed puszczeniem klawisza, więc dostarczenia nie zalegają po puszczeniu, ale tak mało próbek nie wyklucza dłuższych zastojów; `/watch` mierzy wpis 13. Żywa kontrola `tools/check-browserhost-action.ps1` przeszła na `example.com` w Edge 156.0.4314.50 i Chrome 156.0.8078.74, przy oknie widocznym i zminimalizowanym; Netflix na Chrome pozostaje niezmierzony.
    - **Wartość `evaluate` to tylko wynik dostarczenia** (`handled`, `unhandled`, `duplicate`, `invalid`, `version`, `error`). `null` znaczy brak PageRuntime w dokumencie i trafia do logu. Odpowiedzi biznesowe idą bindingiem `__msBridge`, jak każdy komunikat page → host.
    - **Host nie czeka na `evaluate`:** przy zajętym wątku strony odpowiedź przychodzi dopiero po jego zwolnieniu (tylko lokalnie, na `/plain`: pętla 2 s na stronie, RTT 2001 ms; na Netfliksie niezmierzone), więc terminy żyją w Orchestratorze (AD-14), a wynik wraca asynchronicznie.
    - **Kiedy działa:** przy oknie widocznym i zminimalizowanym, po reconnekcie do tego samego dokumentu (`handled` i odpowiedź przez nowy binding, bez drugiego `hello`; reconnect zmierzony tylko przy oknie zminimalizowanym i zapauzowanym wideo). W trakcie nawigacji nie dał `null` w 30 próbach na 10 nawigacjach Netflixa, zawsze `handled` (po 3 próby na nawigację, lokalnie po 2, a sonda nie zapisuje, który dokument odpowiedział; tylko `/browse`, tylko okno widoczne; `/watch` i `Background` niezmierzone). Pętla tych prób nie ma przerw, a RTT na bezczynnej stronie to ok. 1 ms, więc tak mało prób wskazuje, że `evaluate` czeka przez większość nawigacji. Sonda nie zapisała tych czasów, a `pause` wysłany w nawigacji może skończyć się terminem z AD-14. `dispatchEvent` i `CustomEvent` były natywne na `/watch` Netflixa.
    - **Odrzucone:** właściwość `window.__msBridge.deliver` (działa, ale ginie przy ponownym `Runtime.addBinding` po reconnekcie: 5 z 5 prób kończy się wyjątkiem) i izolowany świat z `worldName` (działa z `contextId` zapamiętanym z poprzedniej sesji, lecz bez `Runtime.enable` nowa sesja go nie pozna, więc po adopcji nie ma dokąd wysłać, a przeniesienie PageRuntime dodaje stan `contextId`).
    - Dowód: `probes/transport-probe.mjs`, `probes/transport-results-netflix.json`, `probes/transport-results-local.json` (ran on UM760, Edge 156.0.4314.50). Lokalnie różnica `Object.getOwnPropertyNames(window)` dokumentu ze skryptem i bez niego to tylko `__msBridge`, a na Netfliksie różnica samego skryptu jest pusta. Przy ponad 6 min w ukryciu wystąpiło zwykłe dławienie timerów ok. 1 s, a intensywne do 1 min nie. Zmierzono tylko Edge; Chrome niezmierzony.
  - **Trzymanie pauzy [story 7.17, DW-74]:** `pause` odpowiada od razu, a w usłudze z `holdsPause` każde `pause` uzbraja trzymanie, bo wideo może ruszyć później: gotowe wideo uruchomione przez odtwarzacz, następny odcinek 5-10 s po `video.pause()`, trasa z `/browse` na `/watch` w jednym dokumencie, wolny start po wybudzeniu albo reload, którego `hello` przychodzi przed `<video>`. PageRuntime czyta `holdsPause` przy każdym sprawdzeniu: co 250 ms i przy zdarzeniach `play`, `playing` w capture na `document`. Gdy daje `true`, zatrzymuje każde `<video>`, które gra. Gdy daje `false`, nie rusza żadnego wideo, więc podgląd na `/browse` gra dalej, także po wyjściu z `/watch` w jednym dokumencie. Czas liczy `Date.now()`, bo timer ukrytego okna bywa dławiony: poza adresem odtwarzania trzymanie kończy się 30 s po `pause`, a na nim bez wideo czeka dalej i 30 s liczy się od pierwszego wideo. Trzymanie kończą też OK (przed `driver.onAction`), `resume` i `pagehide`. Usługa bez `holdsPause` nie trzyma. Trzymanie uzbraja też start dokumentu ze znacznikiem `pending` (`reloadPaused`, AD-6), przed `hello` i bez `pause`, z tymi samymi regułami; znacznik zużywa pierwszy dokument bez względu na adres [story 7.18].
  - Komunikaty:

    | Kierunek | `type` | `payload` |
    | --- | --- | --- |
    | host → page | `action` | `{ key: up\|down\|left\|right\|ok }` |
    | host → page | `back` | `null`, odpowiedź: `backResult { handled: bool }` z `id` tego komunikatu |
    | host → page | `pause` | `null`, z `id` `{prefiks}-p{cmdId}`, odpowiedź: `pauseResult { paused: bool, position: float\|null }` z `id` tego komunikatu, `position` w sekundach, skończone i ≥ 0, z pierwszego `<video>`; `pause` działa na każdym `<video>`, a `paused` jest `true` tylko, gdy wszystkie stoją; bez `<video>` strona odpowiada `paused:true, position:null`. Inna pozycja albo `id` to `pageMessageRejected` bez Eventu. Wyjątek `<video>` daje `error` bez odpowiedzi |
    | host → page | `resume` | —, bez odpowiedzi: `video.play()` i koniec trzymania, bez `<video>` nic. Orchestrator go nie wysyła, bo wznowienie robi użytkownik (AD-5) |
    | host → page | `probe` | —, bez handlera i bez odpowiedzi: pytanie o PageRuntime przy adopcji (AD-10), liczy się tylko wynik dostarczenia |
    | host → page | `prepareClose` | `null`, z `id` `{prefiks}-c{cmdId}`, odpowiedź: `closeReady` z `payload: null` i `id` tego komunikatu, wysyłana przez następny dokument, gdy driver przechodzi na bezpieczną stronę (Netflix: `/browse`), a od razu, gdy nie ma dokąd przechodzić |
    | host → page | `osk` | `{ active: bool }`, przy pokazaniu i schowaniu OSK (AD-9) |
    | page → host | `hello` | `{ service, driverVersion }`, po każdej nawigacji |
    | page → host | `screen` | `{ name: profiles\|browse\|modal\|title\|search\|watch\|limit\|error, root: bool }` |
    | page → host | `playback` | `{ state: playing\|paused\|ended\|error, position, duration, title, kind: film\|episode, videoId, seriesId, season, episode, lastInSeason }` |
    | page → host | `textFocus` | `{ active: bool }` |
    | page → host | `trustedKey` | `{ key }`, prośba o zaufany klawisz przez CDP, tylko z zamkniętej listy AD-1 (`Space`, `ArrowLeft`, `ArrowRight`), bez odpowiedzi |

  - **`screen` [story 7.8, wpis 8]:**
    - Rekord Core `PageScreen(PageScreenName Name, bool Root)` ze schematem i typem TS (AD-16). `id` musi być `null`, jak w `hello`, inaczej powód `id`. Payload czyta `ContractJson.ReadOptions`, więc zła wielkość liter, liczba, brak pola i `null` dają `payload`.
    - `root` jest `true` dokładnie dla `browse`, `profiles`, `limit`, `error`.
    - PageRuntime (`web/page/runtime/screen.ts`) obserwuje `document` przez `MutationObserver` (`childList`, `subtree`, bez `attributes` i `characterData`), a mutacje z 100 ms dają jedno sprawdzenie; dokument winny `closeReady` sprawdza przy każdej mutacji, do pierwszego `screen` [story 7.19]. Komunikat idzie tylko przy zmianie pary `name` + `root`, po `hello` tego dokumentu, a nowy dokument liczy od nowa. Powrót z bfcache wysyła `hello`, potem bieżący ekran jeszcze raz. Usługa bez drivera nie ma obserwatora ani `screen`.
    - **Reguła 10 s:** `recognizeScreen` zwraca `null` także przy logowaniu, a wyjątek drivera liczy się jak `null`. Bez rozpoznania przez 10 s runtime wysyła fallback `{ name: 'error', root: true }`, jedyną nazwę ekranu, którą zna. Rozpoznanie przed terminem kasuje czekanie, a następny komunikat poprawia późne `error`.
    - Host loguje `pageScreen {appId, name, root}` na poziomie Info, z `name` w postaci z protokołu. Nie przekazuje `screen` do Orchestratora i nie kończy nim czekania po reloadzie, bo stary dokument nie może go zakończyć.
    - Pomiar (`tools/check-netflix-screens.ps1`, UM760, Edge, pięć przebiegów): pierwszy `pageScreen` 168-231 ms po `pageHello`, `error` na logowaniu 10 070-10 123 ms po `pageHello`. Na `/watch/1` strona pokazuje po kolei `watch`, `error` i znów `watch`, zanim przeglądarka opuści dokument. Zamknięcie karty na `/title` daje `title`, `modal`, `browse`, bo modal zostaje w DOM do końca animacji. W jednym dokumencie, bez nowego `pageHello`, przechodzą: `nav-home` z `search` na `browse`, ikona i wpisana wartość na `search`, przycisk odtwarzania z `modal` na `watch`. `history.back()` z tak otwartego `watch` daje `browse`, a zaraz potem `modal` (162-193 ms, cztery próbki), bo wpis historii ma `?jbv=`. Prawdziwego `limit` nie da się wywołać bez nadzoru, więc jego zgodność sprawdza odbiór epiki.
  - Kształty i jednostki `playback`:
    - `position` i `duration` są w sekundach (float), a `duration` musi być skończona i > 0, inaczej komunikat nie trafia do `RatingPolicy`;
    - `season` i `episode` to liczby całkowite ≥ 1 albo `null`;
    - `lastInSeason` to `bool` albo `null`;
    - komunikat idzie przy każdej zmianie `state` i co ~30 s w stanie `playing`.
  - **`playback` [story 7.15, wpis 15]:**
    - Rekord Core `PagePlayback` ma 10 pól AD-7, schemat i typ TS (AD-16), a czyta go `ContractJson.ReadOptions`. Wszystkie pola są zawsze obecne, a brak wartości to `null`. `id` różne od `null` to powód `id`. Powód `payload` to: brak pola, `null` w polu wymaganym (`state`, `position`, `duration`, `kind`, `videoId`), zły typ lub wielkość liter, nieznany `state` lub `kind`, `position` ujemne albo nieskończone, `duration` nieskończone, pusty lub biały `videoId`, `title` i `seriesId`, `season` lub `episode` < 1 albo ułamkowe.
    - **`duration: 0`.** Nieznana długość (`NaN`, `Infinity`, `<= 0`) wychodzi ze strony jako `0`, a nie `null`, bo `JSON.stringify(NaN)` dałby `null`, który host odrzuca. `duration` równe 0 albo ujemne przechodzi przez hosta do Orchestratora, a bramka „skończona i > 0” z listy wyżej należy do `RatingPolicy`.
    - PageRuntime sprawdza stan co 1 s (`PLAYBACK_CHECK_MS`) i od razu po `play`, `playing`, `pause`, `ended`, `error`, w fazie capture na `document`. Timer stoi obok zdarzeń, bo nasłuch `document` nie widział `play` ani `playing` przy starcie (pomiar; wniosek: `<video>` jest wtedy poza dokumentem). Fakt idzie przy pierwszym poznanym stanie, przy każdej zmianie `state`, przy zmianie `videoId` i co 30 s w `playing` (`PLAYBACK_HEARTBEAT_MS`, od poprzedniego faktu, liczone z `Date.now()`). Bez `<video>` i przy `paused` z `readyState < 2` przed pierwszym faktem nic nie idzie, bo to ładowanie. `video.error` albo `failed` drivera to `state: error`, a bez `<video>` z ostatnią pozycją. Seek nie jest zmianą stanu. Produkt nie woła `play()` ani `pause()` i nie zapisuje `currentTime`.
    - **Końcowy fakt.** Wyjście w `playing` (`pagehide`, adres inny niż `/watch` albo koniec metadanych, inny `videoId`) daje `paused` z ostatnią odczytaną pozycją, a po `paused`, `ended` i `error` nic nie dokłada. Po `pagehide` runtime zapomina ostatni fakt, więc powrót z bfcache daje nowy fakt przy następnym sprawdzeniu. Fakt `paused` po zmianie adresu dochodzi tylko przy wyjściu w tym samym dokumencie; przy nowym dokumencie `pagehide` nie zdążył przez binding (pomiar niżej), więc `RatingPolicy` nie może liczyć na ten fakt i bierze pozycję z ostatniego przed nim.
    - Host loguje `pagePlayback` na poziomie Info z `appId` i wszystkimi polami, z `state` i `kind` w postaci z protokołu, i wysyła Event `PagePlaybackReported(appId, playback)`. Fakt nie kończy czekania po reloadzie, bo może przyjść ze starego dokumentu. Tytuły i identyfikatory są tylko w logu aplikacji. Orchestrator ma jawną gałąź bez skutków, w każdym stanie aplikacji i przy nieznanym `appId`, a pętla loguje `pagePlaybackHandled {appId, state}` ze stanem odtwarzacza, bez tytułu. Bufor do `StoreLoaded` i `RatingPolicy` dopisuje epic-do-oceny (AD-12), a tytuł na kafelku wpis 21 epic-netflix-dpad (R14).
    - Pomiar (`tools/check-netflix-playback.ps1`, UM760, Edge 156, 2026-11-01, dowody 20261101-030857, kopia profilu na prawdziwym koncie): odcinek i film z `progress-card` dały fakty zgodne z modelem i adresem, z `duration` > 0 już w pierwszym fakcie. Odstęp faktów `playing` to 30,01 s, a `video.pause()` i `video.play()` dały po jednym fakcie. `pagePlaybackHandled` = `pagePlayback` (8), `pageMessageRejected` 0, bez `appStateChanged` od faktów. Wyjście `history.back()` z `/watch` otwartego przez adres daje nowy dokument i żadnego `paused` w 5 s (ten przebieg), tak samo `location.assign` na `/browse` (przebieg `tools/check-netflix-screens.ps1`, 20261101-031520). W tym samym przebiegu wyjście w jednym dokumencie, z `/watch` otwartego przyciskiem `play-button` modalu przez `history.back()`, dało `paused` 347 ms po `screen modal`. To po jednej próbce każdego rodzaju, a `lastInSeason: true` na żywo nie wystąpiło.
  - Back w aplikacji webowej: decyzja wynika **tylko** z `backResult` albo z timeoutu 500 ms. `handled:false` wtedy i tylko wtedy, gdy ekran jest `root`. `handled:false` albo timeout oznacza przejście do ekranu głównego MediaStation.
  - **Back [story 7.12, wpis 12]:**
    - Action `Back` (`press`) w `app` + `web` daje `SendPageBack(cmdId, appId)` i `ScheduleTimer` na teraz + 500 ms (`BackPolicy.PageAnswerTimeout`), bez snapshotu i Actions. Orchestrator nie czeka w handlerze (AD-14). Back w trakcie czekania nic nie robi i nie przedłuża terminu, więc zawieszona strona nie zablokuje wyjścia. Decyduje czysta `BackPolicy` w Core.
    - Koperta ma `id` `{prefiks hosta}-b{cmdId}`, `payload: null`. Prefiks jest losowy na uruchomienie, więc dokument, który przeżył restart, nie dostarczy starej odpowiedzi: `backResult` z innym prefiksem albo bez liczby po `-b` to `pageMessageRejected {reason: id}`. `backResult` z `id: null` to powód `id`, a zły kształt `payload`. Rekord `PageBackResult(bool Handled)` ma schemat i typ TS (AD-16), a czyta go `ContractJson.ReadOptions`.
    - Host loguje `pageBackDelivered` albo `pageBackDropped {reason}` (`noSession`, `noChannel`, `sendFailed`, `noRuntime`, wynik strony) bez Eventu, bufora i ponawiania: nieudane dostarczenie nie skraca terminu. Odpowiedź to `pageBackResult {appId, cmdId, handled}` i Event `PageBackAnswered(appId, cmdId, handled)`, bez kończenia czekania po reloadzie, bo może przyjść ze starego dokumentu.
    - `PageBackAnswered` z czekającym `cmdId` i `appId`: `handled:true` to `CancelTimer` bez zmiany stanu, a `handled:false` to `CancelTimer` i sekwencja Home. `TimerElapsed` żywego terminu to sekwencja Home i `backTimeout` (Warn). Inna odpowiedź to tylko `backResolved {outcome: staleAnswer}`. Sekwencja Home to ten sam kod co klawisz Home z pierwszego planu (`LeaveForeground`), a Shell dostaje Action `home`, więc AppMenu się zamyka (AD-8). Wpis `backResolved {appId, cmdId, outcome}` ma `handled`, `notHandled` albo `staleAnswer`.
    - Domknięcie: nowa decyzja o pierwszym planie albo opuszczenie aplikacji (Home, crash, `CdpLost`, wybudzenie, przełączenie z zewnątrz) w trakcie czekania daje `CancelTimer` w tym samym kroku, bez drugiego Home. `CloseApp` działa tylko w tle, więc zamknięcie przychodzi już po Home.
    - Usługa bez drivera loguje `[MediaStation] back` i odpowiada `handled:false`. Wyjątek drivera daje wynik `error` bez `backResult`, a wyjście daje termin. `native` i `moonlight` nic na razie nie robią (epic-moonlight-native), a `shell` dostaje Action jak dotąd.
    - Pomiar: `tools/check-netflix-dpad.ps1`, krok 13 (UM760, Edge, cztery przebiegi). RTT `evaluate` p50 ok. 2 ms, więc 500 ms czeka na nawigację i zajęty wątek, a nie na typową odpowiedź. Przy wątku strony zajętym 1500 ms wyjście `foreground>background` przyszło 506-513 ms po wpisie Action, a późny `pageBackResult` dał tylko `staleAnswer`. Na `/title` Back dał `modal`, `browse`, a na `/watch` tytułu z `progress-card` `browse`. Prawdziwego `limit`, fizycznego pilota i TV ten pomiar nie obejmuje.
  - **`trustedKey` [story 7.13, wpis 13]:**
    - Rekord Core `PageTrustedKey(string Key)` ma schemat i typ TS (AD-16), a czyta go `ContractJson.ReadOptions`. `key` to string, a nie enum, żeby klawisz spoza listy przeszedł `Parse` i dostał własne odrzucenie w hoście. `id` musi być `null`, inaczej powód `id`, a zły kształt to `payload`.
    - Klawisz spoza listy (porównanie `Ordinal`) to Warn `trustedKeyRejected {appId, reason: notAllowed}`, bez wysyłki CDP. Wartość nie trafia do logu, bo pochodzi ze strony.
    - Klawisz z listy to para `keyDown` + `keyUp`. `Space` idzie jako `keyDown` z `text` i `unmodifiedText`, a strzałki jako `rawKeyDown` bez nich; dalej `key`, `code`, `windowsVirtualKeyCode`, `nativeVirtualKeyCode`, `modifiers: 0`, bez `autoRepeat`. Obie wysyłki startują synchronicznie na pętli odbioru, bez `await` między nimi, więc pary się nie przeplatają także przy spóźnionych odpowiedziach. Czekanie idzie poza pętlą, która te odpowiedzi dostarcza. Sukces to Info `trustedKeyDispatched {appId, key}`.
    - Brak kanału to Warn `trustedKeyDropped {appId, key, reason: noChannel}`, a błąd CDP albo zamknięta sesja to ten sam wpis z `sendFailed`, z treścią błędu poza logiem. Bez bufora, ponawiania i Eventu do Orchestratora. Inny wyjątek to `browserCommandFailed`. Prośba nie kończy czekania po reloadzie, jak `screen`.
    - Trzymana strzałka to `press` i `repeat`, po jednym `trustedKey` na `action` (powtarzanie po 400 ms co 120 ms, ok. 8 `action`/s); `ok` idzie tylko z `press`.
    - Pomiar: `tools/check-netflix-dpad.ps1`, krok 14 (UM760, Edge, tytuł z `progress-card`). `Space` zmienia `video.paused` w obie strony, a pozycja na pauzie stoi. Przewinięcie ląduje na klatce kluczowej w celu albo przed nim, także na pauzie, bez jej końca, więc prawo to najwyżej ok. 10 s (zmierzone 3,08-9,95 s, mniej przy rzadkich klatkach na początku odcinka), a lewo co najmniej ok. 10 s (do 19,31 s przy klatkach co 9,68 s). Przy 1200 ms trzymania 8 `action` daje 8 `trustedKeyDispatched`, ale odtwarzacz bierze przewinięcie co ok. 0,6 s (0,006, 0,569, 1,168 s w szeregu), a resztę skleja i gubi, więc wychodzi ich 3-4 (16,6-33 s ponad upływ w zależności od tytułu), a nie 8. Sekundy nie liczą przewinięć, więc kontrola liczy skoki w szeregu czasu. Fizycznego pilota i TV ten pomiar nie obejmuje.
  - **`prepareClose` [story 7.19]:**
    - Handler ginie z dokumentem, `pagehide` nie zdążył przez binding (pomiar wyżej), a odpowiedź przed przejściem zamknęłaby przeglądarkę, zanim odtwarzacz zejdzie, więc `closeReady` wysyła następny dokument. PageRuntime zapisuje `id` w `sessionStorage` pod `ms-close-ready` i robi `location.assign` na ścieżkę z `closePath`. Nowy dokument zużywa znacznik przed `hello` i odpowiada przy pierwszym `screen`, przez `PageBridge.answer(type, id, payload?)`, tą samą kolejką co `send`. Host ani Orchestrator nie mogą wziąć tego z `hello`, bo `hello` idzie po każdej nawigacji, także cudzej. Bramka profili to też pierwszy `screen`, a profil nie jest wybierany.
    - Bez przejścia odpowiada ten sam dokument: `closePath` daje `null`, driver nie ma tej metody albo usługa nie ma drivera. Wyjątek `closePath` to wynik `error`, więc stop idzie od razu. Zły JSON i niedostępny `sessionStorage` to brak znacznika, a brak zapisu nie wstrzymuje przejścia: zamknięcie daje wtedy termin.
    - `closeReady` nie ma rekordu ani typu TS, bo `payload` musi być `null`. `id: null` i obcy prefiks albo brak liczby po `-c` to powód `id`, a inny `payload` to powód `payload`, bez Eventu. Host loguje `pagePrepareCloseDelivered` albo `pagePrepareCloseDropped {reason}` z Eventem `PagePrepareCloseDropped(appId, cmdId, reason)`, a na odpowiedź `pageCloseReady` i Event `PageCloseReady(appId, cmdId)`. Odpowiedź nie kończy czekania po reloadzie, jak `backResult`. Host nie ma tu terminu ani czekania: `StopApp` przychodzi od Orchestratora (AD-14).
    - **Ukryte okno.** Timery ukrytej strony budzą się raz na sekundę, więc `hello` i pierwszy `screen` przychodziły razem, 0,7-2,5 s po `domInteractive`, na stałej fazie zegara (`/watch` → `/browse`, UM760, Edge 156: pięć próbek pierwszego bajtu serwera 1662-2315 ms, cztery ukryte `hello` 2899-4833 ms, a jedna widoczna próbka to pierwszy bajt 1822 ms i `hello` 1904 ms). Dlatego dokument winny `closeReady` sprawdza ekran przy mutacji, której to nie dotyczy, a wysłanie `screen` opróżnia kolejkę z `hello`. Margines zostaje wąski, bo sam pierwszy bajt zjada 1,7-2,3 s z 3 s; wolniejszy serwer daje termin, czyli zwykły stop po ostrzeżeniu.
    - Pomiar (`tools/check-netflix-pause.ps1`, kroki 9b-9d, UM760, Edge 156, kopia profilu, dwa przebiegi): z `/watch` w tle `closeResolved {ready}` 2112 i 1964 ms po decyzji, w kolejności `pagePrepareCloseDelivered`, `pageHello`, `pageScreen`, `pageCloseReady`, `closeResolved`, a `stopping>notRunning` ok. 330 ms później. Na `/browse` 3 i 2 ms, bez nowego `pageHello`. Przy wątku zajętym 6 s `closeResolved {timeout}` 3002 i 3015 ms po decyzji. Szybsze zwolnienie slotu planu to S2 i S4 z kilku obserwacji; tu nie jest mierzone, bo wymagałoby trzeciego strumienia na prawdziwym koncie, i należy do odbioru epiki, razem z dźwiękiem podglądu `/browse` po `unmute`.
  - `prepareClose` bez `closeReady` w 3 s: stop i tak idzie, a termin liczy Orchestrator (AD-14), nie host.
  - `textFocus` z aplikacji, która nie jest aktywna, jest ignorowany.
  - **`textFocus` i `osk` [story 7.20]:**
    - Rekordy Core `PageTextFocus(bool Active)` i `PageOsk(bool Active)` mają schemat i typ TS (AD-16). `textFocus` czyta `ContractJson.ReadOptions`: `id` różne od `null` to powód `id`, a brak `active`, `null` i zły typ to `payload`, bez Eventu. Dodatkowe pole przechodzi odczyt i przepada, więc nie dochodzi do Eventu ani logu. Wartości pola PageRuntime w ogóle nie czyta.
    - PageRuntime (`web/page/runtime/text-focus.ts`) słucha `focusin` i `focusout` w capture na `window`, a stan bierze z samych zdarzeń. Pole to `isContentEditable`, `textarea` i `input` typu `text`, `search`, `email`, `url`, `tel`, `password`, `number`, bez `readOnly`; `select` nie jest polem, inaczej niż w surowych klawiszach. `focusout` z `relatedTarget` będącym polem nic nie daje, więc pole na pole to jeden fakt. Fakt idzie tylko przy zmianie.
    - Usługa z driverem wstrzymuje fakt do końca pierwszego `onScreen`, także gdy rzucił, więc `blur` autofokusu (AD-6) wypada przed decyzją. Ceną jest do 10 s opóźnienia na stronie bez rozpoznania, jak logowanie, dla pola kliknięcia przed terminem. Usługa bez drivera wysyła od razu po `hello`. `pagehide` zapomina wysłany stan bez wysyłki, a `pageshow` z `persisted` daje `hello`, ekran i bieżący fakt.
    - Host loguje `pageTextFocus {appId, active}` na poziomie Info i wysyła Event `PageTextFocusReported(appId, active)`, bez kończenia czekania po reloadzie, bo fakt może przyjść ze starego dokumentu. Orchestrator pamięta go w `_textFocusApp`, tylko dla aplikacji w `Foreground`, bez komend, snapshotu i zmiany stanu, a pętla loguje `pageTextFocusHandled {appId, active, ignored}`. Pamięć kasuje każde wyjście z `Foreground`, w jednym miejscu na końcu `Handle`, i `PageSessionReady` tej aplikacji, bo nawigacja nie daje `focusout`, a po reconnekcie fakt mógł zginąć. Bez fokusu OSK się nie otwiera, więc to bezpieczny kierunek. `hello` poprzedza pierwszy `textFocus` dokumentu w tej samej kolejce, więc kasowanie nie zjada nowego faktu. Chromium ma dawać `focusout` przy utracie fokusu przez okno, a `focusin` przy powrocie, więc Home daje `false` z aplikacji już nieaktywnej (ignorowane), a powrót `true`.
    - `osk{active:true}` zawiesza silnik fokusu (AD-6) i nadaje polu z `activeElement` token `input-active`: inline `caret-color`, `box-shadow: inset 0 -2px 0 {colors.text-2}`, bo `border-bottom` zmienia układ, i `outline-style: none`, wszystkie z `important`. Longhand, bo usunięcie skrótu `outline` skasowałoby cudze `outline-color`. Fokus DOM zostaje w polu, nowy węzeł nie powstaje, a `textFocus` nie idzie. Bez pola jest tylko zawieszenie, a `focusin` nowego pola przenosi styl i przywraca stare. `focusout` na coś, co nie jest polem, zdejmuje styl przy zawieszeniu trwającym dalej, a następny `focusin` pola nadaje go od nowa. Stałe w `text-focus.ts` pilnuje test zgodności z DESIGN.md.
    - `osk{active:false}` przywraca styl co do wartości i priorytetu, wznawia silnik i woła `onOskClosed` drivera (AD-6). Usługa bez drivera zostawia fokus pola. Powtórzenie obu wartości nic nie zmienia i nie woła drivera. Zły `payload` to wynik `error` bez zmiany stanu, a wyjątek drivera to `error` po przywróceniu stylu. Komunikat nie ma odpowiedzi: dowodem hosta będzie wynik dostarczenia.
    - `action` albo `back` przy otwartej OSK znaczy, że `osk{false}` zginęło, bo w trybie `osk` nie idą (AD-8): runtime zdejmuje styl i wznawia ring bez `onOskClosed`, a klawisz obsługuje jak zwykle. To samo robi `pagehide`, bo dokument z bfcache nie może wrócić zawieszony i ze stylem.
    - Pomiar: `tools/check-netflix-dpad.ps1`, krok 11g2. `osk` dostarcza tam sama kontrola tym samym wyrażeniem co host, bo Commandu `SendPageOsk` jeszcze nie ma.
  - Pola dodaje się wstecznie zgodnie. Zmiana niezgodna podnosi `v`.

### AD-8: Wejście = Actions, routing z lokalną kopią trybu

- **Binds:** InputHub, Orchestrator, ShellBridge, Shell UI, OSK, PageRuntime
- **Prevents:** dwie ścieżki D-pada w webie; dwa źródła stanu AppMenu (Shell i Orchestrator) i AppMenu, którego Home nie zamyka; hook czekający na Orchestrator (Windows usuwa hook po `LowLevelHooksTimeout`); zawieszone klawisze; podwójne Actions; pętla własnych `SendInput`; UI czytający surowe klawisze; powtórzenie zaobserwowanego na UM760 milczenia hooka przy rejestracji Raw Input klawiatury w tym samym procesie; przycisk Klawiatura bez żadnego przycisku pilota z VK; podwójna Action Home/Back przez mapowanie ich usage HID obok VK; pilot martwy po Alt+Tab, bo `mode` nie pasuje do okna na wierzchu
- **Rule:**
  - InputHub zamienia źródła na **Actions** `{ kind: Up|Down|Left|Right|Ok|Back|Home|Keyboard, phase: press|repeat|long, source, tsMono }`. Nie ma `kind` dla AppMenu: AppMenu otwiera Shell z OK (reguła AppMenu niżej), więc `ActionKind.AppMenu` znika z kontraktu, a `"appMenu"` w `input.json` jest odrzucane jak każda nieznana wartość enumu. `Keyboard` daje przycisk pilota z `input.json` (wybrany w `--calibrate-input`) i klawisz konfigurowalny dla klawiatury i pada.
  - **Jedno naciśnięcie daje jedną Action.** Wyzwalaczem jest VK z hooka LL, a Raw Input służy tylko do identyfikacji urządzenia. Jedyny wyjątek to wyzwalacz HID usage dla `Keyboard` (reguła niżej). Autorepeat systemu nie daje kolejnej Action.
  - **Wyzwalacz HID usage dla `Keyboard` [decyzja 2026-10-25, bug 3.14].** Przycisk pilota bez VK może wyzwolić Action `Keyboard` raportem HID Consumer. Na G20S Pro jest to przycisk asystenta głosowego: strona `0x0C`, usage `0x00CF`, bez VK, a Windows nie robi z nim nic (S9, 2026-10-25).
    - **Zakres:** tylko `Keyboard`, tylko urządzenie `source: remote`, tylko strona `0x0C`. Home, Back, OK i strzałki zostają na VK; usage `0x0223` i `0x0224` nie mogą być mapowane, bo ich VK daje już Action i powstałyby dwie.
    - **`input.json`:** urządzenie ma opcjonalną sekcję `hid` obok `keys`: `"hid": { "0x000C:0x00CF": "keyboard" }`. Klucz to `<usagePage>:<usage>` w hex z `0x`, wartość wyłącznie `keyboard`. Walidacja odrzuca: sekcję `hid` na urządzeniu innym niż `remote` (w tym `*`), inną wartość niż `keyboard`, usage `0x0223`/`0x0224`, stronę inną niż `0x000C`, zdublowany klucz oraz drugi klucz `hid` z tą samą Action w obrębie urządzenia. Brak sekcji = brak wyzwalacza HID; sample zawiera wpis `0x000C:0x00CF` dla `VID_1915&PID_1025`.
    - **`source`:** zawsze `remote`. Raport Consumer niesie ścieżkę urządzenia, więc dowodem jest sam raport z podpisanego urządzenia `remote`; korelacja czasowa z VK (okno 50 ms) nie dotyczy tej ścieżki i nie zmienia się dla Home/Back.
    - **Połykanie:** brak. Nie ma VK do połknięcia, Raw Input z `RIDEV_INPUTSINK` niczego nie połyka, a system nie reaguje na usage `0x00CF`. Bramka foreground działa jak dla innych klawiszy: Action tylko przy oknie naszym lub zarządzanym; nad obcym oknem raport jest ignorowany bez Action.
    - **Jedno naciśnięcie:** Action na przejściu „brak → usage” raportu z niezerowym usage; kolejne raporty tego samego usage bez raportu zwolnienia (usage 0) są ignorowane. `Keyboard` nie ma `repeat` ani `long`. G20S Pro wysyła raport zwolnienia po `0x00CF` (zmierzone na UM760, 2026-10-26, HEAD 08eaade, S10 odbioru epiki 3: dwa wciśnięcia w odstępie ok. 4 s dały dwie Action), więc reguła debounce nie obowiązuje; `MaxRepeatHoldMs` (60 s) zostaje tylko siatką na zgubione zwolnienie.
    - Nie dodaje to rejestracji Raw Input: `0x0C/0x01` już działa, a klawiatura nadal jest niezarejestrowana w procesie hooka.
  - InputHub nie rejestruje Raw Input klawiatury (`0x01/0x06`, `RIDEV_INPUTSINK`) w procesie z `WH_KEYBOARD_LL`; pozostawia Raw Input HID Consumer (`0x0C/0x01`) dla korelacji Home/Back. Przeniesienie `WM_INPUT` na inny wątek tego procesu nie spełnia tego warunku. Raportu HID nie używamy jako wyzwalacza Action, poza `Keyboard` z sekcji `hid` (reguła wyżej).
  - `source: remote` wymaga sygnału przypisanego do pilota; dla wstrzykniętego Home/Back korelacja musi łączyć sygnaturę urządzenia, czas i właściwą parę HID Consumer usage → VK (`0x0223` → `VK_BROWSER_HOME`, `0x0224` → `VK_BROWSER_BACK`). Sam VK albo inny raport Consumer nie dowodzi źródła. Bez Raw Input klawiatury zwykłe klawisze pilota (m.in. D-pad i OK) mogą mieć `source: keyboard`, choć nadal dają jedną Action według VK. Nie wolno deklarować ich jako `remote` na podstawie samego mapowania `input.json`. Wyjątek Home nad obcym oknem wymaga potwierdzonego `source: remote`; jeśli fizyczny Home nie spełni tego warunku, wariant nie spełnia AD-8.
  - `--calibrate-input` loguje przyciski pilota przychodzące jako raport HID Consumer (z VK albo bez) i ma zapisać wybrany przycisk Klawiatura do `input.json`: VK do `keys`, usage bez VK do `hid`. OK i strzałki nie przychodzą tym kanałem, więc nie są jego kryterium (decyzja 2026-10-25, wariant (a)). Diagnostyczny odczyt Raw Input klawiatury może działać tylko bez równoczesnego hooka LL w tym samym procesie (np. osobny tryb kalibracji albo proces); nie przywraca tej rejestracji w normalnym InputHub.
  - Własne `SendInput` (OSK, `back: key:<VK>`, odblokowanie foreground) mają znacznik w `dwExtraInfo` i hook je ignoruje. Flagi `LLKHF_INJECTED` samej w sobie nie ignorujemy, bo Home z pilota ją ma.
  - InputHub jest właścicielem timingu (repeat, long-press).
  - Klawisz, który w bieżącym trybie ma przypisane `long` (OK w `shell` i w `osk`), dostaje `press` dopiero na key-up przed progiem long-press. Po osiągnięciu progu InputHub emituje `long` i nie emituje już `press`. Pozostałe klawisze dostają `press` na key-down.
  - **Trzymana strzałka** daje `press` na key-down, a potem `repeat` po `timing.repeatDelayMs` i co `timing.repeatIntervalMs`, aż do key-up. `repeat` dostają wyłącznie strzałki; OK, Back, Home i Keyboard nigdy.
  - Mapowanie jest w `config/input.json`, kluczowane sygnaturą urządzenia i kodem.
  - Orchestrator wysyła `SetInputRouting{ mode, appType, pointer, epoch, clipHwnd? }`. `clipHwnd` jest opcjonalne (`null` = brak ograniczenia): w trybie `osk` niepuste `clipHwnd` ogranicza kursor do prostokąta tego okna (`ClipCursor`) i połyka kliknięcia poza nim, a ograniczenie jest zwalniane przy każdej zmianie trybu. Hook decyduje na podstawie lokalnej kopii, bez blokowania. Key-up idzie za decyzją podjętą dla swojego key-down.
  - **Wskaźnik nigdy nie jest połykany.** Hook `WH_MOUSE_LL` przepuszcza ruch, kliknięcia i kółko w każdym trybie, bo nie rozróżnia urządzeń, a fizyczna mysz musi zawsze działać (wyjście awaryjne). Jedynym wyjątkiem jest kliknięcie poza `clipHwnd` w `osk`. Pole `pointer` jest tylko podpowiedzią kursora, bez połykania: `blocked` = kursor ukryty w bezruchu i widoczny po ruchu myszy, `allowed` = widoczny. Na ekranie głównym stosuje ją Shell, a w `app` + `web` PageRuntime, który dostaje `pointer` z `apps.json` w configu skryptu startowego (AD-6). Żyroskop pilota klika w Shellu jak zwykła mysz [ADOPTED].
  - **Bramka foreground: połykamy tylko na własnych oknach.** Klawisze i Actions z klawiatury i pada są połykane tylko wtedy, gdy okno na pierwszym planie jest nasze albo zarządzane. Przy obcym oknie (pulpit, Explorer, ręcznie otwarty Edge, przełącznik Alt+Tab, UAC) hook przepuszcza klawisz bez Action niezależnie od `mode`, więc PC działa normalnie bez wyłączania MediaStation [ADOPTED].
    - **Wyjątek:** Home z urządzenia `remote` jest połykany i daje `home` nad dowolnym oknem (S6, S9).
    - **Nasze lub zarządzane** to shell, OSK i okna z `AppWindowAttached` (AD-15), dopasowane po `hwnd` najwyższego okna (`GA_ROOT`) foreground, a gdy to nie pasuje, po `rootPid`. Okno otwarte przez użytkownika poza Orchestratorem nie jest zarządzane.
    - Orchestrator wysyła zbiór komendą `SetManagedWindows{ oskHwnd?, apps[{ hwnd, rootPid }], epoch }` (własny licznik `epoch`, przyjmowany tylko gdy większy), a InputHub trzyma lokalną kopię (`ManagedWindows`). Uchwytu shella nie niesie komenda: Core go nie zna, więc App wpisuje go sam (`ManagedWindows.SetShell`) po utworzeniu okna. **Hook sprawdza foreground sam przy key-down** (`GetForegroundWindow` i lookup w kopii), bez czekania na Orchestrator i bez WinEvent, żeby nie było wyścigu po Alt+Tab. Key-up idzie za decyzją key-down. Foreground nieznane lub chwilowe (brak okna, secure desktop) liczy się jako obce.
    - Pad XInput jest odpytywany i nie połyka, a jego Actions podlegają tej samej bramce: kombinacja `gamepadHome` poza naszymi oknami nic nie robi [ASSUMPTION].
    - **`mode` idzie za ustalonym oknem na wierzchu [decyzja 2026-10-27, odbiór epiki 5 na UM760, U2/DW-44; zastępuje „`mode` nie zmienia się, gdy użytkownik przełączy okno”].** Gdy po Alt+Tab na wierzchu ustali się shell albo okno aplikacji zarządzanej, Orchestrator robi przełączenie z zewnątrz (AD-5, AD-15) i wysyła `SetInputRouting` dla nowego trybu, więc pilot steruje oknem na wierzchu bez Home. Okno obce nie zmienia `mode`, stanu ani dźwięku. Bramka foreground się nie zmienia: nad obcym oknem klawisze przechodzą bez Action, Home z `remote` działa. Między Alt+Tab a ustaleniem (AD-15) obowiązuje poprzedni `mode`.
  - Tabela routingu (obowiązuje przy foreground nasze lub zarządzane; Home z `remote` także poza nim):

    | Tryb / typ aktywnej aplikacji | D-pad, OK | Back | Home | Keyboard | Mysz/żyroskop |
    | --- | --- | --- | --- | --- | --- |
    | `shell` (ekran główny) | połykane → Action do Shell | połykane → Action do Shell | połykane → Orchestrator, potem Action do Shell | połykane → OSK, gdy Shell zgłosił `textFocus{active:true}`; inaczej nic | przechodzi; `pointer` (domyślnie `blocked`) tylko ukrywa kursor w bezruchu |
    | `osk` | połykane → OSK | połykane → OSK (zamyka rząd wariantów, a gdy go nie ma, OSK) | połykane → zamyka OSK i pokazuje ekran główny | połykane → zamyka OSK | dozwolona, kursor ograniczony do okna OSK (`ClipCursor`); kliknięcie poza OSK połykane |
    | `app` + `web` | połykane → `action` do strony | połykane → `back` do strony | połykane | połykane → OSK, gdy strona zgłosiła `textFocus{active:true}`; inaczej nic | przechodzi; `pointer` (domyślnie `blocked`, config skryptu startowego) ukrywa kursor w bezruchu w PageRuntime, bez połykania |
    | `app` + `moonlight` / `native` | przechodzą do aplikacji (bez Actions) | połykane → polityka `back` (`home` \| `key:<VK>`) | połykane | połykane → OSK | przechodzi; `pointer` (domyślnie `allowed`) = kursor widoczny |

  - **Actions w trybie `shell`.** Orchestrator przekazuje do Shell komunikatem `action` (AD-16) strzałki (`press`, `repeat`), Ok (`press`, `long`), Back i Home. O przekazaniu D-pada, OK i Back decyduje tryb Orchestratora w chwili obsługi Action. Shell nie dostaje ich w trybach `app` i `osk`.
    - Przekazanie nie jest Commandem (bez `cmdId`, bez `CommandCompleted`): wynik kroku Orchestratora niesie osobną listę Actions dla Shell obok snapshotu, a pętla publikuje najpierw snapshot tego kroku, potem te Actions (kolejność dostarczenia w AD-16).
    - Home Orchestrator najpierw obsługuje jak w każdym trybie (przejście z nowym `transitionId`, AD-14), a potem **zawsze** przekazuje go do Shell, także gdy obsługa nic nie zmieniła. W Shell Home tylko zamyka nakładki (AppMenu) i nie przenosi fokusu. Home na ekranie głównym zachowuje skutek z AD-14: aplikacja w `Starting` nie wyjdzie na wierzch. Zamknięcie AppMenu bez skutków ubocznych daje Back.
  - W trybie `app` z aplikacją `web` na pierwszym planie Orchestrator zamienia strzałki (`press`, `repeat`) i Ok (`press`) na fire-and-forget `SendPageAction` (story 7.6, AD-7), bez Actions do Shell i bez snapshotu, a Back (`press`) na `SendPageBack` z terminem (story 7.12, AD-7). W pozostałych trybach i typach aplikacji obsługuje dziś tylko Home: OSK dokłada epic-osk. `Keyboard` nie trafia do Shell i Orchestrator go ignoruje, dopóki epic-osk nie doda bramki `textFocus` (AD-9, DW-17). InputHub emituje `Keyboard` w każdym wierszu tabeli i sam go nie bramkuje.
  - **AppMenu** istnieje tylko w trybie `shell` i należy do Shell:
    - stan otwarcia (które `appId`, fokus w menu) to efemeryczny stan nawigacji Shell (AD-16), nie stan sesji;
    - wyzwalacze rozstrzyga Shell z otrzymanej Action i `state` kafelka ze snapshotu: long-press OK (`phase: long`) na kafelku `Background` albo `Failed`; OK (`press`) na kafelku `Failed`, z fokusem na „Uruchom ponownie”;
    - long-press OK na kafelku `NotRunning`, `Starting` albo `Stopping` nic nie robi, a OK na kafelku `Starting` jest ignorowane;
    - Back zamyka menu z fokusem na kafelku, Home zamyka menu i zostawia ekran główny;
    - Shell sam zamyka menu, bez Intentu, gdy jego aplikacja w snapshocie wyjdzie z `Background` i `Failed`, gdy przyjdzie nowe `focusRequest.seq` (najpierw zamknięcie, potem fokus) albo gdy którakolwiek aplikacja jest `Foreground`;
    - do Orchestratora idą tylko Intents `RestartApp` i `CloseApp` z pozycji menu. Intentu otwierającego AppMenu nie ma;
    - Shell decyduje na podstawie ostatniego snapshotu, a Orchestrator i tak sprawdza każdy Intent wobec własnego stanu (AD-3): `LaunchApp` tylko z `NotRunning` albo `Background`, `RestartApp` i `CloseApp` tylko z `Background` albo `Failed`, zawsze pod warunkiem, że inna aplikacja nie jest aktywna. Inny Intent jest ignorowany z wpisem `intentIgnored` w logu.
  - Shell działa wyłącznie na Actions: kliknięcie i ruch wskaźnika (mysz, żyroskop) nie przenoszą fokusu, nie otwierają AppMenu i nie wysyłają Intents.
  - Gamepad w Moonlight jest przepuszczany w całości: D-pad i OK nie dają Actions, a kombinacja Home z pada daje `home` w każdym trybie. Home z pada to konfigurowalna kombinacja.
  - Shell UI i OSK konsumują **wyłącznie** Actions z core.

**Notes — spike 3.11 (2026-10-24):**
- `Source conflict:` S10 na UM760 dowiódł ścieżki G20S Pro HID Consumer `0x0223` → `VK_BROWSER_HOME` i 16/16 Home nad czterema celami, lecz przypisanie problemu zajętemu wątkowi UI było hipotezą. Na UM760 z wejściem syntetycznym rejestracja Raw Input klawiatury korelowała z brakiem callbacku LL przy własnym oknie na wierzchu; osobny wątek Raw Input, `MS_NO_GATE` i usunięcie WebView2 tego nie naprawiły. Wariant rejestrujący tylko HID Consumer pozostawił hook VK zdolny do jednej Action dla Home/Back/OK w trzech kolejnych przebiegach. Mechanizm Windows i zachowanie fizycznego G20S Pro na UM760 pozostają niepotwierdzone.
- Implementacja: przenieść wariant bez rejestracji klawiatury z gałęzi spike'u do zwykłej ścieżki InputHub; sprawdzić na UM760 przy shellu na wierzchu `keyEnter` down, jedną Action na Home/Back/OK w trzech uruchomieniach, brak `inputHubError` i brak Raw Input klawiatury. Testy polityki muszą pokazać `remote` tylko dla właściwej pary HID Home/Back, `keyboard` przy braku dowodu urządzenia lub obcym usage oraz zachowanie bramki nad obcym oknem. Sprawdzić, że `--calibrate-input` nadal rozpoznaje VK i sygnaturę urządzenia, bez współistnienia rejestracji Raw Input klawiatury i hooka; w testach per-ticket użyć dostępnej klawiatury, a fizyczny przycisk G20S Pro sprawdzić w odbiorze na UM760. Wyniki i logi zapisać w planie ticketu implementacyjnego.
- Oddzielny proces Raw Input klawiatury działający stale, inna korelacja źródła, `RIDEV_NOLEGACY` i `WM_APPCOMMAND` nie są przyjętymi rozwiązaniami: spike ich nie zweryfikował jako całości. Wiersz `source: remote` z `input.json` nie rozpozna zwykłych klawiszy pilota po ich sygnaturze podczas normalnej pracy; scalone mapowanie `kind` po VK może nadal dawać właściwe Actions. Jeśli produkt będzie wymagał `source: remote` także dla tych klawiszy, osobny ticket ma najpierw dowieść kanału identyfikacji i kolejności zdarzeń bez ponownego wyciszenia hooka; do tego czasu jawny fallback `keyboard` jest kosztem decyzji.
- Po dostarczeniu zmiany fizyczny G20S Pro, `VK_BROWSER_HOME`, brak nowego okna przeglądarki, `source` Home/Back i zwykłych klawiszy oraz S10 16/16 sprawdza użytkownik w odbiorze **całej** `epic-input` na UM760 przez `fp-acceptance`. Wynik wejścia syntetycznego nie jest tym odbiorem.

### AD-9: Jedna klawiatura ekranowa w MediaStation

- **Binds:** OSK, InputHub, BrowserHost, PageRuntime, Shell UI, Orchestrator
- **Prevents:** dwie implementacje klawiatury; kradzież fokusu z pola tekstowego; wyciek wpisywanego tekstu; tekst płynący przez kolejkę Orchestratora
- **Rule:**
  - OSK to okno nakładki MediaStation (topmost, `WS_EX_NOACTIVATE`), jedno dla wszystkich aplikacji. Fokus zostaje w aplikacji docelowej.
  - O pokazaniu decyduje Orchestrator, wysyłając `ShowOsk{ target }` i `HideOsk`. Pokazanie przełącza tryb na `osk`, a Back, Home i `Keyboard` ją zamykają (AD-8). Wyzwalacze:
    - `textFocus{active:true}` aktywnej aplikacji webowej (automatycznie, AD-7);
    - Action `Keyboard` w `app` + `web`, gdy pole strony ma `textFocus`, oraz zawsze w `app` + `moonlight` / `native`;
    - Action `Keyboard` w `shell`, gdy Shell UI zgłosił Intent `textFocus{active}` (bez treści pola). W MVP Shell nie ma pól tekstowych.
  - `target` wskazuje drogę wpisywania (`TextSink`):
    - `web(appId)`: BrowserHost, CDP `Input.insertText`;
    - `foreground`: `Platform/Input`, `SendInput` z `KEYEVENTF_UNICODE` do okna na pierwszym planie (Plex, UI Moonlighta, pole Shell). Wstrzyknięcia mają znacznik w `dwExtraInfo`, więc hook je ignoruje (AD-8).
  - OSK wysyła znaki bezpośrednio do `TextSink` z `target`, od razu i bez bufora. To jedyny kanał, który omija kolejkę Orchestratora: tekst nie trafia do logów, Intents, Events ani view-modelu.
  - Pokazanie i schowanie OSK nad aplikacją webową host ogłasza stronie komunikatem `osk{active}` (AD-7). Przy `active:true` PageRuntime przełącza pole docelowe na styl `input-active` (DESIGN.md) i nie rysuje własnego fokusu. Pole aplikacji natywnej zachowuje własny styl, a jedyny fokus MediaStation stoi na klawiszu OSK.
  - **Co zostaje dla epic-osk [story 7.20].** Strona ma już `textFocus` i handler `osk` (AD-7), a Core `PageOsk` i `Orchestrator.HasTextFocus(appId)`. Bez Commandu `SendPageOsk`, portu i wysyłki, bo nie ma jeszcze kto ich użyć: `ShowOsk`, `HideOsk`, okno OSK, tryb `osk` i bramka `Keyboard` należą do epic-osk (DW-17). `HasTextFocus` jest dziś czytane tylko przez testy. Nowy dokument w trakcie otwartej OSK startuje bez zawieszenia i nic nie wysyła `osk` ponownie, więc epic-osk musi wysłać `osk{active:true}` jeszcze raz przy `PageSessionReady`, dopóki OSK jest otwarta.
  - OSK konsumuje OK według fazy: `press` wstawia znak, a `long` otwiera rząd polskich wariantów bez wstawiania litery bazowej (AD-8).
  - Pointer w `osk` przenosi fokus OSK na klawisz pod kursorem, a OK albo klik zatwierdza (AD-8).
  - Fallback, jeśli nakładka nad pełnoekranowym Edge zawiedzie: dla webu OSK rysowana przez PageRuntime, z tym samym trybem `osk` i tymi samymi Actions. Dla aplikacji natywnych fallbacku nie ma: jeśli nakładka nie działa nad pełnoekranową aplikacją, rozwiązaniem jest jej tryb okna bez ramki z `apps.json`.

### AD-10: Cykl życia aplikacji i odporność

- **Binds:** Orchestrator, AppHosts, SystemEvents, `--supervise`
- **Prevents:** zabijanie żywej przeglądarki po restarcie MediaStation; martwy kafelek po wybudzeniu; niespójne stany; pilot martwy bez komunikatu przy kafelku wyglądającym normalnie
- **Rule:**
  - Stany per aplikacja: `NotRunning → Starting → Foreground ⇄ Background → Stopping → NotRunning`. Do `Failed` prowadzą timeout, zakończenie procesu, utrata CDP bez możliwości reconnectu albo dokument bez mostu po reloadzie (reguła o dokumencie podmienionym niżej).
  - Wyjście z `Failed` tylko przez `AppMenu` (zamknij / uruchom ponownie). Na kafelku `Failed` AppMenu otwiera także zwykłe OK, z fokusem na „Uruchom ponownie” (AD-8).
  - Gdy w `Failed` przechodzi aplikacja na pierwszym planie, Orchestrator sam przechodzi na ekran główny (tryb `shell`) i wysyła `focusRequest` na kafelek tej aplikacji (AD-16).
  - Aplikacje startują leniwie, dopiero po wybraniu kafelka.
  - **Adopcja sierot przy starcie:** Orchestrator wysyła `ProbeExisting` do każdego hosta.
    - Jeśli na `cdpPort` aplikacji odpowiada przeglądarka z jej profilem (albo żyje proces Moonlighta), host się podpina i raportuje `AppWindowAttached`.
    - Adoptowana aplikacja ląduje w `Background`, a na wierzchu jest ekran główny.
  - **Wybudzenie z Modern Standby:** Orchestrator przechodzi na ekran główny, wysyła `focusRequest{default}` (AD-16) i `RenewSession` do BrowserHost (CDP + `addBinding`). Aplikacja `web` z pierwszego planu dostaje od razu termin `pauseConfirmMs`, `ShowShell` i routing (AD-5), a `pause` czeka na gotowość sesji. Na ekranie profili driver tylko fokusuje ostatnio używany profil, a wybiera użytkownik (AD-6) [ADOPTED].
  - **Gotowość sesji [story 7.17, DW-69]:** BrowserHost wysyła Event `PageSessionReady` po reconnekcie do tego samego dokumentu, po każdym przyjętym `hello`, także ze zwykłej nawigacji, i po udanej adopcji CDP. Zwykła nawigacja też się liczy, bo `pause` z Home mogło trafić w stary dokument tuż przed zatwierdzeniem nowego, a nowy rusza sam. Reguła Orchestratora jest jedna: `Background` dostaje `pause`, inne stany nic. Wybudzenie nie rozróżnia więc wyników `RenewSession` (także `reconnecting`, gdy socket padł przy uśpieniu), a przerwa CDP w czasie Home domyka się po reconnekcie. Powtórny `pause` na pauzie niczego nie zmienia. Reload daje dokładnie jeden Event, z `hello` nowego dokumentu. Bez `hello` nie ma Eventu i jest `CdpLost` jak dotąd, a koperta z innym major `v` to nie gotowość.
  - **Zerwane CDP przy żywym procesie:** reconnect z backoffem, bez UI. W tym czasie `action` do strony są odrzucane, a nie buforowane. Home działa. Po `cdpReconnectTimeout` (`settings.json`) aplikacja przechodzi w `Failed`.
  - **Dokument podmieniony w trakcie przerwy CDP [decyzja 2026-10-30, DW-56, użytkownik wybrał cichy reload]:** init script ginie z sesją CDP, więc dokument, który główna ramka załadowała w przerwie, nie ma PageRuntime i nie odzywa się aż do następnej nawigacji. Dotyczy każdego reconnectu: po zerwaniu i po `RenewSession`.
    - **Wykrycie:** BrowserHost pamięta `loaderId` dokumentu głównej ramki z `Page.frameNavigated`. Po zainstalowaniu bindingu i skryptu na nowej sesji czyta `Page.getFrameTree` i porównuje `loaderId`. Kolejność jest wiążąca: dokument załadowany po rejestracji skryptu ma PageRuntime, a wcześniejszy pokaże inny `loaderId`. Błąd odczytu na reconnekcie to nieudana próba. Nie wolno porównywać URL-i, bo `history.pushState` SPA zmienia URL bez zmiany dokumentu.
    - **Ten sam `loaderId`:** nic więcej się nie dzieje. Dokument sprzed przerwy ma PageRuntime, a jego binding działa na nowej sesji (sonda; dowód na Netfliksie i po resecie gniazda to DW-55).
    - **Inny `loaderId`:** jeden `Page.reload` (AD-1), bez UI i także w `Background`. Skrypt z nowej sesji uruchamia PageRuntime w nowym dokumencie.
    - **Po reloadzie:** BrowserHost czeka na `hello` najwyżej `cdpReconnectTimeout`, liczone od reloadu. Brak `hello` albo błąd `Page.reload` daje wpis w logu, a `CdpLost`, czyli `Failed` i J4, w obu przypadkach dopiero na końcu tego terminu; `hello`, które przyjdzie mimo błędu reloadu, nie jest awarią. Stop, wyjście procesu, kolejne zerwanie, Renew i `PageVersionRejected` kończą to czekanie bez `CdpLost`; o kolejnym zerwaniu i po Renew rozstrzyga następny reconnect. `hello` potwierdza most, nie treść: strona błędu sieci też go wysyła (sonda), a utrata sieci jest poza MVP.
    - **Bez watchdoga `hello` po samym reconnecie:** dokument sprzed przerwy nie wysyła drugiego `hello` (AD-7), więc taki watchdog zamieniłby każdy udany reconnect w `Failed`.
    - **Adopcja [pytanie stroną: decyzja 2026-10-31, spike wpis 4 epic-netflix-dpad]:** zapisuje `loaderId` jako odniesienie, bez porównania. Po instalacji bindingu i skryptu pyta stronę transportem AD-7, kopertą `type: probe` (AD-7, „Transport”). Tylko `null` (dokument bez PageRuntime) daje jeden `Page.reload` (AD-1), także w `Background`, a dalej działa punkt „Po reloadzie”. Wynik dostarczenia z listy AD-7 to dokument ze skryptem. Błąd CDP i `exceptionDetails` nie są dowodem i nie dają reloadu, tak samo jak brak odpowiedzi przy zajętym wątku strony. Krok `pause` adopcji [story 7.17]: pytania stroną nie ma (DW-72), więc adopcja `web` daje od razu termin `pauseConfirmMs` i `ShowShell`, a `pause` idzie po `PageSessionReady`, czyli po instalacji sesji; wynik albo termin daje `mute` i `minimize`, termin przed gotowością to `sessionPending` (AD-14), a późniejsza gotowość i tak daje `pause`. `CdpLost` w czekaniu daje `mute`, `minimize` i `Failed`. Po zbudowaniu pytanie czeka na wynik najwyżej `pauseConfirmMs` (AD-14): `pause` idzie po rozstrzygnięciu pytania, a po tym terminie bez rozstrzygnięcia. Przy `null`, także spóźnionym, jest ten jeden reload, a `pause` idzie po `hello`: `pause` w dokumencie bez PageRuntime dostaje `null`, a reload w `Background` wznawia odcinek (DW-67, DW-69). Pytanie i `pause` mają jeden termin `pauseConfirmMs`, liczony od pytania, więc `mute` i `minimize` (AD-5) idą najpóźniej po nim, a przy `null` od razu, przed reloadem, i nie czekają na `hello`. Dowód na Netfliksie: zdrowy dokument daje `handled`, dokument bez PageRuntime `null`, a po reloadzie jest `hello` i `handled`; `evaluate` w trakcie nawigacji nie dał `null` w 30 próbach na 10 nawigacjach (po 3 próby na nawigację, a sonda nie zapisuje, który dokument odpowiedział; tylko `/browse`, tylko okno widoczne; `/watch` i `Background` niezmierzone; sesja sondy instalowała się przed nawigacją, więc pytanie przy nawigacji trwającej już w chwili instalacji też jest niezmierzone; `probes/transport-results-netflix.json`, ran on UM760, Edge 156.0.4314.50). Reguła czeka na wdrożenie: kod nadal tylko zapisuje `loaderId`, a do tego czasu zostaje dotychczasowe ryzyko (okno to czas restartu, ratunek to AppMenu). Błąd odczytu przy adopcji daje tylko wpis `frameTreeUnread` i sesję bez odniesienia. Odczyt bez odpowiedzi w terminie setupu idzie ścieżką `setupFailed`, jak zawieszona instalacja, czyli `CdpLost`.
    - **Wyjątek od AD-5, tylko dla tego reloadu z DW-56, a nie dla `reloadPaused` przy `page-error` (AD-6) [story 7.18]:** reload na `/watch` na pierwszym planie może wznowić odtwarzanie bez OK, bo strona i tak nie reagowała na pilota. W `Background` okno jest `hidden`, ale reguła AD-1 o braku startu w `hidden` nie obejmuje reloadu: po reloadzie w oknie zminimalizowanym, z pauzą ustawioną sondą, odcinek wznowił się bez OK, a pozycja cofnęła się o ok. 30 s, czyli o czas odtwarzania na tej stronie (sonda, ran on UM760, Edge 156.0.4314.50, jeden tytuł: `probes/dw56-netflix-reload-probe.mjs`, wynik w planie story 7.3). Reguła audio ma wtedy wyciszać drzewo (AD-5), ale ten pomiar jej nie sprawdził, bo sonda działała z `--mute-audio`. To dwa ważne przebiegi na kopii profilu, a ocena wyjątku na pierwszym planie należy do odbioru epic-netflix-dpad. **Zawężenie [story 7.17, DW-67]:** w `Background` wyjątek już nie obowiązuje: po `hello` dokumentu z reloadu idzie `PageSessionReady` i `pause` z trzymaniem, więc odcinek stoi do OK, także po końcu 30 s trzymania: ostatnie 5 s z 45 s po `hello` to same próbki na pauzie przy stałym `t` (`tools/check-netflix-pause.ps1`, ran on UM760, Edge 156). Wybudzenie jest w tym pomiarze syntetyczne, a prawdziwe uśpienie należy do odbioru epiki. Wideo może ruszyć na chwilę, zanim trzymanie je zatrzyma: w pomiarze 2 próbki co 0,5 s, przy wyciszonym drzewie, bo timer ukrytego okna jest dławiony.
  - **Zamknięcie przeglądarki:** `prepareClose` → `closeReady` (AD-7) → zamknięcie [ADOPTED]. **[story 7.19]:** `Stopping` zaczyna się od razu w chwili decyzji, a `StopApp` wychodzi po pierwszym z wyników: `closeReady`, nieudane dostarczenie, `CdpLost` albo termin 3 s (AD-14). Strona nie opóźnia shella ani Home. `GracefulCloseTimeout` i `KillExitTimeout` hosta liczą się dopiero od `StopApp`.
  - **Moonlight:** `quit` z limitem 30 s, potem MediaStation sama zamyka klienta [ADOPTED].
  - **Restart MediaStation po awarii** robi `--supervise` (AD-2). Stan sesji nie jest trwały: po restarcie start od ekranu głównego z `focusRequest{default}`, plus adopcja.

### AD-11: Rejestr aplikacji i konfiguracja w danych

- **Binds:** Config, AppHosts, Shell UI, Shell host (`ShellWindow`), Store, logi
- **Prevents:** tabela „serwis → przeglądarka” w kodzie; rozjechane identyfikatory aplikacji; kolizje portów; dwa schematy jednego pliku; plik z `config/icons/` wykonany w origin shella i przepuszczony przez guard mostu
- **Rule:**
  - Konfiguracja to trzy pliki w `config/`. Ich schematy to rekordy w Core, a nieznane pola są odrzucane.
    - `apps.json` zawiera wpisy `{ id, type: web|moonlight|native, category: video|audio|game, title, icon, back, pointer, … }`:
      - `title` i `icon` są wymagane; walidacja odrzuca wartość pustą albo złożoną z samych spacji. `icon` to sama nazwa pliku w `config/icons/` (np. `netflix.png`), bez separatorów ścieżki i bez `..`;
      - brak pliku ikony na dysku nie jest błędem konfiguracji: App sprawdza go przy ładowaniu konfiguracji, loguje `warn` `appIconMissing{ appId, icon }` i podaje Core wpis z `icon: null`. Core nie dotyka dysku (AD-3), a każdy snapshot (także z `ShellSnapshotFactory`) bierze `icon` z tych samych załadowanych wpisów. Shell przy `null` i przy błędzie ładowania obrazka pokazuje kafelek z samym tytułem;
      - **ikony podaje host drugim mapowaniem virtual host** `icons.mediastation.example` → `config/icons/` (`SetVirtualHostNameToFolderMapping`, `DenyCors`: `<img>` działa, `fetch` nie), w Debug i w Release. Shell składa URL `https://icons.mediastation.example/<encodeURIComponent(icon)>`. Origin ikon nie jest origin shella: most odrzuca z niego wiadomości, a nawigacja na niego jest blokowana (AD-16). Plików z `config/icons/` nie wolno podawać w origin shella;
      - `category` wyznacza zakładkę ekranu głównego, a kolejność wpisów w pliku jest kolejnością kafelków w zakładce. Zakładka bez wpisów (w MVP `audio`) pokazuje empty state;
      - domyślne polityki: `web` → Back przez stronę (AD-7), `pointer: blocked` (podpowiedź kursora, bez połykania, AD-8); `moonlight` → `back: key:Escape`, `pointer: allowed`; `native` → `back: home`, `pointer: allowed`;
      - `web`: `{ service, browser: edge|chrome, cdpPort }`, czyli tabela „serwis → przeglądarka” żyje tutaj;
      - `moonlight`: `{ host, app }`;
      - `native`: `{ exe, args }`.
    - `input.json` zawiera mapowanie wejścia.
    - `settings.json` zawiera wartości polityk, m.in. `ratingPendingDays` (domyślnie 7), `cdpReconnectTimeout` (domyślnie 30 s), `foregroundSettleMs` (domyślnie 300, zakres 100–2000, AD-15), `pauseConfirmMs` (domyślnie 500, zakres 100–2000, AD-14), `windowResultTimeout` (domyślnie 5 s, zakres 1–600, AD-15) i pozostałe timeouty.
  - `appId` to jedyny identyfikator aplikacji w całym systemie: profil `profiles\<appId>`, logi, stan.
  - `cdpPort` mieści się w zakresie 9220–9239 i jest unikalny.
  - Walidacja przy starcie. Błąd konfiguracji daje czytelny ekran błędu w shellu, a nie crash.

### AD-12: Trwały stan „Do oceny”

- **Binds:** Orchestrator, RatingPolicy, Store, ServiceDriver, Shell UI
- **Prevents:** dwóch writerów; duplikaty kart; fałszywe karty w trakcie sezonu; utrata „raz na zawsze” po „Pomiń”
- **Rule:**
  - Driver dostarcza fakty (`playback`, AD-7) i **musi** podawać `seriesId`, gdy da się go ustalić. Przy `kind: episode` pole `title` niesie tytuł serialu, nie odcinka. Decyduje `RatingPolicy` w Core:
    - film trafia do kolejki, gdy `position/duration ≥ 0.9`;
    - serial trafia, gdy `lastInSeason == true` i odcinek osiągnie `≥ 0.9`;
    - `lastInSeason == null` → rekord `pending`. Karta pojawia się po `ratingPendingDays` dniach bez kolejnego odcinka ≥ 0.9. Sprawdzenie odbywa się przy starcie i raz na dobę (AD-14).
  - Klucz `<service>:<kind>:<id>` (`kind` = `film|series`) liczy i normalizuje **wyłącznie** `RatingPolicy`. Dla filmu `id` = `videoId`, dla serialu `seriesId`, a gdy go brak, znormalizowany tytuł. Klucz ustala się przy pierwszym zapisie rekordu i nigdy się nie zmienia.
  - Tożsamość serialu:
    - rekord serialu trzyma `seriesId` (albo `null`), surowy `title` (do karty i QR) i `titleNorm`. `titleNorm` liczy jedna funkcja normalizacji w Core. Zmiana tej funkcji podnosi `schemaVersion` dokumentu, a migracja przelicza `titleNorm` bez zmiany kluczy;
    - `RatingPolicy` dopasowuje fakt do rekordów tego samego `service`, we wszystkich statusach. Fakt z `seriesId` S pasuje do rekordów z `seriesId` S oraz do rekordów bez `seriesId` z tym samym `titleNorm`. Fakt bez `seriesId` pasuje do rekordów z tym samym `titleNorm`. Tytuł nigdy nie łączy faktu i rekordu o znanych, różnych `seriesId`;
    - zbiór dopasowanych rekordów obejmuje też wszystkie rekordy o tym samym `seriesId` co którykolwiek z nich. Dopasowanie po tytule uzupełnia w rekordzie `seriesId`;
    - dopasowane rekordy to jeden serial. Reset `pending` („kolejny odcinek”) i zmiana statusu dotyczą każdego z nich. Status serialu to najdalszy status w zbiorze (`pending` < `queued` < `rated`|`skipped`), a kartę pokazuje tylko najstarszy rekord.
  - Zaakceptowane ryzyka: duplikat przy różnych językach profilu, dopóki żaden fakt nie połączy rekordów przez `seriesId`; scalenie dwóch różnych seriali o tym samym `titleNorm`, gdy `seriesId` któregoś z nich jest nieznane.
  - Rekordy mają `status: pending|queued|rated|skipped` i **nigdy nie są usuwane**. Klucz trafia do kolejki raz na zawsze.
  - Orchestrator buforuje fakty `playback` do `StoreLoaded` i dopiero potem przekazuje je do `RatingPolicy`.
  - Store to tylko persystencja:
    - przy starcie emituje `StoreLoaded`;
    - potem przyjmuje wyłącznie komendę `Persist` z całym dokumentem: `data/rating-queue.json` z `schemaVersion`, zapis atomowy (temp + replace);
    - wykonuje `Persist` w kolejności otrzymania, więc na dysku zostaje najnowszy dokument.
  - MediaStation nie przechowuje żadnego konta Filmwebu.
  - Karta niesie QR z URL-em wyszukiwarki filmweb.pl z tytułem, budowanym lokalnie: minimalny URL, bez zewnętrznego skracacza, ECC L. Dokładny format URL-a ustala story.
  - Akcje karty: „Ocenione” → `rated`, „Pomiń” → `skipped`. W MVP bez undo; undo jest deferred i sprowadza się do zmiany `status`.

### AD-13: Envelope operacyjny

- **Binds:** build, deploy, środowiska, testy, logi, smoke, bezpieczeństwo, BrowserHost, Orchestrator (`ErrorCode` w Core)
- **Prevents:** wymóg pełnego wydania przy poprawce drivera; harness rozjechany z produktem; logowanie wpisywanego tekstu; niezauważona aktualizacja przeglądarki
- **Rule:**
  - **Build:**
    - `global.json` przypina SDK 10.0.4xx (`rollForward: latestFeature`);
    - build web (Node 24 LTS, npm) działa jako target MSBuild przed `dotnet publish` self-contained win-x64;
    - page bundle trafia jako pliki do `page/` katalogu wersji;
    - **release:** tag `v<semver>` uruchamia `.github/workflows/release.yml` na runnerze Windows: `dotnet test`, testy web, `dotnet publish` self-contained win-x64 z `Version` z tagu, zip `MediaStation-<wersja>-win-x64.zip` i plik `.sha256`, publikacja jako GitHub Release. To jedyny CI w projekcie.
  - **Deploy:**
    - `tools/install.ps1` (pierwsza instalacja) rozpakowuje paczkę release'u do `%LOCALAPPDATA%\Programs\MediaStation\<wersja>\`;
    - rejestruje zadanie Task Scheduler „at logon” (tylko zalogowany użytkownik), które uruchamia `<wersja>\MediaStation.exe --supervise`;
    - kolejne aktualizacje idą z ekranu głównego (AD-17). Skrypt zostaje do pierwszej instalacji i naprawy.
  - **Podział z autorem:** autologowanie, ukrycie pulpitu i polityka Windows Update są poza produktem.
  - **Środowiska:** Debug ładuje shell z Vite dev servera w WebView2, a Release z plików lokalnych. Jedna maszyna docelowa (UM760). Maszyna deweloperska służy do buildu i testów bez Netflixa.
  - **Hotfix drivera:** page bundle jest czytany z dysku przy każdym wstrzyknięciu. Hotfix = podmiana pliku w `page/` bieżącej wersji + „uruchom ponownie” z pilota. Następna aktualizacja go nadpisuje, więc poprawka musi trafić też do repo.
  - **Testy:**
    - Core: xunit (polityki i Orchestrator na fake'ach portów z `FakeTimeProvider`), plus źródła App bez WPF i Win32 linkowane do `MediaStation.Core.Tests` (Consistency Conventions);
    - web: Vitest to jedyny runner testów web, jedno `npm test` w `web/` dla `web/shell` i page bundle (drivery na zapisanych fixture'ach DOM Netflixa, CAP-8). Testy `web/shell` sprawdzają czystą logikę bez DOM (model fokusu, zakładki, wyzwalacze AppMenu, mapowanie stanu na chip i linię kafelka) na snapshotach testowych, więc Shell trzyma tę logikę poza komponentami React. Testy page bundle na fixture'ach biegną w jsdom, wybieranym komentarzem `// @vitest-environment jsdom` w pliku testu, a środowiskiem domyślnym zostaje node. Shell dalej nie ma DOM ani Testing Library. Każdy plik `web/page/drivers/<service>/fixtures/*.html` przechodzi test strażnika z listą dozwolonej treści i zamkniętymi zbiorami wartości atrybutów budowy, także `data-uia`. Fixture'y powstają z realnych zrzutów: `tools/netflix-dump-screens.mjs` zapisuje surowy zrzut poza repo, w `%LOCALAPPDATA%\MediaStation\logs\fixture-dump-<ts>`, a do repo trafia tylko wynik `web/scripts/sanitize-fixture.mjs`, który buduje nowy dokument z listy dozwolonej. `limit.html` i `error.html` są odtworzone ręcznie i oznaczone w pliku: `limit` nie da się wywołać bez nadzoru, a prawdziwe strony `error` da się, ale oczyszczanie usuwa klasy, po których driver rozpoznaje widok błędu;
    - zgodność kontraktów zapewniają typy generowane (AD-16).
  - **Logi:**
    - JSON Lines, UTC, rotacja dzienna, w `%LOCALAPPDATA%\MediaStation\logs`;
    - zdarzenia strony trafiają do tego samego logu z polem `src`;
    - InputHub loguje tylko Actions;
    - surowe kody (VK, usage HID) loguje wyłącznie tryb `--calibrate-input`, i tylko dla klawiszy możliwych z pilota; wyzwalacz `hid` w normalnej pracy loguje jedynie Action `keyboard` z `source: remote`, bez usage;
    - tekst z OSK nigdy nie jest logowany.
  - **Smoke:**
    - `MediaStation.exe --smoke <appId>` wymaga zatrzymanej instancji głównej (mutex, AD-2);
    - używa prawdziwego BrowserHost i drivera: start, `hello`, profil, odtworzenie ≥ 1080p bez błędu DRM, pauza, reguła Back;
    - zwraca raport i kod wyjścia.
  - **Aktualizacja przeglądarki i dostępność CDP:**
    - przed każdym startem przeglądarki (nie przy adopcji) BrowserHost odczytuje wersję przeglądarki ze źródła poza CDP i ją loguje. Poprzednią wersję czyta z `profiles\<appId>\`, nie z `data/` ani `config/`. Różnica daje wpis w logu (nie Event Core) `BrowserVersionChanged{ appId, from, to }`. Źródła (spike 6.1, UM760): bieżąca wersja to `FileVersion` pliku `msedge.exe` / `chrome.exe` użytego do startu (po rozwiązaniu ścieżki, tej samej co do uruchomienia), a poprzednia to plik `Last Version` w katalogu głównym `user-data-dir` (`profiles\<appId>\Last Version`, jedna linia tekstu, zapisywana przy każdym starcie przeglądarki, więc BrowserHost czyta ją przed startem). Brak, pusty albo niesparsowany plik (oraz nieczytelna wersja binarki) oznacza brak wersji do porównania: log z `unknown` i bez zdarzenia. Obie wersje porównujemy po sparsowaniu do `System.Version`, nie jako tekst. Profile nieuruchomione od aktualizacji Edge zachowały `155.0.4283.45`, gdy binarka miała `156.0.4314.42`. Rejestr `BLBeacon` i nazwa katalogu wersji w `Application\` dają to samo, ale nie są potrzebne;
    - przed startem BrowserHost sprawdza, czy `cdpPort` jest wolny i czy żaden proces nie używa `profiles\<appId>`. Jeśli nie, odpowiada `CommandFailed` z `PortInUse` albo `ProfileInUse` i niczego nie uruchamia;
    - `AppWindowAttached` (AD-15) nie czeka na CDP, więc żywa przeglądarka bez CDP jest wyciszana i minimalizowana jak każda nieaktywna aplikacja (AD-5);
    - BrowserHost czeka na port CDP najwyżej `cdpConnectTimeout` (`settings.json`, krótszy niż timeout `Starting`; walidacja przy starcie). Gdy uruchomiony proces (`rootPid`) żyje, a port nie przyjął połączenia, BrowserHost odpowiada `CommandFailed{ cmdId, errorCode: CdpUnavailable }`, odróżnialnym od timeoutu startu i od `ProcessExited`. Wpis w logu niesie wersję przeglądarki. Timeout `Starting` w Orchestratorze (AD-14) zostaje zabezpieczeniem. Kafelek pokazuje zwykły `Failed`;
    - `Browser.getVersion` przy podpięciu potwierdza wersję odczytaną przed startem;
    - po `BrowserVersionChanged` albo `Failed` autor uruchamia smoke. Smoke zgłasza osobnymi kodami wyjścia `CdpUnavailable` (trigger planu C, AD-1) oraz `PortInUse` / `ProfileInUse`. Smoke nie przechodzi, gdy `Browser.getVersion` różni się od wersji odczytanej przed startem.
  - **Port CDP** tylko na loopbacku. Ryzyko przejęcia profilu przez lokalny proces jest zaakceptowane.

### AD-14: Przejścia, korelacja i czas w Core

- **Binds:** Orchestrator, wszyscy wykonawcy
- **Prevents:** zablokowany Home przez `await` w pętli Orchestratora; spóźniony wynik nadpisujący nowszą decyzję (Home w trakcie `Starting`, wybudzenie w trakcie przełączania); timery bez właściciela
- **Rule:**
  - Commands są fire-and-forget. Orchestrator nigdy nie czeka (`await`) w handlerze i nie wykonuje blokujących wywołań Win32 na swoim wątku.
  - Każde przełączenie ma `transitionId`, a nowsza decyzja zastępuje poprzednią. Wyniki ze starego `transitionId` są ignorowane, a gdy trzeba, Orchestrator wysyła komendy kompensujące (np. `minimize` dla aplikacji, która dokończyła start po Home).
  - Hosty nigdy same nie przywracają okna ani nie przenoszą go na wierzch, także po starcie.
  - Czas wchodzi do Core wyłącznie przez `TimeProvider`. Każdy timeout (Back, `Starting`, potwierdzenie `pause`, `prepareClose`, dobowe sprawdzenie `pending`, ustalenie foreground z AD-15) to `TimerElapsed`, zaplanowany przez Orchestrator.
  - **Potwierdzenie `pause` [decyzja 2026-10-31, spike wpis 4 epic-netflix-dpad]:** `pauseConfirmMs` w `settings.json`, domyślnie **500 ms**. Wartość domyślna to najmniejsza z wartości 500, 1000 i 2000 ms, która jest ≥ 3 × największy `replyMs` serii na Netfliksie z zapisanym `replyMs`: największy to 2,82 ms, a 3 × 2,82 ms = 8,46 ms (sama odpowiedź `pause` najwyżej 2,22 ms, a po 6 min 15 s grania w ukryciu 0,71 ms, już po odczytach sondy z AD-1; `probes/transport-results-netflix.json`, ran on UM760, Edge 156.0.4314.50). Poza tym maksimum są pingi w nawigacji, które nie czekają na odpowiedź, odpowiedź po reloadzie w `documentWithoutRuntime` i seria T2 po reconnekcie, bo nie mają `replyMs`. Pomiar dotyczy bezczynnego wątku strony. `mute` i `minimize` (AD-5) idą po pierwszym z wyników:
    - `pauseResult { paused: true }`: kolejny krok;
    - `pauseResult { paused: false }`: kolejny krok i wpis w logu;
    - błąd CDP, `exceptionDetails`, `null` albo wynik dostarczenia inny niż `handled` (AD-7): kolejny krok od razu i wpis w logu;
    - `TimerElapsed`: kolejny krok i wpis w logu.
    - Po pierwszym wyniku potwierdzenie tego `transitionId` jest zamknięte, więc spóźniony `pauseResult` nic nie zmienia (`staleAnswer`), a strona i tak wykonuje `pause`, gdy jej wątek się zwolni: strona zajęta przez 2 s przy Home zatrzymała wideo po zwolnieniu wątku (`tools/check-netflix-pause.ps1`, ran on UM760, Edge 156).
    - **Gotowość sesji [story 7.17]:** przy wybudzeniu i adopcji termin biegnie od decyzji, a `pause` czeka na `PageSessionReady` (AD-10). Termin przed gotowością daje kolejny krok i `sessionPending`; późna gotowość i tak daje `pause`, bez nowego terminu, a jego wynik to `staleAnswer`. Gotowość w trakcie czekania przejmuje korelację, bo wcześniejsze `pause` mogło trafić w dokument sprzed przerwy. `PageSessionReady` idzie po reconnekcie do tego samego dokumentu, po każdym przyjętym `hello` i po adopcji (AD-10).
    - **Blokada oceny [story 7.17]:** czekające opuszczenie blokuje ocenę foreground jak komenda okienna bez wyniku (AD-15), bo okno aplikacji jeszcze nie zeszło; po końcu czekania idzie świeży `ReportForeground`, więc okno nie wraca jako „przełączenie”.
    - **Kontrakt [story 7.17]:** krok `pause` to `SendPagePause(cmdId, appId)` i `ScheduleTimer` na `pauseConfirmMs`. Host loguje `pagePauseDelivered` albo `pagePauseDropped {reason}` i wtedy wysyła Event `PagePauseDropped(appId, cmdId, reason)`, a na odpowiedź strony `pagePauseResult` i Event `PagePauseAnswered(appId, cmdId, paused, position)`. Inaczej niż przy Back, gdzie nieudane dostarczenie nie skraca terminu, odrzucenie `pause` kończy czekanie od razu, bo odpowiedź już nie przyjdzie.
    - **Powrót w czekaniu [story 7.17]:** reszta opuszczenia i aktywacja tego samego okna idą w jednej partii, a `ShowWindowAsync` tylko wysyła minimalizację do wątku okna, więc `WindowCommandExecutor` czeka z aktywacją, aż okno będzie `iconic`, najwyżej 10 × 50 ms. Bez tego okno zostawało schowane w 20 na 20 prób (ran on UM760).
    - **Ślad:** wpis `pauseResolved { appId, cmdId, outcome, reason? }` przed wykonaniem `mute` i `minimize`, z `outcome` `paused`, `notPaused`, `dropped`, `timeout`, `staleAnswer`, `sessionPending`; `notPaused`, `dropped` i `timeout` to `warn`, reszta `info`.
    - Żaden wynik nie blokuje Home.
  - **Termin `prepareClose` [story 7.19]:** `web` przy zamknięciu i restarcie, z `Background` i `Failed`, dostaje w kroku decyzji `unmute`, `SendPagePrepareClose(cmdId, appId)`, `ScheduleTimer` na 3 s (stała Orchestratora, jak `BackPolicy.PageAnswerTimeout`, a nie ustawienie) i timeout `Stopping`, razem ze stanem `Stopping` i snapshotem. `StopApp` powstaje w tym kroku, a jego `cmdId` jest już w korelacji stopu, więc `ProcessExited` i timeout `Stopping` idą dzisiejszą ścieżką; `transitionId` restartu też pochodzi z decyzji, więc Home w czekaniu wygrywa jak dotąd. `moonlight` i `native` dostają `StopApp` w tym samym kroku.
    - **Wyniki:** `PageCloseReady` z czekającym `cmdId` to `StopApp` i `CancelTimer`. `PagePrepareCloseDropped` tak samo, bo odpowiedź już nie przyjdzie, także `noSession` na `Failed`, gdzie proces i tak ginie. `CdpLost` i `PageVersionRejected` w czekaniu wypuszczają stop z powodem `cdpLost`, bez `Failed`. `TimerElapsed` to sam `StopApp`.
    - **Domknięcia:** `ProcessExited` w czekaniu domyka stop bez `StopApp`, z `CancelTimer`. Timeout `Stopping` w czekaniu to `Failed`, `CancelTimer` i brak stopu. Każdy późniejszy wynik to `staleAnswer` bez komend, a późny termin nic nie daje.
    - **Ślad:** wpis `closeResolved { appId, cmdId, outcome, reason? }` przed wykonaniem `StopApp`, z `outcome` `ready`, `dropped`, `timeout`, `staleAnswer`; `dropped` i `timeout` to `warn`, reszta `info`. `ProcessExited` i timeout `Stopping` w czekaniu nie mają tego wpisu, bo mają własne ślady. Stop po terminie kończy wiszące dostarczenie, więc przy zawieszonej stronie idą jeszcze `pagePrepareCloseDropped {sendFailed}` i `closeResolved {staleAnswer}`.
  - Kolejka snapshotów do Shell trzyma tylko najnowszy snapshot (latest-wins), więc zawieszony UI nie blokuje core.

### AD-15: Tożsamość okien i procesów, jeden właściciel foreground

- **Binds:** AppHosts, WindowManager, AudioRouter, Shell, OSK, Orchestrator, InputHub
- **Prevents:** dwa komponenty szukające tego samego okna różnymi metodami; brak korzenia drzewa procesów po adopcji; konkurencyjne `SetForegroundWindow`; pętla, w której echo własnej komendy okiennej uruchamia kolejne przełączenie; miganie stanu na przejściowych oknach Alt+Tab
- **Rule:**
  - AppHost po starcie albo adopcji raportuje `AppWindowAttached{ appId, hwnd, rootPid }`. WindowManager i AudioRouter działają tylko na `hwnd` i `rootPid` podanych w Command.
  - **WindowManager to jedyny kod**, który zmienia widoczność, Z-order i foreground dowolnego okna, w tym shella i OSK.
  - WindowManager raportuje `ForegroundChanged`, także gdy okno na wierzchu zmieni się bez jego udziału, a Orchestrator decyduje, co dalej.
  - **Polityka `ForegroundChanged` [decyzja 2026-10-27, odbiór epiki 5 na UM760, U2/DW-44; zastępuje [ASSUMPTION] „Alt+Tab nie zmienia stanu, wraca się Home” i Decision epiki 5 z 2026-10-26]:**
    - **Kontrakt:** `ForegroundChanged{ hwnd, pid }`. PID procesu okna odczytuje WindowManager w callbacku haka, w chwili zdarzenia, a Orchestrator nie woła Win32, żeby go poznać (AD-14). Po starcie haka WindowManager raz raportuje bieżące okno na wierzchu, więc stan startowy i adopcja też mają obserwację; raport trafia do kolejki pętli, która przyjmuje komunikaty od konstruktora i ma w niej najpierw `OrchestratorStarted`, a adaptery powstają po niej (DW-60). **[DW-61, 2026-11-01]** Obserwacja to `GetForegroundWindow` w chwili callbacku, a `hwnd` zdarzenia tylko przy pustym foreground: zdarzenie to sygnał, a nie treść, bo ostatnim zdarzeniem Alt+Tab bywa przełącznik zadań, choć foreground wskazuje już cel. Pierwsze podniesienie okna pokazanego, gdy jego wątek był w tle, bywa ciche, więc sonda co 500 ms na wątku WindowManagera porównuje foreground z ostatnim raportem haka lub sondy (odpowiedź na `ReportForeground` się nie liczy, więc sonda może ją powtórzyć) i zgłasza różnicę z wpisem `foregroundProbeDetected{ hwnd, pid }`; pusty foreground nie jest dla niej obserwacją. Gdy `SetTimer` się nie uda, zostaje wpis `foregroundReconcileTimerFailed` i sam hook, więc cicha zmiana nie dostaje wtedy oceny. Na bezczynnym wątku WindowManagera i bez blokady oceny cicha zmiana jest oceniona po najwyżej 500 ms plus `foregroundSettleMs`; to nie jest granica ogólna, bo `WM_TIMER` czeka na kolejkę wątku i wykonywane komendy, a ocena jest odroczona według „Kiedy nie oceniać”.
    - **Ustalenie:** każde `ForegroundChanged` jest logowane z właścicielem (`shell` / `app` + `appId` / `foreign`) i (re)startuje timer ustalenia `foregroundSettleMs` (`settings.json`, domyślnie ~300 ms, `TimerElapsed`, AD-14). Ocenia się tylko ostatnią obserwację. Timer restartuje też wynik każdej komendy okiennej (`CommandCompleted` / `CommandFailed`), bo echo z haka WinEvent może przyjść po wyniku. Timer jest związany z `transitionId`: nowe przejście (Home, Intent, przełączenie z zewnątrz) unieważnia oczekującą ocenę.
    - **Kiedy nie oceniać:** gdy jakakolwiek komenda okienna bieżącego `transitionId` nie dostała jeszcze wyniku albo gdy którakolwiek aplikacja jest w `Starting`. Gdy przyczyna minie (wynik ostatniej komendy okiennej, wyjście ze `Starting`, zmiana zbioru okien zarządzanych, upływ `windowResultTimeout`), Orchestrator wysyła `ReportForeground`, a WindowManager odpowiada świeżym `ForegroundChanged`, które startuje ustalenie. Zapisana wcześniej obserwacja nigdy nie jest oceniana, a żadna zmiana nie zostaje bez oceny.
    - **Zgubiony wynik komendy okiennej [DW-49]:** wykonawca zawsze odpowiada (AD-4), ale złamanie tej reguły nie może zablokować oceny na stałe. Gdy ocena czeka na wyniki (jest obserwacja albo prośba o raport), biegnie termin `windowResultTimeout` (`settings.json`, domyślnie 5 s, `TimerElapsed`, AD-14); nowa komenda okienna go restartuje, a brak czekającej oceny anuluje. Po terminie oczekujące komendy są uznane za zgubione i logowane jako `windowResultLost{ cmdIds }`, bez ponawiania komend i bez cofania stanu. Po zgubionej komendzie innej niż `ReportForeground` ocena wraca przez świeży `ReportForeground`, a zablokowana obserwacja przepada. Po zgubionym samym raporcie zachowana obserwacja dostaje nowe ustalenie, bez kolejnego raportu. Zgubiony raport bez czekającej oceny nie daje ani timera, ani komendy, więc powrót do oceny jest ograniczony przez konstrukcję: kolejną próbę może rozpocząć tylko nowa obserwacja.
    - **Echo to no-op:** właściciel zgodny z zamiarem Orchestratora (`shell`, gdy nic nie jest `Foreground`; `app` X, gdy X jest `Foreground`) niczego nie zmienia. Tak echo `ActivateWindow` i `ShowShell` nie wraca jako decyzja. W trybie `osk` zamiarem jest właściciel okna pod OSK (shell albo aplikacja docelowa), bo okno OSK (`WS_EX_NOACTIVATE`) nie staje się foreground.
    - **Nieudane przejście nie jest przełączeniem z zewnątrz:** po `CommandFailed` komendy okiennej bieżącego `transitionId` obserwacja niezgodna z zamiarem, zapisana do tej chwili, trafia tylko do logu (`foregroundTransitionFailed`). Przełączenie z zewnątrz może wywołać dopiero `ForegroundChanged`, które przyjdzie po tej porażce.
    - **Różnica to przełączenie z zewnątrz** z nowym `transitionId` (AD-5), logowane jako `foregroundSwitch{ owner, appId, transitionId }`: `shell` → opuszczenie aplikacji `Foreground`; `app` X w `Background` → aktywacja X. Właściciel `app` w `NotRunning`, `Stopping` albo `Failed` jest tylko logowany.
    - **`foreign` niczego nie zmienia** (tryb, stan, dźwięk), także chwilowe okna: przełącznik Alt+Tab, pulpit, UAC i secure desktop (`hwnd` 0).
  - Orchestrator publikuje do InputHub zbiór okien zarządzanych (`SetManagedWindows`, AD-8) przy każdej zmianie zbioru: `AppWindowAttached` (start i adopcja), zamknięcie albo awaria aplikacji i zmiana okna OSK. Okno shella zapisuje App.

### AD-16: Jedno źródło kontraktów Shell ↔ Core i page ↔ host

- **Binds:** Core, Shell UI (React), ShellBridge, ShellWindow, PageRuntime, BrowserHost, build web
- **Prevents:** ręcznie pisane, rozjechane typy TS i C#; fokus UI zależny od indeksów, które się przesuwają; zdublowana, zaległa albo oceniona na starym snapshotcie Action w Shell; Intent wstrzyknięty z obcej strony albo Command/Event przyjęty od Shell; kontrakty nieodświeżane na maszynie z Application Control
- **Rule:**
  - View-model, Intents, protokół strony i schematy konfiguracji to rekordy w Core.
  - JSON Schema eksportuje `System.Text.Json` (`JsonSchemaExporter`), a typy TS generuje `json-schema-to-typescript` w buildzie web. Ręczna edycja wygenerowanych typów jest zakazana.
  - **Eksport schematów działa w przebiegu testów** (DW-28):
    - eksportuje test w `MediaStation.Core.Tests` z kategorią `SchemaExport` (`ContractJson.ExportSchemas()` do `web/contracts/schema`, zapis tylko przy zmianie, usuwanie nieaktualnych schematów). Nie ma osobnego exe ani dll eksportera: `tools/MediaStation.SchemaExport` znika z repo i z `MediaStation.slnx`. „Osobny” znaczy: poza obrazami, które weryfikacja i tak uruchamia (`dotnet test`);
    - target `BuildWeb` w App buduje `MediaStation.Core.Tests` zadaniem `<MSBuild>` w tym samym przebiegu MSBuild, potem uruchamia `dotnet test … --no-build --no-restore -c $(Configuration) --filter Category=SchemaExport`, a na końcu npm tylko z generowaniem TS i buildem Vite. **`BuildWeb` nigdy nie uruchamia budującego `dotnet build` ani `dotnet test` jako osobnego procesu** (wyścig o `bin/obj` przy buildzie solucji);
    - samodzielne `npm run contracts` (i `npm run build`) w `web/` robi eksport z budowaniem (`dotnet test` z filtrem), a potem generowanie; skrypt eksportu i skrypt generowania są osobne, żeby `BuildWeb` wołał tylko drugi;
    - zero testów pasujących do filtra albo zablokowany host testów kończy build błędem, bez cichego fallbacku na stare typy. Host testów też jest świeżym niepodpisanym exe, a blokada zależy od skrótu pliku, więc to zmniejsza ryzyko, ale go nie usuwa. Podpisywanie i reguły Application Control nie są częścią buildu.
  - Serializacja: camelCase, enumy jako stringi, jawne `null`.
  - Most UI ↔ core to WebView2 `postMessage` z kopertą `{ v, type, payload }`:

    | Kierunek | `type` | `payload` | Dostarczanie |
    | --- | --- | --- | --- |
    | Core → Shell | `snapshot` | pełny view-model z monotonicznym `rev` | latest-wins (AD-14); UI odrzuca snapshot ze starszym `rev` |
    | Core → Shell | `action` | rekord `Action` (AD-8), bez `rev` | poza snapshotem, w kolejności, **najwyżej raz**; tylko w trybie `shell` |
    | Shell → Core | `ready` | `null` | odpowiedź: najnowszy snapshot |
    | Shell → Core | `launchApp`, `restartApp`, `closeApp` | Intent `{ appId }` | do kolejki Orchestratora |

  - **Dostarczanie Core → Shell:** snapshot i `action` idą jedną kolejką FIFO na wątku UI. Przed wysłaniem każdej `action` most wysyła oczekujący snapshot, więc Shell zawsze ocenia Action na stanie z kroku, który ją przekazał, albo nowszym. Most nie buforuje Actions: `action` przed pierwszym `ready`, po nawigacji strony shella albo starsza (wg `tsMono`) niż próg mostu (ok. 1 s, stała w `ShellBridge`) jest odrzucana z wpisem `shellActionDropped`, więc zawieszony UI nie odtwarza po odwieszeniu zaległych strzałek i OK. Logika kolejki i walidacji leży poza typami WebView2, żeby dało się ją linkować do testów (Consistency Conventions).
  - **Kierunek Shell → Core** to jawna lista typów z tabeli (`ready` plus Intents), a nie wyszukanie w `MessageTypes`: do kolejki Orchestratora trafiają wyłącznie rekordy `Intent`. `snapshot`, `action` i każdy inny `type` od Shell, inne `v` albo nieczytelny payload most odrzuca i loguje `bridgeMessageRejected`. Kolejne Intents (np. `InstallUpdate`, AD-17) dopisuje do tej listy epika, która je wprowadza.
  - Typy payloadów obu kierunków w TS pochodzą z `web/contracts/generated` (`Action`, `ShellSnapshot`, Intents); ręcznie napisana jest tylko generyczna koperta `{ v, type, payload }` w `web/shell/src/bridge.ts`.
  - **Bezpieczeństwo mostu:**
    - most przyjmuje wiadomości tylko wtedy, gdy `e.Source` ma origin shella (Release `https://shell.mediastation.example`, Debug origin Vite dev servera); inne odrzuca z `bridgeMessageRejected`;
    - WebView2 anuluje każdą nawigację głównej ramki i ramek poza origin shella (`NavigationStarting`, `FrameNavigationStarting`, wpis `navigationBlocked`) i każde nowe okno (`NewWindowRequested`, wpis `newWindowBlocked`). Anulowanej nawigacji (`OperationCanceled`) nie loguje jako `navigationFailed`;
    - `index.html` shella ma CSP co najmniej `script-src 'self'; img-src 'self' https://icons.mediastation.example; frame-src 'none'; object-src 'none'`. Debug dokłada tylko to, czego wymaga Vite dev server (jego origin i `ws:` dla HMR).
  - View-model aplikacji niesie `{ appId, category, state, title, icon, type: web|moonlight|native }` (`icon` może być `null`, AD-11). Shell z `type` wybiera chip i linię stanu `Background`: `web` → „Wstrzymane”, `moonlight` i `native` → „Wyciszony” (DESIGN.md, Stany kafelka).
  - UI jest właścicielem tylko efemerycznego stanu nawigacji (fokus, scroll, aktywna zakładka, pamięć fokusu per zakładka, otwarte AppMenu z jego `appId` i fokusem), kluczowanego stabilnymi id (`appId`, klucz „Do oceny”, `category`), nigdy indeksami. Ten stan nie wraca do Core; po restarcie UI zaczyna od `focusRequest`.
  - Snapshot niesie `focusRequest { target: default|<appId>, seq }`. UI stosuje każde nowe `seq` dokładnie raz, potem fokus znów należy do UI. `default` = zakładka Video, pierwszy kafelek, a bez kafelków Video pierwszy kafelek pierwszej niepustej zakładki (kolejność Video, Audio, Game; DW-48) (zimny start, restart, wybudzenie). `<appId>` = kafelek tej aplikacji (`Failed` z pierwszego planu, AD-10).
  - View-model niesie `category` każdej aplikacji, więc Shell sam grupuje kafelki w zakładki i liczy wskaźnik „działa w tle” per zakładka.

### AD-17: Aktualizacja z GitHub Releases

- **Binds:** Updater, Orchestrator, Shell UI, `--supervise`, `tools/install.ps1`, `.github/workflows/release.yml`
- **Prevents:** nadpisywanie działającego exe; aktualizacja, która zostawia Elizę przed pulpitem; przycisk, który nic nie robi; ręczne kopiowanie buildów na UM760
- **Rule:**
  - Updater to wykonawca (AD-4). `CheckForUpdate` wysyła Orchestrator przy starcie i raz na dobę (`TimerElapsed`, AD-14). Updater pyta publiczne API `releases/latest` repo z `settings.json` (`update.repo`), bez tokenu, i porównuje semver z własną wersją. Wynik: Event `UpdateAvailable{ version }` albo nic. Błąd sieci trafia tylko do logu.
  - Snapshot niesie `update{ available: bool, version, phase: idle|downloading|applying|failed }`. Shell pokazuje przycisk aktualizacji wyłącznie przy `available:true` (EXPERIENCE.md).
  - Intent `InstallUpdate` → Command `DownloadUpdate` → Updater pobiera zip i `.sha256` do `%LOCALAPPDATA%\MediaStation\staging\`, weryfikuje sumę i rozpakowuje do `Programs\MediaStation\<wersja>\`. Wynik: `UpdateStaged{ version, path }` albo `CommandFailed{ UpdateDownloadFailed | UpdateChecksumMismatch }`.
  - Po `UpdateStaged` Orchestrator wysyła `ApplyUpdate`. Dziecko kończy się kodem wyjścia „zastosuj wersję <path>”, a przeglądarki i Moonlight żyją dalej (adopcja, AD-10).
  - `--supervise` robi **handoff**: przepina akcję zadania Task Scheduler na `<wersja>\MediaStation.exe --supervise`, uruchamia nowego supervisora z flagą `--rollback-to <poprzednia>` i sam się kończy. Działający exe nigdy nie jest nadpisywany, bo każda wersja ma własny katalog.
  - **Gotowość:** dziecko sygnalizuje supervisorowi gotowość (named event) po pierwszym wyrenderowanym snapshotcie ekranu głównego. Jeśli nowa wersja 3 razy z rzędu nie zgłosi gotowości, supervisor robi rollback tym samym handoffem do poprzedniej wersji. Zła wersja nie jest ponownie proponowana.
  - Na dysku zostają bieżąca i poprzednia wersja. Starsze katalogi usuwa supervisor po zgłoszeniu gotowości. `config/`, `data/`, `profiles/` i `logs/` leżą poza katalogami wersji i aktualizacja ich nie rusza.
  - Debug (Vite dev server) nie sprawdza aktualizacji.

## Consistency Conventions

| Concern | Convention |
| --- | --- |
| Nazwy komponentów | Orchestrator, InputHub, WindowManager, AudioRouter, SystemEvents, BrowserHost, MoonlightHost, NativeAppHost, Store, Updater, Shell, OSK, TextSink, PageRuntime, ServiceDriver. Słowo „Adapter” nie oznacza kodu serwisu |
| Komunikaty w Core | `Action` (z wejścia), `Intent` (z UI), `Command` (z Orchestratora, tryb rozkazujący: `MinimizeWindow`), `Event` (fakty, czas przeszły: `ProcessExited`); rekordy C# w `MediaStation.Core` |
| Koperta JSON | `{ v, type, id?, payload }`, `type` w camelCase; ten sam kształt w moście WebView2 i w protokole strony |
| Identyfikatory | `appId` z `apps.json` (kebab-case, np. `netflix`); klucze „Do oceny” `<service>:<kind>:<id>`; `cmdId`, `transitionId` generuje Orchestrator |
| Czas | UTC ISO-8601 w logach i `data/`; `tsMono` (monotoniczny) w Actions; jednostki protokołu strony w sekundach |
| Pliki | `%LOCALAPPDATA%\MediaStation\{config,data,profiles\<appId>,logs}`; każdy plik w `data/` ma `schemaVersion` i zapis atomowy |
| Błędy | `CommandFailed{cmdId, errorCode}` z enumem `ErrorCode` w Core; o stanie `Failed` decyduje Orchestrator |
| Interop Win32 | tylko w `Platform/*`, przez CsWin32; C# i JS ze spike'u to referencja zachowania, nie kod do skopiowania bez przeglądu |
| Testy kodu App | Nie ma osobnego projektu testów App. Źródła `MediaStation.App` bez WPF, WebView2 i Win32 są linkowane (`<Compile Include="…" Link="App\…" />`) do `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj` (23 pliki na 2026-10-26). Logikę, którą chcemy testować, wydziela się z typów WPF/WebView2/Win32 do osobnego pliku (np. walidacja wiadomości `ShellBridge` od `CoreWebView2`) |

## Stack

| Name | Version |
| --- | --- |
| .NET (LTS) | 10.0.13 runtime / SDK 10.0.402 |
| WPF (host okna) | z .NET 10 (`net10.0-windows`) |
| Microsoft.Web.WebView2 | 1.0.4258.31 |
| Microsoft.Windows.CsWin32 | 0.3.363 |
| xunit.v3 | 4.0.2 |
| Node.js (LTS) + npm | 24.22.0 |
| React | 19.3.1 |
| Vite | 8.3.4 |
| TypeScript | 6.0.3 (7.x dopiero, gdy typescript-eslint go obsłuży) |
| esbuild (page bundle IIFE) | 0.28.2 |
| Vitest (jedyny runner testów web: `web/shell` i page bundle, `npm test` w `web/`) | 5.0.5 |
| jsdom (środowisko DOM testów page bundle na fixture'ach, tylko dev) | 30.1.3 |
| json-schema-to-typescript | 16.0.0 |
| Microsoft Edge (Netflix) / Chrome | stable, kanał evergreen (155 w spike'u) |
| Moonlight-qt | 6.2.0 |
| Windows 11 | 26H2, build 26300 |

## Structural Seed

```text
mediastation/
  global.json
  src/
    MediaStation.Core/          # net10.0: Orchestrator, stan, polityki, wszystkie kontrakty; bez Windows
    MediaStation.App/           # net10.0-windows: composition root, --supervise, --smoke, --calibrate-input
      Platform/Input|Window|Audio|System/
      Hosts/Browser|Moonlight|Native/
      Shell/                    # WPF + WebView2, most postMessage, okno OSK
      Store/  Config/  Logging/  Smoke/  Update/
  web/
    contracts/                  # typy TS generowane z JSON Schema Core (nie edytować)
    shell/                      # React + Vite → zasoby Shell
    page/runtime/               # PageRuntime
    page/drivers/netflix/       # ServiceDriver + manifest.json + fixtures/
  tests/MediaStation.Core.Tests/  # xunit Core + linkowane źródła App + eksport schematów (AD-16)
  tools/install.ps1
  .github/workflows/release.yml # release na tagu v<semver> (AD-13, AD-17)
  spike/                        # zamrożona referencja, nie budowana
```

```mermaid
flowchart TB
  subgraph UM760["UM760, Windows 11 (jedna maszyna)"]
    TS["Task Scheduler<br/>at logon"] --> SUP["MediaStation.exe --supervise"]
    SUP --> MS["MediaStation.exe<br/>Core + App + WebView2 shell + OSK"]
    MS -- "CDP ws://127.0.0.1:92xx" --> EDGE["msedge.exe<br/>profiles/netflix"]
    MS -- "CLI stream/quit" --> ML["Moonlight.exe<br/>borderless"]
    MS -- "Process.Start" --> NAT["Plex HTPC / inne"]
    MS --- FS[("LOCALAPPDATA/MediaStation<br/>config, data, logs")]
  end
  ML -- "stream" --> HOST["host Sunshine/Apollo (LAN)"]
  EDGE -- "HTTPS" --> NF["Netflix"]
```

## Zakres MVP → architektura

| Pozycja | Lives in | Governed by |
| --- | --- | --- |
| Ekran główny z zakładkami Video / Audio / Game, pilotem, klawiaturą i gamepadem, bez kursora | Shell UI, InputHub, Config | AD-2, AD-8, AD-11, AD-16 |
| Kilka aplikacji naraz, przełączanie bez zamykania | Orchestrator, AppHosts, WindowManager | AD-3, AD-5, AD-10, AD-14, AD-15 |
| Audio focus | AudioRouter | AD-5, AD-15 |
| Pełna integracja Netflixa | BrowserHost, PageRuntime, driver `netflix` | AD-1, AD-6, AD-7 |
| Klawiatura ekranowa (Netflix automatycznie; Plex, UI Moonlighta i pola shella przyciskiem Klawiatura) | OSK, TextSink, InputHub, PageRuntime | AD-7, AD-8, AD-9 |
| Aktualizacja z ekranu głównego (GitHub Releases) | Updater, `--supervise`, Shell UI, `release.yml` | AD-13, AD-17 |
| Moonlight: start, Home chowa i wycisza | MoonlightHost | AD-5, AD-10 |
| Plex i natywne: start i powrót | NativeAppHost | AD-8 (`back`), AD-11 |
| Home zawsze działa, także przy ukradzionym fokusie | InputHub (wątek), WindowManager | AD-2, AD-8, AD-15 |
| Zamknij / uruchom ponownie z pilota | `AppMenu` w Shell, Orchestrator | AD-8, AD-10 |
| „Do oceny” | driver `netflix`, `RatingPolicy`, Store, Shell UI | AD-7, AD-12 |
| Start po logowaniu i restart po awarii (decyzja spine'u, zmienia brief) | `tools/install.ps1`, `--supervise` | AD-2, AD-13 |

## Deferred

| Pozycja | Dlaczego może czekać / gdzie wraca |
| --- | --- |
| S12: Prime Video, HBO Max, Disney+ | Kolejny driver + wpis w `apps.json` (AD-6, AD-11). Tabela „serwis → przeglądarka” czeka na pomiar |
| HDR, Atmos, przełączanie trybów obrazu na TV | Wymaga testu na TV. Nie dotyka granic: ewentualny DisplayManager to nowy wykonawca |
| D-pad w Plexie i aplikacjach natywnych | Kolejna inicjatywa. Routing per `appType` (AD-8) przyjmie nowy wiersz |
| Przełącznik aplikacji pod przytrzymaniem Home | Nowa Action z `phase: long`. Stan aplikacji już ma Orchestrator |
| Widgety, kafelki Moonlight per host i gra | Rozszerzenie `apps.json` i Shell |
| Toast z QR nad playerem | Wykorzysta mechanizm nakładki z AD-9 i WindowManager (AD-15) |
| Mapowanie przez Wikidata | Zmienia tylko cel URL karty. Wymaga `seriesId`, które rekordy zbierają przez dopasowanie (AD-12), ale które może zostać `null` |
| Automatyczna obsługa awarii (popupy, wylogowanie, sieć) | MVP ręcznie. `screen{limit\|error}` daje już sygnał |
| Tryb uruchomienia jako PWA ze Store (osobna sesja SMTC) | Nie jest potrzebny w MVP, bo pauza idzie przez stronę |
| Prewarm aplikacji przy starcie | MVP startuje leniwie (AD-10) |
| OSK w trakcie sesji streamu Moonlight | Działa bez gwarancji. Wymagałaby wykrywania sesji i przekazania tekstu do hosta |
| Undo po „Pomiń” / „Ocenione” | Rekordy nie są usuwane (AD-12), więc undo to tylko zmiana `status` |
| Mechanizm ustalenia `lastInSeason` i `seriesId` | Wewnętrzna sprawa drivera. Kontrakt jest stały |
| Wyciszenie odziedziczone przez aplikację uruchomioną poza MediaStation po awarii MediaStation | Zaakceptowane ryzyko (AD-5): następna instancja MediaStation poprawia je przy adopcji i aktywacji. Wraca, jeśli odbiór pokaże to w praktyce |

**Otwarte pytania z miejscem rozstrzygnięcia:**
- **Tryb okna przeglądarki** (`--app` / `--start-fullscreen` / `--kiosk`): rozstrzygnięty spike'iem 6.1 (2026-10-27, UM760) w AD-1: `--kiosk`. Źródło wersji przeglądarki poza CDP: rozstrzygnięte w AD-13 (`FileVersion` binarki i `Last Version` w `user-data-dir`).
- **Przycisk Klawiatura na G20S Pro (dongle USB 2.4G):** rozstrzygnięty 2026-10-25 w AD-8: przycisk asystenta głosowego (usage `0x00CF`) przez wyzwalacz `hid`. Raport zwolnienia zmierzony na UM760 2026-10-26 (AD-8). Bluetooth nie jest wymagany.
- **OSK nad pełnoekranowym Plexem i polskie znaki przez `SendInput` w Plexie i UI Moonlighta:** story „OSK w Plexie i UI Moonlighta” w epice Moonlight & native.
- **Nakładka nad pełnoekranowym Edge:** pierwsza story epiki OSK.
- **Hook LL i fizyczny pilot na UM760:** po zmianie AD-8 odbiór całej `epic-input` przez `fp-acceptance` sprawdza `down` przy shellu na wierzchu oraz Home/Back z G20S Pro; dotychczasowe przebiegi potwierdziły tylko wejście syntetyczne.
- **Nowe sesje audio po zmianie odcinka:** AudioRouter (AD-5).
- **Pauza wielogodzinna bez uśpienia PC** (S8 zmierzył 30 min): story pomiarowa w epice Netflix (spec CAP-8). Powtarza S8 dla kilku godzin, w dwóch wariantach pauzy i chowania okna, i dodaje fixture'y nowych ekranów błędu. Jeśli wynik wymaga polityki w Core, wraca tu jako change. Ścieżka po Modern Standby jest ustalona w AD-10: ekran profili, a nie dokładne miejsce.
- **Kontrole z forge i UX:** czy QR otwiera aplikację, czy przeglądarkę; język tytułu w wyszukiwarce Filmwebu; skanowanie QR (ECC L) z 3 m na prawdziwym TV dwoma telefonami. Wszystkie w story „Do oceny”.
