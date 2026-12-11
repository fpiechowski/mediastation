---
type: epic
tracker_id: "MED-22"
remote: "nimbalyst://MED-22"
tracker_status: backlog
title: "Żywy bieg raz na epikę"
parent: initiative-headless-tests
covers: [R3, R4, R5, R12]
after: [epic-granica-zywego-checku, epic-mapa-pokrycia, epic-luki-mapy]
assignee: ""
refined: true
risk: high
---

# Żywy bieg raz na epikę

## Description

Zmiana flow (decyzja (c) z 2026-12-01): Ticket Lead nie uruchamia żywych checków, a Epic Lead uruchamia je raz na epikę, po ostatnim scaleniu i przed retro (Backlog Lead raz przed `fp-acceptance`). AD-21: tylko przez `tools/live-run.ps1`, z głównego checkoutu, na własnym worktree biegu na `master`. Praca tej epiki:

- nowy przełącznik `live_run` w `_bmad/custom/fp-lead-core.toml`; stare znaczenie `live_checks` znika w commicie tej epiki, a do tego czasu żywe pozycje mają `not-applicable: live run off`;
- `Get-IdleVerdict` (sprawdzenie bezczynności: `input`, `notification`, `xinput`, `display-required`, `process`, `lock`) i hak LL w trakcie pozycji (`user-returned`);
- tylko skrypt pisze `foreground.lock`; procesy potomne dostają `MS_FOREGROUND_LOCK_OWNER`, a reguła o locku w `AGENTS.md` to opisuje;
- źródła wyniku L5 (AD-22, 2026-12-03): pozycję `desktop:<klasa>` skrypt ocenia z TRX biegu `dotnet test --filter "Category=Desktop"` (każdy test klasy i każdy wiersz teorii ma `Passed`), a pozycję `desktop:check-checks-module#<przypadek>` z linii `CASE` biegu samych przypadków pulpitu (`check-checks-module.ps1 -DesktopOnly`; `check-checks-module.ps1` nie deklaruje `$Steps`). Przełącznik `-DesktopOnly` dodaje ta epika; `-NoDesktop` z epic-mapa-pokrycia zostaje jego odwrotnością;
- mutex bramki (AD-21, 2026-12-03): na czas pozycji L5 skrypt bierze `Local\MediaStation.Gate`, bo testy `Desktop` i przypadki pulpitu używają tych samych plików co bramka; gdy bramka Leada trzyma mutex, L5 czeka, a po limicie wynik pozycji to `could-not-run` (nie FAIL);
- werdykt `report.json` i wiersz `LIVE-RUN <verdict> <path>`; pole `excluded` mapy zastępuje ręczne wykluczenie znanego czerwonego kroku w regule „live check with a known red step”;
- opis flow w `fp-epic-lead` i `fp-lead-core`: ticket naprawczy w tej samej epice dla każdej regresji, ponowienie `could-not-run` (najwyżej 3 próby, potem `[status] needs-user`), sygnał stopu C5 liczony z `Notes` epiki, odbiór epiki dopiero po zielonym biegu na SHA ostatniego scalenia.

## Outcome

Użytkownik ma wolny komputer w czasie budowy ticketów, a żywe checki biegną raz na epikę, gdy nikt nie używa komputera; sygnałem są R3, R4 i R5 inicjatywy.

## Done when

1. `fp-lead-core` i `fp-epic-lead` opisują żywy bieg raz na epikę, ticket naprawczy z testem albo wpisem live-only i sygnał stopu; zapis builda ticketu nie ma żywego checku (R3, R5, R12).
2. `tools/live-run.ps1` nie startuje, gdy `Get-IdleVerdict` widzi użytkownika, a wynik jest w logu biegu; test sprawdzenia bezczynności jest w bramce (R4).
3. Przełącznik `live_run` istnieje, `live_checks` w starym znaczeniu zniknął, a `foreground.lock` pisze tylko skrypt biegu z `MS_FOREGROUND_LOCK_OWNER` dla dzieci.
4. Pole `excluded` mapy zastępuje ręczne wykluczenie w `AGENTS.md`.
5. Wynik pozycji `desktop:<klasa>` pochodzi z TRX `Category=Desktop`, a `desktop:check-checks-module#<przypadek>` z linii `CASE` biegu `-DesktopOnly`; żaden z nich nie czeka na linię `STEP`. Test (L0–L4, bez pulpitu) sprawdza na fałszywych wynikach, że brak testu klasy albo przypadku daje `could-not-run`, a nie `pass`.
6. Skrypt biegu bierze mutex `Local\MediaStation.Gate` na czas pozycji L5; test na drugim procesie, który trzyma mutex, pokazuje `could-not-run` po limicie.

## Boundaries

Skrypt biegu (w tym źródła L5, mutex i przełącznik `-DesktopOnly` w `check-checks-module.ps1`), flow w dwóch skillach, `AGENTS.md` (reguły o locku i przełączniku), `_bmad/custom/fp-lead-core.toml`. Nie: sonda i pomiar ekranów (epic-nocna-sonda-dryfu), testy luk (epic-luki-mapy). Włączenie `live_run` robi użytkownik, nie agent.

## References

- parent — `_bmad-output/initiative-headless-tests/initiative-headless-tests.md`, R3, R4, R5, R12, C5, C6, Notes (c)
- architecture — `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`, AD-21, AD-22

## Notes

- Open question (użytkownik): włączenie przełącznika `live_run`. Decyzja użytkownika, nie agenta; przed pierwszym żywym biegiem. Agent zostawia przełącznik wyłączony.
- Open question (użytkownik): ustawienia nocy na ALDER (sen, wygaszacz, blokada). Dotyczy sondy i żywego biegu bez nadzoru.
- Open question (użytkownik, właściciel: planowanie): zalogowany profil Netflixa na ALDER przed pierwszym żywym biegiem.
- Decision (2026-12-02 (auto), Sofia): ticket zmieniający `AGENTS.md` i `fp-lead-core.toml` sprawdza najpierw cudze niezacommitowane zmiany tych plików.
- Decision (2026-12-02 (auto), Sofia, z retro `epic-granica-zywego-checku`, A4): przy cięciu tej epiki ticket (albo ticket pierwszy) wymienia każde miejsce, z którego Lead albo etap pisze brief i które mówi regułę o żywych checkach: `AGENTS.md` (reguła o przełączniku), `.agents/skills/fp-lead-core/references/sessions.md`, `.agents/skills/fp-lead-core/customize.toml`, komentarze `live_checks` w `_bmad/custom/fp-lead-core.toml`, `.agents/skills/fp-ticket-lead/SKILL.md`, `.agents/skills/fp-verification/SKILL.md` i `fp-epic-lead`. Reguła jest dziś w kilku miejscach naraz (duplication map retro); zmiana granicy musi dotknąć każdego z nich. Epika nie ma jeszcze `tickets.toml`, więc Sofia zamienia tę uwagę w wpis przy cięciu.
- Decision (2026-12-03 (auto), Sofia, po aktualizacji AD-21 i AD-22 przez Winstona, commit 0f2e4f2): L5 ma własne źródła wyniku, bo `check-checks-module.ps1` nie ma `$Steps`, a klasy `Desktop` nie mają kroków w ogóle; to ta epika, nie mapy, dodaje `-DesktopOnly`. Pozycje `desktop:` powstają w mapie (epic-mapa-pokrycia), a ich ocenę robi skrypt biegu. Mutex bramki bierze skrypt biegu, nie `Get-IdleVerdict`; sama bramka (AD-20) nie czyta żadnego przełącznika.
- Decision (2026-12-03 (auto), Sofia): ta epika nie zmienia kroków istniejących checków. Nazwanie ich (`$Steps`, `STEP`) zrobiła epic-mapa-pokrycia; skrypt biegu tylko czyta linie `STEP`.
- Decision (2026-12-06 (auto), Sofia, z Open item 2 Winstona po epic-mapa-pokrycia, AD-20 i AD-22): cztery prace tej epiki, wszystkie przed pierwszym `live_run = true`. (1) Powód `NOT-APPLICABLE` i `COULD-NOT-RUN` jest obowiązkowy w module `MediaStation.Checks.psm1`: pusty powód to błąd, nie wynik; skrypt biegu ocenia pozycję bez powodu jako `fail` (seed `no-reason`, bez ponowień AD-21); wspólny `Get-StopReason` zastępuje 7 kopii w checkach (DW-450, DW-452). (2) Pole `run` mapy jest listą wywołań (pozycja wspólna dla trybów dostaje listę; zmiana schematu i testu mapy), a `check-osk-netflix.ps1` dzieli trzy scenariusze `-Target` na osobne wywołania `run` (DW-449). (3) Skrypt biegu ocenia według zasady „jeden bieg na wywołanie `run`, nie na check”: pozycję ocenia się tylko z wywołań jej `run`, lista daje wynik najgorszy, wywołanie z samymi `needsPerson` nie biegnie (DW-436, DW-441, DW-449). (4) Przy cięciu epiki te cztery prace dostają wpisy w `tickets.toml` przed ticketami przełącznika `live_run`.
- Open question (Initiative Lead, 2026-12-06 (auto), Sofia): trzy ADR zaproponowane w retro epic-mapa-pokrycia nie są napisane (`tools/adr-live-checks-have-no-io-seam.md`, `tools/adr-steps-guard-lives-in-the-map-test.md`, `tools/adr-check-reads-the-coverage-map-at-run-time.md`). Rozstrzygnąć na inception tej epiki: napisać, albo uznać, że AD-22 już je niesie (jego tekst po 2026-12-06 zawiera strażnika kroków w teście mapy i mapę czytaną przez `check-netflix-dpad`).
- Decision (2026-12-11 (auto), Sofia, cięcie; maszyna ALDER; master `6ce7fd2e`): 21 wpisów w `tickets/tickets.toml`, `refined: true`. Kolejność: cztery prace z Notes z 2026-12-06 najpierw (wpisy 1-8: powód obowiązkowy i `Get-StopReason` 1-3; `run` jako lista i podział `check-osk-netflix` 4-5; jeden bieg na wywołanie 6; pole `excluded` 7; raport 8), potem sprawdzenie bezczynności, lock, `-DesktopOnly`, źródła L5, mutex i start skryptu (9-17), na końcu przełącznik `live_run` (18), flow w skillach (19), `AGENTS.md` (20) i zamknięcie (21). Tracer bullet: wpis 1 (reguła powodu w module, którą czytają checki i skrypt biegu). Osobny „Refactor sweep” odrzucony: wpis 21 zbiera odroczenia.
- Decision (2026-12-11 (auto), Sofia, wpisy DW z właścicielem tej epiki): w epice DW-450, DW-452 (część „tekst zatrzymania na powód” i brakujące kroki), DW-449, DW-436, DW-441, DW-432 (decyzja: duplikat pięciu checków browserhosta i fazy `e2e` przyjęty), DW-437, DW-439 (część: wykluczenie całego kroku; prefiks podkroku nie powstaje), DW-453, DW-442, DW-467, DW-476. DW-448 tylko wtedy, gdy któryś wpis zmienia `tools/run-gates.ps1`. Bez ticketu zostają (decyzja Epic Leada z 2026-12-05, retro epic-mapa-pokrycia E2; AD-22 ocenia je jako `could-not-run no-step-line`, a poprawka każdego zmienia kod wyjścia albo to, co check sprawdza): DW-431, DW-433, DW-435, DW-440, DW-444, DW-451; pierwszy żywy bieg pokaże, czy któryś trzeba podnieść do ticketu naprawczego. DW-468 i DW-469 należą do epic-nocna-sonda-dryfu.
- Decision (2026-12-11 (auto), Sofia, trzy ADR z retro epic-mapa-pokrycia): AD-22 niesie „strażnika kroków w teście mapy” (akapit „Protokół kroków”) i „check czyta mapę w czasie biegu” (pole `excluded` i `check-netflix-dpad`), więc `tools/adr-steps-guard-lives-in-the-map-test.md` i `tools/adr-check-reads-the-coverage-map-at-run-time.md` nie powstają. Decyzji „żywe checki nie mają szwu `-Io`” AD-22 ani AD-20 nie niosą; brak to prośba do Winstona (przez Initiative Leada), ADR `tools/adr-live-checks-have-no-io-seam.md` nie powstaje bez niej. To zamyka Open question z 2026-12-06.
- Decision (2026-12-11 (auto), Sofia, A4 z retro epic-granica-zywego-checku): wpis 18 wymienia każde miejsce, z którego Lead albo etap pisze brief i które mówi regułę o żywych checkach (lista z `git grep` z 2026-12-11 jest dłuższa niż lista z Notes z 2026-12-02: dochodzą `fp-lead-core/SKILL.md`, `references/review.md`, `scripts/tests/test_classify_merge.py`, `fp-program-lead` i jego `program-queue.md`, `fp-acceptance`, `bmod-fp/help/help.md`, `_bmad/custom/bmad-build.toml`, `bmad-build-auto.toml`, `fp-verification.toml`). Wpis 18 sprawdza listę na swoim `master`.
- Decision (2026-12-11 (auto), Sofia, `excluded` i `needsPerson`): dozwolone tylko przy `live-only` i `gap` (wpis 7), bo `excluded` przy `covered` ukryłby regresję, którą ma pokazać żywy bieg. AD-22 tego nie mówi wprost.
- Decision (2026-12-11 (auto), Sofia, lock): `tools/pause-measure.ps1` przestaje pisać `foreground.lock` (wpis 12), zgodnie z AD-21; jego przepisanie na pozycję skryptu należy do epic-nocna-sonda-dryfu.
- Decision (2026-12-11 (auto), Sofia, odmowa bez skryptu): wpis 13 wykonuje AD-21 („Tylko przez skrypt”: `could-not-run not-under-runner`, wyjątek `-Manual` dla człowieka) w jednym punkcie modułu. Skutek: odbiór użytkownika uruchamia checki z `-Manual`.
- Open question (użytkownik): niezacommitowana zmiana `live_checks = true` w `_bmad/custom/fp-lead-core.toml` w głównym checkoucie nie jest decyzją agenta. Wpis 18 usuwa stare znaczenie `live_checks` i dodaje `live_run = false`; zmiana przełącznika jest decyzją użytkownika (AGENTS.md), więc użytkownik rozstrzyga ten plik przed scaleniem wpisu 18.
- Open question (Winston, przez Initiative Leada, bez edycji architektury): (a) AD-19 mówi, że żywe checki przekazują `__COMPAT_LAYER`; po wpisie 9 to nieaktualne. (b) AD-22: `excluded` i `needsPerson` tylko przy `live-only` i `gap`; powód `user-returned`, `not-under-runner`, `no-test` i `gate-mutex` w `$script:StepReasons` (wpisy 11, 13, 15, 16; wpisy używają powodów z listy, gdy się da, i zgłaszają brakujący). (c) Brak decyzji „żywe checki nie mają szwu `-Io`”. (d) AD-21: wyjątek `-Manual` i los `pause-measure.ps1` bez zapisu locka.
- Decision (2026-12-11 (auto), Program Lead przez Initiative Leada): (1) Tickety 6.18 (MED-130) i 6.19 (MED-131) należą do warstwy agentów (skille fp-*, `_bmad/custom/`, `AGENTS.md`); Ticket Lead ich nie buduje. Gdy ich `after` jest spełnione, Epic Lead wysyła każdy do Program Leada jako `process: <treść ticketu + verify + ścieżki>`, a Program Lead kieruje go do Process Leada. Epic Lead oznacza ticket `done` po handoffie Process Leada (linia `Process: <slug>` z SHA, trailer merge albo wiersz trackera) i wpisuje go do retro. 6.18 czeka na MED-129, 6.19 na MED-130. (2) 6.18 zmienia przełącznik `_bmad/custom/fp-lead-core.toml`, czyli decyzję użytkownika: Epic Lead nie wysyła 6.18, dopóki Program Lead nie przyśle linii „użytkownik rozstrzygnął live_checks”. Pozostałe tickety (6.13 i dalsze) budują się bez tego, w kolejności `after`. (3) Po scaleniu 6.13 (`could-not-run not-under-runner`, `-Manual`) Epic Lead wysyła Program Leadowi linię `process:` o `fp-acceptance` (odbiór uruchamia checki z `-Manual`). (4) Build epiki startuje na „go” Program Leada po zamknięciu epiki 5; żadnego żywego biegu przed decyzją użytkownika o `live_run`.
