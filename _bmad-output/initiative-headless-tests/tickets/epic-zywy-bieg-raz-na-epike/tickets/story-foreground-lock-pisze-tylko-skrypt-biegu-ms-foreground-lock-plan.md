---
title: 'foreground.lock pisze tylko skrypt biegu; MS_FOREGROUND_LOCK_OWNER dla procesów potomnych'
type: feature
ticket: '12'
created: '2026-12-13'
status: built
baseline_revision: '29389e8ccf8243cf523d9fe4d61cb378e6a817d6'
route: full
route_source: pinned
risk: high
review: thorough
review_source: pinned
lenses_ran:
  - blind-hunter
  - edge-case-hunter
  - verification-gap
  - intent-alignment
review_loop_iteration: 0
followup_review_recommended: true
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
- [x] `tools/fixtures/foreground-lock-cases.json` -- nowa tabela (format w Design Notes), wiersze z macierzy wyżej, co najmniej jeden wiersz na każdy rodzaj: `no-file`, `unreadable-young`, `unreadable-old`, `live`, `dead`, `reused`, `env` -- jedno źródło przypadków dla obu języków (b).
- [x] `tools/MediaStation.Checks.psm1` -- reguła zmiennej w `Get-ForegroundLockState`, funkcja pomocnicza parsująca zmienną, komentarze i teksty `Note` (patrz Code Map) -- (a).
- [x] `tools/netflix-probe-common.mjs` -- reguła zmiennej w `lockHolder`, komentarz -- (a).
- [x] `tools/check-checks-module.ps1` -- przypadek strażnika tabeli `foreground-lock-table`, jeden `Report` na wiersz (`foreground-lock-<name>`), przypadek ujemny `foreground-lock-table-mutation-is-red` (kopia tabeli w `$temp` ze zmienionym `expect.ps` jednego wiersza daje dokładnie jeden czerwony wiersz, ten zmieniony), przypadek `foreground-lock-env-read` (zmienna procesu ustawiona naprawdę, wywołanie bez parametrów zmiennej, `-OwnerPid 0`, wynik `own`; zmienna przywrócona w `finally`) -- (b), verify (1).
- [x] `tools/netflix-probe-common.test.mjs` -- bieg tabeli: strażnik tabeli, każdy wiersz, przypadek ujemny (wiersz ze zmienionym `expect.node` w pamięci daje dokładnie jedną porażkę), zmienna przywrócona w `finally` -- (b), verify (1).
- [x] `tools/live-run/lock.ps1` -- `New-LiveRunLockSeam -Path` (Design Notes) -- (c).
- [x] `tools/live-run.ps1` -- dot-source `live-run\lock.ps1`; spec `lock.real = true` w `New-LiveRunFakeSeams` daje `New-LiveRunLockSeam -Path <path>`; `-BreakRule lock-owner-env` (`Acquire` nie ustawia zmiennej) i `lock-release` (`Release` nie usuwa pliku), oba w `ValidateSet` i w `Invoke-BreakRuleCases`; przypadki self-testu z Design Notes; nagłówek bez „(12)” w liście „NOT in this ticket” -- (c), verify (2).
- [x] `tools/live-run/report.ps1` -- komentarze o domyślnym `Lock` (seam jest w `lock.ps1`, ścieżkę prawdziwą podaje wpis 17) -- spójność.
- [x] `tools/pause-measure.ps1` -- usuń `Enter-ForegroundLock` i `Exit-ForegroundLock`; `Enter-Foreground` zostawia `Wait-MediaStationGone` i rzuca `variant-stop:lock-held`, gdy `Get-ForegroundLockState -Path $LockPath -OwnerPid $PID` daje `held`; usuń `Exit-Foreground` z wywołaniami (l.918, l.984) i zdarzenia `lock-acquired`, `lock-released`, `lock-release-failed`; self-test: l.1256 sprawdza, że lock nie powstaje w żadnym etapie; usuń l.1406-1412 i asercje z `Enter-`/`Exit-ForegroundLock` w l.1795-1832 (asercje samego stanu mogą zostać); nagłówek l.14 i l.28: lock tylko czytany, pisze go `tools/live-run.ps1` (AD-21) -- (d).
- [x] `AGENTS.md` -- bez edycji w tym wpisie. Po zmianie przeczytaj akapit o locku i zapisz w Implementation Notes zdania, które już nie są prawdą („Only the runner writes”, brak przypadku zmiennej); wpisz je w `## Auto Run Result` jako wejście dla wpisu 20 -- granica wpisu 20.
- [x] plan -- wynik `grep` z verify (3) w Implementation Notes (każde trafienie z nazwą folderu tymczasowego, z którego pochodzi ścieżka); zapis, że z `-OwnerPid 0` zmienna działa (wiersze tabeli i krok 1 dziecka w przypadku seamu) -- verify (3), opis (d).

**Acceptance Criteria:**
- Given tabela `tools/fixtures/foreground-lock-cases.json`, when biegną `check-checks-module.ps1 -NoDesktop` w PowerShell 5.1 i 7 oraz `node --test tools/netflix-probe-common.test.mjs`, then każdy wiersz daje w każdym języku wynik z kolumny tej strony, a wiersze bez `differs` mają ten sam wynik „idzie dalej” po obu stronach.
- Given kopia tabeli z jednym zmienionym oczekiwaniem jednej strony i bez zmiany kodu, when biegnie przypadek ujemny tej strony, then ta strona daje czerwień dokładnie dla tego wiersza.
- Given `live-run.ps1 -TestPipeline` z prawdziwym seamem locka w folderze tymczasowym i fałszywą pozycją dziecka, when bieg się kończy normalnie albo przez wyjątek, then dziecko miało zmienną `MS_FOREGROUND_LOCK_OWNER` z `pid` skryptu i widziało `own`, wnuk bez zmiennej widział `held`, a po biegu pliku locka nie ma.
- Given `-BreakRule lock-owner-env` albo `-BreakRule lock-release`, when biegnie self-test `live-run.ps1`, then exit 1 i linia `CASE FAIL` przypadku tej reguły.
- Given drzewo po zmianie, when biegnie `grep` z sekcji Verification, then poza `tools/live-run.ps1` i `tools/live-run/` żaden skrypt w `tools/` nie tworzy ani nie usuwa `foreground.lock`, a `pause-measure.ps1 -SelfTest` jest zielony w obu edycjach.
- Given gałąź po zmianie, when biegnie `tools/run-gates.ps1`, then ostatnia linia to `GATE PASS`, a linia `MAP` ma `gap=0` i `covered` co najmniej 33.

## Implementation Notes

Etap dev na ALDER (`B760 Pro RS/D4`), 2026-12-13, baza `29389e8c`. Decyzje i odstępstwa od planu:

- **Funkcje modułu.** `Get-ForegroundLockEnvOwner` (parsuje zmienną: `\A[1-9][0-9]{0,9}\z` i `<= 2147483647`; `\A`/`\z`, bo `$` w .NET pasuje też przed końcowym znakiem nowej linii; zwraca `int` albo 0) i `Set-ForegroundLockEnvOwner` (ustawia albo usuwa zmienną procesu przez `[NullString]::Value`: w PowerShell 7 zwykłe `$null` dla parametru `string` metody .NET staje się `''` i zmienna zostaje u każdego dziecka jako pusta). Obie są w `Export-ModuleMember` i w `$moved` w `check-checks-module.ps1` (przypadek `import` sprawdza listę eksportów). `Get-ForegroundLockState` sprawdza zmienną po porównaniu z `-OwnerPid`, więc `-OwnerPid 0` działa tak samo.
- **Node.** `lockOwnerEnv()` (eksport) i `lockHolder`: zmienna równa `pid` rekordu daje `null` (wolny); nieczytelny plik zostaje `'unreadable'` także ze zmienną; zmienna czytana w chwili wywołania.
- **Tabela** `tools/fixtures/foreground-lock-cases.json`: 23 wiersze, 7 rodzajów (plan żądał co najmniej jednego na rodzaj), format z Design Notes. Dodatkowe wiersze reguły zmiennej: `env-owner-bom`, `env-other-run`, `env-not-a-number`, `env-empty`, `env-zero`, `env-space-before`, `env-space-after`, `env-leading-zero`, `env-newline-after` (po przeglądzie), `env-above-int32`. Strażnik tabeli i przypadek ujemny po obu stronach (PowerShell: `dead` z `expect.ps` zmienionym na `free`; Node: `live` z `expect.node` zmienionym na `unreadable`, w pamięci). Test Node wchodzi do `run-all-check-selftests.ps1` sam (wzorzec `*.test.mjs`; sprawdzone, bez zmiany).
- **Seam** `tools/live-run/lock.ps1`: `New-LiveRunLockSeam -Path` zwraca `@{ Acquire; Release; Path }`. Bloki to wywołania funkcji `Invoke-LiveRunLockAcquire/Release -Id <id>` (stan w `$script:LiveRunLockStates`), bez domknięcia, bo domknięcie nie widziałoby funkcji skryptu. Odstępstwo od Design Notes: `Acquire` liczy zmienną „już ustawioną" regułą parsera (ważny `pid`), nie każdą niepustą wartością. Po przeglądzie `Acquire` i `Release` ponawiają także po `UnauthorizedAccessException` (plik oczekujący na usunięcie, który Node trzyma z `FILE_SHARE_DELETE`). `-BreakRule lock-owner-env` i `lock-release` są w `ValidateSet` i w `Invoke-BreakRuleCases`.
- **Przypadki self-testu `live-run.ps1`** (141, było 130): w procesie, w nowej funkcji `Invoke-LockSeamCases` (biegnie także z `-BreakRule`): `lock-seam-run-sets-the-owner-variable`, `lock-seam-run-removes-the-file`, `lock-seam-run-releases-on-error` (sprawdzenie widzi `own`, potem zegar rzuca po przebiegu; `finally` usuwa plik, przywraca zmienną, zdarzenie `release` ok), `lock-seam-busy-when-a-live-process-holds-it`, `lock-seam-replaces-a-lock-of-a-dead-pid`, `lock-seam-refuses-a-run-under-a-run`, `lock-seam-direct-rules`, `lock-seam-release-retries-while-a-reader-holds-the-file`; w procesie potomnym (`Invoke-ProcessCases`): `pipeline-real-lock-child-sees-own` (STEP 1: zmienna, rekord i `own` z `-OwnerPid 0`; STEP 2: wnuk bez zmiennej widzi `held` i powód `foreground.lock still held`). Odstępstwo: fałszywy check dostaje ścieżkę locka i modułu w zmiennych procesu `LIVE_RUN_FAKE_LOCK` i `LIVE_RUN_FAKE_MODULE`, nie w argumentach: tekst `run` pozycji mapy nie przenosi ścieżek bezpiecznie. Przypadki `break-rule-lock-owner-env-is-red` (`lock-seam-run-sets-the-owner-variable`) i `break-rule-lock-release-is-red` (`lock-seam-run-removes-the-file`) są czerwone, jak trzeba.
- **pause-measure.ps1.** Usunięte: `Enter-ForegroundLock`, `Exit-ForegroundLock`, `Exit-Foreground`, zdarzenia `lock-acquired`, `lock-released`, `lock-release-failed`, test ponowienia `Exit-ForegroundLock` i asercje zapisu. `Enter-Foreground` zostawia `Wait-MediaStationGone` i rzuca `variant-stop:lock-held`, gdy stan to `held`. Dopisane: asercja, że żaden etap wariantu nie widzi pliku locka; bieg pod zmienną (pomiar startuje i zostawia plik bez zmian); wariant z żywym obcym `pid` w locku zatrzymuje się przed startem przeglądarki. Pozostało: odmowa na starcie `Invoke-RunOwned` (exit 4), czytanie stanu, `Test-PortFree` itd. (cały przepływ pomiaru). Nagłówek mówi, że lock jest tylko czytany. Skrypt ma `#Requires -Version 7.0`, więc jego `-SelfTest` biegnie tylko w pwsh 7 (nie w obu edycjach).
- **Czerwień sprzed zmiany.** `pause-measure.ps1 -SelfTest` był czerwony już na bazie `29389e8c` (sprawdzone na kopii pliku z bazy): asercja `variant: the first hold error keeps its minutes and becomes the error` chce `firstHoldErrorMinutes -eq 1`, a na stubowanym zegarze próbka wypada po 63 s = 1,05 min, które `[math]::Round(..., 1)` daje na PowerShell 7.7.1 jako 1,1. Asercja przyjmuje teraz 1 albo 1,1 (z komentarzem). Kod produktu (zaokrąglanie wartości w wierszu wyniku) bez zmiany: należy do epic-nocna-sonda-dryfu. `pause-measure.ps1 -SelfTest` nie jest krokiem bramki (`run-all-check-selftests.ps1` bierze `check-*.ps1` i `live-run.ps1`).
- **`-OwnerPid 0` ze zmienną** (verify (3), opis (d)): wiersze tabeli `env-owner`, `env-owner-bom` i przypadek `foreground-lock-env-read` wołają `Get-ForegroundLockState ... -OwnerPid 0` i dostają `own`; krok 1 dziecka w `pipeline-real-lock-child-sees-own` robi to samo na prawdziwej zmiennej odziedziczonej przez proces potomny. Self-testy `check-smoke`, `check-supervise`, `check-install`, `check-update`, `check-hotfix-driver` piszą rekord z `pid` własnego procesu; to nie `pid` skryptu biegu, więc pod skryptem nadal dają `held` (Design Notes). Checków nie zmieniono; ich self-testy biegną w bramce (`run-all-check-selftests.ps1`).
- **Teksty `Note`:** „held by the live run; waiting" (moduł) razem z przypięciem `wait-held` w `check-checks-module.ps1`; notatka o ponownie użytym `pid` mówi „not the live run". Prefiks `foreground.lock still held` bez zmian. `git grep "held by the pause measurement"` po zmianie: brak trafień w `tools/`. Komentarze o „pause measurement" w nagłówkach `check-*.ps1` (`check-browserhost-adopt.ps1` itd.) zostały: to opisy pomocy, nie teksty przypięte, a ich zmiana to osobny przegląd pomocy (poza wąską zmianą tego wpisu).
- **grep z verify (3), po zmianie, na commicie planu dev:** pierwszy (`FileMode]::CreateNew|Enter-ForegroundLock|Exit-ForegroundLock|writeFileSync(lockPath|unlinkSync(lockPath|rmSync(lockPath`, poza `tools/live-run.ps1` i `tools/live-run`): brak trafień (kod 1). Drugi (zapis lub usuwanie w linii z `lock`): każde trafienie to plik testowy w folderze tymczasowym. `check-checks-module.ps1` l.1307, 1371-1404, 1762-1782: `$lock`, `$lockTableFile`, `$lockMutantPath` w `$temp` (`check-checks-module-<guid>` w `%TEMP%`); `check-hotfix-driver.ps1`, `check-install.ps1`, `check-smoke.ps1`, `check-supervise.ps1`, `check-update.ps1`: `$lockFile` w `$lockWork` (folder roboczy self-testu w `%TEMP%`); `pause-measure.ps1` l.1300-1312 (`$LockPath` = `Join-Path $Temp 'foreground.lock'` stubu, `$Temp` = `...\stubbed` w `pause-measure-selftest-<guid>` w `%TEMP%`) i l.1762-1790 (`$lock` = `Join-Path $temp 'foreground.lock'`, ten sam folder). Żaden zapis nie idzie do `%LOCALAPPDATA%\MediaStation`. Strażnik prawdziwych ścieżek przed testami i po nich: `Test-Path "$env:LOCALAPPDATA\MediaStation\pause-measure\foreground.lock"` i `Test-Path "$env:LOCALAPPDATA\MediaStation\live-runs"`: oba `False`.
- **Zdania `AGENTS.md`, które przestały być prawdą (wejście dla wpisu 20; `AGENTS.md` nie edytowano).** Ostatni punkt „Acceptance and verification" (akapit o pomiarze pauzy): (1) „Only the runner writes `%LOCALAPPDATA%\MediaStation\pause-measure\foreground.lock`, and only while it needs the foreground, so the lock is free during the hold." Teraz pisze lock tylko skrypt biegu `tools/live-run.ps1` (`New-LiveRunLockSeam`), na cały bieg, a `pause-measure.ps1` go tylko czyta; lock nie jest wolny w czasie przytrzymania pomiaru. (2) „The lock is free when the file is gone, when its `pid` is dead, or when that process started after the lock's `startedAt` (pid reuse; ...). The checks' `Wait-ForegroundLock` (same module) knows all three cases, and also treats an unreadable file older than 5 s as free" brakuje czwartego przypadku: lock z `pid` równym zmiennej `MS_FOREGROUND_LOCK_OWNER` (`own`, także z `-OwnerPid 0`; Node: `lockHolder` daje `null`) jest wolny dla dziecka skryptu biegu; plik nieczytelny zostaje zajęty także ze zmienną. (3) „The measurement holds one of the 2 screens of the Netflix plan ..." i „When it is installed again, these rules hold" opisują pomiar jako właściciela locka; po zmianie pomiar jest czytelnikiem, a lock trzyma skrypt biegu. Wpis 20 (MED-132) ma te zdania przepisać.
- **DW.** Brak nowych wpisów DW (`deferred: []`).

## Plan Change Log

## Review Triage Log

### 2026-12-13 — Review pass
- verdicts: 31 findings — high 0, medium 2, low 20, false 9, maybe-false 0
- findings:
  - Blind Hunter (12):
  - `[low]` `[reject]` pause-measure nie trzyma już locka, więc zamknięcie wzajemne jest jednostronne — plan (Design Notes, decyzja auto) i opis biletu każą pause-measure tylko czytać lock; zadanie `MediaStation-PauseMeasure` nie jest zarejestrowane od 2026-11-05, a przepływ pomiaru przepisuje epic-nocna-sonda-dryfu (pozycja skryptu biegu, AD-21); poprawka to przepisanie przepływu, wyłączone w intencji.
  - `[false]` `[reject]` `AGENTS.md` nie zmieniony i brak żądania `process:` — intencja mówi wprost, że opis locka w `AGENTS.md` zmienia wpis 20 (MED-132); zdania do przepisania są w Implementation Notes.
  - `[low]` `[patch]` w `Wait-ForegroundLock` zostało „not the measurement runner" — poprawione na „not the live run" (`MediaStation.Checks.psm1`); nie ma przypięcia tego tekstu (`git grep`).
  - `[low]` `[reject]` wyścig przy zastępowaniu martwego locka (odczyt `dead`, usunięcie, `CreateNew`) — ten sam wzorzec miał `Enter-ForegroundLock` i skrypt biegu jest jeden naraz (wpis 16: mutex bramki); poprawka (rename atomowy, ponowny odczyt) to nowa złożoność dla przypadku, którego nikt nie spotka.
  - `[low]` `[patch]` brak testu ponowienia `Release` po usunięciu testu `Exit-ForegroundLock` — dodany `lock-seam-release-retries-while-a-reader-holds-the-file` (czytelnik bez `FileShare.Delete`, `Start-Sleep` jako funkcja przypadku, plik znika po jednym ponowieniu). Część o ponowieniu `Acquire` przy `IOException` i o chwilowym błędzie odczytu przy `Release`: odrzucona, `low`, poprawka to nowe gałęzie.
  - `[low]` `[reject]` wszystkie odmowy `Acquire` wyglądają tak samo (`could-not-run busy`) — macierz planu (wiersze „seam: lock zajęty" i „bieg pod biegiem") każe `busy`; osobne powody to nowy powód, a tryb ścisły powodów (6.22, 6.23) zabrania dodawać powód w tym wpisie.
  - `[low]` `[patch]` w tabeli brak wiersza dla zmiennej z końcowym znakiem nowej linii, dla którego komentarz modułu wyjaśnia `\A`/`\z` — dodany wiersz `env-newline-after` (oba języki: `held`). Pozostałe proponowane wiersze (`+123`, `1e3`, `pid` jako tekst, `0`, ujemny, JSON nie będący obiektem): odrzucone, `low`, żaden pisarz ich nie zapisuje, a rozbieżność `pid` 0 jest sprzed zmiany (patrz niżej).
  - `[false]` `[reject]` wiersz `env-empty` testuje po stronie PowerShella „brak zmiennej", nie pustą — sprawdzone: w PowerShell 7 `SetEnvironmentVariable(nazwa, '')` zostawia zmienną pustą (zmierzone: `$null -eq` daje `False`), w 5.1 ją usuwa; oba przypadki dają `held`, a to jest oczekiwanie wiersza.
  - `[false]` `[reject]` przypadek ujemny zmienia dane, a nie kod — historia biletu i AC 2 definiują go jako kopię tabeli ze zmienionym oczekiwaniem jednej strony „bez zmiany kodu"; regresję kodu wykrywają same wiersze.
  - `[low]` `[reject]` asercja `firstHoldErrorMinutes` przyjmuje 1 albo 1,1 — czerwień jest sprzed zmiany (potwierdzona na kopii pliku z bazy `29389e8c`), AC 5 żąda zielonego self-testu, a zaokrąglanie wartości w wierszu wyniku to kod produktu pomiaru (epic-nocna-sonda-dryfu); jedna wartość wymagałaby zmiany tego kodu.
  - `[false]` `[reject]` zdarzenia `lock-*` wycofane bez sprawdzenia czytelników — `git grep "lock-acquired|lock-released|lock-release-failed"` poza `_bmad-output`: brak trafień oprócz nazwy przypadku `idle-run-lock-released-on-error` (inne znaczenie); w `_bmad-output` tylko plany.
  - `[low]` `[patch]` w teście Node dosłowny znak U+FEFF w literale oraz krok 2 fałszywego checku wymagający dokładnie dwóch linii — literał zastąpiony przez `﻿` (sprawdzone bajtami: 0 sekwencji BOM), a linie wnuka są filtrowane z pustych.
  - Edge Case Hunter (10):
  - `[low]` `[reject]` rekord z `pid` 0 daje `own` przy `-OwnerPid 0`, a Node mówi `unreadable` — zachowanie sprzed zmiany (`[int]$record.pid -eq $OwnerPid` bez zmiany), żaden pisarz nie zapisuje `pid` 0; poprawka to nowa gałąź w regule PowerShella.
  - `[low]` `[reject]` `CreateNew` udany, `Write` nieudany (pełny dysk) zostawia pusty plik — pusty plik młodszy niż 5 s jest `held`, starszy `dead` i jest zastąpiony; poprawka wymaga śledzenia stanu zapisu.
  - `[low]` `[patch]` `UnauthorizedAccessException` przy `CreateNew` po usunięciu martwego locka (plik oczekujący na usunięcie, który Node trzyma z `FILE_SHARE_DELETE`) kończy `Acquire` od razu — `Acquire` i pętla usuwania w `Release` ponawiają teraz także po tym wyjątku.
  - `[low]` `[reject]` chwilowy błąd odczytu w `Release` zostawia plik (`Read-LiveRunLockPid` daje 0) — odczyt `File.ReadAllText` dzieli plik do odczytu, a czytelnicy tego pliku (PowerShell, Node) otwierają go do odczytu; wyjątkowy wyłączny uchwyt zostawiłby plik z żywym `pid` do końca procesu: nieprawdopodobne, poprawka to nowa gałąź.
  - `[low]` `[reject]` `Taken` ustawione po zapisie, wyjątek między zapisem a `Taken` pozostawia plik — między zapisem a `Taken` nie ma kodu, który mógłby rzucić (`Dispose`, odczyt zmiennej).
  - `[low]` `[reject]` `Enter-Foreground` sprawdza lock raz i nic go nie trzyma — to samo co pierwszy wiersz Blind Huntera.
  - `[false]` `[reject]` wycofane zdarzenia `lock-*` bez czytelników — to samo co wiersz wyżej: grep bez trafień.
  - `[low]` `[patch]` notatka o martwym `pid` nazywa „measurement runner" — to samo co trzeci wiersz Blind Huntera (poprawione).
  - `[low]` `[reject]` asercja `1` albo `1,1` — to samo co dziesiąty wiersz Blind Huntera.
  - `[low]` `[patch]` przypadek procesu potomnego pokrywa tylko koniec normalny, błąd jest tylko w procesie bez dziecka — `lock-seam-run-releases-on-error` używa teraz fałszywego checku, który widzi `own` i zmienną, a zegar rzuca po przebiegu; plik znika, zmienna wraca, zdarzenia `acquire:True,release:True`.
  - Verification Gap Reviewer (4):
  - `[medium]` `[patch]` odmowa `Enter-Foreground` w środku przebiegu przy `held` bez testu (dziś tylko odmowa startowa `Invoke-Run`) — dodana asercja w `Invoke-StubbedSelfTest`: żywy obcy `pid` w locku, `Invoke-StubVariant` daje `error` `lock-held`, brak startu przeglądarki, `VariantExit` 4, plik bez zmian.
  - `[medium]` `[patch]` ponowienie `Release` przy czytelniku trzymającym plik nie ma testu po usunięciu testu `Exit-ForegroundLock` — to samo co piąty wiersz Blind Huntera (przypadek `lock-seam-release-retries-while-a-reader-holds-the-file`).
  - `[low]` `[reject]` `tools/osk-overlay-probe/run.mjs` ma własną kopię `lockHolder` bez zmiennej — nie jest w mapie pokrycia ani w żadnym skrypcie pod biegiem (grep), a `tools/cdp.mjs` odnotowuje ją jako znaną kopię (DW-213, DW-225); gdy trafi do biegu, wymaga własnej poprawki.
  - `[low]` `[patch]` komentarz nagłówka `check-checks-module.ps1` nie opisuje reguły zmiennej ani nowych przypadków — opis `Get-ForegroundLockState` i `Wait-ForegroundLock` uzupełniony.
  - Intent Alignment Auditor (5):
  - `[false]` `[reject]` intencja (c) „bierze lock na cały bieg" jest sprawdzona tylko na seamie i `-TestPipeline`, nie na prawdziwym biegu — prawdziwy bieg jest wpisem 17 (do tego czasu ścieżka bez przełączników kończy się exit 2), a plan zabrania podpinać seam do prawdziwej ścieżki.
  - `[false]` `[reject]` przypadek ujemny zmienia dane, nie kod strony — to samo co dziewiąty wiersz Blind Huntera (czytanie N1 z `verify (1)`).
  - `[false]` `[reject]` brak zmiany `AGENTS.md`, brak śladu rechecku `run-all-check-selftests.ps1` i sprawdzenia `-OwnerPid 0` w diffie — `AGENTS.md` należy do wpisu 20; recheck i sprawdzenie `-OwnerPid 0` są w Implementation Notes.
  - `[low]` `[reject]` zmiana asercji `firstHoldErrorMinutes` poza intencją — to samo co dziesiąty wiersz Blind Huntera.
  - `[false]` `[reject]` zgodność tabeli to „idzie dalej", nie równe wyniki (E2) — tak mówi opis biletu (reguła Node zostaje ostrzejsza, PowerShella przy 5 s) i kolumna `differs`.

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

### Zapis wykonania (etap dev, ALDER `B760 Pro RS/D4`, 2026-12-13, commit `1e6cbe02832fd9359ffc0a7e9bf02a435fbba7a3`)

Pełny output przebiegów: `%TEMP%\mediastation-briefs\6.12-dev-test-1.log` (check-checks-module, pwsh 7), `6.12-dev-test-2.log` (check-checks-module, Windows PowerShell 5.1), `6.12-dev-test-3.log` (bramka; folder logów kroków bramki jest tymczasowy i znika po przebiegu). Czerwone testy w końcowych przebiegach: brak. Czerwienie po drodze, wszystkie naprawione przed commitem: przypadek `import` (lista eksportów nie miała dwóch nowych funkcji modułu), błąd `Argument types do not match` w pierwszym biegu tabeli PowerShella (`@($List)` zastąpione przez `.ToArray()`), `variant: the first hold error keeps its minutes and becomes the error` w `pause-measure.ps1 -SelfTest` (czerwień sprzed zmiany, patrz Implementation Notes), dwa przypadki `live-run.ps1 -SelfTest` (zmienna po `Set-...(null)` w PowerShell 7 zostawała pusta; przypadek błędu liczył zdarzenie `release`).

| Komenda | Kod | Wynik | Commit |
|---|---|---|---|
| `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` (pełny przebieg, `6.12-dev-test-1.log`; kod po przeglądzie, przed commitem) | 0 | `All module cases passed.`; 25 przypadków `foreground-lock-*` PASS (`foreground-lock-table`, 22 wiersze, `-mutation-is-red`, `-env-read`); wiersz `env-newline-after` dodany po przeglądzie, potwierdzony w bramce | roboczy = `1e6cbe02` bez zmian pliku od tego biegu poza wierszem tabeli |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` (`6.12-dev-test-2.log`) | 0 | `All module cases passed.`, 25 przypadków `foreground-lock-*` PASS | roboczy, przed poprawkami z przeglądu; to samo na `1e6cbe02` w kroku bramki `check-checks-module [5.1]` PASS |
| `node --test tools/netflix-probe-common.test.mjs` | 0 | 48 testów, 0 skip, w tym `lockHolder table: *` (shape, 23 wiersze, przypadek ujemny, przywrócenie zmiennej) | roboczy, po poprawkach z przeglądu |
| `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` | 0 | `SELFTEST PASS: 141 cases` (było 130); `break-rule-lock-owner-env-is-red`, `break-rule-lock-release-is-red`, `pipeline-real-lock-child-sees-own` PASS | roboczy, po poprawkach z przeglądu |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest` | 0 | `SELFTEST PASS: 140 cases` przed poprawkami z przeglądu; na końcowym commicie edycję 5.1 biegnie krok bramki `selftests` | `1e6cbe02` (w bramce) |
| `pwsh -NoProfile -File tools/pause-measure.ps1 -SelfTest` | 0 | `VERDICT PASS`. Skrypt ma `#Requires -Version 7.0`: edycja 5.1 nie jest możliwa | `1e6cbe02` |
| `git grep` z verify (3), pierwszy | 1 | brak trafień | `1e6cbe02` |
| `git grep` z verify (3), drugi | 0 | trafienia tylko w plikach testów w folderach tymczasowych (lista w Implementation Notes) | `1e6cbe02` |
| `Test-Path` `%LOCALAPPDATA%\MediaStation\pause-measure\foreground.lock` i `...\live-runs` (po przebiegach testów i po bramce) | n/d | `False` i `False` | `1e6cbe02` |
| `tools/run-gates.ps1 -Ref 6.12` (w tle, limit 45 min; `6.12-dev-test-3.log`) | proces zakończony; kod nie zapisany (bramka kończy 0 tylko przy `GATE PASS`) | ostatnia linia `GATE PASS`; `DOTNET passed=6440 failed=0 skipped=0 desktopExcluded=110`; `MAP covered=33 live-only=252 gap=0`; `RUNNER dotnet passed=3813 failed=0 skipped=0`, `RUNNER vitest passed=2476 failed=0 skipped=0`, `RUNNER vitest-edge passed=112 failed=0 skipped=0`, `RUNNER node passed=157 failed=0 skipped=0`, `RUNNER selftest passed=5334 failed=0 skipped=0`, `RUNNER check passed=1776 failed=0 skipped=16`; `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`; kroki `selftests` PASS 628,9 s, `check-checks-module [5.1]` i `[7]` PASS | `1e6cbe02` |

Pozycje live (`not-applicable`, reason `live checks off`, a także `verification stage off`): prawdziwy bieg `tools/live-run.ps1` na prawdziwej ścieżce locka z żywym checkiem pod nim (wpis 17); sonda Node na koncie Netflix pod skryptem biegu. Dev nie uruchamiał aplikacji, Edge z oknem ani niczego na koncie Netflix; Edge `--headless=new` działał tylko w krokach bramki (L3).

## Auto Run Result

Wynik etapu dev (ALDER, 2026-12-13); zastępuje blok etapu planu. Brak sesji, które dev uruchomił poza czterema soczewkami przeglądu (blind-hunter, edge-case-hunter, verification-gap, intent-alignment; wszystkie bez zapisu).

**Zmiana.** Skrypt biegu jest jedynym pisarzem `foreground.lock`: `tools/live-run/lock.ps1` (`New-LiveRunLockSeam -Path`, `Acquire` zapisuje rekord `{ pid, variant: live-run, phase: run, startedAt }` przez `CreateNew` i ustawia `MS_FOREGROUND_LOCK_OWNER` na `pid` skryptu, `Release` w `finally` usuwa plik tylko z własnym `pid` i zawsze przywraca zmienną). Oba czytelniki (`Get-ForegroundLockState` i `lockHolder`) widzą lock z `pid` ze zmiennej jako wolny dla dziecka (`own` w PowerShellu także z `-OwnerPid 0`; `null` w Node); nieczytelny plik zostaje zajęty, reguła 5 s (PowerShell) i ostrzejsza reguła Node bez zmian. Jedna tabela 23 wierszy `tools/fixtures/foreground-lock-cases.json` biegnie w `check-checks-module.ps1` (obie edycje) i w teście Node. `pause-measure.ps1` locka nie pisze, tylko czyta.

**Pliki:**
- `tools/MediaStation.Checks.psm1`: `Get-ForegroundLockEnvOwner`, `Set-ForegroundLockEnvOwner` (nowe, eksportowane), reguła zmiennej w `Get-ForegroundLockState`, teksty `Note`.
- `tools/netflix-probe-common.mjs`: `lockOwnerEnv`, reguła w `lockHolder`.
- `tools/netflix-probe-common.test.mjs`: bieg tabeli (shape, wiersze, przypadek ujemny, przywrócenie zmiennej).
- `tools/fixtures/foreground-lock-cases.json` (nowy): tabela przypadków.
- `tools/check-checks-module.ps1`: `foreground-lock-table`, `foreground-lock-<name>`, `foreground-lock-table-mutation-is-red`, `foreground-lock-env-read`; lista `$moved`; przypięcie `wait-held`; nagłówek.
- `tools/live-run/lock.ps1` (nowy): seam locka skryptu biegu.
- `tools/live-run.ps1`: dot-source `lock.ps1`; `real` w specyfikacji locka; `-BreakRule lock-owner-env` i `lock-release`; `Invoke-LockSeamCases` i `pipeline-real-lock-child-sees-own` (141 przypadków); nagłówek.
- `tools/live-run/report.ps1`: komentarze o domyślnym `Lock`.
- `tools/pause-measure.ps1`: usunięty zapis locka, zdarzeń `lock-*` i ich testów; `Enter-Foreground` tylko czyta; nowe asercje; nagłówek; tolerancja asercji zaokrąglenia (czerwień sprzed zmiany).

**Przegląd (thorough, 4 soczewki, 31 ustaleń):** poprawki (`patch`): 8 wpisów po grupowaniu, 10 wierszy (medium 2: test odmowy `Enter-Foreground` w środku przebiegu i test ponowienia `Release`; low 6: tekst notatki, wiersz tabeli `env-newline-after`, literał U+FEFF i filtr linii wnuka, ponowienie po `UnauthorizedAccessException`, przypadek błędu z dzieckiem, nagłówek `check-checks-module`). Odroczone (`defer`) z wpisem DW: 0. Odrzucone: 21 wierszy z powodami w Review Triage Log (low 12, false 9; m.in. jednostronne zamknięcie wzajemne pause-measure i przepisanie przepływu pomiaru należą do epic-nocna-sonda-dryfu, `AGENTS.md` do wpisu 20, wyścig przy zastępowaniu martwego locka i odmowy o tym samym powodzie `busy` są poza zakresem lub nieprawdopodobne, kopia `lockHolder` w `tools/osk-overlay-probe/run.mjs` nie jest w żadnym biegu).

**Zalecenie przeglądu następczego: `true`** (dwa wpisy `medium` załatane). Niezweryfikowane ryzyko: ponowienie po `UnauthorizedAccessException` w `Acquire` i `Release` (plik oczekujący na usunięcie, który Node trzyma z `FILE_SHARE_DELETE`) nie ma testu, bo tego stanu nie da się odtworzyć bez drugiego procesu Node; test ponowienia `Release` zastępuje `Start-Sleep` funkcją przypadku przez stos wywołań.

**Weryfikacja:** zapis komend z kodami i commitem w `## Verification` (końcowa bramka na `1e6cbe02`: `GATE PASS`, `MAP covered=33 live-only=252 gap=0`, `DOTNET passed=6440 failed=0`, wszystkie linie `RUNNER` z `failed=0`).

**Ryzyka szczątkowe:** (1) prawdziwy bieg `tools/live-run.ps1` na prawdziwej ścieżce locka z żywym checkiem pod nim jest `not-applicable` (live checks off; ścieżkę biegu buduje wpis 17); seam jest sprawdzony na ścieżce tymczasowej i na dziecku procesu. (2) `pause-measure.ps1` nie zajmuje już locka, więc po ponownym zainstalowaniu pomiar i skrypt biegu nie wykluczają się wzajemnie; to do przepisania przepływu w epic-nocna-sonda-dryfu. (3) `AGENTS.md` opisuje jeszcze starego pisarza locka; zdania do zmiany są w Implementation Notes (wpis 20).

**Wejście dla wpisu 20 (`AGENTS.md`):** zdania, które przestały być prawdą, są w `## Implementation Notes` (punkt „Zdania `AGENTS.md`, które przestały być prawdą"). `AGENTS.md` nie edytowano.
