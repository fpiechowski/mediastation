---
title: '`TextSink` `foreground` wpisuje znaki do okna na pierwszym planie przez `SendInput` Unicode'
type: 'feature'
ticket: '7'
created: '2026-11-14'
status: built
baseline_revision: 'ff0d7d0688500323a0239173bf209e2d9fb87086'
route: 'full'
route_source: 'auto'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/tickets/epic-osk/tickets/story-textsink-foreground-wpisuje-znaki-do-okna-na-pierwszym-plani.md'
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md'
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
  - '{project-root}/AGENTS.md'
warnings: ['oversized']
deferred:
  - summary: >-
      Osobne wywołania SendInput Unicode bez przerwy gubią znaki w Notatniku (DW-247).
    evidence: |-
      Pomiar n = 1 na przerwę; zapisane w deferred-work.md DW-247, właściciel sweep 8.11 albo odbiór epiki.
    location: >-
      src/MediaStation.App/Platform/Input/ForegroundTextSink.cs
    severity: low
  - summary: >-
      Pakiety Unicode i VK_BACK sprawdzone tylko w Notatniku; Moonlight i Plex mogą ich nie przyjąć (DW-248).
    evidence: |-
      Host alder jest wyłączony, więc nie było okna moonlight; do sprawdzenia w epic-moonlight-native i na odbiorze epiki.
    location: >-
      src/MediaStation.App/Platform/Input/KeyInjector.cs
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Problem:** OSK z celem `foreground(hwnd)` (Keyboard w `app` + `moonlight` i `native`) nie ma ujścia dla tekstu: `WindowOskPort` zapisuje `oskTextDropped noSink`, więc znaki i „Usuń” nigdzie nie trafiają, a `SendInput` Unicode nigdy nie był sprawdzony automatem (DW-10).

**Approach:** Nowy port Core `IForegroundTextSink` i jego adapter `ForegroundTextSink` w `Platform/Input`: jedna kolejka na własnym wątku, a przed każdym `SendInput` porównanie `GA_ROOT` okna na pierwszym planie z celem. Znak to `KEYEVENTF_UNICODE` down i up, „Usuń” to `VK_BACK`, wszystko ze znacznikiem `dwExtraInfo` (AD-8). `WindowOskPort` kieruje cel `foreground` do tego ujścia.

## Boundaries & Constraints

**Always:**
- Kolejność znaków i „Usuń” w jednym celu to kolejność wywołań (jedna kolejka, jeden wątek). Porównanie `GA_ROOT` stoi na wątku pompy bezpośrednio przed każdym `SendInput`, bez żadnego czekania pomiędzy (AD-9).
- Znacznik `InjectionMarker.MediaStation` w `dwExtraInfo` każdego zdarzenia, więc `InputPolicy` ich nie zamienia w Actions (AD-8).
- Log bez treści (AD-9, AD-13): sukces to `info` na wywołanie, porażka to `warn textInsertDropped {reason}` z zamkniętej listy `foregroundMismatch`, `sendFailed`; port zachowuje `oskTextDropped {showId, reason: noSink}` tylko dla celu bez uchwytu.
- Wyjątek z `SendInput` albo delegata nie opuszcza wątku pompy ani portu (AD-4).
- Cel `foreground` ma metody o nazwach innych niż `DeleteBackward` (AD-1): `TypeText` i `EraseBackward`.
- Komentarze i nazwy w kodzie po angielsku.

**Never:**
- Nie zmieniać listy CDP (AD-1) ani `IWebTextSink`; nie dotykać drogi `web`.
- Nie wysyłać żadnego znaku, gdy foreground ≠ cel (klik w OSK nad obcym oknem, DW-221, DW-227 część o uchwycie).
- Nie używać `SC_MONITORPOWER`; nie zapisywać plików tekstowych poza katalogami testów.
- Nie zamykać DW-227 (należy do 8.8) i nie zmieniać `KeyInjectionPump` (trzecia pompa idzie do decyzji sweepu 8.11, DW-25).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Znak | `TypeText(hwnd, "ą")`, foreground = cel | jedno `SendInput` z down i up `KEYEVENTF_UNICODE` (`wScan` = jednostka UTF-16), `dwExtraInfo` = znacznik; `info` bez treści | — |
| Spacja | `TypeText(hwnd, " ")` | ta sama droga Unicode, nie `VK_SPACE` | — |
| Para zastępcza | `TypeText(hwnd, "😀")` | jedno `SendInput` z czterema zdarzeniami (dwie jednostki) | — |
| Usuń | `EraseBackward(hwnd)`, foreground = cel | `VK_BACK` down i up ze znacznikiem, bez `KEYEVENTF_UNICODE` | — |
| Obce okno | foreground ≠ cel | nic nie jest wysłane; `warn textInsertDropped {reason: foregroundMismatch}` bez treści | porażka jednego znaku nie gubi następnych |
| `SendInput` zwraca mniej niż trzeba | system odrzucił wstrzyknięcie | `warn textInsertDropped {reason: sendFailed}` | — |
| Wyjątek w delegacie | `isForeground` albo `sendText` rzuca | `warn ... sendFailed`; wątek żyje | — |
| Kolejność | `TypeText "a"`, `EraseBackward`, `TypeText "b"` | wysyłki w tej kolejności | — |
| Po `Dispose` | wywołanie po zamknięciu | no-op, bez wyjątku | — |
| Cel portu OSK | `ShowOsk` z `Foreground(hwnd)`, Action z literą | `TypeText(hwnd, litera)`; „Usuń” to `EraseBackward(hwnd)`; `IWebTextSink` nie jest wołany | `Foreground` bez `Hwnd`: `oskTextDropped noSink` |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Ports/Ports.cs` -- obok `IWebTextSink` nowy `IForegroundTextSink` (`TypeText(long hwnd, string text)`, `EraseBackward(long hwnd)`).
- `src/MediaStation.App/Platform/Input/KeyInjector.cs` -- jedyne P/Invoke wstrzyknięć; `TrySendKey(vk)` już daje `VK_BACK` ze znacznikiem; dodać `TrySendUnicode(string)`.
- `src/MediaStation.App/Platform/Input/KeyInjectionPump.cs` -- wzór wątku pompy (BlockingCollection, `Dispose` z `Join`); nie zmieniać.
- `src/MediaStation.App/Platform/Input/Win32ForegroundWindow.cs` -- wzór `GetForegroundWindow` + `GA_ROOT`; nowy `Win32ForegroundTarget.IsForeground(hwnd)` obok.
- `src/MediaStation.App/Platform/Window/WindowOskPort.cs` -- `Type`/`Delete` kierują cel `Foreground` do ujścia; `DropNoSink` zostaje dla celu bez uchwytu.
- `src/MediaStation.App/CompositionRoot.cs` (ok. linii 316–330) -- budowa pompy tekstu i przekazanie do `WindowOskPort`, `Dispose` w teardown.
- `src/MediaStation.Core/Input/InjectionMarker.cs`, `InputPolicy.cs:198` -- znacznik i jego rozpoznanie (bez zmian).
- `tests/MediaStation.Core.Tests/` (`WindowOskPortTests.cs`, `KeyInjectionPumpTests.cs` jako wzór, `OskWindowSourceTests.cs`, `*.csproj` z linkami) -- testy jednostkowe; `OrchestratorOskTests.cs:145,159` już pokrywają wybór celu `native` i `moonlight`.
- `tests/MediaStation.App.Tests/` (`*.csproj` z linkami i `NativeMethods.txt`) -- test na żywo z Notatnikiem i hookiem `WH_KEYBOARD_LL`.
- `architecture-mediastation/architecture-mediastation.md` AD-9 (kontrakt `TextSink`, ok. linii 424–435) -- dopisać nazwy wpisów logu i stan zbudowany; `.memlog.md` architektury (`event`).

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Ports/Ports.cs` -- dodać `IForegroundTextSink` -- ujście celu `foreground` bez nazwy `DeleteBackward`
- [x] `src/MediaStation.App/Platform/Input/KeyInjector.cs` -- `TrySendUnicode(string)`: para down/up `KEYEVENTF_UNICODE` na jednostkę UTF-16, jedno `SendInput` -- pierwsze wywołanie Unicode
- [x] `src/MediaStation.App/Platform/Input/ForegroundTextSink.cs` -- adapter: kolejka, wątek `foreground-text`, porównanie przed każdym `SendInput`, log bez treści, `Dispose` -- kontrakt AD-9
- [x] `src/MediaStation.App/Platform/Input/Win32ForegroundTarget.cs` -- `IsForeground(hwnd)` z `GA_ROOT` obu okien -- bramka DW-221
- [x] `src/MediaStation.App/Platform/Window/WindowOskPort.cs` -- nowy parametr `IForegroundTextSink`; `Type` i `Delete` dla `Foreground` -- droga celu
- [x] `src/MediaStation.App/CompositionRoot.cs` -- złożenie i zwolnienie -- wpięcie do produktu
- [x] `tests/MediaStation.Core.Tests/ForegroundTextSinkTests.cs`, `WindowOskPortTests.cs`, `*.csproj` -- macierz I/O, kolejność, `Dispose`, kierowanie celu, brak `IWebTextSink` dla `foreground`, brak treści w logu
- [x] `tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs`, `*.csproj`, `NativeMethods.txt` -- test z prawdziwym Notatnikiem: tekst „ąćęłńóśźż” + spacja + jedno „Usuń”, `WM_GETTEXT`, hook bez Action, przypadek obcego okna na wierzchu
- [x] architektura AD-9 + `.memlog.md` -- nazwy wpisów i stan zbudowany (reguła „Zmiana AD w budowie”); `deferred-work.md` DW-10 `Update`; plan: notatka o trzeciej pompie dla DW-25

**Acceptance Criteria:**
- Given Notatnik uruchomiony przez test i na pierwszym planie, when `TextSink` `foreground` z celem jego okna wpisuje „ąćęłńóśźż”, spację i jedno „Usuń”, then treść kontrolki (`WM_GETTEXT`) to dopisany tekst bez ostatniego znaku, hook procesu nie dał żadnej Action, a log ma wpis bez treści.
- Given cel to okno Notatnika, a na pierwszym planie jest inne okno, when `TextSink` dostaje znaki i „Usuń”, then nic nie trafia do żadnego okna, a log ma `warn textInsertDropped` z `foregroundMismatch` bez treści.
- Given OSK z celem `foreground(hwnd)`, when panel przyjmie literę albo „Usuń”, then port woła `IForegroundTextSink` z tym `hwnd`, a `IWebTextSink` nie jest wołany.

## Implementation Notes

Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series), ustalone na starcie poleceniem z AGENTS.md; jedyna sesja na żywej maszynie. Zmieniono (kod): `IForegroundTextSink` w `Ports.cs`; `KeyInjector.TrySendUnicode`; `ForegroundTextSink` (kolejka, wątek `foreground-text`, porównanie tuż przed `SendInput`, log bez treści, `Dispose`); `Win32ForegroundTarget.IsForeground` (`GA_ROOT` obu okien, `hwnd` 0, zniszczone okno i brak okna na wierzchu to „obce”); `WindowOskPort` (nowy parametr `IForegroundTextSink`, `Type` i `Delete` dla `Foreground` z `Hwnd`, `DropNoSink` tylko dla celu bez uchwytu); `CompositionRoot` (sink budowany i startowany przed portem); `TeardownSequence` (nowy opcjonalny slot `foregroundText` zaraz po porcie OSK, sześć testów kolejności zaktualizowanych i jeden dodany).
- Nazwy wpisów logu (decyzja (auto), 2026-11-14, wpisane w AD-9): `info foregroundTextSent {op: type|erase}` na wywołanie; `warn textInsertDropped {reason: foregroundMismatch|sendFailed}`; `src` `input`. Pusty tekst nic nie robi i niczego nie loguje.
- Pomiar, którego plan nie przewidział (decyzja (auto), 2026-11-14): kilka osobnych wywołań `SendInput` Unicode wysłanych bez przerwy gubi znaki w Notatniku, a przy przerwie od 2 ms dochodzą wszystkie (n = 1; para zastępcza i kilka znaków w jednym wywołaniu działają). Test na żywo wysyła więc klawisze po jednym i czeka na każdy (30 ms przerwy), jak robi to klawiatura; sprawa zapisana jako DW-247, bez zmiany kontraktu sinka (plan: jedno `SendInput` na wywołanie, bez czekania między sprawdzeniem a wysyłką).
- Test na żywo (`ForegroundTextSinkNotepadTests`, `MediaStation.App.Tests`): trzy przypadki na prawdziwym Notatniku uruchamianym przez `Process.Start` i znajdowanym przez `EnumWindows` (nowy widoczny `Notepad` z procesu Notepad, z kontrolką `RichEditD2DPT`): (1) „ąćęłńóśźż”, spacja, litera i jedno „Usuń” dają w kontrolce `ąćęłńóśźż ` (porównanie tylko dopisanego tekstu względem stanu sprzed), hook `WH_KEYBOARD_LL` procesu z prawdziwym `InputPolicy` widział 24 zdarzenia ze znacznikiem i zero Actions (kontrola w teście: to samo zdarzenie bez znacznika daje Action), log ma 12 wpisów `info` bez treści; (2) para zastępcza z jednego wywołania; (3) własne okno testu na wierzchu: nic do niego, nic do Notatnika, nic u hooka, trzy `warn foregroundMismatch` bez treści. Test cofa wpisane znaki przez ten sam sink i zamyka tylko okno, które otworzył (`WM_CLOSE`; okno z pustą kontrolką i oknem „Zapisz?” zamyka przez UI Automation „Nie zapisuj”); po przebiegu nie został żaden proces Notatnika. Pierwsze przebiegi (przed odczekiwaniem na każdy klawisz) zostawiły w sesji Notatnika znaki w przywróconej karcie; posprzątane ręcznie (usunięte dopisane znaki, okna testu zamknięte), nic poza oknami tej sesji nie zmieniono.
- Wyniki (UM760, końcowe drzewo): `dotnet build MediaStation.slnx -c Release` 0 ostrzeżeń, 0 błędów; `dotnet test MediaStation.slnx -c Release` 3423 zielone (Core.Tests i App.Tests, w tym trzy testy z Notatnikiem, 4 przebiegi klasy z rzędu zielone); `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`, potem `tools/check-osk-netflix.ps1` kod 0 (`osk-netflix-evidence-20261114-032316`, zero `oskWindowActivated`). `tools/check-netflix-dpad.ps1` nie dotyczy: zmiana nie dotyka strony ani routingu wejścia przy polu `web`. `tools/check-netflix-pause.ps1` nie biegła (DW-166, poza `verify`).
- Przycisk Klawiatura nad prawdziwym oknem `moonlight`: nie dotyczy na tej maszynie, z przyczyny spoza kodu: Moonlight jest zainstalowany (`C:\Program Files\Moonlight Game Streaming`) i ma wpis sparowanego hosta `alder` (kafelek `moonlight-pc`), ale host jest niedostępny (port 47989 na `192.168.0.64` i w tailnecie nie odpowiada), więc nie da się ruszyć strumienia i nie ma okna `moonlight` do sprawdzenia; wybór celu `foreground` dla `moonlight` i `native` pokrywa `OrchestratorOskTests`. Punkt przechodzi do odbioru epiki na UM760 (Plex należy do epic-moonlight-native). Uwaga: warunek „nie dotyczy” z planu mówi o braku Moonlighta albo sparowanego hosta; tu host jest sparowany, ale wyłączony.
- Trzecia pompa w tle (dla decyzji sweepu 8.11, DW-25): `ForegroundTextSink` to trzecia pompa na własnym wątku obok `ActionPump` i `KeyInjectionPump`; wspólny helper kolejki z wątkiem, `Start` i `Dispose` z `Join` (te trzy klasy powtarzają ten sam szkielet) rozstrzyga sweep 8.11. `KeyInjectionPump` bez zmian.
- Dokumenty: AD-9 („Zbudowane [ticket 8.7]”, „Pomiar [ticket 8.7]”, kontrakt `TextSink`, lista „Zostają”) i `.memlog.md` architektury (`event`); `deferred-work.md`: DW-10 zamknięte z `Update`, nowe DW-247. DW-227 nie zamknięte (8.8), `KeyInjectionPump` bez zmian.

## Plan Change Log

## Review Triage Log

### 2026-11-14 — Review pass
- verdicts: 26 findings — high 0, medium 5, low 15, false 6, maybe-false 0 (wiersze zgrupowane po przyczynie; cztery soczewki zgłosiły łącznie więcej pozycji, część to ta sama przyczyna)
- findings:
  - `[medium]` `[patch]` Verification gap: `Dispose` porzucające pozycje w kolejce nie ma testu — dodany test (zablokowane pierwsze wysłanie, dwie pozycje w kolejce, `Dispose`, wysłane tylko pierwsze).
  - `[medium]` `[patch]` Verification gap: `Win32ForegroundTarget.IsForeground` sprawdzone tylko dla okna najwyższego poziomu — dodany test: kontrolka potomna Notatnika true, 0 false, zamknięte okno false.
  - `[medium]` `[patch]` Blind/Edge: testy na żywo zmieniają foreground i liczą wszystkie oznaczone zdarzenia procesu bez serializacji z innymi testami foreground — wspólna `[Collection]`.
  - `[low]` `[patch]` Edge: `NotepadWindow.Open` zostawia okno Notatnika, gdy asercja po `Process.Start` pada — sprzątanie przed rzuceniem dalej.
  - `[low]` `[patch]` Blind/Verification: komentarz `Win32ForegroundTarget` („trzy wywołania”, „owned window”) nie zgadza się z kodem — poprawiony komentarz.
  - `[low]` `[patch]` Blind: wpis `.memlog.md` i tekst AD-9 bez polskich znaków — poprawione.
  - `[medium]` `[defer]` Blind/Edge/Verification/Intent: gubienie znaków przy pozycjach wysyłanych bez przerwy (DW-247) i brak limitu wieku pozycji w kolejce — już zapisane jako DW-247 z mierzonym zakresem (n = 1), właściciel sweep 8.11 albo odbiór; bez zmiany kodu, bo klawisze OSK dzieli człowiek, a poprawka (odstęp albo scalanie) zmienia kontrakt jednej wysyłki.
  - `[medium]` `[defer]` Blind/Intent: Moonlight i Plex niesprawdzone, a Unicode `VK_PACKET` może być pominięty przez klient Moonlight — nowe DW-248 (właściciel epic-moonlight-native i odbiór); host `alder` wyłączony, więc sprawdzenie nad prawdziwym oknem `moonlight` nie biegło (odstępstwo od „nie dotyczy” z `verify`, zapisane w planie).
  - `[low]` `[reject]` Blind: DW-10 zamknięte na słabszym dowodzie niż jego `reason` — `reason` dopuszcza „jednorazowe wywołanie helpera poza testami”; ten sam `TrySendKey` i `KeyInjector` co w produkcji, układ `INPUT` potwierdzony na prawdziwym Notatniku.
  - `[low]` `[reject]` Blind/Edge: log sukcesu w tym samym `try` co wysyłka daje `sendFailed` przy wyjątku logu — `ILog` nie rzuca w praktyce, a poprawka dodawałaby gałąź.
  - `[low]` `[reject]` Blind: `Dispose` czeka do 10 s i pola `_started`/`_disposed` bez synchronizacji — ten sam wzór co `KeyInjectionPump`, wątek jest tłem, a `Start` i `Dispose` wołają kolejno CompositionRoot i teardown.
  - `[low]` `[reject]` Blind: słaba asercja w `WindowOskPortTests` i sprzężenie asercji logu Notatnika z literami w „type”/„erase” — test nadal wykrywa wyciek tekstu (kolejny test porównuje cały słownik `Data`); poprawka kosmetyczna.
  - `[low]` `[reject]` Blind: testy `CompositionRootStartupOrderTests` to dopasowania tekstu źródła — ten sam wzór, który ten plik testów stosuje od początku.
  - `[low]` `[reject]` Blind: polski tekst w komentarzu XML `TeardownSequence` — cały komentarz klasy jest po polsku, dopisek zachowuje jego język (AGENTS.md: istniejący tekst nie jest przepisywany).
  - `[low]` `[reject]` Blind: nieużywane `WM_KEYUP` i `WM_SYSKEYUP` w `NativeMethods.txt` — kosmetyka, bez skutku.
  - `[low]` `[reject]` Blind: częściowy `SendInput` może zostawić key-down bez key-up — `SendInput` wstawia zdarzenia atomowo; częściowy wynik oznacza blokadę UIPI przed wstawieniem, nie połowę pary; kompensacja dodawałaby wysyłkę klawiszy bez dowodu, że ta ścieżka istnieje.
  - `[low]` `[reject]` Edge: `GA_ROOT` zamiast `GA_ROOTOWNER` — okno należące do celu (dialog) jest „obce” i znak jest odrzucony, czyli bezpieczny kierunek; AD-9 mówi o `GA_ROOT`.
  - `[low]` `[reject]` Edge: cel `Foreground` z `Hwnd` 0 przechodzi wzorzec i daje `foregroundMismatch` zamiast `noSink` — Orchestrator tworzy cel tylko ze znanym uchwytem (`noWindow` inaczej), więc wartość 0 nie jest osiągalna.
  - `[low]` `[reject]` Edge: kolejka bez ograniczenia i bez wygaszania pozycji po zawieszonym `SendInput` — zawieszenie wymagałoby zablokowanego hooka LL; wzór `KeyInjectionPump`; część o odstępie to DW-247.
  - `[low]` `[reject]` Edge: wyścig między porównaniem a `SendInput` — AD-9 stawia porównanie bezpośrednio przed wysyłką na tym samym wątku; reszta okna to nieusuwalne ryzyko systemowe.
  - `[false]` `[reject]` Intent: „test Notatnika pomija OSK” — `verify` wprost mówi o prawdziwym `TextSink` `foreground` z celem okna Notatnika; kierowanie celu portu pokrywają testy `WindowOskPortTests`.
  - `[false]` `[reject]` Intent: „fokus po zamknięciu” bez testu — okno OSK jest `WS_EX_NOACTIVATE` i nie zmienia foreground (testy okna 8.4 i `check-osk-netflix.ps1`, zero `oskWindowActivated`); 8.7 niczego tu nie zmienia.
  - `[false]` `[reject]` Intent: „wybór celu `moonlight` i `native` bez testu w diffie” — `OrchestratorOskTests` (linie 145 i 159) już go pokrywają; `verify` mówi tylko, że `dotnet test` go pokrywa.
  - `[false]` `[reject]` Intent: uchwyt produkcyjny (dziecko albo okno z `AppWindowAttached`) nieprzetestowany — pokryte przez poprawkę z testem kontrolki potomnej powyżej.
  - `[false]` `[reject]` Intent: log sukcesu o nazwie wybranej przez diff — `verify` wymaga wpisu wstrzyknięcia bez treści; nazwa `foregroundTextSent` jest zapisana w AD-9.
  - `[false]` `[reject]` Intent: kolejność w teście na żywo (30 ms przerwy) nie dowodzi zachowania pod zaległością — to granica z DW-247, zapisana jawnie.

## Design Notes

Kolejka ma własny wątek, bo `SendInput` przy hookach LL nie może blokować wątku okna ani pętli Orchestratora. Tekst nie przechodzi przez żadną komendę ani event (AD-9). Pompa jest trzecią w tle (obok `ActionPump` i `KeyInjectionPump`); decyzję o wspólnym helperze zostawia sweep 8.11 (DW-25).

Test na żywo (decyzje auto Build lead / Orchestratora, 2026-11-14): maszyna UM760 (MEDIASTATION / F7BSI / EliteMini Series), jedyna sesja na żywej maszynie. Test sam uruchamia Notatnik (`Process.Start`) i znajduje jego okno przez `EnumWindows` (Notatnik Windows 11 jest pakietowy; nowe okno = klasa spoza zrzutu sprzed startu), porównuje tylko tekst dopisany od pustego dokumentu i zamyka wyłącznie okno, które sam otworzył (`WM_CLOSE`), bez zapisu pliku, bez `taskkill` i bez zmian w innych oknach Notatnika użytkownika. `SendInput` idzie tylko do tego okna na pierwszym planie; żadnego pliku tekstowego na dysku poza katalogami testów lub dowodów. Hook procesu testu to `WH_KEYBOARD_LL` z prawdziwym `InputPolicy` (Core) jako celem: ta sama decyzja co w `InputHub`, bez jego okna i XInput. Przypadek drugi stawia na wierzch własne okno testu (nie okno użytkownika). Bramki Netflixa: `tools/check-osk-netflix.ps1` raz (zmieniony `WindowOskPort`, kod 0); `tools/check-netflix-dpad.ps1` tylko, gdy zmiana dotknie strony albo routingu wejścia przy polu `web` (nie dotyczy tego planu). `tools/check-netflix-pause.ps1` nie jest w `verify`, nie uruchamiać (DW-166). „Nie dotyczy” wolno tylko z przyczyn spoza kodu (bramka „Kto ogląda?”, `limit`, zajęta blokada foreground, brak sesji Netflixa). Numery DW nowych wpisów od DW-247 (sprawdzić `deferred-work.md`); DW-227 należy do 8.8. Komendy `git`: tylko commity po ścieżkach, bez `git add -A`, bez merge, push i tagów; nie ruszać innych worktree.

## Verification

**Commands:**
- `dotnet test tests/MediaStation.Core.Tests` -- expected: zielone
- `dotnet test tests/MediaStation.App.Tests` -- expected: zielone, w tym test z Notatnikiem na bieżącej maszynie (UM760)
- `dotnet build src/MediaStation.App -c Release` -- expected: 0 błędów, 0 ostrzeżeń
- `tools/check-osk-netflix.ps1` -- expected: kod 0 (bramka regresji celu `web`, jeśli zmieniono `WindowOskPort`)

**Manual checks (if no CLI):**
- Przycisk Klawiatura nad prawdziwym oknem `moonlight`: „nie dotyczy” tylko bez zainstalowanego Moonlighta albo sparowanego hosta (sprawdzić i zapisać).

## Auto Run Result

**Podsumowanie.** Cel `foreground` OSK ma ujście tekstu: port Core `IForegroundTextSink` (`TypeText`, `EraseBackward`), adapter `ForegroundTextSink` w `Platform/Input` (jedna kolejka, wątek `foreground-text`, porównanie `GA_ROOT` tuż przed każdym `SendInput`, log bez treści), `KeyInjector.TrySendUnicode` (para down/up `KEYEVENTF_UNICODE`, znacznik `dwExtraInfo`) i kierowanie celu w `WindowOskPort`. DW-10 zamknięte, DW-247 i DW-248 otwarte. Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series).

**Pliki.** `Ports.cs` (nowy port), `KeyInjector.cs`, `ForegroundTextSink.cs`, `Win32ForegroundTarget.cs`, `WindowOskPort.cs`, `CompositionRoot.cs`, `TeardownSequence.cs`; testy `ForegroundTextSinkTests`, `ForegroundTextSinkNotepadTests`, `WindowOskPortTests`, `TeardownSequenceTests`, `CompositionRootStartupOrderTests`; AD-9, `.memlog.md`, `deferred-work.md`.

**Przegląd.** 26 wierszy: zastosowane patche (3 medium: test `Dispose`, test `IsForeground` dla kontrolki potomnej, serializacja testów na żywo; 3 low: sprzątanie w `NotepadWindow.Open`, komentarz `Win32ForegroundTarget`, diakrytyki w `.memlog.md`), odroczone 2 (DW-247, DW-248), odrzucone 12 low i 6 false z powodami w Review Triage Log.

**Zalecany przegląd następczy: tak.** Niesprawdzone ryzyko: pakiety Unicode i `VK_BACK` nad prawdziwym oknem `moonlight` albo Plexem (DW-248, host `alder` wyłączony) oraz zachowanie przy zaległości w kolejce (DW-247). Patche medium: 3, wszystkie w testach.

**Weryfikacja (UM760, końcowe drzewo).** `dotnet build MediaStation.slnx -c Release --no-incremental`: 0 ostrzeżeń, 0 błędów. `dotnet test MediaStation.slnx -c Release`: 3425 zielone, 0 pominiętych (w tym trzy testy z Notatnikiem, test bramki `IsForeground` i test `Dispose`). `tools/check-osk-netflix.ps1` po publish: kod 0 (`osk-netflix-evidence-20261114-032316`, zero `oskWindowActivated`), uruchomiona na kodzie produktu sprzed patchy z przeglądu, które zmieniły tylko testy i komentarze. `check-netflix-dpad.ps1` nie dotyczy (strona i routing przy polu `web` bez zmian), `check-netflix-pause.ps1` poza `verify` (DW-166). Notatnik: żaden proces po przebiegu.

**Ryzyka.** (1) Przycisk Klawiatura nad prawdziwym oknem `moonlight` nie biegł: Moonlight jest zainstalowany i sparowany z hostem `alder`, ale host jest wyłączony, więc to odstępstwo od warunku „nie dotyczy” z `verify`; idzie do odbioru epiki i DW-248. (2) Wczesne przebiegi subagenta wpisały znaki w kartę przywróconą z sesji Notatnika użytkownika; usunięte ręcznie, okna testu zamknięte. (3) Trzecia pompa w tle (DW-25) do decyzji sweepu 8.11.

## Independent review

Sesja „Review 8.7” (2026-11-14 (auto)), `bmad-review` na diffie `ff0d7d0..9125007`, pełny przegląd: soczewki adversarial (14), edge-case-hunter (10), verification-gap (4), razem 28 pozycji. Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series), ustalona poleceniem z AGENTS.md. Jedyna sesja na żywej maszynie; MediaStation nie działał, blokada foreground wolna.

**Pomiar przed triażem (UM760):** świeży start `notepad.exe` (żaden Notatnik nie był otwarty) przywraca sesję użytkownika i jako aktywną kartę pokazuje jego dokument (635 znaków; czytana była tylko długość). Stary rig pisał więc w kartę użytkownika przy każdym przebiegu, nie tylko w pierwszych, a porównanie z baseline tylko to maskowało. Notatnik otwarty na pustym pliku testu ma za to aktywną kartę testu (tytuł z nazwą pliku, 0 znaków, jedna kontrolka `RichEditD2DPT`).

### Patch
- **Test Notatnika pisał w przywróconą kartę użytkownika** (verification-gap, adversarial; podwójne `Dispose` z edge-case-hunter). `NotepadWindow` tworzy pusty plik `%TEMP%\MediaStation.App.Tests\mediastation-notepad-<id>.txt` i otwiera Notatnik na nim. Okno musi być nowe i mieć w tytule nazwę pliku, a dokument musi być pusty. Przed każdym klawiszem (`Step`, `RestoreBaseline`, seria) test sprawdza, że aktywna jest karta testu, a `Text()` nie czyta innej karty. `Dispose` jest idempotentny: zamyka tylko kartę testu przez UIA `CloseButton`, a zmienioną kartę, która nie ma `CloseButton` (zmierzone), przez Ctrl+W, tylko gdy jest aktywna, pusta i na pierwszym planie, potem „Nie zapisuj”. Dalej `WM_CLOSE` okna testu (przywrócone karty wracają bez zmian) i usunięcie pliku. Gdy plik otworzy się jako karta w oknie użytkownika, test zamyka tylko tę kartę i pada.
- **Zaległość w kolejce gubi albo podmienia znaki (DW-247)** (wszystkie trzy soczewki). Zaległość daje też `Drain` portu, a produkt ma zawsze własny hook LL. `ForegroundTextSink` trzyma co najmniej `DefaultMinGap` = 10 ms między wysyłkami (parametr konstruktora). Czeka przed porównaniem `GA_ROOT`, nie między porównaniem a `SendInput`, ponownie sprawdza `_stopping` po czekaniu, a pojedynczy klawisz po przerwie nie czeka. Testy: jednostkowy (zablokowana pierwsza wysyłka, trzy pozycje w kolejce, odstęp ≥ 80 ms przed każdym porównaniem i wysyłką), jednostkowy „klawisz po przerwie nie czeka” i na żywo `A_burst_of_keys_queued_without_waiting_reaches_a_real_notepad_in_order` (a, ł, Usuń, c, ź bez czekania → `acź`). Kontrakt AD-9 bez zmiany (jedno `SendInput` na wywołanie, porównanie tuż przed nim); zdanie stanu zbudowanego w AD-9 „Pomiar” i `Update` DW-247.
- **„Usuń” przy celu `foreground` bez uchwytu stracił test** (verification-gap): nowy `Ok_on_delete_with_a_foreground_target_without_a_handle_has_no_sink_so_it_is_dropped_with_a_warn`.
- **`OskWindowHarnessTests` mógł biec równolegle z testem, który zmienia foreground** (verification-gap): `[Collection("ForegroundHarness")]`.
- **Po zmianie nazw metod żadna reguła źródeł nie pilnowała wywołań `TypeText` i `EraseBackward`** (adversarial): nowy test `The_foreground_text_sink_is_called_only_from_the_keyboard_port` (jedyny wołający to `WindowOskPort.cs`); dopisek w komentarzu portu.
- **Port mówi „nigdy nie rzuca”, a `TypeText(null)` rzucał** (edge-case-hunter): `null` to no-op jak pusty tekst, z testem.
- **`sendFailed` nie łapie blokady UIPI, a sukces nie dowodzi doręczenia** (edge-case-hunter, adversarial). To prostuje uzasadnienie odrzucenia „częściowy `SendInput`” w Review Triage Log wyżej: `SendInput` nie zgłasza UIPI ani wartością, ani `GetLastError`. Komentarz klasy, zdanie w AD-9 i `Update` DW-248: odbiór nie bierze `foregroundTextSent` za dowód, że tekst trafił do pola.

### Defer
- Pozycje kolejki bez `showId` idą do aplikacji po `HideOsk` (edge-case-hunter, adversarial) → **DW-249** (8.8 albo 8.11; zmiana kształtu portu AD-9, decyzja Winstona).
- Cel `foreground` bez wiedzy o polu (znaki jako skróty) i cichy `foregroundMismatch`, gdy aplikacja pokaże inne okno najwyższego poziomu (adversarial, dwie pozycje) → **DW-250** (8.8/DW-227, 8.9/DW-110, odbiór).
- Dwa wątki `SendInput` bez wspólnej kolejności i odstępu; 10 s + 10 s w teardownie bez wpisu (adversarial, dwie pozycje) → **DW-251** (sweep 8.11, DW-25).
- `VK_BACK` z `wScan` 0 może być pominięty przez SDL i Qt w Moonlighcie (adversarial) → `Update` **DW-248** (sprawdzenie na odbiorze; `TrySendKey` jest wspólny z `KeyInjectionPump`).

### Reject
- Wciśnięty fizyczny Ctrl, Alt albo Win zmienia „Usuń” w Ctrl+Backspace (edge-case-hunter): OSK obsługuje pad albo pilot, a przytrzymany modyfikator to akcja tej samej osoby na jej klawiaturze. Bramka dodałaby nowy powód do zamkniętej listy AD-9.
- Wątek sinka startuje przed rejestracją teardownu (edge-case-hunter, adversarial): ten sam wzór co `windowManager.Start()` i `audioRouter.Start()` w tym samym bloku. Wątek jest tłem, a nieudany start kończy aplikację. Wspólny cykl życia pomp to DW-25.
- Hook testu liczy zdarzenia ze znacznikiem także z działającego MediaStation (edge-case-hunter): aplikacja wstrzykuje tylko na komendę (Home, `SendKey`) albo z OSK i w czasie przebiegów nie działała (sprawdzone). Obce zdarzenie dałoby głośną czerwień, nigdy fałszywą zieleń.
- Testy na żywo biegną w każdym `dotnet test` i nie patrzą na `foreground.lock` (adversarial): tak samo jak istniejące testy uprzęży foreground (`WindowManagerProbeHarnessTests`, `OskWindowHarnessTests`). Pilnuje tego reguła jednej sesji na żywej maszynie (AGENTS.md), a pomiar pauzy nie jest zaplanowany od 7.24. Zgoda przez zmienną środowiskową wycięłaby dowód z merge checks.
- `info foregroundTextSent` na każdy klawisz zdradza długość i rytm wpisywania (adversarial): wpis to decyzja AD-9 (2026-11-14 (auto)), więc zmiana wymaga zmiany AD. Te same liczby daje już `oskActionApplied {typed, deleted}` z 8.5, a treści nie ma w żadnym wpisie.

### Weryfikacja (UM760, końcowe drzewo)
- Przed każdym przebiegiem na żywo sprawdzone, że żaden proces Notatnika nie działa.
- `dotnet build MediaStation.slnx -c Release`: 0 ostrzeżeń, 0 błędów.
- `dotnet test tests/MediaStation.Core.Tests -c Release`: 3392 zielone.
- `ForegroundTextSinkNotepadTests` (5 przypadków, w tym seria bez czekania): zielone. Po przebiegu: 0 procesów Notatnika, 0 plików testu; sesja Notatnika ma 2 karty (jak przed testem) i 0 kart testu.
- `dotnet test MediaStation.slnx -c Release` (merge check): 3431 zielone, 0 pominiętych (3425 + 6 nowych). Po przebiegu sesja Notatnika znów ma 2 karty i 0 kart testu.
- `tools/check-osk-netflix.ps1`: nie uruchomiona, bo poprawki nie zmieniają `WindowOskPort` (tylko `WindowOskPortTests`), a brief wymaga jej przy zmianie `WindowOskPort`. Kod produktu tej drogi jest ten sam co przy przebiegu z budowy (`osk-netflix-evidence-20261114-032316`, kod 0).
- `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1` nie dotyczą: diff nie zmienia `tools/*.ps1`. `web/` też nie jest zmieniony. `tools/check-netflix-pause.ps1` nie biegła (DW-166).
- **Incydent w przeglądzie, posprzątany:** pierwszy przebieg poprawionego rigu (zamykanie tylko przez `CloseButton`) zostawił w sesji Notatnika 3 puste karty testu, bo zmieniona karta nie ma `CloseButton`. Jeden przebieg na starych binarkach po nieudanej kompilacji zostawił kolejne 3. Za każdym razem usunięte skryptem: Ctrl+W tylko na aktywnej, pustej karcie `mediastation-notepad-*` na pierwszym planie, potem „Nie zapisuj”. Karty użytkownika bez zmian: nadal 2, aktywna 635 znaków, plik stanu jego dokumentu (1410 B) z datą 04:37, sprzed tej sesji. Ten stan obsługuje teraz rig (ścieżka Ctrl+W), a przebiegi końcowe nie zostawiły kart.
