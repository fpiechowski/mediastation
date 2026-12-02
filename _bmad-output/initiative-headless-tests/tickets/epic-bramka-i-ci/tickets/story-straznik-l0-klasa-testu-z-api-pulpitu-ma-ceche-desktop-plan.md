---
title: 'Strażnik L0: klasa testu z API pulpitu ma cechę Desktop'
type: feature
ticket: '2'
created: '2026-12-02'
status: built
baseline_revision: 'c0b5c1c266b9bbc2e8d5722e46a1038ef3b8373f'
route: full
route_source: pinned
risk: low
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
context:
  - '{project-root}/tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs'
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** Cecha `[Trait("Category", "Desktop")]` stoi dziś ręcznie na 10 klasach `MediaStation.App.Tests` (DW-344). Nic nie pilnuje, że nowa klasa z API pulpitu ją dostanie. Bez cechy taki test biegnie w bramce, w CI pada albo na maszynie agenta bierze foreground. Także `Assert.Skip*` może dziś stać w klasie bez cechy, a bramka nie widzi pominięć (DW-347).

**Approach:** Strażnik L0 z AD-20: nowa klasa testów w `tests/MediaStation.Core.Tests` (wzór `ReleaseWorkflowTests`, czyta pliki źródłowe) czyta każdy plik `.cs` w `tests/MediaStation.App.Tests` i daje porażkę, gdy plik używa API z zamkniętej listy, a jego klasa testowa nie ma cechy, oraz gdy `Assert.Skip*` stoi w klasie bez cechy. Logika strażnika to czysta funkcja na tekście źródła, więc testy w pamięci dowodzą, że łapie wadę. Pomiar DW-301 dostaje `Explicit = true`.

## Boundaries & Constraints

**Always:**
- Strażnik leży w `MediaStation.Core.Tests` i sam nie ma cechy `Desktop` (Decision 2026-12-02 (auto), Sofia): biegnie w bramce `Category!=Desktop`.
- Zamknięta lista API stoi w jednej stałej w klasie testu. Lista: `SendInput`, `keybd_event`, `SetForegroundWindow`, `SetWindowsHookEx` (także z sufiksem, np. `SetWindowsHookExW`), pokazanie okna (`ShowWindow`, `ShowWindowAsync`, wywołanie `.Show()`, wywołanie `.ShowDialog(`), `notepad`.
- Nazwy API (identyfikatory) szuka w kodzie bez komentarzy i bez treści literałów. `notepad` szuka bez rozróżniania wielkości liter w kodzie i w treści literałów (`"notepad.exe"`), nie w komentarzach.
- Wykrycie API idzie po pliku; wymóg cechy idzie po każdej klasie testowej najwyższego poziomu w tym pliku (klasa, której ciało ma `[Fact` albo `[Theory`). Typ zagnieżdżony należy do swojej klasy najwyższego poziomu.
- `Assert.Skip*` (`Skip`, `SkipWhen`, `SkipUnless`) wolno tylko wtedy, gdy klasa najwyższego poziomu, która zawiera wywołanie, ma cechę.
- Cecha liczy się tylko z atrybutów klasy (także w liście `[Collection("X"), Trait("Category", "Desktop")]` i jako `Xunit.Trait`), nie z atrybutu metody.
- Komunikat porażki nazywa plik (ścieżka względna od `tests/MediaStation.App.Tests`) i klasę; dla `Assert.Skip*` także numer linii. Kod, nazwy testów, komunikaty i komentarze po angielsku.
- Strażnik na prawdziwych plikach daje porażkę, gdy nic nie znalazł (lekcja P2 retro): zero plików, zero plików z API z listy albo zero klas z cechą.

**Never:**
- Nie zmieniać kodu produkcyjnego (`src/`) ani innych testów App.Tests niż pomiar DW-301.
- Nie dodawać cechy `Desktop` do klasy, która dziś jej nie ma (strażnik ma przejść od razu).
- Nie dzielić projektu testów i nie dodawać projektu, który się nie kompiluje, jako dowodu.
- Nie uruchamiać testów `Category=Desktop`, aplikacji, Edge ani `tools/check-*` (live checks off).
- Nie zmieniać `merge_checks`, workflow ani skryptu bramki (tickety 4–10).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| SendInput bez cechy | źródło: klasa `Foo` z `[Fact]` i `PInvoke.SendInput(...)`, bez cechy | 1 naruszenie z nazwą pliku i `Foo` | porażka testu |
| SendInput z cechą | ta sama klasa z `[Trait("Category", "Desktop")]` | 0 naruszeń | brak |
| Każde API z listy | po jednym fragmencie: `keybd_event(`, `PInvoke.SetForegroundWindow(h)`, `PInvoke.SetWindowsHookEx(`, `PInvoke.ShowWindow(h, ...)`, `window.Show();`, `window.ShowDialog();`, `Process.Start("notepad.exe")` w klasie bez cechy | po 1 naruszeniu na fragment | porażka testu |
| Skip bez cechy | klasa bez cechy z `Assert.Skip("x")`, osobno `Assert.SkipWhen(` i `Assert.SkipUnless(` | naruszenie z plikiem, klasą i linią | porażka testu |
| Skip w typie zagnieżdżonym klasy z cechą | jak `ForegroundTextSinkNotepadTests` (pomocnik `private sealed class` wewnątrz) | 0 naruszeń | brak |
| API w klasie pomocniczej obok klasy testowej | plik: `class Helper` z `SendInput` i `class FooTests` z `[Fact]`, bez cechy | naruszenie dla `FooTests` | porażka testu |
| API tylko w komentarzu | `/// no <c>SendInput</c>`, `// SetForegroundWindow`, `/* notepad */` (jak `InputHubOskBackTests`) | 0 naruszeń | brak |
| Nazwa tylko podobna | `showDialog: _ => ...` (jak `ShellStartFailureTests`), `SWP_SHOWWINDOW`, `"SendInput failed"` w literale | 0 naruszeń | brak |
| Cecha na metodzie, nie na klasie | `[Fact, Trait("Category", "Desktop")]` na metodzie z `SendInput` | naruszenie dla klasy | porażka testu |
| Literały mylące parser | `@"a}b"`, `"""{ // """`, `$"{x}}}"`, `'{'` przed klasą | klasy i ich granice wykryte dobrze | brak |
| Prawdziwe pliki dziś | 38 plików App.Tests, 10 klas z cechą | 0 naruszeń; liczniki plików, plików z API i klas z cechą > 0 | porażka z listą naruszeń |

</intent-contract>

## Code Map

- `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs` -- wzór: czyta pliki repo, `FindRepoRoot()` szuka `MediaStation.slnx` od `AppContext.BaseDirectory` (linie 318–329; skopiować jako prywatną metodę, każda klasa Core.Tests ma własną). Komunikaty asercji jako zdania; „guard that found nothing must fail” (linia 220).
- `tests/MediaStation.App.Tests/*.cs` -- 38 plików, bez podfolderów, bez `partial class`, każdy z `namespace X;` (file-scoped). `MessageOnlyWindow.cs` i `StaThread.cs` nie mają testów ani API z listy. Literały verbatim i raw występują (99 linii), więc lekser musi je znać.
- 10 klas z cechą (atrybut tuż nad klasą, czasem z `[Collection(...)]` nad nim): `ForegroundTextSinkNotepadTests`, `InputHubPointerProbeTests`, `OskKeyShapeTests`, `OskWindowCornerClickTests`, `OskWindowCornerHoverTests`, `OskWindowHarnessTests`, `OskWindowHintTests`, `OskWindowHitTestTests`, `OskWindowPlacementTests`, `WindowManagerProbeHarnessTests`.
- Pułapki fałszywych trafień dziś: `InputHubOskBackTests.cs:18` (`SendInput` w komentarzu `///`, klasa bez cechy), `ShellStartFailureTests.cs:20,44` (`showDialog:` jako nazwany argument), `OskWindowCornerHoverTests.cs:96` (`SWP_SHOWWINDOW`).
- `Assert.Skip*` dziś: `ForegroundTextSinkNotepadTests.cs` (linie 185, 308, 801, 862, 922, 929, 971, 980, 985; część w typach zagnieżdżonych, np. `SinkOnQueue` od linii 811, `NotepadWindow` od 1201), `OskWindowHitTestTests.cs:339` (`Assert.SkipWhen`), `WindowManagerProbeHarnessTests.cs:27`. Wszystkie w klasach z cechą.
- `tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs:293-310` -- `Dw301_burst_measurement_opt_in` ma dziś `[Fact]` bez `Explicit`; doc comment kończy się „Run it with the filter of this method only; it changes nothing of the regular run beyond one skipped test.” `Assert.Skip` przy braku `MEDIASTATION_DW301_RUNS` zostaje.
- xUnit `xunit.v3` 4.0.2 w obu projektach, runner Microsoft.Testing.Platform (`global.json`); `Explicit` nie jest dziś nigdzie użyte. `<Using Include="Xunit" />` jest w csproj.
- Nie zmieniać: `src/**`, csproj, `global.json`, `_bmad/custom/fp-lead-core.toml`, `.github/workflows/*`.

## Tasks & Acceptance

**Execution:**
- [x] `tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs` -- `[Fact]` nad `Dw301_burst_measurement_opt_in` na `[Fact(Explicit = true)]`; ostatnie zdanie doc comment zmienić na: zwykły bieg go nie uruchamia (Explicit); uruchamia go wywołanie po nazwie z opcją explicit xUnit (`--explicit on`) -- AD-20: pomiar nie biegnie w L5.
- [x] `tests/MediaStation.Core.Tests/DesktopTraitGuardTests.cs` -- nowy plik: `public class DesktopTraitGuardTests` z (a) stałą zamkniętej listy API, (b) czystą funkcją `Check(string relativePath, string source)` zwracającą listę komunikatów naruszeń, z lekserem C# (komentarze `//`, `///`, `/* */`; literały zwykłe, verbatim `@"`, raw `"""`, interpolowane z zagnieżdżonymi klamrami i literałami, znakowe) i podziałem na klasy najwyższego poziomu przez liczenie klamer, (c) testami na prawdziwych plikach App.Tests: `Every_app_test_class_whose_file_uses_a_desktop_api_has_the_Desktop_trait` i `Assert_Skip_is_called_only_in_a_class_with_the_Desktop_trait`, (d) testami w pamięci dla każdego wiersza macierzy I/O, (e) `The_DW301_measurement_is_explicit` (czyta źródło: atrybut metody `Dw301_burst_measurement_opt_in` to `[Fact(Explicit = true)]`) -- strażnik L0 z AD-20 i dowód na źródle w pamięci.
- [x] `_bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/tickets/story-straznik-l0-klasa-testu-z-api-pulpitu-ma-ceche-desktop-plan.md` (`## Implementation Notes`) -- zapisać nazwy wszystkich testów strażnika i dosłowne komunikaty asercji (Verify 4).

**Acceptance Criteria:**
- Given drzewo z obu zadaniami, when biegnie raz `dotnet test MediaStation.slnx --filter "Category!=Desktop"` w katalogu repo, then exit 0, 0 czerwonych, a testy `DesktopTraitGuardTests` są w wyniku wśród wykonanych (Verify 1, 3).
- Given źródło w pamięci z klasą z `SendInput` bez cechy, when test strażnika woła `Check`, then wynik ma naruszenie z nazwą klasy i pliku; ta sama klasa z cechą daje 0 naruszeń; `Assert.Skip` w klasie bez cechy daje naruszenie (Verify 2).
- Given tymczasowo usunięta cecha z jednej klasy App.Tests (np. `OskKeyShapeTests`), when biegnie `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~DesktopTraitGuardTests"`, then test na prawdziwych plikach pada z komunikatem, który nazywa `OskKeyShapeTests.cs` i `OskKeyShapeTests`; po przywróceniu cechy przechodzi. Zmiana nie zostaje w commicie.
- Given zbudowany `MediaStation.App.Tests`, when biegnie jego exe z `--help` (bez testów), then pomoc wymienia opcję `--explicit`, której nazwę podaje doc comment pomiaru DW-301.

## Implementation Notes

Dev stage ran on ALDER (2026-12-02), base `c0b5c1c266b9bbc2e8d5722e46a1038ef3b8373f` (ancestor of HEAD, checked).

**Files touched**
- `tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs` -- `Dw301_burst_measurement_opt_in` is now `[Fact(Explicit = true)]`; doc comment says an ordinary run does not start it and that `--explicit on` runs it by name. `Assert.Skip` stays.
- `tests/MediaStation.Core.Tests/DesktopTraitGuardTests.cs` -- new. No `Desktop` trait on it (runs in the gate).

**Design as built.** `DesktopApis` (one constant array) is the closed list. `Lex` builds two views of the source with the same offsets: `Code` (comments and literal text blanked) and `Full` (comments blanked only). The lexer knows `//`, `///`, `/* */`, char, regular, verbatim, raw (`"""`, `$$"""`) and interpolated strings with holes (nested strings and braces). Types come from a regex on `Code` plus brace matching; a type inside another type's body is nested. The class header (attributes, modifiers) is the `Full` text between the last `;`, `{` or `}` and the keyword. `Analyze` returns apis, top-level types, skip calls and violations; `Check` joins the violations.

**Decisions**
- `notepad` is a case-insensitive substring of `Full` (code and literal text, not comments), as the contract says. Today only `ForegroundTextSinkNotepadTests` (has the trait) matches it.
- `.Show()` is the regex `\.\s*Show\s*\(\s*\)`; `.ShowDialog(` is `\.\s*ShowDialog\s*\(`. `Assert.Skip*` is `\bAssert\s*\.\s*Skip(When|Unless)?\s*\(`; a call outside any top-level type counts as a violation with class `(none)`.
- Real-file reader skips `bin/` and `obj/`.
- Task 1's doc comment: kept both facts (not run by default; `--explicit on`). Under `dotnet test` the option is `--explicit on|off|only` (`dotnet test --help` lists it). The App.Tests exe `--help` (xUnit native runner) lists it as `-explicit <option>` with a single dash, so AC 4's literal `--explicit` is the `dotnet test` spelling.

**Tests of the guard (41 cases after the review patches, all in `DesktopTraitGuardTests`)**
- Real files: `Every_app_test_class_whose_file_uses_a_desktop_api_has_the_Desktop_trait`, `Assert_Skip_is_called_only_in_a_class_with_the_Desktop_trait`, `The_DW301_measurement_is_explicit`.
- In memory: `A_class_that_calls_SendInput_without_the_trait_is_a_violation`, `The_same_class_with_the_trait_is_not_a_violation`, `Each_API_of_the_closed_list_is_a_violation_in_a_class_without_the_trait` (10 InlineData), `Assert_Skip_in_a_class_without_the_trait_is_a_violation_with_the_line` (3), `Assert_Skip_in_a_nested_type_of_a_class_with_the_trait_is_not_a_violation`, `A_desktop_api_in_a_helper_class_makes_the_test_class_next_to_it_a_violation`, `A_desktop_api_only_in_a_comment_is_not_a_violation`, `A_name_that_only_looks_like_an_API_is_not_a_violation`, `The_trait_on_a_method_does_not_count_for_the_class`, `The_trait_counts_in_each_form_of_a_class_attribute` (3), `A_literal_that_looks_like_code_does_not_confuse_the_class_boundaries`, `A_type_nested_in_a_class_belongs_to_that_class_and_a_record_without_a_body_ends_at_the_semicolon`, `The_DW301_check_tells_an_explicit_method_from_one_that_is_not`.
- Added by the review patches: `A_test_attribute_in_any_position_of_the_list_makes_a_test_class` (5), `Only_the_test_class_without_the_trait_is_a_violation_when_a_file_has_two`, `A_desktop_api_inside_an_interpolated_or_verbatim_string_is_not_a_violation` (3), `A_desktop_api_in_a_hole_of_an_interpolated_string_is_a_violation`, `A_source_with_CRLF_line_ends_gives_the_same_result_and_the_right_line`, `Assert_Skip_outside_every_class_is_a_violation_named_none`.

**Assertion messages (verbatim)**
- `the guard found no .cs file in tests/MediaStation.App.Tests`
- `the guard found no file that uses an API of the closed list; the list or the reader is broken`
- `the guard found no test class with the Desktop trait; the reader is broken`
- `A test class of a file that uses a desktop API must have [Trait("Category", "Desktop")]:` + one line per violation, e.g. `OskKeyShapeTests.cs: class OskKeyShapeTests uses .Show() but has no [Trait("Category", "Desktop")]`
- `the guard found no Assert.Skip call; the reader is broken`
- `Assert.Skip* (the gate does not see skips, DW-347) is allowed only in a class with [Trait("Category", "Desktop")]:` + one line per violation, e.g. `Foo.cs: class Foo calls Assert.Skip at line 12 but has no [Trait("Category", "Desktop")]`
- `Dw301_burst_measurement_opt_in must be [Fact(Explicit = true)]: the measurement does not run in L5 (AD-20)`

## Plan Change Log

## Review Triage Log

### 2026-12-02 — Review pass
- verdicts: 26 findings — high 0, medium 4, low 16, false 6, maybe-false 0
- findings (Blind Hunter, 12):
  - `[medium]` `patch` Test class detection misses `[Trait(..), Fact]`, `[FactAttribute]`, `[SkippableFact]` — verified: the regex needed `Fact` right after `[`, so such a class got `IsTest == false` and passed with an API. Fixed: `TestAttribute` is `[\[,]\s*(?:Xunit\.)?\w*(?:Fact|Theory)(?:Attribute)?\b`; test `A_test_attribute_in_any_position_of_the_list_makes_a_test_class` (5 cases).
  - `[low]` `defer` `Assert.Skip` rule misses `[Fact(Skip = ...)]`, `using static` skips — real, but the intent names `Assert.Skip*` only; deferred (a wider skip rule is a change of the contract).
  - `[medium]` `patch` Sanity checks on real files too weak (no assertion that any class is a test class) — verified: `IsTest` broken everywhere would give no violation and pass the three `> 0` checks. Fixed: the third check counts `IsTest && HasTrait`; message `the guard found no test class with the Desktop trait; the reader is broken`. An exact 10 is not asserted: it would break on a new class with the trait (rejected as brittle).
  - `[low]` `reject` Closed list is narrow (`.Show(owner)`, `SetWindowPos`, `SendKeys`) — the intent fixes the list; extending it is a ticket of its own. The `.Show()` of a test double forcing the trait is loud and rare.
  - `[low]` `defer` Helper in another file and `partial class` stay outside the guard — documented in Design Notes; no such file today (`MessageOnlyWindow.cs`, `StaThread.cs` have no listed API).
  - `[low]` `reject` `IsExplicit` couples to `void`, `[^\]]*` stops at `]` in a literal — the one real method is `public void` with `[Fact(Explicit = true)]`; a change fails loudly in `The_DW301_measurement_is_explicit`.
  - `[low]` `patch` Lexer gaps untested (`$@"`, `@$"`, CRLF, `Assert.Skip` outside a class, two classes in a file) — fixed with tests, no change of code: `A_desktop_api_inside_an_interpolated_or_verbatim_string_is_not_a_violation`, `A_desktop_api_in_a_hole_of_an_interpolated_string_is_a_violation`, `A_source_with_CRLF_line_ends_gives_the_same_result_and_the_right_line`, `Assert_Skip_outside_every_class_is_a_violation_named_none`, `Only_the_test_class_without_the_trait_is_a_violation_when_a_file_has_two`.
  - `[low]` `patch` Doc comment of DW-301 names only `--explicit on` — fixed: it now names the `dotnet test` and exe spellings and says `MEDIASTATION_DW301_RUNS` is still needed. AC 4's `--explicit` in the plan is not edited here (a fix that edits the plan is rejected); it goes under Open.
  - `[false]` `reject` DW-301 has two ways off, the second silent — the doc comment already says the method skips without `MEDIASTATION_DW301_RUNS`; unchanged behaviour.
  - `[false]` `reject` Plan file state contradicts itself (status, Auto Run Result, `[ ]` tasks) — fix edits the plan; the finalize step rewrites them.
  - `[low]` `reject` Failure messages carry no line for an API violation — the contract asks for a line only for `Assert.Skip*`; the message names file and class.
  - `[low]` `patch` Scan covers one project; path literal duplicated — scope is the intent's (App.Tests only). The duplicate literal is fixed: `AppTestsRoot()` uses `AppTestsFolder`.
- findings (Edge Case Hunter, 10):
  - `[medium]` `patch` Test attribute not first in its list / derived attribute — same root cause as the first Blind Hunter row; fixed together.
  - `[low]` `defer` Public nested test class inside a class with the trait has no own trait — real in xUnit (traits are not inherited into nested classes), but the contract says a nested type belongs to its top-level class; no such class today.
  - `[low]` `defer` Derived class without `[Fact]` of its own, tests inherited — rare; the matrix defines a test class as one whose body has `[Fact`/`[Theory`.
  - `[low]` `reject` `.Show(` with arguments, `MessageBox.Show` — the contract's list has `.Show()` only.
  - `[low]` `defer` `Skip` as attribute property or bare `Skip()` — same as the Blind Hunter row.
  - `[false]` `reject` Local variable `record` makes a bogus type `in` — the bogus span sits inside a class body, so it is nested and dropped; the paren counter goes negative and finds no body, so it ends as a body-less span. No wrong result.
  - `[low]` `reject` `notepad` in an identifier flags a class — the contract says `notepad` in code and literals; loud and rare.
  - `[low]` `defer` P/Invoke helper in a file without tests — same as the Blind Hunter row.
  - `[low]` `reject` `[assembly: Trait(...)]` before a class leaks into its header — contrived; the fix (parse only the attribute lists attached to the type) adds complexity for a case the repo does not have.
  - `[medium]` `reject` AC 4 `--explicit` vs `-explicit` in the exe help — the claim is true (recorded in Implementation Notes); the fix is a change of the plan's AC, which this build does not edit. Under Open.
- findings (Verification Gap Reviewer, 0): none.
- findings (Intent Alignment Auditor, 4):
  - `[false]` `reject` In-memory tests do not exercise the assertion wiring of the real-file tests — the wiring is `Assert.True(violations.Length == 0, message)`; AC 3 proves it by a temporary removal of the trait (record row 3, repeated after the patches).
  - `[false]` `reject` Presence of the guard in the gate run is inferred — closed by record row 7 (41 guard tests listed under the gate filter).
  - `[false]` `reject` The exact count of 10 trait classes is not asserted — see the Blind Hunter row; the `> 0` checks and the red proof are the contract's.
  - `[low]` `reject` The permanent `The_DW301_measurement_is_explicit` goes beyond the ticket text — the plan's task list asks for it.

## Design Notes

Dlaczego wykrycie po pliku, a wymóg po klasie: w `ForegroundTextSinkNotepadTests.cs` P/Invoke stoi w typach zagnieżdżonych (`ForegroundHelper`, `ForegroundThief`), a klasa testowa woła je bez nazwy API we własnym ciele. Ticket mówi „plik używa API, a jego klasa testowa nie ma cechy”.

Dlaczego lekser, a nie `Contains`: `InputHubOskBackTests` ma `SendInput` w komentarzu i musi przejść bez cechy; klamry w literałach psułyby granice klas. Lekser zastępuje treść komentarzy i literałów spacjami (nowe linie zostają), więc pozycje i numery linii się zgadzają. Dwa widoki: kod z pustymi literałami (identyfikatory API, klamry, `[Fact`, `Assert.Skip`, atrybuty) i kod z literałami (`notepad`, argumenty `Trait`).

Granica strażnika: helper P/Invoke w osobnym pliku bez testów, wołany z klasy bez cechy w innym pliku, jest poza strażnikiem (dziś takiego nie ma; lista AD-20 jest po pliku).

Kształt komunikatu (przykład):

```text
OskKeyShapeTests.cs: class OskKeyShapeTests uses ShowWindow/.Show() but has no [Trait("Category", "Desktop")]
Foo.cs: class Foo calls Assert.Skip at line 12 but has no [Trait("Category", "Desktop")]
```

## Verification

**Commands:**
- `dotnet build tests/MediaStation.Core.Tests` -- expected: exit 0, 0 błędów.
- `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~DesktopTraitGuardTests"` -- expected: exit 0, wszystkie testy strażnika zielone (bieg celowany w trakcie pracy).
- Dowód czerwieni z AC 3 (cecha tymczasowo usunięta z `OskKeyShapeTests`, ten sam bieg celowany) -- expected: exit różny od 0, komunikat z `OskKeyShapeTests.cs` i `OskKeyShapeTests`; potem `git diff --quiet -- tests/MediaStation.App.Tests/OskKeyShapeTests.cs` -- expected: exit 0.
- `tests/MediaStation.App.Tests/bin/Debug/net10.0-windows/MediaStation.App.Tests.exe --help` -- expected: wynik wymienia `--explicit`.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` (raz, w katalogu repo; pełny wynik do pliku logu z briefu etapu, np. `%TEMP%\mediastation-briefs\2.2-dev-test-<k>.log`) -- expected: exit 0, 0 czerwonych; testy `DesktopTraitGuardTests` w wyniku. Zapisać polecenie, exit code, commit, liczby testów i ścieżkę logu.

**Live (not-applicable: live checks off):**
- Bieg testów `Category=Desktop` (10 klas App.Tests) i pomiar DW-301 z `--explicit on` -- `not-applicable`, powód `live checks off`.

**Record of the dev stage (ALDER, 2026-12-02; "commit" = HEAD `8103972c7e222d7f122745042fb6ddd2206926da` plus the uncommitted tree of this ticket; the final commit is named in the handoff):**

| # | Command | Exit | Result |
|---|---------|------|--------|
| 1 | `dotnet build tests/MediaStation.Core.Tests` | 0 | 0 errors (5 old CS8602 warnings in `OrchestratorLoopTests.cs`) |
| 2 | `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~DesktopTraitGuardTests"` | 0 | 29 passed, 0 failed, 0 skipped (before the review patches); 41 passed, 0 failed, 0 skipped (after them) |
| 3 | same run with the `[Trait("Category", "Desktop")]` line of `OskKeyShapeTests.cs` removed (temporary), before and after the review patches | 2 | 1 failed; message `OskKeyShapeTests.cs: class OskKeyShapeTests uses .Show() but has no [Trait("Category", "Desktop")]`; then `git checkout -- tests/MediaStation.App.Tests/OskKeyShapeTests.cs` and `git diff --quiet -- tests/MediaStation.App.Tests/OskKeyShapeTests.cs` exit 0 |
| 4 | `tests/MediaStation.App.Tests/bin/Debug/net10.0-windows/MediaStation.App.Tests.exe --help` | 2 (the runner returns 2 for `--help`) | lists `-explicit <option>` (on / off / only); `dotnet test --project tests/MediaStation.App.Tests --help` lists `--explicit` |
| 5 | `dotnet test MediaStation.slnx --filter "Category!=Desktop"` (first run, before the review patches) | 0 | 5788 passed, 0 failed, 0 skipped (App.Tests and Core.Tests assemblies); log `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\2.2-dev-test-1.log`; no red test |
| 6 | same command, again after the review patched code | 0 | 5800 passed, 0 failed, 0 skipped (5788 + 12 new guard tests); log `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\2.2-dev-test-2.log`; no red test |
| 7 | `dotnet test --project tests/MediaStation.Core.Tests --no-build --list-tests --filter "Category!=Desktop"`, count of `DesktopTraitGuardTests.` lines | 0 | 41: the guard tests are in the set that the gate filter selects (a listing, nothing ran) |

The guard tests are in Core.Tests, which the gate run covers. No Desktop test, app, Edge or `tools/check-*` ran. AC 4 literally: the exe lists `-explicit`, not `--explicit`; see Implementation Notes (Decisions).

## Auto Run Result

- Plan stage (earlier): `ready-for-dev`, ran on ALDER, route `full` (pinned), risk `low`; no test ran in that stage.
- Status now: `built`. Dev stage ran on ALDER (2026-12-02), base `c0b5c1c266b9bbc2e8d5722e46a1038ef3b8373f`; route `full`, review `thorough` (4 lenses).
- Change: new guard `DesktopTraitGuardTests` in Core.Tests (closed API list in one constant, C# lexer, class-level trait check, `Assert.Skip*` check, DW-301 explicit check; 41 tests, 3 on the real files); `Dw301_burst_measurement_opt_in` is `[Fact(Explicit = true)]`.
- Files: `tests/MediaStation.Core.Tests/DesktopTraitGuardTests.cs` (new), `tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs` (Explicit and doc comment), this plan.
- Review: 26 findings (medium 4, low 16, false 6). Patched: 2 medium entries (test-attribute detection in any list position; the sanity check counts test classes with the trait) and some low ones (extra lexer tests, DW-301 doc comment, path constant). Deferred (low, outside the intent): `[Fact(Skip = ...)]` and bare `Skip`, helper in another file and `partial`, nested public test class, derived class without its own `[Fact]`. Rejected with reasons: see the Review Triage Log.
- Follow-up review recommended: `true` (two medium entries patched). Unverified risk: the broadened `TestAttribute` (`\w*Fact` or `\w*Theory` after `[` or `,`) had no independent review; it can only make the guard stricter, not weaker.
- Verification: record under `## Verification` (rows 1-7). Final gate run `dotnet test MediaStation.slnx --filter "Category!=Desktop"` exit 0, 5800 passed, 0 failed, log `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\2.2-dev-test-2.log`. Red proof (trait removed from `OskKeyShapeTests`) exit 2, then restored (`git diff --quiet` exit 0). Live items: `not-applicable`, reason `live checks off`.
- Residual risks: AC 4 says `--explicit` in the exe help; the exe lists `-explicit` (xUnit native, single dash) and `dotnet test --help` lists `--explicit`; the AC text of the plan was not edited (under Open of the handoff). A P/Invoke helper in a separate file stays outside the guard (Design Notes).

## Independent review

Review 2.2 (`bmad-review`, full: lenses adversarial, edge-case-hunter with this plan as claims, verification-gap; editorial lenses not applicable to code), ran on ALDER, 2026-12-02, base `c0b5c1c266b9bbc2e8d5722e46a1038ef3b8373f` (ancestor of HEAD, checked). Diff reviewed: `master...53f0744` without `_bmad-output`. The earlier Review Triage Log and `also_consider` of Auto Run Result were not trusted; each finding below was weighed again.

**Findings: 24** (adversarial 14, edge-case-hunter 9, verification-gap 0). Overlap: 7 findings appear in both lenses (signal, not noise).

**Triage**
- `patch` Real-file self-check `the guard found no Assert.Skip call` (adversarial, edge-case): zero `Assert.Skip` calls is the state DW-347 aims at, and the contract names only three counters (files, files with an API, classes with the trait). Removed; the in-memory tests prove the reader.
- `patch` `TestAttribute` too broad (adversarial, edge-case; the independent pass that the dev stage asked for): `[\[,]\s*\w*(Fact|Theory)` matched any comma or indexer in a body (`map[keyTheory]`, `f(a, lastFact)`), so a non-test class became a test class (false violation; it also inflated the sanity count). Now the list must open a line or follow `]`, `{`, `}` or `;`, and the name must end at `]`, `(` or `,`. New tests: `A_name_that_ends_in_Fact_or_Theory_inside_code_does_not_make_a_test_class` (3), `A_test_attribute_after_a_brace_on_the_same_line_makes_a_test_class`. The 5 cases of `A_test_attribute_in_any_position_of_the_list_makes_a_test_class` still pass.
- `patch` DW-301 doc comment (adversarial): `--explicit on` also runs every other test the filter selects; it now names `--explicit only` / `-explicit only` and says the method skips without `MEDIASTATION_DW301_RUNS`.
- `defer` (DW-406): API in a helper in another file, `partial`, base class; nested public test class without its own trait (and the reverse false violation); class with inherited tests only; skips other than `Assert.Skip*`; `notepad` in an identifier; `#if` unknown to the lexer; other test projects not scanned. All outside the contract of this ticket; none occurs in the repo today.
- `reject` Wider closed list (`MessageBox.Show(...)`, `.Activate()`, `SetCursorPos`, production wrappers such as `KeyInjector`): the intent fixes the list; a wider list is a change of AD-20, not a defect of this build.
- `reject` Trait as constants or a custom trait attribute not recognised: the failure is loud (a false violation), never a silent pass.
- `reject` `IsExplicit` tied to `void` and the first match: the one real method is `public void`; a change fails loudly in `The_DW301_measurement_is_explicit`.
- `reject` `bin/`/`obj/` excluded only at the project root, `*.g.cs`: App.Tests has no subfolders; generated sources live under `obj/`, which is excluded.
- `accepted` (Ticket Lead decision, auto, 2026-12-02): AC 4 says the exe `--help` lists `--explicit`; it lists `-explicit` (xUnit native runner, single dash), and `dotnet test --help` lists `--explicit`. Not a defect.

**Verification of the patches (ALDER, 2026-12-02)**

| # | Command | Exit | Result |
|---|---------|------|--------|
| 1 | `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~DesktopTraitGuardTests"` | 0 | 45 passed, 0 failed (41 + 4 new) |
| 2 | same run with the `[Trait("Category", "Desktop")]` line of `OskKeyShapeTests.cs` removed (temporary) | 2 | 1 failed: `OskKeyShapeTests.cs: class OskKeyShapeTests uses .Show() but has no [Trait("Category", "Desktop")]`; then `git checkout` and `git diff --quiet` exit 0 |
| 3 | merge check `dotnet test MediaStation.slnx --filter "Category!=Desktop"` (once), log `%TEMP%\mediastation-briefs\2.2-review-test-1.log` | 2 | 5804 total, 5803 passed, 1 failed, 0 skipped. Red: `MediaStation.Core.Tests.MoonlightHostTests.A_probe_racing_a_start_gives_one_session_and_no_process_start` (`The start did not complete.`, `MoonlightHostTests.cs:1645`); this branch does not touch that file or `src/`. Not investigated (brief). |

Live items: `not-applicable`, reason `live checks off`. No Desktop test, app, Edge or `tools/check-*` ran.