---
title: "Długi klik myszy otwiera warianty, a przytrzymane „Usuń” kasuje powtarzalnie"
type: 'feature'
ticket: 16
created: '2026-11-15'
status: built
baseline_revision: 'c4bf5686e5913584a2fa5ea3dd38ad83e8d2fee3'
route: 'full'
route_source: 'pinned'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: true
context: ['{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md']
warnings: ['oversized']
deferred: []
---

<intent-contract>

## Intent

**Problem:** Z myszy i żyroskopu nie da się otworzyć rzędu wariantów (DW-242), a przytrzymane „Usuń” kasuje jeden znak, z OK i z kliku (DW-241, DW-264). Użytkownik wybrał zmianę na odbiorze UM760 (S27 (b), (c), (d); R15).

**Approach:** Kierunek Winstona z 2026-11-15 (auto), AD-8 „Przytrzymanie w `osk`”, bez ponownego otwierania. OK w `osk` po `long` dostaje `repeat` z siatki `InputHolds`, a Orchestrator przekazuje go tylko w `osk`. Mysz mierzy panel: stan w `OskPanelController` z czasem wstrzykniętym i jednorazowy timer wątku okna. Długi klik działa w progu `longPressMs`, przed zwolnieniem. „Usuń” kasuje jeden znak w progu, a potem co `repeatIntervalMs`.

## Boundaries & Constraints

**Always:**
- Progi to `timing.longPressMs` i `timing.repeatIntervalMs` z wczytanego `input.json` (CompositionRoot podaje je portowi OSK), granica `InputPolicy.MaxRepeatHoldMs` liczona od key-down albo wciśnięcia. Żadnych własnych stałych.
- Jeden termin `long` w `InputHolds` (DW-223) bez zmian. `SyncMode` i `MaxRepeatHoldMs` kończą siatkę OK bez emisji.
- Krok z zegara myszy przechodzi przez bramkę portu jak klik (`IsUnusable`, `oskActionDropped reason: closed`).
- Log: jeden wpis na krok, który coś robi. `oskActionApplied` bez zmian. `oskPointerApplied` ma te same pola (`showId`, `event`, `focusChanged`, `typed`, `deleted`, `close`), a krok z zegara ma nową wartość `event` `hold`. Bez licznika, bez klawisza, bez pozycji (R7, lista 8.13). Kontrakt i schematy bez zmian (AD-16).
- Komentarze w kodzie po angielsku. Nowe DW biorą kolejny wolny numer z `deferred-work.md` (dziś najwyższy to DW-277).

**Never:**
- OK `repeat` w `shell` albo `app`, ani dla Back, Home, Keyboard. Droga myszy przez hook do InputHub (odrzucona w AD-8). Zegar OK w panelu.
- Zmiany: drżenie w obrębie klawisza nie przesuwa fokusu i nie kończy serii (DW-245); fokus idzie pod kursor tylko przy rzeczywistym ruchu (8.6); „Gotowe” nigdy nie zamyka OSK z przytrzymania; prawy przycisk i kółko zostają poza zakresem.
- Zmiany w `web/` (wtedy `blocked`), w `EXPERIENCE.md`, operacje zasilania lub ekranu.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| OK trzymane na „Usuń” (`osk`) | key-down, próg, key-up po 3 interwałach | `long`: 1 znak i start serii; 3× `repeat` o `tsMono` = down + `longPressMs` + n·`repeatIntervalMs`, każdy kasuje 1 znak; po key-up nic | brak |
| Fokus zmienia się w serii OK | strzałka albo ruch kursora po `long` | następne `repeat` nic nie kasują | brak |
| OK w `shell` trzymane | key-down ponad próg | samo `long`, bez `repeat` (jak dziś) | brak |
| OK `repeat` dociera w `shell` lub `app` | Action po zmianie trybu | Orchestrator odrzuca | brak |
| Zmiana trybu lub zgubiony key-up OK | `SyncMode` albo brak key-up | siatka kończy się bez emisji; bez key-up seria trwa do `MaxRepeatHoldMs` od key-down | ryzyko przyjęte w AD-8 |
| Krótki klik | Down i Up przed progiem na tym samym klawiszu | klik jak w 8.6 | brak |
| Długi klik na `a c e l n o s z` | przycisk trzymany do progu | w progu fokus na klawisz i rząd z fokusem na pierwszym wariancie, bez litery bazowej; Up nic nie robi | brak |
| Mysz trzymana na „Usuń” | trzymanie do Up | w progu 1 znak, potem 1 co `repeatIntervalMs`; koniec przy Up, zmianie klawisza pod kursorem, `Leave`, `Hide`/`Show` albo `MaxRepeatHoldMs` od Down | brak |
| Długi klik bez kroku | „Gotowe”, litera bez wariantów, „Spacja”, „123”/„abc”, klawisz rzędu wariantów | w progu tylko fokus na klawisz; Up nie jest klikiem, więc „Gotowe” nie zamyka | brak |
| Ruch przed progiem | kursor przechodzi na inny klawisz albo w przerwę | próg rozbrojony; Up na klawiszu wciśnięcia dalej klika (8.6) | brak |
| Down na klawiszu poza `CanPoint` | rząd otwarty, Down poza rzędem | próg nieuzbrojony; Up to klik, który zamyka rząd (8.6) | brak |
| Spóźniony tick | wątek okna zajęty przez kilka interwałów | jedno kasowanie, zaległe terminy pominięte | brak |
| Up po czasie progu, przed tickiem | timer spóźniony | Up wykonuje krok długiego kliku (`event` `hold`), nie klik | decyzja (auto) w Design Notes |
| Tick po `HideOsk` | `closedThrough` ≥ show | nic nie kasuje, `oskActionDropped reason: closed`, timer anulowany | bramka portu |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Input/InputHolds.cs`: `TakeDueLong`, `CollectRepeats` (tsMono `DownTimeMs + _repeatDelayMs + index·interval`, przeskok spóźnionego timera), `NewHeldKey`, `IsRepeatable` (tylko strzałki), `SyncMode`, `HeldKey`, `PendingLong` (`Deadline` − `LongPressMs` = czas key-down na zegarze providera). Jedyny właściciel reguły `long` i siatki.
- `src/MediaStation.Core/Input/InputPolicy.cs`: `OnTimer` (najpierw `SyncMode`, potem `TakeDueLong`, potem `CollectRepeats`), `OnKey` (key-up po `long` nic nie daje; autorepeat systemu połknięty bez Actions), `RequiresLongPress`. Komentarz klasy opisuje „repeat tylko strzałki”.
- `src/MediaStation.Core/Input/GamepadPolicy.cs`: `Begin(..., producesActions)`, `TryArmLong`, `ReleaseGamepadIf`. Pad dzieli `InputHolds` i `OnTimer`, więc siatka OK pada działa bez zmian tutaj; tylko to sprawdzić.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs` `OnOskAction` i `Orchestrator.Home.cs` `IsShellAction`: dziś OK tylko `press` i `long`. `IsShellAction` zostaje, bo `shell` dalej odrzuca OK `repeat`.
- `src/MediaStation.App/Shell/OskPanelModel.cs`: `Apply`, `Click`, `PointAt`, `Press`, `OpenVariants`, `CloseVariants`, `Move`, `Reset`; `OskKey.HasVariants`.
- `src/MediaStation.App/Shell/OskPanelController.cs`: `Pointer` (`_lastPosition`, `_pressed`), `Show`, `Hide`, `ResetPointer`, `Deliver(showId, action, nowMs)` (wzór wstrzykniętego czasu), `OskPointerKind`, `OskDelivery`.
- `src/MediaStation.App/Platform/Window/WindowOskPort.cs`: `IOskSurface` (zdarzenie `Pointer`), `OnPointer` (bramka `IsUnusable`, wpis `oskPointerApplied`, `["event"] = pointer.Kind`), `Perform`, `Delete`, `_nowMs` (`Environment.TickCount64`), `new OskPanelController()`.
- `src/MediaStation.App/Shell/OskWindow.xaml.cs`: `RaisePointer` z `PreviewMouseMove/LeftButtonDown/LeftButtonUp`; tu dochodzi `MouseLeave` i `DispatcherTimer`.
- `src/MediaStation.App/CompositionRoot.cs:331`: `new WindowOskPort(...)`; `config.Input.Timing` (linia 411 daje `config.Input` polityce).
- `src/MediaStation.Core/Logging/JsonLinesLog.cs:97`: enumy idą do logu w camelCase, więc wartość enumu `Hold` w polu `event` daje `hold`.
- Testy do zmiany według nowej reguły (nie usuwać przypadków, tylko odwrócić te, które przeczą AD-8): `tests/MediaStation.Core.Tests/OrchestratorOskTests.cs:359` (OK `repeat` w `osk` teraz idzie do `SendOskAction`), `OskPanelTests.cs:533` (`Long_ok_on_a_key_without_variants...` obejmuje „Usuń”). Zostają: `OrchestratorActionTests.cs:33` i `:174`, `InputPolicyTests.LongPressRepeat.cs:286` (`shell`), `OskPanelTests.cs:356` i `:567`. Wzory: `InputPolicyTests.cs:181` (`Create(InputMode.Osk)`), `OskPointerTests.cs`, `WindowOskPortTests.cs:698` (lista pól) i `:1041`.
- `tools/check-osk-netflix.ps1`: `Press-OskKey -Long` (`Send-Key -HoldMs`), krok 4.4 (pozycje `$pAt`, `$usunAt` z geometrii panelu; `mouse_event` LEFTDOWN/LEFTUP), `Test-QueryIs`, `Assert-Field`, `Add-Jsonl`, `$LongPressMs` (linia 258), końcowy krok `end-replay` (R7). Kontrola nie wypisuje tekstu pola, tylko długość i zgodność.

## Tasks & Acceptance

**Execution:**
- [ ] `tests/...` -- najpierw nowe przypadki dla wymagań 1 i 2 (polityka, Orchestrator, model, kontroler, port); uruchomić na `baseline_revision` i zapisać FAIL w Implementation Notes -- wymaganie 5 ticketu.
- [ ] `src/MediaStation.Core/Input/InputHolds.cs` -- operacja, która po emisji `long` uzbraja siatkę `repeat` na wpisie trzymanego klawisza lub przycisku (jeśli wpis wciąż jest i `Swallow`): pierwszy termin `Deadline + repeatIntervalMs`, `RepeatEndsAt` = czas key-down + `MaxRepeatHoldMs`; `HeldKey` dostaje przesunięcie pierwszego `repeat` od key-down, żeby `tsMono` n-tego był równy key-down + `longPressMs` + n·`repeatIntervalMs` (strzałki dalej `repeatDelayMs`); poprawić komentarze `IsRepeatable` i `NewHeldKey` -- jedno miejsce siatki (DW-223).
- [ ] `src/MediaStation.Core/Input/InputPolicy.cs` -- w `OnTimer`, gdy `TakeDueLong` zwróci `long` dla OK, a bieżący tryb to `osk`, wywołać tę operację; komentarz klasy -- tryb zna polityka, siatkę `InputHolds`.
- [ ] `src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs` -- `OnOskAction` przekazuje też OK `repeat` jako `SendOskAction`; komentarz -- AD-8, Orchestrator przekazuje OK `repeat` tylko w `osk`.
- [ ] `src/MediaStation.App/Shell/OskPanelModel.cs` -- OK `long` na „Usuń” kasuje 1 znak i zaczyna serię OK; OK `repeat` kasuje tylko w tej serii; serię kończy każda zmiana fokusu (strzałka, `PointAt`, warstwa, rząd), Back i `Reset`. Nowa operacja długiego kliku na klawiszu: fokus na klawisz, potem krok long OK (rząd wariantów, „Usuń” bez serii OK, reszta nic). Komentarze typów i AD-9 -- model bez zegara.
- [ ] `src/MediaStation.App/Shell/OskPanelController.cs` -- konstruktor z progami (`longPressMs`, `repeatIntervalMs`); `Pointer(pointer, nowMs)`; `Tick(nowMs)`; `HoldDeadlineMs` (najbliższy termin albo `null`); `OskPointerKind.Leave` (z okna) i `Hold` (tylko dla logu); `OskDelivery` mówi, czy krok pochodzi z przytrzymania. Reguły z macierzy; `Show` i `Hide` czyszczą przytrzymanie -- AD-8 „Mysz: zegar w panelu, krok w progu”.
- [ ] `src/MediaStation.App/Platform/Window/WindowOskPort.cs` -- `IOskSurface`: uzbrojenie jednorazowego timera na termin, anulowanie, zdarzenie upływu. Port przekazuje progi kontrolerowi i po każdym `Pointer`, `Tick`, `OnShow`, `OnHide` uzbraja albo anuluje timer według `HoldDeadlineMs`. Tick idzie przez tę samą bramkę i `Perform` co klik, z wpisem `oskPointerApplied` `event` `hold` -- jedna droga kroku.
- [ ] `src/MediaStation.App/Shell/OskWindow.xaml.cs` -- jeden `DispatcherTimer` (Stop, Interval, Start; na Tick Stop i zdarzenie); `MouseLeave` jako `Leave` -- tylko okno zna WPF.
- [ ] `src/MediaStation.App/CompositionRoot.cs` -- podać `config.Input.Timing` portowi OSK -- te same progi co InputHub.
- [ ] `tests/MediaStation.Core.Tests/` (`InputPolicyTests.LongPressRepeat.cs`, `GamepadPolicyTests.cs`, `OrchestratorOskTests.cs`, `OskPanelTests.cs`, `OskPointerTests.cs`, `WindowOskPortTests.cs`) -- pokryć każdy wiersz macierzy, OK pada w `osk`, OK `repeat` w `shell` i `app` odrzucany, listę pól logu i brak licznika; poprawić testy z Code Map -- wymagania 1–5.
- [ ] `tools/check-osk-netflix.ps1` -- w kroku 4 nowe podkroki z rekordami `Add-Jsonl`. `cursor-long-click`: mysz trzymana na `a` przez `$LongPressMs + 300` otwiera rząd (wpis `hold` z `focusChanged` true i `typed` false), pole bez zmian, Back zamyka rząd. `cursor-hold-done`: mysz trzymana na „Gotowe” ponad próg nie daje `oskClosed`. `cursor-hold-delete`: najpierw kliki dopisują 4 znaki, potem mysz trzymana na „Usuń” przez `$LongPressMs` + 2,5 × `repeatIntervalMs`. `ok-hold-delete`: to samo przez OK `Send-Key -HoldMs`. Dla obu kasowań: długość `q` maleje o ≥ 2 i o tyle, ile jest wpisów `deleted`, a pole zostaje prefiksem; potem przywrócić pole do markera. Czytać `repeatIntervalMs` z `input.json` jak `$LongPressMs`. Długość `q` mierzyć wyrażeniem strony, bez tekstu. Zaktualizować `.SYNOPSIS` -- wymaganie 5 ticketu.
- [ ] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` i `.memlog.md` -- „Zmiana AD w budowie” zgodnie z punktem „Przy budowie 8.16”: zdjąć „do zbudowania”, poprawić „Usuń” w AD-9 „Układ panelu [ticket 8.5]” i zdanie o długim kliku oraz zwolnieniu w AD-9 „Kursor w panelu [ticket 8.6]”, ze znacznikiem `[ticket 8.16]` i `(auto)`, plus wpis `event` w `.memlog.md`.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- `Update (2026-11-15, ticket 8.16)` przy DW-241, DW-242 i DW-264: co zbudowano; prawy przycisk i kółko zostają otwarte w DW-242.

**Acceptance Criteria:**
- Given otwarta OSK nad `/search?q=` Netflixa i kursor na `a`, when przycisk myszy trzymany ponad `longPressMs` i puszczony, then rząd z `ą` jest widoczny z fokusem na `ą` (zrzut `Save-Evidence` `osk-cursor-long-click` w planie), `q` się nie zmienia, a log ma jeden `oskPointerApplied` `event` `hold` z `focusChanged` true i `typed` false.
- Given pole z co najmniej 4 znakami po markerze i kursor (albo fokus D-pada) na „Usuń”, when przycisk myszy (albo OK pilota) trzymany przez `longPressMs` + 2,5 × `repeatIntervalMs`, then `q` krótszy o ≥ 2 znaki i o tyle, ile wpisów `deleted` true, a po puszczeniu przez 1 s nie ubywa już nic.
- Given otwarta OSK, when mysz albo OK trzymane ponad próg na „Gotowe”, then brak `oskClosed`, panel otwarty, `q` bez zmian.
- Given cały przebieg kontroli, when czyta się log aplikacji, then wpisy OSK mają tylko pola z listy 8.13, `end-replay` daje zera, `oskWindowActivated` = 0, a marker nie występuje w logach.
- Given `dotnet test`, when biegnie na `baseline_revision` i po zmianie, then nowe przypadki wymagań 1 i 2 padają przed zmianą i przechodzą po niej (zapis w Implementation Notes).

## Implementation Notes

Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series; komenda z AGENTS.md). Gałąź `ticket/8.16-dugi-klik-myszy-otwiera-warianty-a-przytrzymane-usun-kasuje-2`, baza `c4bf5686e5913584a2fa5ea3dd38ad83e8d2fee3`. Etap dev (2026-11-15, `bmad-build-auto`, trasa `full`, implementacja w tej sesji).

**FAIL na `baseline_revision` (wymaganie 5).** Nowe testy napisane przed kodem i uruchomione na źródłach z bazy (`dotnet test tests/MediaStation.Core.Tests --filter "FullyQualifiedName~InputPolicyTests|FullyQualifiedName~OrchestratorOskTests|FullyQualifiedName~OskPanelTests"`): 5 padło z 280. Padły: `InputPolicyTests.Held_ok_in_osk_repeats_on_the_grid_after_long_and_key_up_ends_it` (brak terminu `repeat` po `long`), `InputPolicyTests.Held_ok_in_osk_gets_one_repeat_from_a_late_timer_and_skips_the_missed_terms`, `InputPolicyTests.Held_ok_in_osk_stops_repeating_when_the_mode_leaves_osk`, `OrchestratorOskTests.Navigation_actions_go_to_the_keyboard_only(kind: Ok, phase: Repeat)` (OK `repeat` odrzucany w `osk`), `OskPanelTests.Long_ok_on_delete_deletes_one_character_and_each_ok_repeat_of_the_series_deletes_another` (long na „Usuń” nic nie robi). Testy kontrolera myszy i portu (`OskPointerTests`, `WindowOskPortTests`) używają nowego API (`OskPanelController(longPressMs, repeatIntervalMs)`, `Tick`, `IOskHoldTimer`, `OskHoldSettings`), więc na bazie się nie kompilują: to ich FAIL przed zmianą. Po zmianie: `dotnet test MediaStation.slnx` 3785 z 3785 przechodzi.

**Decyzje budowy (auto, 2026-11-15).**
- `InputHolds.ArmRepeatAfterLong(PendingLong)` uzbraja siatkę na wpisie OK po emisji `long`; `HeldKey.FirstRepeatOffsetMs` (domyślnie `null` = `repeatDelayMs`) daje `tsMono` n-tego `repeat` = key-down + `longPressMs` + n · `repeatIntervalMs`. `InputPolicy.OnTimer` woła ją tylko dla OK w `osk` (tryb zna polityka). Pad dzieli drogę bez zmian w `GamepadPolicy`.
- `WindowOskPort` dostaje opcjonalny `OskHoldSettings(LongPressMs, RepeatIntervalMs, IOskHoldTimer)`: bez niego port nie ma długiego kliku (kontroler dostaje progi nieosiągalne w praktyce, port nie uzbraja timera), więc istniejące konstrukcje portu w testach nie zmieniają zachowania. CompositionRoot zawsze go podaje (te same progi co InputHub). Interfejs `IOskSurface` bez zmian; timer to osobny `IOskHoldTimer`, który implementuje `OskWindow`.
- `UpdateHoldTimer` w porcie anuluje timer także wtedy, gdy show jest już zamknięty bramką (`closedThrough`), a okno nie zdążyło zresetować panelu, żeby po `HideOsk` nie było kolejnych ticków.
- Kontrola: kroki 4.7 (mysz: `cursor-long-click`, `cursor-hold-done`, `cursor-hold-delete`) w kroku 4 przed końcowymi asercjami M4, a `ok-hold-delete` jako krok 4c po 4b (OK daje wpisy `oskActionApplied`, które psułyby asercję M4 „wskaźnik nie daje Action” i licznik `keydown` kroku 4b). Pole czytane tylko długością i prefiksem na stronie.
- Zmiana AD w budowie wykonana: AD-8 („zbudowane”, zdanie „Przy budowie 8.16” zastąpione opisem budowy), AD-9 „Układ panelu [ticket 8.5]” i „Kursor w panelu [ticket 8.6]”, wpis w `.memlog.md`; DW-241, DW-242, DW-264 dostały `Update` (zostają `open` do odbioru UM760). Nowe DW nie powstały (najwyższy w `deferred-work.md` był DW-277; poprawione w niezależnym przeglądzie, wcześniej stało tu DW-269).
- Istniejące testy zmienione, bo przeczyły AD-8: `Osk_ok_past_the_threshold_gives_only_long_and_no_press`, dwa przypadki `Osk` w `InputPolicyTests.StaleHold.cs`, `GamepadPolicyTests.A_past_threshold_gives_only_long_and_no_press` (po `long` w `osk` termin `NextDeadline` to pierwszy `repeat`), `OrchestratorOskTests` (OK `repeat` w `osk` idzie do `SendOskAction`, `Keyboard` `repeat`/`long` dalej odrzucane), `OskPanelTests.Long_ok_on_a_key_without_variants_...` (bez „Usuń”), `OskWindowSourceTests` (okno ma `MouseLeave` i `DispatcherTimer`, bez `MouseEnter` i `CaptureMouse`).

**Pliki.** `src/MediaStation.Core/Input/InputHolds.cs`, `InputPolicy.cs`; `src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs`; `src/MediaStation.App/Shell/OskPanelModel.cs`, `OskPanelController.cs`, `OskWindow.xaml.cs`; `src/MediaStation.App/Platform/Window/WindowOskPort.cs`; `src/MediaStation.App/CompositionRoot.cs`; testy w `tests/MediaStation.Core.Tests/` (`InputPolicyTests*.cs`, `GamepadPolicyTests.cs`, `OrchestratorOskTests.cs`, `OskPanelTests.cs`, `OskPointerTests.cs`, `OskWindowSourceTests.cs`, `WindowOskPortTests.cs`); `tools/check-osk-netflix.ps1`; architektura i `.memlog.md`; `deferred-work.md`.

**Weryfikacja dev (UM760).** `dotnet build MediaStation.slnx -c Release`: 0 błędów, 0 ostrzeżeń. `dotnet test MediaStation.slnx -c Release`: 3785 z 3785. Parser AST `tools/check-osk-netflix.ps1` w `powershell -NoProfile` (5.1) i `pwsh -NoProfile` (7.7): 0 błędów. `tools/check-checks-module.ps1` przez `powershell` i `pwsh`: kod 0, „All module cases passed”. `git diff c4bf568 -- web/`: puste. Etap E2E (publikacja, `check-osk-netflix.ps1`, `check-netflix-dpad.ps1`) nie biegł w tym etapie.

## Plan Change Log

## Review Triage Log

### 2026-11-15 — Review pass
- verdicts: 31 findings — high 0, medium 3, low 14, false 14, maybe-false 0
- findings:
  - `[false]` `[reject]` Blind Hunter 1: konstruktor `OskPanelController` rzuca przy progach ≤ 0, więc `input.json` z `repeatIntervalMs: 0` przewraca start — `ConfigValidation` (`CheckPositive` dla `longPressMs`, `repeatDelayMs`, `repeatIntervalMs`) odrzuca taki config przed startem; ≤ 0 w `InputHolds` to obrona bez dojścia. Zdanie o `longPressMs` ≥ `MaxRepeatHoldMs` jest w Edge 3.
  - `[low]` `[patch]` Blind Hunter 2: `Back_and_reset_end_the_series` nie sprawdza `Reset` (po `Reset` tworzy nowy model) — test przepisany: po `Reset` wraca na „Usuń” strzałkami na tej samej instancji i sprawdza, że `repeat` nic nie kasuje.
  - `[low]` `[patch]` Blind Hunter 3: nowe komentarze w `InputPolicy` i `InputHolds` po polsku wbrew regule języków — dopisane i przepisane zdania są po angielsku, starego tekstu nie ruszano.
  - `[false]` `[reject]` Blind Hunter 4: siatka uzbrajana według trybu w chwili emisji `long`, nie w chwili key-down — `InputPolicy.OnTimer` woła najpierw `SyncMode`, który przy zmianie trybu kasuje czekający `long` (`_pending = null`), więc OK wciśnięte w `shell`, gdy w trakcie otworzy się `osk`, nie dostaje `long` ani siatki.
  - `[low]` `[reject]` Blind Hunter 5: seria myszy na „Usuń” nie sprawdza, czy klawisz jest wciąż przyjmowany (`CanPoint`), gdy pilot w trakcie otworzy rząd wariantów albo przełączy warstwę, a `FireLongClick` zaczyna serię także przy kroku `Nothing` — wymaga naraz przytrzymanej myszy i działania pilotem, a AD-8 przyjmuje „dwie niezależne serie, bez wymagań”; poprawka to dodatkowa gałąź w `Tick`.
  - `[low]` `[reject]` Blind Hunter 6: `OskPointerKind.Hold` to wartość tylko do logu w enumie wejścia — kosmetyka, nazwa i opis typu to mówią, a osobny typ dodaje powierzchnię.
  - `[medium]` `[patch]` Blind Hunter 7: `OskHoldSettings` jest opcjonalny, więc zgubiony argument w `CompositionRoot` kompiluje się i martwi mysz po cichu — dodany test `The_osk_port_gets_the_thresholds_of_the_loaded_input_config_and_the_window_as_its_hold_timer` w `CompositionRootStartupOrderTests` (wzorzec wycinka źródła jak sąsiednie testy).
  - `[low]` `[reject]` Blind Hunter 8: błąd timera logowany jako `oskPointerFailed`, a wyjątek w `Perform` powtarza się co interwał do `MaxRepeatHoldMs` — wymaga wyjątku z `Present` albo sinka na wątku okna, który AD-4 uważa za wyjątkowy; poprawka to nowa gałąź ze zdjęciem przytrzymania.
  - `[false]` `[reject]` Blind Hunter 9: nic nie zatrzymuje `DispatcherTimer` przy zamknięciu okna — okno żyje do końca procesu (AD-9), timer jest jednorazowy (`Stop` w `Tick`), a `Cancel` go zatrzymuje; część o asercji tekstowej jest w Verification gap 2.
  - `[low]` `[reject]` Blind Hunter 10: OK `repeat` idzie do panelu dla każdego klawisza, a seria OK żyje po key-up — AD-8 („Na każdym innym klawiszu `repeat` nic nie robi”) tak decyduje, `repeat` bez `long` nie powstaje, więc stała seria nie ma skąd się wziąć; ruch to komendy bez tekstu.
  - `[low]` `[reject]` Blind Hunter 11: kontrola na żywo ma stałe geometrii i luźne asercje (`dropped ≥ 2`) — próg ≥ 2 to kryterium planu (AC 2), a geometria to ta sama co `$pAt` i `$usunAt` z 8.6.
  - `[low]` `[reject]` Blind Hunter 12: brak bezpośrednich testów gałęzi `ArmRepeatAfterLong` i kilku przypadków portu — gałęzie nieswallow nie dochodzą do uzbrajania (`TryArmLong` tylko przy `swallow`), reszta to uzupełnienia bez opisanej wady.
  - `[false]` `[reject]` Blind Hunter 13: diff nie zmienia dokumentacji ani wpisów DW — zmiany w architekturze, `.memlog.md` i `deferred-work.md` są w tym samym zakresie (diff soczewek obejmował tylko `src`, `tests`, `tools`).
  - `[low]` `[reject]` Blind Hunter 14: powtórzone obliczenie pominiętych terminów w `FireLongClick` i `Tick` — nazwana szkoda to tylko rozjazd w przyszłości, dwa miejsca po trzy linie; wyodrębnienie to refaktor bez błędu.
  - `[low]` `[reject]` Edge 1: seria myszy kasuje dalej, gdy `CanPoint` klawisza spadnie w trakcie — jak Blind Hunter 5 (ta sama przyczyna, ta sama decyzja).
  - `[false]` `[reject]` Edge 2: nierozpoczęte przytrzymanie kończy się przy `MaxRepeatHoldMs`, a zwolnienie jest wtedy klikiem — `Tick` dochodzi do tej gałęzi tylko, gdy próg ≥ 60 s albo timer nie biegł minutę; przy `longPressMs` z configu długi klik odpala w progu i ustawia `_clickSpent`.
  - `[low]` `[reject]` Edge 3: `ConfigValidation` nie sprawdza `longPressMs` + `repeatIntervalMs` względem `MaxRepeatHoldMs` — dotyczy progu rzędu 60 s, którego nikt nie ustawia; poprawka to nowa reguła walidacji z nowym komunikatem.
  - `[low]` `[reject]` Edge 4: `_clickSpent` zostaje ustawione po późnym zwolnieniu aż do następnego wciśnięcia — nieszkodliwe (wciśnięcie zeruje flagę, a zwolnienie bez wciśnięcia nie ma `_pressed`).
  - `[medium]` `[patch]` Verification gap 1: brak dowodu, że `CompositionRoot` podaje portowi progi i okno — ta sama przyczyna i ta sama poprawka co Blind Hunter 7 (test wiązania).
  - `[medium]` `[patch]` Verification gap 2: wiązanie `MouseLeave` → `Leave` sprawdzane tylko tekstem „MouseLeave” w źródle — asercja zastąpiona wzorcem `MouseLeave\s*\+=[^;]*RaisePointer\(OskPointerKind\.Leave` w `OskWindowSourceTests`.
  - `[low]` `[patch]` Verification gap, inne 1: `A_port_without_the_hold_settings…` asercja `rig.Timer.ArmCount == 0` jest próżna (port nie ma `rig.Timer`) — usunięta, w jej miejsce sprawdzenie, że port bez ustawień nie loguje kroku `hold`.
  - `[low]` `[patch]` Verification gap, inne 2: ten sam test zostawia port rigu podłączony do tej samej powierzchni — przed budową drugiego portu rig robi `Dispose` swojego.
  - `[false]` `[reject]` Intent 3.1: długi klik otwiera rząd w progu, przed zwolnieniem — decyzja Winstona w AD-8 („Długi klik działa w progu, przed zwolnieniem”) i wiersz macierzy planu; odczyt „po puszczeniu” nie jest jedynym możliwym, a oba dają ten sam stan końcowy.
  - `[false]` `[reject]` Intent 3.2: wolny klik (≥ próg) na wariancie, literze bez wariantów, „Spacji” i „123” nic nie robi — AD-8: „Od progu zwolnienie przycisku nie jest klikiem, gdziekolwiek wypadnie”, macierz planu to powtarza.
  - `[false]` `[reject]` Intent 3.3: klawisze „bez kroku” dostają ruch fokusu i wpis `hold` — macierz planu: „w progu tylko fokus na klawisz”; ruch fokusu z 8.6 i tak następuje przy ruchu kursora.
  - `[false]` `[reject]` Intent 3.4: `MouseLeave` i rozbrojenie przy zmianie klawisza to zakres dodany — AD-8 je wymienia jako końce serii myszy, a ruch przed progiem na inny klawisz rozbraja próg (macierz planu).
  - `[false]` `[reject]` Intent 3.5: drżenie przekraczające krawędź klawisza w trakcie 600 ms rozbraja przytrzymanie — drżenie w obrębie klawisza go nie kończy (DW-245, test), a przejście na sąsiedni klawisz to ruch na inny klawisz z macierzy planu.
  - `[false]` `[reject]` Intent 3.6: próg myszy jest mierzony w dwóch miejscach — AD-8 („Mysz: zegar w panelu”) wprost wyjmuje mysz spod `InputHolds`, a wartość jest z tego samego `input.json`.
  - `[false]` `[reject]` Intent 3.7: testy padają na starym kodzie także z powodu API, a część asercji przepisano — FAIL na bazie zapisany w Implementation Notes (5 testów logiki padło, testy myszy i portu nie kompilują się bez nowego API); przepisane asercje przeczyły AD-8.
  - `[false]` `[reject]` Intent 3.8: litery bez wariantów, „Spacja” i „123” trzymane nie mają kroku na żywo, tylko testy — kontrola w planie obejmuje `a`, „Gotowe”, „Usuń” i OK na „Usuń”; reszta ma testy kontrolera.
  - `[false]` `[reject]` Intent 3.9: kontrola dodaje kroki 4.7 i 4c bez zmiany listy pól 8.13 — opis, nie rozbieżność: lista pól się nie zmienia, wartość `event` `hold` nie jest polem.

## Design Notes

- Up po czasie progu, ale przed tickiem (spóźniony timer): kontroler patrzy na zegar przy Up i wykonuje krok długiego kliku zamiast kliku. Wynik nie zależy wtedy od drgań `DispatcherTimer`, a reguła AD-8 „od progu zwolnienie nie jest klikiem” obowiązuje według czasu, nie według ticku. (2026-11-15 (auto), plan 8.16)
- Seria OK żyje w modelu (zależy od fokusu), a seria myszy w kontrolerze (zależy od klawisza pod kursorem). Obie kasują przez ten sam `Perform`. Jednoczesne trzymanie daje dwie niezależne serie, co AD-8 przyjmuje.
- Przytrzymanie myszy, kolejność w kontrolerze: Down na `CanPoint` uzbraja termin = Down + `longPressMs`; tick albo Up po terminie, gdy klawisz pod kursorem jest tym samym klawiszem, daje krok długiego kliku. Na „Usuń” następny termin to próg + n·`repeatIntervalMs`, po przeskoku zaległych, a koniec następuje przy `MaxRepeatHoldMs` od Down.
- EXPERIENCE (Interaction Primitives → OSK, Pointer) nie opisuje długiego kliku ani powtarzanego „Usuń”; budowa nie zmienia UX (Notes ticketu).

## Verification

**Commands:**
- `dotnet build MediaStation.slnx -c Release` -- expected: kod 0, bez nowych ostrzeżeń
- `dotnet test MediaStation.slnx` -- expected: kod 0; FAIL nowych przypadków na `baseline_revision` zapisany w Implementation Notes
- parser AST `tools/check-osk-netflix.ps1` w `powershell -NoProfile` i `pwsh -NoProfile` -- expected: 0 błędów
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1` i to samo przez `pwsh -NoProfile -File` -- expected: kod 0
- `git diff --stat c4bf5686e5913584a2fa5ea3dd38ad83e8d2fee3 -- web/` -- expected: puste (inaczej `blocked`)
- E2E (fp-e2e stage):
  - `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, potem raz `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` -- expected: kod 0, rekordy `cursor-long-click`, `cursor-hold-done`, `cursor-hold-delete`, `ok-hold-delete` jak w AC 1–3, `end-replay` i `end-log` jak w AC 4
  - raz `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` -- expected: kod 0 (kroki 1–17); „nie dotyczy” tylko z przyczyn spoza kodu (bramka profilu, `limit`, blokada foreground, brak sesji Netflixa)
  - `tools/check-netflix-pause.ps1` nie biegnie (DW-166, DW-230; diff nie dotyka `web/`)
  - żyroskop pilota i pad na żywo: nie dotyczy na tej maszynie bez fizycznego wejścia; pokrywa je `dotnet test` (pad: `GamepadPolicyTests`), a sprawdza odbiór epiki na UM760

## Auto Run Result

Etap planu, próba 2 (2026-11-15), `bmad-build-auto` z trasą `full` i zatrzymaniem po planie. Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series; sprawdzone komendą z AGENTS.md). Gałąź `ticket/8.16-dugi-klik-myszy-otwiera-warianty-a-przytrzymane-usun-kasuje-2`, HEAD `c4bf5686e5913584a2fa5ea3dd38ad83e8d2fee3`, drzewo czyste. Próba 1 skończyła się `blocked` (AD-8/AD-9); decyzja Winstona `2a8aed0` ją rozstrzygnęła. Plan zastąpił zablokowany plik: status `draft` → `ready-for-dev` (przez `tickets.py mark`, który wyczyścił `blocked_at` i `blocked_reason`). Kod nie był zmieniany, nic nie biegło na żywo.

### Etap dev, 2026-11-15 (`bmad-build-auto`, trasa `full`, review `thorough`)

Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series). Status: `built`. Bazą jest `c4bf5686e5913584a2fa5ea3dd38ad83e8d2fee3`.

- **Zmiana.** OK trzymane w `osk` dostaje `repeat` po `long` na siatce `InputHolds` (klawiatura i pad); Orchestrator przekazuje OK `repeat` tylko w `osk`; model panelu kasuje na „Usuń” w `long` i w seriach `repeat` do zmiany fokusu; kontroler panelu mierzy przytrzymanie lewego przycisku (próg i seria co `repeatIntervalMs`, `Leave`, `Hide`/`Show`, `MaxRepeatHoldMs`) na wstrzykniętym czasie, a port uzbraja jednorazowy timer okna i puszcza krok z zegara tą samą drogą co klik; `CompositionRoot` podaje progi z `input.json`. Szczegóły i decyzje (auto) w Implementation Notes.
- **Pliki.** `src/MediaStation.Core/Input/InputHolds.cs`, `InputPolicy.cs`, `src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs`, `src/MediaStation.App/Shell/OskPanelModel.cs`, `OskPanelController.cs`, `OskWindow.xaml.cs`, `src/MediaStation.App/Platform/Window/WindowOskPort.cs`, `src/MediaStation.App/CompositionRoot.cs`, testy w `tests/MediaStation.Core.Tests/`, `tools/check-osk-netflix.ps1` (kroki 4.7 i 4c), architektura (AD-8, AD-9) z `.memlog.md`, `deferred-work.md` (Update przy DW-241, DW-242, DW-264).
- **Review.** 4 soczewki (Blind Hunter, Edge Case Hunter, Verification gap, Intent alignment), 31 uwag: high 0, medium 3, low 14, false 14. Poprawki (patch): test wiązania progów i timera w `CompositionRoot` (2 uwagi, jedna przyczyna), asercja `MouseLeave` → `Leave` w `OskWindowSourceTests`, test `Reset` modelu na tej samej instancji, próżna asercja i podwójny port w teście portu bez ustawień, komentarze po angielsku. Odroczone: żadnych (`deferred: []`). Odrzucone z powodami: w Review Triage Log (m.in. brak ponownej walidacji `CanPoint` w serii myszy przy równoległym działaniu pilota, bo AD-8 przyjmuje dwie niezależne serie; granica `longPressMs` względem `MaxRepeatHoldMs` w configu, rzędu 60 s).
- **Follow-up review: `true`.** Zostają dwie poprawki medium (test wiązania w `CompositionRoot`, asercja `MouseLeave`), a ryzyko niezweryfikowane na żywo to zachowanie prawdziwego okna: jednorazowy `DispatcherTimer`, `MouseLeave` bez przechwycenia myszy i kroki 4.7 i 4c kontroli, które biegną dopiero w etapie E2E.
- **Weryfikacja (UM760).** `dotnet build MediaStation.slnx -c Release`: 0 błędów, 0 ostrzeżeń. `dotnet test MediaStation.slnx -c Release`: 3786 z 3786 po poprawkach z review. Parser AST `tools/check-osk-netflix.ps1` w `powershell -NoProfile` i `pwsh -NoProfile`: 0 błędów. `tools/check-checks-module.ps1` przez oba powłoki: kod 0. `git diff c4bf568 -- web/`: puste. FAIL nowych przypadków na bazie: Implementation Notes. Nie biegło (etap E2E, `fp-e2e`): publikacja i `tools/check-osk-netflix.ps1` (rekordy `cursor-long-click`, `cursor-hold-done`, `cursor-hold-delete`, `ok-hold-delete`, `end-replay`, `end-log`), `tools/check-netflix-dpad.ps1`; `check-netflix-pause.ps1` nie biegnie (DW-166, DW-230); żyroskop pilota i pad na żywo: nie dotyczy na tej maszynie, pokrywa je `dotnet test`, a odbiór epiki UM760.
- **Ryzyka.** (1) Krok 4.7 i 4c kontroli nie były uruchomione, więc geometria klawiszy `a` i „Gotowe” (stałe jak `p` i „Usuń” z 8.6) i zachowanie okna pod prawdziwą myszą są niezmierzone do E2E. (2) Zgubione zwolnienie myszy bez `MouseLeave` albo key-up OK kasuje do `MaxRepeatHoldMs` (ryzyko przyjęte w AD-8). (3) Jednoczesne trzymanie OK i myszy na „Usuń” daje dwie niezależne serie (AD-8).


## E2E checks

### Attempt 1

Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series; sprawdzone komendą z AGENTS.md). HEAD: `8e74ae73ce099a9458fd28f2fbc5c31119a1e60f`. Czas: 2026-11-15, 05:23-05:33 (czas lokalny). Aplikacja zbudowana z HEAD (`dotnet publish`); pierwszy start potwierdził `msg=start` z `data.version` = `1.0.0+8e74ae73ce099a9458fd28f2fbc5c31119a1e60f`.

| Scenariusz | Co dowodzi | Komenda | Wynik | Dowód |
|---|---|---|---|---|
| Publikacja | aplikacja buduje się z HEAD | `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` | pass (kod 0) | `publish\MediaStation.exe` z 05:24 |
| `check-osk-netflix.ps1` | AC 1-4: prawdziwe okno OSK nad polem Netflixa, długi klik, przytrzymane „Usuń” myszą i OK, brak wycieku do logu | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` | pass (kod 0, `VERDICT PASS`) | `C:\Users\Użytkownik\AppData\Local\MediaStation\logs\osk-netflix-evidence-20261115-042412` (`measurements.jsonl`) |
| `cursor-long-click` | długi klik na `a` otwiera rząd wariantów w progu, fokus zmieniony, nic nie wpisane | krok 4.7 kontroli | pass: 1 wpis, 1 `hold`, `focusChanged` [true], `typed` [false], długość pola 4 | `osk-cursor-long-click.png` obejrzany: rząd wariantów nad klawiaturą, `ą` podświetlone na pierwszym wariancie, litera bazowa nie wpisana (pole `zqzq`) |
| `cursor-hold-done` | „Gotowe” trzymane myszą nie zamyka OSK | krok 4.7 | pass: `oskClosed` 0, `open` true, `closeRequested` 0, 0 wpisów | `measurements.jsonl` |
| `cursor-hold-delete` | mysz trzymana na „Usuń” kasuje serię | krok 4.7 | pass: 8 → 5 znaków (3 skasowane, 3 wpisy `hold`), `prefix` true, po sekundzie nadal 5 (seria stanęła przy Up) | `measurements.jsonl` |
| `ok-hold-delete` | OK trzymane na „Usuń” w `osk` kasuje serię | krok 4c | pass: 8 → 5 znaków (3 wpisy), `prefix` true, po sekundzie nadal 5 | `osk-ok-hold-delete.png` obejrzany: „Usuń” podświetlone, pole `zqzq1` (5 znaków) |
| `end-log` | log aplikacji bez aktywacji okna OSK | koniec kontroli | pass: 662 linie, `oskWindowActivated` 0; ostrzeżenia: tylko `appIconMissing` x1 | `measurements.jsonl` |
| `end-replay` | log nie ujawnia klawiszy, liter ani pól | koniec kontroli | pass: 11 pokazań, 0 wpisów klawiszy panelu, 0 `oskActionApplied` z `kind`/`phase`, 0 pozostałych wpisów z kodem klawisza, 0 pól poza listą, `replayHoldsMarker` false | `measurements.jsonl` |
| `check-netflix-dpad.ps1` | kroki 1-17 pilota na Netflixie (bez regresji D-pada, Back, wideo) | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` | pass (kod 0, `VERDICT PASS`); krok 15 „nie dotyczy” (brak `-EpisodePrompts`, opcja kontroli, nie przyczyna w kodzie) | `C:\Users\Użytkownik\AppData\Local\MediaStation\logs\netflix-dpad-evidence-20261115-042739` |
| `check-netflix-pause.ps1` | — | — | nie biegnie (DW-166, DW-230; diff nie dotyka `web/`) | decyzja z briefu |
| Żyroskop pilota i pad na żywo | — | — | nie dotyczy: brak fizycznego wejścia w tej sesji; pokrywa `dotnet test` (`GamepadPolicyTests`), odbiór epiki na UM760 sprawdzi na żywo | — |

Kontrole biegły po jednym razie, nie było wyłączonych kroków znanych jako czerwone. Nic nie zmieniono w kodzie, testach ani skryptach.

E2E verdict: pass

### Attempt 2

Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series; sprawdzone komendą z AGENTS.md). HEAD: `9b121dcea7d66a7a5f46a8bde439540e4b8eacda` (po łatkach przeglądu w `src/` i krokach 4.7c i 4c). Czas: 2026-11-15, 05:49-05:59 (czas lokalny). Aplikacja zbudowana z HEAD (`dotnet publish`, kod 0); start potwierdził `msg=start` z `data.version` = `1.0.0+9b121dcea7d66a7a5f46a8bde439540e4b8eacda`.

| Scenariusz | Co dowodzi | Komenda | Wynik | Dowód |
|---|---|---|---|---|
| Publikacja | aplikacja buduje się z HEAD | `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` | pass (kod 0) | `publish\MediaStation.exe` |
| `check-osk-netflix.ps1` | AC 1-4 na prawdziwym oknie OSK nad polem Netflixa | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` | pass (kod 0, `VERDICT PASS`) | `C:\Users\Użytkownik\AppData\Local\MediaStation\logs\osk-netflix-evidence-20261115-045006` (`measurements.jsonl`) |
| `cursor-long-click` | długi klik na `a` otwiera rząd wariantów, nic nie wpisane | krok 4.7 | pass: 1 wpis, 1 `hold`, `focusChanged` [true], `typed` [false], długość pola 4 | `osk-cursor-long-click.png` obejrzany: rząd wariantów (`ą`) nad klawiaturą, pole `zqzq` bez nowej litery |
| `cursor-hold-done` | „Gotowe” trzymane myszą nie zamyka OSK | krok 4.7 | pass: `oskClosed` 0, `open` true, `closeRequested` 0, 0 wpisów | `measurements.jsonl` |
| `cursor-hold-delete` | mysz trzymana na „Usuń” kasuje serię (granica górna 4) | krok 4.7c | pass: 8 → 5 (3 skasowane, 3 wpisy `hold`), `prefix` true, po sekundzie nadal 5 | `measurements.jsonl` |
| `ok-hold-delete` | OK trzymane na „Usuń” w `osk` kasuje serię | krok 4c | pass: 8 → 5 (3 wpisy), `prefix` true, po sekundzie 5 | `osk-ok-hold-delete.png` obejrzany: „Usuń” podświetlone, pole `zqzq1` |
| `end-log` | log bez aktywacji okna OSK | koniec kontroli | pass: 660 linii, `oskWindowActivated` 0; ostrzeżenia: tylko `appIconMissing` x1 | `measurements.jsonl` |
| `end-replay` | log nie ujawnia klawiszy, liter ani pól | koniec kontroli | pass: 11 pokazań, 0 wpisów klawiszy panelu, 0 `oskActionApplied` z `kind`/`phase`, 0 innych z kodem klawisza, 0 pól poza listą, `replayHoldsMarker` false | `measurements.jsonl` |
| `check-netflix-dpad.ps1` | kroki 1-17 pilota na Netflixie, bez regresji | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` | pass (kod 0, `VERDICT PASS`); krok 15 „nie dotyczy” (brak `-EpisodePrompts`, opcja kontroli) | `C:\Users\Użytkownik\AppData\Local\MediaStation\logs\netflix-dpad-evidence-20261115-045329` |
| `check-netflix-pause.ps1` | — | — | nie biegnie (DW-166, DW-230) | decyzja z briefu |
| Żyroskop pilota i pad na żywo | — | — | nie dotyczy: brak fizycznego wejścia; pokrywają testy jednostkowe, odbiór epiki na UM760 | — |

Każda kontrola biegła raz, bez wyłączonych kroków. Nic nie zmieniono w kodzie, testach ani skryptach.

E2E verdict: pass

## Independent review

Sesja „Review 8.16”, 2026-11-15, `bmad-review` (pełny przegląd: soczewki adversarial, edge-case-hunter z `claims` = ten plan, verification-gap) na diffie `master...ticket/8.16-dugi-klik-myszy-otwiera-warianty-a-przytrzymane-usun-kasuje-2` (HEAD `3a7f765`). Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series; komenda z AGENTS.md). Sekcji „Review Triage Log” nie brano za dobrą monetę; ryzyka z „Auto Run Result” były w `also_consider`. AD-8/AD-9 Winstona nie otwierano ponownie.

**Wynik: 24 ustalenia, 13 patch, 6 defer (DW-278, DW-279, DW-280), 5 reject. Zmieniony kod produktu (`src/`), więc etap E2E trzeba powtórzyć.**

Patch (decyzje 2026-11-15 (auto)):
- **Adversarial 1 = Edge 1 (`OskPanelController`).** Przycisk wciśnięty na klawiszu, kursor przed progiem zjeżdża w przerwę albo na sąsiada i wraca (dryf żyroskopu): przytrzymanie było rozbrojone na zawsze, a zwolnienie na klawiszu wciśnięcia nawet po 3 s było klikiem, więc „Gotowe” trzymane zamykało OSK, a `a` wpisywało literę zamiast otworzyć rząd. Łamało to „Gotowe nigdy nie zamyka OSK z przytrzymania” (Never) i AD-8 („gdy próg minie, a przycisk jest wciąż wciśnięty nad tym samym klawiszem, zachodzi długi klik”). Poprawka: powrót na klawisz wciśnięcia z wciśniętym przyciskiem, bez wykonanego długiego kliku, uzbraja próg znowu od chwili wciśnięcia, a zwolnienie na klawiszu wciśnięcia po progu jest zawsze długim klikiem (wcześniej tylko przy spóźnionym timerze). Przed progiem zwolnienie dalej klika (wiersz „Ruch przed progiem” macierzy). Seria „Usuń” zakończona zejściem z klawisza nie wznawia się po powrocie. Test `A_move_to_another_key_before_the_threshold_disarms_it_and_the_release_on_the_pressed_key_still_clicks` utrwalał wadę (Up po progu wpisywał `a`); przepisany na Up przed progiem, plus nowe przypadki: powrót i długi klik, „Gotowe” po powrocie bez zamknięcia, brak wznowienia serii.
- **Adversarial 11 = Edge 2 (`OskPanelController.Tick`).** Pilot w trakcie trzymania myszy na „Usuń” przełącza warstwę albo otwiera rząd: seria kasowała dalej pod klawiszem, którego kursor już nie może użyć. Poprawka: `Tick` kończy przytrzymanie bez kroku, gdy `CanPoint` klawisza spadnie (test z przełączeniem warstwy pilotem). Wcześniejsze „reject” (Blind Hunter 5) odwołane: AD-8 przyjmuje dwie niezależne serie, nie kasowanie niewidocznym klawiszem.
- **Adversarial 3 (`WindowOskPort.OnDeliver`).** Po `long` w `osk` trzymane OK daje `repeat` co interwał na każdym klawiszu; poza serią „Usuń” każdy dawał wpis `oskActionApplied` z samymi `false` (do ok. 500 wpisów przy zgubionym key-up, a ich liczba mierzy czas trzymania). Poprawka: OK `repeat`, który nic nie zmienia, nie zostawia wpisu; `long` przed nim zostawia swój, pola wpisów bez zmian. Test portu: `long` i dwa `repeat` na literze dają jeden wpis, `long` i `repeat` na „Usuń” dwa kasowania i dwa wpisy.
- **Adversarial 7.** Komentarz `Press-OskKey -Long` w kontroli mówił, że po `long` nic więcej nie przychodzi; poprawiony (po poprawce wyżej `repeat` poza „Usuń” nie zostawia wpisu, więc kroki `long-ok` dalej liczą jeden wpis).
- **Adversarial 6.** Kroki 4.7c i 4c sprawdzały tylko dolną granicę kasowań; dodana górna `$MaxHoldDeletions` = 4 (3 z siatki plus 1 na drgania wstrzykniętego trzymania; E2E 1 zmierzył 3 i 3). Pomiar zaraz po zwolnieniu: DW-279.
- **Edge 6.** Opróżnione pole usuwa `q` z adresu, a `Get-QueryLength` dawało -1, więc liczba kasowań wychodziła o 1 za duża; kroki 4.7c i 4c czytają długość z `-EmptyAsZero`.
- **Edge 7.** `$padded.Substring(0, $lengthAfter)` w 4c rzucało, gdy pole urosło (OK wpisało zamiast kasować), i przerywało przebieg zamiast zgłosić problem; dodane `Min` z długością.
- **Verification gap 1.** Brak testu zwolnienia na „Usuń” po progu przed tickiem (tylko `a`), gdzie tylko `_hold = null` po `FireLongClick` zapobiega serii bez trzymanego przycisku. Dodane testy kontrolera i portu (jedno kasowanie, timer nieuzbrojony).
- **Verification gap 2.** `MouseLeave` → `Leave` sprawdzany tylko wyrażeniem na źródle; `OskWindowHitTestTests` podnosi teraz `Mouse.MouseLeaveEvent` na prawdziwym oknie i oczekuje `Leave`.
- **Verification gap 3.** Oba progi są `int`, więc przestawione parametry `OskHoldSettings` kompilowały się, a test źródła i kontrola na żywo by przeszły. `CompositionRoot` podaje je teraz argumentami nazwanymi, a test źródła wymaga nazw. Krok na żywo z przytrzymaniem krótszym od progu: DW-280.
- **Adversarial 13.** Plan podawał dwa różne najwyższe DW (277 i 269); poprawione w Implementation Notes (był DW-277).

Defer:
- **Adversarial 2 = Edge 3, Adversarial 14** → DW-278: czas myszy liczony od obsłużenia komunikatu, nie od `MouseEventArgs.Timestamp`; zajęty wątek okna może zamienić szybki klik w długi. Wymaga przeniesienia znacznika czasu przez `OskPointerEvent` (zawijanie `TickCount`); zdanie Design Notes o niezależności od drgań timera dotyczy tylko zerowego opóźnienia kolejki.
- **Adversarial 4, Adversarial 5** → DW-279: seria kasuje dalej po pustym polu (Backspace do aplikacji natywnej przy `foreground`) i nie czeka na zakończenie poprzedniego kasowania CDP. Granica serii to ryzyko przyjęte w AD-8, więc decyzja należy do Winstona.
- **Adversarial 8** → DW-280: na żywo brak OK na „Gotowe”, wyjścia kursora z okna w serii i przytrzymania krótszego od progu; pokrywają je testy jednostkowe i nowy test okna.

Reject:
- **Adversarial 9** (każdy `MouseMove` przestawia `DispatcherTimer`): `Stop`/`Interval`/`Start` timera dispatchera to tania operacja na tym samym wątku co obsługa ruchu, nie ma pomiaru szkody, a pamiętanie terminu dodaje stan do rozjechania się z kontrolerem.
- **Adversarial 10** (`oskActionDropped closed` z ticku po `Hide`, gdy krok by nie zaszedł): wpis wymaga macierz planu („Tick po `HideOsk`”), okno między `closedThrough` a `OnHide` trwa ułamek obsługi kolejki, a wpis nie niesie klawisza ani tekstu.
- **Adversarial 12** (wolny klik ≥ próg na klawiszu bez kroku długiego nic nie robi): to wprost decyzja AD-8 („od progu zwolnienie przycisku nie jest klikiem, gdziekolwiek wypadnie”), której brief każe nie otwierać; użytkownik może ją uchylić przy odbiorze epiki.
- **Edge 4** (spóźniony o ≥ interwał `OnTimer` daje `long` i `repeat` w jednej paczce): oba terminy siatki minęły (key-down + `longPressMs` i + `repeatIntervalMs`), `CollectRepeats` dalej daje najwyżej jeden `repeat` na wywołanie, a znaczniki `tsMono` są na siatce, więc to nie zaległa seria.
- **Edge 5** (OK trzymane > 60 s z autorepeatem systemu zaczyna nowe `long` i serię): to opisana reguła `InputHolds.IsStale` („naprawdę trzymany klawisz z autorepeatem daje nowe naciśnięcie co `MaxRepeatHoldMs`”); OK fizycznie trzymane na „Usuń” to wola kasowania, a zgubiony key-up bez autorepeatu kończy się przy granicy.

Weryfikacja po poprawkach (UM760):
- `dotnet build MediaStation.slnx -c Release`: 0 ostrzeżeń, 0 błędów.
- `dotnet test MediaStation.slnx -c Release`: 3793 z 3793 (przed poprawkami 3786 z 3786; +5 testów kontrolera, +2 portu, test okna rozszerzony).
- Parser AST `tools/check-osk-netflix.ps1`: 0 błędów w `powershell -NoProfile` (5.1) i `pwsh -NoProfile` (7).
- `merge_checks` dla `tools/*.ps1`: `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1` przez `powershell` i `pwsh`, każdy kod 0. Diff nie dotyka `web/` ani plików kontroli D-pada.
- Kontroli na żywo przegląd nie uruchamiał (jedna sesja prowadzi maszynę, E2E to osobny etap). Zmiany w `src/` (`OskPanelController`, `WindowOskPort`, `CompositionRoot`) i w krokach 4.7c i 4c kontroli wymagają powtórki E2E: `check-osk-netflix.ps1` i `check-netflix-dpad.ps1`.