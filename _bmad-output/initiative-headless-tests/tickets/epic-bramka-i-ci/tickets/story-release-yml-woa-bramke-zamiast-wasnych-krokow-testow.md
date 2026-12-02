---
id: 9
type: story
title: "release.yml woła bramkę zamiast własnych kroków testów"
parent: epic-bramka-i-ci
covers: [R10]
after: [7, 8]
hitl: false
risk: medium
tracker_id: "MED-34"
remote: "nimbalyst://MED-34"
tracker_status: backlog
---

# release.yml woła bramkę zamiast własnych kroków testów

## Description

W `.github/workflows/release.yml` kroki „Test Core” i „Test web” zastępuje jeden krok `./tools/run-gates.ps1` (AD-20: `release.yml` nie ma własnej listy; zamyka DW-381, bo bramka biegnie też testy App bez cechy `Desktop`). Reszta (wersja z tagu, package, check package, publish) bez zmian; `release.yml` zostaje jedynym workflow z tagiem i publikacją. Komentarz „The only CI of the project” w nagłówku zmienia się na prawdziwy (bramka przy pushu to `ci.yml`). W `ReleaseWorkflowTests` zmieniają się `The_core_tests_run_and_the_app_tests_do_not` (bramka woła skrypt, a skrypt wyklucza `Desktop`) i `The_steps_run_in_the_order_version_tests_package_check_publish` (kolejność: wersja, bramka, package, check, publish). Reszta testów bez zmian. Ticket dopisuje w `docs/release.md` jedno zdanie, że krok testów to `tools/run-gates.ps1` i że to samo polecenie powtarza kroki na PC (angielski, STE).
Decision (2026-12-02 (auto), Sofia): ticket po `ci.yml` (8): oba workflow dzielą wzór testu i listę akcji. Tag `v<semver>` publikuje GitHub Release, to sprawa użytkownika: ticket nie tworzy tagu.

## Requirements

Verify: (1) `dotnet test --filter "Category!=Desktop"` zielone, w tym dwa zmienione testy `ReleaseWorkflowTests` i reszta tej klasy. (2) `grep -n -E "run-gates|dotnet test|npm" .github/workflows/release.yml` pokazuje wywołanie bramki i żadnego samodzielnego kroku `dotnet test` ani `npm`. (3) Komentarz „The only CI of the project” zniknął. (4) `docs/release.md` wspomina `tools/run-gates.ps1`. (5) `tools/run-gates.ps1` lokalnie `GATE PASS`. (6) Bieg `release.yml` na tagu: `not-applicable`, powód `tag publikuje GitHub Release (decyzja użytkownika)`. Punkty żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/epic-bramka-i-ci.md
