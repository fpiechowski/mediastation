# Przegląd adwersarialny: AD initiative-shell-moonlight-settings

**Werdykt: do poprawy przed cięciem epik.** 11 znalezisk high, 9 medium, 5 low. Wszystkie 9 pytań Winstona ze specu ma odpowiedź albo termin. Wszystkie H-1..H-19 i recon 1–6 są w tabeli, ale część reguł ich nie pokrywa albo przeczy UX. Sprawdzone fakty „dziś …” o kodzie są prawdziwe. Jedno fałszywe założenie o testach to F20. Nie sprawdzałem faktów z sieci (cennik GitHub, źródła hostów, Inno).

Skróty: ARCH to `architecture-mediastation.md` (numery linii), UX to `ux-shell-moonlight-settings/EXPERIENCE.md`, AD-N to robocze AD-NEW-arch-N; po scaleniu to AD-(23+N), czyli AD-24 do AD-33. Przegląd tylko czytał pliki. Nic nie było uruchomione.

## High

**F1 — Vibepollo psuje tabelę końca sesji.** Miejsce: AD-6 „Źródła” i „Różnice hostów” (ARCH:1681), AD-7 „Koniec sesji” (ARCH:1724).
- Problem: Vibepollo po HTTP zawsze mówi „nic nie działa”. To fałsz, a nie „nieznane”. Zapas to „HTTP `currentgame`, potem własna sesja”.
- Czytanie A (HTTP 0 to prawda): rozłączenie i zerwanie dają `ended`. `gameConflict` nie powstaje. „Zakończ grę” zawsze „się udaje”.
- Czytanie B (własna sesja to działająca gra): zwykły koniec gry daje `disconnected`.
- Autor używa Vibepollo. Bilet HTTPS jest ostatni i opcjonalny. Wiersz „gra nieznana” żąda kodu wyjścia, a żywy proces z oknem Qt go nie ma.
- Poprawka: adapter daje `unknown`, gdy HTTP nie jest wiarygodne (z regułą rozpoznania). Własna sesja służy tylko do chipa „W grze”. Dodaj wiersze dla `unknown`, także dla żywego procesu bez okna. Albo przenieś HTTPS przed bilet sesji.

**F2 — Home z gry ma dwa cele.** Miejsce: AD-3 „Home i powrót” (ARCH:1599), AD-8 „Home”.
- Problem: Gra ruszyła z ekranu komputera. AD mówi: Shell zostaje na ekranie komputera. UX:256, UX:507 (J6) mówią: ekran główny z fokusem na kafelku. Powrót na ekran komputera dotyczy okna Moonlight i strony (UX:247).
- Poprawka: Home z `moonlight-session` z celem gry zawsze daje ekran główny. Pamięć ekranu dotyczy tylko okna całej aplikacji i strony z `openLink`.

**F3 — Ekran błędu przeczy UX.** Miejsce: AD-1 „Ekran błędu configu” (ARCH:1539–1544).
- Problem: AD ma trzy akcje, a `restore` bez kopii jest nieaktywny. UX:461 ma dwa przyciski. Bez kopii pierwszy przycisk mówi „Zacznij od nowa”.
- Poprawka: przyjmij regułę UX. Bez kopii pierwszy przycisk wysyła `startOver`. Drugi to `retry`.

**F4 — Stary Moonlight: AD i UX mówią odwrotnie.** Miejsce: AD-6 „Rozpoznanie Moonlight” (ARCH:1689).
- Problem: AD mówi: „komputerów i gier nie ma”. UX:455 mówi: kafelki komputerów i przypięte gry zostają i działają. Tylko siatka ma komunikat o aktualizacji.
- Poprawka: `outdated` zostawia zapamiętane komputery i przypięte gry. Blokuje tylko `list`.

**F5 — Kreator gubi powitanie.** Miejsce: AD-1 „Pola” (`wizard`) i „Tabela startu” (ARCH:1528), AD-5 „Nieznany pilot” (ARCH:1653).
- Problem: Nowa instalacja otwiera krok 1. `step: 1..4` nie ma powitania ani ekranu Koniec. UX:287 i UX:298 wymagają powitania. Nauka nieznanego pilota działa tylko tam, więc nigdy nie ruszy.
- Poprawka: `step: welcome|1..4|end`, nowa instalacja zaczyna od `welcome`. Powiedz, jak InputHub wie o powitaniu, i dodaj rekord `change` dla kroku.

**F6 — „Otwórz Moonlight” może nie działać.** Miejsce: AD-2 „Ukryty kafelek” (ARCH:1558), AD-7 „Okno Moonlight otwarte z ustawień” (ARCH:1738).
- Problem: To „zwykły start kafelka całej aplikacji”. Ukryty kafelek nie przyjmuje `LaunchApp`. `apps.json` może też nie mieć takiego wpisu. Wtedy nie ma parowania z kreatora ani z ustawień.
- Poprawka: `openMoonlight` startuje stały wewnętrzny wpis całej aplikacji. Nie zależy on od widoczności kafelka ani od `apps.json`.

**F7 — Adopcja strony `website` „jak dla `web`” nie zadziała.** Miejsce: AD-8 „Profil … Adoptowanie” (ARCH:1761).
- Problem: Kod adopcji wymaga manifestu i portu z konfiguracji (`BrowserHost.Probe.cs:185–198`). `website` nie ma manifestu, a port jest losowany. Sonda nie dojdzie do izolowanego świata (AD-7 odrzuciło go z tego powodu, ARCH:291). Reguła obcego dokumentu nawiguje na `startUrl`, którego nie ma.
- Poprawka: osobna reguła. Port z linii poleceń procesu profilu. Bez sondy, reloadu i nawigacji. Nowa sesja instaluje skrypt od nowa.

**F8 — Po restarcie MediaStation gubi sesję Moonlight.** Miejsce: AD-7 „Jedno miejsce na sesję” (ARCH:1711).
- Problem: Cel `{hostId, gameId, origin}` żyje tylko w pamięci. Dzisiejsza adopcja porównuje linię `stream <host> <app>` z wpisem configu (`MoonlightHost.cs:28–33`). Wpis `moonlight-session` nie ma `host` ani `app`. Po aktualizacji albo awarii klient działa dalej bez kafelka. Drugi start daje dwóch klientów.
- Poprawka: adopcja rozpoznaje `stream <uuid> <gra>` i odtwarza cel z katalogu, także przypiętą grę.

**F9 — W tabeli komunikatów brakuje odpowiedzi.** Miejsce: AD-3 „Komunikaty”, AD-4 krok 5, AD-7, AD-8.
- Problem: `settingResult` ma `changeId`, a `commitText` go nie ma. Nie ma komunikatu dla proponowanej nazwy strony, `knownService` (ARCH:1767), `gameConflict` ani nieudanego `endGame`. `textTyped` nie ma w tabeli. Dwa zespoły zrobią różne kontrakty.
- Poprawka: dopisz te rekordy do tabeli z polami. Daj `commitText` pole `changeId`.

**F10 — Krok 2 przejścia może odciąć aktualizacje.** Miejsce: AD-10 „Kroki przejścia” (ARCH:1819).
- Problem: Krok 2 zmienia domyślne repo, zanim repo i sekret istnieją. Bez sekretu `release.yml` „działa jak dziś” (krok 1). Tag z `master` między krokiem 2 a 5 daje wersję, która pyta nieistniejące repo. Ta instalacja nie dostanie już aktualizacji (INV-6). Nazwa repo jest też tylko propozycją.
- Poprawka: `release.yml` odmawia publikacji, gdy adres domyślny w kodzie nie równa się repo, do którego ten bieg publikuje (`RELEASES_REPO`). Krok 2 idzie po krokach 3 i 4.

**F11 — Naprawa może zostawić brak obu wersji.** Miejsce: AD-9 „Kolejność instalacji” (ARCH:1793).
- Problem: Naprawa tej samej wersji podmienia katalog, na który wskazuje zadanie. Po błędzie `--register` instalator „usuwa nowy katalog”. To jedyna kopia. AD nie ma kopii starego. Porównanie „nowsza na dysku” idzie też po `--shutdown` i po podmianie.
- Poprawka: stary katalog dostaje nazwę zapasową i wraca po błędzie. Sprawdzenie wersji idzie przed `--shutdown`.

## Medium

**F12 — `--unregister` nie może skasować własnego katalogu.** AD-9 tabela trybów (ARCH:1789). Tryb biegnie z exe w katalogu wersji. Windows nie usunie działającego exe, więc wynik to zawsze 23. Poprawka: katalogi wersji i InstallRoot usuwa Inno po wyjściu trybu.

**F13 — `--shutdown` nie ma mechanizmu.** AD-9 (ARCH:1787). W kodzie jest tylko mutex i eventy gotowości. Starsze wersje nie słuchają żadnego sygnału. Supervisor wznawia zabite dziecko. Krótki proces nie zamknie aplikacji. Poprawka: named event dla nowych wersji. Dla starych: najpierw supervisory, potem dziecko. Napisz, kto zamyka Edge i Moonlight.

**F14 — Instalacje testowe nadpiszą wpisy użytkownika.** AD-9 `--register` i „Wpis Aplikacje” (ARCH:1798). `install.ps1` przyjmuje `-InstallRoot`, `-DataRoot`, `-TaskName` (`install.ps1:47–52`), a `--register` nie. Wpis `HKCU` i skrót są jedne na konto. Check z własnym katalogiem przepisze je na folder tymczasowy, także po gotowości App. `InstallScriptTests` nie zaślepia `HKCU` ani menu Start. Poprawka: `--register` ma te parametry. `HKCU` i skrót tylko dla domyślnego InstallRoot i zadania `MediaStation`. Testy mają szew na rejestr i skrót.

**F15 — Nie wiadomo, skąd biorą się kafelki komputerów i gier.** AD-3, AD-6, AD-7 (ARCH:1711). Snapshot nie dostaje list. `moonlight` niesie komputery i gry. AD nie mówi, który komunikat daje stan „W tle” i „Uruchamiam…” na kafelku ani licznik zakładki. Nie mówi, czy `moonlight-session` jest widocznym wpisem snapshotu. Poprawka: Core składa kafelki `host-` i `game-` ze stanem w snapshocie. `moonlight-session` jest w nim ukryty.

**F16 — `configRecovery` łamie zakaz zapisu.** AD-1 „Bez zapisu przed pierwszą gotowością” (ARCH:1527). Ekran błędu działa bez gotowości (AD-17, „Błąd configu”). `restore` i `startOver` zapisują wtedy w `config\`. Poprawka: wyjątek dla `configRecovery` po akcji użytkownika, poza okresem próbnym.

**F17 — `openLink` nie ma wykonawcy.** AD-3 (ARCH:1598). AD nie mówi, kto otwiera stronę i w jakim oknie. W obcym oknie Home z klawiatury nie daje Action (AD-8, „Bramka foreground”). UX:247 wymaga powrotu przez Home. Poprawka: stronę otwiera BrowserHost jako wpis zarządzany z pełnym ekranem i kursorem.

**F18 — Unia `change` jest niepełna.** AD-3 „`change` to zamknięta unia” (ARCH:1598), tabela AD-2. Rekordy idą „po jednym na wiersz tabeli”. Brakuje dodania kafelka, usunięcia, zakładki, adresu lub programu i kroku kreatora. Poprawka: wypisz listę rekordów z polami.

**F19 — Brak reguł „brak Edge” i „brak Moonlight”.** AD-6, AD-8 „Stan Niedostępne” (ARCH:1769). UX:454 i UX:458 wymagają chipów i ukrycia kafelków. AD sprawdza tylko programy. Wbudowany rejestr zawsze ma kafelek Moonlight, więc J9 (UX:544) nie działa. Poprawka: reguła widoczności i `Unavailable` z powodami `edgeMissing` i `moonlightMissing`.

**F20 — Filtr ścieżek CI pomija plik, który czyta test.** AD-10 „Zmiany CI” (ARCH:1841). Test bramki czyta `docs/driver-hotfix.md` (`BrowserHostTests.ActionResult.cs:264`). Filtr pomija `docs/**`, więc zmiana tego pliku nie uruchomi CI. Poprawka: dodaj wyjątek i test, który porównuje filtr z plikami czytanymi przez testy.

## Low

**F21 — `ClearRejected` traci czas utworzenia.** AD-1 (ARCH:1546). Dziś liczy się też czas utworzenia pliku i czas folderu (`VersionFolderStore.cs:146–168`, DW-376). „Tylko czasy zapisu” gubi naprawę przez skopiowanie pliku. Poprawka: czas zapisu i utworzenia trzech plików.

**F22 — Pole zostaje otwarte po innym zamknięciu klawiatury.** AD-4 krok 6 (ARCH:1618). Klawiaturę zamyka też `CloseOskAfterExit` (aplikacja na wierzchu, wybudzenie), a `textClose` idzie tylko po Wstecz, Klawiaturze i Home. Poprawka: każde zamknięcie celu `shell` wysyła `textClose`.

**F23 — Spike bez wykonawcy.** AD-8 (ARCH:1766), otwarte pytania. L3 headless nie sprawdzi okien przy `--kiosk`. Nikt nie jest wskazany do próby z programem ze Sklepu przy wyłączonym `live_run`. Zdanie „sprawdza przed kodem” nie jest wtedy prawdą. Poprawka: skrypt, który uruchamia użytkownik, jak sonda Moonlight.

**F24 — Ekran błędu gubi nauczonego pilota.** AD-1 „Ekran błędu” (ARCH:1539), H-16. Zepsuty `apps.json` wyłącza też `remote.learned` z poprawnego `preferences.json`. Pilot z niestandardowymi kodami wtedy nie działa. Poprawka: czytelne `preferences.json` daje nauczone przyciski także tam.

**F25 — Pad w trybie `learning` nie ma reguły.** AD-5 „Tryb `learning`” (ARCH:1644). `source` to tylko `key|hid`. UX:183 wymaga, żeby przytrzymane B na padzie kończyło naukę. Poprawka: napisz, co InputHub robi z padem w `learning` i w próbie.

## Rozstrzygnięcie [2026-12-24 (auto), Winston]

Wszystkie 25 znalezisk przyjęte i poprawione w dokumencie przed scaleniem. Różnice od propozycji przeglądu:

- **F1:** obie poprawki naraz. Stan `unknown` ma własne wiersze, a bilet HTTPS idzie przed biletem sesji.
- **F10:** strażnik w `release.yml` i zmiana kolejności: nowy adres domyślny to teraz krok 4, po repo i tokenie użytkownika.
- **F20:** filtr pomija tylko `_bmad-output/**` i `docs/user/**`, więc `docs/driver-hotfix.md` nie potrzebuje wyjątku.
- **F23:** nowa sonda `tools/probe-tiles.ps1`, którą uruchamia użytkownik razem z sondą Moonlight.

Przegląd robił jeden niezależny agent, a rozstrzygnięcie Winston. Drugiego biegu przeglądu po poprawkach nie było (limit użycia).
