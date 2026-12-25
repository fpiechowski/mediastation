---
id: 1
type: story
title: "Strona WWW wpisana do preferences.json działa jako kafelek"
parent: epic-wlasne-kafelki
covers: [E02-REQ-04, E02-REQ-05, E02-REQ-06, E02-REQ-10]
invariants: [INV-5, INV-7, INV-8]
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
after: ['1.1', '1.4', '1.5']
refined: true
hitl: false
risk: high
tracker_id: "MED-195"
remote: "nimbalyst://MED-195"
tracker_status: in-progress
---

# Strona WWW wpisana do preferences.json działa jako kafelek

## Description

Nowy typ kafelka `website` otwiera dowolną stronę w Edge. Wpis pochodzi z `ownApps` w `preferences.json`; formularz dodawania robi ticket 2.

- **Droga ryzyka:** obca strona nie może dostać tego, co ma Netflix.
- **Start i powrót:** pełny ekran, własny profil, kursor, Home i Wstecz.

## Requirements

- **E02-REQ-04 — Wpis z wyborów:** WHEN `ownApps` ma wpis `website`, MediaStation shall dodać go do rejestru aplikacji i pokazać jako kafelek na jego zakładce.
- **E02-REQ-04 — Zła wartość:** IF wpis `website` ma identyfikator inny niż `site-<8 hex>` albo adres, którego nie przyjmuje walidacja, THEN MediaStation shall pominąć ten wpis i zapisać `warn preferenceIgnored`.
- **E02-REQ-04 — Walidacja adresu:** Core shall sprawdzać adres jedną funkcją: `http` albo `https`, bez loginu, do 2048 znaków.
- **E02-REQ-04 — Wybory kafelka:** MediaStation shall stosować do kafelka strony nazwę, ukrycie i kolejność z `preferences.json` tak jak do kafelków z `apps.json`.
- **E02-REQ-04 — Rodzaj w ustawieniach:** Sekcja Kafelki shall pokazywać przy kafelku strony rodzaj „Strona WWW” w obu językach.
- **E02-REQ-04 — Uruchomienie:** WHEN użytkownik otworzy kafelek, BrowserHost shall uruchomić Edge na pełnym ekranie z profilem `profiles\<appId>` i wolnym portem z 9220–9239, poza portami z `apps.json`.
- **E02-REQ-04 — Kursor i klawisze:** WHILE strona jest na wierzchu, MediaStation shall pokazywać kursor i przekazywać jej strzałki, OK i litery bez zmian.
- **E02-REQ-05 — Home:** WHEN użytkownik naciśnie Home, MediaStation shall pokazać ekran główny.
- **E02-REQ-05 — Wstecz:** WHEN użytkownik naciśnie Wstecz, MediaStation shall cofnąć stronę, a na pierwszej stronie zrobić to, co po Home.
- **E02-REQ-05 — Brak odpowiedzi:** IF strona nie odpowie na `NavigateBack` w 500 ms, THEN MediaStation shall zrobić to, co po Home.
- **E02-REQ-06 — Most:** IF strona typu `website` wyśle `trustedKey`, `playback` albo `action`, THEN most shall odrzucić komunikat.
- **E02-REQ-06 — Typ web:** MediaStation shall zostawić listę metod CDP i reguły typu `web` bez zmian.
- **E02-REQ-10 — Log:** MediaStation shall zapisywać w logu tylko `appId` strony, bez adresu i tytułu.
- **E02-REQ-04 — Znak na kafelku:** Kafelek strony bez ikony shall pokazywać nazwę jako znak.
- **E02-REQ-04 — Gotowość bez skryptu:** BrowserHost shall uznać stronę `website` za uruchomioną bez czekania na komunikat ze strony.

## Invariants & Boundaries

- Binding invariants: `INV-5` (domownicy), `INV-7` (wartości techniczne), `INV-8` (reszta kontraktu MVP)
- Must not change: typ `web`, manifest i sterownik Netflixa; `apps.json` nie zna typu `website`.
- Poza biletem: formularz (ticket 2), klawiatura, tło i adopcja (ticket 3), nowe okna (ticket 8), chip „Niedostępne” (ticket 5).

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E02-REQ-04 | `preferences.json` z wpisem `website` | kafelek na zakładce; argumenty Edge z profilem i portem z zakresu | Core, host z fałszywym CDP |
| E02-REQ-05 | fixture: druga strona, Wstecz dwa razy | pierwsza strona, potem ekran główny | L3, Orchestrator |
| E02-REQ-05 | CDP milczy | Home po 500 ms | Orchestrator ze sztucznym czasem |
| E02-REQ-06 | fixture wysyła `trustedKey`, `playback`, `action` | komunikaty odrzucone; lista metod `web` taka sama | L3, test obu list |
| E02-REQ-10 | otwarcie strony z adresem i tytułem | log bez adresu i tytułu | test logu |
| E02-REQ-04 | strzałki, OK i litera nad stroną; kursor | klawisze surowe do strony, bez Actions; kursor dozwolony | polityka wejścia |
| E02-REQ-04 | wpis bez ikony | nazwa na kafelku | reducer, L3 |
| E02-REQ-04 | wpisy: zły identyfikator, `ftp://a`, adres z loginem, dobry wpis | na ekranie tylko dobry; `preferenceIgnored` dla reszty | Core |
| E02-REQ-04 | ukrycie, nazwa i kolejność kafelka strony | jak dla kafelka z `apps.json`; `ownApps` zostaje w pliku | Core, Store |
| E02-REQ-04 | sekcja Kafelki w `pl` i `en` | rodzaj „Strona WWW” | L3 |

Verify: Testy .NET bez `Desktop`, `npm test` i `npm run test:edge` przechodzą. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: prawdziwa strona i pilot z kursorem w akceptacji epiki.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-wlasne-kafelki/epic-wlasne-kafelki.md, sekcja Requirements
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-31, AD-24 pole `ownApps`, AD-25, AD-1, AD-6, AD-8)
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#strona-www

## Notes

- Decision (2026-12-24 (auto), Sofia): na tym etapie wpis `website` powstaje ręcznie w `preferences.json`. To droga testu, nie funkcja dla użytkownika.
- Decision (2026-12-25 (auto), Sofia): rejestr powstaje w tym bilecie tylko przy starcie. Zmianę rejestru na żywo buduje ticket 2.
- Decision (2026-12-25 (auto), Initiative Lead): kafelek `website` z `ownApps` daje w snapshocie `icon: null`. Do ticketu 6 Shell zna tylko host obrazków `icons`, a własny obrazek leży w `data\images\`. Pełną regułę (AD-26 „Host obrazka”) buduje ticket 6.
- Jedno sprawdzenie ponad kryteria (ryzyko high): test, że przy pustym `ownApps` rejestr, argumenty Edge i komendy do Netflixa są takie jak przed biletem.
