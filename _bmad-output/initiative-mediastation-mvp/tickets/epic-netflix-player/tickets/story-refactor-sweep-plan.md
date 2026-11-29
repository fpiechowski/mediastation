---
title: 'Refactor sweep'
type: refactor
ticket: '15'
created: '2026-11-29'
status: done
baseline_revision: '31d658ee0c945e7bd91d9253352d4918ba9f478e'
route: full
route_source: pinned
risk: low
review: thorough
review_source: pinned
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: [oversized]
deferred: []
---

Maszyna planu: UM760 (MEDIASTATION, F7BSI, EliteMini Series), ustalona poleceniem z AGENTS.md 2026-11-29. Każdy etap sprawdza maszynę sam.

<intent-contract>

## Intent

**Problem:** Epika zostawiła otwarte wpisy rejestru z `owner: epic-netflix-player` bez decyzji tego sweepu, dwa odłożone znaleziska planów bez wpisu w rejestrze (13.7, 13.13) i dwa znaleziska do kodu: DW-367 (fixture `watch-episodes.html` zdradza 11 sezonów i odcinek 8 z 12) i DW-373 (wykluczenie kroku po numerze ukryłoby problemy, które chronią konto).

**Approach:** Kod tylko dla DW-367 (reguła sanitizera i regeneracja fixture'a) i DW-373 (wykluczenie po prefiksie problemu, `watch-keys-r5:` i `watch-keys-next-late:` zawsze w werdykcie). Każdy inny otwarty wpis epiki dostaje `Update` z datą, powodem i nowym właścicielem; dwa nowe wpisy rejestru dla znalezisk 13.7 i 13.13.

## Boundaries & Constraints

**Always:**
- CRLF w każdym zmienianym pliku (wszystkie mają CRLF); `git diff --stat` pokazuje tylko zmienione linie. Commity po ścieżkach, po angielsku, bez push.
- `tools/check-netflix-dpad.ps1` najwyżej 600 linii (dziś 596), ASCII bez BOM. Przy przekroczeniu skróć komentarze zmienionych funkcji, nie dodawaj pliku.
- Pusta lista `$ExcludedSteps` zostaje pusta. Wpis bez pola `problem` działa jak dziś (cały krok).
- Fixture ma tylko `data-uia`, zamknięte atrybuty i liczby z sanitizera; przechodzi `findForbidden`.
- Live checks off by user decision 2026-11-29: bez `tools/check-*` na żywo, bez aplikacji, Edge i konta Netflix.

**Never:**
- Bez zmian w `src/`, kontraktach, `web/page/runtime/`, logice drivera i innych krokach kontroli D-pada.
- Bez kodu dla DW-372, DW-370, reszty DW-213 i DW-365: te dostają `Update` (powody niżej).
- Bez zmiany linii `owner:` i `status:` wpisów, które zostają `open` (zamknięcie epiki przez Sofię zmienia właściciela). Bez sekcji `## Verification checks` i linii `Verification verdict:`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Lista sezonów | 11 sezonów, wybrany 11. | 5 pozycji `season-pane-item-1..5`, wybrany (`aria-selected="true"`) na pozycji 3 | — |
| Lista odcinków | 12 odcinków, grający 8. | 5 pozycji, grający (z `now-playing` albo `preview-open`) na pozycji 3 | — |
| Krótka lista | 2 pozycje, bieżąca 2. | obie pozycje, bieżąca na pozycji min(3, liczba) | — |
| Lista bez bieżącej | brak `aria-selected="true"` / grającego | pierwsze 5 pozycji w kolejności DOM | — |
| Numery przycisków | pozycje usunięte z listy | `aria-label="Przycisk N"` bez luk, kolejno w dokumencie | — |
| Prefiks, problem pasuje | wpis `{ step='14'; problem='watch-keys-paused-left:' }`, problem `[14] watch-keys-paused-left: ...` | wykluczony, kod 0 przy braku innych | — |
| Prefiks, inny problem | ten sam wpis, problem `[14] watch-keys-held: ...` | liczony, kod 1 | — |
| Ochrona konta | wpis `{ step='14' }` bez prefiksu, problem `watch-keys-r5: ...` albo `watch-keys-next-late: ...` | zawsze liczony, kod 1 | — |
| Kształt listy | `problem` jest, ale nie pasuje do `^[a-z0-9-]+:$` | `FAIL script-list` w `check-dpad-verdict.ps1` | — |

</intent-contract>

## Code Map

- `web/scripts/sanitize-fixture.mjs` -- `listItem` (l. 178–185) i `MAX_PANEL_ITEMS` (l. 119) dla list sezonów i odcinków; `copyOf` numeruje `Przycisk N` licznikiem `counts.button`. Nowa reguła: stałe `PANEL_LIST_ITEMS = 5`, `PANEL_LIST_CURRENT = 3` (eksport); lista = bieżąca pozycja i pierwsze 4 pozostałe w kolejności DOM, bieżąca wstawiona na pozycję 3 (albo ostatnia przy krótszej liście), numery sezonów według pozycji w wyniku. Panel dźwięku i napisów (`panelItemUia`) bez zmian.
- `web/page/drivers/netflix/sanitize-fixture.test.ts` -- testy sanitizera; tu przypadki macierzy.
- `web/page/drivers/netflix/fixtures/watch-episodes.html` -- regeneracja. Sanitizer jest idempotentny na tym pliku: sprawdzone 2026-11-29 (wynik bajt w bajt równy po LF), więc wejście = obecny fixture, `--screen watch --date 2026-11-27`, potem CRLF.
- `web/page/drivers/netflix/watch-bar-fixtures.test.ts` (l. 43–64: 11, 12, 24, `season-pane-item-11`), `watch-panels.test.ts`, `check-watch-panel.test.ts`, `check-watch-prompt.test.ts` -- czytają fixture; zmienić tylko liczby i nazwy pozycji, nie sens testu.
- `tools/check-netflix-dpad.ps1` -- `$ExcludedSteps` (l. 232–240, komentarz kształtu wpisu), `Find-StepExclusion` (l. 303–308), `Get-DpadVerdict` (l. 329: dodać `-Message`), `Problem` (l. 399), `Get-PassClaims` bez zmian.
- `tools/check-dpad-verdict.ps1` -- kontrola kształtu listy (l. 185–193) i syntetyczne przypadki; opis w `.DESCRIPTION`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- rejestr, ostatni wpis DW-373; format `Update YYYY-MM-DD (auto), Dev 13.15 [ticket 13.15], ran on <maszyna>: ...`.

## Tasks & Acceptance

**Execution:**
- [ ] `web/` -- `npm ci` (świeży worktree nie ma `node_modules`).
- [ ] `web/scripts/sanitize-fixture.mjs` -- reguła list według macierzy; numery `Przycisk N` bez luk -- DW-367.
- [ ] `web/page/drivers/netflix/sanitize-fixture.test.ts` -- przypadki macierzy (sezony, odcinki, krótka lista, bez bieżącej, numery) -- dowód reguły.
- [ ] `web/page/drivers/netflix/fixtures/watch-episodes.html` -- regeneracja CLI z obecnego pliku, CRLF -- DW-367.
- [ ] `web/page/drivers/netflix/watch-bar-fixtures.test.ts`, `watch-panels.test.ts`, `check-watch-panel.test.ts`, `check-watch-prompt.test.ts` -- nowe liczby i pozycje (5 sezonów, 5 odcinków, wybrany `season-pane-item-3`, 10 `role="option"`) -- regeneracja.
- [ ] `tools/check-netflix-dpad.ps1` -- opcjonalne pole `problem` wpisu (prefiks wiadomości, porównanie `Ordinal`), `watch-keys-r5:` i `watch-keys-next-late:` nigdy nie wykluczone; komentarz kształtu -- DW-373.
- [ ] `tools/check-dpad-verdict.ps1` -- kształt `problem`; przypadki: prefiks pasuje, inny problem kroku liczony, r5 i next-late liczone przy wpisie bez prefiksu -- DW-373.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-367 i DW-373: `status: done 2026-11-29 (ticket 13.15)` i `resolution:` z commitem i testami. Nowe wpisy DW-374 (13.7: ukrycie listy przez `display: none` niezmierzone, `web/page/drivers/netflix/watch-panel-kinds.ts` `visibleEpisodeList`, medium unverified) i DW-375 (13.13: brak `focusin` po `onOskOpened` w oknie bez aktywacji, `web/page/runtime/runtime.ts`, `text-focus.ts`, medium unverified), oba `status: open`, `owner: zbiorczy odbiór na UM760`, `source_spec` = ich plany. `Update` z tego sweepu dla każdego innego otwartego wpisu epiki według tabeli w Design Notes.
- [ ] plan -- `## Verification`: każde polecenie z kodem wyjścia i commitem.

**Acceptance Criteria:**
- Given rejestr po sweepie, when skrypt z Design Notes czyta wpisy z `owner: epic-netflix-player` i `status: open`, then każdy ma linię `Update 2026-11-29 (auto), Dev 13.15` z powodem i nowym właścicielem, a DW-367 i DW-373 mają `status: done`.
- Given nowy `watch-episodes.html`, when `npm test` w `web/`, then wszystkie testy przechodzą, a fixture ma 5 sezonów i 5 odcinków z bieżącymi na pozycji 3.
- Given zmienione `tools/`, when bramki z `## Verification`, then każda kończy się kodem 0 w 5.1 i w pwsh 7.

## Implementation Notes

Dev 13.15, 2026-11-29, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Kod w `e035260`, rejestr i plan w następnym commicie.

- `web/scripts/sanitize-fixture.mjs`: `planLists()` biegnie raz przed `walk`. Grupuje pozycje sezonów (`season-pane-item-<id>`) i odcinków (`episode-pane-item`) po kontenerze (`season-pane` albo `episode-pane`, bez nich rodzic), wybiera bieżącą pozycję i `PANEL_LIST_ITEMS - 1` pierwszych pozostałych w kolejności DOM. Bieżąca wchodzi na pozycję `PANEL_LIST_CURRENT` (przy krótszej liście na ostatnią). Pozycje zajmują sloty DOM zachowanych pozycji przez znaczniki komentarza, więc działa też, gdy lista opakowuje każdą pozycję. `listItem` tylko czyta wynik (numer sezonu = pozycja w wyniku). `Przycisk N` jest numerowany przy kopiowaniu, więc nie ma luk.
- Bieżący sezon: `aria-selected="true"`. Bieżący odcinek: ten z `now-playing` albo `preview-open`, a bez niego ten z `aria-selected="true"`. Bez bieżącej pozycji: pierwsze 5 w kolejności DOM.
- Fixture `watch-episodes.html` zregenerowany CLI z obecnego pliku (`--screen watch --date 2026-11-27`), potem CRLF. Ma 5 sezonów (wybrany `season-pane-item-3`), 5 odcinków (grający 3.) i 11 pozycji `role="option"` (5 + 5 + `episode-pane-back`); plan mówił 10, to było przeoczenie (bez `episode-pane-back`).
- `watch-panels.test.ts`: lista odcinków ma teraz 6 pozycji (`episode-pane-back` i 5), więc grający odcinek to `rows()[3]`. `PANE_HEIGHT` spadło z 700 do 300 px (3 pozycje mieszczą się w panelu), żeby test przewijania dalej miał ring poniżej krawędzi. Sens testów bez zmian.
- `tools/check-netflix-dpad.ps1` (599 linii, ASCII): `Find-StepExclusion -Message` pokrywa wpis, gdy krok pasuje i wiadomość zaczyna się od `problem` (`StartsWith` z `Ordinal`; brak pola daje pusty prefiks, czyli cały krok). Wiadomość `^watch-keys-(r5|next-late):` nie ma wykluczenia nigdy. `Get-DpadVerdict` i `Problem` przekazują `-Message`. Jeden wpis na krok (klucz wyników to krok), więc to zostało w komentarzu kształtu.
- `tools/check-dpad-verdict.ps1`: kontrola kształtu listy to teraz funkcja `Get-ListShapeProblems`, z polem `problem` (`^[a-z0-9-]+:$`). Dziewięć przypadków werdyktu (prefiks pasuje, inny problem kroku, mieszany, wielkość liter, inny krok, wpis bez `problem`, r5 i next-late w trzech wariantach) i pięć przypadków kształtu. Dowód, że przypadek czerwienieje: `-BreakCase account-r5-counts-in-whole-step-entry` daje kod 1.
- Rejestr: `Update 2026-11-29 (auto), Dev 13.15` w każdym z 20 otwartych wpisów `owner: epic-netflix-player`; DW-367 i DW-373 `status: done 2026-11-29 (ticket 13.15)` z `resolution:`; nowe DW-374 (13.7) i DW-375 (13.13), `owner: zbiorczy odbiór na UM760`. Linie `owner:` pozostałych wpisów bez zmian. Pliki mają mieszane końce linii (CRLF i końcówka rejestru w LF), skrypt zachował końce każdej linii.
- Ryzyko live (z planu): zmieniona logika werdyktu nie biegła na żywo; kontrole po własnych testach padały w pierwszym żywym przebiegu co najmniej 6 razy w epikach 10–11. Zostaje na zbiorczy odbiór.

## Plan Change Log

## Review Triage Log

### 2026-11-29 — Review pass
- verdicts: 31 findings — high 0, medium 0, low 14, false 13, maybe-false 4
- findings:
  - Blind Hunter (14):
    - `[false]` `[reject]` Hash `e035260` w `resolution` wpisów DW-367 i DW-373 jest własnym commitem — to commit kodu, który istnieje przed commitem rejestru; dwie zmiany w jednym commicie to wybór tego commitu, nie błąd.
    - `[false]` `[reject]` `owner:` i Update się różnią — plan (Never) zabrania zmiany linii `owner:` wpisów, które zostają `open`; zmienia ją zamknięcie epiki przez Sofię.
    - `[false]` `[reject]` DW-213 bez osobnego wpisu na resztę — wpis sam opisuje resztę (jedno `Stop-CouldNotRun` itd.) i dostaje właściciela backlog; osobny numer niczego nie dodaje.
    - `[low]` `[patch]` DW-255: „kilka przebiegów … z jednym wynikiem” bez liczby — poprawione na „co najmniej 3 kolejne przebiegi … z tym samym wynikiem”.
    - `[false]` `[reject]` DW-370 i DW-372 odłożone mimo pracy offline — plan D3 i Never wyłączają je z kodu, a ticket mówi „tylko sprzątanie”; zmiana reguł żywej kontroli, której nie da się uruchomić, nie jest sprzątaniem.
    - `[low]` `[reject]` Powtórzony tekst w 20 Updates — tekst jest wynikiem sweepu (powód i właściciel każdego wpisu); wspólny wpis w Notes epiki zmieniłby cudzy plik.
    - `[low]` `[patch]` Ochrona konta to regex bez związku z komunikatami kroku 14 — dodane 2 przypadki `account-guard prefix …` w `tools/check-dpad-verdict.ps1`, które czytają pliki kroków i wymagają `Problem` z tym prefiksem.
    - `[false]` `[reject]` Jeden wpis na krok blokuje dwa prefiksy — to dokumentowane ograniczenie (komentarz i kontrola kształtu); DW-373 prosił o jeden prefiks.
    - `[maybe-false]` `[reject]` Brak przypadków prefiksu z `abort`, „did not run” i claimami — wpis z prefiksem ma te same ścieżki co wpis bez prefiksu, a `$ExcludedSteps` jest puste; niski koszt, brak zbadania na żywo i tak niemożliwy.
    - `[low]` `[patch]` Nazwa testu „stays in place” kłamie (bieżąca przesuwa się na pozycję 3) — przemianowany na „also ends at position 3”.
    - `[low]` `[patch]` Przesuwanie pozycji w opakowaniach bez testu — dodany test `wrapped season items: the current one moves to position 3`.
    - `[false]` `[reject]` Magiczne liczby w trzech plikach testów — testy fixture'a celowo przypinają konkretne liczby pliku; stałe dotyczą reguły, nie fixture'a.
    - `[false]` `[reject]` Mniejsze pokrycie długich list — to cel DW-367 (lista nie ma zdradzać długości serialu); przewijanie zostało przez `PANE_HEIGHT` 300; długie listy sprawdza `sanitize-fixture.test.ts` (11 i 12 pozycji).
    - `[low]` `[patch]` Zmiana słowa „otherwise” na „else” w komentarzu `check-netflix-dpad.ps1` bez potrzeby — przywrócone brzmienie bazowe.
  - Edge Case Hunter (10):
    - `[low]` `[patch]` `items.find(playing)` bierze pierwszą pozycję z `now-playing` albo `preview-open` — zmienione: najpierw `now-playing`, potem `preview-open`; test `the episode that plays now is the current one`.
    - `[maybe-false]` `[reject]` Kilka pozycji z `aria-selected="true"` — zostaje pierwsza; lista z jednym wybranym to jedyny zmierzony kształt, a harm to tylko inna pozycja w fixture'ze (low).
    - `[maybe-false]` `[reject]` Pozycje sezonów w opakowaniach bez `season-pane` — to samo zachowanie co przed zmianą (kontener = rodzic); zmierzony fixture ma `season-pane`.
    - `[false]` `[reject]` Pozycja trafia do cudzego opakowania — opakowania nie mają `data-uia`, więc nie trafiają do wyniku; pokrywa test z opakowaniami.
    - `[maybe-false]` `[reject]` `Get-PassClaims` zrzuca claimy całego kroku przy wpisie z prefiksem — to kierunek ostrożny (mniej claimów PASS), bez wpływu na kod wyjścia.
    - `[low]` `[reject]` Linia „the run stopped in this step” przy wpisie z prefiksem, gdy przerwanie nie pasuje do prefiksu — kod wyjścia i lista liczonych problemów są poprawne (abort liczy się), tylko linia raportu jest mylna; poprawka dodałaby gałąź w `Get-DpadVerdict` bez użycia (lista pusta).
    - `[low]` `[reject]` Kontrola kształtu bez przypadku dwóch wpisów z różnymi prefiksami — istniejąca kontrola „twice” je łapie.
    - `[false]` `[reject]` Plan mówi 10 `role="option"`, fixture ma 11 — pomyłka planu; Implementation Notes ją opisują, a poprawka planu jest poza zakresem przeglądu.
    - `[low]` `[patch]` Update DW-213 bez frazy „live checks off by user decision 2026-11-29” — dopisana.
    - `[low]` `[patch]` Update DW-370 powtarza „kroki o jeden element są poprawne” z DW-372 — usunięte, dopisane zdanie o braku żywej kontroli.
  - Verification Gap (1 + 2 inne):
    - `[low]` `[patch]` Zapasowa ścieżka „odcinek tylko `aria-selected`” bez testu — dodany test `an episode that is only aria-selected`.
    - `[low]` `[patch]` (inne 1) Pierwsza pozycja z jednym z dwóch znaczników — jak wyżej (preferencja `now-playing`).
    - `[low]` `[patch]` (inne 2) Test opakowanych sezonów bez bieżącej — dodany test z opakowaniami i bieżącą pozycją.
  - Intent Alignment (4 rozbieżności, opisowo):
    - `[false]` `[reject]` Pole `owner:` bez zmiany — zgodnie z planem (zob. wyżej).
    - `[false]` `[reject]` Testy drivera nie dotykają długich list — to wynik DW-367; driver bez zmian.
    - `[false]` `[reject]` DW-373 a „tylko sprzątanie” — wpis ma właściciela `epic-netflix-player` i plan go przypisuje.
    - `[false]` `[reject]` Punkty żywe `verify` nie biegły — `not-applicable`, live checks off by user decision 2026-11-29.

## Design Notes

D1 (2026-11-29 (auto)): DW-367 dostaje regułę, bo daje się sprawdzić offline i usuwa ślad serialu; 5 pozycji i pozycja 3 zostawiają ruch ↑/↓ z obu stron bieżącej pozycji (W3). D2 (auto): DW-373 dostaje prefiks i stałą ochronę r5/next-late, bo oba problemy chronią konto. D3 (auto): DW-372 i DW-370 bez kodu: zmieniają reguły żywej kontroli, której nie da się uruchomić (lekcja z epik 10–11), a kroki o jeden element są poprawne.

`Update` (powód; nowy właściciel). „Odbiór” = zbiorczy odbiór na UM760; powód zawsze zawiera „live checks off by user decision 2026-11-29”, gdy dotyczy żywego przebiegu:
- DW-86, DW-87, DW-88: żywy pomiar na koncie; odbiór (warunki z Update 2026-11-27 bez zmian).
- DW-126, DW-150, DW-151, DW-156, DW-369, DW-371: obserwacje `tools/check-netflix-dpad.ps1`; odbiór (co zamyka wpis: brak `saw keydown`; `pageRingRecovered` w logu; rekord `watch-keys-paused-left` z `outcome`; krok 16 bez `inputHookReregistered`; rekord `watch-keys-r5` z `checked: true`).
- DW-165, DW-230, DW-255: obserwacje `tools/check-netflix-pause.ps1` (rekordy z 13.11); odbiór.
- DW-186, DW-229, DW-364, DW-365: kod 13.12 offline, pierwszy żywy przebieg; odbiór.
- DW-213: część żywa w DW-186; reszta (jedno `Stop-CouldNotRun`, jeden powrót pozycji, selektory paneli, klient `osk-overlay-probe`) to kod poza tą epiką; backlog.
- DW-299: `tools/check-osk-netflix.ps1` kroki 1b i 5b; odbiór.
- DW-370, DW-372: D3; backlog (następna zmiana kroku 14, kroków 5–6).

Skrypt kontroli AC (Python, `-I`): podziel rejestr po `^### (DW-\d+): `; dla wpisów z `owner:` zawierającym `epic-netflix-player` i linią `status: open` wypisz te bez `Update 2026-11-29 (auto), Dev 13.15`; oczekiwane: pusta lista.

## Verification

**Commands:**
- `dotnet test` -- expected: kod 0 (DW-348 to znany flake; porównaj z `master`).
- `cd web; npm run contracts; npm run typecheck; npm test` -- expected: każde kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-dpad-verdict.ps1`, `tools/check-watch-keys-prompt.ps1`, `tools/check-dpad-title-steps.ps1`, `tools/check-dpad-login-step.ps1` -- expected: każde kod 0.
- `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1` w 5.1 (`powershell -NoProfile -ExecutionPolicy Bypass -File`) i w pwsh 7 (`pwsh -NoProfile -File`) -- expected: kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-all-check-selftests.ps1` i `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` -- expected: `SELFTESTS PASS`, kod 0.
- skrypt kontroli AC z Design Notes -- expected: pusta lista.

**Results (Dev 13.15, 2026-11-29, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), tree of commit `17892c3af279e3f5dc6f341728783d603d8830f3`, which holds the code of `e03526045e6c33c94ad27e7d6048ea2dd854609c` and the review fixes; the register and the plan were still uncommitted and no command reads them except the AC script):**
- `dotnet test --nologo` -- kod 0 (5470 testów: 5469 zielonych, 1 pominięty, 0 porażek; DW-348 nie wystąpił).
- `cd web; npm run contracts; npm run typecheck; npm test` -- kod 0, kod 0, kod 0 (59 plików, 2400 testów). Przed poprawkami z przeglądu na `e035260`: te same trzy polecenia, kod 0, 2397 testów.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-dpad-verdict.ps1`, `tools/check-watch-keys-prompt.ps1`, `tools/check-dpad-title-steps.ps1`, `tools/check-dpad-login-step.ps1` -- kod 0 każde.
- `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1` -- kod 0 w 5.1 (`powershell -NoProfile -ExecutionPolicy Bypass -File`) i kod 0 w pwsh 7 (`pwsh -NoProfile -File`).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-all-check-selftests.ps1` -- kod 0, `SELFTESTS PASS: 25 checks x 2 editions + node --test (2 files), 450.0 s (0 failed runs)`; `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` -- kod 0, `SELFTESTS PASS: ... 465.2 s (0 failed runs)`.
- `check-dpad-verdict.ps1 -BreakCase account-r5-counts-in-whole-step-entry` -- kod 1 (`FAIL case ...: code 1, expected 99`), więc przypadek potrafi zaczerwienić; uruchomione na `e035260` przed poprawkami z przeglądu.
- Skrypt kontroli AC z Design Notes (Python, `-I`) na rejestrze po sweepie -- pusta lista wpisów `owner: epic-netflix-player` ze `status: open` bez `Update 2026-11-29 (auto), Dev 13.15` (20 takich wpisów, każdy z Update); DW-367 i DW-373 `status: done 2026-11-29 (ticket 13.15)`.
- `wc -l tools/check-netflix-dpad.ps1` -- 599 linii (limit 600), ASCII, bez BOM (sprawdza `split-files` w `check-dpad-verdict.ps1`).

**Live (not-applicable: live checks off):**
- `tools/check-netflix-dpad.ps1` kod 0 -- not-applicable: live checks off by user decision 2026-11-29; w zbiorczym odbiorze. Ryzyko: zmieniona logika werdyktu nie biegła na żywo (kontrole po własnych testach padały w pierwszym żywym przebiegu co najmniej 6 razy w epikach 10–11).
- `tools/check-netflix-pause.ps1` kod 0 -- not-applicable: live checks off by user decision 2026-11-29.
- `--smoke netflix` -- not-applicable: live checks off by user decision 2026-11-29.

## Auto Run Result

Status: done (built by Dev 13.15 on 2026-11-29, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series); set done with the green tests, as the common brief says).

**Zmiana.** DW-367: sanitizer fixture'ów trzyma 5 pozycji list sezonów i odcinków, bieżącą na pozycji 3, a `watch-episodes.html` jest zregenerowany. DW-373: wpis `$ExcludedSteps` ma opcjonalny prefiks `problem`, a `watch-keys-r5:` i `watch-keys-next-late:` nigdy nie są wykluczone. Rejestr: `Update 2026-11-29 (auto), Dev 13.15` w 20 otwartych wpisach epiki, DW-367 i DW-373 `done`, nowe DW-374 i DW-375.

**Pliki.**
- `web/scripts/sanitize-fixture.mjs` -- reguła list (`planLists`, `PANEL_LIST_ITEMS`, `PANEL_LIST_CURRENT`).
- `web/page/drivers/netflix/sanitize-fixture.test.ts` -- przypadki macierzy list i numerów `Przycisk N`.
- `web/page/drivers/netflix/fixtures/watch-episodes.html` -- regeneracja.
- `web/page/drivers/netflix/watch-panels.test.ts`, `watch-bar-fixtures.test.ts` -- liczby i pozycje po regeneracji.
- `tools/check-netflix-dpad.ps1` -- `Find-StepExclusion -Message`, pole `problem`, ochrona r5 i next-late (599 linii).
- `tools/check-dpad-verdict.ps1` -- przypadki prefiksu, ochrony konta i kształtu listy.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- Updates, DW-367 i DW-373 `done`, DW-374 i DW-375.
- Ten plan.

**Przegląd (thorough, 4 soczewki, 31 uwag).** high 0, medium 0, low 14, false 13, maybe-false 4. Poprawki (patch, 11 wierszy, wszystkie low, commit `17892c3`): preferencja `now-playing` przed `preview-open`; testy zapasowej ścieżki `aria-selected`, opakowań i znacznika `now-playing`; przypadki `account-guard prefix …` w `check-dpad-verdict.ps1`; nazwa jednego testu; komentarz w `check-netflix-dpad.ps1`; trzy zdania w Updates rejestru (DW-255, DW-213, DW-370). Odroczone: brak. Odrzucone: 20 wierszy z powodem w `## Review Triage Log`.

**Zalecenie przeglądu następczego.** `followup_review_recommended: false` (żadnych poprawek high, 0 medium).

**Weryfikacja.** Zob. `## Verification`, `Results`. Punkty żywe: `not-applicable` (live checks off by user decision 2026-11-29).

**Ryzyka resztkowe.** Zmieniona logika werdyktu `tools/check-netflix-dpad.ps1` nie biegła na żywo; kontrole po własnych testach padały w pierwszym żywym przebiegu co najmniej 6 razy w epikach 10–11. Pierwszy żywy przebieg zostaje na zbiorczy odbiór na UM760. Lista `$ExcludedSteps` jest pusta, więc ścieżka prefiksu nie jest dziś użyta w przebiegu.
