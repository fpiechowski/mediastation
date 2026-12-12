---
title: 'Zamknięcie epiki: mapa bez luk tej epiki, nowe testy w bramce i w ci.yml'
type: chore
ticket: '8'
created: '2026-12-12'
status: built
baseline_revision: 'b5706a1dd9945a2fc2b080d54b4cebda217d38cd'
route: full
route_source: pinned
risk: low
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/tools/coverage-map.schema.md'
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** Epika `epic-luki-mapy` ma 7 scalonych ticketów (5.1-5.7). Nikt jeszcze nie udowodnił warunku „Done when” epiki na jednym biegu bramki: `gap=0` w mapie, każdy nowy test epiki wykonany i zaliczony w inwentarzu bramki (a więc w `ci.yml`), test mapy zielony, wpisy DW epiki zamknięte i czas bramki porównany z 1357 s.

**Approach:** Bez nowego kodu i bez nowego harnessu. Jeden bieg `tools/run-gates.ps1 -Ref 5.8` na tej gałęzi, potem polecenia tylko do odczytu na jego inwentarzu i na mapie. Każdy wynik idzie do planu z poleceniem, kodem wyjścia i commitem. Plik zmienia się tylko wtedy, gdy sprawdzenie znajdzie brak (macierz niżej).

## Boundaries & Constraints

**Always:**
- Maszyna: ALDER (sprawdzone w etapie planu: `ALDER`, płyta `B760 Pro RS/D4`). Etap dev sprawdza ją ponownie poleceniem z `AGENTS.md` („Current machine”) i zapisuje wynik.
- Live checks off: żaden `tools/check-*` żywy, żadna aplikacja, żaden Edge z oknem, nic na koncie Netflix. Testy .NET tylko z `--filter "Category!=Desktop"` (w bramce ten filtr jest w kroku `dotnet-test`).
- Bramka biegnie w tle, z limitem czasu 45 min lub więcej, z `Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue` w tym samym poleceniu przed startem. Sesja czeka na jej koniec w tej samej turze (ostatnia linia `GATE PASS` albo `GATE FAIL`).
- Pełne wyjście każdego biegu testów idzie do pliku logu z reguły briefu etapu dev; ścieżka i nazwa każdego czerwonego testu idą do planu.
- Nowy wpis w `deferred-work.md` dostaje znacznik `DW-NEW-5.8-<k>`, nigdy prawdziwy numer.

**Never:**
- Żadnej zmiany w `src/`, w testach, w checkach, w `tools/run-gates.ps1` ani w `.github/workflows/ci.yml` (Boundaries epiki: bez zmiany checków i harnessu, bez żywego biegu).
- Żadnej zmiany w architekturze. Potrzebne zdanie AD idzie do `Open` w handoffie.
- Nic dla DW-410. Żadnej pracy nad DW-479, DW-480, DW-481, DW-482 (właściciel `backlog`, severity `low`; to nie są odroczenia tej epiki do sprzątania, patrz Design Notes).
- Żadnej cichej zmiany pozycji mapy z innym właścicielem.
- Żadnego skracania bramki (decyzja epiki z 2026-12-11: poza Boundaries).

## I/O & Edge-Case Matrix

| Scenariusz | Wejście / stan | Oczekiwany wynik | Obsługa błędu |
|---|---|---|---|
| Szczęśliwa ścieżka | bramka na tej gałęzi | `GATE PASS`; `MAP covered=33 live-only=252 gap=0`; `MAPTEST PASS`; skrypt testów epiki `EPICTESTS total=46 failed=0` | brak |
| Nowa luka innego właściciela | linia `MAP ... gap=<n>` z `n>0`, pozycja z `owner` innym niż `epic-luki-mapy`, dodana po 2026-12-11 | plan zapisuje id, właściciela i commit, który ją dodał (`git log -S`), jako wynik; mapa bez zmian | brak; ticket idzie dalej |
| Luka tej epiki | pozycja `gap` z `owner: epic-luki-mapy` | bez cichej zmiany | HALT `blocked`: „luka epiki po scaleniu 5.1-5.7: <id>” (zamknięcie luki to nowy test albo decyzja `live-only`, nie praca ticketu zamykającego) |
| Test epiki poza inwentarzem | linia `EPICTEST FAIL ... not in inventory` | sprawdzić w kodzie, czy test ma inną nazwę; prawdziwa nazwa idzie do planu i do listy skryptu | test usunięty albo bez discovery: HALT `blocked` z nazwą |
| Czerwony test w bramce | `GATE FAIL`, `FAIL` w `dotnet.jsonl` / `cases.jsonl` | nazwa testu i krok idą do planu | flake pod obciążeniem ze znanym wpisem DW: jeden powtórny bieg bramki, oba wyniki w planie; inny czerwony test: HALT `blocked` z nazwą testu |
| Czas bramki ponad regułę | suma kroków > 1477 s (1357 s + 120 s) | wartość, kroki z największym przyrostem i porównanie idą do planu | nie błąd; handoff ma punkt `Open` do decyzji Epic Leada (AD-20, „Czas bramki”) |

</intent-contract>

## Code Map

- `tools/coverage-map.json` -- 285 pozycji. Na `master` `dd45020c` (początek epiki): 15 luk, wszystkie z `owner: epic-luki-mapy`. Teraz (`b5706a1d`): `covered=33 live-only=252 gap=0`, żadna pozycja nie ma `owner`. Epika zmieniła tylko te 15 pozycji, każdą z `gap` na `covered`, każdy `reason` cytuje AD-18; żadna pozycja nie przeszła na `live-only`, żadna nie przybyła ani nie zniknęła. Zmienia się tylko w scenariuszach macierzy.
- `tools/coverage-map.schema.md` -- schemat mapy i inwentarza (linie 47-69): `dotnet.jsonl` ma rekord `{runner,test,result,rows}`; `cases.jsonl` ma `{runner,check,edition,case,result}`; `selftest` i `check` zaliczone, gdy rekordy są `PASS` w edycjach `5.1` i `7`.
- `tools/test-coverage-map.ps1` -- test mapy. Linia 1005 drukuje `MAP covered=.. live-only=.. gap=..`, potem `MAPTEST PASS|FAIL`. Luka nie jest błędem tego testu, więc `gap=0` sprawdza się z samej linii. Bez `-InventoryDir` kończy się kodem 1 (każda nazwa `covered` bez inwentarza).
- `tools/run-gates.ps1` -- bramka. `-Ref 5.8` daje folder logów `%TEMP%\mediastation-briefs\5.8-gate\` (linia 1383), inwentarz w `<LogDir>\inventory\`. Kroki (linie 17-38): `dotnet-test` (`Category!=Desktop`, TRX), `dotnet-list-desktop`, `npm-ci`, `npm-contracts`, `npm-build-shell`, `npm-typecheck`, `npm-test`, `npm-test-edge`, `selftests`, 7 czystych checków x 2 edycje, `coverage-map`. Raport tylko na konsolę: `PASS|FAIL <step> <s> s` po każdym kroku (`Write-StepVerdict`, linie 811-815), potem `DOTNET ...`, `RUNNER ...`, `CHECKS ...`, `EDGE ...`, `MAP ...`, `DOTNET-SDK ...`, `GATE PASS|FAIL`. Nie ma linii sumy czasu: suma to suma sekund kroków. Mutex `Local\MediaStation.Gate`.
- `.github/workflows/ci.yml` -- jeden job `gate` na `windows-latest`; ostatni krok to `./tools/run-gates.ps1 -Ref ci` (linie 56-59). Brak drugiego runnera.
- `tests/MediaStation.Core.Tests/CiWorkflowTests.cs` -- blokuje kształt `ci.yml` (wywołanie bramki dokładnie `./tools/run-gates.ps1 -Ref ci`, ostatni krok). Jego testy w `dotnet.jsonl` z `PASS` to dowód, że `ci.yml` biegnie przez bramkę.
- Discovery nowych testów (nic do rejestracji): testy .NET w `tests/MediaStation.Core.Tests` i `tests/MediaStation.App.Tests` (oba w `MediaStation.slnx`, żaden nowy test epiki nie ma `Category=Desktop`); self-testy z `tools/run-all-check-selftests.ps1` (każdy `tools/check-*.ps1` z `[switch]$SelfTest`, linia 66); `check-checks-module` jest w `$pureCheckTable` bramki.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-434 (linia 4592), DW-463 (4939), DW-466 (4972), DW-470 (5011): `status: done 2026-12-11`; DW-455 (4928): `status: closed`. Wszystkie `owner: epic-luki-mapy`. `done` i `closed` to oba stany zamknięte w tym pliku (263 i 21 wpisów).
- Plany 5.1-5.7 (folder `tickets/` epiki) -- źródło listy nowych testów (Design Notes). Pole `deferred` niepuste ma tylko plan 5.5: DW-480, DW-481, DW-482, wszystkie `low`, `owner: backlog`.

## Tasks & Acceptance

**Execution:**
Każdy wynik polecenia idzie do tego planu (`<plan>` = ten plik, sekcja Implementation Notes): polecenie, kod wyjścia, commit, kluczowe linie wyjścia.
- [x] `<plan>` -- sprawdzić maszynę (`AGENTS.md`, „Current machine”) i `git rev-parse HEAD`; zapisać -- dowód „ran on” i commit, na którym biegną polecenia.
- [x] `%TEMP%\mediastation-briefs\5.8b-gate\` -- uruchomić bramkę (Verification, polecenie 1) w tle, limit 45 min lub więcej, czekać do `GATE PASS`/`GATE FAIL` w tej samej turze; skopiować `<LogDir>\dotnet-test.log` do pliku logu testów z reguły briefu dev -- jeden bieg daje dowody (1), (2), (3) ticketu i czas.
- [x] `<plan>` -- uruchomić test mapy osobno na inwentarzu tego biegu (polecenie 2) i sprawdzenie zmian mapy od `dd45020c` (polecenie 3) -- verify (1) i Done when 1 i 3 epiki.
- [x] `%TEMP%\mediastation-briefs\5.8-epic-tests.ps1` -- zapisać skrypt z Design Notes (plik poza repo) i uruchomić go na inwentarzu (polecenie 4) -- verify (2): 46 nazw z `PASS`, bez `SKIP`.
- [x] `<plan>` -- sprawdzić `ci.yml` i `CiWorkflowTests` (polecenie 5) oraz statusy DW (polecenie 6) -- Done when 2 epiki i punkt (e) ticketu.
- [x] `<plan>` -- zapisać czas bramki: suma sekund kroków, czas ścienny, każdy krok z sekundami, porównanie z 1357 s (`597990ad`, z ustawioną `__COMPAT_LAYER`) i z 1211 s (5.7, `c631f657`); przy sumie > 1477 s zapisać kroki z największym przyrostem i dać punkt do `Open` handoffu dla Epic Leada -- reguła 2 min z Notes epiki.
- [x] `tools/coverage-map.json`, `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- zmienić tylko w scenariuszach macierzy (nowa luka innego właściciela: bez zmiany mapy, tylko zapis; nowe odroczenie `medium`/`high`: wpis `DW-NEW-5.8-<k>`); bez takiego scenariusza zapisać w planie „bez zmian” -- ticket nie zmienia plików po cichu.

**Acceptance Criteria:**
- Given bieg bramki `-Ref 5.8` na tej gałęzi, when test mapy biegnie na jego inwentarzu, then wyjście ma linię `MAP covered=33 live-only=252 gap=0` i `MAPTEST PASS`, a kod wyjścia to 0.
- Given mapa z `dd45020c` i mapa z `HEAD`, when polecenie 3 je porównuje, then wypisuje dokładnie 15 zmian `gap -> covered` z `AD-18` w `reason`, zero pozycji dodanych, usuniętych albo zmienionych na `live-only`.
- Given inwentarz tego biegu, when skrypt testów epiki go czyta, then każda z 46 nazw ma linię `EPICTEST PASS`, ostatnia linia to `EPICTESTS total=46 failed=0`, a kod wyjścia to 0.
- Given raport bramki, when bieg się kończy, then ostatnia linia to `GATE PASS`, linia `DOTNET` ma `failed=0 skipped=0`, a każda linia `RUNNER` ma `failed=0` i `skipped=0` (poza `check` ze `skipped` równym liczbie z `NODESKTOP excluded=<n>`).
- Given `deferred-work.md`, when polecenie 6 czyta DW-434, DW-455, DW-463, DW-466 i DW-470, then każdy ma `status: done ...` albo `status: closed`.
- Given plan po etapie dev, when czytelnik szuka czasu bramki, then plan podaje sumę kroków w sekundach, czas ścienny, różnicę wobec 1357 s i wobec 1211 s oraz werdykt reguły 2 min.

## Implementation Notes

Etap dev, 2026-12-12, ran on ALDER (`ALDER`, płyta `B760 Pro RS/D4`, `git rev-parse HEAD` = `95ac5f8f380d3b952df2ce9ce5cb85cef5f9cf84`; baza `b5706a1d` jest przodkiem HEAD, `merge-base --is-ancestor` exit 0). Zmiana plików poza planem: brak (ticket nie zmienia kodu).

**Polecenie 1 (bramka)**, `Remove-Item Env:\__COMPAT_LAYER` przed startem, commit `95ac5f8f`: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 5.8` -> `exit=1`, ostatnia linia `GATE FAIL`, czas ścienny 1196 s, suma sekund kroków 1192,9 s. Konsola: `%TEMP%\mediastation-briefs\5.8-gate-console.log`; logi kroków: `%TEMP%\mediastation-briefs\5.8-gate\`; log testów .NET (bieg 1): `%TEMP%\mediastation-briefs\5.8-dev-test-1.log` (kopia `dotnet-test.log`).

Raport bramki:
- `DOTNET passed=6406 failed=0 skipped=0 desktopExcluded=110`
- `RUNNER dotnet passed=3803 failed=0 skipped=0`; `vitest passed=2476 failed=0 skipped=0`; `vitest-edge passed=111 failed=0 skipped=0`; `node passed=131 failed=0 skipped=0`; `selftest passed=5138 failed=0 skipped=0`; `check passed=1446 failed=0 skipped=16`
- `CHECKS runs=14 failed=1 desktopExcluded=16 deferred=0`
- `MAP covered=33 live-only=252 gap=0`
- `GATE FAIL`

Czerwony krok (jedyny): **`check-run-entries [7]`** (8,8 s). Wszystkie przypadki `CASE` przed końcem biegu zielone (ostatni `osk-steps/wiring: the step reasons of Stop-CouldNotRun`), potem wyjątek w `tools/check-run-entries.ps1:970` na `Start-Process -FilePath $Shell ...`: „This command cannot be run due to the error: A device attached to the system is not functioning.” Ten sam check w edycji `5.1` przeszedł (17,6 s). Czerwonych testów .NET, vitest, selftest: brak. W `_bmad-output/` nie ma wpisu DW z tym błędem ani z flake tego checka.

Decyzja (auto): macierz planu („Czerwony test w bramce”) dopuszcza jeden powtórny bieg tylko przy flake ze znanym wpisem DW; inny czerwony krok = HALT `blocked` z nazwą. Wpisu nie ma, więc HALT `blocked`: `check-run-entries [7]` czerwony w bramce 5.8 (`Start-Process` w `tools/check-run-entries.ps1:970`: „A device attached to the system is not functioning”). Brief: warunek `blocked` rozstrzyga Ticket Lead, więc bez drugiego biegu i bez obejścia.

Kroki 2-6 planu (test mapy osobno, porównanie mapy z `dd45020c`, skrypt 46 testów epiki, `ci.yml`, statusy DW) nie biegły: bramka nie jest zielona, więc dowód nie jest kompletny. Skrypt `%TEMP%\mediastation-briefs\5.8-epic-tests.ps1` zapisany, nieuruchomiony. Bez zmian w `tools/coverage-map.json` i `deferred-work.md`. Nowych wpisów `DW-NEW-5.8-<k>`: 0.

Czasy kroków (s), do porównania z 1357 s i 1211 s (po usunięciu `__COMPAT_LAYER`; bieg niepełny, bo nie przeszedł): dotnet-test 135,2; dotnet-list-desktop 1,5; npm-ci 2,4; npm-contracts 3,6; npm-build-shell 3,7; npm-typecheck 3,0; npm-test 16,8; npm-test-edge 128,2; selftests 483,5; check-checks-module 59,7 + 53,4; check-run-entries 17,6 + 8,8 (FAIL); check-dpad-verdict 5,8 + 5,1; check-watch-keys-prompt 114,5 + 110,5; check-dpad-title-steps 5,8 + 5,8; check-dpad-login-step 6,9 + 6,8; check-log-append 5,0 + 3,3; coverage-map 6,0. Suma 1192,9 s: o 164,1 s mniej niż 1357 s i o 18,1 s mniej niż 1211 s. Reguła 2 min (próg 1477 s) nie jest przekroczona, ale suma nie jest wiążąca, bo `check-run-entries [7]` padł po 8,8 s zamiast ~17 s.

**Próba 2 (Dev 5.8 #2), 2026-12-12, ran on ALDER** (`ALDER`, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`; zapis w `%TEMP%\mediastation-briefs\5.8b-machine.txt` ma w pierwszej linii pustą nazwę, bo zmienna `COMPUTERNAME` rozwinęła się za wcześnie; maszynę sprawdzono ponownie osobnym poleceniem: `ALDER`). Baza `b5706a1d` jest przodkiem HEAD (`merge-base --is-ancestor` exit 0). Commit, na którym biegły polecenia: `bad9a29a89bfccc40fec8f815602a84f64052105`. Powód próby: decyzja Ticket Leada (2026-12-12 (auto)): `check-run-entries [7]` z próby 1 to błąd środowiska przy starcie procesu potomnego; jeden powtórny bieg bez zmiany kodu, nowy `-Ref 5.8b`. Status planu ustawiony z `blocked` na `in-progress` przez `uv run tools/tickets-sync.py --project-root . mark 5.8 in-progress`.

**Polecenie 1 (bramka, bieg 2)**, `Remove-Item Env:\__COMPAT_LAYER` przed startem, commit `bad9a29a`: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 5.8b` -> `exit=0`, ostatnia linia `GATE PASS`, czas ścienny 1208 s, suma sekund kroków 1204,7 s. Konsola: `%TEMP%\mediastation-briefs\5.8b-gate-console.log`; logi kroków: `%TEMP%\mediastation-briefs\5.8b-gate\`; log testów .NET (bieg 1 próby 2): `%TEMP%\mediastation-briefs\5.8-dev-2-test-1.log` (kopia `dotnet-test.log`). Czerwonych testów: brak.

Raport bramki 5.8b:
- `DOTNET passed=6406 failed=0 skipped=0 desktopExcluded=110`
- `RUNNER dotnet passed=3803 failed=0 skipped=0`; `vitest passed=2476 failed=0 skipped=0`; `vitest-edge passed=111 failed=0 skipped=0`; `node passed=131 failed=0 skipped=0`; `selftest passed=5138 failed=0 skipped=0`; `check passed=1454 failed=0 skipped=16`
- `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`
- `MAP covered=33 live-only=252 gap=0`
- `GATE PASS`

`check-run-entries [7]`: tym razem `PASS` w 16,3 s (bieg 5.8: `FAIL` po 8,8 s, `Start-Process` w `tools/check-run-entries.ps1:970`, „A device attached to the system is not functioning”). Checku nie zmieniono. Wpis `DW-NEW-5.8-1` (severity `low`, owner `backlog`) opisuje oba biegi i oba logi.

**Polecenie 2** (`pwsh -NoProfile -File tools/test-coverage-map.ps1 -InventoryDir "$G\inventory"`, `$G` = `5.8b-gate`), commit `bad9a29a`: `exit=0`; `MAP covered=33 live-only=252 gap=0`, `MAPTEST PASS`.

**Polecenie 3** (porównanie mapy z `dd45020c`), commit `bad9a29a`: dokładnie 15 linii `CHANGED <id>: gap -> covered AD18=True` (`check-browserhost-cdp-reset#4`, `check-browserhost-reconnect#4`, `check-browserhost-restart#P3`, `#P7`, `check-browserhost-errors#A`, `check-browserhost-action#2`, `check-browserhost-reload#3`, `check-install#2`, `#3`, `#6`, `check-hotfix-driver#2`, `check-update#2`, `check-supervise#2`, `#6`, `check-moonlight-host#M3`); zero `ADDED`, `REMOVED`, `-> live-only`.

**Polecenie 4** (`pwsh -NoProfile -File %TEMP%\mediastation-briefs\5.8-epic-tests.ps1 -Inv "$G\inventory"`), commit `bad9a29a`: `exit=0`; 46 linii `EPICTEST PASS`, `EPICTESTS total=46 failed=0`. (Skrypt ma parametr `-Inv`; domyślna wartość wskazuje folder `5.8-gate` z próby 1, więc podano `5.8b-gate`.)

**Polecenie 5**, commit `bad9a29a`: `.github/workflows/ci.yml` ma jedno wywołanie `./tools/run-gates.ps1 -Ref ci`; wszystkie 12 testów `CiWorkflowTests` w `dotnet.jsonl` ma `PASS`.

**Polecenie 6**, commit `bad9a29a`: DW-434 `status: done 2026-12-11`; DW-455 `status: closed`; DW-463, DW-466, DW-470 `status: done 2026-12-11`.

**Czas bramki** (bieg 5.8b, po usunięciu `__COMPAT_LAYER`): suma kroków **1204,7 s**, czas ścienny **1208 s**. Wobec 1357 s (`597990ad`, z ustawioną `__COMPAT_LAYER`, więc nie jak do jak): −152,3 s. Wobec 1211 s (5.7, `c631f657`): −6,3 s. Próg reguły 2 min to 1477 s: nie przekroczony, nic do `Open` dla Epic Leada. Kroki (s): dotnet-test 134,8; dotnet-list-desktop 1,4; npm-ci 2,7; npm-contracts 3,5; npm-build-shell 3,5; npm-typecheck 3,0; npm-test 17,3; npm-test-edge 135,7; selftests 478,8; check-checks-module 59,9 + 53,0; check-run-entries 17,4 + 16,3; check-dpad-verdict 5,7 + 5,6; check-watch-keys-prompt 114,6 + 110,9; check-dpad-title-steps 5,9 + 5,9; check-dpad-login-step 6,9 + 6,8; check-log-append 5,0 + 3,3; coverage-map 6,8.

**Zmiany plików:** `tools/coverage-map.json`: bez zmian (żaden scenariusz macierzy nie zaszedł). `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: jeden nowy wpis `DW-NEW-5.8-1` (low, owner backlog; flake z próby 1). Nowych odroczeń `medium`/`high`: 0, więc `deferred: []` w planie zostaje.

## Plan Change Log

## Review Triage Log

### 2026-12-12 — Review pass
- verdicts: 27 findings — high 0, medium 0, low 22, false 5, maybe-false 0 (1 low patched, 21 low rejected)
- findings:
  - `[low]` `[patch]` Blind-Hunter/Edge: no blank line before `## Plan Change Log` after the new Implementation Notes — real, heading directly after a paragraph; fix applied: blank line inserted (patched).
  - `[false]` `[reject]` Blind-Hunter 6: "bez zmiany" claimed on two different commits (`95ac5f8f`, `bad9a29a`) — `git diff --stat 95ac5f8f bad9a29a` lists one file only, this plan; no code, tool or test changed between the two gate runs.
  - `[false]` `[reject]` Blind-Hunter 7: `severity: low (...)` free text breaks the DW format — `deferred-work.md` already has `severity: low (...)` entries (DW-479 and others), so the format is accepted.
  - `[false]` `[reject]` Edge 5 / Blind-Hunter 3: the retry broke the matrix rule and the change log is empty — the retry was ordered by the Ticket Lead in the brief (auto decision); the decision is recorded in Implementation Notes and in `DW-NEW-5.8-1`; a fix is an edit of the plan, which this step does not do.
  - `[false]` `[reject]` Intent-alignment: ordering, evidence describes a tree without the diff's own changes — the diff after `bad9a29a` adds only plan text and one DW entry; no code or test changed, so the gate evidence holds.
  - `[false]` `[reject]` Verification-gap 4 / Edge 3 / Blind-Hunter 4: `deferred: []` and DW-NEW-5.8-1 disagree — the skill says a `low` finding needs no `deferred` item; the entry was ordered by the Ticket Lead; the plan states `deferred: []` stays.
  - `[low]` `[reject]` Blind-Hunter 1 / Edge 1 / Edge 2 / Verification-gap 1 and 2: Auto Run Result still describes attempt 1 and says the tasks stay open — stale only until Finalize; Finalize (below) replaces the block, attempt 1 stays under its own heading.
  - `[low]` `[reject]` Blind-Hunter 2 / Edge 6 / Verification-gap 3: Verification commands 1, 2, 4, 5, 6 and the script default `-Inv` still name `5.8`/`5.8-gate` — the fix is an edit of this build's plan commands; Implementation Notes of attempt 2 record the exact `5.8b` commands and paths; the script lives outside the repo.
  - `[low]` `[reject]` Blind-Hunter 5: flake cause unproven, severity weakly supported — the entry says it is a Ticket Lead decision and gives a possible fix; one failure and one pass cannot settle the cause; a rule of "unproven" is not a defect of this change.
  - `[low]` `[reject]` Blind-Hunter 8: 1357 s baseline is not like for like — the plan says so beside the number and gives the 1211 s comparison too; no harm named.
  - `[low]` `[reject]` Blind-Hunter 9: proof lives in `%TEMP%` and in a script outside the repo — by design (brief and plan: no new harness, no change of the gate); a persisted list would be a change of the gate.
  - `[low]` `[reject]` Edge 7: no duplicate-name guard in the 46-name script — the script is a one-time read-only check outside the repo; the 46 names were checked by hand; a guard adds code for no named harm.
  - `[low]` `[reject]` Edge 4 / Edge 8 (type `chore` and ticket `'8'` vs `story` and `5.8`): the front matter comes from the plan stage and the template; a fix edits the plan outside the finding's harm.
  - `[low]` `[reject]` Edge 9 (acceptance 1 says `-Ref 5.8`, passing run is `5.8b`): Implementation Notes name `5.8b` as the evidence and `5.8` as the red run.
  - `[low]` `[reject]` Intent-alignment: reading B (a repo-persisted proof) — the epic Boundaries and the plan Intent say no new harness and no change of the gate; one reading, no harm.
  - `[low]` `[reject]` Intent-alignment: the `ci.yml` claim rests on the shape of the file and `CiWorkflowTests` — the plan says a GitHub Actions run is not part of this ticket; the gate in CI is the same script.
  - `[low]` `[reject]` Intent-alignment: gate `dotnet-test` step stands for the `dotnet test --filter "Category!=Desktop"` run — same command and filter; decision (auto) of the plan stage.
  - `[low]` `[reject]` Intent-alignment: the total of the gate time is computed from step lines, the gate prints none — the plan says so; no harm.
  - `[low]` `[reject]` Intent-alignment: reading C of the cleanup role (sweep DW-479..482) — DW-479..482 are `low`, `owner: backlog`; the Design Notes decide so (2026-12-12 (auto)).
  - `[low]` `[reject]` Intent-alignment: the sweep is empty and the diff adds a new low deferral — consistent with the ticket text ("sprząta tylko to, co plany odroczyły"); the entry records the flake and was ordered by the brief.
  - `[low]` `[reject]` Verification-gap: other findings 4 and 5 (one-off cause, `deferred: []` consistency) — same claim as the rows above; carried.
  - `[low]` `[reject]` Edge 5 second half: the matrix allows the rerun only with a known DW — covered by the row above (Ticket Lead override).
  - `[low]` `[reject]` Blind-Hunter 4 second part: the `low` DW is outside the "medium/high" scope of the Tasks item — the brief orders the entry; the Tasks item sets only a floor for `deferred`, not a ceiling for entries.
  - `[low]` `[reject]` Intent-alignment: ordering of the evidence commit (`bad9a29a`) vs the plan changes — see the `false` row above.
  - `[low]` `[reject]` Intent-alignment: 46-name list lives in the plan's Design Notes only — same as the `%TEMP%` row.
  - `[low]` `[reject]` Verification-gap: the embedded script is untested in repo — plan commands are its test; read-only script with a dry run at plan stage.
  - `[low]` `[reject]` Blind-Hunter 9 second part: the script hard-codes two editions — the gate runs `5.1` and `7`; documented in the plan's schema reference.
## Design Notes

Decyzje planu (2026-12-12 (auto), Plan 5.8, ALDER):
- Odroczenia epiki do sprzątania: tylko plan 5.5 ma niepuste `deferred` (DW-480, DW-481, DW-482). Wszystkie mają `severity: low` i `owner: backlog`, więc nie należą do tej epiki; ticket ich nie zmienia. DW-479 (plan 5.2) też ma `owner: backlog`. Plany 5.1, 5.3, 5.4, 5.6 i 5.7 mają `deferred: []`.
- Polecenie `dotnet test --filter "Category!=Desktop"` z verify (3) to krok `dotnet-test` bramki (to samo polecenie, ten sam filtr). Ticket nie zmienia kodu, więc nie ma drugiego biegu; log kroku idzie do pliku logu testów.
- Liczba 1357 s to suma kroków z ustawioną `__COMPAT_LAYER`; ten bieg idzie bez niej (brief). Plan zapisuje tę różnicę obok porównania.
- „Pozycje ticketu w mapie”: żadna pozycja mapy nie ma właściciela `5.8` ani `epic-luki-mapy`, bo 5.1-5.6 zamknęły 15 luk. Mapa zmienia się w tym tickecie tylko według macierzy.

Skrypt testów epiki (`%TEMP%\mediastation-briefs\5.8-epic-tests.ps1`, poza repo). Lista to nowe testy z planów 5.1-5.7, sprawdzone w kodzie na `b5706a1d`. `DataRootResolutionTests.An_invalid_file_...` i `MoonlightHostTests.AdvanceUntil_fails_...` nie są nowe (były przed epiką), więc ich nie ma.

```powershell
param([string]$Inv = "$env:TEMP\mediastation-briefs\5.8-gate\inventory")
$c = 'MediaStation.Core.Tests.'
$dotnet = @(
  # 5.2 (TestWaitTests, NativeAppHostTests)
  "${c}TestWaitTests.The_hang_guard_of_a_wait_for_real_work_is_not_shorter_than_30_seconds"
  "${c}TestWaitTests.UntilAsync_fails_with_the_name_of_the_condition_when_the_wall_clock_passes_the_guard"
  "${c}TestWaitTests.Until_fails_with_the_name_of_the_condition_when_the_wall_clock_passes_the_guard"
  "${c}TestWaitTests.UntilAsync_returns_at_once_when_the_condition_holds_whatever_the_wall_clock_says"
  "${c}TestWaitTests.AdvanceUntilAsync_fails_after_its_fake_time_limit_and_moves_the_clock_by_exactly_the_limit"
  "${c}TestWaitTests.AdvanceUntil_fails_after_its_fake_time_limit_and_moves_the_clock_by_exactly_the_limit"
  "${c}TestWaitTests.AdvanceUntilLimit_stops_the_clock_before_its_limit_and_fails_on_the_wall_clock_when_the_condition_never_holds"
  "${c}TestWaitTests.AdvanceUntil_moves_the_whole_span_on_a_slow_machine"
  "${c}NativeAppHostTests.AdvanceUntil_fails_with_an_assertion_after_its_fake_time_limit"
  "${c}NativeAppHostTests.WaitPosted_fails_when_the_wall_clock_of_the_rig_passes_its_limit"
  # 5.1
  "${c}BrowserHostTests.A_tcp_reset_of_the_real_cdp_socket_is_reported_as_cdp_closed_and_the_host_reconnects_to_the_same_target"
  "${c}BrowserHostTests.An_action_evaluate_goes_over_the_real_websocket_to_the_loopback_server_and_its_handled_reply_comes_back"
  "${c}BrowserHostTests.A_port_that_listens_without_the_target_gives_cdp_lost_and_no_cdp_reconnected"
  "${c}LoopbackCdpServerTests.A_reset_of_a_loopback_connection_leaves_no_row_of_it_in_the_tcp_table"
  "${c}LoopbackCdpServerTests.A_graceful_close_of_a_loopback_connection_leaves_a_row_of_it_in_the_tcp_table"
  # 5.3
  "${c}BrowserHostTests.J4_close_after_a_failed_restart_on_a_rejected_version_drops_prepare_close_with_reason_version_as_info"
  "${c}BrowserHostTests.Document_reload_without_hello_then_j4_restart_drops_prepare_close_with_no_channel_as_info"
  # 5.4
  "${c}BrowserHostTests.The_exit_watcher_reports_a_killed_real_child_and_j4_restarts_the_tile_with_prepare_close_dropped_no_session"
  "${c}BrowserProcessLauncherTests.The_launched_child_does_not_inherit_the_compat_layer_of_the_host_process"
  # 5.5
  "${c}InstallScriptTests.A_good_install_with_DataRoot_makes_the_version_folder_install_json_and_the_data_folders_only_in_the_data_root"
  "${c}InstallScriptTests.A_second_install_of_the_same_version_is_already_installed_and_keeps_the_exe"
  "${c}InstallScriptTests.An_install_without_DataRoot_writes_install_json_without_dataRoot_and_the_folders_in_the_default_data_root"
  "${c}InstallScriptTests.An_install_over_an_installed_version_repairs_a_bad_install_json"
  # 5.6
  'MediaStation.App.Tests.SupervisorKillTests.Killing_the_supervisor_leaves_its_child_running_and_starts_nothing_new'
  "${c}MoonlightHostTests.A_missing_client_file_logs_moonlightHostEnabled_with_clientExe_null_and_fails_the_start_with_that_path"
)
$cases = @(
  # 5.2 (DW-470), pure check
  'other-origin-rule-accepts-an-error-reply-and-no-record-of-the-origin','other-origin-rule-refuses-a-held-request',
  'other-origin-rule-refuses-a-continued-request','other-origin-rule-refuses-an-empty-error-text',
  'other-origin-rule-refuses-no-answer','other-origin-rule-refuses-a-cdp-error',
  # 5.7, pure check
  'browserhost-action-could-not-run','browserhost-reload-could-not-run','step-wiring','step-wiring-rule','audio-tiles-wiring','audio-tiles-wiring-rule'
) | ForEach-Object { ,@('check','check-checks-module',$_) }
$cases += @(
  'steps: step 4 fails on a wrong ProductVersion','steps: step 4 fails on a FileVersion that is not a number',
  'steps: step 4 fails on a FileVersion of another version','steps: no exe after unpacking fails steps 4 and 5',
  'steps: step 5 fails on a --version timeout','steps: step 5 fails on a --version exit code',
  'steps: step 5 fails on a wrong --version output','steps: step 6 fails on a log problem',
  'steps: step 6 reads the log for the pid of --version since the run began'
) | ForEach-Object { ,@('selftest','check-release-package',$_) }   # 5.7, self-test
$d = Get-Content "$Inv\dotnet.jsonl" -Encoding utf8 | ConvertFrom-Json
$k = Get-Content "$Inv\cases.jsonl" -Encoding utf8 | ConvertFrom-Json
$failed = 0
foreach ($t in $dotnet) {
  $r = @($d | Where-Object { $_.test -ceq $t })
  $why = if ($r.Count -eq 0) { 'not in inventory' } elseif (@($r | Where-Object result -ne 'PASS').Count) { 'result ' + (($r | ForEach-Object result) -join ',') } else { '' }
  if ($why) { $failed++; "EPICTEST FAIL dotnet:$t ($why)" } else { "EPICTEST PASS dotnet:$t" }
}
foreach ($x in $cases) {
  $r = @($k | Where-Object { $_.runner -ceq $x[0] -and $_.check -ceq $x[1] -and $_.case -ceq $x[2] })
  $ed = @($r | Where-Object result -eq 'PASS' | ForEach-Object edition | Sort-Object -Unique)
  $why = if ($r.Count -eq 0) { 'not in inventory' } elseif (@($r | Where-Object result -ne 'PASS').Count -or $ed.Count -ne 2) { 'records ' + (($r | ForEach-Object { "$($_.edition)=$($_.result)" }) -join ',') } else { '' }
  if ($why) { $failed++; "EPICTEST FAIL $($x[0]):$($x[1])#$($x[2]) ($why)" } else { "EPICTEST PASS $($x[0]):$($x[1])#$($x[2])" }
}
"EPICTESTS total=$($dotnet.Count + $cases.Count) failed=$failed"
exit ([int]($failed -gt 0))
```

## Verification

Wszystkie polecenia w narzędziu PowerShell (nie Bash: `*>` w Bash to glob, AGENTS.md), z katalogu worktree. `$G = "$env:TEMP\mediastation-briefs\5.8-gate"`.

**Commands:**
1. `Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue; $s = Get-Date; pwsh -NoProfile -File tools/run-gates.ps1 -Ref 5.8 *> "$env:TEMP\mediastation-briefs\5.8-gate-console.log"; "exit=$LASTEXITCODE wall=$([int]((Get-Date) - $s).TotalSeconds) s" | Add-Content "$env:TEMP\mediastation-briefs\5.8-gate-console.log"` -- w tle, limit 45 min lub więcej (zwykle 20-23 min na ALDER); expected: ostatnia linia raportu `GATE PASS`, `exit=0`. Suma czasu: `Select-String "$env:TEMP\mediastation-briefs\5.8-gate-console.log" -Pattern '^(PASS|FAIL) (\S+) ([\d.,]+) s$'`, sekundy (zamień `,` na `.`) dodane razem; plan zapisuje sumę, czas ścienny i każdy krok.
2. `pwsh -NoProfile -File tools/test-coverage-map.ps1 -InventoryDir "$G\inventory"` -- expected: `MAP covered=33 live-only=252 gap=0`, `MAPTEST PASS`, kod 0.
3. `$o = @{}; (git show dd45020c:tools/coverage-map.json | Out-String | ConvertFrom-Json).items | % { $o[$_.id] = $_ }; $n = (Get-Content tools/coverage-map.json -Raw | ConvertFrom-Json).items; $n | % { $p = $o[$_.id]; if (-not $p) { "ADDED $($_.id)" } elseif ($p.status -ne $_.status -or $p.reason -ne $_.reason) { "CHANGED $($_.id): $($p.status) -> $($_.status) AD18=$($_.reason -match 'AD-18')" } }; $ids = @($n | % id); $o.Keys | ? { $ids -notcontains $_ } | % { "REMOVED $_" }` -- expected: 15 linii `CHANGED ...: gap -> covered AD18=True`, żadnej `ADDED`, `REMOVED`, `-> live-only`.
4. `pwsh -NoProfile -File "$env:TEMP\mediastation-briefs\5.8-epic-tests.ps1"` -- expected: 46 linii `EPICTEST PASS`, `EPICTESTS total=46 failed=0`, kod 0.
5. `Select-String .github/workflows/ci.yml -Pattern 'run-gates'; Get-Content "$G\inventory\dotnet.jsonl" | ConvertFrom-Json | ? test -like 'MediaStation.Core.Tests.CiWorkflowTests.*' | % { "$($_.result) $($_.test)" }` -- expected: jedno wywołanie `./tools/run-gates.ps1 -Ref ci`; każdy test `CiWorkflowTests` ma `PASS`.
6. `Select-String _bmad-output/initiative-mediastation-mvp/deferred-work.md -Pattern '^### DW-(434|455|463|466|470):' -Context 0,12 | % { $_.Line.Substring(0,11); $_.Context.PostContext | ? { $_ -match '^status:' } }` -- expected: każdy z 5 wpisów ma `status: done ...` albo `status: closed`.

**Live (not-applicable: live checks off):**
- Żywy bieg 15 checków, których pozycje zamknęła epika (`check-browserhost-*`, `check-install`, `check-hotfix-driver`, `check-update`, `check-supervise`, `check-moonlight-host`) -- `not-applicable`, powód `live checks off`; część żywą tych pozycji (AD-18) sprawdza odbiór użytkownika na UM760.

**Manual checks (if no CLI):**
- Bieg `ci.yml` na GitHub Actions nie jest częścią tego ticketu: sesja nie wypycha gałęzi (to praca Leada przy scaleniu). Dowód „biegnie w `ci.yml`” to polecenie 5: `ci.yml` uruchamia ten sam `tools/run-gates.ps1`, a `CiWorkflowTests` blokuje ten kształt.

## Auto Run Result

Etap dev, próba 2 (bmad-build-auto, route `full`), 2026-12-12, ran on ALDER (płyta `B760 Pro RS/D4`), baza `b5706a1dd9945a2fc2b080d54b4cebda217d38cd`. Status końcowy: `built`.

**Zmiana:** ticket nie zmienia kodu. Bramka `tools/run-gates.ps1 -Ref 5.8b` na `bad9a29a` (bez `__COMPAT_LAYER`) dała `GATE PASS`: czas ścienny 1208 s, suma kroków 1204,7 s (−152,3 s wobec 1357 s, nie jak do jak; −6,3 s wobec 1211 s z 5.7; próg 1477 s nie przekroczony). `MAP covered=33 live-only=252 gap=0`, `MAPTEST PASS`, 15 zmian `gap -> covered` z AD-18 od `dd45020c`, `EPICTESTS total=46 failed=0`, `ci.yml` wywołuje `./tools/run-gates.ps1 -Ref ci`, 12 testów `CiWorkflowTests` z `PASS`, DW-434/455/463/466/470 zamknięte.

**Pliki:** plan (Implementation Notes, Review Triage Log, ten blok); `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: nowy wpis `DW-NEW-5.8-1` (low, owner backlog; jednorazowy błąd `Start-Process` w `tools/check-run-entries.ps1:970` w edycji 7 z próby 1, opis obu biegów i logów). `tools/coverage-map.json`, `src/`, testy, checki, `run-gates.ps1`, `ci.yml`: bez zmian.

**Przegląd (thorough, 4 soczewki, 27 ustaleń):** patche: 1 (low: pusta linia przed `## Plan Change Log`); odroczone: 0; odrzucone: 26 (5 `false`, 21 `low` z powodem w Review Triage Log). Zalecenie przeglądu niezależnego: `false` (patchowano tylko 1 `low`).

**Weryfikacja:** polecenia 1-6 z `## Verification` (z `5.8b` w miejsce `5.8`), każde z kodem wyjścia i commitem w Implementation Notes; log testów .NET: `%TEMP%\mediastation-briefs\5.8-dev-2-test-1.log` (kopia `dotnet-test.log`, `DOTNET passed=6406 failed=0 skipped=0`), czerwonych testów: brak. Pozycje żywe: `not-applicable`, powód `live checks off`. Po patchu (pusta linia w planie) nie biegły ponownie żadne polecenie: patch nie dotyka kodu ani wyników.

**Ryzyka:** `check-run-entries [7]` może znów paść jednorazowo (DW-NEW-5.8-1); to samo wywołanie bramki w CI na `windows-latest` nie było częścią ticketu.

### Etap dev, próba 1 (blocked)
Etap dev (bmad-build-auto, route `full`), 2026-12-12, ran on ALDER (płyta `B760 Pro RS/D4`), baza `b5706a1dd9945a2fc2b080d54b4cebda217d38cd`, bieg na `95ac5f8f`. Status końcowy: `blocked`.

Warunek: bramka `-Ref 5.8` skończyła się `GATE FAIL` (exit 1, 1196 s ścienne, suma kroków 1192,9 s). Jedyny czerwony krok to `check-run-entries [7]`: wyjątek `Start-Process` w `tools/check-run-entries.ps1:970` („A device attached to the system is not functioning”). Nie ma wpisu DW tego błędu, więc macierz planu nie dopuszcza powtórnego biegu; decyzja należy do Ticket Leada. Szczegóły, raport bramki i czasy kroków: Implementation Notes.

Nie zrobione: polecenia 2-6 planu (test mapy osobno, porównanie mapy z `dd45020c`, skrypt 46 testów epiki, `ci.yml`, statusy DW) i zapis końcowego porównania czasu; zadania w `## Tasks & Acceptance` zostają `- [ ]`, poza pierwszym (maszyna i commit). Zadanie z bramką zostaje `- [ ]`: bramka biegła, ale nie przeszła. Zmiany w repo: tylko ten plan.

(Wcześniejszy blok etapu planu, `ready-for-dev`: zastąpiony tym blokiem.)
