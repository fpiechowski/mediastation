---
id: 29
type: story
title: "Długie wciśnięcie Home wysyła klawisz Windows"
parent: backlog
after: []
refined: false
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

Verify: Na bieżącej maszynie `dotnet build -c Release` i `dotnet test --filter "Category!=Desktop"` przechodzą, z nowymi testami, które padają przed poprawką (czerwona asercja na starej logice, nie błąd kompilacji): krótki Home daje `press` na key-up, trzymany Home po progu daje jedno `long` i nie daje `press` po zwolnieniu, a wykonawca wstrzykuje VK_LWIN przy `long`. Sprawdzenie na prawdziwym pilocie na UM760: best-effort; w planie `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/backlog/backlog.md
- src/MediaStation.Core/Input/InputPolicy.cs
- src/MediaStation.Core/Input/InputHolds.cs
- src/MediaStation.Core/Contracts/Action.cs
- src/MediaStation.App/Platform/Input/InputInjectionQueue.cs
- _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-8, AD-9
