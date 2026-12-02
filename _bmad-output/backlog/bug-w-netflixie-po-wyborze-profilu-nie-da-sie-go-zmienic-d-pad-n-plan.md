---
title: 'W Netflixie po wyborze profilu nie da się go zmienić (D-pad nie dochodzi do ikonki profilu, Back wraca do Home)'
type: bugfix
ticket: '26'
created: '2026-12-02'
status: ready-for-dev
baseline_revision: ''
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** Po wyborze profilu pilot nie ma drogi do zmiany profilu. Ikona profilu (`navigation+profile-menu+trigger`) nie jest celem rzędu nagłówka (`HEADER_ITEMS` w `driver.ts`), a Back na `browse` wraca do Home MediaStation, bo `browse` to `root`.

**Approach:** Ikona profilu staje się ostatnim celem rzędu nagłówka. OK na niej nie klika ikony, tylko woła istniejące `DriverApi.navigate('/ProfilesGate')` i zwraca `header`. Dalej działa obecny ekran `profiles`. Reguła Back zostaje bez zmian (AD-6, „Nagłówek i wyszukiwarka” → „Zmiana profilu”, „Reguła Back”; commit 921cc30).

## Boundaries & Constraints

**Always:** Ikona profilu jest celem tylko wtedy, gdy nie ma `visibility: hidden` (ten sam filtr co dla reszty nagłówka). OK na ikonie profilu: dokładnie jedno `navigate('/ProfilesGate')`, zero `click()` i zero zdarzeń wskaźnika na ikonie, wynik `header`. Back na `browse` i `profiles` daje `false`. Adres bramki to stała drivera.

**Never:** Nowy komunikat protokołu, metoda CDP, zaufany klawisz, nowa wartość `PageActionTarget` albo zmiana kontraktu. Klik, najechanie ani otwarcie menu profilu. Cele w popupie menu profilu, osobny skrót, zarządzanie profilami, profil dzieci. Zmiana celów logo, dzwonka, profilu dzieci i `submit`. Zmiana Back na `watch`, `search`, `title`, `modal`, ukrywania kursora i skrótów D-pad poza nagłówkiem. Zmiana plików backlog-27 (`src/MediaStation.App`, `web/shell`, `tools/check-osk-netflix.ps1`), architektury, UX i specyfikacji.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Droga do ikony | `/browse`, nagłówek z ikoną wyszukiwania, profilem dzieci, dzwonkiem i ikoną profilu (w tej kolejności dokumentu), pole zamknięte; ring na ikonie wyszukiwania | → stawia ring na ikonie profilu; kolejne → zostawia ring (krawędź); ← wraca na ikonę wyszukiwania | Bez błędu |
| OK na ikonie profilu | ring na ikonie profilu, `/browse` albo `/search` | `actionResult` `header`, `location.assign('/ProfilesGate')` raz, brak `click`, `pointer*`/`mouse*` na ikonie | Bez błędu |
| Pole otwarte | pole wyszukiwania widoczne, ikona wyszukiwania ukryta | → z pola daje ring na ikonie profilu, ← z ikony profilu wraca na pole | Bez błędu |
| Ikona ukryta | ikona profilu z `visibility: hidden` | nie jest celem; → z ikony wyszukiwania zostaje na niej | Bez błędu |
| Brak ikony | nagłówek bez ikony profilu (fixture'y jak dziś) | zachowanie nagłówka jak przed zmianą | Bez błędu |
| Back na `browse` | ring na ikonie profilu, Back | `handled:false`, bez kliku i nawigacji | Bez błędu |
| Bramka | `profiles`, Back | `handled:false` (bez zmian) | Bez błędu |

</intent-contract>

## Code Map

- `web/page/drivers/netflix/driver.ts:46-47` -- `HEADER_ITEMS` i komentarz listy dozwolonej. Dodać selektor `[data-uia="navigation+profile-menu+trigger"]` jako ostatni człon listy; `querySelectorAll` daje kolejność dokumentu, a ikona profilu jest w DOM Netflixa po polu wyszukiwania, więc silnik (`focus.ts` `sideways`, ruch po indeksie w `row.items`) ma ją na końcu rzędu.
- `web/page/drivers/netflix/driver.ts:257-263` -- `headerRows`: filtr `visibility` obejmie nową pozycję sam. Bez zmian.
- `web/page/drivers/netflix/driver.ts:570` -- `onAction(key, { document, focus, trustedKey }, repeat)`: dodać `navigate` do destrukturyzacji `DriverApi`.
- `web/page/drivers/netflix/driver.ts:640-658` -- gałąź OK z ringiem poza `watch`. Przed `clickTarget`/`focused.click()` (po gałęzi `FIELD`): gdy `focused` pasuje do selektora ikony profilu, `navigate(PROFILES_GATE_PATH)` i `return 'header'`, bez kliku.
- `web/page/drivers/netflix/driver.ts:1-5` -- komentarz modułu (OK klika element z fokusem): dopisać wyjątek ikony profilu (po angielsku).
- `web/page/drivers/netflix/driver.ts:93-102, 765-767` -- `SCREENS` i `onBack`: bez zmian (`browse`, `profiles` zostają `root`).
- `web/page/runtime/driver.ts:14` -- `DriverApi.navigate(path)`; `web/page/runtime/runtime.ts:95` -- implementacja `win.location.assign(path)`. Tylko do odczytu.
- `web/page/drivers/netflix/focus-header.test.ts:18` -- `FORBIDDEN`: usunąć `navigation+profile-menu+trigger`. `:246-260` -- test zakazanych celów (wzór wstawiania elementu do `nav` z `stub(rect)` i `scrollIntoView = vi.fn()`). `:122-126` `startOn` używa prawdziwego `window`, więc `location.assign` nie da się tu podsłuchać.
- `web/page/drivers/netflix/back.test.ts:74-98` -- `testWindow()`: Proxy okna z podstawionym `location.assign`/`history`; wzór do przechwycenia `navigate` w nowym teście. `:158-170` -- obecny test `root` (`browse`, `profiles` → `handled:false`).
- `web/page/drivers/netflix/action-target.test.ts:79-80` -- `targets()`: wzór odczytu `actionResult` z wiadomości wysłanych przez binding; `:259-290` wzór asercji `header`. Tylko do odczytu.
- `web/page/drivers/netflix/fixtures/browse.html`, `search.html` -- nie mają ikony profilu, dzwonka ani profilu dzieci. Bez zmian (decyzja 1).

## Tasks & Acceptance

**Execution:**
- [ ] `web/page/drivers/netflix/focus-header.test.ts` -- najpierw testy (mają paść na starej logice asercją): usunąć ikonę profilu z `FORBIDDEN`; dodać `describe` „ikona profilu”, który wstawia do `nav` po ikonie wyszukiwania elementy w kolejności dokumentu Netflixa: `navigation+actions+kids`, `notification-bell`, `navigation+profile-menu+trigger` (`button`, `stub` z `rect` x > 1619 w widoku, `scrollIntoView = vi.fn()`), i startuje runtime na oknie z podstawionym `location.assign = vi.fn()` (wzór `testWindow()` z `back.test.ts`). Przypadki: wiersze 1–5 macierzy I/O dla `/browse`, plus OK na ikonie profilu na `/search`. W teście OK: `press('ok')` zwraca `handled`, ostatnia wiadomość `actionResult` ma `target: 'header'` (binding `window.__msBridge` zbiera wysłane wiadomości do `sent`, a `targets()` czyta je jak w `action-target.test.ts:79-80`), `assign` wywołane dokładnie raz z `'/ProfilesGate'`, lista `clicks` pusta, a podsłuchy `pointerover`, `pointerenter`, `pointerdown`, `mouseover`, `mouseenter`, `mousedown`, `click` na ikonie nie dostały nic. Każda asercja ma komunikat (`expect(x, 'opis').…`). -- AC 1, 3, 4; dowód „pada na starej logice”.
- [ ] `web/page/drivers/netflix/focus-header.test.ts` (ten sam `describe`) -- wiersz 6 macierzy: ring na ikonie profilu na `/browse`, wiadomość `back` przez `runtime.deliver` (wzór `back()` z `back.test.ts:119-125`) → odpowiedź `backResult` z `handled:false`, `assign` i `history.back` (podstawione w Proxy okna) niewywołane, `clicks` puste. Tu, a nie w `back.test.ts`, bo układ nagłówka (`layout()`) jest tylko w tym pliku. -- AC 2.
- [ ] `web/page/drivers/netflix/back.test.ts` -- bez zmian: test `root` (`:158-170`) już pilnuje `handled:false` dla `browse` i `profiles` (wiersz 7 macierzy). Musi zostać zielony. -- AC 2.
- [ ] `web/page/drivers/netflix/driver.ts` -- stałe `PROFILE = '[data-uia="navigation+profile-menu+trigger"]'` i `PROFILES_GATE_PATH = '/ProfilesGate'` (komentarz po angielsku: dlaczego bez kliku, pomiar 2026-10-31, AD-6); `PROFILE` na końcu `HEADER_ITEMS`; komentarz listy dozwolonej po angielsku bez „menu profilu”; `navigate` w `onAction`; gałąź OK na `PROFILE` przed klikiem, zwraca `'header'`; komentarz modułu. -- poprawka.
- [ ] Uruchomić komendy z `## Verification` i zapisać w `## Implementation Notes` każdą komendę, kod wyjścia, commit i ścieżkę logu; dla testów sprzed poprawki nazwy czerwonych testów i komunikaty asercji.

**Acceptance Criteria:**
- Given `/browse` po wyborze profilu z ikoną profilu w nagłówku, when użytkownik idzie ↑ do nagłówka, → do ikony profilu i wciska OK, then strona dostaje `location.assign('/ProfilesGate')` raz, ikona nie dostaje kliku ani zdarzeń wskaźnika, a `actionResult` to `header`.
- Given `browse` albo `profiles`, when użytkownik wciska Back, then odpowiedź `backResult` ma `handled:false` i nie ma nawigacji ani kliku.
- Given fixture'y `browse`, `search`, `title`, `modal`, `watch` i cały zestaw `npm test`, when biegną testy, then wszystkie przechodzą, a logo, dzwonek, profil dzieci i `submit` dalej nie dostają ringu.
- Given kod sprzed poprawki (`baseline_revision`) z nowymi testami, when biegnie `npx vitest run page/drivers/netflix/focus-header.test.ts`, then nowe testy padają asercją z komunikatem (nie błędem kompilacji ani `typecheck`), a po poprawce przechodzą.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

Decyzje planu (2026-12-02, plan na ALDER):

1. Test wstawia ikonę profilu (oraz dzwonek i profil dzieci przed nią) do `nav` w DOM testu, jak istniejący test zakazanych celów; pliki fixture'ów zostają bez zmian, bo to oczyszczone zrzuty pomiaru, a ręczny element udawałby pomiar. Tak rozumiem „dodaje ikonę do fixture'a nagłówka, jeśli jej tam nie ma” z AD-6. (auto)
2. Selektor ikony bez typu elementu, tylko `data-uia`, bo pomiar daje tylko tę nazwę. (auto)
3. `navigate` w `focus-header.test.ts` przechwytuje Proxy okna z podstawionym `location.assign`, jak `testWindow()` w `back.test.ts`; jsdom nie nawiguje, a prawdziwego `location.assign` nie da się podmienić. Bez zmiany `runtime.ts`. (auto)
4. Po OK na ikonie profilu ring zostaje na ikonie: nowy dokument i tak zastąpi stronę, a gdy przejście się opóźni, kolejne OK woła `navigate` jeszcze raz, bez kliku. (auto)
5. Wzór gałęzi OK:

```ts
if (focused.matches(PROFILE)) {
  // Click or hover opens the profile menu, a popup without targets (AD-6).
  navigate(PROFILES_GATE_PATH);
  return 'header';
}
```

## Verification

Maszyna: ALDER (`B760 Pro RS/D4`). Pełne wyjście każdego pełnego przebiegu testów do `%TEMP%\mediastation-briefs\backlog-26-dev-test-<k>.log`; ścieżka i nazwy czerwonych testów idą do `## Implementation Notes`.

**Commands:**
- `npm ci` (w `web/`; worktree nie ma `node_modules`) -- expected: exit 0
- `npm run contracts` (w `web/`) -- expected: exit 0
- `npm run typecheck` (w `web/`) -- expected: exit 0
- `npx vitest run page/drivers/netflix/focus-header.test.ts page/drivers/netflix/back.test.ts` (w `web/`, najpierw z nowymi testami na starym `driver.ts`) -- expected: przed poprawką nowe testy ikony profilu czerwone z komunikatem asercji, reszta zielona; po poprawce wszystkie zielone
- `npm test` (w `web/`) -- expected: exit 0, wszystkie zielone
- `npm run build:page` (w `web/`) -- expected: exit 0, bundle zbudowany
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` (w katalogu głównym, raz) -- expected: exit 0, wszystkie zielone

**Live (not-applicable: live checks off):**
- Bramka „Kto ogląda?” po `location.assign('/ProfilesGate')` na prawdziwym Netflixie (UM760) -- `not-applicable`, powód `live checks off`; część odbioru na UM760 (gdy bramki nie ma: nowy bilet z adresem `/profiles`).
- Obecność i kolejność ikony `navigation+profile-menu+trigger` w nagłówku bieżącego Netflixa -- `not-applicable`, powód `live checks off`; część odbioru na UM760.
- Back z bramki otwartej z nagłówka wraca Home MediaStation w działającej aplikacji -- `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: ready-for-dev (halt po planowaniu, zgodnie z wywołaniem `backlog-26 full. Halt after planning.`). Plan na ALDER, baza `76ea0bed01d037c0f1f2ceacc7285e86101c1491`. Planowanie nie uruchamiało testów ani buildów; brak logów testów z tego etapu. Live checks off: wszystkie pozycje live `not-applicable`.
