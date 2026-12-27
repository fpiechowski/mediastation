---
id: 5
type: story
title: "Ekran błędu konfiguracji działa także przy nieczytelnym pliku próby"
parent: epic-pilot-wersja-i-naprawa
covers: [E04-REQ-21]
okrs: [OKR-1]
invariants: [INV-7, INV-8]
after: [4]
hitl: false
risk: medium
tracker_id: "MED-237"
remote: "nimbalyst://MED-237"
tracker_status: backlog
---

# Ekran błędu konfiguracji działa także przy nieczytelnym pliku próby

## Description

Przy nieczytelnym pliku próby przyciski ekranu błędu konfiguracji działają jak poza okresem próbnym, a blokuje je tylko czytelny plik próby tej wersji (E04-REQ-21; AD-24, „Plik próby a akcje z ekranu błędu”). Zapis preferences.json zachowuje swoją regułę. Zamyka DW-635.

## Requirements

Verify: Test Orchestratora dla restore, startOver i retry przy nieczytelnym pliku próby (operacja rusza, kod 19) i przy pliku próby tej wersji (nic się nie dzieje); ReadinessGateTests bez zmian.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-pilot-wersja-i-naprawa/epic-pilot-wersja-i-naprawa.md
