---
title: 'Test smoke bez watch nie pada pod obciążeniem pełnego dotnet test'
type: 'bugfix'
ticket: '38'
created: '2026-11-08'
status: 'built'
baseline_revision: 'ed6be2c228df7161e697ee7700e16c419097ac09'
route: 'oneshot'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter','edge-case-hunter','verification-gap','intent-alignment']
review_loop_iteration: 0
followup_review_recommended: true
context: []
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** `BrowserHostTests.Smoke_without_watch_fails_at_the_navigation_deadline_and_closes_the_browser` (DW-149) pada w pełnym `dotnet test` pod obciążeniem z `navigationTimeout` zamiast `errorScreen`, więc bramka scalenia `dotnet test` nie odróżnia regresji od szumu (retro R7, A19).

**Approach:** Najpierw odtworzyć porażkę pod obciążeniem CPU na kodzie sprzed zmiany i nazwać przyczynę z dowodem; potem poprawić sam test tak, żeby ekran `error` był obsłużony przez automat, zanim test przesunie zegar do terminu nawigacji, przy tych samych asercjach i z komunikatem porażki, który mówi, co przebieg obsłużył (A25).

</intent-contract>

## Implementation Notes

Maszyna: ran on UM760 (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), 2026-11-08.

Route oneshot: zmiana jednego testu w `tests/MediaStation.Core.Tests/BrowserHostTests.Smoke.cs` (kilkanaście linii), bez kodu produktu.

Diagnoza z czytania kodu (do potwierdzenia odtworzeniem):

- `FakeTransport.PushBinding` (`BrowserHostTests.Support.cs:590`) tylko wkłada wiadomość do kanału; pętla odbioru hosta na innym wątku parsuje `hello`, potem `screen`, i każdy fakt idzie przez `BeforePost` do `SmokeRunner.Post` (`BrowserHostTests.Support.cs:61-65`).
- Runner po `hello` przechodzi w `Navigating` z terminem `now + NavigateTimeout` (`SmokeFlow.cs:355-369`) i tworzy `CancellationTokenSource(delay, time)`, który rejestruje timer w `TimerRecordingTime` (`SmokeRunner.cs:46-52`). `AdvanceTo` czeka tylko na ten timer (`BrowserHostTests.Smoke.cs:43-48`), a nie na ekran.
- Ekran `error` w `Navigating` nie zmienia terminu (`SetNavigationWake`, `SmokeFlow.cs:490-491`), więc nie ma timera, na który test mógłby czekać. Gdy host nie zdążył jeszcze wysłać `screen` do runnera, `Advance` o 60 s budzi automat z `_screen == null` i `WakeNavigating` daje `navigationTimeout` (`SmokeFlow.cs:456-461`). To wyścig w teście.
- Wąskie okno także po wysłaniu ekranu: `ChannelReader.ReadAsync` sprawdza anulowanie przed zdjęciem elementu, więc jeśli test przesunie zegar między utworzeniem terminu a `ReadAsync` runnera, termin wygrywa z ekranem leżącym już w kanale. Samo czekanie na wysłanie ekranu go nie zamyka.
- W produkcie z prawdziwym zegarem termin to 60 s po `hello`; kolejność „ekran w kanale, ale termin pierwszy” zachodzi tylko na samej granicy terminu, więc to nie jest wada kodu smoke (kryterium 4 nie dotyczy, o ile odtworzenie tego nie obali).

Poprawka (test): ekran `error` dochodzi do automatu przed potwierdzeniem startu, a termin nawigacji powstaje dopiero po nim. Test wstrzymuje odpowiedź `Page.navigate` (`HoldMethod`, ten sam seam co `Hello_before_the_navigate_answer_does_not_interrupt_the_start`), wysyła `hello` i `error` w kolejności strony, czeka, aż oba fakty są w kanale runnera (`PostedAll`), przesuwa zegar o 1 s i zwalnia start. `CommandCompleted` przychodzi do kanału za ekranem (FIFO), więc automat ma `error`, zanim nastawi termin `1 s + NavigateTimeout`, na który czeka `AdvanceTo`. Kolejność wynika z kanału, nie z czasu. Asercje bez zmian; komunikat porażki podaje `Failure`, `LastScreen`, `ProfileGate`, kroki i fakty wysłane do runnera. Odrzucone: odczyt prywatnego `_inbox` runnera refleksją (wiąże test z polem prywatnym) i samo czekanie na wysłanie ekranu (zostawia okno z `ReadAsync`).

Wykonanie (2026-11-08, ran on UM760):

- Odtworzenie (kryterium 1): tymczasowy `tests/MediaStation.Core.Tests/ReproDw149.cs` (poza repo, kopia w `%TEMP%\mediastation-7.38-repro\ReproDw149.cs`) z dwoma testami: `Repro_dw149_real_test_in_a_loop` woła prawdziwy test `REPRO_RUNS` razy, `Repro_dw149_instrumented_copy` to kopia ciała sprzed zmiany, która przed `Advance` zapisuje, czy `PageScreenReported` był już w `PostedAll` (czyli w kanale runnera). Obciążenie: 24 procesy `pwsh -Command 'while($true){}'` na 12 rdzeniach. Uruchamiane exe testów xUnit v3 z `-method`, po Release build.
- Przed zmianą (`ed6be2c`): bez obciążenia 0/200 + 0/200; pod obciążeniem pętla 200 w jednym procesie: 1/200 (przebieg 0); 30 świeżych procesów × 3 przebiegi: wariant instrumentowany 30/30 procesów z porażką, prawdziwy test 29/30. Każda porażka w przebiegu 0 procesu (zimny JIT parsowania faktów hosta), zawsze `failure=navigationTimeout lastScreen= screenPostedBeforeAdvance=False`. Przyczyna: wyścig w teście, ekran nie dotarł do runnera przed skokiem zegara o 60 s; pełny `dotnet test` daje to samo przez JIT i obciążenie równoległych klas.
- Kryterium 4 nie dotyczy: automat obsługuje `error` przed terminem, gdy fakt jest w kanale (żadna porażka nie miała ekranu wysłanego przed `Advance`); kod smoke bez zmian.
- Po zmianie, to samo odtworzenie na kodzie końcowym: 30 świeżych procesów × 3 przebiegi 0/30, pętla 200 pod obciążeniem 0/200.
- Kryterium 5: komunikat sprawdzony mutacją (oczekiwane `errorScreenX`, cofnięta): `Failure errorScreen, lastScreen error, profileGate none, steps [window, hello, stop], facts posted [AppWindowAttached, PageHelloAccepted, PageSessionReady, PageScreenReported, CommandCompleted, ProcessExited, CommandCompleted]`; widać też kolejność `PageScreenReported` przed `CommandCompleted`.
- Pierwsza wersja miała asercję z komunikatem po `ExitCode`; przeniesiona przed nią, żeby pierwsza niespełniona asercja mówiła, co obsłużono. Dowody wyżej i niżej są z kodu po tej zmianie (5 pełnych przebiegów z wersji wcześniejszej też dało kod 0, 6. przebieg 2711/2711).
- Pliki: `tests/MediaStation.Core.Tests/BrowserHostTests.Smoke.cs` (test), `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (DW-149 zamknięty), ten plan.

Inne testy smoke z `AdvanceTo` (kryterium 3): w pozostałych termin, na który test czeka, powstaje dopiero po obsłużeniu wysłanego wcześniej ekranu albo odpowiedzi (`nextTick` po `browse`/`profiles`, `settleAt` po ekranie w `Backing`), albo żaden fakt nie konkuruje z terminem (`Hello_before_the_navigate…`, `Smoke_without_hello…`, `Reconnect_…`, `Smoke_stop_floor…`); tylko ten test czeka na termin, którego obsłużony ekran nie zmienia.

## Verification

**Commands:**
- Odtworzenie przed zmianą: tymczasowy test (nie commitowany) powtarzający ciało testu N razy pod obciążeniem CPU wszystkich rdzeni -- expected: ≥ 1 porażka `navigationTimeout`, z zapisem, czy ekran był wysłany do runnera przed `Advance`.
- To samo odtworzenie po zmianie, ta sama liczba powtórzeń -- expected: 0 porażek.
- `dotnet build MediaStation.slnx -c Release`, potem 5 × `dotnet test --solution MediaStation.slnx -c Release --no-build` -- expected: każdy kod 0.

**Wyniki (ran on UM760, 2026-11-08, kod końcowy po poprawkach review):**
- Odtworzenie przed zmianą (`ed6be2c`): 29/30 procesów z porażką `navigationTimeout` (instrumentowane 30/30, `screenPostedBeforeAdvance=False`), pętla 200 w jednym procesie 1/200; po zmianie 0/30 i 0/200. To samo odtworzenie dało 0/30 i 0/200 także na obu wcześniejszych wersjach poprawki (przed przeniesieniem asercji i przed poprawkami review).
- `dotnet build MediaStation.slnx -c Release`: 0 błędów.
- 5 × `dotnet test --solution MediaStation.slnx -c Release --no-build`: kod 0 w każdym, 2711/2711, 55–56 s. Kontrola scalenia (`merge_checks`: `dotnet test`) zielona. Wcześniejsze serie: 5 + 1 przebieg na pierwszej wersji i 5 na wersji przed review, wszystkie kod 0.
- Tło: przebiegi 2–5 szły równolegle z żywą kontrolą `tools/check-netflix-dpad.ps1` innej sesji (inny worktree, prawdopodobnie Build 7.39 albo 7.37) i jej powłokami; przebieg 1 bez niej. W serii przed review żaden z 5 przebiegów nie miał procesów testowych spoza worktree. Obciążenie pod odtworzeniem dawały burnery CPU, nie inne sesje. Ta sesja nie uruchamiała MediaStation, Edge ani `tools/check-*`.

## Review Triage Log

### 2026-11-08 — Review pass
- verdicts: 17 findings — high 0, medium 6, low 9, false 2, maybe-false 0
- findings:
  - `[low]` `[reject]` (blind-hunter) Test z hostem sprawdza teraz `error` przed potwierdzeniem startu, a nie w `Navigating` — prawda, ale ścieżka „`error` w `Navigating`, termin daje `errorScreen`” jest w `SmokeFlowTests.Phases.cs:79` i `:202`, a test hosta w starej kolejności wraca do wyścigu; poprawka to zdanie w planie, więc odrzucone (zapisane w Auto Run Result).
  - `[medium]` `[patch]` (blind-hunter) Kryterium 5 tylko przy jednej asercji: zawieszone `Eventually`/`AdvanceTo`/`WaitAsync` dają ogólny komunikat, `Assert.True` gubi wartość oczekiwaną — dodany `Explained` w `BrowserHostTests.Smoke.cs` (każde czekanie testu podaje fakty wysłane do runnera i metody CDP; sprawdzone mutacją terminu `2 s + NavigateTimeout`), komunikat `Failure` podaje `Expected failure errorScreen, got …`.
  - `[low]` `[patch]` (blind-hunter) Gwarancja kolejności zależy od tego, że `BeforePost` idzie przed `_posted.Enqueue` — komentarz w teście to nazywa.
  - `[low]` `[patch]` (blind-hunter) Znacznik `</content>` na końcu planu — usunięty.
  - `[low]` `[patch]` (blind-hunter) DW-149 zamknięty przed scaleniem, bez commita, `location` nieaktualne — zamknięcie przez build jest praktyką rejestru (wpisy zamknięte przez 7.35, `resolution` z planem, bez commita) i brief tego wymaga; `location` uzupełnione o `:232-264`.
  - `[low]` `[reject]` (blind-hunter) Odtworzenia nie da się powtórzyć z repo, brak dokładnych poleceń — poprawka to edycja planu; polecenia są w Auto Run Result, plik w `%TEMP%\mediastation-7.38-repro\ReproDw149.cs`.
  - `[low]` `[reject]` (blind-hunter) Pełne przebiegi bez odniesienia sprzed zmiany, teza o JIT w pełnym przebiegu niepokazana — kryterium 1 dopuszcza pętlę pod obciążeniem, kryterium 2 wymaga 5 pełnych przebiegów po zmianie; rozstrzyga odtworzenie, zapisane jako ryzyko szczątkowe.
  - `[low]` `[reject]` (blind-hunter) Notatki z wykonania mętne, ucięte nazwy testów — edycja planu.
  - `[medium]` `[patch]` (edge-case-hunter) `Page.navigate` jest w `Sent` przed wstrzymaniem odpowiedzi (`BrowserHostTests.Support.cs:520` przed `:543`), więc `ReleaseHeld` może nic nie zwolnić — dodany `FakeTransport.HeldCount`, oba testy z `HoldMethod` czekają na `HeldCount > 0`.
  - `[medium]` `[patch]` (edge-case-hunter) Termin nigdy nie nastawiony albo raport nie przychodzi: ogólny komunikat — ta sama przyczyna co drugi wiersz, `Explained`.
  - `[medium]` `[patch]` (edge-case-hunter) Diagnostyka tylko przy `Failure` wbrew kryterium 5 — ta sama przyczyna, `Explained`.
  - `[medium]` `[patch]` (verification-gap) Po zmianie żaden test nie ma „start potwierdzony, `hello` później”, więc termin liczony od startu przeszedłby niezauważony — `SmokeFlowTests.Both_orders_of_hello_and_start_confirmation_enter_the_navigation_without_a_stop` ma 2 s między połówkami i sprawdza `7 s + NavigateTimeout` w obu kolejnościach.
  - `[low]` `[reject]` (intent-alignment) Odczytanie R2 zamiast R1: test na innej ścieżce automatu — ta sama obserwacja co pierwszy wiersz; odrzucone z tym samym uzasadnieniem.
  - `[false]` `[reject]` (intent-alignment) Wąskie okno w produkcie (`ReadAsync` sprawdza anulowanie przed zdjęciem elementu) obejście, nie sprawdzone — przy prawdziwym zegarze okno istnieje tylko, gdy ekran przychodzi w tej samej chwili co termin 60 s po parze `hello`/start; obie odpowiedzi to `SmokeFailed`, różni się tylko nazwa powodu na granicy terminu, więc to nie jest zły wynik; żadna porażka odtworzenia nie miała ekranu w kanale; `SmokeRunner` leży poza granicą wpisu (`src/MediaStation.App/`).
  - `[low]` `[reject]` (intent-alignment) Odtworzenie zastępcze zamiast porażki pełnego przebiegu, plik poza repo — jak wiersze 6 i 7.
  - `[medium]` `[patch]` (intent-alignment) Kryterium 5 tylko dla jednej asercji, „facts posted” to fakty w kanale, nie obsłużone — `Explained`; etykieta zmieniona na „facts sent to the runner”, a obsłużony stan podają `lastScreen` i `steps` z raportu.
  - `[false]` `[reject]` (intent-alignment) `Assert.True` zamiast `Assert.Equal`, status planu `in-review` przy DW `done` — warunek asercji ten sam, a komunikat podaje teraz oczekiwaną wartość; status DW jak w wierszu 5.

## Auto Run Result

Status: built. Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), 2026-11-08.

**Zmiana:** przyczyna DW-149 to wyścig w teście: test przesuwał zegar o 60 s, gdy tylko `hello` nastawił termin nawigacji, a ekran `error` mógł jeszcze nie dotrzeć z pętli odbioru hosta do runnera. Test wstrzymuje teraz odpowiedź `Page.navigate`, wysyła `hello` i `error`, czeka, aż ekran jest w kanale runnera, i dopiero wtedy zwalnia start, więc termin powstaje po ekranie. Asercje te same; każda porażka podaje, co przebieg obsłużył (A25). Kod produktu bez zmian (kryterium 4 nie dotyczy). DW-149 zamknięty.

**Pliki:**
- `tests/MediaStation.Core.Tests/BrowserHostTests.Smoke.cs` — deterministyczna kolejność w teście DW-149, `Explained` i `FactNames`; `Hello_before_the_navigate_answer_does_not_interrupt_the_start` czeka na `HeldCount`.
- `tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs` — `FakeTransport.HeldCount`.
- `tests/MediaStation.Core.Tests/SmokeFlowTests.cs` — `Both_orders…`: termin od późniejszej połówki pary w obu kolejnościach.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` — DW-149 `done 2026-11-08` z `resolution`.
- ten plan.

**Review:** 4 soczewki (blind-hunter, edge-case-hunter, verification-gap, intent-alignment), 17 zgłoszeń. Poprawki: 3 wpisy medium (diagnostyka czekań dla kryterium 5, 5 zgłoszeń; `HeldCount`; termin od późniejszej połówki) i 3 low (komentarz o `BeforePost`, `</content>`, `location` DW-149). Odroczone: brak. Odrzucone: zmiana ścieżki automatu w teście hosta (pokryta w `SmokeFlowTests.Phases.cs:79`, `:202`), brak poleceń odtworzenia w repo (polecenia niżej), pełne przebiegi bez odniesienia sprzed zmiany, mętne notatki, okno `ReadAsync` w produkcie (false: granica terminu), `Assert.True` i status DW (false).

**Follow-up review: zalecony (`true`).** Na pierwszym przejściu poprawiono 3 wpisy medium. Niesprawdzone ryzyko: `Explained` i czekanie na `HeldCount` sprawdzono przebiegami i jedną mutacją terminu, a nowej asercji `Both_orders` nie sprawdzono mutacją automatu (termin liczony od startu albo od pierwszej połówki); przegląd poprawek powinien to potwierdzić.

**Weryfikacja (kod końcowy):**
- Odtworzenie: tymczasowy `ReproDw149.cs` skopiowany do `tests/MediaStation.Core.Tests/`, `dotnet build tests/MediaStation.Core.Tests -c Release`, 24 × `Start-Process pwsh -ArgumentList '-NoProfile','-Command','while($true){}'`, potem 30 × (`$env:REPRO_RUNS='3'`; `tests/MediaStation.Core.Tests/bin/Release/net10.0/MediaStation.Core.Tests.exe -method "*Repro_dw149_real_test_in_a_loop"`) i raz z `REPRO_RUNS=200`; burnery zatrzymane, plik usunięty. Przed zmianą 29/30 procesów i 1/200 (instrumentowane `-method "*Repro_dw149_instrumented_copy"` 30/30, zawsze `screenPostedBeforeAdvance=False`); po zmianie 0/30 i 0/200.
- `dotnet build MediaStation.slnx -c Release`: 0 błędów; 5 × `dotnet test --solution MediaStation.slnx -c Release --no-build`: kod 0, 2711/2711 (przebiegi 2–5 obok żywej kontroli `tools/check-netflix-dpad.ps1` innej sesji).
- Mutacje (cofnięte): oczekiwane `errorScreenX` daje komunikat z ekranem, krokami i faktami; termin `2 s + NavigateTimeout` daje „Warunek nie spełnił się w czasie. Facts sent to the runner: […]; CDP methods: […]”.

**Ryzyka szczątkowe:** odtworzenie jest zastępcze (pętla pod burnerami, porażka w zimnym pierwszym przebiegu procesu), a związek z porażkami pełnego przebiegu z 2026-11-07 wynika z tej samej sygnatury (`navigationTimeout`, brak ekranu), nie z instrumentowanego pełnego przebiegu. Plik odtworzenia nie jest w repo.

## Independent review

Ran on UM760 (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), 2026-11-08, sesja „Review 7.38”. `bmad-review` na diffie gałęzi względem `master` (`ed6be2c..1c71cfc`), pełny przegląd: soczewki adversarial, edge-case-hunter (z tym planem jako `claims`), verification-gap; structure i prose nie dotyczą (treść to diff kodu). 24 zgłoszenia (adversarial 15, edge-case 7, verification-gap 2), po złączeniu nakładających się 19 pozycji. Triage w trybie auto, 2026-11-08 (auto): 13 patch, 1 defer, 5 reject.

**Ryzyka z briefu:**
- `Both_orders`: sprawdzone mutacją automatu (tymczasowa zmiana `src/MediaStation.Core/Smoke/SmokeFlow.cs`, cofnięta, `git status` dla `src/` pusty). Termin liczony od potwierdzenia startu, od pierwszej połówki pary i od `hello`: każda mutacja oblewa test (`Expected 00:01:07`, `Actual 00:01:05`); bez mutacji zielony. Ryzyko szczątkowe z Auto Run Result zamknięte.
- Wstrzymanie `Page.navigate` nie maskuje zachowania hosta: `error` przychodzi w fazie `Starting`, automat trzyma ekran i bierze go w nawigację przy potwierdzeniu startu, a `WakeNavigating` daje `errorScreen` tą samą gałęzią co przed zmianą. Zamknięcie przeglądarki dowodzą asercje `HasExited` i kroku `stop`, a `AdvanceTo(1 s + NavigateTimeout)` sprawdza też chwilę terminu. Kolejność „`error` w `Navigating`” pokrywają `SmokeFlowTests.Phases.cs:79`, `:202` i `SmokeFlowTests.ProfileGate.cs:365`; ekran w `Navigating` przez host i runner pokrywają pozostałe testy przebiegu smoke.
- `HeldCount`/`ReleaseHeld` nie wprowadzają nowego wyścigu: `_held` to `ConcurrentQueue`, `HeldCount` tylko czyta. Stare okno „żądanie w `Sent` przed wstrzymaniem odpowiedzi” zostało w jednym teście (pierwszy wiersz niżej).

**Triage:**
- `[patch]` (verification-gap, edge-case, adversarial) `Slow_navigation_reply_does_not_count_against_the_cdp_deadline` czekał na `Methods()` przed `ReleaseHeld` — czeka na `HeldCount > 0` (`BrowserHostTests.Cdp.cs`).
- `[reject]` (edge-case, adversarial) Pozostałe wywołania `ReleaseHeld` (`Transport`, `Pause`, `TrustedKeys`, `DocumentReload`, `Reconnect`) — wysyłka idzie synchronicznie w wątku testu (`SendAction`, `SendBack`, `SendPause`, `SendPrepareClose`) albo przed zwolnieniem jest dalsze czekanie (`NavigateAndSettle`, kolejne żądanie, `LoopIsAlive`, `Task.Delay`), więc odpowiedź jest już wstrzymana; „trwałe zwolnienie” w `FakeTransport` zmieniłoby semantykę dla wszystkich testów bez potrzeby.
- `[patch]` (edge-case, adversarial) `Explained` gubił typ i stos wyjątku — rzuca `XunitException` z oryginałem jako `InnerException`.
- `[patch]` (adversarial) Filtr `e is not OperationCanceledException` przepuszczał bez opisu anulowanie zadania runnera — przepuszcza tylko anulowanie samego testu (`!Ct.IsCancellationRequested`).
- `[patch]` (edge-case, adversarial) Kryterium 5 tylko dla `Failure` — wszystkie asercje raportu testu DW-149 są w `Explained(h, report, …)`: każda niespełniona podaje raport (failure, lastScreen, profileGate, kroki), fakty wysłane do runnera, metody CDP i wstrzymane odpowiedzi, a `Failure` wraca do `Assert.Equal("errorScreen", report.Failure)` jak przed 7.38. Część o `Hello_before_the_navigate_answer…` odrzucona: kryterium 5 dotyczy testu DW-149.
- `[patch]` (adversarial) Komunikat nie mówił, czy odpowiedź jest wciąż wstrzymana — dodane `held replies`.
- `[patch]` (adversarial) `HoldMethod` zostawał ustawiony po zwolnieniu — oba testy smoke z `HoldMethod` zerują go przed `ReleaseHeld`.
- `[patch]` (edge-case) Test czekał tylko na `PageScreenReported`, a plan mówi o obu faktach — czeka na `PageHelloAccepted` i `PageScreenReported`.
- `[patch]` (adversarial) Kolejność `BeforePost` przed `_posted.Enqueue` w `Harness` nie była niczym przypięta — komentarz w `BrowserHostTests.Support.cs`.
- `[patch]` (adversarial, edge-case) Test hosta idzie teraz inną ścieżką (`error` przed potwierdzeniem startu), czego komentarz i DW-149 nie mówiły — komentarz testu i `resolution` DW-149 to nazywają. Dodatkowy test hosta z `error` w `Navigating` odrzucony: deterministyczny wymaga punktu zaczepienia w `SmokeRunner` (kod produktu, poza granicą wpisu), a ścieżkę pokrywają testy automatu i pozostałe testy przebiegu.
- `[patch]` (edge-case) `resolution` DW-149 („kod smoke obsługuje ekran w kanale przed terminem”) przeczyła notatce planu o oknie `ReadAsync` — doprecyzowana: poza samą granicą terminu.
- `[defer]` (adversarial) Uzasadnienie kryterium 3 w Implementation Notes jest błędne dla trzech czekań: w `Smoke_picks_the_profile…` (2 × i 4 × `ActionInterval`) i `Smoke_without_the_gate…` (3 ×) termin nastawia tik poprzedniego ekranu, zanim test wyśle nowy, więc pod obciążeniem OK może pójść na poprzedni ekran. Wynik się dziś zbiega (te same liczby akcji i typy `Evaluates`, `MaxOksPerScreen` = 3 nieosiągalne), a pełne domknięcie wymaga punktu zaczepienia w `SmokeRunner` — DW-155. Ten wiersz zastępuje tamto uzasadnienie.
- `[patch]` (adversarial, verification-gap) Rezerwa „`Both_orders` niesprawdzone mutacją” — mutacje wyżej.
- `[patch]` (adversarial) Dowód kryterium 5 pochodził sprzed końcowego komunikatu — powtórzony na kodzie końcowym (niżej).
- `[patch]` (adversarial) Zdanie o trasie („zmiana jednego testu, kilkanaście linii”) jest nieaktualne. Końcowy zakres: test DW-149 i `Hello_before…` w `BrowserHostTests.Smoke.cs`, `FakeTransport.HeldCount` i komentarz w `BrowserHostTests.Support.cs`, `BrowserHostTests.Cdp.cs`, `SmokeFlowTests.cs`.
- `[reject]` (adversarial) Brak testu hosta z `hello` jako późniejszą połówką pary — `Smoke_picks_the_profile…`, `Smoke_without_the_gate…`, `Smoke_that_fails_on_watch…` i `Bad_hello…` potwierdzają start (`WaitPosted(2)`) przed `hello`; termin od późniejszej połówki sprawdza `Both_orders` (mutacje).
- `[reject]` (adversarial) `HasTimerDueAt` pamięta każdy timer, więc `AdvanceTo` mógłby trafić w timer hosta — host nastawia terminy 15 s i 30 s, żaden nie wypada na `T0 + 61 s`; pomocnik jest sprzed 7.38 i wspólny dla testów smoke, a zawieszenie opisze `Explained`.
- `[reject]` (adversarial) Brak asercji na `warn`/`error` w logu testu DW-149 — tę samą kolejność (`hello` przed odpowiedzią `Page.navigate`) z tą asercją sprawdza `Hello_before_the_navigate_answer…`; kryterium 3 każe zachować asercje.
- `[reject]` (adversarial) Plik odtworzenia poza repo — polecenia są w Auto Run Result, a instrumentowana kopia to ciało testu sprzed zmiany (`ed6be2c`) z jednym odczytem `PostedAll` przed `Advance`; pętle zależne od zmiennej środowiska i burnerów nie należą do zestawu `dotnet test`.

**Weryfikacja (kod po poprawkach przeglądu):**
- `dotnet build MediaStation.slnx -c Release`: 0 błędów, 0 ostrzeżeń.
- 5 kolejnych `dotnet test --solution MediaStation.slnx -c Release --no-build`: kod 0 w każdym, 53–56 s; przebiegi 4 i 5 2711/2711 (w 1–3 zapisany tylko kod wyjścia). Przebiegi 1–3 (09:32–09:35) szły obok żywej `tools/check-netflix-dpad.ps1` innej sesji (prawdopodobnie Build 7.39), 4–5 (09:50–09:52) bez niej. Kontrola scalenia (`merge_checks`: `dotnet test`) zielona; `web/` i `tools/` bez zmian.
- Trzy dotknięte testy (`Smoke_without_watch…`, `Hello_before_the_navigate_answer…`, `Slow_navigation_reply…`) zielone osobno.
- Mutacje komunikatu (cofnięte): oczekiwane `errorScreenX` daje „Assert.Equal() Failure: Strings differ … Report: failure errorScreen, lastScreen error, profileGate none, steps [window, hello, stop]. Facts sent to the runner: [AppWindowAttached, PageHelloAccepted, PageSessionReady, PageScreenReported, CommandCompleted, ProcessExited, CommandCompleted]; CDP methods: [Runtime.addBinding, Page.enable, Page.addScriptToEvaluateOnNewDocument, Browser.getVersion, Page.navigate]; held replies: 0.” z oryginałem jako wyjątkiem wewnętrznym; termin `2 s + NavigateTimeout` daje „Warunek nie spełnił się w czasie. Facts sent to the runner: […, CommandCompleted]; CDP methods: […]; held replies: 0.” ze stosem w `Explained`.
- Odtworzenie (`ReproDw149.cs` z `%TEMP%\mediastation-7.38-repro`, polecenia jak w Auto Run Result, plik usunięty po pomiarze): kod końcowy bez obciążenia 0/30 procesów × 3 i 0/200; pod 24 burnerami 0/30 × 3 i 0/200; pod 48 burnerami 0/10 × 3. Burnery dopiero po końcu żywej kontroli innej sesji (09:40:51), z przerwaniem, gdyby nowa wystartowała. **Kontrola nie rozróżnia:** instrumentowana kopia ciała sprzed zmiany pod tym samym obciążeniem dała 0/10 (24 burnery) i 0/10 (48 burnerów), wobec 30/30 w sesji buildu. Ten pomiar nie potwierdza więc ani nie obala przyczyny; zostaje dowód buildu (30/30 porażek z `screenPostedBeforeAdvance=False`) i to, że kolejność w poprawionym teście wynika z kanału, nie z czasu. Poprawki przeglądu nie zmieniają tej kolejności (dokładają tylko czekanie na `PageHelloAccepted` i diagnostykę).
- Ta sesja nie uruchamiała MediaStation, Edge ani `tools/check-*`.
