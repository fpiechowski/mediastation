---
title: 'Flow w fp-epic-lead i fp-lead-core: żywy bieg raz na epikę, ticket naprawczy, ponowienie, sygnał stopu C5, odbiór po zielonym biegu'
type: process
ticket: '19'
created: '2026-12-21'
status: done
baseline_revision: '29e6821770cb0befe51cfba90870e51889efd3c3'
route: process
branch: 'doc/process-live-run-flow'
---

# 6.19 (MED-131): flow żywego biegu w skillach Leadów

Zbudował Smithy (`bmad-toolsmith`) na prośbę `process:` od Process Leada (`bb3a9211`), 2026-12-21, maszyna **ALDER** (`ALDER`, płyta `B760 Pro RS/D4`). Przed zmianą: `git status` w worktree czysty; w głównym checkoucie brak niezacommitowanych zmian `AGENTS.md`, `_bmad/custom/fp-lead-core.toml` i `.agents/skills` (`git status --short` pusty). Punkt wyjścia: plan 6.18 (`4a63952e`) i jego Open „wpis 19 nie jest tu zmieniany”; zasady z AD-21 („Kto woła skrypt”, „`could-not-run` i ponowienie”) i AD-22 („Raport”, „Regresja i sygnał stopu”, „Powody od 6.22”). Reguła „żaden build ticketu nie ma żywego checku” jest już od 6.18 w `AGENTS.md`, `fp-ticket-lead` i nadpisaniach build; ten wpis jej nie powtarza, tylko na nią wskazuje.

## Decyzje (auto)

- 2026-12-21 (auto), Smithy: cały flow stoi w jednym miejscu, w nowym pliku `.agents/skills/fp-lead-core/references/live-run.md` (jak `ticket-builds.md`: plik czyta Lead, który go potrzebuje, a jego skill podaje wartości `<trigger>`, `<scope>`, `<notes>`, `<repairs>`). `fp-epic-lead`, `fp-backlog-lead`, `fp-initiative-lead` i tabela zakresów w `fp-lead-core/SKILL.md` tylko na niego wskazują.
- 2026-12-21 (auto), Smithy: Lead woła skrypt także przy `live_run = false`. Skrypt sam czyta przełącznik (AD-21 „Przełączniki”) i odmawia w kilka sekund (`REFUSED live-run-off`, nic nie startuje); Lead zapisuje to jako `verdict not-applicable (live run off)` i nie ponawia. Dzięki temu Lead nie czyta przełącznika w miejscu skryptu, a ten sam flow działa po włączeniu `live_run`.
- 2026-12-21 (auto), Smithy: lista ponawianych powodów to lista AD-21 (`busy`, `locked`, `limit`, `no-session`, `no-profile`, `foreground-refused`) plus `user-returned` i `lock`. Oba to stan maszyny, który mija (człowiek wrócił; `foreground.lock` trzyma inny bieg), a ticket naprawczy nic by tu nie zmienił. Limit 3 prób na jeden `sha` nadal chroni przed blokadą bez końca. AD-21 ich nie wymienia: Open dla Winstona.
- 2026-12-21 (auto), Smithy: `could-not-run` z powodem spoza tej listy (`no-build`, `no-step-line`, `no-test`, `skipped`) to wada skryptu, checku albo mapy, jak `fail`: ticket naprawczy, bez ponowienia (AD-22 mówi to wprost dla `no-build` i `no-reason`).
- 2026-12-21 (auto), Smithy: bieg idzie w tle z najdłuższym limitem narzędzia powłoki; brak linii `LIVE-RUN` (limit albo koniec sesji) to próba `could-not-run`, ponawiana jak `busy`. Ponowienie po `schedule_wakeup` za 1 h.
- 2026-12-21 (auto), Smithy: ticket naprawczy ma `description` zaczynające się od `Repair of live run <runId>, item <id>:`. Ten znacznik pozwala policzyć buildy naprawcze i powroty `id` (C5) jednym `git grep`, także między epikami (Initiative Lead).
- 2026-12-21 (auto), Smithy: Backlog Lead zapisuje biegi w swoim pliku stanu i w briefie planu odbioru, a delegat odbioru kopiuje je do `Notes` planu. AD-22 mówi „`Notes` planu `fp-acceptance`”, ale plan powstaje dopiero po biegu.
- 2026-12-21 (auto), Smithy: „Done” biegu sprawdza się z drzewa: ostatni wpis jest `green` na `sha`, który zawiera ostatnie scalenie zakresu (`git merge-base --is-ancestor`), albo jest wpisem `live run off` po tym scaleniu. Ta sama reguła po remediacji z retro (scalenie remediacji przesuwa ostatnie scalenie, więc bieg idzie jeszcze raz przed handoffem).

## Lista miejsc

| Plik | Co się zmieniło |
|---|---|
| `.agents/skills/fp-lead-core/references/live-run.md` (nowy) | Cały flow: wywołanie `tools/live-run.ps1 -Trigger <trigger> -Scope <scope>` tylko z głównego checkoutu, w tle; odczyt `LIVE-RUN` i `report.json`; zapis każdej próby w `<notes>` (data, `runId`, `sha`, `verdict`, `id` porażek, `(auto)`) z commitem po ścieżce; `live run off`; ticket naprawczy na każdą wadę z testem L0–L4 albo `live-only` z powodem; ponowienie stanu maszyny najwyżej 3 razy, potem `[status] needs-user` z `id` i powodami; „Done” na SHA ostatniego scalenia; cytat `runId` w retro i handoffie odbioru; sygnał stopu C5 (powrót `id`, czwarty build naprawczy) i liczenie powrotów między epikami przez Initiative Leada. |
| `.agents/skills/fp-epic-lead/SKILL.md` | Faza 3 to „żywy bieg i retrospektywa”: po ostatnim scaleniu Epic Lead czyta `live-run.md` i robi bieg z wartościami epiki, retro startuje dopiero po jego „Done” i cytuje `runId`; warunek końca fazy obejmuje „Done” po ostatnim scaleniu remediacji; handoff podaje ostatni wpis biegu i tickety naprawcze; zdanie o wyniku epiki wymienia bieg. |
| `.agents/skills/fp-lead-core/SKILL.md` | Tabela „The scopes”: Epic Lead i Backlog Lead „runs its live run” (Epic Lead z odsyłaczem do `references/live-run.md`). |
| `.agents/skills/fp-backlog-lead/SKILL.md` | Jedno zdanie w „Acceptance”: przed `references/acceptance.md` bieg backlogu według `live-run.md`, z wartościami backlogu; regresje idą do backlogu i są budowane w tym biegu. |
| `.agents/skills/fp-initiative-lead/SKILL.md` | Jedno zdanie w kroku 1: przy każdym handoffie Epic Leada liczy powroty `id` między epikami i pyta użytkownika (odsyłacz do „The stop signal (C5)”). W kroku 4 punkt dowodu dostał `runId` ostatniego biegu (albo `live run off`), bo to jest handoff odbioru z AD-22 — jedna fraza ponad „jedno zdanie” wpisu. |

Bez zmian: `ticket-builds.md`, `sessions.md`, `review.md`, `fp-ticket-lead`, nadpisania build (reguła „bez żywego checku w buildzie ticketu” jest tam od 6.18); `_bmad/custom/fp-lead-core.toml`, `live_run`, `workflow.routes` i żaden przełącznik.

## Verification

Maszyna: ALDER.

1. Test treści (grep, `git grep --untracked -n -o` na plikach skilli): `live-run.md:11` `tools/live-run.ps1 -Trigger <trigger> -Scope <scope>` (raz na epikę po ostatnim scaleniu i przed retro: `fp-epic-lead/SKILL.md:30` „When every ticket is merged, read `{core}/references/live-run.md` … When its "Done" holds, a delegate runs `bmad-retrospective -H`”); ticket naprawczy z testem albo `live-only`: `live-run.md:28` `Repair of live run <runId>, item <id>` i „adds an L0–L4 test and sets the item to `covered`, or keeps it `live-only`”; 3 próby i `[status] needs-user`: `live-run.md:29`; zapis biegu w `Notes`: `live-run.md:17` `Record each attempt in <notes>` i `fp-epic-lead/SKILL.md:30` (`<notes>` = `## Notes` epiki); C5: `live-run.md:37` `The stop signal (C5)`, `fp-initiative-lead/SKILL.md:25`; odbiór po zielonym biegu na SHA ostatniego scalenia: `live-run.md:35` `merge-base --is-ancestor <last merge sha> <sha>` i `cite the runId`; `live run off`: `live-run.md:21`. Odsyłacze: `fp-backlog-lead/SKILL.md:49`, `fp-epic-lead/SKILL.md:30`, `fp-initiative-lead/SKILL.md:25`, `fp-lead-core/SKILL.md:23`. — pass
2. Żaden brief etapu ticketu nie ma żywego checku: `git grep -n -E "live-run\.ps1|tools/check-\*"` w `fp-ticket-lead`, `fp-verification`, `_bmad/custom/bmad-build-auto.toml`, `bmad-build.toml`, `fp-verification.toml`, `review.md`, `ticket-builds.md`, `sessions.md` daje tylko zakazy („No ticket build runs a live check”, „Live checks run only in the live run”, `not-applicable` z powodem `live checks off`). Spójne z 6.18. — pass
3. `cd .agents/skills/fp-lead-core/scripts/tests; uv run --no-project python -m unittest discover -s . -p "test_*.py"` → `Ran 140 tests`, `OK` (exit 0). Bramka raz, na końcu, razem z 6.20, z korzenia worktree na `88cb7a63` (6.19 `2fb981ea` + 6.20 `88cb7a63` na `master` `29e68217`; `git merge master` → `Already up to date`): `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 6.19-20` (log `%TEMP%\mediastation-briefs\6.19-20-merge-gate.log`) → exit 0, `DOTNET passed=6441 failed=0 skipped=0 desktopExcluded=110`, `RUNNER dotnet passed=3813`, `vitest passed=2476`, `vitest-edge passed=112`, `node passed=175`, `selftest passed=5334`, `check passed=1836 failed=0 skipped=16`, `DOTNET-SDK version=10.0.402`, `MAP covered=33 live-only=252 gap=0`, `GATE PASS`; jeden bieg, bez czerwieni. — pass
4. Wpis samodzielny jako linia `process:`: tekst, `verify` i ścieżki wystarczyły; `tools/live-run.ps1` (6.17) i `live_run` (6.18) są na `master` `29e68217`. — pass

Żywe pozycje: brak; bieg żywy nie był uruchamiany (`not-applicable`, powód `live checks off`).

## Soczewki

- **Architektura:** AD-21 „Kto woła skrypt” (Epic Lead raz na epikę po ostatnim scaleniu, przed retro; Backlog Lead przed planem odbioru), „Tylko przez skrypt”, „Przełączniki” (Lead nie czyta `live_run`), AD-22 „Raport” (pola `report.json`, linia `LIVE-RUN`, kody 0/1/2) i „Regresja i sygnał stopu”. Dwa odstępstwa jako decyzje (auto) i Open dla Winstona: `user-returned` i `lock` ponawiane; zapis biegów backlogu przed powstaniem planu.
- **Determinizm:** każdy warunek sprawdza się z drzewa, nie z pamięci: wpisy w `Notes` (jedna linia o stałym kształcie), `git merge-base --is-ancestor` dla „Done”, licznik prób na jeden `sha`, znacznik `Repair of live run` dla C5. Lista powodów jest zamknięta: każdy powód ma jedną akcję (napraw, ponów, nie blokuje).
- **Leanness:** jeden nowy plik (~50 linii) czytany tylko w fazie 3 i przez Backlog Leada; skille Leadów dostały po zdaniu z odsyłaczem. Brak nowego klucza, skryptu i zmiany `customize.toml`.
- **Duplikacja reguł `fp-*`:** reguła flow jest raz, w `live-run.md`; `fp-epic-lead`, `fp-backlog-lead`, `fp-initiative-lead` i `fp-lead-core/SKILL.md` podają tylko wartości i odsyłacz. Reguła „bez żywego checku w buildzie ticketu” zostaje tam, gdzie zostawiło ją 6.18 (`live-run.md` na nią wskazuje).

## Open

- process: `.agents/skills/bmod-fp/help/help.md:12` (opis `fp-epic-lead`) nie wymienia żywego biegu ani ticketów naprawczych; plik spoza listy plików wpisu, więc bez zmiany.
- Winston (przez Initiative Leada): AD-21 „`could-not-run` i ponowienie” nie wymienia `user-returned` i `lock` (decyzja (auto) wyżej je ponawia); AD-22 „Regresja i sygnał stopu” każe Backlog Leadowi pisać do `Notes` planu odbioru, który powstaje po biegu.
