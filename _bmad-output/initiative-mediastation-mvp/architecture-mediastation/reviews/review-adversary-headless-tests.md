---
title: 'Adversarial review: aktualizacja initiative-headless-tests (AD-18, AD-19, AD-20, AD-21)'
target: ../architecture-mediastation.md
scope: 'AD-18, AD-19, AD-20, AD-21; punkt „Zakazane” w AD-1; punkty AD-13 z „initiative-headless-tests”; wiersze Consistency Conventions „Warstwa testu” i „Pozycja mapy pokrycia”; dopiski Structural Seed i Deferred. Kontekst: initiative-headless-tests.md (R1–R12, C1–C6).'
context: [tools/MediaStation.Checks.psm1, tools/netflix-probe-common.mjs, tools/netflix-dump-screens.mjs, tools/pause-measure.ps1, tools/run-all-check-selftests.ps1, tools/check-netflix-dpad.ps1, tools/check-smoke.ps1, tools/check-netflix-pause.ps1, tools/check-osk-netflix.ps1, web/scripts/sanitize-fixture.mjs, web/scripts/contracts.mjs, web/package.json, web/page/drivers/netflix/manifest.json, web/page/drivers/netflix/fixtures/, src/MediaStation.Core/Config/DriverManifest.cs, src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs, tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj, _bmad/custom/fp-lead-core.toml, .agents/skills/fp-ticket-lead/SKILL.md, .agents/skills/fp-program-lead/SKILL.md, .agents/skills/fp-lead-core/references/ticket-builds.md, AGENTS.md]
date: '2026-12-02'
lens: 'Przeciwnik: dwie jednostki o poziom niżej, każda zgodna z każdym AD co do litery, a mimo to niezgodne ze sobą (kształt wspólnych danych, dwóch właścicieli jednej encji, sprzeczne ścieżki zmiany stanu)'
---

# Adversarial review: aktualizacja initiative-headless-tests

Maszyna: ran on ALDER (`ALDER`, płyta `B760 Pro RS/D4`). Recenzja tylko czyta. Nie uruchamiała MediaStation, Edge, przeglądarki ani `tools/check-*`.

Jednostki o poziom niżej to epiki, których inicjatywa jeszcze nie pocięła. Recenzja przyjmuje pięć prawdopodobnych:

- **E1** mapa pokrycia;
- **E2** CI, cecha `Desktop` i skrypt bramki;
- **E3** kontrakt strony L3 w headless Edge i wspólny klient CDP w Node;
- **E4** sonda dryfu, pomiar ekranów, runner żywego biegu i bramka bezczynności;
- **E5** zmiana flow w skillach `fp` (żywy bieg raz na epikę, tickety naprawcze, sygnał stopu C5).

Do tego sesje agentów, które czytają spine: Epic Lead, Ticket Lead, Backlog Lead, Program Lead.

## Werdykt

**Nie ciąć na epiki bez poprawek K1 i K2; H1–H4 dopisać przed budową E3 i E4.** 2 critical, 4 high, 7 medium, 5 low.

Spine dobrze rozdziela zasoby (L0–L8), zamyka konto przed CI i daje jedno wejście bramki. Dziury leżą na styku runnera z tym, co już istnieje w `tools/`. Mapa pokrycia mówi o krokach, a checki w większości kroków nie mają, nie umieją biec po jednym kroku i dają ten sam kod 2 dla „nie dotyczy” i „nie mógł biec” (K1). Przełącznik `live_checks` dostaje nowe znaczenie, ale stare skille dalej go czytają po staremu, a kolejność epik daje zakleszczenie (K2). Sonda ma porównać selektory z pliku, który selektorów nie ma i którego zbiór pól zamyka produkt (H1). Świeży zrzut sondy nie ma wspólnej listy nazw plików z L3, więc sonda może przejść na zielono bez żadnego przypadku (H2). Tryb „konto, tylko odczyt” nie ma reguły wyboru ani domyślnej wartości i nie łapie nawigacji przez `Runtime.evaluate` (H3). Pozycja `covered` wypada z żywego biegu, więc sygnał stopu C5 nie widzi jej powrotu (H4).

## Podsumowanie

| # | Tier | Para jednostek | Dziura | Poprawka (skrót) |
| --- | --- | --- | --- | --- |
| K1 | critical | E1 (mapa, `id` `<check>#<krok>`) × E4 (runner) × istniejące checki | Z 35 plików `tools/check-*.ps1` tylko 3 żywe checki mają kroki; żaden nie biegnie po jednym kroku; kod 2 znaczy i `not-applicable`, i `could-not-run` (`limit`); `$ExcludedSteps` to drugi rejestr stanu kroku | Protokół wyniku: deklaracja kroków w checku, linie `STEP <id> <wynik> <powód>`, bijekcja mapa ↔ kroki, jeden właściciel wykluczeń (mapa) |
| K2 | critical | E4 (runner odmawia przy `live_checks = false`) × E5 i skille spoza `Binds` (`fp-ticket-lead`, `fp-program-lead`, `ticket-builds.md`, `merge_checks`) | `live_checks = true` włącza runner i jednocześnie żywe checki i testy `Desktop` w każdym tickecie; sonda i pomiar (E4) nie przejdą weryfikacji przed E5 | Osobny klucz runnera (seed `live_run`), stare znaczenie usunięte w tym samym commicie, kolejność: E5 przed weryfikacją żywą E4 |
| H1 | high | E4 (różnica selektorów „z `manifest.json`”) × produkt (AD-6, `DriverManifest.Parse`) | `manifest.json` nie ma selektorów, a parser odrzuca nieznane pole; dopisanie pola wyłącza driver na UM760, a bez niego różnica jest pusta | Wskazać inne źródło selektorów albo zastąpić różnicę zbiorem `data-uia` per ekran |
| H2 | high | E3 (L3 czyta `<ekran>.html`) × E4 (zrzut `NN-krok.html`) | Brak wspólnej listy nazw; brak pliku = „nie dotyczy”, więc sonda przechodzi bez żadnego przypadku | Zamknięta lista plików fixture'ów per driver; zero przypadków albo brak pliku sondy = `error` |
| H3 | high | E3 (harness wysyła `Input.dispatchKeyEvent`) × E4 i istniejące sondy (dziś strażnik odrzuca każde `Input.*`) | Tryb bez reguły wyboru i bez wartości domyślnej; „tylko odczyt” to lista zakazów na metodach, a nawigację robi `el.click()` w `Runtime.evaluate` | Tryb obowiązkowy w konstruktorze, „konto” wymuszone przez kopię profilu, lista dozwolonych ścieżek pilnowana na `Page.frameNavigated` |
| H4 | high | E5 (build naprawczy daje `covered`) × E4 (żywy bieg tylko `live-only`) | Pozycja `covered` nie biegnie, choć jej check biegnie w całości; FAIL na niej nie ma reguły; C5 „ta sama pozycja wraca” jest niewidoczne; `gap` nie biegnie nigdzie | Runner ocenia każdy wykonany krok; FAIL `covered` to FAIL biegu; `gap` biegnie jak `live-only`; C5 liczy `id` bez względu na status |
| M1 | medium | E1 (pole `tests`, test mapy „L1 albo L4”) × E2, E3 (nazwy testów pięciu runnerów) | Brak formatu nazwy testu i klasy `desktop:<klasa>`; test L1 nie zobaczy nazw Vitest, test L4 nie zobaczy nazw xUnit | Typowane odwołania `<runner>:<id>`, inwentarz z bramki, test mapy jako ostatni krok bramki |
| M2 | medium | E4 (`run.jsonl`, `report.json`) × E5 (Epic Lead, C5) | Kształt raportu nieokreślony; biegi epiki i sondy w jednym katalogu bez `scope` i `commit`; historia C5 bez właściciela; raport `drift` bez czytelnika | Schemat raportu, podsumowanie w `Notes` epiki, czytelnik raportu sondy |
| M3 | medium | E4 (`Get-IdleVerdict`, sygnał `lock`) × E4 (runner trzyma lock między pozycjami) × Node `lockHolder` | `own` i `dead` nie mają znaczenia w sygnale; miejsce sprawdzenia `MS_FOREGROUND_LOCK_OWNER` nieokreślone; reguła Node już dziś różni się od PowerShell | Sygnał `lock` = `free` albo `dead` przed pierwszą pozycją, pominięty między pozycjami; zmienna czytana w `Get-ForegroundLockState` i `lockHolder`; jedna tabela przypadków dla obu |
| M4 | medium | E4 (zadanie sondy, runner epiki) × główny checkout (agenci, `npm ci`) | Nie wiadomo, który commit i które drzewo testuje bieg; kontrakty i bundle nie są w repo | Runner buduje w czystym, odłączonym worktree i zapisuje `commit` |
| M5 | medium | E4 (lista zajętości z `MediaStation.exe`) × AD-13, AD-18 (UM760 to maszyna agenta) | Na UM760 produkt działa zawsze, więc każdy bieg to `busy`; usługa Sunshine albo Apollo na ALDER działa stale; miejsce configu per maszyna nieokreślone | Config w repo z sekcjami per `COMPUTERNAME`; sygnał procesu = aktywna sesja; spine mówi, gdzie żywy bieg epiki może biec |
| M6 | medium | Backlog Lead (bez runnera) × E5 (Epic Lead następnej epiki) | Ticket z backlogu nie ma żywego biegu; jego regresję łapie następna epika i dostaje ticket naprawczy i licznik C5 nie swojej pracy | Backlog Lead woła runner przed swoim `fp-acceptance` albo regresje spoza epiki idą do backlogu |
| M7 | medium | E5 (miejsce biegu w `fp-epic-lead`) × retro i odbiór (`fp-initiative-lead` krok 4) × AGENTS.md („do not park”) | Miejsce biegu względem retro nieustalone; `could-not-run` (busy, `limit`) blokuje epikę bez polityki ponowienia | Bieg po ostatnim scaleniu, przed retro; ponowienie w następnym oknie bezczynności, potem `needs-user` |
| L1 | low | E2/E3 (L3 i L4 w bramce, także w nocy) × E4 (sonda, żywy bieg) | „Port spoza `apps.json`” to jedyna reguła; zrzut ma stały 9433 | `--remote-debugging-port=0` i `DevToolsActivePort` |
| L2 | low | E3 (testy klienta w `tools/cdp/`) × E2 (`node --test` dla `tools/*.test.mjs`) | `run-all-check-selftests.ps1` bierze pliki bez podkatalogów | Wzorzec `tools/**/*.test.mjs` i liczba plików w raporcie |
| L3 | low | E3 (eksport wyrażenia transportu) × AD-16 (`contracts.mjs`) | Format, nazwa pliku i miejsce wstawienia komunikatu nieokreślone; `contracts.mjs` kompiluje każdy `*.schema.json` | Plik `host-literals.json` z prefiksem i sufiksem; test równoważności po ewaluacji |
| L4 | low | E2 (cecha na 10 klasach) × przyszłe tickety (nowa klasa z oknem) | Brak strażnika L0 dla cechy `Desktop` | Test źródeł: zamknięta lista API pulpitu wymaga cechy |
| L5 | low | `pause-measure.ps1` (drugi pisarz locka) × E4 (runner) | Pomiar pauzy zwalnia lock w czasie trzymania ekranu planu; ticket inicjatywy mówi „tylko runner pisze” | Pomiar pauzy jako pozycja runnera albo jawna kolizja w AD |

---

## Dziury

### K1. Mapa liczy kroki, a checki nie mają kroków, nie biegną po kroku i mieszają „nie dotyczy” z „nie mógł biec” (critical)

**Jednostki:** E1 (mapa pokrycia) i E4 (runner). Trzecia strona to istniejące `tools/check-*.ps1`, których żaden AD nie zmienia.

**Tekst:** AD-21: „`id`: stałe, `<check>#<krok>`”, „`run`: jak runner ją uruchamia: check, parametry, krok”, „Każda porażka nazywa `id` pozycji mapy”, „Pozycja, która potrzebuje sprzętu niedostępnego […] dostaje `not-applicable` […]. Pozycja zablokowana ekranem `limit` Netflixa dostaje `could-not-run`. Bieg jest zielony, gdy żadna pozycja nie ma FAIL ani `could-not-run`.”

**Para:**

- E1 robi mapę zgodnie z AD-21. Dla `check-netflix-dpad` bierze kroki 1–17 z `Enter-Step`. Dla `check-smoke` i ok. 25 innych żywych checków, które nie mają `Enter-Step`, wymyśla kroki z opisu skryptu (np. `check-smoke#error-codes`, `check-smoke#run-1`).
- E4 robi runner zgodnie z AD-21. Uruchamia check (innej drogi nie ma) i czyta kod wyjścia oraz linię `VERDICT`.

**Dlaczego się psuje:**

1. Checki nie wypisują kroków, które wymyśliła E1. Problemy `check-smoke` nie niosą żadnego `id`. Runner nie może spełnić „każda porażka nazywa `id`”. Albo przypisze porażkę do wszystkich pozycji checku, albo do żadnej.
2. Żaden check nie biegnie po jednym kroku. `-BreakStep` w `check-netflix-dpad.ps1` służy tylko do testu (linie 99–104). Pole `run` z „krokiem” nie ma czego wywołać. „W kolejności mapy” daje N pełnych przebiegów jednego checku na koncie, po jednym na pozycję.
3. Kod 2 znaczy dziś trzy rzeczy. `check-netflix-dpad.ps1:91–95`: „2 = not applicable […] (login, `limit`, no page state)”, także zajęty lock. `check-smoke.ps1:71`: „2 = not applicable, skipped or could not run”. `check-netflix-pause.ps1:98`: „the limit screen, no session, the lock still held”. `Stop-CouldNotRun` w `check-netflix-dpad.ps1:283` wypisuje „VERDICT not applicable”. Runner nie odróżni `not-applicable` (zielone) od `could-not-run` (nie zielone) bez parsowania wolnego tekstu.
4. Dwóch właścicieli stanu kroku. AGENTS.md każe wykluczać znany czerwony krok w checku (`$ExcludedSteps` z wpisem DW, `Test-StepCovered`: `13` obejmuje `13e`). Mapa ma własny `status`. Krok wykluczony w checku i `live-only` w mapie daje kod 0 i zielony bieg przy czerwonym kroku. Krok `covered` w mapie, a niewykluczony w checku, daje FAIL pozycji, której runner według mapy nie biegał.

**Dowód w repo:** z 35 plików `tools/check-*.ps1` `Enter-Step` mają tylko trzy żywe checki: `check-netflix-dpad`, `check-osk-netflix`, `check-audio-tiles` (oraz czyste testy `check-dpad-*` i `check-watch-keys-prompt`). Identyfikatory kroków są hierarchiczne (`^\d+[a-z]?\d*$`, `check-netflix-dpad.ps1:297`).

**Poprawka (AD-21, nowy punkt „Protokół wyniku pozycji”):**

- Każdy check L7 deklaruje swoje kroki w jednym literale, który czyta AST (seed: `$Steps = @(...)`). Check bez kroków ma jeden krok `all`. `id` pozycji to `<nazwa pliku bez .ps1>#<id kroku z deklaracji>`. Podkrok (`13e`) należy do pozycji kroku nadrzędnego z deklaracji.
- Check wypisuje dla każdego zadeklarowanego kroku jedną linię `STEP <id> PASS|FAIL|NOT-APPLICABLE|COULD-NOT-RUN <powód>`. Powód pochodzi z zamkniętej listy (np. `no-hardware:<rodzaj>`, `limit`, `no-session`, `no-profile`, `lock`, `busy`). Runner czyta tylko te linie. Brak linii kroku to `could-not-run` z powodem `no-step-line`. Kod wyjścia zostaje tylko dla ludzi i dla starych wywołań.
- Runner uruchamia każdy check najwyżej raz na bieg, z wszystkimi krokami, i przypisuje linie `STEP` do pozycji. Pole `run` niesie check i parametry, bez kroku.
- Test mapy (L4) sprawdza bijekcję: każdy zadeklarowany krok każdego checku L7 ma jedną pozycję i każda pozycja ma krok w deklaracji.
- Mapa jest jedynym właścicielem wykluczenia. Znany czerwony krok to pozycja `gap` z wpisem DW w `reason`, a runner raportuje ją jako `excluded`, nie FAIL. `$ExcludedSteps` znika albo powstaje z mapy. AGENTS.md („A live check with a known red step…”) poprawia E5.

### K2. `live_checks` ma dwa znaczenia, a kolejność epik daje zakleszczenie (critical)

**Jednostki:** E4 (runner, sonda, pomiar) i E5 (flow). Trzecia strona to skille i config, których AD-21 nie wiąże: `fp-ticket-lead`, `fp-program-lead`, `fp-lead-core/references/ticket-builds.md`, `merge_checks`.

**Tekst:** AD-21: „Przy `live_checks = false` runner odmawia: `could-not-run` z powodem `live-checks-off`.” `Binds` AD-21: `fp-epic-lead`, `fp-lead-core`, `live_checks`. AD-18: „Tekst obu plików poprawia epika flow.” Initiative C6: „Do czasu wdrożenia nowego flow żywe checki są wyłączone.” Tracer path: „mapa → kontrakt headless → CI → sonda → flow”.

**Para:**

- E4 buduje runner i sondę. Done when 5 i R11 wymagają nocnego biegu i pomiaru. Runner odmawia przy `false`, więc E4 nie da dowodu, dopóki ktoś nie ustawi `true`.
- Ktoś (użytkownik albo E5) ustawia `live_checks = true`, żeby runner ruszył. Wtedy dzisiejsi czytelnicy klucza robią to, co zawsze przy `true`:
  - `merge_checks[0]`: „with `live_checks` true, `dotnet test` in full”, czyli testy `Desktop` przy każdym scaleniu ticketu;
  - `fp-ticket-lead/SKILL.md:21`: linia `Live checks:` w briefie; przy `on` etapy mogą uruchamiać żywe checki i testy pulpitu;
  - `ticket-builds.md:24`: przy `true` tickety idą jeden po drugim;
  - `fp-program-lead/SKILL.md:35`: przy `true` Backlog Lead nie biegnie obok Initiative Leada.

**Dlaczego się psuje:** jeden klucz steruje runnerem (nowe znaczenie) i żywymi checkami w tickecie (stare znaczenie). R3 zabrania drugiego. Jeśli E5 przyjdzie ostatnia (tracer path), E4 nie zweryfikuje się żywo. Jeśli ktoś przełączy klucz wcześniej, Ticket Lead wraca do żywych checków. AD-18 i AD-21 nie wiążą `fp-ticket-lead`, `fp-verification`, `fp-program-lead` ani `fp-backlog-lead`, więc E5 może zgodnie z AD poprawić tylko dwa pliki.

**Poprawka (AD-21 i AD-18):**

- Runner czyta osobny klucz (seed: `live_run` w `_bmad/custom/fp-lead-core.toml`). Wartość ustawia użytkownik, jak dziś `live_checks`. Bramka nie czyta żadnego z nich (bez zmian).
- Stare znaczenie `live_checks` (żywe pozycje i testy `Desktop` w buildzie ticketu) znika w tym samym commicie, który dodaje `live_run`. Ticket Lead nie uruchamia żywych pozycji przy żadnej wartości (R3). `merge_checks` to tylko `tools/run-gates.ps1`.
- `Binds` AD-21 i AD-18 dostają `fp-ticket-lead`, `fp-verification`, `fp-program-lead`, `fp-backlog-lead`, `fp-lead-core/references/ticket-builds.md`, `merge_checks` i AGENTS.md („Acceptance and verification”).
- Kolejność: ticket E5, który robi przełączenie znaczeń, scala się przed pierwszą weryfikacją żywą E4. Do tego czasu weryfikacja E4 używa self-testu runnera (fałszywe fakty bezczynności, fałszywy check z liniami `STEP`), a pozycje żywe planu mają `not-applicable` z powodem `live run off`.

### H1. Różnica selektorów „z `manifest.json`” nie ma danych, a dodanie ich wyłącza driver (high)

**Jednostki:** E4 (ocena offline sondy) i produkt (AD-6, `DriverManifest.Parse`).

**Tekst:** AD-21: „Potem biegną `sanitize-fixture.mjs`, L3 na świeżym zrzucie […] i różnica selektorów z `manifest.json` względem fixture'u w repo.” AD-6: manifest ma `service`, dopasowanie URL-i, start URL i wersję drivera.

**Para:**

- E4 czyta AD-21 dosłownie. `web/page/drivers/netflix/manifest.json` ma tylko `service`, `matches`, `startUrl`, `driverVersion`. E4 dodaje pole `selectors`.
- Produkt (bez zmian) parsuje manifest przy każdym starcie. `DriverManifest.cs:20–53`: `KnownFields` to cztery pola, a nieznane pole daje `Rejected("nieznane pole …")`.

**Dlaczego się psuje:** z polem `selectors` produkt odrzuca manifest Netflixa, także po hotfixie (AD-13: manifest czytany z dysku). Bez pola różnica jest zawsze pusta, więc ten kanał dryfu nigdy nie świeci. Selektory żyją dziś w `driver.ts` i w `KEPT_UIA` w `sanitize-fixture.mjs`, nie w manifeście.

**Poprawka (AD-21, ocena offline):** zastąpić „różnica selektorów z `manifest.json`” jednym z dwóch zdań. (a) „Różnica: zbiór wartości `data-uia` z `KEPT_UIA` obecnych w świeżym oczyszczonym zrzucie, per plik fixture'u, względem tego samego pliku w repo.” (b) „Selektory drivera stoją w jednym pliku danych drivera (seed `web/page/drivers/<service>/selectors.json`), który importuje driver i czyta sonda. `manifest.json` zostaje przy polach AD-6.” Wariant (a) nie zmienia drivera.

### H2. Sonda i L3 nie mają wspólnej listy nazw plików, a brak pliku daje zielony wynik (high)

**Jednostki:** E3 (przypadki L3) i E4 (zrzut i oczyszczenie w sondzie).

**Tekst:** AD-19: „L3 czyta pliki `web/page/drivers/<service>/fixtures/<ekran>.html`. Zmienna środowiskowa (seed: `MS_FIXTURE_DIR`) podmienia katalog na świeży zrzut sondy. Brak pliku ekranu w podmienionym katalogu daje przypadek „nie dotyczy”, a nie FAIL.”

**Para:**

- E3 pisze przypadki L3 dla plików, które są w repo: `browse.html`, `browse-progress-row.html`, `modal.html`, `title.html`, `search.html`, `profiles.html`, `login.html`, `error.html`, `limit.html` i dziewięć plików `watch-*.html`. Jeden ekran ma kilka plików, więc „`<ekran>.html`” nie opisuje zbioru.
- E4 bierze wzór z `netflix-dump-screens.mjs`. Ten zapisuje `01-entry.html`, `02-browse.html`, `03-modal.html`, `05-title-url.html`, `06-search-results.html` (`dump(cdp, outDir, '<krok>', …)`). `sanitize-fixture.mjs` przyjmuje dowolne `--out`, więc nazwę wybiera E4.

**Dlaczego się psuje:** każda różnica nazw daje „nie dotyczy” we wszystkich przypadkach. To samo daje pusty katalog po błędzie oczyszczenia. Sonda raportuje `pass`, choć L3 nic nie sprawdził. R6 i Done when 5 („czerwony raport po celowo zepsutym driverze”) przechodzą tylko wtedy, gdy nazwy przypadkiem się zgadzają.

**Poprawka (AD-19, „Zbiór fixture'ów”, i AD-21, „ocena offline”):**

- Driver ma jedną zamkniętą listę plików fixture'ów (seed: `fixtures/screens.json`, wpis `{ file, screen, probe }`). Ręczny zrzut, sonda i L3 używają tych nazw.
- L3 pod `MS_FIXTURE_DIR` raportuje liczbę wykonanych przypadków per plik (reporter JSON Vitest).
- Wynik sondy to `error`, a nie `pass`, gdy brakuje pliku z `probe: true` albo gdy na nim nie biegł żaden przypadek. „Nie dotyczy” zostaje tylko dla plików z `probe: false` (np. `watch-*`, `limit`, `error`).

### H3. Tryb „konto, tylko odczyt” nie ma reguły wyboru, a nawigacja omija strażnika (high)

**Jednostki:** E3 (jeden klient CDP w Node, harness L3) i E4 (sonda, pomiar ekranów). Trzecia strona to istniejące sondy `netflix-*` i `netflix-dump-screens.mjs`.

**Tekst:** AD-19: „Strażnik obu: nigdy `Runtime.enable`. Tryb „konto, tylko odczyt” odrzuca także `Input.*` i `Page.navigate` na ścieżkę `/watch`. Sonda dryfu i pomiar ekranów zawsze pracują w tym trybie.” Oraz: „Na prośbę strony (`trustedKey`) harness wysyła `Input.dispatchKeyEvent`”.

**Para:**

- E3 przenosi `Cdp` z `netflix-probe-common.mjs` do `tools/cdp/cdp.mjs`. Dziś `Cdp.send` odrzuca każde `Input.*` (linia 195). L3 potrzebuje `Input.dispatchKeyEvent`, więc E3 robi tryb domyślny bez tego zakazu i tryb „konto” z zakazem. Wybór trybu to opcja konstruktora z wartością domyślną.
- E4 i każda stara sonda, która nie poda trybu, dostaje tryb domyślny. Ochrona, którą sondy mają dziś bez żadnej opcji, znika po cichu.
- Nawet w trybie „konto” zakaz dotyczy metod CDP. `netflix-dump-screens.mjs` nawiguje kliknięciem w `Runtime.evaluate` (`click(SELECT.progressCard)`, `click(SELECT.tile)`), a krok `13-signed-out` wylogowuje kopię. Sonda zbudowana na tym wzorze otworzy `/watch` przyciskiem `play-button` albo wyloguje się bez `Page.navigate` i bez `Input.*`.

**Dlaczego się psuje:** C1 („nie otwiera `/watch`”) i ADR-B zależą od tego, że strażnik zawsze działa na koncie. AD nie mówi, kto wybiera tryb ani co jest domyślne, a lista zakazów na metodach nie obejmuje nawigacji wywołanej przez stronę.

**Poprawka (AD-19, „Jeden klient CDP”):**

- Tryb to obowiązkowy argument klienta, bez wartości domyślnej: `harness` albo `account-read` (plus `account-manual` dla ręcznego zrzutu, który nadal odrzuca `Input.*`).
- Pomocnik, który startuje Edge na kopii `profiles\<service>`, zwraca tylko klienta `account-read` albo `account-manual`. Tryb `harness` klient przyjmuje tylko po własnym `Fetch.enable` ze wzorcem `*` przed pierwszą nawigacją.
- W `account-read` `Page.navigate` przyjmuje tylko ścieżki z listy ekranów sondy (lista dozwolona, nie zakaz `/watch`). Klient słucha `Page.frameNavigated` głównej ramki i przy adresie spoza listy kończy bieg wynikiem `error` i zamyka Edge. To łapie też kliknięcie w `Runtime.evaluate`.
- Test L4 klienta: każdy tryb, każda metoda zakazana, nawigacja przez `location.href` w `account-read`.

### H4. Pozycja `covered` wypada z żywego biegu, choć jej check dalej biegnie; C5 jej nie widzi (high)

**Jednostki:** E5 (Epic Lead, build naprawczy) i E4 (runner).

**Tekst:** AD-21: „Żywy bieg epiki: wszystkie pozycje `live-only` mapy i testy `Desktop` (L5)”. „Build naprawczy zmienia pozycję na `covered` z nowym testem L0–L4 albo zostawia ją `live-only` z powodem.” C5: „ta sama regresja (ta sama pozycja mapy) wraca po naprawie”.

**Para:**

- E5: Epic Lead daje ticket naprawczy na `check-netflix-dpad#5`. Build dodaje test L2 i zmienia pozycję na `covered`. Zgodne z AD-21.
- E4: następny bieg uruchamia `check-netflix-dpad` dla innych pozycji `live-only`. Krok 5 biegnie razem z resztą (K1: check biegnie w całości). Krok 5 znowu pada, bo test L2 nie łapie tej samej wady.

**Dlaczego się psuje:** AD nie mówi, czy FAIL na pozycji `covered` liczy się do biegu. Jeśli nie, regresja znika po cichu. Jeśli tak, Epic Lead dostaje porażkę pozycji, która według mapy nie biegnie, i ticket naprawczy „zmień na `covered`” na pozycji już `covered`. W obu wariantach C5 „ta sama pozycja wraca” nie zachodzi nigdy dla głównej ścieżki naprawy. Do tego `gap` nie biegnie ani w bramce, ani w żywym biegu, więc luka z powodem nie ma żadnego sprawdzenia, dopóki ktoś jej nie rozstrzygnie.

**Poprawka (AD-21, „Żywy bieg epiki” i „Raport i regresja”):**

- Runner uruchamia każdy check, który ma co najmniej jedną pozycję `live-only` albo `gap`, i ocenia każdy krok, który check wykonał, bez względu na status pozycji.
- FAIL pozycji `covered` to FAIL biegu. Ticket naprawczy wzmacnia test L0–L4 albo zmienia pozycję na `live-only`.
- Pozycja `gap` biegnie jak `live-only` (wynik `excluded` tylko przy wykluczeniu z K1).
- Sygnał stopu C5 liczy `id` bez względu na status pozycji.

### M1. Pole `tests` i `desktop:<klasa>` nie mają formatu, a test mapy nie widzi wszystkich runnerów (medium)

**Jednostki:** E1 (mapa i jej test) oraz E2 i E3 (testy, które mapa nazywa).

**Tekst:** AD-21: „`tests`: nazwy testów L0–L4”; „Test L1 albo L4 pilnuje mapy: […] każdy nazwany test istnieje”; „dla testów L5 `desktop:<klasa>`”.

**Para:** E1 wybiera test L1 w xUnit. Ten widzi nazwy xUnit (i to tylko w projekcie `net10.0-windows`, bo `MediaStation.Core.Tests` nie referuje `MediaStation.App.Tests`), ale nie widzi nazw Vitest, L3, `node --test` ani przypadków self-testów. E3 nazywa test L3 „`focus-gate.edge.test.ts > ring na browse`”, a E1 wpisuje `web/page/drivers/netflix/focus-gate.edge.test.ts`. E1 pisze `desktop:WindowManagerTests`, a runner z wyniku `dotnet test` dostaje `MediaStation.App.Tests.Platform.WindowManagerTests`. C5 liczy wtedy dwa różne `id`.

**Poprawka (AD-21, „Mapa pokrycia”):**

- Pozycja `tests` to lista `<runner>:<id>`. Runner z zamkniętej listy: `dotnet` (pełna nazwa `Namespace.Class.Method`), `vitest` i `vitest-edge` (`<ścieżka od web/>#<nazwy describe i it połączone ' > '>`), `node` (`<ścieżka od repo>#<nazwa>`), `selftest` (`<check>#<id przypadku>`).
- `desktop:<klasa>` to pełna nazwa klasy, jak w `FullyQualifiedName` bez metody.
- Skrypt bramki zapisuje inwentarz testów wykonanych i zaliczonych (TRX, reporter JSON Vitest, reporter `node --test`). Test mapy to ostatni krok bramki (L4) i sprawdza każdą nazwę z `covered` w inwentarzu jako zaliczoną, nie pominiętą.

### M2. Raport biegu nie ma kształtu ani tożsamości, historia C5 nie ma właściciela, raport sondy nie ma czytelnika (medium)

**Jednostki:** E4 (pisze `run.jsonl` i `report.json`) i E5 (Epic Lead czyta, Initiative Lead pyta użytkownika przy C5).

**Tekst:** AD-21 określa tylko miejsce (`%LOCALAPPDATA%\MediaStation\live-runs\<ts>\`) i to, że porażka nazywa `id`. C5 każe pytać Initiative Leada.

**Para:** E4 pisze `results[].verdict = "fail"`. E5 pisze w `fp-epic-lead` „przeczytaj `items[].status == FAIL`”. Bieg sondy z nocy i bieg epiki leżą w tym samym katalogu, bez `scope`, więc Epic Lead po wznowieniu nie wie, który bieg jest jego. Licznik „więcej niż 3 buildy naprawcze” i „ta sama pozycja wraca” nie ma miejsca: plik stanu Leada jest ulotny, a katalog w `%LOCALAPPDATA%` istnieje tylko na jednej maszynie. Raport `drift` sondy czyta nikt: sonda biegnie w nocy bez Leada, a „powiadomienie lokalne” to nie ticket.

**Poprawka (AD-21, „Raport i regresja” i „Sonda dryfu”):**

- `report.json` ma `schemaVersion`, `runId`, `trigger` (`epic`, `probe`, `measure`), `scope` (`epic-<slug>` albo `null`), `machine`, `commit`, `startedAt`, `endedAt`, `verdict` (`green`, `red`, `could-not-run`) i `items[]` z `id`, `mapStatus`, `result` (`pass`, `fail`, `not-applicable`, `could-not-run`, `excluded`), `reason`, `evidence`. Ostatnia linia wyjścia runnera: `LIVE-RUN <verdict> <ścieżka report.json>`.
- Epic Lead wpisuje do `Notes` epiki każdy bieg: data, `runId`, `verdict`, `id` porażek, z `(auto)`. C5 w epice liczy z `Notes`. Initiative Lead liczy powroty `id` między epikami z tych samych wpisów.
- Wynik `drift` albo `error` sondy czyta Program Lead przy każdym starcie i wznowieniu (albo Backlog Lead) i zakłada ticket backlogu z `runId` i plikami ekranów.

### M3. Sygnał `lock` bramki bezczynności, zmienna właściciela i dwie reguły wolnego locka (medium)

**Jednostki:** E4 (`Get-IdleVerdict`) i E4 (runner trzyma lock między pozycjami). Trzecia strona to Node `lockHolder` (E3 przenosi go razem z klientem albo zostawia).

**Tekst:** AD-21: „`lock`: `foreground.lock` jest wolny (`Get-ForegroundLockState`)”; „Między pozycjami biegu […] `busy` między pozycjami kończy bieg”; „Runner trzyma lock przez cały bieg i przekazuje dzieciom swój `pid` w zmiennej środowiskowej […]. `Wait-ForegroundLock` i `lockHolder` traktują lock z tym `pid` jak wolny”; „Format rekordu i reguła wolnego locka zostają bez zmian (`Get-ForegroundLockState`, `Wait-ForegroundLock`, `lockHolder` w Node)”.

**Para i dlaczego się psuje:**

- `Get-ForegroundLockState` zwraca `free`, `own`, `dead` albo `held` (`MediaStation.Checks.psm1:318–332`). Implementacja „wolny = `free`” daje `busy` między pozycjami (runner ma `own`) i kończy każdy bieg po pierwszej pozycji. Daje też `busy` przy martwym locku (`dead`), którego nikt nie sprząta.
- AD wskazuje `Wait-ForegroundLock` i `lockHolder`, ale nie `Get-ForegroundLockState`. Kod, który pyta wprost o stan (np. `pause-measure.ps1:611` i `:1053`, przyszłe pozycje runnera), nie zobaczy zmiennej.
- „Reguła zostaje bez zmian” mówi o dwóch różnych regułach. PowerShell: plik bez JSON starszy niż 5 s jest martwy, a `pid` użyty ponownie (proces młodszy niż `startedAt`) jest martwy. Node (`netflix-probe-common.mjs:285–303`): plik bez JSON jest zajęty zawsze, a `startedAt` nie jest czytane. Ten sam plik daje runnerowi „wolny”, a dziecku w Node „zajęty”.

**Poprawka (AD-21, „`foreground.lock`” i „Bramka bezczynności”):**

- Sygnał `lock` przed pierwszą pozycją: `free` albo `dead` to wolny. Między pozycjami runner pomija sygnał `lock`, bo sam trzyma lock.
- `MS_FOREGROUND_LOCK_OWNER` czyta `Get-ForegroundLockState` (domyślny `OwnerPid`) i `lockHolder`. Każdy czytelnik dziedziczy to zachowanie.
- Jedna tabela przypadków (plik brak, bez JSON młodszy i starszy niż 5 s, `pid` żywy, martwy, użyty ponownie, `pid` ze zmiennej) biegnie w L4 dla PowerShell i Node. Node przyjmuje regułę PowerShell albo AD zapisuje różnicę i jej powód.

### M4. Bieg nie mówi, który commit testuje, a sonda biegnie w drzewie, które zmieniają agenci (medium)

**Jednostki:** E4 (zadanie `MediaStation-DriftProbe`, runner epiki) i sesje agentów w głównym checkoucie.

**Tekst:** AD-21 mówi, kto woła runner, ale nie mówi, z jakiego drzewa. AGENTS.md: „In the main checkout, run `npm ci` in `web/` after any change to its lockfile”; wygenerowane kontrakty nie są w repo.

**Para:** E4 rejestruje zadanie z akcją `tools/live-run.ps1` w głównym checkoucie. O 3:00 ocena offline sondy woła `npm run test:edge` na `web/node_modules`, kontraktach i bundlu z dnia, w którym ktoś ostatnio je zbudował. W tym czasie sesja agenta może robić `npm ci` w tym samym katalogu. L7 epiki testuje kopię publikacji, której pochodzenie nie jest zapisane.

**Dlaczego się psuje:** sonda daje fałszywy `drift` (stary bundle) albo fałszywy `pass`. Epic Lead nie wie, czy zielony bieg dotyczył commitu po scaleniu ostatniego ticketu.

**Poprawka (AD-21, „Runner żywego biegu”):** runner buduje i testuje w czystym, odłączonym worktree (seed: `%LOCALAPPDATA%\MediaStation\live-runs\tree`, `git worktree add --detach` na `master`). Tam robi `npm ci`, `npm run contracts`, `npm run build:page` i `dotnet publish`. Nigdy nie używa `node_modules` ani wyników buildu głównego checkoutu. Raport zapisuje `commit`. Epic Lead przyjmuje tylko zielony bieg na commicie, który zawiera ostatnie scalenie epiki.

### M5. Lista zajętości liczy obecność procesu, więc UM760 jest zawsze zajęty; config nie ma miejsca (medium)

**Jednostki:** E4 (bramka bezczynności) i AD-13, AD-18 (maszyna agenta to „dziś głównie ALDER, także UM760”).

**Tekst:** AD-21: „`process`: nie działa żaden proces z listy zajętości w configu runnera (co najmniej `MediaStation.exe`, Moonlight i procesy streamu hosta gier)”. Structural Seed nie ma pliku configu.

**Para i dlaczego się psuje:**

- Na UM760 produkt startuje przy logowaniu i supervisor go restartuje (AD-2, AD-13). Każdy bieg na UM760 to `busy`. Checki, które wymagają wolnego mutexu, i tak kończą się tam `could-not-run` (AD-13: kontrola „niczego nie zatrzymuje”), a `refuseOnBlocks` w Node odmawia przy działającym `MediaStation`.
- Na ALDER Sunshine albo Apollo działa zwykle jako usługa, cały czas. Obecność procesu daje `busy` każdej nocy.
- Gdy E4 trzyma config w repo, jedna lista obowiązuje dwie maszyny o innych procesach. Gdy trzyma go w `%LOCALAPPDATA%`, test L4 bramki go nie widzi.

**Poprawka (AD-21):** config w repo (seed: `tools/live-run.config.json`) z sekcjami per `COMPUTERNAME` i z progiem `input`. Sygnał `process` dla hosta gier znaczy „aktywna sesja klienta”, nie „proces działa” (miejsce pomiaru: otwarte pytanie o bezczynność). AD mówi wprost, że żywy bieg epiki i sonda biegną tylko na maszynie bez MediaStation w autostarcie (dziś ALDER), a UM760 zostaje dla L8.

### M6. Tickety backlogu nie mają żywego biegu; ich regresja obciąża następną epikę (medium)

**Jednostki:** Backlog Lead i E5 (Epic Lead).

**Tekst:** AD-21: „Wołają go: Epic Lead raz na epikę […], zadanie sondy i pomiar ekranów.” Diagram pokazuje Backlog Leada tylko przy `merge_checks`. R5: „ticket naprawczy w tej samej epice”.

**Para:** Backlog Lead scala ticket drivera bez żywego biegu i idzie do swojego `fp-acceptance`. Następna epika robi żywy bieg i dostaje FAIL z tego ticketu. Epic Lead, zgodnie z R5, zakłada ticket naprawczy w swojej epice i liczy go do C5.

**Dlaczego się psuje:** epika płaci buildami naprawczymi i sygnałem stopu za cudzą zmianę. Odbiór backlogu przechodzi bez zielonego biegu, a AD-21 wymaga go dla epiki.

**Poprawka (AD-21):** Backlog Lead woła runner raz przed swoim `fp-acceptance`, na tych samych zasadach, a regresje idą do backlogu. Albo: porażka pozycji, której ostatnia zmiana nie należy do epiki, idzie do backlogu i nie liczy się do C5 epiki.

### M7. Miejsce biegu względem retro nieustalone; `could-not-run` blokuje epikę bez polityki (medium)

**Jednostki:** E5 (`fp-epic-lead`) i `fp-initiative-lead` (krok 4, odbiór), plus AGENTS.md.

**Tekst:** AD-21: „miejsce w krokach epiki ustala `fp-epic-lead`”; „Bieg jest zielony, gdy żadna pozycja nie ma FAIL ani `could-not-run`. Epika idzie do odbioru użytkownika dopiero po zielonym biegu.” AGENTS.md: „Do not park or block a ticket for […] operator-only hardware checks”.

**Para:** E5 stawia bieg po retro, bo retro ocenia „skończoną epikę”. Tickety naprawcze powstają wtedy po retro, więc retro i odbiór widzą inny zbiór ticketów. Rodzina ogląda Netflixa co wieczór: pozycje dostają `limit` i `could-not-run`. Użytkownik pracuje w dzień: bramka daje `busy`. Bieg nie jest zielony, a AD nie mówi, kiedy ponowić i kiedy przestać.

**Poprawka (AD-21):** bieg stoi po ostatnim scaleniu ticketu epiki, przed retro. Pętla naprawcza kończy się przed retro. Retro i handoff odbioru cytują `runId` zielonego biegu. `could-not-run` z powodu `busy`, `limit` albo `no-session`: Epic Lead ponawia w następnym oknie bezczynności (`schedule_wakeup`), najwyżej N razy (seed: 3 noce), potem `[status] needs-user` z powodami. `not-applicable` (sprzęt) zostaje zielone.

### L1. Kolizja portów CDP między bramką w nocy a sondą (low)

E2 i E3: bramka ticketu (L3, L4 z Edge headless) biegnie także w nocy, bo agenci budują bez użytkownika. E4: sonda i żywy bieg w tym samym czasie. AD daje tylko „port spoza `apps.json`”. `netflix-dump-screens.mjs` ma stały `CDP_PORT = 9433`. Dwa narzędzia z tym samym stałym portem dają losowy FAIL bramki albo `could-not-run` sondy. **Poprawka (AD-19, „Przeglądarka L3”, i AD-13, „Własne CDP kontroli”):** każda przeglądarka narzędzi startuje z `--remote-debugging-port=0` i czyta port z `DevToolsActivePort` w swoim profilu.

### L2. `node --test` nie widzi testów w podkatalogu `tools/cdp/` (low)

E3 dodaje testy klienta obok `tools/cdp/cdp.mjs`. E2 zostawia regułę AD-20: „`node --test` dla `tools/*.test.mjs`”. `run-all-check-selftests.ps1:19` i `:136` biorą pliki bez podkatalogów. Testy klienta nie biegną w bramce, a raport tego nie pokazuje. **Poprawka (AD-20):** wzorzec `tools/**/*.test.mjs`; wiersz `SELFTESTS` podaje liczbę plików, a test L4 pilnuje, że każdy plik `*.test.mjs` pod `tools/` jest w tej liczbie.

### L3. Eksport wyrażenia transportu nie ma formatu (low)

E3 eksportuje wyrażenie z `BrowserHost.Transport.cs` (`DeliverExpression(string json)`, linia 153: konkatenacja z `JsonSerializer.Serialize(json)`). Plik jest już linkowany do `MediaStation.Core.Tests` (`.csproj:86–87`), więc eksport przez `npm run contracts:export` jest możliwy. AD-19 mówi tylko „obok schematów”. `contracts.mjs` kompiluje każdy `*.schema.json` w `contracts/schema`, więc plik o tej końcówce łamie `npm run contracts`. Wyrażenie to funkcja, a nie literał, więc harness musi wiedzieć, gdzie i jak wstawić komunikat. `npm run contracts:export` to też drugi `dotnet test`, a AD-20 i AGENTS.md mówią „raz”. **Poprawka (AD-19):** eksport do `web/contracts/host-literals.json` (bez `.schema.json`) z `deliver.prefix`, `deliver.suffix` i `trustedPageKeys`; harness wstawia literał JSON koperty. Test L1 sprawdza, że host daje `prefix + Serialize(x) + suffix`, a test L3 porównuje wartość po ewaluacji w Edge (nie bajty) dla koperty z `<` i polskimi znakami. AD-20 zapisuje, że „raz” dotyczy przebiegu testów, a nie eksportu `Category=SchemaExport`.

### L4. Cecha `Desktop` nie ma strażnika (low)

E2 dodaje cechę do 10 klas. Ticket z innej epiki dodaje klasę testów z `SetForegroundWindow` bez cechy. AD-20 to zabrania, ale nic tego nie sprawdza. Bramka uruchamia test: w CI pada (brak sesji interaktywnej), a na maszynie agenta bierze foreground w czasie pracy użytkownika albo nocnej sondy. **Poprawka (AD-20):** strażnik L0: klasa w `tests/MediaStation.App.Tests`, której plik używa API z zamkniętej listy (`SendInput`, `keybd_event`, `SetForegroundWindow`, `SetWindowsHookEx`, `new Window`, `Process.Start` z `notepad`), ma cechę `Desktop`.

### L5. Drugi pisarz locka zwalnia go w czasie, gdy trzyma ekran planu (low)

AD-21 dopuszcza dwóch pisarzy: runner i `pause-measure.ps1`. Ticket inicjatywy („Must not change”) mówi: „`foreground.lock` pisze tylko runner żywego biegu”. AGENTS.md: pomiar pauzy trzyma lock tylko wtedy, gdy potrzebuje foregroundu, a przez cały czas trzyma jeden z 2 ekranów planu. Po ponownej rejestracji zadania pomiaru runner widzi wolny lock w czasie trzymania pauzy, startuje i dostaje `limit` (`could-not-run`), czyli bieg nie jest zielony. **Poprawka (AD-21):** pomiar pauzy biegnie tylko jako pozycja runnera, a jedynym pisarzem jest runner, jak w tickecie inicjatywy. Albo AD zapisuje, że zadanie pomiaru pauzy wyklucza żywy bieg (sygnał `process` z nazwą zadania).

## Uwagi poza soczewką

- AD-18 klasyfikuje L7 po nazwie „`tools/check-*` (bieg bez `-SelfTest`)”. Pod tą nazwą stoją też czyste testy bez konta i pulpitu: `check-dpad-verdict.ps1`, `check-dpad-title-steps.ps1`, `check-dpad-login-step.ps1`, `check-watch-keys-prompt.ps1`, `check-log-append.ps1`. E1 policzy je jako żywe checki, a E2 nie wpisze ich do bramki (AD-20 wymienia tylko self-testy, `check-checks-module.ps1` i `check-run-entries.ps1`). Warto dopisać, że L7 to check z `Wait-ForegroundLock` albo z deklaracją kroków (K1), a skrypt czystego testu to L4 i biegnie w bramce.
- AD-20 zostawia okno WinForms i zrzut `check-checks-module.ps1` w bramce na maszynie agenta. To zajmuje pulpit przy każdym scaleniu ticketu, także w dzień. Wynik nie łamie R3 co do litery, ale łamie Outcome („wolny komputer w czasie budowy ticketów”). Termin przeniesienia do L5 warto związać z pierwszym biegiem CI, a nie z „dopóki CI nie pokaże”.
