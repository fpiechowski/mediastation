---
title: 'fp-lead-core: ta sama granica w skillu i w konfiguracji projektu'
type: chore
ticket: '2'
created: '2026-12-02'
status: built
baseline_revision: 'f9a7351d8db2b8416d44be187a96186cfa8e336b'
route: full
route_source: pinned
risk: low
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad/custom/languages.toml'
warnings: []
deferred:
  - summary: >-
      `fp-ticket-lead/SKILL.md:21` i `fp-verification/SKILL.md:20` nadal mówią „no Edge” przy wyłączonych żywych checkach, bez wyjątku headless.
    evidence: |-
      Oba pliki mają to samo, bezwzględne sformułowanie. Ticket Lead pisze briefy etapów z `fp-ticket-lead` („The switches”), więc brief etapu może nadal zabraniać headless Edge L3/L4 na fixture'ach. Ticket wyłącza oba pliki (Decision 2026-12-02 (auto), Sofia).
    location: >-
      .agents/skills/fp-ticket-lead/SKILL.md:21; .agents/skills/fp-verification/SKILL.md:20
    severity: low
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

- Maszyna: ALDER (`hostname` = alder), 2026-12-02. Baza `31a221ea1a0fa8633edb8db859e0446d819fd6bd` jest przodkiem HEAD (exit 0). HEAD na starcie `f9a7351d8db2b8416d44be187a96186cfa8e336b`, zapisany w `baseline_revision`.
- `git status --short .agents _bmad/custom` przed edycją: pusty. Żadna cudza zmiana nie jest w tym biegu.
- `sessions.md:35`: „does not launch the app or Edge” zmienione na „does not launch the app or Edge (with the one exception below)”, potem zdania wyjątku według wzoru A, potem „Otherwise the session runs only tests, …”. Reszta punktu bez zmian.
- `customize.toml` i `_bmad/custom/fp-lead-core.toml`: komentarz `live_checks` dostał wyjątek według wzoru B. Po review pierwsze zdanie komentarza projektu mówi „Edge (with the one exception below)”, a dotknięte linie komentarza są zawinięte od nowa na ok. 100 znaków. Zmieniły się tylko linie `#`; wartości `live_checks` są te same (`true` i `false`).
- Żaden test, aplikacja, Edge ani `tools/check-*` nie biegły (live checks off). Ticket zmienia sam tekst, więc `dotnet test` i bieg `web/` nie były potrzebne.

## Plan Change Log

## Review Triage Log

### 2026-12-02 — Review pass
- verdicts: 16 findings — high 0, medium 0, low 13, false 3, maybe-false 0
- findings:
  - `[low]` `[defer]` Blind 1: inne skille (`fp-ticket-lead`, `fp-verification`, Leady) mogą nadal podawać starą regułę — to sformułowanie istniało wcześniej i leży poza ticketem (Decision 2026-12-02 (auto), Sofia); brief etapu może nadal zabraniać headless Edge; dopisane do `deferred` i do `Open` handoffu.
  - `[low]` `[patch]` Blind 2: pierwsze zdanie w `fp-lead-core.toml` mówiło „Edge” bez zastrzeżenia przed wyjątkiem — poprawione: „Edge (with the one exception below)”.
  - `[low]` `[reject]` Blind 3: „L3 and L4 tests on fixtures” nie ma definicji operacyjnej — brzmienie jest z `AGENTS.md:49` (ticket 1), a ticket wymaga tego samego brzmienia; definiują to AD-18 i AD-19; cecha testu albo filtr to nowy zakres.
  - `[false]` `[reject]` Blind 4: współbieżność i sprzątanie headless Edge — AD-18 i AD-19 ustalają tymczasowy profil i port testów L3/L4; ticket zmienia tylko tekst granicy; żaden kod tu nie uruchamia Edge.
  - `[false]` `[reject]` Blind 5a: linia może przekroczyć limit 1800 znaków — limit dotyczy wiadomości raportów; brief ponad 3500 znaków idzie do pliku (`sessions.md`, „Launching”), więc dłuższa linia jest dozwolona.
  - `[low]` `[reject]` Blind 5b: STE, jedna instrukcja na zdanie, i „also with `false`” — wyjątek jest rozbity na krótkie zdania w stronie czynnej; „also” pochodzi z `AGENTS.md:49`; brak nazwanej szkody.
  - `[low]` `[patch]` Blind 5c: poszarpane zawinięcie komentarza w `customize.toml` — dotknięte linie zawinięte od nowa na ok. 100 znaków.
  - `[false]` `[reject]` Blind 6: brak zapisu decyzji — decyzja jest zapisana u właściciela: w `description` ticketu (Decision 2026-12-02 (auto)) i w Design Notes tego planu; `AGENTS.md:49` też nie ma datowanej notki.
  - `[low]` `[defer]` Edge 1: `fp-ticket-lead/SKILL.md:21` zachowuje „no Edge” — ta sama przyczyna co Blind 1; w `deferred`.
  - `[low]` `[defer]` Edge 2: `fp-verification/SKILL.md:20` zachowuje „no Edge” — ta sama przyczyna co Blind 1; w `deferred`.
  - `[low]` `[reject]` Edge 3: „AD-18 and AD-19 of the architecture” bez ścieżki — decyzja w Design Notes: linia ma zostać krótka, a pełna ścieżka jest w `AGENTS.md:49`; w tym drzewie jest jeden dokument architektury.
  - `[low]` `[reject]` Edge 4: wyjątek projektowy w ogólnym `customize.toml` skilla — `customize.toml` i `sessions.md` w `fp-lead-core` już nazywają rzeczy projektu (`tools/check-*`, Netflix, `merge_checks`); ticket nazywa ten plik; decyzja w Design Notes.
  - `[low]` `[patch]` Edge 5: osierocone krótkie linie komentarza po wstawce — ta sama poprawka co Blind 5c, także w `fp-lead-core.toml`.
  - `[low]` `[defer]` Intent 1: pliki, które powtarzają regułę (`fp-ticket-lead`, `fp-verification`, `ticket-builds.md:40`, `review.md:19`), bez zmian — ta sama przyczyna co Blind 1; `review.md:18-19` i `SKILL.md:77` mówią o `live_checks` bez Edge (Code Map), więc w `deferred` zostają dwa skille.
  - `[low]` `[patch]` Intent 2: niekwalifikowane „Edge” w `fp-lead-core.toml:15` — ta sama poprawka co Blind 2.
  - `[low]` `[patch]` Intent 3: ponowne zawinięcie komentarza zostawia krótką linię w `customize.toml` — ta sama poprawka co Blind 5c.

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

**Record (dev stage, ALDER, 2026-12-02).** Polecenia biegły na HEAD `f9a7351d8db2b8416d44be187a96186cfa8e336b` z niezatwierdzonym drzewem roboczym tego ticketu (trzy pliki; po poprawkach review). Ten sam stan trafia do commitu ticketu; jego SHA jest w handoffie.

| # | Polecenie | Exit | Wynik |
|---|-----------|------|-------|
| 1 | `git merge-base --is-ancestor 31a221ea… HEAD` | 0 | baza jest przodkiem |
| 2 | `git status --short .agents _bmad/custom` (przed edycją) | 0 | pusty |
| 3 | `grep -c -i -- "--headless=new"` na trzech plikach | 0 | po 1 linii w każdym pliku |
| 4 | `grep -c "account-read"`, `"account-manual"`, `"with a window"` na trzech plikach | 0 | po 1 trafieniu w każdym pliku, dla każdego wzorca |
| 5 | `grep -c "tools/check-"` i `grep -c "Netflix account"` na `sessions.md` | 0 | po 1 (punkt `Live checks: off` nadal zabrania obu) |
| 6 | `uv run --no-project python -c "…tomllib…"` na obu TOML | 0 | `customize.toml` `True`, `fp-lead-core.toml` `False` |
| 7 | `git diff --stat f9a7351… -- . ':(exclude)_bmad-output'` | 0 | trzy pliki: `customize.toml`, `sessions.md`, `fp-lead-core.toml` (19 wstawień, 11 usunięć) |
| 8 | `git diff --check -- .agents _bmad/custom` | 0 | brak błędów białych znaków |

Test log rule: żaden pełny bieg testów nie biegł (ticket zmienia sam tekst), więc nie ma `1.2-dev-test-<k>.log` i nie ma czerwonych testów.
Polecenie 7 liczy od HEAD ticketu `f9a7351…`, który zmienia względem bazy `31a221ea…` tylko `_bmad-output`, więc lista plików jest ta sama co względem bazy.

**Manual checks (if no CLI):**
- Przeczytaj punkt z linii 35 `sessions.md` i oba komentarze: zdania krótkie, po angielsku, strona czynna; treść wyjątku jak w `AGENTS.md:49`; reszta punktu i plików bez zmian.

**Live (not-applicable: live checks off):**
- Uruchomienie testu L3 albo L4 z headless Edge jako dowód wyjątku -- `not-applicable`, powód `live checks off`; tych testów jeszcze nie ma albo nie należą do tego ticketu, a weryfikacja idzie przez czytanie, grep i parsowanie TOML.

## Auto Run Result

Status: built. Dev stage (bmad-build-auto, route `full`, pinned) na ALDER, 2026-12-02, baza `31a221ea1a0fa8633edb8db859e0446d819fd6bd`.

- Zmiana: wyjątek z `AGENTS.md:49` (headless Edge L3/L4 na fixture'ach nie jest żywym checkiem; Edge z oknem, `account-read` i `account-manual` zostają żywym biegiem) jest teraz w trzech miejscach: w linii `Live checks: off` (`sessions.md`, krok 2 „Launching”) oraz w komentarzach `live_checks` w `customize.toml` i `_bmad/custom/fp-lead-core.toml`. Wartości `live_checks` bez zmian.
- Pliki: `.agents/skills/fp-lead-core/references/sessions.md` (linia briefu), `.agents/skills/fp-lead-core/customize.toml` (komentarz), `_bmad/custom/fp-lead-core.toml` (komentarz) i ten plan.
- Review (thorough, cztery soczewki): 16 ustaleń, wszystkie `low` lub `false`. Patche: 5 wierszy (kwalifikator „with the one exception below” w `fp-lead-core.toml` i ponowne zawinięcie komentarzy). Odroczone: 4 wiersze (jedna przyczyna: `fp-ticket-lead/SKILL.md:21` i `fp-verification/SKILL.md:20`), jeden wpis w `deferred` na dwa pliki. Odrzucone: 7 wierszy (Blind 3, 4, 5a, 5b, 6; Edge 3, 4) z powodami w Review Triage Log.
- `followup_review_recommended`: `false` (żaden patch `high`, mniej niż dwa `medium`).
- Weryfikacja: osiem poleceń z tabeli w `## Verification`, wszystkie exit 0. Pozycje żywe: `not-applicable`, powód `live checks off`.
- Ryzyka resztkowe: `fp-ticket-lead` i `fp-verification` nadal zabraniają Edge bez wyjątku, więc brief etapu ticketu może zabronić headless Edge L3/L4, dopóki ktoś spoza tej epiki ich nie zmieni (w `Open` handoffu).
