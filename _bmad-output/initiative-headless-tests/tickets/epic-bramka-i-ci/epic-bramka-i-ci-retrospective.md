---
epic: epic-bramka-i-ci
date: 2026-12-03
verdict: accepted-with-open-items
criteria: declared
headless: true
---

# Retrospektywa: epic-bramka-i-ci

Bieg: `bmad-retrospective -H`, ALDER (`COMPUTERNAME` = ALDER, płyta `B760 Pro RS/D4`), 2026-12-03, HEAD `ced37ca`. Żywe checki wyłączone: retro czyta pliki i git, uruchamia `run-gates.ps1 -SelfTest` i jeden pełny bieg bramki. Nie uruchamia aplikacji, Edge z oknem, `tools/check-*` (poza `-SelfTest` przez bramkę) ani niczego na koncie Netflix.

## Epic summary

Epika: `_bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/` (MED-18), 12 ticketów. `tickets.py status`: 12 z 12 `done`, `pending_tickets` puste, żaden ticket nie stoi na `built`.

| Ref | Ticket | Stan | Baseline planu | Etapy (`build-metrics.jsonl`) |
|-----|--------|------|----------------|-------------------------------|
| 2.1 | skille `fp-ticket-lead` i `fp-verification`: granica żywego checku | done | brak (plan to zaślepka) | brak linii; Ticket Lead sam, `d73be81` |
| 2.2 | strażnik L0 cechy `Desktop` | done | `c0b5c1c` | plan, dev, review; 9,85 USD |
| 2.3 | DW-348 mutex | done | `c0b5c1c` | plan, dev; 3,05 USD |
| 2.11 | DW-405 quit hosta (dodany przez Sofię) | done | `9072cdf` | plan, dev; 4,13 USD |
| 2.12 | DW-395 i DW-406 (dodany przez Sofię) | done | `9b1070f` | plan, dev; 7,58 USD |
| 2.4 | `run-gates.ps1` L0–L2 (tracer) | done | `4f0e245` | plan, dev; 7,52 USD |
| 2.5 | self-testy żywych checków w bramce | done | `9c67491` | plan, dev; 5,48 USD |
| 2.6 | czyste testy `check-*`, `-NoDesktop` | done | `2c1b4b6` | plan, dev; 8,74 USD |
| 2.7 | `merge_checks` woła bramkę | done | `a374e0a` | plan, dev; 4,21 USD |
| 2.8 | `ci.yml` | done | `bfda4eb` | plan, dev, review; 12,51 USD |
| 2.9 | `release.yml` woła bramkę | done | `a374e0a` | plan, dev; 5,11 USD |
| 2.10 | dowód `GATE FAIL` | done | `487472b` | plan, dev; 4,90 USD |

Suma 11 linii metryk: 73,08 USD. Wszystkie biegi na ALDER.

**Zakresy.** Buildy szły równolegle w worktree, więc zakresy „baseline do następnego baseline” zachodzą na siebie. Retro czyta jeden zakres całej epiki: `c0b5c1c..ced37ca` (`git_evidence.py`: 87 commitów, 14 merge'y, 12 zmierzonych; dwa merge'e poza osią pierwszego rodzica nie są zmierzone). Przypisanie commitów do ticketów pochodzi z tematów commitów i z merge'y `Merge ticket/2.<n>`. 2.2 i 2.3 mają ten sam baseline; 2.7 i 2.9 też.

**Inwentarz ewidencji.** Dostępne: plik epiki, `tickets.toml`, 12 plików ticketów, 11 planów (plan 2.1 to zaślepka bez treści), `build-metrics.jsonl` (11 linii), handoffy etapów i ticketów w `%TEMP%\mediastation-briefs\2.<n>-*`, plik stanu Epic Leada `epic-epic-bramka-i-ci-state.md`, logi biegów dev (`2.<n>-gate\`, `2.<n>-dev-*.log`), poprzednie retro `epic-granica-zywego-checku-retrospective.md`. Brak: zapisów rozmów sesji (lekcje procesu biorą się z handoffów i pliku stanu, nie z transkryptów); logów merge checków dla 2.7, 2.8, 2.9, 2.10 i 2.1 (patrz P5); linii metryk 2.1.

## Findings

Dyspozycja: **fix now** (ticket remediacji tej epiki albo akcja), **defer** (DW albo odbiór), **accept** (zapisane odstępstwo).

### Przegląd diffu (soczewki adversarial, edge-case, verification-gap)

`bmad-review` nie miał subagentów; trzy soczewki biegły jedna po drugiej na `git diff c0b5c1c..HEAD -- . ':(exclude)_bmad-output'` (28 plików, +3161/−171), z naciskiem na granice ticketów. Zawężenie zapisane.

| # | Ustalenie | Źródło | Granica | Dyspozycja |
|---|-----------|--------|---------|------------|
| D1 | Żaden test automatyczny nie uruchamia `run-gates.ps1 -SelfTest`. `ci.yml` woła tylko `-Ref ci`, a `CiWorkflowTests` zabrania innych przełączników. Self-test biegnie tylko z ręcznego wpisu `merge_checks`. Regresja w parsowaniu TRX albo w werdykcie przejdzie przez CI. Odroczone w 2.6 bez numeru DW. | `RunGatesScriptTests.cs:8`, `CiWorkflowTests.cs:459`, `_bmad/custom/fp-lead-core.toml:42`, plan 2.6:141 | 2.4 ↔ 2.7 ↔ 2.8 | fix now: T1 |
| D2 | Self-test bramki (17 przypadków) nie ma przypadków dla: limitu czasu kroku (`Invoke-TimedChild`, `Stop-OwnTree`), braku hosta PowerShell, TRX, który nie jest poprawnym XML, wyników TRX `Error`/`Timeout`/`Aborted`. | `run-gates.ps1:134-178`, `:213-215`, `:388-392`, `:483-499` | 2.4 / 2.6 | fix now: T1 |
| D3 | DW-411 jest dziś szerszy, niż mówi wpis: od 2.9 (`94dfe47`) także `release.yml` woła bramkę, więc testy App bez cechy `Desktop` z API Win32 biegną przy wydaniu. Wpis nadal mówi, że `release.yml` uruchamia tylko testy Core. Strażnik L0 tych API nie zna (`SystemEvents`, `RegisterPowerSettingNotification`, okno message-only). Dotyczy też `Win32MonitorLookupTests.cs:13`. | `deferred-work.md:4474`, `DesktopTraitGuardTests.cs:18-32` (0 trafień `SystemEvents`), `PowerNotificationsHarnessTests.cs:20`, `SessionEndSignalSourceTests.cs:141`, `SystemEventsDisplayChangeSourceTests.cs:72` | 2.2 ↔ 2.8 ↔ 2.9 | fix now: T3; wynik na runnerze: odbiór U1 |
| D4 | Bliźniaczy test sondy w Moonlight zostaje zależny od czasu: `MoonlightHostTests.A_probe_racing_a_start_gives_one_session_and_no_process_start` ma nadal `Task.Delay(20)` i `Stop` po wyścigu. 2.12 przepisało tylko wersję Native i dodało deterministyczny test z `BlockFirstImagePaths`. Poprawka produktu `424e2e0` jest we wspólnym `ProcessAppHost<TSession>`, więc Moonlight nie ma deterministycznego testu tej poprawki. Test był czerwony w 2.2 (merge check review) i w 2.11 (bieg klasy 3, `MoonlightHostTests.cs:1647`). Nie ma własnego wpisu DW. | `MoonlightHostTests.cs:1634-1661`, `NativeAppHostTests.cs:699-756`, `deferred-work.md:4426`, handoff `2.12-ticket-handoff.md:7` | 2.11 ↔ 2.12 | fix now: T2 |
| D5 | `deferred-work.md` stracił CRLF w merge'u `c7a5b52` (ticket 2.2): oba rodzice mieli CRLF (4409 i 4431 bajtów CR), wynik ma 0. Wcześniej 2.3 zrobiło ten sam obrót i go cofnęło (`547e1e9`, `d417dbc`). `git_evidence` pokazuje +8959/−8879 linii, bez obrotu +85/−5. `.gitattributes` nie ma reguły dla tego pliku, `core.autocrlf=true`. Następna edycja z CRLF obróci plik znowu i znowu zgubi `blame`. | `git cat-file` w `c0b5c1c`, `547e1e9`, `d417dbc`, `c7a5b52`, `HEAD`; `.gitattributes` | merge'e Epic Leada 2.2/2.3 | fix now: T4 |
| D6 | DW-410 nie wymienia `release.yml`: job wydania też ma `timeout-minutes: 60`, a od 2.9 biegnie w nim cała bramka plus pakiet i publikacja. | `release.yml:17`, `deferred-work.md:4465` | 2.9 ↔ 2.4 | defer: A7 (poprawka wpisu), decyzja po U1 |
| D7 | Wydanie testuje inną konfigurację niż wysyła: przed epiką `release.yml` miał `dotnet test ... -c Release`; bramka biegnie w konfiguracji domyślnej, a `package.ps1` publikuje `-c Release`. Decyzja `(auto)` planu 2.9. | `git show c0b5c1c:.github/workflows/release.yml:50`, `run-gates.ps1:11`, plan 2.9:132 | 2.9 ↔ 2.4 | accept (zapis `(auto)` w odbiorze); Above the epic (AD-20) |
| D8 | Przy czerwonej bramce w CI zostaje tylko 20 linii logu na krok; TRX i pełne logi zostają w `%TEMP%` runnera. `CiWorkflowTests` zabrania `upload-artifact`. | `CiWorkflowTests.cs:20`, `ci.yml` | 2.8 | defer: A7 (DW) |
| D9 | Commit w PR uruchamia bramkę dwa razy (`push: ['**']` i `pull_request`), a `concurrency` jest zabronione. | `ci.yml:6-10`, `CiWorkflowTests.cs:20`, plan 2.8:109 | 2.8 | defer: A7 (DW, razem z DW-413) |
| D10 | Stare pliki mogą wejść do liczenia: czyszczenie folderów TRX i self-testów biegnie z `ErrorActionPreference = Continue`, a `Get-TrxCounts` czyta TRX rekursywnie. Zablokowany plik ze starego biegu zostaje i jest liczony; stary `check-netflix-pause-*.out.txt` spełnia strażnika DW-217. | `run-gates.ps1:197`, `:581-582` | 2.4 / 2.5 | defer: A7 (DW) |
| D11 | Lista `-NoDesktop` jest sprawdzona tylko częściowo: przypadek `nodesktop-cases-named` sprawdza, że nazwa ma wywołanie `Report -Name`, nie że wywołanie leży w gałęzi `-not $NoDesktop`. Nowy przypadek pulpitu spoza listy pobiegnie pod `-NoDesktop`. | `check-checks-module.ps1:170-174` | 2.6 ↔ 2.4 | defer: A7 (DW) |
| D12 | Trzy klasy testów czytają tę samą linię tekstu tabel bramki (`$stepTable`, `$pureCheckTable`); przeformatowanie tabeli łamie trzy klasy naraz. | `RunGatesScriptTests.cs:20`, `ReleaseWorkflowTests.cs:261`, `CheckInventoryTests` (`GateTableChecks`), plan 2.4:122 | 2.4 ↔ 2.6 ↔ 2.9 | accept (świadoma decyzja 2.4:122); zapisane, żeby nie wracało |
| D13 | `-StubCase` z nieznaną nazwą daje `GATE PASS` bez biegu kroków. | `run-gates.ps1:89` | 2.4 | accept (odrzucone w triage 2.4:148; workflowy przypina `gate-extra-switch`) |
| D15 | **Bramka na końcowym `master` jest czerwona** (bieg retro, `ced37ca`): `failed: MediaStation.Core.Tests.MoonlightQuitLoopTests.An_answer_in_the_quit_log_and_a_client_that_waits_for_quit_leave_stopping_after_about_a_second`, komunikat `stopped after 00:00:01.6000000` (`MoonlightQuitLoopTests.cs:114`, granica `< 1.6 s`). Ten sam wyścig co DW-405: test woła `AdvanceUntil` zaraz po `CloseApp`, zanim wątek `Stop` odczyta czas startu `quit`, więc zegar testu ucieka o 0,1 s na krok. 2.11 naprawił tylko `MoonlightHostTests`; cztery testy `MoonlightQuitLoopTests` mają ten sam kształt (`AdvanceUntil` w liniach 38, 62, 86, 111; zero `WaitLog`). Bieg nie powtórzony (reguła `merge_checks`: nie powtarzać, żeby ukryć flaky test). Nie ma wpisu DW. Bez poprawki `ci.yml` (U1) bywa losowo czerwony. | `%TEMP%\mediastation-briefs\retro-bramka-gate.log`, TRX w `retro-bramka-gate\trx\MediaStation.Core.Tests\`, `MoonlightQuitLoopTests.cs:99-114`, `deferred-work.md:4426` | 2.11 ↔ reszta zestawu | fix now: T5, przed U1 |
| D14 | `fp-verification/SKILL.md:20` nie ma jawnego wyjątku „`-SelfTest` to nie żywy check” (ma go `fp-ticket-lead/SKILL.md:21` i `AGENTS.md:49`). Verify (2) ticketu 2.1 jest spełnione w treści, nie w brzmieniu. | `.agents/skills/fp-verification/SKILL.md:20` | 2.1 | defer: Above the epic (Smithy, przy następnej zmianie granicy w `epic-zywy-bieg-raz-na-epike`) |

### Widoki zbiorcze

**Architecture delta.** Nowe zależności: `ci.yml` i `release.yml` → `tools/run-gates.ps1` → `tools/run-all-check-selftests.ps1` i 7 czystych `tools/check-*.ps1`; `_bmad/custom/fp-lead-core.toml` (`merge_checks`) → bramka. Testy Core czytają tekst bramki i workflowów (`RunGatesScriptTests`, `CiWorkflowTests`, `ReleaseWorkflowTests`, `CheckInventoryTests`). Cykli brak. Rozbieżność z AD-20: architektura (linia 1058) daje `-NoDesktop` tylko przypadkom okna WinForms i zrzutu ekranu; zbudowane `-NoDesktop` pomija też 7 przypadków `fetch-interceptor-live*` z headless Edge (plan 2.6:152, decyzja briefu). To rozmija się z `AGENTS.md:49`, gdzie headless Edge nie jest pulpitem. Dyspozycja: Above the epic (AD-20).

**Duplication map.** (a) Dwa bliźniacze testy sondy (Native i Moonlight) z tym samym kształtem; 2.12 naprawiło jeden (D4). (b) Trzy klasy testów z tym samym dopasowaniem linii tabeli (D12). (c) Reguła granicy żywego checku stoi nadal w kilku plikach (`AGENTS.md:49`, `sessions.md:35`, `fp-ticket-lead:21`, `fp-verification:20`); 2.1 je wyrównało, brzmienie różni się w szczególe (D14). Inne duplikaty nie wyszły.

**God-class / wzrost rozmiaru.** Największy przyrost kodu: `DesktopTraitGuardTests.cs` (+926, 926 linii, własny lekser C#), `CiWorkflowTests.cs` (+657), `tools/run-gates.ps1` (+609, 609 linii, cztery tickety: 2.4, 2.5, 2.6, 2.10 przez testy), `ReleaseWorkflowTests.cs` (+263). Pliki są nowe i spójne w zakresie; żaden nie jest klasą-bogiem. `run-gates.ps1` warto obserwować: epiki 3 i 4 dopiszą kroki `test:edge` i mapy (plik epiki, Notes).

**Pattern divergence.** (a) Testy workflowów to listy dozwolonych elementów (dokładnie 5 kroków, dokładne klucze `with`); dev 2.8 sam napisał, że mogą być za ostre dla przyszłej zmiany (plan 2.8:174). (b) W 2.5 test C# dostał wyjątek dla nazwy `run-all-check-selftests.ps1`, żeby przejść (plan 2.5:109); zakaz wołania żywego checku zostaje, więc accept. (c) Plany zostawiają niezaznaczone `[ ]` zadań przy `status: done` (2.3:74, 2.9:81, 2.11:76, 2.12:72), front matter 2.3 trzyma `blocked_at` przy `done`, a 2.2 i 2.8 mają `deferred: []` mimo nowych DW. Higiena planów, accept; lekcja P7.

**Spec-to-implementation reconciliation.**

| Done when | Stan | Dowód |
|-----------|------|-------|
| 1. Strażnik L0 cechy `Desktop`; bramka drukuje pominięcia i wykluczone testy `Desktop` (R8, DW-347) | spełnione, z lukami | `DesktopTraitGuardTests.cs`; linia `DOTNET passed=… skipped=0 desktopExcluded=110` w każdym zielonym biegu (plany 2.4–2.10). Luki: DW-407, D3. DW-347 nadal `open` (plan 2.4:108). |
| 2. Ten sam zestaw w `merge_checks`, `ci.yml`, `release.yml`, z `-SelfTest` każdego żywego checku (R10) | spełnione | `ci.yml:58`, `release.yml:53`, `fp-lead-core.toml:41`; krok `selftests` (25 checków × 2 edycje + `node --test`, plan 2.5:168). `merge_checks` ma też `-SelfTest` samej bramki, CI go nie ma (D1). |
| 3. `ci.yml` zielony na `master` na `windows-latest`, bez sekretów i konta (R7) | niewykazane w buildzie | `(auto)` Sofii (plik epiki, Notes): wymaga pushu, idzie do odbioru (U1). Testy statyczne: `CiWorkflowTests` 48/48 (plan 2.9:158). |
| 4. Celowo zepsuty test daje `GATE FAIL` i czerwony workflow | lokalnie spełnione; czerwony workflow w odbiorze | plan 2.10:158-195: trzy próby `GATE FAIL`, wyjście 1 przez kopię kroku `ci.yml`; bieg kontrolny `GATE PASS`. Opakowanie `shell: pwsh` GitHuba nie jest odtworzone (plan 2.10:104). Odbiór U2. |

Odstępstwa od ticketów (accept, `(auto)`, do listy odbioru): verify (1) 2.3 złagodzone (`d8fd52f`); AC4 2.2 przyjęte mimo `-explicit` zamiast `--explicit` (plan 2.2:225); AC2 2.11 przyjęte przy 4 z 5 biegów klasy (handoff 2.11:7); 2.12 przyjęte z jedną czerwienią testu DW-405 w zestawie 2 (handoff 2.12:9); 2.6 rozszerzyło `-NoDesktop` na Edge (plan 2.6:47 wobec ticketu :19); 2.7 zawęziło wpis `Desktop` do `Category=Desktop` (plan 2.7:156 wobec ticketu :19); 2.9 przyjęło trafienie `cache: npm` w verify 2 (plan 2.9:88).

### Proces (z handoffów, pliku stanu i gita; bez transkryptów)

| # | Ustalenie | Źródło | Dyspozycja |
|---|-----------|--------|------------|
| P1 | Kolizja numerów DW przy równoległych sesjach: review 2.2 i Sofia nadali oba DW-406; Epic Lead zmienił numer review na DW-407 w merge'u. | `2.2-review-handoff.md:12,22`, `c7a5b52` (temat commitu), `deferred-work.md:4438` | lekcja: Above the epic |
| P2 | Mirror trackera cofnął stan liści: `9c67491` zmienił `tracker_status` z `done`/`in-progress` na `backlog` w trzech plikach ticketów 2.2, 2.3, 2.11, już scalonych; `ced37ca` dopiero na końcu dał `done` wszystkim 12. Plik epiki ma nadal `tracker_status: backlog`. | `git show 9c67491`, `git show ced37ca`, `epic-bramka-i-ci.md:5` | lekcja: Above the epic |
| P3 | Czas bramki wzrósł z ok. 9 do ok. 15 min na ALDER w 2.6 (czyste testy ok. 367 s, `selftests` ok. 427 s, `dotnet-test` ok. 100 s). Decyzja `(auto)` Ticket Leada 2.6, nie Epic Leada; dotyka każdego merge'u i limitu 60 min w CI (DW-410). Plan 2.9:100 podaje „ok. 11 min”, logi kroków dają ok. 15 min. | plan 2.6:117, `2.6-ticket-handoff.md:4`, plan 2.9:100, `fp-lead-core.toml:41` | accept (do odbioru U1); lekcja: decyzja o czasie bramki należy do Epic Leada |
| P4 | Dwa merge'e (2.7, 2.1) czekały od 04:20 i 04:50 do 08:14 na commit użytkownika (`660e7c5`) w plikach z niezacommitowanymi zmianami. Sofia przewidziała to przy cięciu (plik epiki, Notes). `needs-user` poszedł o 03:10, 04:15 i 06:15. | `epic-epic-bramka-i-ci-state.md` (wpisy 03:10–08:40) | accept; działało zgodnie z regułą „pliki użytkownika” |
| P5 | Brak logów merge checków dla 2.7, 2.8, 2.9, 2.10 i 2.1 w `%TEMP%\mediastation-briefs` (są dla 2.3, 2.4, 2.5, 2.6, 2.11, 2.12). Plik stanu nie zapisuje merge checków tych ticketów. Brak dowodu, że biegły; „no evidence found”, nie „nie biegły”. Retro uzupełnia to biegiem bramki na `master` (Behavior verification). | `ls %TEMP%\mediastation-briefs\2.*-merge*`, plik stanu | lekcja: P5 do Epic Leada |
| P6 | 2.1 zbudowany bez sesji etapów, bez review i bez linii metryk; plan to zaślepka. Zgodne z propozycją A6 poprzedniego retro (ticket dokumentacyjny, `risk = low`), ale bez zapisanej decyzji o trasie. | `2.1-ticket-handoff.md:6`, `build-metrics.jsonl` (11 linii), plan 2.1 | accept; lekcja: Above the epic (metryki) |
| P7 | Plany zostawiają stare pola i niezaznaczone zadania przy `done` (pattern divergence c). | jw. | accept |
| P8 | Łańcuch flaky: każdy ticket stabilizacji (2.3, 2.11, 2.12) widział czerwień innego testu; Sofia dwa razy dopisała ticket (2.11, 2.12) przed tracerem 2.4. Bramka startowała więc na stabilnym zestawie: wszystkie zapisane biegi bramki 2.4–2.10 mają `failed=0 skipped=0`. | plik stanu (22:05–23:50), plany 2.4–2.10 | accept (dobra praktyka: najpierw stabilizacja, potem bramka) |
| P9 | Limit 5 h wyczerpany w 2.12 (99 %) i na starcie 2.4 (100 %); etap planu 2.4 trwał 102,5 min, bo czekał na reset. | `build-metrics.jsonl` (2.12, 2.4) | accept; informacja dla Program Leada |

## Behavior verification

Epika zmienia skrypty bramki, workflowy i testy; jedyna zmiana produktu to `ProcessAppHost.TryReportExisting` (2.12, `424e2e0`). Żywe checki są wyłączone, więc aplikacja nie biegła; zmiana produktu ma dowód z testów i stresu (plan 2.12:103-108), nie z żywego biegu.

Retro uruchomiło na ALDER:

1. `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` na `ced37ca`: `SELFTEST PASS (17 cases)`, wyjście 0.
2. Pełna bramka `pwsh -NoProfile -File tools/run-gates.ps1 -Ref retro-bramka` na `ced37ca` (końcowy `master`), log `%TEMP%\mediastation-briefs\retro-bramka-gate.log`, raz:
   - `FAIL dotnet-test 105.0 s` z jednym `failed: MediaStation.Core.Tests.MoonlightQuitLoopTests.An_answer_in_the_quit_log_and_a_client_that_waits_for_quit_leave_stopping_after_about_a_second` (D15);
   - pozostałe 20 kroków `PASS`: `dotnet-list-desktop`, cztery kroki `npm-*`, `selftests` 429,1 s, 14 czystych checków (razem ok. 367 s);
   - `DOTNET passed=5885 failed=1 skipped=0 desktopExcluded=110`, `CHECKS runs=14 failed=0 desktopExcluded=30`, `GATE FAIL`, wyjście 1;
   - czas sumy kroków ok. 931 s (ok. 15,5 min) na ALDER.

   Wniosek: bramka działa jak zaprojektowano (jedna czerwień daje `GATE FAIL` z nazwą testu), ale `master` po epice nie ma dziś zielonego biegu. Ostatni zapisany zielony bieg całej bramki to bieg kontrolny 2.10 na `73611ef` (plan 2.10). Między nim a `ced37ca` zmieniły się tylko `fp-lead-core.toml`, dwa pliki skilli i pliki `_bmad-output` (2.7, 2.1, `660e7c5`), więc czerwień to flaky test, nie regresja kodu epiki.

GitHub Actions nie biegł nigdy (brak pushu): Done when 3 i czerwony workflow z Done when 4 są w liście odbioru.

## Previous-retro follow-through

Poprzednie retro: `epic-granica-zywego-checku/epic-granica-zywego-checku-retrospective.md`, sekcja Action items.

| Akcja (właściciel) | Wylądowała? | Dowód |
|--------------------|-------------|-------|
| A1: wyjątek headless Edge w `fp-ticket-lead` i `fp-verification` (Initiative Lead) | tak | ticket 2.1, `d73be81`, merge `f4fdbf5`; `fp-ticket-lead/SKILL.md:21`, `fp-verification/SKILL.md:20`. Szczegół: D14. |
| A2: Lead kopiuje linię `Live checks: off` z `sessions.md:35` (Initiative Lead, Program Lead) | tak | wszystkie 12 briefów `2.<n>-ticket.md` mają tę samą linię z wyjątkiem headless Edge (grep: 12 identycznych linii). |
| A3: wpis DW dla niestabilnego testu Moonlight quit (Epic/Initiative Lead) | tak | DW-405 (`deferred-work.md:4417`), ticket 2.11 (`c0b5c1c`), poprawka `2e3024d`, zamknięte `ff333bc`. |
| A4: przy cięciu epiki ze zmianą granicy Sofia wymienia każdy plik reguły (Sofia, Initiative Lead) | tak (zapis) | `epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike.md:53`. Wykonanie przy cięciu tamtej epiki. |
| A5: pitfall pathspec w `AGENTS.md` (`bmad-project-context`) | tak | `AGENTS.md:71`. |
| A6: krótsza ścieżka dla ticketu dokumentacyjnego `risk = low` (Program Lead) | częściowo, bez decyzji | 2.1 poszedł bez etapów (`2.1-ticket-handoff.md:6`), ale `workflow.routes` bez zmian (`fp-lead-core.toml:56-68`) i brak zapisu decyzji. |

## Action items

### Nowe tickety tej epiki (remediacja; proponowane, nie zastosowane)

Sofia (`bmad-agent-po`) dopisuje je do `epic-bramka-i-ci/tickets/tickets.toml` jako 2.13–2.17 (`hitl = false`), T5 pierwszy (bez niego `master` nie ma zielonej bramki), Epic Lead buduje je przez `fp-ticket-lead` przed odbiorem użytkownika. Żaden nie wymaga żywego biegu.

| # | Ticket | Zakres i verify | Źródło |
|---|--------|-----------------|--------|
| **T1** | **Self-test bramki biegnie w CI** | Test xUnit w `MediaStation.Core.Tests` bez cechy `Desktop` uruchamia `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` (wzór: `CheckInventoryTests.cs:145-180`) i wymaga wyjścia 0 i `SELFTEST PASS`; self-test dostaje przypadki: limit czasu kroku, brak hosta, TRX niepoprawny XML, wynik `Error`/`Timeout`/`Aborted`. Verify: test czerwony, gdy jeden przypadek self-testu jest zepsuty; zmierzony przyrost czasu kroku `dotnet-test` w planie (DW-410). | D1, D2 |
| **T2** | **Deterministyczny test sondy Moonlight** | Najpierw wpis DW (następny wolny numer, dziś DW-414) dla czerwieni `MoonlightHostTests.A_probe_racing_a_start…` (`:1647`). Potem test jak w 2.12 dla Native: bez `Task.Delay`, wariant z `BlockFirstImagePaths`, bez `Stop` po wyścigu (DW-408 zostaje). Verify: klasa `MoonlightHostTests` 5 z 5 i pełny bieg 5 z 5 z kodem 0. | D4 |
| **T3** | **Strażnik L0 widzi API Win32 z DW-411** | Lista API strażnika dostaje `SystemEvents`, `RegisterPowerSettingNotification`, okno message-only (`CreateWindowEx`/`HWND_MESSAGE`). Każda klasa, którą to złapie (`PowerNotificationsHarnessTests`, `SessionEndSignalSourceTests`, `SystemEventsDisplayChangeSourceTests`, `Win32MonitorLookupTests`), ma cechę `Desktop` albo stoi na jawnej liście wyjątków strażnika z powodem `(auto)`. Wpis DW-411 dostaje aktualny powód: od 2.9 `release.yml` też je uruchamia. Plan wybiera wariant z dowodu; ostateczny wynik na runnerze daje U1. | D3, DW-411, DW-407 |
| **T5** | **Testy `MoonlightQuitLoopTests` czekają na wpis `quit` (wyścig DW-405)** — pierwszy w kolejności, przed U1 | Najpierw wpis DW (następny wolny numer) dla czerwieni z D15. Potem każdy z czterech testów `MoonlightQuitLoopTests` (linie 38, 62, 86, 111) czeka na wpis `moonlightQuit` przed `AdvanceUntil`, jak `2e3024d` w 2.11; bez luzowania asercji, `src/` bez zmian, chyba że plan wskaże wyścig produktu. Plan szuka tego kształtu także w innych klasach Moonlight. Verify: klasa 5 z 5 i pełna bramka `GATE PASS`. | D15 |
| **T4** | **Stałe końce linii `deferred-work.md`** | Reguła w `.gitattributes` dla `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (jedna wybrana końcówka) i jeden commit normalizacji. Verify: `git diff --ignore-cr-at-eol` bez zmian treści; `git ls-files --eol` pokazuje wybraną końcówkę. | D5 |

### Akcje dla Epic Leada (bez ticketu)

| # | Akcja | Właściciel | Źródło |
|---|-------|-----------|--------|
| A7 | Sofia dopisuje do `deferred-work.md` w jednym commicie: poprawkę lokalizacji DW-410 (`release.yml:17`); nowe wpisy DW dla D8 (brak artefaktów CI), D9 (podwójny bieg PR, przy DW-413), D10 (stare TRX i pliki self-testów), D11 (lista `-NoDesktop`). Numery po T2. Po T4, żeby commit nie obrócił końców linii. | Epic Lead → Sofia (`bmad-agent-po`) | D6, D8–D11 |
| A8 | Przy każdym merge'u zapisać log merge checku (`<ref>-merge-gate.log`, jak każe `merge_checks`) i linię w pliku stanu. | Epic Lead (i Backlog Lead) | P5 |

### Lekcje procesu (proponowane)

| # | Lekcja | Właściciel |
|---|--------|-----------|
| L1 | Decyzja, która zmienia czas bramki dla wszystkich (np. +6 min w 2.6), idzie do Epic Leada jako decyzja epiki, nie zostaje `(auto)` Ticket Leada. | Epic Lead; zapis w `fp-lead-core` (Above the epic) |
| L2 | Sesja równoległa nie nadaje numeru DW; pisze `DW-NEW` i numer nadaje Lead przy merge'u (albo Sofia w jednym commicie). | Above the epic |
| L3 | Mirror trackera nie może cofnąć `tracker_status` liścia, którego `tickets.toml` ma `done`. | Above the epic |
| L4 | Ticket bez sesji etapów nadal dostaje linię metryk (sam etap `ticket`), żeby suma epiki była pełna. | Above the epic |

### Above the epic

| Dokument | Zmiana | Skill |
|----------|--------|-------|
| `architecture-mediastation.md`, AD-20 (linie 696, 1058) | (a) `-NoDesktop` pomija też 7 przypadków `fetch-interceptor-live*` z headless Edge (wbrew sensowi „pulpitu” z `AGENTS.md:49`); zapisać to albo przenieść te przypadki do kroku `test:edge` epiki 4; (b) czas bramki ok. 15 min na ALDER; (c) `skipped` liczy też `NotRunnable` (`Explicit`); (d) bramka testuje w konfiguracji domyślnej, wydanie publikuje `Release` (D7); (e) linia 696: zdanie „do jego budowy to `dotnet test` Core i testy web” jest nieaktualne. | Winston, `bmad-architecture` (przez Initiative Leada) |
| `.agents/skills/fp-lead-core` (`scripts/` mirrora trackera, `references/ticket-builds.md`, `scripts/build_metrics.py`) | L2, L3, L4, L1 | Smithy, `bmad-toolsmith` (przez Program Leada) |
| `.agents/skills/fp-verification/SKILL.md:20` | jawny wyjątek `-SelfTest` (D14); przy następnej zmianie granicy w `epic-zywy-bieg-raz-na-epike` (A4 poprzedniego retro) | Smithy, `bmad-toolsmith` |

### Do odbioru użytkownika (lista odbioru)

Odbiór to bieg na GitHubie i odczyt; nic na koncie Netflix, nic na UM760 poza tym, co użytkownik sam wybierze.

1. **U1 (Done when 3, R7), po T5:** push `master` na GitHub. `ci.yml` na `windows-latest` jest zielony; log ma `DOTNET … skipped=0 desktopExcluded=<n>`, `CHECKS …` i `GATE PASS`. Zapisać czas bramki na runnerze (decyzje DW-410 i DW-413) i wynik czterech klas z DW-411 (T3). Sprawdzić, że `actions/checkout@v7`, `actions/setup-dotnet@v6`, `actions/setup-node@v7` się rozwiązują.
2. **U2 (Done when 4):** gałąź próbna z jednym zepsutym testem (jak próba 1 w planie 2.10: `ExitCodeTests`, `("Ok",0)`→`("Ok",1)`), push. Workflow czerwony, log ma `FAIL dotnet-test` i `GATE FAIL`. Potem usunąć gałąź.
3. **U3:** decyzje `(auto)` do ewentualnego cofnięcia:
   - tickety 2.11 (DW-405) i 2.12 (DW-395, DW-406) dodane przez Sofię przed tracerem;
   - 2.3 przyjęty na dowodzie `SingleInstanceTests`, z złagodzonym verify (1) (`d8fd52f`);
   - 2.9 rozpoczęty przed merge'em 2.7;
   - 2.1 i 2.7 scalone po commicie użytkownika `660e7c5`;
   - wzrost bramki z ok. 9 do ok. 15 min (2.6);
   - `-NoDesktop` obejmuje headless Edge `fetch-interceptor-live*` (2.6);
   - wpis `Desktop` w `merge_checks` biega tylko `Category=Desktop` (2.7);
   - `release.yml` testuje w konfiguracji domyślnej, nie `Release` (2.9, D7);
   - `timeout-minutes: 60` w `ci.yml` równy limitowi kroku (2.8, DW-410);
   - 2.11 przyjęty przy 4 z 5 biegów klasy; 2.12 przyjęty z jedną czerwienią testu DW-405; AC4 2.2 przyjęte przy `-explicit`.
4. Bieg `release.yml` na tagu nie wchodzi do odbioru: tag publikuje Release i należy do użytkownika (`AGENTS.md`, Decisions).

## Decision records

Bieg headless: retro tylko proponuje, nic nie zapisuje. W repo są dwa ADR (`src/MediaStation.App/Hosts/Browser/adr-*.md`), żaden o bramce.

| Propozycja | Plan i commit | Test (trudno odwrócić, zaskakuje, kompromis) | Stan |
|------------|---------------|-----------------------------------------------|------|
| `adr-gate-fails-on-any-skipped-test-including-explicit.md`: bramka liczy `NotRunnable` (niewykonany `Explicit`) jako pominięty i pada przy `skipped > 0`. Powód z planu: `dotnet test` wychodzi 0 przy pominięciach (DW-347). | plan 2.4:51, :163; `8f32775` | tak: zmienia, jak wolno pisać testy `Explicit` w całym repo | proponowany, niezapisany |
| `adr-gate-nodesktop-skips-headless-edge-cases.md`: `-NoDesktop` pomija też headless Edge `fetch-interceptor-live*`, bo bramka ma być bez Edge do L3. | plan 2.6:152; `7276dcb` | tak: rozmija się z `AGENTS.md:49`; alternatywa (krok `test:edge`) była | proponowany, niezapisany; najpierw decyzja w AD-20 (Above the epic) |
| `adr-release-tests-in-default-configuration.md`: `release.yml` testuje przez bramkę w konfiguracji domyślnej, `package.ps1` buduje `Release`. | plan 2.9:132; `94dfe47` | tak: zaskakuje (wcześniej `-c Release`), kompromis: jeden zestaw bramki | proponowany, niezapisany |

Decyzje testów stabilizacji (2.3, 2.11, 2.12) nie przechodzą testu ADR: zmieniają tylko testy albo są zapisane w DW.

## Acceptance verdict

**accepted-with-open-items** (kryteria zadeklarowane w pliku epiki, Done when 1–4).

- Wszystkie 12 ticketów `done`; `pending_tickets` puste.
- Done when 1 i 2: spełnione w ewidencji (tabela reconciliation). Done when 4: spełnione lokalnie.
- Done when 3 i czerwony workflow z Done when 4: niewykazane w buildzie z powodu zapisanego `(auto)` Sofii (brak pushu); są pozycjami U1 i U2 odbioru. Bez nich werdykt użytkownika nie może być „accepted”.
- Otwarte pozycje: T1–T5 (remediacja tej epiki), A7–A8, DW-407, DW-408, DW-409, DW-410, DW-411, DW-413, DW-347 (`open`).
- Bramka retro na końcowym `master` jest czerwona przez flaky test spoza kodu epiki (D15). Narzędzie epiki działa poprawnie; Done when 3 nie przejdzie pewnie, póki T5 nie wejdzie. Dlatego werdykt nie jest **rejected**, ale T5 jest warunkiem U1: odbiór przed T5 może dać losowo czerwony `ci.yml`.
- Drugie ryzyko odbioru: D3/DW-411 (czerwony `ci.yml` i `release.yml` na runnerze bez sesji interaktywnej).
- Werdykt maszyny nie jest odbiorem użytkownika; tylko jego „accepted” pozwala Sofii zamknąć epikę.

## Open questions

1. Czy klasy z DW-411 biegną na `windows-latest`? Odpowiedź U1 rozstrzyga wariant T3 (cecha `Desktop` albo lista wyjątków).
2. Ile trwa bramka na runnerze? Od tego zależą DW-410 (limit joba wobec limitu kroku) i DW-413.
3. Czy T1 ma biec jako test xUnit (w kroku `dotnet-test`) czy jako osobny krok bramki? Plan T1 wybiera; oba dają self-test w CI.
4. Czy `-NoDesktop` ma dalej pomijać headless Edge, czy te przypadki idą do `test:edge` (epika 4)? Decyzja w AD-20.

## Assumptions

- Epika z argumentu `-H _bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/` (folder); `status` bez błędu; `pending_tickets` puste.
- Jeden zakres `c0b5c1c..ced37ca` zamiast zakresów planów (buildy równoległe); przypisanie po tematach commitów i merge'ach.
- `bmad-review` bez subagentów: trzy soczewki inline na diffie kodu bez `_bmad-output`; zawężenie zapisane.
- Ustalenia subagentów sprawdzone w źródłach przed użyciem (D3, D4, D5, D6, D7: `MoonlightHostTests.cs:1634-1661`, bajty CR w pięciu commitach, `release.yml:17`, lista API strażnika, `release.yml` w `c0b5c1c`).
- Werdykt maszyny `accepted-with-open-items` bez decyzji człowieka.
- T1–T5, A7–A8, L1–L4 i trzy ADR to propozycje; żadna nie jest zastosowana.
- Pełna bramka na `master` biegła raz i nie była powtórzona po czerwieni (reguła `merge_checks`); werdykt `accepted-with-open-items` mimo `GATE FAIL`, bo czerwień to flaky test spoza kodu epiki (D15), a T5 ją usuwa.
- Brak transkryptów sesji: lekcje procesu tylko z handoffów, pliku stanu, metryk i gita.
