---
id: 36
type: bug
title: "Testy L3 Edge `login.html` (termin 10 s zegara strony) i `watch-skip-intro.html` (`Page.navigate`) są czerwone na runnerze CI"
parent: backlog
covers: []
after: []
assignee: ""
refined: true
hitl: false
risk: medium
severity: P1
tracker_id: "MED-146"
remote: "nimbalyst://MED-146"
tracker_status: in-progress
---

# Testy L3 Edge `login.html` (termin 10 s zegara strony) i `watch-skip-intro.html` (`Page.navigate`) są czerwone na runnerze CI

## Description

**Priorytet wysoki.** Bramka `ci.yml` na `origin/master` jest czerwona: krok `npm-test-edge` pada na runnerze GitHub, a lokalnie na ALDER przechodzi. Przez to pada też `coverage-map` (`check-netflix-screens#8`: zmapowany test L3 nie przeszedł). `release.yml` biegnie tą samą bramką, więc czerwony `npm-test-edge` blokuje każde wydanie, także `v0.4.0-dev.3`. To pierwszy bieg CI, którego bramka zawiera `npm-test-edge` (bramka `v0.4.0-dev.2` go nie miała). Po poprawce testy L3 `login.html` i `watch-skip-intro.html` są zielone na wolnej, obciążonej maszynie, bez ponawiania przypadku i bez zmiany tego, co testy sprawdzają w produkcie. Ticket zaczyna się od znalezienia przyczyny w logach CI i w kodzie harnessu, potem usuwa przyczynę.

Ticket jest gotowy w chwili merge do `master`. Dowód na runnerze to bieg CI następnego pushu na `origin/master`, który Program Lead robi po merge; ten bieg nie jest warunkiem zamknięcia ticketu. Gdy będzie czerwony na tych samych testach, Program Lead otwiera nowy ticket.

## Reproduction

1. Dowód z CI: `ci.yml` dla commitu `b6d169c7f55849a7e506fd1a9a5ff86c690c5a77`, bieg https://github.com/fpiechowski/mediastation/actions/runs/48968758560, job `gate`, krok „Run the gate” (`./tools/run-gates.ps1 -Ref ci`). Runner: obraz `windows-2025-vs2026` 20261207.335.1, Edge 158.0.4370.61 (krok „Show the Edge version”). Zielone: .NET (6408), vitest (2476), node (131), self-testy (5138), checks.
2. Próba 1: `FAIL npm-test-edge` (vitest-edge: 107 zielonych, 4 czerwone) i przez to `FAIL coverage-map` (`check-netflix-screens#8`). Czerwone są 4 przypadki suity „L3 browsing: login.html” w `web/page/edge/netflix-browsing.edge.test.ts` (linie 493–549):
   - „reports the screen error as a root screen only after the term of 10 s of the page clock”
   - „puts the ring on the continue button after the term with no key and has none before it”
   - „answers none to the arrows before the term and after it, and keeps the ring after it”
   - „does not handle Back before the term and after it”

   Błąd każdego: `no page message for the predicate in 15000 ms; got: hello, backResult` (`web/page/edge/harness.ts`, około linii 780). Każdy przypadek czeka na wiadomość `screen` po `advancePageClock(current, 11_000)` (CDP `Emulation.setVirtualTimePolicy`, `advance`). Budżet wygasa, a strona nie wysyła `screen {error, root: true}`.
3. Próba 2 (`gh run rerun 48968758560 --failed`): te same 4 przypadki oraz `netflix-watch.edge.test.ts > L3 watch: watch-skip-intro.html > puts the ring on the prompt with no key, says none on up and clicks the prompt once on OK` z błędem `cdp timeout: Page.navigate` (`tools/cdp.mjs`, około linii 302). Znowu `FAIL coverage-map`.
4. Lokalnie na ALDER (Edge 159.0.4402.55, headless na fixturach, główny checkout na tym samym commicie): `npm run contracts`, `npm run build:page`, potem `npx vitest run --config vitest.edge.config.ts page/edge/netflix-browsing.edge.test.ts -t "login.html"`: 4 zielone w 4,4 s.
5. Actual: 4 przypadki `login.html` czerwone na runnerze w obu próbach w tym samym miejscu; `watch-skip-intro.html` czerwony w jednej z dwóch prób. Expected: zielone na każdej maszynie, także wolnej i obciążonej.

## Cause Hypothesis

Przyczyna nie jest znana; builder ustala ją z logów CI, zanim cokolwiek zmieni. Kandydaci:

- **Termin liczony od innego punktu niż zegar testu.** `advancePageClock` (`web/page/edge/page-steps.ts`) przesuwa zegar strony do wartości bezwzględnej (11 000 ms od startu dokumentu), a runtime strony może liczyć termin 10 s od chwili, w której zobaczył ekran logowania (po wstrzyknięciu skryptu i pierwszych odczytach DOM). Na wolnym runnerze ta chwila może przypadać później niż 1 s zegara strony, więc 11 000 ms nie mija terminu. Na szybkim ALDER mija.
- **Wersja Edge.** Edge 158 na runnerze i Edge 159 na ALDER mogą inaczej obsługiwać wirtualny czas (`Emulation.setVirtualTimePolicy`, `virtualTimeBudgetExpired`) albo timery strony w czasie pauzy.
- **Timer fixture `login.html`.** Fixture albo runtime może startować timer, którego wirtualny czas nie obejmuje (np. timer w innym kontekście niż ten, który pauzuje polityka).
- **`watch-skip-intro.html`:** `Page.navigate` nie odpowiada w limicie klienta CDP na wolnym runnerze. Może to być ten sam problem (Edge zostaje w stanie z wcześniejszego przypadku) albo osobny limit, za krótki dla zimnego startu. Builder ustala, czy to jedna przyczyna, czy dwie.

## Acceptance Criteria

1. **Przyczyna jest nazwana z dowodem**
   **Given** bieg 48968758560 (obie próby: `gh run view 48968758560 --log-failed` i log joba `gate` każdej próby) oraz kod harnessu (`web/page/edge/harness.ts`, `web/page/edge/page-steps.ts`, `tools/cdp.mjs`), testy i fixture `login.html`
   **When** builder pisze plan
   **Then** plan nazywa przyczynę czerwonych przypadków `login.html` i, osobno, przyczynę `cdp timeout: Page.navigate` w `watch-skip-intro.html`, każdą z cytatem z logu CI lub z pomiarem na ALDER, który ją odtwarza (np. spowolniony start strony albo obciążenie CPU)
2. **Przypadki są stabilne na wolnej, obciążonej maszynie**
   **Given** 4 przypadki suity „L3 browsing: login.html” i przypadek „L3 watch: watch-skip-intro.html” z reprodukcji
   **When** biegną lokalnie i pod obciążeniem CPU (patrz `verify`)
   **Then** wszystkie są zielone w każdym biegu; poprawka jest deterministyczna, bez ponawiania przypadku lub kroku i bez dłuższego czekania, które ukrywa błąd; gdy zmienia się budżet czasu (wirtualnego lub zegarowego), plan podaje powód wynikający z przyczyny z kryterium 1
3. **Test dowodzi poprawki**
   **Given** poprawka
   **When** warunek przyczyny jest wymuszony na ALDER (np. opóźniony start runtime strony, obciążenie CPU, atrapa wolnej odpowiedzi CDP)
   **Then** na kodzie sprzed poprawki co najmniej jeden test pada na asercji (nie na błędzie kompilacji), a po poprawce przechodzi; gdy stanu „przed” nie da się odtworzyć, plan zapisuje powód i dowód zastępczy
4. **Asercje o produkcie bez zmian**
   **Given** diff ticketu
   **When** go przeglądamy
   **Then** testy dalej sprawdzają to samo zachowanie strony: brak ekranu, ringu i obsługi Back przed terminem 10 s, ekran `error` jako `root` po terminie, ring na przycisku „continue”, `none` na strzałkach, prompt `skip intro`; asercja zmienia się tylko wtedy, gdy plan pokazuje, że sama była błędna
5. **Bramka i mapa pokrycia przechodzą**
   **Given** gałąź ticketu
   **When** `npm run test:edge` w `web/` i raz `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` biegną na ALDER
   **Then** oba są zielone (`GATE PASS`), a `coverage-map` ma `check-netflix-screens#8` jako `covered`
6. **Bramka nie jest słabsza**
   **Given** `ci.yml`, `release.yml` i `tools/run-gates.ps1`
   **When** ticket jest gotowy
   **Then** krok `npm-test-edge` dalej biegnie w obu workflow i jego czerwony wynik dalej zatrzymuje bramkę; żaden przypadek nie jest pominięty ani oznaczony jako dozwolony błąd
7. **Lub: poprawka w testach nie jest potrzebna, z dowodem**
   **Given** reprodukcja
   **When** przyczyną jest środowisko runnera, a nie kod (np. wada konkretnej wersji Edge)
   **Then** plan pokazuje dowód, a ticket zmienia tylko to, co pozwala bramce przejść bez osłabienia (kryterium 6), np. przypięcie lub sprawdzenie wersji Edge w CI; to zastępuje 2 i 3

## Verification

- `verify`: na bieżącej maszynie (zapisz jej nazwę w planie) w `web/`: `npm run contracts`, `npm run build:page`, `npm run build:shell`, potem `npx vitest run --config vitest.edge.config.ts page/edge/netflix-browsing.edge.test.ts -t "login.html"` i ten sam bieg dla `page/edge/netflix-watch.edge.test.ts -t "watch-skip-intro.html"`, każdy co najmniej 5 razy; potem `npm run test:edge` raz. Obciążenie bez aplikacji, Edge z oknem i żywych sprawdzeń: równolegle do biegów N procesów PowerShell z pętlą `while ($true) { }` (N = liczba rdzeni logicznych), te same biegi co najmniej 5 razy, potem zatrzymaj procesy. Edge tylko `--headless=new` na fixturach (AD-18, AD-19; dozwolony przy wyłączonych live checks). Czerwona asercja przed poprawką: patrz kryterium 3. Raz `dotnet test --filter "Category!=Desktop"` tylko wtedy, gdy diff dotyka .NET. Bramka: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` raz, w tle, z limitem co najmniej 45 min, `GATE PASS`.
- Dowód na runnerze: bieg CI następnego pushu na `origin/master`, który Program Lead robi po merge. Nie jest punktem planu tego ticketu (ticket jest gotowy przy merge).
- Żywe punkty planu: `not-applicable`, powód `live checks off`.

## References

- parent — brak (backlog)
- ci — https://github.com/fpiechowski/mediastation/actions/runs/48968758560 (commit `b6d169c7f55849a7e506fd1a9a5ff86c690c5a77`, job `gate`, krok „Run the gate”, próby 1 i 2)
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-18 („Warstwy testów według zasobu i granica konta serwisu”), AD-19 („Kontrakt strony w headless Edge (L3) i jeden klient CDP narzędzi”)
- test — web/page/edge/netflix-browsing.edge.test.ts, suita „L3 browsing: login.html”; web/page/edge/netflix-watch.edge.test.ts, suita „L3 watch: watch-skip-intro.html”
- fixture — web/page/drivers/netflix/fixtures/login.html, web/page/drivers/netflix/fixtures/watch-skip-intro.html
- harness — web/page/edge/harness.ts (czekanie na wiadomość strony), web/page/edge/page-steps.ts (`advancePageClock`), tools/cdp.mjs (limit odpowiedzi CDP)
- workflow — .github/workflows/ci.yml, .github/workflows/release.yml (krok „Show the Edge version”, bramka)
- coverage — tools/coverage-map.json, `check-netflix-screens#8`

## Notes

- Decision: priorytet wysoki, `severity: P1`: czerwona bramka na `origin/master` blokuje każde wydanie, a ponowny bieg nie pomaga (obie próby czerwone) (2026-12-12 (auto), polecenie Program Lead).
- Decision: ryzyko `medium`: zmiana w harnessie lub testach L3 i może w CI, nie w logice produkcyjnej; błędna poprawka zostawia bramkę czerwoną albo ukrywa regresję kontraktu strony (2026-12-12 (auto)).
- Decision: ticket jest gotowy przy merge; bieg CI po pushu robi Program Lead i nie jest kryterium (2026-12-12 (auto), polecenie Program Lead).
- Decision: `hitl: false`; żywe punkty `not-applicable`, powód `live checks off`; headless Edge na fixturach jest dozwolony (2026-12-12 (auto)).
- Decision: zakres obejmuje oba objawy (`login.html` i `Page.navigate` w `watch-skip-intro.html`), bo oba padają w tym samym kroku bramki na tym samym runnerze; gdy przyczyny są różne i druga jest duża, builder zapisuje ją pod Open jako nowy ticket zamiast budować ją tutaj (2026-12-12 (auto)).
- Assumption: CI już loguje wersję Edge (krok „Show the Edge version” w `ci.yml` i `release.yml`). Przypięcie wersji Edge to podpowiedź, nie decyzja: tylko gdy przyczyną jest wersja (2026-12-12 (auto)).
- Open question: czy limit `Page.navigate` w `tools/cdp.mjs` i limit 15 000 ms w `harness.ts` są dobrane do zimnego startu Edge na runnerze; odpowiedź idzie do planu.
