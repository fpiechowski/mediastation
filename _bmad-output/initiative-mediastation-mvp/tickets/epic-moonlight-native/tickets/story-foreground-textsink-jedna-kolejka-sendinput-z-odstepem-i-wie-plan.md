---
title: 'Foreground TextSink: jedna kolejka SendInput z odstępem i wiedzą o zmianie okna celu'
type: 'feature'
ticket: '9'
created: '2026-11-25'
status: 'ready-for-dev'
baseline_revision: 'a1d44ca351352a3755caffbfae44815b23c5cc47'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: ['oversized']
deferred: []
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
- [ ] `src/MediaStation.App/Platform/Input/InputInjectionQueue.cs` (nowy) -- klasa `InputInjectionQueue : IDisposable` (src logu `input`): konstruktor `(ILog log, TimeSpan? minGap = null, TimeSpan? shutdownTimeout = null)`, `DefaultMinGap` 10 ms, `DefaultShutdownTimeout` 10 s, `Start()` (drugi raz błąd wołającego), jeden wątek tła `input-injection`, FIFO bez limitu; pozycja = delegat `Func<bool>` zwracający, czy doszło do `SendInput`; przed każdą pozycją czeka `minGap` minus czas od ostatniego `true`; wyjątek pozycji połknięty; `Enqueue` po `Dispose` i wyścig z `CompleteAdding` to no-op; `Dispose` domyka kolejkę, czeka `shutdownTimeout` i przy przekroczeniu loguje jeden `warn inputInjectionShutdownTimedOut {timeoutMs}`; drugi `Dispose` no-op. Komentarz klasy: DW-247, DW-251, `SimulateAlt` poza kolejką (DW-312) -- jedna kolejność i jeden odstęp dla obu producentów.
- [ ] `src/MediaStation.App/Platform/Input/ForegroundTextSink.cs` -- konstruktor `(InputInjectionQueue queue, Func<long,bool> isForeground, Func<string,bool> sendText, Func<int,bool> sendKey, ILog log)`; bez własnego wątku, `Start`, `_sinceSend` i `Join`; `TypeText`/`EraseBackward` kolejkują pozycję, która przy zamkniętym sinku zwraca `false` bez wysyłki, a inaczej robi dzisiejsze `Send` (bramka i wysyłka bez czekania pomiędzy) i zwraca, czy była próba `SendInput`; `Dispose` tylko zamyka sink. `DefaultMinGap` przechodzi do `InputInjectionQueue.DefaultMinGap` (ta sama wartość 10 ms) i znika z sinka; każde odwołanie w `src/` i `tests/` wskazuje nowe miejsce. Przepisany komentarz klasy.
- [ ] `src/MediaStation.App/Platform/Input/KeyInjectionPump.cs` -- konstruktor `(InputInjectionQueue queue, Func<int,bool> sendKey, ILog log)`; bez wątku, `Start` i `Join`; `Execute` kolejkuje `Inject` (pozycja przy zamkniętej pompie: `false`, bez wpisu; VK spoza zakresu: wpis jak dziś i `false`); poprawiony fragment komentarza o DW-251.
- [ ] `src/MediaStation.App/Platform/Input/Win32ForegroundTarget.cs` -- `OwnerOf(long hwnd)`: `((long)pid << 32) | tid` z `GetWindowThreadProcessId`, `0` dla `hwnd` 0, `!IsWindow` albo wyniku 0.
- [ ] `src/MediaStation.App/Platform/Window/WindowOskPort.cs` -- opcjonalny ostatni parametr `Func<long, long>? windowOwner = null`; przy pokazaniu z celem `foreground(hwnd)` zapamiętuje `windowOwner(hwnd)`; w `Type` i `Delete` dla tego celu, gdy bieżący właściciel różni się od zapamiętanego (także 0 albo wyjątek delegata), nie woła sinka i loguje `warn oskTextDropped {showId, reason: "targetChanged"}`; bez delegata zachowanie jak dziś. Komentarz klasy: DW-250, bramka `GA_ROOT` w sinku zostaje.
- [ ] `src/MediaStation.App/CompositionRoot.cs` i `src/MediaStation.App/TeardownSequence.cs` -- kolejka budowana i startowana przed pompą i sinkiem; oba producenty dostają tę samą instancję; usunięte `foregroundText.Start()` i `keyInjection.Start()`; port dostaje `windowOwner: Win32ForegroundTarget.OwnerOf`; `TeardownSequence` z nowym slotem kolejki zwalnianym zaraz po `foregroundText` (producenty najpierw porzucają swoje pozycje, potem jedno czekanie); komentarze kolejności teardownu.
- [ ] `tests/MediaStation.Core.Tests/InputInjectionQueueTests.cs` (nowy), `ForegroundTextSinkTests.cs`, `KeyInjectionPumpTests.cs`, `WindowOskPortTests.cs`, `CompositionRootStartupOrderTests.cs`, `TeardownSequenceTests.cs` (kolejność zwalniania z kolejką zaraz po `foregroundText`), oba `.csproj` (link pliku kolejki) -- testy wszystkich wierszy macierzy I/O na fałszywych delegatach: dwa wątki → jedna kolejność wywołań i odstęp ≥ `minGap` między kolejnymi wysyłkami (`SendKey` i znak przeplatane), odrzucenie bramką nie restartuje odstępu, wszystkie wysyłki z wątku `input-injection`; `Dispose` z zawieszonym delegatem i budżetem np. 200 ms wraca w budżecie z jednym `warn inputInjectionShutdownTimedOut`, normalny `Dispose` bez wpisu; zamknięty producent porzuca tylko swoje pozycje; port: ten sam właściciel → sink wołany, inny/0/wyjątek → brak wywołania i `targetChanged`, brak delegata → jak dziś; zmiana okna na wierzchu przy tym samym uchwycie celu → `foregroundMismatch` i zero wysyłek. Dotychczasowe testy sinka i pompy zachowują sens na wspólnej kolejce. `CompositionRootStartupOrderTests`: kolejka startuje przed `new WindowOskPort(` i routerem, sink i pompa dostają tę samą zmienną kolejki, port dostaje `Win32ForegroundTarget.OwnerOf`, regex teardownu z kolejką po `foregroundText`.
- [ ] `tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs` -- `NewSink` i pomiar opt-in budują sink na własnej `InputInjectionQueue` z tym samym `minGap`, ze startem i zwolnieniem kolejki; asercje, `ForegroundHelper.Take` i reguły `NotepadWindow` bez zmian; dopisać asercję `Win32ForegroundTarget.OwnerOf` (okno Notatnika ≠ 0, `0` → 0) w teście bramki.
- [ ] `tools/check-osk-netflix.ps1` (i, jeśli trzeba, `tools/MediaStation.Checks.psm1`, `tools/check-native-tracer.ps1`) -- parametr `-Target` (`web` domyślnie: dotychczasowy przebieg bez zmian; `foreground`: bez Edge, profilu i konta Netflixa). Scenariusz `foreground` na kafelku `native` z Notatnikiem i własnym pustym plikiem tymczasowym w `args`; exit 2 „could not run”, gdy Notatnik już działa albo `foreground.lock` jest zajęty; kroki: F1 OK na kafelku, okno z nazwą pliku w tytule na wierzchu (aktywna karta to własny plik); F2 `Keyboard` → `oskOpened` z `field: true` i `oskPanelShown {targetKind: foreground}`; F3 znacznik D-padem (litery, wariant polski long OK, „Usuń”) → dokument Notatnika zawiera dokładnie znacznik (odczyt jak `NotepadWindow.Text()`), tyle `foregroundTextSent`, ile wywołań, zero `textInsertDropped`; F4 obce okno: kontrola uruchamia osobny proces z oknem z polem tekstowym (zapisuje tylko długość tekstu do pliku dowodu), stawia je na wierzchu przy otwartej OSK, klik myszą w klawisz litery panelu → co najmniej jeden `textInsertDropped {reason: foregroundMismatch}`, długość tekstu obcego okna 0, dokument Notatnika bez zmian; F5 inne okno aplikacji: przy zamkniętej OSK w trybie `app` Ctrl+Shift+S otwiera „Zapisz jako” Notatnika (proces Notatnika), F2 i OK D-padem → `foregroundMismatch`, pole nazwy pliku dialogu i dokument bez zmian, OSK otwarta; zamknięcie OSK (F2), dialog zamknięty `WM_CLOSE`; F6 Ctrl+S w trybie `app` zapisuje własny plik, Zamknij z AppMenu kończy Notatnika jak N4 kontroli `native-tracer` (bez `taskkill`), plik usunięty w `finally`. W całym przebiegu znacznik nie jest w logu aplikacji ani w dowodach, brak `oskWindowActivated`, brak `inputInjectionShutdownTimedOut` i `targetChanged` (gałąź `targetChanged` nie występuje na żywo: tylko testy jednostkowe). Krok, którego system nie pozwala wykonać (blokada foreground, dialog się nie otworzył), to „not applicable” z powodem w dowodzie, nie porażka. Funkcje potrzebne z `check-native-tracer.ps1` przenieść do modułu (tracer importuje je stamtąd), nie kopiować. Synopsis i `.DESCRIPTION` opisują scenariusz.
- [ ] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` i `.memlog.md` -- AD-9: punkt „Zbudowane [ticket 10.9, 2026-11-25 (auto)]”: wspólna kolejka i wątek `input-injection` dla `foreground-text` i `SendKey`, odstęp między dowolnymi dwiema wysyłkami, jeden budżet wyjścia z `warn inputInjectionShutdownTimedOut`, `SimulateAlt` poza kolejką; tożsamość okna celu z chwili pokazania i powód `targetChanged` w zamkniętej liście `oskTextDropped` (:465); zdania o „jednym wątku `foreground-text`” i „trzeciej pompie” zastąpione. Wpis `event` w `.memlog.md`.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-251 `done` (wspólna kolejka, jeden budżet i `warn`); DW-247 `done` z resolution (odstęp we wspólnej kolejce; szybkie klikanie nad prawdziwym Moonlightem i Plexem to kontrola DW-248 w 10.10 i odbiorze); DW-250 Update (część „znak nie trafia do nowego okna” zbudowana: bramka `GA_ROOT` i `targetChanged`; zostają część (1) i reakcja panelu/zamknięcie, które zmieniają AD-9 i wymagają decyzji Winstona; status `open`); nowy DW-312 (low): `Win32WindowApi.SimulateAlt` woła `SendInput` poza wspólną kolejką, bez jej odstępu; właściciel `epic-moonlight-native`.
- [ ] `_bmad-output/initiative-mediastation-mvp/tickets/epic-moonlight-native/epic-moonlight-native.md` -- wpis Notes „Decision (2026-11-25 (auto), Plan 10.9, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series))”: zakres DW-250 w 10.9 (bez zmiany portu i bez nowego zamknięcia OSK; tożsamość okna z chwili pokazania i bramka `GA_ROOT`), wspólna kolejka zamiast dwóch pomp, `SimulateAlt` poza nią (DW-312), brak pytania do Winstona z tego wpisu (DW-249 nie był potrzebny).

**Acceptance Criteria:**
- Given wspólna kolejka z fałszywymi delegatami, when dwa wątki przeplatają `SendKey` i znaki OSK w znanej kolejności, then delegaty `SendInput` są wołane w tej kolejności, z jednego wątku `input-injection`, a każde dwie kolejne wysyłki dzieli co najmniej `minGap`.
- Given zawieszony delegat `SendInput`, when biegnie `TeardownSequence`, then wyjście czeka nie dłużej niż jeden budżet kolejki, a log ma dokładnie jeden `warn inputInjectionShutdownTimedOut {timeoutMs}`; przy zwykłym wyjściu takiego wpisu nie ma.
- Given OSK pokazana z celem `foreground(hwnd)`, when uchwyt nazywa już okno innego właściciela albo okno zniknęło, then sink nie dostaje znaku ani „Usuń”, a log ma `warn oskTextDropped {showId, reason: targetChanged}` bez tekstu; when na wierzchu jest inne okno najwyższego poziomu przy tym samym uchwycie celu, then nic nie jest wysłane, a log ma `textInsertDropped {reason: foregroundMismatch}`.
- Given gałąź na UM760, when biegnie `dotnet test` (całe rozwiązanie), then wszystkie testy przechodzą poza pominiętym pomiarem opt-in, a `git diff a1d44ca -- src/MediaStation.Core/Ports/` jest pusty.
- Given opublikowana aplikacja i `tools/check-osk-netflix.ps1 -Target foreground` na UM760, when biegną kroki F1-F6, then dokument własnego pliku Notatnika zawiera dokładnie znacznik wpisany pilotem, obce okno ma 0 znaków, dialog „Zapisz jako” nie dostał znaku, a kontrola kończy się exit 0 (krok niewykonalny z powodem systemowym: not applicable z zapisanym powodem).

## Implementation Notes

## Plan Change Log

## Review Triage Log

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
