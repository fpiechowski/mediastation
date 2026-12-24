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
after: [1, '1.7']
refined: true
hitl: false
risk: medium
tracker_id: "MED-196"
remote: "nimbalyst://MED-196"
tracker_status: backlog
---

# Użytkownik dodaje stronę WWW z adresem wpisanym z pilota

## Description

Użytkownik z kanapy dodaje kafelek dowolnej strony. „Dodaj kafelek” to pierwszy wiersz sekcji Kafelki.

- **Formularz:** adres, nazwa, zakładka i zdanie o kursorze.
- **Później:** adres zmienia się na stronie kafelka.

## Requirements

- **E02-REQ-01 — Wejście:** MediaStation shall pokazywać „Dodaj kafelek” jako pierwszy wiersz sekcji Kafelki, z podstroną rodzaju i wierszem „Strona WWW”.
- **E02-REQ-01 — Formularz:** WHEN użytkownik wybierze „Strona WWW”, Shell shall pokazać formularz z otwartą klawiaturą w polu adresu.
- **E02-REQ-02 — Przyjęcie adresu:** WHEN użytkownik naciśnie „Gotowe” przy poprawnym adresie, MediaStation shall dopisać brakujące `https://`, zaproponować nazwę z adresu i postawić fokus na „Dodaj kafelek”.
- **E02-REQ-02 — Zły adres:** IF adres nie jest `http` ani `https`, ma login albo ma ponad 2048 znaków, THEN MediaStation shall zostawić tekst i klawiaturę i pokazać błąd adresu w miejscu nazwy pola.
- **E02-REQ-01 — Dodanie:** WHEN użytkownik naciśnie „Dodaj kafelek”, MediaStation shall zapisać wpis z identyfikatorem `site-<8 hex>` i otworzyć stronę nowego kafelka z linią „Zapisano”.
- **E02-REQ-03 — Znany serwis:** IF adres pasuje do manifestu serwisu ze sterownikiem, THEN MediaStation shall pokazać dialog z fokusem na „Pokaż wbudowany kafelek” i drugą odpowiedzią „Dodaj stronę mimo to”.
- **E02-REQ-12 — Zmiana adresu:** WHEN użytkownik zmieni „Adres strony”, MediaStation shall użyć nowego adresu od następnego otwarcia.
- **E02-REQ-10 — Prywatność:** MediaStation shall nie zapisywać w logu wartości pola adresu.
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
| E02-REQ-02 | `przyklad.pl`; `http://a.pl` | `https://przyklad.pl`; bez zmian | Core |
| E02-REQ-02 | `przyklad pl`, `ftp://a`, `https://u:p@a.pl` | błąd adresu, tekst zostaje | Core, L3 |
| E02-REQ-01 | formularz z zakładką Audio i Home przed „Dodaj kafelek” | brak wpisu | reducer |
| E02-REQ-01 | „Dodaj kafelek” | wpis na końcu Video, snapshot bez restartu | Orchestrator |
| E02-REQ-03 | adres Netflixa | dialog; obie odpowiedzi robią swoje | Core, reducer |
| E02-REQ-22 | formularz w `pl` i `en` | zrzuty w trzech skalach | `npm run test:edge` |
| E02-REQ-01 | rząd adresu w `pl` i `en` | wszystkie klawisze rzędu; obraz panelu | test WPF na STA, bez pokazanego okna |
| E02-REQ-01 | formularz; Wstecz po dodaniu | zdanie o kursorze; fokus na nowym wierszu | L3, reducer |
| E02-REQ-12 | nowy „Adres strony” przy działającej stronie | nowy adres od następnego otwarcia | Orchestrator |
| E02-REQ-10 | „Gotowe” z adresem | log bez wartości pola | test logu |

Verify: Testy .NET bez `Desktop`, `npm test` i `npm run test:edge` przechodzą; plan podaje ścieżki zrzutów. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: pisanie adresu pilotem w akceptacji epiki.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-wlasne-kafelki/epic-wlasne-kafelki.md, sekcja Requirements
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#dodawanie-kafelka
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#wpisywanie-tekstu
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#voice-and-tone
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md#components
- mockup — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/mockups/key-text-entry.html
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-26 `addWebsite`, `setWebsiteUrl`, `textResult`; AD-27; AD-31 „Adres serwisu ze sterownikiem”)

## Notes

- „Zapisany formularz” nie istnieje: Home albo Wstecz z formularza go porzuca (EXPERIENCE, „Ustawienia”).
- Listy „Dodaj kafelek” nie ma w makiecie; obowiązują komponenty `setting-row`.
