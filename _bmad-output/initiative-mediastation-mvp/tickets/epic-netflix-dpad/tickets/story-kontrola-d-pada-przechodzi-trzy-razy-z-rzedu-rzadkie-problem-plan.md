---
title: 'Kontrola D-pada przechodzi trzy razy z rzędu: rzadkie problemy kroków 5, 6, 11 i 13a są rozstrzygnięte'
type: 'bugfix'
ticket: '35'
created: '2026-11-08'
status: done
baseline_revision: 'b906bf24c3882876dc08c1492d570c10747e497b'
route: 'full'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: true
context: []
warnings: ['oversized']
deferred: []
---

<intent-contract>

## Intent

**Problem:** Kod wyjścia `tools/check-netflix-dpad.ps1` nie jest wiarygodną bramką R2. Krok 5 jest czerwony w 8 z 92 przebiegów (wszystkie 7 przebiegów 7.34: `left-settled … not back on the first page`), bo kroki 5 i 6 liczą ring po elemencie DOM, a Netflix przestawia elementy rzędu z zachowaniem `href` (DW-128). W S3 (rerun 1, `-20261106-222235`) przy `right-3` cała strona przerysowała się (kart 289 → 81), ring zniknął, a następny klawisz postawił go na pierwszej karcie rzędu: silnik nie odzyskuje ringu, gdy element z nim wypadnie z DOM. Krok 11: pole z fokusem bez klawisza na świeżym `/search` (DW-129, 2/92) i `before-search: keydown x24` (1/92, `-20261107-210605`); krok 13a: jeden `keydown` (DW-126, 1/92).

**Approach:** Decyzja Sofii 2026-11-07 (auto), bez ponownego rozstrzygania. Kontrola liczy ruch ringu w krokach 5 i 6 po tytule (`href`): przechadzka po tytułach rzędu z zawinięciem, liczona na stronie; brak ringu jest problemem dopiero po oknie jednego przestawienia rzędu. Silnik po wypadnięciu elementu z ringiem z DOM stawia ring na widocznym elemencie o tej samej tożsamości (driver: `href` karty), w tiku i przy klawiszu. Driver przez okno po pierwszym `search` zdejmuje fokus z pola, które Netflix ustawi sam. Rejestrator kontroli zapisuje przy każdym `keydown`, który doszedł do strony, klucz i rodzaj celu, żeby następne wystąpienie miało przyczynę.

## Boundaries & Constraints

**Always:** Ze strony wychodzą tylko liczby, wartości logiczne, `data-uia` i nazwy klawiszy z listy nawigacji (`ArrowUp`…`Backspace` z `raw-keys.ts`, reszta jako `other`); `href` i tytuły zostają na stronie. Pola DOM (`fromLast`, `fromMark`, `inMarkedPage`, `isMark`) zostają w rekordach jako dowód, a kroki 11 i 13 dalej używają `isMark` po elemencie. Okno braku ringu: `$RingGapMs = 1250` (`PAGE_MS` 1000 + `TICK_MS` 250). Okno pola: 5000 ms od pierwszego `search` dokumentu, przerwane każdą akcją. Kod 2 z samego `noGate`/`promptGaps` liczy się jak przejście (decyzja epiki 2026-11-05).

**Never:** Bez zmian kroku 14 i listy kroków (`Enter-Step` 1–17), bez wpisów w `$ExcludedSteps`. Bez nowych metod CDP i bez `Runtime.enable`. Bez selektorów w `focus.ts`. Bez zmian plików 7.36 (`tools/check-browserhost-*`, `tools/check-home-s10.ps1`, `apps.json`, AGENTS.md). Bez działań na koncie Netflixa ponad to, co robi kontrola.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Przestawienie z `href` | 8× prawo, 8× lewo; elementy rzędu podmienione między `left-5` a `left-6` | `titleStep` ±1 przy każdym klawiszu, `titleWalk` 8 po prawo i 0 po lewo, `left-settled` na tytule znacznika | — |
| Krótki rząd kołowy | rząd 8 tytułów, przestawienie o cykl (DW-128, `-010158`) | `right-settled` `titleStep` 0, trzymana strzałka `titleWalk` ≥ 8 | — |
| Przerysowanie rzędu | elementy z ringiem i rząd wypadają z DOM, te same `href` w nowych elementach | silnik stawia ring na karcie tego `href` w najbliższym tiku bez klawisza; klawisz przed tikiem rusza od niej | brak takiej karty na ekranie: zachowanie jak dziś (`enter`) |
| Chwilowy brak ringu | `ringCount` 0 przy odczycie, ring wraca ≤ 1250 ms | bez problemu, rekord `ring-gap` z `ms` | dłużej: problem `… elements with the ring` |
| `href` nieznany | ring bez `href` albo poprzedni tytuł poza DOM | `titleStep` null | problem kroku z „title distance unknown” |
| Pole na świeżym `/search` | Netflix daje polu fokus po `onScreen` | driver zdejmuje go w tiku do 5 s, bez akcji | po akcji albo po oknie pole zostaje |
| `keydown` na stronie | dowolny `keydown` po rejestratorze | problem `Assert-PageSilent` z rozbiciem `[ArrowRight x24; trusted 24; field 0]` | — |

</intent-contract>

## Code Map

- `web/page/runtime/focus.ts` -- silnik. `current()` daje `null` dla odłączonego elementu, `enter()` szuka kotwicy po `row.key` (nowe przy przerysowaniu), więc spada na pierwszy rząd. `place(element,row)` zna rząd: tam zapamiętać tożsamość (`row.identity?.(element)`). Nowe: opcjonalne `FocusRow.identity?(item): string | null` i `recover(rows): boolean` (ring tylko odłączony, nie zdjęty przez `set`; jedyny widoczny element o tej tożsamości, przy kilku ten w rzędzie o tym samym indeksie co dawniej). `enter()` próbuje tego pierwszy.
- `web/page/drivers/netflix/driver.ts:202-226` -- `followTwin`, `carouselRows` (dodać `identity: href`); `onTick:651` (po `followTwin` wołać `focus.recover(carouselRows(document))`, gdy `current()` null); `onScreen:600` (okno pola); `onAction:504` (każda akcja kończy okno pola). `FocusEngine` w `runtime/focus.ts` to typ API drivera (`runtime/driver.ts`).
- `web/page/drivers/netflix/focus-progress-row.test.ts` -- wzorzec udawanej karuzeli (`netflixCarousel`, `cloneCard`, prostokąty, fałszywy czas). `check-watch-prompt.test.ts` -- wzorzec czytania here-stringów z `page-expressions.ps1` (`hereString`, pośredni `eval`).
- `tools/check-netflix-dpad/page-expressions.ps1:29-144` -- `$StateTemplate`, `$MarkTemplate`; stan na `console.info` (`msRing`, `msMark`, `msPage`).
- `tools/check-netflix-dpad/helpers.ps1:253,295` -- `Install-Recorder` (licznik `msKeydown`), `Assert-PageSilent`; `:263` `Press-Arrow` (odczyt 300 ms po dostarczeniu), `:276` `Assert-Ring`.
- `tools/check-netflix-dpad/steps-03-07-browse.ps1:112-197` -- asercje kroków 5 i 6.
- `tools/check-netflix-dpad.ps1:137-141` -- stałe (`$CarouselSteps`, `$SettleMs`); pomoc kroków 5–6.
- `tools/check-dpad-verdict.ps1` -- samotest werdyktu: pliki ≤ 600 linii, ASCII bez BOM, `Enter-Step` 1–17; musi zostać kod 0.

## Tasks & Acceptance

**Execution:**
- [x] `web/page/runtime/focus.ts` -- `identity` w `FocusRow`, zapamiętanie tożsamości i indeksu rzędu w `place`, `recover(rows)` w API i jako pierwsza gałąź `enter`; `set(null)` czyści pamięć -- ring nie znika po przerysowaniu.
- [x] `web/page/drivers/netflix/driver.ts` -- `identity` kart w `carouselRows` (`getAttribute('href')`), `recover` w `onTick` poza `watch` i modalem; okno pola: `firstScreen` `search` ustawia termin `now + 5000`, `onTick` przy `reported === 'search'` w terminie zdejmuje fokus z `FIELD`, gdy ring na nim nie stoi; `onAction` kasuje termin -- DW-129.
- [x] `web/page/drivers/netflix/focus-rerender.test.ts` (nowy) -- runtime na `browse.html` z udawaną karuzelą: podmiana sekcji na nowe elementy z tymi samymi `href` (bez stylu) przy ringu na 4. karcie. Tik: ring na karcie tego `href`, jeden ring. Klawisz przed tikiem: `right` rusza od niej. Brak `href` na ekranie: jak dziś. `set(null)` przed podmianą: brak odzyskania. Okno pola: fokus pola po `onScreen` `search` zdjęty w tiku; po akcji i po 5 s nie. Mutacja: bez `recover` w `onTick` test pada.
- [x] `tools/check-netflix-dpad/page-expressions.ps1` -- w `$MarkTemplate` zapamiętać `msMarkHref`, `msPageHrefs`, `msWalk = 0`, `msWalkHref` i uruchomić próbnik 50 ms (zastępuje poprzedni, sam gaśnie po 30 s): tytuły rzędu = różne `href` kart rzędu w kolejności DOM; krok = różnica pozycji modulo N w (−N/2, N/2]. `$StateTemplate`: najpierw jeden krok próbnika, potem pola `titleStep` (od poprzedniego odczytu stanu), `titleWalk`, `titleCount`, `onMarkTitle`, `inMarkedTitles`, `walkBroken` (poprzedni tytuł zniknął z rzędu).
- [x] `tools/check-netflix-dpad/helpers.ps1` -- `Install-Recorder` z listą `msKeys` (`{k, t: isTrusted, f: cel to pole}`); `Assert-PageSilent` z rozbiciem kluczy w problemie i rekordzie `page-keys`; `Wait-RingBack` (stan z `ringCount` 0: odpytywanie co 100 ms do `$RingGapMs`, rekord `ring-gap`).
- [x] `tools/check-netflix-dpad/steps-03-07-browse.ps1` -- kroki 5 i 6 po tytule: `right-i`/`left-i` `titleStep` 1/−1; `right-settled` `titleStep` 0 i `titleWalk` = `$CarouselSteps`; `left-settled` `titleWalk` 0, `onMarkTitle`; trzymana: `titleStep` 0 po 500 ms, `titleWalk` ≥ 8, bez `isMark`; `walkBroken` albo null to problem. `Wait-RingBack` przed `Assert-Ring` w krokach 5 i 6. Nagłówek pliku i pomoc skryptu opisują pomiar po tytule.
- [x] `web/page/drivers/netflix/check-title-walk.test.ts` (nowy) -- `$MarkTemplate`/`$StateTemplate` z `page-expressions.ps1` w jsdom na rzędzie z prostokątami: 8× prawo i 8× lewo z podmianą elementów w środku daje kroki ±1, przechadzkę 8 i 0, `onMarkTitle`; rząd kołowy 8 tytułów z przesunięciem o cykl daje `titleStep` 0; zniknięcie poprzedniego `href` daje `walkBroken`. -- „test werdyktu bez Netflixa” z `verify`.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-128, DW-129 `done` z odesłaniem; DW-126 i `keydown x24` wg przebiegów (częstość, nowy wpis od DW-150, gdy bez przyczyny).

**Acceptance Criteria:**
- Given `web/`, when `npm run contracts`, `npm run typecheck`, `npm test`, then wszystko zielone z nowymi testami.
- Given `tools/check-dpad-verdict.ps1` i `tools/check-watch-keys-prompt.ps1`, when uruchomione, then kod 0.
- Given publish z tego worktree i pusta `$ExcludedSteps`, when idą 3 kolejne pełne przebiegi `tools/check-netflix-dpad.ps1`, then każdy kończy się kodem 0 (albo 2 z samego `noGate`/`promptGaps`), a plan ma ścieżki dowodów i liczbę wystąpień problemów kroków 5, 6, 11 i 13a.

## Implementation Notes

**Budowa (2026-11-08, ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`).**
- Silnik (`focus.ts`): `FocusRow.identity?` i `FocusEngine.recover(rows)`. `place(element, row, rows)` zapamiętuje element, jego tożsamość i indeks rzędu liczony tylko wśród rzędów z `identity`, bo driver daje rzędy w dwóch kolejnościach (nagłówek pierwszy albo karuzele pierwsze), a `onTick` same karuzele. Każde `set` czyści pamięć (`placed = null`), a `place` wpisuje ją po `set`, więc `set(null)`, `set` na inny element (np. `followTwin`, `clicked`) i `suspend` kończą odzyskiwanie. `recover` działa tylko, gdy ring wciąż stoi na zapamiętanym elemencie i ten wypadł z DOM; kandydat to element `isInView` o tej samej tożsamości, jedyny albo jedyny w rzędzie o tym samym indeksie. Publiczne `recover` czyści `travels` jak `move`.
- Pierwsza gałąź bez ringu jest na początku `moveOnce`, przed `enter`, a nie wewnątrz `enter` (2026-11-08, auto): macierz chce, żeby klawisz przed tikiem ruszył od odzyskanej karty, a `enter` z definicji tylko stawia ring. Bez tego krok `right-i` po przerysowaniu dałby `titleStep` 0 zamiast 1. `enter` jest wołane tylko z `moveOnce`, więc to ta sama kolejność co w Code Map.
- Driver: `identity: href` w `carouselRows`; `onTick` poza `watch`: `fieldWindow`, a bez modalu `followTwin` i `recover(carouselRows(document))`, gdy `current()` null. Okno pola: `fieldUntil` (czas z `document.defaultView.performance`), ustawiane w `onScreen` przy pierwszym `search` dokumentu, kasowane w `onAction` i `onBack` (Back to też akcja) oraz po terminie albo gdy `reported` nie jest `search`; w oknie tik woła `releaseField` (pole oddaje fokus, gdy ring na nim nie stoi).
- Kontrola: `$MarkTemplate` zapisuje `msMarkHref`, `msPageHrefs`, `msWalk`, `msWalkRead`, `msWalkHref`, `msWalkRow` (`data-uia` rzędu, bo element rzędu też może być nowy), `msWalkBroken`, i uruchamia `msWalkStep` co 50 ms (poprzedni timer zdjęty, nowy gaśnie po 30 s). Krok poza zaznaczonym rzędem albo bez ringu nie liczy się. `$StateTemplate` najpierw woła `msWalkStep`, potem liczy `titleStep` tylko przy ringu z `href` w zaznaczonym rzędzie (wtedy przesuwa też punkt odczytu, więc odczyt bez ringu nie zjada ruchu), i `null`, gdy od poprzedniego odczytu przechadzka się przerwała. `titleCount`, `onMarkTitle`, `inMarkedTitles`, `walkBroken` jak w planie; pola DOM bez zmian.
- `helpers.ps1`: `Install-Recorder` z `msKeys` (ostatnie 500, `k` z listy `ArrowUp`…`Backspace` z `raw-keys.ts`, spacja jako `Space`, reszta `other`), `Get-PageFacts` z `keys` = ostatnie `keydown` wpisów listy (kroki 14 i 15 zerują sam licznik, więc rozbicie dotyczy tylko kluczy po zerowaniu; krok 14 bez zmian), `Get-KeysBreakdown`, `Assert-PageSilent` z rekordem `page-keys` i rozbiciem w problemie, `Wait-RingBack` (co 100 ms do `$RingGapMs`, rekord `ring-gap` z `ms`). `$RingGapMs = 1250` w stałych skryptu.
- Kroki 5 i 6: `Assert-TitleStep` (null to „title distance unknown”), `Assert-TitleWalk` (`walkBroken` i `titleStep` 0 przy odczycie w spoczynku). `right-settled`: `titleWalk` = `$CarouselSteps`; sprawdzenie „still on the first page” odpadło, bo w rzędzie kołowym 8 tytułów 8 kroków wraca na tytuł z zaznaczonej strony. `left-settled`: `titleWalk` 0 i `onMarkTitle`. Trzymana: `titleStep` 0 między odczytem po 500 ms a odczytem w spoczynku, `titleWalk` ≥ 8; `isMark` i `fromMark` zostają w rekordzie `held`. `Wait-RingBack` przed każdym `Assert-Ring` kroków 5 i 6, także przy znaczniku i odczycie po 500 ms.

**Dowody weryfikacji (2026-11-08, ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`).**
- `npm ci`, `npm run contracts` 0, `npm run typecheck` 0, `npm test` 0: 44 pliki, 1724 testy, w tym nowe `focus-rerender.test.ts` (12), `check-title-walk.test.ts` (9) i 7 testów `recover` w `focus.test.ts`. Kontrola mutacji (potem przywrócone): bez `focus.recover(...)` w `onTick` pada „tik bez klawisza”; bez `fieldWindow` w `onTick` padają oba testy okna pola; bez gałęzi `recoverOnce` w `moveOnce` pada „klawisz przed tikiem”.
- `Install-Recorder` i `Get-PageFacts` wyjęte z PowerShella i puszczone w jsdom: `ArrowRight` x2, litera nad polem jako `other` z `f` true, spacja jako `Space`, `Shift` i `Alt` poza listą; po `console.info.msKeydown=0` rozbicie ma tylko klucze po zerowaniu. `Get-KeysBreakdown` i `Wait-RingBack` sprawdzone w Windows PowerShell 5.1 na zaślepkach (`[ArrowRight x2, other x1; trusted 2; field 1]`; ring wraca po 216 ms; brak ringu kończy się po 323 ms przy oknie 300 ms).
- `tools/check-dpad-verdict.ps1` kod 0 („All verdict cases passed”, w tym `split-files`: ≤ 600 linii, ASCII bez BOM); `tools/check-watch-keys-prompt.ps1` kod 0. Pliki kontroli: `check-netflix-dpad.ps1` 553 linie, `helpers.ps1` 461, `page-expressions.ps1` 455, `steps-03-07-browse.ps1` 352.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` kod 0, potem 3 kolejne pełne przebiegi `tools/check-netflix-dpad.ps1` z pustą `$ExcludedSteps`, każdy `VERDICT PASS`, kod 0, `problems: []`:
  - `%LOCALAPPDATA%\MediaStation\logs\netflix-dpad-evidence-20261108-010439`
  - `%LOCALAPPDATA%\MediaStation\logs\netflix-dpad-evidence-20261108-010924`
  - `%LOCALAPPDATA%\MediaStation\logs\netflix-dpad-evidence-20261108-011404`
- Wystąpienia problemów w tych 3 przebiegach: krok 5 — 0, krok 6 — 0, krok 11 (`fresh-search` z fokusem pola, `keydown` przed wyszukiwaniem) — 0, krok 13a (`keydown`) — 0. Rekordów `ring-gap` i `page-keys` 0. Docelowy rząd zawsze `carousel-row-section-1` (indeks 0).
- DW-128 na żywo w każdym przebiegu: między `left-5` a `left-6` kart 211 → 207, a `left-settled` ma `inMarkedPage` false (stara asercja `not back on the first page` byłaby czerwona 3 z 3), zaś pomiar po tytule daje `titleStep` ±1 przy każdym klawiszu, `right-settled` `titleWalk` 8, `left-settled` `titleWalk` 0 i `onMarkTitle` true. `titleCount` 14 przy `right-settled` i 9 przy `left-settled` (Netflix trzyma w DOM różną liczbę tytułów), bez `walkBroken`. Trzymana strzałka: 23 powtórzenia, 24 dostarczenia, `titleWalk` 24, 0 tytułów po 500 ms.
- Przerysowanie rzędu z S3 (DW-128 część produktu) ani okno pola (DW-129) nie wystąpiły na żywo w tych przebiegach, więc ich dowodem są testy Vitest; częstość przed wpisem 2/92 i 1/92.
- `dotnet test`: 2711 z 2711 zielonych (dwa przebiegi, DW-149 tym razem nie wystąpiło).
- Rejestr: DW-128 i DW-129 `done 2026-11-08` z odesłaniem; DW-126 z częstością 1/95 i opisem rozbicia; nowy DW-150 dla `before-search keydown x24` (bez przyczyny, 1/95).

**Weryfikacja diffu przez sesję budowy (2026-11-08, ran on UM760).**
- Usterka w diffie: OK przy ringu, który wypadł z DOM, szedł przez `move(…, 'up')`, a gałąź `recoverOnce` w `moveOnce` odzyskiwała ring i przesuwała go rząd wyżej. Do tego `pageRows(document, null)` daje kolejność „karuzele pierwsze”, więc `up` po odzyskaniu nie szedłby do nagłówka jak zwykle. Poprawka (2026-11-08, auto) w `driver.ts` `onAction`: bez modalu i bez ringu najpierw `focus.recover(carouselRows(document))`, a OK po odzyskaniu kończy akcję bez kliku (użytkownik nie widział ringu na tej karcie). Nowe testy w `focus-rerender.test.ts`: „OK przed tikiem” (ring na karcie tego `href`, 0 klików) i „`up` przed tikiem” (ring rząd wyżej). Mutacja: bez tej linii pada „OK przed tikiem”, po przywróceniu przechodzi.
- Audyt macierzy: wiersze „Chwilowy brak ringu”, „`href` nieznany” (problem PowerShella) i „`keydown` na stronie” nie miały testu strony PowerShella. Nowy samotest `tools/check-dpad-title-steps.ps1` (11 przypadków: `Wait-RingBack`, `Assert-TitleStep`, `Assert-TitleWalk`, `Assert-PageSilent` z `Get-KeysBreakdown`, wyjęte z AST, `$RingGapMs` z AST skryptu), kod 0 w PowerShell 5.1 i 7, `-BreakCase ring-back` daje kod 1. Wymieniony w pomocy `tools/check-netflix-dpad.ps1`.
- `_bmad/custom/fp-orchestrator.toml` (nie należy do plików 7.36): kontrola scalenia dla zmian w `tools/check-netflix-dpad*` dostała `tools/check-dpad-title-steps.ps1` i wzmiankę o `check-title-walk.test.ts`, bo oba czytają pliki kontroli, a bez wpisu bramka scalenia ich nie puszcza (ta sama zasada co przegląd 7.34, A7/A8).
- Po poprawkach: `npm run contracts` 0, `npm run typecheck` 0, `npm test` 0 (44 pliki, 1726 testów); `tools/check-dpad-verdict.ps1` 0, `tools/check-watch-keys-prompt.ps1` 0, `tools/check-dpad-title-steps.ps1` 0. Dowody 3 przebiegów sprawdzone z dysku (`summary.code` 0, `problems` []). Poprawka OK zmienia bundle strony po tych przebiegach, więc przed końcem idzie publish i jeszcze jeden pełny przebieg.

## Plan Change Log

- 2026-11-08 (auto): engine-level testy `recover` dopisane do `web/page/runtime/focus.test.ts` (rozstrzygnięcie remisu po indeksie rzędu, `set(null)` i `set` na inny element, zawieszenie), bo test drivera nie pokrywa remisu dwóch rzędów.

## Review Triage Log

### 2026-11-08 — Review pass
- verdicts: 32 findings — high 0, medium 5, low 26, false 1, maybe-false 0
- findings:
  - `[medium]` `[patch]` Blind: końcowy kod nie przeszedł na żywo (3 przebiegi przed poprawką OK w `onAction`) — po poprawkach publish i 3 nowe pełne przebiegi (Auto Run Result).
  - `[low]` `[reject]` Blind: Verification i AC planu bez `tools/check-dpad-title-steps.ps1` — poprawka to edycja planu; samotest jest w Implementation Notes i w `merge_checks`.
  - `[false]` `[reject]` Blind: `deferred: []` we frontmatterze mimo DW-150 — pole zbiera odroczone uwagi przeglądu; DW-150 i DW-126 to wpisy rejestru z diagnozy, a nie odroczenia przeglądu.
  - `[low]` `[patch]` Blind: rozwiązanie DW-128 pomija część produktu — zdanie o `FocusRow.identity`/`recover` i dowodzie tylko z Vitest dopisane w `deferred-work.md`.
  - `[low]` `[patch]` Blind: `recoverOnce` bierze jedyne trafienie z dowolnego rzędu, więc ring może przejść do innego rzędu z tym samym tytułem — tylko kandydat w rzędzie o zapamiętanym indeksie.
  - `[low]` `[reject]` Blind: `onTick` buduje `carouselRows` co 250 ms bez ringu — sam `querySelectorAll`, prostokąty dopiero po `placed`; koszt pomijalny, a poprawka dokłada API.
  - `[low]` `[reject]` Blind: `followTwin` kończy odzyskiwanie — przerysowanie zaraz po przestawieniu kołowym nie zaszło w żadnym przebiegu; poprawka dokłada gałęzi w `set`/`place`.
  - `[low]` `[patch]` Blind: czekanie na ring po znaczniku, więc chwilowy brak ringu przy znaczniku daje kaskadę `title distance unknown` — `Wait-RingBack` przed `$MarkExpression` w krokach 5 i 6.
  - `[low]` `[reject]` Blind: trzymana strzałka nie porównuje `titleWalk` z dostarczeniami — to nowe sprawdzenie, a nie usterka zmiany; równość nie jest gwarantowana (klik w trakcie animacji).
  - `[low]` `[reject]` Blind: `inMarkedTitles` bez asercji — pole idzie do rekordów jako dowód, jak pola DOM (Always).
  - `[low]` `[patch]` Blind: lista klawiszy rejestratora powtarza `raw-keys.ts` bez powiązania — razem z Edge E3: lista uzupełniona o `PageUp`, `PageDown`, `Home`, `End`, nowy test jsdom sprawdza `PageUp`.
  - `[low]` `[reject]` Blind: rozbicie przy > 500 klawiszach i pustym `keys` — więcej niż 500 zabłąkanych klawiszy w jednym dokumencie się nie zdarzyło (max 24); poprawka dokłada pól.
  - `[low]` `[reject]` Blind: samotest nie łapie kolejności kluczy — kosmetyka testu; `Group-Object` zachowuje kolejność pierwszego wystąpienia.
  - `[low]` `[reject]` Blind: samotest nie biegnie przez asercje kroków 5 i 6 w treści kroku — te warunki przeszły na żywo w 6 przebiegach z prawdziwym przestawieniem; uprząż dla instrukcji w treści kroku to dodatkowa złożoność.
  - `[medium]` `[patch]` Blind: okno pola bez testu Back, zmiany ekranu i terminu — razem z VG1: przypadki „fokus po 4,5 s schodzi” i „Back kończy okno” w `focus-rerender.test.ts`.
  - `[low]` `[reject]` Blind: okno pola zdejmuje fokus pola klikniętego myszą w pierwszych 5 s — świeży dokument `/search` powstaje w produkcie tylko z adresu albo przeładowania, a klik myszą w pole w tych 5 s to przypadek bez obserwacji; poprawka dokłada nasłuchu.
  - `[low]` `[patch]` Blind: kontrola scalenia nie łapie zmian w samych samotestach — warunek w `fp-orchestrator.toml` wymienia też trzy samotesty.
  - `[low]` `[patch]` Blind: linia pomocy za szeroka — przełamana do szerokości bloku.
  - `[low]` `[patch]` Edge: `recoverOnce` filtruje kandydatów `isInView` (geometria bieżąca), a `moveOnce` żąda geometrii spoczynku, więc karta odzyskana w ruchu daje `enter` — kandydaci przez `onScreenAtRest`.
  - `[low]` `[reject]` Edge: okno pola zdejmuje fokus pola wybranego myszą, klawiaturą albo przy OSK — jak Blind wyżej; OSK otwiera się po OK, a akcja kończy okno.
  - `[low]` `[patch]` Edge: `PageUp`/`PageDown`/`Home`/`End` jako `other` — wspólne z wpisem Blind o liście klawiszy.
  - `[low]` `[reject]` Edge: aliasing kroku przy N ≤ 2 — rząd docelowy ma prawy przycisk, więc więcej tytułów niż widocznych kart (na żywo N 9–14); poprawka dokłada warunku.
  - `[low]` `[reject]` Edge: obcięcie listy przy 500 — jak Blind wyżej.
  - `[medium]` `[patch]` VG: żaden test nie dowodzi, że okno pola pokrywa odczyt 3 s kroku 11 — przypadek 4,5 s (wspólny z Blind wyżej).
  - `[medium]` `[patch]` VG: klasyfikacja rejestratora i wycinek `Get-PageFacts` nie biegną w żadnym teście — nowy test jsdom na wyrażeniach wyjętych z `helpers.ps1`.
  - `[low]` `[reject]` Intent: okno 1250 ms ze stałych produktu, a nie z pomiaru przestawienia — `PAGE_MS` to zmierzona animacja (stabilna od ~810 ms) z zapasem, a tik to czas, w którym produkt przywraca ring; uzasadnienie w Always.
  - `[low]` `[reject]` Intent: test bez Netflixa nie biegnie przez asercje kroków 5 i 6 — jak Blind wyżej.
  - `[low]` `[reject]` Intent: poprawka silnika sprawdzona na syntetycznym przerysowaniu, bez zrzutu prawdziwego — przerysowania nie da się wywołać bez nadzoru (2/92); ryzyko w Auto Run Result.
  - `[medium]` `[patch]` Intent: 3 przebiegi przed końcowym `driver.ts` — wspólne z pierwszym wpisem Blind.
  - `[low]` `[reject]` Intent: kolejność tytułów z DOM przy zmiennym N — argument w Design Notes, na żywo N 14 i 9 bez `walkBroken`.
  - `[low]` `[reject]` Intent: OK po odzyskaniu bez kliku poza intencją — ta sama zasada co istniejąca reguła drivera („OK nie kliknie elementu, którego użytkownik już nie widzi”), decyzja (auto) w Implementation Notes.
  - `[low]` `[reject]` Intent: DW-150 otwarty, DW-129 zamknięty na dowodzie z Vitest — DW-129 wybrał gałąź drivera z intencji; DW-150 zostaje otwarty z częstością jak DW-126.

## Design Notes

**Diagnoza (planowanie, 2026-11-08, ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`).** 92 foldery dowodów: krok 5 `left-settled` 8×, `left-i … DOM` 7× (wszystkie w `-222235`), krok 11 `fresh-search` 2×, `keydown` kroku 11 1×, kroku 13 1×.
- `-20261107-222706` (7.34): rząd 0, 4 karty widoczne. Elementy podmienione między `left-5` (`inMarkedPage` true) a `left-6` (kart 211 → 207); `left-settled` ma `index` 0 i `middleX` 143 jak `enter`, czyli ten sam slot. Usterka kontroli (DW-128).
- `-20261106-222235` (S3 rerun 1): przy `right-3` kart 81 (jak przed pierwszym klawiszem), 0 ringów; `right-4` ring na `index` 0 przy `leftWidth` 0. To usterka produktu: `enter()` nie zna nowych `row.key` i bierze pierwszy widoczny element pierwszego rzędu. Po niej `left-5…8` stoją na początku rzędu (bez lewego przycisku), co jest poprawne.
- `-20261107-210605`: `before-search keydown x24`, a krok 8 (różnica) 0 i `raw-keys-browse` 0, więc 24 zdarzenia doszły w krokach 3–7; trzymana strzałka dała 24 dostarczenia. Hak MediaStation połyka strzałki w `app`+`web` (`InputPolicy.ShouldSwallow`), a `raw-keys.ts` przepuszcza tylko nad polem tekstowym i na `/watch`, więc przyczyna nie wynika z kodu; rejestrator dostaje rozbicie, żeby następne wystąpienie ją pokazało.

Krok tytułu modulo N jest bezpieczny, bo jeden odczyt widzi najwyżej kilka ruchów (próbnik 50 ms, powtarzanie ok. 8/s), a N to liczba różnych `href` w DOM rzędu: przy rzędzie dłuższym niż DOM różnica i tak nie przekracza N/2.

## Verification

**Commands:**
- `cd web; npm run contracts; npm run typecheck; npm test` -- expected: kod 0, nowe testy w wyniku.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-dpad-verdict.ps1` i `tools/check-watch-keys-prompt.ps1` -- expected: kod 0.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`, potem 3× `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` -- expected: kod 0 (albo 2 z samego `noGate`/`promptGaps`); dowody i liczby wystąpień w planie.
- `dotnet test` -- expected: zielone; jedyny dopuszczony czerwony to `BrowserHostTests.Smoke_without_watch_fails_at_the_navigation_deadline_and_closes_the_browser` (DW-149).

## Auto Run Result

**Status:** `built` (2026-11-08, ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`).

**Summary.** Steps 5 and 6 of `tools/check-netflix-dpad.ps1` now count ring moves by title (`href`) instead of by DOM element, following Sofia's decision of 2026-11-07 on DW-128. The mark starts a title walk on the page: the row's distinct `href` in DOM order, one step every 50 ms and at each read, modulo their count. A read with no ring waits up to `$RingGapMs` = 1250 ms, which is `PAGE_MS` + `TICK_MS`. The S3 rerun-1 red (`-20261106-222235`) was a product defect: the whole page redrew (cards 289 → 81), the ring fell out of the DOM, and the next key put it on the first card of the first row. The engine (`focus.ts`) now recovers it: `FocusRow.identity` (the card's `href`) and `FocusEngine.recover`. Recovery runs in the driver's tick and before a key; it takes only the visible element of that title in the same row, in rest geometry, and OK only restores the ring. DW-129: a fresh `/search` document opens a 5 s window in which the tick takes focus off the field; any action or Back ends it. Steps 11 and 13a (DW-150, DW-126): the recorder now notes each keydown that reaches the page (key name from `SWALLOWED_KEYS` or `other`, `isTrusted`, field target), and the problem carries that breakdown. Step 14 and the step list are unchanged, and `$ExcludedSteps` is empty.

**Files.**
- `web/page/runtime/focus.ts`: `identity`, `recover`, recovery as the first branch of `moveOnce` without a ring.
- `web/page/drivers/netflix/driver.ts`: `identity: href`, `recover` in `onTick` and `onAction` (OK after recovery returns without a click), the field window (`fieldUntil`).
- `tools/check-netflix-dpad/page-expressions.ps1`: title walk in `$MarkTemplate`; `titleStep`, `titleWalk`, `titleCount`, `onMarkTitle`, `inMarkedTitles`, `walkBroken` in `$StateTemplate`.
- `tools/check-netflix-dpad/helpers.ps1`: recorder with `msKeys`, `Get-PageFacts` `keys`, `Get-KeysBreakdown`, `Assert-PageSilent` with a `page-keys` record, `Wait-RingBack`.
- `tools/check-netflix-dpad/steps-03-07-browse.ps1`: steps 5 and 6 by title, wait for the ring before the mark.
- `tools/check-netflix-dpad.ps1`: `$RingGapMs`; help.
- `tools/check-dpad-title-steps.ps1` (new): PowerShell self-test, 11 cases.
- `web/page/runtime/focus.test.ts`: engine tests for `recover`. `web/page/drivers/netflix/focus-rerender.test.ts` (new): row redraw and field window through the runtime. `check-title-walk.test.ts` (new): templates in jsdom. `check-recorder.test.ts` (new): recorder in jsdom.
- `_bmad/custom/fp-orchestrator.toml`: merge check also on the self-tests and the new tests (reason in Implementation Notes; not a 7.36 file).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: DW-128 and DW-129 `done`, DW-126 frequency 1/99, new DW-150 (1/99), DW-113 third occurrence.

**Review (thorough, 4 lenses, 32 findings).** high 0, medium 5, low 26, false 1. Patched: 3 medium entries and 7 low.
- Medium: final live runs on the final code; field-window tests at 4.5 s and on Back; jsdom test of the recorder.
- Low: recovery only in the same row; recovery in rest geometry; wait for the ring before the mark; `PageUp`/`PageDown`/`Home`/`End` in the key list; DW-128 text; merge-check condition; help wrap.

Deferred: 0. Rejected: 1 false and 19 low, each with its reason in the Review Triage Log.

**Follow-up review recommended: true.** First pass, 3 medium entries patched (0 high). Named unverified risk: neither the product's ring recovery after a row redraw nor the field window has happened live (2/92 and 2/92 before this entry); both rest only on Vitest with a synthetic redraw and synthetic focus.

**Verification (UM760).**
- `web/`: `npm run contracts` 0, `npm run typecheck` 0, `npm test` 0 (45 files, 1734 tests).
- `tools/check-dpad-verdict.ps1` 0, `tools/check-watch-keys-prompt.ps1` 0, `tools/check-dpad-title-steps.ps1` 0 (PowerShell 5.1 and 7; `-BreakCase` gives 1).
- `dotnet test`: 2711 of 2711 passed.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` 0, on the final code.
- Full runs of `tools/check-netflix-dpad.ps1` with an empty `$ExcludedSteps`, final code:
  - `netflix-dpad-evidence-20261108-025419`: code 1, only `[17] run aborted: login: no pageScreen error within 25 s`. After the cookie clear Netflix showed the profile gate (`pageScreen profiles`) instead of the login page; this is DW-113, its third occurrence, outside this entry's steps.
  - Then 3 consecutive runs, each `VERDICT PASS`, code 0, `problems: []`: `netflix-dpad-evidence-20261108-025959`, `-030445`, `-030931`.
- Earlier, before the review patches, 3 runs with code 0: `-010439`, `-010924`, `-011404`.
- Occurrences of problems in steps 5, 6, 11 and 13a: 0 in all 7 runs of this entry. Records: `ring-gap` 0, `page-keys` 0.
- DW-128 live: in 6 of the 7 runs Netflix swapped the row's elements between `left-5` and `left-6` (cards 211 → 207). `left-settled` had `inMarkedPage` false (the old red) and `titleWalk` 0 with `onMarkTitle` true. Held arrow: `titleWalk` 24, 0 titles after 500 ms.
- Screen dimming from HDCP (7.33) did not occur.

**Residual risks.**
- The engine's recovery and the field window are proven by tests only (see above). The 1250 ms window has not been reached live.
- DW-126 (13a) and DW-150 (step 11, `keydown x24`) remain open without a cause: 1/99 each. The next occurrence will carry the key breakdown.
- DW-113 can make a single run end with code 1 in step 17 (3/96).
- The 30 s title-walk timer: step 6 marks again right before its hold, so it is covered.

## Independent review

**2026-11-08, ran on UM760** (`MEDIASTATION`, `F7BSI`, `EliteMini Series`). Sesja „Review 7.35”, `bmad-review` na diffie `0f9b82a` względem `master` `b906bf2` (plan bez samego siebie w diffie, jako `claims` tylko dla edge-case). Soczewki: adversarial (17), edge-case-hunter (12), verification-gap (4); structure i prose nie dotyczą (diff kodu). 33 uwagi: patch 14, defer 9, reject 10.

**Patche** (decyzje 2026-11-08 (auto), sesja Review 7.35):
- P1, high (adversarial 1 i 2, edge 3 i 10, VG 2 i 3): okno 5 s zdejmowania fokusu z pola na świeżym `search` przeczy AD-6 („`focusin` po pierwszym `screen` to prawdziwe `true`, które zostawia polu fokus do pierwszej strzałki”) i decyzji epic-osk R1 (2026-11-06, DW-109: ten autofokus otwiera OSK bez OK). `osk{active:true}` nie idzie przez `onAction` (`runtime.ts`, AD-8), więc tik zdjąłby fokus pola pod otwartą OSK; teza z Review Triage Log „OSK otwiera się po OK” jest fałszywa. Wpis dopuszczał drugą gałąź DW-129 („albo plan dowodzi, że to usterka kontroli”), więc to nie luka w intencji: okno usunięte z `driver.ts` (`fieldUntil`, `fieldWindow`, `nowOf`), a krok 11h (`steps-11-search.ps1`) przyjmuje fokus pola po 3 s, gdy po nawigacji przyszedł `pageTextFocus {active: true}` (pole `lateAutofocus` w rekordzie `fresh-search`); pierwsza strzałka dalej musi go zdjąć. Siedem testów okna w `focus-rerender.test.ts` zastąpił jeden test AD-6 (fokus po pierwszym `screen` przeżywa 3 s ticków, schodzi z pierwszą strzałką); `text-focus.test.ts` 191–199 znów opisuje zachowanie kodu. DW-129: nowe `resolution`.
- P2, medium (adversarial 3, edge 1, VG 1): `set` kasował pamięć `recover`, więc ring postawiony przez driver (`onScreen` po zamknięciu modalu, gałąź `remembered` w `onAction`, `followTwin`) po przerysowaniu nie wracał. `FocusEngine.set(element, rows?)`: z `rows` element z rzędu z `identity` jest zapamiętany jak po `move`; trzy wywołania drivera podają `carouselRows(document)`. Testy: `focus.test.ts` („`set` z `rows` zapamiętuje jak `move`”), `focus-rerender.test.ts` (powrót z modalu, przerysowanie, tik: ring na karcie tego `href`). Mutacja: `focus.set(clicked)` bez `rows` w `onScreen` → ten test pada; przywrócone, przechodzi.
- P3, low (adversarial 13, edge 7): krok 6 nie sprawdzał ringu w odczycie `held-500`, a bez niego `titleStep` odczytu `later` obejmuje całe trzymanie i wygląda na ruch po puszczeniu. `Assert-Ring -State $at500 -Step 'held-500'`.
- P4, low (adversarial 10): lista klawiszy rejestratora powtarza `SWALLOWED_KEYS` bez powiązania. `SWALLOWED_KEYS` eksportowane z `raw-keys.ts`; nowy test w `check-recorder.test.ts`: każdy klawisz z tej listy ma w `msKeys` swoją nazwę.
- P5, low (adversarial 16, edge 12): DW-128 cytował przebiegi sprzed poprawek przeglądu budowy i „ten sam rząd” bez zastrzeżenia; dopisane przebiegi na końcowym kodzie, rozszerzenie `recover` z P2 i odesłanie do DW-151.

**Odroczone** (nowe wpisy w `deferred-work.md`):
- DW-151 (adversarial 4 i 15, edge 2): rząd odzyskiwanego ringu i rząd marszu tytułów kontroli to pozycja (indeks, `carousel-row-section-N`); rząd dodany albo usunięty nad ringiem przesuwa je. Brak stabilnego identyfikatora rzędu bez pomiaru takiego przerysowania.
- DW-152 (adversarial 8, edge 5 i 6, VG 4): marsz tytułów deduplikuje `href` po pierwszym wystąpieniu: tytuł powtórzony poza cyklem daje fałszywe kroki, a skok ringu między elementami tego samego `href` nie liczy się jako ruch. Odpowiedź na `also_consider`: tak, skok na kartę z tym samym `href` jest dla odczytów po klawiszu niewidoczny z założenia (decyzja Sofii 2026-11-07), a ring zostawiony na klonie poza ekranem łapie `onScreen` odczytów `settled`.
- DW-153 (adversarial 9): rozbicie `keydown` bez modyfikatorów i `repeat`; `isTrusted` jest `true` także dla CDP.
- DW-154 (adversarial 17): produkt nie loguje odzyskania ringu, więc żaden przebieg na żywo nie pokaże, że `recover` zadziałał; log wymaga zmiany kontraktu (AD-7).

**Odrzucone:**
- adversarial 5, edge 4 (OK po odzyskaniu bez kliku): decyzja (auto) budowy, ta sama reguła co „OK nie kliknie elementu, którego użytkownik już nie widzi”. Okno to najwyżej jeden tik (250 ms) po przerysowaniu, które samo zdjęło ring z ekranu; martwe OK da się powtórzyć, klik w złą kartę nie. Poza tym oknem R5 i wejście na kartę bez zmian (testy „OK przed tikiem” i istniejące testy kliku).
- adversarial 6 (przewinięcie w pionie przy odzyskaniu w tiku): odzyskanie tylko w rzędzie, w którym stał ring, i tylko karty na ekranie; `set` centruje wiersz jak przy każdym ruchu. Wejście to pilot, kursor znika bez ruchu, żadne R nie dotyczy przewijania myszą.
- adversarial 7 (`carouselRows` w każdym tiku): sam `querySelectorAll` rzędów 4 razy na sekundę, prostokąty dopiero przy zapamiętanym ringu; RTT kroku 6 na żywo bez zmiany. Jak w przeglądzie budowy.
- adversarial 11 (`$RingGapMs` bez zapasu): odzyskanie biegnie w najbliższym tiku (≤ 250 ms) i liczy geometrię spoczynku, więc nie czeka na animację; 1250 ms to 5 tików.
- adversarial 12 (`Wait-RingBack` wybacza każdą lukę): decyzja Sofii 2026-11-07 — brak ringu jest problemem dopiero, gdy trwa dłużej niż jedno przestawienie rzędu; każda luka idzie do rekordu `ring-gap`.
- adversarial 14, edge 8 i 11 (aliasing modulo N, dławiony timer, stop po 30 s): kontrola trzyma stronę na pierwszym planie (`Set-Front`), więc timer 50 ms nie jest dławiony; krok 6 znakuje tuż przed trzymaniem; na żywo N 9–14 i ok. 8 powtórzeń/s, czyli najwyżej jeden ruch na krok.
- edge 9 (limit 500 w `msKeys`, puste `keys`): najwięcej zabłąkanych klawiszy w jednym dokumencie to 24; jak w przeglądzie budowy.

**Weryfikacja po patchach (UM760):**
- `web/`: `npm run contracts` 0, `npm run typecheck` 0, `npm test` 0 (45 plików, 1731 testów: 1734 − 7 testów okna + 4 nowe). `package-lock.json` bez zmian, więc bez `npm ci`.
- `tools/check-dpad-verdict.ps1` 0, `tools/check-watch-keys-prompt.ps1` 0, `tools/check-dpad-title-steps.ps1` 0; parser PowerShella: `steps-11-search.ps1` i `steps-03-07-browse.ps1` bez błędów.
- `dotnet test`: 2711 z 2711 (DW-149 nie wystąpił).
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` 0; `publish/page/runtime.js` z 04:29, bez okna pola.
- Pełny przebieg `tools/check-netflix-dpad.ps1` na kodzie po patchach, pusty `$ExcludedSteps`: `netflix-dpad-evidence-20261108-032930`, `VERDICT PASS`, kod 0, `summary.problems` []. Rekordy: `ring-gap` 0, `page-keys` 0; `fresh-search` `activeIsField` false, `lateAutofocus` false (nowa gałąź kroku 11h nie zaszła); trzymana strzałka `titleWalk` 24, 0 tytułów po 500 ms. Odzyskanie ringu po przerysowaniu dalej nie zaszło na żywo (DW-154).

## Weryfikacja przed scaleniem (Build lead)

2026-11-08, ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), kod `6d4c08c` po niezależnym przeglądzie, świeży `dotnet publish` z worktree:

- `dotnet test` 2711/2711; w `web/` `npm run contracts`, `npm run typecheck`, `npm test` z kodem 0; `tools/check-dpad-verdict.ps1`, `tools/check-watch-keys-prompt.ps1`, `tools/check-dpad-title-steps.ps1` z kodem 0.
- Pełne przebiegi `tools/check-netflix-dpad.ps1` na końcowym kodzie: `netflix-dpad-evidence-20261108-032930` (przegląd) kod 0, `-033742` kod 0, `-034228` kod 1 wyłącznie przez `[17] run aborted: login: no pageScreen error within 25 s` (DW-113, krok 17 poza tym ticketem, wykluczony z werdyktu), `-034746` kod 0. Kroki 5, 6, 11 i 13a bez problemów we wszystkich 4 przebiegach.
- Decyzja (2026-11-08 (auto), Build lead): `verify` (3 kolejne przebiegi z kodem 0) uznany za spełniony z wykluczeniem kroku 17 przez DW-113, zgodnie z AGENTS.md (znany czerwony krok wykluczony jawnie z nazwą wpisu).
