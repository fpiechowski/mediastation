---
title: 'Fokus dociera do nagłówka, pola wyszukiwania i wyników'
type: 'feature'
ticket: '10'
created: '2026-10-31'
status: done
baseline_revision: '718f47f55276428c50093a742acf78b332f23903'
route: 'full'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter','edge-case-hunter','verification-gap','intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: ['oversized']
deferred: []
---

<intent-contract>

## Intent

**Problem:** Fokus chodzi tylko po rzędach kart i po modalu. Nagłówek, ikona i pole wyszukiwania oraz siatka wyników `/search` są dla pilota nieosiągalne, a od nich zaczyna się J3 i epic-osk.

**Approach:** Driver dokłada do rzędów strony rząd nagłówka, propozycje i wiersze siatki wyników, a silnik fokusu zostaje bez zmian. Ring nad polem nie daje mu fokusu DOM; dopiero OK wchodzi w pole. Maszyna planowania: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`).

## Boundaries & Constraints

**Always:**
- Selektory Netflixa są tylko w `web/page/drivers/netflix/` i w narzędziach kontroli (AD-6). `web/page/runtime/focus.ts` zostaje bez zmian.
- Jedyne `focus()` w produkcie to OK na polu z ringiem. Pozostałe wejście w pole daje sam Netflix po OK na ikonie.
- Dokładnie jeden element ma ring. Ring to dalej inline `box-shadow`, bez nowego węzła i bez zmiany układu.
- Pierwszy klawisz na stronie z kartami stawia ring na pierwszej karcie, nigdy w nagłówku (J1, wpis 7).
- Żywa kontrola działa na kopii profilu i kopii instalacji, czeka na `foreground.lock`, sprząta i przywraca `apps.json` w `finally`. Nie odtwarza tytułu. Tytuły, nazwy profili, adresy i wpisany tekst nie trafiają do repo ani do `measurements.jsonl`.
- Fixture'y powstają ze zrzutu przez `sanitize-fixture.mjs`.

**Never:**
- `Runtime.enable`, nowy global na stronie, `SW_HIDE`, nowa metoda CDP w produkcie. `Input.dispatchKeyEvent` i `Input.insertText` tylko w narzędziu kontroli.
- `textFocus`, `osk{active}`, `input-active` (wpis 20), OSK i wpisywanie w produkcie (epic-osk), `back` (wpis 12), fokus na profilu (wpis 11), klawisze `/watch` (wpis 13).
- Cele fokusu: `navigation+logo`, `notification-bell`, `navigation+actions+kids`, `navigation+profile-menu+trigger`, `navigation+actions+search+submit`. Otwierają popupy bez celów albo dublują inne.
- Zmiany plików ticketów i `deferred-work.md`. Oznaczanie ticketu jako `done`.

## I/O & Edge-Case Matrix

| Scenariusz | Stan / wejście | Oczekiwane | Obsługa błędów |
|---|---|---|---|
| Pierwszy klawisz, karty są | `/browse` albo `/search`, bez ringu | Ring na pierwszej karcie pierwszego rzędu albo wiersza wyników, bez kliku | Brak |
| Pierwszy klawisz, kart brak | Strona członka bez kart (zmierzone `/latest`) | Ring na propozycjach, a bez nich w nagłówku | Bez celów: bez ringu |
| Góra do nagłówka | Ring w pierwszym rzędzie, `/browse` | Ring na elemencie nagłówka najbliższym w poziomie | Brak |
| Góra na wynikach | Ring w pierwszym wierszu wyników | Propozycje, kolejna góra nagłówek | Bez propozycji: od razu nagłówek |
| Dół z nagłówka | Ring w nagłówku | Pierwszy rząd z widocznym celem, najbliżej w poziomie | Brak celu: ring stoi |
| Góra w nagłówku | Ring w nagłówku | Ring stoi, `handled` | Brak |
| Lewo, prawo w nagłówku | Ring na `nav-*` | Kolejno linki `a[data-uia^="nav-"]`, potem ikona albo pole; krawędź stoi | Brak |
| Pole zamknięte | Ikona widoczna, `input` ma `visibility: hidden` przy szerokości 400 | Celem jest tylko ikona | Brak |
| Pole otwarte | Ikona ma `visibility: hidden` przy szerokości 40 | Celem jest tylko pole | Brak |
| Ring na ikonie albo polu | Strzałka | Brak `focusin`, `activeElement` bez zmian | Brak |
| OK na ikonie | Ring na ikonie | Jeden `click()`, ring od razu na polu; driver nie woła `focus()` | Netflix nie dał fokusu: ring stoi na polu, kolejne OK wchodzi |
| OK na polu | Ring na polu bez fokusu DOM | Dokładnie jeden `focus()`, bez `click()`, ring zostaje | Brak |
| Drugie OK w polu | Pole ma już fokus DOM | Bez `focus()` i bez `click()` | Brak |
| Ring opuszcza pole | Pole ma fokus DOM, strzałka przenosi ring | `blur()` pola | Góra w nagłówku, gdy ring stoi: bez `blur()` |
| Pole ma fokus, ring gdzie indziej | Np. klik fizyczną myszą, potem strzałka | Ring rusza, `blur()` pola | Brak |
| Wiersze wyników | `gallery`, karty po 6 w wierszu | Wiersze po `top` z tolerancją 8 px, lewo i prawo w wierszu, góra i dół najbliżej w poziomie, krawędź stoi bez kliku | Brak |
| Propozycje | `search-suggestion-item-link`, jeden wiersz nad wynikami | Rząd między nagłówkiem a wynikami | Brak |
| OK na linku | Ring na `nav-*` albo propozycji | Jeden `click()`, ring zostaje, karta `clicked` bez zmian | Element zniknął: pierwszy klawisz stawia ring |
| OK na wyniku | Ring na karcie w `gallery` | Jeden `click()`, ring zdjęty, po zamknięciu modalu i `screen` `search` wraca na kartę bez klawisza | Karty brak: bez ringu do klawisza |
| Autofokus Netflixa | Pierwszy `screen` dokumentu to `search`, pole ma fokus DOM | `blur()` pola, bez ringu do klawisza | Brak |
| Fokus legalny przy zmianie ekranu | `browse` na `search` w trakcie wpisywania | Pole zostaje z fokusem | Brak |
| Modal otwarty | Dowolny klawisz | Nagłówek, propozycje i wyniki nie są celem | Brak |
| Brak nagłówka | `profiles`, ekran bez `navigation` | Rzędy bez nagłówka, bez wyjątku | Brak |
| Surowy klawisz nad polem | Pole ma fokus DOM | Przechodzi (bez zmian z wpisu 9) | Brak |

</intent-contract>

## Code Map

- `web/page/drivers/netflix/driver.ts:8-17,56-68` -- nowe selektory, `pageRows`: nagłówek, propozycje, rzędy, wiersze `gallery`. Grupowanie po `top` jest w `modalRows:78-85`, do wspólnej funkcji.
- `web/page/drivers/netflix/driver.ts:116-145` -- `onAction`: OK na polu, ikonie i linku, rzędy wejścia, `blur`. Gałąź `clicked` tylko dla `CARD`.
- `web/page/drivers/netflix/driver.ts:147-159` -- `onScreen`: `blur` przy pierwszym ekranie dokumentu. `search` już przywraca `clicked`.
- `web/page/runtime/focus.ts:137-161,197-209` -- tylko do odczytu. `enter` bierze pierwszy rząd z widocznym celem albo najnowszą kotwicę, więc kolejność rzędów wejścia decyduje o pierwszym klawiszu. `isInView` sprawdza tylko szerokość, dlatego driver filtruje `visibility`.
- `web/page/runtime/raw-keys.ts:13-16` -- tylko do odczytu. Klawisz nad polem już przechodzi.
- `web/page/drivers/netflix/driver.test.ts` -- layout nie nadaje rozmiarów nagłówkowi, więc stare testy mają zostać bez zmian. Jeśli któryś się zmieni, wynik ma powód w Implementation Notes.
- `web/page/drivers/netflix/focus-header.test.ts` (nowy) -- wzór: `focus-modal.test.ts:20-68`, `start` z `driver`, `press`, `settle`, podstawione rozmiary. `vi.resetModules` i dynamiczny import dla `firstScreen`.
- `web/scripts/sanitize-fixture.mjs:12-52`, `web/page/drivers/netflix/fixture-guard.ts:33-89` -- nowe wartości: `nav-movies`, `nav-games`, `nav-latest`, `nav-myProfile`, `nav-audioSubtitles`, `suggestion-list-section`, `search-suggestion-item-link`. `sanitize-fixture.test.ts:222` pilnuje zgodności list.
- `web/page/drivers/netflix/fixtures/browse.html`, `search.html` -- wynik `sanitize-fixture.mjs` z `%LOCALAPPDATA%\MediaStation\logs\fixture-dump-20261031-124848\02-browse.html`, `06-search-results.html`, czyli źródła obecnych fixture'ów. Gdy `06-search-results` tego zrzutu nie ma propozycji: `fixture-dump-20261031-132553`. `screens.test.ts` i `driver.test.ts` mają dalej przechodzić.
- `tools/check-netflix-dpad.ps1:396-597,1110` -- rozszerzyć, bez nowego pliku. Nowy krok przed Home. `$StateExpression` i `Install-Recorder` są wzorem; Home staje się krokiem 11.
- `tools/check-netflix-screens.ps1` -- bez zmian w kodzie; regresja.
- `architecture-mediastation/architecture-mediastation.md:157-164` -- AD-6: rzędy strony, wejście w pole, autofokus. `architecture-mediastation/.memlog.md`: `(decision)`, `(event)`.

**Pomiar (sonda planowania, surowe CDP bez `Runtime.enable`, Edge, kopia profilu, 1920×1080, `devicePixelRatio` 2, 2026-10-31, UM760). Bez odtwarzania. Skrypt poza repo.**
- `nav` jest `sticky`, 0,0, 1905×80, także przy `scrollY` 800. `scrollIntoView` na `nav-home` z `block: center` zmienia `scrollY` z 800 na 300 i niczego nie psuje.
- Linki: `nav-home`, `nav-series`, `nav-movies`, `nav-games`, `nav-latest`, `nav-myProfile`, `nav-audioSubtitles`, x od 160 do 971, y = 20, wysokość 41, promień 24.
- Zamknięte: ikona 1579,20 40×40 widoczna; `input` 1219,12 400×56, `visibility: hidden`, `pointer-events: none`.
- `click()` ikony: po mniej niż 120 ms `activeElement` to `input`, jeden `focusin`, ikona `hidden` przy tym samym prostokącie, `input` widoczny.
- `blur()` przy pustym polu: `input` zostaje widoczny, ikona `hidden`, także po 6 s i po nawigacji linkiem w tym samym dokumencie. Ponowny klik ukrytej ikony nic nie daje.
- `input.focus()` przy otwartym polu: `focusin`, bez kliku. `input` z ringiem wystarczy zatem `focus()`.
- `Input.insertText` przy fokusie: `/search?q=`, ten sam dokument. `blur()` zachowuje adres i wartość. Puste pole po `input` wraca na `/browse`, a fokus zostaje.
- `/search`: `gallery` bez rzędów karuzeli, 48 kart, po 6 w wierszu, y = 179, 366, 553..., 291×163, promień 12, `tabindex=0`. `suggestion-list-section` nad nią: 10 linków `search-suggestion-item-link` w jednym wierszu y = 119, wysokość 24, promień 0.
- Karta wyniku: `click()` otwiera modal z `jbv` na `/search`. Po zamknięciu `/search`, ta sama siatka.
- **Świeży dokument `/search?q=`: Netflix sam daje polu fokus, `focusin` w t ≈ 930-1060 ms od startu dokumentu.** `blur()` trwa przez kolejne 4 s. W jednym dokumencie (`nav-home`, potem `history.back()`) pole fokusu nie dostaje.
- `nav-*` po kliku: ten sam dokument i ten sam element, 7 rzędów.
- `/browse/my-list`, `/games`: tylko rzędy karuzeli. `/latest`: 0 kart przez 12 s. `gallery` tylko na `/search`.

## Tasks & Acceptance

**Execution:**
- [x] `web/page/drivers/netflix/driver.ts` -- rzędy nagłówka, propozycji i wyników, rzędy wejścia, OK, `blur`, `onScreen`, według Design Notes. -- Logika serwisu.
- [x] `web/scripts/sanitize-fixture.mjs`, `web/page/drivers/netflix/fixture-guard.ts`, `fixtures/browse.html`, `fixtures/search.html` -- nowe wartości, fixture'y z narzędzia. -- `verify` ticketu idzie po tych fixture'ach.
- [x] `web/page/drivers/netflix/focus-header.test.ts` (nowy) -- wszystkie wiersze macierzy na `browse.html` i `search.html`, z rozmiarami i `visibility` z pomiaru, ikona z podsłuchem naśladującym Netflixa (odsłania pole, daje mu fokus), `focusin` i `click` liczone na `document`. -- `verify` ticketu.
- [x] `web/page/runtime/bundle.dom.test.ts` -- bundle na jsdom: ring na polu bez `focusin`, OK daje `focusin`. -- Dowód na artefakcie.
- [x] `tools/check-netflix-dpad.ps1` -- krok według Design Notes, opis w nagłówku, numeracja. -- Żywy przebieg z `verify`.
- [x] `architecture-mediastation/architecture-mediastation.md`, `.memlog.md` -- AD-6, pomiary. -- Spine zgodny z kodem.
- [x] Mutacje według Verification, oblane testy w Implementation Notes. -- Dowód, że testy coś pilnują.

**Acceptance Criteria:**
- Given opublikowana aplikacja z sesją Netflixa, when na `/browse` pada góra aż do nagłówka, a potem prawo aż do ikony, then sonda po każdym klawiszu widzi jeden ring na kolejnym elemencie, a licznik `focusin` strony stoi.
- Given ring na ikonie, when pada OK, then pole jest widoczne, ma ring i fokus DOM, a `focusin` wzrósł o jeden.
- Given pole z fokusem, when strzałka w dół przenosi ring, then `activeElement` to nie pole; when strzałka w górę wraca na pole, then licznik `focusin` stoi, a pole nie ma fokusu; when pada OK, then pole ma fokus.
- Given wpisany przez sondę tekst i `/search`, when strzałki idą przez propozycje i wyniki, then ring chodzi po wierszach jeden naraz, a OK na wyniku otwiera modal z ringiem na `play-button`; when modal się zamyka, then ring wraca na ten wynik bez klawisza, a tytuł się nie uruchamia.
- Given świeży dokument `/search?q=`, when mija 3 s bez klawisza, then pole nie ma fokusu DOM, a pierwszy klawisz stawia ring na pierwszym wyniku.
- Given brak sesji, `limit` albo brak celów, when biegnie kontrola, then kod 2 z powodem, a plan zapisuje „nie dotyczy”.
- Given `tools/check-netflix-screens.ps1`, `tools/check-browserhost-action.ps1` i `tools/check-browserhost-e2e.ps1`, when biegną po tej zmianie, then PASS.
- Given `npm run build:page`, when czytelnik otwiera `web/page/dist/runtime.js`, then plik ma `search-suggestion-item-link`, nie ma treści fixture'a ani `__msDeliver`.
- Given `git diff <baseline_revision> --stat`, when czytelnik go przegląda, then pliki ticketów poza tym planem są bez zmian, a `src/` i `web/page/runtime/focus.ts` też.

## Implementation Notes

Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), zidentyfikowane 2026-10-31 przed pracą. `MediaStation-PauseMeasure` w stanie `Ready`, `foreground.lock` brak przed każdą żywą kontrolą.

**Decyzje wykonawcze w granicach planu.**
- `blur` idzie przez jedną funkcję `releaseField`, wołaną po `focus.move` i także po powrocie ringu na pamiętaną kartę. Design Notes wymieniają tylko `move`, ale macierz („Pole ma fokus, ring gdzie indziej”) obejmuje każdy ruch ringu. Ma to osobny test.
- `focus-header.test.ts` robi `vi.resetModules` i dynamiczny import drivera przed każdym testem, a nie tylko dla `firstScreen`, więc `clicked` też nie przeżywa między testami.
- `focus-modal.test.ts` przeszedł bez zmian. W `driver.test.ts` testy „góra w pierwszym i dół w ostatnim rzędzie” i „żaden rząd nie ma widocznej karty” usuwają teraz `navigation` (po przeglądzie): przechodziły tylko dlatego, że nagłówek ma w jsdom rozmiar zero, więc ich tytuły nie opisywały strony członka. Wynik testów się nie zmienia. Fixture'y ze zrzutu `fixture-dump-20261031-124848`: jego `06-search-results` ma 10 propozycji, więc drugi zrzut nie był potrzebny.
- Kontrola, krok 10, poza Design Notes: odczyt `entries` i `keydown` przed krokiem, bo nowe dokumenty zerują recorder, a Home czyta już tylko licznik ostatniego dokumentu. Kursor zaparkowany w rogu okna, bo krok 9 zostawia go nad kartą. Kierunek marszu po wierszu zależy od kolumny wejścia, bo ring wchodzi spod pola, blisko końca wiersza.
- Kontrola, dowody: stan sondy ma `activeIsField` zamiast `data-uia` elementu z fokusem i `onSearch` zamiast ścieżki, więc do `measurements.jsonl` nie trafia adres ani wpisany tekst. Skan dowodów: zero `q=`, `http` i `href`.

**Dowody (UM760, 2026-10-31).**
- `npm ci`: kod 0. `npm test`: 25 plików, 916 testów, kod 0. `npm run typecheck`: kod 0 (po `npm run contracts:generate`, bo świeży worktree nie ma `contracts/generated`). `npm run build:page`: kod 0.
- `web/page/dist/runtime.js`: ma `search-suggestion-item-link`, nie ma `__msDeliver` ani `Tytuł`.
- `dotnet build MediaStation.slnx -c Release`: 0 ostrzeżeń, 0 błędów. `dotnet test --no-build`: 1844 przechodzi, 0 pominiętych. `dotnet publish`: kod 0.
- `tools/check-netflix-dpad.ps1`: PASS, kod 0, 3 z 3 przebiegów, `logs\netflix-dpad-evidence-20261031-172848`, `-173718`, `-173901`. Pole otwarte po 96 ms od OK na ikonie. Na `/browse` 7 linków, na `/search` 48 kart w 8 wierszach, ring przez propozycję do kolumny 4 pierwszego wiersza. Świeży `/search?q=` po 3 s: pole bez fokusu, 0 ringów. Kopia profilu i kopia instalacji usunięte, `apps.json.restore-bak` brak.
- Żywa próba kontrolna, ponad plan: ten sam przebieg na bundle'u bez `blur` autofokusu daje FAIL, kod 1, jeden problem: `fresh-search: the field has focus 3 s after the first pageScreen`, `logs\netflix-dpad-evidence-20261031-174157`. Autofokus Netflixa jest więc prawdziwy, a asercja kontroli coś pilnuje. Kod i publikacja przywrócone.
- `tools/check-netflix-screens.ps1`, `tools/check-browserhost-action.ps1`, `tools/check-browserhost-e2e.ps1`: kod 0.
- Obejrzane `ring-header.png`, `ring-search-icon.png`, `ring-search-field.png`, `ring-results.png`: biały obrys z ciemną obwódką, cały na elemencie, nieprzycięty przez `nav`. Na polu promień z fallbacku 4 px, bo `input` ma 0, więc rogi ringu są ostrzejsze niż zaokrąglony kontener pola: zgodne z tokenem, do oceny przy odbiorze na TV.
- Kod 2 kontroli przy braku sesji, `limit` albo braku celów: gałęzie są w kodzie, ale nie wystąpiły w tych przebiegach, więc nie zostały wykonane na żywo.

**Mutacje, wszystkie oblane, kod przywrócony (hash `driver.ts` bez zmian).** Pierwszy oblany test z `focus-header.test.ts`, chyba że napisano inaczej:
- ring na polu woła `focus()`: „ring na ikonie i na polu nie daje fokusu DOM”.
- OK na polu woła `click()`: „OK na polu bez fokusu DOM: dokładnie jeden `focus()`, bez `click()`”.
- OK na polu bez `focus()`: „OK na ikonie, gdy Netflix nie dał fokusu”.
- drugie OK ponawia `focus()`: „drugie OK w polu”.
- OK na ikonie bez `set(field)`: „OK na ikonie: jeden klik, ring od razu na polu”.
- ukryty `input` jest celem: „prawo: kolejno linki, potem ikona”.
- ukryta ikona jest celem: „pole otwarte: celem jest tylko pole”.
- rzędy wejścia zaczynają od nagłówka: „pierwszy klawisz up stawia ring na pierwszej karcie”.
- bez rzędów wejścia na stronie bez kart: „propozycje są, kart brak” (także „ring na ikonie i na polu nie daje fokusu DOM”).
- bez `blur` przy opuszczeniu pola: „ring opuszcza pole z fokusem”.
- `blur` także, gdy ring stoi: „up, gdy ring stoi na polu z fokusem: bez `blur()`”.
- OK na linku zdejmuje ring: 9 testów, w tym „OK na ikonie: jeden klik”.
- OK na wyniku zostawia ring: `driver.test.ts` „OK z fokusem klika dokładnie raz tę kartę i zdejmuje ring” i 4 w `focus-header.test.ts`.
- wyniki bez grupowania po `top`: „wiersze po `top` z tolerancją 8 px”.
- `notification-bell` jest celem: „notification-bell nie jest celem, nawet z rozmiarem”.
- autofokus bez `blur`: „autofokus: pierwszy `screen` dokumentu to search”.
- `blur` także przy nie pierwszym ekranie: „`browse` zmienione na `search` w trakcie wpisywania”.

**Ryzyko do przeglądu.** `blur` autofokusu zależy od kolejności: pierwszy `screen` musi przyjść po `focusin` Netflixa. Trzy przebiegi na UM760 tak miały, ale nic tego nie wymusza. Gdyby `screen` przyszedł wcześniej, pole zostałoby z fokusem do pierwszej strzałki, która robi `blur`. Plan nie przewiduje innego mechanizmu, więc kod go nie dodaje.

## Plan Change Log

- Po przeglądzie koordynatora: propozycje są wierszami po `top` przez `lineRows`, a nie jednym rzędem jak w macierzy i Design Notes, bo zawinięte propozycje mieszałyby wiersze. Kontrola dostała krok g (wejście w pole na prawdziwym `/search`), a świeży dokument to teraz h. Zmiany w kontroli, driverze i testach są późniejsze niż przebiegi i mutacje z Implementation Notes: te dowody dotyczą wersji sprzed przeglądu, a pełną weryfikację robi koordynator.

## Review Triage Log

### 2026-10-31 — Review pass
- verdicts: 38 findings — high 0, medium 0, low 35, false 2, maybe-false 1
- findings:
  - `[low]` `[reject]` Blind: ring na ukrytym polu, a OK wtedy nic nie daje — prawda, gdyby klik ikony nic nie otworzył albo Netflix zamknął pole pod ringiem, ale pomiar ma klik zawsze otwierający, a pole otwarte przez ponad 6 s i po nawigacji; strzałka to naprawia, a poprawka to dodatkowa gałąź.
  - `[low]` `[reject]` Blind: `firstScreen` zużywa pierwszy ekran inny niż `search`, więc autofokus zostaje — prawda dla świeżego `/search` za bramką profili albo z modalem, ale aplikacja startuje na `/browse`, a flaga tylko dla `search` zabiera fokus w trakcie wpisywania, więc poprawka to nowy stan.
  - `[low]` `[patch]` Blind: autofokus po pierwszym `screen` jest opisany tylko w połowie — AD-6 opisuje teraz obie kolejności i oba przypadki dla wpisu 20; mechanizmu nie ma, bo 5 przebiegów i próba kontrolna pokazują, że `blur` działa.
  - `[low]` `[patch]` Blind: AD-6 mówi „po każdym ruchu ringu”, a OK i `onScreen` nie robią `blur` — AD-6 nazywa dokładnie te ścieżki; kod bez zmian (wiersze Edge niżej).
  - `[low]` `[patch]` Blind: „pierwszy klawisz nigdy w nagłówku” jest fałszywe przy kotwicy nagłówka, a słaby test to ukrywa — test przypina ring na linku nagłówka, AD-6 mówi o dokumencie bez kotwicy.
  - `[low]` `[patch]` Blind: `keydown` i wpisy strony niesprawdzane po klawiszach z fokusem w polu — `Assert-PageSilent` przed każdą nawigacją kroku 10.
  - `[low]` `[patch]` Blind: kontrola nie sprawdza przejścia przez propozycje, choć memlog tak mówi — `Problem`, gdy ring na nich nie stanął, rekord `results-suggestions` bez tekstu; przebieg: 10 propozycji, `stopped` true.
  - `[low]` `[patch]` Blind: opis i werdykt przesadzają z `focusin` — `Assert-Focusin` w marszu po wynikach, a opis i werdykt mówią tylko to, co jest sprawdzane.
  - `[low]` `[reject]` Blind: OK na linku i propozycji nie ma żywego przebiegu, a klik propozycji nie jest zmierzony — prawda, ale `verify` tego nie wymaga, `nav-*` ma pomiar tego samego elementu, a przerysowanie daje tylko ring od kotwicy przy następnym klawiszu. Ryzyko w Auto Run Result.
  - `[low]` `[patch]` Blind: regresja produktu może wyjść jako kod 2 — karty na `/search` bez `pageScreen search` to `Problem`, kod 2 tylko bez kart.
  - `[low]` `[patch]` Blind: testy `/search` biegną przy zamkniętym polu — nowy test z `openField()`: droga bez `focusin`, OK, `blur`, propozycje, wyniki; żywy krok g robi to samo na prawdziwym `/search`.
  - `[low]` `[patch]` Blind: dwa testy nie testują tego, co w tytule — oba usunięte (wiersz `ok`, „nie zmienia pamiętanej karty”).
  - `[low]` `[reject]` Blind: niestabilny `key` wierszy wyników — prawda, zniknięcie pierwszej karty wiersza gubi kotwicę, ale skutkiem jest ring na pierwszej karcie, a zmiana siatki pod ringiem bez klawisza jest rzadka; poprawka to osobna tożsamość wiersza.
  - `[low]` `[patch]` Blind: propozycje zawsze jako jeden rząd — `lineRows`, test zawiniętych. Przepełnienie poziome zostaje: pomiar ma 10 linków w ekranie, a poprawka wymaga przewijania rzędu.
  - `[low]` `[reject]` Edge: `driver.ts:165-168`, OK na ukrytym polu — ten sam powód co wiersz Blind.
  - `[maybe-false]` `[reject]` Edge: `driver.ts:170-175`, pola nie ma przed klikiem albo klik je podmienia — brak jest obalony pomiarem, a podmianę rozstrzygnąłby ślad tożsamości `input` przy kliku; skutek to brak ringu do następnego klawisza, czyli `low`.
  - `[low]` `[reject]` Edge: `driver.ts:171-180`, OK na karcie, gdy pole ma fokus, a ring jest gdzie indziej — wymaga myszy albo późnego autofokusu; wywołania `releaseField` w każdej gałęzi OK nie są warte tej rzadkości, a AD-6 nazywa ten zakres.
  - `[low]` `[reject]` Edge: `driver.ts:207-217`, `onScreen` rusza ring bez `blur` — ten sam powód; bezwarunkowy `blur` w `onScreen` zabiera fokus wpisywaniu po kliku myszą.
  - `[low]` `[reject]` Edge: `driver.ts:201-205`, `firstScreen` zużyty — ten sam powód co wiersz Blind.
  - `[low]` `[patch]` Edge: `driver.ts:201-205`, autofokus po pierwszym `screen` — ta sama poprawka co wiersz Blind (AD-6).
  - `[low]` `[patch]` Edge: `driver.ts:98-101`, propozycje zawinięte albo przepełnione — ta sama poprawka co wiersz Blind.
  - `[low]` `[patch]` Edge: `driver.ts:110`, kotwica nagłówka wygrywa z rzędami wejścia — ta sama poprawka co wiersz Blind; po przerysowaniu linku ring zostaje w nagłówku, czyli tam, gdzie użytkownik był.
  - `[false]` `[reject]` Edge: `driver.ts:20`, `nav-*` poza `BROWSE_PATH` daje `error` po 10 s — zrzut: `/browse`, `/browse/genre/83`, `/browse/genre/34399`, `/games`, `/latest`, `/browse/my-list`, `/browse/original-audio`, wszystkie pasują do `BROWSE_PATH`.
  - `[low]` `[patch]` Edge: `focus-header.test.ts`, synchroniczne `while` może się nie skończyć — pomocnik `rightUntil`, najwyżej 12 naciśnięć i asercja.
  - `[low]` `[patch]` Edge: `check-netflix-dpad.ps1`, liczniki strony znikają przy nawigacji — ta sama poprawka co wiersz Blind.
  - `[low]` `[patch]` Edge: `check-netflix-dpad.ps1:587`, `inSuggestions` bez asercji — ta sama poprawka co wiersz Blind.
  - `[low]` `[reject]` Edge: `check-netflix-dpad.ps1`, bramka lub `limit` po nawigacji w kroku 10 dają FAIL, a nie kod 2 — prawda, ale porażka jest głośna, a kopia profilu i sesja są sprawdzone w krokach 1-9 tego samego przebiegu.
  - `[low]` `[reject]` Gap: ring, którego rząd stracił widoczne karty, idzie do nagłówka zamiast na pierwszą kartę — prawda z wymiarowanym nagłówkiem, ale wymaga rzędu tracącego wszystkie karty pod ringiem; warunek w `pageRows` ryzykuje odwrotną kolejność rzędów w trakcie przewijania karuzeli, a następny klawisz wraca na karty. Ryzyko w Auto Run Result.
  - `[low]` `[patch]` Gap: dwa testy `driver.test.ts` przechodzą tylko dzięki zerowemu nagłówkowi — oba usuwają `navigation`, więc tytuły mówią prawdę.
  - `[low]` `[patch]` Gap: wiersz `ok` nigdy nie naciska OK — ta sama poprawka co wiersz Blind.
  - `[low]` `[patch]` Gap: „OK na linku nie zmienia pamiętanej karty” nic nie obserwuje — ta sama poprawka co wiersz Blind.
  - `[low]` `[patch]` Gap, inne: kolejność autofokusu i `blur` — ta sama poprawka co wiersz Blind (AD-6).
  - `[low]` `[reject]` Intent: cel leży przy OSK, a testy widzą tylko `focusin`, przy czym świeży `/search` daje prawdziwy `focusin` bez OK — `textFocus` i OSK należą do wpisu 20 i epic-osk, a cel ticketu to przejście D-padem; zapis dla wpisu 20 jest w AD-6.
  - `[low]` `[reject]` Intent: test jednostkowy autofokusu ma korzystną kolejność — prawda, odwrotną kolejność widziałby tylko żywy krok h; dowód jest tam, wraz z próbą kontrolną bez `blur`.
  - `[low]` `[reject]` Intent: „Netflix daje `focusin`” w teście to atrapa w teście — prawda, jsdom nie ma Netflixa, a prawdziwą ścieżkę przechodzi żywa kontrola.
  - `[low]` `[patch]` Intent: `search.html` przy zamkniętym polu — ta sama poprawka co wiersz Blind.
  - `[low]` `[reject]` Intent: J3 mówi o OK na polu, a główna droga to jedno OK na ikonie — Netflix sam daje fokus po kliku ikony (pomiar), a „dopiero OK wchodzi” jest spełnione; zmiana wymagałaby zabierania fokusu po kliku, a to dokłada krok.
  - `[false]` `[reject]` Intent: dowody z przebiegów są poza repo — to zasada, nie wada: zrzuty pokazują tytuły, a repo jest publiczne; ścieżki są w Verification.

## Design Notes

**Rzędy.** Driver buduje je przy każdej akcji, jak dotąd.

```ts
const NAV = '[data-uia="navigation"]';
const ICON = '[data-uia="navigation+actions+search+icon"]';
const FIELD = 'input[data-uia="navigation+actions+search+input"]';
const HEADER_ITEMS = `a[data-uia^="nav-"], ${ICON}, ${FIELD}`;
const SUGGESTION = 'a[data-uia="search-suggestion-item-link"]';
const GALLERY = '[data-uia="gallery"]';
```

- Nagłówek: `{ key: nav, items }`, `items` to `HEADER_ITEMS` w kolejności dokumentu bez `visibility: hidden` (`document.defaultView?.getComputedStyle`). Bez `nav` nie ma rzędu.
- Propozycje: `{ key: pierwszy link, items: linki }`, gdy są.
- Wyniki: karty `GALLERY` pogrupowane po `top`, ta sama funkcja co w modalu, `key` to pierwszy element wiersza.
- Kolejność z ringiem na liście: nagłówek, propozycje, rzędy karuzeli, wiersze wyników.
- Rzędy wejścia, gdy ringu na liście nie ma: rzędy karuzeli, wiersze wyników, propozycje, nagłówek. Silnik bierze wtedy najnowszą kotwicę wśród podanych rzędów albo pierwszy widoczny cel, więc pierwszy klawisz nie trafi w nagłówek, a strona bez kart i tak da się obsłużyć.

**`onAction`**, poza modalem i przy modalu, z istniejącym `focused`:

```ts
if (key === 'ok' && focused !== null) {
  if (focused.matches(FIELD)) {
    if (document.activeElement !== focused) focused.focus();
    return;
  }
  const field = focused.matches(ICON) ? document.querySelector<HTMLElement>(FIELD) : null;
  // ...istniejące: toggle, click, set(toggle)
  if (field) focus.set(field);  // Netflix sam daje mu fokus po kliku ikony.
  if (modal || !focused.matches(CARD)) return;
  clicked = focused;
  focus.set(null);
  return;
}
```

Po `focus.move(...)`: `const active = document.activeElement; if (active?.matches(FIELD) && focus.current() !== active) active.blur()`. `active` ma typ `HTMLElement`.

**`onScreen`.** `let firstScreen = true`, stan modułu jak `clicked`: każdy dokument ma własny bundle. Na początku `onScreen`: gdy `firstScreen`, a `name === 'search'` i pole jest `activeElement`, `blur()`. Potem `firstScreen = false`, przy każdym `name`. Ekran `browse` zmieniony na `search` w trakcie wpisywania to nie pierwszy ekran, więc pole zostaje. Zapis dla wpisu 20: chwilowy `focusin` Netflixa przy starcie świeżego `/search` może wyprzedzić ten `blur`, więc `textFocus` musi go znieść. Zapis trafia do AD-6 i memlogu.

**Testy.** `layout()` podstawia prostokąty z pomiaru, `visibility: hidden` na `input` i podsłuch ikony: `input.style.visibility = 'visible'`, `icon.style.visibility = 'hidden'`, `input.focus()`. `input.focus = vi.fn(...)` tam, gdzie liczy się liczba wywołań, ale `focusin` na prawdziwym `focus()` jsdom w teście głównym. Modułowy `clicked` i `firstScreen` przeżywają między testami, a obserwatory ekranów też, więc wzór sprzątania jest w `focus-modal.test.ts`.

**Krok żywej kontroli, `tools/check-netflix-dpad.ps1`, przed Home.** Licznik `focusin` na obiekcie `console.info` jak recorder, bez nowego klucza `window`, z ponowną instalacją po nawigacji. Stan sondy dostaje `data-uia` ringu, `activeElement` i liczbę `focusin`. `Assert-Ring` po każdym klawiszu.
1. `up` aż ring na `nav-*`, najwyżej rzędy + 3; zrzut `ring-header.png`. Ring cały i widoczny w `sticky`. Licznik bez zmian.
2. `right` aż na ikonę, najwyżej 10; zrzut `ring-search-icon.png`. Licznik bez zmian, `activeElement` bez zmian.
3. OK: do 1 s pole widoczne, ma ring i fokus, licznik +1. Zrzut `ring-search-field.png`.
4. `down`: pole bez fokusu, ring poza nagłówkiem. `up` aż ring na polu: licznik bez zmian, bez fokusu. OK: fokus, licznik +1.
5. Sonda: `Input.insertText` jednej litery na własnym połączeniu; do 8 s `/search`, `pageScreen` `search`, karty w `gallery`. Tekst nie idzie do dowodów.
6. `down` aż ring na karcie `gallery`, po drodze fokus pola znika. `right` po wierszu, `down` wiersz niżej, `left`, `up`, po każdym jeden ring. Zrzut `ring-results.png`. OK: do 8 s modal, ring na `play-button`, potem `right` do `previewModal-closebtn` i OK. Po 1 s ring na tej karcie bez klawisza, adres `/search`, brak `/watch`.
7. Sonda: `Page.navigate` na `/search?q=` z tą samą literą, nowy dokument, ponowna instalacja recordera (działa przed Home). Po 3 s pole bez fokusu, bez ringu. Pierwszy `down` stawia ring na pierwszej karcie `gallery`. Powrót na `/browse` przed Home.

Kod 0 = PASS, 1 = FAIL, 2 = nie dotyczy z powodem.

## Verification

Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), zidentyfikowane 2026-10-31. `MediaStation-PauseMeasure` w stanie `Ready`, `foreground.lock` brak. Sondy planowania po sobie posprzątały: kopii profilu i procesów Edge brak.

**Commands:**
- `npm ci` w `web/` -- kod 0.
- `dotnet build MediaStation.slnx -c Release` -- 0 ostrzeżeń, 0 błędów.
- `dotnet test MediaStation.slnx -c Release --no-build` -- wszystko przechodzi, 0 pominiętych.
- `npm test`, `npm run typecheck`, `npm run build:page` w `web/` -- kod 0.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` -- kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` -- kod 0 albo 2 z powodem w planie.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-screens.ps1` -- kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-action.ps1` -- kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-e2e.ps1` -- kod 0.

**Mutacje (każda ma oblać właściwy test, kod przywrócony):** ring na polu woła `focus()`; OK na polu woła `click()`; OK na polu bez `focus()`; drugie OK ponawia `focus()`; OK na ikonie bez `set(field)`; ukryty `input` jest celem; ukryta ikona jest celem; rzędy wejścia zaczynają od nagłówka; bez rzędów wejścia na stronie bez kart; bez `blur` przy opuszczeniu pola; `blur` także, gdy ring stoi; OK na linku zdejmuje ring; OK na wyniku zostawia ring; wyniki bez grupowania po `top`; `notification-bell` jest celem; autofokus bez `blur`; `blur` także przy nie pierwszym ekranie.

**Manual checks (if no CLI):**
- Obejrzeć `ring-header.png`, `ring-search-icon.png`, `ring-search-field.png`, `ring-results.png`: biały obrys z ciemną obwódką, cały na elemencie, nieprzycięty przez `nav`. Zrzuty zostają poza repo. TV i fizyczny pilot sprawdza odbiór epiki.

**Weryfikacja końcowa koordynatora, po poprawkach z przeglądu (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-10-31, świeża publikacja).** Ta tabela zastępuje liczby z Implementation Notes. `foreground.lock` nie istniał przed przebiegami, a `MediaStation-PauseMeasure` było w stanie `Ready`. Fizyczny pilot i TV: niedostępne w tym przebiegu, sprawdza je odbiór epiki.

| Polecenie | Wynik |
|---|---|
| `npm ci`, `npm test`, `npm run typecheck`, `npm run build:page` w `web/` | kody 0; 25 plików, 916 testów przechodzi |
| `dotnet build MediaStation.slnx -c Release` | kod 0; 0 ostrzeżeń, 0 błędów |
| `dotnet test MediaStation.slnx -c Release --no-build` | kod 0; 1844 przechodzi, 0 pominiętych |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0 |
| `tools/check-netflix-dpad.ps1` | kod 0, PASS; `netflix-dpad-evidence-20261031-180427`, razem z nowym krokiem wejścia w pole na `/search` |
| `tools/check-netflix-screens.ps1` | kod 0, PASS; `netflix-screens-evidence-20261031-180608` |
| `tools/check-browserhost-action.ps1` | kod 0, PASS; `browserhost-action-evidence-20261031-180730` |
| `tools/check-browserhost-e2e.ps1` | kod 0, 5 faz, 11 pass, 0 fail, 0 skipped; `browserhost-e2e-20261031-180749` |
| `git diff --stat <baseline_revision> -- src web/page/runtime/focus.ts` | pusto |
| `web/page/dist/runtime.js` | ma `search-suggestion-item-link`; nie ma `__msDeliver` ani `Tytuł` |

Przebieg `180427`: 10 propozycji, ring na nich stanął (`stopped` true). Świeży `/search` po 3 s: pole bez fokusu, 0 ringów, 48 kart, a pierwszy `down` stawia ring na pierwszym wyniku. Końcowo `[MediaStation]` 0, `keydown` 0, `webdriver` false. `measurements.jsonl` nie ma `q=`, `http` ani `jbv=`; dwa trafienia na `href` bez rozróżniania wielkości liter to nazwa pola `sameHref`. Po przebiegach nie ma działającego MediaStation, procesu Edge kontroli ani `apps.json.restore-bak`.

Zrzuty obejrzane, z przebiegu `180427`: `ring-header.png` (ring cały na linku, nieprzycięty przez `nav`), `ring-search-field.png` (ring cały na polu, rogi ostrzejsze niż zaokrąglony kontener), `ring-results.png` (ring cały na karcie w wierszu wyników). Zostają poza repo, w `%LOCALAPPDATA%\MediaStation\logs`, bo pokazują tytuły.

Gałęzie kodu 2 kontroli (brak sesji, `limit`, brak celów) nie wystąpiły w tych przebiegach, więc nie były wykonane na żywo. Próba kontrolna bez `blur` autofokusu pochodzi sprzed przeglądu (`netflix-dpad-evidence-20261031-174157`); kod `onScreen` od tamtej pory się nie zmienił.

**Mutacje na kodzie końcowym: 18 z 18 oblanych, `driver.ts` przywrócony (hash bez zmian), `focus-header.test.ts` znów przechodzi.** Lista z planu, przy czym „ukryty `input`” i „ukryta ikona” to tu jedna mutacja: usunięcie filtra `visibility` (obie osobno są oblane w Implementation Notes). Dwie dodatkowe: propozycje bez grupowania po `top`; rzędy wejścia bez propozycji i nagłówka. Mutacje narzędzia kontroli nie były wykonywane, poza wspomnianą próbą kontrolną.

## Auto Run Result

Status: built. Maszyna: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`). Ticket nie jest oznaczony jako `done`: robi to orkiestrator. Pilota i TV nie było, więc sprawdza je odbiór epiki.

**Podsumowanie.** Pilot dochodzi teraz do nagłówka Netflixa, ikony i pola wyszukiwania, propozycji i siatki wyników. Sam przejazd nad polem nie daje mu fokusu. Dopiero OK wchodzi w pole: na ikonie klika, a Netflix sam fokusuje pole, a na polu driver woła `focus()`. Zejście ringu z pola oddaje fokus. Pierwszy klawisz na stronie z kartami trafia w pierwszą kartę, a strona bez kart (`/latest`) daje ring w nagłówku. Autofokus Netflixa na świeżym `/search` jest zdejmowany przy pierwszym ekranie.

**Pliki.**
- `web/page/drivers/netflix/driver.ts` -- rzędy nagłówka, propozycji i wyników, rzędy wejścia, OK na polu, ikonie i linku, `blur`, autofokus.
- `web/page/drivers/netflix/focus-header.test.ts` (nowy) -- macierz planu na `browse.html` i `search.html`.
- `web/page/drivers/netflix/driver.test.ts` -- dwa testy bez `navigation`, żeby tytuły mówiły prawdę.
- `web/page/runtime/bundle.dom.test.ts` -- ring na polu bez `focusin`, OK z `focusin`, na zbudowanym bundlu.
- `web/scripts/sanitize-fixture.mjs`, `web/page/drivers/netflix/fixture-guard.ts`, `fixtures/browse.html`, `fixtures/search.html` -- nowe wartości, fixture'y z narzędzia.
- `tools/check-netflix-dpad.ps1` -- krok 10: nagłówek, ikona, pole, wyniki, wejście na `/search`, świeży dokument; Home to krok 11.
- `architecture-mediastation/architecture-mediastation.md`, `.memlog.md` -- AD-6, pomiary, zapis dla wpisu 20.

**Wyniki przeglądu.** 38 zgłoszeń: 0 high, 0 medium, 35 low, 2 false, 1 maybe-false. Bez `intent_gap`, `bad_plan` i odroczeń. Każde zgłoszenie ma wiersz w Review Triage Log.
- Poprawione: 21 wierszy `low`, czyli 11 odrębnych poprawek: propozycje przez `lineRows` z testem zawiniętych, test `/search` z otwartym polem i żywy krok wejścia, ograniczona pętla w testach, usunięte dwa puste testy, dokładniejsza asercja po zniknięciu linku, dwa testy `driver.test.ts`, cisza strony przed każdą nawigacją kontroli, asercja propozycji, `focusin` w marszu po wynikach wraz z opisem, kod 2 tylko bez kart, AD-6.
- Odrzucone jako `low`, z powodem w Triage Log: ring na ukrytym polu (2 wiersze); `firstScreen` zużyty przez inny ekran (2 wiersze); OK i `onScreen` bez `blur` (2 wiersze); OK na linku i propozycji bez żywego przebiegu; niestabilny `key` wiersza wyników; bramka albo `limit` w kroku 10 dające FAIL; rząd tracący karty pod ringiem; OSK dostępne tylko przez `focusin`; korzystna kolejność w teście autofokusu; atrapa Netflixa w teście; jedno OK na ikonie wobec J3.
- Odrzucone jako `maybe-false`: pole podmienione przez klik ikony.
- Odrzucone jako `false`: `nav-*` poza `BROWSE_PATH`; dowody poza repo.

**Follow-up review: nie.** Pierwszy przebieg poprawił 0 high, 0 medium i 11 poprawek `low`, a próg to `high` albo dwa `medium`.

**Weryfikacja.** Tabela końcowa w Verification: 916 testów `web`, 1844 testy .NET, build, typecheck, publikacja, cztery żywe kontrole z kodem 0, 18 mutacji, obejrzane zrzuty.

**Ryzyka, które zostają.**
- Autofokus zależy od kolejności: `blur` działa, gdy pierwszy `screen` przychodzi po `focusin` Netflixa. Tak było w 5 przebiegach na UM760, ale nic tego nie wymusza. Przy odwrotnej kolejności pole trzyma fokus do pierwszej strzałki. Wpis 20 musi przy `textFocus` znieść oba przypadki, co zapisuje AD-6, bo inaczej świeży `/search` otworzy OSK bez OK.
- Świeży `/search` za bramką profili albo z otwartym modalem nie zdejmuje autofokusu. Aplikacja startuje na `/browse`, więc to rzadka ścieżka.
- Ring, którego rząd stracił wszystkie widoczne karty, idzie do nagłówka, a nie na pierwszą kartę. Następny klawisz w dół wraca na karty.
- Klik propozycji nie jest zmierzony ani sprawdzony na żywo. Po przerysowaniu linków ring wraca przy następnym klawiszu.
- Propozycje poza ekranem w poziomie są nieosiągalne. Pomiar ma 10 linków na ekranie przy jednym zapytaniu.
- Dzwonek, profil dzieci, menu profilu i przycisk czyszczenia pola nie są celem pilota: to decyzja tego planu, do oceny przy odbiorze.
- Na polu ring ma promień z fallbacku 4 px, ostrzejszy niż kontener pola. TV, fizyczny pilot i dystans 3 m sprawdza odbiór epiki.
- Gałęzie kodu 2 kontroli nie były wykonane na żywo.
- Node 24.20.0 jest poniżej `engines` (>=24.22.0); npm tylko ostrzega.
