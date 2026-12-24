---
id: 2
type: story
title: "Sonda Moonlight, którą użytkownik uruchamia na UM760"
parent: epic-ustawienia-w-aplikacji
covers: [E01-REQ-16]
invariants: [INV-8]
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
after: []
refined: true
hitl: false
risk: low
tracker_id: "MED-188"
remote: "nimbalyst://MED-188"
tracker_status: in-progress
---

# Sonda Moonlight, którą użytkownik uruchamia na UM760

## Description

Sesje agentów nie uruchamiają Moonlight, więc założenia AD-29 i AD-30 sprawdza skrypt, który uruchamia użytkownik na UM760.

- **Skrypt:** `tools/probe-moonlight.ps1`, tylko odczyt, z `-SelfTest`.
- **Instrukcja:** `_bmad-output/initiative-shell-moonlight-settings/tickets/epic-ustawienia-w-aplikacji/sonda-moonlight-um760.md`, krok po kroku, po polsku.
- **Koniec biletu:** skrypt i self-test są gotowe. Na wynik nic w tej epice nie czeka.

## Requirements

- **E01-REQ-16 — Tylko odczyt:** Sonda shall nie zapisywać niczego w danych Moonlight i nie parować komputerów.
- **E01-REQ-16 — Raport:** Sonda shall zapisać nazwy i typy wartości magazynu, wynik `list <host> --csv`, `serverinfo` po HTTP i zasób wersji pliku Moonlight.
- **E01-REQ-16 — Argument hosta:** Sonda shall sprawdzić, czy `list` przyjmuje uuid komputera.
- **E01-REQ-16 — Kody wyjścia:** Sonda shall zapisać kody wyjścia pięciu startów gry, także po rozłączeniu przez użytkownika (#2039, AD-30).
- **E01-REQ-16 — Bez danych osobowych:** Sonda shall zastąpić nazwy, adresy, uuid i certyfikaty znacznikami, a kluczy klienta shall nie czytać do raportu.
- **E01-REQ-16 — Bramka uruchomienia:** IF skrypt biegnie bez `-Manual` i nie pod skryptem żywego biegu, THEN shall skończyć jako could-not-run `not-under-runner` (AD-21).
- **E01-REQ-16 — Self-test:** `tools/run-all-check-selftests.ps1` shall uruchamiać `-SelfTest` sondy na zapisanych danych, bez Moonlight i bez sieci.
- **E01-REQ-16 — Lista self-testów:** `$script:NamedSelfTestFiles` w `tools/run-all-check-selftests.ps1` shall zawierać `probe-moonlight`.
- **E01-REQ-16 — Instrukcja:** Instrukcja shall podać warunki (host Vibepollo włączony), komendy, pięć startów, miejsce raportu i co oddać zespołowi.

## Invariants & Boundaries

- Binding invariants: `INV-8` (reszta kontraktu MVP)
- Must not change: `tools/probe-moonlight-quit.ps1` i istniejące checki.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| Raport | self-test z nazwą komputera, adresem, uuid i certyfikatem w danych | w raporcie są tylko znaczniki | `-SelfTest` |
| Bramka | uruchomienie bez `-Manual` | could-not-run `not-under-runner` | `-SelfTest` |
| Instrukcja | plik w folderze epiki | kroki od włączenia hosta do oddania raportu | czytanie |

Verify: `-SelfTest` przechodzi w Windows PowerShell 5.1 i pwsh 7 przez `tools/run-all-check-selftests.ps1`; sonda sama nie biegnie. Punkty żywe: `not-applicable`, powód `live checks off`. Na UM760 uruchamia ją użytkownik.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-ustawienia-w-aplikacji/epic-ustawienia-w-aplikacji.md, sekcja Requirements
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-29, AD-30, AD-21)

## Notes

- Sonda czeka na `foreground.lock` jak inne skrypty (`tools/MediaStation.Checks.psm1`) i usuwa `__COMPAT_LAYER` przed startem innego programu (DW-476).
- Raport zajmuje użytkownikowi ok. 10 min (AD-29). Fixture z raportu dodaje do repo pierwszy bilet katalogu Moonlight w epic-hosty-moonlight.
