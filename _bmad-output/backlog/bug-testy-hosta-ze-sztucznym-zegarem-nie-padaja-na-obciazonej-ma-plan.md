---
title: 'backlog-60: testy hosta ze sztucznym zegarem nie padają na obciążonej maszynie'
type: bugfix
ticket: 60
created: '2026-12-24'
status: built
baseline_revision: '2107ba1cdde6af445289b03475a7a16f7cd98155'
route: full
route_source: pinned
risk: low
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - tests/MediaStation.Core.Tests/adr-test-waits-hang-guard-or-fake-time.md
warnings: []
deferred:
  - summary: >-
      Linia o regule czekań w architecture-mediastation.md nadal nazywa pętle czasu sztucznego bez bariery terminu hosta (DW-485) znaną luką, a DW-485 jest zamknięty.
    evidence: |-
      DW-485 ma status done od backlog-60; decyzja: pomocnik bez bariery, a TestWait i ADR nazywają jego granicę. Zmiana architektury należy do bmad-agent-architect.
    location: >-
      _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md:1180
    severity: low
---

<intent-contract>

## Intent

**Traces:** BUG-01, BUG-02, BUG-03, BUG-04, BUG-05, BUG-06

**Problem:** Wynik kilku testów zależy od szybkości maszyny. Cztery testy `TestWaitTests` mierzą czas ścienny z granicą 2 s. Cztery testy `BrowserHostTests.DocumentReload` i test `A_reply_within_two_seconds_is_not_a_timeout` (DW-583) przesuwają sztuczny zegar, zanim host obsłuży odpowiedź. Te testy dają czerwoną bramkę bez błędu w kodzie.

**Approach:** Asercje czasu ściennego zmieniają się w liczbę kroków. Testy hosta czekają na dodatni fakt hosta, a potem przesuwają zegar. Dokumentacja `TestWait` i ADR nazywają dokładną granicę `AdvanceUntil` i `AdvanceUntilAsync`.

## Boundaries & Constraints

**Always:**
- Test sprawdza to samo co przedtem. `HangGuard` ma co najmniej 30 s.
- Przed przesunięciem zegara test czeka na stan hosta, nie na czas (`Task.Delay` nie jest barierą).
- Diff zmienia tylko pliki z sekcji `Execution`.
- Testy .NET mają zawsze filtr `Category!=Desktop`. Żaden bieg testów nie startuje, gdy biegnie prawdziwa bramka (mutex `Local\MediaStation.Gate`).
- Pliki `.cs` i ADR mają CRLF, `deferred-work.md` ma LF. Po każdej edycji `git diff --stat` pokazuje tylko linie ticketu.
- Kod i komentarze są po angielsku; ADR, plan i wpisy DW są po polsku.

**Never:**
- Żadnej zmiany w `src/`, `tools/`, `web/` i `RunGatesScriptTests.cs`.
- Bez naprawy `fetch-interceptor-live-body-file-answers` (DW-489), testów z limitem 5-10 s (DW-479) i czekań ujemnych bez bariery (DW-572).
- Bez zmiany podpisów metod `TestWait` i bez zmiany znaczenia `HasTimerDueAt`.
- Bez żywych checków, aplikacji, Edge z oknem, konta Netflix i testów `Category=Desktop`.
- Bez pełnej bramki `tools/run-gates.ps1 -Ref`: uruchamia ją Backlog Lead.
- Bez zmiany architektury: linia o DW-485 w `architecture-mediastation.md` należy do `bmad-agent-architect`.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| BUG-01 | Pętla czasu sztucznego, warunek nigdy nie zachodzi | limit 1 s, `FakeStep` 100 ms | 11 sprawdzeń warunku, zegar przesunięty dokładnie o 1 s | `FailException` z nazwą warunku |
| BUG-02 | Zegar ściany 1 tick przed `HangGuard` | 5 odczytów przed limitem | `Until` i `UntilAsync` czekają dalej | brak błędu |
| BUG-02 | Zegar ściany 1 tick po `HangGuard` | następny odczyt | pętla kończy się po 6 sprawdzeniach warunku | `FailException` z nazwą warunku |
| BUG-03 | Host rejestruje termin 300 ms dopiero w chwili 500 ms | `AdvanceUntil`, `AdvanceUntilAsync` | pętla kończy się w chwili 800 ms: termin liczy się od rejestracji | brak błędu |
| BUG-04 | Odpowiedź `Page.reload` przychodzi po 200 ms czasu rzeczywistego | `DelayMethod = "Page.reload"` | po przesunięciu zegara o 30 s `cdpLost` ma `reason: helloTimeout` | bez czekania na odpowiedź: `reloadFailed` |
| BUG-04 | Odpowiedź `Page.reload` jest wstrzymana na stałe | `HoldMethod = "Page.reload"` | `ReconnectAndReload` wraca po wysłaniu, jak dziś | brak błędu |
| BUG-04 | `Page.reload` kończy się błędem | `FailMethod = "Page.reload"` | `ReconnectAndReload` wraca po wpisie `pageReloadFailed` | brak błędu |
| DW-583 | Odpowiedź na `Input.insertText` przychodzi po 1,9 s sztucznego czasu i 200 ms czasu rzeczywistego | wstrzymana odpowiedź, opóźnione zwolnienie | host kończy czekanie, a skok zegara o 5 s nie daje `textInsertDropped` | bez bariery: `textInsertDropped` |

</intent-contract>

## Code Map

Linie sprawdzone na `a9b19313`.

- `tests/MediaStation.Core.Tests/TestWait.cs` -- `UntilAsync` (:25), `Until` (:41): limit to `now() > deadline`, zegar ściany jest już wstrzykiwany. `AdvanceUntilAsync` (:60, pauza 2 ms), `AdvanceUntil` (:102, pauza 5 ms), `AdvanceUntilLimit` (:81, zatrzymuje zegar przed limitem). Obietnica bez pokrycia: :11-12 i :57-58. Zmieniają się tylko komentarze.
- `tests/MediaStation.Core.Tests/TestWaitTests.cs` -- granice 2 s: :36, :47, :69, :84. `JumpingClock` (:15) skacze przy każdym odczycie o więcej niż strażnik.
- `tests/MediaStation.Core.Tests/BrowserHostTests.DocumentReload.cs` -- `ReconnectAndReload` (:71-76) czeka tylko na wysłanie. Cztery testy z DW-541 bez czekania na odpowiedź: :828 (skok zegara :846), :870 (:883), :924 (:943), :962 (:974). Tylko :870 sprawdza powód `cdpLost` (:889).
- `ReconnectAndReload` ma też wywołania w `ForeignDocument.cs`, `PageMessages.cs`, `Pause.cs`, `Playback.cs`, `RingRecovered.cs`, `TextFocus.cs`, `Transport.cs` i `TrustedKeys.cs`. Każde z nich, które potem przesuwa zegar na `helloTimeout`, czeka już na `pageReloaded`. Tych plików nie zmieniaj.
- `tests/MediaStation.Core.Tests/BrowserHostTests.Osk.cs:181-197` -- test z DW-583: `ReleaseHeld`, `Task.Delay(100)`, skok zegara o 5 s.
- `tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs` -- `TimerRecordingTime` (:20-33, `HasTimerDueAt`), `FakeTransport.DelayMethod` i `ReplyDelay` 200 ms (:532-535), `HoldMethod`, `HeldCount`, `ReleaseHeld`.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.TextSink.cs` (`InsertTextAsync`) -- tylko do odczytu. Udane wstawienie nie daje wpisu logu. `send.WaitAsync(TextSendTimeout, _time)` tworzy timer w wywołaniu `InsertText` i zwalnia go, gdy host przyjmie odpowiedź.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Document.cs` (`ReloadReplacedDocumentAsync`, `SendAndAwaitHelloAsync`) -- tylko do odczytu. Odpowiedź daje `pageReloaded` albo `pageReloadFailed`; termin przed odpowiedzią daje `reloadFailed` (DW-203). Zamknięty kanał nie daje żadnego z tych wpisów. `cdpLost` trafia do logu przed faktem `CdpLost`.
- `tests/MediaStation.Core.Tests/MoonlightHostTests.cs:2645-2649`, `tests/MediaStation.Core.Tests/NativeAppHostTests.cs:962-966` -- komentarze `AdvanceUntil` rigów z tą samą obietnicą bez pokrycia.
- `tests/MediaStation.Core.Tests/adr-test-waits-hang-guard-or-fake-time.md` -- akapit „Zastrzeżenie” (:17) opisuje lukę DW-485.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-485 (:5242), DW-494 (:5433), DW-531 (:5682), DW-541 (:5888), DW-583 (:6263). Plik jest wspólny: szukaj po numerze wpisu, nie po linii.

## Tasks & Acceptance

**Execution:**
- [x] `tests/MediaStation.Core.Tests/TestWaitTests.cs` -- usuń `Stopwatch` i cztery granice 2 s. Licz sprawdzenia warunku: 1 dla `Until` i `UntilAsync` z `JumpingClock`, 11 dla obu pętli czasu sztucznego z limitem 1 s. Zostaw nazwy testów i pozostałe asercje -- BUG-01.
- [x] `tests/MediaStation.Core.Tests/TestWaitTests.cs` -- dodaj po jednym teście dla `UntilAsync` i `Until` z zegarem 1 tick przed i 1 tick po `HangGuard` (przykład w Design Notes) -- BUG-02.
- [x] `tests/MediaStation.Core.Tests/TestWaitTests.cs` -- dodaj po jednym teście dla `AdvanceUntil` i `AdvanceUntilAsync` z terminem zarejestrowanym za późno: warunek przy szóstym sprawdzeniu tworzy timer 300 ms na zegarze testu; pętla kończy się po 800 ms czasu sztucznego. Test sprawdza granicę, którą nazywa dokumentacja -- BUG-03.
- [x] `tests/MediaStation.Core.Tests/TestWait.cs` -- popraw komentarze klasy, `AdvanceUntilAsync` i `AdvanceUntil`: podaj granicę z Design Notes i kiedy użyć `AdvanceUntilLimit` albo bariery terminu -- BUG-03.
- [x] `tests/MediaStation.Core.Tests/MoonlightHostTests.cs`, `tests/MediaStation.Core.Tests/NativeAppHostTests.cs` -- popraw tylko komentarz `Rig.AdvanceUntil`: limit pętli nie zależy od maszyny, a dokładna granica jest w `TestWait.AdvanceUntilAsync` -- BUG-03.
- [x] `tests/MediaStation.Core.Tests/adr-test-waits-hang-guard-or-fake-time.md` -- zastąp akapit „Zastrzeżenie” granicą i decyzją z Design Notes (data, `(auto)`, backlog-60); dopisz test hosta, który czeka na dodatni fakt przed skokiem zegara; dopisz w „Dowód”, że granice 2 s są usunięte -- BUG-03.
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests.DocumentReload.cs` -- `ReconnectAndReload` po wysłaniu czeka na nowy wpis `pageReloaded` albo `pageReloadFailed`, chyba że `next.HoldMethod` to `Page.reload`. Licznik wpisów odczytaj przed `Reconnect`. Popraw `<summary>` -- BUG-04.
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests.DocumentReload.cs` -- w czterech testach z DW-541 ustaw `DelayMethod = "Page.reload"` na `next`, z jednym komentarzem o celu. W trzech testach bez asercji powodu dodaj asercję `helloTimeout` na jedynym wpisie `cdpLost`, po asercji faktu `CdpLost` -- BUG-04.
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs` -- dodaj w `TimerRecordingTime` metodę `HasActiveTimerDueAt(at)`: `true`, gdy timer z tym terminem istnieje i nie jest zwolniony. `CreateTimer` zwraca wtedy opakowanie `ITimer`, które zapisuje `Dispose` i `DisposeAsync`. `HasTimerDueAt` zostaje bez zmian -- DW-583.
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests.Osk.cs` -- w `A_reply_within_two_seconds_is_not_a_timeout` zastąp `Task.Delay(100)` barierą z Design Notes i zwolnij odpowiedź po `ReplyDelay` czasu rzeczywistego -- DW-583.
- [x] Plan, `## Implementation Notes` -- zapisz dowody starej logiki: usuń na chwilę czekanie w `ReconnectAndReload` (cztery czerwone testy); przywróć na chwilę `Task.Delay(100)` w teście Osk (czerwony); ustaw na chwilę `HangGuard / 2` w obu pętlach (czerwone testy BUG-02). Jeden build i jeden bieg mogą objąć wszystkie trzy zmiany. Potem przywróć kod i zbuduj go -- weryfikacja ticketu.
- [x] Plan, `## Implementation Notes` -- zapisz jeden pełny bieg testów i 20 biegów pod obciążeniem (`## Verification`) -- BUG-05.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- zamknij DW-485, DW-494, DW-531, DW-541 i DW-583: `status: done <data>` i linia `Update` z dowodem, maszyną i ścieżką ticketu backlog-60. W DW-485 podaj też decyzję o `HasTimerDueAt` i odnośnik do DW-572 -- BUG-06.

**Acceptance Criteria:**
- BUG-01: The tests in `TestWaitTests.cs` shall nie porównywać zmierzonego czasu ściennego z żadną granicą.
- BUG-02: WHILE wstrzyknięty zegar ściany nie minął `HangGuard`, `Until` i `UntilAsync` shall czekać dalej.
- BUG-02: WHEN wstrzyknięty zegar ściany minie `HangGuard`, `Until` i `UntilAsync` shall paść z nazwą warunku.
- BUG-03: The komentarze `TestWait` i ADR shall nazywać tę samą dokładną granicę `AdvanceUntil` i `AdvanceUntilAsync`, a plan shall podawać wybór i powód.
- BUG-04: WHEN jeden z czterech testów z DW-541 przesuwa zegar do terminu, the log hosta shall mieć już wpis `pageReloaded`.
- BUG-04: WHEN czekanie na odpowiedź jest usunięte, the cztery testy shall być czerwone z `Actual: reloadFailed`.
- DW-583: WHEN test Osk przesuwa zegar o 5 s, the host shall mieć już zwolniony timer 2 s tego wstawienia.
- BUG-05: WHEN zmienione testy biegną 20 razy obok 20 procesów pętli CPU, the wszystkie biegi shall być zielone, a plan shall zapisać wynik każdego biegu.
- BUG-06: WHEN ticket się kończy, the wpisy DW-485, DW-494, DW-531, DW-541 i DW-583 shall mieć `status: done` z datą, linię `Update` z dowodem i odnośnik do backlog-60.
- The `git diff --stat <baseline_revision> -- src tools web` shall być pusty.

## Implementation Notes

Etap dev (`bmad-build-auto`), 2026-12-24, ran on ALDER (`B760 Pro RS/D4`, Windows 11 Home; komputer `ALDER`). Baza `a9b19313` jest przodkiem HEAD. Kod i ADR są w commicie `b2ae435d`; poprawki z review (tylko komentarze, ADR i wpisy DW) są w commicie `137045bb`.

Pliki: `TestWait.cs` (tylko komentarze), `TestWaitTests.cs`, `BrowserHostTests.DocumentReload.cs`, `BrowserHostTests.Osk.cs`, `BrowserHostTests.Support.cs`, komentarze w `MoonlightHostTests.cs` i `NativeAppHostTests.cs`, ADR `adr-test-waits-hang-guard-or-fake-time.md`. Podpisy metod `TestWait` i znaczenie `HasTimerDueAt` są bez zmian. `src/`, `tools/` i `web/` są bez zmian. BUG-03: wybór i powód są w Design Notes (dokumentacja zamiast bariery).

Odstępstwo od przykładu z Design Notes: test Osk podaje `Ct` do `Task.Delay` (analizator xUnit1051).

**Dowody starej logiki** (na drzewie roboczym przed commitem `b2ae435d`, baza `2107ba1c`). Trzy chwilowe zmiany w jednym buildzie: bez czekania na odpowiedź w `ReconnectAndReload`, `Task.Delay(100, Ct)` zamiast bariery w teście Osk, `HangGuard / 2` w `Until` i `UntilAsync`. Build: exit 0. Po przywróceniu diff testów jest taki sam jak przed zmianą, build: exit 0.

- `TestWaitTests`: exit 2, 2 z 12 czerwone (`Until_waits_until_just_before_the_guard...`, `UntilAsync_waits_until_just_before_the_guard...`: `Expected: 6, Actual: 1`).
- `BrowserHostTests.Document_`: exit 2, 5 z 61 czerwone: cztery testy z DW-541 (jeden ma dwa przypadki), każdy z `Expected: helloTimeout, Actual: reloadFailed`.
- `A_reply_within_two_seconds`: exit 2, 1 z 1 czerwony: wpis `warn` `textInsertDropped`.

Logi: `%TEMP%\mediastation-briefs\backlog-60-dev-old-{testwait,document,osk}.log`.

**Trzy biegi celowane na nowym kodzie** (drzewo robocze równe `b2ae435d`): `TestWaitTests` exit 0, 12/12; `BrowserHostTests.Document_` exit 0, 61/61; `A_reply_within_two_seconds` exit 0, 1/1.

**Komendy z Verification.**

| Komenda | Exit | Commit |
|---|---|---|
| `npm run contracts` w `web/` | 0 | drzewo przed `b2ae435d` |
| `dotnet build MediaStation.slnx` | 0 (0 błędów; 11 ostrzeżeń w plikach poza diffem) | drzewo przed `b2ae435d` |
| trzy biegi celowane (nowy kod) | 0, 0, 0 | drzewo równe `b2ae435d` |
| trzy biegi celowane (stara logika) | 2, 2, 2 | `2107ba1c` z chwilowymi zmianami |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` | 0; 6454 passed, 0 failed, 0 skipped, czerwonych brak | `b2ae435d` |
| 20 rund trzech biegów pod obciążeniem | 60 × 0 | `b2ae435d` |
| `rg -n "Stopwatch\|Elapsed" tests/MediaStation.Core.Tests/TestWaitTests.cs` | 1 (brak trafień) | `b2ae435d` |
| `git diff --stat 2107ba1c -- src tools web` | 0 (pusty wynik) | `b2ae435d` |
| po review: `dotnet build MediaStation.slnx` | 0 (0 błędów) | `137045bb` |
| po review: trzy biegi celowane | 0, 0, 0 (12/12, 61/61, 1/1) | `137045bb` |
| po review: `dotnet test MediaStation.slnx --filter "Category!=Desktop"` | 0; 6454 passed, 0 failed, 0 skipped, czerwonych brak (`%TEMP%\mediastation-briefs\backlog-60-dev-test-2.log`) | `137045bb` |
| po review: `rg -n "Stopwatch\|Elapsed" ...TestWaitTests.cs`; `git diff --stat 2107ba1c -- src tools web` | 1 (brak trafień); 0 (pusty wynik) | `137045bb` |
| `tools/run-gates.ps1 -Ref <ref>` | gate not run: lead queues it | brak |

Pełny bieg: `%TEMP%\mediastation-briefs\backlog-60-dev-test-1.log`.

**20 rund pod obciążeniem** (BUG-05), 2026-12-24 08:46-09:09, commit `b2ae435d`, 20 procesów `pwsh` z pętlą CPU (w każdym biegu żyło 20), mutex `Local\MediaStation.Gate` przez cały czas. Komórka: exit, testy/czerwone, czas. Log: `%TEMP%\mediastation-briefs\backlog-60-dev-load.log`.

| Runda | TestWaitTests | Document_ | Osk |
|---|---|---|---|
| 1 | exit 0, 12/0, 12 s | exit 0, 61/0, 28 s | exit 0, 1/0, 6 s |
| 2 | exit 0, 12/0, 11 s | exit 0, 61/0, 27 s | exit 0, 1/0, 5 s |
| 3 | exit 0, 12/0, 11 s | exit 0, 61/0, 27 s | exit 0, 1/0, 7 s |
| 4 | exit 0, 12/0, 11 s | exit 0, 61/0, 29 s | exit 0, 1/0, 5 s |
| 5 | exit 0, 12/0, 13 s | exit 0, 61/0, 29 s | exit 0, 1/0, 14 s |
| 6 | exit 0, 12/0, 13 s | exit 0, 61/0, 28 s | exit 0, 1/0, 6 s |
| 7 | exit 0, 12/0, 14 s | exit 0, 61/0, 31 s | exit 0, 1/0, 5 s |
| 8 | exit 0, 12/0, 13 s | exit 0, 61/0, 30 s | exit 0, 1/0, 9 s |
| 9 | exit 0, 12/0, 12 s | exit 0, 61/0, 32 s | exit 0, 1/0, 36 s |
| 10 | exit 0, 12/0, 36 s | exit 0, 61/0, 78 s | exit 0, 1/0, 28 s |
| 11 | exit 0, 12/0, 28 s | exit 0, 61/0, 46 s | exit 0, 1/0, 21 s |
| 12 | exit 0, 12/0, 41 s | exit 0, 61/0, 28 s | exit 0, 1/0, 5 s |
| 13 | exit 0, 12/0, 12 s | exit 0, 61/0, 28 s | exit 0, 1/0, 5 s |
| 14 | exit 0, 12/0, 12 s | exit 0, 61/0, 27 s | exit 0, 1/0, 6 s |
| 15 | exit 0, 12/0, 11 s | exit 0, 61/0, 29 s | exit 0, 1/0, 14 s |
| 16 | exit 0, 12/0, 14 s | exit 0, 61/0, 28 s | exit 0, 1/0, 6 s |
| 17 | exit 0, 12/0, 23 s | exit 0, 61/0, 72 s | exit 0, 1/0, 61 s |
| 18 | exit 0, 12/0, 37 s | exit 0, 61/0, 47 s | exit 0, 1/0, 52 s |
| 19 | exit 0, 12/0, 27 s | exit 0, 61/0, 31 s | exit 0, 1/0, 5 s |
| 20 | exit 0, 12/0, 15 s | exit 0, 61/0, 29 s | exit 0, 1/0, 10 s |

Audyt matrycy: każdy wiersz ma test, który biegł i jest zielony. Wiersze BUG-01 do BUG-03: `TestWaitTests`. Wiersze BUG-04: cztery testy z DW-541 (`DelayMethod`) oraz testy `Document_` z `HoldMethod` i `FailMethod` na `Page.reload`. Wiersz DW-583: test Osk.

## Plan Change Log

## Review Triage Log

### 2026-12-24 — Review pass
- verdicts: 21 findings — high 0, medium 0, low 13, false 8, maybe-false 0
- findings:
  - `[low]` `[patch]` (Blind 1) Komentarz klasy `TestWaitTests` obiecuje za dużo: liczba sprawdzeń nie mierzy długości prawdziwej pauzy. — Prawda; BUG-01 dopuszcza liczbę kroków, więc poprawiony jest tylko komentarz.
  - `[low]` `[reject]` (Blind 2) Brak testu krawędzi `HangGuard` dla `AdvanceUntilLimit` i dla `now == deadline`. — BUG-02 nazywa tylko `Until` i `UntilAsync`, a strażnik `AdvanceUntilLimit` jest bez zmian; nowy test to więcej niż prosta poprawka.
  - `[low]` `[patch]` (Blind 3) „2 ms / 5 ms czasu rzeczywistego” nie jest dokładne: `Task.Delay` i `Thread.Sleep` dają minimum. — Prawda; `TestWait` i ADR nazywają teraz pauzę zamówioną.
  - `[false]` `[reject]` (Blind 4) Testy spóźnionej rejestracji nie sprawdzają porażki po `limit / FakeStep` pauzach. — `AdvanceUntil_fails_after_its_fake_time_limit...` i forma async sprawdzają, że pętla pada po 10 krokach (11 sprawdzeń) przy limicie 1 s.
  - `[low]` `[patch]` (Blind 5) Rada o barierze wskazuje `HasTimerDueAt`, które ma tylko zegar `BrowserHostTests`. — Prawda; `TestWait` i ADR nazywają teraz to miejsce.
  - `[low]` `[patch]` (Blind 6) Opis `HasActiveTimerDueAt` nie mówi o `Change` ani o timerze, który już zadziałał. — Prawda dla opisu; host nie przestawia timerów (w `src/.../Hosts` są tylko `new CancellationTokenSource(span, time)` i `WaitAsync`), więc poprawiony jest opis, bez nowego kodu.
  - `[low]` `[patch]` (Blind 7) Nowy polski tekst w komentarzu `ReconnectAndReload`. — Prawda; plan i `AGENTS.md` wymagają angielskiego. Cały `<summary>` jest teraz po angielsku.
  - `[low]` `[defer]` (Blind 8) Linia 1180 architektury dalej nazywa DW-485 znaną luką. — Prawda; brief wyłącza architekturę, więc idzie do `bmad-agent-architect`.
  - `[low]` `[patch]` (Blind 9) DW-489 nie ma linii o wykonanej części `TestWaitTests`. — Prawda; dodana linia `Update`, wpis zostaje otwarty.
  - `[low]` `[patch]` (Blind 10) DW-583 ma `owner: backlog`, a plik ticketu dalej wymienia cztery wpisy. — `owner` poprawiony. Pliku ticketu etap dev nie zmienia; decyzja o DW-583 jest w Design Notes z datą.
  - `[false]` `[reject]` (Blind 11) Wpisy DW są zamknięte przed bramką. — Brief każe zamknąć wpisy na dowodach tego etapu, a linie `Update` wymieniają tylko te dowody; Design Notes mówią, kiedy wpis wraca.
  - `[false]` `[reject]` (Blind 12) `() => ++checks < 0` jest trudne do czytania. — Wyrażenie jest poprawne i nie ma nazwanej szkody.
  - `[low]` `[patch]` (Edge 1) `RecordedTimer.Change` nie zmienia zapisanego terminu. — Ta sama przyczyna co Blind 6; żaden obecny wywołujący nie woła `Change`; opis nazywa tę granicę.
  - `[low]` `[patch]` (Verification gap, inne 1) To samo o `Change`. — Ta sama przyczyna i poprawka co Blind 6.
  - `[low]` `[patch]` (Verification gap, inne 2) DW-583 ma `owner: backlog`. — Ta sama poprawka co Blind 10.
  - `[false]` `[reject]` (Intent a) BUG-03 zmienia tylko tekst, nie zachowanie. — BUG-03 dopuszcza tę drogę, a Design Notes podają wybór i powód.
  - `[false]` `[reject]` (Intent b) Biegi pod obciążeniem nie obejmują innych wywołań `ReconnectAndReload`. — BUG-05 mówi o zmienionych testach. Nowe czekanie jest dodatnie ze strażnikiem 30 s, a pełny bieg 6454 testów jest zielony.
  - `[low]` `[patch]` (Intent c) Regresja długości pauzy przejdzie teraz na zielono. — BUG-01 dopuszcza tę zamianę; komentarz klasy mówi to teraz wprost (jak Blind 1).
  - `[false]` `[reject]` (Intent d) Test Osk obserwuje zwolnienie timera. — To opis bez wady; stara logika daje czerwony test.
  - `[false]` `[reject]` (Intent e) Pliki poza listą ticketu. — Brief i Design Notes je dopuszczają.
  - `[false]` `[reject]` (Intent f) Dowody nie są w diffie, wpisy zamknięte przed bramką. — Dowody są w planie z commitem; bramkę uruchamia Lead (jak Blind 11).
## Design Notes

**BUG-03: dokumentacja zamiast bariery w pomocniku (2026-12-24 (auto)).** Pomocnik dostaje dowolny `FakeTimeProvider` i warunek. Nie wie, czy host ma teraz zarejestrować termin. Bariera przy każdym kroku zawiesiłaby do `HangGuard` te pętle, w których host poprawnie nie ma terminu na następny krok. Znane czerwone biegi pochodzą z granic 2 s, a nie z testów, które wołają `AdvanceUntil`. Dokładna granica do zapisania w `TestWait` i ADR:

- Szybkość maszyny nie zmienia limitu pętli: pętla pada dopiero po `limit` czasu sztucznego.
- Zegar rusza także wtedy, gdy host nie zarejestrował jeszcze terminu. Host dostaje na każdy `FakeStep` tylko pauzę pętli: 2 ms (`AdvanceUntilAsync`) albo 5 ms (`AdvanceUntil`) czasu rzeczywistego.
- Termin zarejestrowany o n kroków za późno mija o n kroków później. Terminy, które host już ma, mijają bez czekania na niego. Pętla może więc paść, gdy host nie skończy pracy w (`limit` / `FakeStep`) pauzach.
- Gdy zegar nie może minąć terminu kodu, test używa `AdvanceUntilLimit` albo przed krokiem czeka na `HasTimerDueAt`.

**BUG-02, przykład zegara.** Pierwszy odczyt ustala termin. Ostatnia wartość kończy też pętlę ze złym, dłuższym limitem, więc regresja daje czerwony test, a nie zawieszenie. Oczekiwana liczba sprawdzeń warunku: `before + 1`.

```csharp
return () => reads++ switch
{
    0 => start,
    var n when n <= before => start + TestWait.HangGuard - TimeSpan.FromTicks(1),
    var n when n == before + 1 => start + TestWait.HangGuard + TimeSpan.FromTicks(1),
    _ => start + (TestWait.HangGuard * 10),
};
```

**BUG-04: poprawka w `ReconnectAndReload` (2026-12-24 (auto)).** Jedno miejsce chroni wszystkie wywołania, także przyszłe. DW-541 proponuje linię w każdym teście, ale to ten sam błąd do powtórzenia w następnym teście. Zbędne teraz `WaitLog("pageReloaded")` w innych testach zostają: ich usunięcie nie daje korzyści. Trzy nowe asercje powodu są potrzebne, bo bez nich usunięcie bariery nie daje czerwieni (tak samo zrobił backlog-44).

**DW-583 wchodzi do ticketu (2026-12-24 (auto)).** Metoda jest ta sama: dodatni fakt hosta przed skokiem zegara. Licznik `Delivered` nie wystarcza: pętla odbioru kończy `reply` przez `RunContinuationsAsynchronously`, więc `send` może się skończyć później na puli wątków. Zwolnienie timera następuje po ustaleniu wyniku `WaitAsync`. Próba poza repo na .NET 10 (ALDER, 2026-12-24) to potwierdziła: timer powstaje w wywołaniu, po odpowiedzi jest zwolniony, a skok o 5 s nie zmienia wyniku `RanToCompletion`.

```csharp
var due = h.Time.GetUtcNow() + TimeSpan.FromSeconds(2);
h.Host.InsertText(AppId, TypedMarker);
await Eventually(() => h.Transport.HeldCount == 1);
Assert.True(h.Time.HasActiveTimerDueAt(due)); // the barrier below is not empty
h.Time.Advance(TimeSpan.FromMilliseconds(1_900));
_ = Task.Delay(h.Transport.ReplyDelay).ContinueWith(_ => h.Transport.ReleaseHeld(), TaskScheduler.Default);
await Eventually(() => !h.Time.HasActiveTimerDueAt(due));
h.Time.Advance(TimeSpan.FromSeconds(5));
```

**`HasTimerDueAt` zostaje (2026-12-24 (auto)).** DW-485 mówi, że metoda nie zapomina starych terminów. Każde wywołanie pyta o chwilę, której zegar jeszcze nie minął. Fałszywą zgodę może więc dać tylko zwolniony timer z tym samym przyszłym terminem, a żaden znany czerwony bieg nie ma tej przyczyny. Zmiana znaczenia mogłaby zawiesić testy `Smoke`, w których runner zwalnia termin przed pytaniem testu.

**Wpisy DW zamyka etap dev (2026-12-24 (auto)).** Dowodem są stara logika, pełny bieg testów i 20 biegów pod obciążeniem. Bramkę uruchamia później Backlog Lead. Gdy bramka jest czerwona z winy tych testów, wpis wraca do `status: open`.

**Pliki poza prognozą ticketu.** `BrowserHostTests.Support.cs` (DW-583) oraz komentarze w `MoonlightHostTests.cs` i `NativeAppHostTests.cs` (BUG-03). Gałąź ticketu 1.1 nie zmienia żadnego z nich (sprawdzone 2026-12-24).

## Verification

Maszyna planu: ALDER (`B760 Pro RS/D4`, Windows 11 Home). Dev identyfikuje maszynę od nowa i zapisuje ją. Przy każdej komendzie zapisz exit code i commit. Przed testami sprawdź, że żadna bramka nie biegnie. Runner tego repo zwraca 2 przy czerwonym teście.

**Commands:**
- `npm run contracts` w `web/`, potem `dotnet build MediaStation.slnx` -- expected: exit 0.
- `dotnet test tests/MediaStation.Core.Tests --no-build --filter "Category!=Desktop&FullyQualifiedName~TestWaitTests"` -- expected: exit 0.
- `dotnet test tests/MediaStation.Core.Tests --no-build --filter "Category!=Desktop&FullyQualifiedName~BrowserHostTests.Document_"` -- expected: exit 0.
- `dotnet test tests/MediaStation.Core.Tests --no-build --filter "Category!=Desktop&FullyQualifiedName~A_reply_within_two_seconds"` -- expected: exit 0, 1 test.
- Te same trzy komendy na starej logice (zadanie „dowody starej logiki”) -- expected: exit 2; cztery testy z DW-541 z `Actual: reloadFailed`, test Osk z `textInsertDropped`, dwa testy BUG-02 czerwone.
- Te same trzy komendy 20 razy pod obciążeniem -- expected: 60 × exit 0. Jeden proces `pwsh` w tle robi całość: bierze mutex `Local\MediaStation.Gate` (`WaitOne`; `AbandonedMutexException` znaczy „wzięty”), uruchamia 20 procesów `pwsh -NoProfile -Command "while ($true) { }"`, wykonuje pętlę i zapisuje exit code każdego biegu do logu w `%TEMP%\mediastation-briefs\`. W `finally` zatrzymuje tylko swoje PID-y i zwalnia mutex. Mutex chroni bramki innych buildów przed tym obciążeniem.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` raz, cały wynik w pliku z briefu etapu dev -- expected: exit 0, 0 czerwonych; ścieżka i każdy czerwony test w planie.
- `rg -n "Stopwatch|Elapsed" tests/MediaStation.Core.Tests/TestWaitTests.cs` -- expected: brak trafień.
- `git diff --stat <baseline_revision> -- src tools web` -- expected: pusty wynik.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` -- gate not run: lead queues it.

**Live (not-applicable: live checks off):**
- Brak żywych punktów: ticket zmienia tylko testy jednostkowe i dokumentację.

## Auto Run Result

Status: built

Etap dev (`bmad-build-auto`, route `full`), 2026-12-24, ran on ALDER (`B760 Pro RS/D4`, Windows 11 Home).

**Zmiana.** Testy `TestWaitTests` nie mierzą już zegara ściany: liczą sprawdzenia warunku, a nowe testy sprawdzają krawędź `HangGuard` i spóźnioną rejestrację terminu. Cztery testy `DocumentReload` czekają na odpowiedź `Page.reload`, a test Osk na zwolnienie timera wstawienia. `TestWait` i ADR nazywają dokładną granicę `AdvanceUntil` i `AdvanceUntilAsync`. DW-485, DW-494, DW-531, DW-541 i DW-583 są zamknięte.

**Pliki.**
- `tests/MediaStation.Core.Tests/TestWait.cs`: komentarze z granicą pętli czasu sztucznego.
- `tests/MediaStation.Core.Tests/TestWaitTests.cs`: bez granic 2 s; 4 nowe testy.
- `tests/MediaStation.Core.Tests/BrowserHostTests.DocumentReload.cs`: czekanie na odpowiedź w `ReconnectAndReload`, `DelayMethod` i asercje `helloTimeout`.
- `tests/MediaStation.Core.Tests/BrowserHostTests.Osk.cs`: bariera zwolnionego timera zamiast `Task.Delay(100)`.
- `tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs`: `HasActiveTimerDueAt`.
- `tests/MediaStation.Core.Tests/MoonlightHostTests.cs`, `NativeAppHostTests.cs`: komentarz `Rig.AdvanceUntil`.
- `tests/MediaStation.Core.Tests/adr-test-waits-hang-guard-or-fake-time.md`: granica i decyzja.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: 5 wpisów zamkniętych, linia `Update` w DW-489.

**Review** (`thorough`, 4 lensy, 21 ustaleń: 13 `low`, 8 `false`).
- Patch (12 wierszy `low`, 7 poprawek): komentarz klasy `TestWaitTests`; „pauza zamówiona” w `TestWait` i ADR; wskazanie, gdzie jest `HasTimerDueAt`; opis `HasActiveTimerDueAt`; `<summary>` `ReconnectAndReload` po angielsku; linia w DW-489; `owner` w DW-583.
- Defer (1, `low`): linia 1180 architektury dalej nazywa DW-485 znaną luką (właściciel: `bmad-agent-architect`).
- Reject: Blind 2 (BUG-02 nazywa tylko `Until` i `UntilAsync`); Blind 4 (testy limitu sprawdzają porażkę po 10 krokach); Blind 11 i Intent f (brief każe zamknąć wpisy na dowodach dev); Blind 12 (brak nazwanej szkody); Intent a (BUG-03 dopuszcza dokumentację); Intent b (BUG-05 mówi o zmienionych testach, pełny bieg zielony); Intent d (opis bez wady); Intent e (pliki dopuszczone).

**Follow-up review:** `false`. Spatchowane ustalenia: high 0, medium 0, low 12.

**Weryfikacja.** Stara logika czerwona (2 testy BUG-02, 5 przypadków DW-541 z `reloadFailed`, test Osk z `textInsertDropped`). Nowy kod: trzy biegi celowane zielone, pełny bieg 6454/6454, 60/60 biegów pod obciążeniem 20 procesów CPU. Komendy, exit code i commity są w `## Implementation Notes`. Bramka: gate not run: lead queues it. Żywe punkty: `not-applicable`, powód `live checks off`.

**Ryzyka, które zostają.**
- Pełna bramka nie biegła. Gdy zrobi się czerwona z winy tych testów, odpowiedni wpis DW wraca do `status: open`.
- 20 rund pod obciążeniem biegło na `b2ae435d`. Commit `137045bb` zmienia w `.cs` tylko komentarze (0 innych linii), więc rund nie powtórzono.
- `AdvanceUntil` i `AdvanceUntilAsync` działają jak przedtem. Pętla może paść, gdy host nie skończy pracy w (`limit` / `FakeStep`) pauzach; to jest teraz opisane.
