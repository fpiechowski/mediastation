---
title: 'Pozycja w fakcie `playback` po wybudzeniu: odczyt S26–S27 i przebieg z syntetycznym wybudzeniem (AC4)'
type: 'bugfix'
ticket: '5'
created: '2026-11-09'
status: 'built'
baseline_revision: '3f3d259df0229eb412d72696cee634b43a47f7d2'
route: 'oneshot'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/AGENTS.md'
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** W odbiorze epiki 7 (S27, UM760, `8a33bf6`) fakt `playback` po wybudzeniu podał `position` 1225,1 s, a ostatni `paused` przed nim 461,7 s, choć użytkownik widział odcinek w tym samym miejscu; pod AD-12 zła pozycja może dać przedwczesną kartę „Do oceny”.

**Approach:** Najpierw rozstrzygnąć przyczynę na logu S26–S27 i jednym nowym przebiegu `tools/check-netflix-pause.ps1` (krok 7: cichy reload po syntetycznym wybudzeniu) z sondą tylko do odczytu (drugi klient CDP), która liczy `<video>` i porównuje `currentTime` z sesją `watch…`. Gdy pozycja w fakcie odpowiada temu, co grało, kod się nie zmienia (AC4), a dowód idzie do Notes planu; DW-100, DW-101, DW-171, DW-172 dostają wynik pomiaru.

</intent-contract>

## Implementation Notes

- Ran on UM760 (`MEDIASTATION` / `F7BSI` / `EliteMini Series`), 2026-11-09, worktree `sudden-pass`, gałąź `ticket/12.5-pozycja-w-fakcie-playback-po-wybudzeniu-nie-zgadza`.
- Dlaczego oneshot: odczyt logu S26–S27 (Design Notes niżej) pokazuje, że rozbieżność nie powstała przy wybudzeniu i że fakt niósł pozycję grającego `<video>`; zmiana to dowód, pomiar i wpisy rejestru, bez kodu produktu (szacunek poniżej 100 linii, same dokumenty i sonda poza repo).
- Produkt nigdzie nie zapisuje pozycji: w `web/page` (bez testów) brak `currentTime =`, `seek(`, `fastSeek`; `pause.ts` tylko `pause()`/`play()`.

### Odczyt logu S26–S27 (dowód AC4)

**Log** (`%LOCALAPPDATA%\MediaStation\logs\mediastation-2026-11-08.jsonl`, `appId: netflix`, odcinek `videoId` 81310492, `duration` 1589,004083 we wszystkich faktach):

| Czas (Z) | Zdarzenie | `position` |
|---|---|---|
| 21:38:46,93 | Home → `pagePauseResult`, `pagePlayback paused` | 454,129146 |
| 21:39:30,55 | wybudzenie 1 (`systemResumed`, `renewSession reconnecting`) | — |
| 21:39:30,90 | `pagePauseResult` (staleAnswer) | 454,129146 |
| 21:40:16,00 | pierwszy `playing` po wybudzeniu 1 (OK na kafelku, OK) | 454,145033 |
| 21:40:17–20 | OK `paused` / OK `playing` | 454,93 / 454,95 |
| 21:40:26,38 | uśpienie 2 w trakcie gry: `cdpClosed`, `cdpReconnected` 21:40:26,64; wideo stanęło ok. 5,9 s po `playing` 454,945, bez faktu (zdarzeń uśpienia log nie ma, tylko wznowienia) | ≈ 460,85 |
| 21:40:38,07 | wybudzenie 2 (`systemResumed`, `renewSession renewing`), `pauseResolved sessionPending` 21:40:38,58 | — |
| 21:40:41,66 | `pagePauseResult` (staleAnswer): pozycja, na której wideo stało od uśpienia 2 | 460,84715 |
| 21:40:49,09 | pierwszy `playing` po wybudzeniu 2 | 460,85502 |
| 21:40:50,62 | OK → `paused` (`trustedKeyDispatched Space`) | 461,661602 |
| 21:40:51–21:42:27 | żadnego `action`, `pageActionDelivered`, `trustedKey…`, `systemResumed`; Netflix na wierzchu 21:41:34,76–21:41:39,99 bez wejścia MediaStation (`foregroundChanged owner app` bez `action`, przed i po przełączenia okien jak przy Alt+Tab/pasku zadań) | — |
| 21:42:27,71 | `TimerElapsed` → shell, `pagePauseResult paused: true` | **1225,099** |
| 21:42:36,68 | S27: OK → pierwszy `playing` | **1225,099** |
| 21:43:06,75 / 21:43:36,76 | heartbeat `playing` | 1255,15 / 1285,16 |
| 21:44:07,39 | `paused` | 1315,79 |
| 21:46:45,50 | nowy dokument po `appLaunch` (21:46:00): pierwszy `playing` (punkt wznowienia Netflixa) | 1311,41 |

Wnioski:
1. Wartość 461,7 s nie jest „sprzed uśpienia”: to `paused` po obu wybudzeniach. Po wybudzeniu 1 pierwszy `playing` był 0,016 s od ostatniego `paused` przed uśpieniem (454,129 → 454,145). Uśpienie 2 przyszło w trakcie gry, więc przed nim nie ma faktu `paused`; punktem odniesienia jest pozycja, na której wideo stanęło (ok. 460,85: 454,945 plus 5,9 s gry do `cdpClosed`), a pierwszy `playing` po wybudzeniu 2 był 0,008 s od niej (460,847 → 460,855). AC1 zachodzi więc w logu S26 dla obu wybudzeń w tym samym dokumencie (bez reloadu).
2. Skok 461,66 → 1225,099 nastąpił w pauzie, między 21:40:50,6 a 21:42:27,7, bez wybudzenia i bez wejścia MediaStation (żadnego `action`, `pageActionDelivered`, `trustedKey…`). W JSON logu to dokładnie `1225.099`, czyli całe milisekundy (pozycje z grania mają ułamki, np. 454.129146), więc to pozycja po przewinięciu odtwarzacza. `pause.ts` przeczytał ją o 21:42:27,71, 9 s przed OK z S27 (21:42:36,68), gdy nic jeszcze nie grało. Kto przewinął, log nie rozstrzyga. Kandydaci: wskaźnik albo klawisz w oknie Netflixa, które było na wierzchu bez wejścia MediaStation 21:41:34,8–21:41:40,0, albo klient CDP spoza MediaStation na porcie kafelka (narzędzia odbioru; kontrole `tools/` też przewijają `seek(<ms>)`, ale każda biegnie na własnym kafelku i porcie). Produkt sam nie przewija (Implementation Notes wyżej). Dla AC4 przyczyna przewinięcia nie ma znaczenia: fakt podał pozycję, na której wideo stało.
3. Fakt niósł pozycję grającego wideo: heartbeat rośnie o 30,05 s na 30 s od 1225,1, a nowy dokument o 21:46 wznowił Netflix od 1311,4, czyli od punktu, do którego doszło wideo z 1225 (ostatni `paused` 1315,8), a nie od ~462. Jedno `<video>` czytane przez `playback.ts` i `pause.ts` (`querySelector('video')`) dało tę samą wartość 1225,099 w dwóch niezależnych odczytach.
4. Fakt nie idzie przy przewinięciu w pauzie (`playback.ts` wysyła przy zmianie `state`, `videoId` i heartbeat w `playing`), więc log między 461,7 a 1225,1 jest pusty z założenia AD-7, nie przez błąd.
5. Wiersz S27 planu odbioru (`epic-netflix-dpad-um760-acceptance.md`, „Wyniki: przebieg 2”) zapisuje słowa użytkownika „odcinek ruszył w tym samym miejscu”, bez punktu odniesienia. To wniosek, nie cytat: pierwsze OK z S27 pokazało Netflixa z wideo stojącym na 1225,099 (odczyt `pause.ts`), drugie wznowiło od 1225,099, więc obraz przed OK i po OK był w tym samym miejscu, co zgadza się z logiem. Gdyby użytkownik porównywał z ~461 s, przewinięcie z wniosku 2 byłoby i tak przed OK, a fakt dalej podałby pozycję obrazu (wniosek 3).

### Nowy przebieg z syntetycznym wybudzeniem (dowód AC4, `verify`)

- Środowisko przed przebiegiem: brak procesu MediaStation, brak Edge z `--remote-debugging-port` (9224 i 9235 wolne, bez osieroconego kiosku profilu `netflix`), `foreground.lock` nie istnieje, zadanie `MediaStation-PauseMeasure` niezarejestrowane. Po przebiegu to samo (0 procesów MediaStation, 0 Edge z portem).
- Publish Release z gałęzi (= `3f3d259`, bez zmian kodu): `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` exit 0, `publish\page\runtime.js` 20:26:40 lokalnie, zawiera `getAllPlayerSessionIds` (reguła 12.4).
- Sonda tylko do odczytu `%LOCALAPPDATA%\MediaStation\logs\probe-12.5-20261109\probe.mjs` (drugi klient CDP na 9235, tylko `Runtime.evaluate`, co 1 s; liczby i wartości logiczne, bez id, tytułów i adresów), wynik `probe.jsonl` w tym samym folderze.
- `tools/check-netflix-pause.ps1` raz (decyzja Build leada, DW-166): exit 0, `VERDICT PASS`, `problems []`, dowody `%LOCALAPPDATA%\MediaStation\logs\netflix-pause-evidence-20261109-192708`, 19:27:09–19:32:43Z. Krok 7: przejście 1, reload 0 ms przed wybudzeniem, trafione (`cdpDocumentReplaced`, `pageReloaded`, `pageHello`, `pageSessionReady`, `pauseResolved staleAnswer`).
- Krok 7 w logu (`mediastation-2026-11-09.jsonl`, `appId: netflix-pause-check`): ostatni `pagePlayback paused` przed syntetycznym wybudzeniem 15,666 s (19:27:47,967Z); `systemResumed {PBT_APMRESUMEAUTOMATIC}` 19:27:54,311Z i reload; w nowym dokumencie `paused` 11,945 s (19:28:00,343Z, punkt wznowienia Netflixa w nowym dokumencie); po powrocie z kafelka i OK pierwszy `playing` 11,960 s (19:28:49,555Z). Odległość od ostatniego `paused` przed wybudzeniem: |−3,71| s ≤ 15 s (`verify` spełnione); od `paused` tego samego dokumentu: +0,015 s. Ta ścieżka to wybudzenie z reloadem: nowy dokument startuje od punktu wznowienia Netflixa (11,945 s), stąd −3,71 s bez przewinięcia przez nikogo; wybudzenie w tym samym dokumencie bez reloadu (jak S26) ma dowód tylko w logu S26 (wniosek 1). Sonda w tym czasie: jedno `<video>`, jego `currentTime` = czas sesji `watch…`.
- Sonda w całym przebiegu (próbka co 1 s, więc drugi `<video>` żyjący krócej niż 1 s byłby niewidoczny): 286 próbek, 251 na `/watch` w 10 dokumentach; `<video>` na `/watch`: 233 × 1, 18 × 0, nigdy 2 (AC2: wiele `<video>` nie wystąpiło); na `/browse` 1 podgląd. 18 próbek bez `<video>` to starty dokumentów (3, 4, 5, 6, 7 i 10): najpierw bez sesji (5 próbek), potem sesja z tytułem bez wpisu w `videoMetadata`, potem z wpisem, zanim pojawi się `<video>`. Dokładnie jedna sesja `watch…` z tytułem w każdej próbce z sesją (246), obok tylko `motion-billboard…` na `/browse`. `currentTime` − `getCurrentTime()` sesji: 0 w 211 z 233 próbek; 20 próbek 0,016–0,245 s w trakcie gry (dwa odczyty biegnącego zegaru, `<video>` zawsze dalej); 2 próbki ok. 2 s tuż po `video.pause()` z MediaStation (19:27:47,95 i 19:29:45,89: Home przy wiszącej stronie i przed 8c), gdy sesja odtwarzacza jeszcze `playing`; fakt czyta `<video>`, więc niesie pozycję obrazu.
- Ekrany błędu kontroli: 8c (`pageScreen error` 19:29:47,487Z) reload po 0,53 s, przed następnym sprawdzeniem `playback.ts`, więc bez faktu `error`, a nowy dokument dał `paused` 11 s; 8d i 8e dały `pagePlayback {state: error}` (19:30:36,757Z, 19:30:46,382Z) z sesją z tytułem w sondzie.
- Pozycja tytułu karty 1: start 11 s, powrót 11 s (offset 0, jedna próba seek) w krokach 9 i 9c2; bez nadpisywania innych pozycji (DW-168).
- Wynik dla DW-171, DW-172, DW-100, DW-101: wpisy `Update 2026-11-09 (auto), budowa 12.5` w `deferred-work.md`; żaden nie ma wspólnej przyczyny z S27, więc bez poprawki, wszystkie `open` z właścicielem „odbiór na UM760”.

**Werdykt AC4 (auto, 2026-11-09):** pozycja w logu odpowiada temu, co grało: w S26–S27 odcinek przewinął się w pauzie po obu wybudzeniach, a po każdym wybudzeniu pierwszy `playing` był ≤ 0,02 s od poprzedniej pozycji; nowy przebieg daje −3,71 s przy wybudzeniu z reloadem. AC1–AC3 zastąpione; kod produktu bez zmian, bez nowego testu (nie ma defektu, na którym test mógłby paść).

**Kontrole scalenia:** 1 `dotnet test` (bezwarunkowa): exit 0, 2873 passed, 0 failed (też w Verification, „Evidence”); 2 (`web/`) nie dotyczy, bo gałąź nie zmienia `web/`, ale `npm ci`, `npm run contracts`, `npm run typecheck`, `npm test` biegły do publish: exit 0, 47 plików / 1790 testów; 3 i 4 nie dotyczą (bez zmian w `tools/`).

## Plan Change Log

## Review Triage Log

### 2026-11-09 — Review pass
- verdicts: 28 findings — high 0, medium 2, low 16, false 7, maybe-false 3
- findings:
  - `[low]` `[patch]` (blind 1) Plan mówi „wynik `dotnet test` w Verification”, a go tam nie ma — `dotnet test` biegł (exit 0, 2873/2873) po zapisaniu tego zdania; dopisany w „Kontrole scalenia” i w Verification („Evidence”). `status: in-progress` to stan diffu sprzed step-04, nie usterka.
  - `[maybe-false]` `[patch]` (blind 2) Skok mógł zrobić klient CDP spoza MediaStation (narzędzia odbioru, `seek(<ms>)` w kontrolach), a plan sugeruje tylko klik — log nie rozstrzyga, kto przewinął (rozstrzygnąłby to log narzędzi sesji odbioru z 21:41Z, którego nie ma w MediaStation); wniosek 2 wymienia teraz obu kandydatów i mówi wprost, że przyczyna nie zmienia AC4 (fakt podał pozycję, na której wideo stało).
  - `[false]` `[reject]` (blind 3) Przewinięcie o 763 s bez wpisu DW zostawia ryzyko AD-12 — fakt po każdym przewinięciu niesie prawdziwą pozycję (`playing` 1225,099 = `pagePauseResult` 1225,099, heartbeat i punkt wznowienia 1311,4), więc „Do oceny” dostaje miejsce obrazu; przewinięcie przez kogoś spoza produktu to nie usterka produktu.
  - `[low]` `[patch]` (blind 4) Wybudzenie 2 porównane z `pagePauseResult` po wybudzeniu; brak `sessionPending` i uśpienia — uśpienie 2 przyszło w trakcie gry (`cdpClosed` 21:40:26,38Z, wideo stanęło na ≈ 460,85 bez faktu); dopisany wiersz tabeli, `sessionPending` i nowe brzmienie wniosku 1.
  - `[low]` `[patch]` (blind 5) Wniosek 5 bez źródła — przepisany jako wniosek z wiersza S27 planu odbioru (cytat „odcinek ruszył w tym samym miejscu”, brak punktu odniesienia) z wariantem, gdy użytkownik porównywał z ~461 s.
  - `[low]` `[patch]` (blind 6) Nawias „na długo przed OK” mylący, 1225,099 może być skrócone — surowy JSON to `1225.099`; wniosek 2 podaje surową wartość i „9 s przed OK (21:42:36,68)”.
  - `[low]` `[patch]` (blind 7) Liczby sondy się nie domykają (18 bez `<video>`, 22 różnice) — policzone z `probe.jsonl`: 18 próbek to starty dokumentów 3–7 i 10 (5 bez sesji, reszta sesja przed `<video>`), 20 różnic 0,016–0,245 s w grze, 2 ok. 2 s po `video.pause()`; dopisane.
  - `[low]` `[patch]` (blind 8) Numery kroków ekranu błędu (8c/8d/8e) się rozjeżdżają — sprawdzone w logu: 8c reload po 0,53 s bez faktu `error`, 8d i 8e z faktem; dopisane w planie i w DW-172 (kroki w DW-100 „7, 8, 8c, 8e” to reloady, poprawne).
  - `[medium]` `[patch]` (blind 9) Nowy właściciel DW-100/101/171/172 „odbiór na UM760” odsyła do S13, S14 zamkniętego odbioru epiki 7, więc `fp-acceptance` może ich nie zobaczyć; decyzji brak w Notes epiki — każdy wpis nazywa teraz odbiór epic-netflix-stabilization i scenariusz (następny odcinek w tym samym dokumencie, prawdziwy błąd/`limit`/koniec). Dopisanie Notes epiki zostawione Build leadowi (handoff, Open): brief zabrania zmian epiki poza tym wpisem.
  - `[low]` `[reject]` (blind 10) Sonda poza repo, w jednej kopii, nie do powtórzenia — tak jak przy 12.4: narzędzie w `tools/` to nowa powierzchnia poza wpisem; trwała kopia w `%LOCALAPPDATA%\MediaStation\logs\probe-12.5-20261109\`; symbole zastępcze polecenia w Verification zastąpione dokładnym poleceniem (sekundy, port 9235 kafelka kontroli).
  - `[low]` `[patch]` (blind 11) Przebieg syntetyczny to wybudzenie z reloadem, a S26 bez reloadu — dopisane wprost: −3,71 s to punkt wznowienia Netflixa w nowym dokumencie, a ścieżka bez reloadu ma dowód w logu S26 (wniosek 1).
  - `[false]` `[reject]` (blind 12) Puste `deferred: []` i dowód nie w Notes ticketu — `deferred` zbiera odłożone uwagi przeglądu, nie wpisy rejestru; budowa nie pisze do pliku ticketu (step-01), więc Notes AC4 to notatki planu.
  - `[low]` `[patch]` (edge 1) Brak dowodu `dotnet test` — grupa z blind 1.
  - `[false]` `[reject]` (edge 2) Próg ze znakiem przepuściłby −900 s — `verify` mówi o odległości; ten przebieg ma |−3,71| ≤ 15, a werdykt liczył wartość bezwzględną; brzmienie poprawione na „|−3,71| s” i „wartość bezwzględna” w Verification.
  - `[medium]` `[patch]` (edge 3) Odsyłacz S13/S14 zamkniętego odbioru — grupa z blind 9.
  - `[low]` `[patch]` (edge 4) 3 ekrany błędu, 2 fakty — grupa z blind 8.
  - `[low]` `[patch]` (edge 5) Próbka 1 Hz nie widzi drugiego `<video>` krótszego niż 1 s — granica dopisana w planie i w DW-171.
  - `[low]` `[patch]` (edge 6) 20 niewyjaśnionych różnic czasu — grupa z blind 7.
  - `[low]` `[patch]` (edge 7) Z czym porównywał użytkownik — grupa z blind 5.
  - `[low]` `[reject]` (edge 8) Sonda tylko w `%LOCALAPPDATA%` — grupa z blind 10, ten sam powód.
  - `[low]` `[patch]` (verification-gap, other) Wynik `dotnet test` brakuje w Verification — grupa z blind 1. Soczewka: brak luk weryfikacji (diff bez kodu).
  - `[maybe-false]` `[patch]` (intent 1) „Wobec obrazu” to wnioskowanie z logu, nie obserwacja ekranu — obraz z 2026-11-08 nie istnieje poza słowami użytkownika i punktem wznowienia Netflixa (1311,4); rozstrzygnąłby to zrzut z S27, którego nie ma; grupa z blind 5 (wniosek 5 nazywa się wnioskiem).
  - `[low]` `[patch]` (intent 2) Ścieżka przebiegu inna niż S27 — grupa z blind 11.
  - `[false]` `[reject]` (intent 3) AC2 bez gwarancji w kodzie (`querySelector('video')`) — AC4 wprost zastępuje AC1–AC3, a sonda nie widziała drugiego `<video>` na `/watch`; zmiana kodu bez defektu byłaby nową regułą bez pomiaru.
  - `[maybe-false]` `[patch]` (intent 4) Przyczyna przewinięcia niewyjaśniona — grupa z blind 2.
  - `[false]` `[reject]` (intent 5) Dowód nie w Notes ticketu — grupa z blind 12, ten sam powód.
  - `[false]` `[reject]` (intent 6) Zmiana właściciela wykracza poza „zostaw otwarte” — wpisy zostają `open`; właściciel „wpis 5” nie może zostać po zamknięciu wpisu, więc przeniesienie to decyzja (auto) zapisana w każdym wpisie i w handoffie.
  - `[false]` `[reject]` (intent 7) Dowody niepełne (`npm test` w prozie, status) — `npm test` ma liczby i kody wyjścia w Verification („Evidence”), status to stan sprzed step-04; `dotnet test` w grupie z blind 1.

## Verification

**Commands:**
- `cd web && npm ci && npm run contracts && npm run typecheck && npm test` -- expected: exit 0 (bez zmian kodu; potrzebne do publish).
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` -- expected: exit 0, `publish\page\runtime.js` obecny.
- `dotnet test` -- expected: 0 failed (kontrola scalenia 1).
- W tle `node probe.mjs probe.jsonl 2400 9235` w `%LOCALAPPDATA%\MediaStation\logs\probe-12.5-20261109\` (2400 = sekundy próbkowania; 9235 = `cdpPort` kafelka `netflix-pause-check`, który kontrola pauzy stawia sama), potem raz `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1` -- expected: exit 0; w logu przebiegu (`appId: netflix-pause-check`) krok 7: pierwszy `pagePlayback playing` po wznowieniu ≤ 15 s (wartość bezwzględna) od ostatniego `paused` przed syntetycznym wybudzeniem; sonda: jedno `<video>` na `/watch`, `currentTime` = czas sesji `watch…`.

**Evidence (ran on UM760, 2026-11-09):**
- `web/`: `npm ci` exit 0, `npm run contracts` exit 0, `npm run typecheck` exit 0, `npm test` exit 0, 47 plików / 1790 testów.
- `dotnet publish … -c Release -r win-x64 --self-contained` exit 0.
- `dotnet test` exit 0: 2873 passed, 0 failed, 0 skipped.
- `tools/check-netflix-pause.ps1` exit 0, `VERDICT PASS` (`netflix-pause-evidence-20261109-192708`); krok 7 i sonda: Implementation Notes, „Nowy przebieg z syntetycznym wybudzeniem”.

**Manual checks (if no CLI):**
- Pozycje tytułów karty 1 bez nadpisywania (DW-168); przesunięcie punktu wznowienia zapisane (DW-166).

## Auto Run Result

**Status:** built (2026-11-09, ran on UM760: `MEDIASTATION` / `F7BSI` / `EliteMini Series`), ścieżka AC4: bez zmiany kodu, z dowodem.

**Wynik.** Rozbieżność S27 nie powstała przy wybudzeniu i fakt nie czytał innego `<video>` ani innego odcinka. W logu S26–S27 461,7 s to `paused` po obu wybudzeniach; po każdym wybudzeniu (w tym samym dokumencie, bez reloadu) pierwszy `playing` był ≤ 0,016 s od pozycji sprzed niego. Odcinek przewinął się w pauzie (461,66 → `1225.099`, pełne milisekundy) między 21:40:50,6 a 21:42:27,7Z bez wejścia MediaStation; `pause.ts` odczytał 1225,099 9 s przed OK z S27, heartbeat grał dalej od 1225, a nowy dokument o 21:46 wznowił Netflix od 1311,4. Kto przewinął (okno Netflixa na wierzchu 21:41:34,8–40,0 albo klient CDP spoza produktu), log nie rozstrzyga; produkt nie zapisuje pozycji. Nowy przebieg `tools/check-netflix-pause.ps1` (exit 0, PASS): krok 7 (syntetyczne wybudzenie z reloadem) ma pierwszy `playing` 11,960 s wobec ostatniego `paused` 15,666 s przed wybudzeniem, |−3,71| s ≤ 15 s (punkt wznowienia Netflixa w nowym dokumencie). Sonda tylko do odczytu: na `/watch` najwyżej jedno `<video>`, jedna sesja `watch…` z tytułem, `currentTime` = czas sesji.

**Pliki:**
- `_bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-stabilization/tickets/bug-pozycja-w-fakcie-playback-po-wybudzeniu-nie-zgadza-sie-z-mie-plan.md` (nowy) -- plan z dowodem AC4, pomiarem i triażem.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- `Update 2026-11-09 (auto), budowa 12.5` w DW-100, DW-101, DW-171, DW-172 (wynik pomiaru), właściciel: odbiór epic-netflix-stabilization na UM760; wszystkie `open`.
- Poza repo: sonda `%LOCALAPPDATA%\MediaStation\logs\probe-12.5-20261109\probe.mjs` z wynikiem `probe.jsonl`; dowody kontroli `netflix-pause-evidence-20261109-192708`.

**Przegląd (thorough: blind-hunter, edge-case-hunter, verification-gap, intent-alignment):** 28 uwag — medium 2, low 16, false 7, maybe-false 3, high 0. Łatki (wszystkie w dokumentach): 1 wpis medium (blind 9 + edge 3: odsyłacz do odbioru tej epiki zamiast S13/S14 zamkniętego odbioru epiki 7), wpisy low: brak dowodu `dotnet test` (blind 1, edge 1, verification-gap), punkt odniesienia wybudzenia 2 i `sessionPending` (blind 4), źródło wniosku 5 (blind 5, edge 7, intent 1), surowe `1225.099` i „9 s przed OK” (blind 6), liczby sondy (blind 7, edge 6), kroki 8c/8d/8e (blind 8, edge 4), ścieżka z reloadem a S26 (blind 11, intent 2), granica 1 Hz (edge 5), kandydaci przewinięcia (blind 2, intent 4, maybe-false). Odłożone: 0. Odrzucone: blind 3 (fakt po przewinięciu niesie prawdziwą pozycję), blind 10 i edge 8 (sonda w `tools/` to nowa powierzchnia, jak przy 12.4), blind 12 i intent 5 (budowa nie pisze do pliku ticketu; `deferred` to uwagi przeglądu), edge 2 (|−3,71| ≤ 15, brzmienie poprawione), intent 3 (AC4 zastępuje AC2; drugiego `<video>` nie było), intent 6 (wpisy `open`, właściciel musiał się zmienić po zamknięciu wpisu 5), intent 7 (liczby są w Verification).

**Follow-up review:** `false` — poprawiony jeden wpis medium (< 2), żadnego high; łatki nie dotykają kodu.

**Decyzje (auto, 2026-11-09):** ścieżka AC4 bez zmiany kodu i bez nowego testu (nie ma defektu, na którym test mógłby paść); oneshot; jeden przebieg kontroli pauzy z sondą (DW-166); DW-100, DW-101, DW-171, DW-172 otwarte z właścicielem „odbiór epic-netflix-stabilization na UM760”; zapis tej decyzji w Notes epiki zostawiony Build leadowi.

**Weryfikacja:** `web/` `npm ci`, `npm run contracts`, `npm run typecheck`, `npm test` exit 0 (47 plików / 1790 testów); `dotnet publish` Release exit 0; `dotnet test` exit 0 (2873/2873); `tools/check-netflix-pause.ps1` exit 0, `VERDICT PASS`, `problems []`. Kontrole scalenia 3 i 4 nie dotyczą (bez zmian w `tools/`). Maszyna przed i po przebiegu bez MediaStation i bez Edge z portem debugowania; pozycja tytułu karty 1 wróciła na 11 s (offset 0).

**Ryzyka rezydualne:** `playback.ts` i `pause.ts` dalej biorą pierwsze `<video>` w drzewie (AC2 tylko zmierzone, nie zagwarantowane); następny odcinek w tym samym dokumencie (DW-100, DW-101, DW-171) i prawdziwy błąd, `limit`, koniec odcinka (DW-172) niezmierzone do odbioru epiki; sprawca przewinięcia w S27 nieznany.
