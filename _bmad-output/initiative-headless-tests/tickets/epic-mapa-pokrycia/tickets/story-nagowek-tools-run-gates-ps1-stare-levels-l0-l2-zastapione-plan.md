---
title: 'Nagłówek tools/run-gates.ps1: stare „levels L0-L2” zastąpione'
type: chore
ticket: 27
created: '2026-12-05'
status: built
baseline_revision: 'dd9134d54af1a95f7faf57d4971d016ff8c15c14'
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

**Problem:** `.SYNOPSIS` skryptu `tools/run-gates.ps1` (linia 3) mówi „levels L0-L2, the self-tests of the live checks and the pure checks”. Bramka biegnie jednak L0, L1, L2 i L4 z AD-18 (self-testy i czyste checki to L4), a L3 dochodzi dopiero z epic-kontrakt-strony-headless (AD-20, „Jeden skrypt bramki”). Tekst wprowadza czytelnika w błąd.

**Approach:** Zmienić tylko zdanie nagłówka (`.SYNOPSIS`, linie 3–4): nazwać poziomy L0, L1, L2 i L4, krok tabeli każdego poziomu, test mapy (AD-22) jako ostatni krok i L3 jako poziom bez kroku do epic-kontrakt-strony-headless. Kod i zachowanie bez zmian.

## Boundaries & Constraints

**Always:**
- Zmiana tylko w bloku pomocy `<# ... #>` (linie 1–131) `tools/run-gates.ps1`, w `.SYNOPSIS`. Nowe zdanie zgadza się z tabelą AD-18 i z listą kroków `.DESCRIPTION` (numery 1–10): L0 (strażnicy źródeł) i L1 (testy xUnit bez cechy `Desktop`) w kroku 1 `dotnet-test`; L2 (Vitest w `web/`) w kroku 7 `npm-test`; L4 (self-testy checków, `node --test`, czyste checki) w krokach 8 `selftests` i 9; test mapy pokrycia (AD-22) w kroku 10 `coverage-map`; L3 (kontrakt strony w Edge z `--headless=new`) bez kroku do epic-kontrakt-strony-headless.
- Tekst po angielsku, ASD-STE100, tylko ASCII; plik zostaje bez BOM, z CRLF. Bez znaku `–` (en dash).
- Komentarze w liniach 178 i 921 (L3 jako przyszły krok `npm-test-edge` / `Invoke-EdgeStep`) już są poprawne: zostają bez zmian.

**Never:**
- Bez zmiany kodu, tabel `$stepTable` i `$pureCheckTable`, kroku bramki, raportu, `-SelfTest` ani testów (`tests/`). Bez nowego testu tekstu nagłówka (decyzja niżej).
- Bez zmian w `AGENTS.md`, architekturze, ADR, `.github/`, `_bmad/custom/` i `deferred-work.md`. Bez naprawy DW-429..DW-433.
- Bez pól `tracker_id`/`remote` i bez narzędzi trackera; opis ticketu bez zmian.
- Bez żywego checku, aplikacji, Edge z oknem i konta Netflix; testy .NET tylko z `--filter "Category!=Desktop"`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| stary tekst | `git grep -n -e "L0-L2" -- tools/run-gates.ps1` | brak trafień (exit 1) | — |
| pomoc skryptu | `pwsh -NoProfile -Command "(Get-Help ./tools/run-gates.ps1).Synopsis"` | tekst ma `L0`, `L1`, `L2`, `L4`, `L3` i `epic-kontrakt-strony-headless`; nie ma `L0-L2` | brak `.Synopsis` = blok pomocy zepsuty, poprawić |
| parser | `[Parser]::ParseFile` na skrypcie | 0 błędów | — |

</intent-contract>

## Code Map

Numery linii na `dd9134d54af1a95f7faf57d4971d016ff8c15c14`. Maszyna planu: ALDER (`ALDER`, płyta B760 Pro RS/D4, Windows 11 Home).

- `tools/run-gates.ps1` (1343 linie, ASCII, CRLF, bez BOM): linie 3–4 to `.SYNOPSIS` (jedyne miejsce „L0-L2” w repo poza `_bmad-output/`); lista kroków 1–10 w `.DESCRIPTION` linie 11–30; `$stepTable` 157–167; komentarze L3: 177–178 (`npm-test-edge`), 920–922 (`Invoke-EdgeStep`) — poprawne, bez zmian.
- Testy, które czytają skrypt (tylko czytane, bez zmian): `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs`, `RunGatesSelfTestTests.cs`, `CheckInventoryTests.cs`, `CoverageMapTestScriptTests.cs`, `CiWorkflowTests.cs`, `ReleaseWorkflowTests.cs`, `DesktopTraitGuardTests.cs`. Żaden nie czyta `.SYNOPSIS` ani tekstu o poziomach (grep `L[0-9]`, „levels”, `SYNOPSIS`: zero trafień), więc żaden nie pilnuje „L0-L2” i żaden nie pada po zmianie.
- Źródło prawdy: `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`, AD-18 tabela warstw (linie 1023–1033), AD-20 „Jeden skrypt bramki” (1111–1119: „Dziś bramka biegnie więc L0 (strażnicy w kroku `dotnet-test`), L1, L2 i L4”). Tylko czytany.

## Tasks & Acceptance

**Execution:**
- [x] `tools/run-gates.ps1` -- zastąpić zdanie `.SYNOPSIS` (linie 3–4) tekstem z Design Notes (albo równoważnym w granicach Boundaries) -- verify (1).
- [x] Ten plan -- zapis poleceń, liczby testów i wynik bramki w `## Verification` -- verify (2), (3). Wynik bramki: nie dotyczy tego etapu (brief), zostaje Epic Leadowi.

**Acceptance Criteria:**
- Given gałąź z tą zmianą, when biegną `git grep -n -e "L0-L2" -- tools/run-gates.ps1` i `pwsh -NoProfile -Command "(Get-Help ./tools/run-gates.ps1).Synopsis"`, then grep nie ma trafień, a wynik `Get-Help` nazywa L0, L1, L2 i L4 z ich krokami, test mapy i L3 po epic-kontrakt-strony-headless.
- Given ta sama gałąź, when biegnie `dotnet test --project tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&(FullyQualifiedName~RunGatesScriptTests|FullyQualifiedName~RunGatesSelfTestTests|FullyQualifiedName~CheckInventoryTests|FullyQualifiedName~CoverageMapTestScriptTests)"`, then exit 0 i 0 czerwonych testów (plan zapisuje liczbę testów).
- Given ta sama gałąź na ostatnim commicie, when bramka biegnie raz ze świeżym `-Ref`, then `GATE PASS` i `DOTNET ... failed=0 skipped=0 desktopExcluded=110`.
- Given ta sama gałąź, when sprawdzić bajty i diff, then `tools/run-gates.ps1` tylko ASCII, bez BOM, CRLF, parser bez błędów; `git diff dd9134d54af1a95f7faf57d4971d016ff8c15c14 --stat` pokazuje tylko `tools/run-gates.ps1` i ten plan, a diff skryptu leży w liniach bloku pomocy.

## Implementation Notes

Dev 3.27, 2026-12-05, maszyna ALDER (B760 Pro RS/D4, Windows 11 Home), commit kodu `120ec1aa1b26cf18edc3d5ee53086ac05749f589`.

- `tools/run-gates.ps1`: zastąpiono linie 3–4 (`.SYNOPSIS`) pięcioma liniami wg Design Notes. Zmiana tylko w bloku pomocy; edycja bajtowa, CRLF zachowane.
- Odstępstwo od wzoru (auto): usunięto z nowego tekstu dopisek „(ticket 3.27)” po `epic-kontrakt-strony-headless`. 3.27 to ten ticket (nagłówek), nie ticket z krokiem L3; dopisek wprowadzałby w błąd. Reszta tekstu bez zmian.
- Decyzja (auto): pełna bramka (`tools/run-gates.ps1 -Ref ...`) nie biegła w tym etapie. Brief etapu dev zabrania pełnej bramki („the Epic Lead runs it”), a plan ją wymienia w `## Verification` i w AC 3. Wygrał brief. Bieg bramki rozpoczęty omyłkowo zatrzymano w pierwszych sekundach (`TaskStop`, brak procesów potomnych, brak wyniku); jego log `3.27-dev-gate-1.log` jest niepełny i nie jest dowodem. AC 3 zostaje dla Epic Leada.
- Poprawka z przeglądu (patch, commit `db1e32283c42a4114ca9ec36a8c122ee37671c0f`): `.SYNOPSIS` przepisany na krótkie zdania ASD-STE100 (jedno przypisanie poziomu do kroku na zdanie), z nazwami kroków (`dotnet-test`, `npm-test`, `selftests`, `coverage-map`) obok numerów i z „epic-kontrakt-strony-headless adds it” zamiast „has no step until”. Treść i zakres bez zmian: nadal tylko linie bloku pomocy (3–10).
- Brak nowych wpisów DW.

## Plan Change Log

## Review Triage Log

### 2026-12-05 — Review pass
- verdicts: 14 findings — high 0, medium 0, low 8, false 6, maybe-false 0 (patch 3, reject 11)
- findings:
  - `[low]` `[patch]` Blind: nowe `.SYNOPSIS` łamie ASD-STE100 (zdanie ok. 60 słów, cztery przypisania poziom–krok w jednym) — poprawione: osobne krótkie zdania na poziom (`db1e322`).
  - `[low]` `[patch]` Blind: numery kroków (1, 7, 8 i 9, 10) mogą się zestarzeć; krok 9 bez nazwy — poprawione razem z poprzednim: nazwy kroków obok numerów.
  - `[low]` `[patch]` Blind: „no step until epic-kontrakt-strony-headless” niejasne, kiedy L3 dochodzi — poprawione: „has no step yet. epic-kontrakt-strony-headless adds it.”.
  - `[low]` `[reject]` Blind: Auto Run Result nieaktualny, pola wyboru `[ ]` — fix to edycja planu; Finalize zapisuje wynik, pola zaznaczono.
  - `[low]` `[reject]` Blind: brak zapisu wyników w `## Verification` — fix to edycja planu; zapis dodano w Finalize (`## Verification`, „Zapis biegów”).
  - `[low]` `[reject]` Blind: Design Notes („ticket 3.27”, „linie 3–6”) i numery linii Code Map różnią się od kodu — fix to edycja planu; odstępstwo opisano w Implementation Notes, numery Code Map dotyczą bazy `dd9134d`.
  - `[false]` `[reject]` Blind: przerwany bieg bramki mógł zostawić mutex lub artefakty — sprawdzono po `TaskStop`: brak procesów `run-gates`/`dotnet`/`node`/`pwsh` z tego worktree; `Local\MediaStation.Gate` to nazwany mutex procesu, znika z jego końcem; log leży w `%TEMP%`, poza repo; Epic Lead i tak używa nowego `-Ref` (DW-421).
  - `[false]` `[reject]` Blind: `desktopExcluded=110` w AC 3 jest kruche — to wartość z ticketu i AC dla Epic Leada, nie część tej zmiany; fix to edycja planu.
  - `[false]` `[reject]` Blind: `ticket: 27` vs „3.27”, `lenses_ran` bez wyników, CRLF w `.md` — `ticket: 27` to wymóg szablonu (id, nie ref); wyniki lensów są w tym logu; ostrzeżenie CRLF dotyczy tylko planu i nie obejmuje `.ps1` (sprawdzono bajty: 0 LF bez CR).
  - `[false]` `[reject]` Edge: kroki 2–6 bez poziomu w nagłówku — to kroki budowania i przygotowania, nie poziomy testów; zdanie „runs the build and test steps” je obejmuje, a `.DESCRIPTION` je wylicza.
  - `[low]` `[reject]` Edge: L4 bez części Edge headless (`-NoDesktop`, DW-409) — nagłówek wylicza dokładnie to, co biegnie (self-testy, `node --test`, czyste checki); opis części Edge to dodatkowe zdanie o stanie DW, więcej niż prosta korekta.
  - `[low]` `[reject]` Edge: wzór z Design Notes różni się od kodu o „(ticket 3.27)” — to samo co trzeci wiersz Blind (edycja planu, odstępstwo opisane).
  - `[false]` `[reject]` Intent: „komentarze o poziomach” poza nagłówkiem nie edytowane — `Grep` `\bL[0-4]\b|levels?` w skrypcie: poza nagłówkiem tylko linie 181 i 924 (L3, poprawne wg AD-20), więc nie ma innego komentarza do poprawy.
  - `[false]` `[reject]` Intent: testy tekstu bramki nie biegły dla zmiany — biegły: 42 testy 4 klas (`3.27-dev-test-1.log`) i `dotnet test --filter "Category!=Desktop"` w całości, 6276 zielonych po poprawce (`3.27-dev-test-3.log`); verification-gap: 0 znalezisk.

## Design Notes

- **Wzór nowego tekstu** (linie 3–6, wcięcie 4 spacje jak dziś; długość linii dowolna, jak w reszcie bloku):

  ```text
      Tickets 2.4, 2.5 and 2.6 (AD-20): the one entry to the gate. It runs the levels L0, L1, L2 and L4 of AD-18: L0 (the source guards) and L1 (the xUnit
      tests without the trait Desktop) in step 1, L2 (the Vitest tests of web/) in step 7, L4 (the self-tests of the checks, node --test and the pure checks)
      in steps 8 and 9, then the coverage map test (AD-22) in step 10. L3 (the page contract in Edge with --headless=new) has no step until
      epic-kontrakt-strony-headless (ticket 3.27). Runs the build and test steps, prints one report and exits 0 only when every step passes and no test
      was skipped. ci.yml and release.yml call it (tickets 8 and 9).
  ```

- **Decyzja (2026-12-05 (auto), Plan 3.27): bez nowego testu tekstu nagłówka.** Ticket jest tylko tekstowy, a brief zabrania zmiany kodu. Żaden test dziś nie czyta `.SYNOPSIS`, więc żaden nie pilnuje starego zdania (verify 2 spełnione bez zmiany testów). Strażnik nagłówka pilnowałby prozy, nie zachowania, i zmieniałby się z każdym nowym poziomem.

## Verification

**Commands:**
- `git grep -n -e "L0-L2" -- tools/run-gates.ps1` -- expected: brak trafień (exit 1).
- `pwsh -NoProfile -Command "(Get-Help ./tools/run-gates.ps1).Synopsis"` -- expected: tekst z L0, L1, L2, L4, L3 i `epic-kontrakt-strony-headless`.
- `pwsh -NoProfile -Command '$e=$null; [void][System.Management.Automation.Language.Parser]::ParseFile((Resolve-Path tools/run-gates.ps1), [ref]$null, [ref]$e); $e.Count'` -- expected: `0`.
- `dotnet test --project tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&(FullyQualifiedName~RunGatesScriptTests|FullyQualifiedName~RunGatesSelfTestTests|FullyQualifiedName~CheckInventoryTests|FullyQualifiedName~CoverageMapTestScriptTests)"` (całe wyjście do `%TEMP%\mediastation-briefs\3.27-dev-test-<k>.log`) -- expected: exit 0, 0 czerwonych; plan zapisuje liczbę testów i nazwy czerwonych, gdy są.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.27-dev-<k>` raz, na ostatnim commicie (całe wyjście do `%TEMP%\mediastation-briefs\3.27-dev-gate-<k>.log`; świeży `-Ref` przy każdym biegu, DW-421; `FAIL gate-mutex` = could-not-run, nowy `-Ref`) -- expected: `GATE PASS`, `DOTNET passed=<n> failed=0 skipped=0 desktopExcluded=110`. Krok `dotnet-test` bramki to `dotnet test --filter "Category!=Desktop"` z verify (3); osobnego pełnego biegu `dotnet test` nie ma. `-SelfTest` bramki biegnie w tym kroku przez `RunGatesSelfTestTests` (L1).
- Bajty: `tools/run-gates.ps1` bez bajtu > 0x7F, bez BOM, każde `\n` po `\r`; `git diff dd9134d54af1a95f7faf57d4971d016ff8c15c14 --stat` -- expected: tylko `tools/run-gates.ps1` i ten plan.

**Zapis biegów** (maszyna ALDER, 2026-12-05; kod na `db1e32283c42a4114ca9ec36a8c122ee37671c0f`, o ile nie podano inaczej):
- `git grep -n -e "L0-L2" -- tools/run-gates.ps1` -- exit 1, brak trafień.
- `(Get-Help ./tools/run-gates.ps1).Synopsis` -- 8 linii: L0, L1, L2, L4 z krokami 1, 7, 8, 9, test mapy (AD-22) w kroku 10, L3 „has no step yet. epic-kontrakt-strony-headless adds it.”; bez `L0-L2`.
- Parser `ParseFile` -- 0 błędów.
- Bajty -- 0 bajtów > 0x7F, bez BOM, 0 `\n` bez `\r`.
- `git diff dd9134d54af1a95f7faf57d4971d016ff8c15c14 --stat` -- tylko `tools/run-gates.ps1` (+8 −2, linie bloku pomocy) i ten plan.
- `dotnet test --project tests/MediaStation.Core.Tests/... --filter "Category!=Desktop&(RunGatesScriptTests|RunGatesSelfTestTests|CheckInventoryTests|CoverageMapTestScriptTests)"` -- exit 0, 42 testy, 0 czerwonych, na `120ec1aa1b26cf18edc3d5ee53086ac05749f589` (pierwsza wersja nagłówka); log `%TEMP%\mediastation-briefs\3.27-dev-test-1.log`.
- `dotnet test --filter "Category!=Desktop"` (cała solucja, raz) -- exit 0, 6276 zielonych, 0 czerwonych, 0 pominiętych, na `120ec1a`; log `3.27-dev-test-2.log`. Po poprawce z przeglądu (`db1e322`) ten sam bieg jeszcze raz: exit 0, 6276 zielonych, 0 czerwonych; log `3.27-dev-test-3.log`. Czerwonych testów: brak.
- Bramka `tools/run-gates.ps1 -Ref ...` -- nie biegła (brief etapu: „no full gate, the Epic Lead runs it”); AC 3 zostaje Epic Leadowi. `-SelfTest` bramki wchodzi w krok `dotnet-test` przez `RunGatesSelfTestTests`.

**Live (not-applicable: live checks off):**
- Brak pozycji: ticket nie ma kryterium, które wymaga aplikacji, okna, zrzutu ekranu, logu działającej aplikacji ani żywego checku `tools/check-*.ps1`.

## Auto Run Result

**Dev 3.27 (2026-12-05, ALDER), status `built`.**

- Zmiana: `.SYNOPSIS` w `tools/run-gates.ps1` (linie 3–10) nazywa poziomy L0, L1, L2 i L4 AD-18 z ich krokami (1, 7, 8 i 9), test mapy (AD-22) w kroku 10 i L3 bez kroku do epic-kontrakt-strony-headless. Tylko tekst bloku pomocy; kod, tabele i testy bez zmian.
- Pliki: `tools/run-gates.ps1` (commity `120ec1a`, `db1e322`); ten plan.
- Przegląd (thorough, 4 lensy): 14 znalezisk; patch 3 (wszystkie low, jedno źródło: długie zdanie nagłówka), defer 0, reject 11 z powodami w `## Review Triage Log`.
- Weryfikacja: grep bez trafień, `Get-Help` poprawny, parser 0 błędów, bajty ASCII/CRLF bez BOM, 42 testy 4 klas zielone, `dotnet test --filter "Category!=Desktop"` 6276 zielonych (przed i po poprawce). Pełna bramka nie biegła (brief): AC 3 dla Epic Leada. Pozycje live: `not-applicable`, powód `live checks off`.
- `followup_review_recommended: false` (patchowane: 0 high, 0 medium, 3 low).
- Ryzyko resztkowe: AC 3 (`GATE PASS`, `desktopExcluded=110`) bez dowodu do czasu biegu Epic Leada.

Wynik etapu planu (do wglądu): Plan 3.27, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), 2026-12-05, baza `dd9134d54af1a95f7faf57d4971d016ff8c15c14` (sprawdzona: `git merge-base --is-ancestor` exit 0). Status: `ready-for-dev` (zatrzymanie po planie, zgodnie z poleceniem). Etap planu nie uruchamiał testów ani bramki; uruchomił tylko odczyty: `Get-Help` (dzisiejszy `.Synopsis` ze starym zdaniem), parser (0 błędów) i `git grep "L0-L2"` (1 trafienie: `tools/run-gates.ps1:3`). Decyzje `(auto)` (2026-12-05, Plan 3.27): zmiana tylko `.SYNOPSIS`, bo komentarze L3 w liniach 178 i 921 są poprawne; bez nowego testu tekstu nagłówka (Design Notes); żaden test tekstu bramki nie pilnuje „L0-L2”, więc testy zostają bez zmian. Brak nowych wpisów DW.
