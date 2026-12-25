---
id: 8
type: story
title: "Nowe okno strony WWW otwiera się na pełnym ekranie i zamyka się przez Wstecz"
parent: epic-wlasne-kafelki
covers: [E02-REQ-11]
okrs: [OKR-1]
invariants: [INV-8]
after: [3, '1.3']
refined: false
hitl: false
risk: medium
tracker_id: "MED-202"
remote: "nimbalyst://MED-202"
tracker_status: backlog
---

# Nowe okno strony WWW otwiera się na pełnym ekranie i zamyka się przez Wstecz

## Description

Okno otwarte przez stronę, na przykład logowanie, należy do tego samego kafelka, jest na pełnym ekranie i obsługują je Wstecz i klawiatura.

## Requirements

Verify: Testy hosta z fałszywym CDP na celach i historii z raportu sondy kafelków.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-wlasne-kafelki/epic-wlasne-kafelki.md

## Notes

- Unknown: Czy raport tools/probe-tiles.ps1 z UM760 potwierdza, że lista celów i Browser.setWindowBounds wystarczą przy --kiosk?
- Decision (2026-12-24 (auto), Sofia): gdy raport tego nie potwierdza, zmiana AD-31 należy do Winstona, a bilet czeka.
- Decision (2026-12-25 (auto), Epic Lead): ten bilet naprawia też DW-601 (z biletu 2.3): adopcja strony po restarcie bierze pierwszy cel `page`, a przy nowym oknie może to być zły cel.
