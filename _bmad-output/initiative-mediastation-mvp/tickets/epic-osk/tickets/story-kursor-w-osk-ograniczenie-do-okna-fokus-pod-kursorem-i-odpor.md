---
id: 6
type: story
title: "Kursor w OSK: ograniczenie do okna, fokus pod kursorem i odporny clip"
parent: epic-osk
covers: [R5]
after: [2, 5, 3.8]
hitl: false
risk: medium
---

# Kursor w OSK: ograniczenie do okna, fokus pod kursorem i odporny clip

## Description

Pokazanie OSK wysyła `clipHwnd` okna OSK (AD-8, 3.8), kursor przenosi jedyny fokus na klawisz pod sobą, a klik albo OK zatwierdza; klik poza OSK jest połykany. DW-22: zdegenerowany `GetWindowRect` (zerowy, zminimalizowany) nie jest przyjmowany jako clip, a clip liczy się od nowa przy przesunięciu, zmianie rozmiaru i aktywacji okna, nie tylko przy zmianie `epoch`. DW-11: plan mierzy `GetProcessDpiAwareness` opublikowanego exe i porównuje prostokąt clipu z punktem hooka przy skali innej niż systemowa; przy rozjeździe exe deklaruje per-monitor DPI awareness w manifeście albo przelicza współrzędne. Zmiana trybu zwalnia clip, jak dziś.

## Requirements

Verify: `dotnet test` pokrywa odrzucenie zdegenerowanego prostokąta, ponowne liczenie przy przesunięciu i zmianie rozmiaru, zwolnienie przy zmianie trybu i połknięcie kliku poza oknem; testy panelu pokrywają fokus pod kursorem. Na bieżącej maszynie rozszerzony `tools/check-osk-netflix.ps1` z otwartą OSK pokazuje kursor zatrzymany na krawędzi okna OSK i fokus idący za kursorem, a plan ma wynik pomiaru DPI; zmiana skali ekranu, której maszyna nie ma, ma nie dotyczy z powodem.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md
- architecture-mediastation/architecture-mediastation.md, AD-8 (clipHwnd, wskaźnik nigdy nie jest połykany)
- ux-mediastation/EXPERIENCE.md, Pointer
- deferred-work.md, DW-11, DW-22
