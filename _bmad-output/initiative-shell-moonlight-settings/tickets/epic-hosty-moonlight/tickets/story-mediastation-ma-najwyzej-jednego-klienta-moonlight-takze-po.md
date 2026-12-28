---
id: 12
type: story
title: "MediaStation ma najwyżej jednego klienta Moonlight, także po restarcie"
parent: epic-hosty-moonlight
covers: [E03-REQ-15]
okrs: [OKR-2]
invariants: [INV-4, INV-5, INV-8]
after: [6]
hitl: false
risk: high
refined: true
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
tracker_id: "MED-223"
remote: "nimbalyst://MED-223"
tracker_status: in-progress
---

# MediaStation ma najwyżej jednego klienta Moonlight, także po restarcie

## Description

Gra, kafelek programu z `Moonlight.exe` i klient sprzed restartu nie działają obok siebie.

- **Jeden klient:** nowy start czeka na koniec poprzedniego klienta.
- **Po restarcie:** MediaStation przejmuje swojego klienta jako sesję (DW-308).

## Requirements

- **E03-REQ-15 — Jeden klient:** WHEN użytkownik uruchamia cokolwiek z Moonlight, także kafelek programu z `Moonlight.exe`, MediaStation shall najpierw zamknąć poprzedniego klienta bez `quit` i czekać na jego koniec.
- **E03-REQ-15 — Kafelek programu:** MediaStation shall uznawać za klienta Moonlight każdy wpis `moonlight` i każdy wpis `native` (własny i z `apps.json`), którego `exe` to pełna ścieżka programu Moonlight, bez różnicy wielkości liter i bez względu na argumenty.
- **E03-REQ-15 — Kto zamyka:** WHEN inny wpis ma klienta, Orchestrator shall wysłać do niego `StopApp`, a `StartApp` nowego wpisu dopiero po jego `ProcessExited`, w obie strony: od kafelka programu do gry, kafelka całej aplikacji, „Otwórz Moonlight” i dawnego wpisu oraz odwrotnie.
- **E03-REQ-15 — Gra po kafelku:** WHEN użytkownik uruchamia grę, a klienta ma kafelek programu, Orchestrator shall najpierw rozstrzygnąć tabelę „Przed startem” i zamknąć kafelek tylko przy wyniku `stream`; przy `conflict`, komputerze wyłączonym albo bez pary kafelek shall działać dalej.
- **E03-REQ-15 — Nieudane zamknięcie:** IF zamknięcie klienta innego wpisu przekroczy termin `Stopping`, THEN MediaStation shall nie uruchamiać nowego klienta i dać poprzedniemu wpisowi `Failed`.
- **E03-REQ-15 — Home w czasie czekania:** WHEN użytkownik naciśnie Home przed `ProcessExited` klienta innego wpisu, Orchestrator shall anulować start.
- **E03-REQ-15 — Po restarcie (DW-308):** WHEN MediaStation startuje, a działa klient z linią `stream <uuid> <gra>`, MediaStation shall przejąć go jako sesję i nie uruchomić drugiego.
- **E03-REQ-15 — Obcy klient (DW-308):** IF po zamknięciu klientów znanych wpisów działa klient bez znanej linii albo bez okna strumienia, THEN następny start przez MoonlightHost shall go zamknąć; MoonlightHost shall szukać takiego klienta dopiero przy `StartApp`.
- **E03-REQ-15 — Dawny wpis:** Wpis `apps.json` z `host` i `app` shall działać i kończyć grę przy zamknięciu jak dziś.

## Invariants & Boundaries

- Binding invariants: `INV-4`, `INV-5`, `INV-8`
- Klucz klienta, adresy i nazwy komputerów nie trafiają do logu ani do fixture'ów w repo (`E03-REQ-05`).
- Must not change: pliki techniczne `apps.json`, `input.json`, `settings.json`; MediaStation niczego nie zapisuje w danych Moonlight.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E03-REQ-15 | drugi start; adopcja; klient obcy | jeden klient | host z zastępczym exe |
| E03-REQ-15 | kafelek programu z `Moonlight.exe` i gra, kafelek całej aplikacji, dawny wpis, w obie strony; `conflict`; termin `Stopping`; inna wielkość liter, argumenty, inny plik | `StartApp` dopiero po `ProcessExited`, bez `quit`; przy `conflict` bez `StopApp`; po terminie bez `StartApp`; inny plik nie jest klientem | Orchestrator z fałszywymi portami |

Verify: Testy .NET bez `Desktop`, `npm test` i `npm run test:edge` przechodzą. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: restart MediaStation w trakcie gry i kafelek programu Moonlight.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/epic-hosty-moonlight.md, sekcja Requirements
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-30, AD-10)
- deferred work — _bmad-output/initiative-mediastation-mvp/deferred-work.md (DW-308)

## Notes

- Program Moonlight dla reguły jednego klienta to ta sama ścieżka, którą App daje MoonlightHost i regule adopcji `native` (AD-10): z `settings.json` albo z folderu domyślnego, a od biletu 3.8 z „Rozpoznanie Moonlight” (AD-29).
- Po restarcie kafelek programu nie odzyskuje klienta, bo host `native` go nie przejmuje (AD-10). Ryzyko przyjęte w AD-30: inny plik albo sama nazwa pliku w `apps.json` nie jest rozpoznana, a klienta uruchomionego poza MediaStation zamyka dopiero start przez MoonlightHost.
- Jedno sprawdzenie ponad kryteria (ryzyko high): test, że zamknięcie poprzedniego klienta w żadnej drodze nie wysyła `quit`.
- AD, które bilet buduje: dopisz `[zbudowane, ticket <ref>, <data> (auto)]` przy zbudowanym punkcie reguły.
