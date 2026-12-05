---
title: 'Raport bramki: wersja dotnet'
type: feature
ticket: 28
created: '2026-12-05'
status: built
baseline_revision: '5a5e63a854be7143681d4b08b5f09f9498d38f1c'
route: full
route_source: pinned
risk: low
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

**Problem:** Raport `tools/run-gates.ps1` nie mówi, na którym SDK .NET biegła bramka. Zielona bramka na innym SDK (np. inny `latestFeature` z `global.json`) jest dziś nie do odróżnienia od zielonej bramki na SDK z `global.json`.

**Approach:** Skrypt woła `dotnet --version` raz, w katalogu repo, po krokach, i wypisuje jedną linię `DOTNET-SDK version=<x>` tuż przed linią `GATE PASS|FAIL` (wzór: linia `EDGE version=` w AD-20, „Raport bramki”). Błąd odczytu daje `n/a`. Linia nie zmienia werdyktu ani kodu wyjścia. Testy tekstu bramki i `-SelfTest` dostają przypadki.

## Boundaries & Constraints

**Always:**
- Jedno wywołanie `dotnet --version` na bieg bramki, tylko w gałęzi, w której kroki biegły (pod mutexem, po `Initialize-GateLogDir` bez problemu). Katalog roboczy: `$repoRoot` (tam leży `global.json`). Limit czasu wywołania: 1 min (`Invoke-TimedChild -LimitMinutes 1`); całe wyjście do `<LogDir>\dotnet-version.log` (`Merge-StepLog`).
- Wartość `<x>` = jedyna niepusta linia stdout (po `Trim()`), gdy proces wystartował, nie przekroczył limitu, wyszedł z kodem 0, stdout ma dokładnie jedną niepustą linię i pasuje ona do `^\d+\.\d+\.\d+(?:[-+][0-9A-Za-z.+-]+)?$`. Każdy inny wynik to `n/a`. Wyjątek z wywołania nie przerywa bramki (też `n/a`).
- Linia `DOTNET-SDK version=<x>` po linii `MAP covered=...` i przed `GATE PASS|FAIL`, także przy `GATE FAIL` po krokach. Zmienna z wersją nie wchodzi do warunku `GATE PASS` ani do `$gateExit`.
- Ścieżki `FAIL gate-mutex` i `FAIL gate-logdir` (could-not-run) nie wołają `dotnet` i nie mają tej linii.
- W `-SelfTest` (`$StubCase` niepusty) wywołanie idzie do zaślepki, nie do prawdziwego `dotnet`: zaślepka domyślna wypisuje `10.0.999-stub`; przypadki z I/O Matrix niżej dają błąd odczytu.
- `tools/run-gates.ps1` zostaje ASCII, CRLF, bez BOM. Kod i komentarze po angielsku, ASD-STE100. Nagłówek `.DESCRIPTION` (akapit „Report:”) opisuje nową linię.

**Never:**
- Bez nowego kroku bramki i bez wiersza w `$stepTable` (brief). Bez zmiany innych linii raportu, werdyktu i kodu wyjścia.
- Bez zmian w architekturze (AD-20), ADR, `AGENTS.md`, `_bmad/custom/` (`merge_checks`), `.github/` i `deferred-work.md`. Bez naprawy DW-429..DW-433.
- Bez pól `tracker_id`/`remote`, bez narzędzi trackera; opis ticketu bez zmian; `hitl = false`.
- Bez żywego checku, aplikacji, Edge z oknem i konta Netflix; testy .NET tylko z `--filter "Category!=Desktop"`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| wersja odczytana | prawdziwa bramka, `dotnet --version` daje `10.0.402` (ALDER, `global.json` 10.0.402, `latestFeature`) | `DOTNET-SDK version=10.0.402` przed `GATE PASS`; kod 0 jak bez linii | — |
| zaślepka (`all-pass`) | `-StubCase all-pass` | `DOTNET-SDK version=10.0.999-stub` po `MAP covered=` i przed `GATE PASS`; plik `dotnet-version.log` jest; kod 0 | — |
| błąd wywołania (`dotnet-version-error`) | zaślepka pisze na stderr `stub: the SDK of global.json is not installed` i kończy się kodem 1; reszta kroków jak `all-pass` | `DOTNET-SDK version=n/a`, `GATE PASS`, kod 0, brak `FAIL `; tekst błędu w `dotnet-version.log` | błąd tylko w logu, bez wpływu na werdykt |
| brak programu (`dotnet-version-missing`) | ścieżka programu nie istnieje, proces nie startuje | `DOTNET-SDK version=n/a`, `GATE PASS`, kod 0, brak `FAIL ` | wyjątek startu łapie `Invoke-TimedChild` |
| zły tekst (`dotnet-version-garbage`) | zaślepka kończy się kodem 0 i pisze dwie linie: `stub` i `not a version` | `DOTNET-SDK version=n/a`, `GATE PASS`, kod 0, brak `FAIL ` | — |
| bramka czerwona (`step-fail`) | krok `npm-test` FAIL | `DOTNET-SDK version=10.0.999-stub` i `GATE FAIL`; kod różny od 0 jak dziś | — |
| could-not-run (`mutex-timeout`, `logdir-foreign`) | mutex zajęty / obcy folder | brak linii `DOTNET-SDK version=` | — |

</intent-contract>

## Code Map

Numery linii na `5a5e63a854be7143681d4b08b5f09f9498d38f1c`. Maszyna planu: ALDER (`ALDER`, płyta B760 Pro RS/D4, model B760 Pro RS/D4, Windows 11 Home).

- `tools/run-gates.ps1` (1349 linii, ASCII, CRLF, bez BOM):
  - blok pomocy: akapit „Report:” 92–100 (dopisać linię między `MAP` a `GATE`), akapit `-SelfTest` 106–107 (bez zmian albo pół zdania o zaślepce wersji).
  - `Get-ShellPath` 205, `Invoke-TimedChild` 230 (zwraca `Started`, `Ok`, `Code`, `TimedOut`, `StartError`; łapie wyjątek startu), `Read-LogText` 256, `Merge-StepLog` 262 (łączy `.out`/`.err` w log i usuwa pliki tymczasowe: odczytać stdout przed scaleniem), `ConvertTo-StubArguments` 533 (zaślepka jako `-EncodedCommand`): użyć ponownie.
  - `Get-StubScript` 555: każda zaślepka kroku zaczyna się linią `stub <step> (<case>)`, więc NIE nadaje się na zaślepkę wersji (dwie linie = `n/a`). Zaślepka wersji to osobny tekst skryptu.
  - `Get-GateSteps` 713: wzór wyboru programu (`Get-Command dotnet.exe -CommandType Application`, przy braku nazwa `dotnet`; w trybie zaślepki `Get-ShellPath` + `ConvertTo-StubArguments`).
  - `Invoke-SelfTest` 1082, tablica `$cases` 1083–1154 (dziś 45 przypadków): `all-pass` 1087 (`Has`, `Order`, `Present`), `step-fail` 1090, `mutex-timeout` 1110, `logdir-foreign` 1145. Nieznana nazwa przypadku w zaślepkach kroków działa jak `default` (ścieżka `all-pass`), więc nowe przypadki `dotnet-version-*` nie zmieniają kroków.
  - Ciało główne 1275–1349: raport 1317–1338 (`DOTNET`, `RUNNER`, `CHECKS`, `MAP`), werdykt 1339–1341. Nowa linia między 1338 a 1339.
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` (355 linii, ASCII, CRLF): wzór testów kolejności literałów (`The_coverage_map_step_..._MAP_line_is_reported_after_CHECKS_and_before_GATE` 57–76, `IndexOf` literału formatu, a nie oczekiwanych linii `-SelfTest`), `The_self_test_has_the_cases_of_the_log_folder` 311–320 (wzór `Assert.Single` na `Name = '<case>'`), `FunctionBody` 323.
- `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs`: `MinimumCases = 45` (linia 15) i komentarz nad nią z historią liczby przypadków.
- Konsumenci raportu (tylko czytani, bez zmian): `_bmad/custom/fp-lead-core.toml` `merge_checks` (patrzy na ostatnią linię `GATE PASS` i kod 0: nowa linia stoi przed nią, więc bez wpływu), `tools/test-coverage-map.ps1`, `CoverageMapTestScriptTests.cs` (linia `MAP`).
- `global.json`: SDK `10.0.402`, `rollForward: latestFeature` — powód ticketu (SDK może się różnić między maszynami).

## Tasks & Acceptance

**Execution:**
- [x] `tools/run-gates.ps1` -- dodać funkcję `Get-DotnetSdkVersion` (parametr: folder logów; wybór programu jak w `Get-GateSteps`, w trybie zaślepki tekst wg Design Notes; `Invoke-TimedChild -LimitMinutes 1` w `$repoRoot`; odczyt stdout, potem `Merge-StepLog` do `dotnet-version.log`; reguła wartości z Boundaries; całość w `try/catch` → `n/a`) i jedno wywołanie w ciele głównym po linii `MAP` z `Write-Host ('DOTNET-SDK version={0}' -f ...)` przed werdyktem; dopisać linię w akapicie „Report:” nagłówka -- verify (1), (2).
- [x] `tools/run-gates.ps1` (`Invoke-SelfTest`) -- `all-pass`: do `Has` `DOTNET-SDK version=10.0.999-stub`, do `Order` `'MAP covered=', 'DOTNET-SDK version=', 'GATE PASS'` (zastąpić końcówkę `'MAP covered=', 'GATE PASS'`), do `Present` `dotnet-version.log`; `step-fail`: do `Has` `DOTNET-SDK version=10.0.999-stub`; `mutex-timeout` i `logdir-foreign`: do `Not` `DOTNET-SDK version=`; trzy nowe przypadki `dotnet-version-error`, `dotnet-version-missing`, `dotnet-version-garbage` wg I/O Matrix (`Exit = 'zero'`, `Has` `DOTNET-SDK version=n/a` i `GATE PASS`, `Not` `FAIL ` i `DOTNET-SDK version=10.0.999-stub`; dla `-error` `LogFile = 'dotnet-version.log'`, `LogHas` tekst błędu) -- verify (1).
- [x] `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` -- nowy test: literał `'DOTNET-SDK version={0}'` jest raz; leży po literale `'MAP covered={0} live-only={1} gap={2}'` i przed `Write-Host 'GATE PASS'`; literał `'--version'` jest w skrypcie dokładnie raz; wywołanie `Get-DotnetSdkVersion ` w ciele głównym (po `if ($SelfTest) { exit (Invoke-SelfTest) }`) jest dokładnie raz; zmienna z wersją nie występuje w linii z `Write-Host 'GATE PASS'` ani w przypisaniu `$gateExit`; przypadki `dotnet-version-error`, `dotnet-version-missing`, `dotnet-version-garbage` są w skrypcie (wzór 311–320) -- verify (1), „bez wpływu na kod wyjścia”.
- [x] `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs` -- `MinimumCases = 48`, komentarz: „ticket 3.28: three new cases (dotnet-version-error, -missing, -garbage)” -- dolna granica liczby przypadków.
- [x] Ten plan -- zapis poleceń, kodów wyjścia, commitów, liczby testów i ścieżek logów w `## Verification` -- verify (2), (3).

**Acceptance Criteria:**
- Given gałąź z tą zmianą, when biegnie `tools/run-gates.ps1 -SelfTest` w Windows PowerShell 5.1 i w `pwsh` 7, then każdy bieg kończy się kodem 0 i linią `SELFTEST PASS (48 cases)`, z liniami `PASS selftest all-pass`, `PASS selftest dotnet-version-error`, `PASS selftest dotnet-version-missing`, `PASS selftest dotnet-version-garbage`.
- Given ta sama gałąź, when biegnie `dotnet test --project tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&(FullyQualifiedName~RunGatesScriptTests|FullyQualifiedName~RunGatesSelfTestTests)"`, then kod 0, 0 czerwonych, a nowy test z `RunGatesScriptTests` jest wśród wykonanych (nazwa w planie).
- Given ta sama gałąź na ostatnim commicie, when bramka biegnie raz ze świeżym `-Ref`, then przedostatnia linia wyjścia to `DOTNET-SDK version=<x>`, ostatnia to `GATE PASS`, kod 0, a `<x>` równa się wynikowi `dotnet --version` w katalogu repo.
- Given ta sama gałąź, when biegnie `dotnet test --filter "Category!=Desktop"` (cała solucja, raz), then kod 0, 0 czerwonych, 0 pominiętych.
- Given ta sama gałąź, when sprawdzić bajty i diff, then `tools/run-gates.ps1` i oba pliki testów tylko ASCII, bez BOM, CRLF; parser PowerShell bez błędów; `git diff 5a5e63a854be7143681d4b08b5f09f9498d38f1c --stat` pokazuje tylko `tools/run-gates.ps1`, dwa pliki testów i ten plan.

## Implementation Notes

Dev 3.28, ALDER (płyta B760 Pro RS/D4), 2026-12-05. Commit kodu: `3320834208b2d2fbe74d72dfcdebdc46436851c7`.

- `tools/run-gates.ps1`: nowa funkcja `Get-DotnetSdkVersion -Folder` (po `Get-GateSteps`). Wywołuje `Invoke-TimedChild` z limitem 1 min w `$repoRoot`, czyta stdout przed `Merge-StepLog`, zapisuje `dotnet-version.log`. Wartość tylko wtedy, gdy proces wystartował, wyszedł z kodem 0 w limicie, a stdout ma jedną niepustą linię zgodną z `^\d+\.\d+\.\d+(?:[-+][0-9A-Za-z.+-]+)?$`; inaczej `n/a`. `try/catch` zwraca `n/a`. Gdy proces nie wystartował, błąd startu idzie do `dotnet-version.log` (`Merge-StepLog` sam by go nie zapisał).
- Ciało główne: `$sdkVersion = Get-DotnetSdkVersion -Folder $LogDir` i `Write-Host ('DOTNET-SDK version={0}' -f $sdkVersion)` zaraz po linii `MAP`, przed werdyktem. Zmienna nie wchodzi do `GATE PASS` ani do `$gateExit`. Gałęzie `gate-mutex` i `gate-logdir` nie wołają funkcji.
- Zaślepka wersji (`$StubCase -ne ''`): trzy teksty wg Design Notes; `dotnet-version-missing` używa nieistniejącego `no-such-dotnet.exe`. Zaślepki kroków nie zmieniły się: nieznana nazwa przypadku działa jak `default`.
- Nagłówek `.DESCRIPTION`, akapit „Report:”: opis nowej linii.
- `Invoke-SelfTest`: `all-pass` (Has, Order, Present), `step-fail` (Has), `mutex-timeout` i `logdir-foreign` (Not), trzy nowe przypadki na końcu tablicy. 48 przypadków.
- `RunGatesScriptTests.cs`: dwa nowe testy: `The_DOTNET_SDK_line_is_reported_once_after_MAP_and_before_GATE_and_cannot_change_the_verdict_or_the_exit_code` i `The_self_test_has_the_cases_of_the_DOTNET_SDK_line`. `RunGatesSelfTestTests.cs`: `MinimumCases = 48` i komentarz.
- Zaskoczenie: skrypt łatający testy wstawił prawdziwy znak nowej linii do dwóch literałów C# (`'
'`); kompilacja padła (CS1010), poprawiłem przed pierwszym czerwonym/zielonym biegiem. Pierwszy log `3.28-dev-test-1.log` to ten błąd kompilacji, nie bieg testów.
- Bez zmian: architektura (AD-20), ADR, `AGENTS.md`, `_bmad/custom/`, `.github/`, `deferred-work.md`, opis ticketu.

## Plan Change Log

## Review Triage Log

### 2026-12-05 — Review pass
- verdicts: 20 findings — high 0, medium 0, low 18, false 1, maybe-false 1
- findings:
  - `[false]` `[reject]` BH1: wynik `Merge-StepLog` zanieczyści zwrot funkcji — `Merge-StepLog` ma w ciele tylko przypisanie, `WriteAllText` (void) i `Remove-Item`; nic nie trafia do strumienia wyjścia. Bieg bramki dał `DOTNET-SDK version=10.0.402`, jedną wartość.
  - `[low]` `[reject]` BH2: brak przypadku `timeout` i `empty` — I/O Matrix planu ustala trzy przypadki; limit 1 min nie jest parametrem, więc test czasu trwałby minutę. Poprawka dodaje przypadki i zmienia liczbę 48 z AC; to więcej niż bezpośrednia poprawka, a błąd na tej ścieżce daje tylko `n/a`.
  - `[low]` `[reject]` BH3: prawdziwa gałąź `dotnet --version` nigdy nie biegnie w `-SelfTest` — z założenia (Boundaries: w `-SelfTest` wywołanie idzie do zaślepki). Prawdziwą gałąź dowodzi AC 3: bieg `-Ref 3.28-dev-1` dał `10.0.402`, równe `dotnet --version`. Poprawka wymaga nowego parametru nadpisującego program.
  - `[low]` `[reject]` BH4: nierówne asercje logu i plików tymczasowych — `Merge-StepLog` usuwa `.out`/`.err` (kod `Merge-StepLog`); asercja tekstu logu w `-missing` i `-garbage` to tylko diagnostyka, bez wpływu na wynik.
  - `[low]` `[reject]` BH5: kruchy test tekstu (`Assert.Equal(2, ...)`, `Assert.Contains` powtarza `Assert.Single`) — kształt testu wynika z planu (zmienna nie wchodzi do werdyktu); zmiana nazwy zmiennej wymusi zmianę testu i to jest zamierzone.
  - `[low]` `[patch]` BH6: nagłówek mówi „prints anything but one version line”, a kod daje `n/a` też dla jednej linii, która nie jest wersją — poprawiony tekst nagłówka na „does not print exactly one line that is a version”. Druga część (świeże wywołanie po krokach, zmienne środowiska) to decyzja ticketu („po krokach”), bez zmiany.
  - `[low]` `[reject]` BH7: `n/a` ukrywa przyczynę na konsoli — intent: „Błąd odczytu daje `n/a`”, przyczyna w `dotnet-version.log`; sufiks zmieniłby format linii z AD-20.
  - `[low]` `[patch]` BH8: `step-fail` nie sprawdza kolejności przed `GATE FAIL` — dodano `Order = @('MAP covered=', 'DOTNET-SDK version=10.0.999-stub', 'GATE FAIL')`. Część o jednokrotności linii odrzucona: linię pisze jedno `Write-Host`, a test tekstu liczy literał.
  - `[low]` `[reject]` ECH1: brak przypadku `timeout` — jak BH2.
  - `[maybe-false]` `[reject]` ECH2: po limicie wnuk może trzymać `.out.tmp`, odczyt rzuca i wynik to `n/a`, a log nie powstaje — `dotnet --version` nie startuje wnuków, a `Invoke-TimedChild` zatrzymuje drzewo. Gdyby tak było, wynik `n/a` jest właściwy; strata to tylko log (low).
  - `[low]` `[reject]` ECH3: brak przypadku z pustym stdout lub jedną linią tekstu — jak BH2.
  - `[low]` `[reject]` ECH4: nieznana nazwa przypadku daje po cichu `10.0.999-stub` — to zapisana decyzja planu (Design Notes, zaślepka wersji: `default`), tak jak w zaślepkach kroków.
  - `[low]` `[reject]` ECH5: test tekstu zależy od nazwy `$sdkVersion` — jak BH5.
  - `[low]` `[reject]` VG1: prawdziwa gałąź nie jest uruchamiana przez żaden test — jak BH3.
  - `[low]` `[reject]` VG2: `dotnet-version-garbage` (dwie linie) nie sprawdza wyrażenia regularnego — wiersz „zły tekst” I/O Matrix ustala dwie linie; przypadek z jedną linią to nowy przypadek (jak BH2).
  - `[low]` `[reject]` VG-other1: `dotnet-version-missing` nie sprawdza linii `could not start` w logu — diagnostyka; wynik `n/a` i `GATE PASS` są sprawdzone.
  - `[low]` `[patch]` VG-other2: tylko `mutex-timeout` i `logdir-foreign` mają `Not = 'DOTNET-SDK version='` — dodano ten tekst do `Not` w `logdir-locked`, `logdir-unreadable`, `logdir-file` i `logdir-mutex` (ta sama gałąź could-not-run).
  - `[low]` `[reject]` IA1: oczekiwanie żyje w biegu prawdziwej bramki, a testy ćwiczą zaślepkę — jak BH3; dowód prawdziwej gałęzi to AC 3.
  - `[low]` `[reject]` IA2: kolejność w tekście skryptu, nie w raporcie — kolejność w raporcie sprawdzają `Order` w `all-pass`, `dotnet-version-error` i (po poprawce) `step-fail`; test tekstu jest dodatkową siatką, jak w teście `MAP`.
  - `[low]` `[reject]` IA3: limit 1 min i błąd `Merge-StepLog` bez przypadku; `logdir-mutex` bez `Not` — limit i `Merge-StepLog` jak BH2 i ECH2; `logdir-mutex` poprawione w VG-other2.

## Design Notes

- **Decyzja (2026-12-05 (auto), Plan 3.28): linia tuż przed `GATE`, po `MAP`.** Ticket mówi „przed `GATE`”, AD-20 stawia `MAP` „przed werdyktem”; obie reguły trzymają się, gdy linia SDK stoi między nimi. Inne linie raportu bez zmian, więc ich testy kolejności zostają zielone.
- **Decyzja (2026-12-05 (auto)): wywołanie po krokach, tylko gdy kroki biegły.** Could-not-run (`gate-mutex`, `gate-logdir`) nie ma raportu kroków, więc nie ma też linii SDK i nie traci czasu na `dotnet`.
- **Decyzja (2026-12-05 (auto)): ścisła reguła wartości.** `dotnet --version` daje jedną linię wersji. Każdy inny wynik (kod różny od 0, np. brak SDK z `global.json`; kilka linii; tekst bez wersji) to `n/a`, a nie surowy tekst w raporcie. Log `dotnet-version.log` trzyma pełne wyjście do diagnozy.
- **Zaślepka wersji** (w `Get-DotnetSdkVersion`, gdy `$StubCase -ne ''`; program `Get-ShellPath`, argumenty `ConvertTo-StubArguments`):

  ```powershell
  switch ($StubCase) {
      'dotnet-version-error'   { "[Console]::Error.WriteLine('stub: the SDK of global.json is not installed'); exit 1" }
      'dotnet-version-garbage' { "Write-Output 'stub'; Write-Output 'not a version'" }
      default                  { "Write-Output '10.0.999-stub'" }
  }
  # dotnet-version-missing: FilePath = Join-Path $Folder 'no-such-dotnet.exe' (the process does not start).
  ```

- **Czas:** prawdziwa bramka +1 proces `dotnet --version` (rząd 0,1–0,3 s; zatwierdzone w briefie). `-SelfTest` +1 krótki proces na każdy z 48 przypadków i 3 nowe przypadki (szacunek: kilka–kilkanaście sekund na edycję); plan zapisuje czas obu edycji przed i po zmianie, gdy go zna.

## Verification

**Commands:**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` i `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` -- expected: kod 0, `SELFTEST PASS (48 cases)` w każdej edycji; zapisać czas biegu.
- `dotnet test --project tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&(FullyQualifiedName~RunGatesScriptTests|FullyQualifiedName~RunGatesSelfTestTests)"` (całe wyjście do `%TEMP%\mediastation-briefs\3.28-dev-test-<k>.log`) -- expected: kod 0, 0 czerwonych; zapisać liczbę testów.
- `dotnet test --filter "Category!=Desktop"` (cała solucja, raz; całe wyjście do `%TEMP%\mediastation-briefs\3.28-dev-test-<k>.log`) -- expected: kod 0, 0 czerwonych, 0 pominiętych; zapisać liczby i nazwy czerwonych, gdy są.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.28-dev-<k>` raz, na ostatnim commicie, gdy brief etapu na to pozwala (inaczej zostaje dla Epic Leada); całe wyjście do `%TEMP%\mediastation-briefs\3.28-dev-gate-<k>.log`; świeży `-Ref` przy każdym biegu (DW-421); `FAIL gate-mutex` = could-not-run, nowy `-Ref` -- expected: przedostatnia linia `DOTNET-SDK version=<x>`, ostatnia `GATE PASS`, kod 0; `<x>` = wynik `dotnet --version` w katalogu repo (na ALDER przy planie: `10.0.402`).
- `pwsh -NoProfile -Command '$e=$null; [void][System.Management.Automation.Language.Parser]::ParseFile((Resolve-Path tools/run-gates.ps1), [ref]$null, [ref]$e); $e.Count'` -- expected: `0`.
- Bajty: trzy zmienione pliki kodu bez bajtu > 0x7F, bez BOM, każde `\n` po `\r`; `git diff 5a5e63a854be7143681d4b08b5f09f9498d38f1c --stat` -- expected: tylko `tools/run-gates.ps1`, `RunGatesScriptTests.cs`, `RunGatesSelfTestTests.cs` i ten plan.

**Zapis biegu (Dev 3.28, ALDER, 2026-12-05; kod na commicie `3320834208b2d2fbe74d72dfcdebdc46436851c7`):**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` -- kod 0, `SELFTEST PASS (48 cases)`, 282 s; `PASS selftest all-pass`, `dotnet-version-error`, `dotnet-version-missing`, `dotnet-version-garbage`. Log: `%TEMP%\mediastation-briefs\3.28-dev-selftest-51-1.log`. Czas przed zmianą (45 przypadków) nie zmierzony.
- `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` -- kod 0, `SELFTEST PASS (48 cases)`, 298 s; te same cztery linie `PASS`. Log: `%TEMP%\mediastation-briefs\3.28-dev-selftest-7-1.log`.
- `dotnet test --project tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&(FullyQualifiedName~RunGatesScriptTests|FullyQualifiedName~RunGatesSelfTestTests)"` -- kod 0, 27 testów, 0 czerwonych, 0 pominiętych, 4 min 59 s. Log: `%TEMP%\mediastation-briefs\3.28-dev-test-2.log` (bieg 1 = błąd kompilacji, patrz Implementation Notes). Nowe testy: dwa z `RunGatesScriptTests` (nazwy w Implementation Notes).
- `dotnet test --filter "Category!=Desktop"` (cała solucja, raz) -- kod 0, 6278 testów, 0 czerwonych, 0 pominiętych, 5 min 10 s. Log: `%TEMP%\mediastation-briefs\3.28-dev-test-3.log`.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.28-dev-1` (jeden bieg) -- kod 0, przedostatnia linia `DOTNET-SDK version=10.0.402`, ostatnia `GATE PASS`; `dotnet --version` w katalogu repo = `10.0.402`. `DOTNET passed=6278 failed=0 skipped=0`, `MAP covered=2 live-only=252 gap=31`. Bez `FAIL gate-mutex`. Log: `%TEMP%\mediastation-briefs\3.28-dev-gate-1.log` (kopia pliku z briefu `%TEMP%\mediastation-briefs.28-dev-gate-1.log`; ostatnia linia pliku `gate-exit=0` pochodzi od polecenia, nie od skryptu).
- Parser PowerShell na `tools/run-gates.ps1` -- `0` błędów.
- Bajty: trzy pliki kodu: 0 bajtów > 0x7F, bez BOM, 0 gołych LF, 0 gołych CR. `git diff 5a5e63a854be7143681d4b08b5f09f9498d38f1c --stat`: `tools/run-gates.ps1`, `RunGatesScriptTests.cs`, `RunGatesSelfTestTests.cs` i ten plan.

**Po poprawkach przeglądu (commit `104945db75a29809dd81451c7ef8c2d7cacdc9ed`; zmiana: tekst nagłówka, `Order` w `step-fail`, `Not` w czterech przypadkach could-not-run):**
- Parser: `0` błędów. Bajty: bez zmian (ASCII, bez BOM, CRLF).
- `-SelfTest` w Windows PowerShell 5.1 i w `pwsh` 7: kod 0, `SELFTEST PASS (48 cases)`. Logi: `%TEMP%\mediastation-briefs\3.28-dev-selftest-51-2.log`, `%TEMP%\mediastation-briefs\3.28-dev-selftest-7-2.log`.
- Testy celowane (te same filtry): kod 0, 27 testów, 0 czerwonych, 0 pominiętych. Log: `%TEMP%\mediastation-briefs\3.28-dev-test-4.log`.
- Pełna solucja i bramka nie biegły drugi raz: brief dopuszcza jeden bieg bramki, a poprawki zmieniły tylko komentarz nagłówka i asercje przypadków `-SelfTest` (żaden kod ścieżki biegu bramki); wynik pierwszego biegu (commit `3320834208b2d2fbe74d72dfcdebdc46436851c7`) zostaje dowodem AC 3 i AC 4.

**Live (not-applicable: live checks off):**
- Brak pozycji: ticket nie ma kryterium, które wymaga aplikacji, okna, zrzutu ekranu, logu działającej aplikacji ani żywego checku `tools/check-*.ps1`.

## Auto Run Result

**Build 3.28 (Dev 3.28, 2026-12-05, ALDER), status `built`.**

- Zmiana: `tools/run-gates.ps1` wypisuje jedną linię `DOTNET-SDK version=<x>` po `MAP` i przed `GATE PASS|FAIL`; wartość z jednego `dotnet --version` w katalogu repo (`n/a` przy każdym błędzie, bez wpływu na werdykt i kod wyjścia); log `dotnet-version.log`. Prawdziwa bramka (`-Ref 3.28-dev-1`): `DOTNET-SDK version=10.0.402`, `GATE PASS`, kod 0.
- Pliki: `tools/run-gates.ps1` (funkcja `Get-DotnetSdkVersion`, wywołanie, nagłówek, 3 nowe przypadki `-SelfTest` i asercje w 5 istniejących); `RunGatesScriptTests.cs` (2 nowe testy); `RunGatesSelfTestTests.cs` (`MinimumCases = 48`); ten plan.
- Przegląd (4 soczewki: blind-hunter, edge-case-hunter, verification-gap, intent-alignment; diff kodu, plan jako claims_file): 20 wierszy — high 0, medium 0, low 18, false 1, maybe-false 1. Poprawki (patch): 3 (tekst nagłówka, `Order` w `step-fail`, `Not` w czterech przypadkach could-not-run). Odroczone: 0. Odrzucone: 17, każde z powodem w `## Review Triage Log` (głównie: przypadki timeout/empty/jedna linia tekstu i prawdziwa gałąź poza zaślepką to decyzje planu, a prawdziwą gałąź dowodzi bieg bramki).
- `followup_review_recommended: false` (0 poprawek `high`, 0 `medium`).
- Weryfikacja: patrz `## Verification` (zapis biegu i zapis po poprawkach): self-test 5.1 i 7, testy celowane, pełna solucja 6278/0/0, jeden bieg bramki GATE PASS; wszystkie pozycje live `not-applicable` (`live checks off`).
- Ryzyka resztkowe: brak testu limitu 1 min i jednej linii niebędącej wersją (decyzja planu, ścieżka daje tylko `n/a`); czas `-SelfTest` 282 s (5.1) i 298 s (7), czas przed zmianą nie zmierzony.
- Otwarte dla góry: AD-20 „Raport bramki” nie wymienia linii `DOTNET-SDK version=`; zmiana architektury idzie do Initiative Leada (Winston), ten ticket jej nie robi. Propozycja wpisu długu `DW-NEW-3.28-1` (nie zapisana w `deferred-work.md`): testy limitu 1 min i jednej linii niebędącej wersją oraz test prawdziwej gałęzi z podstawionym programem (low).

(zapis planowania poniżej)

**Plan 3.28 (2026-12-05, ALDER), status `ready-for-dev`** (halt po planowaniu, zgodnie z wywołaniem `3.28 full. Halt after planning.`).

- Trasa `full` (pinned), ryzyko `low` (jak w tickecie; zmiana tylko w raporcie, bez wpływu na werdykt).
- Decyzje `(auto)` w Design Notes: linia `DOTNET-SDK version=<x>` między `MAP` a `GATE`; wywołanie tylko, gdy kroki biegły; ścisła reguła wartości (`n/a` przy każdym innym wyniku).
- Testy: w etapie planu nie biegły (brak zmiany kodu). Baza `5a5e63a854be7143681d4b08b5f09f9498d38f1c`, drzewo czyste.
- Otwarte: AD-20 „Raport bramki” nie wymienia linii `DOTNET-SDK version=`; zmiana architektury idzie w górę (Epic Lead → Initiative Lead, Winston), ten ticket jej nie robi.
