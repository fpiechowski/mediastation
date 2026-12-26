---
epic: epic-mapa-pokrycia
type: acceptance-plan
machine: ALDER
base_head: 51385f4f
created: 2026-12-23
status: planned
mode: quick
superseded_by: _bmad-output/releases/acceptance-0.4.0-dev.4-um760.md
verdict: accepted
---

# Odbiór epic-mapa-pokrycia na ALDER: plan

> **Zastąpiony 2026-12-25.** Nie odbieraj tym plikiem. Wszystko nieodebrane odbierasz jednym planem: [odbiór zbiorczy na UM760](../../../releases/acceptance-0.4.0-dev.4-um760.md).
>
> **Odebrany 2026-12-26.** `verdict: accepted` z [odbioru zbiorczego na UM760](../../../releases/acceptance-0.4.0-dev.4-um760.md). Wyniki i werdykty ticketów są tylko tam. Tabele w tym pliku zostają puste.

Odbiór trzeciej epiki inicjatywy `initiative-headless-tests`: „Mapa pokrycia żywych checków” (MED-19, `covers: [R1]`). Epika ma 30 wpisów: 28 ticketów `done` (3.1–3.24, 3.27–3.30) i 2 `dropped` (3.25, 3.26). Wszystkie 28 są scalone. Retro daje werdykt maszyny `accepted-with-open-items` (domknięcie 2026-12-06, po 3.29 i 3.30). To nie jest odbiór użytkownika. Epika nie jest zamknięta. Zamyka ją Sofia dopiero po twoim słowie „accepted”.

To jest plan części tej epiki. Jeden odbiór całej inicjatywy przyjdzie później (`acceptance=coached`). Ta sesja nie odbiera epiki i jej nie zamyka.

Plan przygotowano 2026-12-23 w trybie PREPARE, bez nadzoru, na **ALDER** (`COMPUTERNAME` = ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). `base_head` to `master` `51385f4f`. Sesja nie uruchomiła aplikacji, Edge z oknem, żadnego `tools/check-*` jako żywego checku, testu `Desktop` ani niczego na koncie Netflix. Sesja nie zmieniła przełącznika `live_run`.

Epika zmienia narzędzia bramki i checków, nie produkt. Jej 28 merge'y zmienia tylko `tools/` (104 pliki), `tests/` (27) i `_bmad-output/` (75); `src/` i `web/` zero plików. Dlatego ten odbiór nie uruchamia aplikacji.

## Co odbieramy

- **Mapa pokrycia mówi, co testy bez pulpitu sprawdzają.** Plik `tools/coverage-map.json` ma jedną pozycję na każdy krok każdego żywego checku i na każdą klasę testów `Desktop`. Każda pozycja ma status: `covered` (z nazwą testu), `live-only` (z powodem, np. DRM, dźwięk, Moonlight) albo `gap` (z właścicielem). Linia `MAP covered=… live-only=… gap=…` w raporcie bramki to sygnał R1 inicjatywy.
- **Bramka pilnuje mapy.** Test mapy to ostatni krok bramki (`coverage-map`). Krok checku bez pozycji albo pozycja bez kroku daje czerwień.
- **Każdy żywy check nazywa swoje kroki.** Każdy żywy check ma listę `$Steps` i drukuje jedną linię `STEP` na krok. Stara lista `$ExcludedSteps` zniknęła. Znany czerwony krok wyklucza tylko pole `excluded` w mapie.
- **Raport bramki liczy każdy runner.** Bramka drukuje linię `RUNNER <runner> passed= failed= skipped=` dla dotnet, Vitest, Edge, node, self-testów i checków. Zbiera inwentarz testów z plików tego biegu. Linia `CASE FAIL` daje czerwień kroku także przy kodzie wyjścia 0 (3.29).
- **Bramka jest właścicielem folderu logów.** Folder `-LogDir` ze znacznikiem `.gate-logdir` bramka czyści przed biegiem. Obcy folder albo folder w użyciu daje `FAIL gate-logdir`, nie stare liczby.
- **Dwie listy `-NoDesktop`.** `check-checks-module.ps1 -NoDesktop` pomija tylko przypadki pulpitu (`NODESKTOP excluded=`). Lista odroczona (`DEFERRED excluded=`) to osobne pole.
- **Dodatkowe kroki bramki.** Bundle shella (`npm-build-shell`, 3.23), strażnik miejsc zależnych od konfiguracji (3.24, w kroku `dotnet-test`), linia `DOTNET-SDK version=` (3.28) i krótszy self-test bramki w xUnit (3.30).
- **Czego epika nie robi.** Nie pisze testów dla luk (to `epic-luki-mapy`). Nie ocenia żywego biegu (to `epic-zywy-bieg-raz-na-epike`). Nie zmienia tego, co kroki checków robią i sprawdzają.
- **Co znaczy „accepted”.** Projekt przyjmuje mapę, test mapy, protokół kroków i raport bramki jako podstawę dalszych epik. Otwarte wpisy DW zostają u właścicieli z tabeli „Decyzje (auto)”.

## Źródła

- Epika: `epic-mapa-pokrycia.md` (Done when 1–7, linie 33–41; Boundaries, linia 45; Notes, linie 52–89).
- Retro: `epic-mapa-pokrycia-retrospective.md`: G6 (linie 107–119), „Domknięcie po 3.29 i 3.30” (linie 146–192), „(b) Do odbioru użytkownika” U1–U3 (linie 248–264), Open questions (linie 315–320).
- Handoff Epic Leada: nie ma go już w `%TEMP%\mediastation-briefs` (jest tylko brief tej sesji). Fakty pochodzą z Notes epiki, retro i gita.
- Inicjatywa: `initiative-headless-tests.md`, R1 (linia 30).
- Tickety: `tickets.py status` epiki (30 wpisów, 28 `done`, 2 `dropped`); merge'e `Merge ticket 3.<n>` na osi pierwszego rodzica `master` (trailery `Ticket:` od 3.15).
- Kod na `51385f4f`: `tools/coverage-map.json`, `tools/coverage-map.schema.md`, `tools/test-coverage-map.ps1` (parametry `-MapPath`, `-InventoryDir`, `-SelfTest`, linie 89–93), `tools/run-gates.ps1` (domyślny `-LogDir`, linie 1412–1413), `tools/check-checks-module.ps1` (`$desktopCases`, 10 przypadków; `$deferredEdgeCases = @()`).
- `deferred-work.md`: `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (wpisy w tabeli „Decyzje (auto)”).

## Ewidencja maszynowa

Bramki i biegi nie są tej sesji, chyba że tabela mówi inaczej.

| Źródło | Wynik |
|---|---|
| Bramka końcowa epiki na `master` `6af391c` (Notes epiki, linia 89; retro, linia 161) | `GATE PASS`, 1026 s (17,1 min), `dotnet-test` 133 s, `DOTNET passed=6287`, `MAP covered=2 live-only=252 gap=31`, `DOTNET-SDK version=10.0.402`. |
| Bramka scalająca 7.9 na ALDER, 2026-12-23 07:02 (`%TEMP%\mediastation-briefs\7.9-merge-gate.log`; drzewo kodu równe `51385f4f`) | `GATE PASS`; suma kroków ok. 1946 s (32 min; `selftests` 1090 s); `DOTNET passed=6441 failed=0 skipped=0 desktopExcluded=110`; 6 linii `RUNNER` (dotnet 3813, vitest 2476, vitest-edge 112, node 354, selftest 5364, check 1896 z `skipped=20`); `CHECKS runs=14 failed=0 desktopExcluded=20 deferred=0`; `MAP covered=33 live-only=254 gap=0`; `DOTNET-SDK version=10.0.402`; `NODESKTOP excluded=10` i `DEFERRED excluded=0` w obu edycjach `check-checks-module`. |
| Ta sesja: `pwsh -NoProfile -File tools/test-coverage-map.ps1 -InventoryDir %TEMP%\mediastation-briefs\7.9-merge-gate\inventory` | `MAP covered=33 live-only=254 gap=0`, `MAPTEST PASS`, kod 0, 5 s. |
| Ta sesja: to samo na kopii mapy bez pozycji `check-release-package#1` (plik w `%TEMP%`, potem usunięty) | `FAIL check-release-package#1: the step has no item in the map`, `MAPTEST FAIL: 1 problems`, kod 1. |
| Ta sesja: `pwsh -NoProfile -File tools/test-coverage-map.ps1 -SelfTest` | `SELFTEST PASS: 208 cases`, kod 0, 28 s. |
| Ta sesja: `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` | `SELFTEST PASS (55 cases)`, kod 0, 432 s. |
| Ta sesja: `pwsh -NoProfile -File tools/check-release-package.ps1 -SelfTest` | 36 `CASE PASS`, 0 `CASE FAIL`, `SELFTEST PASS: 36 cases`, kod 0, 1 s. |
| Ta sesja: odczyt `tools/coverage-map.json` (polecenie P2) | 287 pozycji; `covered` 33, `live-only` 254, `gap` 0; 0 pozycji `live-only` bez powodu; 9 `needsPerson`; 2 `excluded` (`check-netflix-dpad#17` DW-540, `check-osk-netflix#F5` DW-539); 20 pozycji `desktop:`. |
| Ta sesja: `git grep -n ExcludedSteps -- tools` | 2 linie, obie tekst, nie zmienna: komentarz `tools/check-dpad-verdict.ps1:258` i reguła `tools/coverage-map.schema.md:143`. 28 z 35 plików `tools/check-*.ps1` ma `$Steps` (7 to czyste checki). |

Liczby z retro (`covered=2 live-only=252 gap=31`, 5 `needsPerson`, 0 `excluded`) to stan na `6af391c`. Późniejsze epiki zmieniły mapę: `epic-kontrakt-strony-headless` i `epic-luki-mapy` zamknęły 31 luk, a `epic-zywy-bieg-raz-na-epike` i backlog dodały `needsPerson` i `excluded`. Punkty niżej podają liczby na `51385f4f`.

Build aplikacji pominięty (odstępstwo od `quick.md`, decyzja E2 niżej).

## Decyzje tego planu (2026-12-23 (auto))

| # | Decyzja | Powód |
|---|---|---|
| E1 | Odbiór na ALDER. Tylko Q1 (U2) biegnie na UM760. | Brief Initiative Leada podaje ALDER. U2 retro wymaga biegu bramki na UM760. |
| E2 | Bez buildu aplikacji. | 28 merge'y epiki nie zmienia `src/` ani `web/`; żaden punkt nie uruchamia aplikacji. |
| E3 | Oczekiwane liczby z `51385f4f`, nie z retro. | Testujesz bieżący `master`. Liczby retro są nieaktualne (sekcja wyżej). |
| E4 | `## Werdykty` ma jeden wiersz na ticket (`Tracker`, `Ticket`, `Werdykt`, `Podstawa`), nie wiersz na Rn, jak mówi brief. Tabela Rn jest osobno, w sekcji „Wymagania inicjatywy”. | Skrypty wydania czytają z `## Werdykty` kolumny po pozycji i łączą werdykt z ticketem (`tools/release-manifest.ps1:282-291`); wiersz Rn dałby tam fałszywy klucz. Kolumna „Podstawa” podaje Rn i punkty. |
| E5 | 3.25 i 3.26 (`dropped`) mają wiersz w `## Werdykty`. | Skill każe dać wiersz każdemu ticketowi epiki. Nie mają merge'a, więc wydanie ich nie czyta. |
| E6 | Każdy ticket epiki to infrastruktura (reguła P3). | Merge'e zmieniają tylko `tools/`, `tests/` i `_bmad-output/`; skrypty wydania nie potrzebują dla nich werdyktu. Werdykt ticketu jest twoją oceną epiki. |

## Polecenia

Polecenia P1–P5 uruchamiasz w oknie PowerShell 7 (`pwsh`), w katalogu głównym checkoutu repo z `master` na `51385f4f` albo nowszym. Na ALDER to `C:\Users\fpiec\mediastation`. Żadne polecenie nie uruchamia aplikacji, Edge z oknem ani niczego na koncie Netflix. Bramka (P1) uruchamia Edge z `--headless=new` w testach L3 i L4 na fixture'ach; to nie jest żywy check (AD-18, AD-19).

P1, bramka na UM760 (Q1; ok. 32 min na ALDER; zacznij od niej i rób inne punkty w czasie biegu). Najpierw sprawdź, że UM760 ma .NET SDK 10, Node, pwsh 7 i Edge:

```powershell
cd <checkout repo na UM760>
git log --oneline -1
dotnet --version; node --version; pwsh --version
$t = Get-Date
pwsh -NoProfile -File tools/run-gates.ps1 -Ref acceptance-3 *> "$env:TEMP\acceptance-3-gate.log"
$LASTEXITCODE
"{0:n0} s" -f ((Get-Date) - $t).TotalSeconds
Select-String -Path "$env:TEMP\acceptance-3-gate.log" -Pattern '^(FAIL |RUNNER |CHECKS |MAP |DOTNET|GATE )' | ForEach-Object Line
```

P2, mapa pokrycia (Q2; odczyt pliku, kilka sekund):

```powershell
$m = Get-Content -Raw tools/coverage-map.json | ConvertFrom-Json
$m.items.Count
$m.items | Group-Object status | Select-Object Name, Count
@($m.items | Where-Object { $_.status -ne 'covered' -and -not $_.reason }).Count
@($m.items | Where-Object { $_.status -eq 'gap' -and -not $_.owner }).Count
@($m.items | Where-Object needsPerson).id
$m.items | Where-Object { $_.excluded } | Select-Object id, excluded
@($m.items | Where-Object { $_.id -like 'desktop:*' }).Count
$m.items | Where-Object status -eq 'live-only' | Get-Random -Count 5 | Select-Object id, reason | Format-List
```

P3, test mapy czerwienieje przy złej mapie (Q3; ok. 30 s; kopia mapy w `%TEMP%`, repo bez zmian). `$inv` to folder inwentarza bramki z P1. Na ALDER bez P1 użyj `"$env:TEMP\mediastation-briefs\7.9-merge-gate\inventory"`.

```powershell
$inv = "$env:TEMP\mediastation-briefs\acceptance-3-gate\inventory"
pwsh -NoProfile -File tools/test-coverage-map.ps1 -InventoryDir $inv
$LASTEXITCODE
$m = Get-Content -Raw tools/coverage-map.json | ConvertFrom-Json
$m.items = @($m.items | Where-Object id -ne 'check-release-package#1')
$tmp = "$env:TEMP\coverage-map-mutant.json"
[IO.File]::WriteAllText($tmp, ($m | ConvertTo-Json -Depth 10))
pwsh -NoProfile -File tools/test-coverage-map.ps1 -MapPath $tmp -InventoryDir $inv
$LASTEXITCODE
Remove-Item $tmp
pwsh -NoProfile -File tools/test-coverage-map.ps1 -SelfTest | Select-Object -Last 1
```

P4, protokół kroków w checkach (Q4; kilka sekund):

```powershell
git grep -n ExcludedSteps -- tools
(git grep -l -E '^\s*\$Steps\s*=' -- 'tools/check-*.ps1').Count
pwsh -NoProfile -File tools/check-release-package.ps1 -SelfTest | Select-String '^CASE (PASS|FAIL) steps'
$LASTEXITCODE
```

P5, self-test bramki (Q5; ok. 7 min w pwsh 7 na ALDER; tylko fałszywe kroki, bez dotnet, npm, aplikacji i Edge):

```powershell
pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest *> "$env:TEMP\gate-selftest.log"
$LASTEXITCODE
Select-String -Path "$env:TEMP\gate-selftest.log" -Pattern 'logdir|case-fail' | ForEach-Object Line
Get-Content "$env:TEMP\gate-selftest.log" -Tail 1
```

P6, dwie listy `-NoDesktop` (Q6; z logów bramki P1; na ALDER bez P1 zamień `acceptance-3-gate` na `7.9-merge-gate`):

```powershell
Select-String -Path "$env:TEMP\mediastation-briefs\acceptance-3-gate\check-checks-module-*.log" -Pattern '^(NODESKTOP|DEFERRED)' | ForEach-Object { "$($_.Filename): $($_.Line)" }
```

## Decyzje (auto) do ewentualnego cofnięcia (U3)

To lista U3 retro (linie 254–264), z dzisiejszym stanem. Każdą możesz cofnąć w odpowiedzi przy Q7 (podaj numer i co ma być zamiast).

| # | Decyzja (retro U3) | Kto, gdzie | Stan na `51385f4f` |
|---|---|---|---|
| D1 | 3.25 (budżet bramki i limity, DW-410) nie zbudowany w tej epice; przekazany do `epic-kontrakt-strony-headless`. | Epic Lead, Notes linie 81, 85 | DW-410 nadal `open` (właściciel `epic-bramka-i-ci`, czeka na pierwszy bieg `ci.yml` w odbiorze). |
| D2 | 3.26 (`cache: npm` w `release.yml`) odrzucony bez budowy; README `setup-node` w przypiętej wersji nie był sprawdzony. | Epic Lead, Notes linia 80 | `release.yml` bez cache. |
| D3 | Wzrost czasu bramki w epice (3.6 +69 s, 3.21 `-SelfTest` +17,8 s; łącznie +2,2 do +3 min) przyjęty do ticketu skracającego 3.30. | Epic Lead, Notes linie 71, 72, 78, 84, 89 | Po 3.30: 17,1 min (reguła 2 min spełniona). Dziś bramka trwa ok. 32 min przez późniejsze epiki (np. self-test `tools/live-run.ps1`), nie przez tę. |
| D4 | Scalanie bez nowej bramki, gdy `master` zmienił tylko pliki rozłączne z gałęzią i z cudzych, zbramkowanych ticketów. | Epic Lead, Notes linia 76; retro P3, X3 | Linia `process:` X3 poszła do Process Leada. |
| D5 | DW-431, DW-433, DW-435, DW-440, DW-444 bez poprawki w tej epice: kody wyjścia zostają (Boundaries). | Epic Lead, Notes linia 83 | DW-435 `closed`; DW-431, DW-433, DW-440, DW-444 `open`, właściciel `epic-zywy-bieg-raz-na-epike`. |
| D6 | 3.16: brak `excluded` w mapie (DW-94 i DW-96 zamknięte). | plan 3.16; retro D10 | Mapa ma dziś 2 `excluded`: DW-539 i DW-540, oba `open`, właściciel `backlog`. Dodane po tej epice. |
| D7 | 3.1: folder `-LogDir` ze znacznikiem jest czyszczony, nie usuwany; stary folder `<ref>-gate` bez znacznika daje raz `FAIL gate-logdir`. | plan 3.1:157, 208 | Bez zmiany. |
| D8 | 3.7: żywe checki nie mają szwu `-Io` (DW-431). | plan 3.7:148 | DW-431 `open`. |
| D9 | 3.18: jedna wartość `run` dla trzech scenariuszy `check-osk-netflix`. | plan 3.18:51 | Naprawione: DW-449 `closed` (ticket 6.5). |
| D10 | Odstępstwa od ticketów z G6 (retro linia 119): 3.4 powód `SKIP` jako wolny tekst; 3.5 self-test `check-release-package` na `CASE` przed 3.7; 3.6 bramka pada bez Edge albo pwsh; 3.12 AC 6 niespełnione w devie, pokryte bramką scalającą; 3.13 bez rodzaju HDCP; 3.15 bez właścicieli `epic-luki-mapy` dla luk poza stronami Netflixa; 3.19 AC 2 niespełnione dosłownie; 3.27 AC 3 tylko w bramce scalającej. | plany ticketów; retro G6 | Bez zmiany. |

Pytania otwarte retro (linie 317–320): (1) czy `NOT-APPLICABLE` bez powodu jest zielone: rozstrzygnięte, DW-450 `done 2026-12-12`; (2) reguła D4: u Process Leada; (3) odbiór U1 i U2 `epic-bramka-i-ci`: nadal otwarty (DW-410); (4) czas bramki na UM760: odpowiada Q1.

## Wymagania inicjatywy

Epika ma `covers: [R1]`. Tabela łączy punkty z wymaganiem. Kolumnę „Werdykt” wypełniasz ty.

| Rn | Punkt | Werdykt | Uwaga |
|---|---|---|---|
| R1 | Q2 Mapa pokrycia (U1) | | Done when 1, 3. `gap` = 0 to praca `epic-luki-mapy` (R2), nie tej epiki. |
| R1 | Q3 Test mapy czerwienieje | | Done when 2, 7. |
| R1 | Q4 Protokół kroków | | Done when 4. |
| R1 | Q5 Self-test bramki | | Done when 5. |
| R1 | Q6 Dwie listy `-NoDesktop` | | Done when 6. |
| R1 | Q1 Bramka na UM760 (U2) | | Done when 5, 6 na drugiej maszynie. |
| — | Q7 Decyzje (auto) (U3) | | Bez Rn. |

## Szybki odbiór, 2026-12-23, HEAD 51385f4f, ALDER

Kryterium: Q1–Q6 przechodzą, gdy widzisz wynik z kolumny „Jak ma działać”. Q1 bez UM760 albo bez SDK na UM760 to `n/a` z powodem; brak narzędzia, który bramka zgłasza czerwienią, to wynik U2, nie błąd epiki. Q7 przechodzi, gdy żadnej decyzji nie cofasz; cofnięcie to decyzja, nie błąd epiki. „Accepted” znaczy: projekt przyjmuje mapę i raport bramki jako podstawę następnych epik, a Sofia zamyka epikę po odbiorze całej inicjatywy.

| # | Funkcja | Jak ma działać | Jak sprawdzić | Done when |
|---|---|---|---|---|
| Q1 | Bramka na UM760 (U2) | Ta sama bramka co na ALDER przechodzi na UM760. Raport ma te same linie co na ALDER. Bez Edge albo pwsh bramka daje czerwień z nazwą kroku (3.6), nie zielony wynik. | Na UM760 polecenie P1. Oczekiwane: `$LASTEXITCODE` = `0`; żadnej linii `FAIL `; 6 linii `RUNNER` (dotnet, vitest, vitest-edge, node, selftest, check), każda `failed=0`, `skipped=0` poza `RUNNER check ... skipped=20`; `CHECKS runs=14 failed=0 desktopExcluded=20 deferred=0`; `MAP covered=33 live-only=254 gap=0`; `DOTNET-SDK version=<wersja>`; ostatnia linia `GATE PASS`. Zapisz czas i porównaj z ok. 1946 s na ALDER. Gdy brakuje SDK, Node, pwsh albo Edge, zapisz, czego brakuje i którą linię `FAIL` dała bramka. | 5, 6 |
| Q2 | Mapa pokrycia (U1) | Każda pozycja ma status. Każda `live-only` i `gap` ma powód, każda `gap` ma właściciela. Podział jest wiarygodny: powody `live-only` mówią, czego test bez pulpitu nie może sprawdzić. | Polecenie P2. Oczekiwane: `287`; `covered` 33 i `live-only` 254 (bez wiersza `gap`); `0`; `0`; 9 identyfikatorów `needsPerson` (5 `check-browserhost-cdp-reset#…`, `check-netflix-preflight#sound`, 3 `check-home-s10#s10-…`); 2 wiersze `excluded` (`check-netflix-dpad#17` DW-540, `check-osk-netflix#F5` DW-539); `20`. Przeczytaj 5 losowych powodów `live-only` i oceń, czy są prawdziwe. Linię `MAP covered=33 live-only=254 gap=0` zobaczysz w wyniku P1 albo P3. | 1, 3 |
| Q3 | Test mapy czerwienieje przy złej mapie | Test mapy przechodzi na prawdziwej mapie. Po usunięciu jednej pozycji daje linię `FAIL` z nazwą kroku i kod 1. Własny self-test (schemat, bijekcja, pole `excluded`, klasy `Desktop`) przechodzi. | Polecenie P3. Oczekiwane: pierwszy bieg `MAP covered=33 live-only=254 gap=0`, `MAPTEST PASS`, kod `0`; drugi bieg `FAIL check-release-package#1: the step has no item in the map`, `MAPTEST FAIL: 1 problems`, kod `1`; ostatnia linia `SELFTEST PASS: <n> cases` (w biegu tej sesji 208). | 2, 7 |
| Q4 | Protokół kroków w żywych checkach | Żaden check nie używa `$ExcludedSteps`. Każdy z 28 żywych checków ma `$Steps`. Self-test checku sprawdza linie `STEP` swoich kroków. | Polecenie P4. Oczekiwane: `git grep` daje 2 linie tekstu (komentarz `tools/check-dpad-verdict.ps1:258`, reguła `tools/coverage-map.schema.md:143`), żadnego przypisania; liczba plików `28`; linie `CASE PASS steps: …` (m.in. `steps: all pass`, `steps: step 2 fails`, `steps: a step throws`), żadnej `CASE FAIL`; kod `0`. | 4 |
| Q5 | Self-test bramki: folder logów i `CASE FAIL` | Self-test bramki sprawdza na fałszywych krokach: czyszczenie folderu ze znacznikiem, `FAIL gate-logdir` przy obcym folderze, liczenie `RUNNER` i czerwień kroku przy `CASE FAIL` z kodem 0 (3.29). | Polecenie P5. Oczekiwane: `$LASTEXITCODE` = `0`; linie przypadków `logdir-stale`, `logdir-foreign`, `logdir-locked`, `logdir-unreadable`, `logdir-file`, `logdir-empty`, `logdir-mutex`, `logdir-runner-temp` i `case-fail-exit-zero`, żadna z `FAIL`; ostatnia linia `SELFTEST PASS (<n> cases)` (w biegu tej sesji 55). Dla pełnego obrazu możesz też uruchomić `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` (Windows PowerShell 5.1). | 5 |
| Q6 | Dwie listy `-NoDesktop` | `-NoDesktop` pomija tylko 10 przypadków pulpitu. Lista odroczona jest pusta od 4.7 i ma własne pole. Linia `CHECKS` liczy je osobno. | Polecenie P6. Oczekiwane: w obu plikach (`-5.1.log`, `-7.log`) `NODESKTOP excluded=10` i `DEFERRED excluded=0`. W wyniku P1 linia `CHECKS ... desktopExcluded=20 deferred=0` (10 w każdej edycji). | 6 |
| Q7 | Decyzje (auto) epiki (U3) | Decyzje D1–D10 zostają, chyba że któraś jest dla ciebie zła. | Przeczytaj tabelę „Decyzje (auto) do ewentualnego cofnięcia (U3)” i pytania otwarte pod nią. Odpowiedz „zostają” albo podaj numer decyzji i co ma być zamiast. | — |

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

Werdykt każdego ticketu wpisujesz ty (albo sesja odbioru z twoich słów): `accepted`, `rejected` albo `not-tested`. „Podstawa” to Rn i punkty, które obejmują ticket (propozycja tej sesji).

| Tracker | Ticket | Werdykt | Podstawa |
|---|---|---|---|
| MED-45 | initiative-headless-tests/epic-mapa-pokrycia/3.1 | | R1: Q1, Q5, Q7 (D7) |
| MED-46 | initiative-headless-tests/epic-mapa-pokrycia/3.2 | | R1: Q3, Q4 |
| MED-47 | initiative-headless-tests/epic-mapa-pokrycia/3.3 | | R1: Q1, Q3 |
| MED-48 | initiative-headless-tests/epic-mapa-pokrycia/3.4 | | R1: Q4, Q5, Q7 (D10) |
| MED-49 | initiative-headless-tests/epic-mapa-pokrycia/3.5 | | R1: Q1, Q3, Q7 (D10) |
| MED-50 | initiative-headless-tests/epic-mapa-pokrycia/3.6 | | R1: Q1, Q5, Q7 (D3, D10) |
| MED-51 | initiative-headless-tests/epic-mapa-pokrycia/3.7 | | R1: Q2, Q4, Q7 (D8) |
| MED-52 | initiative-headless-tests/epic-mapa-pokrycia/3.8 | | R1: Q2, Q4 |
| MED-53 | initiative-headless-tests/epic-mapa-pokrycia/3.9 | | R1: Q2, Q4 |
| MED-54 | initiative-headless-tests/epic-mapa-pokrycia/3.10 | | R1: Q2, Q4 |
| MED-55 | initiative-headless-tests/epic-mapa-pokrycia/3.11 | | R1: Q2, Q4 |
| MED-56 | initiative-headless-tests/epic-mapa-pokrycia/3.12 | | R1: Q2, Q4, Q7 (D10) |
| MED-57 | initiative-headless-tests/epic-mapa-pokrycia/3.13 | | R1: Q2, Q4, Q7 (D10) |
| MED-58 | initiative-headless-tests/epic-mapa-pokrycia/3.14 | | R1: Q2, Q4 |
| MED-59 | initiative-headless-tests/epic-mapa-pokrycia/3.15 | | R1: Q2, Q4, Q7 (D10) |
| MED-60 | initiative-headless-tests/epic-mapa-pokrycia/3.16 | | R1: Q2, Q4, Q7 (D6) |
| MED-61 | initiative-headless-tests/epic-mapa-pokrycia/3.17 | | R1: Q2, Q4 |
| MED-62 | initiative-headless-tests/epic-mapa-pokrycia/3.18 | | R1: Q2, Q4, Q7 (D9) |
| MED-63 | initiative-headless-tests/epic-mapa-pokrycia/3.19 | | R1: Q2 (`needsPerson`), Q4, Q7 (D10) |
| MED-64 | initiative-headless-tests/epic-mapa-pokrycia/3.20 | | R1: Q2 (`desktop:`), Q3 |
| MED-65 | initiative-headless-tests/epic-mapa-pokrycia/3.21 | | R1: Q6, Q2, Q7 (D3) |
| MED-66 | initiative-headless-tests/epic-mapa-pokrycia/3.22 | | R1: Q3, Q4, Q7 (D5) |
| MED-67 | initiative-headless-tests/epic-mapa-pokrycia/3.23 | | Q1 (krok `npm-build-shell`) |
| MED-68 | initiative-headless-tests/epic-mapa-pokrycia/3.24 | | Q1 (krok `dotnet-test`, strażnik konfiguracji) |
| MED-69 | initiative-headless-tests/epic-mapa-pokrycia/3.25 | | Q7 (D1); `dropped`, bez merge'a |
| MED-70 | initiative-headless-tests/epic-mapa-pokrycia/3.26 | | Q7 (D2); `dropped`, bez merge'a |
| MED-71 | initiative-headless-tests/epic-mapa-pokrycia/3.27 | | Q5, Q7 (D10) |
| MED-72 | initiative-headless-tests/epic-mapa-pokrycia/3.28 | | Q1 (linia `DOTNET-SDK version=`) |
| MED-92 | initiative-headless-tests/epic-mapa-pokrycia/3.29 | | Q5 |
| MED-93 | initiative-headless-tests/epic-mapa-pokrycia/3.30 | | Q1 (czas bramki), Q7 (D3) |
