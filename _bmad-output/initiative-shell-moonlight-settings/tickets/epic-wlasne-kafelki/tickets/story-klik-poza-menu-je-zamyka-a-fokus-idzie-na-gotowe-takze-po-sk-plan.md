---
title: 'Klik poza menu je zamyka, a fokus idzie na „Gotowe” także po skasowanym znaku'
type: feature
ticket: '9'
created: '2026-12-25'
status: built
baseline_revision: '053de2e37c375df052230df2f331bdfbf9ef776a'
route: full
route_source: pinned
risk: low
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Traces:** E02-REQ-23, INV-8

**Problem:** Osoba z samą myszą nie zamknie menu aplikacji bez uruchomienia jednej z jego pozycji (UX-24). Na fizycznej klawiaturze Enter po skasowanym znaku albo po znaku, którego pełne pole nie przyjęło, naciska literę na klawiaturze ekranowej zamiast „Gotowe” (UX-25).

**Approach:** Tło menu staje się celem lewego kliku w reducerze `applyClick` i zamyka menu jak Wstecz. `applyTextInput` wysyła `textTyped` po każdej pierwszej zmianie tekstu z fizycznej klawiatury: wpisanej, skasowanej albo odrzuconej.

## Boundaries & Constraints

**Always:**
- INV-8: reszta kontraktu MVP zostaje bez zmian.
- Zmienia się tylko Shell. Klik przechodzi przez ten sam reducer co dziś (AD-26).
- Klik, który zamyka menu, nie wysyła Intentu i nie zmienia strefy, zakładki, kafelka w fokusie ani pamięci fokusu.
- `textTyped` idzie najwyżej raz na `showId` i nie ma treści (AD-27).
- Najpierw powstają testy. Czerwony wynik na starym kodzie trafia do planu, potem powstaje poprawka.

**Never:**
- Zmiana Core, App, kontraktów, nazw komunikatów i `FocusOskDone`.
- Zmiana `Dialog.tsx` i stylu `.scrim` w `tokens.css`: dialog dzieli tę klasę z menu, a klik poza dialogiem nic nie robi (UX-29).
- Menu gry: buduje je epic-hosty-moonlight.
- Pola `url`, `own` i `programName`, rodzaj `website`, pole `siteAddress` i formularz nowego kafelka z nowych reguł AD-26 i AD-27: budują je bilety 2.1, 2.2, 2.4 i 2.6.
- Live check, aplikacja, Edge z oknem i konto Netflix.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E02-REQ-23 | Klik w tło menu | Otwarte menu, dowolna pozycja w fokusie; lewy klik w tło | Menu zamknięte, fokus na kafelku menu, brak Intentu; wynik równy Wstecz | — |
| E02-REQ-23 | Element pod tłem | Ten sam klik nad innym kafelkiem, zakładką, przyciskiem ustawień albo aktualizacji | Jak wyżej; ten element nic nie dostaje | — |
| E02-REQ-23, INV-8 | Klik w panelu menu obok pozycji | Odstęp panelu `appmenu` | Bez zmiany, jak dziś | — |
| E02-REQ-23 | Klik w tło dialogu | Otwarty dialog ustawień | Bez zmiany, brak Intentu | — |
| E02-REQ-23 | Klawiatura ekranowa | `shellOsk`, stan z menu; klik w tło albo w pozycję | Bez zmiany, brak Intentu | — |
| E02-REQ-23 | Spóźniony klik | Cel „tło menu”, a menu jest już zamknięte | Bez zmiany, brak Intentu | — |
| E02-REQ-23 | Pierwszy znak | Otwarte pole; znak wpisany, skasowany albo odrzucony przez pełne pole | Jeden `textTyped{ showId }` w każdym przypadku; odrzucony znak nie zmienia tekstu | — |
| E02-REQ-23 | Przed `textOpen` | Te same trzy przypadki przed `textOpen` | Najpierw brak Intentu; `textTyped` zaraz po `textOpen` | — |
| E02-REQ-23 | Drugi znak | Drugie zdarzenie dowolnego rodzaju w tym samym `showId` | Brak `textTyped` | — |
| E02-REQ-23 | Bez zmiany | Kasowanie w pustym polu | Brak `textTyped`; następny znak go wysyła | — |
| E02-REQ-23 | Znak z panelu | `textInsert`, `textDelete`, także w pełnym albo pustym polu | Brak `textTyped` | — |

</intent-contract>

## Code Map

- `web/shell/src/AppMenu.tsx` -- `<div className="scrim">` bez obsługi kliku; obok niego panel `ul.appmenu`, więc klik w panelu nie trafia w tło. `onItemClick` to wzór dla nowego propa.
- `web/shell/src/Placeholder.tsx:87` -- tworzy `AppMenu` i zamienia klik pozycji na `{ kind: 'menuItem', item }`.
- `web/shell/src/focus.ts` -- `ClickTarget` (235) i `applyClick` (266). `shellOsk` wraca przed wszystkim innym. Warunek w linii 279 przepuszcza przy otwartym menu tylko `menuItem`. `applyMenuAction` (318): `back` z `press` zamyka menu.
- `web/shell/src/settingsNav.ts` -- `applyTextInput` (533): `first` wymaga `inserted`, a gałąź odrzuconego znaku wraca bez `typed`. `applyTextMessage` (505): `textOpen` wysyła `textTyped`, gdy `edit.typed`; tej części nie zmieniaj. `TextEdit.typed` (69) ma komentarz do poprawy.
- `web/shell/src/TextRow.tsx:44`, `web/shell/src/SettingsScreen.tsx:49` i `:74`, `web/shell/src/App.tsx:91` -- droga parametru `inserted` od `<input>` do reducera.
- `web/shell/src/focus.test.ts:550` (`a left click`), `web/shell/src/settingsNav.test.ts:569–592`, `web/shell/src/TextRow.test.tsx:84` -- testy do rozszerzenia. `settingsNav.test.ts:574` ma asercję odwrotnej reguły.
- `web/page/edge/shell-settings.edge.test.ts` -- L3 zbudowanego Shella; użyj `open`, `press`, `click`, `clickScript`, `host`, `settle`, `sentOf`, `snapshot`. Linie 359–362 sprawdzają już klik w tło dialogu i zostają bez zmian.
- Tylko do odczytu: `reconcileMenu` (`focus.ts:120`) zamyka menu przy `shellOsk`, więc na ekranie menu i klawiatura nie stoją razem. Ten przypadek sprawdza reducer.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- AD-8 linia 538, AD-26 „Klik poza otwartym menu (UX-24)” linia 1751, AD-27 „Także skasowany i odrzucony znak (UX-25)” linia 1830.

## Tasks & Acceptance

**Execution:**
- [x] `web/shell/src/focus.test.ts` -- dodaj testy 1–2 z Design Notes -- wiersze menu, dialogu, `shellOsk` i spóźnionego kliku.
- [x] `web/shell/src/settingsNav.test.ts` -- dodaj testy 3–6; usuń asercję „A delete is not a typed character” -- wiersze `textTyped`. Na razie podaj trzeci argument `applyTextInput` jak dziś: `false` dla kasowania, `true` dla wpisania.
- [x] `web/page/edge/shell-settings.edge.test.ts` -- dodaj testy 7–8 -- droga od kliku i od `<input>` do komunikatu w zbudowanym Shellu.
- [x] ten plan, `## Implementation Notes` -- uruchom nowe testy na starym kodzie; zapisz nazwę, komunikat asercji i log każdego czerwonego testu -- sekcja Verification biletu.
- [x] `web/shell/src/focus.ts` -- dodaj cel `{ kind: 'menuBackdrop' }`; przy otwartym menu zamyka je bez Intentu, bez menu nic nie robi; popraw komentarz `applyClick` -- AD-26.
- [x] `web/shell/src/AppMenu.tsx`, `web/shell/src/Placeholder.tsx` -- podłącz lewy klik tła menu do tego celu -- AD-26.
- [x] `web/shell/src/settingsNav.ts` -- w `applyTextInput` pierwsza zmiana wartości wysyła `textTyped`, także gdy limit ją odrzuca; usuń parametr `inserted`; popraw komentarze funkcji i `TextEdit.typed` -- AD-27.
- [x] `web/shell/src/TextRow.tsx`, `web/shell/src/SettingsScreen.tsx`, `web/shell/src/App.tsx`, `web/shell/src/TextRow.test.tsx`, `web/shell/src/settingsNav.test.ts` -- usuń `inserted` z propów, wywołań i testów -- parametr nie ma już użycia.
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- w trzech miejscach z Code Map zamień `[do zbudowania, epic-wlasne-kafelki]` na `[zbudowane, ticket 2.9, <data> (auto)]` i usuń zdania „Dziś taki klik nic nie robi.” oraz „Dziś idzie tylko po znaku, który pole przyjęło.” -- reguła epiki o AD. Linia „Menu gry” zostaje.

**Acceptance Criteria:**
- E02-REQ-23: WHEN użytkownik kliknie lewym przyciskiem poza otwartym menu aplikacji, Shell shall pokazać ekran główny bez menu, z fokusem na kafelku menu, i nie wysłać żadnego komunikatu.
- E02-REQ-23: WHEN fizyczna klawiatura skasuje pierwszy znak albo pełne pole go nie przyjmie, Shell shall wysłać do hosta jeden `textTyped` z bieżącym `showId`.
- E02-REQ-23: WHEN testy 1, 3, 4, 5, 7 i 8 biegną na starym kodzie, każdy z nich shall paść na asercji, a nie na wyjątku ani na limicie czasu.
- INV-8: WHEN biegną `npm test` i `npm run test:edge`, wszystkie inne testy shall przejść; w starych testach zmienia się tylko usunięta asercja o kasowaniu i parametr `inserted`.

## Implementation Notes

Etap dev, 2026-12-25, na ALDER (płyta `B760 Pro RS/D4`, commit bazowy `053de2e3`).

**Pliki:** `focus.ts`, `AppMenu.tsx`, `Placeholder.tsx`, `settingsNav.ts`, `TextRow.tsx`, `SettingsScreen.tsx`, `App.tsx` (kod); `focus.test.ts`, `settingsNav.test.ts`, `TextRow.test.tsx`, `shell-settings.edge.test.ts` (testy); trzy zapisy `[zbudowane, ticket 2.9, 2026-12-25 (auto)]` w architekturze.

**Decyzje (2026-12-25 (auto), etap dev):**
- `applyTextInput` liczy `changed` jako `text.value !== edit.text.value`. `TextRow` traci własną funkcję `change`, bo `inputType` nie ma już użycia.
- Test 7 dostał dodatkowy krok: klik w odstęp panelu `appmenu` (`top.className === 'appmenu'`) nic nie zmienia. To wiersz macierzy „Klik w panelu menu obok pozycji”, którego tabela testów w Design Notes nie miała.
- Test 4 sprawdza też, że drugi odrzucony i skasowany znak nic nie wysyłają. Test 6 sprawdza też kasowanie w pustym polu przed `textOpen`.

**Czerwone na starym kodzie** (log `%TEMP%\mediastation-briefs\2.9-dev-test-1.log`, kod produkcyjny z `053de2e3`, nowe testy):

| Nr | Test | Komunikat |
| --- | --- | --- |
| 1 | `beside the open menu closes it as Back does and sends nothing (E02-REQ-23)` | `AssertionError: expected { state: { zone: 'tiles', …(6) } } to deeply equal { state: { zone: 'tiles', …(6) } }` |
| 2 | `beside the menu does nothing with the on-screen keyboard, in the settings and after the menu closed (E02-REQ-23)` | `AssertionError: expected undefined to deeply equal { state: { zone: 'tiles', …(6) } }` |
| 3 | `a deleted character of a physical keyboard sends textTyped once (E02-REQ-23)` | `AssertionError: expected undefined to deeply equal { type: 'textTyped', showId: 4 }` |
| 4 | `a character that a full field refuses sends textTyped once (E02-REQ-23)` | jak w 3 |
| 5 | `a deleted or a refused character before textOpen sends textTyped after it (E02-REQ-23)` | jak w 3 |
| 7 | `a left click beside the open menu closes it and does nothing under it (E02-REQ-23)` | `AssertionError: .tile:nth-child(2): expected true to be false` |
| 8 | `a physical keyboard that deletes, or types into a full field, sends textTyped once (E02-REQ-23)` | `AssertionError: expected [] to deeply equal [ { type: 'textTyped', …(1) } ]` |

Test 6 jest zielony na starym kodzie.

**Niespodzianka:** plan przewidywał, że test 2 będzie zielony. Pada tylko jego ostatni wiersz (spóźniony klik): stary `applyClick` nie ma gałęzi dla celu `menuBackdrop`, którego wtedy nie ma, i zwraca `undefined`. Wiersze klawiatury i ustawień tego testu przechodzą na starym kodzie. AC3 nie obejmuje testu 2, więc nic nie zmieniamy.

## Plan Change Log

## Review Triage Log

### 2026-12-25 — Review pass
- verdicts: 24 findings — high 0, medium 0, low 15, false 9, maybe-false 0
- findings:
  - `[low]` `[reject]` Blind 1: `textTyped` po skasowanym i odrzuconym znaku sprawia, że panel OSK nie zna długości pola (`OskPanelModel.FocusDone`), więc `Aa` nie włącza się po opróżnieniu pola przyciskiem „Usuń” — prawda dla wąskiej drogi (fizyczna klawiatura, potem „Usuń” z panelu); poprawka jest w App, a bilet zmienia tylko Shell; panel robi tak od 1.7 po każdym znaku z fizycznej klawiatury.
  - `[low]` `[reject]` Blind 2: komentarze w Core i App mówią jeszcze o znaku, który trafił do pola (`TextFieldMessages.cs:54`, `OskCommands.cs:81`, `OskPanelController.cs:131`, `WindowOskPort.cs:619`, `OskPanelModel.FocusDone`) — prawda, same komentarze; bilet zabrania zmian w Core i App. Zapisane w handoffie.
  - `[low]` `[reject]` Blind 3: podwójny klik na kafelku „Nie odpowiada” otwiera menu i od razu je zamyka — wynika z UX-24 (Design Notes); blokada czasowa to nowy warunek, a kolejny klik otwiera menu.
  - `[low]` `[reject]` Blind 4: test L3 nie klika kafelka, z którego menu się otworzyło — środek tego kafelka leży pod pozycją menu (próba z `.tile:nth-child(1)` w pętli testu 7 dała `top: appmenu__item`, log `2.9-dev-test-7.log`; wiersz pętli cofnięty), więc klik obok menu w tym miejscu wymagałby klikania w punkt; każdy inny punkt poza panelem trafia w to samo `.scrim`.
  - `[low]` `[patch]` Blind 5: krok `shellOsk` testu 7 nie sprawdzał kliku ani tego, że menu zniknęło przed nim — dodane `expect(menu).toBe(false)` przed klikiem i `onElement: true`.
  - `[low]` `[reject]` Blind 6: wpisanie tego samego znaku w miejsce zaznaczonego i Backspace na pozycji 0 nie dają `textTyped` — w pierwszym przypadku React nie zgłasza zmiany (tak samo przed biletem), w drugim nic nie jest skasowane; obsługa wymaga nowej drogi zdarzeń.
  - `[false]` `[reject]` Blind 7: nazwa `TextEdit.typed` nie pasuje do znaczenia — jedyne dwa odczyty (`applyTextMessage`, `applyTextInput`) są poprawne, komentarz pola podaje znaczenie, a nazwa odpowiada komunikatowi `textTyped`.
  - `[low]` `[reject]` Blind 8: brak testu odrzuconego znaku w polu `tileTitle` i pisania po zaznaczeniu w pełnym polu — kod bierze limit z `TEXT_LIMITS[edit.field]` i nie ma osobnej gałęzi dla pola; same dodatkowe testy.
  - `[low]` `[reject]` Edge 1: podwójny klik obok menu nad kafelkiem zamyka menu, a drugi klik uruchamia aplikację — drugi klik to osobny klik na ekranie bez menu; blokada to nowy parametr kliku, mało prawdopodobny przypadek.
  - `[low]` `[reject]` Edge 2: w oknie o innych proporcjach niż 16:9 klik w czarny pas poza sceną nie zamyka menu — prawda (`.stage`); telewizor to 16:9, a poprawka to nowy nasłuch na oknie.
  - `[low]` `[reject]` Edge 3: ponowne wpisanie zaznaczonego tekstu nie daje `textTyped` — jak Blind 6.
  - `[low]` `[reject]` Edge 4: komentarze kontraktu w Core opisują starą regułę — jak Blind 2.
  - `[low]` `[reject]` Verification gap, inne: komentarz `TextTyped` w `TextFieldMessages.cs:54` opisuje starą regułę — jak Blind 2.
  - `[false]` `[reject]` Intent 1: L3 wysyła syntetyczny klik, nie prawdziwy — granica trybu L3 (AD-19), a punkty żywe są `not-applicable`; to nie wada kodu.
  - `[false]` `[reject]` Intent 2: L3 wysyła syntetyczne `input`, bez zdarzeń klawiszy — ta sama granica; `applyTextInput` zależy tylko od wartości pola.
  - `[false]` `[reject]` Intent 3: testy nie pokazują, że Enter kończy pisanie — droga po `textTyped` się nie zmieniła i ma test (`OrchestratorTextFieldTests.cs:484–487`: `FocusOskDone`).
  - `[false]` `[reject]` Intent 4: L3 przy `shellOsk` nie klika menu ani tła — menu zamyka się wtedy samo (`reconcileMenu`), więc nie ma czego kliknąć; reducer to sprawdza.
  - `[false]` `[reject]` Intent 5: nie ma nowego testu tła dialogu — `Dialog.tsx` to jeden komponent bez zmian, a istniejący przypadek L3 klika jego tło.
  - `[false]` `[reject]` Intent 6: przypadki przed `textOpen` i ujemne są tylko w reducerze — tak żąda tabela Verification biletu.
  - `[low]` `[reject]` Intent 7: klik w czarny pas nie zamyka menu — jak Edge 2.
  - `[low]` `[reject]` Intent 8: zastąpienie znaku tym samym znakiem nie jest zmianą — jak Blind 6.
  - `[low]` `[reject]` Intent 9: wycięcie albo upuszczenie tekstu myszą też wysyła `textTyped` — skutek to tylko fokus panelu na „Gotowe”; rozróżnienie źródła wymaga nowego warunku.
  - `[false]` `[reject]` Intent 10: połowa testu 8 o pełnym polu nie była czerwona w L3 — test 8 pada na starym kodzie asercją, a odrzucony znak ma czerwony test 4.
  - `[false]` `[reject]` Intent 11: test 2 był czerwony, choć plan przewidywał zielony — dotyczy tylko zapisu w planie (Implementation Notes); kod nie ma wady.

## Design Notes

Decyzje niżej: 2026-12-25 (auto), etap planu.

**Reguła `textTyped`.** `typed` staje się prawdą, gdy nowa wartość różni się od `edit.text.value`. To obejmuje trzy przypadki: wpisany, skasowany i odrzucony znak. Odrzucony tekst jest zawsze inny, bo jest dłuższy od limitu. Kasowanie w pustym polu nie zmienia wartości, więc nic nie wysyła. `inserted` nie jest wtedy potrzebne. Oblicz to raz, przed gałęzią limitu, bo obie gałęzie muszą zapisać `typed` i mogą wysłać Intent. Gałąź odrzucenia dalej daje nowy obiekt `text` (karetka wraca na miejsce) i zostawia `error`.

**Zamknięcie menu.** Klik w tło daje dokładnie stan po Wstecz: `{ ...state, menu: null }`. Fokus stoi już na kafelku menu, więc nic więcej się nie zmienia.

**Podwójny klik** na kafelku „Nie odpowiada” otworzy menu i od razu je zamknie, bo drugi klik trafia w tło. To wynika z reguły UX-24. Bilet nie dodaje blokady czasowej.

**Nazwy testów i czerwone komunikaty.** Próba na ALDER, commit `0cdbc89a`, z tymczasowymi testami o tej samej treści. Ich kopie są poza repo: `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/2.9-plan-probe.test.ts` i `2.9-plan-probe.edge.test.ts`.

| Nr | Plik, `describe` | Nazwa testu | Komunikat na starym kodzie |
| --- | --- | --- | --- |
| 1 | `focus.test.ts`, `a left click` | `beside the open menu closes it as Back does and sends nothing (E02-REQ-23)` | `expected { state: { zone: 'tiles', …(6) } } to deeply equal { state: { zone: 'tiles', …(6) } }`, różnica: `menu` to obiekt, a nie `null` |
| 2 | to samo | `beside the menu does nothing with the on-screen keyboard, in the settings and after the menu closed (E02-REQ-23)` | zielony: strażnik |
| 3 | `settingsNav.test.ts`, `the general section and the text field` | `a deleted character of a physical keyboard sends textTyped once (E02-REQ-23)` | `expected undefined to deeply equal { type: 'textTyped', showId: 4 }` |
| 4 | to samo | `a character that a full field refuses sends textTyped once (E02-REQ-23)` | jak w 3 |
| 5 | to samo | `a deleted or a refused character before textOpen sends textTyped after it (E02-REQ-23)` | jak w 3 |
| 6 | to samo | `a delete in an empty field and the characters of the panel send no textTyped (E02-REQ-23)` | zielony: strażnik |
| 7 | `shell-settings.edge.test.ts` | `a left click beside the open menu closes it and does nothing under it (E02-REQ-23)` | `expected true to be false` (menu dalej stoi) |
| 8 | to samo | `a physical keyboard that deletes, or types into a full field, sends textTyped once (E02-REQ-23)` | `expected [] to deeply equal [ { type: 'textTyped', …(1) }, …(1) ]` |

- Test 4 napełnia pole przez `textInsert` z panelu. Fizyczne pisanie wysłałoby `textTyped` wcześniej.
- Test 7: wyślij `snapshot` z Netflixem w stanie `failed`, wtedy klik w kafelek otwiera menu. Dla każdego z `.tile:nth-child(2)`, `.settings-button`, `.tab:nth-child(3)` i `.update-button` otwórz menu od nowa. `clickScript` daje `top: 'scrim'` (sprawdzone w próbie). Potem `settle(current, '.tile')`, brak `.appmenu`, jeden `.tile--focused` na Netflixie i pusta lista `sentOf`. Na końcu otwórz menu, wyślij `shellOsk: true` i kliknij kafelek: menu nie ma i nic nie idzie do hosta.
- Test 8: dwa otwarcia pola (`showId` 1 i 2), jedno z `deleteContentBackward`, drugie z 21. znakiem w pełnym polu imienia. Wartość po odrzuceniu ma dalej 20 znaków.
- W testach 7 i 8 czekaj przez `settle` na element, który jest także na starym kodzie. `waitMessage` albo `settle('.tile--focused')` dałyby na starym kodzie limit czasu, a nie asercję.

**Ryzyko edycji.** Pliki mogą mieć CRLF w katalogu roboczym. Po każdej zmianie sprawdź `git diff --stat`.

## Verification

Plan powstał na ALDER (płyta `B760 Pro RS/D4`), na commicie `0cdbc89a4403f65d760f158a65a253213f5e2baf`. Etap planu nie uruchomił pełnych testów. Uruchomił `npm run contracts`, `build:shell`, `build:page` i dwie próby z Design Notes, bez mutexu bramki. Od 05:04 na tej maszynie trwała bramka innej sesji (`-Ref epic2-base`).

**Commands** (w `web/`, gdy nie ma innej ścieżki; logi do `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/2.9-dev-test-<k>.log`):
- `git merge-base --is-ancestor 0cdbc89a4403f65d760f158a65a253213f5e2baf HEAD` -- expected: kod 0.
- `npm run contracts`, potem `npm run build:shell` i `npm run build:page`, zanim zmienisz testy -- expected: kod 0. `build:shell` sprawdza też typy testów, a nowy cel kliku nie ma jeszcze typu na starym kodzie.
- `npx vitest run shell/src/focus.test.ts shell/src/settingsNav.test.ts` na starym kodzie -- expected: czerwone są dokładnie testy 1, 3, 4 i 5, każdy z asercją.
- `npx vitest run --config vitest.edge.config.ts page/edge/shell-settings.edge.test.ts -t "E02-REQ-23"` na Shellu zbudowanym ze starego kodu (komenda wyżej) -- expected: czerwone są dokładnie testy 7 i 8, każdy z asercją.
- obie komendy po poprawce i po nowym `npm run build:shell` -- expected: kod 0.
- `npm run typecheck`, `npm test`, `npm run test:edge` -- expected: kod 0 dla każdej komendy.
- `git diff --stat 0cdbc89a -- src tests tools web` -- expected: tylko pliki w `web/` z listy zadań.
- `tools/run-gates.ps1 -Ref 2.9` (z katalogu głównego) -- expected: ostatnia linia `GATE PASS`. Uruchom raz, po ostatniej zmianie kodu, w tle, z limitem co najmniej 60 min. Bramka uruchamia też `dotnet test --filter "Category!=Desktop"`.

Komendy z testami trzymają mutex `Local\MediaStation.Gate` od początku do końca. `tools/run-gates.ps1` bierze go sam, więc nie uruchamiaj jej w środku tego bloku.

**Live (not-applicable: live checks off):**
- Prawdziwa mysz w działającej aplikacji: klik w kafelek „Nie odpowiada” otwiera menu, klik obok zamyka je, a log nie ma nowego Intentu -- `not-applicable`, powód `live checks off`; best-effort w akceptacji epiki na UM760.
- Fizyczna klawiatura w polu imienia: Backspace, potem Enter, zapisuje imię; to samo po 21. znaku w pełnym polu -- `not-applicable`, powód `live checks off`; best-effort w akceptacji epiki na UM760.

## Auto Run Result

Status: built

Etap dev na ALDER (`$env:COMPUTERNAME` = `ALDER`, płyta `B760 Pro RS/D4`), 2026-12-25. `git merge-base --is-ancestor 0cdbc89a4403f65d760f158a65a253213f5e2baf HEAD`: kod 0. Commit kodu: `17c5d26d`. `bmad-build-auto` jest przestarzały; zastępuje go `bmad-agent-dev` (Amelia) w trybie auto.

**Zmiana:** lewy klik w tło otwartego menu aplikacji zamyka je jak Wstecz i nie wysyła Intentu (UX-24). Skasowany i odrzucony znak z fizycznej klawiatury wysyła `textTyped` tak jak wpisany, raz na `showId` (UX-25). Zmienia się tylko Shell.

**Pliki:**
- `web/shell/src/focus.ts` -- nowy cel kliku `menuBackdrop` w `applyClick`.
- `web/shell/src/AppMenu.tsx`, `web/shell/src/Placeholder.tsx` -- klik tła menu idzie do tego celu.
- `web/shell/src/settingsNav.ts` -- `applyTextInput` liczy każdą zmianę i odrzucenie; bez parametru `inserted`.
- `web/shell/src/TextRow.tsx`, `web/shell/src/SettingsScreen.tsx`, `web/shell/src/App.tsx` -- usunięty parametr `inserted`.
- `web/shell/src/focus.test.ts`, `web/shell/src/settingsNav.test.ts`, `web/shell/src/TextRow.test.tsx`, `web/page/edge/shell-settings.edge.test.ts` -- testy.
- `architecture-mediastation.md` -- trzy zapisy `[zbudowane, ticket 2.9, 2026-12-25 (auto)]` (AD-8, AD-26, AD-27).

**Przegląd** (`thorough`, 4 soczewki, 24 znaleziska): 1 poprawka (`low`: krok `shellOsk` testu 7 sprawdza klik i to, że menu zniknęło przed nim), 0 odłożonych, 23 odrzucone. Powód każdego odrzucenia stoi w Review Triage Log. Żaden wpis DW nie powstał.

**Niezależny przegląd:** nie jest zalecany (`followup_review_recommended: false`). Poprawki: high 0, medium 0, low 1.

**Weryfikacja** (w `web/`, gdy nie ma innej ścieżki; logi w `%TEMP%\mediastation-briefs\`; komendy z testami pod mutexem `Local\MediaStation.Gate`):

| Komenda | Kod wyjścia | Commit | Log |
| --- | --- | --- | --- |
| `npm run contracts`, `npm run build:shell`, `npm run build:page` przed zmianą testów | 0, 0, 0 | `053de2e3` | `2.9-dev-prebuild.log` |
| `npx vitest run shell/src/focus.test.ts shell/src/settingsNav.test.ts` na starym kodzie | 1 (5 czerwonych: testy 1–5) | `053de2e3` + nowe testy | `2.9-dev-test-1.log` |
| `npx vitest run --config vitest.edge.config.ts page/edge/shell-settings.edge.test.ts -t "E02-REQ-23"` na starym Shellu | 1 (2 czerwone: testy 7 i 8) | `053de2e3` + nowe testy | `2.9-dev-test-1.log` |
| `npm run contracts`, `npm run build:shell`, obie komendy celowane, `npm run typecheck` po poprawce | 0 (139 i 2 testy) | `053de2e3` + poprawka | `2.9-dev-test-2.log` |
| `npm test` | 0 (2625 testów) | `053de2e3` + poprawka | `2.9-dev-test-3.log` |
| `npm run test:edge` | 0 (146 testów) | `053de2e3` + poprawka | `2.9-dev-test-4.log` |
| te same komendy po poprawkach z przeglądu: `contracts`, `build:shell`, reducer, `typecheck`; `npm test` | 0 (139 testów; 2625 testów) | `7fee2cfc` + poprawka | `2.9-dev-test-5.log`, `2.9-dev-test-6.log` |
| komenda L3 `-t "E02-REQ-23"` i `npm run test:edge` po poprawkach z przeglądu | 1: czerwony `a left click beside the open menu closes it and does nothing under it (E02-REQ-23)` (wiersz `.tile:nth-child(1)`, patrz Blind 4) | `7fee2cfc` + poprawka | `2.9-dev-test-5.log`, `2.9-dev-test-7.log` |
| `npx vitest run --config vitest.edge.config.ts page/edge/shell-settings.edge.test.ts` i `npm run typecheck` po cofnięciu tego wiersza | 0 (11 testów), 0 | kod jak `17c5d26d` | `2.9-dev-test-8.log` |
| `tools/run-gates.ps1 -Ref 2.9` (z katalogu głównego) | 0, `GATE PASS`: dotnet 6874 passed, 0 failed, 0 skipped (desktopExcluded 110); vitest 2625; L3 146; `MAP covered=33 live-only=263 gap=0`; suma czasów kroków 2149,4 s (z logu) | `055444ae` | `2.9-merge-gate-1.log`, `2.9-gate-1\` |
| `git diff --stat 0cdbc89a -- src tests tools web` | tylko 11 plików w `web/` | `055444ae` | -- |

**Ryzyka i uwagi:**
- Po skasowanym albo odrzuconym znaku panel klawiatury nie zna długości pola, tak jak dziś po wpisanym. `Aa` nie włącza się wtedy po opróżnieniu pola przyciskiem „Usuń” (App, poza biletem).
- Komentarze w Core i App przy `textTyped` i `FocusOskDone` opisują jeszcze tylko wpisany znak (poza biletem: tylko Shell).
- Podwójny klik na kafelku „Nie odpowiada” otwiera menu i od razu je zamyka (UX-24).
- Punkty żywe (prawdziwa mysz i klawiatura): `not-applicable`, powód `live checks off`. Best-effort w akceptacji epiki na UM760.
