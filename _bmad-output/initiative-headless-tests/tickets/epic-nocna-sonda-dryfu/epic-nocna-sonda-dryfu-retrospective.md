---
epic: epic-nocna-sonda-dryfu
date: 2026-12-23
verdict: rejected
criteria: declared
headless: true
---

# Retrospektywa: epic-nocna-sonda-dryfu

Bieg: `bmad-retrospective -H`, maszyna ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`), 2026-12-23. Worktree `endless-bear`, baza `master` `16b60cf0` (worktree przesunięty z `1b431986` przez `tools/ensure-worktree-base.ps1`). Przełącznik `live_run` jest wyłączony (`_bmad/custom/fp-lead-core.toml:28`). Retro czyta pliki, git, plany, metryki i logi bramek w `%TEMP%\mediastation-briefs\`. Retro nie uruchamia aplikacji, Edge, żadnego `tools/check-*`, żadnego testu `Desktop`, żadnej bramki i niczego na koncie Netflix. Werdykt retro to werdykt maszyny, nie odbiór użytkownika.

## Epic summary

**Epika:** `epic-nocna-sonda-dryfu` („Nocna sonda dryfu UI Netflixa”), inicjatywa `initiative-headless-tests`, `covers: [R6, R4, R11]`, `risk: high`. Folder: `_bmad-output/initiative-headless-tests/tickets/epic-nocna-sonda-dryfu/`.

**Tickety** (kolejność `tickets.py status`; wszystkie `status: done`, `state: done`; `pending_tickets` puste; żaden ticket nie stoi na `built`):

| Ref | Ticket | Merge | Bramka scalenia (log, wynik, czas ściany) |
|---|---|---|---|
| 7.1 | Ocena offline sondy (tracer) | `30b76691` | `7.1-merge-gate.log`, PASS, 3388 s (z czekaniem na mutex) |
| 7.2 | Klient `account-read`: lista dozwolonych poleceń CDP (DW-469) | `3cdeb645` | `7.2-merge-gate.log`, PASS, 3780 s |
| 7.3 | Sondy Node: wspólna reguła celu strony (DW-468, część) | `065aa2cf` | `7.3-merge-gate.log`, PASS, 2319 s |
| 7.4 | Plan ekranów sondy i klasyfikacja strony | `e6f25555` | brak osobnego logu scalenia; bramka review `7.4-review-gate.log` PASS |
| 7.5 | Przechwytywanie ekranów na kopii profilu | `f4f3e0d4` | `7.5-merge-gate.log`, PASS, 3124 s |
| 7.6 | Podsumowanie sondy: jeden bieg na noc, `missed`, powiadomienie | `b7a7c88c` | `7.6-merge-gate.log`, PASS, 3332 s |
| 7.7 | Pozycja sondy w skrypcie żywego biegu | `567d4ec3` | `7.7-merge-gate.log`, **FAIL** (DW-531), 1880 s; scalone decyzją (auto), Notes :59 |
| 7.8 | Skrypt rejestrujący zadanie `MediaStation-DriftProbe` | `91a03d9e` | `7.8-merge-gate.log`, PASS, 1920 s |
| 7.9 | Pomiar ekranów (R11) | `6068b740` | `7.9-merge-gate.log`, PASS, 1928 s (suma kroków 1924,8 s) |
| 7.10 | Zamknięcie epiki (tylko dokumenty) | `f42e9e86` | `7.10-merge-gate.log`, **FAIL** (DW-531), 1988 s; scalone decyzją (auto), Notes :71 |

Wszystkie 10 merge'y leżą na `git log --first-parent master` (grep `Ticket: initiative-headless-tests/epic-nocna-sonda-dryfu` daje 10 z 10).

**Zakresy.** Gałęzie ticketów biegły równolegle (bazy planów nie tworzą jednej linii: 7.8 i 7.9 mają wspólną bazę `d7e7a160`). Przypisanie do ticketu: diff każdego merge'a wobec pierwszego rodzica (`git diff M^1 M`). `git_evidence.py` raz na `3cdeb645^1..f42e9e86`: 257 commitów, 42 merge'y, 19 zmierzonych. Zakres zawiera też pracę backlogu (backlog-45..48) i architektury, które biegły w tym samym czasie; widoki zbiorcze biorą tylko pliki z diffów merge'y epiki.

**`tickets.py trace`:** `clean: true`, `refined: true`; brak `uncovered_ids`, `dangling_covers`, `covers_drift`; epika nie deklaruje OKR ani INV (brak `unmapped_okrs`); każdy z 10 planów ma link i brak `missing_ids`. `status` zgłasza `unpinned_after` na `epic-kontrakt-strony-headless`: bramkę `after` zdjął Epic Lead decyzją (auto) z 2026-12-22 (Notes :58).

**Koszt** (`build-metrics.jsonl`, 10 wierszy): 141,62 USD, 1866 min czasu ściany ticketów, 2357 min aktywnych, 24 pp limitu siedmiodniowego. Najdroższe: 7.7 (27,07 USD, 486,6 min, dev 397,7 min), 7.5 (19,59 USD), 7.9 (17,37 USD), 7.8 (17,04 USD). Najdłuższy etap review: 7.3 (318,4 min dla ticketu `risk: low`, 192 linii zmiany w `tools/`). Etap review biegł w 6 ticketach (7.1, 7.3, 7.4, 7.5, 7.7, 7.8), w sumie 717 min.

**Inwentarz dowodów.**

| Dowód | Stan |
|---|---|
| Plik epiki (Done when 1–4, Boundaries, Notes :44–72) | przeczytany w całości |
| `tickets/tickets.toml` (wspólny `verify` :11, 10 wpisów) | przeczytany |
| Pliki historii (10 × 29 linii) | przeczytane przez `find`/`status`; treść wpisów jest w planach |
| Plany (10; 177–338 linii) | 7.1, 7.7, 7.9, 7.10 w całości; 7.2–7.6 i 7.8: frontmatter, Auto Run Result, Independent review, Verification |
| `build-metrics.jsonl` | przeczytany (10 wierszy) |
| Logi bramek `%TEMP%\mediastation-briefs\7.*gate*.log` | 24 pliki; ostatnie linie przeczytane |
| `deferred-work.md` (DW-528..536, 544..548, 553..559, 566, 567; też DW-479, 485, 494) | przeczytane nagłówki, `owner`, `status`; DW-531, 545, 554, 555, 558, 566 w całości |
| Architektura (AD-19 :1075–1077, AD-20 :1191, AD-22 :1349–1363, AD-23 :1380–1420, „Odrzucone” :1602) | przeczytane fragmenty |
| Handoffy ticketów | brak (usunięte; brief) |
| Transkrypty sesji | brak; lekcje procesu z planów, metryk, logów i gita |
| Foldery biegów (`<type>-*/`), `companions:` | brak w folderze epiki |
| Poprzednie retro | `../epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike-retrospective.md` |

## Findings

Dyspozycje: **fix now** (pozycja akcji), **defer** (wpis DW, właściciel), **accept** (zapis; kolejne retro tego nie zgłasza).

### Spec a wykonanie (S)

| # | Ustalenie | Źródło | Dyspozycja |
|---|---|---|---|
| S1 | **Blokujące. Raport sondy nie ma czytelnika, a noc `missed` nie powstaje w prawdziwej ścieżce.** 7.6 zbudował `summary` (`summarize` z `missed` dla nocy bez raportu, `last-alert.txt`, toast; `tools/drift-probe-summary.mjs:12`, `:189-203`). Żaden kod nie woła `summary`: skrypt biegu zna tylko `tonight`, przechwycenie i ocenę (`tools/live-run/probe.ps1:26`); `grep drift-probe-summary` poza testami daje tylko `tonight` i komentarze. AD-23 przyznaje to wprost (ARCH:1407, „żaden kod nie woła jeszcze polecenia `summary` po biegu, więc toast nie powstaje (DW-554, otwarty)”). Drugi czytelnik z AD-23 („Program Lead i Backlog Lead czytają przy starcie i wznowieniu nowe raporty sondy”, ARCH:1407; decyzja Sofii, Notes :54) nie istnieje w skillach: `grep -rniE "live-runs\|probe\|nightly"` w `fp-program-lead` i `fp-backlog-lead` nie daje nic; `fp-lead-core/references/live-run.md:30` opisuje tylko bieg, który Lead uruchamia sam. Skutek po krokach użytkownika 1–6: sonda biegnie co noc i pisze `report.json` w `%LOCALAPPDATA%\MediaStation\live-runs\`, ale `drift` nie daje alarmu, nikt nie zleca ticketu, a noc bez biegu nie pojawia się nigdzie. Done when 3 („noc bez raportu to `missed`”) i 4 („czerwony raport następnego ranka”) oraz Outcome (R6) są spełnione w narzędziu, nie w systemie. Epic Lead dał DW-554 właściciela `backlog (po epice …)` decyzją (auto) z 2026-12-23. | `drift-probe-summary.mjs:12, 189-203`; `probe.ps1:26`; ARCH:1407; Notes :54; DW-554; `live-run.md:30` | fix now: R1; proces: X1 |
| S2 | **Done when 1 i 2 czekają na użytkownika.** Pomiaru nie było; `tools/drift-probe.config.json` ma puste `windowStart`, `windowEnd` i `allowLocked: false` (Notes :62). Kilka nocy bez nadzoru wymaga kroków użytkownika 1–6 (Notes :63–68). Logika jest zbudowana i sprawdzona na fałszywych dzieciach i faktach: `measure.done`, `-AllowLocked`, `could-not-run busy` przy drugim biegu (plan 7.9, Verification; 283 przypadki self-testu), bezczynność, lock, `REFUSED live-run-off` (plan 7.7, R4-P10…P13). | Notes :62–70; plan 7.7; plan 7.9 | accept (`not-applicable`, powód `live run off`; kroki użytkownika U1–U8) |
| S3 | **Done when 3, część pierwsza, spełniona.** `limit` i „konto w użyciu” dają `could-not-run limit`: `classifyPage` (`drift-probe-screens.mjs:201, 220`) → przechwycenie (`drift-probe-capture.mjs:130, 228`) → pozycja (`probe.ps1:23`, lista powodów z `limit`). Wiersz R6-P4 planu 7.7. Komunikat „konto w użyciu” ma tylko fixture syntetyczny (`tools/fixtures/drift-probe-account-in-use.synthetic.html`; ryzyko planu 7.4). | kod; plan 7.4, 7.7 | accept; pierwszy żywy bieg: DW-544 |
| S4 | **Done when 4 spełniony dla pliku raportu, poza bramką.** `-ProbeAssessCases` na fixture'ach repo daje `LIVE-RUN green`, kod 0, a z `nav-home` → `nav-home-renamed` daje `fail drift`, `LIVE-RUN red`, kod 1 (plan 7.7, Verification, wiersze 11–12; review, wiersze 5–6). Bramka tego przełącznika nie uruchamia (ok. 150 s na edycję; DW-555). Słowa kryterium wpisu 7.7 (`LIVE-RUN green`) różnią się od Design Notes (CASE i `SELFTEST PASS`); Epic Lead to rozstrzygnął (Notes :60). Część „powiadomienie” Done when 4 zależy od S1. | plan 7.7; Notes :60; DW-555 | accept (DW-555 zostaje); powiadomienie: R1 |
| S5 | **Zakres sondy mniejszy niż lista ekranów AD-23, z zapisem.** Sonda dochodzi do ekranów tylko adresem (`/browse`, `/browse?jbv=`, `/title/`, `/search`, brama profili); ekran bez adresu wypada z planu (Notes :51). Plan repo: 5 kroków, `dropped` pusty (plan 7.4, Auto Run Result). | Notes :51; plan 7.4 | accept |
| S6 | **Notes epiki miały znaki sterujące.** Linia :58 miała BEL i FF w miejscu `` `a `` i `` `f `` (ślad backticka PowerShell w zapisie Epic Leada). 7.10 to naprawił (plan 7.10, Implementation Notes). | plan 7.10 | accept; proces: X5 |

### Widoki zbiorcze (A)

| # | Ustalenie | Źródło | Dyspozycja |
|---|---|---|---|
| A1 | **Delta architektury.** Nowe narzędzia Node: `drift-probe-assess.mjs` (374 linii), `drift-probe-screens.mjs` (232), `drift-probe-capture.mjs` (547), `drift-probe-summary.mjs` (435), każde z `.d.mts` i `.test.mjs`. Nowe części skryptu biegu: `tools/live-run/probe.ps1` (335), `tools/live-run/measure.ps1` (185). Nowy skrypt `tools/register-drift-probe-task.ps1` (937 linii, 39 funkcji; ok. 400 linii logiki, reszta self-test w tym samym pliku, jak w innych skryptach `tools/`). Kod produktu (`src/`, `web/page`) bez zmian. Kierunek zależności zgodny z AD-21: skrypt biegu woła narzędzia Node jako procesy (`Invoke-LiveRunProcess`), narzędzia nie wołają skryptu. Narzędzia Node używają wspólnego klienta `tools/cdp.mjs` i reguł `tools/netflix-probe-common.mjs` (7.3). | `git diff M^1 M`; `wc -l` | accept |
| A2 | **Rozrost `tools/live-run.ps1`.** 4058 linii przed epiką (`3cdeb645^1`), 5534 na `master` (w tym czasie backlog-45 też go zmienił); epika dodała netto ok. 1144 linie (merge 7.7: +665/−7, merge 7.9: +502/−16), prawie całe to self-test (`Invoke-ProbeCases` :4354-4843, `Invoke-MeasureCases` :4916-5170, `Invoke-MeasureStartCases` :5171-5297). Kod biegu poszedł do części (`probe.ps1`, `measure.ps1`). Plik ma 77 funkcji. Gorący punkt logiki to `Invoke-LiveRunPipeline` (D9). Poprzednie retro nazwało go „plikiem testów, nie logiki” (A2 tamtego retro). Trend trwa: każda nowa pozycja skryptu dodaje ok. 500–700 linii self-testu do jednego pliku. | `wc -l`; `git show 3cdeb645^1:tools/live-run.ps1`; diffy merge'y | defer: DW-NEW-retro-7-3 (podział self-testu na pliki części) |
| A3 | **Koszt bramki od tej epiki.** Suma kroków: 1839 s po epice 6 (Notes epiki 6), 1924,8 s po 7.9 (plan 7.10). W tym czasie backlog-45 zabrał 295,4 s (ARCH:1191). Epika dodała więc ok. 380 s na bramkę: testy Node sondy (`node --test` 232,0 s w bramce 7.8; sam `drift-probe-assess.test.mjs` 221–230 s, cztery biegi L3 w headless Edge, plan 7.1), przypadki self-testu skryptu biegu z 7.7 i 7.9, self-test `register-drift-probe-task` (11,3 s). Winston przesunął próg powrotu „wyboru kroków” na ok. 35 min (ARCH:1602). | plan 7.1, 7.10; ARCH:1191, :1602 | accept (decyzja Winstona); obserwować w następnym retro |
| A4 | **Mapa duplikatów.** (1) Reguły okna godzin: `parseWindow` w `drift-probe-summary.mjs` i ich kopia w PowerShell w `register-drift-probe-task.ps1` (`Get-DriftProbeConfigValue`, `ConvertTo-DriftProbeTime`; nagłówek `:15`, `:89-98` mówi „the rules of parseWindow”). Kopia bez reguły synchronizacji. (2) Dwie pętle czekania na cel strony: `waitForPageTarget`/`waitForSessionTarget` (7.3) i `openServiceProfile` w `cdp.mjs` (DW-536). (3) Lista ścieżek `msedge.exe` (`edgeCandidates`) w `drift-probe-assess.mjs` i w `web/page/edge/harness.ts` (plan 7.1, Implementation Notes; test sprawdza listę). (4) Wzorzec strony po wylogowaniu w `probe.ps1:25` obok `violationVerdict` przechwycenia (DW-553). | kod; plany 7.1, 7.3, 7.7, 7.8 | (1) defer: DW-NEW-retro-7-3; (2) DW-536 istnieje; (3) accept (test pilnuje); (4) DW-553 istnieje |
| A5 | **Rozbieżność wzorców: dwa przełączniki „zablokowanej sesji”.** `allowLocked` w `tools/drift-probe.config.json` działa tylko dla `-Trigger probe`; przełącznik wywołania `-AllowLocked` działa tylko dla `-Trigger measure` i z innym triggerem to błąd wywołania (plan 7.9, Auto Run Result; `live-run.ps1:95-96`, `:117-119`). Review 7.10 złapał, że krok użytkownika 2 mylił te dwa (plan 7.10, Review Triage Log, medium). Decyzja jest świadoma (pomiar to krok osoby, sonda to zadanie), ale AD-23 jej nie niesie (`measure.done` i `-AllowLocked` mają 0 trafień w ARCH). | plan 7.9, 7.10; ARCH | Winston: W1 |
| A6 | **Wynik pomiaru z błędem też zużywa jedyny bieg.** `measure.done` powstaje przy każdym wyniku, także `error` (zły seed `devicesPath`, awaria narzędzia); kod nigdy go nie usuwa (plan 7.9, Auto Run Result i Residual risks). Seed strony urządzeń nie jest sprawdzony na prawdziwej stronie (DW-567, medium unverified). Powtórzenie to ręczne usunięcie znacznika (krok użytkownika 4). | plan 7.9; DW-567; Notes :66 | accept (decyzja użytkownika z 2026-11-28: jeden pomiar); ADR-1 |

### Proces (P)

| # | Ustalenie | Źródło | Dyspozycja |
|---|---|---|---|
| P1 | **Kruchy test zaczerwienił 6 bramek tej epiki.** `TestWaitTests.AdvanceUntilAsync_fails_after_its_fake_time_limit_and_moves_the_clock_by_exactly_the_limit` (granica zegara ściany 2 s; zmierzone 3,1–3,9 s): bramka dev 7.1 ×2, bramka review 7.1 (`-Ref 7.1-review-2`), bramka review 7.3 (`run2-fail`), bramki scalenia 7.7 i 7.10. Żaden ticket nie zmienia kodu .NET. Ten sam test ma dwa otwarte wpisy: DW-494 (epika 6) i DW-531 (ta epika); plan 7.3 cytuje DW-494, a plany 7.1 i Notes :59, :71 cytują DW-531. DW-485 (bariera terminu w `TestWait`) i DW-479 (wzorzec zegara ściany) są otwarte z właścicielem `backlog`. Poprzednie retro (P4) zgłosiło ten sam wzorzec; nic go nie naprawiło. | plany 7.1, 7.3; Notes :59, :71; logi bramek; DW-485, 494, 531 | fix now: R2 (backlog); scalenie DW-494 i DW-531: E3 |
| P2 | **24 biegi bramki dla 10 ticketów; kolejka mutexu wydłużyła etapy.** Logi `7.*gate*.log`: 24 pliki, w tym 5 bez końca (zatrzymane limitem narzędzia przy czekaniu na mutex: `7.1-review-gate.log`, `7.3-review-gate-run1-killed.log`, `7.3-review-gate-run3-stopped.log`, `7.2-dev-gate-1.log`, `7.5-review-gate.log`). 7.3 miał 6 bramek (dev, 4 w review, scalenie); review 7.3 trwał 318,4 min. 2026-12-22, gdy 7.1–7.6 biegły równolegle, bramki scalenia trwały 3124–3780 s ściany (z czekaniem); od 7.7 etapy dev i review nie biegną już bramki (decyzja Ticket Leada 7.7; plan 7.7, Verification), a bramki scalenia 7.7–7.10 trwały 1880–1988 s. Reguły kolejki weszły w trakcie epiki (`6ca529c9`, 2026-12-22 12:35; `48895164`, 2026-12-23), ale `fp-ticket-lead/SKILL.md:47` dalej każe briefowi dev uruchomić bramkę. | logi bramek; metryki; plany 7.3, 7.7, 7.9; `fp-ticket-lead/SKILL.md:47` | proces: X2 |
| P3 | **Właściciel „Epic Lead” i „ticket 7.x” w rejestrze DW.** 7.10 zmienił 12 właścicieli, którzy nie zadziałają (scalone tickety, „7.10 albo …”), a 6 zostawił z „Epic Lead” (plan 7.10, Design Notes (3)). Po zamknięciu Epic Lead przepisał je na `backlog (po epice …)` (DW-546, 554, 555, 556, 558, 559). Plan 7.10 znalazł też osieroconą parę `owner`/`status` po DW-548 i dwa wpisy bez `status:` (DW-535, 556). Właściciel w postaci ticketu tej samej epiki albo roli, która kończy się z epiką, wymaga ręcznego sprzątania na końcu każdej epiki. | plan 7.10; `deferred-work.md` | proces: X3 |
| P4 | **Follow-up review zalecony, druga runda nie zawsze biegła.** `followup_review_recommended: true` w 7.1, 7.3, 7.4, 7.5, 7.7, 7.8. Niezależny przegląd (`## Independent review`) biegł w 7.1, 7.3, 7.4, 7.5, 7.7, 7.8. 7.9 (`risk: high`) ma `false` i nie ma etapu review w metrykach (2 łatki medium z testem). Zasada działa: każdy plan z `true` dostał drugi przegląd. | frontmatter planów; `build-metrics.jsonl` | accept |
| P5 | **Drobne odstępstwa zapisu.** (a) Plan 7.4: linia `tickets.py note` dla wpisu 5 nie zapisała się (`store is nimbalyst`; plan 7.4, Auto Run Result). (b) Plany 7.5 i 7.9 mają `lenses_ran` jako listę YAML w wielu liniach, inne w jednej; oba poprawne. (c) Wpis 7.4 nie ma osobnego logu bramki scalenia (jest `7.4-review-gate.log`, PASS). (d) Znaki sterujące w Notes (S6). | plany 7.4, 7.5, 7.9; logi | proces: X5 |
| P7 | **Sesja retro wystartowała na starej bazie.** Worktree `endless-bear` stał na `1b431986` (ticket 6.15), nie na `master` `16b60cf0`; sesja wczytała przy starcie stary `AGENTS.md` (z regułami `live_checks` i wpisem `__COMPAT_LAYER`/DW-476, których na `16b60cf0` nie ma). Brief nie miał linii `Base:` ani `Base script:` z `fp-lead-core/references/doc-merges.md:23`, a gałąź nie miała nazwy `doc/…` (krok 3 tam). Retro przesunęło worktree samo (`ensure-worktree-base.ps1 -Worktree`, `BASE OK 16b60cf0`). Krok 3 `doc-merges.md` (przesunięcie po starcie) ściga się z sesją, która czyta pliki od pierwszej chwili. | brief retro; `git log -1` przed i po; `doc-merges.md:23, 25` | proces: X4 |
| P6 | **Co działało.** 10 z 10 ticketów `done`, `trace` czysty. Tracer zmieniony na ocenę offline (Notes :49) pozwolił zbudować 7.1–7.6 bez epiki 6 i bez konta. Zdjęcie bramek `after` epiki na rzecz zależności wpisów (Notes :50, :58) dało równoległe buildy. Każda czerwona bramka scalenia ma decyzję (auto) w Notes z logiem, testem osobno i `git diff --name-only … -- src tests` pustym (Notes :59, :71): reguła X4 poprzedniego retro działa. Lista ośmiu kroków użytkownika (Notes :63–70) zbiera otwarte pytania w jednym miejscu. Strażnik ścieżki prawdziwej skryptu biegu, `REFUSED live-run-off`, i brak rejestracji zadania na ALDER (plan 7.10, odczyty (d)) potwierdzają, że żaden agent nie dotknął konta ani planisty. | Notes; plany; logi | – |

### Przegląd diffu (D; soczewki adversarial, edge-case, verification-gap)

Jeden subagent, trzy soczewki naraz, na diffach 10 merge'y wobec pierwszego rodzica, z wagą na granicach ticketów. Retro sprawdziło w źródle D1–D4 i D6. Uruchomione: `node --test` dla `drift-probe-screens` (29/29), `drift-probe-summary` (26/26), `cdp` (77/77), `drift-probe-capture` (44/45; jedyny czerwony R6-K14 to brak `jsdom` w `web/node_modules` tego worktree, nie kod).

| # | Ustalenie | Źródło | Granica | Dyspozycja |
|---|---|---|---|---|
| D1 | **= S1.** Nikt nie woła `summary`; brak `summary.json`, `last-alert.txt`, toastu i `missed`. Test tylko jednostkowy. | `probe.ps1:26, 270`; `drift-probe-summary.mjs:383-409` | 7.6 ↔ 7.7/7.8 | fix now: R1 |
| D2 | **Skrypt rejestracji i bieg czytają różne kopie configu.** `register-drift-probe-task.ps1:365-367` czyta plik roboczy `<główny checkout>\tools\drift-probe.config.json` (komentarz `:21` i `:365` mówi „the config that the live run reads”). Bieg czyta config z commitu: `allowLocked` przez `git show <sha>:` (`start.ps1:472`), `tonight` i przechwycenie z drzewa biegu (`probe.ps1:270`, `drift-probe-capture.mjs:157`). Skutek: użytkownik wpisuje okno (krok 5) albo `allowLocked` (krok 7) i nie commituje na `master`; zadanie startuje o nowej godzinie, a `tonight` widzi puste okno z commitu i daje `refused no-window`, czyli `fail error` co noc. Kroki użytkownika 5 i 7 nie mówią o commicie (Notes :67, :69). Brak testu. | `register-drift-probe-task.ps1:21, 365-367`; `start.ps1:472`; Notes :67, :69 | 7.8 ↔ 7.6/7.7 | fix now: R3 |
| D3 | **Znacznik pomiaru po błędzie przygotowania; config z BOM.** `report.ps1:616` pisze `measure.done` przy każdym wyniku innym niż `could-not-run`, także `bad-config`, `open-failed`, brak `node`, wyjście bez JSON (zamierzone i testowane, `live-run.ps1:4975-5021`; A6). `readMeasureConfig` (`drift-probe-capture.mjs:157-159`) robi `JSON.parse(readFileSync(path, 'utf8'))` bez zdjęcia BOM; trzy inne czytniki BOM zdejmują (`drift-probe-summary.mjs:227, 356`, `probe.ps1:35`, `ReadAllText` w skrypcie rejestracji). Config zapisany przez Windows PowerShell 5.1 `Set-Content -Encoding UTF8` ma BOM: pomiar daje `fail error`, a jedyny bieg jest zużyty. Brak testu BOM. | `report.ps1:616`; `drift-probe-capture.mjs:157-159` | 7.9 ↔ 7.5 | defer: DW-NEW-retro-7-1 (przed krokiem użytkownika 4) |
| D4 | **Ekran wyrzucony z planu liczy się w ocenie jako brak.** `buildProbePlan` wyrzuca wpis `probe: true` bez trasy adresem (`drift-probe-screens.mjs:85-88`, `no-address-route`), a ocena oczekuje każdego wpisu `probe: true` (`drift-probe-assess.mjs:231, 285`); lista `dropped` przechwycenia nie idzie do oceny (`probe.ps1:279`). Dziś każdy z 5 ekranów ma trasę, więc defekt jest uśpiony; nowy ekran bez trasy da co noc fałszywe `drift: missing <plik>`. | jw. | 7.4 ↔ 7.1 przez 7.7 | defer: DW-NEW-retro-7-2 |
| D5 | **Przedrostki języka na trzy sposoby.** `cdp.mjs:86` porównuje dokładną ścieżkę z `allowedPaths`; `drift-probe-screens.mjs:38, 50` i `drift-probe-capture.mjs:45, 51` zdejmują przedrostek; `probe.ps1:25` przyjmuje `/pl/` i `/pl/login`. Przekierowanie kroku na `/pl/browse` albo `/pl-en/title/…` da `error left-allowed-paths`, czyli `fail error`, nie `drift` ani `no-session`. Prawdziwe przekierowania pokaże pierwszy żywy bieg. | jw. | 7.2 ↔ 7.4/7.5/7.7 | defer: Update DW-544 (unverified) |
| D6 | **Limit zadania krótszy niż najgorszy bieg.** Domyślny `taskTimeLimitMinutes` to 120 min (`register-drift-probe-task.ps1:66`). W biegu: kroki buildu po 30 min (`start.ps1:351`, `:438`) i trzy narzędzia sondy po 30 min (`probe.ps1`; DW-556). Najgorszy przypadek (każdy limit wyczerpany) przekracza 120 min; Task Scheduler zabija wtedy `powershell.exe`, raportu nie ma, noc liczy się jak `missed`, a kopia profilu może zostać (DW-545, DW-559). Typowy bieg jest dużo krótszy (przechwycenie ok. 6 min, ocena ok. 150 s). | `register-drift-probe-task.ps1:66`; `start.ps1:351, 438`; DW-556, DW-559 | 7.8 ↔ 7.7 | defer: Update DW-559 |
| D7 | **Trzy narzędzia, trzy znaczenia kodów wyjścia.** `drift-probe-assess.mjs:32` (`drift` 1, `error` 2), `drift-probe-capture.mjs:48` (`error` 1, `could-not-run` 2), `drift-probe-summary.mjs:33` (`error` 1, `refused` 2). Bezpieczne, bo pozycja czyta tylko pole `result` (DW-547, ARCH:1349). | jw. | 7.1/7.5/7.6 | accept (reguła DW-547 w AD-22) |
| D8 | **Styk pozycji z przechwyceniem tylko na fałszywym JSON.** `tonight` i ocena mają w self-teście przypadek z prawdziwym narzędziem (`live-run.ps1:4578`, `:4781`); przechwycenie nie ma. Lista powodów w `probe.ps1:23` to ręczna kopia listy z `drift-probe-capture.mjs:27`, bez reguły synchronizacji. Zmiana nazwy powodu w przechwyceniu nie da czerwieni w bramce. | `live-run.ps1:4305, 4313`; `probe.ps1:23`; `drift-probe-capture.mjs:27` | 7.5 ↔ 7.7 | defer: DW-NEW-retro-7-2 |
| D9 | **Duplikaty i funkcja potoku.** Config czytają 4 czytniki z różnymi regułami BOM i walidacji (D3); reguły okna w `drift-probe-summary.mjs:86-103` i `register-drift-probe-task.ps1:118-137` (A4); stałe HTML (`INERT`, `TAG`, `LANGUAGE_PREFIX`, `WATCH_PATH`, `LOGIN_PATH`) skopiowane z `drift-probe-screens.mjs:38-47, 62` do `drift-probe-capture.mjs:45-47, 140-141`; krok `browse` szukany na trzy sposoby (`drift-probe-screens.mjs:92`, `drift-probe-capture.mjs:179, 373`); ścieżki `%LOCALAPPDATA%\MediaStation\live-runs` i `\drift-probe` budowane osobno w `drift-probe-summary.mjs:387, 394`, `service-profile.mjs:9` i `live-run.ps1`. `Invoke-LiveRunPipeline` (`report.ps1:257-638`) ma ok. 8 gałęzi po triggerze (`probe`, `measure`, `epic`): to rosnąca funkcja „god”, bardziej niż sam skrypt (A2). | jw. | wszystkie | defer: DW-NEW-retro-7-3 |
| D10 | **Bieg poza oknem i `tonight` po pełnym buildzie.** `summary` daje `ranTonight:false` poza oknem (`drift-probe-summary.mjs:146-153`), a `tonight` biegnie po locku i pełnym buildzie (`report.ps1:399-428, 500`). Ręczny bieg poza oknem zawsze idzie i nie należy do żadnej nocy; drugi bieg nocy robi `npm ci` i `dotnet publish` przed `busy`. Obie decyzje są zapisane (plan 7.7, Design Notes: „Bieg poza oknem”, „`tonight` biegnie wewnątrz pozycji”). | plan 7.7 | 7.6 ↔ 7.7 | accept |
| D11 | **Sprawdzone i czyste.** Przechwycenie używa kontraktu planu ekranów dokładnie (`loadProbePlan`, słowa i powody `classifyPage`, `screenMarkers`, nazwy plików; testy na prawdziwym `screens.json`). Przechwycenie wysyła tylko `Page.enable`, `Page.navigate`, `DOM.getDocument`, `DOM.getOuterHTML`, wszystkie z listy 7.2; brak `Runtime.*` i `Input.*` (`drift-probe-capture.test.mjs:230, 914`). Argumenty `assess` i `tonight` zgadzają się z ich parserami. Każdy powód `could-not-run` przechwycenia jest na liście pozycji. Pola raportu (`trigger`, `startedAt`, `items[].id/result/reason`, `verdict`) zgadzają się z tym, co czyta `summary`. `allowLocked`: sonda tylko z configu commitu, pomiar tylko z przełącznika; `-AllowLocked` z `-Trigger probe` daje odmowę (`start.ps1:442`); nazwy kluczy z wielkością liter. Strona urządzeń tylko w planie pomiaru (`drift-probe-capture.test.mjs:891`). Znacznik `CreateNew`, sprawdzany przed bezczynnością. | przegląd | – | – |

Nie sprawdzono w przeglądzie: testów `drift-probe-assess` i `netflix-probe-common` (wymagają `node_modules` i L3), self-testów `live-run.ps1` i `register-drift-probe-task.ps1` (dowód z planów), reguł `idle.ps1` poza `-AllowLocked`, prawdziwych stron Netflixa.

## Behavior verification

Runtime nie był uruchomiony. `live_run = false`, więc skrypt biegu odmawia (`REFUSED live-run-off`, `LIVE-RUN could-not-run none`, kod 2; Notes :72), a retro nie uruchamia Edge, żywego checku ani testu `Desktop`. Pomiar, sonda na koncie i kilka nocy bez nadzoru zostają dla kroków użytkownika 1–8 (Notes :63–70).

Ewidencja automatyczna z planów (retro nie powtórzyło biegów, poza przeglądem D): `live-run.ps1 -SelfTest` `SELFTEST PASS: 283 cases` w pwsh 7 i Windows PowerShell 5.1 (plan 7.9); `-ProbeAssessCases` zielony i czerwony przypadek (plan 7.7, 7.9); `node --test` przechwycenia 45/45, ekranów i podsumowania 55/55 (plan 7.9), oceny 48/48 (plan 7.1); bramka `-Ref 7.9-merge` `GATE PASS`, `MAP covered=33 live-only=254 gap=0` (plan 7.10).

## Previous-retro follow-through

Poprzednie retro: `../epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike-retrospective.md` (Action items, linie 139–213). Sprawdzał subagent; retro sprawdziło w źródle X4 (Notes :59, :71), X3 (10 merge'y na osi pierwszego rodzica) i X5 (`fp-ticket-lead/SKILL.md:88-89`).

| Pozycja | Właściciel | Wylądowała? | Dowód |
|---|---|---|---|
| R1 → 6.24 (polecenie L5 w formie MTP) | Epic Lead | tak | merge `54e6368a`; `tools/live-run/l5.ps1:62`, reguła synchronizacji `:145-149` |
| R2 (krótszy self-test skryptu biegu) | Epic Lead → backlog | tak (DW-525, potem backlog-45) | Notes epiki 6 :84 (`bd80b01f`); merge `08c85ca6`: 625,0 s → 329,6 s; DW-525 `done` |
| E1 (6.24 w `tickets.toml`, R2 jako DW) | Epic Lead | tak | `bd80b01f`; Notes epiki 6 :83, :84 |
| E2 (Notes: 6.16 po czerwonych bramkach) | Epic Lead | tak | Notes epiki 6 :85 (`bd80b01f`) |
| E3 (właściciele 14 wpisów DW) | Epic Lead | tak | `bd80b01f` (linie `Update 2026-12-22 … E3`); część potem w ticketach backlogu (`4fa528d1`) |
| E4 (numery DW-NEW-retro-6-1..4) | Epic Lead | tak | `210d9576`: DW-521, 522, 523, 524 |
| DW-NEW-retro-6-1 / -2 | backlog | tak, zamknięte | DW-521 `done` (backlog-39, `b5ffa617`); DW-522 `done` (decyzja AD-22: cały krok zostaje `excluded`) |
| DW-NEW-retro-6-3 / -4 | backlog | wpisane, otwarte | DW-523, DW-524 `open` |
| X1 (próba trybu ścisłego przed cięciem) | Process Lead | tak | `ab4fb0cb`; `fp-epic-lead/SKILL.md:20` (ta epika cięta 2026-12-12, przed regułą) |
| X2 (czas bramki w `AGENTS.md` i toml) | Process Lead | częściowo | `eb7fd69a`, `df1bdf12`; dziś trzy różne wartości: `AGENTS.md:53` (1890 s, limit 60 min), `fp-lead-core.toml:47` (31 min, 1840 s, limit 45 min), ARCH:1191 (1920 s). Zob. X5 niżej |
| X3 (merge `--no-ff`, oś pierwszego rodzica) | Process Lead | tak | `e2bfb79e`; `doc-merges.md:45`, `ticket-builds.md:85`; 10 z 10 merge'y tej epiki na osi |
| X4 (merge po czerwieni na kruchym teście z zapisem) | Process Lead | tak | `307208e1`; `ticket-builds.md:99`; Notes :59, :71 |
| X5 (plan mówi, co zrobiła gałąź) | Process Lead | tak | `2b0e3e47`; `fp-ticket-lead/SKILL.md:88-90`; plan 7.6 :225 „not recorded” |
| X6 (`npm ci` w nowym worktree) | Process Lead | tak (w skillu, nie w skrypcie) | `b0dfd0df`; `fp-ticket-lead/SKILL.md:24`; plany 7.1, 7.4 |
| X7 (metryki Process Leada, nazwy gałęzi) | Process Lead | tak | `a6fedb75`; 10 gałęzi `ticket/7.x-…` w reflogu; 10 wierszy metryk |
| W1–W5 (AD-20, AD-22, AD-21, AD-19, AD-18) | Winston | tak | `d597d88d`, `a07e1144`; ARCH:1191, :1602, :1317–1342, :1231, :1249, :1036, :1086, :1296 |
| ADR-1 (reguła `excluded` w werdykcie dpad) | Winston | tak | `tools/live-run/adr-map-exclusion-rule-lives-in-the-dpad-verdict.md` |
| ADR-2 (blok L5 pod jednym mutexem) | Winston | tak (w AD, bez pliku) | ARCH:1232–1238 |
| U1–U4 (odbiór użytkownika epiki 6) | użytkownik | częściowo | plan `epic-zywy-bieg-raz-na-epike-alder-acceptance.md` (`68fa1d79`), `status: planned`, komórki werdyktu puste; U4 powtórzony jako kroki użytkownika 1–3 tej epiki |

Jedna pozycja poprzedniego retro wraca w tej epice: kruchy test `TestWaitTests` (P4 tamtego retro, DW-485, DW-494) zaczerwienił tu 6 bramek (P1).

## Action items

Wszystkie pozycje to propozycje. Retro nic nie stosuje. Nowe tickety dopisuje Sofia przez Epic Leada (albo Backlog Leada dla backlogu). Linie `process:` idą przez Program Leada do Process Leada. Zmiany architektury idą przez Initiative Leada do Winstona.

### (a) Remediacja: nowe tickety (proponowane)

Żaden ticket nie wymaga żywego biegu, Edge z oknem, testu `Desktop`, konta ani rejestracji zadania. Każdy `hitl = false`.

| # | Ticket | Zakres i verify | Źródło |
|---|---|---|---|
| **R1** | **Noc sondy kończy się podsumowaniem: `summary` po biegu `-Trigger probe`** (7.11, `after` 7.10) | (a) Po biegu `-Trigger probe` skrypt biegu woła raz `node tools/drift-probe-summary.mjs summary` (config i katalog biegów jak `tonight`), po zapisie `report.json` i po zwolnieniu locka (kolejność AD-21; decyzję o miejscu zapisać w planie jako Open dla Winstona, W2), także gdy pozycja ma `could-not-run` albo stop biegu. Alternatywa do decyzji planu: drugi krok akcji zadania w `register-drift-probe-task.ps1` (wtedy też ręczny bieg nie liczy podsumowania). (b) Wynik `summary` nie zmienia kodu wyjścia biegu ani `verdict`; błąd `summary` to linia na wyjściu i zdarzenie w `run.jsonl`. (c) Self-test z fałszywym seamem `summary`: wołany dokładnie raz po raporcie przy `probe`, nigdy przy `epic`, `backlog`, `measure`, ani przy odmowie startu (`live-run-off`); fałszywy toast. (d) Przypadek z prawdziwym `drift-probe-summary.mjs` na katalogu biegów z raportem `drift` i z nocą bez raportu w oknie: powstaje `summary.json` z `missed` i `last-alert.txt`; toast przez szew `toastSink` (bez prawdziwego toastu). (e) Mutacja: usunięte wywołanie daje czerwień (c). (f) DW-554 `done` z wynikiem; ARCH:1407 „żaden kod nie woła” do Winstona (W2). Verify: self-test PASS w 5.1 i 7; bramka `GATE PASS`, `MAP … gap=0`. | S1, D1; DW-554 |
| **R3** | **Rejestracja i bieg czytają ten sam config** (7.12, `after` 7.10; może iść razem z R1) | (a) `register-drift-probe-task.ps1` czyta okno z `git show master:tools/drift-probe.config.json` głównego checkoutu (albo porównuje plik roboczy z tym tekstem i odmawia `REFUSED config-not-committed` przy różnicy); komentarze `:21` i `:365` mówią prawdę. (b) Self-test: plik roboczy z oknem, commit bez okna → odmowa; oba równe → podgląd `NOT-REGISTERED`. (c) Mutacja: czytanie pliku roboczego daje czerwień (b). (d) Kroki użytkownika 5 i 7 w Notes mówią „commit na `master`” (Sofia, E4). Verify: self-test PASS w 5.1 i 7; bramka `GATE PASS`. | D2 |
| **R2** | **`TestWaitTests` bez granicy zegara ściany** (backlog, Backlog Lead; poza Boundaries epiki) | `tests/MediaStation.Core.Tests/TestWaitTests.cs:69` i `:84`: dowód „sztuczny zegar nie czeka naprawdę” przez liczbę wywołań `Task.Delay`/zegara albo przez limit z bazy zmierzonej w tym samym biegu, nie przez `Stopwatch < 2 s`. Scalić DW-494 i DW-531 (ten sam test) i zamknąć oba; DW-485 i DW-479 ocenić w tym samym tickecie. Verify: test zielony w 3 kolejnych bramkach na obciążonej maszynie (dwie bramki naraz pod mutexem nie biegną, więc obciążenie z biegu obciążeniowego wg `fp-ticket-lead/SKILL.md:48`); mutacja (prawdziwe czekanie w `TestWait`) daje czerwień. | P1; DW-485, 494, 531, 479 |

Bez R1 werdykt maszyny zostaje `rejected` (Acceptance verdict). R2 nie zmienia werdyktu, ale sześć czerwonych bramek w jednej epice to koszt każdej następnej epiki. R3 nie zmienia werdyktu, ale jest warunkiem kroku użytkownika 6.

### Akcje dla Epic Leada (bez ticketu)

| # | Akcja | Źródło |
|---|---|---|
| E1 | Przez Sofię: dopisać R1 i R3 (7.11, 7.12) do `tickets.toml`; R2 do backlogu przez Program Leada albo Backlog Leada. Jeśli Epic Lead zostawia DW-554 w backlogu (decyzja (auto) z 2026-12-23), zapisać w Notes, że Done when 3 (`missed`) i alarm Done when 4 są spełnione tylko w narzędziu, i podać ten punkt w handoffie odbioru jako otwarty. | S1, D1, D2, P1 |
| E2 | Poprawić w Notes linię „Stan Done when” (:62): „3 i 4 dowiedzione” → część `missed` Done when 3 i powiadomienie Done when 4 czekają na R1 (S1). | S1; Notes :62 |
| E3 | Przez Sofię: scalić DW-494 i DW-531 (ten sam test) w jeden wpis (drugi `status: done` z odnośnikiem „duplikat”). | P1 |
| E4 | Przez Sofię: kroki użytkownika 5 i 7 (Notes :67, :69) mówią, że zmiana `tools/drift-probe.config.json` idzie commitem na `master`, bo bieg czyta config z commitu (D2). | D2 |
| E5 | Przez Sofię: dopisać wpisy DW-NEW-retro-7-1 do `-3` (niżej), linie `Update` w DW-544 (D5) i DW-559 (D6), nadać numery przy merge'u tego retro. | D3–D9 |

### Nowe wpisy `deferred-work.md` (proponowane; numer nadaje Epic Lead)

| Wpis | Treść | Właściciel | Severity | Źródło |
|---|---|---|---|---|
| DW-NEW-retro-7-1 | `readMeasureConfig` (`tools/drift-probe-capture.mjs:157-159`) nie zdejmuje BOM, a `measure.done` powstaje przy każdym wyniku innym niż `could-not-run`, także przy `bad-config` (`tools/live-run/report.ps1:616`). Config z BOM zużywa jedyny pomiar. Naprawa: zdjąć BOM jak `drift-probe-summary.mjs:227`; ewentualnie znacznik tylko przy wyniku z blokiem `measure`. Przed krokiem użytkownika 4. | backlog (przed krokiem użytkownika 4) | low | D3, A6 |
| DW-NEW-retro-7-2 | Uśpione styki sondy: ekran wyrzucony z planu (`no-address-route`, `drift-probe-screens.mjs:85-88`) liczy się w ocenie jako `missing` (`drift-probe-assess.mjs:231, 285`), bo `dropped` nie idzie do oceny (`probe.ps1:279`); styk pozycji z przechwyceniem w self-teście tylko na fałszywym JSON, a lista powodów `probe.ps1:23` to ręczna kopia `drift-probe-capture.mjs:27`. Naprawa: `--dropped` dla oceny albo wspólny plan; przypadek z prawdziwym narzędziem przechwycenia (na fałszywym CDP) i reguła synchronizacji listy powodów. | backlog | low | D4, D8 |
| DW-NEW-retro-7-3 | Duplikaty i rozrost wokół sondy: 4 czytniki `drift-probe.config.json`; reguły okna w `drift-probe-summary.mjs:86-103` i `register-drift-probe-task.ps1:118-137` bez reguły synchronizacji; stałe HTML skopiowane z `drift-probe-screens.mjs` do `drift-probe-capture.mjs`; ścieżki `live-runs` i `drift-probe` budowane w trzech miejscach; self-test `tools/live-run.ps1` +1144 linie w epice (5534 linie); `Invoke-LiveRunPipeline` (`report.ps1:257-638`) z ok. 8 gałęziami po triggerze. Powiązany z DW-524 (to samo dla epiki 6). | backlog | low | A2, A4, D9 |

### (b) Do odbioru użytkownika (lista odbioru)

Epika zmienia narzędzia, nie produkt. Plan odbioru pisze Initiative Lead (`fp-acceptance`, tryb szybki). Kroki użytkownika 1–8 z Notes (:63–70) są częścią odbioru i zostają w tej kolejności: U1 `live_run = true`; U2 noc na ALDER; U3 profil Netflixa; U4 pomiar (po DW-NEW-retro-7-1); U5 okno godzin (commitem, po R3); U6 rejestracja zadania (po R1 i R3); U7 `allowLocked`; U8 okno konsoli (DW-558). Decyzje `(auto)` do ewentualnego cofnięcia:

- tracer zmieniony z pomiaru ekranów na ocenę offline (Notes :49);
- zdjęte bramki `after` epiki na rzecz zależności wpisów (Notes :50, :58);
- sonda tylko adresem, bez `Input.*` i `Runtime.evaluate`; ekran bez adresu wypada z planu (Notes :51);
- `drift`/`error` → `fail` z powodem, drugi bieg nocy → `could-not-run busy` (Notes :52);
- kanał powiadomienia: `last-alert.txt` i toast, nic do usługi zewnętrznej (Notes :53);
- scalenie 7.7 i 7.10 po czerwonej bramce na DW-531 (Notes :59, :71);
- kryterium R6 wpisu 7.7 czytane wg Design Notes (Notes :60);
- DW-554 (brak `summary`) jako backlog po epice (decyzja Epic Leada, 2026-12-23; retro proponuje R1);
- znacznik pomiaru także po wyniku z błędem (plan 7.9; A6, ADR-1).

### (c) Proces (linie `process:`; dowód to id pozycji retro)

| # | Linia |
|---|---|
| X1 | `process: fp-program-lead i fp-backlog-lead — przy starcie i wznowieniu czytają nowe raporty sondy (%LOCALAPPDATA%\MediaStation\live-runs\*\report.json z trigger probe i summary.json); drift i error zlecają Sofii ticket backlogu z runId i plikami ekranów; missed i could-not-run kilka nocy z rzędu idą do użytkownika przez needs-user. AD-23 "Czytelnik raportu" (ARCH:1407) i decyzja (auto) Notes epic-nocna-sonda-dryfu :54 tego wymagają, a w skillach nie ma żadnej wzmianki (retro epic-nocna-sonda-dryfu S1)` |
| X2 | `process: fp-ticket-lead SKILL.md:47 — gdy Epic Lead albo Backlog Lead robi bramkę scalenia, brief dev i review nie uruchamia pełnej bramki: etap biegnie testy z ## Verification planu i self-testy zmienionych skryptów, a plan zapisuje "gate: Epic Lead's merge gate". W epic-nocna-sonda-dryfu: 24 biegi bramki dla 10 ticketów, 5 zatrzymanych przy czekaniu na mutex, review 7.3 (risk low) 318 min; od 7.7 bez bramek etapów bramki scalenia 1880-1988 s zamiast 3124-3780 s (retro epic-nocna-sonda-dryfu P2)` |
| X3 | `process: fp-ticket-lead i fp-lead-core — właściciel nowego wpisu DW to backlog, ticket <ref> jeszcze nie zbudowany albo user; nigdy ticket już scalony, "7.10 albo ...", ani "Epic Lead" (rola kończy się z epiką). Ticket zamknięcia epiki sprawdza rg 'owner:.*<epika>' i brak linii status:. 7.10 przepisał 12 właścicieli, a Epic Lead 6 kolejnych (retro epic-nocna-sonda-dryfu P3)` |
| X4 | `process: fp-lead-core references/doc-merges.md — sesja dokumentu w worktree (także retro) robi jako pierwszy krok, przed czytaniem AGENTS.md i plików, tools/ensure-worktree-base.ps1 -Worktree <swoja ścieżka> z bazą z linii Base: briefu, a potem czyta AGENTS.md na nowo; brief zawsze ma linie Base: i Base script:. Retro epic-nocna-sonda-dryfu wystartowało na 1b431986 (6.15) ze starym AGENTS.md, bez linii Base: w briefie i bez nazwy gałęzi doc/ (retro epic-nocna-sonda-dryfu P7)` |
| X5 | `process: jedno źródło czasu bramki i kroki pomiaru — AGENTS.md:53 (1890 s, limit 60 min), _bmad/custom/fp-lead-core.toml:47 (31 min, 1840 s, limit 45 min) i AD-20 ARCH:1191 (1920 s, bramka 7.8) mówią trzy różne rzeczy; AGENTS.md i toml odsyłają do AD-20 zamiast liczby. Kroki pomiaru (-Trigger measure -AllowLocked, odczyt evidence, usunięcie measure.done) są tylko w .SYNOPSIS live-run.ps1 i DW-567, nie w AGENTS.md ani fp-lead-core references/live-run.md (plan 7.9, low). Plan 7.4 wołał tickets.py note przy store nimbalyst (nie zapisało się); Notes epiki dostały BEL i FF ze stringu PowerShell z backtickiem: Lead pisze Notes przez plik albo here-string w pojedynczych cudzysłowach (retro epic-nocna-sonda-dryfu P5, S6, follow-through X2)` |

### (d) Dla właściciela architektury (Winston, przez Initiative Leada; retro nie edytuje)

| # | Dokument | Zmiana | Zgłosiły |
|---|---|---|---|
| W1 | AD-23 „Pomiar ekranów” (ARCH:1408–1413) | Kontrakt z 7.9: pozycja `measure` (`mapStatus: measure`); `measure.done` w katalogu raportów, `CreateNew`, nigdy usuwany przez kod, pisany przy każdym wyniku innym niż `could-not-run` (także `fail error`); drugi bieg `could-not-run busy` przed sprawdzeniem bezczynności; przełącznik wywołania `-AllowLocked` tylko dla `measure`, a klucz `allowLocked` configu tylko dla `probe` (A5); pola `evidence` (`devices`, `activeDevices`, `occupiesScreen`, `billboardVideo`, `capturedWhileLocked`, `screenshotOrDomOk`, `allowLockedAdvice`); reguła `occupiesScreen`; seed `devicesPath`/`devicesMarkers` (DW-567). Dziś `measure.done` i `-AllowLocked` mają 0 trafień w ARCH. | plan 7.9 (Open dla Winstona); A5, A6 |
| W2 | AD-21 (kolejność biegu) i AD-23 „Czytelnik raportu” (ARCH:1407) | Miejsce wywołania `summary` po biegu `probe` (po zapisie raportu i po zwolnieniu locka, w `finally`) albo drugi krok akcji zadania; po R1 zdanie „żaden kod nie woła jeszcze polecenia `summary`” do zmiany; po X1 stan czytelnika agentowego. | S1, R1 |
| W3 | AD-23 (zadanie planisty, ARCH:1383) | Skąd skrypt rejestracji bierze okno: config z commitu `master`, jak bieg (D2, R3); limit zadania 120 min a najgorszy bieg (D6, DW-559). | D2, D6 |

## Decision records

Bieg headless: retro tylko proponuje, nic nie zapisuje. W repo są ADR w `tools/adr-*.md`, `tools/live-run/adr-*.md`, `tests/*/adr-*.md` i `src/MediaStation.App/Hosts/Browser/adr-*.md`. Żaden nie zapisuje decyzji niżej.

| Propozycja | Plan i commit | Test (trudno odwrócić, zaskakuje, kompromis) | Stan |
|---|---|---|---|
| ADR-1 `tools/live-run/adr-measure-marker-spends-the-one-measurement-on-any-result.md`: znacznik `measure.done` powstaje przy każdym wyniku pomiaru innym niż `could-not-run`, także przy `fail error`, i kod nigdy go nie usuwa; powtórzenie to ręczne usunięcie znacznika przez użytkownika. Powód z planu: decyzja użytkownika z 2026-11-28 „pomiar jeden raz” i kryterium wpisu 7.9; błąd też jest biegiem na koncie. Kompromis: zły seed strony urządzeń (DW-567) albo config z BOM (D3) zużywa jedyny bieg. | plan 7.9 (Auto Run Result, Review Triage Log: odrzucone „error result also writes measure.done”); merge `6068b740` | zaskakuje bez kontekstu (bieg z błędem zużywa pomiar); kompromis jawny; łatwy do zmiany w kodzie, ale zmienia regułę użytkownika | proponowany, niezapisany; może wejść do AD-23 przez W1 zamiast pliku |

Inne decyzje nie dostają ADR: wynik pozycji z pola `result`, nie z kodu wyjścia, niesie AD-22 (ARCH:1349); lista dozwolonych poleceń `account-read` niesie AD-19 (ARCH:1076); sygnał `KEPT_UIA` przez obecność wartości niesie AD-23 (ARCH:1400); `allowLocked` tylko dla sygnału `notification:locked` niesie AD-21 (ARCH:1252); prawdziwa ocena poza bramką to wpis DW-555, nie decyzja trwała.

## Acceptance verdict

**rejected** (werdykt maszyny; kryteria zadeklarowane w pliku epiki, Done when 1–4; brak decyzji człowieka).

- `pending_tickets` jest puste: 10 z 10 `done`. Bramka końcowa z kodem: `-Ref 7.9-merge` `GATE PASS`, `MAP covered=33 live-only=254 gap=0`, 1928 s; bramka 7.10 (tylko dokumenty) czerwona tylko na DW-531, scalona decyzją (auto) (Notes :71).
- Done when 1 (pomiar wyznacza okno) i 2 (kilka nocy bez nadzoru): `not-applicable`, powód `live run off`. Logika jest zbudowana i sprawdzona na fałszywych dzieciach (S2). Wynik zależy od kroków użytkownika 1–8. Retro nie liczy ich jako niespełnionych.
- Done when 3: część `limit` i „konto w użyciu” → `could-not-run` spełniona (S3). Część „noc bez raportu to `missed`” **niespełniona w prawdziwej ścieżce**: `missed` liczy tylko `summary`, a żaden kod go nie woła (S1, D1).
- Done when 4: `drift` daje czerwony `report.json` i kod 1 (S4, `-ProbeAssessCases`, poza bramką: DW-555). Raport nie ma czytelnika: brak alarmu (S1) i brak czytelnika agentowego z AD-23 (X1). Outcome epiki (R6: „zmiana UI Netflixa pokazuje się w raporcie następnego ranka”) zależy od człowieka, który sam otworzy `%LOCALAPPDATA%\MediaStation\live-runs\`.
- S1 jest blokujący, bo Boundaries epiki obejmują „raport i powiadomienie”, a AD-23 sam zapisuje brak wywołania (ARCH:1407). To ten sam rodzaj defektu co D1 epiki 6: testy jednostkowe zielone, prawdziwa ścieżka nie działa. Naprawa nie wymaga żywego biegu.
- Jedna remediacja zmienia werdykt: po merge'u R1 (7.11) z zieloną bramką kryteria w zakresie bez żywego biegu są spełnione, a werdykt to `accepted-with-open-items` z pozycjami R2, R3, E1–E5, DW-NEW-retro-7-1 do `-3`, X1–X5, W1–W3, ADR-1, U1–U8 i otwartymi wpisami DW epiki.
- Werdykt maszyny nie jest odbiorem użytkownika. Tylko jego „accepted” pozwala Sofii zamknąć epikę.

## Open questions

1. Czy R1 idzie jako ticket tej epiki (7.11), czy Epic Lead zostawia DW-554 w backlogu (decyzja (auto) z 2026-12-23)? Druga droga zostawia werdykt `rejected` do merge'u naprawy.
2. Gdzie ma biec `summary`: na końcu skryptu biegu (każdy bieg `probe`, także ręczny) czy jako drugi krok akcji zadania (tylko noc z planisty)? Decyzja planu R1 i Winstona (W2).
3. Czy toast na ALDER, a później na UM760, pokaże się na ekranie TV w nocy i czy to akceptowalne? Kanał wybrała Sofia (Notes :53); użytkownik może go zmienić przy odbiorze (razem z U8, DW-558).
4. Czy `allowLocked` i okno godzin ustawia użytkownik sam (plik w głównym checkoucie), czy zawsze Winston przez merge? Od tego zależy, czy R3 wystarczy jako odmowa, czy skrypt rejestracji ma czytać `master` (D2).

## Assumptions

- Epika z briefu: folder `_bmad-output/initiative-headless-tests/tickets/epic-nocna-sonda-dryfu/`; `tickets.py status <folder>` bez błędu; `pending_tickets` puste; maszyna ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`).
- Worktree retro przesunięty na `master` `16b60cf0` przed pracą (`tools/ensure-worktree-base.ps1 -Worktree`, `BASE OK`); gałąź zostaje `worktree/endless-bear` do zmiany nazwy przez Epic Leada (brief).
- Werdykt maszyny `rejected` bez decyzji człowieka. Podstawa: S1 (Done when 3 `missed` i powiadomienie Done when 4 poza prawdziwą ścieżką), sprawdzony w źródle (`probe.ps1:26`, `grep drift-probe-summary`, ARCH:1407, brak wzmianki w `fp-program-lead` i `fp-backlog-lead`). Done when 1 i 2 przyjęte jako `not-applicable` (`live run off`), zgodnie z `AGENTS.md` („Acceptance and verification”) i ARCH:1608.
- Zakresy: diff każdego merge'a `Merge ticket 7.<n>` wobec pierwszego rodzica dla przypisania do ticketu; `git_evidence.py` raz na `3cdeb645^1..f42e9e86` (19 z 42 merge'y zmierzonych; zakres zawiera pracę backlogu i architektury, odfiltrowaną ręcznie).
- Plany czytało retro samo (7.1, 7.7, 7.9, 7.10 w całości; reszta: frontmatter, wynik, przegląd niezależny, weryfikacja). Follow-through poprzedniego retro sprawdzał subagent; retro sprawdziło X3, X4, X5 w źródle. Przegląd diffu: jeden subagent z trzema soczewkami (adversarial, edge-case, verification-gap), inline, bez skilla `bmad-review` (zawężenie: jeden przegląd, nie trzy równoległe); retro sprawdziło D1–D4 i D6 w źródle.
- Brief podaje czasy bramek 7.1 3388 s i 7.9 1928 s (suma kroków 1924,8 s wobec 1890 s w `AGENTS.md`): potwierdzone w logach i w planie 7.10. Brief podaje DW-531 jako jedyny flak 7.7 i 7.10: potwierdzone; retro dodaje, że ten sam test ma też wpis DW-494 i zaczerwienił w sumie 6 bramek (P1). DW-566 (L3 Edge `cdp closed`) padł w bramce backlog-47, nie w bramce tej epiki; retro go nie liczy w P1.
- Wpisy DW epiki z briefu (528–536, 544–548, 553–559, 567): stan z `deferred-work.md` na `16b60cf0`; zamknięte DW-528, 547 (i DW-469 z 7.2); reszta `open`, właściciel `backlog` albo `user`. DW-537 i DW-538 nie istnieją (luka w numeracji); DW-539..543, 549..552 i 560..566 należą do backlogu (numeracja wspólna).
- Brak transkryptów sesji i handoffów: lekcje procesu z planów, metryk, logów bramek i gita; P2 i P7 podają fakty, nie przyczyny.
- Retro nie pisze wpisów do `deferred-work.md`: DW-NEW-retro-7-1 do `-3` są tylko w tym dokumencie (E5). Dokument to jedyny zapis tego biegu.
- Propozycje R1–R3, E1–E5, X1–X5, W1–W3, ADR-1 i U1–U8 są bez zgody człowieka (headless).
