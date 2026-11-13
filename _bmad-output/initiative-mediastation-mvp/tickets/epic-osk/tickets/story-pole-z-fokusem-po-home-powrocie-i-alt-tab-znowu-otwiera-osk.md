---
id: 9
type: story
title: "Pole z fokusem po Home, powrocie i Alt+Tab znowu otwiera OSK"
parent: epic-osk
covers: [R1, R10]
after: [8]
hitl: false
risk: medium
---

# Pole z fokusem po Home, powrocie i Alt+Tab znowu otwiera OSK

## Description

DW-110: `focusin` w czasie ustalania foreground jest dziś ignorowany i nie wraca, więc po Alt+Tab `HasTextFocus` może być `false` przy polu z fokusem. Plan mierzy na żywo `focusout` i `focusin` Chromium przy Home, powrocie z kafelka i przełączeniu z zewnątrz, a zmiana sprawia, że po aktywacji aplikacji fakt pola z fokusem jest znowu znany (np. strona ponawia `textFocus` po aktywacji albo Orchestrator przyjmuje fakt zgłoszony w trakcie ustalania). DW-109: świeży `/search?q=` z autofokusem otwiera OSK bez OK, zgodnie z decyzją w Notes, z testem kolejności `focusin` po pierwszym `screen`.

## Requirements

Verify: `npm test` i `dotnet test` pokrywają ponowienie faktu po aktywacji i oba porządki `focusin` względem pierwszego `screen`. Na bieżącej maszynie plan ma pomiar `focusout`/`focusin` dla Home, powrotu i Alt+Tab, a rozszerzony `tools/check-osk-netflix.ps1` po Home i powrocie na pole z fokusem otwiera OSK przyciskiem Klawiatura albo OK, z zerem wpisów `oskWindowActivated`; stan wyjściowy (pole z fokusem bez otwartej OSK) kontrola ustawia przez Alt+Tab albo Home przy polu z fokusem, bo zamknięcie OSK zdejmuje fokus z pola (`onOskClosed`); nie dotyczy pola Netflixa tylko z przyczyn spoza kodu wymienionych we wpisie 4, a wtedy pomiar idzie na lokalnej stronie z polem w tym samym Edge w `--kiosk`, a plan to nazywa. Gdy zmiana dotyka `web/page`, `tools/check-netflix-dpad.ps1` (kroki 1–17, z krokiem 11 dostosowanym do OSK we wpisie 4) i `tools/check-netflix-pause.ps1` są bramkami regresji z kodem 0, z tymi samymi regułami wyłączenia i „nie dotyczy” co we wpisie 4 i notą o obserwacjach DW-126, DW-146, DW-147, DW-150–DW-152, DW-154, DW-156 i DW-165.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md
- architecture-mediastation/architecture-mediastation.md, AD-6 (Autofokus Netflixa), AD-7 (`textFocus`), AD-15
- deferred-work.md, DW-109, DW-110

## Notes

- Decyzja (2026-11-13 (auto), Sofia, replan po 8.1, 8.3 i 8.12, ran on UM760): bramki D-pada i pauzy według reguły wpisu 4 (kod 0 na krokach 1–17, „nie dotyczy” tylko z przyczyn spoza kodu).
