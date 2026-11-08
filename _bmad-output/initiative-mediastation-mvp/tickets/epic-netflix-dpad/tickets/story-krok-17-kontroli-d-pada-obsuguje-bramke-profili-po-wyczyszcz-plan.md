---
title: 'Krok 17 kontroli D-pada obsługuje bramkę profili po wyczyszczeniu ciasteczek, a rejestrator klawiszy zapisuje modyfikatory i repeat'
type: 'chore'
ticket: '39'
created: '2026-11-08'
status: 'built'
baseline_revision: '3ffc0cad1cd8f045f49300815977669526291824'
route: 'full'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: ['oversized']
deferred:
  - summary: >-
      S3 planu odbioru UM760 przyjmuje kod 2 kontroli D-pada tylko z noGate albo promptGaps, a od 7.39 trzecim źródłem jest loginGap kroku 17.
    evidence: |-
      epic-netflix-dpad-um760-acceptance.md:84 ("exit 2 wyłącznie z `noGate` lub `promptGaps`"); Get-DpadVerdict -LoginGap w tools/check-netflix-dpad.ps1. Plan odbioru należy do sesji fp-acceptance (Notes epiki, 2026-11-07), więc poprawka idzie do przygotowania kolejnego odbioru (new-pass).
    location: >-
      _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md:84
    severity: low
  - summary: >-
      Krok 14 kontroli D-pada raz na kilka przebiegów daje problem watch-keys-paused-left (zatrzymany odtwarzacz nie przewija po ArrowLeft), bez wpisu DW.
    evidence: |-
      netflix-dpad-evidence-20261108-081957: jedyny problem `[14] watch-keys-paused-left: t is 3294.209, expected from 3273.209 to 3284.709`, keydown 3 dotarło do strony. Ten sam tekst w 20261031-223856, 20261031-233446, 20261106-013906, 20261106-015734. Krok 14 nietknięty przez 7.39; równolegle biegł Build 7.38 (obciążenie CPU), więc wpływ czasu niewykluczony. Decyzja o wpisie DW do Build leada.
    location: >-
      tools/check-netflix-dpad/steps-14-watch-keys.ps1
    severity: medium
---

<intent-contract>

## Intent

**Problem:** Krok 17 `tools/check-netflix-dpad.ps1` przerywa cały przebieg (`[17] run aborted: login: no pageScreen error within 25 s`), gdy po `Network.clearBrowserCookies` i `/browse` Netflix pokaże bramkę profili zamiast logowania (DW-113, retro R8/A20; 4 z 72 przebiegów, które doszły do kroku 17). Rejestrator klawiszy (`msKeys`) nie zapisuje modyfikatorów ani `repeat`, a rozbicie mówi `trusted`, choć `isTrusted` jest prawdziwe także dla CDP `Input.dispatchKeyEvent`, więc następne DW-126/DW-150 może zostać bez przyczyny (DW-153, retro R3/A21).

**Approach:** Podkrok logowania kroku 17 traktuje `pageScreen profiles` jak stan: jedno ponowienie wyczyszczenia i `/browse`; `error` → sprawdzenie logowania jak dziś; `profiles` drugi raz → luka z powodem (nowe `LoginGap` werdyktu, osobna linia, kod 2 bez problemów, jak `noGate`/`promptGaps`; decyzja epiki 2026-11-05); inny ekran → problem. Droga trafia do `measurements.jsonl` (rekord `login-path` i `summary.results.loginPath`). Rejestrator dopisuje do każdego wpisu `m` (modyfikatory) i `r` (`repeat`); rozbicie pokazuje je, a `isTrusted` podaje pod nazwą właściwości, nie jako dowód źródła.

## Boundaries & Constraints

**Always:** Przy ekranie logowania krok dowodzi tego co dziś: ring na `continue-button`, jeden ring (`Assert-Ring`), brak fokusu w polu, zrzut `ring-login.png`, `Assert-PageSilent -Step 'login'`. `limit` w podkroku logowania nadal daje `Stop-NotApplicable`. Każde wyczyszczenie ciasteczek przechodzi przez straż kopii profilu (`Split-Path -Leaf $profileDir` = `$AppId`). Luka nigdy nie ukrywa problemu (kod 1 wygrywa nad 2). Pliki `tools/` ASCII bez BOM, ≤ 600 linii, działają w Windows PowerShell 5.1 i pwsh 7. Komentarze, komunikaty i nazwy po angielsku.

**Never:** Bez zmian w produkcie (`src/`, `web/page/runtime`, `web/page/drivers/netflix/*.ts` poza `check-recorder.test.ts`), w kolejności kroków i w innych asercjach. Bez dodatkowych metod CDP (lista z opisu skryptu zostaje) i bez więcej niż jednego ponowienia. Nic na prawdziwym profilu `profiles\netflix`. Nie zamykać DW-126 ani DW-150. Bez wpisu w `$ExcludedSteps`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| error-at-once | 1. próba: `pageScreen error` | droga `error`, 1 wyczyszczenie, sprawdzenie logowania jak dziś, `loginGap` pusty | brak |
| profiles-then-error | 1. `profiles`, 2. `error` | droga `profiles-then-error`, 2 wyczyszczenia, sprawdzenie jak dziś | brak |
| profiles-twice | 1. `profiles`, 2. `profiles` | droga `gap`, bez przerwania, bez problemów, bez sprawdzenia ringu, `loginGap` = powód; werdykt kod 2, powód osobną linią | brak |
| other-screen | 1. próba: np. `browse` albo brak ekranu w `$ScreenSeconds` | droga `other`, problem `login: pageScreen [<names>] within <s> s, expected error or profiles`, bez sprawdzenia ringu | kod 1 |
| other-after-retry | 1. `profiles`, 2. inny/brak | droga `other`, ten sam problem z `login-retry` | kod 1 |
| limit | `limit` w którejś próbie | `Stop-NotApplicable` z dzisiejszym powodem | kod 2 (not applicable) |
| ring-wrong | `error`, ring na innym `data-uia` | problem jak dziś (`the ring is on X, expected continue-button`) | kod 1 |
| guard | `$profileDir` nie jest kopią | throw przed wyczyszczeniem | run aborted |
| keys-modifiers | wpisy z `m` i `r` | rozbicie `[ArrowRight x2; isTrusted 2; field 0; repeat 1; modifiers alt x1]` | brak |

</intent-contract>

## Code Map

- `tools/check-netflix-dpad/steps-16-17-home-restart.ps1:79-93` -- podkrok logowania kroku 17 do zastąpienia. Dziś: straż kopii, `Invoke-ProbeCommand Network.clearBrowserCookies`, `$screensBefore`, `Open-Address -Path '/browse' -Step 'login'`, `Wait-PageScreen ... -Name 'error'` (throw przy braku), ring 5 s, `Assert-Ring`, `continue-button`, `activeInField`, `Save-Evidence -Stage 'ring-login'`, `Assert-PageSilent -Step 'login'`, `Assert-Levels`. Nagłówek pliku (linie 1-10) opisuje krok 17; plik zawiera funkcje wołane tylko przez te kroki (tu dodać nowe). Pierwsza instrukcja pliku to straż przed uruchomieniem wprost; brak `return`/`exit` na najwyższym poziomie (`check-dpad-verdict.ps1` `split-files`).
- `tools/check-netflix-dpad/helpers.ps1` -- `Open-Address` (Assert-PageSilent `before-<Step>` przy rejestratorze, `Page.navigate`, `Wait-NewDocument`), `Get-ScreensSince`, `Get-Count`, `Wait-PageScreen:365-373` (wzór obsługi `limit` i rekordu `<Step>-screens`), `Assert-Ring`, `Confirm-Recorder`, `Get-State`. `Install-Recorder:251-258` (komentarz i JS `msKeys`: `{k,t,f}`), `Get-PageFacts:260-263` (`keys` = ostatnie `msKeydown` wpisów), `Get-KeysBreakdown:299-306`, `Assert-PageSilent:308-319` (rekord `page-keys`).
- `tools/check-netflix-dpad.ps1` -- `$script:noGate`:236, `$promptGaps`:241, `Stop-NotApplicable`:248, `Get-DpadVerdict`:274-338 (`$gaps` linia 320), wywołanie `$verdict =`:512 i rekord `summary`:513, opis kodów wyjścia w pomocy (linie 61-84; tam też lista samotestów). 554 linie, limit 600.
- `tools/check-dpad-verdict.ps1` -- przypadki `Get-DpadVerdict` (tablica `$cases` 290-355, wzór `gate-gap-only`, `prompt-gaps-each-on-its-own-line`), `Reset-Recording`:395-402 i `script-call`:461-476 ustawiają `$script:noGate`; dopisać `loginGap`.
- `tools/check-dpad-title-steps.ps1` -- wzór samotestu (Report, `-BreakCase`, `Get-FunctionText` z AST, zaślepki); przypadki `keys-breakdown`:131-135, `keys-mixed`:137-140 oczekują dosłownego tekstu rozbicia — do zaktualizowania i dopisania przypadku z `m`/`r`.
- `tools/check-self-test-stubs.psd1` -- lista samotestów i zaślepek nazw modułu; nowy samotest musi tu być z dokładnie tymi nazwami modułu, które definiuje (inaczej `single-source`/`self-test-stubs` w `check-checks-module.ps1`).
- `tools/MediaStation.Checks.psm1` -- `Wait-For`:77 (prawdziwy, można importować moduł jak `check-dpad-verdict.ps1:53`), `Note`, `Add-Jsonl`, `Save-Evidence` (zaślepiać tylko z wpisem w `.psd1`).
- `web/page/drivers/netflix/check-recorder.test.ts` -- czyta `Install-Recorder` i `Get-PageFacts` z `helpers.ps1` (`expressionOf`, wyrażenie w `-Expression "..."`, więc w JS bez cudzysłowów `"`); testy `toEqual` z `{k,t,f}` do rozszerzenia o `m`, `r`.
- `_bmad/custom/fp-orchestrator.toml:10` -- pozycja 3 `merge_checks` (lista plików wyzwalających i poleceń kontroli D-pada).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:992-999` (DW-113), `:1310-1316` (DW-153) -- zamknąć (`status: done` z linią `Update`); DW-126, DW-150 bez zmian statusu.

## Tasks & Acceptance

**Execution:**
- [x] `tools/check-netflix-dpad/steps-16-17-home-restart.ps1` -- dodać funkcje `Wait-LoginTry` (straż kopii, wyczyszczenie, `/browse`, czekanie do `$ScreenSeconds` na `error`/`profiles`/`limit`, rekord `<Step>-screens`, `limit` → `Stop-NotApplicable`, zwraca nazwy) i `Invoke-LoginStep -App -Window` (próba `login`, przy `profiles` próba `login-retry`; drogi z macierzy; przy `error` dzisiejsze sprawdzenie; przy luce `$script:loginGap` = powód z DW-113; przy innym ekranie `Problem`; rekord `login-path` z `path` i `screens` prób; zwraca drogę); podkrok wołający `Invoke-LoginStep`, `$summary['loginPath']`, potem `Assert-Levels`; nagłówek kroku 17 opisuje drogi -- DW-113.
- [x] `tools/check-netflix-dpad.ps1` -- `$script:loginGap = ''` obok `noGate`; `Get-DpadVerdict -LoginGap` (w `$gaps` po `PromptGaps`); wywołanie `$verdict =` i rekord `summary` z `loginGap`; pomoc: kod 2 także dla luki logowania kroku 17, nowy samotest na liście samotestów -- werdykt jak `noGate`.
- [x] `tools/check-netflix-dpad/helpers.ps1` -- `Install-Recorder`: wpis `msKeys` dostaje `m` (modyfikatory `ctrl`,`alt`,`shift`,`meta` z `e.ctrlKey` itd., złączone `+`, `''` bez nich) i `r` (`e.repeat===true`); komentarz nazywa `isTrusted` (prawdziwe też dla CDP `Input.dispatchKeyEvent`, więc nie jest dowodem źródła); `Get-KeysBreakdown`: `[<klucze>; isTrusted N; field N; repeat N; modifiers none|<m> xN, ...]`; rekord `page-keys` dostaje też `breakdown` -- DW-153.
- [x] `tools/check-dpad-login-step.ps1` (nowy) -- samotest kroku 17 bez Netflixa na wzór `check-dpad-title-steps.ps1`: z AST `Wait-LoginTry`, `Invoke-LoginStep` (plik kroku), `Assert-Ring` (helpers), `Stop-NotApplicable`, `Get-DpadVerdict`, `Find-StepExclusion`, `Test-StepCovered` (skrypt); moduł importowany dla `Wait-For`; zaślepki: `Note`, `Add-Jsonl`, `Save-Evidence` (moduł, wpis w `.psd1`) oraz `Problem`, `Invoke-ProbeCommand`, `Open-Address`, `Get-Count`, `Get-ScreensSince`, `Confirm-Recorder`, `Get-State`, `Assert-PageSilent`; krótki `$ScreenSeconds`; przypadek na każdy wiersz macierzy kroku 17, przypadki z drogą sprawdzają `login-path` i kod `Get-DpadVerdict` z `-LoginGap`; `-BreakCase`; kod 0 tylko przy wszystkich PASS.
- [x] `tools/check-self-test-stubs.psd1` -- wpis `'check-dpad-login-step.ps1' = @('Note', 'Add-Jsonl', 'Save-Evidence')` (dokładnie definiowane nazwy modułu).
- [x] `tools/check-dpad-verdict.ps1` -- przypadki `login-gap-on-its-own-line` (sam `LoginGap` → kod 2, powód jako osobny `reasons`), `login-gap-with-other-gaps` (kolejność `NoGate`, `PromptGaps`, `LoginGap`), `counted-wins-over-login-gap`; `Reset-Recording` i `script-call` ustawiają `$script:loginGap`.
- [x] `tools/check-dpad-title-steps.ps1` -- przypadki rozbicia z nowym formatem; nowy `keys-modifiers-repeat`; opis `.DESCRIPTION`.
- [x] `web/page/drivers/netflix/check-recorder.test.ts` -- `Key` z `m`, `r`; istniejące `toEqual` z `m: ''`, `r: false`; nowe testy: `altKey`, `ctrlKey+shiftKey`, `metaKey` dają `m`, `repeat: true` daje `r: true`, `keys` faktów niosą oba pola.
- [x] `_bmad/custom/fp-orchestrator.toml` -- pozycja 3: `tools/check-dpad-login-step.ps1` w liście wyzwalaczy i poleceń.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-113 i DW-153: linia `Update 2026-11-08 (story 7.39, ran on UM760): ...` i `status: done`; DW-126, DW-150 bez zmian.

**Acceptance Criteria:**
- Given drzewo po zmianie, when `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-dpad-login-step.ps1` (i to samo w pwsh 7), then każdy przypadek z macierzy kroku 17 drukuje PASS i kod 0; z `-BreakCase profiles-twice` kod 1.
- Given drzewo po zmianie, when idą wszystkie pozycje `merge_checks` z pliku na gałęzi (1 `dotnet test`; 2 `web/`; 3 trzy dotychczasowe samotesty D-pada i nowy, `npm run contracts` + `npm test` z `check-recorder.test.ts`; 4 `check-checks-module.ps1` i `check-run-entries.ps1` w 5.1 i 7), then każda kończy się kodem 0 (jedyny dopuszczalny czerwony test `dotnet test`: `Smoke_without_watch_fails_at_the_navigation_deadline_and_closes_the_browser`, DW-149).
- Given świeży `dotnet publish` z worktree na bieżącej maszynie, when idą 3 kolejne pełne przebiegi `tools/check-netflix-dpad.ps1`, then każdy kończy się kodem 0 albo kodem 2 wyłącznie z `noGate`, `promptGaps` lub luki logowania, bez `run aborted` w kroku 17, a plan ma ścieżkę dowodów i drogę kroku 17 (`login-path`) każdego; gdy bramka profili po wyczyszczeniu się nie pojawi, gałęzie `profiles-*` mają nie dotyczy z powodem, a dowodem jest samotest.
- Given przebieg, w którym strona zobaczy `keydown`, when `Assert-PageSilent` zgłasza problem, then problem i rekord `page-keys` pokazują `repeat` i modyfikatory, a słowo `trusted` nie pojawia się jako etykieta źródła.

## Implementation Notes

Maszyna: ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), 2026-11-08.

Co pokazują 4 dowody (przed zmianą, odczyt `measurements.jsonl` i `mediastation-2026-11-01.jsonl`/`-11-08.jsonl`):
- We wszystkich czterech (`20261101-072538`, `20261101-115628`, `20261108-025419`, `20261108-034228`) `restart-screen` = `browse`, więc sonda otwiera `/profiles` (Open-Gate, `pageScreen profiles`). Po `Network.clearBrowserCookies` i `/browse` przychodzą **dwa nowe dokumenty**: pierwszy z `pageHello` bez `pageScreen`, drugi 2,2–8 s później z `pageHello` i `pageScreen profiles` (np. `-025419`: 02:58:49.6 hello, 02:58:51.8 hello, 02:58:52.2 `profiles`; `-072538`: 07:34:16.0, 07:34:19.0, 07:34:19.4 `profiles`). `login-screens` = `["profiles"]`, potem throw po 25 s.
- Przebieg przechodzący (np. `20261108-033742`): po wyczyszczeniu jeden dokument (`03:42:11.5` hello) i po 10 s terminie strony nierozpoznanej `pageScreen error` (`03:42:21.6`).
- Wniosek (z logu, nie pomiar): pierwszy dokument to strona bez sesji, z której Netflix sam przekierował na bramkę profili przed 10-sekundowym terminem `error`, czyli sesja wróciła mimo wyczyszczenia ciasteczek. Licząc wszystkie 103 foldery dowodów: 65 `["error"]` po `browse`, 3 `["error"]` po `gate`, 4 `["profiles"]`, reszta bez kroku 17; 4 z 72 przebiegów, które doszły do logowania.

Dowody wykonania (2026-11-08, ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`):
- `tools/check-dpad-login-step.ps1`: 13 przypadków PASS, kod 0 w 5.1 i w pwsh 7; `-BreakCase profiles-twice` kod 1. Ponad macierz: `other-no-screen`, `limit-in-retry`, `first-name-decides`, `ring-missing`, `field-focus`. Po review dziennik `pageScreen` jest jedną listą na przypadek, z wcześniejszymi `browse` i `profiles`; mutacje `$before` (czytane po `Open-Address` albo równe 0) dają 12 i 11 FAIL. Mutacja kroku (luka → `other`, bez `Stop-NotApplicable` przy `limit`, inny etap zrzutu; potem plik przywrócony) dała 5 FAIL i kod 1.
- `tools/check-dpad-verdict.ps1` (nowe: `login-gap-on-its-own-line`, `login-gap-with-other-gaps`, `counted-wins-over-login-gap`, `script-call-login-gap`; `split-files` PASS, więc pliki są ASCII, ≤ 600 linii), `tools/check-watch-keys-prompt.ps1`, `tools/check-dpad-title-steps.ps1` (nowy `keys-modifiers-repeat`): kod 0 w 5.1 i 7.
- `tools/check-checks-module.ps1`, `tools/check-run-entries.ps1`: kod 0 w 5.1 i 7 (wpis `check-dpad-login-step.ps1` w `.psd1` przyjęty przez `self-test-stubs`).
- `web/`: `npm ci`, `npm run contracts`, `npm run typecheck`, `npm test` kod 0 (45 plików, 1735 testów; `check-recorder.test.ts` 9 testów, z czego 4 nowe).
- `dotnet test`: kod 0, 2711/2711 (DW-149 tym razem się nie pojawiło).
- `merge_checks` w `fp-orchestrator.toml`: 4 pozycje (tomllib).
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` z worktree, potem 5 pełnych przebiegów `tools/check-netflix-dpad.ps1` (5.1), każdy z `login-path` `{"path":"error","screens":{"login":["error"]}}` i `summary.results.loginPath` `error`, bez `run aborted`:
  1. `netflix-dpad-evidence-20261108-081501`: kod 0.
  2. `netflix-dpad-evidence-20261108-081957`: kod 1, jedyny problem `[14] watch-keys-paused-left: t is 3294.209, expected from 3273.209 to 3284.709`. Krok 14, poza zakresem 7.39: `ArrowLeft` dotarł do strony (`keydown` 3), a zatrzymany odtwarzacz nie przewinął (`controls` puste). Ten sam tekst problemu jest w `20261031-223856`, `20261031-233446`, `20261106-013906`, `20261106-015734`; nie ma dla niego wpisu DW (do decyzji Build leada).
  3. `netflix-dpad-evidence-20261108-082456`: kod 0.
  4. `netflix-dpad-evidence-20261108-083052`: kod 0.
  5. `netflix-dpad-evidence-20261108-083549`: kod 0.
  Przebiegi 3–5 to trzy kolejne z kodem 0. Bramka profili po wyczyszczeniu nie pojawiła się w żadnym, więc drogi `profiles-then-error` i `gap` na żywo nie dotyczą (zdarzają się w 4 z 72 przebiegów); ich dowodem jest samotest. Żaden przebieg nie dostał `page-keys`, więc rozbicie z `repeat` i modyfikatorami na żywo też nie dotyczy; dowodem są `check-recorder.test.ts` i `check-dpad-title-steps.ps1`.
- Uwagi do wykonania (auto, 2026-11-08): `status` DW-113 i DW-153 zapisany jako `done 2026-11-08`, jak w reszcie rejestru; komentarze i nazwy testów w `check-recorder.test.ts` przetłumaczone na angielski przy tej zmianie (plik mały, polityka języków); trzy przypadki samotestu ponad macierz (wyżej).

## Plan Change Log

## Review Triage Log

### 2026-11-08 — Review pass
- verdicts: 26 findings — high 0, medium 3, low 15, false 8, maybe-false 0
- findings:
  - `[low]` `[defer]` (blind 1) Plan odbioru `epic-netflix-dpad-um760-acceptance.md:84` (S3) przyjmuje kod 2 tylko z `noGate`/`promptGaps`, a `loginGap` to trzecie źródło — plan odbioru należy do sesji `fp-acceptance` (Notes epiki, 2026-11-07), więc poprawka idzie do przygotowania kolejnego odbioru (`new-pass`); w `deferred` i w Open handoffu.
  - `[low]` `[reject]` (blind 2) DW-113 zamknięty, choć przyczyna nieznana, a `gap` może zdarzać się za każdym razem — zamknięcie DW-113 zleca wprost ticket, a sygnał drogi (`login-path`, `summary.results.loginPath`, osobna linia `loginGap`) pokaże częstość `gap` i `profiles-then-error` w każdym przebiegu (A25).
  - `[false]` `[reject]` (blind 3) Powód `loginGap` odsyła do zamkniętego DW-113 — linia `Update` DW-113 opisuje właśnie drogę `gap` i jej powód, więc czytelnik trafia na wyjaśnienie, nie na „naprawione”.
  - `[low]` `[reject]` (blind 4) „3 kolejne przebiegi” policzone jako 3–5 bez zapisanej decyzji (auto) — poprawka to edycja planu tej budowy; decyzja zapisana w Auto Run Result i w handoffie.
  - `[medium]` `[defer]` (blind 5) Problem kroku 14 `watch-keys-paused-left` (przebieg 2, i 4 starsze foldery) bez wpisu DW — nie wynika z tej zmiany (krok 14 nietknięty); w `deferred` i w Open handoffu, decyzja o DW do Build leada.
  - `[low]` `[reject]` (blind 6) Problemy ringu po ponowieniu mają etykietę `login`, nie `login-retry` — rekord `login-path` nazywa drogę, więc próba jest rozróżnialna; zmiana etykiet zmieniłaby nazwy dowodów (`ring-login.png`) bez szkody w codziennej pracy.
  - `[low]` `[reject]` (blind 7) Samotest nie pokrywa `$summary['loginPath'] = ...`, pola `loginGap` w `summary` ani `Assert-Levels` po `other`/`gap` — to proste instrukcje najwyższego poziomu; `Invoke-LoginStep` na `other`/`gap` nie rzuca, a 5 żywych przebiegów ma `loginPath` i `loginGap` w `summary` (sprawdzone z dysku).
  - `[low]` `[patch]` (blind 8) Gałęzie „no ring within 5 s” i „the field … has focus” bez przypadku — dodane `ring-missing` i `field-focus` (kod 1, dosłowny problem).
  - `[low]` `[reject]` (blind 9) `error` przed przekierowaniem na bramkę w jednej próbie: ring czytany na bramce — zachowanie sprzed zmiany (dziś też odczyt ringu po `error`), wynik to głośny problem (ring nie na `continue-button`), nie fałszywe przejście; nie widziane w 72 przebiegach, poprawka dodaje gałąź.
  - `[low]` `[reject]` (blind 10) `Wait-LoginTry` powiela czekanie i powód `limit` z `Wait-PageScreen` — rozjazd tekstu nie grozi w codziennej pracy (samotest przypina tekst), a wspólny `-Names` zmieniałby helper używany przez inne kroki.
  - `[low]` `[reject]` (blind 11) Samotest odtwarza ręcznie obsługę `catch` skryptu — to dwie linie; prawdziwy `catch` sprawdza `check-dpad-verdict.ps1` (`record-abort-in-excluded-step`).
  - `[false]` `[reject]` (blind 12) Frontmatter `lenses_ran` przy pustym triage — krok review zapisuje `lenses_ran` przed triage; ten wpis jest triage.
  - `[low]` `[patch]` (blind 13) Zmienione linie pomocy `check-netflix-dpad.ps1` przekraczają szerokość bloku — przełamane bez zmiany treści (≤ 124 znaki w tym fragmencie).
  - `[low]` `[reject]` (edge 1) To samo co blind 9: `error`, potem bramka w tej samej próbie — jak blind 9.
  - `[low]` `[reject]` (edge 2) Spóźnione `pageScreen` dokumentu bramki z próby 1 policzone w próbie 2 — dokument bramki zgłosił już swój ekran (tym skończyła się próba 1), a między `$before` a `Page.navigate` mijają milisekundy; nie widziane, poprawka dodaje filtrowanie dokumentów.
  - `[false]` `[reject]` (edge 3) Ponowienie może przerwać przebieg przez `Wait-NewDocument` — „żadna droga nie przerywa” dotyczy dróg ekranu; brak nowego dokumentu przerywał też pierwszą próbę przed zmianą i nie jest drogą.
  - `[medium]` `[patch]` (verification-gap 1) Zaślepki `Get-Count`/`Get-ScreensSince` nie widzą `-Before`, więc zły `$before` w `Wait-LoginTry` dałby `gap` w każdym przebiegu przy zielonym samoteście — dziennik `pageScreen` jako jedna lista na przypadek z ziarnem `browse`, `profiles`; `Open-Address` dopisuje, `Get-Count` zwraca długość, `Get-ScreensSince` pomija `$Before`; mutacje (`$before` po `Open-Address`: 12 FAIL; `$before = 0`: 11 FAIL) dają kod 1.
  - `[medium]` `[patch]` (intent A) Testy kroku 17 na zaślepkach, bez rozdziału nazw między próbami — ta sama przyczyna co verification-gap 1, ta sama łatka; czas i prawdziwe `Open-Address` zostają na żywych przebiegach (Verify dopuszcza samotest dla gałęzi bramki).
  - `[false]` `[reject]` (intent B) Inny ekran nie przerywa już przebiegu, a `profiles` przed `error` w jednej próbie daje ponowienie — kod 1 przy innym ekranie zostaje (to, co ticket nazywa „nadal problemem”), a ponowienie kończy się sprawdzeniem logowania; brak złego wyniku.
  - `[low]` `[reject]` (intent C) Cztery drogi zamiast trzech, brak `login-path` przy `limit` — `other` to problem z intencji, a `limit` kończy przebieg jako nie dotyczy z rekordem `login-screens`/`login-retry-screens`.
  - `[false]` `[reject]` (intent D) `isTrusted` dla CDP nie jest testowane — ticket wymaga nazwania tego w planie i nieprzedstawiania jako dowodu, nie testu; jsdom nie daje zaufanych zdarzeń.
  - `[low]` `[reject]` (intent E) Rozbicie dalej liczy `isTrusted N` — etykieta to nazwa właściwości, komentarz mówi, że nie dowodzi źródła; licznik nadal odróżnia syntetyczne zdarzenia strony (`isTrusted` false), więc usunięcie straciłoby informację.
  - `[low]` `[reject]` (intent F) Powód `limit` w dwóch kopiach — jak blind 10.
  - `[false]` `[reject]` (intent G) Serializacja `loginGap` w `summary` nietestowana — to napis; 5 żywych `summary` ma `loginGap` (sprawdzone z dysku).
  - `[false]` `[reject]` (intent H) Przebiegi 1–3 nie spełniają „3 kolejnych” — przebiegi 3–5 to trzy kolejne z kodem 0; czerwony przebieg 2 wynika z kroku 14 poza zakresem (blind 5), a drogę kroku 17 ma każdy z pięciu.
  - `[false]` `[reject]` (intent I) DW-113 i DW-153 zamknięte bez żywego wystąpienia — ticket zamyka je wprost, a Verify dopuszcza samotest dla gałęzi bramki i `check-recorder.test.ts` dla rejestratora.

## Design Notes

Luka logowania to trzecie źródło kodu 2 obok `noGate` i `promptGaps`, więc idzie tą samą drogą: parametr `-LoginGap` w `Get-DpadVerdict`, dopisany do `$gaps` (osobna linia `not applicable:`), nie do `$promptGaps` (to kroku 15). Dzięki temu PASS-owy opis kroku 17 nie pojawia się przy luce (kod 2 nie drukuje linii PASS).

Drogi (`login-path.path`): `error`, `profiles-then-error`, `gap`, `other`. Decyzja na pierwszym `error` albo `profiles` w nazwach danej próby (drugi dokument w dowodach przyszedł przed terminem `error`, więc pierwsza z tych nazw rozstrzyga). Brak ekranu i inny ekran są tym samym problemem (`other`), a nie przerwaniem: krok 17 jest ostatni, a `Assert-Levels` ma się wykonać.

Rozbicie (przykład): `before-search: the page saw keydown x24 [ArrowRight x24; isTrusted 24; field 0; repeat 23; modifiers none]`; z modyfikatorem: `... modifiers alt x1]`. `m` jako jeden napis (`ctrl+shift`), żeby grupowanie w PowerShellu było proste.

## Verification

**Commands:**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-dpad-login-step.ps1`, to samo z `-BreakCase profiles-twice`, i `pwsh -NoProfile -File tools/check-dpad-login-step.ps1` -- expected: 0, 1, 0
- `tools/check-dpad-verdict.ps1`, `tools/check-watch-keys-prompt.ps1`, `tools/check-dpad-title-steps.ps1` (5.1) -- expected: 0
- `tools/check-checks-module.ps1`, `tools/check-run-entries.ps1` w 5.1 i 7 -- expected: 0
- w `web/`: `npm run contracts`, `npm run typecheck`, `npm test` -- expected: 0
- `dotnet test` -- expected: 0 (wyjątek DW-149 jak wyżej)
- `python -c "import tomllib; print(len(tomllib.load(open('_bmad/custom/fp-orchestrator.toml','rb'))['workflow']['merge_checks']))"` -- expected: 4
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`, potem 3× `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` -- expected: kod 0 albo 2 tylko z `noGate`/`promptGaps`/luki logowania; ścieżki dowodów i `login-path` w planie

## Auto Run Result

Status: built (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-08).

Podsumowanie: krok 17 `tools/check-netflix-dpad.ps1` nie przerywa już przebiegu przy bramce profili po wyczyszczeniu ciasteczek (DW-113). `Invoke-LoginStep` idzie jedną z dróg `error`, `profiles-then-error` (jedno ponowienie wyczyszczenia i `/browse`, potem sprawdzenie logowania jak dotąd), `gap` (drugi `profiles`: `loginGap` z powodem, osobna linia werdyktu, kod 2 bez problemów, jak `noGate`/`promptGaps`) albo `other` (inny ekran lub brak: problem); droga trafia do rekordu `login-path` i `summary.results.loginPath`, `loginGap` do `summary`. Rejestrator klawiszy zapisuje w każdym wpisie `msKeys` modyfikatory (`m`) i `repeat` (`r`), a rozbicie w problemie i rekordzie `page-keys` je pokazuje i nazywa `isTrusted` po nazwie właściwości, bo CDP `Input.dispatchKeyEvent` też ją ustawia (DW-153). Produkt, kolejność kroków i pozostałe asercje bez zmian. DW-113 i DW-153 `done`, DW-126 i DW-150 otwarte.

Pliki:
- `tools/check-netflix-dpad/steps-16-17-home-restart.ps1` — `Wait-LoginTry`, `Invoke-LoginStep`, opis dróg w nagłówku, `$summary['loginPath']`.
- `tools/check-netflix-dpad.ps1` — `$script:loginGap`, `Get-DpadVerdict -LoginGap`, `loginGap` w `summary`, pomoc (kod 2, nowy samotest).
- `tools/check-netflix-dpad/helpers.ps1` — `m` i `r` w `Install-Recorder`, nowe rozbicie w `Get-KeysBreakdown`, `breakdown` w rekordzie `page-keys`.
- `tools/check-dpad-login-step.ps1` — nowy samotest kroku 17 (13 przypadków, kumulatywny dziennik `pageScreen`).
- `tools/check-self-test-stubs.psd1` — wpis nowego samotestu (`Note`, `Add-Jsonl`, `Save-Evidence`).
- `tools/check-dpad-verdict.ps1` — przypadki luki logowania i `script-call-login-gap`.
- `tools/check-dpad-title-steps.ps1` — nowy format rozbicia, `keys-modifiers-repeat`.
- `web/page/drivers/netflix/check-recorder.test.ts` — pola `m`, `r`, 4 nowe testy (komentarze po angielsku).
- `_bmad/custom/fp-orchestrator.toml` — nowy samotest w pozycji 3 `merge_checks`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` — DW-113, DW-153: `Update` i `status: done 2026-11-08`.

Review: 4 soczewki, 26 zgłoszeń (high 0, medium 3, low 15, false 8). Łatki: 3 wpisy — kumulatywny dziennik `pageScreen` w samoteście (medium; verification-gap 1 z intent A), przypadki `ring-missing` i `field-focus` (low; blind 8), przełamanie pomocy (low; blind 13). Odroczone (frontmatter `deferred`): S3 planu odbioru bez `loginGap` (blind 1), problem kroku 14 `watch-keys-paused-left` bez DW (blind 5). Odrzucone z powodami w Review Triage Log: blind 2, 3, 4, 6, 7, 9, 10, 11, 12; edge 1, 2, 3; intent B–I.

followup_review_recommended: false (spatchowano 0 high, 1 medium, 2 low).

Decyzje (2026-11-08 (auto)): (1) „3 kolejne przebiegi” z `verify` spełniają przebiegi 3–5 (`-082456`, `-083052`, `-083549`, kod 0); przebieg 2 (`-081957`) padł kodem 1 wyłącznie w kroku 14, którego ten wpis nie dotyka, a drogę kroku 17 (`error`) i brak `run aborted` ma każdy z pięciu. (2) Inny ekran i brak ekranu w podkroku logowania to problem (kod 1) bez przerwania, żeby `Assert-Levels` się wykonało. (3) `isTrusted` zostaje w rozbiciu jako licznik pod nazwą właściwości. (4) Komentarze `check-recorder.test.ts` przetłumaczone na angielski przy tej zmianie (polityka języków).

Weryfikacja (po łatkach, UM760): `check-dpad-login-step.ps1` 13 PASS kod 0 w 5.1 i 7, `-BreakCase profiles-twice` kod 1, mutacje `$before` kod 1; `check-dpad-verdict.ps1` 57 PASS, `check-watch-keys-prompt.ps1` 7, `check-dpad-title-steps.ps1` 12, `check-checks-module.ps1` 44, `check-run-entries.ps1` 24 — każdy kod 0 w 5.1 i 7; `web/`: `npm ci`, `npm run contracts`, `npm run typecheck`, `npm test` kod 0 (45 plików, 1735 testów); `dotnet test` 2711/2711 kod 0 (DW-149 nie wystąpił, nic nie wyłączone); TOML 4 pozycje `merge_checks`. Żywe przebiegi (publish z worktree, przed łatkami review, które dotknęły tylko samotestu i pomocy skryptu): `netflix-dpad-evidence-20261108-081501` kod 0, `-081957` kod 1 (krok 14), `-082456` 0, `-083052` 0, `-083549` 0; w każdym `login-path` = `error`, `screens.login` = `["error"]`. Gałęzie `profiles-then-error` i `gap` na żywo nie dotyczą (bramka po wyczyszczeniu nie przyszła; 4 z 72 przebiegów w historii), dowodem samotest; rozbicie z `m`/`r` na żywo nie dotyczy (brak `page-keys`), dowodem `check-recorder.test.ts` i `check-dpad-title-steps.ps1`. Obraz nie gasł; równolegle biegł Build 7.38 (obciążenie CPU).

Ryzyka resztkowe: drogi `profiles-*` nie przeszły na żywo; przy bramce, która trwale wraca po wyczyszczeniu, każdy taki przebieg da `gap` (kod 2) i krok nie sprawdzi ringu logowania — sygnałem jest `login-path`. Kolejność `error`, a potem przekierowanie na bramkę w jednej próbie dałaby problem ringu (jak przed zmianą). Problem kroku 14 (`deferred`) może trafić do S3 kolejnego odbioru.
