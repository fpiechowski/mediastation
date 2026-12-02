---
title: 'W Netflixie po wyborze profilu nie da się go zmienić (D-pad nie dochodzi do ikonki profilu, Back wraca do Home)'
type: bugfix
ticket: '26'
created: '2026-12-02'
status: built
baseline_revision: '0edadb400f9a5bd11bbd95faea5081642c9456e3'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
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
- [x] `web/page/drivers/netflix/focus-header.test.ts` -- najpierw testy (mają paść na starej logice asercją): usunąć ikonę profilu z `FORBIDDEN`; dodać `describe` „ikona profilu”, który wstawia do `nav` po ikonie wyszukiwania elementy w kolejności dokumentu Netflixa: `navigation+actions+kids`, `notification-bell`, `navigation+profile-menu+trigger` (`button`, `stub` z `rect` x > 1619 w widoku, `scrollIntoView = vi.fn()`), i startuje runtime na oknie z podstawionym `location.assign = vi.fn()` (wzór `testWindow()` z `back.test.ts`). Przypadki: wiersze 1–5 macierzy I/O dla `/browse`, plus OK na ikonie profilu na `/search`. W teście OK: `press('ok')` zwraca `handled`, ostatnia wiadomość `actionResult` ma `target: 'header'` (binding `window.__msBridge` zbiera wysłane wiadomości do `sent`, a `targets()` czyta je jak w `action-target.test.ts:79-80`), `assign` wywołane dokładnie raz z `'/ProfilesGate'`, lista `clicks` pusta, a podsłuchy `pointerover`, `pointerenter`, `pointerdown`, `mouseover`, `mouseenter`, `mousedown`, `click` na ikonie nie dostały nic. Każda asercja ma komunikat (`expect(x, 'opis').…`). -- AC 1, 3, 4; dowód „pada na starej logice”.
- [x] `web/page/drivers/netflix/focus-header.test.ts` (ten sam `describe`) -- wiersz 6 macierzy: ring na ikonie profilu na `/browse`, wiadomość `back` przez `runtime.deliver` (wzór `back()` z `back.test.ts:119-125`) → odpowiedź `backResult` z `handled:false`, `assign` i `history.back` (podstawione w Proxy okna) niewywołane, `clicks` puste. Tu, a nie w `back.test.ts`, bo układ nagłówka (`layout()`) jest tylko w tym pliku. -- AC 2.
- [x] `web/page/drivers/netflix/back.test.ts` -- bez zmian: test `root` (`:158-170`) już pilnuje `handled:false` dla `browse` i `profiles` (wiersz 7 macierzy). Musi zostać zielony. -- AC 2.
- [x] `web/page/drivers/netflix/driver.ts` -- stałe `PROFILE = '[data-uia="navigation+profile-menu+trigger"]'` i `PROFILES_GATE_PATH = '/ProfilesGate'` (komentarz po angielsku: dlaczego bez kliku, pomiar 2026-10-31, AD-6); `PROFILE` na końcu `HEADER_ITEMS`; komentarz listy dozwolonej po angielsku bez „menu profilu”; `navigate` w `onAction`; gałąź OK na `PROFILE` przed klikiem, zwraca `'header'`; komentarz modułu. -- poprawka.
- [x] Uruchomić komendy z `## Verification` i zapisać w `## Implementation Notes` każdą komendę, kod wyjścia, commit i ścieżkę logu; dla testów sprzed poprawki nazwy czerwonych testów i komunikaty asercji.

**Acceptance Criteria:**
- Given `/browse` po wyborze profilu z ikoną profilu w nagłówku, when użytkownik idzie ↑ do nagłówka, → do ikony profilu i wciska OK, then strona dostaje `location.assign('/ProfilesGate')` raz, ikona nie dostaje kliku ani zdarzeń wskaźnika, a `actionResult` to `header`.
- Given `browse` albo `profiles`, when użytkownik wciska Back, then odpowiedź `backResult` ma `handled:false` i nie ma nawigacji ani kliku.
- Given fixture'y `browse`, `search`, `title`, `modal`, `watch` i cały zestaw `npm test`, when biegną testy, then wszystkie przechodzą, a logo, dzwonek, profil dzieci i `submit` dalej nie dostają ringu.
- Given kod sprzed poprawki (`baseline_revision`) z nowymi testami, when biegnie `npx vitest run page/drivers/netflix/focus-header.test.ts`, then nowe testy padają asercją z komunikatem (nie błędem kompilacji ani `typecheck`), a po poprawce przechodzą.

## Implementation Notes

Maszyna: ALDER. Baza `0edadb400f9a5bd11bbd95faea5081642c9456e3` (`baseline_revision`, commit planu). Commity: `f1aaa34a7b0dc6971dbf35e53da3d899feef6ec4` (poprawka i testy) i `1a7468c33c04e8439b37d5b076df254e57381bc3` (poprawki po przeglądzie). Sprawdzenie bazy z briefu: `git merge-base --is-ancestor 76ea0bed01d037c0f1f2ceacc7285e86101c1491 HEAD` → exit 0.

**Pliki:**
- `web/page/drivers/netflix/focus-header.test.ts` -- ikona profilu usunięta z `FORBIDDEN`; nowy `describe` „profile icon in the header” (`/browse`: 8 testów, `/browse` bez ikony profilu: 1 test, `/search`: 1 test; po przeglądzie nazwy testów, komunikaty i komentarze są po angielsku, zgodnie z `languages.toml`). Okno testu to Proxy z podstawionym `location.assign` i `history.back` (wzór `testWindow()` z `back.test.ts`); ikona, dzwonek i profil dzieci są dodane do `nav` w kolejności dokumentu Netflixa, fixture'y bez zmian (decyzja 1). Każda asercja ma komunikat.
- `web/page/drivers/netflix/driver.ts` -- stałe `PROFILE` i `PROFILES_GATE_PATH`; `PROFILE` na końcu `HEADER_ITEMS`; `navigate` w `onAction`; gałąź OK na `PROFILE` przed klikiem zwraca `header`; komentarze po angielsku (moduł, lista dozwolona).
- `back.test.ts`, `SCREENS`, `onBack` -- bez zmian (wiersz 7 macierzy pilnuje test `root`, zielony).

**Decyzje:**
- (auto, 2026-12-02) Wiersz „Brak ikony” (macierz I/O) ma własny test `/browse without the profile icon` (dodany po przeglądzie); wcześniej miały go tylko istniejące testy na fixture'ach, które przechodziły też przed poprawką.
- (auto, 2026-12-02) Pomocnik `walkRightTo` ma limit 14 klawiszy i komunikat asercji; istniejący `rightUntil` zostaje bez zmian.

**Przed poprawką** (nazwy testów z pierwszej, polskiej wersji; po przeglądzie testy mają angielskie nazwy, a komunikaty asercji angielskie odpowiedniki. Nowe testy na starym `driver.ts`, log `%TEMP%\mediastation-briefs\backlog-26-dev-test-0.log`, `npx vitest run page/drivers/netflix/focus-header.test.ts page/drivers/netflix/back.test.ts`, exit 1, 8 czerwonych, 86 zielonych; wszystkie z komunikatem asercji, nie błędem kompilacji):
- `→ z ikony wyszukiwania daje ring na ikonie profilu, kolejne → zostawia ring, ← wraca…` -- „→ z ikony wyszukiwania stawia ring na ikonie profilu: expected [ 'navigation+actions+search+icon' ] to deeply equal [ 'navigation+profile-menu+trigger' ]”
- `profil dzieci, dzwonek i logo dalej nie dostają ringu…` -- „ikona profilu dostała ring: expected false to be true”
- `OK na ikonie profilu: location.assign raz…` (`/browse`), `kolejne OK na ikonie profilu…`, `ring na ikonie profilu nie daje fokusu DOM`, `Back z ringiem na ikonie profilu…` -- „ring po → stoi na: ikona profilu: expected [ 'navigation+actions+search+icon' ] to deeply equal [ 'navigation+profile-menu+trigger' ]”
- `pole otwarte: → z pola daje ring na ikonie profilu…` -- „→ z pola stawia ring na ikonie profilu: expected [ 'navigation+actions+search+input' ] to deeply equal [ 'navigation+profile-menu+trigger' ]”
- `/search › OK na ikonie profilu…` -- ta sama asercja „ring po → stoi na: ikona profilu”.
- Zielony przed poprawką, jak oczekiwano: `ikona profilu z visibility: hidden nie jest celem`.

**Po poprawce** (ALDER). Pierwszy przebieg na `f1aaa34`, drugi (po poprawkach z przeglądu, zmiany tylko w testach i komentarzach) na `1a7468c`:

| Komenda | Commit | Exit | Wynik | Log |
|---|---|---|---|---|
| `npm ci` (`web/`) | `0edadb4` + zmiany | 0 | 0 vulnerabilities | -- |
| `npm run contracts` | `f1aaa34` | 0 | -- | `backlog-26-dev-contracts.log` |
| `npm run typecheck` | `f1aaa34` | 0 | -- | `backlog-26-dev-typecheck.log` |
| `npx vitest run page/drivers/netflix/focus-header.test.ts page/drivers/netflix/back.test.ts` | `f1aaa34` | 0 | 2 pliki, 94 testy zielone | `backlog-26-dev-test-1.log` |
| `npm test` | `f1aaa34` | 0 | 61 plików, 2442 testy zielone, 0 czerwonych | `backlog-26-dev-test-2.log` |
| `npm run build:page` | `f1aaa34` | 0 | `web/page/dist/runtime.js` zbudowany | `backlog-26-dev-build.log` |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` (raz) | `f1aaa34` | 0 | 5714 zielonych, 0 czerwonych, 0 pominiętych | `backlog-26-dev-test-3.log` |
| `npx vitest run page/drivers/netflix/focus-header.test.ts page/drivers/netflix/back.test.ts` (po przeglądzie) | `1a7468c` | 0 | 2 pliki, 95 testów zielonych | `backlog-26-dev-test-4.log` |
| `npm run typecheck` (po przeglądzie) | `1a7468c` | 0 | -- | `backlog-26-dev-typecheck-2.log` |
| `npm test` (po przeglądzie) | `1a7468c` | 0 | 61 plików, 2443 testy zielone, 0 czerwonych | `backlog-26-dev-test-5.log` |
| `npm run build:page` (po przeglądzie) | `1a7468c` | 0 | zbudowany | `backlog-26-dev-build-2.log` |

`dotnet test` nie biegł drugi raz: poprawki po przeglądzie dotykają tylko `web/` (test i komentarz), a .NET go nie czyta. Logi leżą w `%TEMP%\mediastation-briefs\`. Czerwone testy po poprawce: brak. Pozycje live: `not-applicable`, powód `live checks off`.

**Audyt macierzy I/O:** wiersz 1 (droga) i 3 (pole otwarte) -- testy `→ z ikony wyszukiwania…` i `pole otwarte…`; 2 (OK) -- `OK na ikonie profilu…` na `/browse` i `/search`; 4 (ukryta) -- `ikona profilu z visibility: hidden…`; 5 (brak ikony) -- `/browse without the profile icon` i istniejące testy nagłówka na fixture'ach; 6 (Back na ikonie) -- `Back z ringiem na ikonie profilu…`; 7 (bramka) -- `back.test.ts` `root` (`browse`, `profiles`). Wszystkie biegły i przeszły (`npm test`).

## Plan Change Log

## Review Triage Log

### 2026-12-02 — Review pass
- verdicts: 23 findings — high 0, medium 0, low 15, false 8, maybe-false 0 (4 patched, 19 rejected)
- findings:
  - Blind Hunter
    - `[low]` `reject` Count of new tests in the notes was 7, the diff has 8 under `/browse` — real, but the fix edits this plan; the notes were corrected in passing (8, 1, 1).
    - `[low]` `reject` Baseline check cites a truncated hash — the check is the brief's base `76ea0bed…` (a different commit from `baseline_revision`, both valid); the full hash is now in the notes.
    - `[false]` `reject` `lenses_ran` written before the review — the skill orders this write at the end of the Review section; the triage log is this entry.
    - `[false]` `reject` OK on the profile icon ignores `repeat` — the architecture (AD-6 input: "`ok` idzie tylko z `press`", line 330) says OK never arrives as `repeat`, so a held OK sends one action.
    - `[low]` `patch` Mixed Polish and English on line 3 of `driver.ts`, new test comments and names in Polish — fixed: the English sentence is on its own line, the new tests, messages and comments are in English (`languages.toml`), commit `1a7468c`.
    - `[low]` `patch` "No icon" matrix row had no test of its own — fixed: test `/browse without the profile icon`, commit `1a7468c`.
    - `[low]` `reject` Coverage gaps (`display:none`, zero rect, modal open, `/search` open field, round trip to the gate) — modal rule and size filter are existing engine behavior with their own tests; the round trip needs the real service (live checks off); a test per gap would be more than a direct correction.
    - `[low]` `reject` `/ProfilesGate` hard-coded and unverified against the real service — the ticket's Notes say "Not measured" and hand it to the UM760 acceptance; AD-6 records the address; not this change's problem (see Residual risks).
  - Edge Case Hunter
    - `[false]` `reject` Guard `repeat` before `navigate` — same as above: OK is never a `repeat`.
    - `[low]` `reject` Ring stays on the profile icon after it turns `visibility: hidden` — the same holds for every other header item (a hidden link is clicked the same way); the filter runs when rows are built, and the engine drops a ring that leaves the list on the next key. No fix proposed that stays small.
    - `[low]` `reject` `/ProfilesGate` unverified, no fallback address — as above; the ticket decides: a new ticket with `/profiles` when the gate does not exist.
    - `[low]` `reject` Test count in the notes — same as the Blind Hunter row (fix edits the plan; corrected in passing).
    - `[low]` `reject` Baseline check names `76ea0be` and not `0edadb4` — same as the Blind Hunter row.
  - Verification Gap Reviewer
    - `[low]` `patch` The test `profil dzieci, dzwonek i logo…` names the logo but adds none — fixed: the test is `the kids profile and the bell still get no ring…`; the logo stays in the `it.each(FORBIDDEN)` test; commit `1a7468c`.
    - `[low]` `patch` Language mix at `driver.ts` line 3 — same root cause as the Blind Hunter language row; fixed in `1a7468c`.
  - Intent Alignment Auditor (descriptive; each divergence is a row)
    - `[false]` `reject` R3 (Back from `browse` goes to the profile gate) is not implemented — AC 2 and the Notes reject it; the diff follows them.
    - `[low]` `reject` Header in the tests is built by hand (fixtures have no profile icon) — decision 1 of the plan; the fixtures are cleaned measurement dumps.
    - `[low]` `reject` `navigate` is stubbed, so the arrival on the gate is not asserted — jsdom cannot navigate (decision 3); the ticket accepts fixture tests as evidence.
    - `[low]` `reject` Back is checked at the driver's `false` reply, not at the C# hand-off to Home — outside this ticket (no .NET change); `back.test.ts` `root` stays green.
    - `[false]` `reject` Root-relative `/ProfilesGate` ignores a locale prefix — the architecture (AD-6) records the address as measured; not measured otherwise (ticket Notes).
    - `[false]` `reject` OK coverage only on `/browse` and `/search` (R4: other screens with the header) — `title`, `modal` and `watch` give no header target by design; `onAction` has one OK path outside them.
    - `[false]` `reject` `walkRightTo` presses up to 14 times, so it assumes a reachable icon — the helper asserts the position after the loop with a message; it does not hide a failure.
    - `[false]` `reject` The "no ring" test only walks right — it checks every ring seen on the way, which is the claim of its name.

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

Status: built. Etap dev na ALDER, baza `0edadb400f9a5bd11bbd95faea5081642c9456e3` (plan), baza briefu `76ea0bed01d037c0f1f2ceacc7285e86101c1491` jest przodkiem HEAD. Wcześniejszy wpis (halt po planowaniu, status `ready-for-dev`) zastąpiony tym.

**Zmiana:** ikona profilu (`navigation+profile-menu+trigger`) jest ostatnim celem rzędu nagłówka. OK na niej nie klika, tylko woła `navigate('/ProfilesGate')` i zwraca `header`. Back na `browse` i `profiles` zostaje `handled:false` (Home). Bez nowego komunikatu, metody CDP i zmiany kontraktu.

**Pliki:**
- `web/page/drivers/netflix/driver.ts` -- `PROFILE`, `PROFILES_GATE_PATH`, `PROFILE` w `HEADER_ITEMS`, gałąź OK z `navigate`, komentarze.
- `web/page/drivers/netflix/focus-header.test.ts` -- ikona poza `FORBIDDEN`; 10 nowych testów (8 na `/browse`, 1 bez ikony profilu, 1 na `/search`); 8 z nich czerwone na starej logice z komunikatem asercji.
- `_bmad-output/backlog/bug-w-netflixie-po-wyborze-profilu-nie-da-sie-go-zmienic-d-pad-n-plan.md` -- ten plan.

**Commity:** `f1aaa34a7b0dc6971dbf35e53da3d899feef6ec4` (poprawka i testy), `1a7468c33c04e8439b37d5b076df254e57381bc3` (poprawki po przeglądzie), plus commit planu na końcu.

**Przegląd (thorough, 4 soczewki):** 23 ustalenia: wysokich 0, średnich 0, niskich 15, fałszywych 8. Załatane (4 wiersze, 3 poprawki, wszystkie niskie): angielskie nazwy i komentarze nowych testów oraz osobna linia komentarza w `driver.ts`; test dla wiersza „brak ikony”; zmiana nazwy testu, który wymieniał logo bez niego. Odrzucone (19) z powodem w `## Review Triage Log`: m.in. `repeat` (OK nigdy nie jest `repeat`, AD-6), adres `/ProfilesGate` niezmierzony (decyzja biletu), luki pokrycia wymagające prawdziwej usługi. Odroczone: 0.

**Zalecenie ponownego przeglądu:** `false` (załatane tylko niskie, 0 wysokich i 0 średnich).

**Weryfikacja** (komendy, kody wyjścia, commity i logi w `## Implementation Notes`): `npm run contracts`, `typecheck`, `npm test` (2443 zielone), `npm run build:page`, `dotnet test --filter "Category!=Desktop"` (5714 zielonych) wszystkie exit 0. Pozycje live: `not-applicable`, powód `live checks off`.

**Ryzyka resztkowe:** (1) adres `/ProfilesGate` i użycie `location.assign` zamiast `Page.navigate` nie są zmierzone na prawdziwym Netflixie; (2) obecność i kolejność ikony profilu w nagłówku bieżącego Netflixa nie jest sprawdzona na żywo. Oba punkty należą do odbioru na UM760; gdy bramki nie ma, powstaje nowy bilet z adresem `/profiles` (Notes biletu).
