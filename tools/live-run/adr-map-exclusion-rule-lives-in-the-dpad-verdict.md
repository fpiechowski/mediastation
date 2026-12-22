# Reguła pola `excluded` mapy leży w `tools/check-netflix-dpad/verdict.ps1`, a skrypt żywego biegu ładuje ten plik

Status: przyjęta 2026-12-22 (auto), Winston, po epic-zywy-bieg-raz-na-epike (retro, „Decision records”, propozycja ADR-1); ran on ALDER. Wiąże AD-22 („Protokół kroków”, punkty o wykluczeniu kroku) w `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`.

Pole `excluded` pozycji mapy (`tools/coverage-map.json`) zmienia czysty `FAIL` znanego czerwonego kroku w wynik `excluded` (AD-22). Regułę, czy pole jest dobre (wpis `DW-<n>`, pozycja kroku checku, status `live-only` albo `gap`), ma jedna funkcja: `Get-MapItemExclusion` w `tools/check-netflix-dpad/verdict.ps1:112-125`. Ten plik leży w folderze jednego checku, ale reguła jest wspólna. `check-netflix-dpad` czyta pole przy starcie od ticketu 3.16. Skrypt żywego biegu ładuje plik przez dot-source (`tools/live-run.ps1:181-182`) i woła funkcję dla każdej pozycji (`tools/live-run/plan.ps1:252`). Test mapy ma własną kopię reguły (`tools/test-coverage-map.ps1:194-199`). Czytelnik `tools/live-run/` nie spodziewa się zależności od folderu checku.

Decyzja: reguła zostaje w `tools/check-netflix-dpad/verdict.ps1`. Skrypt biegu ładuje z tego pliku tylko funkcje. Jedno źródło reguły dla checku i dla skryptu biegu jest ważniejsze niż miejsce pliku.

Odrzucone: druga kopia reguły w `tools/live-run/` (dwie kopie mogą się rozejść, a `excluded` ukrywa `FAIL`, więc rozejście ma niebezpieczny kierunek); przeniesienie teraz do `tools/MediaStation.Checks.psm1` (moduł ma już ok. 2279 linii i 105 funkcji; przeniesienie bez zmiany zachowania należy do porządku DW-524).

Kompromis: skrypt biegu zależy od folderu checku, a test mapy ma kopię reguły bez testu zgodności (DW-524). Zmiana reguły zmienia więc oba pliki w tym samym commicie. Ticket, który przenosi funkcję (DW-524), zmienia też `tools/live-run.ps1:181-182` i ten ADR. Dowód: `tools/live-run.ps1:181-182`, `tools/live-run/plan.ps1:194-202`, `:252`; plan 6.7 (`:162-167`), merge `b94f4d41`.
