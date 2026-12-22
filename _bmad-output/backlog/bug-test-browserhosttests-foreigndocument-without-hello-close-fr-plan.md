---
title: 'backlog-44: test ForeignDocument_without_hello_close_from_the_menu czeka na stan hosta, nie na czas'
type: bugfix
ticket: 44
created: '2026-12-22'
status: ready-for-dev
baseline_revision: '3a52969e3f40ae99ac98534a05006a9ba992ea06'
route: full
route_source: pinned
risk: low
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred: []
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
- [ ] `_bmad-output/backlog/bug-test-browserhosttests-foreigndocument-without-hello-close-fr-plan.md` (pomiar przed zmianą, `## Implementation Notes`) -- na niezmienionym kodzie, po jednym `dotnet build`, pętla 20 biegów lokalnie i 20 pod obciążeniem CPU (komendy w `## Verification`); zapisz liczbę zielonych i czerwonych biegów -- ticket każe potwierdzić hipotezę pomiarem przed zmianą; wynik bazowy daje porównanie.
- [ ] `tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs` -- dodaj w `FakeTransport` opóźnienie odpowiedzi na jedną metodę w czasie rzeczywistym (np. pole `DelayMethod` i czas opóźnienia, domyślnie 200 ms): `SendAsync` zapisuje żądanie w `Sent` jak teraz, a odpowiedź wysyła przez `Push` dopiero po opóźnieniu (bez blokowania `SendAsync`). Dokumentuj pole jednym zdaniem `<summary>` po angielsku -- symuluje wolną pętlę odbioru pod obciążeniem bez sztucznego zegara.
- [ ] `tests/MediaStation.Core.Tests/BrowserHostTests.ForeignDocument.cs` (test docelowy, :254) -- włącz opóźnienie dla `Page.navigate` przed `h.Host.Probe(probe)`; po `Eventually(... Navigations ... == 1)` dodaj `await h.WaitLog("pageNavigated");` przed `navigateAt` i przesunięciem zegara; zostaw `navigateAt` z chwili wysłania (zegar nie biegnie w czasie oczekiwania). Uzupełnij komentarz `<summary>` jednym zdaniem o czekaniu na stan hosta (backlog-44, DW-520) -- BUG-01.
- [ ] `_bmad-output/backlog/bug-test-browserhosttests-foreigndocument-without-hello-close-fr-plan.md` (dowód na starej logice, `## Implementation Notes`) -- tymczasowo usuń samą linię `await h.WaitLog("pageNavigated");` z testu docelowego (opóźnienie zostaje), `dotnet build`, jeden bieg testu: oczekiwany czerwony na asercji `helloTimeout` z `Actual: navigateFailed`. Zapisz komendę, exit code i komunikat w `## Implementation Notes`, potem przywróć linię (`git diff` pokazuje ją z powrotem) -- BUG-02.
- [ ] `tests/MediaStation.Core.Tests/BrowserHostTests.ForeignDocument.cs` (test rodzeństwo, :213) -- ta sama zmiana: opóźnienie `Page.navigate` i `await h.WaitLog("pageNavigated");` przed `navigateAt`; dodaj asercję `Assert.Equal("helloTimeout", Assert.Single(Entries(h, "cdpLost")).Data!["reason"]);` po `Assert.Equal(new CdpLost(AppId), h.Posted[1]);` -- BUG-04, decyzja w Design Notes.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- dodaj na końcu pliku wpis `### DW-NEW-backlog-44-1: ...` dla czterech testów `BrowserHostTests.DocumentReload` z tym samym wzorcem (pola jak w innych wpisach: `origin`, `location`, `source_spec` = ten plan, `severity: medium`, `evidence`, `reason`, `owner: backlog`, `status: open`); dodaj ten placeholder do frontmatter `deferred` planu -- BUG-04.
- [ ] `_bmad-output/backlog/bug-test-browserhosttests-foreigndocument-without-hello-close-fr-plan.md` (pomiar po zmianie, `## Implementation Notes`) -- `dotnet build` raz, pętla 20 biegów lokalnie i 20 pod obciążeniem CPU dla testu docelowego oraz 20 biegów lokalnie dla testu rodzeństwa; wszystkie zielone -- BUG-01.
- [ ] `_bmad-output/backlog/bug-test-browserhosttests-foreigndocument-without-hello-close-fr-plan.md` (pełny test, `## Implementation Notes`) -- pełny `dotnet test --filter "Category!=Desktop"` raz; zapisz `passed/failed` i każdy czerwony test -- BUG-05 (pre-check).
- [ ] `_bmad-output/backlog/bug-test-browserhosttests-foreigndocument-without-hello-close-fr-plan.md` (bramka, `## Auto Run Result`) -- bramka `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-44` raz, w tle, limit co najmniej 45 min; `GATE PASS` -- BUG-05.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (DW-520, :5552) -- zmień `status: open` na `status: done 2026-12-22` i dodaj linię `Update <data> (auto), Dev (backlog-44), ran on <maszyna>: ...` z potwierdzoną przyczyną (wyścig terminu `SendAndAwaitHelloAsync` z obsługą odpowiedzi `Page.navigate`), poprawką, wynikiem pętli, dowodem BUG-02 i odnośnikiem do `_bmad-output/backlog/bug-test-browserhosttests-foreigndocument-without-hello-close-fr.md` (backlog-44, MED-157) -- BUG-06.
- [ ] `_bmad-output/backlog/bug-test-browserhosttests-foreigndocument-without-hello-close-fr-plan.md` (kontrola BUG-03, `## Implementation Notes`) -- `git diff --stat 3a52969e3f40ae99ac98534a05006a9ba992ea06 -- src` daje pusty wynik; zapisz go -- BUG-03.

**Acceptance Criteria:**
- BUG-01: WHEN test docelowy biegnie 20 razy lokalnie i 20 razy pod obciążeniem CPU po jednym `dotnet build`, the system shall dać 40 zielonych biegów.
- BUG-01: WHEN test docelowy przesuwa sztuczny zegar do terminu, the test shall już mieć wpis hosta `pageNavigated` w logu (czeka na stan hosta, nie na czas ścienny).
- BUG-02: WHEN test docelowy biegnie bez czekania na `pageNavigated` z opóźnioną odpowiedzią `Page.navigate`, the test shall paść na asercji powodu `cdpLost` z `Actual: navigateFailed`, a plan zapisuje komendę i komunikat.
- BUG-03: WHEN diff ticketu względem `baseline_revision` jest przeglądany, the diff shall nie zmieniać plików w `src/`.
- BUG-04: WHEN plan jest gotowy, the plan shall wymieniać każdy test `BrowserHostTests` z tym samym wzorcem z decyzją: poprawiony w tym tickecie albo `DW-NEW-backlog-44-1`.
- BUG-05: WHEN `tools/run-gates.ps1 -Ref backlog-44` biegnie raz na gałęzi ticketu, the gate shall dać `GATE PASS`.
- BUG-06: WHEN ticket się kończy, the DW-520 entry shall mieć `status: done` z datą, odnośnik do backlog-44 i potwierdzoną przyczynę.
- BUG-07: WHEN pomiar przed zmianą daje 40 zielonych biegów, the plan shall nadal stosować BUG-01 do BUG-04, bo przyczyna jest potwierdzona w kodzie i dowodem BUG-02 (BUG-07 nie zastępuje poprawki).

## Implementation Notes

## Plan Change Log

## Review Triage Log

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

**Podobne testy poza zakresem plików idą do DW-NEW-backlog-44-1 (2026-12-22 (auto)).** Brief ogranicza diff do dwóch plików testów, więc `BrowserHostTests.DocumentReload.cs` zostaje bez zmian. Lista (BUG-04):

| Test | Miejsce | Może paść? | Decyzja |
|---|---|---|---|
| `ForeignDocument_without_hello_close_from_the_menu_logs_the_dropped_prepare_close_as_info` | ForeignDocument.cs:254 | tak (:271) | poprawiony tu |
| `ForeignDocument_without_hello_fails_the_tile_and_restart_from_the_menu_opens_the_app_again` | ForeignDocument.cs:213 | nie (brak asercji powodu) | poprawiony tu |
| `Document_reload_without_hello_then_j4_restart_drops_prepare_close_with_no_channel_as_info` | DocumentReload.cs:870 | tak (:889, `reloadFailed`) | DW-NEW-backlog-44-1 |
| `Document_reload_without_hello_fails_the_tile_and_j4_restores_the_app` | DocumentReload.cs:828 | nie | DW-NEW-backlog-44-1 |
| `Document_cdp_lost_of_an_adopted_session_restarts_through_j4_without_reuse` | DocumentReload.cs:924 | nie | DW-NEW-backlog-44-1 |
| `Document_cdp_lost_of_an_adopted_session_leaves_no_channel_for_a_reusing_start` | DocumentReload.cs:962 | nie | DW-NEW-backlog-44-1 |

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

Status: ready-for-dev

Etap planu (bmad-build-auto, route `full`, `Halt after planning.`), 2026-12-22, ran on ALDER (`B760 Pro RS/D4`, Windows 11 Home). Baza `3a52969e3f40ae99ac98534a05006a9ba992ea06` (`git merge-base --is-ancestor` exit 0). Bez zmian kodu i bez biegów testów w tym etapie. Przyczyna DW-520 potwierdzona czytaniem kodu (Design Notes); pomiar i dowód BUG-02 robi etap dev.
