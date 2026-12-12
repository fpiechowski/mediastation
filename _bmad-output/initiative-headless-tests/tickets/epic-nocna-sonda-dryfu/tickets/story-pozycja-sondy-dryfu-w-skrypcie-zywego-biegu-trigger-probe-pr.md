---
id: 7
type: story
title: "Pozycja sondy dryfu w skrypcie żywego biegu: trigger probe, przechwycenie, ocena, raport i kody wyjścia"
parent: epic-nocna-sonda-dryfu
covers: [R4, R6]
after: ["MED-136", "MED-140", "MED-141", "MED-118", "MED-120", "MED-122", "MED-123", "MED-124", "MED-125", "MED-129"]
hitl: false
risk: high
tracker_id: "MED-142"
remote: "nimbalyst://MED-142"
tracker_status: backlog
---

# Pozycja sondy dryfu w skrypcie żywego biegu: trigger probe, przechwycenie, ocena, raport i kody wyjścia

## Description

AD-21 („Kto woła skrypt”), AD-22 („Raport”), AD-23 („Wyzwalacz”, „Wynik”); R4, R6; Done when 2 i 4. Zależy od epiki 6; po jej budowie skrypt `tools/live-run.ps1` ma gotowe: (6.6) plan wywołań i ocenę pozycji, (6.8) `run.jsonl`, `report.json`, linię `LIVE-RUN <verdict> <ścieżka>` i kody wyjścia 0/1/2, (6.10) `Get-IdleVerdict` i config maszyny, (6.11) bezczynność przed i między pozycjami oraz `user-returned`, (6.12) `foreground.lock` i `MS_FOREGROUND_LOCK_OWNER` dla dzieci, (6.13) odmowę `not-under-runner` w sondach Node i `-Manual`, (6.17) start (odmowa przy `live_run = false` i z linked worktree), własny worktree na `master` z `npm ci`/`contracts`/`build:page`/`publish` i pętlę pozycji z parametrami `-Trigger` i `-Scope`. Ten wpis dodaje do tego skryptu jedną pozycję specjalną dla `-Trigger probe`: poza planem z mapy (sonda nie ma wpisu w `coverage-map.json`; decyzja (auto): pozycja nie jest krokiem żadnego checku, więc mapa jej nie zna, a skrypt dopisuje do `items[]` pozycję `id = "drift-probe"`, `mapStatus = "probe"`), w tej kolejności: (a) odmowa, gdy `alreadyRanTonight` (wpis 6) mówi, że raport sondy tej nocy już jest (wynik `could-not-run`; „drugi bieg w jednej nocy” nie ma powodu na liście AD-22, więc builder użyje powodu `busy` i zapisuje wybór w planie; nowy powód to zmiana AD-22: Open w handoffie); (b) przechwycenie (wpis 5) jako dziecko z `MS_FOREGROUND_LOCK_OWNER`; (c) ocena offline (wpis 1) w worktree biegu; (d) wynik pozycji do raportu: `pass` → `pass`; `drift` → `fail`, powód `drift`; `error` → `fail`, powód `error`; `could-not-run` → `could-not-run` z powodem z wpisu 5 (`limit`, `no-session`, `no-profile`, `busy`, `locked`, `user-returned`); `evidence` ma słowo AD-23 (`pass`, `drift`, `could-not-run`, `error`) i ścieżkę surowego zrzutu (nie jego treść). Decyzja (auto): `report.json` ma wartości `result` z AD-22 (`pass`, `fail`, `not-applicable`, `could-not-run`, `excluded`), więc `drift` i `error` z AD-23 nie są wartościami `result`; mapowanie wyżej zachowuje werdykt `red` dla obu. To rozszerzenie powodu `drift`/`error` i `evidence` należy do Winstona (Open w handoffie), a ten wpis go nie zmienia w AD. (e) `allowLocked` (AD-21 `QUNS_NOT_PRESENT`): config `tools/drift-probe.config.json` ma klucz `allowLocked` (domyślnie `false`); gdy `false`, wynik `could-not-run locked` z `Get-IdleVerdict` kończy bieg jak dla innych pozycji; gdy `true`, sonda i pomiar ignorują tylko ten jeden sygnał (`notification` = 1), nie inne. `allowLocked` ustawia człowiek po pomiarze (wpis 9), nigdy agent. (f) Trzymanie locka i zwolnienie w `finally` robi skrypt (6.12); pozycja sama locka nie pisze. Test całości na fałszywych dzieciach: fałszywe przechwycenie (katalog gotowych surowych HTML), prawdziwa ocena offline wpisu 1 na fixture'ach i fałszywe fakty bezczynności z 6.10. Zepsuty fixture daje `red`, kod 1 i `LIVE-RUN red`; fixture bez zmiany daje `green`, kod 0; `limit` daje `could-not-run`, kod 2 (R6, Done when 3 i 4). Nie startuje prawdziwego Edge ani konta.
Pliki: `tools/live-run.ps1` (i plik funkcji obok), `tools/drift-probe.config.json`, testy skryptu.
Recheck przy epic 5: brak. Przed budową builder czyta `tools/live-run.ps1` na `master` (po epice 6) i zapisuje w planie nazwy funkcji 6.6, 6.8, 6.10-6.13 i 6.17, których używa; jeśli któraś jest inna, niż mówi opis epiki 6, ten wpis się dopasowuje, a nie odwrotnie.

## Requirements

Verify: (1) Test skryptu z `-Trigger probe` na fałszywych dzieciach: fixture'y repo jako „zrzut” daje `green`, kod 0, ostatnia linia `LIVE-RUN green <ścieżka>`; zepsuty fixture (zmieniony selektor drivera) daje `red`, kod 1, a `items[]` ma `drift-probe` z `result: fail`, powód `drift` i `evidence` z `drift`; `limit` daje `could-not-run`, kod 2. (2) Raport sondy tej nocy już jest: drugi bieg daje `could-not-run` z powodem z planu, a przechwycenie nie startuje (asercja: dziecko nie wywołane). (3) Dziecko dostaje `MS_FOREGROUND_LOCK_OWNER` równe `pid` skryptu; lock po biegu i po wyjątku nie istnieje. (4) `locked` z `Get-IdleVerdict` przy `allowLocked = false` kończy bieg; przy `true` bieg idzie dalej tylko dla tego sygnału, a `busy` z innego sygnału dalej kończy bieg (przypadek ujemny). (5) `live_run = false` kończy bieg `could-not-run live-run-off`, a dziecko nie startuje. (6) `tools/live-run.ps1 -SelfTest` zielony w obu edycjach. (7) Wspólny `verify` epiki.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-nocna-sonda-dryfu/epic-nocna-sonda-dryfu.md
