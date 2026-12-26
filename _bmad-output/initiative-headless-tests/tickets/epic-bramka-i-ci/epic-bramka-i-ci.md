---
type: epic
tracker_id: "MED-18"
remote: "nimbalyst://MED-18"
tracker_status: done
title: "Bramka testów i CI w GitHub Actions"
parent: initiative-headless-tests
covers: [R7, R8, R10]
after: [epic-granica-zywego-checku]
assignee: ""
refined: true
risk: medium
status: done
---

# Bramka testów i CI w GitHub Actions

## Description

Dziś testy z cechą `Desktop` nie mają strażnika, a `merge_checks` i `release.yml` wołają różne zestawy. AD-20 daje jeden skrypt `tools/run-gates.ps1` (L0–L4) dla `merge_checks`, `ci.yml` i `release.yml`. Skrypt liczy pominięcia i wyklucza testy `Desktop` (zamyka DW-347), woła wszystkie `-SelfTest` żywych checków i drukuje raport `PASS|FAIL <krok>`, `DOTNET … skipped=<n> desktopExcluded=<n>`, `GATE PASS|FAIL`. Workflow `.github/workflows/ci.yml` biegnie na `windows-latest` przy każdym pushu i PR, bez sekretów i bez konta (AD-18, ADR-B). Epika bierze też DW-348 (test mutexu bywa czerwony w pełnym biegu), bo niestabilny test psuje zieloną bramkę.

## Outcome

Każdy push dostaje zielony albo czerwony werdykt bez pulpitu i bez konta; sygnałem są R7 i R8 inicjatywy (liczba pominięć widoczna).

## Done when

1. Cecha `Desktop` ma strażnika L0, a bramka drukuje liczbę pominięć i wykluczonych testów `Desktop` (R8, DW-347).
2. `tools/run-gates.ps1` woła ten sam zestaw w `merge_checks`, `ci.yml` i `release.yml`, w tym `-SelfTest` każdego żywego checku (R10).
3. `ci.yml` daje zielony bieg na `master` na `windows-latest`, bez sekretów i bez konta (R7).
4. Celowo zepsuty test na gałęzi próbnej daje `GATE FAIL` i czerwony workflow.

## Boundaries

Skrypt bramki, `ci.yml`, `release.yml` (tylko wołanie bramki), `merge_checks` w `_bmad/custom/fp-lead-core.toml` i cecha `Desktop`. Krok `test:edge` i test mapy dochodzą od epik 4 i 3; ta epika zostawia im miejsce w skrypcie. Nie: żaden `schedule` dla sondy, self-hosted runner, nocna sonda (epic-nocna-sonda-dryfu).

## References

- parent — `_bmad-output/initiative-headless-tests/initiative-headless-tests.md`, R7, R8, R10, C3
- architecture — `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`, AD-18, AD-20
- research — `_bmad-output/research-headless-tests-nightly-smoke/research-headless-tests-nightly-smoke.md`, 5.2 (epic-ci-bez-pulpitu), 5.3 (ADR-C)
- register — DW-347, DW-348 w `_bmad-output/initiative-mediastation-mvp/deferred-work.md`

## Notes

- Decision (2026-12-02 (auto), Sofia): DW-347 i DW-348 mają `owner: initiative-headless-tests`; DW-347 wchodzi do epiki wprost, DW-348 jako stabilizacja bramki.
- Decision (2026-12-02 (auto), Sofia): `merge_checks` leży w `_bmad/custom/fp-lead-core.toml`, który ma dziś niezacommitowane zmiany użytkownika; ticket zmienia ten plik dopiero po sprawdzeniu, czyje to zmiany.
- Poza epiką: pytanie 4 badania (sesja interaktywna na `windows-latest`); App.Tests `Desktop` zostają poza CI (AD-18).
- Decision (2026-12-02 (auto), Sofia, cięcie): dziesięć ticketów w kolejności: 1 skille `fp-ticket-lead` i `fp-verification` (A1 z retro 1, najpierw), 2 strażnik L0 cechy `Desktop`, 3 DW-348, 4 skrypt bramki z L0–L2 i raportem (tracer bullet), 5 self-testy, 6 czyste testy `check-*` i `-NoDesktop`, 7 `merge_checks`, 8 `ci.yml`, 9 `release.yml`, 10 dowód `GATE FAIL`. Skille leżą w `.agents/skills/` (`.claude/` jest w `.gitignore`; `.claude/skills/*` to junction).
- Decision (2026-12-02 (auto), Sofia): zielony i czerwony bieg workflow na GitHubie wymaga pushu, a build go nie robi; Done when 3 i część Done when 4 (czerwony workflow) sprawdza odbiór użytkownika po scaleniu. Dowód budowy to testy statyczne workflow i lokalny bieg bramki.
- Decision (2026-12-02 (auto), Sofia): kroki `test:edge` i test mapy zostają jako nazwane puste miejsca w skrypcie bramki (ticket 4); dochodzą od epik 4 i 3.
- Note for the user (2026-12-03 (auto), Sofia, z handoffu Winstona, punkt 4; linia do odbioru, agent niczego nie taguje): odbiór U1 i U2 obejmuje pierwszy bieg `ci.yml` na runnerze (host Windows PowerShell 5.1, czasy biegu `v0.2.0`, otwarte pytanie „Pierwszy bieg `ci.yml`” w AD-20). Następny tag `v*` dopiero po pushu `master` i zielonym `ci.yml`; tag `v<semver>` publikuje GitHub Release i należy do użytkownika. Zmiany CI po U1 (budżet bramki DW-410, `concurrency`, artefakt) leżą jako ticket w Notes `epic-mapa-pokrycia`.
- Decision (2026-12-26, decyzja użytkownika; wykonanie Sofia, ran on ALDER): epika zamknięta, `status: done`. Payload: odbiór zbiorczy na UM760, `_bmad-output/releases/acceptance-0.4.0-dev.4-um760.md` (werdykt `accepted`, merge `95c9aa76`). Słowa użytkownika: „Odbiór zakończony.” Retro ma werdykt maszynowy `accepted-with-open-items`; zastępuje go odbiór użytkownika. Decyzje „(auto)” D1–D12 zostają.
