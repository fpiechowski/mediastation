# Przegląd zgodności z rzeczywistością: retro epic-daily-use D1 i epic-netflix-player R2 (AD-7, AD-9, AD-13, AD-15, AD-17, DW-40, DW-356, DW-392, DW-397, DW-401)

Data: 2026-11-30. Recenzent: niezależny (soczewka „reality check”). Maszyna: UM760 (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`, Windows 11 Pro 10.0.26300).

Zakres: niezatwierdzony `git diff` plików `architecture-mediastation.md` i `deferred-work.md`. Numery linii dotyczą kopii roboczej.

- `architecture-mediastation.md`: L265 (AD-7, `ringRecovered`), L532 (AD-9, „Zmiana ekranu”), L672 (AD-13, „Hotfix drivera”), L780–L786 (AD-15, „Zmiana ekranu”), L827 (AD-17, „Prevents”), L830–L834 („Pobranie wyprzedza sprawdzenie”), L840 („Start poza jobem zadania”), L847–L855 („Łańcuch czekających supervisorów”), L859 („Odczyt”), L1026 (tabela Deferred).
- `deferred-work.md`: L421 (DW-40), L3931 (DW-356), L4289 i L4295 (DW-392), L4343 (DW-397), L4376–L4383 (DW-401).

Sprawdzone w kodzie: `SupervisorRun.cs`, `ProbationFile.cs`, `RollbackPolicy.cs`, `VersionCleanup.cs`, `SupervisorHandoffPlatform.cs`, `NewSupervisorProcess.cs`, `SuperviseMode.cs`, `VersionFolderStore.cs`, `Updater.cs`, `DisplayChangeReporter.cs`, `DisplayLayout.cs`, `Win32DisplayLayoutReader.cs`, `SystemEventsDisplayChangeSource.cs`, `WindowOskPort.cs`, `OskWindow.xaml.cs`, `ShellWindow.xaml`, `CompositionRoot.cs`, `web/page/runtime/runtime.ts`, `screen.ts`, `focus.ts`, `web/page/drivers/netflix/driver.ts`, `tools/install.ps1`, `tools/check-supervise.ps1`, `tools/check-update.ps1`, `tools/MediaStation.Checks.psm1`, `tools/fixtures/check-supervise.fixture.jsonl`.

Dowód pomiaru: wiersz Q2 w `tickets/epic-daily-use/epic-daily-use-um760-acceptance.md` (L295 i L312).

Uruchomione: tylko odczyt plików, `git diff` i polecenie identyfikacji maszyny. Bez aplikacji, Edge, testów i kontroli `tools/check-*` (kontrole na żywo są wyłączone).

Źródła w sieci: zadziałały (WebSearch, WebFetch). Lista na końcu.

Skala: **potwierdzone** (kod albo źródło mówi to wprost), **częściowo** (źródło mówi mniej niż tekst), **niepotwierdzone** (brak dowodu), **sprzeczne** (kod albo źródło mówi inaczej).

## Werdykt

Nazwy wpisów logu, pola, klasy, metody i stałe w zmienionym tekście istnieją w kodzie tak, jak tekst je podaje. Zdania o Updaterze, o pliku próby, o `ringRecovered` i o porcie OSK zgadzają się z kodem. Wynik Q2 jest zapisany wiernie.

Ustaleń krytycznych nie ma. Jest jedno wysokie, trzy średnie i dziewięć niskich.

- **Wysokie (H1):** zdanie, że poza jobem (start ręczny, kontrole) breakaway nie ma skutku, jest sprzeczne z kodem kontroli. Kontrole startują supervisora z zadania testowego, więc są w jobie Task Scheduler. Co więcej, kontrole `check-supervise.ps1` i `check-update.ps1` nie znają drogi 14.2. Prawdopodobnie dają czerwony werdykt przy następnym biegu G2 i G3 (wniosek z kodu, nie uruchomione).
- **Średnie:** (M1) rola czekającego supervisora jest zapisana jako fakt, a opiera się na niesprawdzonej przesłance DW-356; (M2) `shellDpi` nie pokaże zmiany skali, bo App jest `SYSTEM_AWARE`; (M3) to, że wyłączenie TV daje zdarzenie i że daje ich kilka, nie jest zmierzone.

Decyzja D1 (łańcuch zostaje bez zmiany kodu) jest bezpieczna przy obu odpowiedziach na przesłankę. Poprawki to zmiany tekstu i jeden nowy wpis DW dla kontroli.

## A. Twierdzenia potwierdzone

| Twierdzenie (linia) | Wynik | Dowód |
| --- | --- | --- |
| AD-7: fakt raz na każde udane odzyskanie w obsłudze `action` albo w tiku runtime; inny moment nie daje faktu; `during` `action` albo `tick` (L265) | potwierdzone | `runtime.ts` L80–L84 (`during`, `bridge.send('ringRecovered')`), L169–L174 (`during = 'action'` wokół `driver.onAction`), L261–L266 (`during = 'tick'` wokół tiku); `focus.ts` L103, L250 (`onRecovered` po każdym udanym `recoverOnce`, także w `move`) |
| AD-13: pole `repeat` (13.6) i fakt `ringRecovered` (13.13) przychodzą tylko z wydaniem Core (L672) | potwierdzone | rekord `ringRecovered` jest w `src/MediaStation.Core/Contracts/PageMessages.cs` L636; `runtime.ts` rzuca wyjątek, gdy `action` nie ma `repeat` (`typeof repeat !== 'boolean'`), więc bundle z `master` nad starszym Core odrzuca każdą `action`. To dodatkowy powód zdania |
| AD-9: pozycja w kolejce FIFO portu; tylko otwarte i używalne pokazanie; `info oskRepositioned {showId}` (`src: osk`); wyjątek kończy tylko tę pozycję i kolejka go loguje (L532) | potwierdzone | `WindowOskPort.cs` L99 (`Src = "osk"`), L279 (`DisplayChanged` → `Enqueue`), L416–L425 (`IsUnusable`, `Reposition`, `oskRepositioned`), L366–L388 (`Drain`, `oskCommandFailed`) |
| AD-9: przeliczenie na monitorze shella i w jego skali (`Reposition`) (L532) | potwierdzone | `OskWindow.xaml.cs` L107–L141 (`ReadShellMonitor`, `OskPlacement.OnMonitor`). Uwaga: `Reposition` ustawia też `Panel.Height` i region narożników (`RoundCorners`), a nie tylko położenie i rozmiar. To ten sam kształt okna, więc bez ustalenia |
| AD-15: kolejność: najpierw pozycja portu OSK, potem odczyt w wątku UI shella i jeden wpis `info displayChanged` (`src: window`) (L781) | potwierdzone | `DisplayChangeReporter.cs` L18, L55–L80, L106. `CompositionRoot.cs` L446 i L471: oba idą przez `app.Dispatcher.BeginInvoke`, port z `Normal`, odczyt z `Background`, więc przeliczenie OSK biegnie przed odczytem. Tekst może to dopisać |
| AD-15: tylko obserwacja; okno przeglądarki zostaje przy `--kiosk` (L782) | potwierdzone | `DisplayChangeReporter.cs` nie woła WindowManagera ani Orchestratora; `CompositionRoot.cs` L463–L465 |
| AD-15: pola `monitor`, `shell`, `foreground` (`hwnd`, `pid`, prostokąt, bez tytułu i ścieżki), `shellCovers`, `foregroundCovers`; `left`, `top`, `width`, `height` w pikselach fizycznych; `false` bez jednego z prostokątów; `null` dla części bez odczytu; `error` z nazwą typu wyjątku (L783) | potwierdzone | `DisplayLayout.cs` L9–L15, L31–L42, L48–L79; `Win32DisplayLayoutReader.cs` L20 (`PerMonitorDpiScope`), L29–L39 (`Safe`), L48 (`MonitorFromWindow`, `MONITOR_DEFAULTTONEAREST`), L60 (`rcMonitor`), L93 (`GetAncestor`, `GA_ROOT`); `DisplayChangeReporter.cs` L100–L104 |
| AD-15: `warn displayChangeKeyboardFailed {error}`, `warn displayChangeReportFailed {error}`, `error displayChangeSourceFailed` (L785) | potwierdzone | `DisplayChangeReporter.cs` L68, L78, L110, L114–L115; `CompositionRoot.cs` L480 (`src: app`, L43) |
| AD-17: `updateCheckSkipped {reason: busy}`, `updateCheckCancelled {reason: download}`, `updateCheckDropped {version, reason: download \| disposed}`, anulowane zapytanie bez wpisu porażki, `CommandFailed{ UpdateDownloadFailed }` z `busy` (L830–L834) | potwierdzone (z wyjątkiem L4 niżej) | `Updater.cs` L85–L117, L119–L181, L261–L270 (`cancelled` bez `updateCheckFailed`), L284–L289, L606–L621 |
| AD-17: `CREATE_BREAKAWAY_FROM_JOB` = `0x01000000`; poza jobem flaga nie ma skutku; w jobie job musi mieć `JOB_OBJECT_LIMIT_BREAKAWAY_OK` (L840) | potwierdzone | `NewSupervisorProcess.cs` L34; Microsoft Learn, „Process Creation Flags” |
| AD-17: odmowa to `ERROR_ACCESS_DENIED` = 5, jeden zwykły start, `warn superviseBreakawayRefused {win32Error}` (L840) | potwierdzone (pomiar i kod) | `NewSupervisorProcess.cs` L40, `SupervisorHandoffPlatform.cs` L88–L100, `SupervisorRun.cs` L1022–L1025; Q2: `win32Error: 5`. Microsoft nie dokumentuje kodu błędu wprost. Raporty Mozilli (2017) i Chromium (2015) też widziały „Access is denied” |
| AD-17: „Microsoft nie dokumentuje, czy job instancji zadania pozwala na breakaway” (L840) | potwierdzone | brak takiego zdania w dokumentacji Task Scheduler i Job Objects. Raport Mozilli: Task Scheduler na Windows 10 nie ustawia `JOB_OBJECT_LIMIT_BREAKAWAY_OK`, a na Windows 7 ustawiał. Warto dopisać to źródło (L7) |
| AD-17, Pomiar Q2: `superviseBreakawayRefused {win32Error: 5}`, `superviseHandoff {breakaway: false}`, `superviseHandoffWaiting`, adopcja (`appAdopted`, `appWindowAttached` z `adopted=true`), 2 supervisory po 5 min, supervisor z zadania jest rodzicem nowego (L848) | potwierdzone | `epic-daily-use-um760-acceptance.md` L312. Nazwy wpisów są w kodzie: `BrowserHost.Probe.cs` L130 (`appAdopted`), L279, L421, L431 i `ProcessAppHost.cs` L436 (`adopted`). Uwaga: Q2 startował handoff przez `--apply-version` (droga autora), a nie przez Updater (patrz L6) |
| AD-17: czekający kończy czekanie tylko z końcem następcy i kończy się jego kodem; błąd czekania to `error superviseHandoffWaitFailed {supervisorPid}` i kod 1 (L849) | potwierdzone | `SupervisorRun.cs` L963–L980; `SuperviseMode.cs` L49–L51 (`CancellationToken.None`), L59 (`app.Shutdown(code)`). DW-397 B10 opisuje to samo |
| AD-17: korzeń kończy się kodem ostatniego supervisora (`LastTaskResult`) (L849) | częściowo | łańcuch kodów wynika z kodu. To, że `LastTaskResult` to kod wyjścia procesu akcji, wynika z dokumentacji Task Scheduler (`LastTaskResult`: wynik ostatniego biegu zadania). Przy końcu sesji proces zabija Windows, więc wtedy kod jest inny. Tekst mówi o zwykłym końcu, więc bez ustalenia |
| AD-17: sprzątanie pomija katalog z żywym exe (L850) | potwierdzone | `VersionCleanup.cs` L59–L76 (`processRunning`, `processPathUnknown`); `VersionFolderStore.cs` L50–L77 |
| AD-17: zadanie bez limitu czasu, trigger przy logowaniu, jedna instancja (L840, L851) | potwierdzone | `tools/install.ps1` L156–L160: `-AtLogOn`, `-LogonType Interactive`, `-ExecutionTimeLimit ([TimeSpan]::Zero)`, `-MultipleInstances IgnoreNew` |
| AD-17, Odczyt: `info superviseProbationResumed {version, rollbackTo, failedStarts}`, gdy okres próbny jest z pliku, a nie z poprawnej flagi (L859) | potwierdzone | `ProbationFile.cs` L117–L131 (`Resumed: true` tylko bez poprawnej flagi), `SupervisorRun.cs` L542–L548. Licznik w wpisie to `policy.FailedStarts`, przycięty do 0–3 (`RollbackPolicy.cs` L59). Plik zawsze ma wartość w tym zakresie, gdy pisze go kod, więc bez ustalenia |
| DW-401: `location` (`EndAfterSwitchAsync`, `StartSupervisor`) i zadanie testowe `MediaStation-Check-*` (L4378, L4381) | potwierdzone | `SupervisorRun.cs` L963; `SupervisorHandoffPlatform.cs` L88; reguła kontroli w AD-17 L898 |
| Wiersz Deferred (L1026) i DW-392, DW-397, DW-356, DW-40 (L421, L3931, L4295, L4343) | potwierdzone | spójne z AD-17 L847–L855 i AD-15 L780–L786 |

## B. Ustalenia

### H1. Kontrole nie są „poza jobem” i nie znają drogi 14.2 (wysoka, **sprzeczne**)

- **Twierdzenie (L853):** „Breakaway zostaje pierwszą próbą: na UM760 kosztuje jedno odrzucone `CreateProcess`, a poza jobem (start ręczny, kontrole) nie ma skutku.”
- **Dowód przeciw:**
  - `check-supervise.ps1` bieg H startuje supervisora przez zadanie testowe: `Start-TestTask -TaskName $taskName` (L2505; także L1968, L2038, L2080), a `Start-TestTask` to `Start-ScheduledTask` (`MediaStation.Checks.psm1` L1587–L1593). Reguła AD-17 L898 każe kontrolom używać zadania `MediaStation-Check-<unikat>`. Supervisor kontroli jest więc w jobie Task Scheduler, jak produkt. Po odmowie stary supervisor kontroli czeka na nowego.
  - `Split-SupervisorRuns` (`check-supervise.ps1` L202–L238) dzieli wspólny dzienny log (`LogFileName.cs` L6–L10) na biegi według kolejności wpisów, a nie według `pid`. Komentarz (L206–L208) zakłada, że stary pisze `superviseHandoff` i `stop` kilka milisekund po starcie nowego, czyli przed wpisem `start` nowego.
  - Od 14.2 stary pisze `superviseHandoff` dopiero po dowodzie życia (`SupervisorRun.cs` L925–L955 → `SwitchAsync` → `ObserveAsync` L1071–L1102). Nowy tworzy event gotowości po swoim wpisie `start`. Wpis `superviseHandoff` trafia więc do biegu nowego supervisora. Po odmowie breakaway `stop` starego przychodzi dopiero z końcem nowego.
  - `Get-HandoffOldRunProblems` (L759–L799) żąda w biegu starego dokładnie jednego `superviseHandoff` i jego `stop` z kodem 0. Bieg H da więc problem „0 superviseHandoff entries, expected 1” i brak `stop`. Ta sama kolejność dotyczy biegu X (handoff i rollback) przy każdej gałęzi breakaway.
  - `check-update.ps1` ma ten sam podział (L244: „Shaped like Split-SupervisorRuns”) i te same oczekiwania (L284, L324–L331).
  - W `tools/` nie ma słów `superviseHandoffWaiting` ani `superviseBreakawayRefused`. Fikstura `check-supervise.fixture.jsonl` ma starą kolejność (L218 `superviseHandoff` przed L220 `start` nowego), więc `-SelfTest` zostaje zielony.
  - Plan 14.2 (`bug-handoff-zawsze-zostawia-zywego-supervisora-dw-356-dw-357-plan.md` L81, L172, D4) zakładał, że nowe pole i nowe wpisy nie łamią biegu H. Nie wziął pod uwagę zmiany kolejności ani czekania. Bramki G1–G3 w odbiorze nie biegły (wiersze L243–L245 puste).
  - Status: wniosek z odczytu kodu. Nie uruchomione, bo kontrole na żywo są wyłączone.
- **Poprawka:**
  1. L853: zamień „a poza jobem (start ręczny, kontrole) nie ma skutku” na „a poza jobem nie ma skutku. Kontrole startują supervisora z zadania testowego (`MediaStation-Check-*`), więc też idą drogą odmowy”.
  2. Nowy wpis DW (właściciel: kontrole AD-17, przed następnym biegiem G2 i G3): `Split-SupervisorRuns` i podział w `check-update.ps1` przypisują wpisy `src: supervise` według `supervisorPid` albo czasu dowodu życia, a nie według kolejności; bieg H i X przyjmują `superviseBreakawayRefused` i `superviseHandoffWaiting` oraz stary bieg bez `stop`, dopóki żyje nowy; fikstury dostają kolejność z 14.2 i obie gałęzie breakaway.
  3. Lead powinien wiedzieć o tym przed następnym odbiorem, który ma G2 i G3.

### M1. Rola czekającego jest zapisana jako fakt, a zależy od niesprawdzonej przesłanki (średnia, **niepotwierdzone**)

- **Twierdzenie (L849):** „czekający supervisor trzyma job instancji zadania przy życiu. W tym jobie są nowy supervisor, jego dziecko i żywe aplikacje”. To samo w DW-392 (L4295: „czekający supervisor trzyma job, więc żywe aplikacje przeżywają handoff”) i w DW-401 (L4381: „to trzyma żywe aplikacje przy handoffie”).
- **Dowód:**
  - Q2 pokazuje tylko jedną gałąź: stary czeka i aplikacje żyją. Nie ma próby kontrolnej, w której stary się kończy. Q2 nie odróżnia więc „aplikacje żyją, bo stary czeka” od „aplikacje żyją zawsze”.
  - L854 („Niesprawdzone”) sam mówi, że przesłanka DW-356 jest niesprawdzona. L849 i DW-392 piszą jednak skutek tej przesłanki jako fakt.
  - Microsoft Learn („Job Objects”): job bez `JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE` nie kończy procesów przy zamknięciu ostatniego uchwytu. Procesy kończy tylko `TerminateJobObject` albo ta flaga. Nie znalazłem źródła, które mówi, że Task Scheduler robi jedno z nich po końcu procesu akcji. Raporty z forów (np. Server Fault, pytanie 47389) mówią raczej, że nawet zatrzymanie zadania zostawia procesy potomne przy życiu. To źródła stare i nieoficjalne, więc tylko wskazówka.
  - Jeśli przesłanka jest fałszywa, czekanie nic nie chroni, a łańcuch to sam koszt. Decyzja D1 jest bezpieczna przy obu odpowiedziach, więc waga to tekst i plan pomiaru, a nie zachowanie.
  - To, że Edge i Moonlight są w jobie zadania, też nie jest zmierzone. Wynika z reguły domyślnej `CreateProcess` (Microsoft Learn, „Job Objects”), chyba że Edge sam startuje proces poza jobem.
- **Poprawka:**
  1. L849: „Gdy przesłanka DW-356 jest prawdziwa, czekający supervisor chroni job instancji zadania, a w nim nowego supervisora, jego dziecko i żywe aplikacje. Gdy jest fałszywa, czekanie nic nie chroni (DW-401).” Tak samo w DW-392 (L4295) i w `reason` DW-401 (L4381).
  2. DW-401, krok 1: dopisz tani pomiar bez kontroli na żywo. Supervisor przy starcie loguje `IsProcessInJob` i `LimitFlags` z `QueryInformationJobObject(NULL, JobObjectExtendedLimitInformation)` (`NULL` daje job procesu wołającego, a przy jobach zagnieżdżonych job bezpośredni; Microsoft Learn). Flagi `KILL_ON_JOB_CLOSE`, `BREAKAWAY_OK` i `SILENT_BREAKAWAY_OK` widać wtedy w logu przy następnym zwykłym starcie. `JobObjectBasicProcessIdList` pokaże, czy Edge i Moonlight są w tym jobie (przesłanka DW-392). Brak `KILL_ON_JOB_CLOSE` nie wyklucza `TerminateJobObject` przez Task Scheduler, więc pomiar końca korzenia dalej jest potrzebny.

### M2. `shellDpi` nie pokaże zmiany skali (średnia, **częściowo**)

- **Twierdzenie (L780, L783):** zmiana ekranu to także „inna … skala”, a `shellDpi` to „DPI okna shella”.
- **Dowód:**
  - `Win32DisplayLayoutReader.cs` L71: `GetDpiForWindow(shell)`. App jest `SYSTEM_AWARE` (komentarz L13, `PerMonitorDpiScope.cs` L9). Zakres wątku (`PerMonitorDpiScope`) nie zmienia świadomości DPI okna, które już istnieje.
  - Microsoft Learn, `GetDpiForWindow`: dla okna `DPI_AWARENESS_SYSTEM_AWARE` funkcja daje „The system DPI”.
  - Microsoft Learn, „High DPI Desktop Application Development”: systemowe DPI to „the DPI of the primary display at the time the current user session was started”.
  - Pole ma więc tę samą wartość przed zmianą skali i po niej, do końca sesji Windows. Zdanie L783 jest dosłownie prawdziwe, ale odbiór, który czyta pole jako skalę monitora, wyciągnie zły wniosek.
- **Poprawka:** L783: „`shellDpi` (systemowe DPI procesu App; App jest `SYSTEM_AWARE`, więc wartość nie zmienia się po zmianie skali w tej sesji)”. Gdy odbiór ma widzieć skalę, potrzebne jest nowe pole, np. `monitorDpi` z `GetDpiForMonitor(MDT_EFFECTIVE_DPI)` w zakresie `PerMonitorDpiScope`. Nowe pole to poprawka AD-15 (L786).

### M3. Zdarzenie przy wyłączeniu TV i „seria zdarzeń” nie są zmierzone (średnia, **niepotwierdzone**)

- **Twierdzenia:** L780: „zmianę ekranu (wyłączenie i włączenie TV, inna rozdzielczość albo skala) App dostaje z `SystemEvents.DisplaySettingsChanged`”. L784: „jedno wyłączenie TV daje kilka zdarzeń”.
- **Dowód:**
  - Microsoft Learn: `DisplaySettingsChanged` „Occurs when the user changes the display settings”. Implementacja reaguje na `WM_DISPLAYCHANGE`. Dokumentacja nic nie mówi o TV w trybie czuwania.
  - Czy wyłączenie TV na HDMI zmienia topologię, zależy od TV (sygnał hot-plug). TV, który trzyma hot-plug, nie da żadnego zdarzenia.
  - Odbiór Q8 przyjęto słowem, bez testu (`epic-daily-use-um760-acceptance.md` L318). DW-40 (L420) mówi wprost: log nie ma wpisu `displayChanged` z prawdziwego TV. Komentarz w kodzie (`DisplayChangeReporter.cs` L11–L12) też jest tylko założeniem.
  - Nie sprawdziłem, czy sama zmiana skali daje `WM_DISPLAYCHANGE` (niepotwierdzone).
- **Poprawka:** L780: „App słucha `SystemEvents.DisplaySettingsChanged` (`WM_DISPLAYCHANGE`). Czy wyłączenie i włączenie TV albo zmiana skali je daje, nie jest zmierzone (DW-40).” L784: „Jedno wyłączenie TV może dać kilka zdarzeń albo żadne (niezmierzone, DW-40). App ich nie wygładza, więc odbiór czyta ostatni wpis serii.” DW-40 (L421) może dodać, że brak wpisu po TV off/on to też wynik.

### L1. Powód warunku „zawiera” nie pasuje do okna shella, a warunek przepuszcza za duże okno (niska, **niepotwierdzone**)

- **Twierdzenie (L783):** „Warunek to „zawiera”, a nie „równa się”, bo zmaksymalizowane okno WPF wystaje poza monitor o ramkę.”
- **Dowód:** `ShellWindow.xaml` L6–L8: `WindowStyle="None"`, `ResizeMode="NoResize"`, `WindowState="Maximized"`. Takie okno nie ma ramki zmiany rozmiaru ani paska tytułu, więc nie ma czego wysunąć poza monitor. Wysunięcie o ramkę dotyczy okna z ramką. Źródło zdania to decyzja planu 14.7 (L143: „np. -8 px”) bez pomiaru. Warunek „zawiera” dalej jest bezpieczny dla równych prostokątów. Ale „zawiera” daje `true` także dla okna większego niż monitor, np. kiosku ze starym rozmiarem po zmniejszeniu rozdzielczości. Część okna jest wtedy poza ekranem, a odbiór czyta `true`.
- **Poprawka:** L783: „Warunek to „zawiera”, bo okno z ramką (np. aplikacji natywnej) wystaje poza monitor. Okna shella nie zmierzono.” Dopisz, że odbiór porównuje też `width` i `height` okna z monitorem (różnica najwyżej dwie ramki).

### L2. `seq` numeruje wpisy, a nie zdarzenia; wpis z błędem nie ma samych `null` (niska, **częściowo**)

- **Twierdzenie (L783):** „`seq` (numer zdarzenia w procesie App, od 1)”; „Nieudany odczyt daje wpis z polami `null` i polem `error`”.
- **Dowód:** `DisplayChangeReporter.cs` L90: licznik rośnie w `ReadAndLog` w wątku UI. Zdarzenie, którego wątek nie przyjął (`displayChangeReportFailed`, L78), albo zdarzenie po `Dispose` (L85–L88) nie dostaje numeru. Luka w zdarzeniach nie daje więc luki w `seq`. Przy błędzie odczytu `seq` ma wartość, a `shellCovers` i `foregroundCovers` mają `false` (L102–L103, `DisplayLayout.Covers`).
- **Poprawka:** „`seq` (numer wpisu `displayChanged` w procesie App, od 1; zdarzenie bez wpisu nie ma numeru)”; „Nieudany odczyt daje wpis z `seq`, polami układu `null`, `shellCovers` i `foregroundCovers` równymi `false` oraz polem `error`.”

### L3. Lista porażek AD-15 nie ma `displayChangeHandlerFailed` (niska, **częściowo**)

- **Twierdzenie (L785):** lista trzech wpisów porażki.
- **Dowód:** `SystemEventsDisplayChangeSource.cs` L60: `warn displayChangeHandlerFailed {error}` (`src: window`), gdy subskrybent rzuci. Dziś `DisplayChangeReporter` łapie wszystko, więc wpis jest mało prawdopodobny, ale istnieje.
- **Poprawka:** dopisz „`warn displayChangeHandlerFailed {error}` (subskrybent źródła rzucił)” albo zdanie, że lista nie jest pełna.

### L4. Okno wyścigu przed `UpdateAvailable` (niska, **częściowo**)

- **Twierdzenie (L832):** „Sprawdzenie, które ma już ofertę w chwili anulowania, nie wysyła Eventu `UpdateAvailable`”.
- **Dowód:** `Updater.cs` L285 sprawdza anulowanie, a L291–L292 wysyła Event. Anulowanie między tymi liniami nie zatrzymuje Eventu. Plan 14.5 (L142) przyjął to okno jako niskie ryzyko („okno wyścigu przed `_post`”).
- **Poprawka:** „Sprawdzenie, które widzi anulowanie przed wysłaniem oferty, nie wysyła Eventu `UpdateAvailable` (…). Wąskie okno wyścigu przed wysłaniem zostaje (plan 14.5, ryzyko przyjęte).”

### L5. Pierwsza gotowość nie sprząta wszystkich katalogów łańcucha (niska, **sprzeczne**)

- **Twierdzenie (L851):** „jego pierwsza gotowość sprząta katalogi, które łańcuch trzymał”.
- **Dowód:** `VersionCleanup.cs` L43–L62: zostaje bieżąca wersja, poprzednia wersja P (najwyższa nieodrzucona poniżej bieżącej) i wyższe nieodrzucone. Po łańcuchu v1 → v2 → v3 katalog v2 zostaje jako P.
- **Poprawka:** „… sprząta katalogi, które łańcuch trzymał, poza wersją poprzednią (punkt o sprzątaniu)”.

### L6. Łańcuch rośnie także bez OK Elizy (niska, **częściowo**)

- **Twierdzenie (L850):** „Rośnie wolno: Updater sprawdza raz na dobę, a każdy handoff wymaga OK Elizy.”
- **Dowód:** `--apply-version` (droga autora) robi ten sam handoff bez OK; tą drogą biegł Q2 (L295). Rollback po złej wersji dodaje ogniwo bez OK (L850 sam o tym mówi).
- **Poprawka:** „… każdy handoff z Updatera wymaga OK Elizy; `--apply-version` autora i rollback po złej wersji dodają ogniwo bez niego.”

### L7. Odmowę przypisano jobowi zadania bez dowodu, którego joba dotyczy (niska, **częściowo**)

- **Twierdzenie (L840, L848):** „Na UM760 nie pozwala”, „job instancji zadania odmawia breakaway”.
- **Dowód:** Q2 mierzy błąd 5 przy `CREATE_BREAKAWAY_FROM_JOB` i udany start bez flagi. Od Windows 8 joby mogą być zagnieżdżone, a breakaway zależy od ustawień każdego joba w hierarchii (Microsoft Learn, „Job Objects”, „Nested Jobs”). Przypisanie do joba zadania jest bardzo prawdopodobne. Raporty Mozilli (bug 1330718, 2017) i Chromium (infra-dev, 2015) mówią to samo o Task Scheduler na Windows 10.
- **Poprawka:** dopisz te dwa źródła przy L840 jako wsparcie zdania „droga każdej aktualizacji z zadania”. Log flag joba z M1 da dowód wprost.

### L8. Lista „Odrzucone” nie ma udokumentowanej drogi `Win32_Process.Create` (niska, **brak alternatywy**)

- **Twierdzenie (L855):** lista odrzuconych dróg startu nowego supervisora.
- **Dowód:** Microsoft Learn, „Job Objects”: „Child processes created using Win32_Process.Create are not associated with the job.” To trzecia droga startu poza jobem zadania, obok breakaway i nowej instancji zadania. Ma to samo ryzyko co gałąź `breakaway: true` (DW-392), ale usuwa łańcuch.
- **Poprawka:** dopisz ją do „Odrzucone” z powodem (np. ten sam koszt co DW-392 i obcy rodzic procesu w WMI) albo jako opcję kroku 2 DW-401.

### L9. Zdanie AD-7, na które wskazuje nowe zdanie, jest nieścisłe (niska, **częściowo**, tekst sprzed zmiany)

- **Twierdzenie (L265, koniec punktu):** „driver woła `recover` tylko w `onAction` i `onTick`”.
- **Dowód:** `driver.ts` L722 (`onScreen`) woła `focus.move(modalRows(modal), 'up')`, a `move` odzyskuje ring przez `recoverOnce` (`focus.ts` L327) i woła `onRecovered`. `onScreen` biegnie w `check()` (`screen.ts` L64). `check()` biegnie w tiku (`screen.ts` L114–L116) i poza nim, po mutacji (L95–L96). Ten sam kod drivera daje więc fakt `tick`, gdy zmianę ekranu znalazł tik, i nie daje faktu, gdy znalazła ją mutacja. Nowe pierwsze zdanie (w brzmieniu kodu) jest poprawne.
- **Poprawka:** końcowe zdanie: „driver woła `recover` w `onAction` i `onTick`, a `move` odzyskuje także w `onScreen`; odzyskanie w `onScreen` daje fakt `tick` tylko wtedy, gdy ekran sprawdził tik”.

## C. Uwagi bez wagi

- „Rośnie wolno” i „Długość” liczą ogniwa jako czekające procesy. Supervisorów jest o jeden więcej (bieżący). Tekst jest spójny, gdy „ogniwo” znaczy „czekający”.
- DW-401 krok 1 („zadanie testowe `MediaStation-Check-*`”) zadziała, ale bieg H dziś da czerwony werdykt z powodu H1. Pomiar przesłanki potrzebuje więc najpierw poprawki kontroli albo osobnego skryptu.

## Źródła

- Microsoft Learn, Process Creation Flags: https://learn.microsoft.com/en-us/windows/win32/procthread/process-creation-flags
- Microsoft Learn, Job Objects: https://learn.microsoft.com/en-us/windows/win32/procthread/job-objects
- Microsoft Learn, QueryInformationJobObject: https://learn.microsoft.com/en-us/windows/win32/api/jobapi2/nf-jobapi2-queryinformationjobobject
- Microsoft Learn, GetDpiForWindow: https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getdpiforwindow
- Microsoft Learn, High DPI Desktop Application Development on Windows: https://learn.microsoft.com/en-us/windows/win32/hidpi/high-dpi-desktop-application-development-on-windows
- Microsoft Learn, SystemEvents.DisplaySettingsChanged: https://learn.microsoft.com/en-us/dotnet/api/microsoft.win32.systemevents.displaysettingschanged
- Mozilla bug 1330718 (Task Scheduler na Windows 10 bez `JOB_OBJECT_LIMIT_BREAKAWAY_OK`): https://bugzilla.mozilla.org/show_bug.cgi?id=1330718
- Chromium infra-dev, „Browser tests and the Windows Task Scheduler” (odmowa breakaway): https://groups.google.com/a/chromium.org/d/msg/infra-dev/uQ0JUVktgxA/tukvyPOFDQAJ
- Server Fault 47389, „task scheduler only killing cmd exe but not its child processes” (wskazówka, nieoficjalne): https://serverfault.com/questions/47389
