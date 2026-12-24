---
title: 'Moduł checków: zły albo brakujący powód daje FAIL, a sprzątanie i ponowny zapis kroku nie gubią faktów'
type: bugfix
ticket: '50'
created: '2026-12-24'
status: ready-for-dev
baseline_revision: ''
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - tools/coverage-map.schema.md
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Traces:** BUG-01, BUG-02, BUG-03, BUG-04, BUG-05, BUG-06 (kryteria ticketu backlog-50; ticket nie ma `covers`, `invariants` ani `okrs`)

**Problem:** Moduł `tools/MediaStation.Checks.psm1` gubi fakty w trzech miejscach. `Write-StepResult` rzuca przy złym albo pustym powodzie, więc następne kroki nie mają linii `STEP`, a bieg nie ma `VERDICT`. Problem sprzątania nie ma linii `PROBLEM:` w logu dowodów, a zapas w dpad wpisuje tekst do listy rekordów. Drugi zapis kroku bez powodu zostawia stary powód.

**Approach:** Napraw moduł w jednym miejscu: zły powód daje linię `STEP <id> FAIL` i linię `PROBLEM:`, rama sama pisze linię `PROBLEM:` o problemie, który sama dopisuje do listy, a `Save-StepResult` usuwa stary powód przy każdym zapisie. W czterech checkach Netflix akcje sprzątania, które same łapią wyjątek, zgłaszają go funkcją `Problem`. Nowe przypadki i reguła AST w `tools/check-checks-module.ps1` pilnują tego zachowania.

## Boundaries & Constraints

**Always:**
- Zmiana wyniku na `FAIL` dotyczy tylko `NOT-APPLICABLE` i `COULD-NOT-RUN` z powodem pustym (tryb ścisły), spoza listy albo o innym wyniku.
- `Write-StepResult` dalej rzuca i nic nie drukuje przy złym id, złej nazwie wyniku, powodzie przy `PASS` albo `FAIL` i drugiej linii tego samego id (`-Ledger`).
- Przy trybie ścisłym wyłączonym pusty powód daje linię bez powodu, jak dziś.
- Każdy problem sprzątania jest na liście problemów raz i w logu dowodów raz.
- Rama wykonuje każdą akcję, także gdy handler, lista albo zapis logu rzuca.
- Kod działa w Windows PowerShell 5.1 i w PowerShell 7. Pliki `.ps1` i `.psm1` zostają w CRLF; w plikach ASCII zostaje ASCII.
- Kod, komentarze i `tools/coverage-map.schema.md` po angielsku. Plan i wpisy DW po polsku.

**Never:**
- Nie zmieniaj listy powodów ani tabeli `Get-StopReason` (AD-22). Nie zmieniaj tekstów producentów (backlog-54).
- Nie zmieniaj reguły AST `stop-reason-copies`: dalej łapie stałe złe wyniki.
- Nie zmieniaj żadnego `Write-RunSteps` w checkach (decyzja ticketu z 2026-12-23).
- Nie zmieniaj odmów funkcji `Write-UnfinishedSteps` ani `Get-StepLineProblems`.
- Nie naprawiaj DW-577 (ciche nieudane zamknięcia i usunięcia).
- Nie dotykaj plików innych buildów: `tools/cdp.*`, `web/page/edge/`, `TestWait*.cs`, `BrowserHostTests.DocumentReload.cs`, `tools/run-gates.ps1`, `drift-probe-assess.test.mjs`, `RunGatesScriptTests.cs`. Gdy zmiana jest konieczna: `blocked` z nazwą pliku.
- Nie uruchamiaj żywych checków, aplikacji, Edge z oknem, konta Netflix, testów `Category=Desktop` ani pełnej bramki.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| BUG-01 | Pusty powód, tryb ścisły | `-Id 2 -Result NOT-APPLICABLE` | `STEP 2 FAIL`; potem jedna linia `PROBLEM:` z id `2`, dawnym wynikiem i przyczyną | Bez wyjątku; następne kroki drukują swoje linie |
| BUG-01 | Zła para | `COULD-NOT-RUN` z `no-content` | Jak wyżej; przyczyna nazywa powód i jego właściwy wynik | Bez wyjątku |
| BUG-01 | Powód spoza listy, także z łamaniem linii | `NOT-APPLICABLE` z `dark` albo z `x`, LF, `STEP 9 PASS` | Jak wyżej; komunikat zajmuje jedną linię i nie zaczyna się od `STEP ` | Bez wyjątku |
| BUG-01 | Jest zapis kroków | `New-StepRecord` był wołany | Problem jest też na liście zapisu, raz, więc `VERDICT` liczony po druku kroków to `FAIL` | Lista, która odmawia `Add`: linia `STEP` i `PROBLEM:` zostają, bez wyjątku |
| BUG-01 | Drugi druk tego samego id | Id jest w `-Ledger` | Wyjątek, jak dziś; nic nie jest wydrukowane | Rzuca z prefiksem `Write-StepResult:` |
| BUG-02 | Rama bez handlera | Akcja rzuca `x` | Lista ma `cleanup: x` raz; log ma `PROBLEM: cleanup: x` raz; to samo w `NoteFile`, gdy jest ustawiony | Następne akcje biegną |
| BUG-02 | Akcja łapie wyjątek sama | Pause, playback, screens, dpad: zamknięcie aplikacji albo kopia profilu | Problem jest na liście raz i w logu raz (funkcja `Problem`) | Następne akcje biegną |
| BUG-02 | Handler dopisał problem i rzucił | Lista zapisu urosła w handlerze | Rama nie dopisuje problemu drugi raz | Bez wyjątku |
| BUG-03 | Handler dpad rzuca | Lista `List[object]` | Pozycja `{ step = 'cleanup'; message = 'cleanup: x'; abort = $false }`; `Get-DpadVerdict` daje kod 1 i `[cleanup] cleanup: x` | Bez wyjątku |
| BUG-03 | Lista tekstów | Lista `List[string]` | Pozycja to tekst, jak dziś | — |
| BUG-04 | Drugi zapis bez powodu | `NOT-APPLICABLE` + `no-content`, potem `FAIL`, `PASS`, `-Since` ze wzrostem, `-Found` albo krok w `Failed` | `Reasons` nie ma klucza kroku | — |
| BUG-04 | Drugi zapis z powodem | `NOT-APPLICABLE` + `no-content`, potem `COULD-NOT-RUN` + `limit` | `Reasons` ma `limit` | — |

</intent-contract>

## Code Map

Maszyna planu: ALDER (`B760 Pro RS/D4`). Fakty sprawdzone w drzewie na `ab4e4166`.

**Wynik sprawdzenia ticketu.** Trzy wady są prawdziwe. Dwa fakty różnią się od ticketu:
- `tools/check-browserhost-cdp-reset.ps1` nie ma ramy: brak `Invoke-RunCleanup` i brak końcowego `finally` (także w `27bb56a6`, backlog-47). DW-564 myli się co do tego checku. Plik zostaje bez zmian.
- Pause, playback, screens i dpad łapią wyjątek wewnątrz akcji i dopisują go wprost do listy. Sama naprawa ramy nie da tam linii `PROBLEM:`.

`tools/MediaStation.Checks.psm1`:
- `Note` 124 -- linia z czasem do `NoteFile` i na konsolę; rzuca, gdy pliku nie można zapisać (zapis pliku jest przed `Write-Host`).
- `Get-StepFieldProblems` 2033 -- problemy trzech pól. Użyj ponownie; nie zmieniaj.
- `Write-StepResult` 2056-2071 -- rzut w 2068. Wołają ją też `Write-UnfinishedSteps` 2150 i `Test-UnderRunner` 2318.
- Komentarze o trybie ścisłym 2007-2016 i 2057-2059; opis zapisu kroków i ramy 2181-2187.
- `New-StepRecord` 2198 -- `Problems` to `List[string]`; tylko dpad daje `List[object]`. Pola rekordu sprawdza przypadek `step-record`; nie dodawaj pola.
- `Save-StepResult` 2255-2269 -- `Reasons[Id]` tylko w regule 3.
- `Invoke-RunCleanup` 2281-2304 -- ścieżka bez handlera 2295, zapas 2299.
- `Export-ModuleMember` 2407 -- nowe funkcje pomocnicze są wewnętrzne; nie eksportuj ich.

Czytelnicy `Reasons`: `check-audio-tiles` 490, `check-moonlight-host` 568, `check-smoke`, `check-supervise` 1373-1415. Każdy czyta powód tylko przy wyniku z powodem. Pause, playback i screens trzymają powód w tekście wyniku (`NOT-APPLICABLE:no-content`). Podwójny zapis jest możliwy tylko dla `install` w `check-audio-tiles` (1480, potem 1757), a drugi zapis podaje powód. Usunięcie starego powodu nie zmienia więc dzisiejszych linii.

Ramy w checkach z DW-564 (AST, bez handlera, chyba że podano):
- `tools/check-audio-tiles.ps1` 1079, 1204, 1656, 1763; `tools/check-moonlight-host.ps1` 1129, 1209, 1373, 1421, 1465, 1783; `tools/check-moonlight-return.ps1` 1012 -- bez wpisów wprost do listy w akcjach. Naprawia je moduł.
- `tools/check-netflix-pause.ps1` 3304, 3332 -- wprost do listy: 3339, 3340, 3344, 3351. `Problem` 1861.
- `tools/check-netflix-playback.ps1` 775, 831 -- wprost do listy: 841, 848. `Problem` 161.
- `tools/check-netflix-screens.ps1` 969 -- wprost do listy: 979, 986. `Problem` 169.
- `tools/check-netflix-dpad.ps1` 480 -- handler 508 i akcje 490, 497 wołają `Add-ProblemRecord` (348), które nie pisze do logu. `Problem` 353 woła `Add-ProblemRecord` i `Note`. W `finally` `$script:currentStep` to `cleanup`, a wyłączenia mapy dotyczą tylko kroków z numerem. Linia 287 (handler zrzutów ekranu) zostaje.

`tools/check-netflix-dpad/verdict.ps1` -- `Get-DpadVerdict` 30, `Get-DpadStepResults` 180. Plik ma same funkcje i działa tylko przez dot-source. Nie zmieniaj.

`tools/check-checks-module.ps1`:
- Przypadki, które dziś oczekują rzutu przy złym powodzie: `write-step-result-forms` 2707-2737, `write-step-result-bad-reason` 2739-2748, `write-step-result-reason-default-on` 2863-2875, `step-reason-pairs` 2893-2934, `write-step-result-require-reason` 2956-2979, `write-step-result-require-reason-setting` 2981-2997, `write-step-result-bad-reason-required` 2999-3006, `write-step-result-not-selected` 3011-3033.
- `Get-HostText` 445 i `Get-StepAttempt` 2847 zbierają każdą linię `Write-Host`, więc zobaczą też linię `PROBLEM:`.
- `Get-WiringRuleProblems` 4312 (mutacje); `$stopScopeFiles` 4923; przypadki zapisu i ramy 4949-5149; komentarz „make Write-StepResult throw” 4753; opis w nagłówku 79, 216-223.
- Wydruk końcowy 5484-5490 czyta bramka. Nie zmieniaj go.

`tools/live-run/plan.ps1` 170-203 (tylko do odczytu) -- wynik pozycji pochodzi z linii `STEP`; brak linii daje `could-not-run no-step-line`.

`tools/run-all-check-selftests.ps1` -- `-OutputDir <folder>` zostawia `<check>-<edycja>.out.txt`. To źródło porównania BUG-05.

## Tasks & Acceptance

**Execution:**
- [ ] `%TEMP%\mediastation-briefs\backlog-50-base\` -- przed pierwszą zmianą kodu uruchom raz `run-all-check-selftests.ps1 -OutputDir` i `check-checks-module.ps1 -NoDesktop` w obu edycjach; zachowaj wyjścia -- to baza porównania BUG-05.
- [ ] `tools/check-checks-module.ps1` -- zmień osiem przypadków z Code Map: przy `NOT-APPLICABLE` i `COULD-NOT-RUN` ze złym powodem oczekuj dokładnie jednej linii `STEP 1 FAIL`, jednej linii `PROBLEM:` z id i przyczyną i braku wyjątku; pozostałe odmowy sprawdzaj jak dziś; nazwy przypadków zostają -- BUG-01, BUG-05.
- [ ] `tools/check-checks-module.ps1` -- dodaj nowe przypadki z Design Notes i opisz je w nagłówku; popraw opis w linii 79 i komentarze, które mówią o rzucie (2861, 2890-2892, 4753) -- wiersze matrycy BUG-01 do BUG-04. Najpierw przypadki, potem moduł.
- [ ] `tools/MediaStation.Checks.psm1` -- dodaj dwie funkcje wewnętrzne: jedna dopisuje problem do listy zapisu w kształcie listy (tekst albo rekord), druga pisze jedną linię `PROBLEM:` i nie rzuca -- wspólne dla `Write-StepResult` i ramy.
- [ ] `tools/MediaStation.Checks.psm1` -- `Write-StepResult`: zły powód przy `NOT-APPLICABLE` i `COULD-NOT-RUN` daje `FAIL` w kolejności z Design Notes -- BUG-01.
- [ ] `tools/MediaStation.Checks.psm1` -- `Invoke-RunCleanup`: linia `PROBLEM:` na ścieżce bez handlera i w zapasie; brak drugiego wpisu, gdy handler zdążył dopisać -- BUG-02, BUG-03.
- [ ] `tools/MediaStation.Checks.psm1` -- `Save-StepResult`: usuń `Reasons[Id]` na początku każdego zapisu -- BUG-04. Popraw komentarze trzech funkcji i sekcji 2007-2016 oraz 2181-2187.
- [ ] `tools/check-netflix-pause.ps1`, `tools/check-netflix-playback.ps1`, `tools/check-netflix-screens.ps1` -- w akcjach ram zamień `$problems.Add(...)` na `Problem ...` z tym samym tekstem (linie z Code Map) -- BUG-02.
- [ ] `tools/check-netflix-dpad.ps1` -- w ramie 480-508 zamień `Add-ProblemRecord -Message` na `Problem` (akcje i handler) -- BUG-02.
- [ ] `tools/coverage-map.schema.md` -- linia 120: `Get-StepLineProblems` odrzuca złą parę, a `Write-StepResult` drukuje wtedy `FAIL` i komunikat -- opis zgodny z kodem.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- zamknij DW-497, DW-564 i DW-565: `status: done <data>` i linia `Update <data> (auto), Dev backlog-50, ran on <maszyna>: ...` z commitem, nazwami przypadków i odnośnikiem do backlog-50. W DW-564 zapisz, że `check-browserhost-cdp-reset` nie ma ramy -- BUG-06.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- dodaj `### DW-NEW-backlog-50-1: <tytuł>`, `severity: low`, `owner: backlog`: ramy w `check-browserhost-action`, `-adopt`, `-errors`, `-reload`, `-restart`, `check-foreground-report` i `check-native-tracer` dopisują problemy sprzątania wprost do listy, bez linii `PROBLEM:` -- te checki są poza listą ticketu. Sprawdź listę regułą AST z Design Notes.
- [ ] `_bmad-output/backlog/bug-modu-checkow-zy-albo-brakujacy-powod-daje-fail-a-sprzatanie-plan.md` -- zapisz każdą komendę z `## Verification` z kodem wyjścia i commitem oraz wynik porównania BUG-05.

**Acceptance Criteria:**
- BUG-01: WHEN funkcja `Write-RunSteps` albo jej odpowiednik podaje krokowi `NOT-APPLICABLE` albo `COULD-NOT-RUN` bez powodu lub ze złym powodem, the check shall wydrukować dokładnie jedną linię `STEP` dla każdego kroku z `$Steps`, a dla tego kroku `STEP <id> FAIL`.
- BUG-01: WHEN powód jest zły, the check shall wydrukować linię `PROBLEM:`, która nazywa krok, dawny wynik i przyczynę.
- BUG-02: WHEN akcja sprzątania rzuca w audio-tiles, moonlight-host, moonlight-return, netflix-pause, netflix-playback, netflix-screens albo netflix-dpad, the check shall mieć problem raz na liście i raz w logu dowodów. Dla `check-browserhost-cdp-reset` kryterium nie ma przedmiotu: check nie ma ramy.
- BUG-03: WHEN handler problemu dpad rzuca, the lista problemów shall mieć rekord z `step`, `message` i `abort`, a `Get-DpadVerdict` i `Get-DpadStepResults` shall przeczytać go bez błędu i dać `FAIL` tylko krokowi `cleanup`.
- BUG-04: WHEN krok jest zapisany drugi raz bez powodu, the zapis kroków shall nie mieć powodu tego kroku.
- BUG-05: WHEN wyjścia self-testów sprzed zmiany i po zmianie są porównane, the linie `STEP` i `CASE` sprzed zmiany shall być takie same, a liczba linii `CASE` shall nie spaść w żadnym checku i w żadnej edycji.
- BUG-06: WHEN ticket się kończy, the wpisy DW-497, DW-564 i DW-565 shall mieć `status: done` z datą i linię `Update` z dowodem i odnośnikiem do backlog-50.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

Decyzje planu, 2026-12-24 (auto):

**Problem złego powodu trafia też na listę zapisu.** Dziś rzut daje kod 1. Sama linia `STEP FAIL` dałaby `VERDICT PASS` i kod 0, bo checki liczą `$problems` po druku kroków. Dlatego `Write-StepResult` dopisuje problem do listy zapisu, gdy zapis istnieje. W dpad werdykt powstaje przed drukiem, więc tam wynik niesie tylko linia `STEP`; `Get-DpadStepResults` bierze każdy powód z tabel modułu, więc ten przypadek nie zachodzi dziś.

**Kolejność w `Write-StepResult`:** błędy, które dalej rzucają; księga; linia `STEP`; wpis na listę; linia `PROBLEM:`. Błąd listy albo logu nie może zabrać linii `STEP`. Zły powód rozpoznaj tak: wynik to dokładnie `NOT-APPLICABLE` albo `COULD-NOT-RUN`, są problemy pól, a `Get-StepFieldProblems -Id $Id -Result 'FAIL'` nie daje żadnego.

```text
STEP 2 FAIL
12:00:00.000   PROBLEM: step '2': NOT-APPLICABLE is written as FAIL: the result NOT-APPLICABLE needs a reason (...)
```

**Linia `PROBLEM:` powstaje w ramie, nie w checkach.** Moduł naprawia wszystkie ramy bez handlera w jednym miejscu, także poza listą DW-564. Druga droga (`-OnProblem { Problem }` w 6 checkach) powtarza ten sam kod 16 razy i nie chroni nowego checku. Format jest taki jak w `Save-Evidence` i w funkcjach `Problem`: `  PROBLEM: <tekst>`. Łamanie linii w tekście zamień na spację. Gdy `Note` rzuca, wypisz linię przez `Write-Host`. Problem, którego nikt nie przyjął (brak zapisu albo lista odmawia `Add`), dalej idzie w wyjątku ramy, jak dziś; rama nie pisze wtedy linii `PROBLEM:`.

**Kształt pozycji wynika z typu listy.** `List[object]` dostaje `[pscustomobject]@{ step; message; abort }`, każda inna lista tekst. Krok to `cleanup` w ramie i id kroku w `Write-StepResult`. Nowy parametr `New-StepRecord` nie jest potrzebny: jeden check ma listę rekordów, a własny blok checku mógłby rzucić tak samo jak handler.

**Brak drugiego wpisu.** Rama bierze `.Count` listy zapisu przed handlerem. Gdy handler rzucił, a lista urosła, rama pisze tylko linię `PROBLEM:`.

**Nowe przypadki** (każdy czerwony na starym module albo na starych checkach; `cleanup-problem-wiring-rule` sprawdza samą regułę, więc może być tam zielony):
- `write-step-result-reason-fail` -- pięć kroków z jedną księgą: `PASS`, pusty powód, zła para, powód spoza listy, `PASS`; pięć dobrych linii, `Get-StepLineProblems` daje 0 problemów, trzy linie `PROBLEM:` z id i przyczyną, trzy wpisy na liście; powód z łamaniem linii daje jedną linię komunikatu; bez zapisu kroków linie są te same.
- `run-cleanup-problem-line` -- rama bez handlera; lista raz, konsola raz, `NoteFile` raz.
- `run-cleanup-handler-added` -- handler dopisuje i rzuca; lista ma problem raz.
- `run-cleanup-record-shape` -- `List[object]`, handler rzuca; rekord, `Get-DpadVerdict` i `Get-DpadStepResults` z prawdziwego `verdict.ps1` (dot-source w zakresie potomnym).
- `save-step-result-again` -- wiersze matrycy BUG-04.
- `cleanup-problem-wiring` -- reguła AST na ośmiu checkach z listy ticketu: w argumentach `Invoke-RunCleanup` nie ma `$problems.Add(...)` ani `Add-ProblemRecord`, a `-OnProblem`, gdy jest, woła `Problem`. Próg: 7 checków z ramą, 17 ram (16 bez handlera).
- `cleanup-problem-wiring-rule` -- mutacje przez `Get-WiringRuleProblems`: wpis wprost do listy w playback; `Add-ProblemRecord` w handlerze dpad.

Przypadki z zapisem kroków stoją za linią 4949, bo zapis jest stanem modułu. Po teście z `NoteFile` przywróć pusty `NoteFile`.

**Granica z `excluded`.** Pozycja mapy z polem `excluded` ocenia czystą linię `FAIL` jako `excluded`. Zły powód na takim kroku nie zaczerwieni pozycji, ale zostaje linia `PROBLEM:` i `VERDICT FAIL`. Zmiana `tools/live-run/plan.ps1` jest poza ticketem.

**Architektura.** AD-22 „Powód obowiązkowy” opisuje stan „`Write-StepResult` rzuca błąd przy pustym powodzie”. Reguła AD zostaje: powód jest obowiązkowy, a jego brak to błąd checku. Zdanie o stanie poprawia `bmad-agent-architect` poza tym buildem.

## Verification

Zapisz wynik komendy identyfikacji maszyny z `AGENTS.md`. Przed każdym przebiegiem testów sprawdź mutex `Local\MediaStation.Gate` i proces `run-gates.ps1` bez `-SelfTest`; gdy bramka biegnie, czekaj. Długie komendy uruchamiaj w tle.

**Commands:**
- `npm run contracts` w `web/` -- expected: kod 0.
- `dotnet build MediaStation.slnx` -- expected: kod 0, 0 błędów.
- `pwsh -NoProfile -File tools/run-all-check-selftests.ps1 -OutputDir <baza>` na kodzie sprzed zmiany -- expected: kod 0; wyjścia zachowane.
- `check-checks-module.ps1 -NoDesktop` z nowymi przypadkami na starym module i starych czterech checkach Netflix (kopia `tools/` w `%TEMP%`), w `powershell` i w `pwsh` -- expected: kod 1; `CASE FAIL` dla każdego nowego przypadku (wyjątek: `cleanup-problem-wiring-rule`) i dla ośmiu zmienionych. Brak `src/` w kopii daje dodatkową czerwień `check-browser-arguments-match-source`; zapisz ją osobno.
- `pwsh -NoProfile -File tools/run-all-check-selftests.ps1 -OutputDir <po zmianie>` -- expected: kod 0, `SELFTESTS PASS`, brak linii `CASE FAIL`.
- Porównanie linii `^(STEP|CASE) ` z obu folderów, plik po pliku -- expected: linie sprzed zmiany są takie same, liczba `CASE` nie spada.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- expected: kod 0, `All module cases passed.`, `CASE PASS` dla każdego nowego przypadku i dla `stop-reason-copies`; każda nazwa `CASE` z bazy jest nadal w wyjściu.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` -- expected: to samo.
- `tools/check-dpad-verdict.ps1` i `tools/check-dpad-login-step.ps1` w obu edycjach -- expected: kod 0 (czyste checki dpad; `run-all` ich nie uruchamia).
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- expected: 0 nieudanych, 0 pominiętych; całe wyjście do `%TEMP%\mediastation-briefs\backlog-50-dev-test-<k>.log`; nazwy czerwonych testów w planie.
- `git diff --stat ab4e416680da83eb3d2c84601c20e87a5d68b837` -- expected: tylko pliki z `## Tasks & Acceptance` i tylko zmienione linie (pliki są w CRLF).
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` -- gate not run: lead queues it.

**Live (not-applicable: live checks off):**
- `tools/check-netflix-playback.ps1 -Manual`; w czasie biegu drugi proces otwiera plik `apps.json.restore-bak` z `FileShare.None` i trzyma go do końca, więc rama nie może go przenieść: log ma jedną linię `PROBLEM: cleanup: ...`, lista przy `VERDICT FAIL` ma ten problem raz, `STEP cleanup FAIL`, inne kroki bez zmian, kod 1. Po biegu osoba przywraca `apps.json` z tej kopii (BUG-02).
- Pełny bieg siedmiu checków z ramą pod `tools/live-run.ps1`: linie `STEP` jak przed zmianą, gdy nie ma problemu sprzątania (BUG-05).

## Auto Run Result

Status: ready-for-dev

Etap planu backlog-50, maszyna ALDER (`B760 Pro RS/D4`), baza `ab4e416680da83eb3d2c84601c20e87a5d68b837`. Etap planu nie zmienił kodu i nie uruchomił testów. Komendy z `## Verification` uruchamia etap dev.
