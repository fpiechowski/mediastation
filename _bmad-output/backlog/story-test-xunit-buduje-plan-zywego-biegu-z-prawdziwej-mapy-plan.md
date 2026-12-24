---
title: 'Test xUnit buduje plan żywego biegu z prawdziwej mapy'
type: chore
ticket: '55'
created: '2026-12-24'
status: blocked
baseline_revision: '8f66a8f6d42e6974fafc7b048b646663c2d6a540'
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
deferred:
  - summary: >-
      DW-NEW-backlog-55-1: test `BrowserHostTests.A_reply_within_two_seconds_is_not_a_timeout` jest czerwony, gdy odpowiedź nie dojdzie w 100 ms czasu ściennego.
    evidence: |-
      Pełny bieg testów na 53b68934 (log backlog-55-dev-test-2.log): wpis `textInsertDropped` po przesunięciu sztucznego zegara. Bieg na 79b566ba był zielony.
    location: >-
      tests/MediaStation.Core.Tests/BrowserHostTests.Osk.cs:183
    severity: medium
blocked_at: "2026-12-24"
blocked_reason: "patch verification failed"
---

<intent-contract>

## Intent

**Traces:** REQ-01, REQ-02, REQ-03, REQ-04, REQ-05

**Problem:** Żaden krok bramki nie buduje planu żywego biegu z `tools/coverage-map.json`. Zmiana mapy może dać `run`, który parser odrzuca (`bad-run`), albo dwa razy to samo wywołanie, i bramka tego nie złapie (DW-542).

**Approach:** Nowa klasa testów xUnit uruchamia `tools/live-run.ps1 -ShowPlan` na mapie repo i ocenia linie `PLAN`. Ta sama ocena czyta plan złej kopii mapy i musi podać problem. Krok `dotnet-test` bramki już uruchamia ten test.

## Boundaries & Constraints

**Always:**
- Jedna funkcja oceny dla mapy repo i dla złych kopii. Zwraca listę problemów; pusta lista to wynik zielony.
- Test uruchamia skrypt tylko z `-ShowPlan` (i `-MapPath` dla kopii).
- `LOCALAPPDATA` procesu potomnego wskazuje pusty folder tymczasowy. Test usuwa folder w `finally`.
- Test nie przypina liczby wywołań, listy wywołań ani `id` pozycji mapy: mapa rośnie (backlog-49).
- Kod i komentarze po angielsku. Klasa i metody bez `[Trait("Category", "Desktop")]`.

**Never:**
- Zmiana `tools/live-run.ps1`, `tools/live-run/`, `tools/run-gates.ps1`, `tools/coverage-map.json` albo przełącznika `live_run`.
- Test, który wymaga `live_run = false`: przełącznik należy do użytkownika, a `-ShowPlan` go nie czyta.
- Odczyt lub zapis prawdziwego `%LOCALAPPDATA%\MediaStation` w teście.
- Zmiana plików buildów w toku: backlog-49, 51, 52, 53, 56, 58, 60, 61.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| REQ-01 | Mapa repo | `-ShowPlan` | exit 0, jedna linia podsumowania, `bad=0`, `run` > 0, co najmniej jedna linia `PLAN RUN` | Ocena bez problemów |
| REQ-02 | Mapa repo | linie `PLAN RUN` | każda linia jest inna (porównanie ordinal) | Ocena bez problemów |
| REQ-02 | Powtórzone wywołanie | kopia mapy + dwie pozycje: `tools/check-fake.ps1 -A` i `tools/check-fake.ps1  -A` (dwie spacje) | exit 0, dwie równe linie `PLAN RUN` | Ocena podaje powtórzony tekst |
| REQ-03 | Zły `run` | kopia mapy + pozycja z `run` `tools/check-fake.ps1 $x` | exit 0, `bad=1`, linia `PLAN BAD-RUN tools/check-fake.ps1 $x` | Ocena podaje `bad=1` i tę linię |
| REQ-01 | Plan bez wywołań checków | mapa z `"items": []` | exit 0, `run=0`, brak `PLAN RUN` | Ocena podaje problem |
| REQ-01 | Skrypt nie daje planu | plik mapy nie istnieje | exit różny od 0, brak podsumowania | Ocena podaje kod wyjścia i brak linii |
| REQ-04 | Skutki uboczne | każdy bieg wyżej, `LOCALAPPDATA` = folder tymczasowy | po biegu nie ma w nim folderu `MediaStation` | Test jest czerwony, gdy folder jest |

</intent-contract>

## Code Map

- `tests/MediaStation.Core.Tests/LiveRunPlanScriptTests.cs` -- nowy plik, cała praca kodu.
- `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs` -- wzór: `Run` (`:209`; host, argumenty `-NoProfile -NonInteractive -ExecutionPolicy Bypass -File`, limit czasu, odczyt strumieni), `FindRepoRoot` (`:281`), kopia mapy przez `JsonNode` (`:130-138`), `Theory` dla `pwsh` i `powershell`. Bez zmian.
- `tests/MediaStation.Core.Tests/InstallScriptTests.cs:391` -- wzór: `info.Environment["LOCALAPPDATA"]`.
- `tools/live-run.ps1:247-259` -- `Get-LiveRunPlanLines`: `PLAN L5`, `PLAN RUN`, `PLAN BAD-RUN`, `PLAN SKIP needs-person`, potem `PLAN invocations=<n> run=<a> skip=<b> bad=<c> l5=<d>`. `:5832` to gałąź `-ShowPlan`. Tylko odczyt.
- `tools/live-run/plan.ps1:26-141` -- parser i `Get-LiveRunPlan`. Czyta z pozycji tylko `id`, `status`, `run`, `needsPerson`; pomija `covered` i `desktop:*`. Tylko odczyt.
- `tools/MediaStation.Checks.psm1:98`, `tools/live-run/start.ps1:126-128` -- blokada (`MediaStation\pause-measure\foreground.lock`) i raporty (`MediaStation\live-runs`) leżą pod `LOCALAPPDATA`. Tylko odczyt.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:5853-5862` -- DW-542, `status: open`. Plik ma końce linii LF.

## Tasks & Acceptance

**Execution:**
- [x] `tests/MediaStation.Core.Tests/LiveRunPlanScriptTests.cs` -- dodać funkcję oceny (kod wyjścia i linie → lista problemów) oraz uruchamianie skryptu z limitem 2 min i tymczasowym `LOCALAPPDATA`; każdy bieg sprawdza też brak folderu `MediaStation` -- REQ-01, REQ-02, REQ-04.
- [x] `tests/MediaStation.Core.Tests/LiveRunPlanScriptTests.cs` -- dodać `Theory` (pwsh 7 i Windows PowerShell 5.1) na mapie repo: ocena bez problemów; komunikat błędu podaje problemy i wyjście skryptu -- REQ-01, REQ-02.
- [x] `tests/MediaStation.Core.Tests/LiveRunPlanScriptTests.cs` -- dodać testy ujemne z matrycy (zły `run`, powtórzenie, pusta mapa, brak pliku mapy), w pwsh 7; każdy sprawdza treść problemu, nie tylko to, że lista nie jest pusta -- REQ-02, REQ-03.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-542: `status: done <data dnia zmiany>`; na końcu wpisu dodać linię `Update <data> (auto), Dev backlog-55 (MED-168), ran on <maszyna>: ...` z nazwą klasy testów, commitem kodu, wynikiem i ścieżką ticketu -- REQ-05.
- [x] `_bmad-output/backlog/story-test-xunit-buduje-plan-zywego-biegu-z-prawdziwej-mapy-plan.md` -- zapisać maszynę, komendy, kody wyjścia, commit i czerwony wynik oceny na złej mapie -- Verify ticketu.

**Acceptance Criteria:**
- REQ-01: WHEN the test runs `tools/live-run.ps1 -ShowPlan` on the map of the repository, the script shall exit with 0 and print `bad=0` and a `run` count above 0.
- REQ-02: WHEN the test compares the `PLAN RUN` lines of that plan, no line shall occur twice.
- REQ-03: WHEN the same assessment reads the plan of a map copy with a `run` that the parser rejects, the assessment shall be red and shall name that `run`.
- REQ-04: WHILE a test of the class runs the script, the script shall make no `foreground.lock` and no run report.
- REQ-04: WHEN `dotnet test` runs with `--filter "Category!=Desktop"`, every test of the class shall run.
- REQ-05: WHEN the ticket ends, DW-542 shall have `status: done` with the date and an `Update` line with the evidence and a reference to backlog-55.

## Implementation Notes

- Maszyna etapu dev: ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`).
- Pliki: `tests/MediaStation.Core.Tests/LiveRunPlanScriptTests.cs` (nowy, 6 testów: `Theory` w pwsh 7 i 5.1 na mapie repo i 4 testy ujemne), `deferred-work.md` (DW-542 zamknięty, nowy DW-NEW-backlog-55-1), ten plan.
- Kod jest zgodny z planem. Przegląd zmienił tylko komentarz klasy i linię `Update` DW-542.
- Przesłanka DW-542 i ticketu jest częściowo błędna: self-test `tools/live-run.ps1` (przypadek `plan-real-map-has-no-bad-run-and-every-live-item-is-planned`, `:647`) już żąda `Bad` = 0 na mapie repo, a krok `selftests` bramki go uruchamia. Nowy test dodaje kontrolę powtórzonych linii `PLAN RUN` i bieg `-ShowPlan` w obu edycjach.
- Trzy pełne biegi testów po kolei dały różne wyniki: 0 czerwonych, 2 czerwone, 1 czerwony. Czerwone testy mierzą czas i są w klasach, których ticket nie zmienia. Nowa klasa dodaje do biegu 6 krótkich procesów PowerShell (po około 1,5 s).

## Plan Change Log

## Review Triage Log

### 2026-12-24 — Review pass
- verdicts: 21 findings — high 0, medium 0, low 11, false 10, maybe-false 0
- findings:
  - `[low]` `[reject]` blind-hunter: plan nie ma jeszcze dowodów etapu dev — dotyczy tylko pliku planu tego buildu; Finalize zapisuje dowody.
  - `[low]` `[patch]` blind-hunter: linia `Update` DW-542 jest niepełna — uzupełniona o wszystkie warunki czerwieni, czerwony wynik na złej mapie i brak biegu pełnej bramki.
  - `[low]` `[patch]` blind-hunter: komentarz klasy obiecuje "to samo wywołanie", a porównanie jest tekstowe — komentarz mówi teraz o tym samym tekście linii `PLAN RUN`.
  - `[false]` `[reject]` blind-hunter: test braku pliku mapy może przejść z innego powodu — test sprawdza ocenę skryptu, który nie daje planu, z dowolnego powodu; zepsuty skrypt daje czerwony test na mapie repo.
  - `[low]` `[reject]` blind-hunter: ścieżka limitu czasu i `Directory.Delete` mogą zasłonić błąd — tylko przy przekroczeniu 2 min (bieg trwa około 1,4 s); poprawka dodaje strażników; `CoverageMapTestScriptTests` ma ten sam wzór.
  - `[false]` `[reject]` blind-hunter: zapis przez `GetFolderPath` ominąłby dowód REQ-04 — gałąź `-ShowPlan` tylko czyta mapę i config i drukuje; blokada (`MediaStation.Checks.psm1:98`) idzie z `$env:LOCALAPPDATA`; `GetFolderPath` w `tools/live-run.ps1` służy tylko strażnikom, które odmawiają.
  - `[low]` `[patch]` edge-case-hunter: dwa `run` różne tylko wielkością liter dają dwie linie — porównanie ordinal zostaje (matryca intencji i REQ-02 mówią o tekście); poprawiony komentarz (ta sama przyczyna co komentarz wyżej).
  - `[false]` `[reject]` edge-case-hunter: proces potomny skryptu może trzymać strumienie — `-ShowPlan` nie uruchamia żadnego procesu.
  - `[low]` `[reject]` edge-case-hunter: wyjątek z `Directory.Delete` może dać czerwień — ten sam powód co przy ścieżce limitu czasu.
  - `[low]` `[patch]` verification-gap: przesłanka DW-542 jest częściowo błędna, bo przypadek `plan-real-map-has-no-bad-run-and-every-live-item-is-planned` self-testu `tools/live-run.ps1` już żąda `Bad` = 0 na mapie repo — sprawdzone w `tools/live-run.ps1:647`; linia `Update` to zapisuje.
  - `[false]` `[reject]` intent-alignment: test ma tylko jeden rodzaj złego `run` (zmienna) — REQ-03 żąda jednego, a ocena nie zależy od rodzaju.
  - `[false]` `[reject]` intent-alignment: nic nie sprawdza, że bramka widzi test — krok `dotnet-test` (`tools/run-gates.ps1:192`) biegnie z filtrem `Category!=Desktop`, a klasa nie ma tej cechy.
  - `[false]` `[reject]` intent-alignment: REQ-04 jest obserwowany tylko pod podmienionym `LOCALAPPDATA` — tam leżą blokada i raporty biegu.
  - `[low]` `[reject]` intent-alignment: plan nie zapisuje czerwonego wyniku oceny — dotyczy pliku planu; Finalize go zapisuje.
  - `[low]` `[reject]` intent-alignment: `## Auto Run Result

Status: blocked
Blocking condition: patch verification failed

**Summary:** Nowa klasa `LiveRunPlanScriptTests` buduje plan żywego biegu z mapy repo przez `tools/live-run.ps1 -ShowPlan` i ocenia go tą samą funkcją co złe kopie mapy. DW-542 ma `status: done`. Praca jest zrobiona i scommitowana. Etap jest zablokowany, bo pełny bieg testów na końcowym kodzie nie był zielony.

**Files changed:**
- `tests/MediaStation.Core.Tests/LiveRunPlanScriptTests.cs` -- nowa klasa testów.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-542 zamknięty, nowy DW-NEW-backlog-55-1.
- ten plan.

**Review:** 21 znalezisk, żadne powyżej `low`. Poprawione (`patch`): komentarz klasy i linia `Update` DW-542. Odroczone ze znalezisk: nic. Odrzucone znaleziska i powody są w `## Review Triage Log`. Jedyna pozycja `deferred` to czerwony test z biegu 2.

**Follow-up review recommendation:** `false`. Poprawki: `high` 0, `medium` 0, `low` (tylko komentarz i dokument).

**Verification:** tabela w `## Verification`. Na `79b566ba` pełny bieg był zielony (6447 z 6447). `53b68934` zmienia względem niego tylko komentarz w kodzie testów. Na tym kodzie dwa pełne biegi były czerwone: bieg 2 (2 testy), bieg 3 (1 inny test). Testy klasy ticketu były zielone w obu edycjach (6 z 6). Pełna bramka: gate not run: lead queues it. Żywe punkty: `not-applicable`, powód `live checks off`.

**Residual risks:**
- Czerwone testy zależą od czasu i mają różne klasy. Dowód, że ticket ich nie powoduje, jest pośredni: zmiana po zielonym biegu to komentarz.
- Nowa klasa dodaje trochę obciążenia do biegu testów (6 procesów PowerShell).
- Linia `Update` DW-542 cytuje zielony bieg na `79b566ba`, nie na końcowym commicie.
