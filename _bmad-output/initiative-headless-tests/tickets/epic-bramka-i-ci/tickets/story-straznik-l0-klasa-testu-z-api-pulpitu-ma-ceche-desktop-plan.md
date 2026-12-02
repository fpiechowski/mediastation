---
title: 'Strażnik L0: klasa testu z API pulpitu ma cechę Desktop'
type: feature
ticket: '2'
created: '2026-12-02'
status: ready-for-dev
baseline_revision: 'c0b5c1c266b9bbc2e8d5722e46a1038ef3b8373f'
route: full
route_source: pinned
risk: low
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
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
- [ ] `tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs` -- `[Fact]` nad `Dw301_burst_measurement_opt_in` na `[Fact(Explicit = true)]`; ostatnie zdanie doc comment zmienić na: zwykły bieg go nie uruchamia (Explicit); uruchamia go wywołanie po nazwie z opcją explicit xUnit (`--explicit on`) -- AD-20: pomiar nie biegnie w L5.
- [ ] `tests/MediaStation.Core.Tests/DesktopTraitGuardTests.cs` -- nowy plik: `public class DesktopTraitGuardTests` z (a) stałą zamkniętej listy API, (b) czystą funkcją `Check(string relativePath, string source)` zwracającą listę komunikatów naruszeń, z lekserem C# (komentarze `//`, `///`, `/* */`; literały zwykłe, verbatim `@"`, raw `"""`, interpolowane z zagnieżdżonymi klamrami i literałami, znakowe) i podziałem na klasy najwyższego poziomu przez liczenie klamer, (c) testami na prawdziwych plikach App.Tests: `Every_app_test_class_whose_file_uses_a_desktop_api_has_the_Desktop_trait` i `Assert_Skip_is_called_only_in_a_class_with_the_Desktop_trait`, (d) testami w pamięci dla każdego wiersza macierzy I/O, (e) `The_DW301_measurement_is_explicit` (czyta źródło: atrybut metody `Dw301_burst_measurement_opt_in` to `[Fact(Explicit = true)]`) -- strażnik L0 z AD-20 i dowód na źródle w pamięci.
- [ ] `_bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/tickets/story-straznik-l0-klasa-testu-z-api-pulpitu-ma-ceche-desktop-plan.md` (`## Implementation Notes`) -- zapisać nazwy wszystkich testów strażnika i dosłowne komunikaty asercji (Verify 4).

**Acceptance Criteria:**
- Given drzewo z obu zadaniami, when biegnie raz `dotnet test MediaStation.slnx --filter "Category!=Desktop"` w katalogu repo, then exit 0, 0 czerwonych, a testy `DesktopTraitGuardTests` są w wyniku wśród wykonanych (Verify 1, 3).
- Given źródło w pamięci z klasą z `SendInput` bez cechy, when test strażnika woła `Check`, then wynik ma naruszenie z nazwą klasy i pliku; ta sama klasa z cechą daje 0 naruszeń; `Assert.Skip` w klasie bez cechy daje naruszenie (Verify 2).
- Given tymczasowo usunięta cecha z jednej klasy App.Tests (np. `OskKeyShapeTests`), when biegnie `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~DesktopTraitGuardTests"`, then test na prawdziwych plikach pada z komunikatem, który nazywa `OskKeyShapeTests.cs` i `OskKeyShapeTests`; po przywróceniu cechy przechodzi. Zmiana nie zostaje w commicie.
- Given zbudowany `MediaStation.App.Tests`, when biegnie jego exe z `--help` (bez testów), then pomoc wymienia opcję `--explicit`, której nazwę podaje doc comment pomiaru DW-301.

## Implementation Notes

## Plan Change Log

## Review Triage Log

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

## Auto Run Result

- Status: `ready-for-dev` (HALT po planowaniu, wywołanie `2.2 full. Halt after planning.`). Etap plan, ran on ALDER, baza `c0b5c1c266b9bbc2e8d5722e46a1038ef3b8373f`.
- Route `full` (pinned), risk `low` (z ticketu; badanie go nie podniosło: zmiana tylko w testach).
- Żaden test nie biegł w tym etapie (sam plan), więc nie ma logu `2.2-plan-test-<k>.log` ani czerwonych testów. Nie uruchomiono aplikacji, Edge ani `tools/check-*` (live checks off).
- Bramka Ready for Development: jedna naprawa (zadanie bez ścieżki pliku; kolejność zadań wg zależności), potem spełniona.
