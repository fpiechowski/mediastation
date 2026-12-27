---
id: 2
type: story
title: "CI repo z kodem mieści się w puli minut prywatnego repo"
parent: epic-osobne-repo-wydan
covers: [E05-REQ-07, E05-REQ-08, E05-REQ-09, E05-REQ-10]
okrs: [OKR-5]
invariants: [INV-8]
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - .github/workflows/ci.yml
  - .github/workflows/release.yml
  - tools/run-gates.ps1
  - docs/release.md
after: [1]
refined: true
hitl: false
risk: medium
tracker_id: "MED-226"
remote: "nimbalyst://MED-226"
tracker_status: in-progress
---

# CI repo z kodem mieści się w puli minut prywatnego repo

## Description

`ci.yml` biegnie tylko dla `master`, `release/**` i pull requestów ze zmianą, którą czytają testy, a wydanie nie powtarza zielonej bramki tego samego commita. Limit czasu joba wynika z pomiaru bramki na 2 rdzeniach.

## Requirements

- **E05-REQ-07 — Wyzwalacze:** MediaStation shall uruchamiać `ci.yml` tylko dla pushu na `master` i `release/**` oraz dla pull requesta.
- **E05-REQ-07 — Filtr ścieżek:** WHEN zmiana dotyczy tylko plików, których nie czyta żaden test (`_bmad-output/**`, `docs/user/**`), `ci.yml` shall nie startować.
- **E05-REQ-07 — Pliki czytane przez testy:** IF test czyta plik, który filtr pomija, THEN test filtra shall być czerwony (w tym `_bmad-output/initiative-mediastation-mvp/ux-mediastation/DESIGN.md`).
- **E05-REQ-07 — Jeden bieg:** WHEN nowszy bieg ma tę samą grupę co trwający, `ci.yml` shall anulować trwający według grupy z AD-20 (DW-417), a `release.yml` shall nie anulować biegów.
- **E05-REQ-08 — Zielony bieg:** WHEN ten sam commit ma zielony bieg `ci.yml` z pełną bramką, workflow wydania shall pominąć bramkę i zapisać w logu numer tego biegu.
- **E05-REQ-08 — Brak pewności:** IF takiego biegu nie ma, nie jest zielony, trwa albo zapytanie o niego się nie uda, THEN workflow wydania shall uruchomić bramkę.
- **E05-REQ-09 — Pomiar:** MediaStation shall mieć w `docs/release.md` czas całej bramki i każdego kroku zmierzony na ALDER z dwoma rdzeniami.
- **E05-REQ-09 — Limity:** MediaStation shall mieć limit czasu joba i kroków bramki większy od czasów z pomiaru, z zapasem zapisanym obok liczby.
- **E05-REQ-10 — Zapas bez minut:** MediaStation shall opisywać w `docs/release.md`, jak zbudować paczkę lokalnie i opublikować ją skryptem, którego używa workflow.

## Invariants & Boundaries

- Binding invariants: `INV-8` (kontrakt MVP)
- Must not change: zestaw kroków bramki i bramka przed scaleniem na ALDER; `release.yml` nadal odmawia tagu spoza `master` i `release/**`.
- Non-goal: self-hosted runner, płatne minuty i większy runner; skracanie testów; budżet całej bramki (DW-410).

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E05-REQ-07 | Zmienione kopie `ci.yml` i lista plików czytanych przez testy | Test czerwony dla złego wyzwalacza, filtra albo grupy | `CiWorkflowTests` |
| E05-REQ-08 | Zielony bieg, czerwony, trwający, brak, błąd `gh` | Pominięcie tylko dla zielonego | Test z zaślepką `gh` i `ReleaseWorkflowTests` |
| E05-REQ-09 | Jeden bieg bramki na dwóch rdzeniach | Raport z `GATE PASS` i czasami kroków; limity z niego | Bramka w tle z maską procesora |
| E05-REQ-10 | `docs/release.md` | Polecenia lokalnej publikacji zgodne ze skryptem | Przegląd |

Verify: testy workflowów są zielone, a plan ma raport bramki z dwóch rdzeni i limity, które z niego wynikają.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-osobne-repo-wydan/epic-osobne-repo-wydan.md, sekcja Requirements
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-33, AD-20)

## Notes

- Assumption: bramka na 2 rdzeniach trwa 45–90 min (AD-33); pomiar to sprawdza.
- Decision (2026-12-26 (auto), Sofia): gdy pomiar przekracza górne granice limitów z AD-20 (krok 30 min, `-StepTimeoutMinutes` najwyżej limit joba minus 30), bilet ustawia limity według pomiaru i zapisuje nowe wartości w AD-20, bo to wynik pomiaru. Zmiana samej reguły idzie do Winstona. Nową wartość `timeout-minutes` zatwierdza Program Lead (AD-20): bilet podaje ją pod `Open` przed scaleniem.
- Zielony bieg `ci.yml` na GitHubie to krok 8 użytkownika (push `master`), nie warunek zakończenia biletu.
