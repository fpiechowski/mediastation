---
epic: epic-kontrakt-strony-headless
type: acceptance-plan
machine: ALDER
base_head: 51385f4f
created: 2026-12-23
status: planned
mode: quick
superseded_by: _bmad-output/releases/acceptance-0.4.0-dev.4-um760.md
verdict: accepted
---

# Odbiór epic-kontrakt-strony-headless na ALDER: plan

> **Zastąpiony 2026-12-25.** Nie odbieraj tym plikiem. Wszystko nieodebrane odbierasz jednym planem: [odbiór zbiorczy na UM760](../../../releases/acceptance-0.4.0-dev.4-um760.md).
>
> **Odebrany 2026-12-26.** `verdict: accepted` z [odbioru zbiorczego na UM760](../../../releases/acceptance-0.4.0-dev.4-um760.md). Wyniki i werdykty ticketów są tylko tam. Tabele w tym pliku zostają puste.

Odbiór czwartej epiki inicjatywy `initiative-headless-tests`: „Kontrakt strony w headless Edge” (MED-20, `covers: [R9]`). Wszystkie 26 ticketów (4.1–4.26) mają status `done` i są scalone. 4.1–4.19 to tickety z cięcia. 4.20–4.24 to remediacja z retro (R1–R5). 4.25 i 4.26 dodano w czasie remediacji. Retro daje werdykt maszyny `accepted-with-open-items` (domknięcie 2026-12-11, ostatni merge `031efe47`). To nie jest odbiór użytkownika. Epika nie jest zamknięta. Zamyka ją Sofia dopiero po słowie „accepted” użytkownika.

To jest plan tylko dla części epiki 4. Jeden odbiór całej inicjatywy przyjdzie później (`acceptance=coached`, decyzja użytkownika). Ten odbiór weźmie punkty z tego planu dla epiki 4.

Plan przygotowano 2026-12-23 w trybie PREPARE, bez nadzoru, na **ALDER** (`COMPUTERNAME` = ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). `base_head` to `51385f4f` (`master` w chwili przygotowania). Sesja przygotowania nie uruchomiła aplikacji, Edge z oknem, żadnego `tools/check-*` jako żywego checku, testu `Desktop` ani niczego na koncie Netflix. Nie zmieniła przełącznika `live_run` (zostaje `false`). Testy headless Edge na fixture'ach to nie żywy check (AD-18, AD-19; `AGENTS.md`, „Acceptance and verification”). Sesja je uruchomiła (tabela „Ewidencja maszynowa”).

## Co odbieramy

- **Kontrakt strony Netflixa ma test bez konta i bez ekranu.** Autor drivera Netflixa zmienia selektor i od razu widzi czerwony test. Test biegnie w Edge bez okna (`--headless=new`), na nagranych stronach Netflixa (fixture'y), bez logowania i bez foregroundu. Przed epiką taki błąd pokazywał dopiero żywy check na koncie, a check zajmował komputer.
- **Jedno polecenie dla całej warstwy L3.** `npm run test:edge` w `web/` uruchamia wszystkie testy L3: ekrany przeglądania, okno tytułu, ekran odtwarzania, ekrany błędu i limitu, fakty odtwarzania i długi tytuł kafla w zbudowanym Shellu. Dziś to 112 testów w 9 plikach, na 19 plikach HTML fixture'ów Netflixa.
- **Bramka i CI pilnują kontraktu.** Bramka `tools/run-gates.ps1` ma krok `npm-test-edge` i linię `EDGE version=<x>`. Ten sam krok biegnie w GitHub Actions (`ci.yml`) i przed wydaniem (`release.yml`). Pominięty test to FAIL, nie „skip”. Brak `msedge.exe` to FAIL.
- **Siedem starych przypadków Edge wróciło do bramki.** Przypadki interceptora `fetch` z `check-checks-module.ps1` biegną znowu w każdej bramce (DW-409 zamknięty). Lista odroczona jest pusta. Strażnik sprawdza, że nikt tych przypadków nie wyłączy.
- **Jeden klient CDP i strażnik L0.** `tools/cdp.mjs` ma tryby `fixture`, `account-read` i `account-manual` (ten ostatni tylko jako opis). Test L0 zabrania Playwrighta i Puppeteera. Lista 15 plików PowerShell z własnym `ClientWebSocket` (DW-404) nie może rosnąć.
- **Mapa pokrycia.** 16 pozycji żywych checków z właścicielem tej epiki ma status `covered` z nazwą testu L3. Żadna nie została `gap`.
- **Czego epika nie robi.** Nie ma nocnej sondy (epika 7). Nie migruje 15 plików PowerShell. Nie ma driverów HBO Max i Disney+. Nie sprawdza DRM. Tryb `account-read` nie miał w tej epice odbiorcy.
- **Co znaczy „accepted”.** Projekt przyjmuje warstwę L3 (harness, klient CDP, kontrakt Netflixa, strażnik L0) jako stałą część bramki i CI. Projekt przyjmuje też koszt czasu bramki (decyzje D1 i D2 niżej). Sofia zamyka epikę. Otwarte wpisy DW zostają u właścicieli z tabeli niżej.

## Źródła

- Epika: `epic-kontrakt-strony-headless.md` (Done when 1–6, linie 25–32; Boundaries, linia 36; Notes, linie 45–71).
- Inicjatywa: `_bmad-output/initiative-headless-tests/initiative-headless-tests.md` (R7, linia 36; R9, linia 38; Done when 3 i 4, linie 56–57).
- Retro: `epic-kontrakt-strony-headless-retrospective.md`: Domknięcie (linie 16–43), kryteria G1–G6 (linie 76–83), „Behavior verification” (linie 138–147), „(b) Do odbioru użytkownika” U1–U6 (linie 222–246), „Acceptance verdict” (linie 287–308).
- Handoff Epic Leada: nie ma go już w `%TEMP%\mediastation-briefs` (sprawdzone 2026-12-23). Jego fakty są w Notes epiki i w retro.
- Tickety i plany: `tickets/tickets.toml` (26 wpisów) i 26 par `story-*.md` / `story-*-plan.md`. Merge'e z trailerami `Ticket:` i `Tracker:`: `git log --merges --grep "epic-kontrakt-strony-headless/"`.
- Kod (stan `51385f4f`): `web/package.json` (`test:edge`), `web/page/edge/*.edge.test.ts` (9 plików), `web/page/edge/fixture-cases.ts` (linie 1–8, `MS_FIXTURE_DIR`), `tools/l3-mutation.test.mjs` (linie 1–10, 40–41), `tools/cdp.mjs` (`CDP_MODES`, linia 51), `tools/check-checks-module.ps1` (`-EdgeOnly`, linie 104–114), `tools/run-gates.ps1` (`-Ref`, linia 161), `.github/workflows/ci.yml` (linie 42–59), `.github/workflows/release.yml` (linie 70–88), `tools/coverage-map.json`, `tests/MediaStation.Core.Tests/BrowserAutomationGuardTests.cs`, `tests/MediaStation.Core.Tests/ConfigurationPlaceGuardTests.cs`.
- `deferred-work.md`: `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (wpisy z tabeli właścicieli niżej).
- Wzór formatu: `epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike-alder-acceptance.md`.

## Ewidencja maszynowa

Bramka epiki (Epic Lead i retro, nie ta sesja):

- Bramka końcowa przed remediacją, `master` `8731720`: `GATE PASS`, suma kroków 1155,6 s; `RUNNER vitest-edge passed=106 failed=0 skipped=0`, `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`, `EDGE version=158.0.4370.61`, `MAP covered=18 live-only=252 gap=15` (retro, linia 145).
- Bramka końcowa po remediacji, `master` `597990ad`, z ustawioną `__COMPAT_LAYER`: `GATE PASS`, suma kroków 1357 s (Notes epiki, linia 70).
- Bramki scalające remediacji: `GATE PASS` (4.20 bieg 3, 4.21, 4.22, 4.23-m, 4.26); 4.24 i 4.25 na bramce Ticket Leada (retro, linia 295).

Stan dziś, po epikach 5–7 (nie ta sesja):

- Bramka scalająca 7.9 na ALDER (`%TEMP%\mediastation-briefs\7.9-merge-gate.log`, 2026-12-23): `GATE PASS`, 1928 s; `RUNNER vitest-edge passed=112 failed=0 skipped=0`, `CHECKS runs=14 failed=0 desktopExcluded=20 deferred=0`, `EDGE version=159.0.4402.78`, `MAP covered=33 live-only=254 gap=0`.
- GitHub Actions, `ci.yml`, bieg `49750872416` na `1b431986` (2026-12-16; zawiera wszystkie merge'e epiki 4): `success`; krok „Show the Edge version” drukuje `Edge version: 159.0.4402.55`; `PASS npm-test-edge 282.2 s`, `RUNNER vitest-edge passed=112 failed=0 skipped=0`, `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`, `EDGE version=159.0.4402.55`, `GATE PASS`. Uwaga: `origin/master` to dziś `1b431986`; lokalny `master` ma 331 commitów więcej, więc bieg CI na bieżącym `master` jeszcze nie istnieje.
- Bramka backlog-47 (`gate47.log`, 2026-12-23): jeden czerwony test L3 `netflix-errors.edge.test.ts` („reloads once on a page of a title…”) z `Error: cdp closed`; osobno przechodzi. To DW-566 (backlog). Następne bramki (7.9) są zielone.

Biegi tej sesji na ALDER, `51385f4f`, 2026-12-23 (worktree `doc/initiative-headless-tests-acceptance-epic-kontrakt-strony-headless`, Edge `159.0.4402.78`, bez `__COMPAT_LAYER`):

| Polecenie | Wynik |
|---|---|
| `npm ci`, `npm run contracts`, `npm run build:shell` (w `web/`) | wszystkie kod 0 |
| `npm run test:edge` (w `web/`) | kod 0, 146 s; `Test Files  9 passed (9)`, `Tests  112 passed (112)`; bez okna Edge |
| `node --test tools/l3-mutation.test.mjs` | kod 0, 33 s; `tests 6`, `pass 6`, `fail 0`, `skipped 0`; m.in. „removing the play button of the modal gives a red ring case” z komunikatem `the ring is not on a play` |
| Wariant ręczny P2b (kopia fixture'ów, `nav-home` → `nav-home-renamed` w `browse.html`, `MS_FIXTURE_DIR`, `npm run test:edge -- page/edge/netflix.edge.test.ts`) | kod 1; `Tests  2 failed` i `3 passed (5)`; czerwone: „reports the screen browse, answers the action and puts the ring on a visible card” i „is red without the sheet…”; kopia usunięta po biegu |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -EdgeOnly` | kod 0, 8 s; 7 linii `CASE PASS fetch-interceptor-…`, `All module cases passed.` |
| `node --test tools/cdp.test.mjs` | kod 0, 3 s; `tests 77`, `pass 77`, `fail 0` |
| `dotnet test tests/MediaStation.Core.Tests` z filtrem z P4 (`BrowserAutomationGuardTests` i `ConfigurationPlaceGuardTests`) | kod 0; `total: 171`, `failed: 0`, `succeeded: 171`, `skipped: 0` |
| Odczyt `tools/coverage-map.json` (polecenie P5) | 16 pozycji epiki: każda `covered` z testem `vitest-edge:`; całość `covered=33 live-only=254` (0 `gap`) |
| `gh run list` i `gh run view 49750872416 --log` (tylko odczyt) | wynik w punkcie „Stan dziś” wyżej |

Sesja nie uruchomiła pełnej bramki (brief: dowód bramki epiki wystarcza). Build aplikacji pominięty (odstępstwo od `quick.md`, decyzja E3 niżej).

## Decyzje tego planu (2026-12-23 (auto))

| # | Decyzja | Powód |
|---|---|---|
| E1 | Plan ma `machine: ALDER`, ale punkty Q1 i Q7 (U2 i U1 retro) mają cel UM760. | Brief Initiative Leada podaje ALDER. Retro chce bramki i `test:edge` na drugiej maszynie (UM760); ALDER ma już ten dowód (tabela ewidencji). Gdy UM760 nie ma narzędzi (repo, .NET SDK, Node, Edge), Q1 i Q7 biegną na ALDER, a wynik podaje maszynę. |
| E2 | `## Werdykty` ma jeden wiersz na ticket (26), w kolumnach `Tracker / Ticket / Werdykt / Podstawa`, a nie wiersz na wymaganie. Wymaganie (Rn) jest w kolumnie „Podstawa”. | Brief prosi o tabelę `Rn / pozycja / werdykt / uwaga`. Skill `fp-acceptance` („Verdicts per ticket”) i skrypty wydania czytają werdykt per ticket, po pozycji kolumn. Epika pokrywa jedno wymaganie (R9), więc tabela per wymaganie miałaby jeden wiersz. Tabela „Pokrycie wymagań” niżej daje widok per Rn. |
| E3 | Bez buildu aplikacji. | Epika nie zmienia aplikacji MediaStation (L3 to testy, narzędzia i bramka). Żaden punkt nie uruchamia aplikacji poza nieobowiązkowym Q8. |
| E4 | U3 retro (Q2) ma dwa kroki: test mutacji i wariant ręczny z `npm run test:edge -- page/edge/netflix.edge.test.ts`. | Retro podaje ręcznie pełne `npm run test:edge`. Pełny bieg trwa ok. 2,5 min, a z `MS_FIXTURE_DIR` część suit nie powstaje (`fixture-cases.ts`, linie 4–6). Jeden plik testu daje tę samą czerwień w ok. 30 s (bieg tej sesji). |
| E5 | Oczekiwane liczby w Q1, Q5 i Q7 to stan `master` dziś (`vitest-edge` 112, `MAP covered=33 live-only=254 gap=0`), nie stan z retro (111 i `covered=18 … gap=15`). | Epika 5 zamknęła pozostałe 15 `gap`, a epika 6 dodała pozycje. Liczby z retro dałyby fałszywą czerwień. |

## Polecenia

Każde polecenie uruchamiasz w oknie PowerShell 7 (`pwsh`), w głównym checkoucie `C:\Users\fpiec\mediastation` (jego `master` zawiera `51385f4f`) albo w klonie repo na UM760. Żadne polecenie nie uruchamia aplikacji, Edge z oknem ani niczego na koncie Netflix, chyba że opis mówi inaczej. Testy uruchamiają Edge bez okna (`--headless=new`).

P1, testy L3 (Q1; ok. 4 min; na UM760, gdy możesz):

```powershell
cd C:\Users\fpiec\mediastation\web
npm ci
npm run contracts
npm run build:shell
npm run test:edge
```

P1b, ten sam bieg ze zmienną `__COMPAT_LAYER` (Q1; ticket 4.25; ok. 2,5 min):

```powershell
$env:__COMPAT_LAYER = 'DetectorsAppHealth'
npm run test:edge
Remove-Item Env:\__COMPAT_LAYER
```

P2, test mutacji (Q2; ok. 35 s; po P1):

```powershell
cd C:\Users\fpiec\mediastation
node --test tools/l3-mutation.test.mjs
```

P2b, zmieniony selektor ręcznie (Q2; nieobowiązkowe; ok. 30 s):

```powershell
cd C:\Users\fpiec\mediastation
$fx = Join-Path $env:TEMP 'ms-fx-mutation'
Copy-Item web/page/drivers/netflix/fixtures $fx -Recurse
(Get-Content "$fx\browse.html" -Raw).Replace('data-uia="nav-home"', 'data-uia="nav-home-renamed"') | Set-Content "$fx\browse.html" -NoNewline -Encoding utf8
$env:MS_FIXTURE_DIR = $fx
cd web
npm run test:edge -- page/edge/netflix.edge.test.ts
cd ..
Remove-Item Env:\MS_FIXTURE_DIR
Remove-Item $fx -Recurse -Force
```

P3, siedem przypadków Edge (Q3; ok. 10 s):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -EdgeOnly
$LASTEXITCODE
```

P4, klient CDP i strażniki L0 (Q4; ok. 1 min z buildem testów):

```powershell
node --test tools/cdp.test.mjs
dotnet test tests/MediaStation.Core.Tests --filter "FullyQualifiedName~BrowserAutomationGuardTests|FullyQualifiedName~ConfigurationPlaceGuardTests"
Select-String -Path tools/cdp.mjs -Pattern 'CDP_MODES ='
```

P5, pozycje mapy pokrycia (Q5; tylko odczyt):

```powershell
$m = Get-Content tools/coverage-map.json -Raw | ConvertFrom-Json
$ids = 'check-shell-long-title#all', 'check-netflix-screens#1', 'check-netflix-screens#2', 'check-netflix-screens#3', 'check-netflix-screens#4', 'check-netflix-screens#5', 'check-netflix-screens#6', 'check-netflix-screens#7', 'check-netflix-screens#8', 'check-netflix-playback#2', 'check-netflix-playback#5', 'check-netflix-dpad#3', 'check-netflix-dpad#4', 'check-netflix-dpad#5', 'check-netflix-dpad#7', 'check-netflix-dpad#12'
$m.items | Where-Object { $ids -contains $_.id } | Format-Table id, status
$m.items | Group-Object status | Format-Table Name, Count
```

P6, CI na GitHub (Q6; tylko odczyt):

```powershell
gh run list --workflow ci.yml --branch master -L 3
gh run view 49750872416 --log | Select-String 'Edge version:|RUNNER vitest-edge|EDGE version=|GATE (PASS|FAIL)'
```

P7, pełna bramka (Q7; ok. 32 min na ALDER, dłużej na UM760; nie uruchamiaj, gdy biegnie bramka sesji agenta, bo bramka czeka na mutex):

```powershell
cd C:\Users\fpiec\mediastation
pwsh -NoProfile -File tools/run-gates.ps1 -Ref um760-kontrakt
```

Żywego checku ten odbiór nie potrzebuje. Gdy chcesz uruchomić żywy check ręcznie (poza tym odbiorem), dodaj `-Manual`, na przykład `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-smoke.ps1 -Manual` (uruchamia aplikację i Netflix). Sonda Node: `node tools/netflix-dump-screens.mjs --manual`.

## Decyzje (auto) do ewentualnego cofnięcia

Każdą możesz cofnąć w odpowiedzi przy Q9 (podaj numer i co ma być zamiast). D1–D15 to lista U5 retro (linie 230–245). D16–D19 to decyzje Sofii z Notes epiki.

| # | Decyzja | Kto, gdzie |
|---|---|---|
| D1 | Czas bramki: +129,6 s ponad bazę 1026 s (pomiar 1155,6 s), ponad regułę 2 min. Przyrost zostaje: to cena kontraktu strony w bramce. | Epic Lead, Notes linia 67; retro T1, E1 |
| D2 | Czas bramki po remediacji: 1357 s (+331 s wobec 1026 s), z ustawioną `__COMPAT_LAYER`. Przyrost zostaje; pomiar na spokojnej maszynie i „jeden Edge na suitę” to follow-up epic-luki-mapy. | Epic Lead, Notes linia 70; retro C8, E5 |
| D3 | Jeden Edge na przypadek L3 (izolacja stanu), nie jeden na suitę. | plan 4.9:184 |
| D4 | 16 pozycji mapy ma `covered`, a żywa reszta zostaje w `reason`. | plan 4.14:106-108 |
| D5 | Bodźce w stronie, zastępniki serwisu, wirtualny zegar i wstrzyknięty model odtwarzacza zamiast „`Runtime.evaluate` tylko do asercji” z AD-19. | plany 4.9, 4.10, 4.11, 4.16, 4.17 |
| D6 | Kod L3 jest w `tsc` przez `web/tsconfig.edge.json` (zmienia decyzję 4.3 „`web/page/edge/` poza `tsc`”). | plan 4.22; Notes linia 71 |
| D7 | Brak `msedge.exe` to FAIL w każdym biegu, także poza bramką. | plan 4.7:133 |
| D8 | DW-409 ma status `resolved`. | plan 4.7:136 |
| D9 | Shell mierzony bez hosta; wyjście `live-only` dla `check-shell-long-title#all` nieużyte. | plan 4.18:180 |
| D10 | `account-read` jako lista zakazów z wykryciem i zamknięciem przeglądarki. Uwaga: epika 7 zmieniła to na listę dozwolonych poleceń (AD-19, DW-469 `done 2026-12-22`). | plan 4.12:103, :114, :117 |
| D11 | Strażnik 4.20 czyta pozycję wywołania `Invoke-EdgeHeadlessCases`, nie przepływ sterowania. | handoff dev 4.20; retro R1 |
| D12 | `null` to pusta lista w obu językach wyboru celu strony (`cdp.mjs` i moduł PowerShella). | plan 4.21 |
| D13 | Review po scaleniu 4.23 pominięte; rozwiązanie konfliktu z 4.26 bez przeglądu (DW-477, backlog). | retro C3 |
| D14 | `Start-CheckBrowser` bez zmiany w 4.25; przypadki modułu startują Edge przez `Start-Process` (DW-476 i DW-478 dziś `done`). | plan 4.25; retro C4 |
| D15 | Poprawka 4.26 w harnessie (skrypt za linkiem arkusza `layout.css`), bez zmiany drivera i asercji. Pytanie o prawdziwy serwis to DW-473 (Q8). | plan 4.26; retro C2 |
| D16 | Lista odroczona `$deferredEdgeCases` zostaje jako pusty literał `@()`, nie znika. | Sofia, Notes linia 60 |
| D17 | Fixture'ów jest 19, nie 10; nowy ticket 4.16 dla 9 plików `watch*`. | Sofia, Notes linia 62 |
| D18 | Zamykający test E2E odrzucony: `npm run test:edge` w bramce i test mutacji to weryfikacja całej epiki. | Sofia, Notes linia 54 |
| D19 | DW-404 zostaje `open`: epika dodaje tylko strażnika, migracja 15 plików nie wchodzi. | Sofia, Notes linia 56 |

## Właściciele otwartych wpisów DW

Stan na `51385f4f`.

| Grupa | Wpisy (linia w `deferred-work.md`) | Co to znaczy dla ciebie |
|---|---|---|
| Odbiór użytkownika | DW-473 (5078) | Pytanie o prawdziwy serwis: czy pierścień wchodzi na „Moja lista”, gdy „Odtwórz” nie ma jeszcze szerokości. Odpowiada Q8 (nieobowiązkowy). |
| Znane niestabilne testy L3 | DW-566 (6019), DW-484 (5184), DW-492 (5246); też DW-494 i DW-531 (`TestWaitTests`, poza L3) | Jedna czerwień na tych testach w Q1 albo Q7 to znany efekt. Powtórz bieg i zapisz obie liczby. Druga czerwień na tym samym teście to błąd. |
| `backlog` | DW-464 (4983), DW-465 (4994), DW-471 (5058), DW-472 (5068), DW-475 (5098), DW-477 (5119) | Sprzątanie harnessu L3, luki skanu strażnika L0, duplikaty. Bez wpływu na punkty odbioru. |
| Migracja DW-404 | DW-404 (4411), DW-468 (5026) | 15 plików PowerShell z własnym `ClientWebSocket` i stary filtr celu w checkach. Migracja przy innych zmianach tych plików. |
| Zamknięte od retro | DW-409, DW-467, DW-469, DW-470, DW-476, DW-478 | Bez działania. |

## Pokrycie wymagań

| Rn | Wymaganie | Punkty |
|---|---|---|
| R9 | Kontrakt strony dla drivera Netflixa biegnie w headless Edge, na fixture'ach, bez konta i bez foregroundu; zmieniony selektor daje czerwień (Done when 4 inicjatywy; Done when 1–6 epiki). | Q1, Q2, Q3, Q4, Q5, Q7, Q8 |
| R7 | Testy bez pulpitu biegną w GitHub Actions przy każdym pushu (wspólne z epic-bramka-i-ci; epika 4 dodaje krok `npm-test-edge`). | Q6 |
| R1, R2 | Mapa pokrycia bez luki bez rozstrzygnięcia (epika 4 zamyka swoje 16 pozycji). | Q5 |

## Szybki odbiór, 2026-12-23, HEAD 51385f4f, ALDER

Kryterium: Q1–Q7 przechodzą, gdy widzisz wynik z kolumny „Jak ma działać”. Jedna czerwień na teście z grupy „Znane niestabilne testy L3” w Q1 albo Q7 przechodzi po zielonym powtórzeniu; zapisz to w wyniku. Q1 i Q7 na ALDER zamiast UM760 to nie błąd: wynik podaje maszynę (decyzja E1). Q8 jest nieobowiązkowy: bez obserwacji to `n/a`, nie błąd. Q9 przechodzi, gdy żadnej decyzji (auto) nie cofasz; cofnięcie to decyzja, nie błąd epiki.

| # | Funkcja | Jak ma działać | Jak sprawdzić | Done when |
|---|---|---|---|---|
| Q1 | Testy L3 w headless Edge (U2) | Wszystkie testy L3 biegną w Edge bez okna, na fixture'ach. Nie ma logowania do Netflixa i nie ma okna. Zmienna `__COMPAT_LAYER` w powłoce nie zmienia wyniku (4.25). `build:shell` sprawdza też typy kodu L3 (4.22). | Polecenie P1, na UM760, gdy możesz. Oczekiwane: każde polecenie kończy się bez błędu; na końcu `Test Files  9 passed (9)` i `Tests  112 passed (112)` (więcej, jeśli doszły testy), 0 `skipped`; w czasie biegu nie widzisz okna Edge. Potem polecenie P1b: ten sam wynik. | 1, 5 |
| Q2 | Zmieniony selektor daje czerwień (U3) | Test mutacji zmienia selektor w kopii fixture'u i oczekuje czerwieni; ta sama kopia bez zmiany daje zieleń. Usunięcie przycisku, na który driver stawia pierścień, daje czerwony test pierścienia. | Polecenie P2. Oczekiwane: `tests 6`, `pass 6`, `fail 0`. Nieobowiązkowo polecenie P2b. Oczekiwane: `Tests  2 failed` i `3 passed (5)`; czerwony test „reports the screen browse, answers the action and puts the ring on a visible card”. | 2 |
| Q3 | Siedem przypadków Edge w bramce | Siedem przypadków interceptora `fetch` biegnie w headless Edge na porcie 0. Brak Edge to FAIL, nie SKIP. | Polecenie P3. Oczekiwane: 7 linii `CASE PASS fetch-interceptor-…` (`-live-holds-its-origin`, `-live-lets-another-origin-through`, `-live-holds-file`, `-live-stopped`, `-live-body-file-answers`, `-body-file-is-an-optional-parameter`, `-live-cleanup`), potem `All module cases passed.`; `$LASTEXITCODE` = `0`. | 4, 5 |
| Q4 | Klient CDP i strażnik L0 | `tools/cdp.mjs` ma tryby `fixture`, `account-read` i `account-manual`; jego testy przechodzą. Strażnik L0 zabrania Playwrighta i Puppeteera i nie pozwala dodać 16. pliku z `ClientWebSocket`. Strażnik konfiguracji zna tryb Vite (4.19). | Polecenie P4. Oczekiwane: `tests 77`, `pass 77`, `fail 0`; z `dotnet test`: `total: 171`, `failed: 0`, `skipped: 0`; linia `export const CDP_MODES = Object.freeze(['fixture', 'account-read', 'account-manual']);`. | 3 |
| Q5 | Luki mapy tej epiki zamknięte | 16 pozycji żywych checków z właścicielem tej epiki ma status `covered`. Mapa nie ma żadnego `gap`. | Polecenie P5. Oczekiwane: 16 wierszy, każdy `covered`; w grupach `covered` 33 i `live-only` 254, bez `gap`. | 6 |
| Q6 | Krok L3 w GitHub Actions (U4) | Workflow `ci.yml` na `master` biegnie zielono. Krok „Show the Edge version” drukuje wersję Edge. Bramka w CI ma linię `RUNNER vitest-edge`. | Polecenie P6. Oczekiwane: bieg `49750872416` (`1b431986`, 2026-12-16) ma `success`; w logu `Edge version: 159.0.4402.55`, `RUNNER vitest-edge passed=112 failed=0 skipped=0`, `EDGE version=159.0.4402.55`, `GATE PASS`. Nieobowiązkowo: wypchnij `master` (decyzja twoja) i sprawdź nowy bieg tym samym poleceniem. Ten punkt łączy się z U1 i U2 epic-bramka-i-ci. | 1 |
| Q7 | Pełna bramka na UM760 (U1) | Bramka przechodzi na drugiej maszynie. W czasie biegu nie pokazuje się żadne okno Edge. Bramka przechodzi także wtedy, gdy powłoka ma `__COMPAT_LAYER`. | Polecenie P7, na UM760, gdy możesz. Oczekiwane: ostatnia linia `GATE PASS`; linie `RUNNER vitest-edge passed=112 failed=0 skipped=0` (więcej, jeśli doszły testy), `EDGE version=<x>`, `CHECKS runs=14 failed=0 desktopExcluded=20 deferred=0`, `MAP covered=33 live-only=254 gap=0`. Zapisz czas bramki; porównaj z ALDER: 1928 s (bramka 7.9, 2026-12-23). | 1, 4, 5, 6 |
| Q8 | Pierścień w modalu na prawdziwym Netflixie (U6, DW-473; nieobowiązkowe) | Na prawdziwym serwisie pierścień bez naciśnięcia klawisza stoi na „Odtwórz”, nie na „Moja lista”, w oknie tytułu i na stronie `/title/`, także przy wolnym łączu. | Tylko gdy i tak otwierasz Netflix w MediaStation (na UM760 albo ALDER). Otwórz kafel Netflix. Na stronie głównej naciśnij OK na karcie tytułu. Nie naciskaj innego klawisza. Sprawdź, gdzie stoi pierścień. Powtórz na stronie tytułu (`/title/…`). Oczekiwane: pierścień na „Odtwórz”. Bez obserwacji wpisz `n/a`. | — |
| Q9 | Decyzje (auto) epiki (U5) | Decyzje D1–D19 zostają, chyba że któraś jest dla ciebie zła. | Przeczytaj tabelę „Decyzje (auto) do ewentualnego cofnięcia”. Odpowiedz „zostają” albo podaj numer decyzji i co ma być zamiast. | — |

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

## Werdykty

Werdykt każdego ticketu wpisujesz ty (albo sesja odbioru z twoich słów): `accepted`, `rejected` albo `not-tested`. „Podstawa” podaje wymaganie i punkty, które obejmują ticket (propozycja tej sesji).

| Tracker | Ticket | Werdykt | Podstawa |
|---|---|---|---|
| MED-73 | initiative-headless-tests/epic-kontrakt-strony-headless/4.1 | | R9; Q1, Q7 |
| MED-74 | initiative-headless-tests/epic-kontrakt-strony-headless/4.2 | | R9; Q1, Q4 |
| MED-75 | initiative-headless-tests/epic-kontrakt-strony-headless/4.3 | | R9; Q1 |
| MED-76 | initiative-headless-tests/epic-kontrakt-strony-headless/4.4 | | R9; Q1, Q2 |
| MED-77 | initiative-headless-tests/epic-kontrakt-strony-headless/4.5 | | R9; Q2 |
| MED-78 | initiative-headless-tests/epic-kontrakt-strony-headless/4.6 | | R9; Q3 |
| MED-79 | initiative-headless-tests/epic-kontrakt-strony-headless/4.7 | | R9; Q3, Q7, Q9 (D7, D8, D16) |
| MED-80 | initiative-headless-tests/epic-kontrakt-strony-headless/4.8 | | R9, R7; Q6, Q7 |
| MED-81 | initiative-headless-tests/epic-kontrakt-strony-headless/4.9 | | R9; Q1, Q5, Q9 (D3, D5) |
| MED-82 | initiative-headless-tests/epic-kontrakt-strony-headless/4.10 | | R9; Q1, Q5, Q9 (D5) |
| MED-83 | initiative-headless-tests/epic-kontrakt-strony-headless/4.11 | | R9; Q1, Q5, Q9 (D5) |
| MED-84 | initiative-headless-tests/epic-kontrakt-strony-headless/4.12 | | R9; Q4, Q9 (D10) |
| MED-85 | initiative-headless-tests/epic-kontrakt-strony-headless/4.13 | | R9; Q4, Q9 (D19) |
| MED-86 | initiative-headless-tests/epic-kontrakt-strony-headless/4.14 | | R9, R1, R2; Q5, Q9 (D4) |
| MED-87 | initiative-headless-tests/epic-kontrakt-strony-headless/4.15 | | R9; Q7 |
| MED-102 | initiative-headless-tests/epic-kontrakt-strony-headless/4.16 | | R9; Q1, Q2, Q9 (D5, D17) |
| MED-103 | initiative-headless-tests/epic-kontrakt-strony-headless/4.17 | | R9; Q1, Q5, Q9 (D5) |
| MED-104 | initiative-headless-tests/epic-kontrakt-strony-headless/4.18 | | R9; Q1, Q5, Q9 (D9) |
| MED-105 | initiative-headless-tests/epic-kontrakt-strony-headless/4.19 | | R9; Q4 |
| MED-106 | initiative-headless-tests/epic-kontrakt-strony-headless/4.20 | | R9; Q3, Q7, Q9 (D11) |
| MED-109 | initiative-headless-tests/epic-kontrakt-strony-headless/4.21 | | R9; Q3, Q4, Q9 (D12) |
| MED-107 | initiative-headless-tests/epic-kontrakt-strony-headless/4.22 | | R9; Q1, Q9 (D6) |
| MED-110 | initiative-headless-tests/epic-kontrakt-strony-headless/4.23 | | R9; Q1, Q9 (D13) |
| MED-108 | initiative-headless-tests/epic-kontrakt-strony-headless/4.24 | | R9, R7; Q6, Q7 |
| MED-111 | initiative-headless-tests/epic-kontrakt-strony-headless/4.25 | | R9; Q1, Q3, Q7, Q9 (D14) |
| MED-112 | initiative-headless-tests/epic-kontrakt-strony-headless/4.26 | | R9; Q1, Q8, Q9 (D15) |
