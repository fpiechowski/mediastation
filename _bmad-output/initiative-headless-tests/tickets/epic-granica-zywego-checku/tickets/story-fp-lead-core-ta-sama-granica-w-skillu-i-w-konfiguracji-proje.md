---
id: 2
type: story
title: "fp-lead-core: ta sama granica w skillu i w konfiguracji projektu"
parent: epic-granica-zywego-checku
after: [1]
hitl: false
risk: low
tracker_id: "MED-25"
remote: "nimbalyst://MED-25"
tracker_status: done
---

# fp-lead-core: ta sama granica w skillu i w konfiguracji projektu

## Description

Wprowadza tę samą regułę, co ticket 1, w miejscach, gdzie `fp-lead-core` i konfiguracja projektu mówią „no Edge” przy wyłączonych żywych checkach: `.agents/skills/fp-lead-core/references/sessions.md` (linia `Live checks: off` w briefie, punkt 35), `.agents/skills/fp-lead-core/customize.toml` (komentarz `live_checks`, linie ok. 41–47) i `_bmad/custom/fp-lead-core.toml` (komentarz `live_checks`, linie ok. 14–20). Linia `Live checks: off` ma po zmianie mówić, że headless Edge L3/L4 na fixture'ach (bez konta, bez foregroundu) jest dozwolony, a Edge z oknem, `account-read` i `account-manual` nie. Źródło skilla jest śledzone w `.agents/skills/fp-lead-core/` (`.claude/skills/fp-lead-core` to junction do niego); edytuje się tam. Nie rusza innych śledzonych zmian w `.agents/skills/*` (cudze zmiany: sprawdzić `git status --short .agents _bmad/custom` przed edycją). Sama wartość `live_checks` i jej semantyka nie zmieniają się (nowy przełącznik to epic-zywy-bieg-raz-na-epike).
Decision (2026-12-02 (auto), Sofia): `fp-ticket-lead/SKILL.md` (linia 21: „no stage runs the app, Edge…”) i `fp-verification/SKILL.md` (linia 20) mają to samo sformułowanie, ale leżą poza granicą epiki (tylko `AGENTS.md` i `fp-lead-core`). Ticket ich nie zmienia; handoff zgłasza je w `Open`, a ticket Lead spoza tej epiki decyduje o follow-upie.
Decision (2026-12-02 (auto), Sofia): ticket 2 czeka na ticket 1, żeby użyć tego samego brzmienia reguły.
Decision (2026-12-02 (auto), Epic Lead): ticket 1 scalony (aa3540e). Dwa odroczone, niskie ustalenia planu 1.1 (poprawka brzmienia STE; jawne warunki wyjątku: tymczasowy profil i port, tylko headless) odrzucone: wyjątek w `AGENTS.md:49` już mówi o fixture'ach, braku konta i foregroundzie, a ticket 2 nie edytuje `AGENTS.md`. Brzmienie ticketu 2 bierze się z `AGENTS.md:49` w `master`.

## Requirements

Verify: (1) `grep -n -i "headless" .agents/skills/fp-lead-core/references/sessions.md .agents/skills/fp-lead-core/customize.toml _bmad/custom/fp-lead-core.toml` pokazuje regułę w trzech plikach. (2) Linia `Live checks: off` w `sessions.md` nadal zakazuje `tools/check-*`, aplikacji, Edge z oknem i konta Netflix, a dopuszcza headless Edge L3/L4. (3) Brzmienie zgadza się z `AGENTS.md` (ticket 1). (4) `git diff --stat` pokazuje tylko te trzy pliki. Punkty wymagające żywego biegu: `not-applicable`, powód `live checks off`; weryfikacja przez czytanie i grep.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-granica-zywego-checku/epic-granica-zywego-checku.md
