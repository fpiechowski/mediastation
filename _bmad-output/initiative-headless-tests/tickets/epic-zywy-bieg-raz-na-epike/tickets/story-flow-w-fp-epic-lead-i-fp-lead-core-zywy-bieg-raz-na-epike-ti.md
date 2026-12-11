---
id: 19
type: story
title: "Flow w fp-epic-lead i fp-lead-core: żywy bieg raz na epikę, ticket naprawczy, ponowienie, sygnał stopu C5, odbiór po zielonym biegu"
parent: epic-zywy-bieg-raz-na-epike
covers: [R3, R5, R12]
after: ["MED-130"]
hitl: false
risk: medium
tracker_id: "MED-131"
remote: "nimbalyst://MED-131"
tracker_status: backlog
---

# Flow w fp-epic-lead i fp-lead-core: żywy bieg raz na epikę, ticket naprawczy, ponowienie, sygnał stopu C5, odbiór po zielonym biegu

## Description

Done when 1; R3, R5, R12; AD-21 („Kto woła skrypt”, „`could-not-run` i ponowienie”), AD-22 („Regresja i sygnał stopu”). Opis w `.agents/skills/fp-epic-lead/SKILL.md` (i jego `references`, jeśli są) oraz `.agents/skills/fp-lead-core` (SKILL i `references`): (a) Epic Lead woła `tools/live-run.ps1` raz na epikę, po ostatnim scaleniu ticketu, przed retrospektywą, z głównego checkoutu (AD-21: tylko przez skrypt, nigdy `tools/check-*` ręcznie); Backlog Lead raz na partię backlogu, przed planem `fp-acceptance`, a regresje idą do backlogu; (b) każda porażka daje ticket naprawczy w tej samej epice, który cytuje `id` pozycji; build naprawczy dodaje test L0-L4 i zmienia pozycję na `covered` albo zostawia ją `live-only` z powodem (wpis „tylko żywy check”); (c) `could-not-run` z powodem `busy`, `locked`, `limit`, `no-session` albo `no-profile` Lead ponawia w następnym oknie bezczynności (`schedule_wakeup`), najwyżej 3 próby, potem `[status] needs-user` z listą `id` i powodów; `not-applicable` (brak sprzętu) nie blokuje; `fail` z powodem `no-reason` jest błędem checku i nie jest ponawiany; (d) Epic Lead zapisuje każdy bieg w `Notes` epiki: data, `runId`, `sha`, `verdict`, `id` porażek, `(auto)`; sygnał stopu C5 liczy z tych wpisów: powroty tego samego `id` po naprawie (bez względu na status pozycji) i liczbę buildów naprawczych epiki po żywym biegu (więcej niż 3: stop); Initiative Lead liczy powroty `id` także między epikami i wtedy pyta użytkownika, czy żywe checki mają biec częściej (C5); (e) epika idzie do odbioru dopiero po zielonym biegu na SHA, który zawiera ostatnie scalenie epiki; retrospektywa i handoff odbioru cytują `runId`; ta reguła wiąże od `live_run = true`, a wcześniej Epic Lead zapisuje bieg jako `not-applicable` z powodem `live run off`. Granice epiki wymieniają dwa skille; Backlog Lead i Initiative Lead (zdanie o liczeniu C5) wymagają jednej linii w `fp-backlog-lead` i `fp-initiative-lead`: builder dopisuje tylko wskaźnik do tekstu w `fp-lead-core` (jedno zdanie na skill) albo zgłasza `process:` w handoffie, jeśli plik jest poza jego zakresem (Open w handoffie).
Pliki: `.agents/skills/fp-epic-lead/**`, `.agents/skills/fp-lead-core/**`, ewentualnie jedno zdanie w `fp-backlog-lead` i `fp-initiative-lead`.
Recheck przy epic 5: brak; sprawdź na swoim `master`, czy Process Lead nie zmienił tych plików (scal `master`).

## Requirements

Verify: (1) Test treści w repo (np. test skilla albo `grep` w planie z listą): `fp-epic-lead` i `fp-lead-core` zawierają wywołanie `tools/live-run.ps1` raz na epikę po ostatnim scaleniu i przed retro, ticket naprawczy z testem albo wpisem live-only, 3 próby ponowienia i `[status] needs-user`, zapis biegu w `Notes`, sygnał C5 i regułę odbioru po zielonym biegu na SHA ostatniego scalenia. (2) Żaden brief etapu ticketu nie ma żywego checku (spójne z wpisem 18). (3) Wspólny `verify` epiki (testy skilli `fp-lead-core`: `uv run` ich testów zielone).

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike.md
