---
title: 'Self-test bramki biegnie w CI i ma brakujące przypadki'
type: feature
ticket: '14'
created: '2026-12-03'
status: ready-for-dev
baseline_revision: '0268d494a17798d3366493ba2077636cb5159003'
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** Żaden test automatyczny nie uruchamia `tools/run-gates.ps1 -SelfTest`: `ci.yml` woła tylko `-Ref ci`, więc regresja w parsowaniu TRX albo w werdykcie bramki przejdzie przez CI (retro D1). Self-test (17 przypadków) nie sprawdza limitu czasu kroku, braku hosta PowerShell, TRX niepoprawnego jako XML ani wyników TRX `Error`, `Timeout`, `Aborted` (retro D2).

**Approach:** Nowa klasa xUnit `RunGatesSelfTestTests` w `MediaStation.Core.Tests` (bez cechy `Desktop`) uruchamia `pwsh ... -File tools/run-gates.ps1 -SelfTest` i wymaga wyjścia 0 i linii `SELFTEST PASS (<n> cases)`; krok `dotnet-test` bramki, więc też `ci.yml`, biegnie ją sam. Self-test dostaje 6 nowych przypadków (17 → 23); każdy daje `FAIL` i `GATE FAIL`.

## Boundaries & Constraints

**Always:**
- Edytujesz tylko: `tools/run-gates.ps1` (przypadki `-SelfTest`, stuby i wydzielenie wyszukiwania hosta do funkcji), nowy `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs`, jedno zdanie `<summary>` w `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` i ten plan.
- `tools/run-gates.ps1` zostaje czystym ASCII (test `The_script_is_plain_ASCII_...`) i działa w Windows PowerShell 5.1 i w pwsh 7.
- Zachowanie bramki bez `-SelfTest` się nie zmienia: te same kroki, linie raportu, kody wyjścia i komunikaty.
- Testy .NET tylko z `--filter "Category!=Desktop"`. Pełny wynik każdego biegu testów zapisz do `%TEMP%\mediastation-briefs\2.14-<etap>-test-<k>.log` (etap i `k` z briefu sesji); ścieżkę i nazwę każdego czerwonego testu wpisz do `## Implementation Notes`.
- Pełna bramka biegnie raz (ok. 15 min), bez powtórki po czerwieni.

**Never:**
- Nie edytuj `ci.yml`, `release.yml`, `CiWorkflowTests.cs`, `ReleaseWorkflowTests.cs`, `CheckInventoryTests.cs`, `deferred-work.md`, `AGENTS.md`, `_bmad/custom/*`, `.agents/skills/*`, `.nimbalyst/trackers/*`.
- `-SelfTest` nie woła `run-all-check-selftests.ps1`, żadnego `tools/check-*.ps1`, aplikacji ani Edge (AD-20).
- Bez nowych parametrów skryptu poza istniejącymi (`-StubCase`, `-StepTimeoutMinutes`, ...); bez zmiany tekstu powodów `FAIL` w głównej ścieżce.
- Nie dodawaj cechy `Desktop` do nowej klasy; test nie otwiera okna (`CreateNoWindow`, stuby z `-NoNewWindow`).
- Bez live checków, bez aplikacji, bez Edge z oknem, nic na koncie Netflix.

## I/O & Edge-Case Matrix

Nowe przypadki `Invoke-SelfTest` (dopisane do `$cases`; `Has`/`Not` to linie wyniku dziecka):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `step-timeout` | Dziecko z `-StepTimeoutMinutes 0.25`; stub `npm-test` startuje wnuka (ta sama powłoka, `Start-Sleep 120`), zapisuje jego PID do `<LogDir>\stub-grandchild.pid`, sam śpi 120 s | Exit ≠ 0; `FAIL npm-test `, `timed out after 0.25 min, the process tree was stopped`, `GATE FAIL`; bez `FAIL dotnet-test`, `GATE PASS`; bieg ≥ 15 s; plik PID jest, a proces o tym PID nie żyje (albo wystartował po zapisie pliku) | Brak pliku PID albo żywy wnuk: problem przypadku; wnuk zawsze zabity w `finally` |
| `no-host` | Dziecko z `PATH` bez katalogów, które mają `pwsh.exe` (przywrócony po biegu) | Exit ≠ 0; `FAIL check-dpad-verdict [7] `, `pwsh.exe (PowerShell 7) not found`, `CHECKS runs=14 failed=7 desktopExcluded=n/a`, `GATE FAIL`; bez `FAIL check-dpad-verdict [5.1]`, `FAIL dotnet-test`, `GATE PASS` | `PATH` przywrócony też przy wyjątku |
| `bad-trx` | Stub `dotnet-test`: `ModA` poprawny (3× `Passed`), `ModB\net10.0_x64\stub.trx` z tekstem, który nie jest XML; exit 0 | Exit ≠ 0; `FAIL dotnet-test `, `DOTNET passed=n/a`, `GATE FAIL`; bez `GATE PASS` | Dobry plik nie maskuje złego |
| `trx-error` / `trx-timeout` / `trx-aborted` | Stub `dotnet-test`: `ModA` z `Passed, Passed, Error` (albo `Timeout`, `Aborted`); exit 0 | Exit ≠ 0; `FAIL dotnet-test `, `1 test(s) failed`, `failed: Probe.Breaks`, `DOTNET passed=2 failed=1 skipped=0`, `GATE FAIL`; bez `GATE PASS` | Exit 0 stuba: `FAIL` pochodzi tylko z TRX |
| Test xUnit, skrypt zdrowy | `pwsh -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest`, katalog roboczy = root repo | Exit 0 i linia `SELFTEST PASS (<n> cases)` z `n >= 23` | `pwsh` nie startuje: `XunitException` z powodem; brak końca w 15 min: zabicie drzewa i porażka |
| Test xUnit, jeden przypadek zepsuty | Odwrócona asercja jednego przypadku | Exit ≠ 0, test czerwony; komunikat ma kod wyjścia, linie `FAIL selftest <case>` z problemami i ostatnie linie wyniku | Bez błędu kompilacji |

</intent-contract>

## Code Map

- `tools/run-gates.ps1` (609 linii, baza `0268d49`):
  - `Get-StubScript` (245-299): gałąź `dotnet-test` (250-270) buduje pliki TRX z listy wyników; nazwa `Probe.Breaks` tylko dla `Failed` (263). Tu: przypadki `trx-error`, `trx-timeout`, `trx-aborted` (exit 0), `bad-trx` (drugi plik bez XML) i nazwa `Probe.Breaks` dla każdego wyniku spoza `Passed`, `NotExecuted`, `NotRunnable`. Gałąź `npm-test` (290-292): tu stub `step-timeout` (wnuk + PID + sen). Folder logów stuba: `Split-Path -Parent $TrxDir`.
  - `Get-GateSteps` (301-350): host 5.1 i pwsh szukany tylko bez `-StubCase` (325-332), `HostError` (343). Wydziel to do funkcji (np. `Get-PureCheckHosts`) i wołaj ją w obu trybach; w trybie stuba `FilePath` zostaje `Get-ShellPath`, ale pusty host daje ten sam `HostError`. To jest jedyna zmiana poza `Invoke-SelfTest` i stubami.
  - `Invoke-GateStep` (388-392): gałąź `HostError` (FAIL, `0.0 s`, bez logu) i (405): powód limitu czasu. Tylko do odczytu.
  - `Invoke-TimedChild` (154-178), `Stop-OwnTree` (134-152): limit i zabicie drzewa. Tylko do odczytu.
  - `Get-TrxCounts` (194-218): `default` liczy `Error`/`Timeout`/`Aborted` jako `failed`; `catch` daje `Parsed = $false`. Tylko do odczytu.
  - `Invoke-SelfTest` (478-556): tablica `$cases` (482-500), argumenty dziecka (520), bieg (523), asercje (529-538). Dopisz właściwości przypadku: `StepTimeoutMinutes` (dodaje `-StepTimeoutMinutes <x>` do argumentów), `HidePwsh` (zmiana `$env:PATH` wokół `Invoke-TimedChild`, przywrócenie w `finally`), `GoneFile` (sprawdzenie PID po biegu, sprzątanie wnuka). `MinSeconds` już jest.
- `tests/MediaStation.Core.Tests/CheckInventoryTests.cs:145-184` -- wzór startu `pwsh` (`ProcessStartInfo`, `ArgumentList`, `CreateNoWindow`, czytanie stdout/stderr asynchronicznie, `WaitForExit` z limitem, `Kill(entireProcessTree: true)`, `Win32Exception` → `XunitException`) i `FindRepoRoot` (186-197). Skopiuj wzór; nie edytuj tego pliku.
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs:5-9` -- `<summary>` mówi „a test cannot run it”; zmień to jedno zdanie, żeby mówiło, że `-SelfTest` uruchamia `RunGatesSelfTestTests`. Testy tej klasy czytają skrypt i muszą zostać zielone: `StepLines()` bierze linie z `Tool = '` i `Name = '` (nowe przypadki nie mają `Tool = '`), regex `check-[A-Za-z0-9-]+\.ps1` nie może trafić w nowy kod, `Invoke-SelfTest` nie może nazwać `run-all-check-selftests`.
- `tests/MediaStation.Core.Tests/DesktopTraitGuardTests.cs:20-31` -- lista API pulpitu (bez `Process.Start` innego niż `notepad`): nowa klasa jej nie trafia.
- `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj` -- xUnit v3 (`xunit.v3` 4.0.2), `net10.0`; klasy biegną równolegle, więc nowy test (ok. 2,5–3 min) biegnie obok innych w kroku `dotnet-test`.

Pomiary planowania (ALDER, baza `0268d49`):
- `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest`: exit 0, `SELFTEST PASS (17 cases)`, 113 s; log `%TEMP%\mediastation-briefs\2.14-plan-test-1.log`. Czerwonych przypadków: 0.
- Baza czasu kroku `dotnet-test` (DW-410): `PASS dotnet-test 95.6 s` w pełnej bramce 2.13 (`%TEMP%\mediastation-briefs\2.13-dev-gate-console.log`, ALDER); `git diff --quiet a5104476 0268d494 -- src tests tools web` = 0, więc ten sam kod co baza.
- Ostatni numer DW na `master` (`0268d49`): DW-420.

## Tasks & Acceptance

**Execution:**
- [ ] `tools/run-gates.ps1` -- wydziel wyszukiwanie hostów 5.1 i pwsh z `Get-GateSteps` do funkcji wołanej w obu trybach (stub i prawdziwy); w trybie stuba pusty host daje `HostError` jak w trybie prawdziwym. -- pozwala przypadkowi `no-host` sprawdzić prawdziwe wykrywanie, bez nowego parametru.
- [ ] `tools/run-gates.ps1` -- w `Get-StubScript`: przypadki `trx-error`, `trx-timeout`, `trx-aborted`, `bad-trx` (gałąź `dotnet-test`) i `step-timeout` (gałąź `npm-test`) wg matrycy; `Probe.Breaks` dla każdego wyniku spoza `Passed`/`NotExecuted`/`NotRunnable`. -- fixture'y nowych przypadków.
- [ ] `tools/run-gates.ps1` -- w `Invoke-SelfTest`: 6 nowych przypadków w `$cases` z `Has`/`Not` z matrycy i obsługa `StepTimeoutMinutes`, `HidePwsh`, `GoneFile`; potem `-SelfTest` w pwsh 7 i w 5.1 (komendy 1 i 2). -- retro D2.
- [ ] `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs` -- nowa klasa (bez cechy `Desktop`), jeden `[Fact]` (np. `The_self_test_of_the_gate_exits_0_and_prints_SELFTEST_PASS`): start `pwsh` wg wzoru `CheckInventoryTests`, argumenty `-NoProfile -NonInteractive -ExecutionPolicy Bypass -File <repo>\tools\run-gates.ps1 -SelfTest`, limit 15 min; asercja: exit 0 i linia `^SELFTEST PASS \((\d+) cases\)\r?$` z `n >= 23`. Komunikat porażki: kod wyjścia, wszystkie linie od `FAIL selftest` z wcięciami pod nimi i ostatnie 40 linii wyniku. `<summary>` mówi, dlaczego test jest tu (D1: CI biegnie tylko `-Ref ci`). -- retro D1.
- [ ] `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` -- tylko zdanie `<summary>` (linie 6-8). -- usuwa nieaktualne „a test cannot run it”.
- [ ] `tools/run-gates.ps1` (zmiana chwilowa, bez commitu) -- dowód czerwieni: po commicie zmian odwróć w `tools/run-gates.ps1` asercję przypadku `two-trx` (`Exit = 'zero'` → `'nonzero'`), uruchom komendę 3, zapisz nazwę testu i komunikat, potem `git checkout -- tools/run-gates.ps1` i `git status --porcelain` pusty. -- verify (2).
- [ ] `_bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/tickets/story-self-test-bramki-biegnie-w-ci-i-ma-brakujace-przypadki-plan.md` -- pełna bramka raz (komenda 4); zapisz czasy kroków, `duration` nowego testu z TRX i przyrost kroku `dotnet-test` wobec 95.6 s. -- verify (5), DW-410.

**Acceptance Criteria:**
- Given zmiany na gałęzi, when biegnie `dotnet test tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&FullyQualifiedName~MediaStation.Core.Tests.RunGatesSelfTestTests"`, then kod 0 i 1 test zielony; komenda 5 (klasa `RunGatesScriptTests`) też daje kod 0.
- Given skrypt z odwróconą asercją `two-trx`, when biegnie komenda 3, then kod ≠ 0, czerwony jest `MediaStation.Core.Tests.RunGatesSelfTestTests.<nazwa>`, a komunikat ma `FAIL selftest two-trx` i `expected an exit code other than 0`; nazwa i komunikat są w `## Implementation Notes`; po przywróceniu `git status --porcelain` jest pusty.
- Given nowy skrypt, when biegnie `-SelfTest` w pwsh 7 i w Windows PowerShell 5.1, then oba kończą się exit 0 i `SELFTEST PASS (23 cases)`, a każdy z 6 nowych przypadków ma linię `PASS selftest <case>: exit 1, GATE FAIL`.
- Given pełna bramka `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.14` (jeden bieg), when się kończy, then ostatnia linia to `GATE PASS`, `DOTNET ... failed=0 skipped=0`, a TRX `MediaStation.Core.Tests` w `%TEMP%\mediastation-briefs\2.14-gate\trx` ma `RunGatesSelfTestTests` z `outcome="Passed"`; plan ma czas `dotnet-test`, przyrost wobec 95.6 s i `duration` nowego testu. Przy czerwieni plan ma nazwę każdego czerwonego testu; czerwony flaky test spoza ticketu idzie pod `Open` handoffu z następnym wolnym numerem DW na `master` (sprawdzonym przed zapisem), bez drugiego biegu.
- Given gotowa zmiana, when biegnie `git diff --stat 0268d494a17798d3366493ba2077636cb5159003`, then widać tylko `tools/run-gates.ps1`, `RunGatesSelfTestTests.cs`, `RunGatesScriptTests.cs` i ten plan.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

Decyzje (2026-12-03 (auto), Plan 2.14):
1. **Miejsce testu: nowa klasa `RunGatesSelfTestTests`.** `RunGatesScriptTests` czyta skrypt i biegnie w milisekundach; nowy test uruchamia procesy przez ok. 3 min. Osobna klasa daje osobny filtr (dowód czerwieni, pomiar) i osobny wiersz w TRX z czasem. Test xUnit, nie osobny krok bramki: ticket każe test xUnit, a w kroku `dotnet-test` biegnie on równolegle z innymi klasami, więc przyrost czasu bramki jest mniejszy niż w osobnym kroku szeregowym.
2. **Tylko pwsh w teście.** Ticket każe `pwsh`; wzór `CheckInventoryTests` już wymaga pwsh na runnerze. Self-test w 5.1 sprawdza komenda 2 i wpis `merge_checks`.
3. **Brak hosta przez `PATH` dziecka, nie przez nowy parametr.** Wykrywanie hosta biegnie też w trybie stuba, a przypadek `no-host` usuwa z `PATH` dziecka katalogi z `pwsh.exe`. Tak test sprawdza prawdziwe wykrywanie pwsh (gałąź `Get-Command`). Skutek: self-test wymaga pwsh w `PATH` (runner `windows-latest` i ALDER go mają; bez pwsh prawdziwa bramka i tak daje `FAIL` dla 7 kroków `[7]`). Gałąź 5.1 (`$env:SystemRoot`) zostaje bez przypadku.
4. **Dowód czerwieni w drzewie roboczym, nie w kopii poza repo.** Skrypt liczy root repo z `$PSScriptRoot`, a test bierze skrypt z rootu repo; kopia poza repo nie jest tym, co biegnie test, a zmienna środowiskowa tylko dla dowodu byłaby nowym szwem. Odwrócenie jednej asercji w drzewie roboczym po commicie i przywrócenie z gita to najmniejszy dowód. Wybrany przypadek `two-trx`: krótki, bez mutexu.
5. **Czerwony flaky test w pełnej bramce:** brief i ticket zabraniają edycji `deferred-work.md`, więc wpis DW pisze sesja wyżej; plan i handoff podają nazwę testu, komunikat i następny wolny numer.
6. Limity w `step-timeout`: 0.25 min (15 s) dla każdego kroku dziecka, bo start stuba pod obciążeniem `dotnet test` w CI może trwać kilka sekund; 15 s ma zapas, a przypadek trwa ok. 30 s.

Szkic stuba `step-timeout` (gałąź `npm-test`; `$pidPath` = `Join-Path (Split-Path -Parent $TrxDir) 'stub-grandchild.pid'`, cytowanie jak w innych stubach):

```powershell
$text += "; `$g = Start-Process -FilePath (Get-Process -Id `$PID).Path -ArgumentList '-NoProfile -NonInteractive -Command Start-Sleep -Seconds 120' -NoNewWindow -PassThru"
$text += "; Set-Content -LiteralPath '" + $pidPath.Replace("'", "''") + "' -Value `$g.Id; Start-Sleep -Seconds 120"
```

Sprawdzenie `GoneFile` w rodzicu: `Get-Process -Id <pid>` zwraca proces z `StartTime` ≤ `LastWriteTime` pliku PID → problem `the grandchild <pid> is still running`; potem `Stop-Process -Force` w każdym przypadku.

Przyrost czasu (oczekiwany, do sprawdzenia w komendzie 4): self-test z 23 przypadkami to ok. 113 × 23/17 + 15 ≈ 170 s sam, a pod obciążeniem kroku `dotnet-test` dłużej; krok `dotnet-test` (95.6 s) rośnie do co najmniej czasu tego testu.

## Verification

**Commands:**
1. `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` -- expected: exit 0, `SELFTEST PASS (23 cases)`; 6 nowych przypadków `PASS selftest <case>: exit 1, GATE FAIL`.
2. `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` -- expected: to samo w Windows PowerShell 5.1.
3. `dotnet test tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&FullyQualifiedName~MediaStation.Core.Tests.RunGatesSelfTestTests"` -- expected: kod 0, 1 test zielony; z odwróconą asercją `two-trx`: kod ≠ 0, komunikat z `FAIL selftest two-trx`.
4. `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.14` -- expected: `GATE PASS`, `DOTNET ... failed=0 skipped=0`; jeden bieg, cała konsola do pliku logu; czasy kroków i `duration` testu z TRX do planu.
5. `dotnet test tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&FullyQualifiedName~MediaStation.Core.Tests.RunGatesScriptTests"` -- expected: kod 0, wszystkie testy klasy zielone.
6. `git diff --stat 0268d494a17798d3366493ba2077636cb5159003` -- expected: tylko 4 pliki z kryterium 5.

Każda komenda w `## Implementation Notes`: komenda, kod wyjścia, commit, ścieżka logu.

**Live (not-applicable: live checks off):**
- Bieg `ci.yml` na GitHubie z nowym testem w kroku `dotnet-test` i czas kroku na runnerze (`windows-latest`): `not-applicable`, powód `live checks off`; sprawdza go odbiór U1 epiki.

## Auto Run Result

Status: ready-for-dev. Plan 2.14, 2026-12-03 (auto), ran on ALDER (COMPUTERNAME ALDER, board B760 Pro RS/D4). Baza `0268d494a17798d3366493ba2077636cb5159003` (`git merge-base --is-ancestor` = 0). Render skilla: `render_skill.py` dał `[WinError 5]`, `tools/render-skill-retry.py` przeszedł. Jedyny bieg testów planowania: `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` na `0268d49`, exit 0, `SELFTEST PASS (17 cases)`, 113 s, log `%TEMP%\mediastation-briefs\2.14-plan-test-1.log`, czerwonych: 0. Halt po planowaniu (brief).
