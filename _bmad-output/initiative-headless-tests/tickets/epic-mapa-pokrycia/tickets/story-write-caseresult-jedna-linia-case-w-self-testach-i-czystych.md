---
id: 4
type: story
title: "Write-CaseResult: jedna linia CASE w self-testach i czystych checkach"
parent: epic-mapa-pokrycia
covers: [R1]
after: [3]
hitl: false
risk: medium
tracker_id: "MED-48"
remote: "nimbalyst://MED-48"
tracker_status: done
---

# Write-CaseResult: jedna linia CASE w self-testach i czystych checkach

## Description

Wprowadza funkcję `Write-CaseResult` w `tools/MediaStation.Checks.psm1`: wypisuje `CASE PASS|FAIL|SKIP <przypadek>` (AD-20, „Self-testy”). Zamienia nią dzisiejsze formaty linii przypadków (`ok <przypadek>`, `PASS <nazwa>`) w 7 czystych checkach z tabeli bramki (`check-checks-module`, `check-run-entries`, `check-dpad-verdict`, `check-watch-keys-prompt`, `check-dpad-title-steps`, `check-dpad-login-step`, `check-log-append`) i w samej funkcji pomocniczej self-testów, jeśli taka istnieje. Zmienia format linii, nie to, co przypadek sprawdza ani jego wynik. Self-testy żywych checków przechodzą na `Write-CaseResult` w ticketach 7–19, razem z krokami tego checku. `tools/run-all-check-selftests.ps1` zostaje wejściem self-testów i działa z linią `CASE` i ze starymi formatami (okres przejściowy). Przypadek `SKIP` pisze się tylko z powodem (`-NoDesktop`, `deferred DW-409`).
Decision (2026-12-03 (auto), Sofia): migracja formatu leży w tickecie checku (7–19), a nie w osobnym tickecie „wszystkie self-testy”, bo ten sam plik zmienia też protokół kroków, a dwa tickety w jednym pliku nie mogą biec równolegle.

## Requirements

Verify: (1) Przypadki `Write-CaseResult` w self-teście modułu: forma `PASS`, `FAIL`, `SKIP` z powodem, `SKIP` bez powodu daje błąd. (2) Siedem czystych checków z tabeli bramki w 5.1 i w pwsh: każdy przypadek ma dokładnie jedną linię `CASE ...`, liczba przypadków równa liczbie sprzed zmiany (liczby przed i po są w planie). (3) `tools/run-all-check-selftests.ps1` zielone w obu edycjach. (4) `dotnet test --filter "Category!=Desktop"` i bramka zielone. Żywe pozycje: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia.md
