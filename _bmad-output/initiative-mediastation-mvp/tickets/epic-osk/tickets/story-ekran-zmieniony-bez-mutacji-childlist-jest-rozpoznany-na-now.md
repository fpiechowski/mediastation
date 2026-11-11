---
id: 12
type: story
title: "Ekran zmieniony bez mutacji `childList` jest rozpoznany na nowo"
parent: epic-osk
covers: [R13]
after: []
hitl: false
risk: low
---

# Ekran zmieniony bez mutacji `childList` jest rozpoznany na nowo

## Description

DW-84 (R13), klauzula R5 epiki 12 „także bez mutacji `childList`”, która została bez pokrycia (retro epic-netflix-stabilization, A3): dziś sprawdzenie ekranu budzi tylko obserwator `childList` + `subtree` w `web/page/runtime/screen.ts`, a `onTick` drivera Netflixa nie woła `recognizeScreen`, więc zmiana samego adresu, klasy albo tekstu w miejscu może zostawić hostowi stary ekran, a `error` nie przejść w `limit`. Zmiana sprawia, że taka zmiana też budzi sprawdzenie (sprawdzenie z ticku runtime; obserwator `attributes` AD-6 odrzuca, bo na `/watch` budzą go pasek postępu i napisy, więc zmiana konfiguracji obserwatora idzie tylko przez architekturę), bez nowego komunikatu AD-7 i bez zmiany reguły wysyłki `screen` w AD-6 poza opisem kodu, który budowa poprawia sama („Zmiana AD w budowie”). Wyszukiwarka OSK pracuje na tym samym ekranie `search`. Prawdziwy `limit` zostaje obserwacją odbioru na UM760 (DW-86).

## Requirements

Verify: Vitest (`npm test` w `web/`) pokrywa przejście na `search` i z `error` na `limit` bez mutacji `childList` (sam adres, sama klasa, sam tekst w miejscu) oraz brak drugiego `screen` przy tej samej parze `name` + `root`; istniejące testy rozpoznania ekranu przechodzą bez zmian. Na bieżącej maszynie `tools/check-netflix-dpad.ps1` i `tools/check-netflix-pause.ps1` są bramkami regresji jak we wpisie 4, z notą o obserwacjach DW-126, DW-146, DW-147, DW-150–DW-152, DW-154, DW-156 i DW-165; bez sesji Netflixa nie dotyczy z powodem.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md
- deferred-work.md, DW-84, DW-86
- architecture-mediastation/architecture-mediastation.md, AD-6 (rozpoznanie ekranu, „Wyjątki haków”), AD-7 (`screen`)
- epic-netflix-stabilization/epic-netflix-stabilization.md, R5, Notes (Closure check, retro A3)
