---
title: 'Domyślny port CDP Netflixa nie koliduje z portem 9222 klienta agenta'
type: 'chore'
ticket: '36'
created: '2026-11-07'
status: 'built'
baseline_revision: 'b906bf24c3882876dc08c1492d570c10747e497b'
route: 'oneshot'
route_source: 'auto'
risk: 'low'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred:
  - summary: >-
      An installed apps.json on another machine (e.g. ALDER) that still puts the netflix tile on 9222 keeps failing with portInUse while Nimbalyst runs.
    evidence: |-
      The ticket changes repo defaults only and leaves installed configs alone by design; UM760's installed apps.json already has netflix on 9224 (read 2026-11-07). ALDER's installed config was not checked; nothing in the repo migrates or warns about it.
    location: >-
      %LOCALAPPDATA%\MediaStation\config\apps.json (per machine)
    severity: low
  - summary: >-
      The AGENTS.md Sessions sentence no longer says that 9222 belongs to the agent client and does not say which apps.json it means.
    evidence: |-
      The new wording points to the netflix tile's cdpPort in apps.json, as the ticket asks; a later check script could still pick 9222 because no instruction reserves it. The fix edits an agent-context file, so it is deferred to the owner of AGENTS.md (another session is editing it in the main checkout).
    location: >-
      AGENTS.md:28
    severity: low
---

<intent-contract>

## Intent

**Problem:** Domyślny kafelek `netflix` (przykładowy `apps.json`) i domyślne porty kontroli `tools/check-browserhost-*` to 9222, a ten port trzyma Nimbalyst (klient agenta), więc przy otwartej sesji agenta kafelek nie startuje (`browserStartFailed {portInUse}`, P0.4 odbioru 2026-11-06 na UM760).

**Approach:** Nowy domyślny port kafelka `netflix` to 9224 (decyzja użytkownika 2026-11-06, port wybrany przez Sofię 2026-11-07 (auto): wolny i działający na UM760, w zakresie AD-11 9220–9239, poza portami kontroli 9235–9239). Zmienić każde miejsce w repo, które podaje 9222 jako port kafelka `netflix`, i zdanie o porcie Edge w AGENTS.md „Sessions”; walidacja configu, zakres AD-11 i zachowanie BrowserHost bez zmian.

</intent-contract>

## Tasks & Acceptance

**Execution:**
- [x] `tools/samples/config/apps.json` -- `cdpPort` kafelka `netflix` 9222 → 9224.
- [x] `tests/MediaStation.Core.Tests/ConfigValidationTests.cs` -- w `Sample_config_files_are_valid` asercja, że kafelek `netflix` przykładu ma `CdpPort` 9224 (strażnik regresji domyślnego portu).
- [x] `tools/check-browserhost-reconnect.ps1`, `tools/check-browserhost-tracer.ps1` -- domyślne `-CdpPort` 9224.
- [x] `tools/check-browserhost-cdp-reset.ps1` -- domyślne `-Port` 9224 i `.EXAMPLE` z `-Port 9224`; self-test kolejności bajtów (`ConvertTo-NetworkPort -Value 9222`) zostaje, bo 9222 jest tam dowolną liczbą.
- [x] `tools/check-home-s10.ps1` -- `cdpPort` 9224 w obu kafelkach `restore-*` z `service = 'netflix'` (edge, chrome).
- [x] `AGENTS.md` -- w „Sessions” tylko zdanie „Edge on port 9222” → port kafelka `netflix` z `apps.json`; nic więcej (plik edytuje równolegle inna sesja w głównym checkoucie).

**Acceptance Criteria:**
- Given repo po zmianie, when szukam `9222` w `src`, `tools`, `web`, `tests` i dokumentacji poza BMad, then nie ma portu kafelka `netflix` poza wyjątkami z Implementation Notes.
- Given `dotnet test`, when przebieg się kończy, then przechodzi, w tym `Sample_config_files_are_valid` z portem 9224 (jedyny dopuszczalny czerwony to DW-149).
- Given każdy zmieniony `.ps1`, when parsuje go parser PowerShell, then nie ma błędów.
- Given UM760 z Nimbalyst na 9222, when uruchamiam `tools/check-browserhost-reconnect.ps1` z domyślnym portem, then kafelek startuje na 9224 i skrypt kończy się kodem 0 (bez sesji Netflixa albo przy blokadzie pomiaru: nie dotyczy z powodem).

## Implementation Notes

Oneshot: ok. 10 zmienionych linii w 6 plikach, zmiana mechaniczna (wartość domyślna portu i jedno zdanie). Maszyna: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`, sprawdzone poleceniem z AGENTS.md 2026-11-07).

Wyjątki ustalone przy planowaniu (9222 zostaje):
- testy w `tests/MediaStation.Core.Tests` (`BrowserHostTests*`, `ConfigValidationTests`, `Orchestrator*`, `Smoke*`, `AppIcons`, `ShellSnapshotFactory`, `BrowserProfileMatchTests`) budują własne `WebApp`/JSON i używają 9222 jako dowolnego portu; nie czytają przykładowego configu (ticket: „może zostać”);
- `tools/samples/config/invalid/apps-duplicate-port.json` -- próbka błędu duplikatu portu, 9222 dowolny, test oczekuje komunikatu z „9222”;
- `src/MediaStation.App/Hosts/Browser/BrowserLaunch.cs:95` -- komentarz-przykład dopasowania (`9222` nie pasuje do `92220`), nie port kafelka;
- `tools/check-browserhost-cdp-reset.ps1` self-test kolejności bajtów;
- artefakty BMad (`_bmad-output`): plany, retro, plany odbioru, `deferred-work.md` i research to zapis stanu z ich daty; nie są dokumentacją do aktualizacji. Dwa żywe zdania o 9222 poza tym wpisem: `epic-osk/epic-osk.md` Constraints („Edge na 9222”, odbicie zdania z AGENTS.md) -- plik ticketu innej epiki, której ta sesja nie zmienia; P0.4 planu odbioru `epic-netflix-dpad-um760-acceptance.md` -- należy do sesji `fp-acceptance`. Oba idą do handoffu jako Open.

Implementacja (2026-11-07, UM760): zmienione `tools/samples/config/apps.json`, `tools/check-browserhost-reconnect.ps1`, `tools/check-browserhost-tracer.ps1`, `tools/check-browserhost-cdp-reset.ps1` (domyślne `-Port` i `.EXAMPLE`), `tools/check-home-s10.ps1` (2 kafelki `restore-*`), `AGENTS.md` (jedno zdanie w „Sessions”: „Edge on the `netflix` tile's `cdpPort` from `apps.json`”), `tests/MediaStation.Core.Tests/ConfigValidationTests.cs` (asercja 9224 w `Sample_config_files_are_valid`). Opisy skryptów nie miały innych wzmianek o 9222. Bez niespodzianek; pliki skryptów i `apps.json` mają w repo LF, zachowane.

Dowody (UM760, `MEDIASTATION`/`F7BSI`/`EliteMini Series`, 2026-11-07):
- `rg 9222` w `src tools web AGENTS.md`: tylko `BrowserLaunch.cs:95` (komentarz), `check-browserhost-cdp-reset.ps1:145` (self-test bajtów), `samples/config/invalid/apps-duplicate-port.json` (2×); w `tests` tylko porty dowolne z wyjątków.
- Parser PowerShell (pwsh 7 i Windows PowerShell 5.1) dla 4 skryptów: 0 błędów.
- `dotnet test`: 2711/2711 zielone (Core 54 s, App 4,6 s); DW-149 tym razem nie wystąpił.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`: exit 0 (EXE 23:45:07 czasu lokalnego).
- Przed żywą kontrolą: 9222 słucha `Nimbalyst` (pid 13580), 9224 wolny, brak `MediaStation`, brak `foreground.lock` i zadania `MediaStation-PauseMeasure`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-reconnect.ps1` (domyślny port): exit 0, `PASS`. Log `%LOCALAPPDATA%\MediaStation\logs\mediastation-2026-11-07.jsonl`: `appLaunch` z `--remote-debugging-port=9224` i `cdpConnected {appId: netflix, cdpPort: 9224}` (22:45:19Z), `pageHello webdriver=false`, `cdpLost` po 30,01 s, Home przed i po limicie pokazuje shell (110 ms, 75 ms). Dowody: `%LOCALAPPDATA%\MediaStation\logs\browserhost-reconnect-evidence-20261107-224512\` (`before-limit.png`, `after-limit.png`, `after-limit-home.png`, `measurements.jsonl`); `before-limit.png` pokazuje shell z kafelkiem Netflix „W tle · wstrzymane”, obraz bez zaniku (objaw 7.33 nie wystąpił). Po przebiegu 9222 nadal trzyma Nimbalyst, 9224 wolny, żaden `MediaStation` nie działa.

## Plan Change Log

## Review Triage Log

### 2026-11-07 — Review pass
- verdicts: 20 findings — high 0, medium 0, low 11, false 9, maybe-false 0
- findings:
  - `low` `reject` (blind) Żywa kontrola dowodzi tylko domyślnego portu skryptu, nie zainstalowanego configu; plan nie ma dowodu, że `apps.json` UM760 ma 9224 — poprawka to edycja planu tej budowy (reguła: reject); sprawdzone mimo to: zainstalowany `apps.json` UM760 ma `netflix` na 9224, `LastWriteTime` 2026-11-06 23:07 (kontrola przywróciła go bez zmian), zapisane w Auto Run Result.
  - `low` `defer` (blind) Zainstalowany config na ALDER może mieć 9222 — nie wynika z tej zmiany (intent zostawia configi maszyn), w `deferred`.
  - `low` `defer` (blind) Zdanie AGENTS.md traci powód (9222 = klient agenta) i nie mówi, który `apps.json` — poprawka edytuje plik kontekstu agenta, w `deferred`.
  - `low` `patch` (blind) Asercja testu wybiera kafelek po pozycji `Apps[0]` — teraz `Assert.Single(config.Apps.Apps, a => a.Id == "netflix")`.
  - `low` `reject` (blind) `check-browserhost-cdp-reset.ps1` mógłby czytać port z zainstalowanego configu — ticket wprost każe zmienić domyślne `-Port` na 9224; czytanie configu dodaje gałąź, a na maszynie z innym portem skrypt kończy się głośno kodem 2 (could not run) i przyjmuje `-Port`.
  - `low` `reject` (blind) Domyślne porty 3 skryptów `check-browserhost-*` bez strażnika — skrypty nie mają self-testu domyślnych parametrów; strażnik to nowa powierzchnia, regresja mało prawdopodobna; `check-home-s10` dostał strażnika (patch niżej).
  - `low` `reject` (blind) P0.4 planu odbioru i `epic-osk.md` Constraints nadal mówią o 9222 — poza zakresem z epiki: plan odbioru należy do sesji `fp-acceptance` (Notes epiki 2026-11-07), a `epic-osk.md` to plik ticketu, którego build nie zmienia; idą do handoffu jako Open.
  - `false` `reject` (blind) Inwentarz pomija `tools/bug23-monitor.ps1` (już 9224) — narzędzie diagnostyczne 7.33 używało tego portu i profilu `netflix` co kafelek UM760 już przed zmianą; konflikt portu zgłasza głośno jego preflight i BrowserHost (`portInUse`), nic nowego się nie psuje.
  - `false` `reject` (blind) Zaznaczenia zadań i pusty Triage Log — log pisze ten krok, zaznaczenia uzupełnione przy Finalize; to nie defekt zmiany.
  - `low` `reject` (edge) `cdp-reset` przy zainstalowanym configu z 9222 kończy się kodem 2 — jak wyżej: głośne could-not-run z `-Port` do nadpisania, intent nakazuje domyślne 9224.
  - `low` `patch` (edge) Strażnik testu po pozycji — ta sama poprawka co w blind.
  - `low` `reject` (edge) `check-home-s10` przy zajętym 9224 raportuje FAIL zamiast could-not-run — zachowanie sprzed zmiany (wcześniej tak samo dla 9222, który zawsze trzymał Nimbalyst); guard to nowa gałąź, sytuacja rzadka.
  - `low` `defer` (edge) Zainstalowany `apps.json` nie jest migrowany — UM760 ma już 9224 (sprawdzone); inne maszyny: ten sam wpis `deferred` co ALDER.
  - `low` `patch` (verification-gap) Self-test `check-home-s10` nie sprawdza `cdpPort` kafelków `restore-*` — dopisany `cdpPort` do oczekiwań edge, chrome i desktop (`.../9224`); `-SelfTest` exit 0.
  - `false` `reject` (verification-gap, other) `bug23-monitor` dzieli port z kafelkiem — sam reviewer: obserwacja, konflikt jest zgłaszany głośno.
  - `false` `reject` (intent) Zdanie AGENTS.md bez numeru (R1 vs R2) — zgodne z „na port z `apps.json`”; brak złego wyniku.
  - `low` `reject` (intent) Zakres wyszukiwania pomija `_bmad-output`, `epic-osk.md` rozjeżdża się z AGENTS.md — jak wiersz blind o P0.4: poza zakresem z epiki i reguły workflow, Open w handoffie.
  - `false` `reject` (intent) Asercja po pozycji — duplikat wiersza blind, poprawione tam (patch).
  - `false` `reject` (intent) Żywa kontrola nie czyta przykładowego configu — `verify` ticketu nazywa dokładnie tę kontrolę z domyślnym portem; przykładowy config pokrywa `Sample_config_files_are_valid`.
  - `false` `reject` (intent) Configi użytkowników z 9222 nadal padają (R4) — intent celowo ich nie zmienia; ryzyko innych maszyn już w `deferred`.

## Verification

**Commands:**
- `rg -n 9222 src tools web tests AGENTS.md` -- expected: tylko wyjątki z Implementation Notes.
- `dotnet test` -- expected: zielony (albo jedynie DW-149 czerwony).
- `[System.Management.Automation.Language.Parser]::ParseFile` dla 4 skryptów -- expected: 0 błędów.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-reconnect.ps1` (po `dotnet publish`) -- expected: exit 0, `cdpConnected` na 9224 w logu.

## Auto Run Result

Status: built (2026-11-07, UM760).

Zmiana: domyślny port CDP kafelka `netflix` to 9224 zamiast 9222 (który trzyma Nimbalyst) w przykładowym configu, domyślnych parametrach kontroli i kafelkach `restore-*`; AGENTS.md „Sessions” wskazuje port z `apps.json`. Walidacja configu, AD-11 i BrowserHost bez zmian.

Pliki:
- `tools/samples/config/apps.json` — `netflix.cdpPort` 9224.
- `tools/check-browserhost-reconnect.ps1`, `tools/check-browserhost-tracer.ps1` — domyślne `-CdpPort` 9224.
- `tools/check-browserhost-cdp-reset.ps1` — domyślne `-Port` 9224 i `.EXAMPLE`.
- `tools/check-home-s10.ps1` — kafelki `restore-edge`/`restore-chrome` na 9224; self-test sprawdza `cdpPort` kafelków edge, chrome i desktop.
- `tests/MediaStation.Core.Tests/ConfigValidationTests.cs` — `Sample_config_files_are_valid` sprawdza 9224 kafelka `netflix` (po `Id`).
- `AGENTS.md` — tylko zdanie o porcie Edge w „Sessions”.

Review (thorough, 4 lensy): 20 ustaleń; 2 patche (`low`: strażnik testu po `Id`, self-test `check-home-s10` z `cdpPort`), 2 odroczone (`low`: configi innych maszyn, brzmienie AGENTS.md), 16 odrzuconych z powodem w Triage Log (9 `false`, 7 `low` poza zakresem albo z zachowaniem nakazanym przez ticket).

followup_review_recommended: false — patche tylko `low` (0 high, 0 medium).

Weryfikacja po patchach: parser PowerShell 0 błędów; `tools/check-home-s10.ps1 -SelfTest` exit 0 (`1/web/restore-edge/edge/9224`, `restore-chrome/chrome/9224`, `restore-desktop/edge/9224`); `dotnet test` 2711/2711 (DW-149 nie wystąpił). Żywa kontrola `check-browserhost-reconnect.ps1` (exit 0, `cdpConnected` na 9224 przy Nimbalyst na 9222) była przed patchami; patche dotykają tylko testu i self-testu, nie ścieżki tej kontroli, więc jej nie powtarzano. Zainstalowany `%LOCALAPPDATA%\MediaStation\config\apps.json` UM760: `netflix` 9224, `chrome-test` 9223, `LastWriteTime` 2026-11-06 23:07 (kontrola go nie zmieniła).

Wyjątki 9222 (zostają): testy z dowolnym portem, `samples/config/invalid/apps-duplicate-port.json`, komentarz `BrowserLaunch.cs:95`, self-test bajtów w `check-browserhost-cdp-reset.ps1:145`, artefakty `_bmad-output` (zapis historyczny).

Ryzyka resztkowe / Open: `epic-osk/epic-osk.md` Constraints („Edge na 9222”) i P0.4 planu odbioru (`epic-netflix-dpad-um760-acceptance.md`, „port 9222 wolny, zamknąć Nimbalyst”) są nieaktualne, a należą do innych właścicieli (Sofia, `fp-acceptance`); config ALDER niesprawdzony.
