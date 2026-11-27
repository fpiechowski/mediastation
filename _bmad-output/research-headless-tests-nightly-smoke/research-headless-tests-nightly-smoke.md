---
title: 'technical research: testy bez pulpitu i nocne smoke testy adapterów'
type: 'technical'
topic: 'headless tests and nightly adapter smoke tests'
decision: 'Docelowa piramida testów i kolejność epik inicjatywy po MVP (TODO.md, punkty 3 i 4)'
source: 'native run (web) + codebase @ 37c4012'
status: complete
preset: 'standard'
validation: 'normal'
machine: 'UM760 (MEDIASTATION, płyta F7BSI, model EliteMini Series)'
created: '2026-11-27'
updated: '2026-11-27'
claims: {verified: 13, unverified: 3, overturned: 0}
---

# Badanie techniczne: testy bez pulpitu i nocne smoke testy adapterów

**Decyzja, której służy badanie:** jaką piramidę testów zbudować i w jakiej kolejności. Cel: chronić nowe drivery serwisów (najpierw HBO Max i Disney+) przed regresją bez pulpitu, bez wyświetlacza i bez ryzyka dla prawdziwego konta.

**Gdzie biegło:** UM760 (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`). Badanie tylko czytało kod i źródła w sieci. Nie uruchamiało aplikacji, Edge, checków ani Netflixa.

**Dowody:** twierdzenia o repozytorium cytują `ścieżka:linia` przy commicie `37c4012`. Twierdzenia zewnętrzne mają numer `[n]` z tabeli źródeł. Notatki w `digests/`.

## Streszczenie dla decyzji

**Rekomendacja:** pozostaw żywe E2E tylko dla tego, czego nie da się sprawdzić inaczej: DRM, foreground, wejścia z pilota i dźwięku. Pod nim zbuduj dwie nowe warstwy:

1. **Kontrakt strony w headless Edge.** Prawdziwy bundle i driver działają na nagranych fixture'ach w prawdziwym Chromium, bez pulpitu i bez konta. Ta warstwa może biec w GitHub Actions.
2. **Nocna sonda dryfu UI na UM760.** Sonda tylko czyta. Otwiera strony przeglądania na kopii profilu, nie odtwarza wideo i trzyma `foreground.lock`. Świeże zrzuty DOM idą do warstwy 1.

Te dwie warstwy dają pętlę: sonda wykrywa zmianę UI serwisu, a kontrakt w headless sprawdza driver.

**Trzy ustalenia, na których stoi rekomendacja:**

- **Ścieżka strony nie potrzebuje wejścia z systemu.** Produkt dostarcza D-pad, OK i Back do strony przez CDP `Runtime.evaluate` jako `CustomEvent` (`src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs:153-155`). Klawisze zaufane idą przez `Input.dispatchKeyEvent` (`BrowserHost.TrustedKeys.cs:12-36`). Foreground i `keybd_event` są potrzebne w checkach (`tools/MediaStation.Checks.psm1:184-202`) i na ścieżce natywnej, nie na ścieżce strony. Z tego powodu warstwa headless może przejąć dużą część pokrycia driverów.
- **Headless Edge już działa w repo bez DRM.** `tools/check-shell-long-title.ps1:232` i `tools/check-checks-module.ps1:78-80` startują Edge headless. Nowy headless ma ten sam kod co zwykły Chrome [1][2]. Obraz Windows w GitHub Actions ma Edge [41].
- **Sonda z prawdziwym kontem może biec tylko na UM760.** Netflix i Disney+ zabraniają w regulaminie dostępu „automated means” [28][31]. GitHub odradza self-hosted runnery w publicznych repo [24]. Odtwarzanie liczy się do limitu ekranów [30].

**Największe zastrzeżenie:** nie wiadomo, czy samo przeglądanie bez odtwarzania liczy się do limitu 2 ekranów. Pomoc Netflixa mówi tylko o urządzeniach, które „odtwarzają” [30]. Również każda automatyzacja konta jest wbrew literze regulaminu [28]. Produkt robi to już dziś. Nocna sonda zwiększa częstotliwość. To jest decyzja użytkownika (patrz „Otwarte pytania”).

## 1. Inwentarz: co dziś wymaga pulpitu i dlaczego

### 1.1 Testy jednostkowe

| Zestaw | Rozmiar | Wymaga pulpitu? | Dlaczego |
|---|---|---|---|
| `tests/MediaStation.Core.Tests` (xunit.v3, `FakeTimeProvider`) | ~2974 testów w 183 plikach | **nie** | Testuje Orchestrator, polityki, BrowserHost na fałszywych portach: `FakeLauncher`, `FakeProcess`, `FakeTransport` (`tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs:412,447,516`). `msedge` jest tu tylko napisem. |
| `tests/MediaStation.App.Tests` (net10.0-windows, WPF) | ~269 testów w 33 plikach | **częściowo tak** | Okna WPF na wątku STA (`OskWindowHarnessTests.cs:55`), prawdziwa pętla komunikatów (`WindowManagerProbeHarnessTests.cs:13-26`), prawdziwy Notepad z `SendInput` i hakiem `WH_KEYBOARD_LL` (`ForegroundTextSinkNotepadTests.cs:22-35,1284`). |
| `web/` (vitest 5 + jsdom) | ~1035 testów | **nie** | Drivery Netflixa biegną w jsdom na 15 fixture'ach DOM. 11 z nich to oczyszczone zrzuty, 4 są zrobione ręcznie, m.in. `limit.html` i `error.html`. `bundle.dom.test.ts:1-16` buduje prawdziwy bundle i wstrzykuje go do JSDOM. |

App.Tests nie mają kategorii „desktop”. Pomijają się w czasie biegu, gdy nie ma okna na pierwszym planie (`ForegroundTextSinkNotepadTests.cs:794-800`; `WindowManagerProbeHarnessTests.cs:24-26`). Bramka `dotnet test` nie liczy tych pominięć, więc może być zielona bez nich (DW-347, `deferred-work.md:3645`).

### 1.2 Checki `tools/check-*.ps1`

Grupy według tego, czego wymaga zwykły bieg (nie `-SelfTest`):

| Grupa | Checki | Pulpit, foreground, wejście | Edge na żywo | Konto Netflixa | Wyświetlacz, dźwięk, sprzęt |
|---|---|---|---|---|---|
| A. Netflix na żywo | `netflix-dpad`, `netflix-pause`, `netflix-playback`, `netflix-screens`, `osk-netflix` (web), `smoke`, `audio-tiles` | tak: `keybd_event`, `Set-Front`, zrzut ekranu `CopyFromScreen` (`MediaStation.Checks.psm1:184-262`); dpad używa też myszy i `inject-power` | tak, własny port kafelka (np. 9238, 9235, 9239, 9233) | **tak**: kopia `profiles\netflix`, `/watch`, odtwarzanie (np. `check-netflix-pause.ps1:17-19`, `check-smoke.ps1:27-55`) | smoke: bramka jakości ≥1080p (`check-smoke.ps1:30-32`); audio-tiles: domyślne urządzenie audio (`check-audio-tiles.ps1:1181`) |
| B. BrowserHost na żywo bez Netflixa | `browserhost-action`, `-reload`, `-e2e` (driver przykładowy); `-adopt`, `-errors`, `-reconnect`, `-restart`, `-tracer` (profil jednorazowy) | tak: klawisze, `Set-Front`, zrzuty ekranu | tak (9224, 9237) | nie | tracer: okno musi pokryć monitor (`check-browserhost-tracer.ps1:10`) |
| C. Natywne i Moonlight | `moonlight-host`, `moonlight-return`, `native-tracer`, `foreground-report`, `home-s10`, `osk-netflix` (foreground, moonlight-ui) | tak: `SendInput`, `SetForegroundWindow` | nie | nie | Moonlight i Sunshine na żywo, tryb monitora (`check-moonlight-host.ps1:11,830`); `home-s10` domyślnie wymaga, aby człowiek nacisnął Home (`check-home-s10.ps1:31`) |
| D. Instalacja i cykl życia | `install`, `update`, `supervise`, `hotfix-driver`, `release-package` | install, update, supervise: klawisze do powłoki; release-package: nie | hotfix: własny Edge z podstawioną stroną (`check-hotfix-driver.ps1:417-419`), nigdy prawdziwy Netflix | supervise tylko z `-Netflix`, bez odtwarzania | – |
| E. Bez pulpitu | `dpad-verdict`, `dpad-title-steps`, `dpad-login-step`, `watch-keys-prompt`, `run-entries`, `log-append`, `shell-long-title` (Edge headless), `netflix-preflight -NonInteractive` | nie | shell-long-title: headless | preflight czyta tylko log i procesy | – |

**Dlaczego grupy A–D wymagają pulpitu:**

- **SendInput i SetForegroundWindow.** Oba działają tylko w interaktywnej sesji z pulpitem. `SendInput` podlega UIPI, a blokada nie daje błędu [14]. `SetForegroundWindow` działa tylko wtedy, gdy proces spełnia jeden z warunków, i system może je odrzucić [15]. Architektura sama mówi, że „żadna metoda odblokowania nie jest pewna” (AD-5, `architecture-mediastation.md:169`).
- **Zrzuty ekranu.** `Save-Evidence` używa `CopyFromScreen` (`MediaStation.Checks.psm1:235`). Bez podłączonej sesji graficznej Windows może dać czarny obraz [17]. Przy zminimalizowanym oknie RDP automatyzacja UI też zawodzi [16].
- **Foreground lock.** `Wait-ForegroundLock` (`MediaStation.Checks.psm1:321-344`) czeka na plik `foreground.lock`. Domyślnie czeka do 240 min, a w smoke, install, supervise, update i hotfix do 30 min. Potem zwraca powód, a check kończy się jako could-not-run. Plik pisze tylko `pause-measure.ps1` (`:359-379`). Lock chroni foreground i jeden z 2 ekranów planu Netflixa.
- **Jedna sesja na żywej maszynie.** Checki zmieniają `apps.json` użytkownika i przywracają go w `finally`, albo używają własnego katalogu danych. Wiele z nich odmawia startu, gdy MediaStation już działa albo port CDP słucha (np. `check-browserhost-tracer.ps1:185-187`).
- **DRM i HDCP.** Żaden skrypt w `tools/` nie wspomina HDCP. Netflix 4K w Edge wymaga sprzętowego DRM i HDCP 2.2 [35][36]. Dlatego jakość odtwarzania (bramka smoke ≥1080p) zależy od prawdziwego wyświetlacza.

**Self-testy.** `tools/run-all-check-selftests.ps1` odkrywa około 24 checki z `[switch]$SelfTest` i uruchamia je w 5.1 i w 7 z `-NonInteractive` (`:46-59,107-117`). Nagłówek mówi, że żaden self-test nie startuje aplikacji, Edge ani Netflixa (`:14-15`). Są wyjątki:

- `check-checks-module.ps1` pokazuje okno WinForms, robi zrzut ekranu i startuje Edge headless (`:9,59-62,78-80`). Biegnie jako osobna bramka.
- `check-browserhost-cdp-reset` woła `SetTcpEntry`.
- `check-install` uruchamia prawdziwy `install.ps1` na złych paczkach.

### 1.3 Etap E2E (`fp-e2e`)

Skill nie nazywa żadnego checku. Reguły projektu (`_bmad/custom/fp-e2e.toml`, kontekst projektu) wymagają dla każdej historii UI, hosta, wejścia, dźwięku i wdrożenia „najsilniejszego dostępnego testu na prawdziwym procesie”: `dotnet publish`, start aplikacji, asercje logów JSONL, zrzuty ekranu i checki, które nazywa `verify` ticketu. Dlatego dziś prawie każdy ticket hosta albo drivera zajmuje żywą maszynę.

### 1.4 Kruche checki w deferred work

Otwarte DW z kruchymi lub czerwonymi krokami żywych checków: DW-126, DW-150, DW-156, DW-262 (dpad), DW-229 (screens krok 4), DW-230, DW-255 (pause), DW-252 (zawieszony renderer), DW-313/314/350/360 (OSK foreground), DW-344, DW-348 (App.Tests). Ważne dla tej inicjatywy:

- DW-213: trzy ręcznie pisane klienty CDP w `.mjs`. Jeden nie ma strażnika `Runtime.enable` ani locka.
- DW-86: prawdziwego ekranu `limit` nigdy nie zmierzono.
- DW-322: checki `browserhost-*` piszą `apps.json` użytkownika.

## 2. Opcje zastąpienia E2E zestawem bez pulpitu

| Opcja | Co pokrywa | Czego nie pokrywa | Koszt | Ryzyko |
|---|---|---|---|---|
| **Headless Edge przez CDP**, własny klient | Prawdziwy Chromium: layout, `getBoundingClientRect`, `elementFromPoint`, czego jsdom nie ma; prawdziwy bundle i driver; dostarczanie przez `Runtime.evaluate`. Od Chrome 132 `--headless` to nowy headless, ten sam kod co zwykła przeglądarka [1][2]. | Foreground, wejście z systemu, HDCP. DRM niepewny: ani Chromium, ani Edge nie mówią oficjalnie nic o EME w headless. Jeden pomiar (macOS, Chrome) nie znalazł różnicy headless/headed dla programowego Widevine [3]. Raport z 2018 r. pokazał błąd tylko w starym headless [4]. Stare źródło mówi, że headless nie emuluje widoczności jak zwykłe okno [42]. | Niski: repo już to robi (`check-shell-long-title.ps1:232`). | Fokus i `document.hasFocus` mogą się różnić. Łagodzi to `Emulation.setFocusEmulationEnabled` (eksperymentalne) [39]. |
| **Playwright** (kanał `msedge`) | Wygodne API, nagrywanie i odtwarzanie HAR (`routeFromHAR`) [10], snapshoty drzewa dostępności `toMatchAriaSnapshot` [11], trace viewer. Wersja 1.65 [12]. | To samo co wyżej. Domyślny headless Playwrighta to osobny „headless shell”, inny niż Edge [8]. `connectOverCDP` ma „significantly lower fidelity” [9]. | Średni: nowa zależność. | **AD-1 zabrania Playwrighta** (`architecture-mediastation.md:110`). Potrzebny ADR, nawet gdy Playwright jest tylko w testach. |
| **WebView2 bez okna / off-screen** | Powłoka MediaStation (`CoreWebView2ShellView`). Playwright łączy się z WebView2 przez CDP [5]. | Nie pokrywa serwisów, bo te biegną w zewnętrznym Edge (`BrowserLaunch.cs:20-23,186-189`). `IsVisible=false` zatrzymuje renderowanie i dławi stronę [6]. Hosting wizualny dalej wymaga okna rodzica [7]. | Średni. | Niska wartość dla adapterów. |
| **Wirtualny wyświetlacz** (IddCx, np. Virtual-Display-Driver) | Daje monitor bez kabla, rozdzielczość i EDID [18][19]. Pomaga zrzutom ekranu na maszynie bez monitora. | Sam nie daje sesji interaktywnej. Brak dowodu, że jakiś sterownik wirtualny daje HDCP albo że player DRM go akceptuje [18][19]. | Niski: instalacja sterownika. | Sterownik jądra w systemie użytkownika, podpisy. |
| **Sesja bez interakcji** (usługa, Task Scheduler „bez logowania”) | Testy bez UI: Core, web, self-testy. | Session 0 nie jest interaktywna [13]. Nie ma w niej `SendInput`, foregroundu ani zrzutów ekranu. | Niski. | Grupy A–D tam nie działają. |
| **Zadanie w zalogowanej sesji** (Task Scheduler „tylko gdy zalogowany”, autologon) | Wszystko, co dziś: foreground, zrzuty ekranu, Edge, DRM na prawdziwym wyświetlaczu. | Nic nie znika, ale maszyna jest zajęta. | Niski. | Kolizja z człowiekiem i z innymi sesjami. Rozwiązuje to lock (patrz sekcja 3). |
| **Windows Sandbox** | Czysta, jednorazowa maszyna wirtualna z vGPU i `LogonCommand` [20]. | Jedna instancja naraz. Brak oprogramowania hosta [20]. Brak dowodu na Edge w środku i na DRM. **ALDER ma Windows 11 Home, a Sandbox wymaga Pro** [20]. UM760 ma Pro. | Średni. | Nie testuje prawdziwej instalacji. |
| **Kontener Windows** | Nic z UI. | „Applications requiring a desktop” nie są wspierane [21]. | – | Odpada. |
| **GitHub Actions `windows-latest`** | Core, web, self-testy, headless Edge (Edge jest w obrazie [41]). Opiekunowie mówią, że sesja jest interaktywna, z zastrzeżeniem dla ARM [22][23]. | Konto serwisu, DRM, HDCP, Moonlight. Brak gwarancji w dokumentacji GitHub. | Koszt minut dla publicznego repo nie sprawdzony. | Sesja interaktywna już raz się zepsuła dla jednego typu runnera [22]. App.Tests „desktop” tylko jako eksperyment. |
| **Nagrane fixture'y DOM** | Dziś: 15 fixture'ów i proces zrzut, oczyszczenie, strażnik (`tools/netflix-dump-screens.mjs`, `web/scripts/sanitize-fixture.mjs:1-5`). CDP ma `Page.captureSnapshot` (MHTML z iframe i shadow DOM, eksperymentalne) [37]. | Dynamikę: timery, odliczanie, reakcję serwisu na klawisze. | Niski. | Fixture'y się starzeją: daty zrzutów to 2026-10-31. |
| **Fałszywy Core / host** | Już istnieją porty (`src/MediaStation.Core/Ports/Ports.cs:17-188`), szwy App (`IBrowserProcessLauncher`, `ICdpTransport`, `IWindowApi`) i `TimeProvider`. Konstruktor `BrowserHost` przyjmuje wszystkie zależności (`BrowserHost.cs:121-140`). | Prawdziwe okna, prawdziwy Edge. | Niski. | AD-13 odrzuca hak testowy w hoście (`architecture-mediastation.md:656`). Fałszywki muszą zostać po stronie testów. |

**Wniosek dla sekcji 2.** Najlepszy stosunek pokrycia do kosztu daje **headless Edge z własnym, jednym klientem CDP** plus fixture'y. Ta opcja mieści się w AD-1 i AD-13, bo check ma własną przeglądarkę, port, profil i przechwytywanie `Fetch` (`architecture-mediastation.md:643-656`). Przy okazji zamyka DW-213. Playwright daje wygodę (HAR, aria snapshot), ale wymaga zmiany AD-1. Proponuję go tylko jako opcję w ADR, nie jako domyślny wybór.

## 3. Nocne smoke testy adapterów

### 3.1 Gdzie mogą biec

| Miejsce | Za | Przeciw | Werdykt |
|---|---|---|---|
| **UM760**, zadanie w zalogowanej sesji | Prawdziwy profil, prawdziwy wyświetlacz z HDCP, ten sam sprzęt co odbiór. | Maszyna jest wtedy zajęta. Zasada AGENTS.md: jedna sesja naraz. | **Tak**: jedyne miejsce dla sondy z kontem. |
| **ALDER** | Maszyna deweloperska, bez użytkownika TV. | Windows 11 Home: brak Sandboxa [20]. Inny sprzęt niż cel. Musiałby mieć drugą kopię zalogowanego profilu. | Opcjonalnie dla warstw bez konta. |
| **GitHub Actions, runner hostowany** | Za darmo dla kodu, czysty, nie zajmuje UM760. Sekrety nie trafiają do forków [26]. `schedule` biegnie na gałęzi domyślnej [27]. | Logowanie do serwisu z centrum danych to „automated means” [28][31] i ryzyko wykrycia bota [34]. Nocny `schedule` wyłącza się po 60 dniach bez aktywności w publicznym repo [25]. | **Tak** dla warstw bez konta. **Nie** dla sond z kontem. |
| **Self-hosted runner na UM760** | GitHub uruchamia nocny bieg na maszynie z kontem. | „Self-hosted runners should almost never be used for public repositories” [24]. Każdy PR z forka może wykonać kod na maszynie z profilem Netflixa. | **Nie.** |

### 3.2 Jak wykryć zmianę UI bez ryzyka dla konta

Społeczność rozszerzeń do Netflixa wykrywa zmiany dopiero ze zgłoszeń użytkowników i łata klasy CSS ręcznie [33]. Nie ma publicznych wzorców kanarków CI dla serwisów streamingowych. To jest brak dowodu, nie dowód, że się nie da. Proponowany wzorzec:

1. **Sonda tylko do odczytu.** Otwiera strony przeglądania, wyszukiwania i modal tytułu na kopii profilu. Nie otwiera `/watch`. Powód: odtwarzanie liczy się do limitu ekranów, a po zatrzymaniu blokada może trwać 5–10 min [30]. Odliczanie na końcu odcinka startuje kolejny odcinek (pamięć projektu). Bez `/watch` sonda omija oba ryzyka.
2. **Zrzut i oczyszczenie.** Sonda używa istniejącego procesu (`netflix-dump-screens.mjs`, `sanitize-fixture.mjs`). Surowy zrzut zostaje poza repo, jak dziś.
3. **Trzy sygnały dryfu:**
   - testy driverów (vitest i nowy kontrakt headless) na świeżym zrzucie;
   - różnica struktury względem fixture'u w repo, np. drzewo dostępności albo lista selektorów z `manifest.json` drivera (AD-6, `architecture-mediastation.md:220`);
   - stan ekranu z PageRuntime (`screen`, w tym `limit` i `error`).
4. **Wynik.** Raport i powiadomienie. Sonda nie robi commitów. Odświeżenie fixture'u robi ticket.
5. **Zasady konta:**
   - sonda pisze `foreground.lock` jak `pause-measure.ps1` (`MediaStation.Checks.psm1:359-379`), więc żywe checki czekają, a nie kolidują;
   - sonda biegnie w nocnym oknie i najpierw sprawdza, czy MediaStation nie działa (`pause-measure.ps1:592-593` robi to samo);
   - ekran `limit` albo komunikat „konto w użyciu” [30] przerywa sondę i daje wynik could-not-run, nie FAIL;
   - nie więcej niż jeden bieg na noc i na serwis;
   - nie loguje się na nowo: używa kopii zalogowanego profilu.
6. **HBO Max i Disney+.** Disney+ ma ten sam zakaz automatyzacji [31] i limit strumieni zależny od planu, bez liczb [31]. Dla Max mam tylko streszczenie wyszukiwarki: 2 strumienie w planie Standard [32]. Klauzuli Max nie zweryfikowałem. Każdy nowy driver dostaje od pierwszego dnia: fixture'y, kontrakt headless i wpis sondy.

## 4. Wnioski z połączenia wymiarów

- **Foreground to koszt checków, nie produktu na ścieżce strony.** Produkt dostarcza wejście do strony przez CDP. Checki dodają `keybd_event`, `Set-Front` i `CopyFromScreen`, bo wchodzą przez powłokę jak pilot. Gdy test zaczyna od CDP zamiast od powłoki, foreground przestaje być potrzebny. Dzięki temu warstwa headless jest wykonalna bez zmiany produktu.
- **Fixture'y łączą wykrywanie dryfu i ochronę przed regresją.** Dziś fixture'y odświeża się ręcznie i rzadko. Sonda na żywo i kontrakt w headless czytają te same fixture'y. Sonda je odświeża, kontrakt je sprawdza.
- **Rozdział miejsc wynika z konta, nie z techniki.** GitHub Actions technicznie uruchomi Edge [22][41], ale regulamin [28], ryzyko bota [34] i bezpieczeństwo publicznego repo [24] wykluczają konto poza UM760. Dlatego warstwy z kontem i bez konta muszą być rozdzielone już w nazwach checków i w bramkach.

## 5. Rekomendacja

### 5.1 Docelowa piramida (od dołu)

| Warstwa | Co | Gdzie | Pulpit | Konto | Status |
|---|---|---|---|---|---|
| L0 | Strażnicy źródeł i zakazane symbole (`BannedSymbols.txt`, testy czytające źródła) | CI + lokalnie | nie | nie | jest |
| L1 | Core.Tests na fałszywych portach | CI + lokalnie | nie | nie | jest |
| L2 | Web: drivery i runtime w jsdom na fixture'ach | CI + lokalnie | nie | nie | jest |
| L3 | **Kontrakt strony w headless Edge**: prawdziwy bundle i driver, fixture'y podane przez `Fetch`, dostarczanie jak w hoście | CI (`windows-latest`) + lokalnie | nie | nie | **nowa** |
| L4 | Self-testy checków (`run-all-check-selftests.ps1`) | CI + lokalnie | nie (z wyjątkami z 1.2) | nie | jest; do sprawdzenia w CI |
| L5 | App.Tests z cechą `Desktop` (WPF, Notepad, SendInput) | UM760 / ALDER; w CI tylko jako eksperyment [22][23] | tak | nie | podział **nowy** |
| L6 | **Nocna sonda dryfu**: tylko odczyt, bez `/watch`, z lockiem | UM760, Task Scheduler w zalogowanej sesji | tak | tak, bez odtwarzania | **nowa** |
| L7 | Żywe checki: foreground, wejście z pilota, DRM, dźwięk, Moonlight | UM760, per ticket tylko dla tych powierzchni | tak | tak | jest; **zawęzić** |
| L8 | Odbiór użytkownika (`fp-acceptance`) | UM760 | tak | tak | jest |

### 5.2 Kandydaci na epiki (kolejność)

1. **epic-ci-bez-pulpitu.** Cecha `Desktop` w App.Tests i liczenie pominięć (zamyka DW-347). Workflow GitHub Actions na `windows-latest`: `dotnet test` bez `Desktop`, `npm run contracts`, `typecheck`, `test`, self-testy.
   - *Done when (propozycja):* każdy push na `master` i każdy PR uruchamia L0–L2 i L4 w GitHub Actions bez pulpitu i bez konta, a bieg jest zielony; `merge_checks` odwołuje się do tego samego zestawu; App.Tests `Desktop` biegną osobno na UM760, a raport liczy ich pominięcia.
2. **epic-kontrakt-strony-headless.** Jeden wspólny klient CDP dla checków i sond (zamyka DW-213). Harness L3 w headless Edge. Kontrakt Netflixa na istniejących fixture'ach. Zapis MHTML/DOM jako format fixture'u.
   - *Done when:* kontrakt drivera Netflixa biegnie w headless Edge w CI i na UM760 bez foregroundu; celowo zmieniony selektor w fixture'ze zmienia wynik na czerwony; żaden check nie ma już własnego klienta CDP w `.mjs`.
3. **epic-nocna-sonda-dryfu.** Zadanie na UM760 w zalogowanej sesji. Pisze lock, czyta strony przeglądania, oczyszcza zrzut, uruchamia L2 i L3 na zrzucie, robi raport i powiadomienie.
   - *Done when:* sonda biegnie 7 nocy z rzędu bez nadzoru; nie widzi ekranu `limit` ani komunikatu „konto w użyciu”; nie koliduje z żywą sesją (lock); celowo zepsuty driver daje czerwony raport następnego ranka.
4. **epic-przyciecie-zywego-e2e.** Mapa powierzchni na warstwy w `fp-e2e.toml`. Ticket, który zmienia tylko driver albo runtime strony, przechodzi E2E na L2 i L3 bez żywej maszyny. Żywe checki tylko dla foregroundu, wejścia natywnego, DRM, dźwięku i Moonlighta.
   - *Done when:* ticket tylko z drivera dostaje werdykt E2E bez zajęcia UM760; czas żywego E2E na epikę spada (pomiar w `build_metrics.py`).

Po epice 2 nowe drivery (HBO Max, Disney+) mogą już mieć L2 i L3 od pierwszego ticketu. Epika 3 dodaje je do sondy.

### 5.3 Proponowane ADR-y (do decyzji; nie zapisane)

- **ADR-A: harness testów w headless Edge.** Rozszerza AD-13: check i sonda mogą startować Edge z `--headless` na własnym porcie i profilu. AD-1 dalej obowiązuje produkt: lista flag hosta się nie zmienia. Playwright zostaje zakazany, chyba że ADR jawnie dopuści go tylko w `tests/` lub `tools/` (opcja z kosztem: nowa zależność, inny headless [8]).
- **ADR-B: konto serwisu tylko na UM760, tylko do odczytu w nocy.** Runner hostowany nigdy nie dotyka konta. Żadnego self-hosted runnera dla publicznego repo [24]. Sonda nie otwiera `/watch` i pisze `foreground.lock`.
- **ADR-C: cecha `Desktop` i podział bramek.** Testy wymagające interaktywnej sesji mają jawną cechę i osobną bramkę z liczeniem pominięć.

## 6. Otwarte pytania

1. **Czy przeglądanie bez odtwarzania liczy się do limitu 2 ekranów?** Źródła mówią tylko o odtwarzaniu [29][30]. Odpowiedź: jeden pomiar na UM760 w czasie budowy epiki 3, gdy nikt nie ogląda, z odczytem strony konta. To ryzyko dla konta: decyzja użytkownika.
2. **Regulamin.** Netflix §1.8(iv) [28] i Disney+ §3(c)(viii) [31] zabraniają automatyzacji. Produkt już automatyzuje konto użytkownika, a nocna sonda zwiększa częstotliwość. Czy użytkownik akceptuje to ryzyko? Decyzja użytkownika.
3. **DRM w headless Edge (PlayReady, Widevine).** Brak oficjalnego źródła [1][3]. Rekomendowana piramida tego nie wymaga. Pomiar `requestMediaKeySystemAccess` na UM760 może zrobić późniejszy ticket.
4. **Sesja interaktywna na `windows-latest`.** Opiekunowie mówią „tak” [22][23], ale GitHub nie daje gwarancji. Epika 1 powinna to zmierzyć, zanim przeniesie App.Tests `Desktop` do CI.
5. **Konta HBO Max i Disney+.** Czy użytkownik je ma i jakie są limity planu? Dla Disney+ brak liczb [31]. Dla Max mam tylko streszczenie [32].
6. **Czy przeglądanie bez odtwarzania odpala zwiastuny (billboard) i czy to liczy się jako strumień?** Nie znalazłem źródła. Pomiar razem z pytaniem 1.
7. **Koszt minut GitHub Actions dla publicznego repo.** Nie sprawdzony w tym biegu.

## Tabela źródeł

| n | Twierdzenie | Wydawca | Data publ. | Dostęp | Pewność |
|---|---|---|---|---|---|
| [1] | Nowy headless ma ten sam kod co Chrome; od 132 domyślny | [Chrome for Developers](https://developer.chrome.com/docs/chromium/headless) | bez daty | 2026-11-27 | wysoka (dla DRM niska) |
| [2] | `--headless=new` zbędne od Chrome 132; flagi throttlingu i autoplay | [GoogleChrome/chrome-launcher](https://raw.githubusercontent.com/GoogleChrome/chrome-launcher/HEAD/docs/chrome-flags-for-tools.md) | bez daty | 2026-11-27 | wysoka |
| [3] | Programowy Widevine działa w headless i headed tak samo (jeden pomiar) | [BotBrowser](https://botbrowser.io/en/blog/widevine-cdm-availability-in-automated-browsers/) | 2026-11 | 2026-11-27 | średnia |
| [4] | Widevine zawodził w starym headless (2018) | [Puppeteer #2529](https://github.com/GoogleChrome/puppeteer/issues/2529) | 2018-05 | 2026-11-27 | niska dla dziś |
| [5] | Playwright łączy się z WebView2 przez CDP | [Playwright](https://playwright.dev/docs/webview2) | bez daty | 2026-11-27 | wysoka |
| [6] | `IsVisible=false` zatrzymuje renderowanie i dławi stronę | [Microsoft Learn](https://learn.microsoft.com/en-us/dotnet/api/microsoft.web.webview2.core.corewebview2controller.isvisible) | 2026-11 | 2026-11-27 | wysoka |
| [7] | Hosting wizualny WebView2 wymaga okna rodzica | [Microsoft Learn](https://learn.microsoft.com/en-us/dotnet/api/microsoft.web.webview2.core.corewebview2compositioncontroller) | bez daty | 2026-11-27 | średnia |
| [8] | Domyślny headless Playwrighta to osobny headless shell | [Playwright](https://playwright.dev/docs/browsers) | bez daty | 2026-11-27 | wysoka |
| [9] | `connectOverCDP` ma niższą wierność | [Playwright](https://playwright.dev/docs/api/class-browsertype) | bez daty | 2026-11-27 | wysoka |
| [10] | Nagrywanie i odtwarzanie HAR (`routeFromHAR`) | [Playwright](https://playwright.dev/docs/mock) | bez daty | 2026-11-27 | wysoka |
| [11] | `toMatchAriaSnapshot`: częściowe dopasowanie drzewa dostępności | [Playwright](https://playwright.dev/docs/aria-snapshots) | bez daty | 2026-11-27 | wysoka |
| [12] | Playwright 1.65, Chromium 158, Edge 156 | [Playwright](https://playwright.dev/docs/release-notes) | bez daty | 2026-11-27 | średnia |
| [13] | Session 0 nie jest interaktywna | [Microsoft](https://learn.microsoft.com/en-us/previous-versions/windows/hardware/design/dn653293(v=vs.85)) | bez daty | 2026-11-27 | wysoka |
| [14] | `SendInput` podlega UIPI bez błędu | [Microsoft Learn](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput) | 2025-07 | 2026-11-27 | wysoka |
| [15] | Warunki `SetForegroundWindow` | [Microsoft Learn](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-setforegroundwindow) | bez daty | 2026-11-27 | wysoka |
| [16] | Zminimalizowane RDP psuje automatyzację UI | [UiPath](https://docs.uipath.com/robot/standalone/2024.10/admin-guide/executing-automations-in-minimized-rdp-windows) | bez daty | 2026-11-27 | średnia |
| [17] | Bez podłączonej sesji grafika może się wyłączyć | [Symflower](https://symflower.com/en/company/blog/2023/intellij-testing-on-windows/) | 2023 | 2026-11-27 | średnia |
| [18] | IddCx: monitory wirtualne, wywołania OPM | [Microsoft Learn](https://learn.microsoft.com/en-us/windows-hardware/drivers/display/indirect-display-driver-model-overview) | bez daty | 2026-11-27 | średnia |
| [19] | Virtual-Display-Driver: MIT, IddCx, bez wzmianki o HDCP | [VirtualDrivers](https://github.com/VirtualDrivers/Virtual-Display-Driver) | bez daty | 2026-11-27 | wysoka |
| [20] | Windows Sandbox: jedna instancja, vGPU, wymaga Pro | [Microsoft Learn](https://learn.microsoft.com/en-us/windows/security/application-security/application-isolation/windows-sandbox/) | 2026-10 | 2026-11-27 | wysoka |
| [21] | Kontenery Windows bez aplikacji z pulpitem | [Microsoft Learn](https://learn.microsoft.com/en-us/virtualization/windowscontainers/quick-start/lift-shift-to-containers) | bez daty | 2026-11-27 | wysoka |
| [22] | Runnery Windows w trybie interaktywnym; naprawa 2023 | [actions/runner-images #7227](https://github.com/actions/runner-images/issues/7227) | 2023-06 | 2026-11-27 | wysoka |
| [23] | Sesja interaktywna na ARM, `SetForegroundWindow` zawodzi | [actions/runner-images #14049](https://github.com/actions/runner-images/issues/14049) | 2026-08 | 2026-11-27 | wysoka |
| [24] | Self-hosted runnery prawie nigdy dla publicznych repo | [GitHub Docs](https://docs.github.com/en/actions/reference/security/secure-use) | bez daty | 2026-11-27 | wysoka |
| [25] | `schedule` wyłączony po 60 dniach bez aktywności | [GitHub Docs](https://docs.github.com/en/actions/how-tos/manage-workflow-runs/disable-and-enable-workflows) | bez daty | 2026-11-27 | wysoka |
| [26] | Sekrety nie trafiają do biegów z forków | [GitHub Docs](https://docs.github.com/en/actions/security-for-github-actions/security-guides/using-secrets-in-github-actions) | bez daty | 2026-11-27 | wysoka |
| [27] | `schedule` biegnie na gałęzi domyślnej | [GitHub Docs](https://docs.github.com/en/actions/reference/workflows-and-actions/events-that-trigger-workflows) | bez daty | 2026-11-27 | wysoka |
| [28] | Regulamin Netflixa §1.8(iv): zakaz „automated means” | [Netflix](https://help.netflix.com/legal/termsofuse) | 2026-04-10 | 2026-11-27 | wysoka |
| [29] | Plany Netflixa: 1 / 2 / 4 urządzenia | [Netflix](https://help.netflix.com/en/node/24926) | bez daty | 2026-11-27 | wysoka |
| [30] | „Konto w użyciu” przy limicie urządzeń, które odtwarzają; 5–10 min | [Netflix](https://help.netflix.com/en/node/29) | bez daty | 2026-11-27 | wysoka |
| [31] | Disney+ §3(c)(viii) zakaz automatyzacji; §4(c) limity według planu | [Disney](https://www.disneyplus.com/welcome/subscriber-agreement) | 2025-10-17 | 2026-11-27 | wysoka |
| [32] | Max US: 2 strumienie w Standard (streszczenie) | [WBD](https://help.hbomax.com/us/Answer/Detail/000002507) | bez daty | 2026-11-27 | niska |
| [33] | Rozszerzenia łatają zmiany klas Netflixa ręcznie | [netflix-dual-subs](https://github.com/DeeFrancois/netflix-dual-subs) | bez daty | 2026-11-27 | wysoka |
| [34] | Monitoring z logowaniem: konto testowe, ryzyko wykrycia bota | [Datadog](https://docs.datadoghq.com/synthetics/browser_tests/app-that-requires-login/) | bez daty | 2026-11-27 | średnia |
| [35] | Netflix w Edge na Windows do 2160p na spełniającym wymagania sprzęcie | [Netflix](https://help.netflix.com/en/node/23742) | bez daty | 2026-11-27 | wysoka |
| [36] | Sprzętowy DRM wymusza HDCP | [Microsoft Learn](https://learn.microsoft.com/windows/uwp/audio-video-camera/hardware-drm) | bez daty | 2026-11-27 | średnia |
| [37] | `Page.captureSnapshot` (MHTML) eksperymentalne | [ChromeDevTools/devtools-protocol](https://raw.githubusercontent.com/ChromeDevTools/devtools-protocol/master/pdl/domains/Page.pdl) | bez daty | 2026-11-27 | wysoka |
| [38] | Dławienie timerów w kartach w tle; brak rAF | [Chrome for Developers](https://developer.chrome.com/blog/background_tabs) | bez daty | 2026-11-27 | średnia |
| [39] | `Emulation.setFocusEmulationEnabled` symuluje fokus | [CDP](https://chromedevtools.github.io/devtools-protocol/tot/Emulation) | bez daty | 2026-11-27 | średnia |
| [40] | WebView2 w Teams obsługuje Widevine | [microsoft/live-share-sdk #14](https://github.com/microsoft/live-share-sdk/issues/14) | bez daty | 2026-11-27 | średnia |
| [41] | Obraz Windows Server 2025 runnera ma Edge i EdgeDriver | [GitHub (lustro release notes)](https://newreleases.io/project/github/actions/runner-images/release/win25%2F20260628.181) | 2026 | 2026-11-27 | średnia |
| [42] | Stary headless udawał widoczność kart | [Chromium devtools-dev](https://groups.google.com/a/chromium.org/g/devtools-dev/c/vAV3alb3QZ4) | 2023-09-27 | 2026-11-27 | średnia |

Źródła [38] i [40] wspierają tło sekcji 2. Dławienie stron w tle [38] dotyczy okna off-screen. DRM w WebView2 [40] nie zmienia rekomendacji, bo WebView2 hostuje tylko powłokę.

## Mapa świeżości

Daty obliczył `recon_kit.py staleness`. Okna w miesiącach: wersje 1, możliwości 6, ekosystem 6, regulaminy 6, limity 6, bezpieczeństwo 12, krajobraz 12, wzorce 24. Strony bez daty mają datę dostępu.

| Twierdzenie | Klasa | Sprawdź ponownie |
|---|---|---|
| [41] Edge w obrazie runnera Windows 2025 | wersje | **już nieświeże** (lustro z 2026-06): sprawdź w epice 1 |
| [1] nowy headless od Chrome 132 | wersje | 2026-12-01 |
| [12] Playwright 1.65 / Edge 156 | wersje | 2026-12-01 |
| [22][23] sesja interaktywna na runnerach Windows | ekosystem | 2027-02-01 |
| [3] DRM w headless Edge | możliwości | 2027-05-01 |
| [28][31] zakaz automatyzacji w regulaminach | regulaminy | 2027-05-01 |
| [29][30][32] limity ekranów | limity | 2027-05-01 |
| [20] edycje z Windows Sandbox | krajobraz | 2027-10-01 |
| [24][25][26] zasady GitHub Actions | bezpieczeństwo | 2027-11-01 |
| [33] dryf wykrywany ze zgłoszeń | wzorce | 2028-11-01 |

Najwcześniej: [41] teraz, potem [1] i [12] 2026-12-01. Przed startem epiki 2 sprawdź wersje Edge i Playwrighta. Odświeżenie robi tryb Refresh tego skilla.
