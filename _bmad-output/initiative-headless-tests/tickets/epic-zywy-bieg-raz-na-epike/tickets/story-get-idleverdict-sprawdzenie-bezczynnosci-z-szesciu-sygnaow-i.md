---
id: 10
type: story
title: "Get-IdleVerdict: sprawdzenie bezczynności z sześciu sygnałów i konfig maszyny"
parent: epic-zywy-bieg-raz-na-epike
covers: [R4]
after: ["MED-121"]
hitl: false
risk: high
tracker_id: "MED-122"
remote: "nimbalyst://MED-122"
tracker_status: backlog
---

# Get-IdleVerdict: sprawdzenie bezczynności z sześciu sygnałów i konfig maszyny

## Description

Done when 2; AD-21 („Sprawdzenie bezczynności”, „Config maszyny”); R4. Jedna funkcja w `tools/MediaStation.Checks.psm1`: `Get-IdleVerdict` jako czysta decyzja na faktach, a cienki odczyt Win32 obok (`GetLastInputInfo`, `SHQueryUserNotificationState`, `XInputGetState` w oknie 60 s, `CallNtPowerInformation` z `ES_DISPLAY_REQUIRED`, lista procesów, `Get-ForegroundLockState`). Maszyna jest bezczynna tylko, gdy potwierdzają to wszystkie sygnały: `input` (brak wejścia od progu; domyślnie 30 min), `notification` (wartości 5 i 6 są bezczynne; 2, 3, 4 i 7 to `busy`; 1 to `could-not-run` z powodem `locked` dla L5 i L7), `xinput` (zmiana `dwPacketNumber` w slotach 0-3 to `busy`), `display-required`, `process` (proces z listy maszyny; host streamu gier liczy się tylko przy aktywnej sesji klienta), `lock` (`free` albo `dead`; między pozycjami pomijany). Sygnał, którego nie da się odczytać, daje `busy`. Wynik ma pola wpisu `idleVerdict`: `idle`, `reasons`, `inputIdleS`, `notificationState`, `xinput`, `displayRequired`, `processes`. Config maszyny (seed: `tools/live-run.config.json`, w repo, sekcja na `COMPUTERNAME`): próg `input`, lista procesów, sposób wykrycia sesji streamu; sekcja ALDER jest wypełniona, UM760 ma `process` = `busy` (MediaStation w autostarcie). Ustawienia nocy na ALDER (sen, wygaszacz, blokada) to decyzja użytkownika, nie tego wpisu (Notes epiki). Builder mierzy na ALDER, czy odczyt `display-required` działa bez uprawnień administratora, tylko przez odczyt `CallNtPowerInformation` (nie jest to żywy check); wynik pomiaru idzie do planu. Przypadki w `check-checks-module.ps1` w tabeli bramki (nie pulpit), więc test bezczynności jest w bramce.
Pliki: `tools/MediaStation.Checks.psm1`, `tools/check-checks-module.ps1`, nowe `tools/live-run.config.json`, w razie potrzeby `tools/coverage-map.schema.md` (nie).
Recheck przy epic 5: przypadki dopisuj obok istniejących; nie zmieniaj liczb `CASE` innych przypadków.

## Requirements

Verify: (1) Tabela przypadków (obie edycje): każdy sygnał osobno `busy` przy złej wartości i `idle` przy dobrej; wszystkie sygnały dobre daje `idle`; `QUNS_NOT_PRESENT` daje `could-not-run locked`; sygnał nieczytelny daje `busy`; host streamu bez aktywnej sesji nie daje `busy`; `lock` pomijany między pozycjami. (2) Wynik ma wszystkie pola `idleVerdict`. (3) Przypadek ujemny: usunięcie jednego sygnału z decyzji daje czerwień właściwego przypadku. (4) Wspólny `verify` epiki.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike.md
