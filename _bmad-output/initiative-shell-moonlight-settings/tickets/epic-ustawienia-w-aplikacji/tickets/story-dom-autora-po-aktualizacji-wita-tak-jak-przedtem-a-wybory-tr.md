---
id: 1
type: story
title: "Dom autora po aktualizacji wita tak jak przedtem, a wybory trafiają do preferences.json"
parent: epic-ustawienia-w-aplikacji
covers: [E01-REQ-01, E01-REQ-02, E01-REQ-03, E01-REQ-04, E01-REQ-06, E01-REQ-07, E01-REQ-08]
okrs: [OKR-5]
invariants: [INV-5, INV-7, INV-8]
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
after: []
refined: true
hitl: false
risk: high
tracker_id: "MED-187"
remote: "nimbalyst://MED-187"
tracker_status: in-progress
---

# Dom autora po aktualizacji wita tak jak przedtem, a wybory trafiają do preferences.json

## Description

Wybory użytkownika dostają własny plik `config\preferences.json`, a dom autora po aktualizacji wygląda jak przed nią.

- **Zapis:** jeden autor, `PreferencesStore`; trwały zapis i ostatnia dobra kopia (AD-24).
- **Start:** tabela startu rozpoznaje instalację sprzed zmiany i pustą instalację.
- **Powitanie:** imię pochodzi z wyborów, a nie z kodu Shella.

## Requirements

- **E01-REQ-01 — Jeden autor:** MediaStation shall zapisywać `preferences.json` tylko przez `PreferencesStore` działającej App.
- **E01-REQ-01 — Nieznane pola:** WHEN `PreferencesStore` zapisuje plik, shall zachować nieznane mu pola i wyższe `schemaVersion`.
- **E01-REQ-01 — Zła wartość:** IF znane pole ma złą wartość, THEN MediaStation shall przyjąć wartość domyślną i zapisać w logu `preferenceIgnored` z samą ścieżką pola.
- **E01-REQ-02 (OKR-5) — Dom sprzed zmiany:** WHEN jest co najmniej jeden plik techniczny i nie ma `preferences.json`, MediaStation shall przyjąć `pl`, „Eliza” i `wizard.state = done`.
- **E01-REQ-02 — Jeden zapis migracji:** WHEN MediaStation zgłosi pierwszą gotowość, shall zapisać te trzy wartości jeden raz.
- **E01-REQ-03 — Nowa instalacja:** WHEN `config\` jest pusty, MediaStation shall przyjąć język `auto`, puste imię i `wizard.state = pending` z krokiem `welcome`.
- **E01-REQ-03 — Zapis nowej instalacji:** WHEN nowa instalacja zgłosi pierwszą gotowość, MediaStation shall zapisać `wizard.state = pending` z krokiem `welcome` jeden raz.
- **E01-REQ-03 — Powitanie:** WHERE imię jest puste, Shell shall pokazać samą porę dnia bez avatara.
- **E01-REQ-04 — Bez zapisu przed gotowością:** IF nowa wersja nie zgłosi gotowości, THEN MediaStation shall zostawić `config\` bajt w bajt bez zmian.
- **E01-REQ-04 — Odrzucone wersje:** MediaStation shall czyścić listę odrzuconych wersji tylko po zmianie jednego z trzech plików technicznych (DW-376).
- **E01-REQ-06 — Trwały zapis:** MediaStation shall pisać plik tymczasowy z flush na dysk i podmieniać nim plik docelowy z kopią `.bak`.
- **E01-REQ-06 — Błąd zapisu:** IF zapis się nie uda, THEN Orchestrator shall zostawić starą wartość i dostać `PreferencesWriteFailed`.
- **E01-REQ-06 — AtomicFile:** `AtomicFile` shall robić flush na dysk przed przeniesieniem pliku (DW-576).
- **E01-REQ-07 — Kopia:** WHEN MediaStation zgłosi gotowość, shall skopiować wczytane pliki techniczne i `preferences.json` do `config\last-good\`.
- **E01-REQ-07 — Kopia po zapisie:** WHEN zapis wyborów się uda, MediaStation shall odświeżyć `preferences.json` w `last-good\`.
- **E01-REQ-08 — Zepsuty plik:** IF `preferences.json` nie da się sparsować, THEN MediaStation shall pokazać ekran błędu konfiguracji i nie uruchomić żadnej aplikacji.
- **E01-REQ-08 — Tryby kontrolne:** IF `preferences.json` nie da się sparsować, THEN `--check-config` i `--smoke` shall zakończyć się kodem 6.

## Invariants & Boundaries

- Binding invariants: `INV-5` (domownicy), `INV-7` (wartości techniczne), `INV-8` (reszta kontraktu MVP)
- Must not change: schemat i ścisła walidacja trzech plików technicznych; profile przeglądarki.
- Poza biletem: wartości wbudowane przy braku pliku technicznego (ticket 4); akcje ekranu błędu (epic-pilot-wersja-i-naprawa).

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E01-REQ-02 | config jak w `v0.3.0`, bez `preferences.json` | `pl`, „Eliza”, kreator zakończony; po gotowości jeden zapis; pliki techniczne bez zmian | L1 na folderze tymczasowym |
| E01-REQ-03 | pusty `config\` | język `auto`, bez imienia, `pending` | L0 tabeli startu, test Shella |
| E01-REQ-03 | nowa instalacja, gotowość, potem dopisany ręcznie `apps.json` i drugi start | w `preferences.json` jest `pending`; bez imienia „Eliza” | L1 |
| E01-REQ-04 | sztuczne dziecko pada 3 razy | `config\` bajt w bajt jak przed | test rollbacku |
| E01-REQ-06 | błąd dysku przy zapisie | stara wartość, `PreferencesWriteFailed` | L0/L1 |
| E01-REQ-08 | `preferences.json` = `{` | ekran błędu; `--check-config` kod 6 | L1 |

Verify: `dotnet test --filter "Category!=Desktop"` i testy web przechodzą, z testem, który odrzuca literał „Eliza” w `src` i `web/shell/src` poza stałą migracji. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: aktualizacja domu autora w akceptacji epiki.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-ustawienia-w-aplikacji/epic-ustawienia-w-aplikacji.md, sekcja Requirements
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-24, AD-17, AD-11)
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#home

## Notes

- Decision (2026-12-24 (auto), Sofia): przy zbudowanych punktach AD-24 bilet dopisuje `[zbudowane, ticket <ref>, <data> (auto)]` i poprawia „Zmianę” w AD-11 (czwarty plik) i AD-17 (lista odrzuconych). Nagłówek AD-24 zostaje `[do zbudowania]`: `configRecovery` buduje epic-pilot-wersja-i-naprawa.
- Decision (2026-12-24 (auto), Sofia): bilet zamyka DW-576.
- Jedno sprawdzenie ponad kryteria (ryzyko high): test na kopii przykładowego configu `v0.3.0` porównuje snapshot ekranu głównego przed zmianą i po niej.
