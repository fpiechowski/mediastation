---
title: 'Żywy check i sonda Node odmawiają bez skryptu biegu: could-not-run not-under-runner (AD-21)'
type: feature
ticket: '13'
created: '2026-12-13'
status: built
baseline_revision: 'af49da52edc5daaf5c59111fce06b0a3f0ace774'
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
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: []
deferred:
  - summary: >-
      DW-NEW-6.13-1: sonda spike tools/osk-overlay-probe/run.mjs kopiuje profil Netflix i otwiera konto, ale nie odmawia bez skryptu biegu (AD-21).
    evidence: |-
      Scenariusz Netflix sondy (bez --skip-netflix) kopiuje profiles\netflix, uruchamia Edge z CDP i otwiera /search?q=a. Sonda nie importuje netflix-probe-common.mjs, więc runnerRefusal jej nie obejmuje. Plan zostawił ją bez zmiany (spike 8.1, własna kopia lockHolder, ta sama decyzja co 6.12). Jej własny refuse drukuje { refused, notApplicable }, nie { refused, reason }, więc objęcie jej to decyzja o kształcie odmowy i o tym, czy spike ma jeszcze żyć.
    location: >-
      tools/osk-overlay-probe/run.mjs:656
    severity: medium
---

<intent-contract>

## Intent

**Problem:** Dziś każdy żywy check (28 plików `tools/check-*.ps1` z literałem `$Steps`) i każda sonda Node na koncie biegnie także poza skryptem biegu `tools/live-run.ps1`. AD-21 („Tylko przez skrypt”) każe takiemu biegowi skończyć się `could-not-run` z powodem `not-under-runner`, z jawnym wyjątkiem `-Manual` dla człowieka.

**Approach:** Jedna funkcja modułu `Test-UnderRunner` decyduje (zmienna `MS_FOREGROUND_LOCK_OWNER`, `-SelfTest`, `-Manual`) i przy odmowie drukuje linię `STEP <id> COULD-NOT-RUN not-under-runner` dla każdego kroku. Każdy z 28 checków woła ją jako pierwszą instrukcję po `$Steps` i dostaje przełącznik `-Manual`. Node dostaje odpowiednik `runnerRefusal` w `tools/netflix-probe-common.mjs`, wołany na początku `refuseOnBlocks`. Jedna tabela przypadków biegnie w PowerShellu (5.1 i 7) i w Node. Reguła AST w `check-checks-module.ps1` pilnuje wywołania w każdym żywym checku.

## Boundaries & Constraints

**Always:**
- Powód to dokładnie `not-under-runner`, wynik `COULD-NOT-RUN`. Nowy element `$script:StepReasons` (nie w `$script:NotApplicableReasons`). Tryb ścisły powodów (6.22, 6.23) zostaje włączony. Listę i wynik powodu czytaj z modułu; lista w AD-22 nie ma tego powodu (sprawdzone na `af49da52`), więc zmiana listy to zmiana AD-22: `Open` w handoffie dla Winstona (przez Initiative Leada), bez edycji architektury.
- „Jest zmienna” znaczy: `Get-ForegroundLockEnvOwner` daje liczbę większą niż 0 (reguła 6.12: `^[1-9][0-9]{0,9}$`, najwyżej 2147483647). Każda inna wartość (pusta, `abc`, `0`, ` 12`, `012`, `12\n`, `2147483648`) to brak zmiennej. Node: ta sama reguła przez `lockOwnerEnv`. Żywotność `pid` nie gra roli.
- `-SelfTest` i `-Manual` przychodzą do modułu jako parametry wywołania (`-SelfTest:$SelfTest -Manual:$Manual`). Moduł nie czyta zmiennych wywołującego ani stosu wywołań i nie woła `exit` (zasada nagłówka modułu). Bez zmiennej środowiska `MS_LIVE_MANUAL`: przełącznik jest tylko parametrem, więc widać go w linii poleceń.
- Odmowa: exit 2 (jak „could not run” w checkach), linie `STEP` wszystkich kroków `$Steps` w ich kolejności, potem jedna linia `VERDICT could not run: not-under-runner: ...`. Przed odmową check nic nie robi z maszyną.
- Self-testy, które uruchamiają swój check jako dziecko w trybie żywym (lista w Code Map), przekazują dziecku `-Manual`; ich oczekiwania się nie zmieniają.
- Testy nie dotykają `%LOCALAPPDATA%\MediaStation` (strażnik 5.10): dzieci biegną z `LOCALAPPDATA` w folderze tymczasowym, jak `Invoke-NoExeChild`. Zmienną procesu przywracaj w `finally` przez `Set-ForegroundLockEnvOwner`.
- Kod, komentarze, pomoc i tekst wyjścia po angielsku; plan po polsku.

**Never:**
- Nie dodawaj kroku bramki i nie zmieniaj `tools/run-gates.ps1`. Nowe przypadki biegną w istniejących krokach (`check-checks-module [5.1]` i `[7]`, `selftests`, `dotnet-test`).
- Nie zmieniaj logiki kroków checków ani ich linii `STEP` poza odmową. Nie zmieniaj przypadków z 5.2, 5.5, 5.7, 5.10 w `check-checks-module.ps1`; nowe przypadki dopisz obok.
- Nie zmieniaj `.agents/skills/fp-acceptance/SKILL.md`, `_bmad/custom/`, `AGENTS.md` ani skilli `fp-*` (warstwa agentów: `process:` w handoffie).
- Nie zmieniaj `tools/live-run.ps1` ani `tools/live-run/*.ps1`: seam locka 6.12 już ustawia zmienną dla dzieci; prawdziwa ścieżka biegu to wpis 17.
- Nie uruchamiaj aplikacji MediaStation, Edge z oknem, żywego checku (bez `-SelfTest`) ani niczego na koncie Netflix. Dziecko bez `-Manual` wolno uruchomić tylko w przypadku bramki z brakującym `MediaStation.exe` (Code Map), bo zepsuta odmowa zatrzyma je na `no-build` przed lockiem.

## I/O & Edge-Case Matrix

Wiersze to tabela `tools/fixtures/runner-refusal-cases.json` (format w Design Notes). PowerShell: `Get-RunnerRefusal -SelfTest:<selfTest> -Manual:<manual>` przy zmiennej procesu z kolumny „env”. Node: `runnerRefusal({ env, argv })`, `argv` z `--manual` przy `manual`; wiersze z `selfTest: true` Node pomija (sondy nie mają trybu self-testu).

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| brak zmiennej | env brak, bez `-Manual`, bez `-SelfTest` | `not-under-runner`; `Test-UnderRunner` drukuje `STEP <id> COULD-NOT-RUN not-under-runner` dla każdego kroku i `VERDICT`, daje `$false`; check exit 2 | brak |
| zmienna | env `4242` albo `2147483647` | idzie dalej (`''`, `$true`, nic nie drukuje) | brak |
| `-Manual` | env brak, `-Manual` (Node `--manual`) | idzie dalej | brak |
| `-SelfTest` | env brak, `-SelfTest` | idzie dalej (tylko PowerShell) | brak |
| zła zmienna | env `''`, `abc`, `0`, ` 12`, `012`, `12\n`, `2147483648` | `not-under-runner` | wartość pominięta |
| zła zmienna i wyjątek | env `abc` z `-Manual` albo z `-SelfTest` | idzie dalej | brak |
| dziecko bez zmiennej | `check-browserhost-action`, `-reload`, `check-moonlight-host` jako dziecko, bez `-Manual`, `MediaStation.exe` brak | exit 2; tylko linie `STEP <id> COULD-NOT-RUN not-under-runner` wszystkich kroków; jedna linia `VERDICT could not run: not-under-runner` po ostatniej linii `STEP`; brak plików w `LOCALAPPDATA` | brak |
| dziecko ze zmienną | ten sam bieg ze zmienną `2000000001` | odmowy nie ma: linie `STEP <id> COULD-NOT-RUN no-build` jak dziś | brak |
| sonda bez zmiennej | `refuseOnBlocks` w procesie potomnym, env bez zmiennej, bez `--manual` | JSON `{ refused: true, reason: 'not-under-runner' }`, exit 2, przed każdą inną blokadą | brak |
| bieg w CI | `release.yml`: `check-release-package.ps1 -Version ... -Zip ... -Manual` | check biegnie jak dziś | brak |

</intent-contract>

## Code Map

Maszyna: ALDER (`ALDER`, `B760 Pro RS/D4`). Baza `af49da52`.

- `tools/MediaStation.Checks.psm1` -- `$script:StepReasons` (l.2005): dopisz `'not-under-runner'`; komentarz nad listą (l.1994-2002, lista „One result for each reason”) dostaje ten powód przy `COULD-NOT-RUN`. Nowe funkcje obok `Write-UnfinishedSteps` (l.2136): `Get-RunnerRefusal` i `Test-UnderRunner` (Design Notes). Użyj `Get-ForegroundLockEnvOwner` (l.356) i `Write-UnfinishedSteps -Steps $Steps -Ledger <nowy HashSet ordinal> -Reason 'not-under-runner'` (drukuje linie przez `Write-StepResult`, więc kształt linii ma jeden dom). Obie funkcje do `Export-ModuleMember` (l.2239). Nagłówek modułu (l.1-19): jedno zdanie o odmowie i wzór wywołania.
- 28 żywych checków (każdy `tools/check-*.ps1` z jednym literałem `$Steps` na najwyższym poziomie; `Get-StepsLiteral` w `check-checks-module.ps1` l.3493): `check-audio-tiles`, `check-browserhost-action`, `-adopt`, `-cdp-reset`, `-e2e`, `-errors`, `-reconnect`, `-reload`, `-restart`, `-tracer`, `check-foreground-report`, `check-home-s10`, `check-hotfix-driver`, `check-install`, `check-moonlight-host`, `check-moonlight-return`, `check-native-tracer`, `check-netflix-dpad`, `-pause`, `-playback`, `-preflight`, `-screens`, `check-osk-netflix`, `check-release-package`, `check-shell-long-title`, `check-smoke`, `check-supervise`, `check-update`. Wspólnego wywołania dziś nie ma: 5 nie woła `Wait-ForegroundLock` (`-cdp-reset`, `-e2e`, `-preflight`, `release-package`, `shell-long-title`), 3 nie woła `Set-CheckContext`; jedyna wspólna linia to `Import-Module`, a moduł przy imporcie nie zna parametrów wywołania. Do tego `-Manual` musi być parametrem każdego checku (bez deklaracji PowerShell nie przyjmie przełącznika). Dlatego każdy check dostaje trzy małe zmiany: `[switch]$Manual` w `param(...)`, blok `.PARAMETER Manual` w pomocy (tekst w Design Notes) i instrukcję odmowy zaraz po `$Steps = @(...)`. Przed `$Steps` stoją dziś tylko `Import-Module`, `Set-ChecksPSModulePath`, `$env:PSModulePath`, `$ErrorActionPreference`, gałąź `if ($SelfTest)` (dpad, osk) i walidacja `-ForegroundApp` (osk, bez działania na maszynie), więc odmowa jest przed pierwszym działaniem. Checki bez `-SelfTest` (`-action`, `-reload`, `-playback`) wołają bez `-SelfTest`.
- `tools/check-browserhost-cdp-reset.ps1` -- wywołanie odmowy zaraz po `$Steps` (l.65), czyli też przed gałęzią dziecka z uprawnieniami (`-ResetLocalPort`, l.128). Dziecko `Start-Process -Verb RunAs` nie dziedziczy środowiska rodzica, więc bieg żywy przekazuje mu `-Manual`: `Start-Elevated -Arguments @('-Port', $Port, '-ResetLocalPort', $localPort, '-ResultFile', ..., '-Manual')` (l.345). Rodzic przeszedł odmowę wcześniej. Wywołanie self-testu z `-SelfTest` (l.140) bez zmian.
- Dzieci w trybie żywym, które dostają `-Manual` (oczekiwania przypadków bez zmian): `check-browserhost-adopt.ps1` l.974, `check-browserhost-cdp-reset.ps1` l.210, `check-browserhost-errors.ps1` l.387 (`Invoke-Case`), `check-browserhost-reconnect.ps1` l.185, `check-browserhost-restart.ps1` l.385, `check-browserhost-tracer.ps1` l.172, `check-foreground-report.ps1` l.218, `check-home-s10.ps1` l.1242, `check-hotfix-driver.ps1` l.396, `check-install.ps1` l.400, `check-moonlight-return.ps1` l.538, `check-native-tracer.ps1` l.420, `check-shell-long-title.ps1` l.129, `check-smoke.ps1` l.988, `check-supervise.ps1` l.1873, `check-update.ps1` l.796; w `check-checks-module.ps1`: `home-s10-inject-refusal` l.1233 i `Invoke-NoExeChild` l.3514. Lista z `git grep -nE "& \$(edition|self)|& \(Get-Process -Id \$PID\)\.Path" -- 'tools/check-*.ps1'` na bazie; po zmianie powtórz grep i dodaj `-Manual` do każdego nowego trafienia, które uruchamia żywy check bez `-SelfTest`.
- `tools/check-checks-module.ps1` -- tabele powodów `$listedReasons` (l.2095) i `$tableExpected` (l.2318): dopisz `'not-under-runner' = 'COULD-NOT-RUN'`. `Invoke-NoExeChild` (l.3501): nowe parametry `[switch]$Manual` i `[string]$OwnerEnv` (pusty = zmienna usunięta w dziecku; zmienna procesu przywrócona w `finally`); trzy obecne przypadki `*-could-not-run` (l.3546) wołają z `-Manual`. Przypadek importu: lista eksportów i `$moved` (wzór 6.12) dostają `Get-RunnerRefusal` i `Test-UnderRunner`. Wzory: tabela i przypadek ujemny `foreground-lock-table` (ok. l.1371-1414), reguły AST i `Get-WiringRuleProblems` (l.3671-3689, mutacje `R*`, `B*`). Nagłówek pliku (ok. l.56): nowe przypadki.
- `tools/netflix-probe-common.mjs` -- `lockOwnerEnv` (l.201) dostaje opcjonalny argument `env = process.env`; nowy eksport `runnerRefusal({ env = process.env, argv = process.argv } = {})`; `refuseOnBlocks` (l.240): pierwsza linia `const why = runnerRefusal(); if (why) refuse(why);`. Komentarz nagłówka: odmowa i `--manual`.
- `tools/netflix-probe-common.test.mjs` -- testy tabeli obok testów `lockHolder table` (l.408-438), ten sam wzór odczytu `new URL('./fixtures/...', import.meta.url)`.
- `tools/netflix-watch-panel-probe.mjs`, `tools/netflix-watch-bar-probe.mjs` -- wołają `refuseOnBlocks` (l.293, l.638): bez zmiany kodu; komentarz nagłówka mówi o `--manual`. `tools/netflix-dump-screens.mjs` -- własne warunki wejścia (l.172): przed pętlą locka `const why = runnerRefusal(); if (why) refuse(why);` (import z common), komentarz nagłówka o `--manual`.
- `.github/workflows/release.yml` l.113 -- prawdziwy bieg `check-release-package.ps1 -Version ... -Zip ...` dostaje `-Manual` (l.111 `-SelfTest` bez zmian). `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs` l.864-870 -- nowa reguła obok reguły `-SelfTest`: tekst kroku od `-Zip` do końca linii ma `-Manual`, komunikat „the real check with -Zip must pass -Manual (AD-21: CI is not under tools/live-run.ps1)”.
- `tools/coverage-map.schema.md` l.120 -- obie listy powodów dostają `not-under-runner` (a live run outside `tools/live-run.ps1` with no `-Manual`) przy `COULD-NOT-RUN`.
- Bez zmian: `tools/live-run.ps1`, `tools/live-run/*.ps1` (fałszywe checki self-testu nie importują odmowy; seam `lock.ps1` ustawia zmienną), `tools/run-all-check-selftests.ps1` (woła `-SelfTest`; bierze `tools/*.test.mjs` sam), `tools/test-coverage-map.ps1`, `tools/coverage-map.json` (`run` bez `-Manual`: zmienną daje skrypt biegu), `tools/probe-slow-netflix.mjs` i `tools/osk-overlay-probe/run.mjs` (Design Notes).

## Tasks & Acceptance

**Execution:**
- [x] `tools/fixtures/runner-refusal-cases.json` -- nowa tabela, wiersze z macierzy (co najmniej jeden na każdy `kind`) -- jedno źródło przypadków dla obu języków.
- [x] `tools/MediaStation.Checks.psm1` -- powód na liście, `Get-RunnerRefusal`, `Test-UnderRunner`, eksport, komentarze -- odmowa w jednym miejscu.
- [x] 28 plików `tools/check-*.ps1` z listy Code Map -- `[switch]$Manual`, `.PARAMETER Manual`, instrukcja odmowy zaraz po `$Steps`; w `-cdp-reset` także `-Manual` dla dziecka z uprawnieniami (l.345) -- AD-21 w każdym żywym checku.
- [x] 16 self-testów z listy Code Map -- `-Manual` w wywołaniu dziecka -- self-testy zostają zielone bez zmiany oczekiwań.
- [x] `tools/check-checks-module.ps1` -- tabele powodów, `Invoke-NoExeChild`, `-Manual` w l.1233, lista eksportów; nowe przypadki: `runner-refusal-table`, `runner-refusal-<name>` (jeden `Report` na wiersz), `runner-refusal-table-mutation-is-red`, `runner-refusal-env-read`, `runner-refusal-lines`, `runner-refusal-child-<check>` (trzy checki bez `-Manual`), `runner-refusal-child-with-owner-env` (jeden check), `runner-gate-wiring`, `runner-gate-wiring-rule` (Design Notes) -- verify (1) i (3).
- [x] `tools/netflix-probe-common.mjs` -- `lockOwnerEnv(env)`, `runnerRefusal`, pierwsza linia `refuseOnBlocks`, komentarz -- odpowiednik dla sond.
- [x] `tools/netflix-probe-common.test.mjs` -- testy: kształt tabeli, każdy wiersz, przypadek ujemny w pamięci, domyślne `process.env` i `process.argv` (przywrócone w `finally`), `refuseOnBlocks` w procesie potomnym bez zmiennej -- verify (2).
- [x] `tools/netflix-dump-screens.mjs`, `tools/netflix-watch-panel-probe.mjs`, `tools/netflix-watch-bar-probe.mjs` -- odmowa w dump-screens, `--manual` w komentarzach nagłówka -- pomoc sond.
- [x] `.github/workflows/release.yml`, `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs` -- `-Manual` w prawdziwym biegu i reguła testu -- release nie pada na odmowie.
- [x] `tools/coverage-map.schema.md` -- powód na obu listach -- dokument zgodny z modułem.
- [x] plan -- w Implementation Notes: wynik grepu dzieci po zmianie, liczba checków z odmową (28) i zdania dla `fp-acceptance` (wejście `process:`).

**Acceptance Criteria:**
- Given tabela `tools/fixtures/runner-refusal-cases.json`, when biegną `check-checks-module.ps1 -NoDesktop` w PowerShell 5.1 i 7 oraz `node --test tools/netflix-probe-common.test.mjs`, then każdy wiersz daje w każdym języku wynik z kolumny `expect`, a kopia tabeli z jednym zmienionym `expect` daje czerwień dokładnie dla tego wiersza.
- Given żywy check jako dziecko bez `MS_FOREGROUND_LOCK_OWNER` i bez `-Manual`, when biegnie, then exit 2, każdy krok `$Steps` ma jedną linię `STEP <id> COULD-NOT-RUN not-under-runner`, `Get-StepLineProblems -RequireReason` nie zgłasza problemu i check nie robi pliku w `LOCALAPPDATA`.
- Given ten sam bieg ze zmienną albo z `-Manual`, when biegnie, then odmowy nie ma i check kończy się jak dziś (`COULD-NOT-RUN no-build`).
- Given każdy z 28 żywych checków, when biegnie przypadek `runner-gate-wiring`, then jest zielony; given kopia checku z jedną mutacją reguły (G1-G7), when biegnie `runner-gate-wiring-rule`, then każda mutacja daje co najmniej jeden problem.
- Given `tools/run-all-check-selftests.ps1`, when biegnie, then `SELFTESTS PASS`: self-testy, których dzieci dostały `-Manual`, mają te same przypadki i wyniki co na bazie.
- Given gałąź po zmianie, when biegnie `tools/run-gates.ps1 -Ref 6.13`, then ostatnia linia to `GATE PASS`, `DOTNET ... failed=0`, a linia `MAP` ma `gap=0` i `covered` co najmniej 33 (wspólny `verify` epiki).

## Implementation Notes

Dev, ALDER (`B760 Pro RS/D4`), 2026-12-13, baza `af49da52`. Zmiany w kodzie robiły skrypty jednorazowe (`%TEMP%\mediastation-briefs\6.13-*.ps1`), bo pliki mają CRLF; po każdym `git diff --stat` pokazał tylko moje linie.

- **28 checków z odmową** (lista z `Get-StepsLiteral`; przypadek `runner-gate-wiring` liczy je i widzi 28): każdy ma `[switch]$Manual`, blok `.PARAMETER Manual` przed pierwszym `.EXAMPLE` (albo `.NOTES`, albo przed `#>`) i instrukcję `if (-not (Test-UnderRunner -Steps $Steps [-SelfTest:$SelfTest] -Manual:$Manual)) { exit 2 }` zaraz po `$Steps`. `-SelfTest:$SelfTest` jest tylko tam, gdzie `param(...)` ma `SelfTest` (nie ma go `-action`, `-reload`, `-playback`).
- **Moduł**: `not-under-runner` w `$script:StepReasons` (wynik `COULD-NOT-RUN`; nie w `$script:NotApplicableReasons`); `Get-RunnerRefusal`, `Test-UnderRunner`, eksport i nagłówek. `Test-UnderRunner` drukuje linie przez `Write-UnfinishedSteps` z nowym ledgerem, potem jedną linię `VERDICT could not run: not-under-runner: ...`, i daje `$false`.
- **Dzieci w trybie żywym z `-Manual`** (wynik `git grep -nE '& \$(edition|self)|& \(Get-Process -Id \$PID\)\.Path' -- 'tools/check-*.ps1'` po zmianie: 17 trafień z `-Manual`, 2 bez): `-adopt`, `-cdp-reset` (też dziecko z uprawnieniami, l.351), `-errors`, `-reconnect`, `-restart`, `-tracer`, `check-foreground-report`, `check-home-s10` (l.1248 i przypadek `home-s10-inject-refusal`), `check-hotfix-driver`, `check-install`, `check-moonlight-return`, `check-native-tracer`, `check-shell-long-title`, `check-smoke`, `check-supervise`, `check-update`. Dwa trafienia bez `-Manual` to `run-all-check-selftests.ps1` (nie check) i `Invoke-NoExeChild` (daje `-Manual` przez `@manualArguments`, gdy przypadek poda `-Manual`).
- **Dwa miejsca spoza listy planu**, które też uruchamiają żywy check bez `-SelfTest` i dostały `-Manual`: `check-run-entries.ps1` (`Invoke-EntryWithMissingExe` uruchamia `check-osk-netflix.ps1` bez zmiennej, bo przypadki sprawdzają `VERDICT could not run: MediaStation.exe not found`; bez `-Manual` odmowa wyprzedziłaby ten komunikat) i `check-browserhost-e2e.ps1` (`Invoke-Phase` przekazuje fazom `-Manual` tylko wtedy, gdy sam go dostał, bo faza to osobny `powershell.exe` bez zmiennej, a człowiek z `-Manual` ma dostać cały bieg). Ich grep nie łapie (inny kształt wywołania), znalazł je przegląd wszystkich `-File`/`Start-Process` w `tools/`.
- **Node**: `lockOwnerEnv(env = process.env)`, `runnerRefusal({ env, argv })` (`--manual` w `argv`), pierwsza linia `refuseOnBlocks`, odmowa w `netflix-dump-screens.mjs` przed pętlą locka, `--manual` w komentarzach nagłówka sond.
- **`release.yml`**: prawdziwy bieg `check-release-package.ps1 -Version ... -Zip ... -Manual`; reguła w `ReleaseWorkflowTests` (tekst od `-Zip` do końca linii ma `-Manual`) i wiersz mutacji `check-without-manual`. `docs/release.md` (krok 6 i przykład z `-Version 0.0.0-test.1`) dostały `-Manual`, bo człowiek, który wykonuje ten przykład, dostałby odmowę.
- **Przypadki w `check-checks-module.ps1`**: `runner-refusal-table`, 14 przypadków `runner-refusal-<name>` (jeden na wiersz tabeli), `runner-refusal-table-mutation-is-red`, `runner-refusal-env-read`, `runner-refusal-lines`, trzy `runner-refusal-child-*`, `runner-refusal-child-with-owner-env`, `runner-gate-wiring`, `runner-gate-wiring-rule` (mutacje G1-G7 na `check-native-tracer.ps1`). `Invoke-NoExeChild` dostał `-Manual` i `-OwnerEnv`; `$moved` i obie tabele powodów (`$listedReasons`, `$tableExpected`) mają nowe wpisy. Pułapka: `$x = if ($Manual) { @('-Manual') } else { @() }` daje skalar `'-Manual'`, a `@x` na natywnym poleceniu rozbija napis na znaki (dziecko dostało `-` jako `-Browser`); poprawka to `[string[]]@(if ($Manual) { '-Manual' })`.
- **Fixture** `tools/fixtures/runner-refusal-cases.json` (14 wierszy, wszystkie `kind`); Node pomija wiersze `selfTest: true` (12 wierszy w Node).
- **Zmiany spoza planu z przeglądu**: test `netflix-dump-screens.mjs` bez zmiennej (proces potomny z `LOCALAPPDATA` w folderze tymczasowym); zdanie o tym, czego strażnik nie robi, w komentarzu `Get-RunnerRefusal`; zdanie o pustej wartości w 5.1 w komentarzu tabeli; komentarze po angielsku (zamiast polskiego cytatu AD-21); końcowy nowy wiersz pliku testu Node.
- **Zdania, które przestały być prawdą (wejście `process:` dla Winstona i Process Leada; ta sesja ich nie zmienia)**:
  1. `.agents/skills/fp-acceptance/SKILL.md`: zdania o uruchamianiu żywych checków przez użytkownika (tryb guided demo i plan odbioru) muszą dodać `-Manual`; bez niego check na maszynie użytkownika odmawia `not-under-runner`.
  2. `AGENTS.md`, „Acceptance and verification”: „A live check (`tools/check-*`) with a known red step is excluded from its verdict explicitly...” i opis `Wait-ForegroundLock` w bloku o `pause-measure` mówią o żywym checku bez wzmianki, że poza skryptem biegu potrzebuje `-Manual`; agent go nie przekazuje.
  3. AD-22 w architekturze (`architecture-mediastation.md`): lista powodów nie ma `not-under-runner` (wynik `COULD-NOT-RUN`); zmiana listy to zmiana AD-22 (Winston, przez Initiative Leada).
  4. AD-21: dopisać, że wyjątek `-Manual` jest parametrem (`--manual` w Node), a strażnik chroni przed pomyłką agenta, nie przed człowiekiem, który sam ustawi zmienną.

## Plan Change Log

## Review Triage Log

### 2026-12-13 — Review pass
- verdicts: 31 findings — high 0, medium 2, low 21, false 8, maybe-false 0
- findings:
  - `[low]` `defer` blind-hunter 1: `-Manual` to tylko uczciwość, brak zdania w `AGENTS.md`, że agent go nie przekazuje — naprawa edytuje pliki kontekstu agentów (`AGENTS.md`): idzie do `Open` jako `process:` w handoffie; bez wpisu DW (low).
  - `[low]` `patch` blind-hunter 2: każdy dodatni pid w zmiennej przepuszcza strażnika, a żaden tekst tego nie mówi — plan to wprost postanawia („żywotność pid nie gra roli”); dopisałem zdanie do komentarza `Get-RunnerRefusal`: strażnik chroni przed pomyłką agenta, nie przed osobą, która ustawia zmienną.
  - `[low]` `defer` blind-hunter 3: `-SelfTest` zwalnia z odmowy także `check-browserhost-cdp-reset.ps1 -SelfTest -Elevate`, który robi prawdziwy reset po UAC — zachowanie sprzed biletu, bilet każe nie odmawiać `-SelfTest`; bez wpisu DW (low), wymaga jawnego `-Elevate` i monitu UAC.
  - `[low]` `reject` blind-hunter 4: `check-release-package.ps1` nie jest żywym checkiem, a dostał `-Manual` w CI i tekst „person runs this live check” — decyzja (auto) planu: tag wypycha użytkownik, więc to bieg człowieka; tekst pomocy jest ustalony w planie, a bez `-Manual` pierwszy release po scaleniu padłby na odmowie.
  - `[low]` `reject` blind-hunter 5: reguła `ReleaseWorkflowTests` nie łapie braku `-Zip`, `-Manualx` ani drugiego `-Zip` — brak `-Zip` zgłasza reguła `-SelfTest` tuż wyżej (`selfTest > IndexOf("-Zip")` jest prawdą dla -1), a `-Manualx` nie ma w pliku; poprawka dodałaby regex bez realnej szansy trafienia.
  - `[low]` `patch` blind-hunter 6: wiersz `bad-variable-empty` jest w 5.1 tym samym biegiem co `no-variable` — dopisałem to zdanie do komentarza tabeli (oba wyniki to `not-under-runner`, plan to opisuje).
  - `[low]` `reject` blind-hunter 7: sondy `.mjs` nie mają reguły opartej na drzewie składni — bilet żąda tabeli i testu Node (verify 2), nie reguły AST dla Node; wywołanie w `dump-screens` dostało test z procesem potomnym (patch niżej).
  - `[false]` `reject` blind-hunter 8: odmowa nie jest pierwszą instrukcją w `netflix-dump-screens.mjs` i `check-netflix-dpad.ps1` — przed odmową stoją tylko importy, stałe i definicje funkcji (Node) oraz `Add-Type` i `SetProcessDPIAware()` (dpad), czyli stan własnego procesu; to nie jest działanie na maszynie ani na koncie, a komentarze mówią „przed pierwszym działaniem”.
  - `[low]` `reject` blind-hunter 9: `runner-gate-wiring` ma twardą liczbę 28 — plan wprost żąda strażnika „co najmniej 28 plików”; pusta lista nie przejdzie, a usunięcie checku to świadoma zmiana liczby w teście.
  - `[low]` `reject` blind-hunter 10: poza trzema przypadkami dziecka reszta checków ma tylko regułę AST — plan wybiera trzy dzieci (po jednym z klas) i regułę R1-R6; 16 self-testów dzieci biegnie z `-Manual` i przechodzi (`SELFTESTS`).
  - `[low]` `reject` blind-hunter 11: `argv.includes('--manual')` łapie flagę gdziekolwiek — tak samo sondy czytają `--pass-gate`; test z `--manual=false` nie ma sensu, bo sondy nie mają innych form tej flagi.
  - `[low]` `patch` blind-hunter 12a: plik `netflix-probe-common.test.mjs` kończył się bez nowego wiersza — dopisany.
  - `[low]` `patch` blind-hunter 12b: komentarze mają polski cytat „Tylko przez skrypt” w angielskim tekście — zamienione na „only through the script”.
  - `[false]` `reject` blind-hunter 12c: `coverage-map.json` i `CheckInventoryTests` nie dostały zmian — plan wymienia `coverage-map.json` w „Bez zmian” (pole `run` bez `-Manual`, zmienną daje skrypt biegu), a `CheckInventoryTests` nie czyta parametrów; bramka to potwierdza.
  - `[low]` `reject` blind-hunter 12d: `.PARAMETER Manual` mówi „(no -SelfTest)” także w checkach bez `-SelfTest` — tekst jest ustalony w planie (ten sam w 28 plikach); dla tych trzech opisuje, czym jest bieg żywy.
  - `[low]` `reject` edge-case-hunter 1: `VERDICT ... (MS_FOREGROUND_LOCK_OWNER is not set)` wprowadza w błąd, gdy zmienna ma złą wartość — tekst ustalony w planie; osoba, która ustawiła złą wartość, ma regułę w pomocy i w komentarzu funkcji.
  - `[medium]` `defer` edge-case-hunter 2: `tools/osk-overlay-probe/run.mjs` kopiuje profil Netflix i otwiera konto bez odmowy — sprawdzone: scenariusz Netflix tak robi, a sonda nie importuje `netflix-probe-common.mjs`; mechanizm biletu jej nie dosięga, a plan zostawia ją bez zmiany (spike 8.1, ta sama decyzja co 6.12); wpis `DW-NEW-6.13-1`.
  - `[low]` `defer` edge-case-hunter 3: `-SelfTest -Elevate` w `cdp-reset` robi prawdziwy reset bez odmowy — ten sam korzeń co blind-hunter 3 (zachowanie sprzed biletu); bez wpisu DW (low).
  - `[false]` `reject` edge-case-hunter 4: `Add-Type` i `SetProcessDPIAware()` przed odmową w `check-netflix-dpad.ps1` — to stan własnego procesu, nie działanie na maszynie; komentarz „przed pierwszym działaniem” jest prawdziwy.
  - `[low]` `reject` edge-case-hunter 5: reguła `ReleaseWorkflowTests` przy braku `-Zip` — ten sam korzeń co blind-hunter 5 (brak `-Zip` zgłasza reguła `-SelfTest` wyżej).
  - `[medium]` `patch` verification-gap 1: odmowa w `netflix-dump-screens.mjs` nie ma testu (sonda ma własne wejście, `refuseOnBlocks` jej nie dotyczy) — potwierdzone grepem: żaden test nie uruchamia skryptu; dopisałem test z procesem potomnym (`LOCALAPPDATA` w folderze tymczasowym, więc brak odmowy zatrzymałby bieg na braku profilu, nie na koncie): kod 2 i JSON `{ refused: true, reason: 'not-under-runner' }`.
  - `[low]` `reject` verification-gap 2: przekazanie `-Manual` fazom w `check-browserhost-e2e.ps1` bez testu — dotyczy tylko ręcznego biegu e2e; brak przekazania daje głośną odmowę z nazwą przełącznika, a naprawa wymaga wyciągnięcia funkcji z `Invoke-Phase`.
  - `[low]` `reject` verification-gap 3: `-Manual` dla dziecka z uprawnieniami w `cdp-reset` bez testu — ten sam korzeń co verification-gap 2 (brak przekazania daje głośną odmowę); wymagałby UAC w teście.
  - `[false]` `reject` verification-gap (inne) 1: `tools/probe-slow-netflix.mjs` bez odmowy — nie otwiera sesji ani profilu, tylko opóźnia żądania kiosku, który uruchomił `check-smoke` (check odmawia sam); plan to zapisuje.
  - `[low]` `reject` verification-gap (inne) 2: `-Manual` dla dziecka z uprawnieniami zawsze — rodzic przeszedł własną odmowę przed tą linią, więc dziecko to ten sam bieg.
  - `[false]` `reject` intent-alignment 1: 28 checków zmienionych wbrew „bez zmiany każdego” — bilet dopuszcza „albo wspólny punkt wejścia”, a plan wykazał, że 5 checków nie woła `Wait-ForegroundLock`, a moduł przy imporcie nie zna parametrów wywołania; zmiana ma jeden kształt pilnowany regułą AST.
  - `[false]` `reject` intent-alignment 2: `-Manual` tylko jako parametr, bez kanału przez środowisko — bilet dopuszcza „przez środowisko albo parametr”; plan wybiera parametr, bo widać go w linii poleceń.
  - `[low]` `reject` intent-alignment 3: `-Manual` w `release.yml` omija strażnika dla sprawdzenia paczki — ten sam korzeń co blind-hunter 4 (decyzja (auto) planu).
  - `[false]` `reject` intent-alignment 4: self-testy i dzieci same przekazują `-Manual`, a agent go nie używa — to kod repozytorium, nie bieg agenta; dziecko nie dziedziczy zmiennej skryptu biegu, więc bez `-Manual` odmówiłoby, zanim sprawdzi to, co sprawdza.
  - `[low]` `reject` intent-alignment 5: tylko trzy checki biegną jako dzieci bez `-Manual`, a mutacje G1-G7 dotyczą jednego checku — plan tak określa przypadki; reguła AST działa na wszystkich 28.
  - `[false]` `reject` intent-alignment 6: strażnik zakłada, że skrypt biegu ustawia zmienną — to seam locka z 6.12, zbadany tam; ten bilet go nie zmienia (`tools/live-run*` bez zmian).

Decyzje (2026-12-13 (auto), etap plan, ALDER):

- **Punkt wejścia:** nowa funkcja modułu, nie `Wait-ForegroundLock`: nie każdy check go woła, nie zawsze przed pierwszym działaniem, a odmowa potrzebuje `$Steps`, `-SelfTest` i `-Manual`. Zmiana każdego checku jest konieczna (Code Map), ale ma jeden kształt, który sprawdza reguła AST.
- **Wywołanie w checku** (jedna instrukcja najwyższego poziomu, zaraz po `$Steps`; bez `-SelfTest:$SelfTest` w checku bez tego parametru):

```powershell
$Steps = @('1', '2', '3')
if (-not (Test-UnderRunner -Steps $Steps -SelfTest:$SelfTest -Manual:$Manual)) { exit 2 }
```

- **Funkcje modułu:** `Get-RunnerRefusal [-SelfTest] [-Manual]` daje `''` przy `-SelfTest`, przy `-Manual` albo przy `Get-ForegroundLockEnvOwner -gt 0`, inaczej `'not-under-runner'`. `Test-UnderRunner -Steps <string[]> [-SelfTest] [-Manual]`: przy `''` daje `$true` i nic nie drukuje; inaczej drukuje linie przez `Write-UnfinishedSteps` (nowy ledger), potem `VERDICT could not run: not-under-runner: a live check runs only under tools/live-run.ps1 (MS_FOREGROUND_LOCK_OWNER is not set); a person passes -Manual (AD-21)` i daje `$false`.
- **Pomoc checku** (blok w komentarzu pomocy, ten sam tekst w 28 plikach): `.PARAMETER Manual` / `A person runs this live check by hand (AD-21). Without -Manual a live run (no -SelfTest) outside tools/live-run.ps1 (no MS_FOREGROUND_LOCK_OWNER) stops before its first action: each step prints STEP <id> COULD-NOT-RUN not-under-runner and the check exits 2. An agent does not pass -Manual.`
- **Tabela** (UTF-8 bez BOM; PowerShell czyta `Get-Content -Raw -Encoding UTF8 | ConvertFrom-Json` w obu edycjach, Node `JSON.parse(readFileSync(new URL('./fixtures/runner-refusal-cases.json', import.meta.url), 'utf8'))`):

```json
{ "schemaVersion": 1, "cases": [
  { "name": "no-variable", "kind": "no-variable", "env": null, "manual": false, "selfTest": false, "expect": "not-under-runner" },
  { "name": "bad-variable-newline", "kind": "bad-variable", "env": "12\n", "manual": false, "selfTest": false, "expect": "not-under-runner" },
  { "name": "self-test", "kind": "self-test", "env": null, "manual": false, "selfTest": true, "expect": "go" } ] }
```

  `env: null` usuwa zmienną na czas wiersza (PowerShell `Set-ForegroundLockEnvOwner $null`; Node: obiekt `env` bez klucza). `kind`: `no-variable`, `variable`, `manual`, `self-test`, `bad-variable`, `bad-variable-and-exception`. `expect`: `go` (PowerShell `''`, Node `null`) albo `not-under-runner`. Strażnik tabeli po obu stronach: nazwy unikalne `^[a-z0-9-]+$`, każdy `kind` co najmniej raz, `expect` z dwóch wartości, `manual` i `selfTest` to bool, `env` to null albo tekst. Pusty tekst w 5.1 usuwa zmienną, w 7 zostawia pustą (6.12): oba dają `not-under-runner`.
- **Pozostałe przypadki bramki:** `runner-refusal-env-read`: zmienna procesu ustawiona naprawdę (`Set-ForegroundLockEnvOwner 4242`), `Get-RunnerRefusal` bez parametrów daje `''`; usunięta daje `not-under-runner`; wartość sprzed przypadku wraca w `finally`. `runner-refusal-lines`: bez zmiennej `Test-UnderRunner -Steps @('a', 'b', 'c')` daje `$false` i drukuje dokładnie `STEP a COULD-NOT-RUN not-under-runner`, `STEP b ...`, `STEP c ...`, potem jedną linię `VERDICT could not run: not-under-runner:`; `Get-StepLineProblems -RequireReason` daje 0 problemów; z `-Manual` i z `-SelfTest` daje `$true` i nie drukuje nic. `runner-refusal-child-<check>`: `Invoke-NoExeChild -Script <check> -OwnerEnv ''` (bez `-Manual`) dla `check-browserhost-action`, `-reload` i `check-moonlight-host`; problemy jak w `Get-NoExeProblems`, ale z linią `STEP <id> COULD-NOT-RUN not-under-runner` i linią `VERDICT could not run: not-under-runner:` w miejscu `no-build`. `runner-refusal-child-with-owner-env`: `Invoke-NoExeChild -Script check-browserhost-action.ps1 -OwnerEnv '2000000001'` (bez `-Manual`) daje zero problemów `Get-NoExeProblems`. Node: `runnerRefusal` daje `'not-under-runner'` albo `null`.
- **Reguła AST `runner-gate-wiring`** dla każdego pliku `tools/check-*.ps1` z jednym literałem `$Steps` (strażnik: co najmniej 28 plików): (R1) `param(...)` ma `[switch]$Manual`; (R2) w pliku jest dokładnie jedno wywołanie `Test-UnderRunner`, poza funkcją i blokiem skryptu; (R3) instrukcja najwyższego poziomu z tym wywołaniem to `if` z jedną gałęzią `exit 2`, bez `else`; (R4) ta instrukcja stoi zaraz po przypisaniu `$Steps`; (R5) argumenty to dokładnie `-Steps $Steps`, `-Manual:$Manual` i `-SelfTest:$SelfTest`, gdy `param(...)` deklaruje `SelfTest`; (R6) `GetHelpContent().Parameters` ma klucz `MANUAL` (bez względu na wielkość liter). **Przypadek ujemny `runner-gate-wiring-rule`** (wzór `Get-WiringRuleProblems`, tekst `check-native-tracer.ps1`): G1 wywołanie usunięte, G2 wywołanie przeniesione do funkcji, G3 bez `-Manual:$Manual`, G4 `[switch]$Manual` usunięty, G5 instrukcja między `$Steps` a wywołaniem, G6 `.PARAMETER Manual` usunięty, G7 bez `-SelfTest:$SelfTest`. Tekst bez mutacji daje 0 problemów.
- **Release w CI:** `release.yml` biegnie na tagu `v<semver>`, który wypycha użytkownik (decyzja użytkownika, AGENTS.md), więc to bieg człowieka i dostaje `-Manual`. Bez tego pierwszy release po scaleniu padłby na kroku sprawdzenia paczki.
- **Sondy Node:** odmowę dostają sondy na koncie, które otwierają własną sesję na kopii profilu: `refuseOnBlocks` (panel, pasek) i `netflix-dump-screens.mjs`. Bez zmiany: `probe-slow-netflix.mjs` (nie otwiera sesji, opóźnia żądania kiosku, który uruchomił `check-smoke`; check odmawia sam) i `osk-overlay-probe/run.mjs` (spike 8.1, własna kopia `lockHolder`, poza każdym biegiem; ta sama decyzja co 6.12).
- **`followup_review_recommended`:** na etapie planu zostaje `false`. Ustawia go tylko Finalize kroku 04 z liczby załatanych ustaleń; ryzyko `high` nie jest powodem (`fp-lead-core/references/review.md`, decyzja użytkownika 2026-11-15).
- **Ryzyko `high`** (wpis: `medium`): zmiana dotyka każdego z 28 żywych checków, 16 self-testów i workflow release; zła odmowa zatrzyma odbiór użytkownika i release.

## Verification

Maszyna: ALDER (`ALDER`, `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Każdą komendę zapisz z kodem wyjścia i commitem. Pełny output każdego pełnego przebiegu testów zapisz do pliku, który podaje brief etapu dev (wzór `%TEMP%\mediastation-briefs\6.13-dev-test-<k>.log`); ścieżkę i nazwy czerwonych testów zapisz w planie.

**Commands:**
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` -- expected: exit 0; `runner-refusal-table`, każdy `runner-refusal-<name>`, `runner-refusal-table-mutation-is-red`, `runner-refusal-env-read`, `runner-refusal-lines`, trzy `runner-refusal-child-*`, `runner-refusal-child-with-owner-env`, `runner-gate-wiring`, `runner-gate-wiring-rule`, `step-reason-pairs` i trzy `*-could-not-run` PASS.
- `node --test tools/netflix-probe-common.test.mjs` -- expected: exit 0, testy `runnerRefusal` zielone, 0 skip.
- `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` -- expected: `SELFTESTS PASS` (self-testy 28 checków w obu edycjach).
- `dotnet test tests/MediaStation.Core.Tests --filter "FullyQualifiedName~ReleaseWorkflowTests&Category!=Desktop"` -- expected: exit 0, 0 failed.
- `git grep -nE "& \$(edition|self)|& \(Get-Process -Id \$PID\)\.Path" -- 'tools/check-*.ps1'` -- expected: każde trafienie, które uruchamia żywy check bez `-SelfTest`, ma `-Manual`; lista w Implementation Notes.
- strażnik prawdziwych ścieżek: `Test-Path "$env:LOCALAPPDATA\MediaStation\pause-measure\foreground.lock"` i `Test-Path "$env:LOCALAPPDATA\MediaStation\live-runs"` przed testami i po nich -- expected: oba `False`.
- `tools/run-gates.ps1 -Ref 6.13` w tle, limit 45 min lub więcej, czekaj na ostatnią linię w tej samej turze -- expected: `GATE PASS`; `DOTNET ... failed=0` (`Category!=Desktop`); `MAP covered=<a> live-only=<b> gap=0`, `a >= 33`; linie `RUNNER` z `failed=0`.

**Live (not-applicable: live checks off; verification stage off):**
- Żywy check uruchomiony ręcznie z `-Manual` na prawdziwej maszynie (aplikacja, Edge, konto) -- `not-applicable`, reason `live checks off` (verification stage off).
- Prawdziwy `tools/live-run.ps1` z prawdziwym checkiem pod nim: zmienna z seamu locka przepuszcza odmowę -- `not-applicable`, reason `live checks off` (verification stage off); ścieżkę biegu buduje wpis 17.
- Sonda Node na koncie Netflix z `--manual` i pod skryptem biegu -- `not-applicable`, reason `live checks off` (verification stage off).

**Przebieg (etap dev, ALDER `B760 Pro RS/D4`, 2026-12-13; logi w `%TEMP%\mediastation-briefs\`):**

| # | Komenda | Kod | Commit, na którym biegła | Log |
|---|---------|-----|--------------------------|-----|
| 1 | `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` | 1 | `31d78358` + niezatwierdzone zmiany (przed poprawką splatu) | `6.13-dev-test-1.log` |
| 2 | to samo, po poprawce `[string[]]@(if ($Manual) { '-Manual' })` w `Invoke-NoExeChild` | 0 | `31d78358` + niezatwierdzone zmiany | `6.13-dev-test-2.log` |
| 3 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` (pod mutexem bramki) | 0 | `31d78358` + niezatwierdzone zmiany | `6.13-dev-test-3-ps51.log` |
| 4 | `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` (pod mutexem bramki) | 1 | `31d78358` + niezatwierdzone zmiany | `6.13-dev-test-3-selftests.log` |
| 5 | `dotnet test tests/MediaStation.Core.Tests --filter "FullyQualifiedName~ReleaseWorkflowTests&Category!=Desktop"` (pod mutexem bramki) | 0 (75 przeszło, 0 nie) | `31d78358` + niezatwierdzone zmiany | `6.13-dev-test-4.log` |
| 6 | `node --test tools/netflix-probe-common.test.mjs` (po poprawkach z przeglądu) | 0 (66 przeszło, 0 pominięto) | `31d78358` + niezatwierdzone zmiany | (wyjście w sesji) |
| 7 | `git grep -nE '& \$(edition\|self)\|& \(Get-Process -Id \$PID\)\.Path' -- 'tools/check-*.ps1'` | 0 | `31d78358` + niezatwierdzone zmiany | (Implementation Notes) |
| 8 | `Test-Path` dla `%LOCALAPPDATA%\MediaStation\pause-measure\foreground.lock` i `...\live-runs`, przed testami i po bramce | -- | `31d78358` i `a9fb3537` | oba `False` za każdym razem |
| 9 | `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 6.13` (w tle, limit 55 min) | 0 | `a9fb3537` | `6.13-dev-test-5.log` |

- Bieg 1: trzy czerwone przypadki `browserhost-action-could-not-run`, `browserhost-reload-could-not-run`, `moonlight-host-could-not-run`. Przyczyna to mój kod (`@manualArguments` z `if` dał napis, nie tablicę, a splat na natywnym poleceniu rozbił go na znaki); poprawione, bieg 2 zielony.
- Bieg 4: czerwone jest tylko `node --test` (`tools/l3-mutation.test.mjs`, test „removing the play/pause button of the bar gives a red ring case”: `vitest not found: web\node_modules\vitest\vitest.mjs; run npm ci in web/`). To brak `npm ci` w tym worktree przed samodzielnym biegiem, nie kod biletu; wszystkie self-testy 26 checków w obu edycjach (`PASS`) i krok `selftests` w bramce (po `npm ci` i `contracts`) są zielone. Bez wpisu DW: bramka biegnie w kolejności, która ten krok przygotowuje.
- Bieg 9, ostatnia linia: `GATE PASS`. `DOTNET passed=6441 failed=0 skipped=0 desktopExcluded=110`; `RUNNER dotnet passed=3813 failed=0`, `vitest 2476`, `vitest-edge 112`, `node 175`, `selftest 5334`, `check passed=1824 failed=0 skipped=16`; `CHECKS runs=14 failed=0`; `MAP covered=33 live-only=252 gap=0`. Kroki `check-checks-module [5.1]` i `[7]` oraz `check-run-entries [5.1]` zielone. Czerwonych testów: 0.
- Macierz I/O: każdy wiersz ma przypadek, który biegł i przeszedł: tabela (14 wierszy `runner-refusal-<name>` w PowerShell; 12 w Node), dziecko bez zmiennej (`runner-refusal-child-*`), dziecko ze zmienną (`-with-owner-env`), sonda w procesie potomnym (test `refuseOnBlocks`), bieg w CI (reguła `ReleaseWorkflowTests`, wiersz `check-without-manual`).

## Auto Run Result

Wynik etapu dev (ALDER `B760 Pro RS/D4`, 2026-12-13, baza `af49da52`): status `built`, bramka `GATE PASS` na `a9fb3537`. Ten blok zastępuje blok etapu plan (`ready-for-dev`).

**Zmiana.** Żywy check bez `MS_FOREGROUND_LOCK_OWNER`, bez `-Manual` i bez `-SelfTest` kończy się `exit 2`: każdy krok `$Steps` ma linię `STEP <id> COULD-NOT-RUN not-under-runner`, potem jedna linia `VERDICT could not run: not-under-runner: ...`, i nic nie dotyka maszyny. Sondy Node na koncie odmawiają tak samo (`runnerRefusal`, `--manual`). Jedna tabela (`tools/fixtures/runner-refusal-cases.json`) biegnie w PowerShellu 5.1 i 7 oraz w Node; reguła AST `runner-gate-wiring` (R1-R6, mutacje G1-G7) pilnuje wywołania w 28 żywych checkach.

**Pliki.**
- `tools/MediaStation.Checks.psm1`: powód `not-under-runner` (`COULD-NOT-RUN`), `Get-RunnerRefusal`, `Test-UnderRunner`, eksport, nagłówek.
- 28 plików `tools/check-*.ps1`: `[switch]$Manual`, `.PARAMETER Manual`, odmowa zaraz po `$Steps`; 16 self-testów i dziecko z uprawnieniami `-cdp-reset` dostały `-Manual`; `check-browserhost-e2e.ps1` przekazuje `-Manual` fazom, a `check-run-entries.ps1` swojemu dziecku.
- `tools/check-checks-module.ps1`: tabele powodów, `Invoke-NoExeChild` (`-Manual`, `-OwnerEnv`), `$moved`, 20 nowych przypadków (`runner-refusal-*`, `runner-gate-wiring*`).
- `tools/fixtures/runner-refusal-cases.json`: tabela (14 wierszy).
- `tools/netflix-probe-common.mjs` (+ test, 66 testów), `tools/netflix-dump-screens.mjs`, `tools/netflix-watch-panel-probe.mjs`, `tools/netflix-watch-bar-probe.mjs`: odmowa sond.
- `.github/workflows/release.yml`, `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs`, `docs/release.md`: `-Manual` w prawdziwym biegu paczki, reguła testu i wiersz mutacji; dokumentacja ręcznego biegu.
- `tools/coverage-map.schema.md`: powód na obu listach.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: wpis `DW-NEW-6.13-1`.

**Przegląd (thorough, 4 soczewki, 31 ustaleń).** high 0, medium 2, low 21, false 8, maybe-false 0. Załatane (5 wpisów): medium 1 (test odmowy `netflix-dump-screens.mjs`), low 4 (zdanie o granicy strażnika w `Get-RunnerRefusal`, zdanie o pustej wartości w komentarzu tabeli, nowy wiersz na końcu testu Node, komentarze po angielsku). Odroczone: medium 1 (`DW-NEW-6.13-1`: `tools/osk-overlay-probe/run.mjs` otwiera kopię profilu Netflix i nie odmawia; plan zostawił ją bez zmiany jak 6.12), low 2 (`-SelfTest -Elevate` w `cdp-reset` robi prawdziwy reset bez odmowy, zachowanie sprzed biletu; brak zdania w `AGENTS.md`, że agent nie przekazuje `-Manual`, to edycja plików agentów), bez wpisu DW. Odrzucone: 8 `false` i 16 `low` z powodami w `## Review Triage Log`.

**Follow-up review: `followup_review_recommended: false`.** Pierwszy przebieg załatał 1 wpis `medium` i 0 `high`; reguła (`high` albo dwa `medium`) nie jest spełniona. Ryzyko `high` wpisu nie jest powodem (decyzja użytkownika 2026-11-15). Załatane liczby: high 0, medium 1, low 4.

**Weryfikacja.** Tabela w sekcji `## Verification`: bramka `GATE PASS` na `a9fb3537` (`DOTNET passed=6441 failed=0`, `MAP covered=33 live-only=252 gap=0`), `check-checks-module -NoDesktop` w 5.1 i 7 zielone, `node --test tools/netflix-probe-common.test.mjs` 66/66, `ReleaseWorkflowTests` 75/75, self-testy 28 checków w obu edycjach zielone. Pozycje live: `not-applicable`, powód `live checks off` (i `verification stage off`).

**Ryzyka resztkowe.**
- Strażnik zależy od tego, że skrypt biegu ustawia zmienną (seam 6.12); prawdziwa ścieżka biegu to wpis 17, nieprzetestowana na żywo (żywe checki są wyłączone).
- Pierwszy prawdziwy tag `v<semver>` wykona `check-release-package.ps1 ... -Manual` w CI; reguła testu pilnuje tekstu, nie biegu na runnerze.
- Człowiek (odbiór `fp-acceptance`) musi dodać `-Manual`; zdania do zmiany są w Implementation Notes (wejście `process:`).