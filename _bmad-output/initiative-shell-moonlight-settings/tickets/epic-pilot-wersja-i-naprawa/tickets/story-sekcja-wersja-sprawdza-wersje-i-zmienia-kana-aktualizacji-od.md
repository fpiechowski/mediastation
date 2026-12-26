---
id: 3
type: story
title: "Sekcja Wersja sprawdza wersję i zmienia kanał aktualizacji od razu"
parent: epic-pilot-wersja-i-naprawa
covers: [E04-REQ-10, E04-REQ-11, E04-REQ-12]
okrs: [OKR-1]
invariants: [INV-1, INV-5, INV-7, INV-8]
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
after: ['1.5', '1.8', 2]
refined: true
hitl: false
risk: medium
tracker_id: "MED-221"
remote: "nimbalyst://MED-221"
tracker_status: backlog
---

# Sekcja Wersja sprawdza wersję i zmienia kanał aktualizacji od razu

## Description

W ustawieniach dochodzi sekcja Wersja z dwoma wierszami: wersja MediaStation i „Aktualizacje”. Dziś kanał jest tylko w `settings.json` i działa po restarcie. Po tym bilecie wybór z UI zakrywa plik i działa od razu.

## Requirements

- **E04-REQ-10 — Wiersz wersji:** WHEN użytkownik otworzy sekcję Wersja, MediaStation shall pokazać numer wersji i ostatni znany wynik sprawdzenia: „Masz najnowszą wersję”, „Dostępna wersja <wersja>” albo „Nie udało się sprawdzić. Spróbuj jeszcze raz.”; przed pierwszym wynikiem sam numer.
- **E04-REQ-10 — Sprawdzenie:** WHEN użytkownik naciśnie OK bez znanej nowszej wersji, MediaStation shall pokazać „Sprawdzam…”, a potem wynik.
- **E04-REQ-10 — Aktualizacja:** WHEN użytkownik naciśnie OK przy „Dostępna wersja”, MediaStation shall zacząć tę samą aktualizację co przycisk „Zaktualizuj”, z jego tekstami stanu.
- **E04-REQ-11 — Wybór:** WHEN użytkownik otworzy wiersz „Aktualizacje”, MediaStation shall pokazać „Stabilne” i „Testowe” z fokusem na obecnej wartości i ostrzeżeniem o wersjach testowych.
- **E04-REQ-11 — Skutek:** WHEN użytkownik wybierze inny kanał, MediaStation shall zapisać go w `preferences.json`, usunąć ofertę starego kanału i od razu sprawdzić wersję; w trakcie pobierania oferta shall zniknąć, a sprawdzenie ruszyć po jego końcu; trwające sprawdzenie shall zostać anulowane, jego wynik nie daje oferty, a nowe sprawdzenie rusza od razu.
- **E04-REQ-11 — Powrót:** WHEN użytkownik wróci na „Stabilne” z wersji testowej, MediaStation shall pokazać „Zostaje obecna wersja. Następna stabilna przyjdzie, gdy będzie nowsza.” i nie proponować niższej wersji.
- **E04-REQ-11 — Plik techniczny:** IF `preferences.json` nie ma kanału, THEN MediaStation shall stosować `update.channel` z `settings.json`.
- **E04-REQ-11 — Przykryty plik:** WHEN kanał z `preferences.json` jest inny niż w `settings.json`, MediaStation shall zapisać `info settingOverridden {key: update.channel}` bez wartości.
- **E04-REQ-11 — Zapis nieudany:** IF zapis kanału się nie uda, THEN MediaStation shall zostawić poprzedni kanał i jego ofertę.
- **E04-REQ-11 — Trwająca aktualizacja:** WHILE pobieranie albo instalacja trwa, MediaStation shall ich nie przerywać po zmianie kanału, a po powrocie na „Stabilne” shall nie instalować pobranej wersji testowej.
- **E04-REQ-12 — Bez aktualizacji:** IF instalacja nie obsługuje aktualizacji, THEN wiersz „Aktualizacje” shall być nieaktywny z powodem „Ta kopia MediaStation nie aktualizuje się sama.”.
- **E04-REQ-12 — Bez sprawdzania:** IF instalacja nie obsługuje aktualizacji, THEN wiersz wersji shall pokazywać tylko numer i nie pytać sieci po OK.

## Invariants & Boundaries

- Binding invariants: `INV-1` (bez restartu), `INV-5` (domownicy), `INV-7` (klucz w `settings.json` dalej działa), `INV-8` (kontrakt MVP)
- Must not change: reguła oferty obu kanałów (AD-17), brak cofania wersji, rollback i lista odrzuconych, przycisk „Zaktualizuj” na ekranie głównym.
- Non-goal: wiersze „Pomoc i zgłoszenia” i „Licencje” (epic-dokumentacja-uzytkownika).

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E04-REQ-10 | Fałszywy transport: brak nowszej, nowsza, błąd sieci | Trzy stany wiersza, „Sprawdzam…” w trakcie | Testy Orchestratora i Updatera |
| E04-REQ-11 | Zmiana na testowe z prerelease, potem powrót | Oferta pojawia się i znika, bez niższej wersji | Testy Orchestratora i Updatera |
| E04-REQ-11 | Zmiana kanału w trakcie pobierania, także powrót na „Stabilne” z pobieraną wersją testową | Pobieranie trwa; po jego końcu sprawdzenie nowego kanału; wersja testowa nie jest instalowana | Testy Orchestratora i Updatera |
| E04-REQ-11 | Zmiana kanału w trakcie sprawdzenia, także odpowiedź po anulowaniu | Stare sprawdzenie nie daje oferty; nowe rusza od razu i nie jest `busy` | Testy Orchestratora i Updatera |
| E04-REQ-11 | Restart po wyborze; brak wyboru | Kanał z `preferences.json`; inaczej z `settings.json` | Test startu |
| E04-REQ-12 | Proces bez `install.json` | Wiersz nieaktywny z powodem, zero zapytań | Test Orchestratora i L3 |

Verify: L3 sekcji Wersja w `pl` i `en`: sprawdzenie, dialog kanału z ostrzeżeniem, powrót na stabilne.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-pilot-wersja-i-naprawa/epic-pilot-wersja-i-naprawa.md, sekcja Requirements
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#sekcja-wersja
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#voice-and-tone
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md#components
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-25, AD-17, AD-24, AD-26)

## Notes

- Decision (2026-12-26 (auto), Sofia): według UX-42 nieaktywny wiersz ma jeden tekst dla wszystkich powodów: „Ta kopia MediaStation nie aktualizuje się sama.”, po angielsku „This copy of MediaStation does not update itself.”. Powód techniczny jest w logu. Wymaganie „Bez sprawdzania” odpowiada UX-44.
- Decision (2026-12-26 (auto), Sofia): zmiana kanału nie przerywa pobierania, bo pobieranie ma pierwszeństwo przed sprawdzeniem (AD-17, DW-380). Nowy kanał działa od następnego sprawdzenia. Koniec pobierania idzie według AD-25, „Zmiana kanału w trakcie pobierania”. Trwające sprawdzenie jest anulowane według AD-25, „Zmiana kanału w trakcie sprawdzenia”.
