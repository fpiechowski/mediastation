---
id: 2
type: story
title: "MediaStation.exe rejestruje, zamyka i uruchamia instalację, a ponowna instalacja nie włącza startu z Windows"
parent: epic-instalator
covers: [E06-REQ-01, E06-REQ-02, E06-REQ-03, E06-REQ-04, E06-REQ-05, E06-REQ-16]
okrs: [OKR-3]
invariants: [INV-5, INV-7, INV-8]
after: []
refined: true
hitl: false
risk: high
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
tracker_id: "MED-232"
remote: "nimbalyst://MED-232"
tracker_status: in-progress
---

# MediaStation.exe rejestruje, zamyka i uruchamia instalację, a ponowna instalacja nie włącza startu z Windows

## Description

`MediaStation.exe` przejmuje reguły instalacji. Dostaje tryby `--register`, `--shutdown` i `--launch` (AD-32), a `tools/install.ps1` woła te same tryby. Instalator z biletu 6.4 wywołuje je i czyta ich kody wyjścia. Bilet 6.3 używa `--shutdown`. Bilet zamyka DW-597.

## Requirements

- **E06-REQ-01 — Rejestracja:** WHEN MediaStation.exe dostaje `--register`, MediaStation shall utworzyć brakujące katalogi danych i zapisać `install.json`.
- **E06-REQ-01 — Wpis i skrót:** WHEN `--register` działa dla domyślnego folderu i zadania `MediaStation`, MediaStation shall zapisać wpis „Aplikacje” w `HKCU` i skrót w menu Start z `--launch`.
- **E06-REQ-01 — Zadanie na końcu:** IF krok przed zadaniem się nie uda, THEN MediaStation shall zostawić zadanie bez zmian i skończyć się kodem `RegisterFailed` (22).
- **E06-REQ-02 — Porównanie:** WHEN MediaStation.exe dostaje `--register --check` i zadanie wskazuje nowszą wersję, MediaStation shall skończyć się kodem `NewerInstalled` (20) bez żadnej zmiany.
- **E06-REQ-03 — Zamykanie:** WHEN MediaStation.exe dostaje `--shutdown`, MediaStation shall ustawić `Local\MediaStation.Shutdown`, a supervisor i aplikacja shall skończyć się bez wznowienia.
- **E06-REQ-03 — Zabicie po 15 s:** IF procesy z folderu instalacji żyją po 15 s, THEN MediaStation shall zabić najpierw supervisory, potem aplikację.
- **E06-REQ-03 — Porażka:** IF proces nadal żyje, THEN MediaStation shall skończyć się kodem `ShutdownFailed` (21).
- **E06-REQ-04 — Zachowanie wyboru:** WHEN `--register` biegnie bez `--autostart` i zadanie ma wyzwalacz „at logon”, MediaStation shall zachować jego `Enabled` (DW-597).
- **E06-REQ-04 — Pierwsza instalacja i życzenie:** WHEN zadania nie ma, MediaStation shall włączyć start z Windows, a `--autostart on|off` shall ustawić podaną wartość.
- **E06-REQ-05 — Po aktualizacji:** WHEN nowa wersja jest pierwszy raz gotowa, MediaStation shall poprawić `DisplayVersion`, ścieżkę exe i cel skrótu tylko dla domyślnej instalacji.
- **E06-REQ-05 — Błąd wpisu:** IF poprawka się nie uda, THEN MediaStation shall zapisać `warn arpUpdateFailed` i startować dalej.
- **E06-REQ-16 — Skrypt:** MediaStation shall rejestrować instalację z `tools/install.ps1` przez `--register` z rozpakowanej wersji.

## Invariants & Boundaries

- Binding invariants: `INV-5` (domownicy), `INV-7` (wartości techniczne), `INV-8` (reszta kontraktu MVP)
- Must not change: handoff aktualizacji przepina tylko akcję zadania; `--supervise`, `--check-config` i kody wyjścia sprzed tego biletu.
- Poza biletem: `--unregister` (6.3), okno instalatora (6.4).

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E06-REQ-01 | świeży folder | katalogi, `install.json`, wpis, skrót, zadanie zapisane ostatnie | test L1 na folderze tymczasowym, zaślepce zadania i szwie rejestru |
| E06-REQ-01 | błąd zapisu `install.json` | kod 22, zadanie bez zmian | test L1 |
| E06-REQ-02 | zadanie z nowszą wersją | kod 20, zero zapisów | test L1 |
| E06-REQ-03 | proces kończy się po evencie; proces nie reaguje | brak wznowienia; zabicie po 15 s ze sztucznym czasem; kod 21 | testy supervisora i trybu z zaślepką procesów |
| E06-REQ-04 (DW-597) | zadanie z wyłączonym wyzwalaczem, ponowna instalacja | wyzwalacz zostaje wyłączony | test na atrapie Harmonogramu, czerwony na starej logice `install.ps1` |
| E06-REQ-05 | nowa wersja gotowa; błąd rejestru | poprawiony wpis; `arpUpdateFailed` | test App ze szwem rejestru |
| E06-REQ-16 | `install.ps1` z paczką testową | skrypt woła `--register` | `InstallScriptTests` |

Verify: na folderze tymczasowym `install.ps1` z wyłączonym wcześniej startem zostawia go wyłączonym.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-instalator/epic-instalator.md, sekcja Requirements
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-32, AD-17, AD-18, AD-24)
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#instalator

## Notes

- Żaden test nie zmienia prawdziwego zadania, rejestru ani skrótu na ALDER.
- Po zmianie oznacz DW-597 jako zamknięty w `deferred-work.md`.
- Te same pliki zmieniają bilety 4.1, 4.2 i 4.4 (supervisor, `ExitCode.cs`, `CompositionRoot.cs`). Bilet scalany później dopasowuje się.
- Kontrola ponad kryteria (ryzyko `high`): przegląd, że żadna ścieżka `--shutdown` nie może zabić procesu spoza folderu instalacji.
