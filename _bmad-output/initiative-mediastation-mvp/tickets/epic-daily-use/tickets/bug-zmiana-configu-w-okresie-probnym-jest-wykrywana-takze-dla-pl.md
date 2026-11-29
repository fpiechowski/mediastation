---
id: 15
type: bug
title: "Zmiana configu w okresie próbnym jest wykrywana także dla pliku skopiowanego ze starszą datą zapisu"
parent: epic-daily-use
covers: [CAP-12]
after: []
refined: true
hitl: false
risk: low
---

# Zmiana configu w okresie próbnym jest wykrywana także dla pliku skopiowanego ze starszą datą zapisu

## Description

Remediacja po retro epic-daily-use (B3). `ConfigFolderStamp` (`src/MediaStation.App/Supervise/VersionFolderStore.cs:146-163`) czyta tylko `LastWriteTimeUtc`. Plik configu skopiowany z Explorera albo z pendrive'a zachowuje starszy `LastWriteTime`, więc wpis `configErrors` nie znika po prawdziwej naprawie, a skutek DW-376 wraca. Decision (2026-11-29 (auto), Sofia): rekomendacja retro to `max(LastWriteTimeUtc, CreationTimeUtc)` pliku; skrót treści `config\*.json` to druga, droższa opcja. Ostateczny wybór zostaje w planie. Bez zmiany AD-17.

## Requirements

Verify: Na bieżącej maszynie `dotnet test --filter "Category!=Desktop"` przechodzi, raz, z nowym testem, który pada na kodzie przed poprawką na asercji (nie na kompilacji). Kopia configu z innego komputera na UM760: `not-applicable`, powód `live checks off`.

1. **Plik ze starym LastWriteTime i nowym CreationTime**
   **Given** wpis `configErrors` dla wersji, a plik configu zastąpiono kopią o starym `LastWriteTime` i nowym `CreationTime`
   **When** supervisor liczy stempel configu
   **Then** stempel jest inny niż przy zapisie wpisu, więc wpis jest czyszczony (`configChanged`)
2. **Plik bez zmiany**
   **Given** config nie zmienił się od zapisu wpisu
   **When** supervisor liczy stempel
   **Then** stempel jest ten sam i wpis zostaje
3. **Dotychczasowe testy**
   **Given** testy `RejectedVersions` i `SupervisorRunConfigErrorsTests`
   **When** je uruchomisz po poprawce
   **Then** przechodzą bez zmiany asercji

## Boundaries

- Must not change: błąd configu w okresie próbnym nie odrzuca wersji na stałe (14.4); format wpisu `configErrors` zostaje albo zmienia się zgodnie z planem bez utraty starych wpisów.
- Must not change: edycja configu w Notatniku (zmiana `LastWriteTime`) dalej czyści wpis.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-daily-use/epic-daily-use.md
- ../../src/MediaStation.App/Supervise/VersionFolderStore.cs (`ConfigFolderStamp`)
- ../../src/MediaStation.Core/Supervise/RejectedVersions.cs
- tickets/epic-daily-use/epic-daily-use-retrospective.md, B3, RM2
- deferred-work.md, DW-376

## Notes

- Decision: pełne kryteria napisane przy remediacji po retro (2026-11-29 (auto), Sofia, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)).