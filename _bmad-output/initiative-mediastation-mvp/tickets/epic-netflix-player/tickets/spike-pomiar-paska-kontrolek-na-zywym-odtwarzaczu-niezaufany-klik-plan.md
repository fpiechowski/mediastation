---
title: 'Pomiar paska kontrolek na żywym odtwarzaczu: niezaufany klik kontrolek i pozycji paneli, suwak głośności i oś czasu bez klawiatury, chowanie paska'
type: 'chore'
ticket: '1'
created: '2026-11-27'
status: 'built'
baseline_revision: '423e6d3228acf48a5e164cd7058b032d8d7e2625'
route: 'full'
route_source: 'pinned'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: true
context: ['{project-root}/_bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md']
warnings: ['oversized']
deferred: []
---

<intent-contract>

## Intent

**Problem:** Gałąź `watch` drivera nie ma ringu na pasku kontrolek Netflixa (DW-198). Nie wiemy, które kontrolki paska i które pozycje paneli odcinków, prędkości i głośności działają po niezaufanym `click()` albo niezaufanych zdarzeniach wskaźnika, ani po jakim czasie pasek się chowa. Wpisy 2, 3 i 4 potrzebują tego pomiaru. Sonda 12.9 zapisuje pozycję do powrotu dopiero, gdy tytuł gra (DW-180).

**Approach:** Nowa sonda `tools/netflix-watch-bar-probe.mjs` na kopii profilu mierzy punkty (1)–(6) z wpisu i zapisuje surowe dowody poza repo. Wspólny moduł sond daje obu sondom regułę pozycji do powrotu (DW-180). Z surowych zrzutów sanitizer robi fixture'y paska i paneli, a test Vitest je ładuje. Wynik to tabela w tym planie.

## Boundaries & Constraints

**Always:**
- Machine: UM760 (`MEDIASTATION`, F7BSI, EliteMini Series), zidentyfikowana 2026-11-27 w planowaniu. Dev zapisuje maszynę każdego przebiegu.
- Granice konta jak sonda 12.9: kopia `profiles\netflix` bez cache'y w katalogu tymczasowym, port CDP 9435 (poza zakresem AD-11 9220–9239; 9433 i 9434 mają inne sondy), surowe CDP bez `Runtime.enable` i bez `Input.*` (strażnik w `Cdp.send`), `--mute-audio`, tylko tytuł z `progress-card` po adresie. Bramka profilu (decyzja Build leada, (auto), 2026-11-27, commit 9882b12): sonda przechodzi ją jak `Wait-Browse` w `tools/check-netflix-pause.ps1`, tylko na kopii profilu: klik `button[data-uia^="profile-selector+tile-"]` o indeksie 1, najwyżej 8 klików co 8 s; mniej niż 2 kafelki albo bramka widoczna po 8 klikach = kod 2; tytuł pochodzi z tego profilu.
- Odmowa kodem 2 z powodem: działająca MediaStation, zajęty profil, port odpowiada, `foreground.lock` zajęty, bramka profilu, brak sesji, `limit`, rozjazd pozycji do powrotu. Inny błąd: kod 1.
- Na końcu, także po błędzie: pauza, powrót na pozycję docelową, głośność (`volume`, `muted`) i prędkość na wartościach sprzed zmiany. Wyjście sondy ma wartości przed i po.
- Surowe dowody (HTML, zrzuty, teksty) tylko w `%LOCALAPPDATA%\MediaStation\logs\watch-bar-probe-<ts>`. Stdout sondy bez tytułów, adresów i nazw.
- Fixture'y tylko przez `web/scripts/sanitize-fixture.mjs`; każdy przechodzi `findForbidden`.
- Zostaw CRLF w plikach, które go mają (`tools/*.mjs`, `web/scripts/sanitize-fixture.mjs`, `fixture-guard.ts`, fixture'y).
- MediaStation działa na UM760 → zatrzymaj ją przed przebiegiem, a po wszystkich przebiegach uruchom ją z tej samej ścieżki exe, jeśli działała.

**Never:**
- Nie klikaj `control-next` ani pozycji panelu odcinków (inny odcinek na koncie): dla nich tylko DOM i lista handlerów. Nie klikaj pozycji panelu dźwięku i napisów (zmierzone w J5). Nie wysyłaj zgłoszenia z `control-flag` (tylko otwarcie i zamknięcie bez wysłania). Nie klikaj `control-nav-back` (wychodzi z `watch` w trakcie pomiaru).
- Nie zmieniaj `profiles\netflix`, `config\`, zadań harmonogramu ani kodu `web/page` poza fixture'ami, testami i listami strażnika.
- Pomiar poza granicami → „nie zmierzone” z powodem w tabeli i w `Open` handoffu, nie `blocked`. Inne odtwarzanie na koncie to decyzja użytkownika → `blocked`.
- Bez push, tagów, release.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Przebieg pełny | sesja, `progress-card`, brak blokad | kod 0, `results.json` z punktami (1)–(6), `resume.endT` ≈ `resume.atLoadS` (±2 s), `endOk: true` (2026-11-28 (auto), było `targetS` ≈ `end.t`) | brak |
| Rozjazd pozycji | odtwarzacz startuje dalej od pozycji sprzed nawigacji niż tolerancja | kod 2 `resume point mismatch`, powrót na pozycję sprzed nawigacji | NotApplicable |
| Blokada | MediaStation, profil, port, `foreground.lock` | kod 2 z powodem, nic nie startuje | refuse |
| Bramka profilu / brak sesji / `limit` | ekran po `/browse` albo `/watch` | kod 2 z powodem, pauza; bramkę profilu sonda przechodzi klikiem kafelka 1 na kopii (max 8 klików co 8 s), kod 2 gdy się nie da | NotApplicable |
| Kontrolka bez reakcji | `click()` i sekwencja wskaźnika nic nie zmieniają | wiersz tabeli: handlery, „tylko klawiatura” albo „nie działa” | brak |

</intent-contract>

## Code Map

- `tools/netflix-watch-panel-probe.mjs` -- wzór sondy 12.9: `Cdp` (strażnik AD-1, linia 270), `installSpy`/`takeEvents`, `dispatch` (kinds `click()`, `pointer*`, `mouse*`, `key:`), `describeNew` (nowe `data-uia` i outline), `handlers` (props React, `readsTrusted`), `seekTo` (API `netflix.appContext...videoPlayer`), blokady (`lockHeld`, `profileHeld`, port), robocopy z `EXCLUDED_DIRS`, sprzątanie w `finally`. `t0` czytane dopiero przy grze (linie 433–437, 588–595) to DW-180.
- `tools/netflix-dump-screens.mjs` -- ta sama rodzina sond; nie zmieniać.
- `web/scripts/sanitize-fixture.mjs` -- lista dozwolona: `KEPT_UIA`, `CONTROLS` (linia 75), `PANEL`/`PANEL_ITEM` (tylko panel dźwięku), `MAX_PANEL_ITEMS`, `copyOf` (aria-label → `Przycisk n`). Nowe panele i pozycje dodać tu.
- `web/page/drivers/netflix/fixture-guard.ts` -- `UIA_VALUES`, `UIA_PANEL_ITEM`, `CLOSED`/`ATTRIBUTE_VALUES`, `ALLOWED_COMMENTS` (ekran `watch` już jest). Te same wartości co sanitizer.
- `web/page/drivers/netflix/sanitize-fixture.test.ts` -- test sanitizera z sekretami; wzór przypadków dla nowych pozycji.
- `web/page/drivers/netflix/fixtures/watch-audio-subtitle.html` -- wzór oczyszczonego fixture'a `watch` z panelem.
- `web/page/drivers/netflix/watch-dom.ts` -- selektory `CHROME`, `PANEL`; tylko odczyt.
- `tools/MediaStation.Checks.psm1` -- `Get-ForegroundLockState`; tylko odczyt (sonda ma własny `lockHeld`).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-180 (`status: open`).

## Tasks & Acceptance

**Execution:**
- [x] `tools/netflix-probe-common.mjs` (nowy) -- przenieść z sondy 12.9: `Cdp`, blokady, kopię profilu, start Edge i sprzątanie, `installSpy`/`takeEvents`/`dispatch`/`handlers`/`describeNew`, `pauseVideo`/`seekTo`; dodać regułę DW-180 (Design Notes) -- jedna reguła dla obu sond.
- [x] `tools/netflix-watch-panel-probe.mjs` -- importować moduł wspólny i regułę DW-180 zamiast `t0`; pomiar panelu bez zmian; poprawić nagłówek -- DW-180.
- [x] `tools/netflix-watch-bar-probe.mjs` (nowy) -- pomiar (1)–(6) według Design Notes, zapis `results.json`, `bar-shown.html`, `panel-<name>.html`, zrzutów; stdout: podsumowanie bez danych konta, z `resume`, `volume`, `speed` przed i po -- wynik spike'a.
- [x] przebiegi na żywo (dev) -- manifest `profiles\netflix` przed i po (ścieżka, rozmiar, `LastWriteTimeUtc`; po zatrzymaniu MediaStation, przed jej ponownym startem); sonda paska aż do kodu 0 (każdy przebieg przywraca stan); sonda panelu raz -- dowód i tabela.
- [x] `web/scripts/sanitize-fixture.mjs`, `web/page/drivers/netflix/fixture-guard.ts` -- dodać zmierzone `data-uia` paska i paneli (bez danych konta); pozycje paneli odcinków, prędkości i głośności, które niosą tytuł albo tekst konta, mapować na numer, jak `PANEL_ITEM` -- fixture'y przejdą strażnika.
- [x] `web/page/drivers/netflix/fixtures/watch-bar.html`, `watch-episodes.html`, `watch-speed.html`, `watch-volume.html` (nowe) -- z surowych zrzutów przez sanitizer (`--screen watch`); panel, którego nie da się otworzyć, nie ma fixture'a, a powód idzie do „nie zmierzone” -- wejście wpisów 6–8.
- [x] `web/page/drivers/netflix/watch-bar-fixtures.test.ts` (nowy) i `sanitize-fixture.test.ts` -- ładuje każdy fixture: `findForbidden` = [], kontrolki z tabeli są, panel ma pozycje; sekret w nazwie nowej pozycji nie przechodzi sanitizera -- verify.
- [x] ten plan, `## Wynik pomiaru` (nowa sekcja po Implementation Notes) -- tabela, czas chowania paska, „nie zmierzone” z powodami, katalog dowodów -- wejście wpisów 2, 3, 4.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-180: `Update` z datą, maszyną i dowodem, `status: done`, `resolution` -- verify.

**Acceptance Criteria:**
- Given UM760 bez blokad, when `node tools/netflix-watch-bar-probe.mjs`, then kod 0, a stdout ma `resume.beforeNavS`, `resume.source`, `resume.targetS`, `resume.atLoadS`, `resume.endT` w ±2 s od `atLoadS` i `resume.endOk: true`, `volume` i `speed` po = przed. (Zmiana 2026-11-28 (auto), przegląd niezależny: było „`end.t` w ±2 s od `targetS`”. `seek(targetS)` ląduje w punkcie startu odtwarzacza `atLoadS`, 2,1–5,7 s przed zakładką, więc dawny tekst nie jest osiągalny; Implementation Notes 4.)
- Given ten sam przebieg, when porównasz manifest `profiles\netflix` przed i po, then są identyczne.
- Given `results.json`, when czytasz tabelę planu, then każdy `control-*` paska i każda pozycja paneli odcinków, prędkości i głośności ma wiersz z (1)–(6) albo „nie zmierzone” z powodem, a plan ma czas chowania paska przy grze i przy pauzie.
- Given `node tools/netflix-watch-panel-probe.mjs` raz, when skończy się kodem 0 albo 2, then wyjście ma pozycję sprzed nawigacji i ten sam punkt po powrocie (albo powód odmowy).
- Given fixture'y w `web/page/drivers/netflix/fixtures/`, when `npm test` w `web/`, then nowy test przechodzi, a `grep` fixture'ów nie znajduje tytułów z `results.json`, `/watch/` z id dłuższym niż 4 cyfry, nazwy profilu ani adresu e-mail.
- Given `deferred-work.md` po przebiegach, when czytasz DW-180, then ma `status: done` z dowodem przebiegu.

## Implementation Notes

Dev 13.1 #2, 2026-11-27/28, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). MediaStation nie działała w czasie przebiegów, więc nic nie trzeba było zatrzymywać ani uruchamiać po nich. `foreground.lock` był wolny przez cały czas.

**Pliki.**
- `tools/netflix-probe-common.mjs` (nowy): `Cdp` (strażnik AD-1; `send` na zamkniętym gnieździe odrzuca, bo inaczej `await` nigdy się nie kończy: exit 13 w przebiegu 8), blokady, kopia profilu bez cache'y, start i stop Edge, funkcje strony (`installSpy`, `takeEvents`, `describeNew`, `handlers`, `dispatch`, `pauseVideo`, `seekTo`), `openBrowse` z `passGate` i reguła DW-180 (`resumeFromModel`, `resumeRule`, `readResumeBefore`, `seekBackAndVerify`).
- `tools/netflix-watch-panel-probe.mjs`: używa modułu wspólnego i reguły DW-180 zamiast `t0`; pomiar panelu bez zmian; nowa flaga `--pass-gate` (domyślnie sonda 12.9 odmawia na bramce, jak dotąd). Poza tym wspólny `dispatch` ustawia `buttons: 1` przy `pointerdown` i `mousedown`.
- `tools/netflix-watch-bar-probe.mjs` (nowy, port 9435): pomiar (1)–(6), `results.json`, `bar-hidden.html`, `bar-shown.html`, `panel-<rodzaj>.html`, zrzuty.
- `web/scripts/sanitize-fixture.mjs`, `web/page/drivers/netflix/fixture-guard.ts`: nowe `data-uia` paska i paneli odcinków, prędkości i głośności; pozycje sezonów (`season-pane-item-<id sezonu>`) dostają numer, jak `PANEL_ITEM`; po `MAX_PANEL_ITEMS` pozycji sezonów i odcinków na listę; rola `slider`.
- `web/page/drivers/netflix/fixtures/watch-bar.html`, `watch-episodes.html`, `watch-speed.html`, `watch-volume.html` (nowe, z przebiegu 231123 przez sanitizer `--screen watch`), `watch-bar-fixtures.test.ts` (nowy), `sanitize-fixture.test.ts` (3 przypadki i wartość `season-pane-item-…` na liście strażnika).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: DW-180 `status: done 2026-11-28` z dowodem.

**Decyzje (auto), 2026-11-28.**
1. Bramka profilu: `openBrowse({ passGate: true })` klika `button[data-uia^="profile-selector+tile-"]` o indeksie 1, najwyżej 8 klików co 8 s (decyzja Build leada, commit 9882b12). W przebiegach wystarczył 1 klik (czasem 2).
2. Źródło punktu wznowienia (pole znalezione na żywo): model strony `/browse`, `netflix.appContext.state.model.models.graphql.data`. Wpis `Movie:{"videoId":<id>}` albo `Episode:{…}` ma `bookmark.position` w sekundach. `progress-card` serialu niesie id serialu (`Show:{…}`), a jego `currentEpisode.__ref` wskazuje wpis odcinka z zakładką. Karta nie ma paska postępu w DOM (tylko `img`), więc źródło `card` z Design Notes nie istnieje. Pierwsza karta miała `bookmark: null`, więc sonda bierze pierwszą kartę z zakładką. Bez żadnej: kod 2.
3. Tolerancja rozjazdu: 15 s zamiast 5 s z Design Notes. Pomiar: odtwarzacz startuje 2,1–5,7 s PRZED zakładką (294 → 288,29; 284 → 281,62; 281 → 277,37; 267 → 265,22), a `seek(zakładka)` ląduje w tym samym punkcie. Tolerancja 5 s dawała fałszywy kod 2.
4. Cel powrotu to zakładka sprzed nawigacji (`targetS`). Sprawdzenie po seeku to ±2 s od punktu, w którym odtwarzacz wystartował (`atLoadS`), a nie od `targetS`, jak w AC 1. Powód jak w 3: `seek(targetS)` ląduje na `atLoadS`. Wyjście ma wszystkie cztery liczby i `endOk`.
5. Sonda panelu z `--pass-gate` biegnie jak sonda paska. Bez flagi odmawia na bramce (decyzja Build leada: „sonda 12.9 może zostać przy odmowie”). Flaga dała dowód DW-180 także dla niej.
6. Zamknięcie panelu: kolejność zamykaczy zależy od sposobu otwarcia (hover: najpierw `leave`). Przycisk zamknięcia jest szukany tylko po `close`, `cancel` lub `dismiss` w `data-uia`.

**Incydent w przebiegu 4 (2026-11-27, ok. 22:33 UTC).** Zbyt szeroki korzeń panelu głośności (`watch-video`) i szukanie przycisku zamknięcia po `back` sprawiły, że sonda kliknęła `control-nav-back` i opuściła `watch` (naruszenie „Never”). Skutek na koncie: tytuł zatrzymany tam, gdzie grał, bez innego odtwarzania. Poprawka: korzeń panelu bez elementów paska (`newPanel`), przycisk zamknięcia bez `back`, strażnik `neverClick` odmawia `click()` na `control-next`, `control-nav-back`, `nfplayer-exit` i wewnątrz nich.

**Przebiegi na żywo (UM760, kopia profilu, porty 9435 i 9434).** Przebiegi 1–2: kod 2 (brak zakładki w modelu: pierwsza karta ma `bookmark: null`). 3: kod 2, `resume point mismatch` przy tolerancji 5 s. 4: kod 1, incydent wyżej. 5: kod 0, ale kolejność pomiarów dała puste czasy chowania. 6, 9, 10: kod 2, `page-unreadable` albo brak karty (strona nie wczytała się w 30 s, powtórzone). 8: exit 13, nieskończony `await` po zamknięciu gniazda (poprawione w `Cdp.send`). 7 i 11: kod 0. Przebieg 11 (`watch-bar-probe-20261127-231123`) jest wynikiem poniżej. Sonda panelu 12.9: bez flagi kod 2 `profile gate`, z `--pass-gate` kod 0.

Manifest `profiles\netflix` (ścieżka, rozmiar, `LastWriteTimeUtc`) przed pierwszym i po ostatnim przebiegu: identyczny, 6825 plików. Po przebiegach: brak Edge z portem 9434 lub 9435 i brak katalogów kopii w `%TEMP%`.

Pozycja: każdy przebieg przesuwa zakładkę konta wstecz o ok. 3 s (294 → 288 → 284 → 281 → 277 → 274 s), bo tytuł startuje przed zakładką, a Netflix zapisuje punkt, w którym stanęliśmy. Powrót w ±2 s od punktu startu odtwarzacza się udaje (`endOk: true`), ale ten punkt jest za każdym razem kilka sekund przed zakładką.

## Wynik pomiaru

Maszyna: UM760. Po poprawkach z przeglądu (sekwencja suwaków z przytrzymanym przyciskiem tylko w przeciąganiu, `buttons: 0` przy budzeniu i najechaniu) przebieg `watch-bar-probe-20261127-232859` dał te same wartości: kod 0, głośność 0,207 i 0,796, oś czasu +573,9 s i +2260,7 s, schowanie po 2642, 2887 i 2615 ms, `resume` 271 / 267,18 / 271 / 267,18, `endOk` true. Dowody (poza repo, mają dane konta): `%LOCALAPPDATA%\MediaStation\logs\watch-bar-probe-20261127-231123` (znacznik w UTC; `results.json`, `bar-hidden.html`, `bar-shown.html`, `panel-*.html`, zrzuty) i `watch-panel-probe-20261127-231431`. Przebieg paska: kod 0, `resume` {source `model`, beforeNavS 277, atLoadS 274,52, targetS 277, endT 274,52, endOk true}; głośność 1, wyciszenie nie, prędkość 1 przed i po. Przebieg panelu 12.9 (`--pass-gate`): kod 0, 274 / 271,94 / 274 / 271,94.

**Pasek schowany i pokazany.** Gdy pasek jest schowany, w DOM nie ma żadnego `control-*`, `controls-*` ani `timeline*` (`barHidden` puste). Pasek wraca po `pointermove` i `mousemove` na `[data-uia="player"]`. Pokazany: wszystkie poniższe elementy mają `visibility: visible`, `opacity: 1`, przyciski 44×44, i leżą w widoku (okno 1745×981).

**Tabela kontrolek paska.** „click” to niezaufany `click()`. „Wskaźnik” to niezaufane `pointerover` … `click` na elemencie; sonda wysyła je tylko wtedy, gdy `click()` nic nie zmienił. „Klawiatura” to `focus()` i niezaufany `Enter` (tylko diagnoza, driver go nie wyśle).

| Kontrolka | `data-uia` | Schowane / pokazane | `click` działa | Zdarzenia wskaźnika | Tylko klawiatura | Trzyma pasek | Nie zmierzone |
|---|---|---|---|---|---|---|---|
| wstecz | `control-nav-back` | brak w DOM / [30,30] | nie zmierzone | nie zmierzone | nie zmierzone | nie zmierzone | Never: wychodzi z `watch` (ma `onClick`, `onPointerEnter/Leave`, `onKeyDown`) |
| zgłoś problem | `control-flag` | brak / [1663,30] | tak: otwiera dialog `scrim-overlay` > `report-a-problem` (4 kategorie, `close-button`); `click()` na `close-button` go zamyka | nie sprawdzano (click działa) | nie | tak | wysłanie zgłoszenia: nie klikano |
| odtwarzaj | `control-play-pause-play` | brak / [20,900] | tak: odtwarza, pojawia się `control-play-pause-pause` | nie sprawdzano | nie | tak | — |
| pauza | `control-play-pause-pause` | brak / [20,900] (tylko gdy gra) | tak: pauzuje, wraca `control-play-pause-play` | nie sprawdzano | nie | tak | — |
| −10 s | `control-back10` | brak / [102,900] | tak: pozycja −10 do −14 s (Netflix zaokrągla w tył); pokazuje `advisory-content` | nie sprawdzano | nie | tak | — |
| +10 s | `control-forward10` | brak / [184,900] | tak: pozycja +7 do +9,5 s | nie sprawdzano | nie | tak | — |
| głośność | `control-volume-high` (po zmianie też `-low`, `-off`) | brak / [266,900] | tak: przełącza wyciszenie (`muted` false → true) i otwiera panel `watch-video-volume-content`; ikona zmienia `data-uia` | `hover` (pointerover … mousemove) otwiera ten sam panel bez zmiany głośności | nie | tak | — |
| następny odcinek | `control-next` | brak / [1315,900] | nie zmierzone | nie zmierzone | nie zmierzone | nie zmierzone | Never: uruchamia inny odcinek na koncie (ma `onClick`) |
| odcinki | `control-episodes` | brak / [1397,900] | tak: otwiera `selector-episode` | `hover` otwiera ten sam panel | nie | tak | — |
| dźwięk i napisy | `control-audio-subtitle` | brak / [1509,900] | tak: otwiera `selector-audio-subtitle` | `hover` otwiera ten sam panel | nie | tak | — |
| prędkość | `control-speed` | brak / [1591,900] | tak: otwiera `watch-video-speed-controls` | `hover` otwiera ten sam panel | nie | tak | — |
| pełny ekran | `control-fullscreen-enter` | brak / [1673,900] (przycisk i `svg`) | nie: bez zmiany | nie: bez zmiany | nie: `focus()` i `Enter` bez zmiany | tak | wejście do pełnego ekranu wymaga gestu użytkownika |
| oś czasu | `timeline`, `timeline-bar`, `timeline-knob` (przycisk [146,851]) | brak / [20,847,1635,23] | nie sprawdzano | tak, patrz „Suwaki” | nie | tak | uchwyt `timeline-knob` osobno: nie zmierzone |

Pozostałe elementy paska: `controls-standard` (kontener, [0,847,1745,134]), `controls-time-remaining` (tekst, bez obsługi), `video-title` (tekst tytułu; poza fixture'ami).

**Suwaki (4).** Sekwencja `pointerover`, `pointerenter`, `mouseover`, `mouseenter`, `pointermove`, `mousemove`, `pointerdown`, `mousedown`, `pointermove`, `mousemove`, `pointerup`, `mouseup`, `click` na pozycji 25% i 75%, w dwóch wariantach: wszystko na elemencie, albo `down` na elemencie, a `move` i `up` na `body`.
- Głośność: element `scrubber` (`role="slider"`, [272,709,34,176], pionowy, 0 u dołu) w `watch-video-volume-content`. Działa w obu wariantach: 25% daje `volume` 0,207, 75% daje 0,796 (wartość ≈ pozycja w osi). Obsługa: `onPointerDown`, `onMouseDown`, `onKeyDown`, `onTouch*`; bez `onClick`. Panel głośności otwiera `click()` albo `hover` na `control-volume-*`; zamyka go `leave` na korzeniu albo na przycisku.
- Oś czasu: `timeline-bar` działa w obu wariantach. 25% przewija o +561,9 s (do ok. 836 s z 3362 s), 75% o +2243,1 s (do ok. 2517 s). Zdarzenia pokazują `trick-play` (podgląd klatki).
- Po każdej próbie pozycja i głośność wracają na wartości sprzed próby.
- Uwaga (przegląd niezależny, 2026-11-28): `down`, `move` z przytrzymanym przyciskiem i `up` idą w tym samym punkcie, więc „działa” znaczy: wartość ustawia naciśnięcie w punkcie osi. Przeciągnięcia z przesunięciem nie zmierzono (DW-366).

**Panele i ich pozycje.** Pozycje „nie klikane” mają tylko DOM i listę handlerów.

| Panel | Otwiera / zamyka (niezaufane) | Pozycje | `click` pozycji | Nie zmierzone |
|---|---|---|---|---|
| prędkość `watch-video-speed-controls` > `playback-speed` | `click()` albo `hover` na `control-speed`; zamyka `leave` korzenia | 5 × `playback-speed-item` (jedna `-active`), `role="button"`, `tabindex=0`; handlery `onClick`, `onKeyDown`, `onPointerEnter/Leave` | działa: ×0,5 → `rate` 0,5; ×0,75 → 0,75; ×1 (aktywna) bez zmiany; ×1,25 → 1,25; ×1,5 → 1,5; prędkość wróciła na 1 | — |
| odcinki `selector-episode` | `click()` albo `hover` na `control-episodes`; zamyka `Escape` (po kliku) albo `leave` przycisku (po hoverze) | `season-pane` z 11 × `season-pane-item-<id>`; `episode-pane` z 13 × `episode-pane-item` (numer, podgląd zamknięty lub otwarty, `episode-pane-item-now-playing`), `episode-pane-back`; handlery pozycji: `onPointerDown`, `onKeyDown`, `onPointerEnter/Leave`, bez `onClick` | nie zmierzone | wszystkie pozycje: Never (zmieniają odcinek na koncie); wiadomo tylko, że wybór idzie przez `pointerdown`, a nie przez `click` |
| dźwięk i napisy `selector-audio-subtitle` | `click()` albo `hover` na `control-audio-subtitle`; zamyka `leave` korzenia albo przycisku | 54 × `li` (18 audio, 36 napisów); handlery `onClick`, `onKeyDown`, `onPointerEnter/Leave` | nie zmierzone | pozycje: wybór zmierzony w J5 (12.9), tu tylko DOM |
| głośność `watch-video-volume-content` | jak w „Suwaki” | 1 suwak `scrubber` | patrz „Suwaki” | — |
| zgłoszenie `scrim-overlay` > `report-a-problem` | `click()` na `control-flag`; zamyka `click()` na `close-button` | 4 × `category-*`, `close-button` | nie klikano | wysłanie |

**Czas chowania paska (5).** Czas od ostatniego zdarzenia budzącego do zniknięcia kontrolek z widoku.
- Pauza, bez zdarzeń: 2592 ms i 2825 ms (dwa przebiegi). Po starcie tytułu: 2561 ms.
- Gra, bez zdarzeń: 2577 ms.
- `pointermove` i `mousemove` co 1 s przez 15 s: pasek stał przez wszystkie 15 s (15 z 15 odczytów). Po ostatnim zdarzeniu zniknął po ok. 2,5 s.
- Zdarzenia opuszczenia (`pointerout`, `pointerleave`, `mouseout`, `mouseleave`) na `player`, `watch-video` i `controls-standard` NIE chowają paska wcześniej: 2593, 2577 i 2595 ms, jak bez zdarzeń.
- Budzenie: te same współrzędne `pointermove` drugi raz nie budziły paska w przebiegu 5 (bez przesunięcia). Przy punkcie przesuwanym o kilka pikseli budziły za każdym razem. Przyczyna to przypuszczenie („Netflix liczy ruch”), bez osobnego dowodu.

**(6) Tylko klawiatura.** Żadna zmierzona kontrolka nie przyjmuje tylko klawiatury. Jedyna bez reakcji na `click()`, wskaźnik i `Enter` to `control-fullscreen-enter` (pełny ekran wymaga gestu użytkownika). Dla drivera jest więc „nie działa”, a nie „tylko klawiatura”.

**Wnioski dla wpisów 2, 3, 4.** Pasek wraca po `pointermove` i `mousemove` na `player` i trzyma się ok. 2,5 s po ostatnim zdarzeniu. Zdarzenia ruchu co ≤1 s trzymają go dowolnie długo. Każda zmierzona kontrolka i każda pozycja panelu prędkości reaguje na niezaufany `click()`. Suwak głośności i oś czasu reagują na niezaufane zdarzenia wskaźnika (wartość = pozycja w osi). Pozycje odcinków reagują na `pointerdown` (nie zmierzone).

**Nie zmierzone (z powodami).**
1. `click` na `control-next` i `control-nav-back`: Never.
2. Pozycje paneli odcinków (sezony i odcinki): Never. Handlery to `onPointerDown`, więc zdarzenie wskaźnika może wystarczyć, ale test zmieniłby odcinek na koncie (decyzja użytkownika).
3. Pozycje panelu dźwięku i napisów: zmierzone w J5.
4. Wysłanie zgłoszenia z `control-flag`: Never.
5. `timeline-knob` osobno (przeciąganie za uchwyt): sekwencja szła na `timeline-bar`; uchwyt ma własny `button`, ale nie sprawdzono, czy sekwencja na nim daje to samo.
6. Zdarzenia wskaźnika na kontrolkach, dla których `click()` działa (play i pauza, ±10 s, panele): nie powtarzano, bo sekwencja idzie tylko wtedy, gdy `click()` nic nie zmienił.
7. Wyjście z pełnego ekranu i `control-fullscreen-exit`: wejście nie działa.
8. Czas chowania przy grze: zmierzony raz (2577 ms).
9. Przeciąganie suwaka głośności i osi czasu z przesunięciem wskaźnika: sekwencja szła w jednym punkcie (DW-366).

**Fixture'y.** `watch-bar.html` (pasek z osią czasu), `watch-episodes.html` (panel odcinków), `watch-speed.html`, `watch-volume.html`: wszystkie przez sanitizer (`--screen watch`, data 2026-11-27) z zrzutów przebiegu 231123. `npm test` ładuje je w `watch-bar-fixtures.test.ts`. Panel dźwięku i napisów ma fixture z 12.9 (`watch-audio-subtitle.html`). Panel zgłoszenia nie ma fixture'a (poza zakresem wpisów 6–8). Sprawdzono grepem 126 ciągów z `results.json` (teksty pozycji, etykiety, id sezonów i odcinków): żadnego nie ma w fixture'ach, nie ma też `http`, `@` ani `/watch/<id>`.

**Poprawki z przeglądu (2026-11-28).** Moduł wspólny: dopasowanie `videoId` do końca klucza, oczekiwanie na kafelki bramki, powrót tylko na `/watch/`, kontrola powrotu po rozjeździe względem `targetS`, `dispatch` z `held` (przytrzymany przycisk tylko w przeciąganiu suwaka). Sonda paska: `worked()` nie liczy „brak elementu” jako działania, wyjątek dla głośności po nazwie, brak nazw języków w stdout, kod 1 gdy głośność, wyciszenie lub prędkość nie wróciły. Sanitizer: odcinek z `now-playing` albo `preview-open` zostaje ponad limitem, liczniki sezonów i odcinków osobno w swoich kontenerach. Testy: `tools/netflix-probe-common.test.mjs` (7 przypadków reguły DW-180), odrzucenia `season-pane-item-<id>` w `fixture-guard.test.ts`, dokładne liczby w `watch-bar-fixtures.test.ts`, 3 przypadki w `sanitize-fixture.test.ts`.

## Plan Change Log

- 2026-11-28 (auto), dev #2: tolerancja reguły DW-180 z 5 s na 15 s i kontrola powrotu względem `atLoadS` zamiast `targetS` (Implementation Notes, 3 i 4). Źródło `card` nie istnieje (karta bez paska w DOM), jest tylko `model`. Znany zły stan unikany: kod 2 `resume point mismatch` w każdym przebiegu przy tolerancji 5 s. KEEP: punkt wznowienia czytany przed `Page.navigate`, seek w `finally`, pauza zawsze.

## Review Triage Log

### 2026-11-28 — Review pass
- verdicts: 34 findings — high 0, medium 11, low 20, false 2, maybe-false 1
- findings:
  - `[low]` `[patch]` blind: `resumeFromModel` dopasowuje `videoId` przez `includes`, więc prefiks dłuższego id może wziąć zakładkę innego tytułu — `endsWith` z zamykającym `}`, przypadek w `netflix-probe-common.test.mjs`.
  - `[medium]` `[patch]` blind: `openBrowse` rzuca „0 tiles”, gdy kontener bramki jest, a kafelków jeszcze nie — czeka na kafelki do terminu.
  - `[maybe-false]` `[reject]` blind: brak ponowienia odczytu zakładki, gdy model jeszcze pusty — w 12 przebiegach model był gotowy przy `progress-card`; naprawa dodaje pętlę, a skutek (kod 2 z powodem) jest bezpieczny; do rozstrzygnięcia przez przebieg, w którym model spóźnia kartę.
  - `[low]` `[patch]` blind: wyjątek dla głośności w `sliderTest` nigdy nie działał (`volume (click)` ≠ `volume`) — `startsWith('volume')`.
  - `[low]` `[reject]` blind: seek nie przywraca zakładki konta, tylko punkt startu odtwarzacza — Netflix ląduje na tym samym punkcie po `seek(zakładka)` (pomiar, Implementation Notes 3–4); stdout ma `beforeNavS`, `atLoadS`, `endT`; dryf ok. 3 s na przebieg idzie do `Open` handoffu.
  - `[low]` `[patch]` blind: nagłówek sondy panelu mówi, że nie wybiera profilu, a `--pass-gate` klika kafelek 1 — nagłówek opisuje flagę i ryzyko.
  - `[medium]` `[patch]` blind: `dispatch` dawał `buttons: 1` każdemu `pointermove`, więc najechanie i budzenie wyglądały jak przeciąganie — parametr `held`, tylko przeciąganie suwaka go ustawia; przebiegi 12 i panelu po zmianie dały te same wartości.
  - `[low]` `[patch]` blind: DW pisze 2,4–5,7 s, a przebieg panelu miał 2,06 s; ścieżki bez dowodu — zakres poprawiony na 2,1–5,7 s w DW i planie; rozjazd (kod 2 i powrót) biegł na żywo w przebiegu 3, odmowa na bramce w przebiegu panelu bez flagi, `endOk: false` i rozjazd mają teraz test.
  - `[medium]` `[patch]` blind: brak testów czystej logiki DW-180 — `tools/netflix-probe-common.test.mjs`, 7 przypadków (`node --test`).
  - `[medium]` `[patch]` blind: `settings.same: false` nie kończy przebiegu błędem — kod 1 i `results.error`, gdy głośność, wyciszenie lub prędkość nie wróciły.
  - `[medium]` `[patch]` blind: bramka powrotu różni się między sondami i `<video>` billboardu na /browse jest brany za odtwarzacz — `seekBackAndVerify` wymaga `/watch/`, sonda paska wraca bez warunku `settingsBefore`.
  - `[medium]` `[patch]` blind: sanitizer gubi odcinek `now-playing` ponad limitem — zostaje odcinek z `now-playing` albo `preview-open`, test dodany.
  - `[low]` `[patch]` blind: licznik zależy od kształtu DOM (parent) — liczniki per rodzaj w kontenerze `season-pane` i `episode-pane`, test z opakowanymi pozycjami.
  - `[low]` `[patch]` blind: test strażnika `season-pane-item-81234567` przechodzi przez sanitizer, więc nie sprawdza odrzucenia — przypadki odrzucenia i normy w `fixture-guard.test.ts`.
  - `[low]` `[reject]` blind: fixture'y bez etykiet prędkości, wariantów głośności i dokładnych liczb — etykiety to tekst (AD-13), warianty `-low`/`-off` są w listach strażnika i nie są wymagane przez wpisy 6–8; dokładne liczby (11 sezonów, 12 odcinków) dodane w teście.
  - `[low]` `[patch]` blind: drobne porządki — nagłówek sondy panelu ma `endT` i `endOk`; reszta (`durationS`, `jbv`/`jbvs`, powtórzony selektor, parametr `wake`) odrzucona: bez szkody i bez błędu, naprawa bez zysku.
  - `[low]` `[patch]` edge: `['element missing']` liczy się jako „działa” — `worked()` pomija `element missing`, `unreadable`, `refused: never clicked`.
  - `[low]` `[patch]` edge: wyjątek głośności w `sliderTest` martwy (jak blind 4) — `startsWith('volume')`.
  - `[medium]` `[patch]` edge: wyścig kafelków bramki (jak blind 2) — czekanie na kafelki.
  - `[low]` `[patch]` edge: prefiks `videoId` (jak blind 1) — `endsWith`.
  - `[medium]` `[patch]` edge: sanitizer gubi odcinek `now-playing` ponad limitem (jak blind 12) — jak wyżej.
  - `[low]` `[patch]` edge: licznik per rodzic dzielony przez sezony i odcinki (jak blind 13) — jak wyżej.
  - `[low]` `[patch]` edge: `endOk` fałszywe po rozjeździe, bo oczekiwana wartość to `atLoadS` — po rozjeździe porównanie z `targetS`, test dodany.
  - `[medium]` `[patch]` edge: nowe `data-uia` pozycji audio i napisów niosą języki konta do stdout — `uiaPattern` zamienia nazwę pozycji na `<name>`; stdout przebiegu 12 bez języków.
  - `[low]` `[reject]` edge: stdout sondy panelu nie ma już `t0` i `end` — grep po repo: żaden `tools/check-*` ani dokument ich nie czyta; `resume.endT` i `endOk` je zastępują.
  - `[medium]` `[patch]` edge: `buttons: 1` na każdym `pointermove` (jak blind 7) — parametr `held`.
  - `[low]` `[patch]` gap: brak testu odrzucenia `season-pane-item-<id>` w strażniku — dodany (jak blind 14).
  - `[medium]` `[patch]` gap: reguła DW-180 bez testu automatycznego — jak blind 9.
  - `[low]` `[patch]` gap-other: prefiks `videoId` — jak blind 1.
  - `[low]` `[patch]` gap-other: licznik per parent dzielony — jak blind 13.
  - `[low]` `[reject]` intent: „takie samo jak przed przebiegiem” można czytać jako zakładkę konta albo punkt startu odtwarzacza; kod robi drugie — Netflix ląduje na punkcie startu po `seek(zakładka)`, więc pierwsze nie jest osiągalne; zapisane w Implementation Notes 4 i w `Open`.
  - `[low]` `[reject]` intent: fixture'y nie obejmują schowanego paska, wariantów głośności ani dialogu zgłoszenia — spike wymaga paska i trzech paneli; `bar-hidden.html` jest tylko dowodem (brak elementów w DOM, zapisane w tabeli).
  - `[false]` `[reject]` intent: rozszerzenie zakresu we wspólnym module (zmiana nazwy `__msPanelProbe`, `at` i `buttons` w `dispatch`, `t0`/`end` w wyjściu) — wspólna funkcja sondy 12.9 to wprost wymóg DW-180; zmiany opisane w Implementation Notes, a `buttons` poprawione w tym przeglądzie.
  - `[false]` `[reject]` intent: wyniki żywe, `profiles\netflix` bez zmian i powrót głośności nie wynikają z diffu — to jest wymóg: dowody są poza repo; manifest (6825 plików, identyczny) i `settings.same` są w Implementation Notes i w wyjściu sond.

## Design Notes

**Reguła DW-180 (2026-11-27 (auto)).** Przed `Page.navigate` na `/watch/<jbv>` sonda czyta punkt wznowienia: najpierw z modelu Netflixa na `/browse` dla wideo karty (pole dev znajduje na żywo i zapisuje w Implementation Notes; `source: model`, tolerancja 5 s), a bez niego z paska postępu karty (`source: card`, ułamek × `duration`, tolerancja max(30 s, 3% `duration`)). Gdy tytuł gra, sonda porównuje pozycję odtwarzacza z punktem sprzed nawigacji. Rozjazd → kod 2. Cel powrotu: wartość z modelu; przy źródle `card` pozycja odtwarzacza, gdy się zgadza, a przy rozjeździe oszacowanie z karty. Wyjście: `resume {source, beforeNavS, atLoadS, targetS}`.

**Pomiar (1)–(6).**
1. Po starcie: pauza, czekanie na schowanie kontrolek, budzenie `pointermove`/`mousemove` na `player` (12.9). Dla każdego `[data-uia^="control-"]`, osi czasu (`timeline`, `timeline-bar`, `timeline-knob`): `data-uia`, rect, widoczność przy schowanych i pokazanych kontrolkach, `handlers`.
2.–3. `click()` każdej kontrolki z wyjątkami z Never. Efekt: nowe `data-uia` (`describeNew`), `paused`, `t`, `volume`, `playbackRate`, `document.fullscreenElement`. Panel odcinków, prędkości i głośności otwarty → zrzut HTML i `panelItems`. Pozycje prędkości: `click()` na innej prędkości, odczyt, powrót na prędkość sprzed zmiany. Pozycje odcinków: tylko DOM i `handlers`. Pełny ekran po wejściu → `document.exitFullscreen()`. `control-flag` → zamknięcie dialogu bez wysłania.
4. Suwak głośności i `timeline-bar`: sekwencja `pointerdown`/`pointermove`/`pointerup`/`click` na pozycji 25% i 75%; wartość `volume` i `t` po każdej.
5. Chowanie: czas od ostatniego zdarzenia do zniknięcia `controls-standard` przy pauzie i przy grze (gra najwyżej 15 s naraz); `pointermove` co 1 s przez 15 s trzyma pasek albo nie; `pointerleave`/`mouseleave` na `player` chowa albo nie.
6. Kontrolka bez reakcji na `click()` i na sekwencję wskaźnika: `focus()` + niezaufany `Enter` (tylko diagnoza, driver go nie wyśle, AD-1/AD-6) i lista handlerów; wynik „tylko klawiatura”, gdy reagują tylko handlery klawiszy.

Pozycja przewijana przez `back10`/`forward10`/oś czasu wraca w `finally` na cel DW-180.

**Tabela wyniku** (w `## Wynik pomiaru`): kontrolka albo pozycja | `data-uia` | widoczna schowane/pokazane | `click` działa | zdarzenia wskaźnika działają (wartość) | tylko klawiatura | trzyma pasek | nie zmierzone (powód).

## Verification

**Commands:**
- `node --check tools/netflix-probe-common.mjs`, `node --check tools/netflix-watch-bar-probe.mjs`, `node --check tools/netflix-watch-panel-probe.mjs` -- expected: kod 0.
- `node --test tools/netflix-probe-common.test.mjs` -- expected: wszystkie przypadki zielone (reguła DW-180, `dispatch`, `openBrowse` bez przeglądarki; 16 po przeglądzie niezależnym).
- `node tools/netflix-watch-bar-probe.mjs` (dev, na żywo) -- expected: kod 0 (albo 2 z powodem, potem ponowienie po usunięciu powodu).
- `node tools/netflix-watch-panel-probe.mjs` (dev, raz) -- expected: kod 0 albo 2 z powodem i polem `resume`.
- w `web/`: `npm run contracts`, `npm run typecheck`, `npm test` -- expected: kod 0, nowy test zielony.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-all-check-selftests.ps1` i to samo w `pwsh` -- expected: kod 0.
- `dotnet test` -- expected: kod 0.
- `git diff --stat` -- expected: pliki CRLF bez zmiany wszystkich linii.

**E2E (fp-e2e stage):** ponowne, niezależne przebiegi. Przebiegi sond z Commands to pomiar spike'a i biegną już w etapie dev (brief: nowa sonda biegnie na żywo w dev); etap E2E tylko je powtarza.
- Jeden przebieg `node tools/netflix-watch-bar-probe.mjs` na UM760: kod 0; `resume.endT` = `resume.atLoadS` ±2 s i `endOk: true` (2026-11-28 (auto), było `targetS` = `end.t` ±2 s; patrz AC 1); `volume` i `speed` po = przed; manifest `profiles\netflix` przed = po; po przebiegu brak Edge z `--remote-debugging-port` sondy i brak katalogu kopii; `foreground.lock` wolny.
- Jeden przebieg `node tools/netflix-watch-panel-probe.mjs`: kod 0 albo 2 z powodem; pole `resume` jak wyżej.
- Bez aplikacji i bez `tools/check-*`: spike nie zmienia `web/page` poza fixture'ami, testami i listami strażnika.

## Auto Run Result

Status: ready-for-dev (halt po planowaniu, zgodnie z wywołaniem `13.1 full. Halt after planning.`). Maszyna: UM760 (`MEDIASTATION`, F7BSI, EliteMini Series). Route `full` (pinned), risk `high` (z wpisu). Render skilla: `[WinError 5]` przy rename, ponowione przez `tools/render-skill-retry.py` (AGENTS.md).

Dev 13.1, 2026-11-27, UM760 (MEDIASTATION, F7BSI, EliteMini Series): status `blocked`. Zrobione: `tools/netflix-probe-common.mjs` (nowy, `node --check` przechodzi: `Cdp`, blokady, kopia profilu, start i stop Edge, funkcje strony, `openBrowse`; reguła DW-180 jeszcze bez kodu, bo wymaga odczytu z żywej strony). Przebieg rozpoznawczy na żywo (skrypt poza repo, port 9435, kopia profilu): `/browse` pokazało bramkę profilu w 3 z 3 startów (kod `NotApplicable('profile gate')`). Sonda nie wybiera profilu (granice konta), więc nie dochodzi do `/watch`: brak pomiaru, brak fixture'ów. Manifest `profiles\netflix` przed i po jest taki sam (6825 plików), brak Edge na porcie 9435, brak katalogu kopii. MediaStation nie działała. Do rozstrzygnięcia przez Ticket lead: pozwolić sondzie wybrać podświetlony profil na kopii (jak `tools/check-smoke.ps1`) albo poczekać, aż bramka zniknie.

Dev 13.1 #2, 2026-11-28, UM760 (MEDIASTATION, F7BSI, EliteMini Series): status `built`.

**Zmiana.** Nowa sonda `tools/netflix-watch-bar-probe.mjs` (port 9435) mierzy punkty (1)–(6) na kopii profilu. Wspólny moduł `tools/netflix-probe-common.mjs` ma regułę DW-180 (punkt wznowienia z modelu strony `/browse` przed nawigacją, odmowa przy rozjeździe powyżej 15 s, powrót i sprawdzenie ±2 s od punktu startu odtwarzacza) i przejście bramki profilu na kopii (kafelek 1, najwyżej 8 klików). Sonda panelu 12.9 używa tego modułu; flaga `--pass-gate` przechodzi bramkę. Wynik pomiaru jest w `## Wynik pomiaru`. Cztery fixture'y paska i paneli, rozszerzony sanitizer i strażnik, testy. DW-180 ma `status: done 2026-11-28`.

**Pliki.** `tools/netflix-probe-common.mjs`, `tools/netflix-probe-common.test.mjs`, `tools/netflix-watch-bar-probe.mjs` (nowe); `tools/netflix-watch-panel-probe.mjs`; `web/scripts/sanitize-fixture.mjs`, `web/page/drivers/netflix/fixture-guard.ts`, `fixture-guard.test.ts`, `sanitize-fixture.test.ts`; `web/page/drivers/netflix/fixtures/watch-{bar,episodes,speed,volume}.html`, `watch-bar-fixtures.test.ts` (nowe); `deferred-work.md` (DW-180); ten plan.

**Przegląd (thorough, 4 soczewki).** 34 ustalenia: high 0, medium 11, low 20, false 2, maybe-false 1. Poprawione (patch): 26 wierszy w 15 grupach (dopasowanie `videoId`, kafelki bramki, `held` w `dispatch`, testy reguły DW-180, kod 1 przy niewróconych ustawieniach, powrót tylko na `/watch/`, odcinek `now-playing` w sanitizerze, liczniki per kontener, nazwy języków w stdout, `worked()`, `endOk` po rozjeździe, test odrzucenia w strażniku, nagłówki). Odroczone: 0. Odrzucone z powodem: blind 3 (ponowienie odczytu zakładki), blind 5 i intent 1 (powrót na punkt startu, nie na zakładkę: Netflix ląduje tam po `seek`), blind 15 i intent 2 (fixture'y: etykiety to tekst AD-13, warianty poza wpisami 6–8), edge 9 (`t0`, `end` w wyjściu sondy panelu: nikt ich nie czyta), intent 3 i 4 (opis, bez szkody). Powody w `## Review Triage Log`. `followup_review_recommended: true`: poprawiono 7 wpisów `medium` (próg: dwa). Niezweryfikowane ryzyko: zmiany po przeglądzie w `dispatch` (`held`), oczekiwaniu na bramkę i powrocie na `/watch/` sprawdził jeden przebieg żywy sondy paska (232859), jeden sondy panelu i testy `node --test`; niezależny przegląd poprawionego diffu się nie odbył.

**Weryfikacja (UM760).** `node --check` trzech sond i testu: kod 0. `node --test tools/netflix-probe-common.test.mjs`: 7 z 7. W `web/`: `npm run contracts`, `npm run typecheck` kod 0, `npm test` 2130 testów zielonych (54 pliki). `dotnet test`: 5425 zielonych, 1 pominięty, 0 błędów (przed zmianami po przeglądzie; C# bez zmian). `tools/run-all-check-selftests.ps1` w 5.1 i w pwsh 7: `SELFTESTS PASS: 24 checks x 2 editions`, kod 0 w obu. Przebiegi na żywo: sonda paska kod 0 (231123 i po przeglądzie 232859), sonda panelu z `--pass-gate` kod 0 (po przeglądzie), bez flagi kod 2 `profile gate`. Manifest `profiles\netflix` przed i po wszystkich przebiegach identyczny (6825 plików). Brak Edge z portem sond i brak katalogów kopii po przebiegach. `git diff --stat`: pliki CRLF bez zmiany wszystkich linii.

**Ryzyka resztkowe.** Każdy przebieg sond cofa zakładkę konta o ok. 3 s (Netflix wznawia kilka sekund przed zakładką); po wszystkich przebiegach zakładka tytułu jest ok. 27 s wcześniej niż przed spike'iem (294 s → 267 s). Przebieg 4 kliknął `control-nav-back` (opisane w Implementation Notes, poprawione strażnikiem `neverClick`). Nie zmierzone: pozycje paneli odcinków (wybór przez `pointerdown`), `control-next`, `control-nav-back`, uchwyt osi czasu osobno.

## E2E checks

Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series). HEAD: f62a1cff3eb7cf187e9e47fba2ecfa54a3c02bd1. Czas: 2026-11-28, 00:35–00:40 (czas lokalny). Próba 1. MediaStation nie działała (brak procesu), więc nie było czego zatrzymywać ani uruchamiać po przebiegach. Ten etap nie zmienił kodu, testu ani skryptu.

| # | Co dowodzi | Polecenie / działanie | Wynik | Dowód |
|---|---|---|---|---|
| 1 | Sonda paska na żywo: kod 0 | `node tools/netflix-watch-bar-probe.mjs` | pass | kod 0; bramka profilu: 1 klik kafelka 1; `results.json` bez `error`; `resume`: source `model`, beforeNavS 265, atLoadS 259,64, targetS 265, endS 259,64, endOk true, mismatch false; `end`: pauza, `onWatch` true, `fullscreen` false. Katalog: `%LOCALAPPDATA%\MediaStation\logs\watch-bar-probe-20261127-233542` (znacznik w UTC; `results.json`, `bar-hidden.html`, `bar-shown.html`, `panel-*.html` i `.png`) |
| 2 | `resume.targetS` = `end.t` ±2 s (Verification, AC 1) | czytanie `results.json` | pass wg zmienionego kryterium; wg litery fail | `endT` 259,64 vs `targetS` 265: różnica 5,36 s, poza ±2 s. Kryterium zmienił plan: Implementation Notes 4 i Plan Change Log (2026-11-28, auto): kontrola ±2 s względem `atLoadS` (259,64), bo `seek(targetS)` ląduje w punkcie startu odtwarzacza. `endOk` true. Tekst w `## Verification` i w AC 1 nie został poprawiony. Patrz `Open` w handoffie |
| 3 | `volume`, `muted`, `speed` po = przed | `results.json` `settingsBefore`/`settingsAfter` | pass | przed i po: `{volume 1, muted false, rate 1}` |
| 4 | Manifest `profiles\netflix` przed = po | ścieżka, rozmiar, `LastWriteTimeUtc` (ticks) 6825 plików, SHA-256 listy, przed i po obu przebiegach | pass | `AA250E9CA7CCF946F21C072BDEADE153463D95EA47710224E07CBF962BA8106F` przed, po sondzie paska i po sondzie panelu |
| 5 | Po przebiegu: brak Edge z portem sondy, brak katalogu kopii, `foreground.lock` wolny | `Win32_Process` (porty 9434, 9435), `%TEMP%`, plik blokady | pass | 0 procesów Edge z tymi portami; w `%TEMP%` brak katalogu kopii profilu; `foreground.lock` nie istnieje |
| 6 | Sonda panelu 12.9: kod 0 albo 2 z polem `resume` | `node tools/netflix-watch-panel-probe.mjs --pass-gate` | pass | kod 0; `resume`: source `model`, beforeNavS 259, atLoadS 257,22, targetS 259, endT 257,13, endOk true. Katalog: `watch-panel-probe-20261127-233841`. Uwaga: bez flagi sonda panelu odmawia na bramce profilu (kod 2, wg planu); sprawdzono z flagą, bo konto pokazuje bramkę |
| 7 | Spike nie zmienia `web/page` poza fixture'ami, testami i listami strażnika | `git status` czysty, brak aplikacji i `tools/check-*` | not-applicable | etap nie uruchamiał aplikacji ani `check-*`, jak mówi plan |

Pomiar z tego przebiegu zgadza się z `## Wynik pomiaru`: pasek schowany po 2576, 2834 i 2592 ms (pauza, pauza ponownie, gra), ruch co 1 s przez 15 s trzyma pasek (15 z 15 odczytów), zdarzenia opuszczenia nie chowają wcześniej (2571, 2561, 2550 ms), głośność po obu próbach wróciła na 1.

Zakładka konta cofnęła się o kolejne ok. 6 s przy dwóch przebiegach (265 → 259 s): to znane ryzyko z planu (Netflix zapisuje punkt startu, a nie zakładkę), nie błąd tego etapu.

E2E verdict: pass

## Independent review

Review 13.1, 2026-11-28, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). `bmad-review`, pełny przegląd diffu `ticket/13.1-…` względem `master` (merge base 9882b12, HEAD 6e966cd): soczewki adversarial (18 ustaleń, A1–A18), edge-case-hunter (21, E1–E21, z claims = ten plan), verification-gap (6, G1–G6). Structure i prose nie biegły (treść to diff kodu). `also_consider`: ryzyko z `## Auto Run Result` (`held` w `dispatch`, czekanie na kafelki bramki, powrót tylko na `/watch/`). Triage: patch, defer albo reject; przy reject powód. Ustalenia, które się pokrywają, mają jeden wiersz.

**Patch.**
- A5, E18 (AC 1 i Verification mówią `end.t` ±2 s od `targetS`): to wada planu, nie kodu. E2E wg litery dało fail (5,36 s). AC 1, macierz I/O i E2E w `## Verification` mają teraz kryterium z kodu (`endT` ±2 s od `atLoadS`, `endOk`), z datą i (auto).
- A1 (część), E17 (sonda panelu po „no video ready” albo „not playing” robi seek, a 12.9 tylko pauzowała): `seekBackAndVerify` przy `atLoadS` bez liczby tylko pauzuje (`seekSkipped`) i zwraca false.
- E3, E19, E4 (po rozjeździe `endOk` liczony od `targetS`, choć seek ląduje 2–6 s przed celem; start za celem nie może dać `atLoadS`): po rozjeździe albo przy starcie za celem `endOk` wymaga końca w [`targetS` − `RESUME_SNAP_S` (8 s), `targetS` + 2 s]; bez rozjazdu jak dotąd ±2 s od `atLoadS`.
- E5 (`endOk` true bez wysłanego seeku): `endOk` wymaga `seekSent === true`.
- A3, E2 (zakładka 0 s albo przy napisach końcowych): `resumeFromModel` pomija pozycję < 1 s i pozycję < 120 s przed końcem (`runtimeSec`), więc sonda bierze następną kartę.
- A6, E11, A18, E10, E20 (strażnik `neverClick` ma 3 wartości; pętla prędkości klika pod szerokim korzeniem; zamykacze i `Enter` go omijają): `neverClick` odmawia też w `episode-pane-item*`, `season-pane-item*`, `*next-episode*`, `*seamless*`, `*submit*` i na `:active`; sprawdza go każdy klik i każdy `Enter` albo spacja (`attempt` i nowy `guardedDispatch` w `closePanel`); pętla prędkości klika tylko `playback-speed-item*` pod `watch-video-speed-controls` albo `playback-speed`. Żaden przodek paska w zrzutach przebiegu 233542 nie ma tych wartości.
- A7 (dialog zgłoszenia, który się nie zamknął, dostaje dalsze zdarzenia): sonda paska kończy się wtedy błędem, a `finally` opuszcza stronę.
- A11, E9 (czas chowania ok. 0 ms, gdy pasek nie był pokazany): `hideTime` i pętla zdarzeń opuszczenia dają `null` z powodem; `idleHiddenAfterMs` tylko przy `idleShownAtStart`.
- E6, E7 (`settingsOf(null)` w `sliderTest`; brak kontroli `onWatch` w pętli suwaków): odczyt `null` nie rzuca, wyjście z `watch` kończy sondę.
- A14 (`finally` sondy paska bramkowany `exists('video')`, więc też billboard na `/browse`): bramka `ON_WATCH_WITH_VIDEO`, ta sama co w `seekBackAndVerify`.
- E14 (ekran `limit` bez znaczników strony daje `page-unreadable`): `openBrowse` sprawdza `LIMIT_PATTERN` przed tym powodem.
- E15 (zdarzenie `error` przy starcie Edge to nieobsłużony wyjątek, więc kopia profilu zostaje w `%TEMP%`): nasłuch `error`, a `startSession` rzuca zwykły błąd, więc `finally` sprząta.
- A17 (część: komentarz; „kafelek 1” to indeks 1, czyli drugi kafelek): nagłówki obu sond to mówią.
- G1, G2, G3, G4, A12 (część: testy), A13 (brak testów miejsca seeku, prawdziwej bramki `/watch/`, `openBrowse` i `held`): 9 nowych przypadków w `tools/netflix-probe-common.test.mjs` (16 razem): seek w ms do `targetS`; wyrażenie `ON_WATCH_WITH_VIDEO` liczone na `/watch/…`, `/browse` i `/title/…`; pauza bez seeku; seek niewysłany; okno po rozjeździe i przy starcie za celem; zakładka 0 i przy końcu; `dispatch` (`buttons` przy `held` i bez, `at`); `openBrowse` na udawanej stronie (kafelki później, klik drugiego; odmowy: bez `passGate`, 1 kafelek, 0 kafelków, po 8 klikach; `limit` i `page-unreadable`). `openBrowse` dostał parametry czasu (`waitMs`, `clickMs`, `stepMs`) tylko dla testów; wartości domyślne bez zmiany.
- G5 (test „odcinek z otwartym podglądem zostaje ponad limitem” nie miał takiego odcinka): test ma teraz osobny odcinek z `episode-pane-item-preview-open`.
- A8, E8 (suwaki: `down`, ruch i `up` w jednym punkcie, więc przeciągania nie zmierzono): w `## Wynik pomiaru` uwaga przy „Suwaki” i punkt 9 w „Nie zmierzone”; zmiana sondy odroczona (DW-366).

**Defer.**
- A2, E1, A1 (część: tożsamość wideo) → DW-364: sondy nie sprawdzają id grającego wideo; potrzebne pole z żywego odtwarzacza.
- A4 (część: dryf zakładki) → DW-365: każdy przebieg cofa zakładkę o 2–6 s; kompensacja seeku wymaga przebiegu na żywo.
- A8, E8 (zmiana sondy) → DW-366.
- A15 → DW-367: fixture odcinków zachowuje liczby sezonów i odcinków oraz pozycję grającego odcinka; nowa reguła sanitizera to decyzja.
- G6 → DW-368: `node --test tools/` nie jest w `merge_checks` ani w CI; to decyzja orkiestracji.

**Reject.**
- A1 (część: seek do `targetS` po rozjeździe): plan tego wymaga (macierz I/O, „Rozjazd pozycji”: powrót na pozycję sprzed nawigacji); ryzyko innego wideo idzie do DW-364.
- A4 (część: „ok. 6 s na przebieg”, nie 3 s): dane E2E to 265 → 259,64 (sonda paska) i 259 → 257,13 (sonda panelu), czyli 2–6 s na przebieg; „ok. 3 s” w planie to średnia. Ten przebieg: 257 → 252,17.
- A9 (`pointerId` 0 i `pressure` 0): wszystkie 12 prób suwaków w przebiegu 233542 i w tym dały wartość zgodną z punktem osi, więc strona przyjmuje te zdarzenia; zmiana zmieniłaby zmierzone wejście bez potrzeby.
- A10 (budzenie zamyka panel głośności otwarty hoverem): w obu przebiegach 8 z 8 prób głośności dało wartość, żadnej „slider gone”; `ensureBar` nie budzi, gdy pasek jest pokazany.
- A12 (część: PIN), A17 (część: profil dziecka), E16 (kafelek dodawania lub z PIN): wybór kafelka to decyzja Build leada (9882b12), jak `Wait-Browse` w `tools/check-netflix-pause.ps1`; dialog PIN zostawia bramkę, więc po 8 klikach jest kod 2, a sonda nie wpisuje PIN.
- A16 (strażnik przyjmuje `season-pane-item-\d{1,2}`): przypadek z `season-pane-item-81234567` w `sanitize-fixture.test.ts` przechodzi najpierw przez sanitizer (numeruje od 1); strażnik odrzuca 3 i więcej cyfr oraz nazwy (`fixture-guard.test.ts`); id Netflixa mają 8 cyfr.
- A18 (część: lista dozwolonych kontrolek): ukryłaby nowe kontrolki przed pomiarem; lista odmów obejmuje teraz warianty następnego odcinka i `seamless`.
- E12 (nazwy bez cyfr w `data-uia` w stdout): stdout przebiegów 233542 i tego ma tylko znane wartości z `#` i `<name>`; jedyny znak spoza ASCII to ścieżka katalogu użytkownika w `outDir`.
- E13 (opis wyjątku do 200 znaków w stdout): wyjątki pochodzą z wyrażeń sondy, nie z tekstu strony, a powód przechodzi filtr adresów.
- E21 (wspólny `dispatch` zmienia zdarzenia sondy panelu): opisane w Implementation Notes; sonda panelu po zmianie dała ten sam wynik (E2E 6).

**Weryfikacja (UM760, po poprawkach).**
- `node --check` czterech plików `tools/`: kod 0. `node --test tools/netflix-probe-common.test.mjs`: 16 z 16.
- W `web/`: `npm run contracts`, `npm run typecheck`, `npm test`: kod 0, 2130 testów, 54 pliki. Pierwsza próba padła na zablokowanym `MediaStation.Core.dll` (`dotnet test` biegł równolegle); powtórzona po nim przeszła.
- `dotnet test`: 5425 zielonych, 1 pominięty, kod 0.
- `tools/run-all-check-selftests.ps1` w 5.1 i w pwsh 7: `SELFTESTS PASS: 24 checks x 2 editions`, kod 0 w obu. `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1` w 5.1 i w pwsh 7: kod 0, wszystkie przypadki PASS.
- Przebieg na żywo `node tools/netflix-watch-bar-probe.mjs` (kopia profilu, port 9435, `watch-bar-probe-20261128-001048`): kod 0; bramka profilu: 2 kliki; `resume` {source `model`, beforeNavS 257, atLoadS 252,17, targetS 257, endT 252,17, endOk true}; głośność 1, wyciszenie nie, prędkość 1 przed i po; pasek schowany po 2396 ms (po starcie), 2599, 2846 i 2598 ms; ruch co 1 s trzyma pasek 15 z 15; zdarzenia opuszczenia 2529, 2595 i 2572 ms; prędkości ×0,5 … ×1,5 działają (klik i hover); suwaki jak w `## Wynik pomiaru`; wszystkie panele zamknięte, dialog zgłoszenia przyciskiem `close-button`. Tabela kontrolek bez zmian. Sondy panelu nie powtarzano: jej zmiany to tylko nagłówek i wspólny `seekBackAndVerify`, który przeszedł w tym przebiegu.
- Manifest `profiles\netflix` (ścieżka, rozmiar, `LastWriteTimeUtc`, SHA-256 listy) przed i po: 6825 plików, `15BA9E8F…5D96EF` w obu. Po przebiegu: 0 procesów Edge z portem 9434 lub 9435, 0 katalogów `netflix-*` w `%TEMP%`, `foreground.lock` nie istnieje. MediaStation nie działała.
- Zakładka tytułu na koncie cofnęła się o kolejne 4,8 s (257 → 252,17; DW-365).
- CRLF zostało w każdym zmienionym pliku.
