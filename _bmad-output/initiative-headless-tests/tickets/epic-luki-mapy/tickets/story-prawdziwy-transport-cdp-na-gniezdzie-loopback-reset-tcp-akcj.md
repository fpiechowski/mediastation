---
id: 1
type: story
title: "Prawdziwy transport CDP na gnieździe loopback: reset TCP, akcja evaluate, port bez celu"
parent: epic-luki-mapy
covers: [R2]
after: []
hitl: false
risk: medium
tracker_id: "MED-94"
remote: "nimbalyst://MED-94"
tracker_status: backlog
---

# Prawdziwy transport CDP na gnieździe loopback: reset TCP, akcja evaluate, port bez celu

## Description

Tracer epiki. Zamyka luki `check-browserhost-cdp-reset#4`, `check-browserhost-action#2` i `check-browserhost-reconnect#4` testami xUnit na prawdziwym transporcie WebSocket CDP hosta i serwerze na gnieździe loopback (bez podniesienia uprawnień, bez Edge): (a) reset TCP serwera jest zgłoszony jako zamknięcie transportu; (b) akcja `evaluate` wysłana prawdziwym WebSocketem dociera do serwera i jej odpowiedź wraca do hosta; (c) port, który nasłuchuje, ale nie ma celu: `cdpLost` bez `cdpReconnected` (czas `cdpLost` i stan `Failed` sprawdzają już `BrowserHostTests` i `OrchestratorLoopTests`: test pokazuje tylko brak celu na prawdziwym gnieździe). Pomocnik serwera loopback (`TcpListener`, ręczny handshake WebSocket albo `HttpListener` na porcie 0) idzie do pliku w `tests/MediaStation.Core.Tests/` i służy ticketom 2 i 3.
Decision (2026-12-06 (auto), Sofia): ticket jest pierwszy, bo dotyka najgłębszej warstwy (prawdziwy transport) i buduje pomocnika, którego potrzebują inne; trzy luki to jeden plik testów i jeden pomocnik. Klawisze przez prawdziwy hak (część `action#2`) zostają `live-only` (AD-18: wejście natywne): zmiana pozycji dzieli ją na część `covered` (evaluate) i opis `reason` części żywej; jeśli schemat mapy nie dopuszcza pozycji z dwiema częściami, pozycja dostaje `covered` z `reason` o części żywej, a wpis DW-NEW opisuje resztę.

## Requirements

Verify: (1) Trzy nowe testy xUnit (nazwy w planie) zielone w `dotnet test --filter "Category!=Desktop"` i w inwentarzu bramki. (2) Test reset TCP czerwony, gdy serwer zamyka gniazdo grzecznie zamiast resetu (przypadek ujemny w teście albo w planie: czerwona asercja na starej logice). (3) Wspólny `verify` ticketów 1-6. Pozycje żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-luki-mapy/epic-luki-mapy.md
