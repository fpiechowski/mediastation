---
title: 'Kontrola D-pada na watch: strażnik przycisku w długich oczekiwaniach (DW-146), gałąź R5 bez -EpisodePrompts (DW-147), ścieżka tytułów z powtórką (DW-152) i wariant paused-left (DW-156)'
type: 'chore'
ticket: '10'
created: '2026-11-28'
status: ready-for-dev
baseline_revision: '36e068217adf52efe6d12a5fe7dc7b340caf60cf'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: ['oversized']
deferred: []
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

## Plan Change Log

## Review Triage Log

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

Status: ready-for-dev (etap planu, `bmad-build-auto 13.10 full. Halt after planning.`), 2026-11-28, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Plan spełnia standard READY FOR DEVELOPMENT; bez kodu i bez żywych przebiegów w tym etapie. Dowody DW-156 i 8.21 #3 w D4 i D5 pochodzą z istniejących folderów `netflix-dpad-evidence-*` (tylko odczyt).
