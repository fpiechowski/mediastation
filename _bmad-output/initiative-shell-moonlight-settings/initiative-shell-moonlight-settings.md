---
type: initiative
title: "Hosty Moonlight i ustawienia w aplikacji"
parent: none
okrs: [OKR-1, OKR-2, OKR-3, OKR-4, OKR-5]
sources:
  - _bmad-output/initiative-shell-moonlight-settings/brief-shell-moonlight-settings/brief-shell-moonlight-settings.md
  - _bmad-output/research-shell-moonlight-settings/research-shell-moonlight-settings.md
  - _bmad-output/initiative-mediastation-mvp/initiative-mediastation-mvp.md
companions:
  - _bmad-output/initiative-shell-moonlight-settings/scope-shell-moonlight-settings.md
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md
  - _bmad-output/initiative-mediastation-mvp/ux-mediastation/DESIGN.md
after: [initiative-headless-tests]
risk: high
---

# Hosty Moonlight i ustawienia w aplikacji

## Description

Po tej inicjatywie użytkownik MediaStation zmienia ustawienia w aplikacji i nie edytuje plików. Zakładka Game pokazuje hosty z Moonlight i ich gry. Obca osoba z GitHuba instaluje aplikację graficznym instalatorem i dochodzi kreatorem do działającego ekranu głównego, po polsku albo po angielsku. Inicjatywa kończy się, gdy aplikacja jest gotowa do publicznego wydania. Źródło: [brief](brief-shell-moonlight-settings/brief-shell-moonlight-settings.md). Szczegóły zakresu: [scope](scope-shell-moonlight-settings.md).

## Outcome

Autor i obca osoba z komputerem z Windows 11 pod telewizorem instalują, ustawiają i obsługują MediaStation bez edycji plików i bez PowerShell, z celem OKR-1–OKR-5.

## OKRs

| ID | Measure | Baseline | Passable | Good | Excellent | How Measured | Owning Children |
| --- | --- | --- | --- | --- | --- | --- | --- |
| OKR-1 | Bez plików | Każda zmiana ustawień to edycja pliku | 0 otwarć pliku config przez 2 tygodnie codziennego używania | nie określono | nie określono | Relacja autora po 2 tygodniach | CAP-1, CAP-2 |
| OKR-2 | Gra z pilota | Kafelek prowadzi do jednego hosta z `apps.json` albo do okna Moonlight | Autor dochodzi z ekranu głównego do gry na dowolnym włączonym hoście samym pilotem, bez listy hostów w oknie Moonlight | nie określono | nie określono | Próba na UM760 | CAP-2 |
| OKR-3 | Czysty komputer | Po instalacji ekran „Coś nie gra w konfiguracji” | Na czystym Windows 11 instalator i kreator dają działający ekran główny, bez edycji pliku i bez PowerShell; ostrzeżenie o nieznanym wydawcy jest dozwolone | nie określono | nie określono | Próba na czystej instalacji | CAP-3, CAP-4 |
| OKR-4 | Obce osoby | Obca osoba nie uruchomi MediaStation bez pomocy | 3 osoby, które nie znają MediaStation, instalują ją same, tylko z dokumentacją, bez pytania do autora | nie określono | nie określono | 3 próby instalacji | CAP-3, CAP-4, CAP-5, CAP-6 |
| OKR-5 | Domownicy | Kafelki i logowanie do Netflixa działają | Po aktualizacji w domu autora kafelki i logowanie do Netflixa zostają bez zmian | nie określono | nie określono | Próba aktualizacji w domu autora | CAP-1, CAP-7 |

## Capabilities

Kolejność CAP-1–CAP-6 to kolejność ważności z briefu; przy cięciu tniemy od dołu, a CAP-1 i CAP-2 są równie ważne. Bez CAP-3, CAP-4 i CAP-6 nie da się spełnić OKR-3 ani OKR-4, więc ich cięcie odsuwa publiczne wydanie.

| ID | Capability / Workstream | Owning Children | OKRs Moved |
| --- | --- | --- | --- |
| CAP-1 | Ustawienia w aplikacji, obsługiwane pilotem, działające od razu | — (przed podziałem) | OKR-1, OKR-5 |
| CAP-2 | Hosty i aplikacje Moonlight na zakładce Game | — | OKR-1, OKR-2 |
| CAP-3 | Graficzny instalator: instalacja i odinstalowanie bez PowerShell, sprawdzenie Edge i Moonlight | — | OKR-3, OKR-4 |
| CAP-4 | Kreator pierwszego uruchomienia na ekranach ustawień | — | OKR-3, OKR-4 |
| CAP-5 | Wersja angielska obok polskiej: aplikacja, instalator i dokumentacja, według języka Windows | — | OKR-4 |
| CAP-6 | Dokumentacja dla użytkownika: instalacja, ostrzeżenie Windows, pierwsze kroki, znane ograniczenia | — | OKR-4 |
| CAP-7 | Warunki publicznego wydania: prywatne repo z kodem, publiczne repo z wydaniami, aktualizacja bez przerwy | — | OKR-5 |

## Invariants

- **INV-1 — Zmiana działa od razu:** MediaStation shall zastosować zmianę ustawienia bez ponownego uruchomienia czegokolwiek przez użytkownika; krótki automatyczny restart ekranu MediaStation jest dozwolony, a otwarte aplikacje działają wtedy dalej.
- **INV-2 — Wspólne ekrany:** Kreator pierwszego uruchomienia shall używać tych samych ekranów co ustawienia.
- **INV-3 — Kreator bez Moonlight:** IF użytkownik nie używa Moonlight, THEN kreator shall doprowadzić go do działającego ekranu głównego.
- **INV-4 — Granie bez listy hostów:** IF MediaStation nie umie odczytać hostów z Moonlight, THEN kafelek całej aplikacji Moonlight shall nadal pozwalać grać.
- **INV-5 — Domownicy:** IF aplikacja się aktualizuje, THEN MediaStation shall zachować kafelki i logowanie do Netflixa bez zmian.
- **INV-6 — Aktualizacje po zmianie repo:** IF wydania przechodzą do nowego publicznego repo, THEN zainstalowane aplikacje shall nadal dostawać aktualizacje.
- **INV-7 — Wartości techniczne:** MediaStation shall nadal czytać wartości techniczne edytowane ręcznie w plikach.
- **INV-8 — Reszta kontraktu MVP:** Każde dziecko tej inicjatywy shall spełniać linie Constraints specu MVP, których ta inicjatywa nie zmienia.
- **INV-9 — Kolejność rozdzielenia repo:** IF Winston nie opisał przejścia albo wydanie z nowego źródła nie działa na zainstalowanych aplikacjach, THEN obecne repo shall zostać publiczne.

## Done when

- OKR-1: autor przez 2 tygodnie codziennego używania ani razu nie otwiera pliku config.
- OKR-2: autor dochodzi z ekranu głównego do gry na dowolnym włączonym hoście samym pilotem i nie widzi po drodze listy hostów w oknie Moonlight.
- OKR-3: na czystym Windows 11 instalator i kreator prowadzą do działającego ekranu głównego; nikt nie edytuje pliku i nie używa PowerShell (ostrzeżenie o nieznanym wydawcy jest dozwolone).
- OKR-4: 3 osoby, które nie znają MediaStation, instalują ją same, tylko z dokumentacją, bez pytania do autora.
- OKR-5 i INV-5: po aktualizacji w domu autora kafelki i logowanie do Netflixa zostają bez zmian.

## Boundaries

- Non-goal: Strzałki pilota na dowolnej stronie WWW; działają tylko w serwisach z własnym sterownikiem.
- Non-goal: Sterowniki HBO Max i Disney+ (osobna inicjatywa).
- Non-goal: Własne parowanie hostów Moonlight w MediaStation; hosta dodaje i paruje się w oknie Moonlight.
- Non-goal: Instalowanie klienta Moonlight za użytkownika; instalator go wykrywa i podaje link.
- Non-goal: Mapa przycisków pada, limity czasu i inne wartości techniczne w UI.
- Non-goal: Płatności i inne formy zarabiania na aplikacji.
- Non-goal: Open source, podpis kodu, Microsoft Store i winget.
- Non-goal: Vibepollo.
- Non-goal: Samo publiczne wydanie; to osobna decyzja autora.
- Non-goal: Zmiana widoczności obecnego repo i utworzenie repo z wydaniami przez sesję agenta; robi to sam użytkownik (INV-9 mówi kiedy).
- Touch point: Klient Moonlight na PC i hosty w sieci domowej — lista hostów i aplikacji, stream, wznowienie, zakończenie; owner: CAP-2.
- Touch point: GitHub (prywatne repo z kodem, publiczne repo z wydaniami i zgłoszeniami, Actions) — budowa, wydania, aktualizacja; owner: CAP-7.
- Touch point: Microsoft Edge — przeglądarka serwisów i kafelków WWW; instalator sprawdza, czy jest; owner: CAP-3.
- Touch point: Zainstalowane programy Windows — wybór własnej aplikacji z listy; owner: CAP-1.

## References

- brief — _bmad-output/initiative-shell-moonlight-settings/brief-shell-moonlight-settings/brief-shell-moonlight-settings.md
- research — _bmad-output/research-shell-moonlight-settings/research-shell-moonlight-settings.md
- spec — _bmad-output/initiative-mediastation-mvp/initiative-mediastation-mvp.md, sekcje Constraints i Boundaries
- companion — _bmad-output/initiative-shell-moonlight-settings/scope-shell-moonlight-settings.md (zakres szczegółowy, zmiany specu MVP, punkty dla architektury i UX)
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
- experience — _bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md
- design — _bmad-output/initiative-mediastation-mvp/ux-mediastation/DESIGN.md

## Notes

- Pomysł użytkownika (TODO.md, 2026-11-27): „Showing Moonlight hosts and applications on these hosts in MediaStation” oraz „Settings and configuration inside application instead of manual editing of config files”.
- Pomysł użytkownika (2026-11-29): „Lepszy instalator, graficzny.”
- Pomysł użytkownika (2026-12-01): przełączanie kanału dystrybucji z release na prerelease w aplikacji. Dziś updater odrzuca każdy prerelease (AD-17, `src/MediaStation.Core/Update/UpdateOffer.cs`), więc to zmienia AD-17. Decision (2026-12-03, decyzja użytkownika): kanał jako klucz `update.channel` w `settings.json` idzie wcześniej, jako bilet `backlog/31`. Tu zostaje przełącznik kanału w UI ustawień.
- Decision (2026-12-03, decyzja użytkownika): przed tą inicjatywą kafelek „PC” otwiera aplikację Moonlight zamiast streamu na stałym hoście (bilet `backlog/30`). Lista hostów i aplikacji w MediaStation buduje na tym.
- Decision (2026-11-29, decyzja użytkownika): graficzny instalator należy do tej inicjatywy. Kreator pierwszego uruchomienia używa tych samych ekranów co ustawienia w aplikacji.
- Decision (2026-11-29, decyzja użytkownika): instalatorem instalują też inne osoby, nie tylko autor.
- Do rozstrzygnięcia w setupie: ta inicjatywa zmienia spec MVP (`spec-mediastation`, od 2026-12-21 złożony w `initiative-mediastation-mvp/initiative-mediastation-mvp.md`). Dotyczy to linii „Non-goal” w jego Boundaries („Kafelki Moonlight per host i per gra”, „Wydanie open source (licencja, społeczność, wsparcie)”) i linii Constraints „Konfiguracja to ręcznie edytowany JSON, bez UI ustawień”. Instalacja przez inne osoby otwiera też podpis kodu, licencję, wsparcie i dokumentację dla użytkownika oraz zmianę AD-17 (katalog instalacji, data root, aktualizacje z rollbackiem). Rozstrzygnięcia: decyzje D1–D11 niżej (2026-12-23) i [scope](scope-shell-moonlight-settings.md), sekcja „Zmiany specu MVP”.
- Decision (2026-12-23, decyzja użytkownika): setup zaczyna się teraz, przed akceptacją initiative-headless-tests. Ścieżka setupu: brief z Mary (coached). Idea: tytuł inicjatywy i pomysły zapisane wyżej. Użytkownik wybrał tę opcję pytaniem Program Leada („Teraz, brief z Mary”).
- Decision (2026-12-23, (user), D1): odbiorcy to obce osoby z GitHuba. Aplikacja idzie do publicznego wydania.
- Decision (2026-12-23, (user), D2–D4): kod przechodzi do prywatnego repo; osobne publiczne repo ma tylko wydania; aplikacja jest darmowa, kod zamknięty; bez podpisu kodu na start (unikanie kosztów, ryzyko przyjęte). Zarabianie w przyszłości nie jest wykluczone.
- Decision (2026-12-23, Program Lead) (auto): rozdzielenie repo zostaje w tej inicjatywie. Obecne repo zostaje publiczne, dopóki Winston nie opisze przejścia i wydanie z nowego źródła nie działa na zainstalowanych aplikacjach. Zmianę widoczności repo i utworzenie repo z wydaniami robi sam użytkownik; żadna sesja tego nie robi.
- Decision (2026-12-23, (user), D5): UI, instalator i dokumentacja są po polsku i po angielsku, według języka Windows.
- Decision (2026-12-23, (user), D6): ustawienia w UI to kafelki (włączenie, wyłączenie, kolejność), własna aplikacja Windows, dowolna strona WWW, nauka pilota, język, imię w powitaniu, położenie Moonlight, start z Windows i kanał aktualizacji. Wejście to przycisk w prawym górnym rogu ekranu głównego. Zmiana działa od razu; krótki automatyczny restart ekranu MediaStation jest dozwolony.
- Decision (2026-12-23, (user), D7): dowolną stronę WWW obsługuje kursor pilota albo mysz i klawiatura ekranowa. Strzałki po stronie są poza zakresem.
- Decision (2026-12-23, (user), D8): Moonlight to kafelek każdego hosta znanego klientowi (także wyłączonego), potem kafelki aplikacji z okładkami, potem stream; wznowienie i zakończenie sesji na hoście; przypięcie gry na zakładce Game; osobny kafelek całej aplikacji Moonlight. Hosta dodaje i paruje się w oknie Moonlight.
- Decision (2026-12-23, (user), D9): kolejność przy cięciu: ustawienia i Moonlight (równie ważne), instalator, kreator, angielski, dokumentacja.
- Decision (2026-12-23, (user), D10): pięć kryteriów sukcesu z briefu to materiał do „Done when”.
- Decision (2026-12-23, (user), D11): inicjatywa kończy się gotowością do publicznego wydania. Samo wydanie to osobna decyzja użytkownika. Ustawienia i Moonlight mogą wyjść wcześniej w zwykłym wydaniu.
- Decision (2026-12-23 (auto), Sofia): „Done when” to propozycja z pięciu kryteriów sukcesu briefu (D10). Użytkownik potwierdza ją później, przez Initiative Leada, po podziale na epiki.
- Decision (2026-12-23 (auto), Sofia): części 1–6 zakresu briefu to CAP-1–CAP-6, a warunki publicznego wydania, które wymagają pracy (repo), to CAP-7.
- Decision (2026-12-23 (auto), Sofia): gdy decyzja użytkownika różni się od researchu, obowiązuje decyzja użytkownika. Dotyczy R7 (lista hostów i aplikacji jest z Moonlight i na zakładce Game, a nie własna lista w MediaStation), R10 (SignPath i Certum Open Source odpadają przy zamkniętym kodzie) i pytania 11 (kafelki WWW z dowolnym adresem i aplikacje Windows w UI).
- Decision (2026-12-23 (auto), Sofia): 16 otwartych wpisów `deferred-work.md` MVP z właścicielem `initiative-shell-moonlight-settings` (DW-193–DW-195, DW-215, DW-248, DW-304, DW-305, DW-307, DW-308, DW-320, DW-385–DW-387, DW-389–DW-391) i propozycje `DW-NEW-recon-1` do `-6` przydziela sesja, która tnie na epiki.
- Source conflict: spec MVP ma Non-goal „HDR, Atmos, 4K i przełączanie trybów obrazu na TV”, a brief obiecuje działanie z telewizorem 1080p albo 4K. UX i architektura rozstrzygają, co „działa na 4K” znaczy dla ekranów MediaStation, przed cięciem epiki instalatora.
- Waits on initiative-headless-tests because: `after` tej inicjatywy; setup idzie wcześniej (decyzja z 2026-12-23 wyżej).
- Assumption: klient Moonlight nie ma polecenia, które wypisuje hosty; `moonlight list <host> --csv` daje aplikacje hosta (research, sieć, niezweryfikowane).
- Assumption: hosty są tylko w wewnętrznym, nieudokumentowanym magazynie ustawień klienta, który może się zmienić (research, sieć, niezweryfikowane).
- Assumption: `list` pyta hosta na żywo dopiero od klienta 6.2.0, więc ta wersja może być minimum (research, sieć, niezweryfikowane).
- Assumption: parowanie wymaga wpisania PIN-u po stronie hosta (research, sieć, niezweryfikowane).
- Assumption: Windows ostrzega przy pliku bez podpisu w każdej wersji, a Smart App Control może zablokować aplikację i jej aktualizacje (research, sieć, niezweryfikowane).
- Assumption: Inno Setup 7 nadaje się na instalator per użytkownik bez praw administratora (research R8, sieć, niezweryfikowane; wybór należy do architektury).
- Open question: Czy regulaminy Netflixa i innych serwisów oraz prawa do ich nazw i ikon pozwalają na publiczną, a kiedyś płatną aplikację? Właściciel: autor. Termin: przed publicznym wydaniem.
- Open question: Jaki tekst licencji użytkownika i jakie informacje o cudzych bibliotekach musi mieć aplikacja z zamkniętym kodem? Właściciel: autor, na podstawie propozycji z epiki instalatora. Termin: przed publicznym wydaniem.
- Open question: Kim są 3 osoby do próby instalacji? Właściciel: autor. Termin: przed odbiorem instalatora.
- Open question: Ile darmowych minut GitHub Actions ma prywatne repo i czy to wystarcza na obecną bramkę CI? Właściciel: Winston (architektura). Termin: przed rozdzieleniem repo.
- Open question: Jak zainstalowane aplikacje przechodzą na nowe repo z wydaniami, żeby nie stracić aktualizacji? Właściciel: Winston (architektura). Termin: przed rozdzieleniem repo.
- Open question: Jak odczytać listę hostów z Moonlight? Trzeba to sprawdzić na prawdziwym kliencie. Właściciel: Winston (architektura), potem pierwszy bilet Moonlight. Termin: przed cięciem epiki Moonlight.
- Open question: Czy odinstalowanie zostawia, czy usuwa dane użytkownika (config, profile przeglądarek z logowaniem)? Właściciel: Sally (UX). Termin: przed cięciem epiki instalatora.
- Open question: Które hosty obiecujemy (Sunshine, Apollo, GeForce Experience)? Właściciel: Winston (architektura), decyzję produktową potwierdza Initiative Lead. Termin: przed cięciem epiki Moonlight.
- Open question: Czy kreator prowadzi logowanie do serwisów i co pokazuje powitanie bez imienia? Właściciel: Sally (UX). Termin: przed cięciem epiki kreatora.
