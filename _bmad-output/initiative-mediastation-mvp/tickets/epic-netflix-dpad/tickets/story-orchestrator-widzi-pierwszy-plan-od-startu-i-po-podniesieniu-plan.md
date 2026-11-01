---
title: 'Orchestrator widzi pierwszy plan od startu i po podniesieniu shella'
type: 'bugfix'
ticket: '16'
created: '2026-11-01'
status: done
baseline_revision: '897718c957016dbc35bb2571884bb8eb51bf3345'
route: 'full'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter','edge-case-hunter','verification-gap','intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: ['oversized']
deferred:
  - summary: >-
      Fizyczny Alt+Tab z kafelka na shell i z powrotem nie ma wpisu, który `fp-acceptance` przeczyta przy przygotowaniu odbioru epiki.
    evidence: |-
      DW-61 ma `status: done`, a obowiązek stoi tylko w jego `resolution` ("Fizyczny Alt+Tab należy do odbioru epiki na UM760") i w Verification tego planu.
      `.agents/skills/fp-acceptance/references/prepare.md:15` czyta z ledgera wyłącznie otwarte wpisy, a `epic-netflix-dpad.md` nie ma pozycji o Alt+Tab.
      Poprawka to nota Deferred w epice albo nowy otwarty wpis ledgera; ta sesja nie pisze do pliku ticketu ani do istniejących wpisów ledgera.
    location: >-
      _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/epic-netflix-dpad.md
    severity: low
---

<intent-contract>

## Intent

**Problem:** Pauza przy przełączeniu z zewnątrz (R7, wpis 17) zależy od obserwacji foreground, a ta ma trzy dziury zmierzone na UM760. Raport startowy ginie w `postsTo?.Post` przed podłączeniem pętli (DW-60). Pierwsze podniesienie okna aktywowanego, gdy jego wątek był w tle, nie daje żadnego `EVENT_SYSTEM_FOREGROUND`, także niezależnemu hookowi (DW-61). Po każdym Alt+Tab ostatnim zdarzeniem jest `XamlExplorerHostIslandWindow` („Przełączanie zadań”, niewidoczne), choć `GetForegroundWindow` wskazuje już cel, więc Orchestrator ocenia `foreign` i nie przełącza niczego.

**Approach:** Pętla powstaje przed adapterami, a `OrchestratorStarted` wchodzi do kolejki w jej konstruktorze, więc raportu nie ma jak zgubić ani wyprzedzić. Obserwacja to zawsze prawdziwe okno z `GetForegroundWindow` w chwili callbacku, a wątek WindowManagera co 500 ms porównuje je z ostatnim raportem i zgłasza różnicę, co łapie cichą zmianę bez wyjątku nazywanego w planie.

## Boundaries & Constraints

**Always:** `Ran on UM760` z identyfikacją maszyny w Verification. Wyjątki adaptera łapane na granicy (AD-4), a padnięty raport nie zabija wątku WindowManagera. Cały Win32 w `Platform/Window`. Pętla Orchestratora nadal nie woła Win32 (AD-14). Żywa kontrola czeka na `foreground.lock` (AGENTS.md). Alt+Tab z narzędzia idzie przez `keybd_event`, a fizyczny Alt+Tab należy do odbioru epiki.

**Never:** Zmiany polityki `ForegroundChanged` w Core (settle, echo, `Decide`, `WouldSwitch`). Filtrowanie okien po klasie (`XamlExplorerHostIslandWindow`, `ForegroundStaging`), bo klasy zmieniają się z wersją Windows. Krok `pause` (wpis 17). Odrzucanie powtórzonych zdarzeń hooka: dedupe dotyczy tylko sondy. `MEDIASTATION_DEV_HARNESS` w nowej kontroli. Dotykanie `profiles\netflix`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Raport przed startem pętli | `ReportCurrent` postuje przez `loop.Post` przed `loop.Start()` | Po starcie najpierw `OrchestratorStarted` (pierwszy snapshot), potem wpis `foregroundChanged` | Bez utraty i bez wyjątku |
| Zdarzenie zgodne z foreground | hook: A, `current`: A | Jedno `ForegroundChanged(A)` | Brak |
| Zdarzenie spóźnione (przełącznik Alt+Tab) | hook: przełącznik, `current`: cel | `ForegroundChanged(cel)`, nie przełącznik | Brak |
| Foreground chwilowo pusty | hook: A, `current`: `(0, 0)` | `ForegroundChanged(A)` | Brak |
| Powtórzone zdarzenie hooka | dwa zdarzenia, ten sam `current` | Dwa komunikaty, jak dotąd | Brak |
| Cicha zmiana | sonda: `current` różny od ostatniego raportu | Jedno `ForegroundChanged(current)`; kolejna sonda nic | Brak |
| Sonda bez zmiany | `current` równy ostatniemu raportowi | Brak komunikatu | Brak |
| Sonda bez okna | `current` to `(0, 0)` (secure desktop, przejście) | Brak komunikatu, ostatni raport bez zmian | Brak |
| Raport startowy bez okna | `ReportCurrent`, `current` to `(0, 0)` | `ForegroundChanged(0, 0)`, jak dotąd (AD-15, `foreign`) | Brak |
| Sonda przed pierwszym raportem | brak raportu, `current`: A | Jedno `ForegroundChanged(A)` | Brak |
| Awaria odczytu albo `post` | `current` lub `post` rzuca | Wyjątek nie wychodzi z metody | Wpis `foregroundReportFailed`; ostatni raport bez zmian; `OutOfMemoryException` nie jest łapany |

</intent-contract>

## Code Map

- `src/MediaStation.App/CompositionRoot.cs:216-289` -- `StartRun`. `postsTo` jest przypisane w `:288`, a WindowManager startuje w `:269`. Pętla potrzebuje `router.Dispatch`, a router potrzebuje `windowManager`.
- `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs:62-73` -- `Start` wkłada `OrchestratorStarted` po starcie wątku.
- `src/MediaStation.App/Platform/Window/WinEventForegroundHook.cs` -- hook; `OnEvent` raportuje `hwnd` ze zdarzenia.
- `src/MediaStation.App/Platform/Window/Win32WindowManagerPort.cs:162-212` -- `Run`: pętla komunikatów. `WM_APP` budzi `Drain`. Wyjątek z `Run` kończy wątek, więc sonda nie może rzucać.
- `src/MediaStation.App/Platform/Window/Win32WindowApi.cs:94,:97` -- `GetForeground()` i statyczne `Describe(HWND)`; wspólna definicja obserwacji.
- `src/MediaStation.App/Platform/Window/IWindowApi.cs:19` -- `ForegroundWindow(long Hwnd, int Pid)`.
- `src/MediaStation.App/Platform/System/NativeMethods.txt` -- `SetTimer`, `KillTimer`, `WM_TIMER` są już wygenerowane.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Foreground.cs` -- polityka; tylko do odczytu.
- `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj:53-57` -- linkowanie plików App przez `Compile Include`; nowy plik wymaga wpisu. `Win32*` nie są linkowane.
- `tests/MediaStation.Core.Tests/OrchestratorLoopTests.cs` -- wzór `new OrchestratorLoop`, `CreateLoop`, `WaitFor`, `RecordingLog`.
- `tools/check-browserhost-action.ps1` -- wzór narzędzia (`Set-Front`, `Wait-ForegroundLock`, `Get-RunEntries`, dowody, kody 0/1/2) i miejsce nowego kroku; kafelek na porcie 9237.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md:474` -- kontrakt `ForegroundChanged` w AD-15.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-60, DW-61; wzór zamknięcia: DW-58 (`status: done <data>`, `resolution:`).

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs` -- przenieść `_queue.Add(new OrchestratorStarted())` do konstruktora i poprawić dokumentację -- Komunikat sprzed `Start` zostaje w kolejce i nie wyprzedza `OrchestratorStarted`.
- [x] `src/MediaStation.App/CompositionRoot.cs` -- zaraz po sprawdzeniu configu utworzyć `ManagedWindows` i pętlę z dispatchem `commands => router!.Dispatch(commands)`, ustawić `postsTo = loop`, a adapterom (`post` hostów, `TimerScheduler`, WindowManager, AudioRouter) dać `loop.Post`. `postsTo?.Post` zostaje tylko w `ShellBridge`, który powstaje przed configiem. `loop.Start()` nadal po `keyInjection.Start()`, a `router` jest przypisany przed nim -- Nie ma kolejności, w której adapter gubi komunikat.
- [x] `src/MediaStation.App/Platform/Window/ForegroundReporter.cs` (nowy) -- `internal sealed class ForegroundReporter(ILog log, Func<ForegroundWindow> current, Action<IOrchestratorMessage> post)` bez Win32, z metodami `ReportCurrent()`, `OnEvent(ForegroundWindow eventWindow)` i `Reconcile()` według macierzy; try/catch w każdej metodzie -- Logika obserwacji testowalna bez okien.
- [x] `src/MediaStation.App/Platform/Window/WinEventForegroundHook.cs` -- oddać decyzje do `ForegroundReporter` (`current` = `Win32WindowApi.Describe(PInvoke.GetForegroundWindow())`), `OnEvent` woła `reporter.OnEvent(Describe(hwnd))`, dodać `Reconcile()`; dokumentacja podaje powód: ostatnie zdarzenie Alt+Tab bywa nieaktualne, a pierwsze podniesienie bywa ciche -- Hook zostaje cienką warstwą Win32.
- [x] `src/MediaStation.App/Platform/Window/Win32WindowManagerPort.cs` -- po `ReportCurrent` `PInvoke.SetTimer(default, 0, 500, null)`; zerowy wynik loguje `foregroundReconcileTimerFailed` i wątek działa dalej. W pętli `WM_TIMER` z pustym `hwnd` woła `Reconcile()` i `continue`. `KillTimer` w `finally`, przed `Dispose` hooka -- Sonda na tym samym wątku co hook, więc stan raportu nie wymaga blokad. Stała `ReconcileIntervalMs` z komentarzem.
- [x] `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj`, `tests/MediaStation.Core.Tests/ForegroundReporterTests.cs` (nowy) -- link pliku i po jednym teście na każdy wiersz macierzy reportera, także awarię `current` i `post` -- Pokrycie macierzy.
- [x] `tests/MediaStation.Core.Tests/OrchestratorLoopTests.cs` -- `ForegroundChanged` sprzed `Start`, przez prawdziwego `ForegroundReporter` do `loop.Post`, jest obsłużone po pierwszym snapshocie: kolejność publikacji względem wpisu `foregroundChanged` przypięta jedną wspólną listą. Dispose bez `Start` nie rzuca -- Wiersz 1 macierzy.
- [x] `tests/MediaStation.Core.Tests/CompositionRootStartupOrderTests.cs` (nowy) -- strażnik źródła: znajduje `CompositionRoot.cs` przez katalog z `MediaStation.slnx`; `new OrchestratorLoop(` stoi przed `new Win32WindowManagerPort(`, jest `new Win32WindowManagerPort(log, loop.Post)`, a `postsTo?.Post` występuje dokładnie raz -- Composition root nie jest wykonywalny w teście, a kolejność ma być przypięta w `dotnet test`.
- [x] `tools/check-foreground-report.ps1` (nowy) -- powtarzalna kontrola opisana w Design Notes -- Dowód z `verify` ticketu.
- [x] `tools/check-browserhost-action.ps1` -- krok po powrocie na kafelek przed Home: `keybd_event` Alt+Tab, kafelek w `Foreground`, poprzednie okno to shell; oczekiwane `foregroundSwitch {owner: shell}`, `foreground>background`, `GetForegroundWindow` równe shellowi. Dalsze kroki przywracają stan wyjściowy (OK na kafelku); `.DESCRIPTION` opisuje krok. Czytać skrypt przed wstawieniem, bo kolejne Home musi nadal mieć aplikację na wierzchu -- Dowód całej ścieżki, od której zależy wpis 17.
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- w kontrakcie AD-15 dopisać `[DW-61, 2026-11-01]`: obserwacja to `GetForegroundWindow` w chwili callbacku (hwnd zdarzenia tylko przy pustym foreground), zdarzenie to sygnał, a nie treść, i sonda 500 ms na wątku WindowManagera zgłasza różnicę; po starcie haka raport trafia do kolejki pętli (DW-60) -- Spine zgodny z kodem.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-60 i DW-61: `status: done 2026-11-01` i `resolution:` z przyczyną i dowodami, jak DW-58 -- Zamknięcie ledgera.

**Acceptance Criteria:**
- Given zbudowana aplikacja na bieżącej maszynie, when startuje 5 razy z innym oknem na wierzchu, then każdy przebieg ma w logu `foregroundChanged` po starcie pętli, a `hwnd` odpowiada `GetForegroundWindow` z tej chwili.
- Given działająca aplikacja i okno pomocnicze, when każde podniesienie przez `SetForegroundWindow`, w tym pierwsze ciche podniesienie shella, then ostatni wpis `foregroundChanged` w ciągu 1,5 s ma `hwnd` równy `GetForegroundWindow`, a shell ma `owner: shell`.
- Given to samo, when Alt+Tab (`keybd_event`, przez prawdziwy przełącznik systemu), then ostatni wpis ma `hwnd` celu, nie przełącznika.
- Given kafelek `web` w `Foreground`, when Alt+Tab na shell, then log ma `foregroundSwitch {owner: shell}`, a kafelek przechodzi do `Background`.
- Given przebiegi powyżej, when kończy się aplikacja, then wyjście 0, brak `windowResultLost` i brak innych ostrzeżeń lub błędów poza `appIconMissing`.

## Implementation Notes

Wyniki sond na niezmienionym kodzie (ran on UM760, `MEDIASTATION`, `F7BSI`, `EliteMini Series`, build Release z `897718c`, 2026-11-01, `foreground.lock` nie istniał, `MediaStation-PauseMeasure` w stanie `Ready`). Sondy z niezależnym hookiem w drugim procesie, skrypty poza repo:

- **DW-60 potwierdzone:** start bez wpisu `foregroundChanged`.
- **DW-61, przyczyna nazwana:** pierwsze podniesienie shella i pierwsze podniesienie obu okien pomocniczych nie dało zdarzenia ani hookowi aplikacji, ani niezależnemu hookowi, a `GetForegroundWindow` wskazywał cel. Każde kolejne podniesienie dało zdarzenie w obu. Czyli system go nie emituje, a kod hooka niczego nie gubi. Wspólna cecha cichych przypadków: okno pokazane, gdy jego wątek był w tle, nigdy wcześniej nie miało foreground. Mechanizm wnioskowany z tego wzorca, wewnętrzne działanie win32k nie jest potwierdzone.
- **Alt+Tab, nowe:** w 6 z 6 przebiegów sekwencja to `ForegroundStaging`, `XamlExplorerHostIslandWindow`, `ForegroundStaging`, cel, `XamlExplorerHostIslandWindow`. W ostatnim zdarzeniu `GetForegroundWindow` wskazywał już cel. Długość trzymania Alt (80, 800, 1500 ms) nie ma znaczenia.

Ustalenia z budowy kontroli (ran on UM760, 2026-11-01):

- **Warunek ciszy jest węższy, niż sugerowały sondy.** Okno z `ShowWithoutActivation` przy pierwszym podniesieniu daje zdarzenie (świadek 1, przebieg `foreground-report-evidence-20261101-041943`). Ciche jest zwykłe `Form` pokazane, gdy pierwszy plan ma inny proces. Pasuje to do odczytu: okno aktywne w swojej kolejce, ale bez foreground, nie przechodzi już aktywacji przy podniesieniu. To wniosek ze wzorca, wnętrze win32k nie jest potwierdzone.
- **Shell startowany przez `Start-Process` z tego skryptu sam wygrywa foreground,** także z oknem innego procesu na wierzchu i bez ShellExecute. Dopiero start przez `Win32_Process.Create` (bez prawa do foreground od rodzica) zostawia shell w tle i odtwarza ciche pierwsze podniesienie shella.

## Plan Change Log

Odchylenia `tools/check-foreground-report.ps1` od Design Notes, wszystkie po to, żeby przebieg odtwarzał ciche podniesienie shella:

- Okno obce to `Form` w potomnym procesie PowerShell, a nie na wątku skryptu; drugie, nowe okno zostało `Form` na wątku skryptu z pompą.
- Wszystkie starty idą przez `Win32_Process.Create`, a nie `Start-Process`, przy którym shell sam wygrywa foreground, więc start nie sprawdzałby „innego okna na wierzchu”. Każdy start ma ocenę `Test-ForegroundStep` z właścicielem względem prawdziwego foreground (po przeglądzie).
- `Test-ForegroundStep` odrzuca też wpis innego okna po wpisie celu. Bez tego mutant hwnd zdarzenia przechodził na żywo, bo sonda poprawiała go po 500 ms.
- Świadek w ocenie liczy zdarzenia dla okna z końca kroku, bo Alt+Tab daje też zdarzenia przełącznika.
- Przebieg bez cichego podniesienia shella kończy się kodem 2 z powodem, bo kryterium nazywa właśnie ten przypadek, a sam cichy krok okna pomocniczego go nie dowodzi (po przeglądzie). Tak samo `check-browserhost-action` traktuje niedowiedziony stan.

Poza planem, z przeglądu: wpis `foregroundProbeDetected {hwnd, pid}` w `Reconcile`, ślad cichej zmiany w logu produktu, oraz harness `WindowManagerProbeHarnessTests` z prawdziwym `Win32WindowManagerPort`.

Poza planem, z przeglądu uzupełniającego: `tools/check-foreground-report.ps1` czyta `foregroundProbeDetected`. Krok cichy wymaga wpisu sondy dla swojego okna, a nowa czysta funkcja `Test-HookReported` oblewa przebieg, w którym każdy krok ze zdarzeniem świadka też potrzebował sondy. Alt+Tab ma teraz konkretny cel zamiast „dowolne inne okno”. Harness ma drugi test: pierwszy komunikat portu to raport startowy.

## Review Triage Log

### 2026-11-01 — Review pass
- verdicts: 35 findings — high 0, medium 6, low 28, false 1, maybe-false 0
- findings:
  - `[low]` `[reject]` Blind: `WindowCommandExecutor.ReportForegroundWindow` postuje z pominięciem `_lastReported`, więc możliwy duplikat albo brak raportu po powrocie z `(0, 0)` — prawdziwe w kodzie, ale duplikat tylko restartuje ustalenie, a `foreign` nic nie zmienia, więc pominięty powrót do tego samego okna też nie zmienia stanu. Wspólny stan to nowa powierzchnia na rzadki przypadek bez skutku.
  - `[low]` `[patch]` Blind: kontrola może przejść na cichym kroku okna pomocniczego bez cichego podniesienia shella — osobny licznik shella, a 0 daje kod 2.
  - `[medium]` `[patch]` Blind: krok 1 przez `Start-Process` nie testuje „innego okna na wierzchu”, bo shell wygrywa foreground — wszystkie starty przez `Win32_Process.Create` i ocena właściciela względem prawdziwego foreground; 5 z 5 startów nazywa teraz okno obce.
  - `[low]` `[patch]` Blind: „górna granica” 500 ms plus settle nie jest granicą, bo `WM_TIMER` czeka na kolejkę, a ocena bywa zablokowana — komentarz portu i AD-15 mówią teraz o wolnym wątku i braku blokady oceny.
  - `[medium]` `[patch]` Blind: nic nie przypina `router` przed `loop.Start()` po utracie ochrony kompilatora — nowy przypadek w `CompositionRootStartupOrderTests`. Pozostałe podpunkty (`postsTo!.Post`, porty inne niż WindowManager, dopasowanie w komentarzach) nie mają pokazanej ścieżki i zostają bez zmian.
  - `[low]` `[patch]` Blind: brak testu sondy po spóźnionym zdarzeniu — dodany test: `OnEvent(switcher)`, potem `Reconcile()` bez kolejnego komunikatu.
  - `[low]` `[patch]` Blind: log nie pokazuje źródła obserwacji, więc cichej zmiany nie widać przy odbiorze — wpis `foregroundProbeDetected {hwnd, pid}` w `Reconcile`, tylko przy różnicy. Bez pola źródła w kontrakcie.
  - `[low]` `[reject]` Blind: brak limitu logowania awarii sondy (2 błędy na s), brak ponowienia `SetTimer` — obecne delegaty nie rzucają w żadnej pokazanej ścieżce (`loop.Post` łapie zamknięcie kolejki), a bramka to nowy stan.
  - `[low]` `[reject]` Blind: gałąź `WM_TIMER` nie sprawdza id timera — wątek nie ma innego timera wątkowego, więc warunek pilnowałby stanu, którego nie pokazano.
  - `[low]` `[patch]` Blind: nieaktualne komentarze kontraktu — poprawione `Messages.cs`, `Win32WindowApi.cs`, `OrchestratorLoop.cs`. Podpunkt `CompositionRoot.cs:320` nie jest błędem: `OrchestratorStarted` nadal jest pierwszy, a kolejka żyje.
  - `[low]` `[reject]` Blind: krok Alt+Tab w `check-browserhost-action` daje kod 1 zamiast 2, gdy Alt+Tab trafi w trzecie okno — `Restore-Foreground` podnosi kafelek nad shell, więc poprzednim oknem jest shell; porażka jest głośna i ma powód w logu, a rozróżnienie to dodatkowa gałąź.
  - `[low]` `[reject]` Blind: `foreground.lock` sprawdzany raz przed przebiegiem — ten sam wzorzec we wszystkich narzędziach, przebieg trwa około 35 s, a kolizja daje głośną porażkę, nie fałszywy PASS.
  - `[low]` `[patch]` Blind: kruchy plik uchwytu okna obcego — plik usuwany przed startem, czekanie na wartość większą od 0. Podpunkt apostrofu w ścieżce: zob. wiersz Edge poniżej.
  - `[low]` `[reject]` Edge: `_lastReported` bez raportów `ReportForeground` — ten sam wniosek co pierwszy wiersz Blind.
  - `[low]` `[reject]` Edge: trwała awaria sondy daje dwa błędy na sekundę — ten sam wniosek co wiersz Blind o limicie.
  - `[low]` `[reject]` Edge: brak pliku `mediastation-*.jsonl` przy pierwszym odczycie — na czystym profilu narzędzie dostaje wyjątek z powodem; ten sam kod we wszystkich `check-*`, a maszyny mają log.
  - `[low]` `[reject]` Edge: zmiana pliku dziennego w trakcie przebiegu — okno 35 s o północy UTC, porażka jest głośna, a poprawka to czytanie wielu plików.
  - `[low]` `[patch]` Edge: pusty albo stary plik uchwytu — ta sama poprawka co wiersz Blind.
  - `[low]` `[reject]` Edge: apostrof w ścieżce dowodów psuje skrypt potomny — profil tej maszyny go nie ma, a skutek to głośna porażka.
  - `[low]` `[reject]` Edge: względne `-MediaStation` — wartość domyślna jest bezwzględna, a parametr podaje autor przebiegu.
  - `[low]` `[reject]` Edge: blokada pobrana po starcie przebiegu — ten sam wniosek co wiersz Blind o `foreground.lock`.
  - `[low]` `[reject]` Edge: Ctrl+C między Alt w dół i w górę — narzędzie idzie bez nadzoru, a ten sam wzorzec mają istniejące kontrole.
  - `[low]` `[reject]` Edge: spóźnione zdarzenie przy pustym foreground daje wpis po celu i fałszywą porażkę — nie wystąpiło w żadnym przebiegu; byłaby to widoczna porażka, a znacznik fallbacku to nowa powierzchnia.
  - `[low]` `[reject]` Edge: awaria startu świadka lub okien daje kod 1 zamiast 2 — komunikat podaje powód, a skutek to tylko inny kod.
  - `[medium]` `[patch]` Verification: żaden test z `dotnet test` nie przechodzi przez `SetTimer` i gałąź `WM_TIMER` — `WindowManagerProbeHarnessTests` z prawdziwym portem; mutant bez gałęzi oblewa go, a po przywróceniu 16 z 16.
  - `[medium]` `[patch]` Verification: nic nie przypina `router = new CommandRouter(` przed `loop.Start()` — ta sama poprawka co wiersz Blind.
  - `[low]` `[reject]` Verification (Other): `_lastReported` bez `ReportForeground` — ten sam wniosek co pierwszy wiersz Blind.
  - `[low]` `[reject]` Intent: kolejność startu w `dotnet test` to test pętli i strażnik tekstu — composition root nie jest wykonywalny w teście; zachowanie składu pokazują start w tle i sonda na niezmienionym kodzie (brak wpisu przed zmianą, wpis okna obcego po niej).
  - `[medium]` `[patch]` Intent: raport startowy w żywej kontroli nie był odróżnialny, a starty mogły nie mieć obcego okna na wierzchu — ta sama poprawka co wiersz Blind o kroku 1.
  - `[low]` `[patch]` Intent: wpisy hooka a wpisy sondy są nieodróżnialne — ta sama poprawka co `foregroundProbeDetected`.
  - `[low]` `[reject]` Intent: brak porównania po własnym podniesieniu WindowManagera przy Home — to echo, które Core i tak traktuje jako no-op, a ticket mówi o `SetForegroundWindow` i Alt+Tab; ścieżkę Home pokrywają `check-browserhost-action` i e2e.
  - `[low]` `[reject]` Intent: cicha zmiana A→B→A w jednym okresie sondy nie ma wpisu i nazwanego powodu, a mechanizm ciszy jest wnioskowany — obie zmiany musiałyby być ciche, a wtedy stan końcowy jest niezmieniony; powód i jego granice są nazwane w Implementation Notes i ryzykach Auto Run Result.
  - `[medium]` `[patch]` Intent: wiązanie haka i timera tylko w żywych skryptach — ta sama poprawka co harness. Podpunkt `_lastReported`: zob. pierwszy wiersz Blind.
  - `[low]` `[reject]` Intent: brak pełnej asercji Alt+Tab na aplikację w `Background` — ticket nazywa shell; gałąź `Decide` ma testy Core, a fizyczny przebieg należy do odbioru epiki.
  - `[false]` `[reject]` Intent: sonda wykracza poza ticket — R16 żąda dotarcia zmiany do Orchestratora, a „albo” ticketu dopuszcza powód, nie zakazuje wpisu; poza tym cichego podniesienia nie da się obsłużyć bez odczytu.

### 2026-11-01 — Review pass
- verdicts: 35 findings — high 0, medium 2, low 31, false 2, maybe-false 0
- findings:
  - `[low]` `[patch]` Blind: Alt+Tab z `-Expected 0` sprawdza tylko zmianę foreground, więc przełącznik na wierzchu albo trzecie okno przechodzą — krok ma teraz cel, drugie z dwóch okien na wierzchu; rozminięcie to kod 2.
  - `[low]` `[reject]` Blind: `$lateSteps` nie wpływa na werdykt — bez późnego zdarzenia dziura na tej maszynie nie występuje, a kryterium (ostatni wpis to cel) i tak jest oceniane; liczba jest w podsumowaniu, a bramka to nowa gałąź na przypadek, którego nie zaobserwowano.
  - `[low]` `[reject]` Blind: żaden start nie musi skończyć się oknem obcym na wierzchu — 6 z 6 startów miało okno obce w obu przebiegach końcowych, a każdy start zapisuje foreground i właściciela; licznik i bramka to nowa gałąź na stan bez przykładu.
  - `[low]` `[patch]` Blind: krok cichy opiera się tylko na liczniku świadka — `Silent` wymaga teraz wpisu `foregroundProbeDetected` dla okna kroku; ta sama poprawka co wiersz Verification o martwym haku.
  - `[low]` `[patch]` Blind: `Remove-Item Env:\MEDIASTATION_DEV_HARNESS` i `__COMPAT_LAYER` nic nie zmieniają w aplikacji — sprawdzone sondą: proces z `Win32_Process.Create` nie widzi środowiska skryptu. Linie usunięte; `.DESCRIPTION` mówi, że harness pilnuje porażka na `devHarnessEnabled`.
  - `[low]` `[defer]` Blind: DW-61 ma `done`, a fizyczny Alt+Tab nie trafi do planu odbioru, bo `prepare.md` czyta tylko otwarte wpisy, a epika go nie wymienia — poprawka wymaga pliku epiki albo nowego wpisu ledgera, poza zapisem tej sesji; pozycja w `deferred`.
  - `[low]` `[patch]` Blind: AD-15 opisuje sondę jako bezwarunkową i nie nazywa jej wpisów — dopisane `foregroundProbeDetected{ hwnd, pid }` i stan bez timera (`foregroundReconcileTimerFailed`, sam hook).
  - `[low]` `[patch]` Blind: „ostatni raport” w komentarzach i AD-15 sugeruje, że obejmuje odpowiedź na `ReportForeground` — poprawione `Messages.cs`, `ForegroundReporter.cs`, `WinEventForegroundHook.cs` i AD-15. Stan pozostaje rozdzielony, jak w poprzednim przeglądzie.
  - `[low]` `[reject]` Blind: brak testu powrotu po przełączniku przy pustym foreground — `Probe_after_an_event_fallback_compares_with_the_event_window` i `Silent_change_is_reported_once_by_the_probe` razem pokrywają tę gałąź, a nowy test nie dodaje przypadku w kodzie.
  - `[low]` `[reject]` Blind: `foregroundProbeDetected` bez `previousHwnd` — poprzedni wpis `foregroundChanged` jest w tym samym logu; to wygoda czytania za cenę nowego pola kontraktu.
  - `[low]` `[reject]` Blind: `foregroundReconcileTimerFailed` bez kodu Win32 — `SetTimer` nie zawiódł w żadnym przebiegu, a porażka jest głośna w każdej kontroli.
  - `[false]` `[reject]` Blind: `The_loop_exists_before_the_window_manager_starts_reporting` nic nie chroni — test jest redundantny, ale nie daje złego wyniku ani nazwanej szkody, a plan go wymaga.
  - `[low]` `[patch]` Blind: harness kończy na wpisie sondy, który powstaje przed `post` — wymaga teraz dwóch `foregroundReportFailed`: po raporcie startowym i po raporcie sondy.
  - `[low]` `[reject]` Blind: gałąź porażki startu nie zapisuje rekordu `start` — problem ma tekst w wyjściu i w rekordzie `summary`, a brak dotyczy tylko odczytu foreground przy regresji.
  - `[low]` `[patch]` Blind: osobny test `windowResultLost` jest martwy, bo wpis ma poziom Warn (`OrchestratorLoop.cs:271`) i łapie go `Stop-App` dla każdego przebiegu — linia usunięta.
  - `[low]` `[reject]` Edge: odpowiedź `ReportForeground` omija `_lastReported`, więc sonda ją powtarza — carried: kod bez zmian, duplikat tylko restartuje ustalenie.
  - `[low]` `[patch]` Edge: pusty foreground w kroku Alt+Tab daje kod 1 zamiast 2 — ta sama poprawka co wiersz Blind o `-Expected 0`.
  - `[low]` `[reject]` Edge: pusty foreground w `Assert-StartupReport` daje porażkę zamiast kodu 2 — nie wystąpiło; wymaga secure desktopu w czasie przebiegu, a porażka jest głośna i ma powód.
  - `[low]` `[patch]` Edge: Alt+Tab kończący się przełącznikiem na wierzchu przechodzi — ta sama poprawka co wiersz Blind o `-Expected 0`.
  - `[low]` `[reject]` Edge: brak pliku `mediastation-*.jsonl` przy pierwszym odczycie — carried: ten sam kod we wszystkich `check-*`, a maszyny mają log.
  - `[low]` `[reject]` Edge: zmiana pliku dziennego w trakcie przebiegu — carried: okno 35 s o północy UTC, porażka jest głośna.
  - `[low]` `[reject]` Edge: foreground opróżniony po sprawdzeniu `Assert.Skip` w harnessie — wymaga blokady sesji w oknie kilku sekund, a skutek to widoczna porażka testu, nie fałszywy PASS.
  - `[low]` `[reject]` Edge (claim): raport X, cicho Y, odpowiedź Y, cichy powrót do X w jednym okresie sondy — wymaga dwóch cichych zmian w 500 ms, a kolejne podniesienie okna daje zdarzenie (kroki `raise 3-5`, świadek 1), więc powrót do X nie jest cichy.
  - `[medium]` `[patch]` Verification: raport startowy portu nie jest sprawdzony, bo sonda zastępuje go bez śladu — nowy test `First_message_of_the_port_is_the_startup_report_and_not_the_probe`; mutant bez `ReportCurrent` oblewa go po 550 ms.
  - `[medium]` `[patch]` Verification: martwa ścieżka zdarzeń haka jest ukryta przez sondę — `Test-HookReported` z tabelą w `-SelfTest`; mutant bez `OnEvent` przechodzi wszystkie 12 kroków, a przebieg daje kod 1 (7 z 7 kroków ze zdarzeniem wymagało sondy; zdrowy kod: 0 z 7).
  - `[low]` `[reject]` Intent: ciche podniesienie nie dochodzi do decyzji w żywej kontroli, bo nie ma kafelka — obserwacja to ten sam `ForegroundChanged` co z haka, a `Decide` ma testy Core; kryterium wymaga wpisu i `owner: shell`, oba sprawdzone.
  - `[low]` `[reject]` Intent: warunek Alt+Tab nie jest wymagany do PASS — ten sam wniosek co wiersz Blind o `$lateSteps`.
  - `[low]` `[patch]` Intent: harness portu jest wąski — pomyślny `post` i przeżycie wątku po padniętym raporcie sprawdzają teraz testy harnessu, a drogę haka `Test-HookReported`. Okresu 500 ms nie przypina żaden test, bo granicą jest czas przebiegu, nie stała.
  - `[low]` `[patch]` Intent: `Messages.cs` mówi, że Orchestrator nie zmienia stanu przy `ForegroundChanged`, wbrew AD-15 — komentarz poprawiony.
  - `[low]` `[reject]` Intent: Alt+Tab na aplikację w `Background` nie jest sprawdzany — carried: ticket nazywa shell, gałąź ma testy Core, a fizyczny przebieg należy do odbioru.
  - `[low]` `[reject]` Intent: `_lastReported` obejmuje tylko raporty reportera — carried: ten sam wniosek co wiersz Edge o `ReportForeground`.
  - `[low]` `[reject]` Intent: kolejność składu ma w `dotnet test` tylko strażnika tekstu — carried: composition root nie jest wykonywalny w teście.
  - `[low]` `[reject]` Intent: `ShellBridge` zostaje leniwy — problem dotyczy raportów, a nie intentów; `StartRun` jest synchroniczny, więc nie pokazano ścieżki intentu przed `postsTo = loop`, a wyjątek przypina test.
  - `[low]` `[reject]` Intent: padnięty `post` daje parę wpisów na każdy tick — carried: obecne delegaty nie rzucają w żadnej pokazanej ścieżce.
  - `[false]` `[reject]` Intent: zapis UM760 jest poza diffem, a `Auto Run Result` zniknął z kopii roboczej — plan wyłączono z diffu celowo, zapis maszyny jest w Verification, a sekcję wyników pisze ten przebieg.

## Design Notes

**Dlaczego sonda, a nie sam powód w planie.** Ticket dopuszcza nazwany powód, ale cichy przypadek to dokładnie „po podniesieniu shella”, a cisza dotyczy też okna przeglądarki, które nigdy nie miało foreground (kompensacja po Home w `Starting`). Odczyt `GetForegroundWindow` jest tani, a sonda przy okazji zastępuje hook, gdy jego rejestracja się nie uda. Górna granica opóźnienia cichej zmiany to 500 ms plus `foregroundSettleMs`.

**Dlaczego `current`, a nie hwnd zdarzenia.** W ostatnim zdarzeniu Alt+Tab `current` jest poprawny, a `hwnd` nie. Fallback na `hwnd` tylko przy `(0, 0)`, bo foreground bywa pusty przy zmianie aktywacji, a zdarzenia po nim może już nie być.

**`tools/check-foreground-report.ps1`.** Windows PowerShell, bez elewacji, bez zmian w `config`, port CDP niepotrzebny (bez kafelka). `-MediaStation` domyślnie publikacja, a gdy jej nie ma, `bin\Release\net10.0-windows\MediaStation.exe`. Parametry `-Starts` (5), `-Raises` (5), `-AltTabs` (4), `-EvidenceDir`, `-SelfTest`. Działające MediaStation lub zajęty `foreground.lock`: najpierw czekanie jak w `check-browserhost-action`, potem kod 2.
1. **Starty:** N startów `Start-Process` przy obcym oknie na wierzchu, wpis `foregroundChanged` w 5 s, zamknięcie `CloseMainWindow`, kod wyjścia 0.
2. **Podniesienia:** jedna instancja, świadek (`SetWinEventHook` na własnym wątku z pompą, w `Add-Type`), okno `Form` na wątku z pompą, także drugie, nowe okno, żeby powtórzyć ciche pierwsze podniesienie. Krok: `Set-Front` z tapnięciem Alt jak w `check-browserhost-action`, 1,5 s, porównanie `GetForegroundWindow` z ostatnim wpisem w oknie kroku oraz liczba zdarzeń świadka. Brak przejścia foreground to kod 2, nie porażka kodu.
3. **Alt+Tab:** Alt, Tab, puszczenie, Alt puszczony, ta sama ocena; każde okno musi faktycznie zmienić foreground.

Ocena kroku to czysta funkcja `Test-ForegroundStep`, a `-SelfTest` sprawdza ją na danych z tabeli wyżej (zgodny, spóźniony przełącznik, brak wpisu, cichy ze świadkiem 0) bez okien. Ostrzeżenia i błędy przebiegu poza `appIconMissing` są porażką. `measurements.jsonl` i zrzut ekranu trafiają do `logs\foreground-report-evidence-<ts>`. Kody 0 = PASS, 1 = FAIL, 2 = nie dało się uruchomić. Podsumowanie podaje liczbę cichych kroków (świadek 0, a wpis jest).

## Verification

Przed pierwszym uruchomieniem: `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"`; wynik w planie.

**Commands:**
- `dotnet build MediaStation.slnx -c Release` -- expected: exit 0, 0 ostrzeżeń.
- `dotnet test MediaStation.slnx -c Release` -- expected: exit 0; istniejące skipy bez zmian.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-foreground-report.ps1 -SelfTest` -- expected: exit 0.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` -- expected: exit 0, publikacja dla kontroli.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-foreground-report.ps1` -- expected: exit 0, co najmniej jeden cichy krok ze świadkiem 0 i wpisem.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-action.ps1` -- expected: exit 0, z nowym krokiem Alt+Tab.

**Manual checks (if no CLI):**
- Mutanty: (1) `OrchestratorStarted` z powrotem w `Start` wywraca test kolejności w `OrchestratorLoopTests`; (2) `OnEvent` raportujący hwnd zdarzenia zamiast `current` wywraca test spóźnionego zdarzenia i przebieg `check-foreground-report`; (3) wyłączona sonda (`Reconcile` bez odczytu) wywraca przebieg `check-foreground-report` na cichym kroku. Każdy plik przywrócony, wyniki w planie.
- Zrzuty i `measurements.jsonl` obejrzane; ścieżki w planie. Fizyczny Alt+Tab: nie dotyczy tutaj, bo przebieg jest bez nadzoru; należy do odbioru epiki na UM760 i do handoffu.

**Wyniki (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-01, świeża publikacja z końcowego kodu).** `foreground.lock` nie istniał przed żywymi kontrolami, a `MediaStation-PauseMeasure` było w stanie `Ready`. Ścieżki dowodów względem `%LOCALAPPDATA%\MediaStation\logs`.

| Polecenie | Wynik |
|---|---|
| `dotnet build MediaStation.slnx -c Release` | kod 0, 0 ostrzeżeń, 0 błędów |
| `dotnet test MediaStation.slnx -c Release --no-build` | kod 0; 2132 przechodzi, 0 pominiętych |
| `tools/check-foreground-report.ps1 -SelfTest` | kod 0, 9 przypadków |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0 |
| `tools/check-foreground-report.ps1` | kod 0, PASS; `foreground-report-evidence-20261101-043052`: 5 startów, 5 podniesień, 4 Alt+Tab; 2 ciche kroki (shell i nowe okno, świadek 0, wpis jest, shell ma `owner: shell`); 4 kroki z późnym zdarzeniem `XamlExplorerHostIslandWindow` i wpisem celu; wszystkie wyjścia z kodem 0, `problems` puste |
| `tools/check-browserhost-action.ps1` | kod 0, PASS; `browserhost-action-evidence-20261101-043126`: `foregroundSwitch {owner: shell}`, foreground>background, `GetForegroundWindow` równe shellowi |
| `tools/check-browserhost-e2e.ps1` (poza listą planu, regresja po zmianie kolejności startu) | kod 0, 5 faz, 11 pass, 0 fail, 0 skipped; `browserhost-e2e-20261101-043156` |

**Mutanty (każdy plik przywrócony, potem pełny build i testy jak wyżej).** Żywe przebiegi z `-Starts 1`.

| Mutant | `dotnet test` | `check-foreground-report` |
|---|---|---|
| `OrchestratorStarted` z powrotem w `Start` | oblewa tylko `Foreground_report_posted_before_start_is_handled_after_the_first_snapshot` | nie dotyczy (plan wymaga testu) |
| `OnEvent` raportuje hwnd zdarzenia | oblewa `Late_event_reports_the_foreground_and_not_the_task_switcher` | kod 1, 4 Alt+Tab: wpis przełącznika po wpisie celu; `foreground-report-evidence-20261101-042746` |
| `Reconcile` bez raportu różnicy | oblewa 6 testów sondy (po wyłączeniu warunku, nie odczytu) | kod 1, oba ciche podniesienia bez wpisu; `foreground-report-evidence-20261101-042902` |

**Obejrzane.** `after-alt-tab.png`: okno obce na wierzchu nad shellem z kafelkami, zgodnie z ostatnim krokiem (`alt-tab 4`). `measurements.jsonl`: sekwencja świadka w Alt+Tab to `ForegroundStaging`, `XamlExplorerHostIslandWindow`, `ForegroundStaging`, cel, `XamlExplorerHostIslandWindow`, jak w sondach, a wpisy aplikacji kończą się dwa razy celem.

**Do odbioru epiki na UM760:** fizyczny Alt+Tab z kafelka na shell i z powrotem.

**Po przeglądzie.** Tabele wyżej pochodzą sprzed poprawek z przeglądu. Mutant z wyłączoną gałęzią `WM_TIMER` wywraca `WindowManagerProbeHarnessTests` (3 s bez `foregroundProbeDetected`, 1 z 16 testów `MediaStation.App.Tests`), a po przywróceniu przechodzi 16 z 16.

**Weryfikacja końcowa koordynatora (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-01, świeża publikacja z końcowego kodu).** `foreground.lock` nie istniał, `MediaStation-PauseMeasure` w stanie `Ready`. Ścieżki względem `%LOCALAPPDATA%\MediaStation\logs`.

| Polecenie | Wynik |
|---|---|
| `dotnet build MediaStation.slnx -c Release` | kod 0, 0 ostrzeżeń, 0 błędów |
| `dotnet test MediaStation.slnx -c Release --no-build` | kod 0; 2137 przechodzi, 0 pominiętych |
| `tools/check-foreground-report.ps1 -SelfTest` | kod 0, 9 przypadków |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0 |
| `tools/check-foreground-report.ps1` | kod 0, PASS; `foreground-report-evidence-20261101-045315`: 5 startów i start kroku 2, każdy z jednym wpisem nazywającym okno obce; 5 podniesień, 2 ciche (w tym 1 shell, świadek 0, wpis jest); 4 Alt+Tab z późnym zdarzeniem przełącznika i wpisami celu |
| `tools/check-browserhost-action.ps1` | kod 0, PASS; `browserhost-action-evidence-20261101-045350`: Alt+Tab z kafelka daje foreground równy shellowi i `foregroundSwitch {owner: shell}` |
| `tools/check-browserhost-e2e.ps1` (regresja kolejności startu) | kod 0, 5 faz, 11 pass, 0 fail, 0 skipped; `browserhost-e2e-20261101-045412` |

Obejrzane: `foreground-report-evidence-20261101-045315\after-alt-tab.png`, okno obce nad shellem z kafelkami, zgodnie z krokiem `alt-tab 4`. Dziennik `mediastation-2026-11-01.jsonl` ma 11 wpisów `foregroundProbeDetected` z żywych przebiegów na końcowym kodzie. Audyt macierzy: każdy wiersz ma test w `ForegroundReporterTests` albo `OrchestratorLoopTests`, a wszystkie przeszły w powyższym przebiegu. Ścieżka `Assert.Skip` w `WindowManagerProbeHarnessTests` nie została wykonana, bo okno na wierzchu zawsze było.

**Przegląd uzupełniający (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-01, świeża publikacja z końcowego kodu).** `foreground.lock` nie istniał, `MediaStation-PauseMeasure` w stanie `Ready`. Ścieżki względem `%LOCALAPPDATA%\MediaStation\logs`.

| Polecenie | Wynik |
|---|---|
| `dotnet build MediaStation.slnx -c Release` | kod 0, 0 ostrzeżeń, 0 błędów |
| `dotnet test MediaStation.slnx -c Release --no-build` | kod 0; 2138 przechodzi, 0 pominiętych |
| `tools/check-foreground-report.ps1 -SelfTest` | kod 0, 14 przypadków |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0 |
| `tools/check-foreground-report.ps1` | kod 0, PASS; `foreground-report-evidence-20261101-052003`: 5 startów i start kroku 2, każdy z wpisem nazywającym okno obce; 5 podniesień, 2 ciche (w tym 1 shell, świadek 0, wpis sondy jest); 4 Alt+Tab, każdy na zadany cel, z późnym zdarzeniem przełącznika; 7 kroków ze zdarzeniem świadka, z tego 0 przez sondę; `problems` puste |
| `tools/check-browserhost-action.ps1` | kod 0, PASS; `browserhost-action-evidence-20261101-052038`: Alt+Tab z kafelka daje foreground równy shellowi, a kafelek schodzi do `Background` |
| `tools/check-browserhost-e2e.ps1` (regresja) | kod 0, 5 faz, 11 pass, 0 fail, 0 skipped; `browserhost-e2e-20261101-052100` |

**Mutanty tego przeglądu (każdy plik przywrócony, potem pełny build i testy jak wyżej).**

| Mutant | Wynik |
|---|---|
| `Run` bez `foregroundHook.ReportCurrent()` | `dotnet test` oblewa tylko `First_message_of_the_port_is_the_startup_report_and_not_the_probe`; drugi test harnessu przechodzi, co pokazuje, że wcześniej ten mutant był niewidoczny |
| `OnEvent` haka bez wywołania `_reporter.OnEvent` | `check-foreground-report -Starts 1`: kod 1, `foreground-report-evidence-20261101-051827`; wszystkie 12 kroków przechodzi, a porażkę daje tylko `Test-HookReported` (7 z 7 kroków ze zdarzeniem wymagało sondy) |

Mutantów z tabeli wyżej nie powtarzano: `ForegroundReporter.cs` zmienił się tu tylko w komentarzu, a `Test-ForegroundStep` tylko w warunku `Silent`.

Obejrzane: `foreground-report-evidence-20261101-052003\after-alt-tab.png`, okno obce nad shellem z kafelkami, zgodnie z krokiem `alt-tab 4`. Sonda środowiska (`Win32_Process.Create` z `MEDIASTATION_WMI_ENV_PROBE` ustawionym w procesie wołającym): proces potomny nie widzi zmiennej.

## Auto Run Result

Status: built

**Podsumowanie.** Orchestrator dostaje foreground od startu, po cichym podniesieniu i po Alt+Tab. Raportu startowego nie da się zgubić, bo pętla powstaje przed adapterami, a `OrchestratorStarted` wchodzi do kolejki w jej konstruktorze (DW-60). Obserwacja to `GetForegroundWindow` w chwili callbacku, a sonda co 500 ms na wątku WindowManagera zgłasza różnicę (DW-61). Po drodze wyszedł błąd, którego ticket nie nazywał: po każdym Alt+Tab ostatnie zdarzenie wskazywało przełącznik zadań, więc Orchestrator oceniał `foreign` i nie przełączał niczego. Polityka Core jest bez zmian. Ten przebieg to przegląd uzupełniający: domknął dziurę w dowodach, bo sonda maskowała zarówno martwy hook, jak i brak raportu startowego.

**Zmienione pliki.**
- `src/MediaStation.App/CompositionRoot.cs` -- pętla przed adapterami, `loop.Post` dla adapterów.
- `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs` -- `OrchestratorStarted` w konstruktorze; komentarz wpisu.
- `src/MediaStation.App/Platform/Window/ForegroundReporter.cs` -- logika obserwacji bez Win32, wpis `foregroundProbeDetected`; w tym przebiegu komentarz o zakresie „ostatniego raportu”.
- `src/MediaStation.App/Platform/Window/WinEventForegroundHook.cs` -- cienka warstwa nad reporterem; w tym przebiegu komentarz.
- `src/MediaStation.App/Platform/Window/Win32WindowManagerPort.cs` -- timer sondy i gałąź `WM_TIMER`.
- `src/MediaStation.App/Platform/Window/Win32WindowApi.cs` -- komentarz.
- `src/MediaStation.Core/Contracts/Messages.cs` -- komentarz kontraktu `ForegroundChanged`; w tym przebiegu usunięte nieaktualne „nie zmienia stanu”.
- `tests/MediaStation.Core.Tests/ForegroundReporterTests.cs`, `CompositionRootStartupOrderTests.cs`, `OrchestratorLoopTests.cs`, `MediaStation.Core.Tests.csproj` -- testy macierzy, strażnik kolejności, kolejność raportu względem pętli.
- `tests/MediaStation.App.Tests/WindowManagerProbeHarnessTests.cs`, `MediaStation.App.Tests.csproj`, `NativeMethods.txt` -- harness prawdziwego portu; w tym przebiegu test raportu startowego i przeżycia wątku po padniętym raporcie.
- `tools/check-foreground-report.ps1` -- powtarzalna kontrola; w tym przebiegu `Test-HookReported`, wpis sondy w ocenie cichego kroku, konkretny cel Alt+Tab, usunięty martwy kod.
- `tools/check-browserhost-action.ps1` -- krok Alt+Tab z kafelka na shell.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- kontrakt AD-15; w tym przebiegu wpisy sondy, stan bez timera i zakres „ostatniego raportu”.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-60 i DW-61 zamknięte w pierwszym przebiegu; ten przebieg ich nie zmieniał.

**Przegląd.** 35 uwag z czterech soczewek: 13 wierszy poprawionych (8 pozycji po grupowaniu), 1 odroczony, 21 odrzuconych.

Poprawione:
- Średnie (2): raport startowy portu niesprawdzony; martwy hook ukryty przez sondę.
- Niskie (6): cel Alt+Tab; martwe usuwanie zmiennych środowiska; martwy test `windowResultLost`; AD-15 bez wpisów sondy i stanu bez timera; zakres „ostatniego raportu”; nieaktualny komentarz w `Messages.cs`.

Odroczone (1): fizyczny Alt+Tab nie ma wpisu czytanego przez `fp-acceptance`, zob. `deferred` we frontmatter.

Odrzucone (21), z powodem z Review Triage Log:
- `$lateSteps` poza werdyktem, dwa wiersze: bez późnego zdarzenia dziura tu nie występuje, a kryterium i tak jest oceniane.
- Start bez okna obcego: 6 z 6 startów je miało, a każdy start zapisuje foreground.
- Test powrotu po przełączniku: dwa istniejące testy pokrywają tę gałąź.
- `previousHwnd` we wpisie sondy: poprzedni wpis jest w tym samym logu.
- Kod Win32 przy `foregroundReconcileTimerFailed`: `SetTimer` nie zawiódł w żadnym przebiegu, a porażka jest głośna.
- Redundantny test kolejności (`false`): brak szkody, a plan go wymaga.
- Brak rekordu `start` przy porażce: problem jest w wyjściu i w `summary`.
- `ReportForeground` omija `_lastReported`, dwa wiersze (carried): duplikat tylko restartuje ustalenie.
- Pusty foreground w `Assert-StartupReport`: nie wystąpiło, a porażka jest głośna.
- Brak pliku logu (carried): ten sam kod we wszystkich `check-*`.
- Zmiana pliku dziennego (carried): okno 35 s o północy UTC, porażka jest głośna.
- Foreground opróżniony w harnessie: widoczna porażka testu, nie fałszywy PASS.
- Cichy powrót do X w jednym okresie sondy: powrót do znanego okna daje zdarzenie.
- Ciche podniesienie bez decyzji w żywej kontroli: ten sam komunikat co z haka, `Decide` ma testy Core.
- Alt+Tab na aplikację w `Background` (carried): ticket nazywa shell, reszta należy do odbioru.
- Strażnik tekstu dla kolejności składu (carried): composition root nie jest wykonywalny w teście.
- `ShellBridge` leniwy: problem dotyczy raportów, a ścieżki intentu nie pokazano.
- Para wpisów na tick przy padniętym `post` (carried): obecne delegaty nie rzucają.
- Zapis UM760 poza diffem (`false`): plan wyłączono z diffu celowo, a zapis jest w Verification.

**Rekomendacja kolejnego przeglądu: nie.** To przebieg uzupełniający, a poprawione pozycje to 0 wysokich, 2 średnie, 6 niskich, więc praca jest zbieżna.

**Weryfikacja.** Tabele „Przegląd uzupełniający” wyżej; wszystkie polecenia z kodem 0, a oba nowe mutanty są wykrywane.

**Ryzyka.**
- Fizyczny Alt+Tab nie był wykonany: przebieg idzie bez nadzoru, więc użyto `keybd_event` przez prawdziwy przełącznik systemu. Należy do odbioru epiki na UM760, razem z Alt+Tab na aplikację w `Background`. Plan odbioru sam tego nie znajdzie, stąd pozycja w `deferred`.
- Alt+Tab z aplikacji na shell naprawdę przełącza teraz stan: aplikacja schodzi do `Background`, jest wyciszana i minimalizowana. To zamierzone przez AD-5, ale użytkownik zobaczy to po raz pierwszy przy odbiorze. Pauzę na tej ścieżce dokłada wpis 17.
- `Test-HookReported` wykrywa tylko hook martwy dla wszystkich kroków. Częściowa utrata zdarzeń nadal wygląda jak zdrowy przebieg z opóźnieniem do 500 ms.
- Przebieg bez późnego zdarzenia Alt+Tab, np. na innej wersji Windows, daje PASS z liczbą 0 w podsumowaniu.
- Mechanizm ciszy pierwszego podniesienia jest wnioskowany ze wzorca, wnętrze win32k nie jest potwierdzone. Sonda od tego wyjaśnienia nie zależy.
- `ReportForeground` omija reporter, więc sonda może czasem powtórzyć obserwację; skutkiem jest tylko restart ustalenia i wpis `foregroundProbeDetected` niebędący cichą zmianą.
- Kontrole sprawdzają `foreground.lock` tylko przed przebiegiem, jak pozostałe narzędzia.

