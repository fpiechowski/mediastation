---
id: 1
type: spike
title: "Nakładka OSK nad Edge w `--kiosk` i technika rysowania panelu"
parent: epic-osk
covers: [R11]
after: [6.1]
hitl: false
risk: high
---

# Nakładka OSK nad Edge w `--kiosk` i technika rysowania panelu

## Description

Rozstrzyga Open Question specu „Nakładka OSK nad pełnoekranowym Edge” i część DW-40 o OSK. Prototyp poza produktem (`tools/` albo `probes/`) stawia okno topmost z `WS_EX_NOACTIVATE` nad Edge w `--kiosk` z flagami AD-1 i mierzy: czy okno jest widoczne nad kioskiem i po Home oraz powrocie, czy foreground, `document.hasFocus()` i `activeElement` pola wyszukiwania Netflixa zostają bez zmian, czy `Input.insertText` przy widocznej nakładce wpisuje w pole i zmienia `/search?q=`, czy klik i ruch kursora w nakładce jej nie aktywują, oraz czy `GetWindowRect` nakładki i punkt hooka myszy są w jednej przestrzeni przy skali ekranu bieżącej maszyny. Porównuje dwie techniki panelu w takim oknie: WPF i WebView2 z tokenami `DESIGN.md`. Wynik zapisuje w AD-9: droga (nakładka albo OSK rysowana przez PageRuntime, z tym samym trybem `osk` i Actions) i technika panelu, z pomiarami w planie. Gdy nakładka nie przejdzie, AD-9 nazywa fallback, zmiana idzie przez architekturę (Winston, reguła „Zmiana AD w budowie”), a wpisy 4–7 idą do re-slice przed startem wpisu 4.

## Requirements

Verify: Plan ma pomiary każdego punktu dla obu technik, nazwę wybranej drogi i techniki oraz poprawkę AD-9 w tym samym commicie. Ran on: bieżąca maszyna. Bez zalogowanego Netflixa pomiar pola idzie na lokalnej stronie z polem `input` w tym samym Edge w `--kiosk`, plan to nazywa, a powtórka na Netflixie przechodzi do wpisu 4.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md
- spec-mediastation/spec-mediastation.md, Open Questions (Nakładka OSK nad pełnoekranowym Edge)
- architecture-mediastation/architecture-mediastation.md, AD-1, AD-9 (fallback), AD-15
- deferred-work.md, DW-40, DW-11

## Notes

- Decision (2026-11-11 (auto), Sofia, replan po epice 12, lekcja A6 retro epic-netflix-stabilization): `risk` `high`, więc przed scaleniem idzie niezależny przegląd (sesja Review poza budową). Wynik pomiaru zapisuje budowa sama w AD-9 według reguły „Zmiana AD w budowie”; wybór fallbacku, który zmienia wpisy 4–7, idzie przez architekturę (Winston).
