---
id: SPEC-mediastation
companions:
  - ../architecture-mediastation/architecture-mediastation.md
  - ../ux-mediastation/EXPERIENCE.md
  - ../ux-mediastation/DESIGN.md
  - ../research-browser-control-for-streaming-services/digests/spike-um760.md
sources:
  - ../change-mediastation/change-mediastation.md
  - ../brief-mediastation/brief-mediastation.md
  - ../brief-mediastation/addendum.md
  - ../forge-filmweb-rating-prompt/forge-filmweb-rating-prompt.md
  - ../research-browser-control-for-streaming-services/research-browser-control-for-streaming-services.md
  - ../ux-mediastation/ux-mediastation.md
  - ../change-osk-everywhere-github-update/change-osk-everywhere-github-update.md
---

> **Canonical contract.** Ten SPEC i pliki z `companions:` to kompletny kontrakt tego, co budujemy, testujemy i walidujemy. Kontrakt komunikatów, schematy konfiguracji i Stack żyją w architecture spine. Zachowanie, flow i copy żyją w `EXPERIENCE.md`, a wygląd i tokeny w `DESIGN.md`. Zmierzone zachowanie Netflixa, Edge i Windows jest w digeście spike'a. Pliki z `sources:` służą tylko do traceability.

# MediaStation MVP

## Why

**Wizja plus ból.** Mini PC UM760 stoi pod TV jako klient Moonlight 4K@120 HDR i ma przejąć resztę roli TV boxa: Netflix, Plex i inne aplikacje. Windows jest jednak zbudowany pod mysz. Serwisy to strony WWW, klawiatura Windows nie obsługuje D-pada, nie ma „domu” pod Home, a aplikacje nie współistnieją (okna i dźwięki się nakładają). Flex Launcher, Playnite i Steam Big Picture uruchamiają przeglądarkę, ale nie sterują stroną serwisu i nie pauzują ani nie wyciszają aplikacji, którą się opuszcza. Poprzeczkę wyznacza Eliza, nietechniczna codzienna użytkowniczka VIDAA. Każde rozwiązanie, które wymaga myszy, pulpitu albo wiedzy o tym, co działa pod spodem, przegrywa u niej z pilotem od TV. Reszta MVP daje parytet z VIDAA, a „Do oceny” to jedyna funkcja, która daje jej powód, żeby wolała MediaStation.

## Capabilities

Epik może grupować kilka CAP-N (np. CAP-4 i CAP-5), a ID się przy tym nie zmieniają. Kolejność zależności: CAP-1 → CAP-2, CAP-3 → CAP-4, CAP-5, CAP-6 → CAP-7 → CAP-8 → CAP-9, CAP-11 → CAP-10, CAP-12. Pierwsza story CAP-7 idzie przed CAP-4 i CAP-9.

- **CAP-1**: Fundament i kontrakty
  - **intent:** MediaStation działa jako jedna instancja jednego procesu, ma rdzeń niezależny od Windows i jedno źródło kontraktów oraz konfiguracji, które dzielą wszystkie pozostałe capabilities.
  - **success:** Testy Core przechodzą bez referencji do Win32, WebView2, WPF i systemu plików. Typy TS powstają w buildzie z JSON Schema Core i nikt ich nie edytuje ręcznie. Druga instancja (także `--smoke`) nie startuje. Błędny `apps.json`, `input.json` albo `settings.json` (nieznane pole, zduplikowany `cdpPort`, port spoza 9220–9239) daje ekran błędu konfiguracji zamiast crasha.
  - **AD:** AD-2, AD-3, AD-11, AD-16

- **CAP-2**: Orchestrator i cykl życia aplikacji
  - **intent:** Kilka aplikacji działa naraz i przełącza się bez zamykania. Każda ma jawny stan cyklu życia, a Eliza naprawia zawieszoną aplikację z pilota.
  - **success:** Testy Orchestratora na fake'ach portów z `FakeTimeProvider` pokrywają:
    - przejścia `NotRunning → Starting → Foreground ⇄ Background → Stopping` i `Failed`;
    - Home w trakcie `Starting`, po którym aplikacja kończy start zminimalizowana;
    - adopcję żywej przeglądarki i Moonlighta po restarcie MediaStation;
    - wybudzenie: ekran główny z `focusRequest{default}`;
    - awarię aplikacji na pierwszym planie: ekran główny z fokusem na jej kafelku.

    Na UM760 jedno OK na kafelku `Failed` i jedno OK na „Uruchom ponownie” przywracają działającą aplikację (J4).
  - **AD:** AD-3, AD-4, AD-10, AD-14

- **CAP-3**: Wejście z pilota, klawiatury i gamepada
  - **intent:** Pilot G20S Pro przez dongle USB 2.4G, klawiatura i gamepad sterują MediaStation jednym zestawem Actions, kierowanych według bieżącego trybu (`shell`, `app`, `osk`). Home działa zawsze, a przycisk Klawiatura otwiera OSK.
  - **success:**
    - Jedno naciśnięcie daje jedną Action.
    - Klawisz z przypisanym `long` (OK w `shell` i `osk`) daje `press` dopiero na key-up przed progiem albo samo `long`. Ta reguła wchodzi w pierwszej story epiki.
    - Home jest połykany i obsłużony nad Edge, Moonlightem, pulpitem i przy zawieszonym UI shella. Powtórzenie S10 z pilotem na dongle USB 2.4G daje 16/16.
    - Przycisk pilota wybrany w `--calibrate-input` daje Action `Keyboard`.
    - Logi zawierają tylko Actions. Surowe kody pojawiają się wyłącznie w `--calibrate-input`.
  - **AD:** AD-2, AD-8

- **CAP-4**: Okna i foreground
  - **intent:** Jeden komponent decyduje o widoczności, Z-order i foreground każdego okna, więc ekran główny wraca nad dowolne okno, także gdy fokus ukradł inny proces.
  - **success:**
    - Opuszczona przeglądarka jest zminimalizowana, nigdy `SW_HIDE`.
    - Home przywraca shell nad Edge, Chrome i Moonlightem (borderless), z odblokowaniem foreground.
    - Zmiana foreground bez udziału MediaStation trafia do Orchestratora jako `ForegroundChanged`.
    - Host nigdy sam nie wynosi okna na wierzch.
  - **AD:** AD-5, AD-14, AD-15

- **CAP-5**: Audio focus
  - **intent:** Słychać tylko aktywną aplikację. Pozostałe są wyciszone w mikserze systemowym.
  - **success:** Po przełączeniu z Netflixa na Moonlight i z powrotem słychać wyłącznie aplikację na pierwszym planie, także gdy w drzewie procesów przeglądarki powstanie nowa sesja audio, np. po zmianie odcinka.
  - **AD:** AD-5, AD-15

- **CAP-6**: Ekran główny
  - **intent:** Eliza widzi pełnoekranowy ekran główny w stylu smart TV, z zakładkami Video, Audio i Game. Przechodzi po nim D-padem, z jednym widocznym fokusem i bez kursora.
  - **success:**
    - Zakładki i kolejność kafelków wynikają z `category` i kolejności w `apps.json`. Audio pokazuje empty state.
    - Kafelek pokazuje stan aplikacji. Kropka na zakładce sygnalizuje aplikację działającą w tle.
    - Zimny start, restart i wybudzenie stawiają fokus na pierwszym kafelku Video, a bez kafelków Video na pierwszym kafelku pierwszej niepustej zakładki (kolejność Video, Audio, Game; DW-48). Powrót z aplikacji stawia go na ostatnim kafelku. Nowa karta „Do oceny” nie kradnie fokusu.
    - AppMenu otwiera long-press OK na kafelku `Background` albo `Failed` oraz OK na `Failed`.
    - Wygląd jest zgodny z `DESIGN.md` w 1920×1080, w title-safe 5%.
  - **AD:** AD-8, AD-11, AD-16

- **CAP-7**: BrowserHost
  - **intent:** MediaStation uruchamia przeglądarkę dobraną pod serwis, z osobnym profilem, i steruje nią bez śladu automatyzacji, który zmieniałby DRM, jakość albo reakcję serwisu.
  - **success:**
    - Edge startuje z profilem `profiles\<appId>` i portem CDP na loopbacku, z flagami z AD-1 i jedną flagą trybu okna.
    - `navigator.webdriver` ma wartość `false`.
    - Binding wraca po każdej nawigacji głównej ramki.
    - Zerwane CDP przy żywym procesie wraca przez reconnect, a po `cdpReconnectTimeout` (30 s) aplikacja przechodzi w `Failed`.
    - Wersja przeglądarki jest odczytywana spoza CDP przed każdym startem (nie przy adopcji). Zmiana wobec poprzedniego startu daje w logu `BrowserVersionChanged{appId, from, to}`, także gdy port CDP nie odpowiada (AD-13).
    - Żywy proces, którego port CDP nie odpowie w `cdpConnectTimeout`, daje `CdpUnavailable`, odróżnialne od timeoutu startu i od `ProcessExited`. Jego okno jest mimo to podpięte, wyciszone i zminimalizowane, a kafelek pokazuje zwykły `Failed`. Zajęty port albo profil daje `PortInUse` albo `ProfileInUse`, a przeglądarka nie startuje (AD-13).
  - **AD:** AD-1, AD-4, AD-10, AD-13

- **CAP-8**: Netflix D-padem
  - **intent:** Cały wieczór z Netflixem obsługuje się D-padem, z wstrzykniętym fokusem i z Back zachowującym się jak na TV. Pauza, wznowienie i fakty o odtwarzaniu idą przez protokół strony.
  - **success:**
    - Vitest na fixture'ach DOM Netflixa pokrywa rozpoznanie ekranów, regułę Back (`watch`, `modal`, `title`, `search`, `root`) oraz fokus na profilu bez wyboru i na głównej akcji ekranów `limit` i `error`. Fakt `playback` odcinka niesie w `title` tytuł serialu (AD-12).
    - Smoke `--smoke netflix` przechodzi: start, `hello`, profil, odtwarzanie ≥ 1080p bez błędu DRM, pauza i reguła Back.
    - Powrót do Netflixa zastaje odcinek na pauzie, a OK go wznawia.
  - **AD:** AD-5, AD-6, AD-7, AD-12

- **CAP-9**: Klawiatura ekranowa (OSK)
  - **intent:** Gdy trzeba coś wpisać w Netflixie, w Plexie, w UI klienta Moonlight albo w polu MediaStation, pojawia się jedna klawiatura ekranowa MediaStation, obsługiwana D-padem, a opcjonalnie także kursorem pilota. Polskie znaki są dostępne. W Netflixie OSK otwiera się sama na polu tekstowym, a przyciskiem Klawiatura otwiera się i zamyka zawsze, także bez pola (R8).
  - **success:**
    - OSK pojawia się automatycznie na `textFocus` w Netflixie i nie zabiera fokusu z pola.
    - Każdy znak od razu trafia do strony i wyniki `/search?q=` się aktualizują. Long OK wstawia polski wariant bez litery bazowej.
    - Na ekranie jest jeden fokus. Kursor, który wszedł do okna OSK, nie wychodzi z niego do zamknięcia OSK; kursor stojący poza oknem przy otwarciu zostaje tam, a klik poza oknem jest połykany.
    - Back zamyka rząd wariantów, a potem OSK. Home zamyka OSK i pokazuje ekran główny.
    - Wpisany tekst nie pojawia się w logach, Intents ani w view-modelu.
    - Przycisk Klawiatura otwiera OSK nad Plexem i nad UI klienta Moonlight, także w Netflixie i na ekranie głównym bez pola (znaki bez pola: EXPERIENCE). Znaki trafiają do pola aplikacji, w tym polskie warianty, a fokus systemowy zostaje w aplikacji.
    - Kontrakt przewiduje pola tekstowe w UI MediaStation (`textFocus` z Shell). W MVP takich pól nie ma.
  - **AD:** AD-7, AD-8, AD-9

- **CAP-10**: Moonlight i aplikacje natywne
  - **intent:** Moonlight i Plex (oraz inne aplikacje natywne) startują z kafelka i wracają do ekranu głównego. Sesja gry przeżywa Home.
  - **success:**
    - Moonlight startuje borderless, bez przełączania trybu monitora. Back trafia do gry. Home chowa i wycisza Moonlighta, a sesja po powrocie żyje.
    - „Zamknij” kończy `quit`, a po 30 s MediaStation zamyka klienta.
    - Plex startuje z kafelka, a Back i Home wracają do ekranu głównego.
  - **AD:** AD-5, AD-8, AD-10, AD-11

- **CAP-11**: „Do oceny”
  - **intent:** Po obejrzanym filmie albo sezonie serialu, na dowolnym profilu Netflixa, na ekranie głównym czeka karta z kodem QR do wyszukiwarki Filmwebu. Kto skanuje, ten ocenia na swoim telefonie, bez szukania tytułu i bez pamiętania o nim.
  - **success:**
    - Testy `RatingPolicy` pokrywają reguły kolejki:
      - film trafia do niej przy ≥ 0.9;
      - serial trafia przy `lastInSeason == true` i ≥ 0.9;
      - przy `lastInSeason == null` powstaje rekord `pending`, który po `ratingPendingDays` (7) dniach bez kolejnego odcinka daje kartę;
      - klucz trafia do kolejki raz na zawsze, także po „Pomiń”;
      - serial widziany raz z `seriesId`, a raz bez niego (w obu kolejnościach) to jeden serial: nie powstaje druga karta ani fałszywy `pending`, a rekord dostaje `seriesId`. Tytuł nie łączy seriali o różnych znanych `seriesId` (AD-12).
    - Fakt `playback` sprzed `StoreLoaded` trafia do `RatingPolicy` po wczytaniu kolejki (AD-12).
    - „Ocenione” i „Pomiń” usuwają kartę bez undo.
    - Story niesie test skanu QR z 3 m na prawdziwym TV dwoma telefonami.
  - **AD:** AD-7, AD-12, AD-14

- **CAP-12**: Deploy i odporność
  - **intent:** MediaStation instaluje się skryptem, startuje po zalogowaniu i sama wraca po awarii, więc nocny restart przez Windows Update nie zostawia Elizy przed pulpitem.
  - **success:**
    - `tools/install.ps1` instaluje pierwszą wersję z paczki release'u i rejestruje zadanie „at logon” z `--supervise`.
    - Tag `v<semver>` w repo uruchamia GitHub Actions, które buduje, testuje i publikuje paczkę `win-x64` z sumą sha256 jako GitHub Release.
    - Gdy na GitHub Releases jest nowsza wersja, na ekranie głównym pojawia się przycisk aktualizacji. Jedno OK pobiera ją, weryfikuje i uruchamia nową wersję, z adopcją żywych aplikacji. Bez nowszej wersji przycisku nie ma.
    - Nowa wersja, która 3 razy z rzędu nie dojdzie do ekranu głównego, wraca automatycznie do poprzedniej (AD-17).
    - Zabicie procesu dziecka kończy się restartem z backoffem i powrotem na ekran główny, z adopcją żywych aplikacji.
    - Logi to JSON Lines (UTC, rotacja dzienna).
    - Podmiana pliku drivera w `page/` bieżącej wersji i „Uruchom ponownie” z pilota wdrażają hotfix bez ponownej instalacji.
    - `--smoke` zgłasza osobnymi kodami wyjścia `CdpUnavailable` (trigger planu C, AD-1), `PortInUse` i `ProfileInUse`. Nie przechodzi, gdy `Browser.getVersion` różni się od wersji odczytanej przed startem (AD-13).
  - **AD:** AD-2, AD-13, AD-17

## Constraints

- Jedna maszyna i jedna powierzchnia: UM760 z Windows 11 26H2, TV 1920×1080 oglądany z ~3 m. Bez responsive. Weryfikacja wizualna tylko w 1920×1080.
- D-pad wystarcza do każdej akcji. Kursor jest ukryty w shellu i w Netflixie. Pointer jest opcją tylko w OSK oraz w Moonlight i aplikacjach natywnych, według polityki z `apps.json`.
- Home zawsze prowadzi do ekranu głównego: przy dowolnym oknie na wierzchu, przy zawieszonym UI i przy zerwanym CDP.
- Sterowanie przeglądarką to własny launch i surowy CDP na `127.0.0.1`. Zakazane są Playwright, `Runtime.enable`, `--enable-spatial-navigation` i `--remote-allow-origins`. Przejście na rozszerzenie (plan C) następuje tylko po triggerach z AD-1.
- Netflix gra co najmniej w 1080p, bez błędu DRM. Przeglądarkę serwisu wybiera wpis w `apps.json`, nie kod (Netflix: Edge).
- Przeglądarka w tle jest zminimalizowana, nigdy ukryta (`SW_HIDE`). Odtwarzanie nigdy nie wznawia się samo, tylko po OK.
- Orchestrator jest jedynym writerem stanu sesji. Wykonawcy wykonują komendy i raportują fakty, a niczego nie decydują.
- Prywatność:
  - tekst z OSK nie trafia do logów, Intents ani view-modelu;
  - MediaStation nie przechowuje konta Filmwebu;
  - QR powstaje lokalnie, bez zewnętrznego skracacza;
  - sprawdzanie aktualizacji łączy się wyłącznie z publicznym API GitHub Releases repo z `settings.json`, bez tokenu i bez telemetrii.
- Stan sesji nie jest trwały. Jedyny trwały stan w `data/` to kolejka „Do oceny”: jeden dokument, w którym rekordy `pending` są zwykłym statusem, a żadnego rekordu się nie usuwa. Poza `data/` MediaStation trwale trzyma tylko poprzednią wersję przeglądarki w `profiles\<appId>\` (AD-13) i poprzednią wersję instalacji do rollbacku (AD-17).
- Konfiguracja to ręcznie edytowany JSON, bez UI ustawień. Nowa aplikacja albo nowy serwis to wpis w `apps.json` i katalog drivera, bez zmian w kodzie hosta.
- Awarie w MVP obsługuje się ręcznie, poza „Zamknij” i „Uruchom ponownie” z pilota. Kruchość UI Netflixa jest akceptowana, a autor dostarcza hotfix drivera.
- UI jest po polsku, w ciepłym głosie na ty, z etykietami neutralnymi rodzajowo. Wartości wyglądu żyją wyłącznie w `DESIGN.md`.

## Non-goals

- Kolejne serwisy streamingowe (Prime Video, HBO Max, Disney+, S12).
- Nawigacja D-padem w Plexie i aplikacjach natywnych.
- Klawiatura ekranowa w trakcie sesji streamu Moonlight (może działać, bez gwarancji) i automatyczne otwieranie OSK w aplikacjach natywnych.
- Przełącznik otwartych aplikacji pod przytrzymaniem Home.
- Widgety rekomendacji i „continue watching” na ekranie głównym.
- Kafelki Moonlight per host i per gra, z własną grafiką, także Vibepollo per gra.
- Toast z QR nad playerem przy napisach końcowych.
- Strona tytułu na Filmwebie zamiast wyszukiwarki (mapowanie przez Wikidata).
- Ocena z pilota, strona Filmwebu na TV, IMDb oraz karta pokazywana tylko po seansach na jednym profilu.
- Cofnięcie „Pomiń” i „Ocenione”.
- Rodzinne zdjęcia jako tło ekranu głównego.
- Właściwe logo MediaStation. W MVP zostaje znak zastępczy.
- HDR, Atmos, 4K i przełączanie trybów obrazu na TV.
- Automatyczna obsługa awarii (popupy aktualizacji, wylogowanie, utrata sieci).
- Tryb PWA ze Store (osobna sesja SMTC) i prewarm aplikacji przy starcie.
- Autologowanie do Windows, ukrycie pulpitu i polityka Windows Update. Konfiguruje je autor, poza produktem.
- HDMI-CEC, którego UM760 nie obsługuje.
- Wydanie open source (licencja, społeczność, wsparcie). Repo jest publiczne od 2026-10-18 tylko jako źródło GitHub Releases.

## Success signal

- Eliza przez 7 kolejnych seansów z Netflixem sama wybiera MediaStation zamiast VIDAA i przez tydzień ani razu nie prosi autora o pomoc.
- Warunki techniczne, demonstrowane na UM760 przy TV:
  - cały wieczór z Netflixem (profil, przeglądanie, wyszukiwanie, odtwarzanie, Back, wyjście) przechodzi D-padem, bez trybu myszy;
  - Netflix gra co najmniej w 1080p;
  - Home zawsze przywraca ekran główny, także gdy fokus ukradło inne okno.

## Open Questions

- **Tryb okna przeglądarki** (`--app`, `--start-fullscreen` czy `--kiosk`): rozstrzyga pierwsza story epiki BrowserHost (CAP-7), przed stories CAP-4 i CAP-9.
- **Źródło wersji przeglądarki poza CDP** (bieżącej przed startem i poprzedniej w `profiles\<appId>\`): rozstrzyga story epiki BrowserHost (CAP-7). Kontrakt jest w AD-13. Kandydaci z weryfikacji architektury: `FileVersion` binarki i plik `Last Version` w `user-data-dir`.
- **Przycisk Klawiatura na G20S Pro:** który przycisk pilota (na dongle USB 2.4G) mapuje się na Action `Keyboard`. Rozstrzyga pierwsza story epiki wejścia (CAP-3) z `--calibrate-input`. Bluetooth nie jest wymagany (decyzja 2026-10-18).
- **OSK w aplikacjach natywnych:** czy nakładka działa nad pełnoekranowym Plexem i czy polskie znaki przez `SendInput` Unicode dochodzą do Plexa i UI Moonlighta. Rozstrzyga story „OSK w Plexie i UI Moonlighta” w epice CAP-10. Rozstrzygnięte dla UI Moonlighta (2026-11-25 (auto), story 10.10, pomiar planu, potwierdzany w E2E kontrolą `check-osk-netflix.ps1 -Target foreground -ForegroundApp moonlight`, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): nakładka OSK działa nad pełnoekranowym oknem klienta (hit-test 5 z 5, foreground bez zmian), a `SendInput` Unicode z polskimi znakami i `VK_BACK` docierają do pola „Dodaj komputer”; fallback AD-9 (tryb okna bez ramki) nie jest potrzebny i nie jest budowany. Plex nie jest zainstalowany na UM760: jego część zostaje do odbioru epiki. Potwierdzenie E2E 10.10 #3 (2026-11-25, UM760): UI Moonlighta - nakładka działa nad pełnym ekranem, polskie znaki dochodzą; Plex nadal w odbiorze.
- **Nakładka OSK nad pełnoekranowym Edge** (fallback: OSK rysowana przez PageRuntime): rozstrzyga pierwsza story epiki OSK (CAP-9).
- **Czy hook LL we własnym wątku dostaje „down” Home i Back,** także gdy MediaStation jest na wierzchu: rozstrzyga prototyp InputHub (CAP-3).
- **Nowe sesje audio po zmianie odcinka:** rozstrzyga AudioRouter (CAP-5).
- **Pauza wielogodzinna bez uśpienia PC** (S8 zmierzył 30 min): rozstrzygnięta 2026-11-05 przez story pomiarową epiki CAP-8 (wpisy 1 i 24 epic-netflix-dpad, ran on UM760), bez change'u do `bmad-architecture`. Zapauzowany odcinek w zminimalizowanym oknie przetrwał 240 min na ścieżce produktu i 252 min w przebiegu A ze S8, bez zmiany pozycji i bez ekranu błędu, a wznowienie po przywróceniu okna przeszło bez błędu DRM (AD-5). Granice: jeden przebieg na wariant i jeden odcinek, blokada uśpienia przy włączonym ekranie, a odcinek skończył się ok. 33 s po wznowieniu. Pomiar nie pokazał nowych ekranów błędu, więc nie ma nowych fixture'ów. Ścieżka po Modern Standby jest już ustalona: wraca ekran profili, a nie dokładne miejsce (AD-10).
- **Kontrole z forge i UX:** czy QR otwiera aplikację Filmweb, czy przeglądarkę; czy wyszukiwarka Filmwebu znajduje tytuł w języku profilu; skan QR (ECC L) z 3 m dwoma telefonami. Rozstrzyga story „Do oceny” (CAP-11).
