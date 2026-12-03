---
title: 'run-gates.ps1: czyste testy tools/check-* i przełącznik -NoDesktop'
type: feature
ticket: '6'
created: '2026-12-03'
status: built
baseline_revision: '2c1b4b69146622625eb3a9f554db266e5d44cea5'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/tools/run-gates.ps1'
  - '{project-root}/tools/run-all-check-selftests.ps1'
  - '{project-root}/tests/MediaStation.Core.Tests/RunGatesScriptTests.cs'
warnings: [multiple-goals]
deferred:
  - summary: >-
      No automatic test runs `tools/run-gates.ps1 -SelfTest`, so the logic of the gate (pure-check steps, the sum of desktopExcluded, FAIL without the NODESKTOP line) is guarded only by a manual run.
    evidence: |-
      Verification-gap review of ticket 2.6. `RunGatesScriptTests` only reads the script text; no xUnit test and no gate step starts `run-gates.ps1 -SelfTest`. The state is the same since ticket 2.4 and the ticket did not cause it. A test that starts the script takes about 1-2 min (17 stub cases, the mutex cases wait for seconds).
    location: >-
      tests/MediaStation.Core.Tests/RunGatesScriptTests.cs
    severity: medium
---

<intent-contract>

## Intent

**Problem:** Bramka `tools/run-gates.ps1` (2.4, 2.5) nie uruchamia siedmiu czystych testów `tools/check-*` (bez `-SelfTest`), więc dziś pilnuje ich tylko tekst `merge_checks`. `tools/check-checks-module.ps1` otwiera okno WinForms, robi zrzut ekranu i startuje Edge (przypadek `fetch-interceptor-live`, dziś czerwony), więc nie może biec bez pulpitu. Nic nie pilnuje, że każdy `tools/check-*.ps1` ma self-test albo stoi na liście bramki. Z briefu (2026-12-03 (auto)): `-OutputDir` runnera self-testów nie ma testu automatycznego (odroczenie 2.5).

**Approach:** Bramka dostaje tabelę czystych testów i uruchamia każdy w 5.1 i w 7 jako osobny krok raportu; `check-checks-module.ps1` dostaje `-NoDesktop`, który pomija 15 nazwanych przypadków pulpitu i drukuje ich liczbę, a bramka sumuje ją w nowej linii `CHECKS`. Nowy test L4 w `MediaStation.Core.Tests` trzyma inwentarz `tools/check-*.ps1` (self-test, lista bramki, `LiveOnly`). `check-checks-module.ps1` dostaje przypadek `selftest-runner-output-dir`.

## Boundaries & Constraints

**Always:**
- `tools/run-gates.ps1`: nowa tabela `$pureCheckTable` zaraz pod `$stepTable`, jeden wiersz w jednej linii na check, w tej kolejności: `check-checks-module` (`Args = '-NoDesktop'`), `check-run-entries`, `check-dpad-verdict`, `check-watch-keys-prompt`, `check-dpad-title-steps`, `check-dpad-login-step`, `check-log-append` (pozostałe `Args = ''`). Kształt wiersza: `[pscustomobject]@{ Check = '<nazwa bez .ps1>'; Args = '<argumenty>' }`; bez `Tool = '` i bez `Name = '` w tej linii (test C# czyta kroki po tych dwóch tekstach).
- `Get-GateSteps` po siedmiu krokach `$stepTable` dodaje dla każdego wiersza `$pureCheckTable` dwa kroki: `<check> [5.1]` (program `%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe`, jak w `run-all-check-selftests.ps1:144-145`) i `<check> [7]` (`pwsh.exe` z PATH); argumenty `-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "<repo>\tools\<check>.ps1" <Args>`; folder repo. Brak hosta = FAIL kroku z powodem (nazwa hosta), nie przerwanie bramki. Log kroku: `<LogDir>\<check>-<5.1|7>.log` (bez spacji i nawiasów w nazwie pliku); linia raportu przez `Write-StepVerdict`: `PASS|FAIL <check> [5.1|7] <s> s`.
- Dzieci kroków czystych testów dostają `PSModulePath` = wartości Machine i User (DW-182, jak `run-all-check-selftests.ps1:166-167`), a bramka przywraca swoją wartość po kroku.
- Kroki czystych testów biegną po kroku `selftests`, przed `Invoke-EdgeStep` i `Invoke-MapStep`, każdy bez względu na wynik wcześniejszych.
- Krok `check-checks-module [5.1|7]`: bramka czyta z jego logu ostatnią linię `NODESKTOP excluded=<n>`; brak linii = FAIL kroku z powodem. Po linii `DOTNET …` (bez zmian) bramka drukuje `'CHECKS runs={0} failed={1} desktopExcluded={2}'`: `runs` = liczba kroków czystych testów (14), `failed` = ile z nich FAIL, `desktopExcluded` = suma `<n>` z obu biegów `check-checks-module` albo `n/a`, gdy któregoś brak. Potem `GATE PASS|FAIL` jak dziś (każdy krok PASS, `failed=0`, `skipped=0`).
- `tools/check-checks-module.ps1`: `param([switch]$NoDesktop)` (nie `$SelfTest`); jedna tablica `$desktopCases` z 15 nazwami przypadków: `save-evidence-record`, `save-evidence-passthru`, `save-evidence-physical-pixels`, `save-evidence-on-problem`, `save-evidence-window`, `window-class-own-window`, `window-class-zero`, `save-evidence-window-gone`, `fetch-interceptor-live-holds-its-origin`, `fetch-interceptor-live-lets-another-origin-through`, `fetch-interceptor-live-holds-file`, `fetch-interceptor-live-stopped`, `fetch-interceptor-live-body-file-answers`, `fetch-interceptor-body-file-is-an-optional-parameter`, `fetch-interceptor-live-cleanup`. Z `-NoDesktop`: blok Save-Evidence i okna (linie ok. 852-903) oraz blok Edge `fetch-interceptor-live` (ok. 1278-1364) nie biegną; dla każdej nazwy linia `SKIP <nazwa>: -NoDesktop`; na końcu, przed `FAILED`/`All module cases passed.`, linia `NODESKTOP excluded=<liczba nazw w $desktopCases>`. Zmienne potrzebne dalej (np. `$evidenceDir`, `$evidenceJsonl`, użyte w linii ok. 1069) zostają ustawione poza pomijanym blokiem.
- Bez `-NoDesktop` `check-checks-module.ps1` biegnie jak dziś: te same przypadki, bez linii `SKIP … -NoDesktop` i bez linii `NODESKTOP`.
- Nowy przypadek `nodesktop-cases-named` w `check-checks-module.ps1` (biegnie zawsze): każda nazwa z `$desktopCases` występuje w skrypcie jako `-Name '<nazwa>'` w wywołaniu `Report` (tekst albo AST), więc lista nie zostaje z nazwą, której nikt nie raportuje.
- Nowy przypadek `selftest-runner-output-dir` w grupie `selftest-runner-*` (`check-checks-module.ps1:536-621`): runner na fixture `$okOnly` z `-OutputDir <folder w $runnerTemp>` daje exit 0, folder zostaje i ma `check-a-5.1.out.txt`, `check-a-7.out.txt`, `check-e-5.1.out.txt`, `check-e-7.out.txt`, każdy z tekstem `PASS case`.
- Nowa klasa `tests/MediaStation.Core.Tests/CheckInventoryTests.cs` (bez cechy `Desktop`): zbiór plików = `tools/check-*.ps1` bez podfolderów; zbiór z self-testem = wynik `pwsh -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/run-all-check-selftests.ps1 -List` (reguła AST runnera; exit ≠ 0 albo brak `pwsh` = porażka z powodem, nie pominięcie); lista bramki = wartości `Check = '<nazwa>'` z `tools/run-gates.ps1`; `LiveOnly` = stała w teście z komentarzem (decyzja Sofii 2026-12-02 i polecenie z `## Verification`): `check-browserhost-action`, `check-browserhost-reload`, `check-netflix-playback`. Reguła to czysta funkcja statyczna na zbiorach nazw: plik w zerze albo w więcej niż jednym zbiorze = problem z nazwą pliku `check-<x>.ps1`; wpis listy bez pliku = problem z nazwą wpisu.
- Skrypty zostają czystym ASCII, parsują się w 5.1 i 7. Kod, komentarze, komunikaty po angielsku.

**Never:**
- Nie pisać w `tools/run-gates.ps1` tekstu `check-<nazwa>.ps1` (test C# regexu); nazwy checków tylko bez `.ps1` w `$pureCheckTable`. Nie pisać `msedge`, `MediaStation.exe`, `MediaStation.App.exe`.
- Nie definiować funkcji o nazwie z `$moved` (`tools/check-checks-module.ps1:125`) ani `Get-RunEntries`.
- Nie dodawać drugiego biegu self-testów (bramka zostaje rzędu 7+ min): `check-checks-module` woła runner tylko na fixture i z `-List`, jak dziś.
- Nie naprawiać filtra celu CDP `fetch-interceptor-live` ani innych checków (wpis DW, patrz Code Map); nie zmieniać `merge_checks`, `.github/workflows/*`, `src/**`, csproj, `tools/run-all-check-selftests.ps1`, innych `tools/*.ps1` poza dwoma z Tasks.
- Nie uruchamiać `check-checks-module.ps1` bez `-NoDesktop` (okno WinForms), aplikacji, Edge z oknem, konta ani żywego `tools/check-*`; testy .NET tylko `--filter "Category!=Desktop"`.

## I/O & Edge-Case Matrix

Przypadki `-SelfTest` bramki (stub). 15 przypadków z 2.5 zostaje (w `all-pass` dochodzą linie czystych testów i `CHECKS`); dwa nowe. Razem 17. Stub kroku czystego testu pisze `stub <krok> (<przypadek>)`; stub `check-checks-module [5.1|7]` pisze też `NODESKTOP excluded=15`, chyba że przypadek mówi inaczej.

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| all-pass (zmieniony) | wszystkie stuby exit 0 | 21 linii `PASS` (7 kroków + 14 czystych, m.in. `PASS check-checks-module [5.1] `, `PASS check-log-append [7] `), `CHECKS runs=14 failed=0 desktopExcluded=30`, `GATE PASS`, exit 0 | brak |
| pure-fail | stub `check-dpad-verdict [7]` exit 1 | `FAIL check-dpad-verdict [7]` z ogonem logu, `CHECKS runs=14 failed=1 desktopExcluded=30`, `GATE FAIL`, exit ≠ 0; brak `FAIL dotnet-test` | brak |
| no-nodesktop-line | stub `check-checks-module [5.1]` exit 0 bez linii `NODESKTOP` | `FAIL check-checks-module [5.1]` z powodem o linii `NODESKTOP`, `desktopExcluded=n/a` w linii `CHECKS`, `GATE FAIL`, exit ≠ 0 | strażnik, który nic nie znalazł, pada |

Test L4 na łańcuchach (`CheckInventoryTests`, reguła statyczna):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| real-tree | pliki, `-List`, `$pureCheckTable`, `LiveOnly` repo | zero problemów | brak `pwsh` albo exit ≠ 0 runnera = porażka z powodem |
| new-check | plik `check-x.ps1` w żadnym zbiorze | jeden problem z `check-x.ps1` | brak |
| both | `check-y.ps1` z self-testem i na liście bramki | jeden problem z `check-y.ps1` | brak |
| stale-entry | `check-z` na liście bramki (albo `LiveOnly`) bez pliku | jeden problem z `check-z` | brak |

</intent-contract>

## Code Map

- `tools/run-gates.ps1` (517 linii, po 2.5) -- `$stepTable` :90-98 (dodać `$pureCheckTable` pod nią); `Get-GateSteps` :261-285 (rozwinięcie tabeli na 14 kroków, pole `LogName` obok `Name`, wybór hostów; stub przez `Get-StubScript`); `Get-StubScript` :210-259 (gałąź dla nazw czystych testów, przypadki `pure-fail` i `no-nodesktop-line`); `Invoke-GateStep` :317-357 (log po `LogName`, `PSModulePath` dla kroków z edycją, odczyt `NODESKTOP excluded=` dla `check-checks-module`, wynik z polem tej liczby); raport :500-510 (linia `CHECKS` po `DOTNET`); `Invoke-SelfTest` :395-469 (`all-pass` Has, dwa nowe przypadki, `SELFTEST PASS (17 cases)`); pomoc :1-68 (krok 8 czystych testów, linia `CHECKS`, `-NoDesktop`). Wzór wyboru hostów i `PSModulePath`: `tools/run-all-check-selftests.ps1:144-150`, `:166-167` (skopiować, nie importować).
- `tools/check-checks-module.ps1` (1601 linii) -- `param()` :121; `Report` :131; blok Save-Evidence i okna :850-903 (8 nazw); blok Edge `fetch-interceptor-live` :1278-1364 (7 nazw, w tym `fetch-interceptor-body-file-is-an-optional-parameter` :1353 i `-cleanup` :1363); `$evidenceJsonl` użyte znowu w :1069; koniec :1599-1601; grupa `selftest-runner-*` :527-621 (`Invoke-SelfTestRunner` :530, `$okOnly` :539, :555). Pomoc :1-120 opisuje każdy przypadek: dopisać `-NoDesktop`, `nodesktop-cases-named`, `selftest-runner-output-dir`.
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` -- `ExpectedSteps` :12 (bez zmian: kroki `$stepTable`); test regexu `check-…\.ps1` :81-93 (komentarz: bramka nazywa checki tylko w `$pureCheckTable`, bez `.ps1`); dodać test: wiersze `Check = '` to dokładnie siedem nazw w kolejności z Boundaries, `-NoDesktop` tylko w wierszu `check-checks-module`; literał `'CHECKS runs={0} failed={1} desktopExcluded={2}'` jest w skrypcie i stoi po literale `'DOTNET passed={0}`. `FindRepoRoot()` :133 skopiować do nowej klasy.
- `tests/MediaStation.Core.Tests/DesktopTraitGuardTests.cs` -- strażnik L0 łapie m.in. `Process.Start("notepad.exe")`; `Process.Start` dla `pwsh` w nowym teście go nie wyzwala.
- Inwentarz (ALDER, `2c1b4b6`): 35 plików `tools/check-*.ps1`; `run-all-check-selftests.ps1 -List` = 25 (AST); bez self-testu 10 = 7 czystych z ticketu + `LiveOnly` 3: `check-browserhost-action`, `check-browserhost-reload`, `check-netflix-playback`. Polecenia w `## Verification`. Sam `grep` po tekście `[switch]$SelfTest` daje 26, bo łapie komentarz w `check-checks-module.ps1:37` -- dlatego test bierze zbiór z AST runnera.
- Znana czerwień `fetch-interceptor-live` (sonda planu, ALDER, Edge `--headless=new` na porcie 9228, świeży profil, `Edg/158.0.4370.45`; log `%TEMP%\mediastation-briefs\2.6-plan-probe\edge-probe.log`): `/json/list` ma przez cały czas dwa cele `page`: `edge://sync-confirmation-dialog/` i `about:blank`. Filtr `type -eq 'page' -and -not url.StartsWith('devtools://')` (`check-checks-module.ps1:1302`) nigdy nie daje jednej strony, więc `Wait-For` 20 s kończy się wyjątkiem `the headless Edge of the test shows no single page within 20 s`. To defekt filtra (nowa wersja Edge), nie środowisko. Ten sam filtr: `tools/MediaStation.Checks.psm1:1150` i `:1213`, 13 innych `tools/check-*.ps1`/`check-netflix-dpad/helpers.ps1`, `tools/*.mjs`; `src/MediaStation.App/Hosts/Browser/CdpTargets.cs:46` odrzuca tylko `devtools://`. Wpis DW: następny wolny numer na `master` w chwili dev (na `2c1b4b6` ostatni to DW-408, więc DW-409, o ile inny ticket go nie wziął); powiązany DW-404.
- Czasy czystych testów (sonda planu, ALDER, `2c1b4b6`, bez `check-checks-module`, z różnic czasu zapisu logów, więc przybliżone): każdy z 12 biegów exit 0. `check-run-entries` ok. 15 s na edycję, `check-dpad-verdict` 3-4 s, `check-watch-keys-prompt` ok. 114 s (5.1) i 111 s (7), `check-dpad-title-steps` 5-6 s, `check-dpad-login-step` ok. 7 s, `check-log-append` 4-5 s (`dotnet build` i `dotnet run` projektu `tools/MediaStation.LogAppendCheck`). Razem ok. 5 min dla 12 biegów, plus dwa biegi `check-checks-module -NoDesktop` (czas nieznany: plan go nie uruchamia). Bramka urośnie z ok. 9 min (2.5) do rzędu 15 min; nie ma drugiego biegu self-testów. Logi: `%TEMP%\mediastation-briefs\2.6-plan-probe\check-*-{powershell,pwsh}.log`.
- Nie zmieniać: `merge_checks` w `_bmad/custom/fp-lead-core.toml`, `.github/workflows/*`, `tools/run-all-check-selftests.ps1`, `src/**`, csproj.

## Tasks & Acceptance

**Execution:**
- [x] `tools/check-checks-module.ps1` -- `-NoDesktop`, `$desktopCases`, linie `SKIP`/`NODESKTOP`, przypadki `nodesktop-cases-named` i `selftest-runner-output-dir`, pomoc -- R8, Verify 2, odroczenie 2.5.
- [x] `tools/run-gates.ps1` -- `$pureCheckTable`, 14 kroków, `PSModulePath`, odczyt `NODESKTOP`, linia `CHECKS`, stuby i 17 przypadków `-SelfTest`, pomoc -- R8, R10, Verify 1.
- [x] `tests/MediaStation.Core.Tests/CheckInventoryTests.cs` -- nowa klasa: test drzewa i cztery testy reguły na łańcuchach z macierzy -- Verify 3, 4.
- [x] `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` -- test tabeli czystych testów i linii `CHECKS`, komentarz testu regexu -- Verify 1.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- nowy wpis DW (następny wolny numer) dla filtra celu CDP i Edge 158, w formie wpisów DW-404..408 (`owner`, `status: open`, dowód z Code Map, miejsca filtra, data, `(auto)`, `Dev 2.6`, maszyna); bez naprawy.
- [x] ten plan (`## Implementation Notes`, `## Verification`) -- rekord poleceń (polecenie, exit, commit, liczby, ścieżka logu), czasy kroków czystych testów, każdy czerwony test z wpisem DW.

**Acceptance Criteria:**
- Given drzewo z zadaniami, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest`, a potem to samo w `powershell -NoProfile -ExecutionPolicy Bypass`, then każdy bieg daje exit 0, 17 linii `PASS selftest <przypadek>` i `SELFTEST PASS (17 cases)`.
- Given drzewo z zadaniami na ALDER, when biegnie raz `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.6`, then wynik ma `PASS` dla 7 kroków i 14 linii `PASS <check> [5.1|7]` (siedem checków z Boundaries), `DOTNET … failed=0 skipped=0 desktopExcluded=110` (inna liczba tylko z wyjaśnieniem), `CHECKS runs=14 failed=0 desktopExcluded=30`, `GATE PASS`, exit 0, a `<LogDir>\check-checks-module-7.log` ma 15 linii `SKIP … -NoDesktop`, linię `NODESKTOP excluded=15`, `PASS selftest-runner-output-dir` i `PASS nodesktop-cases-named` (Verify 1).
- Given drzewo z zadaniami, when biegnie `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i to samo w `powershell -NoProfile -ExecutionPolicy Bypass`, then exit 0, wynik nie ma linii `PASS|FAIL` żadnej nazwy z `$desktopCases` ani `fetch-interceptor-live`, a ma 15 linii `SKIP … -NoDesktop` (dowód, że okno, zrzut i Edge nie biegną; Verify 2).
- Given zbudowane drzewo, when biegnie `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~CheckInventoryTests|FullyQualifiedName~RunGatesScriptTests"`, then exit 0 i wszystkie zielone; przy tymczasowym pliku `tools/check-zz-probe.ps1` (`param([string]$X)`, bez commitu) test drzewa pada z komunikatem z `check-zz-probe.ps1`, a po usunięciu pliku przechodzi (Verify 3).

## Implementation Notes

Dev 2.6, 2026-12-03, ran on ALDER (`ALDER`, płyta B760 Pro RS/D4). Baza `2c1b4b6` jest przodkiem HEAD (`git merge-base --is-ancestor`, exit 0).

- `tools/run-gates.ps1`: `$pureCheckTable` (7 wierszy) i `$noDesktopCheck` pod `$stepTable`; `Get-GateSteps` dodaje 14 kroków (`<check> [5.1]`, `<check> [7]`, pole `LogName`, `Pure`, `Check`, `HostError`); brak hosta = FAIL kroku bez przerwania bramki; `Get-NoDesktopCount`; `Invoke-GateStep` ustawia `PSModulePath` (Machine + User, DW-182) dla kroków czystych testów i przywraca go w `finally`; brak linii `NODESKTOP excluded=<n>` w logu `check-checks-module` = FAIL kroku; linia `CHECKS runs= failed= desktopExcluded=` po `DOTNET`; stuby `pure-fail` i `no-nodesktop-line` (17 przypadków `-SelfTest`); pomoc.
- `tools/check-checks-module.ps1`: `param([switch]$NoDesktop)`, `$desktopCases` (15 nazw), linie `SKIP <nazwa>: -NoDesktop` wypisane raz na górze (zamiast przy każdym bloku: jedno miejsce, lista i linie nie rozjadą się), blok Save-Evidence i okna w `if (-not $NoDesktop)` (wcięcie o 4 spacje), blok Edge omijany gałęzią `if ($NoDesktop) { }` (Edge i port 9228 nie są dotykane), linia `NODESKTOP excluded=<n>` tuż przed werdyktem; przypadki `nodesktop-cases-named` (zawsze) i `selftest-runner-output-dir`; pomoc.
- `tests/MediaStation.Core.Tests/CheckInventoryTests.cs` (nowa klasa, 6 testów: drzewo, nowy check, oba zbiory, wpis bez pliku na liście bramki i w `LiveOnly`, zgodne pliki) i dwa testy w `RunGatesScriptTests.cs` (tabela, linia `CHECKS`); komentarz testu regexu zaktualizowany.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: DW-409 (filtr celu CDP w Edge 158; następny wolny numer na `master` `2c1b4b6` i na lokalnych gałęziach; bez naprawy).
- Decyzja (auto, 2026-12-03, Ticket Lead): bramka rośnie z ok. 9 do ok. 15 min, bo ticket każe wprowadzić czyste testy do bramki. Zmierzone w biegu `2.6-dev-test-1`: `selftests` 427,4 s, czyste testy łącznie ok. 5,5 min (patrz `## Verification`), cały bieg ok. 15 min. Drugiego biegu self-testów nie ma.
- Surowa uwaga: `check-checks-module -NoDesktop` trwa 34-38 s na edycję; plan zakładał, że czas nieznany.
- Commit przez zwykły `git commit` po ścieżkach (brief: commit po ścieżkach na gałęzi); narzędzie z widgetem czeka na człowieka, więc w sesji bez człowieka go nie użyłem.

## Plan Change Log

## Review Triage Log

### 2026-12-03 — Review pass
- verdicts: 17 findings (Blind 10, Edge 6, Verification-gap 1; Intent-alignment dał opis, nie listę) — high 0, medium 1, low 14, false 2, maybe-false 0. Trasy: patch 2 przyczyny (3 ustalenia), defer 1, reject 13. Wiersze zbiorcze nazywają numery ustaleń obu soczewek (`Blind n + Edge m` = ta sama przyczyna).
- findings:
  - `[low]` `[patch]` Blind 1 + Edge 1: `ListChecksWithSelfTest` czyta `StandardOutput.ReadToEnd()` przed `WaitForExit(120 s)`, więc limit nigdy nie zadziała — realne w kodzie, ale tylko gdy runner `-List` zawiesi się; poprawka: `ReadToEndAsync` i odczyt wyniku po `WaitForExit` (commit `937bd48`).
  - `[low]` `[patch]` Blind 6: asercja `'NODESKTOP'` w przypadku `no-nodesktop-line` łapie też tekst powodu, więc nie odróżnia powodu od linii — poprawka: asercja na pełny powód `no line "NODESKTOP excluded=<n>" in the log` (commit `937bd48`).
  - `[low]` `[reject]` Blind 2: `desktopExcluded` liczy zadeklarowane przypadki i sumuje dwie edycje — to decyzja planu (Design Notes: suma z obu edycji, liczba z linii checku); nazwa pola w `CHECKS` jest opisana w pomocy.
  - `[low]` `[reject]` Blind 3 + Edge 6: `nodesktop-cases-named` sprawdza tekst `-Name '<nazwa>'`, nie położenie w bloku — plan każe tekst albo AST; położenie w bloku dowodzi AC 3 (brak linii `PASS|FAIL` nazw pulpitu przy `-NoDesktop`, sprawdzone w obu edycjach); poprawka wymagałaby parsera AST.
  - `[low]` `[reject]` Blind 4: brak przypadku `-SelfTest` dla brakującego hosta — plan ustala 17 przypadków; ścieżka to kilka linii z `HostError`; dodatkowy przypadek wymagałby tabeli zamiennej hostów (nowa powierzchnia).
  - `[low]` `[reject]` Blind 5 + Edge 4: `PSModulePath` pusty, gdy Machine i User puste — nierealne na Windows (Machine zawsze ma wartość); ten sam kod ma `run-all-check-selftests.ps1` (DW-182).
  - `[low]` `[reject]` Blind 7: kopia wyboru hostów — decyzja planu (skopiować, nie importować; `run-all-check-selftests.ps1` bez zmian).
  - `[low]` `[reject]` Blind 8: dwa miejsca parsują tabelę, `LiveOnly` stała, tylko `TopDirectoryOnly`, brak `pwsh` = porażka — wszystko to decyzje planu (zbiór plików bez podfolderów, `LiveOnly` w teście, brak `pwsh` to porażka z powodem).
  - `[low]` `[reject]` Blind 9: DW-409 bez polecenia odtworzenia — wpis podaje port, flagi i wynik `/json/list`; zielona bramka nie ukrywa czerwieni, bo wpis mówi, że bramka biegnie z `-NoDesktop`.
  - `[low]` `[reject]` Blind 10: brak czasów w diffie — czasy są w `## Verification` tego planu, nie w diffie.
  - `[low]` `[reject]` Edge 2: `NODESKTOP excluded=0` przechodzi — liczba to długość `$desktopCases`; pusta lista wywala `nodesktop-cases-named` (`Count -gt 0`).
  - `[false]` `[reject]` Edge 3: stary log w użytym ponownie `-LogDir` — `Merge-StepLog` zawsze nadpisuje `<LogName>.log` (też pustym tekstem, gdy proces nie wystartował), więc stary log nie przeżyje kroku.
  - `[false]` `[reject]` Edge 5: podwójny wpis w tabeli — test `The_pure_check_table_has_the_seven_checks_in_their_order…` wymaga dokładnie siedmiu nazw w kolejności, więc duplikat go wywala.
  - `[medium]` `[defer]` Verification-gap 1: żaden test automatyczny nie uruchamia `run-gates.ps1 -SelfTest`; zachowanie bramki (tabela, suma, FAIL bez linii) trzyma tylko ręczny bieg `-SelfTest` — to stan od 2.4 (komentarz klasy `RunGatesScriptTests`: "zachowanie dowodzi `-SelfTest`"), nie skutek tej zmiany; zostaje do decyzji Epic Leada (zob. `deferred` we froncie).
  - `[low]` `[reject]` Intent-alignment (opis, 1 wiersz): odczyty R1-R4; dyff realizuje wszystkie cztery; rozbieżności to znane decyzje planu: `desktopExcluded=30` ze stuba (liczba z prawdziwego skryptu jest w biegu `2.6-dev-test-1`), inwentarz "dokładnie jeden zbiór" jest w Boundaries planu, a test z plikiem próbnym biegł ręcznie (AC 4).

## Design Notes

Dlaczego osobna linia `CHECKS`, a nie liczba w `DOTNET`: `desktopExcluded` w `DOTNET` to liczba testów xUnit z listy platformy (110); dodanie do niej przypadków PowerShell mieszałoby dwie jednostki i psuło porównanie z 2.4/2.5. `CHECKS` mówi wprost, ile biegów czystych testów było, ile padło i ile przypadków pulpitu nie biegło.

Dlaczego suma z obu edycji (30, nie 15): bramka liczy przypadki, które nie biegły w tym biegu bramki; każda edycja to osobny bieg tych 15 przypadków. Liczba bierze się z linii checku, nie z tekstu bramki, więc nowy przypadek pulpitu w `$desktopCases` zmienia ją sam.

Dlaczego `pwsh … -List` w teście L4: ticket każe sprawdzać `[switch]$SelfTest` przez AST, a `MediaStation.Core.Tests` nie ma parsera PowerShell. Runner ma tę regułę (pilnuje jej `selftest-runner-discovery`) i to on wybiera checki kroku `selftests`, więc test i bramka używają jednej reguły. Sam tekst łapie komentarz (26 zamiast 25).

Dlaczego `fetch-interceptor-live` jest w `-NoDesktop`: decyzja briefu (2026-12-03 (auto)); przypadek startuje przeglądarkę, a bramka ma być bez Edge do L3 (`Invoke-EdgeStep`). Zwykły bieg (L5) zostaje jak dziś, także czerwony, do naprawy z wpisu DW.

Decyzje (2026-12-03 (auto), Plan 2.6): linia `CHECKS runs=… failed=… desktopExcluded=…`; suma z obu edycji; nazwy kroków `<check> [5.1|7]` jak w runnerze; tabela bez `.ps1`; zbiór self-testów z `-List` runnera; `LiveOnly` w teście L4; brak naprawy filtra CDP (wpis DW); `selftest-runner-output-dir` bez sprawdzania folderu tymczasowego bez `-OutputDir` (wspólny `%TEMP%` z innymi sesjami daje wyścig).

Kształt raportu (przykład, końcówka):

```text
PASS selftests 427.4 s
PASS check-checks-module [5.1] 60.0 s
PASS check-checks-module [7] 45.0 s
...
PASS check-log-append [7] 12.0 s
DOTNET passed=5813 failed=0 skipped=0 desktopExcluded=110
CHECKS runs=14 failed=0 desktopExcluded=30
GATE PASS
```

## Verification

**Commands:**
- `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` -- expected: exit 0, 17 × `PASS selftest`, `SELFTEST PASS (17 cases)`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` -- expected: to samo w Windows PowerShell 5.1.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` -- expected: jak AC 3.
- `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~CheckInventoryTests|FullyQualifiedName~RunGatesScriptTests"` -- expected: exit 0; potem dowód czerwieni z AC 4 i `git status --porcelain` bez `check-zz-probe`.
- Polecenie AST `single-source` z planu 2.4 (`## Verification`, czwarta pozycja; przez plik skryptu jak w 2.5) na `tools/run-gates.ps1` -- expected: `defs=<n> moved=79` i nic więcej, exit 0 (`$moved` bez zmian).
- Inwentarz `LiveOnly` (z Bash w repo): `ls tools/check-*.ps1 | xargs -n1 basename | sed 's/\.ps1$//' | sort > all.txt; pwsh -NoProfile -File tools/run-all-check-selftests.ps1 -List | tr -d '\r' | sort > st.txt; comm -23 all.txt st.txt` oraz `grep -L -E '\[switch\]\s*\$SelfTest' tools/check-*.ps1` -- expected: 10 nazw = 7 czystych + `check-browserhost-action`, `check-browserhost-reload`, `check-netflix-playback`; `grep -L` daje 9 (bez `check-checks-module`, który ma ten tekst w komentarzu).
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.6 *> <log z briefu etapu, np. %TEMP%\mediastation-briefs\2.6-dev-test-<k>.log>` (raz; to jest pełny bieg `dotnet test --filter "Category!=Desktop"` etapu i jedyny bieg self-testów) -- expected: jak AC 2. Zapisać polecenie, exit, commit, liczby, czasy kroków czystych testów, ścieżkę logu i `-LogDir`; każdy czerwony test lub check nazwać z wpisem DW.

**Live (not-applicable: live checks off):**
- `tools/check-checks-module.ps1` bez `-NoDesktop` (okno WinForms, zrzut ekranu, Edge na porcie 9228; dziś czerwony `fetch-interceptor-live`, wpis DW) -- `not-applicable`, powód `live checks off`; biegnie w L5 i w `merge_checks` do ticketu 7.
- Żywe `tools/check-*` (w tym `LiveOnly`) i testy `Category=Desktop` -- `not-applicable`, powód `live checks off`.

**Rekord poleceń (Dev 2.6, 2026-12-03, ALDER).** Commity: `7276dcb0237b7fc3d941c78bcb23faa73936fd4b` (implementacja), `937bd48416194a234a14778f7b1683004c8abf4c` (poprawki po przeglądzie). Logi w `%TEMP%\mediastation-briefs\`.

| Polecenie | Commit | Exit | Wynik |
|---|---|---|---|
| `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` | `7276dcb`, po poprawkach `937bd48` | 0, 0 | 17 × `PASS selftest`, `SELFTEST PASS (17 cases)` (`2.6-dev-selftest-7.log`, `2.6-dev-selftest-after.log`) |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` | `7276dcb`, po poprawkach `937bd48` | 0, 0 | to samo (`2.6-dev-selftest-51.log`) |
| `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` | `7276dcb` | 0 | 154 × `PASS`, 15 × `SKIP … -NoDesktop`, `NODESKTOP excluded=15`, `PASS nodesktop-cases-named`, `PASS selftest-runner-output-dir`, bez `PASS|FAIL` nazw pulpitu (`2.6-dev-ccm-7.log`) |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` | `7276dcb` | 0 | 15 × `SKIP`, `NODESKTOP excluded=15`, `All module cases passed.` (`2.6-dev-ccm-51.log`) |
| `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~CheckInventoryTests\|FullyQualifiedName~RunGatesScriptTests"` | `7276dcb`, po poprawkach `937bd48` | 0, 0 | 16 z 16 zielone |
| ten sam filtr z `tools/check-zz-probe.ps1` (`param([string]$X)`, bez commitu) | `7276dcb` | ≠ 0 | test drzewa czerwony z komunikatem o `check-zz-probe.ps1`; po usunięciu pliku zielony; `git status --porcelain` bez `check-zz-probe` |
| AST `single-source` (plik skryptu `2.6-dev-ast.ps1`, parametry: `tools/run-gates.ps1`, `tools/check-checks-module.ps1`) | `7276dcb` | 0 | `defs=20 moved=79`, nic więcej (na `check-checks-module.ps1`: `defs=25 moved=79`, nic więcej) |
| inwentarz `LiveOnly` (`comm -23`, `grep -L`) | `7276dcb` | 0 | 10 nazw = 7 czystych + `check-browserhost-action`, `check-browserhost-reload`, `check-netflix-playback`; `grep -L` = 9 |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.6` (jedyny pełny bieg, w nim `dotnet test MediaStation.slnx --filter "Category!=Desktop"` i `selftests`) | `7276dcb` | 0 | `GATE PASS`; log `%TEMP%\mediastation-briefs\2.6-dev-test-1.log`; `-LogDir` = `%TEMP%\mediastation-briefs\2.6-gate\` |

Pełny bieg: `PASS` dla 7 kroków (`dotnet-test` 98,4 s, `dotnet-list-desktop` 1,4 s, `npm-ci` 2,4 s, `npm-contracts` 3,6 s, `npm-typecheck` 2,2 s, `npm-test` 17,1 s, `selftests` 427,4 s) i dla 14 kroków czystych testów; `DOTNET passed=5821 failed=0 skipped=0 desktopExcluded=110`; `CHECKS runs=14 failed=0 desktopExcluded=30`; `GATE PASS`. Czerwonych testów: brak. `<LogDir>\check-checks-module-7.log`: 15 × `SKIP … -NoDesktop`, `NODESKTOP excluded=15`, `PASS selftest-runner-output-dir`, `PASS nodesktop-cases-named`.

Czasy kroków czystych testów (s, 5.1 / 7): `check-checks-module` 37,8 / 34,4; `check-run-entries` 15,5 / 14,5; `check-dpad-verdict` 3,1 / 3,1; `check-watch-keys-prompt` 114,5 / 110,6; `check-dpad-title-steps` 5,7 / 5,6; `check-dpad-login-step` 6,9 / 7,0; `check-log-append` 4,8 / 3,1. Razem ok. 367 s, razem z `selftests` i `dotnet-test` całość ok. 15 min.

Po poprawkach przeglądu (`937bd48`, zmiana testu `CheckInventoryTests` i jednej asercji przypadku `no-nodesktop-line`) powtórzone: oba `-SelfTest` i dwie klasy testów (wiersze wyżej). Pełny bieg bramki nie był powtarzany: poprawki nie zmieniają logiki bramki ani `check-checks-module.ps1`.

Znana czerwień: `fetch-interceptor-live` w zwykłym biegu `check-checks-module.ps1` (DW-409); bramka biegnie z `-NoDesktop`, więc go nie dotyka.

**Live (not-applicable: live checks off)** — wynik: `tools/check-checks-module.ps1` bez `-NoDesktop` — `not-applicable`, powód `live checks off`; żywe `tools/check-*` (w tym `LiveOnly`) i testy `Category=Desktop` — `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: built (Dev 2.6, 2026-12-03, ran on ALDER (B760 Pro RS/D4, `ALDER`); route `full` pinned; przegląd `thorough`, jedna runda). Baza `2c1b4b69146622625eb3a9f554db266e5d44cea5` jest przodkiem HEAD (`git merge-base --is-ancestor`, exit 0).

- Zmiana: bramka uruchamia siedem czystych checków w 5.1 i w 7 (14 kroków), `check-checks-module.ps1` ma `-NoDesktop` (15 przypadków pulpitu pominięte, liczba w linii `NODESKTOP`), linia `CHECKS` w raporcie, nowy test inwentarza `tools/check-*.ps1`, przypadek `selftest-runner-output-dir`, wpis DW-409. Pliki: `tools/run-gates.ps1`, `tools/check-checks-module.ps1`, `tests/MediaStation.Core.Tests/CheckInventoryTests.cs` (nowy), `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs`, `_bmad-output/initiative-mediastation-mvp/deferred-work.md`, ten plan.
- Przegląd: 17 ustalień (Blind 10, Edge 6, Verification-gap 1): poprawki 2 przyczyny (3 ustalenia: limit czasu testu inwentarza, asercja `no-nodesktop-line`), odroczone 1 (średnie, brak testu automatycznego dla `run-gates.ps1 -SelfTest`; pole `deferred`), odrzucone 13 z powodami w `## Review Triage Log`.
- `followup_review_recommended: false` (poprawki: 0 × high, 0 × medium).
- Weryfikacja: rekord w `## Verification`; pełny bieg `GATE PASS`, 0 czerwonych testów, `.NET` 5821 zielonych.
- Ryzyka resztkowe: bramka rośnie z ok. 9 do ok. 15 min (decyzja Ticket Leada); zwykły bieg `check-checks-module.ps1` zostaje czerwony na `fetch-interceptor-live` do naprawy z DW-409; logika bramki ma tylko ręczny `-SelfTest` (odroczone).

### Notatki planowania (Plan 2.6)

Status planu: ready-for-dev (Plan 2.6, 2026-12-03, ran on ALDER).

- Bez zmian kodu. Bez pełnego biegu testów, więc bez logów `2.6-plan-test-<k>.log` i bez czerwonych testów do zapisania.
- Biegi tej sesji: `run-all-check-selftests.ps1 -List` (25, exit 0); sześć czystych checków w obu edycjach (12 × exit 0, Code Map); sonda Edge `--headless=new` na porcie 9228 na świeżym profilu (przyczyna czerwieni `fetch-interceptor-live`, Code Map; procesy sondy zatrzymane, `left: 0`). `check-checks-module.ps1` nie był uruchamiany (okno WinForms). Pliki: `%TEMP%\mediastation-briefs\2.6-plan-probe\`.
- `warnings: [multiple-goals]`: test `-OutputDir` runnera (odroczenie 2.5) i wpis DW dla filtra CDP to cele z briefu obok ticketu; zostają tu, bo ten sam plik `check-checks-module.ps1`.
- Render skilla: pierwszy `render_skill.py` dał `[WinError 5]` przy publish rename; powtórzony przez `tools/render-skill-retry.py` (AGENTS.md).
- Decyzje `(auto)`: w Design Notes.
