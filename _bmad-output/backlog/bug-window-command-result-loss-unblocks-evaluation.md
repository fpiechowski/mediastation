---
id: 15
type: bug
title: "Utrata wyniku komendy okna nie blokuje cyklu"
parent: none
covers: []
after: []
assignee: ""
refined: true
hitl: false
risk: medium
severity: P2
tracker_id: "MED-9"
remote: "nimbalyst://MED-9"
tracker_status: in-progress
---

# Utrata wyniku komendy okna nie blokuje cyklu

## Description

Jeśli wynik komendy okna zaginie, Orchestrator pozostaje zablokowany do następnego transitionId. Trzeba zdefiniować zachowanie timeoutu lub odzyskania i pokryć je testem.

## Reproduction

1. W teście Core: Orchestrator wysyła `ShowShell` (po Home), a wykonawca nie odpowiada na komendę.
2. Przychodzi obserwacja pierwszego planu, która nie zgadza się ze stanem, i mija czas ustawiony w `foregroundSettleMs`. Powtórz to kilka razy.
3. Actual (przed DW-49): żadna ocena nie rusza, a przełączenie wraca dopiero z następnym transitionId. Expected: po `windowResultTimeout` Orchestrator uznaje wynik za zgubiony, loguje `windowResultLost` i prosi o świeży raport.

Środowisko: ALDER (bieżąca maszyna refine). Reprodukcja biegnie w teście jednostkowym bez okien.

## Cause Hypothesis

Komenda okna zostaje w `_pendingWindow` do następnego transitionId, a `IsHardBlocked` pomija każdą ocenę w tym czasie (plan DW-49). Źródło jest już naprawione: commit `c7317ba` („sweep dw-dw-orchestrator-window-result-loss: DW-49”) dodał ustawienie `windowResultTimeout` (domyślnie 5 s), termin w `Orchestrator.Foreground.cs`, wynik `WindowResultsLost` i wpis logu `windowResultLost`. Ten bilet sprawdza, czy zachowanie nadal obowiązuje i czy testy je trzymają.

## Acceptance Criteria

1. **Zgubiony wynik nie blokuje oceny na stałe**
   **Given** komenda okna bez wyniku i niezgodna obserwacja pierwszego planu
   **When** mija `windowResultTimeout`
   **Then** `WindowResultsLost` zawiera `cmdId` zgubionej komendy, w logu jest jeden wpis `windowResultLost`, a świeży `ReportForeground` prowadzi do przełączenia
2. **Normalny przebieg bez zmian**
   **Given** wyniki przychodzą w terminie (Home, launch)
   **When** biegną te przepływy
   **Then** nie ma wpisu `windowResultLost`, a komendy są takie jak przed poprawką
3. **Testy trzymają zachowanie**
   **Given** zestaw testów Core
   **When** biegnie `dotnet test --filter "Category!=Desktop"` (raz)
   **Then** testy `OrchestratorForegroundTests` (m.in. `Lost_window_result_blocks_every_settle_until_the_next_transition`, wiersze macierzy z planu DW-49) i `OrchestratorLoopTests.Lost_show_shell_result_logs_window_result_lost_and_the_recovery_report_switches` przechodzą
   **And** test z kryterium 1 pada, gdy w kodzie wyłączyć termin (czerwona asercja z komunikatem, nie błąd kompilacji)
4. **Konfiguracja**
   **Given** `settings.json` bez pola, z wartością 0 albo 601
   **When** config się ładuje
   **Then** obowiązuje domyślne 5 s albo błąd walidacji, jak w `ConfigValidationTests`
5. **Albo: zmiana niepotrzebna, z dowodem**
   **Given** reprodukcja
   **When** biegnie na bieżącym kodzie (master)
   **Then** zachowanie z kryterium 1 już obowiązuje (commit `c7317ba`), a dowód leży w Notes: nazwy testów i wynik przebiegu; to zastępuje 1–4 i zamyka bilet bez zmian w kodzie

## Verify

- `dotnet test --filter "Category!=Desktop"` raz: zielone. Plan zapisuje nazwy testów z kryterium 3.
- Czerwona asercja: plan wyłącza termin w kodzie (lokalnie, bez commitu), pokazuje padający test z komunikatem i cofa zmianę.
- Sprawdzenie na prawdziwym Alt+Tab na UM760: `not-applicable`, powód `live checks off`. Zgubienia wyniku nie da się też wstrzyknąć bez kodu testowego w produkcie (plan DW-49).

## Boundaries

- Must not change: wykonawcy komend i reguła AD-4 (wykonawca zawsze odpowiada), `Win32WindowManagerPort`, brak ponowień pojedynczych komend, brak wycofania stanu po zgubieniu.
- Poza zakresem: dwie rzeczy z „Found, not changed” planu DW-49 (utrata startowego `ReportCurrent`, brak `foregroundChanged` po `SetForegroundWindow`); to osobne wpisy ledgera.

## References

- ledger — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-49
- plan — _bmad-output/initiative-mediastation-mvp/plan-dw-dw-orchestrator-window-result-loss.md
- source — src/MediaStation.Core/Orchestrator/Orchestrator.Foreground.cs, src/MediaStation.App/Orchestrator/OrchestratorLoop.cs
- tests — tests/MediaStation.Core.Tests/OrchestratorForegroundTests.cs, tests/MediaStation.Core.Tests/OrchestratorLoopTests.cs

## Notes

- Open question (zamknięte 2026-12-01, auto): szczegóły rozwiązania rozstrzygnął plan DW-49 (termin `windowResultTimeout`, odzyskanie przez `ReportForeground`); ten bilet tylko je potwierdza.
- Decision: kod DW-49 jest na `master` (commit `c7317ba`). Refine uruchomił `OrchestratorForegroundTests` na ALDER: 38 testów, 38 zielonych, 0 pominiętych. Zachowanie obowiązuje, więc najkrótsza droga to kryterium 5: build potwierdza pełny przebieg `dotnet test --filter "Category!=Desktop"` i zamyka bilet z dowodem, bez zmian w kodzie (auto, 2026-12-01).
- Decision: bilet zostaje w backlogu jako zadanie weryfikacji, bo status ledgera DW-49 jest po stronie użytkownika (auto, 2026-12-01).
- Evidence (2026-12-01, Ticket lead backlog-15, ALDER): kryterium 5, bez zmian w kodzie. c7317ba (DW-49) jest na master. `dotnet test --filter "Category!=Desktop"` raz: 5714 testów, 0 czerwonych, 0 pominiętych. `OrchestratorForegroundTests` 38 z 38 (m.in. `Lost_window_result_blocks_every_settle_until_the_next_transition`), `OrchestratorLoopTests.Lost_show_shell_result_logs_window_result_lost_and_the_recovery_report_switches` 1 z 1. Kod ma `windowResultTimeout` i `WindowResultsLost`. Żywe punkty: not-applicable (live checks off). Status DW-49 w ledgerze zostaje po stronie użytkownika (auto).
