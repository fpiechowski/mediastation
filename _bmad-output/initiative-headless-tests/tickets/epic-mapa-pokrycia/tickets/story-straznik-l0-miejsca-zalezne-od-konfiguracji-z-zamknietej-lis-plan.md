---
title: 'Strażnik L0: miejsca zależne od konfiguracji z zamkniętej listy'
type: feature
ticket: 24
created: '2026-12-05'
status: ready-for-dev
baseline_revision: '1a9537cfb6d66745e855b42cf4491c1aee95607b'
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

**Problem:** Bramka buduje i testuje w Debug, a wydanie publikuje `Release` (AD-20, „Konfiguracja”; ADR `tools/adr-release-tests-in-default-configuration.md`). Nowe miejsce zależne od konfiguracji zmieni więc zachowanie wydania bez testu i bez decyzji architektury. Dziś nic tego nie pilnuje.

**Approach:** Nowa klasa xUnit `ConfigurationPlaceGuardTests` w `tests/MediaStation.Core.Tests` (wzór: `DesktopTraitGuardTests`, bez cechy `Desktop`, więc biegnie w kroku `dotnet-test` bramki, bez nowego kroku). Czysta funkcja czyta źródła `src/`, `web/` i pliki projektów MSBuild, znajduje miejsca sześciu rodzajów z AD-20 i porównuje je z zamkniętą listą dzisiejszych miejsc (8 pozycji, każda z powodem). Miejsce spoza listy albo pozycja listy bez miejsca to czerwień z nazwą pliku i komunikatem „idzie przez architekturę”.

## Boundaries & Constraints

**Always:**
- **Rodzaje miejsc (AD-20, zamknięte):**
  - `#if`: linia dyrektywy `#if` albo `#elif` (regex `^[ \t]*#[ \t]*(?:if|elif)\b` z `RegexOptions.Multiline`, na widoku `Code`), której wyrażenie zawiera jako słowo symbol zależny od konfiguracji. Symbole: stałe `DEBUG`, `RELEASE`, `SHELL_DEV_SERVER` oraz każdy symbol, który czytane pliki projektów dopisują do `DefineConstants` w elemencie zależnym od konfiguracji (wywód, punkt MSBuild). `#if NET10_0_OR_GREATER` nie jest miejscem.
  - `[Conditional]`: atrybut `Conditional` / `ConditionalAttribute` w liście atrybutów (`[` albo `,` przed nazwą, opcjonalnie `System.Diagnostics.`), z dowolnym argumentem, oraz każdy tekst `System.Diagnostics.ConditionalAttribute` (alias `using`).
  - `Debug.*`: `Debug.<nazwa>` bez `.` ani litery przed `Debug` (regex `(?<![\w.])Debug\s*\.\s*[A-Za-z_]`) oraz każdy tekst `System.Diagnostics.Debug` jako całe słowo (pełna nazwa, `using static`, alias). `LogLevel.Debug`, członek `Debug,` enuma `ILog` i `Debugger.IsAttached` nie są miejscem.
  - Warunek MSBuild: atrybut `Condition` dowolnego elementu pliku `.csproj`, `.props` albo `.targets`, który odwołuje się (`$(Nazwa` z dowolnym dalszym ciągiem, np. funkcją właściwości) do właściwości zależnej od konfiguracji. Zbiór startowy: `Configuration`, `Optimize`, `DebugSymbols`, `DebugType`, `DefineConstants`. Wywód (punkt stały po wszystkich czytanych plikach projektów): element właściwości (dziecko `PropertyGroup`) jest zależny, gdy warunek jego samego albo dowolnego przodka (`PropertyGroup`, `When`, `Target`) albo jego wartość odwołuje się do właściwości zależnej. Dziś daje to `MediaStationShellFromDevServer`, a z nim `SHELL_DEV_SERVER`. Czytnik: `System.Xml.Linq` z `LoadOptions.SetLineInfo` (komentarze XML nie są miejscem).
  - `import.meta.env.*` (regex `\bimport\s*\.\s*meta\s*\.\s*env\b`) i `process.env.NODE_ENV` (regex `\bprocess\s*\.\s*env\s*\.\s*NODE_ENV\b`) w plikach `.ts`, `.tsx`, `.mts`, `.cts`, `.js`, `.jsx`, `.mjs`, `.cjs`. Tekst czytany w całości, także komentarze (fail-closed, Design Notes).
- **Czytane pliki** (czysta funkcja filtra ścieżki, ścieżka względna od korzenia repo z `/`): `src/**/*.cs`; pliki projektów: `*.csproj`, `*.props`, `*.targets` w `src/**`, `tests/**`, `tools/**` i na najwyższym poziomie korzenia repo (bez rekurencji z korzenia: w głównym checkoucie leży `.worktrees/`); pliki JS/TS z `src/**` i `web/**`. Pomijane foldery (segment ścieżki): `bin`, `obj`, `node_modules`, `dist`, oraz `web/contracts/generated` i `web/contracts/schema` (git-ignored). Przejście po folderach omija te foldery, a nie filtruje plików po przejściu (`node_modules` jest duże).
- **C# czyta widok z `DesktopTraitGuardTests.Lex`:** `Code` (komentarze i tekst literałów zamienione na spacje) do wykrycia, `Full` (tylko komentarze zamienione) do tekstu klucza. W `DesktopTraitGuardTests.cs` zmieniają się tylko dwa modyfikatory: `private sealed record SourceViews` → `internal sealed record SourceViews` (linia 795) i `private static SourceViews Lex` → `internal static SourceViews Lex` (801). Klasa `Lexer` zostaje prywatna; zachowanie i testy tej klasy bez zmian.
- **Miejsce i klucz:** jedno miejsce na linię i rodzaj. Klucz = (ścieżka względna, rodzaj, tekst). Tekst: dla C# i JS/TS linia z widoku `Full` (C#) albo z pliku (JS/TS), przycięta, ze spacjami zwiniętymi do jednej; dla MSBuild `<NazwaElementu> Condition="<warunek ze zwiniętymi spacjami>"`. Linie liczone przez `\n` (CRLF daje ten sam wynik).
- **Zamknięta lista** `ConfigurationPlaces` w klasie testu: rekord (`File`, `Kind`, `Text`, `Count`, `Reason`). Powód zaczyna się od `2026-12-05 (auto), ` (regex `^\d{4}-\d{2}-\d{2} \(auto\)` jak `ReasonMarker`). Dzisiejsze 8 pozycji (tekst klucza dokładnie jak w źródle po zwinięciu spacji):
  1. `src/MediaStation.App/Shell/ShellOrigin.cs`, `#if`, `#if SHELL_DEV_SERVER`, 2 — źródło shella: dev server Vite (Debug, HMR) albo bundle przez wirtualny host; `IsDevServer` wyłącza Updater w buildzie z dev serverem (AD-13 „Środowiska”, AD-17, ticket 11.13).
  2. `src/MediaStation.App/Shell/ShellWindow.xaml.cs`, `#if`, `#if !SHELL_DEV_SERVER`, 1 — build z bundlem wyłącza DevTools i skróty przeglądarki i mapuje host shella na `<exe>/shell` (AD-13).
  3. `src/MediaStation.App/MediaStation.App.csproj`, MSBuild, `MediaStationShellFromDevServer Condition="'$(Configuration)' == 'Debug'"`, 1 — jedyny przełącznik źródła shella: Debug = dev server.
  4. ten sam plik, `DefineConstants Condition="'$(MediaStationShellFromDevServer)' == 'true'"`, 1 — symbol `SHELL_DEV_SERVER` dla C#.
  5. ten sam plik, `Exec Condition="'$(MediaStationShellFromDevServer)' == 'true'"`, 1 — build z dev serverem robi tylko `npm run typecheck`.
  6. ten sam plik, `Exec Condition="'$(MediaStationShellFromDevServer)' != 'true'"`, 1 — build z bundlem robi `npm run build:shell`; bramka buduje bundle krokiem `npm-build-shell` (3.23).
  7. ten sam plik, `ItemGroup Condition="'$(MediaStationShellFromDevServer)' != 'true'"`, 1 — bundle shella idzie do `<exe>/shell`.
  8. ten sam plik, `Error Condition="'$(MediaStationShellFromDevServer)' != 'true' and !Exists('$(MediaStationShellDist)index.html')"`, 1 — build z bundlem bez `index.html` pada.
- **Problemy (czerwień):** (a) klucz źródła bez pozycji listy albo z liczbą większą niż `Count`: komunikat `<plik>:<linia>: <rodzaj> '<tekst>' is a configuration-dependent place that is not on the closed list. A new place goes through the architecture (AD-20, "Konfiguracja"): add it to ConfigurationPlaces only after that decision.`; (b) pozycja listy z liczbą większą niż w źródle (także 0): komunikat z plikiem, tekstem i obiema liczbami, „correct or remove the entry”; (c) pozycja bez powodu z datą i `(auto)`; (d) plik projektu, którego `System.Xml.Linq` nie czyta: komunikat z plikiem i błędem parsera.
- **Strażnik, który nic nie znalazł, pada** (P2 retro, jak `DesktopTraitGuardTests`): test repo sprawdza, że przeczytał co najmniej jeden plik `.cs`, jeden JS/TS i jeden plik projektu, a wywód dał `MediaStationShellFromDevServer` i symbol `SHELL_DEV_SERVER`.
- Kod, komentarze i komunikaty po angielsku, ASD-STE100, tylko ASCII; `.cs` bez BOM, CRLF w drzewie roboczym (jak inne pliki testów). `deferred-work.md`: UTF-8 bez BOM, LF, po polsku, kończy się `\n`.
- Wpisy DW luk kontraktu: nagłówek `### DW-NEW-3.24-<k>: ...` (k od 1), w każdym cytowaniu ten sam symbol, bez numeru (brief).

**Never:**
- Bez zmiany kodu produkcyjnego (`src/`, `web/`), plików projektów, `tools/run-gates.ps1` (bez nowego kroku bramki), `.github/`, `AGENTS.md`, `_bmad/custom/`, architektury, ADR w `tools/adr-*.md` i `docs/`.
- Bez zmiany zachowania `DesktopTraitGuardTests` (poza dwoma modyfikatorami) i bez cechy `Desktop` na nowej klasie.
- Bez naprawy DW-429..DW-433; bez edycji innych wpisów DW; bez pól `tracker_id`/`remote` i bez narzędzi trackera.
- Bez nowego rodzaju miejsca poza sześcioma z AD-20 (np. `import.meta.hot`, `apply: 'serve'`): to zmiana listy w AD-20, idzie pod `Open` uchwytu i do wpisu DW.
- Bez żywego checku, aplikacji, Edge z oknem i konta Netflix; testy .NET tylko z `--filter "Category!=Desktop"` (live checks off).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| nowy `#if DEBUG` | `src/Foo/New.cs` z `#if DEBUG`, pusta lista | 1 problem z `src/Foo/New.cs`, numerem linii, `#if DEBUG` i `architecture` | — |
| to samo na liście | jw., lista `(src/Foo/New.cs, #if, #if DEBUG, 1, "2026-12-05 (auto), test")` | brak problemów | — |
| `import.meta.env.MODE` | `web/shell/src/x.ts`, pusta lista | 1 problem z `web/shell/src/x.ts` | — |
| `[Conditional("DEBUG")]` | metoda w `src/Foo/C.cs` | 1 problem z `src/Foo/C.cs` | — |
| inne formy | `# if (DEBUG && X)`, `#elif RELEASE`, `System.Diagnostics.Debug.Assert(x);`, `Debug.WriteLine(x);`, `using static System.Diagnostics.Debug;`, `process.env.NODE_ENV` w `.mjs`, `[Obsolete, Conditional("X")]` | każde: 1 problem | — |
| nie-miejsca | `#if NET10_0_OR_GREATER`, `LogLevel.Debug`, `Debug,` w enumie, `Debugger.IsAttached`, `// Debug.Assert`, `"#if DEBUG"` i `"Debug.Assert"` w literale, `<!-- Condition="'$(Configuration)'" -->`, `Condition="'$(SkipWebBuild)' == 'true'"` | brak problemów | — |
| wywód MSBuild | `.csproj`: `<Foo Condition="'$(Configuration)' == 'Debug'">true</Foo>`, `<DefineConstants Condition="'$(Foo)' == 'true'">$(DefineConstants);BAR</DefineConstants>`, `<Exec Condition="'$(Foo)' != 'true'" />`; `.cs` z `#if BAR` | problemy dla `Foo`, `DefineConstants`, `Exec` i `#if BAR` (4) | — |
| liczba | dwa `#if SHELL_DEV_SERVER`, pozycja z `Count` 1 | 1 problem (nowe miejsce) | — |
| pozycja bez miejsca | lista z pozycją, źródło bez niej | 1 problem z plikiem i tekstem pozycji | — |
| pozycja bez powodu | `Reason` bez daty i `(auto)` | 1 problem | — |
| CRLF | ten sam plik z `\r\n` | ten sam wynik i ta sama linia | — |
| filtr ścieżek | `web/node_modules/x/i.js`, `web/shell/dist/a.js`, `src/A/obj/G.cs`, `web/contracts/generated/a.ts`, `.worktrees/x/src/A.cs` | nie czytane; `web/shell/src/main.tsx`, `src/A/B.cs`, `tools/x/x.csproj`, `Directory.Build.props` czytane | — |
| repo | prawdziwe `src/`, `web/`, pliki projektów, lista 8 pozycji | brak problemów; liczby przeczytanych plików > 0; wywód ma `MediaStationShellFromDevServer` i `SHELL_DEV_SERVER` | brak plików: czerwień „the guard found no ...” |

</intent-contract>

## Code Map

Numery linii na `1a9537cfb6d66745e855b42cf4491c1aee95607b`. Maszyna planu: ALDER (`ALDER`, płyta B760 Pro RS/D4, Windows 11 Home).

- `tests/MediaStation.Core.Tests/DesktopTraitGuardTests.cs` (1105 linii, CRLF): wzór klasy i testów (sekcje „The real files”, „In memory”, „The pure function”); `ReasonMarker` 77; `SourceViews` 795 i `Lex` 801 (tylko modyfikatory na `internal`); `Lexer` 808–1067 (bez zmian); `FindRepoRoot` 1092–1103 (wzór, każda klasa testów ma własną kopię: `CheckInventoryTests`, `RunGatesScriptTests` i inne); filtr `bin`/`obj` 1079.
- `src/MediaStation.App/Shell/ShellOrigin.cs` 17 i 23: `#if SHELL_DEV_SERVER` (pozycja 1, `Count` 2). Tylko czytany.
- `src/MediaStation.App/Shell/ShellWindow.xaml.cs` 55: `#if !SHELL_DEV_SERVER` (pozycja 2). Tylko czytany.
- `src/MediaStation.App/MediaStation.App.csproj` (CRLF): 72 `MediaStationShellFromDevServer` (pozycja 3), 73 `DefineConstants` (4), 98 `Exec typecheck` (5), 100 `Exec build:shell` (6), 102 `ItemGroup` (7), 107 `Error` (8). Nie są miejscem: 83 `Content Condition` (`SkipWebBuild`), 87 `Target BuildWeb Condition` (`DesignTimeBuild`, `SkipWebBuild`), 94 `Exec npm ci Condition` (`Exists`), 88 `Properties="Configuration=$(Configuration)"` i 91 `-c $(Configuration)` (przekazanie konfiguracji, nie warunek). Tylko czytany.
- Pozostałe pliki projektów (bez warunku na konfigurację): `src/MediaStation.Core/MediaStation.Core.csproj`, `tests/MediaStation.App.Tests/*.csproj`, `tests/MediaStation.Core.Tests/*.csproj` (linkuje `ShellOrigin.cs`, 115), `tools/MediaStation.LogAppendCheck`, `tools/audio-probe`, `tools/hook-probe`, `tools/osk-overlay-probe`, `tools/sdl-app-standin`. Brak `*.props` i `*.targets` w repo.
- `web/` (93 `.ts`, 11 `.tsx`, 3 `.mjs` w git): zero `import.meta.env` i `process.env`. `web/shell/vite.config.ts`: wtyczka `devCsp` z `apply: 'serve'` (luka kontraktu, DW-NEW-3.24-3). `web/page/drivers/netflix/fixtures/*.html`: zrzuty obcych stron, nie czytane (tylko JS/TS).
- `src/`: zero `[Conditional`, zero `Debug.`/`System.Diagnostics.Debug`; `src/MediaStation.Core/Logging/ILog.cs` 9 ma członka `Debug,` (nie-miejsce).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (LF, 4804 linie, kończy się `\n`, ostatni numer DW-444): wzór wpisu DW-442 4778–4785; nowe wpisy na końcu pliku.
- `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj`: `Nullable` i `ImplicitUsings` włączone, xunit.v3; nowy plik `.cs` wchodzi sam (bez wpisu w csproj).

## Tasks & Acceptance

**Execution:**
- [ ] `tests/MediaStation.Core.Tests/DesktopTraitGuardTests.cs` -- `SourceViews` i `Lex` na `internal` -- jeden lekser C# dla obu strażników.
- [ ] `tests/MediaStation.Core.Tests/ConfigurationPlaceGuardTests.cs` -- nowa klasa: `ConfigurationPlaces` (8 pozycji), czysta funkcja `Analyze(files, closedList)` z wywodem MSBuild, filtr ścieżek, przejście po folderach, test repo (`Every_configuration_dependent_place_of_the_repo_is_on_the_closed_list_and_every_entry_has_its_place`) i testy w pamięci dla każdego wiersza macierzy -- verify (1), (2).
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- wpisy `DW-NEW-3.24-1`, `DW-NEW-3.24-2`, `DW-NEW-3.24-3` na końcu (treść w Design Notes, format DW-442) -- decyzja Sofii z wpisu (luki kontraktu jako DW).
- [ ] Ten plan -- zapis poleceń, nazwy testów strażnika, wynik bramki -- verify (2), (3).

**Acceptance Criteria:**
- Given gałąź z tą zmianą, when biegnie `dotnet test --project tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&(FullyQualifiedName~ConfigurationPlaceGuardTests|FullyQualifiedName~DesktopTraitGuardTests)"`, then exit 0, każdy test obu klas `Passed`, a liczba testów `DesktopTraitGuardTests` jest taka sama jak na `1a9537c` (zapis w planie).
- Given ta sama gałąź po ostatnim commicie kodu, when bramka biegnie raz ze świeżym `-Ref` (`pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.24-dev-<k>`), then `GATE PASS`, `DOTNET ... failed=0 skipped=0 desktopExcluded=110`, a każdy test `ConfigurationPlaceGuardTests` ma `PASS` w `<LogDir>\inventory\dotnet.jsonl`; plan wymienia ich nazwy i różnicę `DOTNET passed` względem 3.23 (6174) z powodem.
- Given ta sama gałąź, when sprawdzić bajty i diff, then nowy `.cs` tylko ASCII, bez BOM, CRLF w drzewie roboczym; diff `DesktopTraitGuardTests.cs` zmienia tylko dwie linie (modyfikatory), z CRLF; `deferred-work.md` bez BOM, LF, kończy się `\n`; `git diff 1a9537cfb6d66745e855b42cf4491c1aee95607b --stat` pokazuje tylko pliki z Tasks.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

- **Dlaczego klucz z tekstem i liczbą, a nie numer linii:** numer linii zmienia każda edycja nad miejscem; tekst i liczba zmieniają się tylko wtedy, gdy miejsce się zmienia. Dwie identyczne linie w jednym pliku (`ShellOrigin.cs`) dają jedną pozycję z `Count` 2.
- **Dlaczego wywód MSBuild:** AD-20 mówi „warunek na `Configuration` albo na właściwości od niej zależnej”. Stała lista nazw przegapi nową właściwość pochodną; wywód po plikach projektów ją widzi. Zbiór startowy SDK (`Optimize`, `DebugSymbols`, `DebugType`, `DefineConstants`) to właściwości, które SDK ustawia różnie w Debug i `Release`.
- **Dlaczego JS/TS bez usuwania komentarzy:** prosty skaner komentarzy JS myli się na literałach regex i szablonach; błąd skanera mógłby ukryć miejsce (fail-open). Tekst w komentarzu daje fałszywą czerwień (fail-closed), którą autor usuwa zmianą komentarza. C# ma lekser `DesktopTraitGuardTests`, więc tam komentarze i literały nie są miejscem.
- **Dlaczego `internal` zamiast kopii leksera:** 260 linii kopii to dwa miejsca do naprawy przy każdej luce (DW-407). Zmiana dwóch modyfikatorów nie zmienia zachowania; testy `DesktopTraitGuardTests` to pokazują.
- **Szkic danych** (nazwy dowolne poza `ConfigurationPlaces` i nazwami testów z Tasks):

  ```csharp
  private sealed record ConfigurationPlace(string File, string Kind, string Text, int Count, string Reason);
  private sealed record SourceFile(string RelativePath, string Text);
  // Kinds: "#if", "[Conditional]", "Debug.*", "MSBuild condition", "import.meta.env", "process.env.NODE_ENV"
  private static IReadOnlyList<string> Analyze(IReadOnlyList<SourceFile> files, IReadOnlyList<ConfigurationPlace> closedList);
  private static bool IsScanned(string relativePath);
  ```

- **Treść wpisów DW** (dev wpisuje je na końcu `deferred-work.md`; `origin: 3.24 (strażnik L0 konfiguracji), 2026-12-05 (auto), Plan 3.24; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)`, `source_spec:` ten plan (`## Design Notes`), `severity: low`, `owner: epic-mapa-pokrycia (Epic Lead decyduje; zmiana listy rodzajów idzie przez architekturę, AD-20)`, `status: open`):
  - `### DW-NEW-3.24-1: Strażnik konfiguracji (C#) nie widzi miejsc zależnych od konfiguracji spoza swojego kontraktu.` `location: tests/MediaStation.Core.Tests/ConfigurationPlaceGuardTests.cs`. `reason:` strażnik czyta tylko `src/**/*.cs` i symbole z czytanych plików projektów; nie widzi symbolu z linii poleceń (`-p:DefineConstants=` w `tools/package.ps1` albo w workflowach), z `Directory.Build.*` nad repo ani z pakietów NuGet, kodu generowanego (`obj/`, generatory źródeł), odczytu konfiguracji w czasie biegu (`AssemblyConfigurationAttribute`, `DebuggableAttribute`) ani atrybutu pochodnego od `ConditionalAttribute` w innym pliku (pomocnik w innym pliku, jak DW-407). Dyrektywa w literale wieloliniowym albo komentarzu blokowym jest widziana poprawnie (lekser), ale `#if` w nietypowej formie, której regex dyrektywy nie zna (np. znak spoza `[ \t]` przed `#`), nie. Dziś żaden przypadek nie występuje.
  - `### DW-NEW-3.24-2: Strażnik konfiguracji (MSBuild) widzi tylko warunki i zbiór startowy pięciu właściwości.` `location:` jw. `reason:` inne właściwości SDK zależne od konfiguracji (np. `DebuggerSupport`, domyślne `Publish*`) i warunki w plikach importowanych spoza `src/`, `tests/`, `tools/` i korzenia repo nie są widziane; przekazanie `$(Configuration)` poza warunkiem (`Properties="Configuration=$(Configuration)"` i `-c $(Configuration)` w `BuildWeb`, `MediaStation.App.csproj` 88 i 91) z założenia nie jest miejscem. Dziś żaden przypadek nie występuje.
  - `### DW-NEW-3.24-3: Strażnik konfiguracji (web) nie widzi zależności od trybu Vite poza `import.meta.env` i `process.env.NODE_ENV`.` `location:` jw. oraz `web/shell/vite.config.ts` (`devCsp`). `reason:` nie są widziane: `import.meta['env']`, `const { env } = import.meta`, `import.meta.hot` (tylko dev server), `apply: 'serve'|'build'` wtyczki Vite, `mode`/`command` w funkcji konfiguracji, `define` w Vite albo esbuild, podmiana `%MODE%`/`%DEV%` w HTML, inne klucze `process.env`; pliki `.html` nie są czytane (fikstury to zrzuty obcych stron). Dziś występuje jeden przypadek: wtyczka `devCsp` (`apply: 'serve'`) daje dev serverowi inny CSP niż bundle. To różnica „źródło shella” z AD-20, ale poza rodzajami z jego listy; czy rodzaje rosną, decyduje architektura (Winston).

## Verification

**Commands:**
- `dotnet test --project tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&(FullyQualifiedName~ConfigurationPlaceGuardTests|FullyQualifiedName~DesktopTraitGuardTests)"` (całe wyjście do `%TEMP%\mediastation-briefs\3.24-dev-test-<k>.log`, k liczy biegi) -- expected: exit 0, zero `failed`; plan zapisuje liczbę testów obu klas i nazwy czerwonych testów, gdy są.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.24-dev-<k>` raz, na ostatnim commicie kodu (całe wyjście do `%TEMP%\mediastation-briefs\3.24-dev-gate-<k>.log`; świeży `-Ref` przy każdym biegu, DW-421; `FAIL gate-mutex` = could-not-run, nowy `-Ref`) -- expected: `GATE PASS`, `DOTNET passed=<n> failed=0 skipped=0 desktopExcluded=110`, testy `ConfigurationPlaceGuardTests` `PASS` w `inventory\dotnet.jsonl`. Krok `dotnet-test` bramki to `dotnet test --filter "Category!=Desktop"` z verify (3); osobnego pełnego biegu `dotnet test` nie ma.
- Bajty: nowy `.cs` bez bajtu > 0x7F, bez BOM, każde `\n` po `\r`; `DesktopTraitGuardTests.cs` (ma znaki spoza ASCII w komentarzach już na bazie) bez BOM, z CRLF, diff tylko dwie linie; `deferred-work.md` bez BOM, bez `\r`, kończy się `\n`; `git diff 1a9537cfb6d66745e855b42cf4491c1aee95607b --stat` -- expected: tylko pliki z Tasks.

**Live (not-applicable: live checks off):**
- Brak pozycji: ticket nie ma kryterium, które wymaga aplikacji, okna, zrzutu ekranu, logu działającej aplikacji ani żywego checku `tools/check-*.ps1`.

## Auto Run Result

Plan 3.24, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), 2026-12-05, baza `1a9537cfb6d66745e855b42cf4491c1aee95607b` (sprawdzona: `git merge-base --is-ancestor` exit 0). Status: `ready-for-dev` (zatrzymanie po planie, zgodnie z poleceniem). Etap planu nie uruchamiał testów ani bramki. Decyzje `(auto)` (2026-12-05, Plan 3.24): klucz pozycji to (plik, rodzaj, tekst, liczba), bez numeru linii; wywód właściwości MSBuild zależnych od konfiguracji ze zbiorem startowym SDK; JS/TS czytane z komentarzami (fail-closed); lekser C# współdzielony przez `internal` w `DesktopTraitGuardTests` (dwa modyfikatory); trzy wpisy DW luk kontraktu (`DW-NEW-3.24-1..3`) zapisuje etap dev.
