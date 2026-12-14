---
title: 'check-checks-module.ps1 -DesktopOnly: bieg samych przypadków pulpitu (źródło wyniku L5)'
type: feature
ticket: '14'
created: '2026-12-14'
status: built
baseline_revision: '0b0602c96fd29d7475dc320e673c2a09493f6e7a'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** AD-22 („Żywy bieg epiki”) każe ocenić pozycję mapy `desktop:check-checks-module#<przypadek>` z linii `CASE` biegu samych przypadków pulpitu (`check-checks-module.ps1 -DesktopOnly`). Tego przełącznika nie ma: dziś przypadki pulpitu biegną tylko w pełnym biegu skryptu, razem z około 250 innymi przypadkami, a `-NoDesktop` (bramka) je pomija.

**Approach:** Przypadki pulpitu przechodzą bez zmiany treści do jednej funkcji `Invoke-DesktopCases`. Blok główny woła ją w gałęzi, którą `-NoDesktop` omija; nowa gałąź `if ($DesktopOnly)` na początku skryptu woła tylko ją, drukuje licznik i kończy skrypt. Reguła AST `Get-NoDesktopBranchProblems` dostaje część o `-DesktopOnly`; kombinacje z `-NoDesktop` i `-EdgeOnly` są odmówione jedną linią, a przypadki bramki sprawdzają odmowy w procesie potomnym, który kończy się przed pierwszym oknem.

## Boundaries & Constraints

**Always:**
- Pliki zmiany: `tools/check-checks-module.ps1`, `tools/coverage-map.schema.md`. Oba mają CRLF i ASCII: zostaw je tak (edycja przez PowerShell albo skrypt w pliku; po każdej edycji `git diff --stat` i sprawdzenie, że zmieniły się tylko twoje linie; AGENTS.md, „Known pitfalls”).
- Treść przypadków pulpitu (obliczenia, warunki `-Ok`, teksty `-Detail`) zostaje bez zmiany; zmienia się tylko miejsce i źródło zmiennych (`$temp` → parametr). Przypadki pulpitu biegną w pełnym biegu (bez przełączników) tak samo jak dziś: w tej samej kolejności względem innych przypadków, na tym samym `$evidenceDir`, `$evidenceJsonl` i tej samej liście `$found`.
- Literał `$desktopCases` zostaje jednym przypisaniem na poziomie głównym, w tej samej postaci (czyta go `tools/test-coverage-map.ps1`). `$deferredEdgeCases = @()` zostaje bez zmiany (czyta go `RunGatesScriptTests`).
- `-NoDesktop` bez zmiany semantyki: `CASE SKIP <przypadek>: -NoDesktop` dla każdej nazwy `$desktopCases`, potem `NODESKTOP excluded=<n>` i `DEFERRED excluded=0`.
- Odmowa `-DesktopOnly` z `-NoDesktop` albo `-EdgeOnly` stoi przed każdym `Import-Module` całego modułu, przed `Add-Type` i przed każdym przypadkiem: dziecko drukuje tylko linię `edition:` i jedną linię odmowy.
- Każdy nowy przypadek AST ma przypadek ujemny (zmiana wejścia daje czerwień po właściwej stronie).
- Testy nie piszą do prawdziwego `%LOCALAPPDATA%\MediaStation` i nie startują aplikacji (strażnik 5.10).

**Never:**
- Nie uruchamiaj `-DesktopOnly` bez innego przełącznika ani skryptu bez `-NoDesktop` (okno WinForms i zrzut ekranu): przypadki pulpitu z `-DesktopOnly` NIE biegną w buildzie ani w bramce. Wolno uruchomić tylko dziecko z `-DesktopOnly -NoDesktop`, `-DesktopOnly -EdgeOnly` i z trzema przełącznikami (odmowa przed pierwszym oknem).
- Nie zmieniaj przypadków 5.2, 5.5, 5.7, 5.10 (w tym `fetch-interceptor-live-lets-another-origin-through`) ani 7 przypadków Edge i ich reguł (`edge-cases-called`, `edge-cases-never-skip`, `edge-cases-list`).
- Nie wpisuj do testu liczby nazw `$desktopCases` ani wartości `NODESKTOP excluded=<n>` (zmieniają się z `master`).
- Nie dodawaj `$Steps` ani przypisania `$Steps` w kodzie (`Get-StepsLiteral`, `runner-gate-wiring`); nie dodawaj `Test-UnderRunner` do tego skryptu; nie dodawaj powodu do `$script:StepReasons`.
- Nie zmieniaj `tools/run-gates.ps1`, `tools/coverage-map.json` (pole `run` 8 pozycji `desktop:check-checks-module#…` zostaje `tools/check-checks-module.ps1`), `tools/live-run.ps1`, `tools/live-run/*`, `AGENTS.md`. Bez nowego kroku bramki.
- Nie dodawaj przypadku pulpitu (nowej nazwy w `$desktopCases`): nowa nazwa wymaga pozycji mapy.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Bieg samych przypadków pulpitu (L5, poza buildem) | `-DesktopOnly` na pulpicie | linia `edition:`, linie `CASE` tylko nazw z `$desktopCases` (przez `Report`/`Write-CaseResult`), linia `DESKTOPONLY cases=<n>` (n = długość `$desktopCases`), potem `All module cases passed.` i kod 0 albo `FAILED: <k> problem(s)` i kod 1; żaden przypadek Edge, AST ani inny | wyjątek w przypadkach: jedna linia `FAILED: the desktop cases stopped: <komunikat>`, kod 1; folder tymczasowy usunięty w `finally` |
| Przypadek bez wyniku | `save-evidence-physical-pixels` bez zrzutu albo bez trybu ekranu z WMI | brak linii `CASE` tej nazwy (jak dziś w pełnym biegu); bez sztucznego `CASE FAIL` | ocenę braku robi skrypt biegu (wpis 15: `could-not-run`) |
| Odmowa z `-NoDesktop` | `-DesktopOnly -NoDesktop` | dokładnie dwie linie: `edition: …` i `FAILED: -DesktopOnly and -NoDesktop cannot be used together: <powód>`; kod 1; brak `CASE` | odmowa przed importem modułu i przed oknem |
| Odmowa z `-EdgeOnly` | `-DesktopOnly -EdgeOnly` | dwie linie: `edition: …` i `FAILED: -DesktopOnly and -EdgeOnly cannot be used together: <powód>`; kod 1; brak `CASE` | jak wyżej |
| Trzy przełączniki | `-DesktopOnly -NoDesktop -EdgeOnly` | dwie linie: `edition: …` i jedna linia `FAILED: -DesktopOnly and -NoDesktop …` (odmowa `-DesktopOnly` przed odmową `-EdgeOnly -NoDesktop`); kod 1; brak `CASE` | jak wyżej |
| Bramka | `-NoDesktop` w 5.1 i 7 | jak dziś plus nowe przypadki PASS; `NODESKTOP excluded=<n>` równe liczbie linii `CASE SKIP <przypadek>: -NoDesktop` | brak |
| Pełny bieg (poza buildem) | bez przełączników | przypadki pulpitu biegną z bloku głównego przez `Invoke-DesktopCases`; reszta bez zmiany | brak |
| Reguła AST, czysta | krótkie źródło: listy, `function Invoke-DesktopCases { Report -Name 'a' … }`, `if ($DesktopOnly) { Invoke-DesktopCases; exit 0 }` przed przypadkami, `if (-not $NoDesktop) { Invoke-DesktopCases }` | 0 problemów | brak |
| Reguła AST: przypadek pulpitu poza gałęzią `-DesktopOnly` | dodatkowe `Report -Name 'a'` poza `Invoke-DesktopCases` | problem z `"a"` | brak |
| Reguła AST: przypadek spoza listy w gałęzi | `Report -Name 'c'` w `Invoke-DesktopCases` | problem z `"c"` | brak |

</intent-contract>

## Code Map

Maszyna planu: ALDER (`ALDER`, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Baza `0b0602c9`. Numery linii to stan bazy, nie kontrakt.

- `tools/check-checks-module.ps1:1-203` -- pomoc. `.DESCRIPTION`: opis reguły `nodesktop-cases-in-branch`/`nodesktop-branch-rule` (158-162), akapit `-EdgeOnly` (166-172), akapit `-NoDesktop` (174-181); `.PARAMETER NoDesktop` (185), `.PARAMETER EdgeOnly` (195), przykłady (189-202).
- `tools/check-checks-module.ps1:204` -- `param([switch]$NoDesktop, [switch]$EdgeOnly)`.
- `tools/check-checks-module.ps1:215-234` -- `Import-Module … -Function Write-CaseResult`, `$caseLedger`, listy `$desktopCases` (8 nazw na bazie: `save-evidence-record`, `-passthru`, `-physical-pixels`, `-on-problem`, `-window`, `-window-gone`, `window-class-own-window`, `window-class-zero`), `$deferredEdgeCases = @()`, `$edgeHeadlessCases`. Bez zmiany.
- `tools/check-checks-module.ps1:238-242` -- `Report` (przez `Write-CaseResult` z `$caseLedger`, `$script:failures++`). Wzór dla CASE.
- `tools/check-checks-module.ps1:270-379` -- `Get-NoDesktopCondition`, `Test-InNoDesktopBranch`, `Get-ConstantStringList`, `Get-NoDesktopBranchProblems`. Tu rozszerzenie reguły; `Test-InNoDesktopBranch` użyj ponownie dla wywołania `Invoke-DesktopCases` w bloku głównym.
- `tools/check-checks-module.ps1:426-515` -- `Invoke-EdgeHeadlessCases` (wzór funkcji przypadków wołanej z dwóch miejsc). Nowa funkcja `Invoke-DesktopCases` stoi zaraz po niej, przed linią `edition:` (516).
- `tools/check-checks-module.ps1:516-531` -- linia `edition:`, odmowa `-EdgeOnly -NoDesktop` (518-521), gałąź `if ($EdgeOnly)` (522-528, wzór gałęzi: import, wywołanie, werdykt, `exit`), pętla SKIP `-NoDesktop` (529-531). Odmowa `-DesktopOnly` i gałąź `if ($DesktopOnly)` idą między 516 a 518.
- `tools/check-checks-module.ps1:533-537` -- przypadek `nodesktop-cases-in-branch` (reguła na własnym AST). Zostaje; czyta teraz rozszerzoną regułę.
- `tools/check-checks-module.ps1:586-687` -- `Get-EdgeCallProblems`, jego próby i kopie własnego źródła w pamięci (669-686): wzór dla kopii własnego źródła z jedną mutacją (`ParseInput` na tekście pliku, plik na dysku bez zmiany). `Get-EdgeCallProblems` czyta tylko wywołania `Invoke-EdgeHeadlessCases`: gałąź `-DesktopOnly` go nie woła, więc reguła zostaje zielona.
- `tools/check-checks-module.ps1:689-721` -- `$branchProbes` przypadku `nodesktop-branch-rule` (14 prób). Do przepisania i rozszerzenia.
- `tools/check-checks-module.ps1:1294-1298`, `3479-3483` -- `$temp` i `try/finally` bloku głównego (sprzątanie `$temp`).
- `tools/check-checks-module.ps1:1862-1917` -- blok przypadków pulpitu. Linie 1864-1868 (`$evidenceDir`, `$evidenceJsonl`, `$found`, `Set-CheckContext … -OnProblem … -Foreground …`) ZOSTAJĄ w bloku głównym: biegną też z `-NoDesktop`, a linia 2083 (`Set-CheckContext -EvidenceJsonl $evidenceJsonl`) czyta `$evidenceJsonl`. Ciało `if (-not $NoDesktop) { … }` (1870-1916) idzie do `Invoke-DesktopCases`; jedyna zmienna spoza bloku poza `$evidenceDir`, `$evidenceJsonl`, `$found` to `$temp` (1892). Po bloku nikt nie woła `Save-Evidence`, więc kontekst (`-Geometry`) po funkcji nie ma znaczenia.
- `tools/check-checks-module.ps1:2819-2828` -- przypadek `edge-only-refuses-nodesktop` (dziecko tej edycji: `(Get-Process -Id $PID).Path -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath …`, `$ErrorActionPreference = 'Continue'`, `2>&1`). Wzór dla trzech przypadków odmowy; idą zaraz po nim.
- `tools/check-checks-module.ps1:3499-3505` -- `Get-StepsLiteral` (szuka przypisania `$Steps` na poziomie głównym). `3862-3937` -- `runner-gate-wiring` (wybiera `tools/check-*.ps1` z literałem `$Steps`; ten skrypt go nie ma i nie dostanie, więc reguła go nie czyta; przełącznik jej nie dotyczy).
- `tools/check-checks-module.ps1:4218-4225` -- linie `NODESKTOP`/`DEFERRED` i werdykt. Bez zmiany.
- `tools/coverage-map.schema.md:91-99` -- sekcja „Desktop cases of a check”; zdanie 98 mówi, że `-DesktopOnly` to praca epiki.
- Tylko do odczytu: `tools/test-coverage-map.ps1:48` (czyta `$desktopCases` z AST), `tools/run-gates.ps1:222` (tabela czystych checków: `-NoDesktop`), `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs:260,369-380`, `tools/live-run.ps1:44,1159` i `tools/live-run/idle.ps1:21` (komentarze o „przypadku pulpitu wpisu 14” dla haka LL; patrz Design Notes, D6).

Stan bazy do zapisu (z handoffu 6.13, bramka na `a9fb3537`, przodek bazy): `MAP covered=33 live-only=252 gap=0`; `RUNNER check passed=1824 failed=0 skipped=16`; `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`; czas bramki ok. 1200-1340 s na ALDER.

## Tasks & Acceptance

**Execution:**
- [x] `tools/check-checks-module.ps1` -- `param([switch]$NoDesktop, [switch]$EdgeOnly, [switch]$DesktopOnly)`; pomoc: akapit `-DesktopOnly` w `.DESCRIPTION` (co biegnie, linia `DESKTOPONLY cases=<n>`, odmowy, „nie biegnie w bramce; źródło wyniku L5, AD-22”), `.PARAMETER DesktopOnly`, `.EXAMPLE`; w akapicie `-NoDesktop` zdanie, że `-DesktopOnly` jest jego odwrotnością; opis reguły (158-162) z częścią D1-D4 i nowe przypadki na liście. -- pomoc skryptu opisuje przełącznik (ticket).
- [x] `tools/check-checks-module.ps1` -- funkcja `Invoke-DesktopCases` (parametry `[string]$Root`, `[string]$EvidenceDir`, `[string]$EvidenceJsonl`, `[System.Collections.Generic.List[string]]$Found`) zaraz po `Invoke-EdgeHeadlessCases`; ciało = linie 1870-1916 bez zmiany treści, `$temp` → `$Root`. W bloku głównym zamiast nich `if (-not $NoDesktop) { Invoke-DesktopCases -Root $temp -EvidenceDir $evidenceDir -EvidenceJsonl $evidenceJsonl -Found $found }`; linie 1864-1868 zostają. -- jedno miejsce przypadków dla obu biegów.
- [x] `tools/check-checks-module.ps1` -- po linii `edition:`, przed odmową `-EdgeOnly -NoDesktop`: odmowa `if ($DesktopOnly -and ($NoDesktop -or $EdgeOnly))` (z `-NoDesktop` jego linia, inaczej linia `-EdgeOnly`; jedna linia, `exit 1`), potem gałąź `if ($DesktopOnly) { … }` (jedna klauzula, bez `else`): import całego modułu, folder tymczasowy w `%TEMP%` (jak `$temp`), `$evidenceDir`, `$evidenceJsonl`, `$found` i `Set-CheckContext` jak w liniach 1864-1868, `try { Invoke-DesktopCases … } catch { Write-Host "FAILED: the desktop cases stopped: …"; $stopped = $true } finally { usuń folder }`, linia `DESKTOPONLY cases=<n>` (`$desktopCases.Count`), werdykt jak w gałęzi `-EdgeOnly`, ostatnia instrukcja `exit`. Bez `Report`, `Write-CaseResult` i `Invoke-EdgeHeadlessCases` w gałęzi. -- przełącznik i odmowy (ticket).
- [x] `tools/check-checks-module.ps1` -- `Get-NoDesktopBranchProblems`: dotychczasowe reguły list zostają; dla `$deferredEdgeCases` reguła gałęzi `-NoDesktop` bez zmiany; dla `$desktopCases` reguły D1-D4 z Design Notes zastępują „wywołanie `Report` w gałęzi `-NoDesktop`”. Teksty problemów cytują nazwę przypadku w cudzysłowie (`"a"`), `Invoke-DesktopCases` albo `$DesktopOnly`. -- reguła AST rozszerza `Get-NoDesktopBranchProblems` (ticket).
- [x] `tools/check-checks-module.ps1` -- `$branchProbes` (`nodesktop-branch-rule`): przepisz 14 prób na bazę z D5 tak, by każda zachowała swój sens (gałęzie `-not`, `!`, `elseif`, `else` dotyczą teraz wywołania `Invoke-DesktopCases` i wywołań `Report` listy `b`), i dodaj próby z D5. Kopie własnego źródła w pamięci (wzór 669-686), nowy przypadek `desktop-only-own-source-mutations`: (M1) usunięte `exit` gałęzi `-DesktopOnly`; (M2) wywołanie główne `Invoke-DesktopCases` wyjęte z `if (-not $NoDesktop)`; (M3) wywołanie w gałęzi `-DesktopOnly` usunięte; każda kopia daje co najmniej jeden problem z oczekiwanym słowem. -- przypadki ujemne reguły.
- [x] `tools/check-checks-module.ps1` -- reguła `Get-DesktopFunctionVariableProblems` (D7) i dwa przypadki: `desktop-cases-function-variables` (prawdziwa funkcja: 0 problemów) i `desktop-cases-function-variables-rule` (krótkie źródła: funkcja, która czyta `$temp`, daje problem z `$temp`; funkcja z parametrem, przypisaniem, `$_`, `$PID` i parametrem bloku skryptu daje 0). -- przeniesionego kodu build nie uruchomi; reguła łapie zmienną spoza funkcji.
- [x] `tools/check-checks-module.ps1` -- zaraz po `edge-only-refuses-nodesktop` trzy przypadki dziecka tej edycji: `desktop-only-refuses-nodesktop`, `desktop-only-refuses-edgeonly`, `desktop-only-refuses-three-switches`. Każdy: kod 1, zero linii `CASE *`, dokładnie dwie linie wyjścia (pierwsza `edition: *`, druga z odpowiednim prefiksem `FAILED: -DesktopOnly and -NoDesktop cannot be used together*` albo `… and -EdgeOnly …`). -- odmowy w dziecku, które kończy się przed pierwszym oknem (ticket).
- [x] `tools/coverage-map.schema.md` -- sekcja „Desktop cases of a check”: zdanie 98 zastąp opisem `-DesktopOnly` (biegną tylko przypadki `$desktopCases`, linie `CASE` są źródłem wyniku pozycji `desktop:check-checks-module#<przypadek>` w żywym biegu, AD-22; z `-NoDesktop` albo `-EdgeOnly` odmowa; `run` tych pozycji to dziś `tools/check-checks-module.ps1`, a bieg L5 z `-DesktopOnly` należy do skryptu biegu, wpis 15; zmiana `run` nie zmienia `id`). -- opis w schemacie (ticket).
- [x] Weryfikacja -- komendy z `## Verification`, raz każda; zapis w planie (komenda, kod, commit, log, nazwy czerwonych testów). -- wspólny `verify` epiki.

**Acceptance Criteria:**
- Given gałąź z tą zmianą, when bramka biegnie (`tools/run-gates.ps1`), then ostatnia linia to `GATE PASS`, `MAP … gap=0` z `covered` nie mniejszym niż 33, a `CHECKS … desktopExcluded=<d> deferred=0` ma `d` równe podwojonej liczbie nazw `$desktopCases` z pliku.
- Given `check-checks-module.ps1 -NoDesktop` w PowerShell 5.1 i 7, when skrypt kończy się, then kod 0, `nodesktop-cases-in-branch`, `nodesktop-branch-rule`, `desktop-only-own-source-mutations`, `desktop-cases-function-variables`, `desktop-cases-function-variables-rule`, trzy `desktop-only-refuses-*` i `edge-cases-called` mają `CASE PASS`, a liczba linii `CASE SKIP <przypadek>: -NoDesktop` równa się `<n>` z `NODESKTOP excluded=<n>`.
- Given kopia skryptu w pamięci, w której wywołanie przypadku pulpitu stoi poza `Invoke-DesktopCases` albo `Invoke-DesktopCases` woła przypadek spoza `$desktopCases`, when reguła czyta jej AST, then zgłasza problem z nazwą przypadku (próby `nodesktop-branch-rule`).
- Given wyjście bramki, when szukasz linii `DESKTOPONLY` albo `info: screenshot`, then nie ma żadnej (przypadki pulpitu nie biegły w buildzie).

## Implementation Notes

Etap dev 6.14, attempt 1, 2026-12-14, ALDER (`ALDER`, płyta `B760 Pro RS/D4`), baza `0b0602c96fd29d7475dc320e673c2a09493f6e7a` (merge-base: exit 0).

- Pliki: `tools/check-checks-module.ps1`, `tools/coverage-map.schema.md` (oba ASCII, CRLF; sprawdzone przez `file` i `git diff --stat`).
- `Invoke-DesktopCases` (parametry `-Root`, `-EvidenceDir`, `-EvidenceJsonl`, `-Found`) stoi zaraz po `Invoke-EdgeHeadlessCases`. Ciało to przeniesiony bez zmiany treści blok przypadków pulpitu (wcięcie mniejsze o 4 spacje; `$temp` → `$Root` w jednym miejscu). Blok główny woła je w `if (-not $NoDesktop)`; linie `$evidenceDir`, `$evidenceJsonl`, `$found` i `Set-CheckContext` zostają w bloku głównym (czyta je dalszy kod).
- Odmowa `-DesktopOnly` z `-NoDesktop` albo `-EdgeOnly` stoi zaraz po linii `edition:`, przed odmową `-EdgeOnly -NoDesktop` i przed importem całego modułu. Import samej funkcji `Write-CaseResult` (linia 242) stoi wcześniej; opis mówi więc „przed całym modułem" (poprawka z przeglądu).
- Gałąź `if ($DesktopOnly)`: import modułu, folder tymczasowy jak `$temp`, `Set-CheckContext` jak w bloku głównym, `try`/`catch`/`finally`, `exit` jako ostatnia instrukcja. Zatrzymanie przypadków: jedna linia `FAILED: the desktop cases stopped: ...`, kod 1, bez linii `DESKTOPONLY`. Licznik `DESKTOPONLY cases=<n>` (n = długość `$desktopCases`) idzie przed werdykt.
- Reguła: `Get-NoDesktopBranchProblems` (D1, D2) + `Get-DesktopOnlyBranchProblems` (D3, D4 i argumenty wywołań) + `Get-DesktopFunctionVariableProblems` (D7); pomocnicze `Test-VariableNamed`, `Test-PlainSwitchCondition`, `Get-CallsOf`, `Get-ReportCallName`, `Test-InsideNode`. Nazwa `Report` czytana przez jeden helper (`Get-ReportCallName`) w dwóch miejscach.
- Przypadki: `nodesktop-branch-rule` (39 prób na bazie D5, w tym 14 przepisanych), `desktop-only-own-source-mutations` (4 kopie: bez `exit`, wywołanie główne bez `if`, bez wywołania w gałęzi, wywołanie główne bez `-Found`), `desktop-cases-function-variables` i `-rule`, `desktop-only-refuses-nodesktop`, `-edgeonly`, `-three-switches` (dziecko tej edycji przez `Get-OwnChildRun`, kontrakt dwóch linii w `Get-DesktopOnlyRefusalProblems`).
- Schemat: zdanie o `-DesktopOnly` w sekcji „Desktop cases of a check" zastąpione opisem przełącznika; `run` pozycji bez zmiany.
- Decyzje planu D6 (a)-(e) bez zmian. Przypadki pulpitu z `-DesktopOnly` NIE biegną w buildzie ani w bramce: żadna komenda tego etapu nie uruchomiła `-DesktopOnly` bez innego przełącznika ani skryptu bez `-NoDesktop`; jedyne dzieci to trzy odmowy (kończą się po linii `edition:`).
- Nie zmieniono: `tools/run-gates.ps1`, `tools/coverage-map.json`, `tools/live-run*`, `AGENTS.md`, przypadków 5.2, 5.5, 5.7, 5.10, 7 przypadków Edge. Brak `$Steps`, brak `Test-UnderRunner`, brak nowego powodu w `$script:StepReasons`, brak nowej nazwy w `$desktopCases`, `hitl` zostaje `false`.
- Strażnik 5.10: `foreground.lock` i `live-runs` w `%LOCALAPPDATA%\MediaStation` przed i po biegach `-NoDesktop`: oba `False`.
## Plan Change Log

## Review Triage Log

### 2026-12-14 — Review pass
- verdicts: 29 findings — high 0, medium 1, low 21, false 7, maybe-false 0 (routes: 7 patch, 22 reject)
- findings:
  - Blind Hunter:
    - `[low]` `[patch]` Próby `top-level-call` i `desktop-case-outside-function` mają to samo wejście — poprawka: druga próba zgłasza przypadek w innej funkcji (`function Other`).
    - `[low]` `[patch]` Opis i komentarze mówiły „przed załadowaniem modułu”, a import samej `Write-CaseResult` stoi wcześniej — poprawka: „przed załadowaniem całego modułu” w czterech miejscach.
    - `[low]` `[patch]` Po zatrzymaniu przypadków wychodziła linia `DESKTOPONLY` po linii `FAILED`, a macierz planu mówi „jedna linia” — poprawka: `if ($desktopOnlyStopped) { exit 1 }` stoi przed linią licznika; opis dopisuje „bez linii DESKTOPONLY”.
    - `[low]` `[reject]` Zielony bieg z mniejszą liczbą linii `CASE` niż `n` — decyzja planu D6 (d): brak linii ocenia skrypt biegu (wpis 15, `could-not-run`); sztuczny `CASE FAIL` jest wykluczony w intencji planu.
    - `[low]` `[reject]` Dziecko odmowy bez limitu czasu — gdyby odmowa zniknęła, reguła AST (D3, D4) i przypadki odmowy zgłaszają to w tym samym biegu; limit czasu dodaje parametr i gałąź; jak `edge-only-refuses-nodesktop` bez limitu.
    - `[low]` `[patch]` Luki prób reguły (`Write-CaseResult` w gałęzi, dwie gałęzie, warunek nie prosty, gałąź w `try`) — poprawka: cztery próby dopisane; uwaga o `EndBlock` w kopiach własnego źródła odrzucona (cały skrypt leży w `EndBlock`).
    - `[low]` `[reject]` Krótka lista zmiennych automatycznych i odczyt przed przypisaniem w `Get-DesktopFunctionVariableProblems` — fałszywy alarm (`$env:X`, `$PSScriptRoot`) kończy się głośną czerwienią z nazwą, to pożądane; zmiana ciała i tak zmienia listę. Odczyt przed przypisaniem: kod ciała nie zmienił się, a dodatkowa analiza kolejności to złożoność bez szkody opisanej w intencji.
    - `[low]` `[reject]` Powtórzone ustawienie kontekstu w gałęzi `-DesktopOnly` i w bloku głównym — plan (Code Map) każe zostawić linie bloku głównego; wspólny helper zmieniłby pliki poza planem.
    - `[low]` `[reject]` Gęsty opis i „wpis 15” bez ścieżki w schemacie — opis zgodny z planem; epika numeruje wpisy tickets.toml.
    - `[low]` `[reject]` Koszt trzech procesów potomnych i trzech parsowań — zmierzony: bieg `-NoDesktop` ok. 86 s (pwsh 7) i 103 s (5.1); czas bramki zapisany w weryfikacji; zmiana `AGENTS.md` jest poza zakresem tego ticketu.
  - Edge Case Hunter:
    - `[false]` `[reject]` Funkcja pomocnicza wołająca `Report` z nazwą przypadku pulpitu poza `Invoke-DesktopCases` — reguła D1 zgłasza każde takie wywołanie `Report` poza funkcją (próba `desktop-case-outside-function`).
    - `[low]` `[reject]` `$env:X`, `$PSScriptRoot`, `$args` w ciele funkcji dają fałszywą czerwień — jak wyżej: głośna czerwień z nazwą jest pożądana.
    - `[low]` `[reject]` Przypisanie po odczycie, w bloku skryptu, `[ref]`, `-OutVariable` — jak wyżej.
    - `[low]` `[patch]` Próba `lower-case`: przecinek wiąże mocniej niż `+`, trzy instrukcje zlały się w jeden wiersz — poprawka: nawiasy wokół pierwszego elementu.
    - `[low]` `[reject]` Wywołanie `& $name` omija `Get-CallsOf` — nie ma takiego wywołania; reguła czyta miejsce wywołań (opis reguły); obejście wymagałoby złej woli, nie błędu edycji.
    - `[low]` `[reject]` `Remove-Item` folderu tymczasowego może zawieść bez komunikatu — tak samo robi folder `$temp` bloku głównego i opis „usunięty w `finally`” dotyczy próby, nie gwarancji.
    - `[low]` `[reject]` `Import-Module` poza `try` w gałęzi — plan (zadanie 3) stawia import przed `try`; błąd importu to zatrzymanie z kodem różnym od 0 i komunikatem PowerShella.
    - `[low]` `[patch]` Kolejność linii po zatrzymaniu (`FAILED`, potem `DESKTOPONLY`) — ta sama poprawka co w Blind Hunter (3).
    - `[false]` `[reject]` Opis „przed załadowaniem modułu” — ta sama poprawka co w Blind Hunter (2); wiersz zapisany osobno, bo lens go zgłosił dwa razy (raz jako claim, confidence low).
  - Verification Gap Reviewer:
    - `[medium]` `[patch]` Argumenty obu wywołań `Invoke-DesktopCases` nie są sprawdzane przez żaden test: zła nazwa parametru wyszłaby dopiero w żywym biegu — poprawka: `Get-DesktopOnlyBranchProblems` porównuje nazwy parametrów wywołania z parametrami funkcji i wymaga zmiennej jako wartości; pięć prób (`calls-with-parameters`, `call-missing-parameter`, `call-extra-parameter`, `call-value-not-a-variable`, `call-positional-value`) i kopia własnego źródła `own-source-main-call-loses-a-parameter`.
    - `[low]` `[reject]` Brak testu ciała gałęzi `-DesktopOnly` (licznik, werdykt, sprzątanie) — to jest bieg okna i zrzutu; intencja mówi, że przypadki pulpitu nie biegną w buildzie; zakres zapisany w `## Verification` jako `not-applicable`.
    - `[low]` `[reject]` Odczyt przed przypisaniem w regule zmiennych — jak w Blind Hunter (7).
    - `[false]` `[reject]` Wyciek zmiennych bloku pulpitu do dalszego bloku głównego — lens sam sprawdził grepem: żadne późniejsze użycie nie zależy od zmiennych przeniesionego bloku (`$rows`, `$first`, `$handle` są przypisywane na nowo).
  - Intent Alignment Auditor (opis, bez poprawek):
    - `[false]` `[reject]` Reguła `Get-NoDesktopBranchProblems` „zmieniona, nie rozszerzona” — plan D1 określa tę zmianę dla `$desktopCases`; `$deferredEdgeCases` zostaje bez zmiany.
    - `[false]` `[reject]` Przeniesienie ok. 50 linii do funkcji nie jest w tekście ticketu — Approach planu (`Invoke-DesktopCases`) i intencja „gałąź, którą `-DesktopOnly` wybiera” wymagają jednego miejsca przypadków; reguła D7 pilnuje przeniesienia.
    - `[false]` `[reject]` „Liczniki” — plan D6 (e) wybiera linię `DESKTOPONLY cases=<n>`; intencja nie podaje formatu.
    - `[low]` `[reject]` Testy szersze niż Verify (1) — plan ma więcej niż trzy przypadki; dodatkowe przypadki to zakres planu, nie wada.
    - `[false]` `[reject]` Brak dowodu `-NoDesktop` zielony w obu edycjach — dowód jest w `## Verification` (bieg po zmianie, 2026-12-14, kod 0 w obu).
    - `[low]` `[reject]` `$failures` i `$desktopCases` przed gałęzią — oba stoją przed linią `edition:` (`$failures = 0` w linii 212, `$desktopCases` w linii 220); zgodność przeniesionego ciała pilnuje D7.
- patches applied: sześć grup (P1-P6) przez ten sam etap dev (brak osobnego podagenta); po poprawkach `check-checks-module.ps1 -NoDesktop` w pwsh 7 i 5.1: kod 0 w obu.
## Design Notes

Decyzje planu, 2026-12-14 (auto), Plan 6.14, ALDER:

**D1-D4 (reguła dla `$desktopCases`).** D1: każde wywołanie `Report -Name '<n>'` z nazwą z `$desktopCases` stoi w ciele funkcji `Invoke-DesktopCases`; ta funkcja ma dokładnie jedną definicję, na poziomie głównym. D2: każde wywołanie `Report` w `Invoke-DesktopCases` ma stałą nazwę z `$desktopCases` (nazwa spoza listy albo nazwa niestała to problem); funkcja nie woła `Invoke-EdgeHeadlessCases`. D3: `Invoke-DesktopCases` ma dokładnie dwa wywołania: jedno w gałęzi, którą `-NoDesktop` omija (`Test-InNoDesktopBranch`), poza definicją funkcji i blokiem skryptu; drugie w ciele (także w `try` w nim, ale nie w funkcji ani bloku skryptu) `if` na poziomie głównym bloku końcowego z jedną klauzulą, bez `else`, z warunkiem `$DesktopOnly` (prefiks `script:`/`global:`/`local:` dozwolony, nazwa bez wielkości liter, jak `Get-EdgeCallProblems`), którego ostatnia instrukcja to `exit` i który nie woła `Report`, `Write-CaseResult` ani `Invoke-EdgeHeadlessCases`. Inne wywołanie to problem. D4: ta gałąź stoi przed pierwszą instrukcją poziomu głównego (poza definicją funkcji), która zawiera wywołanie `Report`, `Write-CaseResult` albo `Invoke-EdgeHeadlessCases`. Razem D3 i D4 dają „biegnie tylko lista, a żaden inny przypadek”: reguła czyta miejsce wywołań, nie przepływ sterowania (jak `edge-cases-called`).

**D5 (próby).** Baza czystej próby:
```
$desktopCases = @('a'); $deferredEdgeCases = @('b')
function Invoke-DesktopCases { Report -Name 'a' -Ok $true }
if ($DesktopOnly) { Invoke-DesktopCases; exit 0 }
if (-not $NoDesktop) { Invoke-DesktopCases }
if ($NoDesktop) { } else { Report -Name 'b' -Ok $true }
```
Nowe próby (oczekiwane słowo w nawiasie): `desktop-case-outside-function` (`"a"`), `other-case-in-function` (`"c"`), `variable-name-in-function` (`Invoke-DesktopCases`), `no-desktop-only-branch` (`$DesktopOnly`), `desktop-only-without-exit` (`$DesktopOnly`), `desktop-only-with-else` (`$DesktopOnly`), `desktop-only-after-cases` (`$DesktopOnly`), `desktop-only-calls-report` (`$DesktopOnly`), `main-call-outside-nodesktop` (`Invoke-DesktopCases`), `main-call-in-nodesktop-body` (`Invoke-DesktopCases`), `no-main-call` (`Invoke-DesktopCases`), `call-in-other-function` (`Invoke-DesktopCases`), `two-definitions` (`Invoke-DesktopCases`); czyste: `scoped-desktop-only` (`$script:DesktopOnly`, `if (!$NoDesktop)`), `lower-case` (`invoke-desktopcases`, `$desktoponly`). Builder wybiera dokładne teksty problemów; próba sprawdza słowo.

**D6 (zakres, (auto)).** (a) `-DesktopOnly` nie dostaje odmowy `not-under-runner`: ticket jej nie chce, `Test-UnderRunner` drukuje linie `STEP` dla `$Steps`, a ten skrypt `$Steps` nie ma i mieć nie może (AD-22); reguła `runner-gate-wiring` czyta tylko pliki z literałem `$Steps`, więc zostaje zielona. Czy źródła L5 (`-DesktopOnly`, `dotnet test --filter "Category=Desktop"`) mają odmawiać poza skryptem biegu, to pytanie do Winstona (Open). (b) Pole `run` 8 pozycji `desktop:check-checks-module#…` w mapie zostaje: plan biegu (6.6) pomija pozycje `desktop:`, a ich bieg i ocenę robi wpis 15. (c) Komentarze `tools/live-run.ps1:44,1159` i `tools/live-run/idle.ps1:21` mówią, że prawdziwy bieg haka LL to „przypadek pulpitu wpisu 14”; opis wpisu 14 takiego przypadku nie ma, a nowa nazwa w `$desktopCases` wymaga pozycji mapy. Ten ticket go nie dodaje (Open dla Epic Leada). (d) Bez sztucznego `CASE FAIL … no result` dla przypadku bez wyniku: `save-evidence-physical-pixels` ma prawowitą drogę bez raportu (brak zrzutu, brak trybu ekranu), a brak linii ocenia wpis 15 jako `could-not-run`. (e) Linia licznika to `DESKTOPONLY cases=<n>` (odpowiednik `NODESKTOP excluded=<n>`); bramka jej nie czyta.

**D7 (zmienne funkcji).** `Get-DesktopFunctionVariableProblems -Ast`: każda zmienna, którą czyta ciało `Invoke-DesktopCases`, jest parametrem funkcji, parametrem bloku skryptu w niej (`param($Message)`, `param($Window)`), zmienną przypisaną w niej, albo zmienną automatyczną z krótkiej listy (`_`, `PSItem`, `PID`, `null`, `true`, `false`). Inna to problem z jej nazwą. Bez tego zła przeróbka (np. zostawione `$temp`) wyjdzie dopiero w żywym biegu, bo build przypadków pulpitu nie uruchamia.

## Verification

Maszyna: ALDER (`ALDER`, `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Każdą komendę zapisz z kodem wyjścia i commitem. Pełne wyjście każdego pełnego biegu testów zapisz do pliku z briefu etapu dev (wzór `%TEMP%\mediastation-briefs\6.14-dev-test-<k>.log`); ścieżkę i nazwę każdego czerwonego testu zapisz tutaj. Przypadki pulpitu z `-DesktopOnly` nie biegną w buildzie: żadna komenda poniżej nie uruchamia `-DesktopOnly` bez innego przełącznika ani skryptu bez `-NoDesktop`.

**Commands:**
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- expected: exit 0; nowe przypadki i `nodesktop-cases-in-branch`, `nodesktop-branch-rule`, `edge-cases-called` mają `CASE PASS`; liczba `CASE SKIP <przypadek>: -NoDesktop` = `<n>` z `NODESKTOP excluded=<n>`; `DEFERRED excluded=0`; brak linii `DESKTOPONLY` i `info: screenshot`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` -- expected: to samo w Windows PowerShell 5.1.
- `git diff --stat 0b0602c96fd29d7475dc320e673c2a09493f6e7a -- tools/` i `file tools/check-checks-module.ps1 tools/coverage-map.schema.md` -- expected: zmienione tylko dwa pliki; oba `ASCII text … with CRLF line terminators`.
- `Test-Path "$env:LOCALAPPDATA\MediaStation\pause-measure\foreground.lock"` i `Test-Path "$env:LOCALAPPDATA\MediaStation\live-runs"` przed testami i po bramce -- expected: wynik bez zmiany (strażnik 5.10).
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 6.14` w tle, limit 45 min lub więcej, czekaj na ostatnią linię w tej samej turze -- expected: `GATE PASS`; `DOTNET … failed=0 skipped=0` (`Category!=Desktop` w kroku bramki); `MAP covered=<a> live-only=<b> gap=0`, `a >= 33`; wszystkie linie `RUNNER` z `failed=0`; `CHECKS runs=14 failed=0 desktopExcluded=<d> deferred=0`, `d` = 2 × liczba nazw `$desktopCases`.

**Zapis biegu (etap dev 6.14, attempt 1, ALDER `B760 Pro RS/D4`, 2026-12-14):** przypadki pulpitu z `-DesktopOnly` NIE biegły w buildzie ani w bramce; żadna komenda nie uruchomiła `-DesktopOnly` bez innego przełącznika ani skryptu bez `-NoDesktop`.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- exit 0 (86 s), commit `f647ad31` (kod z tego commitu; bieg po poprawkach z przeglądu na drzewie równym commitowi). Log: `%TEMP%\mediastation-briefs\6.14-dev-nodesktop-pwsh.log`. `CASE PASS` dla `nodesktop-cases-in-branch`, `nodesktop-branch-rule`, `edge-cases-called`, `desktop-only-own-source-mutations`, `desktop-cases-function-variables`, `desktop-cases-function-variables-rule`, `desktop-only-refuses-nodesktop`, `-edgeonly`, `-three-switches`; 0 linii `CASE FAIL`; 8 linii `CASE SKIP <przypadek>: -NoDesktop` = `NODESKTOP excluded=8`; `DEFERRED excluded=0`; brak linii `DESKTOPONLY` i `info: screenshot`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` -- exit 0 (103 s), commit `f647ad31`. Log: `%TEMP%\mediastation-briefs\6.14-dev-nodesktop-ps51.log`. Te same przypadki `CASE PASS`, ten sam licznik.
- `git diff --stat 0b0602c96fd29d7475dc320e673c2a09493f6e7a -- tools/` -- tylko `tools/check-checks-module.ps1` i `tools/coverage-map.schema.md`; `file`: oba `ASCII text ... with CRLF line terminators`.
- `Test-Path foreground.lock` i `Test-Path live-runs` (`%LOCALAPPDATA%\MediaStation`) -- przed biegami: `False`, `False`; po bramce: `False`, `False`.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 6.14` (w tle, limit 60 min) -- exit 0, 1429 s, commit `f647ad31`. Log: `%TEMP%\mediastation-briefs\6.14-dev-gate.log`. Ostatnia linia `GATE PASS`; `DOTNET passed=6441 failed=0 skipped=0 desktopExcluded=110`; `RUNNER dotnet passed=3813`, `vitest passed=2476`, `vitest-edge passed=112`, `node passed=175`, `selftest passed=5334`, `check passed=1836 failed=0 skipped=16` (wszystkie `failed=0`); `MAP covered=33 live-only=252 gap=0`; `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0` (16 = 2 x 8 nazw `$desktopCases`); 0 linii `DESKTOPONLY` i `info: screenshot`. Czerwonych testów: brak. Bez wpisu `DW-NEW-6.14-<k>` (żaden czerwony krok z przyczyną z zewnątrz).
- Pełny bieg `dotnet test` i `npm test` osobno: nie biegły poza bramką (bramka je uruchamia: kroki `DOTNET`, `RUNNER`); plik `6.14-dev-test-<k>.log` zastępuje log bramki `6.14-dev-gate.log`.
**Live (not-applicable: live checks off):**
- `check-checks-module.ps1 -DesktopOnly` na pulpicie: linie `CASE` tylko nazw z `$desktopCases` (wszystkie `PASS`), `DESKTOPONLY cases=<n>`, kod 0, żaden przypadek Edge ani AST -- `not-applicable`, reason `live checks off` (verification stage off); biegnie w L5 przez skrypt biegu (wpisy 15-17).
- Pełny bieg `check-checks-module.ps1` bez przełączników: przypadki pulpitu z `Invoke-DesktopCases` dają te same wyniki co na bazie -- `not-applicable`, reason `live checks off` (verification stage off).

## Auto Run Result

Wynik etapu dev 6.14, attempt 1 (ALDER `B760 Pro RS/D4`, 2026-12-14, baza `0b0602c96fd29d7475dc320e673c2a09493f6e7a`): status `built`, trasa `full` (pinned), review `thorough` (4 lensy).

**Zmiana:** przełącznik `-DesktopOnly` w `tools/check-checks-module.ps1`: przypadki pulpitu (`$desktopCases`) w jednej funkcji `Invoke-DesktopCases`, wołanej z bloku głównego (w `if (-not $NoDesktop)`) i z nowej gałęzi `if ($DesktopOnly)` (licznik `DESKTOPONLY cases=<n>`, werdykt, `exit`); odmowa z `-NoDesktop` i `-EdgeOnly` jedną linią przed importem całego modułu.

**Pliki:**
- `tools/check-checks-module.ps1` -- przełącznik, funkcja, gałąź, reguła AST (D1-D4, argumenty wywołań), reguła zmiennych funkcji (D7), 39 prób `nodesktop-branch-rule`, kopie własnego źródła, trzy przypadki odmowy w dziecku, pomoc.
- `tools/coverage-map.schema.md` -- opis `-DesktopOnly` w sekcji „Desktop cases of a check”.
- plan -- ten plik (Implementation Notes, Review Triage Log, Verification).

**Przegląd (thorough):** 29 wierszy: 7 `patch` (w tym 1 `medium`: argumenty wywołań `Invoke-DesktopCases` bez testu), 22 `reject` z zapisanym powodem (Review Triage Log). Brak `defer` (zero wpisów DW). Brak `high`.

**Follow-up review recommendation:** `false`. Powód: naprawiono jeden wpis `medium` i zero `high` (próg: jeden `high` albo dwa `medium`); żadne nieweryfikowane ryzyko nie zostaje. Patched: high 0, medium 1, low 6.

**Weryfikacja:** patrz `## Verification` (zapis biegu): `-NoDesktop` w pwsh 7 i 5.1 kod 0; bramka `GATE PASS`, `MAP covered=33 live-only=252 gap=0`, `CHECKS ... desktopExcluded=16 deferred=0`. Pozycje żywe: `not-applicable` (`live checks off`, `verification stage off`).

**Ryzyka resztkowe:** ciało gałęzi `-DesktopOnly` (okno, zrzut, licznik, werdykt, sprzątanie) i przeniesione ciało przypadków pulpitu nie biegły w buildzie (zgodnie z intencją); chroni je reguła zmiennych D7 i reguła wywołań; pierwszy bieg L5 (wpis 15) pokaże resztę. Czas bramki 1429 s (pomiar ALDER, w zakresie 1200-1450 s).

**Open (patrz handoff):** (1) D6 (a): czy źródła L5 mają odmawiać poza skryptem biegu — pytanie do Winstona. (2) Komentarze `tools/live-run.ps1:44,1159` i `tools/live-run/idle.ps1:21` o „przypadku pulpitu wpisu 14” — decyzja Epic Leada.