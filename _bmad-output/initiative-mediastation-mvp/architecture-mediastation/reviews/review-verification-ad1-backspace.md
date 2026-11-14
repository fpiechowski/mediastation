---
title: 'Review: weryfikacja poprawek AD-1 (Backspace OSK), AD-7, AD-8 i AD-9 z 2026-11-14 (wpisy 8.5–8.10)'
target: ../architecture-mediastation.md
decision-log: ../.memlog.md
date: 2026-11-14
lenses: [verification]
scope: niezacommitowany diff spine na HEAD 8643763 (AD-1 dwie części listy zaufanych klawiszy, AD-7 textFocus i kierunek DW-110, AD-8 DW-6, clip i przestrzeń współrzędnych DW-11/DW-22/DW-220, utrata pola DW-227, AD-9 „Usuń” w obu TextSinkach, AD-14 „Komendy”) oraz 7 nowych wpisów `.memlog.md` z 2026-11-14
evidence: kod na HEAD 8643763 (src/, web/page/, tests/), spike/harness/drivers.mjs, deferred-work.md (DW-11, DW-220), epic-osk.md; źródła sieciowe niżej
machine: UM760 (COMPUTERNAME MEDIASTATION, płyta F7BSI, model EliteMini Series)
---

# Review: weryfikacja poprawek AD-1 „Backspace OSK” i powiązanych (2026-11-14)

**Werdykt:** sama decyzja, o którą chodziło, jest prawdziwa. `Backspace` jako `rawKeyDown` + `keyUp` z VK 8 i bez `text` kasuje w polu Chromium na Windows. Potwierdza to źródło Blink (`editing_behavior.cc`) oraz to, jak klawisz wysyłają Puppeteer i Playwright. Na Windows parametr `commands` nie jest potrzebny. Wszystkie twierdzenia o kodzie się zgadzają. Do poprawy są trzy decyzje, które spine podaje jako fakty bez sprawdzenia:

1. Alternatywa `LogicalToPhysicalPointForPerMonitorDPI` nie przelicza współrzędnych wywołującego. Przelicza je według okna `hWnd`, więc dla okna per-monitor (Edge) nic nie zmienia.
2. Kontekst DPI wątku InputHub cofa się w `WndProc`, z którego dziś idzie `SyncClip`.
3. Spine twierdzi, że „reload nie daje `false`”. Jest źródło, według którego Chrome odbiera fokus z `blur` przed `pagehide`.

Do tego ryzyko DW-11 („monitor o skali innej niż systemowa”) zachodzi także przy jednym ekranie, gdy skala zmieni się po zalogowaniu. Da się je więc zmierzyć na UM760.

Źródła odczytano 2026-11-14. „Lokalnie” znaczy: odczyt plików na UM760, HEAD 8643763. Nie edytowano spine ani memlogu. Nie uruchamiano aplikacji, Edge ani `tools/check-*`.

## Podsumowanie twierdzeń

| # | Status | Twierdzenie (spine / memlog) | Dowód |
| --- | --- | --- | --- |
| V1 | **confirmed** | CDP `Input.dispatchKeyEvent` `rawKeyDown` + `keyUp`, `key`/`code` `Backspace`, VK 8, bez `text` kasuje znak przed karetką w polu z fokusem (AD-1 l. 94, AD-9 l. 392) | Blink `editing_behavior.cc`: `{VKEY_BACK, 0, "DeleteBackward"}` w `kKeyboardCodeKeyDownEntries`, wybierane, gdy `GetType() == kRawKeyDown`; wiersz bez `#if` platformy. Puppeteer `cdp/Input.ts`: `type: text ? 'keyDown' : 'rawKeyDown'`, `USKeyboardLayout.ts`: `Backspace: {keyCode: 8, code: 'Backspace', key: 'Backspace'}` (bez `text`). Input.pdl: `text` „Not needed for `keyUp` and `rawKeyDown` events” |
| V2 | **confirmed** (spine tego nie mówi) | Parametr `commands` niepotrzebny na Windows | Playwright `crInput.ts`: `_commandsForCode` zaczyna od `if (!this._isMac) return [];`. Input.pdl: `commands` jest **experimental**. Mapowanie VKEY_BACK w Blink nie jest bramkowane platformą |
| V3 | confirmed | `nativeVirtualKeyCode` 8 i `modifiers: 0` jak strzałki | Puppeteer i Playwright nie wysyłają `nativeVirtualKeyCode`, a projekt wysyła go od S6 dla strzałek (`BrowserHost.TrustedKeys.cs:101-109`, `spike/harness/drivers.mjs:119-122`). Nieszkodliwe |
| V4 | caveat (low) | Memlog: „Sprawdzone w sieci: Puppeteer wysyła Backspace jako rawKeyDown i kasuje znak w polu Chromium (pptr.dev Keyboard)” | Przykład pptr.dev kasuje **zaznaczenie** („Hello World!” → „Hello!”), nie znak przed karetką. Ta sama komenda `DeleteBackward`, więc wniosek stoi, ale mocniejszym źródłem jest `editing_behavior.cc`. W projekcie `Backspace` nie był mierzony: harness ma go w `drivers.mjs:86`, ale wyniki S6 obejmują inne klawisze |
| V5 | caveat (low) | `Input.insertText` dla znaku, „także spacji” (AD-9 l. 392, memlog AD-9) | Metoda istnieje, ale Input.pdl oznacza `insertText` jako **experimental**. Zależność była już wcześniej, a zmiana ją rozszerza. Ryzyko zmiany API przy aktualizacji Edge |
| V6 | **confirmed** | `MSLLHOOKSTRUCT.pt` w pikselach per-monitor (AD-8 l. 321, memlog) | Microsoft Learn MSLLHOOKSTRUCT: „in per-monitor-aware screen coordinates” |
| V7 | confirmed / unverifiable | `GetWindowRect`, `GetCursorPos`, `ClipCursor` wątku `SYSTEM_AWARE` są w pikselach fizycznych tylko na monitorze w skali systemowej | `GetWindowRect`: „GetWindowRect is virtualized for DPI” (Learn). Strony `GetCursorPos` i `ClipCursor` nic o DPI nie mówią. Learn (High DPI, „Lack of documentation about virtualization”) pisze, że które API są wirtualizowane, „is not currently sufficiently documented”. Zgodne z pomiarem 8.1 (±0 px w skali systemowej); dla dwóch z trzech API nie ma dokumentu |
| V8 | **caveat (medium)** | Rozjazd DPI to ryzyko „monitora o skali innej niż systemowa”; na UM760 (jeden ekran) nie do zmierzenia (spine l. 321; epic-osk.md:116 „wymaga ponownego logowania”) | Learn: System DPI to „the DPI of the primary display at the time the current user session was started”. Gdy skala zmieni się w sesji, Windows skaluje okna System-aware. Jeden TV, który po ponownym podłączeniu albo zmianie trybu dostaje inną skalę, daje ten sam rozjazd. Zmiana skali **bez** wylogowania tworzy go celowo, więc pomiar na UM760 jest możliwy |
| V9 | **confirmed + caveat (medium)** | `SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2)` na wątku InputHub jako poprawka bez manifestu | API istnieje (Windows 10 1607), PMv2 od 1703, mixed-mode jest udokumentowany. Learn (Mixed-Mode): „When the window procedure for a window is called, the thread is automatically switched to the DPI awareness context that was in use when the window was created”. `SyncClip` idzie z `WndProc` okna message-only (`InputHub.cs:306-309`, okno tworzone w `InputHub.cs:220-229`) i z callbacku hooka myszy (`InputHub.cs:362`). Kontekst ustawiony raz po `CreateWindowEx` nie zadziała na drodze `RoutingChangedMessage`. Learn zaleca też przywrócenie poprzedniego kontekstu |
| V10 | **contradicted (medium)** | „…albo przez `LogicalToPhysicalPointForPerMonitorDPI`” (spine l. 321, memlog AD-8) | Learn: funkcja przelicza punkt z logicznych współrzędnych **okna `hWnd`** („regardless of the dpi awareness of the caller”). W przykładzie z dokumentu przelicza się rogi prostokąta „based on the other app's awareness”. Dla `clipHwnd` per-monitor (Edge, i prawdopodobnie Plex czy Moonlight) to tożsamość, a współrzędne zwirtualizowane dla wywołującego `SYSTEM_AWARE` zostają bez zmian. Funkcja istnieje (8.1+), ale do tego zadania nie pasuje |
| V11 | gap (low) | „prostokąt to `GetWindowRect` okna `clipHwnd`” (l. 320) | Learn GetWindowRect: „the Window Rect now may include invisible resize borders… use DwmGetWindowAttribute, specifying DWMWA_EXTENDED_FRAME_BOUNDS. Note that unlike the Window Rect, the DWM Extended Frame Bounds are not adjusted for DPI”. Kiosk Edge zmierzono na ±0 px. Okno z ramką (Plex, UI Moonlighta) ma clip większy od widocznego okna |
| V12 | **confirmed** | `foreground`: „Usuń” to `VK_BACK` down i up przez `SendInput`, bez `KEYEVENTF_UNICODE` (AD-9 l. 393, memlog) | Learn KEYBDINPUT: `KEYEVENTF_UNICODE` daje `VK_PACKET`, a `wVk` „must be 0”. Znak idzie przez `WM_CHAR` z `wScan`. Ścieżka VK to zwykłe `WM_KEYDOWN VK_BACK`, a `TranslateMessage` dokłada `WM_CHAR 0x08`. W projekcie `KeyInjector.TrySendKey` już tak wysyła VK ze znacznikiem (`KeyInjector.cs:21-38`) |
| V13 | caveat (low) | jw. (szczegół wysyłki) | `KeyInjector` zostawia `wScan = 0`. Aplikacje, które biorą DOM `code` ze scan code (UI na Chromium), dostaną pusty `code`. Kasowanie opiera się na VK, więc działa |
| V14 | **confirmed** | Znacznik `dwExtraInfo` widoczny dla `WH_KEYBOARD_LL`, hook ignoruje własne wstrzyknięcie (AD-9 l. 393) | Learn KBDLLHOOKSTRUCT i KEYBDINPUT: `dwExtraInfo`. W kodzie: `InputHub.cs:331` czyta `data.dwExtraInfo`, a `InputPolicy.cs:197` sprawdza `InjectionMarker.IsOurs` przed mapowaniem VK. Ma to znaczenie, bo `VK_BACK` to też klawisz pilota (spike: `RemoteLikeVk`) |
| V15 | confirmed (spine tego nie mówi) | Domyślnie `Backspace` poza polem nie cofa strony (bezpieczeństwo „Usuń” bez pola) | Chrome 52 (VIII 2016) usunął Backspace jako „wstecz” (ghacks, 9to5google). Edge miał opcjonalną flagę `#edge-backspace-key-navigate-page-back`, domyślnie wyłączoną, która według zgłoszenia zniknęła w Edge 140 (elevenforum). Profile AD-1 są świeże, więc flagi są domyślne |
| V16 | **contradicted (low)** | „poza polem w usłudze z driverem połyka go PageRuntime” (AD-1 l. 94) | `web/page/drivers/netflix/driver.ts:1150`: `passesRawKeys` zwraca `true` na `/watch`, więc tam `Backspace` dochodzi do Netfliksa (NetflixHD: Backspace = Back). Usługa bez drivera nie ma filtra (`runtime.ts:202`). Nad polem: `raw-keys.ts:22` przepuszcza, co się zgadza |
| V17 | confirmed (kod) / **contradicting source (medium)** | „Reload bez pola z fokusem nie daje `false` (`pagehide` zapomina stan bez wysyłki)” (AD-8 l. 347, memlog AD-8/AD-9) | Kod: `text-focus.ts` `pageHidden()` ustawia tylko `sent = false`, `runtime.ts:124`. Chromium: whatwg/html#5878 (2020) pisze, że w Chrome „the focused element will lose focus on navigation away from the page (with the `blur` event fired before `pagehide`)”. Jeśli przyjdzie także `focusout`, listener `focusout` (`text-focus.ts`) wyśle `false` **przed** `pagehide`, a reguła DW-227 zamknie OSK z `textFocusLost`. Kierunek bezpieczny, ale sprzeczny z opisanym skutkiem „OSK zostaje do Back albo Gotowe”. Dla Edge 157 i dla reloadu (nie bfcache) nie potwierdzone |
| V18 | hedged OK | Chromium daje `focusout` przy utracie fokusu przez okno, a `focusin` przy powrocie (AD-7 l. 282–283) | Zdanie było w spine już wcześniej. Nowy tekst DW-110 słusznie oddaje je pomiarowi 8.9. Źródła wskazujące (quirksmode „blur and focus”, SO 61713458) mówią o `blur` pola przy Alt+Tab. Bez dokumentu Chromium |
| V19 | unverifiable (low) | „ponowienie na `focus` okna ma ten sam czas co `focusin`” (AD-7 l. 283, memlog AD-7) | Brak źródła. To uzasadnienie odrzucenia alternatywy, a nie reguła budowy |
| V20 | unverifiable (low) | Kolejność `Input.insertText` i pary `Input.dispatchKeyEvent` („ta sama droga `TextSink`”) | Host: oba idą przez `CdpSession.SendAsync` z `_sendGate` (`CdpSession.cs:101`) w kolejności wywołań z wątku portu. Przeglądarka: `insertText` (commit IME) i `dispatchKeyEvent` (router wejścia) to różne drogi w Chromium. Kolejność między nimi nie jest udokumentowana w protokole |
| V21 | **confirmed** | `IWebTextSink` w `src/MediaStation.Core/Ports/Ports.cs` | `Ports.cs:74`. Dziś ma tylko `InsertText`, a `DeleteBackward` dopisze 8.5 |
| V22 | **confirmed** | `WindowOskPort` jest jedynym wywołującym web TextSink | Jedyne trafienie `.InsertText(` w `src`: `WindowOskPort.cs:298` (`Type`). Sink wstrzykuje `CompositionRoot.cs:324-327` |
| V23 | **confirmed** | `BrowserHost.TrustedKeys.cs` ma jedyny literał `"Input.dispatchKeyEvent"`, pilnuje test | `BrowserHost.TrustedKeys.cs:12`. Test: `tests/MediaStation.Core.Tests/BrowserHostTests.Cdp.cs:496-512` (`Dispatch_key_literal_is_in_exactly_one_app_source_file_exactly_once`, skanuje tylko `src`) |
| V24 | **confirmed** | Wartości `OskReasons` (`keyboard`, `textFocus`, `back`, `done`, `exit`, `noTextFocus`, `noWindow`, `shellNoTextFocus`, `staleShowId`) | `Orchestrator.Osk.cs:23-50`, 9 wartości zgodnych. `textFocusLost` dojdzie w 8.8 |
| V25 | **confirmed** | `MaxRepeatHoldMs` istnieje, dziś siatka dla Home, Back, OK i Keyboard, a strzałka czeka na key-up (DW-6) | `InputPolicy.cs:98` (`60_000`), `InputPolicy.cs:213-215`, `InputHolds.cs:78` |
| V26 | **confirmed** | `PointerStroke`, `ClipCursorGate`, `InputPolicy.OnPointer` | `PointerStroke.cs:31` (już z `ExtraInfo`), `ClipCursorGate.cs:25`, `InputPolicy.cs:365`, wołane z `InputHub.cs:363` |
| V27 | caveat (low) | Test: „wywołanie `DeleteBackward` istnieje w `src` tylko w porcie okna OSK (test źródeł, jak literał)” | Nazwa wystąpi też w deklaracji (`Ports.cs`) i implementacjach (`BrowserHost.TextSink.cs`, `MissingWebTextSink.cs`). Test „jak literał” (zliczanie podciągu) da fałszywe trafienia, jeśli nie szuka składni wywołania |
| V28 | confirmed | Pamięć faktu dziś jednomiejscowa (kontekst DW-110) | `Orchestrator.TextFocus.cs:13` `_textFocusApp` (jedna aplikacja). Kierunek DW-110 wymaga mapy per aplikacja; to opis zmiany, nie błąd |
| V29 | confirmed (projekt) | DW-220: przy aktywnym clipie `pt` niesie cel wstrzykniętego ruchu spoza prostokąta | Pomiar 8.1 (M5), `deferred-work.md:2193`, `probes/osk-overlay-results-local.json` |

## Ustalenia według wagi

### Critical

Brak.

### High

Brak. Decyzja AD-1 (V1–V3) i twierdzenia o kodzie (V21–V26) są potwierdzone.

### Medium

**M1. `LogicalToPhysicalPointForPerMonitorDPI` nie naprawia rozjazdu, który opisuje spine (V10).** Funkcja traktuje punkt jako logiczny dla okna `hWnd`, a nie dla wywołującego. `clipHwnd` to okno per-monitor (Edge w kiosku). Dla niego logiczne i fizyczne są równe („physical and logical coordinates are the same for this app”), więc wynik to tożsamość, a prostokąt z `GetWindowRect` wątku `SYSTEM_AWARE` dalej jest zwirtualizowany. Budowa 8.6, która wybierze tę gałąź „albo”, przejdzie testy jednostkowe i przy jednej skali nie zmieni niczego.
*Poprawka:* w AD-8 „Przestrzeń współrzędnych” usunąć tę alternatywę albo zastąpić ją wariantem, który działa niezależnie od świadomości DPI wołającego. Przykład: `DwmGetWindowAttribute(DWMWA_EXTENDED_FRAME_BOUNDS)` („not adjusted for DPI”) i `GetPhysicalCursorPos`, a `ClipCursor` i tak w kontekście PMv2. Najprościej zostawić jedną drogę: PMv2 kontekst wątku wokół `GetWindowRect`, `GetCursorPos` i `ClipCursor`. W memlogu poprawić wpis AD-8 tak samo.

**M2. Kontekst DPI wątku cofa `WndProc` (V9).** `SyncClip` biegnie z dwóch miejsc: z `WndProc` okna message-only przy `RoutingChangedMessage` (`InputHub.cs:306-309`) i z callbacku hooka (`InputHub.cs:362`). Według Learn wywołanie procedury okna przełącza wątek na kontekst z chwili utworzenia okna. Jednorazowe `SetThreadDpiAwarenessContext(PMv2)` po `CreateWindowEx` zadziała więc w hooku, ale nie w `WndProc`. Wtedy clip po zmianie routingu i clip po ruchu myszy liczą się w dwóch różnych przestrzeniach.
*Poprawka:* dopisać w AD-8 regułę: kontekst PMv2 ustawia się i przywraca wokół każdego wywołania szwu (`MeasureClipWindow`, `ApplyClipCursor`, odczyt kursora), zgodnie z zaleceniem Learn „restore the old context”. Alternatywnie okno message-only tworzy się już w kontekście PMv2. W `verify` 8.6 dodać test źródeł albo test szwu, który sprawdza oba wejścia `SyncClip`.

**M3. Rozjazd DPI nie wymaga drugiego monitora, a UM760 może go zmierzyć (V8).** System DPI procesu `SYSTEM_AWARE` to DPI ekranu głównego z chwili logowania. Zmiana skali w sesji, ręczna albo przez ponowne podłączenie TV w innym trybie (por. 7.33, HDCP przez hub), daje monitor o skali innej niż systemowa przy jednym ekranie. Spine (l. 321) i epic-osk.md:116 traktują to jako przypadek wielu monitorów, „nie do zmierzenia bez ponownego logowania”. Jest odwrotnie: rozjazd powstaje właśnie **bez** wylogowania.
*Poprawka:* w AD-8 zapisać, że warunek DW-11 to „DPI monitora ≠ System DPI sesji”, także przy jednym TV po zmianie skali albo trybu w sesji. W 8.6 dodać pomiar best-effort na UM760: zmienić skalę 200% → 150% bez wylogowania, powtórzyć M5 i rogi `GetWindowRect` względem `pt` i `GetCursorPos`, potem przywrócić skalę. Zdanie „ryzyko przyjęte” zostawić tylko dla tego, czego pomiar nie pokryje.

**M4. „Reload nie daje `false`” stoi wbrew dostępnemu źródłu (V17).** Spine opiera regułę DW-227 i jej skutek („OSK zostaje do Back albo Gotowe”, przyjęte 2026-11-13) na tym, że przeładowanie nie daje `focusout`. whatwg/html#5878 opisuje Chrome jako przeglądarkę, która przy opuszczeniu strony zdejmuje fokus z `blur` **przed** `pagehide`. Runtime słucha `focusout` w capture i wysłałby wtedy `false` ze starego dokumentu, zanim `pageHidden()` cokolwiek zapomni. Skutek jest bezpieczny (OSK się zamyka z `textFocusLost`), ale opis w AD-8 i odbiór epiki zakładają co innego. Pomiar 8.8 dotyczy tylko „`false` w trakcie wpisywania”.
*Poprawka:* w AD-8 „Utrata pola” zamienić zdanie na hipotezę z oboma skutkami („jeśli reload daje `focusout` przed `pagehide`, OSK zamyka się z `textFocusLost`; jeśli nie, zostaje do Back albo Gotowe”). Do pomiaru 8.8 dopisać reload i nawigację z OSK otwartą nad polem. To samo zdanie poprawić w memlogu (wpis AD-8/AD-9, DW-227).

### Low

**L1. Źródło w memlogu AD-1 (V4).** „Sprawdzone w sieci (pptr.dev Keyboard)” to przykład kasowania zaznaczenia.
*Poprawka:* dopisać źródło Blink `third_party/blink/renderer/core/editing/editing_behavior.cc` (`VKEY_BACK` → `DeleteBackward` na `kRawKeyDown`) i Puppeteer `USKeyboardLayout.ts` (Backspace bez `text`). Do weryfikacji 8.5 dodać sondę harnessem (`key Backspace` w `drivers.mjs` już istnieje) w polu `/search`: wpisać „ab”, potem „Usuń”, a wynik ma być „a” (pokrywa też V20).

**L2. `commands` nie jest nazwane (V2).** Budowa może dodać `commands: ["deleteBackward"]` „na zapas” albo szukać go przy błędzie.
*Poprawka:* w AD-1 dopisać po „bez `text`, `modifiers: 0`”: „bez `commands` (eksperymentalne, potrzebne tylko na macOS)”.

**L3. `Input.insertText` jest experimental (V5).** Zmiana opiera na nim także spację.
*Poprawka:* w tabeli Stack albo w AD-1 zanotować status experimental i to, że smoke (AD-13) albo `tools/check-osk-netflix.ps1` łapie regresję wpisywania po aktualizacji Edge.

**L4. Zdanie „poza polem w usłudze z driverem połyka go PageRuntime” jest niepełne (V16).** Na `/watch` Netfliksa surowe klawisze przechodzą (`passesRawKeys`), a w usłudze bez drivera nie ma filtra. Przed 8.8 OSK z nieaktualnym faktem mogłaby wysłać zaufany `Backspace` do odtwarzacza, który u Netfliksa znaczy Back.
*Poprawka:* zapisać, że poza polem `Backspace` dochodzi do strony tam, gdzie driver przepuszcza surowe klawisze (`/watch`) i w usłudze bez drivera. Dopisać, że przeglądarka nie cofa strony (Chrome 52; flaga Edge domyślnie wyłączona) i że zamknięcie przy utracie pola (8.8) to właściwa siatka.

**L5. Niewidoczne ramki w `GetWindowRect` (V11).** Dla okien z ramką (Plex, UI Moonlighta) clip wychodzi poza widoczne okno, a klik w pasie ramki nie jest „poza oknem”.
*Poprawka:* w AD-8 „Clip i klik poza oknem” dopuścić `DWMWA_EXTENDED_FRAME_BOUNDS` jako prostokąt (bez wirtualizacji DPI, co przy okazji upraszcza M1) albo zapisać ten pas jako przyjęty.

**L6. `wScan = 0` przy `VK_BACK` (V13).** Pusty DOM `code` w UI opartych na Chromium.
*Poprawka:* w 8.7 wypełnić `wScan` z `MapVirtualKey(VK_BACK, MAPVK_VK_TO_VSC)`. Można to zostawić jako wybór budowy z zapisem w planie.

**L7. Test „wywołanie `DeleteBackward` tylko w porcie” (V27).**
*Poprawka:* w AD-1 „Test egzekwuje” doprecyzować wzorzec jako wywołanie składowej (`.DeleteBackward(`), z wyłączeniem deklaracji i implementacji `IWebTextSink`.

**L8. Uzasadnienie DW-110 „ponowienie na `focus` okna ma ten sam czas co `focusin`” (V19).** Bez źródła.
*Poprawka:* oznaczyć jako założenie i zalogować oba znaczniki czasu w pomiarze 8.9 (koszt zerowy przy tym samym runnerze).

**L9. Pusty search Netfliksa po „Usuń” (realia, niesprawdzalne bez sondy).** Skasowanie ostatniego znaku może zmienić ekran Netfliksa (`?q=` puste, powrót z `/search`) i zdjąć fokus pola.
*Poprawka:* w weryfikacji 8.5 skasować zapytanie do zera i zapisać, co dzieje się z fokusem, `textFocus` i OSK.

## Zgodność z soczewką

- Sprawdzone w sieci lub w projekcie przed zapisem: AD-1 Backspace (memlog: pptr.dev, potwierdzone mocniej w V1–V3), `MSLLHOOKSTRUCT.pt` (memlog: Learn, V6), DW-220 (pomiar 8.1), `VK_BACK` i znacznik (sprawdzone w tym przeglądzie i zgodne z `KeyInjector`).
- Bez sprawdzenia przed zapisem, a w tym przeglądzie sprzeczne albo niepełne: `LogicalToPhysicalPointForPerMonitorDPI` (M1), kontekst DPI a `WndProc` (M2), zasięg ryzyka DW-11 (M3), reload a `focusout` (M4).
- Nazwane technologie istnieją i są aktualne. CDP `Input.dispatchKeyEvent` jest stabilny, `Input.insertText` i `commands` experimental. `SetThreadDpiAwarenessContext` jest od Windows 10 1607, PMv2 od 1703, a UM760 ma Windows 11. Funkcja `LogicalToPhysicalPointForPerMonitorDPI` istnieje, ale nie pasuje do zadania. `SendInput`/`KEYBDINPUT` są bez zmian. Spine nie przypina wersji bibliotek ani Edge (8.1: Edge 157.0.4341.46).

## Źródła

- Blink `editing_behavior.cc`: https://chromium.googlesource.com/chromium/src/+/refs/heads/main/third_party/blink/renderer/core/editing/editing_behavior.cc
- Puppeteer `cdp/Input.ts`: https://github.com/puppeteer/puppeteer/blob/main/packages/puppeteer-core/src/cdp/Input.ts
- Puppeteer `USKeyboardLayout.ts`: https://github.com/puppeteer/puppeteer/blob/main/packages/puppeteer-core/src/common/USKeyboardLayout.ts
- Puppeteer Keyboard (przykład z Backspace): https://pptr.dev/api/puppeteer.keyboard
- Playwright `crInput.ts`: https://github.com/microsoft/playwright/blob/main/packages/playwright-core/src/server/chromium/crInput.ts
- CDP Input domain (pdl): https://github.com/ChromeDevTools/devtools-protocol/blob/master/pdl/domains/Input.pdl
- MSLLHOOKSTRUCT: https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-msllhookstruct
- KBDLLHOOKSTRUCT: https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-kbdllhookstruct
- KEYBDINPUT: https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-keybdinput
- GetWindowRect: https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getwindowrect
- GetCursorPos: https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getcursorpos
- GetPhysicalCursorPos: https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getphysicalcursorpos
- ClipCursor: https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-clipcursor
- SetThreadDpiAwarenessContext: https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setthreaddpiawarenesscontext
- LogicalToPhysicalPointForPerMonitorDPI: https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-logicaltophysicalpointforpermonitordpi
- High DPI Desktop Application Development on Windows: https://learn.microsoft.com/en-us/windows/win32/hidpi/high-dpi-desktop-application-development-on-windows
- Mixed-Mode DPI Scaling and DPI-aware APIs: https://learn.microsoft.com/en-us/windows/win32/hidpi/high-dpi-improvements-for-desktop-applications
- DWMWINDOWATTRIBUTE: https://learn.microsoft.com/en-us/windows/win32/api/dwmapi/ne-dwmapi-dwmwindowattribute
- whatwg/html#5878 (fokus przy bfcache, Chrome `blur` przed `pagehide`): https://github.com/whatwg/html/issues/5878
- Chrome 52 bez Backspace-wstecz: https://www.ghacks.net/?p=121740 , https://9to5google.com/2016/07/20/chrome-52-stable/
- Flaga Edge Backspace-wstecz: https://www.ghacks.net/2020/07/13/new-microsoft-edge-gets-option-to-navigate-back-and-forward-using-backspace , https://www.elevenforum.com/t/assigns-the-backspace-key-to-go-back-a-page-gone-from-edge-flags.39605/latest
- quirksmode, blur and focus: https://quirksmode.org/dom/events/blurfocus.html
