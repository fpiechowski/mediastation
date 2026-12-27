---
name: MediaStation — hosty Moonlight i ustawienia
status: final
created: 2026-12-23
updated: 2026-12-27
extends: ../../initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md
sources:
  - ../initiative-shell-moonlight-settings.md
  - ../scope-shell-moonlight-settings.md
  - ../brief-shell-moonlight-settings/brief-shell-moonlight-settings.md
  - ../../initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md
  - ../../research-shell-moonlight-settings/research-shell-moonlight-settings.md
  - ../../initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
---

# MediaStation — zachowanie: hosty Moonlight i ustawienia

Ten plik jest deltą do [EXPERIENCE.md z MVP](../../initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md). Reguła, której nie ma tutaj, pochodzi z MVP. Reguły MVP, które ten plik zmienia, zbiera sekcja [Zmiany reguł z MVP](#zmiany-reguł-z-mvp). Wygląd opisuje [DESIGN.md](DESIGN.md).

Makiety są ilustracją. **Gdy makieta różni się od `DESIGN.md` albo `EXPERIENCE.md`, obowiązują te dwa pliki.** Nazwy komputerów, gier i programów w makietach są zmyślone.

Identyfikatory `CAP-n`, `INV-n`, `OKR-n` i `Dn` pochodzą ze [specu](../initiative-shell-moonlight-settings.md). `UX-n` to decyzje z sekcji [Decyzje](#decyzje), a `H-n` to potrzeby z sekcji [Handoff do architektury](#handoff-do-architektury). `AD-n` to reguły z [architektury](../../initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md).

## Foundation

| Aspekt | Decyzja |
|---|---|
| Użytkownicy | Autor (zmienia ustawienia z kanapy), obca osoba z GitHuba (instaluje sama), domownicy autora (nic nie zmieniają) |
| Miejsce użycia | Telewizor, ok. 3 m od kanapy. Instalator: ten sam telewizor, z myszą i klawiaturą |
| Wejście | Pad, klawiatura albo pilot, który Windows widzi jako klawiaturę. Każdy ekran MediaStation działa samymi strzałkami, OK i Wstecz. Wyjątki: strona WWW, okno Moonlight, instalator |
| Moonlight | Klient 6.2.0 albo nowszy (D13). Obiecujemy komputery z Sunshine i Vibepollo (D12). Inne mogą działać, bez obietnicy |
| Kursor | Lewy klik na ekranie MediaStation działa jak OK na wskazanym elemencie (UX-13). Najechanie nic nie zmienia. Kursor pojawia się po ruchu i znika po 3 s bez ruchu |
| UI system | Shell w React z tokenami z MVP, bez biblioteki komponentów. Instalator: standardowe okno Windows |
| Język | Polski i angielski. Domyślnie według języka Windows: polski Windows daje polski, każdy inny daje angielski. Starsza instalacja zostaje po polsku także po aktualizacji |

**Co znaczy „działa na telewizorze 4K” (UX-1, D20).**

- Obiecujemy: ekrany MediaStation i klawiatura ekranowa wypełniają telewizor 1080p i 4K przy każdej skali Windows od 100% do 300%. Proporcje i czytelność z kanapy są takie same. Tekst i ikony są rysowane w fizycznych pikselach, więc na 4K są ostre.
- Obiecujemy: scena ma zawsze 1920×1080 jednostek i jeden układ. Nie ma breakpointów. Na ekranie o innych proporcjach scena jest wyśrodkowana, a reszta ma kolor tła.
- Nie obiecujemy: zmiany trybu, odświeżania ani HDR telewizora; Netflixa w 4K; rozdzielczości streamu. Rozdzielczość streamu ustawia się w Moonlight. Non-goal z MVP „HDR, Atmos, 4K i przełączanie trybów obrazu na TV” dotyczy tych rzeczy i zostaje.

## Information Architecture

| Powierzchnia | Wejście | Zawartość | CAP | Makieta |
|---|---|---|---|---|
| **Home, nagłówek** | — | Nowy przycisk „Ustawienia”, zawsze widoczny | CAP-1 | [key-settings-tiles.html](mockups/key-settings-tiles.html), ekran 1 |
| **Ustawienia** | Przycisk „Ustawienia” | Sekcje Kafelki, Moonlight, Pilot, Ogólne, Wersja i pozycja „Ekran główny” | CAP-1 | [key-settings-tiles.html](mockups/key-settings-tiles.html), ekrany 2 i 3 |
| Ustawienia → **strona kafelka** | OK na kafelku w sekcji Kafelki | Widoczność, nazwa, zakładka, kolejność, program albo adres, usunięcie | CAP-1 | [key-settings-tiles.html](mockups/key-settings-tiles.html), ekrany 4 i 5 |
| Ustawienia → **Dodaj kafelek** | Pierwszy wiersz sekcji Kafelki | Program Windows, strona WWW, gra z Moonlight | CAP-1, CAP-2 | [key-text-entry.html](mockups/key-text-entry.html) (strona WWW) |
| Ustawienia → **Nauka pilota** | Sekcja Pilot; ekran powitania kreatora | Pytania o 8 przycisków, próba | CAP-1 | [key-settings-remote.html](mockups/key-settings-remote.html) |
| **Home → Game** | Zakładka | Kafelki komputerów, cała aplikacja Moonlight, przypięte gry | CAP-2 | [key-moonlight-game.html](mockups/key-moonlight-game.html), ekrany 1 i 2 |
| **Ekran komputera** | OK na kafelku komputera | Pasek sesji, okładki gier i aplikacji | CAP-2 | [key-moonlight-game.html](mockups/key-moonlight-game.html), ekrany 3–6 |
| **Strona WWW** (Edge) | OK na kafelku strony | Strona bez zmian, sterowana kursorem | CAP-1 | bez makiety: cudza strona |
| **Kreator** | Pierwsze uruchomienie bez konfiguracji | Powitanie, 4 kroki, koniec | CAP-4 | [key-wizard.html](mockups/key-wizard.html) |
| **Instalator i odinstalowanie** (okno Windows) | Pobrany plik; „Aplikacje” w ustawieniach Windows | Sprawdzenie komputera, instalacja, usunięcie | CAP-3 | [key-installer.html](mockups/key-installer.html) |
| **Ekran błędu konfiguracji** | Nieczytelna konfiguracja przy starcie | Komunikat z MVP i dwa przyciski | CAP-1 | bez makiety: ekran z MVP i `config-error-actions` |

Głębokość: ekran główny → ustawienia → podstrona → jedna nakładka (dialog albo klawiatura ekranowa). „Dodaj kafelek” ma do trzech podstron: rodzaj, komputer albo program, gra. Dwie nakładki nigdy nie są otwarte naraz.

CAP-5 dotyczy każdej powierzchni z tabeli. CAP-6 (dokumentacja) i CAP-7 (repo) nie mają własnych ekranów; dają tylko teksty i linki w sekcji Wersja i w instalatorze.

## Home

- Prawa grupa nagłówka: [Zaktualizuj] [Ustawienia] [zegar]. Przycisk aktualizacji jest widoczny tylko przy nowszej wersji.
- Góra z zakładek stawia fokus zawsze na „Ustawienia”. Lewo przechodzi na „Zaktualizuj”. Dół wraca na aktywną zakładkę (UX-2).
- Gdy oferta aktualizacji znika, a fokus jest na niej, fokus przechodzi na „Ustawienia”.
- Aplikacja w tle działa dalej, gdy użytkownik jest w ustawieniach.
- Powitanie bez imienia to sama pora dnia, bez avatara: „Dobry wieczór” (UX-5). Z imieniem wygląda jak dziś.
- Gdy nie ma żadnego widocznego kafelka, fokus startowy stoi na „Ustawienia”, a pod zakładkami jest zdanie z [Voice and Tone](#voice-and-tone).
- Zegar używa formatu godziny z Windows: 24 godziny („09:05”, „21:05”) albo 12 godzin („9:05 AM”, „9:05 PM”). Format nie zależy od języka MediaStation. Zmiana formatu w Windows działa bez restartu (UX-26).

## Ustawienia

Ustawienia zajmują cały ekran. Z lewej jest lista sekcji, z prawej panel. Układ dwóch paneli poleca Android TV dla treści z hierarchią ([źródła](#inspiration--anti-patterns)).

- Ustawienia otwierają się zawsze na sekcji Kafelki, z fokusem na liście sekcji.
- Sekcja pokazuje treść od razu, gdy dostaje fokus. Prawo albo OK wchodzi do panelu. Lewo albo Wstecz wraca na listę.
- Wstecz z listy sekcji zamyka ustawienia. Fokus staje na przycisku „Ustawienia”.
- Pozycja „Ekran główny” na końcu listy robi to samo, co Wstecz. Z podstrony osoba bez przycisku Wstecz wychodzi przez Home.
- Home zamyka ustawienia z każdego miejsca i pokazuje ekran główny. Niezapisany formularz znika.
- Panel pamięta wiersz z fokusem do zamknięcia ustawień.
- Na podstronie cofa tylko Wstecz. Lewo nie cofa. Mysz nie ma tu swojego wyjścia: także ze strony kafelka wychodzi się przez Wstecz albo Home (UX-31).

### Zapis i zastosowanie zmian

- Zmiana zapisuje się od razu po OK. Nie ma przycisku „Zapisz”. Wyjątkiem jest formularz nowego kafelka: zapisuje go „Dodaj kafelek”.
- Po zapisie w nagłówku stoi „Zapisano” przez 3 s.
- Język i przyciski pilota zmieniają się od razu. Kafelki i imię zmieniają się najpóźniej wtedy, gdy pojawia się ekran główny. Nowy adres i nowy program kafelka działają od jego następnego otwarcia.
- Zmiana ustawienia nie uruchamia MediaStation od nowa (AD-25). Ekran zostaje, więc użytkownik nie widzi pulpitu. Jedyny wyjątek to [ekran błędu konfiguracji](#ekran-błędu-konfiguracji) (UX-20).
- Nieudany zapis: wartość wraca do poprzedniej, a w miejscu „Zapisano” stoi „Nie udało się zapisać. Spróbuj jeszcze raz.”
- Gdy użytkownik wyszedł już z ustawień, nie ma linii o wyniku. Ekran główny pokazuje zapisaną wartość: po nieudanym zapisie poprzednią (UX-28).
- MediaStation zapisuje tylko zmienioną wartość. Pola techniczne wpisane ręcznie w pliku zostają (INV-7). Gdy plik zmienił się w tym czasie poza MediaStation, zapis bierze nową treść pliku.

### Kafelki

Sekcja pokazuje wiersz „Dodaj kafelek”, a potem kafelki w grupach Video, Audio i Game, w kolejności z ekranu głównego. Wiersz ma nazwę, rodzaj i stan „Widoczny” albo „Ukryty”. Słowa „Włączony” i „Wyłączony” są zarezerwowane dla komputera.

OK otwiera stronę kafelka:

| Wiersz | Działanie | Które kafelki |
|---|---|---|
| Pokazuj na ekranie głównym | Przełącznik. Gdy aplikacja działa w tle, dialog mówi, że ukrycie ją zamknie. Komputer i przypięta gra: ukrycie tylko rozłącza grę | wszystkie |
| Nazwa | Pole tekstowe. Pusta nazwa przywraca domyślną | wszystkie oprócz komputerów |
| Zakładka | Wybór Video, Audio albo Game | własne programy i strony WWW |
| Zmień kolejność | Tryb przesuwania | wszystkie |
| Program / Adres strony | Wybór programu (UX-33) albo pole adresu | własne programy i strony WWW |
| Odepnij | Usuwa kafelek gry. Gra, która działa w tle, zostaje rozłączona i działa dalej na komputerze | przypięte gry |
| Usuń kafelek | Dialog z fokusem na „Anuluj”. Usunięcie zamyka działającą aplikację. Przy stronie WWW dialog mówi, że zniknie też zalogowanie na tej stronie | własne programy i strony WWW |

**Zmiana kolejności.** Wiersz jest podniesiony. Góra i Dół przesuwają go w obrębie zakładki. OK odkłada go, a Wstecz przywraca stare miejsce. Po OK i po Wstecz fokus stoi na tym samym wierszu na liście kafelków, a nie na stronie kafelka (UX-27). Home też przywraca stare miejsce i pokazuje ekran główny. Ilustracja: [key-settings-tiles.html](mockups/key-settings-tiles.html), ekran 5.

Nowy kafelek staje zawsze na końcu zakładki. Domownicy znajdują stare kafelki tam, gdzie były (INV-5). Po usunięciu kafelka fokus staje na sąsiednim wierszu.

Ukrycie i usunięcie najpierw zamykają działającą aplikację. Gdy to się nie uda, kafelek zostaje na liście w ustawieniach, a w miejscu „Zapisano” stoi „Nie udało się zamknąć aplikacji <nazwa>. Spróbuj jeszcze raz.” (AD-25).

### Dodawanie kafelka

„Dodaj kafelek” otwiera podstronę z trzema wierszami. Po dodaniu każdego kafelka otwiera się jego strona z linią „Zapisano”. Wstecz z niej wraca do sekcji Kafelki, na wiersz nowego kafelka.

**Program Windows.**
1. Lista zainstalowanych programów w kolejności alfabetycznej, z ikoną. Program bez ikony ma symbol `web_asset` (UX-40). Prawo i Lewo skaczą do następnej i poprzedniej litery.
2. OK na programie dodaje kafelek. Zakładka domyślna to Video.
3. Program, który ma już kafelek, ma podpis z tabeli niżej. OK otwiera stronę tego kafelka (UX-32).
4. Ostatni wiersz mówi, co zrobić, gdy programu nie ma: „Nie widzisz programu? Dodaj go do menu Start w Windows.”

**Program, który ma już kafelek (UX-32, UX-33).** Ta sama lista otwiera się w „Dodaj kafelek” i z wiersza „Program” na stronie kafelka. Podpis zależy od kafelka, a działanie OK od miejsca, z którego otwarto listę.

| Kafelek tego programu | Podpis | OK w „Dodaj kafelek” | OK w liście z wiersza „Program” |
|---|---|---|---|
| Nie ma go | Bez podpisu | Dodaje kafelek | Zmienia program kafelka |
| Widoczny | „Jest już na ekranie głównym” | Otwiera stronę tego kafelka | Nic nie robi. Wiersz jest nieaktywny, a podpis jest powodem |
| Ukryty | „Ma już ukryty kafelek” | Otwiera stronę tego kafelka. Kafelek zostaje ukryty | Nic nie robi. Wiersz jest nieaktywny, a podpis jest powodem |
| Ten, z którego strony otwarto listę, widoczny albo ukryty | „Program tego kafelka” | Nie dotyczy | Wraca na stronę kafelka, na wiersz „Program”. Niczego nie zapisuje, więc nie ma linii „Zapisano” |

- Strona ukrytego kafelka otwiera się z fokusem na „Pokazuj na ekranie głównym”. Następne OK pokazuje więc kafelek.
- Wstecz ze strony kafelka, którą otworzyła lista w „Dodaj kafelek”, wraca do sekcji Kafelki, na wiersz tego kafelka. Tak samo działa Wstecz po dodaniu kafelka (UX-34).
- W liście z wiersza „Program” fokus startowy stoi na „Program tego kafelka”. Gdy nie ma go na liście, fokus stoi na pierwszym wierszu (UX-35).

**Program z prawami administratora (UX-22).** Home nad takim programem nie działa, bo MediaStation nie dostaje wtedy naciśnięć klawiszy (AD-31). MediaStation rozpoznaje taki program dopiero po jego uruchomieniu. Dlatego ostrzega w dwóch miejscach:

| Miejsce | Kiedy | Tekst |
|---|---|---|
| Podstrona „Program Windows”, nad listą | Zawsze. Zdanie nie przewija się z listą. Ta sama lista otwiera się z wiersza „Program” na stronie kafelka. Nad listą w sekcji Moonlight zdania nie ma (UX-38) | „Nie dodawaj programu, który działa jako administrator. Home nad nim nie działa.” |
| Strona kafelka, pod wierszami | Gdy ostatnie uruchomienie programu było z prawami administratora. Znika po wyborze innego programu | „Ten program działa jako administrator, więc Home nad nim nie działa. Żeby wrócić, zamknij program.” |

MediaStation nie blokuje takiego kafelka i nie ukrywa go. Dokumentacja (CAP-6) mówi to samo, co zdanie nad listą.

**Strona WWW.** Ilustracja: [key-text-entry.html](mockups/key-text-entry.html).
1. Podstrona otwiera się z gotowym polem adresu i klawiaturą ekranową.
2. „Gotowe” przyjmuje adres. MediaStation dopisuje `https://`, gdy adres nie zaczyna się od `http://` albo `https://`, i proponuje nazwę z adresu. Fokus staje na „Dodaj kafelek”.
3. Pod formularzem stoi zdanie, że strona wymaga kursora.
4. Adres serwisu, który ma własny sterownik (dziś Netflix), daje dialog z trzema odpowiedziami: wbudowany kafelek działa ze strzałkami (UX-29).

| Odpowiedź w dialogu | Co robi |
|---|---|
| „Pokaż wbudowany kafelek”, fokus na początku | Ustawia „Widoczny” i otwiera stronę wbudowanego kafelka. Wstecz z niej wraca do sekcji Kafelki, na wiersz tego kafelka (UX-39) |
| „Dodaj stronę mimo to” | Zamyka dialog i wraca do formularza. Nazwa z adresu jest już wpisana, a fokus stoi na „Dodaj kafelek” (UX-30) |
| „Anuluj” | Zamyka dialog i niczego nie zapisuje. Przyjęty adres zostaje w polu, klawiatura jest zamknięta, a fokus stoi na wierszu „Adres strony” |

Wstecz robi to samo, co „Anuluj”. Klik poza dialogiem nic nie robi.

| Poprzednia odpowiedź | Co dzieje się potem w tym samym formularzu |
|---|---|
| „Dodaj stronę mimo to” | „Dodaj kafelek” dodaje kafelek, bez dialogu. Inny adres tego samego serwisu też nie daje dialogu. Adres innego znanego serwisu daje dialog |
| „Anuluj” | „Dodaj kafelek” z adresem znanego serwisu pokazuje dialog jeszcze raz |

MediaStation pamięta odpowiedź „Dodaj stronę mimo to” do zamknięcia formularza.

**Gra z Moonlight.** Wybór komputera, potem gry z listy. OK przypina grę. To druga droga obok przytrzymania OK na okładce. Bez Moonlight albo bez komputerów wiersz jest nieaktywny i podaje powód.

### Sekcja Moonlight

| Wiersz | Stan i działanie |
|---|---|
| Program Moonlight | „Znaleziony” z wersją. OK pozwala wskazać inny program z listy zainstalowanych (UX-36). Gdy programu nie ma na liście, użytkownik dodaje go do menu Start w Windows. Inny program daje „To nie jest Moonlight. Wybierz inny program.”, a poprzedni wybór zostaje |
| Komputery | Lista komputerów ze stanem. OK otwiera stronę kafelka komputera |
| Dodaj komputer | Podstrona z trzema krokami i przyciskiem „Otwórz Moonlight” |
| Odśwież listę | Czyta komputery od nowa. Dzieje się to też samo po powrocie z Moonlight |

Bez Moonlight sekcja wygląda jak w kroku 4 kreatora ([key-wizard.html](mockups/key-wizard.html), ekran 4): informacja, „Otwórz stronę Moonlight”, „Wskaż program Moonlight”. Wersja starsza niż 6.2.0 ma wiersz „Moonlight wymaga aktualizacji” z podpisem „Potrzebna wersja 6.2.0 albo nowsza” i ten sam link (UX-18).

**Lista programów w sekcji Moonlight (UX-36).** Otwiera się z wiersza „Program Moonlight” i z „Wskaż program Moonlight”. Ta lista wybiera program, a nie dodaje kafelka. Dlatego jej podpisy nie mówią o kafelkach.

| Program na liście | Podpis | OK |
|---|---|---|
| Obecny program Moonlight, znaleziony albo wskazany | „Obecny program” | Wraca na wiersz, z którego otwarto listę. Niczego nie zapisuje, więc nie ma linii „Zapisano” |
| Każdy inny, także program, który ma już kafelek | Bez podpisu | Wybiera ten program. Gdy to nie jest Moonlight, lista zostaje otwarta, a fokus stoi na tym samym programie. W nagłówku, w miejscu „Zapisano”, stoi „To nie jest Moonlight. Wybierz inny program.” (UX-37) |

Fokus startowy stoi na „Obecny program”. Gdy nie ma go na liście, fokus stoi na pierwszym wierszu.

**Dodaj komputer.** MediaStation nie paruje komputerów sama. Podstrona mówi: 1. W Moonlight wybierz komputer albo dodaj go plusem. 2. Moonlight pokaże PIN. 3. Wpisz PIN na tamtym komputerze. „Otwórz Moonlight” otwiera jego okno. Home albo zamknięcie Moonlight wraca na tę podstronę, a nowy komputer jest już na liście.

### Sekcja Pilot

- „Naucz pilota” uruchamia [naukę](#nauka-pilota) wszystkich przycisków.
- „Przywróć standardowe przyciski” usuwa nauczone przyciski po jednym dialogu z fokusem na „Anuluj” (UX-41). Dialog otwiera się po każdym OK na tym wierszu. „Anuluj” i Wstecz zamykają go bez zmiany. „Przywróć” zamyka go, a każda funkcja ma wtedy „Standardowy”. Potem fokus stoi na tym samym wierszu.
- Lista 8 funkcji pokazuje „Standardowy” albo „Nauczony”. OK uczy jednej funkcji.
- Pad nie ma tu ustawień. Działa zawsze ze swoją standardową mapą.

### Sekcja Ogólne

| Wiersz | Wartości |
|---|---|
| Język | Jak w Windows (z nazwą w nawiasie), Polski, English. Zmiana działa od razu, bez zamykania ustawień |
| Imię w powitaniu | Pole tekstowe, do 20 znaków. Puste pole znaczy „Bez imienia” |
| Uruchamiaj razem z Windows | Przełącznik. Domyślnie włączony |

**Start z Windows (UX-26).** Wiersz pokazuje stan zadania startowego w Windows. Gdy odczyt albo zmiana się nie uda, powód stoi w podpisie wiersza. Teksty powodów są w [Voice and Tone](#voice-and-tone).

| Powód | Wartość | Wiersz |
|---|---|---|
| Zadania nie ma albo jest wyłączone | „Wyłączone” | Nieaktywny |
| Nie udało się odczytać zadania | „Nieznane”, bez przełącznika | Nieaktywny |
| Windows odrzucił zmianę | Stan z Windows | Aktywny, więc użytkownik może spróbować jeszcze raz. W nagłówku stoi komunikat nieudanego zapisu |

### Sekcja Wersja

| Wiersz | Zachowanie |
|---|---|
| Wersja MediaStation | Numer i „Masz najnowszą wersję”, „Dostępna wersja <wersja>” albo „Nie udało się sprawdzić. Spróbuj jeszcze raz.”. W trakcie stoi „Sprawdzam…”. OK sprawdza albo aktualizuje, z copy przycisku aktualizacji z MVP |
| Aktualizacje | „Stabilne” albo „Testowe”. Oba widzi każdy użytkownik (UX-17). Wybór ostrzega: „Wersje testowe wychodzą wcześniej i mogą mieć błędy. Powrót do stabilnych nie cofa wersji.” Po powrocie do stabilnych stoi: „Zostaje obecna wersja. Następna stabilna przyjdzie, gdy będzie nowsza.” |
| Pomoc i zgłoszenia | Kod QR i adres publicznego repo, w którym są dokumentacja i zgłoszenia. Kod zawiera tylko adres |
| Licencje | Tekst licencji i lista użytych bibliotek. Góra i Dół przewijają |

Gdy ta instalacja nie obsługuje aktualizacji, wiersz „Aktualizacje” jest nieaktywny. W jego podpisie stoi zawsze „Ta kopia MediaStation nie aktualizuje się sama.”, ten sam tekst dla każdego powodu. Tekst znika dopiero po starcie kopii, która obsługuje aktualizacje (UX-42). Wiersz wersji pokazuje wtedy tylko numer, bez wyniku sprawdzenia. OK na nim nic nie robi i nie pyta sieci (UX-44).

## Nauka pilota

„Naucz pilota” pyta po kolei o 8 funkcji: OK, Wstecz, Home, Klawiatura, Góra, Dół, Lewo, Prawo. OK na funkcji z listy w sekcji Pilot pyta tylko o tę jedną funkcję (UX-43). Ilustracja: [key-settings-remote.html](mockups/key-settings-remote.html).

**Krok.** Ekran mówi „Naciśnij na pilocie” i nazwę funkcji. Użytkownik ma 10 s.

| Co się dzieje | „Naucz pilota” (8 funkcji) | Nauka jednej funkcji |
|---|---|---|
| Nowy przycisk | Funkcja jest nauczona. Następny krok | Funkcja jest nauczona. Zaczyna się próba |
| Przycisk, który ma już tę funkcję | „Ten już działa”. Następny krok | „Ten już działa”. Nauka się kończy bez zmian i bez próby |
| Przycisk innej funkcji | „Ten przycisk ma już funkcję: <funkcja>. Naciśnij inny.” Czas liczy się od nowa | Tak samo |
| Przycisk, którego potrzebuje Windows albo pole tekstowe (głośność, zasilanie, klawisz Windows, litery, cyfry) | „Tego przycisku używa Windows. Naciśnij inny.” Czas liczy się od nowa | Tak samo |
| Brak naciśnięcia przez 10 s | Funkcja zostaje bez zmiany. Następny krok | „Przyciski bez zmian”. Nauka się kończy bez próby |
| Trzy kroki z rzędu bez naciśnięcia | Nauka się kończy i zachowuje to, co już wie | Nie dotyczy |
| Przytrzymane Wstecz (także Esc i B na padzie) | Nauka się kończy bez zmian. Ekran kroku mówi o tym wyjściu | Tak samo |

To jedyne miejsce, w którym krótkie Wstecz i Home nie wychodzą z ekranu: są odpowiedzią na pytanie.

**Próba.** Po nauce nowe przyciski działają na próbę przez 20 s. Fokus stoi na „Cofnij”. „Zostaw” wymaga strzałki i OK, więc samo zatwierdzenie dowodzi, że strzałki i OK działają. Bez zatwierdzenia wracają poprzednie przyciski. Wstecz, Home i Klawiatura niczego wtedy nie zamykają: ekran pokazuje „Działa: <funkcja>”, a czas biegnie dalej. Gdy nauka nic nie zmieniła, próby nie ma, a linia mówi „Przyciski bez zmian”. Wyjątek: gdy naukę jednej funkcji kończy przycisk, który ma już tę funkcję, ta sama linia mówi „Ten już działa” (UX-43).

**Pięć zabezpieczeń (UX-7).** Użytkownik nie może odciąć sobie sterowania:
1. Standardowe klawisze (strzałki, Enter, Esc, Home) i cały pad działają zawsze. Nauka tylko dodaje przyciski i nie może ich odebrać.
2. Próba cofa się sama.
3. Sekcja Pilot pokazuje, co jest nauczone, i umie to usunąć.
4. Z każdego ekranu wyprowadza Home, a z listy sekcji także pozycja „Ekran główny”. Pilot musi więc mieć przycisk, który działa jako Home. Mówi o tym krok 2 kreatora i dokumentacja.
5. Nauka drugiego pilota dodaje jego przyciski i nie usuwa przycisków pierwszego.

**Gdzie działają nauczone przyciski (AD-28).** Home, Wstecz i Klawiatura działają także nad otwartą aplikacją. Strzałki i OK działają na ekranach MediaStation, w klawiaturze ekranowej i w Netfliksie. Moonlight, program Windows i strona WWW dostają nauczone strzałki i OK bez zmian, więc mogą ich nie znać.

## Wpisywanie tekstu

Decyzja UX-6: MediaStation używa tej samej klawiatury ekranowej, co w Netfliksie. Tekst trafia do pola MediaStation. Ilustracja: [key-text-entry.html](mockups/key-text-entry.html).

- Większość ustawień nie wymaga pisania. Pola to: imię, nazwa kafelka i adres strony.
- OK na wierszu tekstowym zmienia wiersz w pole i otwiera klawiaturę. Jedyny biały element to klawisz. Karetka stoi na końcu tekstu.
- **„Gotowe” przyjmuje tekst. Wstecz przywraca poprzedni.** Obie drogi zamykają klawiaturę, a fokus wraca na wiersz.
- Gdy klawiatura zamknie się w czasie zapisu, zapis trwa dalej. Wynik stoi wtedy w nagłówku ustawień. Home zamyka też ustawienia, więc po nim linii nie ma (UX-28).
- Klawisz „Klawiatura” na pilocie działa jak Wstecz, a Home jak Wstecz i powrót na ekran główny.
- Klawiatura z MVP ma tylko małe litery, cyfry i `@ . _ -`. W polach MediaStation dochodzi rząd nad literami.
  - Pole adresu: `.` `/` `-` `:` `?` `=` `&` `.pl` `.com`. Po angielsku ostatnie dwa to `.com` i `.net`.
  - Pole imienia i nazwy: `Aa` `-` `.` `'`. `Aa` zmienia następną literę na wielką. Na początku pola i po spacji `Aa` włącza się samo.
- Fizyczna klawiatura pisze prosto do pola. Po pierwszym wpisanym albo skasowanym znaku fokus staje na „Gotowe”, więc Enter kończy, a Esc cofa. Tak samo działa znak, którego pełne pole już nie przyjmuje (UX-25).
- Ekran przewija się tak, żeby edytowany wiersz stał cały nad klawiaturą.
- Błąd zostawia tekst w polu i klawiaturę na ekranie. Treść błędu stoi w miejscu nazwy pola.
- Imię ma do 20 znaków, a nazwa kafelka do 40. Dłuższego tekstu nie da się wpisać. Gdy zapis mimo to odrzuci długość, błąd mówi „Tekst jest za długi. Usuń kilka znaków.” Nazwa, która nie mieści się na kafelku, kończy się wielokropkiem.

## Moonlight

W UI jest słowo „komputer”. Słowa „host” i „stream” nie pojawiają się w żadnym języku.

### Zakładka Game

- Przy pierwszym uruchomieniu kolejność to komputery, a potem kafelek całej aplikacji Moonlight. Przypięte gry i nowe komputery stają na końcu.
- Komputer dodany w oknie Moonlight pojawia się sam. Komputer usunięty w Moonlight znika sam.
- Stan komputera jest nie starszy niż 30 s, gdy zakładka Game jest widoczna. Kafelek pojawia się od razu z zapamiętaną nazwą i linią „Sprawdzam…”.
- **OK na kafelku komputera zawsze otwiera ekran komputera**, także gdy gra działa (UX-9). Fokus stoi wtedy na „Wróć do gry”, więc drugie OK wraca do gry. Wyjątkiem jest komunikat nieudanego startu (UX-47).
- OK na przypiętej grze uruchamia ją od razu.
- Przytrzymanie OK na kafelku komputera nic nie robi. Na przypiętej grze otwiera menu z tabeli niżej.
- Kafelek całej aplikacji Moonlight działa jak dziś. U autora zostaje jego obecny kafelek, z tą samą nazwą i na tym samym miejscu (INV-5).

| Przypięta gra | OK | Menu (przytrzymane OK) |
|---|---|---|
| Nie działa | Uruchamia grę | „Odepnij” |
| Działa na komputerze, ale nie w MediaStation. Chip „W grze” | Wraca do gry | „Zakończ grę”, „Odepnij” |
| W tle | Wraca do gry | „Rozłącz”, „Zakończ grę”, „Odepnij” |
| W tle, a gry na komputerze już nie ma | Uruchamia grę od nowa | „Rozłącz”, „Odepnij” |
| Failed | Otwiera menu, jak w MVP | „Uruchom ponownie” (fokus), „Odepnij” |
| Komputer wyłączony albo niesparowany. Chip i linia jak na kafelku komputera | Otwiera ekran komputera z komunikatem. Nie uruchamia gry | „Odepnij” |
| Niedostępna | Nic | „Odepnij” |

„Rozłącz” zamyka obraz gry w MediaStation. Gra działa dalej na komputerze. Nieudane zakończenie gry stoi w linii pod kafelkiem.

### Ekran komputera

Ilustracja: [key-moonlight-game.html](mockups/key-moonlight-game.html), ekrany 3–6.

- Nagłówek ma nazwę komputera, a pod nią stan i liczbę gier.
- Pasek pod nagłówkiem pokazuje działającą grę z [Wróć do gry] i [Zakończ grę]. Gdy gra jest w tle MediaStation, między nimi stoi też [Rozłącz]. Gdy obraz jest w tle, a gry na komputerze już nie ma, pasek mówi „Obraz z tego komputera jest w tle” i ma [Wróć do obrazu] z fokusem startowym i [Rozłącz] (UX-46). Gdy „Zakończ grę” znika z fokusem, fokus staje na „Rozłącz”. Bez działającej gry i bez obrazu w tle stoi tam podpowiedź o przypinaniu.
- Siatka pokazuje okładki w kolejności z Moonlight. Pozycje ukryte w Moonlight są ukryte także tutaj.
- Fokus startowy: „Spróbuj ponownie”, gdy w pasku stoi komunikat nieudanego startu (UX-47); inaczej „Wróć do gry”, gdy gra działa; inaczej ostatnio wybrana gra; inaczej pierwsza okładka.
- Przytrzymanie OK na okładce otwiera menu: „Uruchom”, „Przypnij do zakładki Game” albo „Odepnij”.
- Wstecz wraca na zakładkę Game, na kafelek tego komputera.
- Z okna Moonlight albo ze strony, które otworzył ten ekran, Home i zamknięcie okna wracają na ten ekran.
- **Okno Moonlight się nie otworzyło (UX-49).** Gdy „Otwórz Moonlight” nie otworzy okna, ekran i fokus zostają, a w linii pod nazwą komputera stoi „Nie udało się otworzyć Moonlight. Spróbuj jeszcze raz.” OK próbuje znowu. Gdy Moonlight nie jest zainstalowany, linia ma zamiast tego zdanie „Brak Moonlight” z [Voice and Tone](#voice-and-tone). Po następnym OK na przycisku i po wyjściu z ekranu linia wraca do stanu komputera. Podstrona [„Dodaj komputer”](#sekcja-moonlight) pokazuje te same teksty w nagłówku, w miejscu „Zapisano”.

### Uruchomienie, powrót i koniec gry

| Sytuacja | Zachowanie |
|---|---|
| OK na grze, nic nie działa | Chip „Uruchamiam…” na okładce, potem gra na pełnym ekranie |
| OK na grze, na tym komputerze działa inna | Dialog: „Wróć do działającej gry” (fokus), „Zakończ i uruchom nową”, „Anuluj”. Gdy MediaStation nie wie o tamtej grze, dialogu nie ma ([Nieznany stan gry](#nieznany-stan-gry)) |
| OK na grze, która już działa | Powrót do gry, bez dialogu |
| OK na grze, a komputer nie odpowiada albo nie jest sparowany | Gra się nie uruchamia. Ekran komputera pokazuje komunikat tego stanu |
| Home w trakcie gry | Ekran główny z fokusem na kafelku, z którego gra ruszyła. Gra działa dalej i jest wyciszona, jak w MVP |
| Gra się skończyła | Powrót na ekran, z którego gra ruszyła, z fokusem na tej grze. Bez komunikatu |
| Gra się skończyła, a obraz z komputera został | MediaStation nie zamyka obrazu. Użytkownik wraca przez Home. Obraz zamyka „Rozłącz” |
| Użytkownik rozłączył się w Moonlight | Powrót na ten sam ekran. Pasek mówi „Działa: <gra>”, fokus stoi na „Wróć do gry” |
| Połączenie zerwane w trakcie gry | Powrót na ekran, z którego gra ruszyła. W pasku stoi „Połączenie z grą zostało przerwane” i [Wróć do gry] z fokusem. Przypięta gra używa stanu Failed |
| Koniec albo zerwanie, gdy gra jest w tle | Zmienia się tylko kafelek i pasek. Fokus zostaje |
| Gra się nie uruchomiła | Powrót na ten sam ekran. W pasku stoi „Nie udało się połączyć z grą”, [Spróbuj ponownie] z fokusem i [Otwórz Moonlight]. Przypięta gra używa stanu Failed z MVP. Gdy działa inna gra, dochodzi drugie zdanie (UX-47, pod tabelą) |
| Zakończ grę | Dialog z fokusem na „Anuluj” mówi o niezapisanym postępie. Potem „Zamykam…” w pasku |
| Zakończenie się nie udało | „Nie udało się zakończyć gry. Zakończ ją na komputerze <nazwa>.” |
| Gra na innym komputerze | MediaStation rozłącza poprzednią grę bez pytania. Tamta gra działa dalej na swoim komputerze i można do niej wrócić |
| Otwarcie okna Moonlight, gdy gra z MediaStation jest w tle | MediaStation rozłącza tę grę bez pytania. Gra działa dalej na swoim komputerze |
| Gra z MediaStation, gdy okno Moonlight jest w tle | MediaStation zamyka okno Moonlight i łączy się z grą |

**Komunikat nieudanego startu (UX-47).** Komunikat „Nie udało się połączyć z grą” stoi w pasku do następnego startu gry. Ma pierwszeństwo przed „Działa: <gra>”.

- **Drugie zdanie.** Gdy komputer podaje inną grę niż ta, której start się nie udał, pod komunikatem stoi „Na tym komputerze działa <gra>.” To gra z ostatniej odpowiedzi komputera. Gdy stan gry jest nieznany albo komputer jest sprawdzany, drugiego zdania nie ma, także gdy chip „W grze” pokazuje grę, którą rozłączyła ta MediaStation. Długa nazwa gry kończy się wielokropkiem, a reszta zdania jest cała. Gdy MediaStation nie zna nazwy tej gry, drugiego zdania nie ma.
- **Przyciski.** Pasek ma tylko [Spróbuj ponownie] z fokusem i [Otwórz Moonlight]. Do działającej gry użytkownik wraca przez OK na jej okładce.
- **Pytanie o inną grę to nie start.** Po „Anuluj” komunikat dalej stoi w pasku.
- **Drugie zdanie znika**, gdy komputer przestaje podawać inną grę, np. 60 s po odmowie Vibepollo. Komunikat, przyciski i fokus zostają, a siatka się nie przesuwa. Drugie zdanie wraca, gdy komputer znowu poda inną grę, np. po następnej odmowie.
- **Przypięta gra** w stanie Failed po nieudanym starcie ma pod nazwą „Na tym komputerze działa <gra>.” zamiast „Coś się zacięło. Wciśnij OK”. Warunek jest ten sam. Chip „Nie odpowiada”, OK i menu się nie zmieniają. Gdy zdanie znika, wraca tekst z MVP.

## Strona WWW

- Strona działa w osobnym oknie Edge na pełnym ekranie, z własnym zalogowaniem. Zalogowanie zostaje po zamknięciu.
- Stroną steruje kursor: pilot z kursorem albo mysz. Kursor jest widoczny. MediaStation nie rysuje na stronie swojego fokusu (D7).
- Strzałki, OK i litery idą do strony bez zmian. Strona może się nimi przewijać, ale MediaStation tego nie obiecuje. Pad nie steruje stroną.
- Nowe okno strony, np. logowania, otwiera się na pełnym ekranie. Wstecz na jego pierwszej stronie je zamyka. Pytania o uprawnienia pokazuje Edge.
- Home zawsze wraca na ekran główny. Wstecz cofa stronę, a na pierwszej stronie wraca na ekran główny.
- Klawiatura ekranowa otwiera się sama na polu tekstowym i przyciskiem „Klawiatura”. Na polu w osadzonej części strony otwiera ją tylko przycisk (AD-31).
- W tle strona jest wyciszona, z chipem „Wyciszony”. MediaStation nie obiecuje pauzy.
- Osoba bez kursora czyta o kursorze przed dodaniem kafelka.

## Kreator pierwszego uruchomienia

Kreator startuje, gdy MediaStation nie ma konfiguracji albo gdy poprzedni kreator nie doszedł do ekranu Koniec. Zakres kroków to UX-4. Ilustracja: [key-wizard.html](mockups/key-wizard.html).

**Zasada.** Panel w kreatorze to ten sam panel, co w ustawieniach (INV-2). Różni się tylko lewa kolumna: zamiast listy sekcji ma numer kroku, dwa zdania, [Dalej] i [Wstecz].

| Ekran | Treść | Domyślnie |
|---|---|---|
| Powitanie | Który przycisk nacisnąć: OK na pilocie, A na padzie, Enter na klawiaturze | — |
| 1 z 4: Ogólne | Język, imię, start z Windows | Język Windows, bez imienia, start z Windows tak, jak w instalatorze |
| 2 z 4: Pilot | Sekcja Pilot. Tekst mówi: „Strzałki i OK działają? Przejdź dalej.” | Standardowe przyciski |
| 3 z 4: Kafelki | Sekcja Kafelki | Netflix widoczny |
| 4 z 4: Moonlight | Sekcja Moonlight | Moonlight wykryty sam, komputery z jego listy |
| Koniec | Trzy zdania: logowanie, Home, miejsce ustawień; [Pokaż ekran główny] | — |

- Fokus na każdym kroku stoi na „Dalej”. Osoba, której pasują wartości domyślne, przechodzi kreator samym OK, sześć razy.
- Prawo wchodzi do panelu. Lewo albo Wstecz z panelu wraca na „Dalej”. Wstecz z lewej kolumny wraca do poprzedniego kroku.
- Kreator nie prowadzi logowania do serwisów (UX-4). Logowanie dzieje się przy pierwszym otwarciu kafelka i mówi o tym ekran końcowy. Powód: ekran logowania należy do serwisu, a kreator nie umie sprawdzić wyniku.
- Bez Moonlight krok 4 mówi „Przejdź dalej”, a „Dalej” działa jak zawsze (INV-3).
- **Nieznany pilot.** Trzy naciśnięcia nieznanych przycisków na powitaniu uruchamiają naukę same, ze zdaniem „Nie znam tych przycisków. Nauczmy się ich.”
- Home w kreatorze wraca na „Dalej” bieżącego kroku i nie zamyka kreatora. Z okna Moonlight albo przeglądarki, które otworzył kreator, Home wraca do kreatora.
- Przerwany kreator wraca do kroku, na którym stanął. Wybory z poprzednich kroków zostają.
- Instalacja, która ma konfigurację ze starszej wersji, nigdy nie pokazuje kreatora sama z siebie (INV-5). Otwiera go tylko „Zacznij od nowa” na ekranie błędu konfiguracji.

## Instalator

Instalator to zwykłe okno Windows, bo obca osoba ufa temu, co zna. Ilustracja: [key-installer.html](mockups/key-installer.html). Obsługuje się go myszą albo klawiaturą; pilota ani pada nie obiecujemy. Język jest językiem Windows, bez pytania.

| Strona | Treść |
|---|---|
| Licencja | Tekst licencji od autora (`Open question` w specie). Strony nie ma, dopóki nie ma tekstu |
| Zainstaluj | Co i dla kogo instaluje, sprawdzenie komputera, pole „Uruchamiaj MediaStation razem z Windows” (zaznaczone), [Zainstaluj] |
| Postęp | Pasek i nazwa kroku |
| Koniec | „Uruchom MediaStation” zaznaczone, [Zakończ] |

| Sprawdzenie | Wynik |
|---|---|
| Windows starszy niż 11 albo nie x64 | Instalacja jest zablokowana, z powodem |
| Brak Microsoft Edge | Ostrzeżenie i link. Instalacja idzie dalej; Netflix i strony WWW nie zadziałają |
| Brak WebView2 Runtime | Instalator dodaje go sam. Gdy to się nie uda, instalacja się zatrzymuje. Stany i teksty są w tabeli niżej |
| Brak Moonlight | Informacja i link do moonlight-stream.org. Instalacja idzie dalej |
| Moonlight starszy niż 6.2.0 | Informacja „Zaktualizuj Moonlight, żeby widzieć gry w MediaStation” i ten sam link. Instalacja idzie dalej |
| MediaStation jest już zainstalowana | Tytuł „Napraw albo zaktualizuj MediaStation”. Ustawienia i zalogowania zostają |
| Zainstalowana wersja jest nowsza niż instalator | Instalator mówi to i nic nie zmienia |
| MediaStation działa | Instalator zamyka ją sam i mówi o tym |
| Brak miejsca, przerwanie, błąd | Komunikat z przyczyną. MediaStation wraca do stanu sprzed instalacji. WebView2 Runtime, który instalator dodał, zostaje, bo używają go inne programy (AD-32) |

**WebView2 Runtime (UX-21).** Ten składnik Microsoft pokazuje ekrany MediaStation. Windows 11 zwykle go ma. Wiersz stoi na stronie „Zainstaluj” zawsze, pod wierszem Edge. Ilustracja: [key-installer.html](mockups/key-installer.html), ekrany 1 i 4.

| Stan | Miejsce | PL | EN |
|---|---|---|---|
| Jest | „Zainstaluj”, znak `check` | WebView2 Runtime jest zainstalowany | WebView2 Runtime is installed |
| Nie ma go | „Zainstaluj”, znak `info` | Nie ma WebView2 Runtime. Instalator pobierze go z Microsoft i doda sam. | WebView2 Runtime is not installed. Setup downloads it from Microsoft and adds it. |
| Instalator go dodaje | „Postęp”, pierwszy krok | Dodaję WebView2 Runtime… | Adding WebView2 Runtime… |
| Porażka | Osobna strona zamiast „Koniec”, przycisk [Zamknij] | Instalacja się zatrzymała · Nie udało się dodać WebView2 Runtime. Bez niego MediaStation nie pokaże żadnego ekranu. Sprawdź połączenie z internetem i uruchom instalator jeszcze raz. · Zamknij | Setup stopped · Could not add WebView2 Runtime. Without it MediaStation cannot show any screen. Check the internet connection and run Setup again. · Close |

Użytkownik niczego tu nie wybiera, a Windows nie pyta o prawa administratora. Ten krok idzie przed zmianą plików MediaStation. Po porażce nowa wersja nie powstaje, a wcześniejsza działa dalej.

Instalator instaluje MediaStation tylko dla bieżącego konta Windows, bez praw administratora. Pole „Uruchamiaj MediaStation razem z Windows” jest zaznaczone i można je odznaczyć (UX-16). Przy naprawie pole pokazuje obecną wartość. Krok 1 kreatora i ustawienia pokazują tę samą wartość. Ostrzeżenie Windows o nieznanym wydawcy pojawia się przed instalatorem, więc opisuje je dokumentacja (CAP-6).

## Odinstalowanie

Decyzja UX-3: **odinstalowanie pyta o dane i domyślnie je zostawia.** Ilustracja: [key-installer.html](mockups/key-installer.html), ekran 3.

- Jedno pytanie: „Odinstalować MediaStation?” z jednym polem „Usuń też moje ustawienia i zalogowania”. Pole jest puste.
- Podpis pola mówi, kiedy je zaznaczyć: gdy ktoś oddaje albo sprzedaje komputer. Tego nie można cofnąć.
- Zawsze znikają: program, start z Windows, dzienniki i pliki tymczasowe.
- Z zaznaczonym polem znikają też konfiguracja, zapamiętane komputery i gry oraz profile przeglądarki z zalogowaniem.
- Moonlight i jego lista komputerów nie zmieniają się nigdy. WebView2 Runtime też zostaje, bo używają go inne programy.
- Bez zaznaczenia ostatnia strona podaje folder, w którym zostały dane. Ponowna instalacja znajduje je i pokazuje od razu ekran główny, bez kreatora. Wyjątki są pod tabelą niżej.
- Gdy pliku nie da się usunąć, ostatnia strona podaje jego folder. O kopii klucza Moonlight i o odmowie mówi bez folderu (UX-48, niżej).
- Odinstalowanie dotyczy tylko bieżącego konta Windows. Zamyka działającą MediaStation, jej okna Edge i okno Moonlight. Programów Windows nie zamyka.

Powód: zalogowania i ustawienia trudno odtworzyć, a ich usunięcia nie da się cofnąć. Kto chce je usunąć, ma jedno jasne pole.

**Ostatnia strona (UX-48).** Strona ma tytuł i każdy akapit, którego warunek jest spełniony, w kolejności z tabeli.

| Akapit | Kiedy | PL | EN |
|---|---|---|---|
| Tytuł | Kod 0 albo 23 | MediaStation jest odinstalowana | MediaStation is uninstalled |
| Tytuł, inny kod | Kod inny niż 0 i 23 | Odinstalowanie nie doszło do końca | Uninstall did not finish |
| Dane zostały | Pole puste, bez odmowy, także przy kodzie 23. Folder danych jest znany | Twoje ustawienia i zalogowania zostały w folderze <folder>. Po ponownej instalacji MediaStation znajdzie je sama. | Your settings and sign-ins are still in the folder <folder>. MediaStation finds them when you install it again. |
| Dane usunięte | Pole zaznaczone i kod 0, nigdy przy kodzie 23 | Ustawienia i zalogowania są usunięte. Moonlight zostaje bez zmian. | Your settings and sign-ins are removed. Moonlight did not change. |
| Odmowa | Folder danych to katalog dysku albo profil użytkownika (kod 23), przy pustym i przy zaznaczonym polu | Ustawienia, zalogowania i dzienniki MediaStation zostały na tym komputerze. MediaStation celowo ich nie usuwa, bo w ich folderze są też inne pliki. Nie usuwaj całego tego folderu. Nie musisz nic robić, chyba że oddajesz albo sprzedajesz komputer. Wtedy przywróć Windows do ustawień fabrycznych. | The settings, sign-ins and logs of MediaStation are still on this computer. MediaStation keeps them on purpose, because their folder also contains other files. Do not delete that whole folder. You do not need to do anything unless you give away or sell the computer. Then reset Windows to its factory settings. |
| Plik | Pliku nie da się usunąć (kod 23) | Nie udało się usunąć wszystkich plików MediaStation. Te, które zostały, są w folderze <folder>. Możesz je usunąć po ponownym uruchomieniu komputera. | Could not remove all MediaStation files. The files that stayed are in the folder <folder>. You can delete them after you restart the computer. |
| Kopia klucza Moonlight | Kopii nie da się usunąć (kod 23) | Nie udało się usunąć kopii klucza, którym Moonlight łączy się z Twoimi komputerami. Kopia została na Twoim koncie Windows. Nie musisz z nią nic robić. Gdy oddajesz albo sprzedajesz komputer, usuń z niego to konto. | Could not remove a copy of the key that Moonlight uses to connect to your computers. The copy is still in your Windows account. You do not need to do anything about it. If you give away or sell the computer, remove this account from it. |
| Nie wiadomo, co zostało | Kod 23 bez szczegółów | Nie udało się usunąć wszystkiego, co dodała MediaStation. Na tym komputerze mogły też zostać ustawienia i zalogowania. Gdy oddajesz albo sprzedajesz komputer, przywróć Windows do ustawień fabrycznych. | Could not remove everything that MediaStation added. Settings and sign-ins can also still be on this computer. If you give away or sell the computer, reset Windows to its factory settings. |
| Odinstalowanie zatrzymane | Kod inny niż 0 i 23 | MediaStation jest dalej na tym komputerze. Mogły też zostać ustawienia i zalogowania. Uruchom komputer ponownie i odinstaluj MediaStation jeszcze raz. | MediaStation is still on this computer. Settings and sign-ins can also still be on it. Restart the computer and uninstall MediaStation again. |

- **Kopia klucza Moonlight.** Gdy MediaStation pyta komputer o działającą grę, tworzy na chwilę tę kopię (AD-29). Po awarii kopia może zostać. Odinstalowanie usuwa ją zawsze, także bez zaznaczonego pola. Strona nie podaje jej folderu, bo leżą w nim klucze innych programów.
- **Odmowa.** Strona nie podaje wtedy folderu danych. Ścieżka do dysku albo profilu nie prowadzi do danych MediaStation i wygląda jak folder do usunięcia. Akapit odmowy zastępuje „Dane zostały” i „Dane usunięte”.
- **Odmowa i kopia klucza naraz.** Strona ma oba akapity, najpierw odmowę. Akapit o kopii traci wtedy ostatnie zdanie, bo ustawienia fabryczne usuwają też konto.
- **Nie wiadomo, co zostało.** „Bez szczegółów” znaczy: strona nie wie o pliku, o kopii klucza ani o odmowie (AD-32). Ten akapit stoi wtedy sam pod tytułem i zastępuje wszystkie inne. Strona nie podaje folderu i nie radzi niczego usuwać z ręki. Mówi za to o zalogowaniach, bo osoba, która oddaje komputer, musi wiedzieć, że mogły zostać.
- **Odinstalowanie zatrzymane.** Przy kodzie innym niż 0 i 23, np. gdy MediaStation nie dała się zamknąć (kod 21), odinstalowanie się zatrzymuje. Program i wpis w „Aplikacje” zostają (AD-32), więc użytkownik może odinstalować jeszcze raz. Ten akapit też stoi sam. Nie radzi przywracać ustawień fabrycznych, bo druga próba znowu pyta o dane i może je usunąć.
- **Tytuł.** Przy kodzie 23 odinstalowanie robi całą resztę pracy, więc „MediaStation jest odinstalowana” jest prawdą. Przy innym kodzie nie jest.
- **Drugie zdanie „Dane zostały”** stoi tylko wtedy, gdy dane są w folderze domyślnym. O innym folderze ponowna instalacja nie wie, bo `install.json` znika razem z programem (AD-17, AD-32).

## Voice and Tone

Ton z MVP zostaje: ciepło, na ty, krótko. MediaStation mówi o sobie w pierwszej osobie („Nie znam tych przycisków”), ale tylko w zdaniach, nie w etykietach. Unika form z rodzajem: „Język pochodzi z Windows”, a nie „Język wziąłem”.

- Komunikat mówi, co się stało i co zrobić. Nie podaje kodów, nazw plików ani nazw procesów. Wyjątek: ekran błędu konfiguracji.
- Nazw własnych nie odmieniamy: „Działa: Nocny Rajd”, „na komputerze SALON-PC”, „gry i aplikacje: 12”. Ten zapis działa w obu językach.
- Każdy tekst ma wersję polską i angielską. Brak jednej z nich to błąd budowania, a nie pusty napis.
- Ekran błędu konfiguracji pokazuje najwyżej 4 błędy, żeby przyciski zmieściły się pod listą. Resztę liczy linia „…i jeszcze 2 błędy”. Ta linia i powody błędów są na razie tylko po polsku. Tłumaczy je epic-wersja-angielska.
- Tekst z MVP albo z tego pliku, którego nie ma w tabeli, dostaje angielski odpowiednik w bilecie, który go buduje. Gdy tekst jest tylko w makiecie, obowiązuje makieta.

| Miejsce | PL | EN |
|---|---|---|
| Nagłówek | Ustawienia · Zaktualizuj | Settings · Update |
| Sekcje | Kafelki · Moonlight · Pilot · Ogólne · Wersja · Ekran główny | Tiles · Moonlight · Remote · General · Version · Home screen |
| Zakładki | Video · Audio · Game | Video · Audio · Game |
| Powitanie | Dzień dobry (5:00–17:59) · Dobry wieczór | Good morning (5:00–11:59) · Good afternoon (12:00–17:59) · Good evening |
| Zegar, format z Windows | 21:05 albo 9:05 PM | 21:05 albo 9:05 PM |
| Zapis | Zapisano · Nie udało się zapisać. Spróbuj jeszcze raz. | Saved · Could not save. Try again. |
| Widoczność kafelka | Widoczny · Ukryty | Shown · Hidden |
| Przełącznik | Włączone · Wyłączone · Nieznane | On · Off · Unknown |
| Start z Windows, powody | Zadania startowego nie ma albo jest wyłączone. Zainstaluj MediaStation ponownie. · Nie udało się odczytać zadania startowego z Windows. · Windows nie pozwala zmienić zadania startowego. | The startup task in Windows is missing or turned off. Install MediaStation again. · The startup task could not be read from Windows. · Windows does not allow a change of the startup task. |
| Dodawanie | Dodaj kafelek · Program Windows · Strona WWW · Gra z Moonlight | Add a tile · Windows app · Website · Game from Moonlight |
| Lista programów, podpis | Jest już na ekranie głównym · Ma już ukryty kafelek · Program tego kafelka | Already on the home screen · Already has a hidden tile · The app of this tile |
| Lista programów w sekcji Moonlight | Obecny program · To nie jest Moonlight. Wybierz inny program. | Current app · This is not Moonlight. Choose another app. |
| Kolejność | Góra i Dół przesuwają. OK odkłada. Wstecz cofa. | Up and Down move the tile. OK puts it down. Back cancels. |
| Ukrycie działającej aplikacji | Ukryć kafelek? <Nazwa> działa w tle. Ukrycie ją zamknie. | Hide the tile? <Name> runs in the background. Hiding the tile closes it. |
| Ukrycie komputera albo gry | Ukryć kafelek? Gra zostanie rozłączona i będzie działać dalej na komputerze. | Hide the tile? The game is disconnected and keeps running on its computer. |
| Usunięcie | Usunąć kafelek? Zniknie też zalogowanie na tej stronie. | Remove the tile? You will also be signed out of this website. |
| Aplikacja się nie zamknęła | Nie udało się zamknąć aplikacji <nazwa>. Spróbuj jeszcze raz. | Could not close <name>. Try again. |
| Program administratora, nad listą | Nie dodawaj programu, który działa jako administrator. Home nad nim nie działa. | Do not add an app that runs as administrator. Home does not work over it. |
| Program administratora, strona kafelka | Ten program działa jako administrator, więc Home nad nim nie działa. Żeby wrócić, zamknij program. | This app runs as administrator, so Home does not work over it. To go back, close the app. |
| Kursor | Stronę obsługujesz kursorem: pilotem z kursorem albo myszą. Strzałki mogą ją tylko przewijać, a pad jej nie steruje. Home i Wstecz działają zawsze. | You control the website with a cursor: an air remote or a mouse. Arrow keys can only scroll it, and a gamepad does not control it. Home and Back always work. |
| Błąd adresu | To nie wygląda na adres. Przykład: przyklad.pl | This does not look like an address. Example: example.com |
| Za długi tekst | Tekst jest za długi. Usuń kilka znaków. | The text is too long. Delete some characters. |
| Adres znanego serwisu | Ten serwis ma już wbudowany kafelek · Wbudowany kafelek działa ze strzałkami. Strona działa tylko z kursorem. · Pokaż wbudowany kafelek · Dodaj stronę mimo to · Anuluj | This service already has a built-in tile · The built-in tile works with the arrow keys. The website works only with a cursor. · Show the built-in tile · Add the website anyway · Cancel |
| Nauka | Naciśnij na pilocie · Nie masz takiego przycisku? Poczekaj, zostawię go bez zmiany. | Press on the remote · No such button? Wait, and it stays as it is. |
| Nauka, przerwanie | Przytrzymaj Wstecz, żeby przerwać. | Hold Back to stop. |
| Nauka, odpowiedzi | Ten już działa. · Ten przycisk ma już funkcję: <funkcja>. Naciśnij inny. · Tego przycisku używa Windows. Naciśnij inny. · Przyciski bez zmian | This one already works. · This button already has a function: <function>. Press another one. · Windows uses this button. Press another one. · Buttons not changed |
| Nieznany pilot | Nie znam tych przycisków. Nauczmy się ich. | I do not know these buttons. Let us learn them. |
| Próba | Wypróbuj nowe przyciski · Cofnij · Zostaw · Wróciły poprzednie przyciski | Try the new buttons · Undo · Keep · The previous buttons are back |
| Przywrócenie przycisków | Przywrócić standardowe przyciski? Nauczone przyciski przestaną działać. · Anuluj · Przywróć | Restore the standard buttons? Learned buttons will stop working. · Cancel · Restore |
| Stan komputera | Sprawdzam… · Włączony · W grze · Wyłączony · Niesparowany | Checking… · On · In game · Off · Not paired |
| Linia komputera | Działa: <gra> · Nie odpowiada w sieci domowej · Sparuj w oknie Moonlight | Running: <game> · Not answering on the home network · Pair it in the Moonlight window |
| Pasek sesji | Wróć do gry · Rozłącz · Zakończ grę · Połączenie z grą zostało przerwane · Obraz z tego komputera jest w tle · Wróć do obrazu | Back to the game · Disconnect · End the game · The connection to the game was lost · The picture from this computer is in the background · Back to the picture |
| Podpowiedź | Przytrzymaj OK na grze, żeby ją przypiąć na zakładce Game. | Hold OK on a game to pin it to the Game tab. |
| Koniec gry | Zakończyć grę? Niezapisany postęp przepadnie. | End the game? Unsaved progress will be lost. |
| Inna gra działa | Na tym komputerze działa <gra>. · Wróć do działającej gry · Zakończ i uruchom nową | <Game> is running on this computer. · Back to the running game · End it and start the new one |
| Lista gier | Czytam listę gier z komputera. To może potrwać do pół minuty. · Odświeżam listę… · Nie udało się wczytać gier · Ten komputer nie udostępnia żadnej gry. | Reading the list of games. This can take half a minute. · Refreshing the list… · Could not load the games · This computer shares no games. |
| Brak zgody na listę gier | Ten komputer nie pozwala wczytać listy gier. Zmień uprawnienia w Vibepollo na tamtym komputerze. | This computer does not let me read its list of games. Change the permissions in Vibepollo on that computer. |
| Błędy gry | Nie udało się połączyć z grą · Nie udało się zakończyć gry. Zakończ ją na komputerze <nazwa>. | Could not connect to the game · Could not end the game. End it on <name>. |
| Nieudany start, gdy działa inna gra | Nie udało się połączyć z grą · Na tym komputerze działa <gra>. | Could not connect to the game · <Game> is running on this computer. |
| Menu gry | Uruchom · Przypnij do zakładki Game · Odepnij · Rozłącz | Start · Pin to the Game tab · Unpin · Disconnect |
| Czegoś brakuje | Nie ma tego programu · Nie ma tego komputera w Moonlight · Zainstaluj Moonlight · Zainstaluj Microsoft Edge | This app is not installed · This computer is not in Moonlight · Install Moonlight · Install Microsoft Edge |
| Komputer nie odpowiada | Ten komputer nie odpowiada. Włącz go i sprawdź ponownie. | This computer is not answering. Turn it on and check again. |
| Niesparowany komputer, ekran komputera | Sparuj w oknie Moonlight · W Moonlight wybierz ten komputer. Moonlight pokaże PIN. Wpisz PIN na tamtym komputerze. | Pair it in the Moonlight window · Choose this computer in Moonlight. Moonlight shows a PIN. Type the PIN on that computer. |
| Okno Moonlight się nie otworzyło | Nie udało się otworzyć Moonlight. Spróbuj jeszcze raz. | Could not open Moonlight. Try again. |
| Lista komputerów nieczytelna | Nie widzę listy komputerów. Wybierz grę w Moonlight. | I cannot read the list of computers. Choose a game in Moonlight. |
| Stary Moonlight | Zaktualizuj Moonlight, żeby zobaczyć gry. Potrzebna wersja 6.2.0 albo nowsza. | Update Moonlight to see the games. You need version 6.2.0 or newer. |
| Brak Moonlight | Nie ma tu Moonlight. Zainstaluj go, a MediaStation znajdzie go sama. | Moonlight is not installed here. Install it and MediaStation finds it by itself. |
| Pusta zakładka Audio | Tu jeszcze cisza. Dodaj aplikację w ustawieniach. | Quiet here for now. Add an app in Settings. |
| Pusta zakładka Video i Game | Tu jeszcze nic nie ma. Dodaj kafelek w ustawieniach. | Nothing here yet. Add a tile in Settings. |
| Powitanie kreatora | Cześć. Tu MediaStation. Cztery krótkie kroki i masz ekran główny. | Hi. This is MediaStation. Four short steps and your home screen is ready. |
| Koniec kreatora | Gotowe. Możesz zaczynać. | All set. You can start. |
| Błąd konfiguracji | Coś nie gra w konfiguracji · Przywróć poprzednie ustawienia · Zacznij od nowa · Spróbuj jeszcze raz | Something is off in the configuration · Restore the previous settings · Start over · Try again |
| Błąd konfiguracji, wskazówka z folderem konfiguracji | Popraw pliki w <folder> i uruchom MediaStation ponownie. | Fix the files in <folder> and start MediaStation again. |
| Restart po błędzie konfiguracji | Uruchamiam się od nowa. Przez chwilę zobaczysz pulpit. Nic nie naciskaj. | I am restarting. You will see the desktop for a moment. Do not press anything. |
| Kanał | Stabilne · Testowe | Stable · Test |
| Kanał testowy | Wersje testowe wychodzą wcześniej i mogą mieć błędy. Powrót do stabilnych nie cofa wersji. | Test versions come out earlier and can have errors. Going back to stable keeps the version you have. |
| Instalacja bez aktualizacji | Ta kopia MediaStation nie aktualizuje się sama. | This copy of MediaStation does not update itself. |
| Instalator | Uruchamiaj MediaStation razem z Windows | Start MediaStation with Windows |
| Odinstalowanie | Usuń też moje ustawienia i zalogowania | Also remove my settings and sign-ins |
| Stany kafelka z MVP | Uruchamiam… · Chwilka… · Wstrzymane · Wyciszony · Zamykam… · Nie odpowiada · Coś się zacięło. Wciśnij OK · Niedostępne | Starting… · Just a moment… · Paused · Muted · Closing… · Not responding · Something got stuck. Press OK · Unavailable |

## Component Patterns

Wygląd: [DESIGN.md](DESIGN.md#components). Nazwy komponentów są te same.

| Komponent | Zachowanie |
|---|---|
| `setting-row` | OK otwiera, przełącza albo zaczyna edycję. Strzałka z prawej znaczy: otworzy się następny ekran. Nieaktywny wiersz dostaje fokus i podaje powód; OK nic nie robi |
| `switch` | OK zmienia stan od razu. Lewo i Prawo go nie zmieniają, bo Lewo wraca na listę sekcji |
| Wybór z listy (język, zakładka, aktualizacje) | `dialog` z opcjami jedna pod drugą. Fokus stoi na obecnej wartości, która ma znak `check`. OK wybiera i zamyka, Wstecz zamyka bez zmiany |
| `dialog` | Otwiera się tylko, gdy skutku nie można łatwo cofnąć albo gdy MediaStation potrzebuje wyboru. Fokus stoi na bezpiecznej odpowiedzi. Wstecz znaczy „Anuluj”. Każdy dialog ma odpowiedź, która zamyka go bez zmiany: „Anuluj”, a w wyborze z listy obecną wartość. Dlatego myszą też da się go zamknąć (UX-29) |
| `text-field` | Patrz [Wpisywanie tekstu](#wpisywanie-tekstu) |
| `host-tile` | OK otwiera ekran komputera w każdym stanie oprócz „Niedostępne”. Chip i linia tylko informują |
| `pinned-tile` | Cykl życia kafelka z MVP. OK uruchamia albo wraca |
| `cover-tile` | OK uruchamia grę. Długa nazwa kończy się wielokropkiem |
| `session-bar` | Lewo i Prawo między przyciskami, Dół do siatki. Góra z pierwszego rzędu siatki wraca na pasek |
| `save-status`, `page-status`, `pane-note` | Tylko informacja, bez fokusu |
| Menu gry (okładka, przypięta gra) | `appmenu` z MVP z innymi pozycjami. Klik poza menu zamyka je (UX-24) |
| `settings-button` · `settings-frame`, `section-item` · `wizard-frame` | Patrz [Home](#home) · [Ustawienia](#ustawienia) · [Kreator](#kreator-pierwszego-uruchomienia) |
| `learn-prompt`, `trial-countdown` · `osk-extra-row` · `config-error-actions` | Patrz [Nauka pilota](#nauka-pilota) · [Wpisywanie tekstu](#wpisywanie-tekstu) · [Ekran błędu konfiguracji](#ekran-błędu-konfiguracji) |

## State Patterns

### Stany kafelka komputera

Gdy pasuje więcej niż jeden stan, obowiązuje pierwszy z listy.

| Stan | Kiedy | Co widać na ekranie komputera po OK |
|---|---|---|
| W tle | Gra z MediaStation działa w tle | Pasek sesji, fokus na „Wróć do gry” |
| W tle, bez gry | Obraz z komputera jest w tle, a gry na nim już nie ma | Pasek sesji, fokus na „Wróć do obrazu” |
| Niesparowany | Moonlight zna komputer, ale nie ma pary | Instrukcja i „Otwórz Moonlight” |
| Wyłączony | Komputer nie odpowiada | Komunikat, „Sprawdź ponownie”, „Otwórz Moonlight” |
| W grze | Na tym komputerze działa gra, o której MediaStation wie. Sunshine podaje grę z każdego urządzenia, a Vibepollo tylko grę uruchomioną z tego urządzenia ([wyjątek](#nieznany-stan-gry)) | Pasek sesji, fokus na „Wróć do gry”. Po nieudanym starcie: komunikat, fokus na „Spróbuj ponownie” (UX-47) |
| Włączony | Komputer odpowiada. Nie działa na nim gra, [stan gry jest nieznany](#nieznany-stan-gry) albo na Vibepollo działa gra z innego urządzenia | Siatka gier |
| Sprawdzam | Jeszcze nie ma odpowiedzi | Zapamiętana siatka gier |

Na zakładce Game zmiana stanu nigdy nie przesuwa fokusu i nie zmienia kolejności kafelków.

Otwarty ekran komputera nie zamienia siatki na komunikat. Gdy komputer przestaje odpowiadać, zmienia się tylko linia pod nazwą, a komunikat pojawia się przy następnym wejściu albo po OK na grze. W drugą stronę ekran zmienia się sam: gdy komputer odpowie, komunikat ustępuje siatce z fokusem na pierwszej okładce. Po „Sprawdź ponownie” linia mówi „Sprawdzam…”, a przyciski zostają.

### Nieznany stan gry

Na Sunshine chip „W grze” nie zależy od urządzenia, z którego ktoś uruchomił grę. Vibepollo podaje tylko gry uruchomione z tego urządzenia, czyli z komputera, na którym działa MediaStation. MediaStation potrzebuje do tego odczytu przez HTTPS (AD-29, „Cudza gra na Vibepollo”). Spike 3.1 potwierdził samo połączenie w teście na loopbacku. Użytkownik zgodził się 2026-12-26, żeby MediaStation czytała certyfikat i klucz klienta Moonlight i używała ich tylko do pytania o działającą grę. Odczyt buduje bilet 3.3, a bilet sesji gry (3.6) na niego nie czeka. Odpowiedź prawdziwego Vibepollo sprawdzi dopiero odbiór epiki.

Stan gry jest nieznany, gdy komputer odpowiada, ale MediaStation nie wie, czy działa na nim gra. Użytkownik widzi wtedy (UX-19):

| Miejsce albo sytuacja | Co widać |
|---|---|
| Kafelek komputera | „Włączony”, bez chipa „W grze” |
| Przypięta gra | Kafelek bez chipa. OK uruchamia grę |
| Ekran komputera | Siatka gier, a nad nią podpowiedź o przypinaniu zamiast paska sesji |
| Gra, którą uruchomiła i rozłączyła ta MediaStation | „W grze” i pasek z [Wróć do gry] i [Zakończ grę], jak przy znanym stanie |
| OK na grze, która już działa | Powrót do gry, bez dialogu |
| OK na grze, gdy działa inna | Nie ma dialogu, bo MediaStation nie wie o tamtej grze. Moonlight może pokazać własne pytanie, którego pilot nie obsługuje. MediaStation je zamyka i pokazuje „Nie udało się połączyć z grą” |
| Koniec gry, rozłączenie w Moonlight albo zerwanie | Powrót na ekran, z którego gra ruszyła, bez komunikatu. MediaStation nie odróżnia tych trzech przypadków |

MediaStation nie pokazuje komunikatu o nieznanym stanie. „Włączony” jest prawdą, a użytkownik nie ma tu nic do zrobienia. Grę uruchomioną z tego urządzenia kończy się w oknie Moonlight, dlatego obok [Spróbuj ponownie] stoi [Otwórz Moonlight]. Dla Vibepollo ta tabela obowiązuje do zbudowania biletu 3.3, a potem wtedy, gdy odczyt przez HTTPS się nie uda.

**Cudza gra na Vibepollo** (AD-29, AD-30; 2026-12-27 (auto)). Gdy odczyt przez HTTPS działa, a ktoś gra na Vibepollo z innego urządzenia, komputer jest „Włączony”, bez chipa i bez komunikatu.

- **OK na tej samej grze** dołącza do niej. Po końcu gry albo po rozłączeniu użytkownik wraca na ekran, z którego gra ruszyła, bez komunikatu. Gdy obraz jest w tle, pasek mówi o obrazie i nie ma [Zakończ grę] (UX-46).
- **OK na innej grze** daje za pierwszym razem „Nie udało się połączyć z grą”, bo Vibepollo chroni tamtą grę. Przez 60 s od tej odmowy komputer podaje tamtą grę. Pasek może ją wtedy nazwać w drugim zdaniu (UX-47), kafelek może mieć „W grze”, a [Spróbuj ponownie] pokazuje dialog o innej działającej grze. Czas liczy się od odmowy, a nie od komunikatu. Po 60 s komputer jest znowu „Włączony”, a następna próba daje znowu odmowę.
- **Bez ochrony w Vibepollo.** Gdy ktoś wyłączył ją w ustawieniach Vibepollo, OK na innej grze zamyka tamtą grę bez pytania. MediaStation o tym nie wie.

Gra, którą uruchomiła i rozłączyła ta MediaStation, traci chip, gdy komputer przestaje ją podawać.

### Stany komputera z grami

| Stan listy gier | Zachowanie |
|---|---|
| Pierwsze wczytanie | „Czytam listę gier z komputera. To może potrwać do pół minuty.” Ekran nie ma wtedy fokusu, a Wstecz i Home działają. Po wczytaniu fokus staje na pierwszej okładce |
| Lista zapamiętana | Siatka od razu, a pod nazwą komputera „Odświeżam listę…”. OK na grze działa od razu |
| Odświeżona | Nowe gry dochodzą, usunięte znikają. Fokus zostaje na tej samej grze. Gdy zniknęła, fokus staje na sąsiedniej |
| Błąd odczytu | Bez zapamiętanej listy: „Nie udało się wczytać gier”, [Spróbuj ponownie], [Otwórz Moonlight]. Z zapamiętaną listą: siatka zostaje, a błąd stoi w linii pod nazwą |
| Brak zgody na listę | Vibepollo nie pozwala temu klientowi czytać listy (AD-29). Bez zapamiętanej listy: „Ten komputer nie pozwala wczytać listy gier. Zmień uprawnienia w Vibepollo na tamtym komputerze.”, [Spróbuj ponownie], [Otwórz Moonlight]. Z zapamiętaną listą: siatka zostaje, a tekst stoi w linii pod nazwą |
| Pusta | „Ten komputer nie udostępnia żadnej gry. Dodaj ją na tamtym komputerze, w Sunshine albo Vibepollo.” |
| Bez okładki | Tytuł na gradiencie. Okładka pojawia się później bez ruchu siatki |

**Fokus, gdy jego element znika.** Po końcu gry fokus staje na jej okładce, a bez niej na pierwszej. Na liście staje na sąsiednim wierszu, a przy komunikacie na jego pierwszym przycisku. Przez 500 ms po takiej zmianie OK nic nie robi, więc nikt nie uruchomi gry przez przypadek.

### Pozostałe stany

| Stan | Powierzchnia | Zachowanie |
|---|---|---|
| Lista komputerów nieczytelna (INV-4) | Game | Zostają zapamiętane komputery i przypięte gry. Kafelek Moonlight jest widoczny także wtedy, gdy użytkownik go ukrył. Bez zapamiętanych komputerów pod kafelkami stoi zdanie z Voice and Tone |
| Brak Moonlight | Game | Nie ma kafelków komputerów ani kafelka Moonlight. Gdy zakładka jest pusta, stoi zdanie pustej zakładki. Gdy Moonlight był i zniknął, kafelki mają chip „Niedostępne” |
| Moonlight starszy niż 6.2.0 | Game, ekran komputera | Kafelki komputerów i przypięte gry zostają i działają. Ekran komputera zamiast siatki pokazuje „Zaktualizuj Moonlight, żeby zobaczyć gry”, [Otwórz stronę Moonlight] (fokus) i [Otwórz Moonlight] |
| Program usunięty z Windows | Kafelek programu | Chip „Niedostępne”, linia „Nie ma tego programu”. Strona kafelka pozwala wskazać inny albo usunąć kafelek |
| Komputer przypiętej gry zniknął z Moonlight | Przypięta gra | Chip „Niedostępne”, linia „Nie ma tego komputera w Moonlight”. Menu ma „Odepnij” |
| Brak Edge | Netflix, strona WWW | Chip „Niedostępne”, linia „Zainstaluj Microsoft Edge” |
| Brak sieci | Strona WWW, Netflix | Strona błędu Edge albo serwisu. Home działa |
| Lista programów się wczytuje | Dodaj kafelek | „Szukam programów…”. Wstecz działa od razu |
| Konfiguracja nieczytelna | Shell | Patrz [Ekran błędu konfiguracji](#ekran-błędu-konfiguracji) |
| Aktualizacja starszej instalacji (INV-5) | Home | Te same kafelki, kolejność, nazwy, powitanie z imieniem i język polski, także na angielskim Windows. Nowe są tylko przycisk ustawień i komputery na końcu zakładki Game |

**„Niedostępne” (inaczej niż w MVP).** W stanach z tej tabeli chip widać od razu, bez OK. Znika sam, gdy zniknie przyczyna, bez restartu MediaStation. OK na takim kafelku nic nie robi, także na kafelku komputera.

### Ekran błędu konfiguracji

Ekran ma tekst z MVP i dwa przyciski. Wskazówkę i granicę 4 błędów podaje [Voice and Tone](#voice-and-tone). Fokus stoi na pierwszym przycisku. Zepsuty plik zostaje obok z inną nazwą.

Wybory użytkownika są w `preferences.json`. Pliki techniczne to `apps.json`, `input.json` i `settings.json`. Dobra kopia to kopia, którą MediaStation umie przeczytać i przyjąć przy starcie (AD-24).

| Przycisk | Kiedy jest | Co robi | Co widać po restarcie |
|---|---|---|---|
| „Przywróć poprzednie ustawienia” | Pierwszy, oprócz dwóch przypadków z następnego wiersza (UX-45) | Odkłada każdy zepsuty plik i przywraca jego dobrą kopię. Zepsuty plik techniczny bez dobrej kopii tylko odkłada, a wtedy działa wartość wbudowana. Pozostałe pliki zostają bez zmian | Ekran główny, jak po zwykłym starcie |
| „Zacznij od nowa” | Pierwszy tylko w dwóch przypadkach: 1. `preferences.json` jest zepsuty i nie ma dobrej kopii. 2. Pliku `preferences.json` nie ma, a zepsuty plik techniczny nie ma dobrej kopii | Odkłada całą konfigurację, wszystkie cztery pliki, razem z nauczonymi przyciskami. Zalogowania zostają | Powitanie kreatora |
| „Spróbuj jeszcze raz” | Drugi, zawsze | Czyta pliki od nowa i niczego w nich nie zmienia | Ekran główny, a gdy błąd został, ten sam ekran błędu |

**Pulpit przez około 3 s (UX-20).** Każdy z tych przycisków uruchamia MediaStation od nowa. Żadna zmiana w ustawieniach i żaden krok kreatora nie pokazuje pulpitu, więc ten wyjątek dotyczy tylko tego ekranu (AD-24, AD-25). Aktualizacja wersji działa dalej tak, jak w MVP.

| Chwila | Co widzi użytkownik |
|---|---|
| Przed, przez 3 s po OK | Ekran błędu zostaje. W miejscu przycisków stoi „Uruchamiam się od nowa. Przez chwilę zobaczysz pulpit. Nic nie naciskaj.” MediaStation ignoruje naciśnięcia |
| W trakcie, około 3 s | Pulpit Windows. MediaStation wtedy nie działa, więc naciśnięcia idą do Windows |
| Po | MediaStation na całym ekranie, z widokiem z ostatniej kolumny tabeli wyżej. Bez dodatkowego komunikatu |

- Ekran używa języka i nauczonych przycisków użytkownika, gdy da się je odczytać. Inaczej język pochodzi z Windows, a działają standardowe przyciski i pad (AD-24).
- Gdy błąd pojawia się przy pierwszym starcie nowej wersji, ekran znika sam, a MediaStation wraca do poprzedniej wersji (AD-17).

## Interaction Primitives

| Funkcja | Pilot | Pad | Klawiatura | Mysz |
|---|---|---|---|---|
| Ruch | Strzałki | Krzyżak, lewa gałka | Strzałki | — |
| OK | OK | A | Enter | Lewy klik na elemencie |
| Menu gry, kafelka | Przytrzymane OK | Przytrzymane A | Przytrzymany Enter | — |
| Wstecz | Wstecz | B | Esc | Tylko w otwartym menu: lewy klik poza nim |
| Home | Home | View i Menu razem | Home | — |
| Klawiatura ekranowa | Klawiatura | Y | F2 | — |

- Przytrzymane OK jest zawsze skrótem. Każda nowa akcja z menu ma drugą drogę: przypinanie przez „Dodaj kafelek”, odpinanie przez stronę kafelka, rozłączenie i koniec gry przez ekran komputera.
- Wstecz idzie zawsze o jeden poziom wyżej i nigdy nie pyta „Czy na pewno?”.
- Klik poza otwartym menu aplikacji albo gry zamyka menu, jak Wstecz. Fokus wraca na element, z którego menu się otworzyło. Element pod klikiem nic nie robi (UX-24). Klik poza dialogiem nic nie robi, bo każdy dialog ma odpowiedź bez zmiany (UX-29).
- Na krawędzi listy fokus staje. Nie przeskakuje na drugi koniec.
- Fokus trzyma się klucza elementu, a nie jego miejsca na liście.
- Gdy klawiatura ekranowa jest otwarta, klik działa tylko na jej klawiszach i w edytowanym polu (AD-26).
- Mysz jest dodatkiem. Element, który działa tylko z myszą, jest błędem. Wyjątki: strona WWW, okno Moonlight i instalator.

## Accessibility Floor

Podłoga z MVP obowiązuje na nowych ekranach. Dochodzi:

- Każdy stan ma słowo. Przełącznik, chip i błąd nie polegają na kolorze ani na samej ikonie.
- Tekst ma co najmniej 24 jednostki sceny i kontrast co najmniej 5.5:1. Zmierzone pary: [DESIGN.md](DESIGN.md#colors).
- Limit czasu istnieje w dwóch miejscach: krok nauki (10 s) i próba (20 s). W obu brak reakcji wybiera bezpieczny wynik.
- Gdy Windows ma wyłączone efekty animacji, fokus zmienia się bez przejścia.
- Instalator działa z klawiatury, używa kontrolek, które czyta Narrator, i szanuje skalę oraz wysoki kontrast Windows.

## Key Flows

Numeracja idzie dalej od J1–J5 z MVP.

### J6 — Gra na dowolnym komputerze

*Autor, kanapa, pilot; OKR-2*

1. Autor jest na ekranie głównym. Góra do zakładek, Prawo, Prawo: zakładka Game.
2. Dół: kafelek SALON-PC, „Włączony”. OK.
3. Ekran komputera pokazuje zapamiętane okładki od razu.
4. Strzałkami wybiera grę. OK.
5. **Kulminacja:** po chwili gra jest na całym ekranie. Autor nie zobaczył okna Moonlight z listą komputerów.
6. Home: ekran główny, kafelek SALON-PC z linią „W tle · Nocny Rajd”. OK, OK: powrót do gry.

Porażka: komputer jest wyłączony. Kafelek mówi to, zanim autor go wybierze. Autor włącza komputer, wybiera „Sprawdź ponownie” i widzi siatkę.

### J7 — Nowa aplikacja z kanapy

*Autor, pilot; OKR-1*

1. Góra do zakładek i jeszcze raz Góra: „Ustawienia”. OK. Fokus stoi na sekcji Kafelki.
2. Prawo: „Dodaj kafelek”. OK, „Program Windows”, OK.
3. Prawo skacze po literach do „P”. OK na programie.
4. Otwiera się strona nowego kafelka z linią „Zapisano”. Autor zmienia zakładkę na Audio.
5. Home. **Kulminacja:** kafelek stoi na zakładce Audio. Nikt nie otworzył pliku.

Porażka: programu nie ma na liście. Ostatni wiersz mówi, żeby dodać go do menu Start.

### J8 — Pierwszy wieczór

*Nina, Polska, komputer pod telewizorem, pad; OKR-3, OKR-4*

1. Nina pobiera plik z GitHuba. Dokumentacja prowadzi ją przez ostrzeżenie Windows.
2. Instalator potwierdza Windows i Edge, i mówi, że Moonlight jest. [Zainstaluj], [Zakończ].
3. MediaStation otwiera się na całym ekranie: „Cześć. Tu MediaStation.” Nina naciska A.
4. Krok 1, 2 i 3: naciska A, bo wartości domyślne jej pasują.
5. Krok 4: Moonlight jest wykryty, a jej komputer jest na liście. A.
6. Ekran końcowy mówi o logowaniu, o Home i o ustawieniach. „Pokaż ekran główny”.
7. **Kulminacja:** ekran główny z Netfliksem i z jej komputerem na zakładce Game. Nina nie edytowała pliku i nikogo o nic nie pytała.

Porażka: komputer jest „Niesparowany”. Krok 4 ma „Dodaj komputer” z trzema krokami. Nina paruje go w oknie Moonlight, a Home wraca do kreatora.

### J9 — Tylko Netflix

*Tom, angielski Windows, klawiatura, bez Moonlight; INV-3*

1. Instalator jest po angielsku, bo Windows Toma jest po angielsku. Mówi, że nie ma Moonlight, i idzie dalej.
2. Kreator jest po angielsku. Tom naciska Enter na kolejnych krokach.
3. Krok 4: „Moonlight plays games from another computer. Not for you? Go on.” Enter.
4. **Kulminacja:** ekran główny z kafelkiem Netflix. Zakładka Game ma jedno zdanie, a nie błąd.
5. Tom otwiera Netflix i loguje się na jego stronie klawiaturą.

Porażka: Tom nie ma Edge. Instalator ostrzegł o tym, a kafelek Netflix mówi „Install Microsoft Edge”.

### J10 — Zły przycisk

*Autor, nowy pilot*

1. Ustawienia → Pilot → „Naucz pilota”.
2. Autor myli się i pod „Prawo” naciska inny przycisk, niż chciał.
3. Próba: fokus stoi na „Cofnij”. Prawo nie działa tak, jak autor oczekuje.
4. Autor nic nie robi. **Kulminacja:** po 20 s wracają poprzednie przyciski, a linia mówi „Wróciły poprzednie przyciski”.

Porażka: autor zatwierdził złą naukę. Strzałki klawiatury i pad działają dalej, a sekcja Pilot ma „Przywróć standardowe przyciski”.

### J11 — Po aktualizacji

*Eliza, wieczór; OKR-5*

1. Eliza włącza telewizor po aktualizacji. Ekran mówi „Dobry wieczór, Eliza”.
2. Fokus stoi na kafelku Netflix, w tym samym miejscu.
3. OK. **Kulminacja:** Netflix jest zalogowany i pyta o profil jak zawsze.

Porażka: Eliza wchodzi przypadkiem w „Ustawienia”. Wstecz albo Home wraca, a samo przejście przez sekcje niczego nie zmienia.

### J12 — Strona na telewizorze

*Autor, pilot z kursorem*

1. Ustawienia → Kafelki → Dodaj kafelek → Strona WWW. Klawiatura jest już otwarta.
2. Autor wpisuje „przyklad” i klawisz „.pl”. „Gotowe”, „Dodaj kafelek”.
3. Na ekranie głównym otwiera kafelek i steruje stroną kursorem.
4. **Kulminacja:** klika pole szukania, a klawiatura ekranowa otwiera się sama.
5. Home wraca na ekran główny.

Porażka: adres jest zły. Tekst zostaje w polu, a błąd mówi, jak wygląda adres.

### J13 — Oddaję komputer

*Nina*

1. Nina otwiera „Aplikacje” w ustawieniach Windows i wybiera odinstalowanie MediaStation.
2. Czyta podpis pola i zaznacza „Usuń też moje ustawienia i zalogowania”.
3. **Kulminacja:** ostatnia strona potwierdza, że ustawienia i zalogowania zniknęły, a Moonlight został.

Porażka: jednego pliku nie da się usunąć. Ostatnia strona podaje jego folder.

## Inspiration & Anti-patterns

| Źródło (odczyt 2026-12-23) | Co bierzemy |
|---|---|
| [Microsoft: Designing for Xbox and TV](https://learn.microsoft.com/en-us/windows/apps/design/devices/designing-for-tv) | Wiersz listy ma co najmniej 64px wysokości na 1080p (nasz: 96). Przyciski i klawisze zostają przy 48–56px z MVP, bo mają duży odstęp i wyraźny fokus. Tekst główny ma co najmniej 30px, a drugorzędny 24px. Do celu najwyżej 6 ruchów |
| [Android TV: Layouts](https://developer.android.com/design/ui/tv/guides/styles/layouts) | Dwa panele dla treści z hierarchią, nie więcej |
| [Android TV: Navigation](https://developer.android.com/design/ui/tv/guides/foundations/navigation-on-tv) | Wstecz wraca do poprzedniego miejsca i nie pyta o wyjście. „Anuluj” tylko przy akcjach, których nie można cofnąć |
| [Apple: Creating a Great Text Input Experience](https://developer.apple.com/library/archive/documentation/General/Conceptual/AppleTV_PG/CreatingaGreatTextInputExperience.html) (znane tylko z opisu w wyszukiwarce) | Mało pisania na telewizorze |
| [Raymond Chen: dane użytkownika przy odinstalowaniu](https://devblogs.microsoft.com/oldnewthing/20070917-00/?p=25103) (znane tylko z opisu w wyszukiwarce) | Nie usuwać danych użytkownika bez pytania |

Odrzucone:

- **Ustawienia jako wysuwany panel nad ekranem głównym.** Za wąsko na nazwę, podpis i wartość z 3 m.
- **Osobne ekrany kreatora.** Łamią INV-2 i dają dwa miejsca do utrzymania.
- **Przycisk „Zapisz”.** Łatwo go pominąć z pilotem.
- **Potwierdzanie telefonem i kod QR do pisania.** Wymaga sieci i drugiej aplikacji. Patrz [Deferred](#deferred).
- **Osobna lista komputerów w MediaStation.** Decyzja D8 mówi, że lista pochodzi z Moonlight.

## Zmiany reguł z MVP

Pliki UX z MVP zostają bez zmian. Dla nowych biletów obowiązuje ta tabela.

| Reguła MVP | Teraz |
|---|---|
| Góra z zakładek → przycisk aktualizacji | Góra → „Ustawienia”, Lewo → „Zaktualizuj” |
| Przycisk aktualizacji to jedyny element nagłówka z fokusem | Są dwa |
| Stały viewport 1920×1080, weryfikacja tylko w tej rozdzielczości | Stała scena 1920×1080, skalowana. Weryfikacja też na 4K |
| Bez myszy, kursor ukryty | Klik działa jak OK, a klik poza otwartym menu jak Wstecz. Na stronie WWW kursor jest widoczny |
| Zakładka Game: jeden kafelek Moonlight | Komputery, Moonlight, przypięte gry |
| Pusta Audio: „Muzyka dojdzie wkrótce.” | „Dodaj aplikację w ustawieniach.” |
| Klawiatura nad ekranem Shella nie ma pola | Ma pole, gdy użytkownik edytuje tekst. Inaczej zostaje wskazówka z MVP |
| Klawiatura bez wielkich liter | W polach MediaStation ma klawisz `Aa` i rząd znaków |
| „Niedostępne” pojawia się po OK i trwa do restartu | W nowych stanach widać je od razu i znika z przyczyną |
| Każdy koniec streamu Moonlight to „Nie odpowiada” | Zwykły koniec gry to cichy powrót. Zerwanie ma komunikat |
| Menu działa tylko na uruchomionym albo zepsutym kafelku | Na przypiętej grze działa zawsze. Na kafelku komputera nie ma menu |
| OK na kafelku w tle przywraca aplikację | Kafelek komputera otwiera ekran komputera z fokusem na „Wróć do gry” |
| Strona typu `web` w tle jest wstrzymana | Dowolna strona WWW jest tylko wyciszona. Netflix bez zmian |
| Wstecz zamyka klawiaturę i zostawia tekst | W polach MediaStation Wstecz przywraca poprzedni tekst |
| Home zawsze pokazuje ekran główny | Z okna otwartego w ustawieniach, kreatorze albo na ekranie komputera wraca do tego miejsca. W kreatorze zostaje w kreatorze, a w nauce pilota jest odpowiedzią |
| Ekran błędu konfiguracji nie ma akcji | Ma dwa przyciski. Po każdym z nich widać pulpit przez około 3 s |
| Powitanie z imieniem „Eliza” na stałe | Imię z ustawień albo brak imienia |
| UI po polsku | Polski i angielski |

## Handoff do architektury

AD zmienia tylko Winston. Tabela mówi, czego UX potrzebuje, a nie jak to zbudować. Od 2026-12-24 każda potrzeba ma odpowiedź w AD-24 do AD-33. Która reguła odpowiada na którą potrzebę, mówi tabela „Potrzeby UX (H)” w [architekturze](../../initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md#zakres-initiative-shell-moonlight-settings--architektura).

| ID | Potrzeba | Dotyczy |
|---|---|---|
| H-1 | Zapis jednej wartości bez utraty pól technicznych i ręcznych zmian; ostatnia dobra kopia konfiguracji | AD-11, AD-24, AD-25 |
| H-2 | Zastosowanie zmiany bez restartu i bez widoku pulpitu. Wyjątek: ekran błędu konfiguracji (UX-20) | AD-16, AD-10 |
| H-3 | Start bez konfiguracji, stan kreatora z pamięcią kroku, rozpoznanie istniejącej instalacji | AD-11, AD-16 |
| H-4 | Klawiatura ekranowa z celem „pole MediaStation”: „Gotowe” przyjmuje, Wstecz cofa, rząd znaków i `Aa`, tekst poza logiem | AD-9 |
| H-5 | Nauka: surowy przycisk do ekranu nauki, lista przycisków systemowych, mapa bazowa nie do nadpisania, krótkie i przytrzymane Wstecz, próba, która cofa się także po awarii ekranu | AD-8, AD-11 |
| H-6 | Lewy klik jako OK na ekranach Shella | AD-8 |
| H-7 | Lista komputerów, stan (włączony, para, działająca gra) nie starszy niż 30 s, pamięć list i okładek, wynik zakończenia gry | AD-5, AD-29 |
| H-8 | Kafelki komputera i przypiętej gry w rejestrze aplikacji; jedno okno Moonlight naraz; powrót na ekran, z którego gra ruszyła; odróżnienie zwykłego końca od zerwania i od nieudanego startu | AD-5, AD-10, AD-11 |
| H-9 | Kafelek strony WWW bez sterownika: kursor, Wstecz, klawiatura na polu, własny profil; pytania strony o uprawnienia i nowe okna | AD-6, AD-8 |
| H-10 | Powrót przez Home do ustawień, kreatora albo ekranu komputera z okna, które one otworzyły | AD-15, AD-16 |
| H-11 | Lista zainstalowanych programów z ikonami; stan „program zniknął” | AD-11 |
| H-12 | Teksty w dwóch językach z jednego źródła dla Shella, klawiatury i instalatora; zmiana języka bez restartu przez użytkownika | AD-16, AD-9 |
| H-13 | Aktualizacja w domu autora zachowuje imię „Eliza”, język polski, kafelki, kolejność i profile. Nowa instalacja nie ma tego imienia | AD-11, AD-17 |
| H-14 | Instalator: sprawdzenia, dodanie WebView2 Runtime, naprawa, odmowa przy nowszej wersji, brak resztek po błędzie, odinstalowanie z wyborem danych, zamknięcie działającej aplikacji | AD-17 |
| H-15 | Ostrość na 4K przy skali Windows 100–300% w Shellu i w klawiaturze ekranowej; dowód zrzutem ekranu | AD-16, AD-9 |
| H-16 | Pilot, pad i klawiatura działają na ekranie błędu konfiguracji, choć konfiguracja jest nieczytelna | AD-8, AD-11 |
| H-17 | Zmiana kanału i ręczne sprawdzenie wersji działają bez restartu przez użytkownika | AD-17 |
| H-18 | Odczyt wersji Moonlight w instalatorze i w aplikacji; rozpoznanie, że wskazany program to Moonlight | AD-5, AD-17 |
| H-19 | Jedna wartość „start z Windows” dla instalatora, kreatora i ustawień | AD-17, AD-11 |

Kolejność cięcia, gdy epika musi zmaleć: klik jako OK (H-6), skok po literach, zapamiętana lista gier, drugi pilot. Bez nich ekrany działają dalej. Nie wolno ciąć próby po nauce, kopii konfiguracji ani drugiej drogi do nowych akcji z menu.

## Decyzje

UX-1–UX-18 są z 2026-12-23, UX-19–UX-23 z 2026-12-24, po architekturze, UX-24–UX-31 z 2026-12-25, po epice ustawień, UX-32–UX-40 z 2026-12-25, przed biletem 2.6 i biletami epiki Moonlight, UX-41–UX-45 z 2026-12-26, przed biletami 4.1, 4.3 i 4.4, a UX-46 z 2026-12-26 i UX-47 z 2026-12-27, przed biletem 3.6. UX-48 jest z 2026-12-27, przed biletem 6.4, a UX-49 z 2026-12-27, po bilecie 3.4. `(user, Dn)`: decyzja użytkownika ze [specu](../initiative-shell-moonlight-settings.md); szczegóły ekranu, które ją wykonują, są `(auto)`. `(auto)`: decyzja Sally.

| ID | Status | Decyzja | Powód |
|---|---|---|---|
| UX-1 | (user, D20) | „Działa na 4K” znaczy: ekrany MediaStation działają i są ostre. Filmy w 4K, HDR i Atmos są poza zakresem | Zgodne z briefem i z Non-goal z MVP. Obietnicę da się sprawdzić zrzutem ekranu |
| UX-2 | (auto) | Góra z zakładek idzie na „Ustawienia”, nie na „Zaktualizuj” | Cel tego samego ruchu nie może zależeć od tego, czy jest aktualizacja. Góra i OK nie mogą zacząć aktualizacji przez pomyłkę |
| UX-3 | (user, D17) | Odinstalowanie zostawia dane i daje jedno puste pole do ich usunięcia | Usunięcia nie da się cofnąć, a ponowna instalacja jest częsta |
| UX-4 | (user, D14) | Kreator pyta o język, imię, pilota, kafelki i Moonlight. Moonlight można pominąć. Do Netflixa użytkownik loguje się przy pierwszym otwarciu kafelka | Ekran logowania należy do serwisu. Każdy dodatkowy krok to ryzyko dla OKR-4 |
| UX-5 | (user, D15) | Powitanie bez imienia to pora dnia, bez avatara | Zdanie jest kompletne, a pusty avatar wygląda jak błąd |
| UX-6 | (auto) | Tekst wpisuje się klawiaturą ekranową z Netfliksa: „Gotowe” przyjmuje, Wstecz cofa | Jedna klawiatura do nauczenia i do utrzymania |
| UX-7 | (auto) | Nauka pilota tylko dodaje przyciski, a zmiana wymaga potwierdzenia nowymi przyciskami w 20 s | Wzorzec znany ze zmiany rozdzielczości w Windows. Brak reakcji jest bezpieczny |
| UX-8 | (auto) | Zmiany zapisują się od razu, bez „Zapisz” | D6 i INV-1 |
| UX-9 | (auto) | OK na kafelku komputera zawsze otwiera ekran komputera | Ten sam kafelek robi zawsze to samo. Podwójne OK i tak wraca do gry |
| UX-10 | (auto) | W UI jest „komputer”, a nie „host” | Obca osoba nie zna słowa „host” |
| UX-11 | (auto) | Kafelki są „Widoczne” albo „Ukryte” | „Wyłączony” znaczy stan komputera |
| UX-12 | (auto) | Nowe kafelki stają na końcu zakładki | Domownicy pamiętają miejsca (INV-5) |
| UX-13 | (auto) | Klik myszy działa jak OK na ekranach MediaStation | Po instalacji użytkownik trzyma mysz, a pilot z kursorem wysyła klik |
| UX-14 | (auto) | Ekran błędu konfiguracji ma dwie akcje | Obca osoba nie naprawi pliku. Bez akcji zostaje z martwym ekranem |
| UX-15 | (auto) | Gdy lista komputerów jest nieczytelna, zostają zapamiętane komputery | Aktualizacja Moonlight nie może zabrać domownikom kafelków |
| UX-16 | (user, D16) | Instalacja jest tylko dla bieżącego konta Windows, bez praw administratora. Start z Windows jest domyślnie włączony i można go odznaczyć w instalatorze | Mniej pytań i ostrzeżeń w instalatorze. Komputer pod telewizorem ma od razu pokazać MediaStation |
| UX-17 | (user, D18) | Kanał testowy widzi każdy. Ostrzeżenie mówi, że wersja testowa może mieć błędy, a powrót na stabilny kanał nie cofa wersji | Jeden ekran dla wszystkich. Ostrzeżenie stoi przed wyborem |
| UX-18 | (user, D13) | Najstarsza obsługiwana wersja Moonlight to 6.2.0 | Dopiero ona pyta komputer o gry na żywo (research, rozdział 2) |
| UX-19 | (auto), 2026-12-24, zmiana 2026-12-27 | „W grze” nie zależy od urządzenia tylko na Sunshine. Na Vibepollo dotyczy gier uruchomionych z tego urządzenia, po odczycie przez HTTPS z biletu 3.3 (zgoda użytkownika 2026-12-26, AD-29). Przed tym biletem i po nieudanym odczycie stan gry jest tam nieznany. Prawdziwe Vibepollo sprawdzi dopiero odbiór epiki. Przy nieznanym stanie gry i przy [cudzej grze na Vibepollo](#nieznany-stan-gry) komputer jest „Włączony”, bez komunikatu. Nieudany start gry ma też [Otwórz Moonlight] | „Włączony” jest prawdą. MediaStation nie może skończyć gry, o której nie wie. Grę uruchomioną z tego urządzenia można skończyć w oknie Moonlight |
| UX-20 | (auto), 2026-12-24 | Z ekranów ustawień, kreatora i błędu konfiguracji tylko ten ostatni może pokazać pulpit, przez około 3 s po OK na przycisku. Zdanie na ekranie uprzedza o nim przez 3 s | Restart jest tu konieczny (AD-24). Bez zdania pulpit wygląda jak awaria, a naciśnięcia trafiają do Windows |
| UX-21 | (auto), 2026-12-24 | Instalator zawsze pokazuje wiersz „WebView2 Runtime” i dodaje go sam. Porażka zatrzymuje instalację, zanim MediaStation się zmieni | Bez tego składnika nie ma żadnego ekranu MediaStation (AD-32). Jeden stały wiersz wystarcza na oba stany |
| UX-22 | (auto), 2026-12-24 | Ostrzeżenie o programie administratora stoi nad listą programów zawsze, a na stronie kafelka po wykryciu | Przed pierwszym uruchomieniem MediaStation nie wie, który program ma te prawa (AD-31) |
| UX-23 | (auto), 2026-12-24 | UX przyjmuje granice z AD-25 do AD-31: ustawienia działają bez restartu, nauczone strzałki i OK nie działają w każdej aplikacji, klik przy otwartej klawiaturze jest ograniczony. Dochodzą teksty dla braku zgody na listę gier i dla aplikacji, która się nie zamknęła | Bilety potrzebują tekstu dla każdego stanu, który zna architektura |
| UX-24 | (auto), 2026-12-25 | Lewy klik poza otwartym menu aplikacji albo gry zamyka menu i nic więcej nie robi | Klik na kafelku „Nie odpowiada” otwiera menu. Bez tej reguły osoba z samą myszą musi wtedy uruchomić aplikację ponownie albo ją zamknąć |
| UX-25 | (auto), 2026-12-25 | Na fizycznej klawiaturze fokus staje na „Gotowe” także po skasowaniu znaku i po znaku, którego pełne pole nie przyjmuje | Inaczej Enter naciska literę na klawiaturze ekranowej, a użytkownik chce skończyć |
| UX-26 | (auto), 2026-12-25 | UX przyjmuje teksty z biletów 1.7 i 1.8: za długi tekst, powody przy starcie z Windows i „Nieznane”. Zegar 12-godzinny ma „AM” i „PM” w obu językach | Teksty mówią, co się stało. Format godziny pochodzi z Windows, a nie z języka MediaStation |
| UX-27 | (auto), 2026-12-25 | Po OK i po Wstecz w trybie przesuwania fokus stoi na wierszu kafelka na liście | Obie drogi kończą się w tym samym miejscu, a użytkownik widzi tam kolejność |
| UX-28 | (auto), 2026-12-25 | Gdy klawiatura jest zamknięta, wynik zapisu stoi tylko w nagłówku otwartych ustawień, także po zapisie pola tekstowego | AD-26 i AD-27. Ekran główny nie dostaje nowego elementu dla rzadkiego przypadku |
| UX-29 | (auto), 2026-12-25 | Dialog znanego serwisu ma trzecią odpowiedź „Anuluj”. Każdy dialog ma odpowiedź, która zamyka go bez zmiany. Klik poza dialogiem nic nie robi | Poza otwartym menu mysz nie ma w MediaStation funkcji Wstecz. Widoczna odpowiedź jest pewniejsza niż klik poza oknem i działa tak samo z pilotem |
| UX-30 | (auto), 2026-12-25 | „Dodaj stronę mimo to” wraca do formularza z fokusem na „Dodaj kafelek”. Odpowiedź dotyczy serwisu, a nie adresu, i działa do zamknięcia formularza | Dialog pojawia się przed wyborem nazwy i zakładki. Pytanie mówi o wbudowanym kafelku serwisu, więc poprawka adresu tego samego serwisu nie zmienia odpowiedzi |
| UX-31 | (auto), 2026-12-25 | Podstrona ustawień, także strona kafelka, nie ma wyjścia samą myszą. Wychodzi się przez Wstecz albo Home | Mysz jest dodatkiem. Osoba z myszą ma też pilota, pada albo klawiaturę |
| UX-32 | (auto), 2026-12-25 | W „Dodaj kafelek” program z ukrytym kafelkiem ma podpis „Ma już ukryty kafelek”. OK otwiera stronę tego kafelka, tak jak przy widocznym, i go nie pokazuje | „Jest już na ekranie głównym” jest wtedy nieprawdą. Ktoś ukrył ten kafelek celowo, a wiersz listy nie mówi „Pokaż”. Strona otwiera się na przełączniku, więc wystarcza jedno OK więcej |
| UX-33 | (auto), 2026-12-25 | W liście z wiersza „Program” program innego kafelka jest nieaktywny, z tym samym podpisem co w UX-32. Program tego samego kafelka ma podpis „Program tego kafelka”, a OK wraca na stronę kafelka bez zapisu | Ustawienia nie tworzą dwóch kafelków z tym samym programem. Przejście na stronę innego kafelka łatwo pomylić ze zmianą programu. Wybór tego samego programu nie może usunąć ostrzeżenia o prawach administratora, bo `setProgram` je usuwa (AD-26) |
| UX-34 | (auto), 2026-12-25 | Gdy lista w „Dodaj kafelek” otworzyła stronę istniejącego kafelka, Wstecz wraca do sekcji Kafelki, na wiersz tego kafelka | Wstecz działa tak samo dla nowego i dla istniejącego kafelka. Użytkownik widzi tam stan kafelka |
| UX-35 | (auto), 2026-12-25 | W liście z wiersza „Program” fokus startowy stoi na programie tego kafelka, a bez niego na pierwszym wierszu | Tak działa każdy wybór z listy: fokus stoi na obecnej wartości |
| UX-36 | (auto), 2026-12-25 | Lista programów w sekcji Moonlight ma jeden podpis: „Obecny program”. OK na nim wraca bez zapisu. Program, który ma już kafelek, nie ma podpisu i działa jak każdy inny. Fokus startowy stoi na obecnym programie, a bez niego na pierwszym wierszu | Wybór programu Moonlight nie tworzy kafelka, więc istniejący kafelek niczego nie blokuje. Zapis obecnego programu zamienia program znaleziony automatycznie na wskazany ręcznie (AD-24) |
| UX-37 | (auto), 2026-12-25 | Po wyborze programu, który nie jest Moonlight, lista zostaje otwarta z fokusem na tym programie. Komunikat stoi w nagłówku, w miejscu „Zapisano” | Komunikat prosi o inny program, a lista jest miejscem tego wyboru |
| UX-38 | (auto), 2026-12-25 | Nad listą w sekcji Moonlight nie ma zdania o programie administratora | Zdanie mówi „Nie dodawaj”, a ta lista niczego nie dodaje |
| UX-39 | (auto), 2026-12-25 | Wstecz ze strony kafelka, którą otworzyło „Pokaż wbudowany kafelek”, wraca do sekcji Kafelki, na wiersz tego kafelka | Ta sama reguła co w UX-34. Formularz strony WWW nie jest już potrzebny |
| UX-40 | (auto), 2026-12-25 | Program bez ikony ma na liście programów symbol `web_asset` | Symbol pochodzi z AD-26, „Host obrazka”. Ten sam symbol ma wiersz programu w sekcji Kafelki |
| UX-41 | (auto), 2026-12-26 | Dialog z sekcji Pilot mówi: „Przywrócić standardowe przyciski? Nauczone przyciski przestaną działać.” [Anuluj] [Przywróć]. Pojawia się po każdym OK na „Przywróć standardowe przyciski”. Znika po odpowiedzi, Wstecz albo Home. Przyciski zmienia tylko „Przywróć” | Podpis wiersza mówi już, że MediaStation usunie przyciski. Dialog mówi skutek: użytkownik może stracić przycisk, którym teraz steruje. Dlatego „przestaną działać” zastępuje „znikną” z biletu 4.1 |
| UX-42 | (auto), 2026-12-26 | Powód nieaktywnego wiersza „Aktualizacje” to „Ta kopia MediaStation nie aktualizuje się sama.” Stoi w podpisie wiersza zawsze, gdy ta instalacja nie obsługuje aktualizacji. Znika dopiero po starcie kopii, która je obsługuje. UX przyjmuje tekst z biletu 4.3 bez zmian | Tekst jest prawdą dla każdego powodu technicznego, a dokładny powód jest w logu. Nie radzi ponownej instalacji, bo ona nie usuwa każdego powodu |
| UX-43 | (auto), 2026-12-26 | Przy nauce jednej funkcji „Ten już działa” i 10 s ciszy kończą naukę, bez próby. Linia mówi wtedy „Ten już działa” albo „Przyciski bez zmian”. W „Naucz pilota” po obu idzie następny krok | Nauka jednej funkcji nie ma następnego kroku. „Ten już działa” mówi więcej niż „Przyciski bez zmian”: użytkownik wie, że jego przycisk jest dobry |
| UX-44 | (auto), 2026-12-26 | Gdy ta instalacja nie obsługuje aktualizacji, wiersz wersji pokazuje tylko numer. OK na nim nic nie robi i nie pyta sieci | MediaStation nie może zainstalować znalezionej wersji, więc wynik sprawdzenia nic nie daje. Powód stoi w wierszu „Aktualizacje” (UX-42) |
| UX-45 | (auto), 2026-12-26 | Pierwszy przycisk na ekranie błędu konfiguracji to „Przywróć poprzednie ustawienia”. „Zacznij od nowa” zastępuje go tylko w dwóch przypadkach z AD-24. Teksty obu przycisków zostają w PL i EN, bez zdania o wartości wbudowanej | Plik techniczny bez kopii powstał zwykle po ostatnim dobrym starcie. Wartość wbudowana jest wtedy poprzednim ustawieniem, więc tekst jest prawdą. Wyjątek jest rzadki: MediaStation nie zapisała kopii. Wtedy wraca wartość domyślna, a treść pliku zostaje obok (ryzyko przyjęte w AD-24). „Zacznij od nowa” jest prawdą, bo odkłada wszystko |
| UX-46 | (auto), 2026-12-26 | Gdy obraz jest w tle, a gry na komputerze już nie ma, pasek mówi „Obraz z tego komputera jest w tle” i ma [Wróć do obrazu] i [Rozłącz], bez [Zakończ grę]. Pasek ma wtedy ikonę komputera z `host-tile` zamiast pada. OK na tej grze uruchamia ją od nowa. UX przyjmuje oba nowe teksty z AD-30 bez zmian, w PL i EN | Tekst mówi tylko o obrazie w MediaStation, więc jest prawdą także wtedy, gdy na komputerze działa inna gra. Pad sugeruje, że gra działa. „Obraz” to słowo, którym ten plik opisuje już „Rozłącz”. Kto wybiera grę, chce grać, a do obrazu wraca z ekranu komputera |
| UX-47 | (auto), 2026-12-27; tekst i pierwszeństwo: Initiative Lead | Komunikat nieudanego startu ma pierwszeństwo przed paskiem „Działa: <gra>” do następnego startu gry, z fokusem na [Spróbuj ponownie]. Gdy komputer podaje inną grę niż ta, której start się nie udał, pasek ma drugie zdanie „Na tym komputerze działa <gra>.”. Przypięta gra w stanie Failed ma je pod nazwą. Gdy komputer przestaje podawać inną grę, znika tylko drugie zdanie ([zasady](#uruchomienie-powrót-i-koniec-gry)) | Sam komunikat nie mówi, dlaczego gra nie ruszyła. Bez pierwszeństwa użytkownik widzi działającą grę i nie wie, że jego gra nie ruszyła. Zdanie jest prawdą tylko wtedy, gdy komputer podaje tamtą grę, więc potem znika. Komunikat zostaje, bo start dalej się nie udał |
| UX-48 | (auto), 2026-12-27; osobny akapit odmowy: Initiative Lead | Ostatnia strona odinstalowania mówi, co się stało z danymi, a potem, co jeszcze zostało ([teksty](#odinstalowanie)). O kopii klucza Moonlight i o odmowie mówi bez folderu. Przy odmowie prosi, żeby nie usuwać całego folderu. „Ustawienia i zalogowania są usunięte” stoi tylko przy kodzie 0. Gdy nie wiadomo, co zostało, strona ma jeden ogólny akapit. Przy kodzie innym niż 0 i 23 program zostaje, więc strona ma inny tytuł i radzi odinstalować jeszcze raz | W folderze kopii leżą klucze innych programów (AD-29). Moonlight zwykle ma na tym koncie ten sam klucz, więc kopia prawie nie zwiększa ryzyka. Usunięcie konta usuwa oba klucze. Przy odmowie folder to cały dysk albo profil, więc rada „usuń pliki z tego folderu” grozi utratą cudzych danych. Każdy skutek ma swój akapit, bo jeden wspólny ukrywa to, co zostało |
| UX-49 | (auto), 2026-12-27 | Gdy okno Moonlight się nie otworzy, ekran komputera mówi to w linii pod nazwą komputera ([zasady](#ekran-komputera)). Komunikat ekranu, przyciski i fokus zostają. UX przyjmuje tekst parowania z biletu 3.4 bez zmian, w PL i EN | Bez tekstu ekran się nie zmienia, a na niesparowanym komputerze „Otwórz Moonlight” to jedyny przycisk. Linia pod nazwą pokazuje już inne błędy tego ekranu, a instrukcja parowania musi zostać widoczna |

## Deferred

- Wpisywanie tekstu telefonem i wklejanie.
- Blokada ustawień kodem albo profil dziecka.
- Własna ikona albo okładka kafelka, wybrana przez użytkownika.
- Budzenie wyłączonego komputera z MediaStation. Dziś robi to okno Moonlight.
- Szukanie w liście gier.
- Kopia ustawień na inny komputer.
