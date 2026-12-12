---
id: 12
type: story
title: "foreground.lock pisze tylko skrypt biegu; MS_FOREGROUND_LOCK_OWNER dla procesów potomnych"
parent: epic-zywy-bieg-raz-na-epike
covers: [R4]
after: ["MED-122", "MED-123"]
hitl: false
risk: high
tracker_id: "MED-124"
remote: "nimbalyst://MED-124"
tracker_status: backlog
---

# foreground.lock pisze tylko skrypt biegu; MS_FOREGROUND_LOCK_OWNER dla procesów potomnych

## Description

Done when 3; AD-21 („`foreground.lock`”). (a) `Get-ForegroundLockState` w `tools/MediaStation.Checks.psm1` i `lockHolder` w `tools/netflix-probe-common.mjs` traktują lock z `pid` równym zmiennej `MS_FOREGROUND_LOCK_OWNER` jak wolny dla dziecka; żadne dziecko nie pisze ani nie usuwa locka. Format rekordu bez zmian; reguła Node dla nieczytelnego pliku zostaje ostrzejsza (zawsze zajęty), a reguła PowerShella zostaje przy 5 s. (b) Jedna tabela przypadków (brak pliku, plik bez JSON młodszy i starszy niż 5 s, `pid` żywy, martwy, użyty ponownie, `pid` ze zmiennej) biegnie w L4 dla obu języków (jak 4.21: ten sam plik danych czytają `check-checks-module.ps1` i test Node). (c) Skrypt biegu (`tools/live-run.ps1`) bierze lock na cały bieg, zapisuje swój `pid`, przekazuje go dzieciom w `MS_FOREGROUND_LOCK_OWNER` i zwalnia w `finally`; dziecko, które nie ma zmiennej, widzi lock jako zajęty. (d) Dziś lock pisze `tools/pause-measure.ps1` (zapis `CreateNew` i zwolnienie w sekcji „Foreground lock”, ok. l.357-384; jego self-test czyta stan przez moduł, ok. l.1794-1832; numery to wskazówki z 2026-12-12). `Get-ForegroundLockState -Path -OwnerPid` zwraca dziś `free`, `own`, `dead` albo `held`; pid ze zmiennej `MS_FOREGROUND_LOCK_OWNER` ma dać dziecku `own` (builder zapisuje wybór w planie). Decyzja (auto): po tym wpisie `pause-measure.ps1` locka nie pisze; po powrocie biegnie jako pozycja skryptu (AD-21), a samo zadanie `MediaStation-PauseMeasure` nie jest zarejestrowane od 2026-11-05. Zmiana pause-measure to minimalne usunięcie zapisu i usunięcie jego testów zapisu; pomiar ekranów i przepisanie przepływu pause-measure należą do epic-nocna-sonda-dryfu (Boundaries). Builder czyta `pause-measure.ps1` i zapisuje w planie, co zostało. Opis locka w `AGENTS.md` (ostatni punkt „Acceptance and verification”) zmienia wpis 20. Wpis z DW (lock w checkach: `check-smoke`, `check-supervise` itd. czytają stan przez `Get-ForegroundLockState -OwnerPid 0`) nie wymaga zmian checków: builder sprawdza, czy z `-OwnerPid 0` zmienna działa, i zapisuje to w planie.
Pliki: `tools/MediaStation.Checks.psm1`, `tools/netflix-probe-common.mjs` (+ test Node), `tools/live-run.ps1`, `tools/pause-measure.ps1`, plik danych tabeli przypadków (np. `tools/fixtures/foreground-lock-cases.json`), `tools/check-checks-module.ps1`.
Recheck przy epic 5: brak zależności; sprawdź `tools/run-all-check-selftests.ps1` pod kątem wykrycia testu Node.

## Requirements

Verify: (1) Jedna tabela przypadków daje ten sam wynik w PowerShellu (obie edycje) i w Node; przypadek ujemny: zmiana jednego wiersza bez zmiany kodu jednej strony daje czerwień tej strony. (2) Przypadek: skrypt na fałszywym kroku dziecka ustawia `MS_FOREGROUND_LOCK_OWNER`, dziecko bez zmiennej widzi lock jako zajęty; po `finally` pliku nie ma (także po wyjątku). (3) `grep` w planie: poza `live-run.ps1` żaden skrypt w `tools/` nie tworzy ani nie usuwa `foreground.lock` (pause-measure po zmianie); self-test pause-measure zielony. (4) Wspólny `verify` epiki.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike.md
