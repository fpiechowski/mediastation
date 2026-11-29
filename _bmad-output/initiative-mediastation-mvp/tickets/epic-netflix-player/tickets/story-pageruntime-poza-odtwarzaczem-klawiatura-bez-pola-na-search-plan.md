---
title: 'PageRuntime poza odtwarzaczem: Klawiatura bez pola na search oddaje fokus polu wyszukiwania (DW-299) i fakt odzyskania ringu po przerysowaniu wiersza (DW-154)'
type: 'feature'
ticket: '13'
created: '2026-11-29'
status: ready-for-dev
baseline_revision: '81bb5591ba68a48c946144d71fded391ebf144e6'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: ['oversized', 'multiple-goals']
deferred: []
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

## Plan Change Log

## Review Triage Log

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

## Auto Run Result

Status: ready-for-dev (Plan 13.13, 2026-11-29, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)). Halt after planning, zgodnie z poleceniem. Kod bez zmian; dev zaczyna od `baseline_revision`.
Update 2026-11-29 (auto), Plan 13.13: etap weryfikacji wyłączony przez Ticket leada; żywe punkty (`check-osk-netflix`, D-pad, pauza, `--smoke netflix`) są w `## Verification` jako punkty etapu dev, a dev pisze `## Verification checks` z linią `Verification verdict:`.
