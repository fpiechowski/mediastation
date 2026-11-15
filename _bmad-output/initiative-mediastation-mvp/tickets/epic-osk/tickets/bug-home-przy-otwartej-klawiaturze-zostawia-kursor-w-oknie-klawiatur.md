---
id: 24
type: bug
title: "Home przy otwartej klawiaturze zostawia kursor w oknie klawiatury, choć Gotowe i Back go odsuwają"
parent: epic-osk
covers: ["R14", "R6"]
after: [23]
assignee: ""
refined: true
hitl: false
risk: low
severity: P3
---

# Home przy otwartej klawiaturze zostawia kursor w oknie klawiatury, choć Gotowe i Back go odsuwają

## Description

Po Home przy otwartej klawiaturze kursor zostaje w oknie klawiatury, a po „Gotowe” i Back jest odsuwany. Wszystkie zamknięcia mają traktować kursor tą samą regułą (wpis 23); dziś Home jest wyjątkiem.

## Reproduction

Odbiór UM760 runda 2, B32, 2026-11-15 (HEAD 776bb05), ran on UM760 MEDIASTATION / F7BSI / EliteMini Series.

1. Trzy razy: OK na kafelku Netflix, klawiatura otwarta, Home wstrzyknięty.
2. Po trzecim Home pomiar `osk-clip.ps1 -Expect parked` po 1, 3 i 5 s.
3. Oczekiwane (wg 8.15): kursor ≤ 8 px od lewego górnego rogu. Zaobserwowane: kursor 3372,1611 w oknie klawiatury (224,1388–3616,2052), clip zwolniony (0,0,3840,2160); to samo w dwóch przebiegach. Log: `oskClosed` `reason=exit` x3, `ShowShell` `completed` x3, `foregroundChanged` `owner=shell` x6, `appLaunch` 0, `oskWindowActivated` 0. Po „Gotowe” i Back kursor był w (2,2).

## Cause Hypothesis

Zamknięcie `reason=exit` przechodzi przez ścieżkę wyjścia (zmiana trybu na `shell`), na której synchronizacja po zamknięciu (`_parkedAt`, odsunięcie poza hookiem) nie biegnie albo biegnie po zwolnieniu clipu, więc nic nie przesuwa kursora. Nie rozstrzygnięte.

## Acceptance Criteria

1. **Home podlega tej samej regule co pozostałe zamknięcia**
   **Given** Given klawiatura otwarta nad Netflixem, kursor w oknie
   **When** When Home zamyka ją (`reason=exit`)
   **Then** Then położenie kursora po Home jest takie samo, jak po „Gotowe”, Back i Keyboard według reguły z wpisu 23 (odsunięcie w róg, jeśli zostaje, albo brak ruchu)
2. **Testy pokrywają defekt**
   **Given** Given `dotnet test` i `tools/check-osk-netflix.ps1`
   **When** When biegną
   **Then** Then test na prawdziwych `PointerInput` i `ClipCursorGate` pada na HEAD sprzed wpisu i przechodzi po zmianie, a krok 6 kontroli sprawdza kursor po Home tak samo jak po Gotowe i Back
3. **Albo: bez zmiany, z dowodem**
   **Given** Given wpis 23 usunął odsuwanie kursora
   **When** When po Home, Gotowe, Back i Keyboard kursor jest nieruszony
   **Then** Then plan zapisuje dowód i wpis kończy się bez zmiany kodu (zastępuje 1 i 2)

## Boundaries

- Must not change: Home zamyka klawiaturę i pokazuje ekran główny (R6); `oskWindowActivated` 0; ruch kursora nigdy w callbacku hooka.
- Reguła kursora jest ta z wpisu 23; nie wymyślaj własnej.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md, R14, R6
- deferred-work.md, DW-289, DW-263, DW-287
- tickets/epic-osk/epic-osk-um760-acceptance-2.md, B32, B17, B20
- architecture-mediastation/architecture-mediastation.md, AD-8 (odsunięcie po zamknięciu)
- tickets/epic-osk/tickets/story-pole-z-fokusem-po-home-powrocie-i-alt-tab-znowu-otwiera-osk.md (8.9)

## Notes

- Decision (2026-11-15 (auto), Sofia, ran on UM760 MEDIASTATION / F7BSI / EliteMini Series): osobny wpis po 23, nie scalony z DW-287, bo wynik 23 rozstrzyga, czy ten wpis jest budowany (kryterium 3 „bez zmiany”).
- Note: nowe DW z budowy idą od DW-290.
