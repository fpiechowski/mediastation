# Walidacja intencji: wpis 14.1 (AD-8, AD-15, AD-17)

Data: 2026-11-29. Tryb: tylko lektura (bez testów, buildów i kontroli na żywo). Zmiana: `git diff` względem `34eeec28`.
Kryterium: czy zmieniony tekst jest sprzeczny (a) z EXPERIENCE.md albo (b) z innym AD lub starszym zdaniem spine'u. Reguły są też sprawdzone między sobą.
Numery linii dotyczą `architecture-mediastation.md` po zmianie, chyba że podano EXPERIENCE.

## Werdykt

sprzeczności: 8 (0 wysokich, 2 średnie, 6 niskich).

Ścieżka szczęśliwa (handoff, dowód życia, plik próby, kody 0/3/6, odświeżenie hooka, ghosting) jest spójna z AD-2, AD-5, AD-10, AD-11, AD-13 i AD-14. Sprzeczności leżą w kątach: rollback po porażce, właściciel zapisu pliku próby i niezmierzone twierdzenia podane jako reguła.

---

## S1. Porażka rollbacku a plik próby: trzy zdania dają dwa wyniki (średnia)

Cytaty:
- L830 („Porażka”): „Plik próby (od wpisu 14.3) idzie za regułą „Usunięcie” w punkcie „Plik próby”. W handoffie to `superviseHandoffFailed` z tym `reason`, a w rollbacku `superviseRollbackFailed` z tym `reason`.”
- L838 („Usunięcie”): „udany rollback (po przepięciu zadania), rollback odrzucony w planie (koniec okresu próbnego) i nieudany handoff po zapisie pliku, gdy zadanie wskazuje bieżącą wersję (przepięcie się nie udało albo cofnięcie się udało)”.
- L831 („Błąd rollbacku”): „Przyczyna przejściowa (`taskRepointFailed`, `startFailed`, `newSupervisorExited`, `newSupervisorTimeout`) zostawia okres próbny i plik próby z licznikiem na limicie”.

Sprzeczność:
- L830 odsyła rollback do reguły „Usunięcie”. „Usunięcie” nazywa tylko „nieudany handoff”. Rollback ma więc dwa czytania: usuń plik (jak handoff, gdy cofnięcie się udało) albo zostaw plik (L831).
- „udany rollback (po przepięciu zadania)” może znaczyć „zaraz po przepięciu”. `startFailed`, `newSupervisorExited` i `newSupervisorTimeout` zdarzają się po przepięciu. Plik byłby wtedy już usunięty, a L831 każe go zostawić z licznikiem na limicie. Bez pliku rollback nie ponowi się po restarcie Windows.

Naprawa:
- L838: zamień „udany rollback (po przepięciu zadania)” na „udany rollback (po dowodzie życia nowego supervisora)”.
- L838: dopisz zdanie „Nieudany rollback z przyczyną przejściową nie usuwa pliku (punkt „Błąd rollbacku”)”.
- L830: zamień „idzie za regułą „Usunięcie”” na „w handoffie idzie za regułą „Usunięcie”, a w rollbacku zostaje (punkt „Błąd rollbacku”)”.

## S2. „Plik piszą tylko dwa miejsca” a dwa dalsze zapisy (średnia)

Cytaty:
- L836: „plik piszą tylko dwa miejsca. (1) Handoff … (2) Supervisor z `--rollback-to` bez pliku swojej wersji … pisze go przy starcie.”
- L836 (kilka zdań dalej): „Każdy nieudany start w okresie próbnym zapisuje w pliku licznik + 1 przed backoffem albo rollbackiem.”
- L837 („Odczyt”): „Gdy flaga i plik mają różne `rollbackTo`, wygrywa flaga, licznik zaczyna się od 0, a plik jest zapisany od nowa.”

Sprzeczność: zapis licznika (każdy nieudany start) i zapis od nowa przy różnym `rollbackTo` to trzeci i czwarty zapis. Wpis 14.3 zbuduje wtedy albo dwa miejsca zapisu (i zgubi licznik), albo więcej miejsc bez reguły, kto je ma. To jest pytanie „kto pisze `probation.json`” z zadania.

Naprawa: zamień „plik piszą tylko dwa miejsca” na „plik tworzą tylko dwa miejsca: (1) … (2) …; zmienia go dalej tylko supervisor, który ma okres próbny: licznik + 1 przy nieudanym starcie i zapis od nowa przy różnym `rollbackTo` (punkt „Odczyt”)”. Potwierdź też, że supervisor z nieczytelnym plikiem i z `--rollback-to` zapisuje plik od nowa (dziś „Stan nieczytelny” tego nie mówi).

## S3. „Poza zakresem” a „Home zawsze ratuje” (niska; znana pozycja, ocena)

Cytaty:
- AD-8 L419: „Reguła „Home z `remote` nad dowolnym oknem” i EXPERIENCE („zawsze ratuje”) obejmują też ten przypadek, ale ta decyzja go nie buduje: to osobna luka (pod `Open` handoffu wpisu 14.1).”
- AD-8 L412: „Home z urządzenia `remote` jest połykany i daje `home` nad dowolnym oknem (S6, S9).” L420: „Home z `remote` działa.”
- EXPERIENCE L268: „zawsze połykany przez MediaStation, zawsze ratuje … Działa też przy zerwanym CDP i nad obcym oknem (tylko Home z pilota).” EXPERIENCE L132: „Klawisz Home zawsze ratuje.”

Ocena: sformułowanie jest uczciwe, ale nadal sprzeczne z literą. Reguła (L412, L420) i EXPERIENCE (L268, L132) nie mają wyjątku, a ten sam spine mówi, że przy duchu hook nie dostaje klawisza, więc Home nie działa. Luka istnieje tylko „pod `Open` handoffu”. Handoff nie jest trwałym miejscem, więc po wpisie 14.1 luka znika ze spine'u.

Naprawa:
- Dopisz lukę do „Otwarte pytania z miejscem rozstrzygnięcia” (Deferred) z numerem DW (nowy wpis DW, nie samo „handoff”).
- Dopisz do L412 i L420: „z wyjątkiem zawieszonego okna innego procesu z duchem `dwm` (AD-8, „Poza zakresem”, otwarta luka)”.
- W L419 zamień „obejmują też ten przypadek” na „wymagają tego przypadku”.
- Poproś Sally o dopisek w EXPERIENCE L268 i L132 („zawsze ratuje”, poza zawieszonym oknem innego procesu z duchem; otwarte).

## S4. „Shell nie ma ducha” podane jako fakt, a skutek niezmierzony (niska)

Cytaty:
- AD-15 L777: „Shell nie ma ducha (AD-8, „Zawieszony shell bez okna-ducha”)”.
- AD-8 L416: „Ta droga usuwa obie przyczyny z planu S10, bo obie wymagają ducha”.
- AD-8 L417: „Skutek `DisableProcessWindowsGhosting` na Windows 11 (UM760, build 26300) nie jest zmierzony” i „Mechanizm (UIPI wobec procesu `dwm`) nie jest potwierdzony”.

Sprzeczność: AD-15 i pierwsze zdanie L416 mówią o skutku jak o regule. L417 mówi, że skutek nie jest zmierzony i że decyzja może wrócić do Winstona. Spine używa znacznika `[ASSUMPTION]` dla takich zdań (np. L415).

Naprawa: w L777 zamień „Shell nie ma ducha” na „Shell nie ma ducha po `DisableProcessWindowsGhosting` [ASSUMPTION: skutek na Windows 11 niezmierzony, AD-8]”. W L416 zamień „usuwa obie przyczyny” na „ma usunąć obie przyczyny”.

## S5. Odświeżenie a ciche trzymanie: „bez warunku” i luka w „stanie hooka” (niska)

Cytaty:
- L376: „rejestruje oba hooki ponownie bez warunku, gdy od ostatniej rejestracji minęło `HookRefreshMs` = 10 000 ms, a cel nie ma stanu hooka” oraz „a taki stan należy do cichego trzymania”.
- L375: „wpis trzymanego klawisza bez zdarzenia hooka dłużej niż `HookSilenceMs` (3000 ms)” oraz „`ResetHookState` (wpisy klawiatury, czekający `long` i połknięte przyciski myszy, bez Actions; pad zostaje)”.

Sprzeczność:
- „bez warunku” i „a cel nie ma stanu hooka” to dwa przeciwne zdania w jednym.
- Stan hooka obejmuje połknięte przyciski myszy, a ciche trzymanie jest zdefiniowane dla „wpisu trzymanego klawisza”. Połknięty przycisk myszy blokuje odświeżenie (`HasHookState()` jest prawdą). Jeśli ciche trzymanie go nie obejmuje, zdjęty hook zostaje martwy bez odświeżenia i bez cichego trzymania. To jest dokładnie błąd DW-333.

Naprawa: w L376 zamień „bez warunku” na „bez cichego klawisza”. W L375 zdefiniuj ciche trzymanie jako „każdy stan, który czyści `ResetHookState` (`HasHookState()`), bez zdarzenia któregokolwiek hooka dłużej niż `HookSilenceMs`”, i dopisz, że połknięty przycisk myszy też je wywołuje.

## S6. „Ryzyko przyjęte” a zapis pliku przez nowy supervisor (niska)

Cytaty:
- L833: „pierwsza aktualizacja z wersji starszej niż 14.2 idzie starą drogą, bez breakaway, obserwacji i pliku próby.”
- L836 („Zapis”): „(2) Supervisor z `--rollback-to` bez pliku swojej wersji (handoff z wersji starszej niż 14.3) pisze go przy starcie.”

Sprzeczność: gdy cel to wersja od 14.3, plik próby jest zapisany także po handoffie ze starej wersji. Granice też się różnią (14.2 w L833, 14.3 w L836).

Naprawa: w L833 zamień „bez breakaway, obserwacji i pliku próby” na „bez breakaway i obserwacji; plik próby pisze dopiero nowy supervisor przy starcie (punkt „Zapis”, miejsce (2)), więc okno bez pliku trwa do jego startu”.

## S7. Dwie przyczyny milczenia hooka w planie S10 (niska; PLAUSIBLE)

Cytaty:
- L417: „Obserwacja (plan S10, UM760, 2026-10-25): z duchem na wierzchu hook nie dostał żadnego klawisza (brak `keyEnter` w przebiegach 1 i 2 …)”.
- L475: „S10 na UM760 dowiódł … 16/16 Home nad czterema celami, lecz przypisanie problemu zajętemu wątkowi UI było hipotezą. Na UM760 z wejściem syntetycznym rejestracja Raw Input klawiatury korelowała z brakiem callbacku LL przy własnym oknie na wierzchu”. L478: „S10 16/16 sprawdza użytkownik w odbiorze”.

Sprzeczność: ten sam plan S10 i ten sam objaw (hook bez callbacku przy naszym oknie na wierzchu) ma w spine'ie trzy przyczyny: zajęty wątek UI (hipoteza), rejestracja Raw Input (L475, L367) i duch `dwm` (L417). Nie wiadomo, czy to ten sam przebieg. L475 mówi też o wyniku 16/16, a L417 o przebiegach bez żadnego klawisza.

Naprawa: w L417 dopisz, które przebiegi to były i czy to te z L475 („przebiegi po zdjęciu Raw Input klawiatury” albo „inny przebieg tego planu”). W L475 dopisz odsyłacz „przebiegi z duchem: AD-8, „Zawieszony shell bez okna-ducha””.

## S8. Błąd configu w okresie próbnym a AD-11 i EXPERIENCE (niska)

Cytaty:
- AD-17 L844: „W okresie próbnym ustawiony `ConfigBlocked` to od razu nieudany start: supervisor zabija tylko proces dziecka, jak po 120 s”.
- AD-11 L626: „Błąd konfiguracji daje czytelny ekran błędu w shellu, a nie crash.” EXPERIENCE L50 i L165: pełnoekranowy komunikat do autora.
- EXPERIENCE L74: „Nowa wersja <wersja> nie wystartowała, działa poprzednia.”

Sprzeczność:
- W okresie próbnym ekran błędu configu nowej wersji ginie od razu (zabicie dziecka). Autor widzi go najwyżej przez chwilę, trzy razy. To wyjątek od AD-11 i EXPERIENCE, a żaden z nich go nie notuje.
- Komunikat po rollbacku („nie wystartowała”) jest nieprawdziwy dla wpisu `configErrors`: wersja wystartowała, ale nie przyjęła configu.

Naprawa: w AD-11 L626 dopisz „(wyjątek: okres próbny, AD-17, „Kody wyjścia i błąd configu w okresie próbnym”)”. Poproś Sally o drugi wariant tekstu w EXPERIENCE L74 i L160 dla `configErrors` (np. „Nowa wersja <wersja> nie przyjęła konfiguracji, działa poprzednia.”). Snapshot musi wtedy nieść `reason` (kontrakt, AD-16).

---

## Uwagi (nie sprzeczności, nie liczone w werdykcie)

- AD-2 L120 mówi, że supervisor to „minimalny rodzic … Nie ma żadnej innej logiki”. Po 14.x supervisor czyta czasy zapisu `config\`, prowadzi listę odrzuconych, plik próby i obserwuje nowego supervisora. Dopisz do AD-2 „oraz bilans okresu próbnego (AD-17)”.
- L416 nazywa „okno błędu startu”. Żaden inny AD go nie definiuje (ekran błędu configu jest w shellu, AD-11). Usuń nazwę albo ją zdefiniuj.
- L834 mówi „tworzy supervisor przed każdym startem dziecka” (event gotowości), L828 „przed pierwszym startem dziecka”, L843 „`Reset` przed każdym startem” (`ConfigBlocked`). Ujednolić: jeden event tworzony raz na proces supervisora i resetowany przed każdym startem.
- L825 podaje pola `superviseHandoff {fromVersion, toVersion, supervisorPid, rollbackTo}`, a L827 dodaje `breakaway`. Uzupełnij listę pól w L825.
- Kolejność w pierwszej gotowości po rollbacku: L845 (a) usuwa wpisy `configErrors`, L847 sprzątanie usuwa katalogi „odrzucone”. Bez kolejności katalog nowej wersji jest albo usunięty, albo zostaje jako „rozpakowana aktualizacja”. Dopisz kolejność (najpierw sprzątanie, potem usunięcie wpisu).
- AD-13 L696 mówi „InputHub loguje tylko Actions”, a L375 zapisuje wpis `inputHookReregistered`. To odziedziczone z 11.15 i `inputHubError` (L400), ale warto poprawić L696 („i błędy hooka”).
- EXPERIENCE L431 nadal prosi o dopisanie w AD-17 pola `update.rolledBack`. AD-17 go dalej nie ma. Rollback startuje poprzednią wersję „z samym `--supervise`”, więc nośnik wiadomości (lista odrzuconych?) trzeba wskazać. Luka istniała przed 14.1.

offer_to_update: true

## Rozstrzygnięcie (Winston, 2026-11-29 (auto), ran on UM760)

Wszystkie sprzeczności S1–S8 są usunięte w spine przed handoffem wpisu 14.1 (plan: „każdą znalezioną sprzeczność usuń przed handoffem”).

- S1: „Porażka” rozdziela plik po nieudanym handoffie („Usunięcie”) od pliku po nieudanym rollbacku („Błąd rollbacku”); „Usunięcie” mówi „udany rollback (po dowodzie życia …; rollback z przyczyną przejściową pliku nie usuwa)”.
- S2: „plik tworzą tylko dwa miejsca, a potem zmienia go tylko supervisor tej wersji w okresie próbnym”.
- S3: reguła AD-8 i EXPERIENCE bez zmian; „Poza zakresem” mówi „wymagają Home także tu …; to znana luka, a nie wyjątek”; nowy punkt w „Otwarte pytania” z miejscem rozstrzygnięcia (nowy wpis rejestru od Epic Leada, decyzja Winstona).
- S4: „ma usunąć obie przyczyny”; AD-15: „nad shellem duch ma nie powstawać (… skutek na Windows 11 sprawdza odbiór na UM760)”.
- S5: odświeżenie hooka bez żadnego warunku, także przy trzymanym klawiszu albo przycisku myszy; bez `ResetHookState`, więc stan zostaje; predykat `HasHookState` usunięty.
- S6: „bez breakaway i obserwacji; plik próby pisze wtedy dopiero nowy supervisor przy starcie (gdy jest od 14.3)”.
- S7: „Obserwacja” odróżnia ducha od „Source conflict” (Raw Input klawiatury przy naszym oknie na wierzchu).
- S8: AD-17 zapisuje jedyny wyjątek od ekranu błędu konfiguracji (AD-11) w okresie próbnym; linia po rollbacku (DW-331) nie rozróżnia przyczyny — pod `Open` handoffu dla Sally.
- Uwagi niezliczone: pole `breakaway` dopisane do listy pól `superviseHandoff`; kolejność „lista przed sprzątaniem katalogów” dopisana. AD-13 („InputHub loguje tylko Actions”) i `update.rolledBack` (DW-331) są starsze niż 14.1 i zostają bez zmian.

Lint po poprawkach: 53 znaleziska `placeholder` (low), wszystkie to notacja pól wpisów logu (`{pid}`, `{version}`, `{reason}`), jak w całym spine. Wynik: bez sprzeczności z EXPERIENCE i z innymi AD.