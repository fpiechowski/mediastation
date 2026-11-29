# Przegląd rubryki i konfliktów: zmiana szkieletu architektury, wpis 14.1

Recenzent: niezależny (rubric walker + conflict check). Kopia robocza: worktree `grainy-deer`, tylko odczyt. Maszyna nie była sprawdzana (przegląd nie opiera się na żadnym pomiarze na maszynie). Data: 2026-11-29.
Zakres: `git diff -U0 34eeec28` (AD-8, AD-15, AD-17, frontmatter). Numery linii dotyczą obecnego pliku `architecture-mediastation.md` (994 linie, wszystkie CRLF).
Wymagania: wpis `id = 1` w `tickets.toml` (punkty (1)–(6)), plan wpisu 1 (Intent, Boundaries, Acceptance Criteria), EXPERIENCE.md.
Nie uruchamiano testów, buildów ani kontroli. Kod czytano tylko do odczytu.

## Werdykt

Zmiana spełnia rubrykę: sześć decyzji ma regułę z datą, `(auto)`, DW i wpisem budującym, zdanie DW-328 zniknęło, zdanie DW-325 zostało, a zachowania „must not change” epiki stoją. Są jednak jedna sprzeczność z EXPERIENCE i z samym AD-8 (Home nad duchem), kilka luk, w których dwa niezależne zespoły zbudują coś innego, i dwie niezgodności z plikami wpisów kodu (6 i 4), które muszą trafić pod `Open`. Nic nie jest krytyczne.

## 1. Rubryka: punkty (1)–(6)

| Pkt | DW | Wpis | Miejsce w szkielecie | Znacznik | Ocena |
| --- | --- | --- | --- | --- | --- |
| (1) start poza jobem | DW-356 | 14.2 | AD-17 l. 826 | `[decyzja 2026-11-29 (auto), Winston, wpis 14.1, DW-356, DW-357; buduje 14.2]` (l. 825) | tak |
| (2) obserwacja nowego supervisora | DW-357 | 14.2 | AD-17 l. 827–830 | ten sam znacznik | tak |
| (3) okres próbny po restarcie Windows | DW-328 | 14.3 | AD-17 l. 832–837 | `[decyzja 2026-11-29 (auto), Winston, wpis 14.1, DW-328; buduje 14.3]` | tak |
| (4) kody wyjścia i błąd configu | DW-376 | 14.4 | AD-17 l. 838–843 | `[… DW-376; buduje 14.4]` | tak |
| (5) hook zdjęty bez trzymanego klawisza | DW-333 | 14.6 | AD-8 l. 374–377 | `[… odświeżenie: decyzja 2026-11-29 (auto), Winston, wpis 14.1, DW-333; buduje 14.6]` | tak |
| (6) okno-duch `dwm` | DW-31 | 14.10 | AD-8 l. 416–418, AD-15 l. 776 | AD-8: `[… DW-31; buduje 14.10]`; AD-15: `[2026-11-29 (auto), wpis 14.1, DW-31]` | tak (AD-15 bez „Winston” i bez „buduje 14.10”, patrz L2) |

Pozostałe punkty rubryki:

- Zdanie „Restart Windows w okresie próbnym gubi `--rollback-to` (DW-328)”: `grep` zwraca brak wyniku (exit 1). Zastąpione zdaniem o pliku próby (l. 831, koniec). Tak.
- Zdanie DW-325 („Wersja, która zgłasza gotowość i potem pada, nie wraca do poprzedniej (DW-325)”): jest, l. 831, ostatnie zdanie. Tak.
- `Prevents` AD-8 (l. 356) i AD-17 (l. 818) mają nowe pozycje z datą, `(auto)`, wpisem 14.1 i DW. Tak.
- Wiersz „data root” (l. 847) dostał `probation.json` z odnośnikiem do wpisu 14.3. Tak.
- Frontmatter `updated: '2026-11-29'`. CRLF zachowane we wszystkich 994 liniach. Tak.
- Odwołania wewnętrzne („Start i obserwacja nowego supervisora”, „Plik próby”, „Kody wyjścia i błąd configu w okresie próbnym”, „Watchdog hooka”, „Zawieszony shell bez okna-ducha”) mają nagłówki w tekście. Tak.

## 2. Sprawdzenie z kodem (tylko odczyt)

Zgodne z tekstem:

- `HookWatchdog.cs`: `WM_TIMER` co 500 ms (`InputHub.HookWatchdogPeriodMs`), `HookSilenceMs` = 3000 (`InputPolicy.cs:108`), `ReinstallHooks` stawia nowy hook przed zdjęciem starego w jednym handlerze, `ResetHookState` zrzuca wpisy klawiatury i połknięte przyciski myszy (pad zostaje), wpis `inputHookReregistered {reason, keyboardHook, mouseHook}` na `warn`. Tekst l. 374–375 to wiernie opisuje.
- `SupervisorHandoffPlatform.StartSupervisor` używa `Process.Start` bez `CREATE_BREAKAWAY_FROM_JOB`; `CreateSupervisorStartInfo` zdejmuje `MEDIASTATION_SUPERVISOR_PID`. Opis „dzisiejsza droga” zgadza się.
- `SuperviseMode.Start` tworzy `NamedReadinessEvent` w `Task.Run`, po `install.json`, po logu i przed `SupervisorRun.RunAsync`. Zdanie „istniejący event znaczy: nowy przeszedł `install.json` i log” jest prawdziwe. Event żyje przez cały czas supervisora (jedno `using`), więc stary może go odpytywać bez ryzyka, że zniknie między startami dziecka.
- `ExitCode.ConfigInvalid` = 6 zwracają tylko tryby bez ekranu błędu (`--calibrate-input`, `--smoke`). Zdanie „6: tryb główny go nie zwraca” jest prawdziwe.
- `SupervisorBackoff.ShouldRestart`: celowe końce poza okresem próbnym to 0, 2, 3, 6, 10. Szkielet ma w okresie próbnym 0, 3, 6 celowe, a 2 i 10 jako nieudany start. To świadoma różnica i jest opisana.
- `RejectedVersions.Parse` przyjmuje dowolny `reason`, więc stary Updater i stary supervisor czytają wpis `configErrors` bez błędu. Zgodność wstecz jest zachowana.
- `Updater` czyta listę przy każdej decyzji (`ReadRejected()` w `UpdateOffer.Decide`), więc usunięcie wpisu działa bez restartu. Nieczytelna lista daje „brak oferty” (`RejectedUnreadable`).
- `ShellBridge.LogSnapshotPublished` ma bramkę `_pageReady && snapshot.ConfigErrors.Count == 0`; symetryczny `ConfigBlocked` (niepusty `configErrors`) mieści się w tym samym miejscu.

Rozbieżności kod ↔ tekst: brak istotnych. `IHandoffPort.StartSupervisor` zwraca dziś `int` (pid), a obserwacja potrzebuje uchwytu procesu. To zmiana portu, którą buduje 14.2 (patrz M5).

## 3. Konflikty (kontrola sprzeczności)

### 3a. Z EXPERIENCE.md

- **K1 (high).** Szkielet l. 418: „**Ryzyko przyjęte:** zawieszone okno innego procesu (Edge, Moonlight) dostaje ducha, więc Home z pilota nad nim nie daje Action, dopóki to okno znów nie odpowie.”
  EXPERIENCE l. 268: „**Klawisz Home** — zawsze połykany przez MediaStation, zawsze ratuje: … Działa też przy zerwanym CDP i nad obcym oknem (tylko Home z pilota).” Podobnie l. 142: „Tylko Home z pilota jest przechwytywany i pokazuje ekran główny.”
  To sprzeczność z gwarancją UX („zawsze”). Winston nie może zmienić EXPERIENCE, więc musi ją nazwać pod `Open` dla Sally. Dziś w szkielecie tego śladu nie ma.
- Brak innych sprzeczności z EXPERIENCE. Sprawdzono: ekran błędu konfiguracji (l. 50, 70, 165), przycisk aktualizacji (l. 101, 158–160), komunikat po rollbacku (l. 74, 160, 431), „Home zawsze ratuje” (l. 132, 268). Uwaga bez sprzeczności: w okresie próbnym ekran błędu configu żyje do zabicia dziecka (milisekundy). EXPERIENCE opisuje ekran „do autora”. Warto dopisać jedno zdanie, że w okresie próbnym autor czyta przyczynę z logu (`configError`, `superviseChildConfigBlocked`), a nie z ekranu.

### 3b. Z innymi AD i starszymi zdaniami

- **K1 (ciąg dalszy, ta sama sprzeczność wewnątrz AD-8).** Szkielet l. 412: „**Wyjątek:** Home z urządzenia `remote` jest połykany i daje `home` nad dowolnym oknem (S6, S9).” Szkielet l. 419: „… nad obcym oknem klawisze przechodzą bez Action, Home z `remote` działa.” Nowe l. 416 mówi, że duch nad zawieszonym oknem innego procesu to okno obce, a l. 418, że Home nad nim nie daje Action. Dwie reguły w jednej sekcji mówią co innego o tym samym oknie. Sens wyjaśnia dopiero zdanie, którego nie ma: hook nie dostaje klawisza, bo duch należy do procesu systemowego (UIPI), więc bramka nigdy nie ocenia klawisza.
- **K2 (medium).** Szkielet l. 831 (starsza notatka 11.11): „Jeśli nowa wersja 3 razy z rzędu nie zgłosi gotowości, supervisor robi rollback … **Zła wersja nie jest ponownie proponowana.**” Szkielet l. 842: „Updater nie pomija wersji usuniętej z listy, więc **znów ją oferuje**.” Pierwsze zdanie jest bezwarunkowe i nowa reguła je łamie dla wpisów `configErrors` oraz dla wersji z gotowością (b).
- **K3 (low).** AD-2 l. 120: „… restartuje dziecko po awarii z backoffem i wykonuje przełączenie wersji z rollbackiem (AD-17). **Nie ma żadnej innej logiki.**” Supervisor dostaje teraz plik próby, drugi event, obserwację procesu i edycję listy odrzuconych. To dalej mieści się w „przełączeniu wersji”, ale zdanie „żadnej innej logiki” staje się mniej prawdziwe. Wystarczy odnośnik do AD-17.
- **K4 (low).** Szkielet l. 831 jest akapitem oznaczonym `[zbudowane, ticket 11.12, 2026-11-26 (auto)]`, a zawiera teraz stan docelowy: `reason: "notReady" | "configErrors"` (bez „od 14.4”) i kody celowe 0/3/6. Część zdań ma „od wpisu 14.x”, część nie. Plan wpisu 1 wymaga: „Zdanie o obecnym kodzie, który jeszcze go nie ma, mówi, który wpis go zmienia”. Czytelnik znacznika „zbudowane” może uznać `configErrors` za istniejące.
- Bez sprzeczności: AD-11 l. 625 („Błąd konfiguracji daje czytelny ekran błędu w shellu, a nie crash”; zabicie przez supervisora w okresie próbnym to kontrolowane zabicie, nie crash), AD-13 l. 702 (kod 6 to tryb `--smoke`, zgodnie z l. 839), AD-10 l. 596 „Przerwa MediaStation” (obserwacja zaczyna się po końcu starego dziecka i trwa ms przy sukcesie; dłużej tylko przy porażce), AD-15 l. 773–776 (klasyfikacja okien się nie zmienia), data root l. 853 („Akcja zadania zostaje … bez flag” zgadza się z l. 832), l. 854 (nazwy obiektów jądra z `pid`; `ConfigBlocked` ma ten sam wzorzec), AD-5 (kolejność mute → minimize nie jest ruszona).

## 4. „Must not change” epiki

| Zachowanie | Stan |
| --- | --- |
| Handoff przy udanym starcie nowej wersji | Stoi. Sukces to event istniejący przed końcem procesu nowego; stary kończy się kodem 0 jak dziś. Dochodzi tylko oczekiwanie do pojawienia się eventu. |
| Rollback po 3 nieudanych startach | Stoi dla wszystkiego poza kodami 0, 3, 6 i `ConfigBlocked`. Te dwa wyjątki to świadoma decyzja (4); uzasadnienie dla kodu 0 (wylogowanie nie liczy się jako porażka) jest dobre. Patrz L3. |
| Adopcja żywych aplikacji po restarcie | Stoi. Zabicie przy `ConfigBlocked` i przy `newSupervisorTimeout` dotyczy tylko procesu (bez drzewa); stary restartuje bieżącą wersję, która adoptuje. |
| Kolejność mute → minimize przy Home (AD-5) | Nie ruszona. Nowy tekst AD-8 nie zmienia kolejności komend Home. |

## 5. Ryzyko rozjazdu przy niezależnej budowie

Dwa zespoły zbudują to samo tam, gdzie tekst ma nazwy, liczby i właściciela: `HandoffObservationTimeout` = 30 s, nazwy eventów, `probation.json {schemaVersion, version, rollbackTo, failedStarts}`, `HookRefreshMs` = 10 000, kody, nazwy wpisów logu, wpisy `reason`. Rozjadą się tam, gdzie brakuje nazwy, liczby albo kolejności: patrz M5, M6 i L5–L8 niżej.

## 6. Ustalenia

Ważność: critical, high, medium, low. Brak ustaleń critical.

### H1 (high) — Home nad duchem: sprzeczność z EXPERIENCE l. 268 i z AD-8 l. 412, 419
Lokalizacja: szkielet l. 418 (nowe), l. 412 i 419 (stare); EXPERIENCE l. 142, 268.
Problem: patrz K1. Dodatkowo skutek dla użytkownika jest cichy: przy zawieszonym Edge albo Moonlight z duchem Home trafia do Windows i otwiera przeglądarkę domyślną, czyli objaw DW-31 zostaje dla okien aplikacji (Done when 3 epiki mówi tylko o shellu, więc zakres jest zgodny, ale tekst tego nie mówi).
Poprawka:
1. W l. 412 po „nad dowolnym oknem” dopisz: „z wyjątkiem okna-ducha `dwm`, którego hook nie widzi (zdanie niżej)”.
2. W l. 419 podobny dopisek przy „Home z `remote` działa”.
3. W l. 418 zamień treść na: „… hook nie dostaje klawisza (duch należy do procesu systemowego), więc Home trafia do Windows i może otworzyć przeglądarkę domyślną; wyjątek Home z l. wyżej tego nie obejmuje”.
4. Pod `Open` w handoffie: Sally ma poprawić EXPERIENCE l. 268 („zawsze” → „poza zawieszonym oknem aplikacji”); Epic Lead uruchamia Sally przed odbiorem.

### M1 (medium) — wpisy kodu 6 i 4 nie zgadzają się z nowymi regułami (zakres → `Open`)
Lokalizacja: `tickets.toml` l. 101 (verify wpisu 6) i plik liścia `bug-watchdog-wykrywa-hook-…md` (kryterium 1, Boundaries); szkielet l. 376, 840–841.
Problem:
- Wpis 6: verify i kryterium 1 wymagają wpisu `inputHookReregistered` z „nowym powodem”, a Boundaries: „ponowna rejestracja nie zostawia trzymanego klawisza ani oczekującego `long` (reset stanu jak dziś)”. Szkielet l. 376 mówi odwrotnie: „Udane odświeżenie nie pisze wpisu” i „Odświeżenie nie woła `ResetHookState`”. Test „pada na kodzie przed poprawką” musi więc patrzeć na liczbę wywołań rejestracji, nie na log.
- Wpis 4: nowy sygnał `ConfigBlocked` dziecka dotyka `ShellBridge`, `CompositionRoot` i `SupervisedChild`. Żaden z tych plików nie jest w `references` wpisu 4. Kryterium 3 liścia (`--apply-version` + gotowość) działa dzięki (b), ale scenariusz (a) nie ma kryterium.
- Wpis 10: kryterium 3 liścia wymienia testy bramki (`ForegroundGateTests` z oknem „nie odpowiada”) dla drogi „duch jako okno zarządzane”. Winston ją odrzucił; zostaje test portu `DisableProcessWindowsGhosting`.
Poprawka: w handoffie pod `Open` wypisz trzy wpisy (4, 6, 10) z konkretną zmianą kryteriów; Epic Lead uruchamia Sofię przed ich startem (reguła planu). W szkielecie dopisz do l. 376 jedno zdanie o obserwowalności: „Dowód odświeżenia to liczba wywołań ponownej rejestracji i brak wpisu, nie wpis logu”.

### M2 (medium) — ścieżka „breakaway odmówiony” nie jest objęta obserwacją
Lokalizacja: szkielet l. 826–828.
Cytat: „Gdy job nie pozwala na breakaway (…), stary robi jeden zwykły start bez flagi (dzisiejsza droga) … a dalej obowiązuje obserwacja niżej.” Obserwacja kończy się, gdy event istnieje; potem stary kończy się kodem 0 i dopiero koniec instancji zadania może zabić nowego (to jest sedno DW-356). Stary tego nie zobaczy, bo już nie żyje.
Skutek: w tej ścieżce DW-356 zostaje otwarte, a tekst sugeruje, że jest pokryte.
Poprawka: zamień „a dalej obowiązuje obserwacja niżej” na zdanie o ryzyku: „W tej ścieżce DW-356 zostaje: obserwacja kończy się przed końcem instancji zadania i nie widzi zabicia przez job. Ryzyko przyjęte (zbiorczy odbiór UM760 2026-11-29 nie zgłosił śmierci); `superviseBreakawayRefused` w logu to sygnał do odbioru.”

### M3 (medium) — czyszczenie `configErrors` nie działa przy powrocie do wersji sprzed 14.4 i może zgubić listę
Lokalizacja: szkielet l. 840, 842.
Cytaty: „Dziecko starsze niż 14.4 go nie ustawia…” i „(a) supervisor poza okresem próbnym, którego dziecko ustawi `ConfigBlocked`, usuwa z listy …”.
Problem 1: wersja powrotu jest z definicji starsza. Przy pierwszym skoku do wersji z 14.4 celem rollbacku jest wersja bez 14.4. Jej dziecko nie ustawia `ConfigBlocked`, jej supervisor nie czyści listy, a jej Updater pomija wersję ze wpisem `configErrors` na zawsze. Objaw DW-376 zostaje w pierwszym skoku. Tekst o tym milczy.
Problem 2: `ReadRejected` zwraca pustą listę, gdy plik jest nieczytelny. Reguła (a) i (b) nie mówi, kiedy zapisywać. Naiwna budowa „odczyt, filtr, zapis” nadpisze nieczytelny plik pustą listą i zgubi wpisy `notReady`.
Poprawka: dopisz „(a) i (b) działają od wersji z 14.4; po powrocie do starszej wersji wpis zostaje do następnego wydania albo do ręcznego usunięcia” oraz „Zapis tylko wtedy, gdy coś usunięto; lista nieczytelna zostaje nietknięta (`rejectedVersionsUnreadable`)”. Nazwij też wpis logu dla (b), na przykład ten sam `superviseRejectCleared` z `reason: "ready"`.

### M4 (medium) — starsze zdanie „Zła wersja nie jest ponownie proponowana”
Lokalizacja: szkielet l. 831 (11.11) kontra l. 842.
Poprawka: po „Zła wersja nie jest ponownie proponowana” dopisz „(poza wpisem `configErrors`, który znika, punkt „Kody wyjścia i błąd configu w okresie próbnym”)”.

### M5 (medium) — luki własności i kolejności między 14.2 i 14.3
Lokalizacja: szkielet l. 829, 833–835.
- Reguła porażki w 14.2 mówi: „usuwa plik próby z handoffu”. Plik buduje dopiero 14.3 (`after` 2 → 3). Ani 14.2 (nie ma pliku), ani 14.3 (reguła stoi w punkcie 14.2) nie jest wskazane jako właściciel. Poprawka: „(od wpisu 14.3)” w l. 829.
- „Usunięcie” (l. 835) wymienia „nieudany handoff (stary supervisor po cofnięciu zadania)”. Przy `taskRepointFailed` zadanie nie było przepięte, więc nie ma cofnięcia, a plik z l. 833 („pisze plik … przed przepięciem zadania”) został zapisany. Plik zostaje do `superviseProbationStale` przy następnym starcie. Poprawka: „każda porażka handoffu po zapisie pliku usuwa plik”.
- Flaga i plik z różnym `rollbackTo`: „wygrywa flaga i plik jest zapisany od nowa”. Brak odpowiedzi, czy licznik z pliku zostaje. Dwie budowy dadzą 0 albo wartość z pliku. Poprawka: „z licznikiem z pliku bieżącej wersji”.
- `IHandoffPort.StartSupervisor` zwraca dziś pid. Obserwacja potrzebuje uchwytu procesu (czekanie na koniec) i `OpenProcess` po `CreateProcess`. Nie nazwano zmiany portu ani właściciela konstanty `HandoffObservationTimeout` (Core, jak `RollbackPolicy.ReadinessTimeout`?). Poprawka: jedno zdanie o portach (start zwraca uchwyt, obserwacja przez port, czas przez `TimeProvider`).

### M6 (medium) — odświeżenie hooka: brakujące nazwy i szum w logu przy porażce
Lokalizacja: szkielet l. 376.
- „cel nie ma wpisu trzymanego klawisza ani połkniętego przycisku myszy”: „cel” to `IInputTarget`, ale pytanie do celu nie ma nazwy (dziś jest `IsKeyboardHoldSilent`). Dwie budowy nazwą je inaczej. Poprawka: nazwij zapytanie (na przykład `HasHookState`) i miejsce stałej `HookRefreshMs` (`InputPolicy`, obok `HookSilenceMs`).
- „Udane odświeżenie nie pisze wpisu, bo wpis co 10 s byłby szumem”, ale „porażka nowego hooka daje `inputHubError`”. Przy stałej porażce `SetWindowsHookEx` ten wpis pojawi się co ok. 10 s do końca procesu (`Report` w `InputHub` nie ma deduplikacji, w odróżnieniu od `GamepadPoller`, który pisze „jeden wpis na przejście”). Poprawka: „`inputHubError` raz na przejście w porażkę; kolejna próba co `HookRefreshMs`”.

### L1 (low) — „zbudowane” a stan docelowy
Patrz K4. Poprawka: dodaj „(od wpisu 14.4)” przy `reason: "configErrors"` w l. 831 oraz „(od wpisu 14.2)” przy nowych powodach porażki handoffu w l. 824.

### L2 (low) — znacznik AD-15 niepełny
Lokalizacja: l. 776. Jest `[2026-11-29 (auto), wpis 14.1, DW-31]`. Plan wymaga stylu AD-17: dopisz „Winston” i „buduje 14.10” (wpis 14.10 zmienia tylko test klasyfikacji ducha, nie kod).

### L3 (low) — kod 0 w okresie próbnym: zapisz kompromis
Lokalizacja: l. 839. Uzasadnienie jest dobre: wylogowanie albo restart kończy dziecko kodem 0 i nie może liczyć się jako porażka. Cena: wersja, która przez błąd kończy się kodem 0 przy starcie (na przykład zamknięcie ostatniego okna WPF), nie wraca do poprzedniej, a zadanie jej nie restartuje. Poprawka: jedno zdanie pod „Odrzucone” albo „Ryzyko przyjęte” z tym kompromisem.

### L4 (low) — `DisableProcessWindowsGhosting`: nazwy i zakres
Lokalizacja: l. 416. „okno błędu startu” nie jest zdefiniowane nigdzie w szkielecie (kod ma okno dialogowe przy `ShellStartFailed` bez supervisora). „przez port platformy” bez nazwy portu. „Proces trybu głównego (dziecko pod supervisorem i start bez supervisora)”: nie mówi, że `--supervise`, `--apply-version`, `--smoke` i `--calibrate-input` go nie wołają (nie mają okien shella). Poprawka: nazwij port i wyjaśnij zakres jednym zdaniem. Dopisz też do `Binds` AD-8 punkt startu procesu (CompositionRoot).

### L5 (low) — dowód dla fizycznego pilota bez ducha
Lokalizacja: l. 416 („Dowód”). Zdanie „zawieszony shell bez ducha dał `keyEnter`, `foregroundGate {managed: true}` i `action` przy każdym naciśnięciu” pochodzi z wstrzykniętego `Enter` (plan S10, l. 55: „wstrzyknięcie z procesu o niższym poziomie integralności może blokować UIPI”). Dla fizycznego pilota bez ducha dowodu nie ma. Poprawka: dopisz „niezweryfikowane dla fizycznego pilota; sprawdza odbiór epiki na UM760”.

### L6 (low) — wyścig przy `newSupervisorTimeout`
Lokalizacja: l. 829. „stary zabija tylko proces nowego, który nie ma jeszcze dziecka”: jeśli event powstanie w chwili sprawdzenia, nowy zdąży wystartować dziecko, a zabicie samego procesu zostawi je osierocone (i trzyma mutex, więc następny start bieżącej wersji da kod 3 i stary supervisor skończy się bez nadzoru). Szansa mała (okno 30 s). Poprawka: po zabiciu stary sprawdza event jeszcze raz; gdy istnieje, traktuje to jako porażkę i zabija też drzewo albo ponawia obserwację.

### L7 (low) — walidacja pliku próby
Lokalizacja: l. 834, 836. Dopisz: `rollbackTo` różne od `version` jest niepoprawne (`PlanRollback` i tak odmówi z `sameVersion`), porównanie wersji bez rozróżniania wielkości liter (jak `RejectedVersions.Contains`), a plik nieczytelny razem z poprawną flagą `--rollback-to` jest zapisany od nowa.

### L8 (low) — styl
Nowe zdania w l. 825–843 są długie i często mają dwa polecenia w jednym zdaniu (ASD-STE100: jedno polecenie na zdanie). Nie blokuje; poprawka przy następnej edycji tych punktów.

## 7. Co przekazać pod `Open` w handoffie (lista kontrolna)

1. Sally: EXPERIENCE l. 268 i 142 („zawsze”, „nad obcym oknem”) kontra H1; zdanie o ekranie błędu configu w okresie próbnym.
2. Sofia: przegląd wpisów 4, 6 i 10 (M1), plus wpis 2 (port `IHandoffPort`, M5) i wpis 3 (własność usuwania pliku, M5).
3. Odbiór epiki na UM760: ścieżka „breakaway odmówiony” (M2), fizyczny pilot przy zawieszonym shellu bez ducha (L5), restart Windows w okresie próbnym, powrót do wersji sprzed 14.4 przy błędzie configu (M3).
