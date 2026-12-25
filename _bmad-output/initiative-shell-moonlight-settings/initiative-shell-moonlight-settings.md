---
type: initiative
tracker_id: "MED-177"
remote: "nimbalyst://MED-177"
tracker_status: backlog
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
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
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
| OKR-1 | Bez plików | Każda zmiana ustawień to edycja pliku | 0 otwarć pliku config przez 2 tygodnie codziennego używania | nie określono | nie określono | Relacja autora po 2 tygodniach | epic-ustawienia-w-aplikacji, epic-wlasne-kafelki, epic-hosty-moonlight, epic-pilot-wersja-i-naprawa |
| OKR-2 | Gra z pilota | Kafelek prowadzi do jednego hosta z `apps.json` albo do okna Moonlight | Autor dochodzi z ekranu głównego do gry na dowolnym włączonym hoście samym pilotem, bez listy hostów w oknie Moonlight | nie określono | nie określono | Próba na UM760 | epic-hosty-moonlight |
| OKR-3 | Czysty komputer | Po instalacji ekran „Coś nie gra w konfiguracji” | Na czystym Windows 11 instalator i kreator dają działający ekran główny, bez edycji pliku i bez PowerShell; ostrzeżenie o nieznanym wydawcy jest dozwolone | nie określono | nie określono | Próba na czystej instalacji | epic-instalator, epic-kreator-pierwszego-uruchomienia |
| OKR-4 | Obce osoby | Obca osoba nie uruchomi MediaStation bez pomocy | 3 osoby, które nie znają MediaStation, instalują ją same, tylko z dokumentacją, bez pytania do autora | nie określono | nie określono | 3 próby instalacji | epic-instalator, epic-kreator-pierwszego-uruchomienia, epic-wersja-angielska, epic-dokumentacja-uzytkownika |
| OKR-5 | Domownicy | Kafelki i logowanie do Netflixa działają | Po aktualizacji w domu autora kafelki i logowanie do Netflixa zostają bez zmian | nie określono | nie określono | Próba aktualizacji w domu autora | epic-ustawienia-w-aplikacji, epic-osobne-repo-wydan |

## Capabilities

Kolejność CAP-1–CAP-6 to kolejność ważności z briefu; przy cięciu tniemy od dołu, a CAP-1 i CAP-2 są równie ważne. Bez CAP-3, CAP-4 i CAP-6 nie da się spełnić OKR-3 ani OKR-4, więc ich cięcie odsuwa publiczne wydanie.

| ID | Capability / Workstream | Owning Children | OKRs Moved |
| --- | --- | --- | --- |
| CAP-1 | Ustawienia w aplikacji, obsługiwane pilotem, działające od razu | epic-ustawienia-w-aplikacji, epic-wlasne-kafelki, epic-pilot-wersja-i-naprawa | OKR-1, OKR-5 |
| CAP-2 | Hosty i aplikacje Moonlight na zakładce Game | epic-hosty-moonlight | OKR-1, OKR-2 |
| CAP-3 | Graficzny instalator: instalacja bez praw administratora dla bieżącego użytkownika Windows i odinstalowanie, bez PowerShell; sprawdzenie Edge i Moonlight | epic-instalator | OKR-3, OKR-4 |
| CAP-4 | Kreator pierwszego uruchomienia na ekranach ustawień: język, imię, pilot, aplikacje, Moonlight (do pominięcia) | epic-kreator-pierwszego-uruchomienia | OKR-3, OKR-4 |
| CAP-5 | Wersja angielska obok polskiej: aplikacja, instalator i dokumentacja, według języka Windows | epic-wersja-angielska | OKR-4 |
| CAP-6 | Dokumentacja dla użytkownika: instalacja, ostrzeżenie Windows, pierwsze kroki, znane ograniczenia | epic-dokumentacja-uzytkownika | OKR-4 |
| CAP-7 | Warunki publicznego wydania: prywatne repo z kodem, publiczne repo z wydaniami, zgłoszeniami i dokumentacją, aktualizacja bez przerwy | epic-osobne-repo-wydan | OKR-5 |

## Invariants

- **INV-1 — Zmiana działa od razu:** MediaStation shall zastosować zmianę ustawienia bez ponownego uruchomienia czegokolwiek przez użytkownika; krótki automatyczny restart ekranu MediaStation jest dozwolony, a otwarte aplikacje działają wtedy dalej.
- **INV-2 — Wspólne ekrany:** Kreator pierwszego uruchomienia shall używać tych samych ekranów co ustawienia.
- **INV-3 — Kreator bez Moonlight:** IF użytkownik nie używa Moonlight, THEN kreator shall doprowadzić go do działającego ekranu głównego.
- **INV-4 — Granie bez listy hostów:** IF MediaStation nie umie odczytać hostów z Moonlight, THEN kafelek całej aplikacji Moonlight shall nadal pozwalać grać.
- **INV-5 — Domownicy:** IF aplikacja się aktualizuje, THEN MediaStation shall zachować kafelki i logowanie do Netflixa bez zmian.
- **INV-6 — Aktualizacje po zmianie repo:** IF wydania przechodzą do nowego publicznego repo, THEN instalacje z wydaniem pomostowym albo nowszym, a także starsze instalacje zaktualizowane przed zmianą widoczności obecnego repo, shall nadal dostawać aktualizacje. Instalacja starsza niż wydanie pomostowe, która nie zaktualizuje się przed tą zmianą, potrzebuje instalatora.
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
- Non-goal: Funkcje Vibepollo, których Moonlight nie pokazuje; MediaStation widzi Vibepollo tylko przez Moonlight, jak każdy inny host.
- Non-goal: Filmy w 4K, HDR i Atmos.
- Non-goal: Samo publiczne wydanie; to osobna decyzja autora.
- Non-goal: Zmiana widoczności obecnego repo i utworzenie repo z wydaniami przez sesję agenta; robi to sam użytkownik (INV-9 mówi kiedy).
- Touch point: Klient Moonlight 6.2.0 albo nowszy na PC i hosty w sieci domowej (obietnica: Sunshine i Vibepollo) — lista hostów i aplikacji, stream, wznowienie, zakończenie; owner: CAP-2.
- Touch point: GitHub (prywatne repo z kodem, publiczne repo z wydaniami, zgłoszeniami i dokumentacją, Actions) — budowa, wydania, aktualizacja, dokumentacja; owner: CAP-7.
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
- Do rozstrzygnięcia w setupie: ta inicjatywa zmienia spec MVP (`spec-mediastation`, od 2026-12-21 złożony w `initiative-mediastation-mvp/initiative-mediastation-mvp.md`). Dotyczy to linii „Non-goal” w jego Boundaries („Kafelki Moonlight per host i per gra”, „Wydanie open source (licencja, społeczność, wsparcie)”) i linii Constraints „Konfiguracja to ręcznie edytowany JSON, bez UI ustawień”. Instalacja przez inne osoby otwiera też podpis kodu, licencję, wsparcie i dokumentację dla użytkownika oraz zmianę AD-17 (katalog instalacji, data root, aktualizacje z rollbackiem). Rozstrzygnięcia: decyzje D1–D20 niżej (2026-12-23) i [scope](scope-shell-moonlight-settings.md), sekcja „Zmiany specu MVP”.
- Decision (2026-12-23, decyzja użytkownika): setup zaczyna się teraz, przed akceptacją initiative-headless-tests. Ścieżka setupu: brief z Mary (coached). Idea: tytuł inicjatywy i pomysły zapisane wyżej. Użytkownik wybrał tę opcję pytaniem Program Leada („Teraz, brief z Mary”).
- Decision (2026-12-23, (user), D1): odbiorcy to obce osoby z GitHuba. Aplikacja idzie do publicznego wydania.
- Decision (2026-12-23, (user), D2–D4): kod przechodzi do prywatnego repo; osobne publiczne repo ma tylko wydania; aplikacja jest darmowa, kod zamknięty; bez podpisu kodu na start (unikanie kosztów, ryzyko przyjęte). Zarabianie w przyszłości nie jest wykluczone. D19 (niżej) zmienia w D3 zapis „tylko wydania”.
- Decision (2026-12-23, Program Lead) (auto): rozdzielenie repo zostaje w tej inicjatywie. Obecne repo zostaje publiczne, dopóki Winston nie opisze przejścia i wydanie z nowego źródła nie działa na zainstalowanych aplikacjach. Zmianę widoczności repo i utworzenie repo z wydaniami robi sam użytkownik; żadna sesja tego nie robi.
- Decision (2026-12-23, (user), D5): UI, instalator i dokumentacja są po polsku i po angielsku, według języka Windows.
- Decision (2026-12-23, (user), D6): ustawienia w UI to kafelki (włączenie, wyłączenie, kolejność), własna aplikacja Windows, dowolna strona WWW, nauka pilota, język, imię w powitaniu, położenie Moonlight, start z Windows i kanał aktualizacji. Wejście to przycisk w prawym górnym rogu ekranu głównego. Zmiana działa od razu; krótki automatyczny restart ekranu MediaStation jest dozwolony.
- Decision (2026-12-23, (user), D7): dowolną stronę WWW obsługuje kursor pilota albo mysz i klawiatura ekranowa. Strzałki po stronie są poza zakresem.
- Decision (2026-12-23, (user), D8): Moonlight to kafelek każdego hosta znanego klientowi (także wyłączonego), potem kafelki aplikacji z okładkami, potem stream; wznowienie i zakończenie sesji na hoście; przypięcie gry na zakładce Game; osobny kafelek całej aplikacji Moonlight. Hosta dodaje i paruje się w oknie Moonlight.
- Decision (2026-12-23, (user), D9): kolejność przy cięciu: ustawienia i Moonlight (równie ważne), instalator, kreator, angielski, dokumentacja.
- Decision (2026-12-23, (user), D10): pięć kryteriów sukcesu z briefu to materiał do „Done when”.
- Decision (2026-12-23, (user), D11): inicjatywa kończy się gotowością do publicznego wydania. Samo wydanie to osobna decyzja użytkownika. Ustawienia i Moonlight mogą wyjść wcześniej w zwykłym wydaniu.
- Decision (2026-12-23, (user), D12): obiecujemy działanie z Sunshine i z Vibepollo. Autor używa Vibepollo. Inne hosty, np. Apollo, mogą działać, ale bez obietnicy.
- Decision (2026-12-23, (user), D13): MediaStation wymaga klienta Moonlight 6.2.0 albo nowszego.
- Decision (2026-12-23, (user), D14): kroki kreatora to język, imię, pilot, aplikacje, Moonlight. Krok Moonlight można pominąć. Kreator nie prowadzi logowania do Netflixa i kończy się na ekranie głównym.
- Decision (2026-12-23, (user), D15): puste imię oznacza powitanie bez imienia.
- Decision (2026-12-23, (user), D16): instalacja jest tylko dla bieżącego użytkownika Windows, bez praw administratora. Start z Windows jest domyślnie włączony i można go odznaczyć w instalatorze.
- Decision (2026-12-23, (user), D17): odinstalowanie pyta, czy usunąć ustawienia i logowania. Domyślnie je zostawia.
- Decision (2026-12-23, (user), D18): przełącznik kanału aktualizacji widzi każdy, z ostrzeżeniem: wersja testowa może mieć błędy, a powrót na kanał stabilny nie cofa wersji.
- Decision (2026-12-23, (user), D19): dokumentacja dla użytkownika jest w publicznym repo z wydaniami. Zmienia D3: publiczne repo ma wydania, zgłoszenia błędów i dokumentację, nadal bez kodu.
- Decision (2026-12-23, (user), D20): na telewizorze 4K ekrany MediaStation działają i są ostre. Filmy w 4K, HDR i Atmos są poza zakresem. Rozstrzyga konflikt briefu z Non-goal 4K specu MVP; ten Non-goal zostaje bez zmian.
- Decision (2026-12-23 (auto), Sofia): „Done when” to propozycja z pięciu kryteriów sukcesu briefu (D10). Użytkownik potwierdza ją później, przez Initiative Leada, po podziale na epiki.
- Decision (2026-12-23 (auto), Sofia): części 1–6 zakresu briefu to CAP-1–CAP-6, a warunki publicznego wydania, które wymagają pracy (repo), to CAP-7.
- Decision (2026-12-23 (auto), Sofia): gdy decyzja użytkownika różni się od researchu, obowiązuje decyzja użytkownika. Dotyczy R7 (lista hostów i aplikacji jest z Moonlight i na zakładce Game, a nie własna lista w MediaStation), R10 (SignPath i Certum Open Source odpadają przy zamkniętym kodzie) i pytania 11 (kafelki WWW z dowolnym adresem i aplikacje Windows w UI).
- Decision (2026-12-23 (auto), Sofia): 16 otwartych wpisów `deferred-work.md` MVP z właścicielem `initiative-shell-moonlight-settings` (DW-193–DW-195, DW-215, DW-248, DW-304, DW-305, DW-307, DW-308, DW-320, DW-385–DW-387, DW-389–DW-391) i propozycje `DW-NEW-recon-1` do `-6` przydziela sesja, która tnie na epiki.
- Note (2026-12-23 (auto), Sofia): pierwszy bilet Moonlight sprawdza na prawdziwym kliencie 6.2.0: odczyt listy hostów, `list <host> --csv` z hostem Vibepollo i zgłoszenie #2039 (brief, research rozdział 2.5).
- Decision (2026-12-24, decyzja użytkownika, słowa „2x tak”): „Done when” potwierdzone; pięć kryteriów OKR-1–OKR-5 zostaje bez zmian.
- Decision (2026-12-24, decyzja użytkownika, słowa „2x tak”): budowa może ruszyć przed akceptacją initiative-headless-tests.
- Decision (2026-12-24 (auto), Sofia, za zgodą Program Leada): usunięte pole frontmattera. Stara wartość: `after: [initiative-headless-tests]`. Powód: druga decyzja użytkownika wyżej. Pole `after` w initiative-streaming-hbo-disney zostaje.
- Decision (2026-12-24 (auto), Sofia): 9 epik w `tickets/tickets.toml`. Jedna capability to jedna epika, z wyjątkiem CAP-1, która ma trzy: epic-ustawienia-w-aplikacji, epic-wlasne-kafelki, epic-pilot-wersja-i-naprawa. Propozycja Winstona (6 epik) rozdziela się tak, bo jej łączenia CAP-4 z CAP-5 i CAP-6 z CAP-7 dawałyby akceptację dwóch rzeczy naraz.
- Decision (2026-12-24 (auto), Sofia): kolejność budowy. Własne kafelki przed Moonlight, bo Moonlight potrzebuje typu `website`, a użytkownik ma wtedy czas na sondy. Repo przed instalatorem, bo obie epiki zmieniają `release.yml`, a użytkownik musi wydać N i N+1.
- Decision (2026-12-24 (auto), Sofia): wpisy deferred work. Do epic-hosty-moonlight: DW-304, DW-305, DW-307, DW-308, DW-320, DW-385, DW-387, DW-389, DW-391. Do epic-wlasne-kafelki: DW-248, DW-386, DW-390. Do `backlog`: DW-193, DW-194, DW-195, DW-215 (diagnostyka dźwięku, bez związku z żadną CAP). Nowe: DW-573 (z recon-1, epic-pilot-wersja-i-naprawa), DW-574 i DW-575 (z recon-2 i -4, `backlog`), DW-576 (z recon-5, epic-ustawienia-w-aplikacji). Odrzucone: recon-3 (imię w kodzie) to praca CAP-1, którą opisuje AD-24; recon-6 (brak drogi usunięcia) to cała CAP-3 i AD-32.
- Assumption: klient Moonlight nie ma polecenia, które wypisuje hosty; `moonlight list <host> --csv` daje aplikacje hosta (research, sieć, niezweryfikowane).
- Assumption: hosty są tylko w wewnętrznym, nieudokumentowanym magazynie ustawień klienta, który może się zmienić (research, sieć, niezweryfikowane).
- Assumption: `list` pyta hosta na żywo dopiero od klienta 6.2.0 (research, sieć, niezweryfikowane); minimalna wersja z D13 wynika z tego założenia.
- Assumption: parowanie wymaga wpisania PIN-u po stronie hosta (research, sieć, niezweryfikowane).
- Assumption: Windows ostrzega przy pliku bez podpisu w każdej wersji, a Smart App Control może zablokować aplikację i jej aktualizacje (research, sieć, niezweryfikowane).
- Assumption: Inno Setup 7 nadaje się na instalator per użytkownik bez praw administratora (research R8, sieć, niezweryfikowane; wybór należy do architektury).
- Assumption: Vibepollo mówi tym samym protokołem co Sunshine, ale ma uprawnienia per klient i nie podaje działającej gry po HTTP, tylko po HTTPS (kod źródłowy, AD-29, odczyt 2026-12-24, bez uruchomienia). Sprawdzają to sonda i epic-hosty-moonlight.
- Assumption: Moonlight 6.2.0 może mieć błąd startu streamu (zgłoszenie #2039, jeden użytkownik macOS; sieć, niezweryfikowane).
- Open question: Czy regulaminy Netflixa i innych serwisów oraz prawa do ich nazw i ikon pozwalają na publiczną, a kiedyś płatną aplikację? Właściciel: autor. Termin: przed publicznym wydaniem.
- Open question: Jaki tekst licencji użytkownika i jakie informacje o cudzych bibliotekach musi mieć aplikacja z zamkniętym kodem? Właściciel: autor, na podstawie propozycji z epiki instalatora. Termin: przed publicznym wydaniem.
- Open question: Kim są 3 osoby do próby instalacji? Właściciel: autor. Termin: przed odbiorem instalatora.
- Decision (2026-12-24 (auto), Winston): zamknięte pytanie, ile darmowych minut Actions ma prywatne repo: plan Free ma ok. 1200 minut Windows na miesiąc, a po zmianach CI praca to szacunkowo 420–780 minut (AD-33). Pomiar na 2 rdzeniach robi epic-osobne-repo-wydan.
- Decision (2026-12-24 (auto), Winston): zamknięte pytanie, przejście na nowe repo: nowe publiczne repo i wydanie pomostowe, kroki 1–10 (AD-33).
- Decision (2026-12-24 (auto), Winston): zamknięte pytanie, lista hostów: tylko odczyt magazynu Moonlight i `list --csv` za jednym portem (AD-29). Format to założenie; sprawdza je sonda, którą uruchamia użytkownik.
- Decision (2026-12-24 (auto), Winston): zamknięte pytanie, zapis konfiguracji: tylko `PreferencesStore` pisze nowy `preferences.json` (AD-24), a zmiana działa na żywo bez restartu (AD-25).
- Decision (2026-12-24 (auto), Winston): zamknięte pytanie, konfiguracja po rollbacku: pliki techniczne nie dostają nowych kluczy i nic nie jest zapisywane przed pierwszą gotowością (AD-24).
- Decision (2026-12-24 (auto), Winston): zamknięte pytanie, tekst na ekranach MediaStation: ta sama klawiatura z celem `shell(field)` (AD-27).
- Decision (2026-12-24 (auto), Winston): zamknięte pytanie, pierwsze uruchomienie: tabela startu i wartości wbudowane (AD-24), mapa bazowa (AD-28).
- Decision (2026-12-24 (auto), Winston): zamknięte pytanie, instalator: cienki Inno Setup 7.1.1, a reguły w trybach `MediaStation.exe` (AD-32).
- Decision (2026-12-24 (auto), Winston): zamknięte pytanie, dowód dla Sunshine: fixture'y ze źródeł obu hostów, opcjonalny Sunshine przy odbiorze i jedna z 3 osób z Sunshine (AD-29).
- Decision (2026-12-25 (auto), Sofia): nie wydawać wersji z biletem 1.1 bez biletu 1.4. Oba bilety są na `master`, więc warunek jest spełniony od merge `9491c00b`.
- Decision (2026-12-25 (auto), Program Lead; zapis Sofia, ran on ALDER): brak raportu sondy kafelków nie zatrzymuje epiki Moonlight. Budowa epic-hosty-moonlight rusza, gdy w epic-wlasne-kafelki zostaną tylko bilety 2.7 i 2.8, dla biletów, które nie potrzebują sondy. 3.10 i 3.11 czekają na raport `tools/probe-moonlight.ps1`. 2.7 i 2.8 buduje się po raporcie `tools/probe-tiles.ps1`. Zależność epiki od całych epik 1 i 2 zastąpiły zależności biletów (`after` biletów 3.2, 3.6, 3.8 i 3.9); żaden bilet 3.x nie czeka na 2.7 ani 2.8. Kolejność epik się nie zmienia, a `after` z `needs` w `tickets/tickets.toml` zostaje jako zapis tej kolejności. Reguły startu budowy pilnuje Program Lead: sama zależność biletów pokazuje 3.1 i 3.5 jako gotowe od razu.
