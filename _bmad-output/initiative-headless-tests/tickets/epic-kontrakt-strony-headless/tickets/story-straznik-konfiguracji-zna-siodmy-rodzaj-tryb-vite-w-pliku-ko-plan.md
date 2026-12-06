---
title: 'Strażnik konfiguracji zna siódmy rodzaj: tryb Vite w pliku konfiguracji Vite (devCsp, DW-447)'
type: feature
ticket: '19'
created: '2026-12-06'
status: built
baseline_revision: 'd504595d759670def1206febd27540f91cf4e274'
route: full
route_source: pinned
risk: low
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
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
- [x] `tests/MediaStation.Core.Tests/ConfigurationPlaceGuardTests.cs` -- dodać stałą `KindViteMode = "Vite mode"`, pomocnik ścieżki `IsViteConfig` (ostatni segment pasuje do `^(?:vite|vitest)(?:\.[A-Za-z0-9_-]+)*\.config\.(?:ts|tsx|mts|cts|js|jsx|mjs|cjs)$` (rozszerzenia z `ScriptExtensions`), bez rozróżniania wielkości liter jak `Extension`) i regexy formy: `apply` jako klucz albo metoda (`(?<![\w$.])apply\s*[:(]`), słowo `command` albo `mode` (`(?<![\w$])(?:command|mode)(?![\w$])`), `import\s*\.\s*meta\s*\.\s*hot(?![\w$])`. W `ScriptPlaces` dla pliku z `IsViteConfig` zwracać miejsca `KindViteMode` (jedno na linię dzięki `DistinctBy` w `Compare`) -- siódmy rodzaj AD-20.
- [x] ten sam plik -- dodać do `ConfigurationPlaces` wpis `new("web/shell/vite.config.ts", KindViteMode, "apply: 'serve',", 1, "2026-12-06 (auto), the source of the shell: the devCsp plugin runs only in the Vite dev server (Debug) and gives it a CSP with ws: for HMR and the inline React preamble; the release CSP is in the meta tag of index.html, and the gate does not start the dev server (AD-20, DW-447, ticket 4.19)")`; zmienić test liczby na 9 wpisów (nazwa `The_closed_list_has_the_nine_entries_of_today_with_unique_keys`); zmienić „six kinds” na „seven kinds” w dokumentacji klasy, w komentarzu stałych i w `<summary>` `Analyze` -- lista ma miejsce dzisiejsze.
- [x] ten sam plik -- testy macierzy I/O: `[Fact]` dla `apply: 'build'` (nazwa pliku, linia, forma, `architecture`), `[Fact]` dla `import.meta.hot` w pliku konfiguracji, `[Theory]` form rodzaju, `[Theory]` podobnego tekstu (pusto), `[Theory]` form poza plikiem konfiguracji (pusto), `[Fact]` wpisu na liście (pusto), CRLF, `[Theory]` `IsViteConfig` (tak: `web/shell/vite.config.ts`, `web/vite.config.mts`, `web/vitest.config.ts`, `web/vitest.edge.config.ts`; nie: `web/shell/src/config.ts`, `web/viteconfig.ts`, `web/my.vite.config.ts.bak`, `web/vite.config.json`) -- dowód, że strażnik łapie defekt.
- [x] ten sam plik -- `[Fact]` na prawdziwym repo: `ReadScannedFiles(FindRepoRoot())` i `Analyze` z listą bez wpisu `devCsp` (filtr `Kind != KindViteMode`) daje dokładnie jeden problem z `web/shell/vite.config.ts:11:` i `apply: 'serve',`; dodatkowo asercja, że czytane pliki mają co najmniej jeden plik z `IsViteConfig` (reguła P2: strażnik, który nic nie znalazł, pada) -- Verify (2).
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- na końcu DW-447 dodać jedną linię `Update 2026-12-06 (auto), ticket 4.19, ran on ALDER (B760 Pro RS/D4, Windows 11 Home): strażnik zna siódmy rodzaj „tryb Vite” w plikach konfiguracji Vite (lista `ConfigurationPlaces` ma wpis `devCsp`, 9 wpisów; plan `_bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/tickets/story-straznik-konfiguracji-zna-siodmy-rodzaj-tryb-vite-w-pliku-ko-plan.md`). Zostają luki kontraktu: `import.meta['env']`, destrukturyzacja `import.meta`, `process.env['NODE_ENV']` i inne klucze, `define`, `%MODE%` w HTML, `import.meta.hot` poza plikiem konfiguracji Vite, `isPreview`/`isSsrBuild` z `ConfigEnv`, plik konfiguracji o innej nazwie (`--config`). Status bez zmian.` DW-445 i DW-446 bez zmian -- Verify (3).

**Acceptance Criteria:**
- Given repo na tej gałęzi, when biegnie `dotnet test --filter "Category!=Desktop"`, then wynik jest zielony, a log ma `ConfigurationPlaceGuardTests` z nowymi testami wśród wykonanych (nazwy w Implementation Notes).
- Given `ConfigurationPlaces` w pliku testu, when czytam listę, then ma 9 wpisów, a wpis `web/shell/vite.config.ts` rodzaju `Vite mode` ma powód z `2026-12-06 (auto)` i różnicą „źródło shella”.
- Given wpis DW-447, when czytam go po zmianie, then ma nową linię `Update` z datą 2026-12-06 i odsyłaczem do tego planu, status `open`; DW-445 i DW-446 mają ten sam tekst co na `d504595d`.
- Given `git diff --stat d504595d`, when go czytam, then zmienione są tylko plik testu, `deferred-work.md` i ten plan.

## Implementation Notes

Dev 4.19, 2026-12-06, ran on ALDER (B760 Pro RS/D4; `COMPUTERNAME` ALDER, sprawdzone w tej sesji). Worktree na bazie `d504595d` (`git merge-base --is-ancestor` exit 0). Brak pliku `_bmad/custom/config.user.toml` w worktree: skopiowany z głównego checkoutu (plik git-ignorowany), żeby `tickets.py find` znalazł inicjatywę `initiative-headless-tests`.

- Pliki: `tests/MediaStation.Core.Tests/ConfigurationPlaceGuardTests.cs` (jedyny plik kodu), `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (jedna nowa linia `Update` w DW-447), ten plan.
- Kod: stała `KindViteMode = "Vite mode"`; regexy `ViteApply`, `ViteCommandOrMode`, `ViteHot`, `ViteConfigName`; pomocnik `IsViteConfig(path)` (skrypt z `ScriptExtensions`, nazwa bez rozszerzenia pasuje do `^(?:vite|vitest)(?:\.[A-Za-z0-9_-]+)*\.config$`, bez rozróżniania wielkości liter, separator `\` zamieniany na `/`); w `ScriptPlaces` blok siódmego rodzaju tylko dla `IsViteConfig`. Jedno miejsce na linię dzięki `DistinctBy` w `Compare` (bez zmiany). `Compare` i jego komunikaty bez zmiany.
- Lista: wpis `devCsp` (`web/shell/vite.config.ts`, `Vite mode`, `apply: 'serve',`, 1) z powodem od `2026-12-06 (auto)` i różnicą „źródło shella”; test liczby zmieniony na `The_closed_list_has_the_nine_entries_of_today_with_unique_keys` (9 wpisów). „six” zmienione na „seven” w dokumentacji klasy, w komentarzu stałych i w `<summary>` `Analyze`.
- Główny test repo dostał asercję P2: co najmniej jeden plik `IsViteConfig` wśród czytanych.
- Nazwy nowych testów (macierz I/O → test): nowa wtyczka `apply: 'build'` → `A_second_plugin_with_apply_build_in_the_shell_config_is_a_problem_with_the_file_the_line_the_form_and_the_architecture`; `import.meta.hot` → `import_meta_hot_in_a_Vite_config_file_is_a_problem_with_the_file_and_the_kind`; formy rodzaju → `Each_form_of_the_Vite_mode_in_a_Vite_config_file_is_one_problem_per_line` (8 przypadków; `vitest.edge.config.ts` i `web/vitest.config.ts` w tym); komentarz czytany jako tekst → `The_Vite_mode_in_a_comment_of_a_Vite_config_file_is_read_as_text_so_the_guard_fails_closed`; podobny tekst → `A_similar_text_in_a_Vite_config_file_is_not_a_Vite_mode_place` (8); forma poza plikiem konfiguracji → `The_Vite_mode_outside_a_Vite_config_file_is_not_a_place_of_the_seventh_kind` (5); wpis na liście → `The_same_Vite_mode_place_on_the_list_is_not_a_problem`; CRLF → `The_Vite_mode_with_CRLF_gives_the_same_result`; nazwa pliku → `A_Vite_config_file_by_its_name` (6) i `A_file_that_is_not_a_Vite_config_file_by_its_name` (5); lista → `The_closed_list_has_the_nine_entries_of_today_with_unique_keys` i `The_entry_of_the_devCsp_plugin_is_a_Vite_mode_entry_of_the_shell_with_a_dated_reason`; repo bez wpisu → `Without_its_entry_the_devCsp_plugin_of_the_real_shell_config_is_a_problem`; repo dziś → `Every_configuration_dependent_place_of_the_repo_is_on_the_closed_list_and_every_entry_has_its_place` (istniejący); wpis bez miejsca (z przeglądu) → `A_Vite_mode_entry_with_no_place_in_the_config_file_is_a_problem`.
- Dowód porażki (Verify (1), (2)): wpis `devCsp` tymczasowo usunięty z listy, `Every_configuration_dependent_place_of_the_repo_is_on_the_closed_list_and_every_entry_has_its_place` czerwony z `web/shell/vite.config.ts:11: Vite mode 'apply: 'serve',' is a configuration-dependent place that is not on the closed list.`; wpis przywrócony (kopia pliku porównana przed przywróceniem, diff wrócił do stanu sprzed próby). Ten sam dowód stale daje test `Without_its_entry_...`.
- Pliki konfiguracji Vite w repo (`git ls-files`): `web/shell/vite.config.ts`, `web/vitest.config.ts`, `web/vitest.edge.config.ts`. Tylko pierwszy ma miejsce rodzaju (linia 11).
- Zapis plików: plik testu ma CRLF w drzewie roboczym (indeks LF, `core.autocrlf=true`); edycje przez skrypt Python zachowujące zakończenia linii, sprawdzone: brak samotnych CR i LF. `deferred-work.md` zostaje LF (`.gitattributes`).
- Zgodność z planem: bez odchyleń od kodu i zadań. Dodatki z przeglądu: jeden test wpisu bez miejsca (patrz triage) i rozszerzenie listy luk w linii `Update` DW-447.
- Open dla Winstona (poza zakresem ticketu, bez zmiany architektury): AD-20 w `architecture-mediastation.md` ma tekst „dziś 8 wpisów” i „Rodzaju „tryb Vite” strażnik jeszcze nie zna”; po tym tickecie jest 9 wpisów i strażnik zna rodzaj.
- Brak nowego wpisu DW (żaden defer `medium` ani `high`), więc brak placeholderów `DW-NEW-4.19-<k>`.

## Plan Change Log

## Review Triage Log

### 2026-12-06 — Review pass
- verdicts: 18 findings — high 0, medium 0, low 8, false 10, maybe-false 0 (patch: 4 wpisy `low`, wszystkie naprawione; reszta odrzucona z powodem w wierszu)
- Lenses: blind-hunter, edge-case-hunter, verification-gap, intent-alignment (4 subagenty, kontekst-wolne, jedna wiadomość).
- findings:
  - `[low]` `[reject]` Blind 1 / Edge 6 / Gap other 2: numer linii `web/shell/vite.config.ts:11:` w teście na prawdziwym repo jest kruchy — wiersz macierzy I/O („Repo bez wpisu `devCsp`”) wymaga dokładnie tego; zmiana pliku nad linią 11 da jasny czerwony z komunikatem o miejscu; poprawka wymagałaby zmiany kontraktu intencji.
  - `[low]` `[reject]` Blind 2: `command`/`mode` jako dowolne słowo w pliku konfiguracji jest za szerokie — to decyzja planu (Design Notes, kierunek bezpieczny, tak jak czytanie komentarzy JS); dziś żaden z trzech plików nie ma tych słów; koszt to wpis na liście przy nowym słowie, co jest celem strażnika.
  - `[low]` `[patch]` Blind 3 / Edge 1 / Edge 2: formy `apply` i `hot`, których regexy nie znają (klucz w cudzysłowie, skrót `{ apply }`, `plugin.apply = …`, `import.meta?.hot`, `import.meta['hot']`) — luki kontraktu rodzaju, nie błąd tego ticketu; poprawka: dopisane do listy luk w linii `Update` DW-447 (zapis w `deferred-work.md`, bez zmiany kodu; regex rozszerzony nie byłby „bezpośrednią poprawką”).
  - `[low]` `[patch]` Blind 4 / Edge 3: nazwa pliku `vite.config.<nazwa>.ts` (nie kończy się na `.config`) nie jest czytana — wzór nazwy to decyzja planu; poprawka: luka dopisana do linii `Update` DW-447 obok `--config`.
  - `[low]` `[patch]` Edge 4: wtyczka z `apply`/`mode` w osobnym module importowanym przez plik konfiguracji nie jest czytana — rodzaj jest „w pliku konfiguracji Vite” (tytuł AD-20); poprawka: luka dopisana do linii `Update` DW-447.
  - `[false]` `[reject]` Blind 5 / Edge 5: dwa przypadki negatywne (`.bak`, `.json`) „nie testują regexu” — przypadki `web/shell/src/config.ts` i `web/viteconfig.ts` testują bramkę nazwy, a `IsViteConfig` w teście nazw dostaje wszystkie pięć; przypadki `.bak` i `.json` dokumentują, że rozszerzenie wyklucza plik; bez szkody.
  - `[low]` `[patch]` Blind 6: brak testu, że wpis rodzaju `Vite mode` bez miejsca w źródle jest porażką — ogólne testy wpisu bez miejsca nie znają nowego rodzaju; poprawka: test `A_Vite_mode_entry_with_no_place_in_the_config_file_is_a_problem` (142 testy klasy zielone po poprawce).
  - `[false]` `[reject]` Blind 7 / Gap other 1: asercja `Contains("source of the shell", entry.Reason)` sprzężona z brzmieniem — kryterium akceptacji planu wymaga różnicy „źródło shella” w powodzie; asercja pilnuje tego kryterium.
  - `[false]` `[reject]` Blind 8: zdublowana asercja `IsViteConfig` i brak wykluczenia `node_modules` — druga asercja jest w teście P2 z planu (zadanie 4); `node_modules` wykluczają `SkippedFolders` w `IsScanned` i w `Walk` (testy `A_file_that_the_guard_does_not_read`, `The_walk_leaves_out_...`).
  - `[false]` `[reject]` Blind 9: nazwa planu w linii `Update` ucięta, status i właściciel niejasne, nieaktualny tekst „8 wpisów” w AD-20 — nazwa pliku ticketu jest taka (ucięta przez narzędzie), status zostaje `open` z planu, tekst AD-20 jest w Open dla Winstona (ten plan, Implementation Notes).
  - `[false]` `[reject]` Gap: brak luk weryfikacji (wynik `no gaps`) — brak zarzutu.
  - `[low]` `[reject]` Intent 3.1: test `import.meta.hot` sprawdza plik i rodzaj, nie formę — macierz wymaga „nazwy pliku i linii, rodzaj `Vite mode`”, co test sprawdza; forma nie jest w wierszu macierzy.
  - `[false]` `[reject]` Intent 3.3: wpis klucza po tekście linii `apply: 'serve',`, nie po nazwie wtyczki — klucz (plik, rodzaj, tekst linii) jest ustalony w planie i w istniejącym strażniku (AD-20); zmiana formatowania linii daje czerwień „wpis bez miejsca”, co jest zamierzone.
  - `[low]` `[reject]` Intent 3.4/3.5: zakres szerszy niż „funkcja konfiguracji” i niż jeden plik — decyzja planu (Design Notes) zapisana w planie; opis ticketu mówi „w pliku konfiguracji Vite”.
  - `[false]` `[reject]` Intent 3.6/3.7: odsyłacz do planu zamiast do testu i brak dowodu uruchomienia w diffie — plan jest odsyłaczem z ticketu (zadanie 5), a dowód uruchomienia jest w `## Verification`.
  - `[false]` `[reject]` Intent 3.2: porażka po usunięciu wpisu dowodzona na repo — zgodnie z Verify (2); bez rozbieżności.
  - `[false]` `[reject]` Intent 3.8: ograniczenia „bez zmiany `vite.config.ts` i architektury” spełnione — potwierdzenie, nie zarzut.
  - `[false]` `[reject]` Intent 3.1 (`apply: 'build'` na ścieżce shella) — zgodnie z macierzą; potwierdzenie, nie zarzut.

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

**Results (Dev 4.19, 2026-12-06, ran on ALDER, B760 Pro RS/D4; base `47be128d` + zmiany w drzewie roboczym, commit Dev poniżej w `## Auto Run Result`):**

| Polecenie | Exit | Wynik | Log |
|---|---|---|---|
| `git merge-base --is-ancestor d504595d759670def1206febd27540f91cf4e274 HEAD` | 0 | worktree na bazie | — |
| `dotnet build MediaStation.slnx` (przed i po łatce przeglądu) | 0 | 0 błędów; 0 ostrzeżeń w `ConfigurationPlaceGuardTests.cs` (14 i 5 ostrzeżeń cudzych plików, `dotnet build --no-incremental` ma 0 trafień na plik testu) | — |
| `dotnet test tests/MediaStation.Core.Tests --filter "FullyQualifiedName~ConfigurationPlaceGuardTests&Category!=Desktop"` (bieg 1, przed przeglądem) | 0 | 141 zielone, 0 czerwonych | `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.19-dev-test-1.log` |
| dowód porażki: wpis `devCsp` tymczasowo usunięty, `dotnet test tests/MediaStation.Core.Tests --filter "FullyQualifiedName~Every_configuration_dependent_place"` | 1 (zamierzone) | czerwony `Every_configuration_dependent_place_of_the_repo_is_on_the_closed_list_and_every_entry_has_its_place` z `web/shell/vite.config.ts:11: Vite mode 'apply: 'serve',' …`; wpis przywrócony | (wynik w Implementation Notes) |
| `dotnet test --filter "Category!=Desktop"` (raz, cały stos) | 0 | 6338 zielone, 0 czerwonych, 0 pominiętych, 2 min 26 s | `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.19-dev-test-2.log` |
| `dotnet test tests/MediaStation.Core.Tests --filter "FullyQualifiedName~ConfigurationPlaceGuardTests&Category!=Desktop"` (bieg 3, po łatce przeglądu: dodany test wpisu bez miejsca) | 0 | 142 zielone, 0 czerwonych | `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.19-dev-test-3.log` |
| `git diff --stat d504595d759670def1206febd27540f91cf4e274` | 0 | tylko plik testu, `deferred-work.md` i ten plan | — |

Czerwone testy: brak (poza zamierzonym dowodem porażki wyżej). Pełny bieg 2 poprzedza łatkę przeglądu (jeden dodany test w pliku, który bieg 3 uruchamia); po łatce nie biegł drugi pełny bieg, bo zmiana to jeden test w jednej klasie, a bieg 3 uruchamia całą klasę.

Macierz I/O: każdy wiersz ma test, który biegnie w biegu 3 (nazwy w Implementation Notes). Kryteria akceptacji 1–4 sprawdzone: wynik zielony i nowe testy w `ConfigurationPlaceGuardTests` (AC 1); 9 wpisów i powód `2026-12-06 (auto)` z „source of the shell” (AC 2, testy `The_closed_list_has_the_nine_entries_...` i `The_entry_of_the_devCsp_plugin_...`); linia `Update` w DW-447 z datą i odsyłaczem do planu, status `open`, DW-445 i DW-446 bez zmian (AC 3; `git diff` pokazuje jedną dodaną linię w `deferred-work.md`); diff tylko 3 pliki (AC 4).

Pozycje żywe: `not-applicable`, powód `live checks off` (strażnik to test L0 na tekstach plików; brak pozycji żywych). Bramka (`tools/run-gates.ps1`) nie biegła w tej sesji, zgodnie z briefem; uruchamia ją Epic Lead przy scaleniu.

## Auto Run Result

Status: built (2026-12-06, Dev 4.19, ran on ALDER). Plan `ready-for-dev` → `in-progress` → `in-review` → `built`. Commit: the Dev commit that holds this plan (its SHA is in the handoff `4.19-dev-handoff.md`; a plan cannot hold the SHA of its own commit).

**Summary.** `ConfigurationPlaceGuardTests` knows the seventh kind `Vite mode` (AD-20, DW-447): read only in Vite config files (`vite.config.*`, `vitest.config.*`, `vitest.<name>.config.*`), with three forms (`apply` as key or method, the words `command` and `mode`, `import.meta.hot`), one place per line, comments read as text (fail closed). The closed list has 9 entries; the new one is the `devCsp` plugin of `web/shell/vite.config.ts` with the reason of the difference "source of the shell". A new place of the kind with no entry is red, and so is the real repo without the `devCsp` entry. DW-447 has one new `Update` line (status unchanged, `open`).

**Files changed.**
- `tests/MediaStation.Core.Tests/ConfigurationPlaceGuardTests.cs`: constant, regexes, `IsViteConfig`, seventh-kind block in `ScriptPlaces`, list entry, count test (9), P2 assertion, 13 new test methods (and the renamed count test).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: one `Update` line at the end of DW-447; DW-445 and DW-446 unchanged.
- This plan.

**Review (thorough, 4 lenses, 1 pass).** 18 findings: high 0, medium 0, low 8, false 10, maybe-false 0. Patches applied: 4 (all `low`): one test for a `Vite mode` entry with no place; three gap notes (forms of `apply` and `hot` that the regexes do not know, the name `vite.config.<nazwa>.ts`, a plugin in a separate module) added to the `Update` line of DW-447. Deferred: 0 (no `medium` or `high`, so no `DW-NEW-4.19-<k>` entry and `deferred: []`). Rejected: 14 rows, each with its reason in `## Review Triage Log` (line number `:11:` required by the matrix; wide `command`/`mode` rule is a plan decision; wording check required by AC; others false or harmless).

**Follow-up review recommendation:** `false`. Patched entries by verdict: high 0, medium 0, low 4; no unverified risk to name.

**Verification.** See `## Verification`, "Results": build exit 0; full `dotnet test --filter "Category!=Desktop"` exit 0 (6338 passed); class run after the review patch exit 0 (142 passed); failure proof with the `devCsp` entry removed is red with `web/shell/vite.config.ts:11:`; all live items `not-applicable`, reason `live checks off`; the gate was not run (brief).

**Residual risks / Open.**
- Known gaps of the contract stay in DW-447 (listed in its new `Update`): quoted or shorthand `apply`, `plugin.apply = …`, `import.meta?.hot` and `import.meta['hot']`, `vite.config.<name>.ts`, a plugin in a module that the config imports, `--config`, `isPreview`/`isSsrBuild`, and the forms of the older text of DW-447.
- Open for Winston (no architecture change made here): AD-20 in `architecture-mediastation.md` still says "dziś 8 wpisów" and "Rodzaju „tryb Vite” strażnik jeszcze nie zna"; after this ticket the list has 9 entries and the guard knows the kind.
- The test on the real repo pins `web/shell/vite.config.ts:11:` as the matrix says; an edit above that line in the shell config changes the number and needs the test updated.
- The full run (6338) ran before the review patch (one extra test); the class run after the patch is green. No second full run (one added test in one class).
- Ticket 4.13 edits another test file; 4.19 touched no file of it, so no conflict is expected at the merge.
