---
title: 'Tryb `--smoke` uruchamia BrowserHost z regułą `appId` i raportem'
type: 'feature'
ticket: '22'
created: '2026-11-01'
status: done
baseline_revision: 'ce1d4ace0110e8d2359e58e6fca59836ce4c9ce7'
route: 'full'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter','edge-case-hunter','verification-gap','intent-alignment']
review_loop_iteration: 1
followup_review_recommended: false
context: ['{project-root}/AGENTS.md']
warnings: ['oversized']
deferred: []
---

<intent-contract>

## Intent

**Problem:** `MediaStation.exe --smoke <appId>` kończy się dziś `modeUnsupported` z kodem 4, a `CliArgs` przepuszcza `--smoke " "` i `--smoke "a b"`, bo reguła kebab-case żyje tylko w walidacji configu (F2 retro epic-foundation-contracts). Wpis 23 (przebieg Netflixa) i epic-deploy-resilience (osobne kody) nie mają na czym stanąć.

**Approach:** Jedna reguła `appId` w Core, używana przez config i CLI. Decyzja startu daje tryb Smoke, a App wykonuje go jak pilot bez shella: prawdziwy BrowserHost i driver do `hello`, zamknięcie przeglądarki, wpis `smokeReport` i kod wyjścia. Logika przebiegu i raport są czyste, w Core (AD-3).

## Boundaries & Constraints

**Always:**
- Mutex jest sprawdzany przed trybem Smoke (AD-2, AD-13); złe argumenty kończą się przed mutexem, jak dziś.
- Przebieg używa prawdziwego `BrowserHost` przez `IAppHostPort`, tej samej fabryki co tryb główny (`CreateWebHost`).
- Każdy przebieg po przejęciu mutexu kończy się dokładnie jednym wpisem `smokeReport`, a potem `stop` z tym samym kodem.
- Przeglądarka uruchomiona przez smoke jest zamknięta przed końcem procesu, także po porażce.
- Czas przez wstrzyknięty `TimeProvider` (AD-14), I/O tylko w App (AD-3).
- Maszyna w planach i dowodach: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), sprawdzone 2026-11-01.
- Żywa kontrola czeka na `%LOCALAPPDATA%\MediaStation\pause-measure\foreground.lock` albo martwy `pid` (AGENTS.md); przy zajętej blokadzie lub `limit` wynik to „nie dotyczy” z powodem.

**Never:**
- Bez przebiegu Netflixa (profil, odtwarzanie, pauza, Back, key system): wpis 23. Smoke nie wysyła `action`, więc nie wybiera profilu ani niczego nie odtwarza.
- Bez osobnych kodów `CdpUnavailable`, `PortInUse`, `ProfileInUse` i bez porównania `Browser.getVersion`: epic-deploy-resilience. `ErrorCode` trafia tylko do raportu.
- Bez Orchestratora, shella, WebView2, InputHub, WindowManagera i AudioRoutera w trybie Smoke.
- Bez sondy `ProbeExisting`: żywa przeglądarka na profilu to `ProfileInUse`, a nie adopcja.
- Bez zmian w plikach ticketów (`tickets.toml`, plik epiki, retro).
- Bez zmian zachowania trybu głównego i kalibracji.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Sukces | `--smoke netflix`, mutex wolny, `hello` strony | start, `AppWindowAttached`, `PageSessionReady`, stop potwierdzony; `smokeReport{passed:true, steps:[window,hello,stop]}`; kod 0 | brak |
| Spacja | `--smoke " "` | `invalidArguments` z powodem kebab-case; kod 2; mutex nieruszony | brak raportu |
| Spacja w środku | `--smoke "a b"` | jak wyżej | brak raportu |
| Inne niepoprawne | `Netflix-PL`, `netflix\n`, `a--b`, `a-`, `1a` | jak wyżej; `--smoke ""` i `-x` zachowują dotychczasowe powody | brak raportu |
| Żywa instancja | `--smoke netflix`, mutex zajęty | `instanceRejected{mode:smoke}`; kod 3; przeglądarki nie ma | brak raportu |
| Zły config | config nie przechodzi walidacji | `configError`, `smokeReport{failure:configInvalid}`; kod 6; przeglądarki nie ma | raport |
| Nieznana aplikacja | `appId` spoza `apps.json` | `smokeReport{failure:unknownApp}`; kod 8; przeglądarki nie ma | raport |
| Nie `web` | `--smoke moonlight-pc` | `smokeReport{failure:notWebApp}`; kod 8; przeglądarki nie ma | raport |
| Porażka startu | `CommandFailed(start, ProfileInUse/PortInUse/CdpUnavailable/…)` | `failure:commandFailed` z `errorCode`, potem stop; kod 8 | cudza przeglądarka nieruszona: stop bez sesji to sukces hosta |
| Awaria przed `hello` | `ProcessExited`, `CdpLost`, `PageVersionRejected` | `failure:processExited` / `cdpLost` / `pageVersionRejected`, potem stop; kod 8 | pierwszy powód wygrywa |
| Brak `hello` | 60 s bez `PageSessionReady` | `failure:helloTimeout`, potem stop; kod 8 | spóźnione zdarzenia ignorowane |
| Porażka stopu | `CommandFailed(stop)` albo brak wyniku w `stoppingTimeout` | `passed:false`, `stopFailure:commandFailed` / `stopTimeout`, także po `hello`; kod 8 | pierwszy powód przebiegu zostaje w `failure` |
| Obce wyniki | `CommandCompleted/Failed` z innym `cmdId`, inny `appId`, zdarzenia po końcu | ignorowane | brak |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Config/ConfigValidation.cs:212,268,281` -- prywatny regex `KebabCase` (`^[a-z][a-z0-9]*(-[a-z0-9]+)*\z`) dla `id` i `service`; przejmuje go nowa reguła. Komunikaty błędów configu bez zmian.
- `src/MediaStation.Core/Cli/CliArgs.cs` -- parser; pusty i `-` na początku mają własne powody, które zostają. `CliMode.Smoke` ma komentarz „nieobsługiwany” do poprawy.
- `src/MediaStation.Core/Cli/StartDecision.cs:62-80` -- końcówka `Decide` daje `modeUnsupported`; `Exit` niesie `Level/Msg/Data`, `CalibrationExit` to wzorzec decyzji kodu w Core.
- `src/MediaStation.Core/Cli/ExitCode.cs` -- `Unsupported = 4` traci użytkownika. `tests/.../ExitCodeTests.cs` przypina nazwy i wartości. Nic w `tools/` nie sprawdza kodu 4.
- `src/MediaStation.App/CompositionRoot.cs:79-97` -- wykonanie decyzji; `LoadConfig` (l. 112), `CreateWebHost` (l. 365, do użycia bez zmian), `AttachStopLogging`. `StartCalibration` to wzorzec trybu bez okna, ale blokuje wątek UI; smoke pracuje w tle, a kończy `app.Dispatcher.BeginInvoke(() => app.Shutdown(code))`. Bez okna proces żyje do jawnego `Shutdown`. `CompositionRootStartupOrderTests` czyta ten plik jako tekst: nie dokładaj drugiego `postsTo?.Post`, `new OrchestratorLoop(` ani `loop.Start();`.
- `src/MediaStation.App/Hosts/Browser/BrowserHost*.cs` -- zmiana tylko w `BrowserHost.PageMessages.cs`: nowy fakt przy przyjętym `hello`. Metody portu nie rzucają. Kolejność: `AppWindowAttached`, potem CDP; odpowiedź na `Page.navigate` czeka na commit i `hello` może ją wyprzedzić, a dopiero po niej idzie `CommandCompleted(start)`. `PageSessionReady` przychodzi po `hello`, ale też po reconnekcie do tego samego dokumentu (`BrowserHost.Reconnect.cs:129`), więc nie dowodzi `hello`. Stop bez sesji daje `CommandCompleted`. Start przerwany stopem daje `CommandFailed(start)` i wpis `warn`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs:214` -- nieznany fakt to `OrchestratorResult.None`, więc nowy fakt nie zmienia trybu głównego. `src/MediaStation.Core/Contracts/MessageTypes.cs:53` i `CoreMessageContractTests.cs:1009` to wzorzec rejestracji faktu i schematu.
- `src/MediaStation.Core/Contracts/Messages.cs` -- `AppWindowAttached`, `PageSessionReady`, `ProcessExited`, `CdpLost`, `PageVersionRejected`, `CommandCompleted`, `CommandFailed`, `ErrorCode`; `AppCommands.cs` -- `StartApp`, `StopApp`.
- `tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs` -- `Harness` z prawdziwym hostem i `FakeTransport`; `BeforePost` przekazuje fakty do runnera, `PushBinding` daje `hello`, `ProfileHeld`/`PortHeld` dają porażkę startu. Testy App są linkowane w `MediaStation.Core.Tests.csproj`: nowy plik runnera trzeba tam dopisać.
- `tools/check-browserhost-tracer.ps1` -- wzorzec żywej kontroli (ścieżka publish, log, dowody, sprzątanie).

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Config/AppIdRule.cs` -- nowa publiczna statyczna reguła `IsValid(string)` z regexem przeniesionym z `ConfigValidation`, z komentarzem o `\z` -- jedna reguła z F2.
- [x] `src/MediaStation.Core/Config/ConfigValidation.cs` -- `id` i `service` używają `AppIdRule.IsValid`; pole `KebabCase` znika -- bez drugiej kopii regexu.
- [x] `src/MediaStation.Core/Cli/CliArgs.cs` -- po kontroli pustego i `-` odrzuć wartość niespełniającą reguły polskim powodem wzorowanym na configu (`appId „a b” nie jest w kebab-case (np. „netflix”, „plex-htpc”)`); popraw komentarze -- `--smoke " "` nie jest już trybem.
- [x] `src/MediaStation.Core/Cli/ExitCode.cs` -- usuń `Unsupported`, dodaj `SmokeFailed = 8` z opisem, zostaw uwagę, że wartość 4 nie wraca, a osobne kody dokłada epic-deploy-resilience.
- [x] `src/MediaStation.Core/Cli/StartDecision.cs` -- nowy rekord `StartDecision.Smoke(string AppId)` zamiast `modeUnsupported`; switch ma jawne ramię `CliMode.Run`, a domyślne rzuca `InvalidOperationException` -- nowy tryb bez ramienia nie może po cichu otworzyć shella.
- [x] `src/MediaStation.Core/Contracts/Messages.cs`, `MessageTypes.cs`, wygenerowane schematy i typy -- nowy `Event` `PageHelloAccepted(string AppId, PageHello Hello)` zarejestrowany jak `PageSessionReady` -- smoke musi widzieć samo `hello` z jego danymi.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs` -- przy przyjętym `hello` wyślij `PageHelloAccepted` tuż przed `ReportSessionReady`; `tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs`: `Posted` pomija też nowy fakt, tak jak `PageSessionReady`, a istniejące asercje zostają w mocy -- jedno źródło faktu `hello`.
- [x] `src/MediaStation.Core/Smoke/SmokeFlow.cs` -- czysty automat i raport wg sekcji Design Notes; bez I/O i bez czasu.
- [x] `src/MediaStation.App/Smoke/SmokeRunner.cs` -- pętla wg Design Notes; dopisz link w `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj`.
- [x] `src/MediaStation.App/Smoke/SmokeMode.cs` -- sekwencja trybu wg Design Notes, z wstrzykniętymi seamami, linkowana do testów jak runner -- gałęzie configu, odrzucenia, wyjątku i kodu wyjścia muszą dać się wykonać w `dotnet test`.
- [x] `src/MediaStation.App/CompositionRoot.cs` -- gałąź `StartDecision.Smoke`: `AttachStopLogging`, potem `Task.Run` na `SmokeMode.RunAsync` z `LoadConfig`, `CreateWebHost` i `Shutdown` na dispatcherze; bez innej logiki.
- [x] `tests/MediaStation.Core.Tests/SmokeModeTests.cs` -- zły config daje jeden `smokeReport{failure:configInvalid}` i `shutdown(6)` bez wywołania fabryki hosta; `unknownApp` i `notWebApp` tak samo z kodem 8; wyjątek fabryki daje `smokeUnexpected`, `smokeReport{failure:unexpected}` i `shutdown(8)`; nieudany raport ma poziom `error`, sukces `info`, a `shutdown` idzie po wpisie, dokładnie raz, z kodem raportu.
- [x] `tests/MediaStation.Core.Tests/CliArgsTests.cs`, `StartDecisionTests.cs`, `ExitCodeTests.cs`, `ConfigValidationTests.cs` -- `Netflix-PL` staje się niepoprawny; `" "`, `"a b"` i pozostałe wiersze macierzy odrzucone bez ruszania mutexu; tryb Smoke przy wolnym mutexie; zajęty mutex bez zmian; teoria zgodności: ten sam zestaw wartości daje ten sam werdykt w CLI i w `apps.json`.
- [x] `tests/MediaStation.Core.Tests/SmokeFlowTests.cs` -- każdy wiersz macierzy na automacie, kody, dane raportu, obce wyniki, pierwszy powód wygrywa. Dodatkowo: `PageSessionReady` bez `PageHelloAccepted` nie zalicza `hello`; `hello` przed `CommandCompleted(start)` nie daje stopu, a oba porządki dają ten sam raport; `webdriver:true` daje `webdriverDetected`, inny `service` daje `serviceMismatch`; termin stopu ma dolną granicę. W testach Orchestratora: `PageHelloAccepted` nie zmienia stanu ani nie daje komend.
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests.Smoke.cs` -- fakt jest przekazywany do runnera przed zapisem w `Posted`, więc asercja na `Posted` po raporcie musi czekać przez `Eventually`; dodatkowo: reconnect do tego samego dokumentu bez `hello` nie zalicza kroku; `SmokeRunner` z prawdziwym hostem z `Harness`: sukces do `hello` z zamknięciem procesu, `ProfileHeld` bez startu procesu i bez zabicia czegokolwiek, brak `hello` z `FakeTimeProvider`, brak wyniku stopu z fake'owym hostem.
- [x] `tools/check-smoke.ps1` -- powtarzalna kontrola prawdziwego procesu wg sekcji Verification; dowody w `logs\smoke-evidence-<ts>`; przy zajętej blokadzie pomiaru żywy krok ma status „nie dotyczy” z powodem. Wycinek logu instancji głównej nie może kończyć się na `stop` cudzego procesu (log nie ma pid), a krok `skipped` daje kod 2 i jest nazwany w werdykcie zamiast `PASS`.
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` (AD-13, Smoke) -- jedno zdanie: raport to wpis `smokeReport`; kod 0 przy sukcesie, `ConfigInvalid` (6) przy złym configu, `SmokeFailed` (8) przy innej porażce przebiegu, do czasu osobnych kodów; do wpisu 23 przebieg kończy się na `hello`; `appId` podlega tej samej regule co w configu.

**Acceptance Criteria:**
- Given strona zgłasza `hello` z `webdriver: true` albo z obcym `service`, albo CDP wraca po reconnekcie bez `hello`, when przebieg się kończy, then kod jest różny od 0, a `smokeReport` nazywa powód.
- Given zatrzymana instancja główna i poprawny config, when autor uruchamia `MediaStation.exe --smoke netflix`, then Edge wstaje przez BrowserHost, log ma `pageHello` z `service: netflix` i `webdriver: false`, przeglądarka znika, a proces kończy się kodem 0 po `smokeReport{passed:true}`.
- Given działa instancja główna, when autor uruchamia `--smoke netflix`, then proces kończy się kodem 3, nie otwiera przeglądarki i nie zmienia działania instancji głównej.
- Given `--smoke " "` albo `--smoke "a b"`, when proces startuje, then kończy się kodem 2 z `invalidArguments`, a mutex nie jest ruszany.
- Given ta sama wartość `appId`, when trafia do CLI i do `apps.json`, then obie drogi dają ten sam werdykt.

## Implementation Notes

Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), 2026-11-01, Edge 156.0.4314.58. Pomiar pauzy nie biegł (`foreground.lock` brak).

**Dowody.**
- `dotnet build MediaStation.slnx -c Release` -- 0 ostrzeżeń, 0 błędów. `dotnet test MediaStation.slnx -c Release --no-build` -- 2491 przechodzą, 0 pominiętych.
- `tools/check-smoke.ps1 -Publish` -- kod 0, dwa przebiegi, dowody `logs\smoke-evidence-20261101-133158` i `-133623`. `--smoke " "` i `"a b"`: kod 2 z powodem kebab-case. `smoke-check-absent`: kod 8, `unknownApp`. `moonlight-pc`: kod 8, `notWebApp`; w obu bez `browserHostEnabled`, `appLaunch` i nowej przeglądarki. Przy żywej instancji głównej `--smoke netflix`: kod 3, `instanceRejected {mode: smoke}`, bez przeglądarki; `--smoke "a b"` nadal kod 2, więc złe argumenty kończą się przed mutexem; instancja żyje dalej.
- Po jej zamknięciu `--smoke netflix`: kod 0 po 7-11 s, w kolejności `appLaunch`, `appWindowAttached`, `pageHello {service: netflix, webdriver: false}`, `smokeReport {passed: true, steps: [window, hello, stop]}`, `stop {exitCode: 0}`. Profil `netflix` bez procesu, bez `warn` i `error`. Strona stanęła na `pageScreen {name: profiles}`: smoke nie wysłał `action`, nie wybrał profilu i niczego nie odtworzył.
- Gałąź „nie dotyczy”: blokada w pliku tymczasowym (`-LockPath`) z żywym `pid` i `-LockWaitMinutes 0` dała kroki 1-2 bez zmian, oba żywe kroki `notApplicable` z powodem i kod 2. Prawdziwej blokady nie ruszano.

**Mutacje, każda oblała testy, kod przywrócony.**
- Reguła z `$` zamiast `\z`: 3. CLI bez reguły: 21.
- Automat: porażka startu bez stopu: 13; obcy `cmdId` w `Stopping`: 3; obcy `appId` przy `hello`: 1; porażka stopu daje kod 0: 3; późniejszy powód nadpisuje pierwszy: 7.
- Runner: bez nowego terminu stopu: 2; zdarzenie odnawia termin: 2; brak `host.Stop`: 4.

**Decyzje w miejscach, których plan nie rozstrzygał.**
- `errorCode` po `CommandFailed(stop)`: pierwszy kod zostaje, a kod stopu trafia do raportu tylko, gdy wcześniej żadnego nie było.
- `smokeReport` ma poziom `error` przy porażce, `info` przy sukcesie. Dopisane `SmokeFlow.Unexpected` i wpis `smokeUnexpected` z wyjątkiem dla wiersza „wyjątek daje raport”.
- `check-smoke.ps1`: kod 2 to „nie dotyczy” albo „nie dało się uruchomić”, jak w `check-netflix-pause.ps1`. Domyślne czekanie na blokadę to 30 min (`-LockWaitMinutes`). Okno shella instancji głównej też zajmuje ekran, więc ten krok należy do żywych.
- `limit`: smoke kończy na `hello`, więc ekran limitu nie jest porażką. Skrypt daje „nie dotyczy” tylko, gdy przebieg nie przeszedł, a log ma `pageScreen {name: limit}`; ta gałąź nie zaszła na żywo.

**Ryzyka i luki.**
- Gałęzie `ConfigInvalid` i `Unexpected` w `CompositionRoot` nie były uruchomione w prawdziwym procesie: wymagałoby to zepsucia prawdziwego configu, a plan tego nie zleca. Raporty i kody sprawdza `SmokeFlowTests`.
- Prawdziwe `ProfileInUse`, `PortInUse` i `CdpUnavailable` nie zaszły na żywo; `ProfileInUse` sprawdza `BrowserHostTests.Smoke` na prawdziwym hoście i fake'ach.
- Automat liczy `PageSessionReady` jako `hello`, a host wysyła ten fakt też po reconnekcie do tego samego dokumentu. Zerwanie CDP między końcem startu a pierwszym `hello` dałoby krok `hello` bez `pageHello`. Okno jest wąskie, a `check-smoke.ps1` osobno wymaga `pageHello`.
- Wyjątek po `host.Start` nie zamknąłby przeglądarki. Metody portu i automat nie rzucają, więc dziś ta ścieżka nie jest osiągalna.

### Pętla przeglądu 1 (obowiązuje; wszystko powyżej to historia poprzedniej próby)

Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), 2026-11-01, Edge 156.0.4314.58. Pomiar pauzy nie biegł (`foreground.lock` brak, zadanie `MediaStation-PauseMeasure` w stanie `Ready`).

**Dowody, zebrane od nowa na końcowym drzewie.**
- `dotnet build MediaStation.slnx -c Release` -- 0 ostrzeżeń, 0 błędów. `dotnet test MediaStation.slnx -c Release --no-build` -- 2537 przechodzą, 0 pominiętych. Trzy wcześniejsze przebiegi z rzędu (2536 testów, przed dopisaniem jednego testu `SmokeMode`) też bez porażki.
- `tools/check-smoke.ps1 -Publish` -- kod 0, dwa przebiegi, dowody `logs\smoke-evidence-20261101-140100` i `-142933`. `--smoke " "` i `"a b"`: kod 2. `smoke-check-absent`: kod 8, `unknownApp`. `moonlight-pc`: kod 8, `notWebApp`. Przy żywej instancji głównej `--smoke netflix`: kod 3, `instanceRejected {mode: smoke}`; `--smoke "a b"` nadal kod 2; instancja żyje dalej.
- Po jej zamknięciu `--smoke netflix`: kod 0 po 6-7 s, w kolejności `appLaunch`, `appWindowAttached`, `pageHello {service: netflix, webdriver: false}`, `smokeReport {passed: true, steps: [window, hello, stop]}`, `stop {exitCode: 0}`. Bez `warn` i `error`. Strona stanęła na `pageScreen {name: profiles}`: bez `action`, bez wyboru profilu, bez odtwarzania. Po przebiegu żadna przeglądarka nie została na profilach MediaStation.
- Wycinek logu instancji głównej (`run-main-instance.jsonl`) przechodzi przez `stop` obu odrzuconych procesów i kończy się jej własnym `stop {exitCode: 0}`.
- Gałąź „nie dotyczy”: blokada w pliku tymczasowym (`-LockPath`) z żywym `pid` i `-LockWaitMinutes 0` dała kroki 1-2 bez zmian, oba żywe kroki `notApplicable` i kod 2. Gałąź `skipped`: `LOCALAPPDATA` skryptu na pustym katalogu dało `unknown app (skipped)` i `not web (skipped)` nazwane w werdykcie i kod 2, zamiast `PASS`. Prawdziwej blokady ani configu nie ruszano.

**Audyt macierzy (każdy wiersz ma test, który przeszedł).**
- Sukces: `SmokeFlowTests.Hello_and_a_confirmed_stop_pass`, `BrowserHostTests.Smoke_passes_at_hello_and_closes_the_browser`, `SmokeModeTests.Passed_run_logs_an_info_report_and_shuts_down_with_0`.
- Spacja, spacja w środku, inne niepoprawne: `CliArgsTests.Smoke_with_app_id_outside_the_rule_is_invalid`, `StartDecisionTests.Bad_smoke_app_id_exits_invalid_without_touching_the_mutex`.
- Żywa instancja: `StartDecisionTests.Busy_instance_in_smoke_mode_exits_already_running`.
- Zły config: `SmokeModeTests.Invalid_config_reports_without_calling_the_host_factory`. Nieznana aplikacja i nie `web`: `SmokeModeTests.Rejected_app_reports_without_calling_the_host_factory`.
- Porażka startu: `SmokeFlowTests.Start_failure_stops_and_reports_the_error_code`, `BrowserHostTests.Smoke_on_a_profile_in_use_starts_nothing_and_kills_nothing`.
- Awaria przed `hello`: `SmokeFlowTests.Crash_before_hello_stops_and_keeps_the_window_step`, `First_reason_wins`. Brak `hello`: `SmokeFlowTests.Missing_hello_stops_and_reports_the_timeout`, `BrowserHostTests.Smoke_without_hello_closes_the_browser_at_the_deadline_that_events_do_not_extend`.
- Porażka stopu: `SmokeFlowTests.Failed_stop_after_hello_fails_the_run`, `Stop_timeout_after_hello_fails_the_run`, `BrowserHostTests.Smoke_without_a_stop_result_fails_at_the_stopping_timeout`.
- Obce wyniki: `SmokeFlowTests.Foreign_facts_change_nothing_while_starting`, `Foreign_and_late_facts_change_nothing_while_stopping`, `Everything_is_ignored_after_the_report`.

**Mutacje: 24 z 24 oblały testy, kod przywrócony.** Liczba to oblane testy na zestawie Smoke/CLI (145 testów).
- Reguła z `$`: 3. CLI bez reguły: 21. Host bez `PageHelloAccepted`: 2.
- Automat: porażka startu bez stopu: 22; obcy `cmdId` w `Stopping`: 2; obcy `appId` przy `hello`: 2; porażka stopu daje kod 0: 4; późniejszy powód nadpisuje pierwszy: 7; `PageSessionReady` jako `hello`: 1; `hello` bez potwierdzenia startu: 36; samo potwierdzenie startu: 6; bez `webdriver`: 4; bez `service`: 2; bez dolnej granicy stopu: 3.
- Runner: bez nowego terminu stopu: 3; zdarzenie odnawia termin: 3; brak `host.Stop`: 4 na przebiegu przerwanym przez zawieszony test (niespodzianka niżej), a po poprawce testu 10 na zestawie `BrowserHostTests` i `SmokeModeTests` (630 testów).
- `SmokeMode`: `shutdown` przed raportem: 9; porażka jako `info`: 5; `shutdown(0)`: 9; bez `Reject`: 2; wyjątek bez raportu: 2; `service` spoza `apps.json`: 2; termin stopu bez granicy: 1.
- Osobno na `BrowserHostTests` i prawdziwym hoście: `PageSessionReady` jako `hello` oblewa `Reconnect_to_the_same_document_without_hello_does_not_pass_the_run`, a `hello` bez potwierdzenia startu oblewa `Hello_before_the_navigate_answer_does_not_interrupt_the_start`.

**Decyzje w miejscach, których plan nie rozstrzygał.**
- Termin po przyjętym `hello` bez `CommandCompleted(1)` to `failure: startTimeout`, a nie `helloTimeout`: raport z krokiem `hello` i powodem „brak hello” mówiłby nieprawdę. Macierz tego stanu nie opisuje. Kod bez zmian (8).
- Kolejne `hello` w `Starting` jest oceniane tak samo, więc złe po dobrym też daje porażkę; krok `hello` liczy się raz.
- Przy `webdriverDetected` i `serviceMismatch` krok `hello` nie trafia do `steps`, jak przy innych porażkach przed `hello`.
- `Harness.PostedWithSessionReady` pomija `PageHelloAccepted` tak jak `Posted`, więc istniejące asercje na tej liście znaczą to samo co przed nowym faktem; wszystkie fakty daje nowe `PostedAll`.
- `Get-RunLines` liczy obce `start`, żeby ich `stop` nie kończył wycinka. Linie obcych procesów zostają w wycinku instancji głównej, więc kontrola „instancja nie uruchomiła aplikacji” jest ostrzejsza, a nie słabsza.

**Niespodzianka.** Mutacja `brak host.Stop` zawiesiła pierwszą wersję `Short_stopping_timeout_does_not_abandon_the_closing_browser` (pętla bez granicy). Test czeka teraz na `TaskCompletionSource` z limitem i po prostu oblewa.

**Ryzyka i luki.**
- `ConfigInvalid` i `Unexpected` nie były uruchomione w prawdziwym procesie: wymagałoby to zepsucia prawdziwego configu. Gałęzie wykonuje `SmokeModeTests` na seamach; samo podpięcie seamów w `CompositionRoot` sprawdzają ścieżki żywe (sukces i odrzucenie), a nie te dwie.
- `webdriverDetected`, `serviceMismatch`, `helloTimeout`, porażka stopu oraz prawdziwe `ProfileInUse`, `PortInUse` i `CdpUnavailable` nie zaszły na żywo. Sprawdzają je testy na prawdziwym hoście i fake'ach.
- Gałąź `limit` w `check-smoke.ps1` nie zaszła na żywo.
- `service` i `driverVersion` strona bierze z configu, więc `serviceMismatch` łapie głównie zły wstrzyknięty driver, a zaliczenie nie zależy jeszcze od logiki drivera (odrzucone w triage: należy do wpisu 23).
- Wyjątek po `host.Start` nie zamknąłby przeglądarki. Metody portu i automat nie rzucają, więc dziś ta ścieżka nie jest osiągalna.
- Odbiór na UM760 należy do użytkownika i całej epiki; ten wpis tego nie zastępuje.

**Poprawki po przeglądzie koordynatora (dowody `check-smoke.ps1` powyżej pochodzą sprzed nich).**
- `check-smoke.ps1`: `Get-LiveBlocker` także tuż przed żywym `--smoke`; jedna nazwa kroku (`unknown app`, `not web`) dla obu wyników w `steps.jsonl`; bez `$allowedWarnings`, więc każdy `warn` albo `error` w żywym przebiegu oblewa krok. To ostrzej niż „poza `appIconMissing`” w sekcji Verification: smoke woła `LoadConfig` bez kontroli ikon, a wpisy instancji głównej są poza wycinkiem.
- Testy: cel z `id` innym niż `service`, za inną aplikacją web (`SmokeModeTests`); dolna granica stopu na budżecie prawdziwego hosta (`BrowserHostTests`). AD-13 nazywa warunek zaliczenia.

**Weryfikacja orkiestratora po poprawkach przeglądu (UM760, `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-01).**
- `dotnet build MediaStation.slnx -c Release` -- kod 0, 0 ostrzeżeń, 0 błędów.
- `dotnet test MediaStation.slnx -c Release --no-build` -- kod 0, 2540 przechodzą, 0 pominiętych.
- `tools/check-smoke.ps1 -Publish` -- kod 0, `VERDICT PASS`, dowody `%LOCALAPPDATA%\MediaStation\logs\smoke-evidence-20261101-144400`, bez `foreground.lock`, po przebiegu 0 procesów MediaStation. Kryteria tego wpisu nie są wizualne, więc bez zrzutów ekranu. Sprzętu niedostępnego ten wpis nie potrzebuje.

## Plan Change Log

### 2026-11-01 — pętla przeglądu 1
- **Wyzwalacz:** znaleziska przeglądu: exit 0 nie dowodzi `hello` (`PageSessionReady` po reconnekcie, `webdriver:true`, obcy `service`); stop może przerwać `Page.navigate`; `stoppingTimeout` poniżej budżetu hosta porzuca przeglądarkę; gałęzie configu, odrzucenia i kodu wyjścia nie wykonują się w `dotnet test`.
- **Zmiana:** nowy fakt `PageHelloAccepted`; automat czeka na parę `hello` i `CommandCompleted(1)` i ocenia `webdriver` oraz `service`; dolna granica terminu stopu; sekwencja trybu w `SmokeMode` z seamami i testami; jawne ramię `CliMode.Run`; poprawione zdanie AD-13; poprawki `check-smoke.ps1` i testu.
- **Unikany zły stan:** zielony smoke na stronie bez `hello` albo z wykrywalnym `webdriver`; fałszywy `warn` przy szybkim `hello`; przeglądarka po końcu procesu; kod wyjścia niesprawdzany przez testy.
- **KEEP:** `AppIdRule` i jego użycie w config i CLI wraz z teorią zgodności; usunięcie `Unsupported` i `SmokeFailed = 8`; `SmokeRunner` z terminem na fazę; bez sondy i bez Orchestratora w trybie Smoke; zakres `SmokeFlowTests` i mutacje z Implementation Notes; kroki i bezpieczeństwo `check-smoke.ps1` (blokada, „nie dotyczy”, brak `action`). Poprzednia próba jest w `C:/Users/UYTKOW~1/AppData/Local/Temp/claude/C--Users-U-ytkownik-mediastation--bmad-loop-runs-20261030-192216-3b4d-worktrees-7-22/95ab61c9-fc26-4ae7-a19d-3c5f5979cead/scratchpad/attempt-1.patch`: wolno z niej przenieść skrypt, testy i kod tam, gdzie ten plan ich nie zmienia, ale każdy plik sprawdź względem tego planu. Implementation Notes poprzedniej próby zostają jako historia; dowody trzeba zebrać od nowa i dopisać.

## Review Triage Log

### 2026-11-01 — Review pass
- verdicts: 35 findings — high 0, medium 13, low 19, false 3, maybe-false 0
- findings:
  - `[medium]` `[patch]` Blind: `Get-RunLines` kończy wycinek na `stop` dowolnego procesu — potwierdzone w `check-smoke.ps1:115`, log nie ma pid; dodane do zadań planu, bo kod idzie od nowa.
  - `[low]` `[patch]` Blind: krok `skipped` nie wpływa na werdykt — potwierdzone; zadanie w planie.
  - `[low]` `[reject]` Blind: gałąź `limit` może ukryć prawdziwą porażkę — kod 2 to nie `PASS`, a `finally` sprząta; wiersz wymagany przez kontrakt, a ścieżka rzadka.
  - `[medium]` `[bad_plan]` Blind: przeglądarka może przeżyć proces przy małym `stoppingTimeout` — poprawny config 1-7 s kończy proces przed `KillTree`, wbrew regule Always; dodano `SmokeFlow.StopTimeout` z dolną granicą 10 s.
  - `[low]` `[reject]` Blind: stałe 60 s ignoruje `cdpConnectTimeout` — tylko config ≥ 60 s, a skutkiem jest mniej dokładny powód przy nadal niezerowym kodzie; poprawka to dodatkowy parametr.
  - `[low]` `[patch]` Blind: `_ => new Run()` jako domyślne ramię — potwierdzone; zadanie w planie.
  - `[medium]` `[bad_plan]` Blind: exit 0 nie dowodzi `hello` — potwierdzone w `Reconnect.cs:129` i `SmokeFlow`; dodano `PageHelloAccepted` i ocenę `webdriver` oraz `service`.
  - `[low]` `[patch]` Blind: zdanie AD-13 pomija kod 6 i zakres do `hello` — potwierdzone; zadanie w planie.
  - `[low]` `[reject]` Blind: proces może wisieć po OOM albo wyjątku `log.Write` — wymaga awarii logu albo OOM, a filtr OOM jest wzorcem projektu; poprawka to dodatkowy guard.
  - `[medium]` `[bad_plan]` Blind: brak pokrycia połączenia raportu z kodem wyjścia — to samo co luka Verification; dodano `SmokeMode` i `SmokeModeTests`.
  - `[low]` `[reject]` Blind: mało przebiegów na prawdziwym hoście — fakty hosta mają własne `BrowserHostTests`, a automat `SmokeFlowTests`; to dodatkowe testy bez wskazanego defektu.
  - `[low]` `[reject]` Blind: `finally` skryptu sprząta za mało — dotyczy tylko regresji w kroku 2, którą skrypt i tak zgłasza jako porażkę; rzadkie, poprawka to migawka procesów.
  - `[medium]` `[bad_plan]` Edge: `PageSessionReady` po reconnekcie liczone jako `hello` — jak wyżej; `PageHelloAccepted`.
  - `[medium]` `[bad_plan]` Edge: `stoppingTimeout` 1-7 s — jak wyżej; dolna granica.
  - `[low]` `[reject]` Edge: `cdpConnectTimeout` ≥ 60 s — jak wyżej.
  - `[medium]` `[bad_plan]` Edge: `hello` przed odpowiedzią `Page.navigate` — `BrowserHost.Cdp.cs` czeka na odpowiedź po commicie, a `hello` idzie ze skryptu nowego dokumentu, więc stop może ją anulować i dać `warn`; automat czeka teraz na parę.
  - `[medium]` `[patch]` Edge: `check-smoke.ps1:115` — jak wyżej.
  - `[low]` `[reject]` Edge: prefiks `profiles\netflix` pasuje do `netflix-2` — takiej aplikacji nie ma w configu UM760; rzadkie, poprawka to dodatkowa kontrola granicy.
  - `[low]` `[patch]` Edge: `Assert.Contains` na `Posted` może być niestabilny — `BeforePost` idzie przed `Enqueue` (`BrowserHostTests.Support.cs`); zadanie w planie.
  - `[low]` `[reject]` Edge: OOM omija raport — jak wyżej.
  - `[medium]` `[bad_plan]` Edge: `webdriver:true` albo obcy `service` przechodzą — jak wyżej; `webdriverDetected`, `serviceMismatch`.
  - `[low]` `[reject]` Edge: `processKillTimedOut` daje sukces stopu — wymaga korzenia żywego 5 s po `KillTree`, istniejące zachowanie hosta zostawia `warn`, a skrypt go wykrywa; poprawka zmienia kontrakt stopu.
  - `[low]` `[patch]` Edge: dokumentacja kodów 0 i 8 pomija kod 6 — jak wyżej.
  - `[low]` `[patch]` Edge: domyślne ramię `Run` — jak wyżej.
  - `[medium]` `[bad_plan]` Verification: gałąź złego configu nie jest wykonana przez test — przyjęte z lensa; `SmokeModeTests`.
  - `[medium]` `[bad_plan]` Verification: raport → kod wyjścia i odrzucenie przed hostem sprawdza tylko skrypt — przyjęte z lensa; `SmokeModeTests`.
  - `[low]` `[patch]` Verification (inne): domyślne ramię `Run` — jak wyżej.
  - `[medium]` `[patch]` Verification (inne): `Get-RunLines` — jak wyżej.
  - `[low]` `[reject]` Intent: zaliczenie nie zależy od logiki drivera — `service` i `driverVersion` idą z configu, ale ticket odsyła przebieg drivera do wpisu 23; poprawka należy do tamtego wpisu.
  - `[medium]` `[bad_plan]` Intent: werdykt w procesie słabszy niż w skrypcie — jak wyżej; `PageHelloAccepted`.
  - `[low]` `[patch]` Intent: AD-13 nie zgadza się z kodem 6 — jak wyżej.
  - `[false]` `[reject]` Intent: niejednoznaczność raportu rozstrzygnięta edycją AD-13 — wpis logu dociera do czytelnika, bo log to miejsce kontroli AD-13, a proces WPF nie ma konsoli; nic się nie gubi.
  - `[false]` `[reject]` Intent: kontrola żywej instancji może być „nie dotyczy” — dopuszcza to AGENTS.md, decyzję pokrywa `dotnet test`, a na UM760 krok przeszedł na żywo.
  - `[low]` `[patch]` Intent: exit 0 znaczy na razie mniej niż lista AD-13 — zdanie AD-13 dostaje zakres do `hello`.
  - `[false]` `[reject]` Intent: zmiany spoza ticketu — usunięcie `Unsupported` i kod 8 wynikają z zakończenia trybu bez implementacji i nie są sprzeczne z odłożeniem osobnych kodów; domyślne ramię ma osobny wiersz.
- routing: bad_plan istnieje, więc pozycje `patch` weszły do zadań planu, a kod idzie od nowa (pętla 1).

### 2026-11-01 — Review pass
- verdicts: 33 findings — high 0, medium 1, low 26, false 6, maybe-false 0
- findings:
  - `[false]` `[reject]` Blind: przebieg może przejść bez okna — `BrowserHost.StartCoreAsync` wysyła `AppWindowAttached` przed `ConnectCdpAsync`, a smoke nie sonduje, więc `hello` bez okna nie zachodzi na prawdziwym hoście.
  - `[low]` `[reject]` Blind: po nieudanym stopie nic się nie dzieje — wymaga zawieszonego stopu hosta przy terminie ≥ 10 s, raport ma kod 8 i `stopFailure`; ostatnie zabicie to nowa ścieżka.
  - `[low]` `[reject]` Blind: krok `stop` bez uruchomionej przeglądarki — brak kroku `window` i `failure` to pokazują; poprawka to nowe pole raportu.
  - `[low]` `[reject]` Blind: raport bez danych `hello` i czasu — ten sam przebieg ma `pageHello`; poprawka to nowe pola raportu bez wskazanego odbiorcy.
  - `[low]` `[patch]` Blind: AD-13 pomija warunki zaliczenia — zdanie AD-13 dostało `PageHelloAccepted`, `webdriver`, `service`, potwierdzony start i stop.
  - `[low]` `[patch]` Blind: budżety tylko w komentarzach — dodano `Smoke_stop_floor_outlasts_the_real_hosts_close_budget` na prawdziwym hoście.
  - `[low]` `[reject]` Blind: mało ścieżek awarii na prawdziwym hoście — carried: fakty hosta mają własne `BrowserHostTests`, a automat `SmokeFlowTests`.
  - `[low]` `[patch]` Blind: `Get-LiveBlocker` tylko raz — drugie wywołanie tuż przed żywym `--smoke`; gałąź sprawdzona na tymczasowej blokadzie, kod 2 bez przeglądarki.
  - `[low]` `[reject]` Blind: brak żywego kroku `PortInUse` — dodatkowy krok bez wskazanego defektu; ścieżkę pokrywają testy na prawdziwym hoście.
  - `[low]` `[reject]` Blind: `-RunSeconds` nie wynika z configu — na UM760 przebieg ma limit 105 s przy domyślnych 150 s; dotyczy `stoppingTimeout` > 90 s.
  - `[low]` `[patch]` Blind: różne nazwy kroku — `steps.jsonl` ma jedną nazwę, a `-RunLog` trzyma nazwy plików.
  - `[low]` `[patch]` Blind: martwy wyjątek `appIconMissing` — usunięty, więc każdy `warn` i `error` w żywym przebiegu oblewa krok.
  - `[low]` `[reject]` Blind: termin wyprzedza fakt z kolejki — tylko na granicy 60 s albo terminu stopu, a poprawka to dodatkowe opróżnianie kanału.
  - `[low]` `[patch]` Blind: brak spacji w tablicy `CoreMessageContractTests` — wprowadzone tym diffem; spacja przywrócona.
  - `[low]` `[reject]` Edge: `processKillTimedOut` daje sukces stopu — carried.
  - `[low]` `[reject]` Edge: OOM albo wyjątek logu omija `shutdown` — carried; kod przeniesiony do `SmokeMode`, zachowanie to samo.
  - `[low]` `[reject]` Edge: `cdpConnectTimeout` ≥ 60 s — carried.
  - `[low]` `[reject]` Edge: prefiks profilu `netflix-kids` — carried.
  - `[low]` `[reject]` Edge: gałąź `limit` przy innej porażce — carried: kod 2 to nie `PASS`, a wiersz wymaga kontrakt.
  - `[low]` `[patch]` Edge: blokada wzięta po pierwszej kontroli — jak wyżej, drugie `Get-LiveBlocker`.
  - `[low]` `[reject]` Edge: zły config maszyny daje `FAIL` — zgłoszenie złego configu jako porażki kontroli jest uczciwe; poprawka to dodatkowa gałąź.
  - `[medium]` `[patch]` Verification: fixture nie odróżnia `service` od `id` — przyjęte z lensa; dodano `Hello_is_compared_with_the_service_of_the_target_entry_not_its_id_or_another_app`, a mutacje `First` i `id` oblewają.
  - `[low]` `[patch]` Verification: dolna granica 10 s niesprawdzona wobec hosta — przyjęte z lensa; ten sam nowy test na prawdziwym hoście, a usunięcie granicy go oblewa.
  - `[low]` `[reject]` Verification (inne): gałąź `CompositionRoot` poza `dotnet test` — root nie wykonuje się w teście, a `check-smoke.ps1` przeszedł go na UM760 w tym przebiegu.
  - `[low]` `[reject]` Intent: zaliczenie nie zależy od logiki drivera — carried: należy do wpisu 23.
  - `[false]` `[reject]` Intent: raport rozstrzygnięty edycją AD-13 — carried.
  - `[false]` `[reject]` Intent: exit 0 znaczy mniej niż lista AD-13 — zdanie AD-13 mówi teraz wprost, że do wpisu 23 przebieg kończy się na `hello`.
  - `[low]` `[reject]` Intent: wiring w `CompositionRoot` tylko w skrypcie — jak wiersz Verification wyżej.
  - `[low]` `[reject]` Intent: ścieżki porażki tylko na seamach — zapisane w ryzykach; przebieg wymagałby zepsucia prawdziwego configu albo zajętego konta.
  - `[false]` `[reject]` Intent: dowody poza diffem — plan z dowodami wchodzi do commita tego wpisu.
  - `[false]` `[reject]` Intent: istnienie `appId` rozdzielone od reguły — F2 dotyczy reguły kebab-case, a `CliArgs` z założenia nie czyta `apps.json`.
  - `[false]` `[reject]` Intent: zmiany spoza ticketu — `PageHelloAccepted` i warunki zaliczenia wynikają z pętli 1, a test potwierdza, że Orchestrator ignoruje fakt we wszystkich stanach.
  - `[low]` `[reject]` Intent: macierz nadal nazywa `PageSessionReady` — poprawka to edycja planu tej budowy; kontrakt jest tylko do odczytu.
- routing: bez `intent_gap`, `bad_plan` i `defer`; pozycje `patch` naprawione i zweryfikowane.

## Design Notes

**`SmokeFlow` (Core, namespace `MediaStation.Core.Smoke`):**

```csharp
public sealed record SmokeReport(string AppId, ExitCode ExitCode, IReadOnlyList<string> Steps,
    string? Failure, ErrorCode? ErrorCode, string? StopFailure)
{
    public bool Passed => ExitCode == ExitCode.Ok;
    public IReadOnlyDictionary<string, object?> ToLogData(); // appId, passed, exitCode, steps, failure, errorCode, stopFailure
}
public sealed record SmokeFlowStep(StopApp? Stop, SmokeReport? Report);
public sealed class SmokeFlow(string appId, string service)
{
    public static readonly TimeSpan HelloTimeout = TimeSpan.FromSeconds(60);
    public static TimeSpan StopTimeout(int stoppingTimeoutSeconds);     // max z 10 s: host zamyka do 3 s + 5 s, a koniec procesu przerwałby KillTree
    public static SmokeReport? Reject(AppsConfig apps, string appId);   // unknownApp, notWebApp
    public static SmokeReport ConfigInvalid(string appId);              // kod ConfigInvalid
    public static SmokeReport Unexpected(string appId);                 // kod SmokeFailed
    public StartApp Begin();                                            // cmdId 1
    public SmokeFlowStep Handle(IOrchestratorMessage message);
    public SmokeFlowStep DeadlinePassed();
}
```

Fazy: `Starting` trwa do pary `PageHelloAccepted` i `CommandCompleted(1)`, w dowolnej kolejności, albo do pierwszej porażki; oba końce dają `StopApp` z `cmdId` 2. Bez czekania na `CommandCompleted(1)` stop przerywa `Page.navigate` i daje fałszywy `warn`. `PageSessionReady` jest w tej fazie ignorowane. `hello` z `webdriver: true` to `webdriverDetected`, a inny `service` niż we wpisie `apps.json` to `serviceMismatch`; oba są porażką jak inne. `Stopping`: `CommandCompleted(2)` kończy raportem z krokiem `stop`; `CommandFailed(2)` albo termin daje `stopFailure`. `Done`: wszystko ignorowane. `Steps` to nazwy w kolejności: `window`, `hello`, `stop`; wpis 23 dokłada kolejne. `errorCode` w logu to nazwa w camelCase.

**`SmokeRunner` (App):** kanał faktów, bo host woła `Post` z wątków tła; osobny `CancellationTokenSource(timeout, time)` na fazę, żeby zdarzenie nie przedłużało terminu:

```csharp
host.Start(flow.Begin());
using-owned deadline = new(SmokeFlow.HelloTimeout, time);
while (true) {
    SmokeFlowStep step;
    try { step = flow.Handle(await inbox.Reader.ReadAsync(deadline.Token)); }
    catch (OperationCanceledException) { step = flow.DeadlinePassed(); }
    if (step.Report is { } report) return report;
    if (step.Stop is { } stop) { deadline = new(stopTimeout, time); host.Stop(stop); }
}
```

**`SmokeMode` (App, bez WPF):** `RunAsync(ILog log, TimeProvider time, string appId, Func<ConfigResult> loadConfig, Func<LoadedConfig, Action<IOrchestratorMessage>, IAppHostPort> createHost, Action<int> shutdown)`. Kolejno: config (`null` daje `ConfigInvalid`), `Reject`, fabryka hosta, runner z `SmokeFlow.StopTimeout(settings.StoppingTimeout)`, jeden wpis `smokeReport` (`info` albo `error`, źródło `app`), `shutdown((int)report.ExitCode)`. Wyjątek przed raportem daje `smokeUnexpected` i `Unexpected`. `CompositionRoot` podaje tylko seamy, a `service` bierze się z wpisu `WebApp` po `Reject`.

Stała 60 s dla `hello` jest większa od domyślnych 15 s CDP i 20 s szukania okna oraz od 45 s z `check-browserhost-tracer.ps1`. Raport tylko w logu, bo proces WPF nie ma konsoli, a log to już miejsce kontroli (AD-13).

## Verification

**Commands:**
- `dotnet build MediaStation.slnx -c Release` -- expected: 0 ostrzeżeń i błędów, w tym BannedApiAnalyzers.
- `dotnet test MediaStation.slnx -c Release` -- expected: wszystkie testy przechodzą, w tym nowe `SmokeFlowTests` i `BrowserHostTests.Smoke`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-smoke.ps1 -Publish` -- expected: kod 0. Skrypt sprawdza na publikacji Release: `--smoke " "` i `"a b"` kod 2; aplikacja spoza `apps.json` i `moonlight-pc` (albo pominięte z powodem, gdy configu brak) kod 8 bez nowej przeglądarki; żywa instancja główna daje `--smoke netflix` kod 3, a instancja żyje dalej; po jej zamknięciu `--smoke netflix` kod 0 z `appLaunch`, `appWindowAttached`, `pageHello{service:netflix, webdriver:false}`, `smokeReport{passed:true}` i `stop{exitCode:0}` w logu przebiegu, a profil `netflix` po końcu nie ma procesu. Bez `warn`/`error` w żywym przebiegu poza `appIconMissing`.

**Manual checks (if no CLI):**
- Wynik `check-smoke.ps1` z maszyną, kodami i ścieżką dowodów trafia do `## Implementation Notes`. Przebieg `--smoke netflix` nie wysyła `action`, więc pozycje i historia konta zostają bez zmian (pamięć o sondach Netflixa).

## Auto Run Result

**Status:** built

**Zmiana.** `MediaStation.exe --smoke <appId>` uruchamia prawdziwy BrowserHost z driverem do `hello`, zamyka przeglądarkę, zapisuje jeden wpis `smokeReport` i kończy się kodem 0 albo różnym od 0. `appId` z CLI podlega tej samej regule kebab-case co `id` w configu. Przebieg Netflixa dokłada wpis 23, a osobne kody epic-deploy-resilience.

**Pliki.**
- `src/MediaStation.Core/Config/AppIdRule.cs`, `ConfigValidation.cs`, `Cli/CliArgs.cs` -- jedna reguła `appId`.
- `src/MediaStation.Core/Cli/StartDecision.cs`, `ExitCode.cs` -- decyzja `Smoke`, jawne ramiona trybów, `SmokeFailed = 8`, bez `Unsupported`.
- `src/MediaStation.Core/Smoke/SmokeFlow.cs` -- czysty automat i raport.
- `src/MediaStation.Core/Contracts/Messages.cs`, `MessageTypes.cs`, `src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs` -- fakt `PageHelloAccepted`.
- `src/MediaStation.App/Smoke/SmokeRunner.cs`, `SmokeMode.cs`, `CompositionRoot.cs` -- pętla, sekwencja trybu z seamami i podpięcie.
- `tests/MediaStation.Core.Tests/SmokeFlowTests.cs`, `SmokeModeTests.cs`, `BrowserHostTests.Smoke.cs` i poprawione testy CLI, decyzji, configu, kontraktów oraz Orchestratora.
- `tools/check-smoke.ps1` -- powtarzalna kontrola prawdziwego procesu.
- `architecture-mediastation.md`, AD-13 -- raport, kody i warunki zaliczenia.

**Przegląd.** Dwa przebiegi po cztery soczewki; pełne wiersze i powody odrzuceń są w `## Review Triage Log`.
- Przebieg 1, 35 znalezisk: pętla `bad_plan`, plan poprawiony, kod wyprowadzony od nowa.
- Przebieg 2, 33 znaleziska: 9 wierszy `patch` naprawionych (1 medium, 8 low), 18 odrzuconych jako low, 6 jako false. Odroczone: 0.

**Rekomendacja kolejnego przeglądu:** `false`. W tym przebiegu załatano 1 pozycję medium i 0 high.

**Weryfikacja.** UM760: build kod 0, `dotnet test` 2540 przechodzi, `check-smoke.ps1 -Publish` kod 0: kody 2, 8, 3 i 0 zgodnie z macierzą, dowody `smoke-evidence-20261101-144400`.

**Ryzyka.**
- W prawdziwym procesie nie zaszły `ConfigInvalid`, `Unexpected`, `webdriverDetected`, `serviceMismatch`, `helloTimeout`, porażka stopu ani prawdziwe `ProfileInUse`, `PortInUse` i `CdpUnavailable`; sprawdzają je testy na seamach i fake'ach.
- Zaliczenie nie zależy jeszcze od logiki drivera: to zakres wpisu 23.
- Zawieszony stop hosta albo `processKillTimedOut` może zostawić przeglądarkę na profilu. Pierwszy przypadek daje kod 8, drugi tylko wpis `warn`.
- OOM albo wyjątek zapisu logu przed `shutdown` zostawiłby proces bez okna z mutexem.
