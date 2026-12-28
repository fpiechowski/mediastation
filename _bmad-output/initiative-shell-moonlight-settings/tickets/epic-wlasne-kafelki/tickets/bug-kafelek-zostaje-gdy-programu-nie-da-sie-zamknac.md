---
id: 12
type: bug
title: "Kafelek zostaje, gdy programu nie da się zamknąć"
parent: epic-wlasne-kafelki
covers: [E02-REQ-13]
invariants: [INV-5, INV-8]
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-mediastation-mvp/deferred-work.md
  - src/MediaStation.App/Hosts/ProcessAppHost.cs
  - src/MediaStation.App/Hosts/ProcessTreeStop.cs
  - src/MediaStation.App/Hosts/SystemHostProcess.cs
  - src/MediaStation.App/Hosts/Native/NativeAppHost.cs
  - src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs
  - src/MediaStation.Core/Orchestrator/Orchestrator.Settings.cs
after: [4, 11]
refined: true
hitl: false
risk: high
severity: P1
tracker_id: "MED-229"
remote: "nimbalyst://MED-229"
tracker_status: in-progress
---

# Kafelek zostaje, gdy programu nie da się zamknąć

## Description

Host aplikacji mówi, że program się skończył, także wtedy, gdy Windows odmówił jego zakończenia albo czekanie przekroczyło limit czasu. Usunięcie i ukrycie kafelka udają się więc na ekranie, a program dalej działa (DW-608). MediaStation shall zgłosić koniec programu tylko wtedy, gdy wie, że program się skończył.

## Reproduction

Wniosek z kodu na `master` `9c918463` (2026-12-27, ran on ALDER). Nikt nie uruchomił tego na żywym programie ani w teście.

1. Daj hostowi zaślepkę procesu, której `KillTree` nic nie kończy, a `WaitForExitAsync` nie wraca przed limitem.
2. Wyślij `StopApp`.
3. Wynik: log ma `processKillTimedOut`, a host wysyła `ProcessExited` i `CommandCompleted`. Orchestrator widzi `NotRunning` i zapisuje usunięcie albo ukrycie kafelka.
4. Oczekiwane: stop kończy się błędem, a kafelek zostaje z komunikatem `appCloseFailed`.

Żywy przypadek: program, który działa jako administrator. `SystemHostProcess.KillTree` połyka wtedy odmowę Windows.

## Cause Hypothesis

`ProcessAppHost.StopCoreAsync` wysyła `ProcessExited` i `CommandCompleted` po każdym `StopSessionAsync`, bez sprawdzenia, czy proces się skończył. `ProcessTreeStop.KillTreeAndWaitAsync` po przekroczonym czasie tylko zapisuje wpis w logu. Host usuwa też sesję przed stopem, więc po błędzie nie pamięta procesu.

## Acceptance Criteria

- **BUG-01 — Odmowa:** IF po próbie zakończenia proces programu dalej działa, THEN host aplikacji shall zakończyć stop błędem i shall nie wysłać `ProcessExited`.
- **BUG-02 — Nieznany stan:** IF host aplikacji nie może ustalić, czy proces programu się skończył, THEN host aplikacji shall zakończyć stop błędem.
- **BUG-03 — Kafelek zostaje:** IF stop kończy się błędem przy usunięciu albo ukryciu kafelka, THEN MediaStation shall zostawić kafelek i pokazać „Nie udało się zamknąć aplikacji <nazwa>. Spróbuj jeszcze raz.”
- **BUG-04 — Ponowna próba:** WHEN użytkownik ponawia usunięcie albo ukrycie, a program dalej działa, MediaStation shall ponownie spróbować go zakończyć i ponownie zgłosić błąd.
- **BUG-05 — Prawdziwy stan:** WHILE program działa po nieudanym stopie, MediaStation shall nie pokazywać go jako nieuruchomionego.
- **BUG-06 — Jedna instancja:** WHEN użytkownik otwiera kafelek programu, który działa po nieudanym stopie, MediaStation shall nie uruchomić drugiej kopii.
- **BUG-07 — Późniejszy koniec:** WHEN program kończy się po nieudanym stopie, MediaStation shall pokazać kafelek jako nieuruchomiony, a ponowione usunięcie shall się udać.
- **BUG-08 — Oba hosty:** NativeAppHost i MoonlightHost shall spełniać BUG-01 do BUG-07.
- **BUG-09 — Zwykły stop:** WHEN proces programu się kończy, także po odmowie zakończenia części drzewa, host aplikacji shall zgłosić koniec jak dotąd.
- **BUG-10 — Testy regresji:** WHEN biegnie zestaw testów, nowe testy shall padać asercją bez poprawki i przechodzić z poprawką. Przypadki minimum: proces, który odmawia zakończenia; przekroczony czas; proces, którego nie można odczytać; każdy z dwóch hostów; usunięcie i ukrycie w Orchestratorze; ponowna próba.

Weryfikacja:

- Testy czerwone idą przez istniejący `IHostProcess` i zaślepki procesu w testach, więc nie potrzebują nowych typów na bazie. Plan zapisuje nazwy czerwonych testów i komunikaty asercji.
- Żywe punkty: `not-applicable`, powód `live checks off`. Próba z prawdziwym programem administratora na UM760 należy do akceptacji epiki.

## Invariants & Boundaries

- Binding invariants: `INV-5`, `INV-8`
- Must not change: przejęcie procesu (ticket 2.11), limity czasu stopu i budżet stopu przy zamykaniu MediaStation, zamknięcie klienta Moonlight przez `quit`.
- Poza zakresem: stop w BrowserHost (kafelki `web` i `website`), DW-609 (program, który sam uruchamia swoją kopię z prawami administratora).

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-wlasne-kafelki/epic-wlasne-kafelki.md, `E02-REQ-13`
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-25 („Usunięcie i ukrycie”) i AD-10
- deferred work — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-608

## Notes

- Decision (2026-12-27 (auto), Sofia): zmiana obejmuje oba hosty na wspólnej drodze stopu, NativeAppHost i MoonlightHost. MoonlightHost dziedziczy stop z `ProcessAppHost`, więc poprawka tylko dla programów zostawiłaby ten sam błąd w drugim hoście.
- Decision (2026-12-27 (auto), Sofia): ticket bierze źródło w retrospektywie epiki (A1, F1) i należy do tej epiki, nie do backlogu.
- DW-608 wymienia też właściciela okna. Dla programu ze Sklepu właścicielem okna bywa proces Windows, który nie jest programem. Plan rozstrzyga, które procesy to program kafelka.
- Tickety epic-hosty-moonlight zmieniają `MoonlightHost`. Scal `master` do gałęzi ticketu przed merge.
- Sprawdzenie ponad kryteria (ryzyko high): test, że nieudany stop przy zamykaniu MediaStation nie wydłuża zamykania ponad dzisiejszy budżet.
