---
id: 6
type: story
title: "Użytkownik dodaje program Windows z listy i uruchamia go kafelkiem"
parent: epic-wlasne-kafelki
covers: [E02-REQ-12, E02-REQ-15, E02-REQ-16, E02-REQ-20, E02-REQ-22]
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
tracker_status: backlog
---

# Użytkownik dodaje program Windows z listy i uruchamia go kafelkiem

## Description

Użytkownik dodaje program Windows bez znajomości ścieżki: wybiera go z listy w „Dodaj kafelek”.

- **Lista:** tylko programy z `exe`; programy ze Sklepu to ticket 7.
- **Administrator:** ostrzeżenie nad listą i na stronie kafelka.

## Requirements

- **E02-REQ-15 — Lista:** WHEN użytkownik otworzy „Program Windows”, MediaStation shall odczytać `shell:AppsFolder` w tle i pokazać programy z `exe` alfabetycznie, z ikonami.
- **E02-REQ-15 — Czekanie:** WHILE lista się wczytuje, Shell shall pokazywać „Szukam programów…”, a Wstecz shall działać od razu.
- **E02-REQ-15 — Litery:** WHEN użytkownik naciśnie Prawo albo Lewo na liście, Shell shall przejść do następnej albo poprzedniej litery.
- **E02-REQ-15 — Ma już kafelek:** WHEN użytkownik wybierze program z podpisem „Jest już na ekranie głównym”, MediaStation shall otworzyć stronę tego kafelka.
- **E02-REQ-15 — Brak na liście:** Ostatni wiersz listy shall mówić, żeby dodać program do menu Start.
- **E02-REQ-16 — Dodanie:** WHEN użytkownik wybierze program, MediaStation shall dodać kafelek `program-<8 hex>` na końcu Video i otworzyć jego stronę z linią „Zapisano”.
- **E02-REQ-16 — Wpis z wyborów:** WHEN `ownApps` ma wpis `native` z `program.exe`, MediaStation shall dodać go do rejestru przy starcie i po zmianie, przez `SetAppRegistry`.
- **E02-REQ-16 — Uruchomienie:** WHEN użytkownik otworzy ten kafelek, MediaStation shall uruchomić program z `exe` i `args`.
- **E02-REQ-12 — Program w ustawieniach:** Komunikat `settings` shall podawać nazwę programu własnego kafelka dla wiersza „Program”, bez ścieżki.
- **E02-REQ-16 — Obrazki:** Shell shall czytać ikony programów z `data\images\` przez virtual host `images.mediastation.example` z `DenyCors`, dopuszczony w CSP tylko w `img-src`.
- **E02-REQ-12 — Zmiana programu:** WHEN użytkownik wybierze inny program w wierszu „Program”, MediaStation shall użyć go od następnego otwarcia.
- **E02-REQ-20 — Nad listą:** Shell shall zawsze pokazywać zdanie o programie administratora nad listą, poza przewijaną częścią.
- **E02-REQ-20 — Odczyt:** WHEN program ma okno po uruchomieniu albo adopcji, NativeAppHost shall podać `elevated` z tokenu procesu; odmowa dostępu shall znaczyć `true`, a inny błąd shall nic nie zmieniać.
- **E02-REQ-20 — Pamięć:** WHILE `tiles.<appId>.elevated` jest `true`, strona kafelka `native` shall pokazywać ostrzeżenie, także po restarcie.
- **E02-REQ-20 — Koniec ostrzeżenia:** WHEN program uruchomi się bez praw, użytkownik zmieni program albo usunie kafelek, MediaStation shall usunąć `elevated`.
- **E02-REQ-22 — Języki i ostrość:** Nowe teksty shall pochodzić ze słowników `pl` i `en`, a ekrany i ikony shall być ostre przy skali 1, 1,5 i 3.
- **E02-REQ-16 — Ikona na kafelku:** Kafelek własnego programu shall pokazywać ikonę programu z `data\images\`, a bez ikony nazwę.
- **E02-REQ-16 — Powrót:** WHEN użytkownik naciśnie Wstecz na stronie nowego kafelka, Shell shall wrócić do sekcji Kafelki z fokusem na wierszu tego kafelka.
- **E02-REQ-20 — Kolejne okno:** NativeAppHost shall zmieniać `elevated` w jednym uruchomieniu tylko z `false` na `true`.
- **E02-REQ-20 — Stare okno:** WHILE działa okno programu sprzed zmiany programu, MediaStation shall nie ustawiać z niego `elevated`.
- **E02-REQ-20 — Log:** WHEN `elevated` jest `true`, MediaStation shall zapisać `warn programElevated`.

## Invariants & Boundaries

- Binding invariants: `INV-1`, `INV-2`, `INV-5`, `INV-8`
- Must not change: wpisy `native` z `apps.json`; Shell nigdy nie wysyła ścieżki (`programKey`).
- Program, który bez praw administratora nie rusza, kończy się stanem `Failed` jak dziś, bez osobnego tekstu.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E02-REQ-15 | zapisane dane listy z odinstalatorem i adresem | tylko programy, alfabetycznie | Core/App na zapisanych danych |
| E02-REQ-16 | wybór programu | wpis, snapshot bez restartu, komenda startu z `exe` | Orchestrator, host |
| E02-REQ-16 | start z wpisem `native` w `ownApps`; wpis bez `program` | kafelek; wpis pominięty z `preferenceIgnored` | Core |
| E02-REQ-12, -13 | zmiana programu i usunięcie własnego programu | nowy program od następnego startu; kafelek znika | Orchestrator |
| E02-REQ-20 | token: `true`, odmowa, inny błąd; potem restart | ostrzeżenie, ostrzeżenie, bez zmiany; wartość zostaje | host ze szwem, Orchestrator |
| E02-REQ-22 | lista i strona kafelka w `pl` i `en` | zrzuty w trzech skalach, ikony 2× | `npm run test:edge` |
| E02-REQ-15 | wczytywanie i Wstecz; Prawo i Lewo; program z kafelkiem; koniec listy | „Szukam programów…” i wyjście; skok po literach; strona kafelka; zdanie o menu Start | reducer, L3 |
| E02-REQ-16 | program z ikoną i bez; Wstecz po dodaniu | ikona albo nazwa; fokus na nowym wierszu | reducer, L3 |
| E02-REQ-20 | drugie okno `false` potem `true` i odwrotnie; stare okno po `setProgram` | `true` zostaje; brak ostrzeżenia; wpis `warn programElevated` | host ze szwem, Orchestrator, test logu |

Verify: Testy .NET bez `Desktop`, `npm test` i `npm run test:edge` przechodzą; plan podaje ścieżki zrzutów. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: prawdziwa lista, program administratora i, gdy autor używa Plexa, pisanie klawiaturą w jego polu (DW-248) w akceptacji epiki.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-wlasne-kafelki/epic-wlasne-kafelki.md, sekcja Requirements
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#dodawanie-kafelka
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#kafelki
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#voice-and-tone
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md#components
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-31 „Program Windows”, AD-26 „Program administratora (UX-22)” i „Obrazki”, AD-15, AD-24)
- deferred work — _bmad-output/initiative-mediastation-mvp/deferred-work.md (DW-248)

## Notes

- Ikony idą przez `data\images\` i virtual host `images.mediastation.example` (AD-26); tego hosta jeszcze nie ma, więc buduje go ten bilet.
- DW-248: gdy w Plexie nie działa kasowanie, poprawka to `wScan` dla `VK_BACK` (opis wpisu). Bez dowodu z Plexa wpis zostaje `open`.
- Jedno sprawdzenie ponad kryteria (ryzyko high): test, że program z `args` i spacją w ścieżce startuje z tymi samymi argumentami, które dała lista.
- Bilet jest duży. Gdy plan go nie zmieści, odcina ostrzeżenie o administratorze (`E02-REQ-20`) do nowego biletu i zgłasza to Epic Leadowi.
