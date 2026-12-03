---
id: 29
type: story
title: "Długie wciśnięcie Home wysyła klawisz Windows"
parent: backlog
after: []
refined: true
hitl: false
risk: medium
tracker_id: "MED-14"
remote: "nimbalyst://MED-14"
tracker_status: backlog
---

# Długie wciśnięcie Home wysyła klawisz Windows

## Description

Użytkownik zgłosił (2026-12-02): długie wciśnięcie Home na pilocie ma działać jak klawisz Windows. Decyzja użytkownika (2026-12-02): krótki Home działa dopiero na zwolnieniu przycisku, przed progiem `timing.longPressMs`, jak OK w `shell`. Po progu InputHub emituje Action `home` z `phase: long`, a App wstrzykuje klawisz Windows (VK_LWIN, z `InjectionMarker`, wspólną kolejką `input-injection`). Długie trzymanie nie daje już zwykłego Home. Dziś Home daje `press` na key-down i nie ma `long` (AD-8, tabela „Deferred”: „Przełącznik aplikacji pod przytrzymaniem Home”). Zmiana opóźnia krótki Home o czas naciśnięcia, więc zmienia AD-8. Przed buildem Winston (`bmad-architecture`) aktualizuje AD-8: kiedy Home daje `press`, `long` dla Home, wyjątek bramki foreground dla Home z `remote`, droga wstrzyknięcia klawisza Windows i jej zgodność z AD-9.

## Requirements

1. **Krótki Home działa na zwolnieniu**
   **Given** Home z urządzenia `remote` albo z klawiatury, mapowany na `home` w `input.json`, a na wierzchu okno MediaStation
   **When** użytkownik wciska Home i zwalnia go przed progiem `timing.longPressMs`
   **Then** InputHub emituje jedną Action `home` z `phase: press` w chwili key-up, a nie w chwili key-down
   **And** key-down i key-up Home są połknięte, jak dziś
2. **Długi Home daje `long`**
   **Given** Home trzymany dłużej niż `timing.longPressMs`
   **When** próg mija
   **Then** InputHub emituje jedną Action `home` z `phase: long`, a jej `source` zgadza się ze źródłem naciśnięcia
   **And** po zwolnieniu przycisku nie powstaje Action `press`, a autorepeat key-down nie daje drugiego `long` ani `press`
3. **Długi Home wysyła klawisz Windows**
   **Given** Action `home` z `phase: long`
   **When** App ją wykonuje
   **Then** wspólna kolejka `input-injection` wstrzykuje VK_LWIN (naciśnięcie i zwolnienie) ze znacznikiem `InjectionMarker.MediaStation`
   **And** `InputPolicy` nie traktuje tego wstrzyknięcia jako naciśnięcia użytkownika (bez Actions, bez połknięcia)
4. **Długi Home nie wraca do Home MediaStation**
   **Given** Action `home` z `phase: long`
   **When** Orchestrator i Shell ją dostają
   **Then** żaden z nich nie wykonuje przejścia do Home; `press` z `home` działa jak dotąd
5. **Bramka foreground**
   **Given** na wierzchu jest obce okno
   **When** użytkownik trzyma Home na pilocie (`source: remote`)
   **Then** `long` dochodzi i klawisz Windows jest wstrzyknięty (wyjątek bramki AD-8 dla Home z `remote` zostaje)
   **And** Home z klawiatury nad obcym oknem przechodzi bez Actions i bez połknięcia, jak dziś
6. **Reszta Home bez zmian**
   **Given** `gamepadHome` (kombinacja pada), okno scalania `HomeCoalesceMs` i wszystkie wiersze tabeli AD-8
   **When** biegną istniejące testy `InputPolicy` i `InputHub`
   **Then** przechodzą po dostosowaniu tylko tych asercji, które wprost zakładały `press` dla Home na key-down
   **And** `gamepadHome` nadal daje jedno `home` z `press` bez opóźnienia
7. **Testy pokrywają warunek**
   **Given** zestaw testów
   **When** biegną `dotnet build -c Release` i `dotnet test --filter "Category!=Desktop"`
   **Then** nowe testy kryteriów 1, 2 i 3 padają na starej logice asercją z komunikatem (nie błędem kompilacji) i przechodzą po zmianie

## Verify

- `dotnet build -c Release`: bez błędów.
- `dotnet test --filter "Category!=Desktop"` raz: zielone. Czerwone testy na `InputPolicy` (czas z `TimeProvider`, bez Win32): krótki Home nie daje `press` na key-down, a trzymany Home daje `long` i nie daje `press` na key-up. Czerwony test wykonawcy na `InputInjectionQueue` przez istniejący interfejs wstrzykiwania: dla `long` w kolejce jest VK_LWIN. Gdy test wykonawcy potrzebuje nowego typu, plan dodaje na bazie minimalny stub, żeby asercja padała, a nie kompilacja. Plan zapisuje nazwy czerwonych testów i komunikaty asercji.
- Sprawdzenie na prawdziwym pilocie na UM760: `not-applicable`, powód `live checks off`. Best-effort na bieżącej maszynie i część odbioru epiki.

## Boundaries

- Must not change: `gamepadHome`, tabela połykania AD-8 poza Home, repeat strzałek, `long` dla OK, mapowanie `input.json`.
- Poza zakresem: przełącznik aplikacji pod przytrzymaniem Home (zostaje w tabeli „Deferred”), zmiana progu `timing.longPressMs`.

## References

- parent — _bmad-output/backlog/backlog.md
- source — src/MediaStation.Core/Input/InputPolicy.cs
- source — src/MediaStation.Core/Input/InputHolds.cs
- source — src/MediaStation.Core/Contracts/Action.cs
- source — src/MediaStation.App/Platform/Input/InputInjectionQueue.cs
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-8, AD-9

## Notes

- Decision: bilet w backlogu, bez epiku, `hitl: false` (decyzja użytkownika, 2026-12-02).
- Decision: ryzyko `medium`: zmiana opóźnia każdy krótki Home o czas naciśnięcia, a Home jest wyjściem awaryjnym do shella (auto, 2026-12-03). Sprawdzenie ponad kryteria: test, że Home z `remote` nad obcym oknem dalej dochodzi (kryterium 5).
- Entry condition: build startuje po tym, jak Winston (`bmad-architecture`) zaktualizuje AD-8 (i sprawdzi zgodność z AD-9). AD ma rozstrzygnąć (z opisu): kiedy Home daje `press` (key-up przed progiem), `long` dla Home, wyjątek bramki foreground dla Home z `remote`, drogę wstrzyknięcia klawisza Windows i jej zgodność z AD-9. Ten refine nie zmienia architektury (auto, 2026-12-03).
- Decision: reguła „press na key-up, `long` po progu” dotyczy Home z hooka (klawiatura i `remote`). `gamepadHome` zostaje bez zmian, bo to kombinacja, nie przytrzymanie jednego przycisku (auto, 2026-12-03). AD-8 może to odwrócić.
- Decision: okno scalania `HomeCoalesceMs` zostaje; zmienia się tylko chwila emisji `press`. Jak okno liczy key-up, rozstrzyga AD-8 (auto, 2026-12-03).
- Decision: `long` na Home nie ma sąsiedniego `repeat` (auto, 2026-12-03).
- Open question: czy EXPERIENCE (opis Home, „przełącznik aplikacji”) wymaga zmiany UX przed buildem. Ten refine nie sprawdzał UX; Initiative Lead albo Sally sprawdza razem z AD-8.
- Sprawdzenie na prawdziwym pilocie na UM760: best-effort; w planie `not-applicable`, powód `live checks off`.
