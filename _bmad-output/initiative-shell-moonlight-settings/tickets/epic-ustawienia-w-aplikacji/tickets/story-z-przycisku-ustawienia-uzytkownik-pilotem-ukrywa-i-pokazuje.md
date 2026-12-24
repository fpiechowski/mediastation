---
id: 5
type: story
title: "Z przycisku „Ustawienia” użytkownik pilotem ukrywa i pokazuje kafelek"
parent: epic-ustawienia-w-aplikacji
covers: [E01-REQ-05, E01-REQ-09, E01-REQ-10, E01-REQ-13, E01-REQ-14, E01-REQ-17, E01-REQ-18]
okrs: [OKR-1]
invariants: [INV-1, INV-2, INV-5, INV-7, INV-8]
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/mockups/key-settings-tiles.html
after: [1, 4]
refined: true
hitl: false
risk: high
tracker_id: "MED-191"
remote: "nimbalyst://MED-191"
tracker_status: backlog
---

# Z przycisku „Ustawienia” użytkownik pilotem ukrywa i pokazuje kafelek

## Description

Użytkownik wchodzi z ekranu głównego w „Ustawienia” i samym pilotem ukrywa albo pokazuje kafelek. To pierwszy ekran ustawień, więc daje też to, z czego korzystają następne.

- **Ekrany:** przycisk w nagłówku, rama ustawień, sekcja Kafelki, strona kafelka z przełącznikiem.
- **Na żywo:** rejestr aplikacji jest stanem Orchestratora (AD-25).
- **Teksty i klik:** słowniki `strings.pl.json` i `strings.en.json`, lewy klik jako OK.

## Requirements

- **E01-REQ-09 — Przycisk:** Shell shall pokazywać w nagłówku przycisk „Ustawienia” na prawo od przycisku aktualizacji.
- **E01-REQ-05 — Pliki techniczne:** MediaStation shall po każdej zmianie ustawienia zostawić `apps.json`, `input.json` i `settings.json` bajt w bajt bez zmian.
- **E01-REQ-09 — Fokus:** WHEN użytkownik naciśnie Górę na zakładkach, Shell shall postawić fokus na „Ustawienia”, a Lewo shall przejść na „Zaktualizuj”.
- **E01-REQ-09 — Nawigacja:** Shell shall prowadzić po ustawieniach według EXPERIENCE „Ustawienia”: sekcje z lewej, Wstecz o poziom wyżej, „Ekran główny”, Home z każdego miejsca.
- **E01-REQ-10 (OKR-1) — Ukrycie:** WHEN użytkownik ukryje kafelek, MediaStation shall usunąć go z ekranu głównego bez ponownego uruchomienia i zapisać wybór w `tiles`.
- **E01-REQ-10 (OKR-1) — Pokazanie:** WHEN użytkownik pokaże ukryty kafelek, MediaStation shall postawić go na ekranie głównym bez ponownego uruchomienia i zapisać wybór.
- **E01-REQ-10 — Działająca aplikacja:** IF ukrywana aplikacja działa, THEN MediaStation shall zapytać dialogiem z EXPERIENCE i po zgodzie zamknąć ją przed ukryciem.
- **E01-REQ-10 — Nieudane zamknięcie:** IF zamknięcie się nie uda, THEN kafelek shall zostać widoczny, a w miejscu „Zapisano” shall stać „Nie udało się zamknąć aplikacji <nazwa>. Spróbuj jeszcze raz.”
- **E01-REQ-10 — Ukryty nie startuje:** MediaStation shall odrzucać `LaunchApp` z ekranu głównego dla ukrytego kafelka.
- **E01-REQ-10 — Brak kafelków:** IF zakładka nie ma kafelka, THEN Shell shall pokazać zdanie pustej zakładki, a IF nie ma żadnego kafelka, fokus startowy shall stać na „Ustawienia”.
- **E01-REQ-13 — Słowniki:** Teksty nowych ekranów shall pochodzić ze słowników w Core, w `pl` i `en`.
- **E01-REQ-13 — Błąd budowy:** IF klucz jest tylko w jednym języku, parametry się różnią albo kod używa klucza, którego nie ma, THEN build shall kończyć się błędem.
- **E01-REQ-13 — Strażnik literałów:** Test L0 shall odrzucać nowy literał z polską literą w `web/shell/src` i w kodzie okna OSK.
- **E01-REQ-14 — Klik:** WHEN użytkownik kliknie lewym przyciskiem element ekranu Shella, Shell shall ustawić na nim fokus i wysłać ten sam Intent co po OK.
- **E01-REQ-14 — Wskaźnik:** WHILE wskaźnik tylko się porusza, Shell shall nie zmieniać fokusu.
- **E01-REQ-18 — Zapisano:** WHEN zapis się uda, Shell shall pokazać „Zapisano” przez 3 s; IF się nie uda, shall przywrócić wartość i pokazać komunikat błędu.
- **E01-REQ-17 — Ostrość:** Testy L3 shall zapisać zrzuty ekranów ustawień przy `deviceScaleFactor` 1, 1,5 i 3.
- **E01-REQ-10 — Bez restartu:** WHEN użytkownik zatwierdzi zmianę ukrycia albo pokazania kafelka, MediaStation shall zastosować zmianę bez restartu MediaStation i bez widoku pulpitu (AD-25).

## Invariants & Boundaries

- Binding invariants: `INV-1` (działa od razu), `INV-2` (wspólne panele dla kreatora), `INV-5`, `INV-7`, `INV-8`
- Must not change: kafelki i kolejność bez zmian wyboru; sterowanie ekranu głównego poza Górą z zakładek.
- Poza biletem: kolejność (ticket 6), nazwa (ticket 7), sekcja Ogólne (tickety 7 i 8), „Dodaj kafelek” i usuwanie (epic-wlasne-kafelki).

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E01-REQ-10 | ukrycie Netflixa, który nie działa | brak kafelka na ekranie głównym, wpis w `preferences.json`, `apps.json` bez zmian | Orchestrator z fałszywymi portami, reducer Shella |
| E01-REQ-10, -05 | pokazanie ukrytego kafelka | kafelek na starym miejscu; trzy pliki techniczne bez zmian | Orchestrator, L1 |
| E01-REQ-10 | ukrycie działającej aplikacji, „Anuluj” i zgoda | nic; potem `StopApp`, `ProcessExited`, ukrycie | Orchestrator |
| E01-REQ-13 | klucz usunięty z `en` | build z błędem | test builda słowników |
| E01-REQ-18 | `PreferencesWriteFailed` | przełącznik wraca, komunikat błędu | reducer, most |
| E01-REQ-09, -17 | strony ustawień w `pl` i `en` | zrzuty w trzech skalach | `npm run test:edge` |

Verify: Testy .NET bez `Desktop`, `npm test` i `npm run test:edge` przechodzą; plan podaje ścieżki zrzutów w trzech skalach. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: ostrość na telewizorze i wygoda z pilotem w akceptacji epiki.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-ustawienia-w-aplikacji/epic-ustawienia-w-aplikacji.md, sekcja Requirements
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#home
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#ustawienia
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#kafelki
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#voice-and-tone
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md#components
- mockup — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/mockups/key-settings-tiles.html (ekrany 1–4)
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-25, AD-26, AD-16, AD-3)

## Notes

- Decision (2026-12-24 (auto), Sofia): test literału ma listę wyjątków dla starych plików z polskim tekstem; opróżnia ją epic-wersja-angielska. To doprecyzowanie AD-26.
- Decision (2026-12-24 (auto), Sofia): bilet znaczy zbudowane punkty AD-25 i AD-26 i poprawia „Zmiany” w AD-3, AD-8 (klik) i AD-16. Komunikaty i `change` tylko te, których używa.
- Klik jako OK można odciąć, gdy bilet musi zmaleć (EXPERIENCE, „Handoff do architektury”).
- Jedno sprawdzenie ponad kryteria (ryzyko high): test, że przy pustych wyborach snapshot ekranu głównego jest taki jak przed biletem.
