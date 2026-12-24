---
id: 3
type: story
title: "Sonda okien strony WWW i programu ze Sklepu, którą użytkownik uruchamia na UM760"
parent: epic-ustawienia-w-aplikacji
covers: [E01-REQ-16]
invariants: [INV-8]
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
after: []
refined: true
hitl: false
risk: low
tracker_id: "MED-189"
remote: "nimbalyst://MED-189"
tracker_status: in-progress
---

# Sonda okien strony WWW i programu ze Sklepu, którą użytkownik uruchamia na UM760

## Description

Bilety nowych okien strony i programów ze Sklepu (epic-wlasne-kafelki) czekają na fakty o oknach, które widać tylko na prawdziwym pulpicie.

- **Skrypt:** `tools/probe-tiles.ps1`, z `-SelfTest`.
- **Instrukcja:** `_bmad-output/initiative-shell-moonlight-settings/tickets/epic-ustawienia-w-aplikacji/sonda-kafelkow-um760.md`, krok po kroku, po polsku.
- **Koniec biletu:** skrypt i self-test są gotowe. Na wynik nic w tej epice nie czeka.

## Requirements

- **E01-REQ-16 — Strona testowa:** Sonda shall otworzyć stronę z dysku w Edge z `--kiosk` i pustym profilem tymczasowym.
- **E01-REQ-16 — Fakty o oknach:** Sonda shall zapisać okna, cele CDP i historię, także po otwarciu nowego okna przez stronę i po `Browser.setWindowBounds`.
- **E01-REQ-16 — Program ze Sklepu:** Sonda shall uruchomić jeden program ze Sklepu i zapisać proces okna i jego `AppUserModel.ID`.
- **E01-REQ-16 — Bez cudzych danych:** Sonda shall nie używać konta Netflix ani profili MediaStation, a raport shall nie mieć tytułów ani ścieżek z nazwą użytkownika.
- **E01-REQ-16 — Sprzątanie:** WHEN sonda skończy albo przerwie, shall zamknąć Edge, który uruchomiła, i usunąć profil tymczasowy.
- **E01-REQ-16 — Bramka uruchomienia:** IF skrypt biegnie bez `-Manual` i nie pod skryptem żywego biegu, THEN shall skończyć jako could-not-run `not-under-runner` (AD-21).
- **E01-REQ-16 — Self-test:** `tools/run-all-check-selftests.ps1` shall uruchamiać `-SelfTest` sondy bez Edge z oknem.
- **E01-REQ-16 — Lista self-testów:** `$script:NamedSelfTestFiles` w `tools/run-all-check-selftests.ps1` shall zawierać `probe-tiles`.
- **E01-REQ-16 — Instrukcja:** Instrukcja shall podać komendy, co użytkownik zobaczy, miejsce raportu i co oddać zespołowi.

## Invariants & Boundaries

- Binding invariants: `INV-8` (reszta kontraktu MVP)
- Must not change: lista trybów `tools/cdp.mjs` dla istniejących checków.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| Raport | self-test z zapisanymi danymi okien ze ścieżką profilu użytkownika | w raporcie brak nazwy użytkownika | `-SelfTest` |
| Bramka | uruchomienie bez `-Manual` | could-not-run `not-under-runner` | `-SelfTest` |
| Sprzątanie | self-test z procesem zastępczym i folderem tymczasowym, także po przerwaniu w środku | proces zakończony, folder usunięty | `-SelfTest` |

Verify: `-SelfTest` przechodzi w Windows PowerShell 5.1 i pwsh 7 przez `tools/run-all-check-selftests.ps1`. Punkty żywe: `not-applicable`, powód `live checks off`. Na UM760 uruchamia sondę użytkownik, najlepiej razem z sondą Moonlight.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-ustawienia-w-aplikacji/epic-ustawienia-w-aplikacji.md, sekcja Requirements
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-31, „Sonda kafelków”; AD-19, AD-21)

## Notes

- Klient CDP to tylko `tools/cdp.mjs` (AD-19). Gdy żaden z jego trybów nie pasuje do Edge z oknem i pustym profilem, plan budowy zapisuje to i kończy `blocked` z pytaniem o AD-19.
- Sonda usuwa `__COMPAT_LAYER` przed startem Edge (DW-476).
