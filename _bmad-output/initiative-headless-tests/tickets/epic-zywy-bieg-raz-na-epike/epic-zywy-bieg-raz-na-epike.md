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
refined: false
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
