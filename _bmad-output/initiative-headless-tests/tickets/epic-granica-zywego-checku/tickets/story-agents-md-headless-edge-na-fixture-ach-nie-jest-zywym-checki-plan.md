---
title: "AGENTS.md: headless Edge na fixture'ach nie jest żywym checkiem"
type: chore
ticket: '1'
created: '2026-12-02'
status: ready-for-dev
baseline_revision: ''
route: full
route_source: pinned
risk: low
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad/custom/languages.toml'
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** Punkt „Since 2026-11-29 live checks are off” w `AGENTS.md` zabrania sesji uruchamiać „the app or Edge”. Testy L3 i L4 (AD-18, AD-19) startują Edge z `--headless=new` na fixture'ach, bez konta Netflix i bez foregroundu. Według dzisiejszego tekstu ticket z testem L3 łamie przełącznik żywych checków (R3 inicjatywy).

**Approach:** Ten sam punkt dostaje wyjątek: headless Edge L3 i L4 na fixture'ach nie jest żywym checkiem, a sesja może go uruchomić także przy wyłączonych żywych checkach. Wyjątek nazywa też granicę: Edge z oknem, tryb `account-read` i tryb `account-manual` zostają żywym biegiem. Zdanie „launches the app or Edge” odsyła do wyjątku.

## Boundaries & Constraints

**Always:**
- Zmiana tylko w `AGENTS.md`, sekcja „Acceptance and verification”, punkt „Since 2026-11-29 live checks are off” (dziś linia 49). Wyjątek jest w tym samym punkcie, zaraz po zdaniu z „launches the app or Edge”.
- Tekst po angielsku (`documentation = "English"` w `_bmad/custom/languages.toml`), styl ASD-STE100: krótkie zdania, jedna myśl w zdaniu, strona czynna.
- Tekst odsyła do źródła reguły: AD-18 i AD-19 w `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`.
- Przed edycją: `git status --short AGENTS.md`. Cudze zmiany w `AGENTS.md` nie idą do commitu; dev stage zgłasza je w handoffie.
- Commit tylko po ścieżce (`AGENTS.md`), nigdy `git add -A`.

**Never:**
- Nie zmienia innych punktów ani sekcji `AGENTS.md` (np. „Only one session at a time drives the live machine” w „Sessions” zostaje bez zmian).
- Nie zmienia `fp-lead-core`, `_bmad/custom/fp-lead-core.toml`, `fp-ticket-lead`, `fp-verification` (to ticket 2 epiki albo decyzja Initiative Leada), architektury, `.nimbalyst/trackers/*`, `.agents/skills/*`, `_bmad-output/backlog/`.
- Nie dodaje nowego przełącznika ani nowej warstwy.
- Nie uruchamia Edge, aplikacji ani niczego na koncie Netflix (live checks off).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Test L3 przy `live_checks = false` | Sesja ma uruchomić `npm run test:edge` (Edge `--headless=new`, fixture, `Fetch` przechwytuje każde żądanie) | Tekst `AGENTS.md` pozwala na ten bieg; to nie jest żywy check | No error expected |
| Test L4 z Edge headless | Czysty test `tools/check-checks-module.ps1` startuje Edge headless | Ten sam wyjątek; to nie jest żywy check | No error expected |
| Edge z oknem | Sesja chce uruchomić Edge z oknem (np. smoke, kafel `netflix`) | Tekst nadal zabrania przy wyłączonych żywych checkach | Pozycja planu `not-applicable`, powód `live checks off` |
| Tryb konta | Klient CDP w trybie `account-read` albo `account-manual` (sonda dryfu, pomiar ekranów, sondy `netflix-*`) | Tekst nazywa to żywym biegiem; zakaz zostaje | Pozycja planu `not-applicable`, powód `live checks off` |
| Cudze zmiany | `git status --short AGENTS.md` pokazuje zmianę, której nie zrobił ten bieg | Dev stage nie miesza jej z commitem | Zgłasza ją w handoffie pod `Open` |

</intent-contract>

## Code Map

- `AGENTS.md:46` -- nagłówek „## Acceptance and verification”.
- `AGENTS.md:49` -- punkt „Since 2026-11-29 live checks are off …”. Zdanie do zmiany: „While the switch is off, no agent session runs a `tools/check-*` live check (a `-SelfTest` run is a self-test, not a live check), launches the app or Edge, or does anything on the Netflix account.” Reszta punktu („A ticket's evidence is then …”, „This replaces …”, „The user's whole-epic acceptance …”) zostaje.
- `AGENTS.md:43` -- „Only one session at a time drives the live machine (… Edge on the `netflix` tile's `cdpPort` …)”: tylko do odczytu; mówi o Edge z oknem, więc nie wymaga zmiany.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md:954-992` -- AD-18: warstwy L0–L8; linia 982 „Edge headless warstw L3 i L4 nie jest żywym biegiem”; linia 992: „live check” to L5, L6, L7 i pomiar ekranów, a „launches the app or Edge” znaczy aplikację, Edge z oknem albo Edge na profilu serwisu. Tylko do odczytu.
- `architecture-mediastation.md:994-1036` -- AD-19: tryby klienta CDP `fixture`, `account-read`, `account-manual` (linie 1009-1012); Edge L3 to `msedge.exe` z `--headless=new` na profilu tymczasowym (linia 1017). Tylko do odczytu.
- Testy i narzędzia nie parsują `AGENTS.md` (w `tools/` są tylko komentarze z nazwą pliku), więc zmiana nie łamie testów.

## Tasks & Acceptance

**Execution:**
- [ ] `AGENTS.md` -- uruchom `git status --short AGENTS.md`; zapisz wynik w Implementation Notes -- cudze zmiany nie idą do commitu.
- [ ] `AGENTS.md` -- w punkcie z linii 49 zmień zdanie z „launches the app or Edge” tak, żeby odsyłało do wyjątku, i zaraz po nim dopisz wyjątek: Edge z `--headless=new` w testach L3 i L4 na fixture'ach (AD-18, AD-19), bez konta Netflix i bez foregroundu, nie jest żywym checkiem; sesja może go uruchomić także przy wyłączonych żywych checkach; wyjątek nie obejmuje Edge z oknem, trybu `account-read` ani trybu `account-manual`, bo te zostają żywym biegiem -- realizuje Done when 1 i 2 epiki. Wzór brzmienia w Design Notes.
- [ ] `AGENTS.md` -- commit po ścieżce, wiadomość po angielsku (np. `docs(agents): headless Edge on fixtures is not a live check (ticket 1.1)`).

**Acceptance Criteria:**
- Given zmieniony `AGENTS.md`, when uruchamiasz `grep -n "headless" AGENTS.md`, then wynik ma linię w sekcji „Acceptance and verification” (między `## Acceptance and verification` a `## Web tests`) z `--headless=new`, z L3 i L4, z „fixture”, z brakiem konta Netflix i z brakiem foregroundu.
- Given ten sam punkt, when go czytasz, then wymienia Edge z oknem, `account-read` i `account-manual` jako żywy bieg, który zostaje zakazany przy wyłączonych żywych checkach.
- Given ten sam punkt, when czytasz zdanie z „launches the app or Edge”, then to zdanie odsyła do wyjątku albo go nazywa.
- Given ten sam punkt, when go czytasz, then mówi, że sesja może uruchomić headless Edge L3 i L4 także przy wyłączonych żywych checkach, i odsyła do AD-18 i AD-19.
- Given commit ticketu, when uruchamiasz `git diff --stat 76ea0bed01d037c0f1f2ceacc7285e86101c1491 HEAD -- . ':!_bmad-output'` (baza ticketu), then wynik pokazuje tylko `AGENTS.md`.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

Wzór brzmienia (dev stage może go skrócić albo poprawić, ale zachowuje każdą treść):

```text
While the switch is off, no agent session runs a `tools/check-*` live check (a `-SelfTest` run is a self-test, not a live check), launches the app or Edge (with the one exception in the next sentences), or does anything on the Netflix account. Exception: Edge with `--headless=new` in the L3 and L4 tests on fixtures is not a live check (AD-18 and AD-19 in `architecture-mediastation.md`). It uses no Netflix account and does not take the foreground. A session may launch it also while live checks are off. The exception does not include Edge with a window, the `account-read` mode or the `account-manual` mode: these stay a live run.
```

Powód: AD-18 (linia 992) już ustala znaczenie słów; ticket przenosi je do `AGENTS.md` w miejsce, które sesje czytają. Wyjątek idzie do tego samego punktu, bo opis ticketu tak mówi, a osobny punkt mógłby rozminąć się z zakazem.

## Verification

Zmiana dotyczy tylko dokumentacji. Żaden build ani test nie czyta `AGENTS.md`, więc ticket nie uruchamia `dotnet test` ani testów `web/`. Bramka Epic Leada (`merge_checks`) biegnie przy merge'u. Gdyby dev stage jednak uruchomił pełny bieg testów, zapisuje cały wynik do `%TEMP%\mediastation-briefs\1.1-dev-test-<k>.log` i nazwę każdego czerwonego testu w planie.

**Commands:**
- `git status --short AGENTS.md` (przed edycją) -- expected: pusty wynik albo lista cudzych zmian, zapisana w Implementation Notes.
- `grep -n "headless" AGENTS.md` -- expected: linia w sekcji „Acceptance and verification” z `--headless=new`, L3, L4, fixture, bez konta, bez foregroundu.
- `grep -n "account-read\|account-manual\|with a window" AGENTS.md` -- expected: ta sama linia punktu „live checks are off”.
- `grep -n "launches the app or Edge" AGENTS.md` -- expected: zdanie odsyła do wyjątku.
- `git diff --stat 76ea0bed01d037c0f1f2ceacc7285e86101c1491 HEAD -- . ':!_bmad-output'` -- expected: tylko `AGENTS.md`.

Dev stage zapisuje każde polecenie z kodem wyjścia i commitem, na którym biegło.

**Manual checks (if no CLI):**
- Przeczytaj cały punkt „Since 2026-11-29 live checks are off”: zdania są krótkie, po angielsku, w stronie czynnej; reszta punktu i sekcji jest bez zmian.

**Live (not-applicable: live checks off):**
- Uruchomienie testu L3 (`npm run test:edge`) albo przypadku Edge w `check-checks-module.ps1` jako dowód wyjątku -- `not-applicable`, powód `live checks off`; tych testów jeszcze nie ma albo nie należą do tego ticketu, a weryfikacja idzie przez czytanie i grep.

## Auto Run Result

Status: ready-for-dev. Etap plan (bmad-build-auto, route `full`, pinned) zatrzymany po planowaniu na polecenie `Halt after planning.`; ran on ALDER, 2026-12-02, baza 76ea0bed01d037c0f1f2ceacc7285e86101c1491. `git status --short AGENTS.md` przed planem: pusty wynik. Etap plan nie uruchamiał testów ani Edge (live checks off).
