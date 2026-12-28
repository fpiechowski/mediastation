---
id: 3
type: story
title: "Aplikacja pyta nowe repo z wydaniami i rozumie stary adres"
parent: epic-osobne-repo-wydan
covers: [E05-REQ-11, E05-REQ-12, E05-REQ-13]
okrs: [OKR-5]
invariants: [INV-5, INV-6, INV-7, INV-8, INV-9]
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - src/MediaStation.Core/Config/Settings.cs
  - src/MediaStation.App/Update/UpdaterSetup.cs
  - tools/samples/config/settings.json
after: [1, 4]
refined: true
hitl: false
risk: high
tracker_id: "MED-227"
remote: "nimbalyst://MED-227"
tracker_status: backlog
---

# Aplikacja pyta nowe repo z wydaniami i rozumie stary adres

## Description

Domyślne `update.repo` to publiczne repo z wydaniami `fpiechowski/mediastation-releases`, a stara jawna wartość w `settings.json` znaczy to samo. Ta wersja jest wydaniem pomostowym.

## Requirements

- **E05-REQ-11 (OKR-5) — Nowy adres:** WHEN `settings.json` nie ma `update.repo`, MediaStation shall pytać publiczne repo z wydaniami `fpiechowski/mediastation-releases` (ta sama wartość co `RELEASES_REPO`).
- **E05-REQ-11 — Stara wartość:** WHEN `update.repo` to `fpiechowski/mediastation`, bez względu na wielkość liter, MediaStation shall pytać repo z wydaniami i zapisać `info updateRepoMigrated`.
- **E05-REQ-11 — Plik bez zmian:** MediaStation shall nie przepisywać `settings.json` przy zamianie adresu.
- **E05-REQ-11 — Przykład:** MediaStation shall nie mieć starej wartości `update.repo` w przykładowym configu.
- **E05-REQ-11 — Opis wydania:** `docs/release.md` shall podawać nowe domyślne `update.repo`.
- **E05-REQ-12 — Inny adres:** IF `update.repo` ma inną poprawną wartość, THEN MediaStation shall używać jej bez zmian i bez wpisu `updateRepoMigrated`.
- **E05-REQ-13 — Bez tokena:** MediaStation shall pytać o wydania i pobierać pliki bez tokena.
- **E05-REQ-13 — Szkic:** IF odpowiedź ma wydanie ze szkicu, THEN MediaStation shall go nie proponować na żadnym kanale.

## Invariants & Boundaries

- Binding invariants: `INV-5` (domownicy), `INV-6` (aktualizacje po zmianie repo), `INV-7` (klucz w `settings.json` dalej działa), `INV-8` (kontrakt MVP), `INV-9` (kolejność rozdzielenia)
- Must not change: reguła oferty obu kanałów (AD-17), weryfikacja `.sha256`, rollback i lista odrzuconych, override pętli zwrotnej dla testów.
- Non-goal: przełącznik kanału i sekcja Wersja (epic-pilot-wersja-i-naprawa); adres repo w UI.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E05-REQ-11 | Brak klucza; stara wartość z fixture `v0.3.0`, także inna wielkość liter | Adres nowego repo; wpis tylko dla starej wartości; plik bez zmian | Testy konfiguracji i startu Updatera |
| E05-REQ-12 | `ktos/inne-repo` | Zapytanie o to repo | Test Updatera |
| E05-REQ-13 | Fałszywy transport z wydaniem `draft` na obu kanałach; nagłówki zapytań | Brak oferty; brak nagłówka autoryzacji | Testy `UpdateOffer` i Updatera |
| Zgodność | Domyślny adres i `RELEASES_REPO` | Skrypt publikacji z biletu 5.1 przyjmuje ten adres | Test skryptu |

Verify: proces na fixture `v0.3.0` z fałszywym transportem pyta nowe repo i ma w logu `updateRepoMigrated`.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-osobne-repo-wydan/epic-osobne-repo-wydan.md, sekcja Requirements
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-33, AD-17)

## Notes

Unknown: Czy repo z kodem ma sekret `RELEASES_TOKEN` i zmienną `RELEASES_REPO` = `fpiechowski/mediastation-releases` (krok 3)?

- Fakt (2026-12-27): publiczne repo `fpiechowski/mediastation-releases` istnieje (krok 2). Wpis ma `unknown`, dopóki krok 3 nie jest zrobiony. Nazwa stoi w kodzie w jednym miejscu (domyślne `UpdateSettings.Repo`).
- Decision (2026-12-26 (auto), Sofia): wysokie ryzyko. Dodatkowa kontrola: kroki 6 i 7 użytkownika na UM760 w akceptacji epiki.
