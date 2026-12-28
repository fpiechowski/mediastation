---
id: 66
type: bug
title: "CI jest czerwone: test adopcji zakłada brak praw administratora, a harness L3 zgłasza żądanie zamkniętego okna"
parent: backlog
after: []
refined: true
hitl: false
severity: P1
risk: low
tracker_id: "MED-239"
remote: "nimbalyst://MED-239"
tracker_status: in-progress
---

# CI jest czerwone: test adopcji zakłada brak praw administratora, a harness L3 zgłasza żądanie zamkniętego okna

## Description

Priorytet wysoki (P1), 2026-12-27 (auto). Zlecił Program Lead.

Bieg CI 52159626217 (`ci`, `master` `3a73d68e`, runner Windows GitHuba) ma dwa czerwone testy. Poprzedni zielony bieg: `dd67299a` (2026-12-25). Bramki na ALDER były zielone. Są dwie przyczyny, obie w testach, nie w produkcie:

- **Prawa procesu.** `NativeAdoptionProcessTests.A_new_host_adopts_the_running_program_by_its_path_and_arguments` oczekuje na sztywno `Elevated = False`. Runner działa z prawami administratora, więc proces potomny testu też je ma i host słusznie zgłasza `True`.
- **Wyścig w harnessie L3.** W przypadku o oknie strony (`web/page/edge/website.edge.test.ts`) Edge prosi o `favicon.ico` okna. `Page.close` zamyka okno, zanim harness odpowie na żądanie. Harness zapisuje odrzuconą odpowiedź w `run.errors`: `opened page https://site.l3.invalid/favicon.ico: cdp closed`.

Ticket zmienia tylko testy i harness testów. Buduje się przed bramą profili (65).

## Reproduction

1. Uruchom `dotnet test MediaStation.slnx --filter "Category!=Desktop"` w procesie z prawami administratora. Test adopcji pada: `AppWindowAttached.Elevated` oczekiwane `False`, otrzymane `True`. Na ALDER (bez tych praw) test jest zielony.
2. Wymuś kolejność w harnessie L3: żądanie okna czeka na odpowiedź, a okno się zamyka. `run.errors` dostaje wpis `opened page …: cdp closed`. Bez wymuszenia błąd zależy od czasu.

Dowód: log biegu CI 52159626217 (`dotnet-test.log`, `npm-test-edge.log`). Ta sesja nie uruchomiła testów (ALDER, bez praw administratora); przyczynę potwierdza kod.

## Cause Hypothesis

Test adopcji zakłada prawa zwykłego użytkownika w obu porównaniach faktu `AppWindowAttached` (start i adopcja). `attachOpened` w `web/page/edge/harness.ts` śledzi odpowiedź na żądanie okna jak każde inne wywołanie i nie odróżnia kanału, który się zamknął z oknem.

## Acceptance Criteria

1. **BUG-01: Prawa procesu testu**
   **Given** proces testu z prawami administratora albo bez nich
   **When** biegnie test adopcji
   **Then** oczekiwane `Elevated` w obu porównaniach to prawa procesu testu, zmierzone niezależnie od `ProcessElevation` (wzór: `ProcessElevationTests`)

2. **BUG-02: Zamknięte okno nie jest błędem**
   **Given** żądanie okna otwartego przez stronę, na które harness jeszcze nie odpowiedział
   **When** okno znika i dlatego kanał się zamyka
   **Then** `run.errors` nie dostaje wpisu o tym żądaniu, bez względu na to, czy harness najpierw widzi zamknięcie kanału, czy zniknięcie okna

3. **BUG-03: Inny błąd kanału zostaje błędem**
   **Given** kanał okna, którego nikt nie zamknął
   **When** kanał się zamyka (`cdp closed`), wywołanie przekracza limit albo Edge odpowiada błędem
   **Then** `run.errors` ma wpis o tym wywołaniu

4. **BUG-04: Test wymusza kolejność**
   **Given** nowy test harnessu, który wstrzymuje odpowiedź i zamyka okno
   **When** biegnie na starym harnessie
   **Then** jest czerwony na asercji, a na nowym zielony; przypadek negatywny (BUG-03) jest zielony

5. **BUG-05: Ta sama przyczyna w innym miejscu**
   **Given** testy z `Category!=Desktop` i śledzone wywołania na kanale otwartego okna
   **When** build je przegląda
   **Then** plan wymienia miejsca z tą samą przyczyną i poprawia tylko je (albo zapisuje, że innych nie ma)

## Verification

Na bieżącej maszynie (ALDER; zapisz nazwę w planie): oba testy zielone; `dotnet test MediaStation.slnx --filter "Category!=Desktop"` raz, zielony; w `web/` po `npm run contracts` i `npm run build:shell`: `npm run test:edge` raz, zielony; nowy test harnessu czerwony na starym harnessie (nazwa testu i komunikat asercji w planie). Pełną bramkę uruchamia Backlog Lead przed scaleniem. Żywe punkty: `not-applicable`, powód `live checks off`.

Po scaleniu (nie blokuje ticketu): na ALDER testy biegną bez praw administratora, więc wartość `True` z BUG-01 potwierdza dopiero zielony bieg CI po pushu użytkownika. Do tego czasu nie ma też dowodu czerwonego testu adopcji poza logiem biegu 52159626217.

## Boundaries

- Poza ticketem: `src/`, `tools/`, `.github/`, zachowanie okien kafelka, `deferred-work.md`.
- Zakazy: nie wyciszaj testu, nie dodawaj ponowień, nie pomijaj testu na CI, nie filtruj żądania `favicon` po nazwie.
- Konflikt: gałąź ticketu 2.13 (epic-wlasne-kafelki) zmienia `web/page/edge/website.edge.test.ts`. Nie zmieniaj istniejących przypadków w tym pliku bez potrzeby; nowy przypadek jest mały.

## References

- parent — brak (backlog)
- code — tests/MediaStation.App.Tests/NativeAdoptionProcessTests.cs (oba porównania `AppWindowAttached`)
- code — tests/MediaStation.App.Tests/ProcessElevationTests.cs (`administrator`)
- code — web/page/edge/harness.ts (`track`, `attachOpened`)
- code — web/page/edge/website.edge.test.ts (przypadek „a window that the page opened …”)

## Notes

- Decision (2026-12-27 (auto), Sofia): jeden ticket na dwie przyczyny, bo obie blokują zielone CI i obie są w testach. `risk: low`, `hitl: false`.
- Decision (2026-12-27 (auto), Sofia): kryteria mówią, co ma być prawdą; sposób wykrycia, że okno znikło, i miejsce nowego testu wybiera build.
