---
type: migration
title: "Migracja method v6→v7: fold specu spec-mediastation do initiative-mediastation-mvp"
status: done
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

## Commity (branch `doc/process-migration-1-spec`)

- `5f0b5333`: ten plan (stan przed zmianami).
- `05ff77b7`: normalizacja specu (krok 1 planu foldu).
- `8536969e`: fold skryptem (krok 10).
- `73664c02`: poprawki ręczne ścieżek i id (krok 13).
- Commit z tym zapisem: checklist i raport (kroki 15–16).

## Foldy

- `uv run .agents/skills/bmad/scripts/migrate_v6.py --project-root . --skill .agents/skills/bmad --fold-specs _bmad-output`: exit 0, `problems: []`, `unresolved: []`, `companions: []` (spec nie miał companions w swoim folderze).
- `_bmad-output/initiative-mediastation-mvp/spec-mediastation` → `initiative-mediastation-mvp.md`; mapa id: CAP-1 → R1, CAP-2 → R2, …, CAP-12 → R12 (offset 0, bo inicjatywa nie miała linii `R`).
- Memlog: `spec-mediastation/.memlog.md` → `initiative-mediastation-mvp/.memlog.md` (git: rename), z dopisanymi notatkami „why”, „success signal” i wpisem `(event) folded …` z mapą id.
- Skrypt przepisał 72 pliki (ścieżki `spec-mediastation/spec-mediastation.md` i id `CAP-<n>` w zasięgu inicjatywy). Foldery epik z liniami `R<n> (spec CAP-<n> …)` (`epic-home-screen`, `epic-netflix-dpad`, `epic-netflix-stabilization`, `epic-osk`, `epic-windows-audio`) skrypt pomija poza plikiem epiki, bo tam `R<n>` to id epiki.
- Poprawki ręczne (`73664c02`):
  - inicjatywa: Description (gdzie jest kontrakt), Outcome, „Done when” 1, Boundaries, References (usunięta linia „constraint — ten sam spec”, duplikaty companions złączone w linie typu `architecture`, `experience`, `design`, `spike`), w Notes nowy wpis Decision o foldzie i wpis Note ze wstępem Capabilities (id po mapowaniu);
  - 14 plików w pominiętych folderach epik (odbiory, retrospektywy, plany, `tickets.toml`): `CAP-<n>` poza nawiasami linii `R` → `R<n> inicjatywy`; po nazwie pliku inicjatywy samo `R<n>`;
  - `epic-browserhost`: wpisy liczą `R1`–`R8` jako numerowane wymagania epiki, więc `R<n>` inicjatywy w pliku epiki i w planie odbioru ma dopisek „inicjatywy”;
  - nazwy sekcji po ścieżce inicjatywy w liniach `parent —` i `references`: „Capabilities” → „Requirements”, „Open Questions” → „Notes, Open question”, „Success signal” → „Done when 1 (success signal)” (20 plików);
  - `initiative-shell-moonlight-settings.md:16`: odwołanie prozą do specu wskazuje plik inicjatywy MVP, jego linie „Non-goal” i Constraints.

## Dowody

- `tickets.py status` (aktywna `initiative-headless-tests`): przed i po strukturalnie identyczne (`mig1_diff.py`: brak różnic), exit 0.
- `tickets.py status initiative-mediastation-mvp`: exit 0 przed i po; `counts` bez zmian (218, wszystkie `done`). Różnice tylko z foldu: 113 wartości `covers` wpisów `CAP-<n>` → `R<n>` (7 epik: `epic-deploy-resilience` 23, `epic-daily-use` 22, `epic-input` 17, `epic-netflix-player` 16, `epic-moonlight-native` 15, `epic-orchestrator-lifecycle` 11, `epic-foundation-contracts` 9); `companions` 0 → 4; `has_spec` false → true; `unadopted_runs` 9 → 1 (spec zniknął, a 7 źródeł jest teraz w `sources:` inicjatywy; zostaje `research-netflix-tos-risk`).
- `git grep spec-mediastation`: przed 80 linii, po 45. Pozostałe: memlogi (21), ten plan (9), Notes inicjatywy sprzed foldu i nowy wpis o foldzie (4), zapisy historyczne zrobionych ticketów i DW (`plan-dw-dw-game-only-tile-ok-start.md` 3, `story-wynik-pomiaru-…-plan.md` 5, `epic-input-retrospective.md` 1), sekcja 4.1 zatwierdzonego `change-osk-everywhere-github-update.md` (1), `initiative-shell-moonlight-settings.md:16` (nazwa obok nowej ścieżki). Żadna nie jest żywą ścieżką do pliku.
- `CAP-<n>` w `_bmad-output` poza memlogami i tym planem: tylko w nawiasach linii `R<n> (…)` (Requirements inicjatywy i epik).
- `initiative-headless-tests/`: bez zmian (`git diff master...HEAD` pusty).

## Checklist

Punkty migration-1 dla foldu i żywych ścieżek; pozostałe dotyczą foldera planowania v6, którego tu nie ma.

| # | Punkt | Wynik |
|---|---|---|
| 1 | Pliki źródeł v6 pod inicjatywą | n/a: brak źródeł v6 poza specem; spec złożony w inicjatywę. |
| 2 | Foldery dokumentów | n/a: nic nie przeniesione poza foldem. |
| 3 | Wersje dokumentów | n/a. |
| 4 | `tickets.py status` exit 0, liczby zgodne | pass: exit 0 dla obu inicjatyw; MVP 218/218 `done` przed i po. |
| 5 | Story jako wpisy, plany | n/a: drzewo bez zmian, tylko id w `covers`. |
| 6 | Typy i statusy planów | n/a: żaden plan nie zmienił statusu. |
| 7 | `covers` epik i wpisów | pass dla epik: każde `covers` epiki (`tickets.toml` i frontmatter) jest linią R1–R12 inicjatywy. Wpisy: `epic-home-screen`, `epic-netflix-dpad`, `epic-netflix-stabilization`, `epic-osk`, `epic-windows-audio` pass. Siedem epik z listy w „Dowody” miało w `covers` wpisów id specu, nie id epiki, już przed foldem; teraz to id inicjatywy R<n>. `epic-browserhost` liczy `R1`–`R8` jako numerowane wymagania epiki (format sprzed foldu, bez zmian). Stan sprzed migracji, nie błąd foldu; nie zmieniam wpisów zamkniętych epik. |
| 8 | Brak folderu `spec-*/` ze swoim `.md`; Requirements, Constraints, References, jeden `.memlog.md`; brak `CAP-` poza dozwolonymi miejscami | pass. |
| 9 | Żywe ścieżki rozwiązują się | pass: 59 wystąpień ścieżki do `initiative-mediastation-mvp.md` w magazynie rozwiązuje się z folderu pliku, jego rodziców albo korzenia projektu (jedyny wyjątek to proza tego planu); `sources:` 7/7, `companions:` 4/4, References 4/4. Ścieżki martwe już w v6: nie znalazłem. |
| 10 | `active_initiative` | n/a: bez zmian (`initiative-headless-tests`). |
| 11 | Klucze konfiguracji modułów | n/a. |
| 12 | Store pod git | pass: bez zmian repozytorium. |
| 13 | Backup kompletny, poza commitami | pass: `.v6-v7-migration-backup-20261221-1928/` ma 851/851 plików `_bmad-output` i 25/25 `_bmad`; `git log --all` nie zna tej ścieżki. |
| 14 | Plan zapisuje pytania, odpowiedzi, backup, wyniki | pass: ten plik. |

## Raport

- Drzewo: `uv run _bmad/method/scripts/tickets.py --project-root . status initiative-mediastation-mvp` exit 0, 218 wpisów `done`, 14 epik bez zmian statusu.
- Backup: `.v6-v7-migration-backup-20261221-1928/` w worktree `gradual-canyon`; usuwa go użytkownik, kiedy chce (stary stan jest też w historii git przed merge).
- Brakujące baseline'y: brak, plany nie były ruszane.
- Poza magazynem (nie edytowane, do decyzji autora): komentarze z `CAP-8` w `src/MediaStation.Core/Smoke/SmokeFlow.cs:127`, `web/page/drivers/netflix/fixture-guard.ts:1`, `web/scripts/sanitize-fixture.mjs:1`; dziś to R8 inicjatywy MVP.
- Tracker: inicjatywa ma element MED-6; tej sesji nie wolno użyć trackera, więc opis MED-6 nie jest zsynchronizowany z nowymi sekcjami.
- Sofia (`bmad-agent-po`) zastępuje `bmad-spec`: spec na poziomie inicjatywy to teraz sam plik inicjatywy.
