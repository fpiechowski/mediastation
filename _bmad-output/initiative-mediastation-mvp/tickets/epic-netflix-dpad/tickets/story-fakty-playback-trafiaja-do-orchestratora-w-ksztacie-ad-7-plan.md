---
title: 'Fakty `playback` trafiają do Orchestratora w kształcie AD-7'
type: 'feature'
ticket: '15'
created: '2026-11-01'
status: done
baseline_revision: '60e23fbd7beb00c0e2c929b21db5a460da674c0e'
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
      Sezon w trakcie emisji daje `lastInSeason: true` przy ostatnim dostępnym odcinku, więc pod AD-12 może powstać przedwczesna karta.
    evidence: |-
      Model odtwarzacza nie mówi o niewyemitowanych odcinkach, a AD-12 zakłada `null` tylko bez wiedzy. Na żywo `lastInSeason: true` nie wystąpiło, bo żadna karta nie była ostatnim odcinkiem sezonu; pilnuje tego `npm test`.
    location: >-
      web/page/drivers/netflix/driver.ts, `episodePlace`
    severity: medium (unverified)
  - summary: >-
      Zmiana lub usunięcie modelu odtwarzacza odcina wszystkie fakty `playback` po cichu, bo bez `kind` nic nie idzie.
    evidence: |-
      Model to nieudokumentowane API, a fallback z DOM jest zakazany. Zobaczy to tylko `tools/check-netflix-playback.ps1` albo `--smoke`; w logu produktu brak faktu nie zostawia śladu.
    location: >-
      web/page/drivers/netflix/driver.ts, `playbackInfo`
    severity: medium
  - summary: >-
      Końcowy `paused` przy następnym odcinku w tym samym dokumencie może mieć pozycję nowego odcinka, gdy `<video>` wyzeruje się przed zmianą `videoId` w modelu.
    evidence: |-
      `seen` czyta bieżące `<video>` przed porównaniem stanu, a kolejność podmiany adresu, modelu i `currentTime` przy starcie następnego odcinka nie jest zmierzona, bo sam start następnego odcinka należy do odbioru epiki (7.14). Dotyczy tylko jednego faktu; poprzednie fakty `playing` mają właściwą pozycję.
    location: >-
      web/page/runtime/playback.ts, `check`
    severity: low (unverified)
  - summary: >-
      Pierwszy fakt następnego odcinka w tym samym dokumencie może nieść pozycję, długość albo `ended` poprzedniego, gdy adres i model zmienią się przed `<video>`.
    evidence: |-
      `check` po zmianie `videoId` woła `finish()` i czyta `seen` z tego samego `<video>`. Przy takiej kolejności fakt z nowym `videoId` ma starą pozycję przez najwyżej 30 s, a pod AD-12 odcinek z `position/duration >= 0.9` może liczyć się jako obejrzany. Kolejność nie jest zmierzona, a test podmienia element i metadane razem. Rozstrzygnie pierwszy `pagePlayback` po przejściu na następny odcinek w odbiorze epiki: `position` bliskie 0 obala to zgłoszenie.
    location: >-
      web/page/runtime/playback.ts, `check`
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Problem:** Strona nie mówi hostowi, co gra: `playback` z AD-7 nie istnieje, a host odrzuca go jako nieznany `type`. Bez tego faktu kafelek nie pozna tytułu, a epic-do-oceny nie ma na czym działać.

**Approach:** Runtime śledzi `<video>` i wysyła fakt przy zmianie `state` i co ~30 s w `playing`, a driver Netflixa podaje metadane z modelu odtwarzacza. Host sprawdza kształt rekordem Core, loguje i przekazuje fakt do Orchestratora, także z `duration` równym 0. Maszyna planowania: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`).

## Boundaries & Constraints

**Always:**
- Payload ma 10 pól AD-7, wszystkie zawsze obecne, a brak wartości to `null`. `position` i `duration` w sekundach. Nieznane `duration` (`NaN`, `Infinity`, `<= 0`) wychodzi jako `0`, a nie `null`: `JSON.stringify(NaN)` dałby `null`, a host to odrzuca.
- `state` czyta runtime z `<video>`. Metadane czyta driver, a runtime nie zna Netflixa. Przy `kind: episode` pole `title` to tytuł serialu.
- Fakt idzie przy pierwszym poznanym stanie, przy każdej zmianie `state`, przy zmianie `videoId` i co 30 s w `playing`. Sprawdzenie biegnie z timera co 1 s i od razu po `play`, `playing`, `pause`, `ended`, `error`.
- Wyjście z odtwarzania w stanie `playing` (`pagehide`, adres inny niż `/watch`, zmiana `videoId`) daje końcowy fakt `paused` z ostatnią odczytaną pozycją.
- Host odrzuca jako `payload`: brak pola, `null` w polu wymaganym, zły typ lub wielkość liter, nieznany `state` lub `kind`, `position` ujemne albo nieskończone, `duration` nieskończone, pusty lub biały `videoId`, `title` i `seriesId`, `season` lub `episode` < 1 albo ułamkowe. `id` różne od `null` to powód `id`.
- `duration` równe 0 albo ujemne przechodzi przez hosta do Orchestratora. Bramka `duration` należy do `RatingPolicy` (epic-do-oceny, Notes).
- Wyjątek drivera w `playbackInfo` liczy się jak brak metadanych i nie zatrzymuje timera.
- Tytuły i identyfikatory trafiają tylko do logu aplikacji: nie do `measurements.jsonl`, repo, planu ani odpowiedzi.

**Never:**
- `video.play()`, `video.pause()`, zapis `currentTime` w produkcie. Nowa metoda CDP, `Runtime.enable`, nowy global.
- Fallback metadanych z DOM: `[data-uia="video-title"]` nie ma go w DOM przy ukrytych kontrolkach (pomiar).
- Fakt bez znanego `kind`: `film` zgadnięty przy serialu dałby fałszywy klucz w `RatingPolicy`.
- Tytuł w snapshocie i linia kafelka, `RatingPolicy`, buforowanie do `StoreLoaded`, komenda `pause`. Zmiana stanu w Orchestratorze na ten fakt. Zmiany plików ticketów i `deferred-work.md`. Oznaczanie ticketu jako `done`.
- Otwieranie tytułu spoza karty `progress-card`.

## I/O & Edge-Case Matrix

| Scenariusz | Stan / wejście | Oczekiwane | Obsługa błędów |
|---|---|---|---|
| Film | `/watch/<id>`, `type: movie`, gra | `kind: film`, `videoId` z adresu, `seriesId`, `season`, `episode`, `lastInSeason` to `null` | Brak |
| Odcinek | `type: show`, `currentEpisode` w `seasons` | `kind: episode`, `title` serialu, `seriesId` z `video.id`, `videoId` z `currentEpisode`, `season`, `episode` z `seq`, `lastInSeason: false` | Brak |
| Ostatni odcinek sezonu | Największe `seq` w sezonie | `lastInSeason: true` | Brak |
| Odcinka nie ma w `seasons` | `seasons` puste, brak wpisu albo `seq` nie jest liczbą ≥ 1 | `season`, `episode`, `lastInSeason` to `null`, reszta jak przy odcinku | Brak |
| Brak tytułu | `title` pusty lub nie string | `title: null`, fakt idzie | Brak |
| Brak metadanych | Brak `window.netflix`, wpisu, wyjątek w getterze | Brak faktu; po pojawieniu się metadanych fakt z bieżącym stanem | Brak |
| Inny typ | `type` inny niż `movie` i `show`, np. zwiastun | Brak faktu | Brak |
| Podgląd poza `/watch` | `<video>` na `/browse` i w modalu | Brak faktu, także z metadanymi | Brak |
| Ładowanie | `/watch`, brak `<video>` albo `paused` przy `readyState < 2` przed pierwszym faktem | Brak faktu | Brak |
| Nieznane `duration` | `NaN`, `Infinity`, 0 | `duration: 0`, fakt idzie | Brak |
| Zmiany stanu | `playing`, `paused`, `playing`, `ended` | Po jednym fakcie na zmianę, bez duplikatów | Brak |
| Rytm 30 s | 95 s w `playing` | Pierwszy fakt i po jednym przy 30, 60, 90 s; pozycja aktualna | Brak |
| Bez rytmu na pauzie | 95 s w `paused` | Tylko jeden fakt | Brak |
| Błąd | `video.error` albo ekran błędu Netflixa na `/watch` | Jeden fakt `state: error`, a bez `<video>` z ostatnią pozycją | Brak |
| Następny odcinek | Inny `videoId` w tym samym dokumencie | `paused` poprzedniego, potem `playing` nowego | Brak |
| Wyjście w `playing` | `pagehide` albo zmiana adresu na `/browse` | Jeden `paused` z ostatnią pozycją; bez drugiego po `paused` albo `ended` | Brak |
| Bfcache | `pageshow` z `persisted` po `pagehide` | Nowy fakt przy bieżącym stanie | Brak |
| Driver bez `playbackInfo`, usługa bez drivera | Inna usługa | Brak timera i faktu | Brak |
| Host: dobry fakt | Film, odcinek, `duration` 0 | `pagePlayback`, `PagePlaybackReported`, bez `PageAnswered` | Brak |
| Host: zły kształt | Każda pozycja z listy w Always | `pageMessageRejected {reason}`, bez Eventu, bez treści w logu | Bez wyjątku |
| Orchestrator | Fakt w każdym stanie aplikacji, także nieznane `appId` | `OrchestratorResult.None`, stan bez zmian; pętla loguje `pagePlaybackHandled` | Brak |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Contracts/PageMessages.cs` -- `PageProtocol.Parse:61`, wzór `ReadTrustedKey:178`, `PageMessageResult:288`. Nowe: `PlaybackType`, `PagePlaybackState`, `PagePlaybackKind`, `PagePlayback`, `ReadPlayback` z walidacją wartości po `Deserialize`. Dokumentacja `Parse` wymienia typy i powody.
- `src/MediaStation.Core/Contracts/ContractJson.cs:121` -- dopisać `typeof(PagePlayback)` do `ExportSchemas` i do opisu. `ReadOptions` już daje brak pola i `null` jako wyjątek, a `int?` nie przyjmie ułamka. Czy `1e999` rzuca, czy daje `Infinity`, trzeba sprawdzić testem; `double.IsFinite` i tak w `ReadPlayback`.
- `src/MediaStation.Core/Contracts/Messages.cs:103`, `MessageTypes.cs:46` -- `PagePlaybackReported(string AppId, PagePlayback Playback) : Event`, wpis za `PageBackAnswered`.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs:99-122` -- gałąź za `screen`: `OnPlayback`, log `pagePlayback` z `state` i `kind` w postaci protokołu (`JsonNamingPolicy.CamelCase`, jak `pageScreen:105`), `_post`. Bez `session.PageAnswered()`: fakt może przyjść ze starego dokumentu. Opis klasy w `BrowserHost.cs:64-75`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs:146` -- jawna gałąź `PagePlaybackReported => OrchestratorResult.None`, z komentarzem, kto ją rozszerzy.
- `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs:202` -- log `pagePlaybackHandled {appId, state}` wzorem `pageVersionRejectedHandled`, bez tytułu.
- `web/page/runtime/playback.ts` -- nowy, `watchPlayback(win, driver, send)`. Wzór: `screen.ts`. Stałe `PLAYBACK_CHECK_MS = 1000`, `PLAYBACK_HEARTBEAT_MS = 30_000`.
- `web/page/runtime/driver.ts:23` -- opcjonalne `playbackInfo?(context: ScreenContext)`, opcjonalne jak `onTick`, bo fałszywe drivery testów go nie mają. Nowy typ `PlaybackInfo`: pola metadanych z `PagePlayback` (`Pick` na typie generowanym) i `failed: boolean`.
- `web/page/runtime/runtime.ts:127-128` -- start `watchPlayback` po `hello` i `watchScreens`, tylko gdy `driver?.playbackInfo`; `send` przez `bridge.send('playback', ...)`.
- `web/page/drivers/netflix/driver.ts` -- `playbackInfo`; `pathOf:75`, `WATCH_PATH:45`, `ERROR:40`. Nagłówek pliku.
- `web/page/drivers/netflix/watch-keys.test.ts:1-110` -- wzór całego runtime na fixture'ach. `fixtures/watch.html` ma `<video>`, a nowego fixture'a nie trzeba, bo metadane to obiekt na `window`, nie DOM.
- `web/page/runtime/bundle.dom.test.ts:339` -- `/watch/1` bez metadanych: fakt nie powstaje, liczby komunikatów bez zmian.
- `tests/MediaStation.Core.Tests/BrowserHostTests.PageMessages.cs:66,:321`, `BrowserHostTests.DocumentReload.cs:388` -- używają `playback` jako nieznanego `type`: przejść na inną nazwę, np. `bogus`; `:388` sprawdzić, co pilnuje.
- `tests/MediaStation.Core.Tests/CoreMessageContractTests.cs:590,:870` -- lista nazw i wiersze schematów. `:645` wzór round-trip. `BrowserHostTests.TrustedKeys.cs:35,:75` wzór `h.Transport.PushBinding` i `h.Posted`. `OrchestratorBackTests.cs` wzór Handle, `OrchestratorLoopTests.cs` wzór logu pętli.
- `tools/check-netflix-screens.ps1` -- wzór nowej kontroli: publikacja, kafelek tymczasowy, kopia profilu, `finally`, `foreground.lock`, kody 0/1/2. Porty zajęte: 9238 (`dpad`), 9239 (`screens`), sprawdzić `grep cdpPort tools`.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md:158,:221-225`, `.memlog.md` -- kontrakt drivera i sekcja `playback`.

**Pomiary z 2026-11-01, UM760, Edge 156, sondy jednorazowe poza repo, kafelek 1, tylko karty `progress-card`:**
- Model: `window.netflix.appContext.state.playerApp.getState().videoPlayer.videoMetadata[<id z adresu>]._metadataObject.video`, działa w głównym świecie, czyli tam, gdzie bundle. Klucz to id z adresu.
- Film: `type: 'movie'`, `title`, `id` równe id z adresu, bez `seasons`.
- Serial: `type: 'show'`, `title` serialu (różny od tytułu odcinka), `id` serialu różne od id z adresu, `currentEpisode` równe id z adresu, `seasons[]` z `seq` i `episodes[]`, a odcinek ma `id` i `seq`. Pięć sezonów miało komplet list odcinków.
- `video.currentTime` i `video.duration` zgadzają się z API odtwarzacza do 2 s, więc runtime nie potrzebuje Netflixa do pozycji.
- `[data-uia="video-title"]` jest tylko przy widocznych kontrolkach: po 4 s gry i przy pauzie bez ruchu myszy go nie ma.
- Nasłuch `document` w fazie capture nie widzi `play` ani `playing` przy starcie: przed pauzą z sondy nagranie było puste, a sonda sprawdziła później `pause`, `play`, `playing` przy metadanych już gotowych. Wniosek, nie pomiar: `<video>` jest wtedy poza dokumentem. Stąd timer obok zdarzeń.
- `history.back()` z `/watch` otwartego przez adres daje nowy dokument `/browse`. Wyjście bez nowego dokumentu niezmierzone, bo modalowy `play-button` wystartował kiedyś odcinek od 0 (7.13), dlatego reguła końcowego faktu obejmuje oba przypadki.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Contracts/PageMessages.cs`, `ContractJson.cs`, `Messages.cs`, `MessageTypes.cs` -- rekordy, enumy, `Parse`, walidacja, Event, eksport schematu -- AD-16, kształt AD-7.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs`, `BrowserHost.cs` -- log i `_post` -- Fakt dociera do Orchestratora.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.cs`, `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs` -- jawna gałąź bez skutków, log pętli -- Dowód przejścia, a kolejne epiki mają miejsce na rozszerzenie.
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests.Playback.cs`, `OrchestratorPlaybackTests.cs`, `CoreMessageContractTests.cs`, `OrchestratorLoopTests.cs`, istniejące testy z Code Map -- wiersze hosta i Orchestratora z macierzy -- `verify` ticketu.
- [x] `web/page/runtime/driver.ts`, `playback.ts`, `runtime.ts` -- `watchPlayback` -- Rytm i stany.
- [x] `web/page/drivers/netflix/driver.ts` -- `playbackInfo` -- Metadane.
- [x] `web/page/runtime/playback.test.ts`, `web/page/drivers/netflix/playback.test.ts` -- wiersze strony z macierzy; driver przez cały runtime na `fixtures/watch.html` z metadanymi na `window`, z `toStrictEqual` na całym payloadzie -- `verify` ticketu.
- [x] `tools/check-netflix-playback.ps1` -- kontrola z Design Notes -- Żywy dowód.
- [x] `architecture-mediastation/architecture-mediastation.md`, `.memlog.md` -- AD-6 `playbackInfo` i źródło metadanych; AD-7 sekcja `playback` [story 7.15, wpis 15] z pomiarami, końcowym faktem, `duration: 0` i `pagePlayback` -- Spine zgodny z kodem.
- [x] Mutacje z Verification, oblane testy w Implementation Notes -- Dowód, że testy coś pilnują.

**Acceptance Criteria:**
- Given opublikowana aplikacja na karcie `progress-card` serialu, when odcinek gra, then log ma `pagePlayback` z `kind: episode`, `title` równym tytułowi serialu z modelu, `seriesId` różnym od `videoId`, `videoId` równym id z adresu, `season` i `episode` ≥ 1, `lastInSeason` typu bool, `duration` > 0, a `pagePlaybackHandled` ma tyle samo wpisów.
- Given karta filmu, when film gra, then log ma `pagePlayback` z `kind: film`, niepustym `title`, `videoId` z adresu, czterema polami `null` i `duration` > 0. Bez karty filmu ta część to „nie dotyczy” z powodem i kod 2.
- Given odcinek gra przez ponad 30 s, when sonda pauzuje i wznawia, then odstęp faktów `playing` w grze to 25-35 s, a pauza i wznowienie dają po jednym fakcie.
- Given przebieg kontroli, when się kończy, then `pageMessageRejected` jest 0, stan aplikacji nie zmienia się przez fakty, a `measurements.jsonl` nie ma tytułu ani id.
- Given `tools/check-netflix-screens.ps1`, `tools/check-browserhost-action.ps1`, `tools/check-browserhost-e2e.ps1`, when biegną po tej zmianie, then kod 0.
- Given `tools/check-netflix-dpad.ps1` bez przełączników, when biegnie po tej zmianie, then lista problemów to najwyżej znane 5 problemów kroku 5 z 7.14, bez nowych.
- Given `git diff <baseline_revision> --stat`, when czytelnik go przegląda, then pliki ticketów poza tym planem i `deferred-work.md` są bez zmian.

## Implementation Notes

Trasa: kontrakt, host, Orchestrator, runtime, driver, kontrola i testy to znacznie ponad 100 linii, więc `full`.

Sondy z planowania, ran on UM760, Edge, kafelek 1, po 2026-11-01 ok. 02:30 UTC: każdy z 8 różnych tytułów z `progress-card` otwierany do 3 razy na kilka sekund i pauzowany przez `video.pause()`, na kopii profilu, ale na prawdziwym koncie. Jeden film i jeden serial otwierano dodatkowo; film przesunął się z 602,8 s na ok. 605 s. Odtwarzanie mogło zmienić kolejność rzędu kontynuacji.

**Implementacja, ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), 2026-11-01.**

Rozstrzygnięcia w granicach planu:
- `pagePlaybackHandled {appId, state}`: `state` to stan odtwarzacza w postaci protokołu. Wzorem `pageVersionRejectedHandled` byłby stanem aplikacji, ale fakt go nie zmienia, więc zawsze dałby `null`.
- Port kontroli to 9236, a nie 9240: `apps.json` przyjmuje tylko 9220-9239. Pierwszy start z 9240 skończył się `configError` przed otwarciem Netflixa (dowody `20261101-030805`), więc nie jest pełnym przebiegiem.
- Kontrola przechodzi przez `/browse` między tytułami, żeby `history.back()` z kroku c nie otworzył poprzedniego tytułu. Pomija odcinek bliżej niż `-PlaySeconds` + 60 s od końca, bo koniec odcinka sam startuje następny na prawdziwym koncie.
- `1e999` jest odrzucane przy `position` i `duration` testem `Playback_with_a_bad_value_is_rejected_as_payload`. Test nie rozstrzyga, czy odczyt rzuca, czy daje `Infinity`, bo obie drogi kończą się powodem `payload`.
- `bundle.test.ts`: fałszywy `document` dostał `addEventListener`, bo obserwator odtwarzania nasłuchuje go przy starcie. Prawdziwy `document` zawsze go ma.
- `BrowserHostTests.DocumentReload.cs:388` pilnuje, że zła koperta nie kończy czekania po reloadzie. Po zmianie na `bogus` pilnuje tego samego, a fakt `playback` ma własny test `Fact_during_the_wait_after_a_reload_does_not_end_it`.

Automaty: `dotnet build MediaStation.slnx -c Release` 0 błędów; `dotnet test MediaStation.slnx -c Release --no-build` 2107 przechodzi, 0 pominiętych; `npm ci`, `contracts:generate`, `npm test` (1183), `typecheck`, `build:page` kod 0; `dotnet publish` kod 0.

Żywe kontrole, Edge 156, kafelek tymczasowy na kopii profilu, `foreground.lock` nie istniał, `MediaStation-PauseMeasure` w stanie `Ready`:

| Kontrola | Kod | Dowody | Wynik |
|---|---|---|---|
| `check-netflix-playback.ps1`, pełny przebieg 1 z najwyżej 3 | 0 | `netflix-playback-evidence-20261101-030857` | Film i odcinek zgodne z modelem i adresem; odstęp `playing` 30,01 s; po jednym fakcie na pauzę i wznowienie; 8 `pagePlayback` = 8 `pagePlaybackHandled`; 0 odrzuceń; 0 `appStateChanged` od faktów; pozycja odcinka wróciła na 0 s od startu; skan dowodów czysty |
| `check-netflix-screens.ps1` | 0 | `netflix-screens-evidence-20261101-031520` | Sekwencja bez zmian |
| `check-browserhost-action.ps1` | 0 | `browserhost-action-evidence-20261101-031702` | PASS |
| `check-browserhost-e2e.ps1` | 0 | `browserhost-e2e-20261101-031725` | 11 pass, 0 fail, 0 skipped |
| `check-netflix-dpad.ps1` | 0 | `netflix-dpad-evidence-20261101-032034` | `summary.problems` puste: znanych 5 problemów kroku 5 z `20261101-022411` tym razem nie ma, nowych też nie. Stan konta decyduje o tym kroku (7.14), a ten wpis nie zmieniał karuzeli |

Końcowy fakt, pomiar kroku c i przebiegu `screens`, po jednej próbce: nowy dokument (`history.back()` z `/watch` otwartego przez adres, `location.assign` na `/browse`) nie dał `paused`. Wyjście w jednym dokumencie (`history.back()` z `/watch` otwartego przez `play-button`) dało `paused` 347 ms po `screen modal`. Zapisane w AD-7: `RatingPolicy` nie może liczyć na końcowy fakt. `lastInSeason: true` na żywo nie wystąpiło; pilnuje tego `npm test`.

Stan konta po kontrolach: tile 1 dostał kilka sekund odtwarzania filmu z końca rzędu kontynuacji, a odcinek wrócił na pozycję startową. `check-netflix-screens.ps1` i `check-netflix-dpad.ps1` działają na koncie jak dotąd.

Mutacje, każda oblała test, kod przywrócony:

| Mutacja | Oblany test (przykład) |
|---|---|
| `NaN` bez zamiany na 0 | `duration NaN wychodzi jako 0` |
| Rytm także w `paused` | `95 s w paused: tylko jeden fakt` |
| Brak końcowego faktu | `pagehide w playing: jeden paused z ostatnią pozycją` |
| Podgląd poza `/watch` daje fakt | `/title z id: także z metadanymi` |
| `title` odcinka zamiast serialu | `title serialu, seriesId z video.id...` |
| `seriesId` przy filmie | `kind: film, videoId z adresu i cztery pola null` |
| `lastInSeason` zawsze `false` | `największe seq w sezonie: lastInSeason: true` |
| Wyjątek drivera wychodzi z `check` | `wyjątek drivera liczy się jak brak metadanych i nie zatrzymuje timera` |
| Host bez kontroli `season >= 1` | `Playback_with_a_bad_value_is_rejected_as_payload` |
| Host odrzuca `duration` 0 | `Fact_with_a_zero_duration_reaches_the_orchestrator` |
| Host woła `PageAnswered` | `Fact_during_the_wait_after_a_reload_does_not_end_it` |
| Orchestrator zmienia stan | `Fact_gives_none_in_every_state_of_the_app`, `Fact_changes_no_state` |

Nie dotyczy tego wpisu: fizyczny pilot i TV (odbiór epiki).

## Plan Change Log

## Review Triage Log

### 2026-11-01 — Review pass
- verdicts: 38 findings — high 0, medium 0, low 32, false 2, maybe-false 4
- findings:
  - `[maybe-false]` `[defer]` Blind: pierwszy fakt nowego odcinka ze starą pozycją i długością (`playback.ts`, `check`) — kod na to pozwala, a kolejność podmiany nie jest zmierzona. Rozstrzygnie pierwszy fakt po przejściu na następny odcinek. Wpis w `deferred`, jeśli prawda: medium.
  - `[low]` `[reject]` Blind: `seen` nadpisane zerami przy zresetowanym `<video>` — fakt z długością 0 odpada na bramce `RatingPolicy`, a pozycja 0 nie przekracza progu 0,9, więc liczą się wcześniejsze fakty. Poprawka to dodatkowy warunek na stan bez pomiaru.
  - `[maybe-false]` `[reject]` Blind: `failed` liczone po sprawdzeniu modelu, więc błąd bez modelu nie daje faktu, a usunięty model daje `paused` — brak faktu bez `kind` to reguła Never. Czy błąd usuwa model, rozstrzygnąłby pomiar na ekranie błędu w trakcie gry; nawet wtedy tylko `low`, bo host i tak dostaje `screen error`.
  - `[low]` `[patch]` Blind: `failed` rozjechane z `recognizeScreen` dla `limit` z tekstu `body` — `failed` czyta teraz `recognizeScreen`, a nowy test daje jeden `error` z ostatnią pozycją.
  - `[low]` `[reject]` Blind: `--smoke` z wpisu `deferred` jeszcze nie istnieje (`ExitCode.cs:21`) — prawda, dostarcza go wpis tej epiki. Poprawka to edycja tego planu, a sygnał w produkcie to nowa funkcja poza ticketem.
  - `[low]` `[patch]` Blind: `check-netflix-playback.ps1`, `$start` czytane po czekaniu do 37 s — `$start` to pozycja pierwszego faktu, a odcinek z nieznaną długością w pierwszym fakcie idzie ścieżką pominięcia, bez gry i bez powrotu, bo pozycja mogłaby być 0.
  - `[low]` `[reject]` Blind: `Measure-FinalFact` gra po powrocie na pozycję startową — prawda, kilka sekund i bez ponownego powrotu, bo dokument znika. Skutek jest w Auto Run Result.
  - `[low]` `[reject]` Blind: żywe dowody nie obejmują `ended`, `error`, zmiany `videoId` i bfcache — prawda, a `verify` ticketu ich nie wymaga. Poprawką jest edycja tego planu, więc lista idzie do Auto Run Result i odbioru.
  - `[low]` `[reject]` Blind: pozycja może być starsza o 30 s, a seek na pauzie nie daje faktu — rytm 30 s wynika z AD-7, a wyjście w jednym dokumencie ma końcowy fakt. Granicę ustali `RatingPolicy` w epic-do-oceny.
  - `[low]` `[reject]` Blind: brak reguł między polami w `IsValidPlayback` — driver tak nie wysyła, a odcinek bez `seriesId` i `title` wymagałby modelu bez obu. Poprawka to nowe reguły dla stanu, którego nie pokazano.
  - `[low]` `[patch]` Blind: komentarz `playback.ts:3` podaje wniosek jako pomiar — nagłówek rozdziela teraz zmierzony brak zdarzeń od wniosku.
  - `[low]` `[reject]` Blind: cofnięty zegar zatrzymuje rytm — mała korekta opóźnia jeden fakt, a duży skok wstecz jest rzadki. Poprawka to dodatkowy warunek.
  - `[maybe-false]` `[defer]` Edge: `playback.ts:60-63`, stara pozycja albo `ended` pod nowym `videoId` — ten sam wpis `deferred` co pierwszy wiersz Blind.
  - `[low]` `[reject]` Edge: `playback.ts:56-59`, chwilowy brak modelu daje `paused` i nowy `playing` — zasięg to zmiana adresu, a skutek to para faktów bez szkody dla pozycji. Poprawka to licznik chybień.
  - `[maybe-false]` `[reject]` Edge: `driver.ts:498-501`, ekran błędu bez modelu — ten sam powód co wiersz Blind.
  - `[low]` `[reject]` Edge: `driver.ts:302-310`, `null` w `seasons` lub `episodes` — wyjątek łapie `try`, więc tylko brak faktu, a pomiar takiego modelu nie pokazał. Poprawka to filtr na niepokazany stan.
  - `[low]` `[reject]` Edge: `driver.ts:289-291`, id `0`, ujemne albo `NaN` — pomiar widział tylko dodatnie liczby. Poprawka to dodatkowy warunek na niepokazany stan.
  - `[low]` `[reject]` Edge: `driver.ts:506`, adres z id serialu i model bez `currentEpisode` — pomiar zawsze widział `currentEpisode`, a skutek to chwilowy zły `videoId`.
  - `[low]` `[reject]` Edge: `playback.ts:71-72`, cofnięty zegar — ten sam powód co wiersz Blind.
  - `[low]` `[patch]` Edge: `check-netflix-playback.ps1:471-481,717`, `$start` — ta sama poprawka co wiersz Blind.
  - `[low]` `[reject]` Edge: `check-netflix-playback.ps1:741-743,583-588`, gra po powrocie — ten sam powód co wiersz Blind.
  - `[low]` `[reject]` Edge: `check-netflix-playback.ps1:562,741`, powrót na innym odcinku — wymaga startu następnego odcinka mimo `$tooLate`, a `Test-Playing` zgłasza wtedy `Problem` o koncie. Poprawka to nowa gałąź bez możliwości żywego testu.
  - `[low]` `[reject]` Edge: `check-netflix-playback.ps1:43,531-544`, fałszywy FAIL przy `-PlaySeconds` 31 — domyślne 35 przeszło dwa razy z odstępem 30,01 s, a skutek to tylko powtórzenie kontroli.
  - `[low]` `[reject]` Edge: `check-netflix-playback.ps1:399-404`, skan pomija tytuł krótszy niż 3 znaki — krótka wartość pasowałaby wszędzie, a dowody mają tylko rodzaje, stany i liczby.
  - `[low]` `[patch]` Gap: test ścieżki zdarzenia nie dochodzi do `safely` — test czyta teraz rzucający `currentTime`, a nowy test obejmuje `pagehide`; usunięcie `safely` oblewa każdy z nich.
  - `[low]` `[patch]` Gap: `lastInSeason` tylko na liście uporządkowanej z dobrym `seq` — dodane przypadki: lista pomieszana i sąsiad ze złym `seq`.
  - `[low]` `[patch]` Gap: `idOrNull` tylko z liczbami — dodane: brak `id` i identyfikatory jako tekst, z `toStrictEqual` na całym payloadzie.
  - `[low]` `[reject]` Intent: `duration` 0 sprawdzone odcinkami, bez całej ścieżki — każdy odcinek ma test, a całą ścieżkę pokazuje równa liczba `pagePlayback` i `pagePlaybackHandled` na żywo. Na żywo 0 nie wystąpiło.
  - `[low]` `[reject]` Intent: styk strona-host tylko na żywo — wspólne typy generowane wiążą kształt, a żywe przebiegi dały 0 odrzuceń.
  - `[low]` `[reject]` Intent: kontrola porównuje tytuł z tym samym modelem — jedna próbka planowania porównała go z niezależnym `h4` w DOM i się zgadzała. Poprawkę dałby tylko niepewny odczyt DOM.
  - `[low]` `[reject]` Intent: rytm i stany na żywo sterowane sondą, nie pilotem — pilot należy do odbioru epiki.
  - `[low]` `[reject]` Intent: końcowy `paused` na żywo tylko w jednym dokumencie — pomiar jest zapisany w AD-7, które mówi, że `RatingPolicy` nie może na nim polegać.
  - `[low]` `[reject]` Intent: brak modelu to brak faktu mimo „każdej zmiany `state`” — wynika z reguły Never, a ryzyko jest już we wpisie `deferred`.
  - `[low]` `[reject]` Intent: host odrzuca `null` i nieskończone `duration`, a notatka epic-do-oceny mówi o niepoprawnym — strona zawsze wysyła liczbę skończoną, a takiej wartości nie da się zapisać w kontrakcie; AD-7 to opisuje.
  - `[low]` `[reject]` Intent: `lastInSeason` to ostatni znany odcinek — `verify` ticketu wymaga tu `npm test`, a sezon w trakcie emisji jest już we wpisie `deferred`.
  - `[low]` `[patch]` Intent: rozszerzenie opisane tylko przez epic-do-oceny, bez kafelka — `Orchestrator.cs`, `Messages.cs` i AD-7 wymieniają teraz też wpis 21 (R14).
  - `[false]` `[reject]` Intent: żywe dowody leżą poza diffem — plan podaje katalogi dowodów, a repo jest publiczne i nie może mieć tytułów. To nie jest wada kodu.
  - `[false]` `[reject]` Intent: spine zmieniony w tym samym diffie — plan tego wymaga, a niezmienione zapisy AD-7 i AD-12 oraz notatka epic-do-oceny dalej zgadzają się z kodem. Zła wartość nie powstaje.

## Design Notes

**`watchPlayback`, zarys bez przesądzania nazw:**
```ts
const check = () => {
  const info = readInfo();                        // try/catch, `null` przy wyjątku
  if (info === null) return finish();
  if (last !== null && last.videoId !== info.videoId) finish();
  const video = win.document.querySelector('video');
  if (video !== null) seen = { position: finite(video.currentTime), duration: positive(video.duration) };
  const state = info.failed || video?.error ? 'error' : video === null ? null : video.ended ? 'ended' : video.paused ? 'paused' : 'playing';
  if (state === null) return;                     // między dokumentem a `<video>`: bez faktu
  if (last === null && state === 'paused' && video.readyState < 2) return;  // ładowanie
  if (last === null || last.state !== state || (state === 'playing' && now() - sentAt >= HEARTBEAT)) send({ ...info bez failed, state, ...seen });
};
const finish = () => { if (last?.state === 'playing') emit({ ...last, state: 'paused', ...seen }); last = null; };
```
`seen` żyje między sprawdzeniami, więc końcowy fakt ma pozycję sprzed zniknięcia `<video>`. `last` to też `null` po `pagehide`, więc bfcache nie potrzebuje osobnej ścieżki. Czas przez `Date.now()`, bo timer ukrytego okna bywa dławiony do 1 min (AD-7, pomiar), a wtedy rytm i tak zwalnia. Zdarzenia: `win.document.addEventListener(type, check, true)` w fazie capture, bo zdarzenia mediów nie bąbelkują, a `document` istnieje przed `documentElement`. `win` to obiekt z `ScreenWindow`; `pagehide` przez `addEventListener` okna. Wyjątek w `check` z timera i ze zdarzenia nie wychodzi na zewnątrz.

**Driver.** Odczyt w `try/catch`, typy lokalne, bo to nieudokumentowane API. `const id = /^\/watch\/(\d+)/.exec(pathOf(location))?.[1]`, bez tego `null`. `film`: `videoId` = `id`. `episode`: `videoId` = `String(video.currentEpisode ?? id)`: gdy adres niesie id serialu, co robi `/watch/<jbv>` przed podmianą adresu, fakt nadal ma id odcinka. Sezon i odcinek szukane po `String(episode.id) === videoId`. `lastInSeason` = `seq` odcinka ≥ każdego `seq` tego sezonu. `failed` = `document.querySelector(ERROR) !== null`. Bez `WATCH_VIEW`: decyduje adres i `<video>`.

Znane ograniczenie do `deferred`: sezon w trakcie emisji da `lastInSeason: true` przy ostatnim dostępnym odcinku, bo model nie mówi o niewyemitowanych. AD-12 zakłada `null` tylko bez wiedzy, więc może powstać przedwczesna karta. Drugie: zmiana lub usunięcie tego API odcina wszystkie fakty po cichu, bo bez `kind` nic nie idzie; zobaczy to kontrola i `--smoke`.

**Kontrola `tools/check-netflix-playback.ps1`.** Nagłówek jak w `check-netflix-screens.ps1`, kafelek `netflix-playback-check`, własny port. Sonda klika kafelek `-Tile` (domyślnie 1), bo tam jest film z pomiaru. Zapisuje w zmiennej `t0` z modelu albo `video.currentTime` po starcie.
- a. Różne `jbv` z `progress-card` od końca listy, `/watch/<jbv>` przez `location.assign`, do znalezienia odcinka i filmu. Po każdym: do 30 s czekanie na `pagePlayback` z `state: playing` po tym przejściu, a porównania tytułu z modelem i id z adresem dzieją się w zmiennych. Tytuł już znanego rodzaju: `video.pause()` i następny.
- b. Na odcinku: `-PlaySeconds` (domyślnie 35) gry, dwa fakty `playing` w odstępie 25-35 s. `video.pause()`: jeden `paused` do 3 s. `video.play()`: jeden `playing`. Powrót przez `netflix...seek` na `t0` i `video.pause()`; odczyt i wpis `|t - t0| <= 5` jako FAIL z tekstem, że konto wymaga sprawdzenia.
- c. Końcowy fakt: `video.play()`, `history.back()`, do 5 s wpis `paused`. Wynik idzie do `measurements.jsonl` jako pomiar. Brak nie jest FAIL, bo `pagehide` przy nowym dokumencie może nie zdążyć przez binding: AD-7 dostaje zmierzony wynik.
- d. Film tak samo jak a, z czterema `null`.
- e. `pagePlaybackHandled` = `pagePlayback` w logu, `pageMessageRejected` 0, `foreground` bez zmian przez fakty, Home, skan `measurements.jsonl` pod kątem odczytanych tytułów i id.
Najwyżej 3 pełne przebiegi na tę implementację, a każdy policzony w Implementation Notes. Sonda czeka na `foreground.lock`. Bez karty serialu kod 2.

## Verification

Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), zidentyfikowane 2026-11-01 poleceniem z AGENTS.md. `MediaStation-PauseMeasure` jest w stanie `Ready`, a `foreground.lock` nie istniał przy sondach; przed żywymi kontrolami sprawdzić go znowu.

**Commands:**
- `dotnet build MediaStation.slnx -c Release` -- 0 błędów. Eksport schematów: `dotnet test` z filtrem `Category=SchemaExport`, potem `contracts:generate`.
- `npm ci`, `npm run contracts:generate`, `npm test`, `npm run typecheck`, `npm run build:page` w `web/` -- kod 0.
- `dotnet test MediaStation.slnx -c Release --no-build` -- wszystko przechodzi, 0 pominiętych.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` -- kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-playback.ps1` -- kod 0, albo 2 z powodem.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-screens.ps1`, `tools/check-browserhost-action.ps1`, `tools/check-browserhost-e2e.ps1` -- kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` -- kod 1 z tymi samymi 5 problemami kroku 5 co `20261101-022411`, bez nowych. Porównać `summary.problems`, nie kod wyjścia.

**Mutacje (każda ma oblać właściwy test, kod przywrócony):** `NaN` bez zamiany na 0; rytm także w `paused`; brak końcowego faktu; podgląd poza `/watch` daje fakt; `title` odcinka zamiast serialu; `seriesId` przy filmie; `lastInSeason` zawsze `false`; wyjątek drivera wychodzi z `check`; host bez kontroli `season >= 1`; host odrzuca `duration` 0; host woła `PageAnswered`; Orchestrator zmienia stan.

**Manual checks (if no CLI):**
- Fizyczny pilot i TV: odbiór epiki. `lastInSeason: true` na żywo tylko, gdy karta to ostatni odcinek sezonu; inaczej pilnuje tego `npm test`.

**Weryfikacja koordynatora, po poprawkach z przeglądu (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-01, świeża publikacja).** `foreground.lock` nie istniał przed żadną żywą kontrolą, a `MediaStation-PauseMeasure` było w stanie `Ready`.

| Polecenie | Wynik |
|---|---|
| `dotnet build MediaStation.slnx -c Release` | kod 0, 0 błędów |
| `dotnet test MediaStation.slnx -c Release --no-build` | kod 0; 2107 przechodzi, 0 pominiętych |
| `npm run contracts:generate`, `npm test`, `npm run typecheck`, `npm run build:page` | kody 0; 31 plików, 1190 testów |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0 |
| `tools/check-netflix-playback.ps1`, pełny przebieg 2 z najwyżej 3 | kod 0, PASS; `netflix-playback-evidence-20261101-034352`: 9 `pagePlayback` = 9 `pagePlaybackHandled`, 0 odrzuceń, odstęp 30,01 s, powrót -0,25 s, końcowy `paused` przy nowym dokumencie nie przyszedł |
| `tools/check-netflix-screens.ps1` | kod 0, PASS; `netflix-screens-evidence-20261101-034612` |
| `tools/check-browserhost-action.ps1` | kod 0, PASS; `browserhost-action-evidence-20261101-034730` |
| `tools/check-browserhost-e2e.ps1` | kod 0, 5 faz, 11 pass, 0 fail, 0 skipped; `browserhost-e2e-20261101-034749` |
| `tools/check-netflix-dpad.ps1` | kod 0, `summary.problems` puste; `netflix-dpad-evidence-20261101-035101`. Plan oczekiwał kodu 1 z 5 znanymi problemami kroku 5, więc wynik jest lepszy niż oczekiwany |

Audyt macierzy: każdy wiersz ma test w `web/page/runtime/playback.test.ts`, `web/page/drivers/netflix/playback.test.ts`, `BrowserHostTests.Playback.cs`, `OrchestratorPlaybackTests.cs` albo `OrchestratorLoopTests.cs`, a wszystkie biegły i przeszły. W diffie nie ma żadnego z odczytanych w sondach identyfikatorów tytułów.

## Auto Run Result

Status: built. Maszyna: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`). Ticket nie jest oznaczony jako `done`: robi to orkiestrator.

**Podsumowanie.** Strona wysyła fakt `playback` przy zmianie `state` i co ok. 30 s w `playing`, z 10 polami AD-7. Przy odcinku `title` to tytuł serialu, a `seriesId` pochodzi z modelu odtwarzacza. Host odrzuca zły kształt, a dobry fakt loguje i przekazuje do Orchestratora, także z `duration` równym 0. Orchestrator na razie niczego z nim nie robi: tytuł na kafelku dopisze wpis 21, a `RatingPolicy` epic-do-oceny.

**Pliki.**
- `src/MediaStation.Core/Contracts/PageMessages.cs`, `ContractJson.cs`, `Messages.cs`, `MessageTypes.cs` -- rekord, enumy, walidacja, Event i schemat.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs`, `BrowserHost.cs` -- wpis `pagePlayback` i Event.
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs`, `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs` -- gałąź bez skutków i wpis `pagePlaybackHandled`.
- `web/page/runtime/playback.ts`, `driver.ts`, `runtime.ts` -- obserwator `<video>`, rytm, końcowy fakt i kontrakt `playbackInfo`.
- `web/page/drivers/netflix/driver.ts` -- metadane z modelu odtwarzacza.
- `web/page/runtime/playback.test.ts`, `web/page/drivers/netflix/playback.test.ts`, `web/page/runtime/bundle.test.ts`, `bundle.dom.test.ts` -- testy strony.
- `tests/MediaStation.Core.Tests/BrowserHostTests.Playback.cs`, `OrchestratorPlaybackTests.cs`, `CoreMessageContractTests.cs`, `OrchestratorLoopTests.cs`, `BrowserHostTests.PageMessages.cs`, `BrowserHostTests.DocumentReload.cs` -- testy hosta, kontraktu i Orchestratora.
- `tools/check-netflix-playback.ps1` -- żywa kontrola.
- `architecture-mediastation/architecture-mediastation.md`, `.memlog.md` -- AD-6, AD-7 i pomiary.

**Wyniki przeglądu.** 38 zgłoszeń: 0 high, 0 medium, 32 low, 2 false, 4 maybe-false. Bez `intent_gap` i `bad_plan`.
- Poprawione: 8 wierszy `low`, czyli 7 wpisów: `failed` z `recognizeScreen`, komentarz o pomiarze, `$start` kontroli (2 wiersze), trzy luki testów i opis rozszerzenia o wpis 21.
- Odroczone: 2 wiersze `maybe-false`, czyli jeden wpis o pozycji pierwszego faktu następnego odcinka (jeśli prawda: medium). Razem z trzema wpisami z implementacji są w `deferred`.
- Odrzucone: 28 wierszy, każdy z powodem w Review Triage Log: 24 `low`, 2 `maybe-false`, 2 `false`.

**Follow-up review: nie.** Pierwszy przebieg, poprawiony 0 high i 0 medium, a próg to high albo dwa medium.

**Weryfikacja.** Tabela koordynatora w Verification, wszystkie polecenia po poprawkach z kodem 0. Na żywo log ma fakty filmu i odcinka zgodne z modelem i adresem. Mutacje z planu biegły przed poprawkami z przeglądu; po nich obie zmiany `safely` oblały test, a nowy test `failed` oblewa powrót do selektora `ERROR`.

**Ryzyka, które zostają.**
- Stan konta. Kontrole i sondy działały na prawdziwym koncie, na kafelku 1. Film z końca rzędu kontynuacji dostał po kilka sekund gry w każdej sondzie i kontroli, bez powrotu; sumy nie mierzono. Odcinek wracał na pozycję startową (ostatnio -0,25 s), a potem grał jeszcze kilka sekund w kroku końcowego faktu, już bez powrotu. Sondy z planowania otwierały 8 tytułów na kilka sekund, a odtwarzanie mogło zmienić kolejność rzędu kontynuacji.
- Krok 5 kontroli D-pada przeszedł, ale tego wpis nie naprawił: nie zmieniał karuzeli, a 7.14 wiąże ten krok ze stanem konta. Wada z `deferred` 7.14 może wrócić.
- Na żywo nie wystąpiły `ended`, `error`, ekran błędu, zmiana `videoId` w jednym dokumencie, powrót z bfcache ani `lastInSeason: true`. Mają tylko testy; do sprawdzenia przy odbiorze epiki, zwłaszcza pierwszy fakt po przejściu na następny odcinek.
- Końcowy `paused` nie dochodzi przy nowym dokumencie (2 próbki kontroli i 1 z `screens`), a przy wyjściu w jednym dokumencie doszedł raz. Ostatnia pozycja może więc być starsza o ok. 30 s, co `RatingPolicy` musi uwzględnić przy progu 0,9.
- Model odtwarzacza to nieudokumentowane API. Jego zmiana po cichu odcina wszystkie fakty, a produkt tego nie zaloguje.
- W kontroli odcinek z nieznaną długością w pierwszym fakcie jest pomijany, ale wcześniej może grać do ok. 37 s bez powrotu. Ta ścieżka przeszła tylko test parsera, bo w obu przebiegach długość była znana od razu.
- Fizyczny pilot i TV: odbiór epiki.
