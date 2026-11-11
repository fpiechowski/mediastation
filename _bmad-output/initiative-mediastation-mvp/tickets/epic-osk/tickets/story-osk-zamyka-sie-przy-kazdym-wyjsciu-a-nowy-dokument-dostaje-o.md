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

Home przy otwartej OSK zamyka ją i pokazuje ekran główny, a przełączenie z zewnątrz na shell albo okno aplikacji zarządzanej (AD-5, 5.9) zaczyna się od `HideOsk` i `osk{active:false}`, więc tekst nie trafi do nowego okna; obce okno niczego nie zmienia. Wyjście, awaria, `Failed` i zamknięcie aplikacji docelowej też zamykają OSK. DW-112, część druga: po `PageSessionReady` aplikacji docelowej przy otwartej OSK host wysyła `osk{active:true}` jeszcze raz, bo nowy dokument startuje bez zawieszenia ringu; ten `SendPageOsk` idzie z `adoptionPending` ustawionym jawnie po zdjęciu flagi przez `PageSessionReady` (AD-14, „Okno adopcji”). Akcja do OSK po jej zamknięciu nie wpisuje niczego.

## Requirements

Verify: `dotnet test` pokrywa Home, przełączenie z zewnątrz na shell, na aplikację i na obce okno, wyjście, awarię i zamknięcie aplikacji docelowej przy otwartej OSK oraz ponowne `osk` po `PageSessionReady`. Na bieżącej maszynie rozszerzony `tools/check-osk-netflix.ps1`: Home przy otwartej OSK pokazuje ekran główny bez OSK, a reload strony przy otwartej OSK daje drugie `osk{active:true}` i pole w `input-active`; bez sesji Netflixa nie dotyczy z powodem.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md
- architecture-mediastation/architecture-mediastation.md, AD-5 (Przełączenie z zewnątrz), AD-9 („Co zostaje dla epic-osk”), AD-10, AD-14 („Okno adopcji”), AD-15
- ux-mediastation/EXPERIENCE.md, State Patterns (Przełączenie okna poza pilotem), Klawisz Home
- deferred-work.md, DW-112

## Notes

- Decision (2026-11-11 (auto), Sofia, replan po epice 12, lekcja A6 retro epic-netflix-stabilization): wpis zmienia ścieżkę zamknięcia i `Failed` (OSK zamyka się przy wyjściu, awarii i zamknięciu aplikacji) oraz wysyłkę po `PageSessionReady`, którą dotyka okno adopcji (AD-14), więc przed scaleniem idzie niezależny przegląd (sesja Review poza budową).
