---
id: 21
type: bug
title: "Back pilota przy otwartej klawiaturze w Netflixie zamyka klawiaturę i cofa do MediaStation Home"
parent: epic-osk
covers: ["R6", "R4"]
after: [20]
assignee: ""
refined: true
hitl: false
risk: high
severity: P2
---

# Back pilota przy otwartej klawiaturze w Netflixie zamyka klawiaturę i cofa do MediaStation Home

## Description

Z pilota (G20S Pro) Back przy otwartej klawiaturze nad wyszukiwarką Netflixa zamknął klawiaturę i dodatkowo cofnął do MediaStation Home. Ma zamknąć samą klawiaturę, a Netflix zostaje na wierzchu z fokusem na wynikach (R6). Przy Back wstrzykniętym z klawiatury to działa; wada widziana raz.

## Reproduction

Odbiór UM760 runda 2, B11, 2026-11-15 10:55:08Z (HEAD 776bb05), ran on UM760 MEDIASTATION / F7BSI / EliteMini Series. Użytkownik: „Back nie tylko zamyka klawiaturę odpaloną na głównym ekranie netflixa (wyszukiwarka) - w dodatku cofa MediaStation”. Nie powtórzył w kolejnej próbie.

1. Netflix na ekranie głównym, OK na polu wyszukiwania otwiera klawiaturę.
2. Back na pilocie (nie wstrzyknięty).
3. Oczekiwane: `oskClosed` `reason=back`, Netflix na wierzchu. Zaobserwowane (log `mediastation-2026-11-15.jsonl`): `appStateChanged` netflix foreground→background `cause=Action`, `oskClosed` `reason=exit` (showId 6), `windowCommand` `ShowShell` `completed`, `foregroundChanged` `owner=shell`, w 19 ms. W `osk` wpis `action` nie powstaje (AD-13), więc log nie nazywa klawisza.

## Cause Hypothesis

Pewne: `reason=exit` i `ShowShell` to wyjście do shella (Home albo Back w `app` bez klawiatury), a nie zamknięcie klawiatury przez Back. Podejrzenia do sprawdzenia, nie rozstrzygnięte: (a) przycisk Back pilota wysyła kod mapowany na `home` (HID 0xAC) albo ma przytrzymanie przekraczające `longPressMs`; (b) jedno naciśnięcie daje dwie Action (Back zamyka klawiaturę, druga trafia już w `app` + `web` i wychodzi do shella), czego wstrzyknięcie z klawiatury nie odtwarza; (c) wyścig przy `source=remote` w `InputPolicy`. Wada mogła też być niepowtarzalna na urządzeniu, wtedy kryterium 3.

## Acceptance Criteria

1. **Back i Home z każdego źródła zamykają klawiaturę poprawnie**
   **Given** Given klawiatura otwarta nad polem aplikacji `web` (tryb `osk`)
   **When** When przychodzi Back z `source=remote` (każdy kod mapowany na `back`) albo z `keyboard`
   **Then** Then `oskClosed` ma `reason=back`, nie ma `ShowShell` ani `appStateChanged` Netflixa na `background`; Home daje `reason=exit` i shell (R6)
2. **Zamykająca Action jest widoczna w logu**
   **Given** Given zamknięcie klawiatury przez Back, Home, `Keyboard` albo „Gotowe”
   **When** When powstaje `oskClosed`
   **Then** Then niesie rodzaj Action (`back`, `home`, `keyboard`, `done`), nigdy znak; nie wraca wpis `action` w `osk`, a prywatność (R7, AD-13) nie jest naruszona
3. **Albo: bez zmiany zachowania, z dowodem**
   **Given** Given kryterium 1 na prawdziwych `InputHub` i `InputPolicy` z wejściem `remote`
   **When** When test z kryterium 1 przechodzi także na `7c4f632`
   **Then** Then ścieżka `remote` jest równa `keyboard`, a plan zapisuje dowód i hipotezę (a) (kod przycisku) do sprawdzenia w następnym odbiorze; kryteria 2 i 4 obowiązują dalej
4. **Testy pokrywają defekt albo jego brak**
   **Given** Given zestaw testów
   **When** When biegnie
   **Then** Then test na prawdziwych `InputHub` i `InputPolicy` (nie atrapach) pada na `7c4f632` i przechodzi po zmianie (albo kryterium 3), a każdy kod `back` i `home` z `input.json` ma wiersz w tabeli planu; pozostałe testy i obie kontrole Netflixa przechodzą

## Boundaries

- Must not change: Home zamyka klawiaturę i pokazuje ekran główny (R6, Done when 4).
- Must not change: w `osk` nie powstaje wpis `action` z klawiszem znaku (AD-13).
- Sposób (mapowanie kodu, kolejność dekodowania, reguła `source=remote`) wybiera budowa; zmiana, która odwraca regułę AD-8 o Back, idzie przez Winstona (AD-8, „Zmiana AD w budowie”).

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md, R6, R4
- deferred-work.md, DW-285
- tickets/epic-osk/epic-osk-um760-acceptance-2.md, B11
- architecture-mediastation/architecture-mediastation.md, AD-8 (Back, Home), AD-13
- ux-mediastation/EXPERIENCE.md, Interaction Primitives → OSK, tabela Back

## Notes

- Decision (2026-11-15 (auto), Sofia, ran on UM760 MEDIASTATION / F7BSI / EliteMini Series): pierwszy w torze remediacji odbioru 2 (21 → 22 → 23 → 24 → 25), bo nie czeka na żadną decyzję; `after` na 20, bo dotyka tych samych `InputPolicy` i `InputHub`.
- Decision (2026-11-15 (auto), Sofia): niezależny przegląd w osobnej sesji przed scaleniem (lekcja A6), bo to wpis `high` na wspólnym stanie wejścia.
- Note: kontrola pauzy nie biegnie (`web/page` bez zmian). Nowe DW z budowy idą od DW-290.
