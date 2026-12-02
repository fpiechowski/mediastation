---
epic: epic-granica-zywego-checku
type: acceptance-plan
machine: UM760
base_head: bdc1efc
created: 2026-12-02
status: executed
mode: quick
verdict: accepted
---

# Odbiór epic-granica-zywego-checku na UM760: plan

Odbiór pierwszej epiki inicjatywy `initiative-headless-tests`: „Edge headless nie jest żywym checkiem” (`covers: [R3]`). Oba tickety mają status `done`: 1.1 (merge `aa3540e`) i 1.2 (merge `b1f9510`). Retro (commit `bdc1efc`) daje werdykt maszyny `accepted-with-open-items`. To nie jest odbiór użytkownika. Epika nie jest zamknięta. Zamyka ją Sofia dopiero po słowie „accepted” użytkownika.

Plan przygotowano 2026-12-02 w trybie PREPARE, bez nadzoru, na **ALDER** (`COMPUTERNAME` = ALDER, płyta `B760 Pro RS/D4`), nie na UM760. Żywe checki są wyłączone: ta sesja nie uruchomiła aplikacji, Edge, `tools/check-*` ani niczego na koncie Netflix. `base_head` to `bdc1efc`.

Epika zmienia tylko tekst instrukcji i komentarze TOML. Odbiór to odczyt tekstu: bez pokazu, bez pilota, bez aplikacji. Plik można czytać na UM760 albo na dowolnej maszynie z tym samym `master`; wynik nie zależy od sprzętu. Build aplikacji pominięty (odstępstwo od `quick.md`, decyzja 2026-12-02 (auto)): epika nie zmienia kodu (`git diff 9c0557e e7ab6e5` bez `_bmad-output` i bez backlog-26 to cztery pliki tekstowe), więc build nie pokazuje niczego z tej epiki.

## Co odbieramy

- **Jasna granica dla testów w przeglądarce bez okna.** Od 2026-11-29 sesje agentów nie mogą uruchamiać Edge, bo żywe checki są wyłączone. Testy L3 i L4 z następnych epik tej inicjatywy uruchamiają Edge bez okna (`--headless=new`) na nagranych stronach (fixture'ach), bez konta Netflix i bez foregroundu. Teraz każde miejsce, które sesje czytają, mówi to samo: taki Edge nie jest żywym checkiem i sesja może go uruchomić także przy wyłączonych żywych checkach.
- **Zakaz zostaje tam, gdzie chroni konto i ekran.** Edge z oknem, tryb `account-read` i tryb `account-manual` dalej są żywym biegiem. Zakaz `tools/check-*`, aplikacji i działań na koncie Netflix się nie zmienia. Wartości przełącznika `live_checks` się nie zmieniają.
- **Dlaczego teraz.** Bez tej reguły żaden ticket z testem L3 nie może ruszyć bez złamania przełącznika żywych checków (R3 inicjatywy). Dlatego epika jest pierwsza.
- **Czego epika nie robi (otwarte pozycje retro).** Skille `fp-ticket-lead` (`SKILL.md:21`) i `fp-verification` (`SKILL.md:20`) dalej mówią „no Edge” bez wyjątku. Dopóki tak jest, brief etapu ticketu L3 może nadal zabraniać headless Edge (retro S2, B2, akcja A1). Sofia wyłączyła te pliki z granicy epiki (decyzja (auto), niżej). Retro proponuje ticket na początek `epic-bramka-i-ci`; decyduje Initiative Lead. Działające Leady mogą też jeszcze kopiować starą linię `Live checks: off` z pamięci (retro B1, akcja A2).
- **Co znaczy „accepted”.** Projekt przyjmuje brzmienie reguły w czterech miejscach jako wzór. Kolejne tickety (A1, `epic-zywy-bieg-raz-na-epike`) kopiują to brzmienie. Sofia zamyka epikę. Otwarte pozycje A1–A3 zostają u Initiative Leada.

## Źródła

- Epika: `epic-granica-zywego-checku.md` (Done when 1 i 2, Boundaries, Notes).
- Retro: `epic-granica-zywego-checku-retrospective.md`, sekcje „Do akceptacji użytkownika (R3: odczyt brzmienia)”, S1–S3, B1–B4, Behavior verification (pozycja żywa `not-applicable`, powód `live checks off`).
- Tickety: `tickets/tickets.toml` (1.1, 1.2) i ich plany w `tickets/`.
- Architektura: `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`, AD-18 (linia 992), AD-19 (linia 1017).
- `deferred-work.md`: brak wpisów odroczonych do tego odbioru.
- `tools/check-*`: żaden nie dotyczy tej epiki.

## Decyzje (auto) do ewentualnego cofnięcia

Wynik `git grep -n "(auto)"` w folderze epiki, bez powtórzeń. Każdą możesz cofnąć w odpowiedzi (podaj literę).

| # | Decyzja | Kto, gdzie |
|---|---------|-----------|
| D1 | Epika jest osobna i pierwsza; zmiana `AGENTS.md` i `fp-lead-core` to ticket, nie edycja przy cięciu. | Sofia, epika Notes (linia 38) |
| D2 | Dwa tickety w tej kolejności: 1 `AGENTS.md` (ustala brzmienie), 2 `fp-lead-core` (`sessions.md`, `customize.toml`) i komentarz w `_bmad/custom/fp-lead-core.toml`. | Sofia, epika Notes (linia 40), `tickets.toml:9`, `:22` |
| D3 | Epika nie potrzebuje nic przed ticketami; reguła pochodzi z AD-18..AD-23 i z commitu `c6bd7dd`. | Sofia, epika Notes (linia 41) |
| D4 | `fp-ticket-lead/SKILL.md:21` i `fp-verification/SKILL.md:20` są poza granicą epiki. Skutek: retro A1 (otwarte). | Sofia, `tickets.toml:21`, plan 1.2 (linie 23, 107) |
| D5 | Dwa niskie ustalenia planu 1.1 odrzucone: poprawka stylu STE i jawne warunki wyjątku (tymczasowy profil, port, tylko headless). Warunki są w AD-18 i AD-19. | Epic Lead, `tickets.toml:23`, commit `31a221e`; retro B4 |
| D6 | Brzmienie projektowe (L3, L4, AD-18, Netflix) także w ogólnym `customize.toml` skilla; „AD-18 and AD-19 of the architecture” bez pełnej ścieżki, żeby linia briefu była krótka. | Plan 1.2, Design Notes (linia 145); retro S3 |
| D7 | Merge 1.1 przy jednym czerwonym, niezwiązanym teście (`MoonlightHostTests`, zegar 0,1 s; w 1.2 zielony). Skutek: retro A3 (wpis DW). | Epic Lead, stan Epic Leada; retro P2 |

## Szybki odbiór, 2026-12-02, HEAD bdc1efc, UM760 (przygotowanie na ALDER)

Kryterium: Q1–Q4 przechodzą, gdy każdy plik mówi wszystkie elementy reguły (oczekiwane brzmienie w tabeli) i nic poza nią się nie zmieniło. Q5 przechodzi, gdy żadnej decyzji (auto) nie cofasz; cofnięcie to decyzja, nie błąd epiki. Różnice brzmienia między plikami (pełna ścieżka architektury tylko w `AGENTS.md`, „so the session may launch it” zamiast „A session may launch it also…”) są celowe (D6) i nie są błędem.

| # | Funkcja | Jak ma działać | Jak sprawdzić | Done when |
|---|---------|----------------|---------------|-----------|
| Q1 | Reguła w `AGENTS.md` | Punkt o żywych checkach w „Acceptance and verification” zakazuje dalej `tools/check-*`, aplikacji, Edge i konta Netflix, ale ma jeden wyjątek: headless Edge L3/L4 na fixture'ach. Edge z oknem, `account-read` i `account-manual` zostają żywym biegiem. | Otwórz `AGENTS.md`, linia 49 (punkt „Since 2026-11-29 live checks are off”). Szukaj zdań: „launches the app or Edge (with the one exception in the next sentences)”; „Exception: Edge with `--headless=new` in the L3 and L4 tests on fixtures is not a live check (AD-18 and AD-19 in `…architecture-mediastation.md`)”; „It uses no Netflix account and does not take the foreground. A session may launch it also while live checks are off.”; „The exception does not include Edge with a window, the `account-read` mode or the `account-manual` mode: these stay a live run.” Reszta punktu (evidence, `not-applicable`, `fp-acceptance` poza przełącznikiem) jak wcześniej. | 1, 2 |
| Q2 | Linia `Live checks: off` w briefach Leadów | Linia, którą każdy Lead kopiuje do briefu sesji, ma ten sam wyjątek, więc nowa sesja dostaje regułę w briefie. | Otwórz `.agents/skills/fp-lead-core/references/sessions.md` (to samo co `.claude/skills/fp-lead-core/references/sessions.md`, junction), linia 35. Szukaj: „does not launch the app or Edge (with the one exception below)”; „Exception: Edge with `--headless=new` in the L3 and L4 tests on fixtures is not a live check (AD-18 and AD-19 of the architecture). It uses no Netflix account and does not take the foreground, so the session may launch it.”; „The exception does not include Edge with a window, the `account-read` mode or the `account-manual` mode: these stay a live run.” Uwaga (retro B2, otwarte): ta sama linia definiuje test desktopowy jako „opens a real window or an app”; czy to wystarcza, oceniasz sam. | 1, 2 |
| Q3 | Komentarz `live_checks` w skillu | Opis klucza w ogólnej konfiguracji skilla mówi tę samą regułę; wartość domyślna bez zmian. | Otwórz `.agents/skills/fp-lead-core/customize.toml`, linie 41–53. Szukaj: „Exception: Edge with `--headless=new` in the L3 and L4 tests on fixtures is not a live check (AD-18 and AD-19 of the architecture). It uses no Netflix account and does not take the foreground, so a session may launch it also with `false`. Edge with a window, the `account-read` mode and the `account-manual` mode stay a live run.” Linia 53: `live_checks = true` (bez zmian). | 1, 2 |
| Q4 | Komentarz `live_checks` w projekcie | Komentarz przy przełączniku projektu mówi tę samą regułę; przełącznik dalej wyłączony. | Otwórz `_bmad/custom/fp-lead-core.toml`, linie 14–25. Szukaj: „No session runs a `tools/check-*` live check, the app, Edge (with the one exception below) or anything on the Netflix account”; „Exception: Edge with `--headless=new` in the L3 and L4 tests on fixtures is not a live check (AD-18 and AD-19 of the architecture). It uses no Netflix account and does not take the foreground, so a session may launch it also with the switch off. Edge with a window, the `account-read` mode and the `account-manual` mode stay a live run.” Linia 25: `live_checks = false` (bez zmian). | 1, 2 |
| Q5 | Decyzje (auto) epiki | Decyzje D1–D7 (sekcja wyżej) zostają, chyba że któraś jest dla ciebie zła. | Przeczytaj tabelę „Decyzje (auto) do ewentualnego cofnięcia”. Odpowiedz „zostają” albo podaj literę decyzji, którą cofasz, i co ma być zamiast. | — |

| # | Wynik | Dowód |
|---|-------|-------|
| Q1 | pass (2026-12-02, HEAD 6b1e128) user: zgadza się | user: "zgadza się" |
| Q2 | pass (2026-12-02, HEAD 6b1e128) user: zgadza się | user: "zgadza się" |
| Q3 | pass (2026-12-02, HEAD 6b1e128) user: zgadza się | user: "zgadza się" |
| Q4 | pass (2026-12-02, HEAD 6b1e128) user: zgadza się | user: "zgadza się" |
| Q5 | pass (2026-12-02, HEAD 6b1e128) user: zgadza się | user: "zgadza się" |

Werdykt użytkownika (2026-12-02): „zgadza się” — odpowiedź na pytanie, czy wszystko się zgadza i czy akceptuje epikę. Wszystkie punkty Q1–Q5 uznane, żadna decyzja (auto) nie została cofnięta. Otwarte akcje retro A1–A3 zostają u Initiative Leada.
