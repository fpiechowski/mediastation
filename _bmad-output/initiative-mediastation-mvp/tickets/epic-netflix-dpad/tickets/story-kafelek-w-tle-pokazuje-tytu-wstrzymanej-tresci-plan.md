---
title: 'Kafelek w tle pokazuje tytuł wstrzymanej treści'
type: 'feature'
ticket: '21'
created: '2026-11-01'
status: done
baseline_revision: '5472029e6e095e9fbc1afedd9dc5ecf37c8379bd'
route: 'full'
route_source: 'auto'
risk: 'low'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter','edge-case-hunter','verification-gap','intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: ['{project-root}/AGENTS.md']
warnings: ['oversized']
deferred:
  - summary: >-
      Zablokowana nawigacja w głównej ramce zostawia `ShellOutbox` w stanie „bez `ready`”, więc shell przestaje przyjmować Actions do restartu.
    evidence: |-
      `ShellBridge.Attach` woła `MarkNavigated` przy każdym `NavigationStarting`, bez patrzenia na `args.Cancel` z `ShellWindow`, a `connectBridge` wysyła `ready` raz, więc strona, która została, nie zgłosi go drugi raz.
      Wniosek z czytania kodu w `bmad-review` DW-35, nie odtworzono na żywo. Wyzwalaczem może być plik upuszczony na okno; odbiór epiki 4 miał 0× `navigationBlocked`. Test `ShellOutboxTests` sprawdza sam `MarkNavigated`, a nie to podłączenie.
    location: >-
      src/MediaStation.App/Shell/ShellBridge.cs; src/MediaStation.App/Shell/ShellWindow.xaml.cs
    severity: medium
  - summary: >-
      Padnięcie procesu WebView2 shella tylko loguje `webViewProcessFailed`: okno zostaje puste, bez `Reload` i bez wyjścia z kodem awarii dla `--supervise`.
    evidence: |-
      `OnProcessFailed` nie ma innego skutku, a w `src/MediaStation.App` nie ma żadnego `Reload()`. Wniosek z czytania kodu w `bmad-review` DW-35, bez przebiegu; odbiór epiki 4 miał 0× `webViewProcessFailed`.
    location: >-
      src/MediaStation.App/Shell/ShellWindow.xaml.cs
    severity: medium
  - summary: >-
      Most shella ma luki w dowodach i obsłudze błędów: `Flush` bez obsługi wyjątku wysyłki, `snapshotPublished` przy `_webView == null`, `ready` bez wpisu, a nieudane załadowanie shella tylko loguje przy pustym oknie.
    evidence: |-
      `bmad-review` DW-35, znaleziska 3-5 w Implementation Notes tego planu. Czy martwy WebView2 rzuca z `PostWebMessageAsJson`, nie sprawdzono.
    location: >-
      src/MediaStation.App/Shell/ShellBridge.cs; src/MediaStation.App/Shell/ShellWindow.xaml.cs
    severity: low
  - summary: >-
      `tokens.css` to w ponad 80% style komponentów, ma ok. 60 wartości wpisanych na stałe i nic nie porównuje go z frontmatterem `DESIGN.md`; `.tile__name` nie ma ucięcia długiego tytułu z `apps.json`.
    evidence: |-
      `bmad-review` DW-35, znaleziska 6-8 i 14 w Implementation Notes tego planu. Ryzyko dotyczy struktury; układ strony głównej działa.
    location: >-
      web/shell/src/tokens.css
    severity: low
  - summary: >-
      Po wyjściu z `/watch` w tym samym dokumencie na `/browse` z podglądem `<video>` kafelek mówi „W tle · <tytuł>, wstrzymane”, choć nic nie jest wstrzymane.
    evidence: |-
      Końcowy `paused` niesie ten sam tytuł, a `pauseResult` przy podglądzie ma pozycję (`web/page/runtime/pause.ts:3,:101`), więc żaden z dwóch sygnałów kasowania nie zachodzi. Wniosek z czytania kodu, nie wywołano tego na żywo; częstość zależy od tego, czy `/browse` ma podgląd.
      Ticket definiuje pole jako tytuł ostatniego faktu, a poprawka wymaga nowego sygnału: przekazania `screen` do Orchestratora, czego AD-7 dziś nie przewiduje, więc to decyzja użytkownika przy odbiorze. Sprawdzenie: `/watch`, Back, Home na UM760.
    location: >-
      src/MediaStation.Core/Orchestrator/Orchestrator.Leave.cs, `OnPauseAnswered`; web/page/runtime/pause.ts
    severity: medium
  - summary: >-
      Home tuż po starcie dokumentu daje `pauseResolved {timeout}`, bo strona odpowiada na `pause` po terminie 500 ms.
    evidence: |-
      Przebieg `netflix-pause-evidence-20261101-123834`, krok 9c: Home 2,7 s po `pageHello`, `pagePauseResult` 1,09 s po Home. Jedna próbka. Shell nie czeka na stronę (AD-14), więc skutkiem jest tylko wpis w logu, a krok 9c ma teraz 3 s przerwy jak 9d, co ten przypadek ukrywa w kontroli.
    location: >-
      tools/check-netflix-pause.ps1, krok 9c
    severity: low
  - summary: >-
      Trzy kontrole robią zrzuty bez świadomości DPI, więc na ekranie 200% mogą zapisać tylko ćwiartkę ekranu.
    evidence: |-
      `tools/check-browserhost-errors.ps1`, `check-browserhost-tracer.ps1` i `check-moonlight-return.ps1` wołają `CopyFromScreen` bez `SetProcessDPIAware` i `SetThreadDpiAwarenessContext` (grep). Skutek zmierzono tylko w `check-netflix-pause.ps1`; tych trzech nie uruchamiano.
    location: >-
      tools/check-browserhost-errors.ps1; tools/check-browserhost-tracer.ps1; tools/check-moonlight-return.ps1
    severity: low
---

<intent-contract>

## Intent

**Problem:** Kafelek `web` w `Background` mówi „W tle · wstrzymane”, a nie co jest wstrzymane (R14, DESIGN Stany kafelka). Fakt `playback` niesie tytuł od 7.15, ale Orchestrator go nie używa, a snapshot nie ma takiego pola.

**Approach:** Orchestrator pamięta `title` z ostatniego faktu `playback` i wystawia go w `AppSnapshot.ContentTitle` (AD-16), a Shell składa z niego „W tle · <tytuł>, wstrzymane”. Bez tytułu zostaje linia z epic-home-screen. Maszyna planowania: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`).

## Boundaries & Constraints

**Always:**
- Warunek DW-35 **zachodzi**: długi tytuł musi zostać w jednej linii (komentarz `.tile__line`: „stała wysokość, więc brak tekstu nie przesuwa układu”), więc zmienia się `tokens.css`. Przed tą zmianą idzie jedno `bmad-review` plików `ShellBridge`, `ShellOutbox`, `ShellWindow`, `tokens.css`; wynik w Implementation Notes, poprawki tylko dla `high`, reszta w `deferred`.
- `contentTitle` to pole wymagane i `null` bez tytułu, jak `icon`: ostatnie pole `AppSnapshot`, ze schematem i typem TS (AD-16). Runtime'owa walidacja w `web/shell/src/bridge.ts` też je sprawdza.
- Tytuł to `title` ostatniego faktu, w dowolnym `state` faktu; fakt z `title: null` kasuje poprzedni.
- Snapshot idzie tylko przy zmianie tytułu, więc rytm 30 s nie podnosi `rev`. Fakt nie daje komend i nie zmienia stanu.
- Tytuł ucięty wielokropkiem w jednej linii; `W tle · ` i `, wstrzymane` zawsze widoczne. Układ strony głównej bez zmian.
- Tytuł nie trafia do logu pętli, `measurements.jsonl`, repo, planu ani odpowiedzi. Zrzuty z prawdziwym tytułem zostają w katalogu dowodów poza repo.
- Żywa kontrola czeka na `foreground.lock`, na kafelku 1, i tylko karty `progress-card` (`netflix-live-probes-account-safety`).

**Never:**
- Nowy Event, przekazanie `screen` do Orchestratora, nowe pole `playback`, zmiana strony (`web/page`).
- Tytuł w linii `moonlight` i `native`. Zmiana chipa albo innych stanów kafelka.
- Skracanie tytułu w kodzie po liczbie znaków. `innerHTML`: tytuł pochodzi ze strony, a React go escapuje.
- Oznaczanie ticketu jako `done`, zmiany plików ticketów i `deferred-work.md`.

## I/O & Edge-Case Matrix

| Scenariusz | Stan / wejście | Oczekiwane | Obsługa błędów |
|---|---|---|---|
| Pierwszy tytuł | `Foreground`, fakt z `title: X` | Snapshot z `contentTitle: X`, bez komend, stan bez zmian | Brak |
| Rytm | Drugi fakt z tym samym `X` | `OrchestratorResult.None`, `rev` bez zmian | Brak |
| Inny tytuł | Fakt z `Y` | Snapshot z `Y` | Brak |
| Fakt bez tytułu | `title: null` po `X` | Snapshot z `null`; bez poprzedniego tytułu `None` | Brak |
| Home z `/watch` | `Foreground` → `Background`, `pauseResult` z pozycją | `contentTitle: X` zostaje, linia „W tle · X, wstrzymane” | Brak |
| Fakt w tle | `Background`, np. końcowy `paused` | Tytuł przyjęty | Brak |
| Powrót | `Background` → `Foreground` | Tytuł zostaje | Brak |
| Strona bez `<video>` | `pauseResult {position: null}`, także spóźniony | Tytuł skasowany i snapshot, linia bez tytułu: nic nie jest wstrzymane | Brak |
| Nowa sesja | `PageSessionReady` tej aplikacji, w dowolnym stanie | Tytuł skasowany i snapshot przy zmianie; komenda `pause` w `Background` bez zmian | Bezpieczny kierunek: po reconnekcie na pauzie linia bez tytułu |
| Koniec aplikacji | Wejście w `NotRunning`, `Starting`, `Stopping`, `Failed` | `contentTitle: null` już w snapshocie tego kroku | Brak |
| Późny fakt | `NotRunning`, `Stopping`, `Failed`, nieznany `appId` | `None`, tytuł bez zmian | Brak |
| `Starting` | Fakt w `Starting` | Tytuł przyjęty i zostaje po wejściu w `Foreground` | Brak |
| Adopcja | `Background` bez faktu | `null`, linia bez tytułu | Brak |
| Shell: tytuł | `background`, `web`, `contentTitle: X` | Chip `pause`, kropka, tekst „W tle · X, wstrzymane” | Brak |
| Shell: bez tytułu | `web`, `null` | „W tle · wstrzymane”, bez przecinka | Brak |
| Shell: inny typ | `moonlight`, `native` z tytułem | „W tle · wyciszony” | Brak |
| Shell: inny stan | `foreground`, `failed`, `starting` z tytułem | Linia tego stanu bez tytułu | Brak |
| Shell: znaczniki | `contentTitle` z `<b>` | Tekst, nie element | Brak |
| Shell: długi tytuł | 120 znaków | Jedna linia, wysokość `.tile__meta` taka jak bez tytułu, `, wstrzymane` widoczne | Brak |
| Bridge | Snapshot bez `contentTitle` albo z liczbą | Odrzucony przez `isAppSnapshot` | Jak inne pola |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Contracts/ShellSnapshot.cs:29` -- ostatni parametr `string? ContentTitle`, opis w doc-komentarzu.
- `src/MediaStation.Core/Config/ShellSnapshotFactory.cs:38` -- `null`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs:208,:245,:315` -- gałąź `PagePlaybackReported`, `Snapshot()`, `AppState`. W `AppState`: `ContentTitle` i setter `State`, który kasuje go poza `Foreground` i `Background` (13 miejsc zapisu stanu, jedno miejsce reguły; `Starting` kasuje przy wejściu, a późniejszy fakt zostaje).
- `src/MediaStation.Core/Orchestrator/Orchestrator.ContentTitle.cs` (nowy) -- `OnPagePlayback`, `ForgetContentTitle(appId)` zwraca, czy coś skasował. Wzór: `Orchestrator.TextFocus.cs`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Leave.cs:98,:139` -- `OnPauseAnswered` przy `Position` równym `null` i `OnPageSessionReady`: kasowanie i `result with { Snapshot = Snapshot() }`. `web/page/runtime/pause.ts:100` daje `position: null` bez `<video>`.
- `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs:152,:267` -- bez zmian; snapshot bez zmiany stanu nie daje `appStateChanged`, a wpis `pagePlaybackHandled` nie ma tytułu.
- `web/shell/src/tileView.ts:13,:27,:37` -- `Pick` z `contentTitle`, `TileLine` z opcjonalnym `titled: { lead, title, tail }`; `text` zostaje pełną linią.
- `web/shell/src/Tile.tsx:39-42` -- trzy spany przy `titled`.
- `web/shell/src/tokens.css:410` -- `.tile__titled` (flex, `min-width: 0`), `.tile__title` (`overflow: hidden`, `white-space: nowrap`, `text-overflow: ellipsis`, `min-width: 0`), lead i tail `flex: none`, `white-space: pre`. Wzór ellipsis: `:475-477`.
- `web/shell/src/bridge.ts:42` -- `isAppSnapshot`: `contentTitle` to string albo `null`. `web/shell/src/bridge.test.ts` -- wzór.
- `web/shell/src/tileView.test.ts`, `Tile.test.tsx`, `Placeholder.test.tsx:7` -- fabryki `AppSnapshot` dostają `contentTitle: null`.
- `tests/MediaStation.Core.Tests/ShellSnapshotContractTests.cs:29,:52,:85,:188`, `ShellSnapshotFactoryTests.cs:28` -- JSON i `required`.
- `tests/MediaStation.Core.Tests/OrchestratorPlaybackTests.cs:58-82` -- `Fact_gives_none_in_every_state_of_the_app` i `Fact_changes_no_state` opisują stary kontrakt: przepisać według macierzy. `In(state)` i `AssertNone` zostają. `OrchestratorLoopTests.cs:307` -- dopisać brak tytułu w całym logu.
- `web/contracts/generated` nie jest śledzone: `npm run contracts:export`, `contracts:generate` przed `typecheck`.
- `tools/check-netflix-pause.ps1:1318,:1658` -- krok 3 ma już zrzut `shell.png` po Home na `/watch`. Krok 9c: zrzut `shell-browse.png` po Home na `/browse`.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md:236` (ostatni punkt `playback`), `.memlog.md`, jeśli istnieje -- zdanie „Orchestrator ma jawną gałąź bez skutków” i „Tytuły są tylko w logu” przestają być prawdą.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.App/Shell/ShellBridge*`, `ShellOutbox*`, `ShellWindow*`, `web/shell/src/tokens.css` -- jedno `bmad-review` przed jakąkolwiek zmianą `tokens.css`, wynik w Implementation Notes -- DW-35.
- [x] `src/MediaStation.Core/Contracts/ShellSnapshot.cs`, `Config/ShellSnapshotFactory.cs` -- pole -- Kontrakt przed logiką (AD-16).
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.ContentTitle.cs` (nowy), `Orchestrator.cs`, `Orchestrator.Leave.cs` -- pamięć i kasowanie -- R14.
- [x] `web/shell/src/tileView.ts`, `Tile.tsx`, `tokens.css`, `bridge.ts` -- linia, jedna wysokość, walidacja -- R14, DESIGN.
- [x] `tests/MediaStation.Core.Tests/OrchestratorPlaybackTests.cs`, `ShellSnapshotContractTests.cs`, `ShellSnapshotFactoryTests.cs`, `OrchestratorLoopTests.cs` -- wiersze macierzy C#, schemat, brak tytułu w logu -- `verify`.
- [x] `web/shell/src/tileView.test.ts`, `Tile.test.tsx`, `bridge.test.ts`, `Placeholder.test.tsx` -- wiersze macierzy Shell, reguły ellipsis z `tokens.css` przez `?raw` -- `verify`.
- [x] `tools/check-netflix-pause.ps1` -- zrzut `shell-browse.png` w kroku 9c -- Dowód wizualny.
- [x] `architecture-mediastation.md` -- AD-7 `playback`: tytuł na kafelku, kiedy kasowany, znane ograniczenie -- Spine zgodny z kodem.

**Acceptance Criteria:**
- Given opublikowana aplikacja, Netflix gra z karty `progress-card`, when przychodzi Home, then `shell.png` pokazuje na kafelku „W tle · <tytuł>, wstrzymane” z kropką i chipem „Wstrzymane”, w jednej linii.
- Given Netflix na `/browse` po świeżym starcie, when przychodzi Home, then `shell-browse.png` pokazuje „W tle · wstrzymane”.
- Given zbudowany Shell w Edge headless ze sfałszowanym mostem i snapshotem z tytułem 120 znaków, when strona się renderuje, then zrzut ma jedną linię z wielokropkiem i `, wstrzymane`, a `.tile__meta` ma tę samą wysokość co bez tytułu.
- Given przebieg kontroli, when się kończy, then log aplikacji i `measurements.jsonl` poza wpisem `pagePlayback` nie mają tytułu, a lista problemów `check-netflix-pause.ps1` nie ma nic nowego względem przebiegu sprzed zmiany.

## Implementation Notes

Sondy planowania, ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), 2026-11-01: `MediaStation-PauseMeasure` w stanie `Ready`, `foreground.lock` nie istnieje.

Implementacja: polecenie identyfikacji z AGENTS.md dało ten sam wynik, ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), 2026-11-01.

**`bmad-review` DW-35 (warunek zachodzi), przed zmianą `tokens.css`.** Treść: pełne pliki `ShellBridge.cs`, `ShellOutbox.cs`, `ShellWindow.xaml`, `ShellWindow.xaml.cs`, `tokens.css` na `5472029`, bez diffu. Soczewki: adversarial, edge-case-hunter, verification-gap, wszystkie wykonane w tej sesji jedna po drugiej, bez osobnych subagentów, więc nie są od siebie niezależne. Poziomy dopisane przy triażu, bo soczewki ich nie nadają. **Nic nie dostało `high`, więc przegląd nie zmienił kodu.** Żadnego z poniższych nie odtworzono na żywo: to wnioski z czytania kodu, a odbiór epiki 4 miał 0× `navigationBlocked`, `webViewProcessFailed`.

| # | Soczewka | Miejsce | Znalezisko | Triaż |
|---|---|---|---|---|
| 1 | edge-case | `ShellBridge.cs:51`, `ShellWindow.xaml.cs:59` | `MarkNavigated` działa też przy nawigacji anulowanej przez politykę. Strona zostaje, a `bridge.ts` wysyła `ready` raz, więc każda kolejna Action to `shellActionDropped {notReady}` do restartu. Wyzwalacz: dowolny `navigationBlocked` w głównej ramce, np. plik upuszczony myszą na okno (`AllowExternalDrop` nie jest wyłączone; nie sprawdzono na żywo). | `medium`, deferred |
| 2 | adversarial | `ShellWindow.xaml.cs:106` | `ProcessFailed` tylko loguje: po padnięciu renderera okno zostaje puste, bez `Reload` i bez kodu wyjścia dla `--supervise`. Home nie ma dokąd wrócić. | `medium`, deferred |
| 3 | adversarial | `ShellBridge.cs:106` | `Flush` nie łapie wyjątku `PostWebMessageAsJson`: reszta opróżnionej kolejki przepada, a wyjątek kończy proces przez `DispatcherUnhandledException`. Czy martwy WebView2 faktycznie rzuca, nie sprawdzono. | `low`, deferred |
| 4 | adversarial | `ShellWindow.xaml.cs:91`, `:69` | Nieudane załadowanie shella (np. brak `index.html`) to sam `navigationFailed` z pustym oknem, choć komentarz w `catch` mówi, że brak plików kończy proces. Wpis ma zawsze `ShellUri`. | `low`, deferred |
| 5 | adversarial | `ShellBridge.cs:112` | `snapshotPublished` idzie też przy `_webView == null`, czyli przy flushu przed `Attach`; sam snapshot wraca na `ready`, ale wpis kłamie. Samo `ready` nie ma wpisu, więc #1 i #2 trudno odczytać z logu. | `low`, deferred |
| 6 | adversarial | `tokens.css:84-549` | Plik mówi „tu tylko odbicie tokenów”, a ponad 80% to style komponentów. | `low`, deferred |
| 7 | adversarial | `tokens.css:192,:204,:534` i inne | Ok. 60 wartości wpisanych na stałe, część powiela token (`.appmenu__item` 26 px to `--body-size`). Nic nie porównuje tokenów z frontmatterem `DESIGN.md`. | `low`, deferred |
| 8 | adversarial | `tokens.css:398,:409` | `.tile__name` bez ucięcia, a długi `title` z `apps.json` zawija się i przesuwa linię. Komentarz „stała wysokość” nad `min-height` jest nieścisły. Ten wpis rozwiązuje to tylko dla linii z tytułem treści. | `low`, deferred |
| 9 | adversarial | `ShellOutbox.cs:40,:72` | Kolejka Actions rośnie bez limitu przy zawieszonym wątku UI, a wyjątek z `BeginInvoke` zostawiłby `_actionFlushScheduled` na `true`. Oba tylko przy zawieszeniu albo zamykaniu, a przeterminowane Actions i tak odpadają. | `low`, odrzucone: bez realnego skutku |
| 10 | adversarial | `ShellBridge.cs:93` | Odpowiedź na `ready` nie zabiera oczekującego snapshotu, więc ten sam `rev` może pójść dwa razy. `bridge.ts` przepuszcza równy `rev`, a `seq` fokusu działa raz. | `low`, odrzucone: nieszkodliwe |
| 11 | edge-case | `ShellBridge.cs:90` | `switch` po `ShellMessage` bez `default`: nowy podtyp zginąłby po cichu. | `low`, odrzucone: typ zamknięty, jeden autor |
| 12 | adversarial | `ShellWindow.xaml.cs:17` | Pole statyczne `_policy` obok `ShellUri`: niespójna nazwa. | `low`, odrzucone: kosmetyka |
| 13 | verification-gap | `ShellBridge.cs:51` | Konsument: strona po zablokowanej nawigacji. Regresja: #1. Dowód: `ShellOutboxTests.cs:86` sprawdza sam `MarkNavigated`, a `ShellBridge` w testach występuje tylko w `CompositionRootStartupOrderTests.cs:35` (grep `MarkNavigated`, `ShellBridge` w `tests/`). | razem z #1 |
| 14 | verification-gap | `tokens.css` | Do tego wpisu żaden test nie czytał tego pliku (grep `tokens.css`, `?raw` w `web/`: tylko import w `main.tsx`). Ten wpis dodaje pierwsze asercje, tylko dla swoich reguł. | razem z #7 |

`bmad-review` przy starcie zgłosił, że obok niego nie ma rekordu modułu `bmod-core-tools`, i proponuje `npx skills add bmad-code-org/BMAD-METHOD --skill bmod-core-tools`; nie instalowano, przegląd działa bez tego.

## Plan Change Log

Odstępstwa od Code Map, wszystkie w trakcie implementacji 2026-11-01:

- **`tools/check-netflix-pause.ps1`, `Save-Evidence`: zrzut w fizycznych pikselach.** Plan zakładał, że `shell.png` wystarczy. Pierwszy przebieg pokazał lewą górną ćwiartkę ekranu bez linii kafelka: proces bez świadomości DPI na ekranie 200% dostaje 1920x1080 z 3840x2160. Bez tego kryteria 1 i 2 nie dałyby się sprawdzić. Kontekst DPI zmienia się tylko na czas zrzutu, więc reszta skryptu liczy jak wcześniej. Dotyczy wszystkich zrzutów tej kontroli, a inne skrypty `check-*` mogą mieć tę samą wadę (nie sprawdzano).
- **`tools/check-netflix-pause.ps1`, krok 9c: 3 s przed Home.** Pierwszy przebieg po zmianie dał FAIL `log: pauseResolved timeout x2, expected 1`, nowy względem przebiegu odniesienia. Log: Home 2,7 s po `pageHello` i 1,2 s po `pageScreen {browse}`, a `pagePauseResult` 1,09 s po Home, przy limicie 500 ms. Krok 9d ma to samo opóźnienie z tego samego powodu. Przyczyna leży przed nowym zrzutem i nie dotyczy tytułu, ale to wniosek z jednej próbki: bez opóźnienia nie powtarzano przebiegu, żeby potwierdzić, że to wyłącznie czas.
- **`web/vitest.config.ts`: `css: { include: [/tokens\.css/] }`.** Vitest domyślnie podaje każdy CSS jako pusty, także z `?raw`, więc test reguł czytałby pusty tekst.
- **`web/shell/src/focus.test.ts`.** Czwarta fabryka `AppSnapshot`, poza listą planu; wymaga jej `typecheck`.
- **`src/MediaStation.Core/Contracts/Messages.cs`, doc-komentarz `PagePlaybackReported`, i AD-16 w `architecture-mediastation.md` (lista pól view-modelu).** Oba były nieprawdziwe po tym wpisie.

Po przeglądzie implementacji, 2026-11-01:

- **Dokumenty.** Komentarz `OnPlayback` w `BrowserHost.PageMessages.cs`; wiersz Background w `DESIGN.md` (tytuł dostarczony, linia bez tytułu także po skasowaniu, wielokropek tylko na tytule); AD-7 i `.memlog.md` nazywają wybudzenie z Modern Standby i wyjście na `/browse` z podglądem.
- **`OrchestratorPlaybackTests.cs`.** Nowy `Wake_in_the_background_forgets_the_title_on_session_ready_and_still_sends_pause`. Izolacja na dwóch żywych aplikacjach z różnymi tytułami. Teoria o stanie rozdzielona: `Fact_in_a_live_state_gives_no_commands_and_keeps_the_state` i `Late_fact_leaves_the_next_step_identical`, która wraca do porównania snapshotu następnego kroku.
- **`tools/check-netflix-pause.ps1`, krok 10.** `Get-TitleLeakProblems` bierze tytuły z wpisów `pagePlayback` i zgłasza każdy inny wpis, którego `data` je zawiera, bez wypisywania tytułu; 6 przypadków `-SelfTest`. Działa w każdym przebiegu, ale jeszcze nie na żywym: dowód kryterium 4 w Wynikach to nadal skan ręczny przebiegu 2.
- **`tools/check-shell-long-title.ps1` (nowy).** Dowód kryterium 3 jako kontrola w repo: `web/shell/dist`, Edge headless, fałszywy most przez CDP, tytuł syntetyczny, kod 0 albo 1.

## Review Triage Log

### 2026-11-01 — Review pass
- verdicts: 35 findings — high 0, medium 2, low 25, false 3, maybe-false 5
- findings:
  - `[low]` `[patch]` Blind: tytuł znika po każdym wybudzeniu na pauzie, a dokumenty mówią tylko o reconnekcie — potwierdzone, `BrowserHost.Reconnect.cs:129` zgłasza `PageSessionReady` na tym samym dokumencie. Zachowanie wynika z wiersza „Nowa sesja” macierzy; AD-7 i `.memlog.md` nazywają teraz wybudzenie, a nowy test to `Wake_in_the_background_forgets_the_title_on_session_ready_and_still_sends_pause`.
  - `[medium]` `[defer]` Blind: wyjście na `/browse` z podglądem zostawia tytuł na głównej ścieżce pilota — potwierdzone w kodzie, nie na żywo. Ticket definiuje pole jako ostatni fakt, a poprawka wymaga nowego sygnału; wpis w `deferred`, sprawdzenie w odbiorze. AD-7 i `.memlog.md` poprawione, bo zawyżały skutek.
  - `[low]` `[reject]` Blind: `shell-browse.png` nie wykryje braku kasowania, bo krok 9c startuje bez tytułu — prawda. Kasowanie pilnują testy Orchestratora i mutanty, a dowód na żywo wymagałby dodatkowego odtwarzania na prawdziwym koncie; ryzyko w Auto Run Result.
  - `[low]` `[reject]` Blind: `paused:false`, `Timeout` i `Dropped` zostawiają tytuł przy grającym wideo — prawda, ale rzadkie, a linia bez tytułu też mówi „wstrzymane”. Poprawka to dodatkowa gałąź.
  - `[maybe-false]` `[reject]` Blind: fakt starego dokumentu po `PageSessionReady` przywraca tytuł — rozstrzygnąłby fakt widziany po `hello` nowego dokumentu; pomiar AD-7 pokazał, że `pagehide` przy nowym dokumencie w ogóle nie dochodzi. Jeśli prawda, tylko `low`.
  - `[low]` `[patch]` Blind: komentarz `BrowserHost.PageMessages.cs:175` nazywa log jedynym miejscem z tytułem — poprawiony.
  - `[low]` `[patch]` Blind: `DESIGN.md` mówi o tytule w czasie przyszłym i nie ma reguły wielokropka — wiersz Background poprawiony.
  - `[low]` `[patch]` Blind: dowody kryteriów 3 i 4 są jednorazowe — nowy `tools/check-shell-long-title.ps1` i `Get-TitleLeakProblems` w kroku 10.
  - `[low]` `[defer]` Blind: 3 s przerwy w 9c ukrywa późną odpowiedź na `pause`, bez śladu — zachowanie sprzed tej zmiany, a shell nie czeka (AD-14); wpis w `deferred`.
  - `[low]` `[defer]` Blind: poprawka DPI tylko w jednej kontroli — grep potwierdza trzy skrypty bez niej; wada sprzed tej zmiany, wpis w `deferred`.
  - `[low]` `[patch]` Blind: `Fact_of_another_app_does_not_touch_this_tile` nie sprawdza izolacji — test ma teraz dwie żywe aplikacje z różnymi tytułami.
  - `[low]` `[patch]` Blind: `Fact_gives_no_commands_and_changes_no_state` pomija stan w późnych stanach — podział na `Fact_in_a_live_state_gives_no_commands_and_keeps_the_state` i `Late_fact_leaves_the_next_step_identical`.
  - `[low]` `[reject]` Blind: brak górnej granicy długości tytułu — prawda, ale tytuły pochodzą z modelu Netflixa, a Shell ucina je w CSS. Limit w hoście to nowa reguła bez pokazanego przypadku.
  - `[low]` `[reject]` Edge: Home w ciągu 1 s od wyjścia z `/watch`, potem końcowy `paused` przywraca tytuł — kod na to pozwala, ale okno ma ok. 1 s, a poprawka to nowa flaga stanu.
  - `[maybe-false]` `[reject]` Edge: fakt starego dokumentu po `hello` — ten sam wniosek co wiersz Blind.
  - `[maybe-false]` `[reject]` Edge: `position: null` przy `<video>` z nieskończonym `currentTime` kasuje tytuł — rozstrzygnąłby taki `<video>` zaobserwowany na stronie; guard w `pause.ts:102` jest obronny. Jeśli prawda, tylko `low`, w bezpiecznym kierunku.
  - `[low]` `[patch]` Edge: ten sam komentarz `BrowserHost.PageMessages.cs:175` — poprawka jak w wierszu Blind.
  - `[low]` `[patch]` Verification (gap): układ długiego tytułu bez powtarzalnej kontroli — nowy `tools/check-shell-long-title.ps1`: PASS na zbudowanym Shellu i kod 1 na kopii bez reguł CSS.
  - `[low]` `[patch]` Verification (gap): brak powtarzalnego skanu tytułu w logu — `Get-TitleLeakProblems` w kroku 10 i 6 przypadków `-SelfTest`; pierwszy przebieg na żywo bez problemów.
  - `[low]` `[reject]` Verification (other): późny `paused` po `position: null` — ten sam wniosek co wiersz Edge.
  - `[low]` `[reject]` Intent: pole to nie dosłownie ostatni fakt, bo `PageSessionReady` je kasuje — decyzja kontraktu planu, w bezpiecznym kierunku R14 („bez znanego tytułu”).
  - `[medium]` `[defer]` Intent: podgląd na `/browse` zostawia tytuł — ten sam wpis co wiersz Blind.
  - `[low]` `[reject]` Intent: `ended` i `error` dają „wstrzymane” z tytułem — ticket mówi o ostatnim fakcie, a linia bez tytułu byłaby równie nieścisła.
  - `[maybe-false]` `[reject]` Intent: fakt starego dokumentu — ten sam wniosek co wiersz Blind.
  - `[low]` `[reject]` Intent: kasowanie sprawdzone tylko jednostkowo — ten sam wniosek co wiersz o `shell-browse.png`.
  - `[false]` `[reject]` Intent: droga host → Orchestrator bez nowego testu — `BrowserHostTests.Playback.cs:190,:210` pilnuje Eventu, a żywy przebieg pokazał tytuł na kafelku.
  - `[low]` `[reject]` Intent: brak testu łańcucha most → `Placeholder` → `Tile` — ogniwa mają testy, a całość pokazuje `shell.png`.
  - `[low]` `[patch]` Intent: dowód układu jednorazowy — ta sama poprawka co wiersz Verification.
  - `[low]` `[reject]` Intent: widoczny kafelek sprawdza tylko człowiek na zrzucie — zrzuty obejrzane; odczyt tekstu z okna WebView2 to nowy mechanizm kontroli.
  - `[false]` `[reject]` Intent: DW-35 bez przeglądu diffu — wpis i ticket mówią o `bmad-review` tych plików, a przegląd objął całe pliki, więc także przyrost.
  - `[low]` `[reject]` Intent: soczewki DW-35 nie były niezależne — prawda i zapisane w Implementation Notes; powtórka nic by nie zmieniła w tym tickecie, a główne wnioski są w `deferred`.
  - `[low]` `[reject]` Intent: DW-35 zostaje `open` w ledgerze — plan zabrania zmian `deferred-work.md`, a ticket wymaga zapisu w planie; zamknięcie należy do sweepu.
  - `[maybe-false]` `[reject]` Intent: kolejności „przed zmianą” nie widać w diffie — rozstrzygnąłby zapis sesji implementacji; jeśli prawda, tylko `low`, bo wnioski przeglądu nie zależą od kolejności.
  - `[false]` `[reject]` Intent: `npm test` biegnie z `web/`, a nie z `web/shell` — `web/shell` nie ma `package.json`, a `vitest.config.ts` obejmuje `shell/src`, więc to te same testy.
  - `[low]` `[reject]` Intent: zmiany spoza intencji (`Save-Evidence`, przerwa w 9c, `vitest.config.ts`, `Messages.cs`) — każda potrzebna do dowodu albo zgodności i zapisana w Plan Change Log.

Poprawki: 7 pozycji po grupowaniu, wszystkie `low` (10 wierszy). Odroczone: 3 wpisy (4 wiersze). Odrzucone: 21 wierszy.

## Design Notes

**Dlaczego kasowanie, skoro ticket mówi „ostatni fakt”.** Linia ma nazywać wstrzymaną treść. Strona nie wysyła faktu przy wyjściu z `/watch` na nowy dokument, a przy wyjściu w tym samym dokumencie końcowy `paused` niesie ten sam tytuł (AD-7, pomiar 7.15). Bez kasowania Home na `/browse` mówiłby „W tle · X, wstrzymane”, gdy nic nie jest wstrzymane. Dwa istniejące sygnały wystarczają, bez nowego kontraktu: `PageSessionReady` (nowy dokument albo reconnect) i `pauseResult.position: null` (brak `<video>`).

**Znane ograniczenie.** Wyjście z `/watch` w tym samym dokumencie na `/browse` z podglądem `<video>` daje pozycję, więc tytuł zostaje. Reconnect na tym samym dokumencie, gdy treść już stoi na pauzie, kasuje tytuł, a nowy fakt nie przychodzi: linia wraca do wersji bez tytułu. `ended` i `error` niosą tytuł jak każdy fakt, bo ticket mówi o ostatnim fakcie, a linia bez tytułu byłaby równie nieścisła. Pełne rozróżnienie wymagałoby przekazania `screen` do Orchestratora, a tego AD-7 zakazuje.

**Dlaczego trzy spany, a nie wielokropek na całej linii.** Przy 26 px i 544 px mieści się ok. 41 znaków, a „W tle · ” i „, wstrzymane” zabierają 19, więc tytuły powyżej ok. 22 znaków są zwykłe. Wielokropek na całości uciąłby `wstrzymane`.

## Verification

Przed pierwszym uruchomieniem: polecenie identyfikacji z AGENTS.md; wynik w planie.

**Commands:**
- `cd web; npm ci; npm run contracts:export; npm run contracts:generate` -- expected: exit 0.
- `cd web; npm run typecheck; npm test; npm run build:shell; npm run build:page` -- expected: exit 0.
- `dotnet build MediaStation.slnx -c Release` -- expected: exit 0, 0 ostrzeżeń.
- `dotnet test MediaStation.slnx -c Release` -- expected: exit 0, 0 pominiętych.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` -- expected: exit 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1 -SelfTest` -- expected: exit 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1` -- expected: exit 0; kod 2 tylko z zapisanym powodem „nie dotyczy”. Porównać listę problemów, nie sam kod.

**Manual checks (if no CLI):**
- Mutanty, każdy plik przywrócony: (1) fakt nie zapisuje tytułu; (2) snapshot przy każdym fakcie; (3) bez kasowania w setterze `State`; (4) bez kasowania przy `position: null`; (5) bez kasowania przy `PageSessionReady`; (6) tytuł także w linii `moonlight`; (7) `bridge.ts` bez sprawdzenia `contentTitle`. Każdy oblewa właściwy test.
- Obejrzeć `shell.png`, `shell-browse.png` i zrzut długiego tytułu; ścieżki bez tytułów w planie. Pilot i TV: odbiór epiki na UM760.

**Wyniki (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-01, Edge 156).** Przed żywymi kontrolami `foreground.lock` nie istniał, a `MediaStation-PauseMeasure` było w stanie `Ready`. Dowody leżą w `%LOCALAPPDATA%\MediaStation\logs`.

| Polecenie | Wynik |
|---|---|
| `npm ci`, `contracts:export`, `contracts:generate` | kod 0; `shell-snapshot.ts` ma `contentTitle: string \| null` |
| `npm run typecheck`, `npm test`, `build:shell`, `build:page` | kod 0; 1502 testy w 38 plikach |
| `dotnet build MediaStation.slnx -c Release` | kod 0, 0 ostrzeżeń |
| `dotnet test MediaStation.slnx -c Release` | kod 0, 2415 testów, 0 pominiętych |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0 |
| `check-netflix-pause.ps1 -SelfTest` | kod 0, 117 przypadków; po przeglądzie 123 |
| `check-shell-long-title.ps1 -SelfTest` | kod 0, 16 przypadków |
| `check-shell-long-title.ps1` | kod 0, PASS, `shell-long-title-evidence-20261101-130549`: `.tile__meta` 74,80 px w obu kafelkach, tytuł `clientWidth` 309 przy `scrollWidth` 1308 |
| `check-netflix-pause.ps1`, przebieg 1 | kod 1, `netflix-pause-evidence-20261101-123834`: `pauseResolved timeout x2` (Plan Change Log); zrzuty obcięte do ćwiartki |
| `check-netflix-pause.ps1`, przebieg 2, po obu poprawkach skryptu | kod 0, PASS, `netflix-pause-evidence-20261101-124511`, kafelek 1, lista problemów pusta jak w odniesieniu `netflix-pause-evidence-20261101-103702` (sprzed zmiany) |

Pierwszy przebieg użył publikacji zbudowanej po przywróceniu mutantów, tak samo drugi; końcowa publikacja powstała z tego samego kodu produktu. PASS to jeden przebieg na końcowym skrypcie, nie dwa z rzędu.

**Kryteria akceptacji:**

- Kryterium 1: `shell.png` z przebiegu 2 pokazuje linię z tytułem, kropkę i chip „Wstrzymane”, w jednej linii. Obejrzane.
- Kryterium 2: `shell-browse.png` z przebiegu 2 pokazuje „W tle · wstrzymane”. Obejrzane.
- Kryterium 3: `tools/check-shell-long-title.ps1`, dowód w `shell-long-title-evidence-20261101-130549\long-title.png`, zbudowany Shell w Edge headless ze sfałszowanym mostem, tytuł syntetyczny, 120 znaków. Jedna linia z wielokropkiem i `, wstrzymane`; pomiary w tabeli wyżej. Sterownik poza repo z wcześniejszego dowodu (`shell-long-title-evidence-20261101-123830`) sprawdził też, że tytuł z `<b>` to tekst, 0 elementów `b`.
- Kryterium 4: skan przebiegu 2, 372 wpisy logu: tytuł tylko w 20 wpisach `pagePlayback`, 0 w innych, 0 linii w `measurements.jsonl`. Przebieg 1 tak samo. Lista problemów jak wyżej.

**Mutanty, każdy plik przywrócony (`sha1sum` po przebiegu zgodny):**

| # | Mutant | Oblewa |
|---|---|---|
| 1 | fakt nie zapisuje tytułu | 16 testów, m.in. `Fact_while_starting_is_taken_and_stays_after_the_window_comes` |
| 2 | snapshot przy każdym fakcie | `The_rhythm_with_the_same_title_gives_none_and_does_not_raise_rev`, `Fact_without_a_title_and_without_a_previous_one_gives_none` |
| 3 | bez kasowania w setterze `State` | `Close_`, `Failure_`, `Process_exit_forgets_the_title_in_the_snapshot_of_that_step`, `Restart_stays_without_the_old_title_until_a_new_fact` |
| 4 | bez kasowania przy `position: null` | `Pause_answer_without_a_position_forgets_the_title_and_still_releases_the_leave`, `Late_pause_answer_without_a_position_forgets_the_title_too` |
| 5 | bez kasowania przy `PageSessionReady` | `New_session_in_the_foreground_`, `New_session_in_the_background_` |
| 6 | tytuł także w linii `moonlight` | 4 testy w `Tile.test.tsx` i `tileView.test.ts` |
| 7 | `bridge.ts` bez sprawdzenia `contentTitle` | `przyjmuje snapshot z contentTitle (string albo null)…` |

**Nie dotyczy tego przebiegu.** Pilot i prawdziwy TV: odbiór epiki na UM760. Kontrola nie wywołuje na żywo: `pauseResult {position: null}` po wyjściu z `/watch`, reconnectu na pauzie ani znanych ograniczeń z Design Notes; to pokrywają testy Orchestratora, a nie dowód na Netflixie.

**Weryfikacja koordynatora po poprawkach przeglądu (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-01, końcowy kod).** `foreground.lock` nie istniał przed żywymi kontrolami, a `MediaStation-PauseMeasure` było w stanie `Ready`.

| Polecenie | Wynik |
|---|---|
| `npm ci`, `contracts:export`, `contracts:generate` | kod 0 |
| `npm run typecheck`, `npm test`, `build:shell`, `build:page` | kod 0; 38 plików, 1502 testy |
| `dotnet build MediaStation.slnx -c Release` | kod 0, 0 ostrzeżeń, 0 błędów |
| `dotnet test MediaStation.slnx -c Release --no-build` | kod 0; 2416 przechodzi, 0 pominiętych |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0 |
| `check-netflix-pause.ps1 -SelfTest` | kod 0, 123 przypadki |
| `check-shell-long-title.ps1 -SelfTest` | kod 0, 16 przypadków |
| `check-shell-long-title.ps1` | kod 0, PASS, `shell-long-title-evidence-20261101-130825` |
| `check-netflix-pause.ps1` | kod 0, PASS, `netflix-pause-evidence-20261101-130833`, `problems` puste, jak w odniesieniu sprzed zmiany |

**Zrzuty obejrzane w tym przebiegu:** `shell.png` (kropka, „W tle · <tytuł>, wstrzymane” w jednej linii, chip „Wstrzymane”), `shell-browse.png` („W tle · wstrzymane”) i `long-title.png` (jedna linia, wielokropek, `, wstrzymane` widoczne, drugi kafelek bez tytułu). Przy wielokropku jest mały odstęp przed przecinkiem: kosmetyka, bez poprawki.

**Skan tytułu.** Pierwszy żywy przebieg `Get-TitleLeakProblems` bez problemów. Osobny skan dziennego logu: tytuł tylko w 450 wpisach `pagePlayback`; 0 trafień w `measurements.jsonl` i w diffie.

**Macierz.** Każdy wiersz ma test, który przeszedł w powyższych przebiegach, w `OrchestratorPlaybackTests.cs`, `ShellSnapshotContractTests.cs`, `tileView.test.ts`, `Tile.test.tsx` i `bridge.test.ts`. Wiersz „długi tytuł” ma też `check-shell-long-title.ps1`, bo testy Vitest nie liczą układu.

## Auto Run Result

Status: built. Maszyna: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`). Ticket nie jest oznaczony jako `done`: robi to orkiestrator.

**Podsumowanie.** Kafelek `web` w `Background` pokazuje „W tle · <tytuł>, wstrzymane”, a bez tytułu „W tle · wstrzymane”. `AppSnapshot` ma nowe wymagane pole `contentTitle`, które Orchestrator bierze z ostatniego faktu `playback`. Kasują je: fakt bez tytułu, `PageSessionReady`, `pauseResult {position: null}` i wejście w stan inny niż `Foreground` i `Background`. Długi tytuł ucina wielokropek, a linia zostaje jedna. **Warunek DW-35 zaszedł**, bo zmienia się `tokens.css`; przegląd poszedł przed tą zmianą, a jego wyniki są w Implementation Notes i `deferred`.

**Zmienione pliki.**
- `src/MediaStation.Core/Contracts/ShellSnapshot.cs`, `Config/ShellSnapshotFactory.cs`, `Contracts/Messages.cs` -- pole i opis faktu.
- `src/MediaStation.Core/Orchestrator/Orchestrator.ContentTitle.cs` (nowy), `Orchestrator.cs`, `Orchestrator.Leave.cs` -- pamięć i kasowanie tytułu.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs` -- komentarz o miejscach z tytułem.
- `web/shell/src/tileView.ts`, `Tile.tsx`, `tokens.css`, `bridge.ts` -- linia, wielokropek, walidacja.
- `web/vitest.config.ts` -- CSS czytelny dla testu przez `?raw`.
- `tests/MediaStation.Core.Tests/OrchestratorPlaybackTests.cs`, `OrchestratorLoopTests.cs`, `ShellSnapshotContractTests.cs`, `ShellSnapshotFactoryTests.cs` -- macierz, kontrakt, brak tytułu w logu.
- `web/shell/src/tileView.test.ts`, `Tile.test.tsx`, `bridge.test.ts`, `Placeholder.test.tsx`, `focus.test.ts` -- linia z tytułem i bez niego, fabryki.
- `tools/check-netflix-pause.ps1` -- zrzut `shell-browse.png`, zrzuty w pikselach fizycznych, przerwa w 9c, skan tytułu.
- `tools/check-shell-long-title.ps1` (nowy) -- powtarzalna kontrola układu długiego tytułu.
- `architecture-mediastation.md`, `.memlog.md`, `ux-mediastation/DESIGN.md` -- AD-7, AD-16, wiersz Background.

**Przegląd.** 35 uwag z czterech soczewek: 0 high, 2 medium, 25 low, 3 false, 5 maybe-false.

Poprawione: 7 pozycji po grupowaniu, wszystkie `low`:
- wybudzenie nazwane w AD-7 i test tej ścieżki;
- komentarz w `BrowserHost.PageMessages.cs`;
- wiersz w `DESIGN.md`;
- kontrola długiego tytułu;
- skan tytułu w logu;
- test izolacji aplikacji;
- test późnych stanów.

Odroczone: 3 wpisy w `deferred`: podgląd na `/browse` (`medium`), późna odpowiedź na `pause` po starcie dokumentu i DPI w innych kontrolach (oba `low`).

Odrzucone: 21 wierszy, każdy z powodem w Review Triage Log:
- `shell-browse.png` nie wykrywa braku kasowania, 2 wiersze: pilnują testy, a dowód wymaga odtwarzania na koncie.
- Niepotwierdzona pauza zostawia tytuł: rzadkie, a linia bez tytułu też mówi „wstrzymane”.
- Fakt starego dokumentu, 3 wiersze: niepokazane, a pomiar AD-7 przeczy; najwyżej `low`.
- Brak limitu długości tytułu: bez pokazanego przypadku, a Shell ucina w CSS.
- Późny `paused` po `position: null`, 2 wiersze: okno ok. 1 s, a poprawka to nowa flaga.
- `position: null` przy `<video>`: niepokazane, kierunek bezpieczny.
- Pole to nie dosłownie ostatni fakt: decyzja kontraktu planu.
- `ended` i `error` z tytułem: ticket mówi o ostatnim fakcie.
- Droga host → Orchestrator: fałszywe, jest test i żywy dowód.
- Łańcuch most → `Tile`: ogniwa mają testy, a całość pokazuje zrzut.
- Kafelek oceniany na zrzucie: odczyt z WebView2 to nowy mechanizm.
- DW-35 bez diffu: fałszywe, przegląd objął całe pliki.
- Soczewki DW-35 zależne: zapisane, powtórka nic tu nie zmienia.
- DW-35 `open` w ledgerze: zamknięcie należy do sweepu.
- Kolejność „przed zmianą” niewidoczna w diffie: najwyżej `low`.
- `npm test` z `web/`: fałszywe, te same testy.
- Zmiany spoza intencji: potrzebne i zapisane w Plan Change Log.

**Rekomendacja kolejnego przeglądu: nie.** Pierwszy przebieg, poprawione pozycje: 0 high, 0 medium, 7 low.

**Weryfikacja.** Tabela koordynatora wyżej, wszystkie polecenia z kodem 0 na końcowym drzewie. Mutanty planu biegły przed poprawkami przeglądu; poprawki objęły testy, narzędzia, dokumenty i komentarz, bez logiki produktu.

**Ryzyka, które zostają.**
- Po `/watch`, Back i Home na `/browse` z podglądem kafelek może nazwać treść, która nie jest wstrzymana. Decyzja o nowym sygnale należy do użytkownika (`deferred`).
- Po Home na pauzie, uśpieniu i wybudzeniu linia nie ma tytułu. To bezpieczny kierunek, ale zwykła ścieżka na TV.
- Na żywym Netflixie nie wywołano `position: null` po wyjściu z `/watch` ani reconnectu na pauzie: mają tylko testy Orchestratora, a `shell-browse.png` startuje bez tytułu.
- Przerwa 3 s w kroku 9c opiera się na jednej próbce; bez niej nie powtórzono przebiegu. PASS kontroli pauzy to dwa przebiegi na kodzie produktu z tą przerwą, a pierwszy przebieg bez niej oblał `pauseResolved timeout x2`.
- Skan tytułu dopasowuje podciągi, więc bardzo krótki tytuł może dać fałszywy Problem.
- Kontrole grały treść na prawdziwym koncie, na kafelku 1, w trzech pełnych przebiegach. Krok 9 każdego przebiegu pilnuje powrotu na pozycję startową z tolerancją 5 s, ale kroki po nim mogły ją jeszcze przesunąć; stanu konta po przebiegach nie porównywano osobno.
- Przegląd DW-35 zostawił dwa wnioski `medium` o moście shella (zablokowana nawigacja, padnięcie WebView2), oba niesprawdzone na żywo.
- Pilot i prawdziwy TV: odbiór całej epiki na UM760.
