---
title: 'Kontrole odbioru padają: check-osk-netflix.ps1 krok 4 (4 px) i check-netflix-dpad.ps1 krok 11 (klawisze w stronie)'
type: 'bugfix'
ticket: '19'
created: '2026-11-15'
status: 'built'
baseline_revision: '8bc2204cee0dd4ad2e24595866d5f55e73f29c58'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
context: []
warnings: [multiple-goals, oversized]
deferred: []
---

<intent-contract>

## Intent

**Problem:** Na odbiorze UM760 `tools/check-osk-netflix.ps1` krok 4 zgłosił „absolute move … landed 4 px away; the injected coordinates and GetCursorPos disagree”, a `tools/check-netflix-dpad.ps1` krok 11 „before-search: the page saw keydown x8 [other x8 …]”. Rozpoznanie planu (Design Notes) pokazało, że przy spoczynku żadna z porażek się nie powtarza, a obie powstają z wejścia z drugiego źródła: ruch kursora w 80 ms czekania kroku 4 daje ten sam komunikat co rozjazd przestrzeni współrzędnych, a klawisz pilota spoza mapy `input.json` (np. głośność) trafia do strony jako `other` bez czasu, kroku i właściciela foreground. Kontrole nie umieją odróżnić urządzenia w ręku użytkownika od błędu produktu.

**Approach:** Poprawka obu kontroli, bez zmiany produktu. Krok 4: każdy pomiar kursora (środek, cztery krawędzie) czyta pozycję dwa razy w odstępie 80 ms bez ruchu kontroli i powtarza się do 3 razy; czysta funkcja modułu rozstrzyga `ok`, `mismatch` (stały rozjazd w spoczynku: dawny problem) albo `moving` (ruch z innego źródła: osobny problem), a każde przesunięcie idzie do `measurements.jsonl`. Krok 11: rejestrator klawiszy strony zapisuje czas klawisza i nazwę klawisza nazwanego (bez tekstu), a problem nazywa krok, w którym klawisz doszedł, właściciela foreground i klasę (`product`, `device`, `text`). Rejestr: DW-267 `Update` i zamknięcie, DW-268 `Update` z warunkiem S1 i S2 dla następnego odbioru.

## Boundaries & Constraints

**Always:** Próg kroku 4 zostaje 3 px (krawędź 1 px); stały rozjazd w spoczynku dalej daje problem z dawnym brzmieniem „the injected coordinates and GetCursorPos disagree” (krawędź: „DPI spaces of the window and the clip differ?”), co dowodzi samotest na danych syntetycznych (rozjazd 4 px i pół ekranu). Wejście z innego źródła nie przechodzi po cichu: `moving` i klawisz `device` są problemem z własnym komunikatem. Z rejestratora nie wychodzi tekst: klawisz o `key` długości 1 (litera, cyfra, polski znak) zostaje `other` bez `keyCode`. Asercje kroków 1–3 i 5–17 obu kontroli bez zmian. Nowe komentarze, nazwy przypadków i komunikaty po angielsku. Commity po ścieżkach, nigdy `git add -A`; bez push i tagu. Nowe wpisy rejestru od DW-270.

**Never:** Zmiana kodu produktu (`src/`), `web/page` i reguł AD-8 (połykanie strzałek dla `web` w każdym trybie); gdyby poprawka ich wymagała, budowa kończy się `blocked` (kontrola pauzy nie biegnie, DW-166, DW-230). Podniesienie progu 3 px. Naprawa kroku 13 `check-netflix-dpad.ps1` (DW-262 zostaje obserwacją). Operacje zasilania i ekranu, wpisywanie w okna użytkownika, kopiowanie logów i dowodów z `%LOCALAPPDATA%` do repo. Zmiana `.agents/skills/`, `AGENTS.md`, `_bmad/custom/fp-orchestrator.toml`.

## I/O & Edge-Case Matrix

| Scenariusz | Stan / wejście | Oczekiwane | Błąd |
|---|---|---|---|
| Spoczynek | środek: off 0, drift 0 | `ok` po pierwszej próbie, bez problemu | — |
| Zaokrąglenie | off 1, drift 0 | `ok` | — |
| Rozjazd przestrzeni | off 4 (albo 1920) i drift 0 w każdej z 3 prób | `mismatch`, dawny komunikat z liczbą px | — |
| Chwilowy ruch | próba 1: off 4, drift 3; próba 2: off 0, drift 0 | `ok` (2 próby) | — |
| Ciągły ruch | drift > 0 w każdej próbie | `moving`, problem „another input source moved the cursor … remote and mouse at rest” | — |
| Jedna próba w spoczynku, za daleko | 1× still off 5, 2× moving | `moving` (za mało prób w spoczynku) | — |
| Klawisz urządzenia | `AudioVolumeUp`, `a` w kroku 9, foreground `app` | klasa `device`, problem nazywa „step 9”, `app netflix-dpad-check` | — |
| Klawisz produktu | `ArrowRight` albo `keyCode` z mapy `input.json` | klasa `product` | — |
| Klawisz tekstowy | `key` długości 1 | `other`, klasa `text`, bez `keyCode` | — |
| Klawisz bez czasu | wpis bez `a` (stary kształt) | krok `unknown`, właściciel `unknown` | — |
| Brak wpisów foreground przed klawiszem | timeline pusty albo późniejszy | właściciel `unknown` | — |

</intent-contract>

## Code Map

Wiersze na `8bc2204`.

- `tools/MediaStation.Checks.psm1` -- nowa czysta funkcja `Resolve-CursorLanding -Attempts <obj[]> -ThresholdPx <int>`; próba to `@{ off = <int>; drift = <int> }` (max po osiach: od celu albo od krawędzi; między dwoma odczytami 80 ms bez ruchu kontroli). Wynik `[pscustomobject]@{ verdict; off; still; maxDrift }`: `ok`, gdy któraś próba z `drift -eq 0` ma `off -le ThresholdPx`; `mismatch`, gdy prób w spoczynku jest ≥ 2 i żadna nie jest `ok` (`off` = najmniejszy z nich); inaczej `moving`. Dopisać do `Export-ModuleMember` (l. 533).
- `tools/check-checks-module.ps1:66` -- `Resolve-CursorLanding` na liście `$moved` (test `import` porównuje eksporty).
- `tools/check-osk-netflix.ps1` -- krok 4: `Move-CursorTo` (l. 532-543), `Get-CursorPhysical` (l. 530), środek (l. 682-686), krawędzie (l. 687-702). Środek: do 3 prób (ruch absolutny, 80 ms, odczyt 1, 80 ms, odczyt 2; `off` z odczytu 1, `drift` = różnica odczytów), koniec po pierwszej `ok`; `Resolve-CursorLanding -ThresholdPx 3`; rekord `cursor-center` (`attempts: [{offX, offY, off, drift}]`, `verdict`); `Note` z przesunięciem i liczbą prób; problem `mismatch` z dawnym komunikatem, `moving` z nowym. Krawędź: do 3 prób (3 pchnięcia, 120 ms, odczyt 1, 80 ms, odczyt 2), `inside` z odczytu 2 bez zmian (dryf nie wyprowadza kursora poza clip), `off` = `gap`, `-ThresholdPx 1`, rekord `cursor-edge-<name>` dostaje `attempts` i `verdict`. Kroki 4.3, 4.4 i dalsze bez zmian. Nagłówek skryptu (opis kroku 4) dopisuje próby i `moving`.
- `tools/check-netflix-dpad/helpers.ps1` -- `Install-Recorder` (l. 258-260, JS w jednym napisie): wpis `msKeys` dostaje `a: Date.now()`; `k` = nazwa z listy `nav` jak dziś, inaczej `e.key`, gdy `e.key.length > 1 && /^[A-Za-z][A-Za-z0-9]*$/.test(e.key)`, inaczej `'other'`; `c: e.keyCode` tylko, gdy `k` nie jest `'other'`. Komentarz nad funkcją (l. 251-257) opisuje nowe pola i regułę prywatności. Nowe funkcje: `Get-PageKeyOrigins -Keys -Steps -Foreground -MappedCodes` (czysta; per klawisz `step` = `id` ostatniego `Steps` z `at -le a`, `unknown` bez `a`; `owner` = `"<owner> <appId>"` ostatniego wpisu `Foreground` z `at -le a`, inaczej `unknown`; `class` = `product` dla nazwy z listy `nav` albo `c` z `MappedCodes`, `text` dla `other`, inaczej `device`), `Get-ForegroundTimeline` (`Get-RunEntries -ProcessId $app.Id -Msg 'foregroundChanged'` → `{at (ms UTC), owner, appId}`; `ts` w pwsh 7 przychodzi jako `DateTime`, w 5.1 jako napis — obie formy), `Get-MappedKeyCodes` (klucze `devices[].keys` z `$inputPath` jako liczby, pusto bez pliku). `Assert-PageSilent` (l. 315-327): przy `keydown -ne 0` problem `"${Step}: the page saw keydown x<n> <breakdown> <origins>"`, gdzie origins to grupy w kolejności pierwszego klawisza, np. `in step 9 x2 [foreground app netflix-dpad-check; device x2]`, a przy klasie `device` dopisek `; keys outside the product's key map come from a device, not the product`; rekord `page-keys` dostaje `origins`. `Get-KeysBreakdown` bez zmian.
- `tools/check-netflix-dpad.ps1` -- `Enter-Step` (l. 374-384) dopisuje `[pscustomobject]@{ id = $Id; at = <UtcNow ms> }` do nowej listy `$stepStarts` (obok `$enteredSteps`); opis kroku 11 w nagłówku (l. 48) i w `tools/check-netflix-dpad/steps-11-search.ps1` (l. 1-30) mówi, co problem nazywa. Wywołania `Assert-PageSilent` (`steps-11-search.ps1:135, 394`, `steps-03-07-browse.ps1:97`) bez zmian.
- `tools/check-osk-netflix.ps1` -- pożycza `helpers.ps1` (l. 209-213) i `Install-Recorder` (l. 823); krok słowa czyta `keys[-1].k -cne 'Backspace'` (l. 817-820): nazwy z listy `nav` zostają, więc bez zmian (potwierdzić).
- `tools/check-dpad-title-steps.ps1` -- samotest `Assert-PageSilent` i `Get-KeysBreakdown` z AST `helpers.ps1` (l. 1-60, przypadki l. 139-165): wyciągnąć też `Get-PageKeyOrigins`, stubować `Get-ForegroundTimeline`, `Get-MappedKeyCodes` i `$stepStarts`; poprawić oczekiwane napisy `keys-breakdown`, `keys-mixed`, `keys-modifiers-repeat` o część origins; nowe przypadki wierszy klawiszy z macierzy (`keys-origin-device`, `-product`, `-text`, `-no-time`, `-no-foreground`); `.DESCRIPTION` je wymienia. Nie definiuje nazw z `$moved`, więc `tools/check-self-test-stubs.psd1` bez zmian.
- `tools/check-run-entries.ps1` -- przypadki `Resolve-CursorLanding` (wzór przypadków `Get-OskReplayText`) dla wierszy kursora z macierzy, w tym `mismatch` przy 4 px i 1920 px w spoczynku; `.DESCRIPTION` dopisuje je.
- `tools/inject-foreign-input.ps1` (nowy) -- narzędzie diagnostyczne E2E, wzorzec: `%TEMP%\ms-8.19\inject-during-step.ps1` z rozpoznania (czeka na rekord `-Stage` w `measurements.jsonl` najnowszego katalogu `-EvidencePrefix` utworzonego po starcie, potem `-Mode cursor-drift` = `mouse_event` +2 px co 10 ms przez 1 s albo `volume-keys` = `VK_VOLUME_UP`, `VK_VOLUME_DOWN`, każdy down/up, poziom wraca; zapisuje `-Out` z czasami UTC). Nagłówek `.SYNOPSIS` mówi, że to wejście „urządzenia w ręku”, uruchamiane obok kontroli; skrypt nie definiuje funkcji z `$moved` i przechodzi reguły `check-checks-module.ps1`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-267 (l. 2698-2705): `Update (2026-11-15 (auto), [ticket 8.19])` z przebiegami i przyczyną z Design Notes, `status: closed`; DW-268 (l. 2707-2714): `Update` z warunkiem dla następnego planu odbioru: S1 i S2 z odłożonym pilotem i myszą w spoczynku, a problem `moving` albo klawisz `device` w S1/S2 to warunek odbioru, nie porażka produktu.

## Tasks & Acceptance

Kolejność 1 → 7. Wykonane zadanie oznaczyć `[x]`.

**Execution:**
- [x] `tools/MediaStation.Checks.psm1`, `tools/check-checks-module.ps1` -- `Resolve-CursorLanding`, eksport, `$moved` -- AC1
- [x] `tools/check-run-entries.ps1` -- przypadki kursora z macierzy -- AC1
- [x] `tools/check-osk-netflix.ps1` -- próby środka i krawędzi, rekordy, komunikaty, nagłówek -- AC1, AC3
- [x] `tools/check-netflix-dpad/helpers.ps1`, `tools/check-netflix-dpad.ps1`, `tools/check-netflix-dpad/steps-11-search.ps1` -- rejestrator (`a`, nazwy, `c`), `$stepStarts`, `Get-PageKeyOrigins`, `Get-ForegroundTimeline`, `Get-MappedKeyCodes`, `Assert-PageSilent`, opisy -- AC2, AC3
- [x] `tools/check-dpad-title-steps.ps1` -- poprawione i nowe przypadki klawiszy -- AC2
- [x] `tools/inject-foreign-input.ps1` -- narzędzie diagnostyczne -- AC3
- [x] `deferred-work.md` -- DW-267 `Update` i `closed`, DW-268 `Update` -- AC4

**Acceptance Criteria:**
- AC1: Given `tools/check-run-entries.ps1` w Windows PowerShell 5.1 i pwsh 7, when biegną przypadki `Resolve-CursorLanding`, then spoczynek i chwilowy ruch dają `ok`, stały rozjazd 4 px i 1920 px w spoczynku `mismatch`, ciągły ruch `moving`, kod 0; `tools/check-checks-module.ps1` w obu powłokach kod 0.
- AC2: Given `tools/check-dpad-title-steps.ps1` w obu powłokach, when biegną przypadki klawiszy, then problem `before-search` z dwoma klawiszami głośności w kroku 9 nazywa `in step 9`, właściciela foreground i `device x2`, klawisz z mapy jest `product`, klawisz tekstowy `other`/`text` bez kodu, a wpis bez czasu `unknown`; kod 0.
- AC3: Given opublikowana gałąź na bieżącej maszynie, when E2E uruchamia kontrole z `tools/inject-foreign-input.ps1` obok, then ruch kursora w kroku 4 daje problem `moving` bez „disagree” i bez „DPI spaces”, a klawisze głośności w kroku 9 dają problem kroku 11 z nazwami klawiszy, `in step 9` i `device`.
- AC4: Given `deferred-work.md`, when czyta się DW-267 i DW-268, then DW-267 ma `Update` z przesunięciem kroku 4 i rozbiciem klawiszy każdego przebiegu z Design Notes, przyczyną i poprawką oraz `status: closed`, a DW-268 warunek S1 i S2 dla następnego odbioru.
- AC5: Given ta sama gałąź, when E2E uruchamia raz `tools/check-osk-netflix.ps1` i `tools/check-netflix-dpad.ps1` bez wejścia z zewnątrz, then obie kończą się kodem 0 (kroki 1–17 D-pada; krok 13 jako znany niestały tylko z nazwą i DW-262), a `cursor-center` ma `verdict ok`.

## Implementation Notes

Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series), 2026-11-15, baseline `8bc2204`. Produkt (`src/`) i `web/page` bez zmian (`git diff --stat 8bc2204 -- src/ web/` puste).

- `tools/MediaStation.Checks.psm1`: `Resolve-CursorLanding` wg szkicu planu (`ok` / `mismatch` / `moving`; `off` w wyniku = najmniejszy z prób branych pod uwagę); eksport, `$moved` w `check-checks-module.ps1`.
- `tools/check-osk-netflix.ps1`: `Measure-CenterLanding` i `Measure-EdgeLanding` (do 3 prób; środek: ruch, odczyt 1, 80 ms, odczyt 2; krawędź: 3 pchnięcia, 120 ms, odczyt 1, 80 ms, odczyt 2, `inside` z odczytu 2, `gap` z odczytu 1), `Format-LandingAttempts`; rekordy `cursor-center` (nowy) i `cursor-edge-*` z `attempts`, `verdict`, `maxDrift`; problemy `mismatch` (dawne brzmienie) i `moving` (nowe); nagłówek opisuje próby. Kroki 4.3 i dalsze bez zmian.
- `tools/check-netflix-dpad/helpers.ps1`: rejestrator (nazwa klawisza nazwanego; regex bez `$`, bo JS siedzi w napisie w cudzysłowie), `ConvertTo-UnixMs`, `Add-PageKeyTimes`, `Get-ForegroundTimeline`, `Get-MappedKeyCodes`, `Get-PageKeyOrigins`, `Assert-PageSilent` z origins i dopiskiem `device`, rekord `page-keys` z `origins`. Odstępstwo od Code Map (przegląd, wiersz o `check-recorder.test.ts`): czas (`a`) i kod (`c`) nie wchodzą do wpisów `msKeys`, tylko do równoległych list `msKeyTimes` i `msKeyCodes` (0 dla `other`), które `Get-PageFacts` zwraca jako `keyTimes` i `keyCodes`, a `Add-PageKeyTimes` wkłada do kluczy; wpisy `msKeys` zachowują kształt, który przypina `web/page/drivers/netflix/check-recorder.test.ts`, więc `web/` zostaje bez zmian (Boundaries) i ten test dalej przechodzi (9/9). Odstępstwo od planu: `Get-KeysBreakdown` liczy klawisze i modyfikatory ręcznie w kolejności pierwszego klawisza (nie `Group-Object`), bo `Group-Object` w pwsh 7 sortuje grupy po nazwie, a w Windows PowerShell 5.1 nie; bez tego przypadki `keys-origin-*` różniłyby się między powłokami. Dotychczasowe wyniki rozbicia się nie zmieniają. Wywołania `Assert-PageSilent` w krokach bez zmian.
- `tools/check-netflix-dpad.ps1`: `$stepStarts` i wpis w `Enter-Step`; opis w nagłówku; `steps-11-search.ps1` opis kroku 11. `tools/check-dpad-verdict.ps1`: `$stepStarts` w `Reset-Run` (test wyciąga `Enter-Step` z AST), bo inaczej padały cztery przypadki `record-*`.
- `tools/check-dpad-title-steps.ps1`: oczekiwane napisy trzech starych przypadków o część origins (`unknown`, bo bez `a`), nowe `keys-origin-device`, `-product`, `-text`, `-no-time`, `-no-foreground`, `-before-first-step`, `-groups-in-order`, `-ts-forms`, `-mapped-codes`; prawdziwe `Get-MappedKeyCodes` na pliku tymczasowym, stub `Get-ForegroundTimeline`.
- `tools/check-run-entries.ps1`: 12 przypadków `Resolve-CursorLanding` (wiersze macierzy i krawędź).
- `tools/inject-foreign-input.ps1` (nowy): wg wzorca z rozpoznania, `-Out` ma domyślną wartość w temp.
- `deferred-work.md`: DW-267 `Update` i `status: closed`, DW-268 `Update` z warunkiem S1 i S2.
- Krok 8 `check-osk-netflix.ps1` (`keys[-1].k -cne 'Backspace'`) potwierdzony: nazwy z listy `nav` zostają bez zmian.
- Nie uruchomiono (etap E2E, fp-e2e): publikacja, `check-osk-netflix.ps1`, `check-netflix-dpad.ps1`, przebiegi z `inject-foreign-input.ps1`.

## Plan Change Log

## Review Triage Log

### 2026-11-15 — Review pass
- verdicts: 29 findings — high 1, medium 2, low 23, false 3, maybe-false 0 (lens Intent Alignment: descriptive report, no findings; its divergences are the E2E stage still to run, the AC3 reading where the checks still exit 1 with a device in hand, which plan decision 2 takes on purpose, and the `Get-KeysBreakdown` rewrite, which is in the notes)
- findings:
  - `[low]` `[reject]` Blind 1: `off` of a cursor attempt comes from the first read, which the drift check does not cover — a bump between the move and read 1 that then rests gives `drift 0`; it takes a bump in two attempts in a row to reach `mismatch`, and each attempt re-issues the move, so only a deterministic offset repeats; the fix (second read pair) adds complexity for a case a hand rarely reproduces
  - `[low]` `[reject]` Blind 2: a drift of 1 px at rest makes the attempt not still — intended (plan decisions 2 and 3): any move is another input source, and the problem says to keep the remote and the mouse at rest; a remote on a table sends nothing
  - `[low]` `[reject]` Blind 3: class `device` ignores the field flag and pools the codes of all devices — `device` is only "outside the product's key map" and the problem text says so; the check's own keys are navigation keys; a rarer misclass costs a wrong label, not a missed problem
  - `[low]` `[reject]` Blind 4: DW-267 `closed` and the cause written before the E2E stage ran — the plan's task and AC4 prescribe both; the E2E stage (fp-e2e) runs the fixed checks next and the Ticket lead sees its verdict before the merge
  - `[low]` `[reject]` Blind 5: DW-267 heading and `reason` keep the old diagnosis — they are the entry's record of the acceptance finding; the Update names the title as a misreading; rewriting history is not the ticket's job
  - `[low]` `[patch]` Blind 6: the injector's "volume ends where it was" is false at an end of the range — header now says so and tells to read the level before and after
  - `[low]` `[reject]` Blind 7: the injector's stage wait depends on compact JSON, folder creation time and a 15 ms poll — same code as the recon helper that worked in all eight runs; `Add-Jsonl` writes compact JSON
  - `[low]` `[patch]` Blind 8: new pieces without a test — `ConvertTo-UnixMs` now has cases for ConvertFrom-Json output and an unspecified kind, `Add-PageKeyTimes` has its own; `Get-ForegroundTimeline` and the two `Measure-*Landing` loops need the live app and run in the E2E stage (AC3, AC5)
  - `[medium]` `[patch]` Blind 9: the origin lookup in `Assert-PageSilent` can throw (unreadable log, malformed input.json) and replace the stray-key problem — the lookup is now in a try with a `Note` and a fallback text, so the problem and the `page-keys` record are always written
  - `[low]` `[reject]` Blind 10: `Get-PageKeyOrigins` assumes sorted input and the navigation list exists twice (JS and PowerShell) — both inputs are appended in time order; the two lists are the same 13 names and a drift shows in the `keys-origin-*` cases
  - `[false]` `[reject]` Blind 11: scope creep of the `Get-KeysBreakdown` rewrite and caller-scope names borrowed by `check-osk-netflix.ps1` — the rewrite is in the notes and needed for equal output in both shells (its results for existing cases are unchanged); `check-osk-netflix.ps1` calls `Install-Recorder` and `Get-KeysBreakdown` only, never `Assert-PageSilent` or `Get-MappedKeyCodes`
  - `[false]` `[reject]` Blind 12: stale plan housekeeping — status, notes and this log are written in this pass; the Auto Run Result is rewritten at finalization
  - `[low]` `[reject]` Blind 13: the S1/S2 condition lives only in an open low DW entry — the plan decides the DW-268 `Update` as its channel; the template change is Sofia's, named in that entry's owner
  - `[medium]` `[patch]` Edge 1: same root as Blind 9 — fixed by the same try and fallback
  - `[low]` `[patch]` Edge 2: a log `ts` read as a DateTime of unspecified kind would be shifted by the local offset — `ConvertTo-UnixMs` now sets such a stamp to UTC; cases added
  - `[low]` `[patch]` Edge 3: a foreground entry with no owner and no appId printed `foreground ;` — the owner is now `unknown`; case `keys-origin-empty-owner`
  - `[low]` `[reject]` Edge 4: `Control`, `Meta`, `CapsLock`, `Dead` are classed `device` — still outside the product's key map; the check sends none; a wrong label only
  - `[low]` `[reject]` Edge 5: same as Blind 1
  - `[false]` `[reject]` Edge 6: `[math]::Abs($gap)` turns an overshoot at read 1 into a positive `off` — an overshoot at read 1 with read 2 inside means the cursor moved between the reads, so the attempt has `drift > 0` and is not at rest; with both reads outside `inside` is false and the old problem fires first
  - `[low]` `[patch]` Edge 7: same as Blind 6
  - `[low]` `[patch]` Edge 8: the drift mode leaves the cursor displaced — documented in the header (the check moves it again; restoring it would need the position the tool never owns)
  - `[low]` `[reject]` Edge 9: same as Blind 7
  - `[low]` `[reject]` Edge 10: claim "`Get-KeysBreakdown` bez zmian" no longer true — disclosed in the Implementation Notes; the fix would edit this plan
  - `[low]` `[reject]` Edge 11: DW-267 closed and the injector described as working before any run of it — the injector's no-stage path was run (exit 1, summary `stage not seen`); both injections run in the E2E stage (AC3), on the same logic the recon helper ran
  - `[low]` `[patch]` Edge 12: same as Blind 6
  - `[high]` `[patch]` Verification gap 1: `web/page/drivers/netflix/check-recorder.test.ts` pins the exact entries of `msKeys` and failed 3 of 9 with `a` and `c` on them — the recorder keeps the entries as they were and the time and code go to parallel lists (`msKeyTimes`, `msKeyCodes`, `keyTimes` and `keyCodes` in the facts), merged by `Add-PageKeyTimes`; `web/` stays untouched, vitest 9/9, and a temporary probe (deleted) ran the new name rule, the lists, the 500 cap and the counter slice in jsdom
  - `[low]` `[patch]` Verification gap 2: `keys-origin-text` asserted the absence of `c` on its own fixture — the conjunct is removed; absence of a code for `other` is now covered by `keys-times-merge` and, in the page, by the probe above
  - `[low]` `[reject]` Verification gap, other 1: `Measure-CenterLanding` and `Measure-EdgeLanding` have no offline test — they need `GetCursorPos` and `mouse_event`; the verdict function they call has 12 cases, the loops run in the E2E stage
  - `[low]` `[reject]` Verification gap, other 2: `Get-ForegroundTimeline` is stubbed offline — its fields are `ts`, `data.owner`, `data.appId`, as `OrchestratorLoop.cs` writes them; the E2E stage with the injected keys reads them live

## Design Notes

**Maszyna:** UM760 (MEDIASTATION / F7BSI / EliteMini Series), komenda z AGENTS.md, 2026-11-15. Gałąź `ticket/8.19-kontrole-odbioru-padaja-check-osk-netflix-ps1-krok-4`, HEAD `8bc2204` (kod produktu = `master` `5bc01b0`, który różni się tylko `.agents/skills/`). Publish `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` kod 0 (po `dotnet restore`). Agent nie dotykał pilota ani myszy (czy ktoś inny ich dotykał, nie jest zapisane; przebiegi spoczynku są spójne); czasy UTC.

**Rozpoznanie (przebiegi z planu, katalogi w `%LOCALAPPDATA%\MediaStation\logs`, konsola w `%TEMP%\ms-8.19`):**

| Przebieg | Kontrola | Krok 4 / krok 11 | Kod |
|---|---|---|---|
| `osk-netflix-evidence-20261114-232506` | osk | środek 0 px | 0 |
| `osk-netflix-evidence-20261114-232854` | osk | 0 px | 0 |
| `osk-netflix-evidence-20261114-233226` | osk | 0 px | 0 |
| `osk-netflix-evidence-20261114-235738` | osk + ruch z drugiego procesu w kroku 4 (+2 px / 10 ms) | 15 px „disagree” i `pushed left … 30 px … DPI spaces … differ?` | 1 |
| `netflix-dpad-evidence-20261114-233613` | dpad | krok 11 bez problemu | 2 (tylko „nie dotyczy”: start bez bramki profilu) |
| `netflix-dpad-evidence-20261114-234059` | dpad | bez problemu | 0 |
| `netflix-dpad-evidence-20261114-234651` | dpad | bez problemu | 0 |
| `netflix-dpad-evidence-20261115-000126` | dpad + `VK_VOLUME_UP`, `VK_VOLUME_DOWN` w kroku 9 | `before-search` i `before-fresh-search`: `other x2; isTrusted 2; field 0; repeat 0; modifiers none` | 1 |

Próba `osk-netflix-evidence-20261114-235338` (0 px, kod 0) to nieudany wyzwalacz wstrzyknięcia (czekał na konsolę, która trafia do pliku na końcu), nie pomiar.

**Krok 4.** Okno OSK we wszystkich 19 przebiegach z rekordem `cursor-clip` z 2026-11-14 (od `…-020202` do S1) i w 5 przebiegach tego planu ma prostokąt `[224,1388,3616,2052]` (ekran 3840×2160 przy 200%), środek (1920, 1720). Normalizacja `Move-CursorTo` daje 32777/52209, czyli 1920,5/1720,7 px po stronie systemu: błąd < 1 px. Rozjazd przestrzeni dałby setki pikseli i powtarzałby się co przebieg. S1 (`osk-netflix-evidence-20261114-201812`, ten sam prostokąt, 4 px, krawędzie 0 px) pasuje do powolnego dryfu żyroskopu pilota albo myszy w ręku. Kontrola nie zapisywała przesunięcia w `measurements.jsonl` (tylko `Note`), więc przesunięć sprzed tego planu nie da się odczytać.

**Krok 11.** W S2 (`netflix-dpad-evidence-20261114-202156`, pid 21660) od kroku 3 do `before-search` log aplikacji ma tylko Actions z klawiatury kontroli, jeden `foregroundGate` i `pageScreen`; ostatni `foregroundChanged` (20:22:47) to `owner app`, więc foreground był zarządzany cały czas, a strzałek w rozbiciu nie ma (`other` to nie strzałka: `nav` rejestratora nazywa strzałki). Krok 8 przy 20:23:29 widział 0, ale liczy przyrost, więc nie rozstrzyga, kiedy doszło 8 klawiszy. Pilot `VID_1915&PID_1025` ma w `input.json` tylko strzałki, OK, Back, Home i HID `keyboard`; reszta jego klawiszy (np. głośność) przechodzi do strony z założenia. Przebieg z głośnością daje ten sam kształt co S2. Tytuł DW-267 („strzałki trafiają do strony”) był błędnym odczytem `other`.

**Decyzje (2026-11-15 (auto), plan 8.19):**
1. Ścieżka kryteriów 1 i 2 ticketu, nie 3: przyczyna jest odtworzona z obu stron (wejście z drugiego źródła), a leży w kontroli, która nie odróżnia go od błędu produktu. Kryterium 3 zakłada przyczynę tylko „najbardziej prawdopodobną”; jego część rejestrowa (DW-267, warunek odbioru) i tak wchodzi (AC4).
2. `moving` i klawisz `device` zostają problemem: bramka nie może poświadczyć pomiaru zakłóconego z zewnątrz; ma tylko powiedzieć, skąd. „Nie dotyczy” odrzucone, bo ukryłoby porażkę bez dowodu, że produkt jest dobry.
3. Ponowienie zamiast progu: próg 3 px zostaje (Boundaries ticketu), a stały rozjazd wymaga ≥ 2 prób w spoczynku, więc chwilowy ruch go nie udaje, a prawdziwy rozjazd (deterministyczny) zawsze daje `mismatch`.
4. Nazwa klawisza tylko dla `key` dłuższego niż jeden znak i pasującego do nazwy UI Events (`AudioVolumeUp`, `F5`, `ContextMenu`); znak, który da się wpisać, zostaje `other` bez `keyCode` (repo publiczne, prywatność R7).
5. Produkt bez zmian: przepuszczanie klawiszy spoza mapy jest zachowaniem AD-8, a krok 4 mierzy stan, który produkt utrzymuje poprawnie (clip równy oknu w każdym przebiegu). AD-9 i AD-8 bez zmian, więc bez „Zmiany AD w budowie” i bez Winstona; zdanie DW-267 o „tolerancji pomiaru” (owner Winston) się nie potwierdziło.
6. `tools/inject-foreign-input.ps1` w repo, bo AC3 i następne odbiory potrzebują powtarzalnego wejścia „z ręki”; poziom głośności wraca do stanu sprzed przebiegu.

**Szkic:**
```powershell
$still = @($Attempts | Where-Object { $_.drift -eq 0 })
$ok = @($still | Where-Object { $_.off -le $ThresholdPx })
if ($ok.Count -gt 0) { 'ok' } elseif ($still.Count -ge 2) { 'mismatch' } else { 'moving' }
```

## Verification

**Commands:**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1`, `tools/check-run-entries.ps1`, `tools/check-dpad-title-steps.ps1` oraz te same przez `pwsh -NoProfile -File` -- expected: kod 0 każdy
- parser AST (`[System.Management.Automation.Language.Parser]::ParseFile`) `tools/check-osk-netflix.ps1`, `tools/check-netflix-dpad.ps1`, `tools/check-netflix-dpad/helpers.ps1`, `tools/check-netflix-dpad/steps-11-search.ps1`, `tools/inject-foreign-input.ps1` w obu powłokach -- expected: 0 błędów
- `git diff --stat 8bc2204 -- src/ web/` -- expected: puste (inaczej `blocked`, Boundaries)
- E2E (fp-e2e stage):
  - `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, potem raz `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` -- expected: kod 0, `cursor-center` `verdict ok`
  - raz `tools/check-netflix-dpad.ps1` -- expected: kod 0, kroki 1–17; „nie dotyczy” tylko z przyczyn spoza kodu (brak bramki profilu, `limit`, blokada foreground, brak sesji Netflixa); krok 13 tylko jako DW-262 z nazwą
  - `tools/check-osk-netflix.ps1` z `tools/inject-foreign-input.ps1 -EvidencePrefix osk-netflix-evidence- -Stage cursor-dpi-awareness -Mode cursor-drift` uruchomionym wcześniej w osobnym procesie -- expected: kod 1, problem `moving` kroku 4, żadnego „disagree” ani „DPI spaces”
  - `tools/check-netflix-dpad.ps1` z `tools/inject-foreign-input.ps1 -EvidencePrefix netflix-dpad-evidence- -Stage raw-keys-browse -Mode volume-keys -DelayMs 1500` -- expected: kod 1, problemy `before-search` i `before-fresh-search` z `AudioVolumeUp x1, AudioVolumeDown x1`, `in step 9`, `device x2`, a `page-keys` z `origins`; głośność systemu po przebiegu jak przed nim
  - `tools/check-netflix-pause.ps1` nie biegnie (DW-166, DW-230; diff nie dotyka `web/page`)

## Auto Run Result

Planning stage (2026-11-15): status ready-for-dev (halt after planning). Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series), 2026-11-15, HEAD `8bc2204cee0dd4ad2e24595866d5f55e73f29c58`. Rozpoznanie z 8 żywymi przebiegami (Design Notes): przy spoczynku krok 4 3× 0 px i krok 11 3× bez problemu; ruch kursora z drugiego procesu odtwarza problem kroku 4 (15 px i fałszywy problem krawędzi), a dwa klawisze głośności odtwarzają kształt S2 kroku 11 (`other x2`). Droga: poprawka obu kontroli (kryteria 1 i 2 ticketu), produkt i `web/page` bez zmian. Kod nie był zmieniany w tym etapie.

### Build stage (2026-11-15, Dev 8.19)

Status: built. Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series), baseline `8bc2204cee0dd4ad2e24595866d5f55e73f29c58`.

- Change: obie kontrole poprawione, produkt i `web/` bez zmian. Krok 4 `check-osk-netflix.ps1` czyta kursor dwa razy w odstępie 80 ms i powtarza do 3 razy (`Resolve-CursorLanding`: `ok`, `mismatch` z dawnym brzmieniem, `moving` jako osobny problem; próg 3 px i 1 px bez zmian; przesunięcia w `measurements.jsonl`). Krok 11 `check-netflix-dpad.ps1` nazywa krok, w którym klawisz doszedł, właściciela foreground i klasę (`product`, `device`, `text`). DW-267 `closed`, DW-268 z warunkiem S1 i S2.
- Files: `tools/MediaStation.Checks.psm1` (`Resolve-CursorLanding`), `tools/check-checks-module.ps1`, `tools/check-run-entries.ps1` (12 przypadków kursora), `tools/check-osk-netflix.ps1` (próby środka i krawędzi), `tools/check-netflix-dpad.ps1` (`$stepStarts`), `tools/check-netflix-dpad/helpers.ps1` (rejestrator, `Add-PageKeyTimes`, `Get-PageKeyOrigins`, `Get-ForegroundTimeline`, `Get-MappedKeyCodes`, `ConvertTo-UnixMs`, `Assert-PageSilent`, `Get-KeysBreakdown` w stałej kolejności), `tools/check-netflix-dpad/steps-11-search.ps1` (opis), `tools/check-dpad-title-steps.ps1` (przypadki klawiszy), `tools/check-dpad-verdict.ps1` (`$stepStarts` w `Reset-Run`), `tools/inject-foreign-input.ps1` (nowy), `deferred-work.md` (DW-267, DW-268).
- Review: 29 findings (high 1, medium 2, low 23, false 3). Patches applied: 11 rows in 6 entries: the recorder keeps the `msKeys` entries (vitest of `web/` bez zmian), the origin lookup cannot replace the problem, `ts` of unspecified kind, empty owner, the injector's header on volume and cursor, the vacuous test conjunct. Deferred: none. Rejected with reasons: see the triage log (18 rows, among them the zero-tolerance drift, the first-read `off`, the `device` label, DW-267 closed before E2E).
- Follow-up review recommended: true. Unverified risk: the in-page recorder (`msKeyTimes`, `msKeyCodes`, the name rule for named keys) has no committed JS test, because `web/` may not change in this ticket; a temporary jsdom probe passed and was deleted, so the first in-browser proof is the E2E run with `inject-foreign-input.ps1 -Mode volume-keys` (AC3). One high entry was patched.
- Verification (UM760): `check-checks-module.ps1`, `check-run-entries.ps1`, `check-dpad-title-steps.ps1`, `check-dpad-verdict.ps1`, `check-dpad-login-step.ps1` exit 0 in Windows PowerShell 5.1 and pwsh 7; `check-watch-keys-prompt.ps1` exit 0 in both (re-run after the review patches); AST parse of the five scripts 0 errors in both shells; `git diff --stat 8bc2204 -- src/ web/` empty; vitest `page/drivers/netflix/check-recorder.test.ts` 9/9. Matrix audit: all 11 rows are covered by a case that ran and passed (cursor rows by `landing-*` in `check-run-entries.ps1`, key rows by `keys-origin-*` in `check-dpad-title-steps.ps1`). Not run here (E2E stage, fp-e2e): publish, `check-osk-netflix.ps1`, `check-netflix-dpad.ps1`, the two injected runs; `check-netflix-pause.ps1` does not run (DW-166, DW-230; the diff does not touch `web/page`).
- Residual risks: AC3 and AC5 and the `device` and `moving` messages are proven only live; with a remote or mouse in hand the checks still exit 1 by plan decision 2, now with a named cause; the injector does not read the system volume.

## E2E checks

Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series). HEAD `ad87a0c2fdc3a8810997b3fe0bc5376d4f46d06f`, 2026-11-15 00:30-00:49 UTC. Publish `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` kod 0. `git diff --stat 8bc2204 -- src/ web/` puste (kontrola pauzy nie biegnie, DW-166, DW-230). Konsole: `%TEMP%\ms-8.19e2e\`; dowody: `%LOCALAPPDATA%\MediaStation\logs\`.

| Scenariusz | Co dowodzi | Polecenie | Wynik | Dowód |
|---|---|---|---|---|
| AC5 osk bez wejścia | krok 4 w spoczynku | `tools/check-osk-netflix.ps1` | pass, kod 0, VERDICT PASS | `osk-netflix-evidence-20261115-003238`; `cursor-center` `verdict ok`, `off 0`, `maxDrift 0`, 1 próba; 4 krawędzie `verdict ok`, `edgeGapPx 0` |
| AC5 dpad bez wejścia | kroki 1-17 | `tools/check-netflix-dpad.ps1` | pass, kod 0, VERDICT PASS; „nie dotyczy” tylko krok 15 (brak `-EpisodePrompts`, bez zmiany); krok 13 bez problemu | `netflix-dpad-evidence-20261115-003527` |
| AC3 ruch kursora | krok 4 nazywa `moving` | `tools/inject-foreign-input.ps1 -EvidencePrefix osk-netflix-evidence- -Stage cursor-dpi-awareness -Mode cursor-drift` + `check-osk-netflix.ps1` | pass: kod 1 (oczekiwany), jeden problem `[4] cursor: another input source moved the cursor during the absolute move to the center (largest move 16 px between two reads 80 ms apart, 3 attempts); keep the remote and the mouse at rest`; 0 trafień „disagree” i „DPI spaces”; injector kod 0 | `osk-netflix-evidence-20261115-004054`, `%TEMP%\ms-8.19e2e\inj-cursor.json`, `osk-inject.txt` |
| AC3 klawisze głośności | krok 11 nazywa klawisze, krok i `device` | `tools/inject-foreign-input.ps1 -EvidencePrefix netflix-dpad-evidence- -Stage raw-keys-browse -Mode volume-keys -DelayMs 1500` + `check-netflix-dpad.ps1` | pass: kod 1 (oczekiwany), problemy `before-search` i `before-fresh-search`: `AudioVolumeUp x1, AudioVolumeDown x1; isTrusted 2 … in step 9 x2 [foreground app netflix-dpad-check; device x2]; keys outside the product's key map come from a device, not the product`; `page-keys` ma `origins` (step 9, owner `app netflix-dpad-check`, `device x2`); injector kod 0 | `netflix-dpad-evidence-20261115-004346`, `inj-vol.json`, `dpad-inject.txt` |
| Głośność systemu | stan przed i po | odczyt przez IAudioEndpointVolume | pass: przed 0,02 wyciszone (odczyt po pierwszym przebiegu, przed przebiegiem z głośnością), po 0,02 wyciszone | konsola sesji |

Rejestrator strony (`msKeyTimes`, `msKeyCodes`, nazwa klawisza nazwanego) działa w przeglądarce: wpisy `keys` mają `k`, `a` i `c` (175, 174). Pierwszy żywy dowód ryzyka z Auto Run Result.

E2E verdict: pass

## Independent review

Sesja Review 8.19 (`bmad-review`, pełny przegląd), 2026-11-15 (auto). Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series). Diff gałęzi `ticket/8.19-kontrole-odbioru-padaja-check-osk-netflix-ps1-krok-4` od `8bc2204` (HEAD `e5f150a`), bez pliku planu; `claims` = ten plan (tylko soczewka edge-case), `also_consider` = ryzyko z Auto Run Result (rejestrator bez testu JS). Sekcja „Review Triage Log” powyżej nie była brana jako dowód. Soczewki: adversarial (18), edge-case-hunter (5), verification-gap (6); structure i prose pominięte, bo treść to kod. Razem 29 ustaleń: 17 `patch`, 4 `defer` (DW-270, DW-271, DW-272), 8 `reject`. Część ustaleń to te same problemy z różnych soczewek, co w tabeli zaznaczono jako „jak …”.

| # | Ustalenie | Triage | Powód / poprawka |
|---|---|---|---|
| A1 | `drift -eq 0`: drganie 1 px w spoczynku daje `moving` | reject | Decyzja 2 planu: każdy ruch z innego źródła jest problemem. Urządzenie w spoczynku nic nie wysyła; E2E w spoczynku: `maxDrift 0` (`osk-netflix-evidence-20261115-003238`) |
| A2 | Ruch między ruchem kontroli a 1. odczytem, po którym kursor stoi, daje `drift 0` i duży `off`; dwa takie ruchy dają `mismatch` z dawnym brzmieniem | defer | DW-271 (rzadkie: dwa ruchy w tym samym oknie 80 ms; propozycja: `mismatch` tylko przy zgodnym `off`) |
| A3 | Chybiona próba w spoczynku, a po niej trafienie, daje `ok` | reject | Od ruchu z A2 nie da się tego odróżnić. Próby są w `cursor-center` / `cursor-edge-*`; clip równy oknu sprawdza osobno 4.1 (`GetClipCursor`) |
| A4 | Krawędź poza oknem: pętla kończy się po 1 próbie, a rekord ma `verdict moving` | patch | `Measure-EdgeLanding` zwraca `verdict = 'outside'`, gdy kursor wyszedł z okna; rekord i `Note` go używają; przypadek `loop-edge-outside-stops-at-once` |
| A5 | `moving` idzie przez `Problem` (kod 1), choć „to nie werdykt o produkcie” | reject | Decyzja 2 planu, warunek odbioru w DW-268 |
| A6 | Klasa pomija `t`, `m`, `f` (syntetyczny F5 to `device`, strzałka z Alt to `product`) | reject | `isTrusted` nie dowodzi źródła (DW-153). `product` dla nazwy nawigacji wskazuje na produkt (bezpieczny kierunek), a modyfikatory i pole są w rozbiciu |
| A7 | Reguła nazw przepuszcza `Dead`, `Process`, `Compose` i ligaturę `ch` (tekst albo kod znaku wychodzi ze strony) | patch | Nazwa musi zaczynać się wielką literą; `Dead`, `Process` i `Compose` dają `other` z kodem 0; komentarz nad `Install-Recorder`. Zostaje ligatura z wielkiej litery (`Ch`), opisana w DW-270 |
| A8 | Czas `a` klawiszy `other` (rytm pisania) trafia do `measurements.jsonl` | reject | Czas to nie tekst (R7). Dowody zostają w `%LOCALAPPDATA%` (Never: bez kopiowania do repo), a czas jest potrzebny do kroku klawisza `text` |
| A9 | Nowe części rejestratora JS bez testu w repo | defer | DW-270 (`web/page` nie mogło się zmienić w 8.19); reguła z A7 sprawdzona sondą jsdom, niżej |
| A10 | Lista `nav` w trzech miejscach, PowerShell niezwiązany z rejestratorem | patch | Przypadek `keys-nav-lists-agree` (`$nav` z `Get-PageKeyOrigins` = `nav` z `Install-Recorder`, który vitest wiąże z `SWALLOWED_KEYS`) |
| A11 | Jeden `try` na całe pochodzenie: nieczytelny log gubi też krok i klasę | patch | `Assert-PageSilent`: osobny `try` dla `Get-ForegroundTimeline` i `Get-MappedKeyCodes` (każdy z `Note`); krok i klasa liczą się zawsze |
| A12 | Prawdziwe `Get-ForegroundTimeline` nigdy nie biegnie w teście | patch | Przypadek `keys-foreground-timeline-from-log`: prawdziwa funkcja (z AST, pod inną nazwą) nad liniami logu `foregroundChanged`, `Get-RunEntries` jako stub (dopisany do `tools/check-self-test-stubs.psd1`) |
| A13 | Kroki 8, 14 i 16 zgłaszają keydown strony bez rozbicia i pochodzenia | defer | DW-272 (poza zakresem kroku 11) |
| A14 | Opóźnienie logu przy zmianie foreground: klawisz może dostać poprzedniego właściciela | reject | Opis kroku 11 mówi „owner of the log at that time”; w krokach 9–11 zmian foreground nie ma blisko klawiszy, a okno ochronne dałoby klasę, z którą nikt nic nie robi |
| A15 | `Get-MappedKeyCodes` pomija `hid`, a kod przeglądarki to nie VK | patch (opis) | Komentarz klasy: `product` = kod VK z `keys` dowolnego urządzenia; użycia HID (`0x000C:0x00CF`) nie mają kodu przeglądarki i nie są porównywane. Zmiana kodu odrzucona |
| A16 | Nagłówek wstrzykiwacza: „never touches the check's own window”, przykład bez `-ExecutionPolicy Bypass`, wspólny domyślny `-Out` | patch | Nowe brzmienie (wejście idzie do foreground i w clip produktu), `Bypass` w `.EXAMPLE`, domyślny `-Out` z trybem i czasem startu |
| A17 | Nagłówek mówi, że `moving` to kursor, który nigdy nie stoi; reguła to brak trafienia i mniej niż 2 próby w spoczynku | patch | Nagłówek `check-osk-netflix.ps1` mówi regułę i `outside` |
| A18 | Brak pola daje `[int]$null = 0`, czyli `ok`; `LandingAttempts = 0` daje `$null` | reject | Próby budują dwie funkcje tego samego pliku ze stałymi polami; `LandingAttempts` (3) i pola pokrywają teraz przypadki `loop-*` z AST |
| E1 | `hid` nie wchodzi do mapy | patch (opis) | Jak A15 |
| E2 | Strzałka z klawiatury w ręku to `product` | reject | Jak A6 |
| E3 | Ligatura ASCII wychodzi jako `k` | patch | Jak A7 (ligatura z małej litery to teraz `other`; z wielkiej opisana w DW-270) |
| E4 | Twierdzenie „prawdziwy rozjazd zawsze daje `mismatch`” nie trzyma się przy drganiu ≥ 1 px | reject / defer | Drganie: jak A1 (decyzja 2). Ruch przed odczytem: DW-271. W spoczynku bez drgań twierdzenie się trzyma (`landing-mismatch-*`, `loop-*-fixed-*`) |
| E5 | Twierdzenie z Implementation Notes „Dotychczasowe wyniki rozbicia się nie zmieniają” jest fałszywe w pwsh 7 dla kilku nazw (`Group-Object` sortował) | patch (opis) | Korekta tutaj: w pwsh 7 rozbicie kilku nazw i modyfikatorów ma teraz kolejność pierwszego klawisza, a nie alfabetyczną, jak w 5.1. Żaden odbiorca nie parsuje tej kolejności |
| V1 | Rejestrator: nazwa, `msKeyTimes`, `msKeyCodes`, kod 0 bez asercji | defer | Jak A9 (DW-270) |
| V2 | Fallback pochodzenia nie ma przypadku | patch | `keys-origin-foreground-unavailable`, `keys-origin-key-map-unavailable` |
| V3 | `Get-ForegroundTimeline` tylko jako stub | patch | Jak A12 |
| V4 | `$stepStarts` z `Enter-Step` bez asercji | patch | `check-dpad-verdict.ps1`: `record-step-starts` (kolejność id, `at` w ms UTC między odczytami zegara) |
| V5 | Pętle `Measure-CenterLanding` i `Measure-EdgeLanding` bez testu | patch | `check-run-entries.ps1`: 8 przypadków `loop-*` (funkcje i `$script:LandingAttempts` z AST `check-osk-netflix.ps1`, stuby odczytów kursora): spoczynek, ponowienie po ruchu, stały rozjazd, ciągły ruch, krawędź, `off` z 1. odczytu, stała szczelina, `outside` bez ponowienia |
| V6 | Przypadek modyfikatorów jest alfabetyczny | patch | `keys-modifiers-in-order` (`shift x2, alt x1`, `Escape x2, ArrowDown x1`) |

**Weryfikacja poprawek (UM760, 2026-11-15):**
- Windows PowerShell 5.1 (`powershell -NoProfile -ExecutionPolicy Bypass -File`) i pwsh 7.7.0 (`pwsh -NoProfile -File`), kod 0 każdy, 0 FAIL: `check-checks-module.ps1` (55 PASS), `check-run-entries.ps1` (82), `check-dpad-verdict.ps1` (58), `check-watch-keys-prompt.ps1` (17), `check-dpad-title-steps.ps1` (29), `check-dpad-login-step.ps1` (13).
- Parser AST, w obu powłokach 0 błędów: `check-osk-netflix.ps1`, `check-netflix-dpad.ps1`, `check-netflix-dpad/helpers.ps1`, `steps-11-search.ps1`, `inject-foreign-input.ps1`, `check-run-entries.ps1`, `check-dpad-title-steps.ps1`, `check-dpad-verdict.ps1`. `helpers.ps1` ma 583 wiersze, ASCII (limit 600 z `split-files`).
- Mutacje (przywrócone, `cmp` zgodny): lista `$nav` bez `End` → FAIL `keys-nav-lists-agree`; `$_.owner` zamiast `$_.data.owner` → FAIL `keys-foreground-timeline-from-log`; jeden `try` bez osłony foreground → samotest przerwany wyjątkiem (kod ≠ 0).
- `web/`: `npm run contracts` kod 0, potem `npm test` kod 0 (52 pliki, 1983 testy, w tym `check-recorder.test.ts`, który czyta `helpers.ps1`).
- Tymczasowa sonda jsdom poza repo (`%TEMP%\review-8.19-scripts\probe-recorder.cjs`, wyrażenia `Install-Recorder` i `Get-PageFacts` z pliku): `AudioVolumeUp` 175, `F5` 116, `ContextMenu` 93, `Unidentified`, `ArrowRight`, `Space` z nazwą i kodem; `q`, `ą`, `1`, `ch`, `Dead`, `Process`, `Compose` → `other`, kod 0; czas > 0 każdy; po 501+ klawiszach trzy listy po 500. `Ch` → `Ch` (ryzyko resztkowe, DW-270).
- `dotnet test`: 3644/3644. W pierwszym pełnym przebiegu padł 1 test `MediaStation.App.Tests` (nazwa ucięta w wyjściu), a ponowny przebieg App.Tests dał 63/63; `git diff --stat 8bc2204 -- src/ web/` jest puste, więc to test niestabilny, nie skutek zmiany.
- Kontrole na żywo (`check-osk-netflix.ps1`, `check-netflix-dpad.ps1`) nie biegły ponownie (brief: jedna sesja naraz na żywej maszynie, E2E już przeszło). Zmiany po E2E dotykają ścieżki problemu (`outside`, osobne `try`), reguły nazw (`Dead`, `Process`, `Compose`, wielka litera) i opisów. Klawisze głośności z E2E (`AudioVolumeUp`, `AudioVolumeDown`) spełniają nową regułę, co potwierdza sonda.

Werdykt przeglądu: done. Poprawki są w commicie tej sesji; odroczone: DW-270, DW-271, DW-272.
