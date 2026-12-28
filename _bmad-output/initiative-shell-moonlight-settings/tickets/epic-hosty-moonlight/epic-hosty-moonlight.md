---
type: epic
tracker_id: "MED-183"
remote: "nimbalyst://MED-183"
tracker_status: backlog
title: "Zakładka Game pokazuje hosty Moonlight i ich gry"
parent: initiative-shell-moonlight-settings
covers: [CAP-2]
okrs: [OKR-1, OKR-2]
invariants: [INV-1, INV-2, INV-4, INV-5, INV-8]
sources:
  - _bmad-output/initiative-shell-moonlight-settings/initiative-shell-moonlight-settings.md
  - _bmad-output/initiative-shell-moonlight-settings/scope-shell-moonlight-settings.md
companions:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
after: []
refined: true
risk: high
---

# Zakładka Game pokazuje hosty Moonlight i ich gry

## Description

Katalog Moonlight tylko do odczytu (AD-29), jedna sesja Moonlight z rozpoznaniem jej końca (AD-30), ekran komputera, przypięte gry, kafelek całej aplikacji i sekcja Moonlight w ustawieniach.

## Outcome

Autor dochodzi z ekranu głównego do gry na dowolnym włączonym hoście samym pilotem, bez listy hostów w oknie Moonlight.

## OKRs

| ID | Measure | Baseline | Passable | Good | Excellent | How Measured | Owning Stories |
| --- | --- | --- | --- | --- | --- | --- | --- |
| OKR-1 | Bez plików | Każda zmiana ustawień to edycja pliku | 0 otwarć pliku config przez 2 tygodnie codziennego używania | nie określono | nie określono | Relacja autora po 2 tygodniach | 3.8, 3.9 |
| OKR-2 | Gra z pilota | Kafelek prowadzi do jednego hosta z `apps.json` albo do okna Moonlight | Autor dochodzi z ekranu głównego do gry na dowolnym włączonym hoście samym pilotem, bez listy hostów w oknie Moonlight | nie określono | nie określono | Próba na UM760 | 3.2–3.4, 3.6–3.12 |

## Invariants

- **INV-1 — Zmiana działa od razu:** MediaStation shall zastosować zmianę ustawienia bez ponownego uruchomienia czegokolwiek przez użytkownika; krótki automatyczny restart ekranu MediaStation jest dozwolony, a otwarte aplikacje działają wtedy dalej.
- **INV-2 — Wspólne ekrany:** Kreator pierwszego uruchomienia shall używać tych samych ekranów co ustawienia.
- **INV-4 — Granie bez listy hostów:** IF MediaStation nie umie odczytać hostów z Moonlight, THEN kafelek całej aplikacji Moonlight shall nadal pozwalać grać.
- **INV-5 — Domownicy:** IF aplikacja się aktualizuje, THEN MediaStation shall zachować kafelki i logowanie do Netflixa bez zmian.
- **INV-8 — Reszta kontraktu MVP:** Każde dziecko tej inicjatywy shall spełniać linie Constraints specu MVP, których ta inicjatywa nie zmienia.

## Requirements

- **E03-REQ-01 — Komputery na zakładce Game:** MediaStation shall pokazywać na zakładce Game kafelek każdego komputera znanego Moonlight i usuwać go, gdy komputer zniknie z Moonlight.
- **E03-REQ-02 — Stan komputera:** WHILE komputery są widoczne, MediaStation shall pokazywać stan nie starszy niż 30 s, a bez widocznych komputerów i przypiętych gier shall nie pytać sieci.
- **E03-REQ-03 — Nieczytelna lista:** IF MediaStation nie umie odczytać listy komputerów, THEN shall zostawić zapamiętane komputery i pokazać kafelek całej aplikacji Moonlight.
- **E03-REQ-04 — Pamięć:** MediaStation shall pokazywać ostatni dobry odczyt komputerów, gier i okładek od razu.
- **E03-REQ-05 — Dane prywatne:** MediaStation shall nie zapisywać klucza klienta, adresów ani nazw komputerów w logu ani w fixture'ach repo.
- **E03-REQ-06 — Tylko odczyt:** MediaStation shall nie zapisywać niczego w danych Moonlight i nie parować komputerów.
- **E03-REQ-07 — Ekran komputera:** WHEN użytkownik otworzy komputer, MediaStation shall pokazać jego gry z okładkami w kolejności z Moonlight, bez ukrytych.
- **E03-REQ-08 — Stany listy gier:** IF listy nie da się pokazać, THEN MediaStation shall nazwać powód i dać drogę dalej.
- **E03-REQ-09 — Okno Moonlight:** WHEN użytkownik otworzy okno Moonlight z ekranu komputera albo z ustawień, Home i zamknięcie okna shall wracać w to miejsce.
- **E03-REQ-10 — Program Moonlight:** MediaStation shall znaleźć Moonlight albo przyjąć program wskazany z listy, a brak i wersję starszą niż 6.2.0 shall pokazać jasnym tekstem.
- **E03-REQ-11 — Sekcja Moonlight:** Sekcja shall pokazywać komputery, kroki dodania komputera, „Odśwież listę” i link do strony Moonlight.
- **E03-REQ-12 — Działająca gra:** MediaStation shall podawać działającą grę jako `game`, `none`, `noneOwn` albo `unknown`, nigdy nie traktować `unknown` jak `none` i nie mówić przy `noneOwn`, że na komputerze nic nie działa.
- **E03-REQ-13 (OKR-2) — Granie z pilota:** WHEN użytkownik wybierze grę, MediaStation shall uruchomić ją albo do niej wrócić samym pilotem, bez listy komputerów w oknie Moonlight.
- **E03-REQ-14 — Koniec gry:** MediaStation shall odróżnić zwykły koniec, rozłączenie, zerwanie i nieudany start w zakresie, na który pozwala stan komputera, i wrócić na ekran, z którego gra ruszyła.
- **E03-REQ-15 — Jeden klient:** MediaStation shall mieć najwyżej jednego klienta Moonlight, także po własnym restarcie; klientem jest też kafelek programu z `Moonlight.exe` (AD-30).
- **E03-REQ-16 — Rozłącz i zakończ:** MediaStation shall dawać „Rozłącz” i „Zakończ grę” jako osobne akcje i pytać przed zakończeniem cudzej albo poprzedniej gry, o której mówi stan komputera.
- **E03-REQ-17 (OKR-1) — Przypinanie:** MediaStation shall pozwalać przypiąć i odpiąć grę bez edycji pliku.
- **E03-REQ-18 — Przypięta gra:** WHEN użytkownik naciśnie OK na przypiętej grze, która może ruszyć, MediaStation shall uruchomić ją od razu i pokazywać na kafelku jej stan.
- **E03-REQ-18 — Stan przy ukrytych komputerach (AD-29):** WHILE na zakładce Game widać przypiętą grę, a wszystkie komputery są ukryte, żadna aplikacja nie ma stanu `Foreground` i ekran nie jest wygaszony, Orchestrator shall co 20 s pytać o stan tylko komputery widocznych przypiętych gier; IF nie widać żadnej przypiętej gry ani żadnego komputera, THEN shall nie pytać żadnego.
- **E03-REQ-19 — Prawdziwy magazyn:** MediaStation shall czytać komputery z magazynu klienta Moonlight w formacie potwierdzonym raportem sondy.
- **E03-REQ-20 — Prawdziwa lista i argument:** MediaStation shall czytać gry z `list --csv` i podawać klientowi argument hosta potwierdzony raportem sondy.
- **E03-REQ-21 — Vibepollo i Sunshine:** Testy katalogu shall biec na fixture'ach obu hostów.
- **E03-REQ-22 — Spłacony dług hosta:** MediaStation shall usunąć wady z DW-304, DW-305, DW-307, DW-320, DW-385, DW-387, DW-389 i DW-391 (DW-308 zamyka `E03-REQ-15`).
- **E03-REQ-23 — Dwa języki i ostrość:** MediaStation shall brać teksty nowych ekranów ze słowników `pl` i `en` i rysować je ostro przy skali 1, 1,5 i 3.

## Done when

1. Zakładka Game pokazuje każdy komputer znany Moonlight, także wyłączony z wyraźnym oznaczeniem (OKR-2).
2. Autor otwiera komputer, widzi gry z okładkami, uruchamia grę, wraca do niej i ją kończy samym pilotem, na hoście Vibepollo na UM760.
3. Autor przypina grę i uruchamia ją z zakładki Game.
4. Przy nieczytelnej liście komputerów kafelek całej aplikacji Moonlight nadal pozwala grać (INV-4).
5. Testy katalogu biegną na fixture'ach Vibepollo i Sunshine, a klucz klienta i adresy nie trafiają do logu.
6. W sekcji Moonlight autor wskazuje program Moonlight z listy, a „Otwórz Moonlight” na podstronie „Dodaj komputer” otwiera jego okno i wraca na tę podstronę.

## Boundaries

- Non-goal: parowanie hostów w MediaStation; hosta dodaje się w oknie Moonlight.
- Non-goal: instalowanie klienta Moonlight.
- Non-goal: funkcje Vibepollo, których Moonlight nie pokazuje.
- Touch point: kreator, krok Moonlight; owner: epic-kreator-pierwszego-uruchomienia.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/initiative-shell-moonlight-settings.md, sekcje Capabilities i Invariants
- companion — _bmad-output/initiative-shell-moonlight-settings/scope-shell-moonlight-settings.md
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-29, AD-30)
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md, sekcje Sekcja Moonlight, Moonlight
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md

## Notes

- Raport `tools/probe-moonlight.ps1` z UM760 (sonda z epic-ustawienia-w-aplikacji; użytkownik uruchamia ją i pięć startów gry, ok. 10 min) jest wejściem tej epiki. Bez raportu zespół buduje port, ekrany, sesję i pamięć na sztucznych danych; od raportu zależą tylko czytnik magazynu, parser CSV i argument hosta.
- Spike odczytu działającej gry przez HTTPS (klucz w SChannel) idzie przed biletem sesji (AD-29).
- Decision (2026-12-26, użytkownik, przekazana przez Program Leada i Initiative Leada): TAK, MediaStation może czytać certyfikat i klucz klienta Moonlight i używać ich tylko do pytania o działającą grę (AD-29). Użytkownik wie, że klucz nie trafia do danych ani logów MediaStation, na czas połączenia stoi w nazwanym kontenerze CNG na jego koncie, a po awarii zostaje tam do następnego startu. Klucz nie uruchamia ani nie kończy gier. Szersze użycie wymaga nowej zgody. Zamyka to pytanie o klucz; bilet 3.3 nie czeka już na odpowiedź.
- Decision (2026-12-27, użytkownik, przekazana przez Program Leada 3af06777): TAK, zgoda na czytanie klucza zostaje po poprawionym opisie (`eaa15df5`). Użytkownik wie, że Vibepollo po HTTPS pokazuje tylko grę uruchomioną z tego urządzenia, i że Vibepollo może zamknąć cudzą grę bez pytania, gdy jego ochrona jest wyłączona. Zakres zgody się nie zmienia, a bilet 3.3 zostaje (AD-29 „Potwierdzenie zgody”).
- Open question: kto da dowód dla Sunshine: drugi komputer przy akceptacji albo jedna z 3 osób z OKR-4? Bez dowodu dokumentacja mówi „sprawdzone tylko w testach”. Właściciel: autor. Termin: przed akceptacją tej epiki.
- DW-304, DW-305, DW-307, DW-308, DW-320, DW-385, DW-387, DW-389 i DW-391 należą do tej epiki.
- Cięcie, gdy epika musi zmaleć (UX): skok po literach, zapamiętana lista gier.
- Decision (2026-12-25 (auto), Sofia): epika bez osobnego `prd-epic`, `ux-epic` i `arch-epic`. Zachowanie i reguły opisują UX inicjatywy, AD-29 i AD-30.
- Decision (2026-12-25 (auto), Sofia, ran on ALDER): 11 biletów w `tickets/tickets.toml`. 3.1 to spike HTTPS, 3.2 to tracer. Tickety 3.10 i 3.11 czekają na raport `tools/probe-moonlight.ps1` (`unknown`, `refined: false`); reszta powstaje na sztucznych danych i na nie nie czeka.
- Decision (2026-12-25 (auto), Sofia): do biletu 3.10 adapter produkcyjny nie ma czytnika, więc wydanie z biletami 3.2–3.9 nie pokazuje domownikom komputerów i nie zmienia ich ekranu (INV-5).
- Decision (2026-12-25 (auto), Sofia): czytanie certyfikatu i klucza klienta jest tylko w bilecie 3.3. Cofnięcie decyzji AD-29: porzuć 3.3, usuń `3` z `after` biletu 3.6, a AD-29 zmieni Winston. Spike 3.1 zostaje jako zapis wiedzy.
- Decision (2026-12-25 (auto), Sofia): dowód dla Sunshine nie ma biletu. Fixture'y robią bilety 3.2, 3.3 i 3.11, a próba na prawdziwym Sunshine należy do akceptacji epiki.
- Decision (2026-12-25 (auto), Sofia): wpisy deferred work. DW-304, DW-305, DW-320, DW-385, DW-387, DW-389, DW-391: bilet 3.5. DW-308: bilet 3.6. DW-307: bilet 3.7.
- Decision (2026-12-25 (auto), Sofia): podział stoi na kryteriach biletów 2.1, 2.2, 2.5 i 2.6, które dopiero powstają. Przed budową sprawdź go jeszcze raz z gotowym kodem.
- Decision (2026-12-25 (auto), Sofia): `live_run` jest `false`. Punkty żywe w planach to `not-applicable`, powód `live checks off`; UM760 to best-effort w `verify` i akceptacja epiki.
- Decision (2026-12-25 (auto), Sofia, wejście Initiative Leada): obrazki idą jako `ImageRef` z hostem `images`, a App nie usuwa plików z `data\images` (AD-26, decyzja Winstona). Pierwszy zapis okładek jest w bilecie 3.4, a pomiar prawdziwych okładek w 3.11 i na UM760. Średni rozmiar okładki ponad 2 MB zwraca decyzję „Bez sprzątania data\images” (AD-26) do Initiative Leada: zgłoś to w handoffie pod `Open`. Pole `moonlightProgramKey` buduje bilet 3.8.
- Decision (2026-12-25 (auto), Sofia, decyzja Program Leada): epika nie czeka na całe epiki 1 i 2 (`after: []`). Czekają bilety: `after` w `tickets/tickets.toml`. Reguła startu budowy i bilety 2.7, 2.8: `Notes` inicjatywy.
- Decision (2026-12-26 (auto), Sofia, ran on ALDER): podział sprawdzony z kodem 2.x i AD-29 po arch-8; liczba i kolejność biletów bez zmian. Bilet 3.2 dostał odczyt magazynu przy starcie i po końcu Moonlight, 3.4 `refreshHosts` z `hostId`, 3.8 `refreshHosts` bez `hostId` i jednego klienta Moonlight dla hostów `moonlight` i `native` (reguła 2.11). DW-607 należy do biletu 3.5. DW-605, DW-606, DW-608 i DW-609 zostają w backlogu.
- Decision (2026-12-26 (auto), Sofia, ran on ALDER): po AD-30 „Kafelek programu z `Moonlight.exe`” reguła jednego klienta (E03-REQ-15) obejmuje też wpis `native` z programem Moonlight. Regułę buduje bilet 3.6, a wybrany program daje jej bilet 3.8.
- Fakt (2026-12-26, UM760, host Vibepollo, relacja użytkownika): przy aplikacji Steam Big Picture zamknięcie aplikacji na hoście (krok 3 sondy) NIE zakończyło streamu. To jedna obserwacja, dla aplikacji-launchera. Użytkownik doda na hoście konkretną grę, sprawdzi to samo i ponowi sondę. Sonda nie jest jeszcze zrobiona; bilety 3.10 i 3.11 czekają dalej.
- Decision (2026-12-26 (auto), Sofia, ran on ALDER): po AD-30 `gameEnded` (arch-10) bilet 3.6 podzielony. Regułę jednego klienta poza sesją i DW-308 buduje nowy bilet 3.12, a nie 3.6; epika ma 12 biletów. Bilet 3.10 czeka także na 3.12, bo od niego domownik może uruchomić prawdziwą grę.
- Decision (2026-12-26 (auto), Initiative Lead): bilet 3.6 nie czeka na 3.3. Sesja działa na `unknown`, a 3.3 po zgodzie użytkownika dodaje pewny stan bez zmiany reguł AD-30 (AD-29 „Kolejność”). Zastępuje to część o `after` biletu 3.6 w decyzji z 2026-12-25 o bilecie 3.3.
- Plan akceptacji UM760: gdy bilet 3.3 jest zbudowany, szukaj w logu `source: https`, bo zapas HTTP ukrywa błąd HTTPS.
- Plan akceptacji UM760, próba cudzej gry (AD-29 „Cudza gra na Vibepollo”): gra z innego urządzenia działa, a użytkownik uruchamia inną grę z UM760. Zapisz pierwszy wynik, wynik ponowienia w ciągu 60 s i wersję Vibepollo. Planu akceptacji jeszcze nie ma; przenieś tę próbę do niego.
- Decision (2026-12-27 (auto), Sofia, ran on ALDER): arch-13 (AD-29, AD-30, `eaa15df5`): nowa wartość `noneOwn`. Zmienione `E03-REQ-12`, `E03-REQ-16` i bilety 3.6, 3.7, 3.10, 3.11; liczba i kolejność biletów bez zmian. Na Vibepollo MediaStation nie widzi gry z innego urządzenia, więc pyta przed zakończeniem tylko o grę, o której mówi stan komputera.
- Notatka dla 3.10 (z 3.2, 2026-12-26 (auto)): czytnik implementuje `IMoonlightStoreReader` (`src/MediaStation.App/Hosts/Catalog`) i wchodzi w `CompositionRoot` w miejsce `reader: null`. Tylko czyta, bez sieci. Zwraca `StoreRead.Ok` albo `StoreRead.Unreadable` (`readFailed`, `accessDenied`, `unknownFormat`); wyjątek daje warn `moonlightStoreReadFailed`. Nazwy, adresy i uuid nie idą do logu. Czytnik loguje liczbę złych adresów, bo komputer bez adresu wygląda jak wyłączony.
- Notatka dla 3.8 i 3.10 (z 3.2): port nie ma wartości „Moonlight nie jest zainstalowany”. Czytnik nie może wtedy dać `Ok` z pustą listą, bo to kasuje pamięć.
- Notatka dla 3.9 (z 3.2): nowy kafelek w Game bez zapisanej kolejności staje przed komputerami.
- Bramka bazowa epiki (2026-12-26, ALDER): `master` 815ee320/5dafeba8, `GATE PASS`, DOTNET 7500/0/0, .NET SDK 10.0.402, `__COMPAT_LAYER` puste, suma kroków 2331,5 s. Od DW-616 bramka biegnie z `NO_COLOR=1` (naprawia backlog-63).
- Plan akceptacji UM760, próba cudzej gry, czas komunikatu (UX-47): zmierz czas od OK na grze do komunikatu „Nie udało się połączyć z grą” i zapisz, czy [Spróbuj ponownie] naciśnięte zaraz po nim pokazuje pytanie o inną grę (60 s liczy się od odmowy Vibepollo, a `startingTimeout` to domyślnie 30 s). Planu akceptacji jeszcze nie ma; przenieś tę linię do niego.
- Plan akceptacji UM760, `list` na żywo (AD-29): dodaj grę w Vibepollo, nie otwieraj okna Moonlight i otwórz ekran komputera w MediaStation. Nowa gra jest na liście. Raport sondy tego nie rozstrzyga.
- Decision (2026-12-27 (auto), Sofia, ran on ALDER): arch-14 (`24aed128`) i UX-47 (`09ff6c5c`): bilety 3.6, 3.7 i 3.9 dostały kryteria i wiersze o innej grze po nieudanym starcie. Doszło kryterium `E03-REQ-18` o stanie przy ukrytych komputerach, a `E03-REQ-02` obejmuje teraz przypięte gry (AD-29). Liczba i kolejność biletów bez zmian.
- Notatka dla 3.8 (z 2.7, 2026-12-27): komunikat `programs` ma od 2.7 pozycje bez `exe` (programy ze Sklepu). `setMoonlightProgram` nie może ich przyjąć.
- Notatka dla 3.6 (z 3.4): ekran komputera nie ma jeszcze pola działającej gry w `moonlight`. OK na okładce nic nie robi. Miejsce paska sesji (96 px na `tabs-top`) jest puste. Bilet 3.6 dodaje te trzy rzeczy.
- Notatka dla 3.8 (z 3.4): `refreshHosts` ma wymagane `hostId`. Bilet 3.8 robi z niego pole opcjonalne.
- Notatka dla 3.11 (z 3.4): czytnik gier implementuje `IMoonlightGamesReader`. Produkcja dostaje dziś `null`. Pomiar rozmiaru prawdziwych okładek należy do 3.11.
- Decision (2026-12-27 (auto), Epic Lead, ran on ALDER): merge 3.4 (`0e4d6b81`) bez nowej bramki po zmianie `master` (`9fd00e13`). Zmiana dodała w `.gitignore` tylko `/.leads/`, `/USER-ACTIONS.md`, `/USER-ACTIONS.md.tmp` z komentarzem. Process Lead potwierdził. Bramka: `GATE PASS` na `e0a903c1` z `master` `3a73d68e`, DOTNET 8163/0/0.
- Decision (2026-12-27 (auto), Sofia, ran on ALDER): raport sondy z UM760 jest w repo: `um760-moonlight-probe-report.json` (wszystkie kroki PASS, bez danych osobowych). Bilety 3.10 i 3.11 już na niego nie czekają (`unknown` usunięte, `refined: true`); `after` bez zmian. Zastępuje to linie o czekaniu na raport wyżej.
- Fakt (2026-12-27, UM760, host Vibepollo, relacja użytkownika): konkretna gra dodana w Vibepollo przez `Command`, starty 3 i 5: po zamknięciu gry stream kończy się sam. Aplikacja Steam Big Picture (launcher) streamu nie kończyła.
- Decision (2026-12-27 (auto), Sofia, ran on ALDER): w tabeli AD-30 „Co zmieniłoby regułę” pasuje pierwszy wiersz. Reguła zostaje, a bilet 3.11 nie buduje zmiany. Dopisek w AD-30 należy do Initiative Leada (Winston). Wskazówka dla użytkownika (`Command`, nie `Detached command`) jest w `Notes` epiki dokumentacji.
- Decision (2026-12-27 (auto), Sofia, ran on ALDER): UX-49 jest w bilecie 3.8 (klucz `computer.openMoonlightFailed`, DW-636). DW-637 i DW-638 należą do biletu 3.11.
- Decision (2026-12-27 (auto), Sofia, ran on ALDER): arch-15 (AD-29 „Potwierdzenie zgody”) i UX-47 sprawdzone z biletami 3.6 i 3.7: bez sprzeczności.
- Notatka dla 3.6 (z 3.8, note 6): [Otwórz Moonlight] na pasku sesji używa `openFailure` z komunikatu `moonlight` i znaku `opened` z 3.8. Kryteria UX-49 obowiązują też tam.
- Notatka dla 3.9 (z 3.8, note 9): przypięta gra dostaje stan `Unavailable` z powodem `moonlightMissing` z tego samego miejsca, które daje go kafelkom komputerów.
- Notatka dla 3.10 (z 3.8, note 10): Core nie czyta magazynu, gdy Moonlight brakuje. Czytnik nie może zwrócić pustego `Ok` w miejsce „nie zainstalowano”, bo skasuje pamięć komputerów.
- Notatka dla 3.11 (z 3.8, note 11): Core nie prosi o gry, gdy Moonlight brakuje albo jest starszy niż 6.2.0. Czytnik `list --csv` bierze skuteczną ścieżkę z 3.8.
- Notatka dla 3.12 (z 3.8, note 12): skuteczna ścieżka Moonlight stoi w stanie Core. Test Orchestratora „kafelek programu z tym plikiem i gra” należy do 3.12.
- 2026-12-28 (auto), z 3.6: dla 3.7 — po wyniku `conflict` nie ma dialogu. Dla 3.12 — cała aplikacja Moonlight i sesja gry mogą teraz żyć jednocześnie.
- 2026-12-28 (auto), z 3.6, otwarte dla UX (EXPERIENCE.md): dwie linie kafelka „W tle” nie mają wzorca; `appCloseFailed` przy starcie używa tekstu `settings.closeFailed`; `dialog.hide.computer` jest nowy.
- 2026-12-28 (auto), z 3.6, otwarte dla architektury (AD-26, AD-29, AD-30): nowe nazwy kontraktu (kody `gameResult`, pola `moonlight` i snapshotu, `gameId` w `focusRequest`, `StreamWindowLost`, limit 1,8 s); brakuje reguł: użytkownik, który poszedł dalej, nie dostaje `focusRequest`; Core wysyła `StopApp` po wyniku przy żywym kliencie.
- 2026-12-28 (auto), z 3.6, odbiór na UM760 (best-effort): start, Home i powrót, rozłączenie, koniec gry, kody wyjścia klienta, 3 s.
- 2026-12-28 (auto), z 3.12, do Winstona: pola `StopApp.Disconnect`, `AppWindowAttached.Game`, `ProbeExisting.Games` i zamknięcie drugiego przejętego klienta po restarcie nie mają reguły (AD-30, AD-10).
- 2026-12-28 (auto), z 3.12: dawny wpis nadal loguje `host` (DW-670). Prawdziwego klienta i restart sprawdza tylko odbiór na UM760.
- 2026-12-28 (auto), z 3.7, dla 3.9: `endGame`, `disconnectGame`, `endingGame` i errorCode `endFailed` są gotowe; przypięta gra używa ich w menu i w linii pod kafelkiem. Dla szukania obcego klienta: proces `Moonlight.exe quit` nie jest klientem.
- 2026-12-28 (auto), z 3.7: poprawka 74a0b86d (kafelek czeka na „Zakończ grę”, busy przy startującym kliencie) nie miała osobnego przeglądu. Winston: nazwy w AD-26/AD-30, `replaceRunning` w AD-30, świeży odczyt przed quit. Sally: teksty dla gry bez nazwy i odmów unknownGame/busy. UM760: quit z uuid, kod quit bez gry, okno Qt, brak stanu kafelka w czasie quit.
- 2026-12-28 (auto), z 3.10: Moonlight zainstalowany, ale nigdy nieuruchomiony, daje „nieczytelny” i pokazuje ukryty kafelek Moonlight; zostaje tak (otwarte pytanie o pustą listę). Winston: AD-29 nie opisuje odczytu z kopii, reguły brakującej tablicy, limitu 5 s, odłożonego pliku ani nowych wpisów logu. UM760: bez komputerów na zakładce Game sprawdź log `moonlightStoreUnknownShape`.
- 2026-12-28 (auto), z 3.11: AD-29 do uzupełnienia o listę gier z `list <uuid> --csv` i uuid w `stream`/`quit`/adopcji (Winston). Punkty odbioru na UM760 są w handoffie 3.11 i w planie biletu.
- 2026-12-29 (auto), z 3.9: Winston — AD-26 bez `launchGame.appId` i nowych pól kontraktu. Sally — brak źródła dla „Start again” i „Dodaj komputer w sekcji Moonlight.”; teksty pustych stanów „Game from Moonlight” mówią o przyciskach, których nie ma. Poprawki z przeglądu 3.9 nie miały drugiego przeglądu (DW-679..DW-682).
