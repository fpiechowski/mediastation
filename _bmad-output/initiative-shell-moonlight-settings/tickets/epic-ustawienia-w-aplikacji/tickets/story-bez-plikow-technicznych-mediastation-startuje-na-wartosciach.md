---
id: 4
type: story
title: "Bez plików technicznych MediaStation startuje na wartościach wbudowanych"
parent: epic-ustawienia-w-aplikacji
covers: [E01-REQ-05, E01-REQ-15]
invariants: [INV-5, INV-7, INV-8]
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
after: [1]
refined: true
hitl: false
risk: medium
tracker_id: "MED-190"
remote: "nimbalyst://MED-190"
tracker_status: in-progress
---

# Bez plików technicznych MediaStation startuje na wartościach wbudowanych

## Description

Brak pliku technicznego przestaje być błędem, więc pusta instalacja ma działający ekran główny i sterowanie.

- **Wartości wbudowane:** rekordy w Core dla rejestru i ustawień.
- **Mapa bazowa:** klawiatura, klawisze przeglądarki i pad działają zawsze, pod `input.json`.

## Requirements

- **E01-REQ-05 — Brak pliku:** IF brakuje pliku technicznego, THEN MediaStation shall przyjąć wartość wbudowaną i zapisać w logu `configFileDefaulted` z nazwą pliku.
- **E01-REQ-05 — Wbudowany rejestr:** WHEN brakuje `apps.json`, MediaStation shall pokazać kafelek Netflix i kafelek całej aplikacji Moonlight.
- **E01-REQ-05 — Ta sama walidacja:** Wartości wbudowane shall przechodzić walidację odpowiednich plików.
- **E01-REQ-05 — Zły plik:** IF plik techniczny istnieje i jest niepoprawny, THEN MediaStation shall pokazać błąd konfiguracji jak dziś.
- **E01-REQ-15 — Mapa bazowa:** MediaStation shall zawsze mapować strzałki, Enter, Esc, Home, F2, `0xA6` (Wstecz), `0xAC` (Home) i dzisiejszą mapę pada.
- **E01-REQ-15 — input.json:** WHERE `input.json` przypisuje klawisz z mapy bazowej inaczej, MediaStation shall przyjąć `input.json`.
- **E01-REQ-15 — Ekran błędu:** WHILE widać ekran błędu konfiguracji, MediaStation shall obsługiwać Actions z mapy bazowej.

## Invariants & Boundaries

- Binding invariants: `INV-5` (domownicy), `INV-7` (wartości techniczne), `INV-8` (reszta kontraktu MVP)
- Must not change: zachowanie domu z trzema plikami technicznymi; `--calibrate-input`.
- Poza biletem: nauczone przyciski i nauka pilota (epic-pilot-wersja-i-naprawa); przyciski ekranu błędu.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E01-REQ-05 | pusty `config\` | ekran główny z dwoma kafelkami, trzy wpisy `configFileDefaulted` | L1 |
| E01-REQ-05 | `apps.json` = `{` | błąd konfiguracji | L1 |
| E01-REQ-15 | brak `input.json`; klawisze mapy bazowej | Actions jak z przykładowym `input.json` | L0 polityki wejścia |
| E01-REQ-15 | obecny `input.json` autora (przykład z repo) | te same Actions jak przed zmianą | L0 |

Verify: `dotnet test --filter "Category!=Desktop"` przechodzi; test porównuje mapę skuteczną przed zmianą i po niej dla przykładowego `input.json`. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: fizyczny pilot w akceptacji epiki.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-ustawienia-w-aplikacji/epic-ustawienia-w-aplikacji.md, sekcja Requirements
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-24 „Brak pliku technicznego”, AD-28 „Trzy warstwy mapy”, AD-25 „Wpisy wewnętrzne”, AD-8, AD-11)

## Notes

- Decision (2026-12-24 (auto), Sofia): bilet znaczy zbudowane punkty AD-24 i AD-28 (tylko mapa bazowa) i poprawia „Zmianę” w AD-8 (mapa klawiatury) i AD-11. Ukryty `moonlight-app` przy istniejącym `apps.json` buduje epic-hosty-moonlight.
