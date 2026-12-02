---
id: 8
type: story
title: ".github/workflows/ci.yml: bramka przy każdym pushu i PR"
parent: epic-bramka-i-ci
covers: [R7]
after: [4, 5, 6]
hitl: false
risk: medium
tracker_id: "MED-33"
remote: "nimbalyst://MED-33"
tracker_status: backlog
---

# .github/workflows/ci.yml: bramka przy każdym pushu i PR

## Description

Dodaje `.github/workflows/ci.yml` według AD-20 i ADR-B (AD-18): wyzwalacze `push` z `branches: ['**']` (bez tagów) i `pull_request`; jeden job na `windows-latest`; `permissions: contents: read`; bez sekretów, `schedule`, artefaktów i kroku z kontem; akcje tylko z listy `release.yml` (`actions/checkout`, `actions/setup-dotnet`, `actions/setup-node`, te same wersje); kroki: checkout, setup .NET (`global.json`), setup Node (`24`, cache `web/package-lock.json`), wypisanie wersji Edge z obrazu runnera (nie startuje go), `./tools/run-gates.ps1` w `pwsh`.
Test w `MediaStation.Core.Tests` (nowy `CiWorkflowTests`, wzór `ReleaseWorkflowTests`): trigger push wszystkich gałęzi bez tagów i PR; `windows-latest`; tylko `contents: read`; brak `secrets.`, `schedule`, `upload-artifact`; trzy akcje z listy; wywołanie `tools/run-gates.ps1`.
Decision (2026-12-02 (auto), Sofia): bieg workflow na GitHubie wymaga pushu, a build go nie robi; zielony bieg na `master` (Done when 3) sprawdza użytkownik w odbiorze po scaleniu. Dowód ticketu to test statyczny i lokalny bieg bramki.

## Requirements

Verify: (1) `dotnet test --filter "Category!=Desktop"` zielone; `CiWorkflowTests` wśród wykonanych, w tym czerwone asercje na kopii workflow w pamięci: z `secrets.X`, z `schedule` i z akcją spoza listy. (2) `grep -n -E "schedule|secrets[.]|upload-artifact" .github/workflows/ci.yml` bez trafień. (3) `tools/run-gates.ps1` lokalnie `GATE PASS`. (4) Zielony bieg workflow po pushu: `not-applicable`, powód `brak pushu w buildzie`; sprawdza go odbiór użytkownika. Punkty żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/epic-bramka-i-ci.md
