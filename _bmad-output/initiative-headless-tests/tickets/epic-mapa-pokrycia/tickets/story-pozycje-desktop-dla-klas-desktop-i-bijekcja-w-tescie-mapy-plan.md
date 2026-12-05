---
title: 'Pozycje desktop: dla klas Desktop i bijekcja w teście mapy'
type: feature
ticket: 20
created: '2026-12-05'
status: ready-for-dev
baseline_revision: '0b8796ad810c5c15d6f884526d99f102df3c9553'
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: ['{project-root}/tools/coverage-map.schema.md']
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** Mapa nie ma pozycji `desktop:` dla 10 klas testów z `[Trait("Category", "Desktop")]`, a test mapy sprawdza pozycje `desktop:` tylko schematem (AD-22, R1). Nowa klasa `Desktop` bez pozycji nie daje dziś czerwonej bramki, choć jej testy nie biegną nigdzie przy `live_run = false` (AD-20).

**Approach:** Test mapy dostaje czytnik klas `Desktop` z kodu źródłowego `tests\` (port leksera i reguły nagłówka `DesktopTraitGuardTests` do PowerShell, czysta funkcja na tekście) i bijekcję: każda klasa ma pozycję `desktop:<pełna nazwa>`, każda pozycja `desktop:<nazwa klasy>` ma klasę. Mapa dostaje 10 pozycji `live-only`.

## Boundaries & Constraints

**Always:**
- Kod, komentarze, wyjście i teksty mapy po angielsku, ASD-STE100, tylko ASCII. `.ps1`, `.cs`, mapa, schemat `.md`: bez BOM, CRLF. `deferred-work.md`: UTF-8, LF. Skrypt działa w Windows PowerShell 5.1 i w pwsh 7.
- **`tools/test-coverage-map.ps1`:**
  - Nowy parametr `[string]$TestsDir = ''` (po `$ToolsDir`); pusty = `Join-Path (Split-Path -Parent $PSScriptRoot) 'tests'`. `Invoke-CoverageMapTest` i `Get-CoverageMapReport` dostają `-TestsDir` i go przekazują. Wywołanie w bramce (`run-gates.ps1` 162) zostaje bez zmian.
  - `ConvertTo-CSharpViews -Source` (czysta): port klasy `Lexer` z `DesktopTraitGuardTests.cs` 801–1067 z tymi samymi regułami (komentarze `//` i `/* */`; znak `'...'`; łańcuchy zwykłe, `@"..."`, surowe `"""..."""`, interpolowane `$`, `$@`, `@$`, `$$"""` z dziurami i zagnieżdżonymi klamrami; `{{`/`}}`; łańcuch bez końca kończy się na końcu linii). Zwraca `Code` (komentarze i tekst literałów zamienione na spacje) i `Full` (tylko komentarze zamienione); ta sama długość, nowe linie zostają.
  - `Get-DesktopClassNames -Source` (czysta): pełne nazwy typów najwyższego poziomu z cechą, w kolejności w pliku, bez powtórzeń. Typ: regex `TypeDeclaration` strażnika (bez nazw `where`, `new`) na `Code`; ciało jak `FindTypes` (pierwsza `{` poza nawiasami, `;` przed nią = bez ciała); najwyższy poziom = nie w ciele innego typu. Nagłówek jak `HeaderBefore` (tekst `Full` od ostatniego `;`, `{`, `}` w `Code` przed deklaracją). Cecha: regex `DesktopTrait` strażnika (`\bTrait(?:Attribute)?\s*\(\s*"Category"\s*,\s*"Desktop"\s*\)`) na nagłówku. Nazwa bez wiodącego `@`. Przestrzeń nazw (regex na `Code`: `\bnamespace\s+([A-Za-z_][\w.]*)\s*([;{])`): przestrzeń z `;` obejmuje cały plik; bloki `{...}` obejmują typy w swoim ciele, złączone `.` od zewnętrznej; bez przestrzeni nazwa to sama nazwa typu. Nie wymaga atrybutu testu w klasie.
  - `Get-DesktopClasses -Dir`: pliki `*.cs` pod `-Dir` rekurencyjnie (nazwa kończy się na `.cs`, porównanie bez wielkości liter), bez plików, których ścieżka względna ma segment `bin` albo `obj` (bez wielkości liter), w kolejności ordinalnej ścieżki względnej z `/`. Plik bez tekstu `"Desktop"` (ordinal, z cudzysłowami) nie idzie do leksera. Wynik: słownik Ordinal nazwa → pierwszy plik (ścieżka względna) i problemy. Wynik jest w pamięci podręcznej skryptu według pełnej ścieżki folderu (bez wielkości liter), więc przypadki `copy` self-testu czytają `tests\` raz.
  - Reguły w `Get-CoverageMapReport` (tylko gdy `$itemsOk`, po bijekcji kroków; teksty dokładnie te):
    - folder nie istnieje: `FAIL map: the folder of the tests <dir> does not exist` (i bez bijekcji `desktop:`);
    - plik nieczytelny: `FAIL tests: <ścieżka względna> is not readable: <komunikat>`;
    - klasa bez pozycji: `FAIL desktop:<nazwa>: the class has the Desktop trait (<ścieżka względna>) but no item in the map`, w kolejności ordinalnej nazw;
    - pozycja `desktop:<x>` bez klasy: `FAIL desktop:<x>: the item has no class with the Desktop trait in the tests`; wyjątek: id `^desktop:check-[a-z0-9-]+#` (przypadki pulpitu, ticket 3.21) ma tylko schemat.
  - Nagłówek: akapit „Not checked yet” mówi już tylko o `desktop:check-checks-module#<case>` (3.21) i o 3.22; nowy akapit „Desktop classes (ticket 3.20)” z regułą czytnika i dwoma tekstami FAIL; `.PARAMETER TestsDir`; akapit `-SelfTest` wspomina przypadki `reader-` na źródle w pamięci.
  - Self-test (`Invoke-SelfTest`): `$realTests` = folder `tests` repo; przypadki `copy` i `text` biegną z `$realTests`, przypadki `fixture` z nowym folderem `<case>\tests` (tworzonym zawsze; klucz `Sources` = ścieżka względna → tekst C#, UTF-8 bez BOM; klucz `MissingTests` = folder, którego nie ma). Nowy rodzaj `reader`: klucz `Source` i `Expect` (lista nazw); przypadek woła `Get-DesktopClassNames` i porównuje listę ordinalnie, z kolejnością; inna lista to `FAIL <przypadek>` z obiema listami. Przypadek `desktop-item-schema-only` (549) znika; jego miejsce bierze `desktop-item-without-class`. Przypadki z I/O Matrix dochodzą. Razem 87 − 1 + 10 + 9 = 105.
- **`tools/coverage-map.json`:** 10 pozycji z tabeli Design Notes na końcu `items`, w tej kolejności, formatowanie jak inne pozycje.
- **`tools/coverage-map.schema.md`:** wiersz `id`: `desktop:<full class name>` sprawdza test mapy z kodu `tests\` (bijekcja, ticket 3.20); `desktop:check-checks-module#<case>`: not checked yet (3.21). Nowa sekcja „Desktop classes” (reguła czytnika, dwa teksty FAIL, `run` pozycji klasy to `dotnet test MediaStation.slnx --filter "Category=Desktop"`, luki w `DW-NEW-3.20-1`).
- **`tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs`:** `MinimumCases` 87 → 105; komentarz dostaje „ticket 3.20: 10 for the reader of the Desktop classes and 9 for the desktop: bijection, one of them in place of a case of 3.3”.
- **`_bmad-output/initiative-mediastation-mvp/deferred-work.md`:** wpis `### DW-NEW-3.20-1` na końcu (tekst w Design Notes), format DW-441.

**Never:**
- Bez zmiany `tools/run-gates.ps1`, `tools/check-checks-module.ps1` (podział list to 3.21), innych checków, `tools/MediaStation.Checks.psm1`, `DesktopTraitGuardTests.cs` (bez wspólnego kodu z nim), `src/`, `web/`, `AGENTS.md`, architektury. Bez nowego kroku bramki, nowej klasy xUnit i nowego pliku w `tools/`.
- Bez pozycji `desktop:check-checks-module#<przypadek>`, bez zmiany `desktopExcluded` i linii `NODESKTOP`.
- Bez zmiany reguł kroków (`$Steps` tylko najwyższego poziomu), schematu pozycji, inwentarza i tekstów dzisiejszych linii FAIL.
- Bez `covered`, `gap`, `excluded`, `needsPerson` w nowych pozycjach.
- Bez naprawy DW-407, DW-429, DW-430, DW-431, DW-432, DW-433. Bez pól `tracker_id`/`remote` i narzędzi trackera.
- Bez biegu testów `Desktop` (tylko `--filter "Category!=Desktop"`), aplikacji, Edge z oknem, żywego checku i konta: live checks off.

## I/O & Edge-Case Matrix

**Przypadki `reader-`** (rodzaj `reader`, źródło w pamięci; `"\n"` jako koniec linii, poza `reader-crlf`):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `reader-file-scoped-namespace` | `namespace A.B;` + `[Collection("X")]` + `[Trait("Category", "Desktop")]` + `public class FooTests { [Fact] public void T() { } }` | `A.B.FooTests` | inna lista: FAIL przypadku |
| `reader-block-namespaces` | `namespace A { namespace B { [Trait(...Desktop)] public class X { } } }` i `namespace C { [Trait(...Desktop)] class Y { } }` | `A.B.X`, `C.Y` | jw. |
| `reader-no-namespace` | klasa z cechą bez `namespace` | `FooTests` | jw. |
| `reader-attribute-forms` | `namespace N;`; `[Collection("X"), Trait("Category", "Desktop")]` klasa `P`; `[Xunit.Trait("Category", "Desktop")]` klasa `Q`; `[TraitAttribute( "Category" , "Desktop" )]` klasa `R` | `N.P`, `N.Q`, `N.R` | jw. |
| `reader-comments` | cecha w `//`, w `/* */` i w `///` nad klasą bez cechy | pusta lista | jw. |
| `reader-other-category-or-method` | `[Trait("Category", "Area")]` na klasie; `[Fact, Trait("Category", "Desktop")]` na metodzie | pusta lista | jw. |
| `reader-literals` | klasa `Literals` bez cechy z `'{'`, `"a}b"`, `@"a}b"`, `"""{ // """`, `$"{(x > 0 ? "a}" : "b{")}"`, `$$"""{ {{x}} }"""` i łańcuchami z tekstem `[Trait("Category", "Desktop")] public class Z { }` (zwykły, surowy); potem klasa `W` z cechą | tylko `W` | jw. |
| `reader-nested-types` | klasa bez cechy z zagnieżdżoną klasą z cechą; klasa `O` z cechą z zagnieżdżoną klasą bez cechy | tylko `O` | jw. |
| `reader-crlf` | źródło `reader-file-scoped-namespace` z `"\r\n"` | `A.B.FooTests` | jw. |
| `reader-two-top-level-classes` | dwie klasy w pliku, druga z cechą | tylko druga | jw. |

**Przypadki mapy** (`Fail` = miejsca linii FAIL, każda inna linia FAIL to porażka przypadku, jak dziś):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `desktop-class-without-item` | `copy`, bez `desktop:MediaStation.App.Tests.OskKeyShapeTests` | kod 1, `Fail` = ten id, tekst `the class has the Desktop trait (MediaStation.App.Tests/OskKeyShapeTests.cs) but no item in the map` | FAIL przypadku |
| `desktop-item-without-class` | `copy`, plus `desktop:Fake.Class` (`live-only`, `reason`, `run`) | kod 1, `Fail` = `desktop:Fake.Class`, `the item has no class with the Desktop trait` | jw. |
| `desktop-item-case-differs` | `copy`, id `...OskKeyShapeTests` zmienione na `...oskKeyShapeTests` | kod 1, `Fail` = oba id | jw. |
| `desktop-new-class-without-item` | `fixture`, `$fake`, `$fixtureMap`, `Sources` `App/NewTests.cs` = klasa `Fake.NewTests` z cechą | kod 1, `Fail` = `desktop:Fake.NewTests`, linia ma `(App/NewTests.cs)` | jw. |
| `desktop-new-class-with-item` | jw. plus pozycja `desktop:Fake.NewTests` `live-only` | kod 0, `MAP covered=1 live-only=3 gap=3` | jw. |
| `desktop-partial-class` | `fixture`, ta sama klasa `partial` z cechą w dwóch plikach, jedna pozycja | kod 0, bez FAIL | jw. |
| `desktop-class-in-bin-or-obj` | `fixture`, klasy z cechą w `App/bin/X.cs` i `App/obj/Y.cs`, mapa bez nich | kod 0, bez FAIL | jw. |
| `desktop-case-item-not-judged` | `copy`, plus `desktop:check-checks-module#window-case` `live-only` | kod 0, bez FAIL (3.21) | jw. |
| `tests-folder-missing` | `fixture`, `MissingTests` | kod 1, `Fail` = `map`, `the folder of the tests` | jw. |

</intent-contract>

## Code Map

Numery linii na `0b8796a`. Maszyna planu: ALDER (B760 Pro RS/D4, Windows 11 Home).

- `tools/test-coverage-map.ps1` (698 linii, bez BOM, CRLF, ASCII): nagłówek 1–58 („Not checked yet” 31), `param` 59–64, wzorce 70–85 (`$desktopItemPattern` 76), `Get-CoverageMapReport` 333–445 (pozycje 370–399, `$ids` 370, `$itemsOk`, bijekcja kroków 425–439: tu dochodzi bijekcja `desktop:`), `Invoke-CoverageMapTest` 447, `Invoke-SelfTest` 489–695 (tablica `$cases` 519–613, `desktop-item-schema-only` 549, pętla 615–689: rodzaje `copy`, `text`, `fixture`; tu dochodzi folder `tests` i rodzaj `reader`), wejście 697–698.
- `tests/MediaStation.Core.Tests/DesktopTraitGuardTests.cs` -- tylko odczyt, wzór: `TypeDeclaration` 60, `DesktopTrait` 71, `Analyze` 651 (najwyższy poziom 660), `FindTypes` 710–771, `HeaderBefore` 774, `Lex` 801, `Lexer` 808–1067. Skanuje tylko `tests/MediaStation.App.Tests` (DW-407 p. 7); czytnik mapy skanuje cały `tests\`.
- `tests/MediaStation.App.Tests/*.cs` -- 10 klas z cechą, wszystkie `namespace MediaStation.App.Tests;` (z pliku), nagłówek `[Collection("ForegroundHarness")]` + `[Trait("Category", "Desktop")]`. 11 plików z `Trait(` i `"Desktop"` (10 klas i strażnik, 246 KB); 22 pliki z `"Desktop"` (697 KB).
- `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs` -- `MinimumCases` 21; testy biegu na mapie repo (42, 68, 83, 120) uruchamiają skrypt z `tools\` repo, więc domyślny `-TestsDir` widzi `tests\` repo.
- `tools/coverage-map.json` (1659 linii, 267 pozycji, `MAP covered=2 live-only=234 gap=31`, 0 pozycji `desktop:`); ostatnia pozycja `check-home-s10#restore-desktop` 1652–1657.
- `tools/coverage-map.schema.md` (CRLF, ASCII) -- wiersz `id` tabeli „Item”.
- `tools/run-gates.ps1` 156 (`dotnet-list-desktop`: `test MediaStation.slnx --no-build --list-tests --filter "Category=Desktop"`), 162 (`coverage-map` z `-InventoryDir`) -- tylko odczyt.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (LF) -- ostatni wpis `DW-441` (4763).

## Tasks & Acceptance

**Execution:**
- [ ] `tools/test-coverage-map.ps1` -- `-TestsDir`, `ConvertTo-CSharpViews`, `Get-DesktopClassNames`, `Get-DesktopClasses` (pamięć podręczna), reguły bijekcji `desktop:`, nagłówek -- bijekcja klas `Desktop` (R1, AD-22).
- [ ] `tools/test-coverage-map.ps1` (`Invoke-SelfTest`) -- folder `tests` przypadków, rodzaj `reader`, 10 przypadków `reader-` i 9 przypadków mapy z I/O Matrix w miejsce `desktop-item-schema-only` -- verify (1) na źródle w pamięci i na kopii mapy.
- [ ] `tools/coverage-map.json` -- 10 pozycji z Design Notes -- verify (2).
- [ ] `tools/coverage-map.schema.md` -- wiersz `id`, sekcja „Desktop classes” -- schemat mówi, co test sprawdza.
- [ ] `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs` -- `MinimumCases` 105 -- nikt nie usunie przypadku bez czerwieni.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- `DW-NEW-3.20-1` -- luki czytnika wobec listy platformy testów.
- [ ] Ten plan -- liczby „po”, zapis poleceń z kodem wyjścia i commitem, bramka -- dowód.

**Acceptance Criteria:**
- Given gałąź z tą zmianą, when `tools/test-coverage-map.ps1 -SelfTest` biegnie w 5.1 i w pwsh, then exit 0, `SELFTEST PASS: 105 cases`, linia `PASS` dla każdego przypadku z I/O Matrix, brak linii `PASS desktop-item-schema-only`.
- Given inwentarz `%TEMP%\mediastation-briefs\3.19-merge-gate\inventory`, when test mapy biegnie na mapie repo w 5.1 i w pwsh, then exit 0, `MAP covered=2 live-only=244 gap=31`, `MAPTEST PASS`; kopia mapy bez `desktop:MediaStation.App.Tests.OskKeyShapeTests` i kopia z dodatkową `desktop:MediaStation.App.Tests.NoSuchTests` dają exit 1 i dokładnie jedną linię `FAIL` z tym id; kopia bez zmian exit 0 (w obu edycjach; folder kopii usunięty).
- Given kopia `tools\` i plików `*.cs` z `tests\` w folderze tymczasowym (ten sam układ), when biegnie `-SelfTest` kopii w pwsh z jedną mutacją naraz, then: bez reguły „klasa bez pozycji” → wśród linii FAIL są `FAIL desktop-class-without-item` i `FAIL desktop-new-class-without-item`; lekser nie zamienia tekstu literałów w `Code` (komentarze dalej tak) → wśród nich jest `FAIL reader-literals`; bez wykluczenia `bin`/`obj` → wśród nich jest `FAIL desktop-class-in-bin-or-obj`; każda mutacja exit 1 i `SELFTEST FAIL`; kopia bez mutacji exit 0; folder usunięty.
- Given mapa po zmianie, when policzyć pozycje `desktop:`, then jest ich 10, każda ma `status` `live-only`, `reason` i `run` z Design Notes, a ich zbiór nazw jest równy zbiorowi klas z `dotnet-list-desktop.log` bramki dev (10 klas, 110 testów, `desktopExcluded=110`).
- Given ta sama gałąź, when sprawdzić bajty zmienionych plików, then `.ps1`, `.cs`, mapa i schemat bez BOM, CRLF, tylko ASCII; `deferred-work.md` LF; when `git diff 0b8796ad810c5c15d6f884526d99f102df3c9553 --stat`, then zmienione są tylko pliki z Tasks i ten plan.
- Given biegi z AC 2, when porównać czas z biegami planu (4,4 s pwsh, 5,0 s 5.1), then wzrost jest zapisany; wzrost ponad 3 s na edycję plan zapisuje dla Epic Leada (nie porażka ticketu). To samo dla `-SelfTest` (24,3 s, 30,7 s; próg 15 s).
- Given ta sama gałąź po ostatnim commicie kodu, when bramka biegnie raz ze świeżym `-Ref` (z PowerShell), then `GATE PASS`, krok `coverage-map` `PASS`, `MAP covered=2 live-only=244 gap=31`, `DOTNET passed=6162 failed=0 skipped=0 desktopExcluded=110`, `RUNNER selftest passed=5120`, `RUNNER check passed=1346 skipped=30` (wartości `3.19-merge-gate.log`); `CoverageMapTestScriptTests` zielone w kroku `dotnet-test`. `FAIL gate-mutex` to could-not-run: nowy `-Ref`. Gdy `master` zmienił inne liczby, plan zapisuje różnicę z powodem.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

**Decyzje (2026-12-05 (auto), Plan 3.20, ran on ALDER):**
- **Czytnik w teście mapy, nie w C#.** Ticket i AD-22 dają bijekcję testowi mapy (linia `FAIL`, krok `coverage-map`), a 3.21 doda tam AST `$desktopCases`. PowerShell nie ma parsera C#: Roslyn z SDK nie ładuje się w 5.1. Port leksera strażnika (te same reguły) daje ten sam kontrakt co `DesktopTraitGuardTests`. Odrzucone: test xUnit z bijekcją (bijekcja poza testem mapy, bez linii `FAIL`); lista z `dotnet-list-desktop.log` bramki (ticket każe brać ją z atrybutu w źródle, a bieg mapy bez `-InventoryDir` nie ma logu); prosty regex bez leksera (tekst z cechą w łańcuchu surowym strażnika dałby fałszywą klasę).
- **Zakres plików.** Cały `tests\` bez `bin`/`obj`, a nie tylko `MediaStation.App.Tests`: filtr bramki `Category!=Desktop` obejmuje całe rozwiązanie, a lista platformy testów (`dotnet-list-desktop`) liczy oba zestawy. Filtr `"Desktop"` (z cudzysłowami) przed lekserem jest bezpieczny: cecha wymaga tego literału w `Full`, a `Full` to tekst źródła bez komentarzy. Pomiar planu: pętla po 236 tys. znaków trwa 0,27 s (pwsh) i 0,28 s (5.1), więc 246 KB plików z cechą to rząd 1 s na bieg; pamięć podręczna chroni self-test.
- **Pozycje przypadków pulpitu** (`desktop:check-[a-z0-9-]+#...`) mają w 3.20 tylko schemat, jak dziś; bijekcję z `$desktopCases` robi 3.21. Inne `desktop:` id muszą mieć klasę.
- **Status pozycji** (reguła 3.8–3.19): `covered` tylko przy teście bez pulpitu, który sprawdza całą obserwację pozycji. Każda z 10 klas obserwuje prawdziwe okno WPF, prawdziwe Win32 (region, kursor, foreground, timer i pętla komunikatów) albo Notatnik z `SendInput`; testy bez pulpitu pokrywają najwyżej decyzje (np. `ForegroundReporterTests`), nie te obserwacje. Wszystkie 10 to `live-only`. `gap` odrzucony: żadna z tych obserwacji nie ma drogi bez sesji pulpitu, więc nie ma testu do napisania. `run` = polecenie L5 z AD-22 (jeden bieg `Category=Desktop` ocenia każdą klasę z TRX).
- **Lista potwierdzona** z `%TEMP%\mediastation-briefs\3.19-merge-gate\dotnet-list-desktop.log` (wyjście `dotnet test MediaStation.slnx --no-build --list-tests --filter "Category=Desktop"` w bramce scalającej 3.19): `Discovered 110 tests in 2 assemblies.`, 10 klas jak w tickecie (liczby testów: 36, 5, 5, 8, 8, 10, 10, 19, 7, 2), `MediaStation.Core.Tests` 0. `git log f9d0a17..0b8796a -- tests src` jest pusty, więc lista dotyczy bazy. Etap planu nie budował rozwiązania (worktree bez `web/node_modules`); bramka dev uruchamia ten krok jeszcze raz (AC 4).

**Pozycje mapy** (`status` `live-only`; `run` każdej: `dotnet test MediaStation.slnx --filter "Category=Desktop"`; `reason` dokładnie ten tekst; kolejność tabeli):

| id | `reason` |
|---|---|
| `desktop:MediaStation.App.Tests.ForegroundTextSinkNotepadTests` | starts a real Notepad, takes the foreground and types through the real ForegroundTextSink with SendInput, then reads the text back; a low-level keyboard hook of the test process sees each key; no test without the desktop does this |
| `desktop:MediaStation.App.Tests.InputHubPointerProbeTests` | the mouse hook path of the real InputHub with the real foreground probe of the pointer over a real window and the real cursor clip; no test without the desktop does this |
| `desktop:MediaStation.App.Tests.OskKeyShapeTests` | renders each key of the real keyboard window (WPF, shown) and measures the covered pixels of its capsule shape; no test without the desktop does this |
| `desktop:MediaStation.App.Tests.OskWindowCornerClickTests` | the click gate over the real keyboard window and its rounded region: a click at a corner outside the region is swallowed, a click inside passes; no test without the desktop does this |
| `desktop:MediaStation.App.Tests.OskWindowCornerHoverTests` | the cursor clip of the real keyboard window, narrowed by the corner inset measured on its real region; no test without the desktop does this |
| `desktop:MediaStation.App.Tests.OskWindowHarnessTests` | the Win32 side of the real keyboard window on a real WindowManager thread: extended style, WM_MOUSEACTIVATE, the rounded region, and show and hide with no change of the foreground; no test without the desktop does this |
| `desktop:MediaStation.App.Tests.OskWindowHintTests` | the hint line of the keyboard without a field on the real keyboard window: the window grows by the hint row, and the hint never takes a key or the focus; no test without the desktop does this |
| `desktop:MediaStation.App.Tests.OskWindowHitTestTests` | the hit test of the real keyboard window shown off every screen: the key under a point of the drawn layer or of the open variants row; no test without the desktop does this |
| `desktop:MediaStation.App.Tests.OskWindowPlacementTests` | the real keyboard window on the monitor of the shell: the real window region and the real lookup of the monitor of a window (the monitors are fakes); no test without the desktop does this |
| `desktop:MediaStation.App.Tests.WindowManagerProbeHarnessTests` | the real Win32WindowManagerPort with a real SetTimer and message loop: WM_TIMER and the start report pass through the thread of the port; ForegroundReporterTests covers the decisions only |

Razem 10 `live-only`. Mapa po zmianie: 277 pozycji, `MAP covered=2 live-only=244 gap=31`.

**`DW-NEW-3.20-1`** (tekst wpisu, po polsku, format DW-441):
- nagłówek: `### DW-NEW-3.20-1: Czytnik klas `Desktop` testu mapy czyta tylko nagłówek typu najwyższego poziomu: lista może różnić się od listy platformy testów.`
- `origin: 3.20 (pozycje desktop: i bijekcja w teście mapy), 2026-12-05 (auto), Plan 3.20; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)`
- `location: `tools/test-coverage-map.ps1` (`Get-DesktopClassNames`, `Get-DesktopClasses`), `tools/coverage-map.json` (pozycje `desktop:`)`
- `source_spec:` ten plan (`## Design Notes`)
- `severity: low`
- `reason:` Czytnik ma kontrakt strażnika (DW-407): nie widzi cechy na klasie zagnieżdżonej, cechy z klasy bazowej w innym pliku, cechy przez stałą albo `nameof`, cechy na poziomie zestawu i atrybutu w `#if`; klasa generyczna ma w TRX nazwę z `` `n ``. Wtedy test mapy nie żąda pozycji klasy, która w L5 biegnie, albo żąda pozycji złej nazwy. Dziś żaden przypadek nie występuje: 10 klas czytnika = 10 klas `dotnet-list-desktop` (3.20). Tańsze domknięcie: test mapy porównuje listę czytnika z klasami z `<LogDir>\dotnet-list-desktop.log`, gdy log jest, albo skrypt żywego biegu daje FAIL klasie z TRX biegu `Category=Desktop` bez pozycji `desktop:`.
- `owner: epic-zywy-bieg-raz-na-epike (skrypt żywego biegu, L5)`
- `status: open`

**Kody wyjścia przed i po:** 0 i 1 testu mapy bez zmian; nowe są tylko linie `FAIL` bijekcji `desktop:` i `FAIL map: the folder of the tests ...`.

**Liczby** (przed: biegi planu na `0b8796a`; „po” wypełnia dev):

| Co | Przed | Po (plan) |
|---|---|---|
| mapa | 267 pozycji, 0 `desktop:`, `MAP covered=2 live-only=234 gap=31` | 277, 10 `desktop:`, `MAP covered=2 live-only=244 gap=31` |
| test mapy na mapie repo | exit 0, 4,4 s (pwsh), 5,0 s (5.1) | exit 0, wzrost zapisany |
| test mapy `-SelfTest` | `SELFTEST PASS: 87 cases`, 24,3 s (pwsh), 30,7 s (5.1) | `SELFTEST PASS: 105 cases`, czas zapisany |
| bramka | `DOTNET passed=6162 ... desktopExcluded=110`, `RUNNER selftest passed=5120`, `RUNNER check passed=1346 skipped=30`, `coverage-map` 4,4 s (`3.19-merge-gate.log`) | te same liczby, `MAP ... live-only=244` |

## Verification

Verification stage: off (`verification stage off`). Live checks: off.

**Commands:** (każde z kodem wyjścia i commitem w planie; pełne wyjście każdego biegu testów do `%TEMP%\mediastation-briefs\3.20-dev-test-<k>.log`, każdy czerwony test w planie)
- `pwsh -NoProfile -File tools/test-coverage-map.ps1 -SelfTest` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1 -SelfTest` -- expected: AC 1 (czas).
- `tools/test-coverage-map.ps1 -InventoryDir $env:TEMP\mediastation-briefs\3.19-merge-gate\inventory` w pwsh i w 5.1; jednorazowy skrypt kopii mapy (wzór `%TEMP%\mediastation-briefs\3.19-map-neg.ps1`, id z AC 2, `-Exe pwsh` i `-Exe powershell`, log `3.20-dev-map-neg.log`) -- expected: AC 2 (czas).
- Jednorazowy skrypt mutacji (`%TEMP%\mediastation-briefs\3.20-mutations.ps1`, log `3.20-dev-mutations.log`) -- expected: AC 3.
- Jednorazowe porównanie id `desktop:` mapy z klasami `dotnet-list-desktop.log` bramki dev -- expected: AC 4.
- Bajty i zakres: `uv run --no-project python %TEMP%\mediastation-briefs\3.18-bytes.py <pliki>`; `git diff 0b8796ad810c5c15d6f884526d99f102df3c9553 --stat` -- expected: AC 5.
- Bramka raz, po ostatnim commicie kodu, z PowerShell: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.20-dev-1 *> $env:TEMP\mediastation-briefs\3.20-dev-test-<k>.log` (folder `3.20-dev-1-gate` nie istnieje przed biegiem, DW-421; przy `FAIL gate-mutex` albo istniejącym folderze następny numer `-Ref`) -- expected: AC 4 i AC 7. Krok `dotnet-test` bramki to jedyny `dotnet test` (`--filter "Category!=Desktop"`), w nim `CoverageMapTestScriptTests` z `MinimumCases` 105.

**Live (not-applicable: live checks off):**
- Bieg L5 `dotnet test MediaStation.slnx --filter "Category=Desktop"` (10 klas, 110 testów, każda pozycja `desktop:` z wynikiem z TRX): `not-applicable`, powód `live checks off`.

**Record of the runs (plan stage, ran on ALDER, B760 Pro RS/D4, Windows 11 Home, na `0b8796ad810c5c15d6f884526d99f102df3c9553`):**

| Polecenie (jak uruchomione) | Exit | Wynik |
|---|---|---|
| `git merge-base --is-ancestor 0b8796ad810c5c15d6f884526d99f102df3c9553 HEAD` | 0 | worktree na bazie (`HEAD` = baza); drzewo czyste po `git add --refresh -- .` |
| `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"` | 0 | `ALDER`, `B760 Pro RS/D4`, `B760 Pro RS/D4` |
| `pwsh -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1 -InventoryDir %TEMP%\mediastation-briefs\3.19-merge-gate\inventory` (`3.20-plan-test-1.log`) | 0 | `MAP covered=2 live-only=234 gap=31`, `MAPTEST PASS`, 0 linii FAIL, 4,4 s |
| to samo w `powershell` (`3.20-plan-test-2.log`) | 0 | jw., 5,0 s |
| `pwsh ... tools/test-coverage-map.ps1 -SelfTest` (`3.20-plan-test-3.log`) | 0 | `SELFTEST PASS: 87 cases`, 24,3 s; czerwonych brak |
| to samo w `powershell` (`3.20-plan-test-4.log`) | 0 | `SELFTEST PASS: 87 cases`, 30,7 s; czerwonych brak |
| odczyt `3.19-merge-gate\dotnet-list-desktop.log` i `3.19-merge-gate.log` | 0 | 10 klas, 110 testów, `PASS dotnet-list-desktop 1.5 s`, `PASS coverage-map 4.4 s`, `DOTNET passed=6162 failed=0 skipped=0 desktopExcluded=110`, `RUNNER selftest passed=5120`, `RUNNER check passed=1346 failed=0 skipped=30`, `GATE PASS` |
| `git log --oneline f9d0a17..0b8796a -- tests src` | 0 | puste (testy bez zmian od bramki 3.19) |
| `pwsh` i `powershell -File %TEMP%\mediastation-briefs\3.20-plan-lexprobe.ps1` | 0, 0 | pętla po 236 185 znakach: 0,27 s i 0,28 s |

Etap planu nie zmienił kodu i nie uruchomił `dotnet test`, bramki ani żadnego checku.

## Auto Run Result

Status: ready-for-dev. Etap planu (bmad-build-auto, `3.20 full. Halt after planning.`), 2026-12-05, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `0b8796ad810c5c15d6f884526d99f102df3c9553`. Plan przeszedł bramkę READY FOR DEVELOPMENT; workflow zatrzymał się po planowaniu, jak każe wywołanie. Render skilla dał `[WinError 5]` przy zmianie nazwy; ponowiony przez `tools/render-skill-retry.py` (AGENTS.md).

Decyzje (auto), szczegóły w Design Notes: czytnik klas `Desktop` w `tools/test-coverage-map.ps1` jako port leksera i reguły nagłówka `DesktopTraitGuardTests` (czyste funkcje `ConvertTo-CSharpViews`, `Get-DesktopClassNames`; `Get-DesktopClasses` z pamięcią podręczną; cały `tests\` bez `bin`/`obj`; nowy parametr `-TestsDir`, bramka bez zmian); bijekcja `desktop:<pełna nazwa klasy>` w obie strony, pozycje `desktop:check-*#...` tylko ze schematem (3.21); 10 pozycji `live-only` z `run` = `dotnet test MediaStation.slnx --filter "Category=Desktop"`; self-test 105 przypadków (10 `reader-` na źródle w pamięci, 9 przypadków mapy, `desktop-item-schema-only` zastąpiony); `MinimumCases` 105; schemat mapy zaktualizowany; nowy wpis `DW-NEW-3.20-1` (luki czytnika wobec listy platformy testów, właściciel epic-zywy-bieg-raz-na-epike); dev uruchamia bramkę raz ze świeżym `-Ref`.

Lista 10 klas potwierdzona z `dotnet-list-desktop.log` bramki scalającej 3.19 (110 testów; testy bez zmian do bazy), bez budowania rozwiązania w planie. Biegi planu: `%TEMP%\mediastation-briefs\3.20-plan-test-1..4.log` (wszystkie exit 0, czerwonych testów brak).
