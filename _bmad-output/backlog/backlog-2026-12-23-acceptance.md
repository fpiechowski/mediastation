---
epic: backlog
type: acceptance-plan
machine: ALDER
base_head: 3b1f8319
created: 2026-12-23
status: planned
mode: quick
tickets: [story-dugie-wcisniecie-home-wysya-klawisz-windows.md, story-kafelek-pc-otwiera-aplikacje-moonlight-zamiast-streamu-na-st.md, story-kana-aktualizacji-release-albo-prerelease-w-settings-json.md, bug-testy-moonlighthosttests-bywaja-czerwone-na-runnerze-ci.md, story-release-yml-tag-spoza-master-i-release-zatrzymuje-workflow.md, story-sprawdzenie-configu-kandydata-wydania-check-config.md, bug-test-kill-w-supervisestartinfotests-bywa-czerwony-na-runnerze-ci.md, bug-testy-l3-edge-login-html-sa-czerwone-na-runnerze-ci.md, bug-bramka-ci-pada-na-strazniku-edge-version-i-nie-zostawia-logu-po-limicie-60-min.md, story-limit-joba-ci-i-wydania-timeout-minutes-z-60-na-90-min.md, story-skrypt-biegu-porazka-przygotowania-drzewa-daje-prepare-failed.md, story-mapa-znane-czerwone-kroki-osk-f5-i-dpad-17-maja-pole-exclude.md, story-mapa-pozycja-check-netflix-dpad-15-i-inne-kroki-przeacznikow.md, story-wczesne-wyjscia-check-netflix-dpad-check-browserhost-e2e-i-c.md, story-hak-ll-skryptu-biegu-offsety-i-bity-flag-sprawdzone-bez-pulp.md, bug-test-browserhosttests-foreigndocument-without-hello-close-fr.md, story-krotszy-self-test-skryptu-biegu-co-najmniej-200-s-mniej-czas.md, story-check-browserhost-cdp-reset-tylko-odmowa-uac-daje-needs-pers.md, story-modu-checkow-jeden-szew-wyniku-kroku-i-jeden-porzadek-po-bie.md, story-pomoc-check-netflix-dpad-mowi-prawde-o-polu-excluded-mapy.md]
superseded_by: _bmad-output/releases/acceptance-0.4.0-dev.4-um760.md
verdict: accepted
---

# Odbiór zadań z backlogu (tickety 29–48) na ALDER: plan szybki

> **Zastąpiony 2026-12-25.** Nie odbieraj tym plikiem. Wszystko nieodebrane odbierasz jednym planem: [odbiór zbiorczy na UM760](../releases/acceptance-0.4.0-dev.4-um760.md).
>
> **Odebrany 2026-12-26.** `verdict: accepted` z [odbioru zbiorczego na UM760](../releases/acceptance-0.4.0-dev.4-um760.md). Wyniki i werdykty ticketów są tylko tam. Tabele w tym pliku zostają puste.

Plan odbioru dwudziestu zadań z `_bmad-output/backlog/` (id 29–48). Backlog Lead zbudował je i scalił na `master` między 2026-12-03 a 2026-12-23. Ostatni merge to `11aecb9e` (backlog-47); `master` przy przygotowaniu to `3b1f8319`. Żadne z tych zadań nie jest w planie `backlog-2026-12-01-acceptance.md`. Tamten plan obejmuje tickety 25, 4, 15, 21, 26, 27 i 28 i dalej czeka na twój werdykt. Ten plan go nie zmienia.

Plan przygotowano 2026-12-23 w trybie PREPARE, bez nadzoru, na **ALDER** (`COMPUTERNAME` = ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`), w worktree `doc/initiative-headless-tests-acceptance-backlog`. Sesja nie uruchomiła aplikacji (okna MediaStation), Edge z oknem, żadnego żywego `tools/check-*`, testu `Desktop` ani niczego na koncie Netflix. Nie zmieniła przełącznika `live_run` (zostaje `false`). Biegi tej sesji to build, self-testy, wybrane testy jednostkowe, testy L3 w headless Edge na fixture'ach (AD-18, AD-19) oraz tryb `--check-config`, który z definicji nie startuje aplikacji (bez okna, mutexu i logu, kryterium 2 ticketu 34). Nazwa pliku nie ma członu maszyny, bo tak ustalił brief Initiative Leada (jak w planie z 2026-12-01).

Żywy bieg backlogu: `tools/live-run.ps1 -Trigger backlog -Scope backlog` (2026-12-23, `master` `ff843d15`) dał `REFUSED live-run-off`, potem `LIVE-RUN could-not-run none`, kod 2 (handoff Backlog Leada). Zapis: `runId none`, werdykt `not-applicable (live run off)`. Żywa ewidencja tych ticketów nie istnieje.

## Co odbieramy

Dwadzieścia zadań w czterech grupach. Tylko grupa A zmienia to, co widać w produkcie. Grupy B, C i D zmieniają wydania, CI, testy i narzędzia żywego biegu.

**A. Pilot i aplikacja (produkt, `src/`)**

- **Długie Home otwiera menu Start (id 29, MED-14).** Do tej pory Home na pilocie zawsze wracał do ekranu głównego MediaStation, od razu po naciśnięciu. Teraz krótki Home działa po zwolnieniu przycisku (przed progiem `timing.longPressMs` w `input.json`, domyślnie 600 ms) i dalej wraca do ekranu głównego. Home trzymany dłużej niż próg wysyła klawisz Windows: otwiera się menu Start, a MediaStation nie wraca do ekranu głównego. Home z klawiatury i `gamepadHome` działają jak dawniej. Krótki Home przychodzi teraz trochę później, a Home to wyjście awaryjne do shella. Nie wiemy, czy dongle pilota wysyła zwolnienie przycisku osobno. Jeśli wysyła je razem z naciśnięciem, długie Home nigdy nie zadziała. Pokaże to tylko prawdziwy pilot.
- **Kafelek „PC” otwiera aplikację Moonlight (id 30, MED-43).** Do tej pory kafelek Moonlight wymagał stałego hosta i aplikacji (`host`, `app`) i startował od razu stream. Teraz wpis `moonlight` bez `host` i bez `app` otwiera zwykłe okno Moonlight: wybierasz hosta i aplikację sam. Zamknięcie streamu nie kończy kafelka: okno Moonlight zostaje na wierzchu, więc możesz zakończyć sesję na hoście. Kafelek kończy się dopiero z procesem Moonlight. Wpis z `host` i `app` działa jak dawniej. Wpis z tylko jednym z tych pól to błąd configu.
- **Kanał aktualizacji `release` albo `prerelease` (id 31, MED-44).** Nowy klucz `update.channel` w `settings.json`. `release` (domyślny) działa jak dawniej. `prerelease` proponuje też wersje `-rc`, najwyższą nowszą od zainstalowanej. Szkiców nigdy. Powrót na `release` nie cofa wersji. Inna wartość (także inna wielkość liter) to błąd configu `$.update.channel`.
- **Sprawdzenie configu bez startu aplikacji (id 34, MED-90).** `MediaStation.exe --check-config [<folder>]` sprawdza `apps.json`, `input.json` i `settings.json` kandydata wydania na prawdziwym configu urządzenia. Nie startuje aplikacji, nie bierze mutexu, nie pisze logu, działa także przy działającym MediaStation. Config dobry: kod 0 i linia `config ok: <ścieżka>`. Config zły: kod 6 i jedna linia na błąd. Bez folderu czyta zainstalowany `config\` (zły `install.json`: kod 10).

**B. Wydania i CI**

- **Tag spoza `master` zatrzymuje wydanie (id 33, MED-89).** `release.yml` odmawia tagu, którego commit nie leży na `origin/master` ani na gałęzi `origin/release/*`, przed bramką. Wydanie stabilne (bez sufiksu) dostaje jawnie znak „Latest”, wydanie z sufiksem tylko „Pre-release”.
- **Bramka CI zostawia log i nazywa zawieszony krok (id 37, MED-148).** Strażnik `EDGE version=` usuwa kolory ANSI przed dopasowaniem. Każdy krok bramki ma własny limit czasu (5–25 min), więc zawieszony krok kończy się `FAIL <krok>`, nie anulowaniem joba. CI i wydanie wysyłają logi bramki jako artefakt `gate-logs-ci-<próba>` po błędzie albo anulowaniu.
- **Limit joba 90 min (id 38, MED-150).** `timeout-minutes` w `ci.yml` i `release.yml` to 90, nie 60 (twoja decyzja z 2026-12-13). Dwa zawieszone kroki kończą się raportem przed limitem joba.

**C. Stabilne testy (tylko `tests/` i `web/`, produkt bez zmian)**

- **`MoonlightHostTests` nie zależą od szybkości maszyny (id 32, MED-88, DW-420).** Pętle testów stoją po 2 min czasu testowego, nie po 10 s zegara.
- **Test `Kill` w `SuperviseStartInfoTests` wybiera wnuka po nazwie obrazu (id 35, MED-91).** Wnuk to `PING.EXE`, nie pierwszy wiersz WMI (`conhost.exe`).
- **Testy L3 `login.html` trzymają zegar strony po `hello` (id 36, MED-146).** Przyczyna 1 czerwonego CI. Przyczyna 2 (`watch-skip-intro.html`, `Page.navigate`) zostaje jako DW-492.
- **Test `ForeignDocument_without_hello_close_from_the_menu...` czeka na `pageNavigated` (id 44, MED-157, DW-520).** Wyścig był w teście, nie w produkcie.

**D. Pierwszy żywy bieg (narzędzia `tools/`)**

Te zadania przygotowują pierwszy żywy bieg, który włączasz ty (`live_run = true`). Bez nich ten bieg dałby fałszywe wyniki.

- **Porażka przygotowania drzewa to `prepare-failed` (id 39, MED-152, DW-521).** Gdy skrypt biegu nie zbuduje drzewa biegu, każda pozycja dostaje `could-not-run prepare-failed`, nie `no-build`. Lead ponawia to jak `busy`. Dowód kroku bez linii po limicie wywołania nazywa limit.
- **Znane czerwone kroki mają pole `excluded` (id 40, MED-153, DW-503).** `check-netflix-dpad#17` ma `excluded` DW-540, `check-osk-netflix#F5` ma `excluded` DW-539. Ich czerwień nie otworzy ticketu naprawczego.
- **Krok `check-netflix-dpad#15` ma wywołanie, które go wybiera (id 41, MED-154, DW-505).** Mapa ma osobne wywołanie `check-netflix-dpad.ps1 -EpisodePrompts`. Strażnik w `test-coverage-map.ps1` łapie każdy krok przełącznika bez takiego wywołania.
- **Wczesne wyjścia trzech checków drukują linie `STEP` (id 42, MED-155, DW-451).** `check-netflix-dpad`, `check-browserhost-e2e` i `check-native-tracer` przy wczesnym wyjściu drukują `STEP <id> FAIL` dla każdego kroku. Bieg ocenia je jako `fail`, nie ponawia.
- **Hak wejścia skryptu biegu sprawdzony bez pulpitu (id 43, MED-156, DW-515).** Self-test porównuje offsety i bity flag haka z wartościami Win32. Dwa nowe przypadki pulpitu (`SendInput`, `SetCursorPos`) biegną w L5 żywego biegu. DW-515 zostaje otwarty do pomiaru na żywo.
- **Krótszy self-test skryptu biegu (id 45, MED-159, DW-525).** W bramce 329,6 s zamiast 625,0 s (−295 s). Bramka jest o ok. 5 min krótsza.
- **`check-browserhost-cdp-reset`: tylko odmowa UAC daje `needs-person` (id 46, MED-158, DW-504).** Tylko błąd Win32 1223 w łańcuchu wyjątków daje `NOT-APPLICABLE needs-person`. Inny błąd podniesienia uprawnień to `FAIL`. Żywy bieg pomija to wywołanie (zostaje dla osoby, L8).
- **Moduł checków: jeden szew wyniku kroku i jeden porządek po biegu (id 47, MED-160, DW-452).** 29 checków używa funkcji modułu zamiast własnych kopii. Linie `STEP` i `CASE` są takie same (106 plików wyjścia porównanych, 0 różnic). Jedna zmiana zachowania: wyjątek akcji porządkowej daje problem `cleanup: <tekst>`, a następne akcje dalej biegną.
- **Pomoc `check-netflix-dpad` mówi prawdę o polu `excluded` (id 48, MED-161).** Tylko tekst pomocy: lista wykluczeń jest w mapie, dziś krok 17 z DW-540.

**Dlaczego projekt tego potrzebuje.** Grupa A zamyka cztery prośby z backlogu (Start z pilota, wolny wybór hosta Moonlight, kanał `-rc`, sprawdzenie configu przed wydaniem). Grupy B i C usuwają czerwone i niepewne biegi CI, więc tag wydania nie pada przez fałszywy alarm. Grupa D zamyka wpisy DW z grupy „Przed `live_run = true`” z odbioru `epic-zywy-bieg-raz-na-epike` (DW-503, DW-505, DW-451, DW-515, DW-521) i skraca bramkę.

**Świadomie zostaje na później.** Przełącznik kanału w UI (inicjatywa `initiative-shell-moonlight-settings`); `long` dla `gamepadHome`; czytanie więcej niż 30 wydań; krok `--check-config` w `tools/check-release-package.ps1` (`DW-NEW-backlog-34-1`, jeszcze nie w rejestrze); przyczyna 2 czerwonego CI L3 (DW-492); ten sam wyścig w czterech testach `DocumentReload` (DW-541); pomiar haka na żywo (DW-515, DW-549); pozostałe kopie w checkach (DW-560, DW-561) i problem porządku po ostatniej linii `STEP` (DW-562).

**Co znaczy „accepted”.** Projekt przyjmuje cztery zmiany produktu (A) jako część następnego wydania. Przyjmuje też reguły wydania i CI (B), stabilne testy (C) i narzędzia (D) jako podstawę pierwszego żywego biegu. Odbiór niczego nie zamyka i nie zmienia `live_run`. Kończy go `verdict` w tym planie. Ticket z werdyktem innym niż `accepted` wydanie cofa z gałęzi wydania (`research-release-strategy.md`, §6.2, P2). Każdy punkt, który zawiedzie, trafia do Sofii (`bmad-agent-po`) jako nowe zadanie w backlogu.

## Źródła

- Tickety i plany: pliki z frontmattera `tickets` w `_bmad-output/backlog/` i ich `-plan.md` (kryteria akceptacji zastępują Done when, `## Verification` zastępuje Behavior verification). Merge'e na `master`: 29 `c9f26e85`, 30 `2228c5e2`, 31 `a7d51feb`, 32 `b863b735`, 33 `f2891e89`, 34 `f09e3d65`, 35 `33f5ee4c`, 36 `cd5118ce`, 37 `8204691d`, 38 `4d380927`; 39, 40, 42, 44 wewnętrzne `70f13b64`, `8273ebb2`, `f14d52ca`, `e0d3af8c` pod jedną bramką, zewnętrzny `33361e58`; 41 `69f01a1d`; 43 i 48 wewnętrzne `2da06932`, `f7bc134e`, zewnętrzny `fb933e97`; 46 `fab46b02`; 45 `08c85ca6`; 47 `11aecb9e`.
- Lista ticketów: `uv run .agents/skills/fp-lead-core/scripts/phase.py --scope backlog` (2026-12-23, HEAD `3b1f8319`): `state` `awaiting-acceptance` (plan z 2026-12-01 bez werdyktu), `delivered` = id 29–48, `open` puste.
- Handoff Backlog Leada: `%TEMP%\mediastation-briefs\backlog-handoff.md` (SHA merge'y, bramki, żywy bieg, decyzje (auto), `Open`).
- Kod na `3b1f8319`: `src/MediaStation.Core/Config/InputConfig.cs:23` (`longPressMs` 600), `src/MediaStation.Core/Orchestrator/Orchestrator.Home.cs:13,29-32` (VK `0x5B`), `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs` (`appLaunch`, `moonlightWindowChanged`, `appStopped`), `src/MediaStation.Core/Config/Settings.cs:49-54` (`UpdateChannel`), `src/MediaStation.App/CompositionRoot.cs:91-96`, `src/MediaStation.App/Config/CheckConfigMode.cs` i `src/MediaStation.Core/Cli/ConfigCheck.cs:30,41,52` (`--check-config`), `.github/workflows/release.yml:27,43,124`, `.github/workflows/ci.yml:19,64-71`, `tools/run-gates.ps1:163,192-201,928-930`, `tools/coverage-map.json` (`excluded`, `-EpisodePrompts`, `needsPerson`), `tools/live-run.ps1:75`, `tools/check-netflix-dpad.ps1:66-70`, `tools/check-browserhost-cdp-reset.ps1:30-31`.
- Próbki configu: `tools/samples/config/` (`apps.json` z wpisem `moonlight-pc` bez `host` i `app`, `settings.json` z `update.channel` `release`, `invalid/settings-update-channel-unknown.json`, `invalid/settings-unknown-field.json`).
- Wzory: `backlog-2026-12-01-acceptance.md` (format backlogu), `epic-zywy-bieg-raz-na-epike-alder-acceptance.md` (szybki odbiór na ALDER).
- Reguły: `AGENTS.md` („Acceptance and verification”, `-Manual`, `Category!=Desktop`, `-NoDesktop`), `.agents/skills/fp-acceptance/SKILL.md` („Verdicts per ticket”), `tools/release-manifest.ps1:282-291` (odczyt `## Werdykty`).

**Poza zakresem odbioru (pokrywają testy z planów ticketów):** parser CLI i złe kombinacje argumentów `--check-config` (kod 2), kolejność błędów `ConfigValidation.Validate`, wybór najwyższej wersji i odrzucanie szkiców w `UpdateOffer`, tabela AD-8 polityki wejścia poza Home, mutacje reguł skryptu biegu (`break-rule-*`), reguły AST modułu checków. Odbiór pokazuje to, czego te testy nie widzą: prawdziwy pilot, prawdziwy host Moonlight, prawdziwe wydanie `-rc` na GitHubie, prawdziwy bieg narzędzi na twoim komputerze i twoją ocenę decyzji (auto).

## Ewidencja maszynowa

Bramki są Backlog Leada, nie tej sesji: od ticketu 39 każdy ticket albo gałąź integracyjna miał własny `tools/run-gates.ps1` z `GATE PASS`, oprócz 47 (`GATE FAIL` tylko na znanym kruchym teście L3 `netflix-errors.edge.test.ts`, sam 9/9 zielony, DW-566; merge według wyjątku „A red the ticket did not cause”). Bramka 45: `live-run [5.1]` 168,6 s + `[7]` 161,0 s = 329,6 s (baza 625,0 s), suma kroków 1891,7 s, czas ścienny 2371,6 s (handoff Backlog Leada).

Biegi tej sesji na ALDER, HEAD `3b1f8319`, 2026-12-23 (worktree `doc/initiative-headless-tests-acceptance-backlog`):

| Polecenie | Wynik |
|---|---|
| `dotnet restore MediaStation.slnx`, potem `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` | Kod 0, 22 s; `Test run summary: Passed!` (eksport schematu); `ProductVersion` `1.0.0+3b1f8319aca74cb774312f6ea8374cdb1531a8a4`. Pierwsza próba bez `restore` dała `NETSDK1004` (świeży worktree bez `project.assets.json` projektu testów), nie regresję. |
| `MediaStation.exe --check-config <folder>` na trzech kopiach `tools/samples/config` (P2) | `ok`: `config ok: ...\ok`, kod 0. `channel` (`"channel": "beta"`): `settings.json: $.update.channel: z�a warto�� albo typ`, kod 6. `unknown` (`"x": 1`): `settings.json: $.x: nieznane pole �x�`, kod 6. Liczba plików w `%LOCALAPPDATA%\MediaStation\logs` przed i po: 21 i 21. Polskie znaki w przechwyconym wyjściu są zniekształcone (decyzja E7). |
| `pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan` | Kod 0, 1 s. Ostatnia linia `PLAN invocations=35 run=33 skip=2 bad=0 l5=2`. Linie `PLAN SKIP needs-person tools/check-browserhost-cdp-reset.ps1 -AppId netflix -Port 9224` i `PLAN SKIP needs-person tools/check-home-s10.ps1`; `PLAN RUN tools/check-netflix-dpad.ps1` i `PLAN RUN tools/check-netflix-dpad.ps1 -EpisodePrompts`; `PLAN RUN tools/check-osk-netflix.ps1 -Target foreground`. |
| Pola `excluded` mapy (P8) | `check-netflix-dpad#17 DW-540`, `check-osk-netflix#F5 DW-539`; nic więcej. |
| `Get-Help ./tools/check-netflix-dpad.ps1 -Full` | Tekst zawiera „On 2026-12-22 (backlog-40) one item has the field: `check-netflix-dpad#17` with DW-540”; zdania „The map has no …” nie ma. |
| `pwsh -NoProfile -File tools/check-browserhost-cdp-reset.ps1 -SelfTest` | Kod 0, 5 s; 15 `CASE PASS`, w tym `step 3: a declined UAC prompt is needs-person`, `step 3: a wrapped declined UAC prompt is needs-person`, `step 3: a Win32 error other than 1223 is FAIL`; `VERDICT PASS`. |
| `pwsh -NoProfile -File tools/test-coverage-map.ps1 -SelfTest` | Kod 0, 25 s; `SELFTEST PASS: 208 cases`; 32 przypadki `switch-*`, np. `PASS switch-dpad-15-without-episodeprompts`. |
| `pwsh -NoProfile -File tools/check-dpad-verdict.ps1` | Kod 0, 12 s; `CASE PASS early-exit-split-file-missing`, `-split-file-parse-error`, `-map-wrong-excluded`, `-map-missing`; `All verdict cases passed.` |
| `pwsh -NoProfile -File tools/check-browserhost-e2e.ps1 -SelfTest` | Kod 0, 2 s; `CASE PASS early exit: unknown phase`, `CASE PASS early exit: no phase selected`; `SELF-TEST PASS: every row passes on the fixture and each of 25 mutations fails exactly its own row.` |
| `pwsh -NoProfile -File tools/check-native-tracer.ps1 -SelfTest` | Kod 0, 2 s; `CASE PASS early exit: a top-level exception`; `All self-test cases passed.` |
| `git grep -n timeout-minutes .github/workflows` | `.github/workflows/ci.yml:19:    timeout-minutes: 90`, `.github/workflows/release.yml:19:    timeout-minutes: 90`. |
| `dotnet build MediaStation.slnx` | Kod 0, 11 s. |
| `dotnet test --project tests/MediaStation.Core.Tests --no-build --filter "Category!=Desktop&FullyQualifiedName~MoonlightHostTests"` | Kod 0, 101 s; `total: 129`, `failed: 0`, `skipped: 0`. |
| `dotnet test ... --filter "Category!=Desktop&(FullyQualifiedName~CiWorkflowTests\|FullyQualifiedName~ReleaseWorkflowTests\|FullyQualifiedName~RunGatesScriptTests)"` | Kod 0, 11 s; `total: 170`, `failed: 0`. |
| `dotnet test --project tests/MediaStation.App.Tests --no-build --filter "Category!=Desktop&FullyQualifiedName~SuperviseStartInfoTests"` | Kod 0, 1 s; `total: 8`, `failed: 0`. |
| `dotnet test ... --filter "Category!=Desktop&FullyQualifiedName~ForeignDocument_without_hello_close_from_the_menu"` | Kod 0, 2 s; `total: 1`, `failed: 0`. |
| `dotnet test ... --filter "Category!=Desktop&(FullyQualifiedName~InputPolicy\|FullyQualifiedName~UpdateOffer\|FullyQualifiedName~ConfigCheck\|FullyQualifiedName~CliArgs)"` | Kod 0, 2 s; `total: 238`, `failed: 0` (testy produktu ticketów 29, 31, 34). |
| `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` | Kod 0, 329 s; `PASS selftest edge-ansi-version-line: exit 0, GATE PASS`, `PASS selftest edge-no-version-line: exit 1, GATE FAIL`, `PASS selftest step-timeout: exit 1, GATE FAIL`; `SELFTEST PASS (55 cases)`. |
| `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` (po `dotnet build`) | Kod 0, **182 s**; `SELFTEST PASS: 283 cases`, 0 `CASE FAIL`; 27 `CASE PASS break-rule-*`, w tym `break-rule-prepare-failed-is-red`, `break-rule-call-limit-evidence-is-red`; `CASE PASS start-build-step-time-limit-is-prepare-failed`, `start-publish-without-exe-is-prepare-failed`, `start-foreign-tree-folder-is-prepare-failed`, `start-call-limit-names-the-limit-in-evidence`, `no-step-line-names-the-call-limit`, `input-hook-flags-offsets-match-win32`, `input-event-injected-bits-match-win32`, `pipeline-gate-mutex-held`. 283 przypadki zamiast 241 z ticketu 45: przypadki dopisały tickety 7.7 i 7.9. |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` | Kod 0, 123 s; 412 `CASE PASS`, 0 `CASE FAIL`, 10 `CASE SKIP` (w tym `input-hook-sendinput-injected: -NoDesktop`, `input-hook-setcursorpos-injected: -NoDesktop`); `NODESKTOP excluded=10`, `DEFERRED excluded=0`; `CASE PASS early-exit-step-lines`, `early-exit-step-lines-rule`, `step-record`, `step-seam-copies`, `step-seam-copies-rule`, `run-cleanup-handler-throws`, `input-injector-type-compiles`, `input-hook-case-verdicts`; 22 `CASE PASS runner-refusal-*`; `All module cases passed.` |
| W `web/`: `npm ci`, `npm run contracts`, `npm run build:shell`, `npm run test:edge -- page/edge/netflix-browsing.edge.test.ts -t "login.html"` (headless Edge na fixture'ach) | Kod 0; `Tests  5 passed \| 18 skipped (23)`, 7,3 s; w tym nowy przypadek „reports the screen error after the term also when the first screen check of the runtime comes late”. |

## Decyzje tego planu (2026-12-23 (auto))

| # | Decyzja | Powód |
|---|---|---|
| E1 | Odbiór na ALDER (`machine: ALDER`). Punkty Q1 (pilot z dongle), Q2 (host Moonlight) i część GitHub punktu Q3 (wydanie `-rc`) wymagają sprzętu albo usługi. Możesz je zrobić na UM760. Bez sprzętu wpisz `n/a` z powodem: to nie błąd. | Brief Initiative Leada podaje ALDER. `AGENTS.md`: odbiór nie czeka na sprzęt operatora; brak sprzętu to `n/a` z powodem. |
| E2 | Build aplikacji zrobiony w worktree planu (P1 w tabeli ewidencji). Ty budujesz jeszcze raz w głównym checkoucie (polecenie P1). | `quick.md`: build na HEAD przed odbiorem. Tickety 29, 30, 31 i 34 zmieniają `src/`. |
| E3 | Sesja uruchomiła `MediaStation.exe --check-config` (P2). Liczy to jako tryb CLI, nie start aplikacji. | Kryterium 2 ticketu 34: bez mutexu, okna, WebView2, InputHub i logu. Liczba plików logu przed i po: 21 i 21. |
| E4 | Tickety 1, 2 i 3 (`done`) są poza planem. | Zbudowano je przed planami odbioru backlogu. Ich merge'e nie mają postaci `ticket/backlog-<id>`, więc `phase.py --scope backlog` nie liczy ich jako `delivered`. |
| E5 | `## Werdykty` ma jeden wiersz na ticket (20), z pustą kolumną werdyktu. „Podstawa” to punkty, które obejmują ticket (propozycja). Kolumna „Ticket” ma postać `backlog/backlog-<id>`. | `SKILL.md`, „Verdicts per ticket”; `tools/release-manifest.ps1:282-291` czyta kolumny po pozycji i pomija pusty werdykt. Merge'e 33–48 mają trailer `Ticket: backlog/backlog-<id>`; 29–32 go nie mają (przed 2026-12-05), więc wartość ma tę samą postać. |
| E6 | Plan `backlog-2026-12-01-acceptance.md` (tickety 25, 4, 15, 21, 26, 27, 28) zostaje bez zmian i czeka na osobny werdykt. | Brief: nowy plan tylko dla ticketów spoza wcześniejszych planów. |
| E7 | Zniekształcone polskie znaki w wyjściu `--check-config` (`z�a warto�� albo typ`) to obserwacja, nie błąd ticketu. Ocenę daje Q4. | Sesja przechwyciła wyjście przez przekierowanie w PowerShell 7. Plan ticketu 34 zostawia kodowanie przekierowanego stdout jako ryzyko. Nie wiadomo, czy winna jest strona kodowa konsoli, czy kod. |

## Polecenia

Polecenia uruchamiasz w PowerShell 7 (`pwsh`), w głównym checkoucie `C:\Users\fpiec\mediastation`, gdy jego `master` zawiera `3b1f8319`. Żadne polecenie poza Q1 i Q2 nie uruchamia aplikacji, Edge z oknem ani niczego na koncie Netflix. Żadne nie zmienia `live_run`. Żywy check uruchamiasz tylko z `-Manual`; ten odbiór żadnego nie wymaga.

P1, build (wszystkie punkty; ok. 1 min):

```powershell
cd C:\Users\fpiec\mediastation
git log -1 --format=%h
dotnet restore MediaStation.slnx
dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true
(Get-Item src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe).VersionInfo.ProductVersion
```

P2, sprawdzenie configu na kopiach próbek (Q3, Q4; kilka sekund):

```powershell
$exe = "src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe"
$d = "$env:TEMP\check-config-test"
Remove-Item -Recurse -Force $d -ErrorAction SilentlyContinue
New-Item -ItemType Directory "$d\ok", "$d\channel", "$d\unknown" | Out-Null
"ok", "channel", "unknown" | ForEach-Object { Copy-Item tools/samples/config/*.json "$d\$_" }
Copy-Item tools/samples/config/invalid/settings-update-channel-unknown.json "$d\channel\settings.json" -Force
Copy-Item tools/samples/config/invalid/settings-unknown-field.json "$d\unknown\settings.json" -Force
foreach ($f in "ok", "channel", "unknown") { "--- $f"; & $exe --check-config "$d\$f" | Out-String; "exit=$LASTEXITCODE" }
```

Na UM760 (nieobowiązkowo, prawdziwy config urządzenia): `& "<katalog instalacji>\<wersja>\MediaStation.exe" --check-config | Out-String; $LASTEXITCODE`.

P3, ostatnie wpisy logu Home (Q1; tylko odczyt):

```powershell
$log = Get-ChildItem "$env:LOCALAPPDATA\MediaStation\logs\mediastation-*.jsonl" | Sort-Object LastWriteTime | Select-Object -Last 1
Get-Content $log | Select-String '"home"|keyInjection' | Select-Object -Last 10
```

P4, testy jednostkowe (Q5, Q6, Q7; ok. 2,5 min; bez testów `Desktop`):

```powershell
dotnet build MediaStation.slnx
dotnet test --project tests/MediaStation.Core.Tests --no-build --filter "Category!=Desktop&(FullyQualifiedName~CiWorkflowTests|FullyQualifiedName~ReleaseWorkflowTests|FullyQualifiedName~RunGatesScriptTests)"
dotnet test --project tests/MediaStation.Core.Tests --no-build --filter "Category!=Desktop&FullyQualifiedName~MoonlightHostTests"
dotnet test --project tests/MediaStation.App.Tests --no-build --filter "Category!=Desktop&FullyQualifiedName~SuperviseStartInfoTests"
dotnet test --project tests/MediaStation.Core.Tests --no-build --filter "Category!=Desktop&FullyQualifiedName~ForeignDocument_without_hello_close_from_the_menu"
```

P5, self-test bramki (Q6; ok. 5,5 min):

```powershell
git grep -n timeout-minutes .github/workflows
pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest *> "$env:TEMP\gates-selftest.log"
$LASTEXITCODE
Select-String -Path "$env:TEMP\gates-selftest.log" -Pattern 'edge-ansi-version-line|edge-no-version-line|step-timeout|SELFTEST'
```

P6, testy L3 `login.html` w headless Edge (Q7; ok. 1 min):

```powershell
cd web
npm ci
npm run contracts
npm run build:shell
npm run test:edge -- page/edge/netflix-browsing.edge.test.ts -t "login.html"
cd ..
```

P7, plan pierwszego żywego biegu (Q8; ok. 30 s; nic nie startuje):

```powershell
pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan
(Get-Content tools/coverage-map.json -Raw | ConvertFrom-Json).items | Where-Object excluded | ForEach-Object { "$($_.id) $($_.excluded)" }
pwsh -NoProfile -File tools/check-browserhost-cdp-reset.ps1 -SelfTest
pwsh -NoProfile -File tools/test-coverage-map.ps1 -SelfTest
```

P8, self-test skryptu biegu z pomiarem czasu (Q9; ok. 3 min; po `dotnet build` z P4, bez niego przypadek `l5-dotnet-real-command-runs-under-mtp` jest czerwony, DW-550):

```powershell
$t = Get-Date
pwsh -NoProfile -File tools/live-run.ps1 -SelfTest *> "$env:TEMP\live-run-selftest.log"
"exit=$LASTEXITCODE secs=$([int]((Get-Date) - $t).TotalSeconds)"
Select-String -Path "$env:TEMP\live-run-selftest.log" -Pattern 'prepare-failed|call-limit|match-win32|pipeline-gate-mutex-held|^CASE FAIL|^SELFTEST'
```

P9, moduł checków i wczesne wyjścia (Q10; ok. 2,5 min):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop *> "$env:TEMP\ccm.log"
$LASTEXITCODE
Select-String -Path "$env:TEMP\ccm.log" -Pattern '^CASE FAIL|^NODESKTOP|^DEFERRED|early-exit-step-lines|step-seam-copies|run-cleanup-handler-throws|input-hook'
Get-Content "$env:TEMP\ccm.log" -Tail 1
pwsh -NoProfile -File tools/check-dpad-verdict.ps1
pwsh -NoProfile -File tools/check-browserhost-e2e.ps1 -SelfTest
pwsh -NoProfile -File tools/check-native-tracer.ps1 -SelfTest
```

P10, pomoc `check-netflix-dpad` (Q11; kilka sekund):

```powershell
Get-Help ./tools/check-netflix-dpad.ps1 -Full | Out-String -Stream | Select-String 'backlog-40|DW-540'
git grep -n "The map has no" -- tools/check-netflix-dpad.ps1
```

## Decyzje (auto) do ewentualnego cofnięcia

Każdą możesz cofnąć w odpowiedzi przy Q12 (podaj numer i co ma być zamiast). Źródło każdej to Notes pliku ticketu albo handoff Backlog Leada.

| # | Decyzja | Ticket |
|---|---|---|
| D1 | `gamepadHome` nie dostaje `long`; Home pada nie otwiera menu Start. | 29 |
| D2 | Dwa naciśnięcia Home w odstępie poniżej 250 ms to jedno; Home nie ma `repeat`. Krótki Home przychodzi po zwolnieniu przycisku (ryzyko `medium`: wyjście awaryjne do shella działa później). | 29 |
| D3 | Tryb aplikacji Moonlight tylko wtedy, gdy brak **obu** pól `host` i `app`; jedno pole to błąd configu. | 30 |
| D4 | Okno Qt Moonlight liczy się jako udany start; zamknięcie streamu nie kończy kafelka. D-pad i OK przechodzą do listy hostów Moonlight. | 30 |
| D5 | Wartość `update.channel` musi mieć dokładnie małe litery; czytane jest tylko 30 ostatnich wydań, bez stronicowania; brak przełącznika w UI. | 31 |
| D6 | `--check-config` używa kodu 6 (bez nowego kodu); folder jest opcjonalny; tryb nie pisze logu; AD-13 bez zmiany. | 34 |
| D7 | `--latest` dla każdego stabilnego tagu, także łatki na `release/*`. | 33 |
| D8 | Artefakt logów bramki przy `failure() \|\| cancelled()` (odstępstwo od tekstu AD-20; aktualizacja u Winstona). Limity kroków ok. 2× czas na runnerze. | 37 |
| D9 | Ticket uznany za skończony przy merge'u, choć kryterium 2 pod obciążeniem nie przeszło w pełni (2 z 10 biegów czerwone na sprzątaniu Edge, DW-484). | 36 |
| D10 | `prepare-failed` Lead ponawia jak `busy`: do 3 prób na SHA. | 39 |
| D11 | Kroki osk F5 i dpad 17 wykluczone polem `excluded` (DW-539, DW-540), bez zmiany ich scenariuszy. | 40 |
| D12 | `check-netflix-dpad` biegnie w żywym biegu dwa razy (bez i z `-EpisodePrompts`): więcej czasu i więcej ruchu na koncie Netflix. | 41 |
| D13 | Przypadek pulpitu haka rusza myszą o ±4 px i biegnie ostatni; DW-515 zostaje otwarty do pomiaru na żywo (DW-549: bez flagi wstrzyknięcia L5 kończy się `user-returned`). | 43 |
| D14 | `Start-Elevated` startuje proces przez `Process.Start`, bo `Start-Process` gubi kod błędu Win32. | 46 |
| D15 | Wyjątek akcji porządkowej daje problem `cleanup: <tekst>`, a następne akcje biegną (zmiana zachowania). Merge mimo `GATE FAIL` na znanym kruchym teście L3 (DW-566). | 47 |
| D16 | Bramki integracyjne: 40+39+42+44 pod jedną bramką (`33361e58`) i 43+48 pod jedną bramką (`fb933e97`), zamiast bramki na ticket. | 39, 40, 42, 43, 44, 48 |
| D17 | Pomoc cytuje DW-540 (otwarty wpis kroku 17), nie DW-503 z tekstu ticketu, i poprawia drugie fałszywe zdanie. | 48 |

## Szybki odbiór, 2026-12-23, HEAD 3b1f8319, ALDER

Kryterium: Q1–Q11 przechodzą, gdy widzisz wynik z kolumny „Jak ma działać”. Q1, Q2 i część GitHub punktu Q3 bez sprzętu albo usługi to `n/a` z powodem, nie błąd (E1). Q12 przechodzi, gdy żadnej decyzji (auto) nie cofasz; cofnięcie to decyzja, nie błąd ticketu.

| # | Funkcja | Jak ma działać | Jak sprawdzić | Done when |
|---|---|---|---|---|
| Q1 | Długie Home otwiera menu Start (id 29) | Krótki Home (zwolniony przed 600 ms) wraca do ekranu głównego MediaStation po zwolnieniu przycisku. Home trzymany ok. 1 s otwiera menu Start Windows, a MediaStation nie wraca do ekranu głównego. Home z klawiatury nad cudzym oknem nic nie robi w MediaStation. | Potrzebny pilot G20S Pro z dongle (najlepiej UM760). Uruchom aplikację z P1 albo zainstalowaną. Naciśnij krótko Home 10 razy, z Netflixa, Moonlight i pulpitu: za każdym razem ekran główny. Przytrzymaj Home ok. 1 s nad shellem, Netflixem, Moonlight i pulpitem: menu Start, bez powrotu do ekranu głównego. Potem P3: wpisy `action` z `"home"` i `"long"` oraz `keyInjection`. Bez pilota: `n/a`. | 1–6 |
| Q2 | Kafelek „PC” otwiera aplikację Moonlight (id 30) | Kafelek otwiera listę hostów Moonlight, bez streamu. Stream po Home i powrocie do kafelka wraca. Zamknięcie streamu skrótem Moonlight zostawia okno Moonlight na wierzchu, bez shella. Zamknięcie okna Moonlight wraca do ekranu głównego z ramką na kafelku. | Potrzebny host Moonlight. Zrób kopię `%LOCALAPPDATA%\MediaStation\config\apps.json`. Dodaj wpis `{"type":"moonlight","id":"moonlight-pc","category":"game","title":"PC","icon":"pc.png"}` (bez `host` i `app`, jak w `tools/samples/config/apps.json`). Uruchom aplikację ponownie. Otwórz „PC”, uruchom stream, naciśnij Home, wróć do kafelka, zamknij stream, zamknij okno Moonlight. Przywróć kopię `apps.json`. Bez hosta: `n/a`. | 1–5 |
| Q3 | Kanał aktualizacji `prerelease` (id 31) | Wartość spoza `release` i `prerelease` to błąd configu `$.update.channel`. Z `prerelease` aplikacja proponuje nowsze wydanie `-rc`. Powrót na `release` z wersji `-rc` nie proponuje starszej wersji. | Na ALDER: P2, folder `channel`. Oczekiwane: linia `settings.json: $.update.channel: ...`, `exit=6`. Na UM760 (nieobowiązkowo, gdy na GitHubie jest wydanie `-rc` nowsze od zainstalowanego): w `settings.json` ustaw `"update": { ..., "channel": "prerelease" }`, uruchom ponownie; na ekranie głównym pojawia się przycisk aktualizacji, a w logu `updateCheck` z `"channel":"prerelease"` i `updateAvailable`. Bez wydania `-rc`: część GitHub `n/a`. | 1, 3, 5 |
| Q4 | Sprawdzenie configu bez startu aplikacji (id 34) | Dobry config: `config ok: <ścieżka>`, kod 0. Zły config: jedna linia `<plik>: <ścieżka JSON>: <powód>` na błąd, kod 6. Brak okna i brak nowego pliku logu. | P2. Oczekiwane: `ok` daje `config ok: ...\ok` i `exit=0`; `channel` daje linię `settings.json: $.update.channel: ...` i `exit=6`; `unknown` daje `settings.json: $.x: nieznane pole ...` i `exit=6`. Oceń polskie znaki w tych liniach (E7): czy czytasz „zła wartość albo typ”, czy znaki są zniekształcone. | 1–5 |
| Q5 | Wydanie: tag spoza `master` stop, stabilne „Latest” (id 33) | Testy tekstu `release.yml` przechodzą. Przy następnym wydaniu krok „Check that the tag is on master or a release branch” przechodzi dla tagu z `master`, a wydanie stabilne ma znak „Latest”. | P4, pierwsze `dotnet test`. Oczekiwane: `failed: 0` (w biegu tej sesji `total: 170`). Opcjonalnie przeczytaj `.github/workflows/release.yml:43` i `:124` oraz `docs/release.md:181-205` (najpierw push gałęzi, potem tagu: `git push --atomic origin master v1.2.3`). Część GitHub sprawdzisz przy następnym wydaniu. | 1–7 |
| Q6 | Bramka CI: log, kolory ANSI, limity kroków, 90 min (id 37, 38) | Strażnik przyjmuje linię `EDGE version=` w kolorach ANSI i odrzuca log bez tej linii. Zawieszony krok kończy się `GATE FAIL`. `ci.yml` i `release.yml` mają `timeout-minutes: 90`. Po czerwonym albo anulowanym biegu CI na GitHubie jest artefakt `gate-logs-ci-<próba>`. | P5. Oczekiwane: dwie linie `timeout-minutes: 90`; `$LASTEXITCODE` = `0`; `PASS selftest edge-ansi-version-line: exit 0, GATE PASS`, `PASS selftest edge-no-version-line: exit 1, GATE FAIL`, `PASS selftest step-timeout: exit 1, GATE FAIL`, `SELFTEST PASS (55 cases)`. Artefakt zobaczysz tylko przy czerwonym biegu CI. | 37: 2–6; 38: 1–6 |
| Q7 | Stabilne testy (id 32, 35, 36, 44) | Testy, które bywały czerwone na runnerze CI, przechodzą na zwykłej maszynie, bez ponowień. | P4 (trzy ostatnie `dotnet test`) i P6. Oczekiwane: `MoonlightHostTests` `failed: 0` (129 testów), `SuperviseStartInfoTests` `failed: 0` (8), `ForeignDocument_without_hello_close_from_the_menu...` `failed: 0` (1); `login.html` `Tests  5 passed`. Komunikat `Edge cleanup failed ... did not exit` pod obciążeniem to znany DW-484, nie ten bug. | 32: 1–5; 35: 1–5; 36: 2–5; 44: 1–5 |
| Q8 | Plan pierwszego żywego biegu (id 40, 41, 46) | Skrypt pokazuje plan i nic nie startuje. `check-netflix-dpad` ma dwa wywołania (bez i z `-EpisodePrompts`). `check-browserhost-cdp-reset` jest pominięty jako `needs-person`. Dwa znane czerwone kroki mają `excluded`. Tylko odmowa UAC (błąd 1223) daje `needs-person`. | P7. Oczekiwane: `PLAN RUN tools/check-netflix-dpad.ps1` i `PLAN RUN tools/check-netflix-dpad.ps1 -EpisodePrompts`; `PLAN SKIP needs-person tools/check-browserhost-cdp-reset.ps1 -AppId netflix -Port 9224`; ostatnia linia `PLAN invocations=35 run=33 skip=2 bad=0 l5=2`; potem `check-netflix-dpad#17 DW-540` i `check-osk-netflix#F5 DW-539`; `CASE PASS step 3: a declined UAC prompt is needs-person`, `CASE PASS step 3: a Win32 error other than 1223 is FAIL`, `VERDICT PASS`; `SELFTEST PASS: 208 cases`. | 40: 2–4; 41: 1, 3–5; 46: 1–4 |
| Q9 | Skrypt biegu: `prepare-failed`, hak wejścia, krótszy self-test (id 39, 43, 45) | Self-test skryptu biegu przechodzi w ok. 3 min (przed ticketem 45: ok. 6 min). Porażka przygotowania drzewa daje `prepare-failed`, a dowód kroku po limicie wywołania nazywa limit. Offsety i bity flag haka zgadzają się z Win32. | P8. Oczekiwane: `exit=0`, `secs` ok. 170–200 (bieg tej sesji: 182 s); `CASE PASS break-rule-prepare-failed-is-red`, `CASE PASS start-build-step-time-limit-is-prepare-failed`, `CASE PASS start-call-limit-names-the-limit-in-evidence`, `CASE PASS input-hook-flags-offsets-match-win32`, `CASE PASS input-event-injected-bits-match-win32`, `CASE PASS pipeline-gate-mutex-held`; żadnej linii `CASE FAIL`; `SELFTEST PASS: 283 cases` (albo więcej, gdy późniejsze tickety dopiszą przypadki). | 39: 1–4, 6; 43: 1–2, 5; 45: 1–4 |
| Q10 | Moduł checków i wczesne wyjścia (id 42, 47) | Wszystkie przypadki modułu przechodzą; dwa przypadki pulpitu haka są pominięte przez `-NoDesktop`. Wczesne wyjście trzech checków drukuje linie `STEP <id> FAIL`. | P9. Oczekiwane: `$LASTEXITCODE` = `0`; żadnej linii `CASE FAIL`; `NODESKTOP excluded=10`, `DEFERRED excluded=0`; `CASE PASS early-exit-step-lines`, `CASE PASS step-seam-copies`, `CASE PASS run-cleanup-handler-throws`; `CASE SKIP input-hook-sendinput-injected: -NoDesktop`; ostatnia linia `All module cases passed.`; potem `All verdict cases passed.`, `CASE PASS early exit: unknown phase`, `CASE PASS early exit: a top-level exception`. | 42: 1–5; 47: 2–5 |
| Q11 | Pomoc `check-netflix-dpad` o polu `excluded` (id 48) | Pomoc mówi, że lista wykluczeń jest w mapie, i podaje stan z 2026-12-22: krok 17 z DW-540. Fałszywego zdania „The map has no …” nie ma. | P10. Oczekiwane: linie z `On 2026-12-22 (backlog-40) one item` i `check-netflix-dpad#17` with DW-540; `git grep` bez wyniku. | 1–4 |
| Q12 | Decyzje (auto) ticketów | Decyzje D1–D17 zostają, chyba że któraś jest dla ciebie zła. | Przeczytaj tabelę „Decyzje (auto) do ewentualnego cofnięcia”. Odpowiedz „zostają” albo podaj numer i co ma być zamiast. | — |

| # | Wynik | Dowód |
|---|---|---|
| Q1 | | |
| Q2 | | |
| Q3 | | |
| Q4 | | |
| Q5 | | |
| Q6 | | |
| Q7 | | |
| Q8 | | |
| Q9 | | |
| Q10 | | |
| Q11 | | |
| Q12 | | |

## Werdykty

Werdykt każdego ticketu wpisujesz ty (albo sesja odbioru z twoich słów): `accepted`, `rejected` albo `not-tested`. „Podstawa” to punkty, które obejmują ticket (propozycja tej sesji).

| Tracker | Ticket | Werdykt | Podstawa |
|---|---|---|---|
| MED-14 | backlog/backlog-29 | | Q1, Q12 (D1, D2) |
| MED-43 | backlog/backlog-30 | | Q2, Q12 (D3, D4) |
| MED-44 | backlog/backlog-31 | | Q3, Q12 (D5) |
| MED-88 | backlog/backlog-32 | | Q7 |
| MED-89 | backlog/backlog-33 | | Q5, Q12 (D7) |
| MED-90 | backlog/backlog-34 | | Q4, Q12 (D6) |
| MED-91 | backlog/backlog-35 | | Q7 |
| MED-146 | backlog/backlog-36 | | Q7, Q12 (D9) |
| MED-148 | backlog/backlog-37 | | Q6, Q12 (D8) |
| MED-150 | backlog/backlog-38 | | Q6 |
| MED-152 | backlog/backlog-39 | | Q9, Q12 (D10, D16) |
| MED-153 | backlog/backlog-40 | | Q8, Q12 (D11, D16) |
| MED-154 | backlog/backlog-41 | | Q8, Q12 (D12) |
| MED-155 | backlog/backlog-42 | | Q10, Q12 (D16) |
| MED-156 | backlog/backlog-43 | | Q9, Q12 (D13, D16) |
| MED-157 | backlog/backlog-44 | | Q7, Q12 (D16) |
| MED-159 | backlog/backlog-45 | | Q9 |
| MED-158 | backlog/backlog-46 | | Q8, Q12 (D14) |
| MED-160 | backlog/backlog-47 | | Q10, Q12 (D15) |
| MED-161 | backlog/backlog-48 | | Q11, Q12 (D16, D17) |
