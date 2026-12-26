---
type: epic
tracker_id: "MED-178"
remote: "nimbalyst://MED-178"
tracker_status: done
title: "Kafelki i ogólne ustawienia zmienia się w aplikacji"
parent: initiative-shell-moonlight-settings
covers: [CAP-1]
okrs: [OKR-1, OKR-5]
invariants: [INV-1, INV-2, INV-5, INV-7, INV-8]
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
status: done
---

# Kafelki i ogólne ustawienia zmienia się w aplikacji

## Description

Pierwsza z trzech epik CAP-1. Daje fundament, na którym stoją wszystkie następne: plik `preferences.json` z migracją domu autora (AD-24), rejestr aplikacji zmieniany na żywo (AD-25), ekrany ustawień i słowniki tekstów w dwóch językach (AD-26), pole tekstowe z klawiaturą ekranową (AD-27) i mapę bazową jako wartość wbudowaną (AD-28, bez nauki). Użytkownik widzi przycisk „Ustawienia” oraz sekcje Kafelki i Ogólne. Epika zawiera też dwie sondy, które użytkownik uruchamia na UM760.

## Outcome

Autor zmienia kafelki, imię, język i start z Windows samym pilotem, a jego dom po aktualizacji wygląda jak przed nią.

## OKRs

| ID | Measure | Baseline | Passable | Good | Excellent | How Measured | Owning Stories |
| --- | --- | --- | --- | --- | --- | --- | --- |
| OKR-1 | Bez plików | Każda zmiana ustawień to edycja pliku | 0 otwarć pliku config przez 2 tygodnie codziennego używania | nie określono | nie określono | Relacja autora po 2 tygodniach | — (przed podziałem) |
| OKR-5 | Domownicy | Kafelki i logowanie do Netflixa działają | Po aktualizacji w domu autora kafelki i logowanie do Netflixa zostają bez zmian | nie określono | nie określono | Próba aktualizacji w domu autora | — (przed podziałem) |

## Invariants

- **INV-1 — Zmiana działa od razu:** MediaStation shall zastosować zmianę ustawienia bez ponownego uruchomienia czegokolwiek przez użytkownika; krótki automatyczny restart ekranu MediaStation jest dozwolony, a otwarte aplikacje działają wtedy dalej.
- **INV-2 — Wspólne ekrany:** Kreator pierwszego uruchomienia shall używać tych samych ekranów co ustawienia.
- **INV-5 — Domownicy:** IF aplikacja się aktualizuje, THEN MediaStation shall zachować kafelki i logowanie do Netflixa bez zmian.
- **INV-7 — Wartości techniczne:** MediaStation shall nadal czytać wartości techniczne edytowane ręcznie w plikach.
- **INV-8 — Reszta kontraktu MVP:** Każde dziecko tej inicjatywy shall spełniać linie Constraints specu MVP, których ta inicjatywa nie zmienia.

## Requirements

- **E01-REQ-01 — Jeden autor wyborów:** MediaStation shall zapisywać wybory użytkownika tylko do `config\preferences.json`, zachowując nieznane pola i przyjmując wartość domyślną w miejsce złej.
- **E01-REQ-02 (OKR-5) — Dom sprzed zmiany:** WHEN `config\` ma plik techniczny i nie ma `preferences.json`, MediaStation shall przyjąć język `pl`, imię „Eliza” i zakończony kreator oraz zapisać je raz po pierwszej gotowości.
- **E01-REQ-03 — Nowa instalacja:** WHEN `config\` jest pusty, MediaStation shall przyjąć język z Windows i powitanie bez imienia.
- **E01-REQ-04 — Rollback:** IF nowa wersja w okresie próbnym nie zgłosi gotowości, THEN MediaStation shall zostawić `config\` bez zmian.
- **E01-REQ-05 — Pliki techniczne:** MediaStation shall nigdy nie zmieniać treści `apps.json`, `input.json` i `settings.json` z UI, a brak któregoś z nich shall zastąpić wartością wbudowaną.
- **E01-REQ-06 — Trwały zapis:** IF zapis wyboru się nie uda albo zabraknie zasilania, THEN MediaStation shall zachować poprzednią wartość.
- **E01-REQ-07 — Ostatnia dobra kopia:** WHEN MediaStation zgłosi gotowość albo zapisze wybór, MediaStation shall odświeżyć kopię w `config\last-good\`.
- **E01-REQ-08 — Zepsute wybory:** IF `preferences.json` nie da się sparsować, THEN MediaStation shall pokazać ekran błędu konfiguracji ze sterowaniem na wartościach wbudowanych.
- **E01-REQ-09 — Wejście do ustawień:** MediaStation shall pokazywać na ekranie głównym przycisk „Ustawienia” z sekcjami Kafelki i Ogólne, obsługiwanymi samymi strzałkami, OK i Wstecz, a Home shall zamykać ustawienia.
- **E01-REQ-10 (OKR-1) — Kafelki:** WHEN użytkownik ukryje, pokaże, przestawi albo nazwie kafelek, MediaStation shall pokazać zmianę na ekranie głównym bez ponownego uruchomienia; IF ukrywana aplikacja działa, THEN MediaStation shall zapytać i ją zamknąć. Zmiana shall działać bez restartu i bez widoku pulpitu; IF zamknięcie się nie uda, THEN kafelek shall zostać.
- **E01-REQ-11 (OKR-1) — Ogólne:** MediaStation shall pozwalać zmienić imię (do 20 znaków, puste znaczy bez imienia), język (jak w Windows, polski, English) i start z Windows.
- **E01-REQ-12 — Pisanie z pilota:** WHEN użytkownik edytuje pole tekstowe, MediaStation shall przyjąć tekst po „Gotowe”, przywrócić poprzedni po Wstecz i nie zapisać wartości w logu.
- **E01-REQ-13 — Dwa języki:** MediaStation shall brać teksty nowych ekranów ze słowników `pl` i `en`, a build shall kończyć się błędem przy kluczu brakującym w jednym z nich.
- **E01-REQ-14 — Klik jako OK:** WHEN użytkownik kliknie element ekranu MediaStation lewym przyciskiem, MediaStation shall zrobić to samo, co po OK na tym elemencie. WHILE klawiatura ekranowa jest otwarta, klik shall działać tylko na jej klawiszach i w edytowanym polu.
- **E01-REQ-15 — Mapa bazowa:** MediaStation shall zawsze obsługiwać strzałki, Enter, Esc, Home, F2, klawisze przeglądarki Wstecz i Home oraz pada.
- **E01-REQ-16 — Sondy:** The sondy Moonlight i kafelków shall tylko czytać cudze dane, zapisywać raport bez danych osobowych i mieć self-test oraz instrukcję dla użytkownika.
- **E01-REQ-17 — Ostrość:** MediaStation shall rysować ekrany ustawień i klawiaturę ostro przy skali 1, 1,5 i 3.
- **E01-REQ-18 — Wynik zapisu:** WHEN zapis się uda, MediaStation shall pokazać „Zapisano”; IF się nie uda, THEN shall przywrócić poprzednią wartość i pokazać komunikat błędu. WHILE ekran ustawień jest zamknięty, MediaStation shall nie pokazywać wyniku zapisu; ekran główny shall pokazywać wartość z pliku.

## Done when

1. Z ekranu głównego autor wchodzi w „Ustawienia” i pilotem ukrywa, przestawia i nazywa kafelek; zmiana jest widoczna od razu, bez restartu (INV-1, OKR-1).
2. Autor zmienia imię, język i start z Windows; puste imię daje powitanie bez imienia.
3. Po aktualizacji konfiguracji z `v0.3.0` imię „Eliza”, język polski, kafelki i logowanie do Netflixa zostają bez zmian, a pliki techniczne mają tę samą treść (INV-5, INV-7).
4. Nieudany start nowej wersji nie zmienia niczego w `config\`, więc rollback zastaje znaną konfigurację.
5. `tools/probe-moonlight.ps1` i `tools/probe-tiles.ps1` są gotowe, a użytkownik ma instrukcję ich uruchomienia na UM760.
6. Ekrany ustawień i klawiatura ekranowa są ostre przy skali 1, 1,5 i 3 (zrzuty w testach, AD-26); telewizor 4K sprawdza użytkownik na UM760 (D20). Następne epiki z ekranami dają ten sam dowód.

## Boundaries

- Non-goal: własne kafelki i usuwanie kafelków; owner: epic-wlasne-kafelki.
- Non-goal: hosty i gry Moonlight; owner: epic-hosty-moonlight.
- Non-goal: nauka pilota, sekcja Wersja i akcje na ekranie błędu konfiguracji; owner: epic-pilot-wersja-i-naprawa.
- Non-goal: tłumaczenie starych ekranów; owner: epic-wersja-angielska.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/initiative-shell-moonlight-settings.md, sekcje Capabilities i Invariants
- companion — _bmad-output/initiative-shell-moonlight-settings/scope-shell-moonlight-settings.md
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-24, AD-25, AD-26, AD-27, AD-28 (tylko mapa bazowa))
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md, sekcje Information Architecture, Home, Ustawienia, Wpisywanie tekstu
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md

## Notes

- Decision (2026-12-24 (auto), Sofia): CAP-1 to trzy epiki, bo jedna jest za duża na jedną akceptację: ta (fundament, Kafelki, Ogólne), epic-wlasne-kafelki i epic-pilot-wersja-i-naprawa.
- Decision (2026-12-24 (auto), Sofia): obie sondy to bilety tej epiki bez zależności (`after = []`), żeby użytkownik uruchomił je na UM760, zanim zacznie się epic-hosty-moonlight. Sondę Moonlight opisuje AD-29, a sondę kafelków AD-31. Epika nie czeka na wynik, a bilet sondy jest skończony, gdy skrypt i jego self-test są gotowe.
- Decision (2026-12-24 (auto), Sofia): pierwszy bilet fundamentu to `preferences.json` z migracją domu autora. Pierwszy bilet ekranów tworzy słowniki `strings.pl.json` i `strings.en.json`; każdy następny bilet dopisuje oba języki.
- Żaden pierwszy bilet tej epiki nie potrzebuje kroku użytkownika.
- Cięcie, gdy epika musi zmaleć (UX): klik jako OK (H-6). Kopii ostatniej dobrej konfiguracji nie wolno ciąć.
- DW-576 (`AtomicFile` bez flush na dysk) należy do tej epiki.
- Decision (2026-12-24 (auto), Sofia, ran on ALDER): epika bez osobnego `prd-epic`, `ux-epic` i `arch-epic`. Zachowanie i reguły opisują UX inicjatywy i AD-24 do AD-28.
- Decision (2026-12-24 (auto), Sofia): 8 biletów w `tickets/tickets.toml`: preferences.json (1), dwie sondy (2, 3), wartości wbudowane i mapa bazowa (4), ekran ustawień z ukrywaniem (5), kolejność (6), pole tekstowe (7), język i start z Windows (8). Bilety 5–8 to jedna linia kodu i idą po kolei.
- Decision (2026-12-24 (auto), Sofia): w tej epice ustawienia mają sekcje Kafelki i Ogólne oraz pozycję „Ekran główny”. Sekcje Moonlight, Pilot i Wersja, wiersz „Dodaj kafelek” i wybór zakładki dodają następne epiki.
- Decision (2026-12-24 (auto), Sofia): ekran błędu konfiguracji zostaje w tej epice bez przycisków. `configRecovery` i kod `RestartRequested` (19) buduje epic-pilot-wersja-i-naprawa; kopię `last-good\` buduje ticket 1.
- Decision (2026-12-24 (auto), Sofia): wpisy `moonlight-session` i `link` oraz ukryty `moonlight-app` przy istniejącym `apps.json` (AD-25) buduje epic-hosty-moonlight. Do tego czasu nic ich nie uruchamia.
- Decision (2026-12-24 (auto), Sofia): nowa instalacja zapisuje `wizard.state = pending`, ale pokazuje ekran główny, dopóki epic-kreator-pierwszego-uruchomienia nie doda kreatora.
- Decision (2026-12-24 (auto), Sofia): zmiana języka dotyczy tekstów ze słowników (nowe ekrany i rząd klawiatury). Stare ekrany tłumaczy epic-wersja-angielska. Test literału z polską literą (AD-26) dostaje listę wyjątków dla starych plików; tę listę opróżnia epic-wersja-angielska.
- Decision (2026-12-24 (auto), Sofia): AD, które bilet buduje tylko w części: bilet dopisuje `[zbudowane, ticket <ref>, <data> (auto)]` przy zbudowanym punkcie reguły i poprawia stare AD. Znacznik `[do zbudowania]` w nagłówku znika dopiero z ostatnim punktem.
- Decision (2026-12-24 (auto), Sofia): instrukcje sond to pliki po polsku w folderze tej epiki (`sonda-moonlight-um760.md`, `sonda-kafelkow-um760.md`), bo czyta je tylko użytkownik.
- Decision (2026-12-24 (auto), Sofia): `live_run` jest `false`. Punkty żywe w planach to `not-applicable`, powód `live checks off`; UM760 to best-effort w `verify` i akceptacja epiki.
- Decision (2026-12-24 (auto), Sofia): po UX-23 i H-2 (merge 55e99239) żadna zmiana ustawienia w tej epice nie restartuje ekranu, choć INV-1 to dopuszcza (AD-25).
- Bramka bazowa przed pierwszym merge (2026-12-24, ALDER): `master` `ae7ce439`, GATE PASS, suma kroków 1496.3 s (selftests 1114.6 s, dotnet-test 216.4 s), 6441/0/0, DOTNET-SDK 10.0.402, `__COMPAT_LAYER` pusty.
- Czas bramki po ostatnim tickecie (2026-12-25, ALDER, (auto)): suma wszystkich linii `PASS ... s` to 2038.7 s w bramce bazowej i 2120.8 s po 1.8. Wzrost 82 s jest mniejszy niż 2 min. Liczba 1496.3 s z wiersza wyżej obejmuje tylko część kroków, więc nie porównuj z nią.
- Decision (2026-12-24 (auto), Epic lead): nie wydawać 1.1 bez 1.4 (nowy dom z plikami technicznymi dostałby na stałe „Eliza”, `pl`, `done`); Initiative Lead się zgadza.
- Decision (2026-12-24 (auto), Epic lead): 1.5 czeka na decyzje Winstona w AD-24 (blokada zapisu po nieudanym sygnale gotowości; DW-591), które prowadzi Initiative Lead.
- Decision (2026-12-24 (auto), Sofia): po AD-24 i AD-27 (merge 0e62a39e) „nowa wersja” w E01-REQ-04 to wersja w okresie próbnym; ticket 5 buduje obie reguły zapisu z AD-24 i zamyka DW-590 i DW-591, a ticket 7 ma wynik zapisu według AD-27, krok 5.
- Decision (2026-12-24 (auto), Initiative lead, zapisała Sofia): E01-REQ-18 dostaje węższą wersję Winstona. Gdy ustawienia są zamknięte, nie ma linii o wyniku zapisu, a ekran główny pokazuje wartość z pliku. Tak działa już ticket 5.
- Live run 2026-12-25 (auto), Epic lead: epic-ustawienia-w-aplikacji: runId none, sha 6e679ab8, verdict not-applicable (live run off).
- Decision (2026-12-25 (auto), Sofia, ran on ALDER): review 1.5, 1.7 i 1.8 znalazło M1 (format 12/24 h nie dochodzi do zegara bez restartu). Naprawa to ticket 9. Znaleziska L1 i L2 są odroczone do backlogu w `deferred-work.md`.
- Live run 2026-12-25 (auto), Epic lead: epic-ustawienia-w-aplikacji: runId none, sha af0477d8, verdict not-applicable (live run off).
- Odbiór użytkownika (2026-12-26, UM760, 0.4.0-dev.4, `e3d56852`): `accepted`, tickety 1.1–1.9 `accepted`. Plan: `_bmad-output/initiative-shell-moonlight-settings/tickets/epic-ustawienia-w-aplikacji/epic-ustawienia-w-aplikacji-um760-acceptance.md`; wyniki punktów: `_bmad-output/releases/acceptance-0.4.0-dev.4-um760.md`. Słowa użytkownika: „Odbiór zakończony.” Decyzje (auto) D1–D5 zostają.
- Zamknięcie (2026-12-26 (auto), Sofia, ran on ALDER): epika i MED-178 `done`. `Done when` 1–6 mają dowód w retrospektywie (testy, headless Edge) i w odbiorze na UM760 (Q2–Q10, Q15, Q16, MB). Sonda kafelków biegła na UM760 (8 kroków `PASS`), a sonda Moonlight nie biegła; `Done when` 5 żąda tylko gotowych skryptów i instrukcji. OKR-5 potwierdza Q2. OKR-1 mierzy się po 2 tygodniach używania, więc nie ma jeszcze wyniku.
- Decision (2026-12-26 (auto), Sofia): uwaga z Q10 (trzymane OK na „+10 s” przewija tylko raz) jest odrzucona jako defekt. To zachowanie zgodne z AD-7 („`ok` idzie tylko z `press`”), a użytkownik przyjął punkt. Uwaga z Q13 (dwa kafelki o id `moonlight-pc`) jest odrzucona: błąd aplikacji był poprawny, a kolizję dała instrukcja P2 planu odbioru (backlog-30).
- Decision (2026-12-26 (auto), Sofia): otwarte wpisy `deferred-work.md` z tej epiki mają właściciela, więc nowego wpisu nie ma: DW-592, DW-598, DW-599 — `backlog`; DW-594 — ticket 4.4; DW-597 — epic-instalator. Epika nie ma otwartego wpisu z `owner: epic-ustawienia-w-aplikacji`.
