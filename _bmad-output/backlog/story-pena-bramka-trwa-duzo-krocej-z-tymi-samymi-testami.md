---
id: 67
type: story
title: "Pełna bramka trwa dużo krócej, z tymi samymi testami"
parent: backlog
after: []
refined: true
hitl: false
risk: medium
tracker_id: "MED-240"
remote: "nimbalyst://MED-240"
tracker_status: in-progress
---

# Pełna bramka trwa dużo krócej, z tymi samymi testami

## Description

Priorytet wysoki (P1), 2026-12-28. Decyzja użytkownika (przez Program Leada). Następny build backlogu, przed DW-639.

Pełna bramka (`tools/run-gates.ps1`) trwa ok. 42 min na ALDER i spowalnia każdy ticket. Ma trwać najwyżej 20 min i uruchamiać te same przypadki w tych samych edycjach, bez nowej losowej czerwieni.

Pomiar wyjściowy: bramka scalenia backlog-66 na `874bd92b`, ALDER (i7-12700F, 20 wątków), `GATE PASS`, 05:19:40–06:01:34. Kroki biegną jeden po drugim:

| Krok | Czas | Co w nim najdłuższe |
| --- | --- | --- |
| `selftests` | 1221 s | `live-run` 192 + 185 s, `check-netflix-dpad` 172 + 164 s, `node --test` 157 s, `probe-tiles` 46 + 43 s, `check-osk-netflix` 33 + 30 s; po kolei |
| czyste checki (14 kroków) | 656 s | `check-checks-module` 178 + 135 s, `check-watch-keys-prompt` 115 + 111 s |
| `npm-test-edge` | 416 s | 14 plików po kolei (`fileParallelism: false`); `shell-settings` 98 s, `shell-programs` 60 s, `harness` 56 s, `website` 45 s; 24 grudnia 135 s |
| `dotnet-test` | 179 s | |
| reszta | ok. 45 s | |

Kierunek (metodę wybiera plan):

- **Równoległość** w `selftests` i w czystych checkach, z limitem biegów naraz zależnym od liczby procesorów.
- **`npm-test-edge`**: skąd wzięło się 280 s (start Edge na przypadek, stałe czekania, pliki po kolei).
- **Powtórzona praca i stałe czekania** w najdłuższych self-testach. Najdłuższy pojedynczy bieg wyznacza dół czasu (dziś 192 s), więc sama równoległość może nie wystarczyć.

Błąd limitu kroku (CI, bieg 52231283453 na `be7bc8c1`, 2026-12-28): `selftests` doszedł do limitu 30 min, a `Read-LogText` (`tools/run-gates.ps1`, `ReadAllText`) rzucił „being used by another process” na `selftests.out.tmp`. Skrypt skończył się wyjątkiem: bez linii `FAIL`, bez czystych checków i bez raportu. `Stop-OwnTree` czyta listę procesów raz, więc nie widzi procesu, którego rodzic już nie żyje, ani dziecka uruchomionego po odczycie. Ten sam wzór jest w `tools/run-all-check-selftests.ps1`; plan go sprawdza.

## Requirements

- **REQ-01 — Czas:** WHEN pełna bramka biegnie na ALDER bez innej bramki, `run-gates.ps1` shall skończyć najwyżej po 20 min od startu do linii `GATE`.
- **REQ-02 — Te same przypadki:** Bramka shall uruchomić każdy przypadek, który biegł przed zmianą, w każdej edycji PowerShella, w której biegł (nazwy z inwentarza `RUNNER`: dotnet, vitest, vitest-edge, node, selftest, check).
- **REQ-03 — Bez osłabiania:** Zmiana shall nie dodać ponowienia, wyciszenia, `skip`, słabszej asercji ani wyboru kroków po zmienionych plikach (AD-20: zawsze cały zestaw).
- **REQ-04 — Limit równoległości:** Bramka shall ograniczać liczbę biegów naraz według liczby procesorów maszyny.
- **REQ-05 — Wspólne zasoby:** IF dwa biegi używają tego samego zasobu (plik o stałej nazwie, port, mutex, `%LOCALAPPDATA%\MediaStation`, pid, drzewo procesów, próg zegara ściany) i nie da się ich rozdzielić, THEN bramka shall uruchomić je po kolei, a plan shall zapisać powód.
- **REQ-06 — Czerwień:** IF jeden z biegów równoległych pada, THEN krok shall dać `FAIL`, raport `GATE FAIL`, a wynik shall nazwać check, edycję i przypadek.
- **REQ-07 — Osobne wyjścia:** Wyjścia biegów równoległych shall nie mieszać się w logu kroku ani w plikach wyników.
- **REQ-08 — Kontrakt bramki:** Mutex bramki, kody wyjścia, `merge_checks`, parametry wywołania bramki i kolejność oraz format linii raportu shall zostać bez zmian; wszystkie kroki biegną mimo czerwonego, `coverage-map` jest ostatni, zależności danych między krokami zostają, a pulpit nie jest zajmowany.
- **REQ-09 — Plan z liczbami:** Plan shall podać oczekiwany czas każdego kroku, a po budowie czas zmierzony.
- **REQ-10 — Limit kroku kończy się raportem:** IF krok bramki przekroczy swój limit czasu, THEN skrypt shall zatrzymać całe drzewo procesów kroku, dać linię `FAIL <krok>` z powodem `timed out after ...`, uruchomić następne kroki i skończyć linią `GATE FAIL`, także wtedy, gdy proces potomny przeżyje i dalej trzyma plik wyjścia kroku.

## Invariants & Boundaries

- Must not change: `src/`, werdykty i kody wyjścia bramki, limity zegara ściany w testach bez dowodu z pomiaru.
- Poza ticketem: DW-639 (`probe-moonlight.ps1`), chyba że równoległość go wymaga; wtedy tylko atrapa w jego self-teście.
- Poza ticketem: zmiana tekstu AD-20 (Winston), `deferred-work.md`, wartości `LimitMinutes` i limit joba CI (ticket 5.2; to on naprawia czerwone CI).

## Verification

Na bieżącej maszynie (zapisz jej nazwę w planie). Build **nie** uruchamia pełnej bramki `tools/run-gates.ps1` (decyzja użytkownika 2026-12-28: pełna bramka biegnie tylko przy scaleniu ticketu i w CI). Build dowodzi zmiany biegami zmienionych kroków, pod mutexem bramki: `tools/run-all-check-selftests.ps1`, kroki czystych checków, `npm run test:edge` (tylko te, które ticket zmienia) i `tools/run-gates.ps1 -SelfTest` w obu edycjach.

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| REQ-09 | zmienione kroki | oczekiwany czas całej bramki i zmierzony czas każdego zmienionego kroku w planie | logi biegów kroków |
| REQ-02 (build) | nazwy przypadków zmienionych kroków przed i po | zbiór „przed” zawiera się w zbiorze „po” w każdej edycji; nazwy ze zmienną częścią plan wymienia | porównanie wyników zmienionych kroków |
| REQ-04 | zmienione kroki z małym limitem równoległości, jak na runnerze CI | zielone | biegi kroków |
| REQ-05, brak losowej czerwieni | ten sam commit | każdy zmieniony krok przechodzi co najmniej 3 razy z rzędu | logi biegów kroków |
| REQ-06, REQ-07 | czerwony krok zastępczy w biegu równoległym | `FAIL` z nazwą checku i edycji, `GATE FAIL`, wyjścia nie są zmieszane | przypadek self-testu |
| REQ-08 | self-test bramki | zielony w 5.1 i 7 | `tools/run-gates.ps1 -SelfTest` |
| REQ-10 | krok przekracza limit, a osierocony proces potomny trzyma jego plik wyjścia | `FAIL <krok>` z `timed out after ...`, następne kroki biegną, `GATE FAIL`; przypadek czerwony na starym kodzie, zielony na nowym | przypadek w `tools/run-gates.ps1 -SelfTest` w 5.1 i 7 |
| REQ-01 | bramka scalenia (Backlog Lead), bez innej bramki | `GATE PASS` najwyżej po 20 min; porównanie z logiem backlog-66 (ok. 42 min) | log bramki scalenia |
| REQ-02, REQ-03 | inwentarz całej bramki scalenia i backlog-66 | zbiór nazw „przed” zawiera się w „po” w każdym runnerze i edycji; `coverage-map` zielony | porównanie plików `<LogDir>\inventory` |

Verify: Build dowodzi zmienionych kroków; czas ściany całej bramki, `GATE PASS`, próg z „Done when” i porównanie całego inwentarza kończy bramka scalenia, którą uruchamia Backlog Lead. Czas na runnerze CI znamy dopiero po pushu użytkownika: punkt po scaleniu, nie blokada. Żywe punkty: `not-applicable`, `live checks off`.

## References

- parent — brak (backlog)
- code — tools/run-gates.ps1 (`$stepTable`, czyste checki, limity kroków)
- code — tools/run-all-check-selftests.ps1 (nagłówek: biegi po kolei, bo część self-testów używa plików o stałych nazwach)
- code — web/vitest.edge.config.ts (`fileParallelism: false`)
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-20
- deferred — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-526 (limit kroku `selftests`), DW-552 (krótkie limity w `live-run`), DW-512 (przypadek widzi wszystkie powłoki maszyny), DW-639 (ten sam wzór: drzewo procesów zatrzymane z jednego odczytu; wpis wymienia `probe-moonlight.ps1` i `run-gates.ps1`)
- wcześniejsza praca — backlog-45 (self-test `live-run`), backlog-61 (`drift-probe-assess.test.mjs`), ticket 3.30 (self-test bramki w częściach)

## Notes

- Decision (użytkownik, przez Program Leada, 2026-12-28): ticket jest następnym buildem backlogu; dużo krótsza bramka, bez utraty checków i asercji i bez nowej losowej czerwieni.
- Decision (użytkownik, 2026-12-28, `83e6fce9`): pełna bramka biegnie tylko przy scaleniu ticketu i w CI, także nie dla pomiaru czasu. Backlog Lead wycofał swój wyjątek z 3 pełnymi bramkami (2026-12-28 (auto)).
- Decision (2026-12-28 (auto), Sofia): próg 20 min. Same równoległe `selftests`, czyste checki (dziś 1877 s, najdłuższy bieg 192 s) i pliki L3 dają szacunek ok. 15 min, więc próg zostawia zapas na obciążenie. `risk: medium`, bo błąd daje losową czerwień albo cichą utratę testu.
- Decision (2026-12-28 (auto), Sofia): sposób wymuszenia małego limitu równoległości (REQ-04) wybiera build; wywołanie bramki w `merge_checks` i CI się nie zmienia.
- Decision (2026-12-28 (auto), Backlog Lead): błąd limitu kroku (REQ-10) wchodzi do backlog-67, bo ten ticket i tak zmienia uruchamianie kroków, a osobny ticket kosztowałby następną pełną bramkę.
- Po scaleniu (praca Winstona): AD-20 opisuje kroki jeden po drugim i `run-all-check-selftests` „po kolei”; po tickecie trzeba to zaktualizować.
