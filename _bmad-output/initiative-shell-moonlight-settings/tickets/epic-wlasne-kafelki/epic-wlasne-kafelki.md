---
type: epic
tracker_id: "MED-179"
remote: "nimbalyst://MED-179"
tracker_status: backlog
title: "Użytkownik dodaje własną stronę i program jako kafelek"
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
after: [epic-ustawienia-w-aplikacji]
refined: true
risk: medium
---

# Użytkownik dodaje własną stronę i program jako kafelek

## Description

Druga epika CAP-1. „Dodaj kafelek” tworzy kafelek strony WWW (typ `website`) albo programu z listy zainstalowanych programów (AD-31). Strona działa w Edge z kursorem i klawiaturą ekranową. Kafelek można usunąć razem z profilem przeglądarki.

## Outcome

Autor dodaje nową aplikację z kanapy, bez edycji pliku.

## OKRs

| ID | Measure | Baseline | Passable | Good | Excellent | How Measured | Owning Stories |
| --- | --- | --- | --- | --- | --- | --- | --- |
| OKR-1 | Bez plików | Każda zmiana ustawień to edycja pliku | 0 otwarć pliku config przez 2 tygodnie codziennego używania | nie określono | nie określono | Relacja autora po 2 tygodniach | 2, 6 |

## Invariants

- **INV-1 — Zmiana działa od razu:** MediaStation shall zastosować zmianę ustawienia bez ponownego uruchomienia czegokolwiek przez użytkownika; krótki automatyczny restart ekranu MediaStation jest dozwolony, a otwarte aplikacje działają wtedy dalej.
- **INV-2 — Wspólne ekrany:** Kreator pierwszego uruchomienia shall używać tych samych ekranów co ustawienia.
- **INV-5 — Domownicy:** IF aplikacja się aktualizuje, THEN MediaStation shall zachować kafelki i logowanie do Netflixa bez zmian.
- **INV-7 — Wartości techniczne:** MediaStation shall nadal czytać wartości techniczne edytowane ręcznie w plikach.
- **INV-8 — Reszta kontraktu MVP:** Każde dziecko tej inicjatywy shall spełniać linie Constraints specu MVP, których ta inicjatywa nie zmienia.

## Requirements

- **E02-REQ-01 (OKR-1) — Dodanie strony:** WHEN użytkownik zatwierdzi „Dodaj kafelek” z poprawnym adresem, MediaStation shall dodać kafelek strony WWW na końcu wybranej zakładki, domyślnie Video, i pokazać go na ekranie głównym bez ponownego uruchomienia.
- **E02-REQ-02 — Adres strony:** MediaStation shall przyjąć adres `http` albo `https` bez loginu, do 2048 znaków, i dopisać `https://`, gdy adres nie ma schematu; IF adres jest niepoprawny, THEN MediaStation shall zostawić tekst i pokazać błąd.
- **E02-REQ-03 — Adres serwisu ze sterownikiem:** IF adres należy do serwisu z własnym sterownikiem, THEN MediaStation shall zaproponować wbudowany kafelek i pozwolić dodać stronę mimo to.
- **E02-REQ-04 — Strona na telewizorze:** WHEN użytkownik otworzy kafelek strony, MediaStation shall pokazać ją na pełnym ekranie w Edge z własnym profilem, z widocznym kursorem, i przekazywać jej strzałki, OK i litery bez zmian.
- **E02-REQ-05 — Home i Wstecz:** WHILE strona WWW jest na wierzchu, MediaStation shall wracać po Home na ekran główny, a po Wstecz cofać stronę i na pierwszej stronie wracać na ekran główny.
- **E02-REQ-06 — Bez zaufanych dróg:** MediaStation shall nie dawać stronie typu `website` zaufanych klawiszy, stanu odtwarzania ani akcji i shall zostawić reguły typu `web` bez zmian.
- **E02-REQ-07 — Klawiatura na stronie:** WHEN fokus staje na polu tekstowym głównej ramki strony albo użytkownik naciśnie „Klawiatura”, MediaStation shall otworzyć klawiaturę ekranową dla okna strony.
- **E02-REQ-08 — Strona w tle:** WHILE strona jest w tle, MediaStation shall ją wyciszyć i zminimalizować.
- **E02-REQ-09 — Strona po restarcie:** WHEN MediaStation startuje, a Edge strony działa, MediaStation shall przejąć ten proces bez przeładowania strony.
- **E02-REQ-10 — Adres jest prywatny:** MediaStation shall nie zapisywać w logu adresu ani tytułu strony.
- **E02-REQ-11 — Nowe okno strony:** WHEN strona otworzy nowe okno, MediaStation shall dać mu pełny ekran i po Wstecz na jego pierwszej stronie je zamknąć.
- **E02-REQ-12 — Strona kafelka:** MediaStation shall pozwalać zmienić zakładkę, adres i program własnego kafelka; nowy adres i program działają od następnego otwarcia.
- **E02-REQ-13 — Usunięcie kafelka:** WHEN użytkownik potwierdzi usunięcie własnego kafelka, MediaStation shall zamknąć działającą aplikację i usunąć kafelek od razu; IF zamknięcie się nie uda, THEN kafelek shall zostać.
- **E02-REQ-14 — Profil usuniętej strony:** WHEN kafelek strony zostanie usunięty, MediaStation shall skasować tylko profil tej strony, także po ponownym starcie, i zostawić profil Netflixa.
- **E02-REQ-15 — Lista programów:** MediaStation shall pokazać zainstalowane programy alfabetycznie z ikonami, ze skokiem po literach, z oznaczeniem programu, który ma już kafelek, i z podpowiedzią o menu Start.
- **E02-REQ-16 — Dodanie programu:** WHEN użytkownik wybierze program z listy, MediaStation shall dodać kafelek na końcu zakładki Video, który uruchamia ten program.
- **E02-REQ-17 — Programy ze Sklepu:** WHERE sonda kafelków potwierdzi, że okno programu ze Sklepu da się rozpoznać, MediaStation shall pokazywać i uruchamiać także programy ze Sklepu.
- **E02-REQ-18 — Zwykłe zamknięcie:** WHEN program, który miał okno, skończy się kodem 0, MediaStation shall pokazać kafelek jako nieuruchomiony, a nie jako awarię.
- **E02-REQ-19 — Czegoś brakuje:** IF brakuje programu kafelka albo Microsoft Edge, THEN MediaStation shall pokazać od razu chip „Niedostępne” z powodem i zdjąć go, gdy przyczyna zniknie.
- **E02-REQ-20 — Program administratora:** MediaStation shall ostrzegać nad listą programów zawsze, a na stronie kafelka po uruchomieniu programu z prawami administratora, także po restarcie.
- **E02-REQ-21 — Błędy aplikacji native:** MediaStation shall dla braku pliku programu zapisać jeden wpis ostrzeżenia i shall nie uruchamiać drugiej instancji programu, którego `exe` w konfiguracji jest ścieżką względną.
- **E02-REQ-22 — Dwa języki i ostrość:** MediaStation shall brać teksty nowych ekranów ze słowników `pl` i `en` i rysować je ostro przy skali 1, 1,5 i 3.
- **E02-REQ-23 — Mysz i fizyczna klawiatura:** WHEN użytkownik kliknie poza otwartym menu aplikacji, MediaStation shall zamknąć menu jak po Wstecz; WHEN fizyczna klawiatura skasuje znak albo pełne pole go nie przyjmie, MediaStation shall postawić fokus na „Gotowe” jak po wpisanym znaku.

## Done when

1. Autor dodaje stronę WWW z adresem wpisanym pilotem, obsługuje ją kursorem, a Home i Wstecz działają (OKR-1).
2. Autor dodaje program Windows z listy, uruchamia go i wraca przez Home; zwykłe zamknięcie programu nie daje stanu awarii.
3. Usunięty kafelek znika od razu, a profil usuniętej strony jest skasowany; profil Netflixa zostaje (INV-5).
4. Strona typu `website` nie dostaje dróg zaufanych klawiszy ani stanu odtwarzania, co dowodzą testy kontraktu w headless Edge.
5. Nowe ekrany są po polsku i po angielsku i są ostre przy skali 1, 1,5 i 3 (zrzuty w testach, AD-26).
6. Gdy autor używa Plexa, klawiatura MediaStation wpisuje w jego polu tekst z polskimi znakami i kasuje go (DW-248; akceptacja na UM760).

## Boundaries

- Non-goal: strzałki pilota na dowolnej stronie WWW.
- Non-goal: przypięte gry; owner: epic-hosty-moonlight.
- Non-goal: własna ikona kafelka wybrana przez użytkownika.
- Non-goal: wiersz „Gra z Moonlight”, link `openLink` i wpis `link`; owner: epic-hosty-moonlight.
- Non-goal: skrypt sondy kafelków; owner: epic-ustawienia-w-aplikacji (ticket 3).

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/initiative-shell-moonlight-settings.md, sekcje Capabilities i Invariants
- companion — _bmad-output/initiative-shell-moonlight-settings/scope-shell-moonlight-settings.md
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-31, AD-25, AD-24, AD-26 z „Programem administratora (UX-22)”)
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md, sekcje Dodawanie kafelka, Strona WWW, Kafelki, Wpisywanie tekstu, State Patterns, Voice and Tone
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md

## Notes

- Bilety nowych okien strony i programów ze Sklepu czekają na raport `tools/probe-tiles.ps1`, który użytkownik uruchamia na UM760 (sonda z epic-ustawienia-w-aplikacji). Pozostałe bilety nie czekają.
- Ta epika buduje typ `website`, z którego korzysta też link „Otwórz stronę Moonlight” w epic-hosty-moonlight.
- DW-248 (tekst z klawiatury w Plexie), DW-386 i DW-390 należą do tej epiki: dotyczą aplikacji `native`.
- Decision (2026-12-24 (auto), Sofia, ran on ALDER): epika bez osobnego `prd-epic`, `ux-epic` i `arch-epic`. Zachowanie i reguły opisują UX inicjatywy i AD-24, AD-25, AD-26, AD-31.
- Decision (2026-12-24 (auto), Sofia): 8 biletów w `tickets/tickets.toml`. Ticket 1 to najbardziej ryzykowna droga (nowy typ `website` w BrowserHost). Tickety 7 i 8 mają `unknown` i czekają na raport sondy; są na końcu, więc reszta na nie nie czeka. Ich pliki powstają przy podjęciu, z raportem w ręku.
- Decision (2026-12-24 (auto), Sofia, ran on ALDER): publikacja w trackerze (MED-195 do MED-202) utworzyła już pliki ticketów 7 i 8 z `refined: false`. Ich dopracowanie nadal czeka na raport sondy.
- Decision (2026-12-24 (auto), Sofia): podział stoi na kryteriach biletów 1.1 i 1.4–1.7, które dopiero powstają. Przed budową sprawdź go jeszcze raz z gotowym kodem.
- Decision (2026-12-24 (auto), Sofia): pole `elevated` i ostrzeżenie (UX-22) buduje ticket 6. Program, który bez praw administratora nie rusza, kończy się stanem `Failed` jak dziś, bez osobnego tekstu.
- Decision (2026-12-24 (auto), Sofia): DW-386 i DW-390 zamyka ticket 5. DW-390 nie może zrobić błędu z konfiguracji, która dziś działa (INV-5, INV-7). DW-248 sprawdza ticket 6 best-effort i akceptacja epiki na UM760 (Done when 6).
- Decision (2026-12-24 (auto), Sofia): AD, które bilet buduje tylko w części: bilet dopisuje `[zbudowane, ticket <ref>, <data> (auto)]` przy zbudowanym punkcie reguły i poprawia stare AD, jak w epic-ustawienia-w-aplikacji.
- Decision (2026-12-24 (auto), Sofia): `live_run` jest `false`. Punkty żywe w planach to `not-applicable`, powód `live checks off`; UM760 to best-effort w `verify` i akceptacja epiki.
- Decision (2026-12-24 (auto), Sofia): tickety 1–6 to jedna linia kodu (Orchestrator, hosty, słowniki, stany kafelków), więc `after` ustawia je po kolei. Ticket 7 idzie po 6, a ticket 8 po 3.
- Decision (2026-12-25 (auto), Sofia, ran on ALDER): sprawdziłam podział 2.1–2.8 z kodem biletów 1.1 i 1.4–1.8 oraz z AD-24 do AD-28 i AD-31. Kod nie ma jeszcze `ownApps`, typu `website` ani rejestru aplikacji na żywo. Ticket 1 czyta `ownApps` przy starcie. Ticket 2 buduje rejestr na żywo (`SetAppRegistry`, AD-25), a tickety 4 i 6 go używają. Ticket 5 dodaje powód stanu do snapshotu. Ticket 6 czyta wpisy `native` z `ownApps`.
- Decision (2026-12-25 (auto), Sofia): UX-24 i UX-25 to nowy ticket 9 (`E02-REQ-23`), tylko Shell. Stoi w kolejności po tickecie 1, przed formularzem z ticketu 2, bo oba zmieniają to samo pole tekstowe.
- Decision (2026-12-25 (auto), Sofia, ran on ALDER): ticket 6 jest podzielony. Pole `elevated` i ostrzeżenie o administratorze (`E02-REQ-20`, UX-22) buduje nowy ticket 10, po tickecie 6. To zastępuje wcześniejszą decyzję, że buduje je ticket 6. Ticket 6 buduje listę z UX-32–UX-35 i UX-40 oraz `ImageRef` z hostem `images` (AD-26). UX-39 buduje ticket 2.
- Bramka bazowa (2026-12-25, ran on ALDER): `master` `0cdbc89a`, GATE PASS, suma kroków 2196 s, czas ścienny ok. 36 min, `DOTNET-SDK version=10.0.402`, `__COMPAT_LAYER` puste.
- Decision (2026-12-25 (auto), Sofia, decyzja Program Leada): raport sondy kafelków wstrzymuje tylko bilety 2.7 i 2.8. Nie wstrzymuje epic-hosty-moonlight; szczegóły w `Notes` inicjatywy.
- Decision (2026-12-26 (auto), Sofia, ran on ALDER): raport sondy kafelków z UM760 potwierdza oba założenia AD-31 („Nowe okno strony”, „Okno programu ze Sklepu”). Tickety 7 i 8 są dopracowane i nie mają już `unknown`.
- Bramka końcowa (2026-12-27, ran on ALDER): bramka scalenia 2.7 na `a81ad67c`, GATE PASS, suma kroków 2671 s, czyli o 475 s więcej niż baza 2196 s. Decyzja (auto, Epic lead): bramka zostaje bez zmian; przyczynę przyrostu (testy tej epiki i scalenia innych epik) rozdziela retrospektywa.
- Live run 2026-12-27 (auto), Epic lead: epic-wlasne-kafelki: runId none, sha 86813c5d, verdict pending. `live_run` jest true, ale Initiative Lead zakazał żywego biegu do odwołania (pomiar ekranów użytkownika na tym samym locku i koncie Netflix). Retrospektywa idzie bez tego biegu; bieg czeka. Przed pierwszym pełnym biegiem otwarty jest DW-549.
- Decision (2026-12-27 (auto), Sofia, ran on ALDER): retrospektywa daje dwa tickety naprawcze przed akceptacją: 2.12 (`E02-REQ-13`, DW-608, oba hosty: NativeAppHost i MoonlightHost) i 2.13 (`E02-REQ-07`, DW-600, otwarte shadow DOM). Nie zależą od siebie.
