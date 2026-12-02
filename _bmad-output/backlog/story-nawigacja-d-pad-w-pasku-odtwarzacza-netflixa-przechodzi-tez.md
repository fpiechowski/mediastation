---
id: 28
type: story
title: "Nawigacja D-pad w pasku odtwarzacza Netflixa przechodzi też przez przyciski przewijania"
parent: none
covers: []
after: []
assignee: ""
refined: true
hitl: false
risk: low
tracker_id: "MED-13"
remote: "nimbalyst://MED-13"
tracker_status: in-progress
---

# Nawigacja D-pad w pasku odtwarzacza Netflixa przechodzi też przez przyciski przewijania

## Description

W pasku odtwarzacza Netflixa nawigacja D-pad pomija przyciski przewijania o 10 s (`control-back10`, `control-forward10`). Dziś rząd z ringiem to play/pauza, głośność, następny odcinek, odcinki, dźwięk i napisy, prędkość (`SLOTS` w `watch-bar-controller.ts`, EXPERIENCE W10). Po tej story ring chodzi też przez dwa przyciski przewijania, a OK na nich przewija o 10 s.

## Requirements

1. **Ring chodzi przez przyciski przewijania**
   **Given** pasek kontrolek pokazany przez ↓ na `/watch`, z ringiem na play/pauzie
   **When** użytkownik wciska → po kolei
   **Then** ring przechodzi: play/pauza, −10 s, +10 s, głośność, następny odcinek, odcinki, dźwięk i napisy, prędkość
   **And** ← idzie tą samą drogą wstecz, a na końcach rzędu ring stoi (bez zawijania, jak dziś)
2. **OK przewija**
   **Given** ring na `control-back10` albo `control-forward10`
   **When** użytkownik wciska OK
   **Then** driver klika ten przycisk tak samo jak inne kontrolki rzędu (niezaufane zdarzenia wskaźnika, bez nowego zaufanego klawisza), a ring zostaje na przycisku
   **And** pasek liczy czas chowania od nowa (W11)
3. **Brakujący przycisk jest pomijany**
   **Given** tytuł bez przycisku przewijania na pasku (nie pokazany)
   **When** użytkownik idzie →
   **Then** ring go omija, jak omija brakujący przycisk odcinków
4. **Reszta paska bez zmian**
   **Given** istniejące testy `watch-bar*.test.ts`, `watch-panel*.test.ts`, `watch-keys.test.ts`
   **When** biegną po zmianie
   **Then** przechodzą po dostosowaniu tylko tych asercji, które wprost zakładały brak ringu na przyciskach przewijania
   **And** `control-nav-back`, `control-flag` i `control-fullscreen-enter` nadal nie mają ringu
5. **Testy pokrywają warunek**
   **Given** zestaw testów
   **When** biegną `npm run contracts`, `npm test` w `web/` i `dotnet test --filter "Category!=Desktop"`
   **Then** nowy test kolejności fokusu pada na starej logice asercją z komunikatem (nie błędem kompilacji) i przechodzi po zmianie

## Verify

- W `web/`: `npm ci` (po zmianie lockfile), `npm run contracts`, `npm run typecheck`, `npm test`: zielone, w tym test na fixture'ze `watch-bar.html` (zawiera oba przyciski). Plan zapisuje nazwę czerwonego testu i komunikat jego asercji.
- `dotnet test --filter "Category!=Desktop"` raz: zielone.
- `npm run build:page`: bundle się buduje.
- Sprawdzenie na prawdziwym Netflixie na UM760: `not-applicable`, powód `live checks off`. Best-effort na bieżącej maszynie i część odbioru epiki.

## Boundaries

- Must not change: oś czasu (←/→ ±10 s), panele, ukrywanie paska po 5 s, reguły Back (W5), pozostałe kontrolki bez ringu.
- Poza zakresem: przycisk pełnego ekranu, zgłoszenie problemu, przycisk wstecz.

## References

- parent — none
- source — web/page/drivers/netflix/watch-bar-controller.ts (`SLOTS`)
- tests — web/page/drivers/netflix/watch-bar.test.ts, web/page/drivers/netflix/watch-bar-fixtures.test.ts, web/page/drivers/netflix/check-watch-panel.test.ts
- ux — _bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md, W10 (tabela kontrolek), W11

## Notes

- Decision: bilet w backlogu, bez epiku (decyzja użytkownika, 2026-12-01).
- Sprawdzenie na prawdziwym Netflixie na UM760: best-effort; w planie `not-applicable`, powód `live checks off`.
- Źródło konfliktu z UX: EXPERIENCE W10 (2026-11-28 (auto)) mówi, że −10 s i +10 s są „bez ringu”, bo ←/→ dają tę samą akcję. Ta story prosi o odwrotność, więc przed buildem Sally (`bmad-agent-ux-designer`) aktualizuje W10: dwa wiersze na „Ring” i listę „Rząd przycisków z ringiem”, z datą i `(auto)`. Ten refine nie zmienia UX. Build nie startuje bez tego kroku (auto, 2026-12-01).
- Decision: kolejność ringu zgodna z kolejnością tabeli W10 od lewej: play/pauza, −10 s, +10 s, głośność (auto, 2026-12-01).
- Assumption: Netflix reaguje na niezaufany klik tak jak przy innych kontrolkach rzędu (pomiar 13.1, punkt 6: żadna kontrolka nie czeka tylko na klawiaturę). Jeśli pomiar pokaże, że przewijanie wymaga zaufanego klawisza, build zgłasza to w planie (auto, 2026-12-01).
