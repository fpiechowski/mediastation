# Recenzja (rubryka + walidacja sprzeczności): D1 retro epic-daily-use i R2 retro epic-netflix-player

- Data: 2026-11-30 (auto). Recenzent niezależny (rubryka „good spine”, `bmad-architecture`). Ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series).
- Zakres: niezatwierdzony `git diff` spine'u `architecture-mediastation.md` i `deferred-work.md`. Spine: AD-7 (l. 265), AD-9 „Zmiana ekranu” (l. 532), AD-13 „Hotfix drivera” (l. 672), AD-15 „Zmiana ekranu” (l. 780–786), AD-17 `Prevents` (l. 827), „Pobranie wyprzedza sprawdzenie” (l. 830–834), „Start poza jobem zadania” (l. 840), „Łańcuch czekających supervisorów” (l. 847–855), „Odczyt” (l. 859), tabela Deferred (l. 1026). Rejestr: DW-40 (l. 421), DW-356 (l. 3931), DW-392 (l. 4289, 4291, 4295), DW-397 (l. 4343), nowy DW-401 (l. 4376–4383).
- Uwaga: w czasie recenzji zmieniła się l. 780 (dopisek „klasa .NET, nie komponent SystemEvents”). Recenzja dotyczy tekstu po tej zmianie.
- Źródła: retro epic-daily-use (A4b, B10, B11, B16, B21, D1, lista odbioru punkty 1, 2 i 9), plan odbioru epic-daily-use (Q2: plan l. 295, wynik l. 312), retro epic-netflix-player (A2a, A5c, R2), EXPERIENCE.md (l. 101, 158, 160), `.memlog.md` (wpisy 2026-11-30). Kod: `SupervisorRun.cs` (`StartProbationAsync` l. 516–556, `TryRollbackAsync`, `TryHandoffAsync`, `EndAfterSwitchAsync` l. 963–980, `SwitchAsync`), `ProbationFile.cs` (`ProbationStart.Resolve` l. 112–132), `SuperviseMode.cs` (l. 50, 59), `Updater.cs` (`Check` l. 85–117, `Download` l. 119–181, `CheckCoreAsync` l. 248–293), `DisplayChangeReporter.cs`, `DisplayLayout.cs`, `Win32DisplayLayoutReader.cs`, `SystemEventsDisplayChangeSource.cs`, `WindowOskPort.cs` (l. 279, 342–425), `CompositionRoot.cs` (l. 439–481), `web/page/runtime/runtime.ts` (l. 81–84, 155–181, 248–270), `web/page/runtime/screen.ts` (tik l. 113–118), `tools/install.ps1` (l. 159–160), `Orchestrator.Update.cs` (`OnInstallUpdate`).
- Bez testów, bez uruchomienia aplikacji, bez kontroli na żywo.

## Werdykt

**Przyjąć po poprawkach.** Brak ustaleń krytycznych i wysokich. Każde wymaganie D1 i R2 trafiło do spine'u. Nazwy wpisów i pola zgadzają się z kodem, poza drobnymi różnicami w L1. Decyzja o łańcuchu czekających supervisorów ma właściciela (DW-401, `backlog po MVP`) i jest spójna z DW-392, DW-397 i DW-356.

Główne słabości:

- `Prevents` AD-17 obiecuje łańcuch „z granicą”, a reguła nie daje granicy, którą produkt sam egzekwuje (M1).
- AD-2 i główne zdanie handoffu dalej opisują jednego supervisora, który kończy się po handoffie (M2).
- Droga zmiany ekranu do portu OSK omija Orchestratora, a spine nie nazywa tego wyjątku od AD-3 i AD-4 (M3).
- Łańcuch nie jest zestawiony z regułą „Koniec sesji Windows” (M4).
- Wpis `displayChanged` jest słabą wyrocznią odbioru, a spine zgubił porównanie z ekranem z retro (M5).
- Warunek powrotu DW-392 nie jest widoczny w logu i nikt go nie pilnuje (M6).

Razem: 6 średnich, 11 niskich.

## Rubryka (good spine)

| Pytanie | Ocena |
| --- | --- |
| Reguły zmienionych AD są egzekwowalne | Tak dla wpisów logu (nazwy i pola, „nowe pole to poprawka AD”, l. 786), dla Updatera (l. 831–833) i dla `superviseProbationResumed` (l. 859). Częściowo dla łańcucha: granica zależy od zdarzenia spoza produktu (M1), a warunek powrotu DW-392 nie jest widoczny w logu (M6). |
| Reguła zapobiega rozjazdowi z `Prevents` | „handoff po odmowie breakaway, który kończy job ...”: tak (czekanie trzyma job). „łańcuch ... bez granicy i bez właściciela”: właściciel jest, granica nie jest regułą produktu (M1). |
| Nic w Deferred nie pozwala rozjechać się dwóm jednostkom | Tak dziś: wszystkie wersje od 14.2 czekają tak samo. Przyszła zmiana z DW-401 („korzeń przejmuje czekanie”) to protokół między wersjami. Wiersz Deferred nie wymaga zgodności z łańcuchem mieszanym (L9). |
| Tekst ratyfikuje kod | Tak w głównych twierdzeniach (sekcja „Zgodność z kodem”). Różnice: kształt `foreground`, `null` zamiast braku klucza, znaczenie `seq` (L1); nienazwane wpisy porażki (L2); wiersz tabeli AD-7 (L3); `LastTaskResult` przy końcu sesji (M4). |
| Wymagania wejść trafiły do spine'u | D1: wszystkie. R2: zdanie AD-7 i zdanie AD-13 tak; P6 i dwie propozycje rekordów decyzji nie (L10). Wynik DW-392 z Q2: tak. |
| Brak sprzeczności z EXPERIENCE i innymi AD | EXPERIENCE: brak sprzeczności („żywe aplikacje zostają w tle” to skutek czekania; brak ekranu „uruchom ponownie komputer”). AD-2 i l. 838: sprzeczność w brzmieniu (M2). AD-3 i AD-4: wyjątek bez nazwy (M3). AD-17 „Koniec sesji Windows”: brak zestawienia (M4). AD-10, AD-13, AD-16, reguła sprzątania i plik próby: zgodne (sekcja „Info”). |
| `deferred-work.md` spójny ze spine'em | Właściciele i statusy zgodne. Waga DW-401 nie odnosi się do reguły wzrostu z DW-397 (L8). DW-40 ma dalej `location: AD-1` (L8). |
| Styl (krótkie zdania, jedno znaczenie słowa) | Większość nowych zdań jest krótka. Kilka zdań ma 3–6 członów (L11). Słowo „ogniwo” ma dwa znaczenia (L5). Jeden wątek ma dwie nazwy (M5). |

## Zgodność z kodem dziś

- **`superviseProbationResumed`.** `ProbationStart.Resolve` daje `Resumed: true` tylko bez poprawnej flagi i z plikiem bieżącej wersji (`ProbationFile.cs:129-130`). `StartProbationAsync` pisze wpis `info` z `version`, `rollbackTo`, `failedStarts` przy `Resumed && IsActive` (`SupervisorRun.cs:542-548`). Spine l. 859 jest zgodny z kodem.
- **Updater.** `Check` przy trwającym sprawdzeniu albo pobraniu pisze `updateCheckSkipped {reason: busy}` (`Updater.cs:116`; także po `Dispose`). `Download` anuluje sprawdzenie i pisze `updateCheckCancelled {reason: download}` (l. 134–145, 177–180). Anulowane zapytanie nie daje `updateCheckFailed` (l. 261). Oferta po anulowaniu daje `updateCheckDropped {version, reason: download|disposed}` bez `UpdateAvailable` (l. 285–289). Drugie `Download` daje `UpdateDownloadFailed` z `busy` (l. 171–175). Orchestrator ignoruje `InstallUpdate` w `downloading` (`installUpdateIgnored`), więc EXPERIENCE l. 101 („OK ignorowane w trakcie pobierania”) zostaje prawdą. Spine l. 830–834 jest zgodny z kodem (uwaga językowa w L6).
- **Łańcuch.** `EndAfterSwitchAsync` (`SupervisorRun.cs:963-980`): przy `Breakaway` zwraca 0. Inaczej pisze `superviseHandoffWaiting {supervisorPid}`, czeka na koniec następcy i zwraca jego kod. Błąd czekania daje `error superviseHandoffWaitFailed {supervisorPid}` i kod 1. `SuperviseMode.cs:59` kończy proces tym kodem. Handoff i rollback dzielą tę drogę (l. 860, 955). Spine l. 849 jest zgodny z kodem (wyjątek: koniec sesji, M4).
- **Zadanie.** `install.ps1:159-160`: bez limitu czasu, `MultipleInstances IgnoreNew`, bez restartu po porażce. Zdanie „Eliza widzi pulpit do następnego logowania” (l. 852) jest więc prawdziwe przy przesłance DW-356.
- **Zmiana ekranu.** `SystemEventsDisplayChangeSource` subskrybuje `SystemEvents.DisplaySettingsChanged`. `DisplayChangeReporter.OnChanged` woła najpierw `WindowOskPort.DisplayChanged` (kolejka portu), potem `BeginInvoke` odczytu na `app.Dispatcher` z priorytetem `Background` (`CompositionRoot.cs:466-472`). Port OSK używa tego samego dispatchera z priorytetem `Normal` (`CompositionRoot.cs:446`). `OnDisplayChanged` przelicza tylko otwarte i używalne pokazanie i pisze `oskRepositioned {showId}` (`src: osk`, `WindowOskPort.cs:416-425`). Wyjątek z `Reposition` łapie `Drain` jako `error oskCommandFailed` (l. 376–379). Spine l. 532 i l. 780–785 są zgodne z kodem (różnice w L1, L2).
- **`ringRecovered`.** `runtime.ts:82-84` wysyła fakt tylko przy `during` równym `action` albo `tick`. `during = 'action'` obejmuje tylko `driver.onAction` (l. 169–175). `during = 'tick'` obejmuje tylko tik z `setInterval` (`runtime.ts:261-267`, `screen.ts:113-118`). Sprawdzenie ekranu po mutacji nie ma znacznika. Nowe pierwsze zdanie AD-7 (l. 265) jest zgodne z kodem.

## Pokrycie wejść

| Wejście | Wymaganie | Gdzie w spine'ie | Stan |
| --- | --- | --- | --- |
| D1, A4b, B21 | `superviseProbationResumed` z polami | AD-17 „Odczyt”, l. 859 (już też „Wznowienie”, l. 876) | jest |
| D1, A4b | `updateCheckCancelled`, `updateCheckDropped` | AD-17, l. 832 (plus `updateCheckSkipped`, l. 831) | jest |
| D1, A4b | `displayChanged` z polami `seq`, `monitor`, `shellDpi`, `shell`, `foreground`, `shellCovers`, `foregroundCovers` | AD-15, l. 783 (plus `error`) | jest; różnice w L1 |
| D1, A4b | `oskRepositioned` | AD-9, l. 532 | jest |
| D1, B16 | seria zdarzeń, wpis sprzed zmiany rozmiaru | AD-15, l. 784 | jest jako ryzyko; brak porównania z ekranem (M5) |
| D1, B10 | błąd czekania | AD-17, l. 849 | jest |
| D1, B11, DW-392, DW-397, Q2 | decyzja z właścicielem | AD-17, l. 847–855; DW-401; Deferred l. 1026 | jest; granica i warunek powrotu słabe (M1, M6) |
| R2, A5c | AD-7 w brzmieniu kodu | AD-7, l. 265 | jest; wiersz tabeli l. 283 bez zmiany (L3) |
| R2, A2a | `repeat` i `ringRecovered` tylko z wydaniem Core | AD-13, l. 672 | jest (uwaga L7) |
| R2 | P6 i dwie propozycje rekordów decyzji | brak | tylko `.memlog.md` „(Open)” (L10) |

## Ustalenia

### M1 (średni) — l. 827 (`Prevents`), l. 850–851: reguła nie daje granicy, którą obiecuje `Prevents`

- **Problem.** `Prevents` mówi, że AD-17 zapobiega łańcuchowi „bez granicy”. Reguła mówi: „W MVP nie ma limitu liczby ogniw”, a łańcuch kończy koniec sesji Windows. Produkt nie wywołuje końca sesji. Uśpienie i wybudzenie nie kończą sesji. Restart zależy od autora, bo polityka Windows Update jest poza produktem (AD-13, „Podział z autorem”). Łańcuch może więc trwać tygodnie i mieć tyle ogniw, ile przełączeń wersji było w tym czasie. Koszt ogniwa (pamięć) jest niezmierzony (DW-401). Kod nie ma też żadnego sygnału, który pokaże długość łańcucha w logu.
- **Poprawka.** W `Prevents` zmienić tekst na: „łańcuch czekających supervisorów bez zapisanej granicy, kosztu i właściciela”. W punkcie „Granica” dopisać: „Uśpienie nie kończy sesji. Restart Windows zależy od autora (AD-13, „Podział z autorem”), więc łańcuch może trwać wiele dni. Długość łańcucha pokazuje liczba procesów `MediaStation.exe --supervise` albo liczba wpisów `superviseHandoffWaiting` od logowania.” Gdy autor chce granicy egzekwowanej przez produkt, to decyzja DW-401, nie tej zmiany.

### M2 (średni) — l. 120 (AD-2), l. 838, l. 842, l. 885: główne zdania dalej opisują jednego supervisora, który kończy się po handoffie

- **Problem.** AD-2 mówi: „Jedyny dodatkowy proces to ten sam exe w trybie `--supervise`”. Główne zdanie handoffu (l. 838) mówi: „uruchamia nowego supervisora ... i sam się kończy” oraz „kończy się kodem 0 dopiero po dowodzie życia”. Na UM760 każda aktualizacja idzie drogą z odmową (l. 840), więc stary supervisor nigdy się nie kończy. Działa kilka procesów `--supervise` z różnych katalogów wersji. Plan odbioru (Q2, l. 295) oczekiwał „Po 5 min działa jeden supervisor”, a wynik to 2. Ten sam rozjazd ma l. 885: „Na dysku zostają bieżąca i poprzednia wersja”, a łańcuch trzyma więcej katalogów.
- **Poprawka.** AD-2, l. 120, dopisać: „Po odmowie breakaway działa kilka procesów `--supervise` naraz: bieżący i czekające (AD-17, „Łańcuch czekających supervisorów”). Czekający supervisor tylko czeka na następcę.” L. 838: zamienić „i sam się kończy” na „i sam się kończy, a po odmowie breakaway czeka na koniec nowego (punkt „Łańcuch czekających supervisorów”; na UM760 to droga każdej aktualizacji)”. L. 885: dopisać „oraz katalogi wersji, których exe żyje (łańcuch czekających supervisorów)”.

### M3 (średni) — l. 532 (AD-9), l. 780–782 (AD-15): droga zmiany ekranu omija Orchestratora bez nazwanego wyjątku od AD-3 i AD-4

- **Problem.** AD-3 (l. 141) mówi: „Wszystko inne trafia do Orchestratora jako Event, Action albo Intent ... a z niego wychodzi jako Command”. AD-4 (l. 152) mówi: wykonawca „nie wywołuje innych wykonawców”. Kod i nowy tekst dają drogę: `SystemEvents.DisplaySettingsChanged` → `DisplayChangeReporter` (kod App) → `WindowOskPort.DisplayChanged` (port wykonawcy OSK). Ta droga nie ma Eventu ani Command. Skutek jest mały (tylko położenie i rozmiar okna OSK). Spine nie mówi jednak, że to wyjątek, ani gdzie wyjątek się kończy. Następny agent może powołać się na ten punkt i podać zdarzenie systemowe wprost do innego wykonawcy, np. do WindowManagera dla okna kiosku.
- **Poprawka.** W AD-15, punkt „Zmiana ekranu”, dopisać punkt „Droga”: „App podaje zdarzenie wprost do portu OSK, bez Orchestratora. To wyjątek od AD-3: przeliczenie zmienia tylko położenie i rozmiar okna OSK, a nie stan sesji, widoczność, Z-order ani foreground. Reporter to kod App (`CompositionRoot`), a nie wykonawca, więc AD-4 zostaje. Każda inna reakcja na zmianę ekranu (okno kiosku, shell, tryb wejścia) idzie jako Event do Orchestratora, a jej brak to poprawka tego AD.”

### M4 (średni) — l. 849–852 wobec l. 871 („Koniec sesji Windows”, „Kolejność zamykania”): łańcuch nie jest zestawiony z końcem sesji

- **Problem.** Każdy supervisor w łańcuchu ustawia sobie poziom `0x3FF` przed pierwszym startem dziecka, więc ma go też każdy czekający. Kolejność zapytań między procesami z tym samym poziomem nie jest określona. Argument l. 871 („supervisor dostaje sygnał przed zapytaniem dziecka albo kończy się przed dzieckiem”) zakłada jednego supervisora. Z łańcuchem korzeń może dostać zapytanie pierwszy i skończyć się kodem 0 z WPF. Przy przesłance DW-356 koniec korzenia kończy wtedy job, a z nim bieżącego supervisora i dziecko, zanim bieżący supervisor dostanie swoje zapytanie. Skutki:
  - Zwykle bezpiecznie: zabity supervisor nic nie zapisuje, a plik próby zostaje z tym samym licznikiem.
  - Mały wyścig: bieżący supervisor w okresie próbnym zobaczy koniec dziecka przed własnym końcem i bez sygnału zapisze nieudany start.
  - Zdanie „Korzeń łańcucha kończy się więc kodem ostatniego supervisora (`LastTaskResult`)” (l. 849) nie jest prawdą przy końcu sesji: korzeń kończy się wtedy kodem 0 z WPF.
- **Poprawka.** W punkcie „Łańcuch czekających supervisorów” dopisać punkt „Koniec sesji z łańcuchem”: „Każde ogniwo ma poziom `0x3FF`, a kolejność zapytań między nimi nie jest określona. Gdy korzeń skończy się pierwszy i przesłanka DW-356 jest prawdziwa, job kończy bieżącego supervisora razem z dzieckiem. Plik próby zostaje wtedy bez zmiany. Wyjątek to wyścig, w którym bieżący supervisor zobaczy koniec dziecka przed własnym końcem i policzy nieudany start (ryzyko przyjęte, pomiar w DW-401). Przy końcu sesji korzeń kończy się kodem 0 z WPF, a nie kodem następcy.” W l. 849 dopisać „poza końcem sesji Windows”. W DW-401 (Krok 1) dopisać ten przypadek do pomiaru.

### M5 (średni) — l. 783–784 (AD-15): `displayChanged` to słaba wyrocznia odbioru, a spine zgubił porównanie z ekranem

- **Problem.** Spine mówi: „Odbiór czyta więc ostatni wpis serii” i przyznaje, że wpis może być sprzed zmiany rozmiaru okien. Warunek „zawiera” daje wtedy fałszywe `true`: po zmianie 3840×2160 → 1920×1080 stary prostokąt shella zawiera nowy, mniejszy monitor, więc `shellCovers: true`, choć okno może potem nie pokryć ekranu. Po zmianie w drugą stronę ten sam stary prostokąt daje fałszywe `false`. Retro (lista odbioru, punkt 9) kazało porównać ostatni wpis serii z tym, co widać na ekranie. Spine i aktualizacja DW-40 (l. 421: „czyta ostatni wpis serii według tych reguł”) tego nie przenoszą. Spine nie mówi też, co to jest „seria”, ani w jakiej kolejności przychodzą `oskRepositioned` i `displayChanged`. AD-9 nazywa ten wątek „wątkiem okna”, a AD-15 „wątkiem UI shella”, choć to jeden dispatcher.
- **Poprawka.** W l. 784 dopisać: „Wpis nie jest sam dowodem. Odbiór porównuje ostatni wpis serii z obrazem na ekranie. `true` po zmniejszeniu rozdzielczości może pochodzić z prostokąta sprzed zmiany. Seria to wpisy `displayChanged` bez przerwy dłuższej niż 5 s.” W l. 781 dopisać: „Port OSK i odczyt biegną w jednym wątku UI (`app.Dispatcher`): przeliczenie OSK z priorytetem `Normal`, odczyt z `Background`. Dlatego `oskRepositioned` jednego zdarzenia stoi w logu przed jego `displayChanged`.” Użyć jednej nazwy wątku w AD-9 i AD-15. W DW-40 dopisać to samo zdanie o porównaniu z ekranem.

### M6 (średni) — l. 853, l. 1026, DW-392 (l. 4295), DW-401 (l. 4381): warunek powrotu DW-392 nie jest widoczny w logu i nikt go nie pilnuje

- **Problem.** DW-392 wraca, „gdy log pokaże `superviseHandoff {breakaway: true}` supervisora z zadania”. Wpis `superviseHandoff` nie mówi, czy supervisor przyszedł z zadania. Pochodzenie procesu nie jest w logu (AD-17, l. 907: `Win32_Process.ParentProcessId`, bez `parentPid` w logu). Ręczny start z konsoli też pisze do logu data rootu użytkownika i może dać `breakaway: true`. Właściciel DW-392 i DW-401 to `backlog po MVP`, więc nikt nie czyta pola `breakaway` przy następnej aktualizacji. DW-401 czeka na `live_checks = true`, a odbiór użytkownika (`fp-acceptance`) jest poza przełącznikiem (AGENTS.md, „Acceptance and verification”). Pomiar może więc odbyć się wcześniej.
- **Poprawka.** Nazwać obserwację, którą da się sprawdzić: „wpis `superviseHandoff {breakaway: true}` w logu data rootu użytkownika (`%LOCALAPPDATA%\MediaStation\logs`), gdy korzeń procesów `--supervise` ma za rodzica usługę Harmonogramu zadań (`Win32_Process.ParentProcessId`)”. Nazwać, kto to czyta: „każdy następny odbiór na UM760, który robi handoff, czyta pole `breakaway` i liczy procesy `--supervise`”. W DW-401, Krok 1, dopisać: „albo punkt następnego odbioru użytkownika na UM760 (`fp-acceptance`, poza przełącznikiem `live_checks`)”.

### L1 (niski) — l. 783: pola `displayChanged` a kod

- `foreground` jest płaski: `{hwnd, pid, left, top, width, height}` (`DisplayLayout.cs:63-79`). Spine mówi „`hwnd` i `pid` ... i jego prostokąt”, więc czytelnik może szukać `foreground.rect`.
- Gdy prostokąta okna na pierwszym planie nie da się przeczytać, cztery klucze prostokąta nie występują. Nie mają wartości `null`, jak mówi spine.
- Przy nieudanym odczycie (`error`) pola `shellCovers` i `foregroundCovers` mają wartość `false`, a nie `null`.
- `seq` rośnie w `ReadAndLog` (`DisplayChangeReporter.cs:90`). To numer wpisu, a nie zdarzenia. Zdarzenie zgubione z `displayChangeReportFailed` nie dostaje numeru, więc luka w `seq` go nie pokaże.
- **Poprawka.** „`seq` (numer wpisu `displayChanged` w procesie App, od 1)”. „`foreground` ma pola `hwnd`, `pid`, `left`, `top`, `width` i `height` na jednym poziomie. Bez czytelnego prostokąta cztery ostatnie pola nie występują.” „Przy nieudanym odczycie `monitor`, `shellDpi`, `shell` i `foreground` mają wartość `null`, a `shellCovers` i `foregroundCovers` wartość `false`.”

### L2 (niski) — l. 532, l. 785, l. 832: wpisy porażki bez nazwy

- `warn displayChangeHandlerFailed {error}` (`SystemEventsDisplayChangeSource.cs:60`) nie jest na liście „Porażki”.
- `displayChangeSourceFailed` ma `src: app` (`CompositionRoot.cs:43, 480`), a dwa inne wpisy mają `src: window`. Spine tego nie mówi.
- Wyjątek z `Reposition` to `error oskCommandFailed` (`WindowOskPort.cs:378`). Spine mówi tylko „kolejka loguje go jak każdą inną pozycję”.
- `warn updateCheckCancelFailed` (`Updater.cs:143`) nie ma nazwy w AD-17.
- **Poprawka.** Dopisać te cztery nazwy z poziomem i `src`.

### L3 (niski) — l. 265, l. 283 (AD-7): wiersz tabeli dalej szerszy niż kod; zdanie powtórzone

- Wiersz tabeli komunikatów (l. 283) mówi dalej „po udanym `recover` silnika fokusu”. To ten sam błąd, który A5c poprawił w punkcie l. 265.
- Punkt l. 265 mówi teraz trzy razy, że inny moment nie daje faktu: w pierwszym zdaniu, w nowym drugim zdaniu i w zdaniu „[zbudowane, ticket 13.13]”. Ostatnie zdanie podaje inny powód („driver woła `recover` tylko w `onAction` i `onTick`”). Kod odrzuca inne momenty w PageRuntime przez `during`, także gdy driver zawoła `recover` gdzie indziej.
- **Poprawka.** L. 283: „po udanym `recover` w obsłudze `action` albo w tiku runtime”. L. 265: usunąć zdanie „Udane odzyskanie w innym momencie nie daje faktu (punkt ... niżej)”. W zdaniu „[zbudowane, ticket 13.13]” zmienić powód na: „PageRuntime wysyła fakt tylko przy znanym momencie (`during`), więc `recover` w innym momencie nie daje faktu, także gdy driver go zawoła”.

### L4 (niski) — l. 848, l. 850–851: „każdy handoff wymaga OK Elizy”; co sprząta pierwsza gotowość

- Rollback dokłada ogniwo bez OK Elizy. Nieudana aktualizacja kosztuje więc dwa ogniwa: handoff i rollback. `--apply-version` autora też dokłada ogniwo. Sam pomiar Q2 szedł przez `--apply-version` (plan l. 295), a nie przez przycisk. L. 848 tego nie mówi.
- „jego pierwsza gotowość sprząta katalogi, które łańcuch trzymał” jest za szerokie. Sprzątanie usuwa tylko katalogi niższe od C (bez P) albo odrzucone. Wyższe nieodrzucone zostają (l. 885).
- **Poprawka.** L. 848: dopisać „(handoff przez `--apply-version`, ta sama droga co przycisk)”. L. 850: „Rośnie wolno: aktualizacja z Updatera wymaga OK Elizy, a Updater sprawdza raz na dobę. Rollback i `--apply-version` też dokładają ogniwo.” L. 851: „... sprząta te katalogi według reguły sprzątania (punkt niżej)”.

### L5 (niski, język) — l. 840, l. 849, l. 850, l. 852: niejasne i sprzeczne sformułowania

- l. 849: „Supervisor kończy czekanie tylko z końcem swojego następcy”, a następne zdanie podaje drugi koniec (błąd czekania). **Poprawka:** „Supervisor kończy czekanie z końcem następcy (kod następcy) albo z błędem czekania (kod 1).”
- l. 852: „Zgodnie z przesłanką DW-356 koniec korzenia kończy job” brzmi jak fakt, a l. 854 mówi, że to niesprawdzone. **Poprawka:** „Gdy przesłanka DW-356 jest prawdziwa, koniec korzenia kończy job ...”.
- l. 850 definiuje „ogniwo” jako proces i katalog, a l. 852 używa słowa dla samego procesu. To łamie zasadę „jedno znaczenie słowa”. **Poprawka:** ogniwo = czekający proces supervisora; katalog nazwać osobno („katalog ogniwa”).
- l. 852: „ogniwo tylko czeka, więc ryzyko przyjęte” nie podaje powodu. **Poprawka:** „Czekający proces nie ma innej pracy, więc ginie rzadko. Ryzyko przyjęte.”
- l. 840: „więc droga niżej to droga każdej aktualizacji” wskazuje drogę, którą opisuje dopiero następne zdanie. **Poprawka:** przenieść zdanie o UM760 za zdanie „Gdy nie pozwala ...” i napisać „ta droga”.

### L6 (niski, język) — l. 830: „najwyżej jedno sprawdzenie i jedno pobranie naraz”

- Zdanie można czytać tak, że sprawdzenie i pobranie biegną razem. Kod na to nie pozwala.
- **Poprawka.** „Sprawdzenie nie startuje w czasie pobrania, a pobranie anuluje trwające sprawdzenie. Drugie pobranie nie startuje.”

### L7 (niski) — l. 672 (AD-13): „build z `master`”

- „na buildzie z `master`” można czytać jako hotfix z `master`, którego ten sam punkt zabrania. Skutek takiego hotfixu jest też poważniejszy, niż mówi zdanie. PageRuntime z `master` rzuca przy `action` bez `repeat` (`runtime.ts:161`), więc na starszym Core każdy klawisz kończy się błędem.
- **Poprawka.** „... biegnie więc na wydaniu z tymi wpisami albo na pełnym buildzie z `master` (Core i page bundle razem), nigdy na hotfixie z `master`.”

### L8 (niski) — `deferred-work.md`: DW-401, DW-40

- DW-401 ma `severity: low`. DW-397 (l. 4338) mówi: „B11 i B13 rosną, gdy odbiór je potwierdzi”, a aktualizacja Sofii (l. 4342) mówi, że B11 ma wyższą wagę. DW-401 nie mówi, dlaczego waga nie rośnie. **Poprawka:** „severity: low (AD-17 przyjmuje łańcuch do końca sesji; była w DW-397: wyższa waga B11 po odbiorze Q2) ...”.
- DW-401, Krok 1, wariant „łańcuch dwóch supervisorów, w którym korzeń ginie”: na instalacji użytkownika ten pomiar może zamknąć Netflixa i Moonlight. Reguły kontroli AD-17 (l. 898–899) zabraniają ruszać zadania `MediaStation` i jego procesów. **Poprawka:** „... tylko w zadaniu testowym `MediaStation-Check-*` albo w odbiorze z użytkownikiem (`fp-acceptance`)”.
- DW-40 ma dalej `location: architecture-mediastation.md AD-1` (l. 406). Reguła jest teraz w AD-9 i AD-15. **Poprawka:** dopisać AD-9 i AD-15 w aktualizacji z 2026-11-30.
- Info: plik kończy się bez znaku nowej linii po DW-401 (diff: „No newline at end of file”).

### L9 (niski) — l. 1026 (Deferred): przyszły protokół między wersjami

- Wariant „korzeń przejmuje czekanie na następcę” wymaga protokołu między wersjami supervisora. Korzeń to wersja, która wystartowała przy logowaniu, więc łańcuch ma wersje mieszane. Wiersz nie wymaga zgodności z wersjami sprzed zmiany.
- **Poprawka.** Dopisać w wierszu: „Zmiana musi działać w łańcuchu z wersjami sprzed niej: ogniwo starszej wersji czeka dalej na swojego następcę.”

### L10 (niski) — R2: P6 i dwie propozycje rekordów decyzji

- R2 dał do tej samej sesji P6 i dwie propozycje z „Rekordy decyzji” retro epic-netflix-player. Spine ich nie ma. `.memlog.md` mówi tylko „poza tym briefem (Open)”.
- **Poprawka.** Handoff sesji Winstona ma je pod `Open` z właścicielem (Initiative Lead decyduje o sesji). Gdy zostają poza architekturą, retro epic-netflix-player albo `Notes` inicjatywy dostaje zapis z datą i `(auto)`.

### L11 (niski, język) — długie zdania

- l. 265, pierwsze zdanie: 4 człony. **Poprawka:** „Wysyła go PageRuntime (silnik fokusu, `recover`), a nie driver. PageRuntime wysyła go raz na każde udane odzyskanie w obsłudze komunikatu `action` albo w tiku runtime. Udane odzyskanie to ring z powrotem na elemencie; próba bez wyniku nie daje faktu.”
- l. 783, pierwsze zdanie: 7 pól z opisami w jednym zdaniu. **Poprawka:** lista punktowana, jedno pole w punkcie.
- l. 854, trzecie zdanie: dwa warunki i dwa skutki po średniku. **Poprawka:** dwa zdania „Gdy job żyje bez korzenia, ...”, „Gdy job ginie, ...”.
- DW-401 `reason`: ok. 10 członów w 6 zdaniach, Krok 2 z dwoma warunkami w jednym zdaniu. **Poprawka:** jeden warunek w zdaniu.

## Info (bez akcji)

- **AD-10.** Adopcja żywych aplikacji po handoffie (Q2: `appAdopted`, `appWindowAttached adopted=true`) działa bez zmiany reguł AD-10. Czekanie trzyma tylko job.
- **AD-16.** `ringRecovered` jest kontraktem z generatora. Zdanie AD-13 o wydaniu Core zgadza się z AD-16 i z regułą „Hotfix nie zmienia kontraktów”.
- **Reguła sprzątania (l. 885).** Osłona „nigdy katalog z exe żywego procesu (WMI)” obejmuje katalogi czekających. Zdanie l. 850 jest z nią zgodne (uwaga do l. 885 w M2).
- **Plik próby.** Łańcuch nie zmienia zapisu ani usunięcia pliku. Rollback z odmową usuwa plik przed czekaniem (`SupervisorRun.cs:858-860`), zgodnie z „Usunięcie”.
- **EXPERIENCE.** „żywe aplikacje zostają w tle” (l. 101) to skutek czekania. „Odrzucone: limit liczby ogniw” słusznie powołuje się na brak ekranu „uruchom ponownie komputer” w EXPERIENCE. Komunikat po rollbacku (l. 160) się nie zmienia.
- **Styl ogólny.** Nowe punkty AD-15 i AD-17 mają strukturę punktów z nagłówkami („Kolejność”, „Pola”, „Granica”). To ułatwia czytanie i odbiór.
