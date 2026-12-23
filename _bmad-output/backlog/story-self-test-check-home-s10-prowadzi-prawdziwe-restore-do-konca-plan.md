---
title: 'Self-test check-home-s10 prowadzi prawdziwe -Restore do końca'
type: chore
ticket: '53'
created: '2026-12-23'
status: ready-for-dev
baseline_revision: ''
route: full
route_source: pinned
risk: low
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - 'tools/adr-live-checks-have-no-io-seam.md'
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Traces:** REQ-01, REQ-02, REQ-03, REQ-04, REQ-05

**Problem:** Żaden test nie prowadzi `Invoke-RestoreRun` z `tools/check-home-s10.ps1` do końca. Koniec biegu jest przypięty tylko tekstem źródła i fałszywymi faktami, więc zmiana nazwy pola `Skipped` może dać `restore-moonlight PASS` bez hosta Moonlight. Test przez proces potomny jest dziś niepewny, bo bieg rzuca wyjątek, gdy na maszynie działa jakikolwiek proces `MediaStation`.

**Approach:** Check dostaje jeden szew: nazwę procesu, której szuka test „aplikacja już działa”. Self-test uruchamia prawdziwe `-Restore -Targets moonlight` w procesie potomnym na atrapach i porównuje kod wyjścia oraz linie `STEP`. Bieg ze szwem nigdy nie startuje aplikacji.

## Boundaries & Constraints

**Always:**
- Bez szwu bieg `-Restore` robi dokładnie to samo co przed zmianą: ta sama nazwa procesu, ten sam tekst odmowy, te same linie `STEP`, ten sam kod wyjścia.
- Bieg ze szwem nie startuje aplikacji, nie wywołuje `Stop-RestoreProcesses` i nie wysyła klawiszy.
- Każde dziecko self-testu ma `LOCALAPPDATA` w folderze tymczasowym. Self-test nie czyta i nie zmienia prawdziwej konfiguracji i nie zabija żadnego procesu.
- Zielony wynik w Windows PowerShell 5.1 i w PowerShell 7.

**Never:**
- Ogólny szew `-Io`, szew w innym checku, zmiana kroków S10 albo `-InjectHome`.
- Zmiana architektury, ADR, `tools/coverage-map.json`, `tools/check-checks-module.ps1`, `tools/MediaStation.Checks.psm1` ani plików innych buildów z briefu (backlog-53).
- Proces o nazwie `MediaStation` uruchomiony przez test (patrz Design Notes).
- Żywy check, `tools/live-run.ps1` bez `-SelfTest` albo `-ShowPlan`, ręczne `-Manual` poza dzieckiem self-testu.

## I/O & Edge-Case Matrix

Wspólne wejście: dziecko tej samej edycji z `-Manual -Restore`, atrapami z Code Map, `-MoonlightHost 127.0.0.1` i `-SunshinePort` portu, który nie odpowiada. `not-selected` = `NOT-APPLICABLE not-selected`.

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| REQ-01, REQ-02 | Koniec biegu bez hosta | `-Targets moonlight`, szew = nazwa, której nie ma żaden proces | exit 0; 9 linii `STEP` w kolejności `$Steps`; `restore-moonlight NOT-APPLICABLE no-hardware:moonlight-host`, reszta `not-selected`; brak linii `FAIL: ` i `VERDICT`; konfiguracja dziecka bez zmian | No error expected |
| REQ-03 | Aplikacja działa | `-Targets moonlight`, szew = nazwa procesu self-testu (działa na pewno) | exit 1; `restore-moonlight FAIL`, reszta `not-selected`; po liniach `STEP` linia `FAIL: run aborted: A MediaStation instance is already running; close it and retry.` | Odmowa przed `Restore-AppsJson` i przed pierwszym celem |
| REQ-02 | Szew nie startuje aplikacji | `-Targets edge`, szew = nazwa, której nie ma żaden proces | exit 1; `restore-edge FAIL`, reszta `not-selected`; linia `FAIL: run aborted: ` z tekstem strażnika; konfiguracja dziecka bez zmian | Wyjątek strażnika przed `Stop-RestoreProcesses` |
| REQ-03 | Bieg bez szwu | AST pliku | domyślna wartość szwu to `'MediaStation'`; warunek odmowy jest pierwszą instrukcją `try` w `Invoke-RestoreRun` | Przypadek `wiring:` czerwony |

</intent-contract>

## Code Map

Linie dotyczą `81880cc1`. Plik ma w worktree CRLF, w indeksie LF.

- `tools/check-home-s10.ps1`:
  - `param` 104–124; `$script:TargetsBound` 141 (wzór dla znacznika „szew podany”); opis `entry:` w pomocy 48–50; `.PARAMETER Manual` 62–64.
  - `Invoke-RestoreRun` 1906–1971: odmowa 1918–1920, pętla celów 1926–1930, pętla podsumowania 1945–1959, `Write-HomeSteps` 1961, kod wyjścia 1963–1970. DW-444 podaje stare numery linii (1869, 1907).
  - `Invoke-RestoreTarget` 1707–1904: pominięcie Moonlight 1712–1725, `$appId` 1727, `Stop-RestoreProcesses` 1734, start aplikacji 1739.
  - Pole `Skipped`: zapis 1710 i 1720, odczyt 1701 (`Get-RestoreSkipTargets`) i 1946 (podsumowanie). Fałszywe fakty self-testu mają je w 1042–1051.
  - Self-test: `$argOf`, `$callsOf`, `$placeOf`, `$slotOf` 1145–1183; przypadki `wiring:` 1206 i 1239 (treść wywołań i faktów, nie zmieniaj oczekiwań); `$runEntry` 1242–1258; `$stepString` 1260; `$entryCase` 1266–1284; przypadki `entry:` 1286–1292.
- `tools/MediaStation.Checks.psm1` (tylko odczyt): `Get-MoonlightClientPath` 1031 bierze `moonlightExe` z `<LOCALAPPDATA>\MediaStation\config\settings.json`; `Test-TcpPort` 1888 ma limit 2000 ms; `Wait-ForegroundLock` 401 przechodzi od razu, gdy pliku locka nie ma.
- `tools/check-checks-module.ps1` (tylko odczyt) 1498–1526: reguła kolejności locka i `Get-Process -Name 'MediaStation'` nie liczy wywołań wewnątrz funkcji, więc zmiana argumentu jej nie dotyka.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` 4818–4828: wpis DW-444 (LF).

## Tasks & Acceptance

**Execution:**
- [ ] `tools/check-home-s10.ps1` -- dodaj parametr `[ValidateNotNullOrEmpty()][string]$SeamProcessName = 'MediaStation'` i znacznik `$script:SeamBound = $PSBoundParameters.ContainsKey('SeamProcessName')`. W `Invoke-RestoreRun` zamień literał w warunku odmowy na `Get-Process -Name $SeamProcessName`; tekst odmowy zostaje. W `Invoke-RestoreTarget`, zaraz przed `$appId = ...`, dodaj strażnika: gdy `$script:SeamBound`, rzuć `the seam -SeamProcessName starts no application`. Opisz parametr w `.PARAMETER SeamProcessName`: tylko dla self-testu, ADR, DW-444 -- jedyny szew.
- [ ] `tools/check-home-s10.ps1` -- rozszerz `$runEntry` o tryb atrap i `$entryCase` o jego użycie. Atrapy w folderze dziecka: istniejący plik jako `-MediaStation`, istniejący plik klienta Moonlight, `MediaStation\config\settings.json` z `moonlightExe` na ten plik, `MediaStation\config\apps.json` z treścią kontrolną. Porównaj pliki folderu `config` (nazwy i treść) przed dzieckiem i po nim; dopisz `config=same|changed` do `got` i `want` każdego przypadku `entry:`. Pusty `-Tail` znaczy: brak linii `FAIL: ` i `VERDICT could not run: `. Cztery obecne przypadki zachowują swoje znaczenie -- wspólna droga porównania.
- [ ] `tools/check-home-s10.ps1` -- port bez odpowiedzi: gniazdo TCP związane z `127.0.0.1:0`, bez `Listen`, trzymane przez cały przypadek i zwolnione w `finally` -- nikt inny nie zajmie portu.
- [ ] `tools/check-home-s10.ps1` -- dodaj przypadki `entry:` dla trzech pierwszych wierszy macierzy i przypadek `wiring:` dla czwartego. `wiring:` sprawdza też, że poza `Invoke-SelfTest` nazwa `$SeamProcessName` jest tylko w `param` i w warunku odmowy oraz że strażnik stoi przed `$appId`, czyli przed `try` -- REQ-01, REQ-02, REQ-03.
- [ ] `tools/check-home-s10.ps1` -- popraw opis `entry:` w pomocy i komentarz przy 1064–1068: przypadki biegną też z atrapami do końca `-Restore` -- opis zgodny z kodem.
- [ ] `_bmad-output/backlog/story-self-test-check-home-s10-prowadzi-prawdziwe-restore-do-konca-plan.md` -- wykonaj mutacje z Design Notes na kopii folderu `tools/` w katalogu tymczasowym. Wpisz do `## Implementation Notes` dla każdej: zmianę, kod wyjścia, czerwone przypadki i linię `got:` -- REQ-04.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- we wpisie DW-444 ustaw `status: done <data>`, dodaj `resolution: backlog-53` i linię `Update` z maszyną, commitem kodu, nazwami przypadków i wynikiem mutacji. Nie zmieniaj innych wpisów -- REQ-05.

**Acceptance Criteria:**
- REQ-01: WHEN biegnie `tools/check-home-s10.ps1 -SelfTest`, the system shall wydrukować `CASE PASS` dla przypadku, w którym prawdziwe `-Restore -Targets moonlight` kończy się kodem 0 i ma jedną linię `STEP` na każdy krok z `$Steps`.
- REQ-02: WHILE na maszynie działa proces `MediaStation`, the system shall dać ten sam wynik self-testu, bo dziecko pyta tylko o nazwę ze szwu.
- REQ-03: IF check biegnie bez `-SeamProcessName` i działa proces `MediaStation`, THEN the system shall odmówić z tekstem, liniami `STEP` i kodem 1 takimi jak przed zmianą.
- REQ-04: WHEN pole `Skipped` ma inną nazwę tylko w zapisie albo tylko w jednym z odczytów, the system shall zakończyć self-test kodem 1 z `CASE FAIL` przypadku z REQ-01.
- REQ-05: WHEN ticket się kończy, the system shall mieć wpis DW-444 z `status: done` i datą, linią `Update` z dowodem i odnośnikiem do backlog-53.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

**Maszyna planu:** ALDER (płyta `B760 Pro RS/D4`). Plan powstał bez biegu testów: na maszynie trwała prawdziwa bramka (`run-gates.ps1 -Ref backlog-run2-base2`).

**Dlaczego nazwa procesu, a nie wyłącznik odmowy.** Wyłącznik omijałby warunek, więc test nie sprawdzałby odmowy. Nazwa zostawia jedną drogę kodu: ta sama instrukcja daje odmowę (nazwa działa) i przejście (nazwy nie ma). Domyślną wartość `'MediaStation'` przypina przypadek `wiring:`.

**Dlaczego bez prawdziwego procesu `MediaStation`.** Inne checki pytają o tę samą nazwę, a obok biegną inne buildy i bramka. Atrapa o tej nazwie mogłaby dać im czerwony wynik. Przypadek odmowy używa nazwy procesu self-testu (`(Get-Process -Id $PID).ProcessName`), który działa na pewno.

**Dlaczego strażnik.** Gdy pominięcie Moonlight się zepsuje, dziecko doszłoby do `Stop-RestoreProcesses` (zabija procesy z profilem `profiles\restore-*`) i do startu pliku z `-MediaStation`. Strażnik zatrzymuje je wcześniej. Tryb S10 nie czyta szwu, więc szew nic w nim nie zmienia.

**Mutacje** (kopia `tools/`, self-test w PowerShell 7, każda ma dać kod 1):

| # | Mutacja | Oczekiwany czerwony przypadek |
|---|---------|-------------------------------|
| M1 | `Skipped` → `Omitted` w zapisie (1710 i 1720) | koniec `-Restore`: `restore-moonlight FAIL`, `moonlight: 0/4`, exit 1 |
| M2 | `Skipped` → `Omitted` tylko w `Get-RestoreSkipTargets` (1701) | koniec `-Restore`: `restore-moonlight PASS` (wada z DW-444); także `skip split:` |
| M3 | `Skipped` → `Omitted` tylko w podsumowaniu (1946) | koniec `-Restore`: exit 1 i linia `FAIL: ` |
| M4 | domyślna wartość szwu `'MediaStation'` → `'Other'` | `wiring:` szwu |
| M5 | usunięty warunek odmowy | odmowa działającej aplikacji i `wiring:` szwu |

Nie wykonuj mutacji, która usuwa strażnika: dziecko z `-Targets edge` doszłoby wtedy do `Stop-RestoreProcesses` i do startu pliku.

## Verification

Zapisz przy każdej komendzie nazwę maszyny, kod wyjścia i commit. Nie startuj testów, gdy trwa prawdziwa bramka (`run-gates.ps1` bez `-SelfTest`, mutex `Local\MediaStation.Gate`). W świeżym worktree najpierw `npm run contracts` w `web/` i `dotnet build MediaStation.slnx`.

**Commands:**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-home-s10.ps1 -SelfTest` -- expected: exit 0, `Self-test passed.`, brak `CASE FAIL` (PowerShell 5.1)
- `pwsh -NoProfile -File tools/check-home-s10.ps1 -SelfTest` -- expected: exit 0, `Self-test passed.`, brak `CASE FAIL` (PowerShell 7)
- `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` -- expected: exit 0
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- expected: exit 0; uruchom po poprzedniej komendzie
- `pwsh -NoProfile -File tools/test-coverage-map.ps1 -SelfTest` -- expected: exit 0, `SELFTEST PASS`; bez `-SelfTest` skrypt wymaga inwentarza bramki
- `git diff --stat 81880cc1db08e8bb06ae3d25aea2de2bf59442e3` -- expected: tylko `tools/check-home-s10.ps1`, `deferred-work.md` i ten plan
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` -- gate not run: lead queues it

**Live (not-applicable: live checks off):**
- `tools/check-home-s10.ps1 -Restore` pod `tools/live-run.ps1` na maszynie z hostem Moonlight: 4 kroki `restore-*` jak przed zmianą -- `not-applicable`, powód `live checks off`.
- `tools/check-home-s10.ps1 -Restore` pod `tools/live-run.ps1` przy działającej MediaStation: odmowa `A MediaStation instance is already running; close it and retry.` -- `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: ready-for-dev

Etap planu, ALDER, 2026-12-23. Plan jest gotowy do budowy. Bez biegu testów: trwała prawdziwa bramka (`run-gates.ps1 -Ref backlog-run2-base2`). Gate not run: lead queues it.
