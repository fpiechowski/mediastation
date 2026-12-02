---
title: 'fp-lead-core: ta sama granica w skillu i w konfiguracji projektu'
type: chore
ticket: '2'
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

**Problem:** Ticket 1 (scalony, `aa3540e`) dał `AGENTS.md:49` wyjątek: Edge z `--headless=new` w testach L3 i L4 na fixture'ach nie jest żywym checkiem. `fp-lead-core` i konfiguracja projektu nadal mówią „no Edge” bez wyjątku: linia `Live checks: off`, którą każdy Lead kopiuje do briefów (`references/sessions.md`, punkt 2 „Launching”), i komentarze `live_checks` w `customize.toml` skilla i w `_bmad/custom/fp-lead-core.toml`. Brief sesji z testem L3 zabroniłby więc tego, co `AGENTS.md` pozwala.

**Approach:** Te trzy miejsca dostają ten sam wyjątek co `AGENTS.md:49`, tym samym brzmieniem: headless Edge L3 i L4 na fixture'ach (bez konta Netflix, bez foregroundu) nie jest żywym checkiem i sesja może go uruchomić także przy wyłączonych żywych checkach; Edge z oknem, tryb `account-read` i tryb `account-manual` zostają żywym biegiem. Wartość `live_checks` i jej znaczenie się nie zmieniają.

## Boundaries & Constraints

**Always:**
- Zmiana tylko w trzech plikach: `.agents/skills/fp-lead-core/references/sessions.md` (punkt z linią `Live checks: off`, dziś linia 35), `.agents/skills/fp-lead-core/customize.toml` (komentarz nad `live_checks`, linie 41–48), `_bmad/custom/fp-lead-core.toml` (komentarz nad `live_checks`, linie 14–20). Skill edytuje się w `.agents/skills/fp-lead-core/` (źródło śledzone).
- Brzmienie wyjątku bierze się z `AGENTS.md:49` w `master` (wzór w Design Notes); każda treść tego wyjątku zostaje: `--headless=new`, L3 i L4, fixture'y, brak konta Netflix, brak foregroundu, sesja może go uruchomić przy wyłączonych żywych checkach, Edge z oknem, `account-read`, `account-manual`, odesłanie do AD-18 i AD-19.
- Tekst po angielsku (`documentation = "English"`), styl ASD-STE100: krótkie zdania, strona czynna.
- Oba pliki TOML zostają poprawnym TOML-em; zmieniają się tylko linie komentarza (`#`).
- Przed edycją: `git status --short .agents _bmad/custom`. Cudze zmiany nie idą do commitu; dev stage zgłasza je w handoffie.
- Commit po ścieżce (trzy pliki i ten plan), nigdy `git add -A`; bez merge'a.

**Never:**
- Nie zmienia wartości `live_checks` (`true` w `customize.toml`, `false` w `_bmad/custom/fp-lead-core.toml`) ani jej znaczenia; nie dodaje przełącznika (to epic-zywy-bieg-raz-na-epike).
- Nie zmienia `fp-ticket-lead/SKILL.md` (linia 21) ani `fp-verification/SKILL.md` (linia 20): leżą poza granicą epiki; handoff zgłasza je w `Open`.
- Nie zmienia `AGENTS.md`, architektury, `.nimbalyst/trackers/*`, `topology.excalidraw`, `brief-headless-tests/.template.md`, innych `.agents/skills/*`, `_bmad-output/backlog/`, innych epik ani innych punktów `sessions.md`.
- Nie uruchamia Edge, aplikacji, `tools/check-*` ani niczego na koncie Netflix (live checks off).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Brief sesji L3 | Lead pisze brief przy `live_checks = false` według `sessions.md` | Linia `Live checks: off` dopuszcza headless Edge L3/L4 na fixture'ach | No error expected |
| Edge z oknem | Brief sesji, która chce uruchomić Edge z oknem (smoke, kafel `netflix`) | Linia nadal tego zabrania | Pozycja planu `not-applicable`, powód `live checks off` |
| Tryb konta | Klient CDP w trybie `account-read` albo `account-manual` | Linia i oba komentarze nazywają to żywym biegiem | Pozycja planu `not-applicable`, powód `live checks off` |
| `tools/check-*` i aplikacja | Brief przy `live_checks = false` | Zakaz `tools/check-*` (poza `-SelfTest`), aplikacji i konta Netflix zostaje bez zmian | No error expected |
| Cudze zmiany | `git status --short .agents _bmad/custom` pokazuje zmianę spoza tego biegu | Dev stage nie miesza jej z commitem | Zgłasza ją w handoffie pod `Open` |

</intent-contract>

## Code Map

- `.agents/skills/fp-lead-core/references/sessions.md:35` -- punkt listy w kroku 2 („**Brief.**”) sekcji „Launching”: „with `{workflow.live_checks}` false, the line `Live checks: off` … does not launch the app or Edge and does nothing on the Netflix account; it runs only tests, …”. Zmienia się tylko fragment „does not launch the app or Edge”; dalsza część punktu (filtr testów desktopowych, `not-applicable`, kopiowanie linii przez Leady) zostaje. To tekst, który Leady kopiują do briefów (np. linia 12 briefu tego planu), więc po zmianie brief sam przenosi wyjątek.
- `.agents/skills/fp-lead-core/customize.toml:41-48` -- komentarz `live_checks`: „`true` lets a session run the app, Edge, the live machine and the project's live checks …; `false` lets no session do it.” Wyjątek idzie po zdaniu z `false`. Wartość `live_checks = true` (linia 49) zostaje.
- `_bmad/custom/fp-lead-core.toml:14-20` -- komentarz `live_checks`: „No session runs a `tools/check-*` live check, the app, Edge or anything on the Netflix account; …”. Wyjątek idzie po tym zdaniu. Wartość `live_checks = false` (linia 21) zostaje.
- `AGENTS.md:49` -- źródło brzmienia (ticket 1, commit `f62a401`). Tylko do odczytu.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md:954` (AD-18; linie 982 i 992: headless Edge L3/L4 nie jest żywym biegiem, „launches the app or Edge” znaczy aplikację, Edge z oknem albo Edge na profilu serwisu) i `:994` (AD-19: tryby `fixture`, `account-read`, `account-manual`). Tylko do odczytu.
- Inne miejsca `fp-lead-core` nie mówią o Edge (grep `Edge` w `.agents/skills/fp-lead-core`: tylko `customize.toml:41` i `sessions.md:35`). `SKILL.md:77` i `references/review.md:18-19` mówią o `live_checks` bez Edge: bez zmian.
- `.agents/skills/fp-ticket-lead/SKILL.md:21` i `.agents/skills/fp-verification/SKILL.md:20` -- to samo „no Edge” poza granicą epiki: bez zmian, follow-up w `Open`.
- Żaden test ani narzędzie nie parsuje tych komentarzy ani `sessions.md`; `skills-lock.json` nie przypina `fp-lead-core`. `_bmad/scripts/render_skill.py` czyta oba pliki TOML, więc muszą zostać poprawne.

## Tasks & Acceptance

**Execution:**
- [ ] `.agents`, `_bmad/custom` -- uruchom `git status --short .agents _bmad/custom` i `git rev-parse HEAD`; zapisz wynik w Implementation Notes i HEAD w `baseline_revision` -- cudze zmiany nie idą do commitu.
- [ ] `.agents/skills/fp-lead-core/references/sessions.md` -- w punkcie z linii 35 zamień „does not launch the app or Edge” na wersję z wyjątkiem według wzoru A z Design Notes -- realizuje Done when 1 i 2 epiki w tekście, który Leady kopiują do briefów.
- [ ] `.agents/skills/fp-lead-core/customize.toml` -- w komentarzu `live_checks` po zdaniu „`false` lets no session do it.” dopisz wyjątek według wzoru B -- ta sama reguła w domyślnej konfiguracji skilla.
- [ ] `_bmad/custom/fp-lead-core.toml` -- w komentarzu `live_checks` po zdaniu z „the app, Edge or anything on the Netflix account” dopisz wyjątek według wzoru B (linie komentarza zawinięte jak sąsiednie, ok. 100 znaków) -- ta sama reguła w konfiguracji projektu.
- [ ] trzy pliki i plan -- commit po ścieżce, wiadomość po angielsku, np. `docs(fp): headless Edge on fixtures is not a live check in fp-lead-core (ticket 1.2)`.

**Acceptance Criteria:**
- Given zmienione pliki, when uruchamiasz `grep -n -i "headless" .agents/skills/fp-lead-core/references/sessions.md .agents/skills/fp-lead-core/customize.toml _bmad/custom/fp-lead-core.toml`, then każdy z trzech plików ma co najmniej jedną linię z `--headless=new`.
- Given punkt `Live checks: off` w `sessions.md`, when go czytasz, then nadal zakazuje `tools/check-*` (z wyjątkiem `-SelfTest`), aplikacji i konta Netflix, zakazuje Edge z oknem, `account-read` i `account-manual`, a dopuszcza headless Edge L3/L4 na fixture'ach bez konta i bez foregroundu, z odesłaniem do AD-18 i AD-19.
- Given oba komentarze `live_checks`, when je czytasz, then każdy ma tę samą treść wyjątku co `AGENTS.md:49` (lista w Boundaries, „Always”, punkt 2), a wartość `live_checks` jest ta sama co przed zmianą.
- Given oba pliki TOML, when parsujesz je `tomllib`, then parsowanie kończy się bez błędu, a `workflow.live_checks` ma wartość `True` (skill) i `False` (projekt).
- Given commit ticketu, when uruchamiasz `git diff --stat 31a221ea1a0fa8633edb8db859e0446d819fd6bd HEAD -- . ':(exclude)_bmad-output'`, then wynik pokazuje tylko trzy pliki z Code Map.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

Źródło (`AGENTS.md:49`, `master`): „… launches the app or Edge (with the one exception in the next sentences), … Exception: Edge with `--headless=new` in the L3 and L4 tests on fixtures is not a live check (AD-18 and AD-19 in `…/architecture-mediastation.md`). It uses no Netflix account and does not take the foreground. A session may launch it also while live checks are off. The exception does not include Edge with a window, the `account-read` mode or the `account-manual` mode: these stay a live run.”

Wzór A, `sessions.md` (dev stage może skrócić zdania, ale zachowuje każdą treść):

```text
… runs no `tools/check-*` live check (a `-SelfTest` run is a self-test, not a live check), does not launch the app or Edge (with the one exception below) and does nothing on the Netflix account. Exception: Edge with `--headless=new` in the L3 and L4 tests on fixtures is not a live check (AD-18 and AD-19 of the architecture); it uses no Netflix account and does not take the foreground, so the session may launch it. The exception does not include Edge with a window, the `account-read` mode or the `account-manual` mode: these stay a live run. It runs only tests, builds, …
```

Zakaz zostaje ogólny („the app or Edge”), a wyjątek jest wąski (tylko testy L3/L4 na fixture'ach). Forma „Edge with a window” w miejscu zakazu dopuściłaby headless Edge na profilu serwisu, a AD-18 (linia 992) nazywa go żywym biegiem.

Wzór B, oba komentarze `live_checks`:

```text
# Exception: Edge with `--headless=new` in the L3 and L4 tests on fixtures is not a live check
# (AD-18 and AD-19 of the architecture). It uses no Netflix account and does not take the
# foreground, so a session may launch it also with `false`. Edge with a window, the `account-read`
# mode and the `account-manual` mode stay a live run.
```

Decision (2026-12-02 (auto), plan): brzmienie jest projektowe (L3, L4, AD-18, Netflix) także w `customize.toml` skilla, bo `sessions.md:35` już nazywa `tools/check-*` i konto Netflix, a ticket każe skopiować brzmienie z `AGENTS.md:49`. „AD-18 and AD-19 of the architecture” bez pełnej ścieżki: pełna ścieżka jest w `AGENTS.md:49`, a linia briefu ma zostać krótka.

## Verification

Zmiana dotyczy tylko dokumentacji i komentarzy TOML. Żaden build ani test nie czyta tych tekstów, więc ticket nie uruchamia `dotnet test` ani testów `web/`; bramka Epic Leada (`merge_checks`) biegnie przy merge'u. Gdyby dev stage jednak uruchomił pełny bieg testów, zapisuje cały wynik do `%TEMP%\mediastation-briefs\1.2-dev-test-<k>.log` i nazwę każdego czerwonego testu w planie.

**Commands:**
- `git status --short .agents _bmad/custom` (przed edycją) -- expected: pusty wynik albo lista cudzych zmian, zapisana w Implementation Notes.
- `grep -n -i "headless" .agents/skills/fp-lead-core/references/sessions.md .agents/skills/fp-lead-core/customize.toml _bmad/custom/fp-lead-core.toml` -- expected: co najmniej jedna linia z `--headless=new` w każdym pliku.
- `grep -n "account-read\|account-manual\|with a window" .agents/skills/fp-lead-core/references/sessions.md .agents/skills/fp-lead-core/customize.toml _bmad/custom/fp-lead-core.toml` -- expected: trafienia w każdym z trzech plików.
- `grep -n "tools/check-" .agents/skills/fp-lead-core/references/sessions.md` i `grep -n "Netflix account" .agents/skills/fp-lead-core/references/sessions.md` -- expected: punkt `Live checks: off` nadal zakazuje `tools/check-*` i konta Netflix.
- `uv run --no-project python -c "import tomllib,sys; [print(p, tomllib.load(open(p,'rb'))['workflow']['live_checks']) for p in sys.argv[1:]]" .agents/skills/fp-lead-core/customize.toml _bmad/custom/fp-lead-core.toml` -- expected: exit 0, `True` i `False`.
- `git diff --stat 31a221ea1a0fa8633edb8db859e0446d819fd6bd HEAD -- . ':(exclude)_bmad-output'` -- expected: tylko trzy pliki z Code Map (forma `':!_bmad-output'` daje exit 128, zob. plan 1.1).

Dev stage zapisuje każde polecenie z kodem wyjścia i commitem, na którym biegło.

**Manual checks (if no CLI):**
- Przeczytaj punkt z linii 35 `sessions.md` i oba komentarze: zdania krótkie, po angielsku, strona czynna; treść wyjątku jak w `AGENTS.md:49`; reszta punktu i plików bez zmian.

**Live (not-applicable: live checks off):**
- Uruchomienie testu L3 albo L4 z headless Edge jako dowód wyjątku -- `not-applicable`, powód `live checks off`; tych testów jeszcze nie ma albo nie należą do tego ticketu, a weryfikacja idzie przez czytanie, grep i parsowanie TOML.
</content>
</invoke>

## Auto Run Result

Status: ready-for-dev. Etap plan (bmad-build-auto, route `full`, pinned) zatrzymany po planowaniu na polecenie `Halt after planning.`; ran on ALDER, 2026-12-02, baza `31a221ea1a0fa8633edb8db859e0446d819fd6bd` (`git merge-base --is-ancestor` exit 0). `git status --short .agents _bmad/custom` przed planem: pusty wynik; `git add --refresh` exit 0, drzewo czyste. Polecenie parsowania TOML z `## Verification` sprawdzone na plikach przed zmianą: exit 0, `True` i `False`. Etap plan nie uruchamiał testów, aplikacji ani Edge (live checks off).
