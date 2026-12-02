---
title: 'DW-348: test porzuconego mutexu nie jest czerwony w pełnym biegu'
type: bugfix
ticket: '3'
created: '2026-12-02'
status: done
baseline_revision: 'c0b5c1c266b9bbc2e8d5722e46a1038ef3b8373f'
route: full
route_source: pinned
risk: low
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad/custom/languages.toml'
warnings: []
deferred: []
blocked_at: "2026-12-02"
blocked_reason: "implementation verification failed: 2 of 5 full runs red in other tests (runs 3 and 5), SingleInstanceTests green in all"
---

<intent-contract>

## Intent

**Problem:** `SingleInstanceTests.An_abandoned_mutex_is_taken_with_a_warning` jest czasem czerwony w pełnym `dotnet test` (`SingleInstanceTests.cs:77`, `Assert.True(taken)` = False, w 4–5 ms). Test już ma unikalną nazwę mutexu (`UniqueName()`, GUID) i `dead.Join()`, więc poprawka z opisu DW-348 nie usuwa przyczyny. Ustalona przyczyna (plan, ALDER): `Thread.Join()` w CoreCLR wraca, gdy wątek zarządzany jest martwy, a wątek systemu jeszcze żyje. Jądro porzuca mutex dopiero przy końcu wątku systemu. W tym oknie `SingleInstance.TryAcquire` widzi mutex jako zajęty: `WaitOne(0)` daje `false`, więc `taken` = `false`.

**Approach:** Wątek, który porzuca mutex, otwiera uchwyt swojego wątku systemu (`OpenThread` z `SYNCHRONIZE` na `GetCurrentThreadId()`) przed `WaitOne()`. Test po `Join()` czeka na ten uchwyt (koniec wątku systemu, limit 10 s), dopiero potem woła `TryAcquire`. Zmiana tylko w teście.

## Boundaries & Constraints

**Always:**
- Kod zmienia się tylko w `tests/MediaStation.App.Tests/SingleInstanceTests.cs`. Deklaracje P/Invoke (`DllImport` albo `LibraryImport`) leżą w tym pliku.
- Nazwa mutexu zostaje unikalna na przypadek (`UniqueName()`).
- Czekanie na koniec wątku systemu ma limit (10 s) i komunikat asercji. Nieudany `OpenThread` (uchwyt nieważny) daje czerwony test z kodem `Marshal.GetLastWin32Error()`, nie zawieszenie.
- Uchwyt wątku jest zwalniany (`using` / `Dispose`).
- Asercje testu zostają: `taken` = true, `held` nie null, jeden wpis `mutexAbandoned` z `LogLevel.Warn`.
- Wpis DW-348 w `_bmad-output/initiative-mediastation-mvp/deferred-work.md` dostaje ustaloną przyczynę i zamknięcie wg konwencji pliku (patrz Tasks).
- Test zostaje bez cechy `Desktop`: nie otwiera okna i nie bierze foregroundu.
- Commit po ścieżce, nigdy `git add -A`. Komunikat commitu po angielsku.

**Never:**
- Nie zmienia `src/MediaStation.App/SingleInstance.cs` (test podaje nazwę przez istniejący `internal TryAcquire(ILog, string, out Mutex?)`).
- Nie dodaje symboli do `tests/MediaStation.App.Tests/NativeMethods.txt` ani nie zmienia `.csproj` (verify (4): diff tylko test i wpis DW).
- Nie zastępuje czekania pętlą ponowień `TryAcquire`, `Thread.Sleep` ani dłuższym `Join`.
- Nie zmienia trzech pozostałych testów klasy ani klasy `OwnerThread`.
- Nie uruchamia aplikacji, Edge ani `tools/check-*` (live checks off); nie uruchamia testów `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Wątek systemu skończył się przed `TryAcquire` | `Join()` wrócił, uchwyt wątku zasygnalizowany | `TryAcquire` = true, jeden wpis `mutexAbandoned` (Warn) | No error expected |
| `Join()` wraca przed końcem wątku systemu | Pełny bieg, obciążony procesor | Test czeka na uchwyt; wynik jak wyżej | No error expected |
| Wątek systemu nie kończy się w 10 s | Zawieszony wątek | Test czerwony z komunikatem o końcu wątku | `Assert.True(…WaitOne(10 s), "…")` |
| `OpenThread` zawodzi | Uchwyt nieważny | Test czerwony z kodem błędu Win32 | Asercja na `IsInvalid` z `GetLastWin32Error()` |

</intent-contract>

## Code Map

- `tests/MediaStation.App.Tests/SingleInstanceTests.cs:63-87` -- `An_abandoned_mutex_is_taken_with_a_warning`: `keepOpen` (linia 68), wątek `dead` z `keepOpen.WaitOne()` (69), `dead.Join()` (71), potem `TryAcquire` (74). Tu dochodzi uchwyt wątku systemu i czekanie na niego między `Join()` a `TryAcquire`.
- `tests/MediaStation.App.Tests/SingleInstanceTests.cs:12` -- `UniqueName()`: zostaje bez zmian.
- `tests/MediaStation.App.Tests/SingleInstanceTests.cs:89-128` -- `Release` i `OwnerThread`: bez zmian; nowe deklaracje P/Invoke i klasa pomocnicza (np. `private sealed class ThreadExitHandle : WaitHandle`) mogą stać obok nich.
- `src/MediaStation.App/SingleInstance.cs:40-68` -- `TryAcquire(ILog, string, out Mutex?)`: `WaitOne(0)` = false → `return false` bez wpisu; `AbandonedMutexException` → `mutexAbandoned`. Tylko do odczytu.
- `tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj` -- `net10.0-windows`, `AllowUnsafeBlocks` = true, CsWin32 z `NativeMethods.txt`. Tylko do odczytu; P/Invoke w pliku testu, bez CsWin32.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:3836-3846` -- wpis DW-348 (`status: open`, `reason` z hipotezą nazwy). Konwencja zamknięcia przez budowę: `status: done <data>`, linia `resolution: … [ticket <ref>, <data> (auto)]` i linia `Update <data> (auto), … [ticket <ref>], ran on <maszyna>: zamknięte.` (wzór: DW-295 linie 3312-3315, DW-339 linia 3750).

## Tasks & Acceptance

**Execution:**
- [ ] `tests/MediaStation.App.Tests/SingleInstanceTests.cs` -- w `An_abandoned_mutex_is_taken_with_a_warning` wątek `dead` najpierw otwiera uchwyt swojego wątku systemu (`OpenThread(SYNCHRONIZE = 0x00100000, false, GetCurrentThreadId())`), potem woła `keepOpen.WaitOne()`; test po `Join()` sprawdza, że uchwyt jest ważny, i czeka na niego do 10 s z komunikatem asercji, a potem woła `TryAcquire`. Komentarz w kodzie (po angielsku) przy czekaniu mówi, dlaczego `Join()` nie wystarcza; komentarz `<summary>` klasy zostaje bez zmian -- usuwa wyścig `Join()` z końcem wątku systemu.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- wpis DW-348: `status: done 2026-12-02`, linia `resolution:` z ustaloną przyczyną (wyścig `Join()` z końcem wątku systemu; hipoteza nazwy obalona, bo test już miał GUID) i poprawką [ticket 2.3, 2026-12-02 (auto)], linia `Update 2026-12-02 (auto), Dev 2.3 [ticket 2.3], ran on …: zamknięte.` z nazwą maszyny ustaloną poleceniem z `AGENTS.md` („Current machine”, np. `ALDER (B760 Pro RS/D4, Windows 11 Home)`) i z dowodem (5 z 5 pełnych biegów). Nie zmieniaj innych wpisów (DW-405 zostaje otwarty) -- ticket zapisuje przyczynę w rejestrze.

**Acceptance Criteria:**
- Given gałąź z poprawką, when pełny `dotnet test --filter "Category!=Desktop"` biegnie 5 razy z rzędu bez zmiany kodu między biegami, then każdy bieg kończy się kodem 0, a plan ma 5 kodów wyjścia, ścieżki logów i commit.
- Given gałąź z poprawką, when `SingleInstanceTests` biegną osobno 5 razy, then 5 z 5 biegów ma kod 0 i 4 testy zielone.
- Given diff od `baseline_revision`, when czytasz `SingleInstanceTests.cs`, then test porzuconego mutexu ma unikalną nazwę na przypadek i czeka na koniec wątku systemu, który porzuca mutex, przed `TryAcquire` i asercjami.
- Given diff od `baseline_revision`, when `git diff --stat c0b5c1c266b9bbc2e8d5722e46a1038ef3b8373f -- ':(exclude)_bmad-output/initiative-headless-tests'`, then pokazuje tylko `tests/MediaStation.App.Tests/SingleInstanceTests.cs` i `_bmad-output/initiative-mediastation-mvp/deferred-work.md`.
- Given `deferred-work.md`, when czytasz DW-348, then ma `status: done 2026-12-02`, ustaloną przyczynę i odwołanie do ticketu 2.3.

## Implementation Notes

Dev 2.3, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), 2026-12-02, baseline `c0b5c1c266b9bbc2e8d5722e46a1038ef3b8373f`.

- Zmiana kodu: `tests/MediaStation.App.Tests/SingleInstanceTests.cs`, commit `eb727585c2a4ef2c5292e59d6d4b9ea127462b89`. Wątek `dead` otwiera `OpenThread(SYNCHRONIZE)` na swój wątek systemu (`DllImport` w pliku testu), test po `Join()` sprawdza `IsInvalid` (kod `Marshal.GetLastWin32Error()` w komunikacie) i czeka na uchwyt do 10 s (`ThreadExitHandle : WaitHandle`, zwalniany przez `using`). Nazwa mutexu, asercje i trzy pozostałe testy bez zmian; `SingleInstance.cs`, `NativeMethods.txt` i `.csproj` bez zmian.
- `dotnet build MediaStation.slnx`: kod 0, 0 błędów (14 ostrzeżeń, żadne z `SingleInstanceTests.cs`); commit `eb72758`.
- `dotnet test --filter "Category!=Desktop"`, 5 biegów z rzędu na commicie `eb72758`, bez zmiany kodu między nimi:

| Bieg | Kod wyjścia | Log | Czerwony test |
|------|-------------|-----|---------------|
| 1 | 0 | `%TEMP%\mediastation-briefs\2.3-dev-test-1.log` | brak |
| 2 | 0 | `%TEMP%\mediastation-briefs\2.3-dev-test-2.log` | brak |
| 3 | 2 | `%TEMP%\mediastation-briefs\2.3-dev-test-3.log` | `MediaStation.Core.Tests.NativeAppHostTests.A_probe_racing_a_start_gives_one_session_and_no_process_start` (DW-395) |
| 4 | 0 | `%TEMP%\mediastation-briefs\2.3-dev-test-4.log` | brak |
| 5 | 2 | `%TEMP%\mediastation-briefs\2.3-dev-test-5.log` | `MediaStation.Core.Tests.SupervisorRunTests.A_wrong_file_is_unreadable_at_once_and_three_failed_starts_give_only_the_backoff_and_no_rollback` (`reason: "badFailedStarts"`, `SupervisorRunProbationFileTests.cs:483`) |

  `SingleInstanceTests` nie jest czerwony w żadnym z 5 biegów (żaden log go nie wymienia). Biegi 3 i 5 mają po jednym innym czerwonym teście (5759 testów, 1 porażka).
- `dotnet test --project tests/MediaStation.App.Tests --filter "FullyQualifiedName~SingleInstanceTests&Category!=Desktop"`, 5 biegów, commit `eb72758`: kod 0 w każdym, 4 z 4 zielone (logi `%TEMP%\mediastation-briefs\2.3-dev-si-<k>.log`, k = 1..5).
- Wynik: pierwsze kryterium akceptacji (5 z 5 pełnych biegów z kodem 0) niespełnione z powodu innych testów, których ticket nie wolno zmieniać. Wpis DW-348 w `deferred-work.md` NIE jest zamknięty (brak dowodu 5 z 5); decyzja należy do Ticket Leada.
- Pozycje żywe: `not-applicable`, powód `live checks off`.

## Plan Change Log

## Review Triage Log

## Design Notes

Dowód przyczyny (plan, ran on ALDER, B760 Pro RS/D4, Windows 11 Home, 2026-12-02): skrypt poza repo `%TEMP%\dw348-repro\repro.cs` (`dotnet run repro.cs -- <n>`, .NET 10.0.402) powtarza wzór testu: mutex o nazwie GUID, wątek z `WaitOne()`, `Join()`, potem próba `WaitOne(0)` drugiego uchwytu. Wyniki bez obciążenia: n = 5000: sam `Join()` 2 porażki, czekanie na uchwyt wątku systemu 0; n = 30000: sam `Join()` 3 porażki, czekanie na uchwyt 0. Porażka to `WaitOne(0)` = false, tak jak `taken` = false w teście. W pełnym biegu (wiele testów naraz) okno jest szersze, stąd porażki w biegach scalenia.

Dlaczego uchwyt otwiera sam wątek: po końcu wątku jego id może dostać inny wątek, więc `OpenThread` z zewnątrz po `Join()` może otworzyć zły wątek albo nic. Uchwyt otwarty przez żywy wątek trzyma obiekt wątku; jądro sygnalizuje go po porzuceniu mutexów wątku.

Szkic (do dostosowania):

```csharp
SafeWaitHandle? exit = null;
var dead = new Thread(() =>
{
    exit = Native.OpenThread(Synchronize, false, Native.GetCurrentThreadId());
    keepOpen.WaitOne();
});
dead.Start();
dead.Join();
using var exited = new ThreadExitHandle(exit!); // WaitHandle subclass over the thread handle
Assert.True(exited.WaitOne(TimeSpan.FromSeconds(10)), "the abandoning thread did not end");
```

## Verification

Zapisz każdy bieg w `## Implementation Notes`: komendę jak uruchomiona, kod wyjścia, commit, ścieżkę logu i nazwę każdego czerwonego testu. Pełny wynik każdego pełnego biegu idzie do pliku logu, który podaje brief budowy (domyślnie `%TEMP%\mediastation-briefs\2.3-dev-test-<k>.log`, k = 1..5).

**Commands:**
- `dotnet build MediaStation.slnx` -- expected: kod 0, 0 błędów.
- `dotnet test --filter "Category!=Desktop"` (z katalogu głównego repo, 5 razy z rzędu, bez zmiany kodu między biegami; wyjątek od reguły „raz” z ticketu) -- expected: kod 0 w każdym z 5 biegów, 0 porażek.
- `dotnet test --project tests/MediaStation.App.Tests --filter "FullyQualifiedName~SingleInstanceTests&Category!=Desktop"` (5 razy) -- expected: kod 0 w każdym biegu, 4 testy zielone.
- `git diff --stat c0b5c1c266b9bbc2e8d5722e46a1038ef3b8373f -- ':(exclude)_bmad-output/initiative-headless-tests'` -- expected: tylko `SingleInstanceTests.cs` i `deferred-work.md`.

**Manual checks (if no CLI):**
- Czytanie diffu `SingleInstanceTests.cs`: unikalna nazwa na przypadek, czekanie na uchwyt wątku systemu przed `TryAcquire`, limit 10 s, zwolnienie uchwytu.

**Live (not-applicable: live checks off):**
- Brak żywych punktów w tickecie; każdy punkt żywy jest `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: ready-for-dev (halt po planowaniu, zgodnie z poleceniem `2.3 full. Halt after planning.`). Sesja planu ran on ALDER (B760 Pro RS/D4, Windows 11 Home), 2026-12-02, na `c0b5c1c266b9bbc2e8d5722e46a1038ef3b8373f`. Bez zmian kodu i bez biegów `dotnet test` w tej sesji (brak logów `2.3-plan-test-<k>.log`, brak czerwonych testów do zapisania). Przyczyna DW-348 ustalona skryptem poza repo (Design Notes): opis DW zakładał wspólną nazwę mutexu, ale test już ma GUID; przyczyną jest wyścig `Thread.Join()` z końcem wątku systemu.

Status: blocked (Dev 2.3, ran on ALDER, 2026-12-02). Poprawka testu jest w commicie `eb727585c2a4ef2c5292e59d6d4b9ea127462b89`. `SingleInstanceTests` zielone w 5 z 5 pełnych biegów i w 5 z 5 biegach osobnych. Pełne biegi 3 i 5 są czerwone przez inne testy (DW-395 `NativeAppHostTests`, `SupervisorRunTests` `badFailedStarts`), więc kryterium „5 z 5 kodów 0” nie jest spełnione. Wpis DW-348 w `deferred-work.md` nie jest zamknięty. Szczegóły: `## Implementation Notes`.

Status: done (Ticket Lead, 2026-12-02 (auto), ran on ALDER). Epic Lead accepted the fix and Sofia relaxed verify (1) on master (d8fd52f): no run of the 5 may be red because of `SingleInstanceTests`; other red tests are named and tracked in their own DW entries. Verification record: `dotnet build` exit 0. Five full runs `dotnet test --filter "Category!=Desktop"` on `eb72758`: runs 1, 2, 4 exit 0; run 3 exit 2 only through `NativeAppHostTests.A_probe_racing_a_start_gives_one_session_and_no_process_start` (DW-395); run 5 exit 2 only through `SupervisorRunTests.A_wrong_file_is_unreadable_at_once_and_three_failed_starts_give_only_the_backoff_and_no_rollback` (DW-406). `SingleInstanceTests` green in 5 of 5 full runs and 5 of 5 separate runs. So the relaxed verify (1) is met. Live items: `not-applicable`, reason `live checks off`. Logs: `%TEMP%\mediastation-briefs\2.3-dev-test-1..5.log`.
