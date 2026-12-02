# Recenzja (rubryka good spine): aktualizacja spine'u dla initiative-headless-tests

- Data: 2026-12-02 (auto). Recenzent niezależny (rubric walker), tylko odczyt. Ran on ALDER (ALDER, B760 Pro RS/D4). Recenzja nie uruchomiła aplikacji, Edge, sond ani `tools/check-*`.
- Zakres: AD-18–AD-21 (l. 953–1090), poprawka AD-1 „Zakazane” (l. 113), AD-13 Build/release (l. 695), Środowiska (l. 702), Testy (l. 705), Consistency Conventions (l. 1103–1105), Stack (l. 1134–1135), Structural Seed (l. 1156–1165), tabela „Zakres initiative-headless-tests → architektura” (l. 1200–1215), Deferred (l. 1236–1241), pytania otwarte (l. 1245–1247).
- Źródła: `initiative-headless-tests.md` (R1–R12, C1–C6, Notes), brief, badanie (sekcje 1–6), `tools/run-all-check-selftests.ps1`, `tools/MediaStation.Checks.psm1`, `tools/netflix-probe-common.mjs`, `tools/netflix-dump-screens.mjs`, `tools/check-checks-module.ps1`, `tools/check-smoke.ps1`, `.github/workflows/release.yml`, `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs`, `BrowserHostTests.Cdp.cs`, `MediaStation.Core.Tests.csproj`, `tests/MediaStation.App.Tests/*`, `_bmad/custom/fp-lead-core.toml` (kopia robocza), `_bmad/custom/bmad-build.toml`, skille `fp-*`, `web/package.json`, `web/vitest.config.ts`, `web/scripts/sanitize-fixture.mjs`, `web/page/drivers/netflix/manifest.json` i `fixtures/`, `driver.ts`, `deferred-work.md` (DW-213, DW-344, DW-347, DW-368, DW-381), `global.json`, AGENTS.md.

## Werdykt

Kierunek jest dobry: warstwy według zasobu, jedna bramka L0–L4, jeden runner żywego biegu, granica konta i zakaz frameworków. Ale aktualizacja nie jest gotowa do cięcia na epiki. Jedno sprzężenie (`live_checks` jako warunek runnera) blokuje Done when 2 i 5 albo łamie R3. Kilka reguł nie pasuje do kodu: manifest nie ma selektorów, w `tools/` stoi 16 plików z własnym `ClientWebSocket`, a oczyszczone fixture'y nie mają wymiarów w prawdziwym Edge. Wynik: 1 krytyczne, 9 wysokich, 13 średnich, 10 niskich.

## Rubryka (good spine)

| Pytanie | Ocena |
| --- | --- |
| Punkty rozjazdu dla epik (mapa, CI i `Desktop`, kontrakt headless, sonda i pomiar, flow) | Częściowo. Ustalone: warstwy, skrypt bramki, raport bramki, kształt CI, runner, lock, pola mapy. Brak: znaczenie przełącznika (K1), źródło układu L3 (W1), kontrakt nazw zrzutów i sygnał dryfu (W2), commit pod testem i ślad w drzewie (W7), Backlog Lead i odbiorca `drift` (W9), kroki checków a `id` mapy (Ś1). |
| Rule egzekwowalne i zapobiega temu, co mówi Prevents | Częściowo. Bramka (DW-347, jeden zestaw) i granica konta w CI: tak. „Jedna droga do L5–L7” (W8), „jeden klient CDP” (W3), „sonda nie otwiera `/watch`” (W4), „test pulpitu bez cechy” (Ś11): bez mechanizmu albo z luką. |
| Deferred bez rozjazdu dwóch jednostek | Nie. „Style serwisu w fixture'ach” rozjeżdża L3 i sondę (W1). „Lista ekranów sondy i kanał powiadomienia” rozjeżdża sondę, L3 i flow (W2, W9). Reszta wierszy: bez ryzyka. |
| Technologia sprawdzona | Prawie. `SHQueryUserNotificationState` 1–7, `GetLastInputInfo`, globalny `WebSocket` Node 24, `--headless=new` w Edge (repo już go używa), xunit v3 `Assert.Skip`, MTP z `--filter` (już w `merge_checks`): zgodne. Stack: wersja Edge w obrazie runnera nieaktualna (N2). Nieścisłe twierdzenia: N3, N6. |
| Ratyfikuje brownfield | Częściowo. Zgodne: `run-all-check-selftests.ps1`, lock, `Cdp`, 10 klas `Desktop`, linki `Compile`, `release.yml`. Sprzeczne albo pominięte: manifest (W2), klienci PowerShell (W3), strażnik `Input.*` (W4), `ReleaseWorkflowTests` (Ś4), asercje `merge_checks` (Ś5), `vitest.config.ts` (Ś6), flagi zrzutu (Ś8). |
| Pokrycie R1–R12 i C1–C6 | Prawie. R4 ma lukę (W5). R3 i R5 nie obejmują backlogu (W9). R6 może dać fałszywe `pass` (W2). C1 bez egzekwowania „jeden bieg na noc” (Ś9). C5 i C6 bez wiersza w tabeli zakresu (Ś13). |
| Nowe AD nie osłabia AD-1, AD-4, AD-7, AD-13, AD-16 | Częściowo. AD-4 i AD-7: bez konfliktu. AD-13 „własny klient CDP kontroli” przeczy AD-19 (W3). Strażnik `Input.*` sond na koncie słabnie (W4). Eksport z AD-19 wchodzi w obszar AD-16 bez poprawki AD-16 (Ś7). AD-1 „całe repo” a `spike/` z `playwright-core` (Ś11). |
| Envelope operacyjny (gdzie, wyzwalacze, maszyny, sekrety, logi, raporty) | Częściowo. Gdzie, wyzwalacze i sekrety: ustalone. Brak: uśpienie, blokada i monitor w nocy (W6), checkout i commit pod testem, kształt `report.json`, kody wyjścia (W7), równoległe bramki (Ś3), retencja surowych zrzutów (Ś9), UM760 z działającą MediaStation (Ś12). |

## Mocne strony

- AD-18 daje jedną definicję „żywego” (najcięższy zasób) i zamyka spór o Edge headless w `merge_checks`.
- AD-20 zamyka DW-347 i DW-381 jednym skryptem i stałymi liniami raportu; `skipped=0` w bramce egzekwuje regułę „pominięcie tylko w `Desktop`” (dziś wszystkie `Assert.Skip*` są w 10 klasach `Desktop`).
- AD-18 i AD-20 trzymają konto poza GitHub (bez sekretów, bez `schedule`, bez self-hosted runnera), zgodnie z C3 i ADR-B.

## Krytyczne

### K1. `live_checks` warunkuje runner, a etapy ticketu czytają ten sam klucz jako „uruchamiaj żywe checki” (AD-21 l. 1040, AD-18 l. 978)

Fakty:

- AD-21: przy `live_checks = false` runner odmawia (`could-not-run`, `live-checks-off`). Runner obsługuje żywy bieg epiki, sondę i pomiar ekranów.
- Dziś `live_checks = false` (decyzja użytkownika 2026-11-29), a C6 mówi: do wdrożenia nowego flow żywe checki są wyłączone.
- `live_checks = true` znaczy dziś: etapy ticketu uruchamiają aplikację, Edge, żywe checki i pełne `dotnet test` z testami `Desktop`. Klucz czytają: `fp-lead-core` (`customize.toml` l. 41–49, `references/sessions.md` l. 35, `references/ticket-builds.md` l. 24 i 40, `references/review.md` l. 18–19), `fp-ticket-lead/SKILL.md` l. 21, `fp-ticket-lead/references/coached-build.md`, `fp-verification/SKILL.md` l. 8 i 20, `fp-program-lead`, `_bmad/custom/bmad-build.toml` l. 6–8, `bmad-build-auto.toml`, `fp-verification.toml`.
- AD-18 l. 978 każe poprawić tylko AGENTS.md i `fp-lead-core.toml`, i to w epice flow, która w tracer path jest ostatnia (po sondzie).

Skutek: przy `false` sonda, pomiar ekranów (R11) i żywy bieg epiki nie biegną nigdy; epika sondy nie pokaże R6, a Done when 2 i 5 są nieosiągalne. Przy `true` etapy ticketu wracają do żywych checków (łamie R3). Epika runnera i epika flow rozjadą się na tym jednym kluczu.

Poprawka:

1. W AD-21 rozdzielić klucze: nowy klucz (seed: `workflow.live_runs`, `off|on`) czyta tylko runner. Runner nie czyta `live_checks`.
2. W AD-18 zapisać: etapy ticketu nigdy nie uruchamiają L5–L7, niezależnie od kluczy. Po epice flow `live_checks` znika z briefów etapów albo jest stale `off`. Lista plików do poprawy to lista z faktów wyżej, nie tylko dwa pliki.
3. Zapisać, że włączenie `live_runs` to decyzja użytkownika (to on wyłączył żywe checki). Dodać pytanie otwarte z właścicielem (użytkownik przez Initiative Leada) i terminem: przed pierwszym biegiem sondy i pomiaru.
4. W tabeli zakresu zapisać zależność: rozdzielenie kluczy poprzedza epikę sondy i pomiar ekranów, bo pomiar wyznacza okno sondy (R11).

## Wysokie

### W1. Oczyszczone fixture'y nie mają wymiarów w prawdziwym Edge, więc ring nie ma widocznego celu (AD-19 l. 998, Deferred l. 1239)

Fakty: `fixtures/browse.html` ma puste `<a data-uia="progress-card">` bez tekstu i bez CSS (sanitizer usuwa tekst, klasy i style). W prawdziwym Edge puste `<a>` inline ma szerokość 0. AD-6 uznaje element za widoczny tylko przy szerokości > 0, a driver sprawdza `getBoundingClientRect().width <= 0` (`driver.ts` l. 246 i 833). Testy L2 podstawiają geometrię ręcznie (`back.test.ts` l. 32–36, `action-target.test.ts` l. 38). AD-19 każe L3 sprawdzać „ring na widocznym elemencie” i „kierunek ruchu ringu”. Wiersz Deferred „Style serwisu” mówi, że układ L3 to układ oczyszczonego dokumentu, a ten układ ma zerowe wymiary.

Skutek: przypadki ringu w L3 są czerwone na każdym fixture'ze, więc bramka nie jest zielona od pierwszego dnia. Albo epika L3 i epika sondy znajdą dwa różne obejścia (arkusz w harnessie, wymiary w sanitizerze), a świeży zrzut sondy dostanie inne obejście niż repo.

Poprawka: w AD-19 zapisać jedno źródło układu, wspólne dla fixture'ów z repo i świeżych zrzutów. Propozycja: jeden testowy arkusz `web/page/drivers/<service>/fixtures/layout.css` ze stałymi rozmiarami kart, rzędów, przycisków i pól. Harness podaje go przez `Fetch.fulfillRequest` (dokument fixture'u dostaje `<link>` do adresu, który harness obsługuje). Sanitizer go nie zmienia. Przypadki ringu i kierunku działają tylko na tym układzie; prawdziwy układ serwisu sprawdza L7 (wiersz Deferred zostaje z tą regułą). Alternatywa do decyzji Winstona: sanitizer zapisuje `width` i `height` z `getBoundingClientRect` zrzutu jako styl inline.

### W2. Sygnał dryfu sondy opiera się na danych, których nie ma (AD-21 l. 1063, AD-19 l. 999)

Fakty:

- „Różnica selektorów z `manifest.json`”: `web/page/drivers/netflix/manifest.json` ma tylko `service`, `matches`, `startUrl` i `driverVersion`. AD-6 (l. 246) definiuje manifest tak samo. Selektory stoją w kodzie drivera (`driver.ts`, `watch-dom.ts`).
- L3 czyta `fixtures/<ekran>.html`, a brak pliku w `MS_FIXTURE_DIR` daje „nie dotyczy”. `netflix-dump-screens.mjs` zapisuje `01-entry.html`, `02-browse.html`, `03-modal.html`, `05-title-url.html` itd. (l. 93–167). Repo ma też warianty (`browse-progress-row.html`, `watch-*.html`).

Skutek: gdy Netflix zmieni stronę tak, że zrzut nie rozpozna ekranu, plik nie powstaje, L3 daje „nie dotyczy”, a sonda raportuje `pass`. To dokładnie przypadek, który ma złapać R6. Epika sondy (producent plików) i epika L3 (konsument) rozjadą się na nazwach.

Poprawka:

1. Usunąć „różnicę selektorów z `manifest.json`” albo nazwać realne źródło, bez zmiany AD-6. Propozycja: wartości `data-uia` z `KEPT_UIA` sanitizera (`web/scripts/sanitize-fixture.mjs` l. 12), których nie ma w surowym zrzucie danego ekranu, dają `drift`.
2. Zapisać kontrakt nazw: sonda zapisuje oczyszczone pliki pod nazwami bazowymi plików z repo (`browse.html`, `modal.html`, `title.html`, `search.html`, `profiles.html`).
3. Zapisać: sonda ma listę wymaganych ekranów (listę ustala epika sondy). Brak pliku wymaganego ekranu po udanym wejściu na `/browse` to `drift`, a nie `pass`. „Nie dotyczy” zostaje tylko dla plików spoza listy (np. `watch-*`).

### W3. „Jeden klient CDP na język” przeczy 16 plikom z własnym `ClientWebSocket` w `tools/` (AD-19 l. 990–993, AD-13 l. 710)

Fakty: `ClientWebSocket` jest w: `MediaStation.Checks.psm1`, `bug23-monitor.ps1`, `check-browserhost-action.ps1`, `-adopt.ps1`, `-cdp-reset.ps1`, `-reconnect.ps1`, `-reload.ps1`, `check-checks-module.ps1`, `check-netflix-dpad/helpers.ps1`, `check-netflix-pause.ps1`, `check-netflix-playback.ps1`, `check-netflix-screens.ps1`, `check-shell-long-title.ps1`, `check-supervise.ps1`, `check-update.ps1`, `pause-measure.ps1`. `Send-Command` nie jest funkcją modułu: stoi w here-stringu skryptu przechwytującego (`MediaStation.Checks.psm1` l. 1201–1227). AD-13 „Własne CDP kontroli” (l. 710) pozwala każdej kontroli mieć „własnego klienta CDP”.

Skutek: reguła jest złamana w dniu przyjęcia. Zdanie „trzeci klient CDP to poprawka tego AD” nic nie blokuje. Strażnik `Runtime.enable` nie jest jeden. Żadna epika nie ma konsolidacji klientów PowerShell (tabela zakresu przy R9 wymienia tylko `tools/cdp/cdp.mjs`).

Poprawka: wybrać jedną drogę i ją zapisać.

- (a) Node: jeden moduł od razu (R9). PowerShell: nowy kod używa funkcji modułu (nazwać prawdziwe funkcje, np. nowe `Connect-CdpPage` i `Invoke-Cdp` w `MediaStation.Checks.psm1`). Istniejące pliki to lista zastana z wpisem DW i właścicielem. Test L0 źródeł liczy pliki z `ClientWebSocket` i odrzuca każdy nowy spoza listy.
- (b) Konsolidacja PowerShell jako praca jednej epiki, z wierszem w tabeli zakresu.

W obu drogach poprawić AD-13 l. 710: „własny klient” znaczy własną przeglądarkę, profil i port; kod klienta pochodzi z modułu.

### W4. Tryby klienta Node: brak trybu osłabia dzisiejszego strażnika, a tryb „tylko odczyt” nie blokuje `/watch` (AD-19 l. 994, C1)

Fakty: dziś `Cdp.send` odrzuca `Runtime.enable` i każde `Input.*` (`netflix-probe-common.mjs` l. 195). L3 potrzebuje `Input.dispatchKeyEvent` (AD-19 l. 997). AD-19 zostawia zakaz `Input.*` tylko w trybie „konto, tylko odczyt”. Sondy na kopii konta `netflix-watch-panel-probe.mjs`, `netflix-watch-bar-probe.mjs` i `probe-slow-netflix.mjs` nie są w tym trybie. Tryb „tylko odczyt” odrzuca `Page.navigate` na `/watch`, ale sondy klikają przez `Runtime.evaluate` (`click()` w `netflix-dump-screens.mjs` l. 40, 97, 108). Netflix to SPA: klik zmienia adres przez `history.pushState`, bez `Page.navigate`.

Skutek: po przejściu na wspólny moduł sondy na koncie mogą wysłać zaufane klawisze (dziś nie mogą). Sonda dryfu może wejść na `/watch` klikiem i zająć ekran planu (C1).

Poprawka: w AD-19 zapisać zamkniętą listę trybów; brak trybu to tryb najostrzejszy.

- `fixture` (tylko L3): klient odmawia pracy bez aktywnego `Fetch` z `failRequest` dla wszystkiego poza fixture'em; `Input.dispatchKeyEvent` tylko z części strony listy zaufanych klawiszy.
- `account-read-only` (sonda, pomiar): bez `Input.*`, bez `Page.navigate` na `/watch`. Klient słucha `Page.frameNavigated` i `Page.navigatedWithinDocument`; adres z `/watch` kończy bieg (zamknięcie Edge) z wynikiem `error`.
- `account-probe` (dzisiejsze sondy i ręczny zrzut): bez `Input.*`; `/watch` tylko według reguł sondy.
- Brak trybu = `account-read-only`.

Test L4 w `tools/*.test.mjs` sprawdza każdy tryb.

### W5. Sprawdzenie bezczynności nie łapie gry na padzie, filmu w oknie ani powrotu użytkownika (AD-21 l. 1041–1047, pytanie l. 1246, R4)

Fakty: brief (Solution 4) mówi wprost: gdy użytkownik „gra, agent nie uruchamia checków”, a ALDER służy do gier. AD sam pisze, że wejście z pada „prawdopodobnie nie odświeża `GetLastInputInfo`”. `QUNS_RUNNING_D3D_FULL_SCREEN` łapie tylko wyłączny pełny ekran; gra w oknie bez ramki daje `QUNS_ACCEPTS_NOTIFICATIONS`. Lista zajętości ma MediaStation, Moonlight i stream hosta, bez gier. Film w oknie przez 30 min bez wejścia też daje `idle`. Runner nie przerywa pozycji w toku.

Skutek: żywy bieg może wejść na grę albo film (łamie R4). Wejście użytkownika w trakcie pozycji psuje werdykt, a fałszywa regresja daje ticket naprawczy i liczy się do C5.

Poprawka: dodać sygnały teraz; pomiar w epice runnera tylko stroi progi.

- `xinput`: zmiana `dwPacketNumber` z `XInputGetState` (sloty 0–3) w oknie próbkowania (np. 60 s) daje `busy`.
- `display-required`: `CallNtPowerInformation(SystemExecutionState)` z `ES_DISPLAY_REQUIRED` daje `busy` (gry i odtwarzacze ustawiają ten stan; bez uprawnień administratora; zmierzyć na ALDER).
- Opcjonalnie `audio`: aktywna sesja audio z niezerowym szczytem (Core Audio, jak AudioRouter).
- W trakcie pozycji hak LL runnera odróżnia wejście wstrzyknięte (`LLKHF_INJECTED`, `LLMHF_INJECTED`) od realnego. Realne wejście kończy pozycję jako `could-not-run` z powodem `user-returned`, a nie FAIL.

Pytanie otwarte l. 1246 zostaje tylko dla progów.

### W6. Noc na ALDER: blokada, uśpienie i monitor nie są rozstrzygnięte (AD-21 l. 1043 i 1060, AD-13 l. 702)

Fakty: AD-21 wymaga odblokowanej sesji (`QUNS_NOT_PRESENT` daje `could-not-run locked`). Zadanie biegnie „tylko gdy użytkownik jest zalogowany”, raz na noc. Spine nie mówi o uśpieniu, budzeniu (`WakeToRun`), wyłączonym monitorze ani o pominiętym biegu. Wybudzenie z uśpienia w Windows 11 zwykle wymaga logowania, więc sesja jest wtedy zablokowana.

Skutek: przy zwykłych ustawieniach sonda co noc kończy się `locked` albo nie startuje. Done when 5 („sonda biegnie bez nadzoru”) jest nieosiągalne. Odblokowany komputer na noc to decyzja o bezpieczeństwie; należy do użytkownika, a nie ma jej w pytaniach otwartych.

Poprawka:

1. Rozstrzygnąć, czy sonda potrzebuje odblokowanej sesji. Sonda nie używa `SendInput` ani foregroundu (okluzja wyłączona, `Page.captureScreenshot`), więc może biec przy blokadzie. Wtedy `locked` dotyczy tylko L5 i L7. Zmierzyć to w epice sondy (także wyłączony monitor).
2. Dodać pytanie otwarte z właścicielem (użytkownik przez Initiative Leada): ustawienia zasilania i blokady ALDER w nocy.
3. Zapisać ustawienia zadania: `WakeToRun` tak albo nie; `StartWhenAvailable` nie (pominięty bieg nie startuje rano przy użytkowniku); limit czasu zadania.
4. Raport sondy pokazuje noc bez biegu (np. brak raportu z tej nocy to stan `missed` w podsumowaniu), żeby cisza nie wyglądała jak `pass`.

### W7. Nie wiadomo, co żywy bieg testuje i gdzie zostaje ślad (AD-21 l. 1040 i 1058)

Fakty: checki biorą domyślnie publikację Release z checkoutu, z którego biegną (`check-smoke.ps1` l. 135; `-Publish` l. 801). Zadanie sondy biegnie w nocy z jakiegoś checkoutu, a sesje agentów mogą wtedy scalać w głównym checkoucie. Raport leży tylko w `%LOCALAPPDATA%\MediaStation\live-runs\<ts>\`. `phase.py` (`fp-lead-core`) czyta fazę epiki z drzewa, a retro czyta dowody z drzewa. AD nie podaje kształtu `report.json` ani kodów wyjścia runnera.

Skutek: epika runnera i epika flow rozjadą się na: checkoucie i commicie pod testem, buildzie, miejscu werdyktu i formacie, który czyta Epic Lead.

Poprawka: zapisać w AD-21:

- Żywy bieg epiki testuje `master` po ostatnim scaleniu epiki, w głównym checkoucie. Brudne drzewo albo trwające scalenie daje `could-not-run` z powodem `dirty-tree`. Runner sam robi na starcie `dotnet publish` Release i `npm run build:page` i zapisuje SHA.
- Zadanie sondy biegnie z tego samego checkoutu, na bieżącym `master`, z tą samą odmową.
- `report.json` ma co najmniej: `verdict` (`green|red|could-not-run`), `sha`, maszynę (COMPUTERNAME, płyta, model; AGENTS.md „Current machine”), `startedAt`, `endedAt`, `items[{id, status, reason, evidence}]`. Kody wyjścia: 0 zielony, 1 czerwony, 2 `could-not-run` (jak dzisiejsze checki).
- Epic Lead zapisuje streszczenie biegu (werdykt, SHA, ścieżka raportu, `id` porażek) w folderze epiki (np. `epic-<slug>-live-run.md` albo Notes epiki). `phase.py`, retro i odbiór czytają ten plik.

### W8. „Runner to jedyna droga do L5–L7” nie ma mechanizmu (AD-21 l. 1040, AD-18 l. 975, R3, R4)

Fakty: każdy `tools/check-*.ps1` da się uruchomić bezpośrednio. Żaden check nie sprawdza bezczynności; lock tylko czeka (`Wait-ForegroundLock`). Runner nie wie, kto go woła. Zakaz dla Ticket Leada stoi tylko w tekście skilli.

Skutek: sesja agenta może uruchomić check albo runner w buildzie ticketu, bez sprawdzenia bezczynności (łamie R3 i R4). Prevents „żywy check w buildzie ticketu” nie ma mechanizmu.

Poprawka:

- Check w trybie żywym (bez `-SelfTest`) bez zmiennej `MS_FOREGROUND_LOCK_OWNER` kończy się `could-not-run` z powodem `not-under-runner`. Wyjątek tylko z jawnym przełącznikiem dla człowieka (seed: `-Manual`), którego agent nie używa (reguła w AGENTS.md; reguła w `check-checks-module.ps1`, że każdy check ma tę odmowę).
- Runner odmawia, gdy biegnie z linked worktree (`git rev-parse --git-dir` różne od `--git-common-dir`), bo buildy ticketów biegną w worktree.
- To samo w `refuseOnBlocks` sond Node na koncie.

### W9. Flow pomija Backlog Leada, Initiative Leada i odbiorcę raportu sondy (AD-21 l. 1037 i 1040, Deferred l. 1240, R3, R5, R12, C5)

Fakty: runner wołają tylko Epic Lead, zadanie sondy i pomiar. Backlog Lead buduje i scala samodzielne tickety (np. backlog-26 i backlog-27 zmieniają driver i DPI), bez epiki, więc bez żywego biegu. C5 wykonuje Initiative Lead, a `fp-initiative-lead` nie jest w Binds. Raport `drift` nie ma czytelnika we flow: nikt nie zakłada ticketu.

Skutek: tickety backlogu nie przechodzą L5–L7 przed odbiorem. Sygnał stopu nie ma właściciela w skillach. `drift` z nocy niczego nie zmienia rano, a Outcome inicjatywy to „domownicy nie trafiają na zepsuty driver”.

Poprawka:

- Binds AD-21: dodać `fp-initiative-lead` (C5), `fp-backlog-lead`, `fp-ticket-lead`, `fp-verification`, `_bmad/custom/bmad-build.toml`, `bmad-build-auto.toml`, `fp-verification.toml` (klucz z K1).
- Zapisać: Backlog Lead uruchamia żywy bieg raz na partię backlogu, przed planem `fp-acceptance`, z tą samą regułą zielonego biegu.
- Zapisać odbiorcę `drift`: np. Program Lead albo Backlog Lead czyta na starcie najnowszy raport sondy i zleca Sofii ticket backlogu z ekranem i ścieżką raportu. Kanał powiadomienia lokalnego zostaje w epice sondy.

## Średnie

### Ś1. Mapa pokrycia a kroki checków (AD-21 l. 1049–1057)

- `id = <check>#<krok>` i pole `run` z krokiem zakładają uruchomienie jednego kroku. Checki nie mają takiego parametru (`$Step` mają tylko skrypty testowe). Poprawka: runner uruchamia każdy check raz i przypisuje werdykty kroków do `id`. Check wypisuje stały wiersz kroku (seed: `STEP <id> PASS|FAIL|N/A <powód>`). Albo checki dostają `-Steps`. Zapisać jedno.
- Test mapy sprawdza tylko pola. Dodać pełność: każdy `tools/check-*.ps1` z trybem żywym ma co najmniej jedną pozycję; każda klasa z cechą `Desktop` ma `desktop:<klasa>`, a każda pozycja `desktop:` ma klasę.
- `check-home-s10.ps1` domyślnie czeka, aż człowiek naciśnie Home (badanie 1.2). Dodać pole (seed: `needsPerson`): taka pozycja idzie do L8, nie do biegu bez nadzoru.
- `gap` jest dozwolony bez końca. Po epice mapy `gap` to FAIL testu mapy (R2).
- Ustalić notację `tests` dla xUnit (pełna nazwa), Vitest (plik i nazwa) i self-testów (check i przypadek).

### Ś2. Pominięcia testów `Desktop` w L5 (AD-20 l. 1011, DW-347)

`ForegroundTextSinkNotepadTests` pomija test przy utracie foregroundu (DW-310) i pomija pomiar DW-301 bez `MEDIASTATION_DW301_RUNS` (l. 308). AD-21 nie mówi, jaki status ma pozycja `desktop:<klasa>` z pominięciami. Bez reguły DW-347 wraca w L5: cała klasa pominięta daje zielony bieg. Poprawka: test pomiaru opt-in dostaje `Explicit = true` (xunit v3) albo cechę `Measurement` wykluczoną z L5. Każde inne pominięcie w L5 daje pozycji `could-not-run`. Więcej niż jedno pominięcie z powodem foreground w klasie daje FAIL (propozycja z DW-347).

### Ś3. Równoległe bramki na jednej maszynie (AD-19 l. 995, AD-20 l. 1012)

Kopia robocza `_bmad/custom/fp-lead-core.toml` ma od 2026-12-02 `max_concurrency = 2` dla każdego Leada (decyzja użytkownika, jeszcze bez commitu; AGENTS.md też zmienione). Bramka może więc biec dwa razy naraz. `check-checks-module.ps1` używa stałego portu 9228 (l. 81). L3 ma „port spoza `apps.json`” bez reguły wyboru. `run-all-check-selftests.ps1` mówi, że self-testy używają plików o stałych nazwach. Poprawka: zapisać jedno. (a) L3 i bramka biorą port od przeglądarki (`--remote-debugging-port=0` i plik `DevToolsActivePort` profilu tymczasowego) albo `Get-FreePort`, i katalog tymczasowy na bieg. (b) Skrypt bramki bierze mutex maszyny (seed: `Global\MediaStation.Gate`) i czeka.

### Ś4. `ReleaseWorkflowTests` i wyzwalacze CI (AD-13 l. 695, AD-20 l. 1024–1031)

`ReleaseWorkflowTests.The_core_tests_run_and_the_app_tests_do_not` wymaga, żeby `release.yml` nie uruchamiał `MediaStation.App.Tests`. `The_steps_run_in_the_order_version_tests_package_check_publish` szuka kroków z `dotnet test` i `npm test`. Po zmianie na skrypt bramki oba testy padną. Komentarz `release.yml` mówi „The only CI of the project”. Poprawka: nazwać te testy i komentarz jako zmieniane przez epikę CI. Dodatkowo `on: push` bez filtra uruchamia `ci.yml` także przy pushu tagu `v*`. Jeśli „`release.yml` to jedyny workflow z tagiem” (AD-13) ma znaczyć dosłownie to, zapisać `push: branches: ['**']`; test kształtu `ci.yml` to pilnuje.

### Ś5. Skrypt bramki gubi asercje dzisiejszych `merge_checks` (AD-20 l. 1012)

`merge_checks` sprawdza dziś, że wynik `check-netflix-pause.ps1 -SelfTest` nie ma linii `info: title id not applicable: node is not available` (DW-217). Zapisuje też pełny wynik `dotnet test` do `%TEMP%\mediastation-briefs\<ref>-merge-dotnet.log` (retro epic-daily-use, C3). Zdanie „żadne z nich nie ma własnej listy kroków” usuwa obie rzeczy. Poprawka: skrypt bramki ma krok DW-217 (albo self-test pauzy daje FAIL bez node w trybie bramki) i parametr katalogu logów (seed: `-LogDir`) z pełnym wynikiem każdego kroku.

### Ś6. Konfiguracja `web/` dla L3 (AD-19 l. 991 i 1000, Seed l. 1156 i 1160)

- `web/vitest.config.ts` ma `include: ['page/**/*.test.ts']`, więc plik `*.edge.test.ts` w `page/` wchodzi też do `npm test`. Zapisać `exclude: ['**/*.edge.test.ts']` w domyślnej konfiguracji.
- Import `../tools/cdp/cdp.mjs` z `web/` wymaga wpisu w `server.fs.allow` i typów (`.d.ts` obok modułu albo JSDoc); inaczej `npm run typecheck` padnie albo pominie typy.
- `run-all-check-selftests.ps1` uruchamia `*.test.mjs` tylko z głównego folderu `tools/` (l. 136, bez podfolderów), więc `tools/cdp/*.test.mjs` nie pobiegnie. Przenieść moduł do `tools/cdp.mjs` albo rozszerzyć regułę i jej strażnika w `check-checks-module.ps1`.
- Zapisać, czy `test:edge` buduje bundle sam (jak `bundle.test.ts`), czy bramka woła `npm run build:page` przed nim.

### Ś7. Eksport transportu i listy klawiszy a AD-16 (AD-19 l. 997)

`ContractJson.ExportSchemas()` usuwa nieaktualne pliki z `web/contracts/schema` (AD-16 l. 836). „Obok schematów” może znaczyć ten sam katalog; wtedy sprzątanie usunie eksport. `BuildWeb` uruchamia tylko kategorię `SchemaExport`. Poprawka: osobny katalog (seed: `web/contracts/host/`), test eksportu w kategorii `SchemaExport`, pliki poza git jak schematy, i dopisek w AD-16 (Rule i Binds: harness L3). Eksport refleksją jest możliwy, bo oba pliki są linkowane do `MediaStation.Core.Tests` (`.csproj` l. 86–87).

### Ś8. Flagi przeglądarki sondy (AD-21 l. 1061)

„Bez `--kiosk` … jak `netflix-dump-screens.mjs`” przeczy sobie: zrzut używa `--kiosk` i `--mute-audio` (l. 189–198). Uzasadnienie „strona ma widzieć tę samą przeglądarkę co produkt” przemawia za `--kiosk`, bo produkt go używa (AD-1). Bez `--mute-audio`, przy `--autoplay-policy=no-user-gesture-required`, zwiastuny na `/browse` grają z dźwiękiem w nocy (badanie, pytanie 6). Poprawka: flagi sondy to flagi AD-1 z `--kiosk`, plus `--mute-audio` i `--disable-features=CalculateNativeWinOcclusion`, w jednej liście w module Node, z testem L4. Zapisać też, że sonda nie używa `netflix-dump-screens.mjs` bez zmian: jego kroki `/watch/1` i `/watch/<id>` (l. 136 i 147) łamią tryb „tylko odczyt”.

### Ś9. Pętla `could-not-run`, „jeden bieg na noc” i retencja danych konta (AD-21 l. 1057, 1062, 1064, 1066)

- Zielony bieg wymaga zera `could-not-run`. `limit`, `busy` albo `no-profile` mogą blokować odbiór epiki bez końca, a C5 liczy tylko regresje. Poprawka: Epic Lead ponawia bieg według reguły (np. co noc, do 3 razy), a potem wysyła `[status] needs-user` z listą `id` i powodów.
- C1 „najwyżej jeden bieg na noc i serwis” nie ma mechanizmu. Poprawka: runner odmawia sondy, gdy raport sondy tego serwisu z tej nocy już istnieje.
- Surowe zrzuty (`logs\fixture-dump-<ts>`, z danymi konta) i `live-runs\<ts>` powstają co noc. Zapisać retencję (np. ostatnie 7 surowych zrzutów, raporty 90 dni).

### Ś10. Kolejność poprawki AGENTS.md (AD-18 l. 978)

AGENTS.md mówi dziś: przy wyłączonych żywych checkach żadna sesja „launches the app or Edge”. Epika L3 (druga w tracer path) dodaje `npm run test:edge` do bramki, a poprawkę AGENTS.md dostaje epika flow (ostatnia). Etapy ticketu czytają AGENTS.md dosłownie i mogą odmówić L3. Poprawka: poprawka tego zdania (Edge headless L3 i L4 nie jest żywym checkiem) idzie przed pierwszym ticketem L3, jako `Open` dla Initiative Leada już teraz.

### Ś11. Strażnicy zakazów: frameworki i cecha `Desktop` (AD-1 l. 113, AD-19 l. 987, AD-20 l. 1011)

- Test L0 `No_playwright_package_in_any_project_or_web_package` (`BrowserHostTests.Cdp.cs` l. 522) sprawdza tylko słowo `playwright` w `*.csproj` i `web/package.json`. Rozszerzyć o `puppeteer`, `webdriverio`, `selenium`, `@vitest/browser`, każdy `package.json` w `tools/**` i importy w `tools/**/*.mjs` i `web/**/*.ts`. Nie sprawdzać `web/package-lock.json` na ślepo: ma `@vitest/browser-playwright` jako opcjonalny peer Vitest (l. 2243).
- `spike/package.json` ma `playwright-core`, a AD-1 mówi „całe repo”. Zapisać wyjątek dla `spike/` (zamrożona referencja, nie budowana).
- AD-1 Binds i Prevents nie zmieniły się mimo nowego zakresu. Dodać do Binds `tests/`, `tools/`, `web/`.
- Cechę `Desktop` egzekwuje dziś tylko czerwone CI, po fakcie. Dodać test L0 źródeł `tests/MediaStation.App.Tests`: klasa z `SendInput`, `SetForegroundWindow`, `SetWindowsHookEx`, `notepad` albo pokazaniem okna ma cechę `Desktop`.

### Ś12. UM760: `MediaStation.exe` w sygnale `process` (AD-21 l. 1044, AD-18 l. 976)

Na UM760 MediaStation biegnie zawsze (zadanie „at logon” z `--supervise`). Sygnał `process` daje tam zawsze `busy`, a AD-18 mówi, że konto dotyka „także UM760”. Poprawka: zapisać jedno. (a) Na UM760 runner po sprawdzeniu bezczynności zatrzymuje MediaStation i uruchamia ją po biegu. (b) Żywe biegi są tylko na maszynie bez działającej MediaStation.

### Ś13. Tabela zakresu bez C5 i C6 (l. 1200–1215)

Brak wiersza C5 (sygnał stopu: `fp-initiative-lead`, liczenie po `id` z raportu) i C6 (stan przejściowy przełącznika; zob. K1). Dodać oba wiersze.

## Niskie

- **N1. STE: jedno słowo, jedno znaczenie.** „Bramka” ma trzy znaczenia: bramka bez pulpitu L0–L4 (AD-20), „bramka bezczynności” (AD-21 l. 1041) i bramka profilu Netflixa (AD-13, smoke). Inicjatywa mówi „sprawdzenie bezczynności”; użyć tego. „Runner” znaczy runner GitHub (AD-18 l. 976, AD-20) i „runner żywego biegu” (AD-21); zamienić drugie na „skrypt żywego biegu” albo `live-run.ps1`. „Sonda” znaczy sondę dryfu, sondy CDP `netflix-*` i sondy pomiarowe spike'ów (AD-1); pisać „sonda dryfu” konsekwentnie.
- **N2. Stack l. 1135.** „Edge z obrazu (151.0.4129 w obrazie 2026-08)”: źródło badania [41] to obraz `win25/20260628`, więc data się nie zgadza, a liczba jest stara o kilka miesięcy (maszyny agenta mają Edge 156–158). Zapisać „Edge z obrazu; bramka loguje wersję” bez liczby albo sprawdzić bieżący obraz. Dodać wiersze Windows PowerShell 5.1 i PowerShell 7.x, bo bramka wymaga obu.
- **N3. AD-19 l. 996.** „Żadne żądanie nie wychodzi z przeglądarki”: `Fetch.enable` na celu strony nie obejmuje ruchu procesu przeglądarki (aktualizacje komponentów, SmartScreen). Zapisać „żadne żądanie strony nie wychodzi; nic nie idzie do originu serwisu”. Dodać przypadek L3 z fixture'em, który ma `<img src>` na origin serwisu (wynik `failRequest`).
- **N4. AD-21 l. 1048.** „Reguła wolnego locka bez zmian”, a reguły PowerShell (`Get-ForegroundLockState`, `startedAt`, 5 s; l. 318–332) i Node (`lockHolder`, ścisła; l. 285–303) już się różnią, a AD dodaje czwarty przypadek (pid z `MS_FOREGROUND_LOCK_OWNER`). AGENTS.md wymienia trzy przypadki. Zapisać obie reguły jako zamierzone i dopisać nowy przypadek do AGENTS.md. Prevents mówi „drugi pisarz”, a Rule nazywa dwóch (runner i `pause-measure.ps1`): zapisać, że `pause-measure.ps1`, gdy wróci, jest pozycją runnera albo bierze lock tą samą funkcją.
- **N5. AD-19 l. 990.** „Zamyka resztę DW-213”: DW-213 ma też `Stop-CouldNotRun` w sześciu wersjach, trzy powroty pozycji i selektory panelu w czterech miejscach. Pisać „zamyka część CDP wpisu DW-213”.
- **N6. AD-19 l. 987.** Tryb przeglądarkowy Vitest ma też dostawcę `preview`. Zakaz zostaje (`preview` nie biegnie bez nadzoru), ale uzasadnienie „wymaga Playwright albo WebdriverIO” jest nieścisłe.
- **N7. Pomiar ekranów (AD-21 l. 1065).** Metoda nie jest zapisana. Zapisać ograniczenie: bez odtwarzania, bez drugiego urządzenia, tylko odczyt strony aktywności konta. Inaczej pomiar nie biegnie bez nadzoru, a decyzja (b) mówi „użytkownik nic nie robi”.
- **N8. CI bez artefaktów.** Lista akcji z `release.yml` nie ma `actions/upload-artifact`, więc diagnostyka L3 (zrzut, log) jest tylko w logu joba. Zapisać decyzję: bez artefaktów albo nowa akcja na liście i w teście kształtu.
- **N9. Brak Edge.** AD-19 l. 995: brak `msedge.exe` to FAIL L3. `check-checks-module.ps1` l. 1286 daje wtedy `SKIP fetch-interceptor-live` w L4. Ujednolicić: w bramce brak Edge to FAIL.
- **N10. Proza STE.** Zdania z wieloma warunkami: AD-20 l. 1011 (definicja klasy `Desktop`: pięć warunków w jednym zdaniu), AD-21 l. 1060–1061 (wyzwalacz i przeglądarka: wyliczenie z nawiasami w jednym zdaniu), AD-18 l. 976 (sześć zdań o różnych podmiotach w jednym punkcie). Rozbić na listy. Innych wyraźnych naruszeń nie ma; strona bierna jest rzadka.

## Sprawdzone fakty, zgodne ze spine'em

- `tools/run-all-check-selftests.ps1`: reguła AST `[switch]$SelfTest`, edycje 5.1 i 7, `node --test` dla `tools/*.test.mjs` bez podfolderów (l. 7–21, 136); `check-checks-module.ps1` i `check-run-entries.ps1` nie mają `-SelfTest` i biegną osobno.
- `tools/MediaStation.Checks.psm1`: `Get-ForegroundLockState` (l. 318), `Wait-ForegroundLock` (l. 334; stan `own` porównuje z `$PID`), `Get-CdpJson` (l. 1114), `Start-FetchInterceptor` (l. 1179), ścieżka locka `%LOCALAPPDATA%\MediaStation\pause-measure\foreground.lock` (l. 53).
- `tools/netflix-probe-common.mjs`: `Cdp` na globalnym `WebSocket` (l. 149–232), `lockHolder` (l. 288); `netflix-dump-screens.mjs` importuje ten moduł.
- `tools/check-checks-module.ps1`: Edge `--headless=new` (l. 81, 1296) i okno WinForms (l. 885–897), przy `live_checks = false`.
- `tests/MediaStation.App.Tests`: 10 klas z `[Trait("Category", "Desktop")]`; każde `Assert.Skip*` stoi w klasie `Desktop`.
- `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj`: 102 linki `<Compile … Link=…>`, w tym `BrowserHost.Transport.cs` i `BrowserHost.TrustedKeys.cs`.
- `.github/workflows/release.yml`: `windows-latest`, `actions/checkout@v7`, `actions/setup-dotnet@v6`, `actions/setup-node@v7`, testy Core i web, `contents: write`; to dziś jedyny workflow.
- `global.json`: runner testów Microsoft.Testing.Platform; `--filter "Category!=Desktop"` już działa w `merge_checks`.
- `SHQueryUserNotificationState`: wartości 1–7 w AD-21 zgodne z dokumentacją Windows.
- DW-213, DW-347 i DW-381 są otwarte z właścicielem `initiative-headless-tests`, zgodnie z odniesieniami w AD-19 i AD-20. DW-368 (`node --test` w bramce) jest zamknięty od 2026-11-29 i działa w `run-all-check-selftests.ps1`.
