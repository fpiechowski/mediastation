---
id: 12
type: story
title: "Skrypt rejestracji bierze okno z commitu master, jak bieg, i odmawia przy niezacommitowanym configu"
parent: epic-nocna-sonda-dryfu
covers: [R4]
after: ["MED-145"]
hitl: false
risk: medium
tracker_id: "MED-163"
remote: "nimbalyst://MED-163"
tracker_status: backlog
---

# Skrypt rejestracji bierze okno z commitu master, jak bieg, i odmawia przy niezacommitowanym configu

## Description

Remediacja z retro epiki (2026-12-23, `epic-nocna-sonda-dryfu-retrospective.md`: D2, R3, W3). Skrypt rejestracji i bieg czytają różne kopie configu. `tools/register-drift-probe-task.ps1` (ok. :363-367; komentarze ok. :21 i :363) czyta okno z pliku roboczego `<główny checkout>\tools\drift-probe.config.json` i nazywa go „config, który czyta żywy bieg”. Bieg czyta config z commitu `refs/heads/master` głównego checkoutu: `allowLocked` przez `git show <sha>:tools/drift-probe.config.json` (`tools/live-run/start.ps1` ok. :449-472), a `tonight` i przechwycenie z drzewa biegu na tym SHA. Skutek: użytkownik wpisuje okno (krok użytkownika 5) i nie commituje. Zadanie startuje o nowej godzinie, a `tonight` widzi puste okno z commitu i daje `fail error` (`no-window`) co noc.
Praca:
(a) Tryb `-Register` i tryb podglądu bez `-ConfigPath` biorą okno z tekstu `git show refs/heads/master:tools/drift-probe.config.json` głównego checkoutu, czyli z tego samego ref co bieg (`$script:LiveRunMasterRef` w `start.ps1`).
(b) Gdy plik roboczy różni się od tego tekstu w kluczu, który czyta zadanie albo bieg (`windowStart`, `windowEnd`, `allowLocked` i klucz limitu zadania; builder sprawdza listę w kodzie i zapisuje ją w planie), skrypt odmawia: `REFUSED config-not-committed: <klucze>`, kod 2, i nic nie rejestruje. Brak pliku w commicie albo brak ref `master` daje odmowę z czytelnym powodem, nigdy rejestrację z pliku roboczego.
(c) `-ConfigPath` z trybem podglądu działa jak dziś (osoba albo test ogląda inne okno). Z `-Register` jest dalej zabroniony.
(d) Pomoc (`.SYNOPSIS`, ok. :21) i komentarz przy odczycie (ok. :363) mówią prawdę: okno pochodzi z commitu `master`, jak w biegu. Lista powodów `REFUSED` w pomocy ma `config-not-committed`.
Decision (2026-12-23 (auto), Sofia; retro Open question 4): źródłem jest commit `master`, a różnica pliku roboczego daje odmowę. Nie wystarcza sam odczyt pliku roboczego ani cichy odczyt commitu. Powód: bieg czyta tylko commit, a odmowa pokazuje użytkownikowi niezacommitowaną zmianę, zamiast zarejestrować stare okno bez słowa. Kroki użytkownika 5 i 7 w Notes epiki mówią „commit na `master`” od 2026-12-23 (Sofia, retro E4). Zdanie AD-23 o źródle okna skryptu rejestracji idzie do Winstona przez Initiative Leada (retro W3). Ten wpis nie zmienia architektury.
Decision (2026-12-23 (auto), Sofia): risk `medium`: błąd daje `fail error` co noc, ale nie sięga konta i jest widoczny w raporcie. Wpis nie rejestruje zadania na ALDER (jak wpis 8). Self-test buduje definicję w pamięci i używa repozytorium git w folderze tymczasowym.
Pliki: `tools/register-drift-probe-task.ps1` (kod i self-test). Wpis nie zmienia `tools/live-run*` ani `tools/drift-probe-summary.mjs` (pliki wpisu 11), więc wpisy 11 i 12 mogą biec równolegle. Gdyby builder musiał zmienić plik wpisu 11, czeka na jego merge i zapisuje to w planie.

## Requirements

Verify: (1) Self-test na repozytorium git w folderze tymczasowym: commit bez okna i plik roboczy z oknem dają `REFUSED config-not-committed`, kod 2, bez rejestracji; commit i plik roboczy równe (z oknem) dają podgląd `NOT-REGISTERED (use -Register)`, kod 0, z godziną wyzwalacza z commitu; różnica pliku roboczego tylko w kluczu spoza listy (b) (na przykład `devicesPath`) nie daje odmowy. (2) Brak pliku configu w commicie albo brak ref `master` daje odmowę z powodem, kod 2. (3) Mutacja: odczyt okna z pliku roboczego w miejsce commitu daje czerwień przypadku (1); plan podaje nazwę przypadku i komunikat asercji. (4) `-ConfigPath` z podglądem: dotychczasowe przypadki przechodzą bez zmiany; z `-Register`: odmowa jak dziś. (5) `tools/register-drift-probe-task.ps1 -SelfTest` PASS w PowerShell 5.1 i 7; krok `selftests` bramki dalej wykrywa skrypt. (6) W planie: zadanie `MediaStation-DriftProbe` nie jest zarejestrowane na ALDER (komenda sprawdzająca i jej wynik). (7) Wspólny `verify` epiki.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-nocna-sonda-dryfu/epic-nocna-sonda-dryfu.md
