---
id: 1
type: story
title: "fp-ticket-lead i fp-verification: ta sama granica żywego checku co AGENTS.md"
parent: epic-bramka-i-ci
after: []
hitl: false
risk: low
tracker_id: "MED-26"
remote: "nimbalyst://MED-26"
tracker_status: backlog
---

# fp-ticket-lead i fp-verification: ta sama granica żywego checku co AGENTS.md

## Description

Retro epiki epic-granica-zywego-checku, A1 (pierwszy w kolejności). `fp-ticket-lead/SKILL.md` (linia 21, punkt `{workflow.live_checks}`) i `fp-verification/SKILL.md` (linia 20, punkt „You run it”) mówią, że przy wyłączonych żywych checkach etap nie uruchamia „the app, Edge” ani „a test that needs the desktop”. Ticket zmienia oba zdania na brzmienie z `AGENTS.md:49` i z `.agents/skills/fp-lead-core/references/sessions.md:35`: Edge z `--headless=new` w testach L3 i L4 na fixture'ach nie jest żywym checkiem (AD-18, AD-19), bez konta i bez foregroundu; Edge z oknem, `account-read` i `account-manual` zostają żywym biegiem; fraza „a test that needs the desktop” nie obejmuje headless Edge (testy `Desktop` otwierają okno albo aplikację, biorą foreground). Tekst po angielsku (dokumentacja), styl STE.
Gdzie leży zmiana: `.claude/` jest w `.gitignore` (linia 16; `git check-ignore -v .claude/skills/fp-ticket-lead/SKILL.md` to potwierdza), a `.claude/skills/*` to junction do śledzonego `.agents/skills/*`. Ticket edytuje i commituje `.agents/skills/fp-ticket-lead/SKILL.md` i `.agents/skills/fp-verification/SKILL.md`, po ścieżce. Przed edycją: `git status --short .agents`; cudzych zmian w `.agents/skills/*` nie rusza (na 2026-12-02 tych dwóch plików nikt nie zmienia). Numery linii mogą się przesunąć: szuka się po treści.
Decision (2026-12-02 (auto), Sofia): ticket jest pierwszy, bo retro 1 uznało rozbieżność skilli za wadę do domknięcia przed pierwszym ticketem L3. Nie zmienia `AGENTS.md` ani `fp-lead-core` (są już zgodne).

## Requirements

Verify: (1) `grep -n -i "headless" .agents/skills/fp-ticket-lead/SKILL.md .agents/skills/fp-verification/SKILL.md` pokazuje wyjątek w obu plikach, z warunkami: fixture'y, bez konta, bez foregroundu, L3 i L4. (2) Oba pliki nadal zakazują `tools/check-*` (poza `-SelfTest`), aplikacji, Edge z oknem, `account-read`, `account-manual` i konta Netflix. (3) Fraza „a test that needs the desktop” ma w obu plikach opis (okno, aplikacja, foreground) i nie obejmuje headless Edge. (4) Brzmienie zgadza się z `AGENTS.md:49`. (5) `git check-ignore -v .claude/skills/fp-ticket-lead/SKILL.md` wskazuje `.gitignore:16`, a `git diff --stat` pokazuje tylko dwa pliki w `.agents/skills/`. Punkty wymagające żywego biegu: `not-applicable`, powód `live checks off`; weryfikacja przez czytanie i grep.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/epic-bramka-i-ci.md
