---
id: 9
type: story
title: "Żywe checki startują Edge bez __COMPAT_LAYER, a Start-FetchInterceptor wymaga jednej strony (DW-476, DW-467)"
parent: epic-zywy-bieg-raz-na-epike
covers: [R5]
after: ["MED-113", "MED-117", "MED-147", "MED-149"]
hitl: false
risk: medium
tracker_id: "MED-121"
remote: "nimbalyst://MED-121"
tracker_status: backlog
---

# Żywe checki startują Edge bez __COMPAT_LAYER, a Start-FetchInterceptor wymaga jednej strony (DW-476, DW-467)

## Description

Dwie poprawki modułu, obie przed pierwszym biegiem z `live_run = true`. (a) DW-476: `Start-CheckBrowser` w `tools/MediaStation.Checks.psm1` (używają go `check-hotfix-driver.ps1` i `check-supervise.ps1`) i `tools/check-shell-long-title.ps1` (headless `Start-Process`) startują Edge bez zmiennej `__COMPAT_LAYER`, tak jak robi to od 4.25 harness L3 i `Start-HeadlessEdgeProcess` w `check-checks-module.ps1` (wzór: `Start-Process`, zmienna usunięta tylko na czas startu, bez przekazywania potoku wywołującego; zob. DW-478, DW-475). Test bez Edge: funkcja budująca środowisko dziecka (czysta, na fałszywym środowisku, także w innej wielkości liter nazwy) i przypadek, że `Start-CheckBrowser` używa jej; żaden test nie startuje prawdziwego żywego checku. (b) DW-467: `Start-FetchInterceptor` wybiera cel przez `Select-CdpPageTarget` (`about:blank` pierwsze), a przed 4.6 rzucał błąd „no single page target”. Przywróć regułę „dokładnie jedna strona (poza `edge://` i `devtools://`) albo błąd” lokalnie w `Start-FetchInterceptor`, bez zmiany `Select-CdpPageTarget` i wspólnej tabeli `tools/fixtures/cdp-targets.json` (4.21). Przypadek: lista celów z `about:blank` i stroną serwisu daje błąd, nie wybór. (c) Pułapka w `AGENTS.md` o `__COMPAT_LAYER` („Known pitfalls”, „Remove this entry when DW-476 is done”) znika we wpisie 20, nie tu (ten sam plik co wpis 18). AD-19 mówi dziś, że żywe checki przekazują zmienną; poprawka AD-19 to sprawa architektury (Open w handoffie), nie tego wpisu. Decyzja (2026-12-12 (auto), Sofia): DW-476 ma w `deferred-work.md` właściciela `backlog` (wpis z przeglądu 4.25); epika przejmuje go decyzją z Notes z 2026-12-11, a builder wpisuje w Update zmianę `owner` na `epic-zywy-bieg-raz-na-epike`. Nie zamyka DW-468 (stary filtr DW-409 w `Start-CheckBrowser` i siedmiu narzędziach należy do migracji DW-404 i epic-nocna-sonda-dryfu); jeśli builder zmienia linię `type=page` w `Start-CheckBrowser`, zapisuje to w DW-468.
Pliki: `tools/MediaStation.Checks.psm1`, `tools/check-shell-long-title.ps1`, `tools/check-checks-module.ps1` (przypadki), `deferred-work.md` (DW-476, DW-467, DW-478).
Recheck (epic 5 scalona): ticket 5.2 (DW-470) jest scalony; przypadek `fetch-interceptor-live-lets-another-origin-through` nie ma limitu zegara ściany. Nie zmieniaj jego nazwy ani logiki. Pułapka `__COMPAT_LAYER` w `AGENTS.md` jest od 2026-12-12 zawężona do żywych checków (`71348e3e`); nadal znika dopiero we wpisie 20.

## Requirements

Verify: (1) Przypadki bramki (bez Edge): środowisko dziecka nie ma `__COMPAT_LAYER` w żadnej wielkości liter, a reszta zmiennych jest zachowana; `Start-CheckBrowser` i `check-shell-long-title.ps1` używają tej funkcji (AST); ujemny: wywołanie bez niej daje czerwień. (2) `Start-FetchInterceptor` na fałszywej liście celów: jedna strona wybrana, `about:blank` plus strona serwisu to błąd, zero stron to błąd. (3) DW-476 i DW-467 zamknięte z wynikiem. (4) Wspólny `verify` epiki.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike.md
