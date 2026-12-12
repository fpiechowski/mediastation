---
id: 9
type: story
title: "Pozycje M3 i install#6 sprawdzają produkt, nie kopię (retro R1)"
parent: epic-luki-mapy
covers: [R2]
after: [8]
hitl: false
risk: medium
tracker_id: "MED-134"
remote: "nimbalyst://MED-134"
tracker_status: in-progress
---

# Pozycje M3 i install#6 sprawdzają produkt, nie kopię (retro R1)

## Description

Remediacja retro epic-luki-mapy (R1; ustalenia D1, D2, D5). Pozycje `check-moonlight-host#M3` i `check-install#6` mają status `covered`, ale ich testy sprawdzają kopię, nie produkt. (a) M3: `MoonlightHostTests` woła `MoonlightCli.HostEnabledFields` wprost; żaden test nie uruchamia `CreateMoonlightHost` w `src/MediaStation.App/CompositionRoot.cs` (wiersz ok. 684), więc `null` zamiast `config.Settings.MoonlightExe` zostawia testy zielone. Dodać szew `internal` w `CompositionRoot` (bierze `LoadedConfig` i `log`) i test przez niego, albo regułę źródłową, że `CompositionRoot` loguje wpis `moonlightHostEnabled` tylko przez `HostEnabledFields` z `config.Settings.MoonlightExe`. Bez zmiany działania produktu. (b) install#6: `tests/MediaStation.App.Tests/SupervisorStandIn.cs` (wiersze ok. 95-103) kopiuje ciało prywatnego `SuperviseMode.ProcessChildLauncher` w `src/MediaStation.App/Supervise/SuperviseMode.cs`. Zrobić `ProcessChildLauncher` `internal` i użyć go w `SupervisorStandIn` zamiast kopii (zmiana widoczności, bez zmiany działania). (c) `SupervisorKillTests` czyta procesy raz po `Task.Delay(QuietWindow)`; ma czytać je przez całe okno ciszy (np. co 250 ms). (d) `EndAsync` łapie też `Win32Exception` i `FailException`, a `GetProcessById` sprawdza obraz i czas startu (ponowne użycie pid). (e) `reason` obu pozycji w `tools/coverage-map.json` mówi dokładnie, co test sprawdza (zmiana `reason`, nie listy `tests`, chyba że nazwa testu się zmienia).
Pliki: `src/MediaStation.App/CompositionRoot.cs`, `src/MediaStation.App/Supervise/SuperviseMode.cs`, `tests/MediaStation.App.Tests/SupervisorStandIn.cs`, `tests/MediaStation.App.Tests/SupervisorKillTests.cs`, `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` (albo nowy plik testów szwu), `tools/coverage-map.json`.
Decision (2026-12-12 (auto), Epic Lead, Sofia): R1 idzie jako ticket 5.9 przed odbiorem użytkownika. Ticket wzmacnia dowód pozycji `covered`, które już są w mapie; nie dodaje i nie usuwa pozycji, zmienia tylko `reason` (albo `tests`, gdy zmienia się nazwa testu). Granice epiki bez zmian. Zmiana `src/` to wyjątek jak w 5.6: tylko szew i widoczność, bez zmiany działania.
Decision (2026-12-12 (auto), Sofia): tickety 5.9 i 5.10 zmieniają `tools/coverage-map.json`, więc biegną jeden po drugim (5.10 po 5.9).

## Requirements

Verify: (1) Mutacja w kopii roboczej: `null` zamiast `config.Settings.MoonlightExe` w `CompositionRoot.cs` daje czerwony test M3 (nazwa testu i komunikat asercji w planie). (2) Mutacja launchera produktu (dziecko kończy się razem z nadzorcą, np. job object z kill-on-close) daje czerwony test install#6. (3) Odczyt procesów obejmuje całe okno ciszy; test sprawdza co najmniej dwa odczyty. (4) `EndAsync` kończy pętlę sprzątania także po `Win32Exception` i `FailException`; `GetProcessById` sprawdza obraz i czas startu. (5) `reason` obu pozycji mapy zgodny z tym, co test sprawdza. (6) `dotnet test --filter "Category!=Desktop"` zielone; `GATE PASS`, `MAP ... gap=0`; test mapy zielony. Pozycje żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-luki-mapy/epic-luki-mapy.md
