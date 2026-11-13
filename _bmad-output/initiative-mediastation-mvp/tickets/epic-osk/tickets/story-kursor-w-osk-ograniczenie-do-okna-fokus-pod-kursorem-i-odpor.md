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

Pokazanie OSK wysyła w `SetInputRouting` `clipHwnd` okna OSK zamiast `null` z 8.3 (AD-8, 3.8), więc kursor zostaje w oknie, a klik poza OSK jest połykany. Fokus pod kursorem i klik bierze panel z komunikatów myszy własnego okna, tylko przy rzeczywistym ruchu kursora (pozycja inna niż poprzednia); `MouseEnter` po pokazaniu albo zmianie układu i `pt` hooka nie przenoszą fokusu, a klik albo OK zatwierdza klawisz (AD-9 „Wskaźnik”). InputHub tylko ogranicza kursor i połyka klik poza oknem (AD-8). DW-220: przy aktywnym clipie `pt` hooka niesie punkt wstrzykniętego ruchu spoza prostokąta, więc bramka kliku poza clipem w `InputPolicy.OnPointer` decyduje z pozycji kursora, którą App odczytuje przez `GetCursorPos` do `PointerStroke` (Core nie woła Win32), albo z `pt` przyciętego do clipu tylko na potrzeby porównania (wybór budowy, zapis w planie), a nie z surowego `pt`. DW-22: zdegenerowany `GetWindowRect` (zerowy, zminimalizowany) nie jest przyjmowany jako clip, a clip liczy się od nowa przy przesunięciu, zmianie rozmiaru i aktywacji okna, nie tylko przy zmianie `epoch`. DW-11: plan mierzy `GetProcessDpiAwareness` opublikowanego exe; przy rozjeździe przestrzeni budowa przelicza współrzędne, a deklaracja per-monitor DPI awareness w manifeście zmienia skalowanie całej App, więc idzie przez architekturę (Winston); 8.1 zmierzył na UM760 zgodność ±0 px, więc ta gałąź nie powinna się tu uruchomić. Budowa nie zmienia skali systemowej (wymaga ponownego logowania, a UM760 ma jeden ekran), więc część o monitorze ze skalą inną niż systemowa dostaje w DW-11 `Update` jako ryzyko przyjęte z datą (auto) i idzie do odbioru epiki. Zmiana trybu zwalnia clip, jak dziś.

## Requirements

Verify: `dotnet test` pokrywa odrzucenie zdegenerowanego prostokąta, ponowne liczenie przy przesunięciu i zmianie rozmiaru, zwolnienie przy zmianie trybu, połknięcie kliku naprawdę poza oknem oraz test na szwie hook → `PointerStroke` → `OnPointer`, w którym klik z `pt` poza clipem przy kursorze w prostokącie nie jest połykany (DW-220); testy modelu panelu pokrywają fokus pod kursorem tylko przy rzeczywistym ruchu i brak zmiany fokusu po pokazaniu bez ruchu. Na bieżącej maszynie rozszerzony `tools/check-osk-netflix.ps1` z otwartą OSK pokazuje kursor zatrzymany na krawędzi okna OSK, fokus idący za kursorem i klik wstawiający literę, przy zerze wpisów `oskWindowActivated`; plan ma wynik pomiaru DPI, a monitor o innej skali ma nie dotyczy z powodem (DW-11 `Update`). Nie dotyczy pola Netflixa tylko z przyczyn wymienionych we wpisie 4, z tym samym dowodem zastępczym.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md
- architecture-mediastation/architecture-mediastation.md, AD-8 (`clipHwnd`, wskaźnik nigdy nie jest połykany), AD-9 („Wskaźnik”, „Pomiar [ticket 8.1]”: przestrzeń współrzędnych)
- ux-mediastation/EXPERIENCE.md, Pointer
- deferred-work.md, DW-11, DW-22, DW-220

## Notes

- Decyzja (2026-11-13 (auto), Sofia, replan po 8.1, 8.3 i 8.12, ran on UM760): fokus pod kursorem z komunikatów myszy okna OSK, nie z `pt` hooka (AD-9 „Wskaźnik”); DW-220 rozstrzyga ten wpis; skali systemowej budowa nie zmienia, a monitor o innej skali to ryzyko przyjęte w DW-11 i punkt odbioru.
