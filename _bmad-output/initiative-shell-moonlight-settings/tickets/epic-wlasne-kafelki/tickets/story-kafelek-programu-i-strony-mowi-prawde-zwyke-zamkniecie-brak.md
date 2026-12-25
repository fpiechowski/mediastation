---
id: 5
type: story
title: "Kafelek programu i strony mówi prawdę: zwykłe zamknięcie, brak programu, brak Edge"
parent: epic-wlasne-kafelki
covers: [E02-REQ-18, E02-REQ-19, E02-REQ-21, E02-REQ-22]
invariants: [INV-5, INV-7, INV-8]
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
after: [4, '1.5']
refined: true
hitl: false
risk: medium
tracker_id: "MED-199"
remote: "nimbalyst://MED-199"
tracker_status: in-progress
---

# Kafelek programu i strony mówi prawdę: zwykłe zamknięcie, brak programu, brak Edge

## Description

Kafelki programów i stron pokazują, czego brakuje, a zwykłe zamknięcie programu nie jest awarią. Dotyczy to także wpisów z `apps.json`.

- **Stany:** `NotRunning` po kodzie 0, „Niedostępne” bez programu albo Edge.
- **Błędy:** DW-386 i DW-390.

## Requirements

- **E02-REQ-18 — Kod 0:** WHEN aplikacja `native`, która miała okno, skończy się kodem 0, MediaStation shall pokazać `NotRunning`.
- **E02-REQ-18 — Inny koniec:** IF proces skończy się innym kodem albo bez okna, THEN MediaStation shall zachować się jak dziś.
- **E02-REQ-19 — Brak programu:** IF plik `exe` kafelka nie istnieje, THEN MediaStation shall pokazać chip „Niedostępne” i linię „Nie ma tego programu” bez czekania na OK.
- **E02-REQ-19 — Brak Edge:** IF brakuje Microsoft Edge, THEN MediaStation shall pokazać na każdym kafelku `web` i `website` chip „Niedostępne” i linię „Zainstaluj Microsoft Edge”.
- **E02-REQ-19 — Kiedy sprawdza:** MediaStation shall sprawdzać to przy starcie, przy zmianie rejestru, po nieudanym starcie, przy pokazaniu ekranu głównego i co 30 s, gdy go widać.
- **E02-REQ-19 — OK:** WHEN użytkownik naciśnie OK na takim kafelku, MediaStation shall nic nie robić.
- **E02-REQ-19 — Powód:** Snapshot shall podawać powód `programMissing` albo `edgeMissing` kafelka w stanie `Unavailable`.
- **E02-REQ-19 — Typ bez hosta:** IF kafelek jest `Unavailable`, bo jego typ nie ma hosta, THEN Shell shall pokazać linię jak dziś.
- **E02-REQ-21 — Jeden wpis:** IF brakuje `exe` przy starcie aplikacji `native`, THEN MediaStation shall zapisać jeden wpis ostrzeżenia, bez stosu i bez kodu `Unexpected` (DW-386).
- **E02-REQ-21 — Ścieżka względna:** WHEN MediaStation przejmuje aplikację, której `exe` w konfiguracji jest względny, OK shall nie uruchomić drugiej instancji (DW-390).
- **E02-REQ-22 — Języki i ostrość:** Nowe teksty shall pochodzić ze słowników `pl` i `en`, a ekran shall być ostry przy skali 1, 1,5 i 3.

## Invariants & Boundaries

- Binding invariants: `INV-5`, `INV-7`, `INV-8` (reszta kontraktu MVP)
- Must not change: konfiguracja, która dziś przechodzi walidację, shall przechodzić ją dalej; stany Moonlighta.
- Poza biletem: chipy komputerów i gier (epic-hosty-moonlight); ostrzeżenie o administratorze (ticket 10).

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E02-REQ-18 | okno i kod 0; kod 1; kod 0 bez okna | `NotRunning`; jak dziś; jak dziś | NativeAppHost, Orchestrator |
| E02-REQ-19 | brak `exe`, potem plik wraca | chip, potem brak chipa bez restartu | Orchestrator ze sztucznym czasem |
| E02-REQ-19 | brak Edge | chip na Netflixie i stronie; OK nic nie robi | Orchestrator, reducer |
| E02-REQ-19 | powód `programMissing`, `edgeMissing` i brak powodu, w `pl` i `en` | trzy różne linie | `npm test`, L3 |
| E02-REQ-21 | brak `exe`, OK | jeden wpis ostrzeżenia | test logu |
| E02-REQ-21 | względny `exe`, działający proces, start, OK | powrót do procesu, jeden proces | NativeAppHost z zaślepką |

Verify: Testy .NET bez `Desktop`, `npm test` i `npm run test:edge` przechodzą. Testy DW-386 i DW-390 padają przed poprawką asercją, nie błędem kompilacji. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: akceptacja epiki.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-wlasne-kafelki/epic-wlasne-kafelki.md, sekcja Requirements
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-31 „Stan Niedostępne” i „Koniec programu”, AD-15)
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#state-patterns
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md#components
- deferred work — _bmad-output/initiative-mediastation-mvp/deferred-work.md (DW-386, DW-390)

## Notes

- Sposób naprawy DW-390 (rozwiązanie ścieżki przy adopcji albo przy wczytaniu) wybiera plan. Walidacja nie może zacząć odrzucać takiej konfiguracji.
- Gdy AD-31 i obecny kod różnią się dla `edgeMissing`, plan zapisuje to i idzie za AD-31.
