---
id: 6
type: story
title: "Użytkownik dodaje program Windows z listy i uruchamia go kafelkiem"
parent: epic-wlasne-kafelki
covers: [E02-REQ-12, E02-REQ-15, E02-REQ-16, E02-REQ-22]
okrs: [OKR-1]
invariants: [INV-1, INV-2, INV-5, INV-8]
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
after: [5]
refined: true
hitl: false
risk: high
tracker_id: "MED-200"
remote: "nimbalyst://MED-200"
tracker_status: in-progress
---

# Użytkownik dodaje program Windows z listy i uruchamia go kafelkiem

## Description

Użytkownik dodaje program Windows bez znajomości ścieżki: wybiera go z listy w „Dodaj kafelek”.

- **Lista:** tylko programy z `exe`; programy ze Sklepu to ticket 7.
- **Obrazki:** każdy obrazek ma w komunikacie host (`ImageRef`).
- **Administrator:** ostrzeżenie o prawach administratora to ticket 10.

## Requirements

- **E02-REQ-15 — Lista:** WHEN użytkownik otworzy „Program Windows”, MediaStation shall odczytać `shell:AppsFolder` w tle i pokazać programy z `exe` alfabetycznie, z ikonami.
- **E02-REQ-15 — Czekanie:** WHILE lista się wczytuje, Shell shall pokazywać „Szukam programów…”, a Wstecz shall działać od razu.
- **E02-REQ-15 — Litery:** WHEN użytkownik naciśnie Prawo albo Lewo na liście, Shell shall przejść do następnej albo poprzedniej litery.
- **E02-REQ-15 — Brak na liście:** Ostatni wiersz listy shall mówić, żeby dodać program do menu Start.
- **E02-REQ-15 — Komunikat `programs`:** Core shall wysłać całą listę, posortowaną według `name` w języku tekstów, z polami `programKey`, `name`, `icon` i `tileAppId`, bez ścieżki i argumentów.
- **E02-REQ-15 — Pusta lista:** IF odczyt listy się nie uda, THEN Core shall wysłać pustą listę i zapisać `warn programListFailed`.
- **E02-REQ-16 — Nieznany klucz:** IF `programKey` nie ma na ostatniej liście, THEN Core shall zwrócić `settingResult` z `unknownProgram`.
- **E02-REQ-15 — Widoczny kafelek (UX-32):** WHEN program ma widoczny kafelek, lista „Dodaj kafelek” shall pokazywać „Jest już na ekranie głównym”, a OK shall otworzyć stronę tego kafelka.
- **E02-REQ-15 — Ukryty kafelek (UX-32):** WHEN program ma ukryty kafelek, lista „Dodaj kafelek” shall pokazywać „Ma już ukryty kafelek”, a OK shall otworzyć jego stronę z fokusem na „Pokazuj na ekranie głównym”; kafelek zostaje ukryty.
- **E02-REQ-15 — Powrót z istniejącego (UX-34):** WHEN użytkownik naciśnie Wstecz na stronie kafelka, którą otworzyła lista „Dodaj kafelek”, Shell shall wrócić do sekcji Kafelki z fokusem na wierszu tego kafelka.
- **E02-REQ-12 — Inny kafelek na liście (UX-33):** WHILE lista jest otwarta z wiersza „Program”, wiersz programu innego kafelka shall być nieaktywny z podpisem z UX-32 jako powodem.
- **E02-REQ-12 — Program tego kafelka (UX-33):** WHEN użytkownik naciśnie OK na pozycji „Program tego kafelka”, Shell shall wrócić na stronę kafelka, na wiersz „Program”, bez zapisu i bez linii „Zapisano”.
- **E02-REQ-12 — Fokus startowy (UX-35):** WHEN lista otwiera się z wiersza „Program”, Shell shall postawić fokus na „Program tego kafelka”, a gdy go nie ma, na pierwszym wierszu.
- **E02-REQ-15 — Bez ikony (UX-40):** WHEN pozycja listy nie ma obrazka, Shell shall pokazać symbol `web_asset`.
- **E02-REQ-16 — Dodanie:** WHEN użytkownik wybierze program, MediaStation shall dodać kafelek `program-<8 hex>` na końcu Video i otworzyć jego stronę z linią „Zapisano”.
- **E02-REQ-16 — Wpis z wyborów:** WHEN `ownApps` ma wpis `native` z `program.exe`, MediaStation shall dodać go do rejestru przy starcie i po zmianie, przez `SetAppRegistry`.
- **E02-REQ-16 — Uruchomienie:** WHEN użytkownik otworzy ten kafelek, MediaStation shall uruchomić program z `exe` i `args`.
- **E02-REQ-12 — Program w ustawieniach:** Komunikat `settings` shall podawać nazwę programu własnego kafelka dla wiersza „Program”, bez ścieżki.
- **E02-REQ-12 — Zmiana programu:** WHEN użytkownik wybierze w wierszu „Program” program bez kafelka, MediaStation shall użyć go od następnego otwarcia.
- **E02-REQ-22 — Języki i ostrość:** Nowe teksty shall pochodzić ze słowników `pl` i `en`, a ekrany i ikony shall być ostre przy skali 1, 1,5 i 3.
- **E02-REQ-16 — Ikona na kafelku:** Kafelek własnego programu shall pokazywać ikonę programu z `data\images\`, a bez ikony nazwę.
- **E02-REQ-16 — Ikona w wyborach:** WHEN `addProgram` albo `setProgram` zapisuje `program`, MediaStation shall zapisać w `icon` wpisu nazwę pliku z `data\images\` w tym samym zapisie; App zapisuje plik, zanim poda listę.
- **E02-REQ-16 — `ImageRef`:** `icon` w snapshocie i w `programs` shall być `ImageRef{ host: icons|images, file }` albo `null`; Core wybiera host ze źródła wpisu (`ownApps` daje `images`, `apps.json` i rejestr wbudowany dają `icons`).
- **E02-REQ-16 — Strona bez ikony:** Kafelek typu `website` shall mieć dalej `icon: null`.
- **E02-REQ-16 — Adres obrazka:** Shell shall składać adres obrazka jedną funkcją z mapą hostów o kluczach z typu `generated` i odrzucać komunikat z obrazkiem bez hosta albo z nieznanym hostem.
- **E02-REQ-16 — Host `images`:** Okno shella shall tworzyć foldery obu hostów i mapować `images.mediastation.example` na `data\images\` z `DenyCors`, w Debug i w Release, a oba CSP shall dopuszczać go tylko w `img-src`.
- **E02-REQ-16 — Brak pliku:** IF plik ikony kafelka nie istnieje, THEN App shall podać `icon: null` i zapisać `warn appIconMissing`.
- **E02-REQ-16 — Plik znika później:** IF obrazek się nie załaduje, THEN Shell shall pokazać widok bez pliku i nie ładować tego samego adresu po następnym snapshocie.
- **E02-REQ-16 — Bez sprzątania:** App shall nie usuwać żadnego pliku z `data\images\`.
- **E02-REQ-16 — Powrót:** WHEN użytkownik naciśnie Wstecz na stronie nowego kafelka, Shell shall wrócić do sekcji Kafelki z fokusem na wierszu tego kafelka.

## Invariants & Boundaries

- Binding invariants: `INV-1`, `INV-2`, `INV-5`, `INV-8`
- Must not change: wpisy `native` z `apps.json`; Shell nigdy nie wysyła ścieżki (`programKey`).
- Bez zmian: `icon` w `apps.json`, folder `config/icons/` i host `icons.mediastation.example`.
- Poza biletem: `moonlightProgramKey`, podpis „Obecny program”, lista programów w sekcji Moonlight i `setMoonlightProgram` (epic-hosty-moonlight); komunikat `programs` nie ma pustego pola na zapas.
- Poza biletem: okładki gier (epic-hosty-moonlight); ostrzeżenie o administratorze (ticket 10).

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E02-REQ-15 | zapisane dane listy z odinstalatorem i adresem | tylko programy, alfabetycznie | Core/App na zapisanych danych |
| E02-REQ-16 | wybór programu | wpis, snapshot bez restartu, komenda startu z `exe` | Orchestrator, host |
| E02-REQ-16 | start z wpisem `native` w `ownApps`; wpis bez `program` | kafelek; wpis pominięty z `preferenceIgnored` | Core |
| E02-REQ-12, -13 | zmiana programu i usunięcie własnego programu | nowy program od następnego startu; kafelek znika | Orchestrator |
| E02-REQ-22 | obie listy i strona kafelka w `pl` i `en` | zrzuty w trzech skalach, ikony 2× | `npm run test:edge` |
| E02-REQ-15 | wczytywanie i Wstecz; Prawo i Lewo; program z kafelkiem; koniec listy | „Szukam programów…” i wyjście; skok po literach; strona kafelka; zdanie o menu Start | reducer, L3 |
| E02-REQ-16 | program z ikoną i bez; Wstecz po dodaniu | ikona albo nazwa; fokus na nowym wierszu | reducer, L3 |
| E02-REQ-15, -12 (UX-32, -33, -35) | obie listy: program bez kafelka, z widocznym, z ukrytym i tego kafelka; brak programu tego kafelka na liście | podpisy, działanie OK i fokus startowy jak w kryteriach; przy OK z `tileAppId` brak `addProgram` | reducer, L3 |
| E02-REQ-15 (UX-34) | OK na programie z kafelkiem, potem Wstecz | sekcja Kafelki, fokus na wierszu tego kafelka | reducer |
| E02-REQ-15, -16 | nieudany odczyt listy; nieznany `programKey` | pusta lista z wierszem o menu Start i `warn programListFailed`; `unknownProgram` | Orchestrator |
| E02-REQ-16 (`ImageRef`) | kafelki `native` z `apps.json` i z `ownApps` w jednym snapshocie; `website`; pozycja `programs` | `icons`; `images`; `null`; `images` | `ShellSnapshotContractTests`, Orchestrator |
| E02-REQ-16 (brak pliku) | własny program bez pliku w `data\images\`, także gdy plik o tej nazwie jest w `config\icons\` | `null` i `appIconMissing` | `AppIconsTests` |
| E02-REQ-16 (Shell) | oba hosty; `null`; obrazek bez hosta i z nieznanym hostem | dwa adresy; nazwa na kafelku albo `web_asset` na liście; komunikat odrzucony | `tileView.test.ts`, `Tile.test.tsx`, test wiersza listy, `bridge.test.ts` |
| E02-REQ-16 (L3) | zbudowany Shell z jego CSP; harness podaje plik testowy pod adresem `images`; nieudane żądanie, potem snapshot z tym samym obrazkiem | ikona na kafelku i na liście; widok bez pliku; jedno żądanie | `npm run test:edge` |
| E02-REQ-16 (źródło) | `ShellOrigin`, oba CSP i mapa hostów w Shell | te same dwa hosty | test źródła |
| E02-REQ-16 (pliki) | dwa odczyty tej samej listy; `removeTile` | brak nowych i usuniętych plików; plik ikony zostaje | test App na folderze tymczasowym |

Verify: Testy .NET bez `Desktop`, `npm test` i `npm run test:edge` przechodzą; plan podaje ścieżki zrzutów. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: prawdziwa lista z ikonami i, gdy autor używa Plexa, pisanie klawiaturą w jego polu (DW-248) w akceptacji epiki.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-wlasne-kafelki/epic-wlasne-kafelki.md, sekcja Requirements
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#dodawanie-kafelka
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#kafelki
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#voice-and-tone
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md#components
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-31 „Program Windows” i „Ikona programu”; AD-26 „Host obrazka”, „Bez sprzątania `data\images\`”, „Komunikat `programs`”, „Pola strony własnego kafelka”, „Nowy kafelek” i „Obrazki spoza `config\icons\`”; AD-16; AD-24)
- deferred work — _bmad-output/initiative-mediastation-mvp/deferred-work.md (DW-248)

## Notes

- Ikony idą przez `data\images\` i virtual host `images.mediastation.example` (AD-26); tego hosta jeszcze nie ma, więc buduje go ten bilet, razem z typem `ImageRef` i z plikiem testowym hosta `images` w harnessie L3.
- Przyjęte, bez pracy (2026-12-25, Initiative Lead): ten sam program wpisany ręcznie w `apps.json` daje dwa kafelki, a `tileAppId` nazywa tylko pierwszy.
- Decision (2026-12-25 (auto), Sofia): ostrzeżenie o administratorze (`E02-REQ-20`) przeszło do ticketu 10, bo reguły UX-32–UX-40 i AD-26 „Host obrazka” powiększyły ten bilet.
- DW-248: gdy w Plexie nie działa kasowanie, poprawka to `wScan` dla `VK_BACK` (opis wpisu). Bez dowodu z Plexa wpis zostaje `open`.
- Jedno sprawdzenie ponad kryteria (ryzyko high): test, że program z `args` i spacją w ścieżce startuje z tymi samymi argumentami, które dała lista.
