---
title: 'Strażnik konfiguracji zna siódmy rodzaj: tryb Vite w pliku konfiguracji Vite (devCsp, DW-447)'
type: feature
ticket: '19'
created: '2026-12-06'
status: ready-for-dev
baseline_revision: 'd504595d759670def1206febd27540f91cf4e274'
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

**Problem:** Strażnik L0 `ConfigurationPlaceGuardTests` zna sześć rodzajów miejsc zależnych od konfiguracji (AD-20, „Konfiguracja”). AD-20 ma od 2026-12-06 siódmy rodzaj, „tryb Vite w pliku konfiguracji Vite” (`apply: 'serve'|'build'`, `command` albo `mode`, `import.meta.hot`), z jednym miejscem: wtyczka `devCsp` w `web/shell/vite.config.ts` (`apply: 'serve'`). Strażnik tego rodzaju nie czyta, więc nowe miejsce przechodzi bez decyzji architektury (DW-447).

**Approach:** Strażnik dostaje siódmy rodzaj `Vite mode`, czytany tylko w plikach konfiguracji Vite (nazwa `vite.config.*`, `vitest.config.*` albo `vitest.<nazwa>.config.*`). Lista `ConfigurationPlaces` dostaje wpis `devCsp` z powodem „źródło shella” (9 wpisów). Testy w pamięci dowodzą, że nowa forma bez wpisu daje porażkę, a test na prawdziwym pliku dowodzi, że usunięcie wpisu `devCsp` daje porażkę.

## Boundaries & Constraints

**Always:** Zmiana tylko w `tests/MediaStation.Core.Tests/ConfigurationPlaceGuardTests.cs` i w `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (linia `Update` w DW-447). Nowy rodzaj używa tej samej ścieżki co JS/TS: tekst czytany z komentarzami (fail closed), tekst miejsca to zwinięta linia (`Collapse`), klucz (plik, rodzaj, tekst) bez numeru linii, a komunikat porażki z `Compare` bez zmiany. Powód wpisu zaczyna się od `2026-12-06 (auto)`. Testy bez cechy `Desktop`. Kod, nazwy testów i komentarze po angielsku.

**Never:** Nie zmieniać `web/shell/vite.config.ts`, architektury ani tekstu starszych wpisów DW (tylko nowa linia `Update` w DW-447). Nie dodawać form spoza siódmego rodzaju (`import.meta['env']`, destrukturyzacja `import.meta`, `process.env['NODE_ENV']`, `define`, `%MODE%` w HTML): zostają w DW-447. Nie zamykać DW-445 ani DW-446 i nie zmieniać ich statusu. Nie dotykać plików ticketu 4.13 (nowy test L0 strażnika frameworków w `tests/MediaStation.Core.Tests`, osobny plik) ani `run-gates.ps1`. Nie dodawać wpisu DW-410. Nie uruchamiać Desktop testów ani żywych checków.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Nowa wtyczka `apply: 'build'` bez wpisu | `web/shell/vite.config.ts` w pamięci z drugą wtyczką `apply: 'build',` (linia 5), pusta lista | Jeden problem: `web/shell/vite.config.ts:5: Vite mode 'apply: 'build','`, tekst `architecture` | Porażka testu |
| `import.meta.hot` w pliku konfiguracji | `web/vite.config.mts` z `if (import.meta.hot) {}` | Jeden problem z nazwą pliku i linią, rodzaj `Vite mode` | Porażka testu |
| Formy rodzaju | `apply(config, env) {`, `apply : "serve"`, `defineConfig(({ command, mode }) => ({}))` (jedna linia = jedno miejsce), `mode: 'development',`, `import . meta . hot`, plik `vitest.edge.config.ts` i `web/vitest.config.ts` | Po jednym problemie na linię | Porażka testu |
| Wpis na liście | To samo źródło i wpis (plik, `Vite mode`, tekst linii) | Brak problemu | — |
| Podobny tekst, nie miejsce | `fn.apply(this, args)`, `Reflect.apply(f, t, a)`, `modes`, `commandLine`, `strictMode`, `import.meta.url`, `import.meta.hotkeys` w pliku konfiguracji | Brak problemu | — |
| Forma poza plikiem konfiguracji Vite | `web/shell/src/x.ts` z `apply: 'serve'`, `const mode = 1;`, `import.meta.hot` | Brak problemu (rodzaj czytany tylko w plikach konfiguracji; `import.meta.hot` w kodzie aplikacji zostaje luką w DW-447) | — |
| Repo dziś | Prawdziwe pliki, lista z 9 wpisami | Zero problemów | — |
| Repo bez wpisu `devCsp` | Prawdziwe pliki, lista bez wpisu `devCsp` | Dokładnie jeden problem z `web/shell/vite.config.ts:11:` i `apply: 'serve',` | Porażka testu |
| CRLF | Ten sam plik konfiguracji z `\r\n` | Ten sam wynik co z `\n` | — |

</intent-contract>

## Code Map

- `tests/MediaStation.Core.Tests/ConfigurationPlaceGuardTests.cs` -- jedyny plik kodu. Rodzaje: stałe `Kind*` (linie 19–24). Lista `ConfigurationPlaces` (47–71), rekord `ConfigurationPlace(File, Kind, Text, Count, Reason)`. Regexy JS: `ImportMetaEnv`, `NodeEnv` (96–98). `Analyze` (546) rozdziela pliki po rozszerzeniu na `CSharpPlaces` i `ScriptPlaces`; `ScriptPlaces` (700–719) czyta tekst z komentarzami, pomocnik `At` daje zwiniętą linię. `Compare` (721) daje komunikaty z `architecture` i `closed list`. Pomocniki testów: `Check`, `Entry` (875–879), `FindRepoRoot` (883). Test liczby wpisów `The_closed_list_has_the_eight_entries_of_today_with_unique_keys` (134–138) i dokumentacja klasy (7–15, „six kinds”).
- `web/shell/vite.config.ts` -- tylko do odczytu. Linia 11 `    apply: 'serve',` w `devCsp()` daje tekst wpisu `apply: 'serve',` (po `Collapse`). Plik nie ma dziś słów `mode`, `command` ani `import.meta.hot`.
- `web/vitest.config.ts`, `web/vitest.edge.config.ts` -- tylko do odczytu; pliki konfiguracji Vite w sensie tego ticketu; dziś bez form rodzaju (sprawdzone `grep -nwE "mode|command|apply"`), więc nie dają wpisów.
- `IsScanned` (807) -- bez zmiany: pliki konfiguracji w `web/` są już czytane (test `A_file_that_the_guard_reads` ma `web/shell/vite.config.ts`).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-447 (linia 4831), linie `Update` na końcu wpisu (4839–4840). DW-445 (4809) i DW-446 (4820) bez zmian.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md:1154–1156` -- tylko do odczytu; AD-20 definiuje siódmy rodzaj. Tekst „dziś 8 wpisów” i „Rodzaju „tryb Vite” strażnik jeszcze nie zna” będzie nieaktualny po tym tickecie (pozycja w Open dla Winstona).

## Tasks & Acceptance

**Execution:**
- [ ] `tests/MediaStation.Core.Tests/ConfigurationPlaceGuardTests.cs` -- dodać stałą `KindViteMode = "Vite mode"`, pomocnik ścieżki `IsViteConfig` (ostatni segment pasuje do `^(?:vite|vitest)(?:\.[A-Za-z0-9_-]+)*\.config\.(?:ts|tsx|mts|cts|js|jsx|mjs|cjs)$` (rozszerzenia z `ScriptExtensions`), bez rozróżniania wielkości liter jak `Extension`) i regexy formy: `apply` jako klucz albo metoda (`(?<![\w$.])apply\s*[:(]`), słowo `command` albo `mode` (`(?<![\w$])(?:command|mode)(?![\w$])`), `import\s*\.\s*meta\s*\.\s*hot(?![\w$])`. W `ScriptPlaces` dla pliku z `IsViteConfig` zwracać miejsca `KindViteMode` (jedno na linię dzięki `DistinctBy` w `Compare`) -- siódmy rodzaj AD-20.
- [ ] ten sam plik -- dodać do `ConfigurationPlaces` wpis `new("web/shell/vite.config.ts", KindViteMode, "apply: 'serve',", 1, "2026-12-06 (auto), the source of the shell: the devCsp plugin runs only in the Vite dev server (Debug) and gives it a CSP with ws: for HMR and the inline React preamble; the release CSP is in the meta tag of index.html, and the gate does not start the dev server (AD-20, DW-447, ticket 4.19)")`; zmienić test liczby na 9 wpisów (nazwa `The_closed_list_has_the_nine_entries_of_today_with_unique_keys`); zmienić „six kinds” na „seven kinds” w dokumentacji klasy, w komentarzu stałych i w `<summary>` `Analyze` -- lista ma miejsce dzisiejsze.
- [ ] ten sam plik -- testy macierzy I/O: `[Fact]` dla `apply: 'build'` (nazwa pliku, linia, forma, `architecture`), `[Fact]` dla `import.meta.hot` w pliku konfiguracji, `[Theory]` form rodzaju, `[Theory]` podobnego tekstu (pusto), `[Theory]` form poza plikiem konfiguracji (pusto), `[Fact]` wpisu na liście (pusto), CRLF, `[Theory]` `IsViteConfig` (tak: `web/shell/vite.config.ts`, `web/vite.config.mts`, `web/vitest.config.ts`, `web/vitest.edge.config.ts`; nie: `web/shell/src/config.ts`, `web/viteconfig.ts`, `web/my.vite.config.ts.bak`, `web/vite.config.json`) -- dowód, że strażnik łapie defekt.
- [ ] ten sam plik -- `[Fact]` na prawdziwym repo: `ReadScannedFiles(FindRepoRoot())` i `Analyze` z listą bez wpisu `devCsp` (filtr `Kind != KindViteMode`) daje dokładnie jeden problem z `web/shell/vite.config.ts:11:` i `apply: 'serve',`; dodatkowo asercja, że czytane pliki mają co najmniej jeden plik z `IsViteConfig` (reguła P2: strażnik, który nic nie znalazł, pada) -- Verify (2).
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- na końcu DW-447 dodać jedną linię `Update 2026-12-06 (auto), ticket 4.19, ran on ALDER (B760 Pro RS/D4, Windows 11 Home): strażnik zna siódmy rodzaj „tryb Vite” w plikach konfiguracji Vite (lista `ConfigurationPlaces` ma wpis `devCsp`, 9 wpisów; plan `_bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/tickets/story-straznik-konfiguracji-zna-siodmy-rodzaj-tryb-vite-w-pliku-ko-plan.md`). Zostają luki kontraktu: `import.meta['env']`, destrukturyzacja `import.meta`, `process.env['NODE_ENV']` i inne klucze, `define`, `%MODE%` w HTML, `import.meta.hot` poza plikiem konfiguracji Vite, `isPreview`/`isSsrBuild` z `ConfigEnv`, plik konfiguracji o innej nazwie (`--config`). Status bez zmian.` DW-445 i DW-446 bez zmian -- Verify (3).

**Acceptance Criteria:**
- Given repo na tej gałęzi, when biegnie `dotnet test --filter "Category!=Desktop"`, then wynik jest zielony, a log ma `ConfigurationPlaceGuardTests` z nowymi testami wśród wykonanych (nazwy w Implementation Notes).
- Given `ConfigurationPlaces` w pliku testu, when czytam listę, then ma 9 wpisów, a wpis `web/shell/vite.config.ts` rodzaju `Vite mode` ma powód z `2026-12-06 (auto)` i różnicą „źródło shella”.
- Given wpis DW-447, when czytam go po zmianie, then ma nową linię `Update` z datą 2026-12-06 i odsyłaczem do tego planu, status `open`; DW-445 i DW-446 mają ten sam tekst co na `d504595d`.
- Given `git diff --stat d504595d`, when go czytam, then zmienione są tylko plik testu, `deferred-work.md` i ten plan.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

Decyzje (2026-12-06 (auto), Plan 4.19):
- Plik konfiguracji Vite to plik o nazwie `vite.config.*`, `vitest.config.*` albo `vitest.<nazwa>.config.*`. Konfiguracja Vitest to konfiguracja Vite (`vitest/config` rozszerza `UserConfig`), a `mode` działa w niej tak samo. Dziś to trzy pliki: `web/shell/vite.config.ts`, `web/vitest.config.ts`, `web/vitest.edge.config.ts`.
- Rodzaj czytany jest tylko w pliku konfiguracji Vite, także `import.meta.hot`: tak mówi tytuł rodzaju w AD-20 i opis ticketu. `import.meta.hot` w kodzie aplikacji (`web/shell/src`) zostaje luką kontraktu w DW-447 (pozycja w Open).
- „`command` albo `mode` w funkcji konfiguracji”: regex nie zna zakresu funkcji, więc strażnik bierze każde słowo `command` i `mode` w pliku konfiguracji (także `mode: 'x'`, `config.mode`, `env.command`). Kierunek bezpieczny, jak czytanie komentarzy JS; dziś żaden z trzech plików nie ma tych słów.
- `apply` to klucz albo metoda (`apply: 'serve'`, `apply: fn`, `apply(config, env) {`); wywołanie przez kropkę (`fn.apply(`) nie jest miejscem.

Wzór (szkic, nie gotowy kod):

```csharp
if (IsViteConfig(file.RelativePath))
{
    foreach (var match in ViteApply.Matches(file.Text).Concat(ViteCommandOrMode.Matches(file.Text)).Concat(ImportMetaHot.Matches(file.Text)))
    {
        yield return At(KindViteMode, match.Index);
    }
}
```

## Verification

Maszyna planu: ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`; sprawdzone 2026-12-06). Dev sprawdza maszynę tym samym poleceniem; inna maszyna zmienia nazwę w linii `Update` DW-447. Każde polecenie: zapisać w planie polecenie, kod wyjścia i commit; pełny log każdego biegu `dotnet test` do `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.19-dev-test-<k>.log` (albo ścieżka z briefu Dev), z nazwą każdego czerwonego testu.

**Commands:**
- `dotnet build MediaStation.slnx` -- expected: exit 0, bez nowych ostrzeżeń w pliku testu.
- `dotnet test tests/MediaStation.Core.Tests --filter "FullyQualifiedName~ConfigurationPlaceGuardTests&Category!=Desktop"` -- expected: exit 0; nowe testy wśród wykonanych.
- `dotnet test --filter "Category!=Desktop"` -- expected: exit 0 (raz, dla zapisu; Verify (4)).
- Dowód porażki (Verify (1), (2)): tymczasowo usunąć wpis `devCsp` z listy i uruchomić test na repo -- expected: czerwony z `web/shell/vite.config.ts:11:` i `apply: 'serve',`; potem przywrócić wpis (nie commitować stanu czerwonego). Zapisać wynik w Implementation Notes.
- `git diff --stat d504595d759670def1206febd27540f91cf4e274` -- expected: tylko plik testu, `deferred-work.md` i plan.
- `tools/run-gates.ps1` -- bramka scalenia uruchamia Epic Lead (Verify (4) „bramka zielona”); sesja Dev uruchamia ją tylko, gdy jej brief na to pozwala. Strażnik biegnie w kroku `dotnet-test`.

**Live (not-applicable: live checks off):**
- Brak pozycji żywej: strażnik to test L0 na tekstach plików, bez aplikacji, okna i Edge. Gdyby jakaś była: `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: ready-for-dev (2026-12-06, Plan 4.19, ran on ALDER). Plan po bramce Ready for Development; przerwa po planowaniu zgodnie z briefem. Bez zmian kodu i bez biegów testów w tej sesji (brak logów `4.19-plan-test-<k>.log`).
