---
title: 'Krok `selftests` bramki mieści się w limicie także na obciążonej maszynie'
type: bugfix
ticket: '61'
created: '2026-12-24'
status: ready-for-dev
baseline_revision: ''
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

**Traces:** BUG-01, BUG-02, BUG-03, BUG-04, BUG-05, BUG-06

**Problem:** Krok `selftests` w `tools/run-gates.ps1` ma limit 25 min. Na obciążonej ALDER zielony krok przekracza ten limit i bramka daje `GATE FAIL` bez regresji (DW-535). To blokuje każde scalenie.

**Approach:** Limit kroku `selftests` rośnie do 30 min, a pomoc, komentarz reguły i testy podają nową liczbę. Plik `tools/drift-probe-assess.test.mjs` trwa krócej, bo przypadek zmienionego selektora używa selektora, którego brak daje czerwień na asercji, a nie na terminie 15 s.

## Boundaries & Constraints

**Always:**
- Limit kroku `selftests` to 30 min (BUG-01, decyzja ticketu).
- Każda gałąź wyniku (`pass`, `drift`, `error`, każdy `reason` i `kind`), którą plik testów sprawdza dzisiaj, dalej ma test.
- Integracja (d) dalej biegnie na prawdziwym Edge bez okna i pokazuje: zmieniony selektor, utraconą wartość `KEPT_UIA`, brak pliku i limit L3.
- Numery DW-535 i DW-526 zostają bez zmiany.

**Never:**
- Zmiana `tools/drift-probe-assess.mjs`, limitów innych kroków, `-StepTimeoutMinutes` (zostaje 30) albo `timeout-minutes` w workflowach.
- Podział kroku `selftests`, budżet czasu bramki (DW-410), wybór kroków po ścieżkach, zmiana AD.
- Zmiana `drift-probe-capture*` i `drift-probe-summary*` (backlog-58) ani plików innych budów w toku (backlog-49, 51, 52, 53, 55, 56, 60).
- Pełna bramka (`tools/run-gates.ps1 -Ref ...`) w tej budowie. Uruchamia ją Backlog Lead.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| BUG-01 | Limit kroku | wiersz `selftests` w `$stepTable` | `LimitMinutes = 30`; limit użyty to min(30, `-StepTimeoutMinutes` 30) = 30 min | Krok ponad 30 min dalej daje `FAIL selftests` z `timed out after 30 min` |
| BUG-01 | Jeden zawieszony krok na runnerze | czasy biegu 48989339342, zawieszony `selftests` | 3368 s (ok. 56 min), poniżej 5400 s joba | Bez zmiany: `FAIL <krok>` i raport |
| BUG-01 | Dwa zawieszone kroki na runnerze | zawieszone `selftests` i `dotnet-test` | 4025 s (ok. 67 min), poniżej 5400 s joba | Bez zmiany |
| BUG-04 | Zmieniony selektor | zrzut 5 plików, w `title.html` `play-button` na `play-button-renamed` | kod 1, `drift`, `l3-red` dla `title.html` i `kept-uia-missing` z `play-button` | Selektor, który nie występuje dokładnie raz, daje czerwoną asercję testu |

</intent-contract>

## Code Map

- `tools/run-gates.ps1` -- `:14` pomoc („5 to 25 min”); `:188-190` komentarz reguły („about 51 min”, „about 62 min”); `:200` wiersz `selftests`, `LimitMinutes = 25`. Nie zmieniaj `:125-127`, `:163`, `:868-871`.
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` -- `:478` test limitów wszystkich wierszy (0 < limit <= 30); `:517-526` test dwóch zawieszonych kroków: komentarz `:519` i `Assert.Equal(3725, ...)` `:524`. `WorstGateSecondsOnTheRunner` (`:539`) czyta limity ze skryptu, więc zostaje. `StepLines()` daje wiersze `$stepTable`: użyj go.
- `RunGatesSelfTestTests.cs` i self-test bramki -- nie czytają limitu 25 min. Bez zmiany.
- `tools/drift-probe-assess.test.mjs` -- `:28-31` stałe `UNREAD_UIA`, `SELECTOR`, `MUTATED`; `:643-659` przypadek `renamed`. `SELECTOR` i `MUTATED` używa tylko ten przypadek. Reszta pliku zostaje.
- `web/page/drivers/netflix/driver.ts` -- tylko do czytania: `:68` `MEMBER_PAGE` (`nav-home`) wybiera ekran; `:39` `ACTIONS` zawiera `play-button`.
- `web/page/edge/netflix-detail.edge.test.ts` -- tylko do czytania: `:347-416` 4 przypadki `title.html`; 3 z nich żądają ringu na `play-button` zaraz po ekranie.
- `web/page/edge/harness.ts` -- tylko do czytania: `:154` `loadTimeoutMs: 15_000` to termin `waitMessage`.
- `tools/l3-mutation.test.mjs` -- tylko do czytania: `:98` dalej pokazuje na Edge zmianę `nav-home` w `browse.html` (ekran nierozpoznany).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- wpisy DW-526 i DW-535 (szukaj po nagłówku; numery linii się zmieniają).
- Końce linii: `run-gates.ps1`, plik testów Node i pliki C# mają w worktree CRLF, a `deferred-work.md` LF. Po każdej edycji sprawdź `git diff --stat`.

## Tasks & Acceptance

**Execution:**
- [ ] Ten plan -- przed zmianą plików zmierz `tools/drift-probe-assess.test.mjs` bez innego biegu testów (`## Verification`, „Pomiar BUG-03”) i zapisz czas ściany oraz liczbę testów w `## Implementation Notes` -- BUG-03.
- [ ] `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` -- dodaj `[Fact]`, który z wiersza `selftests` ze `StepLines()` czyta `LimitMinutes` i żąda 30. Uruchom go na skrypcie sprzed zmiany i zapisz czerwoną asercję w planie. Potem popraw komentarz `:519` (1800 s, wynik 4024.8 s, ok. 67.1 min) i `Assert.Equal(4025, ...)` -- BUG-02, BUG-01.
- [ ] `tools/run-gates.ps1` -- `LimitMinutes = 30` w wierszu `selftests`; pomoc `:14` „5 to 30 min”; komentarz `:188-190`: `selftests` ma górną granicę 30 min (backlog-61, DW-535), jeden zawieszony krok ok. 56 min, dwa ok. 67 min -- BUG-01.
- [ ] `tools/drift-probe-assess.test.mjs` -- `SELECTOR` to `data-uia="play-button"`, `MUTATED` to `data-uia="play-button-renamed"`; przypadek `renamed` zmienia `title.html` (nazwa kończy się „for title.html”) i żąda: kod 1, `drift`, `l3-red` dla `title.html` ze `screen` `title` i niepustą listą nazw, `kept-uia-missing` dla `title.html` z `play-button`. Komentarz przy stałych podaje powód wyboru (czerwień na asercji ringu; zmiana `nav-home` czeka 15 s w każdym przypadku i ma test w `l3-mutation.test.mjs`) -- BUG-03, BUG-04.
- [ ] Ten plan -- zapisz w `## Implementation Notes` czas ściany i liczbę testów po zmianie oraz tabelę nazw przypadków przed i po (`## Design Notes`) -- BUG-03, BUG-04.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-535: `status: done <data>` i linia `Update` z dowodem (limit, czas pliku przed i po) i odnośnikiem do backlog-61. DW-526: `status: open` zostaje, nowa linia `Update` z limitem 30 min. Nowy wpis `### DW-NEW-backlog-61-1: ...` (`severity: low`, `owner: backlog`): stare liczby poza listą plików ticketu, zob. `## Design Notes` -- BUG-06.

**Acceptance Criteria:**
- BUG-01: WHEN builder czyta `tools/run-gates.ps1`, the system shall podawać 30 min w wierszu `selftests`, a pomoc, komentarz reguły i testy `RunGates*` shall podawać liczby zgodne z tym limitem.
- BUG-02: WHEN nowy test limitu biegnie na skrypcie sprzed zmiany, the system shall dać czerwień jako asercję (30 wobec 25); WHEN biegnie po zmianie, the system shall dać zieleń.
- BUG-03: WHEN `node --test tools/drift-probe-assess.test.mjs` biegnie na ALDER bez innego biegu testów, the system shall skończyć w najwyżej 180 s czasu ściany.
- BUG-04: WHEN plan porównuje nazwy i asercje testów przed i po, the system shall mieć tę samą liczbę testów i test dla każdego `result`, `reason` i `kind` sprzed zmiany.
- BUG-05: IF pomiar po zmianie daje ponad 180 s na maszynie bez innego biegu testów, THEN plan i linia `Update` w DW-535 shall podać powód z czasami, a sam limit 30 min jest wynikiem ticketu.
- BUG-06: WHEN ticket się kończy, the system shall mieć DW-535 jako `done` z datą i dowodem, a DW-526 jako `open` z nowym limitem.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

**Przyczyna (potwierdzona, ALDER).** Zmiana `nav-home` w `browse.html` odbiera sterownikowi rozpoznanie ekranu. Każdy przypadek `browse.html` czeka wtedy 15 s na wiadomość `screen` (`harness.ts:154`). Zmiana `play-button` w `title.html` zostawia ekran `title`, a ring trafia na inny przycisk. 3 przypadki padają wtedy od razu na asercji `the ring is not on a play` (0,9-1,8 s każdy).

| Pomiar (ALDER, `605dc75c` albo wskazana bramka) | Czas |
|---|---|
| Bramka `backlog-run2-base3` (`GATE PASS`, 2026-12-24): plik `drift-probe-assess.test.mjs`, suma 48 przypadków | 228,4 s |
| W niej: `renamed` / `control` / `lost` / `partial` / limit L3 | 112,3 / 31,0 / 31,4 / 26,7 / 3,6 s |
| Ocena ze zmianą `play-button` w `title.html`, bez innego biegu testów (log `%TEMP%\mediastation-briefs\backlog-61-plan-probe-title.log`) | 35,9 s |
| Cały plik przed zmianą, 48 testów zielonych, 0 czerwonych (log `%TEMP%\mediastation-briefs\backlog-61-plan-test-1.log`) | 308,6 s |
| Szacunek po zmianie: 228,4 - 112,3 + 35,9 | ok. 152 s |

Bieg 308,6 s nie jest pomiarem dla BUG-03. O 03:52:29, w środku biegu, ruszyła inna bramka (log `%TEMP%\mediastation-briefs\epic-ustawienia-baseline-gate.log`). Pomiar przed zmianą bez innego biegu testów robi sesja dev (`## Verification`).

**Decyzje (auto), 2026-12-24:**
- Inny selektor zamiast równoległych przypadków (d). Przypadki (d) dzielą `web/page/dist/runtime.js` i cache Vitest, a równoległość podnosi obciążenie maszyny. Zmiana selektora to najmniejsza zmiana.
- Zmienia się jedna nazwa testu: `... for browse.html` na `... for title.html`. Pozostałe 47 nazw i ich asercje zostają. Zmiana `nav-home` w `browse.html` dalej ma test na prawdziwym Edge w `tools/l3-mutation.test.mjs:98`.
- Stare liczby (5-25 min, ok. 51 i 62 min) stoją też w plikach spoza listy ticketu: `.github/workflows/ci.yml:18`, `.github/workflows/release.yml:18`, `docs/release.md:211`, `tools/live-run.ps1:128` i `:4302`. To same komentarze i dokumentacja. Ticket ich nie zmienia; zapisuje je wpis `DW-NEW-backlog-61-1`. Ten wpis ma `severity: low`, więc nie idzie do `deferred` w nagłówku planu.

**Liczby dla limitu 30 min** (reguła z `WorstGateSecondsOnTheRunner`): 54 + 2206 + (1800 - 706,9 + 15) = 3368,1 s; z `dotnet-test` jeszcze + (1200 - 558,3 + 15) = 4024,8 s. Oba wyniki są poniżej 5400 s.

## Verification

Maszyna: ALDER (`B760 Pro RS/D4`), potwierdzona w sesji planu 2026-12-24. Przed każdym biegiem testów sprawdź mutex `Local\MediaStation.Gate`; gdy jest zajęty, poczekaj na jego zwolnienie. Pełne wyjście biegów zapisz do `%TEMP%\mediastation-briefs\backlog-61-dev-test-<k>.log`.

**Przygotowanie:** `npm run contracts` w `web/` (zrobione w sesji planu; powtórz, gdy brak `web/contracts/host/host-literals.json`) i `dotnet build MediaStation.slnx`.

**Pomiar BUG-03 (przed i po):** najpierw zmierz plik bez zmiany, potem po zmianie. Bieg jest ważny, gdy przed nim i po nim mutex bramki jest wolny i lista procesów nie ma innego `dotnet test`, `vitest`, `node --test` ani self-testów. Gdy bramka ruszy w trakcie, powtórz pomiar raz po jej końcu. Wynik do 180 s pod obciążeniem też spełnia BUG-03. Zapisz czas ściany, liczbę testów i stan mutexu.

**Commands:**
- `node --test tools/drift-probe-assess.test.mjs` -- expected: exit 0, 48 testów, 0 czerwonych, 0 pominiętych; po zmianie najwyżej 180 s czasu ściany
- `dotnet test --project tests/MediaStation.Core.Tests --filter "Category!=Desktop&FullyQualifiedName~RunGatesScriptTests"` -- expected: przed zmianą skryptu nowy test czerwony na asercji (30 wobec 25); po zmianie exit 0
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` -- expected: `SELFTEST PASS`, exit 0 (Windows PowerShell 5.1)
- `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` -- expected: `SELFTEST PASS`, exit 0 (pwsh 7)
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- expected: exit 0, 0 czerwonych; jeden bieg na końcu
- `git diff --stat 605dc75c39c4636c56147f3d5cea9f9cec93208d` -- expected: tylko pliki z `## Tasks & Acceptance`, bez zmiany końców linii

Pełna bramka: `gate not run: lead queues it`.

**Live (not-applicable: live checks off):**
- Brak żywych punktów w tickecie. Każdy żywy punkt, który ktoś dopisze, to `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: ready-for-dev

Sesja planu 2026-12-24, ran on ALDER (`B760 Pro RS/D4`), baza `605dc75c39c4636c56147f3d5cea9f9cec93208d`. Halt po planowaniu, bez zmian w kodzie.
