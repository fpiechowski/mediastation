---
title: 'Refactor sweep (14.9)'
type: refactor
ticket: '9'
created: '2026-11-29'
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
context: []
warnings: [oversized]
deferred: []
---

<intent-contract>

## Intent

**Problem:** Przeglądy wpisów epiki zostawiły dwie uwagi o czytelności kodu bez zmiany zachowania: `AudioRouterEngine.MutedPids()` po nazwie tylko czyta, ale też usuwa wpisy z `_absentMuted` (Review 14.8), a powody porażki przełączenia (`taskRepointFailed`, `startFailed`, `newSupervisorExited`, `newSupervisorTimeout`) są napisami w dwóch miejscach: `SupervisorRun` je tworzy, `RollbackPolicy.IsTransientFailure` je porównuje (Review 14.2). Zmiana nazwy po jednej stronie po cichu zmieniłaby rollback. Rejestr ma dwa otwarte wpisy z `owner: epic-daily-use` (DW-40, DW-392), a Done when 8 epiki wymaga dla nich `done` albo `Update` z nowym właścicielem.

**Approach:** Rozdziel w `AudioRouterEngine` usuwanie wpisów od listy pidów. Daj powodom przejściowym stałe w `RollbackPolicy` i użyj ich w `SupervisorRun`. Pod DW-40 i DW-392 dopisz `Update` i zmień `owner`; oba zostają `open`, bo rozstrzyga je odbiór na UM760.

## Boundaries & Constraints

**Always:** Zachowanie bez zmian: te same wpisy logu, te same wartości `reason`, ten sam zapis dziennika (`audio-muted.json`), ta sama decyzja rollbacku. Testy bez zmiany asercji: napisy w testach zostają (sprawdzają wartość w logu). Kod i nowe komentarze po angielsku; istniejące komentarze po polsku w `AudioRouterEngine.cs` zostają (AGENTS.md: istniejącego tekstu się nie przepisuje). CRLF w `deferred-work.md` i w plikach `.cs`, które go mają.

**Never:** Zmiana zachowania (DW-378, DW-382, DW-391, DW-394 i uwagi z frontmatteru `deferred` planów 14.7, 14.8, 14.11, 14.13: to sprawy na żywo albo zmiany zachowania, idą pod `Open` handoffu). Zmiana nazw publicznych stałych `RejectedVersions` (uwaga 12 Review 14.4: sama kosmetyka, odrzucona). Tłumaczenie całych plików. Pliki poza Code Map. `hitl = true`, push, tagi. Zmiana `status` DW-40 i DW-392 na `done`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Skan przy pidzie bez sesji | `_absentMuted` ma pid, reguła korzenia już nie wycisza | wpis usunięty przed zapisem dziennika; dziennik bez tego pidu (jak dziś) | bez zmian |
| `UnmuteAll` bez sesji | `_assigned` pusty, `_absentMuted` niepusty | `_absentMuted` czyszczony, jeden zapis dziennika (jak dziś) | bez zmian |
| Porażka przełączenia | każdy z 4 powodów | `superviseHandoffFailed`/`superviseRollbackFailed` z tym samym napisem `reason`; `IsTransientFailure` = `true` | bez zmian |
| Inny powód | np. `noExe` | `IsTransientFailure` = `false` | bez zmian |

</intent-contract>

## Code Map

- `src/MediaStation.App/Platform/Audio/AudioRouterEngine.cs:162-190` -- `Sweep()` woła `_journal?.Update(MutedPids())`; `MutedPids()` (l. 179) najpierw usuwa z `_absentMuted` pidy, których korzeń nie ma reguły wyciszenia (`_rule.IsMuted(root) != true`), potem zwraca zbiór. Drugie wywołanie: `UnmuteAll()` l. 264, po `_absentMuted.Clear()`.
- `src/MediaStation.Core/Supervise/RollbackPolicy.cs:88-93` -- `IsTransientFailure` z czterema napisami. Ten plik ma już angielskie komentarze.
- `src/MediaStation.Core/Supervise/SupervisorRun.cs:956, 969, 1037, 1051` -- `new SwitchFailure("<reason>", ...)`; doc-komentarze l. 939-940 i 1022 wymieniają powody w `<c>`.
- Wzorzec stałych powodów: `public const string` w `RejectedVersions.cs:30-39`, `SupervisorHandoff.cs:28-29`, `ApplyVersionTarget.cs:23-28` (z `/// <summary>`).
- Testy, które pokrywają te ścieżki (bez zmian): `tests/MediaStation.Core.Tests/AudioRouterEngineTests.Journal.cs`, `RollbackPolicyTests.cs:147-150`, `SupervisorRunHandoffTests.cs`, `SupervisorRunProbationFileTests.cs`, `SupervisorRunTests.cs`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-40 (`### DW-40` ok. l. 404, `owner:` l. 412) i DW-392 (`### DW-392` ok. l. 4279, `owner:` l. 4285); plik CRLF. Wzorzec linii zmiany właściciela: `Update 2026-11-29 (auto), Sofia, ...: właściciel X (był: Y); ...` pod DW-40.
- Nie zmieniaj: `MoonlightHost.cs` (`"startFailed"` tam to inny wpis logu, inny powód).

## Tasks & Acceptance

**Execution:**
- [ ] `src/MediaStation.App/Platform/Audio/AudioRouterEngine.cs` -- wydziel pętlę usuwania z `MutedPids()` do metody o nazwie, która mówi o usuwaniu (np. `ForgetAbsentPidsWithoutMuteRule()`); `MutedPids()` zostaje bez skutków ubocznych; `Sweep()` woła najpierw usuwanie, potem `MutedPids()`; `UnmuteAll()` woła tylko `MutedPids()` (po `Clear()` usuwanie nic nie robi). Doc-komentarz po angielsku na każdej z dwóch metod -- nazwa mówi, co metoda robi (Review 14.8).
- [ ] `src/MediaStation.Core/Supervise/RollbackPolicy.cs` -- cztery `public const string` (`TaskRepointFailed`, `StartFailed`, `NewSupervisorExited`, `NewSupervisorTimeout`) z `/// <summary>`, te same wartości; `IsTransientFailure` porównuje ze stałymi -- jedno źródło napisu dla producenta i klasyfikacji (Review 14.2).
- [ ] `src/MediaStation.Core/Supervise/SupervisorRun.cs` -- cztery `new SwitchFailure(...)` biorą stałe `RollbackPolicy`; doc-komentarze l. 939-940 i 1022 zostają bez zmian (`<c>` podaje wartość w logu) -- bez zmiany logiki.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-40: `owner:` → `odbiór epic-daily-use na UM760 (fp-acceptance)`, nowa linia na końcu wpisu: `Update 2026-11-29 (auto), sweep 14.9, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): właściciel odbiór epic-daily-use na UM760 (fp-acceptance) (był: epic-daily-use); kod wpisu 14.7 jest w epice, zostaje prawdziwy TV na HDMI w odbiorze; status open.` (maszynę wpisz z komendy AGENTS.md, gdy wynik jest inny). DW-392: `owner:` → `odbiór epic-daily-use na UM760 (fp-acceptance), potem architecture (Winston) przy AD-17`, linia `Update` w tym samym układzie z `(był: epic-daily-use (odbiór UM760, potem Winston przy AD-17))` i powodem: sweep nie zmienia breakaway hostów, bo to zmiana zachowania; rozstrzyga odbiór, decyzję podejmuje AD-17. Tylko CRLF; `status` bez zmian -- Done when 8 epiki.

**Acceptance Criteria:**
- Given gałąź po zmianie, when uruchomisz `dotnet test --filter "Category!=Desktop"`, then kod wyjścia 0 (albo czerwone tylko znane flaki DW-348, DW-395, z nazwą testu w planie i porównaniem z `master`).
- Given diff od `baseline_revision`, when przejrzysz `git diff --stat <baseline> -- tests/`, then lista jest pusta (testy bez zmian, więc bez zmiany asercji).
- Given diff od `baseline_revision`, when uruchomisz `git grep -n "\"taskRepointFailed\"\|\"startFailed\"\|\"newSupervisorExited\"\|\"newSupervisorTimeout\"" -- src/MediaStation.Core`, then jedyne trafienia są w stałych `RollbackPolicy.cs`.
- Given `deferred-work.md` po zmianie, when uruchomisz `git diff --stat <baseline> -- _bmad-output/initiative-mediastation-mvp/deferred-work.md`, then diff ma kilka linii (2 zmienione `owner:`, 2 nowe `Update`), nie cały plik, a żaden wpis z `owner: epic-daily-use` nie zostaje bez `Update` z 2026-11-29 z nowym właścicielem.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

Kandydaci (2026-11-29 (auto), Plan 14.9, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): frontmatter `deferred` i `## Review Triage Log` 12 planów epiki oraz rejestr.
- W sweepie: `MutedPids` (Review 14.8, `[reject]` „nazwa myląca … refaktor to kosmetyka”) i napisy w `IsTransientFailure` (Review 14.2, `[reject]` „stałe wspólne dodałyby publiczną powierzchnię”: projekt ma już publiczne stałe powodów, więc koszt jest mały, a zysk to jedno źródło).
- Poza sweepem (zmiana zachowania albo sprawdzenie na żywo; `Open` handoffu): 14.4 `deferred` 1 = DW-378, 14.4 `deferred` 2 = DW-382 (oba mają wpisy z właścicielem poza epiką); 14.13 `deferred` (kolejność wybudzenie → obce okno, bez wpisu DW); 14.11 `deferred` (`SW_SHOWNOACTIVATE` na oknie kiosku, zaległa minimalizacja); 14.8 `deferred` (odciszenie procesu bez sesji po końcu reguły); 14.7 `deferred` (seria zdarzeń ekranu, już w `Update` DW-40). 14.2 `deferred` zamknęła łata Independent review 14.2.
- Odrzucone: stałe `RejectedVersions` (14.4 uwaga 12, kosmetyka nazw publicznego API, zmiana w testach), komentarze po polsku w `AudioRouterEngine` i `InputHub` (reguła języków AGENTS.md), `bool? kiosk` w `WindowCommandExecutor` (14.11, brak szkody).
- Decision (2026-11-29 (auto), Plan 14.9): plik planu to ścieżka z `tickets.py find` (`story-refactor-sweep-plan.md`), konwencja `<typ>-<slug>-plan.md` innych planów epiki; brief podał `14.9-plan.md`.
- Decision (2026-11-29 (auto), Plan 14.9): DW-40 i DW-392 dostają `Update` i nowego właściciela, nie `done`: oba czekają na prawdziwy TV i żywy handoff w odbiorze na UM760.

## Verification

Maszyna planu: UM760 (MEDIASTATION, F7BSI, EliteMini Series).

**Commands:**
- `dotnet build MediaStation.slnx` -- expected: exit 0, bez nowych ostrzeżeń w zmienionych plikach.
- `dotnet test --filter "Category!=Desktop" *> <plik>.log` (raz, po ostatniej zmianie kodu) -- expected: exit 0; zapis komendy, kodu wyjścia, commitu i nazwy każdego czerwonego testu (znane flaki DW-348, DW-395).
- `git diff --stat <baseline_revision> -- tests/` -- expected: pusto.
- `git diff --stat <baseline_revision> -- _bmad-output/initiative-mediastation-mvp/deferred-work.md` -- expected: kilka linii, nie cały plik (CRLF).

**Live (not-applicable: live checks off):**
- Brak żywych punktów: sweep nie zmienia zachowania. DW-40 i DW-392 sprawdza odbiór epiki na UM760.

## Auto Run Result

Status: ready-for-dev. Ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), 2026-11-29. Blocking condition: none. Halt after planning (Plan 14.9); baza `e0d48e53a7d18f35e1e1ef1387b478fb275584e8` jest przodkiem HEAD.
