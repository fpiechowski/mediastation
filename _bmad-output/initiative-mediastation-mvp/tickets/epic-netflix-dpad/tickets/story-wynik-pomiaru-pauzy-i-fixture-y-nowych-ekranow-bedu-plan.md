---
title: 'Wynik pomiaru pauzy i fixture''y nowych ekranów błędu'
type: 'chore'
ticket: '24'
created: '2026-11-05'
status: done
baseline_revision: 'ea50279b4d35f06495dc19bc79964e75dc70e6e7'
route: 'oneshot'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter','edge-case-hunter','verification-gap','intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: ['oversized']
deferred:
  - summary: >-
      The AGENTS.md foreground.lock line still describes the pause-measure task, which entry 24 removed.
    evidence: |-
      The line starts "While the scheduled task MediaStation-PauseMeasure exists", and the task is gone
      (Get-ScheduledTask returns nothing, ran on UM760, 2026-11-05), so every later agent reads a rule that
      cannot apply. Removing the line or marking the measurement finished edits an agent-context file, so it
      belongs to the sweep together with DW-64.
    location: >-
      AGENTS.md:16
    severity: low
  - summary: >-
      The multi-hour pause is unmeasured mid-episode, with minutes of playback after the resume, and with the display off.
    evidence: |-
      Both variants of results-full.jsonl paused at about 946 s of a 978.6 s episode, so after the 4 h hold the
      episode played only about 33 s before it ended, and the +90 s sample saw the end of the episode, not
      steady playback. The runner sets ES_DISPLAY_REQUIRED (tools/pause-measure.ps1:98), so a hold with the TV
      or monitor off was never measured. Settled by a multi-hour pause mid-episode on UM760, with the screen
      allowed to turn off, followed by several minutes of playback after OK (epic acceptance).
    location: >-
      tools/pause-measure.ps1 (results-full.jsonl, 2026-10-30)
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Problem:** Pytanie otwarte o pauzę wielogodzinną bez uśpienia PC (spec Open Questions, architektura „Otwarte pytania”, R12, Done when 4) czeka na wynik pełnego pomiaru z wpisu 1, a zadanie harmonogramu `MediaStation-PauseMeasure` dalej istnieje i trzyma regułę `foreground.lock` z `AGENTS.md`.

**Approach:** Odczytać `%LOCALAPPDATA%\MediaStation\pause-measure\results-full.jsonl`, zapisać tabelę wariantów z wynikiem w tym planie, usunąć zadanie harmonogramu i — przy wyniku zgodnym z AD-5 — zamknąć pytanie w spec i w architekturze (z dowodem w AD-5 i wpisem w `.memlog.md`). Fixture'y i rozpoznanie dostaje tylko ekran błędu, którego pomiar nie widział wcześniej; gdy takiego nie ma, jest to „nie dotyczy” z powodem.

</intent-contract>

## Implementation Notes

Dlaczego oneshot: zmiana to dokumenty (plan, jedna pozycja w spec, AD-5 i lista pytań w architekturze, wpis w `.memlog.md`) oraz usunięcie zadania harmonogramu; mniej niż 100 linii, bez kodu w `src/` i `web/`.

Maszyna: ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), sprawdzone 2026-11-05 komendą z `AGENTS.md`.

Ustalenia z odczytu (przed implementacją):

- `results-full.jsonl`: przebieg 2026-10-30 22:28:16 – 2026-10-31 06:45:28 UTC, `scriptSha256` `8BD76D5B…6F2E` równy `tools/pause-measure.ps1` i kopii `runner\`, Edge 156.0.4314.50, `keepAwakeResult=2147483648`, `end` z `exitCode=0` i `profileCopyRemoved=true`. Zadanie: `Ready`, ostatni start 2026-10-30 23:28:15 (czas lokalny), wynik 0, bez następnego startu. `foreground.lock` i `profile\` nie istnieją.
- Żadna z 44 próbek (22 na wariant) i żaden wiersz `result` nie mają `error` ani ekranu innego niż `watch`; jedyny inny ekran to `profiles` w zdarzeniu `browse-before-close` (bramka profili, odrzucone w triage wpisu 1). `snapshots\` ma tylko dwa zrzuty bramki profili z przebiegów dowodowych z 2026-10-30 18:38, a bramkę pokrywa już oczyszczony `web/page/drivers/netflix/fixtures/profiles.html`. Nowych ekranów błędu nie ma, więc nie ma nowych fixture'ów ani zmian w driverze.
- `s8a` trzymało 252,3 min zamiast 240: ostatnia próbka `hold` 06:16:10, `lock-acquired restore` 06:43:19. `Enter-Foreground` czeka w `Wait-MediaStationGone` (`tools/pause-measure.ps1:613`), dopóki działa proces `MediaStation` (ok. 12 min; który przebieg go uruchomił, plik nie zapisuje), co 15 s, bez wiersza `foregroundContended`; `suspectedSleepSeconds=0`, więc to nie uśpienie.
- Po `play` oba warianty doszły do 978.639332 s w próbce `after-play-late`: koniec odcinka `/watch/81771640` (pozycja startu 945,9 s po przebiegach dowodowych). Odtwarzanie po 4 h trwało więc ok. 33 s, a nie 90 s; licencja i DRM po trzymaniu są sprawdzone przez te 33 s (29 s postępu w pierwszych 30 s, bez błędu).

Tabela wariantów (`results-full.jsonl`, wiersze `result` i próbki, czasy UTC):

| Wariant | Pauza i chowanie | Trzymanie | `videoPaused` | `currentTime` przed / po | Ekran, `error` | Uśpienie | Po `play` (30 s / +90 s) | `resumed` |
|---|---|---|---|---|---|---|---|---|
| `product` | `--kiosk`, `video.pause()`, `SW_SHOWMINNOACTIVE` | 240,0 min (22:28:40–02:28:37) | `true` | 945.875497 / 945.875497 | `watch`, `null` | 0 s | 975.06 / 978.64 (koniec odcinka) | `true` |
| `s8a` | bez `--kiosk`, API playera, `Browser.setWindowBounds` minimized | 252,3 min (02:31:06–06:43:19) | `true` | 946.049497 / 946.049497 | `watch`, `null` | 0 s | 975.28 / 978.64 (koniec odcinka) | `true` |

W obu wariantach `visibility=hidden` od minimalizacji do przywrócenia (17 próbek), `readyState=4`, `firstHoldError=null`, `restored foreground=true`. Wynik: pauza trzyma co najmniej 4 h bez uśpienia PC, a wznowienie `video.play()` działa bez błędu DRM, czyli zgodnie z AD-5 (S8 dla 30 min potwierdzone dla 4 h). Polityka w Core nie jest potrzebna, więc nie ma change'u do `bmad-architecture` (Done when 4).

Implementacja (2026-11-05, ran on UM760):

- Zadanie `MediaStation-PauseMeasure` (stan `Ready`, akcja `runner\pause-measure.ps1 -Action Run ... -RunLabel full`, `foreground.lock` nieobecny) wyrejestrowane przez `Unregister-ScheduledTask`; `Get-ScheduledTask 'MediaStation-PauseMeasure*'` daje 0 zadań. Pliki wyników, zrzuty i kopia `runner\` w `%LOCALAPPDATA%\MediaStation\pause-measure\` zostają lokalnie jako dowód; nie trafiają do repo (repo publiczne).
- `spec-mediastation.md`, Open Questions: pozycja „Pauza wielogodzinna bez uśpienia PC” rozstrzygnięta z liczbami i maszyną.
- `architecture-mediastation.md`: nowy punkt AD-5 „Pauza wielogodzinna” z dowodem i granicami pomiaru, pozycja w „Otwarte pytania” rozstrzygnięta, `updated: '2026-11-05'`; `.memlog.md`: wpis `event` z wynikiem i wpis o aktualizacji spine'u.
- Fixture'y i driver: bez zmian, bo pomiar nie widział żadnego ekranu błędu (powód wyżej). R12 „z fixture'ami nowych ekranów błędu” i część ticketu o fixture'ach: nie dotyczy, bo zbiór nowych ekranów jest pusty. Sprawdzenie `limit` i `error` wobec prawdziwych ekranów zostaje w odbiorze epiki na UM760 (Deferred epiki).
- Plik epiki nie jest zmieniany (workflow zabrania zapisu do plików ticketów, jak we wpisie 1): odpowiedź na „Open question” z Notes epiki niesie ten plan, spec, architektura i handoff.
- `AGENTS.md`: linia o `foreground.lock` zostaje bez zmian; jej warunek „while the scheduled task exists” po usunięciu zadania już nie zachodzi, co zamyka drugi `deferred` wpisu 1 (zdanie „zajmuje ekran” nie jest już prawdziwe na papierze). Pierwszy `deferred` (reguła jednostronna, bez limitu) zostaje dla sweepu, wpis 25.

## Plan Change Log

## Review Triage Log

### 2026-11-05 — Review pass
- verdicts: 19 findings — high 0, medium 1, low 14, false 3, maybe-false 1
- findings:
  - `[low]` `[patch]` Blind: memlog spec nie ma zapisu rozstrzygnięcia, a „memlog źródła wygrywa z rendered doc” (`spec-mediastation/.memlog.md:56` dalej otwarte) — dopisany wpis `event` o rozstrzygnięciu i `updated: 2026-11-05T20:30`.
  - `[low]` `[defer]` Blind: linia `AGENTS.md` o `foreground.lock` opisuje usunięte zadanie — poprawka edytuje plik kontekstu agenta, więc `deferred` (razem z DW-64 dla sweepu).
  - `[low]` `[patch]` Blind: pomiar trzymał włączony ekran (`ES_DISPLAY_REQUIRED`, `tools/pause-measure.ps1:98`), a dokumenty tego nie mówią — dopisane w AD-5, spec i memlogu architektury.
  - `[low]` `[patch]` Blind: spec podaje wynik bez granic pomiaru — dopisane zdanie „Granice: jeden przebieg na wariant i jeden odcinek, blokada uśpienia przy włączonym ekranie, ok. 33 s po wznowieniu”.
  - `[low]` `[patch]` Blind: „co najmniej 4 h” przesadza dla `product` (239,95 min) — AD-5 mówi teraz „ok. 4 h (240 i 252 min)”.
  - `[medium]` `[defer]` Blind: brak dalszej kontroli tego, czego pomiar nie objął (pauza w środku odcinka, minuty grania po wznowieniu) — ograniczenie pomiaru wpisu 1, nie tej zmiany; `deferred` z warunkiem rozstrzygnięcia i pozycja w handoffie odbioru.
  - `[low]` `[reject]` Blind: wynik nie trafił do pliku epiki, a pytanie z linii 104 (czy kopia profilu odtwarza) zostaje — workflow zabrania zapisu do plików ticketów (tak samo wpis 1); odpowiedź „kopia odtwarza” jest już w planie wpisu 1, a wynik tego wpisu niesie spec, architektura i handoff.
  - `[low]` `[reject]` Blind: 12 min z działającym procesem `MediaStation` mogło być innym przebiegiem Netflixa — mogłoby tylko pogorszyć wynik `s8a`, a wynik jest zdrowy; ustalenie źródła to praca bez wpływu na wniosek.
  - `[false]` `[reject]` Blind: Verification nie zapisuje wyników — wyniki są w Auto Run Result (Finalize), a poprawka byłaby edycją planu.
  - `[low]` `[patch]` Blind: `updated` memlogu architektury nie podbite — ustawione `2026-11-05T20:30`.
  - `[low]` `[patch]` Edge: plan mówi, że usunięcie zadania zamyka DW-65, a ledger ma `status: open` — DW-65 dostał `status: done 2026-11-05` i `resolution` z dowodem.
  - `[low]` `[patch]` Edge: DW-104 czeka na odpowiedź wpisu 24 o D7361 — zdanie w `reason` DW-104 zastąpione wynikiem: 240 i 252 min bez D7361 i bez ekranu błędu; reszta DW-104 zostaje otwarta.
  - `[low]` `[patch]` Edge: AD-5 mówi o licencji przez 4 h bez zastrzeżenia — AD-5 mówi teraz, że licencja jest sprawdzona tylko przez ok. 33 s grania po wznowieniu.
  - `[maybe-false]` `[reject]` Intent: odczyt, w którym nowe fixture'y są obowiązkowe — jedyny sensowny odczyt to fixture'y ekranów błędu, które pokazał pomiar (plan wpisu 1: „publiczne fixture'y robi wpis 24” ze zrzutów runnera); pomiar nie pokazał żadnego, a fixture bez prawdziwego ekranu byłby zmyślony. Rozstrzygnąłby to użytkownik przy odbiorze; jeśli prawda, tylko low, bo `limit` i `error` mają już fixture'y, a ich zgodność z prawdziwymi ekranami jest w Deferred epiki.
  - `[low]` `[reject]` Intent: zapis przy pytaniu epiki, a nie w pliku epiki — jak znalezisko Blind o pliku epiki.
  - `[false]` `[reject]` Intent: usunięcie zadania widać tylko w prozie — stan harmonogramu nie jest w repo; dowód to odczyt `Get-ScheduledTask` przed i po, zapisany w planie.
  - `[low]` `[defer]` Intent: linia `AGENTS.md` zostaje — ta sama przyczyna co znalezisko Blind o `AGENTS.md`, ten sam wpis `deferred`.
  - `[false]` `[reject]` Intent: brak zapisanego wyniku `npm test` — jak znalezisko Blind o Verification.
  - `[low]` `[reject]` Intent: `type: 'chore'` zamiast `story` — szablon planu zna tylko feature, bugfix, refactor i chore, a poprawka byłaby edycją planu.

## Verification

**Commands:**
- `Get-Content "$env:LOCALAPPDATA\MediaStation\pause-measure\results-full.jsonl" | ConvertFrom-Json | Where-Object phase -in 'result','end'` -- expected: dwa wiersze `result` z `error=null`, `resumed=true`, `currentTimeBefore=currentTimeAfter`, i `end` z `exitCode=0`.
- `Get-ScheduledTask -TaskName 'MediaStation-PauseMeasure*' -ErrorAction SilentlyContinue` -- expected po usunięciu: brak wyniku.
- `cd web; npm test` -- expected: exit 0 na niezmienionych fixture'ach (żadnego nowego ekranu błędu).
- `git diff <baseline> --stat` -- expected: tylko ten plan, `spec-mediastation.md`, `architecture-mediastation.md` i `.memlog.md`.

**Manual checks (if no CLI):**
- Pozycja „Pauza wielogodzinna bez uśpienia PC” w spec Open Questions i w architekturze „Otwarte pytania” ma rozstrzygnięcie z datą, maszyną i liczbami z tabeli; AD-5 ma zdanie o zmierzonym trzymaniu.

## Auto Run Result

Status: built. Maszyna: ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`).

**Zmiana:** wynik pełnego pomiaru pauzy z wpisu 1 jest odczytany i zapisany (tabela wariantów wyżej), zadanie `MediaStation-PauseMeasure` usunięte, a pytanie otwarte zamknięte w spec i w architekturze. Wynik jest zgodny z AD-5: pauza trzymała 240 i 252 min bez zmiany pozycji i bez ekranu błędu, a wznowienie `video.play()` przeszło bez błędu DRM. Nie ma więc change'u do `bmad-architecture` (Done when 4). Pomiar nie pokazał nowych ekranów błędu, więc nie ma nowych fixture'ów i driver się nie zmienia; ta część ticketu nie dotyczy.

**Pliki:**
- `spec-mediastation/spec-mediastation.md` -- Open Questions: pauza wielogodzinna rozstrzygnięta, z granicami pomiaru.
- `spec-mediastation/.memlog.md` -- wpis `event` o rozstrzygnięciu, `updated`.
- `architecture-mediastation/architecture-mediastation.md` -- AD-5: punkt „Pauza wielogodzinna” z dowodem i granicami; „Otwarte pytania”: pozycja rozstrzygnięta; `updated: '2026-11-05'`.
- `architecture-mediastation/.memlog.md` -- wpis `event` z wynikiem, wpis o aktualizacji spine'u, `updated`.
- `deferred-work.md` -- DW-65 zamknięty (zadanie usunięte), DW-104 dostaje odpowiedź wpisu 24 o D7361.
- ten plan -- tabela wariantów, ustalenia, triage.

**Review:** 19 znalezisk (high 0, medium 1, low 14, false 3, maybe-false 1). 8 patchy, wszystkie low: memlog spec, włączony ekran, granice w spec, „ok. 4 h”, `updated` memlogu, DW-65, DW-104, licencja przez 33 s. 3 znaleziska w 2 wpisach `deferred`: linia `AGENTS.md` (low) i niezmierzone warunki pauzy (medium, unverified). 8 odrzuconych z powodami w Review Triage Log: plik epiki dwa razy (workflow zabrania zapisu do plików ticketów), 12 min z procesem `MediaStation` (mogłoby tylko pogorszyć zdrowy wynik), obowiązkowe fixture'y (jedyny odczyt: ekrany widziane w pomiarze), `type: 'chore'` (szablon nie zna `story`) oraz trzy `false` o zapisie dowodów (dowód jest w Auto Run Result i Implementation Notes).

**Follow-up review:** `false`. Patche: high 0, medium 0, low 8.

**Weryfikacja (ran on UM760, 2026-11-05):**
- `results-full.jsonl`, wiersze `result` i `end`: `product` 240,0 min, `s8a` 252,3 min, oba `videoPaused=true`, `currentTimeBefore=currentTimeAfter`, `resumed=true`, `error=null`; `end` z `exitCode=0`. `scriptSha256` równy SHA `tools/pause-measure.ps1`.
- `Get-ScheduledTask 'MediaStation-PauseMeasure*'` przed: 1 zadanie `Ready`, wynik 0, bez następnego startu; po `Unregister-ScheduledTask`: 0. `foreground.lock` i `profile\` nie istnieją.
- `cd web; npm ci; npm test`: 39 plików, 1536 testów, exit 0, przed i po patchach review, na niezmienionych fixture'ach.
- `git diff ea50279 --stat`: tylko dokumenty (`spec-mediastation.md`, dwa `.memlog.md`, `architecture-mediastation.md`, `deferred-work.md`) i ten plan; bez `src/`, `web/`, `tools/`.
- Smoke procesu zewnętrznego: nowy przebieg nie dotyczy. Proces zewnętrzny to zadanie harmonogramu z wpisu 1, a jego pełny przebieg (2026-10-30 22:28 – 2026-10-31 06:45 UTC) jest dowodem tego wpisu. Wynik jest kompletny, a każdy nowy start zająłby ekran planu Netflixa na godziny. Bez kryteriów wizualnych, więc bez zrzutów ekranu.

**Ryzyka:**
- Jeden przebieg na wariant i jeden odcinek. Licencja po 4 h jest sprawdzona tylko przez ok. 33 s grania, bo odcinek się skończył. Pauza w środku odcinka i trzymanie przy wygaszonym ekranie nie są zmierzone (`deferred`, odbiór epiki).
- Plik epiki nadal ma „Open question” o pauzie i o kopii profilu (Notes): workflow zabrania tu zapisu, więc odpowiedź niosą ten plan, spec, architektura i handoff.
- Linia `AGENTS.md` o `foreground.lock` opisuje usunięte zadanie (`deferred`, DW-64, sweep wpisu 25).

**Do odbioru epiki na UM760 (z tego wpisu):** pauza kilku godzin w środku odcinka z Home, przy wygaszonym TV, potem OK i kilka minut grania bez błędu; ekrany `limit` i `error` wobec prawdziwych ekranów (Deferred epiki); potwierdzenie, że wynik zgodny z AD-5 nie wymaga zmiany produktu.
