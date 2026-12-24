---
title: 'Noc sondy: ukryte okno konsoli, ponowiony alarm i config z BOM'
type: bugfix
ticket: '58'
created: '2026-12-24'
status: built
baseline_revision: '2ff652194379e72c0cdc660046d2efd198ba112c'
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
      DW-NEW-backlog-58-1: alarm nocy z niepokazanym toastem ginie, gdy następny bieg jest już w innej nocy.
    evidence: |-
      writeSummary czyta tylko ostatnią noc listy, a zadanie sondy biegnie raz na noc.
    location: >-
      tools/drift-probe-summary.mjs (writeSummary)
    severity: medium
  - summary: >-
      DW-NEW-backlog-58-2: przy Windows Terminal jako domyślnym terminalu -WindowStyle Hidden może nie ukryć okna zadania sondy.
    evidence: |-
      Otwarte zgłoszenie microsoft/terminal#12464; na ALDER domyślnym terminalem jest Windows Terminal. Rozstrzyga obserwacja biegu zadania po -Register.
    location: >-
      tools/register-drift-probe-task.ps1 (Get-DriftProbeActionArguments)
    severity: medium (unverified)
  - summary: >-
      Skrypt rejestrujący nie porównuje zarejestrowanego zadania z definicją, więc starej akcji bez -WindowStyle Hidden sam nie zgłosi (już DW-557).
    evidence: |-
      Get-DriftProbeTaskProblems sprawdza tylko obiekt zbudowany w pamięci.
    location: >-
      tools/register-drift-probe-task.ps1
    severity: low
  - summary: >-
      Plan odbioru epic-nocna-sonda-dryfu nadal mówi, że niepokazany toast nie wraca (linie 29 i 240).
    evidence: |-
      Po backlog-58 toast wraca przy następnym summary dla tej samej nocy; plan odbioru nie jest plikiem tego ticketu.
    location: >-
      _bmad-output/initiative-headless-tests/tickets/epic-nocna-sonda-dryfu/epic-nocna-sonda-dryfu-alder-acceptance.md:29
    severity: low
---

<intent-contract>

## Intent

**Traces:** BUG-01, BUG-02, BUG-03, BUG-04, BUG-05, BUG-06, BUG-07 (`covers`, `okrs` i `invariants` ticketa są puste)

**Problem:** Zadanie `MediaStation-DriftProbe` otwiera okno konsoli na pulpicie (DW-558). Alarm, którego toast się nie pokazał, nie wraca przy następnym wywołaniu dla tej samej nocy (DW-571). Config z BOM daje `bad-config` i zużywa jedyny pomiar (DW-568).

**Approach:** Akcja zadania dostaje `-WindowStyle Hidden`. `last-alert.txt` ma drugą linię, dopóki toast się nie pokazał, więc porównanie z tekstem alarmu daje wtedy nowe wywołanie sinka. `readMeasureConfig` zdejmuje BOM przed `JSON.parse`.

## Boundaries & Constraints

**Always:**
- Argumenty akcji to dokładnie: `-NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -File "<główny checkout>\tools\live-run.ps1" -Trigger probe`. Program, katalog roboczy, harmonogram, konto, limity i wyzwalacz zostają.
- Alarm jest pokazany tylko przy wyniku toastu `shown` albo `file`. Sink, który nic nie zwraca, dalej liczy się jako `shown`.
- Po pokazanym alarmie `last-alert.txt` to dokładnie `<tekst>\n`, jak dziś. Katalog wyjścia ma dalej tylko `summary.json` i `last-alert.txt`.
- Kod wyjścia CLI i zbiory wartości `alert` (`new`, `same`, `none`) i `toast` zostają.
- Żaden test nie rejestruje zadania i nie pokazuje toastu: testy podają własny `sink` albo `MS_DRIFT_PROBE_TOAST_FILE`.
- Pliki `tools/*` mają w worktree CRLF, a `deferred-work.md` ma LF. Po każdej edycji uruchom `git diff --stat` i sprawdź, że zmieniły się tylko twoje linie.

**Never:**
- `-Register`, `-Unregister`, `conhost --headless`, odczyt zarejestrowanego zadania po `-Register` (DW-557).
- Zmiana `tools/live-run.ps1`, `tools/live-run/*`, reguły `measure.done`, treści toastu (`TOAST_SCRIPT`), `alertText`, `tools/drift-probe.config.json`.
- Zmiana tekstu architektury (AD-23 poprawia Winston po scaleniu), UX, `AGENTS.md`, `_bmad/custom`, skilli `fp-*`, planu odbioru epiki.
- Alarm wcześniejszej nocy, gdy ostatnia noc listy jest inna (test `R6-A2` zostaje).
- Żywy check, aplikacja, Edge z oknem, konto Netflix. Pełna bramka w sesji Dev bez polecenia Ticket Leada.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| BUG-01 | Argumenty akcji | definicja dla `C:\r` | dokładny tekst z „Always” | — |
| BUG-01 | Pomoc skryptu | tekst `tools/register-drift-probe-task.ps1` | ma `powershell.exe ` i argumenty dla `<main checkout>` | — |
| BUG-02 | Stara definicja | definicja bez ` -WindowStyle Hidden` | `Get-DriftProbeTaskProblems` daje problem `Action.Arguments: ...` | — |
| BUG-03, BUG-05 | Toast się nie pokazał | sink zwraca `failed` albo `no-desktop`, albo rzuca | `alert: new`, `toast` = wynik (`failed` przy wyjątku); `last-alert.txt` = `<tekst>\n<linia stanu>\n`; następne wywołanie dla tej nocy: sink biegnie, `alert: new` | wyjątek sinka nie zmienia kodu 0 |
| BUG-03 | Ponowienie się udało | po wierszu wyżej sink daje `shown` | plik = `<tekst>\n`; trzecie wywołanie: `alert: same`, `toast: none`, bez sinka | — |
| BUG-03 | Proces ginie w czasie toastu | sink czyta `last-alert.txt` w czasie wywołania | plik ma już tekst i linię stanu | następne wywołanie ponawia |
| BUG-04 | Toast pokazany | `shown` (też `undefined`) albo `file` | drugie wywołanie: `alert: same`, `toast: none`, bez sinka, plik i `mtime` bez zmian | — |
| BUG-04 | Plik sprzed zmiany | `last-alert.txt` = `<tekst>\n` | `alert: same`, bez sinka | — |
| BUG-06 | Config z BOM | poprawny config z bajtami `EF BB BF` na początku | ten sam obiekt co bez BOM; `checkMeasureConfig` daje `null` | — |
| BUG-06 | Zły JSON z BOM (ujemny) | BOM i `{ not json` | `readMeasureConfig` rzuca, jak dziś | `measureRun` daje `bad-config` |

</intent-contract>

## Code Map

Stan na `2565ed1df8f21c43eb4a7af5f54b25dce4d98117`. Numery linii są z tego commitu.

- `tools/register-drift-probe-task.ps1:279-282` -- `Get-DriftProbeActionArguments`: jedyne źródło argumentów. Używa go budowa definicji (`:298`) i sprawdzenie (`:335-336`, porównanie dokładne `-cne`). Jedna zmiana naprawia więc oba miejsca i wykrywa starą definicję. `:10` -- argumenty w pomocy.
- `tools/register-drift-probe-task.ps1:988-1029` -- `R4-T5`: tabela `$mutations` (wzór `argument-manual`, `:1009`), definicja `$good` dla `C:\r` (`:910`). `:1166` -- `$selfText`, tekst pliku. `:915-921` -- `r4-t1` pasuje także po zmianie.
- `tools/drift-probe-summary.mjs:267-303` -- `writeSummary`: zapis pliku `:294`, sink `:296-301`, porównanie `previous === text` `:293`. Komentarze: `:4`, `:15`, `:267-271`. `stripBom` (`:232`) nie jest eksportowane.
- `tools/drift-probe-summary.d.mts` -- komentarz przy `writeSummary` („calls the sink once for a new alert”); typy bez zmian.
- `tools/drift-probe-summary.test.mjs:255-331` -- `R6-A1` do `R6-A4`, pomocnik `alertSandbox`; `:353-383` `R6-A5` (`file`, drugie wywołanie `same`); `R4-F1` sprawdza, że katalog wyjścia ma dokładnie dwa pliki.
- `tools/drift-probe-capture.mjs:156-159` -- `readMeasureConfig(path)`; `:491-503` -- `measureRun` zmienia wyjątek w `bad-config`. Config z parametru `config` omija odczyt pliku, więc test BOM woła `readMeasureConfig(path)`.
- `tools/drift-probe-capture.test.mjs:873-879` -- `MEASURE_CONFIG`; `:999` -- `R11-N6`, miejsce na nowy test obok.
- `tools/netflix-probe-common.mjs:218` -- wzór zdjęcia BOM: `.replace(/^\uFEFF/, '')`.
- `tools/live-run.ps1:5554-5607` -- przypadek `probe-summary-real-tool-writes-missed-and-alert`: prawdziwe narzędzie z `file`, drugie wywołanie `same`. Tylko do odczytu; musi zostać zielony.
- `tools/live-run/probe.ps1:345-371` -- czyta `alert` i `toast` do linii `SUMMARY`. Tylko do odczytu.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:6039-6048, 6072-6081, 6103-6112` -- DW-558, DW-568, DW-571, wszystkie `status: open`.

## Tasks & Acceptance

**Execution:**
- [x] `tools/register-drift-probe-task.ps1` -- w self-teście dodać trzy przypadki: `r4-t5-action-hides-the-console-window` (dokładny tekst argumentów `$good`, zapisany w całości), mutację `argument-no-window-style` (`.Replace(' -WindowStyle Hidden', '')`, wzorzec `Action\.Arguments`; nazwa `r4-t5-argument-no-window-style-is-a-problem`) i `r4-t5-help-names-the-action` (`$selfText` zawiera `powershell.exe ` + `Get-DriftProbeActionArguments -RepoRoot '<main checkout>'`, a te argumenty mają `-WindowStyle Hidden`) -- BUG-01, BUG-02.
- [x] `tools/drift-probe-summary.test.mjs` -- zmienić `R6-A4`: po `failed`, `no-desktop` i wyjątku następne wywołanie woła sink; dodać wiersze macierzy BUG-03, BUG-04, BUG-05 (też odczyt pliku w czasie sinka i plik sprzed zmiany). `R6-A3` ma dalej mówić o pokazanym alarmie: doprecyzować nazwę -- BUG-03, BUG-04, BUG-05.
- [x] `tools/drift-probe-capture.test.mjs` -- dodać test `R11-N6` dla pliku z BOM i ujemny ze złym JSON, w folderze tymczasowym -- BUG-06.
- [x] `_bmad-output/backlog/bug-noc-sondy-ukryte-okno-konsoli-ponowiony-alarm-i-config-z-bom-plan.md` -- uruchomić nowe testy na starej logice i zapisać nazwy czerwonych testów z powodem -- dowód z `Verification` ticketa.
- [x] `tools/register-drift-probe-task.ps1` -- dodać `-WindowStyle Hidden` w `Get-DriftProbeActionArguments` i w pomocy (`:10`), z jednym zdaniem o krótkim błysku okna przy starcie -- BUG-01, BUG-02.
- [x] `tools/drift-probe-summary.mjs` -- zmienić `writeSummary` według Design Notes i poprawić trzy komentarze -- BUG-03, BUG-04, BUG-05.
- [x] `tools/drift-probe-summary.d.mts` -- poprawić komentarz `writeSummary` (sink biegnie dla alarmu, którego toast się jeszcze nie pokazał) -- zgodność opisu z kodem.
- [x] `tools/drift-probe-capture.mjs` -- w `readMeasureConfig` dodać `.replace(/^\uFEFF/, '')` przed `JSON.parse` i zdanie w komentarzu -- BUG-06.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- w DW-558, DW-568 i DW-571 ustawić `status: done <data>` i dodać linię `Update <data> (auto), Dev (ticket backlog-58), ran on ALDER (...)` z commitem kodu, nazwami testów i ścieżką planu -- BUG-07.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- dodać na końcu `### DW-NEW-backlog-58-1: alarm nocy z niepokazanym toastem ginie, gdy następny bieg jest już w innej nocy`, `severity: medium`, `owner: backlog`, `status: open`, z dowodem z Design Notes; dodać tę samą pozycję z placeholderem do `deferred` w front matter planu -- granica reguły BUG-03.

**Acceptance Criteria:**
- BUG-01: WHEN `-SelfTest` reads the action of the definition, the script shall have `-WindowStyle Hidden` in the arguments, shall keep every other setting of the task, and its help shall give the same arguments.
- BUG-02: IF a task definition has no `-WindowStyle Hidden`, THEN `Get-DriftProbeTaskProblems` shall return a problem that names `Action.Arguments`.
- BUG-03: WHEN `summary` runs again for a night whose toast gave `failed`, `no-desktop` or an exception, the tool shall call the sink again.
- BUG-04: WHEN `summary` runs again for a night whose toast gave `shown` or `file`, the tool shall not call the sink and shall return `alert: same`.
- BUG-05: WHEN a run ends with a toast that was not shown, `last-alert.txt` shall hold the text of the alert.
- BUG-06: WHEN `readMeasureConfig` reads a valid config with a UTF-8 BOM, it shall return the same value as without the BOM.
- BUG-07: WHEN the ticket ends, DW-558, DW-568 and DW-571 shall each have `status: done` with a date and an `Update` line with evidence and `backlog-58`.
- WHEN the new tests run on the base logic, each test of the changed behavior shall be red on its own assertion, not on a load or parse error.
- WHEN `tools/register-drift-probe-task.ps1 -SelfTest` runs after the change, it shall pass in Windows PowerShell 5.1 and in PowerShell 7 with three cases more than on the base, and `Get-ScheduledTask` shall find no task `MediaStation-DriftProbe`, as before.

## Implementation Notes

- Sesja Dev, 2026-12-24, ALDER (`COMPUTERNAME` ALDER, płyta i model `B760 Pro RS/D4`). Commit kodu i testów: `aa16a686`.
- Kod zgodny z Design Notes: stała `TOAST_PENDING`, stan przed toastem, sam tekst po `shown` albo `file`. W `readMeasureConfig` jedno `.replace(/^\uFEFF/, '')`.
- `R6-A4` nie ma już starej asercji „następny bieg nie ponawia”. Odwrotną asercję mają testy `BUG-03` (dla `failed`, `no-desktop` i wyjątku), a nie sam `R6-A4`.
- Test „proces ginie w czasie toastu” uruchamia proces potomny, którego sink woła `process.exit(7)`; po śmierci procesu plik ma tekst i linię stanu.
- Czerwień testu BOM na starej logice to `SyntaxError` z `JSON.parse` w `readMeasureConfig` (sam defekt DW-568), nie błąd ładowania testu.
- Bramka innej sesji trzymała mutex `Local\MediaStation.Gate` dwa razy; testy czekały (sprawdzenie co 2 min) i biegły po zwolnieniu.

## Plan Change Log

## Review Triage Log

### 2026-12-24 — Review pass
- verdicts: 22 findings — high 0, medium 2, low 12, false 6, maybe-false 2
- findings:
  - `[maybe-false]` `[defer]` BH: `-WindowStyle Hidden` może nie ukryć okna, a DW-558 jest `done` — zgłoszenie microsoft/terminal#12464 otwarte, ALDER deleguje do Windows Terminal; rozstrzyga obserwacja biegu zadania po `-Register`. Waga „gdyby prawda”: medium. DW-NEW-backlog-58-2.
  - `[medium]` `[defer]` BH: ponowienie nie działa między nocami, a komentarz `:15` obiecuje więcej — `writeSummary` czyta tylko ostatnią noc; ticket ogranicza BUG-03 do tej samej nocy. DW-NEW-backlog-58-1; komentarz `:15` zawężony przy poprawkach.
  - `[low]` `[defer]` BH: linia stanu zostaje na stałe i brak testu między nocami — ta sama przyczyna co wyżej (tylko ostatnia noc); linia jest prawdziwa (toast się nie pokazał). DW-NEW-backlog-58-1.
  - `[low]` `[reject]` BH: drugi zapis `last-alert.txt` nie jest atomowy i nie ma testu błędu — ubicie procesu między obcięciem a zapisem jest mało realne, a pusty plik daje ponowienie i przywraca tekst; błąd zapisu daje `error internal` i jeden drugi toast. Naprawa (plik tymczasowy, `try`) to więcej niż prosta korekta.
  - `[low]` `[reject]` BH: zapisy planu nie zgadzają się z diffem — dotyczy tylko pliku planu, bez wady kodu; zapisy uzupełnia ta sesja (`deferred`, `## Verification`, Auto Run Result).
  - `[low]` `[patch]` BH: poprawka BOM obejmuje tylko UTF-8, a komentarz mówi ogólnie „Windows PowerShell 5.1 writes one” — UTF-16 jest poza BUG-06 (UTF-8 z BOM) i mało realny dla pliku w repo; komentarz doprecyzowany (`-Encoding UTF8`).
  - `[low]` `[defer]` BH: inne dokumenty opisują stare zachowanie (plan odbioru epiki, opis formatu w AD-23) — plan odbioru nie jest plikiem ticketu; AD-23 poprawia Winston (dopisane w linii `Update` DW-571).
  - `[false]` `[reject]` BH: nieznana wartość z sinka wyłącza ponowienie — żaden sink w kodzie nie zwraca innej wartości (`toastSink`: `shown`, `no-desktop`, `failed`; `fileSink`: `file`), a reguła `undefined` to `shown` jest sprzed zmiany i zostaje.
  - `[low]` `[patch]` ECH: pomoc skryptu twierdzi, że flaga ukrywa okno — zdanie przepisane: flaga prosi o ukrycie, a z Windows Terminal okno może zostać.
  - `[low]` `[reject]` ECH: błąd drugiego zapisu po pokazanym toaście daje `error internal` i drugi toast — rzadkie (blokada pliku), skutek to jeden toast więcej; naprawa dodaje gałąź.
  - `[low]` `[reject]` ECH: równoległe drugie `summary` w czasie toastu pokaże drugi toast — okno 30 s, biegi żywe wyklucza lock; naprawa wymaga śledzenia pid.
  - `[low]` `[reject]` ECH: config w UTF-16 dalej daje `bad-config` — poza BUG-06, mało realny dla pliku w repo; naprawa dodaje gałąź.
  - `[medium]` `[defer]` IA-a: DW-571 zamknięty na poziomie funkcji, a w harmonogramie nocnym alarm może zginąć — jak wyżej; DW-NEW-backlog-58-1.
  - `[maybe-false]` `[defer]` IA-b: test sprawdza tekst, nie okno — jak BH o Windows Terminal; DW-NEW-backlog-58-2.
  - `[low]` `[defer]` IA-c: stara zarejestrowana definicja nie jest zgłaszana przez skrypt — porównanie zarejestrowanego zadania to DW-557; zadanie nie jest zarejestrowane na ALDER.
  - `[low]` `[reject]` IA-d1: plik sprzed zmiany liczy się jak pokazany — zadanie nie było rejestrowane, więc takich plików z produkcji nie ma; naprawa wymaga dodatkowego stanu.
  - `[low]` `[reject]` IA-d2: proces ginie po pokazaniu toastu, a przed drugim zapisem, więc alarm wraca — wąskie okno, skutek to jeden toast więcej; kolejność „stan przed toastem” chroni ważniejszy przypadek.
  - `[false]` `[reject]` IA-d3: ponowiony alarm ma `alert: new` — ticket wymaga `same` tylko dla pokazanego alarmu; `new` znaczy „sink był wołany” i tak mówi opis.
  - `[false]` `[reject]` IA-e1: `drift-probe-summary.d.mts` poza listą plików — zmiana tylko komentarza, który inaczej byłby nieprawdziwy.
  - `[false]` `[reject]` IA-e2: nowy wpis DW nie był w intencji — to wymagany zapis odłożonej pracy, nie zmiana zachowania.
  - `[false]` `[reject]` IA-e3: AD-23 nadal mówi o braku ponowienia — intencja wyklucza tekst architektury.
  - `[false]` `[reject]` IA-f: brak zapisu pełnej bramki — brief każe nie biec bramki w sesji Dev; kolejkuje ją Lead.
- poprawki (2 wpisy `patch`, oba `low`): pomoc `tools/register-drift-probe-task.ps1` (flaga prosi o ukrycie; Windows Terminal), komentarz `readMeasureConfig` (`-Encoding UTF8`); przy okazji komentarz `:15` w `drift-probe-summary.mjs` mówi o tej samej nocy. Zmiany tylko w komentarzach.

## Design Notes

**Stan toastu w `last-alert.txt` (auto).** Plik dostaje najpierw tekst i linię stanu. Po `shown` albo `file` plik dostaje sam tekst. Porównanie `previous === text` zostaje bez zmian:

```js
const TOAST_PENDING = 'The toast was not shown yet.';
if (previous === text) return { ...result, alert: 'same' };
writeFileSync(alertPath, `${text}\n${TOAST_PENDING}\n`, 'utf8');
// ... the sink, as today ...
if (result.toast === 'shown' || result.toast === 'file') writeFileSync(alertPath, `${text}\n`, 'utf8');
```

- Kolejność „najpierw stan, potem toast” chroni alarm także wtedy, gdy proces ginie w czasie toastu. Skrypt biegu daje `summary` jedną minutę, a toast ma limit 30 s.
- Odrzucone: zapis pliku dopiero po toaście (łamie BUG-05); osobny plik znacznika (trzeci plik w katalogu wyjścia, czerwony `R4-F1`); stan w `summary.json` (zmienia jego schemat, a plik powstaje przed toastem).
- Ponowiony alarm ma `alert: new`: wartość mówi „sink był wołany”. Nowe słowo zmieniłoby typ i czytelnika w `tools/live-run/`, którego ticket nie zmienia.
- Drugi zapis jest poza `try` sinka. Błąd zapisu daje `error internal`, jak błąd pierwszego zapisu, a nie fałszywe `toast: failed`.

**BUG-02 (auto).** „Skrypt sprawdza definicję” to `Get-DriftProbeTaskProblems`. Skrypt czyta zadanie z Task Schedulera tylko przy `-Unregister` i w self-teście (stan przed i po), a nie porównuje go z definicją; to porównanie ma własny wpis DW-557. Na ALDER zadanie nie jest zarejestrowane (`Get-ScheduledTask`: nie znaleziono, 2026-12-24).

**BOM (auto).** Powtórzyć jedno wyrażenie z `netflix-probe-common.mjs:218`. Eksport `stripBom` z `drift-probe-summary.mjs` związałby przechwytywanie z innym narzędziem CLI dla jednej linii.

**Granica BUG-03 (nowy wpis DW).** Skrypt biegu woła `summary` raz po każdym biegu sondy, a zadanie biegnie raz na noc. Następne wywołanie z zadania widzi zwykle już następną noc jako ostatnią, a `writeSummary` patrzy tylko na ostatnią noc. Ponowienie działa więc przy drugim biegu albo ręcznym `summary` przed następną nocą. Ticket ogranicza regułę do „tej samej nocy”, więc zmiana nie wchodzi tutaj. Naprawa do decyzji: ponowić także alarm z linią stanu w `last-alert.txt`, gdy ostatnia noc jest inna.

## Verification

Maszyna planu: ALDER (`COMPUTERNAME` ALDER, płyta i model `B760 Pro RS/D4`). Sesja planu nie uruchomiła testów: trwała prawdziwa bramka (`run-gates.ps1 -Ref backlog-run2-base3`, pid 16132; DW-494). Fakty ticketa potwierdza odczyt kodu.

Przed testami sprawdź, czy nie biegnie prawdziwa bramka (mutex `Local\MediaStation.Gate`, proces `run-gates.ps1` bez `-SelfTest`), i czekaj na jej koniec. Potem uruchom `npm run contracts` w `web/` i `dotnet build MediaStation.slnx`. Zapisz przy każdej komendzie kod wyjścia i commit.

**Commands:**
- `node --test tools/drift-probe-summary.test.mjs tools/drift-probe-capture.test.mjs` -- expected: na starej logice czerwone nowe testy BUG-03, BUG-05 i BUG-06; po zmianie kod 0, zero `fail` i `skip`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/register-drift-probe-task.ps1 -SelfTest` -- expected: na starej logice `CASE FAIL` dla trzech nowych przypadków; po zmianie `SELFTEST PASS`, 3 przypadki więcej niż na bazie, kod 0.
- `pwsh -NoProfile -File tools/register-drift-probe-task.ps1 -SelfTest` -- expected: jak wyżej w PowerShell 7.
- `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` (w tle, limit 20 min) -- expected: `SELFTEST PASS`, kod 0; `probe-summary-real-tool-writes-missed-and-alert` zielony.
- `git diff --stat 2565ed1df8f21c43eb4a7af5f54b25dce4d98117` -- expected: tylko pliki z „Execution”, bez zmian całych plików przez końce linii.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` -- gate not run: lead queues it. Oczekiwane: `GATE PASS`, raz, w tle, limit co najmniej 45 min.

**Live (not-applicable: live checks off):**
- Pierwszy bieg zadania `MediaStation-DriftProbe` po `-Register` (krok użytkownika): okno konsoli znika po krótkim błysku i nie bierze pierwszego planu na czas biegu. `not-applicable`, powód `live checks off`.
- Prawdziwy toast po nocy z `drift` albo `error`, a po nieudanym toaście drugi toast przy następnym `summary` dla tej nocy. `not-applicable`, powód `live checks off`.
- `tools/live-run.ps1 -Trigger measure` z configiem z BOM: pozycja `measure` nie ma `bad-config`. `not-applicable`, powód `live checks off`.

**Wyniki (sesja Dev, 2026-12-24, ALDER).** Logi: `%TEMP%\mediastation-briefs\backlog-58-dev-test-<k>.log`. Przed każdym biegiem testów mutex `Local\MediaStation.Gate` był wolny. `dotnet test` i `npm test` nie biegły: plan ich nie wymaga, a ticket nie zmienia `src/`, `tests/` ani `web/`.

| Komenda | Commit | Kod wyjścia | Wynik |
|---|---|---|---|
| `npm run contracts` (w `web/`) | `aa16a686a4509d1931233a19dde31865aa7f38df` | 0 | typy wygenerowane |
| `dotnet build MediaStation.slnx` | `aa16a686a4509d1931233a19dde31865aa7f38df` | 0 | 0 błędów, 11 ostrzeżeń |
| `node --test ...summary.test.mjs ...capture.test.mjs`, stara logika (log 1) | testy `aa16a686a4509d1931233a19dde31865aa7f38df`, narzędzia z `2ff652194379e72c0cdc660046d2efd198ba112c` | 1 | 81 testów, 4 czerwone |
| `register-drift-probe-task.ps1 -SelfTest`, PowerShell 5.1, stara logika (log 2) | jak wyżej (w skrypcie tylko dwie stare linie) | 1 | `SELFTEST FAIL (3 of 131 cases)` |
| `node --test ...` (log 3) | `aa16a686a4509d1931233a19dde31865aa7f38df` | 0 | 81 pass, 0 fail, 0 skip |
| `register ... -SelfTest`, 5.1 (log 4) i 7 (log 5) | `aa16a686a4509d1931233a19dde31865aa7f38df` | 0, 0 | `SELFTEST PASS (131 cases)` w obu |
| `live-run.ps1 -SelfTest` (log 6) | `aa16a686a4509d1931233a19dde31865aa7f38df` | 0 | `SELFTEST PASS: 290 cases` |
| `node --test ...` po poprawkach przeglądu (log 7) | `ba68f8fbc2c9c5e76f00a761c746d4a5c837356c` | 0 | 81 pass, 0 fail, 0 skip |
| `register ... -SelfTest`, 5.1 (log 8) i 7 (log 9) | `ba68f8fbc2c9c5e76f00a761c746d4a5c837356c` | 0, 0 | `SELFTEST PASS (131 cases)` w obu |
| `live-run.ps1 -SelfTest` (log 10) | `ba68f8fbc2c9c5e76f00a761c746d4a5c837356c` | 0 | `SELFTEST PASS: 290 cases`, `probe-summary-real-tool-writes-missed-and-alert` PASS |
| `git diff --stat 2565ed1df8f21c43eb4a7af5f54b25dce4d98117` | `ba68f8fbc2c9c5e76f00a761c746d4a5c837356c` | 0 | 6 plików `tools/`, `deferred-work.md`, plan; bez zmian całych plików |
| `run-gates.ps1 -Ref <ref>` | — | — | gate not run: lead queues it |

Czerwone na starej logice (log 1): `R11-N6 (BUG-06): a valid config with a UTF-8 BOM reads as the same value as without the BOM` (`SyntaxError` z `JSON.parse`); `BUG-03, BUG-05: after failed, no-desktop or an exception ...` (brak linii stanu w pliku); `BUG-03: when the next run shows the toast ...` (`same`, `none` zamiast `new`, `shown`); `BUG-03: a process that ends during the toast ...` (brak linii stanu). Czerwone przypadki self-testu (log 2): `r4-t5-action-hides-the-console-window`, `r4-t5-argument-no-window-style-is-a-problem`, `r4-t5-help-names-the-action`. Testy `BUG-04` i ujemny test BOM są zielone przed i po: opisują zachowanie, które zostaje.

`Get-ScheduledTask MediaStation-DriftProbe` po self-testach: brak zadania.

## Auto Run Result

Status: built

**Zmiana.** Akcja zadania `MediaStation-DriftProbe` ma `-WindowStyle Hidden`. `writeSummary` trzyma drugą linię w `last-alert.txt`, dopóki toast nie da `shown` albo `file`, więc następne wywołanie dla tej samej nocy znów woła sink. `readMeasureConfig` zdejmuje BOM UTF-8.

**Pliki.**
- `tools/register-drift-probe-task.ps1` -- argument, pomoc i trzy przypadki self-testu.
- `tools/drift-probe-summary.mjs`, `.d.mts`, `.test.mjs` -- stan toastu, komentarze, testy `BUG-03` do `BUG-05`.
- `tools/drift-probe-capture.mjs`, `.test.mjs` -- zdjęcie BOM i dwa testy `R11-N6`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-558, DW-568, DW-571 `done`; nowe DW-NEW-backlog-58-1 i -2.

**Przegląd** (`thorough`, 4 soczewki, 22 znaleziska; verification-gap: brak luk). Poprawki: 2 wpisy `low` (pomoc skryptu nie obiecuje już ukrycia okna; komentarz o BOM). Odłożone: 4 pozycje w `deferred` (dwie medium z wpisami DW, dwie low). Odrzucone, z powodem przy każdym w `## Review Triage Log`: atomowość drugiego zapisu, zapisy planu, błąd drugiego zapisu, równoległe `summary`, UTF-16, plik sprzed zmiany, śmierć procesu po toaście, nieznana wartość sinka, `alert: new` przy ponowieniu, `.d.mts` poza listą, nowy wpis DW, tekst AD-23, brak zapisu bramki.

**Follow-up review:** `false`. Poprawki: high 0, medium 0, low 2; tylko komentarze.

**Ryzyka, które zostają.**
- DW-NEW-backlog-58-2: z Windows Terminal jako domyślnym terminalem (tak jest na ALDER) okno zadania może zostać widoczne. Nikt tego nie zaobserwował. Rozstrzyga pierwszy bieg zadania po `-Register`.
- DW-NEW-backlog-58-1: niepokazany alarm ginie, gdy następny bieg widzi już inną noc.
- Pełna bramka nie biegła (kolejkuje ją Lead). Punkty żywe: `not-applicable`, `live checks off`.
- AD-23 i plan odbioru `epic-nocna-sonda-dryfu` (linie 29 i 240) opisują jeszcze stare zachowanie alarmu.
