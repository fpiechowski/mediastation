---
title: 'Kontrola D-pada na watch: strażnik przycisku w długich oczekiwaniach (DW-146), gałąź R5 bez -EpisodePrompts (DW-147), ścieżka tytułów z powtórką (DW-152) i wariant paused-left (DW-156)'
type: 'chore'
ticket: '10'
created: '2026-11-28'
status: built
baseline_revision: '36e068217adf52efe6d12a5fe7dc7b340caf60cf'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: true
context: []
warnings: ['oversized']
deferred:
  - summary: >-
      Nie ma żywego dowodu, że produkt stawia ring na przycisku pominięcia pokazanym przed pierwszym klawiszem, więc R5 na żywo może zawsze kończyć się „skipped: no ring on the button”.
    evidence: |-
      Vitest i symulator stawiają ring ręcznie (`api.focus.set`, `promptRinged`). Dwa żywe przebiegi dev (20261128-204650, -212550) nie zobaczyły przycisku, więc gałąź R5 nie biegła na żywo. Rozstrzygnie to przebieg, w którym krok 14 zobaczy przycisk pominięcia: rekord `watch-keys-r5` (`checked` albo `skipped`).
    location: >-
      tools/check-netflix-dpad/steps-14-watch-keys.ps1 (Test-WatchR5)
    severity: medium (unverified)
  - summary: >-
      Gałęzie `stoppedBy` w `Restore-WatchPosition` dla drogi powrotnej po zatrzymaniu przy panelu (`watch-keys-stopped`) i po przywróceniu osi czasu (`watch-keys-timeline-restore`) nie mają przypadku w symulatorze.
    evidence: |-
      Przypadki `next-in-way-back` i `next-in-held-back` biegną przez gałąź „nie dotyczy” i przez serię f; gałąź zatrzymania przy panelu i `Stop-OnNextEpisode` z `steps-14-watch-levels.ps1` mają ten sam kod, ale symulator nie potrafi pokazać przycisku dokładnie w trakcie tej drogi powrotnej bez zmiany kolejności odczytów.
    location: >-
      tools/check-netflix-dpad/steps-14-watch-keys.ps1, tools/check-netflix-dpad/steps-14-watch-levels.ps1
    severity: low
---

<intent-contract>

## Intent

**Problem:** Krok 14 `tools/check-netflix-dpad.ps1` ma cztery luki z rejestru. Strażnik przycisków odtwarzacza jest czytany tylko między naciśnięciami, więc przycisk następnego odcinka z oczekiwań części e i f albo z drogi powrotnej może dojść do końca odliczania (DW-146). Przebieg bez `-EpisodePrompts` nie sprawdza R5 (DW-147). Ścieżka tytułów kroków 5 i 6 liczy źle kroki w rzędzie, w którym tytuł jest dwa razy poza cyklem klonów (DW-152). Rzadki czerwony `watch-keys-paused-left` nie ma rekordu, który mówi, co się stało (DW-156).

**Approach:** Tylko kod kontroli w `tools/` i jej testy. Strażnik zapisuje osobno przycisk następnego odcinka, sonda `Get-WatchProbe` niesie stan strażnika, a oczekiwania części e i f i droga powrotna kończą się przy przycisku. Przy przycisku pominięcia z ringiem krok raz sprawdza R5 jednym OK. Krok przechadzki tytułów liczy po elementach, z cyklem klonów tylko w rzędzie okresowym. Krok c zapisuje rekord `watch-keys-paused-left` z klasyfikacją wyniku. Droga powrotna mierzy odległość od t0 w odczycie, który kończy pętlę.

## Boundaries & Constraints

**Always:**
- Granice konta (brief epiki): kafelek kontroli albo kopia profilu, tylko tytuł z `progress-card`. Strażnik zatrzymuje każdy klik w przycisk `PROMPTS`, w `control-next` i w pozycję panelu, także przy OK R5. Na żywo nie klikać kontrolki następnego odcinka ani pozycji panelu odcinków.
- Przy przycisku następnego odcinka nie ma OK R5 ani drogi powrotnej: krok opuszcza odtwarzacz od razu.
- Pliki `tools/check-netflix-dpad.ps1` i `tools/check-netflix-dpad/*.ps1`: najwyżej 600 linii, ASCII bez BOM, CRLF (reguła `tools/check-dpad-verdict.ps1`). `page-expressions.ps1` ma dziś 580 linii, a `helpers.ps1` 598: do `helpers.ps1` nic nie dodawaj. Gdy `page-expressions.ps1` przekroczy 600, skróć komentarze zmienionych szablonów, nie dziel pliku (testy Vitest importują go przez `?raw`).
- Każdy nowy rekord ma tylko liczby, wartości logiczne i `data-uia` (bez tekstu, bez `href`).
- Prefiks problemu `watch-keys-paused-left:` zostaje, bo plany nazywają ten znany czerwony krok po nim.
- Limit 10 s drogi powrotnej zostaje. Zmienia się tylko odczyt, który go mierzy, z powodem w D5.

**Never:**
- Bez zmian w `web/page/` produktu, w `src/`, w kontraktach. Bez nowych plików w `tools/check-netflix-dpad/` (lista `$dpadFiles` i kolejność w `check-dpad-verdict.ps1` zostają).
- Bez drugiego naciśnięcia strzałki w lewo przy `watch-keys-paused-left` (powtórka ukryłaby błąd przed bramką). Bez zmiany granic kroku c.
- Bez OK R5 przy otwartym panelu, przy ringu paska (`ringUia` nie null) albo bez ringu na przycisku: wtedy OK należy do panelu albo paska (W6).
- Bez `-EpisodePrompts` w przebiegach tego wpisu.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| R5 przy przycisku pominięcia (DW-147) | strażnik zobaczył `player-skip-*`, panel zamknięty, `ringUia` null, ring strony na przycisku w ciągu 2 s | jedno OK: `stopped` +1, 0 nowych `trustedKeyDispatched`, `pageActionResult {target: prompt}`, ring dalej na przycisku; rekord `watch-keys-r5` z `checked: true`; dalej „nie dotyczy” jak dziś, a powód mówi `R5 checked` | każdy niespełniony warunek po OK to problem `watch-keys-r5: ...` |
| R5 bez warunków | przycisk bez ringu w 2 s, panel otwarty, ring paska albo przycisk następnego odcinka | bez OK; `watch-keys-r5` z `checked: false` i `skipped` (powód) | bez problemu |
| Przycisk zaraz po naciśnięciu | przycisk pokazał się po naciśnięciu, które krok mierzy | problemy tego naciśnięcia nie liczą się (jak dziś); R5 tylko jednym nowym OK, po spełnieniu warunków | jak dziś |
| Przycisk następnego odcinka w oczekiwaniu e albo f (DW-146) | przycisk pokazuje się w 5 s części e, w serii trzymanej strzałki albo w oczekiwaniu na klawisze | oczekiwanie kończy się przy następnym odczycie sondy; puszczenie klawisza w `finally`; „nie dotyczy”, bez drogi powrotnej, /browse | czas od zobaczenia do opuszczenia > 5 s to problem `watch-keys-next-late` |
| Przycisk następnego odcinka w drodze powrotnej (DW-146) | po przycisku pominięcia albo po części f, w `Restore-WatchPosition` | pętla kończy się bez kolejnego klawisza; rekord z `returnSkipped` i `exitOffset`; /browse | odległość > 10 s tu nie jest problemem |
| Droga powrotna przy grającym wideo | pętla kończy się w odczycie z `|offset|` ≤ 10, potem wideo gra dalej | `offset` z odczytu, który zakończył pętlę; `offsetAfter` z odczytu po oczekiwaniu na klawisze (tylko dowód) | > 10 s w odczycie pętli albo 12 naciśnięć bez celu to problem |
| `watch-keys-paused-left` (DW-156) | strzałka w lewo na pauzie | rekord `watch-keys-paused-left` w każdym przebiegu z `outcome` | problem jak dziś, z `outcome` na końcu komunikatu |
| Ścieżka tytułów, powtórka poza cyklem (DW-152) | rząd `1,2,3,1,4,5,6,7`, ring krok po kroku przez elementy | każdy krok `titleStep` ±1; skok między dwoma elementami tytułu 1 liczy się po elementach | brak |
| Ścieżka tytułów, rząd kołowy | rząd z cyklem klonów (okres = liczba tytułów) | przestawienie o cykl daje 0, jak dziś; istniejące przypadki bez zmian | brak |

</intent-contract>

## Code Map

Maszyna planu: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`; polecenie z AGENTS.md). Pliki `tools/`, `web/` i plan mają CRLF. Świeży worktree: najpierw `npm ci` w `web/`.

- `tools/check-netflix-dpad/page-expressions.ps1` -- `$WatchPromptGuardTemplate` l. 388–470: stan `s` l. 395 dostaje `nextAt` i `nextT`; interwał l. 405–409 zapisuje pierwszy pokazany `next-episode-seamless-button*` w `nextAt`, także po wcześniejszym przycisku pominięcia (`note` zapisuje tylko pierwszy przycisk). `$WatchProbeTemplate` l. 288–332: nowe pola `seeking` (`video.seeking`), `promptSeen` (`uia` stanu strażnika przy `seenAt` nie null, inaczej null), `nextSeen` (`nextAt` nie null), `nextMs` (`performance.now() - nextAt` albo null). `$MarkTemplate` l. 167–211, `msWalkStep` l. 189–206: nowa reguła z D3. `$StateTemplate` l. 34–158 czyta `msWalkHref` w l. 66: zostaw bez zmiany, jeśli reguła D3 tego nie wymaga.
- `tools/check-netflix-dpad/steps-14-watch-keys.ps1` -- `Assert-NoWatchPrompt` l. 122–142: przed `throw` przy przycisku pominięcia wywołanie nowej `Test-WatchR5` (D2). `Press-WatchKeyDom` l. 144–163 (wzór odczytów). `Restore-WatchPosition` l. 165–184: D1 i D5. Część c l. 268–281: rekord D4. Część e l. 308–320 i f l. 323–367: D1. `catch` l. 369–436: gałąź przycisku następnego odcinka także dla przycisku z drogi powrotnej; powód „nie dotyczy” l. 412 z wynikiem R5. Opis kroku l. 1–105: nowe reguły DW-146, DW-147, DW-156 i pomiar drogi powrotnej.
- `tools/check-netflix-dpad/steps-16-17-home-restart.ps1` l. 102 -- `$summary`: pole `watchKeysR5` (null albo `{ uia, checked, skipped }`).
- `tools/check-watch-keys-prompt.ps1` -- symulator kroku 14 bez Netflixa. `New-Sim` l. 112, `Show-Prompt` l. 161, `Send-SimKey` l. 216 (OK przy przycisku l. 227: dodaj `targets.Add('prompt')`), `Get-WatchProbe` l. 354 (nowe pola), `Invoke-PageEvaluate` l. 364 (`GUARD-STATE` z `nextAt`, `DOM` z `ring` na przycisku, gdy `promptRinged`). Przypadek `prompt-at-start` l. 484–494 zmienia oczekiwanie: jedno OK R5 (`actions` 1 zamiast 0).
- `web/page/drivers/netflix/check-watch-prompt.test.ts` -- Vitest strażnika na fixture'ach; wzór `hereString` l. 23, driver l. 58. Dodaj import `$WatchProbeTemplate` i `$WatchDomTemplate` z podmianą `__RING__`/`__RING_INSET__` jak `check-watch-panel.test.ts` l. 24.
- `web/page/drivers/netflix/check-title-walk.test.ts` -- harness `row`, `ringOn`, `redraw` l. 52–88; przypadki kołowe l. 159–203 muszą zostać zielone.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-146 l. 1464, DW-147 l. 1480, DW-152 l. 1546, DW-156 l. 1597. Plik ma mieszane końce linii: edytuj bez normalizacji.
- Tylko do odczytu: `web/page/drivers/netflix/driver.ts` l. 613–619 (OK przy przycisku: `prompt.click()`, wynik `prompt`), l. 588–609 (łańcuch W6: przy pasku i panelu przycisk nie ma ringu); `tools/MediaStation.Checks.psm1` l. 91 (`Wait-For` co 100 ms); `tools/check-netflix-dpad/helpers.ps1` l. 563 (`Open-BrowseWithCards`), l. 572 (`Get-WatchProbe`).

## Tasks & Acceptance

**Execution:**
- [ ] `tools/check-netflix-dpad/page-expressions.ps1` -- strażnik z `nextAt`/`nextT`, sonda z `seeking`, `promptSeen`, `nextSeen`, `nextMs`, `msWalkStep` z D3 -- jedno źródło stanu dla wszystkich oczekiwań.
- [ ] `tools/check-netflix-dpad/steps-14-watch-keys.ps1` -- D1, D2, D4, D5 i opis kroku -- DW-146, DW-147, DW-156.
- [ ] `tools/check-netflix-dpad/steps-16-17-home-restart.ps1` -- `watchKeysR5` w `$summary` -- dowód R5 w rekordzie `summary`.
- [ ] `tools/check-watch-keys-prompt.ps1` -- nowe pola symulatora i przypadki: `r5-pass` (przycisk z ringiem przy starcie: jedno OK, `stopped` 1, 0 kluczy, rekord `checked: true`), `r5-key` (produkt wysyła `Space` przy przycisku: problem `watch-keys-r5`), `r5-no-ring` (bez OK, `skipped`, 0 problemów), `r5-bar-ring` (ring paska: bez OK), `next-in-playing-wait` (przycisk następnego odcinka w części e: żadnego klawisza po nim, /browse raz), `next-in-held` (w serii f: klawisz puszczony, żadnego klawisza po nim), `next-in-way-back` (po przycisku pominięcia: pętla stoi, `returnSkipped`), `next-late` (`nextMs` > 5000 przy opuszczeniu: problem `watch-keys-next-late`), `way-back-playing` (t rośnie o 0,1 s po pętli: 0 problemów, `offsetAfter` > `offset`), `paused-left-no-seek` (strzałka nic nie zmienia: problem z `outcome no-seek`, jeden rekord `watch-keys-paused-left`); `prompt-at-start` dostosowany -- self-test kroku 14 (merge check).
- [ ] `web/page/drivers/netflix/check-watch-prompt.test.ts` -- przypadki DW-146: (1) po `player-skip-intro` pokazuje się `next-episode-seamless-button*`: `uia` zostaje przycisku pominięcia, `nextAt` i `nextT` są ustawione; (2) sonda: `promptSeen`, `nextSeen`, `nextMs` zgodne ze stanem, a bez strażnika null/false. Przypadek DW-147: driver rysuje ring na `player-skip-intro`, `$WatchDomTemplate` daje `ring: 'player-skip-intro'`, OK drivera: `stopped` 1, lista zaufanych pusta, ring dalej na przycisku -- weryfikacja warunków R5 na prawdziwym driverze.
- [ ] `web/page/drivers/netflix/check-title-walk.test.ts` -- przypadek DW-152: rząd `[1,2,3,1,4,5,6,7]`, znacznik na elemencie 0, 7 × prawo po elementach (każdy `titleStep` 1, przechadzka 7), 7 × lewo (każdy −1, przechadzka 0); skok ringu z elementu 3 na element 0 (ten sam tytuł) bez odczytu po drodze daje `titleStep` −3; przerysowanie (`redraw`) w środku drogi nie zmienia kroków -- DW-152 z testem.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-146, DW-147, DW-152: `Update 2026-11-28 (auto), Dev 13.10` i `status: done 2026-11-28` z `resolution` (zmiana, test, folder dowodów). DW-156: `Update` z wynikami D4 (rekordy przebiegów, klasyfikacja `20261108-081957`, przyczyna 10,04 s z D5); `status: done` tylko, gdy rekordy dają przyczynę, którą kontrola usuwa -- warunek `verify`.

**Acceptance Criteria:**
- Given gałąź po zmianach, when uruchamiasz `tools/check-dpad-verdict.ps1`, `tools/check-watch-keys-prompt.ps1`, `tools/check-dpad-title-steps.ps1` i `tools/check-dpad-login-step.ps1`, then każdy kończy się kodem 0, a `check-watch-keys-prompt.ps1` drukuje PASS dla każdego nowego przypadku z listy zadań.
- Given `web/` po `npm ci`, when uruchamiasz `npm run contracts`, `npm run typecheck` i `npm test`, then wszystkie kończą się kodem 0, a nowe przypadki DW-146, DW-147 (`check-watch-prompt.test.ts`) i DW-152 (`check-title-walk.test.ts`) są w wyniku i przechodzą.
- Given zmiana zachowania cofnięta na próbę (bez nowej reguły `msWalkStep`; bez `nextAt` w strażniku; bez `Test-WatchR5`), when uruchamiasz odpowiedni test, then nowy przypadek pada; po przywróceniu przechodzi.
- Given gałąź, when uruchamiasz `tools/run-all-check-selftests.ps1` w Windows PowerShell 5.1 i w pwsh 7, then 0 nieudanych przebiegów.
- Given żywy przebieg `tools/check-netflix-dpad.ps1` na bieżącej maszynie, when krok 14 dochodzi do części c, then `measurements.jsonl` ma jeden rekord `watch-keys-paused-left` z polami z D4, a rekord `summary` ma pole `watchKeysR5`.
- Given koniec etapu dev, when czytasz `deferred-work.md`, then DW-146, DW-147 i DW-152 mają `status: done 2026-11-28` z `resolution`, a DW-156 ma `Update` z rekordami albo `status: done` z przyczyną.

## Implementation Notes

Dev, 2026-11-28, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Zrobione zgodnie z D1-D6; odstępstwa i niespodzianki niżej.

- `tools/check-netflix-dpad/page-expressions.ps1` (590 linii): strażnik zapisuje `nextAt`/`nextT` osobno (interwał notuje każdy pokazany przycisk, `note` osobno dla następnego odcinka i dla pierwszego przycisku); sonda dostała `promptSeen`, `nextSeen`, `nextMs`, `seeking`; `msWalkStep` liczy po elementach (`msWalkEl`, `msWalkPos`), a okres cyklu (najmniejsze `p` z `hrefs[i] === hrefs[i+p]`, równe liczbie różnych tytułów) tylko w rzędzie kołowym. Komentarz `$MarkTemplate` skrócony i przepisany.
- `tools/check-netflix-dpad/steps-14-watch-keys.ps1` (586 linii): `Test-WatchR5` (D2) z `Assert-NoWatchPrompt`; `Test-NextLeft` (`leftAfterMs`, problem `watch-keys-next-late`); `Restore-WatchPosition` kończy się przy `nextSeen` (`stoppedBy`), `offset` z odczytu kończącego pętlę, `offsetAfter` osobno (D5); część e kończy oczekiwanie przy `promptSeen`; serie f przerywają się przy `promptSeen`, a `Assert-NoWatchPrompt -Step 'watch-keys-held'` stoi zaraz po pętlach; po `Restore-WatchPosition` z `stoppedBy` krok rzuca znacznik `watch-prompt:` (`at` `watch-keys-held-back`) i idzie gałęzią następnego odcinka; rekord `watch-keys-paused-left` (D4) z `outcome`. `sinceRightMs` liczy od odczytu `$skipped` do chwili wysłania strzałki (`$script:lastPressTicks` w `Press-WatchKeyDom`).
- Rekord `watch-keys-paused-left` powstaje przed `Assert-NoWatchPrompt` (po przeglądzie), więc jest w każdym przebiegu, także gdy przycisk pokazał się przy tym naciśnięciu; problem jest wtedy pomijany, bo asercja rzuca znacznik.
- `uia` dla przycisku z drogi powrotnej to stała `next-episode-seamless-button`, bo sonda niesie tylko `nextSeen`, nie `data-uia` tego przycisku.
- `tools/check-netflix-dpad/steps-16-17-home-restart.ps1`: `watchKeysR5` w `$summary`.
- `tools/check-watch-keys-prompt.ps1`: nowe pola symulatora i przypadki `r5-pass`, `r5-key`, `r5-no-ring`, `r5-bar-ring`, `next-in-playing-wait`, `next-in-held`, `next-in-way-back`, `next-late`, `way-back-playing`, `paused-left-no-seek`; `prompt-at-start` i `next-episode` dostosowane; `no-prompt` sprawdza rekord `watch-keys-paused-left` (outcome `seek`). Przypadki `next-in-*` mierzą też `waitPolls` (oczekiwanie kończy się w pierwszym odczycie po pokazaniu przycisku).
- Testy Vitest: `check-watch-prompt.test.ts` (stan `nextAt`/`nextT`, sonda, R5 na prawdziwym driverze; istniejące `toEqual` stanu dostały `nextAt: null, nextT: null`), `check-title-walk.test.ts` (3 przypadki DW-152).
- Próby mutacji (AC 3): `page-expressions.ps1` z HEAD (bez nowej reguły `msWalkStep`, bez `nextAt`): pada 12 testów, w tym 4 nowe przypadki (DW-152, `nextAt`/`nextT`, sonda, R5 przez `nextAt`/stan); po przywróceniu 36 z 36. `Test-WatchR5` zastąpione `return $null`: padają `prompt-at-start`, `next-episode`, `r5-pass`, `r5-key`, `r5-no-ring`, `r5-bar-ring`; po przywróceniu `All watch-keys prompt cases passed.`
- DW-146, DW-147, DW-152: `status: done 2026-11-28` z `resolution`. DW-156: `Update` z klasyfikacją (`no-seek`) i rekordami; wpis zostaje otwarty.
- Żywy przebieg dev: `tools/check-netflix-dpad.ps1`, `netflix-dpad-evidence-20261128-204650`, kod 0, `VERDICT PASS`, `problems []`: rekord `watch-keys-paused-left` (`outcome` `seek`, `dispatched` 1, `sinceRightMs` 202, 4 próbki serii), `summary.watchKeysR5` jest (null, bo przycisk się nie pokazał, więc R5 i `leftAfterMs` nie biegły na żywo; pokrywają je symulator i Vitest), `returnOffsetAfter` 3,92. Znany czerwony krok 14 `watch-keys-paused-left` (DW-156) się nie pojawił. Bramki: `tools/check-netflix-pause.ps1` kod 0 (`netflix-pause-evidence-20261128-205349`, krok 8e bez czerwieni), `tools/check-smoke.ps1 --smoke netflix` kod 0 (`smoke-evidence-20261128-205943`, profile gate shown w przebiegu 1, pominięta w 2).

- Poprawki po przeglądzie (patche, wszystkie z testem): `Test-WatchR5` czyta strażnika jeszcze raz tuż przed OK i bierze `nextSeen` z sondy (przycisk następnego odcinka w czasie 2 s oczekiwania na ring wstrzymuje OK) oraz nie zakłada, że stan strażnika da się odczytać po OK; `Test-NextLeft` zgłasza problem, gdy `nextMs` jest null (strażnik zniknął przy wyjściu); `Stop-OnNextEpisode` (jedno miejsce dla serii f i dla przywrócenia osi czasu w `steps-14-watch-levels.ps1`, z odczytem `stopped` ze strażnika); rekord `paused-left` przed asercją; testy w angielskim; nowe przypadki symulatora `r5-panel-open`, `r5-next-shown`, `next-in-held-back`, `next-guard-gone`, `paused-left-no-key`, `-played-on`, `-out-of-bounds` i test Vitest DW-152 z przerysowaniem przy powtórzonym tytule.
- Limit: `steps-14-watch-keys.ps1` ma dokładnie 600 linii (reguła `check-dpad-verdict.ps1`); następna zmiana tego pliku wymaga najpierw skrócenia.

### Record poleceń (dla etapu weryfikacji)

Wszystko na UM760, na drzewie roboczym nad `4fa3789` (zacommitowanym w tym etapie), w worktree `light-stream`; polecenia uruchomione drugi raz po poprawkach z przeglądu (wartości niżej to ten drugi przebieg, o ile nie napisano inaczej).

| Polecenie | Kod | Wynik |
|-----------|-----|-------|
| `npm ci` w `web/` | 0 | ok |
| `npm run contracts` | 0 | ok |
| `npm run typecheck` | 0 | ok |
| `npm test` | 0 | 59 plików, 2341 testów, w tym nowe przypadki DW-146/DW-147 (`check-watch-prompt.test.ts`) i DW-152 (`check-title-walk.test.ts`) |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-dpad-verdict.ps1` | 0 | `All verdict cases passed.` |
| `... tools/check-watch-keys-prompt.ps1` | 0 | `All watch-keys prompt cases passed.` (wszystkie nowe przypadki PASS) |
| `... tools/check-dpad-title-steps.ps1` | 0 | `All title-step cases passed.` |
| `... tools/check-dpad-login-step.ps1` | 0 | `All login-step cases passed.` |
| `... tools/run-all-check-selftests.ps1` (5.1 i 7 w jednym przebiegu) | 0 | `SELFTESTS PASS: 24 checks x 2 editions, 445.5 s (0 failed runs)` |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` | 0 | ok |
| `... tools/check-netflix-dpad.ps1` (przed poprawkami z przeglądu) | 0 | `VERDICT PASS`, `netflix-dpad-evidence-20261128-204650` |
| `... tools/check-netflix-dpad.ps1` (po poprawkach, przebieg 1) | 1 | `VERDICT FAIL (2 problems)`: `[16] unexpected log warn: windowCommand` i `commandFailed` (`errorCode foregroundDenied` o 21:22:47, w kroku 13: okno spoza aplikacji przejęło pierwszy plan); krok 14 bez problemu, rekord `paused-left` `seek` (`netflix-dpad-evidence-20261128-211838`); powtórka zgodnie z D6 |
| `... tools/check-netflix-dpad.ps1` (po poprawkach, powtórka) | 0 | `VERDICT PASS`, `problems []`, rekord `watch-keys-paused-left` `outcome` `seek`, `summary.watchKeysR5` null (`netflix-dpad-evidence-20261128-212550`) |
| `... tools/check-netflix-pause.ps1` | 0 | `VERDICT PASS`, `netflix-pause-evidence-20261128-205349` |
| `... tools/check-smoke.ps1 --smoke netflix` | 0 | `VERDICT PASS`, `smoke-evidence-20261128-205943` |

Znane czerwone kroki: żaden się nie pokazał (DW-156 krok 14, DW-255 krok 8e, DW-369). Czerwień `foregroundDenied` powyżej nie jest żadnym z nich: to okno spoza aplikacji, powtórka dała PASS. Do etapu weryfikacji: trzy przebiegi `check-netflix-dpad.ps1`, pozostałe `Live (fp-verification stage)` z `## Verification`; `watchKeysR5` i `leftAfterMs` na żywo tylko gdy krok 14 zobaczy przycisk.

## Plan Change Log

## Review Triage Log

### 2026-11-28 — Review pass
- verdicts: 36 findings — high 0, medium 10, low 19, false 6, maybe-false 1
- findings:
  - Blind Hunter:
    - `[medium]` `[patch]` R5 sprawdza następny odcinek ze starego stanu strażnika (`$State.nextAt`), a w oknie 2 s może się on pokazać — patch: `nextSeen` z sondy i ponowny odczyt strażnika tuż przed OK; przypadek `r5-next-shown`.
    - `[low]` `[patch]` Nieczytelny stan strażnika po OK daje `stopped` -1 w notatce — patch: `$null` i osobny problem „could not be read”.
    - `[low]` `[patch]` Droga powrotna f zapisuje `stopped = 0`, `t = null` — patch: `Stop-OnNextEpisode` czyta `stopped` ze strażnika (`t` zostaje nieznane).
    - `[low]` `[reject]` Części c (oczekiwania 5 s) nie kończą się przy `promptSeen` — decyzja D1 planu (c zostaje z odczytem między naciśnięciami; przycisk następnego odcinka w środku odcinka nie występuje, a `Assert-NoWatchPrompt` po oczekiwaniu bierze znacznik); poprawka to zmiana planu i dodatkowa gałąź.
    - `[low]` `[reject]` `leftAfterMs` liczone przed zmianą adresu — tak mówi D1 (odczyt tuż przed `Open-BrowseWithCards`); granica 5 s ma zapas do 5-10 s odliczania.
    - `[low]` `[reject]` Reguła okresu nie obejmuje rzędu kołowego z tytułem powtórzonym w cyklu — D3 definiuje okres jako liczbę różnych tytułów; Netflix rysuje cykl bez powtórzeń, a koszt O(n²) przy 30 kartach jest pomijalny.
    - `[medium]` `[patch]` Brak testu DW-152 dla przerysowania z powtórzonym tytułem (rozstrzyganie `from` przez `msWalkPos`) — patch: przypadek „redraw with the ring on the second element”; pozostałe braki (granica `d = p/2`, kołowy z powtórką) odrzucone jako niskie.
    - `[low]` `[patch]` Nowe tytuły i komentarze testów po polsku, a reguła mówi: kod i komentarze po angielsku — patch: przetłumaczone.
    - `[low]` `[reject]` `sinceRightMs` liczone od odczytu `$skipped`, nie od klawisza w prawo — tak definiuje D4 („od odczytu `$skipped` do naciśnięcia”); pole nazywa to, co mierzy.
    - `[low]` `[reject]` `offsetAfter` bez limitu — D5 (limit 10 s zostaje na odczycie pętli, `offsetAfter` to dowód).
    - `[low]` `[reject]` Symulator liczy `waitPolls` i dodaje cel `prompt` dla każdego OK przy przycisku — test sprawdza zachowanie (oczekiwanie kończy się przy pierwszym odczycie), a cel `prompt` to zachowanie produktu.
    - `[false]` `[reject]` R5 biegnie raz i „zjada” późniejszy przycisk — po pierwszym przycisku krok kończy się „nie dotyczy”, więc późniejszego przycisku w kroku nie ma (D2: raz na przebieg).
  - Edge Case Hunter:
    - `[medium]` `[patch]` `Restore-WatchPosition` w `steps-14-watch-levels.ps1:236` ignoruje `stoppedBy` — patch: `Stop-OnNextEpisode`.
    - `[medium]` `[patch]` `nextMs` null przy wyjściu przechodzi cicho — patch: problem `watch-keys-next-late: the guard state ... is gone`; przypadek `next-guard-gone`.
    - `[low]` `[patch]` Wyjątek `Invoke-PageEvaluate` po OK pomija rekord — patch: `try/catch` wokół odczytu stanu po OK.
    - `[low]` `[patch]` `stoppedAfter` -1 zwracane i zapisane w `watchPrompt` (jak wyżej) — patch: `$null`.
    - `[medium]` `[patch]` Przycisk następnego odcinka w oknie 2 s przed OK (jak pierwszy wiersz) — patch: ponowny odczyt strażnika.
    - `[false]` `[reject]` Chwilowe pominięcie wyłącza R5 na resztę przebiegu — po pierwszym przycisku krok się kończy, więc nie ma później kolejnego przycisku.
    - `[low]` `[patch]` `stopped = 0` i `t = null` w gałęzi f-back (jak wyżej) — patch: `Stop-OnNextEpisode`.
    - `[low]` `[patch]` Brak rekordu `watch-keys-paused-left` przy przycisku w tym naciśnięciu, a opis mówi „w każdym przebiegu” — patch: rekord przed `Assert-NoWatchPrompt`.
    - `[low]` `[reject]` `offset` z odczytu starszego do 5 s przy grającym wideo — D5 tak definiuje pomiar; `offsetAfter` to dowód z późniejszego odczytu.
    - `[medium]` `[patch]` (claim) D1: wołający biorą gałąź następnego odcinka po `stoppedBy`, a przywrócenie osi czasu nie — patch jak wyżej (`Stop-OnNextEpisode`).
    - `[low]` `[patch]` (claim) Opis i macierz: rekord w każdym przebiegu — patch jak wyżej (rekord przed asercją).
    - `[medium]` `[patch]` (claim) `nextMs` null na nowym dokumencie daje przejście bez problemu — patch jak wyżej.
  - Verification Gap Reviewer:
    - `[medium]` `[patch]` Brak testu przerysowania z powtórzonym tytułem — patch: jak w wierszu 7 Blind Huntera.
    - `[medium]` `[patch]` Brak przypadków R5 przy otwartym panelu i przy przycisku następnego odcinka — patch: `r5-panel-open`, `r5-next-shown`.
    - `[medium]` `[patch]` Gałęzie `stoppedBy` (seria f, zatrzymanie przy panelu, oś czasu) bez przypadku — patch dla serii f (`next-in-held-back`) i dla osi czasu (kod wspólny `Stop-OnNextEpisode`); przypadku dla zatrzymania przy panelu nie da się ułożyć w symulatorze bez zmiany kolejności odczytów, więc idzie do `deferred` (low).
    - `[low]` `[patch]` Wyniki `no-key`, `played-on`, `out-of-bounds` bez asercji — patch: `paused-left-no-key`, `-played-on`, `-out-of-bounds`.
    - `[low]` `[reject]` `offset` z odczytu starszego do 5 s (inny opis) — jak w wierszu `offset` wyżej (D5).
  - Intent Alignment Auditor (opis rozbieżności, każda oceniona):
    - `[false]` `[reject]` DW-156: kod nie naprawia ani nie dokumentuje przyczyny — wpis DW-156 ma `Update` z klasyfikacją `no-seek` i decyzją; intencja dopuszcza „zapisuje ją w DW-156 z dowodem”.
    - `[maybe-false]` `[defer]` Ring przed pierwszym klawiszem jest warunkiem R5, a testy stawiają go ręcznie; jeśli produkt go nie stawia, R5 na żywo zawsze „skipped” — rozstrzygnie żywy przebieg z przyciskiem (rekord `watch-keys-r5`); jeśli prawda, byłoby `medium`.
    - `[false]` `[reject]` „`stopped` ≥ 1” zaostrzone do „+1” i cel `prompt` — to zamierzone (D2), silniejszy dowód niż w tekście.
    - `[low]` `[reject]` Czas do opuszczenia mierzony jako `leftAfterMs` przed zmianą adresu — jak w trzecim wierszu Blind Huntera.
    - `[low]` `[reject]` Oczekiwania c bez strażnika (czytanie R1b) — jak w czwartym wierszu Blind Huntera.
    - `[false]` `[reject]` Dodatki (`offsetAfter`, `seeking`, skan wszystkich przycisków) — wynikają z D1 i D5 planu.
    - `[false]` `[reject]` Wpisy DW, kolejność po wpisie 9 i żywe przebiegi nie są w diffie — diff przeglądu objął tylko `tools/` i `web/`; wpisy DW są w `deferred-work.md`, a żywe przebiegi w tym planie.

## Design Notes

**D1. Strażnik w długich oczekiwaniach (DW-146).** Sonda niesie stan strażnika, więc każdy odczyt `Get-WatchProbe` go widzi bez dodatkowego wywołania CDP. Warunek `Wait-For` części e kończy się `$true`, gdy `promptSeen` nie jest null; następne `Assert-NoWatchPrompt` rzuca znacznik jak dziś. Obie pętle serii f przerywają się przy `promptSeen` (klawisz puszcza `finally`), potem `Assert-NoWatchPrompt -Step 'watch-keys-held'`. `Restore-WatchPosition` sprawdza `nextSeen` w każdym obrocie pętli i w warunku swojego `Wait-For`; przy `true` nie wysyła klawisza i zwraca `stoppedBy` z `uia`. Wywołujący po `stoppedBy` idzie gałęzią „przycisk następnego odcinka” (`returnSkipped`, `exitOffset`, /browse od razu). Przed `Open-BrowseWithCards` w tej gałęzi krok czyta `nextMs` i zapisuje go w rekordzie jako `leftAfterMs`; > 5000 to problem `watch-keys-next-late: left N ms after the next-episode button, its countdown is 5-10 s`. Części c (pasek, panele) zostają z odczytem strażnika między naciśnięciami: ich najdłuższe oczekiwanie to 4 s; zapisz to w `resolution` DW-146.

**D2. R5 bez kosztu dla konta (DW-147).** `Test-WatchR5` biegnie raz na przebieg, przy pierwszym przycisku z `Assert-NoWatchPrompt`, przed `throw`. Warunki przed OK: `uia` zaczyna się od `player-skip-`; sonda: `panel` false, `panelKind` null, `ringUia` null; `$WatchDomExpression` daje `ring` równe `uia` w ciągu 2 s. Bez warunku: rekord `watch-keys-r5 { at, uia, checked: false, skipped }` i koniec. Z warunkami: znaczniki `trustedKeyDispatched`, `pageActionResult` i `stopped` strażnika, `Send-Key` OK, potem w ciągu 3 s: `stopped` +1, 0 nowych `trustedKeyDispatched`, ostatni nowy `pageActionResult` ma `target` `prompt`, `ring` dalej równe `uia`. Każdy niespełniony warunek: `Problem "watch-keys-r5: ..."`. Rekord `watch-keys-r5 { at, uia, checked: true, stoppedBefore, stoppedAfter, dispatched, targets, ringAfter }`. Wynik idzie do `$script:watchR5` i do `summary.watchKeysR5`, a powód „nie dotyczy” dostaje `; R5 checked: OK clicked <uia> with no trusted key` albo `; R5 not checked: <skipped>`. Problemy naciśnięcia, które pokazało przycisk, dalej się nie liczą; R5 to nowe naciśnięcie po zobaczeniu przycisku, więc przycisk „zaraz po naciśnięciu” nie daje fałszywej czerwieni (DW-147, reason). Na żywo `progress-card` stoi dziś na początku odcinka (t0 ≈ 1,5 s w `20261128-192944`), więc przycisk pominięcia może się pokazać.

**D3. Krok przechadzki po elementach (DW-152).** `msWalkStep` trzyma też `msWalkEl` (element z ringiem) i `msWalkPos` (jego indeks wśród kart rzędu). Krok: `hrefs` = `href` kart rzędu w kolejności DOM; `from` = indeks `msWalkEl`, gdy jest połączony i w rzędzie, inaczej indeks wystąpienia `msWalkHref` najbliższego `msWalkPos`; brak wystąpienia = `msWalkBroken` jak dziś. `d` = indeks nowego elementu − `from`. Rząd jest kołowy, gdy ma okres `p` < długości (`hrefs[i] === hrefs[i+p]` dla każdego `i`) i `p` = liczba różnych tytułów; wtedy `d` sprowadź modulo `p` do (−p/2, p/2], jak dziś modulo N. W innym rzędzie `d` zostaje. Ten sam element = brak kroku. Ten sam tytuł w innym elemencie: krok według tej reguły (w rzędzie kołowym o cykl daje 0). `titleCount` i pola stanu bez zmian.

**D4. Rekord `watch-keys-paused-left` (DW-156).** Dowód `20261108-081957` (jedyne wystąpienie na obecnej asercji: 1 z 88 przebiegów z rekordami części c od `20261107-213130`, policzone w planie z `measurements.jsonl` na UM760): `paused` true, `keydown` 2 → 3, `t` 3294,209 przed i po 5 s, więc strzałka doszła do strony, a odtwarzacz nie przewinął; odtwarzanie nie szło dalej. Odstęp od strzałki w prawo 0,27 s (inne przebiegi 0,15–0,73 s), więc odstęp tego nie tłumaczy. Rekord w każdym przebiegu: `before` (`t`, `paused`, `readyState`, `seeking`, `keydown`), `sinceRightMs` (od odczytu `$skipped` do naciśnięcia), `series` (próbki `{ s, t, paused, seeking, readyState }` z warunku `Wait-For` części c), `after`, `dispatched` (nowe `trustedKeyDispatched` `ArrowLeft`), `landed`, `bounds`, `inTime`, `outcome`. `outcome`: `seek` (w granicach), `no-key` (0 `trustedKeyDispatched` albo `keydown` bez zmiany), `no-seek` (`paused` true i |`t` po − `t` przed| < 0,5), `played-on` (`paused` false albo `t` rośnie), `out-of-bounds` (inne przewinięcie). Problem: `watch-keys-paused-left: t is ..., expected from ... to ... (outcome <outcome>)`. Decyzja (2026-11-28 (auto), plan 13.10): kontrola nie naprawia `no-seek`, bo strzałka doszła do strony, a nie przewinął odtwarzacz Netflixa; powtórka strzałki ukryłaby to przed bramką. DW-156 dostaje `Update` z tą klasyfikacją i rekordami przebiegów, a krok zostaje znanym czerwonym krokiem z DW-156.

**D5. Pomiar drogi powrotnej (8.21 #3, rodzina DW-156).** `watch-keys-held: 10.04 s from t0 after 0 presses` (`20261115-125709`): pętla zakończyła się bez naciśnięcia w odczycie z odległością ≤ 10 s, a wideo w części f gra, więc odczyt po `Save-WatchDom` i oczekiwaniu był o 0,04 s dalej. `offset` to teraz odległość z odczytu, który zakończył pętlę; 12 naciśnięć bez celu to problem jak dziś. Odczyt po oczekiwaniu idzie do wyniku jako `offsetAfter`, bez problemu. Limit 10 s bez zmiany.

**D6. Znane czerwone kroki (AGENTS.md).** Tylko z tym podpisem i z rekordem: krok 14 `tools/check-netflix-dpad.ps1`, problem `watch-keys-paused-left` (DW-156); `[16] unexpected log warn: inputHookReregistered` (DW-369); krok 8e `tools/check-netflix-pause.ps1`, `none in 40 s` ze stanem strony (DW-255), a pierwszy przebieg z czerwonym 8e powtórz raz. Każdy inny problem to `fail`, także `watch-keys-r5` i `watch-keys-next-late`. Okno spoza aplikacji, które przejmie pierwszy plan, daje powtórkę przebiegu. Ekran `limit` daje „nie dotyczy” z powodem. Odrzucone okno uprawnień: to samo polecenie raz jeszcze, po drugim odrzuceniu „nie dotyczy” z powodem.

## Verification

**Commands:**
- `npm ci`, `npm run contracts`, `npm run typecheck`, `npm test` w `web/` -- expected: kod 0, nowe przypadki DW-146, DW-147, DW-152 przechodzą.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-dpad-verdict.ps1`, to samo dla `tools/check-watch-keys-prompt.ps1`, `tools/check-dpad-title-steps.ps1`, `tools/check-dpad-login-step.ps1` -- expected: każdy kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-all-check-selftests.ps1` i to samo w `pwsh` -- expected: 0 nieudanych przebiegów w 5.1 i 7.
- Próby mutacji z AC 3 -- expected: test pada bez zmiany, przechodzi z nią.
- `git diff --stat` -- expected: zmienione pliki bez zmiany całego pliku (CRLF zachowane).
- Dev, jeden żywy przebieg (lekcja epiki: zmieniona kontrola biegnie na żywo już w dev): `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, potem `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` -- expected: kod 0 albo tylko krok z D6; rekordy z AC 5; wynik zapisany w Implementation Notes.

**Live (fp-verification stage):**
- `tools/check-netflix-dpad.ps1` trzy przebiegi na bieżącej maszynie -- expected: każdy kod 0 albo tylko znany czerwony krok z D6 z wpisem DW; w każdym `measurements.jsonl` jest rekord `watch-keys-paused-left` z `outcome`, a `summary` ma `watchKeysR5`; gdy krok 14 widział przycisk, jest rekord `watch-keys-r5` i, przy przycisku następnego odcinka, `leftAfterMs` ≤ 5000.
- `tools/check-netflix-pause.ps1` -- expected: kod 0 albo tylko krok 8e (DW-255) po jednej powtórce.
- `--smoke netflix` (`tools/check-smoke.ps1`) -- expected: przechodzi.
- Po przebiegach: DW-156 dostaje `Update` z folderami dowodów i `outcome` każdego przebiegu.

## Auto Run Result

Status: built (etap dev `bmad-build-auto 13.10 full`), 2026-11-28, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series).

**Zmiana.** Krok 14 `tools/check-netflix-dpad.ps1`: strażnik zapisuje przycisk następnego odcinka osobno, a sonda niesie jego stan, więc oczekiwania części e, serie f i droga powrotna kończą się przy przycisku bez dalszych klawiszy (DW-146); R5 sprawdza jedno OK przy przycisku pominięcia z ringiem (DW-147); ścieżka tytułów liczy po elementach (DW-152); rekord `watch-keys-paused-left` z klasyfikacją wyniku i pomiar drogi powrotnej z odczytu kończącego pętlę (DW-156).

**Pliki.** `tools/check-netflix-dpad/page-expressions.ps1` (strażnik, sonda, `msWalkStep`), `steps-14-watch-keys.ps1` (R5, droga powrotna, rekord paused-left, `Stop-OnNextEpisode`), `steps-14-watch-levels.ps1` (przywrócenie osi czasu przy przycisku następnego odcinka), `steps-16-17-home-restart.ps1` (`watchKeysR5` w `summary`), `tools/check-watch-keys-prompt.ps1` (17 nowych przypadków symulatora), `web/page/drivers/netflix/check-watch-prompt.test.ts` i `check-title-walk.test.ts` (nowe przypadki), `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (DW-146, DW-147, DW-152 `done`; DW-156 `Update`).

**Przegląd.** 36 ustaleń: wysokich 0, średnich 10, niskich 19, fałszywych 6, `maybe-false` 1. Patche: 6 grup średnich (R5 przed OK, `stoppedBy` w osi czasu, `nextMs` null, test DW-152, przypadki R5, test serii f) i 10 niskich (ten sam kod lub test); zdeferowane: 2 (ring R5 na żywo — `medium` niezweryfikowane; zatrzymanie przy panelu w symulatorze — `low`); odrzucone ze względu na decyzje D1, D3, D4, D5 planu lub brak szkody: reszta (powody w logu wyżej).

**Weryfikacja.** Rekord poleceń w `## Implementation Notes`: web `contracts`/`typecheck`/`test` (2341) kod 0; cztery skrypty `check-*` kod 0; `run-all-check-selftests.ps1` w 5.1 i 7: SELFTESTS PASS: 24 checks x 2 editions, 445.5 s (0 failed runs); żywo `check-netflix-dpad.ps1` kod 0 (`-204650`, `-212550`; środkowy przebieg `-211838` czerwony przez `foregroundDenied`, powtórzony), `check-netflix-pause.ps1` kod 0, `--smoke netflix` kod 0.

**Ryzyka.** (1) `followup_review_recommended: true`: po przeglądzie zmieniły się `Test-WatchR5`, `Test-NextLeft` i droga powrotna w osi czasu (6 średnich patchy), a gałąź R5 z prawdziwym przyciskiem i `Stop-OnNextEpisode` w osi czasu nie biegły na żywo. (2) `steps-14-watch-keys.ps1` ma 600 linii (limit). (3) DW-156 zostaje otwarty do następnego wystąpienia `no-seek` z rekordem z nowego pola.

(Poprzedni wpis, etap planu:)

Status: ready-for-dev (etap planu, `bmad-build-auto 13.10 full. Halt after planning.`), 2026-11-28, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Plan spełnia standard READY FOR DEVELOPMENT; bez kodu i bez żywych przebiegów w tym etapie. Dowody DW-156 i 8.21 #3 w D4 i D5 pochodzą z istniejących folderów `netflix-dpad-evidence-*` (tylko odczyt).

## Verification checks

Etap weryfikacji, 2026-11-28, UM760 (MEDIASTATION, F7BSI, EliteMini Series). HEAD `34df77d1ff15c5fa1057cb2ddedaa16c3f05c371` (drzewo czyste, bez zbłąkanych plików `tools/sed*`). Aplikacja zbudowana z HEAD: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, kod 0. Przebiegi od ok. 21:46 do 22:29 czasu lokalnego; foldery dowodów w `%LOCALAPPDATA%\MediaStation\logs\`.

| Scenariusz | Polecenie lub działanie | Kto | Wynik | Dowód |
|---|---|---|---|---|
| `verify`: cztery skrypty `check-*` kod 0 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-dpad-verdict.ps1`, `check-watch-keys-prompt.ps1`, `check-dpad-title-steps.ps1`, `check-dpad-login-step.ps1` | this stage | pass | każdy kod 0: `All verdict cases passed.`, `All watch-keys prompt cases passed.`, `All title-step cases passed.`, `All login-step cases passed.` |
| AC 1: PASS dla każdego nowego przypadku symulatora | ten sam `check-watch-keys-prompt.ps1` | this stage | pass | PASS: `prompt-at-start`, `r5-pass`, `r5-key`, `r5-no-ring`, `r5-bar-ring`, `next-in-playing-wait`, `next-in-held`, `next-in-way-back`, `next-late`, `way-back-playing`, `paused-left-no-seek`, `r5-panel-open`, `r5-next-shown`, `next-in-held-back`, `paused-left-no-key`, `paused-left-played-on`, `paused-left-out-of-bounds` |
| `verify`/AC 2: `web/` `npm run contracts`, `typecheck`, `npm test` | te trzy polecenia | this stage | pass | kody 0, 59 plików, 2341 testów; `check-watch-prompt.test.ts` i `check-title-walk.test.ts`: 37 testów, w tym przypadki DW-146, DW-147 i DW-152 |
| AC 3: próba mutacji (bez nowej reguły `msWalkStep` i bez `nextAt`) | `page-expressions.ps1` z `36e0682` w miejsce bieżącego, `npm test -- check-watch-prompt check-title-walk`, potem przywrócenie | this stage | pass | z wersją bazową padło 14 testów (11 w `check-watch-prompt`, 3 w `check-title-walk`, w tym 3 przypadki DW-152); po przywróceniu 37 z 37, `git status` czysty |
| AC 3: próba mutacji `Test-WatchR5` | rekord dev, część Implementation Notes | dev #1 | pass | `Test-WatchR5` jako `return $null`: padają `prompt-at-start`, `next-episode`, `r5-pass`, `r5-key`, `r5-no-ring`, `r5-bar-ring`; po przywróceniu `All watch-keys prompt cases passed.` (nie uruchamiane drugi raz) |
| `verify`/AC 4: `tools/run-all-check-selftests.ps1` w 5.1 i 7 | rekord dev (polecenie, kod 0, `SELFTESTS PASS: 24 checks x 2 editions, 445.5 s (0 failed runs)`), z przebiegu po poprawkach z przeglądu; kod od tego czasu się nie zmienił (`34df77d` to ten sam stan) | dev #1 | pass | czytane z rekordu poleceń; nie uruchamiane drugi raz |
| AC 6: `deferred-work.md` | czytanie wpisów | this stage | pass | DW-146 (l. 1475), DW-147 (l. 1493), DW-152 (l. 1561) mają `status: done 2026-11-28`, DW-152 z `resolution`; DW-156 (l. 1617) ma `Update 2026-11-28 (auto)` z klasyfikacją `no-seek` i trzema żywymi przebiegami dev |
| Żywe: `tools/check-netflix-dpad.ps1` przebieg 1 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` | this stage | pass | kod 0, `VERDICT PASS`, `problems []`; `netflix-dpad-evidence-20261128-214724`; `watch-keys-paused-left` `outcome` `seek`, `sinceRightMs` 242; `summary.watchKeysR5` jest (null) |
| Żywe: D-pad przebieg 2 | to samo | this stage | pass | kod 0, `VERDICT PASS`, `problems []`; `netflix-dpad-evidence-20261128-215424`; `outcome` `seek`, `sinceRightMs` 242; `watchKeysR5` null |
| Żywe: D-pad przebieg 3 | to samo | this stage | not-counted | kod 1, `VERDICT FAIL (3 problems)`: `[16] unexpected log warn: inputHookReregistered` (znany czerwony krok DW-369, `reason silentHold` 22:02:29), oraz `[16] windowCommand` i `commandFailed` (`ShowShell` `ForegroundDenied`, `errorCode foregroundDenied`, 22:05:11): okno spoza aplikacji przejęło pierwszy plan, więc przebieg powtórzony zgodnie z briefem; `netflix-dpad-evidence-20261128-220116`; krok 14 czysty (`outcome` `seek`, `sinceRightMs` 217) |
| Żywe: D-pad przebieg 3 (powtórka) | to samo | this stage | pass | kod 0, `VERDICT PASS`, `problems []`; `netflix-dpad-evidence-20261128-220816`; `outcome` `seek`, `sinceRightMs` 291; `watchKeysR5` null |
| Żywe: rekordy DW-156, `summary.watchKeysR5` | `measurements.jsonl` czterech przebiegów | this stage | pass | każdy ma jeden rekord `watch-keys-paused-left` z `outcome` `seek` i polami z D4 (`before`, `sinceRightMs`, `series`, `after`) oraz pole `watchKeysR5` w `summary` |
| Żywe: rekord `watch-keys-r5`, `leftAfterMs`, DW-146 na żywo | `measurements.jsonl` czterech przebiegów | this stage | not-applicable | `watchKeysR5` jest null w każdym przebiegu: krok 14 nie zobaczył przycisku pominięcia ani następnego odcinka, więc nie ma rekordu `watch-keys-r5` ani `leftAfterMs`, a plan wymaga ich tylko gdy krok widział przycisk. Gałęzie pokrywają symulator (17 przypadków PASS) i Vitest; to jest otwarte ryzyko z `deferred` (ring R5 na żywo) |
| Żywe: `tools/check-netflix-pause.ps1`, przebieg 1 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1` | this stage | not-counted | kod 1, `VERDICT FAIL (7 problems)` w kroku 9b (`close from /watch`: `closeResolved outcome timeout`, brak `pageHello`; `netflix-pause-evidence-20261128-221532`). To nie jest krok 8e (DW-255) ani inny znany czerwony krok. Zmiana dotyczy tylko `tools/` i testów, bez `web/page` i `src/`, więc produktu nie zmieniła; powtórka tego samego polecenia raz |
| Żywe: `check-netflix-pause.ps1`, powtórka | to samo | this stage | pass | kod 0, `VERDICT PASS`, bez problemów; `netflix-pause-evidence-20261128-222138` |
| Żywe: `tools/check-smoke.ps1 --smoke netflix` | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-smoke.ps1 --smoke netflix` | this stage | pass | kod 0, `VERDICT PASS`; `smoke-evidence-20261128-222742` |
| Smoke: aplikacja z HEAD | `dotnet publish` powyżej, uruchamiana przez trzy kontrole | this stage | pass | kody 0; kontrole wystartowały aplikację i okno przez proces |

Uwagi: (1) przebieg 1 kontroli pauzy z czerwonym krokiem 9b nie jest wynikiem zmiany (tylko `tools/` i testy), ale nie jest też znanym czerwonym krokiem z AGENTS.md; powtórka dała PASS, więc to prawdopodobnie przejściowy czas oczekiwania `pageHello` (domysł). Ticket Lead może to zapisać jako obserwację. (2) Rekord DW-156 `Update` z czterema nowymi folderami dowodów (`-214724`, `-215424`, `-220116`, `-220816`, każdy `outcome` `seek`) nie został dopisany do `deferred-work.md`, bo ten etap zapisuje tylko plan: dane są tu. (3) Głośność i prędkość wróciły do wartości przed przebiegiem (kontrole same je przywracają; nie zmieniano ich ręcznie). Nie klikano kontrolki następnego odcinka ani pozycji panelu odcinków.

Verification verdict: pass

## Independent review

Przegląd niezależny (`bmad-review`, pełny: soczewki adversarial, edge-case-hunter, verification-gap), 2026-11-28/29, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Treść: diff gałęzi `ticket/13.10-kontrola-d-pada-na-watch-straznik-przycisku-w` od `36e0682` do `b25ba02`; `claims` (tylko dla edge-case-hunter): ten plan i opisy commitów. `also_consider` z briefu: `Test-WatchR5`, `Test-NextLeft` i droga powrotna osi czasu po 6 średnich patchach dev oraz gałąź R5 bez żywego przebiegu. Sekcja przeglądu dev w tym planie nie była dowodem dla przeglądu.

### Triage

37 ustaleń: verification-gap 6 (VG), edge-case-hunter 14 (EC), adversarial 17 (ADV). Ustalenia o tym samym miejscu z kilku soczewek mają jeden wiersz. Patch: 12 wierszy, defer: 8 (DW-370 do DW-373), reject: 6.

| Ustalenie | Decyzja | Co zrobiono albo powód |
|---|---|---|
| VG1, ADV2: ponowny odczyt strażnika przed OK R5 (patch dev) nie ma przypadku; `r5-next-shown` kończy się na wcześniejszym `$State.nextAt` | patch | przypadki `r5-next-in-ring-wait` (przycisk następnego odcinka w czasie 2 s oczekiwania na ring) i `r5-guard-gone-before-ok` (strażnik nieczytelny przed OK); oba bez OK |
| VG2, ADV3: trzy z czterech warunków po OK R5 nie mogą paść w symulatorze | patch | przypadki `r5-not-stopped`, `r5-ring-lost`, `r5-guard-gone-after-ok`; każdy sprawdza dokładne problemy `watch-keys-r5:` i pole rekordu |
| VG3, ADV4: zatrzymanie drogi powrotnej osi czasu (`steps-14-watch-levels.ps1`) bez przypadku | patch | przypadek `next-in-timeline-back`: `at` `watch-keys-timeline-restore`, bez rekordu `watch-keys-timeline-seek`, bez klawisza po przycisku, /browse raz |
| VG4: przerwanie pętli serii f przy przycisku nie jest obserwowane | patch | `next-in-held` liczy odczyty sondy przy przycisku (`probePolls` 4: pętla, R5, wyjście) |
| VG5, ADV12: `Stop-OnNextEpisode` daje `stopped` 0 i `t` null, gdy strażnik jest nieczytelny albo zna `nextT` | patch | `stopped` i `t` z jednego odczytu strażnika (`nextT`), null przy błędzie; `next-in-held-back` sprawdza `stopped` 2 i `t` |
| EC2, ADV1: R5 liczy `trustedKeyDispatched` zaraz po wyniku OK, a spóźnione strzałki serii f mogą przyjść po znaczniku | patch | 500 ms po wyniku (jak `Press-WatchKeyDom`), liczone tylko klawisze inne niż strzałki; przypadek `r5-late-arrow` |
| EC4, EC5, ADV7 (część): po zatrzymaniu przy panelu krok czeka do 8 s na zniknięcie ringu paska bez strażnika, a gałąź bez drogi powrotnej nie mierzy `leftAfterMs` | patch | oczekiwanie kończy się przy `nextSeen`; gałąź bez drogi powrotnej woła `Test-NextLeft`; przypadek `panel-stop-next` |
| EC6, EC13 (claim): oczekiwania części c trwają do 5 s, a `resolution` DW-146 mówi „najdłuższe 4 s” | patch | oba oczekiwania c kończą się przy `promptSeen` (jak e); przypadek `next-in-paused-wait`; DW-146 dostał `Update` z poprawką zdania |
| ADV11: na pauzie przewinięcie do przodu dostaje `outcome` `played-on` | patch (auto, zmiana D4) | `played-on` tylko przy `paused` false; nowy wynik `prompt`, gdy przycisk zakończył oczekiwanie (wtedy problem i tak się nie liczy) |
| EC12: powód `skipped` R5 niesie tekst wyjątku do `measurements.jsonl` | patch | stały powód `the probe failed`, tekst wyjątku tylko w `Note` |
| ADV14: DW-147 ma `status: done`, choć R5 nie biegło na żywo | patch | wpis zostaje `done` (zmiana kontroli to rozwiązanie z `verify`), z `Update`, który nazywa brak żywego dowodu, i nowy wpis DW-371 |
| ADV16: `steps-14-watch-keys.ps1` ma 600 linii, a poprawki dodają linie | patch | `Test-WatchR5`, `Test-NextLeft` i `Stop-OnNextEpisode` przeniesione do `steps-14-watch-levels.ps1` (ładowany przed plikiem kroku w kontroli i w symulatorze); bez nowego pliku, lista `$dpadFiles` bez zmian; 535 i 387 linii |
| VG6, ADV14 (część): R5 z ringiem, który stawia produkt, nie biegło na żywo | defer | DW-371 (medium, niezweryfikowane; z `deferred` planu) |
| ADV6: oczekiwania części a i b nie kończą się przy przycisku | defer | DW-370 (1): `progress-card` stał zawsze na początku lub w środku odcinka |
| EC3, ADV13: pętla f lub oczekiwanie e skończone przy `promptSeen`, a asercja nie odczyta strażnika | defer | DW-370 (3): tylko fałszywa czerwień, bez szkody dla konta; wymaga wyjątku CDP albo nowego dokumentu w tej samej chwili |
| ADV5: brak rekordu `watch-keys-timeline-seek`, gdy droga powrotna osi czasu stanie przy przycisku | defer | DW-370 (4): rekord `watch-keys-not-applicable` i `-back` nazywają przyczynę |
| ADV8: po `stoppedBy` `Restore-WatchPosition` jeszcze zapisuje DOM i czeka na klawisze | defer | DW-370 (5): `leftAfterMs` mierzy ten czas, a oczekiwanie kończy się przy pierwszym odczycie, gdy klawisze doszły |
| VG6 (część): droga powrotna po zatrzymaniu przy panelu bez przypadku | defer | DW-370 (6), jak `deferred` planu |
| ADV9, ADV10, EC9, EC10: `msWalkStep` przy tym samym węźle z nowym `href`, krótkim rzędzie `[1,2,3,1]` i karcie bez `href` | defer | DW-372: kroki o jeden element są poprawne; kroki 5 i 6 zielone w 7 żywych przebiegach 13.10 |
| ADV15: wykluczenie znanego czerwonego kroku 14 po numerze ukryłoby `watch-keys-r5` i `watch-keys-next-late` | defer | DW-373 (medium): `$ExcludedSteps` jest dziś puste, więc kod wyjścia łapie oba problemy; zmiana dotyczy werdyktu całej kontroli |
| EC1, EC14 (claim): `leftAfterMs` czytane przed `Open-BrowseWithCards` | reject | decyzja D1; między odczytem a nawigacją są tylko `Add-Jsonl` i jedno wywołanie CDP (milisekundy); ten sam powód co w przeglądzie dev |
| ADV7 (reszta): po zatrzymaniu przy panelu `next-late` daje drugi powód w werdykcie | reject | późne wyjście po przycisku jest prawdziwym ryzykiem dla konta, więc drugi problem jest zamierzony |
| EC7: nowy dokument w c zeruje `keydown`, więc `outcome` może być zły | reject | rekord ma surowe odczyty przed i po; nowy dokument w c nie wystąpił w żadnym przebiegu |
| EC8: nowy dokument w czasie oczekiwania R5 na ring | reject | strażnik wraca tylko przez `Assert-NoWatchPrompt`, więc na nowym dokumencie odczyt daje null i R5 nie naciska OK |
| EC11: w rzędzie kołowym o okresie 2 krok w lewo liczy się jako w prawo | reject | w cyklu dwóch tytułów oba kierunki dają ten sam tytuł; reguła bazowa (modulo N) działała tak samo |
| ADV17: `g.nextAt !== null` przy `undefined` | reject | stan strażnika tworzy tylko `$WatchPromptGuardTemplate`, który ustawia każde pole (`nextAt: null`) |

### Zmiany przeglądu

- `tools/check-netflix-dpad/steps-14-watch-keys.ps1`: oczekiwania c przy `promptSeen`, `outcome` (`prompt`, węższe `played-on`), gałąź zatrzymania przy panelu przy `nextSeen`, opis kroku; trzy funkcje przeniesione (535 linii).
- `tools/check-netflix-dpad/steps-14-watch-levels.ps1`: `Test-WatchR5` (stały powód, 500 ms, bez strzałek), `Test-NextLeft`, `Stop-OnNextEpisode` (`stopped`/`t` z jednego odczytu) (387 linii).
- `tools/check-watch-keys-prompt.ps1`: pola symulatora `nextT`, `guardThrows`, `onDom`, `pendingAfter`, `probePolls`, `nextAtStop`; 9 nowych przypadków, `next-in-held` i `next-in-held-back` zaostrzone.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: `Update` w DW-146, DW-147, DW-156; nowe DW-370, DW-371, DW-372, DW-373.

### Dowody

Wszystko na UM760 (MEDIASTATION, F7BSI, EliteMini Series), w worktree `light-stream`, na drzewie roboczym nad `b25ba02` z poprawkami przeglądu.

| Polecenie | Kod | Wynik |
|---|---|---|
| Próby mutacji: każda poprawka cofnięta osobno, potem `tools/check-watch-keys-prompt.ps1` (5.1) | - | 7 z 7 wykrytych: przerwanie pętli f → pada `next-in-held`; ponowny odczyt przed OK → `r5-next-in-ring-wait`; filtr strzałek → `r5-late-arrow`; zatrzymanie osi czasu → `next-in-timeline-back`; `promptSeen` w c → `next-in-paused-wait`; `nextSeen` po zatrzymaniu przy panelu → `panel-stop-next`; `stopped` ze strażnika → `next-in-held-back`; po każdej próbie plik przywrócony (`git diff` tylko z poprawkami) |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-dpad-verdict.ps1` | 0 | `All verdict cases passed.` (limit 600 linii, ASCII, CRLF) |
| `... tools/check-watch-keys-prompt.ps1` | 0 | `All watch-keys prompt cases passed.` (wszystkie 9 nowych przypadków PASS) |
| `... tools/check-dpad-title-steps.ps1` | 0 | `All title-step cases passed.` |
| `... tools/check-dpad-login-step.ps1` | 0 | `All login-step cases passed.` |
| `tools/check-checks-module.ps1`, `tools/check-run-entries.ps1` w 5.1 i w pwsh 7 | 0 | `All module cases passed.`, `All Get-RunEntries cases passed.` (obie edycje) |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-all-check-selftests.ps1` | 0 | `SELFTESTS PASS: 24 checks x 2 editions, 440.1 s (0 failed runs)` |
| `web/`: `npm run contracts`, `npm run typecheck`, `npm test` | 0 | trzy kody 0 (`check-watch-prompt.test.ts` i `check-title-walk.test.ts` czytają `page-expressions.ps1`, bez zmian w przeglądzie) |
| `dotnet test` | 0 | 5444 testy: 5443 zaliczone, 1 pominięty, 0 nieudanych |
| Żywe: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` (bez `-EpisodePrompts`) | 0 | `VERDICT PASS`, `netflix-dpad-evidence-20261128-231216`; `watch-keys-paused-left` `outcome` `seek`, `sinceRightMs` 312, `dispatched` 1; `watch-keys-held` powrót 1 naciśnięcie, `offset` −0,5; `summary.watchKeysR5` null (przycisk się nie pokazał), `problems` 0 |

Żywy przebieg był dozwolony, bo poprawki zmieniają kod, który kontrola wykonuje na żywo (przeniesione funkcje, warunki oczekiwań c). Znane czerwone kroki (DW-156, DW-255, DW-369) się nie pokazały. Nie klikano kontrolki następnego odcinka ani pozycji panelu odcinków. `check-netflix-pause.ps1` i `--smoke netflix` nie uruchamiane: przegląd nie zmienia `web/page` ani tych kontroli, a etap weryfikacji dał im PASS na tym samym produkcie.

Werdykt przeglądu: poprawki zastosowane i zweryfikowane; zostają DW-370 do DW-373 i otwarte ryzyko DW-371 (R5 na żywo).
