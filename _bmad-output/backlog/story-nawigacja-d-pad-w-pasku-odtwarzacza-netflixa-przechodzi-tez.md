---
id: 28
type: story
title: "Nawigacja D-pad w pasku odtwarzacza Netflixa przechodzi też przez przyciski przewijania"
parent: none
covers: []
after: []
assignee: ""
refined: false
hitl: false
risk: low
---

# Nawigacja D-pad w pasku odtwarzacza Netflixa przechodzi też przez przyciski przewijania

## Description

W pasku odtwarzacza Netflixa nawigacja D-pad pomija przyciski przewijania. Fokus ma przechodzić także przez nie.

## Requirements

Verify: na bieżącej maszynie testy `web/` (`check-watch-panel` i pokrewne) oraz `dotnet test --filter "Category!=Desktop"` przechodzą, z testem, że kolejność fokusu w pasku odtwarzacza obejmuje przyciski przewijania. Sprawdzenie na prawdziwym Netflixie na UM760: best-effort; w planie `not-applicable`, powód `live checks off`.

## References

- parent — none
- tests — web/page/drivers/netflix/check-watch-panel.test.ts
- source — web/page/drivers/netflix/driver.ts

## Notes

- Decision: bilet w backlogu, bez epiku (decyzja użytkownika, 2026-12-01).
