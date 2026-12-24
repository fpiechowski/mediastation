---
title: 'Krok `selftests` bramki mieści się w limicie także na obciążonej maszynie'
type: bugfix
ticket: '61'
created: '2026-12-24'
status: built
baseline_revision: '2eb82e6c469f0672bcbc74e7ab339032c818d44a'
route: full
route_source: pinned
risk: low
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred:
  - summary: >-
      DW-NEW-backlog-61-1: komentarze i dokumentacja poza `tools/run-gates.ps1` podają stare limity kroków bramki (25 min, ok. 51 i 62 min).
    evidence: |-
      Wpis `DW-NEW-backlog-61-1` w `deferred-work.md`: po backlog-61 limit kroku `selftests` to 30 min, a wymienione pliki podają dalej 25 min.
    location: >-
      .github/workflows/ci.yml:18, .github/workflows/release.yml:18, docs/release.md:211, tools/live-run.ps1:128 i :4302
    severity: low
  - summary: >-
      DW-NEW-backlog-61-2: dolny limit 45 min dla biegu bramki w tle jest za mały dla zielonej bramki na obciążonej maszynie z limitem `selftests` 30 min.
    evidence: |-
      Bramka `backlog-run2-base2`: kroki poza `selftests` 1202,7 s; z `selftests` 1800 s to ok. 3003 s (ok. 50 min), ponad 45 min z `AGENTS.md` i `_bmad/custom/bmad-build-auto.toml`.
    location: >-
      AGENTS.md („Acceptance and verification”), _bmad/custom/bmad-build-auto.toml
    severity: medium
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
- [x] Ten plan -- przed zmianą plików zmierz `tools/drift-probe-assess.test.mjs` bez innego biegu testów (`## Verification`, „Pomiar BUG-03”) i zapisz czas ściany oraz liczbę testów w `## Implementation Notes` -- BUG-03. (Zrobione z odstępstwem: czas „przed” zmierzony po zmianie, na kopii pliku z `605dc75c`; para bez innego biegu testów jest z 08:00-08:06; zob. `## Implementation Notes`.)
- [x] `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` -- dodaj `[Fact]`, który z wiersza `selftests` ze `StepLines()` czyta `LimitMinutes` i żąda 30. Uruchom go na skrypcie sprzed zmiany i zapisz czerwoną asercję w planie. Potem popraw komentarz `:519` (1800 s, wynik 4024.8 s, ok. 67.1 min) i `Assert.Equal(4025, ...)` -- BUG-02, BUG-01.
- [x] `tools/run-gates.ps1` -- `LimitMinutes = 30` w wierszu `selftests`; pomoc `:14` „5 to 30 min”; komentarz `:188-190`: `selftests` ma górną granicę 30 min (backlog-61, DW-535), jeden zawieszony krok ok. 56 min, dwa ok. 67 min -- BUG-01.
- [x] `tools/drift-probe-assess.test.mjs` -- `SELECTOR` to `data-uia="play-button"`, `MUTATED` to `data-uia="play-button-renamed"`; przypadek `renamed` zmienia `title.html` (nazwa kończy się „for title.html”) i żąda: kod 1, `drift`, `l3-red` dla `title.html` ze `screen` `title` i niepustą listą nazw, `kept-uia-missing` dla `title.html` z `play-button`. Komentarz przy stałych podaje powód wyboru (czerwień na asercji ringu; zmiana `nav-home` czeka 15 s w każdym przypadku i ma test w `l3-mutation.test.mjs`) -- BUG-03, BUG-04.
- [x] Ten plan -- zapisz w `## Implementation Notes` czas ściany i liczbę testów po zmianie oraz tabelę nazw przypadków przed i po (`## Design Notes`) -- BUG-03, BUG-04.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-535: `status: done <data>` i linia `Update` z dowodem (limit, czas pliku przed i po) i odnośnikiem do backlog-61. DW-526: `status: open` zostaje, nowa linia `Update` z limitem 30 min. Nowy wpis `### DW-NEW-backlog-61-1: ...` (`severity: low`, `owner: backlog`): stare liczby poza listą plików ticketu, zob. `## Design Notes` -- BUG-06.

**Acceptance Criteria:**
- BUG-01: WHEN builder czyta `tools/run-gates.ps1`, the system shall podawać 30 min w wierszu `selftests`, a pomoc, komentarz reguły i testy `RunGates*` shall podawać liczby zgodne z tym limitem.
- BUG-02: WHEN nowy test limitu biegnie na skrypcie sprzed zmiany, the system shall dać czerwień jako asercję (30 wobec 25); WHEN biegnie po zmianie, the system shall dać zieleń.
- BUG-03: WHEN `node --test tools/drift-probe-assess.test.mjs` biegnie na ALDER bez innego biegu testów, the system shall skończyć w najwyżej 180 s czasu ściany.
- BUG-04: WHEN plan porównuje nazwy i asercje testów przed i po, the system shall mieć tę samą liczbę testów i test dla każdego `result`, `reason` i `kind` sprzed zmiany.
- BUG-05: IF pomiar po zmianie daje ponad 180 s na maszynie bez innego biegu testów, THEN plan i linia `Update` w DW-535 shall podać powód z czasami, a sam limit 30 min jest wynikiem ticketu.
- BUG-06: WHEN ticket się kończy, the system shall mieć DW-535 jako `done` z datą i dowodem, a DW-526 jako `open` z nowym limitem.

## Implementation Notes

Sesja dev 2026-12-24, ran on ALDER (`B760 Pro RS/D4`, potwierdzone). Commit z kodem: `fecb0458`.

- `tools/run-gates.ps1`: `LimitMinutes = 30` w wierszu `selftests`; pomoc „5 to 30 min”; komentarz reguły z ok. 56 i 67 min.
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs`: nowy `[Fact]` `The_step_selftests_has_a_time_limit_of_30_min`; komentarz i `Assert.Equal(4025, ...)` w teście dwóch zawieszonych kroków.
- `tools/drift-probe-assess.test.mjs`: `SELECTOR` i `MUTATED` to `play-button`; przypadek `renamed` zmienia `title.html`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: nowy wpis `DW-NEW-backlog-61-1`; linie o DW-535 i DW-526 po pomiarach.

**BUG-02, czerwień przed zmianą:** na skrypcie z `2eb82e6c` nowy test dał asercję `Assert.Equal() Failure: Strings differ; Expected: "30"; Actual: "25"` (log `%TEMP%\mediastation-briefs\backlog-61-dev-test-2.log`, 1 czerwony z 37).

**Niespodzianka:** ALDER prawie nie był cichy. Inne sesje trzymały mutex bramki kolejnymi biegami (`-Ref epic-ustawienia-baseline`, `1.2`, `1.1`) i uruchamiały testy bez mutexu. Pierwszy pomiar „przed” (338,3 s, `backlog-61-dev-test-1.log`, 48 zielonych, mutex wolny przed i po) miał obok obce `dotnet test`, więc nie spełnia warunku „bez innego biegu testów”. Dlatego skrypt `%TEMP%\mediastation-briefs\backlog-61-dev-held.ps1` stanął w kolejce do mutexu bramki i trzyma go przez pozostałe biegi (2026-12-24 (auto), dev): żadna bramka nie rusza obok, a czekająca bramka ma limit czekania 120 min.

**Blokada (2026-12-24 05:47).** Czekanie na mutex od 04:46 doszło do limitu 60 min z briefu. Bramka `1.1` skończyła (`GATE FAIL`) w chwili upływu limitu, a bramka scalania `1.2` stała w kolejce przed tą sesją. Skrypt nie dostał mutexu i nie uruchomił żadnego biegu.

**Próba 2 (wznowienie, 2026-12-24, ran on ALDER, `B760 Pro RS/D4`).** Kod bez zmiany (`fecb0458`). Skrypt `%TEMP%\mediastation-briefs\backlog-61-dev-held.ps1 -Deadline 2026-12-24T09:59:26` stanął w kolejce 05:59:26, dostał mutex bramki 06:25:50 i zwolnił go 06:39:49. Skrypt biegł jako osobny proces, bo termin 4 h jest dłuższy niż limit 2 h biegu w tle w narzędziu (2026-12-24 (auto), dev). Log: `%TEMP%\mediastation-briefs\backlog-61-dev-2-held.log`.

**BUG-03, czas pliku `tools/drift-probe-assess.test.mjs`:**

| Pomiar | Czas ściany | Testy | Inne biegi testów | Log |
|---|---|---|---|---|
| Przed zmianą (kopia pliku z `605dc75c`, 08:00:22-08:04:05) | 222,8 s | 48, 48 zielonych, 0 pominiętych | brak | `backlog-61-dev-test-9-1.log` |
| Po zmianie (08:04:05-08:06:32) | 146,7 s | 48, 48 zielonych, 0 pominiętych | brak | `backlog-61-dev-test-10-1.log` |
| Przed zmianą (06:33:16-06:37:09) | 233,3 s | 48, 48 zielonych | pod obciążeniem | `backlog-61-dev-test-5.log` |
| Po zmianie (06:30:52-06:33:16) | 143,2 s | 48, 48 zielonych | pod obciążeniem | `backlog-61-dev-test-4.log` |

BUG-03 jest spełnione: 146,7 s na maszynie bez innego biegu testów, cel 180 s. BUG-05 nie ma zastosowania.

**Para pod obciążeniem.** Od 06:25:50 do 06:36:20 obok biegów `dev-test-4` i `dev-test-5` działały `run-gates.ps1 -SelfTest` Backlog Leada (5.1, potem 7; worktree `integration-49-53`). Nie biorą mutexu `Local\MediaStation.Gate` (fakt i decyzja Backlog Leada, 2026-12-24 06:37 (auto)). Te dwa czasy nie spełniają warunku „bez innego biegu testów”. Ich wynik (zielony) jest ważny.

**Para czysta.** `verify` żąda czasu bez innego biegu testów, więc parę powtórzono raz (2026-12-24 (auto), dev). Skrypt `%TEMP%\mediastation-briefs\backlog-61-dev-2-clean-pair.ps1` trzymał mutex bramki i co 3 s szukał procesów testów spoza swojego drzewa, także `-SelfTest`. Nie zobaczył żadnego. Dwie wcześniejsze próby nie dały czasu: o 07:26:23 skrypt przerwał bieg, bo inna sesja uruchomiła `dotnet test`, a o 07:53 proces skryptu zniknął w czasie czekania, bez błędu (przyczyna nieznana). Log: `backlog-61-dev-2-clean-pair-2.log`.
**BUG-04, nazwy przypadków przed i po.** Porównanie obu logów: po 56 wierszy wyników (48 testów i 8 grup). Różni się jeden. Przypadki bloku (d) na Edge:

| Przypadek przed | Przypadek po | Czas przed / po |
|---|---|---|
| `copies of the 5 probe fixtures: pass, code 0, cases on every file, no finding` | ta sama nazwa | 30,5 / 31,4 s |
| `a renamed selector that the driver reads gives drift: a red case and the lost value, for browse.html` | `a renamed selector that the driver reads gives drift: a red case and the lost value, for title.html` | 111,9 / 30,3 s |
| `a lost KEPT_UIA value that the driver does not read gives drift with the value and no red case on that file` | ta sama nazwa | 31,3 / 29,7 s |
| `a dump with part of the files: drift with the missing files when /browse was captured, error when not; the present files still ran` | ta sama nazwa | 32,9 / 25,2 s |
| `the time limit of L3 is an error with code 2, never pass` | ta sama nazwa | 4,0 / 3,8 s |

W zmienionym przypadku asercje sprawdzają te same gałęzie: kod 1, `drift`, `l3-red` z niepustą listą nazw i `kept-uia-missing`. Zmienia się plik (`title.html`), ekran (`title`) i wartość (`play-button`).

**Audyt macierzy (step-03).** BUG-01 „limit kroku”: `The_step_selftests_has_a_time_limit_of_30_min` i asercja wzoru `Math.Min` w `RunGatesScriptTests`; komunikat `timed out after N min` pokazuje przypadek `step-timeout` self-testu bramki (wspólny dla wszystkich kroków). „Jeden zawieszony krok” i „dwa zawieszone kroki”: testy `A_gate_with_one_hung_step_...` i `A_gate_with_two_hung_steps_...`. BUG-04 „zmieniony selektor”: przypadek `renamed`. Po review: test jednego zawieszonego kroku żąda 3368 s, a nowy test limitu żąda też domyślnego `-StepTimeoutMinutes` 30. Wszystkie te testy biegły i są zielone.

**BUG-06.** DW-535 ma `status: done 2026-12-24` i linię `Update` z dowodem. DW-526 ma `status: open` i linię `Update` z limitem 30 min.

## Plan Change Log

## Review Triage Log

### 2026-12-24 — Review pass
- verdicts: 25 findings — high 0, medium 2, low 17, false 6, maybe-false 0
- findings:
  - `[low]` `[patch]` Blind 1: przypadek `renamed` nie sprawdza już przez narzędzie oceny utraty ekranu, a komentarz mówi, że robi to `l3-mutation.test.mjs` -- prawda: ten plik biegnie bez `drift-probe-assess.mjs`; poprawiony komentarz (wskazuje też `live-run.ps1 -ProbeAssessCases`). Nowej asercji w `l3-mutation.test.mjs` nie ma: plik poza listą ticketu, klasyfikacja dziś jest poprawna.
  - `[low]` `[reject]` Blind 2: nic nie pilnuje, że czerwone przypadki padają od razu -- prawda, ale asercja czasu albo komunikatu to nowa osłona; wolniejszy plik złapie limit kroku.
  - `[low]` `[patch]` Blind 3: komentarz na końcu przypadku `renamed` opisuje starą zmianę `browse.html` -- usunięty.
  - `[low]` `[patch]` Blind 4: nowy komentarz o `UNREAD_UIA` pomija test w (b) -- poprawiony.
  - `[low]` `[patch]` Blind 5: nic nie sprawdza domyślnego `-StepTimeoutMinutes`; obniżony zostawiłby wiersz 30 bez efektu -- dodana asercja 30 w nowym teście.
  - `[low]` `[patch]` Blind 6: liczba „ok. 56 min” nie jest przypięta -- dodane `Assert.Equal(3368, ...)` (wiersz macierzy).
  - `[false]` `[reject]` Blind 7: komentarz limitu trudny do czytania -- oba zdania o górnej granicy są prawdziwe (granica reguły i parametr); nie ma złej liczby ani nazwanej szkody.
  - `[false]` `[reject]` Blind 8: liczby z biegu 48989339342, choć jest nowszy -- komentarz i testy nazywają swój bieg; z danymi 49750872416 jeden zawieszony krok dalej kończy bramkę przed 5400 s.
  - `[low]` `[patch]` Blind 9: komentarz testu mówi „zielony krok dłuższy niż 25 min”, a krok przerwano -- poprawiony: bramka przerwała krok na 25 min bez czerwonego checku.
  - `[false]` `[reject]` Blind 10: DW-535 zamknięty bez pomiaru kroku -- BUG-06 każe zamknąć wpis w tickecie; pełną bramkę uruchamia Backlog Lead przed scaleniem, więc zmiana nie trafia na `master` przy czerwonym kroku.
  - `[low]` `[patch]` Blind 11: linia DW-535 nie mówi jasno, że warunek pomiaru nie był spełniony -- przepisane zdanie.
  - `[false]` `[reject]` Blind 12: niepełny `Update` w DW-526 -- BUG-06 żąda linii z nowym limitem; linia powyżej mówi, na co wpis czeka; wpisy zmieniają się przez linie `Update`.
  - `[false]` `[reject]` Blind 13: poprawka AD-20 bez drogi do właściciela -- idzie pod `Open` w handoffie (brief), Winston.
  - `[medium]` `[defer]` Blind 14: dolny limit 45 min dla bramki w tle za mały -- potwierdzone na logu `backlog-run2-base2` (ok. 50 min); pliki warstwy agentów, więc `DW-NEW-backlog-61-2`.
  - `[medium]` `[defer]` Edge 1: to samo, limit 45 min wywołującego -- `DW-NEW-backlog-61-2`.
  - `[low]` `[patch]` Edge 2: osierocony komentarz w przypadku `renamed` -- usunięty.
  - `[low]` `[patch]` Verification gap 1: brak asercji, że raport utraty ekranu jest klasyfikowany jako `drift` -- jak Blind 1: poprawiony komentarz; luka zostaje jako ryzyko szczątkowe (przypadek `-ProbeAssessCases` ją pokrywa poza bramką).
  - `[low]` `[patch]` Verification gap 2: komentarz końcowy przypadku `renamed` nic nie opisuje -- usunięty.
  - `[false]` `[reject]` Intent 1: DW-535 `done` bez czasu całego kroku -- jak Blind 10.
  - `[low]` `[patch]` Intent 2: pomiary nie spełniły warunku „bez innego biegu testów” -- DW-535 mówi to wprost; wynik do 180 s pod obciążeniem spełnia BUG-03 (`## Verification`). Później para czysta z 08:00-08:06 spełniła ten warunek.
  - `[low]` `[reject]` Intent 3: zadanie 1 odhaczone mimo odstępstwa -- dotyczy tylko planu; odstępstwo zapisane przy zadaniu.
  - `[low]` `[patch]` Intent 4: utrata ekranu nie idzie już przez narzędzie oceny -- jak Blind 1.
  - `[low]` `[patch]` Intent 5: stary komentarz w przypadku `renamed` -- usunięty.
  - `[low]` `[reject]` Intent 6: brak asercji, że czerwień jest asercją, a nie terminem -- jak Blind 2.
  - `[low]` `[defer]` Intent 7: stare liczby poza listą plików ticketu -- już w `DW-NEW-backlog-61-1` (low, więc nie ma go na liście `deferred`).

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

**Zapis biegów (sesja dev 2026-12-24, ALDER).** Logi są w `%TEMP%\mediastation-briefs\`.

| Komenda | Exit | Commit | Wynik |
|---|---|---|---|
| `npm run contracts` (w `web/`) | 0 | `2eb82e6c` | log `backlog-61-dev-contracts.log` |
| `node --test tools/drift-probe-assess.test.mjs` (przed zmianą pliku) | 0 | `2eb82e6c` | 48 testów, 48 zielonych, 338,3 s; obok biegły obce testy, więc to nie jest pomiar BUG-03; `backlog-61-dev-test-1.log` |
| `dotnet build MediaStation.slnx` | 0 | `2eb82e6c` + nowy test | 0 błędów, 11 ostrzeżeń; `backlog-61-dev-build.log` |
| `dotnet test --project tests/MediaStation.Core.Tests --filter "Category!=Desktop&FullyQualifiedName~RunGatesScriptTests"` (skrypt przed zmianą) | 2 | `2eb82e6c` + nowy test | czerwień zamierzona: `The_step_selftests_has_a_time_limit_of_30_min` (30 wobec 25), 36 z 37 zielonych; `backlog-61-dev-test-2.log` |
| ta sama komenda | 0 | `fecb0458` | 37 z 37 zielonych; `backlog-61-dev-test-3.log` |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` | 0 | `fecb0458` | `SELFTEST PASS (55 cases)`, 314 s; `backlog-61-dev-selftest-ps51.log` |
| `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` | 0 | `fecb0458` | `SELFTEST PASS (55 cases)`, 402 s; `backlog-61-dev-selftest-pwsh7.log` |
| `git diff --stat 605dc75c39c4636c56147f3d5cea9f9cec93208d` | 0 | `fecb0458` + plan i `deferred-work.md` | tylko pliki z `## Tasks & Acceptance` i ten plan |

**Zapis biegów (próba 2, 2026-12-24, ALDER).** `2a0a8487` ma ten sam kod co `fecb0458` (różni je tylko plan).

| Komenda | Exit | Commit | Wynik |
|---|---|---|---|
| `node --test tools/drift-probe-assess.test.mjs` | 0 | `2a0a8487` | 48 z 48 zielonych, 143,2 s; `backlog-61-dev-test-4.log` |
| `node --test tools/backlog61-before.test.mjs` (tymczasowa kopia pliku z `605dc75c`, usunięta po biegu) | 0 | `2a0a8487` | 48 z 48 zielonych, 233,3 s; `backlog-61-dev-test-5.log` |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` | 0 | `2a0a8487` | 6442 testy, 0 czerwonych, 0 pominiętych; `backlog-61-dev-test-6.log` |
| `git diff --stat 605dc75c39c4636c56147f3d5cea9f9cec93208d` | 0 | `2a0a8487` + plan i `deferred-work.md` | tylko pliki z `## Tasks & Acceptance` i ten plan |

**Zapis biegów po poprawkach z review (2026-12-24, ALDER).** Skrypt `%TEMP%\mediastation-briefs\backlog-61-dev-2-rerun.ps1` trzymał mutex bramki (w kolejce od 06:45:00, mutex 07:14:47-07:19:41).

| Komenda | Exit | Commit | Wynik |
|---|---|---|---|
| `node --test tools/drift-probe-assess.test.mjs` | 0 | `f4e057bb` | 48 z 48 zielonych, 0 pominiętych, 143,2 s; `backlog-61-dev-test-7.log` |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` | 0 | `f4e057bb` | 6442 testy, 0 czerwonych, 0 pominiętych (w tym `RunGatesScriptTests`); `backlog-61-dev-test-8.log` |

Self-testów bramki w obu edycjach nie powtórzono: `tools/run-gates.ps1` nie zmienił się od `fecb0458` (2026-12-24 (auto), dev).

**Zapis biegów pary czystej (2026-12-24, ALDER), bez innego biegu testów, z mutexem bramki.** `adf8d17e` ma ten sam kod co `f4e057bb` (różni je tylko plan).

| Komenda | Exit | Commit | Wynik |
|---|---|---|---|
| `node --test tools/backlog61-before.test.mjs` (tymczasowa kopia pliku z `605dc75c`, usunięta po biegu) | 0 | `adf8d17e` | 48 z 48 zielonych, 222,8 s; `backlog-61-dev-test-9-1.log` |
| `node --test tools/drift-probe-assess.test.mjs` | 0 | `adf8d17e` | 48 z 48 zielonych, 146,7 s; `backlog-61-dev-test-10-1.log` |

Pełna bramka: `gate not run: lead queues it`.

**Live (not-applicable: live checks off):**
- Brak żywych punktów w tickecie. Każdy żywy punkt, który ktoś dopisze, to `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: built

Sesja dev, próba 2, 2026-12-24, ran on ALDER (`B760 Pro RS/D4`), baza `605dc75c39c4636c56147f3d5cea9f9cec93208d`. Commity: `fecb0458` (zmiana), `f4e057bb` (poprawki z review).

**Zmiana.** Krok `selftests` bramki ma limit 30 min (było 25). Plik `tools/drift-probe-assess.test.mjs` trwa 146,7 s (cel 180 s; przed zmianą 222,8 s; oba czasy bez innego biegu testów), bo przypadek zmienionego selektora zmienia `play-button` w `title.html`.

**Pliki.**
- `tools/run-gates.ps1` -- `LimitMinutes = 30`, pomoc i komentarz reguły.
- `tools/drift-probe-assess.test.mjs` -- nowy zmieniony selektor i komentarze.
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` -- test limitu 30 min i domyślnej wartości parametru; liczby 3368 i 4025 s.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-535 `done`, linia `Update` w DW-526, nowe `DW-NEW-backlog-61-1` (low) i `DW-NEW-backlog-61-2` (medium).

**Review** (4 soczewki, 25 uwag). Załatane (wszystkie `low`, 7 grup): komentarz o zmianie `nav-home`; stary komentarz w przypadku `renamed`; komentarz `UNREAD_UIA`; asercja domyślnego `-StepTimeoutMinutes`; asercja 3368 s; komentarz testu o „zielonym kroku”; zdanie o warunku pomiaru w DW-535. Odłożone: dolny limit 45 min dla bramki w tle (`medium`, `DW-NEW-backlog-61-2`); stare liczby poza listą plików (`low`, `DW-NEW-backlog-61-1`). Odrzucone: brak osłony, że czerwone przypadki padają od razu (`low`, 2 uwagi: nowa osłona; wolny plik złapie limit kroku); odhaczone zadanie 1 (`low`: tylko plan); komentarz limitu trudny do czytania (`false`: oba zdania prawdziwe); liczby ze starszego biegu CI (`false`: bieg jest nazwany, z nowymi danymi dalej poniżej 5400 s); DW-535 bez czasu całego kroku (`false`, 2 uwagi: BUG-06 każe zamknąć, bramkę uruchamia Backlog Lead przed scaleniem); niepełny `Update` w DW-526 (`false`: linia powyżej mówi, na co wpis czeka); AD-20 bez drogi do właściciela (`false`: idzie pod `Open` w handoffie).

**Niezależny review:** nie jest zalecany (`false`). Załatane: high 0, medium 0, low 7 grup.

**Weryfikacja.** `dotnet test` 6442/0 i plik testów Node 48/48 na `f4e057bb`; `run-gates.ps1 -SelfTest` PASS (55 przypadków) w 5.1 i pwsh 7 na `fecb0458`; nowy test limitu czerwony na skrypcie sprzed zmiany (30 wobec 25). Pełna bramka: `gate not run: lead queues it`. Punkty żywe: `not-applicable`, `live checks off`.

**Ryzyka szczątkowe.**
- Czas całego kroku `selftests` po zmianie nie jest zmierzony; zmierzy go bramka Backlog Leada.
- Para czasów z 06:30-06:37 była pod obciążeniem; wynikiem BUG-03 jest para czysta z 08:00-08:06 (`## Implementation Notes`).
- Utrata ekranu (`nav-home`) nie przechodzi już w bramce przez narzędzie oceny; pokrywa ją `l3-mutation.test.mjs` (bez oceny) i `tools/live-run.ps1 -ProbeAssessCases` (poza bramką).

`bmad-build-auto` jest przestarzały; zastępuje go `bmad-agent-dev` (Amelia) w trybie auto.
## Earlier dev attempt 1

Wynik próby 1: blocked.
Powód: implementation verification failed: gate mutex busy for 60 min (04:46-05:47); BUG-03 timing after the change and the full dotnet test not run

Sesja dev 2026-12-24, ran on ALDER (`B760 Pro RS/D4`), baza `605dc75c39c4636c56147f3d5cea9f9cec93208d`, commit z kodem `fecb0458`. Kod jest gotowy. `RunGatesScriptTests` i oba self-testy bramki są zielone. Żadna komenda nie pokazała wady; brakowało trzech biegów (zrobione w próbie 2). Review wtedy nie ruszyło, a DW-535 został `open`. Pełna bramka: `gate not run: lead queues it`.

