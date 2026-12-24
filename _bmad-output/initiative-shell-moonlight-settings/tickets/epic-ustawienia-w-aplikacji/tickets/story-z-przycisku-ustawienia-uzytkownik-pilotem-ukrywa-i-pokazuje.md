---
id: 5
type: story
title: "Z przycisku „Ustawienia” użytkownik pilotem ukrywa i pokazuje kafelek"
parent: epic-ustawienia-w-aplikacji
covers: [E01-REQ-04, E01-REQ-05, E01-REQ-06, E01-REQ-09, E01-REQ-10, E01-REQ-13, E01-REQ-14, E01-REQ-17, E01-REQ-18]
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
tracker_status: in-progress
---

# Z przycisku „Ustawienia” użytkownik pilotem ukrywa i pokazuje kafelek

## Description

Użytkownik wchodzi z ekranu głównego w „Ustawienia” i samym pilotem ukrywa albo pokazuje kafelek. To pierwszy ekran ustawień, więc daje też to, z czego korzystają następne.

- **Ekrany:** przycisk w nagłówku, rama ustawień, sekcja Kafelki, strona kafelka z przełącznikiem.
- **Na żywo:** rejestr aplikacji jest stanem Orchestratora (AD-25).
- **Trwały zapis:** pierwszy zapis wyboru użytkownika, więc bilet buduje też podmianę jednym przeniesieniem i regułę po nieudanym sygnale gotowości (AD-24).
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
- **E01-REQ-06 — Jedno przeniesienie (DW-591):** WHEN `PreferencesStore` zapisuje `preferences.json`, MediaStation shall zrobić kolejno: `.tmp` z flush na dysk; `.bak` z przeczytanych bajtów, gdy plik był; jedno `File.Move` z nadpisaniem. Store shall nie wołać `File.Replace`, a start shall czytać tylko `preferences.json`, nigdy `.bak` ani `.tmp`.
- **E01-REQ-06 — Zajęty plik:** IF przeniesienie się nie uda, THEN MediaStation shall próbować do trzech razy co 200 ms (wstrzyknięty zegar).
- **E01-REQ-06 — Nieudany zapis:** IF którykolwiek krok zapisu się nie uda, także `.bak`, THEN MediaStation shall zostawić stary plik, usunąć `.tmp` i wydać `PreferencesWriteFailed`.
- **E01-REQ-04 — Sygnał nieudany poza próbą:** IF sygnał gotowości się nie uda i brakuje `install.json` (wtedy pliku próby nie czyta się) albo pliku próby, albo plik próby jest innej wersji, THEN MediaStation shall otworzyć zapis od razu, w tej samej kolejności co po sygnale, i zapisać w logu `preferencesWritesOpenedWithoutSignal`.
- **E01-REQ-04 — Sygnał nieudany w próbie:** IF sygnał gotowości się nie uda, `install.json` jest, a plik próby jest tej wersji, nieczytelny albo niepoprawny, THEN MediaStation shall zamknąć zapis do końca procesu i zapisać w logu `preferencesWritesHeld` z powodem `probation` albo `probationUnreadable`.
- **E01-REQ-06 — Migracja i pierwsza zmiana (DW-590):** WHILE nie przyszedł pierwszy `PreferencesChanged`, Orchestrator shall trzymać wartości startu i dołączać je do pierwszej zmiany, w jednym zapisie.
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
| E01-REQ-06 | dom z `preferences.json`; szew zatrzymuje Store przed każdym krokiem i po ostatnim; start na kopii `config\` | cała stara albo cała nowa treść, `InitialPreferences` = `null` | L1 bez App |
| E01-REQ-06 | folder z `.bak` i `.tmp`, bez `preferences.json` i bez plików technicznych | start nie czyta `.bak` ani `.tmp` (nowa instalacja) | L1 |
| E01-REQ-06 | krok `.bak` się nie udaje; udany zapis przy istniejącym pliku | `PreferencesWriteFailed`, stary plik, bez `.tmp`; `.bak` ma bajty przeczytane z dysku | L1 |
| E01-REQ-06 | plik otwarty w pierwszej próbie; plik otwarty przez trzy próby | zapis udany; zapis nieudany, stara treść zostaje, bez `.tmp` | L1 |
| E01-REQ-06 | źródło `PreferencesStore` | brak `File.Replace` | test źródła |
| E01-REQ-04 | każdy wiersz tabeli z AD-24 „Nieudany sygnał gotowości” | otwarty: migracja i `last-good\` na dysku; zamknięty: `config\` bajt w bajt taki sam | L1, `ReadinessGateTests` |
| E01-REQ-04 | `SupervisorRun`, sztuczne dziecko i czas, nieudany sygnał | w próbie: trzy starty, rollback, `config\` bez zmian; poza próbą: dziecko żyje ponad 120 s, zapis się udaje | L1 |
| E01-REQ-06 | nieudany zapis migracji, potem pierwsza zmiana ustawienia | jeden zapis z wartościami startu i zmianą | Orchestrator z fałszywymi portami |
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
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-24 „Podmiana jednym przeniesieniem” i „Nieudany sygnał gotowości”, AD-17, AD-25, AD-26, AD-16, AD-3)

## Notes

- Decision (2026-12-24 (auto), Sofia): test literału ma listę wyjątków dla starych plików z polskim tekstem; opróżnia ją epic-wersja-angielska. To doprecyzowanie AD-26.
- Decision (2026-12-24 (auto), Sofia): bilet znaczy zbudowane punkty AD-25 i AD-26 i poprawia „Zmiany” w AD-3, AD-8 (klik) i AD-16. Komunikaty i `change` tylko te, których używa.
- Decision (2026-12-24 (auto), Sofia): po AD-24 (merge 0e62a39e) bilet buduje obie reguły `[do zbudowania, ticket 1.5]` i zmienia testy przypięte do starej: `ReadinessGateTests.A_failed_signal_holds_the_writes_with_a_warning`, `ReadinessGateTests.The_migration_reaches_the_disk_only_through_a_gate_that_opened` i `PreferencesStoreTests.A_replace_that_moved_the_old_file_away_puts_it_back`. Zamyka DW-590 i DW-591.
- Decision (2026-12-24 (auto), Sofia): DW-590 rozstrzyga kierunek Winstona: wartości startu idą z pierwszą zmianą w jednym zapisie.
- Klik jako OK można odciąć, gdy bilet musi zmaleć (EXPERIENCE, „Handoff do architektury”).
- Jedno sprawdzenie ponad kryteria (ryzyko high): test, że przy pustych wyborach snapshot ekranu głównego jest taki jak przed biletem.
