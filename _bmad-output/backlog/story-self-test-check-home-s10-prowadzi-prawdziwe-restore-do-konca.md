---
id: 53
type: story
title: "Self-test check-home-s10 prowadzi prawdziwe -Restore do końca"
parent: backlog
covers: []
after: []
assignee: ""
refined: true
hitl: false
risk: low
tracker_id: "MED-167"
remote: "nimbalyst://MED-167"
tracker_status: in-progress
---

# Self-test check-home-s10 prowadzi prawdziwe -Restore do końca

## Description

Źródło: DW-444 (`_bmad-output/initiative-mediastation-mvp/deferred-work.md`). Ticket zamyka DW-444.

Koniec biegu `-Restore` w `tools/check-home-s10.ps1` jest przypięty tylko tekstem źródła i fałszywymi faktami. Zmiana nazwy pola `Skipped` pokazałaby `restore-moonlight PASS` bez hosta Moonlight. Przypadek dziecka z `-Restore -Targets moonlight` i nieosiągalnym hostem nie startuje aplikacji, ale `Invoke-RestoreRun` rzuca `A MediaStation instance is already running`, gdy na maszynie działa jakikolwiek proces MediaStation (np. na UM760 w bramce).

ADR `tools/adr-live-checks-have-no-io-seam.md` pozwala dać szew jednemu checkowi, gdy logiki nie da się wyjąć do czystej funkcji.

Priorytet średni (P2). Kolejność: bez zależności; może biec obok innych ticketów.

Pliki, które ticket zmienia: `tools/check-home-s10.ps1`; `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (wspólny).

## Requirements

Verify: na bieżącej maszynie (zapisz jej nazwę w planie) `pwsh -NoProfile -File tools/check-home-s10.ps1 -SelfTest` zielony w PowerShell 5.1 i 7; plan ma mutację `Skipped` z czerwonym wynikiem; `pwsh -NoProfile -File tools/run-all-check-selftests.ps1`, potem `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop`, oba zielone; `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` raz, w tle, z limitem co najmniej 45 min, `GATE PASS`. Żywe punkty: `not-applicable`, powód `live checks off`.

1. **REQ-01: Prawdziwe -Restore do końca**
   **Given** proces potomny `-Restore -Targets moonlight` z atrapą `-MediaStation`, folderami w katalogu tymczasowym i hostem, którego port nie odpowiada
   **When** biegnie self-test
   **Then** dziecko drukuje jedną linię na każdy krok z `$Steps`, a krok `restore-moonlight` ma `NOT-APPLICABLE no-hardware:moonlight-host`

2. **REQ-02: Działająca aplikacja nie zatrzymuje testu**
   **Given** proces o nazwie `MediaStation` na maszynie
   **When** biegnie ten przypadek
   **Then** wynik jest taki sam; test niczego nie zabija ani nie zmienia w prawdziwej konfiguracji

3. **REQ-03: Żywy bieg dalej odmawia**
   **Given** prawdziwy bieg bez szwu i działająca MediaStation
   **When** check startuje
   **Then** odmowa jest taka sama jak przed zmianą, z przypadkiem w self-teście

4. **REQ-04: Zmiana nazwy pola jest czerwona**
   **Given** mutacja `Skipped` na inną nazwę
   **When** biegnie self-test
   **Then** przypadek jest czerwony

5. **REQ-05: Wpis jest zamknięty**
   **Given** wpis DW-444
   **When** ticket się kończy
   **Then** wpis ma `status: done` z datą, linię `Update` z dowodem i odnośnik do backlog-53

## Boundaries

- Poza ticketem: szew `-Io` w innych checkach (ADR), kroki S10 i `-InjectHome`.
- Must not change: to, co `-Restore` robi w żywym biegu.

## References

- parent — brak (backlog)
- deferred — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-444 (źródło)
- context — tools/adr-live-checks-have-no-io-seam.md
- context — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-22 „Bez szwu `-Io` w żywych checkach”

## Notes

- Decision: szew tylko w tym checku; ADR na to pozwala, więc architektura się nie zmienia (2026-12-23 (auto), Sofia).
- Decision: `hitl: false`; żywe punkty `not-applicable`, powód `live checks off` (2026-12-23 (auto)).
