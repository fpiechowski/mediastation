---
title: 'Zamknięcie epiki: stan wpisów DW, decyzja o trzech ADR, czas bramki i zebranie odroczeń'
type: chore
ticket: '21'
created: '2026-12-22'
status: ready-for-dev
baseline_revision: 'fba6994f84a2efbf76b75cea75d962ab77a2ffc2'
route: full
route_source: pinned
risk: low
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Traces:** R3, R4, R5, R12

**Problem:** Epika `epic-zywy-bieg-raz-na-epike` ma scalone wpisy 6.1-6.20, 6.22 i 6.23 (`master` `fba6994f`). Nikt jeszcze nie zapisał w jednym miejscu dowodu „Done when” epiki: stanu wpisów DW z właścicielem tej epiki, decyzji o trzech ADR z retro epic-mapa-pokrycia, czasu bramki wobec bazy AD-20 i odroczeń planów epiki. Trzy komentarze w `tools/live-run.ps1` i jeden w `tools/live-run/start.ps1` nadal nazywają `live_checks` przełącznikiem (dwa z nich: przełącznikiem agentów), a ten klucz zniknął w 6.18.

**Approach:** Bez nowego harnessu i bez kodu poza poprawką komentarzy. Jeden commit poprawia komentarze; jeden bieg `tools/run-gates.ps1 -Ref 6.21` daje dowód bramki, self-testu skryptu biegu, mapy i czas; drugi commit zapisuje wyniki w `deferred-work.md` (linie Update i statusy według tabeli w Design Notes) i jedną linię w `Notes` epiki.

## Boundaries & Constraints

**Always:**
- R3, R4, R5, R12: dowód „Done when” 1-6 epiki pochodzi z drzewa i z biegu bramki, nie z pamięci.
- Maszyna: ALDER (etap planu: `ALDER`, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Etap dev sprawdza ją znowu poleceniem z `AGENTS.md` („Current machine”) i zapisuje wynik.
- Live checks off: żaden `tools/check-*` żywy, żadna aplikacja, żaden Edge z oknem, nic na koncie Netflix, żaden prawdziwy bieg `tools/live-run.ps1` (tylko `-SelfTest`, który biegnie w bramce). Testy .NET tylko przez krok `dotnet-test` bramki (`Category!=Desktop`).
- Bramka biegnie raz, w tle, z limitem 45 min lub więcej, z `Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue` w tym samym poleceniu (baza AD-20 jest bez tej zmiennej). Sesja czeka na `GATE PASS` albo `GATE FAIL` w tej samej turze.
- Wpis DW dostaje status zamknięty tylko z dowodem z drzewa (commit, przypadek albo linia bramki). Każda linia Update ma datę budowy i `(auto)`, w formie `Update <data> (auto), Dev (ticket 6.21), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): ...`, jako ostatnia linia wpisu.
- Edycje: `tools/live-run.ps1` i `tools/live-run/start.ps1` mają CRLF, bez BOM, tylko ASCII; `deferred-work.md` ma LF, bez BOM; plik epiki ma CRLF, UTF-8 bez BOM. Edycja skryptem PowerShell (`ReadAllText`, `Replace`, `WriteAllText` z UTF-8 bez BOM), po każdej `git diff --stat` i sprawdzenie, że zmieniły się tylko zamierzone linie (AGENTS.md, „Known pitfalls”). Nowy tekst w obu skryptach tylko ASCII.
- Nowy wpis w `deferred-work.md` dostaje nagłówek `### DW-NEW-6.21-<k>: <tytuł>` (k od 1), nigdy prawdziwy numer.

**Never:**
- Żadnej zmiany kodu poza czterema komentarzami (linie 70, 115, 3168 `tools/live-run.ps1` i linia 16 `tools/live-run/start.ps1`). Dane przypadków self-testu R3 (`tools/live-run.ps1` linie 3129, 3130, 3151, 3174, 3176) zostają bez zmiany (Design Notes, D2).
- Żadnej zmiany w `tools/run-gates.ps1` (DW-448, reszta DW-519), w `tools/coverage-map.json` (DW-503, DW-504, DW-505), w checkach, w `src/`, w testach, w `.github/`.
- Żadnej edycji architektury i żadnego pliku `tools/adr-*.md`. Brakujące zdania AD idą do `Open` handoffu (Winston przez Initiative Leada).
- Żadnej zmiany `_bmad/custom/fp-lead-core.toml` ani przełącznika `live_run` (decyzja użytkownika).
- Żadnej zmiany pola `owner` wpisów DW (Design Notes, D4) i żadnej pracy nad wpisami z właścicielem `backlog` (DW-479..489, DW-491).
- Żadnej decyzji o czasie bramki ponad 1320 s: to osobna decyzja Epic Leada (AD-20).

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| R12 | Szczęśliwa ścieżka bramki | bramka `-Ref 6.21` na commicie po poprawce komentarzy | ostatnia linia `GATE PASS`; `MAP covered=33 live-only=252 gap=0`; w `selftests.log` linie `PASS live-run [5.1]` i `PASS live-run [7]` | brak |
| R12 | Czerwony test ze znanym wpisem DW | `GATE FAIL`, czerwony test to DW-520 (`BrowserHostTests.ForeignDocument_without_hello_close_from_the_menu...`), DW-485 albo DW-494 (`TestWaitTests...`) albo DW-483 (`check-run-entries [7]`) | nazwa testu, krok i log idą do planu; najpierw linia Update w tym wpisie DW, potem jeden powtórny bieg bramki `-Ref 6.21b` na tym samym kodzie; oba wyniki w planie | drugi bieg też czerwony: HALT `blocked` z nazwą testu |
| R12 | Inny czerwony test albo krok | `GATE FAIL` bez znanego wpisu DW | nazwa testu, krok i log idą do planu | HALT `blocked` z nazwą testu i krokiem (bez obejścia) |
| R12 | Czas bramki ponad regułę (oczekiwane, D6) | suma sekund kroków > 1320 s (1200 s z AD-20 plus 120 s) | suma, czas ścienny, kroki z największym przyrostem (wobec 5.8b i 6.19-20, D6) i porównanie idą do planu | nie błąd; punkt `Open` handoffu dla Epic Leada (AD-20), bez decyzji |
| R3 | Komentarz po poprawce | `git grep -n live_checks -- tools` | dokładnie 5 trafień: `tools/live-run.ps1` linie 3129, 3130, 3151, 3174, 3176 (dane przypadków R3); 0 trafień w komentarzach i w tekście pomocy | inne trafienie: poprawić komentarz w tym samym commicie, przed bramką |
| R5 | Wpis DW bez dowodu zamknięcia | wpis z listy (a) bez commitu, przypadku albo linii bramki | status bez zmiany, linia Update z wynikiem „zostaje open” | brak |
| R5 | Nowa pozycja mapy z właścicielem | pozycja z polem `owner` w `tools/coverage-map.json` | id, właściciel i commit (`git log -S`) idą do planu jako wynik; mapa bez zmiany | brak (na `fba6994f` żadna pozycja nie ma `owner`) |

</intent-contract>

## Code Map

- `tools/live-run.ps1` -- skrypt biegu (CRLF, ASCII). Komentarze do poprawki: linia 70 (pomoc: „`live_checks` is another switch and never starts a run”), linia 115 (pomoc `-BreakRule`: „live-run-key (the reader of the switch reads `live_checks` and not `live_run`)”), linia 3168 (komentarz R3: „`live_checks` is the switch of the live checks of the agents”). Nie zmieniać: linie 3129, 3130, 3151, 3174, 3176 (dane przypadków `switch-reader-forms`, `start-live-run-off-is-refused`, `start-live-checks-does-not-switch-on`), nazwa przypadku `start-live-checks-does-not-switch-on` (linie 2866, 3169, 3766), lista reguł w linii 83 i `ValidateSet` w linii 158.
- `tools/live-run/start.ps1` -- linia 16 (komentarz reguły przełącznika: „The key of `live_checks` is never read: it switches the live checks of the agents, not this run.”). Linie 39-40 (`'live_' + 'checks'`) już omijają grep: bez zmiany.
- `tools/run-gates.ps1` -- tylko do odczytu. `-Ref 6.21` daje folder logów `%TEMP%\mediastation-briefs\6.21-gate\`, inwentarz w `<LogDir>\inventory\` (`dotnet.jsonl`, `cases.jsonl`). Po każdym kroku linia `PASS|FAIL <step> <s> s`; brak linii sumy czasu. Self-test `tools/live-run.ps1` jest w kroku `selftests` (wpis 6, `Get-SelfTestChecks`); test mapy to krok `coverage-map`.
- `tools/check-checks-module.ps1` -- tylko do odczytu. Przypadek `moonlight-host-could-not-run` (linie 3890-3894, `Get-NoExeProblems` linie 3870-3887): bieg `check-moonlight-host.ps1` bez exe daje exit 2, `STEP <id> COULD-NOT-RUN no-build` dla każdego kroku i jedną linię `VERDICT could not run`. Dowód zamknięcia DW-435.
- `tools/check-moonlight-host.ps1:1461` -- `Stop-CouldNotRun ... -StepReason 'no-build'` przy braku `MediaStation.exe` (commit `1a8fd926`, 6.23); wcześniej `throw` bez linii `STEP` (DW-435).
- `tools/coverage-map.json` -- tylko do odczytu. Na `fba6994f`: `covered=33 live-only=252`, `gap=0`, 0 pozycji z `excluded`, 0 pozycji z `owner`.
- `_bmad/custom/fp-lead-core.toml:28` -- `live_run = false`; linia 26 to linia historii `live_checks` (poza `tools/`).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- LF. Linie na `fba6994f` (nagłówek / `status:` / ostatnia linia wpisu): DW-431 4692/4699/4701; DW-432 4703/4710/4711; DW-433 4713/4720/4721; DW-435 4723/4730/4731; DW-439 4754/4761/4762; DW-440 4773/4780/4781; DW-444 4804/4811/4811; DW-448 4864/4871/4871; DW-451 4896/4903/4903; DW-452 4905/4912/4915; DW-476 5082/5089/5090; DW-515 5457/5465/5465; DW-519 5498/5507/5507; DW-520 5509/5517/5517. Edycje idą od końca pliku do początku, więc numery linii wyżej się nie przesuwają.
- `_bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike.md` -- CRLF. `## Notes` kończy się na linii 79 (decyzja 2026-12-13 o 6.23). Nowa linia Notes idzie po niej.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- tylko do odczytu. AD-20 „Czas bramki” (linia 1191): baza ok. 1200 s na ALDER, bez `__COMPAT_LAYER`. AD-22 „Protokół kroków” (linia 1282: strażnik L0 kroków w teście mapy) i linia 1302 (`check-netflix-dpad` czyta pole `excluded` z mapy przy starcie). Zdania o szwie `-Io` żywych checków: brak.
- Plany 6.1-6.20, 6.22, 6.23 (folder `tickets/` epiki) -- źródło listy odroczeń (Design Notes, D5).

## Tasks & Acceptance

**Execution:**
Każde polecenie idzie do `## Implementation Notes` tego planu: polecenie, kod wyjścia, commit, kluczowe linie wyjścia.
- [ ] `<plan>` -- sprawdzić maszynę (`AGENTS.md`, „Current machine”), `git rev-parse HEAD` i `git merge-base --is-ancestor fba6994f HEAD`; zapisać -- dowód „ran on” i commit.
- [ ] `tools/live-run.ps1`, `tools/live-run/start.ps1` -- przepisać cztery komentarze z Code Map tak, żeby żaden nie zawierał `live_checks` (przykłady w Design Notes, D2); jeden commit po ścieżkach `docs(live-run): comments no longer call live_checks a switch of the agents (6.21)` -- punkt (d) ticketu i decyzja 2 Epic Leada.
- [ ] `<plan>` -- uruchomić polecenie 1 (grep) i polecenie 2 (`live_run`) z `## Verification`; zapisać trafienia -- punkt (d).
- [ ] `%TEMP%\mediastation-briefs\6.21-gate\` -- uruchomić bramkę (polecenie 3) na commicie z komentarzami, w tle, limit 45 min lub więcej, czekać do `GATE PASS`/`GATE FAIL`; skopiować `<LogDir>\dotnet-test.log` do pliku logu testów z reguły briefu dev; czerwony test według macierzy -- verify (2), (3).
- [ ] `<plan>` -- uruchomić polecenia 4 (self-test skryptu biegu w `selftests.log`), 5 (przypadek DW-435), 6 (historia `run-gates.ps1`) i 7 (pliki ADR); zapisać czas bramki: suma sekund kroków, czas ścienny, każdy krok, różnica wobec 1200 s, werdykt progu 1320 s -- verify (2), (3), punkty (b), (c) ticketu.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- zapisać linie Update i statusy dokładnie według tabeli w Design Notes (D3), od końca pliku; `git diff --stat` i `git diff -U0` na pliku -- punkt (a) ticketu i verify (1).
- [ ] `_bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike.md` -- dodać jedną linię `Notes` po linii 79 (tekst w Design Notes, D1), CRLF -- punkt (b) ticketu.
- [ ] `<plan>` -- uruchomić polecenie 8 (statusy DW po zapisie) i wpisać wynik do Implementation Notes; jeden commit po ścieżkach `deferred-work.md`, plik epiki i plan: `docs(6.21): close epic-zywy-bieg-raz-na-epike: DW state, ADR decision, gate time` -- verify (1).

**Acceptance Criteria:**
- R3: WHEN the dev stage runs `git grep -n live_checks -- tools` after the comment commit, the output shall list exactly the 5 self-test data lines of `tools/live-run.ps1` (3129, 3130, 3151, 3174, 3176) and no comment or help line.
- R3: WHEN the dev stage reads `_bmad/custom/fp-lead-core.toml`, the file shall hold the line `live_run = false`.
- R12: WHEN the gate `-Ref 6.21` (or `-Ref 6.21b` after one allowed repeat) ends, its last line shall be `GATE PASS` and it shall print `MAP covered=33 live-only=252 gap=0`.
- R4: WHEN the dev stage reads `selftests.log` of that gate run, it shall find `PASS live-run [5.1]` and `PASS live-run [7]` and no `FAIL live-run` line.
- R12: WHEN the dev stage finishes, Implementation Notes shall give the gate command, its exit code, the commit, the sum of the step seconds, the wall time, the difference to 1200 s and the verdict of the 1320 s limit.
- R5: WHEN the dev stage reads `deferred-work.md` after its commit, each entry in the table of D3 shall have the status and the last Update line that the table gives.
- R5: WHEN the dev stage reads the epic file after its commit, `## Notes` shall have one new line with the decision on the three ADR and the Open item for Winston.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

Decyzje planu (2026-12-22 (auto), Plan 6.21, ALDER). Decyzje Epic Leada z briefu (2026-12-22 (auto)): (1) właścicielem DW-515 jest ten wpis (wpis 14 scalony); (2) poprawka komentarzy `live_checks` w jednym commicie; (3) bramka raz na gałęzi, porównanie z ok. 1200 s (AD-20), przyrost ponad 2 min to Open dla Epic Leada; (4) DW-518, DW-519, DW-520 z 6.16 i 6.17 w tabeli; (5) decyzja o trzech ADR w Notes epiki, bez edycji architektury.

**D1. Linia Notes epiki (dev wpisuje ją dosłownie, data budowy):**
`- Decision (<data> (auto), ticket 6.21, maszyna ALDER, master `fba6994f`): trzy ADR z retro epic-mapa-pokrycia. AD-22 niesie „strażnika kroków w teście mapy” (akapit „Protokół kroków”) i „check czyta mapę w czasie biegu” (pole `excluded` i `check-netflix-dpad`), więc `tools/adr-steps-guard-lives-in-the-map-test.md` i `tools/adr-check-reads-the-coverage-map-at-run-time.md` nie powstają. Decyzji „żywe checki nie mają szwu `-Io`” nie niesie ani AD-22, ani AD-20: to Open dla Winstona (przez Initiative Leada); `tools/adr-live-checks-have-no-io-seam.md` nie powstaje bez niej. Ta linia potwierdza decyzję Sofii z 2026-12-11 na kodzie epiki po 6.23.`

**D2. Komentarze i grep (decyzja (auto)).** Brief każe po poprawce „`grep` nie znajduje `live_checks` w `tools/`”. Na `fba6994f` grep daje 9 linii: 4 komentarze (70, 115, 3168, `start.ps1:16`) i 5 linii danych przypadków R3 w self-teście (3129, 3130, 3151, 3174, 3176). Dane przypadków to kod: dowodzą, że stary klucz nie włącza biegu (6.18 zostawił je celowo: „Przypadki self-testu z `live_checks = true` zostają słuszne”). Limit briefu („no code beyond the comment fix”) i „Done when” 3 epiki („`live_checks` w starym znaczeniu zniknął”) wybierają odczyt: po poprawce żaden komentarz ani tekst pomocy w `tools/` nie zawiera `live_checks`, a zostaje 5 linii danych R3. Jeśli Epic Lead chce zera trafień, linie danych dostają nazwę składaną jak w `start.ps1:40` (`'live_' + 'checks'`), bez zmiany zachowania: to zmiana kodu, więc Open dla Ticket Leada. Przykładowe teksty (ASCII; dev może je skrócić, ale bez `live_checks`):
- linia 70: `... a key in another section) is off. No other key of the file starts a run. Then it asks git ...` (zdanie o `live_checks` zastąpione).
- linia 115: `live-run-key (the reader of the switch reads another key of the file and not `live_run`)`.
- linia 3168: `# R3: the old key of the live checks (removed by ticket 6.18) never starts this run. With -BreakRule live-run-key the reader reads that key, and the refusal is gone.`
- `start.ps1:16`: `... is off. No other key is read: the old key of the live checks (removed by ticket 6.18) does not start this run.`

**D3. Tabela DW: wynik i zapis w `deferred-work.md`** (wiersze w kolejności zapisu od końca pliku; „Update” = nowa ostatnia linia wpisu w formie z Boundaries; treść Update po polsku, z dowodem):

| Wpis | Stan na `fba6994f` | Wynik | Zapis dev (linia na `fba6994f`) |
|---|---|---|---|
| DW-520 (6.16) | open, medium | zostaje open, bez ticketu w tej epice: test chwiejny pod obciążeniem, poprawka to zmiana testu (`tests/`), poza limitem wpisu | Update po 5517: wynik testu w bramce 6.21 (PASS albo FAIL z logiem) |
| DW-519 (6.16, 6.17) | open, low; część AST zamknięta w 6.17 | Update: reszta (tekst bramki „another gate run or live run holds it”) bez ticketu w tej epice: wpis 21 nie zmienia kodu poza komentarzami (brief Epic Leada 2026-12-22 (auto)); idzie z DW-448 do następnego ticketu, który zmienia `tools/run-gates.ps1` | Update po 5507; status bez zmiany |
| DW-518 (6.16) | done 2026-12-21 (6.17) | zamknięty, bez zmiany | brak |
| DW-515 (6.11) | open, medium (unverified) | Update: właściciel to wpis 21 (brief); wpis 14 dodał `-DesktopOnly`, ale żaden przypadek pulpitu nie uruchamia haka (`tools/live-run.ps1:1424`, `tools/live-run/idle.ps1:22`); wpis 21 nie dodaje kodu; pomiar wymaga pulpitu i człowieka: przypadek pulpitu w L5 żywego biegu albo odbiór na UM760; zostaje open | Update po 5465; status bez zmiany |
| DW-513, DW-506 | done 2026-12-21 (6.17) | zamknięte, bez zmiany | brak |
| DW-476 | done (6.9) | zamknięty; reszta z jego Update (pułapka w `AGENTS.md`) zrobiona w 6.20 (`88cb7a63`): `git grep __COMPAT_LAYER -- AGENTS.md` 0 trafień | Update po 5090 |
| DW-467 | done (6.9) | zamknięty, bez zmiany | brak |
| DW-453 | closed (6.7, `577df7af`) | zamknięty, bez zmiany | brak |
| DW-452 | open, medium | Update (część): w epice zrobione: `Get-StopReason` w miejsce 7 kopii (6.2, 6.3), `Write-UnfinishedSteps` w miejsce kopii `Write-MissingSteps` (6.22), wynik według powodu (6.23); zostaje open z resztą: szew wyniku kroku (6 wzorów) i porządek po biegu (3 wzory), poza zakresem epiki (Notes 2026-12-11: „część”) | Update po 4915; status bez zmiany |
| DW-451 | open, low | zostaje open, bez ticketu (decyzja Epic Leada 2026-12-05, E2): AD-22 ocenia wyjście bez `STEP` jako `could-not-run no-step-line`; pierwszy żywy bieg z `live_run = true` pokaże, czy trzeba ticketu naprawczego (`fp-lead-core`, `references/live-run.md`) | Update po 4903 |
| DW-450 | done 2026-12-12 | zamknięty, bez zmiany | brak |
| DW-449 | closed (6.6) | zamknięty, bez zmiany | brak |
| DW-448 | open, low | bez ticketu: żaden wpis epiki nie zmienił `tools/run-gates.ps1` (polecenie 6: tylko `b60f31dc` backlog-37 i `80175f33` backlog-38); zostaje open dla następnej epiki, która zmienia ten plik (jego `owner` to już mówi) | Update po 4871 |
| DW-444 | open, medium | zostaje open, bez ticketu (E2): poprawka to szew w `check-home-s10.ps1`, zmiana tego, co check robi | Update po 4811 |
| DW-442 | closed (6.15) | zamknięty, bez zmiany | brak |
| DW-441 | closed (6.6) | zamknięty, bez zmiany | brak |
| DW-440 | open, low | zostaje open, bez ticketu (E2): bramka `-ForegroundApp` (`tools/check-osk-netflix.ps1:254-256`, exit 2 bez `STEP`) i brak pliku dpad nadal bez linii `STEP`; AD-22: `could-not-run no-step-line` | Update po 4781 |
| DW-439 | open, low | Update (część): wykluczenie całego kroku jest (6.7, `ConvertTo-LiveRunExcluded`, zdanie w `tools/coverage-map.schema.md`); pole podkroku albo prefiksu nie powstało (zmiana schematu, AD-22, Winston); mapa na `fba6994f` ma 0 pozycji z `excluded`; zostaje open | Update po 4762; status bez zmiany |
| DW-437 | closed (6.6) | zamknięty, bez zmiany | brak |
| DW-436 | closed (6.6) | zamknięty, bez zmiany | brak |
| DW-435 | open, low | **zamknięty z dowodem z drzewa** (decyzja (auto), odstępstwo od listy (a), która go zostawia open): `tools/check-moonlight-host.ps1:1461` daje `Stop-CouldNotRun ... -StepReason 'no-build'` przed `Wait-ForegroundLock` (commit `1a8fd926`, 6.23, DW-499); przypadek `moonlight-host-could-not-run` w `check-checks-module` (exit 2, `STEP <id> COULD-NOT-RUN no-build` dla każdego kroku, jedna linia `VERDICT`) `PASS` w obu edycjach bramki 6.21 (polecenie 5). Opis wpisu (`throw`, kod 1, bez `STEP`) już nie jest prawdziwy | `status: open` → `status: closed` (linia 4730); Update po 4731. Gdy polecenie 5 nie da `PASS` w obu edycjach: bez zamknięcia, Update „zostaje open” jak DW-440 |
| DW-433 | open, low | zostaje open, bez ticketu (E2): `finally` z problemami nadal w action, errors, reload, restart; poprawka zmienia wynik kroku | Update po 4721 |
| DW-432 | open, low | **zamknięty decyzją epiki: duplikat przyjęty** (ticket, punkt (a); Notes epiki 2026-12-11): osobne wywołania pięciu checków browserhosta i `check-browserhost-e2e` (AD-22 „Jeden bieg na wywołanie”, 6.6 `20e79ef8`); czas drugiego biegu faz `e2e` zmierzy pierwszy żywy bieg (`run.jsonl`) | `status: open` → `status: closed` (linia 4710); Update po 4711 |
| DW-431 | open, low | zostaje open, bez ticketu (E2): ścieżki `PASS`, `FAIL`, `run aborted` i `lock` żywej części bez szwu `-Io`; decyzja „żywe checki nie mają szwu `-Io`” to Open dla Winstona (D1) | Update po 4701 |

**D4. Właściciel po zamknięciu epiki (decyzja (auto)).** Ten wpis nie zmienia pola `owner`. Wpisy, które zostają open z właścicielem tej epiki, dostają nowego właściciela w retro (wzór E2 retro epic-mapa-pokrycia), bo część czeka na pierwszy żywy bieg tej epiki (`references/live-run.md`: bieg po ostatnim scaleniu, przed retro). Lista jest w `Open` handoffu.

**D5. Odroczenia planów epiki (punkt (e)): zebrane tutaj, bez zmiany wpisów poza D3.** `deferred` niepuste mają plany 6.4 (DW-491, low, `owner: backlog`: nie zbieram), 6.6 (DW-505), 6.8 (DW-506 zamknięty, DW-507), 6.10 (DW-508, DW-509, DW-510, DW-511 zamknięty, DW-512), 6.11 (DW-513 zamknięty, DW-514, DW-515), 6.13 (DW-516), 6.15 (DW-517), 6.16 (DW-520). Po wycięciu epiki doszły 6.22 (DW-495 done, DW-496 done, DW-497, DW-498, DW-499 done) i 6.23 (DW-500). Plany 6.1-6.3, 6.5, 6.7, 6.9, 6.12, 6.14, 6.17 mają `deferred: []`; 6.18-6.20 nie mają pola `deferred` (ścieżka `process`). Wynik każdego otwartego wpisu (stan na `fba6994f`, sprawdzony w drzewie):
- czeka na pomiar w pierwszym żywym biegu (bez kodu teraz): DW-508, DW-509, DW-510, DW-514, DW-515, DW-517;
- trzeba rozstrzygnąć przed `live_run = true` (mapa; ten wpis mapy nie zmienia): DW-503 (0 pozycji z `excluded`; `check-osk-netflix#F5` i `check-netflix-dpad#17` bez pola), DW-505 (`check-netflix-dpad#15` ma `run` bez `-EpisodePrompts`), DW-504 (`check-browserhost-cdp-reset#4..#6` bez `needsPerson`);
- decyzja Winstona: DW-502;
- poprawka kodu bez zależności od żywego biegu: DW-497, DW-498, DW-500, DW-501, DW-507, DW-512, DW-516 (`tools/osk-overlay-probe/run.mjs` nadal bez `runnerRefusal`), DW-520.
DW-501 i DW-502..DW-504 pochodzą z przeglądu 6.23, nie z `deferred` jego planu; są tu dla pełnego obrazu.

**D6. Czas bramki.** Baza: ok. 1200 s (AD-20, „Czas bramki”, ALDER, 2026-12-12, bez `__COMPAT_LAYER`). `Notes` epiki nie mają nowszej bazy (X7). Próg: 1320 s sumy sekund kroków. Punkt odniesienia z etapu planu (nie baza): log bramki 6.19-20 na `88cb7a63` (`%TEMP%\mediastation-briefs\6.19-20-merge-gate.log`) ma 24 linie kroków i sumę **1829,4 s**: `selftests` 1043,3 s (w nim `live-run [5.1]` 282,6 s i `live-run [7]` 271,3 s, `selftests.log`), `check-checks-module` 102,7 + 85,9 s, `dotnet-test` 143,6 s, `npm-test-edge` 109,0 s. W bramce 5.8b (`bad9a29a`, 1204,7 s) `selftests` miał 478,8 s, a `check-checks-module` 59,9 + 53,0 s. Bieg 6.21 da więc prawdopodobnie ok. 1800 s, ok. 10 min ponad bazę: dev zapisuje sumę, kroki z największym przyrostem wobec 5.8b i punkt `Open` dla Epic Leada (AD-20: przyrost ponad 2 min to jego osobna decyzja), bez decyzji i bez zmiany bramki.

**D7. Open dla Winstona (przez Initiative Leada), bez edycji architektury:** AD-21 kroki 1, 4 i 5 (tekst kroku 5: kolejność lock, build, mutex po 6.17); AD-22: `busy` = mutex bramki zajęty, `no-build` przy przejściowym `npm ci`, limit czasu wywołania = `no-step-line`; AD-21 „Binds” nadal wymienia `live_checks`; brak decyzji „żywe checki nie mają szwu `-Io`” (D1); z planu 6.19: AD-21 nie wymienia ponawiania `user-returned` i `lock`, AD-22 każe Backlog Leadowi pisać do `Notes` planu odbioru, który powstaje po biegu.

## Verification

Wszystkie polecenia w narzędziu PowerShell (nie Bash: `*>` w Bash to glob, AGENTS.md), z katalogu worktree. `$G = "$env:TEMP\mediastation-briefs\6.21-gate"`.

**Commands:**
1. `git grep -n live_checks -- tools` -- expected: 5 linii, wszystkie w `tools/live-run.ps1` (3129, 3130, 3151, 3174, 3176); 0 w komentarzach i w pomocy.
2. `Select-String _bmad/custom/fp-lead-core.toml -Pattern '^live_run = false'` -- expected: jedno trafienie (linia 28).
3. `Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue; $s = Get-Date; pwsh -NoProfile -File tools/run-gates.ps1 -Ref 6.21 *> "$env:TEMP\mediastation-briefs\6.21-gate-console.log"; "exit=$LASTEXITCODE wall=$([int]((Get-Date) - $s).TotalSeconds) s" | Add-Content "$env:TEMP\mediastation-briefs\6.21-gate-console.log"` -- w tle, limit 45 min lub więcej (zwykle 20-23 min na ALDER); expected: ostatnia linia raportu `GATE PASS`, `exit=0`, `MAP covered=33 live-only=252 gap=0`, `DOTNET ... failed=0 skipped=0`. Suma czasu: `$s = Select-String "$env:TEMP\mediastation-briefs\6.21-gate-console.log" -Pattern '^(PASS|FAIL) (\S+)( \[[\d.]+\])? ([\d.,]+) s$'; $s.Count; ($s | % { [double]($_.Matches[0].Groups[4].Value -replace ',','.') } | Measure-Object -Sum).Sum` -- expected: 24 linie kroków (czyste checki mają `[5.1]`/`[7]`); plan zapisuje sumę, czas ścienny i każdy krok.
4. `Select-String "$G\selftests.log" -Pattern '^(PASS|FAIL) live-run \[' | % Line` -- expected: `PASS live-run [5.1] <s> s` i `PASS live-run [7] <s> s`, bez `FAIL` (self-test skryptu biegu nie pisze rekordów do `cases.jsonl`; jego wiersz jest tylko w `selftests.log`, `tools/run-all-check-selftests.ps1:10-12`).
5. `Get-Content "$G\inventory\cases.jsonl" -Encoding utf8 | ConvertFrom-Json | ? { $_.check -eq 'check-checks-module' -and $_.case -eq 'moonlight-host-could-not-run' } | % { "$($_.edition) $($_.result)" }` -- expected: `5.1 PASS` i `7 PASS` (dowód DW-435).
6. `git log --format='%h %s' 6ce7fd2e..HEAD -- tools/run-gates.ps1` -- expected: tylko `80175f33` (backlog-38) i `b60f31dc` (backlog-37), żaden commit wpisu 6.x (DW-448).
7. `Get-ChildItem tools -Filter 'adr-*.md' | % Name` -- expected: brak `adr-live-checks-have-no-io-seam.md`, `adr-steps-guard-lives-in-the-map-test.md` i `adr-check-reads-the-coverage-map-at-run-time.md`.
8. `Select-String _bmad-output/initiative-mediastation-mvp/deferred-work.md -Pattern '^### DW-(431|432|433|435|439|440|444|448|451|452|476|515|519|520):' -Context 0,16 | % { $h = $_.Line.Substring(4,6); $pc = $_.Context.PostContext; $end = [array]::FindIndex([string[]]$pc, [Predicate[string]]{ param($l) $l.StartsWith('### ') }); if ($end -ge 0) { $pc = $pc[0..([Math]::Max(0,$end-1))] }; $u = "$(@($pc | ? { $_ -match '^Update ' }) | Select-Object -Last 1)"; "$h | $(@($pc | ? { $_ -match '^status:' }) | Select-Object -Last 1) | $($u.Substring(0, [Math]::Min(48, $u.Length)))" }` -- expected: statusy i ostatnie Update według tabeli D3 (DW-432 i DW-435 `status: closed`, reszta bez zmiany statusu; każda z 14 ma Update z datą budowy i `Dev (ticket 6.21)`).
9. `git diff --stat fba6994f -- tools _bmad-output` -- expected: tylko `tools/live-run.ps1` (3 linie), `tools/live-run/start.ps1` (1 linia), `deferred-work.md`, plik epiki (1 linia) i ten plan.

**Live (not-applicable: live checks off):**
- Prawdziwy bieg `tools/live-run.ps1 -Trigger epic -Scope epic-zywy-bieg-raz-na-epike` (żywy bieg epiki po ostatnim scaleniu, `references/live-run.md`) -- `not-applicable`, powód `live checks off`; należy do Epic Leada po scaleniu tego wpisu, a przy `live_run = false` skrypt odmawia.
- Pomiary DW-508, DW-509, DW-510, DW-514, DW-515, DW-517 (sesja Moonlight, pad, odtwarzacz, stan po pozycji, hak LL na pulpicie, prawdziwy TRX `Category=Desktop`) -- `not-applicable`, powód `live checks off`.

**Manual checks (if no CLI):**
- Tabela D3 w planie i `deferred-work.md` po commicie: każdy wiersz ma ten sam wynik w obu miejscach (polecenie 8 pokazuje statusy i Update).

## Auto Run Result

Status: ready-for-dev

Etap planu (bmad-build-auto, route `full`, „Halt after planning”), 2026-12-22, ran on ALDER (`ALDER`, płyta `B760 Pro RS/D4`), baza `fba6994f84a2efbf76b75cea75d962ab77a2ffc2` (`merge-base --is-ancestor` exit 0, drzewo czyste). Zmiany w repo: tylko ten plan. Testów nie uruchamiano (etap planu nie zmienia kodu); bramkę uruchamia etap dev.

Decyzje planu (auto): D2 (po poprawce komentarzy zostaje 5 trafień `live_checks` w danych self-testu R3, bo limit briefu wyklucza zmianę kodu), D3 (DW-435 zamknięty z dowodem z drzewa, odstępstwo od listy (a); DW-432 zamknięty decyzją „duplikat przyjęty”), D4 (pole `owner` bez zmiany, nowy właściciel w retro), D6 (bramka 6.19-20 miała 1829,4 s: oczekiwany przyrost ok. 10 min ponad bazę 1200 s, Open dla Epic Leada).
