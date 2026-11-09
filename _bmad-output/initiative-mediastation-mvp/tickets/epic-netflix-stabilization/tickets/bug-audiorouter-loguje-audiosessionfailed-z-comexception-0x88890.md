---
id: 6
type: bug
title: "AudioRouter loguje `audioSessionFailed` z COMException 0x88890004 w zwykły wieczór"
parent: epic-netflix-stabilization
covers: [R4]
after: [epic-netflix-dpad]
refined: true
hitl: false
risk: medium
severity: P3
---

# AudioRouter loguje `audioSessionFailed` z COMException 0x88890004 w zwykły wieczór

## Description

Log wieczoru z odbioru epiki 7 ma 6 ostrzeżeń `audioSessionFailed` z COMException `0x88890004` (`AUDCLNT_E_DEVICE_INVALIDATED`), więc asercja „bez ostrzeżeń” S42 nie przechodzi, a prawdziwa awaria sesji audio ginie wśród nich. Unieważnione urządzenie ma dostać wpis z nazwanym powodem bez ostrzeżenia, a reguła audio (AD-5) ma się domknąć na nowych sesjach.

## Reproduction

1. UM760, build z `8a33bf6`, monitor Dell P2415Q wprost na HDMI, Netflix z regułą audio (Home, powrót, Alt+Tab).
2. Wieczór jak S5–S41 odbioru epiki 7, z uśpieniem i wybudzeniem.
3. Actual (S42, okno 2026-11-08 17:38:50Z – 2026-11-09 11:31:35Z): 6 × `warn audioSessionFailed {"reason":"COMException"}`, `err.message 0x88890004`, pid 15112 i 14576, o 17:57:09Z, 18:12:10Z i 21:00:41Z.
4. Expected: brak `warn audioSessionFailed` przy unieważnionym urządzeniu; wpis z powodem i reguła zastosowana do sesji nowego urządzenia.

## Cause Hypothesis

Sesja audio Edge traci urządzenie, gdy wyjście dźwięku HDMI znika lub zmienia tryb (uśpienie ekranu, zmiana trybu monitora, zmiana urządzenia domyślnego), a skan AudioRouter trafia w nią między enumeracją a wywołaniem i loguje każdy wyjątek jak awarię. Czy pory 17:57, 18:12 i 21:00 zbiegają się z wygaszeniem ekranu albo zmianą urządzenia, nie jest sprawdzone (Assumption w Notes epiki).

## Acceptance Criteria

1. **Unieważnione urządzenie to nie awaria**
   **Given** sesja audio aplikacji pod regułą audio, której urządzenie zostało unieważnione
   **When** AudioRouter próbuje ją wyciszyć albo odciszyć
   **Then** log ma jeden wpis z powodem unieważnienia na poziomie `info` na sesję, bez `warn`
2. **Reguła domyka się na nowych sesjach**
   **Given** reguła audio aktywna, gdy urządzenie znika i pojawia się nowe
   **When** aplikacja tworzy sesję na nowym urządzeniu
   **Then** reguła obejmuje nową sesję jak przed zmianą (AD-5)
3. **Inny błąd zostaje ostrzeżeniem**
   **Given** sesja, której wywołanie rzuca inny wyjątek niż unieważnione urządzenie
   **When** AudioRouter ją obsługuje
   **Then** log ma `warn audioSessionFailed` jak dziś
4. **Tests cover the condition found and fixed**
   **Given** the test suite
   **When** it runs
   **Then** a test that fails on the defect and passes on the fix covers the reproduction with a fake session throwing `0x88890004`, and one covers each related case the fix touched
5. **Or: no change is needed, with proof**
   **Given** the reproduction
   **When** the cause is read from the log and the device events
   **Then** the warnings show a real failure that must stay `warn`, recorded in Notes and in the epic's Notes — this supersedes 1–4

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-stabilization/epic-netflix-stabilization.md, Requirements R4
- acceptance — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md, „Wyniki: przebieg 2”, S42
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-5
- epic — _bmad-output/initiative-mediastation-mvp/tickets/epic-windows-audio/epic-windows-audio.md

## Notes

- Decision (2026-11-09 (auto), Sofia): żywy przebieg z uśpieniem albo zmianą trybu ekranu na bieżącej maszynie; gdy maszyna nie daje zdarzenia unieważnienia, nie dotyczy z powodem, a dowodem jest test z fałszywą sesją.
