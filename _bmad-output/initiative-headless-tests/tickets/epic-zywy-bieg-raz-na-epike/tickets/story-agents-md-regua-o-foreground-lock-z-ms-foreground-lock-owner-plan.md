---
title: 'AGENTS.md: reguła o foreground.lock z MS_FOREGROUND_LOCK_OWNER, o przełączniku live_run i o znanym czerwonym kroku z pola excluded'
type: process
ticket: '20'
created: '2026-12-21'
status: done
baseline_revision: '29e6821770cb0befe51cfba90870e51889efd3c3'
route: process
branch: 'doc/process-live-run-flow'
---

# 6.20 (MED-132): reguły `AGENTS.md` po żywym biegu

Zbudował Smithy (`bmad-toolsmith`) na prośbę `process:` od Process Leada (`bb3a9211`), 2026-12-21, maszyna **ALDER** (`ALDER`, płyta `B760 Pro RS/D4`). Przed zmianą: w głównym checkoucie brak niezacommitowanych zmian `AGENTS.md` (`git status --short -- AGENTS.md` pusty, `master` `29e68217`). `AGENTS.md` ma w worktree CRLF (indeks LF, `core.autocrlf = true`): edycja jednym skryptem PowerShell (`ReadAllText`, `Replace`, `WriteAllText` UTF-8 bez BOM), po niej `git diff --stat` i liczba końców linii.

## Punkty wpisu

| Punkt | Stan przed wpisem | Co zrobiono |
|---|---|---|
| (a) akapit o `foreground.lock` | Już zrobione (6.12 i 6.18): ostatni punkt „Acceptance and verification” mówi, że lock pisze tylko `tools/live-run.ps1` (`New-LiveRunLockSeam`), `pause-measure.ps1` go tylko czyta, lock z `pid` równym `MS_FOREGROUND_LOCK_OWNER` (dziecko skryptu) jest wolny, a `Get-ForegroundLockState` i `Wait-ForegroundLock` znają plik nieobecny, `pid` martwy, `pid` użyty ponownie i nieczytelny plik starszy niż 5 s. | Bez zmiany. |
| (b) znany czerwony krok | Reguła ręcznego wykluczenia w planie („name the step and its DW entry in the plan (e.g. step 5 of `tools/check-netflix-dpad.ps1`, DW-96)”). Pole `excluded` jest na `master`: `tools/coverage-map.schema.md:29`, `tools/live-run.ps1` (36 trafień `excluded`), `tools/live-run/plan.ps1` (10), `tools/live-run/report.ps1` (5); ticket 6.7. | Zdanie zastąpione: krok wyklucza tylko pole `excluded` pozycji w `tools/coverage-map.json` (wpis `DW-<n>`, pozycja `live-only` albo `gap`), skrypt biegu ocenia go jako `excluded`, nie `fail`; nie wykluczać kroków ręcznie w planie. |
| (c) pułapka `__COMPAT_LAYER` | DW-476 ma `status: done` (`_bmad-output/initiative-mediastation-mvp/deferred-work.md:5089`, Update 2026-12-13, Dev 6.9, commity `866d5724` i `fe6f5d6f`: `Start-CheckChildProcess` i `Get-CheckChildEnvironment` w `tools/MediaStation.Checks.psm1`; `Start-CheckBrowser` i `check-shell-long-title.ps1` startują Edge bez zmiennej; „Wpis `AGENTS.md` o `__COMPAT_LAYER` znika we wpisie 20 epiki”). | Wpis „Known pitfalls” usunięty. |
| (d) przełącznik `live_run` w „Still the user's” | Częściowo zrobione w 6.18: `live_run` jest na liście przełączników użytkownika i „`live_run` is false until the user sets it”. Brakowało: skrypt czyta tylko ten klucz. | Dopisane: `tools/live-run.ps1` czyta tylko `live_run`, żaden inny przełącznik nie startuje ani nie zatrzymuje żywego biegu (AD-21). |

## Verification

Maszyna: ALDER.

1. Grep (`git grep -n -o` na `AGENTS.md`): `MS_FOREGROUND_LOCK_OWNER` → `AGENTS.md:59`; `field `excluded`` → `AGENTS.md:58`; ręczne wykluczenie w planie („in the plan (e.g. step 5”) → 0 trafień (zostaje tylko „Do not exclude a step by hand in a plan”); `__COMPAT_LAYER` → 0 trafień (DW-476 zamknięty). — pass
2. `git diff --stat` → `AGENTS.md | 5 ++---` (3 linie: 26, 58, 78); `git diff -U0` pokazuje tylko te linie; końce linii w worktree `crlf=77 lf=0` (przed: 78 linii CRLF, jedna linia usunięta), indeks bez zmiany EOL. — pass
3. Bramka raz, na końcu, razem z 6.19, na `88cb7a63` (`master` `29e68217`): `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 6.19-20` → exit 0, `MAP covered=33 live-only=252 gap=0`, `GATE PASS` (pełne liczby w planie 6.19, punkt 3). — pass
4. Wpis samodzielny jako linia `process:`: tekst, `verify` i ścieżki wystarczyły; wpisy 7, 9, 12 i 18 są na `master` `29e68217`. — pass

Żywe pozycje: brak; bieg żywy nie był uruchamiany (`not-applicable`, powód `live checks off`).

## Soczewki

- **Architektura:** AD-22 („mapa jest jedynym właścicielem wykluczenia … Epika flow poprawia regułę AGENTS.md o znanym czerwonym kroku”) i AD-21 („Przełączniki”: skrypt czyta tylko `live_run`; „epika flow dopisuje przypadek zmiennej do akapitu AGENTS.md o locku” — już jest). Zgodne.
- **Determinizm:** wykluczenie ma jedno źródło (pole mapy, sprawdzane przez test mapy i czytane przez skrypt), a nie tekst planu, który żaden skrypt nie czyta.
- **Leanness:** +2/−3 linie; usunięta pułapka, której przyczyny już nie ma w kodzie.
- **Duplikacja:** pełna reguła pola `excluded` jest w `tools/coverage-map.schema.md`; `AGENTS.md` ma jedno zdanie z odsyłaczem. Reguła przełącznika jest raz w „Still the user's” i raz (z odmową skryptu) w „Acceptance and verification”, bez powtórzenia treści.
