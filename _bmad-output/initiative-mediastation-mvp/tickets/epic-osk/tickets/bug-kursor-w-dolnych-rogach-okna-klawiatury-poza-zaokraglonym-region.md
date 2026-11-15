---
id: 22
type: bug
title: "Kursor w dolnych rogach okna klawiatury, poza zaokrąglonym regionem, uruchamia podgląd miniaturki pod oknem"
parent: epic-osk
covers: ["R5", "R14"]
after: [21]
assignee: ""
refined: true
hitl: false
risk: medium
severity: P3
---

# Kursor w dolnych rogach okna klawiatury, poza zaokrąglonym regionem, uruchamia podgląd miniaturki pod oknem

## Description

Kursor przeniesiony do dolnych rogów okna klawiatury (w prostokącie clipu, poza zaokrąglonym regionem) uruchamia na stronie podgląd miniaturki Netflixa leżącej pod oknem, choć klik w rogu nic nie robi. Ma być tak, że nic pod oknem nie reaguje na kursor w narożniku okna.

## Reproduction

Odbiór UM760 runda 2, B23, 2026-11-15 (HEAD 776bb05), ran on UM760 MEDIASTATION / F7BSI / EliteMini Series.

1. Klawiatura otwarta nad wynikami wyszukiwania Netflixa (miniaturki leżą pod dolnymi rogami okna).
2. Kursor żyroskopu w każdym z czterech rogów okna klawiatury, OK.
3. Oczekiwane: nic pod oknem nie reaguje. Zaobserwowane: klik w rogu nic nie robił (`pageClicks 0`, klawiatura zostaje), ale w dolnych rogach samo najechanie uruchamiało odtwarzanie podglądu miniaturki. Użytkownik: „To działanie niepożądane”.

## Cause Hypothesis

Prostokąt clipu jest większy niż zaokrąglony region okna, a system kieruje ruch do okna, którego region obejmuje punkt; w rogu poza regionem ruch trafia do okna pod spodem (strony), a hook nie połyka ruchu (AD-8). 8.18 połknęło tylko klik w tym miejscu. Mechanizm nie jest rozstrzygnięty.

## Acceptance Criteria

1. **Kursor w rogu clipu nie dociera do strony**
   **Given** Given klawiatura otwarta nad miniaturkami wyników
   **When** When kursor jest w dowolnym z czterech rogów prostokąta clipu
   **Then** Then `WindowFromPoint` dla każdego osiągalnego tam punktu zwraca okno OSK (albo punkt jest nieosiągalny), więc strona pod oknem nie dostaje najechania i podgląd miniaturki nie startuje (R5, R14)
2. **Klik w rogu dalej nic nie psuje**
   **Given** Given ten sam stan
   **When** When OK albo klik w rogu, w regionie okna albo poza nim
   **Then** Then reguła 8.18 bez zmian: poza regionem klik połknięty, `pageClicks 0`, fokus w polu, klawiatura otwarta; w regionie klik trafia do panelu (R5, R6)
3. **Testy pokrywają defekt**
   **Given** Given `dotnet test` i `tools/check-osk-netflix.ps1` na bieżącej maszynie
   **When** When biegną
   **Then** Then test na prawdziwych `ClipCursorGate` i oknie OSK pada na `7c4f632` i przechodzi po zmianie; kontrola ma krok z czterema rogami; testy 8.15, 8.16, 8.18 i 8.20 przechodzą (reguły innych wpisów na wspólnym stanie)

## Boundaries

- Must not change: klik poza oknem OSK i w rogu poza regionem w `osk` jest połykany, a zwolnienie też (8.18); poza `osk` wskaźnik bez zmian (AD-8).
- Must not change: ruch kursora nigdy w callbacku hooka; fizyczna mysz zawsze działa (wyjście awaryjne).
- Must not change: położenie kursora przy otwarciu i zamknięciu klawiatury zostaje, jak jest, do wpisu 23 (nie rozstrzygaj DW-287 tutaj).
- Sposób (inny kształt clipu, region okna bez wycięć w rogach, inny hit-test) wybiera budowa wg „Zmiany AD w budowie”; kształt okna to DESIGN (Sally).

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md, R5, R14
- deferred-work.md, DW-288, DW-265, DW-273, DW-263
- tickets/epic-osk/epic-osk-um760-acceptance-2.md, B23
- architecture-mediastation/architecture-mediastation.md, AD-8 („Narożniki”, „Ważny prostokąt”), AD-9 („Wskaźnik”)
- ux-mediastation/DESIGN.md, `osk-panel` (region, `rounded.tile`)

## Notes

- Decision (2026-11-15 (auto), Sofia, ran on UM760 MEDIASTATION / F7BSI / EliteMini Series): DW-288 jest osobnym wpisem przed 23, bo rozstrzygnięcie rogów nie zależy od tego, czy kursor wolno przesuwać przy otwarciu; jeśli 23 zmieni reguły clipu, 22 jest już zbudowany i 23 poprawia te same testy `ClipCursorGate` (kryterium 4 wpisu 23).
- Note: Winston nie dostaje tego wpisu z góry, bo reguła „Narożniki” AD-8 nie jest tu odwracana; budowa pyta go dopiero, gdy wybrany sposób ją odwraca.
- Note: nowe DW z budowy idą od DW-290.
