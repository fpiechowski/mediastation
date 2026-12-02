# Recenzja uzgodnienia: initiative-headless-tests → spine (AD-18–AD-21 i poprawki)

- Data: 2026-12-02 (auto).
- Maszyna: ALDER (host `ALDER`, płyta `B760 Pro RS/D4`). Sprawdziłem ją poleceniem z AGENTS.md.
- Tryb: tylko odczyt. Spine bez zmian. Bez aplikacji, Edge, przeglądarki i `tools/check-*`.

## Zakres

- Spine: `architecture-mediastation.md`, AD-1 „Zakazane” (l. 113), AD-13 „release” (l. 695), „Środowiska” (l. 702), „Testy” (l. 705), AD-18 (l. 953–978), AD-19 (l. 980–1002), AD-20 (l. 1004–1031), AD-21 (l. 1033–1089), Consistency Conventions (l. 1103–1105), Stack (l. 1134–1135), Structural Seed (l. 1156–1165), tabela „Zakres initiative-headless-tests → architektura” (l. 1200–1215), Deferred (l. 1236–1241), otwarte pytania (l. 1245–1247).
- Wejścia: `initiative-headless-tests.md` (całość), `brief-headless-tests.md` (całość), `research-headless-tests-nightly-smoke.md` sekcje 1–6.
- Tło (tylko odczyt): `_bmad/custom/fp-lead-core.toml`, `_bmad/custom/fp-verification.toml`, `tools/check-checks-module.ps1`, `tools/netflix-dump-screens.mjs`, `tools/pause-measure.ps1`, nagłówki `tools/check-dpad-*.ps1`, `tools/check-watch-keys-prompt.ps1`, `tools/check-log-append.ps1`.

## Werdykt

Każde R, C i ADR ma adres w AD. Spine nie łamie decyzji użytkownika (a), (b) i (c). Ale struktura AD gubi kilka cichych wymagań:

- 2 sprzeczności z wejściem: status `gap` wobec R2 (F2) i drugi pisarz `foreground.lock` wobec granicy inicjatywy (F4).
- 1 niezapisana granica decyzji użytkownika: „jeden pomiar” ekranów (F6).
- 1 blokada przepływu: przy `live_checks = false` albo bez profilu żaden bieg epiki nie jest zielony, więc żadna epika nie dojdzie do odbioru (F1).
- 1 regres bramki: cztery skrypty self-testów dpad wypadają z `merge_checks` (F3).

Wagi: 2 wysokie, 5 średnich, 2 niskie, plus 9 uwag drobnych.

## Ustalenia

| # | Waga | Miejsce w spine | Wejście | Problem | Poprawka |
| --- | --- | --- | --- | --- | --- |
| F1 | wysoka | AD-21 l. 1040 (`live-checks-off` → `could-not-run`), l. 1057 (zielony = bez FAIL i bez `could-not-run`; odbiór dopiero po zielonym), l. 1066 (`no-profile` → `could-not-run`); Binds l. 1037 | C6 (initiative l. 46): „Do czasu wdrożenia nowego flow żywe checki są wyłączone”; otwarte pytanie o profil ALDER (l. 83); AGENTS.md: nie blokować pracy na checku tylko dla operatora; R3 (l. 28) | (1) Dziś `live_checks = false`. Runner odmawia, więc bieg nie jest zielony, a epika nie idzie do odbioru. To samo bez profilu Netflixa na ALDER. Spine nie ma reguły przejścia. (2) Spine nie mówi, kto i kiedy przełącza `live_checks`. Wyłączył je użytkownik (2026-11-29), więc włączenie też jest jego decyzją. (3) Przy `live_checks = true` dzisiejsze `merge_checks` (`fp-lead-core.toml` l. 25) uruchamiają pełny `dotnet test` z testami `Desktop` przy każdym scaleniu. `verification_stage` i `fp-verification.toml` (l. 7–11) każą uruchamiać żywe checki per ticket. AD-18 i AD-21 nie wiążą ani `verification_stage`, ani `fp-verification`. Przełączenie przed epiką flow wraca żywe checki do buildu ticketu (łamie R3). | Dopisać w AD-21 regułę przejścia: (a) co daje bieg epiki przy `live-checks-off` i `no-profile` (np. epika idzie do odbioru jak dziś, a handoff to mówi; albo `not-applicable`); (b) `live_checks` przełącza użytkownik, dopiero gdy `merge_checks` wołają tylko skrypt bramki (AD-20); (c) dodać `verification_stage`, `fp-verification` i `fp-verification.toml` do Binds: etap weryfikacji nigdy nie uruchamia `tools/check-*` bez `-SelfTest`. |
| F2 | wysoka | AD-21 l. 1051 (`gap`), l. 1053, l. 1056 (test mapy), l. 1057 (bieg epiki: tylko `live-only`) | R2 (l. 27): dowód „mapa bez luki bez rozstrzygnięcia”; Done when 1 (l. 50); brief SC2 (l. 84); R1 (l. 26): „Każda pozycja żywych checków” | (1) Test mapy przepuszcza `gap` z `reason`, więc nie egzekwuje R2. (2) Pozycja `gap` nie ma testu L0–L4 i nie biegnie w żywym biegu. Znana luka traci każdą ochronę; to gorzej niż `live-only`. (3) Test mapy nie sprawdza kompletności R1: czy każdy krok każdego checku L7 ma pozycję. Nie sprawdza też pola `run` przy `live-only`, więc błąd wyjdzie dopiero w nocnym biegu. | `gap` biegnie w żywym biegu epiki jak `live-only` (potrzebuje `run`). Albo `gap` to stan przejściowy, a test mapy daje FAIL przy `gap` od zamknięcia epiki mapy. Dodać test kompletności (zbiór checków L7 z `tools/check-*.ps1` ⊆ prefiksy `id`) i test `run` (check i krok istnieją). |
| F3 | średnia | AD-20 l. 1012–1016 (lista kroków bramki; „Żadne z nich nie ma własnej listy kroków”); AD-18 l. 968 (L4: tylko `check-checks-module.ps1` i `check-run-entries.ps1`), l. 971 (L7: „żywe checki `tools/check-*` (bieg bez `-SelfTest`)”) | R10 (l. 35); badanie 1.2 grupa E (l. 63); badanie sekcja 4 (l. 143): warstwy z kontem i bez konta „rozdzielone już w nazwach checków i w bramkach” | `check-dpad-verdict.ps1`, `check-watch-keys-prompt.ps1`, `check-dpad-title-steps.ps1` i `check-dpad-login-step.ps1` to self-testy bez przełącznika `[switch]$SelfTest` (sprawdzone). Dziś biegną w `merge_checks` (`fp-lead-core.toml` l. 27); pierwszy z nich to bramka regresji werdyktu dpad (DW-96). `run-all-check-selftests.ps1` ich nie znajdzie, a skrypt bramki ich nie woła. Po przejściu `merge_checks` na skrypt bramki przestaną biec przy tickecie i w CI. Tak samo `check-log-append.ps1`. Tekst wiersza L7 klasyfikuje je jako żywe checki, choć reguła zasobu (l. 960) daje L4. Rozdział w nazwach z badania nie przeszedł. | W AD-20 dodać do bramki każdy `tools/check-*.ps1` bez pulpitu w zwykłym biegu (lista albo reguła AST, np. znacznik w nagłówku). W AD-18 zmienić wiersz L7 na „check, którego zwykły bieg dotyka pulpitu albo konta” i nazwać pięć skryptów w L4. |
| F4 | średnia | AD-21 l. 1048: „piszą go tylko runner żywego biegu i `pause-measure.ps1`”; ten sam AD, Prevents l. 1038: „drugi pisarz `foreground.lock`”; AD-18 l. 975: żywy bieg „tylko przez runner” | Boundaries (l. 64): „Must not change: … `foreground.lock` pisze tylko runner żywego biegu”; R4 (l. 29) | Sprzeczność wewnątrz AD-21 i z granicą inicjatywy. `pause-measure.ps1` gra Netflixa na `/watch` przez godziny, zajmuje ekran planu i pisze lock (`pause-measure.ps1` l. 129). Zadanie `MediaStation-PauseMeasure` jest dziś wyrejestrowane, ale po ponownej rejestracji ominie bramkę bezczynności (R4) i runner (AD-18). | Pomiar pauzy jako pozycja runnera albo zakaz: `pause-measure.ps1` nie biegnie poza runnerem. Prevents i Rule mają mówić to samo. |
| F5 | średnia | AD-21 l. 1041–1047 (bramka bezczynności), l. 1060 (wyzwalacz sondy, odrzucona automatyzacja Nimbalyst), otwarte pytanie l. 1246 | Brief l. 35 (ALDER „także do gier”), l. 59 („Gdy użytkownik aktywnie używa komputera albo gra, agent nie uruchamia checków. Checki biegną na przykład w nocy, gdy komputer stoi włączony”); R4; AD-18 l. 976 („także UM760”) | (1) Brief nazywa grę wprost. Gra na padzie w oknie bez ramki zwykle nie zmienia `GetLastInputInfo` i daje QUNS 5, a lista zajętości nie ma gier. Spine pisze, że lukę „zamykają” sygnały `notification` i `process`, ale tego nikt nie zmierzył. (2) `QUNS_NOT_PRESENT` (blokada) daje `could-not-run`. Na komputerze z auto-blokadą albo uśpieniem po bezczynności nocny bieg nie wystartuje nigdy. Spine nie nazywa warunku maszyny ani właściciela (ustawienia komputera to sprawa użytkownika, jak „Podział z autorem” w AD-13). (3) Po `busy` bieg epiki kończy się `could-not-run`. Spine nie mówi, kto ponawia i kiedy. Automatyzację Nimbalyst odrzucono dla sondy, bo „wymaga sesji agenta w nocy”; bieg epiki ma tę samą potrzebę i nie ma mechanizmu. (4) Runner nie przerywa pozycji w toku. Użytkownik, który wraca w trakcie, dostaje `SendInput` w swoje okno. Ryzyko nie ma zapisu „przyjęte”. (5) Na UM760 `MediaStation.exe` działa stale (`--supervise` od logowania), więc sygnał `process` daje tam zawsze `busy`. | Sygnał pada od pierwszej wersji (próbkowanie `XInputGetState.dwPacketNumber` przez ok. 60 s) albo lista procesów gier i launcherów przed włączeniem `live_checks`. Zapisać warunek maszyny (bez blokady i uśpienia w oknie biegu, albo „wake to run”) jako decyzję użytkownika. Nazwać wyzwalacz biegu epiki (np. jednorazowe zadanie Task Scheduler z tym samym runnerem albo ponawianie Epic Leada z limitem prób). Zapisać ryzyko (4) z datą `(auto)`. Rozstrzygnąć (5) dla UM760. |
| F6 | średnia | AD-21 l. 1061 (flagi AD-1 bez `--kiosk`, więc z `--autoplay-policy=no-user-gesture-required`, bez `--mute-audio`), l. 1065 (pomiar = „jedna pozycja runnera”); AD-19 l. 994 (tryb „konto, tylko odczyt”) | Decyzja użytkownika 2026-11-28 (l. 76): „jeden pomiar … jest dozwolony”; decyzja (b) (l. 80) zmienia tylko miejsce; badanie 6, pytanie 6 (l. 187): zwiastun billboardu jako strumień, „pomiar razem z pytaniem 1”; badanie 3.2 p. 1 (l. 124); `tools/netflix-dump-screens.mjs` l. 197 ma `--mute-audio` | (1) Granica „jeden pomiar” nie przeszła: pozycja runnera może biec wiele razy. (2) Pytanie 6 zniknęło. Sonda na stronach przeglądania z autoplay bez gestu może grać zwiastun billboardu. Zwiastun może zająć ekran planu (tego zakaz `/watch` miał uniknąć) i grać dźwięk w nocy w domu. Skrypt, na którym sonda się wzoruje, ma `--mute-audio`, a spine go nie nazywa. (3) Strażnik „tylko odczyt” blokuje tylko `Page.navigate` klienta. Nawigacja, którą robi strona (autoplay, klik w `Runtime.evaluate`), do `/watch` przechodzi. | AD-21: pomiar biegnie raz, drugi bieg to nowa decyzja użytkownika. Pomiar obejmuje pytanie 6. Sonda i pomiar dostają `--mute-audio` (flaga narzędzia, nie hosta; lista AD-1 bez zmian). Strażnik słucha `Page.frameNavigated` i przerywa bieg na `/watch`. |
| F7 | średnia | AD-21 l. 1064 („odświeżenie to ticket”); AD-19 l. 994 (ręczny zrzut „nie jest sondą i dalej może otworzyć `/watch`”); AD-18 l. 960, l. 975–976 (konto tylko w L6, L7, L8 i pomiarze; nigdy w buildzie ticketu) | R6 (l. 31); brief SC6 (l. 88); badanie 3.2 p. 4 (l. 130); badanie sekcja 4 (l. 142): „Sonda je odświeża, kontrakt je sprawdza” | (1) Nikt nie zamienia `drift` na ticket. Raport leży w `%LOCALAPPDATA%` na ALDER, a powiadomienie jest lokalne. (2) Spine nie mówi, gdzie i jak długo zostaje oczyszczony zrzut sondy, więc ticket odświeżenia nie ma wejścia. (3) Sonda nie zrzuca ekranów `watch`. Ich odświeżenie wymaga `netflix-dump-screens.mjs` z kontem i `/watch`. Ten skrypt nie ma warstwy w AD-18 i biegłby w buildzie ticketu, wbrew R3 i AD-18. | AD-21: oczyszczony zrzut zostaje w `live-runs\<ts>\` jako wejście ticketu. Ręczny zrzut to pozycja runnera (L7, z bramką i lockiem), nigdy krok ticketu. Właściciel przejścia `drift` → ticket w `fp-lead-core` (np. Lead, który startuje następny). |
| F8 | niska | AD-19 l. 998 („ring na widocznym elemencie”); Deferred l. 1239 („Style serwisu w fixture'ach”) | Brief l. 42: problem „bez prawdziwego layoutu przeglądarki”; badanie 2 (l. 95): zaleta L3 to layout, `getBoundingClientRect`, `elementFromPoint` | Oczyszczone fixture'y nie mają CSS serwisu. „Widoczny” w L3 nie znaczy „widoczny na stronie Netflixa”. Spine uczciwie to odkłada, ale mapa może oznaczyć pozycję układu (ring poza ekranem, ring zasłonięty) jako `covered` przez L3. Problem z briefu jest rozwiązany tylko częściowo. | W AD-21 (mapa): pozycja, która sprawdza układ albo widoczność na stronie serwisu, nie dostaje `covered` tylko przez L3. Zostaje `live-only`, dopóki wiersz z Deferred nie wróci. |
| F9 | niska | AD-18 l. 978: „launches the app or Edge” nie obejmuje Edge headless L3 i L4; tekst AGENTS.md i `fp-lead-core.toml` „poprawia epika flow” | Boundaries (l. 58): ścieżka tracer „mapa → kontrakt headless → CI → sonda → flow”; AGENTS.md, decyzja użytkownika 2026-11-29 | AD zmienia czytanie reguły z decyzji użytkownika decyzją `(auto)`. Kierunek jest dobry, bo brief (zatwierdzony przez użytkownika) chce headless Edge przy każdym pushu. Ale epika flow jest ostatnia, po epikach L3 i CI. Do tego czasu sesja, która czyta AGENTS.md dosłownie, odmówi L3, albo recenzja zgłosi naruszenie. | Poprawić tekst AGENTS.md i `fp-lead-core.toml` (definicja „live check” i headless) przed pierwszą epiką, która uruchamia L3, a nie w epice flow. |

## Uwagi drobne

- N1. Backlog Lead. AD-21 l. 1040 nazywa tylko Epic Leada. Tickety backlogu, które zmieniają host albo driver, idą do `fp-acceptance` bez żywego biegu. Wejścia też tego nie mówią (R3 i R5 mówią o epikach). Dopisać jako otwarte pytanie.
- N2. R5 i brief SC5 (l. 87) dają kolejność: test bez pulpitu, a „gdy to niemożliwe” wpis „tylko żywy check”. AD-21 l. 1058 i AD-18 l. 977 piszą „albo”, czyli wybór równorzędny. Reguła „najniższa warstwa” (l. 977) częściowo to trzyma. Dopisać: `reason` przy `live-only` mówi, dlaczego test L0–L4 jest niemożliwy.
- N3. AD-1 `Binds` (l. 87) zostaje „BrowserHost, page bundle, smoke test, OSK”, a „Zakazane” (l. 113) wiąże teraz całe repo. AD-13 „Własne CDP kontroli”, „Zakres” (l. 710) dalej mówi tylko o `tools/check-*`, a AD-19 daje własnego klienta CDP także testom L3 w `web/` i sondzie. Dopisać odsyłacze.
- N4. Badanie 5.2, epika 2 (l. 165): zapis MHTML jako format fixture'u. AD-19 zostaje przy HTML bez wpisu „Odrzucone”.
- N5. Badanie 3.2 p. 3 (l. 126–129): trzy sygnały dryfu. AD-21 l. 1063 bierze L3 i różnicę selektorów. L2 na świeżym zrzucie i stan ekranu z PageRuntime na żywo znikają bez „Odrzucone” (powód dla L2 wynika z AD-19 l. 998, ale go nie zapisano). DW-86: prawdziwego ekranu `limit` nie zmierzono, więc prawdziwy `limit` może dać `drift` zamiast `could-not-run`.
- N6. „Najwyżej jeden bieg na noc i serwis” (AD-21 l. 1062) nie ma mechanizmu. Ręczne wywołanie runnera z pozycją sondy da drugi bieg. Runner może czytać datę ostatniego raportu sondy.
- N7. Bramka przy każdym tickecie na ALDER uruchamia `check-checks-module.ps1`: zminimalizowane okno WinForms i `Save-Evidence` bez okna, czyli zrzut ekranu użytkownika na dysk. AD-18 l. 974 mówi „Nie zajmuje … ekranu”, a wiersz L4 (l. 968) daje wyjątek. Ekranu nie zajmuje, ale go czyta, także w czasie gry. Zapisać jako przyjęte albo przenieść ten przypadek do L5.
- N8. Badanie 6, pytanie 7 (koszt minut): AD-20 l. 1026 rozstrzyga je zdaniem „darmowy dla repo publicznego” bez źródła. Zgadza się z zasadami GitHub dla standardowych runnerów, ale warto dać źródło.
- N9. Decyzja użytkownika 2026-11-28 o sondzie na prawdziwym koncie (initiative l. 75) to akceptacja ryzyka regulaminu (badanie 6, pytanie 2). AD-18 i AD-21 cytują decyzje (a) i (b), ale nie tę, która w ogóle pozwala na sondę.

## Macierz uzgodnienia

Werdykty: **wylądowało**, **częściowo** (co brakuje), **sprzeczne** (jak), **poza architekturą** (dlaczego).

### Wymagania

| Pozycja | Werdykt | AD | Uwagi |
| --- | --- | --- | --- |
| R1 mapa pełna | częściowo | AD-21 l. 1049–1056 | Statusy i pola są. Brak testu kompletności i walidacji `run` (F2). |
| R2 luka rozstrzygnięta | sprzeczne | AD-21 l. 1051, 1056, 1057 | `gap` z `reason` przechodzi test i nie biegnie nigdzie (F2). |
| R3 Ticket Lead bez żywych checków | częściowo | AD-18 l. 975, AD-21 l. 1040 | Reguła jest. `verification_stage` i `fp-verification` niezwiązane (F1). Backlog (N1). Dowód „zapis builda” to flow. |
| R4 bezczynność | częściowo | AD-21 l. 1041–1047 | Jedna funkcja, wpis `idleVerdict`, test gałęzi są. Gra, blokada, uśpienie, brak przerwania, UM760 (F5). Drugi pisarz locka omija bramkę (F4). |
| R5 regresja → ticket i test | wylądowało, z uwagami | AD-18 l. 977, AD-21 l. 1057–1058 | Kolejność „test, a gdy niemożliwe live-only” osłabiona (N2). Zielony bieg nieosiągalny przy `live-checks-off` i `no-profile` (F1). |
| R6 sonda wyprzedza użytkownika | częściowo | AD-19 l. 999, AD-21 l. 1059–1064 | Wykrywanie jest. Brak właściciela `drift` → ticket i wejścia ticketu (F7). Sygnały dryfu (N5). |
| R7 CI przy każdym pushu | wylądowało | AD-20 l. 1024–1031 | Test w Core pilnuje workflow. |
| R8 liczba pominięć `Desktop` | wylądowało | AD-20 l. 1011, 1017–1022 | `skipped=0` i `desktopExcluded` mocniejsze niż R8. |
| R9 kontrakt w headless Edge | wylądowało, z uwagą | AD-19 l. 987–1001 | Przypadki zachowania złapią zmianę selektora. Układ bez CSS serwisu (F8). |
| R10 `-SelfTest` przy tickecie i w CI | częściowo | AD-20 l. 1012–1016, 1023 | Self-testy z przełącznikiem są. Pięć skryptów bez przełącznika wypada (F3). |
| R11 pomiar ekranów | częściowo | AD-21 l. 1065, l. 1247 | Miejsce, bramka i lock są. Granica „jeden pomiar” i pytanie 6 brak (F6). |
| R12 flow w `fp-epic-lead` i `fp-lead-core` | wylądowało | AD-21 Binds l. 1037, AD-18 l. 978 | Tekst skilli to praca epiki. Termin poprawki AGENTS.md (F9). |

### Ograniczenia

| Pozycja | Werdykt | AD | Uwagi |
| --- | --- | --- | --- |
| C1 sonda tylko odczyt, lock, bez commitów, `limit` → could-not-run, raz na noc, bez logowania | częściowo | AD-21 l. 1059–1064, AD-19 l. 994 | Każdy punkt ma tekst. Strażnik nie łapie nawigacji strony do `/watch`, brak `--mute-audio` (F6), brak mechanizmu „raz na noc” (N6). |
| C2 maszyna agenta, głównie ALDER | wylądowało | AD-13 l. 702, AD-18 l. 976, AD-21 l. 1060 | Zastępuje „tylko UM760” poprawnie. |
| C3 runner GitHub bez konta, bez self-hosted | wylądowało | AD-18 l. 976, AD-20 l. 1027 | Dodatkowo: bez `schedule`, L3 bez sieci. |
| C4 bez Playwrighta, harness w AD-13, fałszywki po stronie testów | wylądowało | AD-1 l. 113, AD-19 l. 987–997, AD-13 l. 724 | Odsyłacze AD-1 `Binds` i AD-13 „Zakres” (N3). |
| C5 sygnał stopu | wylądowało (część architektury) | AD-21 l. 1058, Conventions l. 1105 | Liczenie po `id` jest. Pytanie do użytkownika przez Initiative Leada to flow, poza architekturą. |
| C6 checki wyłączone do wdrożenia flow, jedna sesja, `hitl = false` | częściowo | AD-21 l. 1040, 1048 | Przełącznik i lock są. Brak reguły przejścia (F1). `hitl` poza architekturą. |

### Decyzje użytkownika

| Pozycja | Werdykt | AD | Uwagi |
| --- | --- | --- | --- |
| 2026-11-28: sonda na prawdziwym koncie, tylko odczyt, bez `/watch`, z lockiem | wylądowało (miejsce zmienione przez (a)) | AD-18 l. 976, AD-21 l. 1059–1064 | Spine nie cytuje tej decyzji (N9). |
| 2026-11-28: jeden pomiar ekranów | częściowo | AD-21 l. 1065 | „Jeden” nie przeszedł (F6). |
| (a) sonda na maszynie agenta po bezczynności | wylądowało | AD-13 l. 702, AD-18 l. 976, AD-21 l. 1041, 1060 | Ta sama bramka co checki (jedna funkcja). |
| (b) pomiar jak sonda | wylądowało | AD-18 l. 976, AD-21 l. 1065 | Liczba pomiarów (F6). |
| (c) checki raz na epikę, Epic Lead, regresja → ticket w tej epice, flow w skillach | wylądowało | AD-18 l. 975, AD-21 l. 1040, 1057–1058 | Mechanizm czekania na bezczynność brak (F5). |
| AGENTS.md 2026-11-29: `live_checks` off, Desktop tylko przy włączonym | wylądowało, z uwagą | AD-20 l. 1011, AD-21 l. 1040 | Kto przełącza i kiedy (F1). Czytanie „launches … Edge” (F9). |

### Badanie

| Pozycja | Werdykt | AD | Uwagi |
| --- | --- | --- | --- |
| ADR-A harness w headless Edge | wylądowało (wariant ostrzejszy) | AD-1 l. 113, AD-19 | Badanie zostawiało furtkę „Playwright tylko w `tests/` lub `tools/`”; spine ją zamknął z powodem. Architektura ma do tego prawo (initiative l. 84). Lista flag hosta bez zmian (AD-19 l. 995). |
| ADR-B konto tylko na UM760, nocą, tylko odczyt | wylądowało, poprawione przez (a) i (b) | AD-18 l. 976 | „Tylko UM760” poprawnie zastąpione maszyną agenta. |
| ADR-C cecha `Desktop` i podział bramek | wylądowało | AD-20 l. 1011, AD-21 l. 1057 | Pominięcia L5 liczy raport żywego biegu. |
| 3.2 p. 5: lock jak `pause-measure.ps1` | wylądowało, z sprzecznością | AD-21 l. 1040, 1048 | Drugi pisarz (F4). |
| 3.2 p. 5: okno nocne, najpierw sprawdzić, czy MediaStation nie działa | wylądowało | AD-21 l. 1044, 1060 | UM760 zawsze `busy` (F5). |
| 3.2 p. 5: `limit` / „konto w użyciu” → could-not-run | wylądowało | AD-21 l. 1062 | DW-86 (N5). |
| 3.2 p. 5: najwyżej jeden bieg na noc i serwis | wylądowało bez mechanizmu | AD-21 l. 1062 | N6. |
| 3.2 p. 5: bez logowania, kopia profilu | wylądowało | AD-21 l. 1061–1062, 1066 | `no-profile` blokuje odbiór (F1). |
| 3.2 p. 1: tylko odczyt, bez `/watch` | częściowo | AD-21 l. 1062, AD-19 l. 994 | Nawigacja strony i zwiastun (F6). |
| 3.2 p. 2: zrzut i oczyszczenie, surowy zrzut poza repo | wylądowało | AD-21 l. 1063–1064 | Miejsce oczyszczonego zrzutu (F7). |
| 3.2 p. 3: trzy sygnały dryfu | częściowo | AD-21 l. 1063 | N5. |
| 3.2 p. 4: raport, bez commitów, odświeżenie przez ticket | częściowo | AD-21 l. 1064 | Właściciel i dostęp do konta (F7). |
| 3.2 p. 6: nowy driver od pierwszego dnia | wylądowało | AD-19 l. 1002, Deferred l. 1238 | — |
| 5.1 piramida L0–L8 | wylądowało (zmienione przez (a)–(c)) | AD-18 l. 960–973 | Grupa E i wiersz L7 (F3). |
| 5.2 kandydaci na epiki | poza architekturą | — | Cięcie robi Sofia. MHTML (N4). |
| Sekcja 4: rozdział warstw w nazwach checków | nie wylądowało | AD-18 | F3. |
| 6, pyt. 1: przeglądanie a limit ekranów | wylądowało | AD-21 l. 1065, l. 1247 | — |
| 6, pyt. 2: regulamin | poza architekturą | — | Decyzja użytkownika 2026-11-28 (N9). |
| 6, pyt. 3: DRM w headless | wylądowało (Deferred) | l. 1237, AD-19 l. 1001 | — |
| 6, pyt. 4: sesja interaktywna w CI | wylądowało (Deferred) | l. 1236, AD-20 l. 1023 | — |
| 6, pyt. 5: konta HBO Max i Disney+ | poza zakresem | l. 1238 | Osobna inicjatywa. |
| 6, pyt. 6: zwiastun billboardu jako strumień | nie wylądowało | — | F6. |
| 6, pyt. 7: koszt minut | wylądowało bez źródła | AD-20 l. 1026 | N8. |

### Brief i granice: ciche wymagania

| Pozycja | Werdykt | AD | Uwagi |
| --- | --- | --- | --- |
| „Agenci dostają szybkie testy zamiast `not-applicable: live checks off`” (l. 79) | wylądowało | AD-18 l. 974 | Bramka biegnie też przy `live_checks = false`. |
| „Gdy użytkownik … gra, agent nie uruchamia checków” (l. 59) | częściowo | AD-21 l. 1041–1047 | F5. |
| „Checki biegną na przykład w nocy, gdy komputer stoi włączony” (l. 59) | częściowo | AD-21 | Blokada, uśpienie, ponawianie (F5). |
| Problem „bez prawdziwego layoutu” (l. 42) | częściowo | AD-19, Deferred l. 1239 | F8. |
| Domownicy nie trafiają na zepsuty driver (l. 78) | częściowo | AD-21 | Pętla dryf → ticket bez właściciela (F7). |
| Must not change: lista flag hosta (l. 64) | wylądowało | AD-19 l. 995, AD-21 l. 1061 | — |
| Must not change: lock pisze tylko runner (l. 64) | sprzeczne | AD-21 l. 1048 | F4. |
| Poza zakresem: różnice ALDER/UM760 | wylądowało | AD-13 l. 702 | Odbiór epiki zostaje na UM760. |
| Otwarte pytanie: profil Netflixa na ALDER (l. 83) | wylądowało | l. 1245, AD-21 l. 1066 | Skutek dla odbioru (F1). |
| Otwarte pytanie: wybór narzędzi i ADR A–C (l. 84) | rozstrzygnięte | AD-19, AD-18, AD-20 | — |

## Sprzeczności z decyzjami użytkownika

- Decyzje (a), (b) i (c): brak sprzeczności.
- Decyzja 2026-11-28 o pomiarze („jeden pomiar”): spine jej nie łamie wprost, ale tekst AD-21 pozwala na powtórki. To trzeba zamknąć w AD-21 (F6).
- Decyzja 2026-11-29 (AGENTS.md, „launches the app or Edge”): AD-18 l. 978 zawęża ją decyzją `(auto)`. Brief zatwierdzony przez użytkownika wspiera ten kierunek, więc to nie jest sprzeczność co do treści. Ryzyko leży w terminie poprawki tekstu (F9).
- Decyzja 2026-11-29 (`live_checks` off): spine wiąże z nią odbiór epiki, ale nie mówi, że przełączenie to decyzja użytkownika (F1).

## Poza architekturą

- Dowody R3 i R12 (zapis builda, tekst skilli), pytanie do użytkownika przy sygnale stopu (C5), `hitl = false` (C6), cięcie na epiki i „Done when” (Sofia), regulamin serwisów (decyzja użytkownika 2026-11-28), konta HBO Max i Disney+.
