---
id: 11
type: story
title: "Refactor sweep"
parent: epic-osk
covers: []
after: [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 12]
hitl: false
risk: medium
---

# Refactor sweep

## Description

Cleanup po wpisach 1–10 i 12, wyłącznie z odroczonych pozycji i findings review, z zamkniętą listą ID ustaloną na początku pracy. Na liście od replanu 2026-11-11 (auto): DW-137 (remediacja epic-netflix-dpad, retro A14) oraz odroczenia epic-netflix-stabilization: DW-167, DW-180, DW-182, DW-184, DW-185, DW-186, DW-202, DW-210, DW-211, DW-212, DW-213, DW-214 i DW-217; od replanu 2026-11-13 (auto) także DW-224 (szew dla `GamepadPoller` i `RawInputReader`, z przeglądu 8.2) i DW-225 (luki runnera spike'a 8.1, którego wpis 4 nie używa). DW-138, DW-139, DW-141 i DW-143 zamknął sweep 12.10 (2026-11-10), więc z listy wypadły. DW-217 obejmuje też komentarze `BrowserHost.Transport.cs:290-291` i `OrchestratorLoop.cs:210-211`, które liczą `processExited` i `appStateChanged` do `failed` jako własny wpis awarii (AD-14, „Ślad” `closeResolved`, brzmienie z 2026-11-11), bez zmiany poziomu tych wpisów (to budowa DW-175 w epic-deploy-resilience), a komentarze o `adoptionPending` wymieniają wszystkie komendy `SendPage*`, z `SendPageOsk` włącznie (AD-14, „Okno adopcji”). Wydzielenie panelu z `driver.ts` (DW-212) stosuje reguły drivera z AD-6 bez zmiany zachowania. Do listy należy też decyzja o wspólnym helperze pompy w tle (DW-25), gdy wpis 7 dał trzecią pompę. Scope wypchnięty z innej story staje się nowym wpisem.

## Requirements

Verify: Każda pozycja listy ma dowód wykonania albo uzasadnienie odrzucenia, a wpis rejestru dostaje `Update` z wynikiem; `dotnet test`, `dotnet build` i `npm test` przechodzą bez zmiany zachowania, a samotesty z `merge_checks` (`-SelfTest` kontroli pauzy i `check-home-s10.ps1` w PowerShell 5.1 i 7) kończą się kodem 0. Na bieżącej maszynie `tools/check-osk-netflix.ps1`, `tools/check-netflix-dpad.ps1` (kroki 1–17) i `tools/check-netflix-pause.ps1` kończą się kodem 0, z tymi samymi regułami wyłączenia i „nie dotyczy” co we wpisie 4 i notą o obserwacjach DW-126, DW-146, DW-147, DW-150–DW-152, DW-154, DW-156 i DW-165.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md
- epic-osk/epic-osk.md, Notes
- epic-netflix-dpad/epic-netflix-dpad-retrospective.md, A14
- epic-netflix-stabilization/epic-netflix-stabilization.md, Notes (zamknięcie 2026-11-11)
- architecture-mediastation/architecture-mediastation.md, AD-6, AD-14 („Okno adopcji”, „Ślad”)
- deferred-work.md, wpisy z `source_spec` tej epiki oraz DW-137, DW-167, DW-180, DW-182, DW-184, DW-185, DW-186, DW-202, DW-210, DW-211, DW-212, DW-213, DW-214, DW-217, DW-224, DW-225

## Notes

- Decyzja (2026-11-13 (auto), Sofia, replan po 8.1, 8.3 i 8.12, ran on UM760): lista sweepu dostała DW-224 i DW-225; bramki według reguły wpisu 4.
