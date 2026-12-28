---
id: 4
type: story
title: "Token wydań trafia tylko do joba, który nie uruchamia cudzego kodu"
parent: epic-osobne-repo-wydan
covers: [E05-REQ-06]
okrs: [OKR-5]
invariants: [INV-6, INV-8, INV-9]
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - .github/workflows/release.yml
  - tools/publish-release.ps1
  - docs/release.md
after: [2]
refined: true
hitl: false
risk: high
tracker_id: "MED-236"
remote: "nimbalyst://MED-236"
tracker_status: in-progress
---

# Token wydań trafia tylko do joba, który nie uruchamia cudzego kodu

## Description

`release.yml` ma joby `build` i `publish` (AD-33, „Dwa joby”), co zamyka DW-629. `publish-release.ps1` kopiuje dokumentację tylko dla najwyższego wydania stabilnego, co zamyka DW-626.

## Requirements

- **Sekret:** workflow wydania shall mieć `RELEASES_TOKEN` tylko w env kroku publikacji w jobie `publish`.
- **Zapis:** workflow wydania shall mieć `contents: write` tylko w jobie `publish`.
- **Uprawnienia `build`:** job `build` shall mieć tylko `contents: read` i `actions: read`.
- **Czysty job:** job `publish` shall tylko pobrać kod tagu i artefakt z `build` i uruchomić `publish-release.ps1`.
- **Bez cudzego kodu:** job `publish` shall nie uruchamiać npm, NuGet, .NET, testów ani plików z artefaktu i nie używać cache.
- **Limit:** job `publish` shall mieć limit czasu 15 min.
- **Bramka publikacji:** IF job `build` się nie uda, THEN workflow wydania shall nie opublikować wydania.
- **Artefakt:** job `build` shall przekazać do `publish` zip, `.sha256` i instalator, gdy paczka go buduje.
- **Brak pliku:** IF któregoś z tych plików nie ma, THEN job `build` shall skończyć błędem (`if-no-files-found: error`).
- **E05-REQ-06 — Dokumentacja:** WHEN wychodzi wydanie stabilne wyższe niż każde widoczne wydanie stabilne w publicznym repo, workflow wydania shall skopiować `docs/user/**` do tego repo.
- **E05-REQ-06 — Inne wydanie:** IF wydanie jest testowe albo nie jest wyższe niż każde widoczne wydanie stabilne w publicznym repo, THEN workflow wydania shall nie zmieniać tam `docs/user/**`.

## Invariants & Boundaries

- Binding invariants: `INV-6` (aktualizacje po zmianie repo), `INV-8` (kontrakt MVP), `INV-9` (kolejność rozdzielenia)
- Must not change: zamknięta lista wysyłanych plików (E05-REQ-05), szkic przed widocznym wydaniem (E05-REQ-04), działanie bez zmiennej i sekretu (E05-REQ-02), pominięcie bramki z biletu 5.2 (E05-REQ-08).
- Non-goal: chronione środowisko GitHub (w planie Free nie działa w prywatnym repo); ochrona treści paczki przed przejętym pakietem w `build` (ryzyko przyjęte w AD-33).

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| Sekret i uprawnienia | Zmienione kopie `release.yml`: sekret w `build`, w `env` całego workflowu albo w `env` joba `publish`; `contents: write` w `build` albo na poziomie workflowu; dodatkowy krok w `publish`; `publish` bez `timeout-minutes: 15`; inna lista ścieżek artefaktu | Test czerwony dla każdej kopii | `ReleaseWorkflowTests` |
| Bramka publikacji | `publish` bez `needs: build` albo z `if: always()` | Test czerwony | `ReleaseWorkflowTests` |
| E05-REQ-06 | Wersja wyższa, niższa (0.3.1 po 0.4.0), 0.10.0 po 0.9.0, 0.9.1 po 0.10.0, pierwsze wydanie, wersja testowa; 0.4.1 przy widocznym 0.5.0-rc.1 i szkicu v0.9.0 | Kopia tylko dla wyższej (według numerów, nie tekstu) i pierwszej; wersje testowe i szkice się nie liczą; każde wydanie wychodzi; pominięta kopia stoi w wyniku | Testy `publish-release.ps1` z zaślepką `gh` |

Verify: `ReleaseWorkflowTests` i testy `publish-release.ps1` są zielone. Prawdziwe wydanie sprawdza użytkownik w krokach 5 do 7.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-osobne-repo-wydan/epic-osobne-repo-wydan.md, sekcja Requirements
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-33, AD-20)

## Notes

- Decision (2026-12-27 (auto), Sofia, ran on ALDER): wysokie ryzyko, bo token daje prawo do repo, z którego aplikacje biorą aktualizacje. Dodatkowa kontrola: przed krokiem 3 sprawdzić na `master` na GitHubie, że `RELEASES_TOKEN` stoi tylko w jobie `publish`.
