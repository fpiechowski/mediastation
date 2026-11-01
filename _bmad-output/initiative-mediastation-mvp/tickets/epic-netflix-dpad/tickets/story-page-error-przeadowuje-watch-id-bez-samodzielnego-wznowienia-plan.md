---
title: '`page-error` przeładowuje `/watch/<id>` bez samodzielnego wznowienia'
type: 'feature'
ticket: '18'
created: '2026-11-01'
status: done
baseline_revision: '460e880a41b2e6d33ccb64c14f0a0083cffa8c11'
route: 'full'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter','edge-case-hunter','verification-gap','intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: ['{project-root}/AGENTS.md']
warnings: ['oversized']
deferred:
  - summary: >-
      Odbiór epiki na UM760 ma sprawdzić `page-error` tam, gdzie ten przebieg nie miał dowodu: prawdziwy błąd odtwarzacza, dźwięk po reloadzie, czarny ekran po powrocie i Back z przeładowanego odcinka.
    evidence: |-
      Żywa kontrola wstawia widok błędu do zdrowego odtwarzacza, bo prawdziwy D7361 zmierzono tylko po 30 min `SW_HIDE`, a produkt i kontrole go nie używają. Zepsuty stan odtwarzacza i kolejność OK, błąd, drugie OK nie są więc sprawdzone. Produkt może nigdy nie dać D7361 po minimalizacji; wynik wpisu 24 (R12) powie, czy pomiar wielogodzinny go wywołał.
      Do sprawdzenia: na pierwszym planie ze słuchu, czy dźwięk przebija się po reloadzie (próbki co 0,5 s: 0 z 88 grających, ale drzewo nie jest wtedy wyciszone); po reloadzie w tle powrót z kafelka pokazuje czarny ekran przy stojącym `t` i `readyState` 4, tak samo jak krok 7 z wpisu 17, więc czy widać, że trzeba nacisnąć OK; Back z przeładowanego odcinka otwartego z karty, czyli z adresu z parametrami, wraca na `/browse` bez ponownego startu tytułu (żywo zmierzony tylko `history.length` bez zmian, Back na takim dokumencie nie był naciśnięty).
    location: >-
      tools/check-netflix-pause.ps1; web/page/runtime/paused-reload.ts; _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/epic-netflix-dpad.md
    severity: low
---

<intent-contract>

## Intent

**Problem:** Gdy Netflix pokaże na `/watch/<id>` ekran błędu, np. D7361, driver tylko stawia ring na głównej akcji, a S8 pokazał, że odzyskuje to ponowne wejście na ten adres. Przeglądarka działa z `--autoplay-policy=no-user-gesture-required`, więc samo przeładowanie wznowiłoby odcinek bez OK, a spec mówi, że odtwarzanie wznawia tylko OK.

**Approach:** Driver na rozpoznanym ekranie `error` pod `/watch/<id>` woła nową metodę API PageRuntime, która zapisuje znacznik w `sessionStorage` i przechodzi `location.assign` na ten sam adres. Nowy dokument przy starcie czyta znacznik i uzbraja trzymanie z `pause.ts`, więc odcinek stoi na pozycji pamiętanej przez Netflixa do OK, a drugi błąd tego samego adresu w ciągu 10 min nie przeładowuje.

## Boundaries & Constraints

**Always:** `Ran on UM760` z identyfikacją maszyny w Verification. Selektory i decyzja „to `page-error`” zostają w driverze, a znacznik i trzymanie w runtime (AD-6). Treść strony, adres i id nie trafiają do logu ani dowodów. Żywa kontrola czeka na `foreground.lock`, a `limit` w czasie pomiaru daje nie dotyczy z powodem. Na koncie Netflixa zapisz pozycję startową i ją przywróć, nie stój na przycisku końca odcinka dłużej niż ok. 4 s, a kontrola pracuje na kafelku 1 (`netflix-live-probes-account-safety`).

**Never:** Nowa metoda CDP, `Page.reload` z hosta, `Runtime.enable`, `SW_HIDE`, także w kontroli. Nowy komunikat strony, gałąź w Orchestratorze, UI MediaStation, zmiana stanu kafelka. Zapis `currentTime` przez produkt: pozycję pamięta Netflix. `video.play()` po reloadzie. Rozszerzenie wyjątku AD-10 na ten reload. Reload na `limit`, na `error` poza `/watch/<id>` i na `error` z terminu bez ekranu błędu. Dotykanie `profiles\netflix`. Rozstrzyganie DW-85 i DW-86.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Błąd na pierwszym planie | `/watch/<id>`, element `ERROR`, ekran `error`, kafelek `Foreground` | `onScreen` raz woła reload na `document.location.pathname`, z prefiksem języka; `screen{error}` idzie jak dotąd, ring na głównej akcji też | Bez UI i bez zmiany stanu kafelka |
| Nowy dokument po reloadzie | Znacznik `pending` | Znacznik skasowany przy starcie runtime, a trzymanie uzbrojone przed `hello`, także bez `<video>`; wideo, które ruszy, jest zatrzymywane; 30 s liczy się od pierwszego wideo | Brak |
| Następny dokument | Znacznik zużyty | Bez trzymania; wideo gra jak dotąd | Brak |
| OK po reloadzie | Trzymanie albo jego koniec, `video.paused` | `video.play()`, bez `trustedKey`, koniec trzymania, jak na wpisie 17 | Brak |
| Błąd w `Background` | Jak wyżej, okno zminimalizowane | Ten sam reload; `hello` daje też `PageSessionReady` i `pause`, a odcinek stoi | `pauseResolved {outcome: staleAnswer}` jak dotąd |
| Drugi błąd tego adresu | Reload tego `pathname` mniej niż 10 min temu, także w nowym dokumencie | Bez reloadu; ekran `error`, ring na głównej akcji | Brak |
| Błąd po 10 min | Znacznik starszy niż 10 min | Znów jeden reload | Brak |
| Inny tytuł | Znacznik innego `pathname` | Reload | Brak |
| Ekran limitu | `limit`, także w widoku błędu | Bez reloadu | Brak |
| Błąd poza odtwarzaniem | `error` na `/browse`, `/watch` bez id, `/title` | Bez reloadu | Brak |
| Termin bez ekranu błędu | `error` z `UNRECOGNIZED_AFTER_MS`, brak elementu `ERROR` | Bez reloadu | Brak |
| Powrót z bfcache | `screens.resend()` na ekranie błędu | Reload tylko przez tę samą regułę 10 min | Brak |
| Brak `sessionStorage` | Dostęp lub zapis rzuca, np. `about:blank` | Bez reloadu, bo bez znacznika odcinek ruszyłby sam; ekran `error` zostaje | Wyjątek nie wychodzi na stronę |
| Zły znacznik | Niepoprawny JSON albo kształt | Traktowany jak brak znacznika | Brak |
| Wyjście w trakcie | Back albo Home na ekranie błędu przed zatwierdzeniem nowego dokumentu | Bez zmian: Back `handled:false`, Home jak dotąd; nowy dokument i tak stoi | Brak |

</intent-contract>

## Code Map

- `web/page/runtime/driver.ts:8` -- `DriverApi`: nowa metoda `reloadPaused(path): boolean`, opisana przy niej.
- `web/page/runtime/runtime.ts:65-81` -- budowa `api`; `createPause` przed `hello()`, a odczyt znacznika tuż po nim. `PageWindow` dostaje opcjonalny dostęp do `sessionStorage`.
- `web/page/runtime/pause.ts:79,:90` -- `arm(seen)` i `PauseControl`: nowa metoda `hold()` = `arm(false)`, tylko gdy driver ma `holdsPause`. Reszta trzymania bez zmian.
- `web/page/runtime/paused-reload.ts` (nowy) -- znacznik `{ path, at, pending }`, klucz w przestrzeni `ms-`, `PAUSED_RELOAD_GUARD_MS = 600_000`. Wzór małego modułu: `idle-cursor.ts`, `raw-keys.ts`.
- `web/page/drivers/netflix/driver.ts:419-449` -- `onScreen`; `:42` `ERROR`, `:48` `WATCH_ID`, `:78` `pathOf`, `:324` `recognizeScreen`, którego wynik `error` daje tylko element `ERROR`, a `reported` może być `error` z terminu. Reload bez `return`: ring na głównej akcji zostaje, jak w R3. Nagłówek pliku do uzupełnienia.
- `web/page/runtime/playback.ts:4` -- zdanie o `pause()` i `play()` zostaje prawdziwe, nie ruszać.
- `web/page/runtime/screen.test.ts:43` -- literał `DriverApi`, wymaga nowej metody.
- `web/page/drivers/netflix/{focus-gate,back,watch-keys,watch-prompts,playback,screens}.test.ts` -- fixture `error.html` na `/watch/1`. jsdom nie nawiguje, więc `pending` przeżyłby do następnego testu i uzbroił trzymanie: `beforeEach` czyści `sessionStorage`, jak `focus-gate.test.ts:116` czyści `localStorage`. Asercji tych testów nie osłabiać.
- `web/page/runtime/pause.test.ts:22`, `runtime.test.ts`, `bundle.dom.test.ts` -- wzorce: fałszywe okno, start bundla.
- `tools/check-netflix-pause.ps1` -- `Get-LoadedHoldProblems:172`, `Get-LoadedSamples:739`, `Test-Standing:752`, `Test-OkResumes:764`, `Wait-Hidden:844`, wstawienie kroków przed „The way back” `:1244`, `summary:1251`, `werdykt:1340-1343`, `Invoke-SelfTest:229`, opis `:18-41`.
- `tools/check-netflix-screens.ps1:438-456,:650` -- `Get-SequenceMismatch`, krok `watch-bad-id` na `/watch/1`: teraz `error`, reload, znów `error` (wraz z tolerowanym `watch`). Przed przejściem na `/browse` krok czeka na drugi `error`, inaczej wyścig dwóch `location.assign`.
- `tools/check-netflix-dpad.ps1:2165-2180` -- krok `error-watch` na `/watch/1`: ring sprawdzany dopiero po drugim `pageScreen error` i `pageHello`, bo pierwszy dokument znika.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md:139` (AD-5), `:357` (AD-10, wyjątek), AD-6 (`DriverApi`), AD-7 (trzymanie), `.memlog.md`; `ux-mediastation/EXPERIENCE.md:161,:251`.

## Tasks & Acceptance

**Execution:**
- [x] `web/page/runtime/paused-reload.ts`, `pause.ts`, `runtime.ts`, `driver.ts` -- znacznik, `hold()`, `DriverApi.reloadPaused` zwracające `false` bez przejścia, gdy reguła 10 min odmawia albo zapis się nie udał; odczyt przy starcie przed `hello` -- Reload bez wznowienia, a runtime nie zna Netflixa.
- [x] `web/page/drivers/netflix/driver.ts` -- w `onScreen`, gdy `name === 'error'`, `recognizeScreen` też daje `error`, a adres pasuje do `WATCH_ID`: `reloadPaused(document.location.pathname)`; komentarz nagłówka -- Decyzja należy do drivera.
- [x] `web/page/runtime/paused-reload.test.ts` (nowy), `pause.test.ts`, `runtime.test.ts`, `screen.test.ts`, `web/page/drivers/netflix/page-error.test.ts` (nowy) i testy z listy Code Map -- po co najmniej jednym teście na każdy wiersz macierzy, na fixture `error.html` i `limit.html`, z `location.assign` podstawionym w teście; dwa dokumenty symulowane przez dwa `start` z tym samym `sessionStorage` -- Pokrycie z `verify`.
- [x] `tools/check-netflix-pause.ps1` -- kroki z Design Notes, `Get-PageErrorProblems`, przypadki `-SelfTest`, opis, `summary`, werdykt -- Żywy dowód z `verify`.
- [x] `tools/check-netflix-screens.ps1`, `tools/check-netflix-dpad.ps1` -- oczekiwania na `/watch/1` zgodne z reloadem, z przypadkiem `-SelfTest` tam, gdzie narzędzie go ma -- Inaczej obie kontrole oblewają przez tę zmianę.
- [x] `architecture-mediastation.md`, `.memlog.md`, `EXPERIENCE.md` -- AD-5: reload przez stronę z pauzą przywróconą, bez wyjątku. AD-10: wyjątek dotyczy tylko DW-56. AD-6: `reloadPaused`. AD-7: trzymanie uzbrojone też po znaczniku. EXPERIENCE: odcinek stoi do OK, zmierzony przebieg -- Spine zgodny z kodem.

**Acceptance Criteria:**
- Given odcinek grający w Netfliksie na bieżącej maszynie, when na `/watch/<id>` pojawi się ekran błędu, then powstaje nowy dokument pod tym samym adresem, a okno aplikacji zostaje na wierzchu bez shella.
- Given ten nowy dokument, when mija 45 s, then w ostatnich 5 s `video.paused` jest prawdziwe, `t` stoi i leży nie dalej niż 60 s od pozycji sprzed błędu; when OK, then `t` rośnie, a `trustedKeyDispatched` się nie zmienia.
- Given reload sprzed chwili, when ten sam adres znów pokaże błąd, then nie ma kolejnego `pageHello`, a strona zostaje na ekranie błędu.
- Given odcinek zapauzowany przez Home, when na ukrytej stronie pojawi się błąd, then po powrocie z kafelka odcinek stoi, a OK go wznawia.
- Given przebiegi powyżej, when aplikacja się kończy, then wyjście 0 i brak błędów oraz ostrzeżeń poza oczekiwanymi w dowodach, a pozycja na koncie wraca do startowej.

## Implementation Notes

Sondy planowania (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-01): `MediaStation-PauseMeasure` w stanie `Ready`, `foreground.lock` nie istnieje. Dowód z S8: ponowne `nav` na `/watch/81771640` po D7361-1254 grało od `t≈519` bez błędu, a selektor `.error-page` S8 łapał ten ekran i driver ma go w `ERROR`. Prawdziwego D7361 nie wywołujemy, bo wymaga `SW_HIDE` przez 30 min, a to zabrania tej ścieżki; dowodem jest widok błędu wstawiony do żywego odtwarzacza.

Ustalenia z budowy (ran on UM760, 2026-11-01):

- `back.test.ts`, wiersz `error` na `/watch/1`: pierwszy błąd teraz przeładowuje, więc test startuje ze świeżym znacznikiem tego adresu. Asercja `expectNoNavigation` zostaje, a Back przy pierwszym przeładowaniu sprawdza `page-error.test.ts`.
- `screens.test.ts` nie startuje runtime, więc nie ma w nim czego czyścić. `beforeEach` z `sessionStorage` dostały `focus-gate`, `back`, `watch-keys`, `watch-prompts` i `playback`.
- `location.assign` na ten sam adres w jsdom nic nie robi i nie loguje, więc testy na prawdziwym oknie nie wymagały podstawiania.
- `-SelfTest` ma tylko `check-netflix-pause.ps1`. `check-netflix-screens.ps1` i `check-netflix-dpad.ps1` go nie mają, więc nowe oczekiwania sprawdziły ich żywe przebiegi.
- Czysty worktree: `npm run contracts:generate` wymaga wcześniej `npm run contracts:export`, bo bez schematów kończy się błędem.
- Pomiar: na pierwszym planie żadna próbka nie złapała grania, a w `Background` 2 z 86, jak we wpisie 17. Próbki idą co ok. 0,5 s, więc 0 nie dowodzi braku krótkiego startu, a słuch należy do odbioru epiki.

## Plan Change Log

Odchylenia od planu, po przeglądzie (ran on UM760, 2026-11-01):

- `reloadPaused` używa `location.replace`, a nie `location.assign` z Approach i Design Notes. Prawdziwy adres ma `?trackId=...`, więc `assign` na samą ścieżkę dodawał wpis historii, a Back z przeładowanego odcinka wracał na adres błędu, którego dokument nie ma znacznika i może ruszyć bez OK. Tekst w `<intent-contract>` zostaje bez zmian, bo jest tylko do odczytu; o zachowaniu decyduje ten wpis. Intencja ticketu, „reload na ten sam `/watch/<id>`”, jest ta sama.
- `tools/check-netflix-pause.ps1`, poza Design Notes: przed wstawieniem widoku sonda dopisuje `?ms=1` przez `history.replaceState` i porównuje `history.length`, a krok 8e ocenia też minimalizację i stan kafelka.
- Wykonawca zmienił też `back.test.ts`: okno testu przekazuje `replace` do tego samego mocka co `assign`, bo inaczej `expectNoNavigation` niczego by nie sprawdzało.

## Review Triage Log

### 2026-11-01 — Review pass
- verdicts: 35 findings — high 0, medium 3, low 31, false 0, maybe-false 1
- findings:
  - `[medium]` `[patch]` Blind: reload bez `location.search` dodaje wpis historii, a Back wraca na adres błędu — `location.replace`, testy na `replace` i brak `assign`, mutant `assign` oblewa 38 testów; żywy krok z `?ms=1` daje `historyDelta` 0.
  - `[low]` `[reject]` Blind: reloady w tle nie mają limitu całkowitego — wymaga błędu powracającego w schowanym dokumencie, a D7361 zmierzono przy wznowieniu; limit życia to nowy stan.
  - `[low]` `[reject]` Blind: `pending` bez wieku wstrzymuje później inny tytuł — wymaga nieudanej nawigacji, skutek to jedno dodatkowe OK, a termin to dodatkowa gałąź.
  - `[low]` `[reject]` Blind: OK między reloadem a zatwierdzeniem dokumentu klika główną akcję — okno trwa ułamek sekundy, skutek to `/browse`, a macierz każe stawiać ring; zostaje jako ryzyko.
  - `[low]` `[patch]` Blind: `DriverApi.reloadPaused` obiecuje stanie do OK także bez `holdsPause` — warunek w komentarzu; jedyny driver ma `holdsPause`.
  - `[low]` `[reject]` Blind: każdy błąd na `/watch/<id>` przeładowuje, nie tylko D7361 — `page-error` w S8 to każdy ekran złapany selektorem, a bez dowodu o kodach lista dozwolonych byłaby zgadywaniem; koszt to jeden reload na 10 min.
  - `[low]` `[patch]` Blind: gwarancja 6 reloadów na adres jest fałszywa, bo znacznik ma jedno miejsce — AD-6 i komentarz mówią o tym samym adresie dwa razy z rzędu i nazywają A, B, A.
  - `[low]` `[patch]` Blind: krok 8e nie sprawdza minimalizacji i stanu kafelka — `iconic` i `stateChanges` przed `Test-Standing`, 5 przypadków `-SelfTest`; przebieg 091844 daje `iconic` prawda, zmiany 0. Wyciszenie nowej sesji audio zostaje dla odbioru.
  - `[low]` `[reject]` Blind: `drift` pusty w tle przechodzi — żywy przebieg ma -4,66 s, a wynik jest w `summary`, więc brak pomiaru widać; ocena po powrocie to dodatkowa ścieżka.
  - `[low]` `[defer]` Blind: czarny ekran po powrocie nie jest nigdzie śledzony — istnieje już w kroku 7 wpisu 17; pozycja w `deferred`.
  - `[low]` `[defer]` Blind: prawdziwy D7361 nie ma sposobu uruchomienia w odbiorze — pozycja w `deferred` nazywa, co zostaje niesprawdzone, a R12 może dać próbkę.
  - `[low]` `[reject]` Blind: `Get-SequenceMismatch` bez `-SelfTest` i luźne `-ge` w `check-netflix-dpad` — dokładną liczbę pilnuje krok 8d, a przebieg `check-netflix-screens` sprawdził sekwencję.
  - `[medium]` `[patch]` Edge: `location.assign` na adres inny niż bieżący dodaje wpis historii — ta sama poprawka co pierwszy wiersz.
  - `[low]` `[reject]` Edge: `error` z terminu, a potem prawdziwy błąd daje tę samą parę, więc `onScreen` nie biegnie — potwierdzone w `screen.ts:44`, ale wymaga dokumentu nierozpoznanego przez ponad 10 s i błędu po tym czasie; ring ma tę samą cechę od wpisu 11, a główna akcja dalej działa. Tik drivera to nowy stan.
  - `[low]` `[reject]` Edge: po odmowie błąd stoi także po 10 min i nic nie ponawia — macierz każe zostać na ekranie, a główna akcja daje wyjście.
  - `[maybe-false]` `[reject]` Edge: element błędu przed tekstem limitu daje reload na limicie — nie wiadomo, czy tekst przychodzi później; rozstrzygnąłby zapis prawdziwego ekranu `limit` (DW-86). Nawet wtedy to jeden reload, czyli najwyżej `low`.
  - `[low]` `[reject]` Edge: OK w oknie reloadu klika główną akcję — ten sam wniosek co wiersz Blind.
  - `[low]` `[patch]` Edge: driver bez `holdsPause` dostaje `true` i rusza sam — ta sama poprawka co wiersz Blind o `DriverApi`.
  - `[low]` `[reject]` Edge: bramka profili po reloadzie, a OK na kafelku kończy trzymanie — użytkownik nacisnął OK, ten sam wniosek co w przeglądzie wpisu 17 o OK przed odtwarzaczem.
  - `[low]` `[reject]` Edge: zegar cofnięty po zapisie wydłuża blokadę — rzadkie, a skutek to ekran błędu z główną akcją.
  - `[low]` `[reject]` Edge: `pending` bez wieku po nieudanej nawigacji — ten sam wniosek co wiersz Blind.
  - `[low]` `[patch]` Edge (claim): blokada nie działa na adres przy A, B, A — ta sama poprawka co wiersz Blind o gwarancji.
  - `[low]` `[reject]` Edge (claim): 30 s liczy się od elementu, a nie od pierwszego `play` — ten sam wniosek co w przeglądzie wpisu 17; w żywych przebiegach ostatnie 5 s z 45 s stoją.
  - `[low]` `[reject]` Verification (Other): `error` z terminu, a potem prawdziwy błąd — ten sam wniosek co wiersz Edge.
  - `[low]` `[defer]` Intent: prawdziwy D7361 nie jest sprawdzony — ticket dopuszcza „nie dotyczy z powodem”; pozycja w `deferred`.
  - `[low]` `[defer]` Intent: żaden przebieg nie ma naraz prawdziwego błędu i odcinka — ta sama pozycja w `deferred`.
  - `[low]` `[patch]` Intent: „bez wyjątku” w AD-5 przy zmierzonym chwilowym starcie — AD-5 mówi o chwilowym starcie; słuch w pozycji `deferred`.
  - `[low]` `[reject]` Intent: „do OK” obserwowane tylko 45 s — ostatnie 5 s są po końcu trzymania, a wielogodzinną pauzę mierzy wpis 24 (R12).
  - `[low]` `[reject]` Intent: pozycja to pamięć Netflixa, a nie to samo miejsce — zmierzone -5,49 s i -4,66 s; produkt nie może zapisywać `currentTime`.
  - `[low]` `[reject]` Intent: `error` i `page-error` to dwa wiersze EXPERIENCE — ten sam wniosek co wiersz Blind o każdym błędzie.
  - `[medium]` `[patch]` Intent: parametry adresu są tracone i mogą dać wpis historii — ta sama poprawka co pierwszy wiersz.
  - `[low]` `[reject]` Intent: test strony w „Background” nie przechodzi przez hosta — tę ścieżkę daje żywy krok 8e i `BrowserHostTests` z wpisu 17.
  - `[low]` `[reject]` Intent: EXPERIENCE dopasowane do wykonania — nowe zdania mówią, co zmierzono, a R8 dalej obowiązuje.
  - `[low]` `[reject]` Intent: blokada 10 min i odmowa bez zapisu są poza ticketem — chronią prawdziwe konto i regułę „wznawia tylko OK”, a zachowanie ma testy.
  - `[low]` `[reject]` Intent: ring przed reloadem — ten sam wniosek co wiersz Blind o OK w oknie reloadu.

## Design Notes

**Dlaczego `sessionStorage`.** Runtime żyje jeden dokument, a host nie zna przyczyny nawigacji, więc nowy dokument musi dowiedzieć się od poprzedniego. Karta przeżywa nawigację, a nowy proces przeglądarki zaczyna bez znacznika, czyli bez trzymania i bez blokady. Skrypt startowy może biec na `about:blank`, gdzie dostęp rzuca: to brak znacznika. Znacznik `pending` zużywa pierwszy dokument bez względu na adres, bo trzymanie i tak nie zatrzyma niczego poza `holdsPause`.

**Dlaczego `location.assign`, a nie `location.reload`.** Adres z S8 to `/watch/<id>`, bez parametrów odtwarzacza, a API `navigate` już tak działa. `Page.reload` z hosta jest w AD-1 tylko dla reconnectu.

**10 min.** Trwały błąd nie może przeładowywać w kółko prawdziwego konta, nawet w ukrytym oknie. Reguła daje najwyżej 6 reloadów na godzinę na adres, a kolejny D7361 po długiej pauzie dalej ma jeden reload.

**Krótki start wideo.** Trzymanie zatrzymuje wideo po starcie: wpis 17 zmierzył 2 próbki co 0,5 s w ukrytym oknie. Na pierwszym planie sprawdzenie idzie co 250 ms, a drzewo nie jest wyciszone, więc dźwięk może się przebić. Kontrola zapisuje liczbę próbek grających, a słuch należy do odbioru epiki.

**Kroki kontroli, w `tools/check-netflix-pause.ps1`, po 8b, z aplikacją na wierzchu i grającym odcinkiem.** Wstawienie: `Runtime.evaluate` dopina do `[data-uia="watch-video"]` strukturę z `web/page/drivers/netflix/fixtures/error.html`, z zastępnikami zamiast tekstu.

- 8c, pierwszy plan: zapis `t`, znacznik atrybutu dokumentu jak w kroku 8, wstawienie. Oczekiwane: `pageScreen {name: error}`, nowy dokument, `pageHello` +1, `location.pathname` równy poprzedniemu (porównanie w skrypcie, bez zapisu wartości), okno na wierzchu, `iconic` fałszywe, stan kafelka bez zmiany. Potem `-ReloadWatchSeconds` próbek i ocena ostatnich 5 s przez `Get-LoadedHoldProblems`, odległość `t` od pozycji sprzed błędu najwyżej 60 s, a odchyłka w `summary`. Przekroczenie to problem: nie poszerzać tolerancji bez wpisu w Plan Change Log. `Test-OkResumes`.
- 8d, blokada: ponowne wstawienie, 8 s bez nowego `pageHello`, `pageScreen error` +1, po czym sonda usuwa wstawiony widok i wideo gra dalej.
- 8e, `Background`: sonda kasuje znacznik z `sessionStorage`, Home, `Wait-Hidden`, wstawienie, `pageHello` +1, próbki jak wyżej, `Test-Standing`.

Bez sesji, przy `limit` albo zajętej blokadzie: kod 2 z powodem, jak w reszcie narzędzia.

## Verification

Przed pierwszym uruchomieniem: `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"`; wynik w planie.

**Commands:**
- `cd web; npm ci; npm run contracts:generate` -- expected: exit 0.
- `cd web; npm run typecheck; npm test; npm run build:page` -- expected: exit 0.
- `dotnet build MediaStation.slnx -c Release` -- expected: exit 0, 0 ostrzeżeń.
- `dotnet test MediaStation.slnx -c Release` -- expected: exit 0; istniejące skipy bez zmian; dowód, że bundle i kontrakty bez zmian w hoście.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1 -SelfTest` -- expected: exit 0.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` -- expected: exit 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1` -- expected: exit 0; kod 2 tylko z zapisanym powodem „nie dotyczy”.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-screens.ps1` -- expected: exit 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` -- expected: lista problemów bez kroku `error-watch`; znane problemy karuzeli porównane według DW-96, a nie zaliczone w ciemno.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-action.ps1` -- expected: exit 0.

**Manual checks (if no CLI):**
- Mutanty: (1) bez uzbrojenia trzymania po znaczniku oblewa test strony i żywy przebieg; (2) bez reguły 10 min oblewa test blokady; (3) reload na `limit` oblewa test; (4) reload na `error` z terminu oblewa test. Każdy plik przywrócony, wyniki w planie.
- Zrzuty z dowodów obejrzane; ścieżki w planie. Prawdziwy D7361, TV i słuch: nie dotyczy tutaj, bo pierwszy wymaga zakazanego `SW_HIDE`, a pozostałe fizycznej obecności; należą do odbioru epiki na UM760.

## Verification Evidence

Ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-01. `MediaStation-PauseMeasure` w stanie `Ready`, `foreground.lock` nie istniał przed żadnym żywym przebiegiem.

Dowody w `%LOCALAPPDATA%\MediaStation\logs`.

| Polecenie | Wynik |
|---|---|
| `npm ci`, `npm run contracts:export`, `npm run contracts:generate` | exit 0 |
| `npm run typecheck`, `npm test`, `npm run build:page` | exit 0, 1321 testów |
| `dotnet build MediaStation.slnx -c Release` | exit 0, 0 ostrzeżeń |
| `dotnet test MediaStation.slnx -c Release` | exit 0, 2260 testów, 0 pominiętych |
| `tools/check-netflix-pause.ps1 -SelfTest` | exit 0, 76 przypadków |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | exit 0 |
| `tools/check-netflix-pause.ps1` | PASS, `netflix-pause-evidence-20261101-084203` |
| `tools/check-netflix-screens.ps1` | PASS, `netflix-screens-evidence-20261101-084650` |
| `tools/check-netflix-dpad.ps1` | FAIL z tymi samymi 8 problemami co `063307` i `064350`, bez kroku `error-watch`, `netflix-dpad-evidence-20261101-084819` |
| `tools/check-browserhost-action.ps1` | PASS, `browserhost-action-evidence-20261101-085833` |

**Żywy przebieg `check-netflix-pause.ps1`, na widoku błędu wstawionym do odtwarzacza:**

| Krok | Wynik |
|---|---|
| 8c, pierwszy plan | `pageScreen error` +1, `pageHello` +1, nowy dokument, ten sam adres, okno na wierzchu, bez minimalizacji, 0 zmian stanu kafelka |
| 8c, po 45 s | `paused` prawdziwe, `t` stoi, odchyłka -5,6 s, 0 z 87 próbek grających |
| 8c, OK | `t` rośnie, `trustedKeyDispatched` +0 |
| 8d, blokada | `pageScreen error` +1, `pageHello` +0 przez 8 s, strona na ekranie błędu, ring na głównej akcji, a po usunięciu widoku wideo gra dalej |
| 8e, `Background` | `pageHello` +1, `pauseResolved {staleAnswer}`, odchyłka -5,91 s, 2 z 86 próbek grających; po powrocie z kafelka stoi, a OK wznawia bez klawisza |
| Koniec | wyjście 0, ostrzeżenia tylko `appIconMissing` i oczekiwany `pauseResolved timeout`, pozycja wróciła do startowej (0 s), skan wycieków czysty |

**`check-netflix-screens.ps1`:** po `/watch/1` sekwencja `watch error watch error watch browse`, czyli reload i drugi `error`, potem `/browse` bez wyścigu.

**`check-netflix-dpad.ps1`:** `error-watch` dał `pageHello` +2 i ekrany `watch error watch watch error`, a ring stoi na głównej akcji w drugim dokumencie. Lista problemów porównana według DW-96: `right-settled`, `left-1`, `left-4`, `left-7`, `held arrow` i trzy `modal-closed`. Ta sama lista jest w przebiegach `063307` i `064350` sprzed tej zmiany, więc to nie jest skutek tego wpisu i nie jest zaliczone.

**Mutanty, każdy plik przywrócony:**

| Mutant | Wynik |
|---|---|
| 1. Bez uzbrojenia trzymania po znaczniku | 8 testów oblewa; żywy przebieg FAIL, 8 problemów, m.in. `page-error: the video was playing in the last 5 s`, `netflix-pause-evidence-20261101-085917` |
| 2. Bez reguły 10 min | 7 testów oblewa, w tym blokada w `page-error.test.ts` |
| 3. Reload na `limit` | 3 testy oblewają, w tym oba o limicie |
| 4. Reload na `error` z terminu | 1 test oblewa: `error` z terminu na `/watch/<id>` |

**Zrzuty obejrzane**, w `netflix-pause-evidence-20261101-084203`:

- `page-error.png`: zatrzymana klatka z nakładką pauzy.
- `page-error-guard.png`: wstawiony widok błędu z zastępnikami.
- `page-error-hidden-return.png`: czarny ekran przy stojącym `t` i `readyState` 4, tak samo jak `reload-return.png` z kroku 7 tego przebiegu. OK wznawia.
- Te zrzuty pokazują przycięty fragment ekranu z czarnym pasem u góry, także `paused-player.png` z kroku 4, który biegnie przed reloadem, więc reload tego nie powoduje. Przyczyna nie jest ustalona.
- `ring-error.png` w `netflix-dpad-evidence-20261101-084819`: prawdziwy ekran `/watch/1` w drugim dokumencie.

**Nie dotyczy tutaj:** prawdziwy D7361, bo wymaga zakazanego `SW_HIDE` przez 30 min; TV i słuch, bo wymagają fizycznej obecności. Należą do odbioru epiki na UM760.

**Weryfikacja końcowa koordynatora, po poprawkach z przeglądu (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-01, świeża publikacja z końcowego kodu).** `foreground.lock` nie istniał, `MediaStation-PauseMeasure` w stanie `Ready`. Tabela wyżej jest sprzed zmiany na `location.replace`, a ta ją zastępuje.

| Polecenie | Wynik |
|---|---|
| `npm run contracts:export`, `npm run contracts:generate` | kod 0 |
| `npm run typecheck`, `npm test`, `npm run build:page` | kod 0; 34 pliki, 1321 testów |
| `dotnet build MediaStation.slnx -c Release` | kod 0, 0 ostrzeżeń, 0 błędów |
| `dotnet test MediaStation.slnx -c Release --no-build` | kod 0; 2260 przechodzi, 0 pominiętych |
| `tools/check-netflix-pause.ps1 -SelfTest` | kod 0, 81 przypadków |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0 |
| `tools/check-netflix-pause.ps1` | kod 0, PASS, `netflix-pause-evidence-20261101-091844` |
| `tools/check-netflix-screens.ps1` | kod 0, PASS, `netflix-screens-evidence-20261101-092331` |
| `tools/check-browserhost-action.ps1` | kod 0, PASS, `browserhost-action-evidence-20261101-092450` |
| `tools/check-netflix-dpad.ps1` | kod 0, PASS, `netflix-dpad-evidence-20261101-092522` |

**Przebieg 091844.**

- 8c, pierwszy plan: `pageHello` +1, nowy dokument, ta sama ścieżka, `historyDelta` 0 na adresie z parametrem, okno na wierzchu, 0 zmian stanu, odchyłka -5,49 s, 0 z 88 próbek grających. OK: `t` z 186,8 na 187,31, klawiszy +0.
- 8d, blokada: `pageScreen error` +1, `pageHello` +0, strona na błędzie, ring na głównej akcji, a po usunięciu widoku wideo gra.
- 8e, `Background`: `pageHello` +1, `staleAnswer`, `historyDelta` 0, `iconic` prawda, 0 zmian stanu, odchyłka -4,66 s, 2 z 88 próbek grających. Po powrocie stoi, a OK wznawia bez klawisza.
- Koniec: wyjście 0, ostrzeżenia `appIconMissing` i oczekiwany `pauseResolved {outcome: timeout}`, błędów 0, pozycja wróciła z dokładnością 0 s.

**`check-netflix-dpad.ps1` przeszedł w całości.** Znanych 8 problemów karuzeli tym razem nie było na tym samym kodzie produktu w kroku 5-7, co zgadza się z wnioskiem z 7.17, że zależą od stanu konta. To jedna próbka, a nie dowód, że znikły.

**Mutant `assign` zamiast `replace`.** Oblewa 38 testów w 3 plikach, plik przywrócony. Żywego przebiegu tego mutanta nie było, żeby nie obciążać konta. Mutantów 1-4 z tabeli wyżej nie powtarzano: ich kod się nie zmienił.

**Zrzuty obejrzane**, w `netflix-pause-evidence-20261101-091844`: `page-error.png` to odtwarzacz z nakładką pauzy i tytułem, `page-error-hidden-return.png` to czarny ekran z fragmentem planszy. Wszystkie są przycięte do lewej górnej ćwiartki przy skali 200%, co opisuje DW-76, więc zdanie „przyczyna nie jest ustalona” wyżej jest nieaktualne. O pauzie decydują `video.paused` i `t`.

## Auto Run Result

Status: built

**Podsumowanie.** Ekran błędu Netflixa na `/watch/<id>` przeładowuje teraz ten adres przez stronę, bez nowej metody CDP, komunikatu i UI. Znacznik w `sessionStorage` każe nowemu dokumentowi trzymać pauzę od startu, więc odcinek stoi na pozycji pamiętanej przez Netflixa, aż użytkownik naciśnie OK. Ten sam adres nie przeładuje się drugi raz z rzędu w ciągu 10 min, a bez możliwości zapisu znacznika reloadu nie ma.

**Zmienione pliki.**
- `web/page/runtime/paused-reload.ts` (nowy) -- znacznik, blokada 10 min, `location.replace`.
- `web/page/runtime/{pause,runtime,driver}.ts` -- `hold()`, odczyt znacznika przed `hello`, `DriverApi.reloadPaused`.
- `web/page/drivers/netflix/driver.ts` -- decyzja o reloadzie w `onScreen`.
- `web/page/runtime/paused-reload.test.ts`, `web/page/drivers/netflix/page-error.test.ts` (nowe) -- wiersze macierzy.
- `web/page/runtime/{pause,runtime,screen}.test.ts`, `web/page/drivers/netflix/{back,focus-gate,playback,watch-keys,watch-prompts}.test.ts` -- nowe przypadki albo czyszczenie `sessionStorage`.
- `tools/check-netflix-pause.ps1` -- kroki 8c, 8d, 8e i 81 przypadków `-SelfTest`.
- `tools/check-netflix-{screens,dpad}.ps1` -- `/watch/1` z reloadem.
- `architecture-mediastation.md`, `.memlog.md`, `EXPERIENCE.md` -- AD-5, AD-6, AD-7, AD-10, stan `page-error`.

**Przegląd.** 35 uwag z czterech soczewek: 9 wierszy poprawionych (5 pozycji po grupowaniu), 4 wiersze odroczone do jednej pozycji `deferred`, 22 odrzucone.

Odrzucone, z powodem z Review Triage Log:
- Brak limitu reloadów w tle: wymaga błędu powracającego w schowanym dokumencie.
- `pending` bez wieku, dwa wiersze: skutek to jedno dodatkowe OK.
- OK w oknie reloadu i ring przed reloadem, trzy wiersze: ułamek sekundy, skutek to `/browse`.
- Reload na każdy błąd pod `/watch/<id>` i rozróżnienie `error` od `page-error`, dwa wiersze: tak definiuje to S8, koszt to jeden reload.
- `drift` pusty w tle: wynik jest w `summary`.
- `Get-SequenceMismatch` bez `-SelfTest`: dokładną liczbę pilnuje krok 8d.
- `error` z terminu, a potem prawdziwy błąd, dwa wiersze: rzadkie, główna akcja działa.
- Brak ponowienia po odmowie: tak każe macierz.
- Tekst limitu po elemencie (`maybe-false`): najwyżej jeden reload.
- Bramka profili po reloadzie: użytkownik nacisnął OK.
- Cofnięty zegar: rzadkie.
- 30 s od elementu: ostatnie 5 s z 45 s stoją.
- „Do OK” tylko 45 s: wielogodzinną pauzę mierzy wpis 24.
- Pozycja z pamięci Netflixa: zmierzone około 5 s wstecz, a produkt nie zapisuje `currentTime`.
- Test strony bez hosta w `Background`: ścieżkę daje krok 8e.
- EXPERIENCE dopasowane do wykonania: zdania mówią, co zmierzono.
- Blokada i odmowa ponad ticket: chronią konto i regułę OK.

**Rekomendacja kolejnego przeglądu: nie.** Poprawione pozycje po grupowaniu: 0 wysokich, 1 średnia, 4 niskie.

**Weryfikacja.** Tabela „Weryfikacja końcowa koordynatora” wyżej: wszystkie polecenia planu mają kod 0.

**Ryzyka.**
- Dowód żywy stoi na widoku błędu wstawionym do zdrowego odtwarzacza, a nie na prawdziwym D7361.
- Na pierwszym planie drzewo nie jest wyciszone, więc wideo ruszające na chwilę może być słyszalne. Próbki co 0,5 s tego nie rozstrzygają.
- Po reloadzie w tle powrót pokazuje czarny ekran do OK.
- OK tuż po pojawieniu się błędu, przed zatwierdzeniem nowego dokumentu, może kliknąć główną akcję i wyjść na `/browse`.
- Prawdziwy błąd po ponad 10 s nierozpoznanego dokumentu nie daje reloadu ani ringu bez klawisza.
- Znacznik ma jedno miejsce, więc A, B, A w ciągu 10 min znów przeładowuje A.
- Back z przeładowanego dokumentu nie był naciśnięty na żywo; zmierzone jest `history.length` bez zmian.
