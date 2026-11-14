# Przegląd adwersaryjny: poprawka kręgosłupa 2026-11-14 (AD-1 Backspace, AD-7, AD-8, AD-9, AD-14; wpisy 8.5–8.11)

- Data: 2026-11-14 (auto). Ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series).
- Zakres: niezacommitowany diff `architecture-mediastation.md` i 7 nowych linii `.memlog.md` (wejście i decyzje 2026-11-14). Jednostki o poziom niżej to wpisy 5, 6, 7, 8, 9, 10 i 11 z `tickets/epic-osk/tickets/tickets.toml`. Każdy buduje inna sesja, w osobnym worktree, i czyta tylko kręgosłup i własny wpis.
- Soczewka: dwie jednostki, z których każda spełnia każde AD co do litery, a mimo to budują się niezgodnie (kształt współdzielonych danych, dwóch właścicieli jednej encji, sprzeczne ścieżki zmiany stanu). Każda taka para to dziura, którą trzeba zamknąć nowym albo zaostrzonym AD.
- Kod czytany tylko jako stan, który budowy rozszerzą: `BrowserHost.TrustedKeys.cs`, `BrowserHost.TextSink.cs`, `MissingWebTextSink.cs`, `Ports.cs` (`IWebTextSink`), `WindowOskPort.cs`, `Orchestrator.TextFocus.cs`, `InputPolicy.cs` (`OnPointer`), `ClipCursorGate.cs`, `InputHub.cs`, `KeyInjectionPump.cs`, `tools/check-osk-netflix.ps1`.
- Numery linii odnoszą się do `architecture-mediastation.md` w stanie z diffem.

## Werdykt

Ścieżka Backspace jest szczelna wobec strony i drivera, ale poprawka zostawia otwarte cztery pary wysokiej wagi. Dotyczą one wskaźnika w trybie `osk` (8.6) i sprzeczności decyzji DW-110 z `verify` wpisu 8.9. Do tego dochodzą interakcje nowego zamknięcia z utraty pola (8.8), których reguła nie rozstrzyga, oraz kontrakt „Usuń”, który nie jest przypięty wspólnie dla celów `web` i `foreground`. H1–H4 trzeba domknąć przed startem wpisów, których dotyczą (8.6 i 8.9). H5–H11 trzeba domknąć przed 8.5, 8.7, 8.8 i 8.10, a H12–H16 mogą iść jako doprecyzowania.

## Sprawdzone i szczelne

- **Zaufany Backspace ze strony:** `trustedKey{Backspace}` daje `trustedKeyRejected {notAllowed}` bez CDP (l. 93, 232, 265), a test wymaga dokładnie trzech klawiszy w części strony i rozłącznych części (l. 96).
- **Zaufany Backspace z drivera:** `DriverApi.trustedKey` to ta sama koperta (l. 95). Niezaufany `keydown` Backspace nie kasuje (brak domyślnej akcji) i runtime połyka go poza polem (l. 182).
- **Drugi słownik albo wspólny pomocnik:** `OnTrustedKey` czyta tylko część strony, a test źródeł pilnuje miejsca wywołania `DeleteBackward` (l. 96). Do `TextSink` strona nie ma drogi: strona nie wysyła Actions, a `IWebTextSink` dostaje tylko port OSK (`CompositionRoot.cs:327`). Wąska luka (parametr przełączający części) jest w H12.
- **Backspace poza polem:** w usłudze z driverem połyka go PageRuntime (l. 94, 182). W usłudze bez drivera Chromium nie nawiguje Backspacem.
- **Pamiętany `false` z `Background` zamyka OSK (8.8 × 8.9):** nie zamknie, bo siatka wyjść (l. 348) zamyka OSK, zanim cel wyjdzie z `Foreground`, a zamknięcie z utraty pola wymaga celu w `Foreground` (l. 347). Warunek: zamyka nadejście faktu, nie stan pamięci (H5).
- **Kolejność kasowania pamięci i zamknięcia w jednym kroku:** przy zamknięciu na zdarzenie kolejność nie ma znaczenia. Ma znaczenie tylko w wariancie stanowym (H5).
- **Właściciel pamięci `textFocus`:** jeden, Orchestrator (`_textFocusApp`). Drugim posiadaczem tego samego faktu jest ostatni wysłany stan PageRuntime, a ich reguły zerowania się różnią (H13).

## Tabela dziur

| # | Para jednostek | Waga | AD do zmiany | Przed startem |
| --- | --- | --- | --- | --- |
| H1 | 8.6 × AD-15 / bramka foreground | high | AD-8 („Clip i klik poza oknem”, „Wskaźnik nigdy…”) | 8.6 |
| H2 | 8.6 (wybór A/B) × verify 8.6 | high | AD-8 l. 320 | 8.6 |
| H3 | 8.6 × okno 8.4 (pierwsze pokazanie, dwa wątki) | high | AD-8 l. 320 | 8.6 |
| H4 | AD-7 DW-110 × verify 8.9 | high | AD-7 l. 283 | 8.9 |
| H5 | 8.8 (zdarzenie/stan) × 8.9 × AD-9 Prevents | medium | AD-8 l. 347, AD-9 l. 373 | 8.8 |
| H6 | 8.8 × DW-109 × `onOskClosed` | medium | AD-8 l. 343, 347 | 8.8 |
| H7 | 8.8 × AD-15 (foreign, ustalenie) | medium | AD-8 l. 347, AD-15 l. 610 | 8.8 |
| H8 | 8.8 × 8.10 (`press` na key-up) | medium | AD-8 l. 316–317 | 8.10 |
| H9 | 8.5 × 8.7 (kontrakt „Usuń”) | medium | AD-1 l. 94, AD-9 l. 393–394, AD-14 l. 582 | 8.5 |
| H10 | 8.5 × 8.6 × host (tryb `osk`, klik nad obcym oknem) | medium | AD-1 l. 94, AD-9 l. 382 | 8.5 |
| H11 | 8.6 (clip × fokus pod kursorem) | medium | AD-9 l. 382 | 8.6 |
| H12 | 8.5 × 8.7 / 8.11 (test źródeł) | low | AD-1 l. 96 | 8.5 |
| H13 | 8.9 (krawędzie pamięci) | low | AD-7 l. 283 | 8.9 |
| H14 | 8.5/8.7 × paradygmat | low | l. 74, 78 | 8.5 |
| H15 | 8.6 (DPI) | low | AD-8 l. 321 | 8.6 |
| H16 | 8.6 (zwolnienie przycisku) | low | AD-8 l. 319 | 8.6 |

---

## H1 — Clip i połknięty klik nad obcym oknem (high)

**Gdzie:** AD-8 l. 319–322 („Clip i klik poza oknem”; „Wskaźnik nigdy nie jest połykany … Jedynym wyjątkiem jest kliknięcie poza `clipHwnd` w `osk`”), wobec l. 323 (bramka foreground [ADOPTED]: „PC działa normalnie bez wyłączania MediaStation”) i podpisu tabeli l. 329 („obowiązuje przy foreground nasze lub zarządzane”). Dalej AD-8 l. 328 i AD-15 l. 610: obce okno nie zmienia trybu. Kod: `InputPolicy.OnPointer` (`InputPolicy.cs:365-381`) i `ClipCursorGate.Apply` nie patrzą na foreground.

**Para:**
- **A:** 8.6 czyta punkt „Clip i klik poza oknem” i l. 322. Clip i połykanie zależą tylko od lokalnej kopii routingu (`mode == osk` i `clipHwnd`), jak dziś. Zgodne, bo l. 320–322 nie wspominają foreground.
- **B:** 8.6 czyta podpis tabeli l. 329. Clip i połykanie działają tylko przy foreground naszym albo zarządzanym, a przy obcym oknie clip jest zwolniony. Też zgodne.

**Zderzenie:** przy otwartej OSK Alt+Tab na obce okno (Explorer, pulpit) nie zmienia trybu, więc w A trwa `osk`. Kursor jest wtedy uwięziony w prostokącie OSK, a jeśli system zdjął clip, kursor jest wolny, ale każdy klik w Explorerze poza OSK zostaje połknięty. To łamie [ADOPTED] l. 322–323. Pilot nad obcym oknem OSK nie zamknie, bo klawisze przechodzą bez Action. Zostają tylko Home z `remote` i klik w „Gotowe”. Dziura dotyczy też celu `foreground` (Moonlight, native), który nie ma `textFocus`, więc zamknięcie z utraty pola (8.8) tego nie ratuje. Verify 8.6 (tickets.toml l. 72) mierzy OSK tylko nad Edge, więc A przejdzie kontrolę.

**Domknięcie** (AD-8, punkt „Clip i klik poza oknem”, dopisać): „Clip i połykanie kliku poza oknem obowiązują tylko przy foreground naszym albo zarządzanym. Odczyt jest ten sam co dla klawiszy (`GetForegroundWindow`, `GA_ROOT`, kopia `ManagedWindows`), wykonany w callbacku myszy. Przy obcym oknie na wierzchu InputHub zwalnia clip i nie połyka żadnego kliku, także w `osk`. Po powrocie na okno nasze albo zarządzane zakłada clip od nowa. Test: `OnPointer` w `osk` przy obcym foreground nie połyka.” W l. 322: „Jedynym wyjątkiem jest kliknięcie poza `clipHwnd` w `osk` przy foreground naszym albo zarządzanym”.

## H2 — Pozycja kliku (DW-220): „`pt` przycięty do clipu” wyłącza bramkę i przeczy verify 8.6 (high)

**Gdzie:** AD-8 l. 320 („App podaje ją w `PointerStroke` z `GetCursorPos` albo jako `pt` przycięty do clipu tylko do tego porównania (wybór budowy, zapis w planie)”). Verify 8.6 (tickets.toml l. 72): „połknięcie kliku naprawdę poza oknem” i „klik z `pt` poza clipem przy kursorze w prostokącie nie jest połykany”. DW-220 sam zapisuje, że przycięcie zrobi z każdego kliku klik „w oknie”.

**Para:**
- **A:** `PointerStroke` niesie `GetCursorPos` odczytane w callbacku hooka, a porównanie idzie z prostokątem okna.
- **B:** `pt` przycięty do prostokąta clipu z lokalnej kopii (`ClipCursorGate.Current`), tylko do porównania.

**Zderzenie:**
- **B wyłącza bramkę.** Punkt przycięty do prostokąta zawsze leży w tym samym prostokącie, z którym się go porównuje. `OnPointer` nigdy więc nie połyka, bramka AD-8 staje się martwym kodem, a test „połknięcie kliku naprawdę poza oknem” jest niespełnialny. Budowa może go napisać tylko na prostokącie innym niż clip, czyli testując coś innego.
- **A i B rozchodzą się tam, gdzie bramka ma znaczenie.** Dzieje się to, gdy system zdjął clip (aktywacja innego okna, UAC, secure desktop, zmiana ekranu; H3), a lokalna kopia wciąż go ma. A połyka wtedy klik w Edge, B go przepuszcza.
- **Żadna opcja nie daje punktu lądowania przy ruchu z klikiem.** Dla zdarzenia z ruchem i klikiem w jednym `SendInput` (`MOVE|ABSOLUTE|LEFTDOWN`) `GetCursorPos` w callbacku to pozycja sprzed ruchu. „Pozycja, w której klik ląduje” to wtedy `pt` przycięty do clipu systemu, a nie żadna z dwóch opcji.

**Domknięcie** (AD-8 l. 320, zastąpić zdanie z „wyborem budowy”): „O kliku poza oknem decyduje punkt lądowania. To `pt` hooka przycięty do bieżącego clipu systemu (`GetClipCursor` w callbacku, w tej samej przestrzeni co `pt`, H15), porównany z prostokątem okna `clipHwnd`. Przycięcie do lokalnej kopii (`ClipCursorGate.Current`) jest zakazane, bo wyłącza bramkę. `PointerStroke` niesie punkt lądowania obok surowego `pt` (nowe pole; Core nie woła Win32). Testy: (1) clip systemu równy prostokątowi okna, klik z `pt` poza nim nie jest połykany; (2) clip systemu zdjęty (pełny ekran) przy lokalnej kopii z prostokątem, klik poza oknem jest połykany.”

## H3 — Cykl życia clipu: „aktywacja okna”, okno ukryte poza ekranem, źródło sygnału (high)

**Gdzie:**
- AD-8 l. 320: „liczony od nowa przy przesunięciu, zmianie rozmiaru i aktywacji okna … Zdegenerowany prostokąt (zerowy, okno zminimalizowane) nie jest clipem”.
- AD-8 l. 326: hook sprawdza foreground „bez WinEvent”.
- l. 78: wykonawca nie woła wykonawcy.
- AD-9 l. 401: okno OSK powstaje poza każdym ekranem, potem `SW_HIDE`, a `Reposition()` idzie przy każdym pokazaniu na wątku UI.
- AD-4 l. 138: `ShowOsk` nie jest `WindowCommand`.
- DW-22 („przy zmianie aktywacji”).

**Para (trzy osie):**
1. **„Aktywacja okna”.**
   - A: chodzi o okno `clipHwnd` (OSK), które z `WS_EX_NOACTIVATE` nigdy się nie aktywuje, więc warunek jest pusty.
   - B: chodzi o każdą zmianę foreground, bo system zdejmuje clip przy przełączeniu okien.
   - A zostawia lokalną kopię z clipem, którego system już nie trzyma, co daje rozjazd z H2.
2. **Sygnał przesunięcia.** Każda opcja zgadza się z jakimś czytaniem, a każda daje inne opóźnienie:
   - A: WinEvent `EVENT_OBJECT_LOCATIONCHANGE` w InputHub, co czytelnik l. 326 uzna za zakazane;
   - B: okno OSK z wątku UI powiadamia InputHub, czyli wykonawca woła wykonawcę (l. 78);
   - C: `GetWindowRect` przy każdym zdarzeniu myszy w callbacku;
   - D: Orchestrator podbija `epoch`, co wymaga nowego Eventu od okna.
3. **Pierwsze pokazanie.** `[ShowOsk, SetInputRouting osk(clipHwnd)]` idą na dwa wątki:
   - `ShowOsk` przechodzi kolejką portu na wątek UI (`Reposition`), a potem `SetWindowPos` na wątku `window-manager`;
   - `SetInputRouting` idzie przez `PostMessage` na wątek Input, który od razu mierzy `GetWindowRect`.
   - Przy pierwszym pokazaniu po starcie (i po zmianie ekranu) wątek Input może zmierzyć okno ukryte, które wciąż stoi poza każdym ekranem. Taki prostokąt jest niezerowy i niezminimalizowany, więc według l. 320 jest clipem.
   - `ClipCursor` z prostokątem poza ekranem przykleja kursor do krawędzi, a każdy klik jest „poza oknem” i zostaje połknięty (wariant A z H2).
   - Przy czytaniu 1A i bez sygnału C trwa to do zmiany trybu.

**Zderzenie:** 8.6 może zbudować clip, który przy pierwszym pokazaniu więzi mysz (wyjście awaryjne AD-8) i nie odnawia go po Alt+Tab. Mimo to verify 8.6 na UM760 przejdzie, jeśli kontrola mierzy drugie pokazanie albo po pierwszym ruchu.

**Domknięcie** (AD-8, punkt „Clip i klik poza oknem”):
- „Prostokąt jest clipem tylko wtedy, gdy okno `clipHwnd` jest widoczne (`IsWindowVisible`), nie jest zminimalizowane, ma niezerowe pole i przecina monitor. Inaczej clipu nie ma i nic nie jest połykane.”
- „Wątek Input przelicza clip przy nowym `epoch`, przy każdej zmianie foreground widzianej przez hook i przy zdarzeniu myszy, gdy `GetClipCursor` różni się od założonego albo `GetWindowRect` od zapamiętanego. Pomiar idzie w callbacku, bez WinEvent i bez wywołań od innych wykonawców.”
- „«Aktywacja okna» to zmiana foreground, nie aktywacja `clipHwnd`.”
- Test: okno ukryte i poza ekranem nie daje clipu.

## H4 — DW-110: „strona nie ponawia faktu” przeczy verify 8.9 (high)

**Gdzie:** AD-7 l. 283: „Strona nie ponawia faktu …”. Verify 8.9 (tickets.toml l. 108): „`npm test` i `dotnet test` pokrywają ponowienie faktu po aktywacji i oba porządki `focusin` względem pierwszego `screen`”. Opis 8.9 (l. 107) wymienia obie drogi („np. strona ponawia … albo Orchestrator przyjmuje …”).

**Para:**
- **A:** 8.9 czyta verify dosłownie i dopisuje w `web/page` ponowienie `textFocus` (na `focus` okna albo `visibilitychange`) z testem vitest. To łamie AD-7 l. 283.
- **B:** 8.9 czyta AD dosłownie i buduje tylko pamięć w Orchestratorze. Dla „ponowienia” `npm test` nie ma czego pokryć, więc verify nie jest spełniony co do litery. Przegląd 8.9 zgłosi brak, a Build lead albo nie scali, albo zapisze obejście (auto).

**Zderzenie:** wpis nie może spełnić naraz AD i własnego verify, a ticketu nie wolno zmienić w tej sesji. Według reguły „Kod wbrew AD” (l. 681) A kończy się `blocked`, więc blokada jest zaprogramowana.

**Domknięcie** (AD-7, punkt „Kierunek DW-110”, dopisać zdanie mapujące): „W verify wpisu 8.9 «ponowienie faktu po aktywacji» znaczy zastosowanie zapamiętanego faktu przy wejściu aplikacji w `Foreground`. Pokrywa to `dotnet test`: fakt zgłoszony w `Background` i w czasie ustalania foreground daje `HasTextFocus` po przełączeniu z zewnątrz i po kafelku, bez otwarcia OSK. `npm test` pokrywa tylko oba porządki `focusin` względem pierwszego `screen` (DW-109). Budowa nie dodaje ponowienia w `web/page`.” Orchestrator przenosi tę decyzję (auto) do `description` wpisu 9 przed jego startem.

## H5 — Zamknięcie 8.8 na zdarzenie czy na stan; pamięć 8.9 i `PageSessionReady` (medium)

**Gdzie:**
- AD-8 l. 346–347: `textFocus{active:false}` celu zamyka OSK, a „reload bez pola … OSK zostaje”.
- AD-7 l. 282–283: pamięć kasuje `PageSessionReady`, a po 8.9 także wejście w `NotRunning`, `Starting`, `Stopping` i `Failed`.
- AD-9 Prevents l. 373: „OSK otwarta nad stroną bez pola”.
- Siatka wyjść l. 348 to wzorzec reguły stanowej na końcu kroku.

**Para:**
- **A:** zamknięcie w handlerze `PageTextFocusReported(appId, false)`, czyli na zdarzenie, jak dzisiejsze otwarcie w `OnPageTextFocus`.
- **B:** zamknięcie jako sprawdzenie stanu na końcu kroku, na wzór siatki: „OSK otwarta z celem `web(X)`, X w `Foreground` i `!HasTextFocus(X)` → `HideOsk`”. Zgadza się to dosłownie z Prevents AD-9.

**Zderzenie:**
- W B `PageSessionReady` (reload, reconnect do tego samego dokumentu, wybudzenie) kasuje pamięć i zamyka OSK, wbrew l. 347 i verify 8.8 (drugie `osk{active:true}` po reloadzie).
- Po 8.9 B zamyka też OSK na każdej przyszłej ścieżce, która kasuje pamięć.
- B jest dodatkowo podparty przez Prevents AD-9, które w obecnym brzmieniu przeczy przyjętemu przypadkowi reloadu (l. 347).

**Domknięcie:**
- AD-8 l. 347: „Zamyka tylko nadejście faktu `false` (Event `PageTextFocusReported`) w kroku, w którym OSK jest otwarta z tym celem. Stan pamięci (`HasTextFocus`) ani jej skasowanie (`PageSessionReady`, stany aplikacji) niczego nie zamyka.”
- AD-9 Prevents: „OSK otwarta nad stroną, która zgłosiła utratę pola” w miejsce „nad stroną bez pola”.
- Nota dla verify 8.8: po reloadzie na `/search?q=` pole ma `input-active` tylko przy `focusin` po pierwszym `screen` (AD-6 l. 181, kolejność niewymuszona). Kontrola przyjmuje obie kolejności albo mierzy samo drugie `osk{active:true}`.

## H6 — Pętla zamknij–otwórz–zamknij: 8.8 × DW-109 × blur `onOskClosed` (medium)

**Gdzie:**
- AD-8 l. 343 (DW-109): `true` w `app` przy zamkniętej OSK ją otwiera.
- AD-8 l. 347: `false` przy zamkniętej OSK (`blur` z `onOskClosed` po zamknięciu) nic nie zmienia.
- AD-6 l. 184: `onOskClosed` Netflixa robi `blur()` pola.
- AD-7 l. 280 i 285: `focusout` bez pola w `relatedTarget` daje `false`, a fakt idzie przy zmianie.

**Para:** 8.8 buduje zamknięcie z `false` dosłownie, a 8.4 i 7.20 mają już otwarcie z `true` i blur w `onOskClosed`. Każda część jest zgodna z AD.

**Zderzenie** (gdy Netflix podmienia element pola, czyli przy rerenderze):
1. `focusout` (z `relatedTarget` równym `null`) daje `false`. Orchestrator zamyka OSK o `showId` n i wysyła `osk{false}`.
2. `focusin` nowego pola daje `true`. Orchestrator jest w `app` przy zamkniętej OSK, więc otwiera OSK n+1 i wysyła `osk{true}`.
3. Strona dostaje `osk{false}` dla n, więc `onOskClosed` robi `blur()`, a to daje `false`. Orchestrator widzi `false` celu otwartej OSK n+1 i ją zamyka.
4. Strona dostaje kolejno `osk{true}` i `osk{false}`.
- Wynik: OSK błyska, pole traci fokus, a ring staje na wynikach.
- Zdanie l. 347 zakłada, że `false` z blura zastanie OSK zamkniętą, a po szybkim `true` zastaje nową.
- Verify 8.8 mierzy tylko „wpisywanie liter nie daje `false`”, a nie parę `false`, `true`.

**Domknięcie** (AD-8, „Utrata pola”, dopisać): „Po zamknięciu OSK z celem `web(X)` fakt `true` aplikacji X nie otwiera OSK (DW-109), dopóki nie przyjdzie `false` X (w dowolnym stanie), `PageSessionReady` X albo `Keyboard`. Do tego czasu OSK otwiera `Keyboard` z `HasTextFocus`. Flaga należy do Orchestratora.” Koszt: w usłudze bez drivera (pole zostaje z fokusem) ponowne otwarcie po utracie pola wymaga `Keyboard`. Przepływ M6 (Home, kafelek, OK na polu) działa dalej, bo blur z `onOskClosed` zdejmuje flagę.

## H7 — Utrata pola przy dezaktywacji okna: 8.8 × AD-15 i okno ustalenia (medium)

**Gdzie:**
- AD-7 l. 282: „Chromium ma dawać `focusout` przy utracie fokusu przez okno”.
- AD-8 l. 347.
- AD-8 l. 328: „Między Alt+Tab a ustaleniem obowiązuje poprzedni mode”.
- AD-15 l. 610: „foreign niczego nie zmienia (tryb …)”.
- Verify 8.8 (tickets.toml l. 96): przełączenie z zewnątrz zaczyna się od `HideOsk`.
- `tools/check-osk-netflix.ps1:354-359`: asercja `oskClosed` z jednym oczekiwanym `reason`.

**Para:**
- **A:** 8.8 dosłownie. Każdy `false` celu w `Foreground` zamyka OSK, także ten, który daje dezaktywacja okna Edge.
- **B:** 8.8 uznaje AD-15 za nadrzędne. `false` przy obcym foreground albo w trakcie ustalania nie zamyka, ale do tego potrzebny jest odczyt ostatniej obserwacji foreground w kroku `textFocus`, którego AD nie daje.

**Zderzenie:**
- **Alt+Tab na obce okno.** W A zmienia tryb z `osk` na `app` i zamyka OSK z `textFocusLost`, wbrew „foreign niczego nie zmienia”. Po powrocie pole jest po blurze z `onOskClosed`, więc OSK nie wraca.
- **Alt+Tab na shell.**
  - W ~300 ms ustalenia `false` przychodzi, gdy X jest jeszcze `Foreground`.
  - OSK zamyka się więc z `textFocusLost` i z routingiem `app` X, choć na wierzchu jest shell. Pilot w tym oknie wysyła `SendPageAction` do X, wbrew l. 328.
  - Dopiero potem idzie przełączenie z zewnątrz, a ślad ma `textFocusLost` zamiast `exit`. Kontrola, która oczekuje `exit`, jest więc niedeterministyczna.
- **Kolejność wpisów.** Pomiar `focusout` przy dezaktywacji należy do 8.9, czyli przychodzi po 8.8.

**Domknięcie** (AD-8, „Utrata pola”; decyzja Winstona):
- (a) **Rekomendowana:** „Zamknięcie z `false` obejmuje też dezaktywację okna przeglądarki, także przy obcym oknie. To jawny wyjątek od AD-15 «foreign niczego nie zmienia» dla trybu `osk`. W trakcie ustalania foreground zamknięcie z utraty pola nie wysyła `SetInputRouting`; routing ustala wynik ustalenia, a ślad przy przełączeniu z zewnątrz może mieć `textFocusLost`.” Wariant (a) zdejmuje też OSK nad obcym oknem dla `web` (łagodzi H1 i H10). Kontrole przyjmują wtedy oba powody.
- (b) **Alternatywa:** „`false` w trakcie ustalania foreground albo przy ostatniej obserwacji `foreign` nie zamyka OSK; zamyka ją siatka wyjść albo `false` po powrocie.”

## H8 — `press` OK na key-up po asynchronicznym zamknięciu trafia do strony: 8.8 × 8.10 (medium)

**Gdzie:**
- AD-8 l. 316: OK w `osk` dostaje `press` na key-up.
- AD-8 l. 319: „Key-up idzie za decyzją podjętą dla swojego key-down”, ale tylko co do połknięcia.
- AD-8 l. 338 i 341: o adresacie decyduje tryb Orchestratora w chwili obsługi.
- AD-8 l. 317: 8.10 przebudowuje oczekujący `long` w `InputHolds`.
- AD-8 l. 347–348: zamknięcia asynchroniczne (utrata pola, siatka).

**Para:** 8.10 buduje `InputHolds` z `press` na key-up dla klawisza wciśniętego w `osk`, bez względu na zmianę kopii trybu. 8.8 zamyka OSK asynchronicznie po `false`. Oba są zgodne.

**Zderzenie:**
- Użytkownik trzyma OK na literze, a strona gubi pole.
- Orchestrator przełącza na `app`, a `onOskClosed` stawia ring na pierwszej karcie wyników.
- Key-up daje `press` OK. Orchestrator w `app` + `web` wysyła `SendPageAction{ok}`, a driver otwiera tytuł.
- `repeat` trzymanej strzałki przesuwa ring strony.
- Przed 8.8 takie okno istniało tylko przy rzadkiej siatce wyjść.

**Domknięcie** (AD-8, punkt timingu; buduje 8.10 w `InputHolds`): „Zmiana `mode` w lokalnej kopii InputHub kończy bez emisji trzymania i oczekujący `long` klawiszy wciśniętych w poprzednim trybie. Ich key-up nie daje `press`, a `repeat` ustaje. Połknięcie key-up dalej idzie za decyzją key-down. Home bez zmian.”

## H9 — Kontrakt `TextSink` dla „Usuń”: kolejność, miejsce sprawdzenia, nazwy wpisów (medium; 8.5 × 8.7)

**Gdzie:**
- AD-1 l. 94: para „jak strzałki … bez wpisu sukcesu; brak sesji, kanału albo błąd wysyłki to `warn` `TextSink` bez treści, jak przy `Input.insertText`”.
- AD-9 l. 393–394 i AD-14 l. 582: „Nieudany znak `TextSink` to `warn textInsertDropped`”.
- `tools/check-osk-netflix.ps1:610-613`: wzorzec `^(oskPort|textInsert|pageOsk|oskWindow)` i dozwolone `trustedKeyRejected`.
- `BrowserHost.TrustedKeys.cs`: `DispatchTrustedKeyAsync` loguje `trustedKeyDispatched`, `trustedKeyDropped {key}` i `browserCommandFailed {key}`.
- `KeyInjectionPump.cs`: osobny wątek, wpisy z `{cmdId}`.
- Verify 8.7 (l. 84): „log ma wpis wstrzyknięcia bez treści”.

**Para (cztery osie):**
1. **Reużycie.** A: 8.5 woła istniejące `DispatchTrustedKeyAsync` dla Backspace, bo AD mówi „jak strzałki”. Daje to sukces `trustedKeyDispatched {key: Backspace}` (zakazany w l. 94), a porażkę `trustedKeyDropped`, nie `textInsert*`. B: własna para z `textInsertDropped`.
2. **Nazwy.**
   - W `web` porażka to `textInsertDropped {reason}` albo nowe `textDeleteDropped`.
   - W `foreground` różnica `GA_ROOT` daje „wpis `warn` bez treści” bez nazwy. 8.7 może wziąć istniejące `oskTextDropped` z `WindowOskPort` albo nową nazwę.
   - Kontrola OSK (l. 613) łapie tylko prefiksy `textInsert`, `oskPort`, `pageOsk`, `oskWindow` i źródła `osk`, `window`. `trustedKeyDropped`, `textDeleteDropped` albo wpis źródła `input` przejdą po cichu.
3. **Kolejność.**
   - `InsertText` w `web` startuje wysyłkę synchronicznie na wątku wołającym, ale mówi to komentarz kodu, nie AD.
   - Dwie zgodne budowy przestawiają „a, b, ⌫, c”:
     - `DeleteBackward` z `await` przed pierwszym `SendAsync`;
     - w `foreground` „Usuń” przez `KeyInjectionPump`, a znaki inną drogą.
   - AD przypina kolejność par `trustedKey`, ale nie kolejność znaków i „Usuń” w jednym celu.
4. **Miejsce sprawdzenia `GA_ROOT` w `foreground`.** Można je zrobić przy wywołaniu na wątku okna albo tuż przed `SendInput` na wątku pompy. Przy pompie w tle (8.7 dopuszcza „trzecią pompę”) pierwszy wariant daje okno TOCTOU tak długie jak kolejka.

**Zderzenie:** dwa cele mają dwa różne kontrakty „Usuń”, wbrew nowemu Prevents AD-9 (l. 373: „dwie różne drogi «Usuń» w dwóch celach `TextSink`”), a kontrole nie widzą części porażek.

**Domknięcie** (AD-9, nowy punkt „Kontrakt `TextSink`” [2026-11-14]):
1. Kolejność znaków i „Usuń” w jednym celu to kolejność wywołań portu. Cel `web` startuje każdą wysyłkę CDP synchronicznie na wątku wołającym, bez `await` przed nią. Cel `foreground` wysyła znaki i `VK_BACK` jedną kolejką.
2. Porównanie z `GA_ROOT` stoi bezpośrednio przed każdym `SendInput`, na wątku, który go woła.
3. Porażki to zamknięta lista: `warn textInsertDropped {appId?, target: web|foreground, op: insert|delete, reason}`, z powodami `noSession`, `noChannel`, `sendFailed`, `noTextSink` i `foregroundMismatch`. Sukces: `web` bez wpisu (AD-1), `foreground` jeden wpis `info` na wywołanie, z nazwą i polami ustalonymi tutaj (verify 8.7), bez treści.
4. Backspace OSK nie idzie przez `DispatchTrustedKeyAsync` ani `DropTrustedKey`, więc wpisy `trustedKey*` go nie dotyczą.
5. Kontrola OSK traktuje każdy `textInsertDropped` jako problem.

## H10 — „Tylko w trybie `osk`” to stan portu, nie tryb; klik w OSK nad obcym oknem pisze i kasuje w stronie (medium)

**Gdzie:**
- AD-1 l. 94: „Port woła go tylko dla Action przyjętej przez panel (bieżące `showId`, przed `HideOsk`) albo kliku w widoczny panel, więc wyłącznie w trybie `osk` z celem `web(appId)`”.
- AD-3 l. 126: tryb ma jednego właściciela.
- AD-4: host nie decyduje.
- AD-9 l. 393: strażnik `GA_ROOT` jest tylko dla celu `foreground`.
- AD-15 l. 610.
- AD-14 l. 582: `SendPageOsk` trafia do hosta.

**Para:**
- **A (8.5):** egzekucja w porcie. Panel jest otwarty dla bieżącego `showId`, a „widoczny panel” to stan `_panel` portu.
- **A' (8.6):** „widoczny panel” to `IsWindowVisible(oskHwnd)`. Okno chowa WindowManager asynchronicznie po `OnHide`, więc klik między `HideOsk` w porcie a `SW_HIDE` zostaje przyjęty.
- **B (8.5 chce egzekwować tryb w hoście):** BrowserHost pamięta ostatnie `SendPageOsk.active` aplikacji i odrzuca `DeleteBackward` i `InsertText` przy `false`.
  - `SendPageOsk` przychodzi z wątku Orchestratora, a `DeleteBackward` z wątku UI. Między nimi nie ma porządku, więc pierwsze „Usuń” po pokazaniu bywa odrzucone.
  - Host podejmuje wtedy decyzję, wbrew AD-4.

**Zderzenie:**
- **Obietnica „wyłącznie w trybie `osk`” nie trzyma w żadnym czytaniu.** Port widzi `HideOsk` dopiero po swojej kolejce, a Orchestrator mógł już zmienić tryb (Home, `textFocusLost`). B jest zgodne z literą AD-1 i łamie AD-4.
- **OSK zostaje widoczna nad obcym oknem.** Jest topmost, a obce okno nic nie zmienia (H1, H7).
  - Klik w literę albo „Usuń” nad Explorerem pisze i kasuje w niewidocznym polu Netflixa, bo cel `web` nie ma strażnika.
  - Ten sam klik przy celu `foreground` nic nie wysyła (`GA_ROOT`).
  - To dwie drogi „Usuń”, wbrew Prevents AD-9.

**Domknięcie:**
- AD-1 l. 94, zastąpić końcówkę: „… albo kliku, który port przyjął przy panelu otwartym dla bieżącego `showId` (stan portu, nie widoczność okna). Host nie zna trybu i niczego nie bramkuje: nie czyta `SendPageOsk` ani routingu przy decyzji o wysyłce (AD-3, AD-4).”
- AD-9, punkt „Wskaźnik”, dopisać: „Klik w panel przy obcym foreground (bramka AD-8) nic nie wpisuje i nie kasuje w żadnym celu. Port czyta foreground tym samym odczytem co bramka.” Ten punkt odpada, jeśli H7 wybierze wariant (a), a H1 zostanie domknięte.

## H11 — Clip przesuwa kursor, a „rzeczywisty ruch” przenosi fokus (medium; 8.6)

**Gdzie:** AD-9 l. 382 („tylko przy rzeczywistym ruchu kursora (pozycja inna niż poprzednia); `MouseEnter` po pokazaniu … nie przenoszą fokusu”) i AD-8 l. 319–320 (pokazanie zakłada clip).

**Para:**
- **A:** „poprzednia” to ostatnia pozycja z komunikatu okna OSK. Pierwszy komunikat po pokazaniu ustawia bazę bez ruchu fokusu.
- **B:** „poprzednia” to pozycja kursora w chwili pokazania.

**Zderzenie:** `ClipCursor` przy pokazaniu przenosi kursor z dowolnego miejsca ekranu na krawędź okna OSK, a system daje `WM_MOUSEMOVE` z nową pozycją. W B `focus-pill` przy każdym pokazaniu skacze z pierwszego klawisza na klawisz pod krawędzią, a następne OK z pilota wpisuje ten klawisz. Verify 8.6 („brak zmiany fokusu po pokazaniu bez ruchu”) tego nie rozstrzyga, bo kursor się ruszył.

**Domknięcie** (AD-9, „Wskaźnik”): „Przesunięcie kursora przez założenie albo przeliczenie clipu nie jest ruchem. Bazą jest pierwsza pozycja po założeniu clipu i pokazaniu okna, a fokus przenosi dopiero następna, inna pozycja.”

## H12 — Test źródeł przypina wywołanie `DeleteBackward` do pliku portu (low)

**Gdzie:** AD-1 l. 96 („wywołanie `DeleteBackward` istnieje w `src` tylko w porcie okna OSK”).

**Para:** 8.5 pisze test, że `.DeleteBackward(` występuje tylko w `WindowOskPort.cs`. Potem jedno z trzech:
- 8.7 nazywa metodę `foreground` też `DeleteBackward` i woła ją z pomocnika w `Platform/Input`;
- 8.7 wydziela `OskTextRouter` z `Type()` portu;
- 8.11 (wspólny pomocnik pompy, DW-25) przenosi wywołanie.

Każda z tych zmian jest zgodna z AD, ale test jest czerwony, a jego zmiana to zmiana reguły AD-1. Idzie więc przez architekturę i blokuje budowę.

Druga luka: `OnTrustedKey` i `DeleteBackward` mogą dzielić funkcję z parametrem „część OSK dozwolona”. Test („trustedKey Backspace odrzucony”) przechodzi, a nowy wołający z `true` omija regułę.

**Domknięcie:** „Wywołanie `IWebTextSink.DeleteBackward` (metoda portu Core) istnieje tylko w kodzie okna OSK (`Platform/Window/*Osk*`, `Shell/Osk*`). Cel `foreground` ma własną nazwę metody. Część OSK słownika czyta wyłącznie implementacja `DeleteBackward`, bez parametru wspólnego z `OnTrustedKey`.”

## H13 — Pamięć `textFocus` po 8.9: `Starting`, `ignored`, drugi posiadacz faktu (low)

**Gdzie:** AD-7 l. 282–283 i `Orchestrator.TextFocus.cs` (`TextFocusHandled.Ignored` znaczy dziś „aplikacja nie była aktywna”).

**Pary:**
- **Fakt w `Starting`.** Pamięć obejmuje `Foreground` i `Background`, a wejście w `Starting` ją kasuje, ale o fakcie zgłoszonym w `Starting` reguła milczy. Jedna budowa go ignoruje, druga pamięta, więc po starcie z autofokusem albo po adopcji `HasTextFocus` się różni.
- **`pageTextFocusHandled.ignored` dla faktu w `Background`.** Jedna budowa daje `true` (bez komend), druga `false` (fakt zapamiętany). Plany i kontrole czytające ten wpis się rozjadą.
- **Drugi posiadacz.**
  - PageRuntime wysyła fakt tylko przy zmianie i zapomina go na `pagehide`.
  - Orchestrator kasuje go na `PageSessionReady`, także przy reconnekcie do tego samego dokumentu (AD-10, np. po wybudzeniu).
  - Strona nie wyśle faktu ponownie, więc pole z fokusem jest niewidoczne dla bramki `Keyboard` do następnej zmiany fokusu.
  - Kierunek DW-110 obiecuje „tę samą wiedzę o polu” przy wejściu w `Foreground`, ale nie obejmuje tego przypadku.

**Domknięcie:** „Fakt w `Starting` jest pamiętany jak w `Background`. `ignored` znaczy «fakt nie zmienił pamięci ani nie dał komend» (nieznana aplikacja albo `NotRunning`, `Stopping`, `Failed`). Reconnect do tego samego dokumentu to znana granica: pole wraca do bramki dopiero z nowym faktem (zapis w DW-110).”

## H14 — Paradygmat i diagram mówią tylko o „tekście” (low)

**Gdzie:** l. 78 („Jedyny wyjątek to tekst z OSK do `TextSink` (AD-9)”) i krawędź diagramu l. 74 (`tekst (AD-9)`).

**Zderzenie:** „Usuń” to klawisz, nie tekst. Ścisły przegląd 8.5 albo 8.7 uzna `DeleteBackward` za wywołanie wykonawcy przez wykonawcę, a AD-9 l. 394 mówi już „znaki i «Usuń»”.

**Domknięcie:** „tekst i «Usuń» z OSK do `TextSink`” w l. 74 i l. 78.

## H15 — DPI: przeliczenie punktowe a przestrzeń `ClipCursor` (low)

**Gdzie:** AD-8 l. 321 dopuszcza kontekst PMv2 wątku InputHub albo `LogicalToPhysicalPointForPerMonitorDPI`.

**Para:**
- **A:** przełącza kontekst dla `GetWindowRect`, `ClipCursor`, `GetClipCursor` i `GetCursorPos` razem.
- **B:** przelicza prostokąt na fizyczny do porównania z `pt` i ten sam fizyczny prostokąt podaje `ClipCursor` z wątku `SYSTEM_AWARE`, który traktuje go jak logiczny.

**Zderzenie:** na monitorze w innej skali B więzi kursor w złym prostokącie. Na UM760 (jeden ekran, skala systemowa) przechodzą obie budowy, więc błąd zostaje uśpiony do odbioru.

**Domknięcie:** „Wszystkie wywołania clipu i kursora (`GetWindowRect`, `ClipCursor`, `GetClipCursor`, `GetCursorPos`) idą w jednym kontekście PMv2 na wątku Input. Dla `ClipCursor` przeliczanie pojedynczych punktów jest niedozwolone.”

## H16 — Zwolnienie przycisku myszy bez decyzji z wciśnięcia (low)

**Gdzie:** AD-8 l. 319 („Key-up idzie za decyzją podjętą dla swojego key-down”) obejmuje tylko klawisze, a `OnPointer` decyduje osobno o `ButtonDown` i `ButtonUp`.

**Para:** 8.6 zostawia decyzję osobno dla każdego zdarzenia albo paruje zwolnienie z wciśnięciem.

**Zderzenie:**
- Wciśnięcie w OSK przechodzi, a panel zamyka OSK już na wciśnięciu („Gotowe”). Tryb zmienia się na `app`, a zwolnienie trafia do okna pod kursorem.
- Zmiana clipu (H3) między wciśnięciem a zwolnieniem daje osierocone `WM_LBUTTONUP` albo połknięte zwolnienie, po którym przeciąganie zostaje w aplikacji.

**Domknięcie:** „Zwolnienie przycisku idzie za decyzją jego wciśnięcia, jak key-up. Panel zatwierdza klawisz na zwolnieniu.”

---

## Kolejność domknięć według startu wpisów

- **Przed 8.5:** H9, H10 (część AD-1), H12, H14.
- **Przed 8.6:** H1, H2, H3, H11, H15, H16.
- **Przed 8.7:** H9 (punkty 1–3), H10 (strażnik kliku, gdy H7 nie wybierze wariantu (a)).
- **Przed 8.8:** H5, H6, H7.
- **Przed 8.9:** H4 (z zapisem decyzji w `description` wpisu 9), H13.
- **Przed 8.10:** H8.
- **8.11 (sweep):** dziedziczy H12. Przeniesienie wywołania `DeleteBackward` przy wspólnym pomocniku pompy nie może łamać testu źródeł.
