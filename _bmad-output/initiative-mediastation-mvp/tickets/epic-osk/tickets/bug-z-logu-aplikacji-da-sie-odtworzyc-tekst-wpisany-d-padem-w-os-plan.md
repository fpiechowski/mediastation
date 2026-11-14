---
title: 'Z logu aplikacji da się odtworzyć tekst wpisany D-padem w OSK'
type: 'bugfix'
ticket: '13'
created: '2026-11-14'
status: 'built'
baseline_revision: '60688472831bba2dd9bd3838fb6ce7761d94fbd1'
route: 'full'
route_source: 'pinned'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: [oversized]
deferred: []
---

<intent-contract>

## Intent

**Problem:** W trybie `osk` log aplikacji niesie ciąg `kind` każdej Action panelu dwa razy: wpis `action {kind, phase, source}` z `LogActionSink` (wątek pompy Actions, każdy tryb) i `oskActionApplied {showId, kind, phase, …}` z `WindowOskPort`. Każde pokazanie zaczyna z fokusem na `q`, a ruch fokusu jest deterministyczny, więc z tego ciągu da się odtworzyć wpisane klawisze (retro F25, R1). Testy prywatności sprawdzają tylko brak jednoznakowych napisów i listę pól na dublerze `LogOskPort`, a krok 8 kontroli szuka znacznika tylko jako napisu.

**Approach:** W trybie `osk` (wiersz routingu `InputRoutingState.Current.Mode`) Actions panelu (`up`, `down`, `left`, `right`, `ok`, `back`, każda faza i źródło) nie zostawiają wpisu `action`; Home i `Keyboard` zostawiają go jak dotąd. `oskActionApplied` traci `kind` i `phase`. Diagnostyczny `TracingInputTarget` (`MS_INPUT_TRACE=1`) milczy w trybie `osk`. Test na prawdziwych klasach i krok 8 kontroli odtwarzają tekst z logu przez model panelu i muszą dostać nic.

## Boundaries & Constraints

**Always:** Poza trybem `osk` wpis `action {kind, phase, source}` jest bajt w bajt jak przed zmianą, w tym samym miejscu (wątek pompy, przed `post`). Każda Action przyjęta przez panel zostawia `oskActionApplied {showId, focusChanged, typed, deleted, close}`; `oskActionDropped`, `oskPointerApplied`, `oskPanelShown`, `oskPanelHidden`, `oskOpened`, `oskClosed`, `inputRouting` bez zmian. Actions dalej idą do Orchestratora w tej samej kolejności (zmienia się tylko log). Nowe komentarze, nazwy testów i komunikaty skryptów po angielsku. AD-13 i AD-9 poprawia ta budowa według „Zmiany AD w budowie” (wpis logu) ze znacznikiem `[ticket 8.13]` i `(auto)` oraz wpisem `event` w `.memlog.md`. Commity po ścieżkach, nigdy `git add -A`. Nowe wpisy rejestru od DW-259.

**Never:** Zmiana reguły logu wejścia poza trybem `osk` (to `blocked` z pytaniem dla Winstona). Zmiana zachowania panelu (fokus startowy, ruch, warstwy, warianty), routingu, Intents, Events, kontraktów (`Action`, `SendOskAction`, AD-16) i `TextSink` `web`/`foreground`. Przeniesienie wpisu `action` do pętli Orchestratora. Zmiana `web/page` (gdyby była potrzebna: `blocked`, bo kontrola pauzy nie biegnie, DW-166, DW-230). Wpisywanie czegokolwiek w okna użytkownika (Notatnik użytkownika itp.), operacje zasilania i ekranu. Kopiowanie logów z UM760 do repo.

## I/O & Edge-Case Matrix

| Scenariusz | Stan / wejście | Oczekiwane zachowanie | Błąd |
|---|---|---|---|
| Action panelu w `osk` | `Mode = Osk`; `up/down/left/right/ok/back` × `press/repeat/long` × `remote/keyboard/gamepad` | brak wpisu `action`; Action trafia do `post` bez zmian | wyjątek `post` jak dziś (`inputHubError`) |
| Home, `Keyboard` w `osk` | `Mode = Osk` | `action {kind, phase, source}` jak dziś | — |
| Każda Action w `shell` i `app` | `Mode = Shell` albo `App` | `action {kind, phase, source}` jak dziś | — |
| `LogActionSink` bez routingu | konstruktor bez `InputRoutingState` (testy polityk, `ActionPumpTests`) | zawsze `action` jak dziś | — |
| Akcja przyjęta przez panel | `SendOskAction` aktualnego `showId` | `oskActionApplied {showId, focusChanged, typed, deleted, close}`, bez `kind` i `phase` | — |
| Akcja odrzucona / wskaźnik | inny `showId`, stara, po `HideOsk`; ruch i klik kursora | `oskActionDropped {showId, reason}`, `oskPointerApplied {…}` jak dziś | — |
| `MS_INPUT_TRACE=1` w `osk` | klawisz, raport HID | brak `keyEnter`, `keyTrace`, `hidTrace`; decyzja polityki bez zmian | wyjątek polityki: `keyTraceFailed` jak dziś |
| `MS_INPUT_TRACE=1` poza `osk` | jw. | wpisy jak dziś | — |
| Okno otwarcia (wyścig) | Action przeczytana przez pompę, gdy Orchestrator już otworzył OSK, a `SetInputRouting(osk)` jeszcze nie doszło do huba | wpis `action` z `kind` (przyjęte ryzyko, DW-259 punkt 1) | — |

</intent-contract>

## Code Map

Wiersze na `6068847`.

- `src/MediaStation.Core/Input/LogActionSink.cs` -- `Deliver` (l. 30-40) pisze `action`. Dodać opcjonalny parametr konstruktora `InputRoutingState? routing = null`; gdy `routing?.Current.Mode == InputMode.Osk` i `Kind` ∈ {`Up`, `Down`, `Left`, `Right`, `Ok`, `Back`} (bez względu na fazę: szerzej niż `IsShellAction` w `Orchestrator.Home.cs:61-68`, bo każda faza tych klawiszy niesie kierunek) — `return` bez wpisu. `Report` bez zmian. `Current` czyta pod `lock` jedną referencję (`InputRoutingState.cs:39-48`), wątek pompy nie czeka na Orchestrator.
- `src/MediaStation.Core/Input/OrchestratorActionSink.cs` -- konstruktor (l. 21-28) dostaje wymagany `InputRoutingState routing` i przekazuje go do `LogActionSink`; `Deliver` (l. 31-37) bez zmian kolejności (log, potem `post`).
- `src/MediaStation.App/CompositionRoot.cs:400` -- `new OrchestratorActionSink(log, loop.Post, routing)` (ten sam `routing`, który dostaje `InputPolicy` i `InputHub` w l. 411, 414); l. 413 -- `new TracingInputTarget(inputPolicy, log, routing)`. Tryb kalibracji (l. 165-200) bez zmian.
- `src/MediaStation.App/Platform/Input/TracingInputTarget.cs` -- `OnKey` (l. 30-54) i `OnHidConsumer` (l. 58-66): w trybie `osk` (odczyt `routing.Current` na wątku Input, czyli w chwili zdarzenia) bez wpisów `keyEnter`, `keyTrace`, `hidTrace`; `keyTraceFailed` zostaje (bez kodu klawisza). Klasa nie jest dziś w żadnym projekcie testów: zlinkować do `tests/MediaStation.Core.Tests` (wzór `<Compile Include=… Link="App\…">` w csproj l. 28-47), jeśli kompiluje się bez CsWin32; inaczej do `tests/MediaStation.App.Tests`.
- `src/MediaStation.App/Platform/Window/WindowOskPort.cs` -- `OnDeliver` (l. 405-438): z `oskActionApplied` usunąć `["kind"]` i `["phase"]` (l. 430-431), poprawić komentarz l. 426 (sekwencja `kind` też odtwarza tekst; zostaje to, co zrobił panel). Kolejność kluczy: `showId, focusChanged, typed, deleted, close`. Reszta portu bez zmian.
- `tests/MediaStation.Core.Tests/LogOskPort.cs` + `LogOskPortTests.cs` -- dubler (używany przez `OrchestratorLoopTests` l. 965-1412; `CompositionRootStartupOrderTests.cs:90` pilnuje, że produkt go nie używa): `Deliver` przestaje logować `kind` i `phase` (spójność z AD-13); test `Deliver_logs_the_kind_and_phase_of_the_action` → wpis bez `kind`/`phase`; test `Every_entry_serializes_to_json_with_only_known_non_text_fields` (l. 76-99) usunąć: zastępuje go test listy pól na prawdziwym porcie.
- `tests/MediaStation.Core.Tests/WindowOskPortTests.cs` -- `Rig` (l. 111-147) z fałszywymi oknem, WindowManagerem i sinkami, wspólny `RecordingLog`. Zastąpić `No_log_entry_of_the_port_holds_the_typed_character` (l. 574-592) testem odtworzenia (zadanie 6); `Every_applied_action_leaves_one_entry…` (l. 595-610): klucze `["showId", "focusChanged", "typed", "deleted", "close"]`; grepem znaleźć inne asercje czytające `kind`/`phase` z `oskActionApplied` w `tests/` (np. l. 913 czyta tylko `deleted` i `typed`, więc zostaje).
- `src/MediaStation.App/Shell/OskPanelModel.cs` -- wyrocznia odtworzenia (tylko do odczytu): `new OskPanelModel()` startuje na `q` (`Reset`, l. 161-168), `Apply(Action)` (l. 175-193) zwraca `OskStep(FocusChanged, Text, Close, Delete)`; ruch pionowy wybiera klawisz sąsiedniego rzędu najbliższy `_anchorX` i **nie** przesuwa kotwicy (l. 320-328), lewo/prawo ją przesuwa, przełącznik warstwy i zamknięcie rzędu wariantów ustawiają ją na nowy fokus. Układ: litery `qwertyuiop` / `asdfghjkl` / `zxcvbnm`+Usuń / 123, Spacja, Gotowe; symbole `1234567890` / `@._-` / Usuń / abc, Spacja, Gotowe; warianty `a c e l n o s z` (`OskVariants`), rząd -1, lewo/prawo w rzędzie, OK wpisuje i zamyka; szerokości 128/200/904/260, odstęp 12, rząd wyśrodkowany (`Place`, l. 381+). Tego pliku nie zmieniać.
- `tests/MediaStation.Core.Tests/LogActionSinkTests.cs`, `OrchestratorActionSinkTests.cs`, `OrchestratorLoopTests.cs:1444` -- dopisać przypadki z macierzy; `OrchestratorActionSink` wszędzie z `routing` (w `OrchestratorLoopTests` jest prawdziwy `routing`). `ActionPumpTests.cs:91`, `GamepadPolicyTests.cs:552`, `InputPolicyTests.Source.cs:243` zostają przy `new LogActionSink(log)`.
- `tools/MediaStation.Checks.psm1` -- nowa czysta funkcja `Get-OskReplayText -Steps <(kind, phase)[]>`: port `OskPanelModel.Apply` (warstwy, `CenterX` z `Place`, kotwica, warianty, Usuń kasuje ostatni znak, Spacja `' '`, Gotowe/Back nic nie wpisują); dopisać do `Export-ModuleMember` (l. 337). Reguły `tools/check-checks-module.ps1` (np. `$moved`, eksporty) muszą przejść.
- `tools/check-run-entries.ps1` -- przypadki `Get-OskReplayText` (wzór przypadków `Get-LastScreenTargets`): ciąg dzisiejszego kształtu logu `MarkerWalk` (`down, down, ok` / `up, up, ok` ×2) daje `zqzq`; ciąg słowa z kroku 5 (`123`, cyfra, `z`, Usuń, Spacja, long OK na `a`, OK na wariancie) daje oczekiwany napis; pusty ciąg daje `''`. Nagłówek `.DESCRIPTION` dopisuje te przypadki.
- `tools/check-osk-netflix.ps1` -- krok 8 (l. 1218-1233, `$script:currentStep = 'end'`): dla każdego `showId` z `oskOpened` w logu przebiegu (`Get-RunEntries -ProcessId $runId`, kolejność linii pliku) zebrać okno do `oskClosed` tego `showId` (albo końca logu); (a) `Problem`, gdy w oknie jest wpis `action` z `kind` panelu albo `oskActionApplied` z polem `kind` lub `phase`; (b) odtworzyć tekst `Get-OskReplayText` raz z `kind`/`phase` wpisów `oskActionApplied`, raz z wpisów `action` panelu w oknie, i `Problem 'the typed marker can be replayed from the app log'`, gdy któryś zawiera `$Marker`. Odtworzonego tekstu nie drukować ani nie zapisywać (tylko długość i czy zawiera znacznik, `Add-Jsonl` `stage = 'end-replay'`). Istniejące asercje napisu znacznika i `ą` (l. 1228-1233) zostają. Nagłówek (l. 60): krok 8 opisuje odtworzenie. `Press-OskKey` (l. 365-375) i kroki słowa (l. 770-804) czytają tylko `typed`, `deleted`, `focusChanged`, `close`: bez zmian.
- `tools/check-netflix-dpad/steps-11-search.ps1:45-52` -- liczy nowe `oskActionApplied` na klawisz, pól nie czyta: bez zmian (potwierdzić).
- Czytają `action` tylko poza `osk` (potwierdzić grepem, bez zmian): `tools/check-home-s10.ps1` (+ `tools/fixtures/check-home-s10.fixture.jsonl`), `check-netflix-pause.ps1`, `check-browserhost-action.ps1`, `check-watch-keys-prompt.ps1`, `check-netflix-dpad/steps-03-07-browse.ps1`, `steps-12-13-errors-back.ps1`, `steps-14-watch-keys.ps1`, `spike-3-11.ps1`; `.agents/skills/fp-acceptance/scripts/acceptance.py` (przykład `msg=action,data.kind=home` — Home zostaje).
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- AD-13 „Logi” (l. 568-574, punkt „InputHub loguje tylko Actions”): dopisać regułę trybu `osk`; AD-9 „Okno produktu [ticket 8.4]” (l. 438, „każda przyjęta Action zostawia `oskActionApplied` bez pozycji fokusu i znaku”) i „Układ panelu [ticket 8.5]” (l. 439, „Log `oskActionApplied` niesie `deleted` obok `typed`…”): pola po 8.13. `.memlog.md` obok: wpis `(event) … [ticket 8.13]`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- nowy DW-259 (format jak DW-258, l. ~2617).

## Tasks & Acceptance

Kolejność: 1 → 2 → … → 10. Wykonane zadanie oznaczyć `[x]`.

**Execution:**
- [x] `tests/MediaStation.Core.Tests/WindowOskPortTests.cs` -- najpierw, na niezmienionym kodzie: test odtworzenia z zadania 6 w wersji z dzisiejszym konstruktorem `OrchestratorActionSink(log, post)`; uruchomić go i zapisać w Implementation Notes, że pada na asercji odtworzenia (komunikat) -- dowód kryterium 4 „pada na dzisiejszym kodzie”
- [x] `src/MediaStation.Core/Input/LogActionSink.cs`, `OrchestratorActionSink.cs`, `src/MediaStation.App/CompositionRoot.cs` -- bramka trybu `osk` z Code Map, `routing` w composition root -- AC1, AC3
- [x] `src/MediaStation.App/Platform/Window/WindowOskPort.cs` -- `oskActionApplied` bez `kind` i `phase`, komentarz -- AC1, AC2
- [x] `src/MediaStation.App/Platform/Input/TracingInputTarget.cs` (+ link w csproj testów) -- cisza w `osk` -- AC1
- [x] `tests/MediaStation.Core.Tests/LogActionSinkTests.cs`, `OrchestratorActionSinkTests.cs`, `OrchestratorLoopTests.cs`, nowy test `TracingInputTarget` -- wiersze macierzy: każda kombinacja kind × phase × source w `osk`, Home/`Keyboard` w `osk`, `shell`/`app` bez zmian (pełny słownik i kolejność kluczy), bez routingu bez zmian; `post` dostaje każdą Action -- AC1, AC3
- [x] `tests/MediaStation.Core.Tests/WindowOskPortTests.cs` -- (a) test odtworzenia: jeden `RecordingLog` dla `OrchestratorActionSink(log, posted.Add, routing)` (routing zastosowany `SetInputRouting(Mode: Osk, …, epoch 1)`) i prawdziwego `WindowOskPort` z `Rig`; Actions słowa wieloznakowego z long OK na wariancie, Usuń i Spacją, źródła `remote`, `keyboard` i `gamepad`; każda Action z `posted` jako `SendOskAction(showId 1)` do portu, `RunWindowThread`; asercja, że sink wpisał słowo (`Rig.Sink.Typed`); odtworzenie: `(kind, phase)` z wpisów `action` i z `oskActionApplied`, które mają `kind`, przez nowy `OskPanelModel` → tekst; asercja: odtworzony tekst ≠ słowo i ciąg `(kind, phase)` z logu pusty; (b) test listy pól: każdy wpis portu z przebiegu (pokaz, akcje, odrzucenie, kursor, schowanie) przez `JsonLinesLog.Format` ma pola tylko z listy dozwolonej per `msg` (bez `kind`, `phase`, `key`, `text`); (c) klucze `oskActionApplied` w istniejącym teście -- AC2, AC4
- [x] `tests/MediaStation.Core.Tests/LogOskPort.cs`, `LogOskPortTests.cs` -- dubler bez `kind`/`phase`, usunięty test listy pól na dublerze -- AC4
- [x] `tools/MediaStation.Checks.psm1`, `tools/check-run-entries.ps1`, `tools/check-osk-netflix.ps1` -- `Get-OskReplayText` z przypadkami, krok 8 z odtworzeniem i asercją strukturalną -- AC5
- [x] `architecture-mediastation.md`, `.memlog.md`, `deferred-work.md` -- AD-13 i AD-9 `[ticket 8.13]` 2026-11-14 (auto), wpis `event`, DW-259 (dwa punkty z Design Notes, `owner`: Winston (AD-9/AD-13) i odbiór epiki na UM760) -- Decyzje
- [x] ten plan -- Implementation Notes: lista kontroli czytających `action`/`oskActionApplied` w `osk` z wynikiem grepa i co z nimi zrobiono (Code Map) -- AC6

**Acceptance Criteria:**
- Given prawdziwe `OrchestratorActionSink` i `WindowOskPort` na wspólnym logu z routingiem `osk`, when D-padem z pilota, klawiatury i pada wpisuje się słowo z wariantem przez long OK, Usuń i Spacją, then odtworzenie z wpisów logu przez model panelu nie daje słowa ani żadnego ciągu `(kind, phase)`, a ten sam test na `6068847` pada na asercji odtworzenia (zapis w Implementation Notes).
- Given ten sam przebieg, when czyta się wpisy, then każda Action przyjęta przez panel ma `oskActionApplied {showId, focusChanged, typed, deleted, close}` z czasem wpisu, a `oskPanelShown`, `oskPanelHidden`, `oskActionDropped` i `oskPointerApplied` mają te same pola co przed zmianą.
- Given routing `shell` albo `app` (i `LogActionSink` bez routingu), when przychodzi dowolna Action, then wpis `action` ma dokładnie `{kind, phase, source}` w tej kolejności, jak przed zmianą, a w `osk` tak samo dla Home i `Keyboard`.
- Given `tools/check-run-entries.ps1` w Windows PowerShell 5.1 i pwsh 7, when biegną przypadki `Get-OskReplayText`, then ciąg dzisiejszego kształtu logu daje znacznik `zqzq` i słowo kroku 5, a pusty ciąg nic, kod 0; `tools/check-checks-module.ps1` w obu powłokach kod 0.
- Given opublikowana gałąź na bieżącej maszynie, when E2E uruchamia raz `tools/check-osk-netflix.ps1` i `tools/check-netflix-dpad.ps1`, then obie kończą się kodem 0, krok 8 pierwszej zapisuje `end-replay` bez znacznika i bez wpisów panelu z `kind`, a kroki 1–17 drugiej przechodzą.

## Implementation Notes

Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series), 2026-11-14, gałąź `ticket/8.13-z-logu-aplikacji-da-sie-odtworzyc-tekst-wpisany`, baseline `6068847`. Notatnik użytkownika nie działał (`Get-Process notepad` puste), więc biegł pełny `dotnet test`.

**Dowód kryterium 4 (test pada na dzisiejszym kodzie).** Zadanie 1 wykonane przed zmianą kodu produkcyjnego: `The_typed_word_cannot_be_replayed_from_the_log_of_the_sink_and_the_port_in_osk_mode` z konstruktorem `OrchestratorActionSink(log, post)` na `6068847` padł na asercji odtworzenia z komunikatem `the log still holds 46 (kind, phase) pairs that replay as "ązżc "` (23 wpisy `action` + 23 `oskActionApplied` z `kind`/`phase`; słowo to cztery znaki, wariant `ą`/`ż`, Spacja i skasowany `x`). Po zmianie ten sam test zielony: ciąg `(kind, phase)` z logu jest pusty, a słowo `ązżc ` wpisało się do pola (`Rig.Sink`), każda z 23 Actions trafiła do `posted` w kolejności.

**Zmiany.** `LogActionSink(log, routing = null)`: w trybie `osk` `return` bez wpisu dla `Up/Down/Left/Right/Ok/Back` (każda faza i źródło), tryb odczytany z `routing.Current` w chwili dostarczenia przez pompę; `OrchestratorActionSink` bierze wymagany `routing` (composition root: ten sam `routing` co `InputPolicy` i `InputHub`); `WindowOskPort.OnDeliver` bez `kind` i `phase`; `TracingInputTarget(inner, log, routing)` milczy w `osk` (`keyEnter`, `keyTrace`, `hidTrace`), `keyTraceFailed` zostaje; zlinkowany do `tests/MediaStation.Core.Tests` (kompiluje się bez CsWin32), nowy `TracingInputTargetTests`. Dubler `LogOskPort` bez `kind`/`phase`, usunięty test listy pól dublera (zastąpiony testem na prawdziwym porcie). Kontrola: `Get-OskReplayText` w `tools/MediaStation.Checks.psm1` (port `OskPanelModel.Apply`, eksport + `$moved` w `check-checks-module.ps1`), 13 przypadków w `check-run-entries.ps1`, krok 8 `check-osk-netflix.ps1` (okno `oskOpened`..`oskClosed` per `showId`, trzy problemy: wpis `action` panelu, `kind`/`phase` w `oskActionApplied`, odtworzony znacznik; `end-replay` bez tekstu). AD-13, AD-9 (wpisy 8.4 i 8.5), `.memlog.md` i DW-259 zapisane `[ticket 8.13]` 2026-11-14 (auto).

**Weryfikacja na tej maszynie.** `dotnet build`: 0 ostrzeżeń, 0 błędów. `dotnet test`: 3628/3628 zielone (Core 3565, App 63). W pierwszym pełnym przebiegu jeden test z `MediaStation.App.Tests` padł, w osobnym przebiegu tego projektu i w kolejnym pełnym przebiegu przeszedł; nie udało się go zidentyfikować (wyścig równoległych projektów, nie tej zmiany: App.Tests nie dotyka `LogActionSink`, `TracingInputTarget` ani logu `oskActionApplied`). `check-checks-module.ps1` i `check-run-entries.ps1` kod 0 w Windows PowerShell 5.1 i pwsh 7; parser AST `check-osk-netflix.ps1`, `MediaStation.Checks.psm1`, `check-run-entries.ps1` 0 błędów w obu powłokach. Logikę kroku 8 sprawdziłem na syntetycznym logu w obu powłokach: stary kształt (12 `action` + 12 `oskActionApplied` z `kind`) daje `marker=True` i problemy, nowy kształt zero i `marker=False`. `git diff --stat 6068847 -- web/`: puste. Kontrola pauzy nie biegnie (DW-166, DW-230; diff nie dotyka `web/page`). E2E (`check-osk-netflix.ps1`, `check-netflix-dpad.ps1`, grep logu dnia) to etap `fp-e2e`.

**Macierz I/O (audyt).** Każdy wiersz ma test, który biegł i przeszedł: Action panelu w `osk` (teoria `A_panel_action_in_osk_mode_leaves_no_entry`, 54 kombinacje kind × phase × source; `In_osk_mode_every_panel_action_is_posted_in_order…`; `A_post_failure_in_osk_mode_still_reaches_the_pump_as_before`); Home i `Keyboard` w `osk` (`Home_and_keyboard_in_osk_mode_keep_the_action_entry`); `shell` i `app` (`Every_action_outside_osk_mode_keeps_the_action_entry_with_the_same_keys_and_order`, wszystkie `ActionKind`); `LogActionSink` bez routingu (istniejące `LogActionSinkTests` i `ActionPumpTests`, `GamepadPolicyTests`, `InputPolicyTests.Source` na `new LogActionSink(log)`); akcja przyjęta (`Every_applied_action_leaves_one_entry…` z kluczami `showId, focusChanged, typed, deleted, close`); odrzucona i wskaźnik (`Every_entry_of_the_port_in_a_whole_run_holds_only_the_fields_of_the_allowed_list`: lista pól per `msg` przez `JsonLinesLog.Format`, bez `kind`, `phase`, `key`, `text`); `MS_INPUT_TRACE` w `osk` i poza (`TracingInputTargetTests`); okno otwarcia (przyjęte ryzyko DW-259 punkt 1, bez testu poza `The_mode_is_read_at_delivery…`, który pokazuje, że tryb liczy się w chwili dostarczenia).

**Kontrole czytające `action` / `oskActionApplied` (Code Map, grep `tools/` i `.agents/skills/fp-acceptance`).**
- `tools/check-netflix-dpad/steps-11-search.ps1:45-52`: liczy nowe `oskActionApplied`, pól nie czyta: bez zmian (potwierdzone).
- `tools/check-osk-netflix.ps1` `Press-OskKey` i kroki słowa: czytają `typed`, `deleted`, `focusChanged`, `close`: bez zmian (potwierdzone); krok 8 rozszerzony.
- `check-home-s10.ps1` (+ fixture), `check-browserhost-action.ps1` (l. 391-485), `check-netflix-dpad/steps-03-07-browse.ps1`, `steps-12-13-errors-back.ps1` (l. 314-321: `back` po zamknięciu OSK w l. 231), `steps-14-watch-keys.ps1`, `check-netflix-pause.ps1`, `check-watch-keys-prompt.ps1`: czytają `action` poza `osk` (żadna nie ma OSK otwartego w chwili odczytu; `check-home-s10` i `steps-12-13` wymieniają OSK tylko w komentarzu albo przy zamknięciu): bez zmian.
- `tools/spike-3-11.ps1`: `keyEnter`/`action` dla klawisza Home (vk 0x24) poza `osk` i fixture w samym skrypcie: bez zmian.
- `.agents/skills/fp-acceptance/scripts/acceptance.py` (przykład `msg=action,data.kind=home`) i jego testy: Home zostaje w `osk`: bez zmian.
- Brak innego czytelnika `kind`/`phase` z `oskActionApplied` w `src`, `tests`, `tools`, `.agents`.

**Decyzje (2026-11-14 (auto)).** Wyciszenie dotyczy wszystkich faz kluczy panelu, nie tylko tych, które panel przyjmuje (plan, decyzja 1). Nazwa `Get-OskReplayText` przyjmuje kroki jako obiekty lub hashtable z `kind` i `phase` (małe litery z logu). `InputHub` przekazuje `traceInput ? log : null` tylko do `RawInputReader` (ślad rejestracji `rawInputRegistration`, bez kierunków): bez zmian, potwierdzone grepem.

## Plan Change Log

## Review Triage Log

### 2026-11-14 — Review pass
- verdicts: 24 findings — high 0, medium 0, low 17, false 7, maybe-false 0
- findings:
  - `[low]` `[patch]` Blind: warunek `a == x && b is P or Q or R` w `LogActionSink` wymaga nawiasów dla czytelności — priorytet jest poprawny (`is`-wzorzec wiąże `or`), nawiasy dodane wokół wzorca.
  - `[low]` `[reject]` Blind: `LogActionSink(log, routing = null)` jest otwarty na brak routingu (fail-open) — projekt planu (Code Map): `ActionPumpTests`, `GamepadPolicyTests`, `InputPolicyTests.Source` zostają przy `new LogActionSink(log)`; jedyna ścieżka produkcyjna to `OrchestratorActionSink`, który wymaga `routing` (test `Routing_is_required`); wymuszenie parametru to zmiana kilku istniejących testów i sygnatury poza zakresem, a szkoda jest hipotetyczna.
  - `[low]` `[reject]` Blind: sześć rodzajów klawiszy panelu powtórzone w kodzie, kontroli i testach; nowy `ActionKind` ominąłby bramkę — brak takiego rodzaju (enum ma 8 wartości, panel zna 6); odwrócenie reguły (wyciszyć wszystko poza Home i `Keyboard`) zmieniłoby regułę logu dla przyszłych rodzajów poza zakresem; hipotetyczne.
  - `[low]` `[reject]` Blind: `typed`/`deleted`/`focusChanged` i czasy wpisów zdradzają długość tekstu i liczbę ruchów — pola wymaga kryterium 2 ticketu; ryzyko jest nazwane w DW-259 punkt 2; wpisy wskaźnika nie mają kierunku ani pozycji (Cause Hypothesis ticketu), więc `oskPointerApplied` nie otwiera drogi odtworzenia.
  - `[low]` `[patch]` Blind: usunięta asercja „żadna wartość wpisu nie jest wpisanym znakiem” — zastąpiona listą pól zgodnie z kryterium 4, ale test całego przebiegu zyskał asercję: żadna wartość napisowa wpisu portu nie ma długości 1 ani nie równa się wpisanemu słowu.
  - `[low]` `[reject]` Blind: test odtworzenia startuje z routingiem w `osk`, bez warstwy symboli i wskaźnika, a `Assert.NotEqual` po `Count == 0` jest pusty — wyścig otwarcia jest przyjętym ryzykiem (DW-259), symbole i wskaźnik pokrywają testy modelu panelu i test listy pól; `NotEqual` jest kosmetyczny, bo pierwsza asercja rozstrzyga.
  - `[low]` `[patch]` Blind: port `Get-OskReplayText` może rozjechać się z `OskPanelModel` — dodany test `The_walks_of_the_powershell_replay_port_give_the_same_text_in_the_panel_model` (te same chody i oczekiwane teksty co w `check-run-entries.ps1`, wynik z modelu aplikacji).
  - `[low]` `[reject]` Blind: krok 8 sprawdza tylko znacznik w odtworzonym tekście — główny dowód jest strukturalny (zero wpisów `action` panelu i zero `kind`/`phase`), odtworzenie to druga linia, a częściowy wyciek zatrzymałby problem strukturalny.
  - `[false]` `[reject]` Blind: krok 8 czyta jeden proces (`$runIds[0]`) — tak samo czytają wszystkie dotychczasowe asercje kroku 8 i reszta skryptu; kontrola uruchamia jedną instancję aplikacji.
  - `[false]` `[reject]` Blind: plan ma stare `Auto Run Result`, `deferred: []`, `followup_review_recommended: false` — naprawia to Finalize tego przebiegu; poprawka dotyczyłaby samego planu (reguły triage: odrzucić).
  - `[low]` `[reject]` Blind: niezidentyfikowany test z `MediaStation.App.Tests`, który padł raz w pierwszym pełnym przebiegu — dwa kolejne pełne przebiegi i osobny przebieg projektu 63/63 zielone, przebieg miał 34 s zamiast 18 s (obciążenie równoległych projektów); bez nazwy testu nie ma co zgłaszać, a App.Tests nie dotyka zmienionych klas.
  - `[low]` `[patch]` Blind: pokrycie macierzy słabsze niż deklarowane, mylące nazwy przypadków i trzy kopie `RoutingIn` — nazwa przypadku `replay-back-without-a-row-types-nothing` zmieniona na `…-leaves-the-focus-on-q`; bramka nie zależy od fazy i źródła (a każda faza i źródło jest w teorii dla `osk`), kopie `RoutingIn` (4 linie) zostają.
  - `[low]` `[patch]` Blind: przestarzałe komentarze (CompositionRoot „Sink loguje Action”) — komentarz w `CompositionRoot.cs` mówi teraz o wyjątku w `osk`; zdania w streszczeniach klas są po angielsku obok polskich (wymóg briefu: nowy tekst po angielsku), bez zmiany.
  - `[low]` `[patch]` Blind: utrata diagnostyki Actions w `osk` bez zamiennika — zmiana wymagana przez ticket; w AD-13 dopisane „Przyjęta utrata diagnostyki” (zachowanie `long` i powtórzeń w panelu sprawdzają testy, nie log).
  - `[low]` `[reject]` Edge: Action wyprodukowana w `osk`, a dostarczona po zmianie routingu (opóźnienie pompy) dostaje wpis `action` — ta sama klasa co wyścig otwarcia (DW-259 punkt 1), wymaga pompy wolniejszej niż obsługa Back w Orchestratorze; opisane w DW-259 jako to samo w drugą stronę (patch dokumentacji), bez zmiany kodu (stempel epoki na Action to zmiana kontraktu AD-16).
  - `[false]` `[reject]` Edge: krok 8 zgłosi fałszywy FAIL na przyjętym wyścigu otwarcia — kontrola wstrzykuje klawisz dopiero po `oskOpened` i widocznym oknie (`Wait-For` na `Get-WindowVisible`, l. 433), czyli po `SetInputRouting(osk)`; Action otwierająca (`ok` na polu) jest logowana przed `oskOpened`, poza oknem.
  - `[low]` `[patch]` Edge: usunięta asercja braku wartości-znaku zastąpiona samymi nazwami pól — jak wyżej, asercja wartości dodana do testu całego przebiegu.
  - `[low]` `[patch]` Edge: test sprawdza tylko liczbę Actions w `posted`, a plan twierdzi, że kolejność jest ta sama — asercja porównuje teraz ciąg `(kind, phase)` z `WordScript`.
  - `[low]` `[reject]` Edge: `routing` opcjonalne w `LogActionSink` — jak wyżej (fail-open, projekt planu).
  - `[false]` `[reject]` Intent: odczyt ograniczony do wpisów `action` i `oskActionApplied`, inne źródła (`foregroundTextSent`, `trustedKeyDispatched`, Orchestrator) nie są skanowane testem — rozpoznanie planu i niezależny przegląd (Notes ticketu) pokrywają je grepem; wpisy te niosą tylko liczbę znaków (`foregroundTextSent {op}`) albo `Backspace`, nie kierunki.
  - `[false]` `[reject]` Intent: test jest zmontowany ręcznie (prawdziwy sink i port, fałszywe okno, routing ustawiony przed Actions), a okno otwarcia i okablowanie composition root nie są ćwiczone — to zakres kryterium 4 (prawdziwe klasy sinka i portu); okablowanie sprawdza kompilacja (wymagany parametr `routing`) i krok 8 na żywo w etapie E2E.
  - `[low]` `[reject]` Intent: wyrocznia w kontroli to osobny port PowerShell, który może się rozjechać — jak wyżej, dodany test parytetu z modelem aplikacji.
  - `[false]` `[reject]` Intent: kontrola żywa jest strukturalna i nie patrzy na `focusChanged` — pole wymagane przez kryterium 2; ryzyko w DW-259 punkt 2.
  - `[false]` `[reject]` Intent: AC6 i część żywa AC5 (kody 0 obu kontroli) nie są w diffie — należą do etapu `fp-e2e` (Verification: E2E), nie do tego etapu.

## Design Notes

**Maszyna:** UM760 (MEDIASTATION / F7BSI / EliteMini Series), sprawdzone 2026-11-14 komendą z AGENTS.md. Gałąź `ticket/8.13-z-logu-aplikacji-da-sie-odtworzyc-tekst-wpisany` od `master` `6068847`. Port CDP kafelka `netflix` 9224.

**Decyzje (2026-11-14 (auto), plan 8.13):**
1. Bramka w `LogActionSink` z trybem z `InputRoutingState` w chwili odczytu przez pompę. Odrzucone: wpis `action` w pętli Orchestratora (zmienia miejsce i kolejność wpisu poza `osk`, AC3 i Boundaries) i tryb w rekordzie `Action` (zmiana kontraktu AD-16). Wyciszane są wszystkie fazy `up/down/left/right/ok/back`, nie tylko te, które panel przyjmuje, bo każda niesie kierunek; Home i `Keyboard` zostają, bo nie wybierają klawisza.
2. `oskActionApplied` bez `kind` i `phase`: `phase: long` zdradza otwarcie rzędu wariantów, a `repeat` trzymaną strzałkę. Bez nich przesunięcie fokusu, zmiana warstwy i otwarcie rzędu dają ten sam wpis (`focusChanged: true, typed: false`).
3. `TracingInputTarget` milczy w `osk`: to diagnostyka opt-in (`MS_INPUT_TRACE=1`, ustawia ją tylko `tools/spike-3-11.ps1`), ale jej `vk` i `usage` wprost nazywają strzałki, a AC1 mówi o wszystkich wpisach.
4. Dubler `LogOskPort` też bez `kind`/`phase`, żeby żaden kod w repo nie wzorował się na starym kształcie.
5. **DW-259 (ryzyko przyjęte, do przeglądu i Winstona):** (1) wyścig otwarcia: Action przeczytana przez pompę między decyzją Orchestratora o pokazaniu a `SetInputRouting(osk)` w hubie (ta sama pętla, mikrosekundy do ms; panel jeszcze niewidoczny) ma wpis `action` z `kind`; pełne zamknięcie wymaga wpisu po decyzji Orchestratora, czyli zmiany reguły logu poza `osk`. (2) `focusChanged` (pole wymagane przez AC2) daje liczbę ruchów: znak wpisany bez ruchu od pokazania to `q`, dwa `typed` bez ruchu między nimi to ten sam klawisz; kierunków nie ma, więc odtworzenie z reprodukcji nie działa, ale te przypadki zostają. Usunięcie tego wymaga decyzji o polu `focusChanged` (AC2) albo o fokusie startowym (Boundaries).
6. Kontrola odtwarza tekst portem modelu w PowerShell (`Get-OskReplayText`), bo reprodukcja to przejście po układzie od `q`; przypadki w `check-run-entries.ps1` dowodzą, że krok 8 wykrywa dzisiejszy kształt logu. Notatki kontroli (`Note "injected <key>"`) nazywają klawisze, które kontrola sama wstrzykuje, i zmyślony znacznik z kodu kontroli: to nie log aplikacji, poza zakresem.

**Szkic bramki:**
```csharp
if (_routing?.Current.Mode == InputMode.Osk && action.Kind is ActionKind.Up or ActionKind.Down
    or ActionKind.Left or ActionKind.Right or ActionKind.Ok or ActionKind.Back)
{
    return; // the panel's own entry says what it did; a direction sequence would spell the text
}
```

**Niezależny przegląd** (Notes ticketu, `risk: high`) obowiązkowy niezależnie od `followup_review_recommended`; poza kryteriami sprawdza grep całego logu dnia z przebiegu kontroli (każdy wpis z `kind` kierunku albo OK między `oskOpened` a `oskClosed`) i czy `inputHub*`, ślad Orchestratora albo `foregroundTextSent` nie daje tego samego ciągu inną drogą (rozpoznanie planu: `OrchestratorLoop.Run` nie loguje Actions; `foregroundTextSent {op}` i `trustedKeyDispatched {key: Backspace}` dają tylko liczbę wpisanych i skasowanych znaków; `foregroundGate` tylko przy zmianie okna).

## Verification

**Commands:**
- `dotnet build` -- expected: 0 błędów
- `Get-Process notepad -ErrorAction SilentlyContinue`; gdy pusto: `dotnet test` -- expected: wszystkie zielone; gdy Notatnik użytkownika działa: nie zamykać go, `dotnet test --filter "FullyQualifiedName!~ForegroundTextSinkNotepadTests"` i zapis powodu w Implementation Notes
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1`, `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-run-entries.ps1`, `pwsh -NoProfile -File tools/check-checks-module.ps1`, `pwsh -NoProfile -File tools/check-run-entries.ps1` -- expected: kod 0 każdy
- parser AST `tools/check-osk-netflix.ps1` w obu powłokach (`[System.Management.Automation.Language.Parser]::ParseFile`) -- expected: 0 błędów
- `git diff --stat 6068847 -- web/` -- expected: puste (inaczej `blocked`, Boundaries)
- E2E (fp-e2e stage):
  - `dotnet publish -c Release -r win-x64 --self-contained`, potem `tools/check-osk-netflix.ps1` -- expected: kod 0, PASS; `measurements.jsonl` ma `end-replay` bez znacznika
  - `tools/check-netflix-dpad.ps1` -- expected: kod 0, kroki 1–17 (krok 11 w OSK)
  - `tools/check-netflix-pause.ps1` nie biegnie (DW-166, DW-230; diff nie dotyka `web/page`); „nie dotyczy” tylko z przyczyn spoza kodu (bramka profilu, `limit`, blokada foreground, brak sesji Netflixa)
  - grep logu dnia przebiegu (`%LOCALAPPDATA%\MediaStation\logs\mediastation-<data>.jsonl`, poza repo) dla każdego `showId`: zero wpisów `action` z `kind` ∈ `up/down/left/right/ok/back` i zero `oskActionApplied` z `kind`/`phase` między `oskOpened` a `oskClosed`

## Auto Run Result

Status: built. Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series), 2026-11-14, gałąź `ticket/8.13-z-logu-aplikacji-da-sie-odtworzyc-tekst-wpisany`, baseline `6068847`.

**Zmiana.** W trybie `osk` wpis `action {kind, phase, source}` dla `up/down/left/right/ok/back` (każda faza i źródło) nie powstaje (`LogActionSink` z `InputRoutingState`, tryb odczytany w chwili dostarczenia przez pompę); `oskActionApplied` traci `kind` i `phase`; `TracingInputTarget` (`MS_INPUT_TRACE=1`) milczy w `osk`. Home, `Keyboard` i każdy wpis poza `osk` bez zmian. Kontrola: `Get-OskReplayText` (port modelu panelu) i krok 8 `tools/check-osk-netflix.ps1` odtwarzają tekst z logu i zgłaszają wpisy panelu z `kind`/`phase`.

**Pliki.**
- `src/MediaStation.Core/Input/LogActionSink.cs`, `OrchestratorActionSink.cs`, `src/MediaStation.App/CompositionRoot.cs`: bramka trybu `osk`, wymagany `routing`.
- `src/MediaStation.App/Platform/Window/WindowOskPort.cs`: `oskActionApplied {showId, focusChanged, typed, deleted, close}`.
- `src/MediaStation.App/Platform/Input/TracingInputTarget.cs`: cisza w `osk`.
- `tests/MediaStation.Core.Tests/`: `WindowOskPortTests` (odtworzenie, lista pól, parytet z portem PowerShell), `LogActionSinkTests`, `OrchestratorActionSinkTests`, `OrchestratorLoopTests`, nowy `TracingInputTargetTests` (+ link w csproj), dubler `LogOskPort` i jego test.
- `tools/MediaStation.Checks.psm1`, `check-checks-module.ps1`, `check-run-entries.ps1`, `check-osk-netflix.ps1`: `Get-OskReplayText`, 13 przypadków, krok 8.
- `architecture-mediastation.md` (AD-13, AD-9), `.memlog.md`, `deferred-work.md` (DW-259), ten plan.

**Przegląd** (thorough, cztery soczewki, jedna runda): 24 wpisy, high 0, medium 0, low 17, false 7. Łatki (8 wierszy, wszystkie low): nawiasy w warunku bramki, asercja wartości w teście całego przebiegu, test parytetu portu PowerShell z modelem aplikacji, asercja kolejności `posted`, komentarz w `CompositionRoot`, zdanie o utraconej diagnostyce w AD-13, zdanie o drugim kierunku wyścigu w DW-259, nazwa przypadku w `check-run-entries.ps1`. Odroczone: brak. Odrzucone z powodami: wiersze `reject` w `## Review Triage Log` (m.in. opcjonalny `routing` jako projekt planu, pola wymagane kryterium 2, zakres etapu E2E).

**Zalecenie przeglądu uzupełniającego:** `followup_review_recommended: false` (żadnej łatki `high`, mniej niż dwie `medium`). Niezależny przegląd w osobnej sesji pozostaje obowiązkowy z decyzji Ticket leada (poniżej).

**Weryfikacja.** `dotnet build` 0 ostrzeżeń i błędów; `dotnet test` 3635/3635 (Notatnik nie działał); `check-checks-module.ps1` i `check-run-entries.ps1` kod 0 w Windows PowerShell 5.1 i pwsh 7; parser AST trzech skryptów 0 błędów w obu powłokach; krok 8 na syntetycznym logu w obu powłokach (stary kształt: problemy, nowy: zero); `git diff --stat 6068847 -- web/` puste. Test odtworzenia padł na `6068847` (komunikat w Implementation Notes). E2E (`check-osk-netflix.ps1`, `check-netflix-dpad.ps1`, grep logu dnia) zostaje dla etapu `fp-e2e`; kontrola pauzy nie biegnie (DW-166, DW-230).

**Ryzyka resztkowe.** DW-259: wyścig otwarcia i zamknięcia (wpis `action` z `kind`), liczba ruchów z `focusChanged`; port PowerShell modelu panelu (chroni go test parytetu); okablowanie `routing` w composition root sprawdza dopiero krok 8 na żywo.

`also_consider` dla niezależnego przeglądu (obowiązkowego, decyzja Ticket leada 2026-11-14 (auto)): prywatność wpisywanego tekstu (wyszukiwania, PIN profilu) przez log aplikacji i dowody kontroli, w szczególności dwa ryzyka przyjęte w DW-259: wyścig otwarcia (Action przeczytana przez pompę przed `SetInputRouting(osk)` w hubie) i liczba ruchów z `focusChanged` (znak `q` bez ruchu od pokazania, powtórzony klawisz); do tego grep logu dnia z Notes ticketu.

## E2E checks

Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series), HEAD `979b8e69cd09cbfba9a58d0ea4cee62fadf7a552`, 2026-11-14 ok. 13:15-13:27 (czas lokalny). Publish: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` kod 0. `git diff --stat 6068847 -- web/` puste (kontrola pauzy nie biegnie, DW-166, DW-230).

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| Klawiatura OSK nad polem Netflixa, krok 8: brak wpisów panelu z `kind`, brak `kind`/`phase` w `oskActionApplied`, brak znacznika w odtworzeniu | `tools/check-osk-netflix.ps1` | pass (kod 0, VERDICT PASS) | `%LOCALAPPDATA%\MediaStation\logs\osk-netflix-evidence-20261114-121843`; krok 8: "keyboard shows in the app log: 11; action entries of panel keys inside them: 0; oskActionApplied with kind or phase: 0; replayed text holds the marker: False"; `measurements.jsonl` `end-replay`: shows 11, panelActionEntries 0, oskActionAppliedWithKind 0, replayLengthFromAction 0, replayLengthFromApplied 0, replayHoldsMarker false. Jedyne ostrzeżenie: `appIconMissing` x1. |
| Kroki 1-17 D-pada Netflixa | `tools/check-netflix-dpad.ps1` | fail (kod 1, VERDICT FAIL, 2 problemy) | `%LOCALAPPDATA%\MediaStation\logs\netflix-dpad-evidence-20261114-122201` |
| Kontrola pauzy | nie biegnie (DW-166, DW-230) | not-applicable | diff nie dotyka `web/page` |

### Fail: `check-netflix-dpad.ps1` krok 13 `back-watch`
- Oczekiwane: po `back` na ekranie `watch` strona zgłasza `pageScreen` inny niż `watch` w ciągu 8 s.
- Zaobserwowane: `PROBLEM: back-watch: no pageScreen other than watch within 8 s`, potem `run aborted: Exception calling "GetResult" ... Operacja została anulowana.` Kroki do 13 (w tym `back-search-field` z OSK i krok 11 w OSK) przeszły bez problemu. Log aplikacji: 12:25:25 `pageScreen watch`, 12:25:28 `pagePlayback playing` (Cyberpunk: Edgerunners, odc.), 12:25:29.081 `action back press keyboard`, `pageBackResult handled=true`, `backResolved outcome=handled`, `pageBackDelivered`; potem żaden `pageScreen` do `stop` o 12:25:47.
- Przyczyna (domysł): ścieżka Back na ekranie `watch` działa w trybie `app`, którego diff nie zmienia (wpis `action` poza `osk` jest bez zmian i jest w logu); wygląda na zachowanie odtwarzacza Netflixa po Back (strona obsłużyła Back, ale nie zmieniła ekranu w 8 s), niezwiązane z logowaniem OSK. Nie sprawdzono na `6068847` ani drugim przebiegiem (brief: raz na gałęzi), więc nie jest to dowiedzione; krok 13 jest znanym czerwonym? Nie znaleziono wpisu DW dla `back-watch` (grep `deferred-work.md`).

E2E verdict: fail

### Attempt 2

Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series), HEAD `028611476b35d69de7d6474805c91e78af7395e4`, 2026-11-14 ok. 13:27-13:34 (czas lokalny). Publish: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` kod 0; pierwszy start potwierdza `msg=start` z `version` `1.0.0+028611476b35...`. Kontrola pauzy nie biegnie (DW-166, DW-230); `git diff 6068847 --stat` nie obejmuje `web/`.

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| Klawiatura OSK nad polem Netflixa, krok 8: brak wpisów panelu z `kind`, brak `kind`/`phase` w `oskActionApplied`, brak znacznika w odtworzeniu | `tools/check-osk-netflix.ps1` | pass (kod 0, VERDICT PASS) | `%LOCALAPPDATA%\MediaStation\logs\osk-netflix-evidence-20261114-122712`; krok 8: "keyboard shows in the app log: 11; action entries of panel keys inside them: 0; oskActionApplied with kind or phase: 0; replayed text holds the marker: False"; jedyne ostrzeżenie `appIconMissing` x1 |
| Kroki 1-17 D-pada Netflixa | `tools/check-netflix-dpad.ps1` | fail (kod 1, VERDICT FAIL, 1 problem) | `%LOCALAPPDATA%\MediaStation\logs\netflix-dpad-evidence-20261114-123027` |
| Kontrola pauzy | nie biegnie (DW-166, DW-230) | not-applicable | diff nie dotyka `web/page` |

#### Fail: `check-netflix-dpad.ps1` krok 13, podkrok `back-title`
- Oczekiwane: po `back` na ekranie `title` strona zgłasza `pageScreen browse` w ciągu 8 s.
- Zaobserwowane: `VERDICT FAIL (1 problems)`, `[13] run aborted: back-title: no pageScreen browse within 8 s`; kroki 1-12 i podkroki `back-modal` kroku 13 przeszły, w tym `back-watch` z próby 1 nie został osiągnięty (krok przerwany wcześniej), kroki 14-17 nie biegły. Log aplikacji (`mediastation-2026-11-14.jsonl`): 12:33:39.219 `pageScreen title`; 12:33:41.548 `action back press keyboard`; 12:33:42.065 `appStateChanged foreground->background cause TimerElapsed`; 12:33:42.066 `backTimeout cmdId 194` (warn); 12:33:42.291 `pageBackResult handled=true`, `backResolved outcome=staleAnswer`; 12:33:42.614 `pageScreen modal`; potem żaden `browse` do `stop` 12:33:50.
- Przyczyna (domysł): odpowiedź strony na Back doszła po ok. 0,5 s, czyli po limicie `backTimeout`, więc Orchestrator uznał ją za spóźnioną i zepchnął aplikację w tło, a Netflix cofnął kartę tylko do `modal`. To opóźnienie strony Netflixa, nie logowanie. Diff zmienia w `LogActionSink` i `OrchestratorActionSink` wyłącznie to, że w trybie `osk` wpis `action` klawisza panelu nie powstaje; w trybie `app` wpis `action back` jest (12:33:41.548), a ścieżka Back (`BackPolicy`, `OrchestratorLoop`, `web/`) nie jest w diffie.
- Powtarzalność: dwa przebiegi na gałęzi, oba padły w kroku 13 na Back, ale w różnych podkrokach (próba 1: `back-watch`, próba 2: `back-title`); nie ma jednego powtarzalnego podkroku. Wzorzec zgadza się z DW-90 (zamknięte 2026-11-09 jako jedno wystąpienie `back-title`, bez powtórzenia). Nie sprawdzono na `6068847`, więc przyczyna spoza kodu nie jest dowiedziona; brief zabrania `not-applicable` bez dowodu.

E2E verdict: fail

### Attempt 3

Decyzja Build leada (2026-11-14 (auto)): próby 1 i 2 padły w kroku 13 (Back) w różnych podkrokach; diff wycisza log tylko w trybie `osk`, krok 13 biegnie w `app`. Próba 3: jeden przebieg `check-netflix-dpad.ps1` na gałęzi; kod 0 zamyka wynik `pass`, a przy porażce byłby jeden przebieg na bazie `6068847` (nie był potrzebny).

Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series), HEAD `106c6105a5487f95e5d1166cc7670f0c15e5de9f`, 2026-11-14 ok. 14:36-14:42 (czas lokalny; w logu UTC 12:36-12:42). Publish z HEAD: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` kod 0; start potwierdza `msg=start` z `version` `1.0.0+106c6105a548...` (pid 23108, 12:41:49Z). Kontrola pauzy nie biegnie (DW-166, DW-230); diff nie obejmuje `web/`.

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| Kroki 1-17 D-pada Netflixa | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` | pass (kod 0, VERDICT PASS, 0 problemów) | `%LOCALAPPDATA%\MediaStation\logs\netflix-dpad-evidence-20261114-123646`; krok 13: `back-watch`, `back-root-browse`, `back-root-gate`, `back-root-error`, `back-deadline` (516 ms) i `back-end` bez problemu; kroki 14 (klawisze watch), 16 (Home) i 17 (restart) przeszły; krok 15 `not applicable, no -EpisodePrompts` |
| Klawiatura OSK nad polem Netflixa, krok 8 | `tools/check-osk-netflix.ps1` | pass (próby 1 i 2, kod 0; w próbie 3 nie powtarzany, brief: tylko D-pad) | dowody z prób 1 i 2 powyżej |
| Kontrola pauzy | nie biegnie (DW-166, DW-230) | not-applicable | diff nie dotyka `web/page` |

Wnioski: krok 13 Back przeszedł na HEAD gałęzi w próbie 3, więc porażki z prób 1 i 2 to nieregularne opóźnienie Backa Netflixa (wzorzec DW-90), nie regresja diffu; baseline `6068847` nie był potrzebny.

E2E verdict: pass

## Independent review

Sesja „Review 8.13: Z logu aplikacji da się odtworzyć tekst wpisany D-padem w OSK”, 2026-11-14 (auto). Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series). `bmad-review` na diffie gałęzi `ticket/8.13-z-logu-aplikacji-da-sie-odtworzyc-tekst-wpisany` względem `master` (baza `6068847`, HEAD przed przeglądem `0be5eb7`), pełny przegląd: soczewki adversarial (14), edge-case-hunter (7, z tym planem jako `claims`), verification-gap (4); structure i prose nie dotyczą diffu kodu. 25 znalezisk: 15 patch, 9 defer (DW-260, DW-261, DW-262), 1 reject. Nakładanie się soczewek: A7 = E5 = V4 (odtworzenie w kroku 8 nie może samo zgłosić problemu), A8 = E6 (test parytetu kopiuje 7 z 13 chodów), A6 = E4 (krok 8 nie widzi innych wpisów z klawiszem), A4/A5 = E2/E3 (wyścig otwarcia).

**Grep logu dnia (Notes ticketu, Verification).** Skrypt poza repo przeczytał cały `%LOCALAPPDATA%\MediaStation\logs\mediastation-2026-11-14.jsonl` (25 091 linii, 0 nieparsowalnych), podzielił go na procesy po wpisach `start` i w każdym oknie `oskOpened`..`oskClosed` policzył wpisy z `kind` kierunku albo OK i pola `kind`/`phase`/`key`/`vk`/`usage`/`text`. Przebiegi z wersją z gałęzi (`979b8e6`: pid 54056 `check-osk-netflix`, 18476 `check-netflix-dpad`; `0286114`: 27820, 60280; `106c610`: 5664): zero wpisów `action` z `kind` panelu i zero `oskActionApplied` z `kind`/`phase` w 33 pokazach. W oknach są tylko `action` Home (`exit`), `pageActionDelivered {key: ok}` (potwierdzenie OK, które otworzyło panel, wysłanego przed `oskOpened`), `oskPointerApplied` (bez pozycji), `inputRouting`, `foregroundGate` i wpisy strony. Przebiegi sprzed zmiany (np. pid 62952, `efc2264`) mają po 67 wpisów `action` i 67 `oskActionApplied` z `kind` na 11 pokazów. Inne drogi: `inputHub*` nie niesie Actions, `OrchestratorLoop` ich nie loguje, `foregroundTextSent`/`trustedKeyDispatched` niosą tylko operację albo `Backspace`, `shellActionDropped {kind, phase}` nie powstaje w `osk` (Actions idą do panelu), `LogRawInputSink` (`vk`, `usage`) działa tylko w `--calibrate-input`. Dowody kontroli (`measurements.jsonl` obu katalogów `osk-netflix-evidence-20261114-12*` i `netflix-dpad-evidence-20261114-12*`): bez klawiszy panelu; `watch-keys-panel-walk` to tryb `app`; zrzuty `osk-word`/`osk-typed` pokazują tylko zmyślony znacznik kontroli (Design Notes 6).

**Triage** (A adversarial, E edge-case-hunter, V verification-gap):

- `[patch]` V1: nic nie pilnowało, że sink i ślad wejścia dostają tę samą kopię routingu, którą stosuje `InputHubRoutingPort` (świeża kopia zostałaby w `shell` i wszystko wróciłoby do logu). Test źródła `The_action_sink_and_the_input_trace_read_the_routing_that_the_routing_port_applies` w `CompositionRootStartupOrderTests` (kolejność `var routing` → port → sink → ślad → hub, brak drugiej kopii między nimi).
- `[patch]` V2: test odtworzenia stawia routing ręcznie i patrzy tylko na `action`/`oskActionApplied`. Nowy test `Once_the_keyboard_is_open_no_entry_of_any_source_carries_a_panel_key` w `OrchestratorLoopTests`: prawdziwa pętla, `CommandRouter`, `InputHubRoutingPort` i `OrchestratorActionSink` na jednej kopii routingu; po `oskOpened` siedem Actions panelu (każde źródło, fazy press/repeat/long) z sinka dochodzi do panelu jako `SendOskAction`, a żaden wpis żadnego źródła po `oskOpened` nie ma `kind` panelu, `phase`, `key`, `vk` ani `usage`. Mutacja (sink na osobnej `new InputRoutingState()`) daje czerwony test z `input/action carries the panel kind Down`.
- `[patch]` V3, E1, E4, A6: skan kroku 8 był w skrypcie bez testu, pokaz bez `oskClosed` biegł do końca logu, a inne wpisy z klawiszem i nowe pola portu przechodziły. Skan jest teraz funkcją `Get-OskShowLeaks` w `tools/MediaStation.Checks.psm1` (eksport i `$moved` w `check-checks-module.ps1`): pokaz bez `oskClosed` kończy się przed następnym `oskOpened`; poza dawnymi licznikami liczy `otherKeyEntries` (każdy inny wpis z `kind` panelu albo `vk`/`usage`, np. `shellActionDropped`, `keyTrace`, `hidTrace`) i `fieldsOutsideList` (wpisy portu z polem spoza listy testu xunit `Every_entry_of_the_port_in_a_whole_run_holds_only_the_fields_of_the_allowed_list`); krok 8 zgłasza problem dla każdego licznika > 0 i zapisuje je w `end-replay`. 8 przypadków w `check-run-entries.ps1` (stary kształt wykryty i odtwarza `zqzq`, kształt 8.13 daje zera, wpisy poza pokazem, `oskClosed` innego `showId`, pokaz bez zamknięcia, `keyTrace`/`hidTrace`/`shellActionDropped`, pole `col`, log bez `oskOpened`). Offline na prawdziwym logu dnia, w Windows PowerShell 5.1 i pwsh 7 (`Get-RunEntries -Path`): pid 54056, 18476, 27820, 60280, 5664 dają zera we wszystkich licznikach (lista pól bez fałszywych alarmów), pid 62952 sprzed zmiany: `shows=11 action=67 applied=67 fields=67 marker=True`.
- `[patch]` A7, E5, V4: odtworzenie czyta tylko wpisy, które liczniki już zgłaszają, więc samo nie zmienia werdyktu. W nagłówku skryptu, komentarzu kroku 8 i funkcji opisane jako dowód pomocniczy; bramką są liczniki strukturalne. Odtworzenie idzie osobno dla każdego `msg` (para `action` + `oskActionApplied` tego samego klawisza to jeden krok).
- `[patch]` A8, E6: test parytetu miał 7 z 13 chodów przepisanych ręcznie. Chody i teksty są teraz w jednym pliku `tools/fixtures/osk-replay-walks.json`, który czytają `check-run-entries.ps1` i teoria xunit `The_walks_of_the_powershell_replay_port_give_the_same_text_in_the_panel_model` (`MemberData`, 13 przypadków, plus fakt na liczbę przypadków); przypadek `replay-fixture-cases` pilnuje liczby po stronie PowerShell.
- `[patch]` E7: `Report` porównuje `-eq` (bez wielkości liter); przypadki odtworzenia porównują teraz dokładnie (`CASE:` przy różnicy samej wielkości liter).
- `[patch]` A9 (część dokumentacyjna): podsumowanie `InputRoutingState` wymienia wątek pompy jako czytelnika; AD-13 mówi, że wyciszenie idzie za kopią routingu huba, a trafienie do panelu rozstrzyga `_osk` Orchestratora (dwa źródła bez gwarancji kolejności). Reszta w DW-261.
- `[patch]` A11: plan żądał grepu logu dnia, którego E2E nie zapisało; zrobiony w tym przeglądzie (wyżej), z przebiegami `check-netflix-dpad` włącznie.
- `[patch]` A13: zdanie AD-9 „Układ panelu [ticket 8.5]” dało się czytać odwrotnie; teraz „od [ticket 8.13] nie niesie też `kind` ani `phase`”. Wpis `event` w `.memlog.md`.
- `[defer]` A1, A2, A3 → DW-260 (severity medium, Winston): wpisany wariant daje `typed: true, focusChanged: true` (`CloseVariants`), więc log wskazuje polskie litery; wpisy Actions bez skutku dają bezwzględną kolumnę przy krawędzi; na warstwie „123” liczby ruchów zostawiają 1–2 kandydatów na cyfrę (PIN). Potwierdzone w `OskPanelModel.cs`. Poprawka zmienia kształt wpisu, którego wymaga kryterium 2 (wpis per Action z `focusChanged`), więc to decyzja AD-9/AD-13, nie łatka przeglądu.
- `[defer]` A4, A5, A10, E2, E3 → DW-261 (Winston): `Route(InputMode.Osk)` to ostatnie polecenie `OpenOsk` (potwierdzone), Actions czekające w kolejce Orchestratora za komunikatem otwarcia trafiają do panelu z wpisem `action` sprzed `oskOpened`, `inputRouting` jest logowane przed `Apply`, odrzucone `SetInputRouting(osk)` odsłoniłoby cały pokaz, ślad `MS_INPUT_TRACE` ma ten sam wyścig. Zmiana kolejności poleceń albo reguły logu na granicy trybu to Boundaries tego ticketu („Never”: routing, reguła logu poza `osk`). DW-259 dostał notkę z odsyłaczem do DW-260 i DW-261.
- `[defer]` A14 → DW-262: krok 13 `check-netflix-dpad.ps1` (Back) padł w próbach 1 i 2 w różnych podkrokach bez wpisu DW i bez przebiegu na bazie; DW-90 zamknięto jako jedno wystąpienie.
- `[reject]` A12: `Get-RunEntries` pomija linie, których nie da się sparsować. Logger pisze każdy wpis synchronicznie pod lockiem (`JsonLinesLog`), aplikacja ma jedną instancję, log dnia ma 0 nieparsowalnych linii na 25 091, a krok 8 sprawdza też znacznik na surowych liniach; przypadek jest hipotetyczny i dotyczy wszystkich kontroli, nie tego ticketu.

**Weryfikacja łatek** (UM760, commit `2531aac`): `dotnet build` 0 ostrzeżeń i 0 błędów; Notatnik nie działał (`Get-Process notepad` puste), więc pełny `dotnet test`: 3644/3644 zielone (przed przeglądem 3635; +9: test źródła, test pętli, fakt liczby chodów, 6 nowych przypadków teorii parytetu). `check-run-entries.ps1` (62 PASS) i `check-checks-module.ps1` (55 PASS) kod 0 w Windows PowerShell 5.1 i pwsh 7; parser AST `check-osk-netflix.ps1`, `MediaStation.Checks.psm1`, `check-run-entries.ps1` 0 błędów w obu powłokach. `git diff --stat 6068847 -- web/` puste. Żywa kontrola (pole `verify` ticketu, bo łatka zmienia krok 8): `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` z `2531aac` (start `version` `1.0.0+2531aac4d86c...`, pid 35856), potem raz `tools/check-osk-netflix.ps1`, 2026-11-14 15:39-15:42 UTC: kod 0, VERDICT PASS, dowody `%LOCALAPPDATA%\MediaStation\logs\osk-netflix-evidence-20261114-153904`; krok 8: „keyboard shows in the app log: 11; action entries of panel keys inside them: 0; oskActionApplied with kind or phase: 0; other entries with a panel kind or key code: 0; keyboard entries with a field outside the list: 0; replayed text holds the marker: False”, `end-replay` `{shows 11, panelActionEntries 0, oskActionAppliedWithKind 0, otherKeyEntries 0, fieldsOutsideList 0, replayLength 0, replayHoldsMarker false}`; jedyne ostrzeżenie `appIconMissing` x1. `check-netflix-dpad.ps1` nie biegł ponownie: łatki nie dotykają jego skryptów ani kodu produktu (jedyna zmiana w `src` to komentarz `InputRoutingState`); wynik E2E z próby 3 zostaje. Kontrola pauzy nie biegnie (DW-166, DW-230; diff nie dotyka `web/`).

Review verdict: pass. Łatki w commicie 2531aac; odroczone w DW-260, DW-261, DW-262; decyzje dla Winstona: DW-260 i DW-261.
