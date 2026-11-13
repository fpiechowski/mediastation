---
id: 8
type: story
title: "OSK zamyka się przy każdym wyjściu, a nowy dokument dostaje `osk` jeszcze raz"
parent: epic-osk
covers: [R6, R10]
after: [7, 5.9]
hitl: false
risk: medium
---

# OSK zamyka się przy każdym wyjściu, a nowy dokument dostaje `osk` jeszcze raz

## Description

Siatka wyjść z 8.3 daje już `HideOsk` na początku kroku, gdy tryb przestał być `osk` albo aplikacja docelowa nie jest `Foreground`, a wpis 4 wysyła `osk{active:false}` przy Home. Ten wpis rozwija kolejność `HideOsk` względem komend okiennych (AD-8 „Siatka wyjść”) i każdy przypadek: przełączenie z zewnątrz na shell albo okno aplikacji zarządzanej (AD-5, 5.9) zaczyna się od `HideOsk` i `osk{active:false}`, więc tekst nie trafi do nowego okna; obce okno niczego nie zmienia. Wyjście, awaria, `Failed` i zamknięcie aplikacji docelowej też zamykają OSK, a `osk{active:false}` idzie, gdy strona jeszcze istnieje. DW-112, część druga: po `PageSessionReady` aplikacji docelowej przy otwartej OSK host wysyła `osk{active:true}` jeszcze raz, bo nowy dokument startuje bez zawieszenia ringu; ten `SendPageOsk` idzie z `adoptionPending` ustawionym jawnie po zdjęciu flagi przez `PageSessionReady` (AD-14, „Okno adopcji”). Akcja do OSK po jej zamknięciu nie wpisuje niczego. DW-227 (decyzja w Notes): `textFocus{active:false}` aplikacji docelowej przy otwartej OSK zamyka ją jak „Gotowe” (`HideOsk`, `osk{active:false}`, routing z powrotem na aplikację). To nowy wyzwalacz zamknięcia obok tych, które wymieniają AD-8 i AD-9, więc przed startem tego wpisu Winston dopisuje go do AD-8 i AD-9 (z nową wartością `reason` śladu); bez tej poprawki budowa kończy się `blocked`. Reload przy otwartej OSK, po którym nowy dokument nie ma pola z fokusem, nie daje `textFocus{false}`: OSK zostaje otwarta, a Back albo „Gotowe” ją zamyka (przyjęte, 2026-11-13 (auto)). `textFocus{false}` po zamknięciu OSK (blur w `onOskClosed`) nie otwiera jej i nie zamyka niczego.

## Requirements

Verify: `dotnet test` pokrywa Home, przełączenie z zewnątrz na shell, na aplikację i na obce okno, wyjście, awarię, `Failed` i zamknięcie aplikacji docelowej przy otwartej OSK (kolejność `HideOsk` względem komend okiennych), ponowne `osk` po `PageSessionReady` oraz `textFocus{false}` przy otwartej i przy zamkniętej OSK. Na bieżącej maszynie rozszerzony `tools/check-osk-netflix.ps1`: Home przy otwartej OSK pokazuje ekran główny bez OSK, reload strony przy otwartej OSK daje drugie `osk{active:true}` i pole w `input-active`, a wpisywanie liter nie daje `textFocus{false}` (inaczej OSK zamykałaby się w trakcie i budowa kończy się `blocked` z pomiarem); zero wpisów `oskWindowActivated`. Nie dotyczy tylko z przyczyn wymienionych we wpisie 4, z tym samym dowodem zastępczym. Rejestr: DW-112 i DW-227 dostają `Update`.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md
- architecture-mediastation/architecture-mediastation.md, AD-5 (Przełączenie z zewnątrz), AD-8 („Siatka wyjść”, ślad w logu), AD-9 („Co zostaje dla epic-osk”, „Rdzeń bez okna”), AD-10, AD-14 („Okno adopcji”), AD-15
- ux-mediastation/EXPERIENCE.md, State Patterns (Przełączenie okna poza pilotem), Klawisz Home
- deferred-work.md, DW-112, DW-227

## Notes

- Decision (2026-11-11 (auto), Sofia, replan po epice 12, lekcja A6 retro epic-netflix-stabilization): wpis zmienia ścieżkę zamknięcia i `Failed` (OSK zamyka się przy wyjściu, awarii i zamknięciu aplikacji) oraz wysyłkę po `PageSessionReady`, którą dotyka okno adopcji (AD-14), więc przed scaleniem idzie niezależny przegląd (sesja Review poza budową).
- Decyzja (2026-11-13 (auto), Sofia, replan po 8.1, 8.3 i 8.12, ran on UM760): opis oparty na siatce wyjść z 8.3 i wysyłce `osk` z wpisu 4; DW-227 przypisany temu wpisowi z regułą: `textFocus{false}` aplikacji docelowej zamyka otwartą OSK (Notes epiki).
- Decyzja (2026-11-13 (auto), Sofia, replan po 8.1, 8.3 i 8.12, ran on UM760): nowy wyzwalacz zamknięcia z DW-227 wymaga poprawki AD-8 i AD-9 przez Winstona przed startem; zgłoszone Orchestratorowi (sprawdzenie zestawu 2026-11-13).
