# Zakres szczegółowy: hosty Moonlight i ustawienia

Plik towarzyszy [inicjatywie](initiative-shell-moonlight-settings.md). Źródło: [brief](brief-shell-moonlight-settings/brief-shell-moonlight-settings.md) (zatwierdzony 2026-12-23), chyba że wiersz mówi inaczej.

## Dla kogo

- **Autor:** siedzi na kanapie, wybiera hosta i grę, a nową aplikację dodaje pilotem. Używa hosta Vibepollo.
- **Obca osoba z GitHuba:** ma komputer z Windows 11 pod telewizorem, chce grać przez Moonlight, oglądać Netflixa albo jedno i drugie. Zna popularne instalatory, nie zna plików config.
- **Domownicy autora:** nie zajmują się ustawieniami. Po aktualizacji nic nie może się dla nich zepsuć.

Obiecujemy:

- Windows 11 x64;
- telewizor 1080p albo 4K; na 4K ekrany MediaStation działają i są ostre (filmy w 4K, HDR i Atmos są poza zakresem);
- pad, klawiaturę albo pilot, który Windows widzi jako klawiaturę;
- klienta Moonlight 6.2.0 albo nowszego;
- hosty Sunshine i Vibepollo; inne hosty, np. Apollo, mogą działać, ale bez obietnicy.

## CAP-1: ustawienia

- Wejście: przycisk w prawym górnym rogu ekranu głównego. Jest tam już przycisk aktualizacji (punkt dla UX).
- Kafelki: włączenie, wyłączenie i kolejność.
- Własna aplikacja Windows (np. Plex, Kodi), wybrana z listy zainstalowanych programów.
- Kafelek z dowolną stroną WWW: kursor pilota albo mysz i klawiatura ekranowa. Home i Back działają. To wyjątek od reguły „D-pad wystarcza do każdej akcji”.
- Nauka przycisków pilota.
- Język aplikacji i imię w powitaniu (dziś imię jest na stałe w kodzie). Puste imię oznacza powitanie bez imienia.
- Położenie programu Moonlight, gdy aplikacja sama go nie znajdzie.
- Start MediaStation razem z Windows: domyślnie włączony, można go odznaczyć już w instalatorze.
- Kanał aktualizacji: stabilny albo testowy. Przełącznik widzi każdy, z ostrzeżeniem: wersja testowa może mieć błędy, a powrót na kanał stabilny nie cofa wersji. Klucz `update.channel` już jest (`backlog/31`).

## CAP-2: Moonlight

- Zakładka Game pokazuje kafelek każdego hosta, którego zna Moonlight. Wyłączony host ma kafelek z wyraźnym oznaczeniem.
- Kafelek hosta otwiera kafelki jego aplikacji z okładkami. Dopiero wybór aplikacji uruchamia stream.
- MediaStation pokazuje, która aplikacja działa na hoście. Można ją wznowić albo zakończyć.
- Ulubioną grę można przypiąć bezpośrednio na zakładce Game.
- Na zakładce Game jest osobny kafelek całej aplikacji Moonlight.
- Nowego hosta użytkownik dodaje i paruje w oknie Moonlight. MediaStation potem sama go pokazuje.
- Vibepollo to host jak każdy inny: MediaStation widzi go tylko przez Moonlight. Funkcje Vibepollo, których Moonlight nie pokazuje, są poza zakresem.

## CAP-3–CAP-6: droga obcej osoby

- Instalator wygląda i działa jak instalatory popularnych aplikacji. Instaluje bez praw administratora, tylko dla bieżącego użytkownika Windows. Instaluje i odinstalowuje bez PowerShell, sprawdza Edge i Moonlight, przy braku Moonlight podaje link.
- Odinstalowanie pyta, czy usunąć ustawienia i logowania. Domyślnie je zostawia.
- Po instalacji kreator prowadzi przez kroki: język, imię, pilot, aplikacje, Moonlight. Krok Moonlight można pominąć. Kreator kończy się na ekranie głównym i nie prowadzi logowania do Netflixa; użytkownik loguje się przy pierwszym otwarciu.
- Języki: polski i angielski według języka Windows. Dziś teksty są tylko po polsku.
- Dokumentacja: instalacja, przejście przez ostrzeżenie Windows, pierwsze kroki, znane ograniczenia. Jest w publicznym repo z wydaniami.
- Stan dziś: skrypt PowerShell tworzy pusty folder `config\`, a aplikacja wymaga trzech plików, więc po instalacji widać ekran błędu bez sterowania.

## CAP-7: warunki publicznego wydania

- Aplikacja jest darmowa, kod zamknięty w prywatnym repo.
- Osobne publiczne repo zawiera wydania, z których korzysta aktualizacja w aplikacji, zgłoszenia błędów i dokumentację dla użytkownika. Kodu w nim nie ma. Autor nie obiecuje terminu odpowiedzi.
- Zainstalowane aplikacje nie tracą aktualizacji przy przejściu na nowe repo. Ukrycie obecnego repo bez nowego źródła wydań zatrzymałoby je. Wyjątek: instalacja starsza niż wydanie pomostowe, która nie zaktualizuje się przed zmianą widoczności, potrzebuje instalatora (INV-6, AD-33).
- Rozdzielenie repo należy do tej inicjatywy (Program Lead, 2026-12-23). Kolejność: Winston opisuje przejście, potem wydanie z nowego źródła działa na zainstalowanych aplikacjach, a dopiero potem obecne repo przestaje być publiczne (INV-9).
- Zmianę widoczności repo i utworzenie repo z wydaniami robi sam użytkownik; żadna sesja tego nie robi.
- Pierwsze wydania nie mają podpisu kodu.

## Zmiany specu MVP

Linie [specu MVP](../initiative-mediastation-mvp/initiative-mediastation-mvp.md), które ta inicjatywa zmienia. Spec MVP opisuje dostarczone MVP i zostaje bez przepisywania.

| Linia specu MVP | Zmiana |
| --- | --- |
| Non-goal „Kafelki Moonlight per host i per gra” | Wchodzi do zakresu. Grafika kafelków to okładki z Moonlight. Vibepollo wchodzi do zakresu jako host: jego gry widać tak jak gry każdego hosta. |
| Non-goal „Wydanie open source (licencja, społeczność, wsparcie)” | Open source zostaje poza zakresem. Wchodzi publiczne, darmowe wydanie z zamkniętym kodem. Repo z kodem przestaje być publiczne. |
| Constraint „Konfiguracja to ręcznie edytowany JSON, bez UI ustawień” | Ustawienia zmienia się w aplikacji. Ręczna edycja zostaje dla wartości technicznych. |
| Constraint „Jedna maszyna i jedna powierzchnia: UM760” | Aplikacja działa też na komputerach i telewizorach innych osób. |
| Constraint „UI jest po polsku” | UI jest po polsku i po angielsku. |
| Constraint „D-pad wystarcza do każdej akcji” | Wyjątek: dowolna strona WWW wymaga kursora. |

Touch point MVP „GitHub Releases i Actions repo `fpiechowski/mediastation` (publiczne)” zmienia się razem z CAP-7.

## Ryzyka przyjęte

- Brak podpisu kodu: Windows ostrzega przy instalacji, a przy włączonym Smart App Control aplikacja może się nie uruchomić. Wracamy do decyzji, gdy autor zarabia na aplikacji albo użytkownicy zgłaszają blokady.
- Kod był publiczny od 2026-10-18; prywatne repo nie cofa kopii.
- Lista hostów zależy od wewnętrznego zapisu Moonlight; zapas to kafelek całej aplikacji.
- Moonlight 6.2.0 może mieć błąd startu streamu: zgłoszenie #2039, jeden użytkownik macOS, stream czasem kończy się błędem połączenia (research, rozdział 2.5). Pierwszy bilet Moonlight sprawdza to na prawdziwym kliencie.
- Netflix zmienia stronę: publiczna aplikacja psuje się wtedy u wszystkich naraz, a naprawia ją tylko autor.

## Punkty dla architektury i UX

AD zmienia tylko Winston. Źródło: [research](../research-shell-moonlight-settings/research-shell-moonlight-settings.md), rozdziały 4 i 11 (kod na commicie `6437203c`).

- Winston rozstrzygnął propozycje `AD-NEW-recon-1` do `-6` w AD-24 do AD-33 (2026-12-24). Punkty niżej pokazują stan sprzed tych decyzji.
- Dowolna strona WWW: dziś wpis `web` wymaga `service` z manifestem i sterownikiem (AD-6, AD-11), a kursor jest dla `web` domyślnie zablokowany (AD-8).
- Kafelki per host i gra oraz przypięcie zmieniają rejestr aplikacji (AD-11). Instalator, nowe repo i kanał dotyczą AD-17, AD-13 i AD-20. Nowe ekrany i intencje dotyczą AD-16, a tekst w ekranach ustawień AD-9.
- Kreator potrzebuje w hoście: startu bez configu, wejścia bez configu i drogi tekstu do strony.
- Research nie badał wzorców UI ustawień na ekran TV ani licencji, ani Vibepollo. Odpowiedzi Winstona są w `Notes` inicjatywy.
