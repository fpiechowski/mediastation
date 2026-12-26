---
id: 4
type: story
title: "Ekran błędu konfiguracji naprawia konfigurację jednym przyciskiem"
parent: epic-pilot-wersja-i-naprawa
covers: [E04-REQ-13, E04-REQ-14, E04-REQ-15, E04-REQ-16, E04-REQ-17, E04-REQ-18, E04-REQ-19, E04-REQ-20, E04-REQ-21]
okrs: [OKR-1]
invariants: [INV-5, INV-7, INV-8]
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
after: ['1.1', '1.4', '1.5']
refined: true
hitl: false
risk: high
tracker_id: "MED-220"
remote: "nimbalyst://MED-220"
tracker_status: in-progress
---

# Ekran błędu konfiguracji naprawia konfigurację jednym przyciskiem

## Description

Dziś ekran „Coś nie gra w konfiguracji” nie ma akcji i każe poprawić plik ręcznie. Po tym bilecie ma dwa przyciski, a MediaStation naprawia pliki i uruchamia się od nowa. Bilet zamyka DW-573 (stała ścieżka) i DW-594 (odrzucone wersje po naprawie).

## Requirements

- **E04-REQ-13 — Przyciski:** WHEN ekran błędu się pokaże, MediaStation shall pokazać „Przywróć poprzednie ustawienia” i „Spróbuj jeszcze raz” z fokusem na pierwszym.
- **E04-REQ-13 — Od nowa:** IF `preferences.json` jest zepsuty i nie ma dobrej kopii, albo pliku `preferences.json` nie ma, a zepsuty plik techniczny nie ma dobrej kopii, THEN MediaStation shall pokazać „Zacznij od nowa” zamiast „Przywróć poprzednie ustawienia”.
- **E04-REQ-13 — Dobra kopia:** IF kopii w `config\last-good\` nie da się przeczytać albo nie przechodzi ona walidacji startu, THEN MediaStation shall traktować ją jak brak kopii.
- **E04-REQ-13 — Obsługa:** MediaStation shall obsługiwać te przyciski strzałkami, OK i kliknięciem.
- **E04-REQ-14 — Przywrócenie:** WHEN użytkownik wybierze „Przywróć poprzednie ustawienia”, MediaStation shall odłożyć każdy zepsuty plik jako `<nazwa>.broken-<rrrrMMdd-GGmmss>` i przywrócić jego dobrą kopię, gdy ona jest, jednym przeniesieniem.
- **E04-REQ-14 — Plik techniczny bez dobrej kopii:** IF zepsuty plik techniczny nie ma dobrej kopii, THEN MediaStation shall tylko odłożyć go jako `.broken-…` i od następnego startu stosować jego wartość wbudowaną.
- **E04-REQ-14 — Pozostałe pliki:** WHILE trwa przywracanie, MediaStation shall nie zmieniać plików, które nie są zepsute.
- **E04-REQ-15 — Od nowa:** WHEN użytkownik wybierze „Zacznij od nowa”, MediaStation shall zmienić nazwy plików technicznych, potem `preferences.json`, na `.broken-…` i zostawić profile i `data\`.
- **E04-REQ-15 — Widok po restarcie:** WHEN MediaStation startuje po „Zacznij od nowa”, MediaStation shall pokazać ekran główny na wartościach wbudowanych.
- **E04-REQ-16 — Jeszcze raz:** WHEN użytkownik wybierze „Spróbuj jeszcze raz”, MediaStation shall uruchomić się od nowa bez zmiany plików.
- **E04-REQ-17 — Uprzedzenie:** WHEN użytkownik wybierze akcję, MediaStation shall pokazać zamiast przycisków zdanie „Uruchamiam się od nowa. Przez chwilę zobaczysz pulpit. Nic nie naciskaj.”.
- **E04-REQ-17 — Cisza:** WHILE to zdanie stoi na ekranie, MediaStation shall ignorować każdą Action i każdą następną akcję.
- **E04-REQ-17 — Koniec:** WHEN miną 3 s i operacja na plikach się skończy, także błędem, MediaStation shall skończyć proces kodem 19.
- **E04-REQ-17 — Supervisor:** WHEN dziecko skończy się kodem 19, supervisor shall uruchomić je od razu i nie liczyć nieudanego startu.
- **E04-REQ-18 — Przerwanie:** IF `restore` albo `startOver` przerwie się w dowolnym kroku, THEN następny start shall pokazać ekran błędu albo dom po naprawie, a nie wartości migracji.
- **E04-REQ-19 — Odrzucone:** WHEN pierwsza gotowość przyjdzie po kodzie 19, supervisor shall usunąć wpisy odrzuconych wersji z powodem `configErrors` i zostawić wpisy `notReady`.
- **E04-REQ-20 — Folder:** MediaStation shall podawać na ekranie błędu folder `config`, z którego czyta, także przy innym data root.
- **E04-REQ-20 — Język:** MediaStation shall pokazywać tytuł, wskazówkę, przyciski i zdanie o restarcie w języku z `preferences.json`, a gdy nie da się go odczytać, w języku Windows.
- **E04-REQ-21 — Okres próbny:** WHILE wersja jest w okresie próbnym, MediaStation shall nie zmieniać plików w `config\` ani kończyć się kodem 19.

## Invariants & Boundaries

- Binding invariants: `INV-5` (domownicy: profile i logowanie zostają), `INV-7` (treść plików technicznych zmienia tylko przywrócona kopia), `INV-8` (kontrakt MVP)
- Must not change: rollback w okresie próbnym (AD-17), reguły zapisu `preferences.json` (AD-24), żadna aplikacja nie startuje na ekranie błędu.
- Non-goal: kreator po „Zacznij od nowa”; tłumaczenie powodów błędu (epic-wersja-angielska).

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E04-REQ-13 | Zepsuty plik z kopią i bez kopii; dwa zepsute pliki z jedną kopią (trzy wiersze tabeli z AD-24); zła kopia; brak `preferences.json` | Właściwa para przycisków | Testy L0 planu, Orchestratora i L3 |
| E04-REQ-14 | Zepsuty plik techniczny bez dobrej kopii | Plik odłożony; działa wartość wbudowana; reszta bajt w bajt bez zmian | Testy L1 |
| E04-REQ-14, -15, -16 | Każda akcja na folderze tymczasowym | Opisane nazwy i treści plików | Testy L1 |
| E04-REQ-18 | Zatrzymanie przed każdym krokiem `restore` i `startOver` | Start na kopii folderu nie daje wartości migracji | Test L1 z szwem |
| E04-REQ-17 | Operacja trwa 0 s i 5 s; drugi klik | Kod 19 po max(3 s, operacja), jedna operacja | Test ze sztucznym czasem |
| E04-REQ-19 | Lista z `configErrors` i `notReady`, koniec dziecka kodem 19 | Zostaje tylko `notReady` | Test `SupervisorRun` |
| E04-REQ-20, -21 | Inny data root; wersja w okresie próbnym | Właściwy folder; `config\` bajt w bajt bez zmian | Testy i L3 w `pl` i `en` |

Verify: na folderze tymczasowym z zepsutym `apps.json` i kopią `restore` przywraca plik, proces kończy się kodem 19, a następne wczytanie konfiguracji nie ma błędów.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-pilot-wersja-i-naprawa/epic-pilot-wersja-i-naprawa.md, sekcja Requirements
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#ekran-błędu-konfiguracji
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#voice-and-tone
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md#components
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-24, AD-17, AD-26)
- deferred work — _bmad-output/initiative-mediastation-mvp/deferred-work.md (DW-573, DW-594)

## Notes

- Decision (2026-12-26 (auto), Sofia): o tym, który przycisk jest pierwszy, decyduje AD-24, „Kiedy jest `restore`”, i UX-45. Ta decyzja unieważnia wcześniejszą decyzję (auto), że `restore` wymaga kopii każdego zepsutego pliku.
- Ryzyko wysokie: zła naprawa gubi konfigurację. Dodatkowe sprawdzenie: test, że po każdej akcji każda treść sprzed akcji nadal leży w `config\` pod nazwą pliku, `.broken-…` albo w `last-good\`.
- O okresie próbnym dziecko wie z pliku próby (`probation.json`), tak jak w AD-24, „Nieudany sygnał gotowości”.
- Smoke akceptacyjny na UM760 sprawdza restart pod prawdziwym supervisorem (UX-20).
