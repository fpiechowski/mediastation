---
id: 18
type: story
title: "Przełącznik live_run (wyłączony): lista miejsc z regułą o żywych checkach i zniknięcie starego znaczenia live_checks"
parent: epic-zywy-bieg-raz-na-epike
covers: [R3, R12]
after: ["MED-129"]
hitl: false
risk: high
tracker_id: "MED-130"
remote: "nimbalyst://MED-130"
tracker_status: backlog
---

# Przełącznik live_run (wyłączony): lista miejsc z regułą o żywych checkach i zniknięcie starego znaczenia live_checks

## Description

Done when 1 i 3; AD-21 („Przełączniki”); A4 z retro epic-granica-zywego-checku i Notes epiki z 2026-12-02. Jeden commit, który dodaje `live_run = false` do `_bmad/custom/fp-lead-core.toml` (i do domyślnych w `.agents/skills/fp-lead-core/customize.toml`) i usuwa stare znaczenie `live_checks` (żywe pozycje i testy `Desktop` w buildzie ticketu, pełny `dotnet test` w `merge_checks`). Od tego commitu `merge_checks` to tylko skrypt bramki, a żywe pozycje planu ticketu są `not-applicable` z powodem `live checks off` zawsze (żaden build ticketu nie ma żywego checku; Ticket Lead nie uruchamia żadnego). Każdy plik, z którego Lead albo etap pisze brief i który mówi regułę, zmienia się w tym wpisie. Lista z dnia 2026-12-11 (grep `live_checks|live checks|live-check|live run` w `.agents/skills`, `_bmad/custom`, `AGENTS.md`; builder sprawdza ją na swoim `master` i dopisuje to, co znajdzie; pliki z listy z Notes z 2026-12-02 są wśród nich): `AGENTS.md` (reguły o przełączniku: akapit „Since 2026-11-29 live checks are off”, „Still the user's”), `_bmad/custom/fp-lead-core.toml` (komentarze `live_checks`, `merge_checks`, linia o `Category=Desktop`), `.agents/skills/fp-lead-core/customize.toml`, `.agents/skills/fp-lead-core/SKILL.md`, `.agents/skills/fp-lead-core/references/sessions.md` (linia `Live checks: off` w briefach), `references/ticket-builds.md`, `references/review.md`, `.agents/skills/fp-lead-core/scripts/tests/test_classify_merge.py` (przełączniki w teście klasyfikacji), `.agents/skills/fp-ticket-lead/SKILL.md` i `references/coached-build.md`, `.agents/skills/fp-verification/SKILL.md`, `_bmad/custom/fp-verification.toml`, `.agents/skills/fp-program-lead/SKILL.md` i `references/program-queue.md` (kolejka: biegi obok siebie, gdy `live_checks` false), `.agents/skills/fp-acceptance/SKILL.md`, `.agents/skills/bmod-fp/help/help.md`, `.agents/skills/fp-process-lead/evals/triggers.json` (jeśli ma frazę), `_bmad/custom/bmad-build.toml`, `_bmad/custom/bmad-build-auto.toml`, a opis flow (`fp-epic-lead`, rozdział `fp-lead-core`) to wpis 19. Zasada zmiany: linia `Live checks: on|off` w briefach znika albo zostaje jako stała reguła „build ticketu nie ma żywych checków” (builder wybiera prostszą i spójną, a plan wymienia każde miejsce); `{workflow.live_checks}` nie występuje nigdzie po wpisie (grep w planie). Decyzje: kolejność buildów ticketów obok siebie i kolejka programu zachowują się jak dziś przy `live_checks = false` (to jest ich stan bazowy od 2026-11-29). Ticket najpierw sprawdza cudze niezacommitowane zmiany `AGENTS.md` i `_bmad/custom/fp-lead-core.toml` w głównym checkoucie (Notes z 2026-12-02): na 2026-12-11 `_bmad/custom/fp-lead-core.toml` ma tam niezacommitowaną zmianę użytkownika `live_checks = true`. To nie jest decyzja; builder w worktree jej nie widzi i nie dotyka, a Lead scala w czystym checkoucie po tym, jak użytkownik rozstrzygnie plik (Open w handoffie). Zmiana przełącznika jest decyzją użytkownika (AGENTS.md „Still the user's”); ten wpis usuwa stare znaczenie i dodaje `live_run = false` według AD-21 i Notes epiki, a włączenie `live_run` zostaje użytkownikowi.
Pliki: jak wyżej.
Recheck przy epic 5: brak zależności; `merge_checks` zmienia się też przez epic 5 (czas bramki w komentarzu): scal `master` przed edycją.

## Requirements

Verify: (1) `grep` w planie: `live_checks` i `{workflow.live_checks}` nie występują w `.agents/skills`, `_bmad/custom`, `AGENTS.md` poza liniami historii (data i powód); `live_run = false` jest w `_bmad/custom/fp-lead-core.toml` i w `customize.toml`; `resolve_customization.py` rozwiązuje `workflow.live_run` na `false`. (2) Test klasyfikacji scalenia (`test_classify_merge.py`) zaktualizowany i zielony (`uv run` testów skilla `fp-lead-core`). (3) Skrypt `tools/live-run.ps1 -SelfTest` zielony i odmawia przy `live_run = false` (wpis 17). (4) Lista miejsc w planie: plik i jedno zdanie, co się zmieniło. (5) Wspólny `verify` epiki.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike.md
