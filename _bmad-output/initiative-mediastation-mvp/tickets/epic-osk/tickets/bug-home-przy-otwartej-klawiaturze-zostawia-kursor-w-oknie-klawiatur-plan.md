---
title: "Home przy otwartej klawiaturze zostawia kursor w oknie klawiatury, choć Gotowe i Back go odsuwają"
ticket: 24
status: done
---

## Wynik (2026-11-15 (auto), Build lead, ran on UM760 MEDIASTATION / F7BSI / EliteMini Series)

Kończy się kryterium 3 („bez zmiany”), bez zmiany kodu. Decyzja Winstona (AD-8 „Kursor stoi tam, gdzie go zostawiono”, `7c04ee0`) usuwa odsuwanie kursora w całości, więc zamknięcie przez Home nie ma czego robić inaczej niż „Gotowe” i Back: żadne nie rusza kursora.

Dowód (ticket 8.23, scalony `74f9458`, E2E próba 2 na HEAD `3e87882`, plan 8.23, sekcja `## E2E checks`): `check-osk-netflix.ps1` kod 0; rekordy `cursor-still-home-1`, `-2`, `-3` mają drift 0 px po każdym Home (to samo dla `cursor-still-back` i `cursor-still-click-outside`); `SetCursorPos` nie występuje w `src/` (test źródła tego pilnuje). `check-netflix-dpad.ps1` kod 0, kroki 1-17.
Nie wystąpiło na żywo: Home ze źródłem `remote` (kontrola wstrzykuje `keyboard`); pokrywają je testy jednostkowe 8.21.
