---
title: 'Powody od 6.22: no-content, foreground-refused i no-build w module, Get-StopReason i checkach'
type: feature
ticket: '23'
created: '2026-12-13'
status: built
baseline_revision: '242fe9d5121ec58a613750674b2066387f361aef'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran:
  - blind-hunter
  - edge-case-hunter
  - verification-gap
  - intent-alignment
review_loop_iteration: 0
followup_review_recommended: true
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: []
deferred:
  - summary: >-
      DW-NEW-6.23-1: reasons from gap texts (dpad 14 and 15, pause 9c2) and the no-hit branches of action and reload have no test on the real texts of their producers.
    evidence: |-
      Get-PartialStepReason and Get-BrowseTitleResult match free text; their cases use hand-typed samples, and action and reload have no -SelfTest. A reworded producer text turns NOT-APPLICABLE no-content into FAIL. Review found one real case (fractional seconds in the intro gap), fixed in this ticket.
    location: >-
      tools/check-netflix-dpad/verdict.ps1, tools/check-netflix-pause.ps1, tools/check-browserhost-action.ps1, tools/check-browserhost-reload.ps1
    severity: medium
---

<intent-contract>

## Intent

**Problem:** 6.22 włączyło powód obowiązkowy, ale część linii `STEP` ma powód „najbliższy”, który według AD-22 („Powody od 6.22”, 2026-12-13) znaczy coś innego: `no-profile` przy bramce z za małą liczbą kafelków, `busy` przy treści serwisu i przy faktach biegu (okno nie na wierzchu, minięty czas, brak trafienia), `lock` przy tekstach „(foreground lock)”, `not-selected` przy fakcie biegu (`check-foreground-report` krok 2). Brak builda, brak klienta Moonlight, brak Edge, drugi proces MediaStation i odmowa UAC dają `FAIL` każdego kroku. Kroki po zatrzymaniu `NOT-APPLICABLE` dostają `COULD-NOT-RUN` (DW-495, DW-496, DW-499).

**Approach:** Moduł dostaje trzy powody (`no-content`, `foreground-refused`, `no-build`), jedną tabelę „powód → wynik” i sprawdzenie pary w `Get-StepFieldProblems`. `Write-UnfinishedSteps` bierze wynik z tej tabeli, więc po stopie `NOT-APPLICABLE` następne kroki mają `NOT-APPLICABLE` z tym samym powodem. `Get-StopReason` i checki przechodzą na tabelę „tekst → wynik i powód” z Design Notes; fakt biegu bez przyczyny z listy to `FAIL`.

## Boundaries & Constraints

**Always:**
- Maszyna planu: ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Baza `242fe9d5` (`git merge-base --is-ancestor 242fe9d5 HEAD`: exit 0). 6.22 jest scalone na tej bazie.
- Tryb ścisły zostaje włączony domyślnie (`$script:StepReasonRequired = $true`); przypadek `step-reason-mode-default` zostaje bez zmiany.
- Jeden wynik na powód (AD-22): `COULD-NOT-RUN` mają `limit`, `no-session`, `no-profile`, `lock`, `busy`, `locked`, `user-returned`, `foreground-refused`, `no-build`; `NOT-APPLICABLE` mają `no-hardware:<rodzaj>`, `needs-person`, `not-selected`, `no-content`. Para spoza tabeli to błąd pola (`Write-StepResult` rzuca, `Get-StepLineProblems` zgłasza), niezależnie od trybu ścisłego.
- Check daje powód tylko z faktu, który sam odczytał. Fakt biegu bez przyczyny z listy (okno nie na wierzchu, minięty czas, brak trafienia akcji, brak zdarzenia, na które krok czeka) to `FAIL`. `not-selected` tylko z parametrów wywołania.
- Kod wyjścia i tekst `VERDICT` każdego checku bez zmian; zmieniają się tylko linie `STEP` (jak w 6.2, 6.3 i 6.22). Linia `STEP` inna niż `VERDICT` jest dozwolona (decyzja 6.2).
- Nazwy istniejących przypadków bez zmian (także gdy nazwa mówi „FAIL” albo „has no reason”, a oczekiwanie się zmienia: np. `no browser has no reason` w smoke, `no Edge has no reason` w supervise, `browserhost-action-could-not-run`); zmieniają się oczekiwania; nowe przypadki stoją obok, z nowymi nazwami.
- Kodowanie i końce linii bez zmian: pliki `tools/` mają w drzewie roboczym CRLF (`i/lf w/crlf`), tylko ASCII, bez BOM; `deferred-work.md` ma LF. Edycja narzędziem PowerShell albo skryptem; po każdej edycji `git diff --stat` (AGENTS.md, „Known pitfalls”).
- Komentarze, nagłówki i teksty w kodzie po angielsku, ASD-STE100; komentarze, które mówią o starych powodach (`busy` dla stanu treści, `lock` dla foreground lock, „no reason fits (Edge is not installed)”), poprawione w plikach, które zmieniasz.
- Testy nie startują aplikacji MediaStation, Edge z oknem ani niczego na koncie Netflix; nie piszą do prawdziwego `%LOCALAPPDATA%\MediaStation` (strażnik 5.10).
- `.NET`: tylko `dotnet test --filter "Category!=Desktop"` (w bramce); ticket nie zmienia kodu .NET.

**Never:**
- Bez `elevation-refused` (UAC to `needs-person`) i bez innych nowych powodów poza trzema. Lista `no-hardware:<rodzaj>` się nie zmienia (wzorzec przyjmuje `moonlight-client` i `edge`).
- Bez nowego kroku bramki; bez zmian w `tools/run-gates.ps1`, `tools/test-coverage-map.ps1` i pozycjach `tools/coverage-map.json` (pozycja `check-browserhost-cdp-reset#3` ma już `"needsPerson": true`).
- Nie zmieniaj tekstów `Stop-NotApplicable` / `Stop-CouldNotRun` (wiersze modułu i przypadki je czytają).
- Nie zamieniaj stopów, które dziś dają `FAIL` i nie są w tabeli Design Notes, na powód (np. `no progress-card on /browse, so no title starts`, `no card with a jbv on /browse`, `expected one MediaStation process, found 0`, `expected one connection`, `the elevated step wrote no result`): to Open.
- Nie naprawiaj DW-497 (wyjątek zamiast `FAIL` przy dynamicznym wyniku bez powodu) ani reszty DW-498: tylko Update.
- Bez żywego checku, aplikacji i konta (live checks off). Bez testów `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| nowy powód, dobra para | `Write-StepResult -Id 1 -Result NOT-APPLICABLE -Reason no-content`; `-Result COULD-NOT-RUN -Reason foreground-refused`; `-Result COULD-NOT-RUN -Reason no-build` | `STEP 1 NOT-APPLICABLE no-content` itd.; `Get-StepLineProblems` 0 problemów | — |
| zła para | `-Result COULD-NOT-RUN -Reason no-content`; `-Result NOT-APPLICABLE -Reason busy`; `-Result NOT-APPLICABLE -Reason no-build`; `-Result COULD-NOT-RUN -Reason no-hardware:edge` | wyjątek `Write-StepResult: the reason '<r>' goes with <wynik>, got <wynik>` (tekst dowolny, z nazwą powodu), nic nie drukuje; linia `STEP 1 COULD-NOT-RUN no-content` daje 1 problem w `Get-StepLineProblems`, także z trybem wyłączonym | wywołujący ma błąd |
| powód spoza listy | `-Reason elevation-refused` | wyjątek „not on the list” | — |
| wzorzec sprzętu | `-Result NOT-APPLICABLE -Reason no-hardware:moonlight-client`, `no-hardware:edge` | drukowane, 0 problemów | — |
| stop `NOT-APPLICABLE` | `Write-UnfinishedSteps -Steps a,b,c -InProgress '' -Reason no-content` | `STEP a NOT-APPLICABLE no-content` (każdy krok bez linii) | — |
| stop `COULD-NOT-RUN` | `Write-UnfinishedSteps -Steps a,b,c -InProgress b -Reason foreground-refused` | `STEP a COULD-NOT-RUN foreground-refused`, `STEP b FAIL`, `STEP c COULD-NOT-RUN foreground-refused` | — |
| `not-selected` po stopie | `Write-UnfinishedSteps ... -Reason not-selected` | wyjątek z prefiksem `Write-UnfinishedSteps:`, nic nie drukuje | `not-selected` drukuje wywołujący |
| tekst stopu | `Get-StopReason -Text '<tekst>'` | para z tabeli Design Notes | tekst spoza tabeli: `FAIL`, powód `''`, `Message` z tekstem |
| fakt biegu | okno nie na wierzchu (pause 9c2), minięty czas (pause 8), brak trafienia (action 3, reload 2/3, pause 7), brak cichego podniesienia shella (foreground-report 2) | `STEP <id> FAIL` | — |
| check bez builda | `-MediaStation <brak>.exe` | każdy krok własnego scenariusza `COULD-NOT-RUN no-build`; exit i `VERDICT` bez zmian | — |
| UAC odmówione | `Start-Elevated` rzuca w cdp-reset | kroki 3-6 `NOT-APPLICABLE needs-person`; exit 2, `VERDICT could not run: elevation refused ...` | — |

</intent-contract>

## Code Map

- `tools/MediaStation.Checks.psm1:1596-1605` -- nagłówek linii `STEP`, `$script:StepResults`, `$script:StepReasons` (9 powodów), `$script:StepReasonRequired = $true`. Dopisz `no-content`, `foreground-refused`, `no-build` na końcu `$script:StepReasons` (kolejność pozostałych bez zmian: przypadki i D4 czytają listę). Dodaj tabelę wyniku powodu (np. `$script:NotApplicableReasons = @('needs-person', 'not-selected', 'no-content')`; `no-hardware:<rodzaj>` też `NOT-APPLICABLE`; reszta listy `COULD-NOT-RUN`) i funkcję `Get-StepReasonResult -Reason` (zwraca `NOT-APPLICABLE`, `COULD-NOT-RUN` albo `''` dla powodu spoza listy). Nagłówek opisuje regułę „jeden wynik na powód”.
- `tools/MediaStation.Checks.psm1:1607-1625` -- `Get-StepFieldProblems`: po sprawdzeniu listy dopisz problem pary (wynik `NOT-APPLICABLE`/`COULD-NOT-RUN` inny niż `Get-StepReasonResult`), z nazwą powodu i obu wyników. Bez zależności od `-RequireReason`.
- `tools/MediaStation.Checks.psm1:1671-1707` -- `Get-StopReason`, 19 wierszy. Zmień 4 wiersze 6.22 (`:1697-1700`) i dopisz nowe (Design Notes, „Wiersze Get-StopReason”). Komentarz `:1678-1679` na nowe powody.
- `tools/MediaStation.Checks.psm1:1709-1732` -- `Write-UnfinishedSteps`: kroki bez linii poza `-InProgress` dostają `Get-StepReasonResult $Reason` z `$Reason` (bez powodu `FAIL`, jak dziś); walidacja na tej parze; `not-selected` odrzucony. `-InProgress` dalej `FAIL`.
- `tools/MediaStation.Checks.psm1:1806` -- `Export-ModuleMember`: dopisz `Get-StepReasonResult`.
- `tools/check-checks-module.ps1` -- `:1651` `$listedReasons` w przypadku `write-step-result-forms` (pętla drukuje każdy powód z oboma wynikami: po zmianie dobry wynik drukuje, zły rzuca; dopisz trzy powody i `no-hardware:moonlight-client`, `no-hardware:edge`); `:1818-1833` `write-step-result-require-reason` (`limit` z `NOT-APPLICABLE` i `no-hardware:hdcp` z `COULD-NOT-RUN` to teraz złe pary: oczekiwania według tabeli); `:1856` `write-step-result-bad-reason-required` (`COULD-NOT-RUN` z trybem wyłączonym: zła para dalej rzuca); `:1862-1881` `write-step-result-not-selected` (`COULD-NOT-RUN not-selected` rzuca); `:1883-1924` `get-stop-reason-table` (wiersze `:1900-1907` na nowe pary, nowe teksty, licznik `:1918` = nowa liczba tekstów, ujemne `:1920` zostają i dostają nowe, np. `MediaStation.exe was found`, `expected one MediaStation process, found 0.`, `expected one MediaStation process, found 1.`); `:1926-1968` `write-unfinished-steps` (nowe oczekiwania dla powodu `NOT-APPLICABLE`); `:2670-2694` `Get-NoExeProblems` (`:2678` oczekuje `STEP <id> COULD-NOT-RUN no-build`, komentarz `:2671`); `:2699-2753` reguła D4 `step-wiring` (reguła 4 przyjmuje też `no-hardware:<rodzaj>`, bo hotfix-driver dostaje `-StepReason 'no-hardware:edge'`); `:2854-2885` `busy-stop-wiring` (wzór: nowa reguła obok, Tasks); `:2903-2978` przypadki playback (`:2956` `no episode and no film` → `NOT-APPLICABLE no-content`; `:2961` `the gate has too few tiles` → krok 1 i reszta `NOT-APPLICABLE no-content`); `:2983-3048` `stop-reason-copies` (R2 czyta wiersze `Prefix`; nowe wiersze `Prefix` nie mogą mieć kopii `.StartsWith('<stała z prefiksem>')` w checkach; dziś brak takich wywołań dla `MediaStation.exe`, `msedge`, `Moonlight`, `Edge is not installed`, `elevation refused`); `:1772` komentarz mówi, że tryb jest „off by default”: popraw.
- `tools/check-netflix-pause.ps1:901-952` -- `Write-RunSteps`: `:924` daje każdemu `NOT-APPLICABLE` z `-Results` powód `busy`. Zmień na wartość z wyniku części (np. `-Results` niesie `NOT-APPLICABLE:no-content` albo osobny słownik powodów; postać wybiera dev, AST strażnika L0 wymaga stałego `-Id` w każdym `Write-StepResult`). Części: 5b `:2696` (powód z `barHomeStep.reason`: przycisk pominięcia/następnego odcinka `:2634` → `no-content`; wideo nie gra `:2635` i brak paska z pierścieniem `:2642` → `FAIL`), 7 `:2781` → `FAIL`, 8 `:2819` → `FAIL`, 8b `:2863` → `FAIL`, 9c2 `:3193` (luki `Get-BrowseTitleGaps` `:641-655` i `:3185`; reguła w Design Notes). Przypadki `:1588-1606` (`reason: no title with room is busy`, `reason: a skip button is busy`, `steps: the parts that did not run`, `steps: a stop with a text of a content state`, `steps: a way back in finally that missed`), wiring `:1631-1644` (licznik `-StepReason`: po `no-build` zmień liczby). Stop `MediaStation.exe not found` `:2375` → `-StepReason 'no-build'`.
- `tools/check-netflix-playback.ps1:195-207, 380, 644, 721, 798-799` -- `Write-RunSteps` (powód części), brak epizodu `:798` i filmu `:799` → `no-content`; stop `:644` → `no-build`; `:721` (`no progress-card`) bez zmian (`FAIL`). Brak `-SelfTest`; przypadki w `check-checks-module.ps1:2903-2978`.
- `tools/check-netflix-screens.ps1:499-514, 660, 749, 868, 606` -- krok 1 bez bramki (`:745`, `:749`) → `NOT-APPLICABLE no-content`; krok 6 bez karty postępu `:868` → `no-content`; stop `:660` → `no-build`; przypadek `:606`.
- `tools/check-netflix-dpad/verdict.ps1:~184-189` -- powody kroków: 2 `NoGate` (`steps-01-02-start-gate.ps1:69`) → `no-content`; 14 (`steps-14-watch-keys.ps1:236` brak karty postępu, `:476` przycisk R5) → `no-content`; 15 luki (`steps-15-episode-prompts.ps1:158, 174, 202, 255` → `no-content`; `:175` brak API odtwarzacza, `:203` nieznany czas trwania → `FAIL`; mieszane → `FAIL`); 15 bez `-EpisodePrompts` → `not-selected` bez zmian; 17 `LoginGap` (`steps-16-17-home-restart.ps1:66`) → `FAIL` (Design Notes). `tools/check-netflix-dpad.ps1:300-320` `Write-DpadSteps` (stop `the gate has 1 tile` w `steps-01-02-start-gate.ps1:98` → `no-content`, kroki po nim przez `Write-UnfinishedSteps`), stop `:385` → `no-build`. Przypadki `tools/check-dpad-verdict.ps1:420-425` (`steps: no gate`, brak karty, luka 15, luka logowania), `:701-709`, `:748-759` `stop-step-reasons` (17 wywołań: liczby zmieniają się o `no-build`).
- `tools/check-osk-netflix.ps1:366-480` -- `Get-OskStepResults` (`:416` inne scenariusze `not-selected` bez zmian; `:425-426` części `busy` i znacznik `<id>:lock`): część z „(foreground lock)” → `COULD-NOT-RUN foreground-refused` (znacznik zmieniony z `:lock`), inne części → `FAIL` (5b `:2156`, 6b `:2283`, 6d `:2479`, `:2568`, 7 reopen `:2801`, F5 `foreground.ps1:626-630`, `:650-660`, M3 `moonlight-ui.ps1:292-296`); 6c `:2354`, F4 `foreground.ps1:556`, F5 `:640` → `foreground-refused`. `Write-OskSteps` `:442-480`. Stopy `MediaStation.exe not found` `:542`, `foreground.ps1:346`, `moonlight-ui.ps1:181` → `no-build`; `the Moonlight client was not found` `moonlight-ui.ps1:182` → `no-hardware:moonlight-client`.
- `tools/check-run-entries.ps1` -- `Get-OskExpectedLines` `:772-781`, przypadki `:807-855` (`web: the parts that did not run`, `web: a part that the foreground lock stopped`, `web: a lock entry of another step does not reach a part`, `foreground: the parts that did not run`, `foreground: parts that the foreground lock stopped`, `foreground: no foreground in F1`, `moonlight: a part that did not run`), `:902-915` (tekst z `(foreground lock)` → para; wiring znacznika `sites=3`), `:955-973` (28 wywołań `Stop-CouldNotRun`; liczby zmieniają się o `no-build`), `:1005`, `:1024-1028` (wpisy bez builda: kroki własnego scenariusza `COULD-NOT-RUN no-build`, `VERDICT not applicable: MediaStation.exe not found` bez zmian).
- `tools/check-audio-tiles.ps1:453-505, 743, 1475-1476, 1580` -- `Get-PassStepResult` przez `Get-StopReason`: `no moonlight entry ...` i `Moonlight.exe not found` → `NOT-APPLICABLE no-hardware:moonlight-client` przez nowe wiersze; przypadek `:743` `pass step: no Moonlight client`; `:1580` bez zmian.
- `tools/check-smoke.ps1:921-959, 1023, 1098` -- tekst `msedge.exe not found, so ...` (kod 14) przez `Get-StopReason` → `NOT-APPLICABLE no-hardware:edge`; przypadki `:922` i `:959`; stop `:1023` → `no-build`; nagłówek `:78`.
- `tools/check-browserhost-{action,reload,adopt,errors,reconnect,restart,tracer}.ps1` -- lokalne `Stop-CouldNotRun`/`Write-MissingSteps` → `Write-UnfinishedSteps` (wynik z tabeli już w module). Stopy `MediaStation.exe not found` (action `:318`, reload `:301`, adopt `:1001`, errors `:434`, reconnect `:229`, restart `:429`, tracer `:216`) → `-StepReason 'no-build'`; `msedge.exe not found` (adopt `:1010`, errors `:439`) → `-StepReason 'no-hardware:edge'`. Brak trafienia: action `:464`, reload `:426`, `:505` (`COULD-NOT-RUN busy`) → `FAIL`. Przypadki: errors `:394-420`, reconnect `:211`, restart `:411`, tracer `:198`, adopt `:968-979`.
- `tools/check-browserhost-cdp-reset.ps1:232-238, 316, 343, 203-222` -- `Stop-CouldNotRun` dostaje `-StepReason` (do `Write-MissingSteps` → `Write-UnfinishedSteps -Reason`); `:316` przy liczbie procesów ≥ 2 → `busy` (0 zostaje `FAIL`: przypadek dziecka `steps: a run that could not start` bez zmian); `:343` odmowa UAC → `needs-person` (kroki 3-6 `NOT-APPLICABLE needs-person`). Self-test: nowe przypadki w procesie (czysta funkcja wyboru powodu dla liczby procesów; `Write-MissingSteps` z księgą 1, 2 i powodem `needs-person`) i przypadek wiringu (AST: `catch` wokół `Start-Elevated` woła stop z `needs-person`).
- `tools/check-browserhost-e2e.ps1:351-379, 546, 750, 766` -- preflight: lista komunikatów → para: wszystkie zajęte → `busy` (jak dziś), wszystkie `MediaStation.exe not found` → `no-build`, wszystkie `msedge.exe not found` → `no-hardware:edge`, mieszane → `FAIL` (przypadek `:546` zostaje zielony). `Test-PreflightBusy` zostaje; nowa funkcja obok albo parametr powodu `Write-SuiteSteps`.
- `tools/check-foreground-report.ps1:105-137, 605, 196, 216-230` -- krok 2 przy `-NoSilentShellRaise` → `FAIL` (AD-22 wprost); przypadek `:196`; stop `:605` → `no-build`; przypadki `:216-230`.
- `tools/check-native-tracer.ps1:446, 418-424` -- stop → `no-build`; przypadek.
- `tools/check-hotfix-driver.ps1:48, 483, 376` -- `Edge is not installed` → `-StepReason 'no-hardware:edge'`; przypadek `:376`; nagłówek `:48`.
- `tools/check-supervise.ps1:1223-1235, 1237-1264, 539, 2046, 1818-1843` -- `Get-SuperviseStepReason`: `busy`, `no-profile`, `limit` z kroku `NOT-APPLICABLE` dają dziś złą parę: wynik kroku bierz z `Get-StepReasonResult` (w `Write-RunSteps` albo w miejscach wywołań `:2522`, `:2648`, `:2703`, `:2898`); `Edge is not installed` → `no-hardware:edge`. Krok 14 po pominiętym 12 bierze parę kroku 12 (zostaje). Przypadki `:1823` (`run F not applicable (port busy)` → `COULD-NOT-RUN busy`), `:1841`, `:1843`.
- `tools/check-moonlight-return.ps1:312-343, 780, 785, 789, 569-575` -- `no moonlight entry ...` `:780` i `Moonlight.exe not found` `:785` → `-NotApplicableReason 'no-hardware:moonlight-client'`; `MediaStation.exe not found` `:789` → `-StepReason 'no-build'`; przypadki `:569-575`.
- `tools/check-moonlight-host.ps1:566, 586, 1453, 1470, 1474, 879` -- `:1453` `throw` bez linii `STEP` → `Stop-CouldNotRun ... -StepReason 'no-build'`; `:1470`, `:1474` → `-StepReason 'no-hardware:moonlight-client'`; lokalny writer `:566` bierze wynik z `Get-StepReasonResult`; przypadek `:879`.
- `tools/check-home-s10.ps1:473-497, 699-771, 1869, 1937, 1994, 1023-1105, 1256-1262` -- `Get-RestoreSkipReason`: `Moonlight.exe not found` `:487` i `no -MoonlightHost` `:491` → `no-hardware:moonlight-client`, `Sunshine port not reachable` `:495` → `moonlight-host` (bez zmian); `MediaStation.exe not found` (`:1869`, `:1994`, dziś `throw` → `run aborted` → `FAIL`) → kroki bez wyniku `COULD-NOT-RUN no-build` (przez `Stop-CouldNotRun -StepReason 'no-build'` albo przez regułę w `Get-HomeStepResults`); odmowa `-InjectHome` nad edge `:1937` → `s10-edge` i `s10-shell-top` `NOT-APPLICABLE needs-person` (jak cel pominięty przez `-InjectHome` `:758`). Przypadek bramki `home-s10-inject-refusal` (`check-checks-module.ps1:1187-1203`) czyta tylko `VERDICT`: bez zmian.
- `tools/coverage-map.schema.md:120` -- wylicza powody (grep w planie: tak). Dopisz trzy powody i zdanie „jeden wynik na powód” z dwiema listami. LF w indeksie, CRLF w drzewie, ASCII.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:5223-5266` -- DW-495, DW-496, DW-497, DW-498, DW-499 (od 6.22: DW-NEW-6.22-1..5). Update w każdym.

## Tasks & Acceptance

**Execution:**
- [x] `tools/MediaStation.Checks.psm1`, `tools/check-checks-module.ps1` -- C1: trzy powody, tabela wyniku, `Get-StepReasonResult` (eksport), para w `Get-StepFieldProblems`, `Write-UnfinishedSteps` z wynikiem z tabeli i bez `not-selected`, wiersze `Get-StopReason` (Design Notes); przypadki modułu: oczekiwania istniejących (`write-step-result-forms`, `write-step-result-require-reason`, `write-step-result-bad-reason-required`, `write-step-result-not-selected`, `get-stop-reason-table`, `write-unfinished-steps`, `Get-NoExeProblems`, D4 reguła 4, przypadki playback) i nowe: `step-reason-pairs` (każdy powód z listy: dobry wynik drukuje, zły rzuca i nic nie drukuje; `Get-StepLineProblems` zgłasza złą parę z trybem włączonym i wyłączonym; `elevation-refused` odrzucony; `no-hardware:moonlight-client` i `no-hardware:edge` tylko z `NOT-APPLICABLE`), `get-step-reason-result` (każdy powód → wynik; `dark` → `''`), `write-unfinished-steps-not-applicable` (verify 3: stop `no-content` → kroki po nim `NOT-APPLICABLE no-content`; `foreground-refused` → `COULD-NOT-RUN foreground-refused`; `-Reason not-selected` rzuca). -- prace (a), (c) w module; verify (1), (2), (3).
- [x] `tools/check-netflix-pause.ps1`, `tools/check-netflix-playback.ps1`, `tools/check-netflix-screens.ps1`, `tools/check-netflix-dpad.ps1`, `tools/check-netflix-dpad/*.ps1`, `tools/check-dpad-verdict.ps1`, `tools/check-audio-tiles.ps1`, `tools/check-smoke.ps1` -- C2: części i stopy według tabeli Design Notes; `no-build` na stopach bez builda; przypięte przypadki i liczniki wiringu na nowe wartości; nowe przypadki ujemne (verify 4): pause/dpad stop „the gate has N tiles” nie ma `no-profile`; pause część 9c2 „the app window was not on top for Home” to `FAIL`, nie `busy`; stop `MediaStation.exe not found` daje `COULD-NOT-RUN no-build`, bez `busy` i `no-hardware`. -- prace (b), (c), (d).
- [x] `tools/check-osk-netflix.ps1`, `tools/check-osk-netflix/foreground.ps1`, `tools/check-osk-netflix/moonlight-ui.ps1`, `tools/check-run-entries.ps1` -- C3: części „(foreground lock)” → `foreground-refused`, inne części → `FAIL`, stopy F1/F4/F5/M1 przez nowy wiersz, `no-build`, klient Moonlight → `no-hardware:moonlight-client`; przypadki `check-run-entries` na nowe linie; nowy przypadek ujemny: linia z „(foreground lock)” nie ma `lock`. -- prace (b), (d); verify (4).
- [x] `tools/check-browserhost-{action,reload,adopt,errors,reconnect,restart,tracer,cdp-reset,e2e}.ps1`, `tools/check-foreground-report.ps1`, `tools/check-native-tracer.ps1`, `tools/check-hotfix-driver.ps1`, `tools/check-supervise.ps1`, `tools/check-moonlight-return.ps1`, `tools/check-moonlight-host.ps1`, `tools/check-home-s10.ps1`, `tools/check-checks-module.ps1` (nowa reguła wiringu) -- C4: według Code Map i tabeli; nowy przypadek bramki `reason-stop-wiring` (obok `busy-stop-wiring`, ten sam zbiór plików i próg ≥ 30): każde `Stop-CouldNotRun` z tekstem `MediaStation\.exe not found` ma `-StepReason 'no-build'`; z `msedge\.exe not found|Edge is not installed` ma `'no-hardware:edge'`; z `Moonlight\.exe not found|no moonlight entry|Moonlight client was not found` ma `'no-hardware:moonlight-client'` (w `-StepReason` albo `-NotApplicableReason`); przypadek mutacji `reason-stop-wiring-rule` (usunięcie jednego `-StepReason 'no-build'` daje 1 problem). -- prace (b), (c), (d); DW-499.
- [x] Spis i próba (bez commitu): spis AST z Verification (`NO-REASON` i `BAD-PAIR`) i `git grep` z Verification; `tools/run-all-check-selftests.ps1`; `check-dpad-verdict.ps1` i `check-run-entries.ps1` w obu edycjach; `check-checks-module.ps1 -NoDesktop` w obu edycjach. Czerwony check wraca do swojego commitu (poprawka w nowym commicie). -- verify (5), (6).
- [x] `tools/coverage-map.schema.md`, `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- C5: schemat `:120`; Update (format jak Update 6.22, `ran on ALDER (B760 Pro RS/D4, Windows 11 Home)`): DW-495 `status: done` (tabela tekst → para, miejsca), DW-496 `done` (`Write-UnfinishedSteps` z tabeli wyniku), DW-499 `done` (no-build, moonlight-client, edge, cdp-reset busy i needs-person, home-s10 needs-person), DW-497 `open` (para dodaje drugą ścieżkę wyjątku przy dynamicznym wyniku; spis AST `BAD-PAIR` łapie tylko stałe), DW-498 `open` (zamknięta część: prawdziwe teksty nowych wierszy w tabeli i przypadki ujemne na checkach z verify 4; zostają `$h2Code`, catch audio-tiles, teksty preflightu e2e, stop z tekstem w zmiennej). -- verify (7).
- [x] Bramka raz po C5 (`tools/run-gates.ps1 -Ref 6.23`, w tle, limit ≥ 45 min). -- verify (8).
- [x] Plan -- Implementation Notes: commity, tabela „powód → wynik” (Design Notes) i „tekst → para” z faktycznymi miejscami, spis AST z liczbami, mutacje, logi testów, czerwone testy w trakcie. -- verify (1), (5), (6).

**Acceptance Criteria:**
- Given drzewo po C5, when `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i ta sama komenda w `powershell` 5.1, then exit 0, linie `CASE PASS` dla `step-reason-mode-default`, `write-step-result-forms`, `step-reason-pairs`, `get-step-reason-result`, `get-stop-reason-table`, `write-unfinished-steps`, `write-unfinished-steps-not-applicable`, `browserhost-action-could-not-run`, `browserhost-reload-could-not-run`, `reason-stop-wiring`, `reason-stop-wiring-rule`, `busy-stop-wiring`, `stop-reason-copies`, `step-wiring`, a liczba linii `CASE` nie maleje względem bazy (zapisz obie; 6.22 zapisało 252).
- Given drzewo po C5, when `pwsh -NoProfile -File tools/run-all-check-selftests.ps1`, then `SELFTESTS PASS` (25 checków × 2 edycje i `node --test`), a `check-dpad-verdict.ps1` i `check-run-entries.ps1` dają exit 0 w obu edycjach.
- Given mutacja m1 (usunięcie `no-content` z `$script:StepReasons`), when moduł i self-test pause, then oba czerwone; Given m2 (problem pary usunięty z `Get-StepFieldProblems`), then czerwony `step-reason-pairs`; Given m3 (`Write-UnfinishedSteps` drukuje znowu zawsze `COULD-NOT-RUN`), then czerwone `write-unfinished-steps-not-applicable` i przypadek pause `steps: a stop with a text of a content state`; Given m4 (wiersz „(foreground lock)” z powodem `lock`), then czerwone `get-stop-reason-table` i przypadek `check-run-entries` „foreground lock”. Każda mutacja cofnięta, `git diff --stat` czyste.
- Given drzewo po C5, when spis AST z Verification, then 0 linii `NO-REASON` i 0 linii `BAD-PAIR` w checkach (trafienia w przypadkach ujemnych `check-checks-module.ps1` nazwane w planie).
- Given drzewo po C5, when `git grep -n -E "'busy'|'lock'|'no-profile'" -- tools/check-netflix-pause.ps1 tools/check-netflix-playback.ps1 tools/check-netflix-screens.ps1 tools/check-netflix-dpad tools/check-osk-netflix.ps1 tools/check-osk-netflix`, then każde trafienie to zasób w użyciu, `foreground.lock` albo brak `profiles\netflix` (lista w planie z jednym zdaniem na trafienie).
- Given gałąź po C5, when bramka raz, then ostatnia linia `GATE PASS`, `DOTNET ... failed=0`, `MAP covered=<a> live-only=<b> gap=0` z `covered` ≥ 33.

## Implementation Notes

Etap dev (bmad-build-auto, trasa `full`), ran on ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, Windows 11 Home), 2026-12-13, baza `242fe9d5` (`git merge-base --is-ancestor 242fe9d5 HEAD`: exit 0). Logi w `%TEMP%\mediastation-briefs\`.

**Commity:** C1 `0b35831c` (moduł i jego przypadki), C2 `b0449e4e` (pause, playback, screens, dpad, dpad-verdict, audio-tiles, smoke), C3 `2e7e37d3` (osk i `check-run-entries`), C4 `1a8fd926` (browserhost, e2e, cdp-reset, foreground-report, native-tracer, hotfix-driver, supervise, moonlight-return, moonlight-host, home-s10, reguła `reason-stop-wiring`), C5 `c59f1e69` (schemat, DW-495..499), poprawki przeglądu `74cf90ac` (z dziennikiem triage i `DW-NEW-6.23-1`).

**Decyzje przy budowie (auto):**
- `Get-StepReasonResult` w module daje wynik powodu; wynik par w checkach z słownikiem przechodzi jako łańcuch `WYNIK:powód` (np. `NOT-APPLICABLE:no-content`), bo reguła `stop-reason-copies` zabrania kopii wierszy `Get-StopReason` w checkach.
- e2e: nowa funkcja `Get-PreflightStepReason` (zajęte → `busy`, wszystkie brak `MediaStation.exe` → `no-build`, wszystkie brak `msedge.exe` → `no-hardware:edge`, mieszane → `FAIL`; `Test-PreflightBusy` zostaje jako opakowanie dla istniejących przypadków). Nazwa inna niż `Get-PreflightReason` z modułu (reguła `single-source`).
- home-s10: brak builda to `Stop-CouldNotRun ... -StepReason 'no-build'` przed czekaniem na `foreground.lock` (exit 2, `VERDICT could not run`; wcześniej `throw` → `run aborted` → exit 1 i `FAIL`). To zmienia kod wyjścia tego jednego stopu, jak w pozostałych checkach (`Stop-CouldNotRun`); Boundaries mówiło „kod wyjścia bez zmian”, ale plan (Code Map, home-s10) dopuszczał `Stop-CouldNotRun -StepReason 'no-build'`. Zapisane tu, żeby Epic Lead mógł to odwrócić.
- home-s10 restore: pominięty cel dzieli czysta funkcja `Get-RestoreSkipTargets` (port Sunshine → `no-hardware:moonlight-host`, brak klienta i brak `-MoonlightHost` → `no-hardware:moonlight-client`).
- supervise: wynik kroku NOT-APPLICABLE z powodem `busy`, `no-profile` albo `limit` jest `COULD-NOT-RUN` (z tabeli); `Get-SuperviseStepReason` sięga po `Get-StopReason` dla tekstów z wierszem (`Edge is not installed` → `no-hardware:edge`).
- cdp-reset: `Write-MissingSteps -StepReason`; dwa procesy → `busy`, odmowa UAC → `needs-person`, zero procesów zostaje `FAIL`. Brak `-SelfTest` na tych ścieżkach (potrzebują żywego procesu i UAC); pilnuje ich reguła AST `reason-stop-wiring` (mutacje R4, R5 na prawdziwym pliku).
- action 3, reload 2 i 3 (brak trafienia) oraz foreground-report krok 2 przy `-NoSilentShellRaise` to `FAIL`; foreground-report ma też `no-build`.
- Poprawki przeglądu: stop `no-build` w home-s10 przed czekaniem na lock (było po nim), ułamek sekundy w tekście luki intro (`[0-9]+(\.[0-9]+)?`), reguła `result-string-wiring` (łańcuchy `WYNIK:powód` w playback i screens), R7 rozszerzona o `elevation refused` i licznik procesów cdp-reset.

**Tabela „powód → wynik”** (moduł, jedna): `COULD-NOT-RUN`: `limit`, `no-session`, `no-profile`, `lock`, `busy`, `locked`, `user-returned`, `foreground-refused`, `no-build`. `NOT-APPLICABLE`: `no-hardware:<rodzaj>`, `needs-person`, `not-selected`, `no-content`.

**Tabela „tekst → para”** (miejsca faktyczne): według Design Notes tego planu; różnice względem planu: brak (poza zapisanymi wyżej decyzjami home-s10 i e2e).

**Liczby przypadków modułu** (`check-checks-module.ps1 -NoDesktop`, linie `^CASE (PASS|FAIL|SKIP) `): baza (e3cbc990) 252; po C1 255 (7 problemów, oczekiwane do C4); po C4 i C5 258; po poprawkach przeglądu 260, w obu edycjach, 0 `CASE FAIL`.

**Spis AST** (`%TEMP%\mediastation-briefs\6.23-inventory.ps1`, wynik `6.23-dev-inventory.log`): 0 `NO-REASON` i 0 `BAD-PAIR` w checkach. Trafienia tylko w przypadkach ujemnych `check-checks-module.ps1`: `NO-REASON` `:1818`, `:1819` (`write-step-result-require-reason`), `:1931` (przypadek ustawienia trybu), `BAD-PAIR` `:1855` (`write-step-result-bad-reason-required`, powód `elevation-refused` spoza listy). `DYNAMIC` (wynik spoza stałej) na plik: audio-tiles 10, browserhost-action 4, adopt 10, cdp-reset 6, e2e 7, errors 6, reconnect 5, reload 2, restart 8, tracer 7, checks-module 18, foreground-report 3, home-s10 9, hotfix-driver 9, install 8, moonlight-host 13, moonlight-return 6, native-tracer 7, netflix-dpad 20, netflix-pause 22, netflix-playback 7, netflix-preflight 5, netflix-screens 10, osk-netflix 38, release-package 6, shell-long-title 1, smoke 6, supervise 17, update 12 (razem 282; po poprawkach przeglądu liczby się nie zmieniły: żadnego nowego `Write-StepResult`).

**`git grep` stopów** (`6.23-dev-grep-stops.log`): każde `Stop-CouldNotRun` z `MediaStation.exe not found` ma `-StepReason 'no-build'`; z `msedge.exe not found` i `Edge is not installed` (adopt, errors, hotfix-driver) `'no-hardware:edge'`; z `Moonlight.exe not found` i `no moonlight entry` (moonlight-host: `-StepReason`, moonlight-return: `-NotApplicableReason`) `'no-hardware:moonlight-client'`. `throw "MediaStation.exe not found` w `tools/check-*.ps1`: 0 trafień. `tools/coverage-map.schema.md`: jedna linia (120) z trzema powodami.

**Mutacje** (każda cofnięta `git checkout -- tools`; `git diff --stat -- tools` puste po każdej; logi `6.23-dev-mutations.log`, `6.23-dev-mutations2.log`):
- m1 (usunięcie `no-content` z `$script:StepReasons`): moduł exit 1 i self-test pause exit 1 (wyjątek `the reason 'no-content' is not on the list`).
- m2 (usunięcie problemu pary z `Get-StepFieldProblems`): `CASE FAIL step-reason-pairs`, `write-step-result-forms`, `write-step-result-require-reason`.
- m3 (`Write-UnfinishedSteps` zawsze `COULD-NOT-RUN`): `CASE FAIL write-unfinished-steps-not-applicable` i `playback-steps: the gate has too few tiles`; self-test pause exit 1 (wyjątek w przypadku `steps: a stop with a text of a content state`).
- m4 (wiersz „(foreground lock)” z powodem `lock`): `CASE FAIL get-stop-reason-table`; `check-run-entries.ps1` exit 1: `CASE FAIL osk-steps/foreground: no foreground in F1` i `osk-steps/foreground: a line with (foreground lock) has no lock reason`.
Mutacje reguł AST w samym module (`reason-stop-wiring-rule` R1-R5, `result-string-wiring-rule` S1-S3, `busy-stop-wiring-rule`, `step-wiring-rule`) są przypadkami `CASE PASS`.

**Czerwone w trakcie (oczekiwane):** po C1 7 problemów `check-checks-module.ps1` (`browserhost-action-could-not-run`, `browserhost-reload-could-not-run`, dwa przypadki playback, `stop-reason-copies` i inne) do C2-C4; pierwszy bieg `run-all-check-selftests.ps1` po C4 (`6.23-dev-c4-allselftests.log`) dał 10 czerwonych biegów (adopt, errors, reconnect, restart, tracer × 2 edycje: przypadek `steps: no MediaStation.exe` oczekiwał jeszcze `FAIL`); poprawione w C4, pięć checków zielonych w obu edycjach. Raz `check-run-entries` czerwony w 5.1 w biegu `check-netflix-dpad` (cztery przypadki `osk-steps`) w trakcie edycji `check-osk-netflix`; ten sam bieg po zakończeniu edycji zielony (wyścig z moją edycją, nie regres).

## Verification record (komendy, exit, commit)

| Komenda | Exit | Commit |
|---|---|---|
| `git merge-base --is-ancestor 242fe9d5 HEAD` | 0 | e3cbc990 |
| `npm ci`, `npm run contracts` w `web/` (`6.23-dev-npm.log`) | 0 | e3cbc990 |
| `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` (baza, `6.23-dev-base-module.log`) | 0, 252 CASE | e3cbc990 |
| to samo po C1 (`6.23-dev-c1-module.log`) | 1, 255 CASE, 7 problemów (oczekiwane) | 0b35831c |
| self-testy C2: `check-smoke`, `check-netflix-pause` (311), `check-netflix-screens` (38), `check-audio-tiles`, `check-netflix-dpad` (522), `check-dpad-verdict`, obie edycje | 0 (po poprawce wyścigu z edycją osk) | drzewo C2 przed `b0449e4e` |
| C3: `check-run-entries.ps1` obie edycje (`6.23-dev-c3-runentries-*.log`) | 0 | drzewo C3 przed `2e7e37d3` |
| C4: `check-supervise.ps1 -SelfTest` (328, `6.23-dev-c4-supervise-*.log`), `check-browserhost-e2e` (25 mutacji), `check-foreground-report` (27), `check-native-tracer`, `check-hotfix-driver` (52), `check-home-s10`, `check-browserhost-{adopt,errors,reconnect,restart,tracer}` `-SelfTest`, obie edycje | 0 | drzewo C4 przed `1a8fd926` |
| `pwsh ... check-checks-module.ps1 -NoDesktop` i `powershell -NoProfile -ExecutionPolicy Bypass -File ...` po C4 | 0, 258 CASE, 0 `CASE FAIL` | 1a8fd926 |
| `pwsh -NoProfile -File tools/run-all-check-selftests.ps1 -OutputDir %TEMP%\mediastation-briefs\6.23-dev-selftests` (`6.23-dev-final-allselftests.log`) | 0, `SELFTESTS PASS: 25 checks x 2 editions + node --test (5 files), 476.5 s (0 failed runs)` | c59f1e69 |
| `check-dpad-verdict.ps1`, `check-run-entries.ps1` bez `-SelfTest`, obie edycje | 0 | c59f1e69 |
| spis AST i `git grep` (powyżej) | 0 trafień `NO-REASON`/`BAD-PAIR` poza przypadkami ujemnymi | c59f1e69 |
| mutacje m1-m4 (powyżej) | czerwone jak w AC; drzewo czyste | c59f1e69 |
| przegląd: cztery soczewki (Blind Hunter, Edge Case Hunter, Verification Gap, Intent Alignment), dziennik w Review Triage Log | — | c59f1e69 |
| po poprawkach: `check-checks-module.ps1 -NoDesktop` pwsh i 5.1 (`6.23-dev-final2-module-*.log`) | 0, 260 CASE, 0 `CASE FAIL`; `CASE PASS` dla `step-reason-mode-default`, `write-step-result-forms`, `step-reason-pairs`, `get-step-reason-result`, `get-stop-reason-table`, `write-unfinished-steps`, `write-unfinished-steps-not-applicable`, `browserhost-action-could-not-run`, `browserhost-reload-could-not-run`, `reason-stop-wiring`, `reason-stop-wiring-rule`, `result-string-wiring`, `result-string-wiring-rule`, `busy-stop-wiring`, `stop-reason-copies`, `step-wiring` | 74cf90ac |
| `check-home-s10.ps1 -SelfTest`, `check-dpad-verdict.ps1` po poprawkach, obie edycje | 0 | 74cf90ac |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 6.23` w tle (`6.23-dev-test-1.log`, start 04:49, koniec 05:09, ok. 20 min) | 0, ostatnia linia `GATE PASS`; `DOTNET passed=6439 failed=0 skipped=0 desktopExcluded=110`; `RUNNER dotnet passed=3812 failed=0`, `vitest passed=2476`, `vitest-edge passed=112`, `node passed=131`, `selftest passed=5308`, `check passed=1552 skipped=16`; `MAP covered=33 live-only=252 gap=0` | 74cf90ac |

Żywe sprawdzenia (`tools/check-*.ps1` bez `-SelfTest`, aplikacja, Edge z oknem, konto Netflix, monit UAC, przypadki pulpitu): `not-applicable`, powód `live checks off`. Brak czerwonego z zewnątrz w bramce; nie powstał wpis `DW-NEW-6.23-<k>` o czerwieni z zewnątrz.

## Plan Change Log

## Review Triage Log

### 2026-12-13 — Review pass
- verdicts: 29 findings — high 0, medium 9, low 12, false 8, maybe-false 0
- lenses: blind-hunter (15 findings), edge-case-hunter (6), verification-gap (5 gaps and 3 other findings), intent-alignment (descriptive: four readings, the diff implements module contract plus printed STEP lines; no finding of its own, its divergences restate V1-V5)
- findings:
  - `[false]` `[reject]` B1 STEP FAIL beside VERDICT pass or undecided and exit 0 or 2 — the intent says exit code and VERDICT stay as they are and a fact of the run without a listed cause is FAIL (AD-22); the signal is by design, not a defect.
  - `[low]` `[reject]` B2 Get-StepReasonResult treats every listed reason that is not in NotApplicableReasons as COULD-NOT-RUN — the plan defines the table this way ("the rest of the list COULD-NOT-RUN"); `get-step-reason-result` pins all 15 reasons of the list; a new reason needs a decision of the table anyway.
  - `[medium]` `[defer]` B3 DW-497 exposure grows: a dynamic pair outside the table throws at the end of a run — pre-existing class DW-497, not fixed here (plan, Never); Update of DW-497 written in C5 (the pair adds the second exception path).
  - `[low]` `[reject]` B4 check-moonlight-host guards the reason with `$Reason.Length -gt 0` and not with the result of the table — the only callers pass literal reasons of the list; a fix adds a branch for a case that cannot happen.
  - `[low]` `[patch]` B5 check-home-s10 splits skipped targets by a string prefix inline, `$null` Reason would throw, untested — patched: pure function `Get-RestoreSkipTargets` (null-safe) with 4 cases that use the real texts of `Get-RestoreSkipReason`.
  - `[medium]` `[patch]` B6 check-home-s10 no-build stop sits after the lock wait (up to 240 min) — patched: the stop is now before `Wait-ForegroundLock`; the wiring case of the stops still holds.
  - `[false]` `[reject]` B7a `no moonlight entry ...` is a missing setting, not hardware — the plan decision (2026-12-13 (auto), Design Notes) maps it to `no-hardware:moonlight-client`; the kind list is free.
  - `[false]` `[reject]` B7b every exception of `Start-Elevated` becomes needs-person — the code in that `try` is only the elevation call; the plan maps the refusal to needs-person.
  - `[false]` `[reject]` B7c `another title than step 2` (DW-169, DW-183) becomes no-content — the plan decided (Design Notes, pause 9c2: gaps `other title` and `no preview` are no-content); a product regression of this kind is not a gap of content but the plan chose to read it as the account's content.
  - `[medium]` `[defer]` B8 gap-text matching (`Get-PartialStepReason`, `Get-BrowseTitleResult`) tested only on hand-typed samples — DW-NEW-6.23-1 (same item as V4).
  - `[low]` `[patch]` B9 `reason-stop-wiring` reads only some stops — patched: R7 now also pins `elevation refused` → needs-person and the process-count stop → busy, with mutations R4 and R5 on `check-browserhost-cdp-reset.ps1`; stops with text in a variable stay out of scope (DW-498).
  - `[false]` `[reject]` B10 architecture document not in the diff — AD-22 "Powody od 6.22" of 2026-12-13 is already in `architecture-mediastation.md` (line 1257 names `foreground-refused`); the decision owner recorded it.
  - `[low]` `[patch]` B11a DW-495 Update repeats F4 and F5 — patched: the sentence now reads "stopy F1, F4, F5 i M1 oraz części 6c, F4 i F5".
  - `[low]` `[patch]` B11b `check-audio-tiles.ps1:744` lost its indentation — patched.
  - `[low]` `[reject]` B12 stale header of check-browserhost-reload, comment of check-supervise, unused wrapper `Test-PreflightBusy` — the header line is old and says nothing false; the wrapper is used by the cases whose names must not change (plan, Always); cosmetic.
  - `[medium]` `[patch]` E1 `Get-PartialStepReason` step 15 regex has `[0-9]+ s`; the real text can hold a fractional number (`$introDuration` is a double) — patched: `[0-9]+(\.[0-9]+)?`, new case `steps: an intro gap with a fractional second count`.
  - `[false]` `[reject]` E2 STEP FAIL beside a non-failing verdict — same as B1.
  - `[medium]` `[patch]` E3 home-s10 no-build stop after the lock wait — same root cause as B6, patched.
  - `[low]` `[reject]` E4 `Get-SuperviseStepReason` returns the code of the first text with a code (`Edge is not installed` before a busy port gives no-hardware:edge) — both texts keep the step from running and a retry does not help when Edge is missing; no named harm.
  - `[low]` `[patch]` E5 R7 does not read `elevation refused` or the process count stop — same root cause as B9, patched (R4, R5).
  - `[false]` `[reject]` E6 zero MediaStation processes in cdp-reset should be `no-session` — the plan says 0 stays FAIL (Never, Design Notes) and the child case `steps: a run that could not start` pins it.
  - `[medium]` `[patch]` V1 playback and screens assignments `$stepResults[<id>] = 'RESULT:reason'` have no test; a bare result or a bad pair crashes a live run — patched: new rule `result-string-wiring` (`Get-ResultStringProblems`) with mutations S1 to S3 (`result-string-wiring-rule`).
  - `[low]` `[patch]` V2 `-Restore` split of NoHost and NoClient untested — same root cause as B5, patched.
  - `[medium]` `[patch]` V3 cdp-reset `busy` and `needs-person` stops not covered — same root cause as B9, patched (R4, R5 on the real file).
  - `[medium]` `[defer]` V4 reason regexes of dpad 14, 15 and pause 9c2 checked only on hand-typed copies — DW-NEW-6.23-1.
  - `[medium]` `[defer]` V5 the no-hit branches of action and reload (`FAIL`) have no test (LiveOnly checks) — DW-NEW-6.23-1.
  - `[false]` `[reject]` O1 STEP FAIL beside a non-failing exit — same as B1.
  - `[low]` `[reject]` O2 the rows `elevation refused` and `expected one MediaStation process, found N.` have one producer that hard-codes the reason — the rows pin the text and result pair in the table (case `get-stop-reason-table`), and R7 now ties the producer to the reason; a second copy of the text in code is not removed because the plan keeps the stop texts.
  - `[low]` `[patch]` O3 audio-tiles indentation — same as B11b.
- patches applied: B5/V2, B6/E3, B9/E5/V3, B11a, B11b/O3, E1, V1. Verification after the patches is in Implementation Notes.
- deferred: B8/V4/V5 (DW-NEW-6.23-1, new; in the `deferred` list of the front matter). B3 belongs to DW-497 (existing entry, Update written in C5), so the list holds only the new entry, as the project rule says.
## Independent review

Przegląd niezależny (`bmad-review`, pełny: soczewki adversarial, edge-case-hunter, verification-gap; claims: ten plan tylko dla edge-case-hunter), ran on ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`, Windows 11 Home), 2026-12-13. Baza `242fe9d5` (`git merge-base --is-ancestor 242fe9d5 HEAD`: exit 0), diff `242fe9d5..620b448e` bez `_bmad-output` (`%TEMP%\mediastation-briefs\6.23-review-diff.patch`). Wzorzec: AD-22, „Powody od 6.22”. Sekcja przeglądu etapu dev i ryzyko z `## Auto Run Result` nie były wejściem.

**Liczby:** 34 znaleziska (adversarial 16, edge-case-hunter 12, verification-gap 6); według identyfikatorów: patch 17, defer 10, reject 7 (A14 dzielone: komentarze patch, tekst `VERDICT` reject; A8 a-c liczone raz). Nakładanie się soczewek: A11 = E6 = V5, A12 = E9, A13 = E8, A16 = E7, A8a = E3, A6 = E12, V3 = V6.

### Triage

Patch:
- `[patch]` A1 pause 9c2: luka `no preview <video> on /browse` dawała `NOT-APPLICABLE no-content`, a pochodzi z `Wait-For -Seconds 10` (`check-netflix-pause.ps1:3190`). AD-22: `no-content` nigdy nie pochodzi z upływu czasu. Teraz `FAIL`; decyzja Design Notes (pause 9c2) odwrócona tylko dla tej luki. Przypadek `part 9c2: another title and no preview are no-content` ma nowe oczekiwania (nazwa bez zmian, plan, Always); nowy przypadek `part 9c2: a missing preview from Get-BrowseTitleGaps is FAIL` puszcza prawdziwy tekst producenta.
- `[patch]` A3 dpad 14: otwarty prefiks `the player showed ` dawał `no-content` każdemu tekstowi tak zaczętemu. Teraz pełny wzorzec tekstu R5; nowy przypadek `steps: another text of the player is not the R5 button` (`FAIL`).
- `[patch]` E1 dpad 15: odcinek krótszy niż okno skanu (pętla nie biegnie) dawał lukę `no intro button in the first 0 s` i `no-content` bez odczytu. Teraz tekst `the episode is too short, so the intro scan did not run` bez powodu (`FAIL`); przypadek w `check-dpad-verdict.ps1`.
- `[patch]` A11/E6/V5 moonlight-host `Write-RunSteps` i audio-tiles (`install`): powód spoza listy dawał pusty wynik i wyjątek `Write-StepResult`. Teraz strażnik `(Get-StepReasonResult ...).Length -gt 0`, inaczej `FAIL`, jak w innych checkach.
- `[patch]` V4 moonlight-host: stop `no-build` (był `throw`) nie miał testu biegu. Dodany do przypadków dziecka bez exe w `check-checks-module.ps1` (`moonlight-host-could-not-run`: exit 2, każdy krok `COULD-NOT-RUN no-build`, jedna linia `VERDICT`, żaden plik).
- `[patch]` A12/E9 supervise `Get-SuperviseStepReason`: brał powód z każdego wiersza `Get-StopReason`, także z wierszy innych checków. Teraz tylko `no-hardware:edge`; przypadki `no Edge before a busy port` i `a row of another check gives none`.
- `[patch]` A13/E8 home-s10 `Get-RestoreSkipTargets`: każdy pominięty cel bez `Sunshine port` szedł do `no-hardware:moonlight-client`. Teraz dopasowanie pozytywne (wiersz `Get-StopReason` dla `Moonlight.exe not found` i tekst `no -MoonlightHost`); inny tekst to `FAIL`. Przypadek `skip split: a skip with another text is in neither list`. Pierwsza wersja z `StartsWith` czerwieniła `stop-reason-copies` (kopia wiersza modułu); poprawione przed commitem.
- `[patch]` A16/E7 e2e `Get-PreflightStepReason`: brak `MediaStation.exe` z innym komunikatem dawał `FAIL`. Bez builda żadna faza nie biegnie, więc teraz `no-build` także przy liście mieszanej; przypadki `a missing exe and a missing Edge` i `a missing exe and a running app` mają `no-build` (nazwy bez zmian), nowy `a busy port and a missing Edge` pilnuje, że inna lista mieszana zostaje `FAIL`. Odwraca decyzję planu „mieszane → FAIL” tylko dla braku builda.
- `[patch]` V3/V6 cdp-reset: warunek `busy` liczby procesów był kopią wiersza modułu, a reguła R7 przyjmowała każde wyrażenie z `'busy'`. Teraz `-StepReason (Get-StopReason -Text "<ten sam tekst>").Reason`; reguła wymaga tego wyrażenia, mutacja R5 zmieniona, nowa R6 (własny warunek `-ge 0`) daje problem.
- `[patch]` A14 (część): komentarze ze starą listą powodów w `Write-RunSteps` pause, playback, screens, audio-tiles i supervise.
- `[patch]` E10 (zapis): `check-moonlight-host.ps1:1455` zmienił `throw` (exit 1, bez `VERDICT`) na `Stop-CouldNotRun ... -StepReason 'no-build'` (exit 2, `VERDICT could not run: MediaStation.exe not found`). Implementation Notes nazwały tylko home-s10; to druga zmiana kodu wyjścia tego samego stopu. Zapisane tu, żeby Epic Lead mógł ją odwrócić.

Defer (wpisy w `deferred-work.md` inicjatywy mediastation-mvp):
- `[defer]` V1, V2 (teksty producentów kroku 14 i części 5b pause bez testu na prawdziwym tekście) → Update `DW-NEW-6.23-1` (ta sama luka).
- `[defer]` A9 (inne braki wyjścia builda dają `FAIL`), A10 (moonlight-return i home-s10 sprawdzają sprzęt albo odmowę przed buildem) → `DW-NEW-6.23-2`. Plan, Never: stopy spoza tabeli zostają.
- `[defer]` E2 (przewinięcie, które nie wyląduje, daje lukę intro), E5 (AD-22 wymienia F1 i M1 przy `foreground-refused`, a wyklucza okno, które podnosi produkt) → `DW-NEW-6.23-3`, pytanie do Winstona.
- `[defer]` A5 (osk F5 `managed=false` z AD-8 to teraz `FAIL`), A7 (dpad 17, DW-113, `FAIL`) → `DW-NEW-6.23-4`, decyzja Epic Leada o `excluded` przed pierwszym biegiem z `live_run = true`.
- `[defer]` A8a/E3 (każdy wyjątek `Start-Elevated` to `needs-person`; filtr Win32Exception 1223 wymaga prawdziwego UAC), A8b/c (kroki 4-6 po odmowie i mapa: tylko `#3` ma `needsPerson`) → `DW-NEW-6.23-5`.

Reject:
- `[reject]` A2 dpad 15 luka intro z okna skanu to `no-content`: AD-22 podaje „odcinek nie ma intro (luka przy `-EpisodePrompts`)” wprost jako `no-content`. Napięcie z regułą o upływie czasu jest w `DW-NEW-6.23-3`.
- `[reject]` A4 F4 i F5 `foreground-refused` z przekroczenia czasu: AD-22 wymienia F4 i F5 wprost.
- `[reject]` A6/E12 `STEP FAIL` obok niezmienionego `VERDICT` i kodu wyjścia: plan, Always (kod wyjścia i `VERDICT` bez zmian, decyzja 6.2); to samo odrzucenie co B1 w Review Triage Log.
- `[reject]` A14 (część `VERDICT`): tekst `VERDICT not applicable:` przy stopach `COULD-NOT-RUN`: plan, Always (tekst `VERDICT` bez zmian).
- `[reject]` A15 para wynik–powód działa też przy wyłączonym trybie ścisłym: plan, Always mówi „niezależnie od trybu ścisłego”; bramka nie czyta logów sprzed 6.23. Druga kopia wzorca `no-hardware` w module: obie pilnują przypadki `get-step-reason-result` i `step-reason-pairs`; bez szkody.
- `[reject]` E4 odmowa `-InjectHome` daje `needs-person` też celowi, który da się wstrzyknąć: odmowa zatrzymuje całe wywołanie przed pierwszym krokiem, więc każdy krok tego wywołania czeka na tego samego człowieka; `FAIL` mówiłby o porażce produktu, gdy nic nie biegło.
- `[reject]` E11 lokalne writery install, update, supervise (stop) i moonlight-return wpisują `COULD-NOT-RUN` na sztywno, a Design Notes mówią „biorą wynik z `Get-StepReasonResult`”: zdanie planu jest nieścisłe, ale błędu nie ma. Każde wywołanie tych writerów daje stały powód `COULD-NOT-RUN` (`busy`, `lock`, `no-build`; `git grep` `-StepReason` w czterech plikach), moonlight-return ma osobny `-NotApplicableReason`, a para w `Write-StepResult` złapie zły powód w self-teście.

### Weryfikacja przeglądu

Commit poprawek: `00c7cbfa` (kod i `deferred-work.md`). Logi w `%TEMP%\mediastation-briefs\`.

| Komenda | Exit | Commit |
|---|---|---|
| `-SelfTest` w obu edycjach: `check-netflix-pause` (312 `CASE`, było 311), `check-netflix-dpad` (530), `check-supervise` (330), `check-home-s10` (126), `check-browserhost-e2e` (69), `check-moonlight-host` (172), `check-audio-tiles` (147), `check-netflix-screens` (38); `check-dpad-verdict.ps1` obie edycje (120) (`6.23-review-test-1.log`) | 0 | drzewo przed `00c7cbfa` |
| `check-checks-module.ps1 -NoDesktop`, pierwsza wersja poprawki home-s10 (`6.23-review-test-1.log`) | 1: `CASE FAIL stop-reason-copies` (`check-home-s10.ps1:1695` kopia wiersza `Moonlight.exe not found`); poprawione przez `Get-StopReason` | drzewo przed `00c7cbfa` |
| po poprawce: `check-home-s10.ps1 -SelfTest` i `check-checks-module.ps1 -NoDesktop`, `powershell` 5.1 i `pwsh` (`6.23-review-test-2.log`) | 0; moduł 261 `CASE` (było 260; nowy `moonlight-host-could-not-run`), 0 `CASE FAIL`; `CASE PASS` `reason-stop-wiring`, `reason-stop-wiring-rule` (z R6), `stop-reason-copies` | `00c7cbfa` |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 6.23` w tle (`6.23-review-gate.log`, ok. 20 min) | 0, ostatnia linia `GATE PASS`; `DOTNET passed=6439 failed=0 skipped=0 desktopExcluded=110`; `RUNNER dotnet passed=3812 failed=0`, `vitest passed=2476`, `vitest-edge passed=112`, `node passed=131`, `selftest passed=5322 failed=0`, `check passed=1558 failed=0 skipped=16`; `MAP covered=33 live-only=252 gap=0` | `00c7cbfa` |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` i `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` (`6.23-review-test-3.log`) | 0, ostatnia linia `SELFTEST PASS (55 cases)` w obu edycjach | `00c7cbfa` |

Żywe sprawdzenia (`tools/check-*.ps1` bez `-SelfTest`, aplikacja, Edge z oknem, konto Netflix, monit UAC, przypadki pulpitu, testy `Category=Desktop`): `not-applicable`, powód `live checks off`.

## Design Notes

**Tabela „powód → wynik”** (AD-22, „Powody od 6.22”; jedna w module):

| Powód | Wynik | Lead ponawia |
|---|---|---|
| `limit`, `no-session`, `no-profile`, `lock`, `busy`, `locked`, `user-returned`, `foreground-refused` | `COULD-NOT-RUN` | tak (`lock`, `user-returned`: AD-21 bez zmian) |
| `no-build` | `COULD-NOT-RUN` | nie (ticket naprawczy) |
| `no-hardware:<rodzaj>`, `needs-person`, `not-selected`, `no-content` | `NOT-APPLICABLE` | nie |

**Wiersze `Get-StopReason` po zmianie** (pierwszy pasujący wygrywa; nowe wiersze po dzisiejszych):
- zmienione: `^the gate has [0-9]+ tiles?, so ` → `NOT-APPLICABLE no-content`; `a skip or next-episode button is showing` → `NOT-APPLICABLE no-content`; `^no title with [0-9]+ s left ` → `NOT-APPLICABLE no-content`; `^(F1|F4|F5|M1): .*\(foreground lock\)` → `COULD-NOT-RUN foreground-refused`.
- nowe (`Prefix`): `MediaStation.exe not found` → `COULD-NOT-RUN no-build`; `Moonlight.exe not found` → `NOT-APPLICABLE no-hardware:moonlight-client`; `no moonlight entry in the real apps.json` → to samo; `the Moonlight client was not found` → to samo; `msedge.exe not found` → `NOT-APPLICABLE no-hardware:edge`; `Edge is not installed` → to samo; `elevation refused` → `NOT-APPLICABLE needs-person`.
- nowy (`Pattern`): `^expected one MediaStation process, found ([2-9]|[1-9][0-9]+)\.` → `COULD-NOT-RUN busy`. `found 0.` i `found 1.` nie pasują: `FAIL`.

**Tabela „tekst albo sytuacja → para” w checkach** (decyzje 2026-12-13 (auto), plan 6.23, według AD-22):

| Sytuacja | Miejsca | Było (6.22) | Po 6.23 |
|---|---|---|---|
| bramka z za małą liczbą kafelków | dpad `steps-01-02:98`, pause `:2025`, playback `:380` | `NOT-APPLICABLE no-profile` | `NOT-APPLICABLE no-content` |
| konto bez bramki profili | dpad krok 2 (`NoGate`), screens krok 1 | `NOT-APPLICABLE no-profile` | `NOT-APPLICABLE no-content` (AD-22: `no-profile` tylko brak `profiles\netflix` do kopii) |
| przycisk pominięcia/następnego odcinka, brak tytułu z N s | pause stopy i część 5b, dpad 14 (R5) | `NOT-APPLICABLE busy` | `NOT-APPLICABLE no-content` |
| brak karty postępu albo tytułu w części | dpad 14 `:236`, screens 6, playback 2-5 | `NOT-APPLICABLE busy` | `NOT-APPLICABLE no-content` |
| luka odcinka przy `-EpisodePrompts` (brak karty, nie serial, brak przycisku intro, brak przycisku następnego odcinka) | dpad 15 | `NOT-APPLICABLE busy` | `NOT-APPLICABLE no-content` |
| dpad 15: brak API odtwarzacza do przewinięcia, nieznany czas trwania | dpad 15 | `NOT-APPLICABLE busy` | `FAIL` (fakt biegu); luki mieszane → `FAIL` |
| pause 9c2: luka `other title` (`Get-TitleLengthGap`) albo `no preview <video> on /browse` | pause | `NOT-APPLICABLE busy` | `NOT-APPLICABLE no-content`, gdy każda luka jest z tych dwóch; inaczej `FAIL` |
| pause 9c2: `no usable start`, `the open in the same document did not play`, `no pagePlayback with a title before Home`, `Back did not reach /browse`, `a new document before the answer to pause`, `the app window was not on top for Home` | pause | `NOT-APPLICABLE busy` | `FAIL` |
| pause 5b (wideo nie gra, brak paska z pierścieniem), 7 (brak trafienia w okno), 8 (wideo grywalne przed klawiszem), 8b (OK nie oddał kafelka, `returnTimeouts`) | pause | `NOT-APPLICABLE busy` | `FAIL` |
| dpad 17: Netflix dwa razy pokazał bramkę zamiast logowania (DW-113) | dpad | `NOT-APPLICABLE busy` | `FAIL`: to zachowanie serwisu, nie brak treści konta; żaden powód listy nie pasuje |
| osk: tekst z „(foreground lock)” (stopy F1, F4, F5, M1; części 6c, F4, F5) | osk | `COULD-NOT-RUN lock` | `COULD-NOT-RUN foreground-refused` (okna otwiera i podnosi check: Notepad, okno obce, okno klienta Moonlight) |
| osk: inne części (5b, 6b, 6d, 7 reopen, F5 bez drugiego okna i bez klawiatury, M3 okno klienta nie na pełnym ekranie) | osk | `NOT-APPLICABLE busy` | `FAIL` |
| brak trafienia w oknie minimalizacji | browserhost action 3, reload 2 i 3 | `COULD-NOT-RUN busy` | `FAIL` |
| `-NoSilentShellRaise` | foreground-report krok 2 | `NOT-APPLICABLE not-selected` | `FAIL` (AD-22 wprost) |
| `MediaStation.exe not found` | wszystkie checki ze stopem (lista w Code Map), e2e preflight, home-s10, moonlight-host | `FAIL` każdego kroku (moonlight-host: brak linii `STEP`) | `COULD-NOT-RUN no-build` |
| `Moonlight.exe not found`, `no moonlight entry ...`, `the Moonlight client was not found`, home-s10 `no -MoonlightHost` | moonlight-return, moonlight-host, osk M, audio-tiles, home-s10 restore | `FAIL` (home-s10: `no-hardware:moonlight-host`) | `NOT-APPLICABLE no-hardware:moonlight-client` |
| `msedge.exe not found`, `Edge is not installed` | adopt, errors, e2e preflight, smoke kod 14, hotfix-driver, supervise 10 i 12 | `FAIL` | `NOT-APPLICABLE no-hardware:edge` |
| `expected one MediaStation process, found N` | cdp-reset | `FAIL` | N ≥ 2: `COULD-NOT-RUN busy`; N = 0: `FAIL` |
| odmowa UAC | cdp-reset krok 3 i dalej | `FAIL` | `NOT-APPLICABLE needs-person` (pozycja `#3` ma już `needsPerson: true`) |
| odmowa `-InjectHome` nad edge (AD-8, DW-75) | home-s10 `s10-edge`, `s10-shell-top` | `FAIL` | `NOT-APPLICABLE needs-person` (jak cel pominięty przez `-InjectHome`) |
| supervise: krok nie dotyczy przez zajęty port, brak `profiles\netflix`, limit | supervise | `NOT-APPLICABLE busy`/`no-profile`/`limit` | `COULD-NOT-RUN` z tym powodem (wynik z tabeli) |
| kroki po stopie | każdy `Write-UnfinishedSteps` (pause, playback, screens, dpad, osk, browserhost, cdp-reset, release-package, audio-tiles, smoke) | `COULD-NOT-RUN <powód>` | wynik z tabeli dla powodu stopu |

**Zostają bez zmian:** zasób w użyciu → `COULD-NOT-RUN busy`; `foreground.lock` → `lock`; brak `profiles\netflix` → `no-profile`; parametry wywołania → `not-selected`; `Sunshine ... not reachable` / host nie odpowiada → `no-hardware:moonlight-host`.

**Dlaczego wynik po stopie bierze się z tabeli, a nie z parametru `-Result`.** Jeden wynik na powód, więc powód wyznacza wynik. Wszyscy wołający już podają powód stopu; zmiana jednego miejsca w module naprawia DW-496 we wszystkich checkach. Lokalne writery, które drukują `COULD-NOT-RUN <powód>` same (moonlight-host `:566`, supervise, home-s10, update, install, native-tracer, foreground-report, hotfix-driver), biorą wynik z `Get-StepReasonResult`; para w `Get-StepFieldProblems` łapie każde pominięte miejsce w self-testach.

**Kolejność commitów** (ticket jest duży; następna sesja zaczyna od ostatniego commitu): C1 moduł i jego przypadki → C2 rodzina Netflix (pause, playback, screens, dpad, dpad-verdict, audio-tiles, smoke) → C3 osk i `check-run-entries` → C4 browserhost, e2e, cdp-reset, foreground-report, native-tracer, hotfix-driver, supervise, moonlight-return, moonlight-host, home-s10 i reguła `reason-stop-wiring` → spis, próba i mutacje (bez commitu) → C5 schemat, `deferred-work.md` → bramka → zapis planu. Po C1 para w module czerwieni self-testy checków z C2-C4 do ich commitu; to jest oczekiwane. Pełny dowód jest po C4 (próba) i po C5 (bramka). Po każdym commicie uruchom self-testy checków tego commitu w obu edycjach i zapisz wynik.

## Verification

**Commands:**
- `npm ci` i `npm run contracts` w `web/` (raz, przed pierwszym `run-all-check-selftests`) -- expected: exit 0.
- Przed C1: `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- expected: exit 0; zapisz liczbę linii `^CASE (PASS|FAIL|SKIP) ` (baza).
- Po każdym commicie C2-C4: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/<check>.ps1 -SelfTest` i `pwsh -NoProfile -File tools/<check>.ps1 -SelfTest` dla każdego zmienionego checku z `-SelfTest`; dla `check-dpad-verdict.ps1` i `check-run-entries.ps1` ta sama para komend bez `-SelfTest` -- expected: exit 0.
- Po C4: `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` -- expected: exit 0, linie `CASE PASS` z Acceptance Criteria, liczba linii `CASE` ≥ baza.
- Po C4: `pwsh -NoProfile -File tools/run-all-check-selftests.ps1 -OutputDir $env:TEMP\mediastation-briefs\6.23-dev-selftests` -- expected: `SELFTESTS PASS`.
- Mutacje m1-m4 (Acceptance Criteria), każda cofnięta przez `git checkout -- <plik>`, potem `git diff --stat` -- expected: czerwone jak w AC, drzewo czyste.
- Spis AST (rozszerzenie spisu 6.22; zapisz wynik i liczby w Implementation Notes):
  ```powershell
  Import-Module ./tools/MediaStation.Checks.psm1 -Force
  $files = @(Get-ChildItem tools -Filter 'check-*.ps1') + @(Get-ChildItem tools/check-netflix-dpad, tools/check-osk-netflix -Filter '*.ps1')
  foreach ($f in $files) {
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($f.FullName, [ref]$null, [ref]$null)
    foreach ($c in $ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ceq 'Write-StepResult' }, $true)) {
      $e = @($c.CommandElements); $res = $null; $rea = $null
      for ($i = 1; $i -lt $e.Count - 1; $i++) { if ($e[$i] -is [System.Management.Automation.Language.CommandParameterAst]) { if ($e[$i].ParameterName -ceq 'Result') { $res = $e[$i + 1] }; if ($e[$i].ParameterName -ceq 'Reason') { $rea = $e[$i + 1] } } }
      $const = $res -is [System.Management.Automation.Language.StringConstantExpressionAst]
      $reaConst = $rea -is [System.Management.Automation.Language.StringConstantExpressionAst]
      $noRea = $null -eq $rea -or ($reaConst -and $rea.Value.Length -eq 0)
      if ($const -and @('NOT-APPLICABLE', 'COULD-NOT-RUN') -ccontains $res.Value -and $noRea) { 'NO-REASON {0}:{1}' -f $f.Name, $c.Extent.StartLineNumber }
      elseif ($const -and $reaConst -and $rea.Value.Length -gt 0 -and (Get-StepReasonResult -Reason $rea.Value) -cne $res.Value) { 'BAD-PAIR {0}:{1}' -f $f.Name, $c.Extent.StartLineNumber }
      elseif (-not $const) { 'DYNAMIC {0}:{1}' -f $f.Name, $c.Extent.StartLineNumber }
    }
  }
  ```
  -- expected: 0 `NO-REASON` i 0 `BAD-PAIR` w checkach (trafienia w przypadkach ujemnych `check-checks-module.ps1` nazwane); liczba `DYNAMIC` na plik zapisana.
- `git grep -n -E "Stop-CouldNotRun[^#]*MediaStation\.exe not found" -- tools` i to samo dla `msedge\.exe not found|Edge is not installed|Moonlight\.exe not found|no moonlight entry` -- expected: każde trafienie ma odpowiedni `-StepReason` (albo `-NotApplicableReason`); lista w planie. `throw "MediaStation.exe not found` w `tools/check-*.ps1`: 0 trafień.
- `git grep -n -E "no-content|foreground-refused|no-build" -- tools/coverage-map.schema.md` -- expected: trzy trafienia w linii listy powodów.
- Bramka raz po C5: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 6.23` w tle, limit ≥ 45 min (ok. 1200 s na ALDER plus czekanie na mutex), cały wynik do `%TEMP%\mediastation-briefs\6.23-dev-test-<k>.log` -- expected: ostatnia linia `GATE PASS`; `DOTNET passed=<n> failed=0` (bramka biegnie z `--filter "Category!=Desktop"`); `MAP covered=<a> live-only=<b> gap=0`, `covered` ≥ 33; zapisz linie `DOTNET`, `RUNNER`, `MAP`.
- `dotnet test --filter "Category!=Desktop"` biegnie w bramce; osobno tylko po zmianie kodu .NET (ten ticket go nie zmienia).

**Live (not-applicable: live checks off):**
- Żywy bieg każdego zmienionego checku na ALDER albo UM760 (`tools/check-*.ps1` bez `-SelfTest`), który pokazałby nowe linie `STEP` na prawdziwym koncie, z prawdziwym brakiem klienta Moonlight, Edge albo builda i z prawdziwym monitem UAC: `not-applicable`, powód `live checks off`. Dowodem są self-testy, przypadki modułu, spis AST i bramka.
- Przypadki pulpitu `check-checks-module.ps1` (bez `-NoDesktop`) i testy `Category=Desktop`: `not-applicable`, powód `live checks off`.

## Open

- Dla Winstona albo Epic Leada (bez zmiany w tym tickecie): stopy `no progress-card on /browse, so no title starts` (pause `:2474`, playback `:721`, audio-tiles `:1580`) zostają `FAIL`, a części z brakiem karty postępu (dpad 14, screens 6) dostają `no-content`. Tabela 6.22 dała stopom `FAIL` (porażka produktu), a ticket (b) ich nie wymienia. Jeden wiersz `Get-StopReason` wyrówna je, jeśli AD-22 uzna brak karty za brak treści konta.
- dpad 17 (DW-113: Netflix pokazuje bramkę zamiast logowania) daje teraz `FAIL` w żywym biegu, dopóki serwis tak robi. Jeśli Epic Lead woli `excluded` albo `live-only` w mapie, to zmiana mapy po 6.7 (pole `excluded`), nie tego ticketu.
- DW-497 i DW-498 zostają otwarte (Update w C5).

## Auto Run Result

Etap dev (bmad-build-auto, trasa `full`, przegląd `thorough`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), 2026-12-13, baza `242fe9d5121ec58a613750674b2066387f361aef`, HEAD kodu `74cf90ac`.

- **Wynik:** wszystkie zadania wykonane. Moduł ma trzy powody (`no-content`, `foreground-refused`, `no-build`), jedną tabelę „powód → wynik” (`Get-StepReasonResult`) i sprawdzenie pary w `Get-StepFieldProblems`; `Write-UnfinishedSteps` bierze wynik z tabeli; `Get-StopReason` ma nowe i zmienione wiersze. 29 checków przeszło na tabelę „tekst → para” (Design Notes). Reguły AST `reason-stop-wiring` i `result-string-wiring` (z mutacjami) pilnują stopów i łańcuchów `WYNIK:powód`. `coverage-map.schema.md` opisuje powody i regułę „jeden wynik na powód”.
- **Pliki:** `tools/MediaStation.Checks.psm1` (tabela, para, `Get-StepReasonResult`, wiersze), `tools/check-checks-module.ps1` (przypadki, reguły R7 i R8), `tools/check-netflix-{pause,playback,screens,dpad}.ps1`, `tools/check-netflix-dpad/verdict.ps1`, `tools/check-dpad-verdict.ps1`, `tools/check-audio-tiles.ps1`, `tools/check-smoke.ps1`, `tools/check-osk-netflix.ps1` i `check-osk-netflix/{foreground,moonlight-ui}.ps1`, `tools/check-run-entries.ps1`, `tools/check-browserhost-{action,adopt,cdp-reset,e2e,errors,reconnect,reload,restart,tracer}.ps1`, `tools/check-foreground-report.ps1`, `tools/check-native-tracer.ps1`, `tools/check-hotfix-driver.ps1`, `tools/check-supervise.ps1`, `tools/check-moonlight-{return,host}.ps1`, `tools/check-home-s10.ps1`, `tools/coverage-map.schema.md`, `deferred-work.md`.
- **Commity:** `0b35831c` (C1), `b0449e4e` (C2), `2e7e37d3` (C3), `1a8fd926` (C4), `c59f1e69` (C5), `74cf90ac` (poprawki przeglądu), potem ten plan.
- **Przegląd:** 29 znalezisk — high 0, medium 9, low 12, false 8, maybe-false 0. Poprawki (patch): 7 wpisów po przyczynie (home-s10 `no-build` przed czekaniem na lock, ułamek sekundy w luce intro dpad 15, reguła `result-string-wiring` dla playback i screens, reguła R7 dla cdp-reset, funkcja `Get-RestoreSkipTargets`, wcięcie w audio-tiles, zdanie w DW-495): medium 4, low 3. Odroczone: DW-497 (istniejący, Update) i nowy `DW-NEW-6.23-1` (medium: teksty luk dpad 14 i 15, pause 9c2 i gałęzie „brak trafienia” action i reload bez testu na prawdziwych tekstach). Odrzucone z powodem w Review Triage Log: B1/E2/O1 (STEP `FAIL` obok niezmienionego `VERDICT` to wymóg AD-22 i planu), B2, B4, B7a-c (decyzje planu), B10 (AD-22 już w architekturze), B12, E4, E6 (zero procesów zostaje `FAIL` w planie), O2.
- **Follow-up review recommended: `true`.** Przegląd załatał cztery wpisy `medium` (próg to dwa): stop `no-build` home-s10 przed czekaniem na lock (kod wyjścia 2 zamiast 1), regex ułamka w luce intro, reguła `result-string-wiring`, reguła R7 dla cdp-reset. Niezweryfikowane ryzyko: żadna z tych zmian nie była uruchomiona na żywym koncie ani z prawdziwym UAC (live checks off); dowodem są przypadki, mutacje i bramka. Poprawione wpisy: medium 4, low 3.
- **Weryfikacja:** Verification record w Implementation Notes (komendy, exit, commit). Moduł `-NoDesktop` pwsh i 5.1: 260 `CASE`, 0 `CASE FAIL` (baza 252). `run-all-check-selftests.ps1`: `SELFTESTS PASS` (476,5 s). Spis AST: 0 `NO-REASON` i 0 `BAD-PAIR` poza przypadkami ujemnymi modułu. Mutacje m1-m4 czerwone i cofnięte. Bramka raz na `74cf90ac`: `GATE PASS`, `DOTNET passed=6439 failed=0 skipped=0 desktopExcluded=110`, `RUNNER dotnet passed=3812 failed=0`, `MAP covered=33 live-only=252 gap=0`. Log: `%TEMP%\mediastation-briefs\6.23-dev-test-1.log`. Żywe sprawdzenia `not-applicable`, powód `live checks off`.
- **DW:** zamknięte DW-495, DW-496, DW-499; DW-497 i DW-498 otwarte z Update; nowy `DW-NEW-6.23-1` (medium). Czerwonego z zewnątrz nie było.
- **Ryzyka:** kod wyjścia stopu `MediaStation.exe not found` w `check-home-s10.ps1` zmienił się z 1 na 2 (jak w innych checkach); gałęzie action 3 i reload 2 i 3 (`FAIL`) i ścieżki cdp-reset (`busy`, `needs-person`) nie mają testu biegu, tylko reguły AST.