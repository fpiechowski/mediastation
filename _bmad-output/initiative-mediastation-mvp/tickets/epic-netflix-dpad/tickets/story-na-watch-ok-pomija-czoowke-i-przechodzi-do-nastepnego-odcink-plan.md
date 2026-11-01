---
title: 'Na `/watch` OK pomija czołówkę i przechodzi do następnego odcinka'
type: 'feature'
ticket: '14'
created: '2026-11-01'
status: done
baseline_revision: 'fa02bc64d637318a7b789445dbe19b3fd4835857'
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
deferred:
  - summary: >-
      Na `/watch` nie ma drogi z pilota dla innych ekranów przerywających odtwarzanie, np. „Czy nadal oglądasz?” i ekranu po ostatnim odcinku.
    evidence: |-
      Ticket nazywa tylko dwa przyciski, a sondy tych ekranów nie widziały. Spec mówi, że D-pad wystarcza do każdej akcji. Rozstrzygnie odbiór albo osobny wpis.
    location: >-
      web/page/drivers/netflix/driver.ts, gałąź `watch`
    severity: medium (unverified)
  - summary: >-
      Na rzędzie `progress-card` z przyciskiem w prawo ring wychodzi poza ekran po ósmym `right` i wraca do niego dopiero po kilku `left`.
    evidence: |-
      `tools/check-netflix-dpad.ps1`, krok 5, ran on UM760: `right-8` idx -1, `onScreen` false, `left-1` -7 kart, `left-settled` poza ekranem (dowody 20261101-012913, 013950). Bundle z `fa02bc6` oblewa tak samo 5 razy (dowody 20261101-015323), więc kod tego wpisu tego nie powoduje, ale stan konta najpewniej tak: 22 s gry na odcinku `-IntroEpisodeId` mogło dodać wpis „kontynuuj oglądanie”, nie jest to dowiedzione. Rząd 0 z przyciskiem był wcześniej `standard-card` (dowody 20261101-011545). Przyczyna w silniku nie jest potwierdzona. Do czasu naprawy kontrola kończy się kodem 1.
    location: >-
      web/page/runtime/focus.ts, `sideways` (przypuszczenie); ten plan zabrania zmian w tym pliku
    severity: high
  - summary: >-
      Przycisk „Pomiń czołówkę” nie ma dowodu na żywo, a `-IntroEpisodeId` z planowania nie ma go w profilu kontroli.
    evidence: |-
      Dowody 20261101-012913, `prompt-intro-scan`: 23 przewinięcia dotarły do celu, a `inDom` to 0 na każdym. Kontrola po bramce pracuje na kafelku 1, a odcinek startował tam od 0,29 s, nie od ok. 267 s z planowania; różny profil to przypuszczenie. Limit 3 przebiegów jest wyczerpany. Zostają fixture ze zrzutu i testy, a sprawdza to odbiór epiki.
    location: >-
      tools/check-netflix-dpad.ps1, krok 15b
    severity: medium
  - summary: >-
      Dopóki krok 5 oblewa, kod wyjścia `tools/check-netflix-dpad.ps1` nie pokazuje nowej awarii żadnego kroku, także u kolejnych wpisów tej epiki.
    evidence: |-
      Kod 1 z tymi samymi 5 problemami w przebiegach 012913, 013950, 015323 i 022411. Do naprawy kroku 5 trzeba porównywać listę problemów w dowodach, a nie sam kod wyjścia.
    location: >-
      tools/check-netflix-dpad.ps1, werdykt
    severity: high
  - summary: >-
      Przyczyna braku przycisku czołówki w przebiegu kontroli nie jest znana.
    evidence: |-
      Sonda na kafelku 0 znalazła `player-skip-intro` przy ok. 125 s, a kontrola na kafelku 1 nie miała go w DOM na żadnym z 23 przewinięć tego samego odcinka. Rozstrzygnie pilot przy odbiorze: odcinek z czołówką, ring bez klawisza, OK przewija za czołówkę.
    location: >-
      tools/check-netflix-dpad.ps1, krok 15b
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Problem:** Gdy Netflix pokazuje „Pomiń czołówkę” albo „Następny odcinek”, pilot nie ma jak ich użyć: OK na `watch` zawsze wysyła `Space`, więc pauzuje, a przycisk nigdy nie dostaje fokusu.

**Approach:** Widoczny przycisk dostaje ring bez klawisza, a OK klika go zamiast pauzy. Po zniknięciu przycisku ring schodzi, a OK znów pauzuje. Runtime daje driverowi okresowe sprawdzenie, bo pokazanie przycisku to zmiana klasy bez mutacji `childList` (pomiar). Maszyna planowania: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`).

## Boundaries & Constraints

**Always:**
- Cel to widoczny `[data-uia^="player-skip-"]` albo `[data-uia^="next-episode-seamless-button"]` wewnątrz `WATCH_VIEW`. Widoczny znaczy `focus.isInView` i obliczone `visibility` różne od `hidden`, bo przycisk siedzi w DOM ukryty, zanim się pokaże (pomiar).
- Stan przycisku czytany jest też przy każdej akcji, więc OK nigdy nie klika przycisku niewidocznego ani nie pauzuje przy widocznym.
- Lewo i prawo przy widocznym przycisku dalej przewijają, a góra i dół nic nie robią. Pierwszeństwo `limit` i `error` (`soleTargets`) bez zmian.
- Ring schodzi tylko z przycisku, który postawił driver. Ring z innego źródła zostaje jak dotąd, dopóki nie pojawi się przycisk.
- Selektory tylko w `web/page/drivers/netflix/`; runtime nie zna nazw przycisków. Wyjątek drivera w `onTick` nie zatrzymuje timera ani obserwatora.
- Fixture'y powstają z surowych zrzutów przez `web/scripts/sanitize-fixture.mjs` i przechodzą strażnika. Identyfikatory i tytuły odcinków nie trafiają do repo ani do `measurements.jsonl`.
- Żywa kontrola przycisków biegnie tylko z przełącznikiem `-EpisodePrompts`. Bez niego krok ma wpis „nie dotyczy”, a kod wyjścia się nie zmienia.
- Kliku w przycisk następnego odcinka na żywo pilnuje przechwycenie sondy (`preventDefault` i `stopImmediatePropagation` w fazie capture na `window`). Bez niego odcinek zmieniłby się na prawdziwym koncie.
- Sonda kończy przycisk końca odcinka w ciągu 4 s od pojawienia się, klikiem `watch-credits-seamless-button`, bo odliczanie uruchamia następny odcinek po 5-10 s, także po `video.pause()` przed przewinięciem (pomiar).
- Każdy przebieg z `-EpisodePrompts` wraca na pozycję startową odcinka, gra 22 s i kończy na odcinku z karty. Najwyżej 3 takie przebiegi na tę implementację, a każdy jest policzony w Implementation Notes.

**Never:**
- `Runtime.enable`, nowa metoda CDP, nowy klawisz na liście `TrustedKeys`, nowy global, `attributes` w obserwatorze `screen.ts`.
- `video.play()`, `video.pause()`, `video.currentTime` albo API `window.netflix` w produkcie. Tylko sonda kontroli może użyć `netflix...seek` i `video.pause`.
- Cel z `control-next`, `control-episodes` ani `watch-credits-seamless-button`: pierwsze dwa widać przy kontrolkach przez cały odcinek, a OK ma tam pauzować.
- Automatyczny klik przycisku bez OK. Klik bez przechwycenia w przycisk następnego odcinka na żywo. Otwieranie tytułu spoza karty `progress-card` i `-IntroEpisodeId`.
- `fact playback`, `pause` przy opuszczeniu (wpis 17), „Czy nadal oglądasz?” i inne nowe ekrany. Zmiany plików ticketów i `deferred-work.md`. Oznaczanie ticketu jako `done`.

## I/O & Edge-Case Matrix

| Scenariusz | Stan / wejście | Oczekiwane | Obsługa błędów |
|---|---|---|---|
| Czołówka się pokazuje | Fixture `watch-skip-intro`, bez klawisza | Do 250 ms ring na `player-skip-intro`, 0 klików, 0 `trustedKey` | Brak |
| Następny odcinek się pokazuje | Fixture `watch-next-episode`, obok `watch-credits-seamless-button` | Ring na przycisku następnego odcinka, nie na napisach | Brak |
| Wariant bez odliczania | `next-episode-seamless-button` | Tak samo | Brak |
| Pokazanie bez mutacji DOM | Przycisk `visibility: hidden` z rodzica, potem widoczny, zmiana tylko stylu | Bez ringu, a po pokazaniu ring z timera | Brak |
| OK przy przycisku | Oba przyciski, ring na nim | 1 klik w przycisk, 0 `trustedKey` | Brak |
| OK zanim timer postawił ring | Przycisk widoczny, brak ringu | Ring i 1 klik, 0 `trustedKey` | Brak |
| OK przy ukrytym przycisku | `visibility: hidden` albo szerokość 0 | `Space`, 0 klików | Brak |
| Przycisk usunięty z DOM | Po ringu | Po sprawdzeniu 0 ringów, OK to `Space` | Brak |
| Przycisk ukryty w DOM | Po ringu | Po sprawdzeniu 0 ringów, OK to `Space` | Brak |
| Strzałki przy przycisku | `left`, `right` | `ArrowLeft`, `ArrowRight`, ring stoi, 0 klików | Brak |
| Góra i dół przy przycisku | `up`, `down` | Nic: 0 `trustedKey`, 0 klików | Brak |
| Sam przycisk kontrolek | `control-next`, `control-episodes`, napisy bez następnego odcinka | Bez ringu, OK to `Space` | Brak |
| Ring z poprzedniego ekranu | Ring na karcie, potem przycisk | Ring na przycisku; po zniknięciu 0 ringów | Brak |
| Ring obcy bez przycisku | Ring na karcie, bez przycisku | Ring stoi jak dotąd, timer go nie zdejmuje | Brak |
| Ekran błędu z przyciskiem w DOM | `limit` albo `error` z przyciskiem w `WATCH_VIEW` | Ring na głównej akcji, OK klika ją, nie przycisk | Brak |
| Inny ekran | `browse`, `modal` i pozostałe, element o tym `data-uia` poza `WATCH_VIEW` | Timer nic nie robi, ring bez zmian | Brak |
| Wyjątek w `onTick` | Driver rzuca | Kolejny tik biegnie, `screen` działa | Brak |
| Driver bez `onTick` | Inna usługa | Brak timera | Brak |

</intent-contract>

## Code Map

- `web/page/drivers/netflix/driver.ts` -- `onAction:244` gałąź `watch:262`, `recognizeScreen`, `onScreen:308`, stała `WATCH_KEYS:50`, nagłówek `:5`. `reported:143`. Do wzoru: `visibility` w `headerRows:107`, `isInView` w `focus.ts:98`. `focus.set` już jest bez skutku dla tego samego elementu i przewija tylko przy zmianie.
- `web/page/runtime/driver.ts` -- `ServiceDriver`, nowe opcjonalne `onTick?(api)`. Opcjonalne, bo fałszywe drivery w testach `runtime` i `screen` go nie potrzebują.
- `web/page/runtime/screen.ts` -- `watchScreens`, timer. `screen.test.ts:59` pilnuje opcji obserwatora: bez zmian. W `web/page` nie ma `runAllTimers`, więc interwał nie zapętli testów.
- `web/page/drivers/netflix/fixture-guard.ts:33` `UIA_VALUES`, `:13` `CLASS_TOKENS` tylko gdy potrzebne; `web/scripts/sanitize-fixture.mjs:12` `KEPT_UIA`, `:60` `CONTROLS`. Oba pliki mają mieć te same wartości: `player-skip-intro`, `next-episode-seamless-button`, `next-episode-seamless-button-draining`, `watch-credits-seamless-button`, `control-next`, `control-episodes`, `watch-video-player-view-minimized`. `sanitize-fixture.test.ts` to pilnuje.
- `web/page/drivers/netflix/watch-keys.test.ts:1-110` -- wzór całego runtime na fixture'ach. Nowy `watch-prompts.test.ts`. `web/page/runtime/screen.test.ts` -- tik.
- `tools/check-netflix-dpad.ps1` -- `param:135`, `Press-WatchKey:1124`, krok 14 `:2132`, `Get-WatchProbe`, Home `:2300`, restart `:2320`, werdykt `:2423`, `summary:2317`, nagłówek `:1-120`.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md:174` -- reguła `watch` w AD-6; `.memlog.md` obok.

**Surowe zrzuty, poza repo:** `%LOCALAPPDATA%\MediaStation\logs\skip-probe-20261101-003949\seen-next-episode-seamless-button-draining.html`, `%LOCALAPPDATA%\MediaStation\logs\skip-probe-20261101-004636\seen-skip.html`. Zrzuty mają dane konta: nie czytać ich treści do odpowiedzi ani do planu.

**Pomiary z 2026-11-01, UM760, Edge 156, sondy jednorazowe poza repo:**
- `player-skip-intro`: `button` w `.watch-video--skip-content`, wewnątrz `player` i `watch-video`. Zwykły `.click()` przewija za czołówkę, a przycisk znika z DOM.
- `next-episode-seamless-button-draining` i `watch-credits-seamless-button`: `button`, wspólny rodzic w `.SeamlessControls--container`, wewnątrz `player`. Później wariant `next-episode-seamless-button`.
- Przycisk trafia do DOM z `visibility: hidden`, a pokazuje go zmiana klasy kontenera bez `childList`; usunięcie jest już mutacją `childList`.
- Odliczanie uruchomiło następny odcinek po 5-10 s. `.click()` na napisach usuwa oba przyciski i następny odcinek nie startuje.
- `control-next` i `control-episodes` są widoczne razem z kontrolkami przez cały odcinek.
- Czołówka nie występuje na każdym odcinku: w odcinku z karty nie ma jej w pierwszych 6 min, a następny miał ją przy ok. 125 s.

**Pozycje na koncie.** Sonda z `video.pause()` dopuściła do startu następnego odcinka. Pozycje obu odcinków przywrócono i sprawdzono ponownym otwarciem: odcinek z karty ok. 942 s (przed sondami ok. 942), następny ok. 267 s (przed sondami 267-272). Ten stan jest punktem wyjścia dla przebiegów kontroli.

## Tasks & Acceptance

**Execution:**
- [x] `web/page/runtime/driver.ts`, `web/page/runtime/screen.ts` -- `onTick?`, `TICK_MS = 250`, interwał tylko przy `onTick`, wyjątek połknięty. -- Pokazanie przycisku nie jest mutacją `childList`.
- [x] `web/page/drivers/netflix/driver.ts` -- selektory, cel, zdjęcie ringu, gałąź OK, `onTick`, `onScreen` przy wyjściu z `watch`, nagłówek. -- Sedno ticketu.
- [x] `web/page/drivers/netflix/fixture-guard.ts`, `web/scripts/sanitize-fixture.mjs` -- wartości z Code Map. -- Fixture'y przez sanitizer.
- [x] `web/page/drivers/netflix/fixtures/watch-skip-intro.html`, `watch-next-episode.html` -- wynik sanitizera ze zrzutów, `--screen watch --date 2026-11-01`. -- `verify` ticketu.
- [x] `web/page/drivers/netflix/watch-prompts.test.ts`, `web/page/runtime/screen.test.ts` -- każdy wiersz macierzy przez cały runtime, a tik w `screen.test.ts`. -- `verify` ticketu.
- [x] `tools/check-netflix-dpad.ps1` -- krok `15. episode prompts`, Home to 16, restart 17, parametry, nagłówek, `summary.episodePromptsRan`, werdykt. -- Żywy dowód.
- [x] `architecture-mediastation/architecture-mediastation.md`, `.memlog.md` -- AD-6: reguła przycisków na `watch`, `onTick`, pomiary. -- Spine zgodny z kodem.
- [x] Mutacje z Verification, oblane testy w Implementation Notes. -- Dowód, że testy coś pilnują.

**Acceptance Criteria:**
- Given opublikowana aplikacja na odcinku z czołówką, when przycisk się pokazuje, then ring stoi na nim bez klawisza, a OK przewija za czołówkę bez zmiany `paused` i bez `trustedKeyDispatched`.
- Given czołówka pominięta, when pilot daje OK, then 0 ringów, `paused` zmienia się w obie strony, a log ma `trustedKeyDispatched {key: Space}`.
- Given ten sam przebieg, when pojawia się przycisk końca odcinka, then ring stoi na następnym odcinku bez klawisza, pozycja przycisku w oknie się nie zmienia, a OK trafia w przechwycenie sondy jako 1 klik w ten przycisk, bez `trustedKeyDispatched`.
- Given przebieg z `-EpisodePrompts`, when krok się kończy, then adres to ten sam odcinek, a pozycja jest do 30 s od startowej. Inaczej FAIL z tekstem, że konto wymaga sprawdzenia.
- Given przebieg bez `-EpisodePrompts`, odcinek bez czołówki albo brak karty serialu, when biegnie kontrola, then niedostępna część ma powód w dowodach, a werdykt to mówi.
- Given `tools/check-netflix-screens.ps1`, `tools/check-browserhost-action.ps1` i `tools/check-browserhost-e2e.ps1`, when biegną po tej zmianie, then kod 0.
- Given `git diff <baseline_revision> --stat`, when czytelnik go przegląda, then pliki ticketów poza tym planem, `src/`, `web/page/runtime/focus.ts` i `web/page/runtime/raw-keys.ts` są bez zmian.

## Implementation Notes

Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`). `MediaStation-PauseMeasure` w stanie `Ready`, `foreground.lock` nie istniał w czasie sond z planowania.

**Trasa:** ponad 100 linii, głównie testy i krok kontroli, więc `full`.

**Implementacja, ran on UM760** (płyta `F7BSI`, model `EliteMini Series`, zidentyfikowane poleceniem z AGENTS.md), Edge. `foreground.lock` nie istniał przed żadnym przebiegiem, a `MediaStation-PauseMeasure` było w stanie `Ready`.

**Wynik ogólny: kontrola `check-netflix-dpad.ps1` kończy się kodem 1, nie 0 ani 2.** Krok 15 nie zgłasza problemu; oblewa krok 5, którego ten wpis nie zmienia (niżej). Czołówka nie ma dowodu na żywo.

**Przebiegi z `-EpisodePrompts`: 3 z 3, limit wyczerpany.**

| Nr | Dowody | Kod | Co się stało |
|---|---|---|---|
| 1 | `netflix-dpad-evidence-20261101-010746` | 1 | Błąd skryptu: `$episodePrompts` to ta sama zmienna co `[switch]$EpisodePrompts`, bo PowerShell nie rozróżnia wielkości liter. Przerwanie na pierwszej linii kroku, przed pierwszym przewinięciem. |
| 2 | `netflix-dpad-evidence-20261101-011545` | 1 | Prawdziwy błąd produktu: ring przesunął cały odtwarzacz, `y` przycisku z 980 na 935. Czołówka: „nie dotyczy”. |
| 3 | `netflix-dpad-evidence-20261101-012913` | 1 | Krok 15 bez problemu: `y` 980 przed ringiem i po nim, ring po 46 ms, 1 przechwycony klik, 0 `trustedKeyDispatched`, napisy kliknięte po 407 ms, ten sam odcinek. Czołówka: „nie dotyczy”. Oblewa krok 5. |

**Stan konta po przebiegach, do sprawdzenia przez użytkownika.** Każdy powrót mieścił się w 30 s od startu swojego przebiegu (21,75 do 21,79 s), a następny odcinek nie ruszył. Przesunięcia sumują się jednak między przebiegami: odcinek z karty z 23,99 s na ok. 68 s, a odcinek z `-IntroEpisodeId` z 0,29 s na ok. 42 s. To profil kontroli, czyli kafelek 1 z kroku 2. Pozycje startowe nie zgadzają się z ok. 942 s i ok. 267 s z sekcji „Pozycje na koncie”. Odcinek z karty stał przy ok. 24 s już w dowodach 7.13 (`20261101-001735`, `002557`), przed sondami planowania, więc to nie skutek tego wpisu; inny profil w sondach to przypuszczenie. Odcinek z `-IntroEpisodeId` zaczynał tam od 0,29 s, więc 22 s gry najpewniej dodało mu wpis „kontynuuj oglądanie”. Nie cofałem tego: usunięcie z historii oglądania to decyzja użytkownika.

**Krok 5 oblewa niezależnie od tego wpisu.** Od przebiegu 3 pierwszy rząd z przyciskiem w prawo to `progress-card`, a wcześniej `standard-card`. Na nim ring wychodzi poza ekran po ósmym `right`. Przebieg bez przełącznika (`20261101-013950`) daje te same 5 problemów, a bundle z `fa02bc6`, opublikowany obok i bez `player-skip-` (`20261101-015323`, kod 1), też te same 5. Przyczyny w silniku nie potwierdzałem, a `focus.ts` jest poza zakresem, więc to wpis w `deferred`. Kontroli nie poluzowałem, bo ukryłaby prawdziwy błąd.

**Czołówka.** Krok 15b nie znalazł przycisku: 23 próbki, przewinięcia dotarły do celu, `inDom` 0 na każdej. Działanie na czołówce pilnują fixture `watch-skip-intro` ze zrzutu i testy, a ta sama gałąź drivera obsługuje przycisk następnego odcinka, sprawdzony na żywo. Kryterium „OK przewija za czołówkę” nie jest potwierdzone na żywo. Zrzut `prompt-intro.png` nie powstał. `prompt-next.png` obejrzany: ring na „Następny odcinek”.

**Weryfikacja:**

| Polecenie | Wynik |
|---|---|
| `npm ci`, `npm run contracts:generate`, `npm test`, `npm run typecheck`, `npm run build:page` | kody 0; 29 plików, 1097 testów |
| `dotnet build MediaStation.slnx -c Release` | 0 błędów, 0 ostrzeżeń |
| `dotnet test MediaStation.slnx -c Release --no-build` | 2011 przechodzi, 0 pominiętych |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0 |
| `check-netflix-dpad.ps1 -EpisodePrompts -IntroEpisodeId <numer>` | **kod 1** (krok 5); `20261101-012913` |
| `check-netflix-dpad.ps1` | **kod 1** (krok 5), krok 15 „nie dotyczy”; `20261101-013950` |
| `check-netflix-screens.ps1` | kod 0; `netflix-screens-evidence-20261101-014821` |
| `check-browserhost-action.ps1` | kod 0; `browserhost-action-evidence-20261101-014938` |
| `check-browserhost-e2e.ps1` | kod 0, 5 faz, 11 pass, 0 fail, 0 skipped; `browserhost-e2e-20261101-014957` |

Po ostatnich przebiegach zmieniły się w `tools/check-netflix-dpad.ps1` nagłówek, koniec skanu czołówki (niższa z wartości `$IntroScanLastSeconds` i długość minus `$NextScanStopFromEndSeconds`, a bez długości skan się nie zaczyna) i wypisanie braków przy FAIL. Te zmiany nie biegły na żywo, bo limit przebiegów jest wyczerpany; plik przechodzi parser, a kod produktu jest ten sam co w publikacji. `git diff fa02bc6 --stat` nie obejmuje `src/`, `focus.ts` ani `raw-keys.ts`. Numer `-IntroEpisodeId` nie występuje w plikach repo tego wpisu ani w `measurements.jsonl` przebiegów z 2026-11-01 po 01:00 UTC.

**Poza Code Map, bo inaczej nie przechodzi:** `web/page/drivers/netflix/fixture-guard.test.ts` wymagał znacznika z pełną nazwą pliku, a plan każe użyć `--screen watch`, a sanitizer przyjmuje jako ekran tylko litery. Test porównuje teraz część nazwy przed pierwszym myślnikiem.

**Mutacje (każda oblała test, kod przywrócony; liczone po ostatniej zmianie drivera):**

| Mutacja | Oblane testy | Przykład |
|---|---|---|
| Cel bez warunku `visibility` | 5 | `pokazanie bez mutacji DOM` |
| `control-next` w selektorze | 7 | `control-next i control-episodes: bez ringu` |
| `watch-credits-seamless-button` w selektorze | 8 | `następny odcinek obok napisów` |
| OK przy przycisku wysyła też `Space` | 4 | `OK czołówka z ringiem` |
| `onTick` bez warunku `reported` | 6 | `przycisk w WATCH_VIEW poza adresem /watch` |
| Zdejmowanie każdego ringu | 3 | `ring bez przycisku: stoi jak dotąd` |
| Timer bez `try` | 1 | `wyjątek onTick` |
| Gałąź `watch` przed `soleTargets` | 1 | `reported profiles, kafelki jeszcze w DOM` (`watch-keys.test.ts`) |
| Spoza listy: `onScreen` nie zdejmuje ringu | 1 | `wyjście z watch przy ringu na przycisku` |
| Spoza listy: OK czyta stan z tiku | 4 | `ukryty tuż przed OK` |
| Spoza listy: ring przewija odtwarzacz | 3 | `ring bez przewijania` |
| Spoza listy: interwał bez `onTick` | 3 | `driver bez onTick: brak timera` |

**Sprostowanie koordynatora.** „Krok 5 oblewa niezależnie od tego wpisu” dotyczy kodu, bo bundle z `fa02bc6` oblewa tak samo. Zmiana stanu konta z przebiegów tego wpisu jest prawdopodobnym, niedowiedzionym wyzwalaczem. Sondy z planowania wybierały pierwszy kafelek, a kontrola pracuje na zapamiętanym kafelku 1. Dlatego pozycje ok. 942 s i ok. 267 s dotyczą kafelka 0, a numer odcinka z planu trafił do profilu, w którym ten odcinek nie miał historii. To błąd planu.

## Plan Change Log

- **Koordynator, po przebiegach: `-IntroEpisodeId` z planu pochodził z innego profilu niż ten, na którym pracuje kontrola.** Plan podał numer odcinka z sondy na kafelku 0 bez sprawdzenia profilu kontroli, więc przebieg otworzył odcinek bez historii na kafelku 1. Nagłówek kroku 15 ostrzega teraz przed tym.
- `ringInPlace` zamiast samego `focus.set` z Design Notes. Powód: kryterium „pozycja przycisku w oknie się nie zmienia” oblało na żywo, bo `set` przewija do środka, a `focus.ts` ma zostać bez zmian. Na czas `set` przycisk ma własne, puste `scrollIntoView`, usuwane zaraz potem.
- Krok 15d wraca na `t0` z kroku a, nie na `t0` odczytane ponownie w c. Powód: kryterium mówi o pozycji startowej, a odczyt z c ma już sekundy zagrane w a i b; byłoby to ponad 30 s od startu. Odczyt z c idzie do dowodów jako `readAgain`.
- Krok 15 przy `-EpisodePrompts` z niedostępną częścią kończy się kodem 2, a bez przełącznika kod się nie zmienia. Powód: plan rozstrzyga tylko drugi przypadek, a prośba o krok, który nie pobiegł, nie powinna dawać PASS.
- Krok 15b liczy 2,2 s od dotarcia przewinięcia i zapisuje próbki. Powód: przebieg 2 nie mówił, dlaczego skan nic nie znalazł. Współrzędne sprawdza też na czołówce.
- Termin 4 s pilnuje też timer na stronie, 3,5 s od pokazania przycisku; bez napisów przewija z powrotem. Powód: odczyt logu i zrzut ekranu w skrypcie mogą zająć dużą część terminu.

## Review Triage Log

### 2026-11-01 — Review pass
- verdicts: 33 findings — high 1, medium 3, low 26, false 1, maybe-false 2
- findings:
  - `[low]` `[reject]` Blind: `isInView` nie sprawdza pionu, a `ringInPlace` wyłącza przewijanie — prawda, ale zmierzone przyciski stoją na ekranie (`y` 886 i 980), a poprawka to dodatkowy warunek na stan, którego nie pokazano.
  - `[maybe-false]` `[reject]` Blind: zanikanie przez `opacity` przy `visibility: visible` — pomiar widział usunięcie z DOM, a nie zanikanie. Rozstrzygnęłaby próbka w trakcie znikania; nawet wtedy to ułamek sekundy, więc tylko `low`.
  - `[low]` `[reject]` Blind: `player-skip-` szerszy niż dowody — prawda, zmierzono tylko `player-skip-intro`. Decyzja jest w Design Notes, a inny przycisk tej rodziny też jest pominięciem.
  - `[low]` `[patch]` Blind: AD-6 przeczy sobie — reguła 7.13 odsyła do 7.14, a kontrakt drivera wymienia `onTick`.
  - `[medium]` `[patch]` Blind: krok 5 opisany jako niezależny, a ta sama notatka wskazuje przebieg tego wpisu jako wyzwalacz — `.memlog.md`, nagłówek kroku 15, wpis `deferred` i sprostowanie w Implementation Notes rozdzielają kod od stanu konta.
  - `[low]` `[reject]` Blind: żaden z dwóch wyników z tytułu nie ma dowodu przez driver na żywo — prawda, ale `verify` ticketu dopuszcza „nie dotyczy” z powodem i przeniesienie do odbioru. Jest w Auto Run Result, a poprawką byłaby edycja tego planu.
  - `[low]` `[patch]` Blind: skan czołówki bez ochrony końca odcinka — koniec skanu ograniczony długością minus `$NextScanStopFromEndSeconds`, a bez długości wpis o braku. Tylko test parsera, bo limit przebiegów jest wyczerpany.
  - `[low]` `[reject]` Blind: krok 15c bez czekania na dotarcie przewinięcia — skutkiem jest fałszywe „nie dotyczy”, a przebieg 3 przeszedł; zmiany kroku nie da się już sprawdzić na żywo.
  - `[low]` `[reject]` Blind: `Restore-EpisodePosition` naciska OK i idzie dalej po nieudanym powrocie — pierwsze wymaga przycisku na pozycji powrotu, drugie jest już zgłaszane jako `Problem`; poprawka to nowe gałęzie w kodzie bez możliwości żywego testu.
  - `[low]` `[reject]` Blind: brak automatycznego strażnika numerów odcinków — dowody leżą poza repo, a numer pochodzi z linii poleceń; ręczne sprawdzenie jest w Implementation Notes.
  - `[low]` `[reject]` Blind: limit 3 przebiegów tylko w opisie, `-IntroEpisodeId` bez przełącznika ignorowany — reguła dotyczy tej implementacji, a skutkiem drugiego jest „nie dotyczy”.
  - `[low]` `[reject]` Blind: `ringInPlace` bez `try/finally`, tytuł testu mówi o prototypie — `focus.set` nie rzuca w żadnej znanej ścieżce, a pusta metoda na elemencie Netflixa nie ma skutku poza brakiem przewijania.
  - `[low]` `[reject]` Blind: wyjątek w `onTick` jest niewidoczny — ten sam wzorzec co `onScreen` w `report`; poprawka to nowy kanał logu.
  - `[low]` `[patch]` Blind: luki testów — poprawione `toBeGreaterThanOrEqual(2)`, które nie mogło oblać, a dwa przyciski naraz obejmuje nowy test; Back przy ringu, kontenery bez CSS i luźniejszy znacznik w `fixture-guard.test.ts` odrzucone jako mało prawdopodobna regresja.
  - `[low]` `[reject]` Edge: `driver.ts:230-240`, pion — ten sam powód co wiersz Blind.
  - `[low]` `[patch]` Edge: `check-netflix-dpad.ps1:2593-2600`, koniec odcinka w skanie — ta sama poprawka co wiersz Blind. Nie dodano przechwycenia w 15b, bo skan nie dociera już do odliczania.
  - `[low]` `[reject]` Edge: `check-netflix-dpad.ps1:2649-2650`, przewinięcie dłuższe niż 2,2 s — ten sam powód co wiersz Blind.
  - `[maybe-false]` `[reject]` Edge: `driver.ts:230`, `opacity` przy zanikaniu — ten sam powód co wiersz Blind.
  - `[low]` `[reject]` Edge: krok 14 wysyła OK bez przełącznika, a pozycja startowa w oknie przycisku kliknie go — prawda dla produktu i rzadkie: karta przy końcu odcinka zwykle przechodzi na następny, a czołówka daje przesunięcie i fałszywy FAIL. Ryzyko w Auto Run Result.
  - `[low]` `[patch]` Edge: `check-netflix-dpad.ps1:2811-2815`, FAIL ukrywa luki — gałąź FAIL drukuje teraz `$promptGaps`.
  - `[low]` `[patch]` Gap: ukryty przycisk przed widocznym — nowy test, a mutacja „pierwsze dopasowanie” go obleje.
  - `[low]` `[patch]` Gap: wyjście z `watch` z obcym ringiem — nowy test, a mutacja bezwarunkowego `focus.set(null)` go obleje.
  - `[high]` `[defer]` Gap, inne: kod 1 maskuje nowe awarie kroku 15 — potwierdzone w czterech przebiegach; wpis w `deferred`.
  - `[low]` `[reject]` Intent: tytułowe działanie nie przeszło przez driver na żywo — ten sam powód co wiersz Blind.
  - `[low]` `[reject]` Intent: pokazanie przycisku w testach to styl, a nie klasa — przejście klasy pokrył przebieg na żywo dla następnego odcinka (ring po 46 ms).
  - `[low]` `[patch]` Intent: brak ciągu OK, zniknięcie, OK w `npm test` — nowy test dla każdego z dwóch przycisków.
  - `[medium]` `[defer]` Intent: „nie dotyczy” czołówki to brak znaleziska o nieznanej przyczynie — wpis w `deferred` z procedurą odbioru.
  - `[medium]` `[patch]` Intent: „ten wpis tego nie spowodował” — ta sama poprawka co wiersz Blind.
  - `[low]` `[reject]` Intent: OK klika przycisk także na pauzie, a J2 mówi „OK wznawia” — R5 epiki daje OK przyciskowi bez warunku pauzy, a po jego zniknięciu kolejne OK wznawia. Do sprawdzenia przy wpisie 17 i odbiorze.
  - `[low]` `[reject]` Intent: „Czy nadal oglądasz?” i inne ekrany — ticket mówi o dwóch przyciskach; wpis `deferred` z planowania zostaje.
  - `[low]` `[reject]` Intent: `player-skip-recap` bez pomiaru — ten sam powód co wiersz Blind o prefiksie.
  - `[false]` `[reject]` Intent: „fokus” jako fokus DOM — AD-6 definiuje fokus strony jako ring bez `el.focus()`, a ten kod właśnie to robi.
  - `[low]` `[reject]` Intent: dodatki spoza treści ticketu (`onTick`, `ringInPlace`, strzałki, przełącznik) — pierwsze dwa wynikają z pomiarów, strzałki z R5, a przełącznik chroni konto.

## Design Notes

**Driver.** Zarys, bez przesądzania nazw:
```ts
const PROMPTS = '[data-uia^="player-skip-"], [data-uia^="next-episode-seamless-button"]';
function visiblePrompt(document, focus) { /* w WATCH_VIEW, isInView, visibility */ }
function syncPrompt(document, focus) {
  const prompt = visiblePrompt(document, focus);
  if (prompt !== null) focus.set(prompt);
  else if (promptRing !== null && focus.current() === promptRing) focus.set(null);
  promptRing = prompt;
  return prompt;
}
```
`onAction`, gałąź `watch`, po sprawdzeniu `WATCH_VIEW`: `const prompt = syncPrompt(...)`; `ok` z przyciskiem to `prompt.click()` i koniec, a reszta jak dotąd. `onTick`: `if (reported === 'watch') syncPrompt(...)`. `onScreen` przy wyjściu z `watch` zdejmuje ring przycisku, gdy nadal na nim stoi, i zeruje `promptRing`. Wyjątek: `limit` i `error` same przestawiają ring, więc to się nie gryzie.

Prefiks `player-skip-`, bo czołówka i streszczenie to ten sam przycisk Netflixa, a OK ma go użyć. `visibility` z obliczonego stylu dziedziczy się po kontenerze. Przezroczystości nie sprawdzamy: pomiar widział `opacity: 0` razem z `hidden`.

**Tik.** `setInterval` w `watchScreens`, co 250 ms, tylko gdy driver ma `onTick`. Oszczędność: driver wychodzi po porównaniu `reported`. Obserwator bez `attributes` zostaje, bo na `/watch` pasek postępu i napisy budziłyby go ciągle, a tik i tak jest ograniczony.

**Krok 15 kontroli, `-EpisodePrompts`, opcjonalnie `-IntroEpisodeId <id>`.** Id tylko z linii poleceń, nigdy w dowodach ani w repo. Bez przełącznika: wpis „nie dotyczy”. Wymaga karty `progress-card`, której tytuł ma w odtwarzaczu `control-episodes` albo `control-next` po ruchu myszy, albo `/title` z `dropdown-toggle`. Film to „nie dotyczy”. Do dowodów idą liczby, boole i `data-uia` przycisków. Sonda przewija przez `netflix.appContext.state.playerApp.getAPI().videoPlayer`, jak w sondach z planowania; brak API to „nie dotyczy”.
- a. Otwórz `/watch/<jbv>` karty, zapamiętaj w zmiennej numer odcinka z adresu i `t0`.
- b. Czołówka: odcinek `-IntroEpisodeId`, a bez niego odcinek z karty. Skan co 15 s do 340 s, po 2,2 s na krok, do widocznego `player-skip-`. Brak to „nie dotyczy” tej części. Znalazł: do 1 s jeden ring na nim bez klawisza, zrzut `prompt-intro.png`. OK: `pageActionDelivered` +1, `trustedKeyDispatched` +0, `paused` bez zmian, `t` rośnie ponad upływ, przycisk znika. Do 1 s 0 ringów. OK: `paused` `true`, `Space` +1. OK: `paused` `false`. Powrót tego odcinka na jego pozycję startową i 22 s gry.
- c. Odcinek z karty: `/watch/<numer>`, `t0` jeszcze raz. Przechwycenie sondy zawęża się do `[data-uia^="next-episode-seamless-button"]`, a `watch-credits-seamless-button` przechodzi. Przewinięcie od `d - 300` co 15 s do pojawienia się przycisku; od pojawienia się liczy się termin 4 s. Do 2 s jeden ring na nim bez klawisza, współrzędne przycisku ±1 px przed i po ringu. Zrzut `prompt-next.png`. OK: 1 przechwycony klik, `trustedKeyDispatched` +0, adres ten sam. Klik sondy w napisy w `finally`. Do 1 s 0 ringów. OK: `paused` `true`. OK: `paused` `false`.
- d. Powrót na `t0`, 22 s gry. Numer odcinka w adresie równy zapamiętanemu i `t` do 30 s od `t0`. Gdy następny odcinek jednak ruszył: `/watch/<numer>`, `t0`, 22 s gry i `Problem` z tekstem, że pozycja następnego odcinka wymaga sprawdzenia. `/browse` z kartami.

Kod 0 = PASS, 1 = FAIL, 2 = nie dotyczy z powodem. Bez fizycznego pilota i TV: sprawdza je odbiór epiki. Sam start następnego odcinka też: tu pilnuje tego przechwycony klik, a działanie `.click()` na tej grupie przycisków potwierdzają pomiary na czołówce i napisach.

## Verification

Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), zidentyfikowane 2026-11-01 poleceniem z AGENTS.md. Przed żywymi kontrolami sprawdzić `foreground.lock`; kontrola sama czeka.

**Commands:**
- `npm ci`, `npm run contracts:generate`, `npm test`, `npm run typecheck`, `npm run build:page` w `web/` -- kod 0. `contracts:generate` wymaga wcześniej `dotnet build`, który eksportuje schematy.
- `dotnet build MediaStation.slnx -c Release` -- 0 błędów.
- `dotnet test MediaStation.slnx -c Release --no-build` -- wszystko przechodzi, 0 pominiętych.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` -- kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1 -EpisodePrompts -IntroEpisodeId <numer odcinka z czołówką>` -- kod 0 albo 2 z powodem. Numer odcinka z czołówką: `%LOCALAPPDATA%\MediaStation\logs\skip-probe-20261101-004636\intro-episode-id.txt`, poza repo.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` -- kod 0 albo 2 z powodem; krok 15 „nie dotyczy”.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-screens.ps1`, `tools/check-browserhost-action.ps1`, `tools/check-browserhost-e2e.ps1` -- kod 0.

**Mutacje (każda ma oblać właściwy test, kod przywrócony):** cel bez warunku `visibility`; `control-next` w selektorze; `watch-credits-seamless-button` w selektorze; OK przy przycisku wysyła też `Space`; `onTick` bez warunku `reported`; zdejmowanie każdego ringu zamiast ringu przycisku; timer bez `try`; gałąź `watch` przed `soleTargets`.

**Manual checks (if no CLI):**
- Obejrzeć `prompt-intro.png` i `prompt-next.png`: ring widoczny na przycisku. Fizyczny pilot, TV i start następnego odcinka sprawdza odbiór epiki.

**Weryfikacja koordynatora, po poprawkach z przeglądu (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-01, świeża publikacja).** `foreground.lock` nie istniał, a `MediaStation-PauseMeasure` było w stanie `Ready`.

| Polecenie | Wynik |
|---|---|
| `npm run contracts:generate`, `npm test`, `npm run typecheck`, `npm run build:page` | kody 0; 29 plików, 1101 testów |
| `dotnet build MediaStation.slnx -c Release` | kod 0, 0 błędów |
| `dotnet test MediaStation.slnx -c Release --no-build` | kod 0; 2011 przechodzi, 0 pominiętych |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0 |
| `tools/check-netflix-screens.ps1` | kod 0, PASS |
| `tools/check-browserhost-action.ps1` | kod 0, PASS |
| `tools/check-browserhost-e2e.ps1` | kod 0, 5 faz, 11 pass, 0 fail, 0 skipped |
| `tools/check-netflix-dpad.ps1` | **kod 1**, oczekiwane 0 albo 2: te same 5 problemów kroku 5; `netflix-dpad-evidence-20261101-022411` |
| `tools/check-netflix-dpad.ps1 -EpisodePrompts ...` | nie powtórzone, limit 3 przebiegów wyczerpany; ostatni wynik `20261101-012913`, przed zmianą końca skanu i wydruku FAIL |

Lista problemów `summary.problems` jest identyczna w `012913`, `013950` i `015323` (bundle z `fa02bc6`), a `022411` drukuje te same 5 pozycji. Audyt macierzy: każdy z 18 wierszy ma test w `watch-prompts.test.ts` albo `screen.test.ts`, który biegł i przeszedł.

## Auto Run Result

Status: built. Maszyna: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`). Ticket nie jest oznaczony jako `done`: robi to orkiestrator.

**Najważniejsze.** `tools/check-netflix-dpad.ps1` kończy się kodem 1 na kroku 5, a plan wymagał 0 albo 2. Kod tego wpisu tego nie powoduje, bo bundle z `fa02bc6` oblewa identycznie, ale stan konta zmieniony przez przebiegi tego wpisu najpewniej to odsłonił. Wada dotyczy karuzeli na rzędzie `progress-card` i jest w `deferred` jako `high`. Status to `built`, bo `verify` ticketu jest spełnione, a ścieżka `defer` obejmuje wadę spoza tej zmiany; kolejne wpisy epiki dostaną z tej kontroli kod 1.

**Podsumowanie.** Widoczny przycisk pominięcia czołówki albo następnego odcinka dostaje ring bez klawisza, a OK klika go zamiast pauzy. Po jego zniknięciu ring schodzi, a OK znów pauzuje. Strzałki dalej przewijają.

**Pliki.**
- `web/page/runtime/driver.ts`, `screen.ts` -- opcjonalne `onTick` co 250 ms.
- `web/page/drivers/netflix/driver.ts` -- selektory, ring bez przewijania, OK na przycisku.
- `web/page/drivers/netflix/fixtures/watch-skip-intro.html`, `watch-next-episode.html` -- fixture'y z sanitizera.
- `web/page/drivers/netflix/fixture-guard.ts`, `fixture-guard.test.ts`, `web/scripts/sanitize-fixture.mjs` -- nowe wartości i znacznik `ekran-stan`.
- `web/page/drivers/netflix/watch-prompts.test.ts`, `web/page/runtime/screen.test.ts` -- macierz i tik.
- `tools/check-netflix-dpad.ps1` -- krok 15 za `-EpisodePrompts`, Home to 16, restart 17.
- `architecture-mediastation/architecture-mediastation.md`, `.memlog.md` -- AD-6 i pomiary.

**Wyniki przeglądu.** 33 zgłoszenia: 1 high, 3 medium, 26 low, 1 false, 2 maybe-false. Bez `intent_gap` i `bad_plan`.
- Poprawione: 2 wiersze `medium` jednego wpisu (przypisanie przyczyny kroku 5) i 8 wierszy `low`: AD-6, koniec skanu (2 wiersze), wydruk FAIL, oba nowe testy Gap, ciąg OK-zniknięcie-OK, asercja `onTick`.
- Odroczone: `high` kod 1 maskuje nowe awarie; `medium` nieznana przyczyna braku czołówki w kontroli. Wszystkie w `deferred`, razem z wpisami z planowania i implementacji.
- Odrzucone: każde ma powód w Review Triage Log. Główne: pion i `opacity` bez pokazanego stanu, prefiks `player-skip-`, dowód tytułowego działania w odbiorze, krok 14 w oknie przycisku, OK na pauzie, ekrany spoza ticketu.

**Follow-up review: nie.** Pierwszy przebieg, poprawiony 0 high i 1 wpis medium, a próg to high albo dwa medium.

**Weryfikacja.** Tabela koordynatora w Verification. Dowód na żywo przez driver: następny odcinek, ring po 46 ms, `y` przycisku bez zmian, 1 przechwycony klik, 0 `trustedKeyDispatched`, `prompt-next.png` obejrzany przez implementatora. Sondy z planowania bez drivera: `.click()` działa na `player-skip-intro` i `watch-credits-seamless-button`.

**Ryzyka, które zostają.**
- Skutki na prawdziwym koncie. Na kafelku 0 sonda z planowania uruchomiła następny odcinek przez odliczanie; obie pozycje przywrócono i sprawdzono (ok. 942 s i ok. 267 s). Na kafelku 1 odcinek z karty przesunął się z ok. 24 s na ok. 68 s, a odcinek z `-IntroEpisodeId` z 0,29 s na ok. 42 s i najpewniej ma nowy wpis „kontynuuj oglądanie”, bo plan podał numer z innego profilu. Tego nie cofano, a usunięcie z historii to decyzja użytkownika. Ostatnie przebiegi mogły te pozycje jeszcze nieco przesunąć.
- Tytułowe działanie przez driver nie przeszło na żywo: rzeczywiste pominięcie czołówki i start następnego odcinka sprawdza odbiór epiki. Czołówka nie pojawiła się w przebiegu kontroli z nieznanego powodu.
- Koniec skanu i wydruk luk w FAIL przeszły tylko test parsera, a limit przebiegów jest wyczerpany.
- Odliczanie do następnego odcinka trwało 5-10 s, więc każdy przebieg `-EpisodePrompts` ma małe ryzyko jego startu na prawdziwym koncie. Dlatego krok jest za przełącznikiem.
- Przy widocznym przycisku OK nie pauzuje ani nie wznawia. Wpis 17 i odbiór powinny sprawdzić powrót na pauzie przy widocznym przycisku.
- Karta z pozycją w oknie przycisku sprawi, że OK w kroku 14 kliknie przycisk.
- Fizyczny pilot i TV: odbiór epiki.
