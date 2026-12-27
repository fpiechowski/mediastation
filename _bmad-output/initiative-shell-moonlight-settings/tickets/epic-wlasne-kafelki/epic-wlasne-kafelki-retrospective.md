---
epic: epic-wlasne-kafelki
date: 2026-12-27
verdict: rejected
criteria: declared
headless: true
---

# Retrospektywa: epic-wlasne-kafelki

Bieg: `bmad-retrospective -H`, maszyna ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`), 2026-12-27. Worktree `pure-tower`, gałąź `doc/epic-wlasne-kafelki-retro`, baza `master` `9c918463`. Retro czyta pliki, git, kod, plany, metryki, handoffy i logi bramek. Retro nie uruchamia aplikacji, Edge, Moonlight, testów, bramki ani żadnego `tools/check-*`. Werdykt retro to werdykt maszyny, nie odbiór użytkownika.

**W skrócie:** 11 z 11 ticketów jest scalonych, a bramka jest zielona. Dwa wymagania nie są jednak spełnione w całości: E02-REQ-13 (A1) i E02-REQ-07 (A2). Obie wady są znane z przeglądów i leżą w backlogu, ale żaden człowiek ich nie przyjął. Dlatego werdykt to `rejected`, aż obie naprawy wejdą albo użytkownik przyjmie te wady.

Skróty: `briefs` to `%TEMP%\mediastation-briefs\`. „Plan 2.n” to plik `*-plan.md` ticketu w `tickets/`. ARCH to `architecture-mediastation.md`. DW to wpis w `_bmad-output/initiative-mediastation-mvp/deferred-work.md`.

## Epic summary

`tickets.py status`: 11 wpisów, wszystkie `done`. Żaden nie stoi na `built`. `pending_tickets` jest puste.

Kolejność jak przy scalaniu:

| Ticket | Merge | Zmiana (bez `_bmad-output/`) | Przegląd niezależny | Czas wall | Koszt |
|---|---|---|---|---|---|
| 2.9 klik poza menu, Backspace i Enter | `5f053108` | 11 plików, +211 −35 | nie | 104,5 min | 9,34 USD |
| 2.1 strona WWW z `preferences.json` | `70b8f983` | 76 plików, +2188 −135 | nie | 202,1 min | 25,23 USD |
| 2.2 dodanie strony pilotem | `a301faa0` | 79 plików, +2817 −314 | tak: 24 uwagi, 18 poprawek | 183,9 min | 37,55 USD |
| 2.3 klawiatura, tło i restart strony | `25406505` | 41 plików, +1543 −211 | tak: 31 uwag, 10 poprawek | 228,0 min | 26,32 USD |
| 2.4 zakładka i usunięcie z profilem | `6e694e58` | 37 plików, +2215 −109 | nie | 100,1 min | 16,91 USD |
| 2.5 kafelek mówi prawdę | `fca135d1` | 56 plików, +2020 −84 | tak: 28 uwag, 10 poprawek | 148,2 min | 30,00 USD |
| 2.6 program Windows z listy | `f5254a8d` | 91 plików, +3842 −392 | tak: 31 uwag, 19 poprawek | 201,6 min | 38,03 USD |
| 2.10 ostrzeżenie o administratorze | `efbbc47f` | 44 pliki, +1630 −187 | tak: 30 uwag, 16 poprawek | 165,6 min | 25,49 USD |
| 2.11 cudzy proces (naprawa DW-604) | `e02c4d9f` | 17 plików, +828 −86 | tak: 26 uwag, 11 poprawek | 131,5 min | 18,71 USD |
| 2.8 nowe okna strony | `1898cf8b` | 38 plików, +2983 −81 | tak: 30 uwag, 19 poprawek | 375,6 min | 34,98 USD |
| 2.7 programy ze Sklepu | `9370bf5d` | 43 pliki, +1785 −97 | tak: 37 uwag, 13 poprawek | 451,6 min | 28,74 USD |

Razem: 291,30 USD (plan 68,77; dev 133,52; review 74,85; Ticket Leady 14,16). Pierwszy ticket ruszył 2026-12-25 o 05:04, a ostatni merge jest z 2026-12-27 16:50. Liczby są z ostatniego wiersza każdego ticketu w `build-metrics.jsonl`.

Bramka ostatniego merge (`briefs\2.7-merge-gate-2.log`, drzewo `a81ad67c`): `GATE PASS`, `DOTNET passed=7987 failed=0 skipped=0 desktopExcluded=110`, vitest 2760, vitest-edge 174, node 394, selftest 5588, check 2064 (`skipped=20`), `MAP covered=33 live-only=263 gap=0`. Baza na `0cdbc89a` miała 6874 testy .NET, 2618 vitest i 144 vitest-edge. Self-test bramki: 55 przypadków PASS w 5.1 i w pwsh 7.

Źródła: plik epiki, lista ticketów i `sonda-kafelkow-um760.md`; 11 planów (wyniki, weryfikacja, przeglądy); handoffy ticketów i stan Epic Leada w `briefs`; `build-metrics.jsonl`; logi 21 bramek z krokami; `deferred-work.md`; historia git; dziennik zdarzeń Windows; kod na `master` w miejscach nazwanych niżej; skille `fp-*`, `_bmad/custom/`, `AGENTS.md`; poprzednie retro.

## Findings

### Produkt

| # | Ustalenie | Źródło | Dyspozycja |
|---|---|---|---|
| F1 | **Usunięcie albo ukrycie kafelka udaje się na ekranie, choć program dalej działa.** Dotyczy to programu, którego Windows nie pozwala zakończyć (prawa administratora), i zakończenia, które przekroczy limit czasu. Host połyka odmowę. Potem zawsze wysyła `ProcessExited` i `CommandCompleted`. Orchestrator widzi `NotRunning` i zapisuje usunięcie, więc komunikat `appCloseFailed` nie ma szansy się pojawić. Łamie to E02-REQ-13: „IF zamknięcie się nie uda, THEN kafelek shall zostać”. Wniosek jest z kodu, nikt nie sprawdził tego na prawdziwym programie. | DW-608; `ProcessAppHost.cs` (`StopCoreAsync`), `SystemHostProcess.cs` (`IgnoreRefusal`), `ProcessTreeStop.cs` (`KillTreeAndWaitAsync`), `Orchestrator.Settings.cs` (`SettleCloses`) | fix now (A1) |
| F2 | **Pole tekstowe w shadow DOM strony nie otwiera klawiatury.** Przejście do takiego pola zamyka też klawiaturę, którą użytkownik już otworzył. Skrypt widzi element, który zawiera pole, a nie samo pole. E02-REQ-07 mówi o każdym polu głównej ramki, a shadow DOM należy do głównej ramki. Przycisk „Klawiatura” działa jako obejście. | DW-600; `web/page/runtime/text-focus.ts` (`focusin`, `focusout`); w `web/page` nie ma `composedPath` ani testu z shadow DOM | fix now (A2) |
| F3 | **Nikt nie uruchomił aplikacji w tej epice.** Dowody to testy, headless Edge na fixtures i atrapy. Nie sprawdzono: okna `--kiosk`, prawdziwej klawiatury ekranowej nad stroną, aktywacji i ramki programu ze Sklepu w aplikacji, programu z prawami administratora, przejęcia okna po restarcie, skasowania prawdziwego profilu. Sonda na UM760 zmierzyła osobno zachowanie Edge i Kalkulatora. | sekcje „Live” 11 planów (`live checks off`); `sonda-kafelkow-um760.md`; Notes epiki | accept: tak każe `AGENTS.md`. Sprawdza żywy bieg i U1–U12 |
| F4 | **Program, który sam uruchamia swoją kopię z prawami administratora, nie daje ostrzeżenia na stronie kafelka.** ARCH zapisuje to jako granicę wykrywania. Zdanie nad listą programów widać zawsze. | DW-609; ARCH:1822 | defer: wpis jest w backlogu |
| F5 | **Skróty z własnym folderem startu albo nietypowymi argumentami tracą część danych.** | DW-606 | defer: wpis jest w backlogu |
| F6 | **Cztery wady są tylko podejrzeniem.** Plik tylko do odczytu może zatrzymać kasowanie profilu (DW-602, E02-REQ-14). Kafelek programu ze Sklepu może mówić nieprawdę po zamknięciu znakiem X (DW-631, E02-REQ-18). Aktywacja może oddać pracę innemu procesowi (DW-632). Host może wziąć okno innej kopii (DW-633). | wpisy DW, `medium (unverified)` | defer: rozstrzyga odbiór (U4, U8). Potwierdzona wada jest remediacją |
| F7 | **Para strona–okno może być błędna i nikt jej nie poprawia.** Dotyczy stron z kilkoma oknami, także po Home i restarcie MediaStation. Reguła wyboru okna głównego należy do architektury. | DW-620; stan Epic Leada (pytania do Winstona) | defer (W1, U9) |
| F8 | **Nie ma reguły, czy MediaStation przejmuje program ze Sklepu po swoim restarcie.** Dziś go nie przejmuje, bo nic nie mówi, który proces należy do kafelka. | `NativeAppHost.cs` (`ProbeCore`); handoff 2.7 | defer (W1) |
| F9 | **Lista programów nie ma limitu czasu odczytu.** | DW-605, `medium (unverified)` | defer: wpis jest w backlogu |
| F10 | **Klawiatura MediaStation nad Plexem nie jest sprawdzona.** W UI Moonlighta działa od 2026-11-25. | DW-248; `Done when` 6 | accept: sprawdza to tylko użytkownik (U7) |

Drobne, otwarte w backlogu: DW-603, DW-621, DW-622, DW-623. Zamknięte w epice: DW-386 i DW-390 (2.5), DW-601 (2.8), DW-604 (2.11). DW-607 zamknął ticket 3.5.

### Budowa

| # | Ustalenie | Źródło | Dyspozycja |
|---|---|---|---|
| F11 | **Bramka urosła o 475 s, ale tylko ok. 183 s z tego to kod.** Reszta, ok. 292 s, to wolniejsza maszyna w chwili pomiaru. Podział jest niżej. | logi kroków `briefs\*-gate-*` | accept: bez akcji na bramce; P4 poprawia liczby |
| F12 | **Przegląd niezależny znów znalazł prawdziwe błędy po przeglądzie etapu dev.** Miało go 8 z 11 ticketów. Przykłady: klawiatura nie otwierała się dla następnego pola (2.3); cudzysłów w `exe` dawał trwałe „Niedostępne” (2.5); okno w tle brało pierwszy plan (2.8); pusta lista procesów omijała ochronę (2.7). Przegląd 2.6 podniósł też wagę DW-604 i dał ticket 2.11. | plany 2.2, 2.3, 2.5–2.8, 2.10, 2.11, „Independent review” | accept: węższy wyjątek z P3 poprzedniego retro działa |
| F13 | **2.1, 2.4 i 2.9 nie miały przeglądu niezależnego.** Ważne są dwa pierwsze: razem 4403 dodane linie, czyli nowy typ `website` i kasowanie profilu. Późniejsze tickety zmieniały część tego kodu, a ich przeglądy czytały tylko swoje zmiany. | plany 2.1 i 2.4 | defer (D1) |
| F14 | **Dwie wady wymagań trafiły do backlogu bez sprawdzenia z wymaganiem.** DW-600 i DW-608 nie nazywają E02-REQ-07 ani E02-REQ-13. Decyzja Sofii `(auto)` z 2026-12-26 zostawiła DW-608 w backlogu przy przeglądzie innej epiki. | `deferred-work.md`; `epic-hosty-moonlight.md:117` | fix now (P1) |
| F15 | **Reguły Ticket Leada mówią dwie różne rzeczy o bramce po scaleniu `master`.** „Finishing” każe uruchomić bramkę na `HEAD`. `merge-master.md` zabrania tego i odsyła z powrotem do „Finishing” od kroku 1. | `fp-ticket-lead/SKILL.md:89`; `references/merge-master.md:18`, `:21` | fix now (P2) |
| F16 | **Przegląd dopisuje wpisy DW, ale nie do listy `deferred` planu.** Ticket Leady poprawiały to osobnymi commitami w 2.3, 2.5, 2.8 i 2.10 oraz w innych epikach. | `397c7618`, `8d515f30`, `1c2cf5ef`; `review.md` | fix now (P3) |
| F17 | **Liczby o czasie są nieaktualne.** `review.md` daje bramce limit 45 min, a `merge_checks` i `AGENTS.md` 60 min. `AGENTS.md` mówi o ok. 2100 s. `merge_checks` mówi, że self-test bramki trwa ok. 1,5 min, a trwał od 4,5 do 6 min w 5.1 i od 5 do 8 min w pwsh 7. | `review.md:20`; `AGENTS.md:53`; `fp-lead-core.toml:55-56`; logi self-testów | fix now (P4) |
| F18 | **Warunek DW-549 minął.** Wpis miał być naprawiony przed `live_run = true`. Użytkownik włączył przełącznik 2026-12-27, a wpis jest otwarty. Jeden przypadek pulpitu może więc zatrzymać cały pierwszy żywy bieg przed L7. | DW-549; `fp-lead-core.toml:36`; commit `d999f6cc` | fix now (P5) |
| F19 | **`tickets.py find` podaje `-result.md`, dopóki plan nie istnieje.** Gdy plan już jest, podaje dobrą ścieżkę. `bmad-build-auto.toml:44` poprawia to w etapie planu. Zła ścieżka trafiła tylko do briefu planu 2.1. | sprawdzone na 3.6–3.9; briefy 2.x | fix now, niski priorytet (P6) |
| F20 | **Etap planu 2.9 uruchomił testy web bez mutexu, obok bramki bazowej.** Bramka przeszła. Reguła jest już w `fp-ticket-lead`. | handoff 2.9, Open 2 | accept: jeden raz |

### Skąd wzięło się +475 s bramki

Suma kroków: 2195,8 s na bazie i 2671,1 s przy merge 2.7. Bramka etapu review 2.7 (12:43, spokojna maszyna) miała 2378,6 s i prawie ten sam kod. Dzieli ona przyrost na dwie części.

| Część | Przyrost | Skąd |
|---|---|---|
| Kod | ok. +183 s | `npm-test-edge` +159 s. Testy tej epiki dają z tego ok. +157 s: `shell-programs` 59 s, `shell-settings` +47 s, `website` 45 s, `shell-tile-states` 6 s. `check-checks-module` dodaje ok. +32 s i rośnie od scaleń backlog-62 i backlog-63, nie od tej epiki. Reszta kroków się znosi. |
| Maszyna | ok. +292 s | Trzy bramki po 13:45 biegły na trzech różnych gałęziach (5.1, 3.4, 2.7) i trwały 2612, 2703 i 2671 s. Wolniejsze były w nich także kroki, których kod się nie zmienił, np. self-test `live-run`: 210 s zamiast 193 s. |

Przyczyna wolniejszej maszyny **nie jest udowodniona**. Self-testy bramki z przeglądu 3.4 biegły 16:18–16:29 obok bramki merge 2.7, co pozwala reguła z `fb44277f`. Bramki 5.1 i 3.4 nie miały jednak takiego sąsiada w logach. Użytkownik pracował wtedy przy komputerze.

**Wniosek: bramka nie wymaga zmiany.** Nowe testy L3 dowodzą wymagań tej epiki, a czas mieści się w limicie 60 min. Następna epika robi własną bramkę bazową na spokojnej maszynie i porównuje się z nią, nie z 2671 s.

## Behavior verification

Działanie na żywo **nie było sprawdzone**. Zapis żywego biegu: `runId none, pending` (sha `86813c5d`, Notes epiki). Powód: przełącznik `live_run` jest włączony, ale Initiative Lead zakazał biegu do odwołania. Najmocniejszy dowód to bramka merge 2.7 i headless Edge.

| `Done when` | Co sprawdzono | Czego nie sprawdzono |
|---|---|---|
| 1. Strona WWW: adres pilotem, kursor, Home i Wstecz | L3 `website.edge.test.ts` (Wstecz z drugiej strony na pierwszą, fakt pola, nowe okno); L3 `shell-settings.edge.test.ts` (ekrany nowej strony po polsku i angielsku); `A_website_tile_starts_Edge_on_a_free_port_with_only_its_small_script_and_navigates` | prawdziwy Edge w `--kiosk`, pilot, rząd adresu nad stroną. Pole w shadow DOM nie działa (F2) |
| 2. Program z listy, Home, zwykłe zamknięcie | L3 `shell-programs.edge.test.ts` („adds a program with the keys of the remote alone…”); `Exit_code_0_of_a_native_app_in_the_foreground_goes_to_the_home_screen_and_not_running` | prawdziwy program w aplikacji, program ze Sklepu, prawa administratora |
| 3. Usunięcie od razu, profil skasowany, Netflix zostaje | `RemovedProfileTests`; `A_removed_website_leaves_the_commands_of_netflix_as_they_were`; L3 „moves an own tile to another tab and removes it…” | profil prawdziwego Edge (DW-602), wylogowanie strony. Przy odmowie zamknięcia kafelek znika mimo działającego programu (F1) |
| 4. Strona nie dostaje zaufanych klawiszy ani stanu odtwarzania | L3 „sends hello and textFocus for a field and a button, from a world that the page cannot reach”; zamknięte listy metod CDP; testy w `WebsiteRegressionTests.cs` | nic: kryterium żąda testów kontraktu w headless Edge |
| 5. Dwa języki, skala 1, 1,5 i 3 | L3 robi zrzuty każdego nowego ekranu po polsku i angielsku w trzech skalach (`artifacts/l3-settings/`, `artifacts/l3-tiles/`) | telewizor 4K (U12) |
| 6. Klawiatura w Plexie | nic nowego; UI Moonlighta działa od 2026-11-25 (DW-248) | całość: U7 |

Wymagania z `Done when` bez pełnego spełnienia: E02-REQ-13 (F1) i E02-REQ-07 (F2). Dla pozostałych wymagań retro nie znalazło potwierdzonej wady. E02-REQ-14 i E02-REQ-18 mają otwarte podejrzenia (F6), a E02-REQ-20 ma granicę zapisaną w ARCH (F4).

## Previous-retro follow-through

Poprzednie retro: `epic-ustawienia-w-aplikacji` (2026-12-25).

| Pozycja | Właściciel | Wylądowała? | Dowód |
|---|---|---|---|
| A1 (zegar 12/24 h, ticket 1.9) | Epic Lead | tak | merge `8e4228c0` |
| W1 (EXPERIENCE: klik poza menu, Enter po Backspace) | Sally | tak | merge `83bb1ca0`; zachowanie zbudował ticket 2.9, `5f053108` |
| W2 (AD-26, AD-17) | Winston | tak | merge `376abbf8` |
| W3 (epic-wersja-angielska) | Sofia | tak | merge `b88ccc84` |
| D1, D2, D4 (właściciele DW-597, DW-594, DW-593) | Sofia | tak | merge `b88ccc84` |
| D3 (DW-592) | backlog | nie | `status: open`; regułę daje AD-17 |
| D5 (przegląd 1.5, 1.7, 1.8) | Epic Lead | tak | tamto retro, „Przegląd niezależny i ticket 1.9” |
| D6 (DW-598) | backlog | nie | `status: open` |
| D7 (DW-599) | backlog | nie | `status: open` |
| P1 (`merge=union` dla `.memlog.md`) | Process Lead | tak | `.gitattributes`, `7689a445` |
| P2 (polski cudzysłów w PowerShell) | Process Lead | tak | `AGENTS.md:78` |
| P3 (węższy wyjątek od przeglądu) | Process Lead | tak, działa (F12) | `6dea311a`, `bmad-build-auto.toml:25` |
| P4 (osobny log każdej bramki) | Process Lead | tak | `merge_checks`: `<ref>-merge-gate-<k>.log` |
| P5 (mutex i `dotnet build`, kolejka) | Process Lead | tak | `fp-ticket-lead/SKILL.md`; `cfcce70b` |
| P6 (kruchy test ma pierwszeństwo) | Process Lead | tak | `ticket-builds.md` |
| P7 (przejście na `bmad-agent-dev`) | Process Lead | zamknięte inaczej: `bmad-build-auto` zostaje | decyzja Initiative Leada, 2026-12-26 |
| P8 (krótszy `AGENTS.md`) | Process Lead | tak | `AGENTS.md:59` |
| U8 (sondy na UM760) | użytkownik | tak dla sondy kafelków | `sonda-kafelkow-um760.md`, 2026-12-26 |
| U1–U7, U9–U11 (odbiór) | użytkownik | tak: epika przyjęta i zamknięta | `epic-ustawienia-w-aplikacji-um760-acceptance.md`, `verdict: accepted` (`a0337014`); zamknięcie `affbc271` |

## Action items

Wszystkie pozycje są propozycjami. Retro nic nie zastosowało.

### `remediation`: nowe tickety tej epiki

| # | Pozycja | Właściciel | Źródło |
|---|---|---|---|
| A1 | **Kafelek zostaje, gdy programu nie da się zamknąć (E02-REQ-13, DW-608).** Po próbie zakończenia host sprawdza, czy proces się skończył. Gdy dalej działa albo nie wiadomo, stop kończy się błędem. Ukrycie i usunięcie dają wtedy `appCloseFailed`, a kafelek zostaje. Dowód: test z procesem, który odmawia zakończenia, i test z przekroczonym czasem, oba od czerwonego do zielonego. Ta sama droga stopu służy `MoonlightHost`, a epic-hosty-moonlight świadomie jej nie zmienił. Sofia zapisuje więc w tickecie, czy zmiana obejmuje oba hosty. | Epic Lead, przez Sofię | F1 |
| A2 | **Pole tekstowe w shadow DOM otwiera klawiaturę i jej nie zamyka (E02-REQ-07, DW-600).** Skrypt rozpoznaje prawdziwe pole, a nie jego kontener. Zakres to otwarte shadow DOM. Zamknięte shadow DOM i `iframe` zostają przy przycisku „Klawiatura” (ARCH:2614, EXPERIENCE:347). Dowód: przypadek L3 w `website.edge.test.ts` dla wejścia z pustej strony i dla przejścia ze zwykłego pola. `text-focus.ts` służy też Netflixowi, więc jego testy muszą zostać zielone. | Epic Lead, przez Sofię | F2 |

Innych pozycji nie ma. Po obu merge Epic Lead uruchamia retro ponownie dla werdyktu.

### `document`: zmiany ponad epiką

| # | Zmiana | Właściciel | Skill | Źródło |
|---|---|---|---|---|
| W1 | AD-31, dwa pytania bez odpowiedzi. (a) Czy i jak MediaStation przejmuje program ze Sklepu po swoim restarcie? (b) Który cel CDP jest oknem głównym i jak minimalizować oraz zamykać kilka okien strony (DW-620)? Retro ich nie rozstrzyga. Nie blokują A1 ani A2. | Winston, przez Initiative Leada | `bmad-agent-architect` | F7, F8 |

### `deferred`

| # | Pozycja | Właściciel | Źródło |
|---|---|---|---|
| D1 | Jeden przegląd niezależny (`bmad-review`) scalonego kodu 2.1 i 2.4, najlepiej razem z A1 i A2. Nie blokuje werdyktu. | Epic Lead | F13 |
| D2 | DW-602, DW-620, DW-631, DW-632 i DW-633 zostają w backlogu do odbioru. Odbiór zamyka każdy wpis albo robi z niego remediację. | Epic Lead po odbiorze | F6, F7 |
| D3 | DW-603, DW-605, DW-606, DW-609, DW-621, DW-622 i DW-623 zostają w backlogu. | backlog | F4, F5, F9 |

Nowych wpisów `DW-NEW-retro-wk-<k>` nie ma: każda odroczona wada ma już swój wpis.

### `process`: do Process Leada

Każda pozycja jest też w „Environment improvements”, z tekstem zmiany.

| # | Zmiana | Właściciel | Źródło |
|---|---|---|---|
| P1 | Wpis DW nazywa wymaganie, które łamie | Process Lead | F14 |
| P2 | Wyjątek w „Finishing” po scaleniu `master` | Process Lead | F15 |
| P3 | Przegląd dopisuje DW do listy `deferred` planu | Process Lead | F16 |
| P4 | Jedna aktualna liczba czasu bramki i self-testów | Process Lead | F11, F17 |
| P5 | DW-549 przed pierwszym pełnym żywym biegiem | Process Lead | F18 |
| P6 | Brief planu podaje ścieżkę `-plan.md` | Process Lead | F19 |

## Environment improvements

Ranking według wartości. Status każdej pozycji: **proposed**.

1. **P1, wada wymagania nie znika w backlogu.** W `review.md` i w nadpisaniu `bmad-build-auto.toml` dopisać: `A deferred defect that breaks a requirement of the epic names it in its entry (breaks: <REQ id>). The Epic Lead reads these entries before the retro and makes each one a ticket of the epic, or asks for the user's decision.` Dziś takie wady znalazło dopiero retro, po ostatnim merge. Remediacja kosztuje wtedy dodatkową rundę.
2. **P5, żywy bieg bez znanej pułapki.** Naprawić DW-549 albo wyjąć przypadek `input-hook-setcursorpos-injected` z obserwowanego wywołania L5, zanim Initiative Lead zdejmie zakaz. Zmiana może dotknąć AD-21, więc potrzebuje Winstona. Poprawić też właściciela wpisu, bo jego warunek już minął.
3. **P2, jedna reguła bramki.** W `fp-ticket-lead/SKILL.md:89` dopisać: `Exception: after a merge of master that the Epic Lead asked for (references/merge-master.md), do not run the gate; the Epic Lead runs it on the merged tree.`
4. **P3, kompletny plan po przeglądzie.** W `review.md`, sekcja „The brief”, dopisać: `Add the title of each new DW entry to the deferred list in the plan's frontmatter, in the same commit.` To usuwa osobne commity Ticket Leada.
5. **P4, liczby w jednym miejscu.** (a) `AGENTS.md:53`: ok. 2350 s kroków na spokojnym ALDER i do ok. 2700 s na obciążonym (2026-12-27). (b) `review.md:20`: zamiast 45 min odsyłacz do limitu 60 min z `merge_checks`. (c) `fp-lead-core.toml:56`: self-test bramki trwa ok. 4,5 min w 5.1 i ok. 5,5 min w pwsh 7 na spokojnym ALDER, a nie 1,5 min. Na obciążonym trwał do 6 i 8 min. (d) Ta sama linia pozwala na self-testy obok cudzej bramki. Wpływ na jej czas nie jest zmierzony, więc retro nie proponuje zmiany tej reguły.
6. **P6, mały odsyłacz.** W `fp-ticket-lead/SKILL.md`, „Launching a stage”, krok 1, dopisać: `Before the plan exists, tickets.py find names <stem>-result.md; write <stem>-plan.md in the brief.`

Pozostałe soczewki: w `AGENTS.md` nie ma nowego zbędnego tekstu, a repo dalej nie ma `REVIEW.md`, `CONTRIBUTING.md`, `TESTING.md` ani `GLOSSARY.md`. Ta epika nie dała powodu, żeby je tworzyć.

## Acceptance list

Punkty, które sprawdza tylko użytkownik na UM760, po A1 i A2. Najpierw kandydat do instalacji według `docs/release.md`. Log: `%LOCALAPPDATA%\MediaStation\logs\mediastation-*.jsonl`.

| # | Co zrobić | Dobry wynik |
|---|---|---|
| U1 | Pilotem dodaj stronę WWW: wpisz adres klawiaturą ekranową. Otwórz kafelek. Potem zmień adres i otwórz go jeszcze raz. | Strona zajmuje cały ekran i ma kursor. Po zmianie otwiera się nowy adres. Adres znanej usługi (np. Netflix) daje pytanie o wbudowany kafelek. Log nie zawiera adresu ani tytułu strony. |
| U2 | Na stronie przejdź na drugą podstronę i naciśnij Wstecz. Włącz dźwięk, naciśnij Home i wróć do kafelka. | Wstecz cofa stronę. Home pokazuje ekran główny, dźwięk milknie, a strona wraca w tym samym miejscu. |
| U3 | Kliknij pole wyszukiwania kilku stron, w tym jednej z polem w shadow DOM (np. reddit.com). Wpisz tekst. | Klawiatura otwiera się sama i zostaje otwarta. Przycisk „Klawiatura” działa zawsze, także w osadzonej części strony. |
| U4 | Zaloguj się na dodanej stronie. Usuń kafelek i dodaj tę samą stronę ponownie. Otwórz Netflix. | Kafelek znika od razu. Strona nie pamięta logowania, a Netflix dalej jest zalogowany. Log nie ma `profileRemoveFailed` (DW-602). |
| U5 | Dodaj program Windows z listy, uruchom go, naciśnij Home i wróć. Zamknij go jego własnym przyciskiem. Potem zmień nazwę jego pliku `exe` i odczekaj 30 s. | Lista ma ikony. Program wraca na ekran. Po zamknięciu kafelek nie pokazuje awarii, a log ma `processExited` z `exitCode` 0. Bez pliku kafelek mówi, czego brakuje. Po przywróceniu nazwy komunikat znika. |
| U6 | Dodaj program, który prosi o prawa administratora już po starcie. Uruchom go i spróbuj usunąć kafelek. Uruchom MediaStation ponownie. | Zdanie o administratorze stoi nad listą, a po uruchomieniu także na stronie kafelka, również po restarcie. Home może wtedy nie działać: to znane ograniczenie. **Po A1** kafelek zostaje i widać komunikat, że programu nie udało się zamknąć. |
| U7 | W polu Plexa otwórz klawiaturę MediaStation. Wpisz „ąćęłńóśźż” i użyj „Usuń”. | Pole Plexa pokazuje te znaki, a „Usuń” je kasuje. Patrz na pole, nie na log (`Done when` 6, DW-248). |
| U8 | Dodaj Kalkulator ze Sklepu: otwórz, Home, wróć, zamknij z menu kafelka. Otwórz go znowu i zamknij znakiem X. Powtórz z programem ze Sklepu, który już działa, i z takim, który pozwala na kilka okien. | Kafelek zawsze zgadza się z tym, co widać: działa albo nie działa. Otwarcie nie kończy się błędem i pokazuje właściwe okno (DW-631, DW-632, DW-633). |
| U9 | Na stronie otwórz okno logowania (np. „Zaloguj przez Google”). Naciśnij Wstecz. Otwórz je znowu, naciśnij Home, uruchom MediaStation ponownie, wróć i naciśnij Wstecz. | Nowe okno jest na pełnym ekranie, a Wstecz je zamyka i wraca do strony. Home chowa oba okna. Po restarcie Wstecz działa na oknie, które widać (DW-620). |
| U10 | Dodaj dwa kafelki tego samego programu z różnymi argumentami i zamknij jeden. Dodaj kafelek `explorer.exe`, otwórz go i zamknij. | Drugi program dalej działa. Pulpit i pasek zadań Windows zostają. Netflix i Moonlight działają jak przedtem. |
| U11 | Zmień zakładkę własnego kafelka. Kliknij myszą obok otwartego menu. Na fizycznej klawiaturze skasuj tekst pola i naciśnij Enter. | Kafelek od razu jest w nowej zakładce. Klik zamyka menu i nic nie uruchamia. Enter nie wpisuje litery z panelu. |
| U12 | Obejrzyj nowe ekrany na telewizorze 4K z kanapy, po polsku i po angielsku. | Tekst i ikony są ostre, a napisy nie są ucięte. |

Decyzje `(auto)`, które użytkownik może cofnąć przy odbiorze:

- Kafelek `web`, którego przeglądarką jest nieobecny Edge, pokazuje „Niedostępne” (AD-31).
- Program, który bez praw administratora nie rusza, kończy się zwykłym stanem błędu, bez osobnego tekstu.
- Dwa kafelki z tym samym programem i tymi samymi argumentami dzielą jeden proces (2.11).
- Pytanie o wbudowany kafelek pojawia się też dla adresu `http` znanej usługi (2.2).
- MediaStation nie przejmuje programu ze Sklepu po swoim restarcie (2.7; W1).

## Optional code follow-ups

- `bmad-agent-dev`: build zgłasza `NU1903` (podatność `high`) dla `YamlDotNet` 18.1.0 w `MediaStation.Core.Tests`. Paczka jest tylko w projekcie testów. Zgłasza to już druga epika.
- `bmad-agent-dev`: po wybudzeniu komputera odnowienie sesji idzie tylko do typu `web`, więc gałąź `website` w `BrowserHost.Renew` jest nieosiągalna (2.1).
- `bmad-agent-dev`: `Aa` nie włącza się po opróżnieniu pola, a komentarze przy `textTyped` i `FocusOskDone` mówią tylko o wpisanym znaku (2.9).
- `bmad-agent-dev`: `Get-ProbeNumber` w `tools/probe-tiles.ps1:370` gubi `windowId` dłuższe niż 9 cyfr.

## Verdict

**rejected** (werdykt maszyny, kryteria zadeklarowane: `Done when` 1–6 i wymagania E02-REQ).

- `pending_tickets` jest puste: 11 z 11 `done`. Bramka jest zielona na drzewie ze wszystkimi ticketami. To nie jest powód odrzucenia.
- **E02-REQ-13 nie jest spełnione** dla programu, którego nie da się zakończyć (F1).
- **E02-REQ-07 nie jest spełnione** dla pola w shadow DOM (F2).
- Skill każe zostawić `rejected`, gdy kryterium nie jest spełnione i nie ma decyzji człowieka. Decyzje o DW-600 i DW-608 są `(auto)`.
- `Done when` 4 i 5 mają pełny dowód w testach. 1, 2 i 3 mają go poza F1, F2 i prawdziwym sprzętem. 6 sprawdza tylko użytkownik.
- Po merge A1 i A2 retro spodziewa się `accepted-with-open-items`: zostaną żywy bieg, U1–U12 i wpisy DW z D2 i D3.
- Epikę zamyka dopiero „accepted” od użytkownika.

## Assumptions

- Zakres to folder epiki z briefu. Diffy merge'y mierzone są wobec pierwszego rodzica.
- Retro czyta „pole tekstowe głównej ramki” (E02-REQ-07) dosłownie, więc włącza otwarte shadow DOM. ARCH i EXPERIENCE wyłączają tylko `iframe`. Gdy użytkownik przyjmie przycisk „Klawiatura” jako wystarczający, A2 wraca do backlogu.
- F1 wynika z czytania kodu. Retro nie uruchomiło programu z prawami administratora ani testu.
- Brak żywego biegu nie jest powodem `rejected`. Tak samo liczyły poprzednie retra.
- DW-609 nie łamie kryterium, bo ARCH:1822 zapisuje tę granicę. To zapis `(auto)`, więc użytkownik może go cofnąć.
- Podział +475 s opiera się na jednej spokojnej bramce prawie tego samego kodu (`2.7-review-gate`). Dokładność to kilkadziesiąt sekund.
- Retro nie robiło przeglądu kodu. Ustalenia o kodzie pochodzą z planów, wpisów DW i miejsc, które retro samo przeczytało.
