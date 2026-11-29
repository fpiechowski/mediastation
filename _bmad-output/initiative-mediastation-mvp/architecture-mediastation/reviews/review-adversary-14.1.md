# Przegląd adwersarza: wpis 14.1 (AD-17 handoff, plik próby, kody wyjścia; AD-8 odświeżenie hooka, okno-duch)

Data: 2026-11-29. Recenzent: niezależny, tylko lektura (bez testów, buildów i kontroli na żywo).
Przedmiot: `git diff -U0` względem `34eeec28` (`arch-14.1.diff`) do `architecture-mediastation.md`.
Soczewka: dwie jednostki o poziom niżej, z których każda spełnia każdy AD co do litery, a mimo to budują niezgodnie (sprzeczne kształty danych, dwóch właścicieli jednej encji, sprzeczne ścieżki zmiany stanu).
Jednostki: wpisy kodu 14.2 (handoff), 14.3 (plik próby), 14.4 (kody wyjścia, event configu, lista odrzuconych), 14.6 (watchdog hooka), 14.10 (ghosting); do tego istniejące wersje produktu (stary supervisor → nowy i z powrotem, powrót do wersji sprzed 14.3 i 14.4).
Czytane w kodzie: `SupervisorRun.cs`, `RollbackPolicy.cs`, `SupervisorBackoff.cs`, `RejectedVersions.cs`, `VersionCleanup.cs`, `SupervisorHandoff.cs`, `ApplyVersionTarget.cs`, `SupervisorHandoffPlatform.cs`, `SuperviseMode.cs`, `ReadinessSignal.cs`, `AtomicFile.cs`, `CompositionRoot.cs` (80–140, 301–330), `ShellBridge.cs`, `App.xaml`, `ScheduledTaskAction.cs`, `tools/install.ps1` (definicja zadania), `UpdateOffer.cs`, `HookWatchdog.cs`, `InputHub.cs` (`ReinstallHooks`), oraz wpisy 14.1–14.10 w `tickets.toml` epiki.

## Werdykt

Spine zamyka zgłoszone DW na ścieżce szczęśliwej i w większości dobrze (wersja pliku próby jako „nieaktualna z nazwy wersji”, event o stałej nazwie, `reason` tolerowane przez stary `Parse`). Ma jednak trzy dziury wysokie: rollback jest jednorazowy i jedna przejściowa porażka kończy okres próbny na złej wersji; kod 0 w okresie próbnym omija siatkę bezpieczeństwa; droga bez breakaway i pierwszy handoff ze starszej wersji zostawiają DW-356 otwarte, choć tekst mówi, że obserwacja go pokrywa. Poza tym jest kilka niedomówień, przez które dwa wpisy zbudują niezgodnie (właściciel pliku próby, powód wpisu listy, predykat odświeżenia hooka).

Ważność: critical = Eliza zostaje bez aplikacji bez drogi powrotu przy zwykłym zdarzeniu; high = to samo przy rzadkim, ale realnym ciągu zdarzeń; medium = zły stan trwały albo niezgodna budowa wpisów; low = szum, wyścig z małym oknem.

---

## Dziury

### A1. Rollback ma jedną próbę; przejściowa porażka kończy okres próbny na złej wersji (high)

Jednostki: 14.2 (obserwacja wewnątrz `Switch`, więc także w rollbacku) i 14.3 (plik próby kasowany przy błędzie rollbacku).

Tekst: „w rollbacku `superviseRollbackFailed` z tym `reason` (okres próbny się kończy, jak przy każdym błędzie rollbacku)” oraz „Usunięcie: … błąd rollbacku (koniec okresu próbnego)”.

Sekwencja:
1. Wersja X+1 (zła) na okresie próbnym, trzeci nieudany start.
2. Supervisor X+1 zapisuje wpis `notReady` na listę, przepina zadanie na N, startuje supervisora N.
3. N potrzebuje więcej niż 30 s do utworzenia eventu (zimny dysk po długim zawieszeniu X+1, skan antywirusowy, obciążenie), albo kończy się kodem 10 / 2.
4. Stary kończy obserwację: `newSupervisorTimeout` / `newSupervisorExited`, zabija N, cofa zadanie na X+1.
5. `OnRollbackFailed` ustawia `_active = false`. Plik próby jest kasowany. Wpis `notReady` zostaje na liście.
6. Od tej chwili X+1 restartuje się pod samym backoffem (do 30 s) bez końca: brak limitu 120 s (bo `ReadinessDeadline` zwraca `null` poza okresem próbnym), brak rollbacku, brak pliku po restarcie Windows. Eliza ma pulpit albo mruganie, aż autor zareaguje.

Przed 14.2 ten sam koniec miała porażka `taskRepointFailed`. 14.2 dodaje nowe, przejściowe przyczyny (30 s, kod wyjścia nowego), więc prawdopodobieństwo rośnie, a skutek (trwała utrata siatki) zostaje.

Najmniejsza zmiana reguły: rozdziel przyczyny porażki rollbacku.
- Trwałe (`noExe`, `sameVersion`, `invalidCurrentVersion`, `noTaskName`, `notInstalled`): okres próbny się kończy, plik jest kasowany, jak dziś.
- Przejściowe (`taskRepointFailed`, `startFailed`, `newSupervisorExited`, `newSupervisorTimeout`): okres próbny trwa, plik zostaje, licznik wraca do `limit − 1`, więc następny nieudany start ponawia rollback. Górny limit prób rollbacku (np. 3) i dopiero po nim koniec okresu próbnego. Dopisz do planu 14.2 i 14.3 jeden wspólny test.

### A2. Kod 0 w okresie próbnym jest „celowy”: siatka bezpieczeństwa znika dla klasy zwykłych błędów (high)

Jednostki: 14.4 (reguła „celowy koniec”) i 14.3 (plik zostaje bez zmiany licznika).

Tekst: „kod 0, `AlreadyRunning` (3) i `ConfigInvalid` (6) w okresie próbnym nie są nieudanym startem … Supervisor kończy się wtedy tym kodem … plik próby zostaje”. Uzasadnienie: „0: dziecko zamknięte celowo, np. przy końcu sesji”.

Fakty z kodu: `App.xaml` ma `ShutdownMode="OnMainWindowClose"`, więc każde zamknięcie okna shella bez jawnego kodu daje kod 0. Błędy startu shella mają kody 5 i 11 (`ShellStartFailure`, `ExitAfterFailure`), ale każda inna ścieżka, w której okno shella się zamyka (wyjątek w inicjalizacji okna obsłużony przez handler dispatchera, zamknięcie Alt+F4 z klawiatury pilota, błąd w nowej wersji zamykający okno), kończy proces kodem 0.

Sekwencja:
1. Wersja X+1 ma błąd, który zamyka okno shella 2 s po starcie. Kod wyjścia 0, brak gotowości.
2. Przed 14.4 (11.12) to nieudany start: trzy razy, potem rollback.
3. Po 14.4 supervisor kończy się kodem 0, zadanie się kończy, plik próby zostaje z licznikiem 0.
4. Przy każdym następnym logowaniu to samo: licznik nigdy nie rośnie, rollback nigdy nie nastąpi, Eliza ma pulpit przy każdym starcie.

Podobnie kod 3 w okresie próbnym: inny proces trzyma mutex (np. sierota po zabiciu supervisora, patrz A9), a supervisor się kończy bez restartu. Mniejsze ryzyko, ten sam skutek.

Najmniejsza zmiana reguły: kod 0 jest celowym końcem tylko wtedy, gdy supervisor dostał koniec sesji (`SessionEnding` / `WM_QUERYENDSESSION`) przed końcem dziecka; w każdym innym wypadku zostaje nieudanym startem (jak w 11.12). Dla kodu 3 dodaj licznik: celowy koniec 3 w okresie próbnym nie liczy się do trzech, ale supervisor nie kończy się od razu; czeka najwyżej `HandoffObservationTimeout` i próbuje jeszcze raz (jedna próba), dopiero potem kończy się kodem 3.

### A3. Droga bez breakaway i pierwszy handoff ze starszej wersji zostawiają DW-356 otwarte (high, zależne od zachowania joba)

Jednostka: 14.2. Zależność: 14.3 (reguła „bez pliku swojej wersji pisze go przy starcie”).

Tekst: „Gdy job nie pozwala na breakaway … stary robi jeden zwykły start bez flagi (dzisiejsza droga) … a dalej obowiązuje obserwacja niżej.”

Problem: obserwacja trwa do chwili, gdy event istnieje, i wtedy stary kończy się kodem 0. DW-356 to śmierć nowego supervisora razem z instancją zadania po końcu starego. Tej śmierci obserwacja nie widzi, bo następuje po jej końcu. W drodze z breakaway to nie szkodzi (nowy jest poza jobem). W drodze bez breakaway obserwacja daje fałszywe zapewnienie: nowy jest w jobie, stary kończy się, instancja się kończy.

Drugi przypadek, ten sam skutek: pierwszy handoff z wersji sprzed 14.2 do wersji 14.2+. Wykonuje go stary kod (zwykły `Process.Start`, bez obserwacji, bez pliku próby). Jeśli job zabija nowego, zadanie wskazuje już na X+1, nie ma procesu i nie ma pliku próby. Po restarcie X+1 startuje bez okresu próbnego: zła wersja nie ma rollbacku, dobra nie ma nadzoru do następnego logowania. Reguła 14.3 „supervisor z `--rollback-to` bez pliku pisze go przy starcie” nie pomaga, bo nowy już nie żyje.

Najmniejsza zmiana reguły:
- W drodze `superviseBreakawayRefused` stary nie kończy się po dowodzie życia. Zostaje rodzicem: czeka na koniec procesu nowego supervisora i kończy się jego kodem (instancja zadania żyje, job żyje). Dopisz do Odrzuconych, dlaczego (obserwacja nie widzi śmierci po końcu starego).
- Dopisz jawnie „Ryzyko przyjęte”: pierwsza aktualizacja z wersji sprzed 14.2 idzie starym kodem i nie ma tych gwarancji; odbiór na UM760 sprawdza to ręcznie (proces nowego supervisora żyje po końcu instancji). Bez tego zdanie „DW-356, DW-357 zamknięte” jest za mocne.

### A4. Plik próby: niedopowiedziani właściciele i kolejność w failure paths (medium)

Jednostki: 14.2 (`Switch`, obserwacja, cofnięcie) i 14.3 (zapis i kasowanie pliku). Obie budują w jednej funkcji, a tekst opisuje plik w osobnym punkcie, więc każda może zinterpretować inaczej. Siedem konkretnych rozbieżności:

1. **Kasowanie pliku bez udanego cofnięcia zadania.** Tekst: „Stary cofa wtedy zadanie … (błąd cofnięcia to `superviseTaskRestoreFailed`), usuwa plik próby z handoffu i restartuje”. Przy błędzie cofnięcia zadanie zostaje na X+1, a plik jest skasowany. Przykład: `newSupervisorTimeout` (nowy supervisor tylko wolno startuje), potem błąd COM przy cofnięciu. Po restarcie Windows zadanie startuje X+1 bez okresu próbnego; jeśli dziecko X+1 jest złe, restartuje się pod backoffem bez końca, a z zachowanym plikiem trzeci nieudany start cofnąłby je do X. Reguła: plik kasuje się tylko po udanym cofnięciu zadania; przy błędzie cofnięcia plik zostaje.
2. **`Switch` jest wspólny dla handoffu i rollbacku** (tekst 14.2: „handoff i rollback dzielą ten krok”). Implementator 14.3 może wstawić „zapisz plik przed przepięciem” do `Switch`. Wtedy rollback X+1 → N pisze plik `{version: N, rollbackTo: X+1}`, a N po restarcie Windows wraca do złej wersji. Tekst zakazuje tego tylko pośrednio („stary supervisor w handoffie pisze plik”). Dopisz: zapis dotyczy wyłącznie planu z `RollbackTo`; rollback nigdy nie pisze pliku.
3. **Handoff z supervisora, który sam jest w okresie próbnym** (ręczne `--apply-version X+2`, gdy dziecko X+1 już działa i odbiera żądanie, ale jeszcze nie zgłosiło gotowości). Zapis `{X+2, rollbackTo X+1}` nadpisuje `{X+1, rollbackTo N}`. Po porażce X+2 stary kasuje plik: próba X+1 zginęła, a rollback X+2 → X+1 wraca do wersji, która nigdy nie była gotowa. Reguła: plik handoffu zapamiętuje poprzednią zawartość i po porażce ją przywraca; albo handoff w okresie próbnym zachowuje `rollbackTo` wcześniejszej próby.
4. **Wspólna nazwa pliku tymczasowego.** `AtomicFile` pisze do `<ścieżka>.tmp`. Stary i nowy supervisor żyją razem do 30 s i oba mogą pisać `probation.json` (stary: kasowanie i przywracanie; nowy: licznik + 1). Dopisz: odczyt i kasowanie tolerują brak pliku; zapis ma `.tmp` z pidem albo ponawia przy `IOException`.
5. **Błąd kasowania po pierwszej gotowości.** Tekst nie mówi, co dzieje się, gdy `Delete` rzuci. Plik zostaje z `version` równą bieżącej, więc po następnym restarcie Windows ustabilizowana wersja wraca do okresu próbnego, a trzy zwykłe porażki startu (np. WebView2 po logowaniu) odrzucą ją na stałe i cofną. Reguła: nieudane kasowanie to `superviseProbationDeleteFailed` i ponowienie przy każdym starcie; supervisor, który zgłosił gotowość, nie czyta pliku jako próby (flaga `ReadyOnce` zapisana w pliku albo zapis „pustego” stanu zamiast kasowania).
6. **Przejściowa blokada odczytu.** „Plik, którego nie da się przeczytać” daje `superviseProbationUnreadable` i brak okresu próbnego na cały przebieg (plik czytany raz). Antywirus albo indeksator przy logowaniu daje `IOException` na zdrowym pliku, a supervisor traci siatkę (DW-328 wraca). Reguła: trzy odczyty w odstępie 200 ms przed uznaniem pliku za nieczytelny; nieczytelny plik nie jest kasowany przy starcie.
7. **„Plik jest zapisany od nowa”, gdy flaga i plik mają różne `rollbackTo`.** Licznik z poprzedniego pliku czy 0? Dwie jednostki zbudują różnie (14.3 test „licznik z pliku bieżącej wersji” sprzeczny z „od nowa”). Reguła: licznik pochodzi z pliku tylko wtedy, gdy `rollbackTo` pliku jest równe fladze; inaczej 0.

Dopisz do AD-17 jedną tabelę „kto pisze i kto kasuje plik w każdej ścieżce” (handoff udany, handoff nieudany z cofnięciem i bez, rollback udany i nieudany, pierwsza gotowość, kod 0/3/6, wersja starsza niż 14.3 po którejkolwiek stronie).

### A5. DW-376 nie jest zamknięte dla ścieżki Updatera w typowym przypadku (medium)

Jednostka: 14.4 (reguły (a) i (b) usuwania wpisu).

Tekst: reguła (a) usuwa wpisy `configErrors` tylko wtedy, gdy dziecko supervisora poza próbą (tego, do którego wrócono) też ustawi `ConfigBlocked`. Reguła (b) usuwa wpis wersji, gdy ta sama wersja zgłosi gotowość.

Sekwencja (przypadek z DW-376: zły `update.repo`):
1. Założenie (przykład z samego DW-376): config ze złym `update.repo` jest błędem configu dla X+1 (kod czyta `config.Settings.Update.Repo`), a N go przyjmuje, bo walidacja jest nowsza albo inna.
2. Ręczne `--apply-version X+1`, config ze złym `update.repo`: X+1 ma `ConfigBlocked`, trzy nieudane starty, rollback, wpis `configErrors`.
3. N przyjmuje config. N zgłasza gotowość, nie ustawia `ConfigBlocked`. Reguła (a) się nie uruchamia. Reguła (b) usuwa tylko wpis N (którego nie ma).
4. Autor poprawia config. Wpis X+1 zostaje. `UpdateOffer.Decide` zwraca `Rejected` dla X+1 na zawsze, a `VersionCleanup` kasuje katalog X+1 jako odrzucony. To jest dokładnie skarga z DW-376 („Updater już nigdy nie zaoferuje N+1”); zostaje jedyna droga ręczna (`--apply-version` ignoruje listę, ale potrzebuje świeżo rozpakowanego katalogu).

Dodatkowo: gdy N jest starsze niż 14.4, nie ustawi `ConfigBlocked` nigdy, więc (a) nie działa dla pierwszej aktualizacji do 14.4+.

Najmniejsza zmiana reguły: dopisz regułę (c): pierwsza gotowość każdej wersji ≥ 14.4 usuwa wpisy `configErrors`, których `rejectedAt` jest wcześniejsze niż najnowszy `LastWriteTime` plików w `config\` (config zmieniony po odrzuceniu: ponowna próba ma sens). Supervisor nie czyta configu, tylko czas zapisu plików, więc AD-2 zostaje.

### A6. `RejectedVersions.Add` zachowuje pierwszy wpis, a nowe reguły zależą od `reason` (medium)

Jednostki: 14.4 (`reason: configErrors`) i istniejący `Add` (z 11.12), który „nie dodaje drugi raz i zachowuje pierwszy wpis”.

Sekwencje:
- Wpis `notReady` istnieje (autor zastosował X+1 ręcznie, wersja jest naprawdę zła). Później to samo X+1 pada przez config: nowy `reason` ginie, więc (a) go nie usunie, mimo że w tym przebiegu winien jest config.
- Wpis `configErrors` istnieje. Autor stosuje X+1 ręcznie po poprawce configu, X+1 pada z innego powodu (`notReady`): wpis zostaje `configErrors`. Przy następnym błędzie configu w N reguła (a) usuwa wpis i Updater znów oferuje wersję, która naprawdę nie startuje.

Najmniejsza zmiana reguły: ponowne odrzucenie zastępuje wpis (`reason`, `failedStarts`, `rejectedAt`); `notReady` nie jest nadpisywane przez `configErrors` (gorszy powód wygrywa). Dopisz to do 14.4 i do testów `RejectedVersionsTests`.

### A7. Wyjątek w nowym porcie zabija supervisora (medium-low)

Jednostki: 14.2 (obserwacja: otwarcie eventu, `CreateProcess`, zabicie) i 14.3 / 14.4 (plik próby: `Read`, `Delete`; drugi event).

Tekst pokrywa tylko błąd zapisu pliku (`superviseProbationWriteFailed`), nieczytelny plik i błąd cofnięcia zadania. `SupervisorRun.RunAsync` nie ma ogólnego `catch`; `SuperviseMode` łapie wyjątek, loguje `superviseFailed` i kończy proces kodem 1. Wyjątek z `Delete` pliku próby, `OpenExisting` eventu (`UnauthorizedAccessException`), `P/Invoke` `CreateProcess` albo utworzenia drugiego eventu (`ConfigBlocked`) kończy supervisora: dziecko nie startuje, Eliza ma pulpit do następnego logowania.

Najmniejsza zmiana reguły: jedno zdanie w AD-17: „Żadna operacja na pliku próby, na eventach i na obserwacji nie rzuca poza `Switch` i `Cleanup`: wyjątek to wpis `warn` i traktowanie jak brak (brak dowodu życia, brak pliku, brak eventu `ConfigBlocked`)”. Utworzenie `ConfigBlocked` może zawieść bez zabijania supervisora (wtedy start z błędem configu to `notReady`).

### A8. Odświeżenie hooka: niezgodność wpisu i AD, szew predykatu, szum w logu (medium-low)

Jednostki: 14.6 (odświeżenie) i istniejący `HookWatchdog` / `InputHub` / `TracingInputTarget`.

1. **Wpis 14.6 sprzeczny z AD.** `verify` wpisu 6: „ponownie rejestrowany … z wpisem `inputHookReregistered` z nowym powodem”. AD-8: „Udane odświeżenie nie pisze wpisu”. Dev wykonujący AD oblewa `verify`, dev wykonujący `verify` łamie AD. Winston ma to wpisać pod `Open`; Epic Lead uruchamia Sofię (przepis 14.1). Popraw `verify` wpisu 6.
2. **Szew predykatu.** „Cel nie ma wpisu trzymanego klawisza ani połkniętego przycisku myszy” wymaga nowej metody `IInputTarget` (obok `IsKeyboardHoldSilent`). Wpisy klawiatury należą do `InputHolds` (jedyny właściciel), połknięte przyciski myszy do `PointerInput`. Dwie jednostki dodadzą dwie różne metody albo zapomną o `TracingInputTarget`. Reguła: jedna metoda, zdefiniowana jako zaprzeczenie zbioru, który czyści `ResetHookState` (wpisy klawiatury, czekający `long`, połknięte przyciski myszy; pad poza zbiorem).
3. **Powtarzająca się porażka.** `ReinstallHooks` zgłasza `Report(MouseHook, …)` przy każdej porażce. Hook myszy, który nie da się zainstalować (degradacja jest dozwolona, AD-8), daje `inputHubError` co 10 s bez końca (ok. 8 600 wpisów na dobę, poziom `error`). Reguła: jeden wpis na przejście w porażkę, jak `clipCursor` w `PointerInput`.
4. **Zegar „od ostatniej rejestracji”.** Niedopowiedziane, czy start huba i `silentHold` zerują zegar odświeżenia. Reguła: każda udana rejestracja (start, `silentHold`, odświeżenie) zeruje zegar.
5. **Kolejność w łańcuchu hooków.** Każde odświeżenie wstawia nasz hook na początek łańcucha LL, przed hookami innych procesów (Moonlight po starcie streamu). Zachowanie względem cudzych hooków zmienia się co 10 s. Dopisz do AD-8 „Ryzyko przyjęte” albo test w odbiorze.

### A9. Obserwacja: porażka deterministyczna nie jest pamiętana; wyścig po zabiciu (low)

Jednostka: 14.2.

- Handoff do wersji, która deterministycznie nie wstaje (np. kod 10 przed logiem), kończy się `newSupervisorExited` i restartem X. Nic nie zapisuje porażki, a Updater dalej oferuje tę wersję. Każde OK Elizy daje do 30 s pulpitu i ten sam wynik. Reguła: dwa kolejne nieudane handoffy do tej samej wersji dopisują wpis `reason: handoffFailed` (nowa wartość, tolerowana przez stary `Parse`).
- Po `newSupervisorTimeout` stary zabija nowego bez drzewa. Jeśli nowy utworzył event w chwili między ostatnim sprawdzeniem a zabiciem, zdążył wystartować dziecko: sierota trzyma mutex, stary restartuje X, dziecko X dostaje kod 3 i (poza próbą) supervisor kończy się kodem 3, a sierota działa bez nadzoru. Okno bardzo małe. Reguła: po zabiciu sprawdź event jeszcze raz; jeśli istniał, zabij także dzieci nowego (drzewo).

---

## Sprawdzone i bez dziury

- **Wersja sprzed 14.3 po drugiej stronie.** Plik pozostawiony przez 14.3+ po powrocie do N < 14.3 jest ignorowany przez N i „nieaktualny z nazwy wersji” dla każdego późniejszego supervisora, który ma inną bieżącą wersję. Kasuje go przy starcie. Jedyny wyjątek to ta sama nazwa wersji (A4, p. 5).
- **Wersja sprzed 14.4 czyta listę.** Stary `Parse` nie waliduje `reason`; `VersionCleanup` nie zależy od `reason`. Wpis `configErrors` nie psuje N.
- **Wyścig na `rejected-versions.json`.** Stary X+1 pisze listę przed `Switch`; N czyta ją dopiero po starcie. Zapisy nie nakładają się. Czytelnik (Updater) widzi plik atomowo dzięki `File.Move(overwrite)`; przy rzadkim `IOException` odczytu Updater nie oferuje niczego tego dnia (`rejected is null`), co jest bezpieczne.
- **Kolejność zapis pliku → przepięcie → start → obserwacja → kasowanie.** Restart Windows w dowolnym punkcie zostawia spójny stan (plik jest przed przepięciem; nieaktualny plik ginie przy starcie X). Jedyna luka to A4 p. 1.
- **Obserwacja a wersje bez eventu.** Wersje bez eventu gotowości (< 11.11) nie mogą być celem handoffu ani rollbacku (porażka po 30 s, A1 przejściowa); wersje bez `--rollback-to` kończą się kodem 2 i też są porażką, co jest poprawne.
- **120 s a `ConfigBlocked`.** Dziecko z błędem configu ustawia `ConfigBlocked` w kilka sekund; 120 s zostaje dla dziecka, które nie dochodzi do snapshotu. `ConfigBlocked` i gotowość wykluczają się, bo bootstrap snapshot ma stały `configErrors`, a configu się nie przeładowuje w locie (brak `FileSystemWatcher` w `Config`).
- **Odświeżenie a `silentHold` i `ResetHookState`.** Wątek Input jest jeden, więc sprawdzenie „brak wpisów” i podmiana hooków są atomowe względem callbacku. Nowy hook przed zdjęciem starego nie zostawia luki. Brak `ResetHookState` przy odświeżeniu jest poprawny, bo cel jest ten sam i bez wpisów.

## Rozbieżności spine ↔ wpisy epiki (do przekazania Sofii)

- Wpis 4, `verify`: „… `ConfigInvalid` w okresie próbnym nie zapisuje wersji do listy odrzuconych”. AD-17: błąd configu daje rollback i wpis `configErrors`. Popraw `verify` na „nie kończy próby kodem celowym, daje rollback z `reason: configErrors`, a wpis znika według (a), (b) (i (c) z A5)”.
- Wpis 6, `verify`: patrz A8 p. 1.
- Wpis 2, `verify`: „nowy supervisor żywy po oknie daje dzisiejszy udany handoff”. Dopisz przypadek `superviseBreakawayRefused` i zachowanie z A3.

## Poza zakresem 14.x, ale warte decyzji

- DW-325 (wersja zgłasza gotowość i potem pada): pętla restartu co kilka sekund bez rollbacku zostaje. Spine to przyznaje.
- 14.10: `DisableProcessWindowsGhosting` zostawia zawieszony shell jako okno na wierzchu. Produkt nie ma wykrywania zawieszonego wątku UI shella, więc Home daje Action, ale nic nie kończy dziecka; supervisor restartuje tylko po końcu procesu. Reguła na później: shell niereagujący dłużej niż próg kończy dziecko (`IsHungAppWindow` jako wyzwalacz restartu, nie jako klasyfikacja okna; AD-15 zostaje).
