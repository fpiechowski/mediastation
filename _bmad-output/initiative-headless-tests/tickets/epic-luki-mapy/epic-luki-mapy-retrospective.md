---
epic: epic-luki-mapy
date: 2026-12-12
updated: 2026-12-23
verdict: accepted-with-open-items
criteria: declared
headless: true
---

# Retrospektywa: epic-luki-mapy

Bieg: `bmad-retrospective -H`, maszyna ALDER (`ALDER`, płyta `B760 Pro RS/D4`), 2026-12-12. Worktree `timely-spring`, gałąź `doc/epic-luki-mapy-retro`, baza `master` `3ab0ed60`. Żywe checki są wyłączone. Retro czyta pliki, git, logi bramek, handoffy i metryki. Retro nie uruchamia aplikacji, Edge, żadnego `tools/check-*`, żadnej bramki i niczego na koncie Netflix.

## Aktualizacja 2026-12-23: remediacja R1 i R2

Bieg: `bmad-retrospective -H` jako aktualizacja, maszyna ALDER (`ALDER`, płyta `B760 Pro RS/D4`), 2026-12-23. Worktree `drifting-frost`, gałąź `doc/initiative-headless-tests-retro-epic-luki-mapy`, baza `master` `6d15f3db`. Powód: `phase.py --batch-acceptance` dawał fazę 3 („tickets changed after the retrospective”: retro `05629d5`, tickety `0384cdf` = 5.10 `done`). Aktualizacja czyta tickety, plany, merge'e, diffy i kod na `master`. Nie uruchamia testów, bramki, aplikacji ani żywego checku.

Remediacja R1 i R2 jest zrobiona jako tickety 5.9 i 5.10. Oba są `done`. Werdykt maszyny zostaje **accepted-with-open-items**. Plan odbioru `epic-luki-mapy-alder-acceptance.md` (merge `9e278bbf`) jest bez zmian.

| Ticket | Merge | Baza planu | Zmiana (bez `_bmad-output/`) | Bramka | Koszt |
|---|---|---|---|---|---|
| 5.9 R1: M3 i `install#6` sprawdzają produkt | `228f54f1` | `7afac182` | `SuperviseMode.cs` (+2 −1, tylko `private` → `internal`), `SupervisorKillTests.cs`, `SupervisorStandIn.cs`, `MoonlightHostTests.cs`, mapa (2 `reason`); +243 −49 | `-Ref 5.9` na `683e12d9`: `GATE PASS`, 1197 s, `DOTNET passed=6408 failed=0`, `MAP covered=33 live-only=252 gap=0`, `MAPTEST PASS` | 6,44 USD |
| 5.10 R2: `InstallScriptTests` bez prawdziwych danych i zadań | `0979bb8b` | `b6d169c7` (zawiera merge 5.9) | `InstallScriptTests.cs`, mapa (6 `reason`); +185 −30 | bramka 1 przerwana z sesją; bramka 2 `GATE FAIL` (2 czerwone spoza ticketu, DW-489); bramka 3 na `315f5edc`: `GATE PASS`, 1200 s, `DOTNET passed=6417 failed=0`, `MAP covered=33 live-only=252 gap=0`, `MAPTEST PASS` | 7,57 USD |

Źródła: plan 5.9 (`## Verification`, „Record dev”, `## Auto Run Result`); plan 5.10 (`## Verification`, „Dev record”, `## Auto Run Result`); `git diff --stat <merge>^1 <merge>`; `build-metrics.jsonl` (wiersze 5.9 i 5.10).

### Pozycje R1 i R2 wobec dowodów

| Część | Dowód (kod na `master` `6d15f3db`, plany) | Wynik |
|---|---|---|
| R1 (a) M3 przez prawdziwą ścieżkę `CompositionRoot` | Reguła źródłowa `AssertCompositionRootLogsHostEnabledFromTheConfiguredExe` w teście M3 (`MoonlightHostTests.cs:733`, `:782`). Mutacja M1 (`null` zamiast `config.Settings.MoonlightExe`) daje czerwień z komunikatem, który nazywa plik i wywołanie (plan 5.9, „Mutacja M1”). Decyzja `(auto)`: reguła źródłowa zamiast szwu, bo `CompositionRoot.cs` nie kompiluje się w projekcie testów (plan 5.9, Design Notes). | zrobione (druga z dwóch dróg R1) |
| R1 (b) launcher produktu zamiast kopii | `SuperviseMode.cs:80` `internal sealed class ProcessChildLauncher`; `SupervisorStandIn.cs:60` `new SuperviseMode.ProcessChildLauncher(supervisorPid)`; kopia usunięta. Mutacja M2 (job object z kill-on-close w launcherze produktu) daje czerwień „The child of the killed supervisor ended” (plan 5.9, „Mutacja M2”). | zrobione |
| R1 (c) odczyty przez całe okno ciszy | `SupervisorKillTests.cs:28` `SampleInterval` 250 ms, odczyty przez całe `QuietWindow`, `samples >= 2`. Mutacja M3 (proces od 1 s do 2 s okna) daje czerwień na zbiorze procesów. | zrobione |
| R1 (d) sprzątanie i tożsamość pid | `EndAllAsync` (`:156`) idzie dalej po `Win32Exception` i `FailException`; `OpenOwnProcess` (`:182`) sprawdza obraz i czas startu; `bodyPassed` (`:127`): błąd sprzątania nie zastępuje błędu ciała; dwa nowe testy (`:210`, `:246`). | zrobione |
| R1 (e) `reason` obu pozycji | Nowe `reason` `check-install#6` i `check-moonlight-host#M3`; przegląd poprawił dwa przesadzone zdania (`70d16630`). `tests` i `status` bez zmian. | zrobione |
| R2 migawka prawdziwych korzeni | `InstallScriptTests.cs:216` `SnapshotTree`, `:262` `RealRoots` (`%LOCALAPPDATA%\MediaStation` i `%LOCALAPPDATA%\Programs\MediaStation`), porównanie po każdym biegu (`:370`). Stały test `The_tree_snapshot_sees_added_removed_and_changed_entries` (`:161`). Mutacje M1 i M1b (zapis do obu prawdziwych korzeni) dają czerwień z listą zmian (plan 5.10, „M1”, „M1b”). | zrobione |
| R2 zaślepki poleceń zadania | Sterownik zastępuje każde inne polecenie modułu `ScheduledTasks`, `schtasks` i `schtasks.exe` zaślepką z `[Environment]::Exit(99)` (`:40`, `:52-57`). Stały `[Theory]` `A_task_command_outside_the_five_stubs_stops_the_install_with_the_guard_code` (8 wierszy, `:140-146`) zamiast jednorazowej mutacji z verify R2, decyzja `(auto)` planu 5.10. Mutacja M3 (sterownik bez zaślepek) daje 8 czerwonych wierszy; lista zadań przed i po równa. | zrobione |

R1 ma jedną resztkę: test `install#6` woła launcher produktu przez stand-in, ale nic nie przypina jego użycia w `SuperviseMode.Start` (DW-488, medium, odroczone w planie 5.9). Ta luka była przed R1; R1 jej nie obiecywał. Reguła M3 przypina tekst wywołania, nie przepływ (ryzyko resztkowe planu 5.9). Pełna bramka 5.9 nie biegła po patchach przeglądu (`70d16630`: puste linie i tekst `reason`), ale bramka 3 ticketu 5.10 biegła na drzewie, które zawiera merge 5.9 (`git merge-base --is-ancestor 228f54f1 b6d169c7`: 0), i przeszła.

### Nowe ustalenia z 5.9 i 5.10

| # | Ustalenie | Źródło | Dyspozycja |
|---|---|---|---|
| A9 | **DW-485 pokazał się w bramce.** Bramka 2 ticketu 5.10 miała czerwony `TestWaitTests.AdvanceUntilAsync_fails_after_its_fake_time_limit_and_moves_the_clock_by_exactly_the_limit` (2,3 s) i `check-checks-module [7]` `fetch-interceptor-live-body-file-answers`. Oba zielone osobno i w bramce 3. To kształt z D4 i A4: granica `watch.Elapsed < 2 s` w `TestWaitTests` mierzy czas ściany. Ryzyko z D4 („utajone”) jest teraz widoczne. | plan 5.10, „Bramka 2”; DW-489; DW-494 | defer: DW-485, DW-489, DW-494 (backlog) |
| A10 | **Strażnik 5.10 da czerwień, gdy aplikacja tego samego użytkownika pisze logi.** Migawka porównuje całe drzewo `%LOCALAPPDATA%\MediaStation`, bez wyjątku dla `logs\` i `webview2\` (decyzja `(auto)` planu 5.10). Na UM760 z działającym kioskiem testy `InstallScriptTests` w bramce będą czerwone z nazwanym wpisem. Na ALDER drzewo nie zmieniło się od 2026-10-24. | plan 5.10, Design Notes (decyzja 2), `## Auto Run Result` „Ryzyka” | accept (czerwień z nazwą lepsza niż cichy wyciek); uwaga do U1 |
| A11 | **Ponowne biegi bramki 5.10.** Bramka 1 przerwana z sesją, bramka 2 czerwona spoza ticketu, bramka 3 zielona. Dev 5.10 trwał 266,9 min wall (224,9 min aktywnie). Ticket zapisał niestabilność jako DW-489 (`b3a63301`, numer `93305496`), więc reguła X3 (wpis DW, potem jeden ponowny bieg) zadziałała. | plan 5.10, „Bramka 1–3”; `build-metrics.jsonl` 5.10 | accept |

### Inne pozycje retro po 2026-12-12

| Pozycja | Stan | Dowód |
|---|---|---|
| E1, E2 | zrobione | `epic-luki-mapy.md:49` (1211 s to bramka 5.7; brak bazy bez `__COMPAT_LAYER`), `:50` (wyjątek `src/` w 5.6) |
| E3, E4 | zrobione | `epic-luki-mapy.md:51`; `05629d5d` (5.9, 5.10, DW-484 do DW-487) |
| W1, W3 | zrobione | `30bd456f`, merge `36a06525` (AD-18; AD-20: 1200 s bez `__COMPAT_LAYER`, bramka 3 ticketu 5.10) |
| W2 | zrobione | `tools/coverage-map.schema.md:27` ma zdanie o części żywej przy `covered` |
| Dwa ADR | zapisane przez Winstona | `30bd456f`: `tests/MediaStation.Core.Tests/adr-test-waits-hang-guard-or-fake-time.md`, `tests/MediaStation.App.Tests/adr-supervisor-stand-in-startup-hook.md` |
| X1–X5, X7 | zrobione | `f025dd70`, merge `eeb2a61d`; np. `ticket-builds.md:27` (odczyt `five_hour` przed startem), `:93` (jedna reguła czerwieni spoza ticketu), `build_metrics.py:60`, `sessions.md:44` |
| X6 | nieaktualne | `_bmad/custom/fp-lead-core.toml` nie ma już tekstu „about 16 min” (późniejsze zmiany, np. `eb7fd69a`) |

## Epic summary

Epika: `_bmad-output/initiative-headless-tests/tickets/epic-luki-mapy/` (MED-21), 8 wpisów w `tickets/tickets.toml` w dniu retro; od remediacji 10 (5.9 MED-134, 5.10 MED-135).

`tickets.py status <folder>` (2026-12-23): 10 wpisów, 10 `done` (`status`, `state` i `tracker_status`). `pending_tickets` jest puste. Żaden ticket nie stoi na `built`. Tabela niżej opisuje 5.1–5.8; 5.9 i 5.10 są w sekcji „Aktualizacja 2026-12-23”.

Kolejność budowy (Notes, decyzja 2026-12-11): 5.2 i 5.5 obok siebie, potem 5.1, 5.3, 5.4, 5.6, 5.7, 5.8.

| Ticket | Merge | Baza planu | Zmiana (bez `_bmad-output/`) |
|---|---|---|---|
| 5.2 zegar ściany (DW-463) | `9f137a22` | `8041c296` (gałąź z `6c65f3dd`) | `TestWait.cs`, `TestWaitTests.cs`, 9 klas testów, `check-checks-module.ps1`; +375 −234 |
| 5.5 `install.ps1` na małym zip | `b7730814` | `6c65f3dd` | `InstallScriptTests.cs`, mapa; +453 −24 |
| 5.1 transport CDP na loopback | `5aaf7d5c` | `1fd894e0` | `LoopbackCdpServer.cs`, `LoopbackCdpServerTests.cs`, `BrowserHostTests.LoopbackTransport.cs`, mapa; +596 −12 |
| 5.3 zamknięcie kafla, J4 | `ab2e97e3` | `8b9af804` | `BrowserHostTests.DocumentReload.cs`, `.Restart.cs`, mapa; +124 −8 |
| 5.4 prawdziwy proces potomny | `ab252f17` | `d0cf79d9` | `BrowserHostTests.RealProcess.cs`, `BrowserProcessLauncherTests.cs`, `Win32ProcessSnapshotDouble.cs`, `.Support.cs`, `.csproj`, mapa; +259 −10 |
| 5.6 nadzorca i Moonlight M3 | `72302135` | `3e8f78b6` | `SupervisorKillTests.cs`, `SupervisorStandIn.cs`, `StartupHook.cs`, `MoonlightHostTests.cs`, **`src/…/CompositionRoot.cs`, `src/…/MoonlightCli.cs`**, mapa; +424 −15 |
| 5.7 odroczenia DW-455 | `2ad2e5ce` | `12e118bc` | `check-release-package.ps1` (`Invoke-SelfTest`), `check-checks-module.ps1`; +281 −4 |
| 5.8 zamknięcie epiki | `2cac4f77` | `b5706a1d` | brak kodu (plan, DW-483) |

**Zakresy.** Retro liczy zmianę ticketu jako diff merge'a wobec pierwszego rodzica. Każdy ticket od 5.1 startował na `master` po merge'u poprzedniego, więc zakresy się nie nakładają. Widoki zbiorcze czytają `6c65f3dd..3ab0ed60` bez `_bmad-output/`, `.agents/` i `_bmad/`: 31 plików, +2512 −307. `git_evidence.py` na pełnym zakresie: 96 commitów, 19 merge'y, 13 zmierzonych na osi pierwszego rodzica. Zakres zawiera też obce commity procesu (`420d2f31`, `063ccf98`, `6ce7fd2e`, `6f2bbd63`, `b7bf9773`, `074c4652`). Widoki zbiorcze ich nie liczą.

**Mapa.** Przed epiką (`dd45020c`): `covered=18 live-only=252 gap=15`. Po epice (`3ab0ed60`): `covered=33 live-only=252 gap=0`. Dokładnie 15 pozycji `gap → covered`, 0 dodanych, 0 usuniętych, 0 nowych `live-only`. Każdy nowy `reason` cytuje AD-18 (porównanie JSON obu wersji `tools/coverage-map.json`).

**Bramka końcowa.** `-Ref 5.8b` na `bad9a29a`: `GATE PASS`, `exit=0 wall=1208 s`, suma kroków 1204,7 s, `DOTNET passed=6406 failed=0`, `MAP covered=33 live-only=252 gap=0` (`%TEMP%\mediastation-briefs\5.8b-gate-console.log`). Kod `bad9a29a` i `master` `3ab0ed60` są równe poza `_bmad-output/` (`git diff --stat` pusty).

**Koszt** (`build_metrics.py summary`, 8 ticketów, ostatni wiersz na ticket): ticket 7,41 USD, plan 36,80, dev 28,48 (10 biegów: 5.5 #2 merge master, 5.8 #2), review 4,41 (tylko 5.5); suma 77,10 USD API-equiv. Limit tygodniowy w całym oknie budów: +15 pp (27 % → 42 %). Plan: Opus, dev: Sonnet, we wszystkich ticketach. Epika 4 dla porównania: 168,39 USD za 19 ticketów.

**Inwentarz ewidencji.** Dostępne: plik epiki z Notes (`epic-luki-mapy.md:39-49`), `tickets.toml`, 8 plików ticketów, 8 planów, `build-metrics.jsonl` (9 wierszy; 5.5 dwa razy), handoffy Ticket Leadów i etapów (`%TEMP%\mediastation-briefs\5.<n>-*-handoff.md`), logi bramek (`5.<n>-*gate*.log`), plik stanu Epic Leada (`epic-epic-luki-mapy-state.md`), pliki stanu Ticket Leadów, `deferred-work.md`, poprzednie retro `epic-kontrakt-strony-headless-retrospective.md`, git. Brak: zapisów rozmów sesji. Lekcje procesu pochodzą więc z handoffów, plików stanu, metryk, logów i gita. Przyczyna przerwy 19:40–23:33 (P3) zostaje nieznana z tego powodu.

## Findings

Dyspozycje: **fix now** (pozycja akcji), **defer** (wpis DW, właściciel), **accept** (zapis, kolejne retro tego nie zgłasza).

### Widoki zbiorcze (A)

| # | Ustalenie | Źródło | Dyspozycja |
|---|---|---|---|
| A1 | **Delta architektury.** Epika nie dodaje zależności produktu ani nowego modułu. Jedyna zmiana `src/`: 5.6 wydziela pola wpisu `moonlightHostEnabled` do `MoonlightCli.HostEnabledFields` i woła ją w `CompositionRoot.cs:684` (6 + 11 linii, bez zmiany działania). Ticket 5.6 na to pozwala. Notes 2026-12-06 mówią jednak „epika to testy bez zmiany kodu produkcyjnego”. | `git diff 72302135^1 72302135 -- src/`; ticket 5.6:19-20; plan 5.6:32, :193; `epic-luki-mapy.md:45` | accept (dozwolone przez ticket); Notes do uzgodnienia: E2 |
| A2 | **Mapa duplikatów.** Trzy osobne pomocniki zabijania i sprzątania procesów: `BrowserHostTests.RealProcess.cs:128-156` (`KillAllAsync`, czekanie bez `HangGuard`, bez `Dispose`), `SupervisorKillTests.cs:130-154` (`EndAsync`), `BrowserProcessLauncherTests.cs:57-70`. Kopia prywatnego `SuperviseMode.ProcessChildLauncher` w `SupervisorStandIn.cs:95-103` (D2). Kopia uruchamiacza procesu z `CoverageMapTestScriptTests` (plan 5.5:82). Pomocnik loopback z 5.1 miał służyć ticketom 3 i 4 (Notes 2026-12-06); 5.3 wybrał fałszywy transport z decyzją `(auto)` (plan 5.3:118), 5.4 bez decyzji (plan 5.4:134). `TestWait` z 5.2 używają 5.6 i inne tickety (dobre ponowne użycie). | przegląd F7, F8; plan 5.5:82, 5.6:137 | defer: DW-487 (pomocniki procesów); D2 przez R1 |
| A3 | **Rozrost plików.** `tools/check-checks-module.ps1` ma 2671 linii (było 2391; +43 w 5.2, +241 w 5.7). `MoonlightHostTests.cs` ma 3035 linii (netto +5 w epice). Oba pliki były duże przed epiką. Epika nie robi z nich nowego problemu, ale `check-checks-module.ps1` rośnie z każdą epiką. | `wc -l`; `git show 6c65f3dd:tools/check-checks-module.ps1` | accept; obserwować w następnym retro |
| A4 | **Rozbieżność wzorców.** Reguła 5.2 (czekanie dodatnie: strażnik 30 s albo limit czasu sztucznego) nie obejmuje czekania ujemnego („nic się nie dzieje”). Nowe testy 5.1, 5.3, 5.6 czekają stały czas ściany (100 ms, 150 ms, 5 s) bez bariery dodatniej. Sam `TestWaitTests` sprawdza `watch.Elapsed < 2 s` (`TestWaitTests.cs:36, 47, 69, 84`), czyli granicę szybkości maszyny, której 5.2 zakazuje. | przegląd F6, F13; `BrowserHostTests.LoopbackTransport.cs:165-168`, `.DocumentReload.cs:83-95` | defer: DW-485 |
| A5 | **Spec a wykonanie: `covered` zamiast `live-only`.** Wszystkie 15 luk dostało `covered` z `reason` o części żywej, żadna `live-only`. Tickety 5.3, 5.4 i 5.5 mówiły „`live-only`, jeśli pozycja to obejmuje”. Decyzja Sofii 2026-12-11 `(auto)` i AD-22 (`architecture-mediastation.md:1259`) na to pozwalają. Done when 3 („`live-only` z powodem AD-18”) jest więc spełniony bez nowej pozycji `live-only`. `tools/coverage-map.schema.md:27` mówi tylko „Optional for `covered`”, bez zdania o części żywej. | Notes 2026-12-11; plan 5.5:143, 5.3:120, 5.4:140; ARCH:1259; schema:27 | accept (decyzja zapisana); schema: W3; użytkownik może cofnąć: U4 |
| A6 | **Spec a wykonanie: Notes o czasie bramki.** Notes 2026-12-12 mówią „1211 s z końca epiki 4 bez `__COMPAT_LAYER`”. 1211 s to bramka dev ticketu 5.7 tej epiki (plan 5.7:183), nie koniec epiki 4. Nie ma pomiaru bazowego bez `__COMPAT_LAYER` z początku epiki: Epic Lead przyjął 1357 s (`597990ad`, ze zmienną) `(auto)` zamiast nowego biegu. Wniosek „brak przyrostu” nie ma więc podstawy. Wniosek „1208 s jest poniżej progu 1477 s” zostaje prawdziwy. | `epic-luki-mapy.md:49`; plan 5.7:183; plan 5.8:80, :135, :178; stan Epic Leada, nagłówek „Gate-time baseline” | fix now: E1; proces: X7 |
| A7 | **Spec a wykonanie: granice epiki.** 5.7 zmienia `Invoke-SelfTest` w `check-release-package.ps1`, a 5.2 i 5.7 dodają przypadki w `check-checks-module.ps1`. Boundaries mówią „Nie: zmiana samych checków”. Żywe kroki checków są bez zmian; zmiana dotyczy self-testów. | plan 5.7:32; `git diff 2ad2e5ce^1 2ad2e5ce -- tools/check-release-package.ps1` (tylko `Invoke-SelfTest` i `.DESCRIPTION`) | accept (self-test to nie żywy krok) |
| A8 | **Sprawdzone i czyste.** Wszystkie 14 nazw testów w nowych pozycjach `covered` istnieje w kodzie. Pozycje `check-hotfix-driver#2`, `check-update#2` i `check-supervise#2` wskazują ten sam test co `check-install#2`; to zgadza się z ich `reason` sprzed epiki („the same tools/install.ps1 run with -DataRoot as check-install#2”). `DOTNET_STARTUP_HOOKS` i `LOCALAPPDATA` są ustawione tylko w `ProcessStartInfo` dziecka. `__COMPAT_LAYER` w teście 5.4 jest w kolekcji `DisableParallelization`. `LoopbackCdpServer` wiąże port 0. Brak pozostałych znaczników `DW-NEW-5.x-k`. | przegląd „Checked and clean”; porównanie map; `grep DW-NEW` | – |

### Przegląd diffu (D; `bmad-review`, soczewki adversarial, edge-case, verification-gap)

| # | Ustalenie | Źródło | Granica | Dyspozycja |
|---|---|---|---|---|
| D1 | **Pozycja M3 mówi więcej, niż test sprawdza.** Test woła `MoonlightCli.HostEnabledFields` wprost. Żaden test nie uruchamia `CreateMoonlightHost`. `reason` w mapie mówi „the function the composition root uses”. Gdy `CompositionRoot.cs:684` poda `null` zamiast `config.Settings.MoonlightExe`, testy zostają zielone. Plan 5.6 nazywa to ryzykiem resztkowym (plan 5.6:220). Przegląd dev odrzucił to jako dozwolone przez ticket (plan 5.6:122, :136, :141). | `MoonlightHostTests.cs:742-749`; `CompositionRoot.cs:684`; mapa `check-moonlight-host#M3` | 5.6 ↔ mapa | fix now: R1 — zrobione w 5.9 (`228f54f1`) |
| D2 | **Test `install#6` sprawdza kopię, nie produkt.** `SupervisorStandIn.cs:95-103` kopiuje ciało prywatnego `SuperviseMode.ProcessChildLauncher` (`SuperviseMode.cs:79-87`). Gdy produkt zmieni start dziecka (np. job object z kill-on-close), dziecko zginie z nadzorcą, a test zostanie zielony. Martwy nadzorca nie może nic uruchomić, więc „nic nowego nie startuje” sprawdza głównie system. `reason` mówi „no other process … for 5 s”, a test robi jeden odczyt po `Task.Delay(QuietWindow)` (`SupervisorKillTests.cs:69-73`). | przegląd F2; adversarial 4, 5; verification-gap 2 | 5.6 ↔ produkt i mapa | fix now: R1 — zrobione w 5.9; resztka `SuperviseMode.Start`: DW-488 |
| D3 | **Strażnik prawdziwego korzenia danych w `InstallScriptTests` nic nie widzi na maszynie z instalacją.** `SnapshotRealDataRoot` zapisuje tylko, czy folder istnieje (`InstallScriptTests.cs:209-222`). Na ALDER i UM760 foldery `%LOCALAPPDATA%\MediaStation\{config,data,profiles,logs}` już są. Wyciek `LOCALAPPDATA` do prawdziwych danych przejdzie test. Domyślny korzeń instalacji `%LOCALAPPDATA%\Programs\MediaStation` nie jest sprawdzany. Zaślepki obejmują tylko pięć poleceń zadania; nowe `Unregister-/Start-ScheduledTask` albo `schtasks.exe` w `install.ps1` dotknęłyby prawdziwego Task Scheduler z testu jednostkowego. | przegląd F3; adversarial 12, 13; edge-case 3 | 5.5 | fix now: R2 — zrobione w 5.10 (`0979bb8b`) |
| D4 | **Sztuczny zegar bez bariery.** `TestWait.AdvanceUntil` i `AdvanceUntilAsync` (`TestWait.cs:60-73`, `:102-115`) przesuwają zegar o `FakeStep` (100 ms) co 2–5 ms, także gdy host nie zarejestrował następnego terminu. Dokumentacja (`TestWait.cs:11-12`, `:57-58`) mówi „the speed of the machine cannot fail it”. Przy limicie 60 s to ok. 600 kroków, czyli kilka sekund czasu ściany: pod obciążeniem host może nie zdążyć. Bariera `HasTimerDueAt` jest w `BrowserHostTests.Cdp.cs:341-344` i `.Restart.cs:362-365`, ale nie w pomocniku. `HasTimerDueAt` nie usuwa starych terminów (`BrowserHostTests.Support.cs:22-31`). Brak testu, że strażnik czeka pełne `HangGuard`. Pięć biegów 5.2 pod 40 procesami CPU było zielonych (plan 5.2:137-143), więc ryzyko jest utajone. | przegląd F1, F13; adversarial 1, 2, 11; verification-gap 3 | 5.2 ↔ jego użytkownicy | defer: DW-485 (low) |
| D5 | **Sprzątanie w `SupervisorKillTests`.** `EndAsync` łapie tylko `InvalidOperationException` (`:141-146`): `Win32Exception` z `Kill` albo `FailException` z `TestWait` w `finally` zastąpi prawdziwy błąd i przerwie pętlę sprzątania. `GetProcessById(pid)` z logu nie sprawdza obrazu ani czasu startu (ponowne użycie pid). Dzieci i `ping -n 600` żyją do 10 min po awarii hosta testów i mogą blokować pliki wyjścia (MSB3027). | przegląd F5, F16; edge-case 1, 2 | 5.6 ↔ 5.2, 5.4 | defer: DW-487; część w R1 (sprzątanie i tożsamość pid zrobione w 5.9) |
| D6 | **Krawędzie lintu 5.7 w `check-checks-module.ps1`.** `Invoke-NoExeChild` (`:2445-2467`) uruchamia `check-browserhost-action.ps1` i `-reload.ps1` bez `-SelfTest` i bez limitu czasu; bezpieczeństwo zależy od kolejności linii w checku (`check-browserhost-action.ps1:321` przed `:328`). `@(Get-StepsLiteral …)` daje 1 dla `$null` (`:2475`), więc strażnik „brak `$Steps`” nie działa. `Get-CommandArgText` (`:2432`) nie czyta `-Id:'3'`. `Get-AudioTilesWiringProblems` ma stałe liczby i wzorce tekstu (`:2589`). Self-test kroku 6 `check-release-package.ps1:446-453` ma ukryty limit 5 s ściany i nie przypina marginesu `-5` (`:200`). | przegląd F10, F11, F12, F14; adversarial 3, 8, 17 | 5.7 ↔ reguła `live_checks` | defer: DW-486 (low) |
| D7 | **Drobne krawędzie testów.** `LoopbackCdpServer.cs:107` (`Split(' ', 3)[1]`) i `SupervisorKillTests.cs:193` (`GetProperty("msg")`) rzucają wyjątki poza filtrem `catch`; `DisposeAsync` zastępuje wtedy wynik testu. `BrowserProcessLauncherTests.cs:52` startuje `cmd.exe` przez `ProcessBrowserLauncher` bez `CreateNoWindow`, a test nie ma cechy `Desktop` (okno konsoli możliwe, gdy host testów nie ma konsoli). Świadek tabeli TCP (`LoopbackCdpServerTests.cs:51-54`) czeka do 30 s na zniknięcie wiersza; krótki `TcpTimedWaitDelay` mógłby przepuścić łagodne zamknięcie. Drugi równoległy bieg testów z tego samego folderu wyjścia psuje zbiór procesów w `SupervisorKillTests.cs:37`. | przegląd F9, F15; adversarial 9, 15; edge-case 6, 7, 8 | 5.1, 5.4, 5.6 | defer: DW-487 (low) |

Przegląd nie uruchomił testów ani bramki. Nie sprawdził semantyki `Get-OtherOriginProblems` ani dokładnej treści `reason` 5.1, 5.3, 5.5 wobec asercji.

### Proces (P)

| # | Ustalenie | Źródło | Dyspozycja |
|---|---|---|---|
| P1 | **Dwa tickety startowały przy 72–74 % limitu 5 h.** Reguła „How many at once” wymaga poniżej 50 % `five_hour` w każdym *biegnącym* tickecie. 5.2 i 5.5 startowały razem o 16:41, gdy żaden ticket nie biegł, więc reguła formalnie nie zadziałała. Snapshoty: `five_hour` 72 % i 74 % o 15:41 UTC, reset o 17:50 UTC. Plany 5.2 i 5.5 trwały 132,6 i 130,3 min (pozostałe plany 4–9 min) i skończyły się 2–4 min po resecie (17:52 i 17:54 UTC). Prawdopodobnie czekały na reset limitu; bez zapisów sesji to niepotwierdzone. | `build-metrics.jsonl` wiersze 5.2 i 5.5 (`limit_snapshots`); `.agents/skills/fp-lead-core/references/ticket-builds.md:28`; `5.5-plan-probe` 16:46, `5.5-plan-handoff.md` 18:51 | proces: X1 |
| P2 | **Biegi obciążeniowe 5.2 zrobiły czerwoną bramkę 5.5.** Dev 5.2 uruchomił 5 biegów pod 40 procesami pętli CPU (19:26–19:34, `5.2-dev-load-1..5.log`). W tym czasie biegła bramka dev 5.5 (log 19:40): `npm-test-edge` 12 z 111 czerwonych, „Edge cleanup failed: the Edge process … did not exit”, krok trwał 659,9 s; `coverage-map` czerwony jako skutek. Kod 5.5 nie był przyczyną: druga bramka na tym samym kodzie przeszła. Żaden wpis DW nie zapisuje, że sprzątanie Edge w harnessie L3 pada pod obciążeniem CPU, choć `ticket-builds.md:74` mówi, że test niestabilny to wpis DW. Epic Lead zarządził jeden ponowny bieg `(auto)`. | `%TEMP%\mediastation-briefs\5.5-dev-gate-console.log`; stan Epic Leada, wpis 2026-12-11 23:45; plan 5.5:187-188 | defer: DW-484; proces: X2, X3 |
| P3 | **Wakeup Epic Leada nie zadziałał przez ok. 4,5 h.** Watchdog 2 h ustawiony o 18:58 nie odpalił; Program Lead zapytał o 23:33. Od ok. 19:40 do 23:33 żadna sesja nie zostawiła pliku: ostatni log obciążenia 5.2 o 19:34, bramka 1 5.5 o 19:40; bramka 5.2 ruszyła o 23:33, bramka 2 5.5 o 23:54. Przyczyna nieznana (brak zapisów sesji). Nagłówek pliku stanu Epic Leada przez cały bieg mówi `next_watchdog: 2026-12-11 18:50`, `updated: 16:50`; rodzic nie mógł z niego odczytać spóźnionego wakeupu. To samo w plikach stanu 5.2 (`status: running`, `updated 18:55`) i 5.8 (`status: running`, `updated 06:15`) po końcu ticketu. Wpis „2026-12-12 00:55” stoi przed wpisem „00:43”, a pliki pokazują, że odesłanie 5.5 do merge master było ok. 00:40 (`5.5-ticket-handoff.md` 00:40, Dev 5.5 #2 00:41–00:42). | `epic-epic-luki-mapy-state.md` (nagłówek; wpisy 18:58, 23:45, 00:55, 00:43); `5.2-ticket-state.md`; `5.8-ticket-state.md`; czasy plików w `%TEMP%\mediastation-briefs` | proces: X4 |
| P4 | **Metryki liczą przerwę jako czas aktywny.** Dev 5.2: `wall_min` 301,1 = `active_min` 301,1; dev 5.5: 322,8 = 322,8; plany 5.2 i 5.5: 132,6 i 130,3 = wall. Oba okna zawierają przerwę z P1 albo P3. Wykrywanie bezczynności działa w innych biegach (dev 5.7: 19,9 z 39,8 min). Linia `summary` „Weekly limit during the builds: +22 pp” sumuje tickety 5.2 (+7) i 5.5 (+8), które biegły w tym samym oknie; linia „whole span” daje +15 pp i jest właściwa. | `build-metrics.jsonl`; wynik `build_metrics.py summary` | proces: X5 |
| P5 | **Ponowny bieg bramki po błędzie środowiska: dwa różne wzorce.** 5.8: Dev #1 `blocked` na `check-run-entries [7]` (`Start-Process`, „A device attached to the system is not functioning”, `check-run-entries.ps1:970`); macierz planu pozwalała ponowić tylko przy znanym DW; Ticket Lead zdecydował `(auto)` błąd środowiska, wpis DW-483, jeden ponowny bieg (zielony, 1208 s). Koszt: Dev #1 22,4 min, 0,80 USD. 5.5: ponowny bieg bez wpisu DW (P2). Reguła `ticket-builds.md:74` nie mówi, jak ticket bez zmiany kodu dostaje zieloną bramkę przy nowej czerwieni z zewnątrz. | handoff 5.8 i dev 5.8; plan 5.8:95-106, :112, :149; DW-483 | proces: X3 |
| P6 | **Pozostałość X2 poprzedniego retro.** `_bmad/custom/fp-lead-core.toml:52` (`merge_checks`) dalej mówi „about 16 min”. AGENTS.md:53 już mówi 19–23 min. | `fp-lead-core.toml:52`; AGENTS.md:53 | proces: X6 |
| P7 | **Konflikt w `deferred-work.md` przy równoległych ticketach.** 5.2 i 5.5 dopisały wpisy DW na końcu pliku. Merge master 5.5 miał konflikt; etap merge master (X11 epiki 4) rozwiązał go w 1,4 min, potem bramka scalająca 20 min. | handoff Dev 5.5 #2; `5.5-dev-2-conflicts.txt`; metryki 5.5 dev #2 | accept (etap merge master zadziałał) |
| P8 | **Co działało.** Każdy z 8 ticketów ma `GATE PASS` na swoim kodzie. Mutacje w kopii roboczej dały czerwień (5.3 M1/M2, 5.4 M1/M2, 5.6 M1/M2, 5.7 M1–M4). Przypadek ujemny mapy (`No_such_test`) w 5 planach. Pozycje X4–X11 epiki 4 zadziałały w tej epice: Dev commituje po ścieżce, bramka w tle, etap merge master, handoffy z faktami. Tickety 5.1–5.8 po P3 szły jeden po drugim w 44–69 min wall. | plany; handoffy; metryki | – |

## Behavior verification

Runtime aplikacji nie był uruchomiony: żywe checki są wyłączone, retro nie uruchamia aplikacji. Jedyna zmiana kodu produktu (5.6, `HostEnabledFields`) nie zmienia działania według planu 5.6:36; jej wywołanie w `CompositionRoot` nie ma testu (D1). Część żywa 15 pozycji (zapisana w ich `reason`) zostaje dla żywego biegu epiki `epic-zywy-bieg-raz-na-epike`.

Ewidencja automatyczna z logów (retro nie powtórzyło biegów): bramka `-Ref 5.8b` na kodzie równym `master` `3ab0ed60`: `GATE PASS`, `DOTNET passed=6406 failed=0`, `MAP covered=33 live-only=252 gap=0`, `MAPTEST PASS`, `EPICTESTS total=46 failed=0`; `ci.yml` ma jedno wywołanie `run-gates.ps1 -Ref ci`, 12 `CiWorkflowTests` PASS (plan 5.8:114-135).

## Previous-retro follow-through

Poprzednie retro: `epic-kontrakt-strony-headless-retrospective.md` (sekcja Action items, linie 170–273). R1–R5 i E1–E4 zapisane tam jako zrobione.

| Pozycja | Właściciel | Wylądowała? | Dowód |
|---|---|---|---|
| E5: reguła +2 min wobec pomiaru końcowego, zapis w Notes | Epic Lead | tak | `epic-kontrakt-strony-headless.md:70`; `dd45020c` |
| E6: Notes, zmiana decyzji 4.3 na `web/tsconfig.edge.json` | Epic Lead | tak | `epic-kontrakt-strony-headless.md:71`; `dd45020c` |
| X1: AGENTS.md Web tests, czego potrzebują testy | Process Lead | tak | AGENTS.md:65; `71348e3e` |
| X2: bramka ok. 19 min, nie 16 | Process Lead | częściowo | AGENTS.md:53 tak; `_bmad/custom/fp-lead-core.toml:52` nadal „about 16 min” (P6) |
| X3: `config.user.toml` w nowym worktree | Process Lead | tak | `tools/ensure-worktree-base.ps1:19, 70-72, 243-246`; `sessions.md:62`; `71348e3e` |
| X4: czym commituje Dev | Process Lead | tak | `fp-ticket-lead/SKILL.md:45`; `420d2f31` |
| X5: bramka w tle, limit ≥ 45 min | Process Lead | tak | `fp-ticket-lead/SKILL.md:46`; `bmad-build-auto.toml:41`; `420d2f31`, `07f2848f` |
| X6: Finalize, Auto Run Result, log review przed bramką | Process Lead | tak | `bmad-build-auto.toml:40, 42, 43`; `420d2f31`. Zastrzeżenie: Auto Run Result nieaktualny w planach 5.5:210 i 5.8:152 |
| X7: plik handoffu z faktami | Process Lead | tak | `fp-ticket-lead/SKILL.md:86`; `063ccf98`; handoffy 5.1–5.8 mają fakty |
| X8: metryki limitu tygodniowego epiki | Process Lead | tak | `66a58ce6`, `6f2bbd63`; zastrzeżenie: P4 (suma nakładających się ticketów) |
| X9: pułapka `__COMPAT_LAYER` zawężona do żywych checków | Process Lead | tak | AGENTS.md:77; `71348e3e` |
| X10: etap nie pracuje po handoffie | Process Lead | tak | `fp-ticket-lead/SKILL.md:44, 48, 86`; `420d2f31` |
| X11: etap merge master | Process Lead | tak | `fp-ticket-lead/references/merge-master.md`; `420d2f31`, `063ccf98`, `6ce7fd2e`; użyty w 5.5 (P7) |
| W1–W6: AD-18, AD-19, AD-20, AD-22, AD-23 | Winston | tak | `f8478584`, merge `b7bf9773`; ARCH:1012, :1038, :1053–1106, :1119, :1160, :1180, :1250, :1259, :1321 |
| DW-470 (owner epic-luki-mapy) | epika | tak | `deferred-work.md:5010-5013`, 5.2 `4dbdaca5` |
| DW-471, DW-472, DW-477, DW-445, DW-446, DW-447, DW-464, DW-465 | epika → backlog | przeniesione | Notes 2026-12-11 (`epic-luki-mapy.md:47`); `4577f5eb`; wpisy otwarte z właścicielem `backlog` |
| DW-473 | epika → odbiór użytkownika (U6 epiki 4) | przeniesione | Notes 2026-12-11; `deferred-work.md:5039-5044` |
| DW-434, DW-455, DW-463, DW-466 | epika | tak | `deferred-work.md:4591`, `:4927-4930`, `:4938-4941`, `:4971-4974` |

## Action items

Wszystkie pozycje to propozycje. Retro nic nie stosuje. Nowe tickety dopisuje Sofia przez Epic Leada. Linie `process:` idą przez Program Leada do Process Leada. Zmiany architektury idą przez Initiative Leada do Winstona.

### (a) Remediacja: nowe tickety tej epiki (proponowane)

Stan 2026-12-23: oba zrobione (5.9 merge `228f54f1`, 5.10 merge `0979bb8b`; dowody w sekcji „Aktualizacja 2026-12-23”). Sofia (`bmad-agent-po`) dopisuje je jako 5.9 i 5.10, `hitl = false`, `after` 5.8. Żaden nie wymaga żywego biegu, Edge ani konta. Oba poprawiają wierność pozycji `covered`, którą ta epika zapisała.

| # | Ticket | Zakres i verify | Źródło |
|---|---|---|---|
| **R1** | **Pozycje M3 i `install#6` sprawdzają produkt, nie kopię** — zrobione (5.9) | (a) Test wpisu `moonlightHostEnabled` przez prawdziwą ścieżkę `CompositionRoot` (szew `internal`, który bierze `LoadedConfig` i `log`) albo reguła źródłowa, że `CompositionRoot` loguje ten wpis tylko przez `HostEnabledFields` z `config.Settings.MoonlightExe`. (b) `SuperviseMode.ProcessChildLauncher` jako `internal`; `SupervisorStandIn` go używa zamiast kopii. (c) Odczyt procesów przez całe okno ciszy (np. co 250 ms), nie raz po nim. (d) `EndAsync` łapie też `Win32Exception` i `FailException`; `GetProcessById` sprawdza obraz i czas startu. (e) `reason` obu pozycji mapy mówi dokładnie, co test sprawdza. Verify: mutacja `null` zamiast `config.Settings.MoonlightExe` w `CompositionRoot.cs:684` daje czerwień; mutacja launchera produktu (dziecko kończy się z nadzorcą) daje czerwień; bramka `GATE PASS`, `MAP … gap=0`. | D1, D2, D5 |
| **R2** | **`InstallScriptTests` nie może dotknąć prawdziwych danych ani zadań** — zrobione (5.10) | Migawka prawdziwego `%LOCALAPPDATA%\MediaStation` i `%LOCALAPPDATA%\Programs\MediaStation`: lista plików i czasy zapisu, porównane po biegu. Sterownik definiuje zaślepki rzucające dla każdego polecenia modułu `ScheduledTasks` i funkcję `schtasks`; pozwala tylko na pięć zapisanych. Verify: mutacja wycieku `LOCALAPPDATA` (dziecko pisze do prawdziwego korzenia) daje czerwień; mutacja z `Start-ScheduledTask` w kopii `install.ps1` daje kod 99 strażnika; bramka `GATE PASS`. | D3 |

Jeśli Epic Lead nie chce remediacji przed odbiorem, R1 i R2 idą jako wpisy DW (medium, właściciel `backlog`), a U2 zostaje w odbiorze.

### Akcje dla Epic Leada (bez ticketu)

| # | Akcja | Źródło |
|---|---|---|
| E1 | Poprawić Notes 2026-12-12: 1211 s to bramka dev 5.7 tej epiki (plan 5.7:183), nie koniec epiki 4. Zapisać, że pomiar bazowy bez `__COMPAT_LAYER` nie istnieje, więc „brak przyrostu” nie jest pokazany; zostaje „1208 s poniżej progu 1477 s”. | A6 |
| E2 | Dopisać w Notes jedną linię: 5.6 zmienił 2 pliki `src/` (`HostEnabledFields`, 17 linii, bez zmiany działania), co dozwolił ticket; zdanie z 2026-12-06 „bez zmiany kodu produkcyjnego” ma ten wyjątek. | A1 |
| E3 | Przez Sofię: dopisać R1 i R2 jako 5.9 i 5.10 albo jako wpisy DW (medium, `backlog`). | (a) |
| E4 | Przez Sofię: dopisać wpisy DW-484 do `-4` (niżej) i nadać numery przy merge'u tego retro. | P2, D4–D7, A2, A4 |

### Nowe wpisy `deferred-work.md` (proponowane; numer nadaje Epic Lead)

Numery nadane 2026-12-12 (Sofia, remediacja): DW-484 (dawniej `DW-NEW-retro-luki-1`), DW-485 (`-2`), DW-486 (`-3`), DW-487 (`-4`); wpisy są w `deferred-work.md`, właściciel `backlog`.

| Wpis | Treść | Właściciel | Severity | Źródło |
|---|---|---|---|---|
| DW-484 | Harness L3 pod obciążeniem CPU: „Edge cleanup failed: the Edge process … did not exit” (`web/page/edge/harness.ts:461-463`); 12 z 111 testów `vitest-edge` czerwonych w bramce dev 5.5, gdy biegły biegi obciążeniowe 5.2 (40 procesów pętli CPU); krok `npm-test-edge` 659,9 s. Ponowny bieg zielony. Ten sam kształt może się pokazać na `windows-latest`. | backlog | low | P2; `5.5-dev-gate-console.log` |
| DW-485 | `TestWait.AdvanceUntil/AdvanceUntilAsync` przesuwają sztuczny zegar bez bariery terminu hosta, a dokumentacja (`TestWait.cs:11-12, 57-58`) mówi, że szybkość maszyny nie może dać czerwieni; `HasTimerDueAt` nie zapomina starych terminów (`BrowserHostTests.Support.cs:22-31`); `TestWaitTests` ma granice `watch.Elapsed < 2 s` (`:36, 47, 69, 84`) i nie sprawdza, że strażnik czeka pełne `HangGuard`; czekanie ujemne (100 ms, 150 ms, 5 s) bez bariery dodatniej w 5.1, 5.3, 5.6. | backlog | low | D4, A4 |
| DW-486 | Lint 5.7 w `check-checks-module.ps1`: `Invoke-NoExeChild` (`:2445-2467`) bez limitu czasu i zależny od kolejności linii checku; `@(Get-StepsLiteral)` daje 1 dla `$null` (`:2475`); `Get-CommandArgText` (`:2432`) nie czyta `-Id:'3'`; stałe liczby w `Get-AudioTilesWiringProblems` (`:2589`); self-test kroku 6 `check-release-package.ps1:446-453` z ukrytym limitem 5 s i bez przypięcia marginesu `-5` (`:200`). | backlog | low | D6 |
| DW-487 | Pomocniki procesów w testach: trzy osobne sprzątania (`BrowserHostTests.RealProcess.cs:128-156` bez `HangGuard` i bez `Dispose`, `SupervisorKillTests.cs:130-154`, `BrowserProcessLauncherTests.cs:57-70`); dzieci żyją do 10 min po awarii hosta (`SupervisorStandIn.cs:35`, `ping -n 600`); wyjątki poza filtrem w `LoopbackCdpServer.cs:107` i `SupervisorKillTests.cs:193`; `cmd.exe` bez `CreateNoWindow` w teście bez cechy `Desktop` (`BrowserProcessLauncherTests.cs:52`); drugi równoległy bieg testów psuje zbiór procesów (`SupervisorKillTests.cs:37`). | backlog | low | A2, D5, D7 |

### (b) Do odbioru użytkownika (lista odbioru)

Epika dodaje testy bez pulpitu. Odbiór jest krótki. Plan odbioru pisze Initiative Lead (`fp-acceptance`). Żaden punkt nie wymaga konta Netflix ani foregroundu.

1. **U1: bramka na UM760.** `pwsh -NoProfile -File tools/run-gates.ps1 -Ref um760-luki`. Oczekiwane: `GATE PASS`; `DOTNET passed=6406 failed=0` (lub więcej); `MAP covered=33 live-only=252 gap=0`; `MAPTEST PASS`. Zapisać czas wobec 1208 s z ALDER. W czasie biegu nie pokazuje się żadne okno, także okno konsoli (D7). Od 5.10: działająca aplikacja MediaStation tego samego użytkownika daje czerwień `InstallScriptTests` z nazwanym wpisem (A10).
2. **U2: po bramce nic nie zostaje.** W Menedżerze zadań nie ma `MediaStation.App.Tests.exe` ani `PING.EXE` z testów. W Harmonogramie zadań nie ma nowego zadania `MediaStation-*` z czasu bramki. Pliki w `%LOCALAPPDATA%\MediaStation` mają czasy zapisu sprzed bramki (D3, D5).
3. **U3: CI na runnerze GitHub.** Bieg `ci.yml` zielony. Czerwony `check-run-entries [7]` na `Start-Process` to DW-483, nie regresja.
4. **U4: decyzje `(auto)` do ewentualnego cofnięcia:**
   - 15 pozycji `covered` z częścią żywą w `reason`, 0 nowych `live-only` (Notes 2026-12-11; A5);
   - 5.6 zmienia `CompositionRoot.cs` i `MoonlightCli.cs` (A1);
   - nadzorca testu przez `DOTNET_STARTUP_HOOKS`, nie przez inicjalizator modułu (plan 5.6:97, :212);
   - 5.4 linkuje `BrowserProcess.cs` z dublerem `Win32ProcessSnapshot` (plan 5.4:132);
   - 5.3 i 5.4 bez pomocnika loopback z 5.1 (A2);
   - 5.7 D3 zostaje w DW-431 z severity low, bo przypadek `lock` kosztuje ok. 8 min bramki (plan 5.7:151);
   - czas bramki zostaje (1208 s), bez follow-upu (Notes 2026-12-12; A6);
   - 5.8: jeden ponowny bieg bramki po błędzie środowiska, DW-483 (P5);
   - 5.5: jeden ponowny bieg po czerwieni od obciążenia 5.2, bez wpisu DW (P2);
   - DW-445–447, DW-464, DW-465, DW-471, DW-472, DW-477 przeniesione do `backlog`; DW-473 do odbioru użytkownika (Notes 2026-12-11).
5. **U5 (opcjonalnie, DW-473):** jak U6 epiki 4: na UM760, jeśli użytkownik i tak otwiera Netflix, pierścień w modalu tytułu stoi na „Odtwórz”, nie na „Moja lista”.

### (c) Proces (linie `process:`; dowód to id pozycji retro)

| # | Linia |
|---|---|
| X1 | `process: fp-lead-core references/ticket-builds.md "How many at once" — warunek five_hour poniżej 50 % dotyczy też startu pierwszej pary, gdy żaden ticket nie biegnie: czytać bieżące zużycie konta (build_metrics.py limit) przed każdym startem obok innego; 5.2 i 5.5 startowały razem przy 72-74 %, a ich plany trwały 130-133 min zamiast 4-9 (retro epic-luki-mapy P1)` |
| X2 | `process: fp-ticket-lead albo fp-lead-core ticket-builds.md — bieg obciążeniowy (procesy pętli CPU) trzyma gate-mutex albo biegnie tylko, gdy żadna inna bramka nie biegnie; biegi obciążeniowe 5.2 dały czerwony npm-test-edge w bramce 5.5 (retro epic-luki-mapy P2)` |
| X3 | `process: fp-ticket-lead i fp-lead-core ticket-builds.md:74 — jedna reguła dla czerwieni bez związku z kodem ticketu (inna bramka, obciążenie, błąd środowiska): wpis DW kruchego testu albo kroku, potem jeden ponowny bieg; 5.8 zrobił tak (auto), 5.5 ponowił bez wpisu DW (retro epic-luki-mapy P2, P5)` |
| X4 | `process: fp-lead-core state file — Lead przy każdym wakeupie zmienia nagłówek (status, next_watchdog, updated), wpisy idą w kolejności czasu, a rodzic przy swoim wakeupie czyta next_watchdog dziecka i budzi je, gdy termin minął; wakeup Epic Leada z 18:58 nie zadziałał do 23:33, nagłówek przez cały bieg mówił 18:50 (retro epic-luki-mapy P3)` |
| X5 | `process: fp-lead-core scripts/build_metrics.py — (a) summary: linia "Weekly limit during the builds" nie sumuje ticketów, które biegły w tym samym oknie (5.2 +7 i 5.5 +8 przy +15 pp całego okna); (b) okno bez wpisów transkryptu (19:40-23:33) nie jest czasem aktywnym; dev 5.2 i 5.5 mają active = wall (retro epic-luki-mapy P4)` |
| X6 | `process: _bmad/custom/fp-lead-core.toml merge_checks:52 — "about 16 min" na "about 19-23 min" jak AGENTS.md:53; pozostałość X2 retro epic-kontrakt-strony-headless (retro epic-luki-mapy P6)` |
| X7 | `process: fp-epic-lead — gdy środowisko bramki zmieniło się od ostatniego pomiaru (np. __COMPAT_LAYER), Epic Lead mierzy bazę na master przed pierwszym merge'em; 1357 s ze zmienną nie dało porównania i Notes pomyliły 1211 s (5.7) z końcem epiki 4 (retro epic-luki-mapy A6)` |

### (d) Dla właściciela architektury (Winston, przez Initiative Leada; retro nie edytuje)

| # | Dokument | Zmiana | Zgłosiły |
|---|---|---|---|
| W1 | AD-18 (`architecture-mediastation.md:1015-1027`) | Zdanie: test xUnit z gniazdem loopback (`127.0.0.1`, port 0), z prawdziwym procesem potomnym bez okna (np. `ping.exe`, exe projektu testów jako nadzorca przez `DOTNET_STARTUP_HOOKS`) albo z `tools/install.ps1` na zaślepkach poleceń zadania i z `LOCALAPPDATA` w folderze tymczasowym, bez Edge i bez cechy `Desktop`, to L1 bez zasobu i biegnie w bramce. Warunki: test nie zmienia prawdziwych danych użytkownika ani Task Scheduler i nie zostawia procesów (D3, D5). | 5.1 (Open 1), 5.4, 5.5, 5.6; brief retro |
| W2 | AD-22 (`:1259`) i `tools/coverage-map.schema.md:27` | Schema mówi tylko „Optional for `covered`”. Dopisać, jak w AD-22, że `reason` przy `covered` nazywa część żywą, a `covered` z takim `reason` spełnia R2 („gap=0”). | A5; 5.1 (Open 1) |
| W3 | AD-20 (`:1180`) | Czas bramki: 1208 s wall (suma kroków 1204,7 s) na ALDER bez `__COMPAT_LAYER`, `-Ref 5.8b`, 2026-12-12; 1357 s było ze zmienną. | A6 |

## Decision records

Bieg headless: retro tylko proponuje, nic nie zapisuje. W repo jest 5 ADR (`src/MediaStation.App/Hosts/Browser/adr-*.md`, `tools/adr-*.md`). Żaden nie zapisuje decyzji niżej.

| Propozycja | Plan i commit | Test (trudno odwrócić, zaskakuje, kompromis) | Stan |
|---|---|---|---|
| `tests/MediaStation.Core.Tests/adr-test-waits-hang-guard-or-fake-time.md`: każde czekanie w testach hosta kończy się albo na strażniku zawieszenia 30 s (`TestWait.HangGuard`, czekanie na pracę wątków), albo na limicie czasu sztucznego (pętle, które przesuwają sztuczny zegar). Powód z planu: bramka obciąża każdy rdzeń, więc limit 5–10 s ściany robił czerwień z wolnej maszyny (DW-463, DW-466, DW-434). Kompromis: test ujemny jest czerwony dopiero po 30 s. Retro dodaje zastrzeżenie D4. | plan 5.2:110, :180; `4dbdaca5`, merge `9f137a22` | tak: konwencja całego zestawu testów, użyta w 5.1, 5.4, 5.6; zaskakuje bez kontekstu (30 s w testach jednostkowych) | proponowany, niezapisany |
| `tests/MediaStation.App.Tests/adr-supervisor-stand-in-startup-hook.md`: prawdziwy nadzorca w teście to exe projektu testów, które startuje rolę nadzorcy z hooka `DOTNET_STARTUP_HOOKS` (`StartupHook.cs`), nie z inicjalizatora modułu i nie z osobnego projektu pomocniczego. Powód z planu: inicjalizator modułu trzymał blokadę i blokował wątki puli, test wisiał. | plan 5.6:97, :146, :212; `fe39bf3e`, merge `72302135` | tak: zaskakuje bez kontekstu; kompromis wobec projektu pomocniczego; R1 może zmienić launcher, nie hook | proponowany, niezapisany |

Inne decyzje nie dostają ADR: `covered` z częścią żywą w `reason` zapisuje AD-22 (`:1259`); dubler `Win32ProcessSnapshot` (5.4) i świadek tabeli TCP (5.1) to łatwo odwracalne wybory testów; D3 w DW-431 (5.7) zapisuje wpis DW.

## Acceptance verdict

**accepted-with-open-items** (werdykt maszyny; kryteria zadeklarowane w pliku epiki, Done when 1–3; brak decyzji człowieka).

- `pending_tickets` jest puste: 10 z 10 `done` (stan 2026-12-23, z remediacją 5.9 i 5.10).
- Done when 1: spełniony. Mapa ma `gap=0`; 15 pozycji z właścicielem `epic-luki-mapy` ma test bez pulpitu (porównanie `dd45020c` z `3ab0ed60`; 14 nazw testów istnieje w kodzie).
- Done when 2: spełniony. 46 testów epiki jest w inwentarzu bramki jako wykonane i zaliczone (`EPICTESTS total=46 failed=0`); `ci.yml` uruchamia tę samą bramkę (`-Ref ci`, 12 `CiWorkflowTests` PASS); `MAPTEST PASS` (plan 5.8:114-135).
- Done when 3: spełniony bez nowej pozycji `live-only`. Każdy nowy `reason` przy `covered` cytuje AD-18. To decyzja 2026-12-11 `(auto)` (A5); użytkownik może ją cofnąć (U4).
- Bramka końcowa `GATE PASS`, 1208 s, poniżej progu 1477 s. Po remediacji: bramka 3 ticketu 5.10 na drzewie z 5.9 i 5.10, `GATE PASS`, 1200 s.
- Żaden finding nie blokuje kryteriów. D1–D3 (medium) były lukami wierności testów. R1 (5.9) i R2 (5.10) je zamknęły; dowody to mutacje M1–M3 każdego ticketu i bramki `GATE PASS` (1197 s, 1200 s) z `MAP covered=33 live-only=252 gap=0`.
- Aktualizacja 2026-12-23: werdykt zostaje **accepted-with-open-items**. Pozycje otwarte z właścicielami: DW-484 do DW-489 i DW-494 (backlog; DW-488 medium: użycie launchera w `SuperviseMode.Start` bez testu), U1–U5 (odbiór użytkownika), DW-479–483 (backlog). R1, R2, E1–E4, W1–W3 i X1–X7 nie są już otwarte (sekcja „Aktualizacja 2026-12-23”).
- Werdykt maszyny nie jest odbiorem użytkownika. Tylko jego „accepted” pozwala Sofii zamknąć epikę.

## Open questions

1. ~~Czy R1 i R2 idą jako tickety 5.9 i 5.10 przed odbiorem, czy jako wpisy DW?~~ Rozstrzygnięte: tickety przed odbiorem (`epic-luki-mapy.md:51`), oba `done`.
2. Dlaczego żadna sesja nie pracowała od ok. 19:40 do 23:33 (P3)? Bez zapisów sesji retro tego nie ustali.
3. Czy plany 5.2 i 5.5 czekały na reset limitu 5 h (P1)? Pasują czasy, ale brak zapisów sesji.
4. Ile trwa bramka na UM760 i na runnerze GitHub (U1, U3)?
5. Czy sprzątanie Edge w harnessie L3 pada pod obciążeniem także na `windows-latest` (DW-484)?
6. Czy na UM760 z działającym kioskiem testy `InstallScriptTests` w bramce dają czerwień z wpisem logów (A10)? Wtedy U1 na UM760 wymaga zamkniętej aplikacji.

## Assumptions

- Epika z briefu: folder `_bmad-output/initiative-headless-tests/tickets/epic-luki-mapy/`; `tickets.py status <folder>` bez błędu; `pending_tickets` puste; maszyna ALDER (`ALDER`, `B760 Pro RS/D4`).
- Werdykt maszyny `accepted-with-open-items` bez decyzji człowieka.
- Zakresy: diff każdego merge'a `Merge ticket 5.<n>` wobec pierwszego rodzica dla przypisania do ticketu; zakres `6c65f3dd..3ab0ed60` bez `_bmad-output/`, `.agents/`, `_bmad/` dla widoków zbiorczych i przeglądu. `git_evidence.py` raz na całym zakresie (13 z 19 merge'y zmierzonych; reszta to merge'e `master` do gałęzi ticketów). Nie liczono zakresów „baseline do baseline”: każdy ticket od 5.1 startował po merge'u poprzedniego, więc diff merge'a jest dokładny.
- Plany czytał subagent (odnośniki `plan 5.x:<linia>`). Follow-through poprzedniego retro sprawdzał subagent. Przegląd diffu: subagent ze skillem `bmad-review`, trzy soczewki równolegle, bez biegów testów. Retro sprawdziło w źródle: D1 (`CompositionRoot.cs:684`, `MoonlightCli.cs:66-75`), D2 (`SupervisorStandIn.cs:93-103`, `SupervisorKillTests.cs:64-75`), D3 (`InstallScriptTests.cs:205-222`), D4 (`TestWait.cs:8-14, 54-74`, `FakeStep` 100 ms), A6 (plan 5.7:183, Notes :49), P6 (`fp-lead-core.toml:52`), W1 (ARCH:1015-1027), mapę (porównanie JSON), czas i wynik bramki końcowej (`5.8b-gate-console.log`), metryki (`build_metrics.py summary`).
- Czasy bez strefy to czas lokalny ALDER (UTC+1); czasy snapshotów limitu są w UTC, jak w `build-metrics.jsonl`.
- Brak transkryptów sesji: lekcje procesu z planów, handoffów, plików stanu, metryk, logów i gita. P1 i P3 podają fakty i czasy, nie przyczynę.
- Retro nie pisze wpisów do `deferred-work.md`: DW-484 do `-4` są tylko w tym dokumencie (E4). Dokument to jedyny zapis tego biegu.
- Propozycje R1, R2, E1–E4, X1–X7, W1–W3, U1–U5 i dwa ADR są bez zgody człowieka (headless).
- Aktualizacja 2026-12-23 (headless, ALDER): epika z briefu Initiative Leada; `tickets.py status <folder>` bez błędu, 10 z 10 `done`, `pending_tickets` puste. Werdykt maszyny `accepted-with-open-items` zostaje bez decyzji człowieka. Aktualizacja czytała plany 5.9 i 5.10, merge'e `228f54f1` i `0979bb8b` (`git diff --stat` wobec pierwszego rodzica), wpisy DW-488, DW-489, DW-494 i kod na `master` `6d15f3db` (linie w tabeli R1/R2). Nie uruchamiała testów, bramki ani przeglądu `bmad-review` diffu 5.9 i 5.10: każdy ticket miał przegląd `thorough` z 4 soczewkami (31 i 23 ustalenia, triage w planach). Ustalenia A9–A11 i stan pozycji E, W, X pochodzą z planów, commitów i plików na `master`. Plik planu odbioru nie zmienia się.
