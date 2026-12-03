---
title: '.gitattributes: stałe końce linii deferred-work.md'
type: chore
ticket: '17'
created: '2026-12-03'
status: built
baseline_revision: '42a3b03ead747b7a944e0ef51900314dbfc292c3'
route: full
route_source: pinned
risk: low
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** `_bmad-output/initiative-mediastation-mvp/deferred-work.md` nie ma reguły końca linii w `.gitattributes`. Przy `core.autocrlf=true` edycja z CRLF obraca cały plik (merge `c7a5b52` w tickecie 2.2; obrót i cofnięcie w 2.3, `547e1e9`, `d417dbc`) i psuje `git blame` (D5 retro, T4).

**Approach:** Dodaj do `.gitattributes` jedną regułę `text eol=lf` dla tego jednego pliku, z komentarzem. Indeks ma dziś LF, więc reguła nie zmienia treści pliku i nie wymaga commita normalizacji (Decision 2026-12-03 (auto), Sofia: wariant LF).

## Boundaries & Constraints

**Always:** Reguła ma dokładną ścieżkę pliku (bez wzorca `*.md` i bez wzorca katalogu). Komentarz nad regułą po angielsku, w stylu dwóch istniejących linii komentarza (powód i źródło: D5 retro epic-bramka-i-ci, T4). `.gitattributes` zostaje w LF w indeksie. Wynik `git add --renormalize` i `git status` idzie do planu.

**Never:** Nie commituj zmian `deferred-work.md` (ani treści, ani końców linii). Nie zmieniaj reguły `build-metrics.jsonl merge=union`. Nie dodawaj reguł dla innych plików. Nie zmieniaj `core.autocrlf` ani innej konfiguracji git. Nie wybieraj wariantu CRLF.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Stan po regule | reguła w `.gitattributes`, plik wyjęty ponownie z indeksu | `git ls-files --eol` daje `i/lf w/lf attr/text eol=lf` | gdy `w/crlf`: wyjmij plik ponownie (Design Notes) |
| Edycja z CRLF | kopia pliku z CRLF, `git add` w repo tymczasowym z tą samą regułą | indeks ma `i/lf`; ostrzeżenie git o zamianie CRLF na LF jest dozwolone | gdy `i/crlf`: reguła nie pasuje do ścieżki, popraw ścieżkę |
| Renormalizacja | `git add --renormalize <plik>` w drzewie ticketu | `git status --short` nie pokazuje `deferred-work.md` | gdy plik jest staged: nie commituj go, `git restore --staged`, zapisz wynik i powód w planie |

</intent-contract>

## Code Map

- `.gitattributes` -- dziś dwie linie komentarza i jedna reguła `build-metrics.jsonl merge=union`; plik w indeksie ma LF (`i/lf`). Dopisz regułę na końcu pliku.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- 4554 linii, `i/lf`; w tym worktree `w/crlf` (checkout z `core.autocrlf=true`), `attr/` puste. Tylko do odczytu w commitach; tickety 13, 15 i 16 też go edytują.
- Konfiguracja na ALDER: `core.autocrlf=true` (z `~/.gitconfig`), `core.eol=lf`. Reguła `text eol=lf` ma pierwszeństwo przed `core.autocrlf` dla tej ścieżki.

## Tasks & Acceptance

**Execution:**
- [ ] `.gitattributes` -- dopisz na końcu: linię komentarza (powód: `core.autocrlf=true` obracał plik w merge'ach i psuł `blame`; źródło: D5 retro epic-bramka-i-ci, T4) i regułę `_bmad-output/initiative-mediastation-mvp/deferred-work.md text eol=lf` -- jedna stała końcówka, zgodna z indeksem, bez commita normalizacji.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (tylko drzewo robocze, bez commitu) -- wyjmij plik ponownie z indeksu, aby drzewo dostało LF według reguły (Design Notes) -- verify (1) oczekuje `w/lf`.
- [ ] repo tymczasowe w `%TEMP%` -- próba z verify (4): `git init`, ten sam `.gitattributes`, kopia pliku pod tą samą ścieżką zapisana z CRLF, `git add`, `git ls-files --eol` -- dowód, że edycja z CRLF nie obraca pliku w indeksie. Usuń repo tymczasowe po próbie.
- [ ] plan -- zapisz w `## Verification` każde polecenie (polecenie, kod wyjścia, commit) i wynik `git status` po `--renormalize`.

**Acceptance Criteria:**
- Given reguła jest w `.gitattributes`, when uruchomisz `git check-attr -a _bmad-output/initiative-mediastation-mvp/deferred-work.md`, then wynik pokazuje `text: set` i `eol: lf`.
- Given reguła jest zacommitowana, when uruchomisz `git diff --stat 42a3b03ead747b7a944e0ef51900314dbfc292c3..HEAD`, then lista zmienionych plików ma tylko `.gitattributes` i ten plan.
- Given drzewo ticketu po commicie, when uruchomisz `git diff --ignore-cr-at-eol -- _bmad-output/initiative-mediastation-mvp/deferred-work.md`, then wynik jest pusty.

## Implementation Notes

- 2026-12-03, ALDER, dev etap 1. Baza `42a3b03e…` jest przodkiem HEAD (`78a7c3d`); drzewo czyste na starcie.
- `.gitattributes`: dopisano na końcu dwie linie komentarza (po angielsku) i regułę `_bmad-output/initiative-mediastation-mvp/deferred-work.md text eol=lf`. Plik w drzewie roboczym ma CRLF (checkout z `core.autocrlf=true`), więc dopisane linie też mają CRLF; indeks zostaje w LF (`i/lf`). Nie zmieniono reguły `build-metrics.jsonl merge=union`.
- Komentarz poprawiono po przeglądzie (dwie krótsze linie, strona czynna, bez twierdzenia o drzewie roboczym).
- `deferred-work.md`: tylko wyjęty ponownie z indeksu w drzewie roboczym (`rm` + `git checkout --`), po czym `w/lf`. Bez zmian w indeksie i bez commita.
- Próba w repo tymczasowym (`%TEMP%`, `core.autocrlf=true`, ta sama reguła, plik zapisany z CRLF): `git add` dał `i/lf w/crlf attr/text eol=lf` i ostrzeżenie o zamianie CRLF na LF (dozwolone). Repo usunięto.
- Plik zmieniony przez ten ticket: tylko `.gitattributes` i ten plan.

## Plan Change Log

## Review Triage Log

### 2026-12-03 — Review pass
- verdicts: 8 findings — high 0, medium 0, low 3, false 5, maybe-false 0
- findings:
  - `[false]` `[reject]` Blind Hunter: brak renormalizacji istniejącego pliku — `git ls-files --eol` pokazuje `i/lf`, więc indeks już ma LF; `git add --renormalize` zostawił `git status` bez pliku.
  - `[false]` `[reject]` Blind Hunter: ścieżka na sztywno, `**/deferred-work.md` objąłby więcej — intencja ticketu wprost mówi: jedna reguła dla tego jednego pliku, bez wzorca (Boundaries, Always).
  - `[false]` `[reject]` Blind Hunter: brak dowodu działania reguły — dowód jest w `## Verification` (check-attr, ls-files --eol, próba w repo tymczasowym); diff nie zawiera planu, bo plan jest osobnym plikiem tego samego commita.
  - `[low]` `[patch]` Blind Hunter: komentarz zbyt długi, strona bierna, twierdzi, że drzewo robocze zostaje w LF — poprawka: dwie linie do ok. 100 znaków, strona czynna, bez twierdzenia o edytorach; dostosowano w `.gitattributes`.
  - `[false]` `[reject]` Blind Hunter: edycje z narzędzi Windows nie są objęte — komentarz po poprawce mówi tylko o indeksie i checkoutach; `git add` zamienia CRLF na LF (próba w repo tymczasowym).
  - `[false]` `[reject]` Blind Hunter: istniejące gałęzie z kopią CRLF pokażą cały plik jako zmieniony — indeks i blob są w LF, merge porównuje blobów LF; `git add --renormalize` w tym worktree nie zmienił nic.
  - `[low]` `[reject]` Blind Hunter: inne pliki (`build-metrics.jsonl`) mają to samo ryzyko — intencja wyklucza reguły dla innych plików (Never); poza zakresem tego ticketu.
  - `[low]` `[reject]` Edge Case Hunter: zmiana nazwy pliku lub folderu inicjatywy wyłączy regułę po cichu — intencja wymaga dokładnej ścieżki bez wzorca; poprawka wymagałaby wzorca, którego intencja zabrania.
- Lenses bez znalezisk: Verification Gap (brak luk; brak testów dla `.gitattributes` w repo, a dowód to polecenia w planie), Intent Alignment (opis: diff realizuje wariant LF; wymagania (1)–(5) sprawdzają polecenia z planu, nie sam diff).

## Design Notes

Ten worktree ma plik w `w/crlf`, bo checkout przed regułą użył `core.autocrlf=true`. Sama reguła nie zmienia pliku w drzewie roboczym. Aby verify (1) dało `w/lf`, wyjmij plik ponownie po dopisaniu reguły, na przykład:

```
rm _bmad-output/initiative-mediastation-mvp/deferred-work.md
git checkout -- _bmad-output/initiative-mediastation-mvp/deferred-work.md
```

Blob w indeksie się nie zmienia, więc nie ma commita normalizacji. Na `master` w głównym checkoutcie plik ma już `w/lf` (opis ticketu), więc tam ten krok nie jest potrzebny. Gdy `git status` po regule pokaże plik jako zmieniony (inny stat), `git add --renormalize` z verify (3) musi zostawić go bez zmian w indeksie (CRLF czyści się do LF, ten sam blob).

## Verification

**Commands:**
- `git ls-files --eol _bmad-output/initiative-mediastation-mvp/deferred-work.md` -- expected: `i/lf w/lf attr/text eol=lf`.
- `git check-attr -a _bmad-output/initiative-mediastation-mvp/deferred-work.md` -- expected: `text: set`, `eol: lf`.
- `git diff --ignore-cr-at-eol -- _bmad-output/initiative-mediastation-mvp/deferred-work.md` -- expected: pusty wynik, exit 0.
- `git add --renormalize _bmad-output/initiative-mediastation-mvp/deferred-work.md` then `git status --short` -- expected: `deferred-work.md` nie jest staged ani zmieniony; zapisz pełny wynik `git status --short` w planie.
- Próba w repo tymczasowym (`git init` w `%TEMP%`, ten sam `.gitattributes`, kopia pliku z CRLF pod tą samą ścieżką, `git add`, `git ls-files --eol <ścieżka>`) -- expected: `i/lf ... attr/text eol=lf`; repo tymczasowe usunięte.
- `git diff --stat 42a3b03ead747b7a944e0ef51900314dbfc292c3..HEAD` -- expected: tylko `.gitattributes` i ten plan.
- `git ls-files --eol .gitattributes` -- expected: `i/lf`.

Ticket nie zmienia kodu .NET ani `web/`, więc nie wymaga pełnego biegu testów (`dotnet test`, `npm test`).

**Record of runs (ALDER, 2026-12-03; commit = HEAD `78a7c3d` plus the uncommitted change, committed right after the review; commands re-run after the comment patch):**
- `git merge-base --is-ancestor 42a3b03e… HEAD` -- exit 0.
- `git ls-files --eol _bmad-output/initiative-mediastation-mvp/deferred-work.md` -- exit 0: `i/lf    w/lf    attr/text eol=lf` (po `rm` + `git checkout --` pliku).
- `git check-attr -a _bmad-output/initiative-mediastation-mvp/deferred-work.md` -- exit 0: `text: set`, `eol: lf`.
- `git diff --ignore-cr-at-eol -- _bmad-output/initiative-mediastation-mvp/deferred-work.md` -- exit 0, pusty wynik (0 linii).
- `git add --renormalize _bmad-output/initiative-mediastation-mvp/deferred-work.md` -- exit 0. `git status --short` po nim (pełny wynik): ` M .gitattributes` i ` M _bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/tickets/story-gitattributes-stae-konce-linii-deferred-work-md-plan.md`. `deferred-work.md` nie jest staged ani zmieniony.
- Próba w repo tymczasowym (`git init`, `core.autocrlf=true`, `core.eol=lf`, ten sam `.gitattributes`, plik z CRLF, `git add`) -- exit 0: `i/lf    w/crlf  attr/text eol=lf`; ostrzeżenie `CRLF will be replaced by LF` (dozwolone); repo usunięte (sprawdzone: ścieżka nie istnieje).
- `git ls-files --eol .gitattributes` -- exit 0: `i/lf    w/crlf  attr/` (indeks w LF; attr puste, bo reguła dotyczy innej ścieżki).
- `git diff --stat 42a3b03e…..HEAD` po commicie -- wynik w handoffie (tylko `.gitattributes` i ten plan).
- Testy .NET/web: nie uruchamiano (ticket nie zmienia kodu). Log testów: brak.
- Punkty żywe: `not-applicable`, powód `live checks off`.

**Live (not-applicable: live checks off):**
- Brak punktów żywych w tym tickecie; każdy punkt żywy z opisu ticketu jest `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: built (dev stage, attempt 1, ran on ALDER). Base `42a3b03ead747b7a944e0ef51900314dbfc292c3` is an ancestor of HEAD. Variant LF per the ticket's Decision (2026-12-03 (auto), Sofia).

- Summary: `.gitattributes` has a two-line English comment and the rule `_bmad-output/initiative-mediastation-mvp/deferred-work.md text eol=lf`. The index of `deferred-work.md` was and is LF, so no normalization commit exists. `git add --renormalize` leaves the file unstaged. A trial repo in `%TEMP%` showed that an edit from CRLF gives `i/lf`.
- Files changed: `.gitattributes` (rule and comment), this plan.
- Review (4 lenses: blind-hunter, edge-case-hunter, verification-gap, intent-alignment): 8 findings; 1 patched (comment wording), 7 rejected with reasons in the triage log; 0 deferred.
- Follow-up review recommended: `false` (0 high, 0 medium patched).
- Verification: commands and exit codes in `## Verification`. No full test run (no code change).
- Residual risk: the exact-path rule stops matching if `deferred-work.md` or its initiative folder is renamed (rejected as out of intent, which requires an exact path).
