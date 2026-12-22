---
title: 'Klient account-read: lista dozwolonych poleceń CDP (DW-469, AD-19)'
type: feature
ticket: '2'
created: '2026-12-22'
status: built
baseline_revision: 7728ebbda275bc14c65302e1ef68c9ea0c8d71e8
route: full
route_source: pinned
risk: high
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Traces:** R6

**Problem:** Tryb `account-read` klienta CDP (`tools/cdp.mjs`, `#check`) to dziś lista zakazów: blokuje tylko `Input.*`, `Page.disable`, `Target.createTarget` i `Page.navigate` spoza listy adresów. `Runtime.evaluate`, `Runtime.callFunctionOn`, `Page.reload`, `Page.navigateToHistoryEntry` i każda nowa metoda CDP przechodzą, a `fetch()` z `Runtime.evaluate` nie nawiguje, więc strażnik nawigacji go nie widzi (DW-469). Sonda dryfu dotyka prawdziwego konta, więc to musi się zmienić przed pierwszym użyciem trybu (AD-19, W4).

**Approach:** `account-read` dostaje zamkniętą listę dozwolonych poleceń: stałą w `cdp.mjs` z seedem AD-19. Polecenie spoza listy rzuca błąd w `send` przed wysłaniem ramki, z `sessionId` i bez. Brama `Page.enable`, reguła adresów `Page.navigate` i strażnik nawigacji po fakcie zostają.

## Boundaries & Constraints

**Always:**
- Lista to dokładnie seed AD-19: `Page.enable`, `Page.navigate`, `Page.captureScreenshot`, `DOM.getDocument`, `DOM.getOuterHTML`, `DOMSnapshot.captureSnapshot`, `Browser.getVersion`, `Browser.close`. Lista jest stała i zamrożona (`Object.freeze`); żadna opcja `Cdp.open`, `new Cdp` ani `openServiceProfile` jej nie zmienia ani nie poszerza.
- Odrzucone polecenie rzuca w `send` (przez `#check`) przed sprawdzeniem stanu gniazda, więc serwer nie widzi jego ramki.
- `Runtime.enable` dalej daje błąd AD-1 we wszystkich trybach.
- Brama zostaje: przed odpowiedzią na własny `Page.enable` (bez `sessionId`) klient nie wysyła nic innego.
- `Page.navigate` dalej idzie tylko bez `sessionId` i tylko na adres, który przyjmuje `accountReadAllows`.
- Strażnik (`#installGuard`, `#violate`) zostaje bez zmiany; `#violate` dalej wysyła `Browser.close` z pominięciem `#check`.
- Tryby `fixture` i `account-manual` nie zmieniają się; ich testy zostają bez zmiany.
- Zmiana API `cdp.mjs` zmienia `cdp.d.mts` w tym samym commicie (AD-19, W1 k).

**Never:**
- Nie dodawać listy poleceń jako opcji wywołania i nie dodawać polecenia spoza seedu (to zmiana AD-19: idzie pod `Open` w handoffie, do Winstona).
- Nie zmieniać reguł `fixture`, `account-manual`, `accountReadAllows`, `selectPageTarget` ani `openServiceProfile` (poza tym, że jego klient `account-read` dostaje nową regułę automatycznie).
- Nie pisać kodu przechwytywania ekranów (wpis 7.5), reguły celu strony w sondach (7.3), ścieżki strony urządzeń w `allowedPaths` (7.9) ani przenosić sond `netflix-*` na pomocnika.
- Nie zmieniać pliku architektury (aktualizacja zdania „Dziś (ticket 4.12) tryb to jeszcze lista zakazów” w AD-19 należy do Winstona przez Initiative Leada: `Open` w handoffie).
- Nie uruchamiać Edge z oknem, trybu `account-read` na prawdziwym Edge ani niczego na koncie Netflix.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| R6-a | Każde polecenie listy po bramie | klient `account-read` na fałszywym serwerze, po odpowiedzi na `Page.enable`; po kolei `Page.navigate` (`https://www.netflix.com/browse`), `Page.captureScreenshot`, `DOM.getDocument`, `DOM.getOuterHTML`, `DOMSnapshot.captureSnapshot`, `Browser.getVersion`, `Browser.close` | każde polecenie dochodzi do serwera i dostaje odpowiedź; `server.methods()` to `Page.enable` i te siedem w tej kolejności | brak błędu |
| R6-b | Polecenie spoza listy po bramie | `Runtime.evaluate`, `Runtime.callFunctionOn`, `Page.reload`, `Page.navigateToHistoryEntry`, `Fetch.enable`, `Input.dispatchMouseEvent`, `Target.setAutoAttach`, a także `Network.enable`, `DOM.querySelector`, `Page.getFrameTree`, `Fetch.disable`, `Target.attachToTarget` i nieznana metoda (`Foo.bar`); bez `sessionId` i z `sessionId: 'S1'` | `send` rzuca synchronicznie błąd `AD-19: account-read ...`; po `server.flush` liczba ramek na serwerze się nie zmienia; `violation` zostaje `null` | błąd przed wysłaniem |
| R6-c | Polecenie listy przed bramą | `DOM.getDocument`, `Page.captureScreenshot`, `Browser.getVersion`, `Page.navigate` (adres z listy) przed odpowiedzią na `Page.enable` | błąd `AD-19: account-read sends nothing before its Page.enable`; brak ramki | błąd przed wysłaniem |
| R6-d | Polecenie spoza listy przed bramą | `Runtime.evaluate` przed `Page.enable` | błąd `AD-19: account-read sends only the commands of its list (Runtime.evaluate)` (lista idzie przed bramą); brak ramki | błąd przed wysłaniem |
| R6-e | `Page.navigate` poza `allowedPaths` | po bramie `https://www.netflix.com/watch/1`, `https://evil.test/browse`, `nie-url`, brak `url`; i adres z listy z `sessionId` | błąd jak dziś (`navigates only to its allowed paths`, `child target`); brak ramki | błąd przed wysłaniem |
| R6-f | Lista jest stała | `ACCOUNT_READ_COMMANDS` z modułu | równa się seedowi (8 nazw w kolejności AD-19); `Object.isFrozen` daje `true`; próba `push` rzuca | — |
| R6-g | Strona sama nawiguje poza listę (druga linia) | po poleceniu z listy (np. `DOM.getDocument`) serwer wysyła `Page.frameNavigated` / `Page.navigatedWithinDocument` głównej ramki na adres spoza listy | `violation` ustawione, `Browser.close` dochodzi do serwera, gniazdo się zamyka, kolejny `send` rzuca komunikat naruszenia | jak dziś |
| R6-h | Wywołanie w locie przy naruszeniu | wstrzymane `DOM.getOuterHTML`, potem nawigacja poza listę | wywołanie odrzucone z komunikatem naruszenia | jak dziś |

</intent-contract>

## Code Map

- `tools/cdp.mjs` -- jedyny klient CDP narzędzi (AD-19). `#check` (l. 255-283): gałąź `account-read` l. 262-272 to lista zakazów do zamiany. Kolejność sprawdzeń dziś: `violation` (l. 256) → `Runtime.enable` (l. 257) → reguła trybu. `#violate` (l. 229-252) wysyła `Browser.close` przez `this.ws.send` z pominięciem `#check`: zostaje. `evaluate()` (l. 331-335) woła `Runtime.evaluate`: w `account-read` będzie teraz rzucać (to zamierzone). Komentarz nagłówka l. 21-37 opisuje tryb; zdanie l. 36 „The command filter is a deny-list ...” trzeba zmienić. `CDP_MODES` (l. 49) to wzór eksportu zamrożonej listy.
- `tools/cdp.d.mts` -- typy modułu dla `web/` (`web/tsconfig.edge.json`, `npm run typecheck`); dodać deklarację nowej stałej obok `CDP_MODES` (l. 6).
- `tools/cdp.test.mjs` -- testy L4 (`node --test`, krok `selftests` bramki). Stała `READ` (l. 19), `fakeSocket` (l. 25), `startServer` z `methods()`, `flush`, `onCommand`, `hold`, `emit` (l. 228-330), `openRead` (l. 611), `stubRead` (l. 775), `frameNavigated`, `MAIN` (l. 785-786). Testy `account-read`, które dziś używają `Runtime.evaluate` jako wyzwalacza albo wywołania w locie i po zmianie padną: l. 683-708 (przed bramą: `Runtime.evaluate`, `Network.enable`, `Page.getFrameTree` z regexem bramy), l. 837-849, l. 913-927, l. 929-939, l. 957-969. Testy `fixture` (l. 132-182, 405-540) i `account-manual` (l. 42-56, 388-403) zostają bez zmiany. Test l. 735-754 (komunikaty `Input`, `Page.disable`, `Target.createTarget`) zostaje zielony, gdy te komunikaty zostają.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- wpis `### DW-469` (l. 5029-5037), `status: open`; zamknąć z wynikiem.
- Odbiorcy trybu: tylko `cdp.test.mjs` (grep `account-read` w `tools/` i `web/`: brak innych). Harness L3 (`web/page/edge/harness.ts`) używa `fixture`, sondy `netflix-*` używają `account-manual`. Recheck epiki 5: ostatnie zmiany `cdp.mjs`/`cdp.test.mjs` na `master` to tickety 4.12 i 4.21 (`b7245c1b`); żaden ticket 5.x ich nie zmienił.

## Tasks & Acceptance

**Execution:**
- [x] `tools/cdp.mjs` -- dodać `export const ACCOUNT_READ_COMMANDS = Object.freeze([...])` z ośmioma nazwami seedu (kolejność AD-19), z komentarzem: lista zamknięta, zmiana to zmiana AD-19. W gałęzi `account-read` metody `#check`: po sprawdzeniach `Input.*`, `Page.disable` i `Target.createTarget` (komunikaty bez zmiany) dodać odrzucenie każdej metody spoza `ACCOUNT_READ_COMMANDS`, błąd `AD-19: account-read sends only the commands of its list (<method>)`, przed regułą bramy. Reszta gałęzi (brama, `Page.navigate`) bez zmiany. Zmienić komentarz nagłówka (lista dozwolonych zamiast „deny-list”; `evaluate()` nie działa w `account-read`) -- AD-19 W4, DW-469.
- [x] `tools/cdp.d.mts` -- dodać `export const ACCOUNT_READ_COMMANDS: readonly string[];` z krótkim opisem -- API `.mjs` i `.d.mts` w jednym commicie.
- [x] `tools/cdp.test.mjs` -- (a) nowy test tabeli R6-a i R6-b na fałszywym serwerze (`Cdp.open`, `openRead`): każde polecenie listy przechodzi; każde polecenie z listy R6-b, bez i z `sessionId`, rzuca `/AD-19: account-read/` i po `server.flush` `server.methods()` się nie zmienia; (b) test R6-f (`ACCOUNT_READ_COMMANDS` równa seedowi, zamrożona); (c) test na stubie R6-c i R6-d (przed bramą); (d) zmienić test l. 683-708 tak, by sprawdzał bramę na poleceniach listy (`Page.navigate`, `DOM.getDocument`, `Page.captureScreenshot`, `Browser.getVersion`), a `Runtime.evaluate` przed bramą sprawdzał regexem `/AD-19: account-read/`; (e) w testach l. 837-849, 913-939 i 957-969 zamienić wyzwalacz i wywołanie w locie `Runtime.evaluate` na polecenia listy (`DOM.getDocument`, `DOM.getOuterHTML`) i zmienić tytuły (nawigację robi sama strona, nie `Runtime.evaluate`), z zachowaniem tych samych asercji naruszenia (R6-g, R6-h). Testów `fixture` i `account-manual` nie zmieniać -- verify (1), (3).
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- w `DW-469` zmienić `status: open` na `status: done 2026-12-22` i dodać linię `Update 2026-12-22 (auto), ticket 7.2 (epic-nocna-sonda-dryfu), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): ...` z wynikiem: lista `ACCOUNT_READ_COMMANDS` w `tools/cdp.mjs`, test L4, SHA commitu -- verify (4).
- [x] Przypadek ujemny (verify (2)): po commicie kodu tymczasowo usunąć z `#check` linię odrzucenia spoza listy, uruchomić `node --test tools/cdp.test.mjs`, zapisać, że test tabeli R6-b pada na wierszu `Runtime.evaluate`, potem `git checkout -- tools/cdp.mjs` i sprawdzić `git status` (czysto). Wynik zapisać w `## Implementation Notes`.

**Acceptance Criteria:**
- R6: WHEN klient `account-read` ma otwartą bramę i wywołuje jedno z ośmiu poleceń listy (przy `Page.navigate` z adresem z `allowedPaths`), the system shall wysłać ramkę i zwrócić odpowiedź serwera.
- R6: WHEN klient `account-read` wywołuje polecenie spoza listy, z `sessionId` albo bez, the system shall rzucić błąd `AD-19` przed wysłaniem ramki.
- R6: WHEN polecenie spoza listy zostaje odrzucone, the system shall zostawić liczbę ramek na fałszywym serwerze bez zmiany.
- R6: WHEN linia odrzucenia spoza listy zostaje usunięta z `#check`, the system shall dać czerwony test `Runtime.evaluate` w `tools/cdp.test.mjs`.
- R6: WHEN kod wywołujący tworzy klienta `account-read` z dowolnymi opcjami, the system shall stosować tę samą listę ośmiu poleceń.
- R6: WHEN `node --test tools/cdp.test.mjs` biegnie po zmianie, the system shall dać zielone wszystkie dotychczasowe testy `fixture` i `account-manual` bez zmiany ich kodu.
- R6: WHEN wpis 7.2 jest zbudowany, the system shall mieć `DW-469` w `deferred-work.md` ze statusem `done 2026-12-22` i linią wyniku.
- R6: WHEN bramka biegnie na gałęzi, the system shall dać `GATE PASS` i linię `MAP ... gap=<n>` bez wzrostu `gap` względem `master`.

## Implementation Notes

Etap dev (`bmad-build-auto`, trasa `full`), ran on ALDER (B760 Pro RS/D4), 2026-12-22. Baza `7728ebbda275bc14c65302e1ef68c9ea0c8d71e8`.

- `tools/cdp.mjs`: stała `ACCOUNT_READ_COMMANDS` (`Object.freeze`, 8 nazw seedu AD-19 w kolejności AD-19); w `#check` gałąź `account-read` odrzuca metodę spoza listy błędem `AD-19: account-read sends only the commands of its list (<method>)`, po komunikatach `Input.*` / `Page.disable` / `Target.createTarget`, przed bramą. Komentarz nagłówka: lista dozwolonych zamiast „deny-list”, `evaluate()` odrzuca w `account-read`.
- `tools/cdp.d.mts`: deklaracja `ACCOUNT_READ_COMMANDS` w tym samym commicie co kod (`5c4d7973f3cb499fc8d31b3adb87e1e6d08bc495`).
- `tools/cdp.test.mjs`: nowe testy R6-f, R6-d (stub), R6-a i R6-b (fałszywy serwer); test bramy na stubie podzielony (polecenia listy dostają komunikat bramy, spoza listy komunikat listy); testy naruszenia i wywołania w locie używają `DOM.getDocument` / `DOM.getOuterHTML` zamiast `Runtime.evaluate`. Testy `fixture` i `account-manual` bez zmiany.
- `deferred-work.md`: `DW-469` zamknięte (`status: done 2026-12-22`, linia wyniku). Żaden nowy wpis `DW-NEW-7.2-<k>` (nic do odroczenia).
- Przypadek ujemny (task 5): po commicie kodu usunięto z `#check` linię `ACCOUNT_READ_COMMANDS.includes(method)` i uruchomiono `node --test tools/cdp.test.mjs` (`%TEMP%\mediastation-briefs\7.2-dev-negative.log`): kod wyjścia 1, `pass 73 / fail 4`; czerwone: test bramy na stubie (wiersz `Runtime.evaluate` dostał komunikat bramy zamiast komunikatu listy), R6-f, R6-d, R6-b (wiersz `Runtime.evaluate`). Potem `git checkout -- tools/cdp.mjs`; `git status` bez zmian kodu.
- Logi testów: `%TEMP%\mediastation-briefs\7.2-dev-test-1.log` (przed review: 77 pass, 0 fail), `7.2-dev-test-2.log` (po patchach review: 77 pass, 0 fail). Żaden test czerwony poza przypadkiem ujemnym. `dotnet test` i `npm test` biegną w bramce.
- Decyzje `(auto)` planu bez zmian. Nie dodano żadnego polecenia spoza seedu. Do handoffu `Open` (dla Winstona przez Initiative Leada): zdanie „Dziś (ticket 4.12) tryb to jeszcze lista zakazów” w AD-19 jest nieaktualne.

## Plan Change Log

## Review Triage Log

### 2026-12-22 — Review pass
- verdicts: 20 findings — high 0, medium 0, low 11, false 9, maybe-false 0
- lenses: blind-hunter (8 punktów, 10 podpunktów), edge-case-hunter (5), verification-gap (0), intent-alignment (opis czytań i rozbieżności, 4 rozbieżności z pytaniem o skutek)
- findings:
  - `[false]` `[reject]` blind: `#violate` omija listę i nie ma testu, że `Browser.close` dalej wychodzi — testy naruszenia (`Cdp.open, account-read: ...` z `Browser.close` w `server.methods()`) to sprawdzają; `Browser.close` jest też w liście.
  - `[low]` `[reject]` blind: polecenia odczytu listy z `sessionId` przechodzą — plan (Design Notes, decyzja `(auto)`) mówi, że lista działa dla każdej sesji, a `account-read` nie ma dzieci (`Target.setAutoAttach` i `attachToTarget` są poza listą); poprawka dodałaby gałąź.
  - `[low]` `[reject]` blind: test „żadna opcja nie poszerza listy” zgaduje nazwy kluczy — niezmiennik jest strukturalny (konstruktor czyta tylko `origin` i `allowedPaths`, lista to stała modułu); poprawka dodałaby złożoność.
  - `[false]` `[reject]` blind: stare odrzucenia `Input.*`, `Page.disable`, `Target.createTarget` są nakładające — plan każe zostawić ich komunikaty (test l. 735 zostaje zielony).
  - `[low]` `[reject]` blind: `method` nie-tekstowy daje `TypeError` — to samo robił `method.startsWith` przed zmianą (przed tym ticketem), nic nowego.
  - `[false]` `[reject]` blind: test przed bramą obejmuje 4 z 7 poleceń — brama jest jedną gałęzią dla wszystkich poleceń listy; R6-c w planie wymienia dokładnie te cztery.
  - `[low]` `[patch]` blind: komentarz „`evaluate()` throws” — `evaluate` jest `async`, więc odrzuca (rejects) — poprawione w nagłówku `cdp.mjs`.
  - `[false]` `[reject]` blind: wywołujący nie sprawdzeni — grep po `tools/` i `web/` (plan, Code Map) i lens intent-alignment: `account-read` występuje tylko w `cdp.mjs`, `cdp.test.mjs`, `cdp.d.mts`, `service-profile.mjs`.
  - `[low]` `[reject]` blind: typ `readonly string[]` jest luźny — plan wymaga tej deklaracji; krotka to zmiana publicznego typu bez wady.
  - `[low]` `[reject]` blind: wpis DW — SHA z worktree może się zmienić przy merge, kolejność Update — plan każe podać SHA; Epic Lead scala bez squasha; wpis zachowuje kolejność dawniejszych Update.
  - `[false]` `[reject]` edge: `Browser.close` przed bramą nie wychodzi — AD-19: przed odpowiedzią na `Page.enable` klient nie wysyła nic innego (plan, Always).
  - `[low]` `[reject]` edge: `Page.enable` z `sessionId` lub powtórzony przechodzi — bez zmiany od ticketu 4.12 (test l. 693 to pinuje); nie wywołane tym ticketem.
  - `[low]` `[reject]` edge: `Page.navigate` z dodatkowymi parametrami (`frameId`) — bez zmiany od ticketu 4.12; adres nadal sprawdza `accountReadAllows`.
  - `[low]` `[reject]` edge: brak testu poleceń listy z `sessionId` — zachowanie pinuje decyzja planu; test nie wykrywa wady kodu.
  - `[low]` `[patch]` edge: nazwy testów w wpisie DW-469 — prawda: przy usuniętej linii czerwone są R6-b, R6-d, R6-f i test bramy na stubie, nie R6-a — poprawiony tekst wpisu.
  - `[false]` `[reject]` intent-alignment: lista przed bramą zmienia pierwszeństwo komunikatów — to decyzja planu (Design Notes), oba porządki odrzucają przed gniazdem.
  - `[false]` `[reject]` intent-alignment: przepisane testy `account-read` bez `Runtime.evaluate` — planowane (task 3 d, e); asercje naruszenia zostały te same.
  - `[low]` `[patch]` intent-alignment: regex R6-b `/AD-19: account-read/` pasuje do każdego komunikatu — przypięte: `Input.*` ma swój komunikat, reszta komunikat listy.
  - `[false]` `[reject]` intent-alignment: brak nowego testu `Page.navigate` poza `allowedPaths` — testy l. 756-772 (stub) i l. 893-911 (serwer) to dalej pokrywają i biegną zielone.
  - `[false]` `[reject]` intent-alignment: zmiana listy poza seedem to zmiana AD-19 — to pozycja `Open` handoffu, bez kodu.
- patches applied: 3 (komentarz `evaluate()` w `tools/cdp.mjs`, regex R6-b w `tools/cdp.test.mjs`, tekst wpisu DW-469). Po patchach `node --test tools/cdp.test.mjs`: 77 pass, 0 fail (`%TEMP%\mediastation-briefs\7.2-dev-test-2.log`). Bramka, która biegła na kodzie przed patchami, została zatrzymana; biegnie jeszcze raz na kodzie po patchach.

## Design Notes

- **Kolejność sprawdzeń w `account-read`:** `violation` → `Runtime.enable` (AD-1) → `Input.*` / `Page.disable` / `Target.createTarget` (stare komunikaty, test l. 735 zostaje) → lista → brama → `Page.navigate`. Lista idzie przed bramą: polecenie spoza listy dostaje prawdziwy powód także przed bramą, a brama sprawdza już tylko polecenia listy.

  ```js
  if (!ACCOUNT_READ_COMMANDS.includes(method)) throw new Error(`AD-19: account-read sends only the commands of its list (${method})`);
  if (method === 'Page.enable') return sessionId === undefined && this.gate === 'closed';
  ```
- **`sessionId`:** lista działa dla każdej sesji. Polecenie listy z `sessionId` idzie jak dziś (poza `Page.navigate`, które zostaje tylko dla strony). W praktyce `account-read` nie ma dzieci: `Target.setAutoAttach` i `Target.attachToTarget` są poza listą.
- **Eksport stałej:** `ACCOUNT_READ_COMMANDS` jest eksportowana i zamrożona jak `CDP_MODES`, żeby test porównał ją z seedem AD-19. Test równości to strażnik: dodanie polecenia bez zmiany AD-19 czerwieni L4.
- **`Browser.close` z listy:** wywołanie przez `send` po bramie idzie normalnie. Ścieżka `#violate` dalej omija `#check`, bo po naruszeniu `#check` odrzuca wszystko.
- **`evaluate()`:** zostaje w klasie (używają go `account-manual` i harness `fixture`); w `account-read` rzuca błąd listy. Nie dodawać osobnej gałęzi.

## Verification

Maszyna: ALDER (`B760 Pro RS/D4`, `ALDER`), sprawdzona w tej sesji. Pełny wynik każdego biegu testów idzie do pliku logu, który podaje brief etapu dev (wzór `%TEMP%\mediastation-briefs\7.2-<etap>-test-<k>.log`); ścieżkę i każdy czerwony test zapisać w `## Implementation Notes`.

**Commands:**
- `node --test tools/cdp.test.mjs` -- expected: wszystkie testy zielone, `skip 0`; nowe testy R6-a … R6-f widoczne w wyniku.
- Przypadek ujemny (task 5): `node --test tools/cdp.test.mjs` z usuniętą linią listy -- expected: czerwony test tabeli R6-b na `Runtime.evaluate`; po `git checkout -- tools/cdp.mjs` `git status` czysty.
- `npm run contracts` i `npm run typecheck` w `web/` -- expected: kod wyjścia 0 (`cdp.d.mts` czytają `web/tsconfig.edge.json`).
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 7.2` (z katalogu głównego worktree) w tle, limit czasu ≥ 45 min -- expected: ostatnia linia `GATE PASS`; `MAP ... gap=<n>` bez wzrostu `gap`; krok `selftests` wykrywa `tools/cdp.test.mjs`. Bramka uruchamia `dotnet test --filter "Category!=Desktop"` i L3 (`npm run test:edge`, headless Edge na fixture'ach, tryb `fixture`).

**Record of the dev run (ALDER, 2026-12-22; commit = HEAD at the run):**
- `node --test tools/cdp.test.mjs` -- kod wyjścia 0, `pass 77 / fail 0 / skipped 0`, commit `5c4d7973f3cb499fc8d31b3adb87e1e6d08bc495` (log `7.2-dev-test-1.log`); po patchach review kod wyjścia 0, `pass 77 / fail 0`, commit `21f8a0599025e680cc5535c5e285d99b28cb4564` (log `7.2-dev-test-2.log`).
- Przypadek ujemny -- kod wyjścia 1, `pass 73 / fail 4` (R6-b, R6-d, R6-f, test bramy na stubie), po nim `git checkout -- tools/cdp.mjs`, kod czysty (log `7.2-dev-negative.log`).
- `npm run contracts` w `web/` -- kod wyjścia 0; `npm run typecheck` -- kod wyjścia 0; oba na `663e72f6` i jeszcze raz na `21f8a059`.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 7.2` na `21f8a0599025e680cc5535c5e285d99b28cb4564` -- kod wyjścia 0, 1933 s, ostatnia linia `GATE PASS`; `DOTNET passed=6441 failed=0 skipped=0 desktopExcluded=110`; `RUNNER dotnet passed=3813`, `vitest passed=2476`, `vitest-edge passed=112`, `node passed=179`, `selftest passed=5334`, `check passed=1836 skipped=16`, wszystkie `failed=0`; `MAP covered=33 live-only=252 gap=0`; krok `selftests` PASS 1129,4 s (wykrywa `tools/cdp.test.mjs`); log `7.2-dev-gate-2.log`. Pierwsza bramka (na kodzie przed patchami review) została zatrzymana, bo patche zmieniały kod pod nią; nie liczy się jako wynik.

**Live (not-applicable: live checks off):**
- Tryb `account-read` na prawdziwym Edge na kopii profilu serwisu (`openServiceProfile`, konto Netflix): odrzucenie poleceń spoza listy i `Browser.close` po naruszeniu na prawdziwej przeglądarce -- `not-applicable`, powód `live checks off`. Sprawdza to pierwszy żywy bieg sondy albo pomiaru ekranów (7.9) w skrypcie `tools/live-run.ps1`.

## Auto Run Result

Status: built

Etap dev (`bmad-build-auto`, trasa `full`, review `thorough`), ran on ALDER (B760 Pro RS/D4), 2026-12-22. Baza `7728ebbda275bc14c65302e1ef68c9ea0c8d71e8`.

- **Zmiana:** `account-read` ma zamkniętą listę poleceń `ACCOUNT_READ_COMMANDS` (seed AD-19, 8 nazw, zamrożona); polecenie spoza listy rzuca `AD-19: account-read sends only the commands of its list (<method>)` w `send` przed ramką, z `sessionId` i bez, także przed bramą. Brama, reguła `Page.navigate` i strażnik nawigacji bez zmiany. `DW-469` zamknięte.
- **Pliki:** `tools/cdp.mjs` (lista i odrzucenie, komentarz nagłówka), `tools/cdp.d.mts` (deklaracja stałej), `tools/cdp.test.mjs` (testy R6-a, R6-b, R6-d, R6-f; testy naruszenia bez `Runtime.evaluate`), `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (`DW-469` done), ten plan.
- **Review (4 soczewki, 20 znalezisk):** patche 3 (komentarz `evaluate()` rejects, regex R6-b, tekst wpisu DW-469), wszystkie `low`; odroczone 0; odrzucone 17 z powodami w `## Review Triage Log` (9 `false`, 8 `low`).
- **Rekomendacja review następczego:** `false` (patche: high 0, medium 0, low 3).
- **Weryfikacja:** `node --test tools/cdp.test.mjs` 77 pass / 0 fail; przypadek ujemny czerwieni 4 testy (w tym wiersz `Runtime.evaluate`); `npm run contracts` i `typecheck` kod 0; `tools/run-gates.ps1 -Ref 7.2` kod 0, 1933 s, `GATE PASS`, `DOTNET passed=6441 failed=0`, `MAP covered=33 live-only=252 gap=0` (szczegóły i logi w `## Verification` i `## Implementation Notes`). Żywe elementy: `not-applicable`, powód `live checks off`.
- **Ryzyka resztkowe:** `Browser.close` przez gniazdo prawdziwego Edge i odrzucenia na prawdziwej przeglądarce nieudowodnione (live checks off). Zdanie AD-19 „Dziś (ticket 4.12) tryb to jeszcze lista zakazów” jest nieaktualne (Winston, przez Initiative Leada).