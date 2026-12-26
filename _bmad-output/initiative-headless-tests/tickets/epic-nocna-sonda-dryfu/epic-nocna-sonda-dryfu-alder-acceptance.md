---
epic: epic-nocna-sonda-dryfu
type: acceptance-plan
machine: ALDER
base_head: da0f4dc2
created: 2026-12-23
status: planned
mode: quick
superseded_by: _bmad-output/releases/acceptance-0.4.0-dev.4-um760.md
verdict: accepted
---

# Odbiór epic-nocna-sonda-dryfu na ALDER: plan

> **Zastąpiony 2026-12-25.** Nie odbieraj tym plikiem. Wszystko nieodebrane odbierasz jednym planem: [odbiór zbiorczy na UM760](../../../releases/acceptance-0.4.0-dev.4-um760.md).
>
> **Odebrany 2026-12-26.** `verdict: accepted` z [odbioru zbiorczego na UM760](../../../releases/acceptance-0.4.0-dev.4-um760.md). Wyniki i werdykty ticketów są tylko tam. Tabele w tym pliku zostają puste.

Odbiór siódmej epiki inicjatywy `initiative-headless-tests`: „Nocna sonda dryfu UI Netflixa” (MED-23, `covers: [R6, R4, R11]`, `risk: high`). Wszystkie 12 ticketów (7.1–7.12) mają status `done` i są scalone na `master`. Retro daje werdykt maszyny `accepted-with-open-items` (2026-12-23, po remediacji 7.11 i 7.12). To nie jest odbiór użytkownika. Epika nie jest zamknięta. Zamyka ją Sofia dopiero po słowie „accepted” użytkownika.

Plan przygotowano 2026-12-23 w trybie PREPARE, bez nadzoru, na **ALDER** (`COMPUTERNAME` = ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). `master` to `da0f4dc2`; to `base_head`. Sesja przygotowania tylko czytała pliki, git i kod. Nie uruchomiła aplikacji, Edge, żadnego `tools/check-*`, testu `Desktop`, bramki, `-Register` ani niczego na koncie Netflix. Nie zmieniła przełącznika `live_run` (dziś `false`).

Epika zmienia tylko narzędzia (`tools/`). Kod produktu (`src/`, `web/page`) jest bez zmian (retro A1). Żywego biegu epiki nie było: `live_run = false`, więc skrypt biegu odmówił (`REFUSED live-run-off`, `LIVE-RUN could-not-run none`, exit 2; Notes epiki, linie 72 i 75).

Plan ma dwie części. **Część maszynowa** (Q1–Q4, ok. 20 min, bez przełącznika i bez konta). **Część żywa** (Q5–Q12, kroki użytkownika U1–U8 z Notes epiki): wymaga `live_run = true`, profilu Netflixa na ALDER i kilku nocy.

## Co odbieramy

- **Zmiana UI Netflixa pokazuje się w raporcie następnego ranka (R6).** Co noc zadanie `MediaStation-DriftProbe` uruchamia sondę. Sonda otwiera Netflix w Edge na kopii twojego profilu, tylko do odczytu: bez odtwarzania, bez `/watch`, bez nowego logowania i bez naciśnięć klawiszy. Zapisuje kilka ekranów przeglądania (strona główna, wiersz, tytuł, wyszukiwanie, brama profili). Potem sprawdza je offline tymi samymi testami L3, które sprawdzają driver Netflixa. Wynik nocy to `pass`, `drift` (UI się zmieniło i driver może nie działać), `could-not-run` (z powodem) albo `error`.
- **Sonda nie przeszkadza domownikom (R4).** Sonda nie startuje, gdy ktoś używa komputera (sprawdzenie bezczynności: 30 min bez wejścia na ALDER), gdy działa MediaStation albo Moonlight, gdy ekran jest zablokowany. Trzyma `foreground.lock`, więc żaden żywy check nie biegnie w tym czasie. Nie commituje niczego. Biegnie raz na noc. Ekran `limit` Netflixa albo „konto w użyciu” daje `could-not-run`, nie błąd.
- **Noc bez raportu jest widoczna.** Po każdym biegu sondy skrypt liczy podsumowanie ostatnich nocy (`summary.json`). Noc bez raportu to `missed`. Noc z `drift` albo `error` daje plik `last-alert.txt` i toast Windows. Nic nie idzie do usługi zewnętrznej.
- **Jednorazowy pomiar ekranów (R11).** Przed pierwszą nocą ty uruchamiasz jeden pomiar. Pomiar czyta stronę urządzeń konta (liczbę urządzeń, czy sonda zajmuje jeden z ekranów planu) i mówi, czy zrzut działa przy zablokowanym ekranie. Z wyniku wybierasz okno godzin sondy. Pomiar biegnie tylko raz: znacznik `measure.done` blokuje drugi bieg.
- **Rejestracja zadania tylko przez ciebie.** Skrypt `tools/register-drift-probe-task.ps1` buduje i drukuje zadanie. Rejestruje je tylko z `-Register`, który uruchamiasz ty. Okno godzin bierze z commitu `master`, tak jak bieg; niezacommitowany config daje odmowę.
- **Dlaczego projekt tego potrzebuje.** Netflix zmienia swoje UI bez ostrzeżenia. Bez sondy zepsuty driver widać dopiero wtedy, gdy domownik nie może obejrzeć filmu. Z sondą Lead dostaje sygnał rano i może zlecić naprawę.
- **Co epika zostawia na później.** Pierwsza prawdziwa noc pokaże, czy oczekiwania kroków pasują do prawdziwych stron (DW-544) i czy ścieżka strony urządzeń jest dobra (DW-567). Lead (Program Lead, Backlog Lead) czyta raporty sondy od reguły procesu z `da0f4dc2` (`fp-lead-core/references/live-run.md`). Toast, który się nie pokazał, nie wraca (DW-571). Prawdziwa ocena sondy nie biegnie w bramce (DW-555).
- **Co znaczy „accepted”.** Projekt przyjmuje sondę, pomiar i skrypt rejestracji jako narzędzia R6, R4 i R11. Część żywa (pomiar, okno, rejestracja, kilka nocy) może iść po słowie „accepted”, jeśli tak zdecydujesz (kryterium niżej). Otwarte wpisy DW zostają u właścicieli z tabeli niżej.

## Źródła

- Epika: `epic-nocna-sonda-dryfu.md`: Done when 1–4 (linie 25–30), Boundaries (linia 34), Notes (linie 44–75), kroki użytkownika 1–8 (linie 63–70).
- Retro: `epic-nocna-sonda-dryfu-retrospective.md`: tabela ticketów i bramek (linie 21–34), S1–S8, „(b) Do odbioru użytkownika” (linie 211–226), „Behavior verification” (linie 125–131), „Acceptance verdict” (linie 260–271), pytania otwarte 3 i 5.
- Handoff Epic Leada: `%TEMP%\mediastation-briefs\epic-nocna-sonda-dryfu-handoff.md` (SHA merge'y, decyzje (auto), Open).
- Tickety i plany: `tickets/tickets.toml` (wpisy 1–12) i `tickets/story-*-plan.md`; plany 7.7, 7.9, 7.11 i 7.12, `## Verification`.
- Kod (stan `da0f4dc2`): `tools/live-run.ps1` (nagłówek: sonda, pomiar, `-ProbeAssessCases`, `-AllowLocked`), `tools/live-run/start.ps1`, `tools/live-run/probe.ps1`, `tools/live-run/measure.ps1`, `tools/register-drift-probe-task.ps1` (nagłówek, tryby, powody odmowy), `tools/drift-probe-*.mjs` i ich testy, `tools/drift-probe.config.json` (okno puste, `allowLocked: false`, bez BOM), `tools/live-run.config.json` (ALDER: `inputIdleMinutes: 30`, procesy `MediaStation`, `Moonlight`), `_bmad/custom/fp-lead-core.toml:28` (`live_run = false`), `tools/release-manifest.ps1:282-291` (odczyt `## Werdykty`).
- Architektura: `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`, AD-21 (linia 1215), AD-22 (linia 1272), AD-23 (linia 1372).
- `deferred-work.md`: `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (wpisy w tabeli właścicieli niżej).
- Wzór: `../epic-luki-mapy/epic-luki-mapy-alder-acceptance.md` i `../epic-mapa-pokrycia/epic-mapa-pokrycia-alder-acceptance.md`.

## Ewidencja maszynowa

Liczby są z planów ticketów, z retro i z logów bramek. Ta sesja nie uruchomiła bramki ani testów.

| Bieg | Kod | Wynik |
|---|---|---|
| Bramka scalenia 7.11, ALDER (`7.11-merge-gate.log`; po merge'u 7.12, więc obejmuje oba tickety remediacji) | `2b083a68` | `GATE PASS`, `EXIT 0 secs 1954`, `MAP covered=33 live-only=254 gap=0` (retro, linia 264). |
| Bramki scalenia 7.1–7.6, 7.8, 7.9, ALDER | merge'e z tabeli retro | `GATE PASS`, 1920–3780 s ściany (z czekaniem na mutex; retro, linie 23–31). |
| Bramki scalenia 7.7, 7.10, 7.12, ALDER | `567d4ec3`, `f42e9e86`, `4188ab50` | `GATE FAIL` tylko na `TestWaitTests.AdvanceUntilAsync_fails_after_its_fake_time_limit_and_moves_the_clock_by_exactly_the_limit` (DW-531, granica zegara 2 s pod obciążeniem). Test sam 8 z 8 zielonych; diff `src` i `tests` pusty; scalone decyzją (auto) (Notes, linie 59, 71, 74). |
| `live-run.ps1 -SelfTest` (plan 7.11) | `2b083a68` | `SELFTEST PASS: 290 cases` w Windows PowerShell 5.1 i pwsh 7; mutacja `-BreakRule summary-call` czerwona. |
| `register-drift-probe-task.ps1 -SelfTest` (plan 7.12; retro powtórzyło) | `4188ab50`, `0b5cde6b` | `SELFTEST PASS (128 cases)`, exit 0; zadanie nie zarejestrowane (`found=False`). |
| `-ProbeAssessCases` (plan 7.7) | `567d4ec3` | Czysty zrzut: `LIVE-RUN green`, kod 0. Zrzut z `nav-home` → `nav-home-renamed`: `fail drift`, `LIVE-RUN red`, kod 1. |
| `node --test` (plany 7.1, 7.9, 7.11; retro) | jw. | ocena 48/48, przechwycenie 45/45, ekrany i podsumowanie 55/55, podsumowanie po 7.11 29/29. |
| Żywy bieg epiki | `9939df60` | `not-applicable` (live run off): `REFUSED live-run-off`, `LIVE-RUN could-not-run none`, exit 2 (Notes, linia 75). |

## Decyzje tego planu (2026-12-23 (auto))

| # | Decyzja | Powód |
|---|---|---|
| E1 | Bez buildu aplikacji. | Epika nie zmienia `src/` ani `web/page`. Żaden punkt nie uruchamia aplikacji. Skrypt biegu sam buduje swoje drzewo przy pomiarze i przy sondzie. |
| E2 | Bez osobnej bramki w tym planie. | Każdy merge epiki przeszedł bramkę (poza DW-531). Pełna bramka z innego planu tej inicjatywy na aktualnym `master` (na przykład Q1 planu epic-luki-mapy) uruchamia też testy epiki 7: `node --test tools/*.test.mjs` i self-testy obu skryptów. |
| E3 | Najpierw część maszynowa (Q1–Q4), potem część żywa (Q5–Q12). | Część maszynowa trwa ok. 20 min i nie wymaga przełącznika. Część żywa trwa kilka dni (pomiar, potem kilka nocy). |
| E4 | Pomiar startuje z opóźnieniem 31 min (`Start-Sleep -Seconds 1860`). | Bieg sprawdza bezczynność przed startem: na ALDER 30 min bez wejścia (`tools/live-run.config.json`). Polecenie wpisane ręcznie bez opóźnienia daje `could-not-run busy`. |
| E5 | `## Werdykty` ma dwie tabele: najpierw jeden wiersz na ticket (format skilla `fp-acceptance`), na końcu jeden wiersz na punkt z wymaganiem Rn. | Skrypty wydania czytają werdykt ticketu po pozycji kolumn (`tools/release-manifest.ps1:286-291`) i dopasowują tylko `MED-n` albo ścieżkę ticketu. Wiersze tabeli Rn nie pasują do żadnego ticketu. Ten sam wzór ma plan epic-luki-mapy. |

## Przed częścią żywą: co wiedzieć

- **`live_run = true` włącza wszystkie żywe biegi, nie tylko sondę.** Od tej chwili Leady uruchamiają żywy bieg na końcu każdej epiki (cała mapa: żywe checki, Edge z oknem, testy `Desktop`, konto Netflix), gdy maszyna jest bezczynna (`fp-lead-core/references/live-run.md`). Sonda co noc też wymaga `true`: zadanie biegnie przez ten sam skrypt i odmawia przy `false`.
- **Gdzie zmienić przełącznik.** Skrypt biegu czyta plik `_bmad/custom/fp-lead-core.toml` głównego checkoutu (plik roboczy). Niezacommitowana zmiana w głównym checkoucie blokuje scalenia Leadów (`doc-merges.md`, krok 2). Dlatego zmianę commituj na `master` (polecenie P5).
- **Config sondy czyta się z commitu.** Okno godzin i `allowLocked` bieg i skrypt rejestracji biorą z `tools/drift-probe.config.json` w commicie `refs/heads/master`. Zmianę configu zawsze commituj na `master`.
- **BOM w configu zużywa pomiar (DW-568, otwarty).** Narzędzie pomiaru nie zdejmuje BOM. Config z BOM daje `fail error`, a znacznik `measure.done` powstaje i tak. Dziś plik nie ma BOM. Edytuj go w edytorze (VS Code, Nimbalyst) albo w pwsh 7, nie przez `Set-Content -Encoding UTF8` w Windows PowerShell 5.1. P6 sprawdza pierwsze bajty przed pomiarem.
- **Ścieżka strony urządzeń jest niesprawdzona (DW-567).** Config ma `devicesPath: /accountaccess` i znaczniki z fixture'u. Gdy pomiar da `error` albo `devices 0`, pliki strony są w `raw\` folderu zrzutu (`devices.html` albo `unexpected-devices.html`). Wtedy poprawka ścieżki, usunięcie `measure.done` i drugi pomiar.

## Polecenia

Każde polecenie uruchamiasz w oknie PowerShell 7 (`pwsh`), w głównym checkoucie `C:\Users\fpiec\mediastation` (jego `master` zawiera `da0f4dc2`). Polecenia P1–P4 nie uruchamiają aplikacji, Edge z oknem ani niczego na koncie Netflix.

Skrypt biegu (`tools/live-run.ps1`) to sam runner: nie ma przełącznika `-Manual`. Żywy check (`tools/check-*`) uruchamiany ręcznie dostaje `-Manual`, a sonda Node (`node tools/drift-probe-capture.mjs`) dostaje `--manual`; bez nich odmawiają `not-under-runner` (AD-21). Ten plan nie potrzebuje żadnego z nich: pomiar i sonda biegną przez skrypt biegu.

P1, odmowy bez przełącznika (Q1; kilka sekund; tylko odczyt):

```powershell
cd C:\Users\fpiec\mediastation
git log -1 --format=%h
Select-String -Path _bmad/custom/fp-lead-core.toml -Pattern '^live_run'
pwsh -NoProfile -File tools/live-run.ps1 -Trigger measure
$LASTEXITCODE
powershell -NoProfile -ExecutionPolicy Bypass -File tools/register-drift-probe-task.ps1
$LASTEXITCODE
node tools/drift-probe-capture.mjs
$LASTEXITCODE
Get-ScheduledTask -TaskName MediaStation-DriftProbe -ErrorAction SilentlyContinue
Test-Path "$env:LOCALAPPDATA\MediaStation\live-runs\measure.done"
```

P2, self-testy obu skryptów (Q2; ok. 4–6 min; bez okien, bez konta):

```powershell
cd C:\Users\fpiec\mediastation
pwsh -NoProfile -File tools/live-run.ps1 -SelfTest *> "$env:TEMP\acc-sonda-liverun-selftest.log"
$LASTEXITCODE
Get-Content "$env:TEMP\acc-sonda-liverun-selftest.log" -Tail 3
Select-String -Path "$env:TEMP\acc-sonda-liverun-selftest.log" -Pattern '^CASE FAIL'
powershell -NoProfile -ExecutionPolicy Bypass -File tools/register-drift-probe-task.ps1 -SelfTest | Select-Object -Last 2
$LASTEXITCODE
```

Self-test skryptu biegu ma jeden przypadek z prawdziwym `dotnet test` (`l5-dotnet-real-command-runs-under-mtp`). Bez buildu testów jest on jedynym czerwonym, z tekstem `no build: ...` (plan odbioru epiki 6, Q3). Wtedy uruchom `dotnet build MediaStation.slnx` i powtórz P2.

P3, testy Node sondy i ocena na fixture'ach (Q3; ok. 10 min; Edge tylko `--headless=new`, bez okna, bez konta):

```powershell
cd C:\Users\fpiec\mediastation\web
npm ci
npm run contracts
cd ..
$env:MS_DRIFT_PROBE_TOAST_FILE = "$env:TEMP\acc-sonda-toast.txt"
node --test tools/drift-probe-screens.test.mjs tools/drift-probe-summary.test.mjs tools/drift-probe-capture.test.mjs tools/cdp.test.mjs tools/netflix-probe-common.test.mjs
$LASTEXITCODE
node --test tools/drift-probe-assess.test.mjs
$LASTEXITCODE
Remove-Item Env:\MS_DRIFT_PROBE_TOAST_FILE
pwsh -NoProfile -File tools/live-run.ps1 -ProbeAssessCases | Select-String -Pattern '^(CASE|SELFTEST|LIVE-RUN)'
$LASTEXITCODE
```

Zmienna `MS_DRIFT_PROBE_TOAST_FILE` kieruje toast testów do pliku tymczasowego, więc test nie pokazuje toastu na ekranie.

P4, decyzje: przeczytaj tabelę „Decyzje (auto) do ewentualnego cofnięcia” niżej (Q4).

P5, przełącznik `live_run` (Q5; tylko ty). Zmień w `_bmad/custom/fp-lead-core.toml` linię `live_run = false` na `live_run = true` (w edytorze), potem:

```powershell
cd C:\Users\fpiec\mediastation
git diff -- _bmad/custom/fp-lead-core.toml
git add -- _bmad/custom/fp-lead-core.toml
git commit -m "chore(live-run): switch live_run on for the drift probe"
pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan | Select-Object -Last 1
```

Ustawienia nocy (U2) zmieniasz w Ustawieniach Windows: Zasilanie (uśpienie „Nigdy” albo dłużej niż okno sondy plus 2 h), Ekran blokady (wygaszacz wyłączony albo bez blokady przy wznowieniu), Logowanie (bez wymagania logowania po wybudzeniu). Zadanie ma `LogonType Interactive`: biegnie tylko przy zalogowanej sesji. `WakeToRun` i `StartWhenAvailable` są wyłączone: uśpiona maszyna nie budzi się dla sondy.

Profil Netflixa (U3): uruchom MediaStation sam, otwórz kafel Netflix, zaloguj się i wybierz profil. Zamknij MediaStation. Profil jest w `%LOCALAPPDATA%\MediaStation\profiles\netflix`. Agent nie czyta profilu.

P6, pomiar ekranów (Q6; tylko ty; ok. 45–55 min, z tego 31 min czekania na bezczynność). Zamknij MediaStation i Moonlight. Nie dotykaj komputera po starcie:

```powershell
cd C:\Users\fpiec\mediastation
[IO.File]::ReadAllBytes('tools/drift-probe.config.json')[0..2] -join ','
git show master:tools/drift-probe.config.json
Start-Sleep -Seconds 1860; pwsh -NoProfile -File tools/live-run.ps1 -Trigger measure *> "$env:TEMP\acc-sonda-measure.log"; "exit=$LASTEXITCODE" | Add-Content "$env:TEMP\acc-sonda-measure.log"
```

Pierwsza linia ma dać `123,...` (znak `{`), nie `239,187,191` (BOM). Gdy blokada ekranu włączy się przed startem, dodaj `-AllowLocked` (tylko pomiar; tylko ty). Po powrocie:

```powershell
Get-Content "$env:TEMP\acc-sonda-measure.log" | Select-String -Pattern '^(REFUSED|MEASURE|LIVE-RUN|exit=)'
$report = (Get-Content "$env:TEMP\acc-sonda-measure.log" | Select-String -Pattern '^LIVE-RUN \S+ (.+report\.json)$').Matches[0].Groups[1].Value
$r = Get-Content $report -Raw | ConvertFrom-Json
$r.verdict; $r.items | Format-List id, result, reason, evidence
Test-Path "$env:LOCALAPPDATA\MediaStation\live-runs\measure.done"
pwsh -NoProfile -File tools/live-run.ps1 -Trigger measure | Select-String -Pattern '^(MEASURE|LIVE-RUN)'
```

Ostatnie polecenie to drugi pomiar: ma się zatrzymać od razu (`MEASURE done-already ...`, `LIVE-RUN could-not-run ...`), bez czekania na bezczynność i bez buildu. Powtórzenie pomiaru to twoja decyzja: usuń `measure.done` i uruchom P6 jeszcze raz.

P7, okno godzin i commit (Q7; tylko ty). Z linii `evidence` pomiaru wybierz okno (na przykład `02:00`–`05:00`). Wpisz w `tools/drift-probe.config.json` `"windowStart": "HH:mm"` i `"windowEnd": "HH:mm"` (czas lokalny, różne wartości; w edytorze, bez BOM). Potem:

```powershell
cd C:\Users\fpiec\mediastation
powershell -NoProfile -ExecutionPolicy Bypass -File tools/register-drift-probe-task.ps1
$LASTEXITCODE
git add -- tools/drift-probe.config.json
git commit -m "chore(drift-probe): set the probe window from the screen measurement"
powershell -NoProfile -ExecutionPolicy Bypass -File tools/register-drift-probe-task.ps1
$LASTEXITCODE
```

Pierwsze wywołanie (przed commitem) ma dać `REFUSED config-not-committed: windowStart, windowEnd` (lista kluczy może mieć inną kolejność), exit 2. Drugie (po commicie) drukuje `CONFIG refs/heads/master <sha>: ...`, linie `TASK`, `TRIGGER`, `ACTION`, `PRINCIPAL`, `SETTINGS` i `NOT-REGISTERED (use -Register)`, exit 0. Wynik pomiaru i okno do AD-23 („Pomiar ekranów”) wpisuje Winston przez Initiative Leada: podaj je w odpowiedzi.

P8, rejestracja zadania (Q8; tylko ty; agent nigdy):

```powershell
cd C:\Users\fpiec\mediastation
powershell -NoProfile -ExecutionPolicy Bypass -File tools/register-drift-probe-task.ps1 -Register
$LASTEXITCODE
Export-ScheduledTask -TaskPath '\' -TaskName MediaStation-DriftProbe
```

Porównaj eksport z wydrukiem P7: godzina wyzwalacza = `windowStart`, akcja `powershell.exe ... tools\live-run.ps1" -Trigger probe`, `LogonType` `InteractiveToken`, `WakeToRun` `false`, `StartWhenAvailable` `false`, `ExecutionTimeLimit` `PT2H` (DW-557). Gdy zechcesz zatrzymać sondę: to samo polecenie z `-Unregister`.

P9, odczyt nocy (Q10; tylko odczyt; po każdej nocy albo raz po kilku nocach):

```powershell
$runs = "$env:LOCALAPPDATA\MediaStation\live-runs"
Get-ChildItem $runs -Directory | Where-Object Name -ne tree | Sort-Object Name | ForEach-Object { $f = Join-Path $_.FullName 'report.json'; if (Test-Path $f) { $r = Get-Content $f -Raw | ConvertFrom-Json; '{0} {1} {2} {3}' -f $_.Name, $r.trigger, $r.verdict, (($r.items | ForEach-Object { "$($_.result) $($_.reason)" }) -join '; ') } }
Get-Content "$env:LOCALAPPDATA\MediaStation\drift-probe\summary.json" -Raw | ConvertFrom-Json | ConvertTo-Json -Depth 5
Get-Content "$env:LOCALAPPDATA\MediaStation\drift-probe\last-alert.txt" -ErrorAction SilentlyContinue
Test-Path "$env:LOCALAPPDATA\MediaStation\pause-measure\foreground.lock"
Get-ScheduledTaskInfo -TaskPath '\' -TaskName MediaStation-DriftProbe | Select-Object LastRunTime, LastTaskResult, NextRunTime
cd C:\Users\fpiec\mediastation; git status --short; git log -3 --format='%h %an %s'
```

## Decyzje (auto) do ewentualnego cofnięcia (U-lista retro)

Każdą możesz cofnąć w odpowiedzi (podaj numer i co ma być zamiast). D1–D12 to lista retro „(b) Do odbioru użytkownika” (linie 215–226).

| # | Decyzja | Kto, gdzie |
|---|---|---|
| D1 | Tracer epiki to ocena offline na fixture'ach (7.1), nie pomiar ekranów. Pomiar wymaga twoich kroków, więc został na koniec. | Sofia, Notes linia 49 |
| D2 | Bramki `after` epiki (na epikę 6 i na epikę 4) zdjęte na rzecz zależności wpisów; tickety budowały się równolegle. | Sofia i Epic Lead, Notes linie 50, 58 |
| D3 | Sonda dochodzi do ekranów tylko adresem, bez naciśnięć (`Input.*`) i bez `Runtime.evaluate`. Ekran bez adresu wypada z planu sondy (dziś 5 ekranów, żaden nie wypada). | Sofia, Notes linia 51 |
| D4 | W raporcie `drift` i `error` to `fail` z powodem; słowo AD-23 jest w `evidence`. Drugi bieg w jednej nocy to `could-not-run busy`. | Sofia, Notes linia 52 |
| D5 | Kanał alarmu: `last-alert.txt` i toast Windows. Nic nie idzie do usługi zewnętrznej (bez e-maila, bez telefonu). | Sofia, Notes linia 53 |
| D6 | Scalenie 7.7 i 7.10 po czerwonej bramce tylko na DW-531. | Epic Lead, Notes linie 59, 71 |
| D7 | Kryterium R6 wpisu 7.7 czytane według Design Notes planu (`-ProbeAssessCases` drukuje `CASE` i `SELFTEST PASS`). | Epic Lead, Notes linia 60 |
| D8 | Brak wywołania `summary` (DW-554): najpierw backlog po epice, potem zmienione przez Sofię na ticket 7.11 i naprawione przed odbiorem. | Epic Lead, Sofia, Notes linia 73 |
| D9 | Znacznik `measure.done` powstaje po każdym wyniku pomiaru innym niż `could-not-run`, także po `error`. Kod nigdy go nie usuwa; powtórzenie to twoja decyzja (ADR-1, proponowany). | plan 7.9; retro A6 |
| D10 | `summary` biegnie na końcu skryptu biegu, po zwolnieniu locka, nie jako drugi krok zadania. Dlatego też ręczny bieg `-Trigger probe` liczy podsumowanie. | Sofia, plan 7.11 |
| D11 | Skrypt rejestracji czyta config z commitu `refs/heads/master` i odmawia przy różnicy w 5 kluczach (`windowStart`, `windowEnd`, `taskTimeLimitMinutes`, `allowLocked`, `nights`). | Sofia, plan 7.12 |
| D12 | Scalenie 7.12 po czerwonej bramce tylko na DW-531. | Epic Lead, Notes linia 74 |

## Właściciele otwartych wpisów DW

Stan na `da0f4dc2`: każdy wpis ma `status: open`. Tylko wpisy, które dotyczą twoich kroków.

| Wpis (linia w `deferred-work.md`) | Severity | Właściciel | Co to znaczy dla ciebie |
|---|---|---|---|
| DW-531 (5623) | low | backlog | Czerwony `TestWaitTests` w bramce to ten wpis, nie regresja epiki. |
| DW-544 (5746) | medium (unverified) | backlog (ticket z pierwszego żywego biegu) | Pierwsza noc może dać `error left-allowed-paths` albo `drift` od przekierowania na `/pl/...`. Podaj `evidence` w odpowiedzi (Q10). |
| DW-545 (5758) | medium | backlog | Kopia profilu może zostać po zabiciu sondy. |
| DW-555 (5932) | low | backlog | Prawdziwa ocena sondy nie biegnie w bramce; Q3 uruchamia ją osobno. |
| DW-557 (6004) | low | ty (po `-Register`), potem backlog | Porównanie eksportu zadania z wydrukiem (Q8). |
| DW-558 (6015) | medium | backlog | Okno konsoli `powershell.exe` na pulpicie w nocy (Q12). |
| DW-559 (6025) | low | backlog | Limit zadania 120 min zabija tylko `powershell.exe`; noc ponad limit to `missed`. |
| DW-567 (5993) | medium (unverified) | ty (pierwszy pomiar), potem backlog | Ścieżka i znaczniki strony urządzeń (Q6). |
| DW-568 (6046) | low | backlog (przed krokiem użytkownika 4) | Config z BOM zużywa pomiar. Nie naprawione: sprawdź bajty w P6. |
| DW-571 (6076) | medium | backlog | Toast, który się nie pokazał (na przykład w nocy bez pulpitu), nie wraca; `last-alert.txt` zostaje (Q10, Q12). |

## Szybki odbiór, 2026-12-23, HEAD da0f4dc2, ALDER

Kryterium: Q1–Q3 przechodzą, gdy widzisz wynik z kolumny „Jak ma działać”. Q4 przechodzi, gdy żadnej decyzji (auto) nie cofasz; cofnięcie to decyzja, nie błąd epiki. Q5–Q12 to część żywa: każdy punkt, którego nie robisz, to `n/a` z powodem, nie błąd. Wynik `could-not-run` z powodem stanu maszyny (`busy`, `locked`, `limit`, `no-profile`, `no-session`) to stan, nie błąd: powtórz w innej nocy. Gdy dajesz werdykt bez części żywej, powiedz przy każdym tickecie, czy przyjmujesz go na dowodach maszynowych; bez twojego słowa ticket z punktem `n/a` dostaje `not-tested` (patrz „Werdykty”).

| # | Funkcja | Jak ma działać | Jak sprawdzić | Done when |
|---|---|---|---|---|
| Q1 | Bez twojej zgody nic nie biegnie (R4) | Przy `live_run = false` skrypt biegu odmawia pomiaru i niczego nie uruchamia. Skrypt rejestracji bez okna godzin odmawia. Sonda Node poza skryptem biegu odmawia. Zadania nie ma. Znacznika pomiaru nie ma. | Polecenie P1. Oczekiwane: linia `live_run = false`; potem `REFUSED live-run-off: ...`, `LIVE-RUN could-not-run none`, `2`; potem `REFUSED no-window: ...`, `2`; potem JSON z `"result":"could-not-run"` i `"reason":"not-under-runner"`, `2`; `Get-ScheduledTask` nic nie drukuje; `Test-Path` daje `False`. Żadne okno się nie otwiera. | 2 |
| Q2 | Reguły sondy, pomiaru i rejestracji (self-testy) | Wszystkie reguły skryptu biegu (sonda, pomiar raz, `summary` po biegu, bezczynność, lock, odmowa) i skryptu rejestracji (okno z commitu, odmowy) przechodzą na fałszywych danych; każda reguła zepsuta celowo daje czerwień. | Polecenie P2. Oczekiwane: pierwszy `$LASTEXITCODE` = `0`, ostatnia linia logu `SELFTEST PASS: <n> cases` z `<n>` co najmniej 290; `Select-String` nic nie drukuje; potem `SELFTEST PASS (<n> cases)` z `<n>` co najmniej 128 i `0`. Zapisz czas. Nie pokazuje się żadne okno ani toast. | 1, 2, 3 |
| Q3 | Zmiana UI daje czerwony raport (ocena na fixture'ach, R6) | Testy ekranów, podsumowania, przechwycenia, klienta CDP i reguły celu strony są zielone. Ocena L3 na fixture'ach jest zielona. Czysty zrzut daje zielony raport, zrzut ze zmienioną nazwą elementu strony głównej daje `drift` i czerwony raport. | Polecenie P3. Oczekiwane: oba `node --test` kończą się `# fail 0` i kodem `0`; `-ProbeAssessCases` drukuje `CASE PASS` przy obu przypadkach (czysty zrzut i `nav-home` → `nav-home-renamed`) i `SELFTEST PASS: 2 cases`, kod `0`. Okno Edge nie pokazuje się. | 3, 4 |
| Q4 | Decyzje (auto) epiki | Decyzje D1–D12 zostają, chyba że któraś jest dla ciebie zła. | Przeczytaj tabelę „Decyzje (auto) do ewentualnego cofnięcia”. Odpowiedz „zostają” albo podaj numer decyzji i co ma być zamiast. | — |
| Q5 | Przygotowanie ALDER do żywych biegów (U1, U2, U3) | Przełącznik `live_run` jest włączony i zacommitowany. W oknie sondy ALDER nie śpi, ekran się nie blokuje, sesja jest zalogowana. Profil Netflixa jest zalogowany. | Polecenie P5 i dwa akapity pod nim. Oczekiwane: commit na `master` z jedną zmienioną linią; `-ShowPlan` kończy się linią `PLAN invocations=...`. Folder `%LOCALAPPDATA%\MediaStation\profiles\netflix` istnieje. Zapisz ustawienia nocy, które wybrałeś. Pamiętaj: od teraz Leady też uruchamiają żywe biegi na końcu epik. | 1, 2 |
| Q6 | Pomiar ekranów (U4, R11) | Pomiar biegnie raz, po 30 min bezczynności. Daje zielony raport z linią `evidence` bez nazw: liczba urządzeń, aktywne urządzenia, czy sonda zajmuje ekran planu, czy zrzut działa przy blokadzie, rada dla `allowLocked`. Po biegu jest znacznik `measure.done`. Drugi pomiar zatrzymuje się od razu. | Polecenie P6. Oczekiwane: bajty `123,...`; `MEASURE marker ...`; `LIVE-RUN green <ścieżka>`, `exit=0`; pozycja `measure` z `result` `pass` i `evidence` `pass: devices <n>; activeDevices <k>; occupiesScreen yes\|no\|unknown; billboardVideo ...; capturedWhileLocked ...; screenshotOrDomOk true; allowLockedAdvice ...; dump <ścieżka>`; `Test-Path` daje `True`; drugi bieg: `MEASURE done-already ...` i `LIVE-RUN could-not-run ...` od razu. Podaj całą linię `evidence`. `error` albo `devices 0`: DW-567, podaj pliki z `raw\`. | 1 |
| Q7 | Okno godzin z commitu (U5) | Skrypt rejestracji odmawia, gdy okno jest tylko w pliku roboczym. Po commicie na `master` drukuje zadanie z godziną `windowStart` i nic nie rejestruje. | Polecenie P7. Oczekiwane: przed commitem `REFUSED config-not-committed: ...`, `2`; po commicie linia `CONFIG refs/heads/master <sha>`, `TRIGGER` z godziną `windowStart`, `NOT-REGISTERED (use -Register)`, `0`. Podaj okno i wynik pomiaru dla AD-23. | 1 |
| Q8 | Rejestracja zadania (U6) | `-Register` rejestruje jedno zadanie `MediaStation-DriftProbe` w folderze `\`, z jednym wyzwalaczem i jedną akcją. Eksport zgadza się z wydrukiem. | Polecenie P8. Oczekiwane: `REGISTERED MediaStation-DriftProbe`, `0`; eksport zgodny z listą pod P8. Każdą różnicę podaj w odpowiedzi (DW-557). | 2 |
| Q9 | Sonda przy zablokowanym ekranie (U7) | `allowLocked` zostaje `false`, chyba że pomiar dał `allowLockedAdvice set-true`. Wtedy decydujesz ty; zmianę commitujesz na `master` i rejestrujesz zadanie ponownie (P8). | Przeczytaj `allowLockedAdvice` z Q6. Odpowiedz „zostaje false” albo „true” z powodem. Przy `true`: zmiana w configu, commit, P7 (drugie wywołanie) i P8. | 2 |
| Q10 | Kilka nocy bez nadzoru (R4, R6) | Sonda biegnie raz na noc w oknie, bez ciebie. Każda noc ma raport `trigger` `probe` z wynikiem `pass`, `drift`, `could-not-run <powód>` albo `error`. `summary.json` ma listę nocy; noc bez raportu (na przykład wyłączony komputer) to `missed`. Po biegu nie ma `foreground.lock`. Sonda nie commituje. Noc z `drift` albo `error` daje `last-alert.txt` i toast. | Po co najmniej 3 nocach: polecenie P9. Oczekiwane: jedna linia `probe` na noc; w `summary.json` noce z `outcome`; `Test-Path` lock daje `False`; `LastTaskResult` `0`, `1` albo `2` (zielony, czerwony, could-not-run); `git status` czysty i brak commitów sondy w `git log`. Celowo możesz wyłączyć ALDER na jedną noc: następny raport pokazuje tę noc jako `missed`. Każdy `drift`, `error` i nieznany powód podaj z linią `evidence` (DW-544). | 2, 3, 4 |
| Q11 | Sonda nie startuje przy tobie (R4) | Gdy w oknie sondy używasz komputera albo działa MediaStation lub Moonlight, sonda nie zaczyna: raport tej nocy to `could-not-run busy`. Twoje wejście w czasie biegu zatrzymuje bieg z `could-not-run user-returned`. | Nieobowiązkowo, jedna noc: zostań przy komputerze (albo uruchom MediaStation) w chwili `windowStart`. Rano P9. Oczekiwane: raport tej nocy `could-not-run busy` (albo `user-returned`, gdy wejście było w czasie biegu); żadne okno Edge na twoim ekranie. Bez próby: `n/a`. | 2 |
| Q12 | Co widać w nocy i alarm dla `missed` (U8, DW-558, DW-571) | Wiesz, czy okno konsoli `powershell.exe` pokazuje się na pulpicie (na UM760 na TV) i czy toast się pokazuje. Decydujesz, czy noc `missed` ma dawać alarm. | Po pierwszej nocy z zadania: powiedz, czy okno konsoli było widać (albo zostało), i czy po nocy `drift`/`error` toast się pokazał. Odpowiedz też: czy noc `missed` ma dawać alarm (dziś tylko wpis w `summary.json`; alarm tylko dla `drift` i `error`)? Zmiana akcji zadania albo reguły alarmu to ticket. | 3, 4 |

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

Werdykt każdego ticketu wpisujesz ty (albo sesja odbioru z twoich słów): `accepted`, `rejected` albo `not-tested`. „Podstawa” to punkty, które obejmują ticket (propozycja tej sesji). 7.10 zmienia tylko dokumenty.

| Tracker | Ticket | Werdykt | Podstawa |
|---|---|---|---|
| MED-136 | initiative-headless-tests/epic-nocna-sonda-dryfu/7.1 | | Q3, Q10, Q4 (D1) (R6) |
| MED-137 | initiative-headless-tests/epic-nocna-sonda-dryfu/7.2 | | Q3, Q6, Q10, Q4 (D3) (R4) |
| MED-138 | initiative-headless-tests/epic-nocna-sonda-dryfu/7.3 | | Q3, Q6, Q10 (R4) |
| MED-139 | initiative-headless-tests/epic-nocna-sonda-dryfu/7.4 | | Q3, Q10, Q4 (D3) (R6) |
| MED-140 | initiative-headless-tests/epic-nocna-sonda-dryfu/7.5 | | Q1, Q3, Q6, Q10 (R4, R6) |
| MED-141 | initiative-headless-tests/epic-nocna-sonda-dryfu/7.6 | | Q3, Q10, Q12, Q4 (D5) (R6) |
| MED-142 | initiative-headless-tests/epic-nocna-sonda-dryfu/7.7 | | Q1, Q2, Q3, Q10, Q11, Q4 (D4, D6, D7) (R4, R6) |
| MED-143 | initiative-headless-tests/epic-nocna-sonda-dryfu/7.8 | | Q1, Q2, Q8, Q12 (R4) |
| MED-144 | initiative-headless-tests/epic-nocna-sonda-dryfu/7.9 | | Q1, Q2, Q6, Q9, Q4 (D9) (R11) |
| MED-145 | initiative-headless-tests/epic-nocna-sonda-dryfu/7.10 | | Q4, Q5 (lista kroków użytkownika) |
| MED-162 | initiative-headless-tests/epic-nocna-sonda-dryfu/7.11 | | Q2, Q10, Q4 (D8, D10) (R6) |
| MED-163 | initiative-headless-tests/epic-nocna-sonda-dryfu/7.12 | | Q2, Q7, Q4 (D11, D12) (R4) |

Werdykty punktów z wymaganiami inicjatywy. Werdykt: `accepted`, `rejected` albo `not-tested`; uwaga: twoje słowa albo to, co widziałeś.

| Rn | Punkt | Werdykt | Uwaga |
|---|---|---|---|
| R4 | Q1: bez twojej zgody nic nie biegnie | | |
| R4 | Q2: reguły sondy, pomiaru i rejestracji (self-testy) | | |
| R6 | Q3: zmiana UI daje czerwony raport (fixture'y) | | |
| R6 | Q4: decyzje (auto) epiki | | |
| R4 | Q5: przygotowanie ALDER (U1–U3) | | |
| R11 | Q6: pomiar ekranów (U4) | | |
| R11 | Q7: okno godzin z commitu (U5) | | |
| R4 | Q8: rejestracja zadania (U6) | | |
| R4 | Q9: sonda przy zablokowanym ekranie (U7) | | |
| R6 | Q10: kilka nocy bez nadzoru | | |
| R4 | Q11: sonda nie startuje przy tobie (nieobowiązkowy) | | |
| R6 | Q12: okno konsoli, toast i alarm dla `missed` (U8) | | |
