---
id: 25
type: story
title: "Headless Edge w testach startuje bez __COMPAT_LAYER"
parent: epic-kontrakt-strony-headless
covers: [R9]
after: [23]
hitl: false
risk: medium
tracker_id: "MED-111"
remote: "nimbalyst://MED-111"
tracker_status: backlog
---

# Headless Edge w testach startuje bez __COMPAT_LAYER

## Description

Źródło: Epic Lead, 2026-12-11, maszyna ALDER (odtworzone). Po restarcie powłoki agentów mają `__COMPAT_LAYER=DetectorsAppHealth`. `msedge.exe` uruchamia się wtedy ponownie z `--edge-skip-compat-layer-relaunch`, a pierwszy proces kończy się kodem 0, więc harness L3 pada z „Edge exited (code 0) before DevToolsActivePort appeared”: 82 testy L3 i `l3-mutation` są czerwone. Bez tej zmiennej Edge działa. Host aplikacji usuwa ją już dla swoich procesów potomnych (`src/MediaStation.App/Hosts/Browser/BrowserProcess.cs`, `adr-browserhost-strips-compat-layer-from-browser-env.md`).
Zakres: każdy launcher Edge, którego używają testy i bramka, usuwa `__COMPAT_LAYER` ze środowiska procesu potomnego i nie zmienia środowiska wywołującego. Miejsca: `web/page/edge/harness.ts` (`spawn`, ok. linia 345); przypadki Edge w `tools/check-checks-module.ps1` (`Invoke-EdgeHeadlessCases`, `Start-Process`, ok. linia 367) i `Start-CheckBrowser` w `tools/MediaStation.Checks.psm1` (ok. linia 1158). `Start-CheckBrowser` startuje Edge tylko dla żywych checków, a testy wołają go tylko w przypadkach odmowy: gdy plan go poprawia, dowodzi tego zaślepką zamiast Edge (bez żywego checku i bez Edge z oknem), a punkt (2) `verify` go nie obejmuje. Plan sprawdza, które z nich zmienna psuje, i szuka innych launcherów Edge w testach i bramce. `openServiceProfile` w `tools/cdp.mjs` już ją usuwa (linie 400–401, asercja w `tools/cdp.test.mjs`): ticket tego nie zmienia i tylko potwierdza, że test jest zielony.
Nie zmienia flag Edge, hosta w `src/` ani żywych checków. Harness dotyka też 4.23, więc ten ticket idzie po nim.

## Requirements

Verify: (1) Test ustawia `__COMPAT_LAYER` i sprawdza, że każdy poprawiony launcher przekazuje procesowi potomnemu środowisko bez tej zmiennej, a środowisko wywołującego się nie zmienia (co najmniej: harness L3 i launcher w PowerShellu). Przypadek ujemny: ten test jest czerwony na starej logice jako asercja, nie błąd kompilacji (gdy potrzebny jest szew, plan dodaje minimalny stub na bazie albo testuje przez istniejący interfejs); plan zapisuje nazwy czerwonych testów i komunikaty asercji. Test nie uruchamia Edge z oknem. (2) Ze zmienną `__COMPAT_LAYER=DetectorsAppHealth` w powłoce wywołującej: `npm run test:edge` zielone, `skipped=0`, bramka `GATE PASS` (w tym `l3-mutation` i siedem przypadków Edge). (3) `node --test tools/*.test.mjs`, `npm run typecheck`, `npm test` i `dotnet test --filter "Category!=Desktop"` zielone. Żywe pozycje: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless.md
