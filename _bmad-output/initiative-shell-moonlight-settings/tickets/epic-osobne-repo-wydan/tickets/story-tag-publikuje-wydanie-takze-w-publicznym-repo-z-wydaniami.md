---
id: 1
type: story
title: "Tag publikuje wydanie także w publicznym repo z wydaniami"
parent: epic-osobne-repo-wydan
covers: [E05-REQ-01, E05-REQ-02, E05-REQ-03, E05-REQ-04, E05-REQ-05, E05-REQ-06]
okrs: [OKR-5]
invariants: [INV-6, INV-8, INV-9]
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - .github/workflows/release.yml
  - docs/release.md
  - tools/package.ps1
after: []
refined: true
hitl: false
risk: high
tracker_id: "MED-225"
remote: "nimbalyst://MED-225"
tracker_status: in-progress
---

# Tag publikuje wydanie także w publicznym repo z wydaniami

## Description

Workflow wydania publikuje zamkniętą listę plików do repo ze zmiennej `RELEASES_REPO`, a bez zmiennej i sekretu działa jak dziś. Workflow odmawia publikacji, gdy aplikacja pyta repo, które tego wydania nie dostaje.

## Requirements

- **E05-REQ-01 — Dwa repo:** WHEN repo z kodem ma zmienną `RELEASES_REPO` i sekret `RELEASES_TOKEN`, workflow wydania shall opublikować wydanie w repo z tej zmiennej.
- **E05-REQ-01 — Także u siebie:** WHILE repo z kodem jest publiczne, workflow wydania shall publikować wydanie także w repo z kodem.
- **E05-REQ-01 — Te same flagi:** WHEN wersja ma przyrostek, workflow wydania shall oznaczyć wydanie w każdym repo jako testowe, a inaczej jako najnowsze.
- **E05-REQ-02 — Bez ustawień:** IF nie ma ani zmiennej, ani sekretu, THEN workflow wydania shall opublikować tylko w repo z kodem.
- **E05-REQ-02 — Połowa ustawień:** IF jest tylko zmienna albo tylko sekret, THEN workflow wydania shall skończyć błędem z nazwą brakującego elementu i nic nie opublikować.
- **E05-REQ-03 — Adres domyślny:** IF domyślnego `update.repo` z kodu nie ma wśród repo docelowych, THEN workflow wydania shall skończyć błędem bez publikacji.
- **E05-REQ-04 — Szkic:** MediaStation shall tworzyć w każdym repo docelowym szkic ze wszystkimi plikami, zanim którykolwiek szkic stanie się widoczny.
- **E05-REQ-04 — Przerwanie:** IF utworzenie szkicu albo wysłanie pliku się nie uda, THEN workflow wydania shall skończyć błędem i nie pokazać wydania w żadnym repo.
- **E05-REQ-04 — Wydanie już jest:** IF repo docelowe ma już wydanie tego tagu, THEN workflow wydania shall skończyć błędem i nic w nim nie nadpisać.
- **E05-REQ-05 — Zamknięta lista:** MediaStation shall wysyłać tylko instalator (gdy jest), zip, `.sha256`, opis z pliku w repo i `docs/user/**`, a opis shall nie mieć linków do kodu ani tekstu z `--generate-notes`.
- **E05-REQ-05 — Czysta paczka:** `tools/package.ps1` shall budować zip bez plików `.pdb`, `.map` i plików źródłowych.
- **E05-REQ-05 — Opis:** Workflow wydania shall brać opis z `docs/release-notes.md`; IF tego pliku nie ma, THEN shall skończyć błędem bez publikacji.
- **E05-REQ-05 — Paczka:** IF zip ma plik `.pdb`, `.map` albo plik źródłowy, THEN test paczki shall skończyć błędem z nazwą pliku.
- **E05-REQ-04 — Sprzątanie:** `docs/release.md` shall opisywać, jak usunąć szkice i wydanie w każdym repo przed ponownym biegiem po przerwanej publikacji.
- **E05-REQ-06 — Dokumentacja:** WHEN wychodzi wydanie stabilne i `docs/user/` ma pliki, workflow wydania shall skopiować je do repo z wydaniami; wydanie testowe i brak folderu shall nie zmieniać dokumentacji.

## Invariants & Boundaries

- Binding invariants: `INV-6` (stare instalacje dostają aktualizacje), `INV-8` (kontrakt MVP), `INV-9` (repo z kodem zostaje publiczne)
- Must not change: nazwy plików zip i `.sha256`, sprawdzenie tagu na `master` albo `release/**`, bramka przed paczką, `releases/latest` wskazuje tylko wydanie stabilne.
- Non-goal: tworzenie repo, tokena, sekretów i tagów; instalator; treść dokumentacji dla użytkownika.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E05-REQ-01, 02 | Dwa repo publiczne i prywatne; brak ustawień; tylko jedno | Właściwe repo docelowe albo błąd | Testy skryptu publikacji z zaślepką `gh` |
| E05-REQ-03 | Domyślny adres spoza repo docelowych | Błąd, zero wywołań publikacji | Test skryptu |
| E05-REQ-04 | Błąd wysłania do drugiego repo; wydanie już jest | Żadne wydanie nie jest widoczne; nic nie nadpisane | Test skryptu |
| E05-REQ-05 | Paczka z `tools/package.ps1`; kopia paczki z `.pdb` | PASS; błąd z nazwą pliku | `tools/check-release-package.ps1 -SelfTest` i na zbudowanej paczce |
| E05-REQ-06 | Stabilne i testowe, z `docs/user/` i bez | Kopia tylko dla stabilnego z plikami | Test skryptu |
| Workflow | Zmieniona kopia `release.yml` | Test czerwony dla elementu spoza listy | `ReleaseWorkflowTests` |

Verify: skrypt publikacji z zaślepką `gh` pokazuje kolejność wywołań dla dwóch repo, a zbudowana paczka przechodzi test paczki.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-osobne-repo-wydan/epic-osobne-repo-wydan.md, sekcja Requirements
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-33, AD-13, AD-20)

## Notes

- Decision (2026-12-26 (auto), Sofia): publikacja jest w skrypcie z `tools/`, który woła workflow. Ten sam skrypt jest zapasem, gdy zabraknie minut CI (E05-REQ-10, bilet 5.2 opisuje to w `docs/release.md`).
- Decision (2026-12-26 (auto), Sofia): wysokie ryzyko. Dodatkowa kontrola: przegląd kodu, że sekret `RELEASES_TOKEN` nie trafia do logu ani do artefaktu.
- `gh` nie ma `--verify-tag` dla obcego repo: tag powstaje tam na domyślnej gałęzi, więc repo z wydaniami potrzebuje co najmniej jednego commita (krok 2 z README).
- Istniejące `ReleaseWorkflowTests` trzeba zmienić: wymagają jednego `gh release create` z `--generate-notes` i nie dopuszczają `gh release edit` ani `upload`.
- Skryptu publikacji z tego biletu używa zapas z biletu 5.2 i kontrola adresu z biletu 5.3.
- Bez `docs/user/` (dziś go nie ma) wydanie działa jak bez dokumentacji.
