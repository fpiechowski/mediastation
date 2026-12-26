---
epic: epic-zywy-bieg-raz-na-epike
type: acceptance-plan
machine: ALDER
base_head: c538a80e
created: 2026-12-22
status: planned
mode: quick
superseded_by: _bmad-output/releases/acceptance-0.4.0-dev.4-um760.md
verdict: accepted
---

# Odbiór epic-zywy-bieg-raz-na-epike na ALDER: plan

> **Zastąpiony 2026-12-25.** Nie odbieraj tym plikiem. Wszystko nieodebrane odbierasz jednym planem: [odbiór zbiorczy na UM760](../../../releases/acceptance-0.4.0-dev.4-um760.md).
>
> **Odebrany 2026-12-26.** `verdict: accepted` z [odbioru zbiorczego na UM760](../../../releases/acceptance-0.4.0-dev.4-um760.md). Wyniki i werdykty ticketów są tylko tam. Tabele w tym pliku zostają puste.

Odbiór szóstej epiki inicjatywy `initiative-headless-tests`: „Żywy bieg raz na epikę” (MED-22, `covers: [R3, R4, R5, R12]`). Wszystkie 24 tickety (6.1–6.24) mają status `done` i są scalone; `master` to `c538a80e`. Retro daje werdykt maszyny `accepted-with-open-items` (po ticketcie 6.24, merge `54e6368a`). To nie jest odbiór użytkownika. Epika nie jest zamknięta. Zamyka ją Sofia dopiero po słowie „accepted” użytkownika.

Plan przygotowano 2026-12-22 w trybie PREPARE, bez nadzoru, na **ALDER** (`COMPUTERNAME` = ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Biegi tej sesji szły na `c538a80e`. Potem gałąź planu dostała merge `master` `f65c73c0` (linie `process:` X1–X7 retro: tylko skille `fp-*`, `AGENTS.md` i `_bmad/custom/fp-lead-core.toml`, bez zmian w `tools/`); odnośniki do linii w planie są sprawdzone na `f65c73c0`. Sesja przygotowania nie uruchomiła aplikacji, Edge, żadnego `tools/check-*` jako żywego checku, testu `Desktop` ani niczego na koncie Netflix. Nie zmieniła przełącznika `live_run`. `base_head` to `c538a80e`.

Epika zmienia narzędzia i flow agentów, nie produkt. Żywy bieg jeszcze nie biegł: `live_run = false`, więc skrypt odmówił dwa razy (Notes epiki, linie 82 i 86: `runId none`, werdykt `not-applicable (live run off)`). Żywa ewidencja nie istnieje. Ten odbiór sprawdza to, co działa bez żywego biegu, i przygotowuje ALDER do pierwszego biegu, który włączasz ty.

## Co odbieramy

- **Komputer jest wolny w czasie budowy ticketów.** Ticket nie uruchamia już żywego checku. Żywe checki i testy `Desktop` biegną raz na epikę, po ostatnim scaleniu, przez jeden skrypt: `tools/live-run.ps1`. Skrypt startuje tylko z głównego checkoutu i tylko gdy przełącznik `live_run` w `_bmad/custom/fp-lead-core.toml` ma wartość `true`. Przełącznik należy do ciebie; dziś ma wartość `false`.
- **Bieg nie przeszkadza ci przy komputerze.** Skrypt sprawdza przed biegiem i między pozycjami, czy nikt nie używa komputera (klawiatura i mysz, pad, powiadomienia, odtwarzanie wideo, procesy MediaStation i Moonlight, blokada ekranu). Gdy wrócisz w trakcie, skrypt przerywa pozycję jako `could-not-run user-returned`, nie jako błąd.
- **Check uruchomiony „ręcznie” przez agenta odmawia.** Każdy żywy check i każda sonda Node bez skryptu biegu kończy się `could-not-run not-under-runner`. Ty uruchamiasz check ręcznie z przełącznikiem `-Manual` (sondy Node: `--manual`).
- **Jeden raport na bieg.** Bieg pisze `report.json` i `run.jsonl` w `%LOCALAPPDATA%\MediaStation\live-runs\<runId>` i kończy się linią `LIVE-RUN green|red|could-not-run <ścieżka>`. Znany czerwony krok wyklucza tylko pole `excluded` w mapie pokrycia, nie ręczny wpis w planie.
- **Testy pulpitu mają własne źródło wyniku.** Pozycje `desktop:<klasa>` skrypt ocenia z plików TRX biegu `dotnet test --filter "Category=Desktop"` (forma MTP, jak w bramce, ticket 6.24), a pozycje `desktop:check-checks-module#<przypadek>` z linii `CASE` biegu `check-checks-module.ps1 -DesktopOnly`. Brak wyniku to `could-not-run no-test`, nigdy `pass`. Na czas tych pozycji skrypt bierze mutex bramki `Local\MediaStation.Gate`.
- **Co znaczy „accepted”.** Projekt przyjmuje skrypt biegu, odmowy i flow Leadów jako podstawę pierwszego żywego biegu. Sofia zamyka epikę. Otwarte pozycje (wpisy DW, prośby do Winstona, linie `process:`) zostają u właścicieli z tabel niżej.

## Źródła

- Epika: `epic-zywy-bieg-raz-na-epike.md` (Done when 1–6, Boundaries, Notes, linie 51–86).
- Retro: `epic-zywy-bieg-raz-na-epike-retrospective.md`, sekcje „(b) Do odbioru użytkownika” (linie 172–191), „Akcje dla Epic Leada” E3 (linia 160), „Acceptance verdict” (linie 226–236), aktualizacja Epic Leada (linia 258).
- Handoff Epic Leada: `%TEMP%\mediastation-briefs\epic-zywy-bieg-raz-na-epike-handoff.md` (SHA merge'y, decyzje (auto), U1–U4, właściciele DW).
- Kod (stan `c538a80e`): `tools/live-run.ps1` (opis biegu, linie 68–79; wejście prawdziwego biegu, linie 4040–4058), `tools/live-run/start.ps1` (odmowa, linie 406–416 i 435–441), `tools/live-run/l5.ps1` (polecenie L5 w formie MTP, linia 62), `tools/MediaStation.Checks.psm1` (`Get-IdleVerdict`, linie 564–571; `Get-RunnerRefusal` i `Test-UnderRunner`, linie 2178–2205), `tools/netflix-probe-common.mjs` (`runnerRefusal`, linie 237–240), `tools/live-run.config.json` (sekcje maszyn, linie 7–9), `tools/coverage-map.schema.md` (`reason`, `excluded`, `needsPerson`, `run`, linie 27–31), `_bmad/custom/fp-lead-core.toml` (`live_run`, linie 23–28).
- Reguły: `AGENTS.md` linie 26, 50, 58, 59, 60; `.agents/skills/fp-lead-core/references/live-run.md`; `.agents/skills/fp-epic-lead/SKILL.md` linie 30–32 (stan po merge'u `master` `f65c73c0`).
- `deferred-work.md`: `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (wpisy w tabeli właścicieli niżej).

## Ewidencja maszynowa

Liczby bramki są Epic Leada, nie tej sesji: `tools/run-gates.ps1` na gałęzi 6.24, `GATE PASS`, 1838 s; `DOTNET 6441/0`, `RUNNER selftest 5334/0`, `check 1836/0`, `MAP covered=33 live-only=252 gap=0` (handoff Epic Leada; retro linia 258). Ta sesja nie uruchomiła bramki.

Biegi tej sesji na ALDER, `c538a80e`, 2026-12-22 (worktree `doc/epic-epic-zywy-bieg-raz-na-epike-acceptance-plan`):

| Polecenie | Wynik |
|---|---|
| `pwsh -NoProfile -File tools/live-run.ps1 -Trigger epic -Scope epic-zywy-bieg-raz-na-epike` | `REFUSED live-run-off: live_run is false in C:\Users\fpiec\mediastation_worktrees\ageless-elm\_bmad\custom\fp-lead-core.toml`, potem `LIVE-RUN could-not-run none`; kod 2; folder `%LOCALAPPDATA%\MediaStation\live-runs` nie powstał. |
| `pwsh -NoProfile -File tools/live-run.ps1` (bez `-Trigger`) | `live-run: the trigger '' with the scope '' is not one of epic+epic-<slug>, backlog+backlog, probe, measure`, `LIVE-RUN could-not-run none`; kod 2; bez linii `REFUSED`. |
| `pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan` | `PLAN L5 dotnet test MediaStation.slnx --filter "Category=Desktop"`, `PLAN L5 tools/check-checks-module.ps1 -DesktopOnly`, `PLAN SKIP needs-person tools/check-home-s10.ps1`, `PLAN invocations=34 run=33 skip=1 bad=0 l5=2`; kod 0. |
| `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest`, bieg 1 (worktree bez buildu) | `SELFTEST FAIL: 1 of 232 cases`, kod 1, 321 s. Jedyny czerwony przypadek: `CASE FAIL l5-dotnet-real-command-runs-under-mtp` z tekstem `no build: MediaStation.App.Tests.csproj has no bin\Debug\*\MediaStation.App.Tests.dll; build the test projects first (dotnet build MediaStation.slnx, or the gate step dotnet-test)` (to samo dla `MediaStation.Core.Tests`). To warunek wstępny przypadku z 6.24, nie regresja (P3 niżej). |
| `dotnet build MediaStation.slnx`, potem `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest`, bieg 2 | build: `0 Error(s)`, kod 0, 26 s; self-test: `SELFTEST PASS: 232 cases`, 0 `CASE FAIL`, `CASE PASS l5-dotnet-real-command-runs-under-mtp`, kod 0, 336 s. |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` | 386 `CASE PASS`, 0 `CASE FAIL`, 8 `CASE SKIP` (przypadki pulpitu), `NODESKTOP excluded=8`, `DEFERRED excluded=0`, `All module cases passed.`; kod 0. Wśród nich 22 przypadki `runner-refusal-*` (w tym `runner-refusal-child-browserhost-action`, `-browserhost-reload`, `-moonlight-host`: prawdziwy check jako proces potomny bez `-Manual` odmawia) i 26 przypadków `foreground-lock-*`. |
| `node --test tools/netflix-probe-common.test.mjs` | `tests 66`, `pass 66`, `fail 0`; w tym „netflix-dump-screens.mjs: a run with no variable and no --manual refuses first, with code 2 and the reason”. |
| `Get-IdleVerdict` (polecenie P5 niżej, odczyt maszyny) | `"idle":true,"result":"idle","reasons":[]`, `inputIdleS` 13745 (nikt nie używał ALDER od ok. 3,8 h). |
| Polecenie P8 (odczyt ustawień, bez zmian) | `Current AC Power Setting Index: 0x00000000` (uśpienie przy zasilaniu sieciowym: nigdy); `ScreenSaveActive` = `1`, `ScreenSaverIsSecure` i `ScreenSaveTimeOut` bez wartości. Ustawienia sprawdzasz ty w Q10. |

Build aplikacji pominięty (odstępstwo od `quick.md`, decyzja E2 niżej): epika nie zmienia `src/` (`git diff --stat cfda354a^1 c538a80e -- src` jest pusty), więc build nie pokazuje niczego z tej epiki.

## Decyzje tego planu (2026-12-22 (auto))

| # | Decyzja | Powód |
|---|---|---|
| E1 | Odbiór na ALDER, nie na UM760. | Skrypt biegu na UM760 nigdy nie startuje: sekcja `MEDIASTATION` w `tools/live-run.config.json:9` ma `"process": "busy"`, więc `Get-IdleVerdict` daje tam zawsze `busy`. Żywy bieg i ustawienia nocy (U4) dotyczą ALDER. Brief Initiative Leada też podaje ALDER. |
| E2 | Bez buildu aplikacji. | Epika nie zmienia `src/`; punkty odbioru nie uruchamiają aplikacji. |
| E3 | Odmowę checku bez skryptu (U2) pokazują self-testy, nie goła komenda żywego checku. | `AGENTS.md:60`: plan daje osobie komendę żywego checku tylko z `-Manual`. Self-test `check-checks-module.ps1` uruchamia trzy prawdziwe checki jako proces potomny bez `-Manual` i sprawdza ich odmowę. |
| E4 | U1 z `-Trigger epic -Scope epic-zywy-bieg-raz-na-epike`. | Retro (linia 176) podaje komendę bez `-Trigger`. Bez pary `-Trigger`/`-Scope` skrypt kończy się błędem triggera przed odmową (`tools/live-run.ps1:4045`), więc linia `REFUSED live-run-off` się nie pojawia. Oczekiwane wyjście z retro (`LIVE-RUN could-not-run none`, kod 2) jest w obu przypadkach to samo. |
| E5 | `## Werdykty` ma jeden wiersz na ticket (24), nie na punkt, z pustą kolumną werdyktu. | Skrypty wydania łączą werdykt z ticketem (`tools/release-manifest.ps1:282-291`) i pomijają wiersz z pustym werdyktem (`:289`). Kolumna „Podstawa” podaje punkty, które obejmują ticket (propozycja). |

## Polecenia

Każde polecenie uruchamiasz w oknie PowerShell 7 (`pwsh`), w głównym checkoucie `C:\Users\fpiec\mediastation` (jego `master` zawiera `c538a80e`). Żadne z nich nie uruchamia aplikacji, Edge ani niczego na koncie Netflix, chyba że opis mówi inaczej.

P1, odmowa skryptu biegu (Q1):

```powershell
cd C:\Users\fpiec\mediastation
pwsh -NoProfile -File tools/live-run.ps1 -Trigger epic -Scope epic-zywy-bieg-raz-na-epike
$LASTEXITCODE
Test-Path "$env:LOCALAPPDATA\MediaStation\live-runs"
```

P2, plan pierwszego biegu (Q2):

```powershell
pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan
```

P3, self-test skryptu biegu (Q3; build kilka minut, self-test ok. 5 min; tylko folder tymczasowy). Najpierw build projektów testów: przypadek `l5-dotnet-real-command-runs-under-mtp` (ticket 6.24) uruchamia prawdziwe `dotnet test --no-build` na filtrze bez testów i bez buildu daje `CASE FAIL` z tekstem `no build: ... build the test projects first`. W bramce krok `dotnet-test` biegnie przed krokiem `selftests` (`tools/run-gates.ps1:192`, `:200`), więc tam build już jest.

```powershell
dotnet build MediaStation.slnx
pwsh -NoProfile -File tools/live-run.ps1 -SelfTest *> "$env:TEMP\live-run-selftest.log"
$LASTEXITCODE
Get-Content "$env:TEMP\live-run-selftest.log" -Tail 1
```

P4, odmowa checku i sondy bez skryptu (Q4; kilka minut):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop *> "$env:TEMP\ccm.log"
$LASTEXITCODE
Select-String -Path "$env:TEMP\ccm.log" -Pattern '^CASE \w+ runner-refusal'
Get-Content "$env:TEMP\ccm.log" -Tail 1
node --test tools/netflix-probe-common.test.mjs
```

Gdy chcesz uruchomić żywy check ręcznie (poza tym odbiorem, nieobowiązkowe), dodaj `-Manual`, na przykład `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-smoke.ps1 -Manual` (uruchamia aplikację i Netflix). Sonda Node: `node tools/netflix-dump-screens.mjs --manual`.

P5, sprawdzenie bezczynności (Q5; odczyt maszyny, nic nie zapisuje; ok. 5 s):

```powershell
pwsh -NoProfile -Command 'Import-Module ./tools/MediaStation.Checks.psm1 -DisableNameChecking; $c = Read-IdleMachineConfig; $f = Get-IdleFacts -Config $c -XInputWindowS 5; Get-IdleVerdict -Facts $f -Config $c | ConvertTo-Json -Compress'
```

P6, przełącznik i stare znaczenie `live_checks` (Q6):

```powershell
Get-Content _bmad/custom/fp-lead-core.toml | Select-Object -Skip 22 -First 6
git grep -n live_checks -- .agents _bmad/custom AGENTS.md tools
```

P7, przypadki pulpitu (Q8; nieobowiązkowe; otwiera okno WinForms i robi zrzut ekranu; nie dotykaj myszy i klawiatury w czasie biegu):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -DesktopOnly
$LASTEXITCODE
```

P8, ustawienia nocy na ALDER (Q10; tylko odczyt):

```powershell
powercfg /query SCHEME_CURRENT SUB_SLEEP STANDBYIDLE
Get-ItemProperty 'HKCU:\Control Panel\Desktop' | Select-Object ScreenSaveActive, ScreenSaverIsSecure, ScreenSaveTimeOut
Test-Path "$env:LOCALAPPDATA\MediaStation\profiles\netflix"
"MS_FOREGROUND_LOCK_OWNER=[$env:MS_FOREGROUND_LOCK_OWNER]"
```

## Decyzje (auto) do ewentualnego cofnięcia

Każdą możesz cofnąć w odpowiedzi (podaj numer i co ma być zamiast). D1–D7 to decyzje z handoffu Epic Leada; D8–D16 to pozostałe decyzje z listy U3 retro (linie 178–190).

| # | Decyzja | Kto, gdzie |
|---|---|---|
| D1 | Krótszy self-test skryptu biegu (retro R2, ok. 300 s mniej czasu bramki) nie jest ticketem tej epiki; idzie jako DW-525 z właścicielem `backlog`. | Sofia, Notes linia 84; `deferred-work.md:5588` |
| D2 | Brak plików ADR dla trzech ADR z retro `epic-mapa-pokrycia`: dwa niesie AD-22 („strażnik kroków w teście mapy”, „check czyta mapę w czasie biegu”); decyzja „żywe checki nie mają szwu `-Io`” idzie do Winstona, który aktualizuje teraz architekturę. | Sofia i ticket 6.21, Notes linie 64 i 80 |
| D3 | 6.16 scalony po czerwonych bramkach review i „6.16-lead” na kruchych testach (DW-520, DW-485), na podstawie `GATE PASS` builda na `a59bf74a` i gałęzi bez zmian `src/` i `tests/`; bramki 6.17 i 6.21 dały potem `GATE PASS`. Merge `1c556532` jest poza osią pierwszego rodzica `master`. Decyzję podjął Epic Lead (auto). To odpowiada na pytanie otwarte retro nr 3. | Epic Lead, Notes linia 85; retro P3 (linia 94) |
| D4 | Czas bramki (AD-20): +639 s ponad bazę ok. 1200 s to self-test skryptu biegu (`live-run [5.1]` i `[7]`, ok. 555 s). Przyjęte: nowa baza ok. 1840 s, bez ticketu naprawczego; aktualizacja AD-20 u Winstona (W1). | Epic Lead, Notes linia 81 |
| D5 | Właściciel DW-515 (hak LL bez testu pulpitu) przeniesiony z wpisu 14 na wpis 21, potem na „przed `live_run = true`”. | `deferred-work.md:5488`, `:5489` |
| D6 | Próg zatrzymania przy limicie tygodniowym (7d) zostaje 85 %: Epic Lead nie startuje nowego builda powyżej 85 % limitu 7-dniowego; po resecie 2026-12-17 nie podałeś nowego progu. | Epic Lead, handoff („7d stop kept 85%”) |
| D7 | 6.18 (przełącznik `live_run`) czekał, aż 6.17 będzie scalony (Program Lead). | Program Lead, Notes linia 71; handoff |
| D8 | Podział 6.1 na 6.1 (powód obowiązkowy jako tryb wyłączony) i 6.22 (tryb włączony), potem 6.23 (nowe powody `no-content`, `foreground-refused`, `no-build`). | Epic Lead i Sofia, Notes linie 77–79; retro A5 (linia 83) |
| D9 | 6.22 zmienił nazwy przypadków audio-tiles, foreground-report i pause. | retro A6 (a), linia 84 |
| D10 | 6.23: `MediaStation.exe not found` w `check-home-s10` i `check-moonlight-host` daje kod 2, nie 1. | retro A6 (b), linia 84 |
| D11 | 6.15 zmienił `run` przypadków L5 na `-DesktopOnly` wbrew decyzji 6.14 D6(b). | retro A6 (c), linia 84 |
| D12 | 6.16: po limicie mutexu bramki powód pozycji L5 to `busy`, nie `gate-mutex`. | retro A6 (d), linia 84 |
| D13 | DW-432: duplikat pięciu checków browserhosta i fazy `e2e` przyjęty. | Sofia, Notes linia 63 |
| D14 | 6.18–6.20 (warstwa agentów) zbudował Process Lead, bez Ticket Leada. | Program Lead, Notes linie 71 i 73 |
| D15 | `excluded` i `needsPerson` tylko przy pozycjach `live-only` i `gap`. | Sofia, Notes linia 66; `tools/coverage-map.schema.md:29-30` |
| D16 | `tools/pause-measure.ps1` tylko czyta `foreground.lock`; pisze go tylko skrypt biegu. | Sofia, Notes linia 67; `AGENTS.md:59` |

Pytanie otwarte bez zapisu: dlaczego od 2026-12-14 02:21 do 2026-12-21 14:24 żadna sesja nie pracowała (retro P6, linia 97; pytanie otwarte retro nr 2)? Epic Lead podaje w handoffie przerwę na limit tygodniowy. Jeśli znasz inną przyczynę, podaj ją przy Q9.

## Właściciele otwartych wpisów DW

Stan na `c538a80e`: każdy wpis ma `status: open`. Linie „Update 2026-12-22 (auto)” (Sofia, retro E3) zastępują pole `owner`.

| Grupa | Wpisy (linia w `deferred-work.md`) | Co to znaczy dla ciebie |
|---|---|---|
| Przed `live_run = true` | DW-503 (5334), DW-505 (5375), DW-451 (4910), DW-515 (5479); też DW-521 (5548) i DW-522 (5558) z retro, właściciel „ta epika, przed `live_run = true`” albo „przed DW-503” | Bez tej pracy pierwszy żywy bieg da fałszywe wyniki: osk F5 i dpad 17 bez `excluded` (w mapie nie ma dziś żadnego pola `excluded`), `dpad#15` jako `fail not-selected`, wczesne wyjścia bez linii `STEP`, hak wejścia bez testu pulpitu, `no-build` dla każdej pozycji przy błędzie przygotowania. Mapa dla DW-503, DW-504 i DW-505: `tools/coverage-map.json`. |
| Pokaże pierwszy żywy bieg | DW-431 (4692), DW-433 (4716), DW-440 (4781), DW-444 (4814) | AD-22 ocenia te wyjścia jako `could-not-run no-step-line`; pierwszy bieg pokaże, czy któryś potrzebuje ticketu naprawczego. Tu też DW-517 (5501): kształt prawdziwego TRX biegu `Category=Desktop` nie jest zmierzony. |
| Następna zmiana `tools/run-gates.ps1` | DW-448 (4876), DW-519 (5523) | Robi je następny ticket, który zmienia skrypt bramki. |
| `backlog` | DW-439 (4760), DW-452 (4921), DW-504 (5344), DW-520 (5536), DW-525 (5588); też DW-523 (5568) i DW-524 (5578) | Bez wpływu na pierwszy żywy bieg. |

## Szybki odbiór, 2026-12-22, HEAD c538a80e, ALDER

Kryterium: Q1–Q7 i Q10 przechodzą, gdy widzisz wynik z kolumny „Jak ma działać”. Q8 jest nieobowiązkowy: bez biegu to `n/a`, nie błąd. Q9 przechodzi, gdy żadnej decyzji (auto) nie cofasz; cofnięcie to decyzja, nie błąd epiki. Q10 nie wymaga zmiany ustawień: przechodzi, gdy wiesz, co przygotować przed `live_run = true`. Przełącznik zmieniasz ty, kiedy zechcesz; ten odbiór go nie zmienia.

| # | Funkcja | Jak ma działać | Jak sprawdzić | Done when |
|---|---|---|---|---|
| Q1 | Odmowa biegu przy `live_run = false` (U1) | Skrypt nie startuje niczego: drukuje linię odmowy i linię wyniku, kończy się kodem 2, nie tworzy folderu raportów, worktree biegu ani locka. | Polecenie P1. Oczekiwane: `REFUSED live-run-off: live_run is false in C:\Users\fpiec\mediastation\_bmad\custom\fp-lead-core.toml`, potem `LIVE-RUN could-not-run none`; `$LASTEXITCODE` = `2`; `Test-Path` = `False`. Bez `-Trigger` zobaczysz błąd triggera zamiast `REFUSED` (decyzja E4). | 2, 3 |
| Q2 | Plan pierwszego żywego biegu | Skrypt czyta mapę pokrycia i pokazuje, co pobiegnie: najpierw dwa wywołania L5 (testy pulpitu), potem checki; pozycja z `needsPerson` nie biegnie. Nic nie startuje. | Polecenie P2. Oczekiwane: pierwsze linie `PLAN L5 dotnet test MediaStation.slnx --filter "Category=Desktop"` i `PLAN L5 tools/check-checks-module.ps1 -DesktopOnly`; linia `PLAN SKIP needs-person tools/check-home-s10.ps1`; ostatnia linia `PLAN invocations=34 run=33 skip=1 bad=0 l5=2`; kod 0. | 5 |
| Q3 | Self-test skryptu biegu | Wszystkie reguły skryptu (plan wywołań, ocena z linii `STEP`, `excluded`, raport, bezczynność, lock, źródła L5, mutex bramki, odmowa, build, limit czasu, stop przy powrocie człowieka) przechodzą na fałszywej mapie i fałszywych checkach; każda reguła zepsuta celowo daje czerwień. | Polecenie P3. Oczekiwane: kod 0 i ostatnia linia `SELFTEST PASS: <n> cases` (w biegu tej sesji po buildzie: `SELFTEST PASS: 232 cases`). Bez buildu jedyny czerwony przypadek to `l5-dotnet-real-command-runs-under-mtp` z tekstem `no build: ...`; zrób wtedy build z P3 i powtórz. Uwaga: opis `-SelfTest` w `tools/live-run.ps1:58` mówi „no real `dotnet test` … runs”; od 6.24 ten przypadek uruchamia prawdziwe `dotnet test --no-build` na filtrze bez testów (bez okien). | 2, 5, 6 |
| Q4 | Odmowa checku i sondy bez skryptu (U2) | Żywy check bez skryptu biegu i bez `-Manual` drukuje `STEP <id> COULD-NOT-RUN not-under-runner` dla każdego kroku i `VERDICT could not run: not-under-runner: ...`, kod 2, zanim zrobi cokolwiek. Sonda Node bez `--manual` drukuje obiekt JSON z `"refused": true` i `"reason": "not-under-runner"`, kod 2. Z `-Manual` (Node: `--manual`) check biegnie jak dawniej. | Polecenie P4. Oczekiwane: `$LASTEXITCODE` = `0`; 22 linie `CASE PASS runner-refusal-...`, żadna `CASE FAIL`; ostatnia linia `All module cases passed.`; z `node --test`: `fail 0` i linia „netflix-dump-screens.mjs: a run with no variable and no --manual refuses first, with code 2 and the reason”. | 3 |
| Q5 | Sprawdzenie bezczynności | Gdy używasz komputera, wynik to `busy` z sygnałem, który cię widzi. Po 30 min bez wejścia (próg ALDER, `tools/live-run.config.json:7`) i bez innych sygnałów wynik to `idle`. | Polecenie P5 zaraz po naciśnięciu Enter. Oczekiwane: `"idle":false`, `"result":"busy"`, `"reasons"` zawiera `"input"` (gdy działa MediaStation albo Moonlight, też `"process"`; gdy ruszasz padem, też `"xinput"`). Wynik `idle` pokazał bieg tej sesji (tabela ewidencji). | 2 |
| Q6 | Przełącznik `live_run` i reguły w `AGENTS.md` | Plik ma jeden przełącznik `live_run = false` z opisem; `live_checks` zostaje tylko jako historia. `AGENTS.md` mówi: przełącznik jest twój (linia 26); żywe checki nie biegną w buildzie ticketu (linia 50); znany czerwony krok wyklucza tylko pole `excluded` mapy (linia 58); `foreground.lock` pisze tylko skrypt biegu, a dzieci dostają `MS_FOREGROUND_LOCK_OWNER` (linia 59); check i sonda bez skryptu odmawiają, osoba używa `-Manual` (linia 60). | Polecenie P6. Oczekiwane: linia 28 `live_run = false`; `git grep` daje 3 linie: `.agents/skills/fp-lead-core/customize.toml:44` i `_bmad/custom/fp-lead-core.toml:26` (historia), `.agents/skills/fp-lead-core/scripts/tests/test_classify_merge.py:90` (komentarz testu). Potem przeczytaj `AGENTS.md`, linie 26, 50, 58, 59 i 60. Uwaga: komentarz w `fp-lead-core.toml:24` pisze `could-not-run live-run-off`; skrypt drukuje `REFUSED live-run-off: ...` i `LIVE-RUN could-not-run none` (Q1). Oceń, czy to wystarcza. | 3, 4 |
| Q7 | Flow Leadów: żywy bieg raz na epikę | Epic Lead uruchamia bieg po ostatnim scaleniu, przed retro; Backlog Lead raz przed odbiorem. Odmowa `live-run-off` to zapis `verdict not-applicable (live run off)` bez ponowienia. Regresja daje ticket naprawczy w tej samej epice. Stan maszyny (`busy`, `locked`, `user-returned` i inne) to ponowienie w następnym oknie bezczynności. Sygnał stopu C5 liczy powroty i pyta ciebie. Odbiór epiki dopiero po zielonym biegu na SHA ostatniego scalenia (albo po zapisie `live run off` po nim). | Otwórz `.agents/skills/fp-lead-core/references/live-run.md`: linia 13 (linia `LIVE-RUN` i kody), 21 (`REFUSED live-run-off`), 29 (stan maszyny: ponów), 35 (kiedy bieg jest skończony), 37–44 (sygnał stopu C5). Potem `.agents/skills/fp-epic-lead/SKILL.md`, linie 30–32, i dwa zapisy biegu w Notes epiki (linie 82 i 86). | 1 |
| Q8 | Przypadki pulpitu `-DesktopOnly` (nieobowiązkowe) | Bieg robi tylko 8 przypadków pulpitu (okno WinForms i zrzut ekranu), które `-NoDesktop` pomija; to drugie źródło wyniku L5. | Polecenie P7. Oczekiwane: 8 linii `CASE PASS ...`, linia `DESKTOPONLY cases=8`, potem `All module cases passed.`; kod 0. Bez biegu wpisz `n/a`. | 5 |
| Q9 | Decyzje (auto) epiki i pytanie otwarte (U3) | Decyzje D1–D16 zostają, chyba że któraś jest dla ciebie zła. | Przeczytaj tabelę „Decyzje (auto) do ewentualnego cofnięcia” i pytanie otwarte pod nią. Odpowiedz „zostają” albo podaj numer decyzji i co ma być zamiast. | — |
| Q10 | Przygotowanie ALDER przed `live_run = true` (U4) | Przed pierwszym biegiem: ALDER nie usypia się w nocy biegu (Dev #1 ticketu 6.3 zginął przy uśpieniu, retro P8); wygaszacz z hasłem i blokada są wyłączone, bo zablokowany ekran daje `could-not-run locked` (`MediaStation.Checks.psm1:567-568`); profil Netflixa jest zalogowany w `%LOCALAPPDATA%\MediaStation\profiles\netflix`; `MS_FOREGROUND_LOCK_OWNER` nie jest ustawiony w twoich oknach (z nim check nie odmawia). Rekomendacja (auto): włącz `live_run` dopiero po zamknięciu wpisów z grupy „Przed `live_run = true`” w tabeli DW. | Polecenie P8 (tylko odczyt). Sprawdź: limit uśpienia przy zasilaniu sieciowym, wartości wygaszacza, `Test-Path` = `True`, zmienna pusta. Potem przeczytaj tabelę „Właściciele otwartych wpisów DW”. Odpowiedz, co już jest gotowe, a co przygotujesz. | — |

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

## Werdykty

Werdykt każdego ticketu wpisujesz ty (albo sesja odbioru z twoich słów): `accepted`, `rejected` albo `not-tested`. „Podstawa” to punkty, które obejmują ticket (propozycja tej sesji).

| Tracker | Ticket | Werdykt | Podstawa |
|---|---|---|---|
| MED-113 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.1 | | Q4, Q9 (D8) |
| MED-115 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.2 | | Q4, Q9 (D8) |
| MED-117 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.3 | | Q4, Q9 (D8) |
| MED-114 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.4 | | Q2, Q3 |
| MED-116 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.5 | | Q2, Q3 |
| MED-118 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.6 | | Q2, Q3 |
| MED-119 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.7 | | Q3, Q6, Q9 (D15) |
| MED-120 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.8 | | Q1, Q3 |
| MED-121 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.9 | | Q3, Q4 |
| MED-122 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.10 | | Q5 |
| MED-123 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.11 | | Q3, Q5 |
| MED-124 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.12 | | Q4, Q6, Q9 (D16) |
| MED-125 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.13 | | Q4 |
| MED-126 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.14 | | Q8 |
| MED-127 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.15 | | Q2, Q3, Q9 (D11) |
| MED-128 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.16 | | Q3, Q9 (D3, D12) |
| MED-129 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.17 | | Q1, Q3 |
| MED-130 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.18 | | Q6, Q9 (D7, D14) |
| MED-131 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.19 | | Q7, Q9 (D14) |
| MED-132 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.20 | | Q6, Q9 (D14) |
| MED-133 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.21 | | Q9, Q10 |
| MED-147 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.22 | | Q4, Q9 (D8, D9) |
| MED-149 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.23 | | Q4, Q9 (D10) |
| MED-151 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.24 | | Q2, Q3 |
