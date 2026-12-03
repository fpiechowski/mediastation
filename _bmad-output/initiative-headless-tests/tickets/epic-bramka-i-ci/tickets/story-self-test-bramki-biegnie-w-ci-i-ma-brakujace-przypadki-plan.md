---
title: 'Self-test bramki biegnie w CI i ma brakujące przypadki'
type: feature
ticket: '14'
created: '2026-12-03'
status: built
baseline_revision: '0268d494a17798d3366493ba2077636cb5159003'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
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

Dev 2.14, 2026-12-03 (auto), ALDER (COMPUTERNAME ALDER, board B760 Pro RS/D4). Baza `0268d494a17798d3366493ba2077636cb5159003` (`git merge-base --is-ancestor` = 0). Commit kodu: `1c51aedc2457f32f1bafcf2cbecf4952aab9afbe`.

Zmiany:
- `tools/run-gates.ps1`: nowa funkcja `Get-PureCheckHosts` (wyszukiwanie hosta 5.1 i pwsh wydzielone z `Get-GateSteps`; wołana w obu trybach; w trybie stuba pusty host daje ten sam `HostError`, a `FilePath` zostaje `Get-ShellPath`). Stuby: `trx-error`, `trx-timeout`, `trx-aborted`, `bad-trx` (`dotnet-test`; `Probe.Breaks` dla każdego wyniku spoza `Passed`/`NotExecuted`/`NotRunnable`) i `step-timeout` (`npm-test`: wnuk, plik PID, sen 120 s). `Invoke-SelfTest`: 6 nowych przypadków (17 -> 23), właściwości `StepTimeoutMinutes`, `HidePwsh`, `GoneFile`; funkcje `Remove-PureCheckHostFromPath` i `Stop-LeftoverGrandchild`. Bez nowych parametrów skryptu; tryb bez `-SelfTest` bez zmian.
- `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs` (nowy, bez cechy `Desktop`): jeden `[Fact]` `The_self_test_of_the_gate_exits_0_and_prints_SELFTEST_PASS`.
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs`: tylko zdanie `<summary>`.

Decyzje i odchylenia od planu (2026-12-03 (auto), Dev 2.14):
1. Przypadek `no-host`: dziecko pwsh 7 z MSIX (Microsoft Store, ALDER) samo dopisuje swoje foldery z `pwsh.exe` do `PATH` przy starcie, więc ukrycie `pwsh.exe` w `PATH` rodzica nie działało (pierwszy bieg: `FAIL selftest no-host`, `GATE PASS`). Dziecko tego przypadku jest więc Windows PowerShell 5.1 (`(Get-PureCheckHosts).WindowsPowerShell`), który `PATH` nie zmienia. To zmienia decyzję 3 planu tylko w tym: host dziecka 5.1 zamiast hosta rodzica; wykrywanie pwsh (`Get-Command`) zostaje prawdziwe.
2. Test czeka na koniec procesu drugim `WaitForExit()` po limicie, żeby strumienie były pełne; limit 15 min i `Kill(entireProcessTree: true)` jak w planie. Analizatory xUnit dają ostrzeżenia xUnit1031 i xUnit1051 (jak inne testy tego typu), bez błędów.

Dowód czerwieni (komenda 3 z odwróconą asercją `two-trx`, log `%TEMP%\mediastation-briefs\2.14-dev-test-5.log`, kod 2): czerwony `MediaStation.Core.Tests.RunGatesSelfTestTests.The_self_test_of_the_gate_exits_0_and_prints_SELFTEST_PASS`; komunikat: `tools/run-gates.ps1 -SelfTest exited with 1 and printed no line SELFTEST PASS (<n> cases).`, `FAIL selftest two-trx: exit 0, GATE PASS`, `expected an exit code other than 0`, potem ostatnie 40 linii. Po `git checkout -- tools/run-gates.ps1` skrypt czysty (`git status --porcelain` pokazuje tylko ten plan).

Pomiar DW-410 (pełna bramka, ALDER, commit `1c51aed`): `dotnet-test` 158.9 s wobec bazy 95.6 s (2.13) = przyrost +63.3 s. `duration` nowego testu z TRX: 00:02:32.84 (152.8 s). Uwaga: konsola biegu zaczyna się od `waiting for Local\MediaStation.Gate: another gate run holds it` (inna sesja trzymała mutex), a w trakcie biegu mogły pracować inne sesje, więc czasy kroków są górną oceną; krok `dotnet-test` rośnie do czasu tego testu (test biegnie równolegle z innymi klasami). Pozostałe czasy kroków: dotnet-list-desktop 1.6 s, npm-ci 2.7 s, npm-contracts 3.8 s, npm-typecheck 2.3 s, npm-test 18.2 s, selftests 430.6 s, check-watch-keys-prompt 114.7 s [5.1] i 110.7 s [7], check-checks-module 38.6 s i 35.7 s, reszta pure checks < 16 s.

Czerwonych testów: 0 (żaden flaky, żaden wpis DW). Numeru DW nie użyto (ostatni na `master` według planu: DW-420).

Komendy (komenda, kod wyjścia, commit, log):
1. `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest`: pierwszy bieg exit 1 (`no-host` czerwony, skutek decyzji 1; log `%TEMP%\mediastation-briefs\2.14-dev-test-1.log`, kod roboczy sprzed `1c51aed`); po poprawce exit 0, `SELFTEST PASS (23 cases)`, 2 m 37 s, log `2.14-dev-test-2.log`; każdy z 6 nowych przypadków `PASS selftest <case>: exit 1, GATE FAIL`. Kod = `1c51aed`.
2. `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest`: exit 0, `SELFTEST PASS (23 cases)`, 2 m 23 s, log `2.14-dev-test-3.log`; to samo 6 przypadków `PASS`. Kod = `1c51aed`.
3. `dotnet test tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&FullyQualifiedName~MediaStation.Core.Tests.RunGatesSelfTestTests"`: exit 0, 1 test zielony (2 m 43 s), log `2.14-dev-test-4.log`, commit `1c51aed`. Z odwróconą asercją `two-trx`: exit 2, test czerwony (wyżej), log `2.14-dev-test-5.log`.
4. `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.14`: exit 0, ostatnia linia `GATE PASS`, `DOTNET passed=5887 failed=0 skipped=0 desktopExcluded=110`, `CHECKS runs=14 failed=0 desktopExcluded=30`; konsola `%TEMP%\mediastation-briefs\2.14-dev-gate-console.log`, TRX `%TEMP%\mediastation-briefs\2.14-gate\trx` (`RunGatesSelfTestTests` `outcome="Passed"`), commit `1c51aed`.
5. `dotnet test ... --filter "Category!=Desktop&FullyQualifiedName~MediaStation.Core.Tests.RunGatesScriptTests"`: exit 0, 10 testów zielonych, log `2.14-dev-test-6.log`, commit `1c51aed`.
6. `git diff --stat 0268d494a17798d3366493ba2077636cb5159003`: `tools/run-gates.ps1`, `RunGatesSelfTestTests.cs`, `RunGatesScriptTests.cs` i ten plan (4 pliki).

Matrix Test Audit: wiersze matrycy (6 nowych przypadków i 2 wiersze testu xUnit) mają test, który biegł i dał wynik zgodny z oczekiwaniem (przypadki: komendy 1, 2, 4; test xUnit: komenda 3 zielona i dowód czerwieni); żaden nie jest pominięty ani odfiltrowany.

Live (not-applicable: live checks off): bieg `ci.yml` na GitHubie z nowym testem i czas kroku na runnerze `windows-latest`: `not-applicable`, powód `live checks off`; sprawdza go odbiór U1 epiki.

## Plan Change Log

## Review Triage Log

### 2026-12-03 — Review pass
- verdicts: 19 findings (Verification Gap lens: none) — high 0, medium 0, low 12, false 7, maybe-false 0; routes: patch 1, reject 18
- findings:
  - `[low]` `[patch]` (Blind 1, Edge 1) Komunikat porażki `Describe` mówi "fewer than 23 cases" także przy kodzie wyjścia ≠ 0 i liczbie ≥ 23 — prawdziwe (`RunGatesSelfTestTests.cs`, `Describe`); poprawione w `ae63ba2`: trzy osobne powody (brak linii, za mało przypadków, kod ≠ 0 przy poprawnej liczbie).
  - `[low]` `[reject]` (Blind 2) Brak częściowego wyniku przy limicie 15 min — prawdziwe, ale limit 15 min nie jest osiągalny w zwykłym biegu (test trwa 2,5 min), a poprawka dodaje gałęzie; odrzucone jako niska waga.
  - `[false]` `[reject]` (Blind 3) Twarda liczba 23 — plan i matryca każą `n >= 23`; zmiana liczby przypadków wymaga zmiany w dwóch plikach z woli intencji.
  - `[false]` `[reject]` (Blind 4) Brak cechy/guardu platformy — intencja każe test bez cechy `Desktop`, w filtrze `Category!=Desktop`; repo jest tylko Windows, a brak `pwsh` daje jasny `XunitException` (jak `CheckInventoryTests`).
  - `[low]` `[reject]` (Blind 5, Edge 6) Wyszukiwanie hosta w trybie stuba: self-test na maszynie bez `pwsh` w `PATH` daje `FAIL` — prawdziwe, ale to decyzja 3 planu (zapisana, z powodem; runner i ALDER mają pwsh, a sam test xUnit wymaga pwsh); poprawka (host zastępczy w stubie) dodałaby nowy szew.
  - `[low]` `[reject]` (Blind 6, Edge 5) `Stop-LeftoverGrandchild`: asynchroniczne zakończenie procesu i `StartTime` = `$null` — prawdopodobieństwo małe: trzy biegi (pwsh 7 ×2, 5.1 ×1) i pełna bramka pod obciążeniem bez fałszywej porażki; `StartTime` czytalny dla procesów tego użytkownika; poprawka (pętla, dodatkowe gałęzie) niewarta.
  - `[false]` `[reject]` (Blind 6, część) Niejawne `Split-Path -Parent $TrxDir` — przypadek `step-timeout` bez pliku PID daje problem przypadku, więc rozjazd byłby widoczny; opisane w stubie komentarzem.
  - `[false]` `[reject]` (Blind 7) Słabe asercje `bad-trx`, brak `Inconclusive` itd., brak `NotExecuted` w nowych przypadkach — matryca planu (intencja) wymienia dokładnie te asercje i wyniki `Error`/`Timeout`/`Aborted`; `skipped` ma przypadki istniejące (`skipped`, `not-runnable`).
  - `[low]` `[reject]` (Blind 8) Sprzężenie reguły `Probe.Breaks` i znacznik `bad-xml` — kosmetyka stuba; poprawka zmienia strukturę stuba bez korzyści dla użytkownika.
  - `[low]` `[reject]` (Edge 2) Nieograniczone `WaitForExit()` po limicie — dzieci self-testu piszą do plików, nie do rury, więc potomek nie trzyma rury; nieosiągalne w tym teście.
  - `[low]` `[reject]` (Edge 3) `Kill` może rzucić, gdy proces skończył się między `WaitForExit` a `Kill` — okno ułamka ms po limicie 15 min; poprawka dodaje `catch`.
  - `[low]` `[reject]` (Edge 4) Limit 15 s wszystkich kroków przypadku `step-timeout` może dać `no pid file` pod obciążeniem — zgodne z matrycą (brak pliku PID = problem przypadku); pełna bramka pod obciążeniem (inna sesja trzymała mutex) i 5887 testów równolegle: przypadek zielony; zapas 15 s opisany w decyzji 6 planu.
  - `[low]` `[reject]` (Edge 7) Brak przypadków `Inconclusive`, `Disconnected`, `Pending`, `Warning` — intencja wymienia `Error`, `Timeout`, `Aborted`; reszta poza zakresem.
  - `[low]` `[reject]` (Edge 8) Limit 15 s dla każdego kroku — patrz Edge 4.
  - `[low]` `[reject]` (Edge 9) Wpis `PATH` w cudzysłowie lub ze spacją przy `Remove-PureCheckHostFromPath` — na ALDER i na runnerze takich wpisów z `pwsh.exe` nie ma; poprawka dodaje normalizację.
  - `[low]` `[reject]` (Edge 10, claim) Wnuk bez pliku PID żyje po przypadku — stub zapisuje plik zaraz po starcie wnuka; okno kilku ms; brak pliku jest zgłaszany jako problem.
  - `[false]` `[reject]` (Intent) Opis: `no-host` biegnie w dziecku 5.1, nie w literze matrycy "PATH bez pwsh" dla dziecka pwsh — odstępstwo zapisane w `## Implementation Notes` (decyzja 1); pwsh 7 z MSIX sam dopisuje swoje foldery do `PATH`, więc dziecko pwsh nie dawało brakującego hosta; oczekiwane linie matrycy są sprawdzane bez zmian.
  - `[false]` `[reject]` (Intent) Podłoga `n >= 23` nie wykrywa osłabionego `Has`/`Not` przy liczbie ≥ 23 — to zakres intencji (D1): test xUnit ma wymagać wyjścia 0 i `SELFTEST PASS`; asercje przypadków zostają w skrypcie.
  - `[false]` `[reject]` (Intent) Zmiana kodu `Get-GateSteps` poza `-SelfTest` — linie raportu, kody wyjścia i komunikaty bez zmian (pełna bramka `GATE PASS`, ten sam `HostError`); intencja dopuszcza wydzielenie funkcji.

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

Status: built. Dev 2.14, 2026-12-03 (auto), ALDER.

Zmiana: self-test bramki ma 23 przypadki (6 nowych: `step-timeout`, `no-host`, `bad-trx`, `trx-error`, `trx-timeout`, `trx-aborted`) i biegnie w teście xUnit `RunGatesSelfTestTests` (krok `dotnet-test` bramki, więc `ci.yml`). Szczegóły, decyzje i odchylenie (`no-host` w dziecku 5.1) w `## Implementation Notes`.

Pliki: `tools/run-gates.ps1` (`Get-PureCheckHosts`, stuby, 6 przypadków, funkcje pomocnicze self-testu), `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs` (nowy), `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` (jedno zdanie `<summary>`), ten plan. Commity: `1c51aed` (kod), `ae63ba2` (łata przeglądu), potem commit planu.

Przegląd (thorough, 4 soczewki): 19 ustaleń; 1 łata (komunikat porażki testu, `low`, `ae63ba2`), 0 odroczonych, 18 odrzuconych z powodem w `## Review Triage Log`. `followup_review_recommended: false` (łata `low`, 0 `high`, 0 `medium`).

Weryfikacja (ALDER; szczegóły komend w `## Implementation Notes`): `-SelfTest` w pwsh 7 i w 5.1 exit 0, `SELFTEST PASS (23 cases)`; komenda 3 zielona (1 test), z odwróconą asercją `two-trx` czerwona z `FAIL selftest two-trx`; pełna bramka (jeden bieg, `1c51aed`): `GATE PASS`, `DOTNET passed=5887 failed=0 skipped=0`; po łacie komendy 3 i 5 powtórzone na `ae63ba2` (logi `2.14-dev-test-7.log`, `2.14-dev-test-8.log`, exit 0); pełnej bramki po łacie nie powtórzono (zmiana tylko tekstu komunikatu w teście). Pomiar DW-410: `dotnet-test` 158.9 s wobec 95.6 s = +63.3 s; nowy test 152.8 s. Żywe punkty: `not-applicable`, `live checks off`.

Ryzyka resztkowe: (1) czasy bramki zmierzone pod obciążeniem (inna sesja trzymała mutex) — górna ocena; (2) self-test wymaga `pwsh` w `PATH` (decyzja 3 planu); (3) limit 15 s kroków przypadku `step-timeout` zostawia mały zapas pod mocnym obciążeniem runnera — sprawdza go odbiór U1 epiki (bieg `ci.yml`); (4) brak biegu na `windows-latest`.
