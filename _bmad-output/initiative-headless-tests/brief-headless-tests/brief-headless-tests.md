---
title: "Brief: Testy bez pulpitu i nocne smoke testy adapterów"
template: brief
version: 1.1.0
status: final
created: 2026-12-01
updated: 2026-12-02
---

# Brief: Testy bez pulpitu i nocne smoke testy adapterów

## Table of Contents

- [Executive summary](#executive-summary): co, dla kogo, dlaczego teraz
- [Problem](#problem): wyłączone E2E, nieznane pokrycie testów, regresje bez E2E
- [Solution](#solution): mapa pokrycia, testy bez pulpitu, nocna sonda dryfu, żywe checki raz na epikę
- [What makes it different](#what-makes-it-different): wiedza i wolna maszyna; alternatywy
- [Who it serves](#who-it-serves): deweloper, domownicy, agenci
- [Success criteria](#success-criteria): kryteria 1–7, build naprawczy, sonda, CI, sygnał stopu
- [Scope](#scope): w zakresie i poza zakresem
- [Open questions](#open-questions): profile serwisów na ALDER

## Executive summary

Od 2026-11-29 MediaStation jest budowana bez żywego E2E. Użytkownik wyłączył je, aby szybciej zamknąć MVP, bo żywe checki przy każdym tickecie zajmowały komputer. MVP jest zamknięte i aplikacja działa lepiej, niż się spodziewał. Ale nikt nie wie, czy obecne testy jednostkowe i integracyjne rekompensują utratę E2E. Na początku developmentu, bez E2E, regresji było dużo. Teraz jest czas, aby zabezpieczyć to, co już jest.

Inicjatywa daje zestaw testów, który nie zajmuje komputera, i dowód, że wystarcza. Mapa pokrycia mówi, co sprawdzały żywe checki i który test bez pulpitu pokrywa to dziś. Luki dostają nowe testy, między innymi kontrakt strony w headless Edge, i biegną w GitHub Actions przy każdym pushu. Nocna sonda tylko czyta strony Netflixa i wykrywa zmianę UI. Żywe checki zostają, ale biegną raz na epikę, gdy komputer jest bezczynny, a każda znaleziona regresja od razu dostaje build naprawczy i nowy test.

Zyskuje użytkownik, który ma wolny komputer i wiedzę o pokryciu, oraz domownicy, którzy nie trafiają na zepsuty driver. Inicjatywa nie działa, gdy ta sama regresja wraca po naprawie albo epika potrzebuje więcej niż 3 buildów naprawczych.

## Problem

**Kto ma problem.** Użytkownik, który jest jedynym deweloperem MediaStation, oraz Ticket Leady, które budują tickety bez nadzoru.

**Co było.** Na początku developmentu nie było E2E, a użytkownik doświadczał wielu regresji. Z tego powodu powstało E2E w setupie agentowym. Do 2026-11-29 prawie każdy ticket hosta albo drivera przechodził etap weryfikacji (`fp-verification`) z żywymi checkami. Te checki zajmowały komputer: foreground, Edge, konto Netflixa. W tym czasie na komputerze nie dało się nic innego robić. Dlatego, aby szybciej zamknąć MVP, użytkownik wyłączył etap weryfikacji i żywe checki. Dziś development biegnie głównie na ALDER. ALDER to też komputer, którego użytkownik często używa, także do gier.

**Co jest teraz.** Aplikacja działa lepiej, niż użytkownik się spodziewał. Ale nikt nie wie, czy testy jednostkowe i integracyjne, które biegną w tle, pokrywają solidną część funkcji. Użytkownik chce mieć pewność, że to, co da się przetestować, jest przetestowane, i że reszta testów rekompensuje utratę E2E.

**Co pokazuje badanie (2026-11-27):**

- Testów jest dużo: ok. 2974 w `MediaStation.Core.Tests`, ok. 269 w `MediaStation.App.Tests`, ok. 1035 w `web/`. Ale nikt nie zmierzył, które funkcje pokrywają, a które pokrywało tylko żywe E2E.
- Między jsdom a żywym Edge nie ma warstwy. Drivery serwisów biegną tylko w jsdom, bez prawdziwego layoutu przeglądarki.
- Fixture'y Netflixa pochodzą z 2026-10-31. Nic nie wykrywa, że Netflix zmienił UI. Driver może się zepsuć po cichu.
- Bramka `dotnet test` może być zielona, gdy testy z pulpitem się pominęły (DW-347).

**Dlaczego teraz.** MVP jest zamknięte i aplikacja działa. Teraz jest czas, aby zabezpieczyć to, co już jest.

## Solution

Zestaw testów, który nie zajmuje komputera, plus dowód, że rekompensuje utratę żywego E2E. W tym briefie **żywy check** to skrypt `tools/check-*`, który startuje aplikację, Edge albo konto serwisu i zajmuje komputer. **Żywy bieg** to każdy bieg, który zajmuje komputer: żywe checki na koniec epiki, sonda i pomiar ekranów. Rozwiązanie ma cztery części:

1. **Mapa pokrycia.** Lista tego, co sprawdzały żywe checki. Przy każdej pozycji: który test bez pulpitu to dziś pokrywa, albo „luka”. Dzięki niej użytkownik wie, co pokrywają testy i gdzie rekompensata jeszcze nie wystarcza.
2. **Testy bez pulpitu dla luk.** Luki z mapy dostają testy, które biegną w tle i nie zajmują komputera. Między innymi kontrakt strony w headless Edge: prawdziwy bundle i driver na nagranych fixture'ach, bez konta serwisu.
3. **Nocna sonda dryfu UI.** Sonda wykrywa zmianę UI serwisu, zanim użytkownik zauważy ją przy oglądaniu.
   - Sonda tylko czyta strony przeglądania, nie otwiera `/watch` i trzyma `foreground.lock` (decyzja użytkownika z 2026-11-28).
   - Sonda biegnie tam, gdzie działa agent (dziś głównie ALDER), z tym samym sprawdzeniem bezczynności co żywe checki (decyzja użytkownika z 2026-12-01; zmienia „tylko na UM760” z 2026-11-28).
   - Godziny biegu sondy zależą od jednego pomiaru: czy samo przeglądanie Netflixa, bez odtwarzania, zajmuje jeden z 2 ekranów planu (decyzja użytkownika z 2026-11-28).
   - Pomiar też biegnie tam, gdzie działa agent, z tym samym sprawdzeniem bezczynności (decyzja użytkownika z 2026-12-02; zmienia „na UM760” z 2026-11-28).
4. **Żywe checki na żądanie.** Checki zostają w repo i są dalej rozwijane. Ticket Lead ich nie uruchamia. Epic Lead uruchamia je raz na epikę. Przed startem agent wykrywa bezczynność na komputerze, na którym sam działa (dziś głównie ALDER). Gdy użytkownik aktywnie używa komputera albo gra, agent nie uruchamia checków. Checki biegną na przykład w nocy, gdy komputer stoi włączony i nikt go nie używa. Różnice sprzętowe między ALDER a UM760 są poza zakresem tej inicjatywy. `-SelfTest` każdego żywego checku biegnie zawsze, przy każdym tickecie i w CI. Dzięki temu skrypty są sprawne, gdy przychodzi żywy bieg.

Co się zmienia dla użytkownika: komputer jest wolny w czasie budowy ticketów, a użytkownik wie, co jest pokryte i co nie.

## What makes it different

Ta droga daje dwie rzeczy naraz: **wiedzę zamiast wiary** (mapa pokrycia mówi, co jest pokryte) i **wolny komputer** (testy biegną w tle, żywe checki raz na epikę, gdy nikt nie używa komputera). Alternatywy dają najwyżej jedną z nich:

| Alternatywa | Wolny komputer | Wiedza o pokryciu | Dlaczego nie |
|---|---|---|---|
| **Nic nie robić** (żywe checki wyłączone, obecne testy muszą wystarczyć) | tak | nie | Na początku developmentu, bez E2E, użytkownik doświadczał wielu regresji. |
| **Włączyć z powrotem `fp-verification` per ticket** | nie | częściowo | E2E przy każdym tickecie zajmowało komputer. Użytkownik przypuszcza, że problemem był rytm „co ticket”, a nie samo E2E. |
| **Gotowe narzędzie, np. Playwright** | tak | nie | AD-1 dziś go zabrania. Domyślny headless Playwrighta to inny silnik niż Edge. Narzędzie nie odpowiada na pytanie, co jest pokryte. |

Zmiana rytmu z „co ticket” na „co epikę, gdy komputer jest bezczynny” ma zachować ochronę przed regresją, którą dało E2E, i zwolnić komputer na czas budowy. Kryteria sukcesu sprawdzają, czy tak jest.

## Who it serves

- **Użytkownik jako deweloper.** Jego komputer (dziś głównie ALDER) jest wolny w czasie budowy ticketów: może pracować i grać. Wie, co testy pokrywają, a co nie.
- **Domownicy przed telewizorem.** To oni pierwsi widzą regresję, na przykład gdy Netflix nie reaguje na pilota. Główna poprzeczka z briefu MVP to żona użytkownika. Sukces dla niej: nie trafia na zepsuty driver.
- **Agenci, którzy budują tickety** (Ticket Leady, Epic Leady). Dostają szybkie testy jako dowód, zamiast wpisu `not-applicable: live checks off`.

## Success criteria

1. **Mapa jest pełna.** Każda pozycja żywych checków ma status „pokryte testem bez pulpitu” albo „luka”, z nazwą testu albo powodem.
2. **Luki są zamknięte albo jawnie przyjęte.** Każda luka ma test bez pulpitu albo wpis „tylko żywy check” z powodem (np. DRM, dźwięk, Moonlight).
3. **Komputer nie jest zajęty w czasie budowy.** Ticket Lead nie uruchamia żadnego żywego checku.
4. **Bezczynność jest respektowana.** Żaden żywy bieg (checki na koniec epiki, sonda) nie startuje, gdy użytkownik używa komputera.
5. **Każda regresja z żywego biegu kończy się naprawą i nowym testem.** Regresja pojawi się na pewno. Gdy żywy bieg na koniec epiki ją znajdzie, Epic Lead od razu daje ją Sofii jako nowy ticket tej samej epiki. Ticket Lead buduje go jak każdy inny ticket, tak jak dziś remediację z retrospektywy. Build naprawczy dodaje test bez pulpitu, który łapie tę regresję; gdy to niemożliwe, mapa dostaje wpis „tylko żywy check”. Epika idzie do odbioru użytkownika dopiero wtedy, gdy żywy bieg jest zielony.
6. **Sonda wyprzedza użytkownika.** Sonda wykrywa zmianę UI Netflixa, zanim zauważy ją użytkownik.
7. **Testy biegną w CI.** Testy bez pulpitu i `-SelfTest` żywych checków biegną w GitHub Actions przy każdym pushu.

**Sygnał stopu.** Ta sama regresja (ta sama pozycja mapy) wraca po naprawie, albo epika potrzebuje więcej niż 3 buildów naprawczych po żywym biegu. Wtedy Initiative Lead pyta użytkownika, czy żywe checki mają biec częściej.

## Scope

**W zakresie:**

- mapa pokrycia żywych checków;
- testy bez pulpitu dla luk z mapy, w tym kontrakt strony w headless Edge dla drivera Netflixa;
- CI w GitHub Actions: testy bez pulpitu biegną przy każdym pushu, niezależnie od komputera użytkownika;
- `-SelfTest` każdego żywego checku jako obowiązkowa bramka, przy każdym tickecie i w CI;
- bramka `dotnet test` liczy pominięte testy z pulpitem (DW-347);
- nocna sonda dryfu UI dla Netflixa;
- zmiana flow: Ticket Lead nie uruchamia żywych checków; Epic Lead uruchamia żywy bieg raz na epikę, po sprawdzeniu bezczynności, i od razu zleca build naprawczy dla każdej regresji.

**Poza zakresem:**

- różnice sprzętowe między ALDER a UM760;
- drivery HBO Max i Disney+ (osobna inicjatywa);
- wybór narzędzi (np. Playwright, ADR A–C z badania) i cięcie na epiki: to decyzje planowania.

## Open questions

1. **Profil Netflixa na ALDER.** Żywe checki, sonda i pomiar biegną tam, gdzie agent, czyli głównie na ALDER. Czy ALDER ma zalogowany profil Netflixa? Właściciel: planowanie (Sofia z użytkownikiem). Wracamy do tego przed pierwszym żywym biegiem.
