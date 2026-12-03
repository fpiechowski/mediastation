---
name: MediaStation
status: final
created: 2026-10-16
updated: 2026-12-03
sources:
  - ../brief-mediastation/brief-mediastation.md
  - ../brief-mediastation/addendum.md
  - ../architecture-mediastation/architecture-mediastation.md
  - ../forge-filmweb-rating-prompt/forge-filmweb-rating-prompt.md
  - ../research-browser-control-for-streaming-services/research-browser-control-for-streaming-services.md
  - ../change-osk-everywhere-github-update/change-osk-everywhere-github-update.md
---

# MediaStation — Experience Spine

`DESIGN.md` = wygląd; ten plik = zachowanie. **Referencje wizualne:** szkic kierunku [`mockups/direction-canon.html`](mockups/direction-canon.html) (Home → Video, Netflix w tle, dwie karty „Do oceny”) oraz key-screen mocki linkowane inline przy stanach i journeys. Mocki powstały przed Reviewer Gate i nie zawsze mają rozstrzygnięcia R1–R16. **Przy konflikcie z mockami wygrywają spine'y.**

> **Correct-course wykonany:** override AD-8 (pointer w `osk`) i zawężenie AD-9 (R10) przyjęte w [`change-mediastation.md`](../change-mediastation/change-mediastation.md) (zatwierdzony 2026-10-17). Wszystkie R1–R16 i A1–A26 potwierdzone — patrz Rozstrzygnięcia R/A.
>
> **Correct-course 2026-10-18:** [`change-osk-everywhere-github-update.md`](../change-osk-everywhere-github-update/change-osk-everywhere-github-update.md) (zatwierdzony 2026-10-18) — OSK w każdej aplikacji przez przycisk Klawiatura, przycisk aktualizacji na Home, pilot przez dongle USB 2.4G, doprecyzowanie J3. Zastępuje R10.

## Foundation

| Aspekt | Decyzja |
|---|---|
| Użytkownicy | Eliza — codzienna użytkowniczka, nietechniczna. Autor — konfiguruje i naprawia |
| Form-factor | Jedna powierzchnia: TV Hisense 1920×1080, 10-foot UI, kanapa ~3 m, wieczór, słabe ciepłe światło |
| Wejście | Pilot G20S Pro przez dongle USB 2.4G (strzałki, OK, Back, Home, przycisk Klawiatura), klawiatura, gamepad. Bez myszy, kursor ukryty. Żyroskop pilota w UI MediaStation tylko w OSK |
| Model wejścia | InputHub → Actions `{kind: Up\|Down\|Left\|Right\|Ok\|Back\|Home\|Keyboard, phase: press\|repeat\|long}`; Orchestrator zmienia tryby `shell\|app\|osk` (AD-8); tryb idzie za oknem MediaStation na wierzchu, także po Alt+Tab (AD-8, AD-15, decyzja 2026-10-27) |
| UI system | React w WebView2 (`web/shell`), brak design systemu — tokeny od zera w `DESIGN.md` |
| Okna / platforma | Stały viewport 1920×1080, bez responsive i breakpointów; title-safe 5%. Shell w WebView2; Netflix w osobnym procesie Edge; OSK jako osobne okno topmost NOACTIVATE (fallback: OSK rysowana przez PageRuntime w stronie — otwarte w architekturze). Weryfikacja wizualna tylko w 1920×1080 |
| Netflix | Osobny proces Edge (CDP); fokus rysuje PageRuntime, kontrakt ekranów od ServiceDriver (AD-7) |
| Telefon | Tylko skanuje QR; strona Filmwebu jest poza naszym UI |

**Glosariusz.** *forge* — sesja `bmad-forge-idea`, z której pochodzi karta „Do oceny” (`forge-filmweb-rating-prompt`). *memlog* — log decyzji sesji UX (`.memlog.md`). *kanon* — wybrany kierunek wizualny (kanon kategorii Google TV / Apple TV), szkic `mockups/direction-canon.html`. *spine* — `DESIGN.md` + `EXPERIENCE.md`. *Reviewer Gate* — przegląd spine'ów, z którego pochodzą rozstrzygnięcia R1–R16.

## Information Architecture

| Powierzchnia | Wejście | Zawartość |
|---|---|---|
| **Home** (Shell, tryb `shell`) | Zimny start, wybudzenie, klawisz Home, Back z korzenia aplikacji, awaria aplikacji na pierwszym planie (R7), Alt+Tab na ekran główny (State Patterns → Przełączenie okna poza pilotem) | Header: logo + „MediaStation”, avatar + powitanie (dekoracja, bez kont), zegar; **przycisk aktualizacji tylko, gdy jest nowsza wersja**. Zakładki **Video / Audio / Game** |
| Home → **Video** | Domyślna zakładka | Kafelki: Netflix, Plex. Pod nimi wiersz **„Do oceny”** (peek, znika, gdy pusty) |
| Home → **Audio** | Zakładka | W MVP pusta: Empty state; aplikacje dojdą przez `apps.json` |
| Home → **Game** | Zakładka | Jeden kafelek: Moonlight |
| **AppMenu** (nakładka, tylko `shell`) | Long-press OK na kafelku; OK na kafelku Failed | „Uruchom ponownie”, „Zamknij” (AD-10) |
| **OSK** (okno nakładki, tryb `osk`) | Automatycznie na `textFocus` w serwisie webowym (Netflix); przycisk Klawiatura zawsze: w Plexie, w UI Moonlighta, w Netflixie z polem i bez pola i na ekranie głównym (od 8.25, Interaction Primitives → OSK → Klawiatura bez pola) | QWERTY, „Usuń”, „Spacja”, „123”, „Gotowe”, warianty PL; bez pola także wskazówka |
| **Netflix** (zewnętrzny, Edge, tryb `app`) | Kafelek Netflix | Ekrany Netflixa (`profiles\|browse\|modal\|title\|search\|watch\|limit\|error`) z wstrzykniętym fokusem PageRuntime |
| **Moonlight / Plex** (natywne, tryb `app`) | Kafelek | Własne UI aplikacji; MediaStation tylko uruchamia i chowa. Kafelek Moonlight bez `host` i `app` (np. „PC”) otwiera aplikację Moonlight bez streamu: hosta i grę użytkownik wybiera w oknie Moonlight (2026-12-03 (auto), backlog-30, AD-5, AD-11) |
| **Ekran błędu konfiguracji** (AD-11) | Błąd `apps.json` / configu przy starcie | Pełnoekranowy komunikat w głosie MediaStation, adresowany do autora |

Głębokość nawigacji: Home → aplikacja; nakładki (AppMenu, OSK) zawsze jeden poziom, nigdy dwie naraz.

## Voice and Tone

Ciepło, na ty, z lekkim humorem — w komunikatach, nie w etykietach. Etykiety krótkie i neutralne (karta działa na każdym profilu — forge). Język UI: polski; tytuły treści w języku profilu Netflixa.

| Miejsce | Tekst | Status |
|---|---|---|
| Akcje karty | „Ocenione” / „Pomiń” | decyzja (zastępuje „Oceniłam”) |
| Sekcja | „Do oceny” | decyzja |
| AppMenu | „Uruchom ponownie” / „Zamknij” | decyzja (AD-10, brief) |
| OSK | „Gotowe”, „Usuń”, „Spacja”, „123” | decyzja (R12) |
| OSK bez pola | „Tu nie ma pola do pisania. Gotowe zamyka klawiaturę.” | decyzja (8.25, 2026-11-15 (auto)) |
| Powitanie | „Dobry wieczór, Eliza” (pora dnia + imię) | decyzja (A1) |
| Stany kafelka (chip / linia stanu) | Tabela w `DESIGN.md` → Components → Stany kafelka | decyzja (R6) |
| Podtytuł karty | „Sezon 8 · obejrzany” / „Film · obejrzany” | decyzja (A2, z kanonu) |
| Podpowiedź karty | „Zeskanuj telefonem i oceń na Filmwebie” | decyzja (A2, z kanonu) |
| Pusta Audio | „Tu jeszcze cisza. Muzyka dojdzie wkrótce.” | decyzja (A3) |
| Błąd konfiguracji | „Coś nie gra w konfiguracji” + nazwa pliku i błąd, do autora | decyzja (A4) |
| Przycisk aktualizacji | „Zaktualizuj” + linia „Nowa wersja <wersja>” | decyzja (change 2026-10-18) |
| Aktualizacja w toku | „Pobieram aktualizację…”, potem „Uruchamiam nową wersję…” | decyzja (change 2026-10-18) |
| Aktualizacja nieudana | „Nie udało się pobrać aktualizacji. Wciśnij OK, żeby spróbować jeszcze raz.” | decyzja (change 2026-10-18) |
| Rollback po nieudanym starcie nowej wersji | „Nowa wersja <wersja> nie wystartowała, działa poprzednia.” | decyzja (2026-10-18) |

| Do | Don't |
|---|---|
| Mów, co się dzieje i co zrobić jednym OK | Kody błędów, nazwy procesów, „Menedżer zadań” |
| Formy neutralne rodzajowo w etykietach | „Oceniłam”, wykrzykniki, zachęty marketingowe |

## Component Patterns

Behawioralne. Wygląd: `DESIGN.md` → Components (te same nazwy komponentów).

| Komponent | Zachowanie |
|---|---|
| **Focus ring** | Dokładnie jeden fokus na ekranie. Kafelek: `{components.focus-ring}`. Małe kontrolki (button, klawisz OSK, pozycja AppMenu, zakładka): `{components.focus-pill}`. Netflix: `{components.focus-ring-injected}` rysowany przez PageRuntime (bez skali, promień elementu). W trybie `osk` pole Netflixa dostaje `{components.input-active}`, a jedyny fokus stoi na klawiszu OSK. W Plexie i UI Moonlighta pole zachowuje własny styl aplikacji (świadomy wyjątek, patrz Accessibility Floor). Nigdy nie znika podczas nawigacji |
| **Tile** | OK: NotRunning → start leniwy (Starting → Foreground; typ bez hosta w tej wersji → Unavailable); Background → przywróć na pierwszy plan; Failed → AppMenu z fokusem na „Uruchom ponownie”; Starting i Unavailable → brak akcji. Long-press OK → AppMenu. Plex: MediaStation tylko go uruchamia i przywraca (`back=home`) |
| **Chip** | Tylko odczyt stanu aplikacji (snapshot view-modelu, AD-16); nie fokusowalny. Treść wg `DESIGN.md` → Components → Stany kafelka |
| **State dot** | Tylko odczyt; zawsze z tekstem „W tle · …”; nie fokusowalny |
| **Tab** | Lewo/Prawo w rzędzie zakładek. Zakładka aktywuje się, gdy dostaje fokus. Dół → zapamiętany element tej zakładki (albo nic, gdy zakładka ma tylko Empty state). Kropka `{components.tab-running-dot}` = aplikacja z tej zakładki działa w tle |
| **Rate row** | Wejście fokusu w wiersz przesuwa stronę w górę i powiększa karty + QR; wyjście wraca do spoczynku. Szczegóły: Interaction Primitives → Scroll Home |
| **Card „Do oceny”** | Fokus stoi na przyciskach karty; Lewo/Prawo przechodzi między przyciskami i kartami. QR nieaktywny. „Ocenione” → `rated`, „Pomiń” → `skipped`; karta znika bez potwierdzenia i bez undo w MVP (kolejka nie usuwa kluczy, więc undo można dodać później bez utraty danych); fokus na sąsiednią kartę po kluczu (prawa, potem lewa, potem kafelki) |
| **QR** | Nigdy nie dostaje fokusu; payload: minimalny URL wyszukiwarki filmweb.pl z tytułem, bez zewnętrznego skracacza (AD-12). Otwarte: test skanu z 3 m na prawdziwym TV dwoma telefonami — w story „Do oceny” |
| **Button** | OK = akcja. Bez long-press |
| **OSK** | Patrz Interaction Primitives → OSK. Znaki trafiają od razu do aplikacji: w Netflixie przez CDP `Input.insertText`, w Plexie, UI Moonlighta i polach MediaStation przez `SendInput` Unicode (AD-9); tekst nie trafia do view-modelu. OSK bez pola (przycisk Klawiatura nad stroną bez pola albo nad ekranem głównym) nie wysyła znaków nigdzie i pokazuje wskazówkę `osk-hint` |
| **AppMenu** | Otwiera się nad kafelkiem; Góra/Dół między pozycjami; OK wykonuje; Back zamyka i wraca na kafelek. Dostępne dla aplikacji uruchomionej lub Failed; na NotRunning i Unavailable long-press nic nie robi. Przy Failed otwiera się z fokusem na „Uruchom ponownie”, w pozostałych stanach z fokusem na pierwszej pozycji |
| **Empty state** | Jedno zdanie w pasie kafelków; nie fokusowalny — fokus zostaje na zakładce, Dół nic nie robi |
| **Logo** | Dekoracja, bez fokusu |
| **Avatar + powitanie** | Dekoracja, bez fokusu i bez logiki kont |
| **Przycisk aktualizacji** | Widoczny tylko przy dostępnej nowszej wersji, w nagłówku Home; jedyny fokusowalny element nagłówka, osiągany Górą z rzędu zakładek. OK → „Pobieram aktualizację…” → „Uruchamiam nową wersję…” → MediaStation wraca na Home z fokusem jak przy zimnym starcie; żywe aplikacje zostają w tle. Błąd → przycisk zostaje z linią błędu, OK ponawia. Bez potwierdzenia: jedno OK, bo dojście wymaga świadomego ruchu w górę. Dół → aktywna zakładka; Lewo/Prawo nic nie robią. W trakcie pobierania i uruchamiania OK jest ignorowane (jak na kafelku Starting). Wygląd: `DESIGN.md` → `update-button` |
| **Config error** | Brak akcji; autor poprawia config, MediaStation startuje ponownie |

## State Patterns

### Kafelek — cykl życia (AD-10)

Chip + linia stanu: copy, ikony i wygląd ma jedno źródło — `DESIGN.md` → Components → Stany kafelka. Ilustracje: Background — [`mockups/key-home-video.html`](mockups/key-home-video.html), [`mockups/key-home-game.html`](mockups/key-home-game.html); Failed, AppMenu i Starting — [`mockups/key-home-failed-appmenu.html`](mockups/key-home-failed-appmenu.html).

| Stan | Zachowanie |
|---|---|
| NotRunning | OK = start |
| Starting | Ikona statyczna; po timeoucie startu → Failed (AD-10). Aplikacja wychodzi na pierwszy plan po starcie (Moonlight 1–2 s). Klawisz Home w trakcie → aplikacja minimalizowana po starcie komendą kompensującą po nowszym `transitionId` (AD-14), kafelek przechodzi w Background |
| Foreground | Home niewidoczny |
| Background | Aplikacja schowana i wyciszona (Netflix: pause → mute → minimize; Moonlight: mute → minimize, sesja żyje; natywne, np. Plex: mute → minimize, aplikacja gra dalej wyciszona); kropka na zakładce. OK przywraca; Netflix stoi na pauzie, OK wznawia (nigdy autowznowienie) |
| Stopping | Fokus zostaje na kafelku |
| Failed | Ikona + tekst, bez koloru błędu. OK → AppMenu z fokusem na „Uruchom ponownie”; wyjście z Failed tylko przez AppMenu. Failed także przy niezgodnej wersji major protokołu |
| Unavailable | Typ aplikacji, dla którego ta wersja nie ma hosta (dziś `moonlight` bez dev harnessu i `native`; oba hosty buduje epic-moonlight-native). To nie awaria i nie Failed: inny chip, a linia nie mówi „Wciśnij OK”. Kafelek wchodzi w ten stan od razu po OK na NotRunning. OK i long-press nic nie robią, AppMenu się nie otwiera, bo nie ma czego restartować ani zamykać; fokus zostaje na kafelku i schodzi z niego zwykłą nawigacją. Bez kropki na zakładce. Trwa do restartu MediaStation (stan nietrwały, AD-10) |

**Unavailable** (8.17, DW-36, DW-266; 2026-11-15 (auto)). Na odbiorze epic-osk (S30, ran on UM760) kafelek PC bez hosta wyglądał jak awaria („Nie odpowiada”, „Coś się zacięło. Wciśnij OK”), a „Zamknij” z AppMenu trzymał „Zamykam…” ok. 45 s. Rozstrzygnięcia:
- **Kafelek zostaje na ekranie głównym.** Autor skonfigurował go w `apps.json`; ukryty kafelek zniknąłby bez śladu, a zakładka Game zostałaby pusta. Przed pierwszym OK wygląda jak NotRunning.
- **Wejście.** OK na kafelku NotRunning bez hosta pokazuje Unavailable od razu: „Uruchamiam…” najwyżej przez jeden krok pętli, bez Foreground i bez zmiany trybu (zostaje `shell`). Chip i linia: `DESIGN.md` → Stany kafelka.
- **Wyjście.** Unavailable to stan spoczynku z wyjaśnieniem, a nie blokada. Eliza po prostu idzie fokusem dalej i nic jej nie trzyma. Stan znika dopiero po restarcie MediaStation, np. po aktualizacji. Wersja z hostem startuje wtedy kafelek normalnie, a bez hosta kafelek znów wygląda jak NotRunning do pierwszego OK.
- **Bez „Zamykam…”.** Stopping nie występuje, bo nie ma procesu. Intents `RestartApp` i `CloseApp`, które mimo to dotrą do Orchestratora dla aplikacji w Unavailable (test, AppMenu otwarte jeszcze w Starting), kończą się w jednym kroku pętli: `CloseApp` → NotRunning, `RestartApp` → nowa próba → Unavailable.
- **Odrzucone.** Failed z innym powodem: chip „Nie odpowiada” i „Wciśnij OK” obiecują naprawę, której nie ma, a „Uruchom ponownie” nic by nie dał. Powrót od razu do NotRunning: kafelek nic nie mówi, więc Eliza wciska OK w kółko. Ukrycie kafelka. Chip „Wkrótce” z zegarem: myli się ze Starting („Chwilka…”). Stan widoczny już od zimnego startu: lepiej uprzedza, ale wymaga, żeby snapshot znał dostępność typu przed pierwszą komendą, czyli zmiany szerszej niż ten bug.

### Awarie w trakcie użycia

| Stan | Zachowanie |
|---|---|
| Aplikacja pada na pierwszym planie (Foreground → Failed) | MediaStation sama wraca na Home, na zakładkę tej aplikacji; fokus staje na kafelku w stanie Failed, więc jedno OK otwiera AppMenu z fokusem na „Uruchom ponownie”. Bez dodatkowego dialogu |
| Zerwane CDP przy żywym procesie Netflixa | Brak osobnego UI; BrowserHost robi reconnect z backoffem (AD-4, AD-10). Strona (PageRuntime + driver) nie ma wtedy kanału do hosta i tylko buforuje własne komunikaty (AD-6). D-pad nie jest buforowany: `action` do strony są odrzucane. Klawisz Home zawsze ratuje. Jeśli reconnect nie uda się w `cdpReconnectTimeout` (30 s, `settings.json`) → Failed i zachowanie jak wyżej (AD-10, AD-11) |

**Zwykłe zamknięcie Moonlight w trybie aplikacji to nie awaria** (2026-12-03 (auto), backlog-30, AD-10, AD-15). Kafelek Moonlight bez `host` i `app` otwiera okno Moonlight, a użytkownik może sam je zamknąć. Zwykłe zamknięcie (kod wyjścia 0) daje stan NotRunning, bez chipu „Nie odpowiada”. Gdy Moonlight był na pierwszym planie, MediaStation wraca na ekran główny, na zakładkę tej aplikacji, z fokusem na kafelku NotRunning. Jedno OK otwiera Moonlight znowu. Gdy Moonlight był w tle, ekran główny się nie zmienia, a kropka „w tle” znika z zakładki. Nie ma AppMenu ani dialogu. Inny kod wyjścia, nieznany kod i koniec procesu w Starting dają Failed i wzorzec „Aplikacja pada” z tabeli wyżej. Moonlight w trybie strumieniowym (wpis z `host` i `app`), Netflix i aplikacje natywne zostają przy wzorcu „Aplikacja pada”.

**Okno Moonlight w trybie aplikacji** (2026-12-03 (auto), backlog-30, AD-5). MediaStation nie zmienia trybu wyświetlania Moonlight w trybie aplikacji; ten tryb należy do ustawień Moonlight. Zalecenie dla autora: w ustawieniach Moonlight wybierz okno bez ramek (borderless). Przy wyłącznym pełnym ekranie każde wejście do streamu i wyjście z niego przełącza tryb monitora, a ekran gaśnie na 1–2 s.

### Przełączenie okna poza pilotem (Alt+Tab)

Decyzja U2/DW-44 z odbioru epiki 5 (2026-10-27), przyjęta w AD-5, AD-8 i AD-15. Okno na wierzchu można zmienić poza pilotem: Alt+Tab na klawiaturze, skrypt, inna aplikacja. MediaStation czeka, aż okno na wierzchu się ustali (ok. 300 ms, `foregroundSettleMs`), i robi wtedy to samo, co po Home albo OK na kafelku, bez kroków okiennych, które użytkownik już zrobił. Do ustalenia pilot działa jak przed Alt+Tab, a chwilowe okna (sam przełącznik Alt+Tab, pulpit w przelocie) niczego nie zmieniają.

| Co trafia na wierzch | Co widać | Czym steruje pilot |
|---|---|---|
| **Ekran główny** | Aplikacja, która była na pierwszym planie, przechodzi w tło jak po Home: Netflix pauzuje, wszystko się wycisza i minimalizuje. Ekran główny nie przeskakuje, fokus zostaje tam, gdzie był w shellu (zwykle ostatni kafelek). Kafelek opuszczonej aplikacji pokazuje Background („W tle · …”), na jej zakładce pojawia się kropka | Ekranem głównym, od razu, bez Home: strzałki, OK, Back jak na Home |
| **Okno aplikacji w tle** (np. Netflix w Background) | Aplikacja wraca na pierwszy plan jak po OK na kafelku: odcisza się. Netflix stoi na pauzie, OK wznawia (nigdy autowznowienie). Jeśli na pierwszym planie była inna aplikacja, przechodzi w tło jak po Home (pauza, wyciszenie, minimalizacja) | Tą aplikacją według jej polityki (Netflix: D-pad przez PageRuntime; Moonlight i natywne: klawisze do aplikacji, Back według `back`); Home wraca na ekran główny |
| **Obce okno** (Notatnik, pulpit, ręcznie otwarty Edge, UAC) | Nic się nie zmienia: aplikacja na pierwszym planie zostaje w swoim stanie i jest słyszalna, aplikacje w tle zostają wyciszone, tryb się nie zmienia | Pilot i klawiatura trafiają do obcego okna bez Actions MediaStation, więc PC działa normalnie. Tylko Home z pilota jest przechwytywany i pokazuje ekran główny |

Szczegóły:
- **Kafelek aplikacji, która trafiła na wierzch poza pilotem**, wygląda jak po OK na kafelku: stan Foreground, bez chipu i linii „W tle”; kropka znika z zakładki, jeśli w tej zakładce nic innego nie działa w tle. Po powrocie na ekran główny (Home albo Alt+Tab na shell) kafelek pokazuje znowu Background z chipem i linią według `DESIGN.md` → Stany kafelka.
- Alt+Tab z aplikacji A na aplikację B: A przechodzi w tło (pauza, jeśli to `web`, wyciszenie, minimalizacja), B na pierwszy plan i jest słyszalna. Słychać zawsze tylko aplikację na wierzchu.
- Otwarta OSK: Alt+Tab na ekran główny albo na okno aplikacji najpierw zamyka OSK, tak jak Home, więc tekst nie trafi do nowego okna. Alt+Tab na obce okno niczego nie zmienia; OSK zamyka Home.
- Aplikacja w Starting: MediaStation nie reaguje na Alt+Tab, dopóki start się nie skończy, a potem dopasowuje się do okna, które jest wtedy na wierzchu.
- Okno aplikacji w NotRunning, Stopping albo Failed na wierzchu: tylko wpis w logu, bez zmiany trybu i stanu kafelka; Home przywraca ekran główny.
- Wznowienie odtwarzania zawsze robi użytkownik przez OK, także po Alt+Tab.

### Powierzchnie

| Stan | Powierzchnia | Zachowanie |
|---|---|---|
| Zimny start / wybudzenie | Home | Zakładka Video, fokus na pierwszym kafelku (Netflix). Stan nietrwały (AD-10) |
| Restart po crashu MediaStation | Home | Żywe aplikacje adoptowane jako Background; fokus jak przy zimnym starcie |
| Nowsza wersja dostępna | Home | Przycisk aktualizacji w nagłówku; fokus startowy bez zmian — przycisk nie kradnie fokusu. Ilustracja: [`mockups/key-home-update.html`](mockups/key-home-update.html) |
| Aktualizacja w toku / nieudana | Home | Copy z Voice and Tone; po restarcie nowej wersji przycisk znika |
| Rollback nowej wersji (AD-17) | Home | Bez przycisku; w miejscu linii statusu aktualizacji komunikat z Voice and Tone. Nie fokusowalny, nie kradnie fokusu. Znika po kolejnym restarcie MediaStation albo gdy pojawi się nowsza wersja (wtedy wraca przycisk) |
| Powrót na Home (klawisz Home / Back) | Home | Fokus na ostatnim kafelku; nowa karta „Do oceny” widoczna (peek), ale nie przejmuje fokusu |
| Pusty „Do oceny” | Video | Wiersz znika; zakładka ma same kafelki |
| Wiele kart | Video | Poziomy wiersz, najnowsza z lewej, bez limitu, przewijany strzałkami |
| Pusta Audio | Audio | Empty state z jednym zdaniem; brak fokusowalnych elementów — fokus zostaje na zakładce. Ilustracja: [`mockups/key-home-game.html`](mockups/key-home-game.html) |
| Błąd konfiguracji (AD-11) | Shell | Pełnoekranowy komunikat do autora |
| Profile gate | Netflix | Po starcie i po wybudzeniu ServiceDriver/PageRuntime rozpoznaje ekran `profiles` i stawia fokus na ostatnio używanym profilu, ale go nie wybiera; profil wybiera Eliza jednym OK. **Zmiana profilu z `browse`** (2026-12-02 (auto), backlog-26, AD-6 „Nagłówek i wyszukiwarka”): ↑ do nagłówka, → do ikony profilu (ostatni cel rzędu nagłówka), OK. Driver nie klika ikony; woła `navigate('/ProfilesGate')`, więc menu profilu się nie otwiera. Bramka pokazuje profile z ringiem na ostatnio używanym profilu, a Eliza wybiera profil jednym OK. Back na `browse` dalej wraca na Home (tabela Back) |
| Wylogowany Netflix | Netflix | Ekran logowania Netflixa as-is; klawisz Home ratuje; logowanie to sprawa autora (wariant OSK) |
| Limit („Too many people…”) | Netflix | Ekran Netflixa bez komunikatu MediaStation; PageRuntime stawia fokus na głównej akcji („Spróbuj ponownie”) |
| Błąd (`error`) | Netflix | Jak limit: ekran Netflixa as-is, fokus na głównej akcji |
| `page-error` (np. D7361 po 30 min w tle) | Netflix | Driver robi reload `/watch/<id>`, a odcinek stoi do OK na pozycji pamiętanej przez Netflixa (zmierzone na wstawionym widoku błędu: ok. 6 s wstecz, ran on UM760); może mignąć chwilowy start, a słuch należy do odbioru epiki. Brak UI MediaStation. Drugi błąd tego adresu w ciągu 10 min zostaje na ekranie Netflixa z fokusem na głównej akcji |
| Czarny ekran z Play po 30 min pauzy | Netflix | OK → `video.play()` |
| OSK otwarta | Netflix + OSK | Tryb `osk`; fokus systemowy w aplikacji zostaje (NOACTIVATE), ale wizualnie pole ma tylko `input-active` (kursor + linia 2px), a jedyny biały fokus stoi na klawiszu OSK. Ilustracja: [`mockups/key-netflix-search-osk.html`](mockups/key-netflix-search-osk.html) |
| OSK otwarta | Plex / UI Moonlighta + OSK | Tryb `osk` po przycisku Klawiatura; fokus systemowy zostaje w aplikacji (NOACTIVATE), pole ma własny wskaźnik fokusu aplikacji, a fokus MediaStation stoi na klawiszu OSK. Ten sam panel co nad Netflixem |
| OSK otwarta bez pola | Netflix albo Home + OSK | Tryb `osk` po przycisku Klawiatura bez pola z fokusem (8.25). Ten sam panel z wskazówką „Tu nie ma pola do pisania. Gotowe zamyka klawiaturę.”; jedyny fokus na klawiszu OSK, ring Netflixa i fokus Shella są w tym czasie schowane. Znaki nigdzie nie trafiają. Szczegóły: Interaction Primitives → OSK → Klawiatura bez pola |
| Pasek kontrolek widoczny | Netflix (`watch`) | Pasek Netflixa pokazany przez ↓, ring na jednej z kontrolek; chowa się po 5 s bez klawisza (2026-11-28 (auto)). Klawisze: Interaction Primitives → Odtwarzacz Netflixa (`watch`), W1–W11 |
| Panel kontrolki otwarty | Netflix (`watch`) | Panel Netflixa (dźwięk i napisy, odcinki, prędkość, głośność) nad odtwarzaczem, ring na jednej z jego pozycji. Klawisze: Interaction Primitives → Odtwarzacz Netflixa (`watch`), W1–W11 |

## Interaction Primitives

**Model fokusu**
- Jeden fokus, nawigacja przestrzenna D-padem (Góra/Dół/Lewo/Prawo); `phase: repeat` przewija wiersze.
- Pamięć fokusu per zakładka i per wiersz, oparta na kluczach (`id` aplikacji, klucz tytułu w kolejce), nie na indeksach (AD-16).
- Powrót na Home → ostatni kafelek. Zimny start/wybudzenie → pierwszy kafelek Video, a bez kafelków Video pierwszy kafelek pierwszej niepustej zakładki (kolejność Video, Audio, Game; DW-48). Awaria na pierwszym planie → kafelek Failed. Alt+Tab na ekran główny → fokus tam, gdzie był w shellu, bez nowego `focusRequest`.
- Góra z rzędu zakładek → przycisk aktualizacji, gdy jest widoczny; inaczej nic.
- W Netflixie: w modalu akcje mają pierwszeństwo przed geometrią, fokus zawężony do dialogu; na `/watch` klawisze według „Odtwarzacz Netflixa (`watch`)” niżej: OK pauza, ←/→ ±10 s, ↓ pasek kontrolek z ringiem (DW-159, 2026-11-09; pasek 2026-11-28 (auto)).
- W Netflixie nagłówek `browse` to rząd: odnośniki `nav-*`, ikona i pole wyszukiwania, a na końcu ikona profilu (2026-12-02 (auto), backlog-26, AD-6). OK na ikonie profilu otwiera bramkę profili (State Patterns → Profile gate). Logo, dzwonek i profil dzieci nie dostają ringu.
- Przejście fokusu ok. 150 ms ease-out.

**Scroll Home (wiersz „Do oceny”)** — geometria: `DESIGN.md` → Layout & Spacing
- Spoczynek: wiersz wystaje (peek) spod kafelków; nowa karta nie przejmuje fokusu.
- Dół z kafelka do wiersza: strona przesuwa się w górę, cały wiersz mieści się w title-safe, wszystkie karty wiersza i QR przechodzą w rozmiar „focused”. Header i zakładki mogą zjechać poza ekran.
- Góra z wiersza: strona wraca do spoczynku, fokus na zapamiętany kafelek.

**OK / long-press**
- OK = główna akcja elementu. **AppMenu = long-press OK (`phase: long`) na kafelku w trybie `shell`.**
- OK na kafelku Failed otwiera AppMenu w Shell z fokusem na „Uruchom ponownie”. Stan otwartego AppMenu trzyma Shell jako efemeryczny stan nawigacji (AD-16); otwarcie AppMenu nie jest Intentem. Do Orchestratora idą tylko pozycje menu jako Intents `RestartApp` i `CloseApp`.
- W OSK: `press` wstawia literę, `long` otwiera rząd wariantów (patrz OSK).

**Odtwarzacz Netflixa (`watch`)** — DW-159, 2026-11-09 (auto); pasek kontrolek od 2026-11-28 (auto), wpis 13.2, według pomiaru 13.1 (plan wpisu 13.1, `## Wynik pomiaru`, UM760). Zastępuje decyzję epiki 7 z 2026-10-30 „góra i dół na `watch` nic nie robią”, podjętą bez UX.

**Stan drivera (wpisy 13.7, 13.8 i 13.9, 2026-11-28 (auto)).** Driver ma pasek: ↓ pokazuje go z ringiem na play/pauzie, ←/→ chodzą po rzędzie przycisków z ringiem bez zawijania, OK klika (play/pauza i następny odcinek) albo otwiera panel (dźwięk i napisy, odcinki, prędkość, głośność), w panelu ring chodzi po pozycjach (prędkość ←/→, odcinki i sezony ↑/↓, dźwięk i napisy po kolumnach), OK wybiera pozycję (w panelu głośności ↑/↓ zmieniają wartość o 10 %, a ←/→ i OK nic nie robią), Back zamyka panel i oddaje ring jego przyciskowi, a panel zamknięty przez Netflixa też oddaje ring przyciskowi (W7). Pasek trzyma się przy otwartym panelu (W11). Back na pasku chowa pasek, a pasek bez klawisza chowa się po 5 s razem z ringiem (najpóźniej 6 s). OK na odcinku w panelu odcinków uruchamia go jak klik w Netflixie, a panel i pasek znikają razem ze zmianą tytułu. Stan po wpisie 13.8: ↑ z rzędu przenosi ring na oś czasu, ↓ wraca na kontrolkę, na której ring był, ←/→ na osi przewijają jak przy oglądaniu, a panel głośności działa jak wyżej. Stan po wpisie 13.9: ↓ stawia ring na kontrolce użytej ostatnio przy tym samym tytule (film albo serial; następny odcinek serialu zachowuje pamięć), a bez niej albo gdy pasek jej nie pokazuje, na play/pauzie; pamięć żyje do przeładowania strony, zmiany tytułu i wyjścia z odtwarzacza; zapamiętaną kontrolką może być też oś czasu, a Home, Back i nakładka pamięci nie czyszczą. Wyjście z aplikacji przy pasku albo panelu (Home, Alt+Tab, start innej aplikacji, adopcja, wybudzenie; W8) kończy się jak bez nich: powrót zastaje odcinek na pauzie, bez paska, panelu i ringu, a OK go wznawia. Tabela i W1–W11 niżej opisują zachowanie z paskiem.

Kontrolki, pasek i panele rysuje Netflix; MediaStation nie dokłada własnego menu, tylko klawisze i ring PageRuntime. Klawisze działają według pierwszego wiersza tabeli, który pasuje do ekranu.

| Kontekst (od najwyższego pierwszeństwa) | OK | ← / → | ↓ | ↑ | Back | Ring |
|---|---|---|---|---|---|---|
| **Nakładka przerywająca** („Czy nadal oglądasz?”, ekran po ostatnim odcinku; R18 epiki 7) | Aktywuje przycisk z ringiem | Po przyciskach nakładki | Po przyciskach nakładki | Po przyciskach nakładki | `history.back` | Na głównej akcji nakładki |
| **Panel kontrolki otwarty** (dźwięk i napisy, odcinki, prędkość, głośność) | Wybiera pozycję (W4) | Według panelu (W3) | Według panelu (W3) | Według panelu (W3) | Zamyka panel, ring przechodzi na jego przycisk (W5) | Na pozycji panelu (W9) |
| **Pasek kontrolek widoczny** (pokazany przez ↓, z ringiem; 2026-11-28 (auto)) | Jak klik na kontrolce z ringiem (W1) | Po kontrolkach rzędu; na osi czasu ±10 s (W1, W11) | Z osi czasu do rzędu; w rzędzie nic | Z rzędu na oś czasu; na osi czasu nic | Chowa pasek, zostaje `watch` (W5) | Na kontrolce paska (W10) |
| **Przycisk pominięcia** czołówki albo następnego odcinka widoczny (R5 epiki 7) | Klika przycisk | ±10 s | Pokazuje pasek (W1) | Nic | `history.back` | Na przycisku |
| **Zwykłe oglądanie** (gra albo pauza) | Pauza / wznowienie (R5 epiki 7) | ±10 s | Pokazuje pasek (W1) | Nic | `history.back` | Brak |
| **Ładowanie** (`/watch` bez widoku odtwarzacza) | Nic | Nic | Nic | Nic | `history.back` | Brak |

Reguły W1–W11 to kryteria dla drivera Netflixa i PageRuntime. W1–W10 są decyzjami (auto) z 2026-11-09. Nowe W11 i nowe brzmienie W1, W2, W5, W6, W7 i W10 są z 2026-11-28 (auto); W3 i W9 mają zmiany z tego dnia. W1 i W10 mają zmianę z 2026-12-02 (auto): ring na −10 s i +10 s. Ilustracja paska i panelu: [`mockups/key-netflix-watch-bar.html`](mockups/key-netflix-watch-bar.html).
- **W1 — pasek** (2026-11-28 (auto)). ↓ przy zwykłym oglądaniu albo przy widocznym przycisku pominięcia pokazuje pasek kontrolek Netflixa z ringiem. Odtwarzanie się nie zmienia: grający odcinek gra dalej, zatrzymany stoi. Ring staje na kontrolce użytej ostatnio przy tym tytule, a gdy takiej kontrolki nie ma, na play/pauzie. Pamięć trwa, dopóki strona pokazuje ten tytuł; nowy tytuł i przeładowanie strony ją czyszczą. Kontrolki z ringiem są w dwóch poziomach: oś czasu u góry i rząd przycisków pod nią (W10).
  - **Ruch.** W rzędzie ←/→ przenoszą ring na sąsiednią kontrolkę z ringiem, bez zawijania na końcach; ring pomija kontrolki bez ringu. ↑ z rzędu przenosi ring na oś czasu, a ↓ z osi czasu wraca na kontrolkę rzędu, na której ring był ostatnio. Ring pomija też kontrolkę, której Netflix nie pokazuje przy tym tytule (np. odcinki przy filmie).
  - **OK działa jak klik.** Play/pauza przełącza odtwarzanie, a ring zostaje na tym samym miejscu. Przycisk „Następny odcinek” uruchamia następny odcinek. −10 s i +10 s przewijają o 10 s, a ring zostaje na przycisku (2026-12-02 (auto), W10). Głośność, odcinki, dźwięk i napisy oraz prędkość otwierają swój panel z ringiem w środku (W3). OK na osi czasu pauzuje albo wznawia, jak przy oglądaniu.
  - **Pasek pokazany przez Netflixa.** Pasek, który Netflix pokazuje sam (np. po starcie tytułu, DW-178), nie ma ringu i nie zmienia klawiszy: obowiązuje wiersz pod nim. ↓ daje mu ring, jak wyżej.
- **W2 — góra i głośność** (2026-11-28 (auto)). ↑ poza paskiem, panelem i nakładką nic nie robi. ↑ i ↓ nigdy nie idą do odtwarzacza jako klawisze: odtwarzacz webowy Netflixa zmienia nimi głośność strony. Podstawową głośność daje TV. Głośność odtwarzacza Netflixa zmienia tylko panel głośności z paska (W3); wyciszenie aplikacji w tle (AD-5) jest od niej niezależne. Lista zaufanych klawiszy AD-1 (`Space`, `ArrowLeft`, `ArrowRight`) się nie zmienia: pomiar 13.1 nie znalazł kontrolki, która przyjmuje tylko klawiaturę, więc wpis 13.2 nie prosi wpisu 13.3 o poprawkę AD-1.
- **W3 — ruch w panelu.** W3 opisuje ruch w każdym panelu paska (inne panele niż dźwięk i napisy: 2026-11-28 (auto)). W każdym panelu ←/→ nie przewijają odcinka, a długa lista przewija się wewnątrz panelu tak, że pozycja z ringiem jest cała widoczna.
  - **Dźwięk i napisy** (`control-audio-subtitle`). Ring po otwarciu na obecnym wyborze w kolumnie napisów, bo napisy zmienia się najczęściej. ↑/↓ przesuwają ring po pozycjach kolumny, bez zawijania na końcach. ←/→ przenoszą ring do sąsiedniej kolumny, na jej obecny wybór; strzałka na zewnątrz skrajnej kolumny nic nie robi.
  - **Odcinki** (`selector-episode`). Ring po otwarciu na odcinku, który gra (`episode-pane-item-now-playing`). ↑/↓ po pozycjach listy, bez zawijania; ←/→ nic nie robią. Pierwsza pozycja nad odcinkami to powrót do listy sezonów (`episode-pane-back`): OK na niej pokazuje sezony z ringiem na obecnym sezonie, a OK na sezonie pokazuje jego odcinki z ringiem na pierwszym (na odcinku, który gra, gdy to ten sezon). OK na odcinku uruchamia go jak wybór w Netflixie, a panel i pasek znikają z nowym tytułem. Pozycje mają w Netflixie tylko `onPointerDown`, więc sposób kliknięcia ustala architektura (wpis 13.3), a sprawdza go Vitest.
  - **Prędkość** (`watch-video-speed-controls`). Pięć pozycji w rzędzie. Ring po otwarciu na pozycji aktywnej. ←/→ po pozycjach, bez zawijania; ↑/↓ nic nie robią. OK zmienia prędkość od razu, a panel zostaje (W4).
  - **Głośność** (`watch-video-volume-content`). OK na kontrolce głośności otwiera panel bez zmiany wyciszenia (niezaufany `click()` przełącza wyciszenie, więc driver otwiera panel inaczej; sposób ustala wpis 13.3). Ring na pionowym suwaku. ↑ i ↓ zmieniają głośność odtwarzacza o 10 % skali na naciśnięcie, od obecnej wartości, w granicach 0–100 %; przytrzymanie (`phase: repeat`) powtarza krok. ←/→ i OK nic nie robią. Wyciszenia z pilota nie ma: głośność 0 % wycisza odtwarzacz, a podstawowe wyciszenie daje TV.
- **W4 — wybór.** OK wybiera pozycję z ringiem tak jak klik w Netflixie: znacznik wyboru przechodzi na nią, a dźwięk albo napisy zmieniają się od razu. Panel zostaje otwarty, ring na wybranej pozycji, więc da się od razu zmienić drugą kolumnę. OK na pozycji już wybranej nic nie zmienia. W panelu OK nie pauzuje.
- **W5 — Back** (2026-11-28 (auto)). Back w panelu zamyka panel i przenosi ring na jego przycisk na pasku; pasek zostaje, a licznik chowania (W11) startuje od nowa. Back na pasku chowa pasek razem z ringiem i zostaje na `watch`; ring przechodzi na przycisk pominięcia, jeśli jest widoczny. Dopiero przy schowanym pasku Back robi `history.back`. Żaden z tych kroków nie zmienia odtwarzania.
- **W6 — pierwszeństwo** (łańcuch 2026-11-28 (auto)). Nakładka przerywająca > panel > pasek > przycisk pominięcia > zwykłe oglądanie. Przy nakładce ↓ chodzi po jej przyciskach i nie pokazuje paska. Nakładka, która pojawi się przy otwartym panelu albo widocznym pasku, zabiera ring na swoją główną akcję. Panel się zamyka, MediaStation nie pokazuje już paska, a po nakładce żaden z nich nie wraca. Przycisk pominięcia, który pojawi się przy otwartym panelu albo widocznym pasku, nie zabiera ringu: OK dalej działa na panelu albo pasku, a gdy pasek się schowa, ring przechodzi na przycisk, jeśli wciąż jest widoczny. Przy nakładce i przycisku pominięcia naraz ring i OK należą do nakładki, a ←/→ chodzą po jej przyciskach. Nakładka czeka na odpowiedź jak modal (Model fokusu), a przycisk pod nią może być niewidoczny. Gdyby pierwszeństwo miał przycisk, pierwsze OK pominęłoby czołówkę albo uruchomiło następny odcinek zamiast odpowiedzieć na „Czy nadal oglądasz?”. Rozstrzygnięcie 2026-11-11 (auto): obowiązuje ta kolejność. Stan kodu po wpisie 13.6 (2026-11-28 (auto)): driver ma kolejność nakładka > panel > pasek > przycisk pominięcia > oglądanie (AD-6, DW-219 `done`).
- **W7 — zamknięcie panelu** (2026-11-28 (auto)). MediaStation zamyka panel tylko przez Back (W5), wyjście z aplikacji (W8) i nakładkę (W6). Jeśli Netflix zamknie go sam (np. koniec odcinka), ring przechodzi na przycisk tego panelu na pasku, a pasek zostaje według W11. Jeśli Netflix schował też pasek, ring znika. Ring nigdy nie zostaje na niewidocznej pozycji; klawisze działają według wiersza pod panelem.
  - **Nieudane zamknięcie** (DW-201, 2026-11-11 (auto); z paskiem 2026-11-28 (auto)). Panel, który zamyka MediaStation, od razu liczy się jako zamknięty, nawet jeśli Netflix jeszcze go rysuje. Ring przechodzi na przycisk panelu na pasku, a klawisze działają według wiersza „Pasek kontrolek widoczny”. Dopóki Netflix rysuje zamykany panel, OK na tym przycisku przez pierwsze ok. 2 s nic nie robi. Gdy panel nie zniknie w tym czasie, MediaStation raz ponawia zamknięcie, gdy strona jest widoczna. Panel, który zostaje także po ponowieniu (np. trzyma go kursor myszy, której w kiosku nikt nie używa), nie ma ringu i nie przejmuje klawiszy. OK na jego przycisku bierze go z powrotem z ringiem, jak przy otwarciu. Back na pasku chowa pasek, a następne Back robi `history.back`, więc panel, którego nie da się zamknąć, nie więzi użytkownika w odtwarzaczu.
- **W8 — wyjście z aplikacji.** Każde opuszczenie Netflixa przy otwartym panelu albo widocznym pasku (Home, Alt+Tab na ekran główny, start innej aplikacji, adopcja, wybudzenie; R7 epiki 7) kończy się tak samo jak bez nich: powrót zastaje odcinek na pauzie, bez panelu, bez paska i bez ringu, a OK go wznawia.
- **W9 — ring.** Na kontrolce paska i na pozycji panelu `{components.focus-ring-injected}`, a gdy kontener przycina zewnętrzny pierścień (np. przewijana lista), `{components.focus-ring-injected-inset}`: ring jest widoczny z czterech stron. Na osi czasu ring obejmuje całą oś (`timeline`), a uchwyt pokazuje pozycję odcinka. Pokazanie paska, otwarcie panelu i ruch ringu nie przewijają strony ani obrazu. Poza paskiem z ringiem, panelem, nakładką i przyciskiem pominięcia odtwarzacz nie ma ringu (S17 odbioru epiki 7, DW-131). Białą ramkę wokół otwartego panelu rysuje Netflix. To obramowanie panelu, a nie drugi fokus: wskazuje cały panel, a pozycję wskazuje tylko ring. MediaStation nie zmienia wyglądu elementów Netflixa (DW-177, 2026-11-11 (auto); J5.3 odbioru epiki 12 bez zastrzeżeń). Kontrast ringu na tle panelu: `DESIGN.md` → `focus-ring-injected-inset`.
- **W10 — kontrolki z ringiem i bez ringu** (2026-11-28 (auto); zastępuje W10 z 2026-11-09 „reszta kontrolek bez mapowania”). Tabela niżej podaje każdą kontrolkę paska z tabeli pomiaru 13.1, w kolejności od lewej. Tak CAP-8 („D-pad wystarcza do każdej akcji”) obejmuje pasek odtwarzacza.
  - **Zmiana 2026-12-02 (auto)** (story backlog-28, MED-13). −10 s i +10 s dostają ring. Powód: D-pad ma przechodzić przez wszystkie przyciski przewijania na pasku, tak jak przez inne kontrolki rzędu, a OK na nich przewija o 10 s. ←/→ przy oglądaniu i na osi czasu nadal przewijają o ±10 s (W11). Rząd ma przez to dwa kroki więcej. Ta zmiana zastępuje powód „bez ringu” z 2026-11-28 (auto) („tę samą akcję dają ←/→; bez ringu rząd ma mniej kroków”). Pozostałe wiersze tabeli bez zmian.

  | Kontrolka | `data-uia` | Ring | OK (z ringiem) / powód (bez ringu) |
  |---|---|---|---|
  | Wstecz | `control-nav-back` | Bez ringu | Wychodzi z `watch`, a to samo daje klawisz Back (W5) |
  | Zgłoś problem | `control-flag` | Bez ringu | Zgłoszenie problemu nie jest akcją z kanapy; dialog `report-a-problem` poza zakresem pilota (Deferred) |
  | Oś czasu | `timeline` (`timeline-bar`, `timeline-knob`) | Ring, poziom górny | ←/→ ±10 s (W11); OK pauzuje i wznawia (W1) |
  | Play / pauza | `control-play-pause-play`, `control-play-pause-pause` | Ring | Przełącza odtwarzanie; ring zostaje na przycisku, gdy Netflix zmienia `data-uia` |
  | −10 s | `control-back10` | Ring (2026-12-02 (auto)) | Przewija o 10 s wstecz jak klik w Netflixie; ring zostaje na przycisku, a pasek liczy czas chowania od nowa (W11) |
  | +10 s | `control-forward10` | Ring (2026-12-02 (auto)) | Przewija o 10 s do przodu; reszta jak −10 s |
  | Głośność | `control-volume-high`, `-low`, `-off` | Ring | Otwiera panel głośności bez zmiany wyciszenia (W3) |
  | Następny odcinek | `control-next` | Ring | Uruchamia następny odcinek (W1) |
  | Odcinki | `control-episodes` | Ring | Otwiera panel odcinków (W3) |
  | Dźwięk i napisy | `control-audio-subtitle` | Ring | Otwiera panel dźwięku i napisów (W3) |
  | Prędkość | `control-speed` | Ring | Otwiera panel prędkości (W3) |
  | Pełny ekran | `control-fullscreen-enter` | Bez ringu | Nie reaguje na niezaufane zdarzenia (pełny ekran wymaga gestu użytkownika), a kiosk jest zawsze na pełnym ekranie |

  Rząd przycisków z ringiem: play/pauza, −10 s, +10 s, głośność, następny odcinek, odcinki, dźwięk i napisy, prędkość. Żadna kontrolka nie przyjmuje tylko klawiatury (pomiar 13.1, punkt 6), więc żadna nie czeka na zaufany klawisz spoza AD-1.
- **W11 — czas chowania i oś czasu** (2026-11-28 (auto)). Pasek z ringiem chowa się razem z ringiem po 5 s bez klawisza. Każdy klawisz na pasku liczy czas od nowa. Netflix chowa pasek ok. 2,5 s po ostatnim ruchu wskaźnika (pomiar 13.1: 2561–2887 ms), ale pilot jest wolniejszy niż mysz, a Eliza musi zdążyć przeczytać ikony z kanapy. Przy otwartym panelu pasek i panel się nie chowają. Panel zamyka Back, wybór, który zmienia tytuł, albo Netflix. Po schowaniu klawisze działają według wiersza pod paskiem, a pamięć ostatniej kontrolki zostaje (W1). Na osi czasu ←/→ przewijają o ±10 s zaufanymi klawiszami AD-1, jak przy oglądaniu. Przytrzymanie (`phase: repeat`) powtarza krok ±10 s przy każdym zdarzeniu `repeat`, bez przyspieszenia, i liczy czas chowania od nowa. W rzędzie przycisków `repeat` nic nie robi, żeby ring nie przebiegł przez cały rząd. Skok do punktu osi naciśnięciem wskaźnika nie jest akcją pilota.

**Back**

| Kontekst | Back |
|---|---|
| Netflix `watch`, panel kontrolki otwarty | Zamyka panel, ring przechodzi na jego przycisk na pasku; odtwarzanie się nie zmienia (W5) |
| Netflix `watch`, pasek kontrolek widoczny (z ringiem; 2026-11-28 (auto)) | Chowa pasek, zostaje `watch`; odtwarzanie bez zmiany (W5) |
| Netflix `watch` | `history.back`, także przy przycisku pominięcia i nakładce przerywającej |
| Netflix `modal` / `title` | Zamknięcie |
| Netflix `search` | → `browse` |
| Netflix `browse` / `profiles` (`root:true`) | → Home (Netflix w Background na pauzie); jeśli strona nie potwierdzi obsługi Back w ~500 ms, host wraca na Home. Back nie otwiera bramki profili; do zmiany profilu służy ikona profilu w nagłówku (2026-12-02 (auto), backlog-26) |
| Moonlight | `back=key:Escape` — Back idzie do gry, a w trybie aplikacji poza streamem do UI Moonlighta; klawisz Home to jedyne wyjście na ekran główny, które zostawia Moonlight żywy |
| Plex / natywne | `back=home` |
| OSK — rząd wariantów otwarty | Zamyka rząd wariantów, fokus wraca na klawisz bazowy |
| OSK | Zamyka OSK; w Netflixie fokus PageRuntime na wyniki, w Plexie i UI Moonlighta fokus aplikacji zostaje na polu. OSK bez pola: fokus wraca tam, gdzie był przed otwarciem (Netflix i ekran główny) |
| AppMenu | Zamyka menu, fokus na kafelek |
| Home (shell) | Brak akcji |

**Klawisz Home** — zawsze połykany przez MediaStation. Krótki Home działa na zwolnieniu klawisza, przed `timing.longPressMs` (sample: 600 ms), i zawsze ratuje: z aplikacji chowa ją (pause, jeśli aplikacja to wspiera → mute → minimize) i pokazuje Home. Z OSK/AppMenu: zamyka nakładkę i pokazuje Home. Działa też przy zerwanym CDP i nad obcym oknem (tylko Home z pilota). Po Alt+Tab na okno MediaStation Home nie jest potrzebny: pilot steruje oknem na wierzchu (State Patterns → Przełączenie okna poza pilotem).
- **Długi Home = klawisz Windows** (2026-12-03 (auto), backlog-29, AD-8). Home trzymany do progu `timing.longPressMs` otwiera menu Start Windows, tak jak klawisz Windows na klawiaturze. MediaStation nie zmienia wtedy stanu, trybu, dźwięku ani OSK: nie pokazuje ekranu głównego i nie zamyka OSK ani AppMenu. Długi Home działa w każdym trybie, a z pilota także nad obcym oknem. Gdy użytkownik wybierze w menu Start okno MediaStation albo okno aplikacji, działa przełączenie poza pilotem (State Patterns → Przełączenie okna poza pilotem). Kombinacja Home na gamepadzie nie ma fazy długiej: działa od razu jak krótki Home.
- **Krótki Home przychodzi na zwolnieniu**, więc ekran główny pojawia się później o czas naciśnięcia (zwykle ok. 100–200 ms). Przyjęte: jeden przycisk ma dwa skutki, a skutek wybiera czas trzymania.

**Pointer** — w `shell` zablokowany. W `osk` dozwolony (żyroskop; override AD-8): kursor przenosi ten sam jedyny fokus, pod wskaźnikiem jest `focus-pill`. W `app` wg polityki z `apps.json`: Moonlight i Plex/natywne — dozwolony; Netflix — D-pad. Kursor przy OSK od 8.23 (DW-287, DW-297, AD-8 „Kursor stoi tam, gdzie go zostawiono”; 2026-11-15 (auto)):
- **Kursor stoi tam, gdzie go zostawiono.** Otwarcie OSK nie przesuwa kursora. Żadne zamknięcie („Gotowe”, Back, Klawiatura, utrata pola, Home) nie odsuwa go w róg ani nigdzie indziej. Odsunięcie w róg z 8.15 użytkownik ocenił jako obejście i już go nie ma.
- **Ograniczenie od wejścia do okna.** Kursor, który przy otwarciu stoi poza oknem OSK, zostaje tam. Ograniczenie do okna (`ClipCursor`) działa od chwili, gdy kursor wejdzie do okna; kursor, który już w nim stoi, jest ograniczony od razu. Od wejścia kursor nie wychodzi z okna aż do zamknięcia OSK (R5). Kliknięcie poza OSK jest połykane także przed wejściem kursora do okna, również pierwsze po ponownym otwarciu (AD-8).
- **W Netflixie ukryty kursor nie najeżdża treści.** Kursor jest ukryty od startu strony i po 3 s bezruchu. Ukryty, a przy otwartej OSK zawsze, nie uruchamia najechania na kartach. Podgląd miniaturki nie rusza więc ani przy otwarciu klawiatury nad nią, ani po jej zamknięciu. Zamknięcie OSK chowa kursor.
- **Mysz w Netflixie** (wyjście awaryjne autora; Eliza ma D-pad). Ruch myszy pokazuje kursor i przywraca najechanie. Po zamknięciu klawiatury robi to dopiero drugi ruch, bo pierwszy tylko ustala punkt odniesienia. Pierwszy klik albo obrót kółka przy ukrytym kursorze tylko go budzi i nie klika treści. Podgląd pod nieruchomą myszą zwija się po 3 s, gdy kursor się schowa. To świadoma cena tej reguły (AD-8, „Ryzyka przyjęte”).
- Otwarte: kółko przy otwartej OSK z kursorem poza oknem przewija wyniki pod klawiaturą (DW-295, Winston), a drganie żyroskopu po zamknięciu może obudzić najechanie (DW-296, odbiór UM760).

**OSK** — ilustracja: [`mockups/key-netflix-search-osk.html`](mockups/key-netflix-search-osk.html)
1. Otwiera się automatycznie na `textFocus{active}` w serwisie webowym (np. OK na polu wyszukiwania Netflixa). Przycisk Klawiatura na pilocie otwiera ją zawsze: w Plexie i UI Moonlighta (lista hostów, dialogi; Eliza najpierw ustawia fokus aplikacji na polu), a od 8.25 także w Netflixie bez pola i na ekranie głównym (Klawiatura bez pola, niżej). Ponowne wciśnięcie Klawiatury zamyka OSK. W trakcie sesji streamu Moonlight OSK nie jest wspierana.
2. Inwentarz klawiszy: QWERTY; „Usuń” (backspace); „Spacja”; „123” (przełącza na panel cyfr i symboli `@ . _ -` i z powrotem); „Gotowe”. Klawisze z wariantami (a c e l n o s z) mają mały znacznik w rogu.
3. Wybór strzałkami albo kursorem żyroskopu, zatwierdzenie OK. Pole w Netflixie pokazuje kursor tekstowy i linię `input-active`, bez białego ringu.
4. **Krótki OK (`phase: press`)** wstawia literę. **Długi OK (`phase: long`)** na klawiszu z wariantami otwiera rząd wariantów (np. a → ą, z → ź ż) bez wstawiania litery bazowej, z fokusem na pierwszym wariancie; OK wstawia wariant i zamyka rząd; Back zamyka rząd bez wstawiania.
5. „Gotowe” lub Back zamyka OSK; w Netflixie fokus PageRuntime przechodzi do wyników, w Plexie i UI Moonlighta fokus aplikacji zostaje na polu. Po OSK bez pola fokus wraca tam, gdzie był przed otwarciem.
6. Wariant logowania (autor, raz, przy konfiguracji lub po wylogowaniu): panel z `@` i cyframi pod ręką, pole hasła maskowane. Nie jest osobnym journey.

**Klawiatura bez pola** (8.25, DW-286, R8; 2026-11-15 (auto), ran on UM760). Na odbiorze rundy 2 (B14) przycisk Klawiatura bez pola z fokusem nic nie otwierał i służył tylko do zamykania. Użytkownik chce, żeby „otwierał i zamykał klawiaturę zawsze, w każdej sytuacji”. Rozstrzygnięcia:
- **Przełącznik działa zawsze.** Klawiatura otwiera OSK w każdym trybie i nad każdą aplikacją, a przy otwartej OSK ją zamyka. Dotyczy to Netflixa z polem i bez pola, Plexa i UI Moonlighta (jak dotąd) i ekranu głównego. Panel, fokus startowy, klawisze i zamknięcia (Back, „Gotowe”, Klawiatura, Home) są te same co przy polu.
- **OSK z polem i bez pola.** OSK ma pole, gdy aplikacja docelowa zgłosiła pole z fokusem (`textFocus`), w chwili otwarcia albo później. Nad Plexem i UI Moonlighta MediaStation nie wie, czy pole ma fokus. Tam OSK działa jak dotąd: znaki idą do okna aplikacji, bez wskazówki, a pole ustawia Eliza przed otwarciem.
- **Bez pola tekst nie trafia nigdzie.** Litery, „Spacja” i „Usuń” bez pola nic nie zmieniają. Nie czekają w buforze na późniejsze pole i nie idą do strony jako klawisze, które uruchomiłyby skróty Netflixa (np. pauzę). Nie trafiają też do innego okna ani do logu (R7). Panel reaguje na naciśnięcia jak zwykle, więc nie wygląda na zawieszony.
- **Wskazówka.** OSK bez pola pokazuje nad klawiszami jedną linię: „Tu nie ma pola do pisania. Gotowe zamyka klawiaturę.” (`DESIGN.md` → `osk-hint`). Linia nie jest fokusowalna i znika, gdy pojawi się pole.
- **Pole, które pojawi się przy otwartej OSK.** Może to być późny autofokus Netflixa albo pole wyszukiwania z punktu niżej. OSK przejmuje je bez zamykania i bez ponownego otwarcia. Wskazówka znika, pole dostaje `input-active`, fokus zostaje na tym samym klawiszu, a następny znak trafia do pola.
- **Netflix, ekran wyszukiwania (`search`).** Klawiatura bez pola, np. z fokusem na wynikach po „Gotowe”, oddaje fokus polu wyszukiwania z zapytaniem, z kursorem tekstowym na końcu. OSK przejmuje pole jak wyżej, więc Eliza poprawia zapytanie bez wracania D-padem na pole. Na każdym innym ekranie Netflixa OSK otwiera się bez pola: MediaStation nie otwiera wyszukiwania za Elizę i nie zmienia ekranu.
- **Utrata pola.** OSK, która ma pole, zamyka się po jego utracie jak dotąd, tak jak po „Gotowe” (DW-227). OSK bez pola nie ma czego stracić, więc utrata fokusu na stronie jej nie zamyka. Zamyka ją Eliza (Back, „Gotowe”, Klawiatura, Home) albo wyjście z aplikacji (R6).
- **Zamknięcie OSK bez pola.** Fokus wraca tam, gdzie był przed otwarciem: ring Netflixa na tę samą kartę, fokus Shella na ten sam element. Przejście na wyniki (J3) dotyczy tylko OSK z polem. Kursor nie zmienia położenia (Pointer).
- **Ekran główny.** Nad Home OSK otwiera się bez pola, bo w MVP Shell nie ma pól. Na ekranie jest jeden fokus: na czas OSK Shell nie rysuje swojego, a po zamknięciu fokus wraca na ten sam element. Otwarte AppMenu zamyka się przy otwarciu OSK, bo naraz jest tylko jedna nakładka (Information Architecture). Home zamyka OSK i zostaje na ekranie głównym. Wpisać nie ma tu czego, ale przycisk działa wszędzie tak samo, więc nigdy nie wygląda na zepsuty, a wskazówka mówi, dlaczego nic się nie wpisuje. Przyszłe pola Shella dostaną tę samą OSK z polem.
- **Kolejność, gdyby budowa musiała ciąć zakres.** Najpierw przełącznik, brak tekstu bez pola i jeden fokus, także nad Home. Potem pole wyszukiwania na `search`, na końcu wskazówka. Bez dwóch ostatnich OSK bez pola działa, ale milczy: to stan przejściowy, nie docelowy.
- **Odrzucone.** Otwieranie wyszukiwania Netflixa z `browse` i innych ekranów: zmienia ekran, o co użytkownik nie prosił, i robi z Klawiatury przycisk „Szukaj”. Bufor znaków do pojawienia się pola: przeczy R2 (bez bufora) i prywatności (R7). Znaki wysyłane do strony jako klawisze: skróty Netflixa i zamknięta lista zaufanych klawiszy (AD-1). Wygaszone klawisze bez pola: panel wyglądałby na zepsuty, a pole może pojawić się w każdej chwili. Klawiatura na Home bez skutku: przeczy słowom „zawsze, w każdej sytuacji”. Samoczynne zamknięcie OSK bez pola po czasie: zamyka ją Eliza.

## Accessibility Floor

- Wszystko z D-pada: każda akcja osiągalna strzałkami + OK/Back/Home (OSK w Plexie i UI Moonlighta także przyciskiem Klawiatura, który otwiera ją wszędzie), na odtwarzaczu Netflixa także kontrolki paska z ringiem: napisy, język dźwięku, odcinki, prędkość, głośność odtwarzacza i oś czasu (W1–W11, 2026-11-28 (auto)), a na `browse` także zmiana profilu przez ikonę profilu w nagłówku (2026-12-02 (auto)); nic nie wymaga celowania.
- Dokładnie jeden fokus, widoczny z 3 m i rozpoznawalny bez koloru (obrys + skala na kafelku; odwrócona pigułka na małych kontrolkach; obrys + ciemna obwódka w Netflixie). Ramka, którą Netflix rysuje wokół swojego panelu na `watch`, nie jest fokusem (W9). Świadomy wyjątek: przy OSK nad Plexem i UI Moonlighta pole aplikacji zachowuje własny wskaźnik fokusu, bo MediaStation go nie rysuje. Kontrast fokusu (non-text) ≥ 3:1 wobec przyległych kolorów, także na jasnym artworku (`DESIGN.md` → Colors).
- Akcje i treść z fokusem w title-safe 5% (96px / 54px) — overscan TV ich nie utnie.
- Tekst ≥ 24px; kontrast tekstu ≥ 5.5:1 (`DESIGN.md` → Colors).
- Stan nigdy tylko kolorem: kropka `{colors.accent}` przy kafelku zawsze z tekstem („W tle”). Świadomy wyjątek: kropka na zakładce jest skrótem bez tekstu, bo pełny stan stoi na kafelku.
- Long-press nigdy nie jest jedyną drogą do naprawy: Failed + OK otwiera AppMenu. Świadomy wyjątek: polskie znaki w OSK tylko przez long-press; klawisze z wariantami mają znacznik.
- Brak autoplay i ruchu w shellu poza przejściem fokusu i scrollem wiersza „Do oceny” (Netflix ma własne podglądy, poza naszą kontrolą); nic nie zmienia się pod fokusem samo z siebie (nowa karta nie kradnie fokusu).
- Dźwięk: jedna aplikacja słyszalna naraz (audio focus); w tle wyciszone.

## Key Flows

### J1 — „Wieczór z Pamiętnikami” (Eliza, wieczór, dziecko śpi)

Ilustracja: [`mockups/key-home-video.html`](mockups/key-home-video.html) (Home po powrocie: Netflix w tle, wiersz „Do oceny”, fokus na „Ocenione”).

1. Eliza włącza TV pilotem TV; wejście domyślne to MediaStation. Bierze G20S — PC się wybudza.
2. Home: zakładka Video, fokus na kafelku Netflix (ruch skali i biały obrys widać z kanapy).
3. OK → Netflix (Starting → Foreground), pełny ekran, bez śladu przeglądarki. Na ekranie profili fokus stoi na ostatnio używanym profilu; Eliza wybiera profil jednym OK.
4. D-padem z wstrzykniętym fokusem znajduje „Pamiętniki wampirów”, ostatni odcinek sezonu; OK — odtwarzanie.
5. Odcinek dobiega ≥ 90% → tytuł trafia do kolejki ocen (`lastInSeason`).
6. Back → Back… aż do `browse` (root) → Home. Netflix w tle, na pauzie, wyciszony.
7. **Kulminacja:** fokus stoi na Netflixie, a pod spodem wystaje wiersz „Do oceny” z kartą „Pamiętniki wampirów”. Eliza schodzi D-padem w dół: strona przesuwa się, QR rośnie. Skanuje telefonem, ocenia na Filmwebie, OK na „Ocenione”; karta znika.

Awaria: Netflix pada w trakcie → MediaStation sama wraca na Home z fokusem na kafelku Failed → J4. Limit/błąd Netflixa → ekran Netflixa, fokus na „Spróbuj ponownie”.

### J2 — „Przejęcie pilota” (Eliza → autor → Eliza)

Ilustracja: [`mockups/key-home-game.html`](mockups/key-home-game.html) (zakładka Game, kafelek Moonlight, kropka „w tle” na zakładce Video).

1. Netflix gra (J1, krok 4). Autor bierze pilota: klawisz Home → Netflix pauzuje, wycisza się, chowa.
2. Home: kafelek Netflix „W tle”. Góra → zakładki, Prawo → Game → kafelek Moonlight → OK.
3. Moonlight startuje (okno po 1–2 s). Kafelek bez `host` i `app` (np. „PC”, backlog-30) otwiera okno Moonlight z listą hostów, a autor wybiera hosta i grę. Kafelek z `host` i `app` od razu otwiera stream (borderless). Back idzie do gry.
4. Autor idzie jeść, oddaje pilota. Eliza: klawisz Home → Moonlight chowa się i wycisza (sesja przeżywa minimalizację); kropka na zakładce Game.
5. Zakładka Video, fokus na ostatnim kafelku (Netflix) → OK.
6. **Kulminacja:** Netflix wraca dokładnie tam, gdzie był — na pauzie; OK wznawia. Nic nie zostało zamknięte.

Awaria: Netflix > 30 min w tle → `page-error` (D7361) → driver przeładowuje `/watch`, odcinek stoi na pozycji pamiętanej przez Netflixa, a OK go wznawia. Limit ekranów Netflixa (po zamknięciu w trakcie odtwarzania slot jest zajęty jeszcze 1–2 min) → ekran limitu Netflixa, fokus na głównej akcji.

### J3 — Wyszukiwanie przez OSK (Eliza, tytuł z rolek / Filmwebu)

Ilustracja: [`mockups/key-netflix-search-osk.html`](mockups/key-netflix-search-osk.html) (OSK nad wyszukiwarką Netflixa, rząd wariantów, fokus na pierwszym wyniku po „Gotowe”).

Wyszukiwarka to wyszukiwarka Netflixa; MediaStation nie ma własnej. Eliza wchodzi w Netflixa kafelkiem z Home, a MediaStation dostarcza tylko klawiaturę ekranową do pola Netflixa.

1. Eliza w Netflixie przechodzi D-padem do wyszukiwania; OK na polu tekstowym.
2. `textFocus` → OSK MediaStation nad Netflixem (tryb `osk`); pole przechodzi w `input-active`, fokus na klawiszu OSK.
3. Wpisuje litery strzałkami albo kursorem żyroskopu, OK; polski znak — długi OK na klawiszu ze znacznikiem, wybór wariantu, OK. Literówka — „Usuń”; kolejne słowo — „Spacja”.
4. Każdy znak idzie od razu do Netflixa → `/search?q=` aktualizuje wyniki.
5. „Gotowe” (albo Back) zamyka OSK.
6. **Kulminacja:** fokus PageRuntime ląduje na pierwszym wyniku; OK → tytuł.

Wyjątki: wyczyszczone pole → Netflix wraca do `/browse`. Brak wyników → ekran Netflixa as-is.

### J4 — „Netflix nie odpowiada” (Eliza, sama, bez autora)

Ilustracja: [`mockups/key-home-failed-appmenu.html`](mockups/key-home-failed-appmenu.html) (kafelek Failed → AppMenu z fokusem na „Uruchom ponownie” → Starting).

1. Eliza jest na Home (wróciła sama albo MediaStation wróciła za nią po awarii na pierwszym planie); kafelek Netflix w stanie Failed: chip „Nie odpowiada”, linia „Coś się zacięło. Wciśnij OK”.
2. OK na kafelku → AppMenu z fokusem na „Uruchom ponownie”.
3. OK → Stopping → Starting („Uruchamiam…” / „Chwilka…”).
4. **Kulminacja:** Netflix startuje na pierwszy plan — naprawa jednym OK, bez Menedżera zadań.

Awaria: restart znów kończy się Failed → kafelek wraca do Failed; „Zamknij” w AppMenu zostaje jako druga opcja (brak dalszej eskalacji w MVP).

### J5 — „Napisy do oryginału” (Eliza, wieczór, film z dźwiękiem po angielsku)

Dodane 2026-11-09 (auto) dla DW-159; kroki 2 i 5 przez pasek kontrolek od 2026-11-28 (auto). Mapowanie klawiszy: Interaction Primitives → Odtwarzacz Netflixa (`watch`). Ilustracja: [`mockups/key-netflix-watch-bar.html`](mockups/key-netflix-watch-bar.html).

1. Film gra (J1, krok 4) z oryginalnym dźwiękiem, bez napisów; Eliza chce polskich napisów.
2. ↓ — pokazuje się pasek kontrolek Netflixa, ring stoi na play/pauzie (przy tym tytule Eliza nie użyła jeszcze żadnej kontrolki), film gra dalej. → do przycisku dźwięku i napisów (przez −10 s, +10 s i głośność, od 2026-12-02 (auto); kontrolki, których Netflix przy filmie nie pokazuje, ring pomija, W1), OK — nad paskiem otwiera się panel dźwięku i napisów; ring stoi na obecnym wyborze napisów (wyłączone).
3. ↓ do polskich napisów, OK — napisy pojawiają się od razu, znacznik przechodzi na nie, panel zostaje otwarty.
4. Gdyby wolała lektora: strzałka w bok do kolumny dźwięku, ↑/↓ do lektora, OK.
5. Back — panel znika, ring wraca na przycisk dźwięku i napisów. Drugie Back chowa pasek; bez klawisza pasek chowa się sam po 5 s. Na obrazie nie ma ringu.
6. **Kulminacja:** Eliza ogląda dalej z napisami, bez myszy i bez wychodzenia z filmu; OK pauzuje, a ←/→ przewijają jak wcześniej. Przy następnej zmianie napisów albo dźwięku ↓ stawia ring od razu na przycisku dźwięku i napisów, więc panel jest dwa klawisze od oglądania.

Wyjątki: „Czy nadal oglądasz?” przy otwartym panelu albo widocznym pasku → panel i pasek znikają, ring na głównej akcji nakładki (W6). Home przy otwartym panelu → po powrocie film stoi na pauzie bez panelu i paska, OK wznawia (W8).

## „Do oceny”

| Reguła | Wartość |
|---|---|
| Film | Do kolejki po ≥ 90% (0.9) |
| Serial | Po odcinku `lastInSeason` obejrzanym ≥ 90% |
| Fallback (`lastInSeason == null`) | Rekord `pending`; karta po **`ratingPendingDays = 7`** dniach bez kolejnego odcinka obejrzanego ≥ 90% |
| Kolejka | Oparta na kluczach: każdy klucz trafia do kolejki tylko raz; statusy `pending\|queued\|rated\|skipped` (AD-12) |

Odrzucone (forge): Filmweb na TV, ocena z pilota, karta tylko dla profilu Elizy, IMDb.

## Inspiration & Anti-patterns

- **Z Google TV / Apple TV:** zakładki + rzędy kafelków, biały fokus z liftem, odwrócona pigułka na małych kontrolkach, peek i scroll wierszy, ciemne tło, zero chromu systemowego.
- **Kontekst gustu Elizy:** YouTube, rodzinne zdjęcia (zdjęcia jako tło — deferred).
- **Odrzucone:** reklamy i kafelki marketingowe, widgety rekomendacji; kursor, okna, pulpit, celowanie, wyjście na pulpit, nakładające się dźwięki.

## Deferred / poza MVP

- Przełącznik aplikacji. Od 2026-12-03 (auto) przytrzymanie Home daje klawisz Windows (backlog-29, AD-8), więc przełącznik potrzebuje innego gestu albo przycisku.
- Toast z QR nad playerem (w MVP kulminacja na Home).
- Widgety rekomendacji / continue watching.
- Kafelki Moonlight per host / per gra z customową grafiką; Vibepollo per gra.
- Rodzinne zdjęcia jako tło Home.
- Właściwe logo (w MVP placeholder).
- OSK w trakcie sesji streamu Moonlight.
- Undo po „Pomiń” / „Ocenione”.
- Zgłoszenie problemu z pilota na odtwarzaczu Netflixa (`control-flag` bez ringu, W10). Prędkość odtwarzania weszła do reguł paska 2026-11-28 (auto): W3, W10.

## Kierunek docelowy: pasek kontrolek odtwarzacza

**Historia.** Od 2026-11-28 (auto) obowiązują reguły paska w Interaction Primitives → Odtwarzacz Netflixa (`watch`), W1–W11, oparte na pomiarze 13.1 (warunek wstępny 1). Wpis 13.2 zamknął warunek wstępny 3, a warunek 2 należy do wpisu 13.3 (architektura). Ta sekcja zostaje jako zapis kierunku z 2026-11-11; przy sprzeczności wygrywają W1–W11.

DW-198, 2026-11-11 (auto). Uwaga użytkownika z odbioru epiki 12 (UM760, 2026-11-11): focus ma chodzić po kontrolkach odtwarzacza (play, następny odcinek, głośność, przewijanie, odcinki), OK wybiera kontrolkę i dopiero wtedy pokazuje się jej panel; „nie na teraz, ale w wersji ostatecznej”. To kierunek dla epiki, która go zbuduje. Do jej budowy obowiązują bez zmian W1–W10 i tabela kontekstów (Interaction Primitives → Odtwarzacz Netflixa). Epikę wybiera Sofia; rekomendacja UX w DW-198.

- **Model.** ↓ przy zwykłym oglądaniu pokazuje pasek kontrolek Netflixa z ringiem na kontrolce, zamiast od razu otwierać panel. Ring obejmuje kontrolki: play/pauza, następny odcinek, głośność, oś czasu (przewijanie), odcinki, dźwięk i napisy, a także prędkość, jeśli Netflix ją pokazuje. Pełny ekran (kiosk zawsze go ma) i zgłoszenie problemu zostają bez ringu. ←/→ przesuwają ring po rzędzie przycisków, a ↑/↓ przenoszą go między osią czasu a rzędem przycisków. OK działa jak klik: play/pauza przełącza, następny odcinek go uruchamia, a kontrolka z panelem (odcinki, dźwięk i napisy, prędkość, głośność) otwiera swój panel z ringiem w środku. Na osi czasu ←/→ przewijają jak przy oglądaniu. Ring staje na kontrolce użytej ostatnio przy tym tytule, a bez niej na play/pauzie. Dzięki temu po pierwszym użyciu napisy są dwa klawisze od oglądania.
- **Panel kontrolki.** Ruch i wybór w panelu jak W3 i W4, ring jak W9. Back z panelu przenosi ring na jego przycisk na pasku, a Back na pasku chowa pasek i zostaje na `watch`. Dopiero przy schowanym pasku Back robi `history.back`. Panel zamknięty przez Netflixa oddaje ring przyciskowi, a przy schowanym pasku ring znika (ring nigdy na niewidocznej pozycji, jak W7). Panel, którego Netflix nie zamknął (W7, DW-201), nie wyprowadza więc z odcinka. Pasek z ringiem nie chowa się, dopóki użytkownik naciska klawisze, a po chwili bez klawisza chowa się razem z ringiem.
- **Głośność.** Kontrolka na pasku zmienia tylko głośność odtwarzacza Netflixa. Głośnością podstawową zostaje TV, a wyciszenie aplikacji w tle (AD-5) jest od niej niezależne. Poza paskiem ↑ i ↓ dalej nie zmieniają głośności (W2).
- **Co zostaje.** Klawisze zwykłego oglądania (OK pauza i wznowienie, ←/→ ±10 s, ↑ nic, Back `history.back`). Nakładka przerywająca na szczycie pierwszeństwa i przycisk pominięcia z ringiem i OK (R5 epiki 7). W3, W4, W8 (powrót po wyjściu z aplikacji bez panelu, paska i ringu, odcinek na pauzie) i W9. Wszystko rysuje Netflix, a MediaStation nie dokłada własnego menu.
- **Co się zmienia.** W1 (↓ pokazuje pasek, panel otwiera OK na jego przycisku), część W2 (głośność odtwarzacza dostępna z paska), W5 (Back z panelu wraca na pasek), W6 (pasek w łańcuchu: nakładka > panel > pasek > przycisk pominięcia > oglądanie), W7 (zamknięcie przez Netflixa oddaje ring przyciskowi), W10 (zastąpiona), tabela kontekstów (nowy wiersz „Pasek kontrolek widoczny”) i J5 (kroki 2 i 5). Wpis Deferred o prędkości odtwarzania wchodzi do paska. Zmiana uchyla odrzucenie paska z 2026-11-09 (DW-159: więcej kroków, ryzyko pełnego ekranu i głośności w kiosku). Słowa użytkownika mają pierwszeństwo, a te ryzyka ograniczają pamięć ostatniej kontrolki, pełny ekran bez ringu i głośność tylko odtwarzacza.
- **Warunki wstępne budowy.**
  1. Pomiar na żywym odtwarzaczu (sonda jak w 12.9, UM760, konto według reguł live checków): DOM paska (`control-*`, oś czasu) oraz paneli odcinków, prędkości i głośności. Pomiar sprawdza, czy każda kontrolka i każda pozycja tych paneli działa po niezaufanym `click()`. Sprawdza też, czy suwak głośności i oś czasu dają się obsłużyć niezaufanymi zdarzeniami wskaźnika oraz czy takie zdarzenia trzymają pasek na ekranie i go chowają. Driver nie wysyła niezaufanych zdarzeń klawiatury (AD-6), więc kontrolka, która przyjmuje tylko klawiaturę, potrzebuje zaufanego klawisza.
  2. Architektura przed budową: reguła paska w AD-6 i AD-7, a jeśli `panel` i `ring` nie wystarczą, nowy rodzaj celu w `PageActionTarget` (wydanie Core, AD-13). Oczekiwanie UX jak w W2: bez nowych zaufanych klawiszy. Jeśli pomiar pokaże, że głośność albo oś czasu przyjmują tylko klawiaturę, decyduje poprawka listy AD-1 przez architekturę albo ta kontrolka zostaje bez ringu.
  3. Refinement UX w inception tej epiki: czas chowania paska, `repeat` na osi czasu, nowe brzmienie W1, W2, W5, W6, W7, W10, tabeli kontekstów i J5, mock paska z ringiem.

## Handoff do architektury

| Delta / decyzja | Wartość | Dotyczy |
|---|---|---|
| Zakładki Home | Pole kategorii w `apps.json` (`video\|audio\|game`) — brief mówi tylko o kafelkach | AD-16, `apps.json` |
| Pointer w OSK | `pointer: allowed` w trybie `osk` (żyroskop), kursor ograniczony do okna OSK (`ClipCursor`) od wejścia kursora do okna — **override AD-8** przyjęty w `change-mediastation`. Od 8.23 (2026-11-15 (auto)): kursor nie jest przesuwany ani przy otwarciu, ani przy zamknięciu, a w Netflixie strona gasi najechanie przy ukrytym kursorze i przez całe `osk` (Interaction Primitives → Pointer) | AD-6, AD-8, AD-9 |
| Action `Keyboard` z pilota | Od 8.25 (DW-286, 2026-11-15 (auto)) otwiera OSK zawsze, a w `osk` ją zamyka: w Netflixie z polem i bez pola, w Plexie, UI Moonlighta i na ekranie głównym. W Netflixie OSK nadal otwiera się sama na polu. Wcześniej tylko z polem (R10 zastąpione w `change-osk-everywhere-github-update`) | AD-8, AD-9 |
| OSK bez pola (8.25, 2026-11-15 (auto)) | Potrzeby UX (Interaction Primitives → OSK → Klawiatura bez pola): (1) panel wie przy pokazaniu, czy OSK ma pole, i dowiaduje się o zmianie w trakcie pokazu, bez widocznego zamknięcia; (2) znaki bez pola nie trafiają do `TextSink` ani do logu; (3) `textFocus{active:true}` aplikacji docelowej przy OSK bez pola daje OSK pole, a `textFocus{active:false}` zamyka tylko OSK z polem (DW-227); (4) nad ekranem głównym cel bez pola, a Shell na czas OSK chowa swój fokus i zamyka AppMenu; (5) Netflix `search`: przy OSK bez pola strona oddaje fokus polu wyszukiwania, na innych ekranach nic; (6) zamknięcie OSK bez pola nie przenosi ringu na wyniki. Reprezentację i wiersz tabeli rozstrzyga Winston (wpis 25) | AD-6, AD-7, AD-8, AD-9, AD-16 |
| Przycisk aktualizacji | Snapshot `update{available, version, phase}`, Intent `InstallUpdate`. `<wersja>` w copy to semver bez prefiksu „v” (np. 1.4.0) | AD-17 |
| Komunikat po rollbacku | Snapshot musi nieść informację o rollbacku z wersją, która nie wystartowała (np. `update.rolledBack{ version }`), przekazaną przez `--supervise` przy starcie poprzedniej wersji. **Do dopisania w AD-17** | AD-17 |
| OK na kafelku Failed | Shell otwiera AppMenu z fokusem na „Uruchom ponownie”; stan otwartego AppMenu trzyma Shell jako efemeryczny stan nawigacji, bez Intentu `OpenAppMenu`. Pozycje menu → Intents `RestartApp` i `CloseApp`. Home w trybie `shell` dociera do Shell jako Action i zamyka nakładkę | AD-8, AD-10, AD-16 |
| Foreground → Failed | Orchestrator sam pokazuje Home, fokus na kafelku Failed przez `focusRequest{appId, seq}` (R7) | AD-10, AD-15, AD-16 |
| Kafelek Unavailable (8.17, 2026-11-15 (auto)) | Snapshot odróżnia Unavailable od NotRunning i Failed: Shell rysuje inny chip i inną linię, a OK i long-press nic na nim nie robią. Rekomendacja UX: osobna wartość `AppLifecycleState`. Powód w `Failed` kazałby Shellowi rozgałęziać każdą regułę Failed (OK → AppMenu, R7, wpis `warn` przy wejściu w Failed z AD-14). Wejście w Unavailable nie jest awarią. Bez `StopApp` i bez Stopping; `CloseApp` → NotRunning, a `RestartApp` → Unavailable w jednym kroku pętli. Reprezentację w kontrakcie i przejścia rozstrzyga architektura | AD-4, AD-10, AD-14, AD-16 |
| Przełączenie z zewnątrz (Alt+Tab) | Na shell: aplikacja z pierwszego planu przechodzi w tło jak po Home, tryb `shell`, fokus shella bez zmian (bez `focusRequest`). Na okno aplikacji w Background: aktywacja jak po OK na kafelku, bez autowznowienia. Obce okno: bez zmiany trybu, stanu i dźwięku; działa tylko Home z pilota. OSK zamykana przed przełączeniem na shell albo aplikację (U2/DW-44, 2026-10-27) | AD-5, AD-8, AD-15 |
| Fokus startowy | Zimny start, restart, wybudzenie → `focusRequest{default, seq}` (Video, pierwszy kafelek; bez kafelków Video pierwszy kafelek pierwszej niepustej zakładki); UI stosuje każde nowe `seq` raz (R7, L31) | AD-10, AD-16 |
| Zerwane CDP | Bez UI; D-pad niebuforowany; po `cdpReconnectTimeout` (30 s) → Failed (R8) | AD-7, AD-10, AD-11 |
| Profil Netflixa | ServiceDriver/PageRuntime rozpoznaje `profiles` i fokusuje ostatnio używany profil, ale go nie wybiera (R9). Od 2026-12-02 (auto, backlog-26): ikona profilu to ostatni cel nagłówka `browse`; OK na niej to `navigate('/ProfilesGate')` bez kliku, a Back na `browse` bez zmian (Home) | AD-6, AD-7, AD-10 |
| Fokus w trybie `osk` | Host ogłasza stronie `osk{active}`; PageRuntime przełącza ring pola na `input-active`; jedyny fokus na klawiszu OSK (R1) | AD-7, AD-9 |
| Fokus wstrzykiwany | Biały obrys + ciemna obwódka, promień elementu (`getComputedStyle`, fallback 4 px), bez skali (R4) | AD-7 |
| Mapowanie `AppMenu` | Long-press OK (`phase: long`) na kafelku w `shell`; OK ma `press` dopiero na key-up przed progiem long | AD-8 |
| OSK: `press` / `long` | `press` (na key-up) wstawia literę; `long` otwiera rząd wariantów bez litery bazowej (R12) | AD-8, AD-9 |
| Etykieta akcji karty | „Ocenione” zamiast „Oceniłam” (brief, forge) | brief, AD-12 |
| QR payload | Minimalny URL wyszukiwarki filmweb.pl z tytułem, bez zewnętrznego skracacza, ECC L (R2); test 3 m w story „Do oceny” | AD-12 |
| `ratingPendingDays` | 7 | AD-12, `settings.json` |
| Moonlight | `back=key:Escape`, `pointer` dozwolony; Home jedynym wyjściem, które zostawia Moonlight żywy | AD-8, `apps.json` |
| Długi Home (2026-12-03 (auto), backlog-29) | Krótki Home: `press` na key-up przed `timing.longPressMs`. Długi Home: `long` → klawisz Windows (menu Start), bez zmiany stanu, trybu, dźwięku i OSK. `gamepadHome` bez `long` | AD-8, AD-9 |
| Moonlight w trybie aplikacji (2026-12-03 (auto), backlog-30) | Wpis bez `host` i `app`: okno Moonlight bez streamu. Zwykłe zamknięcie (kod 0) → NotRunning, a z Foreground ekran główny z fokusem na kafelku; inny kod → Failed. Tryb wyświetlania z ustawień Moonlight, zalecane okno bez ramek | AD-5, AD-10, AD-11, AD-15 |
| Plex / natywne | `back=home`, `pointer` dozwolony | AD-8, `apps.json` |
| UX ekranu `limit` (i `error`) | Ekran Netflixa as-is; PageRuntime fokus na głównej akcji | AD-7 |
| Klawisze na `watch` (DW-159, 2026-11-09) | ↓ otwiera panel dźwięku i napisów Netflixa, OK wybiera pozycję, Back zamyka panel (W1–W10 z 2026-11-09; od 2026-11-28 (auto) ↓ pokazuje pasek kontrolek, W1–W11). Oczekiwanie UX: bez nowych zaufanych klawiszy, lista AD-1 bez zmian (W2). Potwierdzone na żywo: 12.9 otworzyło i zamknęło panel niezaufanymi zdarzeniami, a J5.2 odbioru epiki 12 wybrało napisy niezaufanym kliknięciem | AD-1, AD-6, AD-7 |
| Pierwszeństwo na `watch` (W6, 2026-11-11 (auto)) | Nakładka > panel > przycisk pominięcia > oglądanie; przy nakładce i przycisku naraz ring i OK na nakładce. Stan kodu po wpisie 13.5 (2026-11-28 (auto)): driver ma tę kolejność, DW-219 `done`; pasek wstawił wpis 13.6 | AD-6 |
| Pasek kontrolek odtwarzacza (DW-198) | Reguły UX 2026-11-28 (auto), wpis 13.2: W1–W11 (pasek z ringiem, kontrolki z ringiem i bez ringu, czas chowania 5 s, `repeat` na osi czasu, łańcuch W6); bez nowych zaufanych klawiszy. Przed budową: pomiar niezaufanych zdarzeń na kontrolkach i panelach, reguła paska w AD-6/AD-7, ewentualny nowy rodzaj celu w `PageActionTarget` (AD-13); nowy zaufany klawisz tylko przez AD-1. Otwarte do wpisu 13.3 (Winston): jak driver otwiera panel głośności bez wyciszenia i jak wybiera pozycję odcinka (tylko `onPointerDown`) | AD-1, AD-6, AD-7, AD-13 |
| Fokus po wybudzeniu | Video, pierwszy kafelek, a bez kafelków Video pierwszy kafelek pierwszej niepustej zakładki (zgodne z nietrwałym stanem AD-10) | AD-10, AD-16 |

## Rozstrzygnięcia R/A

Założenia z rundy triage „Dokończ” (A1–A26) i rozstrzygnięcia Reviewer Gate (R1–R16) użytkownik potwierdził 2026-10-17 w ramach [`change-mediastation`](../change-mediastation/change-mediastation.md). Wszystkie są decyzjami; treść żyje w spine'ach, a id zostają dla odwołań z architektury, memloga i `validation-report`.

| Id | Rozstrzygnięcie | Gdzie |
|---|---|---|
| A1 | Powitanie „Dobry wieczór, Eliza” (pora dnia + imię) | EXPERIENCE → Voice and Tone; DESIGN → Typography |
| A2 | Copy karty z kanonu: podtytuł „Sezon 8 · obejrzany” / „Film · obejrzany”, podpowiedź „Zeskanuj telefonem i oceń na Filmwebie” | EXPERIENCE → Voice and Tone |
| A3 | Copy pustej Audio: „Tu jeszcze cisza. Muzyka dojdzie wkrótce.” | EXPERIENCE → Voice and Tone, State Patterns |
| A4 | Copy błędu konfiguracji: „Coś nie gra w konfiguracji” + plik i błąd | EXPERIENCE → Voice and Tone |
| A5 | Scrim `{colors.scrim}` pod AppMenu | DESIGN → Elevation & Depth, Components (`appmenu`) |
| A6 | Przejście fokusu ok. 150 ms ease-out | DESIGN → Elevation & Depth; EXPERIENCE → Interaction Primitives |
| A7 | Karta znika bez potwierdzenia; fokus na sąsiednią kartę (prawa, lewa, potem kafelki) | EXPERIENCE → Component Patterns (Card) |
| A8 | Back na Home nic nie robi | EXPERIENCE → Interaction Primitives → Back |
| A9 | Klawisz Home zamyka OSK/AppMenu i pokazuje Home | EXPERIENCE → Interaction Primitives → Klawisz Home |
| A10 | Zakładka aktywuje się na fokus | EXPERIENCE → Component Patterns (Tab) |
| A11 | OK na kafelku Starting jest ignorowane | EXPERIENCE → Component Patterns (Tile) |
| A12 | Fokus po restarcie MediaStation jak przy zimnym starcie | EXPERIENCE → State Patterns → Powierzchnie |
| A13 | Brak dalszej eskalacji przy powtórnej awarii (J4) | EXPERIENCE → Key Flows J4 |
| A14 | Failed: ikona + tekst, bez koloru błędu (memlog L63, potwierdzone 2026-10-17) | DESIGN → Colors, `chip-failed`; EXPERIENCE → State Patterns |
| A15 | AppMenu: Back zamyka i wraca na kafelek; long-press na NotRunning nic nie robi; przy Failed z fokusem na „Uruchom ponownie”, inaczej na pierwszej pozycji | EXPERIENCE → Component Patterns, Back |
| A16 | Wiersze dłuższe niż ekran przewijają się poziomo; lewa krawędź trzyma gutter | DESIGN → Layout & Spacing |
| A17 | Fokus na przyciskach karty, nie na całej karcie | DESIGN → Components; EXPERIENCE → Component Patterns |
| A18 | OSK: panel u dołu, pełna szerokość minus gutter, `{rounded.tile}`; wymiary klawiszy z button/tab | DESIGN → `osk-panel`, `osk-key`, Shapes, Components |
| A19 | AppMenu: panel nad kafelkiem, `{rounded.card}` | DESIGN → `appmenu`, Shapes, Components |
| A20 | Config error: pełny ekran na `ground`, logo, bez akcji; po poprawce configu restart | DESIGN → `config-error`; EXPERIENCE → Component Patterns |
| A21 | W Netflixie brak pointera, tylko D-pad | EXPERIENCE → Interaction Primitives → Pointer |
| A22 | Kursor żyroskopu w OSK przenosi jedyny fokus (`focus-pill` pod wskaźnikiem); kursor ograniczony do okna OSK (`ClipCursor`, AD-8) od wejścia do okna i nieprzesuwany przy otwarciu ani zamknięciu (8.23, 2026-11-15 (auto)) | DESIGN → Components (OSK); EXPERIENCE → Pointer |
| A23 | Wylogowany Netflix: ekran as-is, klawisz Home ratuje, sprawa autora | EXPERIENCE → State Patterns → Powierzchnie |
| A24 | Tytuł karty max 2 linie (ellipsis), podpowiedź 1 linia | DESIGN → `card-do-oceny`, Typography, Components |
| A25 | Kropka na zakładce bez tekstu = świadomy wyjątek floor (tekst stoi na kafelku) | DESIGN → Components (Tab); EXPERIENCE → Tab, Accessibility Floor |
| A26 | Starting: ikona statyczna; po timeoucie startu → Failed | DESIGN → `chip-starting`, stany kafelka; EXPERIENCE → State Patterns |
| R1 | Jeden fokus w trybie `osk`: biały fokus tylko na klawiszu; pole Netflixa jako `input-active` (kursor + linia 2px `text-2`) | DESIGN → `input-active`, Colors, Elevation, Components; EXPERIENCE → Focus ring, State Patterns, OSK, J3, Handoff |
| R2 | QR: minimalny URL wyszukiwarki filmweb.pl z tytułem, bez zewnętrznego skracacza, ECC L, quiet zone ≥ 4 moduły, moduły w pełnych px, ok. 240px → 360px z fokusem w wierszu; otwarte: test 3 m, dwa telefony — story „Do oceny” (AD-12) | DESIGN → `qr`, `card-do-oceny`, Components; EXPERIENCE → Component Patterns (QR), Handoff |
| R3 | Title-safe 5% (96px / 54px); wiersz „Do oceny” w peek, scroll w górę z fokusem; większy odstęp nad nagłówkiem | DESIGN → spacing, `rate-row`, Layout & Spacing, Components; EXPERIENCE → Scroll Home, Rate row, Accessibility Floor |
| R4 | Fokus wstrzykiwany: obrys 5px + ciemna obwódka 3px `focus-halo`, promień elementu (fallback 4px), bez skali i cienia | DESIGN → `focus-ring-injected`, Colors, Elevation, Shapes; EXPERIENCE → Focus ring, Handoff |
| R5 | Fokus małych kontrolek = odwrócona pigułka; „Pomiń” w spoczynku z wypełnieniem, bez obrysu | DESIGN → `focus-pill`, `button-ghost`, Components; EXPERIENCE → Focus ring |
| R6 | Stany kafelka: chip + linia stanu (tabela); ikony Material Symbols Rounded; copy „Chwilka…” | DESIGN → `chip-*`, Stany kafelka; EXPERIENCE → State Patterns, Voice and Tone, Chip |
| R7 | Aplikacja pada na pierwszym planie → MediaStation wraca na Home, fokus na kafelku Failed | EXPERIENCE → Awarie w trakcie użycia, Model fokusu, J1, J4, Handoff |
| R8 | Zerwane CDP przy żywym procesie: bez UI, klawisz Home ratuje, D-pad niebuforowany, po `cdpReconnectTimeout` = 30 s (`settings.json`) → Failed (AD-10, AD-11) | EXPERIENCE → Awarie w trakcie użycia, Klawisz Home, Handoff |
| R9 | Profil Netflixa wybiera Eliza; driver tylko fokusuje ostatnio używany profil (też po wybudzeniu); zmiana profilu z `browse` przez ikonę profilu w nagłówku (2026-12-02 (auto), backlog-26) | EXPERIENCE → Profile gate, Model fokusu, Back, J1 krok 3, Handoff |
| R10 | **Zastąpione 2026-10-18** (`change-osk-everywhere-github-update`): Action `Keyboard` jest w MVP; OSK w Netflixie auto, w Plexie, UI Moonlighta i polach shella przyciskiem Klawiatura | EXPERIENCE → Foundation, IA, OSK, Deferred, Handoff |
| R11 | Meta: wszystkie założenia obu spine'ów zebrane w jednej tabeli z id i miejscem (memlog L66); po potwierdzeniu 2026-10-17 tabela to ta sekcja, tagi inline usunięte | EXPERIENCE → Rozstrzygnięcia R/A |
| R12 | OSK: QWERTY, „Usuń”, „Spacja”, „123”, „Gotowe”; znacznik wariantów na a c e l n o s z; `press` wstawia, `long` otwiera rząd wariantów bez litery bazowej, Back go zamyka | DESIGN → `osk-key`, `osk-variants-row`, Components; EXPERIENCE → OSK, Back, J3, Handoff |
| R13 | Empty state jako komponent: body, `text-2`, w pasie kafelków; fokus zostaje na zakładce | DESIGN → `empty-state`, Components; EXPERIENCE → Component Patterns, State Patterns |
| R14 | Mocki wyłącznie na tokenach; hexy spoza palety → `surface-dim` (#1A1C20) albo `surface` | DESIGN → Do's and Don'ts |
| R15 | „Pomiń” bez undo w MVP | EXPERIENCE → Card, Deferred |
| R16 | Długi tytuł karty „Do oceny”: tytuł max 2 linie z wielokropkiem, podpowiedź 1 linia (A24); przyciski zakotwiczone na dole karty, nigdy poza kartą (memlog L67). Test QR z 3 m — R2 | DESIGN → `card-do-oceny`, Typography, Components |
