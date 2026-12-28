---
title: 'Pole tekstowe w shadow DOM otwiera klawiaturę i jej nie zamyka'
type: bugfix
ticket: '13'
created: '2026-12-27'
status: built
baseline_revision: '24e0192d610bc8e1af6f48dacd8a9a5dae4e5ddc'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-mediastation-mvp/deferred-work.md
  - web/page/runtime/text-focus.ts
  - web/page/runtime/text-focus.test.ts
  - web/page/website/main.ts
  - web/page/edge/website.edge.test.ts
  - web/page/drivers/netflix/text-focus.test.ts
warnings: []
deferred:
  - summary: >-
      DW-NEW-2.13-1: InstallScriptTests pada, gdy inny proces pisze w czasie testu do prawdziwego folderu danych MediaStation.
    evidence: |-
      dotnet test na 11140476, ALDER: 1 z 7987 czerwony, zmiany w drift-probe i live-runs z 21:04-21:06; branch nie zmienia tests/, tools/ ani src/.
    location: >-
      tests/MediaStation.Core.Tests/InstallScriptTests.cs:375
    severity: medium
  - summary: >-
      DW-NEW-2.13-2: obserwator fokusu nie słyszy zmiany fokusu w roocie dodanym po fokusie i w roocie, który zatrzymuje zdarzenia.
    evidence: |-
      Headless Edge, ALDER: niezależny przegląd 2.13; przed ticketem te przypadki też nie działały.
    location: >-
      web/page/runtime/text-focus.ts (listen, onFocusIn)
    severity: low
  - summary: >-
      DW-NEW-2.13-3: strona, która w blur pola przenosi fokus na inne zwykłe pole, dostaje na końcu fałszywe textFocus false.
    evidence: |-
      Headless Edge, ALDER: [true, true, false] przy polu z fokusem, tak samo na bc39de1c; niezależny przegląd 2.13.
    location: >-
      web/page/runtime/text-focus.ts (onFocusOut)
    severity: medium
---

<intent-contract>

## Intent

**Traces:** E02-REQ-07, INV-5, INV-8, BUG-01 do BUG-08, DW-600

**Problem:** Pole tekstowe w otwartym shadow DOM strony nie otwiera klawiatury ekranowej, a przejście do niego ze zwykłego pola zamyka otwartą klawiaturę. Obserwator fokusu widzi element, który zawiera shadow root, a nie pole. Zmiana fokusu wewnątrz jednego shadow root nie dochodzi do `window` wcale.

**Approach:** `watchTextFocus` rozpoznaje prawdziwe pole przez otwarte shadow rooty i słucha fokusu także w tych rootach, przez które fokus już przeszedł. Skrypt kafelka strony i PageRuntime korzystają z tego samego obserwatora.

## Boundaries & Constraints

**Always:**
- INV-5 — Domownicy: aktualizacja zachowuje kafelki i logowanie do Netflixa bez zmian.
- INV-8 — Reszta kontraktu MVP: linie Constraints specu MVP obowiązują dalej.
- Zwykłe pola działają jak dotąd: te same komunikaty, w tej samej kolejności, także w Netfliksie (BUG-07). Istniejące testy zostają bez zmian i są zielone.
- Skrypt nie czyta wartości pola. Host dostaje tylko `hello` i `textFocus{active}`.
- Utrata aktywacji okna nie jest faktem (AD-7), także dla pola w shadow root.
- Styl `input-active` to dalej tylko trzy własności inline, bez zmiany układu strony i bez nowego węzła.
- Skrypt nie czyta DOM przy starcie.

**Never:**
- Zamknięty shadow DOM i pole w `iframe`: zachowanie zostaje jak dziś, z przyciskiem „Klawiatura”.
- Nowy komunikat, `osk` do kafelka strony (AD-31), zmiana w C#, zmiana drivera Netflixa.
- Łatka `attachShadow`, `MutationObserver` albo przegląd całego DOM w poszukiwaniu shadow rootów.
- Żywy bieg, sonda, Edge z oknem, testy `Category=Desktop`.
- Pliki ticketu 2.12 (hosty `native` i `moonlight`).

## I/O & Edge-Case Matrix

„Strona” to skrypt kafelka strony: każde nowe pole daje tam osobne `true`. „Obserwator” to `watchTextFocus` bez `eachField`: pole na pole to jeden fakt.

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| BUG-01 | Wejście z pustej strony | fokus na pole w shadow root | strona: `[true]` | brak |
| BUG-02 | Zwykłe pole → pole w shadow root i odwrotnie | fokus na jednym polu, potem na drugim | strona: `[true, true]`; obserwator: `[true]`; nigdy `false` | brak |
| BUG-02 | Pole → inne pole w tym samym shadow root | fokus zmienia się w środku | strona: `[true, true]`; obserwator: `[true]` | brak |
| BUG-03 | Zejście wewnątrz shadow root | pole → przycisk obok | `[true, false]` | brak |
| BUG-03 | Zejście na zewnątrz | pole w shadow root → przycisk strony | `[true, false]` | brak |
| BUG-03 | Zwykłe pole → przycisk w shadow root | `relatedTarget` to host | `[true, false]`, jedno `false` | brak |
| BUG-04 | Powrót w środku | pole → przycisk → pole | `[true, false, true]` | brak |
| BUG-04 | Pierwszy fokus na przycisku w shadow root | przycisk → pole obok | `[true]` | brak |
| BUG-05 | Zagnieżdżony shadow root | wiersze wyżej dla pola w wewnętrznym root oraz przejścia między rootem zewnętrznym i wewnętrznym | te same wyniki | brak |
| BUG-06 | Klawiatura otwarta | `osk{true}`, pole w shadow root (też zagnieżdżone) | pole ma `input-active`; zejście, przejście na inne pole i `osk{false}` przywracają jego styl inline co do wartości | brak |
| INV-8 | Utrata aktywacji okna | `focusout` pola w shadow root, pole dalej ma fokus dokumentu | nic nie idzie; powrót też nic nie daje; późniejszy `blur()` daje `false` | brak |
| INV-8 | Zamknięty shadow root | zwykłe pole → pole w zamkniętym root | obserwator: `[true, false]`, jak dziś | brak |

</intent-contract>

## Code Map

- `web/page/runtime/text-focus.ts` -- cała poprawka obserwatora. CRLF, UTF-8 z polskimi komentarzami. `isTextInput`, `flush`, `lose`, `reconcile`, `style`, `unstyle` zostają. Dziś `target`, `relatedTarget` i `document.activeElement` (w `style`, `reconcile`, `focusout`, `isFieldActive`) wskazują host.
- `web/page/website/main.ts:36-50` -- własny listener `focusin` z `last` daje osobny fakt dla każdego pola. Czyta `event.target` na `window`, więc nie zobaczy pola → pola wewnątrz jednego shadow root. Ta reguła przechodzi do obserwatora. CRLF.
- `web/page/runtime/runtime.ts:111` -- drugi użytkownik obserwatora. Bez zmiany: nowy parametr ma wartość domyślną.
- `web/page/runtime/text-focus.test.ts` -- testy jsdom obserwatora; `watch()`, `add()`, `expectInputActive`, `expectPlain`. Test startu (`nic nie czyta przy starcie…`) wymaga na `window` dokładnie `focusin`, `focusout`, `focus` w tej kolejności, w capture.
- `web/page/runtime/runtime.test.ts:857` -- fałszywe zdarzenia bez `composedPath` i fałszywy `document` bez `shadowRoot`. Dlatego kod używa `composedPath?.()` i zwykłego `target` jako zapasu.
- `web/page/runtime/bundle.dom.test.ts:190` -- prawdziwy bundle, `osk` z wyrażenia hosta; wzór dla BUG-06.
- `web/page/website/bundle.test.ts` -- prawdziwy `website.js` w jsdom; `loadPage()`, `run()`, `textFocus()`.
- `web/page/edge/website.edge.test.ts` -- L3 kafelka strony; `PAGES`, `focus`, `expectSaid`, `HELLO`, `FOCUS`, `BLUR`. Strona może użyć deklaratywnego `<template shadowrootmode="open">`.
- `architecture-mediastation.md` -- AD-7 „Utrata aktywacji okna nie jest faktem” (ok. :365), AD-31 „Skrypt `page/website.js`” (ok. :2254), tabela „Deferred”, wiersz o `iframe` (ok. :2614). CRLF, bardzo długie linie.
- `deferred-work.md:6482` -- DW-600, plik LF.
- Tylko do odczytu: `web/page/drivers/netflix/**`, `src/**`, `web/page/edge/harness.ts`.

## Tasks & Acceptance

**Execution:**
- [x] `web/page/edge/website.edge.test.ts` -- dodaj stronę z polami, przyciskami i zagnieżdżonym otwartym shadow root oraz przypadki L3: wejście z pustej strony, przejście ze zwykłego pola i z powrotem, zmiana fokusu wewnątrz jednego root (pole, przycisk, pole), pole zagnieżdżone -- BUG-01 do BUG-05, BUG-08. Napisz najpierw testy i uruchom je bez poprawki.
- [x] `web/page/website/bundle.test.ts` -- dodaj tabelę przejść z macierzy dla „strony” w jsdom -- BUG-01 do BUG-05.
- [x] `web/page/runtime/text-focus.test.ts` -- dodaj przypadki obserwatora: jeden fakt dla pola na pole, zejście, powrót, zagnieżdżenie, styl `input-active` z zachowanym własnym stylem inline, utrata aktywacji i spóźniona utrata pola w shadow root, zamknięty shadow root, `isFieldActive` -- BUG-02 do BUG-06, INV-8.
- [x] `web/page/runtime/bundle.dom.test.ts` -- dodaj przypadek usługi bez drivera (`browserhost-sample`): `osk` z wyrażenia hosta nadaje i zdejmuje `input-active` polu w shadow root -- BUG-06 na najbardziej zewnętrznej powierzchni, którą host naprawdę ma.
- [x] Zapisz w `## Implementation Notes` nazwy czerwonych testów i komunikaty asercji sprzed poprawki -- BUG-08.
- [x] `web/page/runtime/text-focus.ts` -- popraw obserwator według „Design Notes” -- przyczyna wady.
- [x] `web/page/website/main.ts` -- usuń własny listener `focusin`, włącz `eachField`, przenieś sens komentarza do parametru -- pole → pole w jednym shadow root ma dać nowy fakt.
- [x] `architecture-mediastation.md` -- w AD-7 i AD-31 dopisz po jednym zdaniu o otwartym shadow DOM z dopiskiem `[zbudowane, ticket 2.13, <data> (auto)]`. W wierszu „Deferred” dopisz zamknięty shadow DOM i to, że przejście ze zwykłego pola do takiego pola albo do `iframe` zamyka klawiaturę -- granica zostaje zapisana po zamknięciu DW-600.
- [x] `deferred-work.md` -- DW-600: `status: done <data>` i linia `resolution:` z commitem, testami i odesłaniem do wiersza „Deferred” dla `iframe` i zamkniętego shadow DOM.

**Acceptance Criteria:**
- BUG-01: WHEN fokus staje na polu tekstowym w otwartym shadow root głównej ramki, skrypt strony shall wysłać `textFocus{active:true}` (L3 w headless Edge).
- BUG-02: WHEN fokus przechodzi między zwykłym polem i polem w otwartym shadow root, skrypt strony shall nie wysłać `textFocus{active:false}` (L3).
- BUG-03: WHEN fokus schodzi z pola w otwartym shadow root na element, który nie jest polem, skrypt strony shall wysłać `textFocus{active:false}`, także wewnątrz jednego shadow root (L3).
- BUG-04: WHEN fokus wraca z takiego elementu na pole w tym samym shadow root, skrypt strony shall wysłać `textFocus{active:true}` (L3).
- BUG-05: WHEN pole leży w otwartym shadow root wewnątrz innego otwartego shadow root, skrypt strony shall spełniać BUG-01 do BUG-04 (L3 i jsdom).
- BUG-06: WHILE klawiatura jest otwarta, PageRuntime shall nadawać `input-active` polu w shadow root i przywracać jego styl po zejściu z pola albo po `osk{active:false}`.
- BUG-07: WHEN strona ma driver Netflixa, PageRuntime shall obsługiwać zwykłe pola jak dotąd: `git diff` nie pokazuje zmian w `web/page/drivers/` ani w istniejących asercjach, a testy Netflixa są zielone.
- BUG-08: WHEN biegnie zestaw testów, nowe testy shall padać asercją bez poprawki i przechodzić z poprawką. Wyjątek: wiersze macierzy, które opisują zachowanie „jak dziś” (zwykłe pole → przycisk w shadow root, zamknięty shadow root), są zielone w obu stanach.

## Implementation Notes

Dev: 2026-12-27, ran on ALDER (płyta `B760 Pro RS/D4`, Windows 11 Home). Kod: commit `725f962b`.

**Czerwone przed poprawką (BUG-08).** Nowe testy na `24e0192d`, przed zmianą kodu produktu, log `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\2.13-dev-red.log`:

- `npx vitest run page/runtime/text-focus.test.ts page/runtime/bundle.dom.test.ts page/website/bundle.test.ts`: exit 1, 40 czerwonych, 92 zielone.
  - `text-focus.test.ts`, „watchTextFocus: open shadow DOM”, dla `outer root` i `nested root`: `entry from the empty page is one true, and isFieldActive sees the field` (`expected [] to deeply equal [ [ true ] ]`); `field to field is one fact: plain and back, and inside the root` (`expected [ [ true ], [ false ], [ true ], …(1) ] to deeply equal [ [ true ] ]`); `from a field to a button inside the root and back` (`expected [] to deeply equal [ [ true ], [ false ] ]`); `from a field of the root to a button of the page, and blur()`; `a first focus on a button of the root, then a field`; `input-active goes to the field of the root, keeps its own style, and comes off on each way out` (`expected '' to be 'important'`); `osk(true) over a focused field of the root styles it`; `window deactivation sends nothing and keeps the style, and blur() after it sends false`; `a field lost without focusout while the window is inactive sends false when the window gets its activation back`. Do tego `between the outer and the inner root: one fact for fields, false for a button`.
  - `website/bundle.test.ts`, `open shadow roots: the focus on … sends …`: 20 z 22 wierszy, np. `["a"]`: `expected [] to deeply equal [ { v: 1, type: 'textFocus', …(2) } ]`.
  - `bundle.dom.test.ts`, `usługa bez drivera: osk z wyrażenia hosta nadaje i zdejmuje input-active polu w shadow root`: `expected [] to deeply equal [ true ]`.
- `npx vitest run --config vitest.edge.config.ts page/edge/website.edge.test.ts` (po `npm run build:page`): exit 1, 5 czerwonych (`a field in an open shadow root is a field: …`), 7 zielonych. Asercja: `expected [ [ 'hello', …(1) ] ] to deeply equal [ [ 'hello', …(1) ], …(1) ]`.
- Zielone w obu stanach, bo opisują zachowanie „jak dziś”: zwykłe pole → przycisk w shadow root (wiersze `["plain","btn"]`, `["plain","deep"]` i `from a plain field to a button of the root is one false`) oraz `a closed shadow root stays as before: its field is no field`.

**Decyzje i pliki.**

- `web/page/runtime/text-focus.ts`: według „Design Notes”. `web/page/website/main.ts`: własny listener `focusin` zastąpiony parametrem `eachField`.
- `web/page/runtime/bundle.dom.test.ts`: lokalna funkcja `oskExpression` jednego testu stoi teraz na poziomie pliku, bo używają jej dwa testy. Asercje istniejących testów są bez zmian.
- Architektura: zdania w AD-7 (punkt o PageRuntime) i AD-31, rozszerzony wiersz „Deferred”. `deferred-work.md`: DW-600 `done`, nowy `DW-NEW-2.13-1`.
- Poprawki po przeglądzie: `11140476` (element z `tabindex` i shadow root, przeniesienie fokusu przez stronę w trakcie `focusin`, `raw-keys.ts`), `368712ed` (poprawiony test pułapki fokusu: pierwsza wersja przechodziła w jednym root, więc listener strony na `document` nie biegł).
- Test z prawdziwym kliknięciem nie powstał: AD-19 dopuszcza na fixture'ach tylko klawisze `Space`, `ArrowLeft`, `ArrowRight`, a `Input.dispatchMouseEvent` jest odrzucany.

## Plan Change Log

- 2026-12-27, przegląd kodu (trasa `patch`, bez pętli). „Design Notes” punkt 2 i 3 były niepełne. Element z shadow root, który sam dostaje fokus (`tabindex`), nie ma swojego root w ścieżce zdarzenia, więc `focusin` dodaje listenery także do `target.shadowRoot`, a `focusout` z takiego pola na ten element rozstrzyga od razu. Zamiast idempotentnej obsługi każde zdarzenie obsługuje tylko pierwszy listener, bo strona może przenieść fokus między `window` i rootem. `raw-keys.ts` bierze cel z `composedPath()` (poza „Code Map”, ta sama przyczyna).

## Review Triage Log

### 2026-12-27 — Review pass
- verdicts: 27 findings — high 0, medium 9, low 17, false 1, maybe-false 0
- findings:
  - `[medium]` `[patch]` (blind) Przejście z pola w shadow root na jego element z `tabindex` nie daje `false` — potwierdzone czerwonym testem jsdom i L3; `focusout` rozstrzyga od razu, gdy pole leży w shadow tree `relatedTarget`.
  - `[medium]` `[patch]` (blind) Wejście z takiego elementu na pole w jego root nie daje `true` — potwierdzone czerwonym testem jsdom i L3; `focusin` dodaje listenery także do `shadowRoot` samego celu.
  - `[low]` `[patch]` (blind) `raw-keys.ts` połyka klawisze nad polem w shadow root usługi z driverem — bezpośrednia poprawka: cel z `composedPath()`, z testem (czerwony przed poprawką).
  - `[low]` `[reject]` (blind) `baseline_revision` nie jest prawdziwym commitem — dotyczy tylko pliku planu; poprawione na `24e0192d610bc8e1af6f48dacd8a9a5dae4e5ddc`.
  - `[low]` `[reject]` (blind) Plan nie ma dowodów po poprawce i zadania są bez znaczników — dotyczy tylko pliku planu; zapisuje je Finalize.
  - `[low]` `[reject]` (blind) Zawężenie BUG-06 do PageRuntime nie ma wpisu `(auto)` w tickecie ani w epice — nie jest wadą kodu; ta sesja nie pisze do tych plików, punkt idzie do Leada w handoffie.
  - `[low]` `[patch]` (blind) DW-600 `done`, a część o `iframe` zostaje, i wiersz „Deferred” mówi tylko o zwykłym polu — zamknięcie jest zgodne z planem (`iframe` poza zakresem, decyzja Sofii); wiersz mówi teraz „z pola”.
  - `[low]` `[reject]` (blind) Przyjęte ryzyko (przerwany `blur` strony) jest tylko w planie — rzadki przypadek, „Gotowe” i Wstecz zamykają klawiaturę, zapis w „Design Notes” wystarcza.
  - `[low]` `[reject]` (blind) Żaden test nie przechodzi prawdziwym kliknięciem — AD-19 dopuszcza na fixture'ach tylko klawisze `Space`, `ArrowLeft`, `ArrowRight`, a klient odrzuca `Input.dispatchMouseEvent` (sprawdzone); zostaje jako ryzyko.
  - `[low]` `[patch]` (blind) Nazwa nowego testu w `bundle.dom.test.ts` po polsku — zmieniona na angielską.
  - `[medium]` `[patch]` (edge) Pole → własny element z `tabindex`: brak `false` — jak wyżej, ta sama poprawka.
  - `[medium]` `[patch]` (edge) Element z `tabindex` → pole w jego root: brak `true` — jak wyżej, ta sama poprawka.
  - `[medium]` `[patch]` (edge) Strona przenosi fokus w trakcie `focusin` i listener roota działa na starym celu — potwierdzone próbą jsdom poza repo: bez strażnika `[false, true]` (fałszywe `true` nad przyciskiem), ze strażnikiem `[false]`; pierwsza wersja testu padała z innego powodu (przejście w jednym root nie dochodzi do `document`) i została poprawiona. Każde zdarzenie obsługuje tylko pierwszy listener (`WeakSet`).
  - `[low]` `[reject]` (edge) Host `contenteditable` z shadow root i przyciskiem w środku — konstrukcja nierealna w użyciu, a zachowanie jest jak przed zmianą; poprawka zmieniałaby kolejność warunków dla zwykłych pól.
  - `[low]` `[reject]` (edge) `baseline_revision` — jak wyżej, poprawione.
  - `[medium]` `[patch]` (edge) Twierdzenie BUG-03 pada dla elementu z `tabindex` — jak wyżej.
  - `[medium]` `[patch]` (edge) Twierdzenie BUG-01 pada dla elementu z `tabindex` — jak wyżej.
  - `[low]` `[patch]` (verification-gap) Brak testu przywrócenia stylu, gdy stratę rozstrzyga następny `focusin` — dodany test w `text-focus.test.ts`.
  - `[medium]` `[patch]` (verification-gap) Element z `tabindex` psuje wykrywanie w obie strony — jak wyżej.
  - `[low]` `[patch]` (verification-gap) `raw-keys.ts` nie widzi pola w shadow root — jak wyżej.
  - `[medium]` `[patch]` (intent) BUG-03 dla własnego elementu z `tabindex` — jak wyżej.
  - `[low]` `[reject]` (intent) Odłożone `false` dotyczy też zwykłego pola przed elementem z shadow root — komunikaty są te same; wyjątkiem jest tylko przyjęte ryzyko z przerwanym `blur`.
  - `[false]` `[reject]` (intent) Testy sprawdzają komunikaty, a nie klawiaturę — host nie zmienia się i reaguje na te same `textFocus`; żywy punkt jest `not-applicable` z decyzji (`live checks off`).
  - `[low]` `[reject]` (intent) Testy ruszają fokus tylko programowo — jak wiersz o kliknięciu (AD-19).
  - `[low]` `[reject]` (intent) BUG-06 na bundlu ma jeden root — zagnieżdżenie i przejście na inne pole pokrywają testy obserwatora na tym samym kodzie, a bundle dowodzi tylko połączenia.
  - `[low]` `[reject]` (intent) Brak zapisu zielonych testów — dotyczy tylko pliku planu.
  - `[low]` `[reject]` (intent) `baseline_revision` — jak wyżej, poprawione.

## Design Notes

**Dowód przyczyny (ran on ALDER, 2026-12-27).** Etap planu uruchomił tymczasowe testy na `bc39de1c` w jsdom i w headless Edge na prawdziwym `website.js`. Bez poprawki 16 z 17 przejść padło, tak samo w obu środowiskach. Przykłady: `["a"]`: `expected [] to deeply equal [ true ]`; `["plain","a"]`: `expected [ true, false ] to deeply equal [ true, true ]`. Edge pokazał:
- `a → btn` w jednym root: `window` nie dostaje żadnego zdarzenia.
- `plain → a`: `focusout` ma `relatedTarget` = host, a `document.activeElement` to wtedy `body`. Pole docelowe jest znane dopiero w `focusin`.

Próbna poprawka dała 17/17 w jsdom i w Edge, a wszystkie istniejące testy `page/runtime`, `page/website`, `website.edge.test.ts`, `text-focus.test.ts` i `focus-rerender.test.ts` Netflixa oraz `typecheck` były zielone. Kod i testy próbne są cofnięte. Diff próby leży pomocniczo w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\2.13-plan-prototype.diff`; ten plan wystarcza bez niego.

**Obserwator:**
1. Prawdziwy cel to `event.composedPath?.()[0] ?? event.target`. Aktywny element to `document.activeElement` schodzący przez `shadowRoot?.activeElement`. Zamknięty root ma `shadowRoot === null`, więc zachowanie zostaje jak dziś.
2. `focusin` dodaje te same dwa listenery capture do każdego shadow root z `composedPath()`. Pierwsze wejście do root zawsze przechodzi przez zakres, w którym listener już stoi. `addEventListener` z tą samą funkcją niczego nie dubluje, więc nie ma rejestru rootów.
3. To samo zdarzenie może przejść przez `window` i przez root. Obsługa musi więc być idempotentna.
4. `focusout`, którego `relatedTarget` ma otwarty `shadowRoot`, nie rozstrzyga niczego. Ustawia `undecided`, a rozstrzyga następny `focusin`:

```ts
const decide = undecided;
undecided = false;
if (!isTextInput(target)) {
  if (decide) reconcile(); // sends `false` only when the active element is no field
  return;
}
```

`reconcile` tylko przy `undecided`, bo zwykłe pola mają działać bez żadnej zmiany (BUG-07). Nie używaj mikrozadania: przy kliknięciu użytkownika biegnie przed `focusin` i dałoby fałszywe `false`.

**`eachField`.** Czwarty parametr `watchTextFocus`, domyślnie `false`. Przy nowym celu (`target !== last`) i aktywnym polu obserwator zapomina wysłany fakt (`sent = false`), jak dziś robi `main.ts` przez `pageHidden()`. Reguła musi być w obserwatorze, bo tylko on słucha shadow rootów. Drugi zestaw listenerów w `main.ts` powtarzałby ten sam kod.

**BUG-06 a kafelek strony.** Host nie wysyła `osk` do kafelka `website` (AD-31), a ticket zakazuje nowych komunikatów. Styl nadaje więc wspólny obserwator w PageRuntime, który dostaje `osk`. Kafelek strony dalej nie ma stylu `input-active`. To jedyne odczytanie zgodne z „Must not change”.

**Przyjęte ryzyko.** Gdy skrypt strony w swoim `blur` przerwie przejście ze zwykłego pola do elementu z shadow root, `focusin` nie przyjdzie i `false` pójdzie dopiero przy następnej zmianie fokusu na element, który nie jest polem, albo przy powrocie aktywacji okna. Klawiatura zostaje wtedy otwarta, a użytkownik zamyka ją „Gotowe” albo Wstecz.

**Nazwa planu.** Plik kończy się na `-plan.md`, a nie na `-result.md` z briefu: tak każe nadpisanie `bmad-build-auto` (2026-12-23 (auto)), a `tools/release-manifest.ps1` czyta tylko `*-plan.md`.

## Verification

Maszyna planu: ALDER (płyta `B760 Pro RS/D4`, Windows 11 Home). Dev identyfikuje maszynę jeszcze raz. Etap planu nie uruchomił pełnego `npm test` ani `dotnet test`. W worktree są już `node_modules` i wygenerowane kontrakty (oba poza gitem).

**Commands** (w `web/`, w tej kolejności; pełne wyjście testów w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\2.13-dev-test-<k>.log`):
- Przed poprawką: `npx vitest run page/runtime/text-focus.test.ts page/runtime/bundle.dom.test.ts page/website/bundle.test.ts`, potem `npm run build:page` i `npx vitest run --config vitest.edge.config.ts page/edge/website.edge.test.ts` -- expected: nowe testy padają asercją, stare są zielone.
- `npm ci`, `npm run contracts`, `npm run typecheck` -- expected: kod wyjścia 0.
- `npm test` -- expected: wszystkie testy przechodzą, także `page/drivers/netflix/text-focus.test.ts`.
- `npm run build:shell`, `npm run test:edge` -- expected: wszystkie testy przechodzą, także nowe przypadki L3.
- `git diff --stat bc39de1c8f4b622cd9bf3cfb5b19b4adf13af0da -- web/page/drivers src` w katalogu głównym -- expected: brak zmian.
- `dotnet test --filter "Category!=Desktop"` w katalogu głównym -- expected: wszystkie testy przechodzą.
- `tools/run-gates.ps1 -Ref 2.13` w tle, z limitem co najmniej 90 min i bez `NO_COLOR` -- expected: `GATE PASS`.

**Zapis biegów dev (ran on ALDER, 2026-12-27).** Testy biegły pod mutexem bramki. Logi leżą w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`.

Przed poprawką i przed poprawkami z przeglądu (czerwone testy z założenia):

| Commit | Komenda (w `web/`) | Kod | Log |
|---|---|---|---|
| `24e0192d` z nowymi testami | `npx vitest run page/runtime/text-focus.test.ts page/runtime/bundle.dom.test.ts page/website/bundle.test.ts` | 1 (40 czerwonych) | `2.13-dev-red.log` |
| `24e0192d` z nowymi testami | `npm run build:page`; `npx vitest run --config vitest.edge.config.ts page/edge/website.edge.test.ts` | 0; 1 (5 czerwonych) | `2.13-dev-red.log` |
| `bc087400` z testami z przeglądu | `npx vitest run page/runtime/text-focus.test.ts page/runtime/raw-keys.test.ts` | 1 (5 czerwonych) | `2.13-dev-red2.log` |
| `bc087400` z testami z przeglądu | `npm run build:page`; `npx vitest run --config vitest.edge.config.ts page/edge/website.edge.test.ts` | 0; 1 (2 czerwone: element z `tabindex`, kliknięcie odrzucone przez AD-19) | `2.13-dev-red2.log` |

Komendy planu po poprawce:

| Komenda | `725f962b` (`2.13-dev-test-1.log`) | `11140476` (`2.13-dev-test-2.log`) |
|---|---|---|
| `npm ci` | 0 | 0 |
| `npm run contracts` | 0 | 0 |
| `npm run typecheck` | 0 | 0 |
| `npm test` | 0 (2806 z 2806) | 1 (2811 z 2812) |
| `npm run build:shell` | 0 | 0 |
| `npm run test:edge` | 0 (179 z 179) | 0 (180 z 180) |
| `git diff --stat bc39de1c8f4b622cd9bf3cfb5b19b4adf13af0da -- web/page/drivers src` | 0, brak zmian | 0, brak zmian |
| `dotnet test --filter "Category!=Desktop"` | 0 | 2 (7986 z 7987) |

Czerwone testy w biegu na `11140476`:

- `npm test`: `text-focus.test.ts`, `a page that moves the focus during a focusin leaves no stale fact` (`expected <div></div> to be <button></button>`). Wada testu, poprawiona w `368712ed`; potem `npm run typecheck` na `368712ed`: 0.
- `dotnet test`: `InstallScriptTests.An_install_without_DataRoot_writes_install_json_without_dataRoot_and_the_folders_in_the_default_data_root` (Windows PowerShell 5.1). Inny proces pisał w tym czasie do prawdziwego folderu danych: `DW-NEW-2.13-1`.

Bramka (zawiera `npm-test`, `npm-test-edge` i `dotnet-test`, wszystkie PASS):

- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.13`, bez `NO_COLOR`: kod 0, ostatnia linia `GATE PASS`, 24 kroki, suma 2542,9 s (ok. 42 min od mutexu do końca), `DOTNET-SDK version=10.0.402`. Kod z `368712ed` (HEAD `62f31a3a` różni się od niego tylko dokumentami). Log `2.13-dev-gate.log`, logi kroków w `2.13-gate\`.

Live (not-applicable: live checks off):
- Strona z polem w shadow DOM (np. `reddit.com`) jako kafelek na UM760, w Edge z oknem: ustaw fokus na polu szukania; klawiatura ma się otworzyć sama, a przejście z innego pola nie może jej zamknąć. `not-applicable`, powód `live checks off`; sprawdza to akceptacja epiki.
- Pole wyszukiwania Netflixa na UM760 (`tools/check-osk-netflix.ps1`): klawiatura otwiera się i zamyka jak dotąd. `not-applicable`, powód `live checks off`; dowodem są testy `text-focus` Netflixa i L3 na fixture'ach.

### Merge of master 2026-12-28

Etap dev #2, ran on ALDER (płyta `B760 Pro RS/D4`, Windows 11 Home), 2026-12-28.

**Commity merge.**

- `259f0ef7`: merge `master` `ab540ce3` do brancha. Jeden konflikt.
- `5fb0171f`: merge `master` `d1a7d881`. W czasie czekania na mutex `master` dostał 6 commitów z samymi dokumentami w `_bmad-output/`. Bez konfliktów.
- `c2a68663`: merge `master` `84b78192`, jeden wiersz w `.agents/skills/fp-lead-core/references/ticket-builds.md`. Bez konfliktów. Ten commit przyszedł po testach i nie zmienia `web/`.

**Konflikt.** `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: obie strony dopisały wpisy na końcu pliku. Wpisy `master` (DW-635 do DW-639) stoją bez zmian. Po nich stoją wpisy brancha `DW-NEW-2.13-1`, `-2` i `-3`. Rozwiązanie DW-600 (`done`) z brancha zostało. Nowych wpisów nie ma.

`web/page/edge/website.edge.test.ts` nie miał konfliktu: `master` nie zmienił tego pliku od `bc39de1c`. Przypadki brancha stoją bez zmian, a przypadki `master` z innych plików `web/page/edge/` przyszły z merge.

**Przegląd.** `bmad-review` nie biegł: plik konfliktów wymienia tylko plik w `_bmad-output/`.

**Sprawdzenia merge.** Przed commitem `259f0ef7` te komendy nie dały wyniku: `git diff --name-only --diff-filter=U`, `git diff --check` i `git grep` znaczników konfliktu w `deferred-work.md` (kod 1, brak trafień). Po `5fb0171f`: `git diff --check HEAD~1 HEAD`, kod 0.

**Komendy** na drzewie `5fb0171f`, w `web/`, pod mutexem bramki (od 07:13 do 07:23, po ok. 35 min czekania). Log: `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\2.13-dev-2-test-1.log`. Pierwszy wiersz logu podaje HEAD `259f0ef7` sprzed czekania. Testy ruszyły po commicie `5fb0171f`.

| Komenda | Commit | Kod | Wynik |
|---|---|---|---|
| `npm ci` | `5fb0171f` | 0 | |
| `npm run contracts` | `5fb0171f` | 0 | |
| `npm run typecheck` | `5fb0171f` | 0 | |
| `npm test` | `5fb0171f` | 0 | 2930 z 2930 |
| `npm run build:shell` | `5fb0171f` | 0 | |
| `npm run test:edge` | `5fb0171f` | 0 | 195 z 195 |
| `git diff --stat master HEAD -- web/page/drivers src tests tools` (w katalogu głównym) | `5fb0171f` | 0 | brak zmian |

- Żaden test nie był czerwony.
- `dotnet test` nie biegł: branch zmienia tylko `web/` i dokumenty.
- Pełna bramka nie biegła: biegnie przy scaleniu.
- Punkty żywe: `not-applicable`, powód `live checks off`.

### Merge of master 2026-12-28 (2)

Commit merge: `ef561d88` (`master` `49f9bbe0`, backlog-65), ran on ALDER. Ticket Lead scalił sam, bez sesji etapu: konflikt tylko w `deferred-work.md`, a Epic Lead oznaczył go jako pilny. Obie strony zostały: wpisy `master` (DW-640 do DW-643), po nich `DW-NEW-2.13-1..3`. Brak znaczników konfliktu, `git diff --check` kod 0. Przegląd i testy nie biegły (konflikt tylko w `.md`); dowodzi bramka scalenia.

## Auto Run Result

Status: built

Ticket 2.13 na ALDER (płyta `B760 Pro RS/D4`, Windows 11 Home), 2026-12-27.

**Zmiana.** Pole tekstowe w otwartym shadow DOM, także zagnieżdżonym, otwiera klawiaturę, a przejście do niego i z niego nie zamyka jej i nie zostawia otwartej nad innym elementem. Zwykłe pola działają jak dotąd.

**Pliki.**

- `web/page/runtime/text-focus.ts`: cel z `composedPath()`, `activeElement` przez otwarte shadow rooty, listenery w rootach, parametr `eachField`.
- `web/page/website/main.ts`: korzysta z `eachField` zamiast własnego listenera.
- `web/page/runtime/raw-keys.ts`: klawisze nad polem w shadow root przechodzą.
- Testy: `text-focus.test.ts`, `raw-keys.test.ts`, `bundle.dom.test.ts`, `website/bundle.test.ts`, `edge/website.edge.test.ts`.
- Architektura (AD-7, AD-31, „Deferred”) i `deferred-work.md` (DW-600 `done`, `DW-NEW-2.13-1`).

**Przegląd** (thorough, 4 soczewki, 27 wierszy). Poprawione: medium 3 (przejście z pola na jego element z `tabindex`; wejście z takiego elementu na pole; fałszywe `true` po przeniesieniu fokusu przez stronę), low 4 (`raw-keys.ts`, wiersz „Deferred”, test przywrócenia stylu, angielska nazwa testu). Odłożone: `DW-NEW-2.13-1` (czerwony `InstallScriptTests` przy równoległym zapisie, poza tą zmianą); z przeglądu nic. Odrzucone, z powodem w „Review Triage Log”: AD-19 nie pozwala na test z kliknięciem (2 wiersze); wiersze tylko o pliku planu (6); brak `(auto)` w tickecie dla BUG-06; przyjęte ryzyko z przerwanym `blur` (2); host `contenteditable`; testy sprawdzają komunikaty, nie klawiaturę; BUG-06 na bundlu z jednym rootem.

**Zalecenie dodatkowego przeglądu: `true`** (co najmniej dwie poprawki medium). Niesprawdzone ryzyko:

- Trzy strażniki dodane po przeglądzie (listenery w root samego celu, test „pole leży w tym elemencie”, obsługa zdarzenia tylko przez pierwszy listener) nie przeszły przez żadną soczewkę.
- Żaden test nie przenosi fokusu kliknięciem ani klawiszem Tab użytkownika (AD-19); wszystkie używają `focus()` i `blur()`.

**Weryfikacja.** Bramka `-Ref 2.13`: `GATE PASS`. Szczegóły i czerwone testy po drodze w `## Verification`. Punkty żywe: `not-applicable`, powód `live checks off`.

**Ryzyka, które zostają.**

- Pole w `iframe` i w zamkniętym shadow DOM działa jak dotąd, z przyciskiem „Klawiatura”.
- Gdy skrypt strony w `blur` przerwie przejście ze zwykłego pola do elementu z shadow root, `false` pójdzie dopiero przy następnej zmianie fokusu („Design Notes”, „Przyjęte ryzyko”).
- Nikt nie sprawdził prawdziwej strony z komponentami (np. `reddit.com`): należy do akceptacji epiki na UM760.

## Independent review

Przegląd `bmad-review` diffu `bc39de1c..b5caff33` (bez pliku planu), 2026-12-27/28, ran on ALDER (płyta `B760 Pro RS/D4`, Windows 11 Home). Soczewki: adversarial (12), edge-case-hunter (8), verification-gap (4). Soczewki redakcyjne nie dotyczą kodu. Razem 24 wiersze: 20 poprawionych, 4 odłożone, 0 odrzuconych.

**Strażniki z `11140476`.** Listenery w roocie samego celu i test „pole leży w tym elemencie” mają testy, które padają bez nich (mutacje soczewki verification-gap). Obsługa zdarzenia tylko przez pierwszy listener miała test dla `focusin`, ale nie dla `focusout`. Strażnik nie wystarczał też, gdy listener komponentu stoi w jego roocie przed naszym: zob. wiersze 2 i 3.

### Triage

| # | Soczewka | Waga | Decyzja | Znalezisko i powód |
|---|---|---|---|---|
| 1 | adversarial, edge (3 wiersze) | medium | patch | Strona w `blur` ukrywa albo usuwa element z shadow root, do którego idzie fokus. `focusin` nie przychodzi, więc `false` nie szło, a następny fokus na tym samym polu też nic nie dawał. To była regresja względem `bc39de1c`, także dla zwykłego pola (BUG-07). Teraz czekanie kończy timer 0 ms. |
| 2 | edge | medium | patch | Komponent przenosi fokus w `focusin` listenerem swojego roota, który stoi przed naszym: szło fałszywe `true` nad przyciskiem. Zdarzenie, którego cel w shadow root nie jest już aktywny, jest teraz pomijane. |
| 3 | edge | medium | patch | To samo w `focusout`, na inne pole: szło fałszywe `false` nad polem. `focusout` pola z shadow root nic nie wysyła, gdy aktywne jest już inne pole. |
| 4 | adversarial, edge | low | patch | Element `contenteditable` z otwartym rootem i przyciskiem w środku: brak `false`. Przegląd budowy odrzucił to jako nierealne. Poprawka zmienia tylko cel z otwartym `shadowRoot`, więc zwykłe pola działają bez zmian. |
| 5 | adversarial | low | patch | Fokus idzie z takiego elementu do przycisku w jego własnym roocie: brak `false`. Rozstrzyga następny `focusin`. |
| 6 | adversarial, verification-gap | low | patch | Reguła „bez mikrozadania” nie miała testu. Doszedł test jsdom i test L3 z komendą CDP `DOM.focus`: skrypt strony wtedy nie biegnie, więc mikrozadania biegną między `focusout` i `focusin`, jak przy kliknięciu. To nie jest `Input.*`, więc AD-19 obowiązuje bez zmian. |
| 7 | adversarial, verification-gap | low | patch | Brak testu powrotu aktywacji okna na to samo pole w shadow root przy `eachField`. Dodany w `website/bundle.test.ts`. Wariant z fokusem przeniesionym w nieaktywnym oknie nie powstał: tę ścieżkę pokrywa test `reconcile`. |
| 8 | adversarial, verification-gap | low | patch | Brak testu przeniesienia fokusu przez stronę w `focusout`. Dodany. |
| 9 | verification-gap | low | patch | Brak testu strony z `<form name="host">`, na której uproszczony warunek dałby pętlę bez końca. Dodany. |
| 10 | adversarial | low | patch | `raw-keys.ts`: brak przypadku przycisku w shadow root i zagnieżdżonego roota. Dodane. |
| 11 | adversarial | low | patch | L3 bez mniej typowych układów. Dodane: ukryty host, edytowalny host, pole w slocie, `delegatesFocus`. |
| 12 | adversarial | low | patch | AD-7 i komentarz nagłówka mówiły bez granic, że rozstrzyga następny `focusin` i że strona nie zatrzyma listenera. Poprawione; DW-600 odsyła do DW-NEW-2.13-2. |
| 13 | adversarial, edge (razem 4 wiersze) | low | defer | Root dodany po fokusie i root, który zatrzymuje zdarzenia: DW-NEW-2.13-2. Przed ticketem też nie działały, a klawiaturę otwiera przycisk „Klawiatura”. |
| 14 | adversarial | medium | patch / defer | Strona w `blur` przenosi fokus na inne pole: fałszywe `false`. Dla pola w shadow root poprawione razem z wierszem 3. Dla zwykłego pola wada istniała wcześniej, a zwykłe pola mają działać bez zmian: DW-NEW-2.13-3. |

„Przyjęte ryzyko” z „Design Notes” i drugi punkt „Ryzyka, które zostają” już nie obowiązują: naprawia je wiersz 1.

### Weryfikacja

Logi leżą w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`.

- **Nowe testy bez poprawki** (kod `b5caff33`, `2.13-review-test-1.log`): 4 czerwone w `text-focus.test.ts` (`a component that moves the focus in its own root during a focusin, to the button, leaves no stale fact`; to samo `during a focusout, to the second`; `a move into a root that the page breaks off, so no focusin follows, is still a loss`; `an editable element with a root: a button inside the root is no field`) i 2 w `website.edge.test.ts` (`a host that the page hides on blur gets no focusin`; `an editable host with a button in its root`). Pozostałe nowe testy pilnują zachowania, które już działało.
- **Pierwszy bieg z poprawką** (ten sam log): czerwone te same dwa testy edytowalnego hosta. Wada kroków testu: przejście z przycisku na jego własny edytowalny host nie daje w Chromium żadnego zdarzenia (granica w DW-NEW-2.13-2). Kroki poprawione.
- **Drugi bieg** (`2.13-review-test-2.log`, kod z `c34442fc`): `typecheck` 0, 816 z 816, L3 kafelka strony 18 z 18.
- **`verify` ticketu** na `54bcb336`, pod mutexem bramki (`2.13-review-test-3.log`), wszystkie kody wyjścia 0: `npm ci`, `npm run contracts`, `npm run typecheck`, `npm test` (2821 z 2821), `npm run build:shell`, `npm run test:edge` (185 z 185), `dotnet test --filter "Category!=Desktop"`. Żaden test nie był czerwony.
- **Samotest bramki**: Windows PowerShell 5.1 i pwsh 7, oba kod 0 i `SELFTEST PASS (55 cases)` (`2.13-review-selftest-51.log`, `2.13-review-selftest-7.log`).
- **Bramka**: nie biegła w tym przeglądzie. Decyzja użytkownika z 2026-12-28 (master `83e6fce9`): pełna bramka biegnie tylko przy scaleniu. Ticket Lead zatrzymał bieg `-Ref 2.13`, gdy czekał na mutex, więc żaden krok nie ruszył i nie jest to czerwony bieg. Resztę dowodzi bramka scalenia. Kod nie zmienił się od zielonego biegu na `54bcb336`; późniejsze commity zmieniają tylko ten plan. Zielona bramka dev z `368712ed` nie obejmuje poprawek z `c34442fc`.
- Punkty żywe: `not-applicable`, powód `live checks off`.
