---
title: 'foreground.lock pisze tylko skrypt biegu; MS_FOREGROUND_LOCK_OWNER dla procesów potomnych'
type: feature
ticket: '12'
created: '2026-12-13'
status: ready-for-dev
baseline_revision: '29389e8ccf8243cf523d9fe4d61cb378e6a817d6'
route: full
route_source: pinned
risk: high
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** Dziś `foreground.lock` pisze `tools/pause-measure.ps1`, a nie skrypt żywego biegu. Czytelnik w PowerShellu (`Get-ForegroundLockState`) i w Node (`lockHolder`) nie zna zmiennej `MS_FOREGROUND_LOCK_OWNER`, więc check pod skryptem biegu czekałby na lock własnego skryptu (AD-21, „`foreground.lock`”; Done when 3 epiki).

**Approach:** Obaj czytelnicy traktują lock z `pid` równym zmiennej `MS_FOREGROUND_LOCK_OWNER` jak wolny. Jedna tabela przypadków w `tools/fixtures/foreground-lock-cases.json` biegnie w L4 w PowerShellu (5.1 i 7) i w Node. Skrypt biegu dostaje prawdziwy seam locka (zapis, zmienna dla dzieci, zwolnienie w `finally`). `pause-measure.ps1` przestaje pisać lock i tylko go czyta.

## Boundaries & Constraints

**Always:**
- Format rekordu bez zmian: JSON `{ pid, variant, phase, startedAt }`, UTF-8 bez BOM. Ścieżka locka bez zmian (`%LOCALAPPDATA%\MediaStation\pause-measure\foreground.lock`, `Context.LockPath` modułu, `lockPath` w Node).
- Reguła PowerShella dla pliku bez JSON zostaje przy 5 s (młodszy `held`, starszy `dead`). Reguła Node zostaje ostrzejsza: plik bez JSON albo bez `pid` to zawsze `'unreadable'` (zajęty).
- Wartość zmiennej liczy się tylko wtedy, gdy jest dodatnią liczbą całkowitą w zakresie `int32`, bez spacji (`^[1-9][0-9]{0,9}$` i `<= 2147483647`). Każda inna wartość (pusta, `abc`, `0`, ` 12`) nic nie zmienia. Ta sama reguła po obu stronach.
- Zmienna zwalnia tylko lock, którego rekord ma czytelny `pid` równy zmiennej. Nieczytelny plik zostaje zajęty także przy zmiennej.
- `Get-ForegroundLockState` sprawdza zmienną niezależnie od `-OwnerPid`, więc wywołanie `-OwnerPid 0` (checki) też widzi `own`.
- Żaden test nie dotyka prawdziwej ścieżki locka ani `%LOCALAPPDATA%\MediaStation\live-runs` (strażnik 5.10): tabela, seam i dzieci pracują w folderze tymczasowym.
- Tryb ścisły powodów (6.22, 6.23) zostaje. Nazwy powodów czytaj z `$script:StepReasons` modułu; ten wpis nie dodaje powodu.

**Never:**
- Nie dodawaj kroku bramki ani nie zmieniaj `tools/run-gates.ps1`; nowe przypadki biegną w istniejących krokach (`check-checks-module.ps1`, `node --test tools/*.test.mjs`, `live-run.ps1 -SelfTest`, `pause-measure.ps1 -SelfTest`).
- Nie przepisuj przepływu `pause-measure.ps1` ani pomiaru ekranów (epic-nocna-sonda-dryfu). Tylko minimalne usunięcie zapisu i jego testów zapisu.
- Nie zmieniaj `AGENTS.md` (wpis 20) ani skilli `fp-*`, ani `_bmad/custom/`.
- Nie podłączaj seamu do prawdziwej ścieżki biegu `live-run.ps1` (ścieżka bez przełączników zostaje exit 2 do wpisu 17). Domyślny `Lock` w `Invoke-LiveRunPipeline` zostaje „bez locka”.
- Nie dodawaj do Node sprawdzenia czasu startu procesu (`startedAt`); nie zmieniaj checków (`check-smoke`, `check-supervise` itd.).
- Nie uruchamiaj żywego checku, aplikacji ani Edge z oknem.

## I/O & Edge-Case Matrix

Tabela `tools/fixtures/foreground-lock-cases.json` (wiersze to przypadki L4). PowerShell woła `Get-ForegroundLockState -Path <temp> -OwnerPid 0`; Node woła `lockHolder(<temp>)` (`null` = `free`, `'unreadable'`, inaczej `held`). „Idzie dalej”: PS `free|own|dead`, Node `free`.

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| brak pliku | brak pliku; ze zmienną i bez | PS `free`, Node `free` | brak |
| bez JSON, młodszy | plik pusty albo `{"pid":`, wiek 0 s | PS `held`, Node `unreadable` | brak |
| bez JSON, starszy | plik pusty albo JSON bez `pid`, wiek 60 s | PS `dead`, Node `unreadable` (`differs`: AD-21, Node ostrzejszy) | brak |
| pid żywy | `pid` = własny proces strony, `startedAt` 2999-01-01 (też z BOM) | PS `held`, Node `held` | brak |
| pid martwy | `pid` 2000000000 | PS `dead`, Node `free` | brak |
| pid użyty ponownie | `pid` żywy, `startedAt` 2000-01-01 | PS `dead`, Node `held` (`differs`: Node bez sprawdzenia czasu startu, 8.11, DW-213) | brak |
| pid ze zmiennej | `pid` żywy, zmienna = ten `pid` | PS `own`, Node `free` | brak |
| zmienna innego biegu | `pid` żywy, zmienna `2000000001` | PS `held`, Node `held` | brak |
| zmienna nie jest liczbą | `pid` żywy, zmienna `abc` | PS `held`, Node `held` | wartość pominięta |
| zmienna przy nieczytelnym | plik pusty, wiek 0 s, zmienna ustawiona | PS `held`, Node `unreadable` | brak |
| seam: bieg | wolny lock, pozycja z dzieckiem | plik z `pid` skryptu przez cały bieg; dziecko ma zmienną i widzi `own`; wnuk bez zmiennej widzi `held`; po biegu pliku nie ma, zmienna jak przed biegiem | brak |
| seam: wyjątek | invoker albo zegar rzuca w trakcie | `finally` usuwa plik i przywraca zmienną; zdarzenie `lock` `release` `ok` | błąd skryptu jak dziś: `LIVE-RUN could-not-run none`, exit 2 |
| seam: lock zajęty | żywy obcy `pid` w pliku | `Acquire` daje `$false`; bieg `could-not-run busy`; plik nietknięty | brak |
| seam: lock martwy | martwy `pid` w pliku | plik zastąpiony rekordem skryptu, bieg idzie | brak |
| seam: bieg pod biegiem | zmienna już ustawiona przed `Acquire` | `Acquire` daje `$false`; cudzy plik nietknięty | brak |

</intent-contract>

## Code Map

- `tools/MediaStation.Checks.psm1` -- `Get-ForegroundLockState` (ok. l.356-370): po odczycie rekordu, przed `Test-LockOwnerAlive`, dodaj `own` dla `pid` równego zmiennej; nowa funkcja pomocnicza (np. `Get-ForegroundLockEnvOwner`, zwraca `int` albo 0). `Wait-ForegroundLock` (l.372-395) bez zmiany logiki: `own` już przepuszcza. Teksty `Note` mówią „pause measurement”: zmień na „the live run” razem z przypięciami (`check-checks-module.ps1` ok. l.1699, `check-browserhost-adopt.ps1` ok. l.131: najpierw `git grep "held by the pause measurement"`). Nie zmieniaj prefiksu `foreground.lock still held` (wiersz `Get-StopReason`, ok. l.2084). `Get-IdleFacts` (l.525) woła stan z `-OwnerPid $PID`: bez zmian (`own` daje `busy`, decyzja 6.10). `LockPath` w kontekście (l.91) bez zmian.
- `tools/netflix-probe-common.mjs` -- `lockHolder` (l.198-216): po `unreadable`, przed `process.kill`, zwróć `null`, gdy zmienna jest ważna i równa `String(record.pid)`. Czytaj `process.env` w chwili wywołania. Popraw komentarz (reguła zmiennej, nadal brak 5 s i brak sprawdzenia czasu startu).
- `tools/netflix-probe-common.test.mjs` -- obecny test `lockHolder` (l.345-367) zostaje; dopisz bieg tabeli wzorem `tools/cdp.test.mjs` (l.559-561, `new URL('./fixtures/...', import.meta.url)`). `run-all-check-selftests.ps1` (l.172) bierze każdy `tools/*.test.mjs`, więc test Node wchodzi do bramki sam (Recheck przy epic 5: sprawdzone, bez zmiany).
- `tools/check-checks-module.ps1` -- sekcja locka (l.1290-1329, `$lock`, `$deadPid`, `$sleeper`, `Report`); wzorzec tabeli: `select-cdp-page-target-table` (l.2596-2630: odczyt `-Encoding UTF8`, strażnik tabeli, jeden `Report` na wiersz). Nowe przypadki poza listą przypadków pulpitu.
- `tools/live-run/report.ps1` -- `Invoke-LiveRunPipeline` (l.235-421): seam `-Lock @{ Acquire; Release }`, zdarzenia `lock`, zwolnienie w `finally` (l.387-395) już są. Zmień tylko komentarze „empty until entry 12” (l.249, l.261).
- `tools/live-run.ps1` -- dot-source części (l.119-124); `New-LiveRunFakeSeams` (l.207-316, spec `lock`: `path`, `log`, `refuse`, `throws`); `Get-LiveRunDefaultInvoker` (l.160-171: dziecko tej samej edycji dziedziczy środowisko procesu); `Invoke-PipelineChild` (l.691-711), `Invoke-FakePipeline` (l.1235-1289), `Add-IdleCase`, `Invoke-BreakRuleCases` (l.1666-1676), `ValidateSet` `-BreakRule` (l.107); nagłówek „NOT in this ticket ... (12)” (l.47).
- `tools/live-run/lock.ps1` (nowy) -- prawdziwy seam locka skryptu biegu (Design Notes).
- `tools/pause-measure.ps1` -- zapis: `Enter-ForegroundLock`, `Exit-ForegroundLock` (l.357-385); wywołania: `Enter-Foreground` (l.602-607), `Exit-Foreground` (l.609-615; wołane l.918, l.984); odmowa na starcie `Invoke-RunOwned` (l.1053-1055, exit 4) zostaje; self-test: l.1256 (lock w czasie wariantu), l.1406-1412 (ponowienie `Exit-ForegroundLock`), l.1795-1832 (zapis i stan); nagłówek l.14 i l.28.
- `AGENTS.md` -- ostatni punkt „Acceptance and verification” mówi „Only the runner writes ... foreground.lock”. Zmienia go wpis 20 (MED-132), nie ten wpis.

## Tasks & Acceptance

**Execution:**
- [ ] `tools/fixtures/foreground-lock-cases.json` -- nowa tabela (format w Design Notes), wiersze z macierzy wyżej, co najmniej jeden wiersz na każdy rodzaj: `no-file`, `unreadable-young`, `unreadable-old`, `live`, `dead`, `reused`, `env` -- jedno źródło przypadków dla obu języków (b).
- [ ] `tools/MediaStation.Checks.psm1` -- reguła zmiennej w `Get-ForegroundLockState`, funkcja pomocnicza parsująca zmienną, komentarze i teksty `Note` (patrz Code Map) -- (a).
- [ ] `tools/netflix-probe-common.mjs` -- reguła zmiennej w `lockHolder`, komentarz -- (a).
- [ ] `tools/check-checks-module.ps1` -- przypadek strażnika tabeli `foreground-lock-table`, jeden `Report` na wiersz (`foreground-lock-<name>`), przypadek ujemny `foreground-lock-table-mutation-is-red` (kopia tabeli w `$temp` ze zmienionym `expect.ps` jednego wiersza daje dokładnie jeden czerwony wiersz, ten zmieniony), przypadek `foreground-lock-env-read` (zmienna procesu ustawiona naprawdę, wywołanie bez parametrów zmiennej, `-OwnerPid 0`, wynik `own`; zmienna przywrócona w `finally`) -- (b), verify (1).
- [ ] `tools/netflix-probe-common.test.mjs` -- bieg tabeli: strażnik tabeli, każdy wiersz, przypadek ujemny (wiersz ze zmienionym `expect.node` w pamięci daje dokładnie jedną porażkę), zmienna przywrócona w `finally` -- (b), verify (1).
- [ ] `tools/live-run/lock.ps1` -- `New-LiveRunLockSeam -Path` (Design Notes) -- (c).
- [ ] `tools/live-run.ps1` -- dot-source `live-run\lock.ps1`; spec `lock.real = true` w `New-LiveRunFakeSeams` daje `New-LiveRunLockSeam -Path <path>`; `-BreakRule lock-owner-env` (`Acquire` nie ustawia zmiennej) i `lock-release` (`Release` nie usuwa pliku), oba w `ValidateSet` i w `Invoke-BreakRuleCases`; przypadki self-testu z Design Notes; nagłówek bez „(12)” w liście „NOT in this ticket” -- (c), verify (2).
- [ ] `tools/live-run/report.ps1` -- komentarze o domyślnym `Lock` (seam jest w `lock.ps1`, ścieżkę prawdziwą podaje wpis 17) -- spójność.
- [ ] `tools/pause-measure.ps1` -- usuń `Enter-ForegroundLock` i `Exit-ForegroundLock`; `Enter-Foreground` zostawia `Wait-MediaStationGone` i rzuca `variant-stop:lock-held`, gdy `Get-ForegroundLockState -Path $LockPath -OwnerPid $PID` daje `held`; usuń `Exit-Foreground` z wywołaniami (l.918, l.984) i zdarzenia `lock-acquired`, `lock-released`, `lock-release-failed`; self-test: l.1256 sprawdza, że lock nie powstaje w żadnym etapie; usuń l.1406-1412 i asercje z `Enter-`/`Exit-ForegroundLock` w l.1795-1832 (asercje samego stanu mogą zostać); nagłówek l.14 i l.28: lock tylko czytany, pisze go `tools/live-run.ps1` (AD-21) -- (d).
- [ ] `AGENTS.md` -- bez edycji w tym wpisie. Po zmianie przeczytaj akapit o locku i zapisz w Implementation Notes zdania, które już nie są prawdą („Only the runner writes”, brak przypadku zmiennej); wpisz je w `## Auto Run Result` jako wejście dla wpisu 20 -- granica wpisu 20.
- [ ] plan -- wynik `grep` z verify (3) w Implementation Notes (każde trafienie z nazwą folderu tymczasowego, z którego pochodzi ścieżka); zapis, że z `-OwnerPid 0` zmienna działa (wiersze tabeli i krok 1 dziecka w przypadku seamu) -- verify (3), opis (d).

**Acceptance Criteria:**
- Given tabela `tools/fixtures/foreground-lock-cases.json`, when biegną `check-checks-module.ps1 -NoDesktop` w PowerShell 5.1 i 7 oraz `node --test tools/netflix-probe-common.test.mjs`, then każdy wiersz daje w każdym języku wynik z kolumny tej strony, a wiersze bez `differs` mają ten sam wynik „idzie dalej” po obu stronach.
- Given kopia tabeli z jednym zmienionym oczekiwaniem jednej strony i bez zmiany kodu, when biegnie przypadek ujemny tej strony, then ta strona daje czerwień dokładnie dla tego wiersza.
- Given `live-run.ps1 -TestPipeline` z prawdziwym seamem locka w folderze tymczasowym i fałszywą pozycją dziecka, when bieg się kończy normalnie albo przez wyjątek, then dziecko miało zmienną `MS_FOREGROUND_LOCK_OWNER` z `pid` skryptu i widziało `own`, wnuk bez zmiennej widział `held`, a po biegu pliku locka nie ma.
- Given `-BreakRule lock-owner-env` albo `-BreakRule lock-release`, when biegnie self-test `live-run.ps1`, then exit 1 i linia `CASE FAIL` przypadku tej reguły.
- Given drzewo po zmianie, when biegnie `grep` z sekcji Verification, then poza `tools/live-run.ps1` i `tools/live-run/` żaden skrypt w `tools/` nie tworzy ani nie usuwa `foreground.lock`, a `pause-measure.ps1 -SelfTest` jest zielony w obu edycjach.
- Given gałąź po zmianie, when biegnie `tools/run-gates.ps1`, then ostatnia linia to `GATE PASS`, a linia `MAP` ma `gap=0` i `covered` co najmniej 33.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

Decyzje (2026-12-13 (auto), etap plan, ALDER):

- **`own` dla zmiennej:** `Get-ForegroundLockState` daje `own`, gdy `pid` rekordu równa się `-OwnerPid` albo ważnej zmiennej. Nowy stan nie powstaje, więc `Wait-ForegroundLock`, `Get-IdleFacts` i checki z `-OwnerPid 0` działają bez zmian. Wywołanie `-OwnerPid 0` (`check-smoke`, `check-supervise`, `check-install`, `check-update`, `check-hotfix-driver`) sprawdza zmienną tak samo; ich self-testy piszą rekord z `pid` własnego procesu, który nie jest `pid` skryptu biegu, więc pod skryptem nadal widzą `held`.
- **Node bez czasu startu:** wiersz `reused` ma `differs`, bo Node nie sprawdza `startedAt` (8.11, DW-213) i jest tu ostrzejszy. Zmiana tej reguły nie należy do wpisu.
- **Seam w `tools/live-run/lock.ps1`:** część skryptu biegu, dot-source w `live-run.ps1` jak `idle.ps1`. `grep` z verify (3) wyłącza więc `tools/live-run.ps1` i `tools/live-run/`.
- **pause-measure po zmianie:** czytelnik. Odmawia na starcie (`lock-held`, exit 4) i przed każdym `Enter-Foreground` (`variant-stop:lock-held`), gdy żywy obcy proces trzyma lock. Pod skryptem biegu (zmienna) widzi `own` i idzie. Nie pisze i nie usuwa pliku.

Format tabeli (UTF-8; bajty pliku locka są takie same po obu stronach):

```json
{ "schemaVersion": 1, "cases": [
  { "name": "env-owner", "kind": "env",
    "file": { "text": "{\"pid\":{live},\"variant\":\"live-run\",\"phase\":\"run\",\"startedAt\":\"2999-01-01T00:00:00Z\"}", "ageS": 0, "bom": false },
    "env": "{live}", "expect": { "ps": "own", "node": "free" } },
  { "name": "reused", "kind": "reused", "file": { "text": "{\"pid\":{live},\"startedAt\":\"2000-01-01T00:00:00Z\"}", "ageS": 0 },
    "env": null, "expect": { "ps": "dead", "node": "held" }, "differs": "Node has no start-time check (8.11, DW-213)" } ] }
```

- `file: null` to brak pliku. `{live}` w `text` i w `env` każda strona zamienia na `pid` własnego procesu (`$PID`, `process.pid`). Strona zapisuje `text` jako UTF-8 bez BOM (z U+FEFF na początku przy `bom: true`) i ustawia czas zapisu na teraz minus `ageS` (`LastWriteTimeUtc`, `utimesSync`). Tekst zamiast obiektu, bo PowerShell 7 zamienia daty w `ConvertFrom-Json` na `DateTime`.
- Zmienna: `env: null` usuwa ją na czas wiersza; strona przywraca wartość sprzed tabeli w `finally`.
- Strażnik tabeli (po obu stronach): nazwy unikalne `^[a-z0-9-]+$`; `kind` z listy siedmiu rodzajów i każdy rodzaj co najmniej raz; `expect.ps` z `free|own|dead|held`, `expect.node` z `free|held|unreadable`; `differs` (niepusty tekst) jest dokładnie wtedy, gdy „idzie dalej” się różni.

Seam `New-LiveRunLockSeam -Path` (zwraca `@{ Acquire; Release; Path }`):

- `Acquire`: gdy zmienna już jest ustawiona, `$false` (bieg pod biegiem). Do 5 prób: plik z żywym obcym `pid` albo młody nieczytelny (`held`) daje `$false`; plik `dead` usuwa i próbuje znowu; plik z `pid` tego procesu daje `$false`. Zapis `CreateNew` rekordu `{ pid = $PID; variant = 'live-run'; phase = 'run'; startedAt = <UTC 'o'> }`, przy `IOException` 200 ms i następna próba. Po zapisie ustawia `$env:MS_FOREGROUND_LOCK_OWNER = [string]$PID` (dzieci domyślnego invokera dziedziczą środowisko) i daje `$true`.
- `Release`: usuwa plik tylko wtedy, gdy rekord czytany wprost ma `pid` równy `$PID` (nie przez zmienną), z ponowieniem przy `IOException` (wzór `Invoke-IoRetry` z `pause-measure.ps1`). Zawsze przywraca zmienną sprzed `Acquire` (brak wartości to usunięcie zmiennej).

Przypadki self-testu `live-run.ps1`:

- proces potomny (`Invoke-PipelineChild`, spec `lock = @{ path; real = $true }`): fałszywy check w `-Root` dostaje ścieżkę locka i modułu jako argumenty. Drukuje `STEP 1 PASS`, gdy zmienna jest ważna, rekord pliku ma ten sam `pid` i `Get-ForegroundLockState -Path <lock> -OwnerPid 0` daje `own`. Drukuje `STEP 2 PASS`, gdy wnuk tej samej edycji, uruchomiony bez zmiennej, wypisuje `held`, a jego `Wait-ForegroundLock -LockPath <lock> -LockWaitMinutes 0` daje powód `foreground.lock still held`. Po biegu: pozycja `pass`, zdarzenia `lock` `acquire:True,release:True`, pliku nie ma. Inaczej `STEP <n> FAIL <stan>`.
- w procesie (`Invoke-FakePipeline` z prawdziwym seamem): invoker rzuca; zegar rzuca w pętli (wzór `idle-run-lock-and-hook-released-on-error-in-loop`). Po każdym pliku nie ma, a `$env:MS_FOREGROUND_LOCK_OWNER` ma wartość sprzed biegu.
- `Acquire` przy żywym obcym `pid`, przy martwym `pid` i przy ustawionej zmiennej (wiersze macierzy „seam”).

## Verification

Maszyna: ALDER (`ALDER`, `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Każdą komendę zapisz z kodem wyjścia i commitem; pełny output pełnych przebiegów testów do `%TEMP%\mediastation-briefs\6.12-dev-test-<k>.log`.

**Commands:**
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` -- expected: exit 0; `foreground-lock-table`, każdy `foreground-lock-<name>`, `foreground-lock-table-mutation-is-red`, `foreground-lock-env-read` PASS.
- `node --test tools/netflix-probe-common.test.mjs` -- expected: exit 0, testy tabeli zielone, 0 skip.
- `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest` -- expected: `SELFTEST PASS`, więcej przypadków niż 130, w tym `break-rule-lock-owner-env-is-red` i `break-rule-lock-release-is-red`.
- `pwsh -NoProfile -File tools/pause-measure.ps1 -SelfTest` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/pause-measure.ps1 -SelfTest` -- expected: exit 0 (verify 3).
- verify (3), `grep` w PowerShellu: `git grep -nE "FileMode\]::CreateNew|Enter-ForegroundLock|Exit-ForegroundLock|writeFileSync\(lockPath|unlinkSync\(lockPath|rmSync\(lockPath" -- tools ':(exclude)tools/live-run.ps1' ':(exclude)tools/live-run'` -- expected: brak trafień (dziś: `pause-measure.ps1:368` i wywołania `Enter-/Exit-ForegroundLock`). Drugi: `git grep -nEi "(WriteAllText|WriteAllBytes|Set-Content|Out-File|Remove-Item|\]::Delete|writeFileSync|unlinkSync|rmSync)[^#]*lock" -- tools ':(exclude)tools/live-run.ps1' ':(exclude)tools/live-run'` -- expected: każde trafienie to plik testu w folderze tymczasowym (`$temp`, `$lockWork`, `$Temp` stubu pause-measure z l.1142, `mkdtempSync`); lista z pochodzeniem ścieżki w Implementation Notes.
- strażnik prawdziwych ścieżek: `Test-Path "$env:LOCALAPPDATA\MediaStation\pause-measure\foreground.lock"` i `Test-Path "$env:LOCALAPPDATA\MediaStation\live-runs"` przed i po testach -- expected: oba `False`.
- `tools/run-gates.ps1 -Ref 6.12` w tle, limit 45 min lub więcej, czekaj na ostatnią linię w tej samej turze -- expected: `GATE PASS`; `DOTNET ... failed=0` (`Category!=Desktop`); `MAP covered=<a> live-only=<b> gap=0`, `a >= 33`; linie `RUNNER` z `failed=0`.

**Live (not-applicable: live checks off):**
- Prawdziwy bieg `tools/live-run.ps1` na prawdziwej ścieżce locka z żywym checkiem pod nim (`Wait-ForegroundLock` przepuszcza przez zmienną) -- `not-applicable`, reason `live checks off`; ścieżkę biegu buduje wpis 17.
- Sonda Node na koncie Netflix pod skryptem biegu (`refuseOnBlocks` nie odmawia przy zmiennej) -- `not-applicable`, reason `live checks off`.

## Auto Run Result

Etap plan zakończony na ALDER (2026-12-13), zatrzymanie po planowaniu; status jest w front matter. Plan nie ma `deferred`, nie dodaje wpisu DW. `followup_review_recommended` zostaje `false` na etapie planu: ustawia go tylko Finalize etapu dev z liczby załatanych ustaleń; `risk: high` sam nie uruchamia niezależnego przeglądu (`fp-lead-core/references/review.md`, decyzja użytkownika 2026-11-15).
