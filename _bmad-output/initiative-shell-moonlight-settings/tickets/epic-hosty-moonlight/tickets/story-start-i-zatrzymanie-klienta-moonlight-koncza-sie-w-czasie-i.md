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
tracker_id: "MED-207"
remote: "nimbalyst://MED-207"
tracker_status: in-progress
---

# Start i zatrzymanie klienta Moonlight kończą się w czasie i prawdziwym wpisem

## Description

Host Moonlight ma znane, małe wady w starcie i zatrzymaniu. Bilet sesji stoi na tym kodzie, więc wady idą pierwsze.

- **Zakres:** `MoonlightHost`, wspólna baza `ProcessAppHost` (DW-320, DW-391, DW-607; po biletach 2.x tam jest kod rejestracji, adopcji i stopu), `ProcessTreeStop` i opakowanie procesu (`SystemHostProcess`, `IHostProcess`).

## Requirements

- **E03-REQ-22 — Termin startu (DW-304, DW-305):** IF okno strumienia nie powstanie, THEN MoonlightHost shall zgłosić przyczynę przed terminem `Starting`, także gdy diagnostyka trwa dłużej niż zapas.
- **E03-REQ-22 — Pomiar (DW-305):** Wpis `moonlightStartFailed` shall mieć pole `diagnosticsMs`.
- **E03-REQ-22 — Jedna sekcja (DW-320):** IF stop przyjdzie między znalezieniem okna a zgłoszeniem, THEN host shall nie zostawić sesji z oknem, o którym Orchestrator nie wie.
- **E03-REQ-22 — Spóźniony fakt okna (DW-607):** IF proces skończył się przed zgłoszeniem okna z sondy albo ze startu z adopcją, THEN host shall nie wysłać `AppWindowAttached` po `ProcessExited`.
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
| DW-607 | proces kończy się między sondą okna a zgłoszeniem | brak `AppWindowAttached` po `ProcessExited` | test z szwem, hosty `moonlight` i `native` |
| DW-385, DW-387, DW-389, DW-391 | krótki termin, wyjątek, martwy proces | `ProcessExited`, właściwy etap, zwolnione uchwyty | host z zaślepkami |

Verify: Testy .NET bez `Desktop` przechodzą; plan podaje nazwy czerwonych testów i komunikaty asercji. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: akceptacja epiki.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/epic-hosty-moonlight.md, sekcja Requirements
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-10, AD-30)
- deferred work — _bmad-output/initiative-mediastation-mvp/deferred-work.md (DW-304, DW-305, DW-320, DW-385, DW-387, DW-389, DW-391, DW-607)

## Notes

- Po buildzie oznacz zamknięte wpisy DW w `deferred-work.md`.
- Poza biletem: DW-608 i DW-609 (program `native` z prawami administratora, backlog). Poprawka DW-387 nie zmienia tego, co Stop mówi o procesie, którego Windows nie pozwala zabić.
- Otwarte bilety 2.7 i 2.8 (`epic-wlasne-kafelki`): 2.7 może zmieniać `ProcessAppHost`, `NativeAppHost` i `CompositionRoot`, a 2.8 `Hosts/Browser`, który też używa `IHostProcess`. Zwalnianie procesu (DW-391) nie zmienia `Hosts/Browser`.
- AD, które bilet buduje: dopisz `[zbudowane, ticket <ref>, <data> (auto)]` przy zbudowanym punkcie reguły.
