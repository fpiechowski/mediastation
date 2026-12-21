---
type: migration
title: "Migracja method v6→v7: fold specu spec-mediastation do initiative-mediastation-mvp"
status: draft
created: 2026-12-21
---

# Migracja method v6→v7: fold specu `spec-mediastation`

Ran on ALDER (sesja „Smithy: migration-1 spec folder”, branch `doc/process-migration-1-spec`), 2026-12-21. Wykonawca: Smithy (`bmad-toolsmith`), według `bmad` (`references/migrate.md`) i `.agents/skills/bmod-method/migration-1.toml`.

## Zakres

- Wykryty sygnał `detect`: `spec-<slug>/spec-<slug>.md` z `.memlog.md` w folderze `initiative-*/`, czyli spec przedwydaniowy 6.13: `_bmad-output/initiative-mediastation-mvp/spec-mediastation/` (`spec-mediastation.md`, `.memlog.md`, bez companions w folderze).
- Drzewo jest na v7: `initiative-*/` z plikiem o tej samej nazwie, `tickets.toml`, magazyn `nimbalyst`. Dlatego migracja robi tylko: backup, ten plan, sekcję „Pre-release spec folders”, punkty checklisty o foldzie i o żywych ścieżkach oraz raport.
- Nie dotyczy: folder planowania v6, `epics.md`, `sprint-status.yaml`, `active_initiative`, `workspace`, migration-2. W magazynie nie ma innego folderu `spec-*` ze swoim plikiem `.md`.
- Poza zakresem edycji: `_bmad-output/initiative-headless-tests/` (buduje się tam epika 6). Żaden plik tej inicjatywy nie wskazuje na `spec-mediastation` ani na `CAP-<n>`.

## Pytania i odpowiedzi

| Pytanie | Odpowiedź | Powód |
|---|---|---|
| Zgoda na migrację | Tak | Użytkownik powiedział „tak” przez Program Lead; brief Process Lead (`bb3a9211`), 2026-12-21. Plan nie czeka na drugą zgodę. |
| Foldery źródłowe | `core.output_folder` = `_bmad-output`; tylko folder specu | Drzewo jest na v7; brief Process Lead. |
| `workspace` | Nie, bez zmian repozytorium | Brief: inne części migration-1 nie dotyczą tego drzewa. |
| Pytania sekcji „Documents”, „The ticket tree”, „Build records” | Nie dotyczą | Nie ma artefaktów v6 poza specem. |

## Backup

`.v6-v7-migration-backup-20261221-1928/` w korzeniu worktree (`_bmad/` 25 plików, `_bmad-output/` 851 plików, liczby zgodne ze źródłem; `.gitignore` z `*`). Backup nie trafia do commitu. Jest w worktree, więc znika razem z nim; stary stan trzyma też git (`master` przed merge tego brancha).

## Plan foldu

1. Normalizacja specu, osobny commit przed foldem (`(auto)`). Parser `migrate_v6.py --fold-specs` przyjmuje w Capabilities tylko linie `- **CAP-<n>**`, `**intent:**`, `**success:**` i linie ciągłe bez znacznika listy. Spec ma akapit wstępu, linie `**AD:**` i listy zagnieżdżone, więc skrypt zatrzymałby fold (`unparsed_capabilities`) przed jakąkolwiek zmianą. Normalizacja nie zmienia treści:
   - punkty listy `success` łączę w jedną linię, oddzielone `; `;
   - linię `**AD:**` dopisuję na końcu `success` jako `AD: …`;
   - akapit wstępu Capabilities (grupowanie CAP w epikach i kolejność zależności) przenoszę ręcznie po foldzie do Notes inicjatywy, z id po mapowaniu;
   - zagnieżdżoną listę „Prywatność” w Constraints łączę w jeden punkt (inaczej `bullets()` rozbija ją na punkty bez kontekstu);
   - „(R8)” w CAP-9 to R8 epiki `epic-osk`; piszę „(R8 w epic-osk)”, bo po foldzie R8 w inicjatywie to dawne CAP-8.
2. Fold: `uv run .agents/skills/bmad/scripts/migrate_v6.py --project-root . --skill .agents/skills/bmad --fold-specs _bmad-output`. Oczekiwane:
   - `CAP-<n>` → `R<n>` (inicjatywa nie ma linii `R`, więc offset 0); Requirements inicjatywy: 12 linii `R<n> (CAP-<n>): …`;
   - Constraints → nowa sekcja Constraints; Non-goals → linie `Non-goal:` w Boundaries; Open Questions → `Open question:` w Notes;
   - companions → References i `companions:`; sources → `sources:`; `covers:` znika z frontmattera inicjatywy;
   - `.memlog.md` specu staje się `.memlog.md` inicjatywy (inicjatywa go nie ma), z notatkami Why i Success signal oraz wpisem o foldzie;
   - każda ścieżka `spec-mediastation/spec-mediastation.md` w magazynie wskazuje na `initiative-mediastation-mvp.md`;
   - `CAP-<n>` w plikach inicjatywy (bez plików z kropką, bez folderów epik, które mają własne linie `R (… CAP …)`: `epic-home-screen`, `epic-netflix-dpad`) → `R<n>`;
   - folder `spec-mediastation/` znika.
3. Poprawki ręczne po foldzie (kroki 13–14):
   - Description, References i Notes inicjatywy: zdanie „Kontrakt jest w specu …”, linia „constraint — ten sam spec”, duplikaty linii References, notatka o foldzie i akapit wstępu Capabilities;
   - `CAP-<n>`, które skrypt zostawił w folderach `epic-home-screen` i `epic-netflix-dpad` poza nawiasami linii `R`;
   - żywe odwołania prozą do `spec-mediastation` w innych inicjatywach magazynu (`initiative-shell-moonlight-settings`).
4. Bez zmian zostają (zapis historyczny, nie żywa ścieżka): memlogi (`.memlog.md`), wpisy Notes z datą przed foldem, plany i retrospektywy zrobionych ticketów oraz sekcja 4.1 zatwierdzonego `change-osk-everywhere-github-update.md`. Nazwa pliku z numerem linii (`spec-mediastation.md:76`) w tych zapisach opisuje stan z dnia zapisu.
5. Poza magazynem (nie edytuję, lista dla autora): komentarze z `CAP-8` w `src/MediaStation.Core/Smoke/SmokeFlow.cs:127`, `web/page/drivers/netflix/fixture-guard.ts:1`, `web/scripts/sanitize-fixture.mjs:1`.

## Dowody przed i po

- `uv run _bmad/method/scripts/tickets.py status` (aktywna inicjatywa `initiative-headless-tests`) i `… status initiative-mediastation-mvp`: przed foldem w `%TEMP%\mediastation-briefs\mig1-status-before.txt` i `mig1-status-mvp-before.txt`; po foldzie w plikach `-after`.
- `git grep spec-mediastation` (bez `.bmad-loop/`, backupów i `node_modules`): przed foldem 80 linii (`mig1-grep-before.txt`).

## Foldy

(wypełnia krok 2)

## Checklist

(wypełnia krok 15)

## Raport

(wypełnia krok 16)
