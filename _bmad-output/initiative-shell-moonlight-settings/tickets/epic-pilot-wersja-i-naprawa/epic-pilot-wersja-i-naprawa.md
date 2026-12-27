---
type: epic
tracker_id: "MED-180"
remote: "nimbalyst://MED-180"
tracker_status: backlog
title: "Użytkownik uczy pilota, zmienia kanał i naprawia konfigurację bez plików"
parent: initiative-shell-moonlight-settings
covers: [CAP-1]
okrs: [OKR-1]
invariants: [INV-1, INV-2, INV-5, INV-7, INV-8]
sources:
  - _bmad-output/initiative-shell-moonlight-settings/initiative-shell-moonlight-settings.md
  - _bmad-output/initiative-shell-moonlight-settings/scope-shell-moonlight-settings.md
companions:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
refined: true
risk: high
---

# Użytkownik uczy pilota, zmienia kanał i naprawia konfigurację bez plików

## Description

Trzecia epika CAP-1. Sekcja Pilot z nauką i próbą (AD-28), sekcja Wersja z kanałem i ręcznym sprawdzeniem (AD-25) i ekran błędu konfiguracji z akcjami z ostatniej dobrej kopii (AD-24).

## Outcome

Autor i obca osoba naprawiają pilota, kanał i zepsutą konfigurację bez edycji pliku.

## OKRs

| ID | Measure | Baseline | Passable | Good | Excellent | How Measured | Owning Stories |
| --- | --- | --- | --- | --- | --- | --- | --- |
| OKR-1 | Bez plików | Każda zmiana ustawień to edycja pliku | 0 otwarć pliku config przez 2 tygodnie codziennego używania | nie określono | nie określono | Relacja autora po 2 tygodniach | S1, S2, S3, S4 |

## Invariants

- **INV-1 — Zmiana działa od razu:** MediaStation shall zastosować zmianę ustawienia bez ponownego uruchomienia czegokolwiek przez użytkownika; krótki automatyczny restart ekranu MediaStation jest dozwolony, a otwarte aplikacje działają wtedy dalej.
- **INV-2 — Wspólne ekrany:** Kreator pierwszego uruchomienia shall używać tych samych ekranów co ustawienia.
- **INV-5 — Domownicy:** IF aplikacja się aktualizuje, THEN MediaStation shall zachować kafelki i logowanie do Netflixa bez zmian.
- **INV-7 — Wartości techniczne:** MediaStation shall nadal czytać wartości techniczne edytowane ręcznie w plikach.
- **INV-8 — Reszta kontraktu MVP:** Każde dziecko tej inicjatywy shall spełniać linie Constraints specu MVP, których ta inicjatywa nie zmienia.

## Requirements

- **E04-REQ-01 — Nauka jednej funkcji:** WHEN użytkownik wybierze funkcję w sekcji Pilot i naciśnie nowy przycisk w 10 s, MediaStation shall przypisać ten przycisk do tej funkcji na próbę.
- **E04-REQ-02 — Odpowiedzi kroku:** IF użytkownik naciśnie przycisk, który ma już funkcję albo którego potrzebuje Windows lub pole tekstowe, albo nie naciśnie nic przez 10 s, THEN MediaStation shall odpowiedzieć według tabeli „Nauka pilota” i nie zmienić przypisań tego przycisku.
- **E04-REQ-03 — Przerwanie nauki:** IF użytkownik przytrzyma Wstecz, Esc albo B albo MediaStation straci pierwszy plan w czasie nauki, THEN MediaStation shall skończyć naukę bez zmian.
- **E04-REQ-04 — Próba:** WHEN nauka coś zmieniła, MediaStation shall dać nowe przyciski na 20 s i zapisać je tylko po „Zostaw”; IF nie ma potwierdzenia, THEN MediaStation shall przywrócić poprzednie przyciski, także gdy strona shella nie odpowiada albo App padnie.
- **E04-REQ-05 — Sterowania nie da się stracić:** MediaStation shall zawsze obsługiwać mapę bazową i pada, a nauczony przycisk shall tylko dodawać kod bez funkcji w niższej warstwie.
- **E04-REQ-06 — Nauczone przyciski działają:** MediaStation shall stosować zapisane przyciski po restarcie i na ekranie błędu konfiguracji z czytelnym `preferences.json`; Home, Wstecz i Klawiatura shall działać też nad aplikacjami.
- **E04-REQ-07 — Sekcja Pilot:** MediaStation shall pokazywać przy każdej z 8 funkcji „Standardowy” albo „Nauczony” i usuwać nauczone przyciski po dialogu z fokusem na „Anuluj”.
- **E04-REQ-08 (OKR-1) — Pełna nauka:** WHEN użytkownik wybierze „Naucz pilota”, MediaStation shall pytać po kolei o OK, Wstecz, Home, Klawiaturę, Górę, Dół, Lewo i Prawo, a po trzech krokach z rzędu bez naciśnięcia shall skończyć i zachować to, co już wie, do próby.
- **E04-REQ-09 — Bez kodów w logu:** MediaStation shall nigdy nie zapisywać w logu kodu klawisza ani usage nauki.
- **E04-REQ-10 (OKR-1) — Sprawdzenie wersji:** WHEN użytkownik naciśnie OK na wierszu wersji, MediaStation shall sprawdzić wydania bez restartu i pokazać wynik albo zacząć aktualizację do znalezionej wersji.
- **E04-REQ-11 (OKR-1) — Kanał:** WHEN użytkownik zmieni kanał aktualizacji, MediaStation shall ostrzec o wersji testowej, zapisać wybór, usunąć ofertę starego kanału i od razu sprawdzić wersję, bez cofania wersji; w trakcie pobierania sprawdzenie shall ruszyć po jego końcu, a trwające sprawdzenie shall zostać anulowane.
- **E04-REQ-12 — Instalacja bez aktualizacji:** IF ta instalacja nie obsługuje aktualizacji, THEN wiersz „Aktualizacje” shall być nieaktywny i podawać powód.
- **E04-REQ-13 — Akcje błędu:** MediaStation shall pokazać na ekranie błędu konfiguracji dwa przyciski; pierwszy to „Przywróć poprzednie ustawienia”, a „Zacznij od nowa” zastępuje go tylko wtedy, gdy `preferences.json` jest zepsuty i nie ma dobrej kopii albo gdy pliku `preferences.json` nie ma, a zepsuty plik techniczny nie ma dobrej kopii; drugi to „Spróbuj jeszcze raz”.
- **E04-REQ-14 (OKR-1) — Przywrócenie:** WHEN użytkownik wybierze „Przywróć poprzednie ustawienia”, MediaStation shall odłożyć każdy zepsuty plik pod nazwą `.broken-…`, przywrócić jego dobrą kopię, gdy ona jest, i uruchomić się od nowa; zepsuty plik techniczny bez dobrej kopii shall zostać tylko odłożony.
- **E04-REQ-15 — Od nowa:** WHEN użytkownik wybierze „Zacznij od nowa”, MediaStation shall odłożyć cztery pliki konfiguracji, zostawić profile i `data\` i uruchomić się na wartościach wbudowanych.
- **E04-REQ-16 — Jeszcze raz:** WHEN użytkownik wybierze „Spróbuj jeszcze raz”, MediaStation shall uruchomić się od nowa bez zmiany plików.
- **E04-REQ-17 — Restart z uprzedzeniem:** WHEN użytkownik wybierze akcję, MediaStation shall pokazać zdanie o restarcie zamiast przycisków, ignorować naciśnięcia i po co najmniej 3 s skończyć się kodem 19, który supervisor nie liczy jako nieudany start.
- **E04-REQ-18 — Przerwana naprawa:** IF operacja na plikach przerwie się w dowolnym kroku, THEN następny start shall pokazać ekran błędu albo naprawiony dom, a nigdy wartości migracji.
- **E04-REQ-19 — Lista odrzuconych:** WHEN pierwsza gotowość przyjdzie po naprawie z ekranu błędu, MediaStation shall usunąć odrzucenia z powodu configu i zostawić odrzucenia `notReady`.
- **E04-REQ-20 — Folder i język:** MediaStation shall podawać na ekranie błędu folder, z którego naprawdę czyta konfigurację, w języku użytkownika, a gdy nie da się go odczytać, w języku Windows.
- **E04-REQ-21 — Okres próbny:** WHILE plik próby tej wersji daje się odczytać i trwa okres próbny, MediaStation shall nie zmieniać plików w `config\` po akcji z ekranu błędu ani kończyć się kodem 19; IF pliku próby nie da się odczytać, THEN akcje shall działać jak poza okresem próbnym.

## Story Coverage Matrix

| Story | Chunky Vertical Slice | Requirements Covered | Binding Invariants | OKRs Moved |
| --- | --- | --- | --- | --- |
| **S1** (bilet 4.1) | Nauka jednego przycisku z próbą, sekcja Pilot | E04-REQ-01 do E04-REQ-07, E04-REQ-09 | INV-1, INV-2, INV-5, INV-7, INV-8 | OKR-1 |
| **S2** (bilet 4.2) | „Naucz pilota” przez osiem funkcji | E04-REQ-08, E04-REQ-02, E04-REQ-03, E04-REQ-09 | INV-2, INV-8 | OKR-1 |
| **S3** (bilet 4.3) | Sekcja Wersja: sprawdzenie i kanał | E04-REQ-10 do E04-REQ-12 | INV-1, INV-5, INV-7, INV-8 | OKR-1 |
| **S4** (bilet 4.4) | Ekran błędu konfiguracji z akcjami | E04-REQ-13 do E04-REQ-21 | INV-5, INV-7, INV-8 | OKR-1 |
| **S5** (bilet 4.5) | Akcje ekranu błędu przy nieczytelnym pliku próby | E04-REQ-21 | INV-7, INV-8 | OKR-1 |

## Done when

1. Autor uczy przycisk pilota, potwierdza go w próbie; bez potwierdzenia w 20 s wraca poprzednia mapa, także po awarii ekranu.
2. Autor zmienia kanał aktualizacji z ostrzeżeniem i sprawdza wersję bez restartu (OKR-1).
3. Przy zepsutym pliku konfiguracji pilot działa, a jeden przycisk przywraca ostatnią dobrą kopię i aplikacja startuje.
4. Fizyczny pilot autora działa z nauczonym przyciskiem na UM760.

## Boundaries

- Touch point: wiersze „Pomoc i zgłoszenia” i „Licencje” sekcji Wersja; owner: epic-dokumentacja-uzytkownika.
- Non-goal: mapa przycisków pada, limity czasu i inne wartości techniczne w UI.
- Non-goal: tłumaczenie powodów błędu konfiguracji i innych starych tekstów; owner: epic-wersja-angielska.
- Touch point: krok Pilot kreatora, „nieznany pilot” (`reportUnmapped`) i „Zacznij od nowa” z kreatorem; owner: epic-kreator-pierwszego-uruchomienia.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/initiative-shell-moonlight-settings.md, sekcje Capabilities i Invariants
- companion — _bmad-output/initiative-shell-moonlight-settings/scope-shell-moonlight-settings.md
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-28, AD-24, AD-25, AD-26, AD-17)
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md, sekcje Sekcja Pilot, Sekcja Wersja, Nauka pilota, Ekran błędu konfiguracji
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md

## Notes

- Do czasu kreatora akcja `startOver` z ekranu błędu otwiera ekran główny na wartościach wbudowanych; kreator dochodzi w epic-kreator-pierwszego-uruchomienia.
- DW-573 (stała ścieżka na ekranie błędu) należy do tej epiki: bilet 4.4.
- Cięcie, gdy epika musi zmaleć (UX): drugi pilot. Próby po nauce nie wolno ciąć.
- Decision (2026-12-25 (auto), Sofia; retro, D2): DW-594 należy do tej epiki. Naprawa z ekranu błędu konfiguracji czyści listę odrzuconych wersji według AD-17, „Po naprawie z ekranu błędu”. `restore` i `startOver` idą według AD-24, „Podmiana jednym przeniesieniem”.
- Decision (2026-12-26 (auto), Sofia, ran on ALDER): `startOver` sprawdzony z AD-24: po zmianie nazw czterech plików `config\` jest dla tabeli startu pusty, więc to nowa instalacja (`wizard.state = pending`) i ekran główny. To zgadza się z decyzją epic-ustawienia-w-aplikacji o nowej instalacji. Folder `last-good\` i pliki `.broken-…` nie liczą się w tabeli startu.
- Decision (2026-12-26 (auto), Sofia): DW-593 zamknięty bez zmiany kodu. AD-24 („Ryzyka”) przyjmuje to ryzyko, a AD-28 („Logi”) zostawia `--calibrate-input` bez zmian. `InputConfigFile` woła tylko `--calibrate-input`, a nauka pilota nie pisze `input.json`.
- Decision (2026-12-26 (auto), Sofia): 4 bilety. Nauka jest w dwóch (jedna funkcja z próbą, potem osiem), bo pierwsza część sama dowodzi najbardziej ryzykownej drogi. Sekcja Wersja i ekran błędu mają po jednym.
- Decision (2026-12-26 (auto), Sofia): pole `after: [epic-ustawienia-w-aplikacji]` usunięte z frontmattera. Bilety mają `after` na scalone bilety epiki 1, a akceptacja epiki 1 ich nie zatrzymuje. `after` w `tickets/tickets.toml` inicjatywy zostaje jako zapis kolejności.
- Decision (2026-12-26 (auto), Sofia): epika bez osobnego `prd-epic`, `ux-epic` i `arch-epic`. Zachowanie i reguły opisują UX inicjatywy, AD-24, AD-25, AD-28 i AD-17.
- Decision (2026-12-26 (auto), Sofia): „drugi pilot” w cięciu to kryterium i dowód o drugim pilocie w biletach 4.1 i 4.2. Wpis `learned` działa i tak dla każdego urządzenia (AD-28).
- Decision (2026-12-26 (auto), Sofia): bilety 4.1, 4.2 i 4.3 zmieniają sekcje ustawień i `preferences.json`, więc idą po kolei (`after`). Bilet 4.4 nie dotyka ekranów ustawień i może iść obok nich.
- Decision (2026-12-26 (auto), Sofia, ran on ALDER): decyzja (auto) z podziału epiki „`restore` tylko z kopią każdego zepsutego pliku” jest unieważniona. Obowiązuje AD-24, „Kiedy jest `restore`” (UX-45): E04-REQ-13 i E04-REQ-14.
- Decision (2026-12-26 (auto), Sofia): zmiana kanału w trakcie sprawdzenia i w trakcie pobierania idzie według AD-25 (E04-REQ-11, bilet 4.3).
- Kolizje z epic-hosty-moonlight (odczyt `tickets.toml` 2026-12-26). Wspólne pliki: sekcje i nawigacja ustawień (`SettingsScreen`, `settingsNav`), rekordy kontraktów i ich schematy (`settings`, `SettingChange`, Intents, snapshot), `Orchestrator`, `Preferences` i `SettingsReducer`, `CompositionRoot`, słowniki `strings.pl.json` i `strings.en.json`, architektura i `deferred-work.md`.
  - Bilet 4.1: z 3.8 (sekcje), 3.9 (`preferences.json`, „Dodaj kafelek”), 3.2, 3.4, 3.6 (Orchestrator, kontrakty). `InputHub` zmienia 4.1; sprawdź przy 3.6, czy sesja gry zmienia `SetInputRouting`.
  - Bilet 4.2: z 3.8 i 3.9 (sekcje) i z biletami Orchestratora jak wyżej, w mniejszym stopniu.
  - Bilet 4.3: z 3.8 (lista sekcji, `settings`) i 3.9 (`preferences.json`).
  - Bilet 4.4: tylko Orchestrator, snapshot i `CompositionRoot` (3.2 i dalsze). Najbezpieczniejszy obok Moonlight.
  - Ocena: obie epiki mogą się budować obok siebie. Konflikty to dopisania w tych samych miejscach, a nie zmiana tej samej reguły. Nie scalaj jednocześnie biletu z sekcją (4.1, 4.3) i 3.8; drugi z nich bierze `master` i bramkę od nowa.
- Decision (2026-12-27 (auto), Sofia, ran on ALDER): bilet 4.5 zamyka DW-635. E04-REQ-21 ma nową treść według AD-24, „Plik próby a akcje z ekranu błędu”.
- Bez dowodu z żywego biegu: `live_run` jest `false`. Fizycznego pilota i desktop sprawdza użytkownik w akceptacji epiki na UM760.
