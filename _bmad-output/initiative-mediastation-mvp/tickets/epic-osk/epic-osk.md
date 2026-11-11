---
type: epic
title: "On-screen keyboard (OSK)"
parent: initiative-mediastation-mvp
covers: [CAP-9]
sources: [_bmad-output/initiative-mediastation-mvp/spec-mediastation/spec-mediastation.md, _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, _bmad-output/initiative-mediastation-mvp/deferred-work.md]
companions: [_bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md, _bmad-output/initiative-mediastation-mvp/ux-mediastation/DESIGN.md]
after: []
assignee: ""
risk: high
refined: true
---

# On-screen keyboard (OSK)

## Description

CAP-9: gdy trzeba coś wpisać w Netflixie, Plexie, UI Moonlighta albo polu MediaStation, pojawia się jedna klawiatura ekranowa MediaStation, obsługiwana D-padem i opcjonalnie kursorem pilota, z polskimi znakami. Epika dostarcza okno nakładki OSK (albo fallback rysowany przez PageRuntime dla webu), tryb `osk` w routingu, `ShowOsk{ target }` i `HideOsk` z obsługą Action `Keyboard` w Orchestratorze, `TextSink` z dwiema drogami — `web` (CDP `Input.insertText`) i `foreground` (`SendInput` Unicode) — oraz komunikat `osk{active}` do strony.

## Outcome

Wyszukiwanie w Netflixie (J3) przechodzi pilotem, bez wycieku wpisanego tekstu; sygnałem jest success CAP-9.

## Requirements

- R1 (spec CAP-9 success 1; AD-7, AD-9; EXPERIENCE OSK 1, J3; DW-109): `textFocus{active:true}` aktywnej aplikacji `web` otwiera OSK z `target` `web(appId)` i tryb `osk`, także na świeżym `/search?q=` z autofokusem Netflixa, bez OK. Fokus systemowy i fokus DOM zostają w polu, bo okno OSK się nie aktywuje.
- R2 (spec CAP-9 success 2; AD-1, AD-9; EXPERIENCE OSK 2, J3): OK (`press`) na klawiszu znaku wstawia go od razu do pola przez `TextSink` `web` (CDP `Input.insertText`), bez bufora i bez kolejki Orchestratora, a wyniki `/search?q=` się aktualizują. „Usuń” kasuje znak przed kursorem, „Spacja” wstawia spację.
- R3 (spec CAP-9 intent, success 2; AD-8, AD-9; EXPERIENCE OSK 2, 4; DESIGN `osk-panel`, `osk-key`, `osk-variants-row`): Panel ma QWERTY, „Usuń”, „Spacja”, „123” (cyfry i `@ . _ -` oraz powrót) i „Gotowe”, a klawisze a c e l n o s z mają znacznik wariantów. Long OK na takim klawiszu otwiera rząd wariantów (ą ć ę ł ń ó ś ź ż) bez wstawiania litery bazowej, z fokusem na pierwszym wariancie; OK wstawia wariant i zamyka rząd.
- R4 (spec CAP-9 success 3; AD-9; DESIGN `focus-pill`, `input-active`; EXPERIENCE Focus ring): Przy otwartej OSK na ekranie jest jeden fokus: `focus-pill` na klawiszu OSK. Pole Netflixa ma tylko `input-active`, a PageRuntime nie rysuje ringu.
- R5 (spec CAP-9 success 3; AD-8; EXPERIENCE Pointer; DW-11, DW-22): W trybie `osk` kursor (żyroskop, mysz) jest ograniczony do okna OSK, przenosi jedyny fokus na klawisz pod sobą, a klik albo OK zatwierdza; klik poza OSK jest połykany. Ograniczenie odrzuca zdegenerowany prostokąt okna, idzie za przesunięciem, zmianą rozmiaru i aktywacją okna, zgadza się z punktem hooka przy skali DPI innej niż systemowa i znika przy każdej zmianie trybu.
- R6 (spec CAP-9 success 4; AD-5, AD-8, AD-9, AD-15; EXPERIENCE Back, Klawisz Home, State Patterns): Back zamyka rząd wariantów bez wstawiania, a bez rzędu OSK; „Gotowe” i `Keyboard` zamykają OSK. Po zamknięciu nad Netflixem fokus jest na wynikach, a w aplikacji `foreground` zostaje na polu aplikacji. Home zamyka OSK i pokazuje ekran główny. Przełączenie z zewnątrz na shell albo okno aplikacji zarządzanej, wyjście, awaria i zamknięcie aplikacji docelowej zamykają OSK, zanim tekst mógłby trafić do innego okna.
- R7 (spec CAP-9 success 5, Constraints; AD-9, AD-13): Wpisany tekst nie występuje w logach, Intents, Events, snapshocie ani view-modelu; znaki idą z OSK prosto do `TextSink`.
- R8 (AD-8 tabela routingu, AD-9; DW-17): Action `Keyboard` w `app` + `web` otwiera OSK tylko, gdy aktywna aplikacja ma `textFocus`; w `app` + `moonlight` i `native` zawsze, z `target` `foreground`; w `shell` tylko po `textFocus` Shella, czyli w MVP nigdy; w `osk` zamyka OSK.
- R9 (spec CAP-9 intent; AD-8, AD-9; DW-10): `TextSink` `foreground` wpisuje znaki, w tym polskie warianty, oraz „Usuń” do okna na pierwszym planie przez `SendInput` z `KEYEVENTF_UNICODE` i znacznikiem `dwExtraInfo`, a hook nie robi z nich Actions.
- R10 (AD-7, AD-9 „Co zostaje dla epic-osk”; DW-110, DW-112): Host ogłasza stronie `osk{active}` Commandem przy pokazaniu i schowaniu OSK i jeszcze raz `osk{active:true}` po `PageSessionReady`, dopóki OSK jest otwarta. Pole z fokusem po Home, powrocie i przełączeniu z zewnątrz jest znowu znane Orchestratorowi, więc OK albo `Keyboard` na nim otwiera OSK.
- R11 (spec Open Questions „Nakładka OSK nad pełnoekranowym Edge”; AD-9 fallback; DW-40): Zmierzone jest, czy okno nakładki (topmost, `WS_EX_NOACTIVATE`) jest widoczne nad Edge w `--kiosk`, nie zabiera fokusu polu i przyjmuje kursor bez aktywacji; wynik, wybrana droga (nakładka albo OSK rysowana przez PageRuntime) i technika rysowania panelu są zapisane w AD-9.
- R12 (DW-6, DW-25): `InputHub` i `InputPolicy` są podzielone na części tematyczne bez zmiany zachowania, a utracony key-up połkniętej strzałki albo OK z `long` nie zamraża klawisza ani oczekującego `long`.
- R13 (epic-netflix-stabilization R5 „także bez mutacji `childList`”, retro tamtej epiki A3; AD-6; DW-84): Zmiana ekranu bez mutacji `childList` (sam adres, klasa albo tekst w miejscu) budzi rozpoznanie ekranu, więc host nie zostaje przy starym ekranie, a `error` może przejść w `limit`; pokrywa to Vitest.

## Constraints

- Lista metod CDP z AD-1 jest zamknięta (`Input.insertText` i `Input.dispatchKeyEvent` na niej są), a `Runtime.enable` jest zakazane w każdej ścieżce (AD-1).
- Tekst z OSK nigdy nie jest logowany ani nie przechodzi przez kolejkę Orchestratora (spec Constraints, AD-9, AD-13).
- WindowManager jest jedynym kodem, który zmienia widoczność, Z-order i foreground okna, także OSK (AD-15, reguła buildu z wpisu 5.6).
- Każdy nowy Command, Event i komunikat jest rekordem Core ze schematem i wygenerowanymi typami TS (AD-16).
- Własne `SendInput` mają znacznik w `dwExtraInfo`; flagi `LLKHF_INJECTED` samej w sobie hook nie ignoruje (AD-8).
- Wskaźnik nigdy nie jest połykany poza kliknięciem poza OSK w trybie `osk` (AD-8).
- Repo jest publiczne: fixture'y i dowody bez wpisanego tekstu prawdziwych wyszukiwań, danych konta i nazw profili.
- Żywą maszynę (MediaStation, Edge na `cdpPort` kafelka `netflix` z `apps.json`, domyślnie 9224 od 7.36, foreground, konto Netflix) prowadzi naraz jedna sesja (AGENTS.md).
- Późny autofokus Netflixa na świeżym `/search` zostaje bez zmian: driver nie zdejmuje fokusu z pola, a `focusin` po pierwszym `screen` to prawdziwe `true`, więc otwiera OSK (AD-6, R1; przegląd niezależny 7.35, retro epic-netflix-dpad R4).
- `SendPageOsk` jak każda komenda `SendPage*` ma wymagane pole `adoptionPending`, które nadawca ustawia jawnie, a host loguje jej nieudane dostarczenie według reguły hosta; budowa, która go dodaje, dodaje test kontraktu pola w każdym rekordzie `SendPage*`. Znaki OSK przez `TextSink` omijają Orchestrator, więc ich odrzucenie w oknie adopcji zostaje `warn` (AD-14, „Okno adopcji”, „Komendy”).
- Zmiany drivera i PageRuntime (AD-6, AD-13): nowy rodzaj celu to nowa wartość `PageActionTarget` w Core (hotfix drivera daje w jej miejsce `other`); nowy hak wybiera grupę z „Wyjątków haków” AD-6 (rzuca dalej albo połyka go runtime); driver nie wysyła niezaufanych zdarzeń klawiatury; wariant ringu `inset` tylko przez `focus.set`.
- Budowa poprawia AD sama albo przez architekturę według reguły „Zmiana AD w budowie” (architektura, Consistency Conventions; retro epic-netflix-stabilization A5).
- Żaden `verify`, kontrola ani plan budowy nie używa operacji zasilania ani ekranu: na UM760 `SC_MONITORPOWER` off to Modern Standby (Kernel-Power 506), nie samo wygaszenie (retro epic-netflix-stabilization, A1).
- Nowe komentarze w kodzie są po angielsku (`_bmad/custom/languages.toml`; retro epic-netflix-stabilization, A7).

## Done when

1. OSK pojawia się automatycznie na `textFocus` w Netflixie i nie zabiera fokusu z pola (AD-9).
2. Każdy znak od razu trafia do strony i wyniki `/search?q=` się aktualizują; long OK wstawia polski wariant bez litery bazowej (AD-8, AD-9).
3. Na ekranie jest jeden fokus, a kursor nie wychodzi poza okno OSK (AD-8, AD-9).
4. Back zamyka rząd wariantów, a potem OSK; Home zamyka OSK i pokazuje ekran główny (AD-8).
5. Po sesji wyszukiwania na UM760 wpisany tekst nie występuje w logach, Intents ani view-modelu (AD-9, AD-13).
6. Action `Keyboard` otwiera i zamyka OSK według tabeli routingu AD-8; w `shell` bez zgłoszonego `textFocus` nic nie robi (AD-8, AD-9).
7. `TextSink` `foreground` wpisuje znaki, w tym polskie warianty, do okna na pierwszym planie przez `SendInput` Unicode ze znacznikiem `dwExtraInfo`, a hook ich nie łapie; sprawdzone na Notatniku, którego uruchamia sam test (AD-8, AD-9).
8. Ekran zmieniony bez mutacji `childList` jest rozpoznany na nowo, co pokazuje Vitest, a kontrole D-pada i pauzy jako bramki regresji strony kończą się kodem 0 albo mają nie dotyczy z powodem (AD-6, R13).

## Boundaries

Okno OSK w `Shell/`, tryb `osk` w InputHub, `TextSink` (`web` w BrowserHost, `foreground` w `Platform/Input`), `ShowOsk`/`HideOsk` i bramka `Keyboard` w Orchestratorze (także gałąź `moonlight` i `native` z `target` `foreground`), wysyłka `osk` do strony, podział `InputHub` i `InputPolicy` (DW-25), rozpoznanie ekranu bez mutacji `childList` w PageRuntime (DW-84, R13). Obsługę `osk` w PageRuntime i `textFocus` dała epic-netflix-dpad (7.20). Nie: weryfikacja nad prawdziwym Plexem i UI Moonlighta (epic-moonlight-native); OSK w sesji streamu i automatyczne otwieranie OSK w aplikacjach natywnych (Non-goals); pola tekstowe Shella (w MVP ich nie ma).

## References

- parent — _bmad-output/initiative-mediastation-mvp/spec-mediastation/spec-mediastation.md, Capabilities CAP-9, Open Questions (nakładka OSK), Constraints (prywatność)
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-1, AD-6 (reguły drivera, „Wyjątki haków”, rozpoznanie ekranu), AD-7 (`textFocus`, `osk`), AD-8, AD-9, AD-13 („Hotfix drivera”), AD-14 („Okno adopcji”, „Komendy”, „Ślad”), AD-15, AD-16, Consistency Conventions („Zmiana AD w budowie”)
- ux — _bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md, Key Flows J3, Interaction Primitives → OSK, Pointer, Component Patterns → OSK; _bmad-output/initiative-mediastation-mvp/ux-mediastation/DESIGN.md (OSK, `focus-pill`, `input-active`); mockup `ux-mediastation/mockups/key-netflix-search-osk.html`
- ledger — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-6, DW-10, DW-11, DW-17, DW-22, DW-25, DW-40, DW-109, DW-110, DW-111, DW-112; od replanu 2026-11-11: DW-84, DW-86, DW-87, DW-88, DW-126, DW-146, DW-147, DW-150, DW-151, DW-152, DW-154, DW-156, DW-165, DW-187 i lista sweepu 8.11
- epic-netflix-stabilization — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-stabilization/epic-netflix-stabilization.md, R5, Notes (Known risk `SC_MONITORPOWER`, zamknięcie 2026-11-11, lekcje A1–A8)

## Notes

- Resolved (2026-11-06 (auto), inception): czy nakładka OSK działa nad pełnoekranowym Edge rozstrzyga wpis 1 (spike) i zapisuje wynik w AD-9; tracer (wpis 4) buduje drogę, którą wybierze. Pierwotne pytanie: czy nakładka OSK działa nad pełnoekranowym Edge (fallback: OSK rysowana przez PageRuntime). Rozstrzyga story 1 tej epiki, po story 1 epic-browserhost (tryb okna).
- Decision: dwie drogi wpisywania zostają — CDP `Input.insertText` dla webu, `SendInput` Unicode dla `foreground`; jedna droga przez `SendInput` odrzucona (change-osk-everywhere-github-update, 2026-10-18).
- Decision: nakładkę nad pełnoekranowym Plexem i polskie znaki przez `SendInput` w Plexie i UI Moonlighta rozstrzyga story „OSK w Plexie i UI Moonlighta” w epic-moonlight-native; ta epika sprawdza `foreground` na dev harness (2026-10-18).
- Waits on epic-input because: tryb `osk` w routingu, pointer i `ClipCursor`, Action `Keyboard` z mapowaniem z `input.json`.
- Waits on epic-browserhost because: story 1 ustala tryb okna, od którego zależy nakładka; `Input.insertText`.
- Waits on epic-netflix-dpad because: `textFocus` z drivera i obsługa `osk` w PageRuntime.
- Decision: ledger DW-6, DW-10, DW-11, DW-17, DW-22 i DW-25 przypisane tej epice; treść jest w `deferred-work.md` (refinement epiki 4, 2026-10-26).
- Update: spike 6.1 (`2ea151f`, 2026-10-27, UM760) rozstrzygnął tryb okna przeglądarki: `--kiosk` (AD-1), a źródło wersji poza CDP: `FileVersion` binarki i `Last Version` w `user-data-dir` (AD-13). Pytania o tryb okna w tych Notes są zamknięte; DW-38 (2026-10-27). Otwarte zostaje pytanie o nakładkę OSK nad pełnoekranowym Edge w `--kiosk` (DW-40).
- Resolved (2026-11-06 (auto), inception): sprawdzenie `foreground` z Done when 7 nie idzie przez dev harness. Test na bieżącej maszynie sam uruchamia Notatnik (`Process.Start`), stawia go na pierwszym planie, wpisuje przez prawdziwy `TextSink` `foreground` i odczytuje tekst kontrolki z powrotem, a działający hook tego samego procesu nie daje z tych wstrzyknięć Actions (wpis 7). Droga przez przycisk Klawiatura nad prawdziwym oknem `moonlight` albo `native` jest sprawdzana tam, gdzie da się je uruchomić, a nad Plexem w epic-moonlight-native. Pierwotne pytanie: Done when 7 zakłada dev harness z Notatnikiem, a po wpisie 5 epic-netflix-dpad harness obsługuje tylko `moonlight`, a `native` to `MissingHostPort`; story `TextSink` `foreground` musi nazwać sposób uruchomienia Notatnika (inception epic-netflix-dpad, 2026-10-30).
- Decision (2026-11-06 (auto), inception, DW-109): OSK otwiera każde `textFocus{active:true}` aktywnej aplikacji `web`, także z autofokusu Netflixa na świeżym `/search?q=` bez OK. Jedna reguła ze specu („OSK pojawia się automatycznie na `textFocus`”); Back ją zamyka. Odrzucone: osobny warunek „tylko po OK”, bo strona musiałaby rozróżniać źródło fokusu, a AD-7 tego nie niesie.
- Decision (2026-11-06 (auto), inception): technikę rysowania panelu OSK (WPF albo WebView2 z tokenami `DESIGN.md`) wybiera spike we wpisie 1 razem z drogą nakładki, bo obie zależą od tego, jak okno `WS_EX_NOACTIVATE` przyjmuje kursor i rysuje się nad kioskiem. Wynik idzie do AD-9, a wpis 4 go buduje.
- Decision (2026-11-06 (auto), inception): 11 wpisów. Kolejność: 1 spike nakładki (spec: pierwsza story epiki), 2 podział `InputHub` i `InputPolicy` przed ich rozszerzeniem (DW-25, otwierający refactor), 3 bramka i tryb w Core, 4 tracer, dalej jeden tor 5 → 6 → 7 → 8 → 9, obok 10 po 6, a 11 to Refactor sweep. Wpis 2 i wpis 3 mogą iść równolegle z wpisem 1, bo nie dotykają żywej maszyny.
- Decision (2026-11-06 (auto), inception): tracer to wpis 4: OSK nad wyszukiwarką Netflixa, D-pad po literach, OK wstawia literę przez `Input.insertText`, a wyniki się aktualizują; „Gotowe” i Back zamykają OSK z fokusem na wynikach. Poprzedzają go wpis 1, bo wybiera drogę nakładki, i wpis 3, bo daje `ShowOsk`/`HideOsk`, tryb `osk` i bramkę `Keyboard` w Core, których tracer potrzebuje na każdej warstwie. Wpis 2 nie jest jego warunkiem: tracer nie zmienia `InputHub`. Zaraz po tracerze idzie wpis 5, bo wpis 7 (pierwszy prawdziwy `SendInput`, najmniej pewny) potrzebuje wariantów i „Usuń”, a wpis 6 pełnego panelu pod kursorem. Gdy wpis 1 wybierze fallback w PageRuntime, wpisy 4–7 idą do re-slice przed startem wpisu 4.
- Decision (2026-11-06 (auto), inception): bez osobnej story e2e, bo źródła nie mają planu testów. Żywa kontrola wyszukiwania (`tools/check-osk-netflix.ps1`) powstaje we wpisie 4 i rośnie z wpisami 5, 6, 8 i 9, a od wpisu 4 sprawdza, że wpisany tekst-znacznik nie występuje w logach ani snapshocie (R7). Całość na TV sprawdza odbiór na UM760.
- Decision (2026-11-06 (auto), inception): Refactor sweep (wpis 11) dostaje też odroczenia z remediacji epic-netflix-dpad (Notes tamtej epiki, 2026-11-05; retro A14): DW-137, DW-138, DW-139, DW-141, DW-143.
- Decision (2026-11-06 (auto), inception): DW-6 to wpis 10: połknięta strzałka z siatką `repeat` w każdym trybie i oczekujący `long` OK (`shell`, `osk`), bo siatka w `InputPolicy` nie zależy od trybu; reset przy ponownej rejestracji hooka zostaje otwarty, bo InputHub nie rejestruje hooka ponownie i nie ma watchdoga.
- Decision (2026-11-06 (auto), inception): spike backlogu 16 (`_bmad-output/backlog/spike-epic-osk-deferred-risks.md`) przechodzi w wpisy tej epiki: DW-6 → 10, DW-10 → 7, DW-11 i DW-22 → 6, DW-17 → 3, DW-25 → 2. Zamknięcie spike'u jako `dropped` należy do sesji, która prowadzi tablicę.
- Deferred (2026-11-06 (auto), inception): DW-111 (zamknięcie OSK zaraz po ostatniej literze, ring na starej karcie) i część DW-40 o OSK nad kioskiem na TV sprawdza odbiór tej epiki na UM760.
- Assumption: bez `plan_checkpoint` i `done_checkpoint`, bo epika idzie bez nadzoru (2026-11-06 (auto)).
- Correction (2026-11-08 (auto), Sofia, retro epic-netflix-dpad A22): Constraints mówiły „Edge na 9222”; od 7.36 kafelek `netflix` używa `cdpPort` z `apps.json`, domyślnie 9224, bo 9222 trzyma klient agenta. Dopisane ograniczenie o późnym autofokusie `/search` (AD-6, R1) potwierdza Decision z 2026-11-06 (DW-109), niczego w niej nie zmienia.
- Decision (2026-11-11 (auto), Sofia, replan po epice 12, delegacja Orchestratora, ran on UM760 MEDIASTATION / F7BSI / EliteMini Series, HEAD `8992f66`): epika była pocięta przed epic-netflix-stabilization. Od tamtej pory zmieniły się architektura (AD-6, AD-7, AD-10, AD-13, AD-14 z `f6a4398`, budów 12.x i `de7a47c`: `adoptionPending` w każdej komendzie `SendPage*`, reguły drivera, „Zmiana AD w budowie”), rejestr (zamknięcie epiki 12, `2201934`, przypisało tej epice obserwacje kontroli D-pada i pauzy, DW-84, DW-88, DW-187 i listę sweepu) i lekcje procesu (retro epiki 12: A1, A6, A7). UX nie zmienił reguł OSK w EXPERIENCE (`e4c38da`, `8992f66`), więc companion UX zostaje ważny. Wymagania zmieniły się tylko o R13 (DW-84) i nowe ograniczenia; reszta to sposób dostarczenia. Droga: poprawić wpisy, które nie ruszyły (wszystkie w `backlog`), z zachowaniem `id`; nic nie jest porzucone ani cofnięte.
- Decision (2026-11-11 (auto), Sofia, replan): DW-84 (R13) to nowy wpis 12, a nie część wpisu 9, bo dotyka rozpoznania ekranu w `screen.ts`, a nie faktu `textFocus`, i da się go zbudować bez żywej maszyny; bez `after`, przed sweepem, który na niego czeka.
- Decision (2026-11-11 (auto), Sofia, replan): wpisy, które zmieniają `web/page` (4, 9, gdy dotknie strony, 12 i sweep 11), uruchamiają `tools/check-netflix-dpad.ps1` i `tools/check-netflix-pause.ps1` jako bramki regresji strony i drivera, a plan notuje, czy wróciła obserwacja DW-126, DW-146, DW-147, DW-150–DW-152, DW-154, DW-156 albo (przy problemie `restore`) DW-165; wpis rejestru dostaje `Update`. Znany czerwony krok wyłącza się jawnie, z nazwą kroku i wpisu DW (AGENTS.md).
- Decision (2026-11-11 (auto), Sofia, replan, lekcja A6): niezależny przegląd przed scaleniem mają wpisy 1, 4 i 7 (`risk` `high`) oraz 8 (ścieżka zamknięcia i `Failed`, wysyłka po `PageSessionReady`); zapis w Notes każdego z tych wpisów.
- Decision (2026-11-11 (auto), Sofia, replan, DW-187): `verify` wpisu 2 uruchamia `tools/check-home-s10.ps1 -InjectHome -Targets shell-hung` i mówi, że kod 0 dowodzi tylko `shell-hung`; Home pilotem nad obcym oknem sprawdza odbiór na UM760.
- Decision (2026-11-11 (auto), Sofia, replan): lista sweepu 8.11 to DW-137, DW-167, DW-180, DW-182, DW-184–DW-186, DW-202, DW-210–DW-214 i DW-217 (z dwoma komentarzami awarii z `de7a47c`); DW-138, DW-139, DW-141 i DW-143 wypadły, bo zamknął je sweep 12.10 (2026-11-10).
- Decision (2026-11-11 (auto), Sofia, replan): budowy tej epiki stosują regułę „Zmiana AD w budowie” (architektura, Consistency Conventions): nowa wartość zamkniętej listy, pole komendy, wpis logu, wynik pomiaru i wykonanie zapisanego kierunku poprawia budowa sama w gałęzi ticketu, ze znacznikiem `[ticket <ref>]` i `(auto)` oraz wpisem `event` w `.memlog.md` architektury; odwrócenie reguły, nowe AD, rozszerzenie list AD-1 i wybór, który zmienia kontrole albo odbiór innych wpisów, idą przez Winstona. Przykłady w tej epice: `SendPageOsk` na listach AD-7 i AD-14 (wpis 4) i wynik spike'u w AD-9 (wpis 1) robi budowa; fallback w PageRuntime, który zmienia wpisy 4–7, idzie przez architekturę.
- Decision (2026-11-11 (auto), Sofia, replan): DW-198 (pasek kontrolek odtwarzacza) i DW-219 (pierwszeństwo nakładki przed przyciskiem pominięcia) nie należą do tej epiki, bo nie dotyczą klawiatury, a przepisują gałąź `watch` drivera; idą do nowej epiki 13 `epic-netflix-player` (szkielet w breakdownie inicjatywy, rekomendacja UX z `8992f66`).
- Decision (2026-11-11 (auto), Sofia, replan, sprawdzenie zestawu): wpis 12 zostaje bez `after` na 4 i 9, bo zmienia rozpoznanie ekranu (`screen.ts`, tick runtime), a 4 i 9 obsługę `osk` i `textFocus`; Build lead scala je po kolei, więc wspólny `web/page` nie koliduje. Krawędzie 8 → 7 i 9 → 8 zostają jako jeden tor, bo wszystkie zmieniają kod OSK w Orchestratorze i oknie OSK (Decision z 2026-11-06). Odrzucone z tego sprawdzenia: przepisanie odwołań na format `typ — ścieżka` (format zostaje jak w całym drzewie) i rozbicie długich `verify` wpisów 4 i 11 (zostają jedną kontrolą do uruchomienia; kryteria daje refinement, gdy ktoś go zleci).
- Deferred (2026-11-11 (auto), Sofia, replan): odbiór tej epiki na UM760 obejmuje, obok DW-111 i części DW-40, obserwacje DW-86 (prawdziwy `limit`, „nie dotyczy” bez dwóch innych strumieni), DW-87 (inny profil tylko za zgodą użytkownika) i DW-88 (OK na profilu z PIN-em, gdy konto ma taki profil; PIN to wejście tekstowe) oraz Home pilotem nad obcym oknem (DW-187).
