---
id: 2
type: story
title: "Użytkownik dodaje stronę WWW z adresem wpisanym z pilota"
parent: epic-wlasne-kafelki
covers: [E02-REQ-01, E02-REQ-02, E02-REQ-03, E02-REQ-10, E02-REQ-12, E02-REQ-22]
okrs: [OKR-1]
invariants: [INV-1, INV-2, INV-5]
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/mockups/key-text-entry.html
after: [1, 9, '1.7']
refined: true
hitl: false
risk: medium
tracker_id: "MED-196"
remote: "nimbalyst://MED-196"
tracker_status: in-progress
---

# Użytkownik dodaje stronę WWW z adresem wpisanym z pilota

## Description

Użytkownik z kanapy dodaje kafelek dowolnej strony. „Dodaj kafelek” to pierwszy wiersz sekcji Kafelki.

- **Formularz:** adres, nazwa, zakładka i zdanie o kursorze.
- **Później:** adres zmienia się na stronie kafelka.

## Requirements

- **E02-REQ-01 — Wejście:** MediaStation shall pokazywać „Dodaj kafelek” jako pierwszy wiersz sekcji Kafelki, z podstroną rodzaju i wierszem „Strona WWW”.
- **E02-REQ-01 — Formularz:** WHEN użytkownik wybierze „Strona WWW”, Shell shall pokazać formularz z otwartą klawiaturą w polu adresu.
- **E02-REQ-01 — Nazwa i zakładka:** Formularz shall pozwalać wpisać nazwę i wybrać zakładkę, domyślnie Video.
- **E02-REQ-02 — Pole tylko sprawdza:** WHEN przychodzi `commitText` adresu albo nazwy nowego kafelka, Core shall sprawdzić wartość i niczego nie zapisać.
- **E02-REQ-02 — Przyjęcie adresu:** WHEN adres jest poprawny, Core shall zwrócić w `textResult` przyjęty adres (`url`, z `https://`) i nazwę z adresu (`suggestedTitle`).
- **E02-REQ-02 — Po „Gotowe”:** WHEN klawiatura adresu zamknie się z `accepted`, Shell shall wpisać `url` w pole, zaproponować nazwę i postawić fokus na „Dodaj kafelek”.
- **E02-REQ-02 — Zły adres:** IF adres nie jest `http` ani `https`, ma login albo ma ponad 2048 znaków, THEN MediaStation shall zostawić tekst i klawiaturę i pokazać błąd adresu w miejscu nazwy pola.
- **E02-REQ-02 — Długość przy otwarciu:** WHEN Shell otwiera pole formularza, Shell shall podać w `openTextField` liczbę elementów tekstu (`length`), bez treści.
- **E02-REQ-02 — Nazwa nowego kafelka:** WHEN `openTextField` pola `tileTitle` nie ma `appId`, Core shall otworzyć klawiaturę i sprawdzić tylko limit 40 elementów tekstu.
- **E02-REQ-01 — Dodanie:** WHEN użytkownik naciśnie „Dodaj kafelek”, MediaStation shall zapisać wpis z identyfikatorem `site-<8 hex>` i otworzyć stronę nowego kafelka z linią „Zapisano”.
- **E02-REQ-01 — Pusta nazwa:** IF `addWebsite.title` jest pusty albo ma same spacje, THEN Core shall zapisać nazwę z adresu.
- **E02-REQ-01 — Nazwa z adresu:** Core shall tworzyć `suggestedTitle` i nazwę zamiast pustej jedną funkcją, która tnie ją do 40 elementów tekstu.
- **E02-REQ-01 — Rejestr na żywo:** WHEN wpis zostanie zapisany, Orchestrator shall wysłać `SetAppRegistry` hostom i CommandRouterowi przed pierwszą komendą do nowego `appId`.
- **E02-REQ-01 — Nieznana aplikacja:** IF komenda dotyczy `appId` spoza rejestru, THEN host shall odpowiedzieć `CommandFailed{ AppNotRegistered }`.
- **E02-REQ-03 — Rozpoznanie:** WHEN przyjęty adres pasuje do manifestu serwisu ze sterownikiem, Core shall dodać do `textResult` pole `knownService` z `appId` wbudowanego kafelka.
- **E02-REQ-03 — Serwis bez kafelka:** IF rejestr nie ma kafelka `web` tego serwisu, THEN Core shall pominąć `knownService`.
- **E02-REQ-03 — Dialog:** WHEN po „Gotowe” albo po „Dodaj kafelek” adres ma `knownService` bez zgody, Shell shall pokazać po `textClose` dialog z trzema odpowiedziami i fokusem na „Pokaż wbudowany kafelek”.
- **E02-REQ-03 — Wbudowany:** WHEN użytkownik wybierze „Pokaż wbudowany kafelek”, MediaStation shall ustawić ten kafelek jako widoczny i otworzyć jego stronę.
- **E02-REQ-03 — Powrót z wbudowanego:** WHEN użytkownik naciśnie Wstecz na stronie kafelka, którą otworzyło „Pokaż wbudowany kafelek”, Shell shall wrócić do sekcji Kafelki z fokusem na wierszu tego kafelka (UX-39).
- **E02-REQ-03 — Mimo to:** WHEN użytkownik wybierze „Dodaj stronę mimo to”, Shell shall wrócić do formularza z nazwą z adresu i z fokusem na „Dodaj kafelek”.
- **E02-REQ-03 — Zgoda:** Shell shall pamiętać „mimo to” dla serwisu, a nie dla adresu, do zamknięcia formularza.
- **E02-REQ-03 — Anuluj:** WHEN użytkownik wybierze „Anuluj” albo naciśnie Wstecz w dialogu, Shell shall zostawić adres w polu, niczego nie zapisać i postawić fokus na „Adres strony”.
- **E02-REQ-03 — Bez blokady:** Core shall przyjąć `addWebsite` z adresem znanego serwisu.
- **E02-REQ-12 — Adres w ustawieniach:** Komunikat `settings` shall podawać adres kafelka strony, który pokazuje wiersz „Adres strony”.
- **E02-REQ-12 — Adres istniejącej strony:** WHEN `commitText` dotyczy adresu z `appId`, Core shall tylko sprawdzić adres.
- **E02-REQ-12 — Zapis adresu:** WHEN ta klawiatura zamknie się z `accepted`, Shell shall wysłać `setWebsiteUrl` z `url` z `textResult`, bez dialogu znanego serwisu i bez zmiany nazwy.
- **E02-REQ-12 — Nowy adres:** WHEN zapis się uda, MediaStation shall użyć nowego adresu od następnego otwarcia.
- **E02-REQ-12 — Nieudany zapis:** IF zapis adresu się nie uda, THEN Shell shall pokazać poprzedni adres i „Nie udało się zapisać. Spróbuj jeszcze raz.”
- **E02-REQ-10 — Prywatność:** MediaStation shall nie zapisywać w logu adresu ani nazwy z pól i komunikatów `commitText`, `textResult`, `addWebsite`, `setWebsiteUrl` i `settings`.
- **E02-REQ-22 — Języki i ostrość:** Nowe teksty shall pochodzić ze słowników `pl` i `en`, a ekrany shall być ostre przy skali 1, 1,5 i 3.
- **E02-REQ-01 — Rząd adresu:** WHERE pole to adres strony, klawiatura shall mieć rząd `.` `/` `-` `:` `?` `=` `&` z `.pl` i `.com` po polsku oraz `.com` i `.net` po angielsku.
- **E02-REQ-01 — Zdanie o kursorze:** Shell shall pokazywać pod formularzem zdanie, że strona wymaga kursora, przed dodaniem kafelka.
- **E02-REQ-01 — Powrót:** WHEN użytkownik naciśnie Wstecz na stronie nowego kafelka, Shell shall wrócić do sekcji Kafelki z fokusem na wierszu tego kafelka.

## Invariants & Boundaries

- Binding invariants: `INV-1` (działa od razu), `INV-2` (te same panele w kreatorze), `INV-5` (nowy kafelek na końcu zakładki)
- Must not change: pola imienia i nazwy z epic-ustawienia-w-aplikacji; kolejność starych kafelków.
- Poza biletem: wiersz „Program Windows” (ticket 6), „Gra z Moonlight” (epic-hosty-moonlight), zmiana zakładki i usunięcie (ticket 4).

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E02-REQ-02 | `przyklad.pl`; `http://a.pl`; przyjęty `url` sprawdzony drugi raz, także przy limicie | `https://przyklad.pl`; bez zmian; bez zmian | Core |
| E02-REQ-02 | `przyklad pl`, `ftp://a`, `https://u:p@a.pl` | błąd adresu, tekst zostaje, bez `url` | Core, L3 |
| E02-REQ-02 | pole nazwy bez `appId`: 40 i 41 elementów; nieznany `appId` | `accepted` bez zapisu; `textTooLong`; pominięte | Orchestrator |
| E02-REQ-02 | `length` z formularza; brak pola; pole `userName` | `OskTarget.length` z formularza; 0; wartość z Core | Orchestrator, reducer |
| E02-REQ-01 | formularz z zakładką Audio i Home przed „Dodaj kafelek” | brak wpisu | reducer |
| E02-REQ-01 | „Dodaj kafelek” | wpis na końcu Video, `SetAppRegistry`, potem snapshot bez restartu; komenda startu zna wpis | Orchestrator, host |
| E02-REQ-01 | `title` pusty, same spacje, długi host | nazwa z adresu, najwyżej 40 elementów; taka sama jak `suggestedTitle` | Core, Orchestrator |
| E02-REQ-03 | adres Netflixa; zwykły adres; zły adres | `knownService` i `suggestedTitle`; bez `knownService`; bez obu | Core |
| E02-REQ-03 | trzy odpowiedzi; „Dodaj kafelek” po „Anuluj” i po „mimo to”; inny adres tego serwisu; inny znany serwis; nowy formularz | zgodnie z kryteriami: dialog, bez dialogu, bez dialogu, dialog, dialog | reducer, L3 |
| E02-REQ-12 | poprawny i zły adres z `appId`; `setWebsiteUrl`; adres Netflixa | `accepted` bez zapisu; klawiatura zostaje; jeden zapis i jeden `settingResult`; bez dialogu | Orchestrator, reducer |
| E02-REQ-03 | adres Netflixa, a `apps.json` bez kafelka Netflixa | bez `knownService`, bez dialogu | Core |
| E02-REQ-03 | „Pokaż wbudowany kafelek”, potem Wstecz | sekcja Kafelki, fokus na wierszu wbudowanego kafelka (UX-39) | reducer, L3 |
| E02-REQ-12 | strona kafelka strony | wiersz „Adres strony” z adresem z `settings` | Core, reducer |
| E02-REQ-12 | nowy adres przy działającej stronie; nieudany zapis | nowy adres od następnego otwarcia; poprzedni adres i błąd | Orchestrator, reducer |
| E02-REQ-22 | formularz i dialog w `pl` i `en` | zrzuty w trzech skalach | `npm run test:edge` |
| E02-REQ-01 | rząd adresu w `pl` i `en` | wszystkie klawisze rzędu; obraz panelu | test WPF na STA, bez pokazanego okna |
| E02-REQ-01 | formularz; Wstecz po dodaniu | zdanie o kursorze; fokus na nowym wierszu | L3, reducer |
| E02-REQ-10 | „Gotowe”, `addWebsite`, `setWebsiteUrl`, `settings` | log bez adresu i nazwy; test refleksji ma wyjątki dla tych pól | test logu |

Verify: Testy .NET bez `Desktop`, `npm test` i `npm run test:edge` przechodzą; plan podaje ścieżki zrzutów. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: pisanie adresu pilotem w akceptacji epiki.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-wlasne-kafelki/epic-wlasne-kafelki.md, sekcja Requirements
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#dodawanie-kafelka
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#wpisywanie-tekstu
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#voice-and-tone
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md#components
- mockup — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/mockups/key-text-entry.html
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-25 rejestr aplikacji; AD-26 `addWebsite`, `setWebsiteUrl`, `textResult`; AD-27 „Adres istniejącej strony” i „Formularz nowego kafelka”; AD-31 „Adres serwisu ze sterownikiem”)

## Notes

- „Zapisany formularz” nie istnieje: Home albo Wstecz z formularza go porzuca (EXPERIENCE, „Ustawienia”).
- Listy „Dodaj kafelek” nie ma w makiecie; obowiązują komponenty `setting-row`.
- Decision (2026-12-25 (auto), Initiative Lead): Core tnie nazwę z adresu do 40 elementów tekstu, jedną funkcją dla `suggestedTitle` i dla pustej nazwy.
- Assumption: nazwa z adresu to nazwa hosta, jak w makiecie (`przyklad.pl`). Shell wpisuje ją w pole nazwy tylko wtedy, gdy użytkownik nie wpisał własnej.
- Jedno sprawdzenie ponad kryteria: test, że po dodaniu strony komendy do Netflixa są takie same jak przed dodaniem (rejestr na żywo).
- Bilet jest duży. Gdy plan go nie zmieści, odcina zmianę adresu istniejącej strony (`E02-REQ-12`) do nowego biletu i zgłasza to Epic Leadowi.
