---
type: acceptance-index
initiative: initiative-headless-tests
machine: ALDER
base_head: da0f4dc2
created: 2026-12-23
superseded_by: _bmad-output/releases/acceptance-0.4.0-dev.4-um760.md
---

# Odbiór inicjatywy initiative-headless-tests: kolejność planów

> **Zastąpiony 2026-12-25.** Nie odbieraj tym plikiem. Wszystko nieodebrane odbierasz jednym planem: [odbiór zbiorczy na UM760](../releases/acceptance-0.4.0-dev.4-um760.md).

## Wynik (2026-12-26)

Użytkownik odebrał wszystko na UM760 w [odbiorze zbiorczym](../releases/acceptance-0.4.0-dev.4-um760.md) (wersja 0.4.0-dev.4, commit `e3d56852`). Słowa użytkownika: „Odbiór zakończony.” Kolejność i czasy niżej są historią: nie rób tych kroków.

| Zakres | Werdykt | Punkty planu zbiorczego |
|---|---|---|
| Epika 1, granica żywego checku | `accepted` (wcześniej) | — |
| Epika 2, bramka i CI | `accepted` | M2, A1, A2, A3 |
| Epika 3, mapa pokrycia | `accepted` | M3, A2 |
| Epika 4, kontrakt strony headless | `accepted` | M4, A2 |
| Epika 5, luki mapy | `accepted` | M5, A2 |
| Epika 6, żywy bieg raz na epikę | `accepted` | M6, A3, A4, A5, A6 |
| Epika 7, nocna sonda dryfu | `accepted` | M7, A7, A8 |
| Backlog (tickety 1–4, 15, 21, 25–61) | `accepted` | Q1, Q3, Q10–Q14, MB, A9, A10 |

Ten plik mówi, w jakiej kolejności przechodzisz plany odbioru i ile czasu zajmuje każdy. Każdy plan jest szybkim odbiorem (`mode: quick`): czytasz punkty Q, uruchamiasz polecenia P i odpowiadasz, czy działa. Werdykt każdego ticketu wpisujesz w `## Werdykty` jego planu. Przygotowano 2026-12-23 na ALDER, `master` `da0f4dc2`.

Epika 1 (`epic-granica-zywego-checku`) jest już odebrana: werdykt `accepted` (commit `005fad2`, [plan](tickets/epic-granica-zywego-checku/epic-granica-zywego-checku-um760-acceptance.md)). Nie robisz jej ponownie.

## Najpierw

1. **Push `origin/master`.** `origin/master` to `1b431986` (2026-12-14); lokalny `master` jest 385 commitów dalej. Punkty o CI na GitHubie (epika 2 Q1, epika 4 Q6, epika 5 Q4) czytają bieg `ci.yml` na `master`. Bez pushu widzisz tylko stary bieg. Push to działanie na zewnątrz repo: robisz go ty (`git push origin master`). Bieg `ci.yml` trwa ok. 45 min; w tym czasie robisz inne plany.
2. **`live_run` zostaje `false` do kroku 8.** Epika 6 Q1 i epika 7 Q1 sprawdzają odmowę przy `false`. Po włączeniu `true` Leady zaczynają żywe biegi na końcu epik (Edge z oknem, konto Netflix). Dlatego część żywa epiki 7 jest ostatnia.
3. **UM760.** Pełna bramka na UM760 jest w epice 3 (Q1) i w epice 4 (Q7); jeden bieg bramki na UM760 na tym samym SHA może dać wynik dla obu punktów (zapisz SHA w obu). Pilot G20S Pro i host Moonlight są potrzebne tylko w planie backlogu (Q1, Q2). Bez UM760 te punkty to `n/a` z powodem, nie błąd.
4. **Pełna bramka na ALDER** (`tools/run-gates.ps1`, ok. 35–40 min, bez innej bramki w tym samym czasie): epika 5 Q1. Uruchom ją w tle i w tym czasie czytaj punkty innych planów, które nie uruchamiają testów.

## Kolejność

| # | Plan | Czas | Potrzeby |
|---|---|---|---|
| 1 | Epika 6, [epic-zywy-bieg-raz-na-epike](tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike-alder-acceptance.md) (Q1–Q10) | ok. 40 min (build testów i self-test skryptu biegu ok. 10 min; Q8 nieobowiązkowy z oknem na pulpicie) | ALDER; `live_run = false` (Q1). Skrypt żywego biegu: podstawa epiki 7. |
| 2 | Epika 7, [epic-nocna-sonda-dryfu](tickets/epic-nocna-sonda-dryfu/epic-nocna-sonda-dryfu-alder-acceptance.md), część maszynowa (Q1–Q4) | ok. 25 min (self-testy ok. 5 min; testy Node i ocena L3 ok. 10 min) | ALDER; `live_run = false` (Q1); `npm ci` w `web/`. |
| 3 | Epika 2, [epic-bramka-i-ci](tickets/epic-bramka-i-ci/epic-bramka-i-ci-alder-acceptance.md) (Q1–Q5) | ok. 30 min pracy plus ok. 45 min czekania na każdy bieg CI (Q1 i gałąź próbna Q4 mogą biec razem) | Push `origin/master` (Q1); `gh`; gałąź próbna z zepsutym testem (Q4), potem jej usunięcie. |
| 4 | Epika 5, [epic-luki-mapy](tickets/epic-luki-mapy/epic-luki-mapy-alder-acceptance.md) (Q1–Q7) | ok. 1 h (bramka ok. 35–40 min; Q3 kilka minut; reszta odczyt) | ALDER, pełna bramka (Q1); CI po pushu (Q4); Q7 nieobowiązkowy z Netflixem. |
| 5 | Epika 3, [epic-mapa-pokrycia](tickets/epic-mapa-pokrycia/epic-mapa-pokrycia-alder-acceptance.md) (Q1–Q7) | ok. 1 h (bramka na UM760 ok. 32 min; Q2–Q6 ok. 20 min) | UM760 z SDK .NET (Q1, albo `n/a`). |
| 6 | Epika 4, [epic-kontrakt-strony-headless](tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless-alder-acceptance.md) (Q1–Q9) | ok. 1–1,5 h (testy L3 ok. 10 min; bramka na UM760 ok. 32 min, wspólna z krokiem 5) | UM760 (Q1, Q7); CI po pushu (Q6); Q8 nieobowiązkowy z Netflixem na UM760. |
| 7 | Backlog, [backlog-2026-12-23](../backlog/backlog-2026-12-23-acceptance.md) (Q1–Q12, tickety 29–48) | ok. 1,5 h (build ok. 1 min; testy i self-testy ok. 15 min; Q1–Q2 sprzęt ok. 30 min) | Build aplikacji (P1); pilot G20S Pro i UM760 (Q1); host Moonlight (Q2); wydanie `-rc` na GitHubie (Q3, nieobowiązkowe). Stary plan `backlog-2026-12-01-acceptance.md` zostaje bez zmian. |
| 8 | Epika 7, [epic-nocna-sonda-dryfu](tickets/epic-nocna-sonda-dryfu/epic-nocna-sonda-dryfu-alder-acceptance.md), część żywa (Q5–Q12) | dzień 1: ok. 1,5 h (przygotowanie ok. 20 min; pomiar ok. 45–55 min, z tego 31 min bez dotykania komputera; okno i rejestracja ok. 15 min); potem co najmniej 3 noce i ok. 10 min odczytu | `live_run = true` (twój przełącznik, commit na `master`); ustawienia nocy ALDER; zalogowany profil Netflixa na ALDER; MediaStation i Moonlight zamknięte w oknie sondy. |

Razem: ok. 7–8 h pracy i czekania, w 2–3 dniach, plus noce sondy. Możesz dać werdykt epiki 7 po kroku 2 i zrobić krok 8 później; wtedy powiedz przy każdym tickecie, czy przyjmujesz go na dowodach maszynowych (plan epiki 7, kryterium).

## Po odbiorze

Odpowiedz w sesji odbioru planu (albo Initiative Leadowi) słowami: który punkt działa, który nie i co widziałeś. Sesja wpisze wyniki i werdykty. Tylko twoje „accepted” pozwala Sofii zamknąć epikę. Werdykty ticketów decydują, które tickety wchodzą do wydania.
