# Pomiar DW-301 (ticket 10.8)

Dane pomiaru z 2026-11-24, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), Notatnik 11.2609.11.0. Opis, tabela macierzy M0-M8 i wnioski: `## Implementation Notes` planu `../spike-diagnoza-dw-301-seria-sendinput-do-notatnika-gubi-kolejnosc-plan.md`.

- `run-matrix.sh` — sterownik komórek (`M0`, `M1a`, `M1b`, `M2a`, `M2b`, `M3a`, `M3b`, `M4`-`M8`); uruchamiany z bash w katalogu repozytorium, pisze do `%TEMP%\dw301`. Pomiar serii to test `Dw301_burst_measurement_opt_in` (zmienne `MEDIASTATION_DW301_*`, opis w jego komentarzu).
- `M*.jsonl` — po jednej linii JSON na serię (klasa wyniku, treść dokumentu testu, wpisy logu sinka, czasy). Komórki M3b, M4, M5, M6 (8 plików), M7, M8 z przebiegu po pierwszej poprawce `Take`; `M3a.jsonl` (50 serii, wszystkie `ok`) z powtórki po poprawkach przeglądu.
- `summary-matrix.tsv` — komórka, liczba serii, liczba niepowodzeń (M1a-M2b to przebiegi `dotnet test`, reszta to serie).
- `progress-after-patch.log` — powtórka po poprawkach przeglądu (`Take` z najwyżej 3 stuknięciami Alt, bez Alt przy Notatniku osoby): `M2a` 30/30, `M1a` 10/10 (grupa), `M3a` 50/50 serii `ok`. Pierwsza próba powtórki (23:32) zderzyła się z zablokowaną sesją: testy pominięte przez `SkipWithoutDesktop` nie liczą się i zostały powtórzone.

Logi pełnych przebiegów `dotnet test` (M0, M1, M2) zostały w `%TEMP%\dw301\logs` i nie są w repozytorium.
