---
id: 1
type: story
title: "AGENTS.md: headless Edge na fixture'ach nie jest żywym checkiem"
parent: epic-granica-zywego-checku
after: []
hitl: false
risk: low
tracker_id: "MED-24"
remote: "nimbalyst://MED-24"
tracker_status: done
---

# AGENTS.md: headless Edge na fixture'ach nie jest żywym checkiem

## Description

W `AGENTS.md`, w sekcji „Acceptance and verification”, w punkcie „Since 2026-11-29 live checks are off” dopisuje wyjątek: Edge z `--headless=new` w testach L3 i L4 na fixture'ach, bez konta Netflix i bez foregroundu, nie jest żywym checkiem; zdanie „launches the app or Edge” go nie obejmuje i sesja może go uruchomić także przy wyłączonych żywych checkach. Wyjątek nie obejmuje Edge z oknem, `account-read` ani `account-manual`: te zostają żywym biegiem (AD-18..AD-23, commit c6bd7dd). Tekst po angielsku (dokumentacja), styl STE, jedno zdanie na jedną myśl.
Przed edycją ticket uruchamia `git status --short AGENTS.md`. Zmiany w `AGENTS.md`, których nie stworzył agent tego biegu, to sprawa użytkownika: ticket ich nie miesza z commitem i zgłasza je w handoffie. Commit tylko po ścieżce.
Decision (2026-12-02 (auto), Sofia): dwa tickety, po jednym na dokument, bo zmieniają inne pliki i mają inne ryzyko kolizji (`AGENTS.md` może mieć cudze zmiany). Na 2026-12-02 `git status` nie pokazuje zmian w `AGENTS.md`.

## Requirements

Verify: (1) `grep -n "headless" AGENTS.md` pokazuje wyjątek w sekcji „Acceptance and verification” i obie granice (L3 i L4 na fixture'ach, bez konta, bez foregroundu). (2) Ten sam tekst wymienia Edge z oknem, `account-read` i `account-manual` jako żywy bieg. (3) Zdanie „launches the app or Edge” odsyła do wyjątku albo go nazywa. (4) `git diff --stat` pokazuje tylko `AGENTS.md`. Każdy punkt wymagający żywego biegu: `not-applicable`, powód `live checks off`; weryfikacja przez czytanie i grep.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-granica-zywego-checku/epic-granica-zywego-checku.md
