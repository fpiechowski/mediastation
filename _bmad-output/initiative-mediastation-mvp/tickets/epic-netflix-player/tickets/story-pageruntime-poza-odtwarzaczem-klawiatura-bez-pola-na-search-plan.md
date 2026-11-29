---
title: 'PageRuntime poza odtwarzaczem: Klawiatura bez pola na search oddaje fokus polu wyszukiwania (DW-299) i fakt odzyskania ringu po przerysowaniu wiersza (DW-154)'
type: 'feature'
ticket: '13'
created: '2026-11-29'
status: built
baseline_revision: '81bb5591ba68a48c946144d71fded391ebf144e6'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: ['oversized', 'multiple-goals']
deferred:
  - summary: >-
      After `onOskOpened` gives the field the focus in a window with no activation, Chromium may fire no `focusin`, so the field would get no `input-active` and no `textFocus{true}`.
    evidence: |-
      Review (blind-hunter, edge-case-hunter), maybe-false. The keyboard window does not take the activation (M2), and the earlier step 5b focused the field the same way and got `oskFieldGained`. Live step 5b (`search-field-given`) settles it in the real Edge window.
    location: >-
      web/page/runtime/runtime.ts (osk handler), web/page/runtime/text-focus.ts
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Problem:** (1) DW-299: na ekranie `search` Netflixa Klawiatura bez pola (np. ring na wynikach po „Gotowe”) otwiera OSK bez pola i nie oddaje fokusu polu wyszukiwania. Zamknięcie OSK bez pola idzie przez `onOskClosed` drivera: na `search` ring skacze na pierwszy wynik, a pamięć klikniętej karty modalu (`clicked`) ginie, wbrew EXPERIENCE „Zamknięcie OSK bez pola” („fokus wraca tam, gdzie był”). (2) DW-154: odzyskanie ringu po przerysowaniu wiersza (`FocusEngine.recover`) nie daje żadnego śladu w logu, więc żaden żywy przebieg nie pokaże, że zadziałało.

**Approach:** Kierunek AD-8 „Kierunek strony, poza 8.25 (DW-299)”: nowy opcjonalny hak drivera `onOskOpened(api)`, który runtime woła po `osk{true}`, gdy żadne pole nie jest `activeElement`; Netflix na `search` robi `focus()` pola z karetką na końcu, a dalej działa „Pole, które się pojawi” (`textFocus{true}` → `SetOskTarget`). Runtime pamięta, czy w odcinku `osk` jakieś pole dostało `input-active`; gdy nie, `osk{false}` nie woła `onOskClosed`, a silnik fokusu przywraca ring zdjęty przez `suspend(true)` (ten sam element i wariant). Fakt mostu `ringRecovered { during: action|tick }` (AD-7): silnik woła callback po udanym `recover`, runtime wysyła fakt, host loguje `pageRingRecovered` na `info`, bez Eventu, rekord w Core (AD-16).

## Boundaries & Constraints

**Always:**
- Maszyna: plan napisany na UM760 (MEDIASTATION, F7BSI, EliteMini Series). Każdy etap sprawdza maszynę sam, jak mówi AGENTS.md, i zapisuje ją w planie.
- Bez nowego komunikatu dla DW-299 (AD-7), bez metody CDP (AD-1), bez nowego węzła DOM. `onOskOpened` należy do grupy połykanej jak `onScreen`: wyjątek drivera nie wychodzi z handlera `osk`, a `deliver` daje `handled`.
- Ring przywrócony po OSK bez pola to ten sam element i ten sam wariant (`outset`/`inset`), bez `scrollIntoView`, tylko gdy element jest w dokumencie i `isInView`. W każdym innym przypadku ringu nie ma, a następny klawisz wchodzi jak dziś (kotwice rzędów).
- OSK z polem (pole dostało `input-active` w tym odcinku `osk`, od otwarcia albo później) zamyka się jak dziś: `onOskClosed`, J3 (ring na pierwszym wyniku, pole bez fokusu).
- `ringRecovered`: raz na każde udane `recover` (także `recoverOnce` wewnątrz `move`), `id: null`, payload tylko `{ during }`, bez `href`, tekstu, selektora i klucza rzędu. Bez `console.info` (`Assert-PageSilent` liczy wpisy `[MediaStation]`).
- Host: `pageRingRecovered {appId, during}` na `info`, bez `_post`. Zły `during` (brak, `null`, inna wielkość liter, inna wartość) to `pageMessageRejected {reason: payload}`; niepuste `id` to `reason: id`.
- Kod, komentarze, testy i wyjście skryptów po angielsku (STE). Pliki z CRLF zostają z CRLF (`git diff --stat` pokazuje tylko zmienione linie). Commity po ścieżkach, bez `git add -A`, bez push.
- Żywe przebiegi tylko w granicach konta z Notes epiki (2026-11-27): kopia profilu albo kafelek kontroli, bez wyboru profilu poza kopią, bez kliku następnego odcinka i pozycji panelu odcinków. Odrzucone okno uprawnień: to samo polecenie jeszcze raz, przy drugim odrzuceniu punkt „nie dotyczy” z powodem.

**Never:**
- Nie otwierać wyszukiwania Netflixa z `browse` ani z innych ekranów (EXPERIENCE „Odrzucone”); na każdym ekranie poza `search` `onOskOpened` nic nie robi.
- Nie zmieniać reguł OSK w Orchestratorze (`SetOskTarget`, `oskFieldGained`, `Keyboard`) ani okna OSK: działają od 8.25.
- Nie wysyłać `ringRecovered` z drivera i nie dawać mu Eventu ani pola w `actionResult`.
- Nie zmieniać gałęzi `watch` drivera (pasek, panele, nakładka) poza tym, co wymaga nowa reguła silnika (punkt D3 w Design Notes).
- Nie pisać wartości pola ani zapytania do logu, dowodu ani wyjścia kontroli (R7): kontrola porównuje tekst na stronie i zapisuje tylko długości i wartości logiczne.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `search`, ring na wyniku | `osk{true}`, `activeElement` nie jest polem | `onOskOpened`: fokus DOM na polu wyszukiwania, `selectionStart = selectionEnd = value.length`, pole `input-active`, jeden `textFocus{true}` | pole niewidoczne (szerokość 0) albo brak pola: nic, OSK zostaje bez pola |
| inny ekran (`browse`, `modal`, `title`, `watch`) | `osk{true}` bez pola | fokus DOM bez zmian, bez `textFocus` | — |
| pole już ma fokus | `osk{true}` z polem w `activeElement` | `onOskOpened` niewołany; styl jak dziś | — |
| zamknięcie bez pola, `browse` | ring na karcie K (`outset`), `osk{true}`, `osk{false}` | ring na K, ten sam wariant, bez przewinięcia, `onOskClosed` niewołany | — |
| zamknięcie bez pola, modal | ring na pozycji modalu M, wcześniej klik karty C | ring na M; po zamknięciu modalu ring wraca na C (`clicked` zostaje) | — |
| zamknięcie bez pola, element zniknął | K wypadł z DOM albo jest poza ekranem | brak ringu; następny klawisz wchodzi z kotwicy rzędu | — |
| `set(null)` w zawieszeniu | np. pasek `watch` schował się w trakcie OSK | po `osk{false}` brak ringu | — |
| zamknięcie z polem | pole dostało `input-active` w odcinku (od `onOskOpened` albo późne) | `onOskClosed` jak dziś: J3 na `search` | wyjątek `onOskClosed`: `error`, styl przywrócony (jak dziś) |
| zgubione `osk{false}` | `action`/`back`/`pagehide` przy otwartej OSK | ta sama reguła co `osk{false}`: bez pola ring przywrócony, z polem bez przejścia na wyniki (jak dziś) | — |
| recover w `action` | ring wypadł z DOM, klawisz przed tikiem | jeden `ringRecovered {during: 'action'}` | recover bez wyniku: nic |
| recover w tiku | przerysowanie, tik runtime | jeden `ringRecovered {during: 'tick'}` | — |
| recover poza `action` i tikiem | np. `move` w `onOskClosed` albo sprawdzenie ekranu po mutacji | bez faktu (D4) | — |
| zły fakt w hoście | `during` `"Tick"`, `"other"`, brak, `null`; `id` niepuste | `pageMessageRejected` `payload` albo `id`, bez `pageRingRecovered` | — |

</intent-contract>

## Code Map

- `web/page/runtime/runtime.ts` -- handler `osk` (l. 191-199) i `dropOsk` (l. 108-112): tu wybór „z polem / bez pola”, wołanie `onOskOpened` i `recover` callback; handler `action` (l. 146-166): `during = 'action'`.
- `web/page/runtime/focus.ts` -- `createFocusEngine` (l. 102), `suspend` (l. 344: `release()` gubi `active`), `set` w zawieszeniu (l. 126), `recoverOnce` (l. 226). `placed` zostaje przy `suspend`, więc po przywróceniu `recover` działa dalej. Nie zmieniać geometrii, `move`, `enter`, kotwic.
- `web/page/runtime/text-focus.ts` -- `osk(active, changed)` (l. 134), `style()` (l. 68), `isTextInput` (l. 23): tu pamięć „pole dostało `input-active` w odcinku”.
- `web/page/runtime/screen.ts` -- tik `setInterval` (l. 104-111): tu opakowanie tiku dla `during = 'tick'`.
- `web/page/runtime/driver.ts` -- `ServiceDriver`: dodać `onOskOpened?(api)`, poprawić opis `onOskClosed` (tylko po OSK z polem).
- `web/page/drivers/netflix/driver.ts` -- `onOskClosed` (l. 825), `FIELD`, `screenName`, `releaseField`, `clicked`; wzorzec `onScreen` dla `search` (l. 681). Nowe `onOskOpened`.
- `src/MediaStation.Core/Contracts/PageMessages.cs` -- stałe typów (l. 40-62), `Parse` (lista `is*` l. ~126, czytniki jak `ReadTextFocus` l. 330), rekordy (np. `PageTextFocus` l. 597), `PageMessageResult` (l. 623, nowy parametr na końcu).
- `src/MediaStation.Core/Contracts/ContractJson.cs` -- lista typów schematu (l. 121): dodać rekord faktu.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs` -- gałęzie faktów (l. 100-150, wzorzec `pageTextFocus` bez Eventu jak `pageActionResult`).
- `tests/MediaStation.Core.Tests/` -- `BrowserHostTests.TextFocus.cs` (wzorzec koperty i logu), `CoreMessageContractTests.cs` (l. ~1448, `InlineData` schematów), `SchemaExportTests.cs` (eksport dla `npm run contracts`).
- Testy web: `web/page/runtime/focus.test.ts`, `runtime.test.ts` (opis `textFocus` i `osk`, l. 857), `web/page/drivers/netflix/text-focus.test.ts` (opisy `osk{active:true}` l. 288 i `osk{active:false}` l. 369), `focus-rerender.test.ts` (l. 115, recover).
- `tools/check-osk-netflix.ps1` -- help i kroki 1b (`/browse`, F2 bez pola) i 5b (wyniki, dziś kontrola sama fokusuje pole); `tools/check-run-entries.ps1` -- przypadki czystych decyzji kontroli.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-154 (l. ~1579), DW-299, DW-151 (l. ~1550).

## Tasks & Acceptance

**Execution:**
- [ ] `src/MediaStation.Core/Contracts/PageMessages.cs`, `ContractJson.cs` -- `RingRecoveredType = "ringRecovered"`, enum `PageRingRecoveredDuring { Action, Tick }`, rekord `PageRingRecovered(PageRingRecoveredDuring During)`, odczyt ścisły jak `ReadTextFocus`, `id` musi być `null`, pole `RingRecovered` na końcu `PageMessageResult`, dokumentacja `Parse` z nowym typem; typ w liście schematu -- AD-7, AD-16.
- [ ] `src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs` -- gałąź `parsed.RingRecovered`: `_log.Info(Src, "pageRingRecovered", {appId, during})` z `during` w camelCase, bez `_post` -- AD-7.
- [ ] `tests/MediaStation.Core.Tests/BrowserHostTests.RingRecovered.cs` (nowy), `CoreMessageContractTests.cs` -- `action` i `tick` dają wpis `info` z `appId` i `during`, bez Eventu; zły `during` i niepuste `id` dają `pageMessageRejected` z powodem; `InlineData("page-ring-recovered.schema.json", "PageRingRecovered", "during")`.
- [ ] `web/page/runtime/focus.ts` -- `createFocusEngine(win, onRecovered?)`: callback po każdym udanym `recoverOnce`; `suspend(true)` zapamiętuje element i wariant ringu; `suspend(false, restore)`: z `restore` przywraca ring bez przewinięcia, gdy element jest w dokumencie i `isInView`, bez `restore` zapomina; `set(null)` albo `set` na inny element w zawieszeniu też zapomina (D3).
- [ ] `web/page/runtime/text-focus.ts` -- pamięć „pole dostało `input-active` w odcinku `osk`” (ustawia ją `style()` przy otwartej OSK, kasuje `osk(true)`), podana do `changed` przy zamknięciu; metoda albo eksport, który mówi, czy `activeElement` jest polem.
- [ ] `web/page/runtime/screen.ts` -- opcjonalny parametr opakowania tiku (domyślnie samo wywołanie), które obejmuje `check()` i `onTick` jednego tiku.
- [ ] `web/page/runtime/runtime.ts`, `driver.ts` -- `during` (`'action'` w handlerze `action` od `dropOsk` do końca drivera, `'tick'` w tiku, `null` poza nimi); callback silnika wysyła `ringRecovered`, gdy `during !== null`; handler `osk`: po `true` bez pola `onOskOpened` w `try/catch`; po `false` bez pola `focus.suspend(false, true)` bez `onOskClosed`, z polem jak dziś; `dropOsk` z tą samą regułą (bez `onOskClosed`); hak `onOskOpened?` w `ServiceDriver` z opisem.
- [ ] `web/page/drivers/netflix/driver.ts` -- `onOskOpened`: tylko na ekranie `search` (`screenName`) i tylko widoczne pole `FIELD`: `focus()`, potem `setSelectionRange(n, n)` z `n = value.length`; nagłówek pliku i opis `onOskClosed` (tylko OSK z polem).
- [ ] `web/page/runtime/focus.test.ts`, `runtime.test.ts`, `web/page/drivers/netflix/text-focus.test.ts`, `focus-rerender.test.ts` -- przypadki z tabeli I/O; testy, które dziś zamykają OSK bez pola i czekają na wyniki, przechodzą na nową regułę (powód w Implementation Notes).
- [ ] `tools/check-osk-netflix.ps1`, `tools/check-run-entries.ps1` -- 1b: przed F2 ring na karcie rzędu (D-pad), po zamknięciu F2 ten sam `href`, ten sam indeks rzędu i prostokąt ±2 px z ringiem (rekord `bare-ring-kept`); 5b: F2 na wynikach `search` bez fokusu pola od kontroli: `oskOpened field=false`, potem `oskFieldGained` tego samego `showId` w 3 s, bez `oskClosed` pomiędzy, pole to `activeElement` z karetką na końcu (rekord `search-field-given`, tylko wartości logiczne i długość), wysokość okna jak dziś (DW-300), litera panelu dochodzi na koniec `?q=`, Back zamyka z ringiem na pierwszym wyniku; help kroków; czysta decyzja rekordu z przypadkiem zielonym i czerwonym w `check-run-entries.ps1`.
- [ ] `architecture-mediastation.md` -- AD-7 „Fakt `ringRecovered`” i AD-8 „Kierunek strony, poza 8.25” dostają znacznik `[zbudowane, ticket 13.13, YYYY-MM-DD (auto)]` z datą dnia zapisu i D4 jednym zdaniem.
- [ ] `deferred-work.md` -- dev: `Update` w DW-151 (fakt istnieje, obserwacja zostaje); dev po zielonych żywych przebiegach z Verification: DW-299 i DW-154 `status: done YYYY-MM-DD` (data dnia zapisu) z `resolution`.

**Acceptance Criteria:**
- Given aplikacja z tej gałęzi na `/search?q=…` z ringiem na wyniku, when Klawiatura (F2), then `oskOpened field=false`, potem `oskFieldGained` tego samego `showId` bez `oskClosed` pomiędzy, a litera z panelu trafia na koniec `?q=` (krok 5b kontroli).
- Given ring na karcie `/browse`, when F2 i znowu F2, then ring stoi na tej samej karcie (ten sam `href`, rząd i prostokąt ±2 px) (krok 1b, rekord `bare-ring-kept`).
- Given `npm test` w `web/`, when biegnie, then przechodzą przypadki tabeli I/O, w tym ring w modalu i `clicked` po OSK bez pola oraz `ringRecovered` z `action` i `tick`.
- Given `dotnet test`, when biegnie, then przechodzą testy `pageRingRecovered` na `info` bez Eventu, odrzuceń i schematu `page-ring-recovered`.
- Given zmieniony `web/page`, when biegną bramki regresji, then `tools/check-netflix-dpad.ps1`, `tools/check-netflix-pause.ps1` i `--smoke netflix` dają kod 0 albo tylko nazwany znany czerwony krok z wpisem DW (lista w Verification).

## Implementation Notes

Dev #1, 2026-11-29 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Baseline `81bb5591ba68a48c946144d71fded391ebf144e6`.

**Decyzje i odstępstwa od planu**
- Silnik (`web/page/runtime/focus.ts`): `createFocusEngine(win, onRecovered)`; rysowanie ringu wyjęte do `paint` (bez przewijania i bez pamięci `placed`), więc `set` i przywrócenie dzielą jeden kod. `placed` zostaje przy `suspend`, więc odzyskanie po przerysowaniu działa po przywróceniu (test w `focus.test.ts`). `suspend(true)` nie nadpisuje zapamiętanego ringu przy powtórzeniu.
- `text-focus.ts`: `osk()` zwraca `boolean` (prawdziwa zmiana) i podaje `withField` do `changed`; nowa metoda `isFieldActive()`. Powód: runtime musi wiedzieć, czy zmiana była prawdziwa, żeby powtórzone `osk{true}` nie wołało `onOskOpened` drugi raz (plan: „powtórzenie nic nie zmienia”).
- `runtime.ts`: `during` ustawia się tylko w `driver.onAction` (po `dropOsk`, bo `dropOsk` nie woła `recover`) i w opakowaniu tiku (`watchScreens(..., tick)` w `screen.ts`); `finally` zeruje. `onOskOpened` woła się po `textFocus.osk(true)`, czyli po `suspend(true)` i `style()` (D1).
- Core: `PageRingRecovered(During)`, enum `PageRingRecoveredDuring { Action, Tick }`; odczyt ścisłym `ReadOptions` (zły `during` i `null` to `payload`, niepuste `id` to `id`). Host loguje `pageRingRecovered` na `info`, bez Eventu i bez `PageAnswered`.
- Testy, które zamykały OSK bez pola i czekały na `onOskClosed`, przeszły na nową regułę (powód: AD-8, OSK bez pola nie woła `onOskClosed`): 4 w `runtime.test.ts` (`windowWithField`), 1 w `text-focus.test.ts` (na `search` pole dostaje teraz fokus).
- Kontrola `tools/check-osk-netflix.ps1`: krok 1b ustawia ring na karcie (`down`) przed F2 i po zamknięciu czyta rekord `bare-ring-kept` (`Get-BareRingProblems`); krok 5b nie fokusuje pola sam, czeka 3 s na `oskFieldGained` i zapisuje rekord `search-field-given` (`Get-SearchFieldGivenProblems`), a po Back sprawdza ring na pierwszym wyniku. Gdy strona nie da fokusu, kontrola fokusuje pole sama po zapisaniu problemu, żeby reszta kroku nie rozsypała się kaskadą.

**Pliki**: `web/page/runtime/{focus,text-focus,screen,runtime,driver}.ts`, `web/page/drivers/netflix/driver.ts`, testy `focus.test.ts`, `runtime.test.ts`, `text-focus.test.ts`, `focus-rerender.test.ts`; `src/MediaStation.Core/Contracts/{PageMessages,ContractJson}.cs`, `src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs`; `tests/MediaStation.Core.Tests/{BrowserHostTests.RingRecovered,CoreMessageContractTests}.cs`; `tools/check-osk-netflix.ps1`, `tools/check-run-entries.ps1`; `architecture-mediastation.md` (AD-7, AD-8), `deferred-work.md` (DW-151 `Update`).


## Plan Change Log

## Review Triage Log

### 2026-11-29 — Review pass
- verdicts: 24 findings — high 0, medium 0, low 13, false 9, maybe-false 2
- findings:
  - `[low]` `[patch]` Blind: punkt architektury „Zamknięcie bez pola” opisuje stan przejściowy (`onOskClosed` po OSK bez pola) — dodany znacznik „zastąpione kierunkiem strony niżej, zbudowane w tickecie 13.13” z nowym zachowaniem.
  - `[false]` `[reject]` Blind: brak wpisu DW-299 w rejestrze — `done` dla DW-299 i DW-154 to osobne zadanie planu po zielonych przebiegach na żywo (Tasks, ostatni punkt); dev zapisuje je w Finalize.
  - `[false]` `[reject]` Blind: `bridge.send` w callbacku silnika może rzucić — `bridge.send` tylko kolejkuje (`enqueue`), a błąd bindingu łapie `flush`; nie rzuca do `recover`.
  - `[low]` `[reject]` Blind: za mało testów resetu `during` przy rzucającym `onAction` — `try/finally` stoi, a rzucający driver i tak kończy handler błędem; poprawka to tylko test bez ryzyka dla użytkownika.
  - `[maybe-false]` `[defer]` Blind: po `onOskOpened` brak `reconcile`/`style`, gdy okno bez aktywacji nie da `focusin` — żywy krok 5b (`search-field-given`) mierzy to w prawdziwym Edge; rozstrzyga ten przebieg.
  - `[low]` `[reject]` Blind: `onOskOpened` bez `preventScroll`, bez sprawdzenia `disabled`/`readOnly` — plan każe `focus()`; pole wyszukiwania Netflixa nie jest wyłączone i stoi w nagłówku, więc nie przewija; dodatkowe gałęzie bez zbadanego przypadku.
  - `[false]` `[reject]` Blind: pusty `catch` bez śladu — plan: `onOskOpened` należy do grupy połykanej jak `onScreen` (cichej); ślad w `console` zepsułby `Assert-PageSilent`.
  - `[low]` `[patch]` Blind: nowe komentarze i nazwy testów po polsku wbrew AGENTS.md — przetłumaczone na angielski (istniejące i przeniesione linie bez zmian).
  - `[low]` `[reject]` Blind: `withField` zawsze `false` przy otwarciu — runtime go tam ignoruje; podział na dwa callbacki to większa zmiana bez szkody.
  - `[false]` `[reject]` Blind: krok 2 kontroli może zacząć od innej pozycji ringu — `Open-OskByDpad` idzie w górę do nagłówka (do 12 razy), a po 1b ring i tak stoi na karcie w rzędzie.
  - `[low]` `[reject]` Blind: znacznik `console.info.msBareRing` kruchy — to ten sam rejestrator kontroli co `msMark`; przeładowanie między odczytami to rzadki przypadek, który kończy się problemem kontroli, nie błędem produktu.
  - `[low]` `[reject]` Blind: selektory na sztywno zamiast `$FieldUia` — kosmetyka, jedno miejsce nad stałą nie zmienia wyniku.
  - `[low]` `[reject]` Blind: `__msBridge` bez sprzątania w `afterEach` i log `info` przy każdym recover — inne testy tego pliku robią tak samo; recover zdarza się rzadko (2 z 92 przebiegów, DW-154).
  - `[maybe-false]` `[defer]` Edge: `field.focus()` w oknie bez aktywacji może nie dać `focusin` (ten sam przypadek co wyżej) — jedna pozycja odroczona, rozstrzyga żywy krok 5b.
  - `[false]` `[reject]` Edge: hak działa przy otwartym modalu — `recognizeScreen` zwraca `modal`, gdy jest `MODAL`, więc `screenName` nie jest `search` i hak nic nie robi (test: modal).
  - `[low]` `[reject]` Edge: `screenName` z zapasowym `reported` w trakcie nawigacji — zapas działa tylko, gdy `recognizeScreen` daje `null` (strona bez `MEMBER_PAGE`), więc rzadkie okno; ten sam wzorzec ma reszta drivera.
  - `[false]` `[reject]` Edge (claim): `during` nie obejmuje `dropOsk` — `dropOsk` nie woła `recover` (tylko `paint` przy przywróceniu), więc fakt nie miałby źródła; zgodne z D4.
  - `[low]` `[patch]` Gap: brak testu zgubionego zamknięcia z polem (`action`, `back`, `pagehide`) z ringiem postawionym wcześniej — dodany `it.each` w `runtime.test.ts` (ring zostaje zdjęty, `onOskClosed` milczy).
  - `[low]` `[patch]` Gap: brak testu dwóch odcinków OSK (z polem, potem bez) — dodane testy w `runtime.test.ts` (drugie zamknięcie przywraca ring bez `onOskClosed`) i w `text-focus.test.ts` (`withField` i wartość zwracana `osk`).
  - `[low]` `[patch]` Gap (other): tytuł testu mówił o `back`, a ciało miało tylko `pagehide` — test sprawdza teraz `back` (ring widoczny w `onBack`) i `pagehide`.
  - `[low]` `[reject]` Gap (other): test D4 nie przypina `finally` — kod nigdy nie woła `recover` poza `onAction` i tikiem, a test złapie nowe miejsce wywołania; nic do poprawienia w kodzie.
  - `[false]` `[reject]` Intent: bramka `check-netflix-pause.ps1` nie widać w diffie — to punkt `## Verification` „Live (dev stage)”, który dev uruchamia raz po ostatniej poprawce; diff go nie zawiera z natury.
  - `[false]` `[reject]` Intent: opakowanie tiku obejmuje `check()`, więc recover z `onScreen` w tiku dostałby `tick` — plan (Tasks, `screen.ts`) każe objąć `check()` i `onTick` jednego tiku; zgodne z intencją.
  - `[false]` `[reject]` Intent: testy w jsdom, a oczekiwania żyją w aplikacji — żywe przebiegi (`check-osk-netflix`, D-pad, pauza, `--smoke netflix`) są osobnym punktem planu i dev je uruchamia.

## Design Notes

- D1 (auto, 2026-11-29): `onOskOpened` po `textFocus.osk(true)`, czyli po `suspend(true)` i `style()`. `focus()` pola daje `focusin` od razu, więc `style()` nadaje `input-active`, a fakt `textFocus{true}` idzie przed powrotem z handlera. Host przy OSK `none` daje `SetOskTarget` i `oskFieldGained` (AD-8 „Pole, które się pojawi”), bez zmiany Core.
- D2 (auto): pamięć „pole w odcinku” należy do `text-focus.ts`, bo tylko on wie, kiedy pole dostało styl. Pole, które dostało styl i zgubiło fokus, dalej liczy się jako „z polem” (AD-8: „jakieś pole dostało `input-active`”).
- D3 (auto): przywrócenie bez kroku `set` w zawieszeniu. Powód: w trakcie OSK silnik ignoruje `set`, a driver może chcieć zdjąć ring (np. pasek `watch` chowa się po 5 s, `dropBar` → `set(null)`). Przywrócenie starego ringu byłoby wtedy złe, więc `set(null)` i `set` na inny element zapominają zapamiętany ring; `set` na ten sam element go zostawia (tik `watch` może go powtarzać).
- D4 (auto): fakt tylko z `during` `action` albo `tick`, bo AD-7 zna tylko te dwie wartości („inny moment to poprawka tego AD”). Udane `recover` w innym handlerze (`osk`, `back`, sprawdzenie ekranu po mutacji) nie daje faktu. Dziś driver woła `recover` tylko w `onAction` i `onTick`, a `move` w `onOskClosed` może je wywołać tylko po OSK z polem.
- D5 (auto): `dropOsk` z tą samą regułą co `osk{false}`, bo to koniec tego samego odcinka. Klawisz, który zgubił `osk{false}`, rusza od przywróconego ringu.
- Przykład (silnik):

```ts
const suspend = (on: boolean, restore = false): void => {
  if (on) { parked = active && { element: active.element, ring: active.ring }; release(); suspended = true; return; }
  suspended = false;
  const back = restore ? parked : null;
  parked = null;
  if (back && back.element.isConnected && isInView(back.element)) paint(back.element, back.ring); // no scrollIntoView
};
```

## Verification

**Commands:**
- `dotnet build` i `dotnet test` -- expected: kod 0; nowe testy `BrowserHostTests.RingRecovered` i `InlineData` schematu przechodzą. Czerwony test porównać z `master`; znany flake DW-348 (`SingleInstanceTests.An_abandoned_mutex_is_taken_with_a_warning`).
- W `web/`: `npm ci` (gdy lockfile się zmienił), `npm run contracts`, `npm run typecheck`, `npm test` -- expected: kod 0; `web/contracts/generated/page-ring-recovered.ts` powstaje z generatora.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-run-entries.ps1` i to samo w `pwsh` -- expected: kod 0 z nowymi przypadkami.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-all-check-selftests.ps1` i to samo w `pwsh` -- expected: `SELFTESTS PASS`, 0 nieudanych przebiegów.
- `git diff --stat` -- expected: bez zmiany całego pliku (CRLF zachowane).
**Live (dev stage, każdy raz):** Etap weryfikacji jest wyłączony (decyzja Ticket leada, 2026-11-29 (auto)): sesja `fp-verification` nie biegnie. Dev uruchamia każdy punkt niżej raz, po publikacji z HEAD (`dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`), i zapisuje wynik w nowej sekcji `## Verification checks`: maszyna, HEAD, tabela (scenariusz, polecenie, wynik, dowód) i na końcu linia `Verification verdict: pass|fail|not-applicable`. Ekran `limit` albo zajęta blokada `foreground.lock`: nie dotyczy z powodem.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` -- expected: kod 0, rekordy `bare-ring-kept` i `search-field-given` zielone, zero `oskWindowActivated`.
- `tools/check-netflix-dpad.ps1` -- expected: kod 0 albo tylko znany czerwony krok: krok 14 `watch-keys-paused-left` (DW-156) albo `[16] inputHookReregistered` (DW-369). Gdy rekord dowodu ma `pageRingRecovered`, plan zapisuje `during` jako obserwację DW-151 (`Update` w rejestrze).
- `tools/check-netflix-pause.ps1` -- expected: kod 0 albo tylko krok 8e (DW-255) po jednej powtórce, albo krok 9b z `cause unknown` (DW-230) po jednej powtórce.
- `--smoke netflix` (kopia profilu) -- expected: kod 0.
- Okno spoza aplikacji przejęło pierwszy plan i przerwało przebieg: powtórzyć raz, to nie wynik zmiany. Głośność i prędkość wracają na wartości sprzed przebiegu.
- Po zielonych przebiegach: `deferred-work.md` DW-299 i DW-154 `status: done YYYY-MM-DD` (data dnia zapisu) z `resolution` (mechanizm, testy, dowód).

## Verification checks

### Attempt 1

Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series). HEAD: `1c8bc467eb70dc320c1664395c9c54cd17dfb90f` (kod w `8c0a83fdea23df5d16708f4f63dc62ecac65c8ed`, kontrola OSK poprawiona w `1c8bc46`). Czas: 2026-11-29, 08:15–08:50 UTC. Publikacja: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` z `8c0a83f`, kod 0; pierwszy `start` w logu ma `version` `1.0.0+8c0a83fdea23df5d16708f4f63dc62ecac65c8ed`. Etap weryfikacji jest wyłączony; ten etap dev uruchomił wszystko sam, raz po ostatniej poprawce review.

| Punkt | Polecenie / działanie | Wykonawca | Wynik | Dowód |
|---|---|---|---|---|
| `verify` wpisu 13.13 i AC 3 (przypadki tabeli I/O, `npm test`) | w `web/`: `npm run contracts` (kod 0), `npm run typecheck` (kod 0), `npm test` (kod 0), HEAD `8c0a83f` | dev #1 | pass | 59 plików, 2390 testów, 0 porażek; testy pokrywają wszystkie wiersze tabeli (audyt niżej). Mutacja kontrolna: `focus.suspend(false, false)` w `runtime.ts` zawala 10 testów, `during = 'action'` w tiku zawala test faktu `tick`; kod przywrócony |
| AC 4 (`dotnet test`) | `dotnet test`, HEAD `8c0a83f` | dev #1 | pass | kod 0; 5470 testów, 5469 zaliczonych, 1 pominięty (opt-in DW-301), 0 porażek; w tym `BrowserHostTests.RingRecovered` i `InlineData("page-ring-recovered.schema.json", "PageRingRecovered", "during")`. Czytane: testy sprawdzają wpis `pageRingRecovered` na `info` z `appId` i `during` (2 klucze), brak Eventu (`Posted.Count == 2`), `pageMessageRejected` z `payload` albo `id` dla `Tick`, `other`, brak, `null`, niepustego `id` |
| samotesty kontroli | `tools/check-run-entries.ps1` (5.1 i pwsh 7), `tools/run-all-check-selftests.ps1` (5.1 i pwsh 7), HEAD `1c8bc46` | dev #1 | pass | wszystkie kody 0; `SELFTESTS PASS: 24 checks x 2 editions, 0 failed runs` w obu edycjach; 13 nowych przypadków `dw299-*` (zielony i czerwony dla `Get-BareRingProblems` i `Get-SearchFieldGivenProblems`) |
| AC 1 (krok 5b kontroli OSK) | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1`, HEAD `1c8bc46` | dev #1 | pass | kod 0, `VERDICT PASS`, `osk-netflix-evidence-20261129-082132`; rekord `search-field-given`: `gained` true, `sameShow` true, `closedBetween` false, `activeIsField` true, `caretAtEnd` true; log: `oskOpened field=false` (08:17:09.595) i `oskFieldGained` tego samego `showId` 5 ms później, bez `oskClosed`; `late-field-window` wysokość 836 -> 836; Back: `late-field-back-ring` `onFirst` true, pole bez fokusu; zero `oskWindowActivated` |
| AC 2 (krok 1b kontroli OSK) | ta sama kontrola | dev #1 | pass | rekord `bare-ring-kept`: 1 ring przed i po, `sameHref` true, `sameRow` true, `maxShift` 0 |
| bramka regresji: D-pad | `tools/check-netflix-dpad.ps1`, HEAD `1c8bc46` | dev #1 | pass (znany czerwony krok) | próba 6 (`netflix-dpad-evidence-20261129-082931`): kod 1, jedyny problem `[16] unexpected log warn: inputHookReregistered` = znany czerwony krok DW-369; krok 14 (DW-156) zielony; brak `pageRingRecovered` w logu przebiegu, więc DW-151 bez nowej obserwacji |
| bramka regresji: pauza | `tools/check-netflix-pause.ps1`, HEAD `1c8bc46` | dev #1 | pass | próba 4 (`netflix-pause-evidence-20261129-084126`): kod 0, `VERDICT PASS`, `problems []` |
| bramka regresji: `--smoke netflix` | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-smoke.ps1` (kopia profilu), HEAD `1c8bc46` | dev #1 | pass | próba 2 (`smoke-evidence-20261129-084849`): kod 0, `VERDICT PASS`, 2 przebiegi z rzędu |
| reguły procesu realnego | publikacja z `8c0a83f`, start aplikacji i okna, log `mediastation-2026-11-29.jsonl` | dev #1 | pass | start z `data.version` z krótkim HEAD; kontrola OSK robi zrzuty; zrzut `osk-late-field.png` z próby 1 obejrzany (pierścień na polu po Back, przyczyna niżej), w próbie 2 rekord `late-field-back-ring` ma `onFirst` true |

Próby, które nie dały wyniku (okno spoza aplikacji, zgodnie z briefem powtórzone):
- OSK, próba 1 (`osk-netflix-evidence-20261129-081529`): 2 problemy w kroku 5b. Przyczyna po stronie kontroli: licznik `oskFieldGained` brany po F2, a strona oddaje fokus polu w trakcie dostarczenia `osk{true}` (5 ms po `oskOpened`), więc kontrola go nie widziała; ring po Back stał na polu, bo wyniki nowego zapytania jeszcze się ładowały. Poprawka kontroli w `1c8bc46` (licznik przed F2, czekanie na kartę przed Back), potem próba 2 zielona.
- D-pad, próby 1–5: próba 1 (kod 1): `gate-remembered` bez ringu i przerwanie w kroku 7 (utrata połączenia CDP); próby 2, 3, 5: `the shell is not in the foreground` (pierwszy plan miało okno Nimbalyst, pid 8132); próba 4: `no pageHello within 45s` (kod 2). Powtórzone do próby 6 (wyżej).
- Pauza, próby 1–3: próba 1 przerwana w kroku 9c (`the shell is not on top before OK`, pierwszy plan miało okno Nimbalyst), próba 2 `no appWindowAttached within 30s`; próba 3 zielona (wyżej).
- `--smoke netflix`, próba 1: `backRuleViolated` na ekranie `modal` (kod 8); próba 2 zielona. Zmiana nie dotyka `onBack` ani `dropOsk` bez OSK, więc to rozrzut przebiegu na żywym koncie; po jednej powtórce brak błędu.

Verification verdict: pass

## Auto Run Result

Status: ready-for-dev (Plan 13.13, 2026-11-29, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)). Halt after planning, zgodnie z poleceniem. Kod bez zmian; dev zaczyna od `baseline_revision`.
Update 2026-11-29 (auto), Plan 13.13: etap weryfikacji wyłączony przez Ticket leada; żywe punkty (`check-osk-netflix`, D-pad, pauza, `--smoke netflix`) są w `## Verification` jako punkty etapu dev, a dev pisze `## Verification checks` z linią `Verification verdict:`.

Status: built (Dev 13.13 #1, 2026-11-29, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)).

**Zmiana**: nowy hak `onOskOpened(api)` (runtime woła go po `osk{true}` bez pola; Netflix na `search` oddaje fokus polu z karetką na końcu). OSK bez pola przy zamknięciu nie woła `onOskClosed`, a silnik fokusu przywraca ring (`suspend(false, true)`). Fakt `ringRecovered {during}` (Core, AD-7) po każdym udanym `recover` z `action` albo tiku; host loguje `pageRingRecovered` na `info`.

**Pliki**: `web/page/runtime/{focus,text-focus,screen,runtime,driver}.ts` (silnik, pamięć „pole w odcinku”, opakowanie tiku, hak); `web/page/drivers/netflix/driver.ts` (`onOskOpened`); `src/MediaStation.Core/Contracts/{PageMessages,ContractJson}.cs` i `src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs` (fakt i log); testy web i `BrowserHostTests.RingRecovered.cs`, `CoreMessageContractTests.cs`; `tools/check-osk-netflix.ps1` (kroki 1b i 5b), `tools/check-run-entries.ps1`; `architecture-mediastation.md` (AD-7, AD-8, punkt „Zamknięcie bez pola”); `deferred-work.md` (DW-151 `Update`, DW-154 i DW-299 `done 2026-11-29`).

**Review (thorough, 4 soczewki)**: 24 uwagi: high 0, medium 0, low 13, false 9, maybe-false 2. Poprawki (patch, wszystkie low): znacznik w punkcie architektury „Zamknięcie bez pola”; komentarze i nazwy testów po angielsku; testy zgubionego zamknięcia z polem (`action`, `back`, `pagehide`), dwóch odcinków OSK i `back` bez pola. Odroczone (1 wpis w `deferred`, maybe-false, medium niezweryfikowane): brak `focusin` po `onOskOpened` w oknie bez aktywacji; żywy krok 5b w prawdziwym Edge go rozstrzygnął (`oskFieldGained` 5 ms po `oskOpened`, pole `activeElement`). Odrzucone z powodem: wiersze `reject` w `## Review Triage Log`.

**Audyt macierzy I/O**: każdy wiersz ma test, który biegł i przeszedł: ring na wyniku `search` (`text-focus.test.ts`), inny ekran (`browse`), pole już z fokusem, zamknięcie na `browse` (`focus-rerender.test.ts`), modal z `clicked` (`text-focus.test.ts`), element zniknął (`focus-rerender.test.ts`), `set(null)` w zawieszeniu (`focus.test.ts`), zamknięcie z polem, zgubione `osk{false}` (`runtime.test.ts`, `text-focus.test.ts`), recover w `action` i tiku oraz poza nimi (`focus-rerender.test.ts`), zły fakt w hoście (`BrowserHostTests.RingRecovered.cs`).

**Weryfikacja**: patrz `## Verification checks` (verdict pass). Komendy: `dotnet test` kod 0 (5470, 0 porażek), `npm run contracts`/`typecheck`/`test` kod 0 (2390), samotesty kontroli 5.1 i 7 kod 0.

**Rozbieżności i ryzyka**: (1) bramki D-pad, pauza i `--smoke netflix` wymagały powtórek z powodu okna Nimbalyst na pierwszym planie i rozrzutu przebiegu (lista w `## Verification checks`); wynik końcowy zielony albo ze znanym czerwonym krokiem DW-369. (2) Brak żywego wpisu `pageRingRecovered`: przerysowania nie dało się wywołać na żywo, dowód faktu to testy jednostkowe i hosta; DW-151 zostaje otwarte. (3) Kontrola 5b zachowuje zapasowe `focus()` pola przez kontrolę, gdy strona go nie odda, żeby reszta kroku nie rozsypała się kaskadą; problem i tak stoi.

`followup_review_recommended: false` (wszystkie poprawki review `low`).
