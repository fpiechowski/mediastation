---
epic: epic-zywy-bieg-raz-na-epike
date: 2026-12-22
verdict: accepted-with-open-items
criteria: declared
headless: true
---

# Retrospektywa: epic-zywy-bieg-raz-na-epike

Bieg: `bmad-retrospective -H`, maszyna ALDER (`ALDER`, płyta `B760 Pro RS/D4`), 2026-12-22. Worktree `early-gorge`, gałąź `doc/epic-epic-zywy-bieg-raz-na-epike-retro`, baza `master` `48b15e40`. Przełącznik `live_run` jest wyłączony (`_bmad/custom/fp-lead-core.toml:28`). Retro czyta pliki, git, plany i metryki. Retro nie uruchamia aplikacji, Edge, żadnego `tools/check-*`, żadnego testu `Desktop`, żadnej bramki i niczego na koncie Netflix. Jedyny bieg retro to dwie próby `dotnet test --no-build` z filtrem `Category!=Desktop&FullyQualifiedName=No.Such.Test` (zero testów; dowód D1).

## Epic summary

Epika: `_bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/` (MED-22), 23 wpisy w `tickets/tickets.toml` (6.1–6.23).

`tickets.py status <folder>`: 23 wpisy, 23 `done` (`status`, `state` i `tracker_status`). `pending_tickets` jest puste. Żaden ticket nie stoi na `built`.

Kolejność budowy (`status`, potwierdzona merge'ami): 6.4, 6.1, 6.5, 6.2, 6.3, 6.22, 6.23, 6.6, 6.7, 6.9, 6.8, 6.10, 6.11, 6.12, 6.13, 6.14, 6.15, 6.16, 6.17, 6.18, 6.19, 6.20, 6.21.

| Ticket | Merge albo commit | Uwaga |
|---|---|---|
| 6.4 `run` jako lista | `cfda354a` | DW-491 (kruchy test bramki) |
| 6.1 powód obowiązkowy (tryb wyłączony) | `d544966a` | plan #1 zatrzymany (`a97743ec`), podział na 6.1 + 6.22 |
| 6.5 osk: osobne `run` | `d74e7e2a` | |
| 6.2 dpad, audio-tiles, smoke | `112b4b91` | |
| 6.3 playback, pause, screens, osk | `ca675355` | Dev #1 stracony przez uśpienie maszyny |
| 6.22 tryb ścisły domyślnie | `40c619da` | DW-495..499 |
| 6.23 `no-content`, `foreground-refused`, `no-build` | `fd80911f` | DW-500..504 |
| 6.6 plan wywołań i ocena z `STEP` | `1e24571c` | DW-505 |
| 6.7 pole `excluded` | `b94f4d41` | |
| 6.9 Edge bez `__COMPAT_LAYER` | `17d37d9d` | |
| 6.8 raport, `LIVE-RUN`, retencja | `a45f3bab` | DW-506, DW-507 |
| 6.10 `Get-IdleVerdict` | `067c7fa7` | DW-508..512 |
| 6.11 bezczynność, hak LL | `3a2151a3` | DW-513..515 |
| 6.12 `foreground.lock` | `7bef0580` | review `917dbbf8` bez zapisu w planie |
| 6.13 `not-under-runner`, `-Manual` | `4d57c351` | DW-516 |
| 6.14 `-DesktopOnly` | `3af5daa2` | |
| 6.15 L5 z TRX i `CASE` | `241b9db1` | DW-517 |
| 6.16 mutex bramki | `1c556532` | **poza osią pierwszego rodzica `master`** (P2); DW-518..520 |
| 6.17 start, odmowa, pętla | `fb3780a0` | |
| 6.18 `live_run` (Process Lead) | `d121ebae`, `4a63952e` | |
| 6.19 flow Leadów (Process Lead) | `2fb981ea`, `cc2fe652`, `a57241de` | |
| 6.20 `AGENTS.md` (Process Lead) | `88cb7a63`, `cc2fe652` | |
| 6.21 zamknięcie | `0e5b939a` | brak nowego DW |

**Zakresy.** Retro liczy zmianę ticketu jako diff merge'a wobec pierwszego rodzica. 6.18–6.20 to commity Process Leada bez merge'a. Widoki zbiorcze czytają `cfda354a^1..0e5b939a`. `git_evidence.py` na tym zakresie: 265 commitów, `merge_count` 40, `merges_measured` 26. Zakres zawiera obce commity: aktualizację BMad 7.2.1 (`105b4708`, `2338c683`), migrację spec (`5f0b5333`..`ad032148`) i commity procesu. Widoki zbiorcze ich nie liczą. 14 niezmierzonych merge'y to merge'e `master` do gałęzi i dwa merge'e gałęzi dokumentów, które przesunęły oś pierwszego rodzica (P2).

**Trace.** `tickets.py trace`: brak zadeklarowanych `REQ`, `INV` i `OKR` w epice (epika starego typu, `covers: [R3, R4, R5, R12]`). `uncovered_ids` puste. `plan_coverage` pokazuje 17 planów bez nazwy `R<n>` z `covers` w tekście planu (np. 6.1 bez `R5`); 6.18–6.20 mają `legacy_done`. To brak odnośnika w planie, nie brak pracy. Kryteria są w `Done when` 1–6.

**Bramka końcowa.** `-Ref 6.21`: `GATE PASS`, suma kroków 1838,9 s, wall 1842 s, `DOTNET 6441/0/0`, `MAP covered=33 live-only=252 gap=0` (plan 6.21:115, :121). To +639 s ponad bazę ok. 1200 s z AD-20 (`architecture-mediastation.md:1191`). Przyrost to self-test skryptu biegu: `live-run [5.1]` 282,7 s i `[7]` 271,9 s. Epic Lead przyjął nową bazę ok. 1840 s `(auto)` (Notes, `epic-zywy-bieg-raz-na-epike.md:81`).

**Żywy bieg.** `live_run = false`, więc skrypt odmówił. Notes: `runId none, sha 90ecd295, verdict not-applicable (live run off)` (`epic-zywy-bieg-raz-na-epike.md:82`, commit `48b15e40`). Żywa ewidencja nie istnieje.

**Koszt** (`build-metrics.jsonl`, 21 ticketów; 6.18–6.20 bez wierszy, bo szły przez Process Leada; drugi wiersz 6.22 to duplikat i jest pominięty): 332,01 USD API-equiv. Plan 125,44 (21 biegów, Opus), dev 130,74 (22 biegi, Sonnet), review 55,41 (6 biegów: 6.8, 6.10, 6.12, 6.16, 6.22, 6.23), Ticket Lead 20,42. Wall ticketów 2355,9 min. Limit tygodniowy: +52 pp. Największe: 6.22 (39,33 USD), 6.23 (36,30), 6.16 (31,99), 6.12 (25,78). Praca nad powodami (6.1 dwa razy, 6.22, 6.23) to ok. 91 USD, ok. 27 % całości (P1).

**Inwentarz ewidencji.** Dostępne: plik epiki z Notes (`epic-zywy-bieg-raz-na-epike.md:51-82`), `tickets.toml`, 23 pliki ticketów, 23 plany, `build-metrics.jsonl` (22 wiersze), `deferred-work.md` (`_bmad-output/initiative-mediastation-mvp/deferred-work.md`), architektura AD-18–AD-22, poprzednie retro `epic-luki-mapy-retrospective.md`, git. Brak: handoffów ticketów (usunięte; brief), logów bramek, plików stanu Leadów, zapisów rozmów sesji. Lekcje procesu pochodzą więc z planów, metryk i gita. Przyczyny przerwy 2026-12-14..2026-12-21 (P6) retro nie ustali.

## Findings

Dyspozycje: **fix now** (pozycja akcji), **defer** (wpis DW, właściciel), **accept** (zapis; kolejne retro tego nie zgłasza).

### Przegląd diffu i spec (D; soczewki adversarial, edge-case, verification-gap)

| # | Ustalenie | Źródło | Granica | Dyspozycja |
|---|---|---|---|---|
| D1 | **Blokujące. Prawdziwe wywołanie L5 `dotnet` nie daje pliku TRX.** `tools/live-run/l5.ps1:60` podaje `--logger trx --results-directory <dir>`. `global.json` ustawia runner `Microsoft.Testing.Platform`. W tym trybie `dotnet test --help` nie ma `--logger`; bramka używa `--report-xunit-trx --results-directory-layout per-module` (`tools/run-gates.ps1:192`). Próba retro na ALDER (`--no-build`, filtr bez testów): z `--logger trx` kod 5 i „Handshake failures” dla obu projektów testów, 0 plików TRX; z `--report-xunit-trx` kod 8 (zero testów), bez błędu uzgadniania. Skutek przy pierwszym biegu z `live_run = true`: każda pozycja `desktop:<klasa>` dostaje `could-not-run no-test` (`l5.ps1:290`). `references/live-run.md:28` traktuje to jak defekt, więc Lead pisze ticket naprawczy na każdą klasę. Self-test przypina zły tekst (`tools/live-run.ps1:1099`, `:2709-2710`). Żaden test nie uruchamia prawdziwego polecenia (`l5.ps1:4-6`). Done when 5 jest spełniony w testach, nie w prawdziwej ścieżce. | `l5.ps1:60`; `global.json`; `run-gates.ps1:192`; `live-run.ps1:1099, 2709-2710`; próba retro | 6.15 ↔ bramka (AD-20) | fix now: R1 |
| D2 | **Błąd przygotowania biegu to zawsze `no-build`.** `Invoke-LiveRunPrepare` (`tools/live-run/start.ps1:359-366, 388-394`) zmienia każdy błąd kroku (`git clean -ffdx` na pliku trzymanym przez osierocony proces, `npm ci` bez sieci) w `no-build` dla każdej pozycji (`report.ps1:378-383`). AD-22 mówi, że `no-build` w biegu to błąd skryptu i Lead go nie ponawia (`architecture-mediastation.md:1257, 1296`). Stan maszyny daje więc tickety naprawcze. Tak samo check zatrzymany limitem 30 min daje `no-step-line` (`start.ps1:219-223`). 6.17 zgłosiło to jako Open dla Winstona (plan 6.17:152-164). | `start.ps1`, `report.ps1`; ARCH:1257, :1296 | 6.17 ↔ AD-22 ↔ 6.19 | defer: DW-NEW-retro-6-1; Winston: W2 |
| D3 | **`excluded` może ukryć nową regresję w tym samym kroku.** `ConvertTo-LiveRunExcluded` (`tools/live-run/plan.ps1:194-202`) zmienia każdy goły `FAIL` kroku w `excluded`. Goły `FAIL` daje też `Write-UnfinishedSteps` dla kroku w toku (`MediaStation.Checks.psm1:2173`) i tekst zatrzymania bez wiersza w `Get-StopReason` (`psm1:2144`). Check, który pada w wykluczonym kroku z nowego powodu, dalej daje `excluded DW-<n>`. Dziś mapa nie ma żadnego `excluded` (ARCH:1302), ale DW-503 dodaje je dla osk F5 i dpad 17 przed `live_run = true`. | `plan.ps1:194-202`; `psm1:2144, 2173`; DW-503 | 6.7 ↔ 6.1/6.22/6.23 | defer: DW-NEW-retro-6-2 (przed DW-503); Winston: W2 |
| D4 | **Wyścig przy braniu locka.** `lock.ps1:43-47`: odczyt stanu, `Remove-Item` przy stanie `dead`, potem `CreateNew`. Dwa biegi, które oba widzą `dead`, mogą trzymać lock razem. Wymaga dwóch biegów naraz. `Acquire` przy ustawionym `MS_FOREGROUND_LOCK_OWNER` zwraca `$false` (`:37`) z `error = null`, więc `busy` nie ma przyczyny w zdarzeniu. | `tools/live-run/lock.ps1:37, 43-47` | 6.12 ↔ 6.17 | defer: DW-NEW-retro-6-3 (low) |
| D5 | **Lock trzymany przez czekanie na mutex bramki.** Lock biegu jest wzięty (`report.ps1:353-363`) przed czekaniem na `Local\MediaStation.Gate`, które trwa do 60 min (`report.ps1:411-414`, `start.ps1:488`). Po czekaniu skrypt znów sprawdza bezczynność (`:425-435`), co jest poprawne. `live-run.md` nie mówi o tym czasie trzymania. | `report.ps1:353-435` | 6.12 ↔ 6.16 | defer: DW-NEW-retro-6-3 (low); Winston: W3 |
| D6 | **Kotwica `$` w wyrażeniu `STEP`.** `plan.ps1:163` i `psm1:2082` używają `$`, a reguła modułu mówi `\z` (`psm1:2035`). Dziś bez skutku, bo linie pochodzą z `-split "\r?\n"`. | `plan.ps1:163`; `psm1:2035, 2082` | 6.6 ↔ 6.1 | defer: DW-NEW-retro-6-3 (low) |
| D7 | **Sprawdzone i czyste.** Zwalnianie mutexu bramki: przy pierwszym checku, przy stopie, na końcu pętli i w `finally` (`report.ps1:337, 511, 526`). Po czekaniu `$previousEnded = $waitStarted` (`:422`). Wyniki L5 a werdykt: `no-test` i `busy` dają `could-not-run`, `no-map-item` daje `fail`. Każdy `tools/check-*.ps1` z `run` w mapie woła `Test-UnderRunner`. Self-test nigdy nie bierze `Local\MediaStation.Gate` (nazwy GUID; strażnik `mutex.ps1:21-29`, `live-run.ps1:3812, 3861`). Raporty i locki self-testu są w `%TEMP%`; dzieci dostają sztuczny `LOCALAPPDATA` (`live-run.ps1:1299-1320`). Jedyny odczyt prawdziwej maszyny to `idle-facts-reader-reads-facts` (`:1437-1444`), tylko odczyt. | przegląd | – | – |

### Widoki zbiorcze (A)

| # | Ustalenie | Źródło | Dyspozycja |
|---|---|---|---|
| A1 | **Delta architektury.** Nowy podsystem `tools/live-run.ps1` z 7 plikami funkcji w `tools/live-run/` (`plan`, `report`, `start`, `idle`, `l5`, `mutex`, `lock`; razem 2358 linii). Kod produktu (`src/`) bez zmian. Jedna nowa zależność między warstwami: `live-run.ps1` ładuje (dot-source) `check-netflix-dpad/verdict.ps1` dla `Get-MapItemExclusion` (6.7, plan 6.7:162-167). Wspólne reguły mają dom w module `MediaStation.Checks.psm1`; ta jedna leży w folderze checku. | `git_evidence.py`; plan 6.7:162-167 | defer: DW-NEW-retro-6-4; ADR-1 |
| A2 | **Rozrost plików.** `tools/live-run.ps1`: 3900 linii, 57 funkcji, ok. 250 linii kodu biegu, ok. 3500 linii self-testu (największe: `Invoke-ProcessCases` 593, `Invoke-StartCases` 566). To plik testów, nie logiki. `tools/MediaStation.Checks.psm1`: 2279 linii, 105 funkcji; łączy teraz natywne wywołania bezczynności, `Get-IdleFacts`/`Get-IdleVerdict`, lock, formaty `STEP`/`CASE`, powody i fetch interceptor. To główny kandydat na „god module”. `tools/check-checks-module.ps1`: 4557 linii (było 2671 po epice 5; +1886), płaski. | `wc -l`; `git_evidence.py` | defer: DW-NEW-retro-6-4 (podział modułu); obserwować w następnym retro |
| A3 | **Mapa duplikatów.** (1) Czytanie TRX: `l5.ps1:90-129` (`Read-LiveRunTrx`) i `run-gates.ps1:300-344` (`Get-TrxCounts`); różnią się DTD i `NotRunnable`. (2) Wyrażenia `CASE`: `l5.ps1:203, 206` i `run-gates.ps1:206-207`. (3) Wyrażenie `STEP`: `plan.ps1:163` i `psm1:2082`. (4) Czekanie na mutex: `mutex.ps1:85-123` kopiuje `Get-GateMutex` (`run-gates.ps1:1025`), z regułą AST synchronizacji (`live-run.ps1:3572-3573`). (5) Uruchamianie procesów: `Invoke-LiveRunProcess` (`start.ps1:179`, `taskkill /T`) i `Invoke-TimedChild`/`Stop-OwnTree` (`run-gates.ps1:240-284`, drzewo CIM ze strażnikiem pid). (6) Czyszczenie `GIT_*` dwa razy (`start.ps1:73-99`, `:196-209`). (7) Reguła `excluded` w `verdict.ps1:112` i kopia w `test-coverage-map.ps1:194-199`; reguła osk `$own` w kopii w teście mapy (6.5). Bezpośredni skutek duplikatu: D1. Polecenie L5 to druga kopia polecenia `dotnet-test` bramki bez reguły synchronizacji, jaką ma mutex. | przegląd; plan 6.5:138; plan 6.7:162 | fix now (polecenie `dotnet`): R1; reszta defer: DW-NEW-retro-6-4 |
| A4 | **Rozbieżność wzorców.** Pięć rejestrów stanu po `id` (`$script:LiveRun{Peek,Invoker,L5,Prepare,Lock}States`) z `[scriptblock]::Create(... -Id ...)`; wpisy nie są usuwane. Żaden inny skrypt `tools/` tego nie robi. | `live-run.ps1` | defer: DW-NEW-retro-6-4 (low) |
| A5 | **Spec a wykonanie: kontrakt powodów zmienił się w czterech ticketach.** 6.1 → 6.2/6.3 → 6.22 → 6.23. Każdy późniejszy ticket zmienił klasę tekstów, które ustawił wcześniejszy: tekst kafli bramki `FAIL` → `no-profile` → `no-content`; teksty treści pause `FAIL` → `busy` → `no-content`; `(foreground lock)` `FAIL` → `lock` → `foreground-refused`; `MediaStation.exe not found` `FAIL` → `COULD-NOT-RUN no-build` (plan 6.23:295-318). Przyczyna: plan 6.1 #1 zatrzymał się (`a97743ec`), bo tryb ścisły czerwienił bramkę; Winston dopisał „Powody od 6.22” w AD-22 w czasie budowy 6.22 (Notes :77-79). Wynik końcowy jest spójny: jeden wynik na powód (ARCH:1300), 0 linii bez powodu w spisie AST (plan 6.22). | plan 6.1, 6.22, 6.23; Notes :77-79 | accept (wynik spójny); proces: X1 |
| A6 | **Spec a wykonanie: granice epiki.** (a) 6.22 zmienił nazwy istniejących przypadków (audio-tiles, foreground-report, pause) wbrew Boundaries (plan 6.22:224, :362). (b) 6.23 zmienił kod wyjścia `home-s10` i `moonlight-host` przy `MediaStation.exe not found` z 1 na 2 wbrew Boundaries; plan zapisał to do cofnięcia przez Epic Leada (plan 6.23:139, :246). (c) 6.15 zmienił `run` przypadków L5 na `... -DesktopOnly`, wbrew decyzji 6.14 D6(b) (plan 6.15:171-178). (d) 6.16 dał powód `busy` po limicie mutexu, nie `gate-mutex` z Notes 2026-12-11/12 (plan 6.16:40, :49). (e) 6.6 dodał wyniki `bad-step-line` i `bad-run`, a 6.15 powody `no-test`, `skipped`, `no-map-item` spoza `$script:StepReasons` (plan 6.6:213-220, 6.15:171). 6.17 twierdzi, że każdy `could-not-run` ma powód z listy modułu (plan 6.17:45); `no-test` nie jest na tej liście. | plany | accept (decyzje `(auto)`, w liście odbioru U3); AD-22: W2 |
| A7 | **Done when: stan.** 1: spełniony (`fp-epic-lead/SKILL.md:30, 34`; `fp-lead-core/references/live-run.md:3, 11, 28, 29, 35, 37-46`; brief etapu nie ma żywego checku, 6.18). 2: spełniony (`pipeline-busy-before-first-item` `live-run.ps1:1470-1475`, `idle-run-busy-before-first-item` `:1737-1752`, w bramce przez `run-all-check-selftests.ps1:10-12`). Luka: przypadki przed pierwszą pozycją używają sygnału `DisplayRequired`; sygnał wejścia przed pierwszą pozycją sprawdzają tylko przypadki jednostkowe 6.10. 3: spełniony (`fp-lead-core.toml:28` `live_run = false`; `live_checks` tylko jako historia; `AGENTS.md:26, 50, 59`; testy 6.12 `pipeline-real-lock-child-sees-own` i inne). 4: spełniony (`AGENTS.md:58`). 5: **nie w prawdziwej ścieżce** (D1); testy na fałszywych wynikach są (`l5-class-missing-is-could-not-run` `:2771`, `l5-no-trx-file-is-no-test` `:2775`, `l5-case-call-with-no-line-is-no-test` `:2832`). 6: spełniony (`pipeline-gate-mutex-held` `:1148-1180`, drugi proces, `could-not-run busy`). | plany; kod | Done when 5: R1 |
| A8 | **Pozostałości starego tekstu.** `AGENTS.md:53` i `_bmad/custom/fp-lead-core.toml:47` mówią „19–23 min” (1150–1165 s), a Notes :81 przyjmują ok. 1840 s. `AGENTS.md:43` mówi „ticket builds and live checks run one after another”, choć ticket nie uruchamia żywych checków. ARCH:1036, :1055 i :1217 dalej nazywają `live_checks`. | pliki | proces: X2; Winston: W1, W4 |

### Proces (P)

| # | Ustalenie | Źródło | Dyspozycja |
|---|---|---|---|
| P1 | **Kontrakt powodów ustalany w trakcie budowy kosztował ok. 91 USD.** Plan 6.1 #1 zatrzymał się (7,2 min, 6,15 USD) na sprzeczności: tryb ścisły czerwieni bramkę, a ticket zakazuje zmiany checków (`a97743ec`). Próba trybu ścisłego na bazie dała 23 z 25 checków czerwonych (plan 6.22:229). Cięcie epiki nie zrobiło tej próby. Potem 6.22 i 6.23 zmieniły klasy tekstów z 6.2 i 6.3 (A5). | `a97743ec`; plan 6.22:229; metryki | proces: X1 |
| P2 | **Oś pierwszego rodzica `master` przechodzi przez gałęzie dokumentów.** `936c857e` („Merge branch 'master' into doc/process-bmad-7-2-1”) i `f1f44da6` („… into doc/process-migration-1-spec”) weszły na `master` przez fast-forward. Ich pierwszy rodzic to gałąź dokumentu. Merge 6.16 `1c556532` jest przodkiem `master`, ale nie leży na `git log --first-parent master`. Grep merge'y z briefu go nie widzi (19 z 20 merge'y ticketów). | `git log --first-parent master`; `git merge-base --is-ancestor 1c556532 master` = 0 | proces: X3 |
| P3 | **6.16 scalony bez zielonej bramki na końcowym kodzie.** Bramka builda na `a59bf74a`: `GATE PASS`, 1841 s (plan 6.16:217). Bramka review na kodzie końcowym: `GATE FAIL`, jeden test .NET poza zmianą (`BrowserHostTests.ForeignDocument_without_hello_close_from_the_menu…`, `navigateFailed`; DW-520). Bramka „6.16-lead”: `GATE FAIL`, `TestWaitTests.AdvanceUntilAsync…` 3,2 s przy granicy 2 s (DW-485). Review skończył `blocked` (plan 6.16:268); ticket jest scalony. Gałąź nie zmienia `src/` ani `tests/`. Bramki 6.17 i 6.21 na późniejszym kodzie: `GATE PASS`. Decyzja o merge'u nie ma zapisu w planie ani w Notes. | plan 6.16:15-23, :217, :263, :268 | accept (późniejsze bramki zielone); Epic Lead: E2; proces: X4 |
| P4 | **Kruche testy w bramce.** W epice trzy czerwone bramki od kruchych testów: 6.9 (DW-494, `TestWaitTests`), 6.16 ×2 (DW-520, DW-485). Do tego DW-491 (6.4, `RunGatesSelfTestPart3Tests…step-timeout`, „file in use”). DW-463 zamknięty przez 5.2 (`4dbdaca5`), w tej epice bez trafień. DW-479 (wzorzec zegara ściany w 11 miejscach, `backlog`) bez trafień. Ten sam wzorzec granicy zegara ściany co DW-463 jest w DW-485 i DW-494 (`TestWaitTests`, granica 2 s). | plany 6.4:113, 6.9:135-137, 6.16:21-23; `deferred-work.md` | defer: DW-485, DW-494, DW-520 (istnieją); proces: X4 |
| P5 | **Plan nie mówi tego, co zrobił kod.** 6.12: commit review `917dbbf8` cofnął „1 or 1.1” planu i dodał rzut wyjątku w `Acquire`; plan bez zmian i bez zapisu bramki dla `917dbbf8`. 6.17: frontmatter `review: ''`, `lenses_ran: []`, choć review był (plan 6.17:11-13). 6.8: `followup_review_recommended: true` mimo zdania „no further review” (plan 6.8:15, :284). 6.13, 6.15: brak czasu bramki. 6.15: po patchach tylko bieg pwsh 7 (plan 6.15:207-213). 6.11: placeholdery `DW-NEW-6.11-1..3` w commicie. | plany | proces: X5 |
| P6 | **Przerwa 2026-12-14 02:21 → 2026-12-21 14:24.** Brak commitów na każdej gałęzi. Żaden plan, Note ani ticket nie zapisuje blokady ani czekania. 6.16 i 6.17 biegły 2026-12-21 obok aktualizacji BMad 7.2.1 i migracji spec. | git; metryki | Open question 2 |
| P7 | **Świeży worktree bez `web/node_modules`.** Pierwszy self-test 6.9 padł na brak `web/node_modules` (plan 6.9:127). Bieg 4 testów 6.13 padł w `l3-mutation.test.mjs` na brak `npm ci`, bez wpisu DW (plan 6.13:237). | plany | proces: X6 |
| P8 | **Drobne odstępstwa procesu.** Gałęzie 6.6 i 6.7 nie dostały nazw `ticket/<ref>-<slug>` (`worktree/molten-lotus`, `worktree/frozen-owl`; plan 6.6:279, 6.7:113). Dev #1 6.3 zginął przy uśpieniu maszyny, bez handoffu (plan 6.3:104). 6.22 dev #2: konflikt w `deferred-work.md` (oba końce pliku). 6.18–6.20 nie mają wierszy w `build-metrics.jsonl`, bo szły przez Process Leada. Plan 6.4 ma resztki wywołania narzędzia (`</content></invoke>`, plan 6.4:163-164). | plany; metryki | proces: X5, X7 |
| P9 | **Czas bramki +639 s od self-testu skryptu biegu.** Grupy (bieg pwsh 7 na ALDER, 282,6 s, 227 przypadków): `Invoke-BreakRuleCases` 151 s (25 procesów potomnych; `break-rule-call-limit` i `break-rule-input-stop` po 32 s, bo czekają na `Start-Sleep -Seconds 20` fałszywego checku, `live-run.ps1:3061`, i 8 s `Test-ProcessGone`, `:3085`), `Invoke-GateMutexCases` 45,5 s (prawdziwe trzymania 8 s i 6 s, `:2408, 2434, 2552, 2619`), `Invoke-ProcessCases` 42 s, `Invoke-StartCases` 28 s (`process-runner-call-limit` 9,3 s, `:3467`). Szwy, które skracają bieg bez utraty dowodu: krótszy sen fałszywego checku i mniejszy limit; mutacje reguł w procesie zamiast procesu potomnego na regułę; trzymania 1–2 s i trzymacz w wątku poza `pipeline-gate-mutex-held` (Done when 6 wymaga drugiego procesu); przypadki BreakRule w jednej edycji. Szacunek przeglądu: ok. 300 s mniej na bramkę. Skrypt biegu jest w Boundaries epiki; Notes :81 mówią „poza Boundaries”. | bieg self-testu w przeglądzie; Notes :81 | fix now (propozycja): R2; Winston: W1 |
| P10 | **Co działało.** 23 z 23 ticketów `done`. Każdy ticket z merge'em ma `GATE PASS` na swoim kodzie albo na kodzie po nim (6.16: P3). Mutacje w planach dały czerwień (6.1, 6.2, 6.5, 6.10, 6.16). Mapa bez zmian liczb: `covered=33 live-only=252 gap=0`. Wszystkie pozycje poprzedniego retro poza U1–U5 wylądowały (follow-through). Flow `process:` dla 6.18–6.20 zadziałał: Process Lead zbudował trzy tickety warstwy agentów z bramką (plan 6.18:58, 6.19:45). Strażnik self-testu złapał wyciek do prawdziwego `%LOCALAPPDATA%\MediaStation\live-runs` w review 6.8 (plan 6.8:270) i został poprawiony. | plany; git | – |

## Behavior verification

Runtime nie był uruchomiony. `live_run = false`, więc skrypt biegu odmawia, a retro nie uruchamia aplikacji, Edge, żywego checku ani testu `Desktop`. Część żywa (L5, checki pod skryptem) zostaje dla pierwszego biegu z `live_run = true`, który włącza użytkownik.

Retro wykonało jedną próbę zachowania bez pulpitu (D1): `dotnet test MediaStation.slnx --no-build --filter "Category!=Desktop&FullyQualifiedName=No.Such.Test"` z `--logger trx` daje kod 5 i błąd uzgadniania obu projektów testów, 0 plików TRX; z `--report-xunit-trx` daje kod 8 (zero testów) bez błędu. To pokazuje, że prawdziwe polecenie L5 nie zadziała. Przegląd uruchomił też `tools/live-run.ps1 -SelfTest` w pwsh 7 na ALDER: 227 przypadków PASS, 282,6 s.

Ewidencja automatyczna z planów (retro nie powtórzyło biegów): bramka `-Ref 6.21` `GATE PASS`, `DOTNET 6441/0/0`, `MAP covered=33 live-only=252 gap=0`, `live-run [5.1]` i `[7]` PASS (plan 6.21:115, :121).

## Previous-retro follow-through

Poprzednie retro: `../epic-luki-mapy/epic-luki-mapy-retrospective.md` (Action items, linie 117–190).

| Pozycja | Właściciel | Wylądowała? | Dowód |
|---|---|---|---|
| R1 → 5.9 (M3 i `install#6` sprawdzają produkt) | Sofia, Epic Lead | tak | `05629d5d`, merge `228f54f1` |
| R2 → 5.10 (`InstallScriptTests` bez prawdziwych danych) | Sofia, Epic Lead | tak | merge `0979bb8b` |
| E1: poprawka Notes o czasie bramki | Epic Lead | tak | `3ab0ed60`; `epic-luki-mapy.md:49` |
| E2: wyjątek `src/` 5.6 w Notes | Sofia | tak | `epic-luki-mapy.md:50` |
| E3: R1, R2 jako tickety | Sofia | tak | `05629d5d` |
| E4: numery DW-484..487 | Sofia | tak | `05629d5d`; wpisy z właścicielem `backlog` |
| X1: `five_hour` przed każdym startem | Process Lead | tak | `f025dd70` (merge `eeb2a61d`); `fp-lead-core/references/ticket-builds.md:27` |
| X2: bieg obciążeniowy trzyma mutex bramki | Process Lead | tak | `f025dd70`; `fp-ticket-lead/SKILL.md:46` |
| X3: jedna reguła dla czerwieni z zewnątrz | Process Lead | tak | `ticket-builds.md:81`; `642e4ef9` |
| X4: nagłówek stanu, `next_watchdog` | Process Lead | tak | `f025dd70`; `fp-lead-core/references/sessions.md:44` |
| X5: `build_metrics.py` nakładanie i przerwa | Process Lead | tak | `f025dd70`; `build_metrics.py:61, 430` |
| X6: czas bramki w toml 19–23 min | Process Lead | tak | `6739caea`; `fp-lead-core.toml:47` (teraz nieaktualne: A8) |
| X7: pomiar bazy bramki na `master` | Process Lead | reguła tak, użycie nie | `ticket-builds.md:63` (`f025dd70`), nie w `fp-epic-lead`; plan 6.21:229: „Notes epiki nie mają nowszej bazy (X7)”. Epika nie zmierzyła bazy po dodaniu self-testu skryptu biegu (P9). |
| W1: AD-18, L1 bez zasobu | Winston | tak | `30bd456f` (merge `36a06525`); ARCH:1048-1050 |
| W2: `reason` przy `covered` w schemacie | Winston, 6.4 | tak | `tools/coverage-map.schema.md:27` |
| W3: AD-20 czas bramki | Winston | tak | ARCH:1191 (1200 s, bieg 5.10, nie 1208 s) |
| ADR: czekanie testów | Winston | tak | `tests/MediaStation.Core.Tests/adr-test-waits-hang-guard-or-fake-time.md` (`30bd456f`) |
| ADR: hook nadzorcy | Winston | tak | `tests/MediaStation.App.Tests/adr-supervisor-stand-in-startup-hook.md` (`30bd456f`) |
| U1–U5: odbiór użytkownika epiki 5 | użytkownik | brak dowodu | brak pliku odbioru w `epic-luki-mapy/`; `tracker_status: backlog` |

Pozycje z Notes tej epiki z poprzednich retro: A4 retro `epic-granica-zywego-checku` (lista miejsc reguły) wylądowała w 6.18 (`d121ebae`, plan 6.18; `git grep live_checks` w `.agents/`, `_bmad/custom/`, `AGENTS.md`, `tools/` daje tylko linie historii). Trzy ADR retro `epic-mapa-pokrycia`: dwa niesie AD-22, trzeci (szew `-Io`) czeka na Winstona (Notes :64, :80).

## Action items

Wszystkie pozycje to propozycje. Retro nic nie stosuje. Nowe tickety dopisuje Sofia przez Epic Leada. Linie `process:` idą przez Program Leada do Process Leada. Zmiany architektury idą przez Initiative Leada do Winstona.

### (a) Remediacja: nowe tickety tej epiki (proponowane)

Sofia (`bmad-agent-po`) dopisuje je jako 6.24 i 6.25, `hitl = false`, `after` 6.21. Żaden nie wymaga żywego biegu, Edge z oknem, testu `Desktop` ani konta.

| # | Ticket | Zakres i verify | Źródło |
|---|---|---|---|
| **R1** | **Polecenie L5 `dotnet` w formie platformy testów (MTP), jak bramka** (6.24) | (a) `l5.ps1:60`: `--report-xunit-trx --results-directory <dir> --results-directory-layout per-module` w miejsce `--logger trx` (dwa projekty testów piszą TRX do jednego folderu). (b) Self-test przypina nowe polecenie (`live-run.ps1:1099`, `:2709-2710`). (c) Reguła synchronizacji jak dla mutexu (`live-run.ps1:3572-3573`): opcje raportu TRX w L5 i w kroku `dotnet-test` bramki (`run-gates.ps1:192`) są te same. (d) Test bramki, który uruchamia prawdziwy kształt polecenia L5 z filtrem `Category!=Desktop&FullyQualifiedName=<brak>` i `--no-build` (zero testów, brak okien) i sprawdza: brak „Handshake failures”, kod różny od 5. (e) `Read-LiveRunTrx` czyta pliki z układu `per-module`. Verify: mutacja `--logger trx` daje czerwień (c) i (d); self-test PASS w 5.1 i 7; bramka `GATE PASS`, `MAP … gap=0`. Testy L0–L4 bez pulpitu. | D1, A3, A7 |
| **R2** | **Krótszy self-test skryptu biegu** (6.25; opcjonalny, decyzja Epic Leada) | Szwy z P9: sen fałszywego checku 2–3 s i limit ok. 0,02 min; mutacje reguł w procesie (`$script:LiveRunBrokenRule`) zamiast procesu potomnego na regułę, poza tymi, które wymagają procesu; trzymania mutexu 1–2 s, trzymacz w wątku poza `pipeline-gate-mutex-held`; przypadki BreakRule w jednej edycji. Verify: liczba przypadków bez spadku; każda mutacja z `break-rule-*` dalej czerwona; `live-run [5.1]` + `[7]` w bramce co najmniej 200 s mniej niż 554,6 s; bramka `GATE PASS`; nowa baza czasu w Notes. | P9 |

Jeśli Epic Lead nie chce R2 w tej epice, R2 idzie jako wpis DW (medium, właściciel `backlog`), a W1 zostaje. R1 nie ma takiej drogi: bez R1 pierwszy żywy bieg daje 10 fałszywych `could-not-run no-test` (10 pozycji `desktop:<klasa>`, wszystkie `live-only`).

### Akcje dla Epic Leada (bez ticketu)

| # | Akcja | Źródło |
|---|---|---|
| E1 | Przez Sofię: dopisać R1 (i R2 albo jego wpis DW) do `tickets.toml`. | (a) |
| E2 | Dopisać w Notes: 6.16 scalony po `GATE FAIL` bramki review i bramki „6.16-lead” na kruchych testach (DW-520, DW-485), na podstawie `GATE PASS` builda na `a59bf74a` i gałęzi bez zmian `src/` i `tests/`; merge `1c556532` jest poza osią pierwszego rodzica `master` (P2). | P2, P3 |
| E3 | Rozstrzygnąć właścicieli wpisów DW, które zostają otwarte (6.21 zostawił to retro; plan 6.21:220, :281). Propozycja: **przed `live_run = true` (ta epika albo remediacja):** DW-503 (osk F5, dpad 17 bez `excluded`; razem z DW-NEW-retro-6-2), DW-505 (`dpad#15` da `fail not-selected`), DW-451 (zła mapa → `exit 1` bez `STEP`), DW-515 (hak LL bez testu pulpitu). **Pierwszy żywy bieg pokaże (decyzja z 2026-12-11, AD-22 `no-step-line`):** DW-431, DW-433, DW-440, DW-444. **Następna zmiana `run-gates.ps1`:** DW-448, DW-519. **`backlog`:** DW-439 (pole podkroku, zmiana schematu), DW-452 (szew wyniku kroku), DW-504 (cdp-reset `needsPerson`), DW-520 (kruchy test). | 6.21; `deferred-work.md` |
| E4 | Przez Sofię: dopisać wpisy DW-NEW-retro-6-1 do `-4` (niżej) i nadać numery przy merge'u tego retro. | D2–D6, A1–A4 |

### Nowe wpisy `deferred-work.md` (proponowane; numer nadaje Epic Lead)

| Wpis | Treść | Właściciel | Severity | Źródło |
|---|---|---|---|---|
| DW-NEW-retro-6-1 | Błąd przygotowania biegu (`git clean -ffdx` na pliku trzymanym przez osierocony proces, `npm ci` bez sieci) daje `no-build` dla każdej pozycji (`start.ps1:359-366, 388-394`; `report.ps1:378-383`), a Lead `no-build` nie ponawia (ARCH:1257) i pisze ticket naprawczy na pozycję. Check zatrzymany limitem 30 min daje `no-step-line` (`start.ps1:219-223`). Rozdzielić stan maszyny od błędu skryptu po decyzji W2. | ta epika (przed `live_run = true`) | medium | D2 |
| DW-NEW-retro-6-2 | `ConvertTo-LiveRunExcluded` (`plan.ps1:194-202`) zmienia każdy goły `FAIL` kroku w `excluded`; goły `FAIL` daje też `Write-UnfinishedSteps` (`psm1:2173`) i tekst bez wiersza `Get-StopReason` (`psm1:2144`). Nowa regresja w wykluczonym kroku daje `excluded`. Rozstrzygnąć przed pierwszym wpisem `excluded` (DW-503). | ta epika (przed DW-503) | medium | D3 |
| DW-NEW-retro-6-3 | Skrypt biegu, drobne: wyścig `dead` → `Remove-Item` → `CreateNew` w `lock.ps1:43-47`; `Acquire` przy ustawionym `MS_FOREGROUND_LOCK_OWNER` daje `error = null` (`:37`); lock trzymany przez czekanie na mutex bramki do 60 min bez zapisu w `live-run.md` (`report.ps1:353-435`); kotwica `$` zamiast `\z` w `plan.ps1:163` i `psm1:2082`. | backlog | low | D4–D6 |
| DW-NEW-retro-6-4 | Duplikaty i rozrost wokół skryptu biegu: czytanie TRX (`l5.ps1:90-129` i `run-gates.ps1:300-344`), wyrażenia `CASE` i `STEP`, dwa uruchamiacze procesów (`start.ps1:179` i `run-gates.ps1:240-284`), dwa czyszczenia `GIT_*` (`start.ps1:73-99, 196-209`), reguła `excluded` w folderze checku (`check-netflix-dpad/verdict.ps1:112`) z kopią w `test-coverage-map.ps1:194-199`, pięć rejestrów stanu po `id` w `live-run.ps1`; `MediaStation.Checks.psm1` 2279 linii i 105 funkcji (bezczynność, lock, formaty, powody, fetch interceptor w jednym module). | backlog | low | A1–A4 |

### (b) Do odbioru użytkownika (lista odbioru)

Epika zmienia narzędzia i flow, nie produkt. `live_run` zostaje wyłączony; włączenie to decyzja użytkownika (Notes :53). Plan odbioru pisze Initiative Lead (`fp-acceptance`, tryb szybki). Żaden punkt nie wymaga konta Netflix.

1. **U1: odmowa przy `live_run = false`.** Z głównego checkoutu: `pwsh -NoProfile -File tools/live-run.ps1`. Oczekiwane: ostatnia linia `LIVE-RUN could-not-run none`, kod 2, brak raportu w `%LOCALAPPDATA%\MediaStation\live-runs`.
2. **U2: odmowa bez skryptu.** `pwsh -NoProfile -File tools/check-smoke.ps1` bez `-Manual`. Oczekiwane: `could-not-run not-under-runner`. Z `-Manual` check biegnie jak dawniej (punkt żywy; tylko gdy użytkownik chce).
3. **U3: decyzje `(auto)` do ewentualnego cofnięcia:**
   - podział 6.1 na 6.1 (tryb wyłączony) i 6.22 (tryb włączony), potem 6.23 (Notes :77-79; A5);
   - 6.22 zmienił nazwy przypadków audio-tiles, foreground-report, pause (A6a);
   - 6.23: `MediaStation.exe not found` w `home-s10` i `moonlight-host` daje kod 2, nie 1 (A6b);
   - 6.15 zmienił `run` przypadków L5 na `-DesktopOnly` wbrew 6.14 D6(b) (A6c);
   - 6.16: po limicie mutexu powód `busy`, nie `gate-mutex` (A6d);
   - 6.16 scalony po czerwonych bramkach na kruchych testach (P3);
   - nowa baza czasu bramki ok. 1840 s, bez ticketu naprawczego (Notes :81; P9, R2);
   - DW-432: duplikat pięciu checków browserhosta i fazy `e2e` przyjęty (Notes :63);
   - trzy ADR retro `epic-mapa-pokrycia` nie powstają (Notes :64, :80);
   - 6.18–6.20 przez Process Leada, bez Ticket Leada (Notes :71, :73);
   - `excluded` i `needsPerson` tylko przy `live-only` i `gap` (Notes :66);
   - `pause-measure.ps1` tylko czyta lock (Notes :67).
4. **U4 (przed pierwszym `live_run = true`):** ustawienia nocy na ALDER (sen, wygaszacz, blokada) i zalogowany profil Netflixa (Notes :54-55). Dev #1 6.3 zginął przy uśpieniu maszyny (P8).

### (c) Proces (linie `process:`; dowód to id pozycji retro)

| # | Linia |
|---|---|
| X1 | `process: fp-epic-lead (cięcie epiki) — gdy epika włącza regułę ścisłą (np. obowiązkowy powód), sesja cięcia robi najpierw próbę trybu ścisłego na master i liczy czerwone checki; tabela klas tekstów (powód, wynik) jest w architekturze przed cięciem, nie w trakcie budowy. W tej epice próba dała 23 z 25 czerwonych dopiero w 6.22, plan 6.1 #1 stanął, a 6.22 i 6.23 zmieniły klasy z 6.2 i 6.3; ok. 91 USD z 332 (retro epic-zywy-bieg-raz-na-epike A5, P1)` |
| X2 | `process: AGENTS.md:53 i _bmad/custom/fp-lead-core.toml:47 — czas bramki "19-23 min" na ok. 31 min (1840 s, Notes epic-zywy-bieg :81, plan 6.21:115) do decyzji Winstona o skróceniu self-testu; AGENTS.md:43 "ticket builds and live checks run one after another" na zdanie o żywym biegu raz na epikę (retro epic-zywy-bieg-raz-na-epike A8)` |
| X3 | `process: fp-lead-core references/doc-merges.md — Lead scala gałąź dokumentu do master tylko jako merge z master jako pierwszym rodzicem (git merge --no-ff na master); nie przesuwa master fast-forwardem na commit "Merge branch 'master' into doc/..."; 936c857e i f1f44da6 zrobiły z osi pierwszego rodzica oś gałęzi dokumentów, a merge 6.16 1c556532 zniknął z git log --first-parent master (retro epic-zywy-bieg-raz-na-epike P2)` |
| X4 | `process: fp-epic-lead i fp-lead-core ticket-builds.md — merge ticketu po GATE FAIL na kruchym teście (wpis DW istnieje, test sam przechodzi, gałąź nie zmienia src/ i tests/) to decyzja (auto) zapisana w Notes epiki z logiem bramki; review w stanie blocked nie kończy się bez takiego zapisu. 6.16 scalony po dwóch czerwonych bramkach bez zapisu (retro epic-zywy-bieg-raz-na-epike P3, P4)` |
| X5 | `process: fp-ticket-lead — przed handoffem Ticket Lead porównuje plan z gałęzią: commit po ostatnim zapisie planu (np. commit review) dostaje wpis w planie i własną bramkę; frontmatter (review, lenses_ran, followup_review_recommended) mówi to, co się stało; plan podaje czas i kod wyjścia każdej bramki. 6.12 917dbbf8 bez zapisu i bez bramki, 6.17 review '' mimo review, 6.13 i 6.15 bez czasu bramki (retro epic-zywy-bieg-raz-na-epike P5)` |
| X6 | `process: tools/ensure-worktree-base.ps1 albo fp-ticket-lead — nowy worktree ticketu dostaje npm ci w web/ przed pierwszym etapem; 6.9 i 6.13 miały czerwone biegi na braku web/node_modules (retro epic-zywy-bieg-raz-na-epike P7)` |
| X7 | `process: fp-process-lead — ticket epiki zbudowany przez Process Leada (6.18-6.20) dopisuje wiersz do build-metrics.jsonl epiki (build_metrics.py), żeby koszt epiki był pełny; Epic Lead i Backlog Lead zmieniają nazwę gałęzi każdego ticketu (6.6 i 6.7 zostały worktree/*) (retro epic-zywy-bieg-raz-na-epike P8)` |

### (d) Dla właściciela architektury (Winston, przez Initiative Leada; retro nie edytuje)

| # | Dokument | Zmiana | Zgłosiły |
|---|---|---|---|
| W1 | AD-20 „Czas bramki” (ARCH:1191) i „Odrzucone” (:1558) | Czas bramki z self-testem skryptu biegu: 1838,9 s suma kroków, wall 1842 s, `-Ref 6.21`, ALDER, 2026-12-22; 554,6 s to `live-run [5.1]` i `[7]`. Decyzja: nowy budżet albo skrócenie self-testu (R2; szacunek ok. 300 s). Próg „ok. 30 min” z :1558 jest prawie osiągnięty. | Notes :81; P9 |
| W2 | AD-22 (powody i wyniki, ARCH:1257, :1296, :1300, :1302, :1311) | (a) Wyniki i powody spoza listy: `bad-step-line`, `bad-run` (6.6), `no-test`, `skipped`, `no-map-item` (6.15); `could-not-run busy` po limicie mutexu, nie `gate-mutex` (6.16). (b) Ranga `excluded` między `could-not-run` a `not-applicable` (6.7). (c) Błąd przygotowania biegu: stan maszyny czy `no-build` (D2). (d) Reguła, który `FAIL` może być `excluded` (D3). (e) Ponowienie także przy `user-returned` i `lock` (6.19, plan 6.19:18-25). (f) Polecenie L5 w formie MTP (`--report-xunit-trx`, układ `per-module`) obok „`dotnet test --filter "Category=Desktop"`” (:1311; D1). | plany 6.6, 6.7, 6.15, 6.16, 6.17, 6.19; D1–D3 |
| W3 | AD-21 (ARCH:1237, :1249) | Lock trzymany w czasie czekania na mutex bramki (D5); `-DesktopOnly` bez odmowy `not-under-runner` (plan 6.14 D6(a)); `pause-measure.ps1` tylko czyta lock (Notes :67). | D5; plan 6.14:180 |
| W4 | AD-19 i miejsca `live_checks` (ARCH:1036, :1055, :1086, :1217) | `__COMPAT_LAYER` nie jest przekazywany żywym checkom od 6.9 (`Start-CheckChildProcess`); ARCH:1036, :1055 i :1217 dalej nazywają `live_checks` (stare znaczenie zniknęło w 6.18). | Notes :70, :74; 6.21 D7 |
| W5 | AD-18 | Decyzja „żywe checki nie mają szwu `-Io`” (albo jej brak) przed ADR `tools/adr-live-checks-have-no-io-seam.md`. | Notes :64, :80 |

## Decision records

Bieg headless: retro tylko proponuje, nic nie zapisuje. W repo są ADR w `src/MediaStation.App/Hosts/Browser/adr-*.md`, `tools/adr-*.md` i `tests/*/adr-*.md`. Żaden nie zapisuje decyzji niżej.

| Propozycja | Plan i commit | Test (trudno odwrócić, zaskakuje, kompromis) | Stan |
|---|---|---|---|
| ADR-1 `tools/live-run/adr-map-exclusion-rule-lives-in-the-dpad-verdict.md`: jedna funkcja reguły `excluded` (`Get-MapItemExclusion`) leży w `tools/check-netflix-dpad/verdict.ps1`; skrypt biegu ładuje ten plik, a test mapy ma kopię reguły. Powód z planu: `check-netflix-dpad` czyta mapę przy starcie (ticket 3.16), więc reguła była już tam; jedno źródło dla checku i skryptu. Kompromis: zależność skryptu biegu od folderu checku i kopia w teście mapy bez reguły synchronizacji (A1, A3). | plan 6.7:162-167; merge `b94f4d41` | zaskakuje bez kontekstu (reguła wspólna poza modułem); kompromis jawny; odwracalna, ale dotyka trzech plików | proponowany, niezapisany |
| ADR-2 `tools/live-run/adr-l5-block-first-under-one-gate-mutex.md`: wywołania L5 biegną na początku planu, jako jeden blok pod jednym mutexem `Local\MediaStation.Gate` (limit 60 min); `-DesktopOnly` biegnie tylko w Windows PowerShell 5.1; po limicie pozycje L5 to `could-not-run busy`, a checki biegną dalej. Powód z planów: testy `Desktop` i przypadki pulpitu używają plików bramki; jeden blok trzyma mutex najkrócej; 5.1, bo przypadki pulpitu tak biegną w bramce. Plan 6.15:174 zakładał mutex na wywołanie; 6.16 wybrał blok. | plan 6.15:171-178; plan 6.16:40-49, :166-173; merge `241b9db1`, `1c556532` | kompromis (blok a wywołanie); zaskakuje (5.1, `busy`); AD-21 nie niesie kolejności ani limitu | proponowany, niezapisany; może wejść do AD-21 przez W2/W3 zamiast ADR |

Inne decyzje nie dostają ADR: jeden wynik na powód i lista powodów niesie AD-22 (ARCH:1300); lock z `MS_FOREGROUND_LOCK_OWNER` i odmowę `not-under-runner` niesie AD-21 (ARCH:1237); `live_run` i flow Leadów niosą `fp-lead-core.toml` i `references/live-run.md`.

## Acceptance verdict

**accepted-with-open-items** (werdykt maszyny po merge'u 6.24 `54e6368a` z zieloną bramką 1838 s; początkowo `rejected` przez D1; kryteria zadeklarowane w pliku epiki, Done when 1–6; brak decyzji człowieka).

- `pending_tickets` jest puste: 23 z 23 `done`.
- Done when 1, 2, 3, 4, 6: spełnione (A7).
- Done when 5: **niespełniony w prawdziwej ścieżce.** Testy na fałszywych wynikach są i są zielone. Prawdziwe polecenie L5 `dotnet` (`l5.ps1:60`) używa opcji `--logger trx`, której runner MTP z `global.json` nie zna; próba retro na ALDER daje kod 5 i 0 plików TRX (D1). Pozycja `desktop:<klasa>` nie może więc pochodzić z TRX: każda da `could-not-run no-test`.
- D1 jest blokujący dla wyniku epiki („żywe checki biegną raz na epikę”): pierwszy bieg z `live_run = true` da 10 fałszywych `could-not-run no-test` (każda z 10 pozycji `desktop:<klasa>` w `tools/coverage-map.json`) i według `live-run.md:28` 10 ticketów naprawczych. 8 pozycji `desktop:check-checks-module#<przypadek>` pochodzi z linii `CASE` i D1 ich nie dotyczy.
- Bramka końcowa `GATE PASS`, 1842 s wall, `gap=0` (plan 6.21:115).
- Jedna remediacja zmienia werdykt: po merge'u R1 (6.24) z zieloną bramką kryteria są spełnione, a werdykt to `accepted-with-open-items` z pozycjami R2, E1–E4, DW-NEW-retro-6-1 do `-4`, X1–X7, W1–W5, U1–U4 i otwartymi wpisami DW (E3).
- Werdykt maszyny nie jest odbiorem użytkownika. Tylko jego „accepted” pozwala Sofii zamknąć epikę.

## Open questions

1. Czy R2 (krótszy self-test) idzie jako ticket 6.25, czy jako wpis DW? Decyduje Epic Lead (Notes :81 mówią „poza Boundaries”, ale skrypt biegu jest w Boundaries).
2. Dlaczego żadna sesja nie pracowała od 2026-12-14 02:21 do 2026-12-21 14:24 (P6)? Bez zapisów sesji retro tego nie ustali.
3. Kto zdecydował merge 6.16 po review w stanie `blocked` (P3)? Plan i Notes tego nie mówią.
4. Czy osierocony proces po checku (`taskkill /T` nie sięga procesów, których rodzic już się skończył) może zablokować `git clean -ffdx` następnego biegu (D2)? Pokaże pierwszy żywy bieg.
5. Ile trwa bramka z self-testem skryptu biegu na UM760 i na runnerze GitHub (W1)?

## Assumptions

- Epika z briefu: folder `_bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/`; `tickets.py status <folder>` bez błędu; `pending_tickets` puste; maszyna ALDER (`ALDER`, `B760 Pro RS/D4`, `B760 Pro RS/D4`).
- Werdykt maszyny `rejected` bez decyzji człowieka. Podstawa: D1 (Done when 5 w prawdziwej ścieżce), sprawdzony w źródle i próbą.
- Zakresy: diff każdego merge'a `Merge ticket 6.<n>` wobec pierwszego rodzica dla przypisania do ticketu; 6.16 przez `1c556532` (poza osią pierwszego rodzica); 6.18–6.20 przez commity Process Leada. `git_evidence.py` raz na `cfda354a^1..0e5b939a` (26 z 40 merge'y zmierzonych). Widoki zbiorcze bez commitów BMad 7.2.1, migracji spec i procesu.
- Plany czytały trzy subagenty (odnośniki `plan 6.x:<linia>`). Follow-through poprzedniego retro, stan DW i metryki sprawdzał subagent. Przegląd diffu: subagent z soczewkami adversarial, edge-case i verification-gap, inline (bez skilla `bmad-review`; zawężenie: jeden przegląd, nie trzy równoległe), z jednym biegiem `tools/live-run.ps1 -SelfTest` w pwsh 7. Retro sprawdziło w źródle: D1 (`l5.ps1:60`, `global.json`, `run-gates.ps1:192`, `live-run.ps1:1099, 2709-2710`, `dotnet test --help`, dwie próby `dotnet test --no-build` z filtrem bez testów), P2 (`git log --first-parent`, `merge-base --is-ancestor`), P3 (plan 6.16:15-23, :217, :263, :268), A7 Done when 3 i 4 (`AGENTS.md:26, 50, 53, 58, 59`, `fp-lead-core.toml:28, 47`), AD-21/AD-22 (ARCH:1191, :1231, :1237, :1249, :1257, :1296, :1300, :1302, :1311).
- Brief wymienia kruche testy DW-463, DW-479, DW-520. Ewidencja: DW-463 zamknięty w 5.2 bez trafień w tej epice; DW-479 bez trafień; DW-520 otwarty (6.16). Trafienia w tej epice to DW-494, DW-485, DW-520 i DW-491 (P4).
- Brief mówi „brak nowego DW w 6.21”: potwierdzone (plan 6.21:123, brak nagłówka `### ` w `fba6994f..0e5b939a`). Epika utworzyła 27 wpisów (DW-491, DW-495..520); 7 zamkniętych.
- Brak transkryptów sesji, handoffów, logów bramek i plików stanu: lekcje procesu z planów, metryk i gita. P3 i P6 podają fakty, nie przyczyny.
- Retro nie pisze wpisów do `deferred-work.md`: DW-NEW-retro-6-1 do `-4` są tylko w tym dokumencie (E4). Dokument to jedyny zapis tego biegu.
- Propozycje R1, R2, E1–E4, X1–X7, W1–W5, U1–U4 i dwa ADR są bez zgody człowieka (headless).

**Aktualizacja 2026-12-22 (auto), Epic Lead:** 6.24 (MED-151) scalony jako 54e6368a, bramka GATE PASS (1838 s). D1 usunięte: polecenie L5 ma formę MTP. Werdykt maszyny zmieniony z rejected na accepted-with-open-items. To nie jest odbiór użytkownika.
