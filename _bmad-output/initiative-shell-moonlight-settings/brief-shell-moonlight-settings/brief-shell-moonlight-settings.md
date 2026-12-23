---
title: "Brief: Hosty Moonlight i ustawienia w aplikacji"
template: brief
version: 1.4.0
status: final
created: "2026-12-23"
updated: "2026-12-23"
sources:
  - ../initiative-shell-moonlight-settings.md
  - ../../research-shell-moonlight-settings/research-shell-moonlight-settings.md
  - ../../initiative-mediastation-mvp/initiative-mediastation-mvp.md
  - ../../initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - ../../initiative-mediastation-mvp/brief-mediastation/brief-mediastation.md
  - ../../initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md
  - ../../backlog/story-kafelek-pc-otwiera-aplikacje-moonlight-zamiast-streamu-na-st.md
  - ../../backlog/story-kana-aktualizacji-release-albo-prerelease-w-settings-json.md
  - ../../../docs/release.md
---

# Brief: Hosty Moonlight i ustawienia w aplikacji

## Executive summary

MediaStation zamienia komputer z Windows 11 pod telewizorem w TV box obsługiwany pilotem. Dziś działa dobrze w jednym domu, bo autor ręcznie edytuje jej pliki. Ta inicjatywa usuwa tę zależność. Ustawienia trafiają do aplikacji i działają od razu. Zakładka Game pokazuje wszystkie hosty z Moonlight i ich gry, więc nikt nie wpisuje nazw w pliku.

Druga połowa to przygotowanie do publicznego wydania. Obca osoba z GitHuba instaluje MediaStation graficznym instalatorem. Kreator prowadzi ją do działającego ekranu głównego, po polsku albo po angielsku. Aplikacja jest darmowa, a jej kod przestaje być publiczny.

Inicjatywa się udała, gdy autor przez 2 tygodnie nie otwiera pliku config, a 3 osoby, które nie znają MediaStation, instalują ją same. Gdy trzeba ciąć, zostają najpierw ustawienia i Moonlight.

## Problem

**Autor** używa MediaStation na co dzień i trafia na dwie przeszkody:

- **Ustawienia są w plikach.** Każda zmiana to ręczna edycja `apps.json`, `input.json` albo `settings.json`. Aplikacja czyta te pliki tylko przy starcie, więc po zmianie trzeba ją uruchomić ponownie.
- **MediaStation nie zna hostów Moonlight.** Host to komputer, z którego Moonlight przesyła gry. Kafelek prowadzi do jednego hosta i jednej aplikacji, wpisanych w `apps.json`, albo otwiera samo okno Moonlight. Kto ma kilka hostów, nie widzi ich na ekranie głównym.

**Obca osoba z GitHuba** nie uruchomi dziś MediaStation bez pomocy. Instalacja to skrypt PowerShell. Tworzy on pusty folder `config\`, a aplikacja wymaga w nim trzech plików. Po instalacji widać więc ekran „Coś nie gra w konfiguracji”, na którym pilot i pad nie działają. Teksty są tylko po polsku, a powitanie ma na stałe wpisane imię.

**Dlaczego teraz:** MediaStation idzie do publicznego wydania.

## Solution

**Ustawienia w aplikacji.** Przycisk w prawym górnym rogu ekranu głównego otwiera widok ustawień, który obsługuje się pilotem. Zmiana działa od razu, a użytkownik niczego nie uruchamia ponownie. Dopuszczamy krótki, automatyczny restart ekranu MediaStation. Otwarte aplikacje działają wtedy dalej.

**Moonlight na ekranie głównym.**

```mermaid
flowchart LR
  G[Zakładka Game] --> H[Kafelek hosta]
  G --> M[Kafelek całej aplikacji Moonlight]
  G --> P[Przypięta gra]
  H --> A[Kafelki aplikacji hosta]
  A --> S[Stream]
  P --> S
  M --> W[Główny widok Moonlight:<br/>dodanie i parowanie hosta]
```

- Zakładka Game pokazuje kafelek każdego hosta, którego zna Moonlight. Wyłączony host też ma kafelek, z wyraźnym oznaczeniem.
- Kafelek hosta otwiera kafelki jego aplikacji, z okładkami. Dopiero wybór aplikacji uruchamia stream.
- Widać, która aplikacja działa na hoście. Można ją wznowić albo zakończyć. Dziś po zamknięciu streamu sesja na hoście trwa, a zakończyć ją można tylko w oknie Moonlight.
- Ulubioną grę można przypiąć bezpośrednio na zakładce Game.
- Nowego hosta użytkownik dodaje i paruje w oknie Moonlight. MediaStation potem sama go pokazuje.

**Droga obcej osoby.** Pobiera graficzny instalator, taki jak w popularnych aplikacjach. Instalator działa bez praw administratora i instaluje aplikację tylko dla bieżącego użytkownika Windows. Po instalacji kreator pierwszego uruchomienia prowadzi ją przez kroki: język, imię, pilot, aplikacje, Moonlight. Krok Moonlight można pominąć. Kreator kończy się na ekranie głównym i nie prowadzi logowania do Netflixa. Do Netflixa użytkownik loguje się przy pierwszym otwarciu. Kreator używa tych samych ekranów co ustawienia.

## What makes it different

MediaStation łączy pod jednym przyciskiem Home gry z Moonlight, Netflixa sterowanego strzałkami i zwykłe aplikacje Windows. Ta inicjatywa daje to osobie, która nie jest autorem.

| Alternatywa | Czego brakuje |
|---|---|
| **Nic nie robić** | Autor dalej edytuje pliki. Obca osoba dalej nie uruchomi MediaStation. |
| **Sama aplikacja Moonlight** | Pokazuje hosty i gry, ale nie ma wspólnego ekranu z filmami ani powrotu przez Home. |
| **Flex Launcher, Playnite, Steam Big Picture** | Uruchamiają aplikacje z pilota, ale nie sterują stroną serwisu i nie wyciszają aplikacji w tle (ustalenie [briefu MVP](../../initiative-mediastation-mvp/brief-mediastation/brief-mediastation.md)). |

## Who it serves

- **Autor.** Siedzi na kanapie i chce zagrać. Wybiera hosta, wybiera grę, gra. Nową aplikację dodaje pilotem, a nie w pliku.
- **Obca osoba z GitHuba.** Ma komputer z Windows 11 pod telewizorem. Chce grać przez Moonlight, oglądać Netflixa albo jedno i drugie. Zna popularne instalatory, ale nie zna plików config MediaStation. Chce mieć działający ekran główny bez pytania autora.
- **Domownicy autora.** Nie zajmują się ustawieniami. Po aktualizacji nic nie może się dla nich zepsuć.

**Co obiecujemy obcej osobie:**

- Windows 11 x64;
- telewizor 1080p albo 4K; na 4K ekrany MediaStation działają i są ostre;
- pad, klawiatura albo pilot, który Windows widzi jako klawiaturę;
- klient Moonlight w wersji 6.2.0 albo nowszej;
- hosty Sunshine i Vibepollo. Autor używa Vibepollo. Inne hosty, np. Apollo, mogą działać, ale bez obietnicy.

## Success criteria

1. **Bez plików.** Autor przez 2 tygodnie codziennego używania ani razu nie otwiera pliku config.
2. **Gra z pilota.** Autor dochodzi z ekranu głównego do gry na dowolnym włączonym hoście samym pilotem. Nie widzi po drodze listy hostów w oknie Moonlight.
3. **Czysty komputer.** Na czystym Windows 11 instalator i kreator prowadzą do działającego ekranu głównego. Nikt nie edytuje pliku i nie używa PowerShell. Ostrzeżenie Windows o nieznanym wydawcy jest dozwolone.
4. **Obce osoby.** 3 osoby, które nie znają MediaStation, instalują ją same, tylko z dokumentacją, bez pytania do autora.
5. **Domownicy.** Po aktualizacji w domu autora kafelki i logowanie do Netflixa zostają bez zmian.

## Scope

Zakres i warunki wydania to decyzje autora z 2026-12-23.

**W zakresie, w kolejności ważności.** Gdy trzeba ciąć, tniemy od dołu. Ustawienia i Moonlight są równie ważne. Bez części 3, 4 i 6 kryteria „Czysty komputer” i „Obce osoby” nie są spełnione, więc ich cięcie odsuwa publiczne wydanie.

| Nr | Część | Co obejmuje |
|---|---|---|
| 1 | **Ustawienia w aplikacji** | Lista niżej |
| 2 | **Hosty i aplikacje Moonlight** | Hosty, aplikacje z okładkami, wznowienie i zakończenie sesji, przypięcie gry, kafelek całej aplikacji Moonlight |
| 3 | **Graficzny instalator** | Instalacja i odinstalowanie bez PowerShell i bez praw administratora, tylko dla bieżącego użytkownika Windows; sprawdzenie, czy są Edge i Moonlight; pytanie przy odinstalowaniu, czy usunąć ustawienia i logowania (domyślnie zostają) |
| 4 | **Kreator pierwszego uruchomienia** | Kroki: język, imię, pilot, aplikacje, Moonlight (do pominięcia); na ekranach ustawień; bez logowania do Netflixa |
| 5 | **Wersja angielska** | Aplikacja, instalator i dokumentacja po polsku i po angielsku, według języka Windows |
| 6 | **Dokumentacja dla użytkownika** | Instalacja, przejście przez ostrzeżenie Windows, pierwsze kroki, znane ograniczenia |

**Ustawienia w pierwszej wersji:**

- kafelki: włączenie, wyłączenie i kolejność;
- własna aplikacja Windows (np. Plex, Kodi), wybrana z listy zainstalowanych programów;
- kafelek z dowolną stroną WWW, obsługiwany kursorem pilota albo myszą i klawiaturą ekranową; Home i Back działają;
- nauka przycisków pilota;
- język aplikacji i imię w powitaniu; puste imię oznacza powitanie bez imienia;
- położenie programu Moonlight, gdy aplikacja sama go nie znajdzie;
- start MediaStation razem z Windows; domyślnie włączony, można go odznaczyć już w instalatorze;
- kanał aktualizacji: stabilny albo testowy. Widzi go każdy, z ostrzeżeniem: wersja testowa może mieć błędy, a powrót na kanał stabilny nie cofa wersji.

**Warunki publicznego wydania:**

- Aplikacja jest darmowa, a kod zamknięty. Kod przechodzi do prywatnego repo. Osobne publiczne repo zawiera wydania, z których korzysta aktualizacja w aplikacji, i dokumentację dla użytkownika. Kodu w nim nie ma.
- Pierwsze wydania nie mają podpisu kodu, żeby uniknąć kosztów.
- Użytkownicy zgłaszają błędy w publicznym repo z wydaniami. Autor nie obiecuje terminu odpowiedzi.
- Inicjatywa kończy się, gdy aplikacja jest gotowa do publicznego wydania. Samo wydanie to osobna decyzja autora.
- Ustawienia i Moonlight mogą trafić do domu autora w zwykłym wydaniu, zanim gotowa jest część publiczna.

**Poza zakresem:**

- strzałki pilota na dowolnej stronie WWW; działają tylko w serwisach z własnym sterownikiem;
- sterowniki HBO Max i Disney+ (osobna inicjatywa);
- własne parowanie hostów Moonlight w MediaStation;
- funkcje Vibepollo, których Moonlight nie pokazuje; MediaStation widzi Vibepollo tylko przez Moonlight, jak każdy inny host;
- filmy w 4K, HDR i Atmos;
- instalowanie klienta Moonlight za użytkownika; instalator tylko go wykrywa i podaje link;
- mapa przycisków pada, limity czasu i inne wartości techniczne w UI; zostają w plikach;
- płatności i inne formy zarabiania na aplikacji;
- open source, podpis kodu, Microsoft Store i winget.

**Co ta inicjatywa zmienia w [specu MVP](../../initiative-mediastation-mvp/initiative-mediastation-mvp.md):**

| Linia specu MVP | Zmiana |
|---|---|
| Non-goal „Kafelki Moonlight per host i per gra” | Wchodzi do zakresu. Grafika kafelków to okładki z Moonlight. Vibepollo wchodzi do zakresu jako host: jego gry widać tak jak gry każdego hosta. |
| Non-goal „Wydanie open source (licencja, społeczność, wsparcie)” | Open source zostaje poza zakresem. Wchodzi publiczne, darmowe wydanie z zamkniętym kodem. Repo z kodem przestaje być publiczne. |
| Constraint „Konfiguracja to ręcznie edytowany JSON, bez UI ustawień” | Ustawienia zmienia się w aplikacji. Ręczna edycja zostaje dla wartości technicznych. |
| Constraint „Jedna maszyna i jedna powierzchnia: UM760 […]” | Aplikacja działa też na komputerach i telewizorach innych osób. |
| Constraint „UI jest po polsku […]” | UI jest po polsku i po angielsku. |
| Constraint „D-pad wystarcza do każdej akcji […]” | Wyjątek: dowolna strona WWW wymaga kursora. |

Non-goal specu MVP „HDR, Atmos, 4K i przełączanie trybów obrazu na TV” zostaje bez zmian. Obietnica dla telewizora 4K dotyczy tylko ekranów MediaStation.

**Decyzje architektury, które ta inicjatywa zmienia.** Treść zmian ustala Winston w [architekturze](../../initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md).

| Decyzja | Dlaczego się zmienia |
|---|---|
| AD-6 (page bundle i ServiceDriver), AD-8 (wejście) | Kafelek z dowolną stroną WWW nie ma własnego sterownika i wymaga kursora. |
| AD-9 (klawiatura ekranowa), AD-16 (kontrakty Shell ↔ Core) | Ustawienia i kreator to nowe ekrany, także z polem tekstowym. |
| AD-11 (rejestr aplikacji i konfiguracja) | Konfigurację zapisuje też aplikacja. Kafelki powstają z hostów i gier. |
| AD-13 (envelope operacyjny), AD-17 (aktualizacja z GitHub Releases), AD-20 (bramka i CI) | Kod i wydania są w dwóch repo. Dochodzi graficzny instalator i odinstalowanie. |

## Vision

MediaStation staje się aplikacją, którą osoba z komputerem pod telewizorem instaluje sama w jeden wieczór. Kolejne serwisy, najpierw HBO Max, potem Disney+, dochodzą jako aktualizacje. Autor nie wyklucza, że kiedyś będzie na niej zarabiać.

## Open questions

**Produkt i wydanie:**

| Pytanie | Kto rozstrzyga | Kiedy |
|---|---|---|
| Czy regulaminy Netflixa i innych serwisów oraz prawa do ich nazw i ikon pozwalają na publiczną, a kiedyś płatną aplikację? Nikt tego nie sprawdził. | autor | przed publicznym wydaniem |
| Jaki tekst licencji użytkownika i jakie informacje o cudzych bibliotekach musi mieć aplikacja z zamkniętym kodem? | autor, na podstawie propozycji z epiki instalatora | przed publicznym wydaniem |
| Kim są 3 osoby do próby instalacji? | autor | przed odbiorem instalatora |

**Architektura (rozstrzyga Winston):**

| Pytanie | Kiedy |
|---|---|
| Która część aplikacji zapisuje konfigurację i jak zmiana zaczyna działać bez udziału użytkownika? | przed cięciem epiki ustawień |
| Co się dzieje z konfiguracją, gdy aktualizacja się nie uda i wraca starsza wersja? Dziś starsza wersja odrzuca plik z kluczem, którego nie zna. | przed cięciem epiki ustawień |
| Jak tekst z klawiatury ekranowej trafia do ekranów MediaStation, np. imię? | przed cięciem epiki ustawień |
| Jak działa pierwsze uruchomienie bez plików config i jak działają wtedy pilot i pad? | przed cięciem epiki kreatora |
| Jaką technologią zrobić instalator i co robi instalator, a co sama aplikacja? | przed cięciem epiki instalatora |
| Jak odczytać listę hostów z Moonlight? Trzeba to sprawdzić na prawdziwym kliencie, w pierwszym bilecie Moonlight. | przed cięciem epiki Moonlight |
| Jak sprawdzić obietnicę dla Sunshine, gdy autor ma w domu Vibepollo? Research nie badał Vibepollo. | przed cięciem epiki Moonlight |
| Ile darmowych minut GitHub Actions ma prywatne repo i czy to wystarcza na obecną bramkę CI? | przed rozdzieleniem repo |
| Jak zainstalowane aplikacje przechodzą na nowe repo z wydaniami, żeby nie stracić aktualizacji? | przed rozdzieleniem repo |

**Fakty z sieci, których nikt nie sprawdził niezależnie.** Pochodzą z [researchu](../../research-shell-moonlight-settings/research-shell-moonlight-settings.md) z 2026-12-23. Wyjątkiem jest ostatni punkt. Traktujemy je jako założenia.

- Moonlight nie ma polecenia, które wypisuje hosty. Lista hostów jest tylko w jego wewnętrznym zapisie, który może się zmienić.
- Moonlight pyta hosta o listę aplikacji na żywo dopiero od wersji 6.2.0. Stąd minimalna wersja.
- Parowanie wymaga wpisania kodu PIN na hoście.
- Windows ostrzega przy każdej wersji bez podpisu. Smart App Control może zablokować aplikację i jej aktualizacje.
- Vibepollo to fork z rodziny Sunshine i Apollo ([SignPath](https://signpath.org/projects/vibepollo), [README Vibeshine](https://github.com/Nonary/vibeshine)). To wynik krótkiego wyszukiwania, a nie researchu.

**Ryzyka, które przyjmujemy:**

- **Brak podpisu kodu.** Windows ostrzega przy instalacji, a na komputerach z włączonym Smart App Control aplikacja może się nie uruchomić. Wracamy do decyzji, gdy autor zaczyna zarabiać na aplikacji albo użytkownicy zgłaszają blokady.
- **Kod był publiczny od 2026-10-18.** Zmiana repo na prywatne nie cofa kopii, które ktoś już zrobił.
- **Lista hostów zależy od wewnętrznego zapisu Moonlight.** Gdy MediaStation nie umie go odczytać, kafelek całej aplikacji Moonlight nadal pozwala grać.
- **Moonlight 6.2.0 może mieć błąd startu streamu.** Jeden użytkownik (macOS) zgłosił, że stream czasem kończy się błędem połączenia. Według researchu nowszego wydania jeszcze nie ma. Pierwszy bilet Moonlight sprawdza to na prawdziwym kliencie.
- **Netflix zmienia stronę.** Publiczna aplikacja psuje się wtedy u wszystkich naraz, a naprawia ją tylko autor.
