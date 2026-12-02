---
type: epic
tracker_id: "MED-17"
remote: "nimbalyst://MED-17"
tracker_status: backlog
title: "Edge headless nie jest żywym checkiem"
parent: initiative-headless-tests
covers: [R3]
after: []
assignee: ""
refined: true
risk: low
---

# Edge headless nie jest żywym checkiem

## Description

Od 2026-11-29 `AGENTS.md` zabrania sesjom agentów uruchamiać Edge, a żywe checki są wyłączone. Testy L3 i L4 (AD-18, AD-19) startują Edge z `--headless=new` na fixture'ach, bez konta i bez foregroundu. Ta epika dopisuje w `AGENTS.md` („Acceptance and verification”) i w `fp-lead-core`, że taki Edge nie jest żywym checkiem, a zdanie „launches the app or Edge” go nie obejmuje.

## Outcome

Ticket z testem L3 nie łamie przełącznika żywych checków; sygnałem jest R3 inicjatywy.

## Done when

1. `AGENTS.md` i `fp-lead-core` mówią, że headless Edge na L3 i L4 (fixture, bez konta, bez foregroundu) nie jest żywym checkiem i że sesja może go uruchomić także przy wyłączonych żywych checkach.
2. Ta sama reguła nie obejmuje Edge z oknem, `account-read` ani `account-manual`: te zostają żywym biegiem (AD-18, AD-19).

## Boundaries

Tylko dwa dokumenty instrukcji: `AGENTS.md` i skill `fp-lead-core` (moduł `fp`). Bez kodu produktu i bez nowego przełącznika (to epic-zywy-bieg-raz-na-epike). Epika jest pierwsza, bo żaden ticket L3 nie może ruszyć przed nią.

## References

- parent — `_bmad-output/initiative-headless-tests/initiative-headless-tests.md`, R3, C6
- architecture — `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`, AD-18, AD-19

## Notes

- Decision (2026-12-02 (auto), Sofia): epika jest osobna i pierwsza, bo prośba Initiative Leada wymaga tej zmiany przed pierwszym ticketem L3; zmiana `AGENTS.md` i `fp-lead-core` to ticket, nie edycja przy cięciu.
- `AGENTS.md` ma dziś niezacommitowane zmiany spoza tego cięcia; ticket sprawdza je przed edycją (pliki, których nie stworzył agent tego biegu, są sprawą użytkownika).
- Decision (2026-12-02 (auto), Sofia, cięcie): dwa tickety w tej kolejności: 1 `AGENTS.md`, 2 `fp-lead-core` (`sessions.md`, `customize.toml`) i komentarz w `_bmad/custom/fp-lead-core.toml`; tracer bullet to ticket 1, bo ustala brzmienie reguły. Skill jest śledzony w `.agents/skills/fp-lead-core/`, a `.claude/skills/fp-lead-core` to junction do niego.
- Decision (2026-12-02 (auto), Sofia, refine): epika nie potrzebuje nic przed ticketami; reguła pochodzi z AD-18..AD-23 i z commitu c6bd7dd. Epika dziedziczy R3 inicjatywy.
- Poza granicą (do decyzji Initiative Leada): `fp-ticket-lead/SKILL.md` (linia 21) i `fp-verification/SKILL.md` (linia 20) mówią „no Edge” bez wyjątku.
