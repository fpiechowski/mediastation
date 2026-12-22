---
title: 'backlog-44: test ForeignDocument_without_hello_close_from_the_menu czeka na stan hosta, nie na czas'
type: bugfix
ticket: 44
created: '2026-12-22'
status: done
baseline_revision: '3a52969e3f40ae99ac98534a05006a9ba992ea06'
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
      DW-541: four BrowserHostTests.DocumentReload tests move the clock to the 30 s deadline after Page.reload is only sent, not answered, so one of them can fail with reloadFailed instead of helloTimeout.
    evidence: |-
      ReconnectAndReload waits only for Page.reload in Methods() (DocumentReload.cs:74); the test at :870 asserts helloTimeout at :889 after Time.Advance at :883. Same race as DW-520 for Page.navigate. Outside the file scope of the brief (only ForeignDocument.cs and Support.cs change).
    location: >-
      tests/MediaStation.Core.Tests/BrowserHostTests.DocumentReload.cs:870-889, :828, :924, :962
    severity: medium
---

<intent-contract>

## Intent

**Traces:** BUG-01, BUG-02, BUG-03, BUG-04, BUG-05, BUG-06, BUG-07

**Problem:** Test `BrowserHostTests.ForeignDocument_without_hello_close_from_the_menu_logs_the_dropped_prepare_close_as_info` czasem pada w pełnej bramce z `Actual: navigateFailed` (DW-520). Test czeka tylko, aż `Page.navigate` jest w `Sent`, i od razu przesuwa sztuczny zegar o 30 s. Gdy pętla odbioru hosta nie obsłużyła jeszcze odpowiedzi na `Page.navigate`, termin anuluje wysyłkę, a host daje `pageNavigateFailed {reason: navigateTimeout}` i `cdpLost {reason: navigateFailed}` zamiast `helloTimeout`.

**Approach:** Test czeka na wpis hosta `pageNavigated` (odpowiedź obsłużona) przed przesunięciem zegara. `FakeTransport` dostaje opóźnienie odpowiedzi na jedną metodę w czasie rzeczywistym, a test zawsze biegnie z opóźnioną odpowiedzią na `Page.navigate`: stara logika czekania pada wtedy w każdym biegu, nowa przechodzi.

## Boundaries & Constraints

**Always:**
- Diff zmienia tylko `tests/MediaStation.Core.Tests/BrowserHostTests.ForeignDocument.cs`, `tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs`, `_bmad-output/initiative-mediastation-mvp/deferred-work.md` i ten plan (brief Ticket Leada).
- Test czeka na stan hosta (wpis logu), nie na czas ścienny: brak `Task.Delay` jako bariery przed przesunięciem zegara.
- Test nie dostaje cechy `Category=Desktop` (Notes ticketu).
- Testy .NET: zawsze `--filter "Category!=Desktop"` (także w pętlach: filtr ticketu ma już `Category!=Desktop`).
- Pliki testów mają końce linii CRLF; `deferred-work.md` ma LF. Edycja zachowuje końce linii; po każdej edycji `git diff --stat` pokazuje tylko twoje linie (AGENTS.md, „Known pitfalls”).
- Nowy wpis DW ma placeholder `DW-NEW-backlog-44-<k>`; DW-520 zachowuje numer.

**Never:**
- Żadnej zmiany w `src/` (BUG-03). Prawdziwy błąd BrowserHost idzie pod `Open` handoffu jako nowy ticket.
- Żadnej zmiany w `tests/MediaStation.Core.Tests/BrowserHostTests.DocumentReload.cs` ani w innych plikach testów: podobne testy poza dwoma plikami idą do nowego wpisu DW (BUG-04).
- Żadnych plików innych buildów: `tools/live-run*` (backlog-39), `tools/coverage-map.json` (backlog-40), `tools/*.ps1` checki (backlog-42).
- Bez aplikacji, bez Edge z oknem, bez żywych checków, bez konta Netflix, bez testów `Category=Desktop`.
- Bez zmiany terminu hosta ani wartości 30 s w teście.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| BUG-01 | Odpowiedź na `Page.navigate` przychodzi szybko | domyślny `FakeTransport` | test czeka na `pageNavigated`, przesuwa zegar o 30 s, `cdpLost` ma `reason: helloTimeout`; test zielony | brak |
| BUG-01 | Odpowiedź na `Page.navigate` przychodzi z opóźnieniem (jak pod obciążeniem) | opóźnienie odpowiedzi `Page.navigate` w `FakeTransport` | test czeka na `pageNavigated` dłużej, potem ten sam wynik `helloTimeout`; test zielony | `Eventually` pada po swoim limicie, gdy `pageNavigated` nie przyjdzie wcale |
| BUG-02 | Stara logika czekania z opóźnioną odpowiedzią | linia `WaitLog("pageNavigated")` usunięta na chwilę, opóźnienie włączone | test pada na asercji `Assert.Equal("helloTimeout", ...)` z `Actual: navigateFailed` | dowód tylko w planie; zmiana cofnięta przed commitem |
| BUG-04 | Test rodzeństwo w tym samym pliku | `ForeignDocument_without_hello_fails_the_tile_and_restart_from_the_menu_opens_the_app_again` | ten sam wzorzec czekania; poprawiony tak samo w tym tickecie | brak |

</intent-contract>

## Code Map

- `tests/MediaStation.Core.Tests/BrowserHostTests.ForeignDocument.cs:254-287` -- test docelowy. Linia 264: `await Eventually(() => Navigations(h.Transport).Length == 1);` (tylko wysłanie), linia 268: `h.Time.Advance(navigateAt.AddSeconds(30) - ...)`, linia 271: asercja `helloTimeout`, która pada z `navigateFailed`.
- `tests/MediaStation.Core.Tests/BrowserHostTests.ForeignDocument.cs:213-247` -- test rodzeństwo z tym samym wzorcem (linie 227 i 232). Dziś nie sprawdza powodu `cdpLost`, więc przechodzi w obu wynikach wyścigu.
- `tests/MediaStation.Core.Tests/BrowserHostTests.ForeignDocument.cs:136-163` -- wzór poprawnego czekania: `await h.WaitLog(failure == "none" ? "pageNavigated" : "pageNavigateFailed")` przed `AssertLostExactlyAtTheDeadline`. Do powtórzenia.
- `tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs:517-679` -- `FakeTransport`. `SendAsync` (:583-623) zapisuje żądanie w `Sent`, potem od razu `Push` odpowiedzi do kanału; `HoldMethod` (:529) wstrzymuje odpowiedź do `ReleaseHeld`. Tu dochodzi opóźnienie odpowiedzi jednej metody w czasie rzeczywistym.
- `tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs:235-239` -- `Harness.WaitLog(msg)`; czeka przez `Eventually` (`BrowserHostTests.cs:165`, `TestWait.UntilAsync`, poll 10 ms).
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Document.cs:92-129, 150-209` -- tylko do odczytu. `SendAndAwaitHelloAsync` uzbraja termin `_cdpReconnectTimeout` na zegarze `_time` przed wysłaniem; anulowanie przed odpowiedzią daje `sendTimedOut`, wpis `pageNavigateFailed {reason: navigateTimeout}` i `cdpLost {reason: navigateFailed}`. To jest potwierdzona przyczyna; zachowanie hosta jest zgodne z DW-203, więc nie ma błędu w `src/`.
- `tests/MediaStation.Core.Tests/BrowserHostTests.DocumentReload.cs:870-889` -- tylko do odczytu, poza zakresem plików. `Document_reload_without_hello_then_j4_restart_drops_prepare_close_with_no_channel_as_info` ma ten sam wyścig dla `Page.reload` (`ReconnectAndReload` czeka tylko na `Page.reload` w `Methods()`, :74; asercja `helloTimeout` :889). Do nowego wpisu DW.
- `tests/MediaStation.Core.Tests/BrowserHostTests.DocumentReload.cs:828, 924, 962` -- tylko do odczytu. Ten sam wzorzec, ale testy sprawdzają tylko fakt `CdpLost` i stan `Failed`, więc przechodzą w obu wynikach. Do tego samego wpisu DW.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:5544-5555` -- DW-520 (do zamknięcia). Nowy wpis idzie na koniec pliku.

## Tasks & Acceptance

**Execution:**
- [x] `_bmad-output/backlog/bug-test-browserhosttests-foreigndocument-without-hello-close-fr-plan.md` (pomiar przed zmianą, `## Implementation Notes`) -- na niezmienionym kodzie, po jednym `dotnet build`, pętla 20 biegów lokalnie i 20 pod obciążeniem CPU (komendy w `## Verification`); zapisz liczbę zielonych i czerwonych biegów -- ticket każe potwierdzić hipotezę pomiarem przed zmianą; wynik bazowy daje porównanie.
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs` -- dodaj w `FakeTransport` opóźnienie odpowiedzi na jedną metodę w czasie rzeczywistym (np. pole `DelayMethod` i czas opóźnienia, domyślnie 200 ms): `SendAsync` zapisuje żądanie w `Sent` jak teraz, a odpowiedź wysyła przez `Push` dopiero po opóźnieniu (bez blokowania `SendAsync`). Dokumentuj pole jednym zdaniem `<summary>` po angielsku -- symuluje wolną pętlę odbioru pod obciążeniem bez sztucznego zegara.
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests.ForeignDocument.cs` (test docelowy, :254) -- włącz opóźnienie dla `Page.navigate` przed `h.Host.Probe(probe)`; po `Eventually(... Navigations ... == 1)` dodaj `await h.WaitLog("pageNavigated");` przed `navigateAt` i przesunięciem zegara; zostaw `navigateAt` z chwili wysłania (zegar nie biegnie w czasie oczekiwania). Uzupełnij komentarz `<summary>` jednym zdaniem o czekaniu na stan hosta (backlog-44, DW-520) -- BUG-01.
- [x] `_bmad-output/backlog/bug-test-browserhosttests-foreigndocument-without-hello-close-fr-plan.md` (dowód na starej logice, `## Implementation Notes`) -- tymczasowo usuń samą linię `await h.WaitLog("pageNavigated");` z testu docelowego (opóźnienie zostaje), `dotnet build`, jeden bieg testu: oczekiwany czerwony na asercji `helloTimeout` z `Actual: navigateFailed`. Zapisz komendę, exit code i komunikat w `## Implementation Notes`, potem przywróć linię (`git diff` pokazuje ją z powrotem) -- BUG-02.
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests.ForeignDocument.cs` (test rodzeństwo, :213) -- ta sama zmiana: opóźnienie `Page.navigate` i `await h.WaitLog("pageNavigated");` przed `navigateAt`; dodaj asercję `Assert.Equal("helloTimeout", Assert.Single(Entries(h, "cdpLost")).Data!["reason"]);` po `Assert.Equal(new CdpLost(AppId), h.Posted[1]);` -- BUG-04, decyzja w Design Notes.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- dodaj na końcu pliku wpis `### DW-541: ...` dla czterech testów `BrowserHostTests.DocumentReload` z tym samym wzorcem (pola jak w innych wpisach: `origin`, `location`, `source_spec` = ten plan, `severity: medium`, `evidence`, `reason`, `owner: backlog`, `status: open`); dodaj ten placeholder do frontmatter `deferred` planu -- BUG-04.
- [x] `_bmad-output/backlog/bug-test-browserhosttests-foreigndocument-without-hello-close-fr-plan.md` (pomiar po zmianie, `## Implementation Notes`) -- `dotnet build` raz, pętla 20 biegów lokalnie i 20 pod obciążeniem CPU dla testu docelowego oraz 20 biegów lokalnie dla testu rodzeństwa; wszystkie zielone -- BUG-01.
- [x] `_bmad-output/backlog/bug-test-browserhosttests-foreigndocument-without-hello-close-fr-plan.md` (pełny test, `## Implementation Notes`) -- pełny `dotnet test --filter "Category!=Desktop"` raz; zapisz `passed/failed` i każdy czerwony test -- BUG-05 (pre-check).
- [x] `_bmad-output/backlog/bug-test-browserhosttests-foreigndocument-without-hello-close-fr-plan.md` (bramka, `## Auto Run Result`) -- bramka `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-44` raz, w tle, limit co najmniej 45 min; `GATE PASS` -- BUG-05.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (DW-520, :5552) -- zmień `status: open` na `status: done 2026-12-22` i dodaj linię `Update <data> (auto), Dev (backlog-44), ran on <maszyna>: ...` z potwierdzoną przyczyną (wyścig terminu `SendAndAwaitHelloAsync` z obsługą odpowiedzi `Page.navigate`), poprawką, wynikiem pętli, dowodem BUG-02 i odnośnikiem do `_bmad-output/backlog/bug-test-browserhosttests-foreigndocument-without-hello-close-fr.md` (backlog-44, MED-157) -- BUG-06.
- [x] `_bmad-output/backlog/bug-test-browserhosttests-foreigndocument-without-hello-close-fr-plan.md` (kontrola BUG-03, `## Implementation Notes`) -- `git diff --stat 3a52969e3f40ae99ac98534a05006a9ba992ea06 -- src` daje pusty wynik; zapisz go -- BUG-03.

**Acceptance Criteria:**
- BUG-01: WHEN test docelowy biegnie 20 razy lokalnie i 20 razy pod obciążeniem CPU po jednym `dotnet build`, the system shall dać 40 zielonych biegów.
- BUG-01: WHEN test docelowy przesuwa sztuczny zegar do terminu, the test shall już mieć wpis hosta `pageNavigated` w logu (czeka na stan hosta, nie na czas ścienny).
- BUG-02: WHEN test docelowy biegnie bez czekania na `pageNavigated` z opóźnioną odpowiedzią `Page.navigate`, the test shall paść na asercji powodu `cdpLost` z `Actual: navigateFailed`, a plan zapisuje komendę i komunikat.
- BUG-03: WHEN diff ticketu względem `baseline_revision` jest przeglądany, the diff shall nie zmieniać plików w `src/`.
- BUG-04: WHEN plan jest gotowy, the plan shall wymieniać każdy test `BrowserHostTests` z tym samym wzorcem z decyzją: poprawiony w tym tickecie albo `DW-541`.
- BUG-05: WHEN `tools/run-gates.ps1 -Ref backlog-44` biegnie raz na gałęzi ticketu, the gate shall dać `GATE PASS`.
- BUG-06: WHEN ticket się kończy, the DW-520 entry shall mieć `status: done` z datą, odnośnik do backlog-44 i potwierdzoną przyczynę.
- BUG-07: WHEN pomiar przed zmianą daje 40 zielonych biegów, the plan shall nadal stosować BUG-01 do BUG-04, bo przyczyna jest potwierdzona w kodzie i dowodem BUG-02 (BUG-07 nie zastępuje poprawki).

## Implementation Notes

Dev, 2026-12-22, ran on ALDER (`B760 Pro RS/D4`, Windows 11 Home; `powershell -NoProfile -Command ...` gave `ALDER` / `B760 Pro RS/D4`). Base `3a52969e3f40ae99ac98534a05006a9ba992ea06` is an ancestor of HEAD (`git merge-base --is-ancestor`, exit 0). Code commit: `9d0ccf7d`.

**Changes (all in the file scope of the brief).**
- `tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs`: `FakeTransport` gets `DelayMethod` and `ReplyDelay` (200 ms, real time). `SendAsync` writes the request to `Sent` as before and pushes the reply of `DelayMethod` after `ReplyDelay`, with no block of `SendAsync`.
- `tests/MediaStation.Core.Tests/BrowserHostTests.ForeignDocument.cs`: the target test and its sibling set `h.Transport.DelayMethod = "Page.navigate"` before `h.Host.Probe(probe)` and wait for `await h.WaitLog("pageNavigated");` before `navigateAt` and the clock move (BUG-01, BUG-04). The sibling also asserts `Assert.Equal("helloTimeout", Assert.Single(Entries(h, "cdpLost")).Data!["reason"]);`. The target test's `<summary>` gets a sentence about the wait on host state.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: new entry `DW-541` (four `BrowserHostTests.DocumentReload` tests, BUG-04). DW-520 is closed in a later commit of this run.
- Line endings: the two test files keep CRLF in the working copy, `deferred-work.md` and this plan keep LF; `git diff --stat` shows only the lines of this ticket.

**Decisions (auto, 2026-12-22).**
- The baseline loop under CPU load runs on a copy of the test binaries built before any edit (`%TEMP%\b44\base-bin`, `MediaStation.Core.Tests.dll` SHA-256 `8321a528de45485c0d1849882ca58d5c7b45edc6718948ddecce34f13fb22ae5`, same as the file in `bin/Debug/net10.0` before the edit), run with the xUnit v3 exe (`MediaStation.Core.Tests.exe -method <test> -notrait Category=Desktop`). Reason: the gate mutex was held by the gates of other builds (7.3-review-2, backlog-40, backlog-39, 7.6-merge) for over 30 min, so the load run waited; a copy lets the fix be built meanwhile, and one hold of the mutex covers the baseline load loop and the fixed load loop. `dotnet test` cannot run the copy (the VSTest `testhost.dll` is not in the folder).
- The fixed loops use the plan's own command (`dotnet test ... --no-build --filter ...`).

**Measurement before the change (BUG-07 pre-check).** One `dotnet build tests/MediaStation.Core.Tests` (exit 0) on unchanged code at `5af6bbd5`, then:
- local, 20 runs of the target test (`%TEMP%\b44\base-local.log`): 20 × exit 0, 0 red.
- under CPU load, 20 runs (20 `pwsh` processes with `while ($true) { }` on 20 logical cores, started under the gate mutex `Local\MediaStation.Gate`, taken 11:36:56, load stopped 11:39:15; baseline binaries, xUnit v3 exe runner; `%TEMP%\b44\loadall.log`): 20 × exit 0, 0 red. The baseline did not fail in 40 runs, so the race is rare; per BUG-07 this does not replace the fix, whose cause is shown by the code and by the BUG-02 proof.

**Proof on the old logic (BUG-02).** The line `await h.WaitLog("pageNavigated");` was removed from the target test for one build and one run, the delay stayed on. `dotnet test tests/MediaStation.Core.Tests --no-build --filter "Category!=Desktop&FullyQualifiedName~ForeignDocument_without_hello_close_from_the_menu"` gave exit 2 (the runner of this repo returns 2 for failed tests, not 1), `failed ... ForeignDocument_without_hello_close_from_the_menu_logs_the_dropped_prepare_close_as_info (127ms)`, `Assert.Equal() Failure: Values differ`, `Expected: helloTimeout`, `Actual:   navigateFailed`, at `BrowserHostTests.ForeignDocument.cs:277` (the `cdpLost` reason assertion, `:278` with the line back). Log: `%TEMP%\b44\bug02.log`. The line was put back (the file was restored from a copy, `git diff` shows the line again) and the project was built again.

**Measurement after the change (BUG-01).** One `dotnet build tests/MediaStation.Core.Tests` (exit 0) at the code of `9d0ccf7d`, then:
- local, 20 runs of the target test (`%TEMP%\b44\fix-local.log`): 20 × exit 0, `succeeded: 1` per run.
- local, 20 runs of the sibling test `ForeignDocument_without_hello_fails_the_tile` (`%TEMP%\b44\fix-sibling.log`): 20 × exit 0.
- under CPU load, 20 runs of the target test (same load and mutex hold as above, `dotnet test ... --no-build`; `%TEMP%\b44\loadall.log`, tag `fix-load`): 20 × exit 0, 0 red. The binaries of these runs were built at `9d0ccf7d`; the later commit `add78087` adds only two comments (review patch), and one more build plus one run of each test after it gave exit 0 (`succeeded: 1` each).

**Full test run (BUG-05 pre-check).** `dotnet test --filter "Category!=Desktop"` once, exit 0, `total: 6441, failed: 0, succeeded: 6441, skipped: 0` (`C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\backlog-44-dev-test-1.log`). No red test.

**Similar tests (BUG-04).** The table in Design Notes is the list: two tests of `ForeignDocument.cs` are corrected here (target and sibling); four tests of `DocumentReload.cs` go to `DW-541` (outside the file scope of the brief). No other `BrowserHostTests` test has the pattern: the other callers of `AssertLostExactlyAtTheDeadline` wait for the reply entry first, and the `HoldMethod` tests wait for the deadline on purpose.

**BUG-03 check.** `git diff --stat 3a52969e3f40ae99ac98534a05006a9ba992ea06 -- src` at `add78087`: empty output (no change in `src/`).

**Gate self-tests.** `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest`: exit 0, `SELFTEST PASS (55 cases)` (299 s). `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest`: `SELFTEST PASS (55 cases)` (logs `%TEMP%\b44\selftest-ps5.log`, `selftest-pwsh.log`). Both at `add78087`.

**Gate on hold by order (not could-not-run by fault).** The gate `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-44` was started three times (11:39, 12:09, 12:29) and each time only waited on the gate mutex behind the gates of other builds; no step ran. The Ticket Lead and the Backlog Lead stopped them and ordered: no gate until the Ticket Lead sends "gates frei" (about 13:00 or later). So the gate is on hold by order. It did not run, so BUG-05 is open and this plan has no gate result; the last full test run (6441 passed, 0 failed, `backlog-44-dev-test-1.log`) is the pre-check. No gate process of this session is left (checked 2026-12-22 after the order).

**Review (step 4).** See `## Review Triage Log`: 20 findings, 2 patches applied (comment at the two `DelayMethod` sites; wording of the `:962` line of `DW-541`), `DW-541` kept as the one deferred group, 16 rejected with their reasons.

**DW-520.** An `Update` line with the cause, the fix and the evidence is added. `status` stays `open` until `GATE PASS`: the Ticket Lead then sets `status: done 2026-12-22` (BUG-06).

## Plan Change Log

## Review Triage Log

### 2026-12-22 — Review pass
- verdicts: 20 findings — high 0, medium 2, low 4, false 14, maybe-false 0
- findings:
  - Blind Hunter 1. `[false]` `[reject]` delayed `Push` has no cancellation and can reach "a later test's state" — `Push` is `_incoming.Writer.TryWrite`; after `Close` or `Dispose` it returns false and does not throw; the channel belongs to one `FakeTransport` of one `Harness`, so nothing is shared with a later test. Both tests wait for `pageNavigated`, so the reply is already pushed when they end.
  - Blind Hunter 2. `[false]` `[reject]` `ReplyDelay` is not `volatile`; a loaded machine can exceed 200 ms — no test writes `ReplyDelay`, and the tests wait on the host entry, not on the 200 ms, so a longer delay only makes the wait longer.
  - Blind Hunter 3. `[false]` `[reject]` `Data!["reason"]` gives a poor failure message; the sibling has no reason check — the same `Data!` form is the existing line of the target test; the diff adds the reason check to the sibling, so both tests have it.
  - Blind Hunter 4. `[low]` `[patch]` the pair `DelayMethod` + `WaitLog("pageNavigated")` can be taken for redundant at the sibling site — a reader who removes `DelayMethod` gets the racy form back, which passes in a normal run. Patched: a one-line comment at both `DelayMethod` sites (`BrowserHostTests.ForeignDocument.cs`, target and sibling).
  - Blind Hunter 5. `[false]` `[reject]` placeholder id, brittle line numbers and severity of `DW-541` — the placeholder is required by the brief (the Ticket Lead assigns the number); the entry names each test by method name beside the line; the `reason` line says why the entry is not fixed here (outside the two files of the scope).
  - Blind Hunter 6. `[false]` `[reject]` no proof that the race was reproduced; no test of the hook; other `Page.navigate` tests not searched — BUG-02 is recorded in `## Implementation Notes` (exit 2, `Expected: helloTimeout`, `Actual: navigateFailed`); the hook is used by the two tests and is proved by that run; every other `AssertLostExactlyAtTheDeadline` call and `Advance` site was read (Implementation Notes, "Similar tests").
  - Edge Case Hunter 1. `[false]` `[reject]` reply pushed after `Dispose` is dropped without a signal — same as Blind Hunter 1: `TryWrite` after `Close` returns false, and a dropped reply of a disposed transport is the wanted result.
  - Edge Case Hunter 2. `[low]` `[reject]` `DelayMethod` and `HoldMethod` can name one method and `HoldMethod` wins — no test sets both; the guard (`Debug.Assert`) is more code than the harm (a test that sets both sees the hold, which is what it asked for first).
  - Edge Case Hunter 3. `[medium]` `[defer]` the plan frontmatter `deferred` list lacks the placeholder of `DW-541` — real deviation from the plan task and from the build rule (each `medium` DW entry has a `deferred` item). Fixed in the plan frontmatter in this pass; the class is "plan record", not code, so the finding is carried by the `deferred` item (`DW-541`) and is closed by it.
  - Edge Case Hunter 4. `[low]` `[patch]` the DW entry says three `DocumentReload` tests check `CdpLost` and `Failed`; `:962` does not check `Failed` — verified (`DocumentReload.cs:962-980` asserts only `CdpLost`). Patched: the entry says `:828` and `:924` check `Failed` and `:962` does not.
  - Edge Case Hunter 5. `[false]` `[reject]` the plan notes still say `(pending)` for the load loops, BUG-03 and DW-520 is open — these are tasks that run after the review (load runs wait for the gate mutex; DW-520 closes with the gate result); not a defect of the diff.
  - Verification Gap, other 1. `[medium]` `[defer]` `DocumentReload.cs:870-889` has the same race and stays unfixed — pre-existing, not caused by this change, outside the file scope; already recorded as `DW-541` and in the plan `deferred` list (same row as Edge Case Hunter 3).
  - Verification Gap, other 2. `[false]` `[reject]` `DW-541` is a placeholder id — required by the brief.
  - Verification Gap, other 3. `[false]` `[reject]` DW-520 is not closed in the reviewed diff — the closing is task 9 of the plan, written after the gate result.
  - Verification Gap, other 4. `[false]` `[reject]` BUG-01, BUG-02 and BUG-05 cannot be read from the diff — they are evidence, held in `## Implementation Notes` and `## Auto Run Result`, not in source.
  - Verification Gap, other 5. `[false]` `[reject]` stray task after a short test — same as Blind Hunter 1; both users wait for `pageNavigated`.
  - Intent Alignment 1. `[false]` `[reject]` the permanent 200 ms delay means the fast-path ordering is not exercised by the two tests — the fast path is exercised by `ForeignDocument_without_hello_is_one_cdp_lost_exactly_at_the_deadline_from_the_navigation("none")` and other tests with no delay; the plan decided the permanent delay on purpose (Design Notes).
  - Intent Alignment 2. `[low]` `[reject]` the fix is per test, not at the helper level of DW-485 (`TestWait.AdvanceUntil`) — no `BrowserHostTests` test uses `AdvanceUntil` (Design Notes); a helper-level change is a larger scope than the brief allows and is not needed for this test.
  - Intent Alignment 3. `[false]` `[reject]` similar tests are listed in a DW entry, not fixed — BUG-04 allows the DW entry; the brief limits the files.
  - Intent Alignment 4. `[false]` `[reject]` `WaitLog` and `Eventually` have a wall-time limit — the limit only fails a test whose host never answers; the order of events is what the test waits on.
- Routes: patch 2 (rows Blind Hunter 4, Edge Case Hunter 4; both applied, see above), defer 2 rows of 1 group (Edge Case Hunter 3, Verification Gap other 1; `DW-541`), reject 16.

## Design Notes

**Przyczyna (potwierdzona czytaniem kodu, 2026-12-22, plan, ran on ALDER).** `SendAndAwaitHelloAsync` uzbraja termin 30 s na zegarze testu przed `Page.navigate`. `FakeTransport.SendAsync` zapisuje żądanie w `Sent` przed `Push` odpowiedzi, a pętla odbioru hosta czyta kanał asynchronicznie. Test widzi żądanie w `Sent` i od razu przesuwa zegar. Gdy wątek odbioru jeszcze nie obsłużył odpowiedzi (obciążenie pełnej bramki), anulowany token kończy wysyłkę jako `sendTimedOut`, więc `cdpLost` ma `reason: navigateFailed`. Host działa zgodnie z DW-203: brak błędu w `src/`. DW-149 (`Smoke`) jest już poprawiony (czekanie na fakty w `Smoke.cs:289`) i nie ma związku z tą ścieżką. DW-485 (`TestWait.AdvanceUntil`) nie dotyczy: żaden test `BrowserHostTests` go nie używa.

**Opóźnienie w `FakeTransport` zostaje na stałe w teście (2026-12-22 (auto)).** Opóźniona odpowiedź (czas rzeczywisty, nie sztuczny zegar) daje w każdym biegu wolną ścieżkę, którą bramka trafia tylko czasem. Stara logika czekania pada wtedy deterministycznie (BUG-02), a nowa przechodzi. Koszt to około 200 ms na test. Alternatywa `HoldMethod` + `ReleaseHeld` nie pasuje: test musiałby sam zwolnić odpowiedź, więc nie sprawdza czekania na stan hosta.

```csharp
// Support.cs, FakeTransport.SendAsync (szkic, nie kod do skopiowania):
else if (method == DelayMethod)
{
    _ = Task.Delay(ReplyDelay).ContinueWith(_ => Push(response), TaskScheduler.Default);
}
```

**Test rodzeństwo poprawiony w tym tickecie (2026-12-22 (auto)).** `ForeignDocument_without_hello_fails_the_tile_and_restart_from_the_menu_opens_the_app_again` (:213) jest w tym samym pliku i ma ten sam wzorzec. Dziś nie pada, bo nie sprawdza powodu `cdpLost`, ale sprawdza zły scenariusz (nazwa mówi „without hello”, a pod obciążeniem biegnie ścieżka `navigateFailed`). Jedna linia czekania i jedna asercja powodu czynią go uczciwym.

**Podobne testy poza zakresem plików idą do DW-541 (2026-12-22 (auto)).** Brief ogranicza diff do dwóch plików testów, więc `BrowserHostTests.DocumentReload.cs` zostaje bez zmian. Lista (BUG-04):

| Test | Miejsce | Może paść? | Decyzja |
|---|---|---|---|
| `ForeignDocument_without_hello_close_from_the_menu_logs_the_dropped_prepare_close_as_info` | ForeignDocument.cs:254 | tak (:271) | poprawiony tu |
| `ForeignDocument_without_hello_fails_the_tile_and_restart_from_the_menu_opens_the_app_again` | ForeignDocument.cs:213 | nie (brak asercji powodu) | poprawiony tu |
| `Document_reload_without_hello_then_j4_restart_drops_prepare_close_with_no_channel_as_info` | DocumentReload.cs:870 | tak (:889, `reloadFailed`) | DW-541 |
| `Document_reload_without_hello_fails_the_tile_and_j4_restores_the_app` | DocumentReload.cs:828 | nie | DW-541 |
| `Document_cdp_lost_of_an_adopted_session_restarts_through_j4_without_reuse` | DocumentReload.cs:924 | nie | DW-541 |
| `Document_cdp_lost_of_an_adopted_session_leaves_no_channel_for_a_reusing_start` | DocumentReload.cs:962 | nie | DW-541 |

Poprawka dla `DocumentReload`: `await h.WaitLog("pageReloaded")` (albo licznik wpisów `pageReloaded`) przed przesunięciem zegara. Testy z celowo wstrzymaną odpowiedzią (`HoldMethod`) oczekują terminu i nie mają tego wzorca. Wszystkie inne wywołania `AssertLostExactlyAtTheDeadline` czekają najpierw na wpis odpowiedzi.

**Obciążenie CPU.** ALDER ma 20 rdzeni logicznych: N = 20 procesów `pwsh -NoProfile -Command "while ($true) { }"`, uruchomionych przed pętlą i zatrzymanych po niej (zapisz ich PID i zatrzymaj tylko je).

## Verification

Maszyna planu: ALDER (`B760 Pro RS/D4`, Windows 11 Home). Dev sprawdza maszynę od nowa i zapisuje ją tutaj. Każdą komendę zapisz z exit code i commitem; pełne biegi testów piszą log w ścieżce z briefu stage'u.

**Commands:**
- `dotnet build tests/MediaStation.Core.Tests` -- expected: exit 0 (raz przed każdą serią pętli).
- `1..20 | ForEach-Object { dotnet test tests/MediaStation.Core.Tests --no-build --filter "Category!=Desktop&FullyQualifiedName~ForeignDocument_without_hello_close_from_the_menu"; $LASTEXITCODE }` -- expected: przed zmianą wynik bazowy (zapisany); po zmianie 20 × exit 0, 1 passed.
- Ta sama pętla pod obciążeniem: `$load = 1..20 | ForEach-Object { Start-Process pwsh -ArgumentList '-NoProfile','-Command','while ($true) { }' -PassThru -WindowStyle Hidden }`, pętla, potem `$load | Stop-Process -Force` -- expected: po zmianie 20 × exit 0.
- `1..20 | ForEach-Object { dotnet test tests/MediaStation.Core.Tests --no-build --filter "Category!=Desktop&FullyQualifiedName~ForeignDocument_without_hello_fails_the_tile"; $LASTEXITCODE }` -- expected: po zmianie 20 × exit 0.
- Dowód BUG-02 (stara logika, opóźnienie włączone): `dotnet build tests/MediaStation.Core.Tests` i `dotnet test tests/MediaStation.Core.Tests --no-build --filter "Category!=Desktop&FullyQualifiedName~ForeignDocument_without_hello_close_from_the_menu"` -- expected: exit 1, błąd `Assert.Equal()` na linii asercji powodu `cdpLost`, z oczekiwanym `helloTimeout` i faktycznym `navigateFailed`.
- `dotnet test --filter "Category!=Desktop"` -- expected: exit 0, `failed=0`; każdy czerwony test zapisany z nazwą.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-44` (w tle, limit ≥ 45 min, czekaj na ostatnią linię logu) -- expected: `GATE PASS`.
- `git diff --stat 3a52969e3f40ae99ac98534a05006a9ba992ea06 -- src` -- expected: pusty wynik.

**Live (not-applicable: live checks off):**
- Brak żywych punktów w tym tickecie: test jest testem jednostkowym na `FakeTransport`, bez aplikacji, Edge i konta Netflix.

## Auto Run Result

Status: built

Dev stage (bmad-build-auto, route `full`), 2026-12-22, ran on ALDER (`B760 Pro RS/D4`, Windows 11 Home). Base `3a52969e3f40ae99ac98534a05006a9ba992ea06`; code commits `9d0ccf7d` and `add78087`. **The gate has not run: it is on hold by order of the Ticket Lead, the Backlog Lead and the Program lead ("gates frei" is awaited), so BUG-05 is open and DW-520 is still `open`.** The hand-off to the Ticket Lead is `Status: partial`.

**Summary.** The race of DW-520 is in the test, not in `src/`: the test moved the artificial clock to the 30 s deadline when `Page.navigate` was only in `Sent`, so a slow receive loop gave `cdpLost {reason: navigateFailed}` instead of `helloTimeout`. `FakeTransport` now has `DelayMethod` and `ReplyDelay` (200 ms of real time). The target test and its sibling set `DelayMethod = "Page.navigate"` and wait for the host entry `pageNavigated` before the clock move; the sibling also asserts the `cdpLost` reason `helloTimeout`.

**Files changed.**
- `tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs`: `DelayMethod`, `ReplyDelay`, a delayed `Push` branch in `SendAsync`.
- `tests/MediaStation.Core.Tests/BrowserHostTests.ForeignDocument.cs`: the two tests as above.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: new `DW-541` (four `DocumentReload` tests); an `Update` line on DW-520 (status stays `open`).
- This plan.

**Review.** Thorough, 4 lenses, 20 findings: 2 patches applied (low), 1 deferred group (`DW-541`, medium, in the plan `deferred` list and in `deferred-work.md`), 16 rejected with their reasons in `## Review Triage Log`. Follow-up review recommended: `false` (no `high` patched, no `medium` patched).

**Verification (ALDER).**
- `dotnet build tests/MediaStation.Core.Tests`: exit 0 (before and after the change).
- Baseline, unchanged code: 20/20 green local, 20/20 green under CPU load.
- Old-logic proof (BUG-02): exit 2, `Expected: helloTimeout`, `Actual: navigateFailed`.
- After the change: target 20/20 local and 20/20 under load; sibling 20/20 local.
- `dotnet test --filter "Category!=Desktop"`: exit 0, 6441 passed, 0 failed, 0 skipped (`C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\backlog-44-dev-test-1.log`). No red test.
- Gate self-tests, both editions: `SELFTEST PASS (55 cases)`.
- `git diff --stat 3a52969e3f40ae99ac98534a05006a9ba992ea06 -- src`: empty (BUG-03).
- Live checks: not-applicable, `live checks off`.

**Residual risks.** The gate `tools/run-gates.ps1 -Ref backlog-44` did not run (task 9 stays `[ ]`); DW-520 closes (task 10 stays `[ ]`) after `GATE PASS`. The race did not show in 40 baseline runs, so the proof of the fix is the BUG-02 run and the code reading, not a before/after change of a failure rate. Four `DocumentReload` tests keep the same race until `DW-541` is built.

**Gate (Backlog lead, 2026-12-22 (auto)).** The gate ran once for backlog-39, 40, 42 and 44 together on `integration/backlog-40-39-42-44` (`tools/run-gates.ps1 -Ref backlog-integration`, ran on ALDER): `GATE PASS` (RUNNER node 307, selftest 5348, check 1848, CHECKS failed=0, MAP gap=0). Merged into `master` as `33361e58`; the merge of this branch inside is `e0d3af8c`. DW-520 is `done 2026-12-22`; `DW-541` numbered (`98ee7a80`).
