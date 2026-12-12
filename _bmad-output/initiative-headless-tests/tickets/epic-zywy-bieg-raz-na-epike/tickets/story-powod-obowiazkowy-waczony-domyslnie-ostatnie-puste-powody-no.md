---
id: 22
type: story
title: "Powód obowiązkowy włączony domyślnie: ostatnie puste powody NOT-APPLICABLE i COULD-NOT-RUN w checkach i przypadkach bramki (DW-450, DW-452)"
parent: epic-zywy-bieg-raz-na-epike
covers: [R5]
after: ["MED-113", "MED-115", "MED-117", "MED-116"]
hitl: false
risk: medium
tracker_id: "MED-147"
remote: "nimbalyst://MED-147"
tracker_status: backlog
---

# Powód obowiązkowy włączony domyślnie: ostatnie puste powody NOT-APPLICABLE i COULD-NOT-RUN w checkach i przypadkach bramki (DW-450, DW-452)

## Description

Dokończenie pracy (1) z Notes z 2026-12-06; AD-22 („Powód obowiązkowy”). Wpis 1 daje odrzucenie pustego powodu jako tryb wyłączony domyślnie (podział 6.1: decyzja 2026-12-12 (auto), Epic Lead i Sofia, trasa B plus C). Ten wpis usuwa z checków i przypadków bramki ostatnie puste powody, a potem włącza tryb domyślnie. Po nim `Write-StepResult` rzuca błąd przy pustym powodzie we wszystkich checkach, a skrypt biegu (wpis 6) może ufać modułowi: linia bez powodu to błąd checku (`fail no-reason`).
Zakres liczy builder na swoim `master` po wpisach 1, 2, 3 i 5: grep w planie na każde wywołanie, które drukuje albo przypina `NOT-APPLICABLE` albo `COULD-NOT-RUN` bez powodu (w tym `Write-StepResult`, `Write-MissingSteps`, `Stop-CouldNotRun`, `Write-RunSteps`, tablice `Expect` przypadków). Wpisy 2 i 3 zmieniają część checków przez `Get-StopReason`; nie powtarzaj ich pracy. Poniższa lista to wskazówki z 2026-12-12 (HEAD `496c847d`, przed wpisami 1-5; fakty z `6.1-plan-handoff.md`), nie kontrakt; numery linii się przesuną:
(a) Osiem kopii `Write-MissingSteps` w `tools/check-browserhost-{action,adopt,cdp-reset,errors,reconnect,reload,restart,tracer}.ps1` (parametr `-Reason` domyślnie `''`) i kopia w `tools/check-release-package.ps1` (ok. :181, bez powodu w ogóle). Kroki po przerwie dostają `COULD-NOT-RUN` bez powodu. Użyj wspólnej funkcji brakujących kroków z wpisu 1 (powód z listy) albo daj powód każdemu wywołaniu; kopia zostaje tylko, gdy w każdej ścieżce ma powód. Wywołania bez powodu: `check-browserhost-action.ps1` (ok. :465), `check-browserhost-reload.ps1` (ok. :431 i :508), `check-browserhost-cdp-reset.ps1` (ok. :237), `check-release-package.ps1` (ok. :181-188).
(b) `Stop-CouldNotRun` w `tools/check-netflix-dpad.ps1` (ok. :379-421): dwanaście wywołań bez `-StepReason` (brak exe, `page\runtime.js`, manifestu sterownika, `apps.json`, `input.json`, `FOCUS_RING*`, tokenu pola tekstu, osierocony backup, brak klawisza w `input.json`). Zasób, którego zabrakło, daje powód z listy; wywołanie przy produkcie, który nie dał wyniku, daje `FAIL` (reguła niżej).
(c) `tools/check-run-entries.ps1`: ok. :772-776 każdy krok innych scenariuszy `check-osk-netflix` to `NOT-APPLICABLE` bez powodu w każdym biegu; ok. :807-851 przypadki `Test-OskStepCase` (`5b`, `6b`-`7`, `F4`, `F5`, `M3`, `F1`-`F-end`) bez powodu. Kroki scenariusza, który nie biegnie, dostają powód z tabeli niżej.
(d) Self-testy i przypadki pinujące: `tools/check-netflix-pause.ps1` (ok. :1595-1605), `tools/check-smoke.ps1` (ok. :967), `tools/check-audio-tiles.ps1` (`Write-RunSteps`, ok. :474 i :746-759; jego `Get-NotApplicableText` i przypadki `stand-in requested`), `tools/check-dpad-verdict.ps1` (ok. :419-431, czysty check bramki).
(e) Przypadki bramki w `tools/check-checks-module.ps1` (ok. :2465-2493): `Get-NoExeProblems` oczekuje `STEP <id> COULD-NOT-RUN` bez powodu (przypadki `browserhost-action-could-not-run` i `browserhost-reload-could-not-run`); zmień oczekiwanie na linię z powodem razem ze zmianą checku. Nie zmieniaj nazw przypadków.
Teksty bez powodu (decyzja 2026-12-12 (auto), Sofia; AD-22 daje nieznanemu tekstowi `FAIL`). Reguła: zasób, którego zabrakło (konto, profil, blokada, zajęty port), to `COULD-NOT-RUN` z powodem z listy; sytuacja maszyny albo człowieka to `NOT-APPLICABLE` z powodem z listy; produkt, który nie dał tego, na co czekał, to `FAIL` (zostaje). Dla tekstów, które wpis znalazł w checkach 2026-12-12, builder użyje najbliższego istniejącego powodu z tabeli; propozycja nowego powodu to zmiana AD-22 (Open dla Winstona):
- `stand-in requested` (check dostał żądanie zastępnika zamiast prawdziwej aplikacji) i krok scenariusza, który nie biegnie (osk, audio-tiles): `NOT-APPLICABLE`; teraz `no-hardware:stand-in` albo `no-hardware:other-scenario` (wzór `no-hardware:<rodzaj>` jest otwarty); propozycja nowego powodu: `not-requested`.
- `the gate has N tile(s), so ...` (konto ma za mało kafli): `NOT-APPLICABLE no-profile`.
- `a skip or next-episode button is showing ...` i `no title with N s left ...` (stan treści, którego check nie wybiera): `NOT-APPLICABLE busy`; propozycja nowego powodu: `no-content`.
- `F1/F4/F5/M1: ... (foreground lock)` (system odmówił pierwszego planu oknu): `COULD-NOT-RUN lock`; propozycja nowego powodu: `foreground-refused` (`lock` oznacza `foreground.lock` skryptu).
Builder zapisuje w planie tabelę „tekst → wynik i powód” ze zmianą każdego tekstu. Jeśli któryś tekst nie pasuje do reguły, zostaje `FAIL` i builder zapisuje to pod Open w handoffie. Kod wyjścia i tekst `VERDICT` checków zostają; wpis zmienia tylko linie `STEP`, tak jak wpisy 2 i 3.
Na końcu: wpis włącza tryb obowiązkowego powodu domyślnie (z wpisu 1; wartość domyślna `$true`, tryb wyłączony zostaje osiągalny tylko jawnym przełącznikiem w przypadkach bramki, żaden check go nie używa) i usuwa z modułu opis „puste dozwolone”. Wpis zapisuje w planie liczbę wywołań, które zmienił, a nie wpisuje jej do testu.
Pliki: `tools/check-browserhost-*.ps1`, `tools/check-release-package.ps1`, `tools/check-netflix-dpad.ps1` (i `tools/check-netflix-dpad/*.ps1`), `tools/check-run-entries.ps1`, `tools/check-netflix-pause.ps1`, `tools/check-smoke.ps1`, `tools/check-audio-tiles.ps1`, `tools/check-dpad-verdict.ps1`, `tools/check-osk-netflix.ps1` i jego podskrypty (jeśli zostało), `tools/MediaStation.Checks.psm1`, `tools/check-checks-module.ps1`, `deferred-work.md` (Update w DW-450 i DW-452 z tym, co zamknięte).
Recheck: przypadki `check-checks-module.ps1` dopisz obok istniejących; nie zmieniaj nazw ani liczby cudzych przypadków. Pozycje mapy (`tools/coverage-map.json`) bez zmian.

## Requirements

Verify: (1) Po zmianie: `grep` albo reguła AST w planie nie znajduje wywołania `Write-StepResult` z `NOT-APPLICABLE` lub `COULD-NOT-RUN` bez powodu w `tools/check-*.ps1` (lista zmienionych miejsc w planie). (2) Wartość domyślna trybu to włączony: przypadek bramki, w którym `Write-StepResult` z pustym powodem rzuca błąd bez żadnego przełącznika, i przypadek, w którym `Get-StepLineProblems` zgłasza linię `STEP <id> NOT-APPLICABLE` bez powodu (przypadki czerwone na wartości domyślnej `$false` z wpisu 1; wpis podaje ich nazwy i komunikaty asercji w planie). (3) Przypadek ujemny: jawne wyłączenie trybu w teście drukuje linię bez powodu (tryb wyłączony działa tylko tam, gdzie test go prosi). (4) Self-testy zmienionych checków zielone w obu edycjach (`tools/run-all-check-selftests.ps1`), a `tools/check-checks-module.ps1 -NoDesktop` zielone, razem z `Get-NoExeProblems` po zmianie oczekiwania. (5) Bramka raz: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` daje `GATE PASS` i `MAP covered=<a> live-only=<b> gap=0` (`covered` nie maleje), z trybem włączonym domyślnie. (6) W planie: tabela „tekst → wynik i powód” i lista propozycji nowych powodów dla Winstona (Open w handoffie). (7) Wspólny `verify` epiki.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike.md
