# Żywe checki nie mają ogólnego szwu `-Io`; ścieżkę żywą sprawdza żywy bieg (L7), a logikę werdyktu czyste funkcje (L4)

Status: przyjęta 2026-12-22 (auto), Winston, po epic-zywy-bieg-raz-na-epike (retro, sekcja (d), W5) i epic-mapa-pokrycia (retro, propozycja tego ADR); ran on ALDER. Wiąże AD-18 (warstwy L4 i L7) i AD-22 („Protokół kroków”, punkt „Bez szwu `-Io` w żywych checkach”) w `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`.

Tracer ticketu 3.2 dał żywemu checkowi szew wejścia i wyjścia (`-Io`): bieg na fałszywych faktach, bez pulpitu i bez konta. Ticket 3.7 go odrzucił (plan 3.7, `:148`), a retro epic-mapa-pokrycia zaproponowało ten ADR (`_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia-retrospective.md:101`, `:296`). Decyzja nie miała właściciela w architekturze (`Notes` epic-zywy-bieg-raz-na-epike z 2026-12-11 i z 2026-12-22). Stan na `master` `c538a80e`: 35 plików `tools/check-*.ps1`, z tego 28 żywych checków z deklaracją `$Steps`. Żaden nie ma parametru `-Io`. Wewnętrzny szew `[hashtable]$Io` ma tylko czysty check `tools/check-release-package.ps1` (`:175`, `:213-215`).

Decyzja: żywy check nie dostaje ogólnego szwu `-Io`.

- Ścieżkę żywą (prawdziwe okno, Edge na kopii profilu, konto serwisu) sprawdza żywy bieg (L7, AD-21).
- Błąd protokołu kroków ląduje bezpiecznie w ocenie skryptu biegu: brak linii kroku to `could-not-run no-step-line`, zła linia to `fail bad-step-line`, linia bez powodu to `fail no-reason` (`tools/live-run/plan.ps1:159-174`). Strażnik kroków w teście mapy pilnuje deklaracji `$Steps` i wywołań `Write-StepResult` (AD-22).
- Logika, która może zmienić regresję produktu w `PASS` albo w „nie dotyczy”, idzie do czystej funkcji z testem L4, jak `tools/check-netflix-dpad/verdict.ps1` (czysty check `check-dpad-verdict` w bramce) i `Get-StopReason` (`tools/MediaStation.Checks.psm1:2097`).
- Ticket naprawczy może dać szew jednemu checkowi, gdy tej logiki nie da się wyjąć do czystej funkcji. Szew nie jest wymagany i nie jest wzorcem dla innych checków.

Odrzucone: szew `-Io` we wszystkich 28 żywych checkach (tracer 3.2). Każdy check dostałby drugą ścieżkę kodu, a test na fałszywych faktach sprawdzałby tę ścieżkę, a nie prawdziwe okno i serwis. Klasy wad, które łapie tylko ścieżka żywa, zostałyby tam, gdzie są.

Kompromis: kod ścieżki żywej poza czystymi funkcjami nie ma testu bez pulpitu (DW-431). Jego wadę pokazuje dopiero żywy bieg, a do `live_run = true` żaden bieg go nie uruchamia. Dowód: plan 3.7 (`:148`), DW-431, `Notes` epic-zywy-bieg-raz-na-epike (`:64`, `:80`), `tools/check-release-package.ps1:175`.
