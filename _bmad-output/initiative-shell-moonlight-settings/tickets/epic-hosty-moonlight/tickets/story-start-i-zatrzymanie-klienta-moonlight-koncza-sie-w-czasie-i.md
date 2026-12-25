---
id: 5
type: story
title: "Start i zatrzymanie klienta Moonlight kończą się w czasie i prawdziwym wpisem"
parent: epic-hosty-moonlight
covers: [E03-REQ-22]
invariants: [INV-5, INV-7, INV-8]
after: []
hitl: false
risk: medium
refined: true
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
tracker_id: "MED-209"
remote: "nimbalyst://MED-209"
tracker_status: backlog
---

# Start i zatrzymanie klienta Moonlight kończą się w czasie i prawdziwym wpisem

## Description

Host Moonlight ma znane, małe wady w starcie i zatrzymaniu. Bilet sesji stoi na tym kodzie, więc wady idą pierwsze.

- **Zakres:** `MoonlightHost`, `NativeAppHost` (DW-320), opakowanie procesu hosta.

## Requirements

- **E03-REQ-22 — Termin startu (DW-304, DW-305):** IF okno strumienia nie powstanie, THEN MoonlightHost shall zgłosić przyczynę przed terminem `Starting`, także gdy diagnostyka trwa dłużej niż zapas.
- **E03-REQ-22 — Pomiar (DW-305):** Wpis `moonlightStartFailed` shall mieć pole `diagnosticsMs`.
- **E03-REQ-22 — Jedna sekcja (DW-320):** IF stop przyjdzie między znalezieniem okna a zgłoszeniem, THEN host shall nie zostawić sesji z oknem, o którym Orchestrator nie wie.
- **E03-REQ-22 — Termin stopu (DW-385):** WHEN `stoppingTimeout` jest krótszy niż budżet zamknięcia, host shall skrócić czekanie tak, że zgłosi `ProcessExited` przed terminem.
- **E03-REQ-22 — Stara konfiguracja (DW-385):** MediaStation shall nadal przyjmować każdy `stoppingTimeout`, który przyjmuje dziś.
- **E03-REQ-22 — Drzewo procesów (DW-387):** IF zabicie drzewa rzuci `AggregateException`, THEN host shall dokończyć Stop i zgłosić `ProcessExited`.
- **E03-REQ-22 — Prawdziwy etap (DW-389):** IF proces klienta nie żyje w chwili Stop, THEN `appStopped` shall nie mieć etapu `quit`.
- **E03-REQ-22 — Uchwyty (DW-391):** Host shall zwalniać obiekt procesu `quit` i odrzuconego kandydata adopcji.

## Invariants & Boundaries

- Binding invariants: `INV-5`, `INV-7`, `INV-8`
- Klucz klienta, adresy i nazwy komputerów nie trafiają do logu ani do fixture'ów w repo (`E03-REQ-05`).
- Must not change: pliki techniczne `apps.json`, `input.json`, `settings.json`; MediaStation niczego nie zapisuje w danych Moonlight.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| DW-304, DW-305 | `startingTimeout` 1–2 i wolna diagnostyka | przyczyna przed terminem, jeden `warn` | host, sztuczny czas |
| DW-320 | stop w oknie między polem a zgłoszeniem | spójny stan | test z szwem |
| DW-385, DW-387, DW-389, DW-391 | krótki termin, wyjątek, martwy proces | `ProcessExited`, właściwy etap, zwolnione uchwyty | host z zaślepkami |

Verify: Testy .NET bez `Desktop` przechodzą; plan podaje nazwy czerwonych testów i komunikaty asercji. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: akceptacja epiki.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/epic-hosty-moonlight.md, sekcja Requirements
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-10, AD-30)
- deferred work — _bmad-output/initiative-mediastation-mvp/deferred-work.md (DW-304, DW-305, DW-320, DW-385, DW-387, DW-389, DW-391)

## Notes

- Po buildzie oznacz zamknięte wpisy DW w `deferred-work.md`.
- AD, które bilet buduje: dopisz `[zbudowane, ticket <ref>, <data> (auto)]` przy zbudowanym punkcie reguły.
