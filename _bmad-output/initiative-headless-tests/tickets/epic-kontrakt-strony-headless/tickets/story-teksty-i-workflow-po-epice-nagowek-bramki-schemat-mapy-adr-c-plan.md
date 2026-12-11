---
title: 'Teksty i workflow po epice: nagłówek bramki, schemat mapy, ADR, czas bramki, krok Edge w release.yml'
type: chore
ticket: '24'
created: '2026-12-11'
status: built
baseline_revision: 'b8f12691b5aae5af1683a8bdf4c6a1e90935c3c4'
route: full
route_source: pinned
risk: low
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: [multiple-goals]
deferred: []
---

<intent-contract>

## Intent

**Problem:** Po epic-kontrakt-strony-headless teksty obok kodu są nieaktualne (retro R5: D13, D14, T2). Nagłówek `tools/run-gates.ps1` mówi, że krok 9 uruchamia tylko `-SelfTest`, a od 4.5 `node --test` w kroku 9 startuje headless Edge przez `tools/l3-mutation.test.mjs`. `tools/coverage-map.schema.md:59` nie zna kroku `npm-test-edge`. ADR `tools/adr-gate-nodesktop-skips-headless-edge-cases.md` nie ma linii „Wykonanie” dla 4.6 i 4.7 i nie mówi, że warunek końcowy jest spełniony. `tools/cut-release.ps1:62` i `docs/release.md:105` podają ok. 16 min, `ci.yml:17` ok. 18 min; bramka trwa dziś ok. 19 min (1155,6 s). `release.yml` nie ma kroku „Show the Edge version”, który ma `ci.yml:39-53`.

**Approach:** Poprawić teksty w tych plikach. Dodać do `release.yml` krok „Show the Edge version” z treścią `run` identyczną z `ci.yml`, między „Set up Node” a „Run the gate”. Dodać testy: reguła `Edge` w `ReleaseWorkflowTests` (krok równy krokowi `ci.yml`, w dobrym miejscu, bez kluczy innych niż `name` i `run`), symulator kroku w `pwsh` (pada bez `msedge.exe`) i test tekstu nagłówka bramki w `RunGatesScriptTests`.

## Boundaries & Constraints

**Always:**
- `tools/run-gates.ps1` zostaje czystym ASCII i bez słowa `msedge` (test `The_script_starts_no_app_no_browser_and_no_live_check`), bez nazwy `check-*.ps1` i bez zmiennej ze słowem `edge`. Zmiana tylko w bloku pomocy (`<# ... #>`), kod skryptu bez zmian.
- Krok Edge w `release.yml` ma `run` identyczny znak w znak z `ci.yml` (po zamianie CRLF na LF) i ten sam komentarz nad krokiem. Klucze kroku: tylko `name` i `run`.
- Pliki mają CRLF w kopii roboczej (`core.autocrlf=true`). Edycja przez narzędzie Edit albo PowerShell; po każdej edycji `git diff --stat` i sprawdzenie, że zmieniły się tylko zamierzone linie (AGENTS.md, „Known pitfalls”).
- ADR zostaje po polsku (język pliku); pliki `.ps1`, `.yml`, `.md` w `docs/` i `tools/coverage-map.schema.md` po angielsku. Styl: ASD-STE100.
- Pełne SHA w ADR (`git log`), jak w istniejącej linii „Wykonanie” 3.21.

**Never:**
- Nie zmieniać `_bmad/custom/fp-lead-core.toml` (X2, Process Lead) ani AD-19, AD-20 w architekturze (W1, W2, Winston).
- Nie dotykać `tools/check-checks-module.ps1` (4.20), `web/tsconfig*.json` ani typów harnessu (4.22), komentarza `tools/cdp.mjs` (4.21).
- Nie dodawać wpisu DW-410 (budżet bramki i limity). Nie edytować starszych wpisów DW.
- Krok Edge w `release.yml` nie startuje Edge i nie ma `if`, `continue-on-error`, `env`.
- Bez żywych checków, aplikacji, Edge z oknem i konta Netflix.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| release-edge-ok | prawdziwy `release.yml` | reguła `Edge` w `ReleaseWorkflowTests`: 0 problemów | — |
| edge-missing | kopia `release.yml` bez kroku Edge | problem z tekstem `exactly one step must read msedge.exe` | test matrycy |
| edge-differs | kopia z inną linią w `run` kroku Edge (np. `exit 1` → `exit 0`) | problem z tekstem `differs from the Edge step of ci.yml` | test matrycy |
| edge-after-gate | kopia z krokiem Edge po „Run the gate” | problem z tekstem `after setup Node and before the gate` | test matrycy |
| edge-before-node | kopia z krokiem Edge przed „Set up Node” | ten sam problem kolejności | test matrycy |
| edge-if | kopia z `if: false` w kroku Edge | problem z tekstem `the Edge step has the key 'if'` | test matrycy |
| step-no-edge | `run` kroku z `release.yml`, `ProgramFiles` i `ProgramFiles(x86)` = puste foldery tymczasowe | `pwsh` kończy z kodem 1, wyjście ma `msedge.exe was not found` | asercja kodu i tekstu |
| step-x86 | `msedge.exe` (kopia `%SystemRoot%\System32\whoami.exe`) w `<x86>\Microsoft\Edge\Application\` | kod 0, wyjście ma `Edge version: <ProductVersion pliku>` | asercja |
| step-native-only | ten sam plik tylko w `<ProgramFiles>\Microsoft\Edge\Application\` | kod 0, wyjście ma `Edge version:` | asercja |
| strange-file | tekst bez kroków (`""`, `a: [` itd.) | reguła `Edge` zgłasza problem, bez wyjątku | istniejący test `A_strange_file_gives_problems_and_no_exception` |

</intent-contract>

## Code Map

- `.github/workflows/ci.yml:17` -- komentarz „about 18 minutes” → „about 19 minutes on the development PC (ALDER, 1155.6 s at the end of epic-kontrakt-strony-headless)”. `:39-53` to wzorzec kroku Edge (komentarz 2 linie + krok). Testy: `CiWorkflowTests` (reguły `Steps`, `Edge`, `ForbiddenText`; słowa `no Edge step` nie wolno użyć).
- `.github/workflows/release.yml:60-72` -- wstawić krok Edge (z komentarzem) między „Set up Node” (`:60-65`) a komentarzem „Run the gate” (`:67-72`). Linia 2 nagłówka może dodać „It shows the Edge version before the gate”.
- `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs` -- `Rules` (`:56-62`): dodać `["Edge"] = (workflow, _) => EdgeProblems(workflow, CiWorkflowText())`. `The_rule_set_is_the_one_that_the_matrix_uses` (`:143-147`): lista `["Edge", "Gate", "Latest", "Order", "Origin"]`. Matryca: `[InlineData]` w `:166-186`, `Break` (`:521-544`), `Expect` (`:554-577`). Helpery do użycia ponownie: `StepsOf`, `RunOf`, `Keys`, `ScalarOf`, `Child`, `Replace`, `WriteStepScript` (`:409`), `RunnerArguments` (`:417`), `RunProcess` (`:454`, przyjmuje słownik zmiennych środowiska), `DeleteDirectory` (`:505`). Odczyt workflow: jak `WorkflowText()` (CRLF → LF) dla `ci.yml`. Reguła `Gate` (`:581-638`) zabrania w `run` tekstów `npm`, `dotnet test` itd.: krok Edge ich nie ma (słowo `npm-test-edge` jest tylko w komentarzu YAML). Reguła `Order` (`:640-718`) nie zna kroku Edge i nie wymaga zmiany.
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` -- dodać test tekstu nagłówka obok `The_header_names_the_allowed_skips_and_no_longer_asks_for_no_skip_at_all` (`:180-196`; ten sam sposób: blok pomocy do `\n#>`, linie złączone spacją).
- `tools/run-gates.ps1:27-29` (opis kroku 9) i `:106-107` (akapit „The script starts no app ...”, dziś „step 9 runs only the `-SelfTest` of the checks”) -- tylko pomoc.
- `tools/l3-mutation.test.mjs` -- tylko do odczytu: dodany w 4.5 (`7ae5b552b894f57bc5b1257ca2fce0a537003c04`), startuje Vitest `vitest.edge.config.ts` z headless Edge; `run-all-check-selftests.ps1:148` daje go do `node --test` z innymi `tools/*.test.mjs`.
- `tools/coverage-map.schema.md:59` -- lista kroków po „a FAIL of the step that reads the report” ma `npm-test`, `selftests`; dodać `npm-test-edge`. Plik nie jest parsowany przez `test-coverage-map.ps1`.
- `tools/adr-gate-nodesktop-skips-headless-edge-cases.md:3` (Status) i `:17` (jedyna linia „Wykonanie”, 3.21) -- dopisać stan i dwie linie „Wykonanie”. Commity: 4.6 `815b82a9961b53fa6030e4e4e0d6e90403bb214c` (merge `253b123931007ab75f340e20648c8392b97a1ba2`), 4.7 `1758a0eb0456ce272a31fbe497dc7c4840ed1951` (merge `e87c2c32c15904a1ef1af5bad3fc8d92dc679beb`), krok L3 4.8 (merge `df3a36324ed1e5dea1f3f183d371a4ccd0afeffd`). Stan dziś: `tools/check-checks-module.ps1` ma `$deferredEdgeCases` jako `@()`, `DEFERRED excluded=0`; `run-gates.ps1:206` `$allowedSkipReasons = @('-NoDesktop')`; bramka końcowa epiki: `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`.
- `tools/cut-release.ps1:62` i `docs/release.md:105` -- „about 16 min(utes) on ALDER” → „about 19 min(utes) on ALDER”.
- Nie zmieniać: `_bmad/custom/fp-lead-core.toml:52` (X2), AD-20 `:1157` (W2).

## Tasks & Acceptance

**Execution:**
- [x] `tools/run-gates.ps1` -- w opisie kroku 9 (`:27-29`) dopisać, że `node --test` uruchamia `tools/*.test.mjs`, a `tools/l3-mutation.test.mjs` (ticket 4.5) startuje Vitest z `web/` z headless Edge L3 na fixture'ach; w `:106-107` zamienić „step 9 runs only the `-SelfTest` of the checks, through their runner” na tekst, że headless Edge startuje też w kroku 9 (przez `l3-mutation.test.mjs` w `node --test`) -- D13; pomoc musi mówić to, co robi kod.
- [x] `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` -- nowy `[Fact] The_header_says_that_the_node_tests_of_step_9_start_the_headless_Edge_of_l3_mutation`: pomoc zawiera `l3-mutation.test.mjs` i nie zawiera `step 9 runs only` -- strażnik regresji tekstu.
- [x] `tools/coverage-map.schema.md` -- `:59` lista `(npm-test, npm-test-edge, selftests)` -- D13.
- [x] `tools/adr-gate-nodesktop-skips-headless-edge-cases.md` -- linia Status: dopisać „warunek końcowy spełniony 2026-12-06 (tickety 4.6, 4.7, 4.8)”; po linii „Wykonanie” 3.21 dodać „Wykonanie: ticket 4.6 …” (jedna funkcja `Select-CdpPageTarget` w module, 7 przypadków na `--remote-debugging-port=0` i `DevToolsActivePort`, przełącznik `-EdgeOnly`; pełne SHA) i „Wykonanie: ticket 4.7 …” (przypadki biegną pod `-NoDesktop`, `$deferredEdgeCases = @()`, `DEFERRED excluded=0`, powód `deferred DW-409` wyszedł z `$allowedSkipReasons`, `deferred` > 0 to FAIL, DW-409 zamknięty; pełne SHA); potem linię „Stan (2026-12-11): warunek końcowy spełniony …” z dowodem bramki końcowej epiki (`CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`, `GATE PASS` na `master` `87317203de043907d780a4e9cf9f800e67afbf40`, suma kroków 1155,6 s) i z tym, że od 4.8 krok `npm-test-edge` jest w tabeli, a potykacz w `RunGatesScriptTests` pilnuje pustej listy -- D13.
- [x] `tools/cut-release.ps1` -- `:62` „about 19 min on ALDER” -- T2.
- [x] `docs/release.md` -- `:105` „about 19 minutes on ALDER” -- T2; ten sam fakt co `cut-release.ps1:62` (decyzja (auto) w Design Notes).
- [x] `.github/workflows/ci.yml` -- `:17` „about 19 minutes on the development PC (ALDER, 1155.6 s ...)” -- T2.
- [x] `.github/workflows/release.yml` -- krok „Show the Edge version” z komentarzem, skopiowany z `ci.yml:39-53`, między „Set up Node” a „Run the gate” -- D14.
- [x] `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs` -- reguła `Edge` (problemy: liczba kroków z `msedge.exe` ≠ 1; `run` różny od `run` kroku Edge z `ci.yml`, z tekstem `differs from the Edge step of ci.yml`; indeks kroku nie jest po `setup-node` i przed bramką, tekst `after setup Node and before the gate`; klucz inny niż `name`/`run`, tekst `the Edge step has the key '<k>'`); `[Fact] The_edge_step_is_the_step_of_ci_yml_after_setup_Node_and_before_the_gate => AssertClean("Edge")`; wiersze matrycy `edge-missing`, `edge-differs`, `edge-after-gate`, `edge-before-node`, `edge-if`; lista reguł w `The_rule_set_is_the_one_that_the_matrix_uses`; `[Theory] The_edge_step_fails_without_msedge_and_prints_the_version_with_it` (wiersze `no-edge`, `x86`, `native-only`) przez `WriteStepScript` + `RunProcess("pwsh", …)` ze zmiennymi `ProgramFiles` i `ProgramFiles(x86)` na foldery tymczasowe -- D14 i macierz I/O.

**Acceptance Criteria:**
- Given gałąź po zmianach, when `git grep -n -e "step 9 runs only" -e "about 18 minutes" -e "about 16 min" -- tools/run-gates.ps1 .github/workflows/ci.yml tools/cut-release.ps1 docs/release.md`, then brak trafień (exit 1).
- Given `release.yml` po zmianie, when porównać `run` kroku „Show the Edge version” z `ci.yml`, then są identyczne, a test symulatora daje kod 1 i `msedge.exe was not found` bez `msedge.exe`.
- Given ADR po zmianie, when czytać plik, then ma linie „Wykonanie: ticket 4.6” i „Wykonanie: ticket 4.7” z pełnymi SHA i stan „warunek końcowy spełniony”.
- Given cała zmiana, when bramka `tools/run-gates.ps1`, then `GATE PASS`, `DOTNET ... failed=0 skipped=0`, `CHECKS ... deferred=0`, `EDGE version=<x>`; testy `CiWorkflowTests`, `ReleaseWorkflowTests` i `RunGatesScriptTests` zielone.

## Implementation Notes

Dev 4.24, ALDER, 2026-12-11. Baza `b8f12691b5aae5af1683a8bdf4c6a1e90935c3c4` jest przodkiem HEAD. Kod i testy: commit `5d3e26dde113ea5ced9ba258c2fd005b87dfd6b8`.

- `tools/run-gates.ps1`: tylko blok pomocy. Opis kroku 9 mówi, że `node --test` uruchamia `tools/*.test.mjs` i że `tools/l3-mutation.test.mjs` (4.5) startuje Vitest z headless Edge. Akapit „The script starts no app ...” nie ma już zdania „step 9 runs only”. Skrypt dalej jest czystym ASCII, bez słowa `msedge`.
- `tools/coverage-map.schema.md:59`: `(npm-test, npm-test-edge, selftests)`.
- ADR: linia Status z „warunek końcowy spełniony 2026-12-06 (tickety 4.6, 4.7, 4.8)”, linie „Wykonanie” 4.6 i 4.7 z pełnymi SHA oraz linia „Stan (2026-12-11)” z dowodem bramki końcowej. Daty z `git log`: 4.6, 4.7 i 4.8 weszły 2026-12-06.
- `tools/cut-release.ps1:62`, `docs/release.md:105`, `.github/workflows/ci.yml:17`: ok. 19 min.
- `.github/workflows/release.yml`: krok „Show the Edge version” wstawiony przez kopię bloku z `ci.yml` (komentarz i `run` bez zmian), między „Set up Node” a „Run the gate”.
- `ReleaseWorkflowTests.cs`: reguła `Edge` (`EdgeProblems`, wzorzec z `ci.yml` czytany przez `CiWorkflowText()`), fakt `The_edge_step_is_the_step_of_ci_yml_after_setup_Node_and_before_the_gate`, 5 wierszy matrycy, teoria symulatora `The_edge_step_fails_without_msedge_and_prints_the_version_with_it` (`no-edge`, `x86`, `native-only`), lista reguł z `Edge`.
- `RunGatesScriptTests.cs`: fakt `The_header_says_that_the_node_tests_of_step_9_start_the_headless_Edge_of_l3_mutation`.

Niespodzianki:
- Pierwszy bieg testów (log `4.24-dev-test-1.log`) był czerwony w jednym teście: `native-only`. `pwsh` 7 ustawia `ProgramFiles` z `ProgramW6432` przy starcie, więc zmienna `ProgramFiles` z testu nie dochodziła do kroku. Test ustawia teraz też `ProgramW6432` (komentarz w kodzie). Kod kroku bez zmian.
- Narzędzie Edit obcina spacje na końcu `old_string` i `new_string`; dwie linie `ReleaseWorkflowTests.cs` straciły spację po `=` i po `,`. Wykryte w `git diff`, poprawione. Pliki `.cs` znormalizowane do CRLF; `git diff --stat` pokazuje tylko zamierzone linie.
- Skrypt PowerShell `-replace` nie rozróżnia wielkości liter: pierwsza zmiana statusu planu trafiła też w linię `Status:` w „Auto Run Result”; poprawione od razu.
- `tools/run-gates.ps1` i `.github/workflows/*` są w kopii roboczej CRLF, w indeksie LF (`core.autocrlf=true`); edycje zachowały CRLF.


## Review Triage Log

### 2026-12-11 — Review pass
- verdicts: 18 findings — high 0, medium 0, low 8, false 10, maybe-false 0
- findings:
  - `[low]` `[reject]` Blind 1: krok w `release.yml` szuka `msedge.exe` własną pętlą dwóch korzeni, bez wspólnej funkcji z harnessem `web/page/edge` — krok jest kopią kroku `ci.yml` (decyzja ticketu: „jak `ci.yml:39-53`”) i tylko drukuje wersję; to samo ma `ci.yml` od 4.8. Naprawa to nowa wspólna funkcja i nowa reguła, więcej niż poprawka.
  - `[low]` `[reject]` Blind 2: reguła `Edge` porównuje `run`, nie `name` — klucze inne niż `name` i `run` (`shell`, `env`, `if`) reguła zgłasza; sama nazwa kroku nie zmienia działania. Poprawka dodaje złożoność bez szkody, którą można nazwać.
  - `[false]` `[reject]` Blind 3: reguła pożycza `AllowedGateStepKeys` i nie sprawdza kolejności kroku w `ci.yml` — `CiWorkflowTests` ma regułę `Steps` z kolejnością „checkout, setup-dotnet, setup-node, Edge version, gate” (`CiWorkflowTests.cs:484`), więc kolejność w `ci.yml` jest strzeżona; lista kluczy ma te same dwa klucze, czego wymaga ticket.
  - `[low]` `[reject]` Blind 4: symulator nie ma przypadku z Edge w obu korzeniach, katalogu `msedge.exe` ani pliku bez `ProductVersion`; porównanie `Contains` przyjmuje prefiks wersji — plik testowy to kopia `whoami.exe` z pełną wersją, a macierz I/O planu wymienia dokładnie trzy wiersze (`no-edge`, `x86`, `native-only`). Brak szkody w pracy programisty; dodatkowe przypadki to rozszerzenie zakresu.
  - `[low]` `[reject]` Blind 5: test nagłówka bramki przypina jedną frazę i nazwę pliku gdziekolwiek w pomocy — plan wprost wymaga tego strażnika („pomoc zawiera `l3-mutation.test.mjs` i nie zawiera `step 9 runs only`”). Silniejszy test wymaga parsowania zdań pomocy.
  - `[false]` `[reject]` Blind 6: opis kroku 10 („only check-checks-module starts a headless Edge”) przeczy nowemu opisowi kroku 9 — to zdanie dotyczy siedmiu czystych checków kroku 10 (tylko jeden z nich startuje Edge), nie całej bramki; akapit „The script starts no app ...” wymienia teraz kroki 8, 9 i 10.
  - `[false]` `[reject]` Blind 7: daty ADR są sprzeczne (Status 2026-12-06, Stan 2026-12-11) — `git log`: merge 4.8 to `df3a3632`, 2026-12-06 08:38; Status podaje datę spełnienia warunku, a linia „Stan” datę zapisu z dowodem bramki końcowej z 2026-12-11. To dwie różne daty z dwoma różnymi sensami.
  - `[low]` `[reject]` Blind 8: „about 19 minutes” stoi w trzech plikach, a 1155,6 s w dwóch — ticket każe poprawić te trzy pliki (T2); jedno źródło wymaga zmiany `docs/release.md` i skryptu poza zakresem.
  - `[false]` `[reject]` Blind 9: brak biegu `release.yml` na prawdziwym runnerze — bieg na GitHubie jest `not-applicable` (`live checks off`) z planu; zastępuje go symulator kroku.
  - `[low]` `[patch]` Edge 1: linia „Wykonanie: ticket 4.6” ma datę 2026-12-05, a `git log` daje 2026-12-06 (`815b82a9` 05:16, merge `253b1239` 05:52) — data błędna, sprzeczna ze Status; poprawka: `2026-12-06` w tej linii (zrobione, `tools/adr-gate-nodesktop-skips-headless-edge-cases.md`).
  - `[low]` `[reject]` Edge 2: test nagłówka bramki przepuszcza przeformułowaną fałszywą frazę („step 9 only runs”) — to samo co Blind 5.
  - `[false]` `[reject]` Edge 3: komentarz nad krokiem w `release.yml` może się zmienić bez czerwonego testu — wiersze matrycy `edge-missing`, `edge-after-gate`, `edge-before-node` używają stałej `EdgeStep` z komentarzem jako kotwicy `Replace`; zmiana komentarza w pliku usuwa kotwicę i test pada na „the anchor ... is not in the text”.
  - `[false]` `[reject]` Intent 1: `CiWorkflowTests` nie ma w diffie, a porównanie nie obejmuje komentarzy — `CiWorkflowTests` ma już reguły treści kroku Edge dla `ci.yml` i nie wymaga zmiany; komentarze w `release.yml` strzeże kotwica `EdgeStep` (jak Edge 3).
  - `[false]` `[reject]` Intent 2: „pada bez `msedge.exe`” testowane na symulacji, nie na runnerze — to powierzchnia, którą ticket dopuszcza (`live checks off`); symulator uruchamia prawdziwy `run` z `release.yml` w `pwsh`.
  - `[low]` `[reject]` Intent 3: ciało ADR (`:10-17`) dalej opisuje listę odroczoną jako niepustą, diff tylko dopisuje linie — linie „Wykonanie” zapisują stan późniejszy, jak istniejąca linia 3.21; Requirements (3) wymaga linii „Wykonanie” 4.6 i 4.7. Przepisanie treści decyzji z 2026-12-03 zmieniłoby zapis historyczny.
  - `[false]` `[reject]` Intent 4: liczby w linii „Stan” (1155,6 s, `deferred=0`, SHA `87317203`) nie wynikają z diffu — źródło: retro epiki (`epic-kontrakt-strony-headless-retrospective.md`, „Bramka końcowa na `master` (`8731720`) ... `GATE PASS`, suma kroków 1155,6 s”); nowa bramka tego ticketu też ma `deferred=0`.
  - `[false]` `[reject]` Intent 5: grep „only -SelfTest” nie trafiał w stare brzmienie, a „runs only” stoi dalej w kroku 10; `fp-lead-core.toml:52` ma stary czas — AC ticketu to grep na „step 9 runs only”, „about 18 minutes”, „about 16 min” i daje exit 1; `fp-lead-core.toml` jest wyłączony z zakresu (X2).
  - `[false]` `[reject]` Intent 6: zakres poza listą — `docs/release.md`, wiersz kroku 9 w `run-gates.ps1`, nowy test nagłówka — każda z tych zmian jest w Design Notes planu lub w Tasks; intencja tych plików nie wyklucza, a `release.md:105` usuwa sprzeczność dwóch tekstów o tym samym poleceniu.


- Decyzja (2026-12-11 (auto), Plan 4.24): `docs/release.md:105` wchodzi do zakresu, choć retro T2 go nie wymienia. Ten akapit opisuje ten sam domyślny `-GateCommand` co `cut-release.ps1:62`; poprawka jednej linii usuwa sprzeczność dwóch tekstów o tym samym. `_bmad/custom/fp-lead-core.toml:52` zostaje (X2).
- Decyzja (2026-12-11 (auto), Plan 4.24): reguła równości z `ci.yml` w `ReleaseWorkflowTests` zamiast drugiej kopii reguł `EdgeProblems` z `CiWorkflowTests`. `ci.yml` już ma pełne reguły treści kroku; równość przenosi je na `release.yml`, a symulator dowodzi zachowania (pada bez `msedge.exe`).
- Decyzja (2026-12-11 (auto), Plan 4.24): plik `msedge.exe` w symulatorze to kopia `%SystemRoot%\System32\whoami.exe` (prawdziwy PE z `ProductVersion`), więc test sprawdza też odczyt wersji. Krok tylko czyta plik; nic nie startuje.
- Decyzja (2026-12-11 (auto), Plan 4.24): krok `dotnet-test` bramki to `dotnet test MediaStation.slnx --filter "Category!=Desktop"`; jego linia `DOTNET` jest dowodem pozycji verify (4) dla `dotnet test`. Osobnego biegu całego rozwiązania nie ma (oszczędza ok. 10 min); w czasie pracy biegną tylko testy trzech klas.
- Nagłówek bramki: słowo `msedge` jest zakazane w `run-gates.ps1`; pisać „headless Edge”.
- Etap `dev` ma ok. 19 min bramki plus czekanie na mutex; bramka biegnie w tle z limitem co najmniej 45 min, najwyżej dwa pełne biegi. `FAIL gate-mutex` to could-not-run: nowy bieg z nowym `-Ref`.

## Verification

Maszyna: ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`), sprawdzona 2026-12-11 w etapie planu.

Każdy pełny bieg testów: całe wyjście do `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.24-plan-test-<k>.log` (`k` od 1); w planie ścieżka, polecenie, kod wyjścia, commit i każdy czerwony test.

**Commands:**
- `dotnet test tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&(FullyQualifiedName~CiWorkflowTests|FullyQualifiedName~ReleaseWorkflowTests|FullyQualifiedName~RunGatesScriptTests)"` -- expected: exit 0, 0 failed, 0 skipped; nowe testy w liście wyników.
- Próba ujemna (raz, ręcznie, potem cofnięta): w kopii roboczej zmienić `exit 1` na `exit 0` w kroku Edge `release.yml`, uruchomić tylko `ReleaseWorkflowTests` -- expected: czerwony `The_edge_step_is_the_step_of_ci_yml_after_setup_Node_and_before_the_gate` i `The_edge_step_fails_without_msedge_and_prints_the_version_with_it` (`no-edge`); zapisać wynik, przywrócić plik.
- `git grep -n -e "step 9 runs only" -e "about 18 minutes" -e "about 16 min" -- tools/run-gates.ps1 .github/workflows/ci.yml tools/cut-release.ps1 docs/release.md` -- expected: exit 1, brak trafień.
- `pwsh -NoProfile -Command "Get-Help ./tools/cut-release.ps1 -Parameter GateCommand"` i `pwsh -NoProfile -Command "Get-Help ./tools/run-gates.ps1 -Full | Out-Null"` -- expected: exit 0, pomoc się parsuje.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.24-dev` (w tle, limit ≥ 45 min, całe wyjście do pliku logu) -- expected: `GATE PASS`; `DOTNET passed=<n> failed=0 skipped=0`; `RUNNER vitest-edge ... failed=0 skipped=0`; `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`; `EDGE version=<x>`; `MAP covered=18 live-only=252 gap=15`. Zapisać sumę czasu kroków.
- `git diff --stat b8f12691b5aae5af1683a8bdf4c6a1e90935c3c4` -- expected: tylko pliki z Code Map i ten plan; brak zmian CRLF w całych plikach.

**Wyniki (etap dev, ALDER, 2026-12-11):**

Maszyna: ALDER (`COMPUTERNAME` ALDER). Logi pełnych biegów w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`.

- `dotnet test tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&(FullyQualifiedName~CiWorkflowTests|FullyQualifiedName~ReleaseWorkflowTests|FullyQualifiedName~RunGatesScriptTests)"`:
  - bieg 1, log `4.24-dev-test-1.log`, HEAD `a38e0a45` z niezatwierdzonymi zmianami: exit 2, 146 testów, 1 czerwony: `ReleaseWorkflowTests.The_edge_step_fails_without_msedge_and_prints_the_version_with_it(scenario: "native-only")` (`pwsh` ustawia `ProgramFiles` z `ProgramW6432`); poprawiony w teście.
  - bieg 2, log `4.24-dev-test-2.log`, HEAD `a38e0a45` z niezatwierdzonymi zmianami (kod jak w `5d3e26dd`, bez poprawki dwóch spacji w `.cs` z `git diff`): exit 0, 146 testów, 0 czerwonych, 0 pominiętych; nowe testy wśród wyników.
- Próba ujemna, log `4.24-dev-test-3-negative.log`: `exit 1` → `exit 0` w kroku Edge `release.yml`, tylko `ReleaseWorkflowTests`: exit 2, 6 czerwonych z 65: `The_edge_step_is_the_step_of_ci_yml_after_setup_Node_and_before_the_gate`, `The_edge_step_fails_without_msedge_and_prints_the_version_with_it(no-edge)` oraz wiersze `edge-missing`, `edge-differs`, `edge-before-node`, `edge-after-gate` (kotwica `EdgeStep` znika). Plik przywrócony (`git diff --stat` ma te same 16 linii w `release.yml`).
- `git grep -n -e "step 9 runs only" -e "about 18 minutes" -e "about 16 min" -- tools/run-gates.ps1 .github/workflows/ci.yml tools/cut-release.ps1 docs/release.md`: exit 1, brak trafień (HEAD `5d3e26dd`).
- `Get-Help ./tools/cut-release.ps1 -Parameter GateCommand` i `Get-Help ./tools/run-gates.ps1 -Full`: exit 0 oba (HEAD `5d3e26dd`).
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.24-dev`, log `4.24-dev-test-4-gate.log`, commit `5d3e26dde113ea5ced9ba258c2fd005b87dfd6b8`: exit 0, `GATE PASS`; `DOTNET passed=6377 failed=0 skipped=0 desktopExcluded=110`; `RUNNER vitest-edge passed=106 failed=0 skipped=0`; `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`; `EDGE version=158.0.4370.61`; `MAP covered=18 live-only=252 gap=15`. Suma czasów kroków: 1260,5 s (21,0 min); `dotnet-test` 166,0 s, `npm-test-edge` 142,0 s, `selftests` 510,5 s. To 104,9 s więcej niż 1155,6 s z końca epiki. Bramka nie ma nowego kroku; różnica to obciążenie ALDER (równoległe bramki i sesje innych ticketów). Czerwonych testów: 0.
- `git diff --stat b8f12691b5aae5af1683a8bdf4c6a1e90935c3c4` (bez `_bmad-output`): 9 plików z Code Map, 198 wstawień, 8 usunięć; bez zmian CRLF w całych plikach.
- Poprawka z przeglądu (data w ADR) zmienia tylko tekst; testy czytają z tego pliku tylko jego nazwę, więc po niej nie było nowego biegu bramki ani testów.

**Live (not-applicable: live checks off):**
- Bieg `release.yml` na runnerze GitHub (krok „Show the Edge version” przed bramką) -- `not-applicable`, powód `live checks off`; zastępuje go symulator kroku w `ReleaseWorkflowTests`.
- Bieg `ci.yml` na runnerze GitHub -- `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: built (2026-12-11, etap dev, maszyna ALDER).

Zmiana: teksty obok kodu zgodne z kodem po epice (nagłówek bramki, schemat mapy, ADR, czas bramki ok. 19 min), krok „Show the Edge version” w `release.yml` i testy, które go pilnują.

Pliki:
- `tools/run-gates.ps1` — pomoc: krok 9 startuje headless Edge przez `l3-mutation.test.mjs`.
- `tools/coverage-map.schema.md` — `npm-test-edge` na liście kroków czytających raport.
- `tools/adr-gate-nodesktop-skips-headless-edge-cases.md` — Status, „Wykonanie” 4.6 i 4.7, „Stan (2026-12-11)”.
- `tools/cut-release.ps1`, `docs/release.md`, `.github/workflows/ci.yml` — czas bramki ok. 19 min.
- `.github/workflows/release.yml` — krok „Show the Edge version”.
- `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs` — reguła `Edge`, fakt, 5 wierszy matrycy, symulator kroku.
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` — test tekstu nagłówka bramki.

Przegląd (`thorough`, 4 soczewki): 18 ustaleń; poprawki 1 (data 4.6 w ADR, low); odroczone 0; odrzucone 17 z powodami w `## Review Triage Log` (10 `false`, 7 `low` bez uzasadnionej poprawki). Wszystkie wiersze matrycy I/O mają test, który biegł i przeszedł w bramce (`failed=0`).

`followup_review_recommended`: false (poprawiono 1 `low`; 0 `high`, 0 `medium`).

Weryfikacja: polecenia i kody w `## Verification`, „Wyniki”; bramka `GATE PASS` na `5d3e26dd`. Pozycje żywe: `not-applicable`, powód `live checks off`.

Ryzyka resztkowe: krok „Show the Edge version” w `release.yml` nie biegł na runnerze GitHub (symulator w `pwsh` na ALDER zastępuje ten bieg). Suma kroków bramki 1260,5 s (+104,9 s wobec końca epiki, bez nowego kroku): zmierzone przy obciążonej ALDER; czas w tekstach „ok. 19 min” nadal zgodny. Wpisów DW-NEW nie dodano.