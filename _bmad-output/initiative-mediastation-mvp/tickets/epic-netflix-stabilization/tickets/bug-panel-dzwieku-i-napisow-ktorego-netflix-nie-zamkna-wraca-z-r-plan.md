---
title: 'Panel dźwięku i napisów, którego Netflix nie zamknął, nie wraca z ringiem i nie pochłania Back (N4)'
type: 'bugfix'
ticket: '14'
created: '2026-11-11'
status: done
baseline_revision: 'f677bf670694e2d83db1441f841c5ab7b75338e8'
route: 'full'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/AGENTS.md'
warnings: ['oversized']
deferred:
  - summary: >-
      Nieudane zamknięcie panelu i termin `panelDismiss` w ukrytym oknie są sprawdzone tylko w Vitest (jsdom, podmieniony `visibilityState`); żywy przebieg pokazuje tylko udane zamknięcie (14c) (DW-201).
    evidence: |-
      Brief zabrania operacji zasilania i ekranu, a plan (Never) dopuszcza ukrycie tylko w Vitest. Nie zmierzono, że zminimalizowany kiosk Edge daje `visibilityState: 'hidden'` ani że prawdziwy Netflix zamyka panel po jednej powtórce zdarzeń opuszczenia po powrocie. Rozstrzygnie W8 w odbiorze epiki na UM760 (J5: Home przy otwartym panelu, powrót bez ringu, OK wznawia, Back jak poza panelem).
    location: >-
      web/page/drivers/netflix/driver.ts, syncPanel, runDismissClock
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Problem:** Po `closePanel` (Back, `pause`, nakładka) panel nie liczy się jako otwarty tylko przez `PANEL_WAIT_MS` (`panelClosing.until`); gdy Netflix nie usunie go po zdarzeniach opuszczenia (ukryte okno, dławienie), tik po 2 s znów ringuje ten sam panel, a każde następne Back zamyka go od nowa, więc ginie (W5, W8; retro F2.5). Osobno `panelDismiss` nie ma terminu i zamyka panel otwarty później fizyczną myszą (F2.18).

**Approach:** Panel zamknięty przez driver nie liczy się jako otwarty, dopóki jest w DOM, bez terminu; po `PANEL_WAIT_MS` widocznej strony driver raz powtarza zdarzenia opuszczenia, a panel, który i to przeżył, jest nieudanym zamknięciem: bez ringu, klawisze i Back jak poza panelem, tylko ↓ bierze go z powrotem (ring na wyborze napisów). `panelDismiss` wygasa po `PANEL_DISMISS_MS` = 5000 ms czasu, w którym strona jest widoczna (czas `visibilityState: 'hidden'` się nie liczy).

## Boundaries & Constraints

**Always:** tylko `driver.ts` drivera Netflixa i jego testy; mapowanie W1–W10, tabela kontekstów i tabela Back z EXPERIENCE bez zmian; jedynymi zdarzeniami do panelu są niezaufane `LEAVE_EVENTS` (jak dziś); udane zamknięcie (panel znika w `PANEL_WAIT_MS`) zachowuje się jak po 12.9; testy wzorem `watch-panel.test.ts` przez cały runtime (`startInPanel`, `press`, `back`, `tick`); komentarze i nazwy testów po angielsku.

**Never:** zmiana AD-1 (lista zaufanych klawiszy), `BrowserHost`, kontraktów i `tools/`; operacje zasilania i ekranu (dławienie i ukrycie tylko w Vitest przez podmianę `document.visibilityState`); usuwanie panelu z DOM przez driver; więcej niż jedna powtórka zdarzeń opuszczenia na jedno zamknięcie.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| AC1 nieudane zamknięcie | panel z ringiem, Netflix ignoruje leave; Back, potem `PANEL_WAIT_MS` + kilka tików | panel w DOM bez ringu; leave wysłane dwa razy (Back + jedna powtórka), potem już nie; ring według tabeli kontekstów (przycisk pominięcia, jeśli widoczny, inaczej brak) | — |
| AC2 Back nie ginie | ten sam panel po nieudanym zamknięciu; Back | `history.back` raz, `handled: true`, bez nowych leave; ↑ `none`, OK na grającym `player` (`Space`) | — |
| AC3 W8 panel nie znika | panel otwarty, `pause` przy `visibilityState: 'hidden'`, Netflix ignoruje leave; 60 s ukrycia, potem widoczna | w ukryciu bez powtórki; po powrocie jedna powtórka; panel bez ringu; OK → `video.play()` (`player`); Back → `history.back` | — |
| AC3 W8 panel znika po powrocie | jak wyżej, ale Netflix przetwarza leave tylko przy widocznej stronie | powtórka po powrocie zamyka panel (`panel()` null po `CLOSE_MS`), bez ringu, OK wznawia | — |
| AC4 dismiss wygasa | ↓ kliknął przycisk, Netflix nie rysuje panelu, `pause`; > 5 s widocznej strony; panel otwarty „myszą” (`showPanel()`) | driver go nie zamyka (0 leave), panel ma ring na wyborze napisów (tabela kontekstów) | — |
| AC4 ukrycie nie liczy się | ↓ klik, `pause` przy ukrytej stronie, 60 s ukrycia; widoczna, panel narysowany od razu po powrocie | panel zamknięty leave, bez ringu (jak test „3 s later” z 12.9) | — |
| ↓ na nieudanym zamknięciu | panel po nieudanym zamknięciu; ↓ | bez kliku przycisku; ring inset na wyborze napisów, `panel`; potem Back zamyka go znowu (leave), `handled` bez `history.back` | — |
| AC5 udane zamknięcie | panel, który Netflix usuwa w `CLOSE_MS` | wszystkie dotychczasowe testy W1–W10 bez zmian w asercjach i zielone, bez powtórki leave | — |
| Netflix usuwa panel po powtórce/później | panel po nieudanym zamknięciu znika z DOM | stan zamknięcia czyszczony, DOM-fokus na `player` (`restorePlayerFocus`); następny panel liczy się normalnie | — |

</intent-contract>

## Code Map

- `web/page/drivers/netflix/driver.ts`:
  - `PANEL_WAIT_MS` (l. 81), stałe `LEAVE_EVENTS` (83); dodać `PANEL_DISMISS_MS = 5000` z komentarzem (powód: rysowanie po kliku zmierzone 1,5 s, test 12.9 rysuje 3 s po `pause`; czas ukrytej strony się nie liczy, bo ukryte okno rysuje dopiero po powrocie — przegląd 12.9 adv 2).
  - stan modułu (l. 319–327): `panelClosing: { panel, until }` → rekord z polem powtórki (np. `retried: boolean`); `panelDismiss = false` → rekord z terminem liczonym tylko w widocznej stronie (np. `{ until: number | null }`, `null` gdy ukryta), z komentarzem zamiast „No deadline…”.
  - `openPanel` (479–484): panel równy `panelClosing.panel` nie liczy się jako otwarty bez warunku czasu.
  - `closePanel` (554–562): nowy rekord zamknięcia (`retried: false`).
  - `giveUpOpening` (578–581): uzbraja dismiss z terminem.
  - `requestPanel` (599–613): na początku, gdy `panelClosing` jest nieudanym zamknięciem (`retried` i minęło `until`) i panel jest w DOM: wyczyścić `panelClosing`, `ringPanel`, zwrócić `'panel'`, bez kliku. W oknie zamykania (przed powtórką) jak dziś. `panelDismiss = null` jak dziś.
  - `syncPanel` (671–703): panel zamykany zniknął → `restorePlayerFocus`, czyszczenie (jak dziś); minął `until`, panel w DOM, strona widoczna, bez powtórki → `dispatchMouse(panel, LEAVE_EVENTS)` raz, `retried = true`, `until = now + PANEL_WAIT_MS`; strona ukryta → bez powtórki; powtórka idzie w pierwszym tiku, który widzi stronę widoczną po upływie `until`; dismiss: ukryta → termin `null`, widoczna i `null` → `now + PANEL_DISMISS_MS`, minął → dismiss wyczyszczony; dalej `panelDismiss` aktywny zamyka panel jak dziś.
  - `resetPanel` (706–711) i `onPause` (1051–1057): czyszczą/uzbrajają nowe rekordy jak dziś flagę.
  - `onBack` (1014–1032): bez zmian logiki; korzysta z nowego `openPanel` (nieudane zamknięcie → `history.back`).
  - Widoczność: `document.visibilityState === 'hidden'`. Gdyby sam tik nie wystarczał (tik w ukryciu może nie biec), wolno dodać jeden nasłuch `visibilitychange` na `document` (wzorem `rememberProfiles`, raz na dokument); testy zdejmują nasłuchy przez `spies`.
- `web/page/drivers/netflix/watch-panel.test.ts`: stand-in Netflixa `showPanel` (108–116) dostaje wariant „ignoruje leave” i „usuwa przy leave tylko w widocznej stronie”; pomocnik ukrycia strony (`Object.defineProperty(document, 'visibilityState', { configurable: true, get })`, przywracany w `afterEach`; jsdom Vitest ma `pretendToBeVisual: true`, więc domyślnie `visible`). Nowy `describe` (np. `'a panel Netflix does not close (ticket 12.14)'`) z wierszami macierzy.
- Nie zmieniać: `web/page/runtime/*`, `tools/check-netflix-dpad*` (krok 14c sprawdza udane zamknięcie), fixture `watch-audio-subtitle.html`, inne gałęzie drivera.

## Tasks & Acceptance

**Execution:**
- [x] `web/page/drivers/netflix/driver.ts` -- stan zamknięcia bez terminu wykluczenia, jedna powtórka leave w widocznej stronie, ↓ bierze nieudane zamknięcie z powrotem, `panelDismiss` z terminem `PANEL_DISMISS_MS` czasu widocznej strony -- AC1–AC5, F2.5, F2.18.
- [x] `web/page/drivers/netflix/watch-panel.test.ts` -- po teście na każdy wiersz macierzy; testy AC1–AC4 i „↓ na nieudanym zamknięciu” czerwone na `f677bf6` (driver identyczny z `6b291b9`: `git diff 6b291b9 f677bf6 -- web/page` puste); sprawdzić to, uruchamiając nowe testy na driverze z bazy (`git stash` zabronione: kopia `driver.ts` z `git show f677bf6:...` w miejsce pliku na czas przebiegu, potem przywrócenie) i zapisać nazwy czerwonych testów w Implementation Notes -- AC6.

**Acceptance Criteria:**
- Given wiersze macierzy, when `npm test` w `web/`, then każdy ma test i wszystkie przechodzą, a stare testy `watch-panel.test.ts`, `watch-keys.test.ts`, `watch-prompts.test.ts`, `bundle.dom.test.ts`, `check-watch-panel.test.ts` przechodzą bez zmian asercji.
- Given driver z `f677bf6`, when nowe testy AC1–AC4 biegną na nim, then każdy pada.
- Given `npm run contracts`, `npm run typecheck`, `npm test` w `web/` i `dotnet test`, when uruchomione na gałęzi, then kod 0.
- Given opublikowana aplikacja (`dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`), when `tools/check-netflix-dpad.ps1` biegnie raz na bieżącej maszynie, then kod 0 (albo 2 z `noGate`/`promptGaps`/`loginGap`), a krok 14c (↓ otwiera panel, Back zamyka) bez nowych problemów.

## Design Notes

Dlaczego wykluczenie bez terminu, a nie dłuższy termin: tik w ukrytym oknie biegnie rzadko, a powrót z Home może nastąpić po godzinach, więc każdy termin czasu ściennego daje ten sam błąd później. Wykluczenie trzyma się elementu: Netflix wyjmuje panel z DOM przy zamknięciu (pomiar 12.9), więc nowo otwarty panel to nowy element i liczy się normalnie. Powtórka leave jest jedna i dopiero w widocznej stronie: w ukryciu Netflix może zdarzeń nie przetworzyć, po powrocie zwykle tak (W8 „bez panelu”). ↓ na nieudanym zamknięciu: użytkownik widzi panel i prosi o niego, więc ring wraca bez kliku przycisku (drugi klik przy otwartym panelu nic nie robi — pomiar 12.9).

## Verification

**Commands:**
- `cd web && npm run contracts && npm run typecheck && npm test` -- expected: kod 0.
- `dotnet test` -- expected: 0 błędów (kontrola scalenia 1).
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`, potem `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` raz, bez `-EpisodePrompts` -- expected: kod 0 (albo 2 z `noGate`/`promptGaps`/`loginGap`); krok 14c z `targets [panel]`, Back `handled [true]`, panel zamknięty, `panelStopped` 0.

**Manual checks (if no CLI):**
- Przed i po przebiegu: 0 procesów MediaStation, brak Edge z `--remote-debugging-port` (w tym osierocony kiosk na 9224), `foreground.lock` wolny; obserwacje D-pada (DW-126, DW-146, DW-147, DW-150, DW-151, DW-152, DW-154, DW-156) jako `Update` w `deferred-work.md`. Bez sondy `tools/netflix-watch-panel-probe.mjs`, bez `tools/check-netflix-pause.ps1`, bez zmiany wyboru napisów i dźwięku, bez operacji zasilania i ekranu.

## Implementation Notes

- Ran on UM760 (`MEDIASTATION` / `F7BSI` / `EliteMini Series`), 2026-11-11, worktree `azure-glacier`, gałąź `ticket/12.14-panel-dzwieku-i-napisow-ktorego-netflix-nie`. `npm ci` w `web/` kod 0.
- Dlaczego full: szacunek > 100 linii (driver ~40, testy ~150).
- Decyzja (2026-11-11 (auto), budowa, Notes ticketu zostawiają wybór budowie): nieudane zamknięcie = wykluczenie z ringu bez terminu + jedna powtórka zdarzeń opuszczenia w widocznej stronie; Back i klawisze przechodzą dalej jak poza panelem, ↓ bierze panel z powrotem. Termin `panelDismiss`: 5000 ms czasu widocznej strony.
- Driver (`driver.ts`): `PANEL_DISMISS_MS = 5000`; `panelClosing` ma `retried`, a `openPanel` wyklucza panel zamykany, dopóki jest w DOM, bez terminu; tik (`syncPanel`) powtarza `LEAVE_EVENTS` raz, w pierwszym tiku z widoczną stroną po `until`, i przesuwa `until` o `PANEL_WAIT_MS`; `failedClose()` = powtórka była, `until` minęło, panel w DOM; `requestPanel` na nieudanym zamknięciu czyści zamknięcie i dismiss, stawia ring (`ringPanel`) i zwraca `panel` bez kliku. `panelDismiss: { until: number | null } | null`; `runDismissClock` (tik i nasłuch) zeruje termin przy ukrytej stronie, po powrocie liczy od nowa pełne 5000 ms (zgodnie z Code Map: termin od nowa, a nie suma czasu widocznego), po terminie dismiss wygasa.
- Decyzja (2026-11-11 (auto), budowa): dodany jeden nasłuch `visibilitychange` na `document` (`watchVisibility`, raz na dokument, zakładany przy uzbrojeniu dismiss), bo pauza może przyjść przy widocznej stronie, a tik w ukrytym oknie może nie biec; wtedy termin z czasu ściennego wygasałby w ukryciu. Powtórka leave nasłuchu nie potrzebuje (tik sprawdza widoczność przy powtórce).
- Testy (`watch-panel.test.ts`): stand-in `showPanel` czyta `onLeave` (`closes` | `ignores` | `whenVisible`), `setVisibility` podmienia `document.visibilityState` i wysyła `visibilitychange`, `afterEach` usuwa własną właściwość. Nowy `describe('a panel Netflix does not close (ticket 12.14)')`: 11 testów, po jednym na wiersz macierzy (AC1 dwa: bez przycisku i z przyciskiem pominięcia; AC4 „ukrycie” dwa: ukrycie przed i po `pause`). Stare asercje bez zmian.
- AC6, przebieg na driverze z bazy (`git diff --quiet 6b291b9 f677bf6 -- web/page` kod 0; `driver.ts` z `git show f677bf6:...` w miejsce pliku, `git diff --quiet f677bf6 -- driver.ts` kod 0, potem przywrócenie kopii; bez `git stash`): czerwone 8 z 11: „AC1: Back on a panel Netflix keeps…”, „AC1: a skip prompt on the screen at Back keeps the ring through the failed close”, „AC2: Back after the failed close is `history.back` once…”, „AC3: `pause` with the page hidden and a panel Netflix keeps…”, „AC3: `pause` with the page hidden, and Netflix closes the panel only while visible…”, „AC4: the dismiss of a given-up opening lapses after `PANEL_DISMISS_MS`…”, „↓ on the failed close takes the panel back without a click…”, „Netflix removes the failed-close panel later…”. Zielone na bazie 3: oba „AC4: time with the page hidden does not count (before/after)” i „AC5: a panel Netflix removes within `CLOSE_MS`…” — opisują zachowanie, które baza już ma (dismiss bez terminu nigdy nie wygasa; udane zamknięcie bez powtórki), więc z definicji nie mogą paść na bazie; pilnują, by nowy termin i powtórka ich nie zepsuły. Odstępstwo od „każdy test AC4 pada” w Acceptance Criteria: dotyczy tylko wiersza „AC4 ukrycie nie liczy się”.
- Pierwsza próba przebiegu na bazie była nieważna: `Set-Content -NoNewline` w PowerShell skleił linie pliku (wszystkie 11 czerwone z błędu składni); powtórzona przez `git show … >` w Bash, wynik jak wyżej.
- Weryfikacja na UM760: `npm run contracts` 0, `npm run typecheck` 0, `npm test` 0 (51 plików, 1952 testy; `watch-panel.test.ts` 47/47), `dotnet test` 0 (3003/3003), `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` 0 (bundle `publish/page/runtime.js` zawiera nowy kod).
- Przed przebiegiem żywym: 0 procesów MediaStation, brak Edge z `--remote-debugging-port`, `foreground.lock` nie istnieje, zadanie `MediaStation-PauseMeasure` niezarejestrowane.
- Przebieg żywy na UM760, raz, bez `-EpisodePrompts`: `tools/check-netflix-dpad.ps1` kod 0, `VERDICT PASS`, dowody `netflix-dpad-evidence-20261111-012606` (`summary`: `problems []`, `excluded []`, bez `noGate`/`loginGap`). Krok 14c: `watch-keys-down` `targets [panel]` (kontrolki ukryte, ring inset na wyborze napisów), `watch-keys-panel-back` `handled [True]`, `delivered` 1, `screens` 0, panel zamknięty (`panel false`, ringi 0/0), `panelStopped` 0. Ścieżka udanego zamknięcia (AC5) na żywym Netflixie bez zmian. Nieudanego zamknięcia ani ukrycia okna przebieg nie wywołuje (zgodnie z Never: tylko Vitest).
- Po przebiegu: 0 procesów MediaStation, brak Edge z `--remote-debugging-port`, `foreground.lock` nie istnieje. Obserwacje D-pada dopisane jako `Update 2026-11-11 (auto), budowa 12.14` w `deferred-work.md`: DW-126 (`final: keydown 0`), DW-146 (29 odczytów `watch-keys-dom`, wszystkie `prompts []`), DW-147, DW-150, DW-151, DW-152, DW-154 (brak `ring-gap`), DW-156 (bez `[14] watch-keys-paused-left`).
- Ryzyko zostawione: wykluczenie trzyma się elementu bez terminu, więc gdyby Netflix ponownie pokazał ten sam element panelu (zamiast nowego, jak w pomiarze 12.9), driver nie da mu ringu, dopóki użytkownik nie naciśnie ↓. `onPause` na panelu po nieudanym zamknięciu zamyka go od nowa (nowe zamknięcie, więc znów jedna powtórka), co jest zgodne z „jedna powtórka na jedno zamknięcie”.
- Po przeglądzie (2026-11-11 (auto), ran on UM760): `failedClose()` = powtórka była i panel w DOM (bez drugiego `PANEL_WAIT_MS`), a przesunięcie `until` przy powtórce usunięte (nikt go już nie czyta); komentarz `PANEL_DISMISS_MS` mówi, że zegar staje w ukryciu i po pokazaniu liczy pełne 5000 ms od nowa. Sześć nowych testów (↓ zaraz po powtórce; nasłuch `visibilitychange` bez tików w ukryciu przez `vi.setSystemTime`, czerwony bez `watchVisibility`; panel 4 s po powrocie dalej zamykany; `pause` na nieudanym zamknięciu; AC4 dosłownie: `pause` przy otwartym panelu nie uzbraja dismiss; W8 w kolejności pauza → ukrycie). `watch-panel.test.ts` 53/53.

## Plan Change Log

## Review Triage Log

### 2026-11-11 — Review pass
- verdicts: 27 findings — high 0, medium 2, low 14, false 6, maybe-false 5
- findings:
  - `[low]` `[patch]` (blind 1) ↓ między Back a nieudanym zamknięciem (do ~4 s) klika przycisk otwartego panelu, `panel` bez ringu — prawda (`failedClose` czekał jeszcze `PANEL_WAIT_MS` po powtórce). Łatka: nieudane zamknięcie od chwili powtórki (`retried` i panel w DOM), test ↓ zaraz po powtórce.
  - `[medium]` `[patch]` (blind 2) Nasłuch `visibilitychange` bez testu — grupa z verification-gap 1; łatka: test z `vi.setSystemTime` bez tików w ukryciu.
  - `[false]` `[reject]` (blind 3) Nasłuch wycieka między testami — `spies` w `beforeEach` przechwytuje `document.addEventListener` drivera i `afterEach` go zdejmuje, a `vi.resetModules()` w `startWatching` daje świeży moduł z `watchingVisibility = false`.
  - `[false]` `[reject]` (blind 4) „Raz na dokument” vs flaga modułu — w produkcji każdy dokument ma własny bundle (komentarz przy `firstScreen`), więc moduł = dokument.
  - `[low]` `[patch]` (blind 5) Komentarz `PANEL_DISMISS_MS` sugeruje sumę czasu widocznego, a zegar startuje od nowa przy każdym pokazaniu — łatka: poprawiony komentarz.
  - `[false]` `[reject]` (blind 6) Po Home strona może zostać `visible`, dismiss wygasa po 5 s, spóźniony panel dostaje ring — w widocznej stronie Chromium nie dławi tików ani rysowania, więc panel z kliku pojawia się w ~1,5 s (pomiar 12.9), przed terminem 5 s; dławienie, przed którym chronił brak terminu, zachodzi tylko w ukryciu, a ukrycie zatrzymuje zegar.
  - `[low]` `[patch]` (blind 7) Brak testu terminu po powrocie — łatka: test panelu narysowanego 4 s po powrocie (zamknięty).
  - `[low]` `[reject]` (blind 8) Odstępstwo „każdy test AC4 pada na bazie” bez wpisu w Plan Change Log — naprawa to edycja planu tej budowy; kryterium ticketu (AC6: każde z 1–4 ma test czerwony na bazie) spełnione.
  - `[maybe-false]` `[reject]` (blind 9) Ryzyko „ten sam element pokazany ponownie” bez właściciela — rozstrzygnąłby żywy pomiar ponownego otwarcia przy pozostawionym panelu; gdyby prawda, tylko `low` (panel bez ringu do ↓, które go bierze).
  - `[low]` `[patch]` (blind 10) Brak testu `pause` na panelu po nieudanym zamknięciu — łatka: test (nowe leave, jedna powtórka, bez ringu, OK wznawia, Back `history.back`).
  - `[low]` `[reject]` (blind 11) Stałe drivera skopiowane w teście — tak jak dotychczasowe `OPEN_MS`/`CLOSE_MS`; eksport to nowa powierzchnia modułu, a rozjazd wyszedłby czerwonym testem czasu.
  - `[low]` `[reject]` (blind 12) Tytuł planu i numery linii Code Map — naprawa to edycja planu tej budowy.
  - `[low]` `[reject]` (edge 1) Jedyna powtórka może pójść, gdy Netflix jeszcze nie odpowiada, i panel zostaje nieudanym zamknięciem — to zaprojektowany stan łagodny (bez ringu, Back dalej, ↓ bierze panel, kolejne Back zamyka z nową powtórką); opóźnianie powtórki to nowa gałąź.
  - `[low]` `[patch]` (edge 2) = blind 1.
  - `[maybe-false]` `[reject]` (edge 3) Drugi element panelu obok wykluczonego — pomiar 12.9: drugi klik przy otwartym panelu nic nie robi, Netflix ma jeden panel; gdyby prawda, `low`.
  - `[maybe-false]` `[reject]` (edge 4) Netflix chowa zostawiony panel CSS-em zamiast wyjąć z DOM — pomiar 12.9: zamknięcie wyjmuje panel z DOM; gdyby prawda, `low` (↓ ringuje niewidoczny panel).
  - `[maybe-false]` `[reject]` (edge 5) Powtórka w pierwszym widocznym tiku, bez czekania w widocznej stronie — Code Map tak to ustala; czy Netflix przetwarza zdarzenia od razu po powrocie, rozstrzygnąłby żywy W8; gdyby nie, `low` (stan nieudanego zamknięcia jak w edge 1).
  - `[low]` `[reject]` (edge 6) Dwa testy AC4 „ukrycie” zielone na bazie — strażnicy zachowania, które baza ma; AC6 ticketu spełnione; naprawa to edycja planu.
  - `[medium]` `[patch]` (verification-gap 1) Nasłuch `visibilitychange` bez testu (dowód soczewki: usunięcie nasłuchu nie łamie testu) — łatka: test wg dyspozycji soczewki, sprawdzony czerwony bez `watchVisibility`.
  - `[low]` `[patch]` (verification-gap, inne 1) = blind 1.
  - `[false]` `[reject]` (intent 1) Back po nieudanym zamknięciu wychodzi z `watch` (R-B) — AC2 ticketu wprost: Back jak poza panelem, a Notes dopuszczają „przepuszczenie Back”.
  - `[low]` `[patch]` (intent 2) AC4 dosłownie (pauza przy otwartym panelu, bez klikniętego otwarcia) bez testu — łatka: test, panel otwarty myszą po pauzie zostaje z ringiem.
  - `[low]` `[reject]` (intent 3) Panel narysowany > 5 s po powrocie dostaje ring — w widocznej stronie panel z kliku rysuje się w ~1,5 s; dłuższy termin wróciłby do F2.18.
  - `[maybe-false]` `[defer]` (intent 4) AC1–AC4 tylko w jsdom, żywy przebieg tylko AC5 — brief zabrania operacji ekranu; `medium (unverified)` w `deferred`, rozstrzygnie W8 w odbiorze (J5).
  - `[low]` `[patch]` (intent 5) Testy nieudanego zamknięcia ukrywają stronę przed `pause`, a prawdziwa kolejność to pauza → minimalizacja — łatka: test pauzy przy widocznej stronie i ukrycia zaraz po niej.
  - `[false]` `[reject]` (intent 6) AC6 8/11 — soczewka sama stwierdza, że każde z kryteriów 1–4 ma test czerwony na bazie.
  - `[false]` `[reject]` (intent 7) Wpisy w `deferred-work.md` poza intencją — brief wymaga `Update` obserwacji D-pada.

## Auto Run Result

**Status:** built (2026-11-11, ran on UM760: `MEDIASTATION` / `F7BSI` / `EliteMini Series`).

**Wynik.** Panel dźwięku i napisów zamknięty przez driver (Back, `pause`, nakładka) nie liczy się jako otwarty, dopóki jest w DOM, bez terminu, więc tik nie ringuje go z powrotem po `PANEL_WAIT_MS`. W pierwszym tiku z widoczną stroną po `PANEL_WAIT_MS` driver raz powtarza niezaufane zdarzenia opuszczenia; panel, który i to przeżył, jest nieudanym zamknięciem: bez ringu, ring według tabeli kontekstów (przycisk pominięcia albo brak), klawisze i Back jak poza panelem (`history.back`, OK wznawia), a ↓ bierze go z powrotem z ringiem inset bez kliku przycisku. `panelDismiss` (oczekujące otwarcie porzucone przy `pause` albo innym klawiszu) wygasa po `PANEL_DISMISS_MS` = 5000 ms widocznej strony: w ukryciu zegar stoi (tik i nasłuch `visibilitychange`), po pokazaniu liczy pełne 5 s od nowa; panel otwarty później myszą zostaje. Udane zamknięcie bez zmian (W5, W7). AD-1 bez zmian; DW-176 bez `Update` (bez nowych celów ani metod kontraktu).

**Pliki:**
- `web/page/drivers/netflix/driver.ts` -- `panelClosing` z `retried` i bez terminu wykluczenia, `failedClose`, jedna powtórka leave w `syncPanel`, ↓ na nieudanym zamknięciu w `requestPanel`, `panelDismiss` z terminem czasu widocznej strony (`PANEL_DISMISS_MS`, `runDismissClock`, `watchVisibility`).
- `web/page/drivers/netflix/watch-panel.test.ts` -- stand-in z `onLeave` (`closes`/`ignores`/`whenVisible`), `setVisibility`; `describe('a panel Netflix does not close (ticket 12.14)')`, 17 testów.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- `Update` obserwacji D-pada (DW-126, DW-146, DW-147, DW-150, DW-151, DW-152, DW-154, DW-156); bez nowych wpisów DW.

**Przegląd (thorough: blind-hunter, edge-case-hunter, verification-gap, intent-alignment):** 27 uwag — high 0, medium 2, low 14, false 6, maybe-false 5. Łatki (7 wpisów): medium 1 (test nasłuchu `visibilitychange` bez tików w ukryciu), low 6 (nieudane zamknięcie od chwili powtórki, więc ↓ nie klika przycisku otwartego panelu przez 4 s; komentarz `PANEL_DISMISS_MS`; testy: termin po powrocie, `pause` na nieudanym zamknięciu, AC4 dosłownie, kolejność pauza → ukrycie). Odłożone: 1 (`medium (unverified)`: nieudane zamknięcie i ukryte okno tylko w Vitest; rozstrzyga W8/J5 odbioru). Odrzucone: blind 3, 4, 6 (`false`: nasłuchy zdejmuje `spies`, moduł na dokument, widoczna strona rysuje panel przed terminem), blind 8, 12, edge 6 (naprawa to edycja planu), blind 9, edge 3, 4, 5 (`maybe-false`, gdyby prawda tylko `low`), blind 11 (eksport stałych to nowa powierzchnia), edge 1 (stan nieudanego zamknięcia jest łagodny z założenia), intent 1, 6, 7 (`false`), intent 3 (dłuższy termin wraca do F2.18).

**Follow-up review:** `false` — poprawiony 1 wpis medium (< 2), 0 high. Łatki według werdyktu: high 0, medium 1, low 6.

**Weryfikacja:** po łatkach `npm run contracts`, `npm run typecheck` kod 0, `npm test` 51 plików / 1958 testów, 0 błędów (`watch-panel.test.ts` 53); `dotnet test` 3003/0. Testy czerwone na bazie (`f677bf6`, `web/page` identyczne z `6b291b9`): 8 z 11 pierwszych nowych (AC1–AC4, ↓ na nieudanym zamknięciu, późniejsze usunięcie panelu), plus „↓ zaraz po powtórce” na warunku sprzed łatki i test nasłuchu bez `watchVisibility`; zielone na bazie z założenia strażnicy: dwa „AC4 ukrycie” i AC5. Żywy `tools/check-netflix-dpad.ps1` raz (brief: jeden przebieg), przed łatkami przeglądu: kod 0, `VERDICT PASS`, `problems []`, `excluded []`, dowody `%LOCALAPPDATA%\MediaStation\logs\netflix-dpad-evidence-20261111-012606`; krok 14c `targets [panel]`, Back `handled [True]`, panel zamknięty, `panelStopped` 0. Łatki przeglądu zmieniają tylko ścieżkę nieudanego zamknięcia (po powtórce) i komentarz, której 14c nie przechodzi (Netflix usuwa panel w ~1,2 s), więc przebiegu nie powtórzono. Przed i po przebiegu: 0 procesów MediaStation, brak Edge z `--remote-debugging-port` (bez osieroconego kiosku na 9224), `foreground.lock` wolny. Obserwacje D-pada: DW-156 nie wrócił, DW-126/DW-150 bez `saw keydown`, DW-146/DW-147 bez przycisku w kroku 14 (29 odczytów, `prompts []`), DW-151/DW-154 bez `ring-gap`, DW-152 bez `moved N titles`. Kontrole scalenia: 1 `dotnet test` zielony; 2 `web/` zielone; 3 i 4 nie dotyczą (bez zmian w `tools/`).

**Ryzyka rezydualne:** nieudane zamknięcie i termin dismiss w prawdziwym zminimalizowanym kiosku niezmierzone na żywo (W8/J5 odbioru); wykluczenie trzyma się elementu, więc ten sam element pokazany ponownie przez Netflix zostaje bez ringu do ↓; panel narysowany > 5 s po powrocie z porzuconego otwarcia dostałby ring.
