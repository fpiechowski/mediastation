# Przegląd zgodności z rzeczywistością: aktualizacja spine'u dla initiative-headless-tests (AD-1, AD-13, AD-18–AD-21, Stack, Structural Seed, Deferred)

Data: 2026-12-02. Recenzent: niezależny (soczewka „reality check”: czy każda decyzja ma potwierdzenie w sieci albo w repo, a nie tylko w wiedzy modelu). Maszyna: ALDER (`ALDER`, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`, Windows 11 Home 10.0.26300).

Zakres w `architecture-mediastation.md`: L113 (AD-1, „Zakazane”), L695, L702, L705 (AD-13), L953–L1089 (AD-18–AD-21), L1134–L1135 (Stack), L1156–L1165 (Structural Seed), L1200–L1215 (tabela zakresu), L1236–L1247 (Deferred i otwarte pytania). Dziennik dowodów: ostatnie wpisy `.memlog.md` z 2026-12-02 (L351–L379).

Uruchomione: tylko odczyt plików, `gh repo view`, `gh run list`, odczyt `FileVersion` pliku `msedge.exe`, `Get-Process`/`Get-Service` (Sunshine, Apollo), `powercfg /query` (odczyt) i polecenie identyfikacji maszyny. Bez aplikacji, bez Edge, bez testów i bez `tools/check-*`.

Skala: **potwierdzone** (źródło albo repo mówi to wprost), **częściowo** (źródło mówi mniej albo inaczej rozkłada akcenty), **nieaktualne** (było prawdą, dziś nie jest), **niepotwierdzone** (brak dowodu, a decyzja na tym stoi), **sprzeczne** (źródło albo maszyna mówi inaczej).

## Werdykt

Większość decyzji ma pokrycie w sieci albo w repo: obraz `windows-latest`, Edge w obrazie, darmowe runnery dla repo publicznego, globalny `WebSocket` w Node 24, metody CDP, `--filter` xUnit v3 w trybie MTP, wartości `SHQueryUserNotificationState`, typ logowania zadania i fakty repo (10 klas `Desktop`, 102 linki, `node --test`, lista akcji `release.yml`).

Ustaleń krytycznych nie ma. Jest jedno wysokie, siedem średnich i dziewięć niskich.

- **Wysokie (H1):** lista zajętości z „procesami streamu hosta gier” jest sprzeczna z ALDER. `sunshine.exe` działa tam stale (usługa `sunshinesvc`), także bez streamu. Reguła w tym brzmieniu daje `busy` co noc, więc sonda nigdy nie biegnie.
- **Średnie:** (M1) wiersz Stack z Edge 151 jest nieaktualny (obraz z 2026-11-24 ma Edge 158.0.4370.33); (M2) domyślny `vitest.config.ts` złapie pliki `*.edge.test.ts`, więc `npm test` uruchomi Edge; (M3) domyślne wartości Vitest (pliki równolegle, limity czasu) nie pasują do jednego Edge na stałym porcie; (M4) powód odrzucenia trybu przeglądarkowego Vitest jest niepełny (jest dostawca `preview`); (M5) sposób liczenia `desktopExcluded` i bramka `skipped=0` nie są sprawdzone; (M6) „żadne żądanie nie wychodzi z przeglądarki” mówi więcej, niż daje `Fetch` na karcie; (M7) warunki nocy na ALDER (ekran wyłączony po 10 min, możliwa blokada sesji) nie są zmierzone.

Poprawki to zmiany tekstu, jedno doprecyzowanie sygnału `process` w AD-21 i kilka punktów do epiki bramki i epiki runnera. Żadna decyzja ADR-A, ADR-B ani ADR-C nie upada.

## A. Ustalenia

### H1. Sygnał `process`: „procesy streamu hosta gier” jako proces z listy (AD-21, L1044; memlog L374, L376)

- **Twierdzenie:** maszyna jest zajęta, gdy działa proces z listy zajętości: co najmniej `MediaStation.exe`, Moonlight i procesy streamu hosta gier.
- **Status:** sprzeczne z maszyną agenta.
- **Dowód:** na ALDER (2026-12-02, bez streamu): `sunshine.exe` (pid 12896, sesja 1) i `sunshinesvc` (sesja 0) działają, usługa `ApolloService` jest zainstalowana. Dokumentacja Sunshine: instalator Windows uruchamia Sunshine zawsze przez usługę (od v0.20.0), domyślnie w trybie usługi ([changelog v0.21.0](https://sunshinestream.readthedocs.io/en/v0.21.0/about/changelog.html), [setup](https://sunshinestream.readthedocs.io/en/latest/about/setup.html)). Proces hosta istnieje więc cały czas, a nie tylko w czasie streamu.
- **Skutek:** reguła „sygnał, którego nie da się odczytać, daje `busy`” razem z obecnością `sunshine.exe` daje `could-not-run` każdej nocy. Sonda (R6) nigdy nie biegnie, a raport wygląda jak poprawna odmowa.
- **Poprawka:** w AD-21 zmienić punkt `process` na „trwa sesja streamu” zamiast „działa proces hosta”. Źródło sesji (proces gry uruchomiony przez hosta, log albo API Sunshine/Apollo o połączonym kliencie) ustala pomiar na ALDER w epice runnera, ten sam co w otwartym pytaniu o pad (L1246). Do tego pomiaru lista zajętości nie zawiera `sunshine.exe`, `sunshinesvc.exe` ani procesów Apollo. Dopisać do otwartego pytania L1246.

### M1. Edge w obrazie runnera: „151.0.4129 w obrazie 2026-08” (Stack L1135; AD-20 L1031; memlog L353)

- **Twierdzenie:** `windows-latest` = Windows Server 2025 (obraz `win25`) z Edge 151.0.4129; Edge runnera ma inną wersję niż Edge na maszynie agenta.
- **Status:** obraz i Edge w obrazie potwierdzone; wersja nieaktualna.
- **Dowód:** README obrazu ([Windows2025-Readme.md](https://raw.githubusercontent.com/actions/runner-images/main/images/windows/Windows2025-Readme.md)): „Image Version: 20261124.341.2”, „OS Version: 10.0.26100 Build 33828”, „Microsoft Edge 158.0.4370.33”, „Microsoft Edge Driver 158.0.4370.33”. Tabela etykiet ([actions/runner-images](https://github.com/actions/runner-images)): `windows-latest`, `windows-2025`, `windows-2025-vs2026` to ten sam obraz. ALDER: `msedge.exe` `FileVersion` 158.0.4370.45. UM760: sonda `probes/fetch-interceptor-probe.mjs` L6 (2026-11-25) biegła na Edge 158.0.4370.33. Wpis memlog wziął wersję z mirrora z sierpnia (digest `d2-sessions-r1-1.md` L25), a nie z bieżącego README.
- **Poprawka:** wiersz Stack: „Windows Server 2025 (obraz `win25`), Edge z obrazu (158.0.4370.33 w obrazie 20261124.341.2)” albo bez numeru: „wersja z README obrazu; bramka ją loguje”. W AD-20 L1031 zdanie „ma inną wersję” zmienić na „może mieć inną wersję”. Poprawić wpis `version` w memlogu.

### M2. „`npm test` zostaje bez przeglądarki” przy plikach `*.edge.test.ts` (AD-19 L1000; Seed L1156; tabela L1211)

- **Twierdzenie:** L3 to osobny skrypt `npm run test:edge` z własną konfiguracją i plikami `*.edge.test.ts`; `npm test` zostaje bez przeglądarki.
- **Status:** sprzeczne z istniejącym projektem (warunek nie jest zapisany).
- **Dowód:** `web/vitest.config.ts`: `include: ['shell/src/**/*.test.{ts,tsx}', 'page/**/*.test.ts']`. Plik `page/drivers/netflix/browse.edge.test.ts` pasuje do `page/**/*.test.ts`, bo `*` obejmuje `browse.edge`. Osobny plik konfiguracji jest możliwy: `vitest run -c, --config <path>` ([Vitest CLI](https://vitest.dev/guide/cli)).
- **Poprawka:** w AD-19 dopisać: „`vitest.config.ts` wyklucza `**/*.edge.test.ts` (`exclude: [...configDefaults.exclude, '**/*.edge.test.ts']`), a test L0 pilnuje, że `npm test` nie zbiera tych plików”.

### M3. Domyślne wartości Vitest a jeden Edge na porcie spoza `apps.json` (AD-19 L995, L1000)

- **Twierdzenie:** L3 uruchamia `msedge.exe --headless=new` na profilu tymczasowym i porcie spoza `apps.json`, w Vitest.
- **Status:** niepotwierdzone (spine nie mówi, ile przeglądarek i jak długo czeka).
- **Dowód:** Vitest uruchamia pliki testów równolegle domyślnie (`fileParallelism: true`, [docs](https://vitest.dev/config/fileparallelism)); `hookTimeout` domyślnie 10 000 ms w Node ([docs](https://vitest.dev/config/hooktimeout)); domyślny `testTimeout` to 5 000 ms. Kilka plików L3, każdy z własnym Edge na tym samym porcie, da kolizję portu i profilu. Zimny start Edge na runnerze może przekroczyć 10 s: `check-checks-module.ps1` L1305 czeka do 20 s.
- **Poprawka:** w AD-19 albo w epice L3: jeden Edge na bieg (`globalSetup`) albo `fileParallelism: false`, albo port i profil na plik; jawne `testTimeout` i `hookTimeout` w `vitest.edge.config.ts`.

### M4. Powód odrzucenia trybu przeglądarkowego Vitest (AD-19 L987; memlog L363)

- **Twierdzenie:** tryb `browser` Vitest „wymaga dostawcy Playwright albo WebdriverIO”.
- **Status:** częściowo (niepełne).
- **Dowód:** od Vitest 4 są trzy dostawcy w osobnych pakietach: `@vitest/browser-playwright`, `@vitest/browser-webdriverio`, `@vitest/browser-preview`. Dokumentacja 5.1.2 ([preview](https://vitest.dev/config/browser/preview)): `preview` nie wymaga Playwrighta ani WebdriverIO, ale „does not support headless mode; the browser window will always be visible”, otwiera domyślną przeglądarkę i „does not support CDP”. Najnowsza wersja to 5.1.2; repo przypina 5.0.5 ([registry](https://registry.npmjs.org/vitest/latest)); `peerDependenciesMeta` wymienia wszystkich trzech dostawców jako opcjonalnych.
- **Poprawka:** zdanie odrzucenia: „tryb `browser` Vitest: dostawcy `playwright` i `webdriverio` to zakazane frameworki, a `preview` biegnie tylko z widocznym oknem domyślnej przeglądarki, bez headless i bez CDP, więc nie nadaje się do bramki bez pulpitu ani do CI”.

### M5. Linia `DOTNET ... skipped=<n> desktopExcluded=<n>` i kod 0 tylko przy `skipped=0` (AD-20 L1013, L1019–L1022)

- **Twierdzenie:** `dotnet test` całego rozwiązania z `--filter "Category!=Desktop"`; raport liczy pominięcia i testy `Desktop` wyłączone filtrem; kod 0 tylko przy `skipped=0`.
- **Status:** filtr potwierdzony; mechanizm liczenia niepotwierdzony.
- **Dowód (filtr):** xUnit v3 4.0.0 (2026-08-14) dodał w MTP „`--filter`, which accepts the older VSTest filter syntax” ([release notes 4.0.0](https://xunit.net/releases/v3/4.0.0)). Repo: `global.json` ma `"test": {"runner": "Microsoft.Testing.Platform"}`, testy przypinają `xunit.v3` 4.0.2; bieg `dotnet test --filter "Category!=Desktop"` dał „total 5639, passed 5639, failed 0, skipped 0” (`tickets/epic-daily-use/tickets/story-refactor-sweep-plan.md` L122); `web/package.json` `contracts:export` używa `--filter Category=SchemaExport`. Najnowszy `xunit.v3` to 4.0.3 ([NuGet](https://api.nuget.org/v3-flatcontainer/xunit.v3/index.json)).
- **Dowód (liczenie):** MTP nie daje kodu błędu za pominięte testy (`--zero-tests-policy allow-skipped` domyślnie). xUnit w MTP ma `--fail-skips on` („Treat skipped tests as failed”, [xUnit MTP](https://xunit.net/docs/getting-started/v3/microsoft-testing-platform)). Testy wyłączone filtrem nie trafiają do raportów. Liczbę testów z cechą da `dotnet test --list-tests` (tekst w SDK 10; JSON z cechami dopiero od .NET 11, [dotnet test MTP](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-test-mtp)) albo `--xunit-list` z xUnit 4.0.0. Spine nie mówi, którą drogą idzie skrypt bramki, a liczba z listy może się różnić od liczby z biegu przy teoriach bez wstępnego rozwinięcia (`--pre-enumerate-theories`).
- **Poprawka:** w AD-20 dopisać: `skipped=0` wymusza `-- --fail-skips on` (albo odczyt podsumowania), a `desktopExcluded` to liczba z `dotnet test --list-tests -- --filter "Category=Desktop"` (albo `--xunit-list`), liczona tą samą metodą w każdym biegu. Epika bramki sprawdza oba polecenia na ALDER, zanim zapisze format raportu.

### M6. „Żadne żądanie nie wychodzi z przeglądarki” (AD-19 L996; AD-18 L976)

- **Twierdzenie:** `Fetch.enable` ze wzorcem `*` dla każdego typu zasobu przed pierwszą nawigacją; fixture przez `Fetch.fulfillRequest`, reszta `Fetch.failRequest`; żadne żądanie nie wychodzi z przeglądarki, więc CI nie dotknie serwisu.
- **Status:** metody potwierdzone; zasięg „żadne żądanie z przeglądarki” częściowo.
- **Dowód (metody):** domena `Fetch` nie jest eksperymentalna; `urlPattern` przyjmuje `*`, a brak wzorca „is equivalent to `*`”; `fulfillRequest` ma `responseCode`, `responseHeaders`, `body` (binary, w JSON base64); `failRequest` ma `errorReason` ([Fetch.pdl](https://raw.githubusercontent.com/ChromeDevTools/devtools-protocol/master/pdl/domains/Fetch.pdl)). W repo działa wariant ze wzorcem hosta i `resourceType: Document` (`probes/fetch-interceptor-probe.mjs` L64, Edge 158 headless). Wariant „`*`, każdy typ, `failRequest` dla reszty” nie jest zmierzony.
- **Dowód (zasięg):** `Fetch.enable` w sesji karty wstrzymuje żądania tej karty. Ruch własny przeglądarki (aktualizacja komponentów, Safe Browsing/SmartScreen, sync) idzie poza kartą; dlatego istnieją flagi `--disable-background-networking` i `--disable-component-update` ([chrome-flags-for-tools](https://raw.githubusercontent.com/GoogleChrome/chrome-launcher/HEAD/docs/chrome-flags-for-tools.md)). Workery i ramki w innym procesie to osobne cele CDP; dla nich `Fetch` trzeba włączyć przez auto-attach (wniosek z wzorca chromium-bidi i zgłoszeń, bez oficjalnego zdania). Oczyszczone fixture'y nie mają skryptów ani `iframe` (`web/scripts/sanitize-fixture.mjs`, lista dozwolona), więc ryzyko dla Netflixa jest niskie, a zdanie „CI nie dotknie serwisu” prawdopodobnie zostaje prawdą.
- **Poprawka:** AD-19 L996: „Żadne żądanie strony nie wychodzi do sieci” zamiast „z przeglądarki”. Opcjonalnie dla przeglądarki L3 (nie hosta) dodać `--host-resolver-rules="MAP * ~NOTFOUND, EXCLUDE 127.0.0.1"`; flaga nie zmienia strony, a odcina DNS całej przeglądarki. Pierwszy ticket L3 mierzy wariant `*` na Edge z obrazu.

### M7. Noc na ALDER: odblokowana sesja, ekran wyłączony, ustawienia zadania (AD-21 L1043, L1060–L1061; otwarte pytanie L1247)

- **Twierdzenie:** zadanie „tylko gdy użytkownik jest zalogowany”, raz na noc; `QUNS_NOT_PRESENT` daje `could-not-run locked`; Edge z oknem i bez `CalculateNativeWinOcclusion`.
- **Status:** niepotwierdzone (domyślne warunki nocy nie są zapisane ani zmierzone).
- **Dowód:** ALDER (odczyt 2026-12-02): plan „Balanced”, uśpienie na zasilaniu sieciowym: nigdy (`STANDBYIDLE` AC = 0), ekran wyłączony po 600 s (`VIDEOIDLE` AC = 0x258), bez zabezpieczonego wygaszacza. Bramka wymaga 30 min bez wejścia, więc w chwili sondy ekran jest zawsze wyłączony. Chromium przy wyłączonym ekranie albo blokadzie oznacza okna jako zasłonięte („If the screen is locked or off ... mark the window as occluded”, [native_window_occlusion_tracker_win.cc](https://chromium.googlesource.com/chromium/src/+/main/ui/aura/native_window_occlusion_tracker_win.cc)), ale tylko przy włączonej funkcji `kCalculateNativeWinOcclusion` ([ui_base_features.cc](https://chromium.googlesource.com/chromium/src/+/main/ui/base/ui_base_features.cc): istnieje, domyślnie włączona; bramka w [native_window_occlusion_tracker.cc](https://chromium.googlesource.com/chromium/src/+/main/ui/aura/native_window_occlusion_tracker.cc)). Flaga więc dalej działa w Chromium; w repo zmierzono jej skutek wcześniej (`story-driver-rozpoznaje-ekrany-netflixa-na-oczyszczonych-fixture-a-plan.md` L133). Rysowania strony przy wyłączonym ekranie nikt nie zmierzył. Blokada sesji (Win+L przed snem) daje `locked` każdej nocy. Ustawienia zadania (start po pominięciu, budzenie, warunki zasilania) spine pozostawia domyślnym wartościom.
- **Poprawka:** pomiar ekranów (R11) biegnie przy wyłączonym ekranie, jak w nocy, i zapisuje stan blokady. Otwarte pytanie L1247 dostaje dwa punkty: „czy ALDER jest w nocy odblokowany” (pytanie do użytkownika przez planowanie) i „czy Edge z oknem rysuje strony przeglądania przy wyłączonym ekranie”. Skrypt rejestracji zadania ustawia jawnie `StartWhenAvailable`, `WakeToRun` i warunki zasilania.

### L1. `navigator.webdriver` w headless Edge (AD-19 L1001; memlog L355)

- **Twierdzenie:** L3 nie sprawdza `webdriver`; pomiar DW-56 dał `false` w headless Edge 156.
- **Status:** sprzeczne źródła; reguła spine'u jest odporna.
- **Dowód:** Chromium ustawia `AutomationControlled` przy `--enable-automation`, `--headless`, `--remote-debugging-pipe` i `--remote-debugging-port=0` ([runtime_features.cc](https://chromium.googlesource.com/chromium/src/+/main/content/child/runtime_features.cc); to samo mówi [chrome-flags-for-tools](https://raw.githubusercontent.com/GoogleChrome/chrome-launcher/HEAD/docs/chrome-flags-for-tools.md)). Repo: `probes/dw56-results-headless.json` L42, Edge 156 z `--headless=new`, `webdriverAfterReload: false`. Komentarz sondy (L3–L4) sam mówi, że `webdriver` trzeba mierzyć bez headless.
- **Poprawka:** AD-19 dopisuje: port L3 nigdy nie jest `0`, a harness nie odrzuca `hello` z `webdriver: true`. Wpis memlog: „zmierzone tylko na Edge 156; kod Chromium mówi `true` dla `--headless`”.

### L2. Powód odrzucenia „Playwright tylko w testach” (AD-19 L988)

- **Twierdzenie:** domyślny headless Playwrighta to osobny `chromium-headless-shell`, a nie Edge.
- **Status:** potwierdzone dla wartości domyślnej; jako powód słabe.
- **Dowód:** [playwright.dev/docs/browsers](https://playwright.dev/docs/browsers): headless shell jest „used in Playwright by default when running headless”, ale `channel: 'msedge'` używa zainstalowanego Edge, a Edge ma nowy headless.
- **Poprawka:** zostawić powody „nowa zależność”, „flagi automatyzacji zmieniają ślad strony” i AD-1; zdanie o headless shell oznaczyć jako „domyślnie”.

### L3. `ci.yml`: `push` „każda gałąź” (AD-20 L1025; AD-13 L695)

- **Twierdzenie:** wyzwalacze `push` (każda gałąź) i `pull_request`; `release.yml` to jedyny workflow z tagiem.
- **Status:** częściowo (zależy od zapisu YAML).
- **Dowód:** samo `on: push` biegnie też dla tagów; zdefiniowanie tylko `branches` wyłącza tagi („the workflow won't run for events affecting the undefined Git ref”, [workflow syntax](https://docs.github.com/en/actions/reference/workflows-and-actions/workflow-syntax)). `push` i `pull_request` razem dają dwa biegi dla gałęzi z PR w tym samym repo.
- **Poprawka:** AD-20: `push: branches: ['**']`; test w stylu `ReleaseWorkflowTests` sprawdza brak tagów w `ci.yml`.

### L4. `GetLastInputInfo` (AD-21 L1042, L1047; otwarte pytanie L1246)

- **Twierdzenie:** brak wejścia klawiatury i myszy od 30 min; między pozycjami „brak wejścia od końca poprzedniej pozycji”, bo pozycje same wstrzykują wejście.
- **Status:** potwierdzone, z uzupełnieniami.
- **Dowód:** [GetLastInputInfo](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getlastinputinfo): wynik dotyczy tylko sesji, która woła funkcję; zdarzenie z `SendInput` „supplies its own tick count”, a wartość „is not guaranteed to be incremental”. Dokument nie wymienia urządzeń.
- **Poprawka:** AD-21 cytuje to źródło: (a) reguła między pozycjami jest słuszna, bo `SendInput` odświeża licznik; (b) klawiatura i mysz ze streamu Sunshine (wstrzyknięte) prawdopodobnie odświeżają licznik, pad przez wirtualny kontroler nie jest opisany (pytanie L1246 zostaje); (c) cienki odczyt liczy czas bezczynności odejmowaniem 32-bitowym bez znaku (licznik zawija się co ok. 49,7 dnia), a wynik ujemny albo niemożliwy daje `busy`.

### L5. Etykieta `windows-latest` się przesuwa (AD-20 L1026)

- **Status:** potwierdzone, z uwagą.
- **Dowód:** README runner-images: przejście `-latest` trwa 1–2 miesiące i GitHub je ogłasza; pin daje etykieta wersji.
- **Poprawka:** zapisać świadomy wybór: `windows-latest` (jak `release.yml`) z logiem wersji Edge i obrazu, albo `windows-2025`.

### L6. Rozszerzony zakaz frameworków a `package-lock.json` (AD-1 L113, AD-19 L987)

- **Status:** potwierdzone, z ryzykiem dla strażnika.
- **Dowód:** obecny strażnik `No_playwright_package_in_any_project_or_web_package` (`tests/MediaStation.Core.Tests/BrowserHostTests.Cdp.cs` L522–L535) czyta `*.csproj` i `web/package.json`. `web/package-lock.json` L2243–L2269 zawiera `@vitest/browser-playwright` i `@vitest/browser-webdriverio` jako opcjonalne peer zależności Vitest 5.0.5.
- **Poprawka:** strażnik Puppeteera i WebDrivera czyta `package.json` i klucze `packages` lockfile'a (zainstalowane pakiety), a nie tekst lockfile'a.

### L7. Powód „sesja 0 nie ma pulpitu” przy typie logowania zadania (AD-21 L1060)

- **Status:** częściowo.
- **Dowód:** [Principal.LogonType](https://learn.microsoft.com/en-us/windows/win32/taskschd/principal-logontype): `TASK_LOGON_INTERACTIVE_TOKEN` „User must already be logged on. The task will be run only in an existing interactive session.” Badanie (digest `d2-sessions-r1-1.md` L52) nie znalazło tekstu Microsoftu, który wiąże „Run whether user is logged on or not” z sesją 0. Izolacja sesji 0 jest potwierdzona (digest L7).
- **Poprawka:** powód w nawiasie: „token interaktywny: zadanie biegnie tylko w istniejącej sesji interaktywnej; inne typy logowania nie dają pulpitu użytkownika”, z odnośnikiem.

### L8. `--headless=new` (AD-19 L995)

- **Status:** potwierdzone.
- **Dowód:** od Chrome 132 `--headless` uruchamia nowy headless, a `--headless=new` jest „Unnecessary” ([chrome-flags-for-tools](https://raw.githubusercontent.com/GoogleChrome/chrome-launcher/HEAD/docs/chrome-flags-for-tools.md); [Removing --headless=old](https://developer.chrome.com/blog/removing-headless-old-from-chrome)); oba zapisy dają ten sam tryb. Edge 158.0.4370.33 z `--headless=new` działał w repo (`probes/fetch-interceptor-probe.mjs` L6, L93). Memlog cytuje słabszy dowód (Edge 156).
- **Poprawka:** brak wymaganej; memlog może cytować sondę z Edge 158.

### L9. Wersje przypięte a bieżące

- **Status:** informacyjne, bez wpływu na decyzje.
- **Dowód:** Vitest 5.1.2 (repo 5.0.5); `xunit.v3` 4.0.3 (repo 4.0.2); Node v24.23.0 (repo i ALDER v24.22.0); Node 24 i Node 26 to linie LTS ([nodejs.org](https://nodejs.org/en/about/previous-releases)). Obraz runnera ma Node 22.23.5 domyślnie i 24.22.3 w cache; `setup-node` z `'24'` spełnia `engines` `>=24.22.0`.
- **Poprawka:** brak; wiersze Stack to przypięcia repo.

## B. Twierdzenia potwierdzone

| Twierdzenie (linia) | Wynik | Dowód |
| --- | --- | --- |
| `windows-latest` = Windows Server 2025, Edge w obrazie (L1026, L1135) | potwierdzone | [runner-images](https://github.com/actions/runner-images) (tabela etykiet); [Windows2025-Readme](https://raw.githubusercontent.com/actions/runner-images/main/images/windows/Windows2025-Readme.md) (Edge i Edge Driver 158.0.4370.33) |
| Standardowy runner hostowany darmowy dla repo publicznego (L1026) | potwierdzone | [billing GitHub Actions](https://docs.github.com/en/billing/concepts/product-billing/github-actions): „The use of standard GitHub-hosted runners is free: In public repositories” |
| Repo jest publiczne, bez self-hosted runnera (L976) | potwierdzone | `gh repo view`: `PUBLIC`, gałąź domyślna `master`; [secure use](https://docs.github.com/en/actions/reference/security/secure-use): „Self-hosted runners should almost never be used for public repositories” (digest `d2-sessions-r1-1.md` L26) |
| `permissions: contents: read`, bez sekretów (L1027) | potwierdzone | [workflow syntax](https://docs.github.com/en/actions/reference/workflows-and-actions/workflow-syntax): `contents: read` pozwala czytać repo; nienazwane uprawnienia dostają `none` |
| `pull_request` z forka: bez sekretów (żadnych nie ma) (L1025, L1027) | potwierdzone | [events](https://docs.github.com/en/actions/reference/workflows-and-actions/events-that-trigger-workflows): sekrety nie idą do runnera dla forka, `GITHUB_TOKEN` tylko do odczytu; pierwszy kontrybutor może wymagać zgody na bieg |
| Bez `schedule` w GitHub (L976, L1027, L1060) | potwierdzone (spójne) | `schedule` biegnie tylko na gałęzi domyślnej, z opóźnieniami, i wyłącza się po 60 dniach bez aktywności w repo publicznym (ten sam dokument; digest L27). Spine go nie używa |
| Akcje tylko z listy `release.yml` (L1028) | potwierdzone | `release.yml` L22, L37, L42 (`checkout@v7`, `setup-dotnet@v6`, `setup-node@v7`); `ReleaseWorkflowTests.cs` L14 (`AllowedActions`); `gh run list`: `release.yml` sukces 2026-11-30 (v0.1.1), więc wersje akcji działają; [actions/checkout](https://github.com/actions/checkout/releases): v7.0.1 to najnowsza |
| Globalny `WebSocket` w Node 24 bez flagi (L987, L1134) | potwierdzone | [Node globals](https://nodejs.org/api/globals.html): bez `--experimental-websocket` od v22.0.0, nie eksperymentalny od v22.4.0; `tools/netflix-probe-common.mjs` L152 (`new WebSocket`); ALDER: `node --version` v24.22.0 |
| `Page.addScriptToEvaluateOnNewDocument`, `Runtime.addBinding` (L997) | potwierdzone | [Page.pdl](https://raw.githubusercontent.com/ChromeDevTools/devtools-protocol/master/pdl/domains/Page.pdl): komenda nie jest eksperymentalna. [js_protocol.pdl](https://raw.githubusercontent.com/ChromeDevTools/devtools-protocol/master/pdl/js_protocol.pdl): `addBinding` nie jest eksperymentalna i „bindings survive reloads”; zdarzenie `bindingCalled` jest eksperymentalne. Ponowienie po nawigacji (jak w hoście) nie szkodzi |
| Profil tymczasowy dla portu CDP (L995, L1061) | potwierdzone (spójne) | od Chrome 136 `--remote-debugging-port` wymaga niestandardowego `--user-data-dir` ([blog](https://developer.chrome.com/blog/remote-debugging-port)); spine używa profilu tymczasowego i kopii profilu |
| `SHQueryUserNotificationState` 1–7 (L1043) | potwierdzone | [QUERY_USER_NOTIFICATION_STATE](https://learn.microsoft.com/en-us/windows/win32/api/shellapi/ne-shellapi-query_user_notification_state). Uwaga: 1 obejmuje też nieaktywną sesję szybkiego przełączania użytkowników; 6 (`QUIET_TIME`) jest zgłaszane tylko bez innego stanu blokującego |
| Zadanie „tylko gdy zalogowany” biegnie w sesji interaktywnej (L1060) | potwierdzone | [Principal.LogonType](https://learn.microsoft.com/en-us/windows/win32/taskschd/principal-logontype) (`TASK_LOGON_INTERACTIVE_TOKEN`) |
| Sesja 0 nie ma interaktywnego pulpitu (L1060) | potwierdzone | digest `d2-sessions-r1-1.md` L7 (Microsoft, izolacja sesji 0) |
| Sesja interaktywna na `windows-latest` bez gwarancji GitHub (L1236) | potwierdzone | digest `d2-verify-r2-1.md` L7, L12–L14, L28 (opiekunowie: obrazy x64 biegną w WinSta0; dokumentacja GitHub tego nie gwarantuje) |
| `dotnet test --filter "Category!=Desktop"` w MTP (L1013) | potwierdzone | [xUnit 4.0.0](https://xunit.net/releases/v3/4.0.0); `global.json`; biegi w repo (M5) |
| 10 klas `Desktop` w `MediaStation.App.Tests` (L1011) | potwierdzone | `[Trait("Category", "Desktop")]` w 10 plikach (`ForegroundTextSinkNotepadTests`, `InputHubPointerProbeTests`, `OskKeyShapeTests`, `OskWindowCornerClickTests`, `OskWindowCornerHoverTests`, `OskWindowHarnessTests`, `OskWindowHintTests`, `OskWindowHitTestTests`, `OskWindowPlacementTests`, `WindowManagerProbeHarnessTests`) |
| `Assert.Skip*` tylko w klasach `Desktop` (L1011; memlog L368) | potwierdzone | 11 wystąpień w 3 plikach: `ForegroundTextSinkNotepadTests.cs` (9), `OskWindowHitTestTests.cs` (1), `WindowManagerProbeHarnessTests.cs` (1); wszystkie to klasy `Desktop` |
| 102 linki `Link="App` (L1103) | potwierdzone | `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj`: 102 wystąpienia |
| `run-all-check-selftests.ps1` woła `node --test` dla `tools/*.test.mjs` (L1015) | potwierdzone | `tools/run-all-check-selftests.ps1` L19–L20, L136, L166–L177; dziś dwa pliki: `netflix-probe-common.test.mjs`, `probe-slow-netflix.test.mjs` |
| `check-checks-module.ps1` uruchamia Edge headless przy `live_checks = false`; okno WinForms i zrzut (L974, L1023) | potwierdzone | `tools/check-checks-module.ps1` L1296 (`--headless=new`), L865, L885–L897 (`System.Drawing`, `System.Windows.Forms.Form`) |
| `--disable-features=CalculateNativeWinOcclusion` w zrzucie (L1061) | potwierdzone | `tools/netflix-dump-screens.mjs` L195; `tools/netflix-probe-common.mjs` L332; funkcja istnieje w Chromium main (M7) |
| Jeden klient `Cdp` w `tools/netflix-probe-common.mjs` (L991) | potwierdzone | L152; drugi ręczny klient `WebSocket` nadal stoi w `tools/osk-overlay-probe/run.mjs` L71 (spine to wie: zamyka resztę DW-213) |
| Playwright nie jest zależnością (L113) | potwierdzone | brak w `web/package.json` i `*.csproj`; strażnik `BrowserHostTests.Cdp.cs` L522 |

## C. Ocena wpisów `version` w memlogu (L353–L356)

- L353 (repo publiczne, darmowe runnery, `win25` z Edge): repo i runnery potwierdzone; Edge 151 nieaktualny (M1).
- L354 (globalny `WebSocket`): potwierdzone.
- L355 (`--headless=new`, `webdriver`): potwierdzone dla Edge 156; jest mocniejszy dowód na Edge 158 (L8); `webdriver` w headless ma sprzeczne źródła (L1).
- L356 (`GetLastInputInfo`, `SHQueryUserNotificationState`): potwierdzone; brak zdań o sesji i o `SendInput` (L4).

Brakujące wpisy `version` (decyzje bez sprawdzenia w tym biegu): dostawcy trybu przeglądarkowego Vitest (M4), domyślne `include`, równoległość i limity czasu Vitest (M2, M3), liczenie pominięć i wyłączeń w xUnit MTP (M5), zasięg `Fetch` (M6), typ logowania zadania (L7), Sunshine jako usługa (H1), warunki nocy na ALDER (M7).

## Źródła

- https://github.com/actions/runner-images
- https://raw.githubusercontent.com/actions/runner-images/main/images/windows/Windows2025-Readme.md
- https://docs.github.com/en/billing/concepts/product-billing/github-actions
- https://docs.github.com/en/actions/reference/workflows-and-actions/events-that-trigger-workflows
- https://docs.github.com/en/actions/reference/workflows-and-actions/workflow-syntax
- https://github.com/actions/checkout/releases
- https://developer.chrome.com/docs/chromium/headless
- https://developer.chrome.com/blog/removing-headless-old-from-chrome
- https://developer.chrome.com/blog/remote-debugging-port
- https://raw.githubusercontent.com/GoogleChrome/chrome-launcher/HEAD/docs/chrome-flags-for-tools.md
- https://chromium.googlesource.com/chromium/src/+/main/content/child/runtime_features.cc
- https://chromium.googlesource.com/chromium/src/+/main/ui/base/ui_base_features.cc
- https://chromium.googlesource.com/chromium/src/+/main/ui/aura/native_window_occlusion_tracker.cc
- https://chromium.googlesource.com/chromium/src/+/main/ui/aura/native_window_occlusion_tracker_win.cc
- https://raw.githubusercontent.com/ChromeDevTools/devtools-protocol/master/pdl/domains/Fetch.pdl
- https://raw.githubusercontent.com/ChromeDevTools/devtools-protocol/master/pdl/domains/Page.pdl
- https://raw.githubusercontent.com/ChromeDevTools/devtools-protocol/master/pdl/js_protocol.pdl
- https://nodejs.org/api/globals.html
- https://nodejs.org/en/learn/getting-started/websocket
- https://nodejs.org/en/about/previous-releases
- https://vitest.dev/guide/cli
- https://vitest.dev/config/browser/preview
- https://vitest.dev/config/fileparallelism
- https://vitest.dev/config/hooktimeout
- https://registry.npmjs.org/vitest/latest
- https://playwright.dev/docs/browsers
- https://xunit.net/releases/v3/4.0.0
- https://xunit.net/docs/getting-started/v3/microsoft-testing-platform
- https://api.nuget.org/v3-flatcontainer/xunit.v3/index.json
- https://learn.microsoft.com/en-us/dotnet/core/testing/unit-testing-with-dotnet-test
- https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-test-mtp
- https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getlastinputinfo
- https://learn.microsoft.com/en-us/windows/win32/api/shellapi/ne-shellapi-query_user_notification_state
- https://learn.microsoft.com/en-us/windows/win32/taskschd/principal-logontype
- https://sunshinestream.readthedocs.io/en/v0.21.0/about/changelog.html
- https://sunshinestream.readthedocs.io/en/latest/about/setup.html
