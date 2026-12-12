---
title: 'Mapa pokrycia: pole run jako lista wywołań (schemat i test mapy)'
type: feature
ticket: '4'
created: '2026-12-12'
status: built
baseline_revision: 'd7b68e479a5b88827adfb165ebfd7495264a61f5'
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
deferred:
  - id: DW-NEW-6.4-1
    severity: low
    summary: 'Samotest bramki step-timeout czyta plik wyjscia, ktory trzyma jeszcze proces kroku (tools/run-gates.ps1:283)'
---

<intent-contract>

## Intent

**Problem:** Pole `run` pozycji mapy pokrycia jest dziś tylko tekstem, więc pozycja kroku, który biegnie w kilku trybach checku (np. trzy scenariusze `-Target` w `check-osk-netflix`, DW-449), nie może nazwać wszystkich swoich wywołań (AD-22, „Pole `run`”, „Jeden bieg na wywołanie”). Wiersz `reason` schematu nie ma jeszcze zdania AD-22 o żywej reszcie przy `covered` (retro epic-luki-mapy W2).

**Approach:** Schemat `tools/coverage-map.schema.md` i test mapy `tools/test-coverage-map.ps1` przyjmują `run` jako tekst albo niepustą listę tekstów bez duplikatów, w której każdy element spełnia regułę pojedynczego `run`. Wiersz `reason` dostaje zdanie z AD-22 dosłownie. `schemaVersion` zostaje 1. Żadna pozycja `tools/coverage-map.json` się nie zmienia (to wpis 5).

## Boundaries & Constraints

**Always:**
- `run` jako tekst działa dokładnie jak dziś: te same reguły i te same teksty linii `FAIL` (istniejące przypadki self-testu zostają zielone bez zmian).
- `run` zostaje wymagane przy `live-only` i `gap`; lista nie zastępuje tego wymogu (pusta lista to `FAIL`).
- Porównania ordynalne (jak reszta testu mapy). Pliki `tools/test-coverage-map.ps1` i `tools/coverage-map.schema.md` zostają ASCII bez BOM (`CoverageMapTestScriptTests.The_script_is_plain_ASCII_...` pilnuje skryptu; schemat sprawdza komenda z `## Verification`).
- Test mapy działa w Windows PowerShell 5.1 i w PowerShell 7 (ten sam self-test w obu).
- Zdanie `reason` wchodzi dosłownie: `Optional for `covered`; there it names the live rest, the part that no L0-L4 test sees, and a `covered` item with such a reason meets R2 (gap=0).` (myślnik ASCII w `L0-L4`).

**Never:**
- Nie zmieniaj `tools/coverage-map.json` (pozycje osk to wpis 5), `tools/MediaStation.Checks.psm1`, `tools/check-checks-module.ps1`, `tools/run-gates.ps1` ani żadnego checku. Brak nowego kroku bramki.
- Nie dodawaj reguły, która czyta `reason` przy `covered` (Recheck biletu).
- Nie podnoś `schemaVersion` (decyzja w Design Notes).
- Nie uruchamiaj żywych checków, aplikacji ani Edge z oknem; testy .NET tylko z `--filter "Category!=Desktop"`.

## I/O & Edge-Case Matrix

Przypadki self-testu (`Kind = 'copy'`, pozycja `check-release-package#4`, chyba że podano inaczej). Linia `FAIL` ma postać `FAIL <id>: <tekst>`.

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `run-list-two-calls` | `run = @('tools/check-release-package.ps1', 'tools/check-release-package.ps1 -Version 1.0.0')` | `MAPTEST PASS`, brak `FAIL`, kod 0 | — |
| `run-list-one-call` | `run = @('tools/check-release-package.ps1 -Version 1.0.0')` (lista jednoelementowa) | `MAPTEST PASS`, kod 0 | — |
| `run-list-empty` | `run = @()` | `FAIL check-release-package#4: run must not be an empty list`, kod 1 | — |
| `run-list-duplicate` | dwa razy `'tools/check-release-package.ps1'` | `FAIL ...: run has the call "tools/check-release-package.ps1" twice`, kod 1 | — |
| `run-list-not-string` | `@('tools/check-release-package.ps1', 5)` | `FAIL ...: run element 2 must be a string that is not empty`, kod 1 | — |
| `run-list-blank-element` | `@('tools/check-release-package.ps1', '  ')` | ten sam tekst (element 2), kod 1 | — |
| `run-list-null-element` | `@('tools/check-release-package.ps1', $null)` | ten sam tekst (element 2), kod 1 | — |
| `run-list-other-check` | `@('tools/check-release-package.ps1', 'tools/check-log-append.ps1')` | `FAIL ...: run element 2 must start with tools/check-release-package.ps1`, kod 1 | — |
| `run-list-shared-prefix` | `@('tools/check-release-package.ps1x')` | `FAIL ...: run element 1 must start with tools/check-release-package.ps1`, kod 1 | — |
| `run-list-desktop-case-other-check` | `desktop:check-checks-module#save-evidence-record`, `run = @('tools/check-checks-module.ps1', 'tools/check-other.ps1')` | `FAIL desktop:check-checks-module#save-evidence-record: run element 2 must start with tools/check-checks-module.ps1`, kod 1 | — |
| `run-list-desktop-class` | pierwsza pozycja mapy repo, której `id` pasuje do `^desktop:` i nie do `^desktop:check-` (pozycja klasy Desktop), `run = @('dotnet test MediaStation.slnx --filter "Category=Desktop"', 'dotnet test MediaStation.slnx --filter "Category=Desktop" --no-build')` | `MAPTEST PASS` (pozycja klasy nie ma reguły prefiksu), kod 0 | — |
| `run-object` | `run = [pscustomobject]@{ a = 1 }` | `FAIL ...: run must be a string or a list of strings`, kod 1 | — |
| istniejące `run-not-string`, `run-blank`, `run-shared-prefix`, `run-of-another-check`, `run-with-parameters`, `live-only-without-run`, `desktop-case-item-bad-run` | bez zmian | te same wyniki co na bazie (tekst `run must be a string` jest początkiem nowego tekstu) | — |
| mapa repo | `tools/coverage-map.json` bez zmian | `MAP covered=33 live-only=252 gap=0` (stan bazy `d7b68e47`) | — |

</intent-contract>

## Code Map

- `tools/test-coverage-map.ps1:136-182` -- `Get-ItemProblems`: reguły pól pozycji. Gałąź `run` (l.176-180) dziś: nie-tekst → `run must be a string`; pusty tekst przy `live-only`/`gap` → `run must not be empty`; brak przy `live-only`/`gap` → `a live-only or gap item needs run`. Tu wchodzi kształt listy (`$Item.run -is [System.Array]`, jak `tests` w l.155) i jej reguły: pusta, element nie-tekst albo pusty (`Test-IsText`, l.130), duplikat (ordynalnie, np. `HashSet[string]` z `StringComparer]::Ordinal`).
- `tools/test-coverage-map.ps1:994-1001` -- reguła prefiksu `run` dla `<check>#<step>` i `desktop:<check>#<case>` (`$expected = 'tools/<check>.ps1'`, równe albo `StartsWith($expected + ' ')`). Dziś działa tylko dla tekstu; dla listy ta sama reguła na każdy element tekstowy, z numerem elementu (od 1) w tekście linii. Element, który nie jest tekstem, ma już linię z `Get-ItemProblems` i tu jest pomijany. Linia dla tekstu zostaje bez zmian.
- `tools/test-coverage-map.ps1:1-84` -- pomoc skryptu; l.14 opisuje regułę `run` („is not empty for live-only and gap ... starts with tools/<check>.ps1”). Dopisz kształt listy.
- `tools/test-coverage-map.ps1:1186-1300+` -- `Invoke-SelfTest`, tablica `$cases`; pomocnicy `$itemOf` (l.1196) i `$copyCase` (l.1247). Przypadki `Kind = 'copy'` zmieniają kopię mapy repo i zapisują ją przez `ConvertTo-Json -Depth 6` (l.1155). Istniejące przypadki `run-*`: l.1266-1267, 1300-1303, 1356. Nowe przypadki dopisz obok nich, nie zmieniaj nazw ani liczby istniejących.
- `tools/coverage-map.schema.md:15` -- wiersz `schemaVersion` („A change of this schema raises it.”): doprecyzuj regułę wersji (Design Notes), wartość zostaje `1`.
- `tools/coverage-map.schema.md:27` -- wiersz `reason`: „... Optional for `covered`.” zastąp zdaniem z AD-22.
- `tools/coverage-map.schema.md:31` -- wiersz `run`: typ `string` → `string or list of strings`, reguła listy i wynik najgorszy (AD-22). Pozostałe wzmianki o `run` (l.89 klasy Desktop, l.98 i l.110 przypadki pulpitu) zostają prawdziwe dla tekstu; dopisz tylko, że reguła prefiksu obowiązuje każdy element listy (w wierszu `run`).
- `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs` -- uruchamia `-SelfTest` w 5.1 i 7 (`SELFTEST PASS: <n> cases`, z minimalną liczbą przypadków), bieg na mapie repo i sprawdza ASCII skryptu. Bez zmian; dowodzi zmian w `dotnet test`.
- Czytelnicy mapy (grep `\.run\b`, `coverage-map.json`, `schemaVersion` w `tools/`, `tests/`, `web/`, `src/`; baza `d7b68e47`): pole `run` czyta tylko `tools/test-coverage-map.ps1` (l.177, 178, 998, 1000). Mapę parsują też, bez czytania `run`: `Get-MapExclusions` w `tools/check-netflix-dpad/verdict.ps1:110-134` (czyta `id` i `excluded`; `ConvertFrom-Json`, 5.1 i 7) oraz `CoverageMapTestScriptTests.cs:130,162` (C#, `JsonNode`/`JsonDocument`, czyta `tests`). Brak czytelnika w Node (`web/`, `tools/*.mjs`). `tools/live-run.ps1` jeszcze nie istnieje (wpis 6 czyta oba kształty).
- Kto czyta `tools/coverage-map.schema.md` (grep `coverage-map.schema`, `*.md` w `tools/` i `tests/`): żaden test ani krok bramki. Nazywa go tylko pomoc `tools/test-coverage-map.ps1` (l.3, l.35). Strażnicy, którzy skanują `tools/` (`BrowserAutomationGuardTests`: `.ps1/.psm1/.psd1/.cs`; `ConfigurationPlaceGuardTests`: rozszerzenia projektów i skryptów), nie czytają `.md`. Dlatego ASCII i zdanie schematu sprawdzają komendy z `## Verification`.

## Tasks & Acceptance

**Execution:**
- [x] `tools/test-coverage-map.ps1` -- w `Get-ItemProblems` przyjmij `run` jako listę: pusta → `run must not be an empty list`; element nie-tekst, `$null` albo sam biały znak → `run element <n> must be a string that is not empty`; duplikat → `run has the call "<x>" twice`; inna wartość (nie tekst, nie lista) → `run must be a string or a list of strings`. W regule prefiksu (l.994-1001) sprawdź każdy element tekstowy listy: `run element <n> must start with tools/<check>.ps1`. Gałąź tekstu bez zmian. Zaktualizuj pomoc (l.14). -- AD-22 „Pole `run`”; teksty z I/O Matrix.
- [x] `tools/test-coverage-map.ps1` -- dodaj przypadki self-testu z I/O Matrix (12 nowych), każdy z `Text` i `Fail` jak istniejące `run-*`. -- dowód każdej reguły w 5.1 i 7, z przypadkiem ujemnym.
- [x] `tools/coverage-map.schema.md` -- wiersz `reason`: zdanie z AD-22 dosłownie; wiersz `run`: typ i reguła listy (niepusta, elementy niepuste, bez duplikatów, każdy element jak pojedyncze `run`, wynik pozycji to najgorszy z wywołań: `fail`, potem `could-not-run`, potem `not-applicable`, potem `pass`, AD-22); wiersz `schemaVersion`: reguła wersji z Design Notes. Plik zostaje ASCII bez BOM. -- W2 retro epic-luki-mapy; decyzja Epic Leada 2026-12-12 (auto).
- [x] Plan (ten plik) -- zapisz w `## Implementation Notes`: wynik grepów czytelników (Code Map) na końcowym commicie, liczby `MAP`, kroki bramki, czas bramki i listę przypadków `check-checks-module.ps1` z logu bramki (wspólny zakres epiki). -- wspólny zakres `tickets.toml`.

**Acceptance Criteria:**
- Given mapa repo bez zmian, when bramka biegnie na gałęzi, then jej raport ma `GATE PASS` i `MAP covered=33 live-only=252 gap=0` (te same liczby co na bazie).
- Given `tools/test-coverage-map.ps1 -SelfTest` w Windows PowerShell 5.1 i w PowerShell 7, when biegnie, then drukuje `PASS` dla każdego przypadku z I/O Matrix (nowych i istniejących `run-*`) i `SELFTEST PASS: <n> cases`, kod 0.
- Given `tools/coverage-map.schema.md`, when szukasz zdania AD-22 dosłownie, then plik ma je dokładnie raz w wierszu `reason`, wiersz `schemaVersion` mówi `It is `1``, a plik nie ma BOM ani bajtu powyżej 0x7F.
- Given `dotnet test MediaStation.slnx --filter "Category!=Desktop"`, when biegnie, then jest zielony, w tym `CoverageMapTestScriptTests` (self-test w obu edycjach i ASCII skryptu).

## Implementation Notes

Maszyna ALDER (2026-12-12), baza `d7b68e479a5b88827adfb165ebfd7495264a61f5`. Commity: `368c1c7f` (kod i schemat), `ed8b35bc` (poprawka z przeglądu: licznik pozycji i przypadek `run-list-keeps-item-numbers`, wpis Review Triage Log), `32c84dc9` (DW-NEW-6.4-1), `e8a2d8dd` (ostatni commit przed bramką; kod i schemat bez zmian od `ed8b35bc`).

**Zmiany.**
- `tools/test-coverage-map.ps1`: `Get-ItemProblems` przyjmuje `run` jako tekst (bez zmian) albo listę (pusta, element nie-tekst/pusty/`$null`, duplikat ordynalny przez `HashSet[string]` z `StringComparer.Ordinal`); inna wartość to `run must be a string or a list of strings`. Reguła prefiksu w `Get-CoverageMapReport` biegnie dla każdego elementu tekstowego listy (`run element <n> must start with tools/<check>.ps1`, n od 1; licznik `$callPosition`, osobny od licznika pozycji mapy). Pomoc skryptu ma nową linię o liście. 13 nowych przypadków self-testu (12 z I/O Matrix i `run-list-keeps-item-numbers`): 142 → 155 przypadków w obu edycjach.
- `tools/coverage-map.schema.md`: wiersz `reason` ma zdanie AD-22 dosłownie (1 trafienie); wiersz `run` ma typ `string or list of strings` i regułę listy z wynikiem najgorszym (AD-22); wiersz `schemaVersion` ma regułę wersji z Design Notes (wartość `1`).

**Decyzja (auto).** `schemaVersion` zostaje 1 (Design Notes). Powód zapisany w schemacie; czytelnicy poniżej.

**Czytelnicy `run` (grep na końcowym commicie).** `Select-String '\.run\b'` w `tools/`, `tests/`, `web/`, `src/` (`*.ps1 *.psm1 *.cs *.mjs *.ts`, bez `node_modules`, `bin`, `obj`): pole `run` pozycji mapy czyta tylko `tools/test-coverage-map.ps1` (`Get-ItemProblems` i reguła prefiksu w `Get-CoverageMapReport`; reszta trafień to przypadki self-testu tego pliku). `Get-MapExclusions` (`tools/check-netflix-dpad/verdict.ps1`) czyta `id` i `excluded`; `CoverageMapTestScriptTests.cs` czyta `tests`. Czytelnika w Node nie ma. `tools/live-run.ps1` nie istnieje (wpis 6).

**Kto czyta `tools/coverage-map.schema.md`.** Żaden test ani krok bramki; nazywa go tylko pomoc `tools/test-coverage-map.ps1`. Zdanie i ASCII sprawdzają komendy z `## Verification`.

**Przegląd.** 4 soczewki (blind-hunter, edge-case-hunter, verification-gap, intent-alignment), jeden bieg: 1 poprawka (patch, medium: kolizja licznika `$position`), reszta odrzucona z powodem w `## Review Triage Log`. `followup_review_recommended: false` (zero poprawek `high`, jedna `medium`).

**Czerwony test spoza zmiany.** Bieg 2 `dotnet test` miał jeden czerwony test, `RunGatesSelfTestPart3Tests.The_part_of_the_self_test_of_the_gate_exits_0_and_runs_each_of_its_cases_once` (przypadek `step-timeout`, plik wyjścia zajęty przez inny proces; `tools/run-gates.ps1` nie jest zmieniony przez ten bilet). Wpis `DW-NEW-6.4-1` (severity low, poza `deferred` planu zgodnie z regułą: tylko `medium` i `high`), potem bieg 3 na tym samym kodzie: zielony.

**Bramka (`tools/run-gates.ps1`, commit `e8a2d8dd`).** `GATE PASS`; log `%TEMP%\mediastation-briefs\6.4-dev-gate.log`. Suma kroków 1186 s, plus czekanie na mutex bramki (inny bieg go trzymał). Linie: `DOTNET passed=6417 failed=0 skipped=0 desktopExcluded=110`; `RUNNER dotnet passed=3807`, `vitest passed=2476`, `vitest-edge passed=111`, `node passed=131`, `selftest passed=5138`, `check passed=1454 failed=0 skipped=16`; `MAP covered=33 live-only=252 gap=0`. Kroki (wszystkie PASS): dotnet-test, dotnet-list-desktop, npm-ci, npm-contracts, npm-build-shell, npm-typecheck, npm-test, npm-test-edge, selftests, check-checks-module [5.1] i [7], check-run-entries, check-dpad-verdict, check-watch-keys-prompt, check-dpad-title-steps, check-dpad-login-step, check-log-append (każdy [5.1] i [7]), coverage-map. Log bramki ma tylko linie kroków, bez listy przypadków `check-checks-module.ps1` (lista przypadków jest w jego własnym biegu; w bramce `check` passed=1454 skipped=16).

## Plan Change Log

## Review Triage Log

### 2026-12-12 — Review pass
- verdicts: 12 findings — high 0, medium 1, low 5, false 6, maybe-false 0 (blind-hunter 6 shares the row of edge-case-hunter 2, blind-hunter 8 the row of edge-case-hunter 4, so there are 10 rows; blind-hunter 6 and 8 are `low`, blind-hunter 1, 2, 3, 4, 5 and 7 are `false`)
- lenses: blind-hunter (8 findings), edge-case-hunter (4), verification-gap (0), intent-alignment (descriptive report, 0 findings: it names no defect; its divergences are the points that the ticket gives to entry 5 and 6)
- findings:
  - `[medium]` `[patch]` edge-case-hunter 1: `$position` of the new prefix branch (test-coverage-map.ps1, `Get-CoverageMapReport`) reuses the counter of the item loop, so the item numbers in `map: item N` lines after a list `run` are wrong — verified in the code (the loop sets `$position` at the item loop start and the new branch reset it to 0). Fix: variable renamed to `$callPosition`; new case `run-list-keeps-item-numbers` (red with the old name, green with the new one; 5.1 and 7).
  - `[low]` `[reject]` edge-case-hunter 2 and blind-hunter "element hygiene": duplicates that differ only by white space pass as different calls — the plan and AD-22 say ordinal and the ticket says "bez duplikatów" on the text; a trimmed compare would add a rule that the plan does not give, and no call of this kind exists in the map.
  - `[low]` `[reject]` edge-case-hunter 3: `run: []` fails on a `covered` item while `run: ""` passes — the plan's matrix says an empty list is `FAIL` and the text row keeps its old rule; an empty `run` on a covered item has no reader. The fix adds a branch with no use.
  - `[low]` `[reject]` edge-case-hunter 4 and blind-hunter "prefix rule duplicated": the class path of a list has only a positive case; the element-text rule is in `Get-ItemProblems`, which has no path split, so the negative cases already cover it. A helper for the prefix test would be more code than the two lines it replaces.
  - `[false]` `[reject]` blind-hunter 1 (readers of `run` not checked): the Code Map and the grep in `## Implementation Notes` list the readers; only the map test reads `run`, and verification-gap checked the same.
  - `[false]` `[reject]` blind-hunter 2 (`schemaVersion` rule vague): the text is the one the plan fixes in Design Notes; the readers are named in the Design Notes and the schema row says "a reader of this file in the repository".
  - `[false]` `[reject]` blind-hunter 3 (result order is not tested): the order is schema text only; the script of the run (entry 6) uses it, and the ticket says that explicitly.
  - `[false]` `[reject]` blind-hunter 4 (`reason` sentence has no check): the sentence is required literally by the ticket; the plan's `## Verification` counts it with a command, and the ticket forbids a rule that reads `reason` at `covered`.
  - `[false]` `[reject]` blind-hunter 5 (`run-not-string` passes by accident): the matrix row says the old text is the start of the new text; `run-object` pins the new wording.
  - `[false]` `[reject]` blind-hunter 7 (two spellings of one call): the matrix has the case `run-list-one-call` as valid.

## Design Notes

**`schemaVersion` zostaje 1 (2026-12-12 (auto), plan 6.4).** Lista w `run` to zmiana addytywna: tekst dalej jest poprawny, a żadna pozycja mapy nie ma listy aż do wpisu 5. Jedyny czytelnik pola `run` w repo to test mapy, który przyjmuje oba kształty w tym samym commicie. Pozostali czytelnicy mapy nie czytają `run` i parsują tablicę bez błędu: `Get-MapExclusions` (PowerShell 5.1 i 7), testy C# (`System.Text.Json`); czytelnika w Node nie ma. Skrypt biegu (wpis 6) powstaje już ze schematem listy. Stary czytnik, który odrzuca listę, to tylko starsza wersja testu mapy w starszym checkoucie, a ta czyta swoją własną mapę. Podniesienie wersji wymusiłoby zmianę `schemaVersion must be the number 1` i przypadków `wrong-schema-version`/`schema-version-*` bez zysku. Tekst wiersza `schemaVersion`, który trafia do schematu: „Required. It is `1`. A change that a reader of this file in the repository cannot read raises it. A change that every reader reads (for example `run` as a list, ticket 6.4, or a new sentence in a rule) does not.” AD-22 mówi to samo o zdaniu `reason` („Wersja schematu się nie zmienia, bo pola i ich typy są te same”).

**PowerShell 5.1 i JSON.** `ConvertFrom-Json` w 5.1 daje dla tablicy JSON `Object[]` (także pustej i jednoelementowej), więc test `-is [System.Array]` działa w obu edycjach, jak dla `tests`. Przypadki `copy` budują listę literałem `@(...)` w scriptblocku `Change`; przypadek `run-list-one-call` dowodzi, że `ConvertTo-Json -Depth 6` w 5.1 zapisuje listę jednoelementową jako tablicę, nie jako tekst. Gdy 5.1 zapisze ją inaczej, przypadek jest czerwony w 5.1, a builder poprawia budowę kopii, nie regułę.

## Verification

**Commands:**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1 -SelfTest` -- expected: `PASS` każdego przypadku, `SELFTEST PASS: <n> cases`, kod 0 (Windows PowerShell 5.1).
- `pwsh -NoProfile -File tools/test-coverage-map.ps1 -SelfTest` -- expected: to samo w PowerShell 7.
- W narzędziu PowerShell (wzorzec w apostrofach, więc backticki są dosłowne): `@(Select-String -Path tools/coverage-map.schema.md -SimpleMatch -Pattern 'Optional for `covered`; there it names the live rest, the part that no L0-L4 test sees, and a `covered` item with such a reason meets R2 (gap=0).').Count` -- expected: `1`, a trafiona linia to wiersz `| `reason` | ...`.
- W narzędziu PowerShell: `foreach ($f in 'tools/coverage-map.schema.md','tools/test-coverage-map.ps1') { $b = [IO.File]::ReadAllBytes((Resolve-Path $f)); "$f bom=$($b.Length -ge 3 -and $b[0] -eq 0xEF -and $b[1] -eq 0xBB -and $b[2] -eq 0xBF) nonascii=$(@($b | Where-Object { $_ -gt 0x7F }).Count)" }` -- expected: oba pliki `bom=False nonascii=0`.
- `git diff --stat d7b68e479a5b88827adfb165ebfd7495264a61f5 -- tools/coverage-map.json` -- expected: pusto (mapa bez zmian).
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- expected: zielone; cały wynik w pliku logu, ścieżka i nazwy czerwonych testów w `## Implementation Notes`.
- `tools/run-gates.ps1` (w tle, limit co najmniej 45 min; ok. 1200 s na ALDER plus czekanie na mutex bramki) -- expected: ostatnia linia `GATE PASS`, linia `MAP covered=33 live-only=252 gap=0`.

**Command record** (ALDER, 2026-12-12; kod i schemat bez zmian od `ed8b35bc`):
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1 -SelfTest` (5.1) -- exit 0, `SELFTEST PASS: 155 cases`, na `ed8b35bc`.
- `pwsh -NoProfile -File tools/test-coverage-map.ps1 -SelfTest` (7) -- exit 0, `SELFTEST PASS: 155 cases`, na `ed8b35bc`. Przypadek `run-list-keeps-item-numbers` jest czerwony ze starą nazwą licznika (sprawdzone w kopii roboczej, potem przywrócone).
- `Select-String ... -SimpleMatch` zdania AD-22 w schemacie -- `1`; trafiona linia to wiersz `reason`.
- BOM i bajty > 0x7F: `tools/coverage-map.schema.md bom=False nonascii=0`, `tools/test-coverage-map.ps1 bom=False nonascii=0`.
- `git diff --stat d7b68e47 -- tools/coverage-map.json` -- pusto.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- bieg 1 (przed poprawką z przeglądu, zastąpiony): exit 0, `%TEMP%\mediastation-briefs\6.4-dev-test-1.log`. Bieg 2 (`ed8b35bc`): exit 2, 1 czerwony z 6417: `RunGatesSelfTestPart3Tests.The_part_of_the_self_test_of_the_gate_exits_0_and_runs_each_of_its_cases_once` (DW-NEW-6.4-1), `%TEMP%\mediastation-briefs\6.4-dev-test-2.log`. Bieg 3 (`32c84dc9`, ten sam kod): exit 0, total 6417, failed 0, `%TEMP%\mediastation-briefs\6.4-dev-test-3.log`.
- `tools/run-gates.ps1` (w tle, limit 55 min) na `e8a2d8dd` -- `GATE PASS`, `MAP covered=33 live-only=252 gap=0`.
**Live (not-applicable: live checks off):**
- Brak pozycji żywej w tym bilecie: zmiana dotyczy tylko schematu i testu mapy; skrypt biegu, który czyta listę `run`, powstaje we wpisie 6. Każda pozycja żywa: `not-applicable`, powód `live checks off`.
</content>
</invoke>

## Auto Run Result

Etap dev (bmad-build-auto, route `full`, review `thorough`), maszyna ALDER (2026-12-12), baza `d7b68e479a5b88827adfb165ebfd7495264a61f5`. Status: `built`.

**Zmiana.** Pole `run` pozycji mapy pokrycia przyjmuje tekst albo niepustą listę tekstów (bez duplikatów, każdy element z regułą prefiksu pojedynczego `run`) w schemacie i w teście mapy; wiersz `reason` ma zdanie AD-22 dosłownie; `schemaVersion` zostaje 1 (decyzja (auto) w Design Notes).

**Pliki.**
- `tools/test-coverage-map.ps1` -- reguły listy w `Get-ItemProblems`, reguła prefiksu na element, pomoc, 13 nowych przypadków self-testu (155 w sumie).
- `tools/coverage-map.schema.md` -- wiersze `reason`, `run`, `schemaVersion`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- `DW-NEW-6.4-1` (flaky samotest bramki `step-timeout`, low).
- ten plan -- Implementation Notes, Review Triage Log, zapis weryfikacji.

**Przegląd.** 12 znalezisk z 4 soczewek: poprawki 1 (medium, kolizja licznika `$position`; naprawiona i z przypadkiem `run-list-keeps-item-numbers`), odroczone 0, odrzucone 11 z powodem w `## Review Triage Log`. Zalecenie przeglądu następnego: `false` (poprawki: `high` 0, `medium` 1).

**Weryfikacja.** Self-test w 5.1 i 7: `SELFTEST PASS: 155 cases`. `dotnet test --filter "Category!=Desktop"`: bieg 3 zielony (6417/6417); bieg 2 miał 1 czerwony poza zmianą (DW-NEW-6.4-1). Bramka: `GATE PASS`, `MAP covered=33 live-only=252 gap=0`, `DOTNET passed=6417`. Pozycje żywe: `not-applicable`, powód `live checks off`. Szczegóły w `## Implementation Notes` i `## Verification`.

**Ryzyka resztkowe.** Reguła „wynik pozycji to najgorszy z wywołań” jest tylko tekstem schematu; skrypt biegu (wpis 6) ją wykona. Żadna pozycja mapy nie ma jeszcze listy (wpis 5).