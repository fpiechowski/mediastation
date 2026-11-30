# Przegląd adwersarza: D1 retro epic-daily-use (AD-17 „Łańcuch czekających supervisorów”, AD-15 i AD-9 „Zmiana ekranu”, AD-7, AD-13)

Data: 2026-11-30. Recenzent: niezależny, soczewka „adwersarz”. Ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Tylko odczyt: bez aplikacji, bez kontroli na żywo, bez testów.

Zakres:

- Niezatwierdzony diff `architecture-mediastation.md` i `deferred-work.md` (DW-40, DW-356, DW-392, DW-397, nowy DW-401).
- Cały AD-17 (linie 824–903). Punkty „Zmiana ekranu” w AD-15 i AD-9. „Fakt `ringRecovered`” w AD-7. „Hotfix drivera” w AD-13.
- Kod: `SupervisorRun.cs`, `SuperviseMode.cs`, `SupervisorHandoffPlatform.cs`, `NewSupervisorProcess.cs`, `ReadinessSignal.cs`, `SessionEndSignalSource.cs`, `Updater.cs` (`Place`), `DisplayChangeReporter.cs`, `DisplayLayout.cs`, `WindowOskPort.cs`, `OskWindow.xaml.cs` (`Reposition`), `Win32WindowApi.cs`, `CompositionRoot.cs` (wpis `stop`).
- Kontrole: `tools/check-supervise.ps1`, `tools/check-update.ps1`, `tools/install.ps1`.
- Dowód: wiersz Q2 w `tickets/epic-daily-use/epic-daily-use-um760-acceptance.md`. EXPERIENCE.md (stany przycisku aktualizacji).

Metoda: dla każdej zmienionej reguły szukam dwóch jednostek o poziom niżej, które spełniają każde AD dosłownie, a mimo to nie pasują do siebie. Dla „Łańcucha” sprawdzam też drogi porażki z zadania.

## Werdykt

**Do poprawy przed zatwierdzeniem.** Luk krytycznych nie ma. Decyzja jest dobra: łańcuch zostaje, a breakaway zostaje pierwszą próbą. Pomiar Q2 ją uzasadnia. Tekst ma jednak 2 luki wysokie, 4 średnie i 6 niskich.

- **Wysoka (H1):** AD mówi, że kontrole są poza jobem. `check-supervise` (Run H) startuje supervisora z zadania testowego, więc idzie drogą łańcucha. Obie kontrole handoffu dzielą log po kolejności wpisów i oczekują końca starego supervisora kodem 0 zaraz po `superviseHandoff`. Kod zgodny z AD nie przejdzie tych kontroli. Plan odbioru Q2 też oczekiwał jednego supervisora.
- **Wysoka (H2):** kierunek z DW-401 „korzeń przejmuje czekanie” nie jest zgodny między wersjami. Ogniwo nowej wersji, które przestaje czekać nad korzeniem starej wersji, kończy job razem z żywymi aplikacjami. Supervisor nie wie też, czy jest korzeniem.
- **Średnie:** kolejność zamykania przy kilku supervisorach `0x3FF` (H3); Updater i katalog wersji zajęty przez ogniwo (H4); błąd czekania kończy ogniwo, a koniec czekania nie ma wpisu (H5); wpisy logu bez `pid` procesu, który pisze (H6).
- **Niskie:** dwuznaczne `breakaway: true` (H7); kody wyjścia łańcucha (H8); długość łańcucha i dysk (H9); położenie OSK niewidoczne w logu (H10); kształt `foreground` i „seria” (H11); „build z `master`” w AD-13 (H12).

Każdą lukę zamyka zmiana tekstu. H4 i H5 wymagają też zmiany kodu (wpis w backlogu).

## Sprawdzone i poprawne (bez luki)

| Twierdzenie | Dowód |
| --- | --- |
| Czekający supervisor kończy czekanie tylko z końcem następcy (poza końcem sesji, H3) | `SuperviseMode.cs:50` daje `CancellationToken.None`. `EndAfterSwitchAsync` czeka na uchwyt procesu z `CreateProcess`. |
| Sprzątanie nie usuwa katalogu, z którego działa ogniwo | `VersionCleanup.Plan` dostaje `Busy` (WMI). Proces bez czytelnej ścieżki zatrzymuje całe sprzątanie (`processPathUnknown`). |
| Niezerowy kod korzenia nie daje pętli restartów zadania | `install.ps1:159-160`: brak ustawień restartu po porażce, `MultipleInstances IgnoreNew`. |
| Dowód życia nie myli się przez stary event tego samego `pid` | Dziecko zamyka uchwyt eventu od razu (`ReadinessSignal.SetOnce`, `using`). Czekający supervisor trzyma tylko event własnego, żywego `pid`. |
| Plik próby ma w łańcuchu jednego pisarza | Czekający supervisor go nie rusza. Udany rollback usuwa plik przed czekaniem (`TryRollbackAsync`, linia 859). |
| Geometria okna OSK ma jednego właściciela | WindowManager woła `SetWindowPos` z `SWP_NOMOVE` i `SWP_NOSIZE` (`Win32WindowApi.cs:58-75`). Położenie i rozmiar zmienia tylko `OskWindow.Reposition`. To zgadza się z AD-9. |
| AD-7: „moment poza `action` i `tick` (np. `back`)” | `back` to osobny typ komunikatu w tabeli AD-7, a nie Action w `action`. Brak drugiego odczytu. |
| `--apply-version` na katalog, z którego działa ogniwo | Działa: kilka procesów może działać z jednego exe. CLI nie czyta listy odrzuconych (AD-17). |

## Luki

### H1. Kontrole z zadania testowego idą drogą łańcucha, a AD i kontrole mówią co innego (wysoka)

**Przebieg:**

1. `check-supervise.ps1`, Run H (opis w liniach 81–91): zadanie testowe `MediaStation-Check-<unikat>` startuje supervisora S wersji N (`Start-TestTask`, `Start-ScheduledTask`). S jest w jobie instancji zadania, tak jak na UM760 w Q2.
2. Kontrola woła `--apply-version <root>\N+1`. S startuje S' z `CREATE_BREAKAWAY_FROM_JOB`. Job odmawia. S pisze `superviseBreakawayRefused {win32Error: 5}`, `superviseHandoff {breakaway: false}`, `superviseHandoffWaiting` i czeka.
3. Kontrola oczekuje: „S … ends with 0 (`LastTaskResult` 0)” oraz „Every 250 ms from the `--apply-version` to 30 s after the end of the old S: … the new S alive”. S kończy się dopiero po końcu S'. Drugi warunek nie może więc być prawdziwy.
4. `Split-SupervisorRuns` (`check-supervise.ps1`, linie 201–240) i `Split-UpdateSupervisorRuns` (`check-update.ps1`, linia 243: „The log has no pid on lines other than `start`, so the order is the only link”) zakładają, że stary supervisor pisze `stop` w milisekundach po `superviseHandoff`. W łańcuchu `stop` starego przychodzi po `stop` nowego. Linia 235 przypisuje go wtedy ostatniemu przebiegowi (nadpisuje `$run.Stop`). Stary przebieg dostaje problem „old supervisor: no stop entry of its own” (linie 804–805).
   Podział jest zły także bez łańcucha, od 14.2. Nowy supervisor pisze `start` (`CompositionRoot.cs:108`) przed eventem gotowości (`SuperviseMode.Start`, linia 135). Stary pisze `superviseHandoff` dopiero po dowodzie życia, czyli po `start` nowego. Wpis trafia więc do przebiegu nowego, a stary dostaje „0 superviseHandoff entries, expected 1”. Komentarz w linii 207 („within milliseconds of starting the new process”) opisuje stan sprzed 14.2.
5. Plan odbioru Q2 miał w oczekiwaniu „Po 5 min działa jeden supervisor”. Wynik 2 przyjęto jako pass. Plan odbioru i AD podają więc różne liczby, a następny plan z tego samego wzoru znowu oczekuje jednego.

**Dlaczego tekst na to pozwala:**

- Punkt „Breakaway zostaje pierwszą próbą” mówi: „poza jobem (start ręczny, kontrole) nie ma skutku”. Kontrola, która startuje supervisora z zadania testowego, jest w jobie zadania. „Binds” AD-17 wiąże te kontrole.
- „Sukces” w „Start i obserwacja” mówi: „kończy się kodem 0, a po odmowie breakaway czeka”. Żadne zdanie nie mówi, czego kontrola albo odbiór mają oczekiwać na drodze odmowy.
- Kontrole na żywo są wyłączone, więc rozjazd jest ukryty. Wyjdzie przy `live_checks = true`. Wtedy ktoś „naprawi” kontrolę albo produkt, a każda z tych zmian jest zgodna z jakimś zdaniem AD.

**Poprawka:**

- Zdanie w „Breakaway zostaje pierwszą próbą” zmienić na: „Poza jobem (start ręczny, kontrola, która startuje supervisora wprost, a nie z zadania) flaga nie ma skutku.”
- Nowy podpunkt w „Łańcuch czekających supervisorów”:

  > **Kontrole i odbiór:** supervisor, którego startuje zadanie (także zadanie testowe `MediaStation-Check-*`), jest w jobie zadania. Kontrola i odbiór oczekują wtedy drogi odmowy: `superviseBreakawayRefused {win32Error: 5}`, `superviseHandoff {breakaway: false}`, `superviseHandoffWaiting`, a stary supervisor kończy się po końcu nowego, jego kodem. W sesji działa 1 + liczba przełączeń wersji (handoff i rollback) od logowania supervisorów. Kontrola przypisuje wpisy do procesu po polu `pid` wpisu (H6), a nie po kolejności wpisów `start`.

- Nowy wpis DW (właściciel: backlog po MVP, czeka na `live_checks = true`): Run H w `check-supervise.ps1` i oba podziały logu na przebiegi.

### H2. „Korzeń przejmuje czekanie” nie jest zgodne między wersjami (wysoka)

**Przebieg (gałąź DW-401 „job ginie”, zbudowana dosłownie):**

1. Wersja K buduje regułę: „korzeń przejmuje czekanie na następcę, a ogniwa pośrednie się kończą”.
2. Logowanie z wersją K-1. Korzeń R to supervisor K-1 z zadania. Kod K-1 czeka tylko na bezpośredniego następcę.
3. Aktualizacja K-1 → K. R czeka na S(K).
4. Aktualizacja K → K+1. S(K) startuje S(K+1) z odmową breakaway. Według nowej reguły S(K) jest ogniwem pośrednim, więc się kończy.
5. R widzi koniec S(K) i kończy się jego kodem. W tej gałęzi job ginie z korzeniem. Giną S(K+1), jego dziecko, Edge i Moonlight. Eliza widzi pulpit do następnego logowania. To skutek z „Prevents” (DW-392).

**Druga dziura w tej samej regule:** supervisor nie wie, czy jest korzeniem. Supervisor z zadania i supervisor z rollbacku mają tę samą linię poleceń (`--supervise`, `PlanRollback`). `SupervisorStart.CreateSpec` usuwa `MEDIASTATION_SUPERVISOR_PID`. AD nie nazywa żadnego sygnału „mam poprzednika”.

**Dlaczego tekst na to pozwala:** „Niesprawdzone” i tabela odłożonych mówią: „gdy job ginie, korzeń przejmuje czekanie na następcę, więc działają najwyżej dwa supervisory”. Zdanie opisuje stan końcowy, a nie protokół między wersjami. „Odrzucone” nazywa to „nowym protokołem między wersjami”, ale nie stawia warunku zgodności. Korzeń to zawsze najstarsza wersja w łańcuchu, więc pierwsza sesja po wydaniu z protokołem ma korzeń bez protokołu.

**Poprawka (AD-17, „Niesprawdzone”, po zdaniu „gdy job ginie…”):**

> Ogniwo kończy czekanie przed końcem następcy tylko wtedy, gdy korzeń potwierdził przejęcie (np. named event `Local\MediaStation.ChainRoot.<pid korzenia>`, który tworzy tylko korzeń z tym protokołem). Bez potwierdzenia ogniwo czeka jak dziś. Korzeń wersji sprzed protokołu nie daje potwierdzenia, więc pierwsza sesja po aktualizacji do wersji z protokołem zostaje przy łańcuchu. Handoff i rollback dają nowemu supervisorowi zmienną `MEDIASTATION_PREDECESSOR_PID` (pid starego). Supervisor bez tej zmiennej jest korzeniem.

Gałąź „job żyje bez korzenia” (stary kończy się kodem 0 także po odmowie) jest zgodna między wersjami: starsze ogniwa i tak kończą się z końcem następcy. Warto to napisać, aby nikt nie dodał tam warunku.

Uwaga do pomiaru DW-401 (Krok 1): nie wiadomo, czy Task Scheduler traktuje tak samo zabicie korzenia i jego zwykły koniec. Pomiar ma objąć oba przypadki: zabicie (`Stop-Process`) i zwykły koniec korzenia kodem 0 po końcu następcy.

### H3. Kolejność zamykania przy kilku supervisorach `0x3FF` (średnia)

**Przebieg:**

1. Łańcuch: korzeń R czeka, bieżący S jest w okresie próbnym, a jego dziecko nie ma jeszcze gotowości.
2. R i S mają poziom `0x3FF`. Każdy proces ustawia go sam (`SessionEndSignalSource.ShutdownLevel`). Kolejność procesów jednego poziomu jest dowolna.
3. Windows pyta R pierwszego. WPF kończy R kodem 0.
4. AD przyjmuje w „Ogniwo, które ginie” przesłankę DW-356: koniec korzenia kończy job. Job kończy S i dziecko w dowolnej kolejności, zanim Windows zapyta S. S nie ma sygnału końca sesji.
5. Gdy S zobaczy koniec dziecka przed własnym końcem, liczy nieudany start i pisze licznik + 1 do `probation.json`. Przy liczniku 2 robi rollback i odrzuca wersję. To przypadek, który 14.14 miał wykluczyć („nieudany start policzony przy końcu sesji Windows”). Okno jest krótkie, ale istnieje.

**Dlaczego tekst na to pozwala:**

- „Kolejność zamykania” obiecuje, że supervisor „dostaje sygnał przed zapytaniem dziecka albo kończy się przed dzieckiem”. Dla jednego supervisora to prawda. Reguła nie mówi, jaki poziom ma czekający supervisor, więc kod daje mu ten sam `0x3FF`.
- „Rola czekającego” mówi: „kończy czekanie tylko z końcem swojego następcy”. Przy końcu sesji WPF kończy czekającego przy jego zapytaniu, kodem 0. Zdanie ma więc wyjątek bez nazwy.
- „Anulowane zamknięcie” (ryzyko przyjęte w 14.14) mówi, że dziecko „działa dalej bez supervisora”. To wymaga, aby job żył bez korzenia. „Ogniwo, które ginie” zakłada, że job ginie z korzeniem. Dwie reguły jednego AD stoją na przeciwnych odpowiedziach na to samo niesprawdzone pytanie.

**Poprawka (AD-17, „Rola czekającego”, nowe zdania):**

> Przed wpisem `superviseHandoffWaiting` czekający supervisor ustawia sobie poziom zamykania `0x100` z `SHUTDOWN_NORETRY` (`SetProcessShutdownParameters`, CsWin32). Windows pyta go wtedy po bieżącym supervisorze (`0x3FF`) i po dziecku (`0x280`). Wpis `superviseShutdownOrder {level: 256, flags, waiting: true}`. Błąd to `superviseShutdownOrderFailed` i czekanie trwa dalej. Ogniwo wersji sprzed tej zmiany zostaje na `0x3FF` do końca sesji (ryzyko przyjęte). Przy końcu sesji WPF kończy czekającego przy jego zapytaniu, kodem 0.

Do „Anulowane zamknięcie” dodać: „Zdanie zakłada, że job żyje bez korzenia (DW-401). Gdy job ginie z korzeniem, dziecko ginie razem z nim.”

### H4. Updater oferuje wersję, której katalog trzyma ogniwo (średnia)

**Przebieg A (DW-376):**

1. Łańcuch: R(v1) → S(v2). Nowa wersja v2 ma w okresie próbnym błąd configu. Trzeci start daje rollback: v2 trafia na listę z `reason: "configErrors"`. S startuje S'(v1) z odmową breakaway i czeka. S trzyma `v2\MediaStation.exe`.
2. Autor poprawia config. Gotowość dziecka v1 usuwa wpis v2 (DW-376 (a)). Sprzątanie pomija `v2\`, bo exe żyje.
3. Updater oferuje v2: v2 > v1 i v2 nie jest na liście.
4. Eliza wciska OK. Updater pobiera pakiet i rozpakowuje go do `.v2.partial-*`. `Place` (`Updater.cs:525-569`) przenosi istniejący `v2\` na bok przez `Directory.Move`. Katalogu z exe żywego procesu nie da się przenieść. Wynik: `CommandFailed{ UpdateDownloadFailed }`, powód `versionDirBusy`.
5. Ekran mówi: „Nie udało się pobrać aktualizacji. Wciśnij OK, żeby spróbować jeszcze raz.” Każde OK pobiera cały pakiet i kończy się tak samo, do końca sesji Windows.

**Przebieg B (`--apply-version`):** autor stosuje v1 nad v2 (downgrade). S(v2) czeka. v2 nie jest odrzucona i jest wyższa. Gdy v2 to `releases/latest`, Updater ją oferuje, a OK pada na `versionDirBusy`.

**Przebieg C:** `superviseRejectWriteFailed` przy rollbacku. Zła wersja wraca do oferty, a OK pada na `versionDirBusy`. Tu skutek przypadkiem chroni Elizę, ale ekran dalej obiecuje, że OK pomoże.

**Dlaczego tekst na to pozwala:** „Wpis listy znika” mówi: „katalog wersji usuniętej z listy zostaje jak rozpakowana aktualizacja” i „Updater … znów ją oferuje”. Punkt Updatera nie mówi, co robi z istniejącym katalogiem oferty. „Długość” mówi tylko, że sprzątanie nie usuwa katalogu ogniwa.

**Poprawka (AD-17, punkt Updatera, nowe zdanie):**

> Gdy katalog `<wersja>` oferty już jest w katalogu instalacji, ma `MediaStation.exe`, a żywy proces działa z tego katalogu (ogniwo łańcucha), Updater nie pobiera pakietu i nie przenosi katalogu. Wysyła od razu `UpdateStaged{ version, path }` z tym katalogiem i pisze `info updateStagedExisting {version, reason: busy}`. Katalog przeszedł sumę przy swoim pobraniu, a `Place` jest atomowe.

Wariant prostszy, gorszy dla Elizy: „Updater nie oferuje wersji, której katalog trzyma żywy proces (`info updateCheckSkipped {reason: versionDirBusy}`). Oferta wraca po końcu sesji.” Zmiana kodu idzie wpisem w backlogu.

### H5. Błąd czekania kończy ogniwo, a koniec czekania nie ma wpisu (średnia)

**Przebieg:**

1. Łańcuch: R → S1 (czeka) → S2 (bieżący).
2. `WaitForExitAsync` w S1 rzuca, np. `GetExitCodeProcess` zwraca błąd albo `RegisterWaitForSingleObject` nie ma zasobów. S1 pisze `superviseHandoffWaitFailed` i kończy się kodem 1 (`EndAfterSwitchAsync`, linie 971–979).
3. R widzi koniec S1 i kończy się kodem 1. Według przesłanki DW-356 job ginie: S2, dziecko, Edge i Moonlight też. Eliza widzi pulpit.

Przyczyna (błąd API czekania) nic nie mówi o następcy, który żyje. Reguła „kod 1” wybiera skutek gorszy niż przyczyna. To jedyna droga, na której ogniwo samo wywołuje skutek „Ogniwa, które ginie”.

**Druga część:** udany koniec czekania nie daje żadnego wpisu. `EndAfterSwitchAsync` zwraca kod następcy bez logu. Zostaje tylko `stop {exitCode}` bez `pid` (H6). Kaskada „poprzednicy kończą się po kolei” jest więc niewidoczna w logu, a pomiar DW-401 jej potrzebuje.

**Poprawka (AD-17, „Rola czekającego”, w miejsce „Błąd czekania to … kod 1”):**

> Błąd czekania nie kończy supervisora. Supervisor pisze raz `error superviseHandoffWaitFailed {supervisorPid}` i dalej sprawdza koniec następcy co 1 s na tym samym uchwycie procesu (`HasExited`). Koniec czekania daje wpis `info superviseHandoffWaitEnded {supervisorPid, exitCode}` przed końcem procesu.

DW-397 (B10) mówi dziś „bez zmiany zachowania”. Ta poprawka zmienia zachowanie, więc potrzebuje wpisu w backlogu.

### H6. Wpisy logu nie mówią, który proces pisze (średnia)

**Przebieg:** po dwóch aktualizacjach do jednego pliku JSON Lines (AD-13) piszą 3 supervisory i dziecko. Tylko `start` ma `pid` procesu. `stop` ma tylko `exitCode` (`CompositionRoot.cs:754`). `superviseShutdownOrder` nie ma `pid`. `superviseSessionEnded {pid}` niesie `pid` dziecka, a `superviseHandoffWaiting {supervisorPid}` niesie `pid` następcy. Przy końcu sesji log dostaje 3 wpisy `stop {exitCode: 0}` bez właściciela.

**Dwie jednostki, które się rozjeżdżają:** pomiar DW-401 (Krok 1: „korzeń ginie”) musi wiedzieć, który proces skończył się pierwszy. Kontrole dzielą log po kolejności (H1). Obie są zgodne z AD-13 i obie nie mają danych, których potrzebują.

**Poprawka (AD-13, „Logi”, nowy punkt; AD-17 go przywołuje):**

> Każdy wpis ma na poziomie koperty pole `pid`: identyfikator procesu, który pisze (`{ ts, level, src, msg, pid, data }`). Pole jest addytywne i nie zmienia pól w `data`, także tych, w których `pid` znaczy dziecko.

### H7. `breakaway: true` ma dwa znaczenia (niska)

`NewSupervisorProcess.Start` daje `Breakaway = spec.Breakaway`. Wartość jest więc `true` zawsze, gdy `CreateProcess` z flagą się udał. Tak jest też wtedy, gdy stary supervisor nie jest w żadnym jobie: start ręczny autora albo `check-update.ps1` Run A, który startuje `--supervise` wprost. Warunek powrotu DW-392 („`superviseHandoff {breakaway: true}` supervisora z zadania”) potrzebuje informacji „z zadania”, której żadne pole nie daje. Ręczny start autora z domyślnym data rootem pisze do logu użytkownika i może dać fałszywy powrót.

**Poprawka (AD-17, „Start poza jobem zadania”):**

> Wpisy `superviseHandoff` i `superviseRolledBack` mają też pole `inJob`: wynik `IsProcessInJob` starego supervisora przed startem nowego. Warunek powrotu DW-392 to `{breakaway: true, inJob: true}`.

### H8. Kody wyjścia łańcucha (niska)

„Korzeń łańcucha … kończy się więc kodem ostatniego supervisora (`LastTaskResult`)” nie jest prawdą w trzech przypadkach:

- koniec sesji: WPF kończy każde ogniwo kodem 0 (H3);
- ogniwo zabite ręcznie: poprzednicy przenoszą kod zabicia, np. 1 z `taskkill /F`;
- `superviseHandoffWaitFailed`: kod 1 (H5).

Kontrola, która czyta `LastTaskResult`, nie wie, jaki kod ma oczekiwać.

**Poprawka:**

> Każde czekające ogniwo kończy się kodem swojego następcy. Korzeń kończy się więc kodem pierwszego ogniwa, które się skończyło. Przy końcu sesji to 0 z WPF. `LastTaskResult` nie jest kodem dziecka.

### H9. Długość łańcucha i dysk (niska)

- „Rośnie wolno: … każdy handoff wymaga OK Elizy” nie jest pełną prawdą. Rollback dodaje ogniwo bez OK. `--apply-version` autora też. Jedna zła aktualizacja daje 2 ogniwa: handoff i rollback.
- Katalog odrzuconej wersji zostaje do końca sesji, bo jej exe żyje w ogniwie. Reguła „Na dysku zostają bieżąca i poprzednia wersja” (linia 885) tego nie zna.
- „Granica: … pierwsza gotowość sprząta katalogi, które łańcuch trzymał” jest za szeroka. `VersionCleanup.Plan` zostawia wyższe nieodrzucone katalogi (downgrade przez `--apply-version`).

**Poprawka:**

> Ogniwo dodaje każdy handoff (OK Elizy albo `--apply-version` autora) i każdy rollback (bez OK). Do końca sesji na dysku zostają też katalogi, z których działa ogniwo, także katalog odrzuconej wersji. Po logowaniu pierwsza gotowość usuwa je według `VersionCleanup.Plan`: niższe od bieżącej i odrzucone, a wyższe nieodrzucone zostają.

Zdanie w linii 885 dostaje wyjątek: „poza katalogami, z których działa ogniwo łańcucha (punkt „Łańcuch czekających supervisorów”)”.

### H10. Położenia OSK nie widać w logu (niska)

- DW-40 (wpis 14.7) i nowy wpis D1 mówią, że odbiór TV off/on czyta ostatni wpis serii i sprawdza „OSK na monitorze shella”. `displayChanged` nie ma OSK. `oskRepositioned {showId}` (`WindowOskPort.OnDisplayChanged`) nie ma prostokąta ani monitora. Wpisy nie mają wspólnego numeru: `seq` jest tylko w `displayChanged`. Plan odbioru i kod nie pasują więc do siebie: odbiór nie ma dowodu z logu.
- AD mówi: „`seq` (numer zdarzenia w procesie App, od 1)”. Kod liczy odczyty, które doszły do wątku okna (`Interlocked.Increment` w `ReadAndLog`). Zdarzenie z `displayChangeReportFailed` nie dostaje numeru, więc luki w serii nie widać.

**Poprawka (AD-15 i AD-9, „Zmiana ekranu”):**

> Reporter nadaje `seq` w wątku sygnału, przed pozycją dla portu OSK. Port dostaje ten sam `seq`. Wpis `oskRepositioned {showId, seq, rect, onShellMonitor}`; `rect` w pikselach fizycznych jak w `displayChanged`.

### H11. Kształt `foreground` i definicja „serii” (niska)

- `monitor` i `shell` to obiekty `{left, top, width, height}`. `foreground` to jeden płaski obiekt `{hwnd, pid, left, top, width, height}` (`DisplayLayout.ForegroundData`). Tekst AD („`hwnd` i `pid` … i jego prostokąt”) daje dwa odczyty: `foreground.left` albo `foreground.rect.left`.
- Gdy prostokąt pierwszego planu jest nieczytelny, kod pomija jego klucze. AD mówi: „Część, której nie da się przeczytać, ma wartość `null`”.
- „Seria” nie ma definicji. Odbiór nie wie, który wpis jest ostatni.

**Poprawka (AD-15, „Pola `displayChanged`” i „Seria zdarzeń”):**

> `foreground` to `{ hwnd, pid, left, top, width, height }` w jednym obiekcie, a nieczytelny prostokąt daje `null` w czterech polach. Seria to wpisy `displayChanged`, między którymi mija mniej niż 5 s. Odbiór czyta wpis z najwyższym `seq`, gdy od niego minęło co najmniej 5 s bez nowego wpisu.

### H12. AD-13: „build z `master`” ma dwa odczyty (niska)

Nowe zdanie: „Odbiór, który je sprawdza, biegnie więc na wydaniu z tymi wpisami albo na buildzie z `master`.” Możliwe odczyty:

- (a) exe z `bin/` bez `install.json`: to nie jest instalacja, więc nie ma supervisora, Updatera ani handoffu (AD-17);
- (b) `package.ps1` i `install.ps1` albo `--apply-version` z `master` na UM760: zmienia instalację użytkownika i dodaje ogniwo łańcucha;
- (c) sam page bundle z `master` w `page/` zainstalowanej wersji: to łamie regułę hotfixu („nigdy z `master`”), ale zdanie tego nie wyklucza.

**Poprawka:**

> Build z `master` to pakiet całego produktu (exe i `page/` razem), zastosowany jak wydanie (`--apply-version`). Nigdy sam page bundle z `master` w `page/` zainstalowanej wersji.

## Podsumowanie

| # | Waga | Para jednostek | Luka | Poprawka |
| --- | --- | --- | --- | --- |
| H1 | wysoka | `check-supervise` / `check-update` × `SupervisorRun`; plan odbioru Q2 × AD-17 | Kontrola z zadania testowego jest w jobie; kontrole oczekują końca starego kodem 0 i dzielą log po kolejności | Zdanie „poza jobem” poprawić; podpunkt „Kontrole i odbiór”; DW dla Run H |
| H2 | wysoka | supervisor wersji N (korzeń) × supervisor wersji N+1 (ogniwo) | „Korzeń przejmuje czekanie” bez potwierdzenia kończy job; supervisor nie wie, czy jest korzeniem | Potwierdzenie przejęcia; `MEDIASTATION_PREDECESSOR_PID`; pomiar obu końców korzenia |
| H3 | średnia | czekający supervisor × bieżący supervisor przy końcu sesji | Kilka procesów `0x3FF`; korzeń może skończyć się pierwszy; sprzeczne przesłanki o jobie | Czekający na `0x100`; wyjątek końca sesji; warunek w „Anulowane zamknięcie” |
| H4 | średnia | Updater × ogniwo łańcucha | `Place` nie przeniesie katalogu z żywym exe; pętla `versionDirBusy` | `updateStagedExisting` albo brak oferty |
| H5 | średnia | czekające ogniwo × łańcuch | Błąd czekania kończy ogniwo i job; koniec czekania bez wpisu | Czekać dalej; `superviseHandoffWaitEnded` |
| H6 | średnia | pomiar DW-401 i kontrole × log AD-13 | Wpisy bez `pid` procesu, który pisze | `pid` w kopercie każdego wpisu |
| H7 | niska | log `superviseHandoff` × warunek powrotu DW-392 | `breakaway: true` także poza jobem | Pole `inJob` |
| H8 | niska | `LastTaskResult` × kontrola | Kod korzenia to nie zawsze kod ostatniego supervisora | Nowe brzmienie |
| H9 | niska | sprzątanie × łańcuch | Rollback i `--apply-version` dodają ogniwa; katalog odrzuconej wersji zostaje; granica za szeroka | Nowe brzmienie; wyjątek w linii 885 |
| H10 | niska | plan odbioru DW-40 × `oskRepositioned` | OSK bez prostokąta i bez `seq` | `seq` z wątku sygnału; `oskRepositioned` z `rect` |
| H11 | niska | odbiór × `displayChanged` | Kształt `foreground`; `null` a brak klucza; brak definicji serii | Kształt i seria w AD-15 |
| H12 | niska | odbiór 13.6/13.13 × reguła hotfixu | „Build z `master`” ma trzy odczyty | Jedno brzmienie |
