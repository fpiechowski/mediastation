---
id: 24
type: story
title: "Skrypt biegu: polecenie L5 dotnet w formie MTP, takie samo jak krok dotnet-test bramki"
parent: epic-zywy-bieg-raz-na-epike
covers: [R5]
after: ["MED-133"]
hitl: false
risk: high
tracker_id: "MED-151"
remote: "nimbalyst://MED-151"
tracker_status: backlog
---

# Skrypt biegu: polecenie L5 dotnet w formie MTP, takie samo jak krok dotnet-test bramki

## Description

Remediacja z retro epiki (2026-12-22, `epic-zywy-bieg-raz-na-epike-retrospective.md`: D1, A3, A7, R1). Done when 5 epiki nie jest spełniony w prawdziwej ścieżce. Ten wpis go naprawia.
Stan na `master` `913b70d6` (ALDER): `tools/live-run/l5.ps1` (ok. :60) buduje polecenie `dotnet test MediaStation.slnx --filter Category=Desktop --logger trx --results-directory <dir>`. `global.json` ustawia runner `Microsoft.Testing.Platform` (MTP). W MTP opcja `--logger` nie istnieje. Próba retro na ALDER (`--no-build`, filtr bez testów): z `--logger trx` kod wyjścia to 5, wyjście ma „Handshake failures” dla obu projektów testów, a plików TRX jest 0. Bramka używa formy MTP: `--report-xunit-trx --results-directory "{trx}" --results-directory-layout per-module` (`tools/run-gates.ps1` ok. :192, krok `dotnet-test`). Bez naprawy pierwszy bieg z `live_run = true` da każdej z 10 pozycji `desktop:<klasa>` wynik `could-not-run no-test`, a Lead napisze 10 ticketów naprawczych (`.agents/skills/fp-lead-core/references/live-run.md` ok. :28). Pozycji `desktop:check-checks-module#<przypadek>` (linie `CASE`) błąd nie dotyczy.
Praca:
(a) Polecenie L5 `dotnet` używa formy MTP bramki: `--report-xunit-trx --results-directory <dir> --results-directory-layout per-module` w miejsce `--logger trx --results-directory <dir>`. Filtr `Category=Desktop` zostaje.
(b) Funkcja, która zbiera pliki TRX biegu L5 (`Read-LiveRunTrx` albo funkcja przed nią), czyta pliki z układu `per-module`: każdy projekt testów pisze swój plik do swojego podfolderu. Builder bierze układ folderów z prawdziwego biegu (d) albo z kodu bramki (`Get-TrxCounts` w `tools/run-gates.ps1`) i zapisuje go w planie.
(c) Reguła synchronizacji, tak jak reguła mutexu (przypadek `gate-mutex-rule-is-the-gate-one`, `tools/live-run.ps1` ok. :3569-3573): przypadek self-testu czyta krok `dotnet-test` w `tools/run-gates.ps1` i polecenie L5 w `tools/live-run/l5.ps1`. Przypadek wymaga w obu tych samych opcji raportu TRX: `--report-xunit-trx`, `--results-directory` i `--results-directory-layout per-module`. Zmiana opcji po jednej stronie daje czerwień.
(d) Test prawdziwego kształtu polecenia. Przypadek uruchamia naprawdę polecenie L5 z (a), z `--no-build` i z filtrem L5 zawężonym do testu, którego nie ma (np. `Category=Desktop&FullyQualifiedName=No.Such.Test`). Nie biegnie żaden test, więc nie otwiera się żadne okno. To nie jest test `Desktop` ani żywy check. Przypadek sprawdza trzy fakty: kod wyjścia to 8 (zero testów; tu to nie błąd) albo 0; kod wyjścia nie jest 5; wyjście nie ma „Handshake failure”. 0 plików TRX przy zero testów to wynik poprawny. Przypadek potrzebuje zbudowanych projektów testów. Builder umieszcza go w miejscu bramki, które biegnie po budowie, i zapisuje w planie to miejsce i czas przypadku. Brak buildu daje czerwień z czytelnym powodem, nigdy PASS.
(e) Self-test przypina nowe polecenie: tekst zdarzenia `dotnet` (`tools/live-run.ps1` ok. :1099, dziś `*--logger trx --results-directory *`) i tekst `dotnetCommand` (ok. :2709-2710) dostają formę MTP. Fałszywe pliki TRX w przypadkach L5 leżą w układzie `per-module`.
Decision (2026-12-22 (auto), Sofia): wpis nie zmienia `tools/run-gates.ps1`. Jeśli builder musi go zmienić, zamyka przy okazji DW-448 i resztę DW-519 (tekst „another gate run or live run holds it”). Wpis nie zmienia architektury: zdanie AD-22 o poleceniu L5 (`dotnet test --filter "Category=Desktop"`, ARCH ok. :1311) idzie do Winstona przez Initiative Leada (retro W2(f)). Wpis nie uruchamia testów `Desktop`, żywego checku, aplikacji ani Edge.
Decision (2026-12-22 (auto), Sofia): risk `high`, bo błąd tego wpisu daje 10 fałszywych ticketów naprawczych w pierwszym żywym biegu i zostawia Done when 5 niespełniony. Kontrola poza kryteriami: plan zapisuje wyjście `dotnet test --help` w trybie MTP na ALDER i pokazuje, że `--report-xunit-trx` i `--results-directory-layout` istnieją, a `--logger` nie.
Pliki: `tools/live-run/l5.ps1`, `tools/live-run.ps1` (self-test), miejsce przypadku (d) (wybór buildera), `deferred-work.md` (Update w DW-517: układ `per-module` prawdziwego TRX).

## Requirements

Verify: (1) Mutacja: polecenie L5 z `--logger trx` w miejsce `--report-xunit-trx` daje czerwień reguły synchronizacji (c) i przypadku (d) (kod 5 albo „Handshake failure”). Plan podaje nazwy przypadków i komunikaty asercji. (2) Mutacja po stronie bramki: inna opcja raportu TRX w kroku `dotnet-test` na kopii źródła daje czerwień reguły (c). (3) Przypadek (d) zielony na ALDER: kod 8 albo 0, brak „Handshake failure”; plan podaje polecenie, kod wyjścia i czas. (4) Przypadki L5 na fałszywym TRX w układzie `per-module` zielone: wszystkie testy klasy `Passed` dają `pass`, brak klasy daje `could-not-run no-test`. (5) `tools/live-run.ps1 -SelfTest` PASS w PowerShell 5.1 i 7 (w bramce `live-run [5.1]` i `[7]`). (6) Bramka raz: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 6.24` daje `GATE PASS` i `MAP covered=<a> live-only=<b> gap=0` (`covered` nie maleje); plan podaje czas bramki i porównuje go z bazą ok. 1840 s (Notes epiki, 2026-12-22). (7) Wspólny `verify` epiki.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike.md
