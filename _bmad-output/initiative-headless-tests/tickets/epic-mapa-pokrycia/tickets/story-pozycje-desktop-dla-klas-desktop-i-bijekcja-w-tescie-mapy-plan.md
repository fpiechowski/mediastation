---
title: 'Pozycje desktop: dla klas Desktop i bijekcja w teście mapy'
type: feature
ticket: 20
created: '2026-12-05'
status: built
baseline_revision: '0b8796ad810c5c15d6f884526d99f102df3c9553'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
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

Etap dev, 2026-12-05, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `0b8796ad810c5c15d6f884526d99f102df3c9553`, commit kodu `01871aa86b1fad1163e74a52bfcf0cf2a5241135`. Wszystko według planu; poniżej tylko to, co plan zostawił wykonawcy.

- **Pliki** (kod i dokumentacja, jeden commit): `tools/test-coverage-map.ps1`, `tools/coverage-map.json`, `tools/coverage-map.schema.md`, `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs`, `_bmad-output/initiative-mediastation-mvp/deferred-work.md`. Poza nimi tylko ten plan.
- **Lekser.** Port klasy `Lexer` jako funkcje `Read-LexCode`, `Read-LexChar`, `Read-LexString`, `Read-LexStringBody`, `Clear-LexRange` i `ConvertTo-CSharpViews`. Stan (źródło, długość, pozycja, dwa widoki) leży w zmiennych `$script:lex*`; każde wywołanie `ConvertTo-CSharpViews` ustawia go od nowa. Pętla głównego kodu nie idzie znak po znaku: `String.IndexOfAny` skacze do następnego znaku specjalnego (`/ ' " $ @`, w dziurze interpolacji także `{ }`), więc czas czytnika to ok. 0,8 s (pwsh) i 1,2 s (5.1) na bieg. Plan podał ok. 1 s.
- **Typy i przestrzenie nazw.** `Get-DesktopClassNames` używa tych samych wzorców co strażnik (`TypeDeclaration`, `DesktopTrait`); ciało typu i bloki `namespace` szuka `IndexOfAny` po klamrach (`Find-CSharpBlockEnd`). Pierwsza przestrzeń z `;` obejmuje plik; bloki `{...}` dochodzą od zewnętrznej.
- **Pamięć podręczna.** `$desktopClassCache` (słownik bez wielkości liter, klucz = pełna ścieżka folderu) trzyma wynik `Get-DesktopClasses`; przypadki `copy` i `text` czytają `tests\` repo raz.
- **`-TestsDir`.** Parametr skryptu ma domyślną wartość `<repo>\tests`; `Get-CoverageMapReport` i `Invoke-CoverageMapTest` biorą `-TestsDir` i przy pustej wartości czytają `$script:TestsDir`. Wywołanie w `run-gates.ps1` bez zmian (nie ruszałem go).
- **Self-test.** Rodzaj `reader` (klucze `Source`, `Expect`), folder `<case>\tests` tworzony zawsze dla `fixture` (klucze `Sources`, `MissingTests`), 10 przypadków `reader-` i 9 przypadków mapy; `desktop-item-schema-only` zastąpiony przez `desktop-item-without-class`. Razem 105. Źródła C# przypadków `reader-` są składane z linii przez `$joinLines` (koniec linii `"\n"`, `reader-crlf` zamienia na `"\r\n"`).
- **Mapa.** 10 pozycji `live-only` z Design Notes na końcu `items`, `run` = `dotnet test MediaStation.slnx --filter "Category=Desktop"` (w JSON `\"`). 277 pozycji, `MAP covered=2 live-only=244 gap=31`.
- **Schemat.** Wiersz `id` i nowa sekcja „Desktop classes” (reguła czytnika, trzy teksty `FAIL`, `run` pozycji klasy, odesłanie do `DW-NEW-3.20-1`).
- **`DW-NEW-3.20-1`** na końcu `deferred-work.md`, treść z Design Notes, bez numeru (zgodnie z briefem).
- **Niespodzianki:** brak. Jednorazowy skrypt mutacji (`3.20-mutations.ps1`) miał w pierwszej wersji wzorzec regex z podwójnym `\` zepsuty przez powłokę; poprawiony przed biegiem, nie dotyczy repo.

## Plan Change Log

## Review Triage Log

### 2026-12-05 — Review pass
- verdicts: 31 findings — high 0, medium 0, low 15, false 16, maybe-false 0 (patch: 7 wierszy w 4 poprawkach, commit `0f8af9d`; reject: 24; defer: 0)
- findings:
  - Blind Hunter (11 wierszy; diff 58 071 B, N = 8):
    - `[low]` `[reject]` reguły czytnika bez przypadku w self-teście (rekord bez ciała, `where`/`new`, wiodący `@`, `struct`/`interface`/`enum`, klasa generyczna, filtr `"Desktop"`, kolejność ordinal) — rzeczywista luka siły self-testu, ale macierz I/O planu zamyka listę 10 przypadków `reader-` i liczbę 105 (AC 1, `MinimumCases`); poprawka dodałaby przypadki i zmieniła kontrakt; port jest linia w linię wzorem strażnika. Zostaje w `Open` uchwytu
    - `[low]` `[patch]` linia `FAIL tests: <ścieżka> is not readable: ...` bez opisu w nagłówku skryptu i w schemacie (przypadku nie da się zbudować bez zablokowanego pliku) — opis dopisany w nagłówku i schemacie (`0f8af9d`)
    - `[low]` `[reject]` self-test zależy od układu repo (`OskKeyShapeTests`, `MAP covered=1 live-only=3 gap=3`) — tak każe macierz planu (kopia mapy repo, I/O Matrix `desktop-class-without-item`); zmiana nazwy klasy ma dać czerwony self-test razem z mapą
    - `[low]` `[patch]` cecha na metodzie i nazwane argumenty `Trait(...)` poza listą luk `DW-NEW-3.20-1` — w repo nie ma cechy `Desktop` na metodzie (10 klas, grep); do wpisu dopisano „cechy na metodzie” (`0f8af9d`); nazwane argumenty: wzorzec strażnika ich nie czyta, w repo ich nie ma; bez zmiany
    - `[low]` `[reject]` ta sama logika w dwóch językach bez testu zgodności — decyzja planu (Design Notes, „Czytnik w teście mapy, nie w C#”); `DW-NEW-3.20-1` zapisuje lukę i tańsze domknięcie; 10 klas = 10 klas z `dotnet-list-desktop.log` bramki dev jest w zapisie biegów
    - `[false]` `[reject]` test mapy nie sprawdza, że pozycja `desktop:` jest `live-only` z danym `run` — ticket dopuszcza `covered`, `live-only` i `gap` dla pozycji klasy; wymuszenie `live-only` byłoby sprzeczne z intencją
    - `[low]` `[reject]` niespójności tekstu schematu (długa komórka `id`, „no gate run executes them”, brak uwagi o `AGENTS.md`, bijekcja pominięta przy złej mapie) — brzmienie `desktop:check-checks-module#<case>` było w schemacie wcześniej; `run` to polecenie żywego biegu L5; reszta kosmetyczna
    - `[low]` `[patch]` plik `deferred-work.md` bez końcowego `\n` — potwierdzone (poprzedni koniec miał `\n`, wpis dopisany bez); następny wpis zlałby się z `status: open`; dodany `\n` (`0f8af9d`)
    - `[false]` `[reject]` `DW-NEW-3.20-1` jako placeholder, `owner` bez ticketu — numer placeholdera zdecydował Ticket Lead; właściciel to epic skryptu żywego biegu (Open planu)
    - `[low]` `[reject]` domyślny `-TestsDir` z `$PSScriptRoot` a nie z `-ToolsDir`/`-MapPath`, zapasowe `$script:TestsDir` — tak każe plan („Pusty = `Join-Path (Split-Path -Parent $PSScriptRoot) 'tests'`”)
    - `[false]` `[reject]` wydajność leksera i nieodświeżana pamięć podręczna — zmierzone: +0,8 s (pwsh) i +1,2 s (5.1) na bieg mapy, poniżej progu 3 s; pamięć trwa tylko w jednym procesie, a przypadki self-testu mają własne foldery (klucz = pełna ścieżka)
  - Edge Case Hunter (6 findings):
    - `[low]` `[patch]` akapit `-SelfTest` w nagłówku bez przypadków `reader-` (plan: „akapit `-SelfTest` wspomina przypadki `reader-` na źródle w pamięci”) — potwierdzone, pominięcie wykonawcy; akapit dopisany (`0f8af9d`)
    - `[low]` `[patch]` brak końcowego `\n` w `deferred-work.md` — ta sama przyczyna co wiersz Blind Hunter; naprawione razem
    - `[low]` `[patch]` schemat nie wymienia linii `FAIL tests:` — ta sama przyczyna co wiersz Blind Hunter; naprawione razem
    - `[low]` `[reject]` względny `-TestsDir` przy innym katalogu PowerShell niż katalog procesu (`Test-Path` kontra `GetFullPath`) — bramka podaje ścieżkę bezwzględną; ten sam wzorzec ma `-MapPath` (`ReadAllText`); poprawka to nowy strażnik, a przypadek nie zdarza się w pracy
    - `[low]` `[patch]` cecha przed atrybutem z `{` albo `;` w argumencie (`[Foo(new[] { 1 })]`): nagłówek urywa się za klamrą i cecha ginie — potwierdzone, identyczne w `HeaderBefore` strażnika (kontrakt DW-407); do `DW-NEW-3.20-1` dopisano ten przypadek (`0f8af9d`)
    - `[false]` `[reject]` zmienna `record` + słowo (`foreach (var record in items)`) daje typ `in` — wzorzec strażnika jest ten sam; fałszywy typ leży w ciele klasy, więc jest zagnieżdżony i pomijany; po `in` nawias `)` ustawia licznik na −1, więc `{` nie jest ciałem (`BodyStart` −1)
  - Verification Gap (2 findings, wstępnie zweryfikowane):
    - `[low]` `[reject]` brak przypadku `reader-` dla rekordu bez ciała, konstruktora podstawowego i `where T : class` — jak pierwszy wiersz Blind Hunter (kontrakt 10 przypadków i 105); zostaje w `Open` uchwytu
    - `[low]` `[reject]` brak przypadku z klasą bez cechy po klasie z cechą (granica nagłówka przy `}`) — jak wyżej; `reader-two-top-level-classes` sprawdza odwrotną kolejność
  - Intent Alignment (opis, 12 punktów rozbieżności):
    - `[false]` `[reject]` czytanie B (test xUnit zamiast `test-coverage-map.ps1`) — plan wybrał czytanie A jawnie (Design Notes: odrzucone „test xUnit z bijekcją”); „test mapy” z AD-22 to `test-coverage-map.ps1`, krok `coverage-map` bramki
    - `[false]` `[reject]` czytnik zduplikowany zamiast ponownego użycia strażnika (czytanie C) — jak wiersz „dwa języki” wyżej
    - `[false]` `[reject]` bijekcja nie dostaje źródła w pamięci — to rodzaj `reader`; przypadki mapy mają kopię mapy i fixture z plikami zgodnie z macierzą I/O
    - `[false]` `[reject]` liczba 10 nie jest asserowana — bijekcja jest ogólna; 10 klas = 10 z `dotnet-list-desktop.log` w zapisie biegów (AC 4)
    - `[false]` `[reject]` wszystkie pozycje `live-only` — decyzja Design Notes („Status pozycji”)
    - `[false]` `[reject]` wymaganie 3 poza diffem (bramka, `MAP`) — dowód to bieg bramki `3.20-dev-1`, `GATE PASS`, linia `MAP` (Verification)
    - `[false]` `[reject]` `desktopExcluded` i `Notes` nietknięte — decyzja Epic Leada; ticket tego nie wymaga
    - `[false]` `[reject]` `not-applicable` / `live checks off` nie ma w polach mapy — to słowa planu o żywych punktach; pole `status` mapy ma trzy wartości
    - `[false]` `[reject]` brak asercji xUnit bijekcji poza `MinimumCases` — bijekcję asertuje krok `coverage-map` bramki, a `CoverageMapTestScriptTests` uruchamia skrypt (11 wyników `Passed`)
    - `[false]` `[reject]` `status` pozycji: wybór trójwartościowy użyty tylko jako `live-only` — jak wyżej
    - `[false]` `[reject]` „źródło w pamięci” częściowo — jak wyżej
    - `[false]` `[reject]` `AD-20` link tylko przez czerwony skrypt — jak wyżej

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
| test mapy na mapie repo | exit 0, 4,4 s (pwsh), 5,0 s (5.1) | exit 0, 5,2 s (pwsh, +0,8 s), 6,2 s (5.1, +1,2 s); próg 3 s na edycję: nie przekroczony |
| test mapy `-SelfTest` | `SELFTEST PASS: 87 cases`, 24,3 s (pwsh), 30,7 s (5.1) | `SELFTEST PASS: 105 cases`, 28,0 s (pwsh, +3,7 s), 35,9 s (5.1, +5,2 s); próg 15 s: nie przekroczony |
| bramka | `DOTNET passed=6162 ... desktopExcluded=110`, `RUNNER selftest passed=5120`, `RUNNER check passed=1346 skipped=30`, `coverage-map` 4,4 s (`3.19-merge-gate.log`) | te same liczby (`DOTNET passed=6162 failed=0 skipped=0 desktopExcluded=110`, `RUNNER selftest passed=5120`, `RUNNER check passed=1346 skipped=30`), `MAP covered=2 live-only=244 gap=31`, `coverage-map` 5,2 s |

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

**Record of the runs (dev stage, 2026-12-05, ran on ALDER, B760 Pro RS/D4, Windows 11 Home; kod na commicie `01871aa86b1fad1163e74a52bfcf0cf2a5241135`, baza `0b8796ad810c5c15d6f884526d99f102df3c9553`):**

Logi w `%TEMP%\mediastation-briefs\`. Żaden bieg nie miał testu czerwonego. Żaden bieg nie uruchomił testów `Desktop`, aplikacji, Edge z oknem ani żywego checku.

| Polecenie (jak uruchomione) | Exit | Wynik |
|---|---|---|
| `git merge-base --is-ancestor 0b8796ad810c5c15d6f884526d99f102df3c9553 HEAD` (przed zmianą) | 0 | worktree na bazie |
| `pwsh -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1 -SelfTest` (przed commitem, `3.20-dev-scratch-1.log`) | 0 | `SELFTEST PASS: 105 cases`, 26,8 s |
| `powershell ... tools/test-coverage-map.ps1 -SelfTest` (`3.20-dev-scratch-2.log`) | 0 | `SELFTEST PASS: 105 cases`, 34,3 s |
| `pwsh` i `powershell ... tools/test-coverage-map.ps1 -InventoryDir %TEMP%\mediastation-briefs\3.19-merge-gate\inventory` (przed commitem) | 0, 0 | `MAP covered=2 live-only=244 gap=31`, `MAPTEST PASS`, 4,8 s i 5,9 s |
| `pwsh -NoProfile -File %TEMP%\mediastation-briefs\3.20-map-neg.ps1 -Inventory ... -Exe pwsh` i `-Exe powershell` (`3.20-dev-map-neg.log`) | 0, 0 | `MAPNEG PASS`: kopia bez `desktop:...OskKeyShapeTests` exit 1 i jedna linia `FAIL` z tym id (tekst „the class has the Desktop trait (MediaStation.App.Tests/OskKeyShapeTests.cs) but no item in the map”); kopia z `desktop:...NoSuchTests` exit 1 i jedna linia `FAIL` z tym id; kopia bez zmian exit 0 (AC 2, obie edycje; folder kopii usunięty) |
| `git commit` (kod, schemat, mapa, test, `deferred-work.md`) | 0 | `01871aa86b1fad1163e74a52bfcf0cf2a5241135` |
| `pwsh -NoProfile -File %TEMP%\mediastation-briefs\3.20-mutations.ps1` (`3.20-dev-mutations.log`) | 0 | `MUTATIONS PASS`: kopia bez mutacji exit 0 `SELFTEST PASS: 105 cases` (dwa razy); bez reguły „klasa bez pozycji” exit 1, `FAIL desktop-class-without-item`, `FAIL desktop-new-class-without-item` (i `FAIL desktop-item-case-differs`); lekser bez zamiany tekstu literałów w `Code` exit 1, `FAIL reader-literals`; bez wykluczenia `bin`/`obj` exit 1, `FAIL desktop-class-in-bin-or-obj`; folder usunięty (AC 3) |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.20-dev-1` (`3.20-dev-test-1.log`, folder `3.20-dev-1-gate`) | 0 | `GATE PASS`; `PASS dotnet-test 266.4 s`, `PASS coverage-map 5.2 s`, `DOTNET passed=6162 failed=0 skipped=0 desktopExcluded=110`, `RUNNER selftest passed=5120`, `RUNNER check passed=1346 skipped=30`, `MAP covered=2 live-only=244 gap=31`; TRX: 11 wyników `CoverageMapTestScriptTests`, wszystkie `Passed` (AC 6) |
| porównanie id `desktop:` mapy z klasami `3.20-dev-1-gate\dotnet-list-desktop.log` | 0 | 10 klas, 10 pozycji, różnica 0; `Discovered 110 tests in 2 assemblies.`; wszystkie 10 pozycji `live-only` z `reason` i `run` (AC 4) |
| `pwsh` i `powershell ... tools/test-coverage-map.ps1 -SelfTest` (na commicie kodu, `3.20-dev-selftest-*.log`) | 0, 0 | `SELFTEST PASS: 105 cases`; 28,0 s i 35,9 s (+3,7 s i +5,2 s wobec 24,3 s i 30,7 s); `PASS` dla każdego z 19 nowych przypadków, brak `PASS desktop-item-schema-only` (AC 1, AC 5) |
| `pwsh` i `powershell ... tools/test-coverage-map.ps1 -InventoryDir ...` (na commicie kodu, `3.20-dev-maprun-*.log`) | 0, 0 | `MAP covered=2 live-only=244 gap=31`, `MAPTEST PASS`; 5,2 s i 6,2 s (+0,8 s i +1,2 s wobec 4,4 s i 5,0 s; próg 3 s) |
| `uv run --no-project python %TEMP%\mediastation-briefs\3.18-bytes.py` na 5 zmienionych plikach | 0 | `.ps1`, `.cs`, mapa, schemat: bez BOM, CRLF (liczba `lf` = `crlf`), 0 bajtów powyżej 0x7F; `deferred-work.md`: bez BOM, `crlf` 0 (LF) |

Po przeglądzie (poprawki `0f8af9de5b97d46b7b0aa700643a478e21fd515a`: komentarze nagłówka skryptu, schemat, `deferred-work.md`; bez zmiany kodu wykonywalnego):

| Polecenie (jak uruchomione) | Exit | Wynik |
|---|---|---|
| `pwsh` i `powershell ... tools/test-coverage-map.ps1 -SelfTest` (przed commitem poprawek, `3.20-dev-selftest2-*.log`) | 0, 0 | `SELFTEST PASS: 105 cases`; 27,1 s i 35,8 s |
| `pwsh` i `powershell ... tools/test-coverage-map.ps1 -InventoryDir ...` (`3.20-dev-maprun2-*.log`) | 0, 0 | `MAP covered=2 live-only=244 gap=31`, `MAPTEST PASS` |
| `dotnet test tests/MediaStation.Core.Tests --filter "FullyQualifiedName~CoverageMapTestScriptTests&Category!=Desktop"` (`3.20-dev-test-2.log`) | 0 | `total: 11`, `failed: 0`, `succeeded: 11`, `skipped: 0` |
| `3.18-bytes.py` na `tools/test-coverage-map.ps1`, `tools/coverage-map.schema.md` | 0 | bez BOM, CRLF, 0 bajtów powyżej 0x7F |

Bramki nie powtarzałem po poprawkach: zmieniły tylko komentarze skryptu, schemat i wpis `deferred-work.md`, a krok `dotnet-test` bramki (`CoverageMapTestScriptTests`) i `coverage-map` biegną na tych samych 11 wynikach i tej samej mapie.

**Live (not-applicable: live checks off):**
- Bieg L5 `dotnet test MediaStation.slnx --filter "Category=Desktop"`: `not-applicable`, powód `live checks off`.

## Auto Run Result

Etap planu, status wtedy `ready-for-dev` (bmad-build-auto, `3.20 full. Halt after planning.`), 2026-12-05, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `0b8796ad810c5c15d6f884526d99f102df3c9553`. Plan przeszedł bramkę READY FOR DEVELOPMENT; workflow zatrzymał się po planowaniu, jak każe wywołanie. Render skilla dał `[WinError 5]` przy zmianie nazwy; ponowiony przez `tools/render-skill-retry.py` (AGENTS.md).

Decyzje (auto), szczegóły w Design Notes: czytnik klas `Desktop` w `tools/test-coverage-map.ps1` jako port leksera i reguły nagłówka `DesktopTraitGuardTests` (czyste funkcje `ConvertTo-CSharpViews`, `Get-DesktopClassNames`; `Get-DesktopClasses` z pamięcią podręczną; cały `tests\` bez `bin`/`obj`; nowy parametr `-TestsDir`, bramka bez zmian); bijekcja `desktop:<pełna nazwa klasy>` w obie strony, pozycje `desktop:check-*#...` tylko ze schematem (3.21); 10 pozycji `live-only` z `run` = `dotnet test MediaStation.slnx --filter "Category=Desktop"`; self-test 105 przypadków (10 `reader-` na źródle w pamięci, 9 przypadków mapy, `desktop-item-schema-only` zastąpiony); `MinimumCases` 105; schemat mapy zaktualizowany; nowy wpis `DW-NEW-3.20-1` (luki czytnika wobec listy platformy testów, właściciel epic-zywy-bieg-raz-na-epike); dev uruchamia bramkę raz ze świeżym `-Ref`.

Lista 10 klas potwierdzona z `dotnet-list-desktop.log` bramki scalającej 3.19 (110 testów; testy bez zmian do bazy), bez budowania rozwiązania w planie. Biegi planu: `%TEMP%\mediastation-briefs\3.20-plan-test-1..4.log` (wszystkie exit 0, czerwonych testów brak).

### Etap dev (bmad-build-auto, `3.20 full`), 2026-12-05, ran on ALDER (B760 Pro RS/D4, Windows 11 Home)

Status: built. Baza `0b8796ad810c5c15d6f884526d99f102df3c9553`, commity: kod `01871aa86b1fad1163e74a52bfcf0cf2a5241135`, poprawki po przeglądzie `0f8af9de5b97d46b7b0aa700643a478e21fd515a`, plan (ostatni commit etapu).

**Zmiana.** Test mapy (`tools/test-coverage-map.ps1`) czyta klasy `Desktop` z kodu `tests\` (port leksera i reguł nagłówka `DesktopTraitGuardTests`) i sprawdza bijekcję `desktop:<pełna nazwa klasy>` w obie strony; mapa ma 10 pozycji `live-only`; self-test ma 105 przypadków (10 `reader-` na źródle w pamięci, 9 przypadków mapy).

**Pliki:**
- `tools/test-coverage-map.ps1` -- parametr `-TestsDir`, `ConvertTo-CSharpViews` (lekser), `Get-DesktopClassNames`, `Get-DesktopClasses` (pamięć podręczna), reguły bijekcji, rodzaj `reader` i folder `tests` w self-teście, nagłówek.
- `tools/coverage-map.json` -- 10 pozycji `desktop:` (277 pozycji, `MAP covered=2 live-only=244 gap=31`).
- `tools/coverage-map.schema.md` -- wiersz `id`, sekcja „Desktop classes”.
- `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs` -- `MinimumCases` 105.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- `DW-NEW-3.20-1`.

**Przegląd (thorough, 4 soczewki):** 31 wierszy: high 0, medium 0, low 15, false 16, maybe-false 0. Poprawki (patch): 7 wierszy w 4 poprawkach (akapit `-SelfTest` w nagłówku, linia `FAIL tests:` w nagłówku i schemacie, końcowy `\n` w `deferred-work.md`, dwie luki czytnika w `DW-NEW-3.20-1`). Odroczone: 0. Odrzucone: 24, każde z powodem w `## Review Triage Log`. Najważniejsze odrzucone: 3 przypadki `reader-` dla rekordu bez ciała / konstruktora podstawowego / `where T : class` i dla klasy bez cechy po klasie z cechą (luka siły self-testu; macierz I/O planu zamyka listę na 10 przypadków i 105), do decyzji Ticket Leada.

`followup_review_recommended`: `false` (patch tylko `low`, żaden `high`, zero `medium`).

**Weryfikacja:** pełny zapis poleceń z kodem wyjścia i commitem w `## Verification`. Bramka `-Ref 3.20-dev-1` (`%TEMP%\mediastation-briefs\3.20-dev-test-1.log`): `GATE PASS`, `DOTNET passed=6162 failed=0 skipped=0 desktopExcluded=110`, `RUNNER selftest passed=5120`, `RUNNER check passed=1346 skipped=30`, `MAP covered=2 live-only=244 gap=31`, `coverage-map` 5,2 s; `CoverageMapTestScriptTests` 11 z 11 `Passed`. Czerwonych testów: brak. Testy `Desktop`, aplikacja, Edge z oknem i żywe checki nie biegły (live checks off); punkt żywy: `not-applicable`, powód `live checks off`.

**Czas** (wzrost w granicach progów planu): test mapy +0,8 s (pwsh) i +1,2 s (5.1) na bieg; `-SelfTest` +3,7 s (pwsh) i +5,2 s (5.1). Dla Epic Leada: żaden próg (3 s i 15 s na edycję) nie jest przekroczony.

**Ryzyka szczątkowe:** (1) luki czytnika wobec listy platformy testów: `DW-NEW-3.20-1` (owner: epic-zywy-bieg-raz-na-epike); (2) reguły leksera bez własnego przypadku (rekord bez ciała, `where`, `@`, `struct`/`interface`/`enum`, nagłówek za klasą z cechą): zmiana tych linii nie da czerwonego self-testu; (3) AC 5 sprawdza zakres po ostatnim commicie planu (`git diff` bazy: pliki z Tasks i ten plan).
