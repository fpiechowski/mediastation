---
epic: epic-kontrakt-strony-headless
date: 2026-12-11
verdict: accepted-with-open-items
criteria: declared
headless: true
closeout: 2026-12-11
---

# Retrospektywa: epic-kontrakt-strony-headless

Bieg: `bmad-retrospective -H`, maszyna ALDER (`B760 Pro RS/D4`), 2026-12-11. Worktree `warm-beaver`, gałąź `doc/epic-kontrakt-strony-headless-retro`, baza `master` `8731720`. Żywe checki są wyłączone. Retro czyta pliki, git, logi bramek i metryki. Retro nie uruchamia aplikacji, Edge z oknem, żadnego `tools/check-*` w trybie żywym ani niczego na koncie Netflix. Retro nie uruchamia bramki: pomiar końcowy robi Epic Lead (brief).

Domknięcie: drugi bieg `bmad-retrospective -H`, ALDER (`B760 Pro RS/D4`), 2026-12-11. Worktree `dusty-obsidian`, gałąź `doc/epic-kontrakt-strony-headless-retro-closeout`, baza `master` `e8a2c2d0`. Ten bieg dopisuje sekcję „Domknięcie po remediacji” i zmienia Action items, werdykt, listę odbioru i Assumptions. Reszta dokumentu to stan z pierwszego biegu (19 ticketów, `master` `8731720`).

## Domknięcie po remediacji (4.20–4.26)

`tickets.py status <folder>`: 26 wpisów, 26 `done`; `pending_tickets` jest puste. Remediacja to 4.20–4.24 (R1–R5) i dwa tickety dodane w czasie remediacji: 4.25 i 4.26. Merge'e (`git log --grep "Ticket: initiative-headless-tests/epic-kontrakt-strony-headless/4.2"`): `6dadc659` (4.24), `839be040` (4.22), `7c962ca3` (4.26), `974a163c` (4.20), `93a592a4` (4.23), `b23b66fa` (4.21), `031efe47` (4.25). Ostatni wpis ticketu: `e8a2c2d0` (4.25 done).

### Pozycje R1–R5

| # | Ticket | Wylądowała? | Dowód | Zastrzeżenie |
|---|---|---|---|---|
| R1 | 4.20 | tak | merge `974a163c`; przypadki `edge-cases-called` (wywołanie usunięte albo owinięte w `if (-not $NoDesktop)` daje `CASE FAIL`) i `edge-only-runs-the-seven-cases` (7 `CASE PASS`); bramka 3 `GATE PASS`, `vitest-edge` 107 (`4.20-merge-gate-3.log`; handoff dev 4.20) | reguła czyta pozycję wywołania, nie przepływ sterowania (zapis w pomocy skryptu, handoff dev 4.20) |
| R2 | 4.21 | tak | merge `b23b66fa`; `tools/fixtures/cdp-targets.json` (17 wierszy) czytają `cdp.test.mjs` i przypadki PowerShella; próby ujemne czerwone po właściwej stronie; `null` = pusta lista w obu językach (`(auto)`, plan 4.21) | – |
| R3 | 4.22 | tak | merge `839be040`; `web/tsconfig.edge.json`, `npm run typecheck` biegnie dwa `tsc`; `EdgeRun.cdp` ma typ `Cdp`; próby ujemne `TS2322` i `TS2551` (handoff dev 4.22) | zmiana samego `tools/cdp.mjs` bez `cdp.d.mts` nie jest błędem typu; inne pliki Node (`page/runtime/bundle*.test.ts`, `page/drivers/**`) dalej poza `tsc` (handoff 4.22, Open) |
| R4 | 4.23 | tak | merge `93a592a4`; bramka `4.23-m` `GATE PASS` na `876ec9bf`, `test:edge` 110/0/0 (handoff 4.23) | rozwiązanie konfliktu z 4.26 bez przeglądu (C3) |
| R5 | 4.24 | tak | merge `6dadc659`; zmienione `run-gates.ps1`, `coverage-map.schema.md`, ADR `adr-gate-nodesktop-skips-headless-edge-cases.md`, `cut-release.ps1`, `ci.yml`, `release.yml` (krok wersji Edge), `docs/release.md`; `git grep` starych tekstów bez trafień (handoff 4.24) | `_bmad/custom/fp-lead-core.toml:52` („ok. 16 min”) to linia procesu X2, nie R5 |

### Ustalenia domknięcia (C)

| # | Ustalenie | Źródło | Dyspozycja |
|---|---|---|---|
| C1 | Restart ALDER 2026-12-11 ok. 07:30 dał sesjom agentów zmienną `__COMPAT_LAYER=DetectorsAppHealth`. Headless `msedge` startował wtedy sam siebie ponownie i kończył z kodem 0, a harness L3 padał z `Edge exited (code 0) before DevToolsActivePort appeared`. Bramka scalająca 4.20 bieg 1: `RUNNER vitest-edge passed=24 failed=82`, `RUNNER node failed=5`. To środowisko, nie gałąź. Obejście w `AGENTS.md` (Known pitfalls, `ee34a4e`), poprawka w 4.25: harness L3 i przypadki Edge modułu startują Edge bez zmiennej; `test:edge` 111/111 ze zmienną ustawioną; bramka `4.25-review-b` `GATE PASS`. | `%TEMP%\mediastation-briefs\4.20-merge-gate.log`; plik stanu Epic Leada, linie 95, 97; handoff 4.25; merge `031efe47` | accept (naprawione przez 4.25); reszta: DW-476 (żywe checki), DW-475, X9 |
| C2 | Ten sam restart odsłonił utajony wyścig w harnessie L3: arkusz `layout.css` czasem dochodził po sparsowaniu `body`. Pusty `play-button` miał szerokość 0 i pierścień wchodził na `add-to-my-list`. Bramka 4.20 bieg 2: `npm-test-edge` 104/106 (dwa przypadki `netflix-detail`), tak samo na czystym `master` `7b9e454`; `master` był czerwony od restartu. 4.26 dodał `withLayoutLink` (parser czeka na arkusz) i strażnika z opóźnionym arkuszem (bez poprawki czerwony 10/10, z nią zielony 10/10). Asercje bez zmian. Czy runtime ma ten sam problem na prawdziwym serwisie: DW-473. | plik stanu, linie 101, 103, 109; handoff 4.26; merge `7c962ca3`; `deferred-work.md` DW-473 | accept (naprawione przez 4.26); AD-19: W6; DW-473 |
| C3 | 4.23: przejście review po scaleniu `master` (z 4.26) pominięte (`(auto)`, `followup_review_recommended: false`). Rozwiązania konfliktu w `harness.edge.test.ts` nikt nie przejrzał osobno; sprawdzają je tylko testy i bramka. Korekta Ticket Leada „nie scalać” przyszła po merge'u `93a592a4`; merge nie został cofnięty. Plan na `master` nie notuje pominiętego review. | handoff 4.23 (final); plik stanu, linie 111, 117, 119 | defer: `DW-NEW-retro-closeout-1` (epic-luki-mapy) |
| C4 | 4.25: ostatnia poprawka `dab7b796` (przypadki modułu startują Edge przez `Start-Process`, bo `ProcessStartInfo` przekazywał potok `-EdgeOnly`) nie miała drugiego niezależnego przeglądu. | handoff 4.25, Open; `git show dab7b796` | defer: `DW-NEW-retro-closeout-2` (backlog) |
| C5 | Błąd Leada: commit `dd21502e` („number the DW entries of 4.26”) dodał nieśledzony plik użytkownika `brief-headless-tests/.template.md` (lista plików z `git status` folderu). `646372df` usunął go ze śledzenia; plik na dysku bez zmian, nic nie wypchnięte. Blob zostaje w lokalnej historii. Narzędzie `dw_number.py --commit` commituje teraz tylko pliki, które zmieniło (`41019a98`, `a871647e`). | `git show --stat dd21502e`, `646372df`; plik stanu, linia 113 | accept (naprawione); użytkownik zna nazwę commitu z handoffu |
| C6 | `dw_number` przepisał wzmiankę historyczną (`DW-NEW-retro-kontrakt-2` → `DW-475`) w planie 4.21 (`bac79810`). Epic Lead cofnął (`9d38bbe7`); Process Lead poprawił narzędzie: numeruje tylko zaślepki, których nagłówek wpisu dodał merge (`a4a93783`, `ca885571`). | plik stanu, linia 123; `git log` | accept (naprawione) |
| C7 | Etapy 4.23 pracowały po swoim handoffie (Plan obok Dev; Dev #2). `fp-ticket-lead` nie ma etapu „merge master” dla planu `built`, więc `bmad-build-auto` wymaga wtedy review, a brief tego nie mówi. Dev #2 dostał „Workspace is not trusted” po odtworzeniu worktree. | handoff 4.23 (final), Open; plik stanu, linie 107, 119 | fix now: X10, X11 |
| C8 | Czas bramki w remediacji: sumy kroków 1179 s (4.20), 1260 s (4.24), 1363–1368 s (4.21), 1447 s i 1850 s (4.26), wszystkie pod pracą równoległą na ALDER; nikt nie zbadał. Pomiar końcowy na `master` (ze zmienną `__COMPAT_LAYER`, dowód 4.25) robi Epic Lead (`epic-kontrakt-final2-gate.log`; w czasie retro jeszcze pusty). | handoffy 4.20, 4.21, 4.24, 4.26; plik stanu, linie 86, 121, 125 | fix now: E5 (Epic Lead, reguła +2 min) |

**Koszt** (`build_metrics.py summary`, 26 ticketów): ticket 18,23 USD, plan 111,57, dev 94,35, review 12,48 (dwa: 4.3, 4.25); suma 236,63 USD, z czego remediacja 4.20–4.26 ok. 68,24 USD. Limit tygodniowy w czasie budów: +54 pp (było +34 pp po 19 ticketach).

## Epic summary

Epika: `_bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/` (MED-20), 19 wpisów w `tickets/tickets.toml`.

`tickets.py status <folder>`: 19 wpisów, 19 `done` (`status`, `state` i `tracker_status`). `pending_tickets` jest puste. Żaden ticket nie stoi na `built`. Kolejność budowy: 4.1, 4.2, 4.3, 4.6, 4.4, 4.7, 4.5, 4.8, 4.9, 4.12, 4.13, 4.19, 4.10, 4.16, 4.11, 4.17, 4.18, 4.14, 4.15.

Merge'e ticketów na `master` (`git log --merges --grep="Ticket: initiative-headless-tests/epic-kontrakt-strony-headless"`): 19, od `9c32c58` (4.1) do `3cd26c4` (4.15). Każdy ma trailery `Ticket:` i `Tracker:`.

**Przerwa.** Budowa stała od 2026-12-06 ok. 12:40 do 2026-12-10 23:32, bo konto doszło do limitu tygodniowego (97 %). Użytkownik zatrzymał budowę. Plik stanu Epic Leada, linie 105, 121, 127, 131 (`%TEMP%\mediastation-briefs\epic-epic-kontrakt-strony-headless-state.md`). Tickety 4.1–4.10, 4.12, 4.13, 4.16 i 4.19 powstały 2026-12-06; 4.11, 4.14, 4.15, 4.17 i 4.18 po przerwie.

**Koszt i czas** (`build_metrics.py summary`, 19 linii `build-metrics.jsonl`):

| Etap | Biegi | Wall | USD (API-equiv.) | Limit 5 h pp | Limit tygodniowy pp |
|---|---|---|---|---|---|
| ticket | 19 | 1036 min | 11,83 | – | – |
| plan | 19 | 170 min | 83,17 | +63 | +5 |
| dev | 20 (4.16: dwie próby) | 779 min | 67,38 | +246 | +17 |
| review | 1 (4.3) | 75 min | 6,01 | +0 | +1 |

Suma 168,39 USD (epika 3: 304,41 USD). Limit tygodniowy w czasie budów: +34 pp. Najdłuższy ticket: 4.3 (132,7 min wall, 14,33 USD, jedyny z etapem review). Najkrótszy: 4.19 (13,6 min). Plan: Opus, dev: Sonnet, we wszystkich ticketach.

**Zakresy.** Buildy szły częściowo równolegle (do trzech naraz), a `master` zmieniał się też przez tickety backlogu i dokumenty (np. `d55c845`, `f09014e`, `f639331`, `7f22150`). Zakresy „baseline do baseline” zawierają cudze merge'e. Retro liczy zmianę każdego ticketu jako diff jego merge'a wobec pierwszego rodzica. Dla widoków zbiorczych retro czyta cały zakres `c0290e9..8731720` (baseline planu 4.1 i 4.2 do HEAD), bez `_bmad-output/`, `.agents/` i `_bmad/`. `git_evidence.py` na tym zakresie: 165 commitów, 40 merge'y, 27 zmierzonych na osi pierwszego rodzica, 149 plików. Zawężenie jest w Assumptions.

**Inwentarz ewidencji.** Dostępne: plik epiki z Notes (linie 45–66), `tickets.toml`, 19 plików ticketów, 19 planów, `build-metrics.jsonl`, 19 handoffów Ticket Leadów i większość handoffów etapów (`%TEMP%\mediastation-briefs\4.<n>-*-handoff.md`), 15 logów bramki scalającej (`4.<n>-merge-gate.log`; 4.12, 4.14, 4.15 i 4.18 scalone bez nowej bramki na regule P3, AD-20), plik stanu Epic Leada, `deferred-work.md`, poprzednie retro `epic-mapa-pokrycia-retrospective.md`, git. Brak: zapisów rozmów sesji (lekcje procesu pochodzą z planów, handoffów, pliku stanu, logów i gita). Pomiar bramki końcowej na `master` w głównym checkoucie trwał w czasie retro (`epic-kontrakt-final-gate.log`; patrz T1).

## Findings

Dyspozycja: **fix now** (ticket remediacji tej epiki albo akcja Epic Leada), **defer** (wpis DW albo odbiór), **accept** (zapisane odstępstwo).

### Kryteria Done when (G)

| # | Kryterium | Dowód | Ocena |
|---|---|---|---|
| G1 | `npm run test:edge` w headless Edge na fixture'ach, krok bramki i `ci.yml` | krok 8 `npm-test-edge` (`tools/run-gates.ps1:193`, kolejność przypięta w `RunGatesScriptTests.cs:38-55`, merge `df3a363`); `--headless=new`, profil tymczasowy, bez `--kiosk` (`web/page/edge/harness.ts:200-201`); tylko fixture dostaje `fulfillRequest` (`harness.ts:1-4`); `ci.yml:56-59` uruchamia całą bramkę, `:39-53` drukuje wersję Edge i pada bez `msedge.exe`; 15 bramek scalających `GATE PASS`, od 4.8 linia `RUNNER vitest-edge passed=<n> failed=0 skipped=0` (22 → 106) | spełnione na ALDER; bieg na runnerze GitHub bez dowodu w repo (U4) |
| G2 | Celowo zmieniony selektor daje czerwień | `tools/l3-mutation.test.mjs` (6 testów) zmienia `data-uia="nav-home"` w kopii fixture'a przez `MS_FIXTURE_DIR` i oczekuje czerwieni, a na kopii bez zmiany zieleni; biegnie w kroku 9 `selftests` (`run-all-check-selftests.ps1:148`, wszystkie `tools/*.test.mjs`); merge `c7e4921` | spełnione |
| G3 | `cdp.mjs` z trybami `fixture` i `account-read`; strażnik L0 | `CDP_MODES` (`tools/cdp.mjs:49`), reguła na tryb (`:254-270`); `BrowserAutomationGuardTests.cs`: zakazane słowa (`:21`), lista DW-404 15 plików (`:27-44`), limit `MaxDw404Files = 15` (`:56`); merge'e `314d736`, `2fe5701`, `f383c7d` | spełnione w brzmieniu; luki zakresu skanu (D11) |
| G4 | 7 przypadków Edge w bramce, `$deferredEdgeCases = @()`, `deferred=0`, FAIL przy `deferred` > 0, potykacz, DW-409 zamknięty, brak linii `SKIP fetch-interceptor-live` | `check-checks-module.ps1:189`, `:348-431`, `:1910`; `run-gates.ps1:965-976`, self-testy `deferred-above-zero`, `deferred-skip-line`; potykacz `RunGatesScriptTests.cs:245-294`; DW-409 `status: resolved` (`deferred-work.md:4468-4470`); `CHECKS ... deferred=0` od `4.7-merge-gate.log` | spełnione; nic nie sprawdza wywołania przypadków (D1) |
| G5 | Port 0, `SKIP` = FAIL, linia `EDGE version=` | port 0 w harnessie (`harness.ts:201`, `:431-452`) i w przypadkach (`check-checks-module.ps1:331`, `:366-369`); brak Edge rzuca błąd, nie skip (`harness.ts:192-195`); pominięty test to FAIL kroku (`run-gates.ps1:88`, self-test `edge-skipped`); `EDGE version=158.0.4370.61` w logach od 4.8, brak linii to FAIL (self-test `edge-no-version-line`) | spełnione |
| G6 | Brak `gap` z właścicielem tej epiki w mapie | `tools/coverage-map.json`: 285 pozycji, `covered` 18, `live-only` 252, `gap` 15 (wszystkie `epic-luki-mapy`); 16 pozycji epiki `covered` testami `vitest-edge:`, 0 `live-only` (merge `ae7ec5e`, 4.14) | spełnione |

### Bramka i czas (T)

| # | Ustalenie | Źródło | Dyspozycja |
|---|---|---|---|
| T1 | Bramka urosła z ok. 1025 s do ok. 1150–1165 s (suma kroków), czyli o ok. 125–140 s. Pomiar końcowy na `master` `8731720` w głównym checkoucie: 1155,6 s, +129,6 s wobec 1026 s. To więcej niż reguła „wzrost ponad 2 min wymaga osobnej decyzji” (Notes, linie 58 i 61). Notes nie mają tej decyzji. Główny powód: krok `npm-test-edge` (12 s przy 22 testach w 4.8, 95–107 s przy 101–106 testach), bo każdy przypadek startuje własny Edge (decyzja `(auto)` 4.9). Siedem przypadków Edge dodało ok. 9 s na edycję PowerShella (`check-checks-module` 41 → 50 s i 36 → 45 s). Plan 4.9 podaje wariant „jeden Edge na suitę”, ok. −14 s (plan 4.9:234). Bramka 4.16 (1784 s) biegła pod obciążeniem i nie jest miarą. | sumy kroków z `4.1-merge-gate.log` (1024,9 s), `4.8` (1075,2 s), `4.9` (1106,9 s), `4.11` (1150,4 s), `4.17` (1146,7 s); plany 4.14:177 (1157 s), 4.18:226-227 (1161/1163 s) | fix now: E1 (decyzja Epic Leada po pomiarze końcowym) |
| T2 | Teksty o czasie bramki są nieaktualne: „ok. 16 min” w `_bmad/custom/fp-lead-core.toml:52` i `tools/cut-release.ps1:62`; „about 18 minutes” w `.github/workflows/ci.yml:17`; AD-20 `:1157` „ok. 17,1 min”. Dziś ok. 19–19,5 min. | jw. | fix now: R5 (kod), X2 (proces), W2 (AD-20) |

### Przegląd diffu (D; soczewki adversarial, edge-case, verification-gap)

Przegląd zrobił jeden subagent ze skillem `bmad-review` (soczewki po kolei w jednej sesji). Wagę dostały granice między ticketami. Retro sprawdziło w źródle D1, D2, D4, D6, D7, D8 i D9 przed użyciem.

| # | Ustalenie | Źródło | Granica | Dyspozycja |
|---|---|---|---|---|
| D1 | Nic nie sprawdza, że 7 przypadków Edge naprawdę biegnie. Jedyne wywołanie w normalnym biegu to `:1910`. Reguła `edge-cases-never-skip` czyta tylko ciało funkcji, a `run-gates.ps1` i mapa nie znają nazw tych przypadków. Gdy ktoś owinie wywołanie w `if (-not $NoDesktop)` albo je usunie, bramka z `-NoDesktop` nie drukuje żadnej linii tych przypadków i zostaje zielona. Ten sam brak zgłosił plan 4.7 (Residual) i 4.15 go nie wziął. | `tools/check-checks-module.ps1:444`, `:1910`, `:474-504`; plan 4.7:202; plan 4.15 N-lista | 4.6 ↔ 4.7 ↔ 4.15 | fix now: R1 |
| D2 | `Start-FetchInterceptor` zmienił regułę celu: przed epiką rzucał błąd „no single page target”, gdy stron było więcej niż jedna; dziś `Select-CdpPageTarget` bierze `about:blank`, a potem pierwszą stronę spoza `edge://`. Żywe checki `check-hotfix-driver`, `check-smoke`, `check-supervise` i `check-browserhost-adopt` używają tej funkcji. Gdy żywy Edge ma stronę serwisu i kartę `about:blank`, interceptor trzyma żądania złej strony. Żaden bieg tego nie sprawdził (żywe checki wyłączone). | `tools/MediaStation.Checks.psm1:1228-1236`; `git show c0290e9:tools/MediaStation.Checks.psm1` linia 1216; commit `815b82a`; plan 4.6:78 | 4.6 ↔ żywe checki | defer: `DW-NEW-retro-kontrakt-1` (epic-zywy-bieg-raz-na-epike) |
| D3 | Stary filtr DW-409 (`type=page` bez `devtools://`) zostaje w 7 narzędziach i w `Start-CheckBrowser`, a DW-409 ma `status: resolved`. `cdp.mjs:51` nazywa `selectPageTarget` „jedną regułą narzędzi”. | `tools/netflix-probe-common.mjs:256`, `tools/netflix-dump-screens.mjs:62`, `check-browserhost-action.ps1:206`, `check-browserhost-adopt.ps1:320`, `check-browserhost-cdp-reset.ps1:257`, `check-browserhost-reconnect.ps1:128`, `check-browserhost-reload.ps1:194`, `MediaStation.Checks.psm1:1169`; `deferred-work.md:4470` | 4.6 ↔ DW-404 | defer: `DW-NEW-retro-kontrakt-2` (epic-nocna-sonda-dryfu; pliki DW-404 z migracją DW-404) |
| D4 | Kod L3 (`web/page/edge/**`, ok. 4600 linii) nie przechodzi kontroli typów. `web/tsconfig.json:20` wyklucza `page/edge` i `*.edge.test.ts` (decyzja `(auto)` 4.3: brak typów Node). `tools/cdp.d.mts` ma jednego odbiorcę (`harness.ts`) i nikt go nie sprawdza; `EdgeRun.cdp` to `any` (`harness.ts:93`). Zmiana nazwy pola albo dryf `.d.mts` wobec `cdp.mjs` przechodzi `npm run typecheck`. | `web/tsconfig.json:20`; `harness.ts:5`, `:93`; plan 4.3:165 | 4.2 ↔ 4.3 ↔ 4.9–4.18 | fix now: R3 |
| D5 | Tryb `account-read` blokuje tylko `Input.*`, `Page.disable`, `Target.createTarget` i `Page.navigate` spoza listy. `Runtime.evaluate`, `Runtime.callFunctionOn`, `Page.reload` i `Page.navigateToHistoryEntry` przechodzą. Naruszenie widać dopiero po nawigacji; `fetch()` z `Runtime.evaluate` nie nawiguje, więc go nie widać. Dziś tryb nie ma odbiorcy; pierwszym będzie sonda nocna. | `tools/cdp.mjs:204-215`, `:258-267`; plan 4.12:114, :117 | 4.12 ↔ epic-nocna-sonda-dryfu | defer: `DW-NEW-retro-kontrakt-3` (epic-nocna-sonda-dryfu); pytanie W4 |
| D6 | Przypadek `fetch-interceptor-live-lets-another-origin-through` ma górną granicę zegara ściany (`otherMs -lt 1000`) na nawigację do `https://other.mediastation.invalid/`. Logika jest sprzed epiki, ale 4.7 wstawiła ją do każdego biegu bramki, w obu edycjach PowerShella, także na runnerze GitHub. Wolny NXDOMAIN albo obciążenie da przypadkową czerwień (rodzina DW-463). | `tools/check-checks-module.ps1:404-405` | 4.7 ↔ DW-463 | defer: `DW-NEW-retro-kontrakt-4` (epic-luki-mapy) |
| D7 | Brak testu zgodności `selectPageTarget` (JS) i `Select-CdpPageTarget` (PS). Dwie tabele przypadków pisane ręcznie już się różnią dla `null`. Jedyna ochrona to komentarz „change both together”; komentarz `cdp.mjs:55` mówi jeszcze o „tickecie 6” w czasie przyszłym. Review 4.6 odrzucił to jako `low`, a 4.15 nie wziął (N2: nowy test zmienia liczby `passed`). | `tools/cdp.mjs:53-56`; `cdp.test.mjs:561-581`; `check-checks-module.ps1:1765-1810`; plan 4.6:207-208; plan 4.15 N2 | 4.3 ↔ 4.6 ↔ 4.15 | fix now: R2 |
| D8 | Test pokrycia plików ufa plikom zadeklarowanym, nie otwartym. `fixtureCase` zapisuje `meta.fixtures` z argumentu `files`, a ciało przypadku otwiera to, co poda `start('<plik>')` (nazwa wpisana dwa razy). Przypadek skopiowany z deklaracją `['watch-volume.html']`, który otwiera `watch.html`, liczy się jako pokrycie `watch-volume.html`. | `web/page/edge/fixture-cases.ts:24-29`; np. `netflix-watch.edge.test.ts:266-267` | 4.5 ↔ 4.11 ↔ 4.16 | fix now: R4 |
| D9 | `openShell` ustawia `Emulation.setDeviceMetricsOverride` (1920×1080), a `openFixture` go nie zdejmuje, choć komentarz mówi, że zdejmuje stan poprzedniego otwarcia. Dziś każdy przypadek ma własny Edge, więc nic tego nie wyzwala. 4.15 nie wziął (N1). | `harness.ts:678`, `:608-628`; handoff dev 4.18:20; plan 4.15 N1 | 4.18 ↔ 4.15 | fix now: R4 |
| D10 | Czas wirtualny po `advancePageClock` zostaje wstrzymany po wyczerpaniu budżetu. Oczekiwania strony (`waitAnimationsAtRest`, `ringWhenSet`) skończyłyby się wtedy tylko limitem po stronie CDP, z mylącym komunikatem. Dziś przypadki `login.html` ich nie wołają. | `web/page/edge/page-steps.ts:150-207`; `netflix-cases.ts:72` | 4.9 ↔ 4.15 | defer: `DW-NEW-retro-kontrakt-6` |
| D11 | Strażnik L0 (4.13) skanuje importy tylko w `tools/**/*.mjs` i `web/**/*.ts` (oraz `*.csproj`, `package.json`). Nie widzi `.tsx`, `.js`, `.cjs`, `.mts`, `web/**/*.mjs`, poleceń instalacji w `.ps1`, folderów z kropką w korzeniu (`.github/workflows`) ani importu w szablonie tekstowym. Nie ma reguły na nowy klient WebSocket po stronie Node (`osk-overlay-probe/run.mjs` ma własny). | `BrowserAutomationGuardTests.cs:437-444`, `:486`; handoff dev 4.13 | 4.13 | defer: `DW-NEW-retro-kontrakt-5` (epic-luki-mapy) |
| D12 | Po sweepie 4.15 zostają duplikaty w kodzie L3: `countClicks` 3 razy (różne sygnatury), `expectRing`, `key` i `ringWhenSet` w `netflix-errors.edge.test.ts` obok wersji w `netflix-cases.ts` (inna semantyka limitu: zwraca stan albo rzuca), `newRoot` 8 razy, `start` 5 razy. | `netflix-detail.edge.test.ts:98`, `netflix-errors.edge.test.ts:90-120`, `:174`, `netflix-watch.edge.test.ts:123`, `netflix-cases.ts:53-90` | 4.9–4.11 ↔ 4.15 | defer: `DW-NEW-retro-kontrakt-6` |
| D13 | Nieaktualny tekst w kodzie i dokumentacji obok kodu: nagłówek bramki mówi, że krok 9 uruchamia tylko `-SelfTest`, a od 4.5 krok 9 startuje headless Edge przez `l3-mutation.test.mjs` (`run-gates.ps1:106-107`); `coverage-map.schema.md:59` nie zna kroku `npm-test-edge`; ADR `tools/adr-gate-nodesktop-skips-headless-edge-cases.md:10-17` nadal opisuje listę odroczoną jako niepustą i nie ma linii „Wykonanie” dla 4.6 i 4.7; `cdp.mjs:55` (D7). | pliki i linie obok | 4.5, 4.7, 4.8 ↔ dokumenty | fix now: R5 |
| D14 | `release.yml` nie ma kroku „Show the Edge version”, który ma `ci.yml:41`. Bramka wydania i tak pada bez `msedge.exe` (`findEdge` rzuca błąd), ale z mniej czytelnym komunikatem. | `.github/workflows/release.yml`; `ci.yml:39-53`; handoff planu 4.8:21 | 4.8 | fix now: R5 |
| D15 | Przełącznik `-EdgeOnly` nie biegnie w żadnym teście ani kroku bramki. Regresja przełącznika (np. zgubiony `Import-Module` przed wywołaniem) przejdzie bez sygnału. | `check-checks-module.ps1:438-448` | 4.6 | fix now: R1 |

### Widoki zbiorcze (A)

| # | Widok | Ustalenie | Źródło | Dyspozycja |
|---|---|---|---|---|
| A1 | Delta architektury | Nowe moduły Node: `tools/cdp.mjs` (464 linie) z `tools/service-profile.mjs` (23) i typami `tools/cdp.d.mts` (106). Importują go `harness.ts:26`, `netflix-probe-common.mjs:10`, `netflix-dump-screens.mjs:20`, `probe-slow-netflix.mjs:43`. Nowa krawędź `web` → `tools` (`harness.ts:26`, `server.fs.allow '../tools'` w `vitest.edge.config.ts:7`) i krawędzie `tools` → `web` przez proces i plik (`l3-mutation.test.mjs` startuje Vitest z `web`; `l3-fixture-cases.mjs:14` czyta `screens.json`). Brak cyklu modułów. | jw. | accept (zgodne z AD-19); zapis dla W1 |
| A2 | Mapa duplikacji | Wybór celu strony w 5 formach (D3, D7). Start Edge w 7 miejscach: port 0 w `harness.ts:295`, `cdp.mjs:364`, `check-checks-module.ps1:366`; stały port w `Start-CheckBrowser`, `netflix-probe-common.mjs:244`, `netflix-dump-screens.mjs:191`; `Get-FreePort` w `check-shell-long-title.ps1:277`. Odczyt `DevToolsActivePort` 3 razy (`harness.ts:440-453`, `cdp.mjs:420-432`, `Wait-DevToolsActivePort`). Szukanie `msedge.exe` 4 razy (`harness.ts:186`, `Get-CheckEdgeExe`, `ci.yml:43-48`, `service-profile.mjs:8` ze ścieżką na stałe). Lista i zabijanie procesów Edge w `harness.ts:205-224` powtarza `Get-ProcessesUnder`/`Stop-ProcessesUnder` modułu. `screens.json` czytany w 3 miejscach. | jw. | defer: `DW-NEW-retro-kontrakt-6` (część L3); sondy i checki z D3 |
| A3 | Wzrost rozmiaru | Nowe pliki: `tools/cdp.test.mjs` 1218 linii (57 płaskich testów bez `describe`), `harness.ts` 761, `BrowserAutomationGuardTests.cs` 527, `netflix-watch.edge.test.ts` 599, `netflix-browsing` 559, `netflix-detail` 544, `netflix-errors` 419. `check-checks-module.ps1` 1945 → 2152. Kandydat na „god function”: `launchEdge` (`harness.ts:295-761`, ok. 466 linii w jednym domknięciu: start procesu, plik portu, połączenie CDP, bramka `Fetch`, dzieci, binding, klawisze, fixture'y, Shell, wiadomości, sprzątanie); `EdgeRun` ma 14 pól i 8 metod (`:92-135`). | `git_evidence.py` (`files`), `wc -l` | defer: `DW-NEW-retro-kontrakt-6` |
| A4 | Rozbieżność wzorców | Suity odtwarzania nie mają prefiksu `L3 <obszar>:` (`netflix-playback.edge.test.ts:169`, `:247`). Ta sama suita skanuje tekst repo `web` i `tools` (`:216-250`), a skany źródeł to gdzie indziej strażnicy L0 w xUnit. Obsługa błędów jest spójna: FAIL, nigdy skip, każde czekanie ma limit (`harness.ts:18-19`). Przypadki PowerShella używają `Report`, `Write-CaseResult` i strażnika AST, jak reszta repo. | jw. | defer: `DW-NEW-retro-kontrakt-6` (nazwy suit, miejsce skanu) |
| A5 | Spec a wykonanie | (a) AD-19 mówi „`Runtime.evaluate` tylko do asercji” i „stałe rozmiary”, a tickety 4.9, 4.10, 4.11, 4.16 i 4.17 używają bodźców w stronie, zastępników serwisu, wirtualnego zegara i wstrzykniętego modelu odtwarzacza, a `layout.css` ma `overflow`, `display:block` i `min-height`. Każdy plan zapisał to jako `(auto)` i lukę AD-19. (b) Epika mówi „lista odroczona znika”; Sofia zmieniła to 2026-12-06 na pusty literał `@()` (Notes, linia 60). (c) Cięcie liczyło 10 fixture'ów, jest 19 (Notes, linia 62; nowy ticket 4.16). (d) Ticket 18 dopuszczał wyjście `live-only`; 4.18 go nie użył (`(auto)`, plan 4.18:180). | plany 4.9:178-179, 4.10:153, 4.11:120, 4.16:188, 4.17:148-149; Notes | (a) W1; (b)–(d) accept, zapisane w Notes i planach |

### Ewidencja procesu (P)

| # | Ustalenie | Źródło | Dyspozycja |
|---|---|---|---|
| P1 | AGENTS.md „Web tests” mówi tylko „contracts przed typecheck”. Od 4.1 `npm test` też potrzebuje `npm run contracts` (`web/contracts/host-literals.test.ts:2-3` czyta git-ignorowany `host/host-literals.json`). `npm run test:edge` potrzebuje `contracts` i `build:shell` (`harness.ts:234`, `:247-249`). `node --test tools/l3-mutation.test.mjs` potrzebuje `npm ci` i `contracts`. W świeżym worktree to dało czerwień w 4.12 (3 testy mutacji) i 4.15 (2 testy `shell-long-title`). Bramka spełnia kolejność (kroki 4, 5, 8). | plan 4.1:18-25 (odroczenie), 4.4:176, 4.12:182, 4.15:191; handoff 4.15 | fix now: X1 |
| P2 | `tickets.py find <ref>` pada w nowym worktree z „no active initiative”, bo `_bmad/custom/config.user.toml` jest git-ignorowany. Prawie każdy etap kopiował go ręcznie albo podawał folder epiki. | handoffy planu 4.1:14, 4.2:13, 4.16:16, 4.17:22, 4.19:12; handoff 4.17:6 | fix now: X3 |
| P3 | Bieg bramki w sesji Dev ginie na limicie 600 s narzędzia w tle (4.14 bieg 1, 4.16 próba 1). Bramka trwa dziś ok. 19 min plus czekanie na mutex (4.13: ok. 28 min czekania). | plan 4.14:162; handoff dev 4.16:13; handoff dev 4.13 | fix now: X5 |
| P4 | Zapis planu: front matter `done`, a ciało `built`; w 7 planach zostaje blok etapu planu „ready-for-dev” (4.5:192, 4.6:190, 4.11:257, 4.14:169, 4.15:234, 4.17:201, 4.18:233). Plan 4.3 ma `followup_review_recommended: true` w front matter i `false` w ciele (4.3:15, :270), a ciało mówi „deferred: [], bez DW”, choć review dało DW-464 i DW-465. Plan 4.16 zgubił wiersze review próby 1 (sesja zatrzymana), a review nie powtórzono (limit). | plany jw.; handoff dev 4.16:13-14 | fix now: X6 |
| P5 | Trzy handoffy Ticket Leadów mają tylko „see message” albo „details in message” (4.2, 4.13, 4.16). Fakty są tylko w handoffach Dev. | `4.2-ticket-handoff.md:1`, `4.13-ticket-handoff.md`, `4.16-ticket-handoff.md:2` | fix now: X7 |
| P6 | Sesje Dev 4.17, 4.18 i 4.19 commitowały przez git z wiersza poleceń. Ticket Lead 4.18 zgłosił to jako odstępstwo. Reguła dla sesji bez człowieka nie jest jasna. | handoff dev 4.17:14, 4.18:19, 4.19:17; handoff 4.18:9 | fix now: X4 |
| P7 | Limit tygodniowy zatrzymał budowę na 4 dni. `build_metrics` mierzy tylko etapy ticketów (+34 pp w czasie budów); zużycia sesji Leadów i sesji obok nie mierzy nic, więc Lead nie może przewidzieć, czy epika zmieści się w limicie. | plik stanu, linie 105, 121, 127, 131; `build_metrics.py summary` | fix now: X8 |
| P8 | Render skilla dał `[WinError 5]` w co najmniej 9 sesjach; `tools/render-skill-retry.py` zadziałał za każdym razem. | handoffy planu 4.1, 4.4, 4.5, 4.8, 4.12, 4.13, 4.15, 4.17, 4.19 | accept (reguła AGENTS.md działa) |
| P9 | Rejestr DW nie nadąża za kodem: DW-454 ma `status: open`, choć (a) i (c) zrobił 4.15, a (b) 4.8; DW-464 i DW-465 mają właściciela „ta epika (ticket 8 / 4 albo 8)”, a żaden ticket ich nie zrobił (`harness.ts:217`, `:224` nadal `execFileSync`); DW-445, DW-446 i DW-447 mają właściciela tę epikę, a 4.19 zrobił tylko część DW-447. | `deferred-work.md` (wpisy DW-445–447, DW-454, DW-464, DW-465); plan 4.8:27, :46; plan 4.15 S-lista | fix now: E2 |

## Behavior verification

Retro nie uruchomiło niczego z runtime: brief zabrania bramki, a żywe checki są wyłączone. Zachowanie ocenia na podstawie biegów, które zostawiły log:

- 15 bramek scalających `GATE PASS` (`4.1`–`4.11`, `4.13`, `4.16`, `4.17`, `4.19`, z czego `4.3` jako `4.3-review`), z liniami `RUNNER vitest-edge`, `CHECKS ... deferred=`, `EDGE version=158.0.4370.61` (od 4.8) i `MAP` (`%TEMP%\mediastation-briefs\4.<n>-merge-gate.log`).
- Bramki Ticket Leadów dla 4.12 (1087 s), 4.14 (1157 s), 4.15 (PASS na `6dd7632`) i 4.18 (1161 s i 1163 s) zgodnie z regułą P3 AD-20.
- Jedna czerwień bramki: 4.17 bieg 1 na teście `MoonlightAppModeLoopTests.A_swap_of_the_qt_and_sdl_windows_leaves_the_tile_in_foreground_and_the_shell_hidden` (timeout pod obciążeniem, osobno zielony); wpis DW-466 (`f105807`).
- Bramka końcowa na `master` (`8731720`, główny checkout, Epic Lead, `%TEMP%\mediastation-briefs\epic-kontrakt-final-gate.log`): **`GATE PASS`**, suma kroków 1155,6 s (19,3 min), `npm-test-edge` 99,2 s; `DOTNET passed=6367 failed=0 skipped=0`, `RUNNER vitest-edge passed=106 failed=0 skipped=0`, `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`, `EDGE version=158.0.4370.61`, `MAP covered=18 live-only=252 gap=15`. Wzrost wobec bazy 1026 s: +129,6 s (T1, E1).

Nie sprawdzono: żywe ścieżki checków (D2), tryb `account-read` na prawdziwym Edge (plan 4.12: tylko atrapy), bieg `ci.yml` na runnerze GitHub (U4), bramka na UM760 (U1).

## Previous-retro follow-through

Poprzednie retro: `epic-mapa-pokrycia/epic-mapa-pokrycia-retrospective.md` (Action items i Domknięcie po 3.29 i 3.30).

| Akcja (właściciel) | Wylądowała? | Dowód |
|---|---|---|
| R1, R2: tickety 3.29 i 3.30 (Epic Lead) | tak | `43977e5`, `f50c2cb` (tamto retro, Domknięcie) |
| E1–E4 (Epic Lead) | tak | tamto retro, Domknięcie, punkt 3; 3.25 przekazany do tej epiki, tu DW-410 został poza epiką (Notes, linia 66) |
| `DW-NEW-retro-6` → DW-454 (ta epika) | tak w kodzie, nie w rejestrze | 4.8 usunął `Invoke-EdgeStep`; 4.15 zrobił (a) i (c); wpis nadal `open` (P9, E2) |
| X1: lustro `tracker_status` i push in-progress (Process Lead) | tak | `9d376a3`; w tej epice `state` = `status` = `tracker_status` we wszystkich 19 wpisach |
| X2: sprawdzenie konfliktu przed bramką | tak | `.agents/skills/fp-lead-core/references/ticket-builds.md:71` |
| X3: reguła „scalać bez nowej bramki” | tak | `f639331` (AD-20, wyjątek P3); użyta przy 4.12, 4.14, 4.15, 4.18 |
| X4: fakty briefu z drzewa | tak | `6d222d1` (`references/sessions.md`) |
| X5: odroczenie medium → DW-NEW | tak | `4f92af0` (`_bmad/custom/bmad-build-auto.toml:32-33`); w tej epice DW-NEW-4.3-1/2 i DW-NEW-4.15-1 |
| X6, X7: reguły cięcia Sofii | tak | `216307b` (`_bmad/custom/bmad-agent-po.toml:9-11`) |
| X8: `-NoDesktop` z jednego miejsca | tak | `AGENTS.md:52` |
| X9: pułapka CRLF i Bash | tak | `AGENTS.md:74` |
| Above the epic: AD-20, AD-22 (Winston) | tak | `7f22150` |
| Trzy propozycje ADR (headless, tylko propozycje) | nie zapisane | brak plików `tools/adr-live-checks-have-no-io-seam.md`, `tools/adr-steps-guard-lives-in-the-map-test.md`, `tools/adr-check-reads-the-coverage-map-at-run-time.md` (`git ls-files`); zapis należy do użytkownika |
| U1–U3 epiki 3 (użytkownik) | czeka | odbiór epik idzie na końcu biegu (`acceptance` headless) |

## Action items

Wszystkie pozycje to propozycje. Retro nic nie stosuje: nowe tickety dopisuje Sofia przez Epic Leada, linie `process:` idą przez Program Leada do Process Leada, zmiany architektury idą przez Initiative Leada do Winstona.

### (a) Remediacja: nowe tickety tej epiki (proponowane)

Sofia (`bmad-agent-po`) dopisuje je do `tickets/tickets.toml` jako 4.20–4.24, `hitl = false`, `after` 4.15. Żaden nie wymaga żywego biegu ani konta. Headless Edge na fixture'ach jest dozwolony.

Domknięcie: R1–R5 wylądowały jako 4.20–4.24 (tabela „Pozycje R1–R5”). Domknięcie nie dodaje nowych ticketów; otwarte ustalenia idą do `deferred-work.md`.

| # | Ticket | Zakres i verify | Źródło |
|---|---|---|---|
| **R1** | **Strażnik wywołania 7 przypadków Edge i test przełącznika `-EdgeOnly`** | Nowy przypadek AST w `check-checks-module.ps1`: plik ma dokładnie jedno wywołanie `Invoke-EdgeHeadlessCases` na najwyższym poziomie bloku głównego, poza gałęzią z `$NoDesktop` (plus wywołanie w gałęzi `-EdgeOnly`). Próby ujemne: wywołanie usunięte i wywołanie w `if (-not $NoDesktop)` dają FAIL. Przebieg `-EdgeOnly` (7 `CASE PASS`) jest w teście albo w self-teście. Verify: próby ujemne czerwone, bieg `-NoDesktop` w 5.1 i 7 zielony, bramka `GATE PASS`, `deferred=0`. | D1, D15 |
| **R2** | **Jedna tabela przypadków wyboru celu dla `cdp.mjs` i modułu PowerShella** | Plik danych (np. `tools/fixtures/cdp-targets.json`) z przypadkami wejścia i wyniku. `cdp.test.mjs` i przypadki `check-checks-module.ps1` czytają tę samą tabelę. Rozbieżność dla `null` dostaje jedną odpowiedź. Komentarz `cdp.mjs:53-55` mówi o stanie po 4.6. Verify: oba testy zielone na tej samej tabeli; zmiana jednego wiersza bez zmiany kodu jednej strony daje czerwień tej strony. | D7, D13 |
| **R3** | **Kontrola typów kodu L3** | Osobny `tsconfig` dla `web/page/edge/**` i `*.edge.test.ts` z typami Node; `tools/cdp.d.mts` sprawdzany przez `harness.ts`; `EdgeRun.cdp` dostaje typ `Cdp` zamiast `any`. Krok `npm-typecheck` (albo `npm run typecheck`) sprawdza też ten projekt. Verify: celowy błąd typu w `harness.ts` daje czerwony `npm run typecheck`; bramka `GATE PASS`. Decyzja `(auto)` 4.3 „`edge/` poza tsc” się zmienia (plan 4.3:165). | D4 |
| **R4** | **Harness: pokrycie z plików otwartych i zdjęcie metryk po `openShell`** | Harness zapisuje pliki fixture'ów, które podał przez `Fetch`. `fixtureCase` daje FAIL, gdy zadeklarowany plik nie był podany. `openFixture` zdejmuje `setDeviceMetricsOverride` po `openShell` (albo `openShell` przywraca stan). Verify: przypadek z deklaracją innego pliku niż otwarty jest czerwony; `openShell` → `openFixture` na jednym biegu mierzy fixture w rozmiarze strony; `npm run test:edge` zielony, liczba `passed` nie spada. | D8, D9 |
| **R5** | **Teksty i workflow po epice** | `run-gates.ps1:106-107` (krok 9 startuje headless Edge przez `l3-mutation.test.mjs`); `tools/coverage-map.schema.md:59` (krok `npm-test-edge`); ADR `tools/adr-gate-nodesktop-skips-headless-edge-cases.md` dostaje linię „Wykonanie” dla 4.6 i 4.7 i stan „warunek końcowy spełniony”; `tools/cut-release.ps1:62` i `ci.yml:17` podają ok. 19 min; `release.yml` dostaje krok „Show the Edge version” jak `ci.yml:39-53`. Verify: `CiWorkflowTests` i testy tekstu bramki zielone; bramka `GATE PASS`. | D13, D14, T2 |

### Akcje dla Epic Leada (bez ticketu)

| # | Akcja | Źródło |
|---|---|---|
| E1 | Zapisać w Notes decyzję `(auto)` o czasie bramki: pomiar końcowy 1155,6 s, +129,6 s ponad bazę 1026 s, ponad regułę 2 min. Powód: `npm-test-edge` z jednym Edge na przypadek (106 testów). Wariant do rozważenia: jeden Edge na suitę (ok. −14 s przy 44 testach, plan 4.9:234). | T1 |
| E2 | Przez Sofię: zamknąć DW-454 (Update: (a), (c) 4.15; (b) 4.8); zmienić właściciela DW-464 i DW-465 (niezrobione) oraz DW-445, DW-446 i DW-447 (epika zbudowana; DW-447 częściowo przez 4.19) na `epic-luki-mapy` albo zapisać inną decyzję; dopisać wpisy `DW-NEW-retro-kontrakt-1` do `-6` (niżej) i nadać numery przy merge'u tego retro. | P9, D2–D12 |
| E3 | Zapisać w Notes jedną linię: Done when 6 spełnione (16 pozycji `covered`, 0 `live-only`; 4.14, `ae7ec5e`). | G6; handoff 4.14 |
| E4 | Przez Sofię dopisać R1–R5 jako 4.20–4.24. | (a) |
| E5 | Domknięcie: po pomiarze końcowym na `master` (`epic-kontrakt-final2-gate.log`) zastosować regułę „+2 min wymaga decyzji” wobec 1155,6 s i zapisać wynik w Notes. | C8 |
| E6 | Domknięcie: w Notes zapisać zmianę decyzji 4.3 „`edge/` poza `tsc`” na `web/tsconfig.edge.json` (4.22, 2026-12-11 `(auto)`), o ile jej jeszcze nie ma. | handoff 4.22, Open |

Stan E1–E4 przy domknięciu: E1 i E3 zapisane w Notes (`51b4c13`); E2 i E4 zrobiła Sofia (DW-467–472, DW-454 zamknięty, właściciele DW-445–447, DW-464, DW-465 → `epic-luki-mapy`; 4.20–4.24; commity `93027392`, `b8f12691`; plik stanu, linie 82, 84).

### Nowe wpisy `deferred-work.md` (proponowane; numer nadaje Epic Lead)

| Wpis | Treść | Właściciel | Severity | Źródło |
|---|---|---|---|---|
| `DW-NEW-retro-kontrakt-1` | `Start-FetchInterceptor` wybiera cel przez `Select-CdpPageTarget` (`about:blank` pierwsze), a nie „dokładnie jedna strona albo błąd”. Żywe checki `check-hotfix-driver`, `check-smoke`, `check-supervise`, `check-browserhost-adopt` mogą trzymać żądania złej karty. Pierwszy żywy bieg sprawdza wybór celu. | epic-zywy-bieg-raz-na-epike | medium | D2 |
| `DW-NEW-retro-kontrakt-2` | Stary filtr DW-409 w `netflix-probe-common.mjs:256`, `netflix-dump-screens.mjs:62`, pięciu checkach `check-browserhost-*` i `Start-CheckBrowser` (`MediaStation.Checks.psm1:1169`); DW-409 ma `resolved`. | epic-nocna-sonda-dryfu (sondy); checki z migracją DW-404 | medium | D3 |
| `DW-NEW-retro-kontrakt-3` | `account-read` to lista zakazów z wykryciem po nawigacji: `Runtime.evaluate`, `Runtime.callFunctionOn`, `Page.reload`, `Page.navigateToHistoryEntry` przechodzą, `fetch()` bez nawigacji nie jest wykryty. Przed pierwszym użyciem w sondzie: lista dozwolonych poleceń albo zapis w AD-19. | epic-nocna-sonda-dryfu | medium | D5 |
| `DW-NEW-retro-kontrakt-4` | `fetch-interceptor-live-lets-another-origin-through`: górna granica `otherMs -lt 1000` na zegarze ściany w każdym biegu bramki (rodzina DW-463). | epic-luki-mapy | low | D6 |
| `DW-NEW-retro-kontrakt-5` | Luki skanu strażnika L0: `.tsx`, `.js`, `.cjs`, `.mts`, `web/**/*.mjs`, polecenia w `.ps1`, foldery z kropką (`.github`), import w szablonie tekstowym; brak reguły na nowy klient WebSocket w Node. | epic-luki-mapy | low | D11 |
| `DW-NEW-retro-kontrakt-6` | Kod L3 po sweepie: duplikaty pomocników (`countClicks`, `expectRing`/`key`/`ringWhenSet` z inną semantyką limitu, `newRoot`, `start`, odczyt `DevToolsActivePort`, szukanie `msedge.exe`, `screens.json`); `launchEdge` ok. 466 linii w jednym domknięciu; czas wirtualny wstrzymany po `advancePageClock`; suity odtwarzania bez prefiksu `L3 <obszar>:` i skan repo w suicie L3. | epic-luki-mapy (dodaje następne testy L3) | low | D10, D12, A2–A4 |

Numery przy pierwszym merge'u: `DW-NEW-retro-kontrakt-1` do `-6` → DW-467 do DW-472.

Domknięcie (wpisy w `deferred-work.md` z tej gałęzi; numer nadaje Epic Lead przy merge'u):

| Wpis | Treść | Właściciel | Severity | Źródło |
|---|---|---|---|---|
| `DW-NEW-retro-closeout-1` | Rozwiązanie konfliktu 4.23 z 4.26 w `web/page/edge/harness.edge.test.ts` nie miało przeglądu; review po scaleniu pominięte `(auto)`. | epic-luki-mapy | low | C3 |
| `DW-NEW-retro-closeout-2` | Ostatnia poprawka 4.25 (`dab7b796`, `Start-Process` w przypadkach Edge modułu) bez drugiego niezależnego przeglądu. | backlog | low | C4 |
| DW-473 (zmiana) | Właściciel „Epic Lead (do przypisania)” → `epic-luki-mapy`, linia Update 2026-12-11 `(auto)`. | epic-luki-mapy | medium (unverified) | C2 |

### (b) Do odbioru użytkownika (lista odbioru)

Epika dotyczy testów na fixture'ach w headless Edge. Odbiór jest krótki. Plan odbioru pisze Initiative Lead (`fp-acceptance`). Żaden punkt nie wymaga konta Netflix ani foregroundu.

1. **U1: bramka na UM760.** `pwsh -NoProfile -File tools/run-gates.ps1 -Ref um760-kontrakt`. Oczekiwane: `GATE PASS`; `RUNNER vitest-edge passed=111 failed=0 skipped=0` (stan po 4.25; więcej, jeśli doszły testy); `EDGE version=<x>`; `CHECKS ... deferred=0`; `MAP covered=18 live-only=252 gap=15`. Zapisać czas bramki wobec pomiaru końcowego na ALDER (E5). W czasie biegu nie pokazuje się żadne okno Edge. Bramka ma przejść także wtedy, gdy powłoka ma `__COMPAT_LAYER` (4.25).
2. **U2: `npm run test:edge` na UM760.** W `web/`: `npm ci`, `npm run contracts`, `npm run build:shell`, `npm run test:edge`. Oczekiwane: wszystkie testy `passed`, 0 `skipped`, brak okna, brak logowania do Netflix.
3. **U3: czerwień przy zmienionym selektorze.** `node --test tools/l3-mutation.test.mjs` jest zielony (test sam sprawdza czerwień na kopii z innym `data-uia`). Ręcznie, opcjonalnie: skopiować `web/page/drivers/netflix/fixtures/` do folderu tymczasowego, zmienić `data-uia="nav-home"` w `browse.html`, ustawić `$env:MS_FIXTURE_DIR` na ten folder i uruchomić `npm run test:edge`: wynik czerwony z nazwą `browse`.
4. **U4: `ci.yml` na runnerze GitHub.** Bieg workflow na gałęzi: zielony, krok „Show the Edge version” drukuje wersję. Ten punkt łączy się z U1 i U2 `epic-bramka-i-ci`.
5. **U5: decyzje `(auto)` do ewentualnego cofnięcia:**
   - czas bramki +ok. 2,1–2,3 min ponad bazę (T1, E1);
   - jeden Edge na przypadek L3 (plan 4.9:184);
   - 16 pozycji mapy `covered`, a żywa część zostaje w `reason` (plan 4.14:106-108);
   - bodźce w stronie, zastępniki serwisu, wirtualny zegar i wstrzyknięty model odtwarzacza zamiast „`Runtime.evaluate` tylko do asercji” (plany 4.9, 4.10, 4.11, 4.16, 4.17);
   - kod L3 poza `tsc` (plan 4.3:165; R3 to zmienia);
   - brak `msedge.exe` to FAIL w każdym biegu, także poza bramką (plan 4.7:133);
   - DW-409 ze statusem `resolved` (plan 4.7:136);
   - Shell mierzony bez hosta, wyjście `live-only` nieużyte (plan 4.18:180);
   - `account-read` jako lista zakazów z wykryciem i zamknięciem (plan 4.12:103, :114, :117);
   - domknięcie: strażnik 4.20 czyta pozycję wywołania, nie przepływ sterowania (handoff dev 4.20);
   - domknięcie: `null` = pusta lista w obu językach wyboru celu (plan 4.21);
   - domknięcie: kod L3 w `tsc` przez `web/tsconfig.edge.json` (plan 4.22; zmienia decyzję 4.3);
   - domknięcie: review po scaleniu 4.23 pominięte, konflikt z 4.26 bez przeglądu (C3);
   - domknięcie: `Start-CheckBrowser` bez zmiany w 4.25, przypadki modułu przez `Start-Process` (plan 4.25; C4, DW-476);
   - domknięcie: poprawka 4.26 w harnessie (skrypt za linkiem arkusza), bez zmiany drivera i asercji (plan 4.26).
6. **U6 (opcjonalnie, dotyczy DW-473):** w czasie odbioru na UM760, jeśli użytkownik i tak otwiera Netflix: otwarty modal i `/title/`, także na wolnym łączu; pierścień bez klawisza stoi na „Odtwórz”, nie na „Moja lista”. To obserwacja na koncie, więc tylko w odbiorze użytkownika.

### (c) Proces (linie `process:`; dowód to id pozycji retro)

| # | Linia |
|---|---|
| X1 | `process: AGENTS.md Web tests — npm test potrzebuje npm run contracts (host-literals.json jest git-ignorowany); npm run test:edge potrzebuje contracts i build:shell; node --test tools/l3-mutation.test.mjs potrzebuje npm ci i contracts; bez nich testy są czerwone, nie pominięte (retro epic-kontrakt-strony-headless P1)` |
| X2 | `process: _bmad/custom/fp-lead-core.toml merge_checks — bramka trwa ok. 19 min na ALDER (1150–1165 s po epice 4), nie ok. 16 min (retro epic-kontrakt-strony-headless T2; cut-release.ps1 i ci.yml zmienia R5)` |
| X3 | `process: fp-lead-core references/sessions.md albo ensure-worktree-base.ps1 — nowy worktree dostaje _bmad/custom/config.user.toml z głównego checkoutu, albo brief każdego etapu podaje folder epiki dla tickets.py find; dziś find pada z no active initiative w prawie każdym etapie (retro epic-kontrakt-strony-headless P2)` |
| X4 | `process: fp-ticket-lead albo override bmad-build-auto — powiedzieć, czym commituje sesja Dev bez człowieka (git z wiersza poleceń po ścieżkach czy propozycja commitu Nimbalyst); 4.17, 4.18 i 4.19 użyły git, Ticket Lead 4.18 zgłosił odstępstwo (retro epic-kontrakt-strony-headless P6)` |
| X5 | `process: fp-ticket-lead brief Dev — bramkę uruchamiać w tle z limitem co najmniej 45 min (bramka ok. 19 min plus czekanie na mutex), bo limit 600 s zabił bramkę w 4.14 i 4.16 (retro epic-kontrakt-strony-headless P3)` |
| X6 | `process: override bmad-build-auto Finalize — blok Auto Run Result etapu planu (ready-for-dev) zastępuje blok dev, front matter i ciało mają ten sam status i flagę followup_review, a wpisy DW z review są w polu deferred; sesja Dev zapisuje log review przed bramką, żeby zatrzymana sesja go nie gubiła (retro epic-kontrakt-strony-headless P4)` |
| X7 | `process: fp-ticket-lead Finishing — plik handoffu Ticket Leada ma fakty (status, bramka, liczby, Open), nie tylko „see message”; 4.2, 4.13, 4.16 (retro epic-kontrakt-strony-headless P5)` |
| X8 | `process: fp-lead-core build_metrics — mierzyć też zużycie limitu sesji Leadów i sesji obok budów, żeby Program Lead mógł ocenić, czy epika zmieści się w limicie tygodniowym; epika 4 stała 4 dni na limicie (retro epic-kontrakt-strony-headless P7)` |
| X9 | `process: AGENTS.md Known pitfalls — wpisu o __COMPAT_LAYER nie usuwać po 4.25, tylko zmienić: testy i bramka startują już Edge bez zmiennej (4.25), ale żywe checki (Start-CheckBrowser, check-shell-long-title.ps1) nadal ją przekazują, więc po włączeniu live_checks na ALDER padną z Edge exited (code 0) (DW-476; retro epic-kontrakt-strony-headless C1)` |
| X10 | `process: fp-ticket-lead — sesja etapu (Plan, Dev) po wysłaniu handoffu nie pracuje dalej w worktree; w 4.23 Plan pracował obok Dev, a Dev #2 po handoffie (retro epic-kontrakt-strony-headless C7)` |
| X11 | `process: fp-ticket-lead — brak etapu „merge master” dla planu built: bmad-build-auto wymaga wtedy review, a brief tego nie mówi; opisać etap (merge, konflikty, bramka, review rozwiązania konfliktu tak/nie); po odtworzeniu worktree Dev dostał „Workspace is not trusted” (4.23; retro epic-kontrakt-strony-headless C3, C7)` |

### (d) Dla właściciela architektury (Winston, przez Initiative Leada; retro nie edytuje)

| # | Dokument | Zmiana | Zgłosiły |
|---|---|---|---|
| W1 | AD-19 (`architecture-mediastation.md`, ok. `:1060-1095`) | (a) bodźce w stronie, zastępniki serwisu, `sessionStorage`, `video.volume`, wstrzyknięty model odtwarzacza i stan `<video>` bez strumienia wobec „`Runtime.evaluate` tylko do asercji”; (b) „stałe rozmiary” wobec `overflow`, `display:block`, `min-height` w `layout.css`; (c) wirtualny zegar strony (DW-463); (d) źródło arkusza `/__ms-l3/layout.css`, mapowanie przypadek → plik `MS_FIXTURE_DIR`, Vitest `collect` dla pokrycia plików; (e) dzieci, nowe strony, worker bez `Fetch` w Edge 158, `<x>` linii `EDGE`; (f) L3 na zbudowanym Shellu; (g) opcja `origin` i forma `/*` listy `account-read`; (h) rodzaje plików reguły (b) strażnika L0; (i) kształt `trustedPageKeys`; (j) „jedna funkcja wyboru celu” wobec `Start-CheckBrowser`; (k) nieaktualne: `:1062` (usunięty test `No_playwright_package_in_any_project_or_web_package`), `:1064` (`Cdp` w `netflix-probe-common.mjs`, `.d.ts` zamiast `cdp.d.mts`, `osk-overlay-probe` jako importer), `:1076` (linie `SKIP` już zniknęły) | 4.1–4.6, 4.9–4.13, 4.16–4.18 |
| W2 | AD-20 | nieaktualne: `:1114`, `:1119` (`Invoke-EdgeStep`, 9 wierszy; dziś 10), `:1135-1136` i `:1143` (7 przypadków pominiętych, `deferred=14`), `:1142` (`RUNNER check` skipped 30; dziś 16), `:1150` (powód `deferred DW-409`), `:1156` („dziś 8 wpisów”; dziś 9), `:1157` (ok. 17,1 min; dziś ok. 19), `:1158` (DW-410 „przeniesiony do epic-kontrakt-strony-headless”; właściciel `epic-bramka-i-ci`, Notes linia 66); brak: `-EdgeOnly`, reguła braku Edge poza bramką, kolejność linii `EDGE` i stan `n/a`, krok 9 startuje headless Edge | 4.5–4.8, 4.15, 4.19 |
| W3 | AD-22 | czy pozycja `covered` może trzymać żywą resztę w `reason`; `-EdgeOnly` | 4.6, 4.14 |
| W4 | AD-19 / AD-23 | `account-read`: lista dozwolonych poleceń czy lista zakazów z wykryciem po fakcie (D5) | retro |
| W5 | AD-18 (`:1038`) | „przed tą epiką bramka nie uruchamia Edge headless”: czas przeszły | retro |
| W6 | AD-19 (`architecture-mediastation.md:1083`) | AD-19 nie mówi, że arkusz fixture'u (`layout.css`) działa, zanim strona zobaczy `body` (harness 4.26: `withLayoutLink`) | 4.26, retro C2 |

## Decision records

Bieg headless: retro tylko proponuje, nic nie zapisuje. W repo jest 5 ADR (`src/MediaStation.App/Hosts/Browser/adr-*.md`, `tools/adr-*.md`). Żaden nie zapisuje decyzji niżej.

| Propozycja | Plan i commit | Test (trudno odwrócić, zaskakuje, kompromis) | Stan |
|---|---|---|---|
| `tools/adr-page-target-rule-in-two-languages.md`: reguła wyboru celu strony żyje w `cdp.mjs` i w module PowerShella („change both together”), a `Start-CheckBrowser` zostaje przy swojej regule „jedna strona na `about:blank`”. Powód z planu: moduł potrzebuje reguły bez Node; zmiana `Start-CheckBrowser` dotyka żywych checków. | plan 4.6:32, :139; `815b82a`, merge `253b123` | tak: dwie implementacje jednej reguły, trzecia inna; R2 tylko łagodzi | proponowany, niezapisany |
| `tools/adr-account-read-detects-and-closes.md`: tryb `account-read` to lista zakazów; naruszenie nawigacji wykrywa po fakcie, zamyka przeglądarkę i zabija drzewo procesów; `chrome-error://` to naruszenie. Powód z planu: CDP nie daje blokady wszystkich ścieżek przed wykonaniem; tryb ma czytać. | plan 4.12:103, :114, :117; merge `2fe5701` | tak: zaskakuje (D5), dotyka prawdziwego konta, kompromis bezpieczeństwo/koszt | proponowany, niezapisany |
| `web/page/edge/adr-l3-one-edge-per-case.md`: każdy przypadek L3 startuje własny Edge. Powód z planu: izolacja stanu strony i przypadku; koszt to czas kroku `npm-test-edge` (ok. 1 s na przypadek). | plan 4.9:184, :234; merge `a79900e` | tak: główny powód wzrostu bramki (T1); zmiana dotyka wszystkich plików L3 | proponowany, niezapisany |

Inne decyzje `(auto)` z planów (bodźce w stronie, `layout.css`, `edge/` poza `tsc`, `covered` z resztą w `reason`) należą do AD-19 i AD-22 (W1, W3) albo zmienia je R3, więc nie dostają ADR.

## Acceptance verdict

**accepted-with-open-items** (werdykt maszyny; kryteria zadeklarowane w pliku epiki, Done when 1–6; brak decyzji człowieka). Domknięcie 2026-12-11 potwierdza werdykt.

Domknięcie:

- `pending_tickets` jest puste: 26 z 26 `done` (19 plus remediacja 4.20–4.26).
- R1–R5 wylądowały (4.20–4.24). Zastrzeżenia z G3 i G4 są mniejsze: G4 ma strażnika wywołania (4.20); kod L3 jest w `tsc` (4.22). D11 (DW-471) zostaje.
- `master` był czerwony od restartu 07:30 do merge'u 4.26 (`7c962ca3`): C1 i C2, oba naprawione bez osłabienia asercji. Bramki scalające remediacji: `GATE PASS` (4.20 bieg 3, 4.21, 4.22, 4.23-m, 4.26; 4.24 i 4.25 na bramce Ticket Leada).
- Pomiar końcowy po 4.25 robi Epic Lead (E5); retro go nie ma.
- Pozycje otwarte z właścicielami: E5, E6, X1–X11, W1–W6, DW-467–476 według rejestru, `DW-NEW-retro-closeout-1` (epic-luki-mapy), `DW-NEW-retro-closeout-2` (backlog), U1–U6.

Stan pierwszego biegu:

- `pending_tickets` jest puste: 19 z 19 `done`.
- Done when 1–6 są spełnione w ewidencji (G1–G6). Zastrzeżenia: G1 bez dowodu z runnera GitHub (U4); G3 z lukami zakresu skanu (D11); G4 bez strażnika wywołania przypadków (D1, R1).
- Bramka: 15 bramek scalających `GATE PASS`; 4 tickety scalone na bramce Ticket Leada (P3 AD-20). Jedna czerwień przez test niestabilny spoza epiki (DW-466).
- Bramka końcowa na `master` `8731720`: `GATE PASS`, 1155,6 s, `vitest-edge` 106, `deferred=0`, `EDGE version=158.0.4370.61`.
- Reguła czasu bramki: przekroczona (+129,6 s wobec 1026 s); decyzja w Notes należy do Epic Leada (T1, E1). To decyzja Epic Leada, nie kryterium Done when.
- Pozycje otwarte z właścicielami: R1–R5 (proponowane tickety 4.20–4.24), E1–E4, `DW-NEW-retro-kontrakt-1` do `-6`, DW-445–447, DW-454, DW-464, DW-465 (E2), X1–X8, W1–W5.
- Żaden finding nie blokuje kryteriów: D1–D15 to luki weryfikacji, utajone błędy albo tekst.
- Werdykt maszyny nie jest odbiorem użytkownika. Tylko jego „accepted” pozwala Sofii zamknąć epikę.

## Open questions

1. Czy wzrost bramki o ok. 2,2 min zostaje (E1), czy L3 przechodzi na jeden Edge na suitę? Decyduje Epic Lead w Notes; użytkownik może cofnąć w U5.
2. Czy `account-read` ma być listą dozwolonych poleceń przed pierwszym użyciem w sondzie (D5, W4)? Decyduje Winston.
3. Czy `Start-FetchInterceptor` wybiera dobrą kartę w żywych checkach (D2)? Odpowie pierwszy żywy bieg (epic-zywy-bieg-raz-na-epike).
4. Ile trwa bramka na UM760 i na runnerze GitHub (U1, U4)?
5. Domknięcie: czy pomiar końcowy po 4.25 mieści się w regule +2 min wobec 1155,6 s (E5, C8)?
6. Domknięcie: czy runtime na prawdziwym serwisie stawia pierścień na `add-to-my-list`, gdy `play-button` nie ma jeszcze szerokości (DW-473, U6)?

## Assumptions

- Epika z briefu: folder `_bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/`; `tickets.py status` bez błędu; `pending_tickets` puste.
- Werdykt maszyny `accepted-with-open-items` bez decyzji człowieka.
- Zakresy: diff każdego merge'a `Merge ticket 4.<n>` wobec pierwszego rodzica dla przypisania do ticketu; cały zakres `c0290e9..8731720` bez `_bmad-output/`, `.agents/`, `_bmad/` dla widoków zbiorczych i przeglądu; `git_evidence.py` raz na całym zakresie (27 z 40 merge'y zmierzonych na osi pierwszego rodzica; reszta to merge'e `master` do gałęzi ticketów). Nie liczono zakresów „baseline do baseline”, bo zawierają cudze merge'e.
- Plany, handoffy i metryki czytały subagenty (cztery grupy planów plus zestawienie) z odnośnikami do linii. Retro sprawdziło w źródle: D1 (`:444`, `:1910`), D2 (`psm1:1228-1236` i stan w `c0290e9`), D4 (`web/tsconfig.json:20`), D6 (`:399-405`), D7 (`cdp.mjs:53-56`), D8 (`fixture-cases.ts:24-29`), D9 (`harness.ts:678`), D13 (`run-gates.ps1:104-108`, ADR `:8-14`), P9 (wpisy DW w `deferred-work.md`), T1 (sumy kroków z logów bramek), T2 (`fp-lead-core.toml:52`, `cut-release.ps1:62`).
- Przegląd diffu: jeden subagent ze skillem `bmad-review`, trzy soczewki po kolei w jednej sesji, bez biegów testów. Nie sprawdził: biegów `npm run test:edge` i bramki, zachowania `windows-latest`, wpływu D2 na żywe checki.
- Czas bramki: sumy kroków z logów bramek scalających i z planów (worktree) oraz z logu pomiaru końcowego Epic Leada na `master` w głównym checkoucie (suma linii `PASS` kroków, 1155,6 s). Retro nie uruchomiło bramki.
- Brak transkryptów sesji: lekcje procesu z planów, handoffów, pliku stanu Epic Leada, metryk, logów i gita.
- Domknięcie (brief Epic Leada): bieg headless, tylko aktualizacja; źródła to `git log` merge'y 4.20–4.26, handoffy Ticket Leadów i Dev (`%TEMP%\mediastation-briefs\4.2<n>-*-handoff.md`), logi `4.20-merge-gate*.log`, plik stanu Epic Leada, `deferred-work.md` (DW-473–476) i `build_metrics.py summary`. Bez nowego przeglądu diffu remediacji: jego przeglądy są w planach (4.25 z niezależnym review; reszta z przeglądem etapu dev). Bez biegu bramki i testów.
- Domknięcie zmienia też `deferred-work.md` (brief): dwa wpisy `DW-NEW-retro-closeout-1/2` i właściciela DW-473 (linia Update). To odstępstwo od reguły „dokument to jedyny zapis” z polecenia Epic Leada.
- Werdykt domknięcia `accepted-with-open-items` bez decyzji człowieka.
- Wszystkie pozycje R1–R5, E1–E4, `DW-NEW-retro-kontrakt-1` do `-6`, U1–U5, X1–X8, W1–W5 i trzy ADR to propozycje; żadna nie jest zastosowana. Retro zmienia tylko ten plik.
