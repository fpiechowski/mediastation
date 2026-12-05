---
title: 'Krok npm-build-shell w bramce (bundle shella)'
type: feature
ticket: 23
created: '2026-12-05'
status: ready-for-dev
baseline_revision: '0dc5700ac7059082d1fa0c258d86a91695e4eecb'
route: full
route_source: pinned
risk: low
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

**Problem:** Build Debug (`BuildWeb`) robi tylko `npm run typecheck`, a `vite build shell` (`npm run build:shell`) biegnie dziś tylko poza Debug, czyli przy wydaniu (`tools/package.ps1`). Błąd bundla shella (np. import, którego Vite nie rozwiązuje, a `tsc` przepuszcza) wychodzi więc dopiero w kroku Package po tagu (AD-20, „Bundle shella w bramce”).

**Approach:** Tabela kroków `$stepTable` w `tools/run-gates.ps1` dostaje wiersz `npm-build-shell` (`npm run build:shell` w `web/`) zaraz po `npm-contracts`. Krok ma ten sam limit, log, linię `PASS|FAIL`, udział w `GATE` i zaślepkę self-testu co inne kroki. Self-test bramki dostaje przypadek FAIL zaślepki, a przypadek `all-pass` sprawdza PASS i miejsce kroku. `RunGatesScriptTests`, `RunGatesSelfTestTests` i opis skryptu są dopasowane.

## Boundaries & Constraints

**Always:**
- **Wiersz tabeli:** `[pscustomobject]@{ Name = 'npm-build-shell'; Tool = 'npm'; Dir = 'web'; Args = 'run build:shell' }`, w `$stepTable` zaraz po wierszu `npm-contracts`, przed `npm-typecheck`. Kolejność kroków: `dotnet-test`, `dotnet-list-desktop`, `npm-ci`, `npm-contracts`, `npm-build-shell`, `npm-typecheck`, `npm-test`, `selftests`, (14 kroków czystych checków), `coverage-map`. Decyzja (2026-12-05 (auto), Plan 3.23): „po `npm-contracts`” czytam jako następny wiersz, bo krok potrzebuje typów z `web/contracts/generated` i nie potrzebuje niczego innego; AD-20 dopuszcza każdą kolejność w granicach zależności danych.
- Krok nie dostaje własnej gałęzi w `Invoke-GateStep`: wynik to kod wyjścia procesu, limit `-StepTimeoutMinutes`, log `<LogDir>\npm-build-shell.log`; przy FAIL `Write-StepVerdict` drukuje powód i 20 ostatnich linii logu (jak `npm-typecheck`).
- **Zaślepka** (`Get-StubScript`): nowa gałąź `elseif ($Step -eq 'npm-build-shell')`. W przypadku `build-shell-fail` zaślepka wypisuje linię błędu na wzór Vite (np. `stub vite error: Could not resolve "./does-not-exist.css" from "shell/src/main.tsx"`) i kończy się kodem 1. W każdym innym przypadku zostaje domyślna linia `stub npm-build-shell (<case>)` i kod 0.
- **Self-test bramki** (`Invoke-SelfTest`): przypadek `all-pass` dostaje w `Has` tekst `'PASS npm-build-shell '`, a w `Order` na początku `'PASS npm-contracts '`, `'PASS npm-build-shell '`, `'PASS npm-typecheck '` (przed dzisiejszym `'PASS check-log-append [7] '`). Nowy przypadek `build-shell-fail` stoi zaraz po `step-fail`, z komentarzem `# Ticket 3.23 (AD-20, "Bundle shella w bramce"): ...`. Liczba przypadków: 44 → 45.
- **Opis skryptu** (`.DESCRIPTION`): lista kroków ma nowy krok 5 `npm-build-shell` (`npm run build:shell, in web/ (ticket 3.23, AD-20): npm run typecheck and vite build shell into web/shell/dist (git-ignored), the bundle that a release publishes; Debug builds only run the typecheck`). Numery dalszych kroków rosną o 1 (`npm-typecheck` 6, `npm-test` 7, `selftests` 8, czyste checki 9, `coverage-map` 10). Każde odwołanie do numeru w tekście opisu zmienia się razem z nim („Step 7” → „Step 8”, „Step 8” → „Step 9”, „Step 9” → „Step 10”, zdanie „step 7 runs only ... step 8 runs only ...”). Numer „step 2” (`dotnet-list-desktop`) i „before step 1” zostają. Nagłówek `.SYNOPSIS` („levels L0-L2”) zostaje: zmienia go ticket 3.27.
- **`tests/MediaStation.Core.Tests/RunGatesScriptTests.cs`:** `ExpectedSteps` z `"npm-build-shell"` po `"npm-contracts"`; test kolejności zmienia nazwę na `The_steps_are_the_nine_of_the_gate_in_their_order_and_coverage_map_is_the_last`. Nowy `[Fact]` (np. `The_shell_bundle_step_runs_npm_run_build_shell_in_web_after_npm_contracts_and_has_a_self_test_case`): wiersz `npm-build-shell` jest jeden, ma `Tool = 'npm'`, `Dir = 'web'`, `Args = 'run build:shell'`; jego indeks w `StepLines()` to indeks `npm-contracts` plus 1; skrypt ma dokładnie jedno `Name = 'build-shell-fail'`.
- **`tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs`:** `MinimumCases` 44 → 45; komentarz zaczyna się od „ticket 3.23: one new case (build-shell-fail)”.
- `.ps1` i `.cs`: tylko ASCII, bez BOM, CRLF (jak dziś). Kod, komentarze i wyjście po angielsku, ASD-STE100. Skrypt działa w Windows PowerShell 5.1 i w pwsh 7.
- Negatywny przypadek (verify 3) biegnie tylko w kopii w folderze tymczasowym; repo zostaje bez zmian.

**Never:**
- Bez zmiany `web/` (także `web/package.json` i skryptu `build:shell`), `src/`, `tools/package.ps1`, `.github/`, `_bmad/custom/fp-lead-core.toml`, `AGENTS.md`, architektury i `docs/`.
- Bez zmiany innych wierszy tabeli, `$pureCheckTable`, raportu (`DOTNET`, `RUNNER`, `CHECKS`, `MAP`, `GATE`) i innych przypadków self-testu niż `all-pass`.
- Bez budżetu bramki (`-GateBudgetMinutes`, DW-410, ticket 3.25), bez zmiany „levels L0-L2” (3.27) i bez `dotnet --version` (3.28).
- Bez naprawy DW-429, DW-430, DW-431, DW-432, DW-433; bez edycji wpisów DW wcześniejszych ticketów; bez pól `tracker_id`/`remote` i narzędzi trackera.
- Bez żywego checku, aplikacji, Edge z oknem, konta Netflix i testów `Desktop` (tylko `--filter "Category!=Desktop"` albo bramka): live checks off.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| self-test `all-pass` | `run-gates.ps1 -SelfTest`, zaślepki z kodem 0 | `PASS selftest all-pass`; w wyjściu dziecka `PASS npm-build-shell <s> s` po `PASS npm-contracts ` i przed `PASS npm-typecheck `; `GATE PASS` | brak tekstu lub zła kolejność: `FAIL selftest all-pass` |
| self-test `build-shell-fail` | zaślepka `npm-build-shell` z kodem 1 i linią błędu Vite | exit różny od 0; `FAIL npm-build-shell `, `exit code 1`, linia błędu zaślepki (z 20 ostatnich linii logu), `GATE FAIL`; brak `FAIL dotnet-test`, `FAIL npm-typecheck`, `FAIL npm-test`, `FAIL coverage-map`, `GATE PASS`; `Order`: `PASS npm-contracts ` < `FAIL npm-build-shell ` < `PASS npm-typecheck ` | inaczej: `FAIL selftest build-shell-fail` |
| prawdziwa bramka, dobry shell | `run-gates.ps1 -Ref <świeży>` na gałęzi | `PASS npm-build-shell <s> s`, `GATE PASS`; `web/shell/dist` zbudowany (git-ignored) | `FAIL gate-mutex`: could-not-run, nowy `-Ref` |
| zepsuty import w kopii shella | kopia `tools/run-gates.ps1` i `web/` (bez `node_modules`) w folderze tymczasowym; `shell/src/main.tsx` kopii z `import './does-not-exist.css';` | `FAIL npm-build-shell <s> s`, `exit code 1`, w 20 liniach logu błąd z nazwą `does-not-exist.css`; `GATE FAIL` | inne kroki kopii też są FAIL (brak rozwiązania, testów, checków): to oczekiwane i nie liczy się |

</intent-contract>

## Code Map

Numery linii na `0dc5700ac7059082d1fa0c258d86a91695e4eecb`. Maszyna planu: ALDER (`ALDER`, płyta B760 Pro RS/D4, Windows 11 Home).

- `tools/run-gates.ps1` (1333 linie, ASCII, CRLF):
  - `.DESCRIPTION` 6–99: lista kroków 11–28; „Step 7” 43; „Step 8” 49; „Step 9 (ticket 3.3)” 54; „step 7 runs only ... step 8 runs only” 94.
  - `$stepTable` 155–164 (wiersz `npm-contracts` 159, `npm-typecheck` 160); komentarz 152–154.
  - `Get-StubScript` 546–662: domyślny tekst 550 (`stub <step> (<case>)`), gałąź `coverage-map` 618–622 (wzór nowej gałęzi), `npm-test` 623–637; `exit $code` 661.
  - `Get-GateSteps` 700–728: wiersze `npm` dostają `npm.cmd` z `Get-Command` i folder `web` (bez zmiany).
  - `Invoke-GateStep` 760–911: krok bez własnej gałęzi kończy w `Write-StepVerdict` 906 (bez zmiany).
  - `Invoke-SelfTest` 1069–1257: `all-pass` 1074 (`Has`, `Order`), `step-fail` 1077 (wzór nowego przypadku), asercje `Has`/`Not`/`Order` 1193–1203, linia `SELFTEST ... (<n> cases)` 1255.
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` (338 linii, ASCII, CRLF): `ExpectedSteps` 12; test kolejności 28–36; `StepLines()` 314–315 (linie z `Tool = '` i `Name = '`); wzór testu na nazwy przypadków 294–303.
- `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs` (111 linii): komentarz 14–15, `MinimumCases = 44` 16, limit 15 min 18 (bez zmiany).
- `web/package.json` 16: `"build:shell": "npm run typecheck && vite build shell"`; `web/shell/vite.config.ts`: `outDir: 'dist'`, `emptyOutDir: true`; `.gitignore` 4 `dist/`, 6 `web/contracts/generated/`. Tylko czytane.
- `src/MediaStation.App/MediaStation.App.csproj` 98–100: `BuildWeb` woła `typecheck` w Debug, `build:shell` poza Debug. Tylko czytany (dowód problemu).
- `web/shell/src/main.tsx` 3–7: importy CSS (`./tokens.css`); `tsconfig.json` (`noEmit`, `types: ["vite/client"]`, bez `noUncheckedSideEffectImports`), więc `tsc` nie rozwiązuje importu bez nazw (`import './x.css'`), a Vite go rozwiązuje i pada. Na tym stoi negatywny przypadek.
- Plan 3.22 (`story-straznik-l0-kazdy-zywy-check-ma-steps-mapa-ma-wszystkie-pozy-plan.md`): ostatnia bramka epiki: `DOTNET passed=6168 failed=0 skipped=0 desktopExcluded=110`, `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=14`, `MAP covered=2 live-only=252 gap=31`; bramki 3.17–3.21 trwały 17–19 min. Tylko do porównania.

## Tasks & Acceptance

**Execution:**
- [ ] `tools/run-gates.ps1` -- wiersz `npm-build-shell` w `$stepTable` po `npm-contracts`; gałąź zaślepki z przypadkiem `build-shell-fail`; `all-pass` (`Has`, `Order`) i nowy przypadek `build-shell-fail` w `Invoke-SelfTest`; `.DESCRIPTION` z krokiem 5 i nowymi numerami -- AD-20 „Bundle shella w bramce”, verify (1)–(3).
- [ ] `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` -- `ExpectedSteps`, nazwa testu kolejności, nowy `[Fact]` wiersza i przypadku -- verify (1): test tekstu pilnuje kolejności.
- [ ] `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs` -- `MinimumCases` 45 i komentarz -- nikt nie usunie przypadku bez czerwieni.
- [ ] Ten plan -- zapis poleceń (polecenie, kod wyjścia, commit, ścieżka logu), czas kroku `npm-build-shell` z bramki na ALDER, wynik negatywnego przypadku -- dowód i decyzja Epic Leada o czasie bramki.

**Acceptance Criteria:**
- Given gałąź z tą zmianą, when `tools/run-gates.ps1 -SelfTest` biegnie w Windows PowerShell 5.1 i w pwsh 7, then oba dają exit 0 i `SELFTEST PASS (45 cases)`, w tym `PASS selftest all-pass` i `PASS selftest build-shell-fail`.
- Given ta sama gałąź po ostatnim commicie kodu, when bramka biegnie raz ze świeżym `-Ref` (`pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.23-dev-<k>`), then raport ma `PASS npm-build-shell <s> s` po `PASS npm-contracts` i przed `PASS npm-typecheck`, `GATE PASS`, `DOTNET ... failed=0 skipped=0 desktopExcluded=110`, a `RunGatesScriptTests` (z nowym testem) i `RunGatesSelfTestTests` są `PASS` w `<LogDir>\inventory\dotnet.jsonl`; plan zapisuje czas kroku i czas całej bramki oraz różnicę liczb `DOTNET`/`RUNNER` względem 3.22 z powodem.
- Given kopia `tools/run-gates.ps1` i `web/` (bez `node_modules`; z `web/contracts/generated` po bramce) w nowym folderze w `%TEMP%`, a w kopii `shell/src/main.tsx` z `import './does-not-exist.css';`, when `pwsh -NoProfile -File <kopia>\tools\run-gates.ps1 -Ref 3.23-negative -LogDir <kopia>\gate -MutexName Local\MediaStation.Gate.3.23-negative -StepTimeoutMinutes 10` biegnie, then raport ma `FAIL npm-build-shell <s> s` z powodem `exit code 1` i 20 liniami logu, wśród nich błąd z nazwą `does-not-exist.css` (oczekiwany z Vite; gdy `tsc` danej wersji sprawdza importy bez nazw, błąd z `tsc` też spełnia kryterium, a plan zapisuje, który), a ostatnia linia to `GATE FAIL`; potem folder kopii jest usunięty, a `git status --short` w worktree jest pusty.
- Given ta sama gałąź, when sprawdzić bajty i diff, then zmienione `.ps1` i `.cs` są tylko ASCII, bez BOM, z CRLF, a `git diff 0dc5700ac7059082d1fa0c258d86a91695e4eecb --stat` pokazuje tylko pliki z Tasks.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

- **Dlaczego `npm run build:shell`, a nie samo `vite build shell`:** wpis i AD-20 nazywają to polecenie, i tak samo buduje wydanie (`BuildWeb` poza Debug). Skrypt powtarza `tsc`, które biegnie też w kroku `npm-typecheck`; to kilka sekund i Epic Lead przyjął czas kroku (Notes 2026-12-03: „jeden bundle, rząd dziesiątek sekund”).
- **Dlaczego bez własnej gałęzi w `Invoke-GateStep`:** krok nie ma raportu ani liczb; kod wyjścia Vite i `tsc` wystarcza. Linie FAIL i 20 linii logu daje wspólny `Write-StepVerdict`.
- **Negatywny przypadek w kopii:** kopia skryptu bramki ma `$repoRoot` = folder kopii, więc biegnie tylko na kopii `web/`. `npm-ci` kopii instaluje pakiety do kopii (nie łączyć `node_modules` przez junction: `npm ci` usuwa `node_modules`). `npm-contracts` kopii pada na `contracts:export` (brak `tests/`), więc skopiowane `web/contracts/generated` zostaje i `tsc` w `build:shell` przechodzi; pada dopiero Vite na imporcie CSS. Własna nazwa mutexu: kopia nie dzieli plików z inną bramką, a nie czeka na bramkę innej sesji. Przykład:

  ```powershell
  $tmp = Join-Path $env:TEMP ('ms-3.23-negative-' + [guid]::NewGuid().ToString('N'))
  New-Item -ItemType Directory -Path "$tmp\tools" | Out-Null
  Copy-Item tools\run-gates.ps1 "$tmp\tools\"
  robocopy web "$tmp\web" /E /XD node_modules dist | Out-Null
  Add-Content "$tmp\web\shell\src\main.tsx" "import './does-not-exist.css';"
  pwsh -NoProfile -File "$tmp\tools\run-gates.ps1" -Ref 3.23-negative -LogDir "$tmp\gate" -MutexName 'Local\MediaStation.Gate.3.23-negative' -StepTimeoutMinutes 10
  ```

## Verification

**Commands:**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` (wyjście do `%TEMP%\mediastation-briefs\3.23-dev-selftest-51.log`) -- expected: exit 0, `SELFTEST PASS (45 cases)`, `PASS selftest all-pass`, `PASS selftest build-shell-fail`.
- `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` (wyjście do `%TEMP%\mediastation-briefs\3.23-dev-selftest-7.log`) -- expected: jw.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.23-dev-<k>` raz, na ostatnim commicie kodu (wyjście do `%TEMP%\mediastation-briefs\3.23-dev-test-<k>.log`; świeży `-Ref` przy każdym biegu, DW-421; `FAIL gate-mutex` = could-not-run, nowy `-Ref`) -- expected: `GATE PASS`, `PASS npm-build-shell <s> s` we właściwym miejscu, `RunGatesScriptTests` i `RunGatesSelfTestTests` zielone w `dotnet.jsonl`. Krok `dotnet-test` tej bramki to `dotnet test --filter "Category!=Desktop"` z verify (4); osobnego biegu `dotnet test` nie ma.
- Negatywny przypadek z Design Notes (wyjście do `%TEMP%\mediastation-briefs\3.23-dev-negative.log`), po bramce -- expected: `FAIL npm-build-shell` z błędem Vite o `does-not-exist.css` w 20 liniach logu, `GATE FAIL`; folder kopii usunięty.
- Bajty: dla każdego zmienionego `.ps1` i `.cs` brak bajtu > 0x7F, brak BOM `EF BB BF`, każde `\n` po `\r`; `git diff 0dc5700ac7059082d1fa0c258d86a91695e4eecb --stat` -- expected: tylko pliki z Tasks i ten plan.

**Live (not-applicable: live checks off):**
- Brak pozycji: ticket nie ma kryterium, które wymaga aplikacji, okna, zrzutu ekranu, logu działającej aplikacji ani żywego checku `tools/check-*.ps1`.

## Auto Run Result

Plan 3.23, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), 2026-12-05, baza `0dc5700ac7059082d1fa0c258d86a91695e4eecb`. Status: `ready-for-dev` (zatrzymanie po planie, zgodnie z poleceniem). Etap planu nie uruchamiał testów ani bramki. Decyzja `(auto)`: wiersz `npm-build-shell` stoi zaraz po `npm-contracts` (Boundaries, „Wiersz tabeli”).
