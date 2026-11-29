---
id: 5
type: bug
title: "OK na przycisku aktualizacji w trakcie dobowego sprawdzenia pobiera nową wersję (DW-380)"
parent: epic-daily-use
covers: [CAP-12, CAP-6]
after: []
refined: true
hitl: false
risk: low
---

# OK na przycisku aktualizacji w trakcie dobowego sprawdzenia pobiera nową wersję (DW-380)

## Description

DW-380 (severity low). Sprawdzenie i pobranie mają w Updaterze jedną bramkę `_busy` (`src/MediaStation.App/Update/Updater.cs:161-163`), więc `DownloadUpdate` w trakcie dobowego sprawdzenia (do 30 s) kończy się `CommandFailed{UpdateDownloadFailed}` z powodem `busy` (`:112-115`), a Home pokazuje „Nie udało się pobrać…” (`Orchestrator.Update.cs:123-139`). EXPERIENCE (Przycisk aktualizacji) i Done when 7 epic-deploy-resilience mówią: jedno OK kończy się nową wersją. Decision (2026-11-29 (auto), Sofia): pobranie ma pierwszeństwo przed sprawdzeniem; sposób (pobranie przerywa trwające sprawdzenie albo osobne bramki) wybiera plan. Dwa pobrania naraz dalej są odrzucane jak dziś. Bez zmiany EXPERIENCE i AD-17.

## Requirements

Verify: Na bieżącej maszynie `dotnet test --filter "Category!=Desktop"` przechodzi, z nowym testem w `UpdaterTests` (fałszywy `FakeTransport`), który pada na kodzie przed poprawką: `DownloadUpdate` w trakcie sprawdzenia kończy się `UpdateStaged`, bez `CommandFailed` z powodem `busy`; istniejące testy `A_check_while_a_download_runs_is_skipped_as_busy` i `A_second_download_while_one_runs_is_refused_as_busy` przechodzą. Test w `OrchestratorUpdateTests` pokazuje fazę `downloading` → `applying` po takim OK. Żywe OK na UM760: `not-applicable`, powód `live checks off`. DW-380 dostaje `status: done`.

1. **Pobranie w trakcie sprawdzenia**
   **Given** przycisk aktualizacji jest widoczny, a Updater właśnie wykonuje dobowe sprawdzenie
   **When** użytkownik wciska OK (Intent `installUpdate`, Command `DownloadUpdate`)
   **Then** pobranie się wykonuje i kończy `UpdateStaged`, bez `CommandFailed{UpdateDownloadFailed}` z powodem `busy`, a Home przechodzi „Pobieram aktualizację…” → „Uruchamiam nową wersję…” (EXPERIENCE)
2. **Sprawdzenie nie psuje stanu pobrania**
   **Given** kryterium 1
   **When** przerwane albo równoległe sprawdzenie kończy się w trakcie pobrania
   **Then** jego wynik nie zmienia fazy `downloading` i nie daje drugiego `UpdateAvailable`, które zmieniłoby przycisk
3. **Dwa pobrania dalej odrzucane**
   **Given** pobranie trwa
   **When** przychodzi drugie `DownloadUpdate`
   **Then** odpowiedź jest taka jak dziś (`busy`), a test `A_second_download_while_one_runs_is_refused_as_busy` przechodzi

Żywy przebieg tej ścieżki ma w planie `not-applicable` z powodem `live checks off` i idzie do odbioru epiki na UM760.

## Boundaries

- Must not change: sprawdzenie w trakcie pobrania jest pomijane jak dziś (`A_check_while_a_download_runs_is_skipped_as_busy`).
- Must not change: zła suma sha256 daje stan błędu i brak podmiany.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-daily-use/epic-daily-use.md
- ../../src/MediaStation.App/Update/Updater.cs (`TryBegin`, `Download`)
- ../../src/MediaStation.Core/Orchestrator/Orchestrator.Update.cs
- ux-mediastation/EXPERIENCE.md, Component Patterns → Przycisk aktualizacji
- deferred-work.md, DW-380

## Notes

- Decision: pełne kryteria napisane przy cięciu epic-daily-use (2026-11-29 (auto), Sofia, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)), bo bug wymaga ich przed startem.
