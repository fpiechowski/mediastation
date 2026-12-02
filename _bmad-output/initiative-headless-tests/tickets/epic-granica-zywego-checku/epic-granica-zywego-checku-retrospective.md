---
epic: epic-granica-zywego-checku
date: 2026-12-02
verdict: accepted-with-open-items
criteria: declared
headless: true
---

# Retrospektywa: epic-granica-zywego-checku

Bieg: `bmad-retrospective -H`, ALDER (`COMPUTERNAME` = ALDER, płyta `B760 Pro RS/D4`), 2026-12-02, HEAD `e7ab6e5`. Żywe checki wyłączone: retro tylko czyta pliki, uruchamia grep i parsowanie TOML. Nie uruchamia aplikacji, Edge, `tools/check-*` ani niczego na koncie Netflix.

## Epic summary

Epika: `_bmad-output/initiative-headless-tests/tickets/epic-granica-zywego-checku/` (pierwsza epika inicjatywy `initiative-headless-tests`, `covers: [R3]`). Cel: tylko dokumentacja. `AGENTS.md` i `fp-lead-core` mają mówić, że headless Edge L3/L4 na fixture'ach nie jest żywym checkiem.

| Ref | Tytuł | status / state | Plan | Zakres planu (baseline → koniec) |
|-----|-------|----------------|------|----------------------------------|
| 1.1 | AGENTS.md: headless Edge na fixture'ach nie jest żywym checkiem | done / done | `tickets/story-agents-md-headless-edge-na-fixture-ach-nie-jest-zywym-checki-plan.md` | `9c0557e..f9a7351` (zapisany baseline → baseline planu 1.2) |
| 1.2 | fp-lead-core: ta sama granica w skillu i w konfiguracji projektu | done / done | `tickets/story-fp-lead-core-ta-sama-granica-w-skillu-i-w-konfiguracji-proje-plan.md` | `f9a7351..e7ab6e5` (koniec wywnioskowany, zob. niżej) |

- `pending_tickets`: puste. Żaden ticket nie stoi na `built`.
- Cięcie zakresu 1.2: zakres `f9a7351..e7ab6e5` zawiera też merge `9c3c423` (backlog-26: `web/page/drivers/netflix/*`, `_bmad-output/backlog/*`) i `6872bfc`. Te commity nie należą do epiki; retro ich nie analizuje. Commity epiki w tym zakresie: `daa03ca`, `6fa5c9d`, merge `b1f9510`, `e7ab6e5`.
- Commity ticketów: 1.1 — `f62a401` (zmiana `AGENTS.md`, 1+/1−), `b6fed77`, `aa3540e`, merge `49062db`, `89558bf`, `31a221e`. 1.2 — `f9a7351` (plan), `daa03ca` (trzy pliki, 19+/11−), `6fa5c9d`, merge `b1f9510`, `e7ab6e5`.
- Pliki produktu epiki (`git diff 9c0557e e7ab6e5`, bez `_bmad-output` i bez backlog-26): `AGENTS.md`, `.agents/skills/fp-lead-core/references/sessions.md`, `.agents/skills/fp-lead-core/customize.toml`, `_bmad/custom/fp-lead-core.toml`. Bez kodu.
- `git_evidence.py`: 1.1 — 7 commitów, 1 merge, 1 zmierzony; 1.2 — 11 commitów (4 epiki), 2 merge, 2 zmierzone. Brak `binary_revisions`.

### Inwentarz dowodów

| Dowód | Jest? | Źródło |
|-------|-------|--------|
| Plik epiki (Done when, Boundaries, Notes) | tak | `epic-granica-zywego-checku.md` |
| Wpisy ticketów (`description`, `verify`) | tak | `tickets/tickets.toml` |
| Story files | nie ma (wpisy nie były pull'owane); wymagania są w `tickets.toml` | — |
| Plany z Review Triage Log i Verification | tak, oba | `tickets/*-plan.md` |
| Metryki builda | tak, oba tickety | `build-metrics.jsonl` |
| Logi merge checków | tak | `%TEMP%\mediastation-briefs\1.1-merge-dotnet.log`, `1.2-merge-dotnet.log` |
| Briefy etapów i stan Epic Leada | tak | `%TEMP%\mediastation-briefs\1.1-ticket.md`, `1.2-dev.md`, `epic-granica-zywego-checku-state.md` |
| Transkrypcje sesji | nie czytane; analiza procesu idzie z handoffów, briefów i metryk | — |
| Poprzednie retro | nie ma: to pierwsza epika inicjatywy (`tickets.py status`, kolejność `epics`) | — |

## Findings

### Uzgodnienie specyfikacji z wykonaniem (spec-to-implementation)

- **S1. Done when 1 i 2 spełnione we wszystkich czterech miejscach.** Każdy plik ma po jednym wystąpieniu każdego elementu reguły: `--headless=new`, „L3 and L4”, „on fixtures”, „no Netflix account”, foreground, `account-read`, `account-manual`, „with a window”, AD-18 (grep po złączeniu linii komentarza). Źródła: `AGENTS.md:49`, `.agents/skills/fp-lead-core/references/sessions.md:35`, `.agents/skills/fp-lead-core/customize.toml:41-52`, `_bmad/custom/fp-lead-core.toml:14-24`. Zakaz `tools/check-*`, aplikacji i konta Netflix zostaje. Wartości `live_checks` bez zmian (`tomllib`: `True` w skillu, `False` w projekcie, exit 0). Dyspozycja: accept.
- **S2. Outcome epiki osiągnięty tylko w granicy epiki.** Outcome: „Ticket z testem L3 nie łamie przełącznika żywych checków”. Ticket Lead pisze briefy etapów z `.agents/skills/fp-ticket-lead/SKILL.md:21` („no stage runs the app, Edge, …”), a `.agents/skills/fp-verification/SKILL.md:20` mówi „you launch no app, no Edge”. Oba bez wyjątku. Dopóki tak jest, brief etapu dev ticketu L3 nadal zabrania headless Edge. Sofia wyłączyła te pliki z epiki (Decision 2026-12-02 (auto), wpis 1.2 i Notes epiki); plan 1.2 ma je w `deferred`. Dyspozycja: defer, ale przed pierwszym ticketem, który woła `test:edge` (`epic-bramka-i-ci`, `after` w `tickets.py status`). Lekcja: granica epiki „tylko `AGENTS.md` i `fp-lead-core`” była węższa niż Outcome; cięcie powinno liczyć każdy plik, z którego Lead pisze brief.
- **S3. Brzmienie różni się w szczegółach, treść jest ta sama.** `AGENTS.md:49` podaje pełną ścieżkę architektury i „A session may launch it also while live checks are off”; `sessions.md:35` i komentarze mówią „AD-18 and AD-19 of the architecture” i „so the session may launch it”. Decyzja planu 1.2 (Design Notes, (auto)): linia briefu ma zostać krótka. Dyspozycja: accept (zapisane, żeby kolejne retro tego nie zgłaszały).

### Szwy między ticketami i soczewki diffu

- **B1. Działające Leady nadal piszą starą linię `Live checks: off`.** Brief tej sesji retro (Epic Lead, 2026-12-02 20:41, po merge'u `b1f9510`) mówi „no app, no Edge, nothing on the Netflix account”, bez wyjątku. Briefy `1.1-ticket.md:12` i `1.2-dev.md:12` mają „does not launch the app or Edge” (napisane przed merge'em 1.2, więc to oczekiwane). Sesja Leada czyta `sessions.md` na starcie i nie widzi późniejszej zmiany skilla. Initiative Lead i Program Lead tej inicjatywy działają od przed epiką, więc brief następnego Epic Leada może przenieść starą linię. Dyspozycja: fix now (akcja A2). Lekcja: zmiana skilla Leada działa tylko w nowych sesjach; Lead, który ją scalił, czyta plik ponownie przed następnym briefem.
- **B2. Reguła „test, który potrzebuje desktopu” może objąć headless Edge.** `sessions.md:35` i `customize.toml:48-49` definiują taki test jako „opens a real window or an app, or takes the foreground”; `fp-ticket-lead/SKILL.md:21` tak samo. Headless Edge uruchamia `msedge.exe`, więc czytelnik może uznać go za „an app” i wyłączyć test L3 filtrem `merge_checks`. `AGENTS.md:50` mówi tylko o cesze xUnit `Desktop` i nie ma tej dwuznaczności. Dyspozycja: defer, razem z S2 (ten sam ticket). Waga: low.
- **B3. Polecenie AC w planie 1.1 nie działało.** `git diff --stat … ':!_bmad-output'` dało exit 128 (`Unimplemented pathspec magic '_'`); dev użył `':(exclude)_bmad-output'` (plan 1.1, tabela Record). Plan 1.2 od razu użył formy `:(exclude)`. Dyspozycja: accept (lekcja zadziałała już w epice). Opcjonalnie pitfall w `AGENTS.md` przez `bmad-project-context` (akcja A5).
- **B4. Odrzucone niskie ustalenia 1.1.** Dwa `deferred` planu 1.1 (styl STE; jawne warunki wyjątku: profil tymczasowy, port, tylko headless) Epic Lead odrzucił (Decision 2026-12-02 (auto), wpis 1.2, commit `31a221e`). Retro sprawdziło: ticket 1.2 skopiował to samo brzmienie, więc te ustalenia dotyczą teraz czterech plików, nie jednego. Warunki są w AD-18 (linia 992) i AD-19 (linia 1017), do których każdy tekst odsyła. Dyspozycja: accept; użytkownik może to cofnąć przy akceptacji (lista niżej).
- Soczewki `bmad-review` (adversarial, edge-case, verification-gap) retro uruchomiło inline na zawężonym zakresie: tylko szew między 1.1 i 1.2 (spójność brzmienia) i pliki, które tę regułę powtarzają. Każdy ticket miał już własny przegląd `thorough` z czterema soczewkami (1.1: 14 ustaleń, 0 patchy; 1.2: 16 ustaleń, 5 patchy kosmetycznych). Poza B1–B3 nic nowego.

### Widoki zbiorcze

- **Architecture delta:** brak. Epika nie zmienia kodu ani zależności; TOML parsuje się bez błędu.
- **Duplication map:** ta sama reguła jest teraz w czterech miejscach (`AGENTS.md:49`, `sessions.md:35`, dwa komentarze `live_checks`), a po S2 będzie w sześciu. To decyzja epiki (każde miejsce, które sesje czytają, mówi to samo). Ryzyko: kolejna zmiana granicy (`epic-zywy-bieg-raz-na-epike`) musi zmienić każde z nich. Dyspozycja: accept; ticket tamtej epiki powinien wymienić wszystkie te miejsca (Lekcja dla Sofii, akcja A4).
- **God-class / size growth:** nie dotyczy (największa zmiana: komentarz TOML, 10+/6−).
- **Pattern divergence:** brak. Nowe zdania mają ten sam styl co sąsiednie (angielski, STE, krótkie zdania).

### Proces i metryki

- **P1. Koszt pełnej ścieżki dla zmiany jednej linii.** 1.1: 15,1 min aktywnie, 3,19 USD, +12 pp limitu 5 h; 1.2: 18,1 min, 3,83 USD, +11 pp (`build-metrics.jsonl`). Obie ścieżki `full`, `review: thorough`, przypięte (`route_source: pinned`, `review_source: pinned`). Przegląd 1.1 zastosował 0 patchy; 1.2 — 5 kosmetycznych. Razem epika zużyła ok. 23 pp limitu 5 h na 4 pliki dokumentacji. Dyspozycja: defer jako propozycja procesu (akcja A6). Waga: low.
- **P2. Niestabilny test w merge checku.** `MoonlightHostTests.The_answer_of_the_host_kills_quit_at_once_and_a_client_that_waited_for_it_ends_the_stop_at_the_quit_stage` padł w merge checku 1.1 (`1.1-merge-dotnet.log:18-72`: 5713/5714; `Assert.All` w `tests/MediaStation.Core.Tests/MoonlightHostTests.cs:781`, oczekiwano `12:00:00.0`, jest `12:00:00.1` — zegar przesunięty o 0,1 s) i przeszedł w 1.2 (`1.2-merge-dotnet.log`: 5714/5714). Epika nie dotyka tego kodu. Epic Lead scalił 1.1 mimo czerwonego testu jako niezwiązanego (stan Epic Leada, wpis `(auto)`). Dyspozycja: defer, wpis DW (akcja A3).

## Behavior verification

Epika nie zmienia zachowania w czasie działania: zmienia tylko tekst instrukcji i komentarze TOML. Retro nie uruchamia systemu end to end. Sprawdzone: oba TOML parsują się `tomllib` (exit 0, `True` / `False`); grep potwierdza każdy element reguły w czterech plikach. Pozycja żywa (uruchomienie testu L3/L4 z headless Edge jako dowód wyjątku): `not-applicable`, powód `live checks off`; tych testów jeszcze nie ma.

## Previous-retro follow-through

Nie ma poprzedniego retro: to pierwsza epika inicjatywy `initiative-headless-tests` (kolejność `epics` w `tickets.py status`). Brak pliku, nie „brak otwartych pozycji”.

## Action items

### Remediacja (dla builda; proponowane, nie zastosowane)

| # | Akcja | Właściciel | Skill | Źródło |
|---|-------|-----------|-------|--------|
| A1 | Ticket: `fp-ticket-lead/SKILL.md:21` i `fp-verification/SKILL.md:20` dostają ten sam wyjątek co `sessions.md:35` (headless Edge L3/L4 na fixture'ach dozwolony; okno, `account-read`, `account-manual` nie), a definicja „testu, który potrzebuje desktopu” w tych plikach, w `sessions.md:35` i w `customize.toml` mówi wprost, że headless Edge L3/L4 nią nie jest. Przed pierwszym ticketem, który woła `test:edge`. | Initiative Lead (decyzja: poza granicą tej epiki) | `bmad-agent-po` (Sofia) dopisuje ticket na początek `epic-bramka-i-ci` albo do `_bmad-output/backlog/`; build jak 1.2 (`fp-ticket-lead`) | S2, B2 |
| A2 | Przed następnym briefem Leada (Epic Lead `epic-bramka-i-ci`) Lead czyta ponownie `.agents/skills/fp-lead-core/references/sessions.md:35` i kopiuje linię `Live checks: off` z pliku, nie z pamięci sesji. | Initiative Lead (i Program Lead dla swoich briefów) | `fp-initiative-lead`, `fp-program-lead` | B1 |
| A3 | Wpis DW: niestabilny `MoonlightHostTests.The_answer_of_the_host_kills_quit_at_once_and_a_client_that_waited_for_it_ends_the_stop_at_the_quit_stage` (zegar 0,1 s, `MoonlightHostTests.cs:781`, `1.1-merge-dotnet.log`). Następny wolny numer w `_bmad-output/initiative-mediastation-mvp/deferred-work.md` to DW-405. | Epic Lead albo Initiative Lead (kto prowadzi deferred-work) | `bmad-agent-po` (Sofia) albo ticket backlogu | P2 |

### Lekcje procesu (proponowane)

| # | Akcja | Właściciel | Źródło |
|---|-------|-----------|--------|
| A4 | Przy cięciu epiki, która zmienia regułę dla sesji, Sofia wymienia każdy plik, z którego Lead albo etap pisze brief (`fp-lead-core`, `fp-ticket-lead`, `fp-verification`, …), nie tylko `AGENTS.md`. Dotyczy najpierw `epic-zywy-bieg-raz-na-epike`, która znowu zmienia tę granicę. | Sofia (`bmad-agent-po`), Initiative Lead | S2, duplication map |
| A5 | (opcjonalnie) Pitfall w `AGENTS.md`: wykluczenie `_bmad-output` z pathspec pisze się `':(exclude)_bmad-output'` (albo `':!/_bmad-output'`), nie `':!_bmad-output'` (exit 128). | `bmad-project-context` | B3 |
| A6 | (propozycja) Ticket tylko z dokumentacją i `risk = low` może iść krótszą ścieżką albo z przeglądem lżejszym niż `thorough`; decyzja o `workflow.routes` w `_bmad/custom/fp-lead-core.toml` należy do Program Leada albo użytkownika. | Program Lead | P1 |

### Do akceptacji użytkownika (R3: odczyt brzmienia)

Akceptacja to odczyt tekstu, bez żywego biegu (pozycje żywe: `not-applicable`, powód `live checks off`). Użytkownik czyta:

1. `AGENTS.md:49` — wyjątek: headless Edge L3/L4 na fixture'ach, bez konta, bez foregroundu nie jest żywym checkiem; sesja może go uruchomić także przy wyłączonych żywych checkach; Edge z oknem, `account-read` i `account-manual` zostają żywym biegiem (Done when 1, 2).
2. `.agents/skills/fp-lead-core/references/sessions.md:35` — ta sama reguła w linii `Live checks: off`, którą Leady kopiują do briefów.
3. Komentarze `live_checks` w `.agents/skills/fp-lead-core/customize.toml` i `_bmad/custom/fp-lead-core.toml` — ta sama reguła; wartości bez zmian.
4. Decyzje `(auto)` do ewentualnego cofnięcia:
   - `fp-ticket-lead` i `fp-verification` poza granicą epiki (Sofia, wpis 1.2) — tu otwarta akcja A1;
   - dwa niskie ustalenia 1.1 odrzucone (Epic Lead, `31a221e`);
   - brzmienie projektowe (L3, AD-18, Netflix) także w ogólnym `customize.toml` skilla i „of the architecture” bez ścieżki (plan 1.2, Design Notes);
   - merge 1.1 przy jednym czerwonym, niezwiązanym teście (P2).

## Decision records

Sprawdzone decyzje planów: (a) wyjątek w tym samym punkcie `AGENTS.md`, nie w osobnym (plan 1.1, Design Notes); (b) zakaz zostaje ogólny „the app or Edge”, a wyjątek wąski, bo forma „Edge with a window” dopuściłaby headless Edge na profilu serwisu (plan 1.2, Design Notes); (c) brzmienie projektowe w `customize.toml` skilla (plan 1.2). Żadna nie przechodzi testu ADR: (a) i (c) łatwo zmienić; (b) jest już zapisana w AD-18 (linia 992) architektury, którą cytuje każdy tekst. Bez proponowanych rekordów; żaden plik ADR nie powstał.

## Acceptance verdict

**accepted-with-open-items** (criteria: declared).

- Done when 1: spełnione — `AGENTS.md:49`, `sessions.md:35`, oba komentarze `live_checks` (S1).
- Done when 2: spełnione — te same cztery miejsca wymieniają Edge z oknem, `account-read` i `account-manual` jako żywy bieg (S1).
- Wszystkie tickety `done`; `pending_tickets` puste.
- Otwarte, śledzone pozycje: A1 (S2, B2 — Outcome dla etapów ticketu wymaga zmiany poza granicą), A2 (B1), A3 (P2). Żadna nie blokuje Done when tej epiki.
- To werdykt maszyny. Zamknąć epikę może tylko „accepted” użytkownika po odczycie brzmienia (lista wyżej); zamyka Sofia.

## Open questions

- Gdzie ma trafić A1: na początek `epic-bramka-i-ci` (pierwsza epika, która woła `test:edge`) czy do backlogu? Rekomendacja retro: `epic-bramka-i-ci`, bo jej ticket L3 bez tej zmiany dostanie brief z zakazem Edge. Decyduje Initiative Lead.
- Czy test `MoonlightHostTests` (P2) ma blokować merge checki, dopóki nie jest naprawiony? Retro tego nie rozstrzyga.

## Assumptions

- Epika z wywołania: folder `_bmad-output/initiative-headless-tests/tickets/epic-granica-zywego-checku/` (`-H` z folderem; `tickets.py status <folder>` exit 0).
- `pending_tickets` puste; werdykt maszyny nie jest wymuszony przez niedokończone tickety.
- Werdykt `accepted-with-open-items` bez decyzji człowieka (headless).
- Koniec zakresu 1.2 wywnioskowany: `e7ab6e5` (HEAD); commity backlog-26 (`0edadb4`, `f1aaa34`, `1a7468c`, `2aeb945`, `e7198b8`, `9c3c423`, `6872bfc`) wycięte jako spoza epiki.
- Soczewki `bmad-review` uruchomione inline na zawężonym zakresie (szew 1.1/1.2 i pliki z tą samą regułą), bez osobnej sesji `bmad-review`: diff to cztery pliki dokumentacji, a każdy ticket miał już przegląd `thorough` z czterema soczewkami.
- Faza 3 (dyskusja zespołu) pominięta (headless).
- B1 opiera się na briefie tej sesji (rekord sesji, nie plik w repo) i na briefach w `%TEMP%\mediastation-briefs\`.
- Akcje A1–A6 i brak rekordów ADR to propozycje retro; nic nie zostało zastosowane. Retro nie zmienia statusu, epiki, planów ani `tickets.toml`.
