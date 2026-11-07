---
title: 'Krok 14 kontroli D-pada: przycisk pominięcia czołówki na pozycji progress-card'
type: 'bugfix'
ticket: '34'
created: '2026-11-07'
status: 'built'
baseline_revision: '0ed2f5a39e2d2145fd67d6a1bb17944c8dde1df2'
route: 'full'
route_source: 'auto'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: true
context: []
warnings: ['oversized']
deferred:
  - summary: >-
      Po kliku player-skip-intro przy wstrzymanym wideo odtwarzacz Netflixa stoi, a strzałki (trustedKeyDispatched) nie przewijają.
    evidence: |-
      S3 przebieg 2 (netflix-dpad-evidence-20261106-222235): po drugim OK, które kliknęło przycisk czołówki przy pauzie, t stało, a trzymana strzałka dała 8 trustedKeyDispatched i 0 przewinięć. Nie wiadomo, czy to zachowanie odtwarzacza Netflixa po własnym przycisku, czy produktu. Rozstrzygnie przebieg z pozycją w czołówce: pauza, OK na przycisku, potem strzałki; wymaga stanu konta, którego kontrola sama nie ustawia.
    location: >-
      web/page/drivers/netflix/driver.ts:526
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Problem:** Krok 14 `tools/check-netflix-dpad.ps1` zakłada, że na pozycji `progress-card` nie ma przycisku odtwarzacza. W S3 (2026-11-06) `progress-card` był odcinkiem w czołówce (t 0–100 s), gdzie produkt zgodnie z R5 (wpis 14) stawia ring na `player-skip-intro` i OK go klika; kontrola liczyła to jako błąd pauzy i strzałek. Przyczyna jest w kontroli (kryterium 6), nie w regule nakładki.

**Approach:** Krok 14 instaluje na stronie strażnika przycisków odtwarzacza (`PROMPTS` drivera): zapisuje każde pokazanie i zatrzymuje klik na nich, żeby konto nie przeskoczyło czołówki. Zanim krok oceni dany klawisz, sprawdza stan strażnika. Gdy przycisk się pokazał, reszta kroku nie dotyczy, z podanym powodem (gałąź przycisku R5 sprawdza krok 15). Pozycja wraca wtedy w okolice t0, a strona wychodzi na `/browse`. Zapis DOM przy każdym klawiszu zostaje jako dowód (kryterium 1).

## Boundaries & Constraints

**Always:** Wynik „nie dotyczy” kroku 14 działa jak brak `progress-card`: kod wyjścia się nie zmienia, `watchKeysRan` jest false, a `watchKeysNotApplicable` ma powód. Werdykt PASS mówi wprost, że klawisze nie przeszły, i podaje powód. Do dowodów idą tylko liczby, wartości logiczne i `data-uia`. Pierścień na przycisku spoza `PROMPTS` (nakładka, R18) dalej daje problem. Pozycja konta kończy krok najwyżej 10 s od t0. Przed wyjściem z dokumentu `console.info.msKeydown` się zeruje.

**Never:** Bez zmian w `web/page/` (produkt działa zgodnie z R5 i R18). Bez przewijania ponad to, co krok robi dziś, bez ekranów przerywających na prawdziwym koncie i bez `-EpisodePrompts`. Bez zmian kroków innych niż 14: ich problemy należą do wpisu 35. Bez nowych metod CDP. Bez `Runtime.enable`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Bez przycisku | `progress-card` w środku odcinka (dziś t≈3268 s) | krok 14 jak dotąd, bez problemu, `watchKeysRan` true | — |
| Przycisk przy starcie | czołówka pokazana w `a` albo przed pierwszym OK | brak problemów kroku 14, wpis `watch-keys-not-applicable` z `at`, `uia`, `t`, klik zatrzymany | powrót do t0 tylko, gdy \|t−t0\| > 10 |
| Przycisk w trakcie | lewo cofa w czołówkę (S3 przebieg 2) | „nie dotyczy” od następnego klawisza; problemy klawisza, przy którym przycisk się pokazał, nie liczą się | to samo |
| Pierścień bez przycisku | ring na przycisku spoza `PROMPTS` | problem `rings` jak dotąd | — |

</intent-contract>

## Code Map

- `tools/check-netflix-dpad/steps-14-watch-keys.ps1` -- krok 14. Ma już (z planowania) `Save-WatchDom` i `Press-WatchKeyDom`, które zapisują przed każdym klawiszem i po nim rekord `watch-keys-dom` (`prompts`, `overlay`, `ring`, `t`, `paused`). Komentarz nagłówka opisuje krok, a jego treść idzie też do pomocy skryptu.
- `tools/check-netflix-dpad/page-expressions.ps1` -- `$WatchDomTemplate` (z planowania), `$WatchProbeTemplate`, `$PromptWatchTemplate` (wzorzec strażnika z kroku 15: stan na `console.info`, przechwycenie `click` na `window`, reguła „shown”).
- `tools/check-netflix-dpad/helpers.ps1:414` -- `Press-WatchKey`. Jego asercję `trustedKeyDispatched` używa też krok 15, więc ta funkcja zostaje bez zmian.
- `tools/check-netflix-dpad.ps1:411` -- podstawienie `__RING__`; `:514` `$watchWords`; `$summary` w `steps-16-17-home-restart.ps1:42`; `:36` `$rejectedExpected` zależy od `$watchKeysRan`.
- `web/page/drivers/netflix/driver.ts:59,63` -- `PROMPTS`, `CHROME`, które kontrola odwzorowuje (tylko do odczytu).
- `web/page/drivers/netflix/fixtures/watch-skip-intro.html`, `watch.html` -- fixture'y do testu strażnika.
- `tools/check-watch-keys-prompt.ps1` -- samotest przepływu kroku 14 bez Netfliksa (dodany w budowie, Plan Change Log).
- `web/vitest.config.ts` -- `server.fs.allow` dla `../tools/check-netflix-dpad` (dodane w budowie, Plan Change Log).
- `_bmad/custom/fp-orchestrator.toml` -- `merge_checks` dla zmian w `tools/check-netflix-dpad*` (dodane w przeglądzie niezależnym).

## Tasks & Acceptance

**Execution:**
- [x] `tools/check-netflix-dpad/page-expressions.ps1` -- dodać `$WatchPromptGuardTemplate` (`__RING__` niepotrzebny): stan `console.info.msWatchPrompt` {`seenAt`, `uia`, `t`, `stopped`}. Interwał 50 ms szuka pokazanego przycisku `PROMPTS` w `watch-video` (reguła `shown` z `$WatchDomTemplate`), a `click` w fazie capture na `window` przy celu w `PROMPTS` zapisuje i zatrzymuje klik (`stopImmediatePropagation`, `preventDefault`). Ponowne wywołanie zastępuje poprzednie. Dodać też `$WatchPromptStateExpression`, który zwraca ten stan jako JSON. -- strażnik widzi przycisk, którego zapis przed klawiszem nie złapał (S3 przebieg 1: przycisk i OK w 0,4 s).
- [x] `tools/check-netflix-dpad/steps-14-watch-keys.ps1` -- zainstalować strażnika po `Wait-PageScreen`. `Press-WatchKeyDom` przed klawiszem i po nim sprawdza strażnika, a przy przycisku rzuca znacznik `watch-prompt:`. Po klawiszu robi to przed własną asercją `trustedKeyDispatched`: rozbić `Press-WatchKey` na wysłanie i ocenę w kopii tylko dla kroku 14 albo dodać tam opcjonalny `-Gate` scriptblock wołany przed `Problem`. Do tego sprawdzenie strażnika przed asercjami każdej części `a`–`f` i po serii trzymanej. Ciało od `a` do końca `f` objąć `try`/`catch` na tym znaczniku. W `catch`: wpis `watch-keys-not-applicable` (`at`, `uia`, `t`, `t0`), `Note`, powrót do t0 pętlą z `f` (wydzielić `Restore-WatchPosition`), wyzerowanie `msKeydown`, `Open-BrowseWithCards`, `$watchKeysRan = $false` i `$watchKeysNotApplicable = <powód>`. Inny wyjątek przechodzi dalej. Zaktualizować nagłówek kroku. -- kryteria 1, 2, 5, 6.
- [x] `tools/check-netflix-dpad.ps1` -- podstawienie wyrażeń strażnika. `$watchWords` bez kart albo z przyciskiem podaje powód. Opis kroku 14 w pomocy (sonda czyta też `data-uia` przycisków). -- werdykt nazywa „nie dotyczy”.
- [x] `tools/check-netflix-dpad/steps-16-17-home-restart.ps1` -- `watchKeysNotApplicable` w `$summary`. -- dowód w `measurements.jsonl`.
- [x] `web/page/drivers/netflix/check-watch-prompt.test.ts` -- Vitest. Wyciąga `$WatchPromptGuardTemplate`/`$WatchPromptStateExpression` z `tools/check-netflix-dpad/page-expressions.ps1` (here-string po nazwie) i uruchamia go w jsdom. Na `watch-skip-intro.html` z prostokątem przycisku w ekranie: OK przez `netflixDriver.onAction` klika przycisk, strażnik ma `uia` `player-skip-intro`, `stopped` 1, a handler przycisku nie dostał kliku. Na `watch.html`: `seenAt` null, `stopped` 0. -- regresja zasady kontroli przy regule produktu (krok „Turn every acceptance failure into a regression test”).

**Acceptance Criteria:**
- Given dowody S3 (`netflix-dpad-evidence-20261106-221729`, `-222235`) i przebieg 20261107-210605 z rekordami `watch-keys-dom`, when plan je porównuje, then Implementation Notes nazywają przyczynę z dowodem (kryterium 1).
- Given UM760 i `progress-card` bez przycisku, when idą 3 kolejne pełne przebiegi `tools/check-netflix-dpad.ps1`, then żaden nie ma problemu `[14]`, `watchKeysRan` jest true, a plan ma ścieżki dowodów i wymienia problemy innych kroków (kryterium 2 na żywo, kryterium 5).
- Given zmiana tylko w `tools/` i nowy test, when działa `npm test`, then testy wpisów 14 i 28 przechodzą bez zmian i nowy test przechodzi (kryterium 3); kryterium 4 nie dotyczy (kryterium 6).

## Implementation Notes

**Przyczyna (kryterium 1, ustalona w planowaniu, 2026-11-07, UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`).** Usterka kontroli, nie produktu (kryterium 6).
- Zielone przebiegi wpisów 28 i 31 (`20261106-020928`, `-054558`, `-060540`) grały `progress-card` przy t≈1800 s. Oba czerwone przebiegi S3 grały Cyberpunk: Edgerunners E5 przy t 0–100 s, w czołówce (zrzut `-222235/watch-keys.png`: „DIRECTED BY”, 0:01:27).
- Przebieg 1 (`-221729`): sonda `a` miała t=0, a pierwsze OK nie dało `trustedKeyDispatched`, choć t skoczyło 0→99,84. Plan wpisu 14 zmierzył: „zwykły `.click()` przewija za czołówkę, a przycisk znika z DOM”. To gałąź `prompt.click()` w `driver.ts:526-529`, nie pauza, a zrzut przy 101,8 s pokazuje już planszę „RATED 16+” po czołówce. Dalej kontrola uważała wideo za wstrzymane, choć grało, więc drugie OK wysłało `Space` i zatrzymało.
- Przebieg 2 (`-222235`): start przy 94,1 s, za oknem przycisku, więc OK pauzuje. Lewo cofa do 87,13 s, w czołówkę, i pojawia się ring (`rings 1`): `syncPrompt` na `player-skip-intro`. Drugie OK klika przycisk zamiast wznowić, a odtwarzacz Netflixa po tym kliku przy pauzie stoi (t bez zmian przy 8 `trustedKeyDispatched`).
- Reguła nakładki (`overlayMain`) nie ma tu udziału. Przebieg diagnostyczny `netflix-dpad-evidence-20261107-210605` (krok 14 zielony, `progress-card` przy t≈3268 s) ma przy każdym klawiszu `overlay: []`, `prompts: []` i `ring: null`.
- Stan na planowaniu: MediaStation pid 13484 z usuniętego worktree 7.33 i jego Edge (pid 14796, profil `netflix`) zamknięte, bo kontrola potrzebowała profilu. W przebiegu diagnostycznym dwa problemy kroku 11 (`before-search: the page saw keydown x24`, `before-fresh-search: … x26`) należą do wpisu 35.

**Budowa (2026-11-07, ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`).**
- Strażnik: `$WatchPromptGuardTemplate` (interwał 50 ms z regułą `shown` z `$WatchDomTemplate`, `click` w capture na `window` z `preventDefault` i `stopImmediatePropagation`, zapis także przy samym kliku, gdy interwał przycisku nie złapał) i `$WatchPromptStateExpression` (here-string, żeby test czytał oba tak samo). Stan na `console.info.msWatchPrompt`. W skrypcie `$WatchPromptGuardExpression = $WatchPromptGuardTemplate` (bez tokenu ringu).
- Krok 14: `Assert-NoWatchPrompt` rzuca `watch-prompt:`; przy stanie `null` (nowy dokument po przekierowaniu) instaluje strażnika ponownie. `Press-WatchKeyDom` to kopia `Press-WatchKey` tylko dla kroku 14 (wariant „kopia”, `helpers.ps1` bez zmian, więc krok 15 też), ze strażnikiem przed klawiszem i po nim, przed asercją `trustedKeyDispatched`. Strażnik czytany też przed asercjami każdej części `a`–`f` (każde `if (-not (Wait-For …)) { Problem }` rozbite na wynik i ocenę po strażniku) i po serii trzymanej. `Restore-WatchPosition` wydzielone z `f`; w `catch` cel to t0 z `c`, a przed `c` pozycja z `a`. `g` i `h` biegną tylko bez „nie dotyczy”; gałąź „nie dotyczy” sama zeruje `msKeydown` i otwiera `/browse`.
- Pomoc skryptu: zdanie o strażniku w opisie oddzielenia sondy od produktu; opis kroku 14 w nagłówku `steps-14-watch-keys.ps1`. `$watchWords` podaje `$watchKeysNotApplicable` (dla braku karty: `no progress-card`, jak dotąd).

**Dowody weryfikacji (UM760).**
- `npm run contracts` 0, `npm run typecheck` 0, `npm test` 0: 42 pliki, 1693 testy, w tym nowy `check-watch-prompt.test.ts` (6). Testy wpisów 14 i 28 bez zmian. Kontrola mutacji: bez `stopImmediatePropagation` w szablonie test „czołówka” pada (handler przycisku dostaje klik), po przywróceniu przechodzi.
- `tools/check-dpad-verdict.ps1`: kod 0 („All verdict cases passed”). Parser na `tools/check-netflix-dpad.ps1` i `tools/check-netflix-dpad/*.ps1`: 0 błędów w PowerShell 7 i 5.1.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`: kod 0. Potem 3 pełne przebiegi `tools/check-netflix-dpad.ps1`, `progress-card` w środku odcinka:
  - `netflix-dpad-evidence-20261107-212156`: kod 1, 0 problemów `[14]`, `watchKeysRan` true, start t=3273,96 s, powrót 8,01 s od t0 po 0 naciśnięciach.
  - `netflix-dpad-evidence-20261107-212647`: kod 1, 0 problemów `[14]`, `watchKeysRan` true, start t=3279,29 s, powrót 7,74 s od t0.
  - `netflix-dpad-evidence-20261107-213130`: kod 1, 0 problemów `[14]`, `watchKeysRan` true, start t=3284,63 s, powrót −0,41 s od t0 po 1 naciśnięciu.
  - W każdym rekordzie `watch-keys-dom` `prompts: []`, więc gałąź „nie dotyczy” na żywo nie zaszła (przycisk poza zasięgiem tej pozycji); pokrywa ją test Vitest.
  - Problemy innych kroków (kryterium 5): w każdym z 3 przebiegów jeden, `[5] left-settled: the ring is not back on the first page of the row` (krok 5, karuzela). Poza zakresem tego wpisu (Never: bez zmian kroków innych niż 14); do przypisania przez orkiestratora. Problemów kroku 11 z przebiegu diagnostycznego tu nie było.

**Test przepływu PowerShella kroku 14 (2026-11-07, audyt macierzy przez koordynatora, ran on UM760).**
- Nowy `tools/check-watch-keys-prompt.ps1` w stylu `tools/check-dpad-verdict.ps1`: zaślepki wszystkiego, co woła krok 14, nad małym udawanym odtwarzaczem (OK na grającym to `Space` i pauza, OK na zatrzymanym `play()` bez klawisza, strzałki w bok wysyłają klawisz i przewijają o stałą liczbę sekund na przypadek, każdy zaufany klawisz to `keydown` +1; przy pokazanym przycisku strażnik zatrzymuje klik OK). Krok jest dot-source'owany raz na przypadek, bez Netflixa, aplikacji i logu. Przypadki, po jednym na wiersz macierzy i jeden więcej:
  - `no-prompt` (Bez przycisku): 0 problemów, `watchKeysRan` true, g i h biegną (`trustedKeyRejected` 1), powrót najwyżej 10 s od t0.
  - `prompt-at-start` (Przycisk przy starcie): przycisk z ringiem przed klawiszem. 0 problemów (także bez `watch-keys-a: 1 rings`), jeden wpis `watch-keys-not-applicable` z `at` `watch-keys-a`, `uia` `player-skip-intro`, `t` 12, `t0` 12. `watchKeysRan` false, a powód podaje uia. `msKeydown` wyzerowany, `/browse` raz, 0 klawiszy, g i h nie biegną.
  - `prompt-midway` (Przycisk w trakcie, S3 przebieg 2): zatrzymane lewo z t0=94,1 ląduje na 82,1, przycisk się pokazuje, a ten klawisz nie wysyła klawisza zaufanego. 0 problemów, „nie dotyczy” od `watch-keys-paused-left`, `returnPresses` >= 1, a t wraca na 90,1, czyli najwyżej 10 s od t0. `up` nie biegnie.
  - `ring-no-prompt` (Pierścień bez przycisku): ring nakładki po `up`, bez przycisku `PROMPTS`. Jedyny problem to `watch-keys-up: 1 rings`, a krok biegnie do końca.
  - `other-exception`: wyjątek bez znacznika wychodzi z kroku bez zmian, bez wpisu „nie dotyczy” i bez `/browse`.
- Test sam może się wyłożyć. `-BreakCase ring-no-prompt` daje kod 1. Dwie mutacje kroku (potem przywrócone bajt w bajt) też dają kod 1. M1: strażnik po klawiszu za asercją `trustedKeyDispatched`, więc `prompt-midway` pada na `watch-keys-paused-left: trustedKeyDispatched x0`. M2: `catch` bierze każdy wyjątek, więc `other-exception` pada.
- Test nie odsłonił błędu kroku, więc krok bez zmian.

## Plan Change Log

- 2026-11-07 (auto): dodany `tools/check-watch-keys-prompt.ps1` (prośba koordynatora po audycie macierzy): wiersze „Przycisk przy starcie”, „Przycisk w trakcie” i „Pierścień bez przycisku” sprawdzone na przepływie PowerShella kroku 14, nie tylko na strażniku strony.

- 2026-11-07 (auto): `web/vitest.config.ts` dostał `../tools/check-netflix-dpad` w `server.fs.allow`, bo test czyta `page-expressions.ps1` przez `?raw` (wzorzec `DESIGN.md?raw`). `node:fs` w teście psuł `npm run typecheck` (brak `@types/node`), a wyłączenie testu z `tsconfig` zdjęłoby z niego typy. To konfiguracja testów, nie `web/page/`.
- 2026-11-07 (auto): przy `Press-WatchKey` wybrany wariant „kopia tylko dla kroku 14” zamiast `-Gate` w `helpers.ps1`, zgodnie z Code Map („ta funkcja zostaje bez zmian”).

## Review Triage Log

- 2026-11-07, przegląd koordynatora, wszystkie poprawione:
  - Przycisk następnego odcinka w `catch` (odliczanie startuje następny odcinek w 5-10 s także przy pauzie): bez `Restore-WatchPosition` i od razu `/browse`. Wpis ma `returnPresses`/`returnOffset` null i powód w `returnSkipped`.
  - Strażnik instalowany po `Confirm-Recorder`: rejestrator wstawiony później podmienia `console.info` i osierocał stan strażnika.
  - Nieudany odczyt strażnika zostawia `Note` i wpis `watch-keys-guard-unreadable` (`at`, `error`).
  - Własne odczyty części b–e mają przyrostek `-assert`, więc `at` odróżnia je od odczytów wokół klawisza.
  - Powód „nie dotyczy” mówi „whose branch step 15 checks with -EpisodePrompts”.
  - `$WatchDomTemplate` dostał `controls`: `data-uia` pokazanych przycisków w `CHROME` (kryterium 1).
  - Vitest: 2 nowe przypadki. `watch-still-watching.html`: OK drivera klika przycisk nakładki, a strażnik ma `seenAt` null i `stopped` 0. `watch-next-episode.html`: strażnik zapisuje `next-episode-seamless-button-draining` i zatrzymuje jego klik, a klik `watch-credits-seamless-button` przechodzi. Mutacje są wykrywane: rozszerzone `PROMPTS` wykłada pierwszy przypadek, dokładny selektor następnego odcinka drugi.
  - `tools/check-watch-keys-prompt.ps1`: nowe przypadki `new-document` (strażnik zainstalowany ponownie, `at` `watch-keys-paused-left`) i `next-episode` (bez drogi powrotnej, `/browse` raz, `returnSkipped`).
  - Samotest wymieniony w pomocy `tools/check-netflix-dpad.ps1` obok `tools/check-dpad-verdict.ps1` i w nagłówku kroku 14.
  - Wynik: `check-watch-keys-prompt.ps1` 7/7 PASS, kod 0. `check-watch-prompt.test.ts` 8/8, `tsc` 0. Parser 0 błędów (PowerShell 5.1). `check-dpad-verdict.ps1` kod 0.

### 2026-11-07 — Review pass
- verdicts: 29 findings — high 0, medium 4, low 20, false 4, maybe-false 1
- findings:
  - `[low]` `[reject]` Blind: Never „bez zmian w `web/page/`” a test w `web/page/drivers/netflix/` — Never dotyczy kodu produktu; test kontroli obok fixture'ów, poprawka to edycja planu.
  - `[low]` `[reject]` Blind: czerwony krok 5 bez wyłączenia i DW w planie — ticket każe problemy innych kroków tylko wymienić (należą do wpisu 35, DW-126/128/129); zapisane w Auto Run Result.
  - `[false]` `[reject]` Blind: pusty Review Triage Log przy `in-review` — log pisze ten krok przeglądu.
  - `[low]` `[patch]` Blind: powód „whose branch step 15 checks” w PASS, gdy krok 15 nie biegł — poprawione na „… with -EpisodePrompts”.
  - `[low]` `[patch]` Blind + Edge: nieudany odczyt strażnika cichy (`catch { return }`) — `Note` i wpis `watch-keys-guard-unreadable`.
  - `[low]` `[patch]` Blind: ten sam `at` dla odczytu po klawiszu i odczytu przed asercją części — przyrostek `-assert`.
  - `[false]` `[reject]` Blind: `Assert-OneDelivered` przed strażnikiem — dostarczenie `action` do strony nie zależy od przycisku Netflixa, więc problem dostarczenia nie jest skutkiem przycisku.
  - `[false]` `[reject]` Blind: konflikt „kod bez zmian” i problem `Restore-WatchPosition` — „nie dotyczy” nie zmienia kodu, a pozycja konta >10 s od t0 to osobny, zamierzony problem (Always).
  - `[medium]` `[patch]` Blind (z VG): samotest nie bierze ścieżki ponownej instalacji strażnika ani przycisku w trakcie — przypadki `new-document` i `next-episode` w `tools/check-watch-keys-prompt.ps1`.
  - `[low]` `[reject]` Blind: samotest nie sprawdza rekordów `watch-keys-dom` — rekordy to dowód diagnostyczny, test dokładałby złożoności bez szkody użytkownika.
  - `[low]` `[reject]` Blind: test ponownej instalacji w Vitest słabszy niż nazwa — zachowanie (świeży stan, jedno zatrzymanie) sprawdzone; reszta to kosmetyka testu.
  - `[low]` `[reject]` Blind: strażnik szuka w `watch-video`, a blokuje na całym `window` — przyciski `PROMPTS` istnieją tylko w odtwarzaczu; dodatkowy warunek bez spotykanego przypadku.
  - `[low]` `[reject]` Blind: gałąź „nie dotyczy” nie widziana na żywo, brak pozycji w odbiorze — stan konta nieodtwarzalny bez nadzoru; Notes ticketu już stawiają krok 14 w S3 kolejnego odbioru; ryzyko w Auto Run Result.
  - `[low]` `[reject]` Blind: Code Map i Tasks bez samotestu i `vitest.config.ts` — poprawka to edycja planu; zmiany są w Plan Change Log.
  - `[low]` `[reject]` Blind: literówka w nazwie pliku i pola w macierzy — nazwa pochodzi z pliku ticketu; poprawka to edycja planu.
  - `[low]` `[patch]` Edge: strażnik instalowany przed `Confirm-Recorder` osierocał stan na przekierowanym dokumencie (`Install-Recorder` podmienia `console.info`, `helpers.ps1:254`) — instalacja po `Confirm-Recorder`.
  - `[low]` `[reject]` Edge: stan null po klawiszu, ponowna instalacja i powrót — nowy dokument po klawiszu na `/watch` bez nawigacji kontroli to przypadek niespotkany; poprawka dokłada gałęzi.
  - `[low]` `[patch]` Edge: nieczytelny stan strażnika (razem z wpisem Blind wyżej) — ta sama poprawka.
  - `[medium]` `[patch]` Edge: przy `next-episode-seamless-button*` powrót do t0 (do ok. 40 s) pozwalał odliczaniu Netflixa włączyć następny odcinek na prawdziwym koncie — bez powrotu, od razu `/browse`, `returnSkipped` w rekordzie.
  - `[low]` `[reject]` Edge: strażnik zapisuje tylko pierwsze pokazanie — o „nie dotyczy” decyduje pierwsze; kolejne liczy `stopped`.
  - `[medium]` `[patch]` VG: strażnik bez testu na nakładce i na przycisku następnego odcinka — 2 przypadki Vitest (`watch-still-watching.html`, `watch-next-episode.html`), oba wykrywają nazwane mutacje.
  - `[medium]` `[patch]` VG: samotest PowerShella nie bierze gałęzi ponownej instalacji — przypadek `new-document` (wspólny z wpisem Blind wyżej).
  - `[low]` `[patch]` VG: samotest nigdzie nie wymieniony — pomoc `tools/check-netflix-dpad.ps1` i nagłówek kroku 14 obok `tools/check-dpad-verdict.ps1`.
  - `[low]` `[reject]` Intent: 3 przebiegi na żywo nie trafiają w stan czerwony — stanu czołówki nie da się wywołać bez przesunięcia prawdziwego konta (Notes ticketu, AGENTS.md); gałąź pokrywają samotest i Vitest; ryzyko w Auto Run Result.
  - `[low]` `[patch]` Intent: kryterium 1 mówi o DOM „kontrolek”, rekord ich nie miał — `controls` w `$WatchDomTemplate`, zapisane w ponownych przebiegach na żywo.
  - `[false]` `[reject]` Intent: kryterium 2 przeinterpretowane — jego Given wyklucza ekran przerywający, a kryterium 3 stawia przyciski pominięcia i następnego odcinka obok ekranów przerywających; R5 każe OK klikać przycisk.
  - `[maybe-false]` `[defer]` Intent: przebieg 2 — po kliku `player-skip-intro` przy pauzie odtwarzacz stał, a 8 `trustedKeyDispatched` nie przewinęło — rozstrzygnie przebieg z pozycją w czołówce: pauza, OK na przycisku, potem strzałki (stan konta; do odbioru albo decyzji Build leada).
  - `[low]` `[reject]` Intent: dodatkowe sprawdzenie z Notes (S3 kolejnego odbioru) spełni też „nie dotyczy” — opis ryzyka, nie defekt; w Auto Run Result.
  - `[low]` `[reject]` Intent: test w `web/page/` i `vitest.config.ts` wobec Never — jak pierwszy wpis Blind.

## Design Notes

Dlaczego „nie dotyczy”, a nie ocena gałęzi przycisku w kroku 14: OK na przycisku pominięcia przesuwa prawdziwe konto o długość czołówki, a gałąź przycisku z jej żywym dowodem należy do kroku 15 (`-EpisodePrompts`, limit 3 przebiegów). Stan konta, którego nie da się odtworzyć bez nadzoru, daje „nie dotyczy” z powodem (epika, Decision 2026-11-05, retro A9). Zatrzymanie kliku ma wzorzec w kroku 15c (`$PromptWatchTemplate`, `guarded`).

## Verification

**Commands:**
- `cd web; npm run contracts; npm run typecheck; npm test` -- expected: wszystko zielone, nowy test w wyniku.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-dpad-verdict.ps1` -- expected: kod 0.
- Parser PowerShell na `tools/check-netflix-dpad.ps1` i `tools/check-netflix-dpad/*.ps1` -- expected: bez błędów.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-watch-keys-prompt.ps1` -- expected: `All watch-keys prompt cases passed.`, kod 0. Wynik 2026-11-07 na UM760: 5/5 PASS, kod 0 (ok. 21 s); po przeglądzie koordynatora 7/7, po przeglądzie niezależnym 7/7 (z nowymi asercjami), kod 0. Parser na tym pliku, `tools/check-netflix-dpad.ps1` i `tools/check-netflix-dpad/*.ps1`: 0 błędów w PowerShell 5.1 i 7.6; `tools/check-dpad-verdict.ps1` dalej kod 0.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`, potem 3× `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` -- expected: w każdym 0 problemów `[14]`, `watchKeysRan` true albo `watchKeysNotApplicable` z powodem. Ścieżki dowodów i problemy innych kroków trafiają do planu.

## Auto Run Result

**Status:** `built` (2026-11-07, ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`).

**Summary.** The cause is a defect in the check, not in the product (criteria 1 and 6). In S3 the `progress-card` played an episode inside its intro, where R5 (entry 14) puts the ring on `player-skip-intro` and OK clicks it. Step 14 of `tools/check-netflix-dpad.ps1` assumed no player button. In run 1 OK skipped the intro (0→99,84, no `Space`). In run 2 the left skip went back into the intro (87,13 s) and the ring appeared. The overlay rule (`overlayMain`) plays no part. Step 14 now has a page guard of the player's buttons, which notes their showing and stops their clicks so the account does not skip its intro. Once a button shows, the rest of the step is "not applicable" with a reason, the exit code is unchanged, the position goes back to t0 (with the next-episode button, `/browse` at once), and a DOM record (`prompts`, `overlay`, `controls`, `ring`) is written at each press. No change in `web/page/` product code; criterion 4 does not apply (criterion 6).

**Files.**
- `tools/check-netflix-dpad/steps-14-watch-keys.ps1` -- guard, `Press-WatchKeyDom`, `Assert-NoWatchPrompt`, `Restore-WatchPosition`, the "not applicable" `catch`, header.
- `tools/check-netflix-dpad/page-expressions.ps1` -- `$WatchDomTemplate`, `$WatchPromptGuardTemplate`, `$WatchPromptStateExpression`.
- `tools/check-netflix-dpad.ps1` -- expression substitution, `$watchWords` with the reason, help (guard, self-test).
- `tools/check-netflix-dpad/steps-16-17-home-restart.ps1` -- `watchKeysNotApplicable` in `summary`.
- `tools/check-watch-keys-prompt.ps1` -- new self-test of step 14 without Netflix, 7 cases.
- `web/page/drivers/netflix/check-watch-prompt.test.ts` -- new Vitest of the guard against the product rule, 8 cases.
- `web/vitest.config.ts` -- `../tools/check-netflix-dpad` in `server.fs.allow`.

**Review (thorough, 4 lenses, 29 findings).** Patched: 3 medium entries (next-episode without the return to t0, 2 Vitest cases for the overlay and next-episode buttons, `new-document` and `next-episode` cases in the self-test) and 7 low (guard installed after `Confirm-Recorder`, unreadable-guard record, `-assert` suffix, reason wording, `controls` in the DOM record, self-test named in the help). Deferred: 1 (maybe-false, medium unverified: after a click on `player-skip-intro` while paused the player stands still and the arrows do not skip, S3 run 2). Rejected: 4 false and 14 low, each with its reason in the Review Triage Log.

**Follow-up review recommended: true.** 3 medium entries patched on the first pass (0 high, 3 medium, 7 low). Unverified risk: the "not applicable" path of step 14 (the `catch`, the return to t0, skipping the return at the next-episode button, `/browse`) did not run live even once. The `progress-card` is mid-episode (t≈3280 s), so it is covered only by `tools/check-watch-keys-prompt.ps1` and `check-watch-prompt.test.ts`.

**Verification after the patches (UM760).**
- `npm run contracts` 0, `npm run typecheck` 0, `npm test` 0: 42 files, 1695 tests.
- `tools/check-watch-keys-prompt.ps1`: 7/7, code 0. `tools/check-dpad-verdict.ps1`: code 0. PowerShell parser: 0 errors.
- 3 consecutive full runs of `tools/check-netflix-dpad.ps1` (publish from this worktree; `web/page` without changes since `dotnet publish`):
  - `netflix-dpad-evidence-20261107-215228`: code 1, 0 problems `[14]`, `watchKeysRan` true, 3 skips, back −0,37 s from t0.
  - `netflix-dpad-evidence-20261107-215717`: code 1, 0 problems `[14]`, `watchKeysRan` true, 3 skips, back 7,94 s from t0.
  - `netflix-dpad-evidence-20261107-220158`: code 1, 0 problems `[14]`, `watchKeysRan` true, 3 skips, back −0,33 s from t0.
  - In each: 18 `watch-keys-dom` records, all with `prompts: []` and `overlay: []`, with `controls` (e.g. `control-play-pause-pause`, `control-back10`, `control-forward10`).
- Problems in other steps (criterion 5, listed only, entry 35): in all 3 runs and the 3 runs before the patches, `[5] left-settled: the ring is not back on the first page of the row`. In the planning diagnostic run (`20261107-210605`): `[11] before-search: the page saw keydown x24`, `[11] before-fresh-search: … x26`.

**Residual risks.**
- The live red state (an intro at the `progress-card` position) was not reproduced, because that would move the real account. In the next acceptance, step 14 in S3 can end as "not applicable" with a reason instead of a measurement (Notes, check beyond the criteria).
- Deferred item: the player's behaviour after a skip click while paused.
- A button that shows after a part's guard read and before that part's assertion can still give a problem in that part. The next read catches it.

## Independent review

**2026-11-07, `bmad-review`, pełny przegląd (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`).** Diff gałęzi `ticket/7.34-na-watch-pierwsze-ok-nie-pauzuje-a-strzalki-nie` (`67778f7`) wobec merge-base `0ed2f5a`; soczewki kodu: `adversarial` (A, 16 uwag), `edge-case-hunter` z tym planem jako `claims` (E, 14), `verification-gap` (V, 3). Soczewki redakcyjne nie dotyczą diffu kodu. Razem 33 uwagi: high 0, medium 10, low 23. Triage: patch 16, defer 5 (DW-146, DW-147), reject 12. Do tego DW-148 (przeniesiony `deferred` z frontmattera) i DW-149 (znalezione w weryfikacji). Decyzje (auto), 2026-11-07.

**Patch**
- `[medium]` `[patch]` E1 + E14 (A15 pokrewne): strażnik zapisywał przy kliku także przycisk niepokazany, więc klik produktu w ukryty albo poza ekranem przycisk dawał „nie dotyczy” zamiast problemu. Teraz `click` zatrzymuje każdy klik w `PROMPTS`, ale zapisuje tylko pokazany; naciśnięcie bez `Space` to wtedy problem kroku. Vitest: nowy przypadek „button out of view” (driver daje `Space`, klik zatrzymany, `seenAt` null, `stopped` 1). Mutacja (bezwarunkowe `note(hit)`) wykłada ten przypadek.
- `[medium]` `[patch]` A7 + V1: test Vitest czyta `tools/check-netflix-dpad/page-expressions.ps1`, a `merge_checks` puszczały `npm test` tylko przy zmianie `web/`. `_bmad/custom/fp-orchestrator.toml`: nowa kontrola przy zmianie `tools/check-netflix-dpad.ps1` albo `tools/check-netflix-dpad/`.
- `[medium]` `[patch]` A8 + V2: samotesty `tools/check-watch-keys-prompt.ps1` i `tools/check-dpad-verdict.ps1` nie były w żadnej bramce; ta sama nowa kontrola scalenia (kod 0 każdego). Build lead może tę decyzję odwrócić.
- `[low]` `[patch]` V3: samotest nie sprawdzał, że `msKeydown` jest zerowane przed `/browse` (`Open-Address` czyta ciszę strony). Zaślepka `Open-BrowseWithCards` zapisuje `keydown` w chwili wejścia; asercja `keydownAtBrowse -eq 0` w `no-prompt`, `prompt-midway`, `new-document`, `next-episode`. Mutacja M3 (zerowanie po `/browse`) wykłada 3 przypadki.
- `[low]` `[patch]` A11: ponowna instalacja strażnika na nowym dokumencie zostawiała tylko `Note`. Teraz też rekord `watch-keys-guard-reinstalled` (`at`); asercja w `new-document`, mutacja M4 ją wykłada.
- `[low]` `[patch]` A5: droga powrotna (`Restore-WatchPosition`) mogła wejść w czołówkę bez śladu przyczyny. Na końcu drogi rekord `watch-keys-dom` `<step>-back`; asercje w `no-prompt` (`watch-keys-held-back`) i `prompt-midway` (`watch-keys-not-applicable-back`), mutacja M5 wykłada oba.
- `[low]` `[patch]` A3: przy przycisku następnego odcinka rekord nie mówił, gdzie konto zostało. Pole `exitOffset` (t − t0 przy wyjściu, bez problemu: granica 10 s ustępuje tu następnemu odcinkowi); asercja `-12` w `next-episode`.
- `[low]` `[patch]` E10 + A12, E11: nagłówek kroku obiecywał, że problemy naciśnięcia, które pokazało przycisk, się nie liczą, a dostarczenie (`Assert-OneDelivered`) i droga powrotna dalej dają problem. Nagłówek mówi to teraz wprost; zachowanie bez zmian (dostarczenia akcji przycisk nie zmienia, powrót >10 s to zamierzony problem z Always).
- `[low]` `[patch]` A6: `deferred` z frontmattera (klik w `player-skip-intro` przy pauzie, potem strzałki bez przewinięcia) nie miał wpisu DW, a strażnik już go nie pokaże. DW-148.
- `[low]` `[patch]` A14: Code Map bez samotestu, `vitest.config.ts` i `merge_checks`; Verification z wynikiem 5/5. Uzupełnione.

**Defer**
- `[medium]` `[defer]` A4, E3, E4 → DW-146: odliczanie przycisku następnego odcinka może przetrwać przerwy między odczytami strażnika (części e i f, droga powrotna po przycisku pominięcia). Stan (`progress-card` ≤ ok. 50 s przed napisami) nie zaszedł w żadnym przebiegu; poprawka dokłada gałęzi do ścieżki bez przebiegu na żywo.
- `[medium]` `[defer]` A1, E2 → DW-147: po „nie dotyczy” na przycisku przebieg bez `-EpisodePrompts` nie ocenia gałęzi R5. R5 pilnuje Vitest produktu (`watch-prompts.test.ts`, `check-watch-prompt.test.ts`) i krok 15; reguła w kroku 14 potrzebuje dowodu o czasach (przycisk może się pokazać zaraz po poprawnym `Space`).

**Reject**
- `[low]` A2: werdykt PASS mówi już oba fakty: „the keys on /watch did not run (… whose branch step 15 checks with -EpisodePrompts)” i „the episode prompts did not run (no -EpisodePrompts)” (`tools/check-netflix-dpad.ps1`, `$watchWords` i `$promptWords`).
- `[low]` A9: wierność symulacji samotestu bez nazwanego defektu; kolejność odczytu po naciśnięciu pilnuje mutacja M1, a konkretną lukę (V3) poprawiono.
- `[low]` A10: zatrzymanie kliku w capture na `window` to wzorzec kroku 15 (`$PromptWatchTemplate`), który na żywo zatrzymał klik w przycisk następnego odcinka Netflixa.
- `[low]` A13: wyłączenie kroku 5 to zmiana listy `$ExcludedSteps` poza krokiem 14 (Never) i należy do wpisu 35; tu krok 5 `left-settled` jest nazwany z DW-128 w dowodach poniżej.
- `[low]` A16: `fixture-guard.test.ts` skanuje tylko `.html` i pliki w `fixtures/` (sprawdzone), `server.fs.allow` obejmuje tylko `../tools/check-netflix-dpad`, w repo nie ma CI; powiązanie z `tools/` pokrywa nowa kontrola scalenia (A7). Test potrzebuje drivera i fixture'ów, więc zostaje obok nich.
- `[low]` E5, E12: `console.info` podmienia tylko `Install-Recorder`, a `Confirm-Recorder` woła go tylko bez rejestratora, czyli na nowym dokumencie, gdzie starego strażnika już nie ma (`helpers.ps1:311-314`).
- `[low]` E6, E7: nieudana instalacja strażnika zatrzymuje przebieg tak samo jak każdy `Get-WatchProbe` kroku; strona, której nie da się odpytać, i tak nie da pomiaru.
- `[low]` E8: trwałe `seenAt` jest zamierzone: pokazany przycisk mógł już wziąć ring i OK, więc „nie dotyczy” jest ostrożne (Approach).
- `[low]` E9: pętla powrotu jest przeniesiona bez zmian z części f; gdy pozycji nie da się odczytać, problem „… s from t0” jest właściwym wynikiem.
- `[low]` E13: komunikaty wyjątków pochodzą z gniazda CDP albo z wyrażenia kontroli, nie z treści strony; reguła dowodów dotyczy treści Netflixa (tytuły, tekst).

**Weryfikacja po poprawkach (UM760)**
- `tools/check-watch-keys-prompt.ps1`: 7/7 PASS, kod 0. Mutacje M3, M4, M5 (opisane wyżej) dają FAIL, plik przywrócony bajt w bajt (`cmp`).
- `web/`: `npm run contracts` 0, `npm run typecheck` 0, `npm test` 0: 42 pliki, 1696 testów (`check-watch-prompt.test.ts` 9/9). `package-lock.json` bez zmian, więc bez `npm ci`.
- `tools/check-dpad-verdict.ps1`: kod 0. Parser na `tools/check-netflix-dpad.ps1`, `tools/check-watch-keys-prompt.ps1` i `tools/check-netflix-dpad/*.ps1` (12 plików): 0 błędów w PowerShell 5.1.26100 i 7.6.9. `fp-orchestrator.toml` czyta się przez `tomllib`.
- `dotnet test`: czerwony, 1 z 2711 w 3 z 4 pełnych przebiegów, zawsze `BrowserHostTests.Smoke_without_watch_fails_at_the_navigation_deadline_and_closes_the_browser` (`navigationTimeout` zamiast `errorScreen`); sam z `--filter` 5/5 zielony. C# gałęzi jest taki sam jak w `0ed2f5a` i `master` `9a1bd96`, więc to nie skutek 7.34: DW-149, decyzja Build leada.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`: kod 0. Jeden pełny przebieg `tools/check-netflix-dpad.ps1`, bo poprawki zmieniają szablon strażnika i drogę powrotną: `netflix-dpad-evidence-20261107-222706`, kod 1 tylko przez `[5] left-settled: the ring is not back on the first page of the row` (krok 5, DW-128, wpis 35; ten sam problem we wszystkich 6 przebiegach budowy). 0 problemów `[14]`, `watchKeysRan` true, `watchKeysNotApplicable` null, start t=3284,63 s, 3 przewinięcia trzymanej strzałki, powrót −0,34 s od t0 po 1 naciśnięciu. 19 rekordów `watch-keys-dom` (18 jak dotąd i nowy `watch-keys-held-back`), wszystkie z `prompts: []` i `overlay: []`; gałąź „nie dotyczy” znów nie zaszła na żywo.
