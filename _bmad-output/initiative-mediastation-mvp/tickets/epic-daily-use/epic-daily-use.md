---
type: epic
title: "Codzienne użycie pod telewizorem"
parent: initiative-mediastation-mvp
covers: [CAP-2, CAP-3, CAP-4, CAP-5, CAP-6, CAP-7, CAP-9, CAP-12]
after: []
assignee: ""
refined: true
risk: medium
tracker_id: "MED-7"
remote: "nimbalyst://MED-7"
---

# Codzienne użycie pod telewizorem

## Description

Wszystkie epiki MVP są zamknięte (2026-11-29), ale kilka znanych braków blokuje codzienne użycie MediaStation na UM760 pod TV. Produkt jest zainstalowany przez `tools/install.ps1` i aktualizuje się sam przez wbudowany kanał wydań (AD-17). Ta epika usuwa te blokady: handoff i okres próbny aktualizacji, które mogą zostawić zadanie bez supervisora albo bez drogi powrotu (DW-356, DW-357, DW-328, DW-376), przycisk aktualizacji, który w trakcie dobowego sprawdzenia daje błąd (DW-380), Home, który przy zawieszonym shellu otwiera przeglądarkę (DW-31, bilet 10 z backlogu), hook zdjęty przez system bez wykrycia (DW-333), obce okno Edge po wybudzeniu (bilet 24 z backlogu), pasek zadań po ponownym wejściu do przeglądarki (bilet 18 z backlogu), kiosk i OSK po wyłączeniu i włączeniu TV (DW-40), wyciszenie, które zostaje po awarii (DW-321), oraz kropkę zakładki ściśniętą poziomo (bilet 19 z backlogu). Od 2026-11-29 kontrole na żywo są wyłączone, więc każdy wpis dowodzi zachowania testami jednostkowymi, integracyjnymi, self-testami i symulatorami, a prawdziwe użycie pod TV sprawdza użytkownik w odbiorze całej epiki na UM760.

## Outcome

Eliza codziennie używa MediaStation pod TV bez pomocy autora, także po aktualizacji, wybudzeniu, wyłączeniu TV i awarii; sygnałem jest success signal specu (7 kolejnych seansów, tydzień bez prośby o pomoc).

## Done when

1. Aktualizacja (AD-17, po decyzjach wpisu 1): handoff na nową wersję zawsze zostawia żywego supervisora. Nowy supervisor przeżywa koniec starego i instancji zadania (DW-356). Gdy nowy supervisor zginie zaraz po starcie, zadanie wraca na bieżącą wersję i ta wersja dalej działa pod supervisorem (DW-357). Restart Windows albo wylogowanie w okresie próbnym nie gubi drogi powrotu (DW-328). Błąd configu w okresie próbnym nie zostawia wersji na stałe na liście odrzuconych (DW-376). Dowód: `dotnet test` z testami `SupervisorRun`, `RollbackPolicy` i handoffu, każdy pada na kodzie przed poprawką.
2. Przycisk aktualizacji: jedno OK przy dostępnej nowszej wersji kończy się pobraniem i nową wersją także wtedy, gdy w tej chwili biegnie dobowe sprawdzenie (DW-380; EXPERIENCE → Przycisk aktualizacji). Dowód: test Updatera i Orchestratora.
3. Home (AD-8, AD-15): Home z pilota przywraca ekran główny i nie otwiera przeglądarki domyślnej, także przy zawieszonym shellu (DW-31), po wybudzeniu z obcym oknem na wierzchu (bilet 24) i po tym, jak system zdjął hook klawiatury, gdy żaden klawisz nie był trzymany (DW-333). Dowód: testy z fałszywym zegarem, fałszywym API okien i fałszywym hookiem; `tools/check-home-s10.ps1 -SelfTest`, gdy wpis zmienia tę kontrolę.
4. Okno (AD-1, AD-9, AD-15): każde wejście do aplikacji `web` ma tę samą kolejność komend okna co pierwsze, bez drogi, która odsłania pasek zadań (bilet 18; dowód: test na fałszywym API okien). Po zmianie trybu wyświetlania (wyłączenie i włączenie TV, inna rozdzielczość) otwarta OSK przelicza położenie na monitorze shella, a log ma wpis `displayChanged` z granicami monitora, shella i okna na pierwszym planie (DW-40; dowód: testy z symulowanym zdarzeniem zmiany ekranu). Pokrycie ekranu przez kiosk i shell sprawdza użytkownik z tego wpisu logu w odbiorze na UM760.
5. Audio (AD-5): po awarii MediaStation następny start odcisza każdy proces, który MediaStation wyciszyła, także gdy jego sesja zniknęła z miksera przy żywym procesie (DW-321). Dowód: test z fałszywym backendem sesji.
6. Kropka zakładki ma co najmniej 24 px odstępu od napisu i od prawej krawędzi pigułki, wyśrodkowana w pionie (bilet 19). Dowód: Vitest w `web/`.
7. Weryfikacja zintegrowana na bieżącej maszynie: `dotnet test --filter "Category!=Desktop"` raz, a przy zmianie `web/` lub `tools/` kontrole scalenia z `_bmad/custom/fp-lead-core.toml`; każdy żywy punkt w planie wpisu ma `not-applicable` z powodem `live checks off`. Prawdziwe użycie (instalacja z wydania, aktualizacja przyciskiem, restart Windows w okresie próbnym, wybudzenie, TV off/on, pilot przy zawieszonym shellu) sprawdza użytkownik w odbiorze epiki na UM760.
8. Każdy otwarty wpis rejestru z `owner: epic-daily-use` ma `status: done` albo `Update` z datą, powodem i nowym właścicielem.

## Boundaries

Supervisor, handoff, okres próbny i Updater (`src/MediaStation.Core/Supervise/`, `src/MediaStation.App/Supervise/`, `src/MediaStation.App/Update/`, `Orchestrator.Update.cs`), hook wejścia i jego watchdog (`src/MediaStation.App/Platform/Input/`), Home i okna (`WindowManager`, ścieżka wybudzenia, BrowserHost przy przywróceniu okna), okno OSK przy zmianie ekranu, dziennik wyciszenia (`AudioRouterEngine`, `AudioMuteJournal`) i styl kropki zakładki w `web/shell`.

- Nie: profile Netflixa i profil z PIN-em (DW-87, DW-88), `initiative-headless-tests` (kontrole na żywo, sondy, testy Desktop), ustawienia Moonlighta i hosty natywne (`initiative-shell-moonlight-settings`), HBO i Disney+ (`initiative-streaming-hbo-disney`), MCP (`initiative-ai-assistant-mcp`).
- Nie: moment zastosowania pobranej wersji w trakcie seansu (DW-383): to decyzja UX i architektury, właściciel zostaje `ux (Sally), architecture (Winston)`.
- Nie: zmiana `.github/workflows/release.yml` i tag `v<semver>` (tag publikuje GitHub Release, decyzja użytkownika).
- Must not change: handoff przy udanym starcie nowej wersji, rollback po 3 nieudanych startach, adopcja żywych aplikacji po restarcie, kolejność mute → minimize przy Home (AD-5).

## References

- parent — _bmad-output/initiative-mediastation-mvp/initiative-mediastation-mvp.md, Done when 3 i 4
- parent — _bmad-output/initiative-mediastation-mvp/spec-mediastation/spec-mediastation.md, Capabilities CAP-2, CAP-3, CAP-4, CAP-5, CAP-6, CAP-7, CAP-9, CAP-12
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-1 (tryb `--kiosk`), AD-5, AD-8, AD-9, AD-10, AD-15, AD-17
- ux — _bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md, Component Patterns → Przycisk aktualizacji, State Patterns → Przełączenie okna poza pilotem; _bmad-output/initiative-mediastation-mvp/ux-mediastation/DESIGN.md, `tab-running-dot`
- ledger — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-31, DW-40, DW-321, DW-328, DW-333, DW-356, DW-357, DW-376, DW-380
- retro — _bmad-output/initiative-mediastation-mvp/tickets/epic-deploy-resilience/epic-deploy-resilience-retrospective.md, R1, R2, R6

## Notes

- Decision (2026-11-29, decyzja użytkownika; wykonanie Sofia, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): nowa epika `epic-daily-use` w `initiative-mediastation-mvp` według planu „co dalej” z handoffu Sofii po `a904e2ae`. Zakres od użytkownika: DW-31 z biletem 10, bilet 24, DW-40, DW-333, DW-321, DW-328, DW-356, DW-357, DW-376, DW-380 i DW-383 tylko, jeśli są małe, bilety 18 i 19, jeśli są małe i dotyczą tego samego użycia pod TV. Poza zakresem: DW-87, DW-88, testy headless, ustawienia Moonlighta, HBO i Disney+, MCP.
- Decision (2026-11-29 (auto), Sofia): DW-380 w zakresie: jedna bramka Updatera dla sprawdzenia i pobrania, mała zmiana, a EXPERIENCE już mówi „jedno OK”. DW-383 poza zakresem: retro epic-deploy-resilience (R11, P6) mówi, że moment zastosowania wersji to decyzja UX i architektury, nie wpisu; pobranie startuje tylko po OK użytkownika, więc przypadek jest rzadki.
- Decision (2026-11-29 (auto), Sofia): bilety 18 i 19 w zakresie: oba są małe, mają pełne kryteria (`refined: true`) i są widoczne na TV przy każdym wieczorze. Bilety 10, 18, 19 i 24 przechodzą z `backlog/` do tej epiki przez `tickets.py move` (nowe `id` w epice, stare w Notes każdego biletu).
- Decision (2026-11-29 (auto), Sofia): cięcie na wpisy po jednym zachowaniu, w lane według kodu. Lane decyzji: wpis 1 (Winston: AD-17 i AD-8). Lane supervisora (ten sam kod `SupervisorRun`, handoff, `RollbackPolicy`): 2 → 3 → 4. Lane Updatera: 5. Lane wejścia (`InputHub`, `HookWatchdog`): 10 → 6. Lane okien (`WindowManager`, BrowserHost, okno OSK): 13 → 11 → 7. Audio: 8. Web: 12. Sweep: 9 na końcu. Kolejność budowy (tabele `tickets.toml`): 1, 2, 3, 4, 5, 8, 10, 6, 13, 11, 7, 12, 9.
- Decision (2026-11-29 (auto), Sofia): wpis 1 to sesja Winstona w worktree wpisu (jak 13.3 w epic-netflix-player), bo DW-328, DW-376 i DW-357 zmieniają regułę AD-17, a DW-333 regułę AD-8 (tekst każdego wpisu rejestru to mówi). Zmiana architektury idzie do repo przez merge Epic Leada. W tym czasie żadna inna inception nie czyta architektury: to jedyna otwarta epika inicjatywy. Ta sesja (Sofia) nie zmienia architektury.
- Decision (2026-11-29 (auto), Sofia): bez tracer bulleta przez wszystkie warstwy: to epika poprawek na działającym produkcie, a każdy wpis ma własną ścieżkę. Pierwszy wpis kodu to 2 (handoff zostawia żywego supervisora), bo to najbardziej ryzykowna i najmniej pewna ścieżka: zła aktualizacja zostawia Elizę przed pulpitem bez supervisora. Wpis 2 dowodzi, że aktualizacja z kanału wydań jest bezpieczna, zanim inne wpisy dadzą nowe wydania.
- Decision (2026-11-29 (auto), Sofia): DW-356 i DW-357 w jednym wpisie (2): to jedno zachowanie (po handoffie zawsze jest żywy supervisor) w tym samym kodzie (`SupervisorHandoffPlatform.StartSupervisor`, `SupervisorRun.TryHandoff`).
- Decision (2026-11-29 (auto), Sofia): każdy wpis ma `hitl = false`, a `verify` działa przy wyłączonych kontrolach na żywo: testy jednostkowe i integracyjne, `-SelfTest`, symulatory. Żywe punkty (UM760 pod TV, prawdziwy pilot, sen i wybudzenie, restart Windows) są `not-applicable` z powodem `live checks off` i idą do odbioru użytkownika na UM760.
- Decision (2026-11-29 (auto), Sofia): sweep jest wpisem 9 i czeka na wszystkie inne. Bez zamykającego zestawu end-to-end: kontrole na żywo są wyłączone, a pełne sprawdzenie to odbiór użytkownika na UM760.
- Decision (2026-11-29 (auto), Sofia): 13 wpisów, trochę więcej niż typowe 8–12, ale epika zostaje jedna: wspólny wynik to codzienne użycie pod TV i jeden odbiór na UM760.
- Decision (2026-11-29 (auto), Sofia): bez `after` na epice: każda epika, której kod ta epika zmienia (3, 5, 6, 8, 11), ma `status: done`.
- Decision (2026-11-29 (auto), Sofia): bilety z backlogu zachowują pliki z pełnymi kryteriami. Bilet 10 dostaje pełne kryteria w tej sesji, bo był szkieletem (`refined: false`), a bug wymaga kryteriów przed startem. Kryteria biletów 18 i 24, które wymagają żywego przebiegu, mają w `verify` wpisu zamiennik z testów; żywa część idzie do odbioru na UM760.
- Decision (2026-11-29 (auto), Sofia, kontrola zbioru przez subagenta, sekcje Ticket, Set i Dependencies): przyjęte poprawki: kolejność tabel według lane, `covers` w plikach wpisów 11–13, `verify` wpisu 1 obejmuje `deferred-work.md`, mapa decyzji wpisu 1 na wpisy, właściciel `epic-daily-use` w rejestrze; przyjęte sugestie: dwie przyczyny DW-31 w punkcie (6) wpisu 1 i w bilecie 10 (plan S10: brak `keyEnter` przy duchu) z wynikiem „przyczyna poza produktem”, test wpisu 13, który pada przed poprawką (wybudzenie w trybie `shell`), CAP-2 w `covers` (wybudzenie), dziennik wpisu 8 zgodny z AD-5 (bez usuwania przy końcu procesu), węższy Done when 4, linia o tracer bullecie.
- Decision (2026-11-29 (auto), Sofia, sekcja Dependencies przy cięciu): wspólny kod bez `after`. Wpisy 2, 3 i 4 (`SupervisorRun`) stoją w łańcuchu `after`; 6 czeka na 10 (`InputHub`, `InputPolicy`). Wpisy 3 i 7 zmieniają różne miejsca `CompositionRoot.cs`, 4 i 5 różne miejsca Updatera (lista odrzuconych i bramka), 5 i 13 różne pliki klasy `Orchestrator` (`Orchestrator.Update.cs`, `Orchestrator.Startup.cs`). Epic Lead buduje wpisy po kolei, każdy z `master` po scaleniu poprzedniego, więc te pary nie dostają `after`, które nie jest warunkiem wstępnym.
- Decision (2026-11-29 (auto), Sofia): pliki liści dla każdego bugu: wpisy 2, 3, 4, 5, 6 i 8 mają pliki z pełnymi kryteriami (`tickets.py pull`), bo bug wymaga ich przed startem; wpisy 10–13 mają pliki z backlogu. Story 1, 7 i 9 budują się z `tickets.toml`. Kryteria wpisów 2, 3, 4, 6 i 10 odwołują się do decyzji wpisu 1, więc gdy Winston zmieni zakres, Epic Lead uruchamia Sofię do przeglądu tych plików przed ich startem.
- Open question: odbiór tej epiki na UM760 (`fp-acceptance`) potrzebuje TV na HDMI i prawdziwego pilota; DW-40 od 2026-10-30 czeka na TV. Kto prowadzi odbiór, decyduje Initiative Lead.
- Decision (2026-11-29 (auto), Sofia, remediacja po retro): RM1 (B1, restart Windows albo wylogowanie w okresie próbnym nie liczy się jako nieudany start) i RM2 (B3, `ConfigFolderStamp` także dla pliku skopiowanego ze starszą datą zapisu) to nowe wpisy 14 i 15 (ref 14.14 i 14.15), `hitl = false`, każdy z plikiem liścia z pełnymi kryteriami; kolejność budowy 14, potem 15 (oba dotykają supervisora, różne pliki, bez `after`). RM3 (B4, B5, B18) to DW-396 z właścicielem: odbiór epic-daily-use na UM760 (punkt 10), potem wpis naprawczy. RM4 to DW-397 (brzegi supervisora B7, B8, B10–B14, B17) i DW-398 (`IsChromiumKiosk` dla Electrona, B19), backlog po MVP. B2 to DW-378, B6 to DW-392: bez nowych wpisów. Wpis 14.14 zaczyna się sesją Winstona w worktree wpisu, jeśli sposób wykrycia końca sesji jest nową regułą AD-17 (jak 14.1 i 14.12).
- Decision (2026-11-29 (auto), aktywacja magazynu `nimbalyst`, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): epika ma element trackera MED-7 (Epic, status `active`) i należy do inicjatywy MED-6. Plik nie ma `status`, ale wszystkie wpisy epiki są `done` i epika czeka na odbiór, więc według `board.md` (kontener jest `in-progress` od startu pierwszego wpisu) status w trackerze to `active`, nie `planned`. Wpisy epiki są `done`, więc nie są publikowane.
