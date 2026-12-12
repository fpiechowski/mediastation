---
id: 8
type: story
title: "Skrypt rejestrujący zadanie MediaStation-DriftProbe (bez rejestracji na ALDER)"
parent: epic-nocna-sonda-dryfu
covers: [R4]
after: ["MED-142"]
hitl: false
risk: medium
tracker_id: "MED-143"
remote: "nimbalyst://MED-143"
tracker_status: backlog
---

# Skrypt rejestrujący zadanie MediaStation-DriftProbe (bez rejestracji na ALDER)

## Description

AD-23 („Wyzwalacz”); Done when 2; R4. Nowy skrypt (seed: `tools/register-drift-probe-task.ps1`, z `[switch]$SelfTest`), który buduje i, na wyraźne polecenie człowieka (`-Register`), rejestruje zadanie Task Scheduler `MediaStation-DriftProbe` na maszynie agenta. Nigdy `tools/install.ps1` i nigdy `MediaStation-PauseMeasure`. Ustawienia zadania: „tylko gdy użytkownik jest zalogowany” (`LogonType Interactive`), jeden wyzwalacz dzienny o godzinie z `windowStart` w `tools/drift-probe.config.json` (wpis 6; bez okna skrypt odmawia z `no-window`: okno wyznacza pomiar, wpis 9), bez `WakeToRun`, bez `StartWhenAvailable`, `ExecutionTimeLimit` ustawiony (wartość w config; seed 2 h), bez ponowień. Akcja: `powershell.exe -NoProfile -File tools/live-run.ps1 -Trigger probe` z katalogu repo głównego checkoutu, nic więcej (jedna pozycja, wpis 7). Skrypt bez `-Register` drukuje definicję i kończy; `-Unregister` usuwa tylko to zadanie. `-SelfTest` buduje definicję w pamięci (obiekty `New-ScheduledTask*` bez `Register-ScheduledTask`) i sprawdza każde ustawienie; jest to self-test, nie rejestracja. Agent NIE rejestruje zadania na ALDER: to czeka na decyzję użytkownika o ustawieniach nocy (sen, wygaszacz, blokada) i na okno z pomiaru (Notes epiki). Wpis dopisuje do planu, że nie zarejestrowano. Opis zadania nie podaje danych konta ani nazwy profilu.
Pliki: nowy `tools/register-drift-probe-task.ps1`, w razie potrzeby wpis w `tools/run-all-check-selftests.ps1` (sprawdź, czy jest wykryty).
Recheck przy epic 5: brak; sprawdź, czy skrypt jest wykryty przez krok `selftests` bramki.

## Requirements

Verify: (1) `-SelfTest` zielony w obu edycjach (5.1 i 7): definicja ma `LogonType Interactive`, brak `WakeToRun`, brak `StartWhenAvailable`, `ExecutionTimeLimit` niezerowy, jeden wyzwalacz dzienny o godzinie z config, akcję z `-Trigger probe`; przypadek ujemny: definicja z `WakeToRun` albo z `StartWhenAvailable` czerwieni self-test. (2) Skrypt bez `-Register` nic nie rejestruje (asercja: `Get-ScheduledTask -TaskName MediaStation-DriftProbe` nic nie znajduje po biegu); bez okna w config odmawia `no-window`. (3) `grep`: skrypt nie zawiera `install.ps1` ani `PauseMeasure`. (4) W planie: zadanie nie jest zarejestrowane na ALDER (komenda sprawdzająca i jej wynik). (5) Wspólny `verify` epiki.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-nocna-sonda-dryfu/epic-nocna-sonda-dryfu.md
