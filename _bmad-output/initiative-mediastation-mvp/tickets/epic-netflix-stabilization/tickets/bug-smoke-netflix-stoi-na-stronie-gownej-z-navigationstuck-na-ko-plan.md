---
title: '`--smoke netflix` znosi wolny Netflix na `/browse` i mówi, w co trafiło OK'
type: 'bugfix'
ticket: '1'
created: '2026-11-09'
status: 'built'
baseline_revision: 'e10706ee1596bf88f686acbb7f91e39e95c7f228'
route: 'full'
route_source: 'auto'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: true
context:
  - '{project-root}/AGENTS.md'
warnings: ['oversized']
deferred: []
---

<intent-contract>

## Intent

**Problem:** Smoke (`SmokeFlow`) wysyła OK co 3 s, najwyżej 3 na wizytę ekranu, a na `/browse` bez bramki profilu wolny Netflix zjada ten budżet na dwa sposoby: (1) karty jeszcze się nie narysowały, więc OK bez ringu stawia ring w nagłówku (`pageRows` → `nav-home`), a następne OK klikają „Home” i ekran zostaje `browse`; (2) OK klika kartę, ale modal przychodzi dopiero po odpowiedzi `/graphql` (> 3 s), więc trzecie OK tylko przywraca ring na kartę i czwarty tik daje `navigationStuck`. Raport ani log nie mówią, w co trafiły OK.

**Approach:** Driver: OK bez ringu na `browse`, gdy żaden rząd treści nie ma celu na ekranie, nic nie robi (nie wchodzi w nagłówek). Automat: większy budżet OK na wizytę ekranu (`MaxOksPerScreen` 3 → 6). Strona odpowiada na każde `action` nową odpowiedzią `actionResult { target }` (rodzaj celu z zamkniętej listy), host loguje `pageActionResult`, a `check-smoke.ps1` przy porażce nawigacji wypisuje cele OK z ostatniego ekranu.

## Boundaries & Constraints

**Always:** AD-1 (bez `Runtime.enable`, lista metod CDP zamknięta), AD-6 (rozpoznanie celu tylko w driverze; runtime i host nie znają selektorów), AD-16 (nowy payload to rekord Core ze schematem i wygenerowanym typem TS), AD-7 (koperta v1, odpowiedź z `id` żądania, obcy prefiks → `pageMessageRejected {reason: id}`). `target` to rodzaj elementu, nigdy tekst, tytuł, `href` ani `data-uia` z identyfikatorem. Fixture'y minimalne i oczyszczone. Pliki testów ≤ 1000 linii.

**Never:** zmiana kolejności rzędów `pageRows`, ruchu strzałek, zachowania na `search`, `modal`, `title`, `watch`, `profiles`; nowy klawisz w smoke poza `ok` i `back`; sterowanie stroną z hosta; Orchestrator nie dostaje nowego Eventu z `actionResult` (tylko log); zmiana `NavigateTimeout` (60 s) i `ActionInterval` (3 s); `check-netflix-pause.ps1` (wpis 2).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Browse bez kart | `browse`, nagłówek jest, rzędów treści brak; OK bez ringu | ring zostaje `null`, `actionResult {target: none}` | brak |
| Karty później | jak wyżej, potem rzędy; OK, OK | 1. OK: ring na pierwszej karcie (`ring`); 2. OK: klik karty (`card`) | brak |
| Strzałka bez kart | `browse` bez rzędów, `down`/`up` | jak dziś: ring wchodzi w nagłówek (`ring`) | brak |
| Wolny modal | smoke: OK→`card`, modal po 7 s | `MaxOksPerScreen` 6: modal przychodzi przed 7. tikiem, przebieg idzie dalej | `navigationStuck` dopiero po 6 OK bez zmiany ekranu |
| Stuck | 6 OK na `browse` bez zmiany | `navigationStuck`, `lastScreen browse`; log ma `pageActionResult` każdego OK | check-smoke wypisuje cele OK ostatniego ekranu |
| Zła odpowiedź | `actionResult` z `id: null`, obcym prefiksem, bez liczby po `-a`, zły `target` | brak wpisu `pageActionResult` | `pageMessageRejected` z `id` albo `payload` |
| Driver rzuca / brak drivera | `action` | wynik `error` bez odpowiedzi / tylko `console.info` bez odpowiedzi | jak dziś |

</intent-contract>

## Code Map

- `web/page/drivers/netflix/driver.ts` -- `onAction` (l. 507-601): ścieżki `soleTargets`, `watch`, `recover`, klik `focused`, `clicked`, końcowe `focus.move(pageRows…, 'up')` (l. 599); `pageRows` (l. 240) bez ringu daje `[...carousels, ...results, ...suggestions, ...header]`; `screenName` (l. 335); stałe `CARD`, `NAV`, `ACTIONS`, `FIELD`, `TILE`.
- `web/page/runtime/driver.ts` -- `ServiceDriver.onAction(...): void` (l. 30) → zwraca rodzaj celu.
- `web/page/runtime/runtime.ts` -- handler `action` (l. 137-149); wzór odpowiedzi: `back` (l. 152-160, `reply('backResult', …)`).
- `src/MediaStation.Core/Contracts/PageMessages.cs` -- stałe typów (`BackResultType` l. 31), `Parse` (l. 123-140, wzór `isBackResult`/`ReadBackResult` l. 230), `PageMessageResult` (l. 514), `PageScreenName`/`PageScreen` (l. 391-407, wzór enuma ze `StrictEnumConverter`).
- `src/MediaStation.Core/Contracts/ContractJson.cs` -- lista eksportu schematu (l. 113-121).
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs` -- `id` akcji `{prefiks}-{seq}` (l. 161) → `{prefiks}-a{cmdId}`; infiksy (l. 24-31).
- `src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs` -- rozgałęzienie (l. 145), wzór `OnBackResult` (l. 219-236).
- `src/MediaStation.Core/Smoke/SmokeFlow.cs` -- `MaxOksPerScreen` (l. 106), komentarze l. 71, 473.
- `tests/MediaStation.Core.Tests/SmokeFlowTests.Phases.cs`, `SmokeFlowTests.ProfileGate.cs` -- testy `navigationStuck` zależne od 3 OK.
- `tools/check-smoke.ps1` -- `Test-LiveRun` (l. 251-371), problemy przebiegu.
- `web/page/drivers/netflix/focus-header.test.ts` -- wzór harnessu (`load`, `layout`, `stub`, fixture `browse.html`).
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- AD-7 tabela komunikatów (l. ~206-216) i punkt „Handler `action`” (l. 196); AD-13 „najwyżej 3 na wizytę” (l. 499).

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Contracts/PageMessages.cs`, `ContractJson.cs` -- `ActionResultType = "actionResult"`, enum `PageActionTarget` (`None, Ring, Card, Header, Field, ModalAction, ModalContent, Tile, ScreenAction, Player, Prompt, Overlay, Other`, camelCase, ścisły), rekord `PageActionResult(PageActionTarget Target)`, odczyt jak `backResult` (wymaga `id`), pole w `PageMessageResult`, eksport schematu -- AD-16.
- [x] `web/page/runtime/driver.ts`, `runtime.ts` -- `onAction` zwraca `PageActionResult['target']`; handler `action` odpowiada `reply('actionResult', { target })` po driverze; bez drivera i przy wyjątku bez odpowiedzi.
- [x] `web/page/drivers/netflix/driver.ts` -- każda gałąź `onAction` zwraca rodzaj (Design Notes); OK bez ringu na `browse` bez celu na ekranie w karuzelach, wynikach i propozycjach zwraca `none` bez `move`.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs`, `BrowserHost.PageMessages.cs` -- `id` akcji `{prefiks}-a{cmdId}`; `OnActionResult` loguje `pageActionResult {appId, cmdId, target}` (camelCase), odrzuca obce `id`.
- [x] `src/MediaStation.Core/Smoke/SmokeFlow.cs` -- `MaxOksPerScreen = 6`, komentarze.
- [x] `tools/check-smoke.ps1` -- przy `smokeReport.failure` `navigationStuck`/`navigationTimeout` problem z listą `target` z `pageActionResult` po ostatnim `pageScreen` (bez innych danych); nagłówek skryptu.
- [x] Testy: Vitest (nowy plik obok `focus-header.test.ts`): browse bez rzędów → OK → ring `null` i `none` (pada na obecnym kodzie: ring na `nav-home`); potem rzędy → OK `ring`, OK `card`; strzałka bez rzędów wchodzi w nagłówek; `target` każdej gałęzi (`header`, `field`, `modalAction`, `tile`, `player`); runtime: odpowiedź `actionResult` z `id` akcji, brak przy wyjątku i bez drivera. .NET: `PageProtocol.Parse` dla `actionResult` (ok, `id` null, zły `target`); host: wpis `pageActionResult` i odrzucenie obcego `id`; `SmokeFlow`: modal 7 s po OK na karcie → przebieg dochodzi do `watch` (pada przy 3), stuck po 6 OK.
- [x] `architecture-mediastation.md` -- AD-7: wiersz `actionResult` w tabeli i zdanie w „Handler `action`”; AD-13: „najwyżej 6”. Opis przyczyny i dowody w Implementation Notes tego planu.

**Acceptance Criteria:**
- Given zalogowany Netflix na bieżącej maszynie, when `tools/check-smoke.ps1 -Publish` biegnie dwa razy po kolei, then oba wywołania dają kod 0, a każdy `smokeReport` ma kroki do `back`, `maxHeight ≥ 1080`, key system i `profileGate`.
- Given przebieg smoke z wstrzymanymi przez boczny klient CDP odpowiedziami `/graphql` na 8 s (sonda diagnostyczna z Implementation Notes), when smoke biegnie, then przechodzi (przed zmianą: `navigationStuck`).
- Given przebieg smoke kończący się `navigationStuck`, when czytam jego log i wynik `check-smoke.ps1`, then widzę `lastScreen` i rodzaj celu każdego OK na tym ekranie, bez tytułów, adresów i danych konta.
- Given gałąź, when biegną `dotnet test` i w `web/` `npm run contracts`, `npm run typecheck`, `npm test`, then wszystko zielone, a nowe testy padają na kodzie z `baseline_revision`.
- Given kod po naprawie, when biegnie raz `tools/check-netflix-dpad.ps1`, then kod 0 albo 2 z samymi `noGate`/`promptGaps`/`loginGap`; w dowodzie zapisane, czy wrócił objaw DW-156 (krok 14 `[14] watch-keys-paused-left`), wykluczony jawnie tylko ten problem.

## Implementation Notes

**Maszyna:** ran on UM760 (`MEDIASTATION` / `F7BSI` / `EliteMini Series`), 2026-11-09, worktree `swift-cardinal`, gałąź `ticket/12.1-smoke-netflix-stoi-na-stronie-glownej-z`.

**Przyczyna (z diagnozy w Design Notes, potwierdzona sondą):** wyścig smoke z czasem odpowiedzi Netflixa, nie regresja kodu. Dwa tory: (1) OK bez ringu na `browse` przed narysowaniem kart wchodził w nagłówek (`nav-home`), a kolejne OK klikały „Home”; (2) modal przychodzi dopiero po odpowiedzi `/graphql`, więc przy 3 OK na wizytę ekranu czwarty tik dawał `navigationStuck`.

**Zmiany:**
- Kontrakt (AD-7, AD-16): `PageProtocol.ActionResultType = "actionResult"`, enum `PageActionTarget` (13 rodzajów, camelCase, ścisły odczyt), rekord `PageActionResult(Target)`, odczyt jak `backResult` (`id: null` → `id`, zły `target` → `payload`), pole `PageMessageResult.ActionResult`, schemat `page-action-result.schema.json` i typ TS.
- Host: `id` akcji `{prefiks}-a{cmdId}` (pytanie adopcji zostaje `{prefiks}-{seq}`); `OnActionResult` loguje `pageActionResult {appId, cmdId, target}` (info), bez Eventu; obcy prefiks / brak liczby po `-a` → `pageMessageRejected {reason: id}`.
- Runtime: `ServiceDriver.onAction` zwraca `PageActionResult['target']`; handler `action` po driverze odpowiada `reply('actionResult', { target })`; bez drivera i przy wyjątku bez odpowiedzi.
- Driver Netflixa: każda gałąź `onAction` zwraca rodzaj (Design Notes); ruch ringu daje `ring` tylko, gdy ring stanął na innym elemencie, inaczej `none`. Nowe: OK bez ringu na `browse`, gdy żadna karta rzędu, wyniku ani propozycja nie jest na ekranie (`contentInView`), zwraca `none` bez `move`. Strzałki bez zmian (wchodzą w nagłówek).
- `SmokeFlow.MaxOksPerScreen` 3 → 6 (6 OK = 18 s z 60 s `NavigateTimeout`; `ActionInterval` i `NavigateTimeout` bez zmian).
- `tools/check-smoke.ps1`: przy `failure` `navigationStuck`/`navigationTimeout` problem `<failure> on lastScreen '<x>': OK targets on that screen [..]` z `target` każdego `pageActionResult` po ostatnim `pageScreen` (`Get-LastScreenTargets`), też w `detail.okTargets`; nagłówek opisuje problem.
- Architektura: AD-7 (zdanie w „Handler `action`”, wiersz `action`/`actionResult` w tabeli komunikatów), AD-13 („najwyżej 6”).
- Testy dopasowane do nowego kontraktu: stuby `onAction` w testach runtime zwracają rodzaj; `runtime.test.ts` (trustedKey) oczekuje też `actionResult`; `BrowserHostTests.AdoptionProbe` sprawdza `-a21`; lista schematów w `CoreMessageContractTests`.

**Nowe testy:** `web/page/drivers/netflix/action-target.test.ts` (browse bez rzędów: OK → ring `null` + `none`; rzędy później: OK `ring`, OK `card`; strzałka bez rzędów → `nav-home`; `header`, `field`, `modalAction`, `tile`, `player`/`none` na `watch`; `id` odpowiedzi), `web/page/runtime/action-result.test.ts` (odpowiedź z `id` akcji, kolejność po `trustedKey`, brak przy wyjątku, bez drivera, przy złym payloadzie i duplikacie), `tests/MediaStation.Core.Tests/BrowserHostTests.ActionResult.cs` (`Parse` dla 13 rodzajów i złych kopert, schemat, `id` `-a{cmdId}`, wpis `pageActionResult`, odrzucenie obcych `id`, wpis bez treści strony), `SmokeFlowTests`: `Modal_7_s_after_the_ok_on_a_card_still_comes_within_the_screen_budget` i stuck po 6 OK (teoria ekranów i wariant bez bramki).

**Dowody (ran on UM760):**
- `dotnet test`: 2758/2758 zielone. `web`: `npm run contracts`, `npm run typecheck` (0 błędów), `npm test` 1757/1757 (47 plików).
- Testy padają na `baseline_revision`: z produkcją web z `e10706e` 20/20 nowych testów Vitest czerwonych (m.in. ring na `nav-home` zamiast `null`, brak `actionResult`); z `SmokeFlow.cs` z `e10706e` 6 testów `SmokeFlowTests` czerwonych (modal 7 s i stuck po 6 OK); testy hosta/`Parse` nie kompilują się na baseline (brak `PageActionResult`).
- Merge check 4: `check-checks-module.ps1` i `check-run-entries.ps1` w Windows PowerShell i `pwsh`: kod 0 (4×). `Get-LastScreenTargets` sprawdzony ad hoc w obu powłokach (wiele / zero / jeden cel / brak `pageScreen`).
- `tools/check-smoke.ps1 -Publish` dwa razy po kolei: oba `VERDICT PASS`, kod 0 (`smoke-evidence-20261109-131229`, `smoke-evidence-20261109-131339`); 4 przebiegi na żywo z krokami `window,hello,play,quality,pause,back,stop`, `maxHeight ≥ 1080`, `keySystem com.microsoft.playready.recommendation.3000`, `profileGate skipped` (Netflix pominął bramkę we wszystkich czterech; krok `profile` sprawdza odbiór epiki na UM760). Cele OK w każdym: `ring, card, modalAction, player`.
- Sonda `/graphql`+`pathEvaluator` wstrzymane 8 s (`hold-run.sh api8b api 8000`): `exit 0` (przed zmianą: `navigationStuck`, kod 8). Cele OK na `browse`: `ring, card, ring, card`, modal po 4. OK (~14,5 s po `browse`), potem `modalAction`, `player`.
- Sonda skryptów wstrzymanych 6 s (`hold-run.sh script6b script 6000`): `exit 0` (przed zmianą: ring na `nav-home`, `navigationStuck`). Cele OK: `none, none, ring, card`; obserwator nie widział ringu w nagłówku (ring tylko na `standard-card` i `play-button`).
- Wymuszony `navigationStuck` (sonda: `/graphql` wstrzymane 30 s, zwolnione po 25 s) przez `tools/check-smoke.ps1 -LiveRuns 1`: kod 1 zgodnie z oczekiwaniem, problem `navigationStuck on lastScreen 'browse': OK targets on that screen [ring,card,ring,card,ring,card]` — ostatni ekran i rodzaj celu każdego OK, bez tytułów, adresów i danych konta (AC 3).
- `tools/check-netflix-dpad.ps1` raz (`netflix-dpad-evidence-20261109-131755`): kod 2, podsumowanie `problems: []`, `excluded: []`, jedynie `noGate` (start bez bramki profilu). Objaw DW-156 nie wrócił: krok 14 `watch-keys-paused-left` bez problemu (pozycja 5,84 s → 0 s po strzałce w lewo na pauzie, `paused: true`), więc nic nie wykluczono. Krok 14 od `watch-keys-held` i krok 15 nie dotyczą (Netflix pokazał `player-skip-intro`; brak `-EpisodePrompts`), jak przewiduje skrypt.
- Pliki testów: nowe ≤ 260 linii; `runtime.test.ts` (1185) i `CoreMessageContractTests.cs` (1152) były ponad 1000 już na baseline — dopisano w nich tylko po jednym wierszu, a nowe testy poszły do nowych plików.
- Poprawki po przeglądzie (2026-11-09): `Get-LastScreenTargets` liczy wizytę od ostatniego `pageScreen` różnego od poprzedniego (powtórzony ten sam ekran nie tnie wizyty, jak w `SmokeFlow`), z samotestem w `tools/check-run-entries.ps1` (7 przypadków, kod 0 w `powershell` i `pwsh`); `ringResult` w gałęzi poza `watch` porównuje z ringiem sprzed `followTwin`/`recover`; nowe testy Vitest dla `modalContent`, `screenAction`, `prompt`, `overlay`, `none` na krawędzi rzędu i kart w DOM poza ekranem (szerokość 0, za prawą i za lewą krawędzią); AD-6 opisuje wartość `onAction`, AD-13 nowy problem `check-smoke.ps1`; komentarze, które ten wpis zmienił, są w całości po angielsku. Testy: `action-target.test.ts` 20/20, `page/drivers/netflix` + `page/runtime` 1620/1620, `tsc` 0 błędów, `SmokeFlowTests` + `BrowserHostTests` 888/888.

## Plan Change Log

## Review Triage Log

### 2026-11-09 — Review pass
- verdicts: 28 findings — high 0, medium 6, low 15, false 7, maybe-false 0
- findings:
  - `[medium]` `[patch]` (blind) `Get-LastScreenTargets` zaczyna wizytę od ostatniego `pageScreen`, a powtórzony identyczny `screen` (nowy dokument po kliku „Home”) ucina wcześniejsze OK tej wizyty, które `SmokeFlow` liczy — funkcja cofa się przez kolejne `pageScreen` o tym samym `name`+`root`; grupa z wierszem edge 2.
  - `[low]` `[reject]` (blind) Lista celów bez `cmdId` i liczby `pageActionDropped` — kolejność wpisów wystarcza do diagnozy, a dodanie liczników to nowa logika w kontroli.
  - `[low]` `[patch]` (blind) AD-6 nie mówi, że `onAction` zwraca rodzaj celu; AD-13 nie opisuje nowego problemu `check-smoke.ps1` — dopisane w obu AD.
  - `[low]` `[reject]` (blind) OK bez ringu na `browse` bez kart nic nie robi też dla użytkownika (`/latest`, `/games`, pusta Moja lista) — zachowanie jest w intent-contract planu; decyzja zapisana niżej jako (auto), strzałki dalej wchodzą w nagłówek.
  - `[low]` `[patch]` (blind) JSDoc `contentInView` mówił „fully on the screen”, a `isInView` sprawdza tylko poziom — opis poprawiony.
  - `[low]` `[patch]` (blind) Komentarze mieszały polski i angielski w jednym zdaniu (`BrowserHost.Transport.cs`, `SmokeFlow.cs`, `BrowserHostTests.AdoptionProbe.cs`) — przepisane w całości po angielsku, także `PageAction` i komentarz handlera `action`.
  - `[low]` `[patch]` (blind) Brak testów rodzajów `modalContent`, `screenAction`, `prompt`, `overlay` i `none` na krawędzi rzędu — dodane w `action-target.test.ts`.
  - `[false]` `[reject]` (blind) Budżet 60 s przy 6 OK na ekran — przejście z bramką i wolnym `/browse` mieści się w ~26 s (sonda 8 s: modal 14,5 s po `browse`), a utknięcie na trzecim ekranie daje `navigationTimeout`, które `check-smoke.ps1` opisuje tak samo jak `navigationStuck`.
  - `[low]` `[reject]` (blind) Dodatkowy wpis Info `pageActionResult` na każdy klawisz — ta sama skala co istniejący `pageActionDelivered`; zmiana poziomu ukryłaby diagnozę smoke.
  - `[low]` `[reject]` (blind) Żadna żywa kontrola nie wymaga `pageActionResult` do każdego `pageActionDelivered` — nowa asercja w kontrolach to dodatkowa logika; testy runtime i hosta pokrywają odpowiedź.
  - `[low]` `[reject]` (blind) Sonda wolnego Netflixa leży poza repo — skrypty i logi sondy skopiowane do `%LOCALAPPDATA%\MediaStation\logs\probe-12.1-20261109` (trwałe dowody jak `*-evidence-*`); narzędzie do repo to osobna decyzja (Open w handoffie).
  - `[medium]` `[patch]` (blind) Naprawa niesprawdzona przy 3840×2160, na którym objaw wystąpił — przebieg z emulacją viewportu 3840×2160@1 po naprawie: kod 0, cele `ring, card, modalAction, player`; grupa z wierszem intent 4.
  - `[false]` `[reject]` (blind) Usunięta asercja kolejności `id` sondy adopcji — akcje nie używają już `_messageSeq`, więc porównanie straciło sens; `id` sondy dalej z `Interlocked.Increment`, a `cmdId` akcji jest monotoniczne (`Orchestrator.NextCmdId() => ++_cmdId`).
  - `[low]` `[reject]` (blind) Nazwa `target` w logu przez `ConvertName` zamiast serializatora kontraktu — ten sam wzorzec co `errorCode` w `SmokeReport`; enum nie ma jawnych nazw, więc dziś nic się nie rozjeżdża.
  - `[false]` `[reject]` (edge) Wpisy po `smokeReport` (prepareClose przy `title`) psują listę — `Fail` wysyła `prepareClose` tylko na adresie `/watch` (`_onWatch`), a `smokeReport` idzie po stopie przeglądarki.
  - `[medium]` `[patch]` (edge) Powtórzony identyczny `pageScreen` ucina wizytę — ta sama poprawka co wiersz blind 1.
  - `[low]` `[reject]` (edge) `contentInView` w geometrii bieżącej, `enter` w spoczynkowej — rozjazd tylko przy trwającej animacji karuzeli bez ringu, czego przy pierwszym OK po starcie nie ma; poprawka dodałaby logikę rzędów do strażnika.
  - `[low]` `[patch]` (edge) `ringResult` porównywał z ringiem po `followTwin`/`recover` — `before` czytane przed nimi.
  - `[false]` `[reject]` (edge) Roszczenie AC3 o `title` i `prepareClose` — jak wiersz edge 1.
  - `[low]` `[patch]` (edge) Roszczenie Design Notes o `ring` przy przywróceniu — ta sama poprawka co wiersz edge 4.
  - `[medium]` `[patch]` (verification-gap) Brak testu kart w DOM, ale poza ekranem — dodany przypadek (szerokość 0, poza lewą i prawą krawędzią): OK daje `none`, po `layout()` `ring`.
  - `[medium]` `[patch]` (verification-gap) `Get-LastScreenTargets` bez samotestu — 7 przypadków w `tools/check-run-entries.ps1` (AST), zielone w PS 5.1 i pwsh.
  - `[false]` `[reject]` (intent) R1 zamiast AC4 — AC4 nie zastępuje AC2, a stary kod nie nazywał celu OK; sonda też odtwarza porażkę na starym kodzie, więc zmiana była potrzebna w każdym czytaniu.
  - `[low]` `[reject]` (intent) `ring` nie mówi, na jakim rodzaju elementu stanął ring (AC2a vs AC2b) — decyzja (auto) niżej: rodzaj celu to skutek OK; kliknięty element ma rodzaj, a ring bez kliku to `ring`; rozszerzenie kontraktu to osobna decyzja.
  - `[false]` `[reject]` (intent) Bramka `shown` niesprawdzona na żywo po zmianie — Netflix sam decyduje o bramce; ścieżkę `shown` pokrywają `SmokeFlowTests.ProfileGate`, a odbiór epiki powtarza S1.
  - `[medium]` `[patch]` (intent) Brak przebiegu przy 4K po zmianie — jak wiersz blind 12.
  - `[low]` `[reject]` (intent) Zmiana wykracza poza smoke (odpowiedź na każdy klawisz) — tak zaprojektowane w intent-contract; koszt jak wiersz blind 9.
  - `[false]` `[reject]` (intent) Hipoteza billboardu nietestowana — billboard nie jest celem `pageRows`, więc ring nie może na nim stanąć; przy kartach na ekranie OK idzie na kartę.

## Design Notes

**Diagnoza (2026-11-09, ran on UM760: MEDIASTATION / F7BSI / EliteMini Series).**
- Kod `src/` i `web/` na `e10706e` = odebrany `8a33bf6` (`git log 8a33bf6..e10706e -- web src` puste). Bisect po epice 7 niepotrzebny: nagłówek w `pageRows` jest od 7.10 (`5d50080`), budżet 3 OK od 7.22/7.23 (`6f13210`, `39a4bf7`), a 7.23 zaliczył przebieg bez bramki (`smoke-evidence-20261105-185028`). To nie regresja kodu, tylko wyścig z czasem odpowiedzi Netflixa, obecny od 7.23.
- Odbiór 11-08 (`%TEMP%/acc2/s1-keep.log` i `s1b.log` — **`s1b.log` istnieje**, 15 567 B, wbrew briefowi): we wszystkich czerwonych przebiegach `browse` 40 ms po `hello`, trzy OK dostarczone punktualnie (+3,0/+6,0/+9,0 s), brak `modal`. Ekran: Dell P2415Q 3840×2160 (plan odbioru); dziś 1920×1080.
- Dziś bez zmian: 3 wywołania `check-smoke.ps1` (`smoke-evidence-20261109-124447`, `-124632`, `-124716`) i 6 przebiegów bezpośrednich, w tym emulacja viewportu 1920@2×, 2560@1,5×, 3840@1× — wszystkie kod 0. OK1 przychodzi zwykle dopiero, gdy karty już są (wątek strony zajęty renderem).
- Odtworzenie bocznym klientem CDP (`Fetch`, tylko wstrzymanie i `continueRequest`): `/graphql`+`pathEvaluator` 8 s → `navigationStuck`, `window,hello,stop`, `lastScreen browse`, `profileGate skipped` (sygnatura z odbioru); skrypty 6 s → ring na `nav-home` (obserwator: `ring=[nav-home]`), OK klika „Home”, ta sama sygnatura. Narzędzia sondy: `%TEMP%/ms-12.1/` (observe*.mjs, hold-run.sh), poza repo.

**Rodzaje celu w `onAction`:** ring postawiony/przesunięty/przywrócony bez kliku → `ring`; nic → `none`; klik `CARD` (także wyniki) → `card`; klik elementu w `NAV` → `header`; fokus pola → `field`; klik `ACTIONS` w modalu → `modalAction`; inny klik w modalu (sezon, odcinek, menu) → `modalContent`; kafelek bramki → `tile`; główna akcja `limit`/`error`/logowania → `screenAction`; `play()` albo zaufany klawisz na `watch` → `player`; przycisk pominięcia → `prompt`; przycisk nakładki → `overlay`; reszta klików → `other`.

## Verification

**Commands:**
- `dotnet test` (korzeń) -- expected: 0 failed.
- `cd web && npm run contracts && npm run typecheck && npm test` -- expected: exit 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1`, `tools/check-run-entries.ps1`, oraz `pwsh -NoProfile -File` tych samych -- expected: exit 0 (merge check 4, zmiana `tools/*.ps1`).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-smoke.ps1 -Publish`, dwa razy po kolei -- expected: exit 0 oba.
- `%TEMP%/ms-12.1/hold-run.sh api8 api 8000` po publish -- expected: `exit 0` (przed: 8).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` raz -- expected: exit 0 albo 2 z `noGate`/`promptGaps`/`loginGap`; DW-156 zapisany.

## Auto Run Result

**Status:** built (2026-11-09, ran on UM760: MEDIASTATION / F7BSI / EliteMini Series).

**Zmiana.** Przyczyna `navigationStuck` z odbioru S1: nie regresja kodu (`src/` i `web/` na `e10706e` = `8a33bf6`; dziś 9/9 zielonych na starym kodzie), tylko wyścig smoke z czasem odpowiedzi Netflixa, obecny od 7.23. Odtworzony bocznym klientem CDP z sygnaturą z odbioru na dwa sposoby: wolne skrypty → OK bez ringu stawiał ring na `nav-home`, a następne OK klikały „Home”; wolne `/graphql` → modal przychodził po budżecie 3 OK. Naprawa: driver nie wchodzi OK-iem w nagłówek na `browse` bez kart na ekranie (`none`), `MaxOksPerScreen` 3 → 6, nowa odpowiedź `actionResult {target}` z rodzajem celu (13 rodzajów), log `pageActionResult`, a `check-smoke.ps1` przy `navigationStuck`/`navigationTimeout` wypisuje `lastScreen` i cele OK wizyty.

**Pliki:**
- `web/page/drivers/netflix/driver.ts` -- strażnik OK na `browse` bez kart, rodzaj celu z każdej gałęzi `onAction`.
- `web/page/runtime/driver.ts`, `runtime.ts` -- `onAction` zwraca rodzaj; odpowiedź `actionResult` z `id` akcji.
- `src/MediaStation.Core/Contracts/PageMessages.cs`, `ContractJson.cs` -- `PageActionTarget`, `PageActionResult`, parsowanie `actionResult`, schemat.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs`, `BrowserHost.PageMessages.cs` -- `id` akcji `{prefiks}-a{cmdId}`, wpis `pageActionResult`, odrzucenie obcych `id`.
- `src/MediaStation.Core/Smoke/SmokeFlow.cs` -- `MaxOksPerScreen = 6`.
- `tools/check-smoke.ps1` -- `Get-LastScreenTargets` i problem z celami OK; `tools/check-run-entries.ps1` -- samotest tej funkcji (AST).
- `architecture-mediastation.md` -- AD-6, AD-7 (`actionResult`), AD-13 (6 OK, problem `check-smoke`).
- Testy: `web/page/drivers/netflix/action-target.test.ts`, `web/page/runtime/action-result.test.ts`, `tests/MediaStation.Core.Tests/BrowserHostTests.ActionResult.cs` (nowe); dopasowane `SmokeFlowTests.Phases.cs`, `SmokeFlowTests.ProfileGate.cs`, `BrowserHostTests.AdoptionProbe.cs`, `CoreMessageContractTests.cs`, `runtime.test.ts`, `media.test.ts`, `playback.test.ts`, `screen.test.ts`.

**Przegląd (thorough: blind-hunter, edge-case-hunter, verification-gap, intent-alignment):** 28 uwag — 6 medium, 15 low, 7 false. Poprawione: 4 wpisy medium (lista celów przy powtórzonym ekranie, test kart poza ekranem, samotest `Get-LastScreenTargets`, przebieg przy 3840×2160 — weryfikacja emulacją, kod 0) i 6 low (AD-6/AD-13, JSDoc, komentarze w jednym języku, testy pozostałych rodzajów, `ringResult` po `followTwin`/`recover`). Odrzucone z powodami w Review Triage Log; nic nie odłożone.

**Decyzje (auto):**
- 2026-11-09 (auto): AC4 („bez zmiany”) nie wybrane — AC2 wymaga zmiany w każdym czytaniu, a sonda odtwarza porażkę na starym kodzie.
- 2026-11-09 (auto): `target` to skutek OK — kliknięty element ma rodzaj (`card`, `header`, …), ring postawiony bez kliku to `ring` (AC2 czytane jako „w co trafiły OK”).
- 2026-11-09 (auto): OK bez ringu na ekranie `browse` (także `/latest`, `/games`, pusta Moja lista) bez karty, wyniku ani propozycji na ekranie nic nie robi; strzałki dalej wchodzą w nagłówek.
- 2026-11-09 (auto): AD-6, AD-7 i AD-13 zaktualizowane w tej gałęzi (nowy komunikat `actionResult`, budżet 6 OK).

**Follow-up review:** `true` — w tym przejściu poprawiono 4 wpisy medium (≥ 2). Konkretne niesprawdzone ryzyko: poprawka `before` w `ringResult` (ring przesunięty przez `followTwin`/`recover` przed ruchem strzałki) nie ma testu, który odtwarza `followTwin` albo `recover` przed ruchem; dotyczy tylko wartości diagnostycznej `ring`/`none` przy strzałkach.

**Weryfikacja (końcowy kod, UM760):**
- `dotnet test`: 2758/2758; `web`: `npm run contracts`, `npm run typecheck` kod 0, `npm test` 1765/1765.
- `check-checks-module.ps1`, `check-run-entries.ps1`: kod 0 w PS 5.1 i pwsh.
- `tools/check-smoke.ps1 -Publish` dwa razy po kolei przed łatkami przeglądu: PASS, kod 0 (`smoke-evidence-20261109-131229`, `-131339`); po łatkach jeszcze raz: PASS, kod 0 (`smoke-evidence-20261109-133708`). Wszystkie przebiegi `profileGate: skipped` (Netflix pominął bramkę), kroki do `back`, `maxHeight 1080`, `keySystem com.microsoft.playready.recommendation.3000`.
- Sondy (narzędzia i logi: `%LOCALAPPDATA%\MediaStation\logs\probe-12.1-20261109`): `/graphql` 8 s → kod 0 (przed: 8); skrypty 6 s → kod 0 (przed: 8, ring na `nav-home`); wymuszony `navigationStuck` → problem `navigationStuck on lastScreen 'browse': OK targets on that screen [ring,card,ring,card,ring,card]`; emulacja 3840×2160 po naprawie → kod 0.
- `tools/check-netflix-dpad.ps1` raz (`netflix-dpad-evidence-20261109-131755`): kod 2, tylko `noGate`, `problems: []`. DW-156 (krok 14 `[14] watch-keys-paused-left`) nie wrócił, nic nie wykluczono.
- Środowisko: przed pierwszym przebiegiem zamknięty (CDP `Browser.close`) osierocony kiosk Edge profilu `netflix` (pid 9624, z 12:28, aplikacja zamknięta 12:31, odcinek wstrzymany), który trzymał profil i port 9224. `%TEMP%/acc2/s1b.log` istnieje (15 567 B), wbrew briefowi.

**Ryzyka rezydualne:** krok `profile` (`profileGate: shown`) nie przeszedł na żywo po zmianie, bo Netflix nie pokazał bramki — sprawdza go odbiór epiki na UM760 (S1). Kontrola pauzy (wpis 2) może mieć tę samą przyczynę na `/browse`; nie zmieniana tutaj.

## Independent review

**Sesja:** Review 12.1 (Nimbalyst), 2026-11-09, ran on UM760 (`MEDIASTATION` / `F7BSI` / `EliteMini Series`), worktree `swift-cardinal`, gałąź `ticket/12.1-smoke-netflix-stoi-na-stronie-glownej-z`, diff `e10706e..68d5ede`. `bmad-review`, pełny przegląd: adversarial, edge-case-hunter (claims: ten plan i opisy commitów), verification-gap; sekcje przeglądu budowy nie były dowodem.

**Uwagi:** 24 (verification-gap 3, edge-case-hunter 8, w tym 3 roszczenia, adversarial 13). Po złączeniu duplikatów: 6 patch, 4 defer, 8 reject.

**Patch:**
- (VG1, adv 1) Poprawka `before` w `ringResult` bez testu: dodane `an arrow that stops at the row edge after the ring followed the twin is still ring` (`focus-progress-row.test.ts`, `followTwin`) i `an arrow that stops at the row edge after recover is still ring` (`action-target.test.ts`, `recover` po przerysowaniu rzędu); istniejący test strzałki po `followTwin` sprawdza teraz wynik `ring`. Mutacja (`before` z powrotem pod `recover`): oba nowe testy czerwone.
- (VG2) OK, które tylko przywraca ring po przerysowaniu: test `an OK that only restores the ring is ring, without a click`.
- (VG3) Strażnik OK tylko na `browse`: test `/search without results or suggestions: OK without a ring still enters the header`.
- (edge 1, edge 8) `Get-LastScreenTargets` czytał `pageScreen` zalogowany po porażce (np. późny modal w czasie stopu; `SmokeFlow` po `Fail` nie czyta już ekranów, więc `lastScreen` raportu zostaje `browse`), co dawało pustą albo cudzą listę celów. Naprawa: parametr `-LastScreen` (z `smokeReport.lastScreen`) pomija końcowe `pageScreen` o innej nazwie; nagłówek `check-smoke.ps1`, `check-run-entries.ps1` i AD-13 opisują regułę.
- (edge 2, edge 7) Samotest `targets-other-root-cuts-visit` (i `targets-screen-last`) przekazywał `(S 'browse', $false)`, czyli tablicę jako nazwę, więc `root` nigdy nie był sprawdzany: poprawione na `(S 'browse' $false)`; dodane 3 przypadki `-LastScreen` (ekran po porażce pominięty, `lastScreen` jako ostatni ekran, nieznany `lastScreen` zostawia ostatnią wizytę).
- (edge 3, edge 6, adv 10b) Na `watch` strzałka bez kanału odtwarzacza (`up`/`down`), która postawiła ring na przycisku pominięcia przed tikiem, dawała `none`: teraz `ringResult` względem ringu sprzed `syncPrompt`. Test `ring: an arrow on the player that rings a skip button the tick has not reached yet`; mutacja (`none`) czerwona.

**Defer (nowe wpisy w `deferred-work.md`):**
- DW-161 (edge 4, adv 2): OK bez ringu na `browse` bez kart (także zmierzone `/latest` bez rzędów, pusta Moja lista, `/games`) nic nie robi; decyzja (auto) budowy zostaje, do potwierdzenia albo uchylenia w odbiorze na UM760.
- DW-162 (adv 3): przy wolnym modalu OK na zmianę przywracają ring i klikają tę samą kartę (do 3 klików przy budżecie 6); zachowanie sprzed 12.1, sonda 8 s przeszła.
- DW-163 (adv 5): cele OK także przy `unexpectedScreen` i `errorScreen`.
- DW-164 (adv 12): sonda wolnego Netflixa poza repo.

**Reject:**
- (adv 4) 6 OK × 3 ekrany > 60 s, więc utknięcie na trzecim ekranie bywa `navigationTimeout`: `check-smoke.ps1` wypisuje cele OK przy obu powodach, a `NavigateTimeout` jest w „Never” intent-contract.
- (edge 5, adv 6) Stara odpowiedź `actionResult` z obcym prefiksem po restarcie daje Warn: odpowiedź idzie synchronicznie w tym samym `evaluate`, które dostarczyło akcję, a kolejka trzyma ją tylko bez bindingu; wtedy trafia do tego samego hosta (ten sam prefiks). Obcy prefiks wymaga utraty bindingu i śmierci hosta między dostarczeniem a odpowiedzią; ten sam przypadek mają już `backResult` i `pauseResult`.
- (adv 7) Inne żywe kontrole nie biegły na gałęzi: kontrole liczą wpisy po nazwie (`pageActionDelivered`, `pageMessageRejected`), nie wszystkie wpisy; `check-browserhost-action.ps1` biegnie na usłudze bez drivera (bez odpowiedzi); `check-netflix-dpad.ps1` (wszystkie gałęzie klawiszy) dał w budowie `problems: []`, a 4 przebiegi smoke poniżej mają `pageMessageRejected` 0 i 0 wpisów warn/error.
- (adv 8) Runtime nie sprawdza wartości `onAction`: driver jest w tym samym pakiecie TS, typ zwracany wymusza `tsc`, a `satisfies PageActionResult` w runtime.
- (adv 9) Odpowiedzi wypychają z kolejki 256 kopert: jedna odpowiedź na dostarczoną akcję, a kolejka rośnie tylko bez bindingu (jak wyżej).
- (adv 10a) `field` na polu, które już ma fokus DOM: rodzaj nazywa cel OK, jak `card` przy kliku; Netflix sam daje polu fokus po kliku ikony (pomiar), więc `none` ukryłoby pole w diagnozie.
- (adv 11) `ring` bez miejsca ringu: decyzja (auto) budowy („`target` to skutek OK”); rozszerzenie listy zmienia kontrakt AD-7 poza ten wpis.
- (adv 13) Czytnik przyjmuje dodatkowe pola payloadu mimo `additionalProperties: false` w schemacie: ta sama polityka `ContractJson.ReadOptions` dla każdej koperty strony (AD-16); host loguje tylko `target`, co przypina test z `tajny tytuł`.

**Weryfikacja po poprawkach (ran on UM760):**
- `dotnet test`: 2758/2758 zielone (54,8 s).
- `web/`: lockfile bez zmian względem `e10706e` (bez `npm ci`); `npm run contracts`, `npm run typecheck` kod 0, `npm test` 1770/1770 (47 plików).
- Merge check 4: `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1` w Windows PowerShell 5.1 i pwsh 7: kod 0 (4×), 10/10 przypadków `targets-*` w obu powłokach. Merge check 3 nie dotyczy (pliki kontroli D-pada bez zmian).
- `tools/check-smoke.ps1 -Publish` dwa razy po kolei po poprawkach: oba `VERDICT PASS`, kod 0 (`smoke-evidence-20261109-135542`, `smoke-evidence-20261109-135643`); 4 przebiegi na żywo z krokami `window,hello,play,quality,pause,back,stop`, `maxHeight 1080`, `keySystem com.microsoft.playready.recommendation.3000`, `profileGate skipped` (Netflix pominął bramkę; krok `profile` sprawdza odbiór na UM760), cele OK `ring,card,modalAction,player`, `pageMessageRejected` 0, wpisów warn/error 0.
