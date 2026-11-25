---
title: 'Foreground TextSink: jedna kolejka SendInput z odstępem i wiedzą o zmianie okna celu'
type: 'feature'
ticket: '9'
created: '2026-11-25'
status: 'built'
baseline_revision: 'a1d44ca351352a3755caffbfae44815b23c5cc47'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: true
context: []
warnings: ['oversized']
deferred:
  - summary: >-
      A run that ends early (abort or not-applicable) after F3 leaves the marker unsaved in the Notepad tab of the check, which may keep Notepad alive after CloseMainWindow, so the next run exits 2 with 'Notepad already running'.
    evidence: |-
      Maybe-false: the packaged Notepad may restore its tabs without a save prompt and close on its window message. What would settle it: abort a run after F3 on UM760 and see whether Notepad is gone after the finally block.
    location: >-
      tools/check-osk-netflix/foreground.ps1 (finally block)
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Problem:** Dwa wątki wołają `SendInput` niezależnie (`key-injection` z `KeyInjectionPump` i `foreground-text` z `ForegroundTextSink`), więc `SendKey` Orchestratora i znak OSK idą w dowolnej kolejności i bliżej niż 10 ms (DW-247, DW-251), a każda pompa czeka w `Dispose` do 10 s bez wpisu. Bramka `GA_ROOT` porównuje okno na wierzchu z uchwytem z `ShowOsk.target`, ale port nie wie, czy ten uchwyt nazywa jeszcze to samo okno co przy pokazaniu (DW-250: znak po zmianie okna nie może trafić do nowego okna i stać się skrótem).

**Approach:** Jedna kolejka FIFO z jednym wątkiem `input-injection` i odstępem `MinGap` między dowolnymi dwoma `SendInput`; `KeyInjectionPump` i `ForegroundTextSink` zostają adapterami swoich portów i tylko do niej kolejkują, a porównanie `GA_ROOT` stoi dalej tuż przed `SendInput` znaku na tym wątku. Jedno czekanie w `Dispose` kolejki (10 s) z `warn` przy przekroczeniu. Port OSK zapamiętuje przy pokazaniu celu `foreground(hwnd)` tożsamość okna (proces i wątek właściciela) i nie podaje sinkowi znaku ani „Usuń”, gdy uchwyt nazywa już inne okno; port `IForegroundTextSink` bez zmian.

## Boundaries & Constraints

**Always:** Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series; komenda z AGENTS.md, 2026-11-25, Plan 10.9). Kolejność wysyłek to kolejność wywołań `Enqueue` niezależnie od producenta; odstęp liczony od poprzedniego rzeczywistego `SendInput` (pozycja odrzucona bramką go nie restartuje) i czekany przed porównaniem `GA_ROOT`, nigdy między porównaniem a wysyłką (AD-9). Wpisy logu bez tekstu i bez klawisza (AD-9, AD-13); istniejące wpisy `keyInjection`, `keyInjectionFailed {cmdId}`, `foregroundTextSent {op}`, `textInsertDropped {reason}` bez zmian kształtu. Wyjątek delegata kosztuje tylko swoją pozycję i nie zabija wątku (AD-4). Zapisy w Notes, DW i AD po polsku, z datą i `(auto)`, „ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)”; poprawka AD-9 według reguły „Zmiana AD w budowie” (znacznik `[ticket 10.9]`, wpis `event` w `.memlog.md`). Nowe DW od DW-312 (sprawdzić rejestr). Żywa kontrola pisze tylko do własnego pliku Notatnika uruchomionego przez produkt z kafelka, a obce okno to okno kontroli, nie aplikacji osoby.

**Never:** Zmiana portu Core `IForegroundTextSink` ani `IKeyInjectionPort` (`showId` w pozycjach to DW-249, Winston); nowy wyzwalacz zamknięcia OSK, ponowne ustalanie celu z `AppWindowAttached` albo sygnał w panelu przy zmianie okna (DW-250 część UX: zmienia AD-9 i należy do Winstona); przeniesienie `Win32WindowApi.SimulateAlt` do kolejki (synchroniczne odblokowanie foreground na wątku WindowManagera, DW-306); zmiana `DefaultMinGap` (10 ms, wynik 10.8); scalanie sąsiednich `TypeText`; zmiana `merge_checks`; `hitl = true`; kopiowanie bloków z `tools/check-native-tracer.ps1` do innej kontroli; klawisz do Notatnika osoby, `taskkill` Notatnika; zmiana statusu wpisu 9 w `tickets.toml` (Ticket lead).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Dwa producenty naprzemiennie | `SendKey` z wątku A i `TypeText` z wątku B w znanej kolejności wywołań | `SendInput` w kolejności wywołań, wszystkie z wątku `input-injection`, kolejne co najmniej `MinGap` od siebie | brak |
| Okno celu na wierzchu | OSK `foreground(hwnd)` nad Notatnikiem, tożsamość jak przy pokazaniu | znak i „Usuń” w kolejności; `info foregroundTextSent {op}` na wywołanie | brak |
| Inne okno aplikacji na wierzchu | okno najwyższego poziomu tego samego procesu (np. „Zapisz jako”) | nic nie wysłane; `warn textInsertDropped {reason: foregroundMismatch}`; OSK zostaje otwarta | następna pozycja idzie dalej |
| Obce okno na wierzchu, klik w panel | okno kontroli na wierzchu, klik w klawisz OSK | zero znaków w obcym oknie i w Notatniku; `foregroundMismatch` | jak wyżej |
| Uchwyt nazywa inne okno | właściciel (proces, wątek) uchwytu inny niż przy pokazaniu albo okno zniknęło (właściciel 0) | sink nie jest wołany; `warn oskTextDropped {showId, reason: targetChanged}` | odczyt tożsamości rzucił: traktowany jak zmiana |
| Okno znikło przed pokazaniem | właściciel 0 przy `ShowOsk` | każdy znak i „Usuń” tego pokazania: `targetChanged` | brak |
| Producent zamknięty | `Dispose` pompy albo sinka przy pozycjach w kolejce | jego pozycje porzucone bez wysyłki i bez wpisu; pozycje drugiego idą dalej do `Dispose` kolejki | wywołanie po `Dispose` to no-op |
| Zawieszone `SendInput` przy wyjściu | delegat blokuje dłużej niż budżet | `Dispose` kolejki wraca po budżecie (domyślnie 10 s, jeden dla obu producentów); jeden `warn inputInjectionShutdownTimedOut {timeoutMs}` | normalne wyjście: brak wpisu |

</intent-contract>

## Code Map

- `src/MediaStation.App/Platform/Input/ForegroundTextSink.cs` -- dziś własny wątek `foreground-text`, `BlockingCollection<Item>`, `_sinceSend` i `DefaultMinGap` (:52), `Run` (:163-193) czeka odstęp przed `Send`; `Send` (:199-225): `_isForeground` → `_sendText`/`_sendKey(VkBack)` → `_sinceSend.Restart()` tylko po próbie wysyłki; `Dispose` (:120-144) `Join(10 s)` bez wpisu. Zostaje adapterem portu: `Send`, stałe i wpisy bez zmian; wątek, odstęp i `Join` przechodzą do kolejki. Komentarz klasy (:20-29) o DW-251 i DW-25 do przepisania.
- `src/MediaStation.App/Platform/Input/KeyInjectionPump.cs` -- wątek `key-injection` (:51-56), `Start` (:59), `Dispose` z `Join(10 s)` (:98-123), `Inject` (:139-162: zakres VK 1-255, wpisy `{cmdId}`). Zostaje adapterem `IKeyInjectionPort`; `Inject` bez zmian, kolejkuje do wspólnej kolejki. Komentarze po polsku zostają (nie przepisywać języka).
- `src/MediaStation.App/Platform/Input/KeyInjector.cs` -- `TrySendKey`, `TrySendUnicode`; bez zmian. Jedyne inne wywołanie `SendInput` w `src/` to `Win32WindowApi.SimulateAlt` (`src/MediaStation.App/Platform/Window/Win32WindowApi.cs:78`, wątek WindowManagera) -- zostaje poza kolejką (Never), opisane w komentarzu kolejki i w DW-312.
- `src/MediaStation.App/Platform/Input/Win32ForegroundTarget.cs` -- `IsForeground` (bramka, bez zmian); tu dochodzi `OwnerOf(long hwnd)`.
- `src/MediaStation.App/Platform/Window/WindowOskPort.cs` -- konstruktor (:126-135, opcjonalne parametry na końcu, wzór `OskHoldSettings? hold`), `_target` ustawiany w pokazaniu (`OnShow`, ok. :360-445; przy porażce `_target = null` :390), `Type` (:692-719) i `Delete` (:726-752) wołają `_foregroundSink` dla `OskTargetKind.Foreground`; `DropNoSink` (:761) to wzór wpisu `warn oskTextDropped {showId, reason}`. `SetOskTarget` zmienia tylko `none` → `web`, więc cel `foreground` ustala wyłącznie pokazanie.
- `src/MediaStation.App/CompositionRoot.cs:316-390` -- budowa `KeyInjectionPump` (:318), `ForegroundTextSink` (:330, `Start` :331), `WindowOskPort` (:334-349), router (:355), `keyInjection.Start()` (:366), `TeardownSequence` (:379-390).
- `src/MediaStation.App/TeardownSequence.cs` -- kolejność zwalniania (:75-85), opcjonalne sloty na końcu konstruktora; dochodzi slot kolejki po `_foregroundText`. Linkowany do Core.Tests (`TeardownSequenceTests`, test pierwszego wyjątku).
- `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj:43-44` i `tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj:43-45` -- pliki App linkowane do testów; nowy plik kolejki dopisać w obu (App.Tests: Notepad tests budują sink).
- `tests/MediaStation.Core.Tests/ForegroundTextSinkTests.cs` -- fikstura (:29 `new ForegroundTextSink(IsForeground, SendText, SendKey, Log, minGap)`), testy odstępu (:352, :390), blokady (:405), `Dispose`/`Start` (:459, :478); `tests/MediaStation.Core.Tests/KeyInjectionPumpTests.cs` -- `new KeyInjectionPump(injector.Send, log)` + `Start`. Do przestawienia na wspólną kolejkę, z zachowaniem sensu każdego testu.
- `tests/MediaStation.Core.Tests/WindowOskPortTests.cs` -- `FakeForegroundSink` (:141); tu testy `targetChanged`.
- `tests/MediaStation.Core.Tests/CompositionRootStartupOrderTests.cs:111` (regex `oskPort,\s+foregroundText\)\.Dispose\(\);`) i :137-150 (sink przed portem, delegaty sinka) -- do aktualizacji o kolejkę i `OwnerOf`.
- `tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs:540` (`NewSink(minGap)`) -- budowa sinka na żywym Notatniku i pomiar opt-in `Dw301_burst_measurement_opt_in`; przestawić na kolejkę z tym samym `minGap`, bez zmiany asercji i `ForegroundHelper.Take`. Rig `NotepadWindow` (:737; `Text()`, `AssertOwnDocumentIsActive`) to wzór odczytu dokumentu dla żywej kontroli.
- `tools/check-osk-netflix.ps1` (2311 linii, `param` :135-143; krok 6c :1687 to obce okno nad otwartą OSK; F2 to `Keyboard` z `input.json`, kroki 3/4b to pisanie D-padem i long OK) -- jedyna kontrola `check-osk-*`; rozszerzana o scenariusz `foreground`. `tools/check-native-tracer.ps1` -- kafelek `native` z Notatnikiem i plikiem tymczasowym w `args` (:201), strażnik „Notatnik już działa” (:184, exit 2), zamknięcie przez AppMenu (N4). `tools/MediaStation.Checks.psm1` -- wspólny moduł; nowe wspólne helpery idą tu.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md:459` (AD-9 „Zbudowane [ticket 8.7]”: „jedna kolejka i jeden wątek `foreground-text`”, „trzecia pompa w tle”) i :465 (zamknięta lista `oskTextDropped`: dziś `noSink`) -- do poprawki przez budowę; `.memlog.md` obok.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-247 :2553, DW-250 :2590, DW-251 :2602; ostatni numer DW-311 (:3229).

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.App/Platform/Input/InputInjectionQueue.cs` (nowy) -- klasa `InputInjectionQueue : IDisposable` (src logu `input`): konstruktor `(ILog log, TimeSpan? minGap = null, TimeSpan? shutdownTimeout = null)`, `DefaultMinGap` 10 ms, `DefaultShutdownTimeout` 10 s, `Start()` (drugi raz błąd wołającego), jeden wątek tła `input-injection`, FIFO bez limitu; pozycja = delegat `Func<bool>` zwracający, czy doszło do `SendInput`; przed każdą pozycją czeka `minGap` minus czas od ostatniego `true`; wyjątek pozycji połknięty; `Enqueue` po `Dispose` i wyścig z `CompleteAdding` to no-op; `Dispose` domyka kolejkę, czeka `shutdownTimeout` i przy przekroczeniu loguje jeden `warn inputInjectionShutdownTimedOut {timeoutMs}`; drugi `Dispose` no-op. Komentarz klasy: DW-247, DW-251, `SimulateAlt` poza kolejką (DW-312) -- jedna kolejność i jeden odstęp dla obu producentów.
- [x] `src/MediaStation.App/Platform/Input/ForegroundTextSink.cs` -- konstruktor `(InputInjectionQueue queue, Func<long,bool> isForeground, Func<string,bool> sendText, Func<int,bool> sendKey, ILog log)`; bez własnego wątku, `Start`, `_sinceSend` i `Join`; `TypeText`/`EraseBackward` kolejkują pozycję, która przy zamkniętym sinku zwraca `false` bez wysyłki, a inaczej robi dzisiejsze `Send` (bramka i wysyłka bez czekania pomiędzy) i zwraca, czy była próba `SendInput`; `Dispose` tylko zamyka sink. `DefaultMinGap` przechodzi do `InputInjectionQueue.DefaultMinGap` (ta sama wartość 10 ms) i znika z sinka; każde odwołanie w `src/` i `tests/` wskazuje nowe miejsce. Przepisany komentarz klasy.
- [x] `src/MediaStation.App/Platform/Input/KeyInjectionPump.cs` -- konstruktor `(InputInjectionQueue queue, Func<int,bool> sendKey, ILog log)`; bez wątku, `Start` i `Join`; `Execute` kolejkuje `Inject` (pozycja przy zamkniętej pompie: `false`, bez wpisu; VK spoza zakresu: wpis jak dziś i `false`); poprawiony fragment komentarza o DW-251.
- [x] `src/MediaStation.App/Platform/Input/Win32ForegroundTarget.cs` -- `OwnerOf(long hwnd)`: `((long)pid << 32) | tid` z `GetWindowThreadProcessId`, `0` dla `hwnd` 0, `!IsWindow` albo wyniku 0.
- [x] `src/MediaStation.App/Platform/Window/WindowOskPort.cs` -- opcjonalny ostatni parametr `Func<long, long>? windowOwner = null`; przy pokazaniu z celem `foreground(hwnd)` zapamiętuje `windowOwner(hwnd)`; w `Type` i `Delete` dla tego celu, gdy bieżący właściciel różni się od zapamiętanego (także 0 albo wyjątek delegata), nie woła sinka i loguje `warn oskTextDropped {showId, reason: "targetChanged"}`; bez delegata zachowanie jak dziś. Komentarz klasy: DW-250, bramka `GA_ROOT` w sinku zostaje.
- [x] `src/MediaStation.App/CompositionRoot.cs` i `src/MediaStation.App/TeardownSequence.cs` -- kolejka budowana i startowana przed pompą i sinkiem; oba producenty dostają tę samą instancję; usunięte `foregroundText.Start()` i `keyInjection.Start()`; port dostaje `windowOwner: Win32ForegroundTarget.OwnerOf`; `TeardownSequence` z nowym slotem kolejki zwalnianym zaraz po `foregroundText` (producenty najpierw porzucają swoje pozycje, potem jedno czekanie); komentarze kolejności teardownu.
- [x] `tests/MediaStation.Core.Tests/InputInjectionQueueTests.cs` (nowy), `ForegroundTextSinkTests.cs`, `KeyInjectionPumpTests.cs`, `WindowOskPortTests.cs`, `CompositionRootStartupOrderTests.cs`, `TeardownSequenceTests.cs` (kolejność zwalniania z kolejką zaraz po `foregroundText`), oba `.csproj` (link pliku kolejki) -- testy wszystkich wierszy macierzy I/O na fałszywych delegatach: dwa wątki → jedna kolejność wywołań i odstęp ≥ `minGap` między kolejnymi wysyłkami (`SendKey` i znak przeplatane), odrzucenie bramką nie restartuje odstępu, wszystkie wysyłki z wątku `input-injection`; `Dispose` z zawieszonym delegatem i budżetem np. 200 ms wraca w budżecie z jednym `warn inputInjectionShutdownTimedOut`, normalny `Dispose` bez wpisu; zamknięty producent porzuca tylko swoje pozycje; port: ten sam właściciel → sink wołany, inny/0/wyjątek → brak wywołania i `targetChanged`, brak delegata → jak dziś; zmiana okna na wierzchu przy tym samym uchwycie celu → `foregroundMismatch` i zero wysyłek. Dotychczasowe testy sinka i pompy zachowują sens na wspólnej kolejce. `CompositionRootStartupOrderTests`: kolejka startuje przed `new WindowOskPort(` i routerem, sink i pompa dostają tę samą zmienną kolejki, port dostaje `Win32ForegroundTarget.OwnerOf`, regex teardownu z kolejką po `foregroundText`.
- [x] `tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs` -- `NewSink` i pomiar opt-in budują sink na własnej `InputInjectionQueue` z tym samym `minGap`, ze startem i zwolnieniem kolejki; asercje, `ForegroundHelper.Take` i reguły `NotepadWindow` bez zmian; dopisać asercję `Win32ForegroundTarget.OwnerOf` (okno Notatnika ≠ 0, `0` → 0) w teście bramki.
- [x] `tools/check-osk-netflix.ps1` (i, jeśli trzeba, `tools/MediaStation.Checks.psm1`, `tools/check-native-tracer.ps1`) -- parametr `-Target` (`web` domyślnie: dotychczasowy przebieg bez zmian; `foreground`: bez Edge, profilu i konta Netflixa). Scenariusz `foreground` na kafelku `native` z Notatnikiem i własnym pustym plikiem tymczasowym w `args`; exit 2 „could not run”, gdy Notatnik już działa albo `foreground.lock` jest zajęty; kroki: F1 OK na kafelku, okno z nazwą pliku w tytule na wierzchu (aktywna karta to własny plik); F2 `Keyboard` → `oskOpened` z `field: true` i `oskPanelShown {targetKind: foreground}`; F3 znacznik D-padem (litery, wariant polski long OK, „Usuń”) → dokument Notatnika zawiera dokładnie znacznik (odczyt jak `NotepadWindow.Text()`), tyle `foregroundTextSent`, ile wywołań, zero `textInsertDropped`; F4 obce okno: kontrola uruchamia osobny proces z oknem z polem tekstowym (zapisuje tylko długość tekstu do pliku dowodu), stawia je na wierzchu przy otwartej OSK, klik myszą w klawisz litery panelu → co najmniej jeden `textInsertDropped {reason: foregroundMismatch}`, długość tekstu obcego okna 0, dokument Notatnika bez zmian; F5 inne okno aplikacji: przy zamkniętej OSK w trybie `app` Ctrl+Shift+S otwiera „Zapisz jako” Notatnika (proces Notatnika), F2 i OK D-padem → `foregroundMismatch`, pole nazwy pliku dialogu i dokument bez zmian, OSK otwarta; zamknięcie OSK (F2), dialog zamknięty `WM_CLOSE`; F6 Ctrl+S w trybie `app` zapisuje własny plik, Zamknij z AppMenu kończy Notatnika jak N4 kontroli `native-tracer` (bez `taskkill`), plik usunięty w `finally`. W całym przebiegu znacznik nie jest w logu aplikacji ani w dowodach, brak `oskWindowActivated`, brak `inputInjectionShutdownTimedOut` i `targetChanged` (gałąź `targetChanged` nie występuje na żywo: tylko testy jednostkowe). Krok, którego system nie pozwala wykonać (blokada foreground, dialog się nie otworzył), to „not applicable” z powodem w dowodzie, nie porażka. Funkcje potrzebne z `check-native-tracer.ps1` przenieść do modułu (tracer importuje je stamtąd), nie kopiować. Synopsis i `.DESCRIPTION` opisują scenariusz.
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` i `.memlog.md` -- AD-9: punkt „Zbudowane [ticket 10.9, 2026-11-25 (auto)]”: wspólna kolejka i wątek `input-injection` dla `foreground-text` i `SendKey`, odstęp między dowolnymi dwiema wysyłkami, jeden budżet wyjścia z `warn inputInjectionShutdownTimedOut`, `SimulateAlt` poza kolejką; tożsamość okna celu z chwili pokazania i powód `targetChanged` w zamkniętej liście `oskTextDropped` (:465); zdania o „jednym wątku `foreground-text`” i „trzeciej pompie” zastąpione. Wpis `event` w `.memlog.md`.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-251 `done` (wspólna kolejka, jeden budżet i `warn`); DW-247 `done` z resolution (odstęp we wspólnej kolejce; szybkie klikanie nad prawdziwym Moonlightem i Plexem to kontrola DW-248 w 10.10 i odbiorze); DW-250 Update (część „znak nie trafia do nowego okna” zbudowana: bramka `GA_ROOT` i `targetChanged`; zostają część (1) i reakcja panelu/zamknięcie, które zmieniają AD-9 i wymagają decyzji Winstona; status `open`); nowy DW-312 (low): `Win32WindowApi.SimulateAlt` woła `SendInput` poza wspólną kolejką, bez jej odstępu; właściciel `epic-moonlight-native`.
- [x] `_bmad-output/initiative-mediastation-mvp/tickets/epic-moonlight-native/epic-moonlight-native.md` -- wpis Notes „Decision (2026-11-25 (auto), Plan 10.9, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series))”: zakres DW-250 w 10.9 (bez zmiany portu i bez nowego zamknięcia OSK; tożsamość okna z chwili pokazania i bramka `GA_ROOT`), wspólna kolejka zamiast dwóch pomp, `SimulateAlt` poza nią (DW-312), brak pytania do Winstona z tego wpisu (DW-249 nie był potrzebny).

**Acceptance Criteria:**
- Given wspólna kolejka z fałszywymi delegatami, when dwa wątki przeplatają `SendKey` i znaki OSK w znanej kolejności, then delegaty `SendInput` są wołane w tej kolejności, z jednego wątku `input-injection`, a każde dwie kolejne wysyłki dzieli co najmniej `minGap`.
- Given zawieszony delegat `SendInput`, when biegnie `TeardownSequence`, then wyjście czeka nie dłużej niż jeden budżet kolejki, a log ma dokładnie jeden `warn inputInjectionShutdownTimedOut {timeoutMs}`; przy zwykłym wyjściu takiego wpisu nie ma.
- Given OSK pokazana z celem `foreground(hwnd)`, when uchwyt nazywa już okno innego właściciela albo okno zniknęło, then sink nie dostaje znaku ani „Usuń”, a log ma `warn oskTextDropped {showId, reason: targetChanged}` bez tekstu; when na wierzchu jest inne okno najwyższego poziomu przy tym samym uchwycie celu, then nic nie jest wysłane, a log ma `textInsertDropped {reason: foregroundMismatch}`.
- Given gałąź na UM760, when biegnie `dotnet test` (całe rozwiązanie), then wszystkie testy przechodzą poza pominiętym pomiarem opt-in, a `git diff a1d44ca -- src/MediaStation.Core/Ports/` jest pusty.
- Given opublikowana aplikacja i `tools/check-osk-netflix.ps1 -Target foreground` na UM760, when biegną kroki F1-F6, then dokument własnego pliku Notatnika zawiera dokładnie znacznik wpisany pilotem, obce okno ma 0 znaków, dialog „Zapisz jako” nie dostał znaku, a kontrola kończy się exit 0 (krok niewykonalny z powodem systemowym: not applicable z zapisanym powodem).

## Implementation Notes

Dev 10.9 (bmad-build-auto, 2026-11-25 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series).

- `InputInjectionQueue` (nowy, `Platform/Input`): FIFO `BlockingCollection<Func<bool>>`, wątek `input-injection`, `MinGap` liczony od ostatniej pozycji, która zwróciła `true`, czekany przed pozycją; `Dispose` zamyka i czeka `shutdownTimeout` (domyślnie 10 s), przy przekroczeniu jeden `warn inputInjectionShutdownTimedOut {timeoutMs}`. Wyjątek pozycji jest połykany (producent loguje swoje porażki).
- `ForegroundTextSink` i `KeyInjectionPump` to teraz adaptery: kolejkują pozycję `Send`/`Inject`, zamknięty producent zwraca `false` bez wpisu i bez wysyłki; `Send` zwraca, czy doszło do próby `SendInput` (wyjątek przed wysyłką nie restartuje odstępu). Port `IForegroundTextSink` bez zmian (`git diff a1d44ca -- src/MediaStation.Core/Ports/` pusty).
- `Win32ForegroundTarget.OwnerOf(hwnd)`: `(pid << 32) | tid`, `0` dla `hwnd` 0, `!IsWindow` albo wyniku 0. Niespodzianka z testu na żywo: kontrolka tekstu Notatnika (`RichEditD2DPT`) ma inny wątek niż okno najwyższego poziomu (wyspa WinUI), więc `OwnerOf(top) != OwnerOf(edit)`; port porównuje uchwyt sam ze sobą w czasie, więc to nie przeszkadza, a asercja w teście bramki porównuje tylko proces (`>> 32`).
- `WindowOskPort`: opcjonalny ostatni parametr `windowOwner`; właściciel zapamiętany w `OnShow` (i w `OnSetTarget`, gdyby cel stał się `foreground`), odczyt, który rzucił, albo `0` przy pokazaniu daje `targetChanged` przy każdym znaku tego pokazania (bezpieczny kierunek). Odczyt przy pokazaniu idzie na wątku okna, więc test musi uruchomić `RunWindowThread()` przed zmianą właściciela.
- `CompositionRoot`: kolejka budowana i startowana przed pompą i sinkiem, `foregroundText.Start()` i `keyInjection.Start()` usunięte, `windowOwner: Win32ForegroundTarget.OwnerOf`; `TeardownSequence` ma slot `inputQueue` zaraz po `foregroundText`.
- Kontrola na żywo: `tools/check-osk-netflix.ps1 -Target foreground` dot-source'uje `tools/check-osk-netflix/foreground.ps1` przed web preflightem (bez Edge, profilu i konta Netflixa). Nie biegła w tej sesji (E2E ją uruchamia): sprawdzone tylko parsowanie w 5.1 i 7 oraz wyjście 2 „MediaStation.exe not found” przy złej ścieżce (kompilacja `Add-Type` przeszła). Z `check-native-tracer.ps1` do modułu przeniesione: `Get-NotepadProcessCount`, `Get-WindowTitleText`, `Get-ManagedShellHandle`, `Send-ShellTileKey`, `Send-AppMenuKey`, `Get-RunEntriesSince` (nowe nazwy, bo `Get-ShellHandle` i spółka są zdefiniowane w innych skryptach i reguła „moved names” zabrania kopii); tracer woła je przez cienkie `Get-Mark`/`Get-Since` i bezpośrednio. Nowe wspólne nazwy dopisane do listy `$moved` w `check-checks-module.ps1` z trzema przypadkami.
- F5 używa Ctrl+Shift+S nad Notatnikiem w trybie `app`; jeśli hook produktu połknie ten akord, krok kończy się „not applicable” z powodem w dowodzie (nie porażką), zgodnie z planem.
- Dokumenty: AD-9 (`Zbudowane [ticket 10.9]`, zamknięta lista `oskTextDropped` z `targetChanged`, zdania o „jednym wątku `foreground-text`” i „trzeciej pompie” zastąpione) i wpis `event` w `.memlog.md`; `deferred-work.md`: DW-251 i DW-247 `done 2026-11-25`, DW-250 Update (zostaje `open`), nowy DW-312; Notes epiki: Decision 2026-11-25 (auto).
- Poza zakresem, bez zmiany: `SimulateAlt` (DW-312), `DefaultMinGap` (10 ms), `merge_checks`, status wpisu 9 w `tickets.toml`. `tools/pause-measure.ps1` nie parsuje się w Windows PowerShell 5.1 (6 błędów); nie dotknięte tą zmianą (istniejący stan).

### Weryfikacja Dev 10.9

- `dotnet build MediaStation.slnx`: 0 błędów, 0 ostrzeżeń.
- `dotnet test` (całe rozwiązanie, Core.Tests 4038 + App.Tests 144, w tym testy Notatnika na żywo): wszystkie przechodzą poza pominiętym `Dw301_burst_measurement_opt_in`.
- Filtr Core.Tests z planu (`InputInjectionQueueTests|ForegroundTextSinkTests|KeyInjectionPumpTests|WindowOskPortTests|CompositionRootStartupOrderTests|TeardownSequence`): 159 testów zielonych.
- `check-checks-module.ps1` i `check-run-entries.ps1` w Windows PowerShell 5.1 i `pwsh`: exit 0, bez FAIL.
- Parsowanie `tools/check-osk-netflix.ps1`, `tools/check-osk-netflix/foreground.ps1`, `tools/MediaStation.Checks.psm1`, `tools/check-native-tracer.ps1`, `tools/check-checks-module.ps1`: 0 błędów w 5.1 i 7.
- `git diff a1d44ca351352a3755caffbfae44815b23c5cc47 --stat -- src/MediaStation.Core/Ports/ web/`: puste.
- Nie uruchomione (E2E): 20 przebiegów testu serii klawiszy na Notatniku, `tools/check-osk-netflix.ps1 -Target foreground`, `tools/check-native-tracer.ps1`.

## Plan Change Log

## Review Triage Log

### 2026-11-25 — Review pass
- verdicts: 28 findings — high 0, medium 9, low 16, false 3, maybe-false 0
- lenses: blind-hunter (15), edge-case-hunter (5), verification-gap (3 gaps + 5 other findings = 8), intent-alignment (descriptive report, no findings; it records that `targetChanged` compares one handle with itself over time and that F4/F5 hit the older `GA_ROOT` gate, which the plan states in Design Notes and DW-250)
- findings:
  - `[medium]` `[patch]` Blind: `.DESCRIPTION` of `tools/check-osk-netflix.ps1` corrupted (literal `\n`, "oreground", the `Exit code:` line gone) — my replacement string used backtick escapes; rewrote the paragraph from the original file, exit-code line restored (patched).
  - `[medium]` `[patch]` Blind: a run that ends early through `Stop-NotApplicable` (F1/F4/F5 foreground lock) still printed `VERDICT PASS` and exited 0 — the catch now keeps the reason and the verdict is `VERDICT not applicable: <reason>`, exit 2; the PASS text no longer claims F4/F5 when they were skipped (patched).
  - `[false]` `[reject]` Blind: DW-247 and DW-251 set to `done` before the live evidence — the plan (task "deferred-work.md", decision (auto)) prescribes it, and the DW-247 resolution says what stays (live click over Moonlight and Plex, DW-248, 10.10); fixing it means editing the plan.
  - `[false]` `[reject]` Blind: ticket plan stale (status, `Auto Run Result`, empty logs) — the status, the result and the logs are written by this step's Finalize and by the triage below; at review time they are expected to be mid-run.
  - `[low]` `[patch]` Blind: AD-9 "Pomiar [ticket 8.7]" still names `ForegroundTextSink.DefaultMinGap` — now `InputInjectionQueue.DefaultMinGap` with the old name noted (patched).
  - `[low]` `[reject]` Blind: one shared thread makes `SendKey` wait behind OSK text — inherent to the single queue the intent asks for (DW-251); `Enqueue` never blocks the Orchestrator loop, only a `SendInput` that hangs in a hook delays the next one, as it already did inside each pump.
  - `[low]` `[reject]` Blind: `targetChanged` is a bare string literal — `noSink` next to it is one too, no named harm, fix is a parameter-free constant that would change two places for no caller.
  - `[low]` `[reject]` Blind: `targetChanged` adds little and fails silently in the panel — the panel reaction (close OSK, signal, re-target) is excluded by the intent (AD-9 change for Winston, DW-250 stays `open`).
  - `[low]` `[patch]` Blind: test comment contradicts the next line (owner of the edit control) — comment reworded, and the assertion now checks the Notepad process id (patched).
  - `[low]` `[patch]` Blind: missing blank lines between members, no trailing newline in `ForegroundTextSinkTests.cs`, `other` without `using` — fixed (patched).
  - `[low]` `[reject]` Blind: wall-clock tests — the assertions are lower bounds with 5-10 ms of tolerance (`Thread.Sleep` never wakes early) and the 200 ms budget test bounds from above by 5 s; no named flake.
  - `[low]` `[patch]` Blind: moved helpers without cases — `Get-ManagedShellHandle` (log entry and fallback) got two cases; `Send-ShellTileKey` and `Send-AppMenuKey` inject keys and are covered by the live checks (patched).
  - `[medium]` `[patch]` Blind: F4 takes `MainWindowHandle` of the helper process, which may be its console window — the console is hidden (`-WindowStyle Hidden`) and the form is found by its own title among the windows of that process; the hard-coded key layout fractions are the same ones the web scenario uses (patched).
  - `[low]` `[patch]` Blind: message of F3-long lost its words — reworded (patched).
  - `[false]` `[reject]` Blind: mixed Polish and English inside one comment block — AGENTS.md leaves existing text in its language and new text in English; whole-block rewriting is out of rule.
  - `[medium]` `[patch]` Edge: aborted or not-applicable run ends in `VERDICT PASS` at the end of `Invoke-ForegroundScenario` — same root as row 2 (patched).
  - `[medium]` `[patch]` Edge: the catch records the reason and falls through to the PASS branch — same root as row 2 (patched).
  - `[medium]` `[patch]` Edge: F4 reads the foreign length file while the helper rewrites it, an empty read casts to 0 and passes — `Get-FgForeignLength` retries, accepts only digits, otherwise -1; the helper timer ignores write collisions (patched).
  - `[medium]` `[patch]` Edge: help text of `check-osk-netflix.ps1` truncated — same root as row 1 (patched).
  - `[low]` `[reject]` Edge: `Drop` in the catch of `ForegroundTextSink.Send` can throw (log failure) and skip the gap restart — needs the log itself to fail after a tried send; the old sink had the same shape; the queue still survives (AD-4).
  - `[medium]` `[patch]` Verification gap: the adapter return values (tried or not) that restart the gap are unpinned — added `An_item_rejected_by_the_gate_does_not_restart_the_gap_and_a_failed_send_does`, `A_send_that_failed_still_restarts_the_gap` (sink) and `A_failed_send_restarts_the_gap_and_a_rejected_code_does_not` (pump) (patched).
  - `[low]` `[reject]` Verification gap: `windowOwner` wiring is checked only by a source-text assertion — the repository guards optional constructor arguments of the composition root this way (8.16 hold settings); making it required changes eight constructor calls in tests for the same guarantee.
  - `[low]` `[patch]` Verification gap: `OwnerOf` test cannot tell windows apart — the live Notepad test now asserts the owner pid is Notepad's and not the test process's (patched).
  - `[medium]` `[patch]` Verification gap, other: help text corruption (same root as row 1) (patched).
  - `[low]` `[patch]` Verification gap, other: "oreground" in the `CompositionRoot.cs` teardown comment (form feed from the same backtick escape) — fixed (patched).
  - `[low]` `[reject]` Verification gap, other: the sink restarts the gap when a delegate throws after the send was tried — intended and noted in Implementation Notes (an exception before the send does not restart it).
  - `[low]` `[patch]` Verification gap, other: formatting regressions of the test files — same root as row 10 (patched).
  - `[low]` `[patch]` Verification gap, other: `The_first_item_after_a_long_pause_does_not_wait` overstates what it covers — renamed `The_first_item_does_not_wait_for_the_gap` (patched).

### 2026-11-25 — Review pass (Dev 10.9 #2, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series))
- verdicts: 22 findings — high 0, medium 3, low 14, false 4, maybe-false 1
- lenses: blind-hunter (15), edge-case-hunter (5), verification-gap (1 gap + 1 other = 2), intent-alignment (descriptive report, no findings: it records that `targetChanged` compares one handle with itself over time, that F4/F5 hit the older `GA_ROOT` gate, and that the `-Target foreground` check had no passing run in the diff yet; the plan states the first two in Design Notes and DW-250, and E2E #3 owns the third)
- findings:
  - `[false]` `[reject]` Blind: unvoided `Save-Evidence` calls could return a value and corrupt the exit code — `Save-Evidence` returns only with `-PassThru` and `Add-Jsonl` writes a file; nothing reaches the pipeline.
  - `[medium]` `[patch]` Blind: the pump test's "a rejected code does not restart the gap" half has only a lower bound — added the upper bound `< gap * 1.5` like the sink test (patched).
  - `[low]` `[reject]` Blind: the pump returns `true` after a delegate threw, the sink returns the `tried` flag — a thrown delegate may have sent; same reasoning as the carried row "the sink restarts the gap when a delegate throws" of the first pass.
  - `[low]` `[reject]` Blind: a hung `SendInput` blocks every injection with no runtime diagnostic — carried: inherent to the single queue the intent asks for (DW-251); the intent asks for the shutdown `warn` only.
  - `[low]` `[reject]` Blind: `targetChanged` covers three causes and the lookup exception is swallowed — carried: the panel reaction and richer reasons are the AD-9 change that belongs to Winston (DW-250 stays open); the safe direction is logged.
  - `[low]` `[reject]` Blind: owner check at click time, send later on the queue thread — the plan accepts this in Design Notes and the `GA_ROOT` gate runs right before `SendInput`, so a changed window is caught there.
  - `[low]` `[reject]` Blind: AC2 not tested at `TeardownSequence` level — the slot order is tested there and the hung-delegate budget at the queue, the one place that waits; a combined test adds no new behaviour.
  - `[false]` `[reject]` Blind: DW-247/DW-251 `done` and plan statuses ahead of the evidence — carried: the plan prescribes the DW entries, and the plan's status and logs are written by Finalize; a fix edits the plan.
  - `[false]` `[reject]` Blind: `build-metrics.jsonl` stops at the first pass — written by `scripts/build_metrics.py` for the Ticket lead, not by this build.
  - `[false]` `[reject]` Blind: E2E timestamps inconsistent — the E2E section is the E2E stage's record; a fix edits it.
  - `[low]` `[reject]` Blind: F4 geometry hard-coded and never confirms the click hit `q` — the same fractions of the stage layout the web scenario uses; a miss ends in an explicit F4 problem message, not a false pass.
  - `[low]` `[reject]` Blind: the leak check can trip on `ą` in unrelated Polish text — the check fails loudly with its own message and the log holds no tile titles; a guard would add complexity for a case not shown.
  - `[low]` `[patch]` Blind: member spacing regressions still present in `ForegroundTextSinkTests.cs`, `KeyInjectionPumpTests.cs`, `MediaStation.Checks.psm1` — blank lines added (patched; the first pass's row said patched but the code did not read so).
  - `[low]` `[reject]` Blind: startup-order test is a source-text match — carried: the repository guards the composition root this way.
  - `[low]` `[patch]` Blind: `Wait-WindowTitle` assigns an unused `$found` — now `[void](...)` (patched); the rest (title not boolean, weak `notepad-process-count` case, no cases for the key senders) is by design and carried from the first pass (live checks cover the key senders).
  - `[medium]` `[patch]` Edge: F6 `ReadAllText` inside `Wait-For` can throw on a sharing violation and abort a good save — the condition now catches and returns `false` (patched).
  - `[maybe-false]` `[defer]` Edge: an early end after F3 leaves the marker unsaved, which may keep Notepad alive after `CloseMainWindow` — settled only by aborting a run after F3 on UM760; deferred as medium (unverified).
  - `[low]` `[reject]` Edge: `minGap` or `shutdownTimeout` above `int.MaxValue` ms throws in `Thread.Sleep` or `Join` — no caller passes them (defaults 10 ms and 10 s), a guard adds complexity for no reachable case.
  - `[low]` `[reject]` Edge: dropped items of a closed producer still wait the gap — the gap is counted from the last tried send and a dropped item does not restart it, so a backlog of drops waits at most one gap in total.
  - `[low]` `[patch]` Edge: the triage log claims the member spacing was fixed but the diff still lacks it — same root as the Blind row on spacing (patched).
  - `[medium]` `[patch]` Verification gap: the pump's rejected-code half has no upper-bound assertion — same root as the second Blind row (patched).
  - `[low]` `[reject]` Verification gap, other: the thrown-delegate path of the pump and sink is not timed — same as the third Blind row.

## Design Notes

Dlaczego tożsamość w porcie, a nie w sinku: tylko port wie, kiedy było pokazanie (`ShowOsk.target`), a port Core `IForegroundTextSink` ma zostać bez zmian (DW-249, Winston). Port sprawdza przy kliku (wątek okna), sink tuż przed `SendInput`; zostaje tylko ponowne użycie wartości uchwytu przez okno tego samego wątku w milisekundach między kliknięciem a wysyłką, przyjęte jako pomijalne (unikalny licznik w górnych bitach `HWND`). Okno tego samego procesu inne niż cel (dialog, okno strumienia, logowanie) łapie bramka `GA_ROOT`, bo nie idzie po właścicielach; to dziś „bezpieczny kierunek” DW-250, a widoczny sygnał albo zamknięcie OSK to decyzja Winstona.

Kształt pozycji kolejki (szkic, nie przepis):

```csharp
queue.Enqueue(() =>
{
    if (_stopping) return false;           // closed producer: dropped, no entry
    return Send(item);                      // gate + SendInput, true when SendInput was tried
});
```

Dlaczego bez `SimulateAlt`: odblokowanie foreground musi zajść przed `SetForegroundWindow` na wątku WindowManagera; asynchroniczna kolejka wymagałaby czekania na swoją kolej na ścieżce Home (DW-306), czego ten wpis nie mierzy.

## Verification

**Commands:**
- `dotnet build MediaStation.slnx` -- expected: 0 błędów, 0 nowych ostrzeżeń.
- `dotnet test` -- expected: wszystkie przechodzą poza pominiętym `Dw301_burst_measurement_opt_in`; porażka testu `ForegroundTextSinkNotepadTests` z komunikatem „could not be put in the foreground”, „is not the foreground” albo „the sink dropped … foregroundMismatch” (DW-310) jest ponawiana tym samym filtrem, „does not hold the burst in order” blokuje (DW-301); każdy inny padający test blokuje (nazwa i 3 powtórzenia).
- `dotnet test tests/MediaStation.Core.Tests --filter "FullyQualifiedName~InputInjectionQueueTests|FullyQualifiedName~ForegroundTextSinkTests|FullyQualifiedName~KeyInjectionPumpTests|FullyQualifiedName~WindowOskPortTests|FullyQualifiedName~CompositionRootStartupOrderTests|FullyQualifiedName~TeardownSequence"` -- expected: zielone, liczba testów niezerowa.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1`, to samo z `tools/check-run-entries.ps1`, oraz `pwsh -NoProfile -File` obu -- expected: każdy exit 0 (merge_checks dla `tools/`).
- `pwsh -NoProfile -Command "$e=$null; [void][System.Management.Automation.Language.Parser]::ParseFile('tools/check-osk-netflix.ps1',[ref]$null,[ref]$e); $e.Count"` (i to samo dla zmienionych `tools/*.ps1`/`.psm1`) -- expected: `0`.
- `git diff a1d44ca351352a3755caffbfae44815b23c5cc47 --stat -- src/MediaStation.Core/Ports/ web/` -- expected: puste.

**E2E (fp-e2e stage):**
- Na końcowym HEAD, UM760, Notatnik zapisany z wersją: `dotnet test tests/MediaStation.App.Tests --filter "FullyQualifiedName~ForegroundTextSinkNotepadTests.A_burst_of_keys_queued_without_waiting_reaches_a_real_notepad_in_order"` 20 razy z rzędu (w wyjściu dokładnie 1 test na przebieg) i grupa `FullyQualifiedName~ForegroundTextSinkNotepadTests` 3 razy; werdykt `pass` przy 20/20 i 3/3; porażka z komunikatem DW-310 jest ponawiana i zapisywana, „does not hold the burst in order” to `fail` (DW-301).
- `dotnet publish` produktu, potem `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1 -Target foreground` -- exit 0, `VERDICT PASS`; w `## E2E checks` wynik kroków F1-F6 z folderu dowodów: znacznik w dokumencie (porównanie, bez treści), długość tekstu obcego okna 0, liczba `foregroundMismatch` w F4 i F5, brak znacznika w logu i dowodach, brak `oskWindowActivated`, `inputInjectionShutdownTimedOut`, `targetChanged`. Krok not applicable tylko z powodem systemowym zapisanym w dowodzie. Gałąź `targetChanged` (uchwyt nazywa inne okno) nie występuje na żywo: zapisać jawnie jako pokrytą testami jednostkowymi.
- Krótka regresja `SendKey` przez wspólną kolejkę na żywo: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-native-tracer.ps1` -- exit 0 (jeśli tracer zmieniono przy przenosinach helperów; inaczej opcjonalnie). Plex, UI Moonlighta i polityka `key:<VK>` nad prawdziwym klientem to 10.10 i odbiór użytkownika (DW-248).
- Przebieg domyślny `tools/check-osk-netflix.ps1` (cel `web`) nie jest wymagany, bo scenariusz `web` się nie zmienia; gdy E2E ma czas i profil Netflixa, jeden przebieg jako regresja, a ekran `limit` Netflixa to not applicable.

## Auto Run Result

Status: ready-for-dev (Plan 10.9, 2026-11-25 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)). Route `full` (pinned), risk `medium` (z wpisu; zmiana bramki `GA_ROOT` nie wchodzi w zakres, reszta to wątki i wpisy z testami jednostkowymi). Zatrzymanie po planowaniu na prośbę wywołania (`Halt after planning.`).

Decyzje planu (auto): (1) jedna kolejka `InputInjectionQueue` i wątek `input-injection` dla `KeyInjectionPump` i `ForegroundTextSink`, odstęp `DefaultMinGap` 10 ms między dowolnymi dwiema wysyłkami, jeden budżet `Dispose` 10 s z `warn inputInjectionShutdownTimedOut`; (2) DW-250 bez zmiany portu `IForegroundTextSink`: port OSK zapamiętuje właściciela okna celu z chwili `ShowOsk` i przy zmianie loguje `oskTextDropped {reason: targetChanged}`, a bramka `GA_ROOT` sinka zostaje; zamknięcie OSK, ponowne ustalenie celu i sygnał w panelu zostają decyzją Winstona (DW-250 `open`), więc wpis nie kończy się `blocked`; (3) `Win32WindowApi.SimulateAlt` poza kolejką, zapis jako DW-312; (4) żywa część: rozszerzenie `tools/check-osk-netflix.ps1` o `-Target foreground` nad kafelkiem `native` z Notatnikiem na własnym pliku (jedyna kontrola `check-osk-*`), helpery z `check-native-tracer.ps1` przez moduł, bez kopiowania.

### Dev 10.9 (bmad-build-auto, full, review thorough), 2026-11-25 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)

Status: built.

- Summary: jedna wspólna kolejka `InputInjectionQueue` (jeden wątek `input-injection`, odstęp 10 ms między dowolnymi dwiema wysyłkami, jedno czekanie w `Dispose` z `warn inputInjectionShutdownTimedOut`) dla `KeyInjectionPump` i `ForegroundTextSink`, które zostały adapterami; port OSK zapamiętuje właściciela okna celu `foreground(hwnd)` przy pokazaniu (`Win32ForegroundTarget.OwnerOf`) i zmianę raportuje jako `oskTextDropped {reason: targetChanged}` bez wołania sinka; port `IForegroundTextSink` bez zmian. `SimulateAlt` poza kolejką (DW-312). Kontrola na żywo: `tools/check-osk-netflix.ps1 -Target foreground` (kroki F1-F6, `tools/check-osk-netflix/foreground.ps1`); wspólne helpery z `check-native-tracer.ps1` w module.
- Files changed: `src/MediaStation.App/Platform/Input/InputInjectionQueue.cs` (nowy), `ForegroundTextSink.cs`, `KeyInjectionPump.cs`, `Win32ForegroundTarget.cs` (`OwnerOf`), `src/MediaStation.App/Platform/Window/WindowOskPort.cs`, `src/MediaStation.App/CompositionRoot.cs`, `src/MediaStation.App/TeardownSequence.cs`; testy: `InputInjectionQueueTests` (nowy), `ForegroundTextSinkTests`, `KeyInjectionPumpTests`, `WindowOskPortTests`, `CompositionRootStartupOrderTests`, `TeardownSequenceTests`, `ForegroundTextSinkNotepadTests`, oba `.csproj`; narzędzia: `tools/check-osk-netflix.ps1`, `tools/check-osk-netflix/foreground.ps1` (nowy), `tools/MediaStation.Checks.psm1`, `tools/check-native-tracer.ps1`, `tools/check-checks-module.ps1`; dokumenty: AD-9 i `.memlog.md`, `deferred-work.md` (DW-247, DW-251 `done`, DW-250 Update, DW-312), Notes epiki.
- Review (thorough, 4 soczewki): 28 findings, high 0, medium 9, low 16, false 3. Patched: 9 medium i 8 low (rzędy w Review Triage Log; pięć wpisów medium po grupowaniu: opis `.DESCRIPTION` skryptu, werdykt przy przerwanym kroku not applicable, okno obce w F4, odczyt długości obcego okna, testy kontraktu odstępu adapterów). Deferred: żadnych. Rejected: 3 false i 8 low z zapisanym powodem w logu.
- Follow-up review recommended: `true`. Powód: pięć wpisów medium załatanych po przeglądzie, w tym cały scenariusz `foreground.ps1` (okno obce znajdowane po tytule, werdykt exit 2, odczyt długości), którego nie dało się uruchomić w tym etapie (żywa kontrola należy do E2E); patched: high 0, medium 5 (po grupowaniu), low 8.
- Verification: `dotnet build MediaStation.slnx` 0 błędów, 0 ostrzeżeń; `dotnet test` całe rozwiązanie 4185 testów (4184 przeszło, 1 pominięty `Dw301_burst_measurement_opt_in`), po poprawkach z przeglądu ponownie; filtr Core.Tests z planu 162 testy zielone; `check-checks-module.ps1` i `check-run-entries.ps1` w Windows PowerShell 5.1 i `pwsh` exit 0; parsowanie zmienionych `tools/*.ps1`/`.psm1` 0 błędów w obu edycjach; `-Target foreground -MediaStation C:\nope.exe` kończy się `VERDICT not applicable`, exit 2 (kompilacja `Add-Type` przeszła); `git diff a1d44ca351352a3755caffbfae44815b23c5cc47 --stat -- src/MediaStation.Core/Ports/ web/` puste.
- Residual risks: żywa kontrola `-Target foreground` (F1-F6), 20 przebiegów testu serii na Notatniku i `check-native-tracer.ps1` (zmieniony przy przenosinach helperów) nie biegły w tym etapie; F5 zależy od tego, czy hook produktu przepuści Ctrl+Shift+S (inaczej krok not applicable z powodem); gałąź `targetChanged` nie występuje na żywo, tylko w testach jednostkowych; `tools/pause-measure.ps1` nie parsuje się w Windows PowerShell 5.1 (stan sprzed zmiany).

### Dev 10.9 #2 (bmad-build-auto, full), 2026-11-25 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)

Fix of the E2E attempt 2 fail (F1 of `tools/check-osk-netflix.ps1 -Target foreground`); no `src/` change (the failure was a race in the check, not a defect of the queue, sink or port).

- Cause: F1 read the window title once, right after `appWindowAttached` (about 0.47 s after OK), before the packaged Notepad put the file name in it (it shows a bare `Notatnik` first); the tracer read it later (about 0.6 s) and got the full title.
- Fix: new helper `Wait-WindowTitle` in `tools/MediaStation.Checks.psm1` (polls the title through `Wait-For` until it contains the text, returns the last title read, so the failure names it); F1 in `tools/check-osk-netflix/foreground.ps1` waits up to 8 s and fails only after that with "... does not name the file of the check (<stem>) within 8 s, so no key is sent". The helper is a new moved name (exported, listed in `$moved` of `check-checks-module.ps1`), with three self-test cases (title appears after three reads of the bare title, never appears, no window).
- F2-F6 read again for the same kind of race: every later title read (`Get-FgDocument`, `Assert-FgOwnDocument`) happens after F1 has seen the file name in the title of the same window, and F4 and F5 already wait for their windows (`Wait-For` 20 s and 8 s). Nothing else changed.
- Verification: parse of `check-osk-netflix.ps1`, `check-osk-netflix/foreground.ps1`, `MediaStation.Checks.psm1`, `check-checks-module.ps1` 0 errors in 5.1 and 7; `check-checks-module.ps1` and `check-run-entries.ps1` in Windows PowerShell 5.1 and `pwsh` exit 0 (the three new `wait-window-title-*` cases pass). Not run: the live check (E2E #3), `dotnet` build and tests (no `src/` or `tests/` change since the previous Dev pass).
- Review: a second four-lens pass (blind-hunter, edge-case-hunter, verification-gap, intent-alignment) ran on the whole diff since the baseline; see the `## Review Triage Log` entry of Dev #2 and the Auto Run Result below. Its patches followed the fix above and were verified again.

### Dev 10.9 #2 (bmad-build-auto, full, review thorough), 2026-11-25 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)

Status: built.

- Summary: fixed the E2E attempt 2 fail at F1 of `tools/check-osk-netflix.ps1 -Target foreground`: the check read the Notepad title once, before the file name was in it; the new helper `Wait-WindowTitle` (module) polls it for up to 8 s and F1 fails only after that. No `src/` change.
- Files changed: `tools/MediaStation.Checks.psm1` (`Wait-WindowTitle`, spacing), `tools/check-checks-module.ps1` (moved-name list, three cases), `tools/check-osk-netflix/foreground.ps1` (F1 wait, F6 read guard), `tests/MediaStation.Core.Tests/KeyInjectionPumpTests.cs` (upper bound), `tests/MediaStation.Core.Tests/ForegroundTextSinkTests.cs` (spacing).
- Review findings (second four-lens pass over the whole diff since the baseline): 22 findings, high 0, medium 3, low 14, false 4, maybe-false 1. Patched: 2 medium entries (pump timing bound with its verification-gap twin; F6 file read guard) and 2 low (member spacing, unused `$found`). Deferred: 1 (unsaved marker after an early end, medium unverified, in `deferred`). Rejected: 4 false (return value of `Save-Evidence`, plan statuses ahead of evidence, build-metrics rows, E2E timestamps) and 10 low with the reasons in the log.
- Follow-up review recommended: `true`. Two medium entries were patched in this pass (first-pass rule), and the risk that no review can settle is the live `-Target foreground` run: F2-F6 have never run green, so F4 (geometry, foreign window), F5 (Ctrl+Shift+S hook) and the F6 save and close are unverified until E2E #3.
- Verification: `dotnet build MediaStation.slnx` 0 errors, 0 warnings (before and after the patches); Core.Tests 4041 passed, App.Tests without `ForegroundTextSinkNotepadTests` 119 passed (live Notepad tests not run here, E2E drives the foreground); the plan's Core.Tests filter 162 green after the patches; `check-checks-module.ps1` and `check-run-entries.ps1` exit 0 in Windows PowerShell 5.1 and `pwsh`; parse of the changed and related `tools/*.ps1`/`.psm1` 0 errors in both; `git diff a1d44ca --stat -- src/MediaStation.Core/Ports/ web/` empty.
- Residual risks: the live check and the 20-run Notepad burst have not been rerun since the F1 fix (E2E #3); F5 depends on the product hook letting Ctrl+Shift+S through (else not applicable with a reason); the deferred early-end Notepad case.

## E2E checks

### Attempt 1

Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series), HEAD `45ac663e7261797730ed5d808140e77c1d814b1d`, 2026-11-25 ok. 00:56-01:05 (+01:00). Build: `dotnet build tests/MediaStation.App.Tests` 0 błędów. Wyjścia testów: `%TEMP%\e2e109\burst-<n>.txt`, `group-<n>.txt`.

| Scenariusz | Polecenie / działanie | Wynik | Dowód |
|---|---|---|---|
| Seria klawiszy na Notatniku, 20 z rzędu | `dotnet test tests/MediaStation.App.Tests --no-build --filter "FullyQualifiedName~ForegroundTextSinkNotepadTests.A_burst_of_keys_queued_without_waiting_reaches_a_real_notepad_in_order"` w pętli | could-not-run: przebiegi 1-15 pass (suma 1, powodzenie 1, exit 0); przebiegi 16-20 pominięte (suma 1, pominięto 1, exit 0) z komunikatem „There is no window in the foreground (a locked session): SendInput has no desktop to type into.” | `burst-1..20.txt` |
| Grupa `ForegroundTextSinkNotepadTests` 3 razy | `dotnet test ... --filter "FullyQualifiedName~ForegroundTextSinkNotepadTests"` | could-not-run: każdy z 3 przebiegów exit 0, ale 25 testów = 19 zielonych (testy bez Notatnika) i 6 pominiętych (w tym wszystkie testy na żywym Notatniku); żaden nie dotknął Notatnika | `group-1..3.txt` |
| `tools/check-osk-netflix.ps1 -Target foreground` (F1-F6) | nie uruchomiono | could-not-run: `GetForegroundWindow()` zwraca 0 przez ponad 30 s, sesja `console` (id 2) aktywna, ale bez okna na wierzchu (zablokowany lub uśpiony pulpit); kontrola wymaga foreground | pomiar `GetForegroundWindow` = 0 (7 prób) |
| `tools/check-native-tracer.ps1` (regresja `SendKey`) | nie uruchomiono | could-not-run: ta sama przyczyna | j.w. |
| Gałąź `targetChanged` na żywo | z założenia nie występuje na żywo | not-applicable: pokryta testami jednostkowymi (`WindowOskPortTests`) | plan, Dev 10.9 |

Brak porażki tekstu testu ani komunikatu DW-310/DW-311/DW-301; powód to stan maszyny (zablokowana sesja od przebiegu 16), poza zmianą. Przyczyna zablokowania pulpitu: nie ustalona (domysł: blokada ekranu po bezczynności sesji, `IDLE TIME 9+01:15`).

E2E verdict: could-not-run

### Attempt 2

Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series), HEAD `12ec2bb0174a1a26b02f138f799c892248526357` (kod `45ac663`, dalej tylko dokumenty), 2026-11-25 ok. 00:00-00:05 (+01:00). Sesja nie zablokowana (`query user`: Active). Wyjścia: `%TEMP%\e2e109b\` (`burst-1..20.txt`, `group-1..3.txt`, `osk-fg.txt`, `osk-fg-2.txt`, `tracer.txt`).

Foreground: `GetForegroundWindow()` sprawdzone przed każdym przebiegiem i po nim; zawsze okno Nimbalyst (0x2702FA), ani razu 0, więc `SetForegroundWindow` nie było potrzebne (0 razy). Spadek foreground do 0 z próby 1 nie powtórzył się, więc nowy wpis DW nie powstał.

| Scenariusz | Polecenie / działanie | Wynik | Dowód |
|---|---|---|---|
| Seria klawiszy na Notatniku, 20 z rzędu | `dotnet test tests/MediaStation.App.Tests --no-build --filter "FullyQualifiedName~ForegroundTextSinkNotepadTests.A_burst_of_keys_queued_without_waiting_reaches_a_real_notepad_in_order"` w pętli | pass: 20/20, każdy przebieg 1 test, 1 powodzenie, 0 pominiętych, exit 0 (ok. 5,1-5,2 s) | `burst-1..20.txt` |
| Grupa `ForegroundTextSinkNotepadTests` 3 razy | `... --filter "FullyQualifiedName~ForegroundTextSinkNotepadTests"` | pass: 3/3, każdy 24 powodzeń, 0 porażek, 1 pominięty (`Dw301_burst_measurement_opt_in`, opt-in), exit 0; bez komunikatów DW-310/DW-311/DW-301 | `group-1..3.txt` |
| `dotnet publish` | `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` | pass: exit 0 | publish\MediaStation.exe |
| `tools/check-osk-netflix.ps1 -Target foreground` (F1-F6) | dwa przebiegi (00:04:07 i 00:04:45) | fail: oba przebiegi exit 1 w F1; F2-F6 nie biegły | `osk-fg.txt`, `osk-fg-2.txt`, foldery dowodów `osk-foreground-evidence-20261125-000406` i `-000444` |
| `tools/check-native-tracer.ps1` (regresja `SendKey` przez wspólną kolejkę) | pełny przebieg | pass: exit 0, N1-N4 (`keyInjection x0` przy Back, Zamknij: `appStopped graceful True`, Notatnik zniknął) | `tracer.txt` |
| Gałąź `targetChanged` na żywo | z założenia nie występuje na żywo | not-applicable: pokryta testami jednostkowymi (`WindowOskPortTests`) | plan, Dev 10.9 |

Fail `check-osk-netflix.ps1 -Target foreground`, krok F1:
- Oczekiwane: po OK na kafelku okno Notatnika na własnym pliku, tytuł zawiera nazwę pliku (`mediastation-osk-foreground-<id>`).
- Zaobserwowane (oba przebiegi, to samo): `F1: window 0x70806D6 "Notatnik", root pid 4628` (drugi: `0x5B70308 "Notatnik", root pid 13412`), potem `VERDICT FAIL (1 problems) - [F1] run aborted: F1: the attached window title 'Notatnik' does not name the file of the check (mediastation-osk-foreground-176117413219), so no key is sent`. Odczyt tytułu następuje ok. 0,47 s po `injected OK (start)`. Do Notatnika nie wysłano żadnego klawisza; kontrola posprzątała (Notatnik zamknięty, plik tymczasowy usunięty, brak procesów po przebiegu).
- Dla porównania `check-native-tracer.ps1` na tym samym kafelku w tej sesji czyta tytuł `mediastation-native-tracer-12ba9df07386.txt — Notatnik` (N2, ok. 0,6 s po OK).
- Domniemana przyczyna (domysł): F1 czyta tytuł (`Get-WindowTitleText`) zaraz po `appWindowAttached`, zanim Notatnik (WinUI) ustawi tytuł z nazwą pliku, i nie czeka na niego; wymaga krótkiego ponawiania odczytu do nazwy pliku. Nie wynika ze zmiany w `src/` (kolejka, sink, port).

E2E verdict: fail

### Attempt 3

Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series), HEAD `465aa3040718de2ad3c71a1928bf1d45ac935e43`, 2026-11-26 ok. 01:10-01:20 (+01:00). Sesja `console` Active. Wyjścia: `%TEMP%\e2e109c\` (`burst-1..20.txt`, `group-1..3.txt`, `publish.txt`, `tracer.txt`, `osk-fg.txt`); dowody żywej kontroli: `%LOCALAPPDATA%\MediaStation\logs\osk-foreground-evidence-20261125-001928` (f1-foreground.png, f2-osk-open.png, f3-typed.png, f4-foreign.png, measurements.jsonl).

Foreground: `GetForegroundWindow()` sprawdzone przed każdym przebiegiem; za każdym razem okno Nimbalyst (0x2702FA), ani razu 0, więc `SetForegroundWindow` nie było potrzebne (0 razy); nowy wpis DW nie powstał.

| Scenariusz | Polecenie / działanie | Wynik | Dowód |
|---|---|---|---|
| Seria klawiszy na Notatniku, 20 z rzędu | `dotnet test tests/MediaStation.App.Tests --no-build --filter "FullyQualifiedName~ForegroundTextSinkNotepadTests.A_burst_of_keys_queued_without_waiting_reaches_a_real_notepad_in_order"` w pętli | pass: 20/20, każdy 1 test, 1 powodzenie, 0 porażek, 0 pominiętych, exit 0 (ok. 5,2-5,5 s) | `burst-1..20.txt` |
| Grupa `ForegroundTextSinkNotepadTests` 3 razy | `... --filter "FullyQualifiedName~ForegroundTextSinkNotepadTests"` | pass: 3/3, każdy 24 powodzeń, 0 porażek, 1 pominięty (`Dw301_burst_measurement_opt_in`), exit 0 | `group-1..3.txt` |
| `dotnet publish` | `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` | pass: exit 0 | `publish.txt` |
| `tools/check-native-tracer.ps1` | pełny przebieg | pass: exit 0, N1-N4 (Zamknij: `appStopped graceful True`, Notatnik zniknął) | `tracer.txt` |
| `tools/check-osk-netflix.ps1 -Target foreground` | jeden przebieg | pass: exit 0, `VERDICT PASS`; F1 pass (tytuł `mediastation-osk-foreground-<id>.txt — Notatnik`, 0,6 s po OK; poprawka `Wait-WindowTitle` działa), F2 pass (OSK otwarta, `oskPanelShown foreground`), F3 pass (znacznik, wariant `ą`-long i „Usuń”: dokument zgodny po każdym kroku, `foregroundTextSent` x6 z 6, `textInsertDropped` x0), F4 pass (długość tekstu obcego okna 0, `foregroundMismatch` x1, `foregroundTextSent` x0 w oknie obcym), F5 not-applicable (powód systemowy: po zamknięciu OSK i Ctrl+Shift+S klawiatura nie otworzyła się nad drugim oknem Notatnika w 5 s, `oskOpened` nie wystąpiło, krok niezmierzony; dialog „Zapisz jako” bez znaku nie został więc sprawdzony na żywo), F6 pass (plik zawiera dokument, Zamknij z AppMenu: `notRunning`, okno i Notatnik zniknęły, bez `taskkill`). Na końcu: `oskWindowActivated` x0, `inputInjectionShutdownTimedOut` x0, `oskTextDropped` x0 (`targetChanged` x0). Po przebiegu brak procesu `notepad`. Zrzuty f3 i f4 obejrzane: f3 pokazuje znacznik w dokumencie Notatnika i panel, f4 puste okno obce nad Notatnikiem przy otwartej OSK. | `osk-fg.txt`, foldery dowodów j.w. |
| Gałąź `targetChanged` na żywo | z założenia nie występuje na żywo | not-applicable: pokryta testami jednostkowymi (`WindowOskPortTests`) | plan, Dev 10.9 |

Uwagi: (1) F5 jest not-applicable z powodem systemowym, zgodnie z kryterium 5 planu; gałąź „inne okno tej samej aplikacji” (`foregroundMismatch` przy dialogu „Zapisz jako”) jest pokryta testem jednostkowym i F4 (bramka `GA_ROOT` ta sama), ale żywo nie została zmierzona; dla porządku: to wymaga decyzji Ticket leada, czy dopisać follow-up. (2) Zrzut f3 pokazuje znacznik w oknie Notatnika (to dokument kontroli, nie log ani plik dowodu tekstowy; sprawdzenie „brak znacznika w logu i dowodach” w kontroli dotyczy logów i JSONL). (3) Odroczone ryzyko „kontrola kończy się po F3 i zostawia Notatnik”: nie wystąpiło, bo przebieg doszedł do F6; wciąż niezweryfikowane.

E2E verdict: pass

## Independent review

Review 10.9 (bmad-review, pełny przegląd: adversarial, edge-case-hunter z planem jako `claims`, verification-gap; `also_consider`: ryzyka z `## Auto Run Result`), 2026-11-25 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Treść: diff `ticket/10.9-foreground-textsink-jedna-kolejka-sendinput-z` od `a1d44ca` do `ddc14b3` (27 plików). `## Review Triage Log` nie był brany za pewnik.

Znaleziska: 25 (adversarial 12, edge-case-hunter 11, verification-gap 2), po zgrupowaniu nakładających się 13 pozycji. Patch 1, defer 4 (DW-313, DW-314, DW-315, Update DW-250), reject 8.

| # | Znalezisko (soczewki) | Decyzja | Uzasadnienie / miejsce |
|---|---|---|---|
| 1 | Brak testu, że rzucający delegat `SendInput` restartuje odstęp (verification-gap) | patch | Nowe `ForegroundTextSinkTests.A_send_that_threw_still_restarts_the_gap` i `KeyInjectionPumpTests.A_send_that_threw_still_restarts_the_gap`; mutacja (`return false` w `catch` sinka i pompy) daje 2 porażki, po przywróceniu 2 zielone. Tylko `tests/`. |
| 2 | `finally` przebiegu zakończonego przed F6 zostawia brudny Notatnik ze znacznikiem i usuwa plik pod nim; F6 bez udanego Ctrl+S zamyka brudny Notatnik (wszystkie trzy soczewki, w tym zarzut, że odroczenie budowy zaniża ryzyko) | defer DW-313 (medium, unverified) | Dotyczy tylko kontroli; zielone E2E (próba 3) doszło do F6, a zmiana `tools/check-*` wymagałaby ponownego E2E. Kierunek porażki: następny przebieg exit 2, nie fałszywy PASS. |
| 3 | F4: klik z proporcji okna OSK bez sprawdzenia `oskPointerApplied`; F5: każde nowe okno Notatnika to „dialog”, puste pola dają pusty PASS; `throw` w preflight poza protokołem `VERDICT`; przywrócone karty osoby (adversarial, edge-case-hunter) | defer DW-314 (low) | F4 przeszedł na żywo (`foregroundMismatch` x1); F5 był not applicable, więc pusty PASS nie wystąpił. Przywrócone karty: wpisywanie strzeże `Assert-FgOwnDocument` (tytuł aktywnej karty), a Zamknij zachowuje karty w sesji Notatnika; zapisane w DW-314 jako część tej samej poprawki kontroli. |
| 4 | Zawieszony `SendInput` jednej pozycji wstrzymuje wszystkie wstrzyknięcia bez wpisu (adversarial, edge-case-hunter) | defer DW-315 (low) | Świadoma cena jednej kolejności (DW-251); czas haka ogranicza system; `warn` wolnej pozycji to zmiana `src/` poza zakresem tego przeglądu. |
| 5 | Właściciel celu czytany przy `OnShow`, nie przy wyborze celu; porównanie przy kliknięciu, nie przed `SendInput` na wątku kolejki (adversarial, edge-case-hunter, w tym zarzut do Design Notes) | defer, Update DW-250 | Domknięcie wymaga przeniesienia właściciela w `OskTarget` albo w pozycji sinka, czyli zmiany `ShowOsk`/`IForegroundTextSink` (DW-249, Winston, Never planu). |
| 6 | Kolejka FIFO bez limitu: seria szybsza niż 10 ms rośnie bez końca (edge-case-hunter) | reject | Producenci to naciśnięcia osoby i powtarzanie przytrzymania co `RepeatIntervalMs` (domyślnie 120 ms), czyli rzędy wielkości wolniej niż odstęp 10 ms; „FIFO bez limitu” to decyzja planu. |
| 7 | Nieudany odczyt właściciela przy pokazaniu daje `targetChanged` na całe pokazanie bez osobnego powodu (adversarial) | reject | Wiersz macierzy I/O „Okno znikło przed pokazaniem” wymaga dokładnie tego (bezpieczny kierunek); nowy powód zmieniałby zamkniętą listę `oskTextDropped` w AD-9 (Winston). Cel pochodzi z `appWindowAttached`, więc okno istnieje przy pokazaniu. |
| 8 | `Win32ForegroundTarget.OwnerOf` bez testu na prawdziwym, zniszczonym oknie; możliwy znak przy `pid << 32` (adversarial) | reject | Wartość służy tylko do porównania równości, więc znak nie ma znaczenia; test bramki w `ForegroundTextSinkNotepadTests` sprawdza `OwnerOf` żywego okna (≠ 0) i `0` → 0; gałąź `!IsWindow` → 0 to jedno wywołanie systemowe. |
| 9 | Żywe kontrole `SendKey` (D-pad Netflixa, smoke, OSK `web`) nie powtórzone przy nowym odstępie (adversarial) | reject | E2E (próby 2 i 3) przeszło `check-native-tracer.ps1` (`SendKey` przez wspólną kolejkę); odstęp czeka tylko, gdy dwie wysyłki dzieli mniej niż 10 ms; plan wyłączył te kontrole z E2E (scenariusz `web` bez zmian), a polityka `key:<VK>` nad prawdziwym klientem to 10.10 i odbiór (DW-248). |
| 10 | Kolejka startuje wcześnie w `CompositionRoot`, przed rejestracją `app.Exit` (adversarial) | reject | Tak samo startował wątek `foreground-text` przed tą zmianą (przed portem); wątek jest tła, a nieudany start i tak kończy proces. |
| 11 | F6: połknięty przez hook Ctrl+S to FAIL, a w F5 ta sama przyczyna to not applicable (adversarial, edge-case-hunter) | reject | Na UM760 Ctrl+S przeszedł (F6 pass, plik zawiera dokument); not applicable w F5 miało inny powód (klawiatura nie otworzyła się nad drugim oknem, nie akord). Skutek „zamknięcie brudnego Notatnika” jest w DW-313. |
| 12 | Uchwyt nazywający inne okno między odczytem Orchestratora a `OnShow` (edge-case-hunter) | reject (duplikat 5) | Ujęte w Update DW-250. |
| 13 | Nowe `oskPointerApplied`/geometria F4 przy pustym prostokącie OSK (edge-case-hunter) | reject (duplikat 3) | Ujęte w DW-314. |

Weryfikacja po poprawce (UM760, MEDIASTATION, F7BSI, EliteMini Series):
- `dotnet build MediaStation.slnx`: 0 błędów, 0 ostrzeżeń.
- `dotnet test MediaStation.slnx --filter "FullyQualifiedName!~ForegroundTextSinkNotepadTests"`: 4162 zielone, 0 porażek, 0 pominiętych (Core.Tests 4043, App.Tests 119). Testy żywego Notatnika nie biegły w tej sesji (sterują foreground; w E2E próba 3 grupa 3/3 i seria 20/20 na `465aa30`, a od tamtej chwili `src/` bez zmian).
- Filtr Core.Tests z planu: 164 zielone.
- `merge_checks` dla `tools/` (gałąź zmienia `tools/*.ps1`, `.psm1`): `check-checks-module.ps1` i `check-run-entries.ps1` w Windows PowerShell 5.1 i `pwsh` 7, każdy exit 0, bez FAIL. Pozostałe `merge_checks` nie dotyczą (bez zmian w `web/`, kontrolach D-pada, `check-netflix-pause.ps1`, `check-home-s10.ps1`).
- `git diff a1d44ca -- src/MediaStation.Core/Ports/ web/`: pusty; `src/` i `tools/check-*` nie zmienione przez przegląd, więc żywa kontrola nie wymaga powtórzenia.
