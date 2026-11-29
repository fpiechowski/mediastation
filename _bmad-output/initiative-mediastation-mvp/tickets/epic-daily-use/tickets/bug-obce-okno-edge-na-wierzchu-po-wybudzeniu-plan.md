---
title: 'Po wybudzeniu na wierzchu jest obce okno Edge zamiast ekranu głównego'
type: bugfix
ticket: '13'
created: '2026-11-29'
status: built
baseline_revision: '3d73a6f992fa6a4dc7ba4117516e2b2fc2b0163d'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: [oversized]
deferred:
  - summary: >-
      Kolejność wybudzenie → obce okno nie jest ustalona: jedno `ShowShell` przy wybudzeniu pomoże tylko wtedy, gdy obce okno pojawi się przed nim.
    evidence: |-
      Źródło okna z kryterium 1 biletu nadal nie jest znane. Test pętli wstawia obce okno po wyniku `ShowShell` z wybudzenia, a Home przywraca shell w każdej kolejności.
      Rozstrzygną to cykle uśpienia na UM760 z zapisem procesów Edge (kryteria 1 i 4 biletu, `not-applicable`: `live checks off`).
    location: >-
      src/MediaStation.Core/Orchestrator/Orchestrator.Startup.cs:94
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Problem:** `Orchestrator.OnSystemResumed` (`Orchestrator.Startup.cs:94-130`) wysyła `ShowShell` tylko wtedy, gdy aplikacja jest w `Foreground` ze znanym `Hwnd`. Po wybudzeniu w trybie `shell` shell nie wraca na wierzch, więc obce okno (Edge „Nowa karta”, bilet 24) zostaje nad ekranem głównym. AD-10 („Wybudzenie z Modern Standby”) mówi: Orchestrator przechodzi na ekran główny.

**Approach:** Decision (2026-11-29 (auto), Plan 14.13): każde wybudzenie bez aplikacji w `Foreground` wysyła jeden `ShowShell`, przed `RenewSession`, bez routingu i bez zmiany stanów. Ścieżka z aplikacją w `Foreground` zostaje bez zmian. Home nad obcym oknem już dziś wysyła `ShowShell`; nowy test pętli przypina całą sekwencję wybudzenie → obce okno → Home.

## Boundaries & Constraints

**Always:** Ścieżka wybudzenia z `Foreground` (web: termin `pause`, `ShowShell`, routing; inne: `MuteProcessTree`, `MinimizeWindow`, `ShowShell`, routing) daje te same komendy co dziś. `RenewSession` dostają te same aplikacje, w kolejności `apps.json`, po `ShowShell`. Nowe `transitionId` i `focusRequest{default}` jak dziś. Spóźnione okno `Starting` dostaje kompensację jak dziś. Otwarta OSK shella zostaje (bez `HideOsk`, `shellOsk` bez zmiany). CRLF w plikach, które go mają.

**Never:** Zmiana AD-8, AD-10, AD-15 ani kontraktów (`Contracts`). Routing (`SetInputRouting`) i `MinimizeWindow` okien `Background` przy wybudzeniu w trybie `shell`. Zmiana ścieżki `Foreground` bez `Hwnd` (bez `ShowShell`, jak dziś). Zmiana `OnHome`, `WindowCommandExecutor`, BrowserHost. Uruchamianie aplikacji, Edge, `tools/check-*` na żywo, testów `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Nic nie biegnie | wszystkie `NotRunning`; `SystemResumed` | `[ShowShell]`; snapshot z nowym `seq` | — |
| Home przed uśpieniem | `netflix` web i `plex` w `Background` | `[ShowShell, RenewSession(netflix)]`; bez `MinimizeWindow` i routingu | — |
| Start w trakcie | `netflix` w `Starting` | `[ShowShell]`; późny `AppWindowAttached` dostaje kompensację (mute, minimize) bez `ActivateWindow` | timeout `Starting` biegnie dalej |
| `Failed` / `Stopping` | `netflix` w `Failed` albo `Stopping` | `[ShowShell]`, bez `RenewSession`; stan bez zmiany | — |
| OSK shella otwarta | tryb `osk`, nic w `Foreground` | `ShowShell`; bez `HideOsk`; `shellOsk` true | — |
| Czekające opuszczenie | Home z web, `pause` bez odpowiedzi; `SystemResumed` | `CancelTimer`, reszta opuszczenia, potem `ShowShell`, `RenewSession` | późna odpowiedź `StaleAnswer` |
| Z `Foreground` | `netflix` w `Foreground` z `Hwnd` | komendy jak dziś | — |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Orchestrator/Orchestrator.Startup.cs:94-130` -- `OnSystemResumed`: jedyna zmiana kodu. Dodać gałąź „brak `Foreground`” z `commands.Add(new ShowShell(NextCmdId()))` przed pętlą `RenewSession`. Uaktualnić `<summary>` (zdanie „Gdy nic nie jest w `Foreground`, komendy okienkowe i routing nie lecą” jest teraz fałszywe).
- `src/MediaStation.Core/Orchestrator/Orchestrator.Home.cs:184-217` -- `OnHome`: wzór (Home w `Starting` i w trybie `shell` wysyła `ShowShell`). Tylko do odczytu.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Foreground.cs` -- `ShowShell` to `WindowCommand`: blokuje ocenę do wyniku, obce okno nie daje przełączenia (`WouldSwitch` = false). Tylko do odczytu.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Leave.cs:57-86` -- `EndLeavesBeforeDecision`: wybudzenie kończy czekające opuszczenie przed własnymi komendami. Tylko do odczytu.
- `src/MediaStation.App/Platform/Window/WindowCommandExecutor.cs:220-252` -- `ShowShellWindow`: przy shellu już na wierzchu bez odblokowania; log `windowCommand {type: ShowShell, result: completed}`. OSK ma `HWND_TOPMOST`, więc zostaje nad shellem. Tylko do odczytu.
- `tests/MediaStation.Core.Tests/OrchestratorStartupTests.cs:98-269` -- testy, które dziś przypinają brak `ShowShell`: `System_resumed_with_nothing_running_...` (106), `System_resumed_from_home_renews_only_the_web_app` (158), `System_resumed_renews_web_apps_in_apps_json_order_...` (179), `System_resumed_while_app_is_starting_...` (197, numery `cmdId` kompensacji +1), `System_resumed_does_not_renew_web_app_that_is_failed_or_stopping` (263).
- `tests/MediaStation.Core.Tests/OrchestratorLoopTests.cs` -- wzór pętli z logiem: `Settled_foreground_logs_switch_and_failed_transition` (701), `FixedForegroundLookup` (1061), `OrchestratorActionSink` z Home (1832), `TwoApps()` (2055).
- Inne testy z `SystemResumed`, które mogą się zmienić tylko przez nowy `ShowShell` lub przesunięte `cmdId`: `OrchestratorStopTests.cs:184`, `OrchestratorLeaveTests.cs:260` (`AssertTail`) i `:395`, `OrchestratorOskNoFieldTests.cs:259`.

## Tasks & Acceptance

**Execution:**
- [x] `tests/MediaStation.Core.Tests/OrchestratorLoopTests.cs` -- nowy test `Wake_in_shell_mode_shows_the_shell_and_home_over_a_foreign_window_shows_it_again`: pętla z `RecordingLog`, `FakeTimeProvider` i `FixedForegroundLookup(shell: 0x500)`; start bez żywych aplikacji (`TwoApps()`); `SystemResumed` → `ShowShell` w dispatch, potem `CommandCompleted`; `ForegroundChanged(0x900, 15620)` → log `foregroundChanged owner=foreign`, `TimerElapsed` timera `foreground` → brak `foregroundSwitch`; Home z pilota przez `OrchestratorActionSink` → log `action` (Home) i drugi `ShowShell`; `CommandCompleted`, `ForegroundChanged(0x500, …)` → log `owner=shell`; stany aplikacji bez zmiany, brak `SetInputRouting` po starcie -- test regresji całej sekwencji (kryterium 2 i 3 biletu).
- [x] `tests/MediaStation.Core.Tests/OrchestratorStartupTests.cs` -- zmienić 5 testów z Code Map na oczekiwany `ShowShell` (nazwa i `<summary>` każdego mówią o `ShowShell`, nowe `cmdId`); dodać `[Theory]` stanów `NotRunning`, `Background`, `Starting`, `Stopping`, `Failed`: dokładnie jeden `ShowShell`, brak `SetInputRouting` i `MinimizeWindow` -- przypina macierz.
- [x] Dowód „pada przed poprawką”: uruchomić oba pliki testów na bazie, przed zmianą `Orchestrator.Startup.cs`; zapisać polecenie, exit i commit.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Startup.cs` -- zmiana z Code Map i `<summary>` -- zachowanie z AD-10.
- [x] Testy z ostatniego punktu Code Map i każdy inny, który pada tylko przez nowy `ShowShell` lub przesunięte `cmdId` -- poprawić oczekiwania; każda inna porażka to błąd poprawki, nie testu.

**Acceptance Criteria:**
- Given Orchestrator bez aplikacji w `Foreground` (`netflix` w `Background`), when przychodzi `SystemResumed`, then dispatch ma jeden `ShowShell` przed `RenewSession(netflix)` i nie ma `SetInputRouting` ani `MinimizeWindow`.
- Given pętla Orchestratora po wybudzeniu, a na wierzchu obce okno (`foregroundChanged owner=foreign`, ustalone bez `foregroundSwitch`), when użytkownik wciska Home na pilocie, then log ma `action` z Home, dispatch ma `ShowShell`, a po jego wyniku log ma `foregroundChanged owner=shell`.
- Given kod bazy `3d73a6f9`, when biegną nowe i zmienione testy wybudzenia, then padają (brak `ShowShell`); po poprawce przechodzą.
- Given aplikacja w `Foreground` ze znanym `Hwnd`, when przychodzi `SystemResumed`, then komendy są takie jak dziś (`System_resumed_from_foreground_...` bez zmian).

## Implementation Notes

Dev 14.13, 2026-11-29 (auto), maszyna UM760 (MEDIASTATION, F7BSI, EliteMini Series), baza `3d73a6f9`.

- `Orchestrator.Startup.cs`: `OnSystemResumed` wysyła jedno `ShowShell` przed pętlą `RenewSession`, gdy żadna aplikacja nie jest w `Foreground`. Gałąź `Foreground` z `Hwnd` bez zmian. `Foreground` bez `Hwnd` zostaje bez komend okiennych (test przypina to wprost). Uaktualniony `<summary>`; nowy komentarz kodu po angielsku.
- Nowy test pętli `Wake_in_shell_mode_shows_the_shell_and_home_over_a_foreign_window_shows_it_again` w `OrchestratorLoopTests.cs`: wybudzenie → `ShowShell`, obce okno → `foregroundChanged owner=foreign` bez `foregroundSwitch`, Home → drugie `ShowShell`, `foregroundChanged owner=shell`. Bez zmiany stanów aplikacji, bez nowego `SetInputRouting`.
- `OrchestratorStartupTests.cs`: 5 testów z Code Map dostało `ShowShell` i nowe `cmdId`; nowy `[Theory]` na pięć stanów (`NotRunning`, `Background`, `Starting`, `Stopping`, `Failed`); nowy test `Foreground` bez `Hwnd`.
- `OrchestratorStopTests.cs` (`Restart_decided_before_home_or_wake_in_stopping_loses_its_window`) i `OrchestratorLeaveTests.cs` (`Wake_in_background_renews_...`) padały tylko przez nowe `ShowShell`; poprawione oczekiwania. `OrchestratorLeaveTests`: nowy test wybudzenia nad czekającym opuszczeniem. `OrchestratorOskNoFieldTests`: asercja `ShowShell` przy otwartej OSK.
- Dowód „pada przed poprawką”: patrz `## Verification`. Dwa testy poza listą z planu (`OrchestratorLeaveTests:260` `AssertTail`, `OrchestratorOskNoFieldTests:259`) przeszły bez zmian; asercje `ShowShell` dodane po review.
- Żywe punkty (kryteria 1 i 4 biletu, kryterium 2 z prawdziwym pilotem): `not-applicable`, powód `live checks off`.

## Plan Change Log

## Review Triage Log

### 2026-11-29 — Review pass
- verdicts: 25 findings — high 0, medium 2, low 20, false 1, maybe-false 2
- findings:
  - `[low]` `[patch]` Blind Hunter: nowy komentarz w kodzie po polsku, reguła mówi: kod i komentarze po angielsku — komentarz w `Orchestrator.Startup.cs` przetłumaczony; istniejące polskie `<summary>` zostają (plik jest polski, zmiana języka nie jest mała).
  - `[low]` `[reject]` Blind Hunter: plan sam sobie przeczy (`Auto Run Result` „ready-for-dev”, pola wyboru puste) — naprawa to edycja planu tej budowy; plan jest zapisywany w Finalize.
  - `[low]` `[reject]` Blind Hunter: brak zapisu dowodu „pada przed poprawką” — jw.; zapis w `## Verification`.
  - `[low]` `[patch]` Blind Hunter: wiersze macierzy bez testu (OSK, czekające opuszczenie, `Foreground` bez `Hwnd`) — dodane: asercja `ShowShell` w teście OSK, `Wake_over_a_waiting_leave_...`, `System_resumed_from_foreground_without_hwnd_...`. Zachowanie było poprawne, brakowało straży.
  - `[low]` `[patch]` Blind Hunter: `[Theory]` słabszy niż macierz — dodane: `RenewSession` tylko dla `background`, stan aplikacji bez zmiany.
  - `[low]` `[patch]` Blind Hunter: licznik `SetInputRouting` w teście pętli liczony po partii wybudzenia — baza liczona przed `SystemResumed` (po dwóch `ProbeExisting`).
  - `[false]` `[reject]` Blind Hunter: znacznik `CdpLost("nieznana")` łączy test z obcym handlerem — te same znaczniki używają istniejące testy pętli (`Normal_results_of_launch_and_home_...`); test przechodzi bez wpisów `Warn`. Brak przypadku `CommandFailed` dla `ShowShell` nie jest w intencji biletu.
  - `[low]` `[reject]` Blind Hunter: zakodowane na sztywno `cmdId` i `shift` — styl istniejących testów tych plików; wyprowadzanie id dodałoby złożoność bez nazwanej szkody.
  - `[low]` `[reject]` Blind Hunter: przebieg przed poprawką łamie „raz `dotnet test`” — wymaga go sam plan (`## Verification`); zawężony przebieg dwóch klas jest zapisem dowodu, nie drugim pełnym przebiegiem.
  - `[medium]` `[patch]` Edge Case Hunter: test pętli bierze listę timerów `foreground` zaraz po logu `foregroundChanged`; pętla loguje przed dispatch, więc lista może być pusta i brak `foregroundSwitch` przechodzi pusto — `WaitFor` na timer `foreground`, potem `TimerElapsed` (wzór `Settled_foreground_logs_...`).
  - `[low]` `[patch]` Edge Case Hunter: test pętli nie sprawdza „stany aplikacji bez zmiany” — snapshoty zbierane, asercja `NotRunning` dla obu aplikacji.
  - `[low]` `[patch]` Edge Case Hunter: wiersze macierzy „czekające opuszczenie” i „OSK” bez asercji `ShowShell` — jak wyżej (test OSK i nowy test opuszczenia).
  - `[low]` `[patch]` Edge Case Hunter: ścieżka `Foreground` bez `Hwnd` bez testu (decyzja planu) — jak wyżej.
  - `[medium]` `[patch]` Verification Gap: ten sam wyścig timera w teście pętli — jak wyżej (wspólna przyczyna z Edge Case Hunter).
  - `[low]` `[patch]` Verification Gap: brak testu wybudzenia z `Foreground` bez `Hwnd` — jak wyżej (nowy test w `OrchestratorStartupTests`, `ClearHwnd` refleksją).
  - `[low]` `[reject]` Verification Gap, inne: plan niespójny z diffem — jak drugi wiersz.
  - `[low]` `[reject]` Verification Gap, inne: `const int shift` w teście Stop zostaje stałą — usunięcie zmieniłoby wszystkie liczby; nazwa tłumaczy, skąd bierze się przesunięcie.
  - `[low]` `[reject]` Intent Alignment: `WindowCommandExecutor` nie jest ćwiczony, testy sprawdzają tylko dispatch — kryterium 2 z prawdziwym oknem to żywy punkt (`not-applicable`: `live checks off`), idzie do odbioru epiki; zmiana nie dotyka wykonawcy.
  - `[low]` `[reject]` Intent Alignment: wpisy logu z kryterium 2 w teście są wstrzyknięte — pętla loguje `action` i `foregroundChanged` z własnej logiki; `windowCommand ... completed` należy do wykonawcy (żywy punkt).
  - `[low]` `[reject]` Intent Alignment: obce okno wstrzyknięte, hak foregroundu nie ćwiczony — hak ma własne testy; ta zmiana go nie dotyka.
  - `[maybe-false]` `[defer]` Intent Alignment: jedno `ShowShell` przy wybudzeniu pomoże tylko wtedy, gdy obce okno pojawi się przed nim — nie wiadomo, w jakiej kolejności; rozstrzygnie to zapis cykli uśpienia na UM760 (kryteria 1 i 4 biletu). Wpis w `deferred`.
  - `[low]` `[reject]` Intent Alignment: część „Home” sekwencji przechodziłaby też przed poprawką — tak jest zaplanowane; kryterium 3 pada przez krok wybudzenia, a Home przypina całość sekwencji.
  - `[low]` `[reject]` Intent Alignment: zmiana szersza niż objaw (także `Starting`, `Stopping`, `Failed`) — to decyzja planu z AD-10 (2026-11-29 (auto)); bilet nie zakłada konkretnej poprawki.
  - `[maybe-false]` `[defer]` Intent Alignment: źródło obcego okna (kryterium 1) nadal nieznane — jak wyżej, wspólny wpis `deferred`; kryteria 1 i 4 są `not-applicable`.
  - `[low]` `[reject]` Intent Alignment: plan niespójny z diffem — jak drugi wiersz.

## Design Notes

Decision (2026-11-29 (auto), Plan 14.13): bez routingu, bo tryb jest już `shell`, a nowe `epoch` to zbędny krok InputHub. Bez `MinimizeWindow` okien `Background` (droga Home, DW-41): shell na wierzchu i tak je zakrywa, a bilet prosi tylko o `ShowShell`. `ShowShell` także w `Starting`, `Stopping` i `Failed`, tak jak Home w `Starting`: wybudzenie to decyzja o ekranie głównym (AD-10). `Foreground` bez `Hwnd` zostaje jak dziś: aplikacja zostaje na pierwszym planie, więc `ShowShell` bez routingu dałby niespójny stan.

Decision (2026-11-29 (auto), Plan 14.13): kryteria 1 i 4 biletu (cykle uśpienia na UM760, źródło obcego okna) i kryterium 2 z prawdziwym pilotem są `not-applicable`, powód `live checks off`; idą do odbioru epiki na UM760. Bez wpisu rejestru (wpis 13 to mówi).

## Verification

Plan napisany na UM760 (MEDIASTATION, F7BSI, EliteMini Series).

**Commands:**
- Dowód „pada przed poprawką”: `dotnet test tests/MediaStation.Core.Tests --filter "(FullyQualifiedName~OrchestratorStartupTests|FullyQualifiedName~OrchestratorLoopTests)&Category!=Desktop"` przed zmianą `Orchestrator.Startup.cs` -- expected: exit różny od 0; czerwone tylko testy wybudzenia bez `Foreground` i nowy test pętli.
- `dotnet build` (rozwiązanie) -- expected: exit 0, bez nowych ostrzeżeń.
- `dotnet test --filter "Category!=Desktop"`, raz -- expected: exit 0 (znany flake DW-348 porównać z `master`).

**Zapis przebiegów** (Dev 14.13, 2026-11-29, ran on UM760 MEDIASTATION / F7BSI / EliteMini Series):
- Przed poprawką: `dotnet test tests/MediaStation.Core.Tests --filter "(FullyQualifiedName~OrchestratorStartupTests|FullyQualifiedName~OrchestratorLoopTests)&Category!=Desktop"` na `1adc84a1` z nowymi testami w drzewie (zacommitowane potem jako `d001fdf3`), kod `Orchestrator.Startup.cs` bez zmian -- exit 2, 92 testy, 12 czerwonych: 4 przypięte testy wybudzenia (nic nie biegnie, z Home, kolejność `apps.json`, Start w trakcie), 2 przypadki `failed`/`stopping`, 5 przypadków nowego `[Theory]` i nowy test pętli (czeka na `ShowShell`). Żaden inny test nie był czerwony.
- Po poprawce: to samo polecenie na `b850a8a3` (poprawka) z testami `d001fdf3` -- exit 0, 92 zielone.
- `dotnet test --filter "Category!=Desktop"` (całość) na `b850a8a3`: exit 2, 2 czerwone testy: `OrchestratorStopTests.Restart_decided_before_home_or_wake_in_stopping_loses_its_window` i `OrchestratorLeaveTests.Wake_in_background_renews_and_the_ready_session_gets_pause_without_a_deadline`; oba padały tylko przez nowe `ShowShell`, oczekiwania poprawione w `9f3967d3`.
- Na `9f3967d3`: `dotnet build` -- exit 0, 0 błędów, 10 ostrzeżeń (wszystkie sprzed zmiany: `ApplyVersionRequestWatcherTests`, `PointerInputTests`, `ReadinessSignalTests`, `OrchestratorLoopTests` linie 2172–2181). Pełny `dotnet test --filter "Category!=Desktop"`: pierwszy przebieg exit 2 z jednym czerwonym testem w `MediaStation.App.Tests`, którego nazwy nie zapisałem (wynik obcięty); `MediaStation.App.Tests` puszczone potem cztery razy osobno -- zawsze exit 0, 250 zielonych; drugi pełny przebieg na `9f3967d3` -- exit 0, 5379 zielonych. Podejrzany flake DW-348 (`SingleInstanceTests`), niepotwierdzony nazwą; nie wiąże się z `MediaStation.Core`.
- Po poprawkach z review (drzewo = `adb4c1c0`, zacommitowane po przebiegu): `dotnet build` -- exit 0, 0 błędów, 5 ostrzeżeń (wszystkie sprzed zmiany); `dotnet test --filter "Category!=Desktop"` -- exit 0, 5381 zielonych, 0 czerwonych, 0 pominiętych.
- Audyt macierzy I/O: każdy wiersz ma test, który biegł i przeszedł: „Nic nie biegnie” (`System_resumed_with_nothing_running_shows_shell_...`), „Home przed uśpieniem” (`..._from_home_shows_shell_and_renews_only_the_web_app`), „Start w trakcie” (`..._while_app_is_starting_shows_shell_...`), „Failed / Stopping” (`..._shows_shell_but_does_not_renew_..._failed_or_stopping`), „OSK shella otwarta” (`A_resume_over_the_open_home_screen_keyboard_keeps_it_...`), „Czekające opuszczenie” (`Wake_over_a_waiting_leave_ends_it_then_shows_the_shell_once_and_renews`, `New_decision_first_...[wybudzenie]`), „Z `Foreground`” (`System_resumed_from_foreground_...` bez zmian).

**Live (not-applicable: live checks off):**
- Kilka cykli uśpienia i wybudzenia na UM760 z zapisem procesów Edge; proces i linia poleceń obcego okna (kryterium 1 biletu) -- `not-applicable`, powód `live checks off`.
- Home z prawdziwego pilota nad obcym oknem po wybudzeniu; log `action home`, `windowCommand ShowShell completed`, `foregroundChanged owner=shell` (kryterium 2 biletu) -- `not-applicable`, powód `live checks off`.
- 10 cykli bez reprodukcji i okno Edge otwarte celowo przed uśpieniem (kryterium 4 biletu) -- `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: built. Dev 14.13, 2026-11-29 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Baza `3d73a6f992fa6a4dc7ba4117516e2b2fc2b0163d`.

**Zmiana.** Każde wybudzenie bez aplikacji w `Foreground` wysyła jedno `ShowShell` przed `RenewSession`, bez routingu i bez minimalizacji (AD-10, AD-8/15 bez zmian). Ścieżka z aplikacją w `Foreground` jest taka jak była.

**Pliki.**
- `src/MediaStation.Core/Orchestrator/Orchestrator.Startup.cs` -- gałąź „brak `Foreground`” w `OnSystemResumed`, nowy `<summary>`.
- `tests/MediaStation.Core.Tests/OrchestratorLoopTests.cs` -- test pętli wybudzenie → obce okno → Home.
- `tests/MediaStation.Core.Tests/OrchestratorStartupTests.cs` -- 5 testów z `ShowShell`, `[Theory]` na pięć stanów, test `Foreground` bez `Hwnd`.
- `tests/MediaStation.Core.Tests/OrchestratorStopTests.cs`, `OrchestratorLeaveTests.cs`, `OrchestratorOskNoFieldTests.cs` -- oczekiwania i straże macierzy.

**Review (thorough, 4 soczewki, 25 uwag).** Poprawki (`patch`): 1 grupa `medium` (wyścig timera w teście pętli), 8 wierszy `low` (komentarz po angielsku, straże wierszy macierzy, mocniejszy `[Theory]`, baza routingu, stany aplikacji). Odroczone: 1 wpis (`deferred`, medium, niezweryfikowany: kolejność wybudzenie → obce okno). Odrzucone: reszta, każda z powodem w `## Review Triage Log` (edycja planu, styl istniejących testów, żywe punkty `not-applicable`, decyzja planu).

**`followup_review_recommended`: false.** Poprawione: `medium` 1 grupa (2 wiersze), `high` 0; próg (`high` albo dwie grupy `medium`) niespełniony.

**Weryfikacja.** Patrz `## Verification`: dowód „pada przed poprawką” (exit 2, 12 czerwonych, same testy wybudzenia), po poprawce zielono; `dotnet build` exit 0; `dotnet test --filter "Category!=Desktop"` exit 0, 5381 zielonych. Żywe punkty (kryteria 1 i 4 biletu, kryterium 2 z prawdziwym pilotem): `not-applicable`, powód `live checks off`, idą do odbioru epiki na UM760.

**Ryzyka.** Źródło obcego okna nadal nieznane. Jedno `ShowShell` przy wybudzeniu nie pomoże, gdy okno pojawi się później; wtedy ratuje Home (test pętli, `OnHome` bez zmian). Pierwszy pełny przebieg testów miał jeden czerwony test w `MediaStation.App.Tests` o nieznanej nazwie; cztery kolejne przebiegi tej biblioteki i oba kolejne pełne przebiegi zielone.
