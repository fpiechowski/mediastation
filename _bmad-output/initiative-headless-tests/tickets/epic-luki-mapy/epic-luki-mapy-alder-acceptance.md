---
epic: epic-luki-mapy
type: acceptance-plan
machine: ALDER
base_head: 51385f4f
created: 2026-12-23
status: planned
mode: quick
superseded_by: _bmad-output/releases/acceptance-0.4.0-dev.4-um760.md
verdict: accepted
---

# Odbiór epic-luki-mapy na ALDER: plan

> **Zastąpiony 2026-12-25.** Nie odbieraj tym plikiem. Wszystko nieodebrane odbierasz jednym planem: [odbiór zbiorczy na UM760](../../../releases/acceptance-0.4.0-dev.4-um760.md).
>
> **Odebrany 2026-12-26.** `verdict: accepted` z [odbioru zbiorczego na UM760](../../../releases/acceptance-0.4.0-dev.4-um760.md). Wyniki i werdykty ticketów są tylko tam. Tabele w tym pliku zostają puste.

Odbiór piątej epiki inicjatywy `initiative-headless-tests`: „Luki mapy: test bez pulpitu albo wpis live-only” (MED-21, `covers: [R2]`). Wszystkie 10 ticketów (5.1–5.10) mają status `done` i są scalone. Retro daje werdykt maszyny `accepted-with-open-items` (2026-12-12, przed remediacją 5.9 i 5.10). To nie jest odbiór użytkownika. Epika nie jest zamknięta. Zamyka ją Sofia dopiero po słowie „accepted” użytkownika.

Ten plan to tylko część epiki 5. Jeden odbiór całej inicjatywy (`acceptance=coached`) przyjdzie później i użyje tego planu.

Plan przygotowano 2026-12-23 w trybie PREPARE, bez nadzoru, na **ALDER** (`COMPUTERNAME` = ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). `master` to `51385f4f`; to `base_head`. Sesja przygotowania tylko czytała pliki, git i mapę pokrycia. Nie uruchomiła aplikacji, Edge, żadnego `tools/check-*`, bramki, testów ani niczego na koncie Netflix. Nie zmieniła przełącznika `live_run`.

Epika dodaje testy bez pulpitu. Nie zmienia działania produktu. Jedyne zmiany `src/` to wydzielenie funkcji w 5.6 (`MoonlightCli.HostEnabledFields`) i zmiana widoczności w 5.9 (`SuperviseMode.ProcessChildLauncher` z `private` na `internal`), bez zmiany działania.

## Co odbieramy

- **Mapa pokrycia nie ma luk (R2).** Przed epiką mapa miała 15 pozycji `gap`. Każda z nich ma teraz test bez pulpitu i status `covered`. Pole `reason` każdej pozycji nazywa część, która zostaje dla żywego biegu (AD-18), na przykład prawdziwy Edge albo prawdziwy Task Scheduler.
- **Nowe testy są w bramce i w CI.** Testy epiki biegną w `tools/run-gates.ps1`. `ci.yml` woła tę samą bramkę (`-Ref ci`). Test mapy sprawdza, że każda nazwa testu z mapy jest w inwentarzu bramki jako wykonana i zaliczona.
- **Testy sprawdzają prawdziwe mechanizmy, bez pulpitu.** Prawdziwy transport CDP na gnieździe loopback (5.1). Zamknięcie kafla i restart J4 na fałszywym transporcie (5.3). Prawdziwy proces potomny bez okna i usunięcie `__COMPAT_LAYER` (5.4). `tools/install.ps1` na małym zip, z zaślepką zadań i `LOCALAPPDATA` w folderze tymczasowym (5.5). Prawdziwy nadzorca i jego dziecko (5.6).
- **Testy sprawdzają produkt, nie kopię (remediacja 5.9, 5.10).** Test M3 czyta `CompositionRoot.cs` i wymaga dokładnego wywołania `HostEnabledFields` z `config.Settings.MoonlightExe`. Test `install#6` używa launchera produktu, nie jego kopii. `InstallScriptTests` porównuje migawkę prawdziwych folderów MediaStation przed biegiem i po nim i blokuje każde polecenie Task Scheduler poza pięcioma zaślepkami.
- **Bramka nie daje przypadkowej czerwieni z wolnej maszyny (5.2).** Czekanie w testach hosta kończy się na strażniku zawieszenia 30 s albo na limicie czasu sztucznego.
- **Co znaczy „accepted”.** Projekt przyjmuje 15 pozycji `covered` jako rozstrzygnięcie luk mapy i testy epiki jako część bramki. Otwarte wpisy DW zostają u właścicieli z tabeli niżej.

## Źródła

- Epika: `epic-luki-mapy.md` (Done when 1–3, linie 25–29; Boundaries, linia 33; Notes, linie 42–51).
- Retro: `epic-luki-mapy-retrospective.md`: „Bramka końcowa” (linia 36), „(b) Do odbioru użytkownika” U1–U5 (linie 152–170), „Acceptance verdict” (linie 203–214).
- Tickety i plany: `tickets/tickets.toml` (wpisy 1–10) i plany `tickets/story-*-plan.md`; plan 5.9, `## Verification` (linia 211) i plan 5.10, `## Verification` (linia 190).
- Inicjatywa: `_bmad-output/initiative-headless-tests/initiative-headless-tests.md`, R2 (linia 31), R7 (linia 36), R9 (linia 38).
- Kod (stan `51385f4f`): `tools/coverage-map.json` (15 pozycji z tabeli w Q5), `tools/run-gates.ps1`, `.github/workflows/ci.yml`, `tools/release-manifest.ps1` (odczyt `## Werdykty`, linie 279–292).
- `deferred-work.md`: `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (wpisy w tabeli właścicieli niżej).
- Handoff Epic Leada epiki 5 nie jest już w `%TEMP%\mediastation-briefs`. SHA merge'y są z gita (trailery `Ticket:`).

## Ewidencja maszynowa

Liczby bramek są z planów ticketów i z retro, nie z tej sesji. Ta sesja nie uruchomiła bramki ani testów.

| Bieg | Kod | Wynik |
|---|---|---|
| Bramka końcowa epiki `-Ref 5.8b`, ALDER, 2026-12-12 | `bad9a29a` (kod równy `3ab0ed60`) | `GATE PASS`, `wall=1208 s`, `DOTNET passed=6406 failed=0`, `MAP covered=33 live-only=252 gap=0`, `MAPTEST PASS`, `EPICTESTS total=46 failed=0`; `ci.yml` ma jedno wywołanie `run-gates.ps1 -Ref ci`, 12 `CiWorkflowTests` PASS (retro, linie 36 i 90). |
| Bramka 5.9 `-Ref 5.9`, ALDER | `683e12d9` | `GATE PASS`, 1197 s, `MAP covered=33 live-only=252 gap=0`, `MAPTEST PASS`; mutacje M1–M3 dały czerwień (plan 5.9, linie 211 i 235). |
| Bramka 5.10 `-Ref 5.10` (bieg 3), ALDER | `315f5edc` | `GATE PASS`, 1200 s, `DOTNET passed=6417 failed=0 skipped=0 desktopExcluded=110` (plan 5.10, linia 190). Bieg 2 miał dwa niestabilne czerwone testy, zielone przy powtórzeniu (DW-489). |
| Odczyt mapy tej sesji, `51385f4f` | — | `covered=33 live-only=254`, brak `gap`. 15 pozycji epiki ma `covered` z nazwą testu (tabela w Q5). `live-only` wzrosło z 252 do 254 przez późniejsze tickety backlogu, nie przez tę epikę. |

Build aplikacji pominięty (decyzja E2 niżej).

## Decyzje tego planu (2026-12-23 (auto))

| # | Decyzja | Powód |
|---|---|---|
| E1 | Odbiór na ALDER. U1 retro (bramka na UM760) robisz na ALDER; powtórzenie na UM760 tym samym poleceniem jest nieobowiązkowe. | Brief Initiative Leada podaje ALDER. Testy epiki nie zależą od sprzętu UM760. |
| E2 | Bez buildu aplikacji. | Epika nie zmienia działania produktu. Żaden punkt poza nieobowiązkowym Q7 nie uruchamia aplikacji; Q7 używa aplikacji, którą już masz. |
| E3 | Oczekiwany czas bramki to ok. 1840 s, nie 1208 s. | Epika 6 dodała self-test skryptu biegu (ok. 555 s; plan odbioru epiki 6, decyzja D4). |
| E4 | Q3 uruchamia testy epiki osobno, kilka minut, obok pełnej bramki z Q1. | Szybki dowód bez czekania na bramkę. Gdy nie masz czasu na Q1, Q3 daje najmocniejszy dowód tej epiki. |
| E5 | `## Werdykty` ma dwie tabele: najpierw jeden wiersz na ticket (format skilla `fp-acceptance`), na końcu jeden wiersz na punkt z wymaganiem Rn (format briefu). | Skrypty wydania czytają werdykt ticketu po pozycji kolumn (`tools/release-manifest.ps1:286-291`) i dopasowują tylko `MED-n` albo ścieżkę ticketu. Brief prosi o tabelę Rn na końcu pliku. Wiersze tabeli Rn nie pasują do żadnego ticketu, więc skrypty ich nie używają. |

## Polecenia

Każde polecenie uruchamiasz w oknie PowerShell 7 (`pwsh`), w głównym checkoucie `C:\Users\fpiec\mediastation` (jego `master` zawiera `51385f4f`). Żadne z nich nie uruchamia aplikacji, Edge z oknem ani niczego na koncie Netflix. Q7 to wyjątek: tam używasz aplikacji sam.

P1, bramka (Q1; ok. 30 min). Uruchom ją, gdy żadna sesja agenta nie uruchamia bramki: w przeciwnym razie bramka czeka na mutex. Nie zamykaj okna po biegu: P2 używa zmiennej `$start`.

```powershell
cd C:\Users\fpiec\mediastation
git log -1 --format=%h
Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue
$start = Get-Date
pwsh -NoProfile -File tools/run-gates.ps1 -Ref acc-luki *> "$env:TEMP\acc-luki-gate.log"
$LASTEXITCODE
Select-String -Path "$env:TEMP\acc-luki-gate.log" -Pattern '^(GATE|DOTNET|MAP|MAPTEST) '
[int]((Get-Date) - $start).TotalSeconds
```

P2, po bramce nic nie zostaje (Q2; to samo okno, zaraz po P1; tylko odczyt):

```powershell
Get-Process MediaStation.App.Tests, PING -ErrorAction SilentlyContinue
Get-ScheduledTask -TaskName 'MediaStation*' -ErrorAction SilentlyContinue | Select-Object TaskName, Date
$roots = 'config', 'data', 'profiles', 'logs' | ForEach-Object { Join-Path "$env:LOCALAPPDATA\MediaStation" $_ }
$roots += "$env:LOCALAPPDATA\Programs\MediaStation"
Get-ChildItem $roots -Recurse -File -ErrorAction SilentlyContinue | Where-Object LastWriteTime -gt $start | Select-Object FullName, LastWriteTime
```

P3, testy epiki osobno (Q3; kilka minut; bez okien):

```powershell
cd C:\Users\fpiec\mediastation
dotnet test --project tests/MediaStation.Core.Tests --filter "(FullyQualifiedName~LoopbackCdpServerTests|FullyQualifiedName~BrowserHostTests|FullyQualifiedName~BrowserProcessLauncherTests|FullyQualifiedName~InstallScriptTests|FullyQualifiedName~TestWaitTests|FullyQualifiedName~MoonlightHostTests.A_missing_client_file)&Category!=Desktop"
$LASTEXITCODE
dotnet test --project tests/MediaStation.App.Tests --filter "FullyQualifiedName~SupervisorKillTests&Category!=Desktop"
$LASTEXITCODE
```

Gdy `dotnet test` nie przyjmie pierwszego filtra, uruchom każdą klasę osobno: `--filter "FullyQualifiedName~<klasa>&Category!=Desktop"`. Ta sesja nie uruchomiła tych poleceń.

P4, CI na GitHub (Q4): otwórz `https://github.com/fpiechowski/mediastation/actions/workflows/ci.yml` albo uruchom:

```powershell
gh run list --workflow ci.yml --branch master --limit 5
```

P5, mapa pokrycia (Q5; tylko odczyt):

```powershell
$m = Get-Content tools/coverage-map.json -Raw | ConvertFrom-Json
$m.items | Group-Object status | ForEach-Object { "$($_.Name)=$($_.Count)" }
$ids = 'check-browserhost-cdp-reset#4','check-browserhost-action#2','check-browserhost-reconnect#4','check-browserhost-restart#P3','check-browserhost-reload#3','check-browserhost-restart#P7','check-browserhost-errors#A','check-install#2','check-install#3','check-hotfix-driver#2','check-update#2','check-supervise#2','check-supervise#6','check-install#6','check-moonlight-host#M3'
$m.items | Where-Object id -in $ids | Format-List id, status, tests, reason
```

## Decyzje (auto) do ewentualnego cofnięcia (U4)

Każdą możesz cofnąć w odpowiedzi (podaj numer i co ma być zamiast). D1–D10 to lista U4 retro (linie 159–169). D11–D13 to decyzje po retro.

| # | Decyzja | Kto, gdzie |
|---|---|---|
| D1 | 15 luk dostało `covered` z częścią żywą w `reason`; nie powstała żadna nowa pozycja `live-only`. Done when 3 jest spełniony bez nowej pozycji `live-only`. | Sofia, Notes linia 46; AD-22; retro A5 |
| D2 | 5.6 zmienia `CompositionRoot.cs` i `MoonlightCli.cs` (`HostEnabledFields`, 17 linii, bez zmiany działania), choć Notes z 2026-12-06 mówiły „bez zmiany kodu produkcyjnego”. | Notes linia 50; retro A1 |
| D3 | Nadzorca testu startuje przez `DOTNET_STARTUP_HOOKS`, nie przez inicjalizator modułu. | plan 5.6; retro U4 |
| D4 | 5.4 linkuje `BrowserProcess.cs` z dublerem `Win32ProcessSnapshot`. | plan 5.4; retro U4 |
| D5 | 5.3 i 5.4 nie używają pomocnika loopback z 5.1 (5.3 ma fałszywy transport). | retro A2 |
| D6 | 5.7: ustalenie D3 zostaje w DW-431 z severity `low`, bo przypadek `lock` kosztuje ok. 8 min bramki. | plan 5.7; retro U4 |
| D7 | Czas bramki zostaje (1208 s na końcu epiki), bez follow-upu; pomiaru bazowego bez `__COMPAT_LAYER` nie ma. | Epic Lead, Notes linia 49; retro A6 |
| D8 | 5.8: jeden ponowny bieg bramki po błędzie środowiska, wpis DW-483. | Ticket Lead 5.8; retro P5 |
| D9 | 5.5: jeden ponowny bieg bramki po czerwieni od biegów obciążeniowych 5.2, bez wpisu DW w tym czasie (wpis DW-484 dopisała remediacja). | Epic Lead; retro P2 |
| D10 | DW-445–447, DW-464, DW-465, DW-471, DW-472, DW-477 przeniesione do `backlog`; DW-473 do odbioru użytkownika. | Sofia, Notes linia 47 |
| D11 | Remediacja R1 i R2 retro jako tickety 5.9 i 5.10 przed odbiorem, jeden po drugim. | Epic Lead i Sofia, Notes linia 51 |
| D12 | 5.9: M3 dostaje regułę źródłową w teście, który mapa już wskazuje, nie szew w `CompositionRoot` (`CompositionRoot.cs` nie kompiluje się w projekcie testów). | plan 5.9, linia 153 |
| D13 | 5.9: luka „nic nie przypina użycia `ProcessChildLauncher` w `SuperviseMode.Start`” idzie jako DW-488 (medium, `backlog`), nie jako ticket. | plan 5.9, linia 144; `deferred-work.md:5220` |

## Właściciele otwartych wpisów DW

Stan na `51385f4f`: każdy wpis ma `status: open`.

| Wpis (linia w `deferred-work.md`) | Severity | Właściciel | Co to znaczy dla ciebie |
|---|---|---|---|
| DW-473 (5078) | medium | odbiór użytkownika na UM760 | Obserwacja na żywym koncie: Q7, nieobowiązkowo. |
| DW-483 (5175) | low | backlog | Jednorazowa czerwień `check-run-entries [7]` na `Start-Process`. W CI to nie regresja (Q4). |
| DW-484 (5184) | low | backlog | Sprzątanie Edge w harnessie L3 pod obciążeniem CPU. |
| DW-485 (5193) | low | backlog | Sztuczny zegar `TestWait` bez bariery terminu hosta. |
| DW-486 (5202) | low | backlog | Krawędzie lintu 5.7 w `check-checks-module.ps1`. |
| DW-487 (5211) | low | backlog | Trzy osobne pomocniki sprzątania procesów w testach. Możliwe okno konsoli w `BrowserProcessLauncherTests` (Q1, Q3). |
| DW-488 (5220) | medium | backlog | Test `install#6` nie przypina użycia launchera w `SuperviseMode.Start` (D13). |
| DW-489 (5228) | low | backlog | Dwa niestabilne testy w bramce 2 ticketu 5.10. Czerwień tych testów w Q1 to ten wpis, nie regresja epiki. |

## Szybki odbiór, 2026-12-23, HEAD 51385f4f, ALDER

Kryterium: Q1–Q5 przechodzą, gdy widzisz wynik z kolumny „Jak ma działać”. Q6 przechodzi, gdy żadnej decyzji (auto) nie cofasz; cofnięcie to decyzja, nie błąd epiki. Q7 jest nieobowiązkowy: bez biegu to `n/a`, nie błąd. Gdy nie masz czasu na Q1 i Q2, Q3 wystarcza jako dowód testów; wtedy Q1 i Q2 to `n/a`.

| # | Funkcja | Jak ma działać | Jak sprawdzić | Done when |
|---|---|---|---|---|
| Q1 | Bramka z testami epiki (U1) | Bramka przechodzi. Testy epiki są w niej zielone. Mapa nie ma luk. W czasie biegu nie pokazuje się żadne okno, także okno konsoli. | Polecenie P1. Oczekiwane: `$LASTEXITCODE` = `0`; linia `GATE PASS`; `DOTNET passed=<n> failed=0` z `<n>` co najmniej 6417; `MAP covered=33 live-only=<n> gap=0` (dziś `live-only=254`); `MAPTEST PASS`. Zapisz czas (oczekiwany ok. 1840 s, E3; na końcu epiki było 1208 s). Patrz na ekran w czasie biegu: gdy pokaże się okno, podaj, jakie i kiedy. | 1, 2 |
| Q2 | Po bramce nic nie zostaje (U2) | Testy nie zostawiają procesów, nie rejestrują zadań w Harmonogramie zadań i nie piszą do twoich danych MediaStation ani do folderu instalacji. | Polecenie P2, zaraz po P1. Oczekiwane: pierwsze polecenie nic nie drukuje (brak `MediaStation.App.Tests` i `PING`); żadne zadanie `MediaStation-*` nie ma `Date` z czasu bramki; ostatnie polecenie nic nie drukuje. Każdy wydrukowany proces, zadanie albo plik podaj w odpowiedzi. | 1 |
| Q3 | Testy epiki osobno | Testy luk epiki (transport CDP, kafel i J4, proces potomny, `install.ps1`, nadzorca, M3, zegar testów) są zielone bez okna. | Polecenie P3. Oczekiwane: oba biegi kończą się kodem `0`, z `failed: 0` i bez błędów kompilacji. Nie pokazuje się żadne okno. | 1, 2 |
| Q4 | CI na runnerze GitHub (U3) | `ci.yml` uruchamia tę samą bramkę i jest zielony na `master`. | Polecenie P4. Oczekiwane: ostatni bieg `ci.yml` na `master` ma status `success`. Czerwony krok `check-run-entries [7]` na `Start-Process` to DW-483, nie regresja epiki; inne czerwone kroki podaj w odpowiedzi. | 2 |
| Q5 | Mapa bez luk i z powodami | Mapa nie ma pozycji `gap`. Każda z 15 pozycji epiki ma `covered`, nazwę testu w `tests` i `reason`, który mówi, co test sprawdza i co zostaje dla żywego biegu. | Polecenie P5. Oczekiwane: lista statusów bez `gap` (`covered=33`, `live-only=254`); 15 bloków, każdy z `status : covered`, niepustym `tests` i `reason`. Przeczytaj `reason` pozycji `check-install#6` i `check-moonlight-host#M3`: mówią, że test sprawdza produkt (launcher produktu, tekst `CompositionRoot.cs`). Oceń, czy powody są dla ciebie zrozumiałe. | 1, 3 |
| Q6 | Decyzje (auto) epiki (U4) | Decyzje D1–D13 zostają, chyba że któraś jest dla ciebie zła. | Przeczytaj tabelę „Decyzje (auto) do ewentualnego cofnięcia (U4)”. Odpowiedz „zostają” albo podaj numer decyzji i co ma być zamiast. | — |
| Q7 | Pierścień w modalu tytułu Netflix (U5, nieobowiązkowy, DW-473) | Gdy otwierasz modal tytułu, pierścień stoi na „Odtwórz”, nie na „Moja lista”. | Tylko gdy i tak używasz Netflixa w MediaStation (najlepiej na UM760): otwórz pilotem dowolny tytuł z wierszy strony głównej. Zobacz, na którym przycisku stoi pierścień. Bez biegu wpisz `n/a`. | — |

| # | Wynik | Dowód |
|---|---|---|
| Q1 | | |
| Q2 | | |
| Q3 | | |
| Q4 | | |
| Q5 | | |
| Q6 | | |
| Q7 | | |

## Werdykty

Werdykt każdego ticketu wpisujesz ty (albo sesja odbioru z twoich słów): `accepted`, `rejected` albo `not-tested`. „Podstawa” to punkty, które obejmują ticket (propozycja tej sesji).

| Tracker | Ticket | Werdykt | Podstawa |
|---|---|---|---|
| MED-94 | initiative-headless-tests/epic-luki-mapy/5.1 | | Q1, Q3, Q5 (R2) |
| MED-95 | initiative-headless-tests/epic-luki-mapy/5.2 | | Q1, Q3 (R2) |
| MED-96 | initiative-headless-tests/epic-luki-mapy/5.3 | | Q1, Q3, Q5, Q6 (D5) (R2) |
| MED-97 | initiative-headless-tests/epic-luki-mapy/5.4 | | Q1, Q3, Q5, Q6 (D4) (R2) |
| MED-98 | initiative-headless-tests/epic-luki-mapy/5.5 | | Q1, Q2, Q3, Q5, Q6 (D9) (R2) |
| MED-99 | initiative-headless-tests/epic-luki-mapy/5.6 | | Q1, Q2, Q3, Q5, Q6 (D2, D3) (R2) |
| MED-100 | initiative-headless-tests/epic-luki-mapy/5.7 | | Q1, Q6 (D6) (R2) |
| MED-101 | initiative-headless-tests/epic-luki-mapy/5.8 | | Q1, Q4, Q5, Q6 (D7, D8) (R2, R7) |
| MED-134 | initiative-headless-tests/epic-luki-mapy/5.9 | | Q1, Q2, Q3, Q5, Q6 (D12, D13) (R2) |
| MED-135 | initiative-headless-tests/epic-luki-mapy/5.10 | | Q1, Q2, Q3, Q5 (R2) |

Werdykty punktów z wymaganiami inicjatywy. Werdykt: `accepted`, `rejected` albo `not-tested`; uwaga: twoje słowa albo to, co widziałeś.

| Rn | Punkt | Werdykt | Uwaga |
|---|---|---|---|
| R2 | Q1: bramka z testami epiki, `gap=0` (U1) | | |
| R2 | Q2: po bramce nic nie zostaje (U2) | | |
| R2 | Q3: testy epiki osobno | | |
| R7 | Q4: CI na runnerze GitHub (U3) | | |
| R2 | Q5: mapa bez luk i z powodami | | |
| R2 | Q6: decyzje (auto) epiki (U4) | | |
| R9 | Q7: pierścień w modalu tytułu Netflix (U5, nieobowiązkowy, DW-473) | | |
