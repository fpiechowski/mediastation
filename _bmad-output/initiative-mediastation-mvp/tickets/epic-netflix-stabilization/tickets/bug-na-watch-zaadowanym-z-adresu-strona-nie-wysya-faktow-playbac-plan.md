---
title: 'Driver Netflixa znajduje metadane `playback` po sesji odtwarzacza, nie po id z adresu'
type: 'bugfix'
ticket: '4'
created: '2026-11-09'
status: 'built'
baseline_revision: '5d2710ac0f7361f96ab43cec4064fc847dc035b5'
route: 'full'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: true
context:
  - '{project-root}/AGENTS.md'
warnings: ['oversized']
deferred:
  - summary: >-
      Two `watch…` sessions with different titles during a next-episode transition in the same document would silence `playback` and `media` facts (no guessing).
    evidence: |-
      maybe-false (blind-hunter). The 2026-11-09 measurement saw one `watch-<uuid>` session on both start routes only; next-episode autoplay or the next-episode button in the same document was not measured. Settle with the read-only probe (probe-12.4-20261109/probe.mjs) counting `watch…` sessions at a next episode, or in the epic's UM760 acceptance. DW-171.
    location: >-
      web/page/drivers/netflix/driver.ts, playingTitleId
    severity: medium (unverified)
  - summary: >-
      A same-document move `/watch/<A>` to `/watch/<B>` while the `watch…` session still reports A sends A's metadata under B's address.
    evidence: |-
      maybe-false (edge-case-hunter). Whether the session, the address or the `<video>` switches first at a next episode is not measured; the same ordering question as DW-100 and DW-101 (owner: entry 5). Settle with the same probe at a next episode. DW-171.
    location: >-
      web/page/drivers/netflix/driver.ts, playbackInfo
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Problem:** `playbackInfo` drivera Netflixa czyta `videoMetadata[<id z adresu>]`. Na `/watch` załadowanym z adresu (`location.assign`, reload, adopcja, `page-error`, link) adres niesie id serialu, a wpis modelu jest kluczowany id odcinka (pomiar niżej), więc `playbackInfo` daje `null` i nie idą fakty `playback` ani `media` (DW-135).

**Approach:** Id odtwarzanego tytułu bierze się z sesji odtwarzacza w tym samym modelu (`playerApp.getAPI().videoPlayer`: sesja `watch…` → `getMovieId()`), a metadane to `videoMetadata[<to id>]`. Id z adresu nie służy już do wyboru wpisu ani jako `videoId`; ścieżka `/watch/<id>` zostaje bramką „to odtwarzanie”.

## Boundaries & Constraints

**Always:** AD-1 (bez `Runtime.enable`; driver w głównym świecie, tylko odczyt), AD-6 (logika Netflixa tylko w driverze; `playback.ts`, `media.ts`, runtime i host bez zmian), AD-7 (kształt `PlaybackInfo` i reguły `type`/`title`/`seriesId`/`season`/`episode`/`lastInSeason` bez zmian), wszystko w `try/catch` z `null` przy wyjątku. Fixture'y oczyszczone: id i tytuły zmyślone, jak w `playback.test.ts`. Pliki testów ≤ 1000 linii.

**Never:** fallback z DOM (DW-99), w tym `id` przodka `<video>`; zgadywanie wpisu, gdy sesji `watch…` nie ma, jest ich kilka z różnymi id albo id sesji nie ma wpisu; zmiana `playback.ts`/`media.ts` (pozycja po wybudzeniu to wpis 12.5); zmiany C#, kontraktów i `tools/check-netflix-playback.ps1` (nowy wpis DW); sterowanie odtwarzaczem (`seek`, `play`) z drivera.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Trasa z adresu (odcinek) | `/watch/<serial>`, wpis pod `<odcinek>`, sesja `watch-…` z `getMovieId()` = `<odcinek>` | `playback` z `title` serialu, `kind: episode`, `videoId` = odcinek, `seriesId` = serial, numery z `seasons`, oraz `media` | brak |
| Trasa z `/browse` | `/watch/<odcinek>`, wpis i sesja `<odcinek>` | fakty jak dziś | brak |
| Film | `/watch/<film>`, wpis i sesja `<film>` | `kind: film`, `videoId` = id sesji | brak |
| `getMovieId()` jako tekst albo liczba | jedno i drugie | ten sam fakt | brak |
| Brak wpisu dla sesji | wpis pod innym id niż `getMovieId()` | brak `playback` i `media` | `null` |
| Brak sesji `watch…` / brak `getAPI` / wyjątek w API | wpis jest | brak faktów | `null` |
| Dwie sesje `watch…` z różnymi id z wpisami | — | brak faktów (bez zgadywania) | `null` |
| Sesja nie-`watch` (podgląd) obok `watch…` | `watch…` ma wpis | wpis sesji `watch…` | brak |
| Poza `/watch/<id>` | `/browse`, modal, `/title/<id>`, `/watch` bez id | brak faktów, także z sesją i wpisem | `null` |

</intent-contract>

## Code Map

- `web/page/drivers/netflix/driver.ts` -- `playbackInfo` (l. 776-795): dziś `WATCH_ID` → `videoMetadata[id]`; `videoId = idOrNull(video.currentEpisode) ?? id`. Typy modelu `NetflixWindow`, `PlayerVideo` (l. 448-477) — dopisać `getAPI?()` z `videoPlayer.getAllPlayerSessionIds?()` i `getVideoPlayerBySessionId?(sid)?.getMovieId?()` (wszystko `unknown`/opcjonalne). Reużyć `idOrNull`, `textOrNull`, `episodePlace`, `WATCH_ID`, `pathOf`. Komentarze w kodzie, który się zmienia, po angielsku (ten plik ma polskie; zmieniony komentarz w całości po angielsku).
- `web/page/drivers/netflix/playback.test.ts` -- harness z prawdziwym runtime i `watch.html`; `setModel(id, video)` stawia tylko `getState` kluczowane `id` → rozszerzyć o sesję (`getAPI`), domyślnie `getMovieId()` = klucz; test „adres z id serialu przed podmianą” (l. 234) to dziś przypadek z kluczem = adres i trzeba go zastąpić trasą z adresu wg pomiaru; „brak wpisu w `videoMetadata`” (l. 313) ma po zmianie mieć sesję z innym id niż klucz.
- `web/page/runtime/bundle.dom.test.ts` -- l. 428, 469, 501: model bez `getAPI`; dopisać sesję, bez zmiany asercji.
- `web/page/drivers/netflix/fixtures/` -- miejsce na oczyszczony fixture modelu (kształt z pomiaru: `videoMetadata[k] = { _metadataObject: { version, trackIds, video }, _video, _seasons }`, `playerApp` z `getState`, `getAPI`; sesja `watch-<uuid>`).
- Konwencja sesji w kontrolach: `ids.find((i) => i.indexOf('watch') === 0)` (`tools/check-netflix-pause.ps1:1075`, `tools/check-netflix-dpad/page-expressions.ps1:439`).
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` l. 180 (AD-7 „Metadane `playback`”): zdanie o `videoMetadata[<id z adresu>]` i „`videoId` to `currentEpisode`, a bez niego id z adresu”.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-135 (l. 1261) do zamknięcia; ostatni wpis DW-169.

## Tasks & Acceptance

**Execution:**
- [x] `web/page/drivers/netflix/driver.ts` -- `playbackInfo`: na `/watch/<id>` id tytułu = `idOrNull(getMovieId())` jedynej sesji `watch…` (różne id → `null`), wpis `videoMetadata[thatId]`; film `videoId` = to id; odcinek `videoId = currentEpisode ?? thatId`; reszta reguł bez zmian -- DW-135, Design Notes.
- [x] `web/page/drivers/netflix/player-model.fixture.ts` (nowy; plan: `fixtures/player-model.ts`, zob. Plan Change Log) -- oczyszczony model z pomiaru: serial z sezonami, sesja `watch-<uuid>`, funkcja budująca `window.netflix` dla klucza wpisu, id sesji i listy sesji -- AC4.
- [x] `web/page/drivers/netflix/playback.test.ts` -- harness na fixture; testy macierzy: trasa z adresu (pada na `baseline_revision`), trasa z `/browse`, film, id tekstowe, brak wpisu dla sesji, brak sesji / `getAPI` / wyjątek, dwie sesje, sesja podglądu obok `watch…`, poza `/watch/<id>`; `media` na trasie z adresu (para `height`/`keySystem`). Plik ≤ 1000 linii, inaczej nowy plik obok.
- [x] `web/page/runtime/bundle.dom.test.ts` -- model z sesją w trzech miejscach.
- [x] `architecture-mediastation.md` AD-7 -- reguła wyboru wpisu po sesji `watch…`, `videoId` bez adresu, pomiar 2026-11-09.
- [x] `deferred-work.md` -- DW-135 `status: done 2026-11-09` z rozwiązaniem; nowy DW-170: `tools/check-netflix-playback.ps1` `$ModelExpression` czyta `videoMetadata[<id z adresu>]`.

**Acceptance Criteria:**
- Given gałąź, when w `web/` biegną `npm run contracts`, `npm run typecheck`, `npm test`, then wszystko zielone, a test trasy z adresu pada na kodzie z `baseline_revision`.
- Given publish Release z gałęzi na bieżącej maszynie, when biegnie raz `tools/check-netflix-pause.ps1`, then kod 0, a log przebiegu ma `pagePlayback` z tytułem i `pageMedia` przed krokiem 9c2 (kroki 2–8 na `location.assign`; na bazie: 0).
- Given `dotnet test`, when biegnie, then 0 failed (merge check 1, mimo braku zmian w C#: `bundle` jest w publish).

## Implementation Notes

- Ran on UM760 (`MEDIASTATION` / `F7BSI` / `EliteMini Series`), 2026-11-09, worktree `bright-moon`.
- `driver.ts`: nowa `playingTitleId(playerApp)` — `getAPI?.()?.videoPlayer`, `getAllPlayerSessionIds?.()` musi być listą; liczą się tylko sesje tekstowe z prefiksem `watch` (`indexOf('watch') === 0`, konwencja kontroli); `idOrNull(getMovieId())`; sesja `watch…` bez znanego tytułu (`null`/`undefined`) jest pomijana (pomiar: przed `<video>` `getMovieId()` nic nie trafia), dwie z różnymi id → `null`, dwie z tym samym id → to id. `playbackInfo`: `WATCH_ID.test` jako bramka, wpis `videoMetadata[id sesji]`, film `videoId` = id sesji, odcinek `currentEpisode ?? id sesji`. Typy `PlayerApi`, `PlayerApp` (wszystko opcjonalne/`unknown`). Zmienione komentarze po angielsku.
- Fixture `player-model.fixture.ts`: `FILM_ID`/`SERIES_ID`/`EPISODE_ID`, `movie`, `show` (przeniesione z `playback.test.ts`), sesje `watch-00000000-…-0001`, `-0002`, `preview-…-0003` (zmyślone), `netflixModel({ entries, sessions })` w kształcie z pomiaru (`_metadataObject: { version, trackIds, video }`, `_video`, `_seasons`; `sessions` pominięte → brak `getAPI`), `playingModel(key, video, movieId = key)`.
- `playback.test.ts` (621 linii): `setModel(key, video, movieId = key)` na `playingModel`, nowy blok „the `watch…` player session picks the entry, not the address” (trasa z adresu ze ścisłym faktem, `getMovieId()` tekst/liczba dla odcinka i filmu, sesja podglądu obok `watch…`, dwie sesje z tym samym tytułem, tytuł sesji znany później, `media` na trasie z adresu z `height: 1080` i `keySystem`); w „brak faktu” brak wpisu dla id sesji, brak sesji `watch…`, brak `getAPI`, tylko sesja nie-`watch`, sesja bez tytułu, dwie sesje z różnymi tytułami i wpisami, wyjątki `getState`/`getAPI`/`getAllPlayerSessionIds`/`getMovieId`, lista sesji nie-tablica; test „poza `/watch/<id>`” ma teraz sesję i wpis. Test „adres z id serialu przed podmianą” usunięty (zastąpiony trasą z adresu), „bez `currentEpisode`” idzie z adresem serialu. Trasę z `/browse` pokrywa istniejący test „`title` serialu, `seriesId` z `video.id`…” (adres = klucz = sesja). Proxy `testWindow` nie wiąże `MediaKeySystemAccess` (związana funkcja nie ma `prototype`, a łatka `media` go potrzebuje). Nowe nazwy testów po angielsku, stare bez zmian.
- `bundle.dom.test.ts`: `filmModel()` = `playingModel('1', film, 1)` w trzech miejscach, asercje bez zmian.

## Plan Change Log

- 2026-11-09 (auto): fixture modelu w `web/page/drivers/netflix/player-model.fixture.ts` zamiast `fixtures/player-model.ts`. Powód: `fixture-guard.test.ts` wymaga, żeby każdy plik w `fixtures/` był `.html` ze znacznikiem pochodzenia i przeszedł strażnika HTML (zrzuty stron); plik TS tam łamie dwa testy strażnika. Nazwa `.fixture.ts` nie pasuje do `include` Vitesta (`*.test.ts`), a `main.ts` go nie importuje, więc nie trafia do bundla; `tsc` go sprawdza.
- 2026-11-09 (auto), decyzja Build leada (`description` wpisu 4 na `master`, `664b720`): wpis obejmuje DW-170. Granica „Never: zmiany `tools/check-netflix-playback.ps1`” jest tą decyzją zmieniona: kontrola czyta model regułą sesji `watch…` drivera i porównuje `videoId` z id sesji; zrobione w niezależnym przeglądzie (sekcja „Independent review”).

## Review Triage Log

### 2026-11-09 — Review pass
- verdicts: 21 findings — high 0, medium 5, low 8, false 4, maybe-false 4
- findings:
  - `[medium]` `[patch]` (blind 1) `tools/check-netflix-playback.ps1` jest od tej zmiany czerwona na odcinku z trasy z adresu (`Test-Fact` czeka na `addressId -ceq videoId`, potem 3 problemy), a DW-170 mówił `low` i „nie widzi tytułu” — potwierdzone w l. 422-433 i 624-631; DW-170 przepisany (`severity: medium`, trzy problemy, komentarz l. 422, strażnik `$wouldReport`); sama kontrola odłożona w DW-170, bo granice epiki (Boundaries) jej nie obejmują.
  - `[low]` `[patch]` (blind 2) AD-7 „Znane ograniczenia” twierdziło, że zmianę API zobaczy `check-netflix-playback.ps1`, a driver zależy też od `getAPI` — ostatnie zdanie AD-7 poprawione (obie części API, kontrola dopiero po DW-170).
  - `[medium]` `[patch]` (blind 3) Testy filmu nie przypinają `videoId` z sesji zamiast z adresu — grupa z verification-gap 1; dodany test filmu na `/watch/81000009` z wpisem i sesją `FILM_ID`.
  - `[maybe-false]` `[reject]` (blind 4) `currentEpisode` różne od `getMovieId()` — reguła `videoId = currentEpisode` jest z AD-7 sprzed zmiany, pomiar: równe w każdej próbce obu tras; gdyby się różniły, to przejście do następnego odcinka (DW-100, DW-101, DW-171), więc gdyby to było prawdą, byłoby `low` w tej zmianie; rozstrzygnęłaby to sonda przy następnym odcinku.
  - `[maybe-false]` `[defer]` (blind 5) Następny odcinek albo stara sesja `watch…` przy reguli „dwie różne → `null`” mogą wyciszyć fakty — niezmierzone; jeśli prawda, to `medium`; DW-171 i `deferred` w frontmatter.
  - `[low]` `[reject]` (blind 6) Sonda i wynik tylko w `%TEMP%` — skopiowane do `%LOCALAPPDATA%\MediaStation\logs\probe-12.4-20261109` (trwałe dowody jak przy 12.1, DW-164); narzędzie w repo to nowa powierzchnia, poza tym wpisem.
  - `[maybe-false]` `[reject]` (blind 7) Koszt i skutki uboczne `getAPI`/`getAllPlayerSessionIds`/`getVideoPlayerBySessionId` co 1 s — to gettery, których kontrole na żywo używają od 7.17 bez śladu w odtwarzaczu; dwa przebiegi kontroli pauzy (w tym jeden z sondą co 1,5 s) PASS bez ostrzeżeń; gdyby to było prawdą, byłoby `low`; rozstrzygnąłby to profil strony z i bez wywołań.
  - `[low]` `[patch]` (blind 8) Komentarz „Classes stay unbound” w `testWindow` obiecywał więcej niż kod — zawężony do `MediaKeySystemAccess`.
  - `[false]` `[reject]` (blind 9) `lenses_ran` bez wpisów triażu — pole zapisuje step-04 przy starcie soczewek, wpis triażu to ten; `oversized` to ostrzeżenie maszynowe z kroku planu.
  - `[low]` `[reject]` (blind 10) `bundle.dom.test.ts` importuje fixture drivera; `playerApp === null` rzuca zamiast jawnego `null` — wynik ten sam (`catch` daje `null`, test „wyjątek w getterze”), a wspólny fixture trzyma jeden kształt modelu dla obu testów; zmiana bez skutku dla użytkownika.
  - `[maybe-false]` `[defer]` (edge 1) Przejście `/watch/<A>` → `/watch/<B>` w dokumencie, gdy sesja jeszcze gra A, daje metadane A pod adresem B — kolejność przełączenia sesji, adresu i `<video>` niezmierzona (jak DW-100, DW-101); jeśli prawda, to `medium`; DW-171 i `deferred`; proponowany strażnik po adresie przywróciłby zależność od id z adresu.
  - `[medium]` `[patch]` (verification-gap 1) Film: `videoId` z sesji, nie z adresu, bez testu — grupa z blind 3; test dodany.
  - `[medium]` `[patch]` (verification-gap 2) Pominięcie sesji `watch…` bez tytułu obok sesji z tytułem bez testu — dodany test (sesja bez tytułu pierwsza, potem `EPISODE_ID`) → `episodeFact`.
  - `[low]` `[patch]` (verification-gap, other) AD-7 obiecuje, że `check-netflix-playback.ps1` zobaczy zmianę API, a jej `$wouldReport` ukrywa brak faktu na serialu — grupa z blind 2 i blind 1 (opis w DW-170).
  - `[low]` `[reject]` (intent 1) Trasy w testach to `replaceState` na fixture, nie ładowanie dokumentu — driver widzi tylko adres i model, więc trasa to stan modelu z pomiaru; jsdom nie ładuje dokumentów, a prawdziwe trasy pokrywa żywy przebieg.
  - `[false]` `[reject]` (intent 2) Reload, adopcja, `page-error`, link tylko wywnioskowane — log przebiegu `-184900`: fakty w każdym dokumencie `/watch` kroków 2–8e, w tym cichy reload (krok 7, `pageReloaded`) i reload po `page-error` (8c, 8e); reload po adopcji to ten sam reload tego adresu.
  - `[false]` `[reject]` (intent 3) AC3 wiąże wpis z `<video>`, a zmiana z sesją — DW-99 zakazuje DOM, a sesja `watch…` to odtwarzacz tego `<video>` (`getCurrentTime()` = `currentTime` w każdej próbce pomiaru); odczytanie (b) jest jedynym bez DOM.
  - `[low]` `[reject]` (intent 4) Trasa z `/browse` zależy teraz od `getAPI` — decyzja (auto) w Design Notes: jedna reguła bez id z adresu; fallback po adresie to druga ścieżka i nowa logika, a zmiana API odcina fakty tak samo jak dziś (AD-7).
  - `[low]` `[reject]` (intent 5) Fixture zbudowany ręcznie, nie oczyszczony zrzut — repo publiczne, więc id i tytuły muszą być zmyślone; kształt (pola wpisu, sesja `watch-<uuid>`) jest z pomiaru.
  - `[false]` `[reject]` (intent 6) Brak dowodu `seriesId`, `position`, `duration` na żywo — log `-184900`: 22/22 `pagePlayback` mają `seriesId`, liczbowe `position` i `duration > 0`.
  - `[medium]` `[patch]` (intent 7) `check-netflix-playback.ps1` czyta inny klucz niż driver — grupa z blind 1; DW-170 przepisany.

## Auto Run Result

**Status:** built (2026-11-09, ran on UM760: `MEDIASTATION` / `F7BSI` / `EliteMini Series`).

**Zmiana.** Przyczyna DW-135 (pomiar sondą tylko do odczytu): na `/watch` z adresu adres niesie id serialu, a jedyny wpis `videoMetadata` jest pod id odcinka; hipoteza z ticketu była odwrotna. Driver bierze teraz id tytułu z sesji odtwarzacza `watch…` (`playerApp.getAPI().videoPlayer`, `getMovieId()`), a wpis to `videoMetadata[<to id>]`; id z adresu zostaje tylko bramką `/watch/<id>` i nie trafia do faktu. Brak `getAPI`, brak sesji `watch…` ze znanym tytułem, dwie sesje `watch…` z różnymi tytułami albo brak wpisu dają `null` (bez zgadywania, bez DOM).

**Pliki:**
- `web/page/drivers/netflix/driver.ts` -- `playingTitleId`, `playbackInfo` po sesji `watch…`, typy `PlayerApi`, `PlayerApp`.
- `web/page/drivers/netflix/player-model.fixture.ts` (nowy) -- oczyszczony model w kształcie z pomiaru.
- `web/page/drivers/netflix/playback.test.ts` -- trasa z adresu (pada na `baseline_revision`), `media` na tej trasie, film z adresem innym niż sesja, sesje (podgląd, dwie, bez tytułu), wyjątki API, poza `/watch/<id>`.
- `web/page/runtime/bundle.dom.test.ts` -- model z sesją.
- `architecture-mediastation.md` -- AD-7 „Metadane `playback`”: reguła sesji, pomiar, ograniczenia.
- `deferred-work.md` -- DW-135 `done`; nowe DW-170 (kontrola `check-netflix-playback.ps1`), DW-171 (następny odcinek, niezmierzony).

**Przegląd (thorough: blind-hunter, edge-case-hunter, verification-gap, intent-alignment):** 21 uwag — medium 5, low 8, false 4, maybe-false 4. Łatki: 5 wpisów (3 medium: DW-170 wobec czerwonej kontroli, test filmu z adresem innym niż sesja, test sesji bez tytułu obok sesji z tytułem; 2 low: AD-7 ograniczenia, komentarz `testWindow`). Odłożone: 2 (DW-171, `deferred`). Odrzucone z powodami w Review Triage Log: blind 4, 6, 7, 9, 10; intent 1–6.

**Decyzje (auto, 2026-11-09):** dwa przebiegi kontroli pauzy (diagnostyczny na bazie z sondą + weryfikacja), plus jedna próba przerwana na starcie bez dotknięcia Netfliksa; reguła sesji bez fallbacku po id z adresu; dwie różne sesje `watch…` → `null`; fixture poza `fixtures/` (Plan Change Log); AD-7 zmienione w tej gałęzi; DW-135 zamknięte; `check-netflix-playback.ps1` odłożone (DW-170), bo granice epiki go nie obejmują.

**Follow-up review:** `true` — w tym przejściu poprawiono 3 wpisy medium (≥ 2). Konkretne niesprawdzone ryzyko: przejście do następnego odcinka w tym samym dokumencie pod regułą sesji (DW-171) — żaden test ani przebieg nie pokazuje, czy fakty idą dalej przy dwóch sesjach albo zmianie tytułu sesji po adresie.

**Weryfikacja (końcowy kod, UM760):**
- `web/`: `npm ci` (świeży worktree), `npm run contracts` 0, `npm run typecheck` 0, `npm test` 47 plików / 1789 testów zielonych (po łatkach). Na `driver.ts` z `baseline_revision` `playback.test.ts` 18 czerwonych, w tym trasa z adresu i `media`.
- `dotnet test`: 2873/2873 (merge check 1; C# bez zmian, łatki tylko w testach web i dokumentach). Merge check 3 i 4 nie dotyczą (bez zmian w `tools/`).
- `tools/check-netflix-pause.ps1` na publish Release z gałęzi, raz: kod 0, `VERDICT PASS`, `problems []` (`netflix-pause-evidence-20261109-184900`). Log: przed 9c2 `pagePlayback` 20 (wszystkie z tytułem, `kind: episode`), `pageMedia` 5, pierwsze 18:49:26Z (krok 2); fakty w każdym dokumencie `/watch` kroków 2–8e; 22/22 z `seriesId`, `position`, `duration > 0`; krok 3 `titleBefore: true`, kafelek z tytułem. Baza (`-183321`): przed 9c2 zero. Łatki po przebiegu nie zmieniły `driver.ts`, więc bez powtórki na koncie.
- Środowisko: przed przebiegami brak MediaStation i brak osieroconego Edge z portem debugowania (9224 wolny). Punkt wznowienia tytułu karty 1 przesunął się w tych przebiegach o ok. 7 s (1802,51 → 1795,04; DW-166, bez nadpisywania).

**Dla 12.5:** `playbackStateBySessionId[<sesja>]` ma `currentTime`, `paused`, `playing`, `seeking`, a odtwarzacz `getCurrentTime()`; w pomiarze `currentTime` `<video>` = `getCurrentTime()` w każdej próbce (bez wybudzenia).

**Ryzyka rezydualne:** DW-171 (następny odcinek w tym samym dokumencie); film na trasie z adresu niezmierzony (reguła ta sama); `check-netflix-playback.ps1` czerwona na odcinku do DW-170.

## Independent review

### 2026-11-09 — niezależny przegląd (`bmad-review`, sesja „Review 12.4”, delegacja Build leada)

- Maszyna: ran on UM760 (`MEDIASTATION` / `F7BSI` / `EliteMini Series`), worktree `bright-moon`, gałąź `ticket/12.4-na-watch-zaladowanym-z-adresu-strona-nie-wysyla`, diff `5d2710a...b981843`.
- Soczewki: adversarial (14 uwag), edge-case-hunter (9), verification-gap (6), każda bez wglądu w sekcje przeglądu budowy; structure i prose nie biegły (treść to diff kodu). Dodatkowy zakres: DW-170 (decyzja Build leada, Plan Change Log).
- Odpowiedzi na `also_consider`: (1) następny odcinek: zmiana tytułu jedynej sesji daje `paused` A i fakt B (nowy test), dwie sesje dają `paused` i ciszę, nie samą ciszę — DW-171 poprawiony, pomiar dalej otwarty; (2) trasa z `/browse` zależy teraz od `getAPI`: prawda, to decyzja kontraktu (wiersz macierzy „brak `getAPI` → `null`”), ryzyko widzi teraz kontrola playback przez `soleType`; (3) AD „Metadane `playback`” zgadza się z kodem, ale stoi pod AD-6, nie AD-7; (4) fixture czysty: zmyślone id, tytuły zastępcze, UUID z zer, bez id konta i profilu.

**Triage** (A = adversarial, E = edge-case-hunter, V = verification-gap):

- `[patch]` DW-170 w kontroli (zakres z briefu; też A6, V3, V4, V5): `tools/check-netflix-playback.ps1` — `$ModelExpression` z regułą `playingTitleId` drivera (`sessionId`, wpis `videoMetadata[sessionId]`) i `soleType` (typ jedynego wpisu bez API sesji); `Test-Fact` porównuje `videoId` z `sessionId`, nowy komentarz zamiast „The address changes…”; `Test-Playing` (l. ~487, czwarty fałszywy problem z V5) porównuje id sesji, nie adres; `$wouldReport` widzi brak faktu przy typie z sesji albo z `soleType`, więc trasa z adresu jest teraz bramką kodu wyjścia, także przy zniknięciu API sesji. Pole jsonl `sameAddress` → `sameSession` (bez innych czytelników). DW-170 zamknięty.
- `[patch]` V1: test „the session moves on to the next episode in the same document” (`playback.test.ts`): zmiana tytułu sesji A → B daje `playing` A, `paused` A, `playing` B z `episode: 3`, `lastInSeason: true`; łapie zapamiętanie id sesji.
- `[patch]` E7, V2: DW-171 mówił „fakty milkną”; `finish()` daje końcowy `paused` i potem ciszę — dopisane w DW-171 razem z kandydatami poprawki do wyboru po pomiarze.
- `[patch]` A9, V4: ostatnie zdanie AD-6 „Metadane `playback`” o tym, która kontrola widzi zmianę API (playback: kod wyjścia; smoke: trasa D-pada; pauza: tylko log).
- `[patch]` A8: punkt „Metadane `playback`” stoi pod AD-6 (l. 153–182), nie AD-7; poprawione w rozwiązaniu DW-135 i w nowych tekstach; starsze wzmianki w tym planie zostają jako historia.
- `[patch]` A10: nagłówek `player-model.fixture.ts` nazywa wartości zastępcze (`version`, `trackIds`, `_video`, `_seasons`, `playbackStateBySessionId`) i niezaobserwowany prefiks `preview-`.
- `[patch]` E9, A13: Evidence w Verification z 1787 testami oznaczone jako sprzed łatek budowy; końcowe liczby niżej.
- `[patch]` A12 (częściowo): Design Notes podają trwałą kopię sondy w `%LOCALAPPDATA%\MediaStation\logs\probe-12.4-20261109\` obok kopii roboczej w `%TEMP%`.
- `[defer]` A1, A2, E4, E5 → DW-171 (aktualizacja): stara sesja `watch…` trwała do końca dokumentu, metadane A pod adresem B, `currentEpisode` ≠ `getMovieId()`; to ten sam niezmierzony moment przejścia, a każda z poprawek (wybór sesji po `playbackStateBySessionId`, strażnik przynależności adresu) to nowa reguła bez pomiaru.
- `[defer]` A4, A5, E1, E2, E3 → DW-172 (nowy): sesja na ekranie błędu, `limit`, przy `ended` i chwilowy brak tytułu w trakcie gry; niezmierzone, poprawka „pamiętaj ostatnie id” to zgadywanie bez pomiaru.
- `[defer]` V6 → DW-173 (nowy, low): strażnik czystości dla `*.fixture.ts`, kandydat do wpisu 10.
- `[reject]` A3, E8 (fallback do `videoMetadata[<id z adresu>]` bez `getAPI`): kontrakt intencji ma wiersz „brak `getAPI` → brak faktów, `null`” i decyzję (auto) w Design Notes; zmiana kontraktu to nie łatka przeglądu. Regresję API widzi teraz kontrola playback (`soleType`).
- `[reject]` A7 (smoke na gałęzi): budżet przebiegów na koncie wyznacza Build lead (tylko `verify`, DW-166); trasę z `/browse` pokrył krok 9c2 kontroli pauzy w budowie, trasa D-pada idzie do odbioru epiki.
- `[reject]` A11 (id w zakresie katalogu): id katalogu są publiczne, nie są treścią konta; ten sam zakres był już w `playback.test.ts`.
- `[reject]` A12 (sonda w `tools/`): nowe narzędzie w repo to nowa powierzchnia poza tym wpisem; trwała kopia istnieje.
- `[reject]` A14 (`getMovieId()` złego typu → `null` całości): hipoteza bez pomiaru; zmiana API dałaby ten sam kształt we wszystkich sesjach, więc i tak `null`; łatka zmieniłaby `driver.ts` i wymagała dodatkowego przebiegu na koncie.
- `[reject]` E6 (prefiks `watchparty-`): niezaobserwowany; reguła ma zostać zgodna z konwencją kontroli (`indexOf('watch') === 0`), które czytają tę samą sesję.

**Weryfikacja po łatkach (UM760):**
- `web/`: `npm run contracts` 0, `npm run typecheck` 0, `npm test` 47 plików / 1790 testów zielonych (nowy test V1; `playback.test.ts` 61/61). `npm ci` nie był potrzebny: lockfile bez zmian.
- `dotnet test` (kontrola scalenia 1): 2873/2873 (C# bez zmian w tej gałęzi).
- Kontrola scalenia 4 (zmiana `tools/check-netflix-playback.ps1`): `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1` w Windows PowerShell 5.1 i w pwsh 7, każdy kod 0; parser obu wersji: 0 błędów w zmienionej kontroli (plik ASCII, bez BOM, jak przedtem).
- Wyrażenie `$ModelExpression` w node na kształtach fixture'a: trasa z adresu → `sessionId` odcinka, `modelId` serialu; `/browse` → to samo id; film obok sesji podglądu → film; dwie sesje `watch…` z różnymi tytułami → `null`; brak `getAPI` → `type null`, `soleType: show`.
- Żywy przebieg (jedyny, decyzja Build leada): publish Release z gałęzi (`publish\page\runtime.js` z `getAllPlayerSessionIds`), przed nim brak MediaStation, brak Edge z portem debugowania, blokada pierwszego planu wolna. `tools/check-netflix-playback.ps1`: kod 0, `VERDICT PASS`, `problems []`, dowody `netflix-playback-evidence-20261109-191517`. Tytuł 1 film, tytuł 2 odcinek, oba z `location.assign` (trasa z adresu; film na tej trasie zmierzony pierwszy raz) i oba `sameSession: true`, `sameTitle: true`; odcinek: `season`, `episode`, `lastInSeason` poprawne; gra 35 s `[playing, playing]`, odstęp 30,01 s, bez fałszywego `paused` (DW-172 w tym przebiegu się nie pokazał); pauza i wznowienie po jednym fakcie; powrót −0,23 s od startu; `pagePlayback` 8 = `pagePlaybackHandled` 8, `pageMessageRejected` 0, `appStateChanged` od faktów 0. Końcowy fakt po `history.back()` nie przyszedł w 5 s (nowy dokument), to pomiar, nie werdykt. Pozycje tytułów bez nadpisywania (DW-168).
- `tools/check-netflix-pause.ps1` nie biegła: łatki przeglądu nie zmieniają `driver.ts`, więc zostaje dowód budowy `netflix-pause-evidence-20261109-184900` (kod 0, `pagePlayback` przed 9c2: 20).

## Design Notes

**Maszyna:** ran on UM760 (`MEDIASTATION` / `F7BSI` / `EliteMini Series`), 2026-11-09, worktree `bright-moon`, gałąź `ticket/12.4-na-watch-zaladowanym-z-adresu-strona-nie-wysyla`. Przed przebiegami brak MediaStation i brak osieroconego Edge z portem debugowania (9224 wolny).

**Pomiar (2026-11-09, sonda `%TEMP%/ms-12.4/probe.mjs`, trwała kopia z wynikiem w `%LOCALAPPDATA%\MediaStation\logs\probe-12.4-20261109\`, drugi klient CDP na porcie 9235 kontroli pauzy, tylko `Runtime.evaluate`, tylko wartości logiczne i nazwy pól; wynik `base-probe.jsonl`).** Przebieg diagnostyczny `tools/check-netflix-pause.ps1` na `baseline_revision` (`netflix-pause-evidence-20261109-183321`, kod 0, PASS; pierwsza próba `-183219` przerwana na starcie: `foregroundGate` widział `explorer`, OK nie doszło, Netflix nietknięty):
- Trasa z adresu (dokumenty 1–5: kroki 2–8): adres się nie zmienia; `video.id` = id z adresu (serial), klucz jedynego wpisu = `currentEpisode` (odcinek), id z adresu nie jest kluczem ani odcinkiem w `seasons`. Jedna sesja `watch-<uuid>`, `getMovieId()` = klucz = `currentEpisode`. Zanim jest `<video>`, model bywa pusty, a `getMovieId()` jeszcze nic nie trafia.
- Trasa z `/browse` (dokument 6: krok 9c2): id z adresu = klucz = `currentEpisode` = `getMovieId()`.
- Wniosek: hipoteza DW-135 („adres podmieniony na odcinek”) jest odwrotna: adres z karty niesie serial, model trzyma odcinek. `getMovieId()` sesji `watch…` wskazuje wpis na obu trasach.
- Log bazowy: `pagePlayback` 2 i `pageMedia` 1, wszystkie od 18:38:36 (krok 9c2); w krokach 2–8 zero (defekt odtworzony, AC5 nie zachodzi).
- Dla 12.5: `playbackStateBySessionId[<sesja>]` ma własne `currentTime`, `paused`, `playing`, `seeking`, a odtwarzacz `getCurrentTime()`; `t` z `<video>` zgadzało się z `getCurrentTime()` w każdej próbce tego przebiegu (bez wybudzenia).

**Decyzje (auto, 2026-11-09):** dwa przebiegi kontroli pauzy zamiast jednego (diagnostyczny na bazie + weryfikacja), bo model jest nieudokumentowany, a sonda dała kształt potrzebny do reguły; bez fallbacku po id z adresu przy braku `getAPI` (jedna reguła, AD-7 „bez zależności od id z adresu”); kilka sesji `watch…` z różnymi id → `null`.

## Verification

**Commands:**
- `cd web && npm run contracts && npm run typecheck && npm test` -- expected: exit 0.
- `dotnet test` -- expected: 0 failed.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`, potem `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1` raz -- expected: exit 0; w `mediastation-<data>.jsonl` przebiegu `pagePlayback` z tytułem i `pageMedia` przed krokiem 9c2.

**Evidence (ran on UM760, 2026-11-09):**
- `web/`: `npm run contracts` exit 0, `npm run typecheck` exit 0, `npm test` 47 plików / 1787 testów zielonych (przed łatkami przeglądu budowy; po nich 1789, Auto Run Result; końcowe liczby w „Independent review”). Na `driver.ts` z `baseline_revision` (podmiana pliku, potem przywrócenie) `playback.test.ts` daje 18 failed / 40 passed, w tym „route from an address: the address has the series id, the entry and the session the episode” i „route from an address: `media` …” (AC1).
- `dotnet test`: 2873 passed, 0 failed (AC3).
- Publish Release: `publish\page\runtime.js` (19:48:53) zawiera `getAllPlayerSessionIds`.
- `tools/check-netflix-pause.ps1` raz: exit 0, `VERDICT PASS`, dowody `netflix-pause-evidence-20261109-184900`, `errors: []`. Log `mediastation-2026-11-09.jsonl`, `appId: netflix-pause-check`, 18:49:00–18:54:30Z: przed 9c2 (18:53:57Z) `pagePlayback` 20, wszystkie z tytułem, `kind: episode` i `season`; `pageMedia` 5 (pierwszy `height: 1080`, `keySystem` ustawiony); pierwsze fakty 18:49:26Z (kroki 2–3, `location.assign`); w całym przebiegu 22 / 6, żaden fakt z `videoId` = `seriesId`. Krok 3: kafelek po Home `titled: true`. Na bazie (Design Notes) przed 9c2 było 0 (AC2). Tytuły tylko liczone, nie wypisane.
