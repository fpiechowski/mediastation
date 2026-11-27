---
title: 'Znacznik ekranu głównego: snapshotPublished tylko po ready strony, bieg L i lista warn kontroli check-supervise (DW-323, DW-351; RM2 z retro)'
type: 'bugfix'
ticket: 23
created: '2026-11-27'
status: 'done'
baseline_revision: '37c4012ce94a9e757b80781a8d727843e35a18a5'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/tickets/epic-deploy-resilience/epic-deploy-resilience-retrospective.md'
warnings: [oversized]
deferred: []
---

<intent-contract>

## Intent

**Problem:** `ShellOutbox.Drain` oddaje snapshot także stronie, która jeszcze nie powiedziała `ready`, więc `ShellBridge.Flush` loguje `snapshotPublished` około 40 ms przed `navigationFailed` i `webView2StartFailed` padniętego shella. Kilkanaście kontroli czyta ten wpis jako znacznik ekranu głównego. Warunek oczekiwania biegu L w `tools/check-supervise.ps1` (krok 9) spełnia się więc od razu, kontrola nie przywraca `index.html` i bieg L pada 5 z 5 razy (DW-323). Do tego `warn updateCheckFailed` z HTTP 403 GitHuba czerwieni werdykt każdego biegu (DW-351).

**Approach:** Droga (a): most nie wysyła i nie loguje snapshotu przed `ready`; snapshot czeka w slocie, a strona dostaje `Latest` na `ready`. Bieg L (i bieg W, ten sam wzór) czeka na stan w logu supervisora, który przeżywa padnięcie shella (przywrócony plik i `superviseChildReady` dziecka startującego po przywróceniu). `check-supervise.ps1` dopuszcza `updateCheckFailed` tylko z `reason: httpStatus` i `status` 403 albo 429, liczy sprawdzone i przepuszczone wpisy, a krok bez sprawdzonego obiektu ma status `couldNotRun`.

## Boundaries & Constraints

**Always:**
- Maszyna: ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), zidentyfikowana 2026-11-27 w etapie plan komendą z AGENTS.md. Każdy etap identyfikuje ją ponownie i zapisuje w planie.
- Produkt: `snapshotPublished` znaczy „snapshot doszedł do strony po jej `ready`”. Przed pierwszym `ready` i po przepuszczonej nawigacji głównej ramki (do następnego `ready`) `Flush` nie wysyła snapshotu i nie zdejmuje go ze slotu. Actions bez zmian (`notReady`, `stale`).
- Na `ready`: najpierw zdjęcie oczekującego snapshotu ze slotu (`TakePending`, flaga `_flushScheduled` wraca na `false`), potem odczyt `Latest` i wysyłka. Odwrotna kolejność może zgubić publikację. Zła kolejność albo brak zdjęcia blokuje każdy następny flush (`Publish` zwraca `false` na zawsze).
- Gotowość supervisora (`onHomeScreen`, `ReadinessSignal`, `SupervisorRun`) i okres próbny bez zmian kodu i testów (R1, R2, RW1 z retro są odroczone). Pliki `SupervisorRunTests.cs`, `SupervisorRunProbationTests.cs`, `ReadinessSignalTests.cs`, `SupervisedChildTests.cs`, `SupervisorHandoffTests.cs` bez zmian. Istniejące metody w `ShellBridgeTests.cs` i `ShellOutboxTests.cs` bez zmian treści; nowe przypadki to nowe metody.
- Kontrakty bez zmian (AD-16): żaden rekord w Core, żaden typ w `web/`, koperta i lista wiadomości bez zmian. Bez zmian w `web/`.
- `check-supervise.ps1` i `-Netflix` tylko w izolowanym data roocie kontroli: własne zadanie `MediaStation-Check-*`, kopia profilu Netflixa (`Copy-NetflixProfile`), żadnej akcji na stronie Netflixa (bez wyboru profilu, bez odtwarzania), bez `config\` użytkownika, bez prawdziwego zadania `MediaStation`, bez instalacji do `%LOCALAPPDATA%\Programs\MediaStation`. Hash `config\` (już jest) i nowy hash manifestu `%LOCALAPPDATA%\MediaStation\profiles` przed i po każdym biegu na żywo.
- Kod, komentarze i wyjście skryptów po angielsku; plan po polsku. Skrypty działają w Windows PowerShell 5.1 i pwsh 7, pliki `.ps1` tylko ASCII.
- `deferred-work.md` ma CRLF (`i/crlf w/crlf`): zapis z CRLF, `git diff --stat` tego pliku pokazuje tylko zmienione linie. Wolne numery DW od DW-363.

**Never:** zmiana gotowości supervisora, backoffu albo okresu próbnego; zmiana architektury (`architecture-mediastation.md`); zmiana `web/shell`; nowa wiadomość Shell → Core; zmiana innych kontroli niż `check-supervise.ps1` (i modułu tylko, gdy dev przenosi tam nową funkcję wspólną); przepisywanie wykonanych planów odbioru; zmienna środowiskowa użytkownika albo ingerencja w inne zadania harmonogramu; zabijanie procesów spoza katalogu kontroli; certyfikaty, polityki, push, tagi.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Publikacja przed `ready` | `Attach`, `Publish(rev 1)`, flush, bez `ready` | brak wysyłki snapshotu, brak `snapshotPublished`, `onHomeScreen` nie woła | — |
| `ready` po wstrzymanym snapshocie | jak wyżej, potem `ready` | jedna wysyłka `Latest`, `shellReady {rev}`, jeden `snapshotPublished {rev}`, `onHomeScreen` raz | — |
| Publikacja po `ready` | po `ready` `Publish(rev 2)`, flush | wysyłka i `snapshotPublished {rev: 2}` | — |
| Flaga flushu po wstrzymaniu | `Publish` i flush przed `ready`, `ready`, potem `Publish(rev 3)` | `Publish(rev 3)` planuje flush (`true`), rev 3 wysłany i zalogowany | — |
| Nawigacja głównej ramki | po `ready` przepuszczona nawigacja, `Publish(rev 4)`, flush | brak wysyłki i wpisu do następnego `ready`; na `ready` `Latest` (rev 4) | — |
| Shell pada przed `ready` | dokument nie ładuje się (`navigationFailed`) | dziecko bez `snapshotPublished`, `readySignaled` i `superviseChildReady` | — |
| Bieg L, warunek oczekiwania | log bazy: `snapshotPublished` dziecka 1 ok. 40 ms przed `navigationFailed` | nowy warunek `false`; warunek bazy (`snapshotPublished` najnowszego dziecka) `true` | selftest na wycinku prawdziwego logu |
| Bieg L, zakończenie | plik przywrócony, S ma `superviseChildReady` dziecka startującego po przywróceniu | warunek `true`, zamknięcie tego dziecka | brak w 120 s → problem kroku |
| GitHub 403/429 | `warn updateCheckFailed {reason: httpStatus, status: 403}` | przepuszczony, policzony w podsumowaniu kroku 11 | inny `reason` albo `status` → problem |
| Krok bez obiektu | krok 11 bez żadnego ocenionego biegu | status `couldNotRun`, werdykt nie jest `PASS` | — |

</intent-contract>

## Code Map

- `src/MediaStation.App/Shell/ShellOutbox.cs:82-140` -- `MarkReady`, `MarkNavigated`, `Drain` (dziś `_slot.TakePending()` zawsze, l. 117). Tu: snapshot zdejmowany tylko przy `_ready`; na `ready` zdjęcie oczekującego snapshotu (np. `MarkReady()` zwraca `Latest` po `TakePending` pod `_gate`). Doc-komentarz klasy: snapshot też czeka na `ready`.
- `src/MediaStation.Core/Orchestrator/LatestSnapshotSlot.cs:27-67` -- `Publish` (`true` tylko gdy `_flushScheduled` było `false`), `Latest`, `TakePending` (czyści `_pending` i `_flushScheduled`). Bez zmian; jedyny użytkownik to `ShellOutbox`.
- `src/MediaStation.App/Shell/ShellBridge.cs:136-200` -- gałąź `Ready` (l. 138-152: `MarkReady`, `_pageReady`, `Latest`, `TrySend`, `shellReady`, `LogSnapshotPublished`), `Flush` (l. 163-189), `LogSnapshotPublished` z `onHomeScreen` (l. 191-200, bramka `_pageReady` zostaje). Komentarz l. 146-148 i doc-komentarz klasy (l. 10-21) do poprawienia na nową semantykę.
- `src/MediaStation.App/Shell/ShellWindow.xaml.cs:71-72` -- `Attach` przed `Navigate`: przyczyna wysyłki do niezaładowanej strony; bez zmian.
- `web/shell/src/bridge.ts:174-181` -- strona rejestruje listener przed `ready` i odrzuca tylko `rev < lastRev`; ponowna wysyłka tego samego `rev` jest bezpieczna. Bez zmian.
- `tests/MediaStation.Core.Tests/ShellBridgeTests.cs` -- fake `IShellView`, `RecordingLog`; nowe metody obok `The_home_screen_callback_does_not_run_before_the_page_is_ready` (l. 89-98) i `An_allowed_main_frame_navigation_drops_actions_until_the_next_ready_and_then_delivers` (l. 222-243). `tests/MediaStation.Core.Tests/ShellOutboxTests.cs` -- dziś brak testu snapshotu przed `ready` (l. 69-96 tylko Actions). `LatestSnapshotSlotTests.cs:11-44` bez zmian.
- `tools/check-supervise.ps1`:
  - bieg W l. 1835-1846 i bieg L l. 2041-2084: blok oczekiwania przywraca blokadę/plik przy ≥ 2 `supervisorChildExited` w S i kończy na `snapshotPublished` najnowszego dziecka (l. 2066). Tu: czysta funkcja warunku na wpisach S (`Get-SEntries` l. 1541, `superviseChildStarted`, `superviseChildReady`) i fladze przywrócenia, wołana w W i L.
  - `Get-ShellFailureRunProblems` l. 531-577 (l. 567: padnięte dziecko bez `snapshotPublished`, zostaje), `Get-ReadinessProblems` l. 303-329 (bez zmian).
  - listy `warn` l. 1692-1703 (`$allowedK`…`$allowedH`, `$allowedF`), `AllowedX`/`AllowedX2` l. 177-178; `Get-LevelProblems` l. 1016-1029 (S, dzieci, `ApplyVersionEntries`; wołana w kroku 11 l. 2165-2176 i w H l. 2351-2352, 2420-2421, X l. 2548-2550); krok 11 pomija biegi spoza `$runsToScore` (l. 2168).
  - hash `config\` l. 1676-1678 i 2594-2599 (`Get-FolderHash`, psm1 l. 819, czyta bajty: dla `profiles\` 2,6 GB i 12 306 plików za drogi, dlatego manifest), krok 16 sprzątanie, werdykt l. 2604-2614 (`PASS` gdy `$failures` puste; `could not run` tylko w preflight przez `Stop-CouldNotRun`, l. 191).
  - `-SelfTest`: `Invoke-SelfTest` l. 1093-1498, `Assert-Case` l. 1096, `Score-L` l. 1118 (`$runs[6]`), przypadki L l. 1270-1279, liczba przypadków z `$script:caseNo` (ok. 262); fixture `tools/fixtures/check-supervise.fixture.jsonl`, bieg L l. 148-168, asercja 13 biegów l. 1150.
- `tools/MediaStation.Checks.psm1` -- `Complete-Step` l. 1552-1561 (`-Status`), `Wait-For` l. 91, `Copy-NetflixProfile` l. 1021-1031, `Write-CheckConfig` l. 969-979 (kopiuje `tools/samples/config/settings.json` z `update.repo` = `fpiechowski/mediastation`, więc dziecko pyta GitHub). Nowa funkcja tylko wtedy w module, gdy dev uzna ją za wspólną; wtedy eksport i `$moved` w `tools/check-checks-module.ps1`.
- Updater (bez zmian): 403 daje `warn updateCheckFailed {reason: httpStatus, status: 403}` (`src/MediaStation.App/Update/Updater.cs:194-201`, `:238`); 404 to `info updateCheckNoRelease`. `MEDIASTATION_UPDATE_API` nie dochodzi do procesów zadania (`Start-ScheduledTask` bierze środowisko użytkownika), a bramki `UpdateGate` (`notInstalled`, `devServer`, `currentVersionInvalid`) kontrola nie może zamknąć bez łamania biegów H i X.
- Dowód bazy (prawdziwy log, P3 z retro): `%LOCALAPPDATA%\MediaStation\logs\supervise-evidence-20261127153441\check-data-logs\mediastation-2026-11-27.jsonl`, bieg L od l. 350 (`start` S `--supervise` 15:36:29.460, dziecko 17664: `snapshotPublished {rev: 1}` l. 363, `navigationFailed` l. 364, `webView2StartFailed`, `stop {exitCode: 5}`; kolejne dzieci l. 381, 398).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-323 l. 3425-3432, DW-351 l. 3681-3688, ostatni DW-362.
- Stan UM760 przy planie: brak procesu `MediaStation.exe`; drzewo czyste na `37c4012`.

## Tasks & Acceptance

**Execution:**
- [ ] `src/MediaStation.App/Shell/ShellOutbox.cs` -- `Drain` zdejmuje snapshot ze slotu tylko przy `_ready`; nowy sposób odpowiedzi na `ready`, który zdejmuje oczekujący snapshot przed odczytem `Latest` (kolejność z Always); doc-komentarz -- droga (a), DW-323.
- [ ] `src/MediaStation.App/Shell/ShellBridge.cs` -- gałąź `Ready` używa nowej odpowiedzi outboxa; `Flush` bez zmian logiki poza tym, co daje `Drain`; komentarze l. 10-21 i 146-148 opisują nową semantykę `snapshotPublished` -- znacznik ekranu głównego.
- [ ] `tests/MediaStation.Core.Tests/ShellOutboxTests.cs` i `ShellBridgeTests.cs` -- nowe metody dla każdego wiersza produktu z macierzy (publikacja przed `ready`, `ready` po wstrzymaniu, publikacja po `ready`, flaga flushu po wstrzymaniu, nawigacja głównej ramki), w tym test z `verify`: snapshot opublikowany po `Attach`, a przed `ready`, nie daje `snapshotPublished` ani wysyłki -- `verify` ticketu.
- [ ] `tools/check-supervise.ps1` -- (1) czysta funkcja warunku końca biegów W i L: `true` tylko gdy blokada/plik jest przywrócony i S ma `superviseChildReady` dziecka z `superviseChildStarted` późniejszym niż przywrócenie; oba bloki oczekiwania jej używają, a zamykane jest to dziecko; (2) predykat `updateCheckFailed` z `level: warn`, `data.reason` = `httpStatus` i `data.status` 403 albo 429, przepuszczany przez `Get-LevelProblems` w każdym biegu (K, W, U, R, A, L, F, H, X); (3) krok 11 liczy oceniane biegi, sprawdzone wpisy `warn`/`error` i przepuszczone wyjątkiem (po nazwie); liczby w `detail` kroku i w linii `Note`; zero ocenionych biegów → `Complete-Step -Status couldNotRun`; krok 9 podaje liczbę ocenionych dzieci; (4) werdykt: jest krok `couldNotRun` i brak problemów → linia `VERDICT could not run:` z nazwami tych kroków, exit 2, nigdy `PASS`; `REMARK` z liczbą przepuszczonych `updateCheckFailed`; (5) manifest `%LOCALAPPDATA%\MediaStation\profiles` (względna nazwa, długość, `LastWriteTimeUtc` każdego pliku; `absent` bez folderu) przed biegiem i w kroku 16, różnica to problem; (6) help i `.SYNOPSIS` z ticketem 11.23 -- DW-323, DW-351, P2.
- [ ] `tools/check-supervise.ps1` `-SelfTest` i `tools/fixtures/` -- nowy fixture z wycinka prawdziwego logu bazy (Code Map, bieg L od `start` S do końca trzeciego dziecka; bez danych użytkownika poza tym, co jest w logu kontroli): warunek bazy daje `true` po wpisach dziecka 1, nowy warunek `false`; `Get-ShellFailureRunProblems -DocumentMissing` na wycinku zgłasza „snapshotPublished although the shell failed”; nowy warunek `true` dopiero z przywróceniem i `superviseChildReady` późniejszego dziecka (mutacje: brak przywrócenia, `superviseChildReady` dziecka sprzed przywrócenia); predykat 403/429 (`true` dla 403 i 429; `false` dla 500, `reason: network`, `level: info`, innej nazwy); krok bez ocenionego biegu → `couldNotRun`; manifest profili (zmiana długości, nowy plik, brak folderu) -- dowód z `verify` i P3.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- po commicie kodu: DW-323 i DW-351 `status: done`, linia `Update 2026-11-27 (auto), Dev 11.23 [ticket 11.23], ran on ...` z nazwą maszyny, jednym zdaniem o tym, co zbudowano, i pełnym SHA commitu kodu; w DW-323 dopisek o przyczynie z retro (Weryfikacja pkt 4: semantyka logu produktu, nie rzadki wyścig); nowe wpisy tylko od DW-363; CRLF zachowany -- rejestr.
- [ ] Plan (`## Implementation Notes`) -- wynik jednego biegu na żywo `check-supervise.ps1 -Netflix` przed `built` (P1): werdykt, kroki 9 i 11 z liczbami, hash `config\` i manifest `profiles\` przed/po; znane niestabilne testy z nazwą i liczbą powtórek -- P1.

**Acceptance Criteria:**
- Given czyste drzewo na bieżącej maszynie, when `dotnet test MediaStation.slnx`, then 0 czerwonych, a nowe testy mostu i outboxa przechodzą; testy gotowości (11.11) i okresu próbnego (11.12) przechodzą, a `git diff --stat 37c4012ce94a9e757b80781a8d727843e35a18a5 -- tests/MediaStation.Core.Tests/SupervisorRunTests.cs tests/MediaStation.Core.Tests/SupervisorRunProbationTests.cs tests/MediaStation.Core.Tests/ReadinessSignalTests.cs tests/MediaStation.Core.Tests/SupervisedChildTests.cs tests/MediaStation.Core.Tests/SupervisorHandoffTests.cs src/MediaStation.App/Supervise src/MediaStation.Core/Supervise web/ src/MediaStation.Core/Contracts` jest puste. Znany niestabilny test (DW-344, DW-348, `ForegroundTextSinkNotepadTests`, `OskWindowCornerHoverTests`) może paść raz; wtedy powtórka i zapis nazwy oraz liczby powtórek.
- Given `-SelfTest` `check-supervise.ps1` w Windows PowerShell 5.1 i pwsh 7, when biegnie bez aplikacji, then exit 0, a wśród przypadków są te z zadania selftestu (warunek bazy `true` i nowy `false` na wycinku prawdziwego logu).
- Given brak działającej MediaStation i wolny mutex, when `check-supervise.ps1 -Netflix` biegnie na żywo, then `VERDICT PASS` (exit 0), krok 9 `pass` z co najmniej dwoma padniętymi dziećmi bez `snapshotPublished` i jednym dzieckiem z `superviseChildReady` po przywróceniu, `index.html` przywrócony w trakcie biegu (wpis `Note`), krok 11 `pass` z liczbą ocenionych biegów większą od 0, a hash `config\` i manifest `profiles\` bez zmian.
- Given log z GitHub 403 na sprawdzeniu aktualizacji, when kontrola ocenia ostrzeżenia, then wpis nie jest problemem i jest policzony w kroku 11 i w `REMARK`.

## Implementation Notes

Etap dev (`bmad-build-auto`, route `full`), 2026-11-27, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series; komenda z AGENTS.md). Baseline `37c4012ce94a9e757b80781a8d727843e35a18a5`. Commit kodu: `e8fcc478abe8db657dd90254d2c91aeb8a9b0d70`.

Zrobione (droga (a)):
- `src/MediaStation.App/Shell/ShellOutbox.cs`: `Drain` zdejmuje snapshot ze slotu tylko gdy `_ready` (zdjęcie w tym samym locku co odczyt `_ready`). `MarkReady()` zwraca teraz `ShellSnapshot`: ustawia `_ready`, `TakePending()` (zdejmuje wstrzymany snapshot i flagę flushu), potem zwraca `Latest`. Kolejność zgodna z „Always”. Doc-komentarze klasy i `MarkReady`.
- `src/MediaStation.App/Shell/ShellBridge.cs`: gałąź `Ready` używa `latest = _outbox.MarkReady()`; komentarze (klasa, `Ready`) opisują nową semantykę `snapshotPublished`. `Flush`, `LogSnapshotPublished` i bramka `_pageReady` bez zmian.
- Testy (nowe metody): `ShellOutboxTests` (4) i `ShellBridgeTests` (5), po jednej dla każdego wiersza produktu macierzy (publikacja przed `ready`; `ready` po wstrzymaniu; publikacja po `ready`; flaga flushu po wstrzymaniu; nawigacja głównej ramki). Istniejące metody bez zmian.
- `tools/check-supervise.ps1`: `Get-RestoredReadyChildPid` (warunek końca biegów W i L: plik przywrócony i `superviseChildReady` dziecka z `superviseChildStarted` późniejszym niż przywrócenie; czas przywrócenia mierzy kontrola po zakończeniu przywracania; zamykane jest to dziecko); `Test-UpdateCheckRateLimitEntry` (`warn updateCheckFailed`, `reason: httpStatus`, `status` 403 albo 429) w `Get-LevelProblems` (wszystkie biegi, w tym H i X) i w oknie śmierci biegu A (`Get-ProcessDeathProblems`, inaczej 403 byłby drugim `warn`); `Get-WarnErrorEntries`, `Get-LevelCounts`; krok 11 liczy biegi, wpisy i przepuszczone wyjątkiem (detail, `Note`), `Get-CheckedStepStatus` daje `couldNotRun` dla zera ocenionych biegów; werdykt `VERDICT could not run` (exit 2) przy kroku `couldNotRun` bez problemów; REMARK z liczbą przepuszczonych wpisów (liczone raz z logu kontroli, wszystkie biegi); kroki 4 i 9 podają liczbę ocenionych dzieci; `Get-FolderManifest` i `Get-ManifestProblems` (manifest `profiles\` przed biegiem i w kroku 16); help i `.SYNOPSIS`. Nowa funkcja nie trafiła do modułu (nie jest wspólna), więc `check-checks-module.ps1` bez zmian.
- `tools/fixtures/check-supervise.run-l-baseline.fixture.jsonl`: 52 linie prawdziwego logu bazy (bieg L od `start` S do `supervisorChildExited` trzeciego dziecka; pole `err.stack` zastąpione `(trimmed)`).
- `-SelfTest`: 296 przypadków w 5.1 i 7 (w tym nowe: wycinek bazy — warunek bazy `true` po wpisach dziecka 1, nowy warunek `false`, `Get-ShellFailureRunProblems -DocumentMissing` zgłasza „snapshotPublished although the shell failed”, nowy warunek `true` dopiero z przywróceniem i `superviseChildReady` późniejszego dziecka oraz mutacje; predykat 403/429 i negatywy; okno biegu A; `couldNotRun`; manifest: długość, czas zapisu, nowy plik, brak folderu).

Decyzje (auto), 2026-11-27: bez zmian w planie; czas przywrócenia bierze `[DateTimeOffset]::UtcNow` po `Move-Item`/`Remove-Item` (konserwatywnie); REMARK z liczbą przepuszczonych wpisów tylko gdy > 0 (liczba w `detail` kroku 11 zawsze); `Get-FolderManifest` przez `Get-ChildItem -Force` (działa w 5.1 i 7, bez `EnumerationOptions`).

Weryfikacja (ran on UM760):
- `dotnet test MediaStation.slnx`: 5426 testów, 0 niepowodzeń, 1 pominięty (istniejący); żaden ze znanych niestabilnych testów nie padł (powtórki: 0). 40 testów `ShellOutbox`/`ShellBridge`/`LatestSnapshotSlot` przechodzi.
- `git diff --stat 37c4012… -- <ścieżki z kryterium akceptacji>`: puste (testy gotowości i okresu próbnego, `Supervise`, `web/`, `Contracts` bez zmian).
- `check-supervise.ps1 -SelfTest`: PASS 296 w `powershell` 5.1 i `pwsh` 7. Pliki `.ps1` tylko ASCII.
- Merge checks (`workflow.merge_checks`): `check-checks-module.ps1`, `check-run-entries.ps1`, `run-all-check-selftests.ps1` w 5.1 i 7: exit 0 (6 z 6).
- `deferred-work.md`: `git diff --stat` pokazuje tylko linie DW-323, DW-351 (`done`, commit `e8fcc47…`) i nowy DW-363; `i/crlf w/crlf`.
- P1, bieg na żywo `check-supervise.ps1 -Netflix` na kopii profilu w izolowanym data roocie (przed `built`):
  - Bieg 1 (`supervise-evidence-20261127172553`): `VERDICT FAIL (1 problems)`: krok 14 (H2) `warn pauseResolved {outcome: timeout}` w nowym supervisorze N. Kroki 4 (3 dzieci, 2 padły bez `snapshotPublished`, dziecko gotowe po przywróceniu pid 4068), 9 (3 dzieci, 2 padły bez `snapshotPublished`, gotowe pid 8100; `Note` „restored index.html after the second supervisorChildExited”), 11 (7 biegów, 43 wpisy `warn`/`error`, 0 przepuszczonych `updateCheckFailed`), 12, 13, 15, 16: `pass`. Przyczyna kroku 14 to wyścig czasu adopcji i terminu pauzy w produkcie (`pagePauseResult paused:true` 10 ms po timeoucie), niezwiązany ze zmianą (dotyka tylko shella): wpis DW-363.
  - Bieg 2 (powtórka, `supervise-evidence-20261127173103`): `VERDICT PASS`, exit 0: krok 4 (pid 16044), krok 9 (3 dzieci, 2 padły bez `snapshotPublished`, gotowe pid 14300, `Note` o przywróceniu `index.html` 17:33:00), krok 11 (7 biegów, 43 wpisy, 0 przepuszczonych), 12 i 14 `pass`, 0 wpisów `warn pauseResolved`.
  - Hash `config\` przed i po (krok 0 i 16): `AD105C3C400168A24B3DBA634A2F0F8B352280087C06943C49DA235B7B7C7EF0`, krok 16 `pass` (brak zmiany). Manifest `profiles\` przed i po: `9EBCA09071E27F6A68C893F34C32B4343D4EDFE360D97F3EE7866F7D5437BAF9`, 12306 plików przed i po. Zadań `MediaStation-Check-*` po biegu: 0. Nie instalowano do `Programs\MediaStation`, nie dotykano `config\` ani innych zadań harmonogramu.
  - Werdyktem jest E2E (3 z 3 na `check-supervise.ps1` i `-Netflix`); ryzyko dla E2E: DW-363 może dać czerwony krok 14 w którymś biegu `-Netflix`.
- Matrix Test Audit: wiersze produktu (1-5) pokrywają nowe testy mostu i outboxa (uruchomione, zielone); wiersz 6 (shell pada przed `ready`) pokrywa wiersz 1 + przypadek wycinka bazy; wiersze 7-10 pokrywa `-SelfTest` (wycinek bazy, mutacje, predykat 403/429, `couldNotRun`).

### Dev #2 (po E2E #1, werdykt `fail`; 2026-11-27, ran on UM760: MEDIASTATION, F7BSI, EliteMini Series)

Przyczyna N1 (`supervise-evidence-20261127201346`), ustalona z logu `check-data-logs\mediastation-2026-11-27.jsonl`, nie z przypuszczenia: **powtórzony pid**. To błąd kontroli, nie regresja produktu i nie flake produktu.
- Windows oddał ten sam pid dwa razy w jednym biegu kontroli. Dziecko 19716 było dzieckiem supervisora 7032 (wiersze 256-302, 20:15:18, bez przeglądarki) i jeszcze raz nowym dzieckiem supervisora 15632 z kroku 12 (wiersze 551-590, 20:16:26, przyjęło przeglądarkę Netflixa). Dziecko 1944 było dzieckiem supervisora 20124 (bieg W, wiersze 129-143, 20:14:56, padło przed `snapshotPublished`) i jeszcze raz dzieckiem supervisora 4480 po przekazaniu do N+1 (wiersze 640-673, 20:17:52).
- `Get-ChildEntries` (`tools/check-supervise.ps1`) przeszukiwała wszystkie biegi z logu kontroli i zwracała **pierwsze** dziecko o danym pid. Krok 12 ocenił więc stare dziecko 19716 (bez `pageSessionReady`, `appAdopted`, `probeExisting`, `adoptionProbed`; to są dokładnie problemy z N1), a krok 13 stare dziecko 1944 (bez `snapshotPublished`). Krok 15 to kaskada kroku 13 (zadanie nie wskazywało N+1).
- Nie jest to skutek 11.23: `Get-ChildEntries` i `Get-RunOf` (ten sam wzorzec `-First 1` po supervisorze) nie są w diffie 11.23 (`git diff 37c4012 HEAD -- tools/check-supervise.ps1` nie dotyka obu). Kontrole mogły paść tak samo przed 11.23, gdy pid się powtórzy; N2 i N3 miały inne pidy. 11.23 zwiększyło tylko liczbę czekań na dziecko w biegach W i L, więc nie zmienia szansy.
- Naprawa (kontrola): czyste funkcje `Find-ChildOfPid` i `Find-RunOfPid` zwracają **najnowsze** dopasowanie (dziecko albo bieg, który kontrola dopiero co uruchomiła); `Get-ChildEntries` i `Get-RunOf` ich używają.
- Test: fixture `tools/fixtures/check-supervise.pid-reuse.fixture.jsonl` (185 linii prawdziwego logu N1: biegi 20124, 7032, 15632, 4480; pole `err.stack` zastąpione `(trimmed)`). `-SelfTest` (306 przypadków, było 296): najnowsze dziecko 19716 ma `appAdopted`, `probeExisting`, `adoptionProbed`, `pageSessionReady` i przechodzi `Get-BrowserAdoptionProblems` z `appWindowAttached` dziecka 14416; stare dziecko 19716 daje te same problemy co N1; najnowsze dziecko 1944 ma `snapshotPublished` i `readySignaled`, stare nie; pid bez dziecka daje nic; pid użyty raz jest znaleziony; pid supervisora użyty dwa razy daje najnowszy bieg. Mutacja (zamiana `-Last 1` na `-First 1`) wywala 5 z nich, w tym z dokładnie problemami z N1 kroku 12.
- Decyzja (auto), 2026-11-27: bez nowego wpisu DW (błąd kontroli naprawiony w tym wpisie). Inne kontrole z podobnym wyszukiwaniem po pid poza zakresem (Never: tylko `check-supervise.ps1`); `tools/check-update.ps1` ma ten sam wzorzec (`Where-Object { $_.Pid -eq ... } | Select-Object -First 1`, l. 1077 i 1079), ale szuka w logu jednego biegu A (jeden supervisor, jedno przekazanie), więc powtórzony pid prawie nie wchodzi w grę; nie zmieniam.

Weryfikacja dev #2 (ran on UM760):
- `check-supervise.ps1 -SelfTest`: PASS 306 przypadków w `powershell` 5.1 i `pwsh` 7; plik `.ps1` tylko ASCII, CRLF jak przed zmianą.
- Merge checks (`workflow.merge_checks`): `check-checks-module.ps1`, `check-run-entries.ps1`, `run-all-check-selftests.ps1` w 5.1 i 7: 6 z 6 exit 0. Kod produktu nie zmienił się w dev #2, więc `dotnet test` z dev #1 (5426, 0 niepowodzeń) i pusty diff chronionych ścieżek zostają.
- Bieg na żywo (P1) `check-supervise.ps1 -Netflix` na kopii profilu w izolowanym data roocie, raz, po poprawce (`supervise-evidence-20261127205521`, log `%TEMP%\dev-11.23-2\netflix-live.log`): `VERDICT PASS`, exit 0. Krok 4 (bieg W): 3 dzieci, 2 padły bez `snapshotPublished`, gotowe po przywróceniu pid 8452. Krok 9 (bieg L): 3 dzieci, 2 padły bez `snapshotPublished`, gotowe po przywróceniu pid 2140, `Note` o przywróceniu `index.html`. Krok 11: 7 biegów, 56 wpisów `warn`/`error`, 13 przepuszczonych `updateCheckFailed`. Kroki 12, 13, 14, 15, 16: `pass` (te same, które padły w N1; w tym biegu pid-y nie powtórzyły się, więc to jest dowód braku regresji, a dowodem poprawki jest `-SelfTest` na fixture z prawdziwego logu N1).
- Hash `config\`: krok 0 `AD105C3C400168A24B3DBA634A2F0F8B352280087C06943C49DA235B7B7C7EF0`, krok 16 `trust` bez problemów (bez zmian). Manifest `profiles\` przed i po: `9EBCA09071E27F6A68C893F34C32B4343D4EDFE360D97F3EE7866F7D5437BAF9`, 12306 plików przed i po. Po biegu: 0 zadań `MediaStation-Check-*`, 0 procesów `MediaStation*`, `Programs\MediaStation` nie istnieje. Nie dotykano `config\` ani innych zadań harmonogramu.
- Ryzyko resztkowe: powtórzony pid jest rzadki, więc jeden bieg na żywo go nie dowodzi; dowodem jest fixture. Znane niestabilne testy: nie uruchamiano `dotnet test` (kod C# bez zmian w dev #2).

## Plan Change Log

## Review Triage Log

### 2026-11-27 — Review pass
- verdicts: 25 findings — high 0, medium 0, low 15, false 10, maybe-false 0
- findings:
  - `[low]` `[reject]` Blind Hunter: `MarkReady` zdejmuje snapshot przed `TrySend`, a nieudana wysyłka na `ready` nie ma ponowienia (ten sam punkt zgłosił Edge Case Hunter, osobny wiersz niżej) — wcześniej snapshot wysłany przed `ready` też nie miał ponowienia, a strona dostaje `Latest` przy każdym następnym `ready` i `Publish`; fix dodałby gałąź ponowienia.
  - `[false]` `[reject]` Blind Hunter: wyścig `MarkReady` z `Publish` z innego wątku, strona kończy na starszym snapshocie — `OnWebMessage` i `Flush` biegną na wątku UI jeden po drugim, a `Publish` z innego wątku tylko planuje `Flush` po bieżącym handlerze, więc nowszy snapshot idzie po odpowiedzi na `ready`.
  - `[low]` `[reject]` Blind Hunter: brak testów drugiego `ready` bez nawigacji, nawigacji bez `ready`, asercji `rev` 3 w wysłanym JSON — drugie `ready` loguje wpis tak samo jak przed zmianą, wstrzymanie do `ready` jest zamierzone (Actions też są odrzucane), a asercja pokrywa liczbę i `rev` w logu; brak szkody.
  - `[false]` `[reject]` Blind Hunter: wyjątek 403/429 zamiast odcięcia sieci ukrywa przyczynę, plan nie uzasadnia wyboru — ticket dopuszcza obie drogi, wybór i powód są w Design Notes („`updateCheckFailed` dopuszczony, nie odcięty”).
  - `[low]` `[reject]` Blind Hunter: 403 jest dopuszczone bez dowodu, że to limit zapytań — ticket sam wskazuje „`httpStatus` 403”; kontrola nie testuje Updatera (robi to `check-update.ps1`).
  - `[false]` `[reject]` Blind Hunter: „w każdym biegu” obejmuje więcej niż kod (H i X, inne liczniki) — H i X wołają `Get-LevelProblems` we własnych krokach (l. 2351-2352, 2420-2421, 2548-2550), REMARK liczy z logu wszystkie biegi, licznik „exactly 1” biegu A dostał wyjątek; pozostałe liczniki nie liczą `warn` po wiadomości.
  - `[low]` `[reject]` Blind Hunter: `couldNotRun` tylko w kroku 11, `Checked` to liczba biegów, detail kroków 4 i 9 zakłada `Children.Count - 1` — tak określa to plan (krok 11 i liczba dzieci w kroku 9); przy przejściu kroku `Get-ShellFailureRunProblems` sprawdza zero `snapshotPublished` u każdego padniętego dziecka, więc liczba jest prawdziwa.
  - `[low]` `[reject]` Blind Hunter: `Get-FolderManifest` pomija błędy odczytu i może dać fałszywą różnicę przy użyciu profilu przez inny proces — folder czytają tylko metadane, a maszyna ma jedną sesję na żywo; dwa biegi na żywo dały równe manifesty (12306 plików).
  - `[low]` `[patch]` Blind Hunter: nieaktualny tekst `VERDICT PASS`, długi `.SYNOPSIS`, nowe komentarze po polsku w plikach C# — poprawione: dodane komentarze XML w `ShellOutbox.cs` i `ShellBridge.cs` są po angielsku (polityka języków); reszta (tekst PASS, długość SYNOPSIS) odrzucona jako kosmetyka.
  - `[low]` `[reject]` Blind Hunter: fixture to jednorazowy zapis z pidami, czasami i wersją; przypadki „nowy warunek `true`” używają ręcznych wpisów `superviseChildReady` — tak każe plan (wycinek prawdziwego logu bazy plus mutacje); dobry bieg pokrywa bieg na żywo.
  - `[false]` `[reject]` Edge Case Hunter: czas przywrócenia pobierany po `Move-Item`/`Remove-Item`, dziecko startujące w tej luce nie liczy się i oczekiwanie wisi 120 s — dziecko startuje po 2000 ms backoffu (próba >= 2), a kontrola przywraca w ciągu ok. 100 ms od wpisu; luka to mikrosekundy.
  - `[low]` `[reject]` Edge Case Hunter: nieudana wysyłka na `ready` zostawia stronę bez snapshotu do następnej publikacji — ten sam punkt co pierwszy wiersz.
  - `[low]` `[reject]` Edge Case Hunter: `TakePending` i `Latest` w osobnych lockach slotu, publikacja między nimi daje duplikat wysyłki i drugi `snapshotPublished` — duplikat jest nieszkodliwy (`bridge.ts` odrzuca tylko `rev` mniejszy), a proponowana odwrotna kolejność gubiłaby publikację, czego plan zabrania.
  - `[low]` `[reject]` Edge Case Hunter: `Get-FolderManifest` z `-ErrorAction SilentlyContinue` pomija pliki bez śladu — jak wiersz o manifeście wyżej.
  - `[low]` `[reject]` Edge Case Hunter: detail kroków 4 i 9 liczy `Children.Count - 1` — jak wyżej.
  - `[low]` `[reject]` Edge Case Hunter: `couldNotRun` tylko w kroku 11 — jak wyżej, zakres planu.
  - `[false]` `[reject]` Edge Case Hunter: scalony pierwszy snapshot może złamać `Get-UpdatePhaseSequence` w `check-update.ps1` — funkcja składa powtórzenia w jedno, wiodące `idle` jest opcjonalne (l. 163-165), a plan (Design Notes) uznał ryzyko za niskie; `check-update.ps1` jest w E2E.
  - `[low]` `[reject]` Verification Gap: stary test `The_home_screen_callback_does_not_run_before_the_page_is_ready` ma nieaktualny komentarz i nie odróżnia starego zachowania — plan zabrania zmiany treści istniejących metod, a nowa metoda `A_snapshot_published_after_attach_and_before_ready_is_not_sent_and_not_logged` pokrywa ten wiersz.
  - `[low]` `[reject]` Verification Gap: ścieżka `VERDICT could not run` (exit 2) pokryta tylko przez `Get-CheckedStepStatus` — pokrycie na żywo jest rzadkie, a fix (wyjęcie funkcji werdyktu i przypadki selftestu) to nowa powierzchnia ponad zakres planu; zapisane jako ryzyko resztkowe.
  - `[low]` `[reject]` Verification Gap, inne: duplikat wysyłki przy publikacji między `TakePending` a `Latest` — jak wyżej.
  - `[false]` `[reject]` Intent Alignment: bieg L nie zależy od poprawki produktu (czeka na stan supervisora) — to właśnie wymaga ticket („Bieg L czeka na stan, który przeżywa padnięcie shella”); poprawka produktu naprawia znacznik dla pozostałych kontroli.
  - `[false]` `[reject]` Intent Alignment: lista kontroli czekających na `snapshotPublished` nie jest w diffie — jest w planie, `## Design Notes` („Przegląd kontroli”), jak wymaga ticket.
  - `[false]` `[reject]` Intent Alignment: DW-351 rozwiązane przez dopuszczenie 403 i 429, nie odcięcie — ticket dopuszcza obie drogi; 429 to ten sam limit GitHuba (Design Notes).
  - `[false]` `[reject]` Intent Alignment: `couldNotRun` i manifest ponad treść ticketu — to P2 i P3 z retro wskazane w planie (Tasks) i wymagane w briefie.
  - `[false]` `[reject]` Intent Alignment: nie widać, czy reguła „snapshotPublished although the shell failed” jest stara — jest stara (`Get-ShellFailureRunProblems`, l. 567 bazy), a selftest używa jej na wycinku bazy.

### 2026-11-27 — Review pass (dev #2, po E2E #1; diff od baseline, cztery soczewki)
- verdicts: 26 findings — high 0, medium 0, low 23, false 3, maybe-false 0 (1 `low` jako `patch`; reszta odrzucona lub przeniesiona z przeglądu dev #1 jako `carried`)
- findings:
  - `[low]` `[patch]` Blind Hunter: komentarz w selftescie nazywa bieg 20124 „run L”, a to bieg W (`webView2StartFailed` z kolizją nazwy folderu); to samo „run K or similar” — poprawione w `check-supervise.ps1` i w Implementation Notes dev #2 (komentarze, bez zmiany logiki); selftest 306 PASS w 5.1 i 7.
  - `[low]` `[reject]` Blind Hunter: `Find-RunOfPid` i `Find-ChildOfPid` biorą „najnowszy” bez zawężenia czasem lub supervisorem — każde wywołanie dotyczy dziecka lub biegu, który kontrola dopiero co uruchomiła, a późniejszy powtórzony pid w tym samym kroku jest w praktyce niemożliwy; zawężenie wymagałoby zmiany 55 wywołań i nowej reguły ponad zakres poprawki.
  - `[low]` `[reject]` Blind Hunter: fixture'y mają ścieżki `C:\Users\Użytkownik\...` i pidy — to dane z logu kontroli (katalog tymczasowy), tak jak w fixture bazy z dev #1; nie ma w nich sekretów.
  - `[low]` `[reject]` Blind Hunter: wpisy „Update” w `deferred-work.md` poza formatem `key: value`, bez diakrytyków, brak końcowego nowej linii — plik bazowy też nie miał końcowego `\n`, a linie `Update` są stylem rejestru (patrz sąsiednie wpisy); dotyczy dev #1, nie zmieniano w dev #2.
  - `[low]` `[reject]` carried (dev #1) Blind Hunter: komentarz XML w `ShellBridge.cs` wklejony w środku zdania; `MarkReady` gubi snapshot przy nieudanej wysyłce; brak testów drugiego `ready` i kolejności; `couldNotRun` tylko w kroku 11; detail kroków 4 i 9 liczony z `Children.Count - 1`; manifest `profiles\` z `-ErrorAction SilentlyContinue` i zapisem przez inny proces; DW-351 przez listę, nie odcięcie; DW-363 zostaje na ścieżce werdyktu; żywa kontrola nie sprawdza kolejności `shellReady` przed `snapshotPublished` — te same punkty i te same powody co w wierszach przeglądu dev #1 wyżej (8 wierszy w tej soczewce).
  - `[low]` `[reject]` carried (dev #1) Edge Case Hunter: podwójna wysyłka przy publikacji między `TakePending` a `Latest`; luka między przywróceniem a startem dziecka; manifest z `SilentlyContinue`; zapis do `profiles\` przez Edge w trakcie biegu; detail kroków 4 i 9 (5 wierszy, te same powody co wyżej).
  - `[low]` `[reject]` carried (dev #1) Verification Gap: stary test `The_home_screen_callback_does_not_run_before_the_page_is_ready` ma nieaktualny komentarz (plan zabrania zmiany treści istniejących metod); `Get-FolderManifest` bez zgłaszania pominiętych plików i zapis przez Edge (2 wiersze); krok 11 przed wyjściem 2 przy innym kroku `fail` — kolejność zamierzona, werdykt `fail` ma pierwszeństwo.
  - `[false]` `[reject]` Intent Alignment: krok 15 nie jest nazwany w rozumowaniu diffu — jest kaskadą kroku 13 (zadanie nie wskazywało N+1), zapisane w Implementation Notes dev #2 i w E2E attempt 1; diff naprawia przyczynę kroku 13.
  - `[false]` `[reject]` Intent Alignment: `couldNotRun` tylko w kroku 11 — ticket mówi „krok bez sprawdzonego obiektu” o kroku 11 (Tasks pkt 3), ten sam punkt co wyżej.
  - `[false]` `[reject]` Intent Alignment: R2b (wstrzymanie po przepuszczonej nawigacji do następnego `ready`) wykracza poza „przed pierwszym `ready`” — to treść „Always” w intent-contract i wiersz 5 macierzy; nie jest to rozbieżność.
  - `[low]` `[reject]` Intent Alignment: zmiana ścieżki `MarkReady` bez testu nieudanej wysyłki — ten sam punkt co wyżej (carried).
  - `[low]` `[reject]` Intent Alignment: wiring żywych bloków W i L (`$script:readyChildW`, `Close-ShellWindow`, agregacja kroku 11, manifest w `finally`) bez selftestu — kod ten sprawdza bieg na żywo (P1, `VERDICT PASS` w dev #1 i #2); selftest pokrywa czyste funkcje, a wyjęcie wiringu to nowa powierzchnia ponad zakres.

## Design Notes

Decyzje planu (2026-11-27 (auto), etap plan, ran on UM760):
- **Droga (a), nie (b)** (zalecenie retro, „Otwarte pytania” pkt 1). `readySignaled` i `superviseChildReady` istnieją tylko pod supervisorem, a kilkanaście kontroli uruchamia aplikację bez niego, więc (b) musiałaby zmienić je wszystkie. Droga (a) naprawia znacznik u źródła. Strona i tak dostaje `Latest` na `ready` (AD-16: „`ready` → najnowszy snapshot”), a listener istnieje przed `ready` (`bridge.ts:179-181`), więc nic nie ginie.
- **Warunek biegów L i W w logu supervisora.** Wpisy `supervise` przeżywają padnięcie dziecka. `superviseChildReady` dziecka startującego po przywróceniu znaczy ekran główny po `ready`. Bieg W ma ten sam wzór (blokada zdejmowana po drugim `supervisorChildExited`, koniec na `snapshotPublished`), więc dostaje ten sam warunek. Ocena `Get-ShellFailureRunProblems` zostaje: wymaga zera `snapshotPublished` u padniętych dzieci, czego produkt bazy nie spełniał.
- **`updateCheckFailed` dopuszczony, nie odcięty.** `MEDIASTATION_UPDATE_API` nie dochodzi do procesów `Start-ScheduledTask`, a zmiana akcji zadania łamie `Get-TaskProblems`. Dopuszczone są tylko `httpStatus` 403 i 429 (limity GitHuba), bo `check-supervise` nie sprawdza Updatera (robi to `check-update.ps1`). Każdy inny błąd Updatera dalej czerwieni werdykt.
- **P2 w zakresie tej kontroli.** `couldNotRun` dostaje krok, który niczego nie ocenił (krok 11 bez biegów). Werdykt z takim krokiem to `could not run`, exit 2, jak w preflight. Liczby sprawdzonych i przepuszczonych wpisów są w `detail` kroków 9 i 11. Inne kontrole nie są ruszane (Never).
- **Manifest zamiast hasha bajtów `profiles\`.** Folder ma 2,6 GB i 12 306 plików. Kontrola tylko czyta go przez `Copy-NetflixProfile` (robocopy), więc zmiana nazwy, długości albo czasu zapisu wystarcza jako dowód.

Przegląd kontroli czekających na `snapshotPublished` (2026-11-27, subagent Explore, grep `tools/`):
- Czekają na `snapshotPublished` jako ekran główny (`Count -ge 1` po starcie albo restarcie, bez kolejności względem `shellReady`): `check-audio-tiles.ps1:973`, `check-browserhost-restart:199`, `-reload:150`, `-reconnect:210`, `-tracer:206`, `-errors:193`, `-adopt:254`, `-action:163`, `check-foreground-report.ps1:514`, `check-native-tracer.ps1:372`, `check-moonlight-host.ps1:1313`, `check-moonlight-return.ps1:728`, `check-netflix-playback:181`, `-screens:179`, `-pause:1284`, `check-netflix-dpad\helpers.ps1:61`, `check-osk-netflix\foreground.ps1:387`, `check-osk-netflix\moonlight-ui.ps1:235`, `check-smoke.ps1:905`, `check-home-s10.ps1:1379,1733`, `spike-3-11.ps1:345`, `inject-power.ps1:268`, `check-install.ps1:458,513`, `check-update.ps1:934,1042,1058`, `check-supervise.ps1` (ok. 20 oczekiwań). Droga (a) wzmacnia każdą z nich: wpis przychodzi dopiero po `ready`.
- Liczą wpisy albo czytają pola: `check-update.ps1:106-166` (`Get-UpdatePhaseSequence`: fazy przed `ready` zlewają się w jeden `Latest`; tylko `offer` może przyjść przed `ready`, a wiodące `idle` jest opcjonalne, l. 163; ryzyko niskie, `check-update.ps1` w E2E); `inject-power.ps1:156-193` i `check-osk-netflix.ps1:528-530, 769, 790` (publikacje po `ready`, bez wpływu); `check-moonlight-host.ps1:438-452` (czas od pierwszego wpisu, może się przesunąć o chwilę, bez wpływu). `check-install.ps1:118-125` i `check-supervise.ps1:546-572, 731` wymagają zera wpisów u padniętego dziecka: droga (a) je wzmacnia.
- Żadna kontrola, test ani dokument nie wymaga `snapshotPublished` przed `ready`. Fixture'y (`check-install`, `check-hotfix-driver`, `check-update`, `check-supervise`) mają `snapshotPublished` bez `shellReady` przed nim; selftesty dalej przechodzą, bo żadna ocena nie sprawdza tej kolejności. Fixture'y zostają.

## Verification

**Commands:**
- `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"` -- expected: maszyna zapisana w Implementation Notes.
- `dotnet test MediaStation.slnx` (z katalogu worktree) -- expected: 0 czerwonych; nowe testy `ShellOutboxTests` i `ShellBridgeTests` wśród przechodzących.
- `git diff --stat` z pierwszego kryterium akceptacji (ta sama lista ścieżek) -- expected: puste.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-supervise.ps1 -SelfTest` i `pwsh -NoProfile -File tools/check-supervise.ps1 -SelfTest` -- expected: exit 0 w obu.
- Merge checks (`_bmad/custom/fp-orchestrator.toml`, `workflow.merge_checks`): `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1`, `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-run-entries.ps1`, `pwsh -NoProfile -File tools/check-checks-module.ps1`, `pwsh -NoProfile -File tools/check-run-entries.ps1`, `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-all-check-selftests.ps1`, `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` -- expected: exit 0 w każdym (`SELFTESTS PASS`). Kroki `web/` nie dotyczą (bez zmian w `web/`); kontrole `check-netflix-dpad`, `-pause`, `check-home-s10` nie dotyczą (bez zmian).
- `git diff --stat -- _bmad-output/initiative-mediastation-mvp/deferred-work.md` i `git ls-files --eol` tego pliku -- expected: tylko linie DW-323 i DW-351 (i nowe wpisy, jeśli są), `w/crlf`.
- Raz na żywo przed `built` (P1): `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-supervise.ps1 -Netflix` -- expected: wynik zapisany w Implementation Notes; werdyktem jest E2E.

**E2E (fp-e2e stage):**
- Przed każdym biegiem i po nim: hash `%LOCALAPPDATA%\MediaStation\config\` (`Get-FolderHash`) i manifest `%LOCALAPPDATA%\MediaStation\profiles\` zapisane w planie; brak zadania `MediaStation-Check-*` i procesu pod katalogiem kontroli po biegu; `Programs\MediaStation` jak przed biegiem.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-supervise.ps1` trzy razy -- expected: 3 z 3 `VERDICT PASS` (exit 0), krok 9 `pass` w każdym `steps.jsonl` (padnięte dzieci bez `snapshotPublished`, `index.html` przywrócony w trakcie, dziecko z `superviseChildReady` po przywróceniu), krok 11 `pass` z liczbą ocenionych biegów > 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-supervise.ps1 -Netflix` trzy razy -- expected: jak wyżej, 3 z 3 `VERDICT PASS`, krok 12 (Netflix) `pass` albo `notApplicable` z powodem (np. ekran `limit`); tylko kopia profilu, żadnej akcji na stronie Netflixa.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-update.ps1` i `tools/check-install.ps1` na stand-inie -- expected: `VERDICT PASS`, ten sam werdykt co przed wpisem (retro: oba PASS na `b014768`).
- Przegląd listy kontroli z Design Notes: `rg -n "snapshotPublished" tools` daje te same pliki co lista; rozbieżność zapisana w planie.
- Werdykt kroku, który nie sprawdził żadnego obiektu, to `could-not-run`, nie `pass`; werdykt E2E podaje liczbę sprawdzonych i przepuszczonych wyjątkiem (P2).

## Auto Run Result

Status: ready-for-dev (etap plan, `bmad-build-auto`, route `full`, pinned; halt po planowaniu). Ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), 2026-11-27, baseline `37c4012ce94a9e757b80781a8d727843e35a18a5`, gałąź `ticket/11.23-znacznik-ekranu-glownego-snapshotpublished-tylko`. Kodu nie zmieniono. `risk: medium` (z ticketu; badanie nie podniosło). Decyzje (auto): droga (a); warunek biegów L i W na `superviseChildReady` po przywróceniu; `updateCheckFailed` dopuszczony tylko dla `httpStatus` 403 i 429; `couldNotRun` i liczniki w krokach 9 i 11; manifest `profiles\` zamiast hasha bajtów (Design Notes). Badanie: dwa subagenty Explore (bieg L i listy `warn` `check-supervise.ps1`; przegląd kontroli z `snapshotPublished`, strona i testy). `render_skill.py` raz padł z `[WinError 5]`; powtórka przez `tools/render-skill-retry.py` przeszła (AGENTS.md).

### Etap dev (`bmad-build-auto`, 2026-11-27, ran on UM760: MEDIASTATION, F7BSI, EliteMini Series)

Status: built. `followup_review_recommended: false` (przegląd: 0 poprawek `patch` o werdykcie `high` lub `medium`; jedna `low`).

- Zmiana: droga (a). `ShellOutbox.Drain` oddaje snapshot tylko po `ready`; `MarkReady()` zdejmuje wstrzymany snapshot ze slotu i zwraca `Latest`; `ShellBridge` używa tej odpowiedzi. Bieg L i W w `check-supervise.ps1` czekają na `superviseChildReady` dziecka startującego po przywróceniu; `updateCheckFailed` 403/429 przepuszczony i policzony (też w oknie biegu A); `couldNotRun` i exit 2; manifest `profiles\`; kroki 4, 9 i 11 z licznikami.
- Pliki: `src/MediaStation.App/Shell/ShellOutbox.cs`, `ShellBridge.cs` (produkt); `tests/MediaStation.Core.Tests/ShellOutboxTests.cs`, `ShellBridgeTests.cs` (9 nowych metod); `tools/check-supervise.ps1` (kontrola, selftest 296 przypadków); `tools/fixtures/check-supervise.run-l-baseline.fixture.jsonl` (nowy, wycinek prawdziwego logu bazy); `_bmad-output/.../deferred-work.md` (DW-323 i DW-351 `done` z commitem `e8fcc478abe8db657dd90254d2c91aeb8a9b0d70`, nowy DW-363); plan.
- Przegląd (thorough, 4 soczewki): 25 uwag — patch 1 (low: komentarze XML po angielsku), odroczone 0, odrzucone 24 z powodami w `## Review Triage Log` (false 10, low 14).
- Weryfikacja: `dotnet test MediaStation.slnx` 5426 testów, 0 niepowodzeń (1 pominięty, istniejący); po poprawce komentarzy 198 testów (Shell, Supervis, Readiness) zielonych; diff chronionych ścieżek pusty; `-SelfTest` PASS 296 w 5.1 i 7; merge checks 6 z 6 exit 0; P1 na żywo: bieg 1 `VERDICT FAIL` tylko w kroku 14 (DW-363, wyścig pauzy Netflixa), powtórka `VERDICT PASS`; kroki 4, 9, 11 `pass` w obu; hash `config\` i manifest `profiles\` bez zmian. Znane niestabilne testy: żaden nie padł (powtórki: 0).
- Ryzyka resztkowe: (1) DW-363: `warn pauseResolved {timeout}` w kroku 14 (`-Netflix`) może dać czerwony werdykt w którymś z trzech biegów E2E; (2) ścieżka `VERDICT could not run` pokryta w selftescie tylko przez `Get-CheckedStepStatus`; (3) `check-update.ps1` i `check-install.ps1` na stand-inie oraz 3 z 3 biegi `check-supervise.ps1` to zadanie etapu E2E.

### Etap dev #2 (`bmad-build-auto`, 2026-11-27, ran on UM760: MEDIASTATION, F7BSI, EliteMini Series; po E2E #1 `fail`)

Status: built. `followup_review_recommended: false` (przegląd: 1 poprawka `patch` o werdykcie `low`, 0 `high`, 0 `medium`).

- Przyczyna N1 (kroki 12, 13, 15): powtórzony pid w logu kontroli (dziecko 19716 i 1944 pojawiły się w dwóch biegach); `Get-ChildEntries` zwracała pierwsze dziecko o tym pid, więc kroki oceniły stare dziecko. Błąd kontroli sprzed 11.23, nie regresja produktu i nie flake produktu (szczegóły: Implementation Notes, `### Dev #2`).
- Zmiana: `tools/check-supervise.ps1` (`Find-RunOfPid`, `Find-ChildOfPid` zwracają najnowsze dopasowanie; `Get-RunOf` i `Get-ChildEntries` z nich korzystają; komentarze); `tools/fixtures/check-supervise.pid-reuse.fixture.jsonl` (nowy, 185 linii prawdziwego logu N1); selftest 306 przypadków (10 nowych, mutacja `-First 1` wywala 5). Kod produktu i testy C# bez zmian w dev #2.
- Przegląd (thorough, 4 soczewki, diff od baseline): 26 uwag — patch 1 (low: komentarz „run L” zamiast „run W”), odroczone 0, odrzucone 25 (false 3, low 22; większość to punkty `carried` z dev #1), powody w `## Review Triage Log`.
- Weryfikacja: `-SelfTest` PASS 306 w 5.1 i 7 (po poprawce komentarza też); merge checks 6 z 6 exit 0; bieg na żywo `check-supervise.ps1 -Netflix` (P1) `VERDICT PASS`, kroki 4, 9, 11, 12, 13, 14, 15, 16 `pass`; hash `config\` i manifest `profiles\` bez zmian; po biegu brak zadań `MediaStation-Check-*` i procesów.
- Ryzyka resztkowe: (1) powtórzony pid jest rzadki, bieg na żywo go nie wymusza; dowodem jest fixture z prawdziwego logu; (2) `tools/check-update.ps1` l. 1077 i 1079 ma ten sam wzorzec `-First 1` po pid, ale czyta jeden bieg A (nie zmieniano: poza zakresem, Never); (3) DW-363 może czerwienić krok 14 w biegu `-Netflix`; (4) gałąź `VERDICT could not run` nie była widziana na żywo.

## E2E checks

### Attempt 1

Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series). HEAD: `d3b8fa8d2460c924c36b986d1017720c9d8239f9`. Czas: 2026-11-27, 20:07-21:33 (czas lokalny). Etap E2E, sesja „E2E 11.23”.

Biegi: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/<skrypt>.ps1` z katalogu worktree. Logi biegów: `%TEMP%\e2e-11.23\*.log`. Dowody: `%LOCALAPPDATA%\MediaStation\logs\*-evidence-*`.

| Scenariusz | Komenda | Wynik | Dowód |
|---|---|---|---|
| S1: `check-supervise.ps1`, bieg 1 z 3 | brak flag | pass, exit 0 | `supervise-evidence-20261127190708`; krok 9: 3 dzieci, 2 padły bez `snapshotPublished`, gotowe po przywróceniu pid 18424; krok 11: 7 biegów, 43 wpisy `warn`/`error`, 0 przepuszczonych `updateCheckFailed` |
| S2: bieg 2 z 3 | brak flag | pass, exit 0 | `supervise-evidence-20261127200625`; krok 9: pid 16396; krok 11: 7 biegów, 43 wpisy, 0 przepuszczonych. Pierwsza próba S2 (20:12) została przerwana przez śmierć procesu biegu i nie jest liczona; powtórzona 21:06 |
| S3: bieg 3 z 3 | brak flag | pass, exit 0 | `supervise-evidence-20261127201014`; krok 9: pid 20444; krok 11: 7 biegów, 43 wpisy, 0 przepuszczonych |
| N1: `check-supervise.ps1 -Netflix`, bieg 1 z 3 | `-Netflix` | **fail**, `VERDICT FAIL (25 problems)`, exit 1 | `supervise-evidence-20261127201346`; kroki 12, 13 i 15 `fail`; kroki 4, 9 (pid 18676, 2 padły bez `snapshotPublished`) i 11 (7 biegów, 43 wpisy, 0 przepuszczonych) `pass`; krok 14 `notApplicable` (krok 12 padł) |
| N2: bieg 2 z 3 | `-Netflix` | pass, exit 0 | `supervise-evidence-20261127202044`; krok 9: pid 10336; krok 11: 7 biegów, 57 wpisów, 14 przepuszczonych `updateCheckFailed` (403/429); kroki 12 i 14 `pass` |
| N3: bieg 3 z 3 | `-Netflix` | pass, exit 0 | `supervise-evidence-20261127202457`; krok 9: pid 14708; krok 11: 7 biegów, 57 wpisów, 14 przepuszczonych; kroki 12 i 14 `pass` |
| `check-install.ps1` na stand-inie | brak flag | pass, exit 0, `VERDICT PASS` | `install-evidence-20261127203017` |
| `check-update.ps1` na stand-inie | brak flag | pass, exit 0, `VERDICT PASS` | `update-evidence-20261127203105` |
| Przegląd listy kontroli czekających na `snapshotPublished` | `rg -l "snapshotPublished" tools` | pass | lista plików zgadza się z Design Notes. Jedna różnica: `tools\check-run-entries.ps1` (linia 90) nie jest na liście; to syntetyczny wpis testu własnego, bez oczekiwania na `snapshotPublished`, bez wpływu |
| Hash `config\` i manifest `profiles\` | krok 0 i krok 16 każdego biegu | pass | hash `config\` zaczyna się od `AD105C3C400…`, krok 16 `pass` w 6 biegach; manifest `profiles\` przed i po: `9EBCA09071E27F6A68C893F34C32B4343D4EDFE360D97F3EE7866F7D5437BAF9`, 12306 plików, w 6 biegach |
| Sprzątanie po biegach | zadania, procesy, `Programs\MediaStation` | pass | po biegach: brak zadań `MediaStation-Check-*`, `Programs\MediaStation` nie istnieje. Po przerwanym S2 usunąłem własne zadanie `MediaStation-Check-20261127191100-1376`, procesy z jego folderu i sam folder |

Liczby (P2): krok 11 sprawdził 43 wpisy w biegach bez `-Netflix` i w N1 oraz 57 w N2 i N3, w 7 biegach każdy. Przepuszczone wyjątkiem 403/429: 0 w S1-S3, 14 w N2 i N3 (N1 miał 2 według linii REMARK). Żaden krok nie miał zera sprawdzonych obiektów, więc `could-not-run` nie wystąpiło. Gałąź `VERDICT could not run` (exit 2) nie wystąpiła na żywo.

#### Porażka: N1, kroki 12, 13 i 15

- Uruchomiono: `check-supervise.ps1 -Netflix`, bieg 1 z 3, 20:13:46-20:20:43, exit 1, `VERDICT FAIL (25 problems)`.
- Krok 12, oczekiwane: nowe dziecko po zabiciu pierwszego przyjmuje przeglądarkę (`appAdopted`, `probeExisting`, `adoptionProbed`, `pageSessionReady`) bez `appLaunch`. Zaobserwowane (wyjście kontroli): `no pageSessionReady of the new child within 60 s`, `no appAdopted of supervise-check-netflix in the new child`, `no probeExisting ...`, `no adoptionProbed ...`, `the new child launched the browser again (appLaunch)`.
- Krok 13, oczekiwane: dziecko N+1 pokazuje ekran główny, adoptuje stand-in i zgłasza gotowość. Zaobserwowane: `no snapshotPublished of the child of N+1 within 60 s`, `no appWindowAttached (adoption) of the child of N+1 within 30 s`, `no readySignaled of the child of N+1 within 15 s of its home screen`.
- Krok 15, oczekiwane: bieg X startuje N+1 i wraca do niej po wycofaniu N+2. Zaobserwowane: 14 problemów (`S3: supervisor: start version '0.0.0-check...', expected '0.0.1-check...'`, 3 dzieci zamiast 1, `warn`/`error` spoza listy biegu itd.).
- Log produktu z tego biegu (`check-data-logs\mediastation-2026-11-27.jsonl`) ma wpisy, których kontrola nie widziała. Dziecko 19716 (start 20:16:26.945): `appAdopted` 20:16:29.584, `shellReady` i `snapshotPublished {rev: 1}` 20:16:29.605-606, `readySignaled` 20:16:29.614, `superviseChildReady`, `cdpConnected {adopted: true}`, `probeExisting {outcome: adopted}`, `adoptionProbed`, `pageSessionReady` 20:16:31.079, bez drugiego `appLaunch`. W kroku 13 dziecko N+1 miało `snapshotPublished` 20:17:53.029 i `appWindowAttached {adopted: true}` 20:17:53.004.
- Gdzie jest przyczyna (PRZYPUSZCZENIE): po stronie kontroli. Pięć problemów kroku 12 pasuje do oceny pierwszego dziecka (14416, które miało `appLaunch` i nie miało `appAdopted`) zamiast nowego (19716); `Get-ChildEntries` i `Get-SEntries` nie są w diffie 11.23. Krok 15 to kaskada: zadanie nie wskazywało N+1 po kroku 13. Nie wiem, czemu kontrola oceniła złe dziecko; nie wykluczam regresji w kodzie kontroli z 11.23 (kroki 12 i 13 czytają log przez te same funkcje). Krok 14 (DW-363) nie padł w żadnym biegu.
- Powtarzalność: N2 i N3 przeszły (3 z 3 nie jest spełnione: 2 z 3).

Nie wykonano na żywo: gałąź `VERDICT could not run`, prawdziwy Moonlight po restarcie i restart Windows (acceptance użytkownika na UM760).

E2E verdict: fail
### Attempt 2

Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series). HEAD: `d18d9c6f948aa20b9fa710b8f57ce5645972d840` (z poprawką `Find-ChildOfPid`/`Find-RunOfPid`). Czas: 2026-11-27, 22:06-22:32 (czas lokalny). Etap E2E, sesja „E2E 11.23 #2”.

Biegi: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/<skrypt>.ps1` z katalogu worktree, jeden po drugim. Logi: `%TEMP%\e2e-11.23-2\*.log`. Dowody: `%LOCALAPPDATA%\MediaStation\logs\*-evidence-*`.

| Scenariusz | Komenda | Wynik | Dowód |
|---|---|---|---|
| S1: `check-supervise.ps1`, bieg 1 z 3 | brak flag | pass, exit 0, `VERDICT PASS` | `supervise-evidence-20261127210601`; krok 9 `pass` (3 dzieci, 2 padły bez `snapshotPublished`, gotowe po przywróceniu pid 18676, `restored index.html`); krok 11 `pass`: 7 biegów, 54 wpisy, 11 przepuszczonych `updateCheckFailed` |
| S2: bieg 2 z 3 | brak flag | pass, exit 0 | `supervise-evidence-20261127210941`; krok 9 `pass` (pid 4088); krok 11: 7 biegów, 43 wpisy, 0 przepuszczonych |
| S3: bieg 3 z 3 | brak flag | pass, exit 0 | `supervise-evidence-20261127211320`; krok 9 `pass` (pid 4880); krok 11: 7 biegów, 43 wpisy, 0 przepuszczonych |
| N1: `check-supervise.ps1 -Netflix`, bieg 1 z 3 | `-Netflix` | pass, exit 0 | `supervise-evidence-20261127211652`; krok 9 `pass` (pid 15508); krok 11: 7 biegów, 48 wpisów, 5 przepuszczonych; kroki 12, 13, 14, 15 `pass` |
| N2: bieg 2 z 3 | `-Netflix` | pass, exit 0 | `supervise-evidence-20261127212101`; krok 9 `pass` (pid 2844); krok 11: 7 biegów, 57 wpisów, 14 przepuszczonych; kroki 12-15 `pass` |
| N3: bieg 3 z 3 | `-Netflix` | pass, exit 0 | `supervise-evidence-20261127212509`; krok 9 `pass` (pid 7124); krok 11: 7 biegów, 57 wpisów, 14 przepuszczonych; kroki 12-15 `pass` |
| `check-install.ps1` | brak flag | pass, exit 0, `VERDICT PASS` | `%TEMP%\e2e-11.23-2\check-install.log` (odczyt narzędziem Read) |
| `check-update.ps1` | brak flag | pass, exit 0, `VERDICT PASS` | `%TEMP%\e2e-11.23-2\check-update.log` (odczyt narzędziem Read) |
| Hash `config\` i manifest `profiles\` | krok 0 i krok 16 każdego biegu | pass | hash `config\` `AD105C3C400168A24B3DBA634A2F0F8B352280087C06943C49DA235B7B7C7EF0` w kroku 0, krok 16 `trust` bez problemów w 6 biegach; manifest `profiles\` przed i po: `9EBCA09071E27F6A68C893F34C32B4343D4EDFE360D97F3EE7866F7D5437BAF9`, 12306 plików, w 6 biegach |
| Sprzątanie | zadania, procesy, `Programs\MediaStation` | pass | po biegach: 0 zadań `MediaStation-Check-*`, 0 procesów `MediaStation*`, `Programs\MediaStation` nie istnieje |

Liczby (P2): w każdym z 6 biegów krok 11 ocenił 7 biegów (0 kroków z zerem sprawdzonych obiektów, więc `could-not-run` nie wystąpiło). Sprawdzone wpisy `warn`/`error`: S1 54, S2 43, S3 43, N1 48, N2 57, N3 57. Przepuszczone wyjątkiem 403/429: S1 11, S2 0, S3 0, N1 5, N2 14, N3 14. Krok 14 (DW-363) przeszedł we wszystkich 3 biegach `-Netflix`; nie był wyłączany. Krok 12 (Netflix) `pass` w 3 z 3, bez ekranu `limit`; kopia profilu w izolowanym data roocie, bez akcji na stronie Netflixa.

Nie wystąpiło na żywo: gałąź `VERDICT could not run` (exit 2); powtórzony pid (poprawka N1 z attempt 1 ma dowód w fixture i `-SelfTest`, nie w biegu na żywo); prawdziwy Moonlight po restarcie i restart Windows (odbiór użytkownika na UM760). Przegląd listy kontroli z `snapshotPublished` zrobiony w attempt 1 (kod kontroli i produktu bez zmian listy od tego czasu).

E2E verdict: pass