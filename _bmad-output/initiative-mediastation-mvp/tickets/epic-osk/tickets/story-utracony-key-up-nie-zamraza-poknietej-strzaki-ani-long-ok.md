---
id: 10
type: story
title: "Utracony key-up nie zamraża połkniętej strzałki ani long OK"
parent: epic-osk
covers: [R12]
after: [2, 6]
hitl: false
risk: low
---

# Utracony key-up nie zamraża połkniętej strzałki ani long OK

## Description

DW-6 bez resetu przy ponownej rejestracji hooka (decyzja w Notes): siatka `MaxRepeatHoldMs`, która od retro epiki 3 chroni Home, Back, OK i Keyboard, obejmuje też połkniętą strzałkę z `repeat` w każdym trybie i oczekujący `long` OK (`shell`, `osk`), więc po utraconym key-up (np. blokada sesji w trakcie trzymania) następne naciśnięcie działa, a powtarzanie się kończy. Reset przy ponownej rejestracji hooka zostaje otwarty w ledgerze, bo InputHub nie rejestruje hooka ponownie. DW-223: reguła „jeden termin long” i domykanie czekającego `long` mają jedno miejsce w `InputHolds` (operacje w rodzaju `TryArmLong` i `Release(id)` zamiast mutowalnych `Held` i `Pending`), wspólne dla klawiatury (`InputPolicy.OnKey`) i pada (`GamepadPolicy`), bo ten wpis i tak zmienia oczekujący `long`.

## Requirements

Verify: `dotnet test` pokrywa strzałkę w `shell`, `app` + `web` i `osk` oraz long OK w `shell` i `osk` bez key-up, z klawiatury i z pada: po progu powtarzanie ustaje, a następny key-down daje nowe naciśnięcie; istniejące testy siatki i `long` przechodzą bez zmian, a `InputHolds` nie wystawia mutowalnych kolekcji. Ledger DW-6 ma notę o zakresie zamkniętym i otwartym, a DW-223 `Update` z wynikiem.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md
- deferred-work.md, DW-6, DW-223
- architecture-mediastation/architecture-mediastation.md, AD-8 (timing)

## Notes

- Decyzja (2026-11-13 (auto), Sofia, replan po 8.1, 8.3 i 8.12, ran on UM760): DW-223 (z przeglądu 8.2) należy do tego wpisu, nie do sweepu, bo wpis zmienia oczekujący `long`.
