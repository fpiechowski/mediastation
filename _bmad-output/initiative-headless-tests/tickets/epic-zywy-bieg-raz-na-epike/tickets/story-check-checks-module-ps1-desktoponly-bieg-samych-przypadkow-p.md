---
id: 14
type: story
title: "check-checks-module.ps1 -DesktopOnly: bieg samych przypadków pulpitu (źródło wyniku L5)"
parent: epic-zywy-bieg-raz-na-epike
covers: [R4]
after: ["MED-125"]
hitl: false
risk: medium
tracker_id: "MED-126"
remote: "nimbalyst://MED-126"
tracker_status: backlog
---

# check-checks-module.ps1 -DesktopOnly: bieg samych przypadków pulpitu (źródło wyniku L5)

## Description

AD-22 („Żywy bieg epiki”, wynik L5); Notes epiki 2026-12-03. Przełącznik `-DesktopOnly` w `tools/check-checks-module.ps1` jest odwrotnością `-NoDesktop` (z epic-mapa-pokrycia): biegnie tylko lista `$desktopCases` (okno WinForms, zrzut ekranu), drukuje linie `CASE` (`Write-CaseResult`) i liczniki; nie biegną przypadki Edge headless (te są w każdym biegu) ani przypadki nie-pulpitowe. `-DesktopOnly` razem z `-NoDesktop` albo `-EdgeOnly` jest odmówione jedną linią z powodem, kod 1, bez linii `CASE` (jak odmowa `-EdgeOnly -NoDesktop`). Reguła AST rozszerza `Get-NoDesktopBranchProblems`: każdy przypadek z `$desktopCases` biegnie w gałęzi, którą `-DesktopOnly` wybiera, a żaden inny nie. Pomoc skryptu i `coverage-map.schema.md` („Desktop cases of a check”) opisują `-DesktopOnly`. Przypadki pulpitu NIE biegną w buildzie ani w bramce (okno i zrzut): test sprawdza przełącznik na fałszywych źródłach (AST) i odmowy w dziecku, które kończy się przed pierwszym oknem. `check-checks-module.ps1` nadal nie deklaruje `$Steps`.
Pliki: `tools/check-checks-module.ps1`, `tools/coverage-map.schema.md`.
Recheck (epic 5 scalona): `check-checks-module.ps1` zmieniły 5.2, 5.5, 5.7 i 5.10; nie dotykaj ich przypadków, w tym `fetch-interceptor-live-lets-another-origin-through`. `param` skryptu ma dziś `$NoDesktop` i `$EdgeOnly`; liczba `$desktopCases` i `NODESKTOP excluded=<n>` zmieniają się z `master`, nie wpisuj liczb do testu.

## Requirements

Verify: (1) Przypadki bramki: `-DesktopOnly -NoDesktop` i `-DesktopOnly -EdgeOnly` są odmówione (kod 1, powód, brak `CASE`); reguła AST na krótkich źródłach znajduje przypadek `$desktopCases` poza gałęzią `-DesktopOnly` i przypadek spoza listy w niej. (2) `-NoDesktop` nadal zielony w obu edycjach, `NODESKTOP excluded=<n>` bez zmiany semantyki. (3) Wspólny `verify` epiki; w planie zapis: przypadki pulpitu z `-DesktopOnly` nie biegną w buildzie.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike.md
