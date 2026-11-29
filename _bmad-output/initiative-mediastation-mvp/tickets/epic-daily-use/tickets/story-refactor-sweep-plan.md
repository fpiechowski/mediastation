---
title: 'Refactor sweep (14.9)'
type: refactor
ticket: '9'
created: '2026-11-29'
status: built
baseline_revision: '7f5fa1718d0ec6e245cbc345903d705e9008324c'
route: full
route_source: pinned
risk: low
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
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

Dev 14.9, 2026-11-29 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Baseline `7f5fa1718d0ec6e245cbc345903d705e9008324c`.

- `AudioRouterEngine.cs`: the removal loop moved from `MutedPids()` into the new private `ForgetAbsentPidsWithoutMuteRule()`; `Sweep()` calls it, then `MutedPids()` (inside the same `!result.Unavailable` branch, same order as before). `MutedPids()` is a pure read now. `UnmuteAll()` is unchanged: it calls only `MutedPids()` after `_absentMuted.Clear()`. Both methods have English doc comments. `MutedPids()` has exactly two callers (`Sweep()`, `UnmuteAll()`).
- `RollbackPolicy.cs`: four `public const string` with `/// <summary>` (`TaskRepointFailed`, `StartFailed`, `NewSupervisorExited`, `NewSupervisorTimeout`), same values; `IsTransientFailure` compares to them.
- `SupervisorRun.cs`: the four `new SwitchFailure(...)` use `RollbackPolicy.*`; doc comments unchanged.
- `deferred-work.md`: DW-40 and DW-392 have a new `owner:` and one `Update 2026-11-29 (auto), sweep 14.9` line each; `status` stays `open`. No other entry has `owner: epic-daily-use` with `status: open` (the other eight are `done`). CRLF kept; the diff is 6 lines.
- Decision (2026-11-29 (auto), Dev 14.9): the machine for the `Update` lines was identified in this session with the AGENTS.md command: MEDIASTATION, F7BSI, EliteMini Series (UM760), as the plan says.
- Decision (2026-11-29 (auto), Dev 14.9): review ran as `thorough` (the skill's default, no `none` in the brief): four lenses, one pass, no patch.

## Plan Change Log

## Review Triage Log

### 2026-11-29 — Review pass
- verdicts: 8 findings — high 0, medium 0, low 3, false 5, maybe-false 0
- findings:
  - `[false]` `[reject]` Blind Hunter 1: other `MutedPids()` callers lose the pruning — `MutedPids()` has two callers only (`Sweep()` and `UnmuteAll()` after `_absentMuted.Clear()`, `AudioRouterEngine.cs:170, 273`); `Sweep()` prunes in the same branch and order as before, and `UnmuteAll()` has nothing to prune.
  - `[false]` `[reject]` Blind Hunter 2: behavior change with no test — the order (forget, then journal update) is unchanged; `AudioRouterEngineTests.Journal.cs` (pid leaves the journal after unmute, forget, rootDies, dispose; stays while the rule is active) ran green in the one test run (exit 0, 5639 passed).
  - `[low]` `[reject]` Blind Hunter 3: only the four transient reasons became constants — the plan limits the scope to them; a grep of `src/` found no other producer or consumer of the four strings (`MoonlightHost.cs` `"startFailed"` is a different log field); other reasons (`ApplyVersionTarget`) already have constants. A wider change is a larger diff for no named harm.
  - `[false]` `[reject]` Blind Hunter 4: nothing pins the wire values — `RollbackPolicyTests.cs:147-150` and the `SupervisorRun*Tests` compare the literal strings, so a changed value fails them. `public const` follows the pattern of `RejectedVersions`, `SupervisorHandoff`, `ApplyVersionTarget` (plan Code Map).
  - `[false]` `[reject]` Blind Hunter 5: the `Update` line does not say which entry it belongs to — the line sits inside the `### DW-40` / `### DW-392` entry (the hunk header omits the title); the text names its sweep and the owner change as the plan prescribes.
  - `[low]` `[reject]` Blind Hunter 6: the `owner:` text differs from the bare slug of other entries — the plan sets this exact text; free text already exists in DW-392 (`epic-daily-use (odbiór UM760, potem Winston przy AD-17)`). A change would edit the plan's decision.
  - `[false]` `[reject]` Blind Hunter 7: the "ran on UM760" claim is not measured — it was measured in this session with the AGENTS.md command (MEDIASTATION, F7BSI, EliteMini Series), and the tests ran (exit 0).
  - `[low]` `[reject]` Intent Alignment: "new owner" read as a rewording of the owner (the acceptance step of the same epic), not a different epic — the plan decided it (Design Notes, 2026-11-29 (auto)); both entries wait for the real TV and the live handoff, which only the user's acceptance on UM760 gives. Descriptive, no harm named.
  - Edge Case Hunter: no findings. Verification Gap: no findings.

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

**Results (Dev 14.9, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series); the tree was `7f5fa1718d0ec6e245cbc345903d705e9008324c` plus the sweep diff; the sweep commit is in `git log`):**
- `dotnet build MediaStation.slnx` -- exit 0, 0 errors, 14 warnings, none in `AudioRouterEngine.cs`, `RollbackPolicy.cs` or `SupervisorRun.cs` (they are CS8602 in `OrchestratorLoopTests.cs` and other test files, not changed).
- `dotnet test --filter "Category!=Desktop"` (once, output to `%TEMP%\14.9-test.log`) -- exit 0; total 5639, passed 5639, failed 0, skipped 0, 1 m 36 s. No red test, so no DW-348 or DW-395 case.
- `git diff --stat 7f5fa1718d0ec6e245cbc345903d705e9008324c -- tests/` -- empty.
- `git grep -n` for the four quoted strings in `src/MediaStation.Core` -- four hits, all constants in `RollbackPolicy.cs:31-40`.
- `git diff --stat 7f5fa1718d0ec6e245cbc345903d705e9008324c -- _bmad-output/initiative-mediastation-mvp/deferred-work.md` -- 4 insertions, 2 deletions: 2 `owner:` lines, 2 `Update` lines.
- Open `owner: epic-daily-use` entries in the register after the change: none (DW-40 and DW-392 have a new owner and an `Update` of 2026-11-29; the other eight are `done`).

## Auto Run Result

Status: ready-for-dev. Ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), 2026-11-29. Blocking condition: none. Halt after planning (Plan 14.9); baza `e0d48e53a7d18f35e1e1ef1387b478fb275584e8` jest przodkiem HEAD.

### Dev 14.9 (2026-11-29)

Status: built. Ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Blocking condition: none.

- **Summary:** `AudioRouterEngine` removes absent pids in `ForgetAbsentPidsWithoutMuteRule()` and `MutedPids()` only reads. The four transient switch-failure reasons are constants in `RollbackPolicy`, used by `IsTransientFailure` and by `SupervisorRun`. DW-40 and DW-392 have a new owner and an `Update`; both stay `open`.
- **Files:** `src/MediaStation.App/Platform/Audio/AudioRouterEngine.cs` (split of removal and read), `src/MediaStation.Core/Supervise/RollbackPolicy.cs` (four constants), `src/MediaStation.Core/Supervise/SupervisorRun.cs` (four `SwitchFailure` call sites), `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (DW-40, DW-392), this plan.
- **Review (thorough, one pass, four lenses):** 8 findings: patches 0, deferred 0, rejected 8 (5 `false`, 3 `low`; reasons in `## Review Triage Log`). Edge Case Hunter and Verification Gap Reviewer reported none.
- **Follow-up review recommended:** `false` (no patched entry).
- **Verification:** see `## Verification`, "Results": build exit 0; tests exit 0 (5639/5639); no diff in `tests/`; the four literals only in `RollbackPolicy.cs`; the register diff is 6 lines.
- **Residual risks:** none known. The behavior is unchanged; DW-40 (real TV on HDMI) and DW-392 (breakaway hosts, AD-17) still need the user's acceptance on UM760.
- **Left outside the sweep (behavior changes or live checks; for the session that launched this):** DW-378 and DW-382 (14.4 `deferred`), the 14.13 `deferred` note (order wake-up then foreign window, no DW entry), the 14.11 `deferred` note (`SW_SHOWNOACTIVATE` on the kiosk window, late minimize), the 14.8 `deferred` note (unmute of a process without a session after the rule ends), the 14.7 `deferred` note (screen event series, already in the DW-40 `Update`), DW-391 and DW-394.
