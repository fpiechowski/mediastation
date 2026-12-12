### DW-1: The adapter shim's Win32/WPF plumbing (HWND hook, `RegisterPowerSettingNotification`, `SystemEvents` subscribe, `POWERBROADCAST_SETTING` copy) has no automated test.
origin: spec-deferred a8812465b072
location: src/MediaStation.App/Platform/System/PowerNotifications.cs — `PowerNotifications.OnWindowMessage` / `PowerNotifications.OnPowerModeChanged`
source_spec: `epic-orchestrator-lifecycle/story-systemevents-wybudzenie-z-modern-standby-na-um760-plan.md`
severity: low
reason: The registration-echo window and the three-source mapping moved out of the HWND-bound shim into `PowerSignalRouter` (linked into `MediaStation.Core.Tests`, see `PowerSignalRouterTests`), so what stays untested is only the plumbing that needs a real window. Settle it with an HWND-level harness, or with an echo observation during the UM760 epic acceptance.
status: done 2026-10-28
resolution: resolved by sweep bundle dw-power-notifications-harness
resolution-undo: 9d3a7e02dffc9dbe540b411d0984ddd619e0987306fa110be7e4eb6b8305f771 2026-10-28 7374617475733a206f70656e
ticket: `_bmad-output/backlog/bug-power-notifications-hwnd-harness.md`

### DW-2: A throw from `HwndSource.AddHook` or the `SystemEvents.PowerModeChanged` subscribe after the hook is attached leaks that hook for the process lifetime.

status: done 2026-10-22
origin: spec-deferred e179f05da2da
source_spec: `epic-orchestrator-lifecycle/story-systemevents-wybudzenie-z-modern-standby-na-um760-plan.md`
archived: 2026-10-26

### DW-3: A late `ProcessExited` from the process killed by `RestartApp` can hit the freshly restarted app and show `Failed` although the new process is alive.
origin: spec-deferred 05ea8e7513dd
location: src/MediaStation.Core/Orchestrator/Orchestrator.cs — `OnProcessExited`
source_spec: `epic-orchestrator-lifecycle/story-failed-wejscie-wyjscie-przez-appmenu-i-awaria-na-pierwszym-p-plan.md`
severity: medium
reason: `ProcessExited` carries only `appId`. After `CommandCompleted{StopApp}` the stop correlation is consumed, the Orchestrator moves to `Starting` and sends `StartApp`, and a second exit fact from the host (exit watcher next to the command confirmation) is now treated as a failure of the new start. Settled by host story 2.9 guaranteeing that `ProcessExited` refers to the current process (pid in the Event, or dedupe by `rootPid`), plus a loop test with two facts for one stop.
owner: epic-browserhost (pierwszy prawdziwy host raportujący `ProcessExited`), decyzja refinementu epiki 4, 2026-10-26
status: done 2026-10-30
resolution: story 6.8 (`3cf71e4`): BrowserHost zgłasza `ProcessExited` najwyżej raz na proces; testy `Stop_after_the_watcher_reported_the_exit_posts_only_completion`, `Stop_of_a_new_session_after_a_reported_exit_reports_its_exit_again`, `Restart_handled_before_the_watchers_exit_reaches_the_orchestrator_brings_a_new_root_to_the_foreground`, `Stop_during_the_watchers_exit_post_completes_only_after_that_exit` przechodzą (UM760, 2026-10-30). Ten sam wzorzec w dev harnessie: DW-58. Zamknięte przez PO.

### DW-4: Spóźniony AppWindowAttached po timeoucie Starting jest ignorowany, a Hwnd zdjęte w Failed, więc okno, które pojawi się po terminie, może zostać na wierzchu nad shellem bez kompensującego
origin: spec-deferred 794dc1866536
location: src/MediaStation.Core/Orchestrator/Orchestrator.cs — `OnAppWindowAttached` / `EnterFailed`
source_spec: `epic-orchestrator-lifecycle/story-transitionid-i-home-w-trakcie-starting-plan.md`
severity: medium
reason: Guard `app.State != AppLifecycleState.Starting` w `OnAppWindowAttached` i `app.Hwnd = null` w `EnterFailed` pochodzą ze story 5 i nie zmieniły się w tej story; zmiana domyka kompensację tylko dla attachu w Starting. Skutek potwierdzony sondą: Home w Starting → TimerElapsed → AppWindowAttached daje brak komend i brak snapshotu, a kolejny Home nic nie robi. Rozwiązanie wymaga decyzji, czy Failed zachowuje Hwnd i minimalizuje spóźnione okno, czy zostawia to hostowi — to osobna story.
owner: epic-browserhost (pierwszy prawdziwy host z `AppWindowAttached`), decyzja refinementu epiki 4, 2026-10-26
status: done 2026-10-30
resolution: story 6.8 (`3cf71e4`): spóźnione okno po timeoucie `Starting` dostaje jednorazową kompensację w Orchestratorze (mute → minimize → `ShowShell`, gdy nie ma innej aktywnej aplikacji), kafelek zostaje `Failed`; testy `Late_window_*` i `Window_after_the_orchestrators_start_timeout_is_hidden_and_restart_relaunches` przechodzą (UM760, 2026-10-30). Żywy przebieg nie dotyczy: przy domyślnych czasach okno pojawia się po ok. 0,5 s. Zamknięte przez PO.
decision: 2026-10-28 Decide with epic-browserhost
decision: 2026-10-27 Decide with epic-browserhost

### DW-5: Kolejność zwalniania adapterów w composition root (hub → pompa → power → timer → pętla) nie ma testu.

status: done 2026-10-22
origin: spec-deferred e995e2719403
source_spec: `tickets/epic-input/tickets/story-tracer-bullet-pilot-na-donglu-daje-actions-z-watku-input-plan.md`
severity: low
archived: 2026-10-26

### DW-6: `InputPolicy` nie resetuje stanu przy (re)rejestracji hooka, bo ten adapter rejestruje hook tylko raz.
origin: spec-deferred 0e8c677d9198
location: src/MediaStation.Core/Input/InputPolicy.cs:111
source_spec: `tickets/epic-input/tickets/story-tracer-bullet-pilot-na-donglu-daje-actions-z-watku-input-plan.md`
severity: low
reason: Story 1 odroczyła reset `_held`/`_pendingLong` do story, która rejestruje hook; InputHub nie ma ścieżki re-rejestracji ani watchdoga, więc reset nie ma wołającego. Skutek: utracony key-up (np. blokada sesji w trakcie trzymania klawisza) zamraża VK do końca procesu. Domknięcie wymaga watchdoga hooka.
evidence: Retro A1 (2026-10-23, 19c5038): key-down Home, Back, OK i Keyboard (klawisze bez siatki `repeat`) starszy niż `MaxRepeatHoldMs` zaczyna nowe naciśnięcie, więc Home nie zamarza po utraconym key-up; test `Swallowed_home_with_missing_key_up_is_stale_after_max_hold_and_acts_again`. Zostaje otwarte tylko dla połkniętej strzałki (siatka `repeat`) i dla resetu `_pendingLong` przy re-rejestracji hooka.
owner: epic-deploy-resilience
status: done 2026-11-26
ticket: `_bmad-output/backlog/spike-epic-osk-deferred-risks.md`
Update 2026-11-14 (auto), budowa 8.10 [ticket 8.10], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zakres zamknięty: siatka `MaxRepeatHoldMs` obejmuje każdy wpis `Held` (połkniętą strzałkę i OK z oczekującym `long`), więc key-down starszy niż próg zaczyna nowe naciśnięcie i zwalnia czekający `long` (klawiatura `shell`, `app`+`web`, `osk`; pad po zwolnieniu); zmiana `InputMode` kończy bez emisji `repeat` i `long` klawiatury i pada (AD-8, „Siatka a zgubiony key-up i zmiana `mode`”). Testy: `InputPolicyTests.StaleHold.cs`, `GamepadPolicyTests`. Zakres otwarty: reset stanu polityki przy ponownej rejestracji hooka i watchdog hooka (InputHub rejestruje hook raz); status zostaje `open`.
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-deploy-resilience` (był: epic-osk, decyzja refinementu epiki 4, 2026-10-26); odporność, kontrole `tools/check-*` i testy bez Win32 przy okazji kolejnej zmiany; przegląd kontroli OSK i Netflixa.
resolution: budowa 11.15 [ticket 11.15, 2026-11-26 (auto)]: watchdog hooka na wątku Input (`HookWatchdog`, timer 500 ms) wykrywa ciche trzymanie klawisza (wpis klawiatury bez zdarzenia hooka dłużej niż `HookSilenceMs` = 3000 ms), rejestruje hooki ponownie (nowy hook przed zdjęciem starego) i woła `InputPolicy.ResetHookState` (wpisy klawiatury, czekający `long` i połknięte przyciski myszy, bez Actions; pad zostaje); jeden `warn` `inputHookReregistered {reason, keyboardHook, mouseHook}`. Testy: `InputPolicyTests.HookReset.cs`, `HookWatchdogTests`, `PointerPolicyTests`. Żywa kontrola utraconego key-up: `tools/inject-foreign-input.ps1 -Mode lost-keyup` (etap E2E).
Update 2026-11-26 (auto), budowa 11.15 [ticket 11.15], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte. Granica: hook zdjęty przez system bez trzymanego klawisza nie jest wykrywany (DW-333).

### DW-7: AD-8 („Jedno naciśnięcie daje jedną Action”, „InputHub jest właścicielem timingu”) i checklista odbioru epiku („dokładnie jeden wpis `action`” dla strzałek) nie opisują, że trzymana strzałka daje `press` + N×`repeat`

status: done 2026-10-22
origin: spec-deferred d26d50d7da39
source_spec: `tickets/epic-input/tickets/story-dowolna-klawiatura-i-repeat-strzaek-plan.md`
severity: low
archived: 2026-10-26

### DW-8: Sygnatura zawierająca `*`, ale niebędąca dokładnie `*` (np. `VID_1915*`), przechodzi walidację i nigdy nie dopasowuje ścieżki Raw Input, więc urządzenie wpada w fallback `*` albo `keyboard`.

status: done 2026-10-22
origin: spec-deferred 3a100f145c60
source_spec: `tickets/epic-input/tickets/story-dowolna-klawiatura-i-repeat-strzaek-plan.md`
severity: low
archived: 2026-10-26

### DW-9: Checklista odbioru epiku („Jedno naciśnięcie daje jedną Action”, „każde naciśnięcie … daje w logu dokładnie jeden wpis `action`”) nie mówi, że D-pad i OK w `app` + `moonlight`/`native` są celowo przepuszczane bez Actions

status: done 2026-10-22
origin: spec-deferred f2c6f5214410
source_spec: `tickets/epic-input/tickets/story-routing-z-lokalnej-kopii-setinputrouting-i-actions-do-orches-plan.md`
severity: low
archived: 2026-10-26

### DW-10: Realne wywołanie SendInput w KeyInjector nigdy nie zostaje wykonane przez testy ani przez przebiegi aplikacji, więc przyjęcie dwóch rekordów INPUT przez system pozostaje niepotwierdzone automatem.
origin: spec-deferred 487e5d5979fa
location: src/MediaStation.App/Platform/Input/KeyInjector.cs:22-38
source_spec: `tickets/epic-input/tickets/story-wstrzykniecie-klawisza-ze-znacznikiem-plan.md`
severity: low
reason: KeyInjector jest tylko przekazywany jako delegat w CompositionRoot.cs, testy karmią KeyInjectionPump własnym delegatem, a logi z 2026-10-20..22 nie mają żadnego wpisu keyInjection. Układ struktur pochodzi z CsWin32 (wygenerowane INPUT/KEYBDINPUT), więc ryzyko jest niskie. Rozstrzyga odbiór epiku na UM760: prawdziwy SendKey daje wpis keyInjection, a wstrzyknięty klawisz nie daje Action i wraca przez hook; alternatywnie jednorazowe wywołanie helpera poza testami.
owner: epic-osk (pierwszy `SendInput` w TextSink foreground), decyzja refinementu epiki 4, 2026-10-26
status: done 2026-11-14
ticket: `_bmad-output/backlog/spike-epic-osk-deferred-risks.md`
Update 2026-11-14 (auto), budowa 8.7 [ticket 8.7], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte. Prawdziwe `SendInput` `KeyInjector` poszło automatem na prawdziwym Notatniku: `TrySendUnicode` (para down i up `KEYEVENTF_UNICODE` na jednostkę UTF-16) wpisało „ąćęłńóśźż”, spację i literę, `TrySendKey(VK_BACK)` skasowało jeden znak, para zastępcza z jednego wywołania dała obie jednostki (`ForegroundTextSinkNotepadTests`, `MediaStation.App.Tests`). Hook `WH_KEYBOARD_LL` procesu testu z prawdziwym `InputPolicy` widział wszystkie 24 zdarzenia ze znacznikiem `InjectionMarker.MediaStation` w `dwExtraInfo` i żadne nie dało Action (kontrola: to samo zdarzenie bez znacznika daje Action). Układ struktur `INPUT` z CsWin32 jest więc potwierdzony na tej maszynie. Granica z pomiaru: osobne wywołania bez przerwy gubią znaki w Notatniku (DW-247).

### DW-11: Przestrzeń współrzędnych clipu (`GetWindowRect`, piksele fizyczne) i zdarzeń hooka (`MSLLHOOKSTRUCT.pt`) może się rozejść, gdy aplikacja nie jest per-monitor DPI aware, a okno OSK stoi na monitorze o
origin: spec-deferred ae465c0c9b5a
location: src/MediaStation.App/Platform/Input/InputHub.cs:570-601
source_spec: `tickets/epic-input/tickets/story-pointer-hook-myszy-i-clipcursor-w-osk-plan.md`
severity: medium
reason: Plan (Implementation Notes) twierdzi „WPF w .NET jest per-monitor DPI aware”, ale `src/MediaStation.App/MediaStation.App.csproj` nie deklaruje żadnego manifestu DPI, a domyślny WPF raportuje `SYSTEM_AWARE`. ALDER pracuje przy 200% i ma dwa monitory (1920×1080 oraz 1080×1920), więc na monitorze o skali innej niż systemowa prostokąt clipu i punkt hooka mogą być w różnych przestrzeniach. Rozstrzyga pomiar `GetProcessDpiAwareness` na opublikowanym exe oraz przebieg z OSK na monitorze o innej skali (porównanie prostokąta z `GetWindowRect` z punktem z hooka) — do odbioru epiku, razem z epic-osk, które pierwsze wyśle `clipHwnd`.
owner: epic-osk, decyzja refinementu epiki 4, 2026-10-26
status: done 2026-11-14
ticket: `_bmad-output/backlog/spike-epic-osk-deferred-risks.md`
Update 2026-11-13 (auto), budowa 8.1, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): prototyp WPF bez manifestu DPI (jak App) raportuje `GetProcessDpiAwareness` = 1 (`SYSTEM_AWARE`), `GetDpiForWindow` = `GetDpiForSystem` = 192 przy jednym ekranie 3840×2160 i 200%. W tym układzie `GetWindowRect`, `pt` hooka i `GetCursorPos` są w tych samych pikselach fizycznych: rogi okna nakładki ±0 px, `ClipCursor(GetWindowRect)` = `GetClipCursor`. Monitor o skali innej niż systemowa nie był dostępny, więc ta część zostaje otwarta dla wpisu 8.6. UM760 ma jeden ekran, więc 8.6 nie zmierzy jej na tej maszynie: może zmienić skalę systemową i po ponownym logowaniu powtórzyć M5 albo zapisać ryzyko jako przyjęte z datą (auto) (przegląd niezależny 8.1). Nowe ustalenie o `pt` przy aktywnym clipie: DW-220. Wyniki: `architecture-mediastation/probes/osk-overlay-results-local.json` (M5).
Update 2026-11-14 (auto), budowa 8.6 [ticket 8.6], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte w zakresie, który da się zmierzyć. `Platform/Input` woła `GetWindowRect`, `GetClipCursor` i `ClipCursor` w `DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2` (`PerMonitorDpiScope`, ustawiany i przywracany wokół każdego wywołania, `SetThreadDpiAwarenessContext`), a App zostaje `SYSTEM_AWARE` bez manifestu (AD-2 bez zmian, AD-8 „Przestrzeń współrzędnych”). Pomiar `tools/check-osk-netflix.ps1`, krok 4, na opublikowanym exe (jeden ekran 3840×2160 przy 200%): `GetProcessDpiAwareness` = 1 (`SYSTEM_AWARE`); prostokąt okna OSK `224,1388,3616,2052` równy `GetClipCursor` (±0 px, oba w kontekście per-monitor); kursor wypchnięty wstrzykniętymi ruchami względnymi w cztery strony zatrzymuje się na krawędzi okna (odstęp 0 px, `GetCursorPos` w tym samym kontekście); ruch absolutny na środek okna ląduje ±0 px. Gałąź „przelicz współrzędne albo manifest per-monitor” nie uruchomiła się. Ryzyko przyjęte (auto, 2026-11-14): monitor o skali innej niż systemowa (zmiana skali w trakcie sesji, TV podłączony ponownie w innym trybie, drugi ekran) nie był mierzony, bo budowa nie zmienia skali systemowej (wymaga ponownego logowania, a UM760 ma jeden ekran); kontekst per-monitor wątku ma ten przypadek pokryć, ale bez pomiaru. To punkt odbioru epiki na UM760.
Update 2026-11-15 (auto), budowa 8.22 [ticket 8.22], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): ryzyko przyjęte zostaje, jego skutek się zmienia. Wcięcie narożne clipu (`PointerInput.CornerInsetOf`, DW-288) liczy się z regionu okna, a ramka regionu różna od prostokąta o więcej niż 2 px na obu bokach (inna skala w trakcie sesji) daje wcięcie `0`: clip to cały prostokąt okna, kursor znów może stanąć w rogu poza regionem, hover na miniaturce pod oknem wraca, a klik w rogu połyka reguła „Narożniki” tylko, gdy test regionu jest możliwy (przy innej skali nie, DW-273). Pokrywa to test jednostkowy okna (region w pół skali daje wcięcie 0), bez dowodu na żywo.

### DW-12: AD-8 nadal opisuje `SetInputRouting{ mode, appType, pointer, epoch }`, choć kontrakt ma teraz opcjonalne `clipHwnd`; dokumentacja architektury jest nieaktualna do czasu epic-osk.

status: done 2026-10-22
origin: spec-deferred 70f2922e3fed
source_spec: `tickets/epic-input/tickets/story-pointer-hook-myszy-i-clipcursor-w-osk-plan.md`
severity: low
archived: 2026-10-26

### DW-13: Wykrywanie nowego okna przeglądarki po `pid:handle` jednego `MainWindowHandle` na proces może przeoczyć drugie okno w istniejącym procesie Edge.
origin: spec-deferred 68662efb5eca
location: tools/check-home-s10.ps1 Get-BrowserWindows
source_spec: `tickets/epic-input/tickets/story-home-zawsze-zawieszony-ui-i-skrypt-s10-plan.md`
severity: low
reason: Niesprawdzone bez prawdziwego Edge i pilota; rozstrzygnie to przebieg na UM760 (porównanie z `EnumWindows` po klasie `Chrome_WidgetWin_1`). Nota 3.10: ticket zamienił `MainWindowHandle` na `EnumWindows` i liczy każde widoczne okno najwyższego poziomu klasy `Chrome_WidgetWin_*` jako osobne `pid:handle`, więc drugie okno w istniejącym procesie jest widoczne; rozstrzygnięcie na UM760 to nadal porównanie z żywym `msedge` po klasie i brak fałszywych `browser window` z tooltipów.
status: done 2026-10-27
resolution: already resolved: tools/check-home-s10.ps1 enumerates windows via EnumWindows by Chrome_WidgetWin_* class and skips owned windows (Test-HasOwner, lines 235-264); UM760 acceptance 3 (S13, HEAD 08eaade) passed Edge 16/16 and 4/4, see DW-29 resolution (07a5cde).

### DW-14: Kontrola `target not foreground` po PID może odrzucić poprawny press Edge przy wielu procesach `msedge` lub innym profilu.
origin: spec-deferred 94e635089e98
location: tools/check-home-s10.ps1 Measure-Press
source_spec: `tickets/epic-input/tickets/story-home-zawsze-zawieszony-ui-i-skrypt-s10-plan.md`
severity: low
reason: Niesprawdzone na ALDER; potwierdzić na UM760 przy odbiorze epiku. Nota 3.10: ticket porównuje foreground z dokładnym uchwytem okna celu (nie z PID), a reguła żyje w czystym `Test-TargetForeground` pokrytym `-SelfTest`; dwa nazwane wyjątki powłoki to ghost `dwm` tylko dla `shell-hung` i okno desktopu `Progman`/`WorkerW` należące do procesu `explorer` tylko dla `desktop`. UM760 ma potwierdzić, że press na Edge przy wielu procesach/profilach przechodzi, a inne okno tego samego procesu nie.
status: done 2026-10-27
resolution: already resolved: tools/check-home-s10.ps1 compares foreground with the exact target window handle in Test-TargetForeground (-SelfTest covered); UM760 acceptance 3 (S13, HEAD 08eaade) passed Edge 16/16 and 4/4, see DW-29 resolution (07a5cde).

### DW-15: `Get-BrowserWindows` i `Find-WindowProcess` nie odróżniają okien najwyższego poziomu z właścicielem (`GW_OWNER`) od okien bez właściciela.
origin: review 3.10, 2026-10-22
location: tools/check-home-s10.ps1 — `Get-BrowserWindowIds` / `Find-WindowProcess`
source_spec: `tickets/epic-input/tickets/story-refactor-sweep-plan.md`
severity: medium (unverified)
reason: Diff 3.10 zastąpił `Process.MainWindowHandle` (pierwsze widoczne okno najwyższego poziomu **bez właściciela**) enumeracją `EnumWindows`, która nie niesie informacji o właścicielu, a filtr klasy `Chrome_WidgetWin_*` przepuszcza także `Chrome_WidgetWin_0`, używane przez Chromium dla okien niebędących oknami przeglądarki. Gdyby w oknie pomiaru pojawiło się widoczne okno z właścicielem (tooltip/popup) albo widoczne `Chrome_WidgetWin_0`, S10 zaliczyłoby poprawny press jako `browser window` lub `target not foreground` (fałszywy FAIL) albo wybrało zły uchwyt celu. Osiągalności nie wykazano: na ALDER jedyne widoczne okno przeglądarki to `Chrome_WidgetWin_1` bez właściciela, a `Find-WindowProcess` dla MediaStation zwrócił ten sam uchwyt co `MainWindowHandle` w stanie normalnym i zawieszonym. Rozstrzyga przebieg S10 na UM760 z Edge i Moonlightem: porównanie zbioru `pid:handle` i uchwytu celu z `MainWindowHandle` oraz brak fałszywych `browser window`. Naprawa: pole `Owner` (`GetWindow(hwnd, GW_OWNER)`) w `Get-TopLevelWindows` i pomijanie okien z właścicielem w obu miejscach.
status: done 2026-10-27
resolution: already resolved: tools/check-home-s10.ps1:235-243 Test-HasOwner reads the GW_OWNER field and is applied at lines 264, 299 and 385 (window enumeration, Select-EdgeWindow, Find-WindowProcess), so owned windows are skipped.

### DW-16: S10 nie odróżnia okien najwyższego poziomu z właścicielem (`GW_OWNER`) od okien bez właściciela: `EnumWindows` w `Get-BrowserWindowIds` i `Find-WindowProcess` przepuszcza widoczne okna z właścicielem

status: done 2026-10-23
origin: spec-deferred 176036279b85
source_spec: `tickets/epic-input/tickets/story-refactor-sweep-plan.md`
archived: 2026-10-26

### DW-17: `Keyboard` jest emitowane jako Action w `app` + `web` także bez `textFocus`; epic-osk musi zbramkować je w Orchestratorze, zanim podłączy OSK
origin: retro epiki 3, 2026-10-22 (F7a/A2)
location: src/MediaStation.Core/Input/InputPolicy.cs (emituje `Keyboard` w każdym wierszu AD-8); src/MediaStation.Core/Orchestrator/Orchestrator.cs:220-225 (ignoruje Actions inne niż `Home`)
source_spec: `tickets/epic-input/epic-input-retrospective.md`, A2
severity: medium
reason: AD-8/AD-9 każą otwierać OSK z `Keyboard` w `app` + `web` tylko przy `textFocus{active:true}`, a InputHub sam nie bramkuje i dziś Orchestrator ignoruje każdą Action poza `Home`, więc zachowanie odpowiada tabeli tylko przypadkiem. Pierwsza story epic-osk, która podłączy `Keyboard` do OSK, musi dodać bramkę `textFocus` w Orchestratorze i test: `Keyboard` w `app` + `web` bez `textFocus` nie otwiera OSK, a z `textFocus` otwiera. Bez tego przycisk Klawiatura otworzy OSK w przeglądarce bez pola tekstowego.
owner: epic-osk, decyzja refinementu epiki 4, 2026-10-26
note: 2026-10-30 epic-netflix-dpad nie przekazuje `Keyboard` do strony (wpis 6) i daje Orchestratorowi `textFocus` (wpis 20); bramka zostaje w epic-osk.
Update 2026-11-13 (auto), budowa 8.3 (ran on UM760): bramka jest w Orchestratorze (`Orchestrator.Osk.cs`, `OnKeyboardInApp`) i w testach (`OrchestratorOskTests`): `Keyboard` w `app` + `web` bez `textFocus` daje ślad `oskIgnored/noTextFocus` i zero komend, z `textFocus` daje `ShowOsk` i routing `osk`; `shell` ignoruje `Keyboard` (`shellNoTextFocus`); `moonlight` i `native` otwierają OSK nad oknem z `Hwnd`. Okno (8.4) jeszcze nie istnieje, więc wpis zamyka odbiór epiki.
status: done 2026-11-24
ticket: `_bmad-output/backlog/spike-epic-osk-deferred-risks.md`
resolution: bramka `Keyboard` zbudowana w 8.3 i rozszerzona w 8.25 (R8: otwiera i zamyka zawsze); epika przyjęta przez użytkownika 2026-11-23; odbiór rundy 3 przerwany przez użytkownika, części bez pokazu to ryzyko przyjęte przez niego
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte; bramka `Keyboard` zbudowana w 8.3 i rozszerzona w 8.25 (R8: otwiera i zamyka zawsze); epika przyjęta przez użytkownika 2026-11-23; odbiór rundy 3 przerwany przez użytkownika, części bez pokazu to ryzyko przyjęte przez niego.

### DW-18: Orchestrator nie zachowuje `rootPid` z `AppWindowAttached`, którego `epic-windows-audio` potrzebuje do AD-15.

status: done 2026-10-26
origin: retro epiki 2, 2026-10-22 (A3), przeniesione z prozy w `epic-orchestrator-lifecycle.md`
source_spec: `tickets/epic-orchestrator-lifecycle/epic-orchestrator-lifecycle-retrospective.md`, A3
severity: medium
archived: 2026-10-26

### DW-19: `OrchestratorTests` (1 553 linii) i switch dispatchu (12 gałęzi) nie zostały rozbite przed kolejnymi epikami.
origin: retro epiki 2 (A4), potwierdzone w retro epiki 3 (follow-through)
location: tests/MediaStation.Core.Tests/OrchestratorTests.cs; src/MediaStation.Core/Orchestrator/Orchestrator.cs:71-84
source_spec: `tickets/epic-input/epic-input-retrospective.md`, follow-through A4
severity: low
reason: `epic-input` dodała sink i command, nie gałąź, więc rozbicie nie stało się pilne. Wyzwalacz: pierwsza epika, która dodaje gałąź dispatchu (`epic-home-screen`, `epic-osk`) najpierw wydziela grupy handlerów per funkcja i dzieli plik testów.
owner: epic-home-screen, story 4.2 (refactor otwierający), 2026-10-26
status: done 2026-10-26
resolution: story 4.2 (`00c2c1d`): handlery Orchestratora w partialach (`Orchestrator.cs` 196 linii), testy podzielone (m.in. `OrchestratorFailureTests.cs`); retro epiki 4, F2/A2.

### DW-20: Plany ticketów nie zapisują HEAD zamknięcia, a squashe pętli są nazywane `Merge`.
origin: retro epiki 2 (A6), retro epiki 3 (A5)
location: bmad-loop (narzędzie), plany w `tickets/*/tickets/`
source_spec: `tickets/epic-input/epic-input-retrospective.md`, F17
severity: low
reason: Atrybucja per ticket zadziałała, bo żadna epika się nie przeplatała; następna przeplatana będzie wymagała ręcznej oceny zakresu commitów. Naprawa po stronie pętli: zapisać close HEAD w planie przy zamknięciu, nie etykietować jednorodzicowych squashy jako `Merge`.
owner: bmad-loop tooling
status: closed
resolution: odrzucone 2026-11-29 (auto), Sofia: narzędzie bmad-loop jest usunięte (`46f543cb`), więc nie ma czego naprawiać
ticket: `_bmad-output/backlog/story-bmad-loop-close-head-timeout-reconciliation.md`
Update 2026-11-29 (auto), Sofia, sprzątanie po MVP, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): odrzucone, decyzja użytkownika z planu „co dalej” (2026-11-29). Pętla bmad-loop nie działa od `46f543cb` (budowy idą przez Leady `fp`), więc ten brak nie ma już miejsca, w którym występuje. Bilet `story-bmad-loop-close-head-timeout-reconciliation.md` nie istnieje w `_bmad-output/backlog/`.

### DW-21: Pętla nie uzgadnia planu w stanie `built` z sesją dev zakończoną timeoutem.
origin: retro epiki 2 (A7)
location: bmad-loop (narzędzie)
source_spec: `tickets/epic-input/epic-input-retrospective.md`, follow-through A7
severity: low
reason: Nie wystąpiło w epice 3 (brak timeoutu sesji dev), więc ani niezrealizowane, ani obalone. Zostaje jako znany brak do pierwszego timeoutu.
owner: bmad-loop tooling
status: closed
resolution: odrzucone 2026-11-29 (auto), Sofia: narzędzie bmad-loop jest usunięte (`46f543cb`), więc nie ma czego naprawiać
ticket: `_bmad-output/backlog/story-bmad-loop-close-head-timeout-reconciliation.md`
Update 2026-11-29 (auto), Sofia, sprzątanie po MVP, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): odrzucone, decyzja użytkownika z planu „co dalej” (2026-11-29). Pętla bmad-loop nie działa od `46f543cb` (budowy idą przez Leady `fp`), więc ten brak nie ma już miejsca, w którym występuje. Bilet `story-bmad-loop-close-head-timeout-reconciliation.md` nie istnieje w `_bmad-output/backlog/`.

### DW-22: Clip kursora jest liczony tylko przy zmianie `epoch`; zdegenerowany `GetWindowRect` jest przyjmowany jako clip.
origin: retro epiki 3, 2026-10-23 (F9/A6/Q5)
location: src/MediaStation.App/Platform/Input/ClipCursorGate.cs:54-57; InputHub.SyncClip
source_spec: `tickets/epic-input/epic-input-retrospective.md`, F9, A6
severity: medium
reason: Dla stałego, nieaktywowanego okna OSK epoch-only wystarcza na start. Epic-osk musi odrzucić zdegenerowany (zerowy, zminimalizowany) `GetWindowRect`, bo inaczej każde kliknięcie w trybie `osk` zostanie połknięte, oraz przemierzyć clip przy przesunięciu lub zmianie rozmiaru okna i przy zmianie aktywacji. Wspólnie z DW-11 (przestrzeń DPI).
owner: epic-osk
status: done 2026-11-14
ticket: `_bmad-output/backlog/spike-epic-osk-deferred-risks.md`
Update 2026-11-14 (auto), budowa 8.6 [ticket 8.6], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte. `ClipCursorGate` jest stanowy: clip obowiązuje tylko dla okna widocznego (`IsWindowVisible`), niezminimalizowanego (`IsIconic`), o niezerowym polu i przecinającego monitor (`MonitorFromRect`, `MONITOR_DEFAULTTONULL`); inaczej clipu nie ma i żaden klik nie jest połykany, bez `inputHubError`. Wątek Input liczy clip od nowa przy każdej zmianie wiersza routingu, każdym zdarzeniu myszy i każdym klawiszu (zmiana foreground widziana w callbacku): przesunięcie, zmiana rozmiaru (rząd wariantów) i clip systemu zmieniony przez inny proces zakładają go od nowa; porażka `GetWindowRect` albo `ClipCursor` zwalnia clip i raportuje raz na przejście w porażkę. Obce okno na wierzchu zwalnia clip bez zmiany `mode`. Testy: `ClipCursorGateTests` (zerowy, ukryty, zminimalizowany, poza monitorem, przesunięcie, rozmiar, clip systemu, obce okno, porażki). Żywa kontrola: clip równy oknu po otwarciu i przywrócony po zdjęciu przez kontrolę.

### DW-23: Wzorzec „źródła App linkowane do `MediaStation.Core.Tests`" (19 plików) jest opisany tylko komentarzem w csproj.
origin: retro epiki 3, 2026-10-23 (F5/A7)
location: tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj
source_spec: `tickets/epic-input/epic-input-retrospective.md`, A7
severity: low
reason: Świadoma konwencja (accepted as-is), ale niezapisana w architekturze, więc jest odkrywana ponownie. Przy następnym dotknięciu architektury dopisać ją jako konwencję projektu.
owner: author, następny pass architektury
status: done 2026-10-26
resolution: konwencja dopisana w architekturze (commit 11c7d36): Consistency Conventions, wiersz „Testy kodu App” (linkowanie źródeł App bez WPF, WebView2 i Win32 do `MediaStation.Core.Tests`, wydzielanie testowanej logiki z typów WPF/WebView2/Win32), oraz AD-13 → Testy.

### DW-24: Dedupe wciśniętych usages w kalibracji czyści wszystkie usages przy dowolnym key-up pilota.
origin: retro epiki 3, 2026-10-23 (F10/A8)
location: src/MediaStation.Core/Input/InputCalibration.cs
source_spec: `tickets/epic-input/epic-input-retrospective.md`, A8
severity: low
reason: Przy równoległym trzymaniu dwóch przycisków pilota puszczenie jednego pozwala zalogować drugi ponownie. Klucz dedupe powinien być VK→usage, nie globalny reset.
owner: backlog: story „`--calibrate-input` zapisuje wybrany przycisk Klawiatura do input.json”, 2026-10-26
status: done 2026-10-28
resolution: resolved by sweep bundle dw-calibrate-input-hardening
resolution-undo: bb3da08324fed9006132303b8ad20dfbecd360dfd9469d8aeaf7458207d66c5b 2026-10-28 7374617475733a206f70656e
ticket: `_bmad-output/backlog/story-calibrate-input-dedupe-usages.md`

### DW-25: `InputHub` (815 linii) i `InputPolicy` (678 linii) przerosły rolę „cienkiego adaptera".
origin: retro epiki 3, 2026-10-23 (F2/F3/A11)
location: src/MediaStation.App/Platform/Input/InputHub.cs; src/MediaStation.Core/Input/InputPolicy.cs
source_spec: `tickets/epic-input/epic-input-retrospective.md`, A11
severity: low
reason: Klasy są spójne, ale każda story dokładała 150-520 linii. Przed rozszerzeniem przez epic-osk lub epic-browserhost wydzielić z `InputHub` polling XInput i pointer/clip, a z `InputPolicy` mapowanie pada; wspólny helper pompy w tle przy trzeciej pompie.
owner: epic-osk (decyzja PO 2026-10-30, epic-browserhost zamknięty bez tego podziału)
status: done 2026-11-14
ticket: `_bmad-output/backlog/spike-epic-osk-deferred-risks.md`
Update 2026-11-14 (auto), budowa 8.11 [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): decyzja: wspólny helper pompy w tle odrzucony. Duplikacja ok. 55–60 linii w `KeyInjectionPump` i `ForegroundTextSink`, a trzecia „pompa” (gamepad) to `WM_TIMER` na wątku `InputHub`; `ActionPump` i `Win32AudioRouterPort` mają własne `AutoResetEvent` i raport `Join`, więc helper ich nie obejmie, a wyścigi `_stopping`/`Dispose` to ryzyko bez zysku. Uzasadnienie zapisane w komentarzu klasy `ForegroundTextSink`. Wydzielenie pollingu XInput i pointera/clipu z `InputHub` zrobiła 8.2 (`GamepadPoller`, `PointerInput`), a sweep dodał do nich szwy i testy (DW-224, DW-244).
resolution: budowa 8.11 [ticket 8.11, 2026-11-14 (auto)]: wydzielenie pollingu XInput i pointera zrobione w 8.2, szwy i testy w 8.11 (DW-224, DW-244); wspólny helper pompy odrzucony z powodem zapisanym w komentarzu klasy `ForegroundTextSink.cs`.

### DW-26: Refactor sweep (3.10) nie miał listy zakresu i zużył 20,5 M tokenów (budżet 2 M).
origin: retro epiki 3, 2026-10-23 (F16/A10)
location: bmad-loop (planowanie sweepów), PO
source_spec: `tickets/epic-input/epic-input-retrospective.md`, A10
severity: low
reason: Zakres „odroczone znaleziska ze stories 1-9" rozrósł się do przepisania narzędzia, które potem wymagało własnego review, pominiętego. Sweep ma mieć listę ID z ledgera, dzielić się przy przekroczeniu budżetu sesji i nie przepisywać narzędzi bez wpisu w ledgerze. Story 4.10 zastosowała to: lista ID ustalona na starcie była pusta (stories 4.1–4.9 i 4.11 odroczyły 0 znalezisk), kodu nie zmieniono. Wpis zostaje `open` do zamknięcia przez orkiestrator/PO po jego weryfikacji 4.10.
owner: PO / bmad-loop tooling; zastosowane w zakresie story 4.10 (Refactor sweep z zamkniętą listą ID), 2026-10-26
status: done 2026-10-26
resolution: zasada zastosowana i zweryfikowana w 4.10 (`2d7cfaa`): lista ID ustalona na starcie, pusta, bez zmian w kodzie i bez przepisywania narzędzi; retro epiki 4, follow-through A10. Zamknięte przez PO.

### DW-27: `--calibrate-input` filtruje po sygnaturach z `input.json`, więc nowy pilot (inny VID/PID) nie daje żadnego logu.
origin: retro epiki 3, 2026-10-23 (Q4)
location: src/MediaStation.Core/Input/InputCalibration.cs; `spike/` (sygnatury G20S Pro)
source_spec: `tickets/epic-input/epic-input-retrospective.md`, Q4
severity: low
reason: Decyzja 2026-10-23: na teraz wystarcza ręczne odkrycie sygnatury (G20S Pro znany ze spike S10). Ulepszenie: kalibracja loguje nieznane urządzenia HID, gdy nic nie pasuje. Dotyczy kroku odbioru „wybór przycisku Klawiatura".
owner: author, kiedy zmieni się pilot
status: done 2026-10-28
resolution: resolved by sweep bundle dw-calibrate-input-hardening
resolution-undo: bb3da08324fed9006132303b8ad20dfbecd360dfd9469d8aeaf7458207d66c5b 2026-10-28 7374617475733a206f70656e
ticket: `_bmad-output/backlog/story-calibrate-input-accept-new-remote-signature.md`

### DW-28: Generator schematów (`MediaStation.SchemaExport`) i zwykły `dotnet publish` nie działają na maszynach z Application Control.
origin: plan AD-8 foreground gate, 2026-10-23
location: `tools/MediaStation.SchemaExport`; `web/contracts/schema`, `web/contracts/generated`; build `src/MediaStation.App`
source_spec: `_bmad-output/plan-ad8-foreground-gate.md`
severity: medium
reason: Application Control blokuje świeży niepodpisany `MediaStation.SchemaExport.dll` (0x800711C7, CodeIntegrity 3077/3033), więc `dotnet build` nie odświeża `web/contracts` i publish wymaga `-p:SkipWebBuild=true`, ręcznego `npm run build` w `web/` i ręcznego skopiowania `web/shell/dist` do `publish/shell`. Schemat `set-managed-windows.schema.json` i `generated/set-managed-windows.ts` zostały napisane ręcznie w formacie istniejących plików (pliki nie są w gicie, więc nic nie rozjeżdża się w repo; test `CoreMessageContractTests` sprawdza kształt schematu z kodu). Dotyczy też UM760, jeśli ma tę samą politykę. Rozwiązanie: podpisać narzędzie albo dodać je do reguł Application Control; alternatywnie generować schematy z testów.
owner: epic-home-screen, story 4.1, 2026-10-26
status: done 2026-10-26
resolution: story 4.1 (`d7780e4`): eksport schematów w przebiegu testów; odbiór epiki 4 na UM760 (P0.2, P0.3): `dotnet publish` bez ręcznych kroków i czysty `git status` po buildzie.

### DW-29: `check-home-s10.ps1` nie znajduje okna Edge jako celu (`no target window`), mimo że okno Edge jest otwarte.
origin: plan `tickets/epic-input/epic-input-um760-acceptance-2.md`, S12 (rerun 1), 2026-10-25
location: `tools/check-home-s10.ps1` (wybór celu `edge`)
source_spec: `tickets/epic-input/epic-input-um760-acceptance-2.md`, S12; DW-13, DW-14, DW-15
severity: medium
reason: Na UM760 (HEAD 2bb3c95) powtórka S12 z otwartymi przez użytkownika oknami dała moonlight 4/4 i desktop 4/4, ale edge 4 × `no target window`; shell-hung dał 2 × `browser window` i 2 × `target not foreground`. Przyczyna nie zbadana (acceptance nie diagnozuje); powiązane z DW-13/14/15 (wykrywanie okien Edge po `pid:handle`, `GW_OWNER`). Bez tego nie ma wyniku 16/16 (Done when 3).
owner: bmad-build (S12 odbioru epiki 3)
status: done 2026-10-26
resolution: bug 3.13 (`07a5cde`) zmienił wybór celu Edge i kolejność celów; odbiór epiki 3 (`epic-input-um760-acceptance-3.md`, S13, HEAD 08eaade, UM760): dwa uruchomienia 16/16 i 4/4.

### DW-30: `rawInput` w `--calibrate-input` loguje tylko Home i Back; OK, strzałki nie dają wpisów, a przycisk asystenta głosowego G20S Pro ma tylko usage 0x00CF bez VK.
origin: plan `tickets/epic-input/epic-input-um760-acceptance-2.md`, S9 i S10, 2026-10-25
location: `src/MediaStation.Core/Input/InputCalibration.cs`; `src/MediaStation.App/Platform/Input/InputHub.cs`; AD-8
source_spec: `tickets/epic-input/epic-input.md`, Done when 5; `tickets/epic-input/tickets/story-home-przy-shellu-na-wierzchu-bez-raw-input-klawiatury.md`, wymaganie 4
severity: medium
reason: Trzy przebiegi S9 na UM760 (HEAD 2bb3c95): wpisy tylko Home (vk 0xAC, usage 0x0223) i Back (vk 0xA6, usage 0x0224), oba injected true, `llBeforeRawMs` null; brak OK i strzałek; asystent głosowy: usage 0x00CF, `hasVk` false. Kryterium „≥7 wpisów z hasVk” niespełnione. S10: żaden przycisk z VK nie pasuje na Klawiaturę, więc Source conflict do `bmad-architecture` (wyzwalacz HID zamiast VK, zmiana AD-8). Dodatkowo obserwacja użytkownika: Home w trybie kalibracji (nie połyka klawiszy) otworzył Edge.
owner: bmad-architecture (Source conflict), bmad-build (wpisy kalibracji)
status: done 2026-10-26
resolution: bug 3.14 (`c0dabb3`, kryterium zawężone w `120f28f`), AD-8 z wyzwalaczem HID `0x00CF` (`e9fab30`), stories 3.15–3.17 (`5498b5f`, `f4b931b`, `08eaade`); odbiór epiki 3 na UM760 zaakceptowany (`epic-input-um760-acceptance-3.md`).

### DW-31: Zawieszony shell zasłonięty oknem-duchem `dwm` nie dostaje Home od hooka LL (brak `keyEnter`/`action` w logu aplikacji), więc Home otwiera przeglądarkę.
origin: spec-deferred 36ef84bc8a59
location: src/MediaStation.App/Platform/Input/InputHub.cs (hook LL)
source_spec: `tickets/epic-input/tickets/bug-check-home-s10-home-przy-zawieszonym-shellu-i-cel-edge-nie-d-plan.md`
severity: medium
reason: Logi przebiegów 1 i 2 z 2026-10-25 (brak wpisów w oknach shell-hung #1 i #2, na wierzchu `Ghost` procesu `dwm`) oraz sonda na UM760: z duchem na wierzchu wstrzyknięte Enter nie dało `keyEnter`, bez ducha dało. Wstrzyknięcie mogła zablokować UIPI, więc dla fizycznego pilota rozstrzygnie dopiero przebieg użytkownika; ewentualna poprawka to zmiana uprawnień hooka (AD-8).
owner: epic-daily-use
status: done 2026-11-29
resolution: `f50e41e7` (ticket 14.10): `App.OnStartup` calls `DisableProcessWindowsGhosting` once, in the main mode only, before `CompositionRoot.Start` and the first window (AD-8 decision 6, AD-15); the gate is unchanged.
decision: 2026-10-28 Verify with physical remote first
decision: 2026-10-28 Verify with physical remote first
ticket: `_bmad-output/initiative-mediastation-mvp/tickets/epic-daily-use/tickets/bug-home-shell-hung-dwm-ghost-hook.md`
Update 2026-11-29 (auto), Sofia, cięcie epic-daily-use, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): właściciel `epic-daily-use` (był: brak); wpis 10 (bilet `tickets/epic-daily-use/tickets/bug-home-shell-hung-dwm-ghost-hook.md`, dawniej bilet 10 backlogu), decyzja drogi w punkcie (6) wpisu 1. Decyzja użytkownika z planu „co dalej” (2026-11-29).
Update 2026-11-29 (auto), Winston, wpis 14.1, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): decyzja (6) w AD-8 („Zawieszony shell bez okna-ducha”) i AD-15: proces trybu głównego woła `DisableProcessWindowsGhosting` przed pierwszym oknem, więc nad zawieszonym shellem nie ma ducha `dwm`, hook dostaje klawisze, a bramka zostaje bez zmian; skutek na Windows 11 sprawdza odbiór epiki na UM760; duch nad zawieszonym oknem innego procesu zostaje oknem obcym i luką poza zakresem; buduje wpis 14.10.
Update 2026-11-29 (auto), Dev 14.10, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): droga z decyzji (6) AD-8 gotowa w kodzie (seam `WindowGhostingStartup` + port `IWindowGhosting`, decyzja `StartDecision.DisablesWindowGhosting` w Core, testy z fałszywym portem); testy bramki i huba potwierdzają Home nad shellem bez ducha. Skutek na Windows 11 i Home z fizycznego pilota przy zawieszonym shellu sprawdza odbiór epiki na UM760 (kontrole na żywo wyłączone). Powód S10 „target not foreground (DWM ghost over the shell)” oznacza teraz, że droga zawiodła: decyzja wraca do Winstona (kryterium 5 ticketu).

### DW-32: Domyślny cel Edge to pierwsze okno `msedge` z tytułem, więc może to być obce okno użytkownika (np. DevTools, PWA).
origin: spec-deferred 34503e8bb1f7
location: tools/check-home-s10.ps1 Select-EdgeWindow
source_spec: `tickets/epic-input/tickets/bug-check-home-s10-home-przy-zawieszonym-shellu-i-cel-edge-nie-d-plan.md`
severity: low
reason: `Select-EdgeWindow` nie odróżnia okien tego samego procesu; zawężenie daje `-EdgeTitle`. Skutek: Home wysyłany nad niewłaściwym oknem Edge, wynik nadal mierzy log aplikacji.
status: done 2026-10-28
resolution: resolved by sweep bundle dw-s10-select-edge-window
resolution-undo: 54d7f6d1f822fd8c918dddaa39634bece12a278f969945de2c34b7d705e2ef76 2026-10-28 7374617475733a206f70656e
ticket: `_bmad-output/backlog/bug-s10-select-edge-window.md`

### DW-33: Stany kafelka `Starting`, `Stopping`, `Foreground` i `Background`, kropka „w tle”, powrót fokusu na ostatni kafelek i długie OK na `Background` nie zostały sprawdzone na żywym shellu.
origin: odbiór epiki 4 na UM760, 2026-10-26 (`tickets/epic-home-screen/epic-home-screen-um760-acceptance.md`, Poza zakresem i werdykt)
location: web/shell (kafelek, zakładki, model fokusu, AppMenu); Orchestrator (snapshot z `focusRequest`)
source_spec: `tickets/epic-home-screen/epic-home-screen.md`, R2, R3, R4, Done when 2, 3, 4
severity: medium
reason: Bez hostów jedynym stanem osiągalnym na UM760 był `Failed`; reszta jest pokryta tylko testami na snapshotach testowych (decyzja tracer bulleta epiki 4). Pierwsze prawdziwe okno aplikacji daje dev harness epic-windows-audio (story 5.1). Odbiór tej epiki na UM760 dokłada scenariusze: kafelek w `Starting` i `Foreground` po OK, w `Background` z kropką na zakładce po Home, fokus na ostatnim kafelku po powrocie, AppMenu z długiego OK na `Background`, a w logu `RestartApp` odróżniony od `CloseApp` (po restarcie nowy start aplikacji).
owner: epic-windows-audio (odbiór całej epiki przez `fp-acceptance`), decyzja PO przy zamknięciu epiki 4, 2026-10-26
status: done 2026-10-30
resolution: already resolved: epic 5 UM760 acceptance (epic-windows-audio-um760-acceptance.md, verdict accepted, epic closed in 99fdfbd) covered tile states, background dot, focus return and AppMenu Restart vs Close (S2-S18, S11-S14 passed without reservations).

### DW-34: `tools/inject-power.ps1` liczy wszystkie `snapshotPublished` procesu, więc na aplikacji używanej przed skryptem kończy się fałszywym FAIL.
origin: odbiór epiki 4 na UM760, 2026-10-26, S18 (pierwszy przebieg)
location: tools/inject-power.ps1 (sprawdzenie `snapshotPublished: expected 3`, `seq` od 1)
source_spec: `tickets/epic-home-screen/epic-home-screen-um760-acceptance.md`, S18
severity: low
reason: Przy aplikacji działającej od S5 skrypt zobaczył 9 snapshotów (rev 1–7 sprzed wybudzeń) i `seq 1 instead of 2`, choć oba wybudzenia dały poprawne `focusRequest{default}` z rosnącym `seq`; powtórka na świeżo uruchomionej aplikacji przeszła. Naprawa: liczyć snapshoty i `seq` względem ostatniego snapshotu przed pierwszym `powerSignalInjected`, albo odmówić startu z jasnym komunikatem, gdy aplikacja ma historię. Do tego czasu plany odbioru uruchamiają S18 na świeżej aplikacji.
owner: epic-windows-audio, story 7 (Refactor sweep, zamknięta lista), 2026-10-26
status: done 2026-10-27
resolution: already resolved: tools/inject-power.ps1:205-215 Get-WakeSnapshotProblems treats snapshots before the first powerSignalInjected marker as history and takes the last as baseline, with seq asserted as baseline+1 and +2.

### DW-35: Granica most/okno shella (4.3/4.11) i przyrost `tokens.css` (6 commitów) nie przeszły review na poziomie całej epiki.
origin: retro epiki 4, 2026-10-26 (F5/A3)
location: src/MediaStation.App/Shell/ (`ShellBridge`, `ShellOutbox`, `ShellWindow`); web/shell/src/tokens.css
source_spec: `tickets/epic-home-screen/epic-home-screen-retrospective.md`, F5, A3
severity: low
reason: Review szło per ticket; retro nie uruchomiło review diffu `fe0a400..2d7cfaa`. Odbiór na UM760 nie pokazał błędów hosta shella (0× `navigationBlocked`, `newWindowBlocked`, `webViewProcessFailed`), więc ryzyko dotyczy struktury, nie zachowania. Jedno `bmad-review` tych plików przed pierwszą story, która zmienia most albo `tokens.css`.
owner: pierwsza story, która zmienia `ShellBridge`, `ShellOutbox`, `ShellWindow` albo `tokens.css` (plan epiki 5 ich nie zmienia, 2026-10-26)
note: 2026-10-30 Pierwszą kandydatką jest epic-netflix-dpad, wpis 21; jego plan zapisuje, czy warunek zaszedł.
status: done 2026-11-09
resolution: 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: review całej granicy mostu i `tokens.css` odbyło się w planie 7.21 (`bmad-review` DW-35, znaleziska w Implementation Notes), a jego wyniki są w DW-114–DW-117; zamknięte przez PO.

### DW-36: `MissingHostPort` odpowiada `CommandFailed{ errorCode: unexpected }`, więc każdy OK na kafelku bez hosta daje `warn commandFailed`, nieodróżnialny od prawdziwej awarii.
origin: odbiór epiki 4 na UM760, 2026-10-26, S5 (pierwszy przebieg, zmiana planu z `--allow "msg=commandFailed"`)
location: src/MediaStation.App/Hosts/MissingHostPort.cs:45,59
source_spec: `tickets/epic-home-screen/epic-home-screen-um760-acceptance.md`, S5
severity: low
reason: Brak hosta jest stanem przewidzianym (decyzja tracer bulleta), a `unexpected` znaczy awarię, więc plany odbioru muszą dopuszczać `commandFailed` i tracą czułość na prawdziwe błędy. Rozwiązanie: dedykowany `ErrorCode` (np. `HostMissing`) w AD-4 albo zniknięcie `MissingHostPort` dla typów z prawdziwym hostem; rozstrzyga epic-browserhost przy pierwszym prawdziwym hoście.
owner: epic-moonlight-native (`MissingHostPort` zostaje dla `native` i dla `moonlight` bez harnessu; decyzja PO 2026-10-30, epic-browserhost zamknięty bez zmiany tego adaptera)
status: done 2026-11-29
resolution: nieaktualne dla obecnych typów: po 10.1 i 10.3 każdy typ (`web`, `moonlight`, `native`) ma host, więc `HostSelection.For` nie zwraca `Missing`, a `MissingHostPort` jest nieosiągalny (Update Dev 10.12); zostaje tylko jako awaryjne wyjście dla przyszłego typu
Update 2026-11-25 (auto), Dev 10.12, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): po 10.1 i 10.3 każdy typ (`web`, `moonlight`, `native`) ma host, więc `HostSelection.For` nie zwraca `Missing` i `MissingHostPort` jest nieosiągalny dla trzech typów; zostaje jako awaryjne wyjście dla przyszłego typu i dla testów (komentarz klasy to mówi). Do zamknięcia przez Sofię jako nieaktualny dla obecnych typów.
Update 2026-11-29 (auto), Sofia, zamknięcie epic-moonlight-native, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte; nieaktualne dla obecnych typów: po 10.1 i 10.3 każdy typ (`web`, `moonlight`, `native`) ma host, więc `HostSelection.For` nie zwraca `Missing`, a `MissingHostPort` jest nieosiągalny (Update Dev 10.12); zostaje tylko jako awaryjne wyjście dla przyszłego typu.

### DW-37: Sessions muted by a MediaStation instance that crashed or was killed stay muted after restart, because the engine ledger is empty and Unmute only restores what it muted.
origin: spec-deferred 0b621765860a
location: src/MediaStation.App/Platform/Audio/AudioRouterEngine.cs
source_spec: `tickets/epic-windows-audio/tickets/story-audiorouter-wyciszenie-drzewa-procesow-od-rootpid-i-nowe-ses-plan.md`
severity: medium
reason: ISimpleAudioVolume mute persists for the life of the browser session; after supervised restart and adoption, UnmuteProcessTree finds no ledger entries. Settle by deciding in story 3 whether an explicit Unmute forces unmute of in-tree sessions outside the ledger.
status: done 2026-10-27
resolution: story 5.3 (`b955fc4`): adopcja wysyła `MuteProcessTree`, a silnik przy wyciszaniu sesji spoza rejestru zapisuje ją w rejestrze (`AudioRouterEngine.Mute`), więc następne `UnmuteProcessTree` ją odcisza; sprawdzone w kodzie przez PO.

### DW-38: Notatki w plikach ticketów (epic-browserhost, epic-osk, epic-windows-audio) nadal opisują tryb okna i źródło wersji jako otwarte pytania.
origin: spec-deferred 2373b289ca6d
location: tickets/epic-browserhost/epic-browserhost.md:43-44
source_spec: `tickets/epic-browserhost/tickets/spike-tryb-okna-przegladarki-i-zrodo-wersji-poza-cdp-plan.md`
severity: low
reason: Edge-case-hunter wskazał epic-browserhost.md (Notes: dwa Open question), epic-osk.md i epic-windows-audio.md ("czeka na story 1"). Workflow zabrania zapisu w plikach ticketów, więc to zadanie dla Sofii po oznaczeniu 6.1 jako done.
status: done 2026-10-27
resolution: Update z rozstrzygnięciem AD-1/AD-13 dopisany w Notes epic-browserhost, epic-osk i epic-windows-audio.

### DW-39: Gdy BrowserHost padnie po starcie przeglądarki, a przed zalogowaniem BrowserVersionChanged, następny start widzi from==to i zmiana wersji ginie.
origin: spec-deferred 7a8458976315
location: architecture-mediastation.md AD-13 (Aktualizacja przeglądarki)
source_spec: `tickets/epic-browserhost/tickets/spike-tryb-okna-przegladarki-i-zrodo-wersji-poza-cdp-plan.md`
severity: low
reason: Last Version zapisuje przeglądarka przy starcie, a zdarzenie loguje BrowserHost. Do rozstrzygnięcia w story BrowserHost (np. log from/to przed launchem albo własny zapis ostatnio zalogowanej wersji).
status: done 2026-10-30
resolution: story 6.4 (`6319f01`): `browserVersion`/`browserVersionChanged` idą do logu przed `appLaunch`; testy `Version_change_is_logged_before_launch_even_when_cdp_then_never_answers`, `Changed_version_is_logged_before_app_launch_and_confirmed_by_get_version`, `Same_version_logs_only_browser_version_before_app_launch` przechodzą (UM760, 2026-10-30); sweep 6.8, Sweep ledger. Zamknięte przez PO.

### DW-40: Kiosk nie był sprawdzony przy kilku monitorach, po zmianie rozdzielczości lub wyłączeniu TV, ani z nakładką OSK nad oknem.
origin: spec-deferred 645cbb60e6a4
location: architecture-mediastation.md AD-1
source_spec: `tickets/epic-browserhost/tickets/spike-tryb-okna-przegladarki-i-zrodo-wersji-poza-cdp-plan.md`
reason: Pomiar miał jeden monitor 1920x1080. Nakładka nad pełnoekranowym Edge jest pierwszą story epiki OSK (Deferred w spine), a zachowanie okna po wygaszeniu ekranu należy do WindowManager.
note: 2026-10-30 Odbiór epic-browserhost na UM760, monitor DELL P2415Q po DisplayPort: przy 3840x2160 → 1920x1080 → powrót oraz po wyłączeniu i włączeniu monitora okno zakrywało cały ekran, a Home wracał (S22–S30). Wynik nie przesądza o TV na HDMI; drugiego monitora nie było (S31 n/a).
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: odbiór epiki 7 szedł na monitorze Dell P2415Q wprost na HDMI (P0.5); S39 bez wyłączenia TV (nie dotyczy). Część o TV przechodzi do odbioru epic-netflix-stabilization, część OSK zostaje w epic-osk.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: odbiór szedł na ekranie 3840x2160 wprost na HDMI (P0.5), TV nie było (S46 nie dotyczy). Część o TV przechodzi do odbioru epic-osk, który i tak sprawdza nakładkę nad kioskiem.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open
Update 2026-11-13 (auto), budowa 8.1, ran on UM760: część OSK zmierzona na jednym ekranie 3840×2160 (200%), Edge 157 w `--kiosk` z flagami AD-1: nakładka topmost z `WS_EX_NOACTIVATE` jest widoczna nad kioskiem (5/5 punktów `WindowFromPoint`), także po Home i powrocie (minimalizacja `SW_SHOWMINNOACTIVE` i `SW_RESTORE`), a foreground i fokus pola zostają w Edge (AD-9, punkt „Pomiar [ticket 8.1]”); po powrocie foreground Edge ustawia runner (Alt + `SetForegroundWindow`), więc utrzymanie foreground na ścieżce powrotu produktu sprawdza wpis 8.4. Zostaje: kilka monitorów, TV i wyłączenie TV (odbiór epic-osk na UM760).
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-moonlight-native` (był: TV: odbiór epic-osk na UM760, jeśli użytkownik ma TV pod ręką; OSK: epic-osk. Decyzja PO 2026-11-11 (auto)); foreground `TextSink`, OSK w Plexie i UI Moonlighta, test Notatnika (DW-301: jeden właściciel, R5-A4) i kafelek bez hosta.
Update 2026-11-29 (auto), Sofia, zamknięcie epic-moonlight-native, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `backlog po MVP` (był: epic-moonlight-native); zmiana zachowania produktu bez epiki w MVP; Program Lead przydziela ją inicjatywie albo wpisowi backlogu.
Update 2026-11-29 (auto), Sofia, cięcie epic-daily-use, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): właściciel `epic-daily-use` (był: backlog po MVP); wpis 7 (OSK po zmianie ekranu i wpis logu `displayChanged`); pokrycie ekranu przy prawdziwym TV sprawdza odbiór epiki na UM760. Decyzja użytkownika z planu „co dalej” (2026-11-29).
Update 2026-11-29 (auto), budowa 14.7 [ticket 14.7], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zbudowane i sprawdzone testami bez prawdziwych okien: źródło zdarzenia zmiany ekranu za interfejsem (`IDisplayChangeSource`, adapter `SystemEvents.DisplaySettingsChanged`), przeliczenie położenia otwartej OSK na monitorze shella (`WindowOskPort.DisplayChanged`, wpis `oskRepositioned`) i wpis `displayChanged` z granicami monitora, shella i okna na pierwszym planie oraz polami `shellCovers` i `foregroundCovers`. Okno przeglądarki zostaje przy `--kiosk`. Wpis zostaje `open`: zostaje odbiór epiki na UM760 z prawdziwym TV na HDMI (wyłączenie i włączenie przy Netfliksie i przy otwartej OSK, zmiana rozdzielczości; kontrole na żywo są wyłączone). Odbiór czyta ostatni wpis `displayChanged` serii (kilka zdarzeń na jedno wyłączenie TV): `shellCovers` i `foregroundCovers` równe `true`, OSK na monitorze shella. Okno, które nie pokrywa ekranu, albo OSK z nieaktualnym położeniem po serii zdarzeń to nowy wpis DW.
Update 2026-11-29 (auto), sweep 14.9, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): właściciel odbiór epic-daily-use na UM760 (fp-acceptance) (był: epic-daily-use); kod wpisu 14.7 jest w epice, zostaje prawdziwy TV na HDMI w odbiorze; status open.
Update 2026-11-30 (auto), Sofia, zamknięcie epic-daily-use, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `backlog po MVP` (był: odbiór epic-daily-use na UM760 (fp-acceptance)); status open. Szybki odbiór 2026-11-30 (`tickets/epic-daily-use/epic-daily-use-um760-acceptance.md`, punkt Q8): użytkownik przyjął punkt słowem „Wszystkie pozostałe Q akceptuję”, bez testu TV off/on i bez zmiany rozdzielczości; log nie ma wpisu `displayChanged` z prawdziwego TV. Część kodu jest zrobiona (14.7, testy). Wpis zostaje `open`, bo nikt nie sprawdził prawdziwego TV na HDMI ani kilku monitorów, a ten wpis jest jedynym zapisem tej luki. Problem w codziennym użyciu (OSK albo kiosk poza ekranem po TV off/on) daje wpis naprawczy z tego wpisu.
Update 2026-11-30 (auto), Winston, retro epic-daily-use D1, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): reguły są teraz w AD-15 (punkt „Zmiana ekranu”: wpis `displayChanged`, jego pola, seria i porażki) i w AD-9 (punkt „Zmiana ekranu”: wpis `oskRepositioned {showId}`); `location` AD-1 jest historyczne. Dla odbioru TV off/on: nikt nie zmierzył, czy wyłączenie TV na HDMI daje zdarzenie, więc brak wpisu `displayChanged` też jest wynikiem. Seria to wpisy w odstępach poniżej 5 s, a odbiór czyta wpis z najwyższym `seq`. Wpis nie jest sam dowodem: odbiór porównuje go z obrazem na ekranie, a `width` i `height` okna z monitorem. `shellDpi` to systemowe DPI z początku sesji (App jest `SYSTEM_AWARE`), więc nie pokazuje zmiany skali. `oskRepositioned` nie ma prostokąta, więc położenie OSK odbiór sprawdza na ekranie. Pole `monitorDpi`, prostokąt i `seq` w `oskRepositioned` to poprawki AD-15 i AD-9, gdy odbiór ich potrzebuje. Właściciel bez zmiany (`backlog po MVP`); status open.

### DW-41: Home pressed while the shell is already the mode (app window raised by Alt+Tab or script) is logged as an action but sends no window commands, so the app stays on top.
origin: spec-deferred 5fd06e4660a2
location: src/MediaStation.Core/Orchestrator (Home in shell mode)
source_spec: `tickets/epic-windows-audio/tickets/story-edge-i-chrome-w-trybie-okna-z-6-1-i-moonlight-borderless-prz-plan.md`
severity: medium
reason: Observed on UM760 while building 5.5: with the app restored outside MediaStation, presses 2-4 of -Restore failed 3 of 4 until the script resumed the app through the product (OK on the tile). Epic note says "powrót daje Home".
status: done 2026-10-27
resolution: resolved by sweep bundle dw-decision-dw-41
resolution-undo: c53354fb5b41cdd93673be0e91c73922c9e0aaaf5e98332af8b6a188489cb9b7 2026-10-27 7374617475733a206f70656e
decision: 2026-10-27 Home in shell mode re-asserts the shell — In OnHome, when no app is Foreground or Starting, emit ShowShell and, for Background apps with a known Hwnd, MinimizeWindow, without changing app state; add Orchestrator tests for Home in shell mode with a Background app and for no app at all, and check the epic-windows-audio -Restore scenario in the check script.

### DW-42: Home on a Foreground app with no known Hwnd still returns no commands (no ShowShell).
origin: spec-deferred c6eca4ee9cc4
location: src/MediaStation.Core/Orchestrator/Orchestrator.Home.cs:58
source_spec: `plan-dw-decision-dw-41-home-in-shell-mode.md`
severity: low
reason: Orchestrator.Home.cs Foreground branch returns OrchestratorResult.None when Hwnd is null; pre-existing and outside DW-41's intent (no Foreground app).
status: done 2026-10-28
resolution: resolved by sweep bundle dw-foreground-no-hwnd-shows-shell
resolution-undo: 5077aafbe1224076096361a511cafc9a8b19860af5e6fcaf34679f547534a6e8 2026-10-28 7374617475733a206f70656e
ticket: `_bmad-output/backlog/bug-foreground-without-hwnd-shows-shell.md`

### DW-43: Moonlight po Home i powrocie zawiesza się na „Uruchamianie input stream establishment…”, bez transmisji (log pokazuje poprawne komendy okienne).
origin: odbiór epiki 5 na UM760, 2026-10-27, S6 (user: fail), `tickets/epic-windows-audio/epic-windows-audio-um760-acceptance.md`
location: dev harness Moonlight (`Hosts/DevHarness/`) i przywrócenie okna Moonlight (`Platform/Window`), przyczyna niezbadana
source_spec: `tickets/epic-windows-audio/epic-windows-audio.md`, Done when 2, R2
severity: high
reason: Za pierwszym OK strumień startuje; po Home (okno zminimalizowane) i ponownym OK wraca UI Moonlighta z zamrożonym komunikatem, także po ręcznym restarcie Moonlighta. Użytkownik uznał to za fail i nie zaakceptował epiki. Nie zdiagnozowano w odbiorze (nieznane, czy winny jest kod epiki, czy zachowanie Moonlight-qt po minimalizacji).
owner: bmad-build (bug epiki 5), potem ponowny odbiór S6 i S18–S21
ticket: `tickets/epic-windows-audio/tickets/tickets.toml` entry 8 (bug 5.8), 2026-10-27
status: done 2026-10-30
resolution: already resolved: story 5.8 (25d3487) made the dev harness pick the SDL_app stream window (HarnessLaunch.cs:14-17, HarnessMoonlight.cs:20); epic-windows-audio-um760-acceptance.md records the S6 rerun as passed and the epic accepted and closed (99fdfbd).

### DW-44: Po Alt+Tab ekran główny jest na wierzchu, ale tryb wejścia zostaje „aplikacja”, więc pilot i klawiatura go nie sterują do czasu Home.
origin: odbiór epiki 5 na UM760, 2026-10-27, przerwa przed S18
location: src/MediaStation.Core/Orchestrator (routing wejścia a foreground), AD-8
source_spec: `tickets/epic-windows-audio/epic-windows-audio.md`, Notes (polityka `ForegroundChanged`, 2026-10-26)
severity: medium
reason: Zgodne z AD-8 (zmiana okna poza MediaStation nie zmienia trybu), ale użytkownik chce, żeby pilot działał także po Alt+Tab. To zmiana wymagań, nie błąd wykonania.
owner: bmad-architecture (zmiana AD-8)
ticket: entry 9 w epic-windows-audio (5.9), czeka na decyzję bmad-architecture, 2026-10-27
status: done 2026-10-28
resolution: already resolved: story 5.9 (dd14a69): Orchestrator.Foreground.cs OnForegroundChanged resolves the window owner and re-evaluates input mode after a settle timer, so Alt+Tab no longer leaves routing on app mode.

### DW-45: AudioRouter widzi tylko wyciszenia, które sam zainicjował; ręczne zmiany w mikserze Windows i Alt+Tab rozjeżdżają jego stan.
origin: odbiór epiki 5 na UM760, 2026-10-27, S19 (1. podejście) i przerwa przed S18
location: src/MediaStation.App/Platform/Audio/AudioRouterEngine.cs (ledger własnych wyciszeń)
source_spec: `tickets/epic-windows-audio/epic-windows-audio.md`, R5, R6, Done when 4
severity: medium
reason: Po ręcznych zmianach w mikserze użytkownik miał ciszę mimo odciszonej reguły (Moonlight) i słyszał Edge razem ze streamem (po ręcznym odciszeniu Edge). W czystym stanie dźwięk działał (S19 powtórka, S20, S21, S23, S24). Do rozważenia: uzgadnianie ze stanem sesji audio przy każdym przejściu.
owner: bmad-architecture
ticket: entry 10 w epic-windows-audio (5.10), czeka na decyzję bmad-architecture, 2026-10-27
status: done 2026-10-28
resolution: already resolved: story 5.10 (199144e): AudioRouterEngine/CoreAudioSessionBackend reconcile the audio rule as target state over the Windows mixer instead of an own-mutes-only ledger.

### DW-46: Kropka „działa w tle” przy zakładce Video jest w prawym górnym rogu pigułki; użytkownik woli ją wycentrowaną w pionie.
origin: odbiór epiki 5 na UM760, 2026-10-27, S3
location: web/shell (zakładka, `tab-running-dot`, `DESIGN.md`)
source_spec: `tickets/epic-home-screen/epic-home-screen.md`, R2
severity: low
reason: Kosmetyka ekranu głównego z epiki 4, zauważona przy odbiorze epiki 5; nie blokuje.
ticket: `_bmad-output/backlog/bug-kropka-w-tle-przy-zakladce-nie-jest-wycentrowana-w-pionie.md` (backlog 5), 2026-10-27
status: done 2026-10-28
resolution: resolved by sweep bundle dw-tab-running-dot-centred
resolution-undo: 4f89cb5348427f4db8aaef237159c41ee0557854a4b6ec6a2823c5926733c93b 2026-10-28 7374617475733a206f70656e

### DW-47: Production Moonlight host (epic-moonlight-native) must pick the SDL stream window (`SDL_app`), not the first visible window of the process, or it reproduces bug 5.8.
origin: spec-deferred dccc73e9da61
location: src/MediaStation.App/Hosts/DevHarness/HarnessMoonlight.cs:StreamWindowClass
source_spec: `tickets/epic-windows-audio/tickets/bug-moonlight-po-home-i-powrocie-stoi-na-uruchamianie-input-stre-plan.md`
severity: medium
reason: Moonlight-qt shows a Qt connecting window (`Qt6120QWindowIcon`) for ~4-6 s before the `SDL_app` stream window; the dev harness fix is in `Hosts/DevHarness` only. Blind hunter finding; the future host does not exist yet.
status: done 2026-11-29
resolution: od 10.3 host produkcyjny `MoonlightHost` wybiera okno strumienia klasy `SDL_app` (`MoonlightCli.StreamWindowClass`), a `Hosts/DevHarness` usunął 10.12 (Update Dev 10.12); epika przyjęta przez użytkownika 2026-11-29 (zbiorczy odbiór, Q10); ticket backlogu `story-moonlight-production-picks-sdl-window` porzucony jako zdublowany
ticket: `_bmad-output/backlog/story-moonlight-production-picks-sdl-window.md`
Update 2026-11-25 (auto), Dev 10.12, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): od ticketu 10.3 host produkcyjny (`MoonlightHost`) wybiera okno strumienia klasy `SDL_app` (`MoonlightCli.StreamWindowClass`), a `Hosts/DevHarness` zniknął; w `src` nie zostało nic z harnessu Moonlighta (10.12 usunęło martwy `OR Name = 'Moonlight.exe'` z zapytania WMI adopcji przeglądarek). Do zamknięcia przez Sofię.
Update 2026-11-29 (auto), Sofia, zamknięcie epic-moonlight-native, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte; od 10.3 host produkcyjny `MoonlightHost` wybiera okno strumienia klasy `SDL_app` (`MoonlightCli.StreamWindowClass`), a `Hosts/DevHarness` usunął 10.12 (Update Dev 10.12); epika przyjęta przez użytkownika 2026-11-29 (zbiorczy odbiór, Q10); ticket backlogu `story-moonlight-production-picks-sdl-window` porzucony jako zdublowany.

### DW-48: With only a `game` category tile in apps.json the injected OK did not start the tile (restore pass 0/4, no StartApp); cause not diagnosed.
origin: spec-deferred dd29815a18e8
location: tools/check-home-s10.ps1:New-RestoreAppsJson
source_spec: `tickets/epic-windows-audio/tickets/bug-moonlight-po-home-i-powrocie-stoi-na-uruchamianie-input-stre-plan.md`
reason: Seen on UM760 2026-10-27 with the generated one-tile apps.json (category `game`): `action ok` logged, no start for 40 s; the same tile in `video` starts at once. Could be shell default focus with a lone `game` row; check with a `game`-only config and OK from a fresh start. Unverified.
status: done 2026-10-30
resolution: resolved by sweep bundle dw-dw-game-only-tile-ok-start
resolution-undo: cdfdef54a008eed2734279d35bd0903b4adc5e0af9d3e5f51680bf6b484088d7 2026-10-30 7374617475733a206f70656e
ticket: `_bmad-output/backlog/bug-game-only-tile-ok-start.md`

### DW-49: A window command whose result is lost keeps evaluation blocked until the next transitionId.
origin: spec-deferred 6d67a13a710e
location: src/MediaStation.Core/Orchestrator/Orchestrator.Foreground.cs (IsHardBlocked)
source_spec: `tickets/epic-windows-audio/tickets/story-pilot-steruje-tym-co-jest-na-wierzchu-takze-po-alt-tab-plan.md`
reason: Window-command results are tracked in a pending set cleared only by CommandCompleted/CommandFailed or a transitionId change; executors always answer (AD-4), so unverified. Settled by a test or run where the executor drops a result.
status: done 2026-10-30
resolution: resolved by sweep bundle dw-dw-orchestrator-window-result-loss
resolution-undo: c128f7b06e8fd8f4517a0e514afc6be79459bf9e3cce88ea1b6c241a9e2be297 2026-10-30 7374617475733a206f70656e
ticket: `_bmad-output/backlog/bug-window-command-result-loss-unblocks-evaluation.md`


### DW-50: PowerSignalRouter reports the GUID_CONSOLE_DISPLAY_STATE registration echo as a winning systemResumed at startup, because the echo arrives after the registration window closes.
origin: spec-deferred c0f617c750f2
location: src/MediaStation.App/Platform/System/PowerSignalRouter.cs
source_spec: `plan-dw-power-notifications-harness.md`
severity: medium
reason: Observed by the new harness; Registration_echo_is_delivered_through_the_hook_after_start pins the behavior and Registration_echo_is_not_reported_as_a_wake (Skipped) holds the desired one. Pre-existing router/shim timing, not caused by the harness.
status: done 2026-10-30
resolution: resolved by sweep bundle dw-dw-power-echo-not-wake
resolution-undo: dc1bba20f1b6013099ec0fbcb25d91368a5f97d9d1ca4b7a0e7571e0f132665e 2026-10-30 7374617475733a206f70656e

### DW-51: Przyczyna podwójnego Home z S10 nie jest potwierdzona; okno scalania w InputPolicy jest ochroną, nie dowiedzioną naprawą.
origin: spec-deferred 3886f76d6600
location: src/MediaStation.Core/Input/InputPolicy.cs
source_spec: `tickets/epic-windows-audio/tickets/bug-jedno-nacisniecie-home-daje-pojedyncza-akcje-i-pojedyncze-sh-plan.md`
reason: Dziennik z S10 (UM760, 2026-10-28, 14:05:00 i 14:05:21) pokazuje dwa osobne naciśnięcia, każde z jedną akcją i jednym ShowShell. Jeśli podwójny przebieg ma inne źródło (pad, HID, echo), błąd zostanie; rozstrzyga ponowny odbiór S10 na UM760.
owner: odbiór epic-netflix-dpad na UM760 (jedno Home na `/watch`), decyzja inception 2026-10-30
status: done 2026-11-09
resolution: 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: plan odbioru `tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md`, przebieg 2 (UM760, HEAD `8a33bf6`), S18: jedno Home na `/watch` dało jedną `action home`, jedno `pagePauseDelivered`, jedno `pauseResolved paused`, jedno `ShowShell`; podwójnego przebiegu nie było. Zamknięte przez PO.

### DW-52: BrowserHost attaches CDP to the first `type: page` target in `/json/list`, not specifically the `about:blank` page it launched, so an extra Edge page target listed first (WebUI, restored tab) would
origin: spec-deferred 10fcb18751ca
location: src/MediaStation.App/Hosts/Browser/CdpTargets.cs (PageWebSocketUrl)
source_spec: `tickets/epic-browserhost/tickets/story-tracer-browserhost-edge-kiosk-cdp-i-hello-plan.md`
reason: maybe-false. Three smoke runs on UM760 (Edge 156, fresh kiosk profile) picked the right target. Settle by dumping `/json/list` right after a kiosk start across several runs (also with a profile that had other tabs) and checking whether any other `page` target precedes the launched one; if so, prefer the target whose url is `about:blank`.
status: done 2026-10-30
resolution: false: sonda 6.8 (UM760, Edge 156.0.4314.50, argumenty startu produktu; profile świeże oraz z 3 kartami po kill i po zamknięciu): każdy start kiosk ma dokładnie jeden target `page`, `about:blank`, od razu i po 2–4 s. Bez zmiany kodu. Wynik sond w planie 6.8, Implementation Notes. Zamknięte przez PO.

### DW-53: Stop kills the browser tree without waiting for the root to exit, so a restart (StopApp → CommandCompleted → StartApp) can launch a new Edge on the same profile and CDP port while the old one still
origin: spec-deferred 14ed2dbb8caf
location: src/MediaStation.App/Hosts/Browser/BrowserHost.cs (StopSessionAsync)
source_spec: `tickets/epic-browserhost/tickets/story-tracer-browserhost-edge-kiosk-cdp-i-hello-plan.md`
reason: maybe-false. `StopSessionAsync` waits up to 3 s for a graceful close, then `Process.Kill(entireProcessTree)` without awaiting exit, and `StopCoreAsync` posts `ProcessExited` + `CommandCompleted` at once. Settle with a restart run on UM760 where the graceful close does not finish (J4, story 6.7): look for `launcherExited` (handoff) or a CDP connect to the old instance; if seen, await the root's exit (bounded) after `KillTree`.
status: done 2026-10-30
resolution: story 6.4 (`6319f01`): `StopSessionAsync` czeka do 5 s na wyjście roota po `KillTree`; testy `Stop_waits_for_the_root_to_exit_after_killing_the_tree`, `Restart_checks_profile_and_port_only_after_the_old_root_has_exited` przechodzą (UM760, 2026-10-30); restart smoke P2/P5 w 6.8: stary root zniknął, bez `launcherExited`. Zamknięte przez PO.

### DW-54: AD-7 says a page envelope with another major `v` is logged and marks the tile with an error state; BrowserHost only logs `pageMessageRejected`.
origin: spec-deferred 22a4615c8f9f
location: src/MediaStation.App/Hosts/Browser/BrowserHost.cs (OnBindingCalled)
source_spec: `tickets/epic-browserhost/tickets/story-tracer-browserhost-edge-kiosk-cdp-i-hello-plan.md`
severity: low
reason: `OnBindingCalled` logs and returns; no Event reaches the Orchestrator. Envelope versioning belongs to story 6.6 (envelope v1 with `id`, version tests), which should add the tile error path.
status: done 2026-10-30
resolution: story 6.6 (`040fcaf`): inna główna wersja koperty daje `PageVersionRejected` → `Failed`; testy `Other_major_version_twice_logs_twice_and_posts_page_version_rejected_once`, `Other_major_version_after_stop_posts_nothing`, `Ignored_page_version_rejected_logs_handled_with_a_null_state` przechodzą (UM760, 2026-10-30); restart smoke 6.8 `foreground>failed:PageVersionRejected`. Zamknięte przez PO.

### DW-55: A successful reconnect is never shown to give the page a working bridge: the document already loaded keeps its old PageRuntime, and no real-browser run proves it can call the binding re-added by the
origin: spec-deferred 21f1d00f83ed
location: src/MediaStation.App/Hosts/Browser/BrowserHost.cs (TryReconnectOnceAsync, InstallAsync)
source_spec: `tickets/epic-browserhost/tickets/story-binding-po-nawigacji-i-reconnect-cdp-plan.md`
reason: maybe-false. Unit tests cover the recovery path only on FakeTransport (the quick-recovery test pushes a `hello` the real page would not send), and the live smoke reaches only the give-up path because dropping the socket of a live target needs elevation. Settle with an elevated run on UM760 that resets the host's CDP TCP connection (SetTcpEntry DELETE_TCB) while Netflix is open: expect `cdpReconnected`, then trigger a page message from the existing document (or a main-frame navigation) and look for `pageHello` / a `Runtime.bindingCalled` on the new session.
owner: odbiór całej epiki epic-browserhost na UM760 (`fp-acceptance`), decyzja PO 2026-10-30
note: 2026-10-30 PO nie zamyka wpisu mimo werdyktu „resolved” w sweepie 6.8. Dowód 6.8 (adopt smoke: `renewSession` → `cdpReconnected` → F5 → `pageHello`) wymienia kanał dobrowolnie, a warunek wpisu to podniesiony reset gniazda żywego targetu (`SetTcpEntry DELETE_TCB`) przy otwartym Netflixie. Takiego przebiegu nie ma ani w planach, ani w `tools/` (retro epiki, F6). Zamknąć po tym sprawdzeniu w odbiorze.
status: done 2026-10-30
resolution: odbiór epiki na UM760 (`epic-browserhost-um760-acceptance.md`, S7 rerun 2, S8, S10; narzędzie `tools/check-browserhost-cdp-reset.ps1`): podniesiony `SetTcpEntry DELETE_TCB` przy grającym Netflixie daje `cdpClosed` i `cdpReconnected {trigger: cdpClosed}`, ten sam `timeOrigin` wyklucza przeładowanie, `pageHello` `dw55-probe` przychodzi z załadowanego dokumentu na nowej sesji, a po F5 `pageHello` od prawdziwego PageRuntime. Bez `cdpLost` i `appLaunch`. Zamknięte przez PO.

### DW-56: A main-frame navigation during a CDP outage leaves the new document without PageRuntime: the init script died with the old session, and reconnect neither reloads nor evaluates, so the bridge stays
origin: spec-deferred e8d39e94e10a
location: src/MediaStation.App/Hosts/Browser/BrowserHost.Reconnect.cs (ReconnectAsync, TryReconnectOnceAsync)
source_spec: `tickets/epic-browserhost/tickets/story-binding-po-nawigacji-i-reconnect-cdp-plan.md`
severity: medium
reason: Real, not caused by this change: before 6.3 a drop lost binding and script for good. Recovery would need `Page.reload` or `Runtime.evaluate`, both excluded by AD-1 and this story's Never list, or a `hello` watchdog after `cdpReconnected` that turns a silent page into `CdpLost`/Failed. Netflix is a single-page app, so main-frame navigations are rare and the window can be long. Settle as a product decision: either a post-reconnect hello watchdog (needs a page message on the new session, see the item above) or an AD-1 amendment allowing one reload after reconnect.
decision: 2026-10-30 Cichy reload po dowodzie: po reconnekcie host porównuje `loaderId` głównej ramki; inny dokument dostaje jeden `Page.reload`, a brak `hello` lub błąd daje `CdpLost` (AD-1, AD-10; `1baa513`). Użytkownik wybrał, kod do zbudowania.
owner: epic-netflix-dpad, wpis 3 (dawna story backlogu 22), warunek wejścia, decyzja użytkownika 2026-10-30
ticket: `_bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/tickets/story-strona-po-podmianie-dokumentu-w-przerwie-cdp-odzyskuje-most.md`
status: done 2026-10-31
resolution: story 7.3: `BrowserHost.Document.cs` i odniesienie `loaderId` w `BrowserHost.Session.cs`; po reconnekcie host czyta `Page.getFrameTree`, inny dokument dostaje jeden `Page.reload`, a brak `hello` w `cdpReconnectTimeout` daje `CdpLost`. Testy `Document_*` w `BrowserHostTests.DocumentReload.cs` przechodzą (UM760, 2026-10-31); dowody żywe i pomiar Netflixa są w planie story.

### DW-57: A browser root that holds the app profile but has no browser window (for example Edge kept alive in background mode) is not adopted, so a later start fails with ProfileInUse, and Close or Restart
origin: spec-deferred ed39a55fa93c
location: src/MediaStation.App/Hosts/Browser/BrowserHost.cs (ProbeCoreAsync)
source_spec: `tickets/epic-browserhost/tickets/story-probeexisting-i-renewsession-po-restarcie-oraz-wybudzeniu-plan.md`
reason: maybe-false. The probe logs `probeExisting {noWindow}` and registers nothing (BrowserHost.ProbeCoreAsync), and the 6.4 preflight then refuses every start while the lockfile is held. This existed before 6.5 (the 6.4 start path had no adoption at all). Whether a kiosk Edge on its own user-data-dir ever stays running without a window is not proven. To settle it on UM760: close the kiosk window by hand (Alt+F4) and check for a surviving msedge.exe root with --user-data-dir=<profile> and no --type=. If one survives, adopt it without a window (register the session, no AppWindowAttached) so Stop can kill the tree.
status: done 2026-10-30
resolution: false: sonda 6.8 (UM760, Edge 156.0.4314.50): `CloseMainWindow` (WM_CLOSE, jak Alt+F4) na kiosku, 3 przebiegi; po 6 s nie ma roota ani procesu z tym profilem, więc root bez okna nie występuje. Bez zmiany kodu. Wynik sondy w planie 6.8, Implementation Notes. Zamknięte przez PO.

### DW-58: DevHarnessHostPort still posts ProcessExited on every Stop even after its exit watcher already reported the exit, so a dev-harness restart can still hit the DW-3 outcome (a second ProcessExited
origin: spec-deferred c29dc10e02e7
location: src/MediaStation.App/Hosts/DevHarness/DevHarnessHostPort.cs
source_spec: `tickets/epic-browserhost/tickets/story-refactor-sweep-plan.md`
severity: low
reason: Pre-existing, not caused by this change. StopApp handling in DevHarnessHostPort.cs (~L141) posts ProcessExited unconditionally, and its watcher (~L432) posts its own. The dev harness is opt-in (MEDIASTATION_DEV_HARNESS=1), and the accepted epic-5 checks use it, so 6.8 left it unchanged. Fix by mirroring the BrowserHost rule: one exit report per process, with Stop posting only CommandCompleted after a watcher report.
note: 2026-10-30 Odbiór epic-browserhost przeszedł bez harnessu (`devHarnessEnabled:0`), więc gałąź `web` harnessu nie jest już potrzebna do odbioru Netflixa; `moonlight` nadal z niej korzysta do czasu epic-moonlight-native. Przed naprawą tego wpisu rozważyć wycofanie gałęzi `web` zamiast jej poprawiania.
owner: epic-netflix-dpad, wpis 5 (wycofanie gałęzi `web` i jedno wyjście na proces), decyzja inception 2026-10-30
status: done 2026-10-31
resolution: story 7.5: gałąź `web` harnessu wycofana (`HostSelection`: `web` zawsze BrowserHost, harness tylko `moonlight`), a `DevHarnessHostPort` ma regułę jednego wyjścia z BrowserHosta: Stop po raporcie watchera loguje `exitAlreadyReported` i wysyła samo `CommandCompleted`. Testy `DevHarnessHostPortTests` i `HostSelectionTests` przechodzą (UM760, 2026-10-31); dowody żywe są w planie story.

### DW-59: Verify full display frequency/bits and visual black/static absence on a host where EnumDisplaySettings is available during whole-epic UM760 acceptance.
origin: migrated from legacy ledger ("n/a"), 2026-10-30; source plan `_bmad-output/initiative-mediastation-mvp/tickets/epic-windows-audio/tickets/bug-uruchomienie-netflixa-przez-kafelek-wywoluje-cykliczne-zaniki-obrazu-plan.md`
location: n/a
reason: Automated smoke on UM760 reports reliable monitor width/height but EnumDisplaySettings frequency/bits are unavailable; visual stability (no black/static flicker when launching Netflix from the tile) remains a manual whole-epic check.
owner: odbiór epic-netflix-dpad na UM760, decyzja inception 2026-10-30; ten sam objaw co bug 23, od 2026-11-07 wpis 7.33 epic-netflix-dpad
note: 2026-11-07 (auto), Sofia: 7.33 done (`0ed2f5a`), wynik `Source conflict:` w Notes ticketu 7.33: na monitorze DELL przez hub USB-C (HDMI z konwertera DP Alt Mode) zanik zaczyna się przy włączeniu HDCP przez PlayReady w Edge; ekran wprost na HDMI UM760 bez objawu. Wpis zostaje otwarty: S38 dotyczy TV, a połączenie TV (wprost czy przez hub) nie jest zapisane ani sprawdzone. Kolejny odbiór sprawdza go z obejściem (ekran wprost na HDMI UM760, połączenie zapisane w P0.5); objaw przy połączeniu wprost otwiera 7.33 na nowo.
status: done 2026-11-09
resolution: 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: plan odbioru `tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md`, przebieg 2 (UM760, HEAD `8a33bf6`), S44 i S38: pierwszy start Netflixa po zimnym restarcie i start po nocy bez czarnej klatki, szumu i migania; monitor Dell P2415Q wprost na HDMI, 3840x2160@60, 32 bpp (P0.5). Część o TV przechodzi do DW-40. Zamknięte przez PO.

### DW-60: The startup ReportCurrent from the window-manager thread can be dropped, because the port starts before the loop is assigned to postsTo.
origin: spec-deferred 5925350a8197
location: src/MediaStation.App/CompositionRoot.cs:269
source_spec: `plan-dw-dw-orchestrator-window-result-loss.md`
severity: medium
reason: CompositionRoot.cs:267 posts through `postsTo?.Post`, :269 starts the thread, :288 assigns `postsTo`, so a report before that line is discarded. Five smoke runs had no startup foregroundChanged, which contradicts the AD-15 startup report. Read from the code; no test confirms the ordering. Pre-existing, not caused by DW-49. Without that report the first evaluation waits for the next real foreground change.
owner: epic-netflix-dpad, wpis 16, decyzja inception 2026-10-30
status: done 2026-11-01
resolution: story 7.16: przyczyna potwierdzona sondą na niezmienionym kodzie (start bez wpisu `foregroundChanged`). Pętla powstaje przed adapterami, `OrchestratorStarted` wchodzi do kolejki w jej konstruktorze, a adaptery dostają `loop.Post`; `postsTo?.Post` zostaje tylko w `ShellBridge`. Testy `Foreground_report_posted_before_start_is_handled_after_the_first_snapshot` i `CompositionRootStartupOrderTests` przechodzą, a mutant z `OrchestratorStarted` w `Start` wywraca pierwszy z nich. `tools/check-foreground-report.ps1`: każdy start z obcym oknem na wierzchu ma wpis zgodny z `GetForegroundWindow` (UM760, 2026-11-01; dowody w planie story).

### DW-61: Raising the shell with SetForegroundWindow changes the foreground without a foregroundChanged for the shell.
origin: spec-deferred 706c62fba7f2
location: src/MediaStation.App/Platform/Window/WinEventForegroundHook.cs
source_spec: `plan-dw-dw-orchestrator-window-result-loss.md`
reason: Seen in three smoke runs. In the final one (pid 22872) GetForegroundWindow returned the shell after the raise, and foregroundGate at 15:17:18 reported the shell as managed, yet the log has no foregroundChanged for it: the only entries are the helper form at 15:17:15 and a foreign window at 15:17:25 after the form closed. Cause not investigated; the hook code was not changed. Settled by a repeatable run comparing GetForegroundWindow with the hook's entries for each raise, including a real Alt+Tab, since only SetForegroundWindow from a script was seen. Recovery in DW-49 depends on observations, so a missed event delays it.
owner: epic-netflix-dpad, wpis 16, decyzja inception 2026-10-30
status: done 2026-11-01
resolution: story 7.16: kod haka niczego nie gubił. Pierwsze podniesienie okna pokazanego w tle nie daje `EVENT_SYSTEM_FOREGROUND` także niezależnemu hookowi (świadek 0), a po Alt+Tab ostatnim zdarzeniem jest przełącznik zadań, choć foreground wskazuje już cel. Mechanizm ciszy jest wnioskowany ze wzorca, wnętrze win32k nie jest potwierdzone. `ForegroundReporter` raportuje `GetForegroundWindow` w chwili callbacku, a sonda 500 ms na wątku WindowManagera zgłasza różnicę. Testy `ForegroundReporterTests` przechodzą, mutanty hwnd zdarzenia i wyłączonej sondy wywracają je oraz żywą kontrolę. `tools/check-foreground-report.ps1`: 5 podniesień, w tym pierwsze ciche shella i nowego okna (świadek 0, wpis jest, shell ma `owner: shell`), oraz 4 Alt+Tab przez `keybd_event`, z wpisem celu mimo późnego zdarzenia przełącznika (UM760, 2026-11-01). `tools/check-browserhost-action.ps1` dowodzi `foregroundSwitch {owner: shell}` po Alt+Tab z kafelka. Ślad cichej zmiany w logu: `foregroundProbeDetected`. Ścieżki dowodów w planie story. Fizyczny Alt+Tab należy do odbioru epiki na UM760.

### DW-62: Display-state signals seen 2.7 to 9.8 s after the app started were reported as winning systemResumed, and their cause is unknown, so they may be false wakes that this fix does not stop.
origin: spec-deferred 3341b9a704f6
location: src/MediaStation.App/Platform/System/PowerSignalRouter.cs
source_spec: `plan-dw-dw-power-echo-not-wake.md`
reason: Across 511 logged starts on UM760, 4 had such a signal: 2026-10-26 13:29:28 (+9.76 s), 19:36:21 (+2.70 s), 20:18:36 (+7.26 s) and 2026-10-27 09:45:06 (+3.30 s). Each produced a systemResumed and a new snapshot. The log does not record the display state or any preceding off, so a real display-on cannot be told apart from a repeated on. When the echo lands inside the registration window, as in the 3 measured starts, such a signal still reports. Settled by logging Data[0] for each display-state notification over a few starts, including starts where the screen flickers, and checking whether an off precedes each on.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open
Update 2026-11-29 (auto), Sofia, sprzątanie po MVP, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): właściciel `backlog po MVP` (był: brak). Nie blokuje codziennego użycia: fałszywe `systemResumed` przychodzi 2,7–9,8 s po starcie, gdy ekran główny i tak jest na wierzchu, a skutek to tylko nowy snapshot. Pomiar `Data[0]` potrzebuje żywych startów, a kontrole na żywo są wyłączone od 2026-11-29.

### DW-63: With no tiles at all, the start screen still has no visible focus, and a new test pins that state.
origin: spec-deferred 1d1eac62976f
location: web/shell/src/focus.ts:81
source_spec: `plan-dw-dw-game-only-tile-ok-start.md`
severity: low
reason: `{ "apps": [] }` passes config validation. `applyFocusRequest` then leaves zone `tiles` with `focusedAppId: null`, while EXPERIENCE.md and DESIGN.md say focus stays on the tab of an empty state. It predates this change and OK has nothing to start, so only the visible focus is missing; Up still reaches the tabs. The fix would be to set zone `tabs` when there is no tile.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open
Update 2026-11-29 (auto), Sofia, sprzątanie po MVP, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): właściciel `backlog po MVP` (był: brak). Nie blokuje codziennego użycia: dotyczy tylko `apps.json` bez żadnego kafelka, a konfiguracja UM760 ma kafelki.

### DW-64: The AGENTS.md foreground.lock rule is one-way, has no wait limit, and ignores pid reuse.
origin: spec-deferred 8ee3df10f156
location: AGENTS.md:16
source_spec: `tickets/epic-netflix-dpad/tickets/spike-start-wielogodzinnego-pomiaru-pauzy-netflixa-plan.md`
severity: low
reason: Only the runner writes the lock and it is free during a hold. Get-ForegroundLockState also treats a pid started after startedAt as dead, while the rule names only a dead pid, so a simple reader could wait on a stale lock. The epic's rule that limit during the measurement means not applicable is not in the line.
status: done 2026-11-09
resolution: 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: AGENTS.md („Acceptance and verification”, punkt o pomiarze pauzy) opisuje dziś zwolnienie po pid reuse, limit `-LockWaitMinutes` i `limit` w czasie pomiaru jako nie dotyczy; zamknięte przez PO.

### DW-65: The AGENTS.md line says the measurement occupies a screen for as long as the task exists.
origin: spec-deferred d906ef865962
location: AGENTS.md:16
source_spec: `tickets/epic-netflix-dpad/tickets/spike-start-wielogodzinnego-pomiaru-pauzy-netflixa-plan.md`
severity: low
reason: Invoke-Install registers a one-shot task and nothing unregisters it before entry 24, so the sentence stays true on paper after the end row. The lock is gone by then, so no check blocks; only the sentence misleads.
status: done 2026-11-05
resolution: story 7.24 unregistered `MediaStation-PauseMeasure` after reading `results-full.jsonl` (ran on UM760, `Get-ScheduledTask 'MediaStation-PauseMeasure*'` returns nothing), so the line's condition "while the scheduled task exists" no longer holds. The line itself stays for DW-64.

### DW-66: Żaden komentarz pod Hosts/Browser nie podaje kolejności blokad host → sesja, a dwa pola `_gate` leżą teraz w osobnych plikach.
origin: spec-deferred 5436c1ffbea8
location: src/MediaStation.App/Hosts/Browser/BrowserHost.Stop.cs (StopCoreAsync, WatchExit)
source_spec: `tickets/epic-netflix-dpad/tickets/story-browserhost-i-jego-testy-w-plikach-tematycznych-plan.md`
severity: low
reason: `BrowserHost.Session.cs` mówi o `_gate` sesji, a `BrowserHost.Stop.cs` w „Flaga pod `_gate`” o `_gate` hosta. Oba pola i ta sama nazwa były przed podziałem, ale podział rozdziela je na pliki. Story zabrania zmiany tej kolejności, a plan zmian treści komentarzy, więc dopisanie reguły to osobna praca, najlepiej przed rozszerzeniem tego kodu w epic-netflix-dpad.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: sweep epiki 12 podejmuje komentarz.
owner: epic-netflix-stabilization, wpis 10 (Refactor sweep)
status: done 2026-11-10
resolution: 2026-11-10 (auto), budowa 12.10 (ran on UM760): już naprawione w `8d28305` (story 7.25): komentarze obu pól `_gate` (`src/MediaStation.App/Hosts/Browser/BrowserHost.cs`, `BrowserHost.Session.cs`) podają kolejność blokad host → sesja, a jedyne zagnieżdżenie to `WatchExit` → `TryMarkExited`. Bez zmiany kodu w 12.10.

### DW-67: Cichy reload na `/watch` w `Background` wznawia odcinek w ukrytym oknie, cofa go o ok. 30 s, a żaden krok nie zatrzymuje go po reloadzie.
origin: spec-deferred 4b6cb1db4fe4
location: src/MediaStation.App/Hosts/Browser/BrowserHost.Document.cs (ReloadReplacedDocumentAsync)
source_spec: `tickets/epic-netflix-dpad/tickets/story-strona-po-podmianie-dokumentu-w-przerwie-cdp-odzyskuje-most-plan.md`
severity: medium
reason: Sonda z kryterium 6 (UM760, Edge 156.0.4314.50, okno zminimalizowane, pauza `video.pause()`, jeden tytuł, dwa ważne przebiegi): `paused: false` po 5 s, pozycja rośnie do 60 s przy `visibilityState: hidden`, a po reloadzie jest o 30,3 s wcześniej niż przed nim. R7 i AD-5 każą zastać odcinek na pauzie. Krok `pause` z wpisu 17 działa przy opuszczaniu aplikacji, więc po wybudzeniu z podmienionym dokumentem odcinek gra do powrotu, a kafelek pokazuje „W tle · wstrzymane”. Notes story mówią, że wynik nie zmienia zachowania w tej story; decyzja należy do wpisu 17 albo odbioru epiki.
status: done 2026-11-01
resolution: story 7.17: `PageSessionReady` po `hello` dokumentu z reloadu daje `Background` komendę `pause`, a PageRuntime trzyma pauzę przez 30 s od pierwszego wideo, bo `hello` wyprzedza `<video>`. `tools/check-netflix-pause.ps1`, krok 7 (UM760, Edge 156, 2026-11-01, `netflix-pause-evidence-20261101-071615`): reload na `/watch` w `Background` po syntetycznym wybudzeniu daje `cdpDocumentReplaced`, `pageReloaded`, `pageHello`, `pageSessionReady`, `pauseResolved {outcome: staleAnswer}`, przez ostatnie 5 s `paused: true` i stojące `t`, a po powrocie z kafelka 5 s pauzy i wznowienie przez OK. Wideo ruszało na chwilę przed zatrzymaniem (2 próbki co 0,5 s). Prawdziwe uśpienie należy do odbioru epiki na UM760. Testy: `Document_replaced_reports_a_ready_session_only_after_the_hello_of_the_new_document`, `pause.test.ts`.

### DW-68: `Stale_session_traffic_after_replacement_is_ignored` czasem pada pod obciążeniem, przez wyścig zegara testu z rejestracją `Task.Delay`.
origin: spec-deferred b79e503272c2
location: tests/MediaStation.Core.Tests/BrowserHostTests.Session.cs:104
source_spec: `tickets/epic-netflix-dpad/tickets/story-strona-po-podmianie-dokumentu-w-przerwie-cdp-odzyskuje-most-plan.md`
severity: low
reason: Sprzed tej story: na `baseline_revision` 4 porażki na 736 uruchomień, na kodzie story 1 na 960, przy 16 procesach naraz (UM760). Pada w `StepToAttempt` zaraz po `Eventually(() => stale.Disposed)`: pętla mogła już policzyć przerwę, ale nie zarejestrowała `Task.Delay`, a zegar testu w tym czasie idzie naprzód, więc timer wypada później. Ten sam układ ma `Setup_failure_on_reconnect_disposes_the_transport_and_keeps_trying`. Jeden przebieg `dotnet test` na tej story dał 1 porażkę, której nazwy nie zapisano; kolejne 5 przebiegów przeszło, więc jej związek z tym testem jest prawdopodobny, ale niepotwierdzony.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: sweep epiki 12 razem z DW-155 (ta sama klasa wyścigu zegara).
owner: epic-netflix-stabilization, wpis 10 (Refactor sweep)
status: done 2026-11-10
resolution: 2026-11-10 (auto), budowa 12.10 (ran on UM760): już naprawione w `e44b7dc` (story 7.3): `StepToAttempt` (`tests/MediaStation.Core.Tests/BrowserHostTests.cs`) czeka na `HasTimerDueAt(target)`, zanim przesunie zegar; stress w 7.25 0/960. Bez zmiany kodu w 12.10; na kodzie 12.10 20 kolejnych przebiegów `dotnet test --filter-method` obu testów (5 przypadków na przebieg) bez porażki.

### DW-69: Krok `pause` z wpisu 17 na wybudzeniu idzie „po odnowieniu sesji”, a przy podmienionym dokumencie odnowienie kończy się przed reloadem, o którym host nie wysyła żadnego faktu.
origin: spec-deferred f3423559916c
location: tickets/epic-netflix-dpad/tickets/tickets.toml (wpis 17); src/MediaStation.App/Hosts/Browser/BrowserHost.Reconnect.cs (ReconnectAsync)
source_spec: `tickets/epic-netflix-dpad/tickets/story-strona-po-podmianie-dokumentu-w-przerwie-cdp-odzyskuje-most-plan.md`
severity: medium
reason: `tickets.toml`, wpis 17: przy wybudzeniu `pause` idzie po odnowieniu sesji. `ReconnectAsync` loguje `cdpReconnected`, a dopiero potem `cdpDocumentReplaced` i `Page.reload`; story zabrania nowego Event, więc Orchestrator nie wie o reloadzie ani o `hello`. Taki `pause` może trafić w dokument bez PageRuntime albo w dokument, który zaraz zniknie, a wtedy zmierzone wznowienie po reloadzie zostaje. Wpis 17 jeszcze nie istnieje w kodzie, więc to prognoza. Jego `references` i `verify` nie mówią o tej kolejności, a DW-67 opisuje krok `pause` tylko jako działający przy opuszczaniu aplikacji. Wpis 17 musi rozstrzygnąć tę kolejność.
status: done 2026-11-01
resolution: story 7.17: rozstrzygnięte Eventem `PageSessionReady`, dopuszczonym przez plan wpisu 17. Przy podmienionym dokumencie host wysyła go dopiero po `hello` nowego dokumentu na bieżącym kanale, a bez `hello` nie ma Eventu i jest `CdpLost` jak dotąd. Mutant `PageSessionReady` przed `hello` wywraca 5 testów `Document_*`. Żywy przebieg: `tools/check-netflix-pause.ps1`, krok 7 (UM760, Edge 156, 2026-11-01, `netflix-pause-evidence-20261101-071615`), kolejność `pageHello`, `pageSessionReady`, `pauseResolved` w logu. Przebieg używa syntetycznego wybudzenia; prawdziwe uśpienie należy do odbioru epiki na UM760.

### DW-70: Odbiór epic-netflix-dpad ma sprawdzić na żywo to, co w story 7.3 pokrywają tylko testy jednostkowe albo czego pomiar nie objął.
origin: spec-deferred 2b30a4669dae
location: tickets/epic-netflix-dpad/epic-netflix-dpad.md (Notes, odbiór)
source_spec: `tickets/epic-netflix-dpad/tickets/story-strona-po-podmianie-dokumentu-w-przerwie-cdp-odzyskuje-most-plan.md`
severity: low
reason: Do planu odbioru: reguła audio przy reloadzie w `Background` (sonda miała `--mute-audio`), reload w `Foreground`, reset TCP z podmianą dokumentu, `reloadFailed` na prawdziwej odpowiedzi CDP oraz brak reloadu przy adopcji (faza `adopt` w e2e nie sprawdza `pageReloaded`). Dotąd stały tylko w planie story, a `fp-acceptance` buduje scenariusze z pliku epiki, retrospektywy i otwartych wpisów rejestru, które odsyłają do odbioru.
status: done 2026-11-09
resolution: 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: plan odbioru `tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md`, przebieg 2 (UM760, HEAD `8a33bf6`): S4 (`check-browserhost-reload`, `-reconnect`, `-restart`, `-e2e` kod 0), S29 powtórzenie i S32 (adopcja z jednym `pageReloaded trigger=adoption`). Odrzucone bez dowodu: reset TCP z podmianą dokumentu (kontrola wymaga podniesienia uprawnień) i reguła audio przy reloadzie w `Background` ze słuchu; odbiór ich nie objął, użytkownik przyjął epikę, a bez objawu nie ma pracy. Zamknięte przez PO.

### DW-71: Dokumentacja `CdpLost` mówi o nieudanym reconnecie, a fakt idzie też po udanym reconnecie bez `hello`.
origin: spec-deferred 7abc5106fc3d
location: src/MediaStation.Core/Contracts/Messages.cs:81-84
source_spec: `tickets/epic-netflix-dpad/tickets/story-strona-po-podmianie-dokumentu-w-przerwie-cdp-odzyskuje-most-plan.md`
severity: low
reason: `Messages.cs:81-84` mówi, że połączenie nie wróciło i że fakt idzie po nieudanym reconnecie. `ReloadReplacedDocumentAsync` zgłasza `CdpLost` po udanym reconnecie, gdy po reloadzie nie ma `hello`. Intent story zabrania zmian w `src/MediaStation.Core`, więc komentarz czeka na najbliższą zmianę tego pliku.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: sweep epiki 12.
owner: epic-netflix-stabilization, wpis 10 (Refactor sweep)
status: done 2026-11-10
resolution: 2026-11-10 (auto), budowa 12.10 (ran on UM760): dokumentacja `CdpLost` w `src/MediaStation.Core/Contracts/Messages.cs`: przypadek 2 mówi teraz, że po reloadzie albo nawigacji na `startUrl` (po udanym reconnecie albo po adopcji) strona nie wysłała `hello` w `cdpReconnectTimeout` liczonym od wysłania tej komendy (nadawcy: `BrowserHost.Reconnect.cs`, `BrowserHost.Document.cs` `SendAndAwaitHelloAsync`, `BrowserHost.Probe.cs`). Tylko komentarz; `dotnet test` zielone (2908).

### DW-72: Pytania stroną przy adopcji i jednego `Page.reload` na `null` (AD-10 „Adopcja”) nie buduje żaden wpis epiki.
origin: spec-deferred 9266edcab7e4
location: architecture-mediastation.md AD-10 (Adopcja); wskazanie: wpis 17 albo nowy wpis przed nim, bo wpis 6 dostarcza tylko `action`, a sweep (wpis 25) nie zmienia zachowania
source_spec: `tickets/epic-netflix-dpad/tickets/spike-transport-host-strona-bez-runtime-enable-plan.md`
severity: medium
reason: Sonda rozstrzygnęła regułę 6 na Netfliksie (`handled`, `null`, nawigacja bez `null`), więc wiersz Deferred o dokumencie przy adopcji zniknął, a AD-10 i AD-1 opisują zachowanie, którego kod jeszcze nie ma. Do tego czasu zostaje dzisiejsze ryzyko: okno to czas restartu, ratunek to AppMenu. Dowód o nawigacji jest wąski: po 3 próby na nawigację, bez zapisu, który dokument odpowiedział, tylko `/browse` i okno widoczne, a kosztowny przypadek to `/watch` w `Background`, gdzie reload wznawia odcinek. Budowa tego pytania ma to sprawdzić.
status: done 2026-11-06
ticket: `_bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/tickets/tickets.toml`, wpis 32 (decyzja użytkownika 2026-11-05: AD-10 „Adopcja” zostaje i jest do zbudowania; open do zbudowania)
resolution: story 7.32 (wpis 32): po adopcji BrowserHost pyta stronę kopertą `probe` (`PageProtocol.ProbeType`) przez `DeliverAsync` tylko na kanale adopcji, a `noRuntime` daje jeden `Page.reload` przez `ReloadReplacedDocumentAsync(..., "adoption")`; wpis `adoptionProbed {appId, result, action}`. Testy: `BrowserHostTests.AdoptionProbe.cs` (wszystkie wiersze I/O Matrix, kształt koperty, spóźniony `null` po nawigacji z `loaderId` i bez niego oraz po `hello`, `null` po iframe i po `hello` v2 nadal przeładowuje, odpowiedź po Renew i po Stopie bez skutku, `pause` po `hello` na prawdziwym Orchestratorze), `dotnet test MediaStation.slnx -c Release` zielone. Żywa kontrola `tools/check-browserhost-adopt.ps1` PASS (ran on UM760, Edge 156, 2026-11-06, `browserhost-adopt-evidence-20261106-040038`): zdrowy dokument `{unhandled, ready}` bez reloadu; dokument przeładowany narzędziem w przerwie MediaStation (`documentHasRuntime: false`) `{noRuntime, reload}`, jeden `pageReloaded {trigger: adoption}`, `pageHello`, `pageSessionReady`, `pauseResolved {cmdId: 20, outcome: staleAnswer}` po terminie `sessionPending`, bez `cdpLost`, potem `pageActionDelivered {key: right}`. Niezmierzone zostaje to, co wpis nazywał wąskim dowodem: `/watch` w `Background` i spóźniony `null` na Netfliksie (kontrola używa profilu `browserhost-check` bez konta) należą do odbioru epiki.

### DW-73: Odbiór epic-netflix-dpad ma sprawdzić na żywo to, czego spike transportu nie zmierzył, a co memlog odsyła do odbioru.
origin: spec-deferred 0ba2f8b61753
location: tickets/epic-netflix-dpad/epic-netflix-dpad.md (Notes, odbiór); architecture-mediastation/.memlog.md, wpisy `(question)` z 2026-10-31
source_spec: `tickets/epic-netflix-dpad/tickets/spike-transport-host-strona-bez-runtime-enable-plan.md`
severity: low
reason: `fp-acceptance` buduje scenariusze z pliku epiki, retrospektywy i otwartych wpisów rejestru, które odsyłają do odbioru (DW-70), a te pytania są tylko w `.memlog.md`, więc do odbioru by nie trafiły. Do planu odbioru: pierwszy komunikat na nietkniętą stronę po długim ukryciu (sonda najpierw czytała stan strony), godziny w `Background` z usypianiem kart i zamrażaniem strony (pomiar kończy się na 6 min 15 s) oraz intensywne dławienie timerów, które nie wystąpiło.
status: done 2026-11-09
resolution: 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: plan odbioru `tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md`, przebieg 2 (UM760, HEAD `8a33bf6`), S26–S28: Home, uśpienie i wybudzenie z `pauseResolved paused`, `renewSession`, bez `appLaunch`; pomiar wpisu 24 (240 i 252 min w zminimalizowanym oknie). Dławienie timerów nie wystąpiło. Zamknięte przez PO.

### DW-74: `pause` w czasie ładowania `/watch` dostaje `paused:true`, a nic nie pauzuje wideo, które pojawi się później.
origin: spec-deferred a5df4f3cdcf9
location: architecture-mediastation.md AD-7 (wiersz `pause`), AD-14; wpis 17
source_spec: `tickets/epic-netflix-dpad/tickets/spike-transport-host-strona-bez-runtime-enable-plan.md`
reason: AD-7: bez `<video>` strona odpowiada `paused:true, position:null`, a AD-14 wtedy zamyka potwierdzenie, więc Home tuż po OK na karcie kończy sekwencję przed powstaniem odtwarzacza. Reload w ukrytym oknie wznowił odcinek (AD-10, „Wyjątek od AD-5”), a `video.play()` działa w `hidden`, ale start zwykłej nawigacji na `/watch` w `hidden` nie jest zmierzony. Jeśli wideo wystartuje, odcinek gra wyciszony w `Background` i zajmuje ekran planu, wbrew R7. Rozstrzyga sprawdzenie: Home w trakcie ładowania `/watch`, potem odczyt `video.paused` po pojawieniu się odtwarzacza. To samo dotyczy przejściowej adopcji z AD-10: `pause` dostaje `null`, a sekwencja idzie dalej.
status: done 2026-11-01
resolution: story 7.17: `pause` odpowiada od razu i w usłudze z `holdsPause` zawsze uzbraja trzymanie. Na adresie odtwarzania zatrzymuje każde wideo, które ruszy, przez 30 s od pierwszego wideo, a bez wideo czeka dalej; poza tym adresem niczego nie zatrzymuje i kończy się 30 s po `pause`, a trasę na `/watch` w tym terminie obejmuje. Przypadki z przeglądu (gotowe wideo uruchomione później, następny odcinek, trasa w jednym dokumencie, odtwarzacz po 30 s, wyjście z `/watch`, dwa wideo) pokrywa `pause.test.ts`. `tools/check-netflix-pause.ps1`, krok 8 (UM760, Edge 156, 2026-11-01, `netflix-pause-evidence-20261101-071615`): Home zaraz po `location.assign` na `/watch`, przed `<video>`, daje `pauseResolved {outcome: paused}`. Wideo powstało też w ukrytym oknie i ruszyło na chwilę (2 próbki co 0,5 s), po czym przez ostatnie 5 s stało, a po powrocie z kafelka czekało na OK. Pytanie otwarte z tego wpisu o start nawigacji w `hidden` ma więc odpowiedź: rusza, a trzymanie je zatrzymuje. Adopcja bez pytania stroną idzie po `PageSessionReady`, a dokument bez PageRuntime zostaje przy DW-72.

### DW-75: Przebieg S10 `tools/check-home-s10.ps1` z `-InjectHome` nie może przejść na celu `edge`, a skrypt o tym nie uprzedza.
origin: spec-deferred 05962647b972
location: tools/check-home-s10.ps1 (Targets, Measure-Press)
source_spec: `tickets/epic-netflix-dpad/tickets/story-dev-harness-przestaje-uruchamiac-aplikacje-web-i-raportuje-j-plan.md`
severity: medium
reason: `-InjectHome -Targets edge` daje `shell hung: 0/4` i `edge press N: no action`, a `shell on top: 4/4`, także na `b041c5d` sprzed tej story (`0/1`). W logu jest `foregroundGate {managed:false}`: bramka AD-8 (`4ac49cf`, story 3.16) nie zamienia klawisza z klawiatury nad obcym oknem w `action home`, a `-InjectHome` to `VK_HOME` przez `SendInput`. `InputPolicy` wyjmuje spod bramki tylko Home z urządzenia `remote`, więc prawdziwego przypadku „fokus ukradło inne okno” ze Success signal nie da się tu sprawdzić bez pilota. Domyślne `-Targets` zawierają też `moonlight` i `desktop` nad obcymi oknami; tych przebiegów S10 nie uruchamiano. Do decyzji: przepisać te cele na urządzenie `remote` albo je usunąć; do czasu decyzji następny czytelnik uzna tę porażkę za regresję. Home z pilota nad obcym oknem sprawdza odbiór epiki na UM760.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: sweep epiki 12 decyduje: cele na urządzeniu `remote` albo usunięte.
owner: epic-netflix-stabilization, wpis 10 (Refactor sweep)
status: done 2026-11-10
resolution: 2026-11-10 (auto), budowa 12.10 (ran on UM760): decyzja (auto): cele nad obcym oknem usunięte z `-InjectHome`, bo Home z urządzenia `remote` nie da się wstrzyknąć (`SendInput` nie ma urządzenia HID, `InputPolicy` wymaga raportu HID Consumer ze ścieżki pilota). `tools/check-home-s10.ps1`, `Resolve-InjectHomeTargets`: `-InjectHome` bez `-Restore` z jawnym `-Targets`, w którym jest cel inny niż `shell-hung`, odmawia przed blokadą i przed zajęciem pierwszego planu (`VERDICT could not run`, kod 2, komunikat nazywa cele i DW-75); bez `-Targets` biegnie tylko `shell-hung` z notą. `.NOTES` i 7 przypadków samotestu zgodnie; `-SelfTest` kod 0, `-InjectHome -Targets edge` kod 2 z komunikatem DW-75 (bez MediaStation i bez pierwszego planu). Home z pilota nad obcym oknem zostaje w odbiorze epiki na UM760.
Update 2026-11-10 (auto), niezależny przegląd 12.10: (1) końcowa linia przebiegu z samym `shell-hung` mówi, czego nie było: `OK (shell-hung only; edge, moonlight, desktop not run: DW-75)` (`Get-PassLine`, pole `Skipped`), żeby kod 0 nie był czytany jako całe S10; (2) `Stop-CouldNotRun` dopisuje werdykt także do logu `$Out`; (3) przypadek `home-s10-inject-refusal` w `tools/check-checks-module.ps1` uruchamia wejście skryptu w procesie potomnym (z `LOCALAPPDATA` w katalogu tymczasowym): kod 2, linia DW-75 na konsoli i w logu, bez katalogu blokady; kod 0 w 5.1 i 7. Kontrola celu, której wpis wymagał (Home nad obcym oknem), nie jest odebrana: nie dało się jej wstrzyknąć przed 12.10 (przebieg był z założenia czerwony) i zostaje w odbiorze na UM760. Brama `verify` wpisu 2 epic-osk czyta kod 0 `-InjectHome` jako całe S10: DW-187.

### DW-76: Zrzuty `Save-Evidence` w `check-browserhost-*` łapią przy skalowaniu 200% tylko lewą górną ćwiartkę ekranu.
origin: spec-deferred ad1965d819c9
location: tools/check-browserhost-tracer.ps1 (Save-Evidence)
source_spec: `tickets/epic-netflix-dpad/tickets/story-dev-harness-przestaje-uruchamiac-aplikacje-web-i-raportuje-j-plan.md`
severity: low
reason: UM760 ma 3840x2160 przy skali 200%, a proces skryptu widzi 1920x1080: `re-entry-3.png` pokazuje przyciętą stronę, choć Win32 zgłasza okno `0,0,1920,1080` pokrywające monitor. Plik z pierwszego przebiegu tracera (`browserhost-tracer-evidence-20261029-152754`) ma ten sam rozmiar, więc nie jest to skutek tej story. Werdykty opierają się na geometrii z Win32, nie na zrzucie, ale zrzut nie dowodzi, że prawa i dolna część ekranu są poprawne.
status: done 2026-11-06
resolution: ticket 7.30: `Save-Evidence` lives once, in `tools/MediaStation.Checks.psm1`, and captures with the thread DPI context -4 (per monitor v2) restored in `finally`, for every check that imports it (adopt, action, errors, reconnect, reload, restart, tracer, check-netflix-dpad, check-netflix-pause). Ran on UM760 2026-11-06: `tools/check-checks-module.ps1` exit 0 in Windows PowerShell 5.1 and pwsh 7, its `Save-Evidence` screenshot is 3840x2160 at 200%. Live on UM760 2026-11-06 after a Release publish: check-netflix-dpad exit 0 (netflix-dpad-evidence-20261106-045323, every PNG 3840x2160), check-browserhost-tracer -CdpPort 9230 exit 0 (browserhost-tracer-evidence-20261106-050846, re-entry-3.png 3840x2160), check-browserhost-adopt -CdpPort 9230 exit 0 (browserhost-adopt-evidence-20261106-050936), check-home-s10 -InjectHome -Targets shell-hung exit 0 (check-home-s10-20261106-050742.log); check-smoke live part not applicable (port 9222 held by another app; offline steps pass, smoke-evidence-20261106-045929).

### DW-77: Po zastoju wątku strony wszystkie czekające `Runtime.evaluate` wykonują się naraz, więc trzymana strzałka może po wpisie 7 przeskoczyć fokus.
origin: spec-deferred b17229162fe6
location: src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs (DeliverActionAsync); wpis 7
source_spec: `tickets/epic-netflix-dpad/tickets/story-action-z-pilota-dociera-do-strony-transportem-host-strona-plan.md`
reason: Żywa kontrola dała ok. 6 powtórzeń na sekundę, host nie ogranicza akcji w locie, a `PageAction` nie ma czasu, po którym strona odrzuciłaby starą akcję. Dziś handler tylko loguje, więc nikt tego nie zobaczy. Nie wiadomo, czy Netflix zatrzymuje wątek na tyle długo: zastój 2 s zmierzono tylko lokalnie, na stronie testowej. Rozstrzyga pomiar RTT `evaluate` przy trzymanej strzałce na `/browse` i `/watch` we wpisie 7 oraz obserwacja, czy fokus przeskakuje po puszczeniu klawisza.
status: done 2026-11-09
resolution: 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: odrzucone: plan odbioru `tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md`, przebieg 2 (UM760, HEAD `8a33bf6`), S9 (135 dostarczonych strzałek w prawo) i S16 (27 × trzymana strzałka na `/watch`) bez przeskoku fokusu ani przewinięcia ponad oczekiwane; bez objawu nie ma pracy. Nowy wpis, gdy objaw się pojawi.

### DW-78: `console.info('[MediaStation] action <key>')` pokazuje skryptom strony nazwę produktu i każde naciśnięcie, a żaden wpis nie każe tego usunąć.
origin: spec-deferred a06d83edfdec
location: web/page/runtime/runtime.ts (handler action); wpis 7
source_spec: `tickets/epic-netflix-dpad/tickets/story-action-z-pilota-dociera-do-strony-transportem-host-strona-plan.md`
reason: AD-1 i AD-7 ograniczają ślad na stronie, a skrypt owijający `console.info` zobaczy ten wiersz; sama kontrola tej story właśnie tak go czyta. Wiersz wynika z logującego handlera z ticketu i z macierzy planu. Wpis 7 przekazuje `action` driverowi, ale jego tekst nie mówi o usunięciu wiersza, a od tego wiersza zależą asercje `tools/check-browserhost-action.ps1`. Nie wiadomo, czy Netflix zbiera konsolę. Rozstrzyga decyzja we wpisie 7: usunąć wiersz i dać kontroli inny dowód albo sprawdzić, czy strona owija `console.info`.
status: done 2026-11-09
resolution: 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: na Netfliksie strona ma driver, więc wiersz `console.info` nie idzie (`runtime.ts` loguje tylko bez drivera, na stronach testowych harnessu); test „action … idzie do drivera usługi, a console.info milczy” to pilnuje. Zamknięte przez PO.

### DW-79: Edge na świeżym profilu pokazuje w kiosku dymek „Przetłumacz stronę”, który zasłania róg strony.
origin: spec-deferred ac59dbd95d57
location: src/MediaStation.App/Hosts/Browser/BrowserLaunch.cs (flagi AD-1)
source_spec: `tickets/epic-netflix-dpad/tickets/story-action-z-pilota-dociera-do-strony-transportem-host-strona-plan.md`
severity: low
reason: Widać go na `visible.png` z `browserhost-action-evidence-20261031-111140`, na wielojęzycznej stronie `example.com`, bez wpływu na dostarczenie `action`. Dotyczy flag i profilu przeglądarki, nie tej zmiany; znalezione przy ocenie zrzutu, nie przez soczewkę. Nie sprawdzono, czy dymek może pojawić się na Netfliksie i czy pilot może go wtedy zamknąć. Sprawdza to odbiór epiki.
status: done 2026-11-09
resolution: 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: odrzucone: dymek tłumaczenia nie pojawił się na Netfliksie w odbiorze (plan odbioru `tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md`, przebieg 2 (UM760, HEAD `8a33bf6`)); dotyczył strony `example.com`.

### DW-80: Rozjazd wersji Vitest: `web/package.json` ma 5.0.4, a Stack 5.0.5, i nie ma tego w ledgerze.
origin: spec-deferred d9af26ccb48c
location: web/package.json; architecture-mediastation/architecture-mediastation.md, Stack
source_spec: `tickets/epic-netflix-dpad/tickets/story-tracer-d-pad-przesuwa-fokus-po-browse-a-ok-otwiera-karte-plan.md`
severity: low
reason: Memlog epiki zostawił to dla sweepu, ale `deferred-work.md` nie ma takiego wpisu, więc sweep może tego nie podjąć. Istniało przed tą zmianą.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: sweep epiki 12.
owner: epic-netflix-stabilization, wpis 10 (Refactor sweep)
status: done 2026-11-10
resolution: 2026-11-10 (auto), budowa 12.10 (ran on UM760): już naprawione w `8d28305` (story 7.25): `web/package.json` i lock mają `vitest` 5.0.5, jak Stack w `architecture-mediastation.md`. Bez zmiany kodu w 12.10.

### DW-81: Zastój wątku strony na `/watch` nadal nie jest zmierzony, więc akcje z trzymanej strzałki mogą tam wykonać się naraz.
origin: spec-deferred b3157638cbe5
location: src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs (DeliverActionAsync); wpis 13
source_spec: `tickets/epic-netflix-dpad/tickets/story-tracer-d-pad-przesuwa-fokus-po-browse-a-ok-otwiera-karte-plan.md`
reason: Pozycja przeniesiona z wpisu 6. Na `/browse` RTT w czterech przebiegach to p50 1,7-2,4 ms i max 2,75-150 ms, a dostarczenia kończą się przed puszczeniem klawisza. Wpis 7 nie odtwarza tytułu, żeby nie zapisywać historii konta. Rozstrzyga pomiar RTT przy trzymanej strzałce na `/watch` we wpisie 13.
status: done 2026-11-09
resolution: 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: odrzucone razem z DW-77: plan odbioru `tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md`, przebieg 2 (UM760, HEAD `8a33bf6`), S15 i S16, akcje trzymanej strzałki na `/watch` wykonały się kolejno.

### DW-82: Strażnik fixture'ów zwalnia z listy dozwolonej `class`, `id` i dalszy ciąg komentarza po znaczniku, a nie spotkał jeszcze prawdziwego zrzutu.
origin: spec-deferred a2b0a490175c
location: web/page/drivers/netflix/fixture-guard.ts; wpis 8
source_spec: `tickets/epic-netflix-dpad/tickets/story-tracer-d-pad-przesuwa-fokus-po-browse-a-ok-otwiera-karte-plan.md`
reason: Tytuł w `id` albo w komentarzu po `Odtworzone ręcznie` przejdzie, o ile nie pasuje do wzorca surowego tekstu. Nie wiadomo, czy zrzut Netflixa ma tam taką treść. Rozstrzyga przegląd pierwszego zrzutu we wpisie 8; wtedy też okaże się, czy lista atrybutów i wzorzec `href` nie są za ciasne.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: sweep epiki 12 razem z DW-83 (repo publiczne).
owner: epic-netflix-stabilization, wpis 10 (Refactor sweep)
status: done 2026-11-10
resolution: 2026-11-10 (auto), budowa 12.10 (ran on UM760): już naprawione w `e75a180` (story 7.8): `web/page/drivers/netflix/fixture-guard.ts` ma zamknięte listy wartości `class`, `id`, `data-uia`, `role`, `type`, `lang`, `tabindex` i `aria-*`, a komentarz przechodzi tylko w całości (test w `fixture-guard.test.ts`). Bez zmiany kodu w 12.10.

### DW-83: Strażnik fixture'ów nie sprawdza też wartości `data-uia`, `aria-labelledby`, `role`, `type`, `lang`, `tabindex`, `aria-hidden` i `aria-modal`, a `href` przyjmuje dowolną ścieżkę małymi literami. DW-82
origin: spec-deferred d8a3ce0f3532
location: web/page/drivers/netflix/fixture-guard.ts:10,15; wpis 8
source_spec: `tickets/epic-netflix-dpad/tickets/story-tracer-d-pad-przesuwa-fokus-po-browse-a-ok-otwiera-karte-plan.md`
reason: `STRUCTURAL_ATTRIBUTES` przepuszcza każdą wartość tych atrybutów, o ile nie pasuje do wzorca surowego tekstu, a `ALLOWED_HREF` przyjmuje np. `/tytul-filmu`. Nie wiadomo, czy zrzut Netflixa ma tam tytuł albo nazwę profilu. Rozstrzyga przegląd pierwszego zrzutu we wpisie 8.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: sweep epiki 12 razem z DW-82.
owner: epic-netflix-stabilization, wpis 10 (Refactor sweep)
status: done 2026-11-10
resolution: 2026-11-10 (auto), budowa 12.10 (ran on UM760): już naprawione w `e75a180` (story 7.8): zamknięte listy wartości atrybutów jak w DW-82, a wzorzec `href` odrzuca `/tytul-filmu` (test w `fixture-guard.test.ts`). Bez zmiany kodu w 12.10.

### DW-84: Zmiana ekranu bez mutacji `childList` (sam adres, klasa albo tekst w miejscu) nie budzi sprawdzenia, więc host może zachować stary ekran, a `error` może nie przejść w `limit`.
origin: spec-deferred e6b8cce9ac5f
location: web/page/runtime/screen.ts:85 (obserwator `childList`+`subtree`); web/page/drivers/netflix/driver.ts (`onTick` nie woła `recognizeScreen`)
source_spec: `tickets/epic-netflix-dpad/tickets/story-driver-rozpoznaje-ekrany-netflixa-na-oczyszczonych-fixture-a-plan.md`
reason: Obserwator ma tylko `childList` i `subtree`. Żaden zmierzony przejazd tego nie pokazał, a kontrola obejmuje też zmiany w jednym dokumencie. Rozstrzyga log `pageScreen` z odbioru epiki, w tym prawdziwy ekran `limit`.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: odbiór epiki 7, S9: wyniki wyszukiwania bez `pageScreen search`; wpis 12.8 to diagnozuje.
Update 2026-11-10 (auto), budowa 12.8: dla wyników wyszukiwania hipoteza obalona. Log S9–S11 (`mediastation-2026-11-08.jsonl`, jeden dokument od 17:40:58Z): w oknie S9 (do 17:44:50Z) wyników nie było, bo po OK w polu (17:43:58Z) Netflix poszedł w tło (17:44:01Z) do 17:45:45Z; po powrocie wpisanie dało `pageScreen search` 17:46:08,431Z, a Back z okna tytułu w S11 drugi raz 17:47:01,911Z. Żywy przebieg `tools/check-netflix-dpad.ps1` na UM760 (`netflix-dpad-evidence-20261110-082434`, kod 0): krok 11 `typed` `pageScreenSearch: true` (48 kart), świeży dokument `/search` też `search`. `recognizeScreen` daje `search` z adresu `/search` i `MEMBER_PAGE`, więc wystarcza jakakolwiek mutacja `childList` po zmianie adresu, a w zmierzonych przejściach taka była. Otwarte zostaje to, czego żaden przebieg nie pokazał: zmiana samego adresu, samej klasy albo tekstu w miejscu bez mutacji `childList` (Netflixowe `onTick` nie rozpoznaje ekranu od nowa), w tym `error` → `limit` na prawdziwym ekranie `limit` (DW-86).
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: S9 odbioru dał `pageScreen search` 4,4 s po OK w polu (okno od końca S6); `limit` nie wystąpił (S46). Klauzula R5 o zmianie ekranu bez mutacji `childList` i Vitest z Done when 3 zostają bez pokrycia (retro A3); epic-osk pracuje na tym samym ekranie wyszukiwania.
owner: epic-osk (wpis 8.12, klauzula R5 epiki 12 „także bez mutacji `childList`” i jej Vitest; prawdziwy `limit` jako obserwacja w odbiorze UM760, z DW-86)
status: done 2026-11-13
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: nowy wpis 8.12 „Ekran zmieniony bez mutacji `childList` jest rozpoznany na nowo” (R13 epiki, Vitest dla `search` i `error` → `limit` bez mutacji `childList`); prawdziwy `limit` zostaje obserwacją odbioru epic-osk na UM760 razem z DW-86 (Deferred w Notes epiki).
Update 2026-11-13 (auto), budowa 8.12 [ticket 8.12], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): `watchScreens` ma tik runtime co 250 ms (`TICK_MS`), który robi to samo sprawdzenie ekranu co mutacja, dla każdego drivera (`web/page/runtime/screen.ts`); obserwator bez zmian (`childList`, `subtree`), `screen` i jego reguła wysyłki bez zmian, AD-6 poprawione w tym samym commicie. Vitest: `web/page/runtime/screen.test.ts` (tik runtime) i `web/page/drivers/netflix/screen-without-childlist.test.ts` (prawdziwy runtime i driver w jsdom: sam adres `/browse` → `/search`, sama klasa `browse` → `error`, sam tekst w miejscu `error` → `limit`, brak drugiego `screen` przy tej samej parze; 0 mutacji `childList` w każdym teście, bez poprawki padają testy przejść ekranu: 4 w `screen.test.ts` i 4 w `screen-without-childlist.test.ts`; testy braku drugiego `screen` strzegą reguły wysyłki i przechodzą też bez niej). Zostaje tylko obserwacja prawdziwego `limit`, która należy do DW-86 (odbiór epic-osk na UM760).

### DW-85: Na `/watch/1` po `error` strona zgłasza jeszcze raz `watch`, czyli `root` zmienia się z `true` na `false`, a przyczyna nie jest ustalona.
origin: spec-deferred d6b8024c412f
location: web/page/drivers/netflix/driver.ts (recognizeScreen); tools/check-netflix-screens.ps1 (watch-bad-id); wpis 12
source_spec: `tickets/epic-netflix-dpad/tickets/story-driver-rozpoznaje-ekrany-netflixa-na-oczyszczonych-fixture-a-plan.md`
reason: Sekwencja żywej kontroli ma `watch`, `error`, `watch`, a kontrola toleruje dokładnie ten wpis. Możliwe, że to zejście widoku błędu przy nawigacji sondy. Rozstrzyga odtworzenie bez `location.assign`, najlepiej przy regule Back we wpisie 12, bo tam `root` decyduje o wyjściu.
status: done 2026-11-09
resolution: 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: odrzucone: nie widziane poza sondą z `location.assign`; reguła Back i `root` działały w odbiorze (plan odbioru `tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md`, przebieg 2 (UM760, HEAD `8a33bf6`), S11, S12).

### DW-86: Prawdziwy ekran `limit` nie jest zmierzony, więc limit w trakcie gry przy obecnym `video` i bez znanej klasy błędu da `watch`, a inne zdanie da `error`.
origin: spec-deferred 5fba90f9d2b6
location: web/page/drivers/netflix/driver.ts:21,62; web/page/drivers/netflix/fixtures/limit.html
source_spec: `tickets/epic-netflix-dpad/tickets/story-driver-rozpoznaje-ekrany-netflixa-na-oczyszczonych-fixture-a-plan.md`
reason: `limit.html` i zdania limitu są odtworzeniem z S2, S4 i wzorca runnera. Kontrola zapisuje `limit: nie dotyczy`. Rozstrzyga prawdziwy ekran `limit` w odbiorze epiki.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: S35 odbioru epiki 7 nie dotyczy (użytkownik nie miał dwóch innych urządzeń).
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: S46 odbioru (UM760, 2026-11-11) nie dotyczy: okazja nie wystąpiła.
owner: initiative-headless-tests
status: open
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: obserwacja na liście odbioru epic-osk na UM760 (Deferred w Notes `epic-osk.md` z tą datą), razem z DW-84.
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-netflix-player` (był: odbiór epic-osk na UM760 (obserwacja; „nie dotyczy” bez dwóch innych strumieni)); obserwacje kontroli D-pada i pauzy oraz żywe pomiary na koncie Netflixa przy pracy nad `web/page` i odtwarzaczem.
Update 2026-11-27 (auto), Sofia, inception epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): bez biletu: prawdziwy `limit` wymaga dwóch innych strumieni na koncie, więc to obserwacja w zbiorczym odbiorze na UM760 (Notes epiki).
Update 2026-11-29 (auto), Dev 13.15 [ticket 13.15], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): żywy pomiar ekranu `limit` wymaga dwóch innych strumieni na koncie, a live checks off by user decision 2026-11-29. Warunki z Update 2026-11-27 bez zmian. Nowy właściciel: zbiorczy odbiór na UM760 (zmieni go zamknięcie epiki przez Sofię).
Update 2026-11-29 (auto), Sofia, zamknięcie epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-netflix-player); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-87: Zmierzony jest tylko pierwszy z 4 profili konta, więc profil lądujący na innej ścieżce, np. dziecięcy, dałby `null`, a po 10 s `error`, root, na zdrowej stronie.
origin: spec-deferred 129a4d45ef02
location: web/page/drivers/netflix/driver.ts (BROWSE_PATH); tools/check-netflix-screens.ps1 (Wait-Browse); tools/netflix-dump-screens.mjs (capture)
source_spec: `tickets/epic-netflix-dpad/tickets/story-driver-rozpoznaje-ekrany-netflixa-na-oczyszczonych-fixture-a-plan.md`
reason: Oba narzędzia klikają pierwszy kafelek, a `BROWSE_PATH` zna tylko `/browse`, `/latest` i `/games`. Nie wiadomo, czy inny profil ląduje poza nimi. Rozstrzyga odczyt `pageScreen` po wyborze pozostałych profili w odbiorze epiki; tu bez pomiaru, bo wybór innego profilu może zmienić ostatnio używany profil konta.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: odbiór epiki 7 nie wybierał innych profili.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: S46 odbioru (UM760, 2026-11-11) nie dotyczy: okazja nie wystąpiła. Bramka profilu pojawiła się tylko w S6, na pierwszym profilu.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: obserwacja na liście odbioru epic-osk na UM760 (Deferred w Notes `epic-osk.md` z tą datą); inny profil tylko za zgodą użytkownika.
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-netflix-player` (był: odbiór epic-osk na UM760 (obserwacja; wybór innego profilu zmienia ostatnio używany profil konta, więc tylko za zgodą uż); obserwacje kontroli D-pada i pauzy oraz żywe pomiary na koncie Netflixa przy pracy nad `web/page` i odtwarzaczem.
Update 2026-11-27 (auto), Sofia, inception epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): bez biletu: wybór innego profilu zmienia ostatnio używany profil konta, więc tylko za zgodą użytkownika w zbiorczym odbiorze na UM760 (Notes epiki).
Update 2026-11-29 (auto), Dev 13.15 [ticket 13.15], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): żywy pomiar pozostałych profili konta nie biegnie: live checks off by user decision 2026-11-29. Warunki z Update 2026-11-27 bez zmian. Nowy właściciel: zbiorczy odbiór na UM760 (zmieni go zamknięcie epiki przez Sofię).
Update 2026-11-29 (auto), Sofia, zamknięcie epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `backlog po MVP` (był: epic-netflix-player); zmiana zachowania produktu bez epiki w MVP; Program Lead przydziela ją inicjatywie albo wpisowi backlogu.

### DW-88: OK na kafelku zablokowanym PIN-em może klikać pod nakładką, której pilot nie obsługuje.
origin: spec-deferred 911c8db24d40
location: web/page/drivers/netflix/driver.ts:229
source_spec: `tickets/epic-netflix-dpad/tickets/story-fokus-na-profilu-bez-wyboru-oraz-na-gownej-akcji-limit-i-err-plan.md`
reason: Ekran zostaje `profiles`, więc jedynymi celami są kafelki. Sonda wybrała kafelek bez PIN, więc nakładki nie widziano. Rozstrzygnie próba na profilu z blokadą przy odbiorze.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: odbiór epiki 7 nie dotknął profilu z PIN-em.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: S46 odbioru (UM760, 2026-11-11) nie dotyczy: okazja nie wystąpiła.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: obserwacja na liście odbioru epic-osk na UM760 (Deferred w Notes `epic-osk.md` z tą datą), gdy konto ma profil z PIN-em; bez wpisu, bo żaden wpis epiki nie zmienia wyboru profilu.
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-netflix-player` (był: epic-osk (profil z PIN-em: PIN to wejście tekstowe; obserwacja w odbiorze UM760, gdy konto ma taki profil)); obserwacje kontroli D-pada i pauzy oraz żywe pomiary na koncie Netflixa przy pracy nad `web/page` i odtwarzaczem.
Update 2026-11-27 (auto), Sofia, inception epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): bez biletu: obserwacja w zbiorczym odbiorze na UM760, gdy konto ma profil z PIN-em (Notes epiki).
Update 2026-11-29 (auto), Dev 13.15 [ticket 13.15], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): żywy pomiar kafelka z PIN-em nie biegnie: live checks off by user decision 2026-11-29. Warunki z Update 2026-11-27 bez zmian. Nowy właściciel: zbiorczy odbiór na UM760 (zmieni go zamknięcie epiki przez Sofię).
Update 2026-11-29 (auto), Sofia, zamknięcie epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `backlog po MVP` (był: epic-netflix-player); zmiana zachowania produktu bez epiki w MVP; Program Lead przydziela ją inicjatywie albo wpisowi backlogu.

### DW-89: Start po restarcie aplikacji przestał rysować bramkę profili po dodaniu kroku 13 kontroli, a przyczyna jest nieznana.
origin: spec-deferred dfd742a7b77d
location: tools/check-netflix-dpad.ps1, krok 15
source_spec: `tickets/epic-netflix-dpad/tickets/story-back-jak-na-tv-backresult-limit-500-ms-i-wyjscie-na-home-plan.md`
reason: Pięć przebiegów z krokiem 13 bez bramki przy restarcie, a trzy wcześniejsze bez niego z bramką. Wykonawca wykluczył krok /watch i nowy dokument po ostatnim wyborze profilu. Back nie zapisuje niczego na stronie poza zwykłym kliknięciem, ale regresji nie wykluczono. Rozstrzygnie to przebieg kontroli z wyłączanymi po kolei podkrokami 13a-13f oraz start na UM760 przy odbiorze epiki: czy bramka pojawia się po restarcie po wieczorze z Back. Krok 15 otwiera teraz /profiles sondą, więc nie sprawdza bramki samego startu.
status: done 2026-11-09
resolution: 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: bramka profili się pojawia: plan odbioru `tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md`, przebieg 2 (UM760, HEAD `8a33bf6`), S1 przebieg 1 (bramka pokazana) i S38 (po nocy, `pageScreen profiles`, nic nie wybrało się samo). Kiedy ją pokazać, decyduje Netflix; smoke obsługuje oba przypadki (`profileGate`, decyzja 2026-11-05). Zamknięte przez PO.

### DW-90: Jeden przebieg kontroli z siedmiu przerwał się w kroku 13b bez `pageScreen browse` w 8 s po Back na `/title`, a przyczyna jest nieznana.
origin: spec-deferred 70649efd9483
location: tools/check-netflix-dpad.ps1, krok 13b
source_spec: `tickets/epic-netflix-dpad/tickets/story-klawisze-na-watch-ok-pauzuje-i-wznawia-strzaki-przewijaja-o-plan.md`
reason: `netflix-dpad-evidence-20261031-223315`, pusta lista ekranów. Krok 13 się nie zmienił, a kolejne przebiegi przeszły. Rozstrzygnie kolejne wystąpienie z logiem aplikacji albo Back na karcie przy odbiorze na UM760.
status: done 2026-11-09
resolution: 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: odrzucone: jedno wystąpienie z 2026-10-31, bez powtórzenia; Back na karcie w odbiorze obsłużony (plan odbioru `tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md`, przebieg 2 (UM760, HEAD `8a33bf6`), S11).

### DW-91: OK na `play-button` karty tytułu z `progress-card` uruchomiło odcinek od 0, a wejście adresem `/watch/<jbv>` wznawia od zapisanej pozycji.
origin: spec-deferred 74704f90172c
location: web/page/drivers/netflix/driver.ts, OK w modalu
source_spec: `tickets/epic-netflix-dpad/tickets/story-klawisze-na-watch-ok-pauzuje-i-wznawia-strzaki-przewijaja-o-plan.md`
reason: Jeden przebieg, `netflix-dpad-evidence-20261101-000340`, `watch-keys-a` `t: 0`. Nie wiadomo, czy odcinek miał wcześniej zapisaną pozycję, ani czy to zachowanie Netflixa, czy skutek wcześniejszego kroku kontroli. Rozstrzygnie pilot przy odbiorze: tytuł w trakcie, OK na `play-button`, start od zapisanej pozycji. Gdyby startował od 0, produkt traciłby pozycję na głównej ścieżce.
status: done 2026-11-09
resolution: 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: plan odbioru `tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md`, przebieg 2 (UM760, HEAD `8a33bf6`), S13: trasa D-padem do `/watch` wznowiła odcinek od zapisanej pozycji (761,9 s przy starcie). Zamknięte przez PO.

### DW-92: Przebieg kontroli przez północ UTC oblewa krok wybudzenia, bo `Get-RunEntries` czyta tylko najnowszy plik logu.
origin: spec-deferred 843cee4a1abe
location: tools/check-netflix-dpad.ps1, Get-RunEntries
source_spec: `tickets/epic-netflix-dpad/tickets/story-klawisze-na-watch-ok-pauzuje-i-wznawia-strzaki-przewijaja-o-plan.md`
severity: low
reason: `netflix-dpad-evidence-20261031-235855`: `no cdpReconnected`, choć wpis jest w `mediastation-2026-11-01.jsonl` o 00:00:24, a start procesu w pliku z poprzedniego dnia. Kod sprzed tego ticketu. Fałszywy FAIL raz na dobę przez ok. 8 min.
status: done 2026-11-06
resolution: ticket 7.30: one `Get-RunEntries` in `tools/MediaStation.Checks.psm1` with the two-file rule of 7.25 for every script (adopt, errors, reconnect, tracer and moonlight read only the newest file before; home-s10 and spike-3-11 now read the newest two instead of all; inject-power, which attaches to a running shell, keeps all files through -Path); check-smoke keeps its rule as `-ThroughOtherStarts`. `tools/check-run-entries.ps1` runs the midnight cases against the module and fails when a `tools/*.ps1` defines its own `Get-RunEntries`. Ran on UM760 2026-11-06: `tools/check-run-entries.ps1` exit 0 in 5.1 and 7. Live on UM760 2026-11-06 after a Release publish: check-netflix-dpad exit 0 (netflix-dpad-evidence-20261106-045323, every PNG 3840x2160), check-browserhost-tracer -CdpPort 9230 exit 0 (browserhost-tracer-evidence-20261106-050846, re-entry-3.png 3840x2160), check-browserhost-adopt -CdpPort 9230 exit 0 (browserhost-adopt-evidence-20261106-050936), check-home-s10 -InjectHome -Targets shell-hung exit 0 (check-home-s10-20261106-050742.log); check-smoke live part not applicable (port 9222 held by another app; offline steps pass, smoke-evidence-20261106-045929).

### DW-93: Na `/watch` nie ma drogi z pilota dla innych ekranów przerywających odtwarzanie, np. „Czy nadal oglądasz?” i ekranu po ostatnim odcinku.
origin: spec-deferred 49bf4e014a15
location: web/page/drivers/netflix/driver.ts, gałąź `watch`
source_spec: `tickets/epic-netflix-dpad/tickets/story-na-watch-ok-pomija-czoowke-i-przechodzi-do-nastepnego-odcink-plan.md`
reason: Ticket nazywa tylko dwa przyciski, a sondy tych ekranów nie widziały. Spec mówi, że D-pad wystarcza do każdej akcji. Rozstrzygnie odbiór albo osobny wpis.
status: done 2026-11-06
resolution: ticket 7.28: ogólna reguła w `driver.ts` bez zmierzonego DOM tych ekranów: każdy pokazany przycisk w `WATCH_VIEW` poza własnymi przyciskami odtwarzacza (`control-*`, `nfplayer-exit`, przyciski z 7.14, napisy) to nakładka; ring staje na jej głównej akcji (`data-uia` z `continue`, inaczej pierwszy przycisk) bez klawisza i bez przewijania, strzałki chodzą po jej przyciskach wierszami, OK klika przycisk z ringiem, Back zostaje Backiem `watch`. Ręczne, oznaczone fixture'y `watch-still-watching.html` i `watch-series-end.html`, testy `watch-interrupt.test.ts` (ran on UM760). Żywe sprawdzenie obu ekranów nie dotyczy, bo żadnego nie da się wywołać bez obsługi; zostaje w odbiorze całego epiku na UM760. Kontrola `tools/check-netflix-dpad.ps1` na kodzie końcowym: kod 0, krok 14 zaliczony (dowody `netflix-dpad-evidence-20261106-020928`). Pierwszy przebieg (`20261106-013906`) oblał krok 14: suwak `timeline-knob` paska kontrolek w `controls-standard` był brany za nakładkę, więc `timeline` i `controls-*` należą teraz do przycisków odtwarzacza (sonda `20261106-015734`).

### DW-94: Na rzędzie `progress-card` z przyciskiem w prawo ring wychodzi poza ekran po ósmym `right` i wraca do niego dopiero po kilku `left`.
origin: spec-deferred 1681248fbd4c
location: web/page/runtime/focus.ts, `sideways` (przypuszczenie); ten plan zabrania zmian w tym pliku
source_spec: `tickets/epic-netflix-dpad/tickets/story-na-watch-ok-pomija-czoowke-i-przechodzi-do-nastepnego-odcink-plan.md`
severity: high
reason: `tools/check-netflix-dpad.ps1`, krok 5, ran on UM760: `right-8` idx -1, `onScreen` false, `left-1` -7 kart, `left-settled` poza ekranem (dowody 20261101-012913, 013950). Bundle z `fa02bc6` oblewa tak samo 5 razy (dowody 20261101-015323), więc kod tego wpisu tego nie powoduje, ale stan konta najpewniej tak: 22 s gry na odcinku `-IntroEpisodeId` mogło dodać wpis „kontynuuj oglądanie”, nie jest to dowiedzione. Rząd 0 z przyciskiem był wcześniej `standard-card` (dowody 20261101-011545). Przyczyna w silniku nie jest potwierdzona. Do 7.26 kontrola kończyła się przez to kodem 1. Od 7.26 kroki 5–7 są na `$ExcludedSteps` pod DW-94, więc ich problemy nie ustalają już kodu wyjścia; wpis obejmuje też problemy kroków 6 i 7 (przytrzymana strzałka, `modal-closed`). Ran on UM760 2026-11-05, dowody 20261105-215009 i 20261105-220046: kroki 5–7 `excluded-passed`, DW-94 się nie odtworzył.
status: done 2026-11-06
resolution: ticket 7.27. Engine cause: `sideways` in web/page/runtime/focus.ts assumed every page click moves the row by one full window of visible cards and trusted that predicted window for `PAGE_MS`; on a short `progress-card` row Netflix moved by 1 card (later 4 or 6 on other short rows), so the ring landed on cards that stayed off screen, the next key re-entered 7 cards back, the held arrow ended off screen and after the modal the driver could not put the ring back on the off-screen clicked card. Diagnosis ran on UM760 2026-11-06 from evidence 20261101-012913, 013950, 015323 … 120708 (in every failing run `right-7` left card 7 in slot 6, card 8 at x 1853) and a read-only carousel probe (CSS transition on `transform`, 750 ms, inline `style.transform` = end value). Fix: `FocusRow.travel()` (remaining scroll travel in px); the Netflix driver reads it from the row's one running `transform` transition (`getAnimations({ subtree: true })`, inline end minus computed transform, `translateXPx`), and the engine places the ring by rest geometry, keeping the predicted window only until the animation is visible, and allows a click while the row moves with a known travel. Rows without `travel` behave as before. Covered by web/page/runtime/focus.test.ts (`rząd z travel (DW-94)`) and web/page/drivers/netflix/focus-progress-row.test.ts on the sanitized fixture `browse-progress-row.html`; `$ExcludedSteps` in tools/check-netflix-dpad.ps1 is `@()` again. The 8-title `progress-card` row is circular: when a transition ends Netflix re-bases it by one cycle, so the clone with the ring jumps off screen and another element of the same title takes its slot; the driver's `followTwin` moves the ring to that on-screen same-`href` card when the row is at rest (on the 250 ms tick and before each arrow). Ran on UM760 2026-11-06: tools/check-netflix-dpad.ps1 with the empty list, exit 0 (evidence 20261106-011155, steps 5–7 counted, target row 0 `standard-card`). On the account's `progress-card` row with a right button (scratch copy of the check that targets that row): before the fix the DW-94 problems came back (evidence 20261106-000536); after the fix the ring is on screen at every settle and back on the clicked card after the modal (evidence 20261106-010158). The remaining problems of that run come from the check's DOM-distance metric on a circular row (−8 = one cycle), which 7.27 defers.

### DW-95: Przycisk „Pomiń czołówkę” nie ma dowodu na żywo, a `-IntroEpisodeId` z planowania nie ma go w profilu kontroli.
origin: spec-deferred 6c5c4c14045f
location: tools/check-netflix-dpad.ps1, krok 15b
source_spec: `tickets/epic-netflix-dpad/tickets/story-na-watch-ok-pomija-czoowke-i-przechodzi-do-nastepnego-odcink-plan.md`
severity: medium
reason: Dowody 20261101-012913, `prompt-intro-scan`: 23 przewinięcia dotarły do celu, a `inDom` to 0 na każdym. Kontrola po bramce pracuje na kafelku 1, a odcinek startował tam od 0,29 s, nie od ok. 267 s z planowania; różny profil to przypuszczenie. Limit 3 przebiegów jest wyczerpany. Zostają fixture ze zrzutu i testy, a sprawdza to odbiór epiki.
status: done 2026-11-09
resolution: 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: plan odbioru `tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md`, przebieg 2 (UM760, HEAD `8a33bf6`), S16: OK na „Pomiń czołówkę” aktywował przycisk, odcinek przeskoczył bez pauzy (position 233,08 → 317,03 s). Zamknięte przez PO.

### DW-96: Dopóki krok 5 oblewa, kod wyjścia `tools/check-netflix-dpad.ps1` nie pokazuje nowej awarii żadnego kroku, także u kolejnych wpisów tej epiki.
origin: spec-deferred 8e623316bc10
location: tools/check-netflix-dpad.ps1, werdykt
source_spec: `tickets/epic-netflix-dpad/tickets/story-na-watch-ok-pomija-czoowke-i-przechodzi-do-nastepnego-odcink-plan.md`
severity: high
reason: Kod 1 z tymi samymi 5 problemami w przebiegach 012913, 013950, 015323 i 022411. Do naprawy kroku 5 trzeba porównywać listę problemów w dowodach, a nie sam kod wyjścia.
status: done 2026-11-05
resolution: ticket 7.26, exclusion list in tools/check-netflix-dpad.ps1 (`$ExcludedSteps`: steps 5, 6, 7 with DW-94); problems are attributed to their step by `Enter-Step`, an excluded step's problems go to the evidence and the verdict but not into the exit code, and the pure `Get-DpadVerdict` is covered by `tools/check-dpad-verdict.ps1`. Ran on UM760 2026-11-05: `tools/check-dpad-verdict.ps1` exit 0; live run exit 0 (evidence 20261105-215009), live run with `-BreakStep 8` exit 1 (evidence 20261105-220046). DW-94 stays open; entry 27 empties the list.

### DW-97: Przyczyna braku przycisku czołówki w przebiegu kontroli nie jest znana.
origin: spec-deferred ed7575e5488c
location: tools/check-netflix-dpad.ps1, krok 15b
source_spec: `tickets/epic-netflix-dpad/tickets/story-na-watch-ok-pomija-czoowke-i-przechodzi-do-nastepnego-odcink-plan.md`
reason: Sonda na kafelku 0 znalazła `player-skip-intro` przy ok. 125 s, a kontrola na kafelku 1 nie miała go w DOM na żadnym z 23 przewinięć tego samego odcinka. Rozstrzygnie pilot przy odbiorze: odcinek z czołówką, ring bez klawisza, OK przewija za czołówkę.
status: done 2026-11-09
resolution: 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: rozstrzygnięte razem z DW-95 (S16): przycisk czołówki jest i działa; jego brak w kontroli wynikał ze stanu konta na kafelku 1. Zamknięte przez PO.

### DW-98: Sezon w trakcie emisji daje `lastInSeason: true` przy ostatnim dostępnym odcinku, więc pod AD-12 może powstać przedwczesna karta.
origin: spec-deferred 2b9fa24a75c6
location: web/page/drivers/netflix/driver.ts, `episodePlace`
source_spec: `tickets/epic-netflix-dpad/tickets/story-fakty-playback-trafiaja-do-orchestratora-w-ksztacie-ad-7-plan.md`
reason: Model odtwarzacza nie mówi o niewyemitowanych odcinkach, a AD-12 zakłada `null` tylko bez wiedzy. Na żywo `lastInSeason: true` nie wystąpiło, bo żadna karta nie była ostatnim odcinkiem sezonu; pilnuje tego `npm test`.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: w odbiorze epiki 7 nie wystąpiło; ryzyko przedwczesnej karty należy do `RatingPolicy` (Deferred w Notes epic-do-oceny).
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open
Update 2026-11-29 (auto), Sofia, sprzątanie po MVP, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): właściciel `backlog po MVP` (był: epic-do-oceny). `epic-do-oceny` jest `dropped` i poza MVP od 2026-11-15, więc wpis zostaje `open` jako materiał na przyszłą inicjatywę „Do oceny” (decyzja z Notes inicjatywy, 2026-11-24).

### DW-99: Zmiana lub usunięcie modelu odtwarzacza odcina wszystkie fakty `playback` po cichu, bo bez `kind` nic nie idzie.
origin: spec-deferred 46d144234d40
location: web/page/drivers/netflix/driver.ts, `playbackInfo`
source_spec: `tickets/epic-netflix-dpad/tickets/story-fakty-playback-trafiaja-do-orchestratora-w-ksztacie-ad-7-plan.md`
severity: medium
reason: Model to nieudokumentowane API, a fallback z DOM jest zakazany. Zobaczy to tylko `tools/check-netflix-playback.ps1` albo `--smoke`; w logu produktu brak faktu nie zostawia śladu.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: brak faktów po cichu uderza w „Do oceny”; sygnał braku faktu do ustalenia przy refinementie epic-do-oceny (Deferred w Notes); trasa z adresu to wpis 12.4.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open
Update 2026-11-29 (auto), Sofia, sprzątanie po MVP, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): właściciel `backlog po MVP` (był: epic-do-oceny). `epic-do-oceny` jest `dropped` i poza MVP od 2026-11-15, więc wpis zostaje `open` jako materiał na przyszłą inicjatywę „Do oceny” (decyzja z Notes inicjatywy, 2026-11-24).

### DW-100: Końcowy `paused` przy następnym odcinku w tym samym dokumencie może mieć pozycję nowego odcinka, gdy `<video>` wyzeruje się przed zmianą `videoId` w modelu.
origin: spec-deferred 65cdd5eafbca
location: web/page/runtime/playback.ts, `check`
source_spec: `tickets/epic-netflix-dpad/tickets/story-fakty-playback-trafiaja-do-orchestratora-w-ksztacie-ad-7-plan.md`
reason: `seen` czyta bieżące `<video>` przed porównaniem stanu, a kolejność podmiany adresu, modelu i `currentTime` przy starcie następnego odcinka nie jest zmierzona, bo sam start następnego odcinka należy do odbioru epiki (7.14). Dotyczy tylko jednego faktu; poprzednie fakty `playing` mają właściwą pozycję.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: S27 odbioru epiki 7 ma rozbieżność pozycji po wybudzeniu; wpis 12.5 sprawdza tę kolejność.
Update 2026-11-09 (auto), budowa 12.5 (ran on UM760): S27 nie ma związku z tą kolejnością. W logu S26–S27 to jeden odcinek i jedno `videoId` w każdym fakcie, a skok 461,7 → 1225,1 s nastąpił w pauzie bez zmiany odcinka (plan 12.5, „Odczyt logu S26–S27”). Sonda tylko do odczytu w przebiegu kontroli pauzy (`netflix-pause-evidence-20261109-192708`, `%LOCALAPPDATA%\MediaStation\logs\probe-12.5-20261109\`): na `/watch` najwyżej jedno `<video>` w każdej z 251 próbek (10 dokumentów, w tym reloady kroków 7, 8, 8c, 8e). Następnego odcinka w tym samym dokumencie nie da się wywołać bez nowych żywych przebiegów poza `verify` wpisu 12.5, więc kolejność dalej niezmierzona; rozstrzygnie ją odbiór epic-netflix-stabilization na UM760: przejście do następnego odcinka w tym samym dokumencie (przycisk następnego odcinka albo odliczanie, jak S13, S14 zamkniętego odbioru epiki 7) i pierwszy `pagePlayback` nowego odcinka z `position` bliskim 0.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: S46 odbioru (UM760, 2026-11-11) nie dotyczy: okazja nie wystąpiła. Następny odcinek w tym samym dokumencie nie wystąpił.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open
Update 2026-11-29 (auto), Sofia, sprzątanie po MVP, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): właściciel `backlog po MVP` (był: epic-do-oceny). `epic-do-oceny` jest `dropped` i poza MVP od 2026-11-15, więc wpis zostaje `open` jako materiał na przyszłą inicjatywę „Do oceny” (decyzja z Notes inicjatywy, 2026-11-24).

### DW-101: Pierwszy fakt następnego odcinka w tym samym dokumencie może nieść pozycję, długość albo `ended` poprzedniego, gdy adres i model zmienią się przed `<video>`.
origin: spec-deferred fac6e61c3972
location: web/page/runtime/playback.ts, `check`
source_spec: `tickets/epic-netflix-dpad/tickets/story-fakty-playback-trafiaja-do-orchestratora-w-ksztacie-ad-7-plan.md`
reason: `check` po zmianie `videoId` woła `finish()` i czyta `seen` z tego samego `<video>`. Przy takiej kolejności fakt z nowym `videoId` ma starą pozycję przez najwyżej 30 s, a pod AD-12 odcinek z `position/duration >= 0.9` może liczyć się jako obejrzany. Kolejność nie jest zmierzona, a test podmienia element i metadane razem. Rozstrzygnie pierwszy `pagePlayback` po przejściu na następny odcinek w odbiorze epiki: `position` bliskie 0 obala to zgłoszenie.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: jak DW-100; pierwszy `pagePlayback` po następnym odcinku nie był mierzony w odbiorze.
Update 2026-11-09 (auto), budowa 12.5 (ran on UM760): jak DW-100. S27 to nie ta kolejność (ten sam odcinek, jedno `<video>`), a pierwszy fakt następnego odcinka dalej niezmierzony; idzie do odbioru epic-netflix-stabilization na UM760 (ten sam scenariusz następnego odcinka co DW-100).
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: S46 odbioru (UM760, 2026-11-11) nie dotyczy: okazja nie wystąpiła. Następny odcinek w tym samym dokumencie nie wystąpił.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open
Update 2026-11-29 (auto), Sofia, sprzątanie po MVP, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): właściciel `backlog po MVP` (był: epic-do-oceny). `epic-do-oceny` jest `dropped` i poza MVP od 2026-11-15, więc wpis zostaje `open` jako materiał na przyszłą inicjatywę „Do oceny” (decyzja z Notes inicjatywy, 2026-11-24).

### DW-102: Fizyczny Alt+Tab z kafelka na shell i z powrotem nie ma wpisu, który `fp-acceptance` przeczyta przy przygotowaniu odbioru epiki.
origin: spec-deferred ff83b8348434
location: _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/epic-netflix-dpad.md
source_spec: `tickets/epic-netflix-dpad/tickets/story-orchestrator-widzi-pierwszy-plan-od-startu-i-po-podniesieniu-plan.md`
severity: low
reason: DW-61 ma `status: done`, a obowiązek stoi tylko w jego `resolution` ("Fizyczny Alt+Tab należy do odbioru epiki na UM760") i w Verification tego planu. `.agents/skills/fp-acceptance/references/prepare.md:15` czyta z ledgera wyłącznie otwarte wpisy, a `epic-netflix-dpad.md` nie ma pozycji o Alt+Tab. Poprawka to nota Deferred w epice albo nowy otwarty wpis ledgera; ta sesja nie pisze do pliku ticketu ani do istniejących wpisów ledgera.
status: done 2026-11-09
resolution: 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: plan odbioru `tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md`, przebieg 2 (UM760, HEAD `8a33bf6`), S22–S23: Alt+Tab z grającego odcinka zatrzymał go, powrót i OK wznowiły. Zamknięte przez PO.

### DW-103: Odbiór epiki na UM760 ma sprawdzić na żywo ścieżki pauzy, których ten przebieg nie objął na Netfliksie, a plan odbioru sam ich nie znajdzie.
origin: spec-deferred 2fbccd1b7702
location: tools/check-netflix-pause.ps1; web/page/runtime/pause.ts; _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/epic-netflix-dpad.md
source_spec: `tickets/epic-netflix-dpad/tickets/story-kazde-opuszczenie-netflixa-zatrzymuje-odtwarzanie-a-ok-je-wz-plan.md`
severity: low
reason: DW-67, DW-69 i DW-74 mają `status: done`, a obowiązek stoi tylko w ich `resolution` i w Verification tego planu, a `fp-acceptance` czyta z ledgera wyłącznie otwarte wpisy. Żywy przebieg `tools/check-netflix-pause.ps1` obejmuje Home, zawieszoną stronę, cichy reload po syntetycznym wybudzeniu i Home w ładowaniu po `location.assign`. Do sprawdzenia: prawdziwe uśpienie z odcinkiem w `Foreground` i w `Background`; fizyczny Alt+Tab z grającego odcinka; adopcja grającej przeglądarki po zabiciu MediaStation; wyjście Back po terminie na zawieszonym `/watch`; zerwane gniazdo CDP na Netfliksie (`check-browserhost-cdp-reset.ps1` wymaga podniesienia uprawnień); Home w odliczaniu następnego odcinka; Home tuż po OK na karcie, także tuż przed zatwierdzeniem nowego dokumentu. Na TV i ze słuchu: czy dźwięk przebija się w chwili między startem wideo a trzymaniem (2 próbki co 0,5 s widziały grające wideo).
status: done 2026-11-09
resolution: 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: plan odbioru `tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md`, przebieg 2 (UM760, HEAD `8a33bf6`): uśpienie w `Foreground` i `Background` (S26–S28), fizyczny Alt+Tab (S22), adopcja grającej przeglądarki (S29 powtórzenie, S32), dźwięk ze słuchu (S19, S23, S37). Odrzucone bez dowodu: Back po terminie na zawieszonym `/watch`, zerwane gniazdo CDP na Netfliksie, Home w odliczaniu następnego odcinka i tuż po OK na karcie; odbiór ich nie objął, a bez objawu nie ma pracy. Zamknięte przez PO.

### DW-104: Odbiór epiki na UM760 ma sprawdzić `page-error` tam, gdzie ten przebieg nie miał dowodu: prawdziwy błąd odtwarzacza, dźwięk po reloadzie, czarny ekran po powrocie i Back z przeładowanego odcinka.
origin: spec-deferred faa6a0e970fb
location: tools/check-netflix-pause.ps1; web/page/runtime/paused-reload.ts; _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/epic-netflix-dpad.md
source_spec: `tickets/epic-netflix-dpad/tickets/story-page-error-przeadowuje-watch-id-bez-samodzielnego-wznowienia-plan.md`
severity: low
reason: Żywa kontrola wstawia widok błędu do zdrowego odtwarzacza, bo prawdziwy D7361 zmierzono tylko po 30 min `SW_HIDE`, a produkt i kontrole go nie używają. Zepsuty stan odtwarzacza i kolejność OK, błąd, drugie OK nie są więc sprawdzone. Produkt może nigdy nie dać D7361 po minimalizacji: wynik wpisu 24 (R12, ran on UM760) to 240 i 252 min pauzy w zminimalizowanym oknie bez D7361 i bez żadnego ekranu błędu, z wznowieniem bez błędu, więc pomiar wielogodzinny go nie wywołał. Do sprawdzenia: na pierwszym planie ze słuchu, czy dźwięk przebija się po reloadzie (próbki co 0,5 s: 0 z 88 grających, ale drzewo nie jest wtedy wyciszone); po reloadzie w tle powrót z kafelka pokazuje czarny ekran przy stojącym `t` i `readyState` 4, tak samo jak krok 7 z wpisu 17, więc czy widać, że trzeba nacisnąć OK; Back z przeładowanego odcinka otwartego z karty, czyli z adresu z parametrami, wraca na `/browse` bez ponownego startu tytułu (żywo zmierzony tylko `history.length` bez zmian, Back na takim dokumencie nie był naciśnięty).
status: done 2026-11-09
resolution: 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: odrzucone: prawdziwy D7361 nie wystąpił ani w pomiarze 240/252 min (wpis 24), ani w odbiorze; ścieżka `page-error` ma testy i żywą kontrolę z wstawionym widokiem błędu. Bez objawu nie ma pracy.

### DW-105: Odbiór epiki na UM760 ma sprawdzić, czy zamknięcie z `/watch` zwalnia slot planu od razu, bez kilkuminutowego trzymania ekranu.
origin: spec-deferred 9938a79a4e13
location: tools/check-netflix-pause.ps1; _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/epic-netflix-dpad.md
source_spec: `tickets/epic-netflix-dpad/tickets/story-prepareclose-przechodzi-na-browse-przed-zamknieciem-plan.md`
severity: low
reason: S2 i S4 to kilka obserwacji, a pomiar wymagałby trzeciego strumienia na prawdziwym koncie, czego plan zabrania. Żywa kontrola dowodzi kolejności i czasu po stronie MediaStation, a nie stanu slotu po stronie Netflixa.
status: done 2026-11-09
resolution: 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: odrzucone: plan odbioru `tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md`, przebieg 2 (UM760, HEAD `8a33bf6`), S36–S37: zamknięcie z `/watch` w 2,3 s z `closeReady`; sprawdzenie slotu planu na drugim urządzeniu nie było możliwe (brak drugiego urządzenia), a trzeci strumień na koncie jest zakazany.

### DW-106: Odbiór epiki na UM760 ma sprawdzić ze słuchu, czy podgląd `/browse` po `unmute` słychać w krótkiej chwili przed zamknięciem.
origin: spec-deferred 377dd46cfe5e
location: src/MediaStation.Core/Orchestrator/Orchestrator.Stop.cs
source_spec: `tickets/epic-netflix-dpad/tickets/story-prepareclose-przechodzi-na-browse-przed-zamknieciem-plan.md`
severity: low
reason: `unmute` idzie przed `prepareClose` (AD-5), więc drzewo jest odciszone, gdy `/browse` się ładuje, około 2 s przed końcem procesu. Kontrola bez nadzoru tego nie słyszy.
status: done 2026-11-09
resolution: 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: plan odbioru `tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md`, przebieg 2 (UM760, HEAD `8a33bf6`), S37: użytkownik przy zamknięciu nic nie słyszał („Cisza, nic nie było słychać”). Zamknięte przez PO.

### DW-107: Margines zamknięcia z `/watch` jest wąski: sam pierwszy bajt serwera na `/browse` zajmuje 1,7-2,3 s z 3 s, więc wolniejsza sieć daje `closeResolved {timeout}` zamiast `ready`.
origin: spec-deferred ec9c847a85b9
location: src/MediaStation.Core/Orchestrator/Orchestrator.Close.cs; web/page/runtime/screen.ts
source_spec: `tickets/epic-netflix-dpad/tickets/story-prepareclose-przechodzi-na-browse-przed-zamknieciem-plan.md`
severity: low
reason: Pięć próbek, UM760: pierwszy bajt 1662-2315 ms. Dwa pełne przebiegi: `ready` po 2112 i 1964 ms. To dwie próbki z jednej maszyny i jednej sieci. Termin nie psuje zamknięcia: to ostrzeżenie i zwykły stop, ale przeglądarka może zginąć przed zatwierdzeniem nowego dokumentu, czyli bez zejścia z `/watch`, jak przed tym wpisem.
status: done 2026-11-09
resolution: 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: odrzucone: plan odbioru `tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md`, przebieg 2 (UM760, HEAD `8a33bf6`), S36 `closeResolved ready` po 2,3 s; termin nie psuje zamknięcia (AD-14, ostrzeżenie i zwykły stop).

### DW-108: `tools/check-browserhost-restart.ps1` uruchomiony z PowerShell 7 pada na `Get-FileHash`, bo Windows PowerShell dziedziczy `PSModulePath`, więc polecenie z planu nie odtwarza przebiegu bez czyszczenia
origin: spec-deferred 9838ee630973
location: tools/check-browserhost-restart.ps1
source_spec: `tickets/epic-netflix-dpad/tickets/story-prepareclose-przechodzi-na-browse-przed-zamknieciem-plan.md`
severity: low
reason: Problem istniał przed tym wpisem, a nie powstał przez niego. Przebieg z tego wpisu przeszedł dopiero z czystym `PSModulePath`, tak samo jak `tools/check-browserhost-reload.ps1`.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: sweep epiki 12.
owner: epic-netflix-stabilization, wpis 10 (Refactor sweep)
status: done 2026-11-10
resolution: 2026-11-10 (auto), budowa 12.10 (ran on UM760): już naprawione w `8d28305` (story 7.25): `tools/check-browserhost-restart.ps1` ustawia `PSModulePath` na wartości Machine i User zaraz po imporcie modułu. Kontrole, które dalej tego nie robią: DW-182.

### DW-109: Epic-osk ma rozstrzygnąć automatyczną klawiaturę na świeżym `/search?q=` bez OK, bo autofokus Netflixa po pierwszym `screen` daje prawdziwe `textFocus {active:true}`.
origin: spec-deferred 936b34a5b2f9
location: web/page/runtime/text-focus.ts; _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md
source_spec: `tickets/epic-netflix-dpad/tickets/story-strona-zgasza-textfocus-i-przyjmuje-osk-active-plan.md`
severity: medium
reason: Pole naprawdę ma wtedy fokus, a AD-6 zostawia je do pierwszej strzałki. EXPERIENCE podaje jako wyzwalacz OK na polu, a kryterium 1 epic-osk otwiera OSK na `textFocus`. Ta kolejność jest pokryta tylko testami; próbki na żywo miały autofokus przed pierwszym `screen`, bez faktu.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: pokryte przez R1 epic-osk.
Update 2026-11-13 (auto), budowa 8.3 (ran on UM760): Orchestrator otwiera OSK z `textFocus{active:true}` aplikacji `web` w `Foreground`, w trybie `app` i przy zamkniętej OSK (`OnPageTextFocus`, powód `textFocus`), bez Action; nie otwiera dla aplikacji spoza `Foreground`, przy już otwartej OSK ani dla innego typu niż `web`. Pomiar na żywo (autofokus po pierwszym `screen`) należy do 8.4 i do odbioru.
Update 2026-11-14 (auto), budowa 8.9 [ticket 8.9], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): oba porządki `focusin` względem pierwszego `screen` pokrywa Vitest (`web/page/drivers/netflix/text-focus.test.ts`: autofokus przed `screen` na `search` zdjęty przez `onScreen`, po `screen` jedno `true`, `focusin` przed `screen` i drugi po nim na `browse` to jedno `true` po `screen`; `web/page/runtime/text-focus.test.ts`: `hold` i `ready()`). Na żywo `tools/check-osk-netflix.ps1` (kroki 2, 6b, 7) widzi późny autofokus `/search?q=` jako `oskOpened` bez OK (powód `textFocus`). Pomiar na TV zostaje w odbiorze.
owner: epic-osk (R1, Decision 2026-11-06 (auto), inception)
status: done 2026-11-24
resolution: autofokus `/search?q=` otwiera OSK bez OK: Vitest i kroki 2, 6b, 7 `tools/check-osk-netflix.ps1`; pomiar na TV bez pokazu: epika przyjęta przez użytkownika 2026-11-23; odbiór rundy 3 przerwany przez użytkownika, części bez pokazu to ryzyko przyjęte przez niego
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte; autofokus `/search?q=` otwiera OSK bez OK: Vitest i kroki 2, 6b, 7 `tools/check-osk-netflix.ps1`; pomiar na TV bez pokazu: epika przyjęta przez użytkownika 2026-11-23; odbiór rundy 3 przerwany przez użytkownika, części bez pokazu to ryzyko przyjęte przez niego.

### DW-110: Epic-osk ma zmierzyć fokus okna: pole z fokusem, Home, powrót oraz przełączenie z zewnątrz, bo `focusin` w czasie ustalania foreground jest ignorowany i nie wraca.
origin: spec-deferred 9d32a588538b
location: src/MediaStation.Core/Orchestrator/Orchestrator.TextFocus.cs; web/page/runtime/text-focus.ts
source_spec: `tickets/epic-netflix-dpad/tickets/story-strona-zgasza-textfocus-i-przyjmuje-osk-active-plan.md`
severity: low
reason: `focusout` przy utracie fokusu przez okno i `focusin` przy powrocie to założenie z zachowania Chromium, niezmierzone w tym wpisie. Przy Alt+Tab aplikacja jest jeszcze w `Background`, więc `true` dostaje `ignored`, a strona go nie powtórzy, bo `sent` już jest `true`. Wtedy `HasTextFocus` to `false` przy polu z fokusem, a OK nic nie robi do wyjścia strzałką. Dziś pole z fokusem bez otwartej OSK jest rzadkie, bo zamknięcie OSK robi `blur`.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: pokryte przez R10 i wpis 9 epic-osk.
Update 2026-11-14 (auto), budowa 8.9 [ticket 8.9], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zbudowane według AD-7 („Pamięć faktu poza `Foreground`”). Orchestrator trzyma zbiór `_textFocusApps`: ostatni fakt każdej aplikacji `web` także w `Starting` i `Background`, bez komend i snapshotu; kasują go `PageSessionReady` i `NotRunning`, `Starting`, `Stopping`, `Failed`, a Home, powrót i przełączenie z zewnątrz już nie. Fakt `true` poza `Foreground` ustawia tylko bramkę `Keyboard`, OSK otwiera dopiero `true` zgłoszone w `Foreground` (DW-109); `false` z `Background` kasuje pamięć, więc pole zdjęte przez `osk{false}` (`blur()` z `onOskClosed`) nie wraca jako „z fokusem”. Pomiar Chromium (`tools/check-osk-netflix.ps1`, kroki 6c i 6d, Edge w `--kiosk`): przy utracie aktywacji okna pole dostaje `blur` i `focusout`, zostaje `document.activeElement`, a `document.hasFocus()` jest `false`; przy powrocie `focus` okna, potem `focus` i `focusin` pola, już z `hasFocus() true`. Zwykłe `focus()` pola w oknie bez aktywacji nie wywołuje żadnego zdarzenia fokusu do czasu aktywacji. Przy powrocie przełączeniem z zewnątrz `focusin` pola dochodzi do hosta jeszcze w `Background` (stan zmienia się na `Foreground` po aktywacji okna): dawniej `ignored`, teraz zapamiętane, powrót niczego nie otwiera, a przycisk Klawiatura (F2) otwiera OSK (`oskOpened`, powód `keyboard`, zero `oskWindowActivated`). Przy powrocie kafelkiem stan jest już `Foreground`, więc ten `focusin` to fakt z `Foreground` i otwiera OSK sam (DW-109). Home przy otwartej OSK: `blur` pola i `false` w `Background`, po powrocie F2 daje `noTextFocus`. Znana granica (AD-7): reconnect do tego samego dokumentu daje `PageSessionReady`, który kasuje pamięć, a strona faktu nie ponawia, więc pole wraca do bramki `Keyboard` dopiero z nowym faktem. Pole z fokusem poza `Foreground` kontrola tworzy przez `Emulation.setFocusEmulationEnabled` na własnym połączeniu CDP (kontrola, nie produkt; AD-1 bez zmian): strona zgłasza `true` w `Background`, host je zapamiętuje (`ignored: false`), powrót kafelkiem i przełączeniem z zewnątrz niczego nie otwiera, a F2 otwiera OSK (kod 0 kroku 6d, UM760). Pomiar na TV zostaje w odbiorze epiki. Wpis zostaje `open` [ticket 8.9, 2026-11-14 (auto)]: granica reconnectu do tego samego dokumentu (`PageSessionReady` kasuje fakt, a strona go nie ponawia) i pomiar na TV idą do odbioru epiki na UM760.
owner: epic-osk (R10, wpis 9)
status: done 2026-11-24
resolution: fakt pola po Home, powrocie i przełączeniu (8.9, AD-7 „Pamięć faktu poza `Foreground`”); granica reconnectu i pomiar na TV bez pokazu: epika przyjęta przez użytkownika 2026-11-23; odbiór rundy 3 przerwany przez użytkownika, części bez pokazu to ryzyko przyjęte przez niego
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte; fakt pola po Home, powrocie i przełączeniu (8.9, AD-7 „Pamięć faktu poza `Foreground`”); granica reconnectu i pomiar na TV bez pokazu: epika przyjęta przez użytkownika 2026-11-23; odbiór rundy 3 przerwany przez użytkownika, części bez pokazu to ryzyko przyjęte przez niego.

### DW-111: Odbiór J3 ma sprawdzić zamknięcie OSK zaraz po ostatniej literze, bo ring na starej karcie znika razem z nią, a bez kart wraca na pole.
origin: spec-deferred 11011c9440f3
location: web/page/drivers/netflix/driver.ts
source_spec: `tickets/epic-netflix-dpad/tickets/story-strona-zgasza-textfocus-i-przyjmuje-osk-active-plan.md`
severity: low
reason: `onOskClosed` bierze karty z tej chwili, a podmiana kart nie zmienia pary `name` + `root`, więc `onScreen` nie stawia ringu od nowa. Krok 11g2 zamyka nad wynikami już stojącymi, bez wpisywania tuż przed. Następny klawisz stawia ring.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: pokryte przez Deferred w Notes epic-osk.
owner: epic-osk (Deferred 2026-11-06 (auto), odbiór J3)
status: done 2026-11-24
resolution: zamknięcie OSK zaraz po ostatniej literze nie było pokazane w odbiorze: epika przyjęta przez użytkownika 2026-11-23; odbiór rundy 3 przerwany przez użytkownika, części bez pokazu to ryzyko przyjęte przez niego
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte; zamknięcie OSK zaraz po ostatniej literze nie było pokazane w odbiorze: epika przyjęta przez użytkownika 2026-11-23; odbiór rundy 3 przerwany przez użytkownika, części bez pokazu to ryzyko przyjęte przez niego.

### DW-112: Epic-osk ma dodać Command `SendPageOsk` i wysłać `osk{active:true}` jeszcze raz po `PageSessionReady`, gdy OSK jest otwarta.
origin: spec-deferred 9a7da351348c
location: _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
source_spec: `tickets/epic-netflix-dpad/tickets/story-strona-zgasza-textfocus-i-przyjmuje-osk-active-plan.md`
severity: low
reason: Host nie ma dziś wysyłki `osk`, a dowód na żywo dostarcza go własnym `Runtime.evaluate` kontroli. Nowy dokument przy otwartej OSK startuje bez zawieszenia ringu. Zapisane w AD-9, „Co zostaje dla epic-osk”.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: pokryte przez R10 epic-osk.
owner: epic-osk (R10)
status: done 2026-11-14
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: wpis 8.4 dostał wymagane pole `adoptionPending` w `SendPageOsk` z testem kontraktu wszystkich rekordów `SendPage*` (AD-14, `de7a47c`), a wpis 8.8 wysyła `osk{active:true}` po `PageSessionReady` z polem ustawionym jawnie.
Update 2026-11-13 (auto), budowa 8.4 [ticket 8.4], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): część pierwsza zrobiona. `SendPageOsk(cmdId, appId, active, adoptionPending)` jest rekordem Core ze schematem i typem TS; Orchestrator dokłada go do `ShowOsk` i `HideOsk` z celem `web` (także Home i siatka wyjścia), host dostarcza `osk{active}` i loguje `pageOskDelivered` / `pageOskDropped` według AD-14, a test kontraktu obejmuje `adoptionPending` we wszystkich pięciu rekordach `SendPage*`. Żywo: `tools/check-osk-netflix.ps1` i krok 11 `check-netflix-dpad.ps1` (11g2 czyta `osk{active}` z logu produktu). Część druga (`osk{active:true}` po `PageSessionReady`) zostaje we wpisie 8.8; status zostaje `open` do niej.
Update 2026-11-14 (auto), budowa 8.8 [ticket 8.8], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): część druga zrobiona. `OnPageSessionReady` dokłada `SendPageOsk{active:true, adoptionPending}` dla aplikacji `web` w `Foreground` z otwartą OSK (flaga zdjęta przez `PageSessionReady`, więc `false`), a OSK zostaje otwarta; zamknięta OSK i `Background` niczego nie dostają (`OrchestratorOskClosingTests`). Żywa kontrola `tools/check-osk-netflix.ps1`, krok 6b: ten sam adres otwarty ponownie przy otwartej OSK daje drugie `pageOskDelivered {active: true}`, OSK zostaje otwarta i widoczna; `false` ze starego dokumentu nie dotarł (zamknięcia `textFocusLost` nie było), a nowy dokument nie miał pola z fokusem, więc zostało ono nieweryfikowane (przyjęte w AD-8, OSK zostaje do Back).
Update 2026-11-14 (auto), budowa 8.8 [ticket 8.8], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte. Obie części zrobione (część pierwsza w 8.4). Kontrola `tools/check-osk-netflix.ps1`, krok 6b, przebieg końcowy: reload przy otwartej OSK dał drugie `pageOskDelivered {active: true}` (`oskActiveDelivered` 1), OSK została otwarta i widoczna, a gdy autofokus Netflixa nie przyszedł, kontrola sama ustawia fokus w polu i mierzy `input-active` bez ringu.

### DW-113: Krok logowania `tools/check-netflix-dpad.ps1` raz przerwał przebieg, bo po wyczyszczeniu ciasteczek Netflix pokazał bramkę profili zamiast logowania.
origin: spec-deferred 8b49feb34754
location: tools/check-netflix-dpad.ps1
source_spec: `tickets/epic-netflix-dpad/tickets/story-strona-zgasza-textfocus-i-przyjmuje-osk-active-plan.md`
severity: low
reason: Przebieg `netflix-dpad-evidence-20261101-115628`: `pageHello` bez `screen`, po 8 s nowy dokument i `pageScreen profiles`, więc `run aborted: login: no pageScreen error within 25 s`. Następny przebieg `120708` na tym samym kodzie przeszedł ten krok. Przyczyna po stronie Netflixa jest wnioskiem z logu, a nie pomiarem.
Update 2026-11-08 (story 7.35, ran on UM760): third occurrence in `netflix-dpad-evidence-20261108-025419` (first run on the final code of 7.35): after `Network.clearBrowserCookies` two new documents, the second with `pageScreen profiles` at 02:58:52, so `[17] run aborted: login: no pageScreen error within 25 s`; steps 1-16 without problems. Also in `20261101-072538`. 3 of 96 evidence folders. 7.35 does not touch screen recognition or step 17.
Update 2026-11-08 (story 7.39, ran on UM760): 4 z 72 przebiegów (ze 103 folderów dowodów), które doszły do logowania (`20261101-072538`, `20261101-115628`, `20261108-025419`, `20261108-034228`), dostały `login-screens` `["profiles"]`: po wyczyszczeniu dwa nowe dokumenty, drugi z `pageScreen profiles` 2,2–8 s później, przed 10-sekundowym terminem `error`. Krok 17 traktuje teraz `profiles` jak stan (`Invoke-LoginStep` w tools/check-netflix-dpad/steps-16-17-home-restart.ps1): jedno ponowne wyczyszczenie i /browse; potem `error` sprawdza stronę logowania jak dotąd (`profiles-then-error`), drugi `profiles` to luka z powodem (`loginGap`, osobna linia werdyktu, kod 2 bez problemów, jak `noGate`), inny ekran to problem, a żadna droga nie przerywa przebiegu. Droga jest w rekordzie `login-path` i w `summary.results.loginPath`; tools/check-dpad-login-step.ps1 sprawdza każdą drogę bez Netflixa.
status: done 2026-11-08

### DW-114: Zablokowana nawigacja w głównej ramce zostawia `ShellOutbox` w stanie „bez `ready`”, więc shell przestaje przyjmować Actions do restartu.
origin: spec-deferred 53907a74c06e
location: src/MediaStation.App/Shell/ShellBridge.cs; src/MediaStation.App/Shell/ShellWindow.xaml.cs
source_spec: `tickets/epic-netflix-dpad/tickets/story-kafelek-w-tle-pokazuje-tytu-wstrzymanej-tresci-plan.md`
severity: medium
reason: `ShellBridge.Attach` woła `MarkNavigated` przy każdym `NavigationStarting`, bez patrzenia na `args.Cancel` z `ShellWindow`, a `connectBridge` wysyła `ready` raz, więc strona, która została, nie zgłosi go drugi raz. Wniosek z czytania kodu w `bmad-review` DW-35, nie odtworzono na żywo. Wyzwalaczem może być plik upuszczony na okno; odbiór epiki 4 miał 0× `navigationBlocked`. Test `ShellOutboxTests` sprawdza sam `MarkNavigated`, a nie to podłączenie.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: Deferred w Notes epic-deploy-resilience; nie Netflix.
Update 2026-11-25 (auto), Dev 11.4, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zbudowane w commicie c9cbb6d (gałąź `ticket/11.4-odpornosc-shella-pod-supervise-shelloutbox-po`): `ShellBridge.OnNavigationStarting` rozstrzyga nawigację i woła `MarkNavigated` tylko dla przepuszczonej głównej ramki, `ShellWindow` ma jeden handler na zdarzenie; testy `ShellBridgeTests` (fake `IShellView`) i test źródła `ShellWindow`; `dotnet test MediaStation.slnx` 4528 zielone, 0 czerwonych (1 pominięty, jak przed zmianą); kontrole na żywo `tools/check-supervise.ps1` w etapie E2E; zablokowanej nawigacji nie da się wywołać na żywo bez myszy, więc ta gałąź ma tylko testy; `status` zostaje `open` do werdyktu E2E.
owner: epic-deploy-resilience (odporność shella)
status: done 2026-11-29
resolution: zbudowane w 11.4 (scalenie `7f78cda4`), E2E 11.4 `pass` (`tools/check-supervise.ps1 -Netflix`, VERDICT PASS, 2026-11-25); status nie był przestawiony po E2E (retro epic-deploy-resilience, P7)
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte; zbudowane w 11.4 (scalenie `7f78cda4`), E2E 11.4 `pass` (`tools/check-supervise.ps1 -Netflix`, VERDICT PASS, 2026-11-25); status nie był przestawiony po E2E (retro epic-deploy-resilience, P7).

### DW-115: Padnięcie procesu WebView2 shella tylko loguje `webViewProcessFailed`: okno zostaje puste, bez `Reload` i bez wyjścia z kodem awarii dla `--supervise`.
origin: spec-deferred 7e2c94a518f4
location: src/MediaStation.App/Shell/ShellWindow.xaml.cs
source_spec: `tickets/epic-netflix-dpad/tickets/story-kafelek-w-tle-pokazuje-tytu-wstrzymanej-tresci-plan.md`
severity: medium
reason: `OnProcessFailed` nie ma innego skutku, a w `src/MediaStation.App` nie ma żadnego `Reload()`. Wniosek z czytania kodu w `bmad-review` DW-35, bez przebiegu; odbiór epiki 4 miał 0× `webViewProcessFailed`.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: Deferred w Notes epic-deploy-resilience.
Update 2026-11-25 (auto), Dev 11.4, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zbudowane w commicie c9cbb6d: `ExitCode.ShellProcessFailed = 11`, polityka `ShellRecovery` (renderer: `Reload`, drugi w 60 s: wyjście; przeglądarka WebView2: wyjście; inne rodzaje: nic), `webViewProcessFailed` na `warn` z `action`, `shellFailed` i `Shutdown(11)` bez okna; `SupervisorBackoff.ShouldRestart(11)` = `true`; testy `ShellRecoveryTests`, `ExitCodeTests`, `SupervisorBackoffTests`; `dotnet test MediaStation.slnx` 4528 zielone, 0 czerwonych (1 pominięty, jak przed zmianą); kontrole na żywo `tools/check-supervise.ps1` w etapie E2E (nowe biegi R w kroku 7); `status` zostaje `open` do werdyktu E2E.
owner: epic-deploy-resilience (`--supervise` i kod awarii)
status: done 2026-11-29
resolution: zbudowane w 11.4 (scalenie `7f78cda4`, `ExitCode.ShellProcessFailed = 11`, `ShellRecovery`), E2E 11.4 `pass` (`tools/check-supervise.ps1 -Netflix`, biegi R, VERDICT PASS, 2026-11-25); status nie był przestawiony po E2E (retro epic-deploy-resilience, P7)
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte; zbudowane w 11.4 (scalenie `7f78cda4`, `ExitCode.ShellProcessFailed = 11`, `ShellRecovery`), E2E 11.4 `pass` (`tools/check-supervise.ps1 -Netflix`, biegi R, VERDICT PASS, 2026-11-25); status nie był przestawiony po E2E (retro epic-deploy-resilience, P7).

### DW-116: Most shella ma luki w dowodach i obsłudze błędów: `Flush` bez obsługi wyjątku wysyłki, `snapshotPublished` przy `_webView == null`, `ready` bez wpisu, a nieudane załadowanie shella tylko loguje przy
origin: spec-deferred 923e796e70fc
location: src/MediaStation.App/Shell/ShellBridge.cs; src/MediaStation.App/Shell/ShellWindow.xaml.cs
source_spec: `tickets/epic-netflix-dpad/tickets/story-kafelek-w-tle-pokazuje-tytu-wstrzymanej-tresci-plan.md`
severity: low
reason: `bmad-review` DW-35, znaleziska 3-5 w Implementation Notes tego planu. Czy martwy WebView2 rzuca z `PostWebMessageAsJson`, nie sprawdzono.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: Deferred w Notes epic-deploy-resilience.
Update 2026-11-25 (auto), Dev 11.4, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zbudowane w commicie c9cbb6d: `TrySend` łapie `COMException` i `InvalidOperationException` (`shellSendFailed`, reszta kolejki idzie dalej), `snapshotPublished` tylko po udanej wysyłce i nie bez widoku, `shellReady {rev}`, nieudane załadowanie dokumentu shella: przed pierwszym sukcesem ścieżka startu (kod 5), po nim `shellFailed {loadFailed}` (kod 11); `ShellNavigationPolicy.IsLoaded` liczy odpowiedź HTTP >= 400 jako nieudane załadowanie; testy `ShellBridgeTests`, `ShellRecoveryTests`; `dotnet test MediaStation.slnx` 4528 zielone, 0 czerwonych (1 pominięty, jak przed zmianą); kontrole na żywo `tools/check-supervise.ps1` w etapie E2E (bieg L w kroku 9); `status` zostaje `open` do werdyktu E2E.
Update 2026-11-25 (auto), Dev 11.4 #2, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): poprawka w commicie 24c1d56 po `fail` E2E próby 1: `snapshotPublished` nie był logowany dla pierwszego snapshotu (publikacja przed `Attach`), więc kontrole nie widziały ekranu głównego; teraz snapshot odesłany na `ready` jest też logowany jako `snapshotPublished` (po udanej wysyłce, bez widoku nic); `dotnet test` 4529 zielone; `tools/check-supervise.ps1` i `tools/check-install.ps1` `VERDICT PASS` na żywo; `status` zostaje `open` do werdyktu E2E.
owner: epic-deploy-resilience (odporność shella)
status: done 2026-11-29
resolution: zbudowane w 11.4 i 11.4 #2 (scalenie `7f78cda4`), E2E 11.4 `pass` (VERDICT PASS, 2026-11-25); status nie był przestawiony po E2E (retro epic-deploy-resilience, P7)
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte; zbudowane w 11.4 i 11.4 #2 (scalenie `7f78cda4`), E2E 11.4 `pass` (VERDICT PASS, 2026-11-25); status nie był przestawiony po E2E (retro epic-deploy-resilience, P7).

### DW-117: `tokens.css` to w ponad 80% style komponentów, ma ok. 60 wartości wpisanych na stałe i nic nie porównuje go z frontmatterem `DESIGN.md`; `.tile__name` nie ma ucięcia długiego tytułu z `apps.json`.
origin: spec-deferred 2290432cd269
location: web/shell/src/tokens.css
source_spec: `tickets/epic-netflix-dpad/tickets/story-kafelek-w-tle-pokazuje-tytu-wstrzymanej-tresci-plan.md`
severity: low
reason: `bmad-review` DW-35, znaleziska 6-8 i 14 w Implementation Notes tego planu. Ryzyko dotyczy struktury; układ strony głównej działa.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: sweep epiki 12.
owner: epic-netflix-stabilization, wpis 10 (Refactor sweep)
status: done 2026-11-10
resolution: 2026-11-10 (auto), budowa 12.10 (ran on UM760): `web/shell/src/tokens.test.ts` (nowy) porównuje frontmatter `DESIGN.md` (czytnik podzbioru YAML z wcięciami, CRLF, odwołania `{a.b}`) z custom properties `:root` w `web/shell/src/tokens.css` przez jawną tablicę: 18 kolorów, 22 tokeny typografii (`size`/`weight`/`line`/`tracking`), 13 odstępów i pozycji układu (z `--header-separator-gap` = `spacing.7`), 10 tokenów komponentów (`--tile-radius`, kafelek, cienie `elevation-*`, zakładka, logo, avatar) oraz `--tab-padding-x` i `--font-family` (zawiera `Roboto Flex`); normalizacja wielkości liter hex, spacji i zer w `rgba`. `.tile__name` ucina długi tytuł z `apps.json` (`min-width: 0`, `overflow: hidden`, `white-space: nowrap`, `text-overflow: ellipsis`), asercja `rule('.tile__name')` w `Tile.test.tsx`. Podział pliku na tokeny i style komponentów niepodjęty (powód w Implementation Notes planu 12.10). `npm test` zielone (51 plików, 1939 testów); zrzut bezgłowego Edge z `tokens.css` i dwoma kafelkami o długich nazwach: obie w jednej linii z wielokropkiem (`%LOCALAPPDATA%\MediaStation\logs\tile-name-ellipsis-20261110.png`, poza repo). Ok. 60 wartości wpisanych na stałe w stylach komponentów zostaje bez porównania (wartości `components.*` bez osobnej custom property, bez objawu).

### DW-118: Po wyjściu z `/watch` w tym samym dokumencie na `/browse` z podglądem `<video>` kafelek mówi „W tle · <tytuł>, wstrzymane”, choć nic nie jest wstrzymane.
origin: spec-deferred 4d147db29478
location: src/MediaStation.Core/Orchestrator/Orchestrator.Leave.cs, `OnPauseAnswered`; web/page/runtime/pause.ts
source_spec: `tickets/epic-netflix-dpad/tickets/story-kafelek-w-tle-pokazuje-tytu-wstrzymanej-tresci-plan.md`
severity: medium
reason: Końcowy `paused` niesie ten sam tytuł, a `pauseResult` przy podglądzie ma pozycję (`web/page/runtime/pause.ts:3,:101`), więc żaden z dwóch sygnałów kasowania nie zachodzi. Wniosek z czytania kodu, nie wywołano tego na żywo; częstość zależy od tego, czy `/browse` ma podgląd. Ticket definiuje pole jako tytuł ostatniego faktu, a poprawka wymaga nowego sygnału: przekazania `screen` do Orchestratora, czego AD-7 dziś nie przewiduje, więc to decyzja użytkownika przy odbiorze. Sprawdzenie: `/watch`, Back, Home na UM760.
status: done 2026-11-06
resolution: ticket 7.29, decyzja użytkownika z 2026-11-05 bez sygnału `screen`. W usłudze z `holdsPause` `pause()` poza adresem odtwarzania (`holdsPause` daje `false`) odpowiada `position: null` (`web/page/runtime/pause.ts`), więc `OnPauseAnswered` kasuje tytuł tą samą drogą co bez `<video>`; `paused`, zatrzymanie podglądu i trzymanie bez zmian, runtime bez `holdsPause` jak dotąd. AD-7 ma to zdanie, a ograniczenie zniknęło z punktu „Tytuł na kafelku”. Testy: `pause.test.ts` (pozycja poza adresem, brak `holdsPause`), `watch-keys.test.ts` (prawdziwy driver na `/browse` z podglądem), C# `OrchestratorPlaybackTests` bez zmian. Żywo (ran on UM760): nowy krok 9c2 `tools/check-netflix-pause.ps1` czyta kafelek z Shella przez CDP (port 9236 z `WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS`, same wartości logiczne): w jednym dokumencie Home na `/watch` daje tytuł na kafelku, a Back i Home na `/browse` z podglądem dają „W tle · wstrzymane” bez `.tile__title`; kod 0, `browseTitleRan: true` (dowody `netflix-pause-evidence-20261106-025242`), a z dawnym `pause.ts` kod 1 z tytułem na kafelku (`20261106-025843`). Krok 3 tej kontroli nie miał faktu z tytułem, bo na `/watch` otwartym adresem `playbackInfo` daje `null` (osobny wpis z planu 7.29). Wejście na `/watch` przez kartę albo modal pilotem zostaje w odbiorze epiki na UM760.

### DW-119: Home tuż po starcie dokumentu daje `pauseResolved {timeout}`, bo strona odpowiada na `pause` po terminie 500 ms.
origin: spec-deferred deb3ee607685
location: tools/check-netflix-pause.ps1, krok 9c
source_spec: `tickets/epic-netflix-dpad/tickets/story-kafelek-w-tle-pokazuje-tytu-wstrzymanej-tresci-plan.md`
severity: low
reason: Przebieg `netflix-pause-evidence-20261101-123834`, krok 9c: Home 2,7 s po `pageHello`, `pagePauseResult` 1,09 s po Home. Jedna próbka. Shell nie czeka na stronę (AD-14), więc skutkiem jest tylko wpis w logu, a krok 9c ma teraz 3 s przerwy jak 9d, co ten przypadek ukrywa w kontroli.
status: done 2026-11-09
resolution: 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: odrzucone: skutkiem jest tylko wpis w logu, bo shell nie czeka na stronę (AD-14); jedna próbka z 2026-11-01, odbiór bez takiego wpisu.

### DW-120: Trzy kontrole robią zrzuty bez świadomości DPI, więc na ekranie 200% mogą zapisać tylko ćwiartkę ekranu.
origin: spec-deferred abe4a8336905
location: tools/check-browserhost-errors.ps1; tools/check-browserhost-tracer.ps1; tools/check-moonlight-return.ps1
source_spec: `tickets/epic-netflix-dpad/tickets/story-kafelek-w-tle-pokazuje-tytu-wstrzymanej-tresci-plan.md`
severity: low
reason: `tools/check-browserhost-errors.ps1`, `check-browserhost-tracer.ps1` i `check-moonlight-return.ps1` wołają `CopyFromScreen` bez `SetProcessDPIAware` i `SetThreadDpiAwarenessContext` (grep). Skutek zmierzono tylko w `check-netflix-pause.ps1`; tych trzech nie uruchamiano.
status: done 2026-11-06
resolution: ticket 7.30: errors and tracer take `Save-Evidence` from `tools/MediaStation.Checks.psm1` (DPI context -4 around the capture, restored in `finally`); check-moonlight-return.ps1 keeps its own window capture, which 7.25 already wrapped in the same DPI context. Ran on UM760 2026-11-06: `tools/check-checks-module.ps1` exit 0, the module's screenshot 3840x2160 at 200%. Live on UM760 2026-11-06 after a Release publish: check-netflix-dpad exit 0 (netflix-dpad-evidence-20261106-045323, every PNG 3840x2160), check-browserhost-tracer -CdpPort 9230 exit 0 (browserhost-tracer-evidence-20261106-050846, re-entry-3.png 3840x2160), check-browserhost-adopt -CdpPort 9230 exit 0 (browserhost-adopt-evidence-20261106-050936), check-home-s10 -InjectHome -Targets shell-hung exit 0 (check-home-s10-20261106-050742.log); check-smoke live part not applicable (port 9222 held by another app; offline steps pass, smoke-evidence-20261106-045929).

### DW-121: Bramka quality w --smoke patrzy tylko na videoHeight >= 1080, więc tytuł panoramiczny przycięty do ok. 1920x800 mógłby dać resolutionTooLow.
origin: spec-deferred c03a5b000356
location: src/MediaStation.Core/Smoke/SmokeFlow.cs (CheckWatching, MinHeight)
source_spec: `tickets/epic-netflix-dpad/tickets/story-smoke-netflix-przechodzi-profil-odtwarzanie-pauze-i-back-plan.md`
reason: Niesprawdzone. Rozstrzyga pomiar videoWidth/videoHeight tytułu 2.39:1 na Netflixie w Edge na UM760 (czy Netflix koduje pasy w obrazie, czy tnie kadr). PageMedia nie ma width.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: S13 odbioru epiki 7 miał 1080 na tytule 16:9; bramka jakości panoramy idzie z kodami wyjścia smoke (Deferred w Notes epic-deploy-resilience).
owner: epic-deploy-resilience (Smoke, osobne kody wyjścia)
Update 2026-11-25 (auto), ticket 11.8: bramka `quality` przechodzi przy `height >= 1080` albo `width >= 1920`; `PageMedia` ma opcjonalne `width` (`videoWidth`), a stary PageRuntime zostaje przy samej wysokości. Panorama 1920x800 przechodzi, 1280x720 i 1280x534 nie (`SmokeFlowTests.Resilience`). Czy Netflix koduje pasy w obrazie, nadal nie jest zmierzone: żywy tytuł 2.39:1 to best-effort i zbiorczy odbiór na UM760.
status: closed

### DW-122: The AGENTS.md foreground.lock line still describes the pause-measure task, which entry 24 removed.
origin: spec-deferred 5879cb037afd
location: AGENTS.md:16
source_spec: `tickets/epic-netflix-dpad/tickets/story-wynik-pomiaru-pauzy-i-fixture-y-nowych-ekranow-bedu-plan.md`
severity: low
reason: The line starts "While the scheduled task MediaStation-PauseMeasure exists", and the task is gone (Get-ScheduledTask returns nothing, ran on UM760, 2026-11-05), so every later agent reads a rule that cannot apply. Removing the line or marking the measurement finished edits an agent-context file, so it belongs to the sweep together with DW-64.
status: done 2026-11-09
resolution: 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: AGENTS.md mówi dziś, że pomiar nie jest zaplanowany od 2026-11-05 (7.24 wyrejestrowało zadanie), a reguły blokady obowiązują, gdy zostanie zainstalowany ponownie; zamknięte przez PO.

### DW-123: The multi-hour pause is unmeasured mid-episode, with minutes of playback after the resume, and with the display off.
origin: spec-deferred 4d17b48cfed2
location: tools/pause-measure.ps1 (results-full.jsonl, 2026-10-30)
source_spec: `tickets/epic-netflix-dpad/tickets/story-wynik-pomiaru-pauzy-i-fixture-y-nowych-ekranow-bedu-plan.md`
reason: Both variants of results-full.jsonl paused at about 946 s of a 978.6 s episode, so after the 4 h hold the episode played only about 33 s before it ended, and the +90 s sample saw the end of the episode, not steady playback. The runner sets ES_DISPLAY_REQUIRED (tools/pause-measure.ps1:98), so a hold with the TV or monitor off was never measured. Settled by a multi-hour pause mid-episode on UM760, with the screen allowed to turn off, followed by several minutes of playback after OK (epic acceptance).
status: done 2026-11-09
resolution: 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: odrzucone: użytkownik pominął pauzę ≥ 2 h w odbiorze (plan odbioru `tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md`, przebieg 2 (UM760, HEAD `8a33bf6`), S40–S41, „Pomijamy S40–S41 jako nie dotyczy”); pomiar wpisu 24 (240 i 252 min) zostaje dowodem R12.

### DW-124: The rewritten AGENTS.md foreground.lock bullet no longer tells an agent outright that a live browser check waits for the lock, and it is one ~130-word bullet.
origin: spec-deferred 2d8ed3366a3b
location: AGENTS.md:16
source_spec: `tickets/epic-netflix-dpad/tickets/story-refactor-sweep-plan.md`
severity: low
reason: The old bullet said "a live browser check waits until ... foreground.lock is gone or names a dead pid". The new one describes the lock and the scripted checks' Wait-ForegroundLock, but a hand-run browser session has no explicit wait rule any more. The rule is dormant while MediaStation-PauseMeasure is not installed (Get-ScheduledTask returns nothing, 2026-11-05). The fix edits an agent-context file, so it is deferred.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: reguła blokady w AGENTS.md należy do `bmad-project-context`; ta sesja nie zmienia AGENTS.md.
owner: `bmad-project-context` (retro epic-netflix-dpad A13)
status: open

### DW-125: The AGENTS.md foreground.lock bullet misdescribes two lock cases: check-smoke.ps1 marks the step not applicable rather than stopping as could-not-run, and an unparsable lock file older than 5 s counts
origin: spec-deferred c8dcfadd44c9
location: AGENTS.md:16
source_spec: `tickets/epic-netflix-dpad/tickets/story-refactor-sweep-plan.md`
severity: low
reason: tools/check-smoke.ps1:278-291 Get-LiveBlocker returns a blocker string at the deadline, and the callers (L506, L543) turn it into a notApplicable step. tools/pause-measure.ps1:371-375 Get-ForegroundLockState returns 'dead' for a file without JSON that is older than 5 s, a fourth free case the bullet leaves out; the checks treat such a file as held until -LockWaitMinutes runs out. The fix edits an agent-context file, so it is deferred.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: część o pliku nieczytelnym starszym niż 5 s jest już w AGENTS.md; zostaje przypadek `check-smoke.ps1` (nie dotyczy zamiast could-not-run, `Get-LiveBlocker`).
owner: `bmad-project-context` (retro epic-netflix-dpad A13)
status: open

### DW-126: In one of 66 live runs of tools/check-netflix-dpad.ps1, step 13a let one keydown reach the page (OK on a card, then the Back key of input.json 400 ms later), so the hook did not swallow that key.
origin: spec-deferred 6034a3f6d613
location: tools/check-netflix-dpad.ps1, step 13a (Assert-PageSilent before-back-title); product key hook
source_spec: `tickets/epic-netflix-dpad/tickets/story-kod-wyjscia-kontroli-d-pada-znow-jest-bramka-regresji-z-jawn-plan.md`
reason: Ran on UM760 2026-11-05, evidence netflix-dpad-evidence-20261105-221850: `[13] before-back-title: the page saw keydown x1`, exit 1. The step logged `injected ok on the card` at 22:26:19.274, `injected back, back-modal` at 22:26:19.682, then the problem at 22:26:21.868. None of the 65 other evidence folders has a "saw keydown" problem. The next two runs on the same code (20261105-222838 with -BreakStep 8, 20261105-223857) had no step-13 problem. This change touches only tools/, so the stray key comes from the product or the environment. It is not reproduced; a repeat of the run would settle the frequency.
Update 2026-11-08 (story 7.35, ran on UM760): 1 of 92 evidence folders up to the planning of 7.35, 0 in its 7 runs (netflix-dpad-evidence-20261108-010439, -010924, -011404 and, on the final code, -025419, -025959, -030445, -030931), so 1 of 99. Since 7.35 the recorder notes each counted keydown (`msKeys`: the key's name from the navigation list of raw-keys.ts or `other`, `isTrusted`, target a text field), and Assert-PageSilent puts the breakdown into the problem (`[Escape x1; trusted 1; field 0]`) and a `page-keys` record, so the next occurrence names its key and source.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: odbiór epiki 7, S3: 3 przebiegi bez problemu `saw keydown`.
Update 2026-11-10 (auto), budowa 12.8: przebieg `tools/check-netflix-dpad.ps1` na UM760 (`netflix-dpad-evidence-20261110-082434`, kod 0, `VERDICT PASS`): brak problemu `saw keydown` (`final: keydown 0`).
Update 2026-11-10 (auto), budowa 12.9: dwa przebiegi `tools/check-netflix-dpad.ps1` na UM760 (`netflix-dpad-evidence-20261110-092133` i `-095720`, oba kod 0, `VERDICT PASS`, `problems []`, `excluded []`): brak problemu `saw keydown` (`final: keydown 0`).
Update 2026-11-11 (auto), budowa 12.14: przebieg `tools/check-netflix-dpad.ps1` na UM760 (`netflix-dpad-evidence-20261111-012606`, kod 0, `VERDICT PASS`, `problems []`, `excluded []`): brak problemu `saw keydown` (`final: keydown 0`).
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: odbiór na UM760 nie uruchamiał kontroli D-pada (decyzja planu), a 6 przebiegów epiki 12 dało kod 0 bez objawu. Obserwacja przechodzi do epic-osk, która zmienia driver i uruchamia tę kontrolę jako bramkę regresji.
owner: initiative-headless-tests
status: open
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: w epic-osk bramka regresji w `verify` wpisów 8.4, 8.9 (gdy zmiana dotyka `web/page`), 8.12 i sweepu 8.11: `tools/check-netflix-dpad.ps1` kończy się kodem 0 albo ma nie dotyczy z powodem, a plan notuje, czy ten objaw wrócił, i dopisuje tu `Update` (Decision w Notes `epic-osk.md` z tą datą).
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-netflix-player` (był: epic-osk (obserwacja kontroli D-pada: wpisy, które uruchamiają `tools/check-netflix-dpad.ps1`, sprawdzają w dowodzie, cz); obserwacje kontroli D-pada i pauzy oraz żywe pomiary na koncie Netflixa przy pracy nad `web/page` i odtwarzaczem.
Update 2026-11-27 (auto), Sofia, inception epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): bez biletu: obserwacja; każdy wpis epiki, który uruchamia `tools/check-netflix-dpad.ps1`, sprawdza w dowodzie, czy objaw wrócił, i dopisuje tu `Update`.
Update 2026-11-29 (auto), Dev 13.15 [ticket 13.15], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): To obserwacja `tools/check-netflix-dpad.ps1`. Sweep 13.15 tego nie sprawdza: live checks off by user decision 2026-11-29. Wpis nie ma kodu do zmiany. Nowy właściciel: zbiorczy odbiór na UM760 (zmieni go zamknięcie epiki przez Sofię). Zamyka wpis: przebieg tej kontroli bez `saw keydown`.
Update 2026-11-29 (auto), Sofia, zamknięcie epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-netflix-player); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-127: The AGENTS.md rule on known red steps still gives "step 5 of tools/check-netflix-dpad.ps1, DW-96" as its example of a step named in the plan. The exclusion now lives in the script's `$ExcludedSteps`
origin: spec-deferred e86528cf575d
location: AGENTS.md:16
source_spec: `tickets/epic-netflix-dpad/tickets/story-kod-wyjscia-kontroli-d-pada-znow-jest-bramka-regresji-z-jawn-plan.md`
severity: low
reason: AGENTS.md:16, the "Acceptance and verification" bullet: "A live check (`tools/check-*`) with a known red step is excluded from its verdict explicitly: name the step and its DW entry in the plan (e.g. step 5 of `tools/check-netflix-dpad.ps1`, DW-96) ...". Since 7.26, tools/check-netflix-dpad.ps1 holds the one list `$ExcludedSteps` with steps 5, 6 and 7 under DW-94, and DW-96 has status done. An agent that follows the bullet cites a closed DW and step 5 only, and may name the exclusion only in its plan instead of in the list. No open DW entry covers this bullet; DW-122, DW-124 and DW-125 cover the foreground.lock bullet. Found by blind-hunter and intent-alignment in the follow-up review of 7.26 (2026-11-06). The fix edits an agent-context file, so it is deferred.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: bez zmian od retro.
Update 2026-12-05 (auto), Plan 3.16, ran on ALDER (B760 Pro RS/D4, Windows 11 Home): od 3.16 listy w skrypcie nie ma; znany czerwony krok to pole `excluded` pozycji `check-netflix-dpad#<krok>` w `tools/coverage-map.json` (AD-22), a check czyta je na starcie. Przykład w AGENTS.md (krok 5, DW-96) dalej cytuje zamknięty wpis; regułę zmienia epic-zywy-bieg-raz-na-epike (AD-22, Done when 7 epiki mapy).
owner: `bmad-project-context` (retro epic-netflix-dpad A13)
status: open

### DW-128: Steps 5 and 6 of tools/check-netflix-dpad.ps1 measure ring moves by DOM distance and element identity, which Netflix's one-cycle re-base of a circular short row breaks, so they report problems while
origin: spec-deferred d3fb54db2173
location: tools/check-netflix-dpad.ps1, $StateTemplate distance, fromLast, fromMark, inMarkedPage, isMark; steps 5-6
source_spec: `tickets/epic-netflix-dpad/tickets/story-ring-na-rzedzie-progress-card-zostaje-na-ekranie-przy-krokac-plan.md`
severity: medium
reason: Ran on UM760 2026-11-06, scratch copy of the check targeting the account's 8-title `progress-card` row (carousel-row-section-2), final 7.27 code, evidence netflix-dpad-evidence-20261106-010158: the ring was on screen at right-settled, left-settled and after the held arrow, and modal-closed passed, but the run reported `right-settled: moved by itself, -8 cards`, `still on the first page`, `left-2: moved 7 cards`, `held arrow: moved after 500 ms, -8`, `still on the marked card`, `0 cards further`. -8 is one cycle of 8 titles; a probe showed the re-base keeps titles (`href`) but not elements. The real check targets row 0 (a long row today) and passed (20261106-011155), but if the account makes that row the first one with a right button again (as on 2026-11-01), steps 5-6 exit 1. A title-aware distance (same `href` = same card) changes what the check proves, so it needs a decision.
status: done 2026-11-08
resolution: story 7.35 (`tickets/epic-netflix-dpad/tickets/story-kontrola-d-pada-przechodzi-trzy-razy-z-rzedu-rzadkie-problem-plan.md`, decision of Sofia 2026-11-07, auto): steps 5 and 6 count ring moves by title on the page (`titleStep`, `titleWalk`, `onMarkTitle`, `walkBroken` from the title walk of `$MarkTemplate`), the DOM fields stay as evidence; `web/page/drivers/netflix/check-title-walk.test.ts` runs both templates in jsdom (re-drawn row, circular 8-title row re-based by a cycle, broken walk). Ran on UM760 2026-11-08: in all 3 runs (netflix-dpad-evidence-20261108-010439, -010924, -011404, code before the build's review patches) Netflix swapped the row's elements between left-5 and left-6 (cards 211 -> 207) and left-settled had `inMarkedPage` false, the old red, while the title walk gave `titleWalk` 0 and `onMarkTitle` true; each run exit 0. The 3 runs on the build's final code (-025959, -030445, -030931) and the independent review's run (see the plan, Independent review) also exit 0. The product half, for the S3 rerun-1 redraw (netflix-dpad-evidence-20261106-222235, cards 289 -> 81, ring lost), is the engine fix `FocusRow.identity` and `FocusEngine.recover`, called in the driver's onTick and onAction; since the independent review it also covers a ring the driver put back with `set` (return from a modal, `followTwin`, the remembered card), because those calls pass the rows. "The same row" is the row at the same index among the rows with `identity` (DW-151). It is proven by web/page/drivers/netflix/focus-rerender.test.ts and web/page/runtime/focus.test.ts only, not reproduced live.

### DW-129: Step 11 of tools/check-netflix-dpad.ps1 sometimes finds the search field focused 3 s after the first pageScreen of a fresh /search document, because Netflix can focus the field after the driver's
origin: spec-deferred 53a4f645eca1
location: web/page/drivers/netflix/driver.ts, onScreen first-screen blur on search; tools/check-netflix-dpad.ps1 step 11
source_spec: `tickets/epic-netflix-dpad/tickets/story-ring-na-rzedzie-progress-card-zostaje-na-ekranie-przy-krokac-plan.md`
severity: low
reason: `[11] fresh-search: the field has focus 3 s after the first pageScreen, without a key` in netflix-dpad-evidence-20261106-003242 (7.27 code) and in 20261031-174157 (older code); not in the other ~70 evidence folders on UM760. 7.27 does not touch that path (driver.ts onScreen `firstScreen && name === 'search'` blurs only a field focused at that moment). A repeat of the check passed (20261106-011155).
status: done 2026-11-08
resolution: story 7.35 (`tickets/epic-netflix-dpad/tickets/story-kontrola-d-pada-przechodzi-trzy-razy-z-rzedu-rzadkie-problem-plan.md`), as a defect of the check (the second branch of the entry), decided by its independent review 2026-11-08 (auto). The build first added a 5000 ms driver window that blurred the field on each tick; the review removed it, because AD-6 (Autofokus Netflixa) makes a field focus after the first `screen` a real `textFocus {active: true}` that keeps the field focused until the first arrow, and epic-osk R1 (decision 2026-11-06, DW-109) opens the OSK on exactly that focus, without OK: the window would have blurred the field under that OSK. Step 11h (tools/check-netflix-dpad/steps-11-search.ps1) now accepts field focus at the 3 s read when a `pageTextFocus {active: true}` came after the navigation (record `fresh-search` field `lateAutofocus`), and the first down must still take it off. `web/page/drivers/netflix/focus-rerender.test.ts` pins AD-6: such a focus survives the ticks for 3 s and the first down takes it off. The live symptom was 2 of 92 before; the next occurrence shows as `lateAutofocus` true in the record.

### DW-130: The overlay's main action falls back to the first button in DOM order when no button has `continue` in its `data-uia`, so a real still-watching dialog that lists its exit first would ring the exit.
origin: spec-deferred 89ebf0561740
location: web/page/drivers/netflix/driver.ts, overlayMain, OVERLAY_MAIN
source_spec: `tickets/epic-netflix-dpad/tickets/story-na-watch-ekrany-przerywajace-odtwarzanie-daja-sie-obsuzyc-d-plan.md`
reason: Review 2026-11-06 (Blind, Edge). The real DOM of the dialog was never measured; `interrupt-autoplay-continue` in the fixture is unmeasured. Settle at the UM760 acceptance: on "Czy nadal oglądasz?", the ring must be on the continue action; if not, record the dialog's button `data-uia` values and order.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: S34 odbioru epiki 7 nie dotyczy (ekran nie wystąpił).
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: S46 odbioru (UM760, 2026-11-11) nie dotyczy: okazja nie wystąpiła. W6 (nakładka „Czy nadal oglądasz?” przy otwartym panelu) też nie wystąpiła.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open
Update 2026-11-29 (auto), Sofia, sprzątanie po MVP, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): właściciel `backlog po MVP` (był: odbiór epic-do-oceny na UM760). Obserwacja ekranów przerywających miała przypaść na odbiór `epic-do-oceny`, a ta epika jest `dropped` i poza MVP od 2026-11-15. Wpis zostaje `open` jako materiał na przyszłą inicjatywę „Do oceny” (decyzja z Notes inicjatywy, 2026-11-24) albo na pierwszy żywy przebieg, gdy ekran wystąpi.

### DW-131: A non-chrome button shown during playback states not seen in the live run (ads, notices, popups) would be taken for an overlay and turn OK from pause into a click.
origin: spec-deferred b0472fdd4b78
location: web/page/drivers/netflix/driver.ts, CHROME, overlayButtons
source_spec: `tickets/epic-netflix-dpad/tickets/story-na-watch-ekrany-przerywajace-odtwarzanie-daja-sie-obsuzyc-d-plan.md`
reason: Review 2026-11-06 (Edge). The live probe in run 20261106-015734 saw exactly one such button through step 14 (`timeline-knob`, now chrome). Other states are unmeasured. Settle at the acceptance: a whole evening without a ring appearing on the player except on an interruption screen.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: S17 odbioru epiki 7: żadnej ramki na odtwarzaczu przez cały pokaz.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: S46 odbioru (UM760, 2026-11-11) nie dotyczy: okazja nie wystąpiła.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open
Update 2026-11-29 (auto), Sofia, sprzątanie po MVP, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): właściciel `backlog po MVP` (był: odbiór epic-do-oceny na UM760). Obserwacja ekranów przerywających miała przypaść na odbiór `epic-do-oceny`, a ta epika jest `dropped` i poza MVP od 2026-11-15. Wpis zostaje `open` jako materiał na przyszłą inicjatywę „Do oceny” (decyzja z Notes inicjatywy, 2026-11-24) albo na pierwszy żywy przebieg, gdy ekran wystąpi.

### DW-132: An interruption screen whose actions are links (`a`) rather than `button`/`[role="button"]` would not be detected.
origin: spec-deferred 8c906c84c505
location: web/page/drivers/netflix/driver.ts, overlayButtons (BUTTON)
source_spec: `tickets/epic-netflix-dpad/tickets/story-na-watch-ekrany-przerywajace-odtwarzanie-daja-sie-obsuzyc-d-plan.md`
reason: Review 2026-11-06 (Edge). Unmeasured DOM. Settle at the UM760 acceptance on both screens.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: S33, S34 odbioru epiki 7 nie dotyczy.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: S46 odbioru (UM760, 2026-11-11) nie dotyczy: okazja nie wystąpiła.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open
Update 2026-11-29 (auto), Sofia, sprzątanie po MVP, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): właściciel `backlog po MVP` (był: odbiór epic-do-oceny na UM760). Obserwacja ekranów przerywających miała przypaść na odbiór `epic-do-oceny`, a ta epika jest `dropped` i poza MVP od 2026-11-15. Wpis zostaje `open` jako materiał na przyszłą inicjatywę „Do oceny” (decyzja z Notes inicjatywy, 2026-11-24) albo na pierwszy żywy przebieg, gdy ekran wystąpi.

### DW-133: An overlay button hidden by `opacity: 0`, `aria-hidden` or vertical position counts as shown, so the ring could land on an invisible button.
origin: spec-deferred 08cf77ebb801
location: web/page/drivers/netflix/driver.ts, shownOnWatch
source_spec: `tickets/epic-netflix-dpad/tickets/story-na-watch-ekrany-przerywajace-odtwarzanie-daja-sie-obsuzyc-d-plan.md`
reason: Review 2026-11-06 (Edge). The shown test mirrors 7.14's measured prompt rule (`isInView` horizontal plus computed `visibility`); how the overlays hide themselves is unmeasured. Settle at the acceptance: after either screen goes, no ring remains on an invisible element and OK pauses.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: S33, S34 odbioru epiki 7 nie dotyczy.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: S46 odbioru (UM760, 2026-11-11) nie dotyczy: okazja nie wystąpiła.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open
Update 2026-11-29 (auto), Sofia, sprzątanie po MVP, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): właściciel `backlog po MVP` (był: odbiór epic-do-oceny na UM760). Obserwacja ekranów przerywających miała przypaść na odbiór `epic-do-oceny`, a ta epika jest `dropped` i poza MVP od 2026-11-15. Wpis zostaje `open` jako materiał na przyszłą inicjatywę „Do oceny” (decyzja z Notes inicjatywy, 2026-11-24) albo na pierwszy żywy przebieg, gdy ekran wystąpi.

### DW-134: With an entry-14 prompt (skip intro, next episode) and an interruption overlay shown together, the prompt wins, so OK clicks the prompt and left/right still seek while the overlay is visible.
origin: spec-deferred 8874d76ae579
location: web/page/drivers/netflix/driver.ts, onAction watch branch, onTick
source_spec: `tickets/epic-netflix-dpad/tickets/story-na-watch-ekrany-przerywajace-odtwarzanie-daja-sie-obsuzyc-d-plan.md`
reason: Review 2026-11-06 (Intent). The code does this on purpose (Boundaries: prompt before overlay, keeping R5). Whether Netflix ever shows both together, and whether the user then gets stuck, is unknown. R18 and R5 both apply there. Settle at the acceptance: on "Czy nadal oglądasz?" note whether a skip or next-episode button is visible too and where the ring is.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: S34 odbioru epiki 7 nie dotyczy.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: S46 odbioru (UM760, 2026-11-11) nie dotyczy: okazja nie wystąpiła.
Update 2026-11-11 (auto), UX: przy obu naraz oczekiwane jest zachowanie z W6: ring i OK na nakładce, a ←/→ po jej przyciskach. Kod robi dziś odwrotnie, a zmianę zapisuje DW-219. Obserwacja zapisuje, gdzie stał ring i co zrobiło pierwsze OK.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: wynik tej obserwacji decyduje, czy DW-219 idzie wcześniej jako hotfix drivera (AD-13) zamiast w epice 13 `epic-netflix-player`; obserwacja z nakładką i przyciskiem naraz dopisuje `Update` w DW-219.
Update 2026-11-28 (auto), Dev 13.5, ran on UM760: kod ma kolejność W6 (nakładka przed przyciskiem, DW-219 `done`), więc przy obu naraz ring i OK należą do nakładki. Obserwacja na żywo idzie do zbiorczego odbioru MVP na UM760; nowy właściciel: zbiorczy odbiór MVP na UM760, bo epic-do-oceny wyszła z MVP. Zapisać, gdzie stał ring i co zrobiło pierwsze OK; „nie dotyczy”, gdy ekrany nie wystąpią.
Update 2026-11-29 (auto), Sofia, zamknięcie epik 10, 11 i 13 po zbiorczym odbiorze, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `backlog po MVP` (był: zbiorczy odbiór MVP na UM760 (od 2026-11-28 (auto), Dev 13.5; wcześniej odbiór epic-do-oceny; obserwacja ekranów przerywających przy dłuższym oglądaniu; „nie do); zmiana zachowania produktu bez epiki w MVP; Program Lead przydziela ją inicjatywie albo wpisowi backlogu; zbiorczy odbiór 2026-11-29 zakończył się „accepted” bez osobnego raportu tego punktu, więc obserwacja zostaje otwarta.

### DW-135: On a `/watch` document loaded from its address (`location.assign`, a reload, a direct link), the Netflix driver's `playbackInfo` gives `null`, so no `playback` and no `media` fact goes and the tile
origin: spec-deferred 7e5cb3b46ace
location: web/page/drivers/netflix/driver.ts, playbackInfo (`videoMetadata[id]` with `id` from the address)
source_spec: `tickets/epic-netflix-dpad/tickets/story-kafelek-po-wyjsciu-z-watch-na-browse-nie-mowi-wstrzymane-gdy-plan.md`
severity: medium
reason: Ran on UM760 2026-11-06 (story 7.29). In every `tools/check-netflix-pause.ps1` run of the day, steps 2 to 8 (/watch opened with `location.assign`) logged no `pagePlayback` and no `pageMedia`; the log of 2026-11-06 has none before step 9c2, the one of 2026-11-05 has 24 up to 19:09. A read-only probe (booleans only) on that /watch: `netflix.appContext.state.playerApp.getState().videoPlayer.videoMetadata` has 1 entry, but the id in the address is not its key (`idIsKey: false`), so `videoMetadata[id]` is `undefined`. On /watch routed inside the /browse document (step 9c2, `history.pushState` with the same card id) the key matches (`idIsKey: true`, type `show`, a title) and facts came at once. Likely Netflix swaps the address to the episode id while the metadata stays keyed by the requested id. Not fixed here: outside DW-118. How a D-pad user reaches /watch (modal `play-button`, a card click) and whether those routes hit the same miss is not measured.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: wpis 12.4; reload po adopcji (S29 powtórzenie) idzie tą trasą.
owner: epic-netflix-stabilization, wpis 4
status: done 2026-11-09
resolution: 2026-11-09, ticket 12.4 (ran on UM760). Pomiar sondą tylko do odczytu na kontroli pauzy z `baseline_revision` (`netflix-pause-evidence-20261109-183321`): hipoteza była odwrotna, adres z karty niesie id serialu (`video.id`), a jedyny wpis `videoMetadata` jest kluczowany id odcinka (`currentEpisode`); z `/browse` (9c2) adres, klucz i `currentEpisode` to to samo id. Sesja odtwarzacza `watch-<uuid>` (`playerApp.getAPI().videoPlayer`) ma `getMovieId()` równe kluczowi na obu trasach. `playbackInfo` w `web/page/drivers/netflix/driver.ts` bierze więc wpis `videoMetadata[getMovieId() sesji watch…]`, a id z adresu zostaje tylko bramką `/watch/<id>`; brak sesji, kilka sesji `watch…` z różnymi tytułami albo brak wpisu dają `null` (AD-6 „Metadane `playback`”; plan 12.4 nazywał to AD-7, punkt stoi pod AD-6). Testy: `web/page/drivers/netflix/playback.test.ts` (trasa z adresu pada na kodzie bazowym), fixture `player-model.fixture.ts`. Kontrola `tools/check-netflix-playback.ps1` czyta model tak jak stary driver: DW-170.

### DW-136: Home within about 1 s of Back from a playing `/watch` can bring the title back: the playback observer's final `paused` fact (with the title) can reach the Orchestrator after the `pauseResult
origin: spec-deferred ad0253114732
location: web/page/runtime/playback.ts:48-51; src/MediaStation.Core/Orchestrator/Orchestrator.ContentTitle.cs OnPagePlayback
source_spec: `tickets/epic-netflix-dpad/tickets/story-kafelek-po-wyjsciu-z-watch-na-browse-nie-mowi-wstrzymane-gdy-plan.md`
severity: low
reason: `web/page/runtime/playback.ts` `finish()` sends `{...last, state: 'paused'}` when `last.state` was `playing`, at the next check (timer `PLAYBACK_CHECK_MS` = 1000 ms; the `pause` event of a removed `<video>` does not reach the capture listener on `document`). `OnPagePlayback` accepts a fact in `Background`, so a fact after the null answer sets `contentTitle` again. Found by the 7.29 review (edge-case lens), not reproduced live: the 9c2 step pauses the video before Back, so it never has a playing `last`. Pre-existing ordering, not caused by 7.29; a fix needs either the runtime to flush the observer before `pauseResult` or the Orchestrator to ignore title facts after a null answer.
status: done 2026-11-09
resolution: 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: odrzucone: plan odbioru `tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md`, przebieg 2 (UM760, HEAD `8a33bf6`), S25: po wyjściu z odcinka kafelek bez tytułu i bez „wstrzymane”, tytuł nie wrócił; bez objawu nie ma pracy.

### DW-137: A Renew or CDP drop while the adoption question is still pending on a document without PageRuntime leaves that document unreloaded: the answer is logged `{noChannel, ready}` and the reconnect sees the
origin: spec-deferred f8bfad2a5fc6
location: src/MediaStation.App/Hosts/Browser/BrowserHost.Probe.cs (ProbeAdoptedDocumentAsync), BrowserHost.Reconnect.cs (TryReconnectOnceAsync)
source_spec: `tickets/epic-netflix-dpad/tickets/story-adopcja-pyta-strone-i-przeadowuje-dokument-bez-pageruntime-plan.md`
severity: low
reason: `AdoptionProbe_answer_on_a_renewed_channel_is_no_channel_without_a_reload_and_the_reconnect_reports_ready` holds `EvaluateNull`, renews before the answer and asserts no reload on either channel and one `PageSessionReady`. The reconnect's `loaderId` comparison (`CheckDocument`) cannot tell that the adoption reference itself is a document without PageRuntime; that limit predates story 7.32, which only narrows it to the window between adoption and the page's answer (normally ~1-2 ms, longer on a busy page thread). A fix needs new session state (an unanswered adoption question carried to the next channel, asked again before `PageSessionReady`), which neither the ticket nor AD-10 specify. Found by blind-hunter and edge-case-hunter, story 7.32 review.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: wpis 12.3 ocenia go przy adopcji dokumentu spoza aplikacji.
Update 2026-11-09 (auto), budowa 12.3: ocena: 12.3 tej ścieżki nie zmienia, więc wpis zostaje otwarty. Dokument spoza aplikacji nie dostaje pytania, więc okno DW-137 go nie dotyczy, a jego odpowiednik (zerwanie albo Renew między adopcją a zatwierdzeniem nawigacji na `startUrl`, M3 recenzji DW-160) zamyka nowy stan sesji: adopcja dokumentu spoza aplikacji zostawia w sesji manifest (`Session.ForeignManifest`), który przechodzi przez kolejne kanały i znika dopiero z przyjętym `hello`, a reconnect albo Renew w tym czasie sprawdza origin przed `loaderId` i nawiguje jeszcze raz (testy `ForeignDocument_reconnect_before_hello_*`). Dla dokumentu aplikacji bez PageRuntime z pytaniem w toku ścieżka zostaje jak przed 12.3 (`ProbeAdoptedDocumentAsync`, `CheckDocument`; test `AdoptionProbe_answer_on_a_renewed_channel_is_no_channel_without_a_reload_and_the_reconnect_reports_ready` bez zmian). Naprawa potrzebowałaby tego samego wzoru dla pytania (niezadane pytanie adopcji przenoszone na następny kanał), czego AD-10 nie opisuje; właściciela po 12.3 ustala Sofia.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: 12.3 tej ścieżki nie zmieniło (Update budowy 12.3), a stary właściciel (wpis 12.3) jest zamknięty (retro rundy 1, A4). Sweep 8.11 ma DW-137 na liście.
owner: epic-deploy-resilience
Update 2026-11-25 (auto), Dev 11.5, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte w tickecie 11.5. Pytanie adopcji jest otwarte na sesji (`Session._adoptionQuestionOpen`) od wysłania do odpowiedzi na bieżącym kanale, przyjętego `hello` albo Stopu i przeżywa `TryAttach`, na wzór `ForeignManifest`. Odpowiedź z kanału podmienionego to `adoptionProbed {noChannel, carried}` na `info` bez skutku, a reconnect albo Renew z wynikiem „ten sam dokument” zadaje pytanie ponownie na nowym kanale zamiast `PageSessionReady`: `null` daje jeden reload `trigger: adoption` i gotowość z `hello`, dokument ze skryptem gotowość bez reloadu, dokument podmieniony albo spoza aplikacji zamyka pytanie (przejmuje go reload DW-56 albo nawigacja). Testy: `AdoptionProbe_question_open_on_an_interrupted_channel_is_asked_again_and_reloads_once`, `AdoptionProbe_carried_question_answered_by_a_document_with_the_runtime_is_ready_without_a_reload`, `AdoptionProbe_open_question_on_a_replaced_document_is_left_to_the_reload_of_the_reconnect` (po Dropped i Renewed); zastępują test, który przypinał stare zachowanie. Na żywo ta gałąź nie zachodzi (okno 1-2 ms między instalacją a odpowiedzią strony), więc dowód jest w testach.
status: closed
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: na zamkniętej liście w `description` i `references` wpisu 8.11 (Refactor sweep) w `epic-osk/tickets/tickets.toml` i jego pliku.
Update 2026-11-14 (auto), budowa 8.11 [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): tylko komentarz „znany limit” w `BrowserHost.Probe.cs` (`ProbeAdoptedDocumentAsync`: okno adopcja → odpowiedź strony); naprawa wymaga nowego stanu sesji (zmiana zachowania, AD-10 jej nie opisuje), więc odrzucona w sweepie. Test `AdoptionProbe_answer_on_a_renewed_channel_is_no_channel_without_a_reload_and_the_reconnect_reports_ready` dalej pilnuje dzisiejszego zachowania. Zostaje `open`, nowy właściciel: następna epika (host przeglądarki).
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-deploy-resilience` (był: następna epika (host przeglądarki; wpis 8.11 dał tylko komentarz „znany limit”)); odporność, kontrole `tools/check-*` i testy bez Win32 przy okazji kolejnej zmiany; przegląd kontroli OSK i Netflixa.

### DW-138: Test-LockOwnerAlive treats a pid whose StartTime cannot be read (reused by a protected or other-user process) as alive, so the lock stays held until the timeout.
origin: spec-deferred 38d950c993a2
location: tools/MediaStation.Checks.psm1 (Test-LockOwnerAlive)
source_spec: `tickets/epic-netflix-dpad/tickets/story-skrypty-tools-check-dziela-jeden-modu-powershell-zamiast-kop-plan.md`
severity: low
reason: tools/MediaStation.Checks.psm1 Test-LockOwnerAlive returns $true from its catch; Get-Process StartTime throws Access is denied for such processes. Moved verbatim from tools/pause-measure.ps1 (pre-existing); still better than the old copies, which held for any live pid.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: sweep epiki 12.
owner: epic-netflix-stabilization, wpis 10 (Refactor sweep)
status: done 2026-11-10
resolution: 2026-11-10 (auto), budowa 12.10 (ran on UM760): `Test-LockOwnerAlive` (`tools/MediaStation.Checks.psm1`): gdy `StartTime` rzuca albo jest pusty, czas startu idzie z `Win32_Process.CreationDate` (`Get-CimInstance`), a bez żadnego źródła pid liczy się jako ponownie użyty, bo właściciel blokady (`pause-measure.ps1`) działa jako ten sam użytkownik; żywy pid z nieczytelnym `startedAt` zostaje zajęty jak dotąd. `tools/check-checks-module.ps1`, przypadek `state-protected-pid` (pid 4: `startedAt` teraz → `held`, sprzed startu systemu → `dead`), kod 0 w Windows PowerShell 5.1 i pwsh 7; na starym kodzie oba dawały `held`.
Update 2026-11-10 (auto), niezależny przegląd 12.10: notatka `Wait-ForegroundLock` przy żywym pid uznanym za ponownie użyty mówi teraz obie przyczyny („started after the lock, or no source gives its start time, so it is not the measurement runner”), bo brak czasu startu z obu źródeł nie dowodzi późniejszego startu. Zachowanie (brak czasu z obu źródeł → wolna) bez zmian: prawdziwy właściciel (`pause-measure.ps1`, ten sam użytkownik) ma czytelne `StartTime`, więc do CIM nie dochodzi.

### DW-139: check-smoke Save-Screenshot is DPI-unaware and captures the top-left quarter of the screen at 200%.
origin: spec-deferred 727ec7d38c9f
location: tools/check-smoke.ps1:201
source_spec: `tickets/epic-netflix-dpad/tickets/story-skrypty-tools-check-dziela-jeden-modu-powershell-zamiast-kop-plan.md`
severity: low
reason: tools/check-smoke.ps1:201-205 uses [System.Windows.Forms.Screen]::PrimaryScreen.Bounds without SetProcessDPIAware or a thread DPI context; in this process SystemInformation.VirtualScreen is 1920x1080 on the 3840x2160 UM760 screen. Not Save-Evidence, so outside 7.30.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: sweep epiki 12.
owner: epic-netflix-stabilization, wpis 10 (Refactor sweep)
status: done 2026-11-10
resolution: 2026-11-10 (auto), budowa 12.10 (ran on UM760): `Save-Screenshot` w `tools/check-smoke.ps1` robi zrzut w kontekście DPI wątku -4 (per monitor v2, przywrócony w `finally`) z rozmiarem z `GetSystemMetrics(0/1)`, jak `Save-Evidence`. Funkcja wyjęta z AST i uruchomiona offline: PNG 3840x2160 przy 200%. Żywy `check-smoke.ps1 -Publish` (UM760, 2026-11-10, `smoke-evidence-20261110-132920`): kod 0, `VERDICT PASS`, `watching-1.png` i `watching-2.png` 3840x2160.
Update 2026-11-10 (auto), niezależny przegląd 12.10: gdy `SetThreadDpiAwarenessContext` zwróci zero (wywołanie nie przeszło), `Save-Screenshot` rzuca, a `Test-LiveRun` zgłasza `the screenshot while watching failed` zamiast cicho zapisać ćwiartkę ekranu.

### DW-140: No project rule tells new tools/*.ps1 scripts to import MediaStation.Checks.psm1 instead of copying helpers, or to run check-checks-module.ps1 and check-run-entries.ps1 when tools/ changes.
origin: spec-deferred e754240e33a0
location: AGENTS.md
source_spec: `tickets/epic-netflix-dpad/tickets/story-skrypty-tools-check-dziela-jeden-modu-powershell-zamiast-kop-plan.md`
severity: low
reason: AGENTS.md mentions the module only in the foreground-lock sentence; retro A6/F9 shows copies drift when nothing points at the shared place. The fix edits agent context (AGENTS.md).
Update 2026-11-08 (story 7.37, ran on UM760): the run part is done: `_bmad/custom/fp-orchestrator.toml` `merge_checks` now runs `tools/check-checks-module.ps1` and `tools/check-run-entries.ps1` in Windows PowerShell 5.1 and pwsh 7 when a branch changes `tools/*.ps1`, `tools/*.psm1`, `tools/check-self-test-stubs.psd1` or `tools/check-netflix-dpad/`, and both exit 0 again (self-test stubs listed in `tools/check-self-test-stubs.psd1`, `Stop-NotStarted` accepted as a stop). Still open: the AGENTS.md rule that new `tools/*.ps1` scripts import `MediaStation.Checks.psm1` (retro A13, `bmad-project-context`); A13 closes this entry.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: zostaje reguła importu modułu w AGENTS.md; A13 ją zamyka.
owner: `bmad-project-context` (retro epic-netflix-dpad A13)
status: open

### DW-141: Note with NoteFile writes through Add-Content -Encoding UTF8, so Windows PowerShell 5.1 starts the file with a BOM and pwsh 7 does not.
origin: spec-deferred b84cb16d606a
location: tools/MediaStation.Checks.psm1 (Note)
source_spec: `tickets/epic-netflix-dpad/tickets/story-skrypty-tools-check-dziela-jeden-modu-powershell-zamiast-kop-plan.md`
severity: low
reason: tools/MediaStation.Checks.psm1 Note; the same call as the old copies in check-home-s10.ps1 and spike-3-11.ps1 (pre-existing).
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: sweep epiki 12.
owner: epic-netflix-stabilization, wpis 10 (Refactor sweep)
status: done 2026-11-10
resolution: 2026-11-10 (auto), budowa 12.10 (ran on UM760): `Note` pisze `NoteFile` przez `[System.IO.File]::AppendAllText` w UTF-8 bez BOM (ścieżka względna rozwiązywana względem lokalizacji PowerShell, jak w `Add-Content`); `tools/check-home-s10.ps1` (dwa miejsca) i `tools/spike-3-11.ps1` zakładają pusty plik przez `WriteAllText` bez BOM. Przypadek `note-file` w `tools/check-checks-module.ps1` sprawdza brak BOM; kod 0 w 5.1 i 7 (na starym kodzie 5.1 dawało BOM).
Update 2026-11-10 (auto), niezależny przegląd 12.10: sprostowanie: `check-home-s10.ps1` zakłada pusty plik w jednym miejscu (po wyjściu `-SelfTest`, przed odmową DW-75 i blokadą), w miejsce dwóch `Set-Content`. Nowy przypadek `note-file-relative` w `check-checks-module.ps1`: względny `NoteFile` trafia do lokalizacji PowerShell; kod 0 w 5.1 i 7.

### DW-142: Merged-rule changes in checks without a live run in 7.30 (browserhost-errors, reconnect, reload, restart, e2e, moonlight-return, foreground-report, netflix-pause, netflix-playback, netflix-screens,
origin: spec-deferred 058d52926e28
location: tools/check-*.ps1
source_spec: `tickets/epic-netflix-dpad/tickets/story-skrypty-tools-check-dziela-jeden-modu-powershell-zamiast-kop-plan.md`
reason: Changes: Set-Front without an Alt tap over a window already on top, the extended flag in errors, the run cut at another pid's start, two log files, 100 ms polling. Live in 7.30 only check-netflix-dpad, check-browserhost-tracer, check-browserhost-adopt and check-home-s10 -Targets shell-hung (all exit 0). Settled by one live run of each listed check on UM760.
status: done 2026-11-09
resolution: 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: plan odbioru `tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md`, przebieg 2 (UM760, HEAD `8a33bf6`), S4: `browserhost-errors`, `browserhost-reconnect -CdpPort 9224`, `browserhost-reload`, `browserhost-restart`, `browserhost-e2e`, `foreground-report`, `netflix-screens` kod 0; S2 `netflix-pause` czerwone z innej przyczyny (wpis 12.2); `moonlight-return` nie dotyczy (bez hosta ALDER), `netflix-playback` nie dotyczy (brak karty serialu z postępem). Zamknięte przez PO.

### DW-143: check-browserhost-errors, -reconnect, -restart, -tracer, check-home-s10 and check-moonlight-return take the foreground but never wait for foreground.lock, so once the pause measurement is installed
origin: spec-deferred 60d566b11b6a
location: tools/check-browserhost-errors.ps1, tools/check-browserhost-reconnect.ps1, tools/check-browserhost-restart.ps1, tools/check-browserhost-tracer.ps1, tools/check-home-s10.ps1,
source_spec: `tickets/epic-netflix-dpad/tickets/story-skrypty-tools-check-dziela-jeden-modu-powershell-zamiast-kop-plan.md`
severity: medium
reason: None of the six scripts calls Wait-ForegroundLock or sets LockPath, at 5a3e673 (0 matches each) and after 7.30; the other foreground checks do (`$lockReason = Wait-ForegroundLock` then `if ($lockReason) { Stop-CouldNotRun $lockReason }`). Pre-existing, not caused by 7.30; AGENTS.md's lock rule speaks of "the checks' Wait-ForegroundLock". The measurement has not been scheduled since 2026-11-05 (7.24). Found by blind-hunter in the 7.30 follow-up review.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: sweep epiki 12; pomiar pauzy nadal nie jest zaplanowany.
owner: epic-netflix-stabilization, wpis 10 (Refactor sweep)
status: done 2026-11-10
resolution: 2026-11-10 (auto), budowa 12.10 (ran on UM760): `-LockWaitMinutes` (domyślnie 240), `Set-CheckContext -LockPath -LockWaitMinutes` i `Wait-ForegroundLock` przed sprawdzeniem „już działa” i portu w `tools/check-browserhost-errors.ps1`, `-reconnect.ps1`, `-restart.ps1`, `-tracer.ps1` i `tools/check-moonlight-return.ps1` (stop linią `VERDICT could not run: <powód>` i kodem 2, przed startem czegokolwiek) oraz w `tools/check-home-s10.ps1` (nowy `Stop-CouldNotRun`, kod 2; po wyjściu `-SelfTest`, przed `-Restore`). Reguła `lock-callers` w `tools/check-checks-module.ps1` przechodzi w 5.1 i 7, a nowa reguła wymaga wywołania w każdej kontroli pierwszego planu przed sprawdzeniem „już działa”. Żywy `check-browserhost-tracer.ps1` (UM760, 2026-11-10, `browserhost-tracer-evidence-20261110-133047`): kod 0, PASS, przez wolną blokadę.
Update 2026-11-10 (auto), niezależny przegląd 12.10 (ran on UM760): (1) reguła `lock-required` przypina też kod: stop przy zajętej blokadzie wywołania na najwyższym poziomie to `exit 2` albo funkcja stopu, której każda definicja kończy się `exit 2` (nowe sondy: `throw` i `exit 1` łapane). (2) Ograniczenie reguły: lista kontroli jest jawna (16 skryptów), a wywołania wewnątrz funkcji reguła nie śledzi do miejsca wywołania funkcji; `check-smoke.ps1` czeka na blokadę w `Get-LiveBlocker`, czyli po sprawdzeniu „już działa” (DW-184). (3) `tools/check-browserhost-e2e.ps1` przekazuje fazom `-LockWaitMinutes` = limit fazy − 2 min, żeby zajęta blokada kończyła fazę jej `VERDICT could not run`, a nie zabiciem po 15 min. (4) Żywy przebieg zajętej blokady: `foreground.lock` trzymany własnym procesem (`ping`), `tools/check-browserhost-tracer.ps1 -LockWaitMinutes 1`: po 61 s `VERDICT could not run: foreground.lock still held after 1 minutes`, kod 2, MediaStation nie wystartował; lock usunięty.

### DW-144: After a wake over a USB-C hub with HDMI output, the screen stays dark while Edge holds its HDCP protected output; MediaStation only pauses and minimizes Netflix, so the picture returns only after closing Edge and replugging.
origin: 7.33 result (bug 23), plan `tickets/epic-netflix-dpad/tickets/bug-ekran-gasnie-z-szumem-po-starcie-netflixa-i-wybudzeniu-plan.md`, "Wynik" and trial 4; 2026-11-07 (auto), Sofia
location: n/a (product behaviour after `systemResumed`, AD-10)
severity: low
reason: Cause is outside MediaStation (HDCP authentication through the hub's DP→HDMI converter), and the user workaround (screen straight on the UM760 HDMI port) avoids it: trial 6 re-authenticated HDCP in about 3.4 s. A product mitigation, e.g. releasing the Edge protected output after `systemResumed` when the picture does not return, would be a product change with no test signal (the host cannot see the picture). Not a backlog ticket while the workaround holds.
owner: none; decided at the next epic-netflix-dpad acceptance: if the user's TV or monitor must stay on a hub (S38 records the connection), Sofia turns this into a backlog story, otherwise it closes as not needed
status: done 2026-11-09
resolution: 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: niepotrzebny: decyzja użytkownika w plan odbioru `tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md`, przebieg 2 (UM760, HEAD `8a33bf6`), S43: „Nie, ekran zostaje wprost na HDMI”. Zamknięte przez PO.

### DW-145: The 7.33 attribution to the USB-C hub rests on one connection change (hub 4 trials, 3 with the symptom; direct HDMI 2 without), with no A-B-A control back on the hub, no other hub or cable, and an unexplained HDCP level (ProtectionLevel 1 through the hub, 2 direct).
origin: independent review of 7.33, plan `tickets/epic-netflix-dpad/tickets/bug-ekran-gasnie-z-szumem-po-starcie-netflixa-i-wybudzeniu-plan.md`, Auto Run Result ("Ograniczenia dowodu") and "Wynik"; 2026-11-07 (auto), Sofia
location: n/a (UM760 with the user at the screen; `tools/bug23-monitor.ps1`, traces in `%LOCALAPPDATA%\MediaStation\bug23\`)
severity: low
reason: "Outside MediaStation" is supported by trial 2 (Edge alone shows the symptom); only "the hub is the cause" is correlation. The level difference may mean HDCP 1.x through the converter vs 2.x direct; unchecked. A control needs the user at the screen and a restart per cold trial, so it is not worth a session while the direct-HDMI workaround holds. The cold-start variant "symptom on the profiles screen, picture does not return" (2026-11-07 09:59Z) was not reproduced; a repeat with a direct connection reopens 7.33.
owner: none; only if the symptom returns with the screen on the UM760 HDMI port, or DW-144 becomes a story (the mitigation then needs this control first)
status: done 2026-11-09
resolution: 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: niepotrzebny razem z DW-144: ekran wprost na HDMI bez objawu w odbiorze (plan odbioru `tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md`, przebieg 2 (UM760, HEAD `8a33bf6`), S28, S38, S44).

### DW-146: Krok 14 `tools/check-netflix-dpad.ps1` czyta strażnika tylko między naciśnięciami, więc przycisk następnego odcinka pokazany w czasie oczekiwań części e i f (do ok. 9 s) albo w drodze powrotnej po przycisku pominięcia może przetrwać swoje odliczanie 5-10 s, zanim krok opuści odtwarzacz.
origin: przegląd niezależny 7.34, plan `tickets/epic-netflix-dpad/tickets/bug-na-watch-pierwsze-ok-nie-pauzuje-a-strzaki-nie-przewijaja-w-plan.md`, Independent review; 2026-11-07 (auto)
location: tools/check-netflix-dpad/steps-14-watch-keys.ps1 (części e i f, Restore-WatchPosition, `catch` „nie dotyczy”)
severity: low
reason: Strażnik zatrzymuje klik w przycisk, ale nie jego odliczanie. Krok dochodzi do napisów końcowych tylko z `progress-card` najwyżej ok. 50 s przed nimi (przewinięcia przesuwają pozycję do przodu o najwyżej ok. 40 s przed powrotem); we wszystkich dotychczasowych przebiegach `progress-card` był w środku odcinka (t≈3280 s), a przycisk następnego odcinka w kroku 14 nie pokazał się ani razu. Poprawka (czytanie strażnika w długich oczekiwaniach i w drodze powrotnej albo wyjście z odtwarzacza ze strony) dokłada gałęzi do ścieżki, która nie biegła na żywo.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: odbiór epiki 7, S3: przycisk następnego odcinka w kroku 14 się nie pokazał.
Update 2026-11-10 (auto), budowa 12.8: przebieg `tools/check-netflix-dpad.ps1` na UM760 (`netflix-dpad-evidence-20261110-082434`, kod 0, `VERDICT PASS`): przycisk następnego odcinka w kroku 14 się nie pokazał (19 odczytów `watch-keys-dom`, `prompts []`).
Update 2026-11-10 (auto), budowa 12.9: dwa przebiegi `tools/check-netflix-dpad.ps1` na UM760 (`netflix-dpad-evidence-20261110-092133` i `-095720`, oba kod 0, `VERDICT PASS`, `problems []`, `excluded []`): przycisk następnego odcinka w kroku 14 się nie pokazał (21 i 29 odczytów `watch-keys-dom`, wszystkie z `prompts []`).
Update 2026-11-11 (auto), budowa 12.14: przebieg `tools/check-netflix-dpad.ps1` na UM760 (`netflix-dpad-evidence-20261111-012606`, kod 0, `VERDICT PASS`, `problems []`, `excluded []`): przycisk następnego odcinka w kroku 14 się nie pokazał (29 odczytów `watch-keys-dom`, wszystkie z `prompts []`).
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: odbiór na UM760 nie uruchamiał kontroli D-pada (decyzja planu), a 6 przebiegów epiki 12 dało kod 0 bez objawu. Obserwacja przechodzi do epic-osk, która zmienia driver i uruchamia tę kontrolę jako bramkę regresji.
owner: epic-netflix-player
status: done 2026-11-28
resolution: story 13.10: zmiana w `tools/check-netflix-dpad/page-expressions.ps1` i `steps-14-watch-keys.ps1`; testy `check-watch-prompt.test.ts` (nextAt/nextT, sonda) i przypadki `next-in-playing-wait`, `next-in-held`, `next-in-way-back`, `next-late` w `tools/check-watch-keys-prompt.ps1` przechodzą (UM760, 2026-11-28).
Update 2026-11-28 (auto), Dev 13.10 [ticket 13.10], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): sonda `Get-WatchProbe` niesie stan strażnika (`promptSeen`, `nextSeen`, `nextMs`), a strażnik zapisuje pierwszy przycisk następnego odcinka osobno (`nextAt`, `nextT`), także po wcześniejszym przycisku pominięcia. Oczekiwanie części e, obie pętle serii f i `Restore-WatchPosition` kończą się przy następnym odczycie po pokazaniu przycisku, bez kolejnego klawisza (klawisz serii puszcza `finally`); przycisk z drogi powrotnej idzie gałęzią „przycisk następnego odcinka” (`returnSkipped`, `exitOffset`, /browse od razu), a czas od zobaczenia do opuszczenia > 5000 ms to problem `watch-keys-next-late` (`leftAfterMs` w rekordzie). Części c (pasek, panele) zostają z odczytem między naciśnięciami: ich najdłuższe oczekiwanie to 4 s, krótsze od odliczania 5-10 s.
Update 2026-11-28 (auto), Review 13.10 [ticket 13.10], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zdanie o części c wyżej jest błędne: oba oczekiwania części c (strzałka w prawo i w lewo na pauzie) trwają do 5 s, nie do 4 s. Od przeglądu kończą się przy `promptSeen`, jak oczekiwanie części e. Oczekiwanie do 8 s na zniknięcie ringu paska po zatrzymaniu przy panelu kończy się przy `nextSeen`, a gałąź bez drogi powrotnej mierzy wtedy `leftAfterMs`. Nowe przypadki w `tools/check-watch-keys-prompt.ps1`: `next-in-paused-wait`, `next-in-timeline-back` (droga powrotna osi czasu z 13.8), `panel-stop-next`. Każdy pada, gdy jego poprawkę cofnąć (próba mutacji). Oczekiwania części a i b i oczekiwania paneli dalej czytają strażnika między naciśnięciami: DW-370.
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: w epic-osk bramka regresji w `verify` wpisów 8.4, 8.9 (gdy zmiana dotyka `web/page`), 8.12 i sweepu 8.11: `tools/check-netflix-dpad.ps1` kończy się kodem 0 albo ma nie dotyczy z powodem, a plan notuje, czy ten objaw wrócił, i dopisuje tu `Update` (Decision w Notes `epic-osk.md` z tą datą).
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-netflix-player` (był: epic-osk (obserwacja kontroli D-pada: wpisy, które uruchamiają `tools/check-netflix-dpad.ps1`, sprawdzają w dowodzie, cz); obserwacje kontroli D-pada i pauzy oraz żywe pomiary na koncie Netflixa przy pracy nad `web/page` i odtwarzaczem.
Update 2026-11-27 (auto), Sofia, inception epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): bilet 13.10 (kontrola D-pada na `watch`).

### DW-147: Gdy strażnik kroku 14 zobaczy przycisk pominięcia albo następnego odcinka, krok „nie dotyczy” bez względu na to, co produkt robi na OK, więc przebieg bez `-EpisodePrompts` nie sprawdza gałęzi przycisku R5 ani w kroku 14, ani w kroku 15.
origin: przegląd niezależny 7.34, plan `tickets/epic-netflix-dpad/tickets/bug-na-watch-pierwsze-ok-nie-pauzuje-a-strzaki-nie-przewijaja-w-plan.md`, Independent review; 2026-11-07 (auto)
location: tools/check-netflix-dpad/steps-14-watch-keys.ps1 (`catch` „nie dotyczy”)
severity: low
reason: R5 pilnują testy Vitest produktu (`web/page/drivers/netflix/watch-prompts.test.ts`; `check-watch-prompt.test.ts` puszcza driver na strażnika), a na żywo krok 15 z `-EpisodePrompts`. Werdykt takiego przebiegu mówi to wprost: „the keys on /watch did not run (... whose branch step 15 checks with -EpisodePrompts)” i „the episode prompts did not run (no -EpisodePrompts)”. Sprawdzenie R5 w kroku 14 bez kosztu dla konta jest możliwe (OK przy przycisku pokazanym przed naciśnięciem: `stopped` >= 1, brak nowego `trustedKeyDispatched`, ring na przycisku), ale przycisk może też pokazać się zaraz po poprawnym `Space`, więc reguła potrzebuje najpierw dowodu na żywo o czasach.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: bez zmian w odbiorze epiki 7.
Update 2026-11-10 (auto), budowa 12.8: przebieg `tools/check-netflix-dpad.ps1` na UM760 (`netflix-dpad-evidence-20261110-082434`, kod 0, `VERDICT PASS`): bez zmian: przebieg bez `-EpisodePrompts`, przycisk w kroku 14 się nie pokazał.
Update 2026-11-10 (auto), budowa 12.9: dwa przebiegi `tools/check-netflix-dpad.ps1` na UM760 (`netflix-dpad-evidence-20261110-092133` i `-095720`, oba kod 0, `VERDICT PASS`, `problems []`, `excluded []`): bez zmian: przebieg bez `-EpisodePrompts`, przycisk w kroku 14 się nie pokazał.
Update 2026-11-11 (auto), budowa 12.14: przebieg `tools/check-netflix-dpad.ps1` na UM760 (`netflix-dpad-evidence-20261111-012606`, kod 0, `VERDICT PASS`, `problems []`, `excluded []`): bez zmian: przebieg bez `-EpisodePrompts`, przycisk w kroku 14 się nie pokazał.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: odbiór na UM760 nie uruchamiał kontroli D-pada (decyzja planu), a 6 przebiegów epiki 12 dało kod 0 bez objawu. Obserwacja przechodzi do epic-osk, która zmienia driver i uruchamia tę kontrolę jako bramkę regresji.
owner: epic-netflix-player
status: done 2026-11-28
resolution: story 13.10: `Test-WatchR5` w `tools/check-netflix-dpad/steps-14-watch-keys.ps1`; przypadki `r5-pass`, `r5-key`, `r5-no-ring`, `r5-bar-ring` w `tools/check-watch-keys-prompt.ps1` i przypadek R5 na prawdziwym driverze w `check-watch-prompt.test.ts` przechodzą; żywy przebieg `netflix-dpad-evidence-20261128-204650` ma `summary.watchKeysR5` (null: przycisk się nie pokazał) (UM760, 2026-11-28).
Update 2026-11-28 (auto), Dev 13.10 [ticket 13.10], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): `Test-WatchR5` w kroku 14 przy pierwszym przycisku pominięcia z ringiem (panel zamknięty, bez ringu paska, bez przycisku następnego odcinka) naciska jedno OK: strażnik zatrzymuje klik (`stopped` +1), brak nowego `trustedKeyDispatched`, `pageActionResult {target: prompt}`, ring dalej na przycisku. Rekord `watch-keys-r5` (`checked` albo `skipped` z powodem) i `summary.watchKeysR5`; niespełniony warunek to problem `watch-keys-r5`. Przycisk zaraz po naciśnięciu dalej daje „nie dotyczy”.
Update 2026-11-28 (auto), Review 13.10 [ticket 13.10], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): R5 liczy po OK tylko klawisze inne niż strzałki, bo spóźnione strzałki serii f mogą przyjść po znaczniku, i czeka 500 ms po wyniku OK. Ponowny odczyt strażnika przed OK i każdy warunek po OK mają teraz przypadek: `r5-late-arrow`, `r5-not-stopped`, `r5-ring-lost`, `r5-guard-gone-after-ok`, `r5-next-in-ring-wait`, `r5-guard-gone-before-ok`. `Test-WatchR5`, `Test-NextLeft` i `Stop-OnNextEpisode` są teraz w `tools/check-netflix-dpad/steps-14-watch-levels.ps1` (limit 600 linii pliku kroku). Żywego dowodu R5 dalej nie ma: w 7 żywych przebiegach 13.10 krok 14 nie zobaczył przycisku. Rozstrzygnie to DW-371.
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: w epic-osk bramka regresji w `verify` wpisów 8.4, 8.9 (gdy zmiana dotyka `web/page`), 8.12 i sweepu 8.11: `tools/check-netflix-dpad.ps1` kończy się kodem 0 albo ma nie dotyczy z powodem, a plan notuje, czy ten objaw wrócił, i dopisuje tu `Update` (Decision w Notes `epic-osk.md` z tą datą).
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-netflix-player` (był: epic-osk (obserwacja kontroli D-pada: wpisy, które uruchamiają `tools/check-netflix-dpad.ps1`, sprawdzają w dowodzie, cz); obserwacje kontroli D-pada i pauzy oraz żywe pomiary na koncie Netflixa przy pracy nad `web/page` i odtwarzaczem.
Update 2026-11-27 (auto), Sofia, inception epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): bilet 13.10 (kontrola D-pada na `watch`).

### DW-148: Po kliku OK w `player-skip-intro` przy wstrzymanym wideo odtwarzacz Netflixa stał, a 8 `trustedKeyDispatched` trzymanej strzałki dało 0 przewinięć (S3, przebieg 2); nie wiadomo, czy to odtwarzacz Netflixa, czy MediaStation.
origin: przegląd budowy 7.34 (`deferred` we frontmatter planu), przeniesione tu przez przegląd niezależny 7.34, plan `tickets/epic-netflix-dpad/tickets/bug-na-watch-pierwsze-ok-nie-pauzuje-a-strzaki-nie-przewijaja-w-plan.md`; 2026-11-07 (auto)
location: web/page/drivers/netflix/driver.ts:526 (gałąź `prompt.click()` OK)
severity: medium (unverified)
reason: Dowody `netflix-dpad-evidence-20261106-222235`. Od 7.34 strażnik kroku 14 zatrzymuje ten klik, więc kontrola nie może już tego pokazać. Rozstrzygnie jeden przebieg z pozycją w czołówce: pauza, OK na przycisku pominięcia, potem strzałki. Kontrola sama nie ustawia takiego stanu konta, a przesunięcie prawdziwego konta w czołówkę to decyzja użytkownika.
owner: none; Build lead albo odbiór epiki na UM760 decyduje, czy puścić ten scenariusz
status: done 2026-11-09
resolution: 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: plan odbioru `tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md`, przebieg 2 (UM760, HEAD `8a33bf6`), S16: po kliku pominięcia czołówki przy pauzie trzymana strzałka w prawo przewijała (27 × `trustedKeyDispatched ArrowRight`, position 328,0 → 359,5 s), więc MediaStation nie blokuje przewijania. Zamknięte przez PO.

### DW-149: `BrowserHostTests.Smoke_without_watch_fails_at_the_navigation_deadline_and_closes_the_browser` pada w pełnym `dotnet test` na UM760 (`navigationTimeout` zamiast oczekiwanego `errorScreen`), a sam przechodzi.
origin: przegląd niezależny 7.34, plan `tickets/epic-netflix-dpad/tickets/bug-na-watch-pierwsze-ok-nie-pauzuje-a-strzaki-nie-przewijaja-w-plan.md`, Independent review; 2026-11-07 (auto)
location: tests/MediaStation.Core.Tests/BrowserHostTests.Smoke.cs:209-230 (po 7.38: :253-287)
severity: medium
reason: Ran on UM760 2026-11-07 po poprawkach przeglądu 7.34: pełny `dotnet test` miał 1 z 2711 testów czerwony w 3 z 4 przebiegów (pierwszy przeszedł), zawsze ten test; sam z `--filter` 5 z 5 zielonych. C# jest ten sam na gałęzi 7.34, jej merge-base 0ed2f5a i master 9a1bd96 (`git diff --stat` pusty dla `src/` i `tests/`), więc kontrola scalenia `dotnet test` jest czerwona także dla master. Prawdopodobnie wyścig pod obciążeniem: test wstawia wiązanie ekranu `error` i przesuwa sztuczny czas do terminu nawigacji, nie czekając na obsłużenie ekranu, więc termin może wygrać (niepotwierdzone). Nie wynika z 7.34 (tylko `tools/` i `web/`).
owner: none; Build lead decyduje, czy do poprawki blokuje to scalenia
status: done 2026-11-08
resolution: bug 7.38 (`tickets/epic-netflix-dpad/tickets/bug-test-smoke-without-watch-fails-at-the-navigation-deadline-an-plan.md`). Wyścig w teście, potwierdzony: ran on UM760 2026-11-08, pod obciążeniem CPU (24 procesy busy-loop na 12 rdzeniach) pierwszy przebieg testu w świeżym procesie padał w 29 z 30 procesów (kopia z pomiarem 30 z 30), zawsze `navigationTimeout` z ekranem `error` jeszcze niewysłanym do runnera w chwili skoku zegara; kod smoke obsługuje ekran, który jest w kanale przed terminem, poza samą granicą terminu (runner przy `ReadAsync` sprawdza anulowanie przed zdjęciem elementu; przy prawdziwym zegarze to tylko nazwa powodu porażki w chwili terminu, plan 7.38). Test wstrzymuje teraz odpowiedź `Page.navigate`, czeka, aż `hello` i `error` są u runnera, i dopiero wtedy zwalnia start, więc termin nawigacji powstaje po ekranie; ekran przychodzi więc przed potwierdzeniem startu, nie w fazie `Navigating` (tę kolejność pokrywają `SmokeFlowTests.Phases`). Asercje bez zmian, a komunikat porażki podaje raport, wysłane fakty, metody CDP i wstrzymane odpowiedzi. Po zmianie to samo odtworzenie 0 z 30 i 0 z 200, a 5 kolejnych pełnych `dotnet test` kod 0 (2711 / 2711).

### DW-150: In one live run of tools/check-netflix-dpad.ps1, step 11 found `before-search: the page saw keydown x24`: 24 key events reached the page during steps 3-7, with no cause in the code.
origin: story 7.35, plan `tickets/epic-netflix-dpad/tickets/story-kontrola-d-pada-przechodzi-trzy-razy-z-rzedu-rzadkie-problem-plan.md`, Design Notes; 2026-11-08 (auto)
location: tools/check-netflix-dpad/steps-11-search.ps1 (Assert-PageSilent before-search); product key hook (InputPolicy.ShouldSwallow) and web/page/runtime/raw-keys.ts
severity: low
reason: Evidence netflix-dpad-evidence-20261107-210605 (diagnostic run of 7.34, UM760): step 8 (difference) 0 and `raw-keys-browse` 0, so the 24 events came in steps 3-7; 24 is the delivery count of the held arrow of step 6. The MediaStation hook swallows the arrows in `app`+`web` and raw-keys.ts lets them through only over a text field and on `/watch`, so the code gives no path. 1 of 92 folders before 7.35, 0 in its 7 runs (netflix-dpad-evidence-20261108-010439, -010924, -011404, -025419, -025959, -030445, -030931): 1 of 99. Since 7.35 the problem carries the key breakdown (`[ArrowRight x24; trusted 24; field 0]`) and a `page-keys` record, so the next occurrence shows the key, `isTrusted` and whether the target was a field.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: odbiór epiki 7, S3: bez wystąpienia.
Update 2026-11-10 (auto), budowa 12.8: przebieg `tools/check-netflix-dpad.ps1` na UM760 (`netflix-dpad-evidence-20261110-082434`, kod 0, `VERDICT PASS`): brak problemu `saw keydown` w `before-search` (`problems []`).
Update 2026-11-10 (auto), budowa 12.9: dwa przebiegi `tools/check-netflix-dpad.ps1` na UM760 (`netflix-dpad-evidence-20261110-092133` i `-095720`, oba kod 0, `VERDICT PASS`, `problems []`, `excluded []`): brak problemu `saw keydown` w `before-search` (`problems []`).
Update 2026-11-11 (auto), budowa 12.14: przebieg `tools/check-netflix-dpad.ps1` na UM760 (`netflix-dpad-evidence-20261111-012606`, kod 0, `VERDICT PASS`, `problems []`, `excluded []`): brak problemu `saw keydown` w `before-search`.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: odbiór na UM760 nie uruchamiał kontroli D-pada (decyzja planu), a 6 przebiegów epiki 12 dało kod 0 bez objawu. Obserwacja przechodzi do epic-osk, która zmienia driver i uruchamia tę kontrolę jako bramkę regresji.
owner: initiative-headless-tests
status: open
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: w epic-osk bramka regresji w `verify` wpisów 8.4, 8.9 (gdy zmiana dotyka `web/page`), 8.12 i sweepu 8.11: `tools/check-netflix-dpad.ps1` kończy się kodem 0 albo ma nie dotyczy z powodem, a plan notuje, czy ten objaw wrócił, i dopisuje tu `Update` (Decision w Notes `epic-osk.md` z tą datą).
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-netflix-player` (był: epic-osk (obserwacja kontroli D-pada: wpisy, które uruchamiają `tools/check-netflix-dpad.ps1`, sprawdzają w dowodzie, cz); obserwacje kontroli D-pada i pauzy oraz żywe pomiary na koncie Netflixa przy pracy nad `web/page` i odtwarzaczem.
Update 2026-11-27 (auto), Sofia, inception epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): bez biletu: obserwacja; każdy wpis epiki, który uruchamia `tools/check-netflix-dpad.ps1`, sprawdza w dowodzie, czy objaw wrócił, i dopisuje tu `Update`.
Update 2026-11-29 (auto), Dev 13.15 [ticket 13.15], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): To obserwacja `tools/check-netflix-dpad.ps1`. Sweep 13.15 tego nie sprawdza: live checks off by user decision 2026-11-29. Wpis nie ma kodu do zmiany. Nowy właściciel: zbiorczy odbiór na UM760 (zmieni go zamknięcie epiki przez Sofię). Zamyka wpis: przebieg tej kontroli bez `saw keydown`.
Update 2026-11-29 (auto), Sofia, zamknięcie epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-netflix-player); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-151: `FocusEngine.recover` finds the lost ring's row by its index among the rows with `identity`, so a redraw that adds or removes a carousel row above it searches another row, where the same title (Top 10, Continue watching) can take the ring.
origin: independent review of story 7.35, plan `tickets/epic-netflix-dpad/tickets/story-kontrola-d-pada-przechodzi-trzy-razy-z-rzedu-rzadkie-problem-plan.md`, Independent review; 2026-11-08 (auto)
location: web/page/runtime/focus.ts (`identityIndex`, `recoverOnce`); web/page/drivers/netflix/driver.ts (`carouselRows`); tools/check-netflix-dpad/page-expressions.ps1 (`msWalkRow` from the positional `data-uia` `carousel-row-section-N`)
severity: low
reason: The only live redraw (netflix-dpad-evidence-20261106-222235) re-rendered the page to its first state (cards 289 -> 81), and rows lazily mounted below the ring do not shift its index, so the index matched there. Netflix has no row id known to the driver: `carousel-row-section-N` is positional too. A stable row identity (a list id or the heading) needs a DOM measurement of a redraw with rows changed above the ring. The check's title walk keys its row by the same positional `data-uia`, so the same redraw would give `title distance unknown`, not a false pass.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: S10 odbioru epiki 7: ramka po przerysowaniu rzędu nie znikała i nie przeskakiwała.
Update 2026-11-10 (auto), budowa 12.8: przebieg `tools/check-netflix-dpad.ps1` na UM760 (`netflix-dpad-evidence-20261110-082434`, kod 0, `VERDICT PASS`): brak rekordu `ring-gap`, więc żadna luka ringu dłuższa niż jeden odczyt; przerysowania z innymi rzędami nad ringiem przebieg nie pokazał.
Update 2026-11-10 (auto), budowa 12.9: dwa przebiegi `tools/check-netflix-dpad.ps1` na UM760 (`netflix-dpad-evidence-20261110-092133` i `-095720`, oba kod 0, `VERDICT PASS`, `problems []`, `excluded []`): brak rekordu `ring-gap`.
Update 2026-11-11 (auto), budowa 12.14: przebieg `tools/check-netflix-dpad.ps1` na UM760 (`netflix-dpad-evidence-20261111-012606`, kod 0, `VERDICT PASS`, `problems []`, `excluded []`): brak rekordu `ring-gap`.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: odbiór na UM760 nie uruchamiał kontroli D-pada (decyzja planu), a 6 przebiegów epiki 12 dało kod 0 bez objawu. Obserwacja przechodzi do epic-osk, która zmienia driver i uruchamia tę kontrolę jako bramkę regresji.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: w epic-osk bramka regresji w `verify` wpisów 8.4, 8.9 (gdy zmiana dotyka `web/page`), 8.12 i sweepu 8.11: `tools/check-netflix-dpad.ps1` kończy się kodem 0 albo ma nie dotyczy z powodem, a plan notuje, czy ten objaw wrócił, i dopisuje tu `Update` (Decision w Notes `epic-osk.md` z tą datą).
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-netflix-player` (był: epic-osk (obserwacja kontroli D-pada: wpisy, które uruchamiają `tools/check-netflix-dpad.ps1`, sprawdzają w dowodzie, cz); obserwacje kontroli D-pada i pauzy oraz żywe pomiary na koncie Netflixa przy pracy nad `web/page` i odtwarzaczem.
Update 2026-11-27 (auto), Sofia, inception epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): bez biletu: przerysowania z innymi wierszami nad ringiem nie da się wywołać; fakt odzyskania ringu z biletu 13.13 (DW-154) pokaże, kiedy recover działa.
Update 2026-11-29 (auto), budowa 13.13, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): fakt `ringRecovered {during}` istnieje (log `pageRingRecovered` na `info`). Obserwacja zostaje otwarta: plan 13.13 zapisuje, czy rekord dowodu miał `pageRingRecovered`, a przerysowania z innymi wierszami nad ringiem nadal nie da się wywołać.
Update 2026-11-29 (auto), Dev 13.15 [ticket 13.15], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): To obserwacja `tools/check-netflix-dpad.ps1`. Sweep 13.15 tego nie sprawdza: live checks off by user decision 2026-11-29. Wpis nie ma kodu do zmiany. Nowy właściciel: zbiorczy odbiór na UM760 (zmieni go zamknięcie epiki przez Sofię). Zamyka wpis: `pageRingRecovered` w logu po przerysowaniu wiersza.
Update 2026-11-29 (auto), Sofia, zamknięcie epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `backlog po MVP` (był: epic-netflix-player); zmiana zachowania produktu bez epiki w MVP; Program Lead przydziela ją inicjatywie albo wpisowi backlogu.

### DW-152: The title walk of steps 5 and 6 (`$MarkTemplate`) dedups a row's titles by first occurrence in DOM order, so a title listed twice outside a circular row's clone cycle gives wrong steps, and a ring jump between elements of the same title counts as no move.
origin: independent review of story 7.35, plan `tickets/epic-netflix-dpad/tickets/story-kontrola-d-pada-przechodzi-trzy-razy-z-rzedu-rzadkie-problem-plan.md`, Independent review; 2026-11-08 (auto)
location: tools/check-netflix-dpad/page-expressions.ps1 (`msWalkStep`); tools/check-netflix-dpad/steps-03-07-browse.ps1 (Assert-TitleStep per key)
severity: low
reason: By the decision of 2026-11-07 (Sofia, auto) the same `href` is the same card, so a jump to a clone is invisible to the per-key reads by design; the settled reads still assert `onScreen`, so a ring left on an off-screen clone is red. A row that repeats a title at distant positions (e.g. 1,2,3,1,4) would make a single right count -2 then +3, a false red. Not seen live: the target rows had 9-14 distinct titles with no repeat outside a cycle, and check-title-walk.test.ts covers only aligned cycles.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: odbiór epiki 7, S3: bez wystąpienia.
Update 2026-11-10 (auto), budowa 12.8: przebieg `tools/check-netflix-dpad.ps1` na UM760 (`netflix-dpad-evidence-20261110-082434`, kod 0, `VERDICT PASS`): brak problemu `moved N titles` (kroki 5 i 6 bez problemu).
Update 2026-11-10 (auto), budowa 12.9: dwa przebiegi `tools/check-netflix-dpad.ps1` na UM760 (`netflix-dpad-evidence-20261110-092133` i `-095720`, oba kod 0, `VERDICT PASS`, `problems []`, `excluded []`): brak problemu `moved N titles` (kroki 5 i 6 bez problemu).
Update 2026-11-11 (auto), budowa 12.14: przebieg `tools/check-netflix-dpad.ps1` na UM760 (`netflix-dpad-evidence-20261111-012606`, kod 0, `VERDICT PASS`, `problems []`, `excluded []`): brak problemu `moved N titles` (kroki 5 i 6 bez problemu).
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: odbiór na UM760 nie uruchamiał kontroli D-pada (decyzja planu), a 6 przebiegów epiki 12 dało kod 0 bez objawu. Obserwacja przechodzi do epic-osk, która zmienia driver i uruchamia tę kontrolę jako bramkę regresji.
owner: epic-netflix-player
status: done 2026-11-28
resolution: story 13.10: `$MarkTemplate` w `tools/check-netflix-dpad/page-expressions.ps1`; przypadki DW-152 w `web/page/drivers/netflix/check-title-walk.test.ts` (rząd `1,2,3,1,4,5,6,7`, skok −3, rząd kołowy bez zmian) przechodzą, a bez nowej reguły padają (UM760, 2026-11-28).
Update 2026-11-28 (auto), Dev 13.10 [ticket 13.10], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): `msWalkStep` liczy krok po elementach (`msWalkEl`, `msWalkPos`), a modulo okresu tylko w rzędzie z cyklem (okres równy liczbie różnych tytułów); tytuł powtórzony poza cyklem klonów liczy elementy, a skok ringu między jego dwoma elementami daje krok −3 zamiast 0.
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: w epic-osk bramka regresji w `verify` wpisów 8.4, 8.9 (gdy zmiana dotyka `web/page`), 8.12 i sweepu 8.11: `tools/check-netflix-dpad.ps1` kończy się kodem 0 albo ma nie dotyczy z powodem, a plan notuje, czy ten objaw wrócił, i dopisuje tu `Update` (Decision w Notes `epic-osk.md` z tą datą).
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-netflix-player` (był: epic-osk (obserwacja kontroli D-pada: wpisy, które uruchamiają `tools/check-netflix-dpad.ps1`, sprawdzają w dowodzie, cz); obserwacje kontroli D-pada i pauzy oraz żywe pomiary na koncie Netflixa przy pracy nad `web/page` i odtwarzaczem.
Update 2026-11-27 (auto), Sofia, inception epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): bilet 13.10 (kontrola D-pada na `watch`).

### DW-153: The check's keydown breakdown (`msKeys`) records no modifiers and no `repeat`, and `isTrusted` is true for CDP `Input.dispatchKeyEvent` too, so DW-150 and DW-126 may stay unexplained after their next occurrence.
origin: independent review of story 7.35, plan `tickets/epic-netflix-dpad/tickets/story-kontrola-d-pada-przechodzi-trzy-razy-z-rzedu-rzadkie-problem-plan.md`, Independent review; 2026-11-08 (auto)
location: tools/check-netflix-dpad/helpers.ps1 (Install-Recorder, Get-KeysBreakdown); web/page/runtime/raw-keys.ts (keys with ctrl, alt or meta pass)
severity: low
reason: raw-keys.ts lets a navigation key with ctrl, alt or meta through, and the check taps Alt in Set-Front, so an arrow seen with Alt still down is the one path the code allows; the breakdown would show it only as `ArrowRight`, trusted. Adding `m` (modifiers) and `r` (`repeat`) to each entry and to the breakdown is a small change to the recorder and to check-recorder.test.ts; it was left out of 7.35 so that the review did not grow the recorder after its live runs.
owner: none; next change to the recorder, or the next `saw keydown` problem
Update 2026-11-08 (story 7.39, ran on UM760): każdy wpis `msKeys` w Install-Recorder ma teraz `m` (wciśnięte modyfikatory: `ctrl`, `alt`, `shift`, `meta`, złączone `+`, '' bez nich) i `r` (`repeat`), a Get-KeysBreakdown je drukuje: `[ArrowRight x24; isTrusted 24; field 0; repeat 23; modifiers none]`, `... modifiers alt x1]`. `isTrusted` występuje pod nazwą właściwości, nie jako dowód źródła, bo CDP `Input.dispatchKeyEvent` też go ustawia; rekord `page-keys` niesie też rozbicie. Pokrycie: web/page/drivers/netflix/check-recorder.test.ts i tools/check-dpad-title-steps.ps1. DW-126 i DW-150 zostają otwarte: następny zabłąkany keydown pokaże swoje modyfikatory i repeat.
status: done 2026-11-08

### DW-154: The product logs nothing when it recovers the ring after a row redraw, so no live run can show that `FocusEngine.recover` ever fired.
origin: independent review of story 7.35, plan `tickets/epic-netflix-dpad/tickets/story-kontrola-d-pada-przechodzi-trzy-razy-z-rzedu-rzadkie-problem-plan.md`, Independent review; 2026-11-08 (auto)
location: web/page/runtime/focus.ts (`recover`); web/page/drivers/netflix/driver.ts (onTick, onAction); AD-7 bridge messages
severity: low
reason: The redraw happened in 2 of 92 runs before 7.35 and in none of its runs, and recovery rests on jsdom fixtures only (DW-128). The check's `ring-gap` record shows only a gap longer than one read. A host log entry needs a new bridge fact or a field on an existing one (a contract change, AD-7), so it is outside a review patch; console.info is not an option, because Assert-PageSilent counts `[MediaStation]` entries.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: S10 odbioru epiki 7 bez widocznego objawu; log odzyskania nadal nie istnieje.
Update 2026-11-10 (auto), budowa 12.8: przebieg `tools/check-netflix-dpad.ps1` na UM760 (`netflix-dpad-evidence-20261110-082434`, kod 0, `VERDICT PASS`): bez widocznego objawu (brak rekordu `ring-gap`); log odzyskania nadal nie istnieje.
Update 2026-11-10 (auto), budowa 12.9: dwa przebiegi `tools/check-netflix-dpad.ps1` na UM760 (`netflix-dpad-evidence-20261110-092133` i `-095720`, oba kod 0, `VERDICT PASS`, `problems []`, `excluded []`): bez widocznego objawu (brak rekordu `ring-gap`); log odzyskania nadal nie istnieje.
Update 2026-11-11 (auto), budowa 12.14: przebieg `tools/check-netflix-dpad.ps1` na UM760 (`netflix-dpad-evidence-20261111-012606`, kod 0, `VERDICT PASS`, `problems []`, `excluded []`): bez widocznego objawu (brak rekordu `ring-gap`); log odzyskania nadal nie istnieje.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: odbiór na UM760 nie uruchamiał kontroli D-pada (decyzja planu), a 6 przebiegów epiki 12 dało kod 0 bez objawu. Obserwacja przechodzi do epic-osk, która zmienia driver i uruchamia tę kontrolę jako bramkę regresji.
owner: epic-netflix-player
status: done 2026-11-29 (ticket 13.13)
resolution: Fakt `ringRecovered {during: action|tick}` (AD-7, Core: `PageRingRecovered`) wysyła PageRuntime po każdym udanym `FocusEngine.recover` (`createFocusEngine(win, onRecovered)`), a host loguje `pageRingRecovered {appId, during}` na `info`, bez Eventu. Dowód: `BrowserHostTests.RingRecovered` i schemat `page-ring-recovered` (dotnet test 5470, 0 porażek), `focus.test.ts` (wywołanie po recover) i `focus-rerender.test.ts` (fakty `tick` i `action`, brak faktu przy braku wyniku i po samej mutacji; npm test 2390, 0 porażek). Żywy wpis w logu nie był mierzony (żywe kontrole wyłączone decyzją użytkownika 2026-11-29); obserwacja zostaje w DW-151.
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: w epic-osk bramka regresji w `verify` wpisów 8.4, 8.9 (gdy zmiana dotyka `web/page`), 8.12 i sweepu 8.11: `tools/check-netflix-dpad.ps1` kończy się kodem 0 albo ma nie dotyczy z powodem, a plan notuje, czy ten objaw wrócił, i dopisuje tu `Update` (Decision w Notes `epic-osk.md` z tą datą).
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-netflix-player` (był: epic-osk (obserwacja kontroli D-pada: wpisy, które uruchamiają `tools/check-netflix-dpad.ps1`, sprawdzają w dowodzie, cz); obserwacje kontroli D-pada i pauzy oraz żywe pomiary na koncie Netflixa przy pracy nad `web/page` i odtwarzaczem.
Update 2026-11-27 (auto), Sofia, inception epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): bilet 13.13; decyzja o fakcie mostu (AD-7) w bilecie 13.3 (Winston).

### DW-155: W dwóch testach przebiegu smoke z hostem `AdvanceTo` może przesunąć zegar, zanim nowo wysłany ekran dotrze do automatu, więc OK idzie na poprzedni ekran.
origin: przegląd niezależny 7.38, plan `tickets/epic-netflix-dpad/tickets/bug-test-smoke-without-watch-fails-at-the-navigation-deadline-an-plan.md`, Independent review; 2026-11-08 (auto)
location: tests/MediaStation.Core.Tests/BrowserHostTests.Smoke.cs (`Smoke_picks_the_profile_plays_pauses_backs_out_and_closes_the_browser`: `AdvanceTo` 2 × i 4 × `ActionInterval`; `Smoke_without_the_gate_plays_pauses_backs_out_and_closes_the_one_browser_without_the_profile_step`: 3 × `ActionInterval`)
severity: low
reason: Termin, na który te `AdvanceTo` czekają, nastawia tik OK poprzedniego ekranu (`_nextTick = now + ActionInterval`), zanim test wyśle `browse` albo `modal`, więc pod obciążeniem skok zegara może wyprzedzić nowy ekran (ta sama klasa wyścigu co DW-149; plan 7.38 w kryterium 3 mówił inaczej). Dziś wynik się zbiega: OK trafia na `profiles` albo `browse` zamiast na następny ekran, liczba akcji i typy `Evaluates` są te same, a żaden ekran nie dochodzi do `MaxOksPerScreen` (3). Samo czekanie na ekran w `PostedAll` zawęża okno, ale go nie zamyka (runner sprawdza anulowanie w `ReadAsync` przed zdjęciem elementu); pełne domknięcie wymaga punktu zaczepienia w `SmokeRunner` („fakt obsłużony”). Nie widziano porażki.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: sweep epiki 12 razem z DW-68.
owner: epic-netflix-stabilization, wpis 10 (Refactor sweep)
status: done 2026-11-10
resolution: 2026-11-10 (auto), budowa 12.10 (ran on UM760): `SmokeRunner.Handled` (`internal`, `Volatile.Read`, `Interlocked.Increment` po `flow.Handle`), a `WaitScreenHandled` w `tests/MediaStation.Core.Tests/BrowserHostTests.Smoke.cs` w obu testach czeka po wysłaniu ekranu, aż fakt ekranu jest w `PostedAll` i runner obsłużył co najmniej tyle faktów, ile wysłano, dopiero potem `AdvanceTo`. Licznik w `Post` odrzucony: kolejka jest pusta także między zdjęciem faktu a `Handle`. `dotnet test` zielone (2908), 15 powtórzeń testów smoke (8 testów) bez porażki.

### DW-156: Krok 14 kontroli D-pada czasem kończy się problemem `watch-keys-paused-left` (pozycja po strzałce w lewo na pauzie poza oczekiwanym zakresem), bez wpisu DW i bez wyjaśnienia.
origin: przegląd buildu 7.39 (blind 5, medium, defer), plan `tickets/epic-netflix-dpad/tickets/story-krok-17-kontroli-d-pada-obsuguje-bramke-profili-po-wyczyszcz-plan.md`, Review Triage Log; wpis przez Build leada 2026-11-08 (auto)
location: tools/check-netflix-dpad.ps1, krok 14 (`watch-keys-paused-left`); web/page/drivers/netflix (przewijanie strzałkami na `/watch`)
severity: medium
reason: Przebieg `netflix-dpad-evidence-20261108-081957` (UM760, kod gałęzi 7.39, obok pełnych `dotnet test` przeglądu 7.38): `watch-keys-paused-left: t is 3294.209, expected from 3273.209 to 3284.709`, czyli pozycja ok. 10–20 s za zakresem, jakby strzałka w lewo nie zadziałała albo odtwarzanie szło dalej. To samo w `20261031-223856`, `20261031-233446`, `20261106-013906`, `20261106-015734`. 7.39 nie dotyka kroku 14; 7.34 naprawiło pierwsze OK i strzałki w tym kroku, ale ten wariant wraca rzadko. Przy kodzie 1 może trafić do S3 kolejnego odbioru.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: rozbicie częstości (retro epic-netflix-dpad, wersja 4, S4, A29): na obecnej asercji kroku 14 (od 7.34, foldery dowodów od `20261107-213130` do `20261108-083549`) objaw wystąpił w 1 z 21 przebiegów (`20261108-081957`, obok pełnych `dotnet test` Build 7.38), z `paused=True`, `keydown` 2 → 3 (strzałka dotarła do strony) i `t` po strzałce w lewo równym `t` po prawej (`3294.209`), czyli odtwarzacz nie przewinął; przyczyna nieznana. Cztery starsze foldery to co innego: `20261031-223856` i `-233446` to starsza asercja (powrót do `t0`, okno symetryczne), przy której strzałka w lewo przewinęła o 11,9 i 19,3 s, a przy obecnych granicach oba odczyty mieszczą się w zakresie; `20261106-013906` i `-015734` to kaskada bugu 7.34 (pierwsze OK nie pauzuje), naprawionego. Waga `medium` z „5 wystąpień” była zawyżona (retro P7). Odbiór epiki 7, S3: 3 przebiegi bez tego problemu. Kontrole epiki 12 zapisują w dowodzie, czy objaw wrócił.
Update 2026-11-10 (auto), budowa 12.8: przebieg `tools/check-netflix-dpad.ps1` na UM760 (`netflix-dpad-evidence-20261110-082434`, kod 0, `VERDICT PASS`): objaw nie wrócił: krok 14 bez problemu `[14] watch-keys-paused-left` (`problems []`, `excluded []`).
Update 2026-11-10 (auto), budowa 12.9: dwa przebiegi `tools/check-netflix-dpad.ps1` na UM760 (`netflix-dpad-evidence-20261110-092133` i `-095720`, oba kod 0, `VERDICT PASS`, `problems []`, `excluded []`): objaw nie wrócił: krok 14 bez problemu `[14] watch-keys-paused-left`, więc wykluczenie nie było potrzebne.
Update 2026-11-10 (auto), przegląd 12.9: przebieg `tools/check-netflix-dpad.ps1` na UM760 (`netflix-dpad-evidence-20261110-103335`, kod 0, `VERDICT PASS`, `problems []`, `excluded []`): objaw nie wrócił.
Update 2026-11-11 (auto), budowa 12.14: przebieg `tools/check-netflix-dpad.ps1` na UM760 (`netflix-dpad-evidence-20261111-012606`, kod 0, `VERDICT PASS`, `problems []`, `excluded []`): objaw nie wrócił: krok 14 bez problemu `[14] watch-keys-paused-left`.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: odbiór na UM760 nie uruchamiał kontroli D-pada (decyzja planu), a 6 przebiegów epiki 12 dało kod 0 bez objawu. Obserwacja przechodzi do epic-osk, która zmienia driver i uruchamia tę kontrolę jako bramkę regresji. Decyzja (retro rundy 1, F5): wpis zostaje otwarty jako obserwacja (1 z 25 przebiegów od 7.34), bez zamknięcia jako niewracający.
Update 2026-11-14 (auto), budowa 8.9 [ticket 8.9], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): krok 14 `tools/check-netflix-dpad.ps1` był raz czerwony na `watch-keys-held` (2 skoki zamiast co najmniej 3 w serii przytrzymanej strzałki), a w powtórzonym przebiegu bez zmiany kodu zielony (`netflix-dpad-evidence-20261114-073939`, kod 0). Ta sama rodzina niestabilnych pomiarów kroku 14 co `watch-keys-paused-left`; zmiana 8.9 nie dotyka `web/page` ani odtwarzacza.
owner: initiative-headless-tests
status: open
Update 2026-11-28 (auto), Dev 13.10 [ticket 13.10], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): krok 14 zapisuje w każdym przebiegu rekord `watch-keys-paused-left` z polami `before` (`t`, `paused`, `readyState`, `seeking`, `keydown`), `sinceRightMs`, `series` (próbki z oczekiwania), `after`, `dispatched`, `landed`, `bounds`, `inTime` i `outcome` (`seek`, `no-key`, `no-seek`, `played-on`, `out-of-bounds`); problem ma `outcome` na końcu komunikatu. Klasyfikacja jedynego wystąpienia (`netflix-dpad-evidence-20261108-081957`: `paused` true, `keydown` 2 → 3, `t` 3294,209 przed i po 5 s) to `no-seek`: strzałka doszła do strony, a odtwarzacz Netflixa nie przewinął. Decyzja (auto): kontrola tego nie naprawia, bo powtórka strzałki ukryłaby objaw przed bramką; krok zostaje znanym czerwonym krokiem z DW-156. Żywe przebiegi z rekordem: `netflix-dpad-evidence-20261128-204650` (kod 0, `VERDICT PASS`): `outcome` `seek`, `dispatched` 1, `sinceRightMs` 202, 4 próbki serii (`t` 9,093 → 0, granice −11,907 do 0,5); `-211838` (czerwony przez `foregroundDenied` w kroku 13, krok 14 czysty): `seek`, `sinceRightMs` 242; `-212550` (kod 0): `seek`, `sinceRightMs` 216. Limit 10 s drogi powrotnej z 8.21 #3 (`watch-keys-held: 10.04 s from t0 after 0 presses`, `20261115-125709`): pętla kończyła się bez naciśnięcia w odczycie ≤ 10 s, a wideo grało dalej; teraz `offset` to odległość z odczytu, który zakończył pętlę, a odczyt po oczekiwaniu idzie do wyniku jako `offsetAfter` (w przebiegu `20261128-204650`: 3,92 i 3,92). Wpis zostaje otwarty: jedno wystąpienie `no-seek` nie ma jeszcze rekordu z nowego pola, więc przyczyna po stronie Netflixa czeka na następne wystąpienie.
Update 2026-11-28 (auto), Review 13.10 [ticket 13.10], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): cztery przebiegi etapu weryfikacji 13.10 mają rekord `watch-keys-paused-left` z `outcome` `seek`: `netflix-dpad-evidence-20261128-214724` (`sinceRightMs` 242), `-215424` (242), `-220116` (217), `-220816` (291). Przegląd dodał wynik `prompt` (przycisk zakończył oczekiwanie; problem wtedy się nie liczy) i zawęził `played-on` do `paused` false: przewinięcie do przodu na pauzie to teraz `out-of-bounds`.
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: w epic-osk bramka regresji w `verify` wpisów 8.4, 8.9 (gdy zmiana dotyka `web/page`), 8.12 i sweepu 8.11: `tools/check-netflix-dpad.ps1` kończy się kodem 0 albo ma nie dotyczy z powodem, a plan notuje, czy ten objaw wrócił, i dopisuje tu `Update` (Decision w Notes `epic-osk.md` z tą datą).
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-netflix-player` (był: epic-osk (obserwacja kontroli D-pada: wpisy, które uruchamiają `tools/check-netflix-dpad.ps1`, sprawdzają w dowodzie, cz); obserwacje kontroli D-pada i pauzy oraz żywe pomiary na koncie Netflixa przy pracy nad `web/page` i odtwarzaczem. E2E 8.21 #3: `watch-keys-paused-left` 10,04 s przy limicie 10 s (P8.21), #4 9,35 s; to drugi raz bez własnego wpisu DW, więc obserwacja zostaje otwarta.
Update 2026-11-27 (auto), Sofia, inception epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): bilet 13.10 (rekordy `watch-keys-paused-left` i przyczyna).
Update 2026-11-29 (auto), Dev 13.15 [ticket 13.15], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): To obserwacja `tools/check-netflix-dpad.ps1`. Sweep 13.15 tego nie sprawdza: live checks off by user decision 2026-11-29. Wpis nie ma kodu do zmiany. Nowy właściciel: zbiorczy odbiór na UM760 (zmieni go zamknięcie epiki przez Sofię). Zamyka wpis: rekord `watch-keys-paused-left` z `outcome`.
Update 2026-11-29 (auto), Sofia, zamknięcie epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-netflix-player); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-157: S3 planu odbioru przyjmuje kod 2 kontroli D-pada tylko z `noGate`/`promptGaps`, a od 7.39 kod 2 daje też `loginGap` kroku 17.
origin: przegląd buildu 7.39 (blind 1, low, defer), plan `tickets/epic-netflix-dpad/tickets/story-krok-17-kontroli-d-pada-obsuguje-bramke-profili-po-wyczyszcz-plan.md`, Review Triage Log; wpis przez Build leada 2026-11-08 (auto)
location: _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md:84 (S3)
severity: low
reason: Plan odbioru należy do sesji `fp-acceptance` (Notes epiki, 2026-11-07), więc build go nie zmienia. Bez poprawki przebieg z bramką profili po wyczyszczeniu ciasteczek (4 z 72 przebiegów) da w S3 kod 2 z `loginGap`, którego kryterium S3 nie zna.
Update 2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad: plan odbioru epiki 7 jest wykonany; S3 przebiegu 2 nie miał `loginGap`. Reguła S3 zostaje do przygotowania kolejnego planu, razem z DW-158.
Update 2026-11-11 (auto), Acceptance: reguła S3 zapisana w Uwagach planu `tickets/epic-netflix-stabilization/epic-netflix-stabilization-um760-acceptance.md` („Reguły planu”): kod 2 kontroli D-pada wyłącznie z `noGate`, `promptGaps` albo `loginGap` i bez problemów jest dopuszczalny; plan epiki 12 nie uruchamia jednak `check-netflix-dpad.ps1` (S3 epiki 7 nie wraca, 12.14 ma żywy przebieg `-012606` kod 0). Wpis do zamknięcia przy zamknięciu epiki.
owner: sesja `fp-acceptance` przygotowująca kolejny plan odbioru (epic-netflix-stabilization)
status: done 2026-11-11
resolution: 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: reguła S3 (kod 2 kontroli D-pada wyłącznie z `noGate`, `promptGaps` albo `loginGap` i bez problemów) jest zapisana w Uwagach planu odbioru epiki 12 („Reguły planu”), który jest wzorem kolejnych planów; kodu do zmiany nie ma. Zamknięte przez PO.

### DW-158: Asercje planu odbioru epic-netflix-dpad dały fałszywe porażki: S18 z kolejnością odwrotną do Expected, S9 z oknem logu, które nie objęło próby, oraz wpisy przez `--exit-code`, bo `fill` nie rozwija skrótu HOME ani liczby z asercji S32.
origin: odbiór epic-netflix-dpad na UM760, plan odbioru `tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md`, przebieg 2 (UM760, HEAD `8a33bf6`); zamknięcie epiki 2026-11-09 (auto), Sofia
location: .agents/skills/fp-acceptance (przygotowanie planu i `fill`); tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md, S9, S11, S18, S22, S24, S32
severity: low
reason: S18: asercja `A check HOME E pagePauseDelivered E pauseResolved --ordered` stawia Home przed pauzą, a Expected i log mówią „pauza potwierdzona przed ekranem głównym” (pauza 54.456Z, `ShowShell` 54.494Z), więc poprawny przebieg dał `fail`. S9: znacznik okna stanął po prezentacji głosem, a użytkownik zaczął próbę wcześniej; w S11, S22 i S24 okno dobrano po fakcie. `fill` nie rozwija skrótu `HOME` (S18, S24) ani nie podstawia liczby wyliczonej z innego wiersza (S32), więc wyniki wpisano przez `--exit-code`. Do tego DW-157 (S3 bez `loginGap`). To dług narzędzia odbioru, nie produktu (zlecenie Orchestratora 2026-11-09); plan odbioru epiki 7 jest wykonany i się go nie zmienia.
Update 2026-11-10 (auto), budowa 12.8: potwierdzone dla S9. Próba z wynikami wyszukiwania była po końcu okna S9 (17:44:50Z): wyniki i `pageScreen search` 17:46:08,431Z, przed znacznikiem S11; w samym oknie Netflix był w tle od 17:44:01Z. Porażka S9 to okno logu, nie produkt (plan 12.8, Implementation Notes).
Update 2026-11-11 (auto), Acceptance: reguły zastosowane w planie `tickets/epic-netflix-stabilization/epic-netflix-stabilization-um760-acceptance.md` (Scenariusze, wstęp, i Uwagi „Reguły planu”): znacznik okna logu stawiany przed zaproszeniem i okno kończone po wyniku (S9), kolejność `--ordered` zgodna z Expected (S27, J5.9, J5.10, J5.13), asercje bez skrótu `HOME` i bez liczb z innego wiersza (wartość liczbowa wpisana jawnie w dowodzie, np. S27 i S42). Nie rozwiązane w narzędziu: `fill` nadal nie rozwija skrótów ani nie podstawia liczby z innego wiersza (poprawka Smithy, jeśli Orchestrator zdecyduje); plan to omija jawnym zapisem. Wpis do zamknięcia po wykonaniu planu.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: reguły zastosowano w planie odbioru epiki 12, a mimo to sesja odbioru poprawiła przed wynikiem asercje sześciu wierszy tej samej klasy (S9 okno i kolejność, S13, J5.2, J5.6, J5.9, S30: kolejność zdarzeń strony i słownik celów wzięte z tekstu, nie z logu; Uwagi planu). Wpis zostaje otwarty na poprawkę skilla: przygotowanie planu bierze kolejność i nazwy zdarzeń z `inventory` logu, `--ordered` tylko przy kolejności przyczynowej, okno wiersza `user-hardware` zaczyna się na końcu poprzedniego wiersza, a `fill` rozwija skróty i liczby.
owner: Smithy (`fp-acceptance`: przygotowanie planu i `fill`), na decyzję Orchestratora
status: open

### DW-159: EXPERIENCE nie mówi, jak pilotem dojść na odtwarzaczu Netflixa do kontrolek napisów i języka dźwięku; dziś działają tylko OK, lewo i prawo.
origin: odbiór epic-netflix-dpad na UM760, plan odbioru `tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md`, przebieg 2 (UM760, HEAD `8a33bf6`), uwagi użytkownika przy S10 i S17; zamknięcie epiki 2026-11-09 (auto), Sofia
location: _bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md, Interaction Primitives („W Netflixie”: na `/watch` klawisze przepuszczane, OK pauza, ←/→ ±10 s), tabela Back
severity: medium
reason: Użytkownik: „na odtwarzaczu nie da się pilotem dojść do kontrolek odtwarzacza (napisy, język głosów), działają tylko strzałki w boki do przewijania”. Spec CAP-8 mówi, że D-pad wystarcza do każdej akcji, a decyzja epiki 7 z 2026-10-30 („góra i dół na `watch` nic nie robią”) zapadła bez UX. Wpis 12.9 epic-netflix-stabilization potrzebuje mapowania: który klawisz otwiera kontrolki albo menu dźwięku i napisów, jak chodzi ring, co robi Back w menu i jak to współgra z R5 epiki 7 (OK pauza, przyciski pominięcia) i R18 (ekrany przerywające).
Update 2026-11-09 (auto), UX: rozstrzygnięte w `ux-mediastation/EXPERIENCE.md`, Interaction Primitives → „Odtwarzacz Netflixa (`watch`)”: tabela kontekstów (nakładka R18 > panel > przycisk pominięcia R5 > zwykłe oglądanie > ładowanie) i reguły W1–W10. ↓ otwiera jednym klawiszem panel dźwięku i napisów Netflixa (`control-audio-subtitle`) z ringiem na obecnym wyborze napisów, a odtwarzanie się nie zmienia; ↑ nic nie robi, a ↑/↓ nie idą do odtwarzacza (głośność należy do TV, lista AD-1 bez zmian). W panelu ↑/↓ po pozycjach kolumny, ←/→ między kolumnami, OK wybiera i panel zostaje, Back zamyka panel i zostaje na `watch`; poza panelem OK, ←/→ i Back bez zmian. Nakładka zamyka panel i bierze ring; przycisk pominięcia przy otwartym panelu ringu nie bierze; powrót po Home zastaje pauzę bez panelu (W8); reszta kontrolek bez mapowania (W10). Zastępuje decyzję epiki 7 z 2026-10-30. Do tego wiersze Back (`watch` z panelem), State Patterns → Powierzchnie, Accessibility Floor, Deferred, Handoff (AD-1, AD-6, AD-7) i journey J5; w `DESIGN.md` token `focus-ring-injected-inset` dla pozycji w kontenerze, który przycina zewnętrzny ring (W9). Kryteria wpisu 12.9 biorą W1–W10 wprost.
Update 2026-11-10 (auto), budowa 12.9: zbudowane w driverze Netflixa i PageRuntime według W1–W10 (plan `tickets/epic-netflix-stabilization/tickets/story-pilotem-dochodze-na-odtwarzaczu-netflixa-do-napisow-i-jezyka-plan.md`). Pomiar sondą `tools/netflix-watch-panel-probe.mjs`: panel `selector-audio-subtitle` otwiera niezaufany `click()` przycisku `control-audio-subtitle` (schowane kontrolki wraca niezaufany `pointermove`/`mousemove` na odtwarzaczu), zamyka niezaufany `pointerleave`, a handlery nie czytają `isTrusted`, więc bez poprawki AD-1/AD-7. Ring `focus-ring-injected-inset` (lista `ul` przycina zewnętrzny), tło panelu `rgb(38, 38, 38)`, biały pas 15,13:1. Żywy krok 14c (`netflix-dpad-evidence-20261110-092133` i `-095720`): ↓ otwiera panel z ringiem na wybranych napisach, w drugim przebiegu przy schowanych kontrolkach (budzenie niezaufanym ruchem myszy), ↓/↑/←/→ chodzą po kolumnach, Back zamyka. Wybór pozycji (W4) na prawdziwym koncie tylko w odbiorze epiki (J5).
owner: ux
status: done 2026-11-09
resolution: 2026-11-09 (auto), UX: mapowanie W1–W10 w `ux-mediastation/EXPERIENCE.md` (Interaction Primitives → „Odtwarzacz Netflixa (`watch`)”, tabela Back, J5) i token `focus-ring-injected-inset` w `ux-mediastation/DESIGN.md`.

### DW-160: AD-10 nie mówi, co adopcja robi z kioskiem, którego dokument nie jest stroną aplikacji, ani czy coś łagodzi Home i Back z pilota, które w przerwie MediaStation trafiają do przeglądarki.
origin: odbiór epic-netflix-dpad na UM760, plan odbioru `tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md`, przebieg 2 (UM760, HEAD `8a33bf6`), S29 (pierwsze podejście i powtórzenie) – S31; zamknięcie epiki 2026-11-09 (auto), Sofia
location: _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-10 („Adopcja”)
severity: medium
reason: AD-10 („Adopcja”) zapisuje, że w przerwie nie działa hook LL, więc Home i Back z pilota trafiają do przeglądarki. W odbiorze Home w przerwie otworzył Edge z `about:blank` (pierwsze podejście, słowa użytkownika), a w powtórzeniu przeniósł kiosk Netflixa na `edge://newtab/`; adopcja potraktowała go jak dokument bez PageRuntime (`noRuntime`, reload), strona zgłosiła `error`, a OK na kafelku pokazał stronę startową Edge (S30, S31). Do decyzji: (a) reguła adopcji dla dokumentu spoza originu aplikacji (powrót historią na `/watch`, nawigacja na adres startowy aplikacji albo `Failed` z restartem), na której czeka wpis 12.3; (b) czy przerwę łagodzi produkt (np. flagi albo polityka Edge, które wyłączają klawisze nawigacji przeglądarki w kiosku), tylko szybki restart (`--supervise`, epic-deploy-resilience), czy zostaje udokumentowane zachowanie.
Update 2026-11-09 (auto), Architecture: rozstrzygnięte w `architecture-mediastation/architecture-mediastation.md`, AD-10. (a) „Adopcja”, punkt „Dokument spoza aplikacji”: dokument, którego URL głównej ramki (z `Page.getFrameTree`) nie pasuje schematem i hostem do `matches` manifestu drivera, nie dostaje pytania ani reloadu, tylko jedną nawigację na `startUrl` (po gotowości sesji, poza zadaniem sondy); `hello` daje gotowość, a jego brak albo błąd nawigacji daje na końcu `cdpReconnectTimeout` `Failed` z „Uruchom ponownie”; reconnect i Renew przed pierwszym `hello` sprawdzają origin tak samo; wpisy `adoptionProbed {result: foreign, action: navigate, origin}` i `pageNavigated {trigger: adoption}`; `frameTreeUnread` to znane ograniczenie. Powrót historią i samo `Failed` odrzucone. Do tego zdania w AD-1 (`Page.navigate` tylko na `startUrl`), AD-6 (`matches`: składnia match pattern Chromium, `startUrl` pasuje do wzorca) i AD-14 (gotowość po `hello`). (b) punkt „Przerwa MediaStation”: produkt nie wyłącza klawiszy nawigacji Edge; przerwę skraca `--supervise` (epic-deploy-resilience), skutki w kiosku naprawia adopcja, reszta to udokumentowane zachowanie; polityka `ConfigureKeyboardShortcuts` w Deferred spine'u z warunkiem powrotu. Kryterium 1 wpisu 12.3 epic-netflix-stabilization bierze regułę (a) wprost.
Update 2026-11-11 (auto), Acceptance: użytkownik przy S31 potwierdził, że przy martwym MediaStation Home obsługuje Windows i otwiera Edge (okno Nowa karta), co jest spodziewane (punkt (b), udokumentowane zachowanie); zmiana wymagałaby nadpisania domyślnej obsługi klawisza Home przez Windows (ConfigureKeyboardShortcuts w Deferred spine AD-10). Wskazanie użytkownika na przyszłość, nie żądanie.
owner: architecture
status: done 2026-11-09

### DW-161: OK bez ringu na ekranie `browse` bez kart (np. `/latest` bez rzędów, pusta Moja lista, `/games`) nic nie robi; do wejścia w nagłówek trzeba strzałki.
origin: niezależny przegląd 12.1 (Review 12.1, 2026-11-09), soczewki adversarial i edge-case-hunter; decyzja (auto) 2026-11-09 w planie 12.1
location: web/page/drivers/netflix/driver.ts (`onAction`, strażnik `contentInView` na `browse`)
severity: low
reason: Strażnik 12.1 chroni smoke przed wolnym `/browse` (OK bez ringu przed narysowaniem kart stawiał ring na `nav-home`). Ekran `browse` obejmuje też `/latest`, `/games` i `/browse/...`, a `/latest` bez kart jest zmierzony (`focus-header.test.ts`, „członek bez kart”), więc tam OK bez ringu przestał wchodzić w nagłówek (strzałki dalej wchodzą). Do decyzji przy odbiorze epiki na UM760: zostawić (decyzja auto), zawęzić strażnik do samego `/browse` albo do okna czasu po pierwszym `browse` dokumentu.
owner: odbiór epic-netflix-stabilization na UM760 (użytkownik może uchylić decyzję auto)
status: done 2026-11-11
resolution: 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: zachowanie przyjęte przez użytkownika: w D1 odbioru epiki 12 (UM760, 2026-11-11) nie uchylił decyzji (auto) z 12.1. Zamknięte przez PO.

### DW-162: Przy wolnym modalu kolejne OK smoke na `browse` na zmianę przywracają ring na klikniętej karcie i klikają ją ponownie (`ring,card,ring,card,…`).
origin: niezależny przegląd 12.1 (Review 12.1, 2026-11-09), soczewka adversarial; dowód sondy 12.1 (`/graphql` wstrzymane 8 s i 30 s, `%LOCALAPPDATA%\MediaStation\logs\probe-12.1-20261109`)
location: web/page/drivers/netflix/driver.ts (`onAction`, `clicked` i przywrócenie `remembered`); src/MediaStation.Core/Smoke/SmokeFlow.cs (`MaxOksPerScreen` = 6)
severity: low
reason: Zachowanie sprzed 12.1, ale budżet 6 OK daje do 3 klików tej samej karty, zanim przyjdzie odpowiedź `/graphql`. Sonda 8 s przeszła (modal po 4. OK), więc drugi klik nie zepsuł modalu w tym pomiarze; nie zmierzono, czy wielokrotny klik przy dłuższym opóźnieniu nie otwiera innego stanu modalu. Do zmierzenia albo do decyzji: OK na `browse` w oknie czekania na modal po kliku karty daje `none` bez przywracania ringu.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: S1 odbioru: kod 0 w obu przebiegach, objaw nie wystąpił.
owner: epic-deploy-resilience (`Smoke/`; obserwacja przy kolejnym `navigationStuck` smoke)
Update 2026-11-25 (auto), ticket 11.8: rozwiązane w `SmokeFlow`, nie w driverze: po odpowiedzi `card` na `browse` następne OK tej wizyty idzie najwcześniej po `CardOpenWait` (10 s). Dowód: `SmokeFlowTests.Resilience` (odstęp od odpowiedzi, po terminie OK idą co 3 s, odpowiedź wcześniejszej wizyty nic nie zmienia). Zachowanie drivera bez zmian.
status: closed

### DW-163: `check-smoke.ps1` wypisuje cele OK tylko przy `navigationStuck` i `navigationTimeout`, a nie przy `unexpectedScreen` i `errorScreen`.
origin: niezależny przegląd 12.1 (Review 12.1, 2026-11-09), soczewka adversarial
location: tools/check-smoke.ps1 (`Test-LiveRun`, `Get-LastScreenTargets`)
severity: low
reason: Przy `unexpectedScreen` (OK trafiło np. w wyszukiwanie w nagłówku) ostatnia wizyta to sam ekran porażki bez OK, więc potrzebne byłyby cele wizyty poprzedniego ekranu (np. przełącznik `-SkipLastVisit`). AC 12.1 dotyczy tylko porażek nawigacji; cele są i tak w logu (`pageActionResult`).
owner: epic-netflix-stabilization, wpis 10 (Refactor sweep)
status: done 2026-11-10
resolution: 2026-11-10 (auto), budowa 12.10 (ran on UM760): `Get-LastScreenTargets -PreviousVisit` w `tools/check-smoke.ps1`: cele wizyty ekranu przed ostatnim (jej powtórzenia zwinięte, `$null` bez poprzedniej wizyty), a `Test-LiveRun` przy `unexpectedScreen` i `errorScreen` dodaje problem „OK targets on the screen before '<lastScreen>'” (bez linii celów, gdy nie było poprzedniego ekranu). 4 nowe przypadki w `tools/check-run-entries.ps1`, kod 0 w 5.1 i 7.
Update 2026-11-10 (auto), niezależny przegląd 12.10: gdy ekranu z raportu (`lastScreen`) nie ma w logu, `-PreviousVisit` daje `$null` (brak linii celów) zamiast celów wizyty o jeden ekran za wcześnie; przypadek `previous-visit-last-screen-not-logged`, kod 0 w 5.1 i 7.

### DW-164: Sonda wolnego Netflixa (wstrzymanie `/graphql` i skryptów bocznym klientem CDP) leży poza repo, więc AC 2 wpisu 12.1 nie da się powtórzyć z repo.
origin: niezależny przegląd 12.1 (Review 12.1, 2026-11-09), soczewka adversarial; plan 12.1, Implementation Notes
location: %TEMP%/ms-12.1/ (hold-run.sh, observe*.mjs), kopia w %LOCALAPPDATA%\MediaStation\logs\probe-12.1-20261109
severity: low
reason: Bez narzędzia w repo kolejna zmiana drivera albo budżetu OK przejdzie `check-smoke.ps1` na szybkiej sieci i może wrócić dopiero w odbiorze. Do decyzji: `tools/probe-slow-netflix.ps1` (tylko `Fetch.requestPaused`/`continueRequest`) albo opcja `check-smoke.ps1`; nowa metoda CDP w narzędziu, nie w hoście (AD-1 dotyczy hosta).
owner: epic-netflix-stabilization (decyzja Build leada)
status: done 2026-11-10
resolution: 2026-11-10 (auto), budowa 12.10 (ran on UM760): decyzja (auto): osobne narzędzie, nie opcja `check-smoke.ps1`. `tools/probe-slow-netflix.mjs` (port `observe-hold2.mjs` i `observe.mjs` z `probe-12.1-20261109`): drugi surowy klient CDP na `--port` (domyślnie 9224), `Fetch.enable` na `--pattern` (domyślnie `*://www.netflix.com/graphql*`; `--scripts`: wszystkie skrypty), każde żądanie puszczane `Fetch.continueRequest` po `--hold-ms`, `Runtime.evaluate` tylko do odczytu co 250 ms, ścieżki z maską cyfr (`/watch/#`), `Fetch.disable` w `finally` (także po Ctrl+C), bez twardych ścieżek; nagłówek mówi, że konto się nie zmienia, i jak użyć sondy ze `check-smoke.ps1` dla AC 2 wpisu 12.1. `node --check` kod 0; przebieg na bezgłowym Edge z tymczasowym profilem i lokalnym serwerem (`--port 9333`, `--hold-ms 2000`): 4 żądania trzymane 2002–2016 ms, a strona zmierzyła 2005–2021 ms.
Update 2026-11-10 (auto), niezależny przegląd 12.10: kod 1 także, gdy każde wstrzymane żądanie puścił odłączony klient, nawigacja albo `Fetch.disable` (`continued` 0); nagłówek nie twierdzi już, że ta sonda dała wynik AC 2 (dała go sonda 12.1 spoza repo) i nazywa ograniczenia (pierwsze żądania nowej przeglądarki przed podłączeniem, workery). Kod 1 offline: wolny port (`no page on port 9399 within 2 s`) i `--hold-ms -1`. Przebieg na dzisiejszym Netfliksie (domyślny wzorzec) i podłączenie przed pierwszymi żądaniami: DW-186.

### DW-165: Chybienie seeka z S2 (cel 1948,32 s, lądowanie 0,41 s) zostało niewyjaśnione; droga powrotna kontroli pauzy seekuje wtedy jeszcze dwa razy w ten sam cel bez dowodu, że to trafia.
origin: budowa 12.2 (2026-11-09), przegląd: blind-hunter i intent-alignment
location: tools/check-netflix-pause.ps1 (`Get-RestoreNext`, `Restore-Position`)
severity: medium (unverified)
reason: Naprawa 12.2 dotyczy lądowania na klatce kluczowej (do ~6,5 s przed celem), odtworzonego na UM760. Chybienie o ~1948 s z odbioru epiki 7 (`netflix-pause-evidence-20261108-110358`) nie wróciło w 9 przebiegach 2026-11-09 i nie pasuje do odstępu klatek. Gdy wróci i żaden z 3 seeków nie trafi, kontrola daje problem z obiema pozycjami, krokiem, kartą i długością tytułu (AC2); gdy kolejny seek trafi, problemu nie ma. Do rozstrzygnięcia: przebieg z takim chybieniem. Od przeglądu 12.2 (2026-11-09) rekord `restore` w `measurements.jsonl` ma `tries` (cel, czas przed seekiem i lądowanie każdego seeka), a linia `restore (...)` w logu kontroli je wypisuje, więc chybienie naprawione kolejnym seekiem też zostaje w dowodach: szukać `attempts` > 1 i lądowania daleko od celu.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: S2 odbioru: przywrócenie jednym seekiem, 9,97 s przed i po; chybienie nie wróciło.
owner: initiative-headless-tests
status: open
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: w epic-osk bramka regresji w `verify` wpisów 8.4, 8.9 (gdy zmiana dotyka `web/page`), 8.12 i sweepu 8.11: `tools/check-netflix-pause.ps1` kończy się kodem 0 albo ma nie dotyczy z powodem, a przy problemie `restore` plan notuje, czy chybienie seeka wróciło, i dopisuje tu `Update` (Decision w Notes `epic-osk.md` z tą datą).
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-netflix-player` (był: epic-osk (obserwacja przy kolejnym problemie `restore`; kontrola pauzy jest bramką regresji drivera)); obserwacje kontroli D-pada i pauzy oraz żywe pomiary na koncie Netflixa przy pracy nad `web/page` i odtwarzaczem.
Update 2026-11-27 (auto), Sofia, inception epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): bilet 13.11 (kontrola pauzy).
Update 2026-11-28 (auto), Dev 13.11 [ticket 13.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): ochrona bez zmiany (do 3 seeków, ostatni zawsze na pozycję, czas sprzed seeka nie jest lądowaniem pierwszego seeka). Nowe: każdy wpis `tries` ma `how` i `waitMs` (DW-211). Przebieg dev 2 (`netflix-pause-evidence-20261128-022416`, kod 0): `restore (way back)` jeden seek, 252.17 s do 252.17 s, `moved` po 17 ms; `restore (browse title)` jeden seek, 252.17 s do 252.17 s, `moved` po 9 ms; chybienia nie było. Przebieg dev 1 (`...-021844`) padł w kroku 8e (DW-255), więc krok 9 nie miał odtwarzacza: `sought False`, jeden seek, problem `the seek failed with no position read` i przerwanie `the position is not back`; pozycja na koncie została tam, gdzie Netflix ją zapisał (dryf przyjął użytkownik, D1 odbioru epiki 12). Zostaje `open`.
Update 2026-11-28 (auto), Verification 13.11 [ticket 13.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): dwa przebiegi weryfikacji na `1d5417f` (`netflix-pause-evidence-20261128-025238` i `...-025818`, oba kod 0): `restore (way back)` jeden seek, 249.17 s do 249.17 s, `how moved`, `waitMs` 251 (przebieg 2: 245.2 s, 16 ms); `restore (browse title)` jeden seek, `moved` po 20 i 18 ms. Chybienie seeka nie wróciło w żadnym z czterech powrotów weryfikacji i dev. Zostaje `open` (nieobjaśnione chybienie z S2 nie odtworzone, ochrona bez zmiany).
Update 2026-11-29 (auto), Dev 13.15 [ticket 13.15], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): To obserwacja `tools/check-netflix-pause.ps1` (rekordy z 13.11). Sweep 13.15 tego nie sprawdza: live checks off by user decision 2026-11-29. Wpis nie ma kodu do zmiany. Nowy właściciel: zbiorczy odbiór na UM760 (zmieni go zamknięcie epiki przez Sofię). Zamyka wpis: przebieg tej kontroli z rekordem, który tłumaczy chybienie seeka.
Update 2026-11-29 (auto), Sofia, zamknięcie epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-netflix-player); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-166: Każdy przebieg kontroli pauzy może cofać pozycję tytułu na koncie o ~5–6 s, choć jej droga powrotna trafia w start co do setnych.
origin: budowa 12.2 (2026-11-09), przebiegi na UM760; przegląd: intent-alignment (AC2 mierzy `currentTime`, nie pozycję zapisaną na koncie)
location: tools/check-netflix-pause.ps1 (start z kroku 2, krok 9, 9c2)
severity: medium
reason: Kontrola bierze za „pozycję sprzed przebiegu” punkt wznowienia Netflixa, a nie pozycję zapisaną na koncie. Pomiar dla tytułu o długości ~8309 s: przywrócenie 3284,625 s (`netflix-pause-evidence-20261109-144410`, `restore` 0 s w kroku 9 i 9c2), a start kolejnych przebiegów ~3279 s (`-144941`), ~3274 s (`-145506`), 3268,62 s (`-150400`), 3268,62 s (`-151321`, bez zmiany). Wznowienie leży więc o jedną klatkę kluczową (~5,6 s) przed zapisaną pozycją albo nie, zależnie od tego, gdzie stoi zapis; mechanizmu nie zmierzono. Do decyzji: odczyt pozycji zapisanej na koncie (np. z danych `/browse`) albo powrót na start plus pół odstępu klatek.
Update 2026-11-09 (auto), Build lead epic-netflix-stabilization: w tej epice bez naprawy; żaden wpis jej nie obejmuje, a szkoda to kilka sekund na przebieg (użytkownik przy DW-168 zostawił przesunięte pozycje). Do czasu naprawy tickety tej epiki uruchamiają `tools/check-netflix-pause.ps1` na żywo tylko tyle razy, ile wymaga ich `verify`. Nowy wpis albo inną epikę ustala Sofia przy zamknięciu epiki.
owner: epic-netflix-stabilization (Sofia przy zamknięciu epiki)
status: done 2026-11-11
resolution: 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: porzucone jako naprawa. Przesunięcie pozycji o kilka sekund na przebieg przyjął użytkownik (D1 odbioru epiki 12, UM760, 2026-11-11, bez uchylenia; wcześniej DW-168 „zostaw”), a naprawa wymaga pozycji zapisanej na koncie, której kontrola nie odczytuje. Reguła zostaje: `tools/check-netflix-pause.ps1` biegnie raz w odbiorze i najwyżej raz we wpisie, który zmienia driver albo tę kontrolę. Zamknięte przez PO.

### DW-167: `tools/check-netflix-playback.ps1` ma tę samą jednorazową drogę powrotną co kontrola pauzy przed 12.2 (jeden seek, odczyt, problem).
origin: budowa 12.2 (2026-11-09), przegląd: intent-alignment
location: tools/check-netflix-playback.ps1 (rekord `restore`, l. ~500)
severity: low
reason: Ta kontrola nie otwiera tytułu w dokumencie `/browse`, więc seek celuje w klatkę strumienia, z którego przyszedł start, i powinien trafiać jak krok 9 kontroli pauzy. Gdyby zaczęła chybiać, `Get-RestoreNext` i pętla `Restore-Position` z kontroli pauzy dają się przenieść do `MediaStation.Checks.psm1`.
Update 2026-11-10 (auto), budowa 12.10: niepodjęte. Wpis jest warunkowy („gdyby zaczęła chybiać”), a powrót kontroli playback trafia (12.4: −0,23 s). Przeniesienie `Get-RestoreNext` i `Restore-Position` do modułu wymaga callbacków zamiast zmiennych skryptu i żywego przebiegu na koncie (DW-166) bez objawu do naprawy.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: zostaje warunkowy (powrót kontroli playback trafia, 12.4: −0,23 s), ale trzy implementacje przywracania pozycji to część duplikacji z retro rundy 1 F3.2 (DW-213), więc idzie do tego samego sweepu.
owner: epic-osk (sweep, wpis 8.11); razem z DW-213, jedna droga powrotu pozycji w module kontroli
status: done 2026-11-14
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: na zamkniętej liście w `description` i `references` wpisu 8.11 (Refactor sweep) w `epic-osk/tickets/tickets.toml` i jego pliku.
Update 2026-11-14 (auto), budowa 8.11 [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): niepodjęte. Trzy algorytmy powrotu pozycji (kontrola pauzy, playback, sonda panelu) różnią się i wymagają żywego przebiegu na koncie (DW-166), a wpis jest warunkowy („gdyby zaczęła chybiać”; powrót playback trafia, 12.4: −0,23 s).
resolution: budowa 8.11 [ticket 8.11, 2026-11-14 (auto)]: niepodjęte, bez zmiany kodu: wspólny powrót pozycji wymaga callbacków zamiast zmiennych skryptu i żywego przebiegu na koncie bez objawu do naprawy; wpis wróci, gdy kontrola playback zacznie chybiać.

### DW-168: Dwa tytuły na prawdziwym koncie mają inną pozycję niż przed budową 12.2.
origin: budowa 12.2 (2026-11-09), przebiegi na UM760
location: konto Netflix (profil kafelka `netflix`)
severity: low
reason: (1) Tytuł o długości ~2149 s (wśród 4 kart postępu pierwszych przebiegów karta 3): ~18 s przed budową, ~6,04 s po przebiegach na kodzie bazowym i diagnostycznych (ta sama wada co S2); później nie było go wśród kart postępu na `/browse`, więc nie został przywrócony. (2) Tytuł o długości ~8309 s: 3284,625 s przed budową, po naprawie błędnego tymczasowego nadpisania w budowie i dryfie z DW-166 ~3268,6 s. (3) Przebieg wyboru (`netflix-pause-evidence-20261109-143626`, kod 2) krótko odtworzył 11 tytułów od punktu wznowienia i wstrzymał je, jak kontrola robi z tytułami nieużytecznymi. Do decyzji użytkownika (konto jest jego): zostawić albo cofnąć pozycje ręcznie w Netfliksie.
Update 2026-11-09, przegląd 12.2: (4) trzeci tytuł o długości ~3169 s cofnięty dryfem z DW-166 między dwoma żywymi przebiegami przeglądu (`netflix-pause-evidence-20261109-172750`, `-173333`): start 1804,84 s → 1802,51 s, choć droga powrotna trafiła co do setnych.
Update 2026-11-09, decyzja użytkownika: zostaw. Pozycji tytułów (1), (2) i (4) nikt nie przywraca; konto poza tym, co robią kontrole, zostaje nietknięte.
Update 2026-11-10 (auto), budowa 12.9: sonda `tools/netflix-watch-panel-probe.mjs` (`watch-panel-probe-20261110-084801`) zagrała pierwszą kartę `progress-card` od 0,13 s, choć w przebiegu 12.8 ta karta stała na ~11 s, i wróciła seekiem na 0,13 s, więc jej pozycja przesunęła się o ~11 s na początek odcinka; drugi przebieg sondy (`-085110`) zaczął od 0,69 s i skończył na 0. Według decyzji użytkownika z 2026-11-09 nikt pozycji nie przywraca.
owner: użytkownik (przez Build leada)
status: done 2026-11-09

### DW-169: Krok 9c2 nie sprawdza, że `/watch/<karta>` gra ten sam odcinek co krok 2, zanim seekuje go na pozycję z kroku 2.
origin: przegląd 12.2 (2026-11-09), edge-case-hunter
location: tools/check-netflix-pause.ps1 (9c2, `Restore-Position -Stage 'browse title'`)
severity: low
reason: Karta postępu prowadzi do serialu, a Netflix sam wybiera odcinek; gdyby po krokach 3–9 wybrał inny, droga powrotna seekuje obcy odcinek na `$accountStart` (od 12.2 najwyżej 4,5 s dalej). Było tak przed 12.2. Tytuł ma co najmniej `-RoomSeconds` (≥ 60 s) zapasu tylko w odcinku z kroku 2. Do decyzji: w 9c2 porównać długość (`d` sondy) z `$chosenDuration` i przy różnicy zgłosić problem bez seeka; to zmiana kontroli na żywo, więc z dwoma przebiegami.
owner: epic-netflix-stabilization (decyzja Build leada)
status: done 2026-11-10
resolution: 2026-11-10 (auto), budowa 12.10 (ran on UM760): decyzja (auto): porównanie długości. `Get-TitleLengthMatch` i `Get-TitleLengthProblems` w `tools/check-netflix-pause.ps1`: w 9c2 długość `d` sondy po otwarciu `/watch/<karta>` względem `$chosenDuration` z kroku 2 (tolerancja 1 s); przy różnicy problem z miejscem karty i obiema długościami (bez tytułu), bez obu `Restore-Position` i bez seeka w `finally` (`$startPosition` zostaje puste), odcinek dostaje pauzę i krok wraca na `/browse`; `d` nieznane → jak dotąd. Decyzja o seeku w czystej funkcji `Test-BrowseTitleSeek`, luka `another title than step 2 (DW-169)`; przypadki w `-SelfTest`, kod 0. Jeden żywy przebieg (brief 12.10: najwyżej jeden na zmienioną kontrolę na koncie, zamiast dwóch z tego wpisu; UM760, 2026-11-10, `netflix-pause-evidence-20261110-133137`): ścieżka `other` zaszła naprawdę: krok 2 wybrał kartę 2 (tytuł 2150 s, start 5 s, powrót na 5 s w kroku 9), a w 9c2 `/watch/<karta 2>` zagrał tytuł 2003,29 s, więc kontrola zgłosiła jedyny problem przebiegu i nie przewinęła obcego odcinka (`restore` null); przed 12.10 seek przesunąłby go na 5 s. Kod 1 przez ten problem: DW-183.
Update 2026-11-10 (auto), niezależny przegląd 12.10 (ran on UM760; decyzja Build leada DW-183 w `description` wpisu 10): inny odcinek w 9c2 to już nie problem, tylko luka kroku z kartą i obiema długościami (`Get-TitleLengthGap` zamiast `Get-TitleLengthProblems`, `browseTitleRan` false, kod wyjścia bez zmian); bez seeka jak wyżej. Porównanie długości tylko, gdy coś zagrało (inaczej `unknown`, luka `no usable start`). Szczegóły w DW-183.
Update 2026-11-11 (auto), przegląd 12.13 (ran on UM760, bez żywego przebiegu, DW-166): reguła rozpoznania od 12.13 to `Get-TitleMatch`: różne id odcinka z sesji `watch…` (reguła 12.4, `$TitleIdExpression`, od przeglądu uruchamiane w samoteście pod node) → inny odcinek; równe id → ten sam, chyba że obie długości znane i dalej niż 0,5 s od siebie (wtedy inny); bez id po obu stronach długość w pełnej precyzji (krok 2 już nie zaokrągla) z tolerancją 0,5 s. Długość w 9c2 bierze się z sondy po oczekiwaniach na /watch z widokiem odtwarzacza, a przy jej braku z pierwszej grającej próbki (`Get-OpenTitleLength`), więc jedna nieudana sonda nie daje `unknown` i seeka obcego odcinka na pozycję z kroku 2. Rekord `browse-title` ma `byId` i `sameId` (booleany, bez id). Kalibracja 0,5 s: DW-196.

### DW-170: Od 12.4 `tools/check-netflix-playback.ps1` jest czerwona na odcinku otwartym z adresu, a zgubionego faktu na serialu by nie zobaczyła: czyta model i porównuje fakt z id z adresu.
origin: budowa 12.4 (2026-11-09), DW-135; przegląd 12.4
location: tools/check-netflix-playback.ps1 (`$ModelExpression` l. ~342-355 i `Get-Model`; `Test-Fact` l. ~422-433; strażnik `$wouldReport` l. ~628)
severity: medium
reason: Kontrola otwiera tytuł przez `Open-Path "/watch/$card"` (`location.assign`). Na tej trasie adres niesie id serialu, a wpis `videoMetadata` jest kluczowany id odcinka (pomiar 2026-11-09, DW-135). `$ModelExpression` czyta `videoMetadata[<id z adresu>]`, jak driver przed 12.4, więc przy serialu `type`, `title` i `modelId` są `null`. (1) Przed 12.4 ten tytuł nie dawał faktu i był pomijany (`$wouldReport` false). Od 12.4 driver wysyła fakt z `videoId` odcinka, więc `Test-Fact` czeka 10 s na `addressId -ceq videoId`, co nigdy nie zachodzi (adres to serial, fakt to odcinek), i zgłasza `videoId differs from the id in the address`, `title differs from the model` oraz `seriesId differs from the id of the model` (`modelId` null). Komentarz w l. 422 („The address changes from the series to the episode…”) przeczy pomiarowi z 2026-11-09. Do poprawki kontrola jest czerwona na odcinku z tej trasy. (2) Strażnik `$wouldReport` wymaga `type` z `Get-Model`, którego przy serialu nie ma, więc brak faktu na serialu nie zostałby zgłoszony. Filmu na tej trasie nie zmierzono. Poprawka: w wyrażeniu kontroli ta sama reguła co w driverze (wpis po `getMovieId()` sesji `ids.find((i) => i.indexOf('watch') === 0)`, jak `$SeekTemplate` obok), porównanie `videoId` z id sesji, a nie z adresem, i nowy komentarz w l. 422. To zmiana kontroli na żywo, więc z przebiegiem na UM760. Odłożone: granice epiki nie obejmują tej kontroli (12.4, Never: zmiany `tools/check-netflix-playback.ps1`).
owner: epic-netflix-stabilization (decyzja Build leada)
status: done 2026-11-09
resolution: 2026-11-09, ticket 12.4, niezależny przegląd (ran on UM760; decyzja Build leada (auto): wpis 4 obejmuje DW-170). `$ModelExpression` w `tools/check-netflix-playback.ps1` czyta model regułą drivera (`playingTitleId`): `sessionId` = `getMovieId()` sesji `watch…` (różne tytuły → `null`), wpis `videoMetadata[sessionId]`, plus `soleType` (typ jedynego wpisu bez API sesji). `Test-Fact` porównuje `videoId` z `sessionId` (pole `sameSession` w `measurements.jsonl`), nowy komentarz zamiast „The address changes…”; `Test-Playing` porównuje id sesji zamiast adresu (czwarty fałszywy problem: „the address is another episode”); `$wouldReport` zgłasza brak faktu przy typie z sesji albo z `soleType`, więc brak faktu na serialu z adresu i zanik API sesji są czerwone. Samotestu ta kontrola nie ma; wyrażenie sprawdzone w node na kształtach fixture'a (trasa z adresu, z `/browse`, film z podglądem, dwie sesje, brak `getAPI`, `/browse`). Przebieg raz: kod 0, `VERDICT PASS`, `problems []` (`netflix-playback-evidence-20261109-191517`): film i odcinek z trasy z adresu (`location.assign`), oba `sameSession: true`, `sameTitle: true`; gra 35 s `[playing, playing]`, odstęp 30,01 s; powrót −0,23 s.

### DW-171: Przy następnym odcinku w tym samym dokumencie reguła sesji `watch…` z 12.4 nie jest zmierzona: dwie sesje `watch…` z różnymi tytułami wyciszają fakty, a sesja, która jeszcze gra poprzedni tytuł po zmianie adresu, daje jego metadane.
origin: przegląd 12.4 (2026-11-09; blind-hunter, edge-case-hunter)
location: web/page/drivers/netflix/driver.ts, `playingTitleId` i `playbackInfo`
severity: medium (unverified)
reason: Pomiar 12.4 objął tylko start odcinka z adresu i z `/browse`: zawsze jedna sesja `watch-<uuid>`, a `getMovieId()` = klucz wpisu = `currentEpisode`. Nie zmierzono przejścia do następnego odcinka w tym samym dokumencie (przycisk następnego odcinka, story 7.14; odliczanie) ani przejścia `/watch/<A>` → `/watch/<B>` przez `pushState`. Jeśli Netflix trzyma wtedy przez chwilę starą sesję `watch…` obok nowej, `playbackInfo` daje `null` (bez zgadywania), więc fakty milkną do jej zniknięcia; jeśli sesja zmienia tytuł po adresie i `<video>`, pierwszy fakt może mieć metadane poprzedniego odcinka (ta sama kolejność co DW-100, DW-101). Rozstrzygnie sonda tylko do odczytu (`%LOCALAPPDATA%\MediaStation\logs\probe-12.4-20261109\probe.mjs`, liczba sesji `watch…`, `getMovieId()` względem klucza i `currentEpisode`) przy następnym odcinku w tym samym dokumencie albo odbiór epiki na UM760 (S13, S14 przy przejściu do następnego odcinka).
Update 2026-11-09 (auto), niezależny przegląd 12.4: (1) „milkną” jest nieścisłe. `null` w `playing` wywołuje w `web/page/runtime/playback.ts` `finish()`, więc host dostaje końcowy `paused` grającego odcinka (kafelek „Wstrzymane”), potem nic, a po zniknięciu starej sesji nowy `playing`; jeśli stara sesja zostaje do końca dokumentu, fakty milkną do jego końca. (2) Zmiana tytułu jedynej sesji A → B w tym samym dokumencie daje `paused` A i fakt B (test „the session moves on to the next episode in the same document” w `web/page/drivers/netflix/playback.test.ts`); kolejność sesji, adresu i `<video>` dalej niezmierzona. (3) Do wyboru po pomiarze, nie wcześniej: przy kilku sesjach `watch…` wziąć tę, której `playbackStateBySessionId[<sesja>]` gra (pole jest w modelu, pomiar 12.4); strażnik przynależności adresu (id z adresu ∈ {id sesji, `video.id`, odcinki z `seasons`}) przeciw metadanym A pod adresem B, z zastrzeżeniem, że film na trasie z adresu nie jest zmierzony; `currentEpisode` różne od `getMovieId()` (dziś `videoId` z `currentEpisode`, wpis z sesji) to ten sam moment przejścia. Sonda ma tylko jedną trwałą kopię: ścieżka wyżej (plan 12.4 nazywa też kopię roboczą w `%TEMP%`).
Update 2026-11-09 (auto), budowa 12.5 (ran on UM760): sonda tylko do odczytu (`%LOCALAPPDATA%\MediaStation\logs\probe-12.5-20261109\probe.mjs`, wynik `probe.jsonl`) w jedynym przebiegu `tools/check-netflix-pause.ps1` (`netflix-pause-evidence-20261109-192708`, kod 0): w 246 próbkach `/watch` z sesją dokładnie jedna sesja `watch…`, zawsze z tytułem, a obok niej tylko sesja podglądu `motion-billboard…` na `/browse`; 5 próbek na starcie dokumentu ma sesję z tytułem bez wpisu w `videoMetadata` i bez `<video>` (wtedy i tak bez faktu). Czas sesji (`getCurrentTime()`) równy `currentTime` `<video>` w 211 z 233 próbek, maks. 2,09 s tuż po `video.pause()` z MediaStation (sesja odtwarzacza jeszcze `playing`). Przejścia do następnego odcinka nie da się wywołać bez nowych żywych przebiegów poza `verify` wpisu 12.5, więc dwie sesje i kolejność sesja/adres/`<video>` dalej niezmierzone (sonda co 1 s nie widzi stanu krótszego niż 1 s); poprawka nie ma wspólnej przyczyny z S27 (12.5: brak zmiany kodu, AC4). Rozstrzygnie to odbiór epic-netflix-stabilization na UM760 w scenariuszu następnego odcinka z DW-100.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: S46 odbioru (UM760, 2026-11-11) nie dotyczy: okazja nie wystąpiła. Retro rundy 1 F2.13 (tytuł `playback` z nieświeżej sesji odtwarzacza przy `/watch/A` → `/browse` → `/watch/B` w jednym dokumencie, `driver.ts:790-805`, 12.4) dopisane tutaj: to ta sama reguła sesji `watch…`.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open
Update 2026-11-29 (auto), Sofia, sprzątanie po MVP, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): właściciel `backlog po MVP` (był: epic-do-oceny). `epic-do-oceny` jest `dropped` i poza MVP od 2026-11-15, więc wpis zostaje `open` jako materiał na przyszłą inicjatywę „Do oceny” (decyzja z Notes inicjatywy, 2026-11-24).

### DW-172: Reguła sesji `watch…` z 12.4 wymaga żywej sesji z tytułem także na ekranie błędu, `limit` i przy końcu tytułu, a jej chwilowy brak w `playing` daje fałszywą parę `paused`/`playing`; żadnego z tych momentów nie zmierzono.
origin: niezależny przegląd 12.4 (2026-11-09; adversarial 4, 5; edge-case-hunter 1–3)
location: web/page/drivers/netflix/driver.ts (`playingTitleId`, `playbackInfo`, gałąź `failed`); web/page/runtime/playback.ts (`check`, `finish`)
severity: medium (unverified)
reason: Przed 12.4 fakt potrzebował tylko wpisu `videoMetadata[<id z adresu>]`; od 12.4 także sesji `watch…` ze znanym `getMovieId()` w każdym sprawdzeniu (co 1 s). Pomiar 12.4 objął start i granie: przed `<video>` `getMovieId()` nic nie trafia. Niezmierzone: czy Netflix zamyka sesję albo czyści `getMovieId()` przy błędzie odtwarzania i ekranie `limit` (wtedy zamiast faktu `error` idzie `paused` z `finish()`, a host widzi zwykłą pauzę), przy `ended` (zamiast `ended` końcowy `paused`) i czy sesja bywa na chwilę bez tytułu w trakcie gry (wtedy `paused` i nowy `playing` w środku odcinka). Testy błędu i `limit` w `playback.test.ts` trzymają sesję w modelu. Rozstrzygnie sonda tylko do odczytu z DW-171 na krokach `page-error` (8c, 8e) i ekranie `limit` kontroli pauzy oraz na końcu odcinka, albo odbiór epiki na UM760. Gdyby to była prawda: driver pamięta ostatnie id sesji dla tego samego dokumentu i adresu na czas ekranu `error`/`limit`, a przy chwilowym braku przez N sprawdzeń; dziś bez tej logiki, bo to zgadywanie bez pomiaru.
Update 2026-11-09 (auto), budowa 12.5 (ran on UM760), częściowy pomiar tą samą sondą co w DW-171: (1) chwilowy brak tytułu sesji w `playing` nie wystąpił: w żadnej próbce grające `<video>` nie było bez sesji `watch…` z tytułem (251 próbek `/watch`, ok. 4 min gry i pauzy w 10 dokumentach). (2) Ekran błędu kontroli (struktura `fixtures/error.html` wstawiona w odtwarzacz, kroki 8d i 8e) trzyma sesję z tytułem, a host dostał `pagePlayback {state: error}` (19:30:36,757Z i 19:30:46,382Z), nie `paused` z `finish()`; w 8c reload przyszedł 0,53 s po widoku błędu, przed następnym sprawdzeniem, więc tam bez faktu `error`. Niezmierzone dalej: prawdziwy błąd odtwarzacza Netflixa (sesja może się wtedy zamknąć, czego wstawiony widok nie odtwarza), ekran `limit` i `ended`; żadnego nie da się wywołać bez nowych żywych przebiegów poza `verify` wpisu 12.5. Poprawka „pamiętaj ostatnie id” bez pomiaru zostaje odłożona. Rozstrzygnie to odbiór epic-netflix-stabilization na UM760, gdy prawdziwy błąd, `limit` albo koniec odcinka wystąpi (log: `pagePlayback {state: error}` albo `ended` zamiast samego `paused`).
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: S46 odbioru (UM760, 2026-11-11) nie dotyczy: okazja nie wystąpiła. Błąd odtwarzania, `limit` i koniec tytułu nie wystąpiły.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open
Update 2026-11-29 (auto), Sofia, sprzątanie po MVP, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): właściciel `backlog po MVP` (był: epic-do-oceny). `epic-do-oceny` jest `dropped` i poza MVP od 2026-11-15, więc wpis zostaje `open` jako materiał na przyszłą inicjatywę „Do oceny” (decyzja z Notes inicjatywy, 2026-11-24).

### DW-173: Fixture modelu odtwarzacza `player-model.fixture.ts` leży poza strażnikiem fixture'ów, więc wklejony wynik sondy z prawdziwym tytułem albo id sesji przeszedłby CI.
origin: niezależny przegląd 12.4 (2026-11-09; verification-gap 6)
location: web/page/drivers/netflix/player-model.fixture.ts; web/page/drivers/netflix/fixture-guard.test.ts (l. 11-18 zbiera tylko `*.html` i `fixtures/`)
severity: low
reason: Plik jest poza `fixtures/`, bo strażnik wymaga tam `.html` ze znacznikiem pochodzenia (Plan Change Log 12.4). Dziś jest czysty (id zmyślone, tytuły zastępcze, UUID sesji z zer, bez id konta i profilu), ale nic tego nie pilnuje, a nagłówek mówi „w kształcie z pomiaru”, co zachęca do wklejenia wyniku sondy. Poprawka: mały test obok `fixture-guard.test.ts` dla `*.fixture.ts` (UUID tylko z zer, tytuły z listy zastępczej, bez kluczy `profile`/`guid`/`esn`) albo rozszerzenie strażnika o `*.fixture.ts`. Porządki bez zmiany zachowania: kandydat do wpisu 10.
owner: epic-netflix-stabilization, wpis 10 (decyzja Build leada)
status: done 2026-11-10
resolution: 2026-11-10 (auto), budowa 12.10 (ran on UM760): `web/page/drivers/fixture-ts-guard.test.ts` (nowy, w `exclude` `web/tsconfig.json`): dla każdego `*.fixture.ts` pod `page/drivers` lista niepusta, UUID tylko `00000000-0000-4000-8000-0000000000NN`, `title:` tylko z listy zastępczej, bez `profile`/`guid`/`esn`, liczby 8-cyfrowe tylko `8[12]000xxx`; każdą regułę sprawdza też zła próbka. `npm run typecheck` i `npm test` zielone.
Update 2026-11-10 (auto), niezależny przegląd 12.10: wartość z listy zastępczej obowiązuje też pod kluczami kończącymi się na `name`, `synopsis` i `description` (`seriesName`, `episodeName`), z próbkami złymi i dobrą. Poza strażnikiem zostają tytuł w stałej (`title: REAL_TITLE`, sama stała jest wtedy łańcuchem pod innym kluczem albo bez klucza) i id innej długości niż 8 cyfr.

### DW-174: Menedżer sesji urządzenia, które zostaje aktywne, ale jego enumeracja sesji rzuca, zostaje w pamięci podręcznej backendu, więc nowe sesje tego urządzenia mogą nie dostać reguły audio.
origin: budowa 12.6 (2026-11-09 (auto), ran on UM760; analiza kodu przy S42)
location: src/MediaStation.App/Platform/Audio/CoreAudioSessionBackend.cs, `Enumerate` (catch na urządzenie) i `ManagerFor` (`_managers`)
severity: low (unverified)
reason: Pętla urządzeń w `Enumerate` łapie `COMException` jednego urządzenia i liczy je jako porażkę, ale nie usuwa `_managers[id]`; menedżer znika dopiero, gdy urządzenie przestaje być `ACTIVE` (`DropManagersExcept`) albo gdy padną wszystkie urządzenia. Gdyby urządzenie zostało aktywne z unieważnionym menedżerem (np. reset punktu końcowego bez zmiany stanu), każdy skan cicho pomijałby jego sesje. 12.6 zwalnia cały backend przy nowym `audioSessionInvalidated` (wywołanie na sesji), ale nie przy porażce samej enumeracji. W S42 to nie wystąpiło: urządzenia przechodziły w `NOTPRESENT` (Audio/Operational 65), a reguła objęła nowe sesje (20:19:22Z, `audioRuleApplied {muted: true, sessions: 3}`). Poprawka: w catch urządzenia usunąć i zwolnić jego menedżer, żeby następny skan aktywował go od nowa; bez testu jednostkowego (COM), więc z żywym sprawdzeniem. Poza 12.6, bo zmienia \CoreAudioSessionBackend\ bez testów i bez sposobu wywołania resetu punktu końcowego na UM760.
owner: epic-netflix-stabilization, wpis 10 (decyzja (auto) budowy 12.6, 2026-11-09; do potwierdzenia przez Build leada)
status: done 2026-11-10
resolution: 2026-11-10 (auto), budowa 12.10 (ran on UM760): pamięć menedżerów wydzielona z `CoreAudioSessionBackend` do `AudioManagerCache<TManager>` (`src/MediaStation.App/Platform/Audio/AudioManagerCache.cs`, bez COM, zwolnienie przez callback): `Enumerate` zaczyna skan `BeginScan`, bierze menedżer `Use`, a w catch urządzenia woła `Failed(id)`, więc `EndScan` wyrejestrowuje i zwalnia jego menedżer, a następny skan tworzy nowy; `EndScan` biegnie też przed rzutem, gdy padły wszystkie urządzenia. Testy `AudioManagerCacheTests` (rzucające urządzenie traci menedżer i dostaje nowy, pozostałe trzymają swój; urządzenie spoza skanu zwolnione; `Clear`), `dotnet test` zielone.
Update 2026-11-10 (auto), niezależny przegląd 12.10: `CoreAudioSessionBackend.Activate` zwalnia menedżer, gdy `RegisterSessionNotification` rzuci (menedżer nie trafia wtedy do `AudioManagerCache`, więc nikt inny by go nie zwolnił, a `Failed` ponawiał aktywację przy każdym skanie). Ścieżka COM bez testu (plik nielinkowany); `dotnet test` 2911/2911.

### DW-175: Nagłe zakończenie procesu żywej aplikacji (`ProcessExited` w `Foreground` albo `Background`) nie daje żadnego `warn`: `processExited` i `appStateChanged … failed` są `info`, więc awaria procesu nie wyróżnia się w logu.
origin: budowa 12.7 (2026-11-10 (auto), ran on UM760; review: blind-hunter, edge-case-hunter)
location: src/MediaStation.App/Hosts/Browser (wpis `processExited`), src/MediaStation.App/Orchestrator/OrchestratorLoop.cs (`appStateChanged`)
severity: low
reason: W S42 (2026-11-08 21:50:38Z) Edge zakończył się z kodem 0 w `Foreground`, a log ma tylko `info cdpClosed`, `info processExited` i `info appStateChanged {foreground→failed, cause: ProcessExited}`. Do 12.7 jedynym śladem na `warn` był `pagePrepareCloseDropped {noSession}` przy późniejszym restarcie z menu, i to tylko wtedy, gdy użytkownik restartował; 12.7 przenosi go na `info` (zamknięcie z `Failed`, AD-14), więc awaria procesu nie ma już żadnego `warn`. Stan sprzed 12.7, nie skutek poprawki: sam wpis awarii był `info` zawsze. Do decyzji: `warn` dla `appStateChanged` do `failed` (każda przyczyna) albo dla `processExited` poza `Stopping`, z uwzględnieniem dozwolonych `warn` w planie odbioru (R4: zamknięcie Edge przez użytkownika w kiosku też daje `ProcessExited`).
Update 2026-11-10 (auto), budowa 12.10: niepodjęte. Warunek wpisu to test i wpis w AD-14 (`architecture-mediastation.md`: `processExited` i `appStateChanged` do `failed` to wpisy awarii), a budowa nie zmienia architektury, którą czytają inne sesje (AGENTS.md, „Sessions”; precedens DW-176). Do tego `ProcessExited` nie odróżnia awarii od zamknięcia Edge przez użytkownika (S42: kod 0), a `warn` zmienia dozwolone `warn` kontroli `check-browserhost-restart.ps1` (krok P7) i R4 odbioru, więc to wybór poziomu dla Winstona, nie porządek.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: S31b odbioru: zabity Edge dał `appStateChanged … failed` na `info` i restart bez ostrzeżeń, zgodnie z 12.7. Czy nagła śmierć procesu ma dać `warn`, rozstrzyga reguła AD-14; potem test i wpis budowy w epice, którą wskaże architektura.
Update 2026-11-11 (auto), Architecture: rozstrzygnięte w `architecture-mediastation.md`, AD-14, nowy punkt „Wejście w `Failed`”: wpis pętli `appStateChanged` z `to: failed` jest `warn` przy każdej przyczynie, a reszta `appStateChanged` zostaje `info`; `processExited` hosta zostaje `info` z `exitCode` (host nie zna stanu, AD-4); zamknięcie Edge przez użytkownika w kiosku też daje `warn`, bo kończy się `Failed`; wyjście z `Failed` przez AppMenu nadal bez `warn` z wejścia ani z odrzuconego `prepareClose` (12.7), a timeout `Stopping` to nowe wejście z `warn`. Przyczyny bez własnego `warn`, które dostają w tym wpisie jedyny: nagła śmierć procesu i terminy `Starting` i `Stopping`; `cdpLost`, `cdpUnavailable`, `commandFailed` i `pageMessageRejected` dają dwa wpisy. Zwykłe wyjście Moonlighta albo Plexa z ich UI to decyzja stanu w epic-moonlight-native przez architekturę (AD-10), nie wyjątek poziomu. Odsyłacz w AD-10 (czas przyszły: do budowy wpis jest `info`), a nawias „Śladu” `closeResolved`, który liczył `processExited` i `appStateChanged` (oba `info`) jako własny wpis awarii, poprawiony. Odrzucone: `warn` dla `processExited` poza `Stopping` w hoście (host musiałby znać stan) i `warn` tylko dla przyczyn bez własnego `warn` (dwie jednostki mogłyby różnie ocenić, co go ma). Zostaje otwarty na kod: `LogStateChanges` w `OrchestratorLoop.cs`, test pętli, dozwolone `warn` każdej kontroli, której scenariusz kończy się `Failed` (m.in. `tools/check-browserhost-restart.ps1`, kroki P1, P2, P4 i P7, `check-browserhost-reload.ps1`, `check-browserhost-reconnect.ps1`, `check-browserhost-e2e.ps1`; dopuszczenie tylko `appStateChanged` z `to: failed`), i planów odbioru. Architektura wskazuje epic-deploy-resilience, razem z poziomami logu adopcji (DW-190–DW-192, DW-216).
Update 2026-11-25 (auto), Dev 11.4, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zbudowane w commicie c9cbb6d: `OrchestratorLoop.LogStateChanges` loguje `appStateChanged` z `to: failed` na `warn` przy każdej przyczynie, reszta `info`; `Test-FailedStateEntry` w `tools/MediaStation.Checks.psm1` (po `data.to`, nigdy po nazwie); listy dozwolonych `warn` w `check-moonlight-host.ps1` (M2 i M3: dokładnie dwa `warn`), `check-browserhost-restart/-reload/-reconnect/-errors.ps1` i fixture `check-browserhost-e2e`; cztery plany odbioru z uwagą (zbiorczy plan odbioru po inicjatywie sam dopuszcza ten wpis); testy `OrchestratorLoopTests` (`ProcessExited` w `Starting`, `Foreground`, `Background`), `MoonlightFailedStartLoopTests`; `dotnet test MediaStation.slnx` 4528 zielone, 0 czerwonych (1 pominięty, jak przed zmianą); kontrole na żywo `tools/check-supervise.ps1` w etapie E2E (bieg A w kroku 8); `status` zostaje `open` do werdyktu E2E.
owner: epic-deploy-resilience (kod reguły AD-14 „Wejście w `Failed`”: pętla, test, dozwolone `warn` kontroli i planów odbioru)
status: done 2026-11-29
resolution: zbudowane w 11.4 (scalenie `7f78cda4`: `appStateChanged` z `to: failed` na `warn`, listy dozwolonych `warn` kontroli), E2E 11.4 `pass` (bieg A `check-supervise.ps1`, 2026-11-25); status nie był przestawiony po E2E (retro epic-deploy-resilience, P7)
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte; zbudowane w 11.4 (scalenie `7f78cda4`: `appStateChanged` z `to: failed` na `warn`, listy dozwolonych `warn` kontroli), E2E 11.4 `pass` (bieg A `check-supervise.ps1`, 2026-11-25); status nie był przestawiony po E2E (retro epic-deploy-resilience, P7).

### DW-176: Architektura nie zna rodzaju celu `panel` w `actionResult` ani metody `ServiceDriver.onPause`, które dodała budowa 12.9.
origin: budowa 12.9 (2026-11-10 (auto), ran on UM760)
location: _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-6 (kontrakt ServiceDrivera) i AD-7 (tabela komunikatów, `actionResult {target}`)
severity: low
reason: 12.9 dodało `PageActionTarget.Panel` (`src/MediaStation.Core/Contracts/PageMessages.cs`, schemat i typy TS przez `npm run contracts`, AD-16) dla otwarcia panelu dźwięku i napisów albo kliku jego pozycji oraz opcjonalne `onPause?(api)` w `web/page/runtime/driver.ts`, wołane przez runtime przed zatrzymaniem wideo przy `pause` (W8). Dokument architektury wymienia rodzaje celu i metody drivera bez nich. Budowa nie zmienia architektury, bo inne sesje mogą ją czytać w tym czasie (AGENTS.md, „Sessions”).
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: J5.1–J5.13 odbioru potwierdziły na żywo cele `panel` i `ring` w `pageActionResult` (`ring` po ↓ w otwartym panelu, czego tekst AD-7 też nie wymienia).
Update 2026-11-11 (auto), Architecture: rozstrzygnięte w `architecture-mediastation.md`: `panel` na liście `PageActionTarget` w AD-6 i AD-7 (`ring` już na niej był; J5 potwierdził oba), `onPause(api)` w kontrakcie `ServiceDrivera` (AD-6) i w wierszu `pause` tabeli AD-7, nowy punkt AD-6 „Panel dźwięku i napisów na `watch`” (12.9 i 12.14: tylko niezaufane zdarzenia DOM, AD-1 bez zmian), `down` na `watch` otwiera panel (reguły `watch` i przycisków), Back przy otwartym panelu zamyka panel, wariant ringu `inset` w `focus.set` i kursor bez zdarzeń niezaufanych. AD-13 („Hotfix drivera”): hotfix nie zmienia kontraktów, a nowy cel idzie jako `other` do wydania Core (zasada listy celów dla DW-207). Pytanie z przeglądu 12.9: to nie poprawka AD-7 w rozumieniu „Known risk” (ten dotyczył zaufanego wejścia), tylko rozszerzenie zamkniętej listy, które według reguły „Zmiana AD w budowie” (Consistency Conventions) budowa zapisuje sama.
owner: architecture (Winston, AD-6 i AD-7: cel `panel` w `actionResult` i `ServiceDriver.onPause`)
status: done 2026-11-11
Update 2026-11-10 (auto, przegląd 12.9, ran on UM760): AD-6 i AD-7 podają `PageActionTarget` jako zamkniętą listę, a hooki `ServiceDriver` wymieniają po kolei, więc `panel` i `onPause` to rozszerzenie tekstu tych AD, a nie tylko brak w opisie; linia „Never: … zmiana AD-1/AD-7” planu 12.9 dotyczy kanału zaufanych klawiszy (lista AD-1 bez zmian), nie tych dwóch dopisków. Decyzja, czy to poprawka AD-7 w rozumieniu „Known risk” epiki, należy do Build leada (handoff przeglądu, Open).

### DW-177: Netflix rysuje własną białą ramkę wokół otwartego panelu dźwięku i napisów, obok ringu MediaStation na pozycji; DESIGN.md nie ma jeszcze zmierzonego tła panelu.
origin: budowa 12.9 (2026-11-10 (auto), ran on UM760), zrzut `watch-panel.png` w `netflix-dpad-evidence-20261110-092133` (poza repo)
location: _bmad-output/initiative-mediastation-mvp/ux-mediastation/DESIGN.md, `focus-ring-injected-inset` (notatka „Tło panelu Netflixa mierzy wpis 12.9”); EXPERIENCE W9
severity: low
reason: Na zrzucie z żywego kroku 14c panel ma białe obramowanie Netflixa, a ring inset stoi na pozycji wybranych napisów. Czy to łamie zasadę jednego fokusu (Accessibility Floor), ocenia odbiór (J5). Pomiar z 12.9 do notatki tokenu: tło panelu `rgb(38, 38, 38)` (`#262626`), pozycje przezroczyste; biały pas vs tło 15,13:1, ciemny pas vs tło 1,26:1, biały vs ciemny 19,04:1.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: J5.3 odbioru: biała ramka Netflixa widoczna obok ringu, użytkownik bez zastrzeżeń („Tak, działa”).
Update 2026-11-11 (auto), UX: zasada jednego fokusu nie jest łamana. Biała ramka to obramowanie panelu, które rysuje Netflix: wskazuje cały panel, a pozycję wskazuje tylko ring PageRuntime. MediaStation nie zmienia wyglądu elementów Netflixa (EXPERIENCE W9 i Accessibility Floor). Pomiar 12.9 jest w DESIGN.md (notatka `focus-ring-injected-inset`, Elevation & Depth); kontrast niesie biały pas.
owner: ux (decyzja „jeden fokus” i pomiar tła panelu w DESIGN.md)
status: done 2026-11-11
resolution: 2026-11-11 (auto), UX: ramka Netflixa przyjęta jako obramowanie panelu, nie fokus; pomiar tła w DESIGN.md. Bez zmiany kodu.

### DW-178: Przy schowanych kontrolkach ↓ na tytule bez przycisku `control-audio-subtitle` budzi pasek kontrolek Netflixa i daje `actionResult panel`, choć W1 mówi „↓ nic nie robi”.
origin: przegląd 12.9 (2026-11-10 (auto), ran on UM760), soczewka adversarial
location: web/page/drivers/netflix/driver.ts, `requestPanel` (gałąź schowanych kontrolek) i `syncPanel`
severity: low
reason: Bez `control-*` w DOM driver nie wie, czy tytuł ma przycisk panelu, więc wysyła niezaufany ruch myszy; Netflix pokazuje wtedy cały pasek z osią czasu, a prośba wygasa po 2 s bez śladu w logu (wynik `panel` liczony w chwili klawisza). Pasek chowa się sam po bezczynności. Czy to akceptowalne „nic” z W1, ocenia odbiór; naprawa (koniec prośby, gdy pasek wrócił bez przycisku, i osobny wynik w logu) to nowa gałąź i nowa powierzchnia logu, a tytułu bez tego przycisku nie zmierzono.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: J5.3 odbioru: przypadek nie wystąpił, nie dotyczy.
Update 2026-11-11 (auto), UX: przyjęte jako „nic” z W1. Odtwarzanie i ring się nie zmieniają, a pasek Netflixa, który pokaże się na chwilę, chowa się sam. W1 w EXPERIENCE mówi to wprost. Driver się nie zmienia: wynik `panel` w logu dla prośby, która wygasa bez panelu, to tylko dokładność diagnostyki. Gałąź ↓ i tak przepisze pasek kontrolek z DW-198, w którym ↓ pokazuje pasek celowo.
owner: ux (reguła W1 przy schowanych kontrolkach; potem driver Netflixa)
status: done 2026-11-11
resolution: 2026-11-11 (auto), UX: W1 dopuszcza chwilowy pasek Netflixa jako „nic”; bez zmiany kodu, gałąź ↓ wraca w DW-198.

### DW-179: Krok 14c `tools/check-netflix-dpad.ps1` przy panelu, który się nie otworzy, zamknie w trakcie przejścia albo nie zamknie po Back, rzuca zwykły wyjątek, więc cały przebieg kończy się `run aborted`, a kroku nie da się wykluczyć z nazwy z wpisem DW.
origin: przegląd 12.9 (2026-11-10 (auto), ran on UM760), soczewka adversarial
location: tools/check-netflix-dpad/steps-14-watch-keys.ps1, `Test-WatchPanel` (trzy `throw`) i `catch` kroku 14
severity: low
reason: Zatrzymanie przed Back i przed OK chroni konto (Back bez panelu opuszcza odtwarzacz, a OK w panelu wybrałoby pozycję), ale po zmianie DOM panelu u Netflixa reszta kontroli (kroki 14d–f, 15 i dalej) się nie oceni, a AGENTS.md („Acceptance and verification”) każe wykluczać znany czerwony krok z nazwy, przy działającym kodzie wyjścia. Naprawa: własny znacznik (`watch-panel:`), który krok 14 łapie jak `watch-prompt:`, schodzi z odtwarzacza adresem i biegnie dalej.
owner: kontrole D-pada (sweep albo następna epika Netflixa)
status: done 2026-11-10
resolution: 2026-11-10 (auto), budowa 12.10 (ran on UM760): `Stop-WatchPanel` w `tools/check-netflix-dpad/steps-14-watch-keys.ps1` zamiast trzech `throw` w `Test-WatchPanel` rzuca znacznik `watch-panel:`, który catch kroku 14 łapie przed `watch-prompt:`: problemy zostają, bez Back i OK, pozycja wraca jak po przycisku tylko przy zamkniętym panelu (w otwartym strzałki ruszałyby ring; wtedy `returnSkipped`, `exitOffset` i problem ponad 10 s), rekord `watch-keys-stopped`, `msKeydown` = 0, `/browse` z kartami, `watchKeysRan` false, a g i h pomija flaga `$watchKeysStopped` (też w `summary` i werdykcie `tools/check-netflix-dpad.ps1`). `tools/check-watch-keys-prompt.ps1`: trzy przypadki panelu bez `thrown`, z jednym otwarciem `/browse` (`watch-keys-end`), `keydownAtBrowse` 0, bez Back i OK po zatrzymaniu i z problemem; `check-watch-keys-prompt.ps1`, `check-dpad-verdict.ps1`, `check-dpad-title-steps.ps1`, `check-dpad-login-step.ps1` kod 0.
Update 2026-11-10 (auto), niezależny przegląd 12.10: nowe przypadki `panel-stays-open-far` (otwarty panel, gracz ponad 10 s od t0: problem `watch-keys-stopped: left …`, bez strzałek) i `panel-state-unknown` (sonda pada po zatrzymaniu: `returnSkipped` „the panel state is unknown”, bez strzałek), a `panel-stays-open` sprawdza łączną liczbę problemów; kod 0 w 5.1 i 7, `-BreakCase` każdego z trzech kod 1. Sprostowanie komentarzy kroku 14: znany czerwony panel wyklucza id kroku `14`, nie `14c` (14c nie ma własnego `Enter-Step`).

### DW-180: Sonda `tools/netflix-watch-panel-probe.mjs` zapisuje pozycję do przywrócenia dopiero, gdy tytuł gra, więc start od zera zamiast od punktu wznowienia utrwala utratę pozycji.
origin: przegląd 12.9 (2026-11-10 (auto), ran on UM760), soczewki adversarial i edge-case-hunter
location: tools/netflix-watch-panel-probe.mjs, `measure` (`results.t0`) i `finally` (seek do `t0`)
severity: low
reason: W przebiegu 1 karta stała na ~11 s, a `t0` wyszło 0,13 s (DW-168), więc seek „wrócił” na początek odcinka. Przegląd dodał pauzę także przed `t0` i odmowę na bramce profilu (`NotApplicable('profile gate')`), a nagłówek sondy mówi teraz, że poza odczytem gra, pauzuje i przewija wideo. Odczyt punktu wznowienia przed nawigacją (z karty albo modelu odtwarzacza) i odmowa przy rozjeździe to zmiana pomiaru, którego budowa już nie potrzebuje; sondy nie uruchamiano ponownie (brief przeglądu).
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: sonda nie biegła w odbiorze; poprawka idzie z porządkami klientów CDP w `tools/*.mjs`.
owner: epic-netflix-player
status: done 2026-11-28
resolution: 2026-11-28 (auto), budowa 13.1 (dev #2), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): obie sondy czytają punkt wznowienia PRZED `Page.navigate` na `/watch` wspólną regułą z `tools/netflix-probe-common.mjs` (`resumeFromModel`, `resumeRule`, `seekBackAndVerify`). Źródło to model strony `/browse`: `netflix.appContext.state.model.models.graphql.data`, wpis `Movie:` albo `Episode:` z `bookmark.position` (w sekundach), a dla serialu `Show:` przez `currentEpisode.__ref`. Sonda bierze pierwszą kartę `progress-card`, która ma zakładkę w modelu; bez żadnej kończy kodem 2. Gdy odtwarzacz startuje dalej niż 15 s od zakładki, sonda kończy kodem 2 (`resume point mismatch`) i i tak wraca na pozycję sprzed nawigacji. Wyjście ma `resume {source, beforeNavS, atLoadS, targetS, endT, endOk}`; `endOk` to powrót w ±2 s od punktu, w którym odtwarzacz sam wystartował. Dowód (przebiegi po przeglądzie): sonda paska, kod 0, `beforeNavS` 271, `atLoadS` 267,18, `targetS` 271, `endT` 267,18; sonda panelu (`--pass-gate`), kod 0, 267 / 265,22 / 267 / 265,22. Reguła ma też testy bez przeglądarki: `node --test tools/netflix-probe-common.test.mjs`. Pomiar: odtwarzacz startuje 2,1–5,7 s przed zakładką, a `seek(zakładka)` ląduje w tym samym punkcie; każdy przebieg przesuwa więc zakładkę konta o ok. 3 s wstecz.
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: na zamkniętej liście w `description` i `references` wpisu 8.11 (Refactor sweep) w `epic-osk/tickets/tickets.toml` i jego pliku.
Update 2026-11-14 (auto), budowa 8.11 [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): odrzucone w sweepie: zmiana pomiaru `t0` wymaga żywego przebiegu sondy na koncie, a sweep go zakazuje. Zostaje `open`, nowy właściciel: następna epika Netflix.
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-netflix-player` (był: następna epika Netflix (żywy przebieg sondy na koncie)); obserwacje kontroli D-pada i pauzy oraz żywe pomiary na koncie Netflixa przy pracy nad `web/page` i odtwarzaczem.
Update 2026-11-27 (auto), Sofia, inception epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): bilet 13.1 (spike: sonda czyta pozycję do powrotu przed nawigacją).
Update 2026-11-28 (auto), budowa 13.1 (dev #2), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięty regułą wspólną dla obu sond; sonda panelu 12.9 zostaje przy odmowie na bramce profilu bez `--pass-gate`.

### DW-181: Wybór pozycji panelu (W4) niezaufanym `click()` na `li` nie ma żywego dowodu, a driver nie widzi, gdy Netflix taki klik pominie.
origin: przegląd 12.9 (2026-11-10 (auto), ran on UM760), soczewka adversarial; ryzyko z `deferred` planu 12.9
location: web/page/drivers/netflix/driver.ts, `panelKey` (OK); tools/check-netflix-dpad/page-expressions.ps1, `$WatchPromptGuardTemplate` (zatrzymuje każdy klik w pozycję)
severity: medium (unverified)
reason: Kontrola zatrzymuje każdy klik w pozycję, bo żywe przebiegi nie zmieniają wyboru napisów i dźwięku na prawdziwym koncie (brief, `verify` wpisu 9); nawet klik w już wybraną pozycję to działanie na koncie poza tym, co kontrole robią dziś, więc należy do użytkownika (AGENTS.md, „Decisions”). Rozstrzyga J5 odbioru epiki (↓, ↓ do napisów, OK: znacznik i napisy się zmieniają); gdyby Netflix nie przyjmował kliku, potrzebna poprawka AD-1/AD-7 (Known risk epiki).
owner: odbiór epic-netflix-stabilization (J5), potem driver Netflixa
status: done 2026-11-11
resolution: 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: J5.2–J5.3 odbioru (UM760, 2026-11-11): OK na pozycji panelu zmienił napisy z Polish na Polish (CC) niezaufanym kliknięciem, a przywrócenie przeszło tą samą ścieżką; Known risk `isTrusted` nie zachodzi dla W4, AD-1 i AD-7 bez zmian. Druga część (driver nie widzi pominiętego kliku) nie ma dziś objawu; gdy Netflix zacznie odrzucać klik, to nowy wpis. Zamknięte przez PO.

### DW-182: `check-browserhost-errors`, `-reconnect`, `-tracer`, `check-smoke` i `bug23-monitor` nie ustawiają `PSModulePath`, więc uruchomione z PowerShell 7 mogą paść na `Get-NetTCPConnection` albo `Get-FileHash` jak `check-browserhost-restart` przed DW-108.
origin: budowa 12.10 (2026-11-10 (auto), ran on UM760), przy DW-108
location: tools/check-browserhost-errors.ps1, tools/check-browserhost-reconnect.ps1, tools/check-browserhost-tracer.ps1, tools/check-smoke.ps1, tools/bug23-monitor.ps1
severity: low
reason: Windows PowerShell uruchomiony z pwsh 7 dziedziczy `PSModulePath` bez własnych modułów (NetTCPIP, Microsoft.PowerShell.Utility). Te skrypty wołają `Get-NetTCPConnection` albo `Get-FileHash`, a żaden nie ustawia `PSModulePath` na wartości Machine i User, jak robią `check-browserhost-restart.ps1`, `-reload`, `-action`, `-adopt`, `-cdp-reset`, `-e2e` i `check-netflix-*`. Polecenia z planów (`powershell -NoProfile -ExecutionPolicy Bypass -File`) uruchomione z pwsh 7 mogą więc paść bez regresji produktu. Nie widziano porażki; wpis 10 nie podejmuje nowych znalezisk. Poprawka: ta sama linia po imporcie modułu (najlepiej pomocnik w `MediaStation.Checks.psm1` z wpisem w liście eksportów `check-checks-module.ps1`).
Update 2026-11-10 (auto), Build lead epic-netflix-stabilization: wszystkie wpisy epiki są `done`, a nowy wpis to decyzja Sofii, więc bez naprawy w tej epice; właściciela (wpis albo inna epika) ustala Sofia przy zamknięciu epiki.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: odbiór na UM760 potrzebował tego samego obejścia dla nakładki `fp-acceptance` (wrapper z `PSModulePath` Windows PowerShell, P0.5), więc problem jest żywy.
owner: epic-osk (sweep, wpis 8.11); `PSModulePath` w pięciu skryptach
status: done 2026-11-14
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: na zamkniętej liście w `description` i `references` wpisu 8.11 (Refactor sweep) w `epic-osk/tickets/tickets.toml` i jego pliku.
Update 2026-11-14 (auto), budowa 8.11 [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): `Set-ChecksPSModulePath` w `tools/MediaStation.Checks.psm1` (eksport, pozycja w `$moved` i samotest `set-checks-psmodulepath` w `check-checks-module.ps1`), wywołanie tuż po `Import-Module` w `check-browserhost-errors.ps1`, `-reconnect.ps1`, `-tracer.ps1`, `check-smoke.ps1` i `bug23-monitor.ps1`; reguła `psmodulepath-callers` pilnuje wywołań. Kopia w `check-browserhost-e2e.ps1` ma inną kolejność i zostaje. `check-checks-module.ps1` i `check-run-entries.ps1`: kod 0 w Windows PowerShell 5.1 i pwsh 7.
Update 2026-11-14 (auto), niezależny przegląd 8.11 (Review 8.11) [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): uściślenie zakresu: helper wołają tylko pięć skryptów tego wpisu. Własną, poprawną linię `PSModulePath` mają nadal `check-browserhost-action.ps1`, `-adopt.ps1`, `-cdp-reset.ps1`, `-reload.ps1`, `-restart.ps1`, `-e2e.ps1`, `check-netflix-dpad.ps1`, `-pause.ps1`, `-playback.ps1`, `-screens.ps1` i `check-osk-netflix.ps1`; ich przepięcie na helper nie było na zamkniętej liście (DW-26), więc zostają bez zmian.
resolution: budowa 8.11 [ticket 8.11, 2026-11-14 (auto)]: helper `Set-ChecksPSModulePath` w module i wywołania w pięciu skryptach; `tools/check-checks-module.ps1` (case `set-checks-psmodulepath`, reguła `psmodulepath-callers`), kod 0 w 5.1 i pwsh 7.

### DW-183: Kontrola pauzy jest czerwona, gdy karta postępu serialu z kroku 2 gra przez `/watch/<karta>` w 9c2 inny odcinek niż w kroku 2, bo DW-169 zgłasza to jako problem.
origin: budowa 12.10 (2026-11-10 (auto), ran on UM760), żywy przebieg `tools/check-netflix-pause.ps1` (`netflix-pause-evidence-20261110-133137`)
location: tools/check-netflix-pause.ps1 (9c2, `Get-TitleLengthMatch`, `Get-TitleLengthProblems`, `Test-BrowseTitleSeek`)
severity: medium
reason: Krok 2 otworzył kartę 2 (tytuł 2150 s, start 5 s), a 9c2 na tej samej karcie przez `/watch/<karta>` dostał tytuł 2003,29 s: Netflix sam wybrał inny odcinek serialu. Strażnik DW-169 nie przewinął go (konto bez zmiany pozycji tego odcinka poza krótkim odtworzeniem i pauzą), ale zgłosił problem, więc przebieg dał kod 1 przy braku innych problemów. Done when 1 epiki wymaga dwóch kolejnych przebiegów z kodem 0, a przy tym stanie konta karta 2 może dalej dawać ten problem. Do decyzji: zostawić problem (kontrola zgłasza, że 9c2 nie sprawdziła tytułu), zamienić go na lukę `browseTitleRan false` bez wpływu na kod wyjścia, albo w kroku 2 wybierać kartę, której `/watch/<karta>` gra ten sam odcinek. Do czasu decyzji: znany czerwony problem `browse title: … (DW-169)` wykluczany z werdyktu z nazwą (AGENTS.md, „Acceptance and verification”).
owner: epic-netflix-stabilization (decyzja Build leada przed odbiorem; R1, Done when 1)
status: done 2026-11-10
resolution: 2026-11-10 (auto), niezależny przegląd 12.10 (ran on UM760), decyzja Build leada (`description` wpisu 10, `6b3e2e9`): inny odcinek w 9c2 to luka kroku tytułu z `/browse`, a nie problem. `tools/check-netflix-pause.ps1`: `Get-TitleLengthGap` (zastępuje `Get-TitleLengthProblems`) daje lukę `another title than step 2: /watch of title <karta> of the progress cards of step 2 plays a title <d> s long, not the <d2> s of step 2 (another episode), so the step does not seek it (DW-169, DW-183)` bez tytułu; `Get-BrowseTitleGaps` bierze ją z `$browseStep.card`, `chosenLength`, `openLength`, więc `browseTitleRan` false, a kod wyjścia bez zmian; bez seeka tu i w `finally` jak w DW-169. Długość porównywana tylko, gdy coś zagrało (inaczej `unknown` i luka `no usable start`, edge-case-hunter 3). Chybione przywrócenie na tym samym odcinku zostaje problemem (`Get-RestoreProblems`). `.SYNOPSIS` 9c2 zgodnie. Samotest: luka z kartą i długościami, luka bez długości, obie drogi (inny odcinek: jedna luka, zero problemów, bez seeka; ten sam odcinek z chybionym przywróceniem: problem), `-SelfTest` 186 przypadków, kod 0 w 5.1 i 7. Jeden żywy przebieg (brief przeglądu, DW-166): `netflix-pause-evidence-20261110-152127`, kod 0, `VERDICT PASS`, `problems []`; tym razem krok 2 wybrał kartę 1 (1009 s), a 9c2 zagrał ten sam odcinek (1008,71 s, `length same`), przywrócenie z przesunięciem 0, `browseTitleRan` true, luk brak. Droga luki nie zaszła na żywo (zależy od tego, który odcinek wybierze Netflix); pokrywa ją samotest.
Update 2026-11-11 (auto), przegląd 12.13 (ran on UM760, bez żywego przebiegu, DW-166): luka `other` dalej nie zmienia kodu wyjścia, ale od 12.13 obcy odcinek ma własną drogę powrotną (`Invoke-OtherTitleWayBack`): pauza od razu, odczyt po `$RestoreSettleMs`; w 5 s od pierwszej grającej pozycji `kept` (bez seeka), dalej do przodu `restore` przez `Restore-Position` na tę pozycję z jego długością i etapem `browse title, another title`; brak pozycji, pierwsza pozycja < 5 s przy przesunięciu ponad tolerancję i (od przeglądu) cofnięcie o więcej niż 5 s to `unknown`: bez seeka i problem „needs checking”, tak jak chybiony powrót. Od przeglądu `finally` dostaje obcy odcinek jako fallback dopiero po decyzji `restore` (etap `finally, another title`, jego długość), więc przerwanie wcześniej nie seekuje odcinka, który reguła zostawia; nigdy nie seekuje go na pozycję z kroku 2. Luka nazywa drogę powrotną (`stays there`, `went back to`, `missed`, `no position`). Żywy dowód tej drogi: S2 odbioru; to, czego samotest nie rozstrzyga, w DW-197.

### DW-184: `check-smoke.ps1` czeka na `foreground.lock` dopiero po sprawdzeniu „MediaStation już działa”, a reguła `lock-required` tego nie widzi, bo nie śledzi wywołania wewnątrz funkcji.
origin: niezależny przegląd 12.10 (2026-11-10 (auto), ran on UM760; adversarial 2, edge-case-hunter 1 i 12)
location: tools/check-smoke.ps1 (`Get-LiveBlocker` l. ~237, sprawdzenie „already running” l. ~462, wywołania l. ~506, ~543); tools/check-checks-module.ps1 (`Get-LockGaps`)
severity: low
reason: `Wait-ForegroundLock` w `check-smoke.ps1` siedzi w `Get-LiveBlocker`, wołanej po teście `Get-Process -Name 'MediaStation'` na najwyższym poziomie. `Get-LockGaps` porównuje położenie wywołania w tekście, a nie miejsce wywołania funkcji, więc reguła przechodzi. Skutek dziś: przy działającym MediaStation pomiaru pauzy smoke kończy się od razu `could not run` (kod 2) zamiast czekać do 30 min, więc pierwszy plan nie jest odebrany, a kod jest właściwy. Poprawka: wywołanie przed testem „już działa” w `check-smoke.ps1` (zmiana żywej kontroli, z przebiegiem na koncie) i w regule śledzenie funkcji do jej pierwszego wywołania na najwyższym poziomie (oraz dopasowanie `Get-Process MediaStation` bez `-Name` i w cudzysłowie podwójnym). Lista kontroli w regule jest jawna: nowa kontrola pierwszego planu wchodzi do niej w przeglądzie.
Update 2026-11-10 (auto), Build lead epic-netflix-stabilization: wszystkie wpisy epiki są `done`, a nowy wpis to decyzja Sofii, więc bez naprawy w tej epice; właściciela (wpis albo inna epika) ustala Sofia przy zamknięciu epiki.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: bez zmiany treści; zadanie pomiaru dalej nie jest zainstalowane, więc skutek niski.
owner: epic-osk (sweep, wpis 8.11); ważne od ponownej instalacji `MediaStation-PauseMeasure`
status: done 2026-11-14
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: na zamkniętej liście w `description` i `references` wpisu 8.11 (Refactor sweep) w `epic-osk/tickets/tickets.toml` i jego pliku.
Update 2026-11-14 (auto), budowa 8.11 [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): `check-smoke.ps1` czeka teraz na `foreground.lock` (`Wait-ForegroundLock` + `Stop-CouldNotRun`) przed testem „MediaStation już działa”, więc z zajętą blokadą kończy `could not run` (kod 2) przed krokami 1 i 2; reguła `lock-required` w `Get-LockGaps` dopasowuje `(-Name\s+)?['"]?MediaStation['"]?` (także pozycyjnie i w cudzysłowie) i ma nowe próbki w `$requiredProbes`. Odrzucone (zbyt duże dla niskiej wagi): śledzenie funkcji do pierwszego wywołania.
resolution: budowa 8.11 [ticket 8.11, 2026-11-14 (auto)]: kolejność blokady w `check-smoke.ps1` i utwardzona reguła `lock-required` z próbkami w `tools/check-checks-module.ps1` (kod 0 w 5.1 i pwsh 7); śledzenie funkcji do pierwszego wywołania odrzucone jako zbyt duże dla niskiej wagi.

### DW-185: Pięć kontrol z DW-143 kończy się kodem 1 (jak FAIL) przy „MediaStation już działa”, zajętym profilu albo porcie, a reszta kontroli pierwszego planu kodem 2.
origin: niezależny przegląd 12.10 (2026-11-10 (auto), ran on UM760; adversarial 4)
location: tools/check-browserhost-errors.ps1, tools/check-browserhost-reconnect.ps1, tools/check-browserhost-restart.ps1, tools/check-browserhost-tracer.ps1, tools/check-moonlight-return.ps1 (warunki wstępne po `Wait-ForegroundLock`)
severity: low
reason: Od 12.10 tylko zajęta blokada daje w nich `VERDICT could not run` i kod 2; „already running”, przeglądarka na profilu i słuchający port dalej `throw` (kod 1). `check-browserhost-reload`, `-action`, `-adopt`, `check-smoke` i `check-netflix-*` dają w tych samych przypadkach `Stop-CouldNotRun` (kod 2), więc osierocony kiosk z poprzedniej sesji czyta się w pięciu kontrolach jak regresja. To zachowanie sprzed 12.10, poza DW-143 (blokada). Poprawka: `Stop-CouldNotRun` w każdym z pięciu skryptów i użycie go w trzech warunkach wstępnych.
Update 2026-11-10 (auto), Build lead epic-netflix-stabilization: wszystkie wpisy epiki są `done`, a nowy wpis to decyzja Sofii, więc bez naprawy w tej epice; właściciela (wpis albo inna epika) ustala Sofia przy zamknięciu epiki.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: bez zmiany treści.
owner: epic-osk (sweep, wpis 8.11); jeden kod 2 `could not run` dla warunków wstępnych wszystkich kontroli
status: done 2026-11-14
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: na zamkniętej liście w `description` i `references` wpisu 8.11 (Refactor sweep) w `epic-osk/tickets/tickets.toml` i jego pliku.
Update 2026-11-14 (auto), budowa 8.11 [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): pięć kontroli (`check-browserhost-errors.ps1`, `-reconnect.ps1`, `-restart.ps1`, `-tracer.ps1`, `check-moonlight-return.ps1`) przy „już działa”, zajętym profilu i zajętym porcie drukuje `VERDICT could not run: ...` i kończy kodem 2 zamiast `throw` (kod 1); nagłówki o kodach wyjścia poprawione; reguła `preconditions-could-not-run` w `check-checks-module.ps1` zabrania `throw` na tych warunkach.
resolution: budowa 8.11 [ticket 8.11, 2026-11-14 (auto)]: kod 2 `could not run` zamiast `throw` w pięciu kontrolach, reguła `preconditions-could-not-run` w `tools/check-checks-module.ps1` (kod 0 w 5.1 i pwsh 7).

### DW-186: `tools/probe-slow-netflix.mjs` nie biegł na dzisiejszym Netfliksie, podłącza się dopiero, gdy strona jest na `/json/list`, i nie wstrzymuje żądań workerów.
origin: niezależny przegląd 12.10 (2026-11-10 (auto), ran on UM760; adversarial 11, 12, verification-gap 4)
location: tools/probe-slow-netflix.mjs (`DEFAULT_PATTERN`, pętla `/json/list`, `attach`)
severity: low
reason: Sonda biegła tylko na bezgłowym Edge z lokalnym serwerem; domyślny wzorzec `*://www.netflix.com/graphql*` pochodzi z sondy 12.1 i nie był sprawdzony na Netfliksie z 2026-11-10. Sonda odpytuje `/json/list` co 200 ms i dopiero po podłączeniu wysyła `Fetch.enable`, a `check-smoke.ps1` startuje własną przeglądarkę na każdy przebieg, więc pierwsze żądania zimnego startu (bramka profilu, pierwszy `/browse`) idą bez wstrzymania; `Fetch.enable` sesji strony nie obejmuje workerów. Kod 1 przy niczym wstrzymanym (od przeglądu 12.10 także przy `continued` 0) chroni przed pustym przebiegiem, nie przed częściowym. Nagłówek nazywa te ograniczenia. Poprawka: podłączenie do przeglądarki (`/json/version`) z `Target.setAutoAttach {autoAttach, waitForDebuggerOnStart, flatten}` i `Fetch.enable` przed `Runtime.runIfWaitingForDebugger`; potem jeden przebieg z `check-smoke.ps1` na koncie (`paused` > 0, `continued` > 0). Przegląd 12.10 nie puścił sondy obok jedynego przebiegu kontroli pauzy, żeby nie zaburzyć kroków zależnych od czasu (DW-166: brak powtórki).
Update 2026-11-10 (auto), Build lead epic-netflix-stabilization: wszystkie wpisy epiki są `done`, a nowy wpis to decyzja Sofii, więc bez naprawy w tej epice; właściciela (wpis albo inna epika) ustala Sofia przy zamknięciu epiki.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: sonda nie biegła w odbiorze.
owner: initiative-headless-tests
status: open
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: na zamkniętej liście w `description` i `references` wpisu 8.11 (Refactor sweep) w `epic-osk/tickets/tickets.toml` i jego pliku.
Update 2026-11-14 (auto), budowa 8.11 [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): strażnik w `call` w `tools/probe-slow-netflix.mjs`: `Runtime.enable` rzuca `Error('AD-1')` (`node --check` kod 0, bez żywego przebiegu). Odrzucone: `Target.setAutoAttach` i podłączenie przez `/json/version` (żywy przebieg `check-smoke` na koncie). Zostaje `open` z węższym zakresem.
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-netflix-player` (był: następna epika Netflix (żywy przebieg: `Target.setAutoAttach`, podłączenie przez `/json/version`)); obserwacje kontroli D-pada i pauzy oraz żywe pomiary na koncie Netflixa przy pracy nad `web/page` i odtwarzaczem.
Update 2026-11-27 (auto), Sofia, inception epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): bilet 13.12 (narzędzia Netflixa).
Update 2026-11-29 (auto), Dev 13.12 [ticket 13.12], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): kod gotowy offline. `probe-slow-netflix.mjs` podłącza się do przeglądarki przez `/json/version` i `Target.setAutoAttach` (`flatten`, `waitForDebuggerOnStart`), włącza `Fetch.enable` na każdej sesji (strona, iframe, worker, service worker, shared worker) przed `Runtime.runIfWaitingForDebugger`, puszcza żądanie na sesji, z której przyszło, łączy się ponownie po restarcie przeglądarki i kończy kodem 2 przy `foreground.lock`; `runProbe(options, deps)` ma 11 przypadków `node --test` na atrapie przeglądarki (`tools/probe-slow-netflix.test.mjs`). Wpis zostaje otwarty: pierwszy żywy przebieg: nie dotyczy, live checks off by user decision 2026-11-29; nowy właściciel: zbiorczy odbiór na UM760. Do sprawdzenia w odbiorze: (1) auto-attach na poziomie przeglądarki dociera do celów sprzed startu sondy (jest zapas przez `Target.getTargets`), (2) domyślny wzorzec `*://www.netflix.com/graphql*` pasuje do żądań dzisiejszego Netflixa (`node tools/probe-slow-netflix.mjs --pattern "*://www.netflix.com/*" --hold-ms 0 --seconds 60` loguje ścieżki bez wstrzymania), (3) `check-smoke` z sondą wstrzymuje co najmniej jedno żądanie zimnego startu (kod 0).
Update 2026-11-29 (auto), Dev 13.15 [ticket 13.15], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): kod 13.12 jest gotowy offline. Pierwszy żywy przebieg `tools/probe-slow-netflix.mjs` zostaje: live checks off by user decision 2026-11-29. Nowy właściciel: zbiorczy odbiór na UM760 (zmieni go zamknięcie epiki przez Sofię).
Update 2026-11-29 (auto), Sofia, zamknięcie epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-netflix-player); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-187: `verify` wpisu 2 epic-osk czyta kod 0 `tools/check-home-s10.ps1 -InjectHome` jak całe S10, a od 12.10 (DW-75) bez `-Targets` biegnie tylko `shell-hung`.
origin: niezależny przegląd 12.10 (2026-11-10 (auto), ran on UM760; adversarial 8)
location: _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/tickets/tickets.toml (wpis 2, `verify`)
severity: low
reason: Bramka „`-InjectHome` na bieżącej maszynie kończy się kodem 0” przechodzi teraz na samym zawieszonym shellu; Home nad obcym oknem (`edge`, `moonlight`, `desktop`, brama AD-8) nie da się wstrzyknąć z klawiatury i zostaje w odbiorze na UM760. Przed 12.10 ta bramka z domyślnymi celami była z założenia czerwona (DW-75). Końcowa linia przebiegu mówi to od 12.10 wprost (`OK (shell-hung only; edge, moonlight, desktop not run: DW-75)`). Do zrobienia przy doprecyzowaniu epic-osk: w `verify` nazwać `-Targets shell-hung` i Home z pilota nad obcym oknem w odbiorze epiki. Przegląd 12.10 nie zmienia wpisów innych epik.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: epika 12 zamknięta; pliki epic-osk niezmienione w tym zamknięciu. Wpis czeka na sesję nad epic-osk: verify wpisu 2 ma uruchamiać `-InjectHome` z `-Targets` albo mówić, że kod 0 dowodzi tylko `shell-hung`. Pod `Open` handoffu dla Orchestratora.
owner: Sofia (replan epic-osk, 2026-11-11)
status: done 2026-11-11
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: rozstrzygnięte w `epic-osk/tickets/tickets.toml` i pliku wpisu 8.2: `verify` uruchamia `tools/check-home-s10.ps1 -InjectHome -Targets shell-hung` i mówi, że kod 0 dowodzi tylko `shell-hung`; Home pilotem nad obcym oknem (`edge`, `moonlight`, `desktop`) sprawdza odbiór epic-osk na UM760 (Deferred w Notes epiki).

### DW-188: AD-14 „Ślad” i AD-7 (host `action`, `prepareClose`) nie znają `adoptionPending`, nowego pola obu komend ani wyjątku poziomu dla okna czekania na stronę po adopcji.
origin: budowa 12.12 (2026-11-10 (auto), ran on UM760), decyzja Orchestratora z briefu wpisu
location: _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-14 „Ślad” `closeResolved`; AD-7 dostarczenie `action` i `prepareClose` w hoście)
severity: low
reason: Od 12.12 `SendPageAction` i `SendPagePrepareClose` mają wymagane pole `adoptionPending` (`SendPagePrepareClose` także `appFailed` bez wartości domyślnej w C#, F2.19). Orchestrator ustawia flagę w `OnAdopt` tylko dla `web`, zdejmuje ją w `OnPageSessionReady` (każdy stan), w `OnStop` (po odczycie, przed `Stopping`) i w `EnterFailed`; `appFailed` ma pierwszeństwo, więc z `Failed` komenda ma `adoptionPending: false`. Host przy fladze loguje wyniki „brak strony” (`noSession`, `noChannel`, `noRuntime`, `sendFailed`) jako `info` z `reason: adoptionPending` (`pageActionDropped`, `pagePrepareCloseDropped` i Event `PagePrepareCloseDropped`); inne wyniki zostają `warn` z własnym powodem. Pętla loguje `closeResolved {dropped, reason: adoptionPending}` na `info`; `timeout` i `dropped {cdpLost}` zostają `warn`. Architektura opisuje dziś tylko wyjątek `appFailed` (AD-14 „Ślad” `closeResolved`), więc tekst AD-14 i AD-7 trzeba uzupełnić o drugi wyjątek, pole komendy i stałą powodu (`PageDropReasons.AdoptionPending`). Reguła AD-10 (jedna `Page.navigate`, brak `hello` → `CdpLost` → `Failed`) bez zmian. Flaga obejmuje każdą adopcję aplikacji `web` aż do `PageSessionReady`, czyli także okno pytania adopcji i reload DW-56, nie tylko dokument spoza aplikacji, a pętla rozpoznaje ten przypadek po `reason == adoptionPending`, a nie po polu `CloseResolved` (to nie ma nowego pola).
Update 2026-11-11 (auto), niezależny przegląd 12.12 (ran on UM760), zakres z decyzji Build leada (`723c405`, DW-189): `SendPagePause` i `SendPageBack` mają też wymagane pole `adoptionPending` bez wartości domyślnej (z `AppState.AdoptionPending`; pauza po `PageSessionReady` zawsze `false`). Host przy fladze loguje wyniki „brak strony” `pagePauseDropped` (wpis i Event `PagePauseDropped`) i `pageBackDropped` na `info` z `reason: adoptionPending`, a pętla `pauseResolved {dropped, reason: adoptionPending}` na `info`; `notPaused`, `timeout` i `backTimeout` zostają `warn` (DW-192). AD-14 („Ślad” `pauseResolved`, `closeResolved`) i AD-7 (host `action`, `back`, `pause`, `prepareClose`) trzeba więc uzupełnić o cztery komendy, nie dwie. `CloseResolved.AppFailed` nie ma już wartości domyślnej (F2.19). Komentarz `OnPageSessionReady` mówi teraz, że flagę zdejmuje każda gotowa sesja zgłoszona przez host (przyjęte `hello`, odpowiedź na pytanie adopcji, reconnect do tego samego dokumentu), nie tylko odpowiedź strony; tak też trzeba to zapisać w AD-14.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: S29c–S29d odbioru: wpis `info … adoptionPending` nie pojawił się na żywo (okno przed `hello` 2,4–3,9 s; OK trafiło w start kafelka, Back w `backTimeout`, DW-192). Retro rundy 2 R2-F12: komentarze w kodzie wymieniają tylko dwa z czterech poleceń (DW-217).
Update 2026-11-11 (auto), Architecture: rozstrzygnięte w `architecture-mediastation.md` jako opis kodu 12.12, bez zmiany kodu. AD-14, nowy punkt „Okno adopcji (`adoptionPending`)”: flaga należy do Orchestratora, ustawia ją `OnAdopt` dla `web`, zdejmują `PageSessionReady` w każdym stanie (przyjęte `hello`, odpowiedź na pytanie adopcji, reconnect do tego samego dokumentu), decyzja o stopie i `EnterFailed`; wymagane pole w `SendPageAction`, `SendPageBack`, `SendPagePause` i `SendPagePrepareClose` (`appFailed` ma pierwszeństwo); host przy wyniku „brak strony” loguje `info` z `reason: adoptionPending` (stała `PageDropReasons.AdoptionPending`), pętla `pauseResolved` i `closeResolved {dropped}` z tym powodem na `info`; granica: brak `hello` dalej daje `CdpLost` i `Failed` (AD-10). Do tego wyjątki w „Śladzie” `pauseResolved` i `closeResolved` (AD-14), sygnatury komend w AD-14 i w AD-7 („Back”), poziomy `pageActionDropped`, `pageBackDropped` i `pagePrepareCloseDropped` w AD-7 i odsyłacz w AD-10 („Krok `pause` adopcji”). W tym samym punkcie AD-14 („Luki”) kierunek dla DW-190, DW-191, DW-192 i DW-216 (epic-deploy-resilience). Komentarze w kodzie z dwoma z czterech komend zostają w DW-217.
owner: architecture (Winston, AD-14 „Ślad” i AD-7: `adoptionPending` w `action`, `prepareClose`, `pause` i `back`)
status: done 2026-11-11

### DW-189: Home i Back w oknie czekania na `hello` po adopcji dalej dają `warn pagePauseDropped`, `warn pauseResolved {dropped}` i `warn pageBackDropped`, bo `SendPagePause` i `SendPageBack` nie niosą `adoptionPending`.
origin: przegląd budowy 12.12 (2026-11-10 (auto), ran on UM760; blind-hunter)
location: src/MediaStation.Core/Orchestrator/Orchestrator.Leave.cs (`BeginLeave`), Orchestrator.Home.cs (`OnBackPress`); src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs (`DeliverPauseAsync`, `DeliverBackAsync`); src/MediaStation.App/Orchestrator/OrchestratorLoop.cs (`pauseResolved`)
severity: medium
reason: Stan sprzed 12.12, którego wpis nie obejmował (ticket nazywa tylko `pagePrepareCloseDropped`, `closeResolved` i `pageActionDropped`; plan 12.12 i 12.7 zostawiają wpisy pauzy i Back bez zmian). Ścieżka S29–S31: adopcja kiosku na stronie nowej karty, OK na kafelku (`Foreground`), potem Home albo Back przed `hello`; `pause` i `back` trafiają w dokument bez PageRuntime (`noRuntime`), więc log wieczoru ma `warn` mimo oczekiwanej ścieżki (R4). Na Netfliksie okno trwa tyle, ile ładowanie strony startowej (sekundy), na lokalnym `startUrl` kontroli milisekundy, więc żaden żywy przebieg budowy go nie trafił. Poprawka wzorem 12.12: `adoptionPending` w `SendPagePause` i `SendPageBack` (z `AppState.AdoptionPending`), host i pętla na `info` z `reason: adoptionPending` dla wyników „brak strony”; dopisek do AD-14 razem z DW-188.
owner: epic-netflix-stabilization (Sofia przy zamknięciu epiki albo przed odbiorem; S29–S31)
status: done 2026-11-11
resolution: 2026-11-11 (auto), niezależny przegląd 12.12 (ran on UM760), decyzja Build leada (`description` wpisu 12, `723c405`): wpis 12 obejmuje DW-189. `SendPagePause` i `SendPageBack` niosą wymagane `adoptionPending` (`BeginLeave` i `OnBackPress` z `AppState.AdoptionPending`, pauza z `OnPageSessionReady` `false`, `SmokeFlow` `false`); `DeliverPauseAsync` i `DeliverBackAsync` przy fladze i wyniku „brak strony” (`noSession`, `noChannel`, `noRuntime`, `sendFailed`) logują `info` z `reason: adoptionPending` (pauza także w Evencie `PagePauseDropped`), inne wyniki i brak flagi `warn` jak dotąd; `LogPauseResolved` daje `info` dla `dropped` z `reason: adoptionPending`, `notPaused` i `timeout` zostają `warn`. Testy: teorie hosta `Pause_drop_with_adoption_pending_…` i `Back_drop_with_adoption_pending_…`, Orchestrator (`Home_and_back_after_adoption_…`, `Start_without_adoption_…_in_pause_or_back`, pauza po gotowej sesji `false`), pętla (`Pause_resolved_…` z `adoptionPending` → `Info`, `noChannel` → `Warn`), kontrakt (pole wymagane, brak pola → `JsonException`, brak wartości domyślnej), J4Pump `ForeignDocument_back_and_home_while_waiting_for_hello_…` (Back i Home w oknie na prawdziwym Orchestratorze i hoście, po `hello` znów `warn`). Czerwone na `985c2cc` (osobny worktree): test J4Pump i wiersz pętli `Expected: Info, Actual: Warn`; teorie hosta (nie kompilują się na bazie) czerwone przez mutację nowych gałęzi (8 wierszy z flagą i „brak strony”). `dotnet test` 3003/3003. Zostaje `warn backTimeout` po Back w oknie: DW-192.

### DW-190: `AppState.AdoptionPending` nie ma limitu czasu: adopcja, która kończy się błędem programu bez `PageSessionReady` i bez `CdpLost`, zostawia flagę do stopu.
origin: niezależny przegląd 12.12 (2026-11-11 (auto), ran on UM760; edge-case-hunter 1, adversarial 2)
location: src/MediaStation.Core/Orchestrator/Orchestrator.Attach.cs (`OnAdopt`); src/MediaStation.App/Hosts/Browser/BrowserHost.Probe.cs (`ProbeAdoptedDocumentAsync`, `browserCommandFailed`, `browserProbeFailed` po `AppWindowAttached`); BrowserHost.Document.cs (`SendAndAwaitHelloAsync`, `cdpReconnectFailed`)
severity: low
reason: Flagę zdejmuje tylko `PageSessionReady`, stop i `EnterFailed`. Gdy pytanie adopcji albo czekanie na `hello` kończy się wyjątkiem (wpis `error` `browserCommandFailed`, `cdpReconnectFailed`), żaden z tych faktów nie przychodzi, więc do końca życia instancji (godziny) każdy wynik „brak strony” klawisza, Back, pauzy i zamknięcia tej aplikacji jest `info` z `reason: adoptionPending`. Ścieżka zaczyna się od błędu programu z własnym wpisem `error`, więc wieczór nie jest „czysty”, ale późniejsza prawdziwa utrata strony nie da już `warn`. Poprawka w Orchestratorze: termin (np. `cdpConnectTimeout + cdpReconnectTimeout` z zapasem) od `OnAdopt`, po którym flaga gaśnie, albo fakt hosta o porzuceniu adopcji. Odrzucone przy budowie 12.12 jako ścieżka tylko przy błędzie programu; przegląd odkłada je zamiast odrzucać, bo skutek trwa całą instancję.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: retro rundy 2 R2-F8 (ścieżka hosta kończąca się `cdpReconnectFailed`, `BrowserHost.Document.cs:182`, zostawia flagę, więc późniejsze odrzucenia idą na `info`) to ten wpis.
Update 2026-11-11 (auto), Architecture: reguła flagi jest w AD-14, „Okno adopcji” (DW-188); kierunek tego wpisu w „Lukach” tego punktu: okno kończy się także bez werdyktu hosta. Każde ustawienie flagi (`OnAdopt`, sygnał DW-191) planuje jeden stały termin `TimerElapsed` (komendy w oknie go nie przesuwają, inaczej niż `windowResultTimeout`); każde zdjęcie flagi (`PageSessionReady`, decyzja o stopie, `EnterFailed`) wysyła `CancelTimer`, a upływ przy zdjętej fladze nic nie daje. Wartość `cdpConnectTimeout` + 3 × `cdpReconnectTimeout` (czekanie na `hello`, reconnect i ponowne czekanie), upływ zdejmuje flagę z wpisem pętli `adoptionWindowExpired {appId}` na `warn`.
owner: epic-deploy-resilience (adopcja po awarii jest tam drogą każdego restartu pod `--supervise`, AD-2, AD-10; razem z DW-190, DW-191, DW-192, DW-216; reguła flagi po decyzji AD-14 z DW-188)
Update 2026-11-25 (auto), Dev 11.5, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte w tickecie 11.5. Każde ustawienie flagi (`RaiseAdoptionWindow`: `OnAdopt` i fakt `adopted: true` w `Starting`) planuje jeden stały termin `cdpConnectTimeout + 3 × cdpReconnectTimeout` (domyślnie 105 s, `config.Settings`), każde zdjęcie (`LowerAdoptionWindow`: `PageSessionReady`, decyzja o stopie, `EnterFailed`) wysyła `CancelTimer`, a upływ przy fladze zdejmuje ją z `warn adoptionWindowExpired {appId}`, bez komend i snapshotu. Testy w `OrchestratorAdoptionWindowTests` i `OrchestratorLoopAdoptionWindowTests`. Na żywo upływ nie zachodzi (host zawsze daje werdykt), więc dowód jest w testach.
status: closed

### DW-191: OK na kafelku `web` w trakcie `ProbeExisting` po restarcie MediaStation daje start, który przejmuje adoptowaną sesję bez `OnAdopt`, więc okno czekania na stronę zostaje bez `adoptionPending`.
origin: niezależny przegląd 12.12 (2026-11-11 (auto), ran on UM760; adversarial 3)
location: src/MediaStation.Core/Orchestrator/Orchestrator.Attach.cs (`AppWindowAttached` w `Starting`, `OnAdopt`); src/MediaStation.App/Hosts/Browser/BrowserHost.Launch.cs (`TryReuseAdopted`); BrowserHost.Probe.cs
severity: low
reason: Po restarcie MediaStation podczas odtwarzania Orchestrator wysyła `ProbeExisting`. Jeśli użytkownik da OK na kafelku, zanim sonda odpowie, kafelek jest `Starting`, a `AppWindowAttached` sondy jest obsłużone jako okno startu (`Foreground`), nie jako adopcja; host w `StartApp` czeka na sondę i przejmuje adoptowaną sesję (`startReusedAdopted`), której pytanie adopcji albo nawigacja na `startUrl` dalej trwa. Flaga zostaje `false`, więc zamknięcie, klawisze, Back i Home w tym oknie dają `warn` jak przed 12.12 (brak fałszywego `info`, tylko niedomknięte R4 na wąskiej ścieżce). Poprawka wymaga sygnału hosta, że start przejął adoptowaną sesję (pole faktu albo osobny Event), albo reguły w Orchestratorze dla okna w `Starting` przy niezakończonej sondzie; test J4Pump: `LaunchApp` przed odpowiedzią sondy, dokument obcy, Zamknij przed `hello`.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: retro rundy 2 R2-F10 (kafelek uruchomiony przed `AppWindowAttached` sondy nie dostaje flagi) to ten wpis. S29d odbioru: OK w oknie przed `hello` obsłużone jako start kafelka (`appStateChanged` background → foreground), bez żadnego `*Dropped`.
Update 2026-11-11 (auto), Architecture: reguła flagi jest w AD-14, „Okno adopcji” (DW-188); kierunek tego wpisu w „Lukach”: flaga opisuje sesję adoptowaną bez `PageSessionReady`, a jej właścicielem zostaje Orchestrator. Sygnałem jest wymagane pole `adopted: bool` w `AppWindowAttached` (AD-15, AD-16): `true` w każdym fakcie ścieżki sondy (także powtórzonym przez `TryReuseAdopted`), `false` po starcie procesu, tak samo w MoonlightHost i NativeAppHost. Orchestrator ustawia flagę dla `web` przy pierwszym stosowanym fakcie z `adopted: true`, w `NotRunning` (`OnAdopt`) i w `Starting`, a drugi fakt ignoruje jak dotąd; fakt sondy idzie przed instalacją CDP, więc wyprzedza `PageSessionReady` (reguła hosta z testem). Wybrane po przeglądzie adwersarza: sygnał w drugim fakcie albo w `CommandCompleted` przepadłby, bo Orchestrator stosuje tylko pierwszy `AppWindowAttached`.
owner: epic-deploy-resilience (adopcja po awarii jest tam drogą każdego restartu pod `--supervise`, AD-2, AD-10; razem z DW-190, DW-191, DW-192, DW-216; reguła flagi po decyzji AD-14 z DW-188)
Update 2026-11-25 (auto), Dev 11.5, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte w tickecie 11.5. `AppWindowAttached` ma wymagane pole `adopted` (sonda i powtórzenie przez `TryReuseAdopted` `true`, start procesu `false`, Moonlight przejmujący żywego klienta `true`); Orchestrator ustawia flagę dla `web` przy pierwszym stosowanym fakcie z `adopted: true` w `NotRunning` i w `Starting` (obie podgałęzie). Testy: `OrchestratorAdoptionWindowTests`, J4Pump `ForeignDocument_ok_before_the_probe_fact_gets_the_window_and_key_back_home_and_close_in_it_are_info`, fakty hostów z `adopted`. Kontrole na żywo (`check-browserhost-adopt.ps1` krok 8, `check-supervise.ps1` bieg F) zapisują, która gałąź zaszła.
status: closed

### DW-192: Back w oknie czekania na `hello` po adopcji dalej daje `warn backTimeout`: host loguje niedostarczone `back` na `info` (DW-189), ale bez Eventu Orchestrator czeka na termin 500 ms.
origin: niezależny przegląd 12.12 (2026-11-11 (auto), ran on UM760), przy zakresie DW-189
location: src/MediaStation.Core/Orchestrator/Orchestrator.Home.cs (`OnBackPress`, `PendingBack`, termin `BackPolicy.PageAnswerTimeout`); src/MediaStation.App/Orchestrator/OrchestratorLoop.cs (`backTimeout`)
severity: medium
reason: `DeliverBackAsync` nie wysyła Eventu przy nieudanym dostarczeniu (AD-7), więc po `info pageBackDropped {adoptionPending}` Orchestrator dalej czeka na `PageBackAnswered` i po 500 ms wychodzi na ekran główny z `warn backTimeout`. Ścieżka S29–S31: adopcja, OK na kafelku, Back przed `hello`; log wieczoru ma jeden `warn` mimo oczekiwanej ścieżki (R4). Brief przeglądu 12.12 (decyzja Build leada, `723c405`) zostawia `timeout` na `warn`, więc przegląd tego nie zmienia. Możliwe poprawki: `PendingBack` pamięta `AdoptionPending` komendy, a `backTimeout` przy fladze idzie na `info` z `reason: adoptionPending`; albo host wysyła Event niedostarczonego `back` (jak `PagePauseDropped`), a Orchestrator wychodzi od razu. Obie zmieniają AD-7 albo AD-14 (Winston, DW-188).
Update 2026-11-11 (auto), Acceptance (UM760, HEAD 56c6511, wiersz S29d): potwierdzone na żywo. Back wysłany ok. 0,4 s po OK na kafelku w oknie przed hello po adopcji kiosku spoza aplikacji dał warn backTimeout (cmdId 26, 13:03:31,39Z) i po hello backResolved staleAnswer; żaden wpis pageBackDropped z reason adoptionPending nie pojawił się (host nie zgłosił odrzucenia), a OK obsłużyło się jako LaunchApp kafelka, bez pageActionDropped. Użytkownik nie uchylił decyzji o dozwolonym ostrzeżeniu (D1).
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: użytkownik w D1 odbioru nie uchylił dopuszczenia `warn backTimeout` w tym oknie, więc R4 epiki 12 zostaje z tym znanym wyjątkiem; naprawa (Event przy nieudanym `back` albo termin zależny od `adoptionPending`) przechodzi przez AD-7 (DW-188).
Update 2026-11-11 (auto), Architecture: wybrany termin zależny od flagi, a nie Event; kierunek w AD-14 („Okno adopcji”, „Luki”, „Terminy w oknie”) i AD-7 („Back”). S29d pokazał, że `back` w trakcie nawigacji adopcji nie jest odrzucony, tylko `evaluate` czeka do końca nawigacji (`pageBackDelivered` 399 ms po `backTimeout`, bez `pageBackDropped`), więc tytuł wpisu („host loguje niedostarczone `back` na `info`”) nie opisuje żywego przypadku. Reguła: czekanie Back, opuszczenia i zamknięcia pamięta `adoptionPending` komendy, na której wynik czeka, a jego termin z tą flagą daje `backTimeout`, `pauseResolved {timeout}` i `closeResolved {timeout}` na `info` z `reason: adoptionPending`; bez flagi `warn` jak dziś. Zakres rośnie więc o terminy `pause` i `prepareClose` w oknie (Home i Zamknij przed `hello`). Nieudane dostarczenie dalej nie skraca terminu. Odrzucone: Event `PageBackDropped`, bo nie obejmuje S29d. Strona, która nie przyjdzie, dalej daje `warn cdpLost` i `Failed`, a po DW-190 `warn` z terminu okna.
owner: epic-deploy-resilience (adopcja po awarii jest tam drogą każdego restartu pod `--supervise`, AD-2, AD-10; razem z DW-190, DW-191, DW-192, DW-216; reguła flagi po decyzji AD-14 z DW-188)
Update 2026-11-25 (auto), Dev 11.5, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte w tickecie 11.5. `PendingBack`, `PendingLeave` i `PendingClose` pamiętają `adoptionPending` komendy; termin z flagą daje `info backTimeout {appId, cmdId, reason: adoptionPending}`, `pauseResolved {timeout}` i `closeResolved {timeout}` z tym powodem, bez flagi `warn` jak dotąd (`PageSessionReady` w czekaniu na pauzę przejmuje korelację komendą z `false`). Poziom wybiera `reason` porównany ze stałą `PageDropReasons.AdoptionPending`, nie flaga. Testy: `OrchestratorAdoptionWindowTests`, `OrchestratorLoopAdoptionWindowTests`.
status: closed

### DW-193: Gdy w skanie urządzeń audio padną wszystkie, rzut ostatniej porażki (`throw lastFailure!`) gubi oryginalny ślad stosu, więc `warn audioUnavailable` pokazuje stos z `AudioManagerCache.Scan`, a nie z wywołania COM, które rzuciło.
origin: przegląd budowy 12.11 (2026-11-11 (auto), ran on UM760; blind-hunter, edge-case-hunter)
location: src/MediaStation.App/Platform/Audio/AudioManagerCache.cs, `Scan` (rzut po `EndScan`)
severity: low
reason: Zachowanie sprzed 12.11 (ta sama instrukcja w starej pętli `CoreAudioSessionBackend.Enumerate`), przeniesione bez zmian, gdy pętla trafiła do `Scan`. Poprawka jednowierszowa: `ExceptionDispatchInfo.Capture(lastFailure).Throw()`; poza zakresem 12.11, bo nie wpływa na regułę audio, tylko na diagnostykę.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: bez zmiany treści.
owner: initiative-shell-moonlight-settings
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-moonlight-native, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-shell-moonlight-settings` (był: epic-moonlight-native (AudioRouter dla sesji Moonlight i aplikacji natywnych, CAP-5)); hosty Moonlight i aplikacji natywnych (`Hosts/Moonlight`, `Hosts/Native`, AudioRouter ich sesji): przy pracy nad hostami w inicjatywie hostów Moonlight i ustawień.

### DW-194: `CoreAudioSessionBackend.Activate` rzutuje `(IAudioSessionManager2)activated` poza `try`, więc przy `InvalidCastException` obiekt aktywacji nie dostaje `ReleaseComObject`, a urządzenie jest aktywowane od nowa w każdym skanie.
origin: przegląd budowy 12.11 (2026-11-11 (auto), ran on UM760; blind-hunter)
location: src/MediaStation.App/Platform/Audio/CoreAudioSessionBackend.cs, `Activate`
severity: low
reason: Kod z 12.10, nietknięty przez 12.11. `IMMDevice.Activate` z IID `IAudioSessionManager2` zwraca ten interfejs, więc rzut jest praktycznie nieosiągalny, a RCW zwolni GC. Poprawka: rzutowanie wewnątrz `try`, które zwalnia `activated`.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: bez zmiany treści.
owner: initiative-shell-moonlight-settings
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-moonlight-native, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-shell-moonlight-settings` (był: epic-moonlight-native (AudioRouter dla sesji Moonlight i aplikacji natywnych, CAP-5)); hosty Moonlight i aplikacji natywnych (`Hosts/Moonlight`, `Hosts/Native`, AudioRouter ich sesji): przy pracy nad hostami w inicjatywie hostów Moonlight i ustawień.

### DW-195: Wyjątek sesji audio z innym HRESULT-em niż `AUDCLNT_E_DEVICE_INVALIDATED`, który też oznacza nieświeży obiekt COM (np. `RPC_E_DISCONNECTED` 0x80010108), daje jeden `warn audioSessionFailed` i nie porzuca backendu.
origin: przegląd budowy 12.11 (2026-11-11 (auto), ran on UM760; edge-case-hunter)
location: src/MediaStation.App/Platform/Audio/AudioRouterEngine.cs, `Apply` (klasyfikacja `DeviceInvalidatedHResult`)
severity: medium (unverified)
reason: 12.11 porzuca backend tylko przy 0x88890004, bo tylko ten kod nazywa ticket i tylko on wystąpił w S42. Nie wiadomo, czy nieświeży menedżer sesji Core Audio rzuca jeszcze coś innego; gdyby tak, zostaje nieświeży menedżer z F2.1, choć z widocznym `warn`. Rozstrzyga `reason` i HRESULT wpisów `audioSessionFailed` z logu S42 odbioru albo dokumentacja Core Audio.
Update 2026-11-11 (auto), Acceptance (S42): w oknie 12:44-13:08Z audioSessionFailed 0 i audioSessionInvalidated 0, zdarzeń Kernel-PnP VID_05E3 brak: nie było HRESULT-ów do odczytania, wpis zostaje otwarty.
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: S42 bez danych (zero `audioSessionFailed` i `audioSessionInvalidated`, brak zdarzeń `VID_05E3`).
owner: initiative-shell-moonlight-settings
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-moonlight-native, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-shell-moonlight-settings` (był: epic-moonlight-native (AudioRouter dla sesji Moonlight i aplikacji natywnych, CAP-5); obserwacja w każdym odbiorze z hubem USB); hosty Moonlight i aplikacji natywnych (`Hosts/Moonlight`, `Hosts/Native`, AudioRouter ich sesji): przy pracy nad hostami w inicjatywie hostów Moonlight i ustawień.

### DW-196: Tolerancja długości 0,5 s w kroku 9c2 kontroli pauzy opiera się na jednym pomiarze tego samego strumienia, więc ten sam odcinek z długością dalej niż 0,5 s wyszedłby jako inny.
origin: niezależny przegląd 12.13 (2026-11-11 (auto), ran on UM760; edge-case-hunter 8, adversarial 10)
location: tools/check-netflix-pause.ps1 (`$TitleLengthToleranceSeconds`, `Get-TitleLengthMatch`, `Get-TitleMatch`)
severity: low (unverified)
reason: Od 12.13 bez id po obu stronach (i przy równych id ze znanymi długościami) długość w pełnej precyzji decyduje z tolerancją 0,5 s, a nie 1 s po zaokrągleniu. Jedyny pomiar to 12.10 (1008,71 s w obu krokach przebiegu `netflix-pause-evidence-20261110-152127`). Gdyby Netflix po restarcie aplikacji dał temu samemu odcinkowi inny strumień o długości różnej o 0,5–1 s, 9c2 da `other`: luka, `browseTitleRan` false, kod wyjścia bez zmian, bez szkody na koncie (droga obcego odcinka), ale bez pokrycia DW-118. Rozstrzyga S2 odbioru: w rekordzie `browse-title` z `measurements.jsonl` `chosenLength`, `openLength` (pełna precyzja), `byId` i `sameId` (od przeglądu 12.13). `sameId: true` przy `length: other` to ten przypadek; wtedy tolerancja do poszerzenia albo id jako jedyny klucz przy obu id.
Update 2026-11-11 (auto), Acceptance (S2): żywy przebieg 9c2 na UM760 trafił w inny odcinek (długość 1708,12 s przy 1745,08 s w kroku 2, byId true, sameId false), czyli różnica 37 s daleko poza tolerancją 0,5 s; przypadek jednego strumienia z długością dalej niż 0,5 s nie wystąpił, więc DW-196 nadal bez pomiaru.
owner: odbiór epic-netflix-stabilization (S2)
status: done 2026-11-11
resolution: 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: S2 odbioru (UM760, 2026-11-11): rozpoznanie po id odcinka zadziałało (`byId true`, `sameId false`, długości 1745,08 s i 1708,12 s), a id z sesji `watch…` jest id odcinka, nie serialu (odpowiedź na R2-F6 retro rundy 2). Tolerancja 0,5 s jest tylko zapasem bez id, a jej fałszywe „inny” daje lukę, nie problem ani seek. Porzucone jako osobna praca. Zamknięte przez PO.

### DW-197: Pierwsza pozycja obcego odcinka w kroku 9c2 kontroli pauzy jest punktem wznowienia Netflixa tylko z założenia: start od ~0 w tolerancji, `First` z sondy po oczekiwaniach i skok do przodu nie są zmierzone.
origin: niezależny przegląd 12.13 (2026-11-11 (auto), ran on UM760; adversarial 1, 4, 6)
location: tools/check-netflix-pause.ps1 (`Get-OtherTitleWayBack`, `Get-OtherTitleStart`, `$playingNow`/`$firstPlaying` w 9c2)
severity: medium (unverified)
reason: Droga powrotna obcego odcinka (12.13) mierzy przesunięcie od pierwszej grającej próbki. (1) Pierwsza pozycja < 5 s z przesunięciem w tolerancji to `kept`: jeśli Netflix zaczyna od ~0 przed seekiem do punktu wznowienia (DW-168: 0,13 s przy pozycji ~11 s), pauza i wyjście mogą zapisać ~0,4 s, czyli skasować pozycję konta tego odcinka bez problemu; zamiana na `unknown` czyniłaby czerwonym przebieg, w którym Netflix wybrał nowy odcinek od 0. (2) Gdy żadna próbka w oczekiwaniach nie spełniła warunku, `First` to `$openProbe.t` (decyzja (auto) budowy 12.13), który może być dalej niż punkt wznowienia, jeśli czas płynął bez `readyState ≥ 3`. (3) Przesunięcie do przodu ponad 5 s w oknie kilku wywołań CDP to raczej seek Netflixa po pierwszej próbce niż granie; wtedy `restore` cofa odcinek na nieaktualną pozycję. Cofnięcie o ponad 5 s od przeglądu daje `unknown` bez seeka. Rozstrzyga S2 odbioru: rekord `other` w `browse-title` (`first`, `now`, `wayBack`, `restore`) i log aplikacji (`pagePlayback` z pozycjami tego odcinka przed i po 9c2) przy karcie, która gra inny odcinek; możliwa poprawka to czas zegarowy pierwszej próbki i reguła „przesunięcie większe niż czas od próbki + tolerancja → `unknown`”.
Update 2026-11-11 (auto), Acceptance (S2): pierwszy żywy pomiar drogi powrotnej innego odcinka: first 0 s, po pauzie 0 s, droga kept (start od ~0, bez skoku do przodu); przypadki skoku do przodu i pierwszej pozycji w tolerancji nie wystąpiły. Rekord browse-title: chosenLength 1745,08, openLength 1708,12, byId true, sameId false.
owner: odbiór epic-netflix-stabilization (S2)
status: done 2026-11-11
resolution: 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: S2 odbioru (UM760, 2026-11-11): pierwszy żywy pomiar drogi powrotu innego odcinka `first 0`, `now 0`, `kept`. Retro rundy 2 R2-F3 (`kept` porównuje z pierwszą grającą próbką, do 5 s) to ten wpis; przesunięcie do 5 s przyjął użytkownik (D1). Niezmierzone przypadki (skok do przodu, pierwsza pozycja w tolerancji) zostają w regule kontroli, a ochronę reguły pierwszej próbki daje DW-214. Porzucone jako osobna praca. Zamknięte przez PO.

### DW-198: Na odtwarzaczu Netflixa focus nie chodzi po kontrolkach odtwarzacza (play, następny odcinek, głośność, przewijanie, odcinki); ↓ otwiera od razu panel dźwięku i napisów.
origin: odbiór epic-netflix-stabilization na UM760 (2026-11-11, HEAD 56c6511), plan odbioru tickets/epic-netflix-stabilization/epic-netflix-stabilization-um760-acceptance.md, wiersz J5.3 i werdykt użytkownika
location: _bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md, Interaction Primitives → „Odtwarzacz Netflixa (`watch`)” (W1, W10: reszta kontrolek bez mapowania); web/page/drivers/netflix/driver.ts
severity: low
reason: Użytkownik przy odbiorze (accepted): panel dźwięku i napisów jest jedyną kontrolką odtwarzacza dostępną pilotem, a ↓ otwiera go od razu. Docelowo focus ma chodzić po elementach odtwarzacza (play, następny, głośność, przewijanie, odcinki), OK wybiera element i dopiero wtedy pokazuje się odpowiedni panel. Nie na teraz, ale w wersji ostatecznej (CAP-8, D-pad wystarcza do każdej akcji).
Update 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: pod `Open` handoffu zamknięcia dla Orchestratora; DW-201 (model nieudanego zamknięcia panelu) idzie razem z nim, bo nowy ruch focusu przepisze reguły W5 i W8.
Update 2026-11-11 (auto), UX: kierunek docelowy jest w EXPERIENCE (sekcja „Kierunek docelowy: pasek kontrolek odtwarzacza”): ↓ pokazuje pasek kontrolek z ringiem, a OK otwiera panel kontrolki. Zostają klawisze oglądania, nakładka, przycisk pominięcia oraz W3, W4, W8 i W9. Zmieniają się W1, część W2, W5, W6 (miejsce paska w łańcuchu), W7, W10 i J5. W1–W10 obowiązują do budowy. Przed budową idzie pomiar na żywym odtwarzaczu (niezaufany klik kontrolek i pozycji paneli, suwak głośności i oś czasu bez klawiatury, chowanie paska), potem AD-6 i AD-7 przez architekturę; nowy zaufany klawisz tylko przez AD-1. Rekomendacja: osobna epika odtwarzacza Netflixa po epikach MVP, które jeszcze czekają, a nie `epic-osk` (nie dotyczy klawiatury, a przepisuje gałąź `watch` drivera); razem z DW-219.
owner: epic-netflix-player (epika 13, szkielet; decyzja Sofii 2026-11-11 (auto), replan epic-osk)
status: done 2026-11-28
resolution: 2026-11-28 (auto), Dev 13.9: cały zakres DW-198 jest zbudowany (pasek i ruch 13.6, panele 13.7, głośność i oś czasu 13.8, pamięć i W8 13.9); prawdziwy pilot i wybór napisów idą do zbiorczego odbioru na UM760, nie do rejestru.
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: nie idzie do epic-osk. Nowa epika 13 `epic-netflix-player` („Odtwarzacz Netflixa pilotem: pasek kontrolek”) jako szkielet po `epic-deploy-resilience` w `tickets/tickets.toml` inicjatywy i `tickets/epic-netflix-player/epic-netflix-player.md`, bez cięcia na wpisy; inception ma pomiar, AD-6 i AD-7 przez architekturę i refinement UX (rekomendacja UX).
Update 2026-11-27 (auto), Sofia, inception epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): cała epika: bilety 13.1–13.9 (pomiar, UX, architektura, pasek kontrolek z ringiem i panele).
Update 2026-11-28 (auto), Dev 13.6: pasek kontrolek z ringiem jest w driverze (moduł `watch-bar-controller.ts`): ↓ pokazuje pasek z ringiem na play/pauzie (niezaufane ruchy wskaźnika), ←/→ chodzą po rzędzie z W10 bez zawijania, OK klika (play/pauza, następny odcinek; na dźwięku i napisach otwiera panel z 12.9), Back chowa pasek, drugi Back robi `history.back`, pasek bez klawisza chowa się po 5 s, a ring schodzi najpóźniej 6 s po klawiszu; kontrakt Core ma wymagane pole `repeat` w `action`. Zostaje dla wpisów 13.7–13.9: oś czasu i ↑ z rzędu na oś, panele głośności, odcinków i prędkości (OK na nich daje dziś `none`), pamięć ostatniej kontrolki oraz `onPause` zdejmujący pasek i ring (W8).
Update 2026-11-28 (auto), Dev 13.7 [ticket 13.7], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): panele odcinków i prędkości otwiera OK na przycisku paska (najechanie, bez `click()`), a Back oddaje ring przyciskowi; pasek trzyma się przy otwartym panelu (W11). Panel głośności, oś czasu i pamięć ostatniej kontrolki zostają we wpisach 13.8 i 13.9. Żywy krok 14c: `panelHeld` true dla prędkości i odcinków (dowody `netflix-dpad-evidence-20261128-124429`).
Update 2026-11-28 (auto), Dev 13.8 [ticket 13.8], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): pasek ma drugi poziom i panel głośności. ↑ z rzędu przenosi ring na oś czasu, ↓ wraca na kontrolkę, z której ring poszedł, ←/→ na osi to zaufane `ArrowLeft` i `ArrowRight`, OK na głośności otwiera panel najechaniem (bez `click()`, bez zmiany wyciszenia), a ↑/↓ na suwaku zmieniają głośność o 10 % w granicach 0–100 %. Zostaje pamięć ostatniej kontrolki przy tytule (wpis 13.9).
Update 2026-11-28 (auto), Dev 13.9 [ticket 13.9], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): ↓ stawia ring na kontrolce użytej ostatnio przy tym samym tytule (klucz `seriesId ?? videoId`, pamięć w zmiennej modułu `watch-bar-controller.ts`, bez zapisu i logu), a bez niej albo gdy pasek jej nie pokazuje na play/pauzie; `onPause` woła `dropBar`, więc po Home, Alt+Tab, adopcji i wybudzeniu powrót zastaje odcinek na pauzie bez paska i ringu, a OK go wznawia. Krok 14c `tools/check-netflix-dpad.ps1` ma J5 przez pasek (8b, 8c, 31, 32), a `tools/check-netflix-pause.ps1` krok 5b (Home przy pasku); oba przeszły na żywo. Z prawdziwym pilotem i wyborem napisów: zbiorczy odbiór na UM760.


### DW-199: Gałąź worktree budowy 12.8 `ticket/12.8-wyniki-wyszukiwania-netflixa-nie-daja-screen-search` ma 51 znaków slugu, ponad limit 50 z AGENTS.md.
origin: plan 12.8, frontmatter `deferred` (2026-11-10 (auto)); retro rundy 1 F4.4, A4
location: gałąź worktree rusty-mesa (scalona)
source_spec: `epic-netflix-stabilization/tickets/bug-wyniki-wyszukiwania-netflixa-nie-daja-screen-search-plan.md`
severity: low
reason: Nazwę nadał Build lead przy starcie sesji, a cięcie na granicy słowa dałoby `…-nie-daja-screen`. Gałąź jest scalona (`4022d19`), więc nazwa nie wraca.
owner: Build lead (`fp-orchestrator`, reguła nazwy gałęzi)
status: done 2026-11-11
resolution: 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: przyjęte bez zmiany: gałąź scalona, reguła z AGENTS.md („Sessions”) się nie zmienia; zapis tylko dla śladu odroczenia 12.8. Zamknięte przez PO.

### DW-200: Nie było wiadomo, kiedy padły słowa użytkownika z wiersza S9 odbioru epiki 7 („wszedł na stronę z wynikami”), więc strona mogła nie zgłosić `search` przy wynikach na ekranie.
origin: plan 12.8, frontmatter `deferred` (2026-11-10 (auto)); retro rundy 1 F4.4, A4
location: tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md, S9
source_spec: `epic-netflix-stabilization/tickets/bug-wyniki-wyszukiwania-netflixa-nie-daja-screen-search-plan.md`
severity: medium (unverified)
reason: 12.8 zamknęło R5 bez zmiany kodu (okno logu S9, DW-158); rozstrzygnąć miało powtórzenie S9 z oknem od wejścia w pole do wyników.
owner: odbiór epic-netflix-stabilization (S9)
status: done 2026-11-11
resolution: 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: S9 odbioru (UM760, 2026-11-11) dał `pageScreen search` po `pageTextFocus` i OK w polu, z wynikami na ekranie. Zamknięte przez PO.

### DW-201: Nieudane zamknięcie panelu dźwięku i napisów (12.14) ma tylko dowód z Vitest, a model ma dwa szwy: ↓ zaraz po jedynej powtórce zdarzeń opuszczenia ringuje znikający panel, a panel, który naprawdę zostaje (np. pod fizycznym kursorem), jest ignorowany bez terminu.
origin: plan 12.14, frontmatter `deferred` (medium (unverified)); retro epic-netflix-stabilization, runda 2 (2026-11-11, `6c4e844`), R2-F4, R2-F5, R2-P1
location: web/page/drivers/netflix/driver.ts, `syncPanel`, `runDismissClock`, `:490`, `:502-505`, `:733`
source_spec: `epic-netflix-stabilization/tickets/bug-panel-dzwieku-i-napisow-ktorego-netflix-nie-zamkna-wraca-z-r-plan.md`
severity: medium (unverified)
reason: J5.6–J5.12 odbioru (UM760, 2026-11-11) pokazały na żywo tylko wariant, w którym Netflix albo driver zamknął panel; wariant, w którym Netflix go nie zamyka, nie wystąpił. R2-F4 (bez okresu łaski po powtórce, Netflix potrzebuje ok. 1,2 s, `CLOSE_MS`) jest przypięty testem „↓ right after the repeat takes the panel back”; R2-F5 niesprawdzone na żywo (strzałki i OK sterują wideo pod panelem do ↓).
Update 2026-11-11 (auto), UX: model 12.14 jest regułą MVP, zapisaną w EXPERIENCE W7 („Nieudane zamknięcie”). Panel zamykany przez MediaStation od razu liczy się jako zamknięty. Po ok. 2 s, na widocznej stronie, idzie jedna powtórka. Panel, który zostaje, nie ma ringu i nie przejmuje klawiszy, a ↓ bierze go z powrotem. R2-F4 przyjęte: ↓ zaraz po powtórce może na moment postawić ring na znikającym panelu, ale ring znika z nim, a następne ↓ otwiera panel od nowa. R2-F5 przyjęte: jedyna znana przyczyna, dla której panel zostaje, to fizyczny kursor nad nim (wariantu nie widziano na żywo), a pilot w Netflixie nie ma wskaźnika. Klawisze i Back działają jak poza panelem, więc reguła nie więzi użytkownika w odtwarzaczu. Kod się nie zmienia. Osobnego żywego dowodu nie ma: wariant nie wystąpił w odbiorze, a żywe kontrole nie mają sondy, która go wywołuje. Stany zamknięcia w wersji docelowej (Back z panelu wraca na pasek, więc nieudane zamknięcie nie opuszcza odcinka) należą do DW-198.
owner: ux (razem z DW-198: docelowy ruch focusu po kontrolkach odtwarzacza przepisze W5 i W8 i ich stany zamknięcia; potem driver Netflixa)
status: done 2026-11-11
resolution: 2026-11-11 (auto), UX: reguła W7 „Nieudane zamknięcie”, kod 12.14 zgodny i bez zmian; wersja docelowa w DW-198.
Update 2026-11-28 (auto), Dev 13.7 [ticket 13.7], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): reguła nieudanego zamknięcia obejmuje panele odcinków i prędkości (`failedClose` pilnuje rodzaju panelu; OK na przycisku innego panelu otwiera tamten); sprawdza ją Vitest (`watch-panels.test.ts`, przypadek DW-201). Panel, który Netflix zamknął bez Back (W7), oddaje ring przyciskowi swojego rodzaju. Na żywo nieudane zamknięcie nie wystąpiło. Znana granica: kontroler trzyma jeden slot `panelClosing`, więc przy dwóch panelach naraz w DOM (jeden nieudanie zamknięty, drugi otwarty i zamknięty) starszy traci powtórkę i wykluczenie (skutek: jedno Back więcej; przegląd 13.7, `low`).


### DW-202: `Test-LockOwnerAlive` przy braku obu źródeł czasu startu procesu zwraca „wolny”; przed sweepem 12.10 zwracało „zajęty”.
origin: retro epic-netflix-stabilization, runda 1 (2026-11-10, `09d06fc`), F2.7
location: tools/MediaStation.Checks.psm1:263-269 (`Test-LockOwnerAlive`)
source_spec: `epic-netflix-stabilization/epic-netflix-stabilization-retrospective.md`
severity: low
reason: Zmiana zachowania w sweepie opisanym jako refactor (`affe304`), odwrotna do problemu z DW-138. Skutek niski, dopóki `MediaStation-PauseMeasure` nie jest zainstalowany (AGENTS.md).
owner: epic-osk (sweep, wpis 8.11); razem z DW-184
status: done 2026-11-14
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: na zamkniętej liście w `description` i `references` wpisu 8.11 (Refactor sweep) w `epic-osk/tickets/tickets.toml` i jego pliku.
Update 2026-11-14 (auto), budowa 8.11 [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): `Test-LockOwnerAlive` bez obu źródeł czasu startu zwraca `$true` (zajęty), jak w AGENTS.md; parametr `-StartSource` dla samotestu, komentarze w module i w `check-checks-module.ps1` poprawione; case `owner-alive-no-start-source` pokrywa oba wiersze macierzy (brak źródeł → zajęty, źródło z godziną przed zapisem blokady → zajęty, źródło po zapisie → wolny).
resolution: budowa 8.11 [ticket 8.11, 2026-11-14 (auto)]: `Test-LockOwnerAlive` zwraca `$true` bez źródła czasu startu, parametr `-StartSource`, case `owner-alive-no-start-source` w `tools/check-checks-module.ps1` (kod 0 w 5.1 i pwsh 7).

### DW-203: Zawieszone `Page.navigate` przy adopcji dokumentu spoza aplikacji jest raportowane jako `helloTimeout`, bez `pageNavigated` ani `pageNavigateFailed`.
origin: retro epic-netflix-stabilization, runda 1 (2026-11-10, `09d06fc`), F2.8
location: src/MediaStation.App/Hosts/Browser/BrowserHost.Document.cs:84-100, :142-145
source_spec: `epic-netflix-stabilization/epic-netflix-stabilization-retrospective.md`
severity: low
reason: Raport soczewki bez ponownego odczytu źródła (retro, Assumptions). Diagnoza awarii adopcji nie odróżni zawieszonej nawigacji od strony bez `hello`.
owner: epic-deploy-resilience (adopcja po awarii pod `--supervise`, AD-10)
status: closed
Update 2026-11-25 (auto), Dev 11.6, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zbudowane w tickecie 11.6 [ticket 11.6]: `Page.navigate` (obcy dokument) i `Page.reload` (DW-56, adopcja `null`) bez odpowiedzi do końca terminu `cdpReconnectTimeout` dają w nim `pageNavigateFailed {reason: navigateTimeout}` albo `pageReloadFailed {reason: reloadTimeout}` na `warn`, potem `cdpLost {reason: navigateFailed | reloadFailed}` i jeden `CdpLost` (`SendAndAwaitHelloAsync`, `BrowserHost.Document.cs`); Stop, wyjście procesu, zerwanie kanału i Renew w trakcie nie dają ani wpisu porażki, ani `cdpLost`. Testy na fake'ach CDP w `BrowserHostTests.ForeignDocument.cs` i `BrowserHostTests.DocumentReload.cs`; dowód na żywo: krok 9e `tools/check-browserhost-adopt.ps1` (etap E2E).

### DW-204: Strona błędu sieci Chromium (`chrome-error://chromewebdata/`) liczy się przy adopcji jako dokument obcy, a prawdziwy adres (`unreachableUrl`, np. `/watch/<id>`) ginie.
origin: retro epic-netflix-stabilization, runda 1 (2026-11-10, `09d06fc`), F2.9
location: src/MediaStation.App/Hosts/Browser/BrowserHost.Document.cs:34
source_spec: `epic-netflix-stabilization/epic-netflix-stabilization-retrospective.md`
severity: low
reason: Raport soczewki. Po awarii sieci w czasie przerwy MediaStation adopcja nawiguje na `startUrl` zamiast odtworzyć adres, na którym stał kiosk.
owner: epic-deploy-resilience (adopcja po awarii pod `--supervise`, AD-10)
status: closed
Update 2026-11-25 (auto), Dev 11.6, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zbudowane w tickecie 11.6 [ticket 11.6]: `Page.getFrameTree` czyta też `frame.unreachableUrl`, a `DriverManifest.ClassifyFrame` (Core) daje dla dokumentu `chrome-error` z `unreachableUrl` będącym dokumentem aplikacji cel nawigacji `unreachableUrl` w całości, inaczej `startUrl`; `adoptionProbed {foreign}` i `cdpDocumentForeign` dostają `target` i `unreachableOrigin` (sama postać originu, bez ścieżki i query). Testy w `MatchPatternTests.cs` i `BrowserHostTests.ForeignDocument.cs`; dowód na żywo: kroki 9b i 9c `tools/check-browserhost-adopt.ps1` (etap E2E).

### DW-205: Kontrola originu dokumentu działa tylko do pierwszego przyjętego `hello`, a `Foreign` z manifestem `null` wpada w `default:` i daje gotową sesję.
origin: retro epic-netflix-stabilization, runda 1 (2026-11-10, `09d06fc`), F2.10, F2.11
location: src/MediaStation.App/Hosts/Browser/BrowserHost.Session.cs:256, BrowserHost.Reconnect.cs:283, :133
source_spec: `epic-netflix-stabilization/epic-netflix-stabilization-retrospective.md`
severity: low
reason: Raporty soczewek; F2.11 dziś nieosiągalne (manifest jest zawsze walidowany w `DriverManifest.Parse`). Strona, która po `hello` przejdzie na inny origin, nie jest wykrywana.
owner: epic-deploy-resilience (adopcja i reconnect, AD-10)
status: closed
Update 2026-11-25 (auto), Dev 11.6, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zbudowane w tickecie 11.6 [ticket 11.6]: sesja zna manifest od `MarkReady` (start i adopcja), każdy reconnect i Renew sprawdza dokument przed porównaniem `loaderId`, także po pierwszym `hello` i w sesji uruchomionej przez host; `trigger` nawigacji to `adoption` tylko do pierwszego `hello` po obcej adopcji. Decyzja po reconnekcie to czysta funkcja `DecideReconnectStep` (`Navigate` | `Reload` | `Ask` | `Ready`), więc `Foreign` bez celu daje `Reload`, nigdy gotowość od razu (F2.11). AD-10 zaktualizowane (decyzja (auto); Winston może cofnąć przy przeglądzie epiki). Testy w `BrowserHostTests.ForeignDocument.cs`; dowód na żywo: krok 9d `tools/check-browserhost-adopt.ps1` (etap E2E).

### DW-206: Dokładne dopasowanie hosta w `MatchPattern` przy manifeście `https://www.netflix.com/*` uznaje `netflix.com` i host z kropką na końcu za obce.
origin: retro epic-netflix-stabilization, runda 1 (2026-11-10, `09d06fc`), F2.20
location: src/MediaStation.App/Hosts/Browser/MatchPattern.cs
source_spec: `epic-netflix-stabilization/epic-netflix-stabilization-retrospective.md`
severity: low
reason: Raport soczewki. Przekierowanie Netflixa na host bez `www` dałoby przy adopcji `foreign` i jedną nawigację na `startUrl`, czyli powrót na stronę startową zamiast odcinka.
owner: epic-deploy-resilience (adopcja, AD-10)
status: closed
Update 2026-11-25 (auto), Dev 11.6, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zbudowane w tickecie 11.6 [ticket 11.6]: `MatchPattern.Matches` pomija jedną kropkę na końcu hosta adresu (`www.netflix.com.` pasuje, dwie kropki i sama kropka nie), host zostaje porównywany dokładnie, a manifest Netflixa (`web/page/drivers/netflix/manifest.json`) ma `https://netflix.com/*` obok `https://www.netflix.com/*` (wzorzec `https://*.netflix.com/*` odrzucony: robiłby dokumentem aplikacji `help.netflix.com`). Testy w `MatchPatternTests.cs` na dostarczonym manifeście; bez dowodu na prawdziwym Netfliksie (poza krokami 1-7 kontroli).

### DW-207: Zamknięty enum `PageActionTarget` kontra hotfix bundla strony (AD-13): nowy cel z poprawionego drivera daje `pageMessageRejected` na `warn`.
origin: retro epic-netflix-stabilization, runda 1 (2026-11-10, `09d06fc`), F2.12
location: src/MediaStation.Core/Contracts/PageMessages.cs:242-256, :456-495
source_spec: `epic-netflix-stabilization/epic-netflix-stabilization-retrospective.md`
severity: low
reason: 12.1 dodało `actionResult`, a 12.9 cel `panel`; każdy nowy cel wymaga wydania Core, więc hotfix drivera bez reinstalacji (Done when 3 epic-deploy-resilience) nie może dodać celu.
Update 2026-11-11 (auto), Architecture: zasada listy celów w AD-13 („Hotfix drivera”) i AD-6: zamknięta lista zostaje w Core, a hotfix nie zmienia kontraktów (AD-16); nowy rodzaj celu idzie w hotfixie jako `other`, a własną wartość `PageActionTarget` dostaje z wydaniem. Odrzucone: host, który przyjmuje nieznaną wartość. Kod nie potrzebuje zmiany; wpis może zamknąć jego właściciel.
Update 2026-11-26 (auto), budowa 11.9, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zbudowane [ticket 11.9]. Strażnik `Page_bundle_action_targets_match_the_core_list` (`BrowserHostTests.ActionResult.cs`) porównuje listę `ACTION_TARGETS` z `web/page/runtime/action-targets.ts` (typecheck pilnuje zgodności z typem generowanym) z enumem `PageActionTarget` w Core, w kolejności enumu. Cel spoza listy: `ReadActionResult` daje `reason: unknownTarget` tylko dla obiektu z jednym polem `target` typu string (zły kształt zostaje `payload`), a `RejectPageMessage` dopisuje do tego jednego wpisu `warn` pole `hint` ze wskazaniem `docs/driver-hotfix.md`, bez wartości celu. Runtime strony pisze jedną linię `console.warn`, gdy driver zwraca cel spoza listy; odpowiedź idzie bez zmian. Kontrakty, schematy i typy generowane bez zmian (AD-13, AD-16). Procedura hotfixu: `docs/driver-hotfix.md`; dowód na żywo: `tools/check-hotfix-driver.ps1` (etap E2E biegu).
owner: epic-deploy-resilience (hotfix drivera, AD-13; zasada listy celów przez DW-176)
status: done 2026-11-26

### DW-208: OK z wynikiem `none` na `/browse` liczą się do budżetu `MaxOksPerScreen = 6` smoke.
origin: retro epic-netflix-stabilization, runda 1 (2026-11-10, `09d06fc`), F2.14
location: src/MediaStation.Core/Smoke/SmokeFlow.cs:110, :480
source_spec: `epic-netflix-stabilization/epic-netflix-stabilization-retrospective.md`
severity: low
reason: Raport soczewki (12.1). Wolna strona startowa może zużyć budżet na OK bez celu i skończyć smoke `navigationStuck`.
owner: epic-deploy-resilience (`Smoke/`, razem z DW-162)
Update 2026-11-25 (auto), ticket 11.8: OK na `browse` z odpowiedzią `none` (Event `PageActionAnswered`) oddaje budżet `MaxOksPerScreen`; OK bez odpowiedzi i z odpowiedzią `ring` liczą się jak dotąd, a `none` na innym ekranie niż `browse` nie oddaje budżetu. Dowód: `SmokeFlowTests.Resilience`.
status: closed

### DW-209: `pageActionResult` nie jest wiązany z `cmdId` dostarczonej akcji, więc smoke może przypisać wynik poprzedniego OK do następnego.
origin: retro epic-netflix-stabilization, runda 1 (2026-11-10, `09d06fc`), F2.15
location: src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs (`OnActionResult`)
source_spec: `epic-netflix-stabilization/epic-netflix-stabilization-retrospective.md`
severity: low
reason: Raport soczewki (12.1).
owner: epic-deploy-resilience (`Smoke/`, AD-7)
Update 2026-11-25 (auto), ticket 11.8: host wysyła Event `PageActionAnswered(appId, cmdId, target)` po wpisie `pageActionResult`, a `SmokeFlow` wiąże odpowiedź z `cmdId` OK i z jego wizytą ekranu; odpowiedź na OK wcześniejszej wizyty, nieznany `cmdId` i druga odpowiedź na to samo OK nic nie zmieniają. `tools/check-smoke.ps1` wiąże cele OK z `cmdId` (`Get-LastScreenTargets`, przypadki w `check-run-entries.ps1`).
status: closed

### DW-210: Szukanie celów OK w `check-smoke.ps1` spada na ostatni `pageScreen`, gdy `-LastScreen` nie ma w logu (tylko linia diagnostyczna).
origin: retro epic-netflix-stabilization, runda 1 (2026-11-10, `09d06fc`), F2.16
location: tools/check-smoke.ps1:286-288
source_spec: `epic-netflix-stabilization/epic-netflix-stabilization-retrospective.md`
severity: low
reason: Szew 12.1 × 12.10; potwierdzone w retro. Diagnoza porażki może wskazać zły ekran.
owner: epic-osk (sweep, wpis 8.11)
status: done 2026-11-14
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: na zamkniętej liście w `description` i `references` wpisu 8.11 (Refactor sweep) w `epic-osk/tickets/tickets.toml` i jego pliku.
Update 2026-11-14 (auto), budowa 8.11 [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): `Get-LastScreenTargets` w `check-smoke.ps1` zwraca `$null`, gdy `-LastScreen` nie ma w logu, w obu trybach; wołający daje własny komunikat „that screen is not in the log, OK targets unknown”. Case `targets-last-screen-unknown-keeps-last` w `check-run-entries.ps1` przemianowany na `targets-last-screen-unknown-is-null` z oczekiwaniem `null`.
resolution: budowa 8.11 [ticket 8.11, 2026-11-14 (auto)]: `-LastScreen` bez fallbacku w `tools/check-smoke.ps1`, case `targets-last-screen-unknown-is-null` w `tools/check-run-entries.ps1` (kod 0 w 5.1 i pwsh 7).

### DW-211: Powtórny seek kontroli pauzy, który ląduje na tej samej klatce kluczowej, czeka pełne 10 s.
origin: retro epic-netflix-stabilization, runda 1 (2026-11-10, `09d06fc`), F2.17
location: tools/check-netflix-pause.ps1:365-366 (`Restore-Position`)
source_spec: `epic-netflix-stabilization/epic-netflix-stabilization-retrospective.md`
severity: low
reason: Raport soczewki (12.2); tylko czas przebiegu, bez wpływu na werdykt.
owner: epic-netflix-player
status: done 2026-11-28
resolution: 2026-11-28 (auto), Dev 13.11 [ticket 13.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): czysta `Test-RestoreLanded` (`moved`, `sameFrame` albo pusty ciąg). `sameFrame` tylko dla seeka nr 2 i dalszych, gdy czas stoi w 0,05 s od lądowania poprzedniego seeka przez `$RestoreSameFrameMs` = 3000 ms. Pierwszy seek nigdy nie dostaje `sameFrame`, więc ochrona DW-165 zostaje, a werdykt czyta `at` po pauzie i `$RestoreSettleMs`. Każdy wpis `tries` ma `how` (`moved`, `sameFrame`, `timeout`) i `waitMs`, a linia `restore (...)` je wypisuje. Przypadki `-SelfTest`: `restore landing (DW-211)` (9) i `restore run (DW-211)` (3); sabotaż `Test-RestoreLanded` bez `sameFrame` daje FAIL w obu prefiksach. Przebieg dev (`netflix-pause-evidence-20261128-022416`): oba powroty pozycji jednym seekiem, `how = moved`, `waitMs` 17 i 9. Powtórny seek na tę samą klatkę nie wystąpił na żywo, więc `sameFrame` ma dowód tylko w `-SelfTest`.
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: na zamkniętej liście w `description` i `references` wpisu 8.11 (Refactor sweep) w `epic-osk/tickets/tickets.toml` i jego pliku.
Update 2026-11-14 (auto), budowa 8.11 [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): odrzucone w sweepie: wymaga żywego przebiegu, wpływa tylko na czas, a naprawa osłabia ochronę DW-165. Zostaje `open`, nowy właściciel: następna epika Netflix.
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-netflix-player` (był: następna epika Netflix (wymaga żywego przebiegu; uwaga na DW-165)); obserwacje kontroli D-pada i pauzy oraz żywe pomiary na koncie Netflixa przy pracy nad `web/page` i odtwarzaczem.
Update 2026-11-27 (auto), Sofia, inception epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): bilet 13.11 (kontrola pauzy).

### DW-212: `web/page/drivers/netflix/driver.ts` urósł z 756 do ok. 1120 linii, w tym ok. 230 linii podsystemu panelu z 12.9 w jednym module.
origin: retro epic-netflix-stabilization, runda 1 (2026-11-10, `09d06fc`), F3.1
location: web/page/drivers/netflix/driver.ts:479-712
source_spec: `epic-netflix-stabilization/epic-netflix-stabilization-retrospective.md`
severity: low
reason: Kandydat na wydzielenie panelu do osobnego modułu w sweepie następnej epiki, która zmienia driver; epic-osk dodaje `textFocus` i `osk`.
owner: epic-osk (sweep, wpis 8.11)
status: done 2026-11-14
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: na zamkniętej liście w `description` i `references` wpisu 8.11 (Refactor sweep) w `epic-osk/tickets/tickets.toml` i jego pliku. Wydzielenie panelu stosuje reguły drivera z AD-6 (`de7a47c`) bez zmiany zachowania, z kontrolami D-pada i pauzy jako bramkami.
Update 2026-11-14 (auto), budowa 8.11 [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): panel wydzielony z `web/page/drivers/netflix/driver.ts` (1179 → 821 linii) do `watch-dom.ts` (liść: `WATCH_VIEW`, `PROMPTS`, `PANEL`, `CHROME`, `BUTTON`, `shownOnWatch`, `overlayButtons`, `overlayMain`, `withoutScroll`, typ `ActionTarget`) i `watch-panel-controller.ts` (`openPanel`, `panelAction`, `syncPanel`, `resetPanel`, `closePanel`, `giveUpOpening`, `dropPanelRing`, `PANEL_WAIT_MS`, `PANEL_DISMISS_MS`) bez importu `driver.ts` z panelu; reguły AD-6 bez zmiany (kolejność `panelAction` przed `syncPrompt` w `onAction`, `syncPanel` przed `syncPrompt` w `onTick`; `onPause` przy bezpośrednim zapytaniu). `npm run contracts`, `typecheck`, `npm test` (52 pliki, 1982 testy): kod 0, bundle `build-page.mjs` bierze nowe pliki.
resolution: budowa 8.11 [ticket 8.11, 2026-11-14 (auto)]: `web/page/drivers/netflix/watch-dom.ts` i `watch-panel-controller.ts`, `driver.ts` 821 linii; `npm run typecheck` i `npm test` kod 0 (1982 testy, asercje bez zmian).

### DW-213: Duplikacja w `tools/`: trzy ręczne klienty CDP w `*.mjs` (`probe-slow-netflix.mjs` bez strażnika `Runtime.enable` w czasie wysyłki i bez `foreground.lock`), kopia reguły blokady w `netflix-watch-panel-probe.mjs:320`, trzy implementacje przywracania pozycji, `Stop-CouldNotRun` w sześciu wersjach i selektory panelu jako literały w czterech miejscach.
origin: retro epic-netflix-stabilization, runda 1 (2026-11-10, `09d06fc`), F3.2
location: tools/*.mjs; tools/check-netflix-pause.ps1:341; tools/check-netflix-playback.ps1:514; tools/check-netflix-dpad/steps-14-watch-keys.ps1:125; tools/MediaStation.Checks.psm1:282; tools/check-home-s10.ps1:129
source_spec: `epic-netflix-stabilization/epic-netflix-stabilization-retrospective.md`
severity: low
reason: Brak strażnika `Runtime.enable` w sondzie to ryzyko złamania AD-1 przy jej następnej zmianie; reszta to koszt utrzymania. Łączy się z DW-167, DW-180, DW-186.
owner: initiative-headless-tests
status: open
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: na zamkniętej liście w `description` i `references` wpisu 8.11 (Refactor sweep) w `epic-osk/tickets/tickets.toml` i jego pliku.
Update 2026-11-14 (auto), budowa 8.11 [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): w sondzie `tools/netflix-watch-panel-probe.mjs` lokalna `const PANEL` zamiast literałów (l. 459–466), strażnik z DW-186 w `probe-slow-netflix.mjs`. Odrzucone: wspólny klient CDP, jedna implementacja powrotu pozycji, jedno `Stop-CouldNotRun` (reguły `stop-functions` sprawdzają definicję w każdym skrypcie), reguła blokady w `.mjs` (ścisłsza niż AGENTS.md; konsolidacja zmieniłaby zachowanie) i selektory poza sondą (`driver.ts`, `page-expressions.ps1` uruchamia merge checks D-pada). Zostaje `open` z węższym zakresem.
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-netflix-player` (był: następna epika Netflix (konsolidacja narzędzi wymaga żywego przebiegu na koncie)); obserwacje kontroli D-pada i pauzy oraz żywe pomiary na koncie Netflixa przy pracy nad `web/page` i odtwarzaczem.
Update 2026-11-27 (auto), Sofia, inception epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): bilet 13.12 (wspólny klient CDP sond).
Update 2026-11-29 (auto), Dev 13.12 [ticket 13.12], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zrobione offline w zakresie biletu. Cztery sondy (panel, pasek, zrzuty ekranów, wolna sieć) używają jednego `Cdp` z `netflix-probe-common.mjs` ze strażnikiem AD-1 (`Runtime.enable`, `Input.*`) także dla sesji potomnych (`sessionId`), ze zdarzeniami (`on`), limitem czasu i `closed`; reguła `foreground.lock` to jedno `lockHolder`/`lockHeld` (ścisła: plik nieczytelny albo bez `pid` = trzymana; sonda zrzutów dalej czeka, pozostałe odmawiają). Przypadki w `tools/netflix-probe-common.test.mjs` i `tools/probe-slow-netflix.test.mjs`. Poza zakresem biletu i dalej otwarte: jedno `Stop-CouldNotRun` i jedna implementacja powrotu pozycji (reguła `stop-functions` w `tools/check-checks-module.ps1` sprawdza definicję w każdym skrypcie), selektory panelu jako literały w czterech miejscach oraz klient `tools/osk-overlay-probe/run.mjs` (własne `lockHolder` i klient). Wpis zostaje otwarty: pierwszy żywy przebieg: nie dotyczy, live checks off by user decision 2026-11-29; nowy właściciel: zbiorczy odbiór na UM760 (sondy panelu i paska na wspólnym kliencie kończą się kodem 0).
Update 2026-11-29 (auto), Dev 13.15 [ticket 13.15], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): część żywa tego wpisu to DW-186 (klient CDP w `probe-slow-netflix.mjs`): zbiorczy odbiór na UM760, bo live checks off by user decision 2026-11-29. Reszta (jedno `Stop-CouldNotRun`, jeden powrót pozycji, selektory paneli w jednym miejscu, wspólny klient `osk-overlay-probe`) to kod poza tą epiką i bez żywego dowodu. Nowy właściciel: backlog (zmieni go zamknięcie epiki przez Sofię).
Update 2026-11-29 (auto), Sofia, zamknięcie epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-netflix-player); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-214: Reguła kontroli pauzy „zachowaj pierwszą próbkę, która gra” siedzi tylko w przebiegu żywym, a żaden przypadek `-SelfTest` jej nie uruchamia; próbka po pauzie w drodze powrotu innego odcinka nie jest sprawdzana pod `onWatch`/`view`.
origin: retro epic-netflix-stabilization, runda 2 (2026-11-11, `6c4e844`), R2-F1, R2-F11
location: tools/check-netflix-pause.ps1:2316-2321 (`$playingNow`, `$firstPlaying`), :491-493
source_spec: `epic-netflix-stabilization/epic-netflix-stabilization-retrospective.md`
severity: medium
reason: Dziś kod jest poprawny (S2 odbioru: `kept` z `first 0`). Usunięcie strażnika `$null -eq $firstPlaying.probe` albo zapis przed `$fits` dałby `kept` dla odcinka, który poszedł dalej na koncie, bez problemu w werdykcie. Poprawka: pomocnik `Update-FirstPlaying` z przypadkiem samotestu. Łączy się z lekcją A2/B2 (samotest pauzy w merge checks, Orchestrator).
owner: epic-netflix-player
status: done 2026-11-28
resolution: 2026-11-28 (auto), Dev 13.11 [ticket 13.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): druga połowa. Czysta `Get-PausedPosition -Probe` daje `t` tylko przy `onWatch` i `view`. `Invoke-OtherTitleWayBack` czeka do 3 s na próbkę na odtwarzaczu, rekord ma `onPlayer`, a problem `unknown` mówi `after the pause not on the player`, gdy próbka była poza odtwarzaczem. Pierwsza połowa jest z 8.11 (`Test-PlayingProbe`, `Update-FirstPlaying`). Przypadki `-SelfTest`: `paused position (DW-214)` (5) i `other title run (DW-214)` (3); sabotaż `Get-PausedPosition` bez sprawdzenia daje FAIL w obu prefiksach. Na żywo krok 9c2 grał ten sam tytuł (po `id`), więc droga innego odcinka nie biegła; dowodem tej drogi są przypadki `-SelfTest`.
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: na zamkniętej liście w `description` i `references` wpisu 8.11 (Refactor sweep) w `epic-osk/tickets/tickets.toml` i jego pliku.
Update 2026-11-14 (auto), budowa 8.11 [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): pierwsza połowa: `Test-PlayingProbe` i `Update-FirstPlaying -Kept -Probe` w `tools/check-netflix-pause.ps1` nad `Get-OtherTitleStart`, żywy blok `$playingNow` woła obie funkcje; case samotestu pokrywa wiersze macierzy (późniejsza grająca próbka, `t = 0`, niegrająca: paused, `onWatch` false, `view` false, `readyState` < 3, `d` null, brak próbki). `-SelfTest` kod 0 w 5.1 i pwsh 7. Odrzucone: druga połowa (`onWatch`/`view` w `Invoke-OtherTitleWayBack`), bo grozi nowym czerwonym na koncie. Zostaje `open` z węższym zakresem.
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-netflix-player` (był: następna epika Netflix (druga połowa: `onWatch`/`view` w drodze powrotnej; wymaga żywego przebiegu)); obserwacje kontroli D-pada i pauzy oraz żywe pomiary na koncie Netflixa przy pracy nad `web/page` i odtwarzaczem.
Update 2026-11-27 (auto), Sofia, inception epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): bilet 13.11 (druga połowa: `onWatch` i `view` w drodze powrotnej).

### DW-215: Sesja audio, która rzuca `DEVICE_INVALIDATED` także na świeżym enumeratorze, przebudowuje backend co sweep (ok. 1 s) z jednym wpisem `info`.
origin: retro epic-netflix-stabilization, runda 2 (2026-11-11, `6c4e844`), R2-F2
location: src/MediaStation.App/Platform/Audio/AudioRouterEngine.cs:269
source_spec: `epic-netflix-stabilization/epic-netflix-stabilization-retrospective.md`
severity: low
reason: Świadome, przypięte testem `Ongoing_loss_…_drops_the_backend_once_per_sweep`. Kandydat na limit albo `warn` po K sweepach.
owner: initiative-shell-moonlight-settings
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-moonlight-native, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-shell-moonlight-settings` (był: epic-moonlight-native (AudioRouter dla sesji Moonlight i aplikacji natywnych, CAP-5; razem z DW-193–DW-195)); hosty Moonlight i aplikacji natywnych (`Hosts/Moonlight`, `Hosts/Native`, AudioRouter ich sesji): przy pracy nad hostami w inicjatywie hostów Moonlight i ustawień.

### DW-216: Okno czekania na `hello` po adopcji: `noSession` jest w zbiorze „strona nieosiągnięta”, zamiana prawdziwego wyniku (`noChannel`, `noRuntime`, `sendFailed`) na `adoptionPending` gubi diagnostykę, a poziom logu wybiera porównanie napisu `reason`, więc zamknięcie zwolnione przez `OnLiveFailure("cdpLost")` w oknie loguje `warn`.
origin: retro epic-netflix-stabilization, runda 2 (2026-11-11, `6c4e844`), R2-F7, R2-F9
location: src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs:25, :221, :255, :299, :359; src/MediaStation.App/Orchestrator/OrchestratorLoop.cs:196, :227
source_spec: `epic-netflix-stabilization/epic-netflix-stabilization-retrospective.md`
severity: low
reason: Raporty soczewek bez ponownego odczytu źródła. S29c–S29d odbioru nie dały żadnego wpisu z `adoptionPending`, więc żywego objawu nie ma.
Update 2026-11-11 (auto), Architecture: reguła flagi jest w AD-14, „Okno adopcji” (DW-188); kierunek tego wpisu w „Lukach” (Diagnostyka): każdy wpis `*Dropped` hosta niesie prawdziwy wynik dostarczenia w polu `result`, a `reason` to `adoptionPending` pod flagą i ten sam wynik bez niej (jeden kształt dla kontroli); `noSession` zostaje w zbiorze „brak strony”, bo sesja znika tylko z procesem, a śmierć procesu dostanie własny `warn` z budowy DW-175 w tej samej epice; porównanie `reason` ze stałą `PageDropReasons` z Core jest kontraktem hosta i pętli; `closeResolved {dropped, reason: cdpLost}` w oknie zostaje `warn`, bo strona nie przyszła.
owner: epic-deploy-resilience (adopcja po awarii jest tam drogą każdego restartu pod `--supervise`; razem z DW-190, DW-191, DW-192; reguła po decyzji AD-14 z DW-188)
Update 2026-11-25 (auto), Dev 11.5, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte w tickecie 11.5. Każdy z pięciu wpisów `pageActionDropped`, `pageBackDropped`, `pagePauseDropped`, `pagePrepareCloseDropped` i `pageOskDropped` ma pole `result` (prawdziwy wynik dostarczenia), a `reason` to `adoptionPending` pod flagą i wynikiem „brak strony”, inaczej ten sam wynik; poziom `info` tylko przy `adoptionPending` (i jak dotąd przy `appFailed` w `prepareClose`). Jedna funkcja hosta (`LogDropped`) liczy oba. Reguła jest też w module kontroli (`Get-DropEntryProblems`).
status: closed

### DW-217: Drobne porządki remediacji: komentarze o `adoptionPending` wymieniają tylko `SendPageAction` i `SendPagePrepareClose`, `watch-panel.test.ts` przepisuje stałe czasu zamiast je importować, przypadek samotestu `title id` zgłasza problem bez `node` w PATH, odstępy w `check-netflix-pause.ps1:1448`, `:2300`, a `AudioManagerCache.cs:72` trzyma `item(index)` poza strażnikiem urządzenia.
origin: retro epic-netflix-stabilization, runda 2 (2026-11-11, `6c4e844`), R2-F12, R2-F13
location: src/MediaStation.Core/Orchestrator/Orchestrator.cs:365; src/MediaStation.App/Hosts/Browser/BrowserHost.cs:158-159; OrchestratorAdoptionPendingTests.cs:9-12; web/page/drivers/netflix/watch-panel.test.ts:22-23; tools/check-netflix-pause.ps1:982-984; src/MediaStation.App/Platform/Audio/AudioManagerCache.cs:72
source_spec: `epic-netflix-stabilization/epic-netflix-stabilization-retrospective.md`
severity: low
reason: Przypadek `title id` bez `node` może dać kod różny od 0 samotestu na świeżym klonie (na UM760 `node` jest w PATH, P0.3 odbioru); ma być „nie dotyczy” (lekcja B2).
Update 2026-11-11 (auto), Architecture: do tych komentarzy dochodzą `BrowserHost.Transport.cs:290-291` i `OrchestratorLoop.cs:210-211`, które dalej liczą `processExited` i `appStateChanged` do `failed` jako własny wpis awarii na równi z `warn`; AD-14 („Ślad” `closeResolved`) ma od dziś poprawione brzmienie, a poziom tych wpisów zmienia dopiero budowa DW-175 (epic-deploy-resilience). Komentarze o `adoptionPending` mają wymieniać cztery komendy `SendPage*` (AD-14, „Okno adopcji”).
owner: epic-osk (sweep, wpis 8.11)
status: done 2026-11-14
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: na zamkniętej liście w `description` i `references` wpisu 8.11 (Refactor sweep) w `epic-osk/tickets/tickets.toml` i jego pliku. Opis wpisu obejmuje też dwa komentarze z `de7a47c` (`BrowserHost.Transport.cs:290-291`, `OrchestratorLoop.cs:210-211`) bez zmiany poziomu wpisów (DW-175), a komentarze o `adoptionPending` mają wymieniać wszystkie komendy `SendPage*`, z `SendPageOsk` z wpisu 8.4.
Update 2026-11-14 (auto), budowa 8.11 [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): komentarze `adoptionPending` wymieniają wszystkie pięć komend `SendPage*` (`SendPageAction`, `SendPageBack`, `SendPagePause`, `SendPagePrepareClose`, `SendPageOsk`) w `Orchestrator.cs`, `BrowserHost.cs` i `OrchestratorAdoptionPendingTests.cs`; nawiasy o `processExited` i `appStateChanged` w `BrowserHost.Transport.cs` i `OrchestratorLoop.cs` przepisane według AD-14 (własny wpis awarii to `cdpLost` albo `pageMessageRejected` na `warn`, `processExited` to `info` hosta; poziomy bez zmiany); `watch-panel.test.ts` importuje `PANEL_WAIT_MS` i `PANEL_DISMISS_MS` z modułu panelu; przypadek `title id` w `check-netflix-pause.ps1` bez `node` to `info: ... not applicable: node is not available` i `return`, tekst `merge_checks` w toml dopasowany; odstępy `$PauseExpression =` i `card = $chosenVisited`. Odrzucone: `AudioManagerCache.item(index)` w strażniku (zmieniłoby zachowanie skanu: wyjątek COM przestałby go przerywać), komentarz był jasny i zostaje.
resolution: budowa 8.11 [ticket 8.11, 2026-11-14 (auto)]: komentarze, import stałych w teście, `title id` bez `node` jako nie dotyczy, odstępy; `AudioManagerCache.item` odrzucone (zmiana zachowania skanu). `dotnet test` 3529 zielonych, `npm test` 1982 zielone, samotest pauzy kod 0 w 5.1 i pwsh 7.

### DW-218: Plany 12.6, 12.10, 12.12 i 12.13 miały frontmatter `deferred` bez odroczeń, które ich budowy zapisały w rejestrze, a odroczenie 12.14 nie miało wpisu DW.
origin: retro epic-netflix-stabilization, runda 1 (2026-11-10, `09d06fc`), F4.4, A4; retro epic-netflix-stabilization, runda 2 (2026-11-11, `6c4e844`), R2-P1
location: frontmatter `deferred` planów 12.6, 12.10, 12.12, 12.13, 12.14
source_spec: `epic-netflix-stabilization/epic-netflix-stabilization-retrospective.md`
severity: low
reason: Metadane planów rozjeżdżają się z rejestrem w każdej rundzie; budowa dopisuje DW, ale nie zawsze `deferred`.
owner: Sofia (zamknięcie epiki)
status: done 2026-11-11
resolution: 2026-11-11 (auto), Sofia, zamknięcie epic-netflix-stabilization: frontmatter uzupełniony: 12.6 DW-174; 12.10 DW-182–DW-187; 12.12 DW-190–DW-192; 12.13 DW-196, DW-197; odroczenie 12.14 dostało DW-201. Lekcja dla budów (dopisywać `deferred` razem z DW) idzie do Notes epiki dla Orchestratora. Zamknięte przez PO.

### DW-219: Na `watch` driver Netflixa daje przyciskowi pominięcia (czołówka, następny odcinek) pierwszeństwo przed nakładką przerywającą: przy obu naraz OK klika przycisk, a ←/→ idą do odtwarzacza. EXPERIENCE W6 wymaga odwrotnie.
origin: UX po epice 12 (2026-11-11 (auto), ran on UM760); rozjazd zapisany w AD-6 (`de7a47c`, punkt „Panel dźwięku i napisów na `watch`”) i w `architecture-mediastation/reviews/review-reality-epic12.md` (L3)
location: web/page/drivers/netflix/driver.ts, gałąź `watch` w `onAction` (`syncPrompt` przed `syncOverlay`, :914-921) i `onTick` (:1062); zdanie o pierwszeństwie w AD-6
severity: low
reason: Decyzja UX 2026-11-11 (auto): obowiązuje W6 (nakładka > panel > przycisk pominięcia > oglądanie). Nakładka czeka na odpowiedź jak modal, a przycisk pod nią może być niewidoczny. Przy kolejności z kodu pierwsze OK pominęłoby czołówkę albo uruchomiło następny odcinek zamiast odpowiedzieć na „Czy nadal oglądasz?”. Kolejność ze story 7.14 („prompt before overlay, keeping R5”) chroniła R5 przed heurystyką nakładki (każdy inny pokazany przycisk w `WATCH_VIEW`). Po zmianie R5 działa jak dotąd, gdy nakładki nie ma, ale fałszywa nakładka (obcy przycisk, który heurystyka weźmie za nakładkę) obok przycisku pominięcia zabierze mu OK. Obu naraz nikt jeszcze nie widział (DW-134; S34 epiki 7 i S46 epiki 12 nie dotyczy), więc ryzyko jest niskie. Zmiana: nakładka sprawdzana przed przyciskiem w obu miejscach i testy Vitest: nakładka i przycisk naraz (ring i OK na nakładce, ←/→ po jej przyciskach, ↓ bez panelu) oraz przycisk pominięcia z obcym przyciskiem obok. Zdanie AD-6 o pierwszeństwie zmienia się razem z kodem. Kontrakty zostają bez zmian, więc zmieści się też w hotfiksie drivera (AD-13).
owner: epic-netflix-player (epika 13, z DW-198); wcześniej hotfix drivera (AD-13), jeśli DW-134 pokaże nakładkę i przycisk naraz (decyzja Sofii 2026-11-11 (auto))
status: done 2026-11-28
resolution: 2026-11-28 (auto), Dev 13.5, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): w gałęzi `watch` drivera `onAction` i `onTick` sprawdzają nakładkę przed przyciskiem pominięcia (kolejność: `limit`/`error`, panel, nakładka, przycisk, klawisze odtwarzacza), a przy nakładce `syncPrompt` nie stawia ringu na przycisku. Heurystyka nakładki bez zmian; wynik fałszywej nakładki (D1 planu 13.5): obcy przycisk obok przycisku pominięcia to nakładka, ring i OK należą do niego, a po jego zniknięciu ring wraca na przycisk. Testy Vitest w `watch-interrupt.test.ts` i `watch-panel.test.ts` (oba naraz: tik, OK, ←/→, ↓, klawisz przed tikiem; nakładka po przycisku i odwrotnie; fałszywa nakładka; panel, przycisk i nakładka); po cofnięciu kodu do kolejności 7.14 pada 24 testy. Zdanie „Stan kodu” w AD-6 i EXPERIENCE W6 zmienione razem z kodem. Prawdziwa nakładka razem z przyciskiem: nie dotyczy na koncie; obserwacja w zbiorczym odbiorze MVP na UM760 (DW-134).
Update 2026-11-11 (auto), Sofia, replan epic-osk po epice 12: nie idzie do epic-osk; właściciel to epika 13 `epic-netflix-player` razem z DW-198, bo przepisuje tę samą gałąź `watch`. Wcześniej jako hotfix drivera (AD-13, bez zmiany kontraktów), jeśli obserwacja DW-134 w odbiorze epic-do-oceny pokaże nakładkę i przycisk naraz; wtedy z wpisu powstaje bug w backlogu (Notes `epic-netflix-player.md`).
Update 2026-11-27 (auto), Sofia, inception epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): bilet 13.5; ścieżka hotfixu nie obowiązuje, bo epic-do-oceny wyszła z MVP i obserwacja DW-134 nie przyszła. Zdanie o pierwszeństwie w AD-6 poprawia bilet 13.3 (Winston).

### DW-220: Przy aktywnym `ClipCursor` punkt `pt` z `WH_MOUSE_LL` niesie punkt docelowy wstrzykniętego ruchu spoza prostokąta clipu, choć kursor (`GetCursorPos`) zostaje w prostokącie.
origin: budowa 8.1 (spike epic-osk), 2026-11-13 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.Core/Input/InputPolicy.cs (`OnPointer`, bramka kliku poza clipem w `osk`); src/MediaStation.App/Platform/Input/PointerInput.cs (`PointerStroke` z `data.pt`); src/MediaStation.App/Platform/Input/ClipCursorGate.cs
source_spec: `epic-osk/tickets/spike-nakadka-osk-nad-edge-w-kiosk-i-technika-rysowania-panelu-plan.md`
severity: medium
reason: M5 spike'a 8.1: `ClipCursor(GetWindowRect nakładki)`, potem trzy absolutne ruchy `SendInput` poza prostokąt; `GetCursorPos` 3/3 w prostokącie, `pt` hooka 3/3 równy celowi spoza prostokąta (`probes/osk-overlay-results-local.json`, `M5.outside`). Po AD-9 „Wskaźnik” (`4204ac7`) `pt` hooka nie przenosi fokusu: fokus i klik panel bierze z komunikatów myszy własnego okna. Zostaje bramka AD-8: `InputPolicy.OnPointer` w trybie `osk` połyka klik, gdy `pt` (z `PointerInput`) leży poza clipem, więc klik wstrzyknięty razem z ruchem poza clip, przy kursorze na krawędzi okna OSK, może zostać połknięty zamiast trafić w skrajny klawisz. Przycięcie `pt` do clipu w `PointerInput` zrobiłoby z każdego kliku klik „w oknie” i wyłączyło tę bramkę. Ruch fizycznej myszy (względny) nie był mierzony. Do rozstrzygnięcia we wpisie 8.6: decyzja bramki z `GetCursorPos` albo z `pt` przyciętego tylko na potrzeby porównania, z testem na szwie hook → `PointerStroke` → `OnPointer` (klik z `pt` poza clipem przy kursorze w prostokącie) i testem, że klik naprawdę poza oknem dalej jest połykany (przegląd niezależny 8.1, 2026-11-13 (auto)).
owner: epic-osk, wpis 8.6 (Kursor w OSK)
status: done 2026-11-14
Update 2026-11-14 (auto), budowa 8.6 [ticket 8.6], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): rozstrzygnięte wyborem z planu 8.6: o kliku decyduje `pt` hooka przycięty do `GetClipCursor` (`PointerLanding.Clamp`, `PointerStroke.LandX/LandY`; surowe `X`, `Y` zostają), a nie `GetCursorPos` (w callbacku podaje pozycję sprzed zdarzenia) ani surowy `pt`. App czyta clip systemu przed przeliczeniem clipu w tym zdarzeniu, więc klik, przy którym inny proces zdjął clip, jest połykany, a klik przy clipu trzymanym przez system zawsze ląduje w oknie. Zwolnienie przycisku idzie za decyzją wciśnięcia (`InputPolicy`). Test szwu hook → `PointerStroke` → `OnPointer` w `PointerPolicyTests` (klik z `pt` poza clipem przy kursorze w prostokącie nie jest połykany; klik naprawdę poza oknem przy zdjętym clipu jest). Żywa kontrola: klik nad panelem przy clipu zdjętym przez kontrolę nie dotarł do strony, a clip wrócił.

### DW-221: Technika panelu OSK z reguły spike'a 8.1 (WPF) przeczy AD-2 („WPF jest wyłącznie pustym hostem okna dla WebView2, a UI powstaje w HTML/TS”), a Roboto Flex z `web/shell` jest woff2, którego WPF nie ładuje.
origin: budowa 8.1 (spike epic-osk), 2026-11-13 (auto), ran on UM760
location: architecture-mediastation.md AD-2, AD-9 (punkt „Pomiar [ticket 8.1]”)
source_spec: `epic-osk/tickets/spike-nakadka-osk-nad-edge-w-kiosk-i-technika-rysowania-panelu-plan.md`
severity: high
reason: Reguła planu 8.1 odrzuca WebView2, bo klik w panel WebView2 (`CoreWebView2Controller` w HWND nakładki z `WS_EX_NOACTIVATE`) aktywuje okno nakładki w jego wątku (`WM_ACTIVATE` 1, `WM_SETFOCUS` 1; nakładka nie dostała `WM_MOUSEACTIVATE`, więc wniosek to okno potomne Chromium z innego procesu, którego nie instrumentowano), a przed M6(a) okno nakładki dostaje ponownie `WM_SETFOCUS` (2) bez nowego `WM_ACTIVATE` z aktywacją. Foreground i fokus pola w Edge zostają, ale w produkcie to wątek UI shella. Panel WPF przeszedł wszystkie punkty reguły wyboru (M1–M4, M6; M5 to DW-220). Zmiana sprzeczna z innym AD idzie przez architekturę (Consistency Conventions, „Zmiana AD w budowie”). Opcje: (a) wyjątek AD-2 dla panelu OSK w WPF, z tokenami DESIGN.md w XAML i statycznym TTF Roboto Flex (WPF nie czyta woff2 ani osi `opsz`; w prototypie rysował Segoe UI); (b) pomiar WebView2 przez `CoreWebView2CompositionController` (bez okna potomnego Chromium, mysz przekazywana przez host przez `SendMouseInput`, więc `WM_MOUSEACTIVATE` trafia do nakładki), tym samym runnerem `tools/osk-overlay-probe/run.mjs` po dodaniu techniki. Droga (nakładka) jest rozstrzygnięta, więc wpisy 8.4–8.7 nie idą do re-slice; decyzja jest potrzebna przed startem wpisu 8.4, który buduje panel.
owner: architecture (Winston), przed wpisem 8.4 epic-osk
status: done 2026-11-13
Update 2026-11-13 (auto), budowa 8.1 (re-drive), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): rozstrzygnięte przez architekturę (Winston, `4204ac7`), wariant (a). AD-2 ma wyjątek tylko dla okna OSK, a AD-9 punkt „Panel OSK w WPF [decyzja 2026-11-13 (auto), DW-221]” z regułami okna; wariant (b) `CoreWebView2CompositionController` odrzucony bez pomiaru. Font: jedna statyczna instancja Roboto Flex 3.200 (TTF) w zasobach App (AD-9, „Font i ikony”). Punkt „Pomiar [ticket 8.1]” w AD-9 odsyła do tej decyzji.

### DW-222: Pomiar nakładki OSK na prawdziwym polu wyszukiwania Netflixa (M1–M4, M6) nie odbył się: kopia `profiles\netflix` pokazała bramkę „Kto ogląda?”.
origin: budowa 8.1 (spike epic-osk), 2026-11-13 (auto), ran on UM760
location: tools/osk-overlay-probe/run.mjs (scenariusz Netflix); `probes/osk-overlay-results-netflix.json`
source_spec: `epic-osk/tickets/spike-nakadka-osk-nad-edge-w-kiosk-i-technika-rysowania-panelu-plan.md`
severity: medium
reason: Spike nie klika bramki profilu (Boundaries planu 8.1, bezpieczeństwo konta), więc pole mierzono na stronie lokalnej z `input` w tym samym Edge w `--kiosk` (punkty reguły wyboru WPF, M1–M4 i M6, przeszły). Bramka pojawia się po starcie bez wyboru profilu, więc start produktu z wyborem profilu ją usuwa. Pole `selection` w `osk-overlay-results-netflix.json` to werdykt strony lokalnej („nie dotyczy” liczy się w nim jako zaliczenie), nie pomiar Netflixa. Netflix może inaczej trzymać fokus pola (`/search?q=`, autofokus, przerysowanie wyników) przy widocznej nakładce i po Home. Powtórka: tracer wpisu 8.4 (OSK nad wyszukiwarką Netflixa) w produkcie z wybranym profilem, na oknie OSK produktu: M1 (`WindowFromPoint` 5 punktów → `GA_ROOT` = okno OSK), M2 (foreground Edge, `hasFocus`, `activeElement` pola, zero `oskWindowActivated`), M3 (`/search?q=` po `insertText` w ≤ 3 s), M4 (ruchy i kliki `SendInput` nad panelem bez aktywacji) i M6 (Home i powrót produktu bez dodatkowego `SetForegroundWindow` runnera, z OSK pokazaną ponownie i widoczną cały czas), Home co najmniej 3 razy w przebiegu. DW-222 zamyka tylko pomiar na prawdziwym polu; kolejne „nie dotyczy” (bramka, `limit`) przenosi go do odbioru epic-osk na UM760 jako punkt odbioru (przegląd niezależny 8.1, 2026-11-13 (auto)).
owner: epic-osk, wpis 8.4 (Tracer)
status: done 2026-11-24
Update 2026-11-13 (auto), budowa 8.4 [ticket 8.4], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): pomiar M1, M2, M3, M4 i M6 na oknie produktu nad prawdziwym polem wyszukiwania Netflixa (start z kopią profilu, bramka profilu kliknięta przez sondę) przeszedł, `tools/check-osk-netflix.ps1` kod 0 (dowody `osk-netflix-evidence-20261113-214712`): M1 5/5 punktów `WindowFromPoint` → `GA_ROOT` = okno OSK; M2 foreground przy Edge, `document.hasFocus()` i fokus pola bez zmian, `input-active` bez ringu; M3 cztery litery z D-pada w `/search?q=` w ≤ 30 ms; M4 pięć kliknięć i ruchów `mouse_event` nad panelem bez aktywacji i bez znaku; M6 Home trzy razy z OSK otwartą (shell na wierzchu, `oskClosed exit`, `osk{false}`, okno ukryte, OK na kafelku wraca na Edge, D-pad na pole i OK otwiera OSK znowu); „Gotowe” i Back zamykają OSK z ringiem na pierwszym wyniku; zero `oskWindowActivated`, rodzina fontu Roboto Flex, tekst-znacznik poza logiem i dowodami; czas od `SetWindowPos` do widocznego okna 5–20 ms. Zamknięte w zakresie 8.4; M5 (klik poza panelem, DW-220) i pole w innym monitorze zostają wpisowi 8.6.
resolution: pomiar M1–M4 i M6 na oknie produktu zamknięty w 8.4 (kod 0 `tools/check-osk-netflix.ps1`, zero `oskWindowActivated`)
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte; pomiar M1–M4 i M6 na oknie produktu zamknięty w 8.4 (kod 0 `tools/check-osk-netflix.ps1`, zero `oskWindowActivated`).

### DW-223: Reguła „jeden termin long” i domykanie czekającego `long` są zapisane dwa razy (klawiatura i pad), a `InputHolds` wystawia mutowalne `Held` i `Pending`.
origin: przegląd budowy 8.2 (2026-11-13 (auto), ran on UM760; blind-hunter)
location: src/MediaStation.Core/Input/InputPolicy.cs, `OnKey`; src/MediaStation.Core/Input/GamepadPolicy.cs, `PressGamepadButtons`, `ReleaseGamepadButtons`; src/MediaStation.Core/Input/InputHolds.cs
severity: low
reason: Stan sprzed 8.2, przeniesiony bez zmian, bo ticket wymaga braku zmiany zachowania. Operacje w rodzaju `TryArmLong` i `Release(id)` w `InputHolds` dałyby jedno miejsce reguły AD-8; najprościej przy 8.10 (DW-6), który zmienia oczekujący `long`, albo w sweepie 8.11.
owner: epic-osk, wpis 8.10
status: done 2026-11-14
Update 2026-11-13 (auto), Sofia, replan epic-osk 8.4–8.11 (Notes epiki): właściciel to wpis 8.10 (jedno miejsce reguły `long` w `InputHolds`), bo ten wpis i tak zmienia oczekujący `long`.
Update 2026-11-14 (auto), budowa 8.10 [ticket 8.10], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zrobione. `InputHolds` jest jedynym właścicielem reguły „jeden termin `long`” i zwalniania wpisów: `Held` i `Pending` są prywatne, a `InputPolicy.OnKey` i `GamepadPolicy` wołają operacje `Begin`, `TryArmLong`, `Release(id)` (zwraca wpis i zwolniony `PendingLong`), `IsStale`, `TakeDueLong`, `ReleaseGamepadIf`, `DropGamepad` i `SyncMode`. Dowód: test refleksji `Hold_state_is_only_reachable_through_operations_of_the_hold_grid` (brak kolekcji i publicznych setterów w `InputHolds`), `dotnet test` zielone.

### DW-224: `GamepadPoller` i `RawInputReader` wołają `XInputGetState` i `GetRawInputData` bez szwu, więc ich stan (raport raz na przejście w błąd, jedna migawka niedostępności, cache ścieżek urządzeń) nie ma testów.
origin: przegląd budowy 8.2 (2026-11-13 (auto), ran on UM760; blind-hunter, intent-alignment)
location: src/MediaStation.App/Platform/Input/GamepadPoller.cs; src/MediaStation.App/Platform/Input/RawInputReader.cs; src/MediaStation.App/Platform/Input/PointerInput.cs
severity: low
reason: `InputHub` nie miał testów przed 8.2 i nie jest linkowany do `MediaStation.Core.Tests`; ticket zabraniał zmiany listy testów. Przeniesiony kod sprawdzono inspekcją diffu i kompilacją; `check-home-s10` go nie wykonuje. Szew jak w `ClipCursorGate` (odczyt XInput i Raw Input jako delegat) pozwoli je linkować do testów. Pad, clip w `osk` i Home/Back pilota przez HID Consumer sprawdza odbiór epiki na UM760.
owner: epic-osk (sweep 8.11; odbiór UM760)
status: done 2026-11-14
Update 2026-11-14 (auto), budowa 8.11 [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): szew odczytu XInput: `GamepadPoller` bierze delegat `(Result, Buttons)` (stałe 0 i 1167, maski `ushort`; produkcyjny odczyt w `XInputGamepadReader.cs`), linkowany do `MediaStation.Core.Tests` (`GamepadPollerTests`: jeden raport na przejście w błąd, reset po sukcesie i po 1167, jedna migawka niedostępności, wyjątek odczytu raportowany jak dziś); `DevicePathCache(read, report)` wydzielony z `RawInputReader` (`DevicePathCacheTests`: uchwyt zerowy bez odczytu i raportu, trafienie bez ponownego odczytu, błąd raportowany i niecache'owany). Odroczone: `RawInputReader.OnRawInput` (wymaga CsWin32 i bajtów `RAWINPUTHEADER`), nowy wpis DW-256.
resolution: budowa 8.11 [ticket 8.11, 2026-11-14 (auto)]: szew `GamepadPoller` i `DevicePathCache` z testami w `MediaStation.Core.Tests` (`dotnet test` 3529 zielonych); `OnRawInput` odroczone do DW-256.

### DW-225: Runner spike'a `tools/osk-overlay-probe/run.mjs` ma luki, które nie zmieniły dowodu 8.1, ale wróciłyby przy jego ponownym użyciu (wpis 8.4 albo powtórka pomiaru).
origin: przegląd niezależny budowy 8.1 (2026-11-13 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series); adversarial, edge-case-hunter, verification-gap)
location: tools/osk-overlay-probe/run.mjs; tools/osk-overlay-probe/Program.cs
source_spec: `epic-osk/tickets/spike-nakadka-osk-nad-edge-w-kiosk-i-technika-rysowania-panelu-plan.md`
severity: low
reason: Przebieg dowodowy ich nie trafił (`errors` puste, wszystkie ruchy i kliki M4 bez `skipped`, `cleanup` czysty, kopia profilu usunięta), więc wyniki zostają dowodem. Przy ponownym użyciu: (1) liczniki aktywacji nakładki są narastające, a M2 w M6 sprawdza sumę bezwzględną, więc M6 dziedziczy zdarzenia z M4 i M5; potrzebna różnica liczników wokół `homeAndBack` i migawka przed M6; (2) wynik M1 nie zapisuje `exStyle`, choć `Program.cs` go raportuje; (3) `select()` liczy „nie dotyczy” jako zaliczenie, a plik Netflixa dostaje werdykt lokalny; (4) `Cdp.send` bez limitu czasu, odpowiedź prototypu bez sprawdzenia `cmd` (przesunięcie odpowiedzi po timeoucie), brak obsługi `EPIPE` na stdin prototypu, osierocony prototyp po timeoucie `ready`, `unclip` M5 poza `finally`, `cleanup()` rzucający w `finally`; (5) zapis wyników do `probes/` także po wczesnej porażce albo z `--skip-netflix` nadpisuje dowód z UM760; (6) M4 nie wymaga, żeby żaden ruch nie był pominięty, a M2 nie liczy `webViewGotFocus`; (7) kopia zalogowanego `profiles\netflix` w `%TEMP%` służy też scenariuszowi lokalnemu, a po twardym przerwaniu zostaje (scenariusz lokalny może iść na pustym profilu, a start powinien usuwać stare katalogi `osk-overlay-probe-*`). Kontrola OSK wpisu 8.4 (`tools/check-osk-netflix.ps1`) nie musi brać runnera; gdy go weźmie, poprawki idą przed pierwszym przebiegiem.
owner: epic-deploy-resilience
status: closed
resolution: odrzucone (runner `tools/osk-overlay-probe/run.mjs` nie ma użytkownika od 8.4: kontrola OSK mierzy M1–M4 i M6 sama, a dowód 8.1 zostaje ważny; punkty 1, 3, 6, 7b, 8 i 9 zmieniają semantykę pomiaru (punkt 6 zmieniłby wynik dowodu `webview2` M2) albo wymagają żywego przebiegu sondy; przy ponownym użyciu runnera wpis wraca jako nowy z tą listą) [ticket 11.17, 2026-11-26 (auto)]
Update 2026-11-13 (auto), Sofia, replan epic-osk 8.4–8.11 (Notes epiki): wpis 8.4 nie używa runnera (`tools/check-osk-netflix.ps1` mierzy M1–M4 i M6 sama), więc właścicielem jest sweep 8.11.
Update 2026-11-14 (auto), budowa 8.11 [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): utwardzenie runnera `tools/osk-overlay-probe/run.mjs` bez żywego przebiegu (`node --check` kod 0): punkt 2 (`exStyle` w wyniku M1), punkt 4 (limit czasu 20 s w `Cdp.send`, pominięcie odpowiedzi z innym `cmd` w `Overlay.send`, `child.stdin.on('error')`, `unclip` M5 w `finally`, zabicie prototypu po timeoucie `ready`, `cleanup()` z `try/catch` na krok), punkt 5 (zapis wyników do `probes/` tylko bez `errors.run` i z pomierzonym M1 obu technik, także nie z `--skip-netflix`), punkt 7 (start usuwa stare `osk-overlay-probe-*` w `tmpdir()`). Odrzucone: punkty 1, 3, 6 (semantyka pomiaru: liczniki aktywacji M6, `select()` liczące „nie dotyczy” jako zaliczone, pominięte ruchy M4, `webViewGotFocus` M2) i druga połowa punktu 7 (scenariusz lokalny na pustym profilu); wymagają żywego przebiegu sondy. Skutek uboczny: błąd `cleanup()` daje teraz kod 1. Zostaje `open` z węższym zakresem.
Update 2026-11-14 (auto), niezależny przegląd 8.11 (Review 8.11) [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): bramka zapisu do `probes/` (punkt 5) zaostrzona: M1 każdej techniki nie może być `error` ani `notApplicable`, a błędy scenariusza (`errors.local`, `errors.netflix`) blokują zapis tak jak `errors.run`; lista `tmpdir()` przy starcie (punkt 7) w `try/catch`. `node --check` kod 0, bez żywego przebiegu (plan 8.11 go zabrania). Do zakresu tego wpisu dochodzi: (8) spóźniona odpowiedź prototypu na tę samą komendę (`move` po `move`) po timeoucie nadal przechodzi filtr `cmd`; naprawa wymaga numeru żądania w protokole `Program.cs`; (9) bramka zapisu i filtr odpowiedzi nie mają testu (tylko `node --check`): wydzielić je jako czyste funkcje z testem. Oba przy następnym użyciu runnera.
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-deploy-resilience` (był: następna epika (żywy przebieg sondy: punkty 1, 3, 6 i pusty profil)); odporność, kontrole `tools/check-*` i testy bez Win32 przy okazji kolejnej zmiany; przegląd kontroli OSK i Netflixa.
Update 2026-11-26 (auto), budowa 11.17 [ticket 11.17], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte jako odrzucone; zmiana kontroli nie dotyka runnera.

### DW-226: Do wpisu 8.4 Core otwiera OSK z `textFocus` na adapter tylko-log, więc `osk` połyka strzałki, OK i Back bez panelu, a Core nie ma zdarzenia, które dałoby uchwyt okna OSK po jego utworzeniu.
origin: przegląd niezależny budowy 8.3 (2026-11-13 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series); blind-hunter, edge-case-hunter, intent-alignment)
location: src/MediaStation.Core/Orchestrator/Orchestrator.TextFocus.cs (`OnPageTextFocus`); src/MediaStation.Core/Orchestrator/Orchestrator.ManagedWindows.cs (`WithManagedWindows`); src/MediaStation.App/Platform/Window/LogOskPort.cs
source_spec: `epic-osk/tickets/story-orchestrator-otwiera-i-zamyka-osk-showosk-hideosk-tryb-osk-i-plan.md`
severity: medium
reason: (1) Zamierzony stan przejściowy wpisu 8.3 („Core bez okna”, adapter tylko-log, DW-109): na master między scaleniem 8.3 a 8.4 autofokus pola Netflixa przełącza routing na `osk`, a nic nie wyśle `OskCloseRequested`, więc Back nie zamyka OSK; wychodzi się przez `Keyboard` albo Home. Do scalenia 8.4 nie uruchamiać żywych kontroli Netflixa z tego master (`check-netflix-dpad`, `check-netflix-pause`) ani odbioru. (2) `WithManagedWindows` czyta `IForegroundLookup.OskHwnd` tylko przy kolejnym komunikacie: okno utworzone po `ShowOsk` trafia do `SetManagedWindows` przy następnym kroku Orchestratora, a do tego czasu hook uznaje okno OSK za obce. Wpis 8.4 daje oknu OSK zdarzenie (albo odczyt przy `ShowOsk`) i ustawia `Win32ForegroundLookup.OskHwnd`; test z 8.3 `Osk_window_learned_while_open_is_published_once…` pokazuje dzisiejsze opóźnienie.
owner: epic-osk, wpis 8.4
status: done 2026-11-24
Update 2026-11-13 (auto), budowa 8.12 [ticket 8.12], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): punkt (1) potwierdzony żywo. `tools/check-netflix-dpad.ps1` (publikacja Release z gałęzi 8.12, `netflix-dpad-evidence-20261113-201438`) przeszedł kroki 1-10 bez problemu, a w kroku 11 po OK na ikonie wyszukiwania log ma `oskOpened` (`reason: textFocus`), `inputRouting` `mode: osk` i `SendOskAction` dla każdej strzałki i OK; strona nie dostaje `action` (`pageActionDelivered` x0), przebieg kończy się `run aborted` w kroku 11 i kroki 12-17 nie biegną (kod 1). Nowy wpis DW-228 dla kontroli.
Update 2026-11-13 (auto), budowa 8.4 [ticket 8.4], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): punkt (2) zrobiony: okno OSK powstaje przy starcie App przed pętlą Orchestratora, a `Win32ForegroundLookup.OskHwnd` dostaje uchwyt zaraz po utworzeniu, więc pierwsze `SetManagedWindows` po pokazaniu niesie `oskHwnd` (test `Known_osk_window_is_published_from_show_to_hide`, test kolejności startu w `CompositionRootStartupOrderTests`). Punkt (1) zamknięty przez prawdziwy port: `check-netflix-dpad.ps1` z gałęzi 8.4 kod 0 na krokach 1-17 (`netflix-dpad-evidence-20261113-215014`), pole z fokusem otwiera OSK, która przyjmuje strzałki.
resolution: punkty (1) i (2) zamknięte w 8.4 (prawdziwy port, `OskHwnd` od utworzenia okna; `check-netflix-dpad.ps1` kod 0 na krokach 1–17)
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte; punkty (1) i (2) zamknięte w 8.4 (prawdziwy port, `OskHwnd` od utworzenia okna; `check-netflix-dpad.ps1` kod 0 na krokach 1–17).

### DW-227: Core nie rozstrzyga, co robi otwarta OSK, gdy strona zgłosi `textFocus{active:false}` albo gdy okno aplikacji `foreground` zmieni uchwyt, a `ShowOsk.target` niesie uchwyt z chwili pokazania.
origin: przegląd niezależny budowy 8.3 (2026-11-13 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series); blind-hunter, edge-case-hunter)
location: src/MediaStation.Core/Orchestrator/Orchestrator.TextFocus.cs (`OnPageTextFocus`); src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs (`CloseOskAfterExit`)
source_spec: `epic-osk/tickets/story-orchestrator-otwiera-i-zamyka-osk-showosk-hideosk-tryb-osk-i-plan.md`
severity: medium (unverified)
reason: AD-9 i EXPERIENCE nie mówią, czy utrata fokusu pola zamyka OSK (zamykają ją dziś tylko Back, „Gotowe”, `Keyboard`, Home i wyjście z aplikacji), więc `textFocus{false}` przy otwartej OSK zostawia ją otwartą nad stroną bez pola; Back z panelu ją zamknie, więc to nie pułapka. Do rozstrzygnięcia z UX przy wpisie 8.8 („OSK zamyka się przy każdym wyjściu”) albo 8.9 (fakt `textFocus` po aktywacji). `AppWindowAttached` poza `NotRunning`, `Failed` i `Starting` jest ignorowane, więc zmiana uchwytu przy `Foreground` dziś nie występuje; wpis 8.7 (`TextSink` `foreground`) i tak porównuje `hwnd` z `GA_ROOT` okna na pierwszym planie przed każdym znakiem (AD-9), więc stary uchwyt nie wpisze znaków do obcego okna.
owner: epic-osk, wpis 8.8
status: done 2026-11-14
Update 2026-11-13 (auto), Sofia, replan epic-osk 8.4–8.11 (Notes epiki): właściciel to wpis 8.8. Reguła: `textFocus{active:false}` aplikacji docelowej przy otwartej OSK zamyka ją jak „Gotowe”; to nowy wyzwalacz zamknięcia, więc przed startem 8.8 dopisuje go Winston do AD-8 i AD-9. Reload bez pola z fokusem zostawia OSK otwartą do Back albo „Gotowe” (przyjęte). Uchwyt `foreground` z chwili pokazania pokrywa porównanie z `GA_ROOT` we wpisie 8.7.
Update 2026-11-14 (auto), budowa 8.8 [ticket 8.8], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zbudowane dla strony `web`: `OskReasons.TextFocusLost`, `textFocus{active:false}` aplikacji docelowej w `Foreground` przy otwartej OSK daje `[HideOsk, SendPageOsk{false}, SetInputRouting]` i `oskClosed textFocusLost`; fakt innej aplikacji, `false` przy zamkniętej OSK i `true` przy otwartej niczego nie zamykają (`OrchestratorOskClosingTests`). PageRuntime nie zgłasza `false` przy utracie aktywacji okna (`focusout` z polem nadal `activeElement`), więc Home, Alt+Tab i obce okno niczego nie zamykają: żywa kontrola, krok 6c, z pulpitem na wierzchu: `document.hasFocus()` false, pole nadal `activeElement`, zero faktów `textFocus`, OSK otwarta, po powrocie pole `input-active`. Pomiar z reguły: wpisywanie i kasowanie (kroki 3 i 4b) nie dało żadnego `textFocus{false}` (0), więc reguła nie zamyka OSK w trakcie. Zostaje poza tym wpisem: zmiana uchwytu okna aplikacji `foreground` przy `ShowOsk.target` z chwili pokazania (DW-250).
Update 2026-11-14 (auto), budowa 8.8 [ticket 8.8], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte dla aplikacji `web`; okno `foreground` zostaje w DW-250. Pomiar AD-7 („Utrata aktywacji okna nie jest faktem”): z pulpitem na wierzchu `document.hasFocus()` jest `false`, pole zostaje `document.activeElement`, nie przychodzi żaden fakt `textFocus`, a `blur()` pola z `onOskClosed` dalej daje `false` (przy zamkniętej OSK bez skutku). Wpisywanie i kasowanie nie dały żadnego `textFocus{false}` w kolejnych przebiegach kontroli, więc budowa nie kończy się `blocked`.

### DW-228: `tools/check-netflix-dpad.ps1` zakłada, że pole wyszukiwania z fokusem nie otwiera OSK, więc od 8.3 krok 11 (nagłówek i wyszukiwanie) przerywa przebieg, a kroki 12-17 nie biegną.
origin: budowa 8.12 (2026-11-13 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series))
location: tools/check-netflix-dpad/steps-11-search.ps1 (kroki `field-down`, `field-up`, `field-ok`, `results-down-*`); tools/check-netflix-dpad/page-expressions.ps1
source_spec: `epic-osk/tickets/story-ekran-zmieniony-bez-mutacji-childlist-jest-rozpoznany-na-now-plan.md`
severity: high
reason: Od 8.3 `textFocus{active:true}` aktywnej aplikacji `web` otwiera OSK i przełącza routing na `osk` (R1), a strzałki i OK idą do `SendOskAction`, nie do strony. Krok 11 wstrzykuje strzałki w polu i oczekuje `pageActionDelivered`, więc dostaje x0, a przebieg kończy się `run aborted: results: the ring is not on a card of gallery` (kod 1) i nie dochodzi do kroków 12-17 (błędy, Back, `watch`, Home, restart). Do 8.4 port jest tylko-log (DW-226), po 8.4 panel jest prawdziwy, więc kontrola musi sama zamknąć OSK (Back, „Gotowe” albo `Keyboard`) albo sterować nią w kroku 11. Dla bramek regresji strony w wpisach 8.9 i sweepie 8.11 oznacza to, że `check-netflix-dpad` bez tej zmiany nie da kodu 0.
owner: epic-osk, wpis 8.4 (tracer; razem z `tools/check-osk-netflix.ps1`)
status: done 2026-11-24
Update 2026-11-13 (auto), Sofia, replan epic-osk 8.4–8.11 (Notes epiki): właściciel to wpis 8.4: krok 11 po fokusie pola oczekuje `oskOpened`, zamyka OSK pilotem przed strzałkami do strony, a 11g2 sprawdza `osk{active}` wysłane przez produkt; od 8.4 bramka D-pada wymaga kodu 0 na krokach 1–17, a DW-226 i DW-228 nie są znanym czerwonym krokiem.
Update 2026-11-13 (auto), budowa 8.4 [ticket 8.4], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte. Zmienione asercje kroku 11 i 13c (każda z notatką w kodzie): 11c po OK na ikonie czeka na `oskOpened` i `pageOskDelivered {active:true}`, a zamiast ringu na polu sprawdza jego brak i fokus DOM (`input-active`); 11d zamyka OSK Backiem (`oskClosed back`, `pageOskDelivered {active:false}`), potem idzie ringiem do pola i OK otwiera OSK znowu; 11e wpisuje literę klawiaturą (down, OK) zamiast `Input.insertText` sondy; 11f przed zejściem po sugestiach zamyka OSK Backiem i wraca ringiem na pole; 11g po OK na polu oczekuje `oskOpened` bez ringu; 11g2 czyta `osk{active}` z wpisów hosta zamiast wysyłki sondy (`Send-PageOsk` usunięte) i zamyka OSK pilotem; 11h przy późnym autofokusie zamyka OSK Backiem i oczekuje ringu na pierwszym wyniku zamiast pierwszego `down`; 13c zamyka OSK Backiem przed Backiem strony i nie sprawdza już braku ringu po Backu strony. Kroki 12, 14-17 bez zmiany asercji. `check-netflix-dpad.ps1` kod 0 na krokach 1-17.
resolution: kroki 11 i 13c dostosowane do OSK w 8.4
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte; kroki 11 i 13c dostosowane do OSK w 8.4.

### DW-229: `tools/check-netflix-screens.ps1` krok 4 (`title-closing`) kończy się `nothing to click`, bo na `/title/<jbv>` nie ma `[data-uia="previewModal-closebtn"]`, więc cała sekwencja `pageScreen` się rozjeżdża (kod 1).
origin: budowa 8.12 (2026-11-13 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series))
location: tools/check-netflix-screens.ps1 (krok 4, `$closeSelector`)
source_spec: `epic-osk/tickets/story-ekran-zmieniony-bez-mutacji-childlist-jest-rozpoznany-na-now-plan.md`
severity: low
reason: Ten sam wynik (4 problemy: `title-closing: nothing to click`, brak `modal` i `browse` w 30 s, rozjazd sekwencji; kroki 1-3 i 5-8 zielone) dał bundle strony z gałęzi 8.12 (`netflix-screens-evidence-20261113-201736`) i bundle z `ffb10d4` bez zmiany tika (`netflix-screens-evidence-20261113-202018`), więc to nie skutek wpisu 8.12: strona `/title/<jbv>` rozpoznana jako `title` nie pokazuje dziś przycisku zamknięcia pod tym selektorem (inna zawartość konta albo zmiana Netflixa). Kontrola 7.8 nie jest bramką regresji epiki (merge_checks jej nie wymieniają); nikt jej nie uruchamia po 12.x.
owner: initiative-headless-tests
status: open
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-netflix-player` (był: nieprzypisany (backlog; kontrola `check-netflix-screens`)); obserwacje kontroli D-pada i pauzy oraz żywe pomiary na koncie Netflixa przy pracy nad `web/page` i odtwarzaczem.
Update 2026-11-27 (auto), Sofia, inception epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): bilet 13.12 (krok 4 `check-netflix-screens`).
Update 2026-11-29 (auto), Dev 13.12 [ticket 13.12], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): kod gotowy offline. Krok 4 `check-netflix-screens.ps1` bierze selektor z `const CLOSE` w `web/page/drivers/netflix/driver.ts` (kroki 3, 4 i 6) i zamyka `/title/<jbv>` tak jak `onBack` drivera: klik, gdy element jest (oczekiwane `modal`/false, potem `browse`/true), inaczej `location.assign('/browse')` (tylko `browse`/true w nowym dokumencie); droga (`click` albo `navigate`) idzie do `measurements.jsonl` jako `title-close-route`. `-SelfTest` ma 18 przypadków (selektor z prawdziwego `driver.ts` i z tekstów bez linii albo z dwiema, sabotaż linii `CLOSE`, sekwencje obu dróg i ich zamiana, wyrażenie pod node). Wpis zostaje otwarty: pierwszy żywy przebieg: nie dotyczy, live checks off by user decision 2026-11-29; nowy właściciel: zbiorczy odbiór na UM760 (kod 0 z krokiem 4 zielonym). Ryzyko: kontrole, które przeszły własne testy, padały w pierwszym żywym przebiegu co najmniej 6 razy w epikach 10-11.
Update 2026-11-29 (auto), Dev 13.15 [ticket 13.15], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): kod 13.12 jest gotowy offline. Pierwszy żywy przebieg kroku 4 `tools/check-netflix-screens.ps1` zostaje: live checks off by user decision 2026-11-29. Nowy właściciel: zbiorczy odbiór na UM760 (zmieni go zamknięcie epiki przez Sofię).
Update 2026-11-29 (auto), Sofia, zamknięcie epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-netflix-player); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-230: `tools/check-netflix-pause.ps1` krok 9b (zamknięcie z `/watch`) z gałęzi 8.4: `prepareClose` dostarczone, strona nie odpowiada `closeReady` w 3 s (`closeResolved timeout`), kod 1.
origin: budowa 8.4 (2026-11-13 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: tools/check-netflix-pause.ps1 (krok 9b, `close from /watch`); dowody przebiegu z 22:00 UTC
source_spec: `epic-osk/tickets/story-tracer-osk-nad-wyszukiwarka-netflixa-wpisuje-litery-d-padem-plan.md`
severity: medium
reason: Jedyny przebieg kontroli pauzy z gałęzi 8.4 (DW-166 pozwala na jeden) skończył się 7 problemami, wszystkie w kroku 9b: `pagePrepareCloseDelivered` (cmdId 156) bez `closeReady`, `closeResolved {outcome: timeout}` po 3013 ms, brak `pageHello` i `pageScreen` w nowym dokumencie, `path: an evaluate failed during the move`, dokument nie na `/browse`; stąd drugi `closeResolved timeout` w sprawdzeniu logu. Kroki 1-9a (w tym pauza, powrót i ekran błędu w tle) zielone. Okno OSK, `SendPageOsk` i `TextSink` nie biorą udziału w tej ścieżce (żadne pole tekstowe, brak `oskOpened`), a zmiany 8.4 nie dotykają `web/page` ani drogi zamknięcia; kontrola D-pada z tej samej gałęzi (kroki 1-17, w tym 13 i 16) przeszła kodem 0. Nie ustalono, czy to nowa wada, czy zmienność strony `/watch` na koncie; baseline z `master` nie biegł (jeden przebieg).
owner: initiative-headless-tests
status: open
resolution: 2026-11-28 (auto), Verification 13.11 [ticket 13.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): krok 9b jest w werdykcie 	ools/check-netflix-pause.ps1 (nic go nie wyłącza w kodzie) i zielony w trzech przebiegach z rzędu na 1d5417f: dev 2 (`netflix-pause-evidence-20261128-022416`), weryfikacja 1 (`...-025238`) i weryfikacja 2 (`...-025818`), kod 0, `cause = ready`, `closeMs` 2141, 2055 i 1979 ms, pierwszy bajt dokumentu 2086, 1987 i 1928 ms (`firstByteMs`). Czerwień nazywa odtąd swoją przyczynę (`Get-CloseWatchCause`: `ready`, `unknown`, `server`, `render`, `page`; linia `close, watch: cause ...`), a rekord `close-watch` ma fazy `move`. Wady produktu nie udowodniono: `cause page` nie wystąpiło, `web/page` bez zmian, termin 3 s i reguła AD-7 bez zmiany. Margines `closeReady` to ok. 1,0-1,1 s z 3 s i zjada go serwer Netflixa (AD-7: pierwszy bajt 1662-2315 ms). `interactiveMs` i `memberMs` są puste we wszystkich trzech rekordach (odczyt fazowy trafia w zajęty wątek strony), więc rozróżnienie `render`/`page` na żywo jeszcze nie miało danych; gdy 9b kiedyś zczerwienieje, linia przyczyny powie, co się stało. Jeśli czerwień wróci, wpis do ponownego otwarcia.
Update 2026-11-29 (auto), Build lead epic-netflix-player, weryfikacja 13.10, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): czerwień wróciła raz. Przebieg 1 kontroli pauzy w Verification 13.10 (`netflix-pause-evidence-20261128-221532`, build z gałęzi 13.10, która nie zmienia `web/page` ani `src/`): kod 1, 7 problemów w kroku 9b, rekord `close-watch` `outcome timeout`, `cause unknown`, `onBrowse false`, `helloAt -1`, `move.navStartMs` null, `firstByteMs` null, `failedMs` 7130, `resolvedMs` 2967. Strona nie zaczęła nawigacji na `/browse` w 3 s, więc to nie serwer Netflixa (inaczej niż w 13.11). Powtórka tego samego polecenia: kod 0 (`-222138`). Wpis wraca do `open` według resolution; następna obserwacja z `cause unknown` i pustym `navStartMs` wskazuje drogę `prepareClose` na stronie, nie termin.
Update (2026-11-14 (auto), Build lead epic-osk (2), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): przebieg bazowy z `master` `51f7c84` (sesja „Check: pauza z master (DW-230)”, publikacja Release z głównego checkoutu, dowody `netflix-pause-evidence-20261113-225317`) na tym samym tytule („Ricky Gervais: Kocie życie”, pozycja ok. 62,7 s) też kod 1, `VERDICT FAIL (6 problems)`, wszystkie w kroku 9b: `pagePrepareCloseDelivered` (cmd 138) 22:57:53.630, potem bez `pageHello`, `pageScreen` i `pageCloseReady`, `closeResolved {timeout}` 22:57:56.616 (3010 ms), drugi `closeResolved timeout` w logu to skutek. Wada nie pochodzi z 8.4: 8.4 scalony (`9de32d3`) z krokiem 9b wyłączonym jako znany czerwony krok (DW-230). Zależy od tytułu wybranego przez stan konta (zielona baza `cba9e10` stała na innym tytule).
Update (2026-11-13 (auto), Review 8.4, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): drugi przebieg z gałęzi (build `945cf8d` z poprawkami przeglądu, dowody `netflix-pause-evidence-20261113-224243`, wyjątek od DW-166 zatwierdzony przez Build leada) też kod 1, wszystkie 6 problemów w kroku 9b: `pagePrepareCloseDelivered` (cmdId 156) bez `pageHello`, `pageScreen` i `pageCloseReady`, `closeResolved timeout` po 3000 ms; tym razem `onBrowse: true`, więc strona przeszła na `/browse`, ale nowy dokument nie przywitał się przez 3,4 s do wyjścia procesu. Przyczyny w kodzie 8.4 nie znaleziono: sekwencja wpisów hosta i Orchestratora od `CloseApp` do `closeResolved` jest w obu czerwonych przebiegach taka sama jak w zielonym przebiegu bazowym `cba9e10` (te same cmdId 156, brak jakiegokolwiek wpisu OSK w przebiegu, `CloseOskAfterExit` zwraca pustą listę bez `_osk`), `web/` i droga `prepareClose`/`closeReady` są niezmienione, a trzy soczewki przeglądu nie wskazały ścieżki 8.4 w kroku 9b. Różnica, która się zgadza: oba czerwone przebiegi stoją na tym samym tytule z konta („Ricky Gervais: Kocie życie”, pozycja 54-66 s, a w 9a ekran błędu), zielona baza na innym („Love Is Blind”, pozycja ok. 1795 s); tytuł wybiera stan konta, który zmieniły kontrole 8.4 (D-pad i OSK). Do rozstrzygnięcia przez Build leada: jeden przebieg kontroli pauzy z `master` na obecnym stanie konta (ten sam tytuł); czerwony 9b na `master` przenosi DW-230 poza 8.4.
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-netflix-player` (był: nieprzypisany (poza 8.4); kolejne wpisy epic-osk wyłączają krok 9b `tools/check-netflix-pause.ps1` jako znany czerwony k); obserwacje kontroli D-pada i pauzy oraz żywe pomiary na koncie Netflixa przy pracy nad `web/page` i odtwarzaczem.
Update 2026-11-27 (auto), Sofia, inception epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): bilet 13.11 (krok 9b przestaje być znanym czerwonym krokiem po naprawie).
Update 2026-11-28 (auto), Dev 13.11 [ticket 13.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): krok 9b zapisuje `move` (fazy w ms od `pagePrepareCloseDelivered`) i `cause` (`Get-CloseMove`, `Get-CloseWatchCause`: `ready`, `unknown`, `server`, `render`, `page`); czerwony krok sam nazywa przyczynę. Przebieg dev 1 (`netflix-pause-evidence-20261128-021844`) padł wcześniej w kroku 8e (DW-255) i przerwał się w kroku 9, więc 9b nie biegł. Przebieg dev 2 (`...-022416`, kod 0): 9b w werdykcie, `cause = ready`, `closeMs` 2141, `move` = `navStartMs` 0, `firstByteMs` 2086, `seenMs` 2106, `helloMs` 2115, `readyMs` 2116, `resolvedMs` 2117; `interactiveMs` i `memberMs` puste (jeden odczyt dokumentu przy 2106 ms, przed `domInteractive` i `nav-home`; następny `evaluate` wrócił dopiero z błędem przy 6292 ms, najpewniej przy zajętym wątku strony i zakończeniu procesu). Margines `closeReady` to 884 ms z 3000 ms, a pierwszy bajt dokumentu zjada 2086 ms (AD-7 mierzy 1662-2315 ms), więc termin jest wąski przez serwer Netflixa. Decyzja według Design Notes planu: zielony krok w werdykcie, wady produktu nie udowodniono (`cause page` nie wystąpiło). Zostaje `open`: `done` po dwóch przebiegach weryfikacji z 9b zielonym.
Update 2026-11-29 (auto), Dev 13.15 [ticket 13.15], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): To obserwacja `tools/check-netflix-pause.ps1` (rekordy z 13.11). Sweep 13.15 tego nie sprawdza: live checks off by user decision 2026-11-29. Wpis nie ma kodu do zmiany. Nowy właściciel: zbiorczy odbiór na UM760 (zmieni go zamknięcie epiki przez Sofię). Zamyka wpis: krok 9b tej kontroli bez `closeResolved timeout`.
Update 2026-11-29 (auto), Sofia, zamknięcie epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-netflix-player); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-231: Kolejka OSK WindowManagera jest opróżniana po kolejce komend okiennych, a `OskWindowExecutor.Show` czeka do 200 ms `Thread.Sleep` na wspólnym wątku `window-manager`.
origin: przegląd budowy 8.4 (2026-11-13 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.App/Platform/Window/Win32WindowManagerPort.cs (`Drain`); src/MediaStation.App/Platform/Window/OskWindowExecutor.cs (`Show`)
source_spec: `epic-osk/tickets/story-tracer-osk-nad-wyszukiwarka-netflixa-wpisuje-litery-d-padem-plan.md`
severity: low
reason: `Drain` wykonuje najpierw `WindowCommand` (`ShowShell`, `ActivateWindow`), potem `HideOsk`, więc przy Home `SW_HIDE` panelu może wylądować po wyniesieniu shella (przejściowa kolejność Z, bez skutku na foreground; w 3 Homach kontroli okno było ukryte). Pomiar widoczności w `Show` odpytuje do 200 ms (zwykle 5-20 ms) i w tym czasie wątek nie obsługuje innych komend ani sondy foreground.
owner: epic-osk, sweep 8.11 (pomiar widoczności `Thread.Sleep` poza wątkiem WindowManagera albo z krótszym limitem liczonym `Stopwatchem`); kolejność zamknięcia zamknięta w 8.8
status: done 2026-11-14
Update (2026-11-13 (auto), przegląd 8.4, ran on UM760): kolejność gubi się w dwóch miejscach, nie w jednym: `WindowOskPort` dochodzi do `IOskWindowVisibility` dopiero przez `Dispatcher.BeginInvoke` wątku UI, więc przy `[HideOsk, …, ShowShell]` prośba o ukrycie może jeszcze nie istnieć, gdy `Drain` wykonuje komendy okienne; sama zmiana kolejności w `Drain` tego nie naprawi. Test kolejności rzeczywistego wykonania (`HideOsk` przed `ShowShell` przez `CommandRouter`, port i WindowManager) nie istnieje. Pętla pomiaru to 40 × `Thread.Sleep(5)`, a przy domyślnej rozdzielczości zegara jeden `Sleep(5)` trwa ok. 15,6 ms, więc limit to do ok. 625 ms, nie 200 ms; limit liczyć `Stopwatch`em. `queuedMs` w `oskWindowShown` nie obejmuje czekania na dispatcherze UI (znacznik czasu powstaje w WindowManagerze), więc dowód opóźnienia M3 może je zaniżać; przy `Hide(n)` i `Show(n+1)` w jednym przebiegu `visibleMs` może być mierzony na stanie sprzed `SW_HIDE`.
Update 2026-11-14 (auto), budowa 8.8 [ticket 8.8], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): kolejność zamknięta. Komendy okienne i prośby o widoczność OSK stoją w jednej kolejce FIFO (`WindowManagerQueue`), a `WindowOskPort.Hide` bieżącego pokazania przekazuje schowanie do WindowManagera synchronicznie w wątku wołającego, więc `[HideOsk, ShowShell]` z jednego kroku wykonuje się w tej kolejności także, gdy wątek UI jest zajęty (`WindowManagerQueueTests`, `CommandRouterTests`). `Show` poprzedzony `Hide` tego samego `showId` jest pomijany (`oskShowSkipped`). Zostaje pomiar widoczności `Thread.Sleep` do 200 ms na wspólnym wątku `window-manager` (część z tytułu wpisu).
Update 2026-11-14 (auto), budowa 8.8 [ticket 8.8], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): kolejność `HideOsk` względem komend okiennych zamknięta (jedna kolejka FIFO WindowManagera, `Hide` portu synchroniczny; testy na prawdziwym `Win32WindowManagerPort` w `OskWindowHarnessTests`: `oskWindowHidden` przed `ShowShell`). Do sweepu 8.11 przechodzi tylko pomiar widoczności w `OskWindowExecutor.Show` (`Thread.Sleep`, limit liczony `Stopwatchem`), bo to refaktor wykonawcy, a nie zamykanie.
Update 2026-11-14 (auto), budowa 8.11 [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): `OskWindowExecutor.Show` czeka na widoczność okna najwyżej 200 ms liczone `Stopwatchem` (pętla `VisiblePolls` zostaje jako limit pomocniczy, komentarz poprawiony); test `Show_stops_polling_after_200_ms_of_the_clock_even_when_each_sleep_overshoots_its_interval` w `OskWindowExecutorTests`, istniejące testy pokrywają widoczność po kilku odpytaniach i brak widoczności (`warn`). Przeniesienie pomiaru poza wątek WindowManagera odrzucone (większa zmiana); test kolejności był zamknięty w 8.8.
Update 2026-11-14 (auto), niezależny przegląd 8.11 (Review 8.11) [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): krótszy limit zmienia zachowanie produktu (pokaz widoczny po 200–625 ms zamyka teraz klawiaturę przez `OskShowFailed`); limit zostaje, obserwacja i ewentualna decyzja AD-9 w DW-257.
resolution: budowa 8.11 [ticket 8.11, 2026-11-14 (auto)]: limit 200 ms przez `Stopwatch` w `OskWindowExecutor.Show` z testem w `OskWindowExecutorTests`; przeniesienie pomiaru poza wątek WindowManagera odrzucone jako większa zmiana.

### DW-232: Okno OSK ma `Cursor="None"`, a AD-8 chce widocznego wskaźnika nad OSK przy użyciu myszy.
origin: przegląd budowy 8.4 (2026-11-13 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.App/Shell/OskWindow.xaml (`Cursor="None"`)
source_spec: `epic-osk/tickets/story-tracer-osk-nad-wyszukiwarka-netflixa-wpisuje-litery-d-padem-plan.md`
severity: low
reason: Okno skopiowało `Cursor="None"` z `ShellWindow`, więc wskaźnik znika nad panelem. W 8.4 klik w panelu jest poza zakresem (nic nie wpisuje), ale od 8.6 kursor ma przenosić fokus na klawisz pod sobą i musi być widoczny.
owner: epic-osk, wpis 8.6 (fokus pod kursorem)
status: done 2026-11-14
Update 2026-11-14 (auto), budowa 8.6 [ticket 8.6], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte: `Cursor="None"` usunięty z `OskWindow.xaml`, wskaźnik jest widoczny nad panelem; test źródeł pilnuje braku `Cursor`.

### DW-233: Nieudane pokazanie okna OSK w WindowManagerze (`WindowNotFound`, `Unexpected`, `notVisible`) nie wraca do portu ani do Orchestratora; panel zostaje otwarty i wpisuje znaki.
origin: przegląd 8.4 (Review 8.4, 2026-11-13 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.App/Platform/Window/OskWindowExecutor.cs (`Show`); src/MediaStation.App/Platform/Window/WindowOskPort.cs (`OnShow`); src/MediaStation.App/Platform/Window/Win32WindowManagerPort.cs (`EnqueueOsk`)
source_spec: `epic-osk/tickets/story-tracer-osk-nad-wyszukiwarka-netflixa-wpisuje-litery-d-padem-plan.md`
severity: medium
reason: Wynik pokazania trafia tylko do wpisu `oskWindowShown`. Gdy okno się nie pokaże (zniszczony uchwyt, martwy wątek WindowManagera, okno niewidoczne po limicie pomiaru), panel portu jest otwarty, tryb wejścia to `osk`, a OK na klawiszu wpisuje literę do pola strony bez widocznej klawiatury. Przegląd 8.4 naprawił tylko wyjątek z `Reposition`/`Present` (port prosi wtedy o zamknięcie `OskCloseRequested(Back)`); porażka po stronie WindowManagera wymaga kanału zwrotnego (callback albo Event do pętli) i decyzji, co Orchestrator robi z nieudanym pokazaniem.
owner: epic-osk (wpis 8.8 albo osobny wpis odporności OSK)
status: done 2026-11-14
Update 2026-11-14 (auto), budowa 8.8 [ticket 8.8], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte. `IOskWindowVisibility.OskShowFailed(showId)` jest zgłaszane z wątku WindowManagera po nieudanym `Show` (`WindowNotFound`, `Unexpected`, `notVisible`, port martwy albo niewystartowany); `WindowOskPort` loguje `warn oskShowFailed {showId, closed}`, uznaje pokazanie za nieużywalne i wysyła `OskCloseRequested(showId, Back)`, chyba że jest już zamknięte (`WindowOskPortTests`).

### DW-234: Okno OSK jest widocznym oknem najwyższego poziomu bez właściciela od `Show()` przy starcie do pierwszego `SW_HIDE` WindowManagera i nie odmawia `WM_CLOSE`.
origin: przegląd 8.4 (Review 8.4, 2026-11-13 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.App/CompositionRoot.cs (`oskWindow.Show()`, `windowManager.HideOsk(oskHwnd, 0)`); src/MediaStation.App/Shell/OskWindow.xaml.cs (brak `OnClosing`)
source_spec: `epic-osk/tickets/story-tracer-osk-nad-wyszukiwarka-netflixa-wpisuje-litery-d-padem-plan.md`
severity: low
reason: `Process.MainWindowHandle` bierze pierwsze widoczne okno bez właściciela w kolejności Z i nie pomija `WS_EX_TOOLWINDOW`, więc kontrola, która czyta go przy starcie (`tools/check-netflix-pause.ps1`: uchwyt shella i `$msWindow` dla `Send-Wake`) albo woła `CloseMainWindow()`, może trafić w okno OSK; `WM_CLOSE` zniszczy je, a kolejne pokazania dadzą `WindowNotFound` (DW-233). W przebiegach 8.4 tego nie widać (`shellOnTop` zielone, okno zaparkowane poza ekranem). Naprawa: `OnClosing` z `Cancel` poza zamykaniem aplikacji; kontrole biorą uchwyt shella z wpisu `managedShell` (jak `Get-ShellHandle`), a nie z `MainWindowHandle`. Pokazanie przy starcie jest wyjątkiem R4 zapisanym w AD-9, więc jego zmiana należy do AD.
owner: architecture (Winston)
status: open
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `architecture (Winston)` (był: epic-osk; kontrole przy okazji zmiany `check-netflix-pause.ps1`); Winston: rozstrzygnięcie w AD-8, AD-9, AD-13 albo AD-14; zapis właściciela przy zamknięciu epic-osk, bez edycji architektury.

### DW-235: Utworzenie okna OSK w `StartRun` nie ma osłony ani zapasowego portu: wyjątek XAML, zasobu albo fontu zatrzymuje start aplikacji po pokazaniu shella.
origin: przegląd 8.4 (Review 8.4, 2026-11-13 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.App/CompositionRoot.cs (`new OskWindow(log)`, `CreateHandle()`, `Show()`)
source_spec: `epic-osk/tickets/story-tracer-osk-nad-wyszukiwarka-netflixa-wpisuje-litery-d-padem-plan.md`
severity: low
reason: `LogOskPort` przeniesiono do testów, więc w `src` nie ma portu bez okna. Błąd samej klawiatury (np. pakowanie fontu) daje shell bez pętli Orchestratora, bez uruchamiania aplikacji i bez wejścia. Naprawa: `try/catch` wokół utworzenia okna, wpis `oskWindowCreateFailed`, port tylko z logiem i `OskHwnd = 0`. Dziś ryzyko pokrywają testy kompozycji i każdy żywy start (font i XAML są w paczce).
owner: epic-deploy-resilience
status: done 2026-11-26
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-deploy-resilience` (był: epic-osk (odporność startu)); odporność, kontrole `tools/check-*` i testy bez Win32 przy okazji kolejnej zmiany; przegląd kontroli OSK i Netflixa.
resolution: budowa 11.16 [ticket 11.16, 2026-11-26 (auto)]: `OskWindowStartup.Create` w `StartRun` obejmuje utworzenie okna, uchwyt i jedyny `Show()` (etapy `create`, `handle`, `show`); porażka to jeden `error` `oskWindowCreateFailed {stage}`, okno zamknięte best-effort, `OskHwnd` zostaje 0, bez `HideOsk`, a start idzie dalej (pętla, hosty, router, InputHub). Port bez okna (`WindowlessOskPort`) zamyka każde pokazanie: `warn oskShowFailed {showId, closed: false}` i jedno `OskCloseRequested(showId, Back)`, więc tryb `osk` nie zostaje otwarty nad brakiem panelu. Bez wstrzykiwania błędu do produktu: gałąź sprawdzają testy (`OskWindowStartupTests`, `WindowlessOskPortTests` z prawdziwym Orchestratorem, `CompositionRootStartupOrderTests`, `OskWindowSourceTests`). AD-9 nie mówi o porcie bez okna (DW-335).
Update 2026-11-26 (auto), budowa 11.16 [ticket 11.16], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte.

### DW-236: Rozmieszczenie i zaokrąglenie okna OSK liczy się z ekranu głównego przy DPI okna w chwili `Reposition`, a nie z monitora shella; wynik `SetWindowRgn` nie jest sprawdzany.
origin: przegląd 8.4 (Review 8.4, 2026-11-13 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.App/Shell/OskWindow.xaml.cs (`Reposition`, `SystemParameters.PrimaryScreenWidth/Height`); src/MediaStation.App/Platform/Window/OskWindowChrome.cs (`RoundCorners`)
source_spec: `epic-osk/tickets/story-tracer-osk-nad-wyszukiwarka-netflixa-wpisuje-litery-d-padem-plan.md`
severity: low
reason: Przy telewizorze, który nie jest ekranem głównym, albo przy mieszanym DPI panel może otworzyć się na złym ekranie albo w złej skali, a region rogów może mieć zły rozmiar przy pierwszym pokazaniu po zmianie monitora (DPI czytane na oknie zaparkowanym poza ekranem). Gdy `SetWindowRgn` zwróci 0, system nie przejmuje regionu i uchwyt GDI przecieka (raz na pokazanie). Na UM760 z jednym ekranem nie dotyczy; odbiór epiki pokaże panel na telewizorze.
owner: epic-deploy-resilience
status: done 2026-11-26
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-deploy-resilience` (był: epic-osk (konfiguracja wielu ekranów, jeśli wejdzie do zakresu)); odporność, kontrole `tools/check-*` i testy bez Win32 przy okazji kolejnej zmiany; przegląd kontroli OSK i Netflixa.
resolution: budowa 11.16 [ticket 11.16, 2026-11-26 (auto)]: okno liczy położenie z monitora okna shella (`Win32MonitorLookup.MonitorOf`: `rcMonitor` dzielony przez `GetDpiForWindow / 96`, na wątku UI, bez zmiany kontekstu DPI) przez szew `OskWindow.ShellMonitor` i `OskPlacement.OnMonitor`; region liczy `OskPlacement.RegionPx` w skali tego monitora, nie okna zaparkowanego poza ekranem. `OskWindowRegion.Apply` sprawdza wynik: `CreateRoundRectRgn` = 0 daje `warn oskWindowRegionFailed {step: create}`, `SetWindowRgn` = 0 zwalnia uchwyt (`DeleteObject`) i daje `{step: set, released}`. Monitor nieznany: ekran główny i jeden `warn oskMonitorUnavailable` na przejście. Testy: `OskPlacementTests`, `OskWindowRegionTests`, `OskWindowPlacementTests` (prawdziwe okno WPF z fake'owym monitorem). Drugi ekran (telewizor) i mieszane DPI tylko na fake'ach: jeden ekran na bieżącej maszynie, reszta w zbiorczym odbiorze UM760.
Update 2026-11-26 (auto), budowa 11.16 [ticket 11.16], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte.

### DW-237: `Input.insertText` nie ma terminu, a litera z kolejki OSK może dojść do strony po `osk{active:false}`.
origin: przegląd 8.4 (Review 8.4, 2026-11-13 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.App/Hosts/Browser/BrowserHost.TextSink.cs (`InsertTextAsync`); src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs (`OnOskAction` przy Home); src/MediaStation.App/Platform/Window/WindowOskPort.cs (`Type`)
source_spec: `epic-osk/tickets/story-tracer-osk-nad-wyszukiwarka-netflixa-wpisuje-litery-d-padem-plan.md`
severity: low
reason: Przy zawieszonym rendererze `cdp.SendAsync` bez tokenu czeka do końca sesji, więc znak przepada bez `warn`, a oczekujące wywołania się mnożą. Osobno: OK na literze tuż przed Home stoi w kolejce portu OSK (wątek UI), a `SendPageOsk(false)` idzie od razu do hosta, więc `Input.insertText` może przyjść po `osk{false}` i `blur`, do innego elementu albo strony w tle. Naprawa: termin (np. 2 s) i `textInsertDropped {reason: timeout}`; litery porzucane w `Type`, gdy port ma już w kolejce `HideOsk` tego `showId`, albo `SendPageOsk` przez tę samą kolejkę.
owner: epic-osk, wpisy 8.5-8.8 (pisanie i zamykanie)
status: done 2026-11-14
Update 2026-11-14 (auto), budowa 8.8 [ticket 8.8], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte. `Input.insertText` i para „Usuń” mają termin 2 s na `TimeProvider` hosta: po nim czekanie na odpowiedź jest anulowane, a znak zapisany jako niepotwierdzony (`warn textInsertDropped {appId, reason: timeout}`; ramka CDP mogła już zostać zapisana, inne przerwania zostają `sendFailed`), a Action, klik, znak i „Usuń” z kolejki portu dla zamkniętego `showId` są porzucane (`oskActionDropped reason: closed`), więc litera po `HideOsk` nie trafia do `TextSink` (`BrowserHostTests.Osk`, `WindowOskPortTests`).

### DW-238: Kontrola D-pada sprawdza późny autofokus Netflixa (R1) tylko w 11h i 13c; spóźniony `oskOpened` w innym kroku przejmuje strzałki albo Back.
origin: przegląd 8.4 (Review 8.4, 2026-11-13 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: tools/check-netflix-dpad/steps-11-search.ps1 (`Walk-RingToField` po `Close-OskByBack`, gałąź świeżego wyszukiwania); tools/check-netflix-dpad/steps-12-13-errors-back.ps1 (jedno `Get-OskOpen` po 1,5 s)
source_spec: `epic-osk/tickets/story-tracer-osk-nad-wyszukiwarka-netflixa-wpisuje-litery-d-padem-plan.md`
severity: low
reason: Gdy autofokus pola przyjdzie po migawce kontroli, OSK otwiera się po wybraniu gałęzi „zamknięta”, a następna strzałka albo Back trafia do panelu; kontrola rzuca wtedy „ring did not reach the field” albo `Press-Back -Handled` pada bez wady produktu (czerwony szum). Naprawa w kontroli: przed każdym przejściem sprawdzić `Get-OskOpen` i zamknąć przez `Close-OskByBack`, albo czekać, aż liczba `oskOpened` będzie stała przez 1 s. Przebiegi 8.4 tego nie pokazały.
owner: epic-deploy-resilience
status: done 2026-11-26
resolution: poprawione: `Wait-OskSettled` (`tools/check-netflix-dpad/steps-11-search.ps1`) czeka, aż `oskOpened` i `oskClosed` stoją bez zmiany 1 s, zapisuje notę `late autofocus` i zamyka otwartą OSK przez Back (najwyżej 3 razy); stoi przed każdym przejściem ringu do pola (`Walk-RingToField`), w miejscu odczytów 11h i 13c, przed strzałkami i przed Back w 13c. Przypadki `-SelfTest` `dw238-*` w `tools/check-dpad-title-steps.ps1` (`Get-OskSettleDecision`: późne otwarcie czeka, cisza z otwartą daje `settled open`, zamknięcie zaczyna ciszę od nowa) [ticket 11.17, 2026-11-26 (auto)]
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-deploy-resilience` (był: kontrole epic-osk (przy następnej zmianie kroku 11 albo 13)); odporność, kontrole `tools/check-*` i testy bez Win32 przy okazji kolejnej zmiany; przegląd kontroli OSK i Netflixa.
Update 2026-11-26 (auto), budowa 11.17 [ticket 11.17], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte; przebieg na żywo w etapie E2E.

### DW-239: Rząd wariantów w DESIGN.md ma `background: surface-2`, a mockup i okno nie rysują tła rzędu, tylko klawisze `surface-2` i separator `line`.
origin: budowa 8.5 (Build 8.5, 2026-11-14 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: _bmad-output/initiative-mediastation-mvp/ux-mediastation/DESIGN.md (`components.osk-variants-row.background`); src/MediaStation.App/Shell/OskResources.xaml
source_spec: `epic-osk/tickets/story-peny-panel-osk-usun-spacja-123-i-polskie-warianty-z-long-ok-plan.md`
severity: low
reason: Token `osk-variants-row.background` nie ma odpowiednika w mockupie `key-netflix-search-osk.html` (rząd jest bez tła, a klucz źródłowy ma kolor `line`). Budowa poszła za mockupem i planem (okno bez tła rzędu); klawisze wariantów mają `surface-2` jako `osk-key`, więc rząd na panelu `surface` wygląda jak w mockupie. Naprawa: UX poprawia token (usuwa `background` albo mockup dostaje tło) i test tokenów to pilnuje.
owner: ux (Sally)
status: open
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `ux (Sally)` (był: UX (Sally), przy następnej zmianie DESIGN.md); Sally: EXPERIENCE albo DESIGN; zapis właściciela przy zamknięciu epic-osk, bez edycji UX.

### DW-240: Rząd wariantów zmienia wysokość okna OSK, a klawisze wariantów mają wiersz `-1` poza `Rows`; wpis 8.6 (kursor) musi to uwzględnić.
origin: budowa 8.5 (Build 8.5, 2026-11-14 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.App/Shell/OskWindow.xaml.cs (`ShowVariants`, `Reposition`); src/MediaStation.App/Shell/OskPanelModel.cs (`OskPanelModel.VariantsRow`, `OskView.Variants`); wpis 8.6 (`clipHwnd`, fokus pod kursorem)
source_spec: `epic-osk/tickets/story-peny-panel-osk-usun-spacja-123-i-polskie-warianty-z-long-ok-plan.md`
severity: medium
reason: Przy otwartym rzędzie okno jest wyższe o 86 px sceny i rośnie w górę od tej samej dolnej krawędzi, więc prostokąt `GetWindowRect` zmienia się przy long OK i przy zamknięciu rzędu (AD-9, „Układ panelu [ticket 8.5]”). Ograniczenie kursora (`ClipCursor`) z 8.6 musi przeliczać prostokąt po tej zmianie (granica okna ma równać się widocznemu panelowi), a trafianie kursorem w klawisz musi znać klawisze wariantów (`OskView.Variants`, wiersz `OskPanelModel.VariantsRow`), a nie tylko `RowsOf(layer)`. Wpis 8.5 niczego tu nie przelicza: kursor w 8.5 nie przenosi fokusu.
owner: epic-osk, wpis 8.6
status: done 2026-11-14
Update 2026-11-14 (auto), budowa 8.6 [ticket 8.6], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte: clip liczy się od nowa przy każdym zdarzeniu myszy i klawiszu, więc prostokąt idzie za oknem po otwarciu i zamknięciu rzędu wariantów (test `A_resized_window_gets_a_new_clip_for_the_variants_row`); hit-test okna zwraca także klawisze wariantów, a model (`OskPanelModel.CanPoint`, `PointAt`, `Click`) przy otwartym rzędzie przyjmuje tylko je: ruch nad innymi klawiszami nic nie robi, a klik w inny klawisz zamyka rząd bez wstawiania (decyzja (auto) planu 8.6).

### DW-241: Przytrzymanie OK na „Usuń” kasuje jeden znak, bo `OskPanelModel` bierze OK tylko w fazie `press` (`repeat` nic nie robi).
origin: przegląd budowy 8.5 (Blind Hunter i Edge Case Hunter, Build 8.5, 2026-11-14 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.App/Shell/OskPanelModel.cs (`Apply`, gałąź `ActionKind.Ok`)
source_spec: `epic-osk/tickets/story-peny-panel-osk-usun-spacja-123-i-polskie-warianty-z-long-ok-plan.md`
severity: low
reason: Strzałki w OSK mają `repeat`, a „Usuń” wymaga jednego wciśnięcia na znak, więc wyczyszczenie długiego zapytania to wiele naciśnięć. EXPERIENCE (OSK 2–4) i wpis 8.5 nie przewidują powtarzania, a wpis 8.5 trzyma się `press` (litera nie może się powtarzać przy przytrzymaniu: long OK otwiera rząd wariantów). Rozstrzygnięcie UX: czy OK `repeat` na „Usuń” (i tylko na nim) kasuje dalej; wtedy `Apply` dostaje gałąź `Ok` + `Repeat` + `Delete`, a test pilnuje, że `repeat` na literze dalej nic nie wpisuje.
owner: ux (Sally)
status: open
Update 2026-11-14 (auto), budowa 8.11 [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): odrzucone w sweepie: decyzja UX (powtarzanie na „Usuń”) zmienia zachowanie. Zostaje `open`, nowy właściciel: odbiór epiki na UM760 / UX (Sally).
Update (2026-11-15 (auto), [ticket 8.16], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): zbudowane według decyzji Winstona (AD-8, „Przytrzymanie w `osk`”): OK trzymane w `osk` po `long` dostaje `repeat` co `timing.repeatIntervalMs` z siatki `InputHolds` (klawiatura i pad), Orchestrator przekazuje je tylko w `osk`, a `OskPanelModel` na „Usuń” kasuje jeden znak na `long` i po jednym na każdy `repeat`, dopóki fokus się nie zmieni. Dowód: `dotnet test` (siatka, Orchestrator, model) i krok 4c `tools/check-osk-netflix.ps1` (`ok-hold-delete`). Wpis zostaje `open` do odbioru epiki na UM760 (S27 (c), R15).
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `ux (Sally)` (był: odbiór epiki na UM760 / UX (Sally)); Sally: EXPERIENCE albo DESIGN; zapis właściciela przy zamknięciu epic-osk, bez edycji UX.

### DW-242: Kursor w OSK klika klawisz na zwolnieniu lewego przycisku, ale nie otwiera rzędu wariantów (długi klik), a prawy przycisk i kółko w panelu nic nie robią.
origin: budowa 8.6 (Build 8.6, 2026-11-14 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.App/Shell/OskWindow.xaml.cs (`RaisePointer`); src/MediaStation.App/Shell/OskPanelController.cs (`Pointer`); src/MediaStation.App/Shell/OskPanelModel.cs (`Click`)
source_spec: `epic-osk/tickets/story-kursor-w-osk-ograniczenie-do-okna-fokus-pod-kursorem-i-odpor-plan.md` (Design Notes, „Poza zakresem”)
severity: low
reason: Plan 8.6 daje myszy ruch (fokus) i klik (litera, „Usuń”, „Spacja”, „123”/„abc”, „Gotowe”, wariant), ale polskie litery otwiera tylko long OK pilota; kursorem nie da się otworzyć rzędu wariantów, więc polski znak z samej myszy wymaga przełączenia na D-pad. EXPERIENCE (OSK 4) opisuje rząd wariantów dla long OK, nie dla myszy. Rozstrzygnięcie UX: czy przytrzymanie lewego przycisku na literze z wariantami (próg `longPressMs`) otwiera rząd, a prawy przycisk albo kółko coś robią; wtedy kontroler dostaje zegar przytrzymania, a `Click` rozróżnia krótki od długiego.
owner: ux (Sally)
status: open
Update (2026-11-15 (auto), [ticket 8.16], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): długi klik lewego przycisku zbudowany (AD-8, „Przytrzymanie w `osk`”; AD-9, „Kursor w panelu”): przycisk trzymany ponad `timing.longPressMs` nad literą z wariantami otwiera rząd z fokusem na pierwszym wariancie (bez litery bazowej), a zwolnienie po progu nie jest klikiem. Prawy przycisk i kółko zostają otwarte w tym wpisie. Dowód: `dotnet test` (kontroler, port) i krok 4.7 `tools/check-osk-netflix.ps1` (`cursor-long-click`). Wpis zostaje `open` do odbioru epiki na UM760 (S27 (b)).
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `ux (Sally)` (był: UX (Sally) przy następnej zmianie EXPERIENCE; odbiór epiki na UM760 pokaże, czy brak jest odczuwalny); Sally: EXPERIENCE albo DESIGN; zapis właściciela przy zamknięciu epic-osk, bez edycji UX.

### DW-243: Zwolnienie clipu przy obcym oknie na wierzchu (Alt+Tab, UAC) nie ma żywego dowodu, tylko testy jednostkowe `ClipCursorGate`.
origin: budowa 8.6 (Build 8.6, 2026-11-14 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: tools/check-osk-netflix.ps1 (krok 4); src/MediaStation.App/Platform/Input/ClipCursorGate.cs (`Apply`, gałąź `isManaged`)
source_spec: `epic-osk/tickets/story-kursor-w-osk-ograniczenie-do-okna-fokus-pod-kursorem-i-odpor-plan.md`
severity: low
reason: Kontrola nie przenosi foreground na obce okno, bo dezaktywacja Edge daje na stronie `blur` pola, który driver zgłasza jako `textFocus{active:false}` i psuje stan kolejnych kroków (zamknięcie przy utracie pola to 8.8, DW-227). Zwolnienie clipu przy obcym foreground pokrywają `ClipCursorGateTests` (clip zwolniony bez zmiany `mode`, powrót zakłada go od nowa) i sonda `IForegroundProbe` z `foregroundGate` w logu; brakuje dowodu na prawdziwym Alt+Tab. Odbiór epiki na UM760 (Alt+Tab z otwartą OSK i ruch myszą po obcym oknie) albo krok kontroli po wpisie 8.8, gdy `textFocus{false}` ma zdefiniowany skutek.
owner: epic-osk, odbiór na UM760 albo wpis 8.8
status: done 2026-11-14
Update 2026-11-14 (auto), budowa 8.8 [ticket 8.8], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte żywym dowodem. `tools/check-osk-netflix.ps1`, krok 6c: z pulpitem (`GetShellWindow`) na wierzchu i otwartą OSK `GetClipCursor` to cały ekran (clip zwolniony, `foreign-window-clip stillConfined: false`), a po powrocie Edge i ruchu kursora clip znów równa się oknu OSK (`confinedAgain: true`). Ruch kursora wywołuje bramkę, bo bramka działa na zdarzeniach wskaźnika. Prawdziwy Alt+Tab daje ten sam skutek co obce okno na wierzchu (`ClipCursorGateTests`).

### DW-244: Adapter hooka myszy (`PointerInput`, `InputHub.MouseHookCallback`) nie ma testu bez Win32: kolejność odczytu clipu systemu i przeliczenia clipu, jeden odczyt routingu na zdarzenie, kontekst DPI szwów i wiązanie sondy foreground.
origin: niezależny przegląd 8.6 (Review 8.6, 2026-11-14 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.App/Platform/Input/InputHub.cs (`MouseHookCallback`); src/MediaStation.App/Platform/Input/PointerInput.cs (`PointerStrokeOf`, `SyncClip`, `MeasureClipWindow`, `ReadSystemClip`, `ApplyClipCursor`, `IsForegroundManaged`); tools/check-osk-netflix.ps1 (krok 4)
source_spec: `epic-osk/tickets/story-kursor-w-osk-ograniczenie-do-okna-fokus-pod-kursorem-i-odpor-plan.md` (Independent review)
severity: low
reason: Punkt lądowania (DW-220) jest poprawny tylko dlatego, że `PointerStrokeOf` czyta `GetClipCursor` przed `SyncClip`; zamiana tych dwóch linii w `MouseHookCallback` przeszłaby wszystkie testy (`PointerLandingTests` i `PointerPolicyTests` dostają clip systemu jako stałą), a klik naprawdę poza oknem przy clipie zdjętym przez inny proces przestałby być połykany. To samo zdarzenie czyta `_routing.Current` trzy razy (`StrokeFor`, `ClipCursorGate.Apply`, `InputPolicy.OnPointer`), więc na przejściu trybu mogą się rozjechać (wyścig rzędu mikrosekund, skutek: klik na krawędzi oceniany z surowego `pt`). Nic nie sprawdza, że `GetWindowRect`, `GetClipCursor` i `ClipCursor` idą w `PerMonitorDpiScope` (na UM760 przy jednym ekranie przestrzenie się pokrywają), ani że `PointerInput` dostaje prawdziwą sondę foreground (parametr nadal `IForegroundProbe?`, kalibracja podaje `null` jawnie). Kontrola na żywo nie wysyła wstrzykniętego ruchu absolutnego poza clip razem z `LEFTDOWN`, czyli przypadku, dla którego istnieje punkt lądowania, a ścieżka fizycznej myszy i żyroskopu jest tylko w odbiorze epiki. Naprawa: sekwencja zdarzenia (stroke → `SyncClip` → `OnPointer`) jako metoda `PointerInput` ze szwami bez Win32 i jednym odczytem routingu, test w App.Tests (porządek, zdjęty clip połknięty, obcy foreground zwalnia clip), test kontekstu DPI szwu przy skali innej niż 96 DPI, krok kontroli z ruchem i wciśnięciem w jednym wstrzyknięciu.
owner: initiative-headless-tests
status: open
Update 2026-11-14 (auto), budowa 8.11 [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): `PointerInput.Process(...)` bierze skalary zamiast `MSLLHOOKSTRUCT`, czyta wiersz routingu raz na zdarzenie (przeciążenie `SyncClip(InputRouting)`; `PointerStrokeOf` nadal czyta clip systemu przed przeliczeniem, co daje punkt lądowania z DW-220) i ma opcjonalne szwy w konstruktorze (`measure`, `readSystemClip`, `apply`, `isManaged`); `MouseHookCallback` woła `Process`. Testy `PointerInputTests` w `MediaStation.App.Tests`: klik poza oknem po zdjęciu clipu przez inny proces (odczyt clipu systemu przed `SyncClip`, klik połknięty), klik w oknie, jeden odczyt routingu na zdarzenie, obcy foreground zwalnia clip bez połknięcia zdarzenia, komunikat poza zbiorem hooka, mapowanie pól. Granica: kontekst DPI szwu ze skalą ≠ 96 nie da się wstrzyknąć z testu (domyślne szwy wchodzą w `PerMonitorDpiScope` same; sam zakres sprawdza `PerMonitorDpiScopeTests`), więc ta część zostaje przy odbiorze epiki na UM760. Trzeci odczyt routingu w `InputPolicy.OnPointer` zostaje (zmiana `IInputTarget` poza zakresem).
Update 2026-11-14 (auto), przegląd 8.11 (Build 8.11) [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): wpis zostaje otwarty z zawężonym zakresem, bo z naprawy nie zrobiono trzech części: (1) test kontekstu DPI szwu przy skali ≠ 96 (nie do wstrzyknięcia z testu; odbiór epiki na UM760), (2) prawdziwa sonda foreground dla `PointerInput` (parametr nadal `IForegroundProbe?`, kalibracja podaje `null` jawnie), (3) krok `tools/check-osk-netflix.ps1` z ruchem absolutnym poza clip i `LEFTDOWN` w jednym wstrzyknięciu. Zamknięta jest sekwencja zdarzenia (`PointerInput.Process`, jeden odczyt routingu, testy kolejności, zdjętego clipu i obcego foreground). Właściciel: odbiór epiki na UM760 albo następna zmiana `Platform/Input`.
Update 2026-11-14 (auto), niezależny przegląd 8.11 (Review 8.11) [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): mapowanie pól `MSLLHOOKSTRUCT` na zdarzenie przeszło z `InputHub` (nietestowany) do przeciążenia `PointerInput.Process(uint, in MSLLHOOKSTRUCT)`; `InputHub.MouseHookCallback` woła je ze strukturą. Test `Every_field_of_the_hook_struct_maps_to_its_own_place_in_the_stroke` (`PointerInputTests`) buduje strukturę z inną wartością w każdym polu (`pt`, `mouseData` dla kółka i obu XButton, `flags` z `LLMHF_INJECTED`, `time`, `dwExtraInfo`), więc zamiana dwóch pól nie przejdzie. Zakres otwarty bez zmian (punkty 1-3 wyżej).
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-deploy-resilience` (był: epic-osk, wpis 8.11 (sweep) albo następna zmiana `Platform/Input`); odporność, kontrole `tools/check-*` i testy bez Win32 przy okazji kolejnej zmiany; przegląd kontroli OSK i Netflixa.
Update 2026-11-26 (auto), budowa 11.15 [ticket 11.15], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte punkty (1) i (2): każdy szew `PointerInput` (wstrzyknięty albo domyślny) idzie w `PerMonitorDpiScope` (opakowanie w konstruktorze; test sprawdza kontekst per-monitor v2 i powrót wątku do poprzedniego), a parametr `foreground` jest niepusty (kalibracja podaje `AlwaysManagedForeground.Instance`); `InputHub.DeliverMouseHook` jest szwem, a test wiąże sondę huba z sondą wskaźnika (`InputHubPointerProbeTests`). Kolejność odczytu clipu i jeden odczyt routingu miały testy od 8.11. Zostaje otwarty punkt (3): krok kontroli z ruchem absolutnym poza clip i `LEFTDOWN` w jednym wstrzyknięciu (`tools/check-osk-netflix.ps1`). Test przy skali ≠ 96 zostaje przy odbiorze UM760: kontekst DPI jest stanem wątku i sprawdza go test, ale skala monitora nie da się wstrzyknąć.
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-deploy-resilience); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-245: Fokus OSK idzie za każdym ruchem kursora o 1 px nad klawiszem, więc drżenie żyroskopu przy nawigacji D-padem może cofać fokus na klawisz pod uwięzionym kursorem.
origin: niezależny przegląd 8.6 (Review 8.6, 2026-11-14 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.App/Shell/OskPanelController.cs (`Pointer`, gałąź `Move`)
source_spec: `epic-osk/tickets/story-kursor-w-osk-ograniczenie-do-okna-fokus-pod-kursorem-i-odpor-plan.md` (Independent review)
severity: low
reason: AD-9 „Wskaźnik” i wpis 8.6 mówią: fokus przenosi komunikat z pozycją inną niż poprzednia. Clip trzyma kursor nad panelem przez cały pokaz, więc pilot z żyroskopem (air mouse) bez martwej strefy, trzymany w ręce przy nawigacji strzałkami, może przy każdym drgnięciu przenosić fokus z powrotem na klawisz pod kursorem, a OK wpisuje wtedy nie ten klawisz. Kontrola używa ruchu wstrzykniętego i tego nie widzi. Rozstrzygnięcie UX: zostawić regułę, przenosić fokus tylko przy zmianie klawisza pod kursorem, albo dodać martwą strefę od miejsca ostatniego przeniesienia; to zmiana reguły AD-9, więc idzie przez UX i architekturę, nie przez przegląd.
owner: ux (Sally)
status: open
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `ux (Sally)` (był: odbiór epiki na UM760 (pilot z żyroskopem, D-pad przy kursorze nad panelem), potem UX (Sally) i Winston); Sally: EXPERIENCE albo DESIGN; zapis właściciela przy zamknięciu epic-osk, bez edycji UX.

### DW-246: Panel OSK pamięta wciśnięty klawisz (`_pressed`), dopóki zwolnienie nie dotrze do okna, więc samo zwolnienie nad tym klawiszem po wyjściu kursora poza okno może zostać policzone jako klik.
origin: niezależny przegląd 8.6 (Review 8.6, 2026-11-14 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.App/Shell/OskPanelController.cs (`Pointer`, `_pressed`); src/MediaStation.App/Shell/OskWindow.xaml.cs (`RaisePointer`)
source_spec: `epic-osk/tickets/story-kursor-w-osk-ograniczenie-do-okna-fokus-pod-kursorem-i-odpor-plan.md` (Independent review)
severity: low
reason: `_pressed` czyści tylko zwolnienie w oknie, `Show` i `Hide`. Gdy przycisk wciśnięty na klawiszu A zostaje zwolniony poza oknem (clip zwolniony przez obcy foreground w trakcie kliku), a potem inny gest kończy się zwolnieniem nad A bez nowego wciśnięcia w oknie, kontroler zatwierdza A. Ścieżka wymaga zmiany foreground w środku kliku i przeciągnięcia z powrotem nad ten sam klawisz, więc jest mało prawdopodobna; naprawa: `Move` z `e.LeftButton == Released` czyści `_pressed` albo `MouseLeave` daje rodzaj `Cancel`, z testem kontrolera.
owner: epic-deploy-resilience
status: done 2026-11-26
Update 2026-11-14 (auto), budowa 8.11 [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): odrzucone w sweepie: poprawka `_pressed` zmienia semantykę kliku (bug, nie porządek). Zostaje `open`, nowy właściciel: następna epika (`Shell/Osk`).
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-deploy-resilience` (był: następna epika (`Shell/Osk`)); odporność, kontrole `tools/check-*` i testy bez Win32 przy okazji kolejnej zmiany; przegląd kontroli OSK i Netflixa.
resolution: budowa 11.16 [ticket 11.16, 2026-11-26 (auto)]: `OskPointerEvent` niesie `LeftButtonDown` (WPF `e.LeftButton == Pressed`), a `OskPanelController.Pointer` przy `Move` z puszczonym przyciskiem czyści `_pressed`, `_hold` i `_clickSpent`, więc samo zwolnienie nad klawiszem po wyjściu kursora poza okno nie jest klikiem. Klik z ruchem przy wciśniętym przycisku i długi klik jak dotąd. Testy: `OskPointerTests` (trzy wiersze macierzy). Kroki 4, 4.6 i 4.7 `tools/check-osk-netflix.ps1` łapią regresję kliku (etap E2E).
Update 2026-11-26 (auto), budowa 11.16 [ticket 11.16], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte.

### DW-247: Kilka osobnych `SendInput` Unicode wysłanych bez przerwy gubi albo podmienia znaki w Notatniku Windows 11, a `ForegroundTextSink` wysyła pozycje kolejki jedna po drugiej bez odstępu.
origin: budowa 8.7 (2026-11-14 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.App/Platform/Input/ForegroundTextSink.cs (`Run`, `Send`); src/MediaStation.App/Platform/Input/KeyInjector.cs (`TrySendUnicode`)
source_spec: `epic-osk/tickets/story-textsink-foreground-wpisuje-znaki-do-okna-na-pierwszym-plani-plan.md`
severity: low
reason: Pomiar na Notatniku (pakietowy, `RichEditD2DPT`): 10 liter wysłanych 10 osobnymi wywołaniami `TrySendUnicode` bez przerwy daje w kontrolce jedną literę (pierwszą), a z hookiem `WH_KEYBOARD_LL` procesu testu w jednym przebiegu same ostatnie; przy przerwie od 2 ms (2, 5, 10, 20, 40 ms) dochodzą wszystkie. Wiele znaków w jednym wywołaniu (cztery litery, para zastępcza) działa. n = 1 na przerwę. Klawisze OSK dzieli co najmniej kilkadziesiąt milisekund (człowiek, D-pad, klik), więc kolejka `ForegroundTextSink` nie powinna zbierać zaległości, które pompa wysłałaby w odstępie poniżej 2 ms; mogłaby je zebrać tylko po zawieszeniu wątku (hook LL, `SendInput` czekające na hooki), kiedy kilka pozycji czeka naraz. Test na żywo wysyła klawisze po jednym i czeka na każdy (rzeczywisty rytm klawiatury). Możliwe poprawki, jeśli odbiór pokaże gubienie: najmniejszy odstęp między `SendInput` w pompie albo scalanie sąsiednich `TypeText` tego samego celu w jedno wywołanie (porządek zostaje, porównanie `GA_ROOT` zostaje przed wysyłką).
owner: epic-moonlight-native
status: done 2026-11-25
resolution: 2026-11-25 (auto), Dev 10.9, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Odstęp 10 ms (`InputInjectionQueue.DefaultMinGap`) obowiązuje we wspólnej kolejce między wysyłkami obu producentów (`SendKey` Orchestratora i znaki OSK), a nie tylko wewnątrz sinka; pozycja odrzucona bramką `GA_ROOT` go nie restartuje. Zostaje kontrola na żywo nad prawdziwym klientem Moonlight i Plexem (DW-248, ticket 10.10 i odbiór użytkownika): szybkie klikanie nad prawdziwą aplikacją.
Update 2026-11-14 (auto), Review 8.7 (niezależny przegląd), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zaległość nie wymaga zawieszonego wątku, bo `WindowOskPort.Drain` wykonuje naraz wszystkie Actions zebrane, gdy wątek okna był zajęty, a produkt zawsze ma własny hook LL (`InputHub`), czyli przypadek „wszystkie jako ostatni”. Poprawione: `ForegroundTextSink` trzyma co najmniej `DefaultMinGap` = 10 ms między dwiema wysyłkami i czeka przed porównaniem `GA_ROOT`, nie między porównaniem a `SendInput`; pojedynczy klawisz po dłuższej przerwie nie czeka. Dowód: test jednostkowy zaległości (odstęp przed każdym porównaniem) i test na żywo `A_burst_of_keys_queued_without_waiting_reaches_a_real_notepad_in_order` (pięć wywołań bez czekania, w tym „Usuń”, daje w Notatniku `acź`). Zostaje: odbiór epiki (szybkie klikanie nad prawdziwą aplikacją `moonlight`) i ewentualne scalanie wywołań w sweepie 8.11; wpis zostaje otwarty do odbioru.
Update 2026-11-14 (auto), budowa 8.11 [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): decyzja: scalanie wywołań `SendInput` to zmiana zachowania, więc poza sweepem; zostaje `open` do odbioru epiki na UM760 (szybkie klikanie nad `moonlight`).
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-moonlight-native` (był: odbiór epiki na UM760 (szybkie klikanie nad `moonlight`); sweep 8.11 bez zmiany); foreground `TextSink`, OSK w Plexie i UI Moonlighta, test Notatnika (DW-301: jeden właściciel, R5-A4) i kafelek bez hosta.

Update 2026-11-24 (auto), Dev 10.8, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): pomiar odstępu na Notatniku 11.2609.11.0 (hook LL, z obciążeniem, 30 serii `a`, `ł`, „Usuń”, `c`, `ź` na każdą komórkę, zimne i rozgrzane okno): odstęp 0, 2, 10, 20 i 40 ms dał kolejność `acź` w 338 z 340 serii; 2 pozostałe (odstęp 0 ms) to foreground odebrany przed serią, sink nic nie wysłał (nie zła kolejność); komórki po 30 serii (10 ms: 50 serii z hookiem bez rozgrzewki i 50 z rozgrzewką). Przy 0 ms seria wychodzi w 16 ms i dociera w 31 ms. Margines: odstęp 10 ms zostaje (`ForegroundTextSink.DefaultMinGap` bez zmiany), bo 2 ms i 10 ms dają ten sam rytm przez zegar timera 15,6 ms (dotarcie ok. 77 ms), a 20 i 40 ms tylko wydłużają serię (140 i 203 ms) bez zysku. Ten Notatnik nie odtwarza już gubienia z pomiaru 8.7; wpis zostaje `open` (nie sprawdzono klienta Moonlight i Plexa, DW-248), a wyjście z dalszego pomiaru daje opt-in `Dw301_burst_measurement_opt_in`.

### DW-248: Pakiety Unicode (`VK_PACKET`, `KEYEVENTF_UNICODE`) i `VK_BACK` z `ForegroundTextSink` są sprawdzone tylko w Notatniku; klient Moonlight i Plex mogą ich nie przyjąć.
origin: budowa 8.7 (2026-11-14 (auto)), przegląd wewnętrzny (soczewka Blind Hunter), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.App/Platform/Input/KeyInjector.cs (`TrySendUnicode`); src/MediaStation.App/Platform/Input/ForegroundTextSink.cs
source_spec: `epic-osk/tickets/story-textsink-foreground-wpisuje-znaki-do-okna-na-pierwszym-plani-plan.md`
severity: medium (unverified)
reason: Jedyny dowód na żywo to Notatnik Windows 11. Klient Moonlight przekazuje klawiaturę przez własną warstwę wejścia i może pomijać zdarzenia z `wVk` 0 (`VK_PACKET`), a Plex ma własne pole. Sprawdzenie przycisku Klawiatura nad prawdziwym oknem `moonlight` nie biegło w 8.7: Moonlight jest zainstalowany i ma sparowany host `alder`, ale host jest wyłączony (port 47989 nie odpowiada), więc nie ma strumienia. Rozstrzyga: wpisanie „ąćęłńóśźż” i „Usuń” w polu UI Moonlighta (poza strumieniem) i w polu Plexa.
owner: initiative-shell-moonlight-settings
status: open
Update 2026-11-14 (auto), Review 8.7 (niezależny przegląd), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): dwie rzeczy do tego samego sprawdzenia. (1) `info foregroundTextSent` znaczy tylko, że system przyjął wszystkie zdarzenia: `SendInput` nie zgłasza blokady UIPI ani wartością, ani `GetLastError`, więc przy celu z wyższym poziomem integralności log ma sukces, a nic nie dochodzi. Odbiór i asercje logu nie mogą brać tego wpisu za dowód, że tekst trafił do pola; dowodem jest treść pola. (2) „Usuń” idzie przez `KeyInjector.TrySendKey` z `wVk` = `VK_BACK` i `wScan` = 0, bez kodu skanowania; aplikacja czytająca kody skanowania (SDL i Qt w Moonlighcie) może go pominąć, choć litery przejdą. Przy sprawdzeniu „Usuń” w UI Moonlighta i w Plexie patrzeć osobno na litery i na kasowanie; poprawka to `wScan` z `MapVirtualKey(VK_BACK)` dla tej drogi.
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-moonlight-native` (był: epic-moonlight-native (story „OSK w Plexie i UI Moonlighta”, Notes epic-osk 2026-10-18) i odbiór epiki epic-osk na UM760); foreground `TextSink`, OSK w Plexie i UI Moonlighta, test Notatnika (DW-301: jeden właściciel, R5-A4) i kafelek bez hosta.
Update 2026-11-25 (auto), Dev 10.10, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): UI Moonlighta (klient 6.2.0, Qt 6) przyjmuje `VK_PACKET` z polskimi znakami i `VK_BACK` z `wScan` 0 w polu „Dodaj komputer” (pomiar planu: adres, `ł`, „Usuń” i dziewięć znaków `ąćęłńóśźż` zgodne, foreground bez zmian); poprawka `wScan` dla `VK_BACK` jest niepotrzebna dla Qt. Kontrola `tools/check-osk-netflix.ps1 -Target foreground -ForegroundApp moonlight` powtarza to oknem i sinkiem produktu (M4-M5: adres, `ł`, „Usuń”; liczniki `foregroundTextSent` 10, 1 i 1; osobne FAIL dla znaku i kasowania z odnośnikiem do tego wpisu), a krok F3p kontroli `-Target foreground` wpisuje frazę „pamiętniki wampirów” w Notatniku. Status zostaje `open` do Plexa: nie jest zainstalowany na UM760, więc sprawdza go odbiór epiki (Done when 5).
Update 2026-11-29 (auto), Sofia, zamknięcie epic-moonlight-native, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-shell-moonlight-settings` (był: epic-moonlight-native); hosty Moonlight i aplikacji natywnych (`Hosts/Moonlight`, `Hosts/Native`, AudioRouter ich sesji): przy pracy nad hostami w inicjatywie hostów Moonlight i ustawień.

### DW-249: Pozycje kolejki `ForegroundTextSink` nie niosą `showId`, więc znaki i „Usuń” zebrane przed `HideOsk` albo nowym `ShowOsk` idą do aplikacji po zamknięciu klawiatury.
origin: niezależny przegląd 8.7 (Review 8.7, 2026-11-14 (auto); soczewki adversarial i edge-case-hunter), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.App/Platform/Input/ForegroundTextSink.cs (`Item`, `Enqueue`); src/MediaStation.App/Platform/Window/WindowOskPort.cs (`OnHide`, `Type`, `Delete`)
source_spec: `epic-osk/tickets/story-textsink-foreground-wpisuje-znaki-do-okna-na-pierwszym-plani-plan.md` (Independent review)
severity: low
reason: Panel odrzuca Actions po `HideOsk`, ale pozycja już w kolejce sinka zostaje wysłana, gdy tylko korzeń jej `hwnd` jest na pierwszym planie, a po zamknięciu OSK ta aplikacja zwykle dalej jest na wierzchu; wtedy znak trafia do niej już bez pola z fokusem (skrót klawiszowy). Przy ponownym użyciu wartości `HWND` po wyjściu celu mógłby trafić do innego okna (rzadkie). Od odstępu 10 ms (DW-247, Update) zaległość schodzi w dziesiątki milisekund, więc okno jest małe. Poprawka zmienia kształt portu AD-9 (`showId` albo generacja w `TypeText` i `EraseBackward`, nowy powód `stale` w zamkniętej liście), więc wymaga decyzji Winstona przed budową.
owner: architecture (Winston)
status: done 2026-11-25
resolution: 2026-11-25 (auto), Winston (zamknięcie epic-moonlight-native), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): przyjęte bez zmiany portu `IForegroundTextSink` (AD-9, punkt „Pozycje kolejki bez `showId`”). Po 10.9 (wspólna kolejka, odstęp 10 ms) zaległość to zwykle 0–1 pozycji i najwyżej dziesiątki ms. Pozycja sprzed `HideOsk` to znak wpisany w ten cel przy otwartej OSK: Back i „Gotowe” nie wysyłają klawisza do aplikacji, więc pole ma dalej fokus, a przy Home `minimize` zabiera celowi pierwszy plan i bramka `GA_ROOT` pozycję odrzuca. Szczeliny (a) i (b) z przeglądu 10.9 (DW-250) też są przyjęte. `showId` albo generacja w pozycjach i powód `stale` wracają tylko wtedy, gdy odbiór pokaże znak, który trafił gdzie indziej niż w pole celu.
Update 2026-11-14 (auto), budowa 8.8 [ticket 8.8], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): przeniesione do sweepu 8.11 z powodem. Poprawka zmienia kształt portu AD-9 (`showId` albo generacja w `TypeText` i `EraseBackward`, nowy powód `stale` w zamkniętej liście), więc wymaga decyzji Winstona przed budową, której 8.8 nie podejmuje (reguła „Zmiana AD w budowie”). 8.8 ograniczyła szkodę po stronie portu OSK: po `HideOsk` panel nie przekazuje już do ujścia żadnej Action, kliku, znaku ani „Usuń” (`closedThrough`), więc zostaje tylko zaległość już wpisana do kolejki `ForegroundTextSink` (dziesiątki ms, DW-247).
Update 2026-11-14 (auto), budowa 8.11 [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): odrzucone w sweepie: zmienia kształt portu AD-9 i dodaje powód `stale`, wymaga Winstona. Zostaje `open`, nowy właściciel: następna epika.
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `architecture (Winston)` (był: następna epika (decyzja Winstona o kształcie portu `IForegroundTextSink`)); Winston: rozstrzygnięcie w AD-8, AD-9, AD-13 albo AD-14; zapis właściciela przy zamknięciu epic-osk, bez edycji architektury.

### DW-250: Cel `foreground` nie wie, czy w aplikacji pole ma fokus, i nie reaguje, gdy aplikacja pokaże inne okno najwyższego poziomu: znaki stają się skrótami albo giną bez śladu w panelu.
origin: niezależny przegląd 8.7 (Review 8.7, 2026-11-14 (auto); soczewka adversarial), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.App/Platform/Window/WindowOskPort.cs (`Type`, `Delete`); src/MediaStation.App/Platform/Input/Win32ForegroundTarget.cs
source_spec: `epic-osk/tickets/story-textsink-foreground-wpisuje-znaki-do-okna-na-pierwszym-plani-plan.md` (Independent review)
severity: medium (unverified)
reason: (1) Bez pola z fokusem `VK_BACK` i pakiety Unicode trafiają do kontrolki, która ma fokus, więc w Plexie albo UI Moonlighta „Usuń” może cofnąć ekran, a spacja albo litera uruchomić skrót. Wiedza o polu po aktywacji to wpis 8.9 (DW-110, AD-7). (2) Bramka porównuje `GA_ROOT` z uchwytem z chwili pokazania, a bramka wejścia (`ManagedForegroundProbe`) patrzy na proces i okna zarządzane. Gdy aplikacja pokaże inne okno najwyższego poziomu (okno strumienia Moonlighta zamiast UI, okno logowania Plexa, okno należące do celu), panel dalej przyjmuje klawisze, a każdy znak jest odrzucony jako `foregroundMismatch`, widoczny tylko w logu. To bezpieczny kierunek z DW-221 i część o uchwycie z DW-227. Do sprawdzenia na odbiorze nad prawdziwym Moonlightem i Plexem. Poprawki (zamknięcie OSK po powtórnym `foregroundMismatch`, ponowne ustalenie celu z `AppWindowAttached`, sygnał w panelu) zmieniają AD-9, więc wymagają decyzji Winstona.
Update 2026-11-14 (auto), budowa 8.9 [ticket 8.9], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): część (1) (wiedza o polu po aktywacji) dotyczy aplikacji `web` i jest zbudowana (DW-110, AD-7): fakt pola przeżywa Home, powrót i przełączenie z zewnątrz, a bramka `Keyboard` go czyta. Aplikacje `foreground` (Moonlight, Plex) nie zgłaszają faktu pola, więc część (1) dla nich zostaje bez zmian w odbiorze epiki na UM760 razem z częścią (2).
owner: epic-deploy-resilience (2026-11-25 (auto), Winston: mały ticket poza CAP-12, bo to następna epika budowana przed zbiorczym odbiorem, a epic-netflix-player nie dotyka celu `foreground`; był: epic-moonlight-native)
status: done 2026-11-25
resolution: 2026-11-25 (auto), Dev 11.7, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Część (2) zbudowana w tickecie 11.7 według decyzji Winstona (AD-9, „Cel `foreground` po zmianie okna”): port OSK przed każdym znakiem i „Usuń” celu `foreground` sprawdza właściciela uchwytu (`targetChanged`) i `GA_ROOT` okna na pierwszym planie (`targetNotForeground`, `Win32ForegroundTarget.IsForeground`), a pierwsze odrzucenie w pokazaniu zamyka OSK przez `OskCloseRequested{targetLost}` (`oskClosed {reason: targetLost}` bez `action`). Część (1) (wiedza o polu w aplikacjach `foreground`) przyjęta przez Winstona bez zmian. Otwarte dla zbiorczego odbioru na UM760: Plex i okno strumienia Moonlighta (pole w osobnym oknie najwyższego poziomu, reakcja Plexa na `VK_BACK` bez pola, DW-248).
Update 2026-11-25 (auto), Winston (zamknięcie epic-moonlight-native), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): rozstrzygnięte w AD-9, punkt „Cel `foreground` po zmianie okna” (do tego AD-8 „Ślad w logu” i AD-16 `OskCloseRequested`). Część (2): port OSK przed każdym znakiem i „Usuń” celu `foreground` sprawdza właściciela uchwytu (10.9) i `GA_ROOT` okna na pierwszym planie (`targetNotForeground`). Pierwsze odrzucenie w pokazaniu zamyka OSK: `OskCloseRequested{key: targetLost}`, Orchestrator jak „Gotowe”, `oskClosed {reason: targetLost}`. `foregroundMismatch` w sinku zostaje samym wpisem (wyścig po sprawdzeniu w porcie). Odrzucone: ponowne ustalenie celu z `AppWindowAttached` (okno spoza zarządzanych, E2E 10.10 F5 `managed=false`; dialog UI Moonlighta jest w tym samym oknie, pomiar 10.10) i osobny sygnał w panelu (sygnałem jest zamknięcie). Część (1): przyjęta bez zmian; OSK nad `native` i `moonlight` otwiera tylko `Keyboard` użytkownika, a UIA w MVP nie wchodzi. Nie wiadomo (zbiorczy odbiór na UM760): czy Plex albo klient Moonlight ma pole w osobnym oknie najwyższego poziomu; jak Plex reaguje na `VK_BACK` i znaki bez pola (DW-248); gałąź `targetChanged` wystąpiła tylko w testach. Wpis zamyka ticket, który zbuduje część (2) z testami Orchestratora i portu.
Update 2026-11-14 (auto), budowa 8.8 [ticket 8.8], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): część (1) zostaje we wpisie 8.9 (DW-110, fakt pola po aktywacji), część (2) (inne okno najwyższego poziomu aplikacji `foreground`) w odbiorze epiki na UM760 nad prawdziwym Moonlightem i Plexem. 8.8 dała regułę utraty pola tylko dla `web` (`textFocus{false}`); aplikacje `foreground` nie zgłaszają faktu pola, więc ich OSK zamykają Back, „Gotowe”, `Keyboard`, Home i siatka wyjść, a znak do obcego okna zatrzymuje porównanie `GA_ROOT` (8.7).
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-moonlight-native` (był: epic-osk, wpis 8.9 (DW-110, wiedza o polu po aktywacji) i odbiór epiki na UM760 (okno `foreground`, Moonlight i Plex)); foreground `TextSink`, OSK w Plexie i UI Moonlighta, test Notatnika (DW-301: jeden właściciel, R5-A4) i kafelek bez hosta.
Update 2026-11-25 (auto), Dev 10.9, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): część „znak nie trafia do nowego okna” zbudowana bez zmiany portu `IForegroundTextSink`: port OSK zapamiętuje przy pokazaniu właściciela okna celu `foreground(hwnd)` (proces i wątek, `Win32ForegroundTarget.OwnerOf`), a przed każdym znakiem i „Usuń” porównuje go z bieżącym; inny właściciel albo brak okna daje `warn oskTextDropped {showId, reason: targetChanged}` i sink nie jest wołany. Inne okno najwyższego poziomu tego samego procesu przy tym samym uchwycie łapie bramka `GA_ROOT` (`foregroundMismatch`). Zostaje `open`: część (1) (wiedza o polu `foreground`) oraz reakcja panelu (zamknięcie OSK po powtórnym `foregroundMismatch`, sygnał w panelu, ponowne ustalenie celu z `AppWindowAttached`), które zmieniają AD-9 i wymagają decyzji Winstona.
Update 2026-11-25 (auto), Review 10.9, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): dwie szczeliny zbudowanej części „znak nie trafia do nowego okna” (soczewki adversarial i edge-case-hunter): (a) właściciel okna celu jest czytany na wątku okna przy `OnShow`, a nie tam, gdzie Orchestrator wybrał cel, więc uchwyt, który już wtedy nazywa inne okno, staje się wzorcem; (b) porównanie właściciela idzie przy kliknięciu (wątek okna), a `SendInput` później na wątku `input-injection`, po zaległości kolejki i odstępach 10 ms, a bramka sinka porównuje tylko `GA_ROOT`. Domknięcie obu wymaga przeniesienia oczekiwanego właściciela w `OskTarget` albo w pozycji sinka, czyli zmiany kształtu `ShowOsk`/`IForegroundTextSink` (DW-249, Winston); 10.9 tego nie robi z założenia (Never planu). Ponowne użycie wartości `HWND` przez nowe okno w tym czasie jest rzadkie (licznik unikalności w górnych bitach), więc wagi wpisu nie zmienia. Status bez zmian: `open`.
Update 2026-11-25 (auto), Dev 10.10, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): dialog „Dodaj komputer” klienta Moonlight (QML) jest w tym samym oknie najwyższego poziomu co lista hostów (UIA: `NavigableDialog` w oknie `Qt6120QWindowIcon`), więc bramka `GA_ROOT` go przepuszcza i znaki trafiają do jego pola. Część (1) (wiedza o polu w aplikacjach `foreground`) bez zmian, wpis zostaje `open`; część (2) dla UI Moonlighta nie dała powodu do zmiany w pomiarze 10.10, a okno strumienia i okno logowania Plexa zostają w odbiorze epiki.
Update 2026-11-25 (auto), Dev 11.7, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zbudowane w tickecie 11.7 na gałęzi `ticket/11.7-cel-foreground-port-osk-sprawdza-wlasciciela-okna`. `WindowOskPort` dostał delegat `isForeground` (w `CompositionRoot` `Win32ForegroundTarget.IsForeground`, ta sama funkcja co w sinku) i bramkę `TargetAccepts` przed każdym znakiem i „Usuń” (klawisze D-pada, klik myszy i przytrzymanie „Usuń” idą tą samą ścieżką `Perform`): kolejność `IsUnusable`, właściciel, `GA_ROOT`; odrzucenie to `warn oskTextDropped {showId, reason}` bez treści i najwyżej jeden `OskCloseRequested{showId, targetLost}` na pokazanie. `OskCloseKey.TargetLost` jest ostatnią wartością (schemat `osk-close-requested` ma `targetLost`), Orchestrator zamyka OSK jak „Gotowe” (`[HideOsk, SetInputRouting]`, bez `SendPageOsk`). Testy: `WindowOskPortTests`, `OrchestratorOskTests`, `OrchestratorLoopTests`, `CoreMessageContractTests` i dwa testy z prawdziwym Notatnikiem w `ForegroundTextSinkNotepadTests`. `tools/check-osk-netflix.ps1 -Target foreground`: F4 i F5 oczekują teraz `oskTextDropped targetNotForeground` x1 i `oskClosed targetLost` bez `action` zamiast `foregroundMismatch` i otwartej OSK, a `end` dopuszcza `targetNotForeground` tylko w liczbie zmierzonej w F4 i F5; żaden krok nie zniknął. Przebiegi na żywo należą do etapu E2E (`fp-e2e`).

### DW-251: Dwa wątki wołają `SendInput` niezależnie (`key-injection` i `foreground-text`), bez wspólnej kolejności i odstępu, a każdy ma w `Dispose` własne 10 s czekania bez wpisu o przekroczeniu.
origin: niezależny przegląd 8.7 (Review 8.7, 2026-11-14 (auto); soczewka adversarial), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.App/Platform/Input/ForegroundTextSink.cs (`Run`, `Dispose`); src/MediaStation.App/Platform/Input/KeyInjectionPump.cs
source_spec: `epic-osk/tickets/story-textsink-foreground-wpisuje-znaki-do-okna-na-pierwszym-plani-plan.md` (Independent review)
severity: low
reason: `SendKey` Orchestratora (np. przy Home albo zamknięciu) i znak OSK mogą trafić do systemu w dowolnej kolejności i w odstępie poniżej 2 ms, czyli w warunku DW-247; odstęp 10 ms działa tylko wewnątrz `ForegroundTextSink`. Przy wyjściu teardown czeka kolejno do 10 s na każdą pompę, więc dwa zawieszone `SendInput` dają do 20 s, a `Join` z przekroczonym czasem nie zostawia wpisu. Decyzja razem ze wspólnym helperem pomp (DW-25): jeden wątek wstrzyknięć ze wspólnym odstępem albo zapisany brak kontraktu kolejności, wspólny budżet wyjścia i `warn` przy przekroczeniu.
owner: epic-moonlight-native
status: done 2026-11-25
resolution: 2026-11-25 (auto), Dev 10.9, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Jedna kolejka `InputInjectionQueue` i jeden wątek `input-injection` dla `KeyInjectionPump` i `ForegroundTextSink`: kolejność wywołań `Enqueue` bez względu na producenta, odstęp 10 ms między dowolnymi dwiema wysyłkami, jeden budżet `Dispose` (10 s) i jeden `warn inputInjectionShutdownTimedOut {timeoutMs}` przy przekroczeniu. Dowód: `InputInjectionQueueTests`, `ForegroundTextSinkTests`, `KeyInjectionPumpTests`, `TeardownSequenceTests`, `CompositionRootStartupOrderTests`. Poza kolejką zostaje `SimulateAlt` (DW-312).
Update 2026-11-14 (auto), budowa 8.11 [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): tylko komentarz w `ForegroundTextSink.cs` i `KeyInjectionPump.cs`: brak kontraktu kolejności między dwoma wątkami `SendInput`, odstęp 10 ms działa tylko wewnątrz `ForegroundTextSink`. Wspólny budżet wyjścia i `warn` przy `Join` to nowe zachowanie, więc zostają poza sweepem. Zostaje `open`, nowy właściciel: następna epika.
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-moonlight-native` (był: następna epika (wspólny budżet wyjścia i `warn` przy `Join`; wpis 8.11 dał tylko komentarz)); foreground `TextSink`, OSK w Plexie i UI Moonlighta, test Notatnika (DW-301: jeden właściciel, R5-A4) i kafelek bez hosta.

Update 2026-11-24 (auto), Dev 10.8, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): pomiar M7: drugi wątek wołający `KeyInjector.TrySendKey(VK_SHIFT)` co 3 ms w trakcie serii `ForegroundTextSink` (181 stuknięć w 30 seriach, hook LL, z obciążeniem, Notatnik 11.2609.11.0) nie zmienił kolejności: 30 z 30 `acź`, najdłużej 94 ms. Wpływ DW-251 na kolejność znaków w tym warunku nie wystąpił (model to tylko stuknięcia klawisza bez znaku z wątku testu, nie prawdziwy `KeyInjectionPump` i nie pakiety Unicode ani `VK_BACK`; jedna wersja Notatnika); brak kontraktu kolejności między wątkami zostaje opisany, wpis `open`.

### DW-252: Przy zawieszonym rendererze każdy znak OSK dalej wychodzi jako ramka `Input.insertText`; po 2 s log mówi `timeout`, a po powrocie renderera wszystkie zaległe znaki wchodzą naraz.
origin: niezależny przegląd 8.8 (Review 8.8, 2026-11-14 (auto); soczewka adversarial), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.App/Hosts/Browser/BrowserHost.TextSink.cs (`InsertTextAsync`, `DeleteBackwardAsync`)
source_spec: `epic-osk/tickets/story-osk-zamyka-sie-przy-kazdym-wyjsciu-a-nowy-dokument-dostaje-o-plan.md` (Independent review)
severity: low
reason: Termin 2 s kończy tylko czekanie na odpowiedź (po przeglądzie ramka zawsze wychodzi, bo anulowanie zapisu zrywało socket CDP), więc `textInsertDropped timeout` znaczy „niepotwierdzony”, nie „utracony”. Użytkownik, który nie widzi liter, naciska jeszcze raz, a odzyskany renderer wpisze wszystko w kolejności, z powtórzeniami. Decyzja AD-9 (bez bufora i ponowień): wstrzymanie nowych znaków, dopóki sesja ma niepotwierdzony znak starszy niż termin (powód `busy`), albo zapisana akceptacja duplikatów po zawieszeniu.
owner: architecture (Winston)
status: open
Update 2026-11-14 (auto), budowa 8.11 [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): odrzucone w sweepie: decyzja AD-9 (wstrzymanie znaków przy zawieszonym rendererze) zmienia zachowanie. Zostaje `open`, nowy właściciel: następna epika / Winston.
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `architecture (Winston)` (był: następna epika / Winston (decyzja AD-9)); Winston: rozstrzygnięcie w AD-8, AD-9, AD-13 albo AD-14; zapis właściciela przy zamknięciu epic-osk, bez edycji architektury.

### DW-253: Brak testu integracyjnego prawdziwego `WindowOskPort` nad prawdziwym `Win32WindowManagerPort` z fałszywym `IWindowApi` i wyścigiem `Hide`/`OnShow` na dwóch wątkach.
origin: niezależny przegląd 8.8 (Review 8.8, 2026-11-14 (auto); soczewka adversarial), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: tests/MediaStation.App.Tests/OskWindowHarnessTests.cs; tests/MediaStation.Core.Tests/WindowOskPortTests.cs, CommandRouterTests.cs
source_spec: `epic-osk/tickets/story-osk-zamyka-sie-przy-kazdym-wyjsciu-a-nowy-dokument-dostaje-o-plan.md` (Independent review)
severity: low
reason: Kolejność `HideOsk` przed `ShowShell` (DW-231) i uścisk `closedThrough` pod `_gate` sprawdzają testy z fałszywym WindowManagerem albo z prawdziwym portem bez okna shella (`ShowShell` daje `WindowNotFound`), wykonywane synchronicznie. Test, który tego pilnuje naprawdę: `Show(n)` na osobnym wątku „UI” z opóźnieniem w `Present`, `Hide(n)` i `ShowShell` z drugiego, asercja na wywołaniach `IWindowApi` (SW_HIDE przed przywróceniem shella, brak `SetWindowPos(SHOW)` dla `n`). Plan 8.8 dopuszczał wewnętrzny konstruktor z `IWindowApi`.
owner: epic-osk, wpis 8.11 (sweep)
status: done 2026-11-14
Update 2026-11-14 (auto), budowa 8.11 [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): `Win32WindowManagerPort` ma `internal` konstruktor z `IWindowApi` (publiczny łańcuchuje); test `A_hide_that_overtakes_a_show_stuck_in_present_reaches_the_window_before_the_shell_and_the_show_never_does` w `OskWindowHarnessTests` uruchamia prawdziwy wątek portu i `WindowOskPort` nad bezpiecznym wątkowo fałszywym `IWindowApi`: `Show(n)` zablokowany w `Present`, `Hide(n)` i `ShowShell` z drugiego wątku; `SW_HIDE` przed przywróceniem shella, brak `SetWindowPos(SHOW)` dla `n`.
resolution: budowa 8.11 [ticket 8.11, 2026-11-14 (auto)]: `internal` konstruktor z `IWindowApi` i test wyścigu `Hide`/`OnShow` w `tests/MediaStation.App.Tests/OskWindowHarnessTests.cs` (`dotnet test` 3529 zielonych).

### DW-254: Po Home albo przełączeniu i powrocie do aplikacji z polem, które zostało `activeElement`, host nie zna fokusu pola: `Keyboard` daje `noTextFocus`, dopóki fokus nie zejdzie z pola i nie wróci.
origin: niezależny przegląd 8.8 (Review 8.8, 2026-11-14 (auto); soczewki edge-case-hunter i verification-gap), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: web/page/runtime/text-focus.ts (`focusout`, `focusin`, `flush`); src/MediaStation.Core/Orchestrator/Orchestrator.TextFocus.cs (pamięć `_textFocusApp`, kasowana przy każdym wyjściu z `Foreground`)
source_spec: AD-7 („Utrata aktywacji okna nie jest faktem”, „Pamięć kasuje każde wyjście z `Foreground`”); `epic-osk/tickets/story-osk-zamyka-sie-przy-kazdym-wyjsciu-a-nowy-dokument-dostaje-o-plan.md` (Independent review)
severity: low
reason: Od 8.8 utrata aktywacji okna nie daje `false`, a powrót aktywacji nie daje `true` (AD-7), ale Orchestrator kasuje pamięć fokusu przy wyjściu z `Foreground`. Pole z fokusem przeżywa więc powrót bez faktu w hoście; przed 8.8 `false` i `true` przy aktywacji odtwarzały pamięć (i przez DW-109 otwierały OSK po powrocie, czego AD-7 chce uniknąć). AD-7 nazywa brak fokusu bezpiecznym kierunkiem, więc to nie błąd wbrew AD, tylko luka w regule: ponowne `true` po wznowieniu bez otwierania OSK (np. fakt, który tylko odtwarza pamięć) albo zapisana akceptacja. Przegląd 8.8 naprawił tylko część wewnątrz reguły: pole utracone bez `focusout` w oknie bez aktywacji daje teraz późne `false`, więc następne wejście w pole znów daje `true`. Zmiana reguły należy do Winstona.
Update 2026-11-14 (auto), budowa 8.9 [ticket 8.9], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte regułą z AD-7 („Pamięć faktu poza `Foreground`”): Orchestrator nie kasuje pamięci przy wyjściu z `Foreground` (zbiór `_textFocusApps`), a strona faktu nie ponawia. Po Home albo przełączeniu i powrocie `HasTextFocus` jest `true` dla pola zgłoszonego wcześniej, powrót OSK nie otwiera, a `Keyboard` ją otwiera (Core: `OrchestratorTextFocusTests`; na żywo: krok 6d `tools/check-osk-netflix.ps1`). Pomiar Chromium w DW-110.
owner: epic-osk, wpis 8.11 (sweep; decyzja Winstona w AD-7)
status: done 2026-11-14
resolution: budowa 8.9 [ticket 8.9, 2026-11-14 (auto)]: AD-7 („Pamięć faktu poza `Foreground`”), testy Core `OrchestratorTextFocusTests`, krok 6d `tools/check-osk-netflix.ps1` (kod 0, UM760); szczegóły w Update 8.9 wyżej.

### DW-255: Krok 8e (`page-error-hidden`, brak wideo 20 s po powrocie) kontroli pauzy był raz czerwony i raz zielony bez zmiany kodu.
origin: budowa 8.9 [ticket 8.9], 2026-11-14 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: tools/check-netflix-pause.ps1 (krok 8e, `page-error-hidden`)
source_spec: `epic-osk/tickets/story-pole-z-fokusem-po-home-powrocie-i-alt-tab-znowu-otwiera-osk-plan.md` (Implementation Notes)
severity: low (unverified)
reason: Pierwszy przebieg `tools/check-netflix-pause.ps1` w 8.9 był czerwony na kroku 8e (`page-error-hidden: no video to resume 20 s after the return`) i na `restore` (DW-165, pozycja odcinka na koncie po przebiegu do sprawdzenia, przed przebiegiem 83.04 s). Powtórzony przebieg bez zmiany kodu przeszedł (`netflix-pause-evidence-20261114-075025`, kod 0). Zmiana 8.9 to pamięć `textFocus` w Orchestratorze i testy, bez związku z tym krokiem; nie wiadomo, czy to Netflix, czy tempo kroku. Rozstrzygnie sweep po kolejnych przebiegach.
owner: initiative-headless-tests
status: open
Update 2026-11-14 (auto), budowa 8.11 [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): decyzja: obserwacja z przebiegów bramek, bez zmiany kodu. Sesja główna uruchamia `check-netflix-pause` raz po ostatniej zmianie kodu 8.11; jeśli krok 8e wróci, wynik trafia tu. Zostaje `open`.
Update 2026-11-14 (auto), budowa 8.11 [ticket 8.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): jeden przebieg bramki `tools/check-netflix-pause.ps1` z gałęzi po ostatniej zmianie kodu produktu: kod 0, krok 8e zielony (`netflix-pause-evidence-20261114-090607`), bez zmiany kodu kroku od 8.9. To drugi zielony przebieg przy jednym czerwonym (8.9), więc przyczyna nadal nieznana; wpis zostaje otwarty.
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-netflix-player` (był: epic-osk, odbiór epiki na UM760 (obserwacja z bramek 8.11)); obserwacje kontroli D-pada i pauzy oraz żywe pomiary na koncie Netflixa przy pracy nad `web/page` i odtwarzaczem.
Update 2026-11-27 (auto), Sofia, inception epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): bilet 13.11 (rekordy kroku 8e).
Update 2026-11-28 (auto), Dev 13.11 [ticket 13.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): `Test-OkResumes` zapisuje rekord `<step>-video` (`videoMs`, `lateVideoMs`, ostatnia próbka, liczba `pageHello`, nazwa ostatniego `pageScreen`) i czeka dodatkowe 20 s tylko dla rekordu; werdykt zostaje na 20 s. Przebieg dev 1 (`netflix-pause-evidence-20261128-021844`): 8e czerwony, `page-error-hidden: no video to resume 20 s after the return, none in 40 s (video False, readyState none, paused none, onWatch True, view True, visibility visible, prompt False, hellos +0, last screen none)`; kroki `reload`, `loading`, `return-in-wait`, `page-error` miały `videoMs` 3-6. Przebieg dev 2 (`...-022416`, kod 0): `page-error-hidden-video` `videoMs` 4. Decyzja według Design Notes: `none in 40 s` ze stanem strony (widok odtwarzacza jest, brak `<video>`, bez nowego `hello` i `screen`) to Netflix; 8e jest w tym przebiegu znanym czerwonym krokiem (DW-255). Zostaje `open`.
Update 2026-11-28 (auto), Verification 13.11 [ticket 13.11], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): dwa przebiegi weryfikacji na `1d5417f` (`netflix-pause-evidence-20261128-025238` i `...-025818`, oba kod 0): krok 8e zielony, `page-error-hidden-video` `videoMs` 3 i 4, `lateVideoMs` null; w pozostałych krokach `videoMs` 3-5. Razem z przebiegami dev (1 czerwony `none in 40 s` ze stanem strony = Netflix, 2 zielony): 8e czerwony raz w czterech przebiegach tej epiki, bez zmiany kodu kroku. Zostaje `open` (przyczyna: Netflix, rzadko, nieodtwarzalne na żądanie).
Update 2026-11-29 (auto), Dev 13.15 [ticket 13.15], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): To obserwacja `tools/check-netflix-pause.ps1` (rekordy z 13.11). Sweep 13.15 tego nie sprawdza: live checks off by user decision 2026-11-29. Wpis nie ma kodu do zmiany. Nowy właściciel: zbiorczy odbiór na UM760 (zmieni go zamknięcie epiki przez Sofię). Zamyka wpis: co najmniej 3 kolejne przebiegi kroku 8e bez zmiany kodu, wszystkie z tym samym wynikiem (zielone albo czerwone z tym samym powodem).
Update 2026-11-29 (auto), Sofia, zamknięcie epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-netflix-player); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-256: `RawInputReader.OnRawInput` (rozbiór bajtów `RAWINPUTHEADER`, `GetRawInputData`) nie ma testu bez Win32.
origin: budowa 8.11 [ticket 8.11], 2026-11-14 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), przy DW-224
location: src/MediaStation.App/Platform/Input/RawInputReader.cs (`OnRawInput`)
source_spec: `epic-osk/tickets/story-refactor-sweep-plan.md` (Design Notes, DW-224)
severity: low
reason: Sweep dał szew i test cache'owi ścieżek urządzeń (`DevicePathCache`), ale `OnRawInput` zostało poza zakresem: wymaga typów CsWin32 i bajtów `RAWINPUTHEADER`, więc test potrzebuje szwu odczytu bufora `GetRawInputData` i własnego układu nagłówka. Pad, Home/Back pilota przez HID Consumer sprawdza odbiór epiki na UM760.
owner: epic-deploy-resilience
status: done 2026-11-26
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-deploy-resilience` (był: następna zmiana `Platform/Input` albo odbiór epiki na UM760); odporność, kontrole `tools/check-*` i testy bez Win32 przy okazji kolejnej zmiany; przegląd kontroli OSK i Netflixa.
resolution: budowa 11.15 [ticket 11.15, 2026-11-26 (auto)]: rozbiór bufora w `RawInputPacket` (bez Win32, linkowany do `MediaStation.Core.Tests`), `RawInputReader.Read` jako szew z delegatem `GetRawInputData` i szwem ścieżki urządzenia. Testy `RawInputPacketTests` (bajty fixture'a) i `RawInputReaderTests` (dwa wywołania, `uint.MaxValue`, rozmiar 0, krótki odczyt, bufor > 256 B, klawiatura, HID, ścieżka `null`, typ spoza 1/2 bez raportu).
Update 2026-11-26 (auto), budowa 11.15 [ticket 11.15], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte.

### DW-257: Od 8.11 `OskWindowExecutor.Show` uznaje okno OSK za niewidoczne po 200 ms zegara (wcześniej faktycznie do ok. 625 ms), a `notVisible` zamyka klawiaturę przez `OskShowFailed`.
origin: niezależny przegląd 8.11 (Review 8.11, 2026-11-14 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series); adversarial, edge-case-hunter
location: src/MediaStation.App/Platform/Window/OskWindowExecutor.cs (`Show`, `VisibleLimit`); src/MediaStation.App/Platform/Window/Win32WindowManagerPort.cs (`ExecuteOsk`); src/MediaStation.App/Platform/Window/WindowOskPort.cs (`OnShowFailed`)
source_spec: `epic-osk/tickets/story-refactor-sweep-plan.md` (Design Notes, DW-231; Independent review)
severity: low (unverified)
reason: DW-231 (na zamkniętej liście sweepu jako „W”) prosił o limit pomiaru liczony `Stopwatch`em; 8.11 dał 200 ms, czyli wartość, którą kod i wpis 8.4 opisywały od początku, a 40 × `Thread.Sleep(5)` dawało w praktyce do ok. 625 ms. To zmiana zachowania produktu, nie tylko czasu wątku: pokaz widoczny dopiero po 200–625 ms kończy się teraz `warn oskWindowShown {result: notVisible}`, `OskShowFailed` i `OskCloseRequested(Back)` (AD-9), więc klawiatura zamyka się sama, a przed 8.11 zostawała otwarta. Zmierzone czasy do widocznego okna to 5–20 ms (8.1, `oskWindowShown.visibleMs`), więc margines jest ok. 10×, a jedna żywa kontrola `check-osk-netflix` z gałęzi przeszła; zimny pierwszy pokaz albo zajęty wątek UI nie były mierzone. `started` liczy się od przed `ShowOskWindow` (`SWP_ASYNCWINDOWPOS`) jak przed 8.11. Decyzja przeglądu: limit zostaje (cofnięcie anulowałoby pozycję listy), obserwacja przy odbiorze.
owner: architecture (Winston)
status: open
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `architecture (Winston)` (był: odbiór epiki osk na UM760 (szukać `oskShowFailed` i `visibleMs` > 100 w logu po zimnym starcie i przy zajętym shellu); p); Winston: rozstrzygnięcie w AD-8, AD-9, AD-13 albo AD-14; zapis właściciela przy zamknięciu epic-osk, bez edycji architektury.

### DW-258: Pięć kontrol z DW-185 nadal kończy się `throw` (kod 1, jak FAIL) na innych warunkach wstępnych: brak `MediaStation.exe`, brak zasobu publikacji, brak `msedge.exe`, brak Moonlight albo Sunshine.
origin: niezależny przegląd 8.11 (Review 8.11, 2026-11-14 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series); adversarial
location: tools/check-browserhost-errors.ps1 (l. ~332-355), tools/check-browserhost-reconnect.ps1, tools/check-browserhost-restart.ps1, tools/check-browserhost-tracer.ps1, tools/check-moonlight-return.ps1 (l. 163-165)
source_spec: `epic-osk/tickets/story-refactor-sweep-plan.md` (Design Notes, DW-185; Independent review)
severity: low
reason: DW-185 obejmował trzy warunki z tytułu („MediaStation już działa”, zajęty profil, port) i te dostały `VERDICT could not run` z kodem 2 (reguła `preconditions-could-not-run`). Te same skrypty rzucają jednak dalej przy braku publikacji (`MediaStation.exe not found`, `Publish has no <asset>`), `msedge.exe` i, w `check-moonlight-return`, Moonlight albo Sunshine, a `check-browserhost-action`, `-adopt`, `-reload` i `check-smoke` dają w tych przypadkach kod 2 (`Stop-CouldNotRun`). Brak publikacji czyta się więc w pięciu kontrolach jako FAIL produktu. Zamknięta lista 8.11 tego nie obejmowała (DW-26). Poprawka: te same `VERDICT could not run` i `exit 2` oraz rozszerzenie reguły `preconditions-could-not-run` na `Test-Path` publikacji.
owner: epic-deploy-resilience
status: done 2026-11-27
resolution: 2026-11-27 (auto), Dev 11.18, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): `check-browserhost-errors.ps1`, `-reconnect.ps1`, `-restart.ps1` i `-tracer.ps1` kończą się `VERDICT could not run: <powód>` i kodem 2 na braku `MediaStation.exe` i zasobu publikacji (`page\runtime.js`, manifest sterownika), a `check-browserhost-errors.ps1` także na braku `msedge.exe` (wyszukiwany przed blokadą, parametr wewnętrzny `-EdgeRoots`); `check-moonlight-return.ps1` na braku `MediaStation.exe` (po `-StandIn`). Moonlight i Sunshine miały kod 2 już przed tą budową: ta część opisu wpisu była nieaktualna. Każda z pięciu kontroli ma w `-SelfTest` przypadki z procesu potomnego tej samej edycji (folder tymczasowy, `LOCALAPPDATA`, `-LogsDir` i `-MediaStation` w nim; bez aplikacji, Edge i `config\` osoby), w 5.1 i w pwsh 7. Reguła `preconditions-could-not-run` w `tools/check-checks-module.ps1` sądzi teraz także warunki plików (`Test-Path`, `edgeExe`, `msedge`, `MoonlightExe`, `Test-TcpPort`) w całym skrypcie, nie tylko po blokadzie: po przywróceniu `throw` w `check-browserhost-tracer.ps1` wiersz `FAIL preconditions-could-not-run` wskazał `check-browserhost-tracer.ps1:173`, a po cofnięciu kod 0 w obu edycjach. Plan: `epic-deploy-resilience/tickets/story-kontrole-konczace-sie-throw-na-warunkach-wstepnych-test-js-r-plan.md`.
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-deploy-resilience` (był: następna zmiana `tools/check-browserhost-*.ps1` albo `check-moonlight-return.ps1`; właściciela epiki ustala Sofia przy z); odporność, kontrole `tools/check-*` i testy bez Win32 przy okazji kolejnej zmiany; przegląd kontroli OSK i Netflixa.

### DW-259: Log aplikacji w trybie `osk` wciąż zdradza dwie rzeczy o wpisanym tekście: wyścig otwarcia (wpis `action` z `kind`) i liczbę ruchów fokusu (`focusChanged`).
origin: budowa 8.13 [ticket 8.13], 2026-11-14 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series); plan, decyzja 5
location: src/MediaStation.Core/Input/LogActionSink.cs (`Deliver`); src/MediaStation.App/Platform/Window/WindowOskPort.cs (`OnDeliver`, `oskActionApplied`)
source_spec: `epic-osk/tickets/bug-z-logu-aplikacji-da-sie-odtworzyc-tekst-wpisany-d-padem-w-os-plan.md` (Design Notes, decyzja 5; retro epic-osk F25, R1)
severity: low
reason: (1) Wyścig otwarcia: Action przeczytana przez pompę po decyzji Orchestratora o pokazaniu panelu, ale przed `SetInputRouting(osk)` w hubie (ta sama pętla, mikrosekundy do ms; panel jeszcze niewidoczny), ma wpis `action` z `kind`. To samo w drugą stronę: Action z kolejki pompy dostarczona już po zmianie routingu z `osk` (pompa wolniejsza niż obsługa Back w Orchestratorze) też ma wpis `action`. Pełne zamknięcie wymagałoby wpisu po decyzji Orchestratora, czyli zmiany reguły logu wejścia poza `osk` (Boundaries tej budowy). (2) `focusChanged` (pole wymagane kryterium 2) daje liczbę ruchów: znak wpisany bez ruchu od pokazania to `q`, a dwa `typed` bez ruchu między nimi to ten sam klawisz. Kierunków w logu nie ma, więc odtworzenie z reprodukcji nie działa, ale te dwa przypadki zostają. Usunięcie ich wymaga decyzji o polu `focusChanged` albo o fokusie startowym panelu.
owner: architecture (Winston)
status: open
note: niezależny przegląd 8.13 (2026-11-14 (auto)) doprecyzował punkt (2) w DW-260, a punkt (1) w DW-261; wpisy wyścigu otwarcia leżą przed `oskOpened`, więc grep „między `oskOpened` a `oskClosed`” ich nie widzi (DW-261).
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `architecture (Winston)` (był: Winston (AD-9 i AD-13: czy reguła logu ma objąć okno otwarcia i czy `focusChanged` zostaje) oraz odbiór epiki osk na UM7); Winston: rozstrzygnięcie w AD-8, AD-9, AD-13 albo AD-14; zapis właściciela przy zamknięciu epic-osk, bez edycji architektury.

### DW-260: `oskActionApplied` w trybie `osk` zdradza więcej niż liczbę ruchów: litery z wariantem, wpisy bez skutku i cyfry krótkich kodów.
origin: niezależny przegląd 8.13 (Review 8.13, 2026-11-14 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series); adversarial
location: src/MediaStation.App/Platform/Window/WindowOskPort.cs (`OnDeliver`, `oskActionApplied`); src/MediaStation.App/Shell/OskPanelModel.cs (`CloseVariants`, `Move`, `OpenVariants`)
source_spec: `epic-osk/tickets/bug-z-logu-aplikacji-da-sie-odtworzyc-tekst-wpisany-d-padem-w-os-plan.md` (Independent review; DW-259 punkt 2)
severity: medium
reason: DW-259 punkt (2) ocenia `focusChanged` jako wyciek liczby ruchów, przy którym „odtworzenie z reprodukcji nie działa”. Przegląd znalazł trzy rzeczy więcej. (a) Wariant wpisany z rzędu wariantów daje `typed: true, focusChanged: true` (`CloseVariants` zwraca `OskStep(true, text, null)`), a każde inne wpisanie przez OK daje `focusChanged: false`, więc log pokazuje, który znak jest polską literą i na której pozycji; ruch w rzędzie przed wpisaniem odróżnia `ź` od `ż`. (b) Action przyjęta, która nic nie zmienia (strzałka na krawędzi, góra/dół w rzędzie wariantów, long OK na klawiszu bez wariantów), też zostawia wpis z czterema `false`, więc „dociśnięcie do krawędzi” daje bezwzględną kolumnę fokusu, a od niej liczby ruchów. (c) Na warstwie „123” cyfry stoją w jednym rzędzie, więc liczba ruchów między wpisanymi cyframi zostawia dla każdej cyfry jednego lub dwóch kandydatów; czterocyfrowy kod (np. PIN profilu) spada do kilku kandydatów. Kierunków w logu nie ma, ale (a)–(c) razem dają dużą część tekstu. Poprawka wymaga decyzji o kształcie wpisu, którego wymaga kryterium 2 ticketu 8.13 (wpis per Action z `focusChanged`): np. wpis tylko dla kroków, które wpisują, kasują albo zamykają, i liczniki ruchów w `oskPanelHidden`, albo `focusChanged` bez wartości dla kroków wpisujących i bez wpisów kroków bez skutku (jak `oskPointerApplied`, który loguje tylko krok, który coś zmienił). Kontrole czytają `focusChanged` (`tools/check-osk-netflix.ps1` l. ~716, 779, 803), więc zmiana idzie razem z nimi.
owner: architecture (Winston)
status: open
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `architecture (Winston)` (był: Winston (AD-9 i AD-13: kształt `oskActionApplied` w trybie `osk`); budowa po decyzji, z kontrolą `check-osk-netflix.ps1`); Winston: rozstrzygnięcie w AD-8, AD-9, AD-13 albo AD-14; zapis właściciela przy zamknięciu epic-osk, bez edycji architektury.

### DW-261: Okno wyścigu otwarcia OSK (DW-259 punkt 1) jest szersze, niż opisano, a jego wpisy leżą przed `oskOpened`, poza każdą kontrolą.
origin: niezależny przegląd 8.13 (Review 8.13, 2026-11-14 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series); adversarial, edge-case-hunter
location: src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs (`OpenOsk`: `Route(InputMode.Osk, ...)` jako ostatnie polecenie); src/MediaStation.Core/Input/LogActionSink.cs (`Deliver`); src/MediaStation.App/Platform/Input/InputHubRoutingPort.cs (wpis `inputRouting` przed `Apply`); src/MediaStation.App/Platform/Input/TracingInputTarget.cs; tools/check-osk-netflix.ps1 (krok 8, `Get-OskShowLeaks`)
source_spec: `epic-osk/tickets/bug-z-logu-aplikacji-da-sie-odtworzyc-tekst-wpisany-d-padem-w-os-plan.md` (Independent review; DW-259 punkt 1)
severity: low
reason: DW-259 i AD-13 opisują wyścig jako „ta sama pętla, mikrosekundy do ms, panel jeszcze niewidoczny”. W kodzie: (a) Action wpisana przez pompę w trybie `app` czeka w kolejce Orchestratora za komunikatem otwarcia (`Keyboard` albo fakt `pageTextFocus`), a po `oskOpened` trafia do panelu jako `SendOskAction` i naprawdę wpisuje (`OnShow` otwiera model, zanim okno jest widoczne); (b) `Route(InputMode.Osk)` jest ostatnim poleceniem `OpenOsk`, po `ShowOsk` i `SendPageOsk` (wywołanie hosta), więc kopia routingu huba zmienia się na końcu; (c) `InputHubRoutingPort` pisze `inputRouting` przed `Apply`, więc log pokazuje `mode: osk` chwilę przed tym, jak bramka działa. Wpisy `action` z wyścigu leżą w pliku przed `oskOpened`, więc ani krok 8 (`Get-OskShowLeaks` liczy od `oskOpened`), ani grep DW-259 „między `oskOpened` a `oskClosed`” ich nie widzą, a kontrola wstrzykuje klawisze dopiero po widocznym oknie, więc wyścigu nie ćwiczy. To samo dotyczy `keyEnter`/`keyTrace`/`hidTrace` przy `MS_INPUT_TRACE=1` i drugiej strony (Action z kolejki pompy po wyjściu z `osk`). Wyciszenie idzie za kopią routingu huba, a to, czy Action trafia do panelu, rozstrzyga `_osk` Orchestratora: dwa źródła bez gwarancji kolejności. Gdyby `SetInputRouting(osk)` zostało odrzucone (stara `epoch`), cały pokaz byłby logowany z `kind`; dziś daje to tylko `warn` w `InputHubRoutingPort`. Możliwe poprawki do decyzji: `Route(osk)` jako pierwsze polecenie `OpenOsk` (kolejność poleceń, nie semantyka routingu), odrzucanie w panelu Action starszej niż decyzja pokazu, wpis `action` po decyzji Orchestratora tylko dla wyniku `osk` (zmiana reguły logu poza `osk`, Boundaries 8.13), `inputRouting` po `Apply`, a w kroku 8 okno od ostatniego `inputRouting` innego niż `osk` przed `oskOpened` i jedno wstrzyknięcie zaraz po OK na polu.
owner: architecture (Winston)
status: open
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `architecture (Winston)` (był: Winston (AD-9 i AD-13: kolejność poleceń `OpenOsk` i reguła logu na granicy trybu); przy odbiorze epiki osk na UM760 gre); Winston: rozstrzygnięcie w AD-8, AD-9, AD-13 albo AD-14; zapis właściciela przy zamknięciu epic-osk, bez edycji architektury.

### DW-262: Krok 13 `tools/check-netflix-dpad.ps1` (Back) padł w 2 z 3 przebiegów E2E 8.13, za każdym razem w innym podkroku.
origin: niezależny przegląd 8.13 (Review 8.13, 2026-11-14 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series); adversarial
location: tools/check-netflix-dpad/steps-12-13-errors-back.ps1 (podkroki `back-watch`, `back-title`); ścieżka Back w trybie `app` (`BackPolicy`, `OrchestratorLoop`, `backTimeout`)
source_spec: `epic-osk/tickets/bug-z-logu-aplikacji-da-sie-odtworzyc-tekst-wpisany-d-padem-w-os-plan.md` (E2E checks, próby 1–3)
severity: low (unverified)
reason: Próba 1 (`netflix-dpad-evidence-20261114-122201`): `back-watch: no pageScreen other than watch within 8 s` po `pageBackResult handled=true`. Próba 2 (`netflix-dpad-evidence-20261114-123027`): `back-title: no pageScreen browse within 8 s`; odpowiedź strony na Back doszła ok. 0,5 s po Action, po `backTimeout`, Orchestrator dał `backResolved outcome=staleAnswer` i zepchnął aplikację w tło, a Netflix cofnął kartę tylko do `modal`. Próba 3 przeszła (krok 13 cały, `back-deadline` 516 ms). Diff 8.13 nie dotyka trybu `app` ani ścieżki Back, a przebiegu na bazie `6068847` nie było, więc przyczyna spoza kodu nie jest dowiedziona. DW-90 (jedno wystąpienie `back-title`, 2026-10-31) zamknięto 2026-11-09 jako niepowtórzone; to są dwa kolejne wystąpienia w jednym dniu, blisko limitu `backTimeout`.
owner: architecture (Winston)
status: open
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `architecture (Winston)` (był: następna zmiana ścieżki Back albo kroku 13 `check-netflix-dpad`; przy kolejnym czerwonym kroku 13 przebieg na bazie prze); Winston: rozstrzygnięcie w AD-8, AD-9, AD-13 albo AD-14; zapis właściciela przy zamknięciu epic-osk, bez edycji architektury.
### DW-263: Po zamknięciu klawiatury kursor zostaje w miejscu i uruchamia autoodtwarzanie miniaturki w Netflixie; ograniczanie kursora do okna OSK jest mało potrzebne.
origin: odbiór epiki osk na UM760 (sesja Acceptance, 2026-11-14), plan epic-osk-um760-acceptance.md, wiersz S22 (odpowiedź użytkownika), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.App/Platform/Input/ClipCursorGate.cs i okolice (clip kursora, zwolnienie po zamknięciu); AD-9 (R5, M4)
source_spec: epic-osk (R5, Done when 3), UX
severity: medium
reason: Użytkownik: po wyjściu z klawiatury kursor zostaje nad miniaturką Netflixa i uruchamia jej autoodtwarzanie, więc trzeba go odsuwać; z pilota jest to możliwe tylko żyroskopem. Jego słowa: ograniczanie kursora do ramki OSK nie jest takie potrzebne, ważniejsze, żeby (przynajmniej dla Netflixa, który ma grające miniaturki) nie powodował nagłego odtwarzania treści pod kursorem. "Musimy to poprawić."
owner: Sofia (nowy wpis do epiki, decyzja UX/AD-9: zdjęcie lub osłabienie clipu, ukrycie albo odsunięcie kursora po zamknięciu klawiatury) i bmad-build
status: closed
Update (2026-11-15 (auto), [ticket 8.15], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): przyczyna z kodu: zamknięcie zdejmowało tylko clip, w `src/` nic nie przesuwało kursora, a PageRuntime chowa go stylem CSS (`web/page/runtime/idle-cursor.ts`), który hovera nie wyłącza; kontrola nie widziała błędu, bo przed krokami 5 i 7 parkowała kursor sama. Poprawka: `ClipCursorGate` po zwolnieniu clipu przy wyjściu z `osk` do wiersza `pointer: blocked` odsuwa kursor z prostokąta okna OSK do lewego górnego rogu monitora +2 px, a przy następnym clipie przywraca go na zapamiętane miejsce, o ile nikt nim nie ruszył (AD-8, `PointerPark`, szwy `readCursor`/`moveCursor`/`parkPointOf` w `PointerInput`); `moonlight` i `native` (`pointer: allowed`) bez zmian; `web/` bez zmian. Krok 7 `check-osk-netflix.ps1` mierzy kursor, kartę pod nim i brak podglądu po „Gotowe” i po Back, z kontrolą pozytywną `preview-control`. Uwaga użytkownika o ograniczaniu kursora do ramki OSK (clip mało potrzebny) zostaje decyzją z Notes ticketu 8.15 (R5, następny odbiór). Wynik na żywo: plan 8.15, E2E checks.
Update (2026-11-15 (auto), Review 8.15, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): niezależny przegląd znalazł, że odsunięcie i przywrócenie mogły biec w callbacku `WH_MOUSE_LL` ruchu, który callback potem przepuszcza; system stosuje taki ruch po powrocie z callbacku, więc cofnąłby `SetCursorPos` i kursor wróciłby nad kartę. To przypadek pilota z żyroskopem w ruchu w chwili zamknięcia; krok 7 kontroli trzymał kursor w bezruchu i zamykał klawiszem, więc tej ścieżki nie mierzył. Poprawka przeglądu: bramka nie rusza kursora w callbacku myszy i odkłada odsunięcie albo przywrócenie na jednorazowy timer wątku Input (~10 ms, `InputHub.CursorSyncTimerId`), a przy ponownym otwarciu clip czeka na ten timer; testy `ClipCursorGateTests` i `PointerInputTests` (ścieżka `Process(WM_MOUSEMOVE)`). Na żywo nie biegło (DW-276). Wpis wraca do `open`, jeśli odbiór epiki na UM760 pokaże podgląd karty albo kursor w obszarze zamkniętej OSK po zamknięciu przy poruszanym żyroskopie (Gotowe, Back, Home), z logiem od `oskOpened` do `oskClosed` i zrzutem.
Update (2026-11-15 (auto), [ticket 8.23], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): odsunięcie z 8.15 zastąpione: MediaStation w ogóle nie rusza kursora (nie woła `SetCursorPos`), a zamknięcie tylko zwalnia clip, w `web`, `moonlight`, `native` i `shell`; autoodtwarzaniu miniaturki zapobiega strona (drugi konstruowany arkusz `:not(:root) { pointer-events: none !important; }` przy ukrytym kursorze i przez całe `osk{active:true}`). Clip zostaje (R5), ale zaczepia dopiero z kursorem w zwężonym prostokącie okna. Dowód: testy jednostkowe i kontrole na żywo `check-osk-netflix.ps1` (`cursor-still-*`, `cursor-after-*`, `preview-control`); wynik z E2E zapisuje plan wpisu 8.23.

### DW-264: Mysz nie otwiera wariantów długim klikiem, a "Usuń" nie powtarza się z przytrzymania; użytkownik chce obu zmian.
origin: odbiór epiki osk na UM760 (sesja Acceptance, 2026-11-14), plan epic-osk-um760-acceptance.md, wiersz S27 (b) i (c), ran on UM760
location: src/MediaStation.App/Shell/OskPanelModel.cs (Click, Press); ścieżka wskaźnika w WindowOskPort.cs (oskPointerApplied); DW-241, DW-242
source_spec: epic-osk (R5, R6); DW-241, DW-242
severity: low
reason: Odbiór S27: (b) brak długiego kliku na warianty z myszy: użytkownik wybrał "zmienić"; (c) "Usuń" nie powtarza się z przytrzymania: "zmienić". Decyzja F27 (przytrzymane OK na Usuń, Gotowe i literze bez wariantów) zostaje "nic". Zmiana (b) i (c) wymaga decyzji w UX.
owner: ux (Sally)
status: open
Update (2026-11-15 (auto), [ticket 8.16], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): zbudowane: (b) długi klik myszy na literze z wariantami otwiera rząd, (c) przytrzymany lewy przycisk na „Usuń” kasuje jeden znak w progu i po jednym co `timing.repeatIntervalMs` do zwolnienia, `Leave`, zmiany klawisza pod kursorem albo `MaxRepeatHoldMs`; „Gotowe” przytrzymane ponad próg nie zamyka OSK, a F27 zostaje „nic” dla litery bez wariantu i „Gotowe”. Dowód: `dotnet test` i kroki 4.7 oraz 4c `tools/check-osk-netflix.ps1` (`cursor-long-click`, `cursor-hold-done`, `cursor-hold-delete`, `ok-hold-delete`). Wpis zostaje `open` do odbioru epiki na UM760 (S27, R15).
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `ux (Sally)` (był: Sofia (nowe wpisy do epiki) po decyzji Sally (UX) i Winstona (AD-9)); Sally: EXPERIENCE albo DESIGN; zapis właściciela przy zamknięciu epic-osk, bez edycji UX.

### DW-265: OK pilotem po przesunięciu fokusu klawiatury maksymalnie w górę i w prawo zamknęło okno klawiatury.
origin: odbiór epiki osk na UM760 (sesja Acceptance, 2026-11-14), plan epic-osk-um760-acceptance.md, wiersz S27 (uwaga użytkownika), ran on UM760
location: ścieżka zamykania po utracie fokusu pola (pageTextFocus active=false, oskClosed reason=textFocusLost); okno klawiatury, klawisze brzegowe
source_spec: epic-osk (R4, Done when 4)
severity: medium (unverified)
reason: Użytkownik: OK na pilocie przy fokusie maksymalnie w górę i w prawo zamknęło okno klawiatury, samo okno (pole chyba bez zmian). Log 22:30:21.374Z: pageTextFocus active=false, oskClosed reason=textFocusLost, showId 16, bez oskActionApplied ani oskPointerApplied w tej chwili (ostatni oskActionApplied 22:30:13.834Z). Przyczyna niezbadana: to samo zdarzenie ostatnich sekund próby kliknięcia poza oknem w S24. Nie powtórzone.
owner: bmad-build (powtórzenie na UM760: otwarta klawiatura, kursor/OK w prawym górnym rogu okna; log od oskOpened do oskClosed) i Winston (AD-8: czy utrata fokusu strony przy kliknięciu w okno ma zamykać klawiaturę)
status: closed
Update (2026-11-15 (auto), [ticket 8.18], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): przyczyna ustalona z geometrii regionu i kodu, bez żywej reprodukcji w planie. Prostokąt clipu to `GetWindowRect` okna OSK (na UM760 `[224,1388,3616,2052]`), a okno ma region z zaokrąglonymi rogami (promień 44 px przy 200%); piksel rogu clipu leży ok. 18 px za łukiem, więc system kierował klik do Edge, `mousedown` zdejmował fokus z pola, strona wysyłała `textFocus{false}`, a Orchestrator zamykał OSK z `textFocusLost` (DW-227): log z odbioru (`pageTextFocus active=false`, `oskClosed textFocusLost`, bez `oskPointerApplied` i `oskActionApplied`). Druga droga z wpisu (driver zdejmujący fokus, `releaseField`) odpada: biegnie tylko na Action strony, a w `osk` Actions idą do OSK. Poprawka: bramka kliku hooka połyka klik w prostokącie clipu poza regionem okna (`PointerStroke.LandsOnWindow` z `GetWindowRgn` i `PtInRegion`), AD-8 „Narożniki” zapisuje tę regułę zamiast ryzyka przyjętego, kontrola `check-osk-netflix.ps1` ma krok 4.6 (klik w każdym z 4 rogów), test `OskWindowCornerClickTests` na prawdziwym oknie padał na `952ac5e`. Pytanie do Winstona („czy utrata fokusu strony ma zamykać OSK”) rozstrzygają Boundaries ticketu 8.18: DW-227 zostaje, zmienia się tylko to, że klik w oknie nie zdejmuje fokusu.
Update (2026-11-15 (auto), Review 8.18, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): zamknięcie opiera się na geometrii, kodzie i teście okna, nie na powtórzeniu na żywo; jeśli odbiór epiki na UM760 (powtórzenie S27: kursor żyroskopu w prawym górnym rogu przy otwartej OSK, OK pilota, log od `oskOpened` do `oskClosed`) zamknie OSK z `textFocusLost`, wpis wraca do `open` z tym logiem. Przy innej skali w trakcie sesji (DW-11) ochrona rogów jest wyłączona (`LandsOnWindow` `null`, reguła prostokąta), DW-273.
Update (2026-11-15 (auto), [ticket 8.20], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): regresja przez odroczenie 8.15 usunięta. Po zamknięciu OSK nad webem i ponownym otwarciu pierwsze zdarzenie w hooku zastawało `Current == null`, a odroczone przywrócenie kursora zostawiało clip pusty, więc `InputPolicy.OnPointer` nie miała prostokąta i wciśnięcie w punkcie odsunięcia przechodziło do strony (ta sama droga co w S27: `mousedown` zdejmuje fokus, `textFocusLost` zamyka OSK). Bramka kliku dostaje teraz zmierzony prostokąt okna także w czasie odroczenia (`ClipCursorGate.ClickGate`, `PointerInput.ClickClip`), a odroczenie następuje tylko wtedy, gdy przywrócenie naprawdę nastąpi, i trwa najwyżej 100 ms. Dowód: `dotnet test` (`PointerInputTests`, `ClipCursorGateTests`, `OskWindowCornerClickTests` na prawdziwym oknie; test AC1 padał na stanie bez poprawki). Podkrok `reopen-click-<name>` kroku 7 `tools/check-osk-netflix.ps1` czeka na przebieg E2E; przy otwarciu klawiszami przywrócenie najpewniej przychodzi przed kliknięciem (`atPark false`), więc ścieżkę odroczenia na żywo mierzy dopiero odbiór epiki na UM760 (S27, kursor w spoczynku tuż po otwarciu). Warunek powrotu do `open` bez zmian.

### DW-266: Kafelek moonlight-pc nie startuje strumienia na UM760 (startWithoutHost), a po "Zamknij" plakietka "Zamykanie" wisi ok. 45 s.
origin: odbiór epiki osk na UM760 (sesja Acceptance, 2026-11-14), plan epic-osk-um760-acceptance.md, wiersz S30, ran on UM760
location: src/MediaStation.App/Platform/ (host Moonlight; wpisy startWithoutHost, stopWithoutHost, commandFailed errorCode=unexpected); Orchestrator (RestartApp, stopping -> failed po TimerElapsed)
source_spec: epic-osk (Done when 6-7, DW-247, DW-248); epic-moonlight-native
severity: medium
reason: Host alder odpowiada (TcpTestSucceeded=True, port 47989), ale OK na kafelku PC (typ moonlight, host alder) daje błąd na kafelku. Log 22:50:50.863Z: appStateChanged notRunning->starting (LaunchApp), warn startWithoutHost, warn commandFailed unexpected, starting->failed; 22:50:54.463Z failed->stopping (RestartApp), warn stopWithoutHost, commandFailed unexpected; 22:51:39.468Z stopping->failed (TimerElapsed, ok. 45 s). Klawiatury nad Moonlightem (Unicode, polskie litery, Usuń, DW-247, DW-248) nie dało się ocenić. Warn i commandFailed z tej próby zbiły asercje S32 i S33 (reszta pomiarów klawiatury w porządku).
owner: epic-moonlight-native
status: done 2026-11-29
resolution: start strumienia w 10.3 i 10.4 (kafelek bez hosta albo klienta: `Failed` z `ClientNotFound` albo `WindowNotFound`), „Zamykanie” w 10.6 i 10.13 (DW-309 `done`); retro epic-moonlight-native („Rejestr i backlog”); zbiorczy odbiór 2026-11-29 przyjęty (Q13, Q16)
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-moonlight-native` (był: epic-moonlight-native (start strumienia z hosta; zachowanie stanu "Zamykanie") i Sofia (czy Done when 6-7 w części moonl); foreground `TextSink`, OSK w Plexie i UI Moonlighta, test Notatnika (DW-301: jeden właściciel, R5-A4) i kafelek bez hosta.
Update 2026-11-24 (auto), [ticket 10.6], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): część „Zamykanie” zrobiona w kodzie: `MoonlightHost.StopCoreAsync` uruchamia `Moonlight.exe quit <host>`, czeka do 30 s na wyjście klienta i wysyła `ProcessExited` zaraz po nim, więc plakietka znika razem z `ProcessExited`, a nie przy `stoppingTimeout` (testy `MoonlightHostTests`, `MoonlightQuitLoopTests`: `NotRunning` po 2 s, a przy kliencie ignorującym `quit` i `WM_CLOSE` po 35 s, przed 45 s). Dowód z żywego przebiegu (`check-moonlight-host.ps1` M4-M6 na stand-inie) idzie do `## E2E checks` planu ticketu 10.6. Część „start strumienia z hosta” (`startWithoutHost`) została przy 10.3 i 10.4. Status zamyka Sofia.
Update 2026-11-29 (auto), Sofia, zamknięcie epic-moonlight-native, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte; start strumienia w 10.3 i 10.4 (kafelek bez hosta albo klienta: `Failed` z `ClientNotFound` albo `WindowNotFound`), „Zamykanie” w 10.6 i 10.13 (DW-309 `done`); retro epic-moonlight-native („Rejestr i backlog”); zbiorczy odbiór 2026-11-29 przyjęty (Q13, Q16).

### DW-267: check-netflix-dpad.ps1 krok 11 (nagłówek i wyszukiwarka) pada na buildzie 4f2d5be: strzałki trafiają do strony, nie do klawiatury; check-osk-netflix.ps1 krok 4 mierzy 4 px różnicy przy bezwzględnym ruchu kursora.
origin: odbiór epiki osk na UM760 (sesja Acceptance, 2026-11-14), plan epic-osk-um760-acceptance.md, wiersze S1 i S2, ran on UM760
location: tools/check-netflix-dpad/ (krok 11: before-search, before-fresh-search); tools/check-osk-netflix.ps1 (krok 4: absolute move to the center of the window)
source_spec: epic-osk (Done when 1, 3, 8); DW-226, DW-222
severity: medium (unverified)
reason: S2 (netflix-dpad-evidence-20261114-202156): exit 1 na kroku 11: "before-search" i "before-fresh-search": strona dostała 8 keydown strzałek (other x8, isTrusted 8, field 0), czyli strzałki poszły do strony, nie do klawiatury ekranowej; krok 13 (Back, DW-262) zielony w tym przebiegu. S1 (osk-netflix-evidence-20261114-201812): jedyny problem to krok 4: bezwzględne przesunięcie na środek okna wylądowało 4 px dalej (wstrzyknięte współrzędne i GetCursorPos się różnią); reszta zielona, krok 8 zera, visibleMs 10-18 ms. Przyczyny nie zbadane.
owner: bmad-build (powtórzenie obu kontroli na 4f2d5be; krok 11 dpad: czy klawiatura otwiera się na polu, gdy kontrola wysyła strzałki) i Winston (AD-9: tolerancja pomiaru kursora w skali systemowej)
status: closed
Update (2026-11-15 (auto), [ticket 8.19], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): przyczyna ustalona, produkt bez zmian, poprawione obie kontrole. Przebiegi z `8bc2204` (kod produktu = `master` `5bc01b0`, pilot i mysz nietknięte): `check-osk-netflix.ps1` 3× krok 4 środek 0 px, kod 0 (`osk-netflix-evidence-20261114-232506`, `-232854`, `-233226`); `check-netflix-dpad.ps1` 3× krok 11 bez problemu (`netflix-dpad-evidence-20261114-233613` kod 2 tylko „nie dotyczy”: start bez bramki profilu, `-234059` i `-234651` kod 0). Okno OSK ma prostokąt `[224,1388,3616,2052]` (ekran 3840×2160 przy 200%) we wszystkich 24 przebiegach z rekordem `cursor-clip`; normalizacja `Move-CursorTo` daje błąd < 1 px, a rozjazd przestrzeni dałby setki pikseli w każdym przebiegu. Ruch kursora z drugiego procesu w kroku 4 (+2 px co 10 ms, `osk-netflix-evidence-20261114-235738`) odtworzył problem: 15 px „disagree” i krawędź „30 px … DPI spaces … differ?”, kod 1. Dwa klawisze głośności (`VK_VOLUME_UP`, `VK_VOLUME_DOWN`) w kroku 9 (`netflix-dpad-evidence-20261115-000126`) dały `before-search` i `before-fresh-search` z `other x2; isTrusted 2; field 0; repeat 0; modifiers none`, kod 1: ten sam kształt co S2 (`other x8`). Przyczyna: wejście z drugiego źródła (żyroskop pilota albo mysz w ręku w S1; klawisze pilota spoza mapy `input.json` w S2: pilot `VID_1915&PID_1025` ma tam tylko strzałki, OK, Back, Home i HID `keyboard`, resztę produkt przepuszcza do strony z założenia, AD-8). Tytuł tego wpisu („strzałki trafiają do strony”) był błędnym odczytem `other`, które nie jest strzałką; zdanie o „tolerancji pomiaru” się nie potwierdziło. Poprawka kontroli: krok 4 czyta kursor dwa razy w odstępie 80 ms bez ruchu kontroli i powtarza do 3 razy (`Resolve-CursorLanding`: `ok`, `mismatch` = stały rozjazd w spoczynku z dawnym brzmieniem, `moving` = ruch z innego źródła, osobny problem; próg 3 px i 1 px na krawędzi bez zmian; każde przesunięcie w `measurements.jsonl`, `cursor-center` i `cursor-edge-*` z `attempts` i `verdict`); krok 11 nazywa krok, w którym klawisz doszedł, właściciela foreground i klasę (`product`, `device`, `text`), a rejestrator zapisuje czas i nazwę klawisza nazwanego (nigdy tekst). Samotesty: `tools/check-run-entries.ps1` (`Resolve-CursorLanding`, rozjazd 4 px i 1920 px nadal `mismatch`), `tools/check-dpad-title-steps.ps1` (pochodzenie klawiszy). Narzędzie `tools/inject-foreign-input.ps1` odtwarza oba wejścia obok kontroli.

### DW-268: Poprawki planu odbioru epic-osk: asercje S4, S6, S13 i S26 nie zgadzały się z żywym logiem, a pomiar prywatności S32 zlicza polską literę z nazwy katalogu użytkownika.
origin: odbiór epiki osk na UM760 (sesja Acceptance, 2026-11-14), plan epic-osk-um760-acceptance.md, Uwagi planu (Poprawki narzędzia 1-4), ran on UM760
location: epic-osk-um760-acceptance.md (S4, S6, S13, S26, S32); tools/MediaStation.Checks.psm1 (Get-OskShowLeaks, bez zmian)
source_spec: DW-157, DW-158
severity: low
reason: (1) oskFont powstaje po pierwszym pokazie okna, nie przy starcie (S4 -> S6); (2) kolejność w S6 (po oskOpened: pageOskDelivered, oskPanelShown, oskFont, oskWindowShown) i w S13 (oskClosed, oskWindowHidden, pageOskDelivered); (3) pole close wpisu oskActionApplied to napis (done/back) albo null, nie true; (4) skan raw liczy 1 linię z literą Ż w ścieżce profilu (appLaunch, użytkownik "Użytkownik"), co daje exit 1 skryptu mimo braku wpisanego tekstu w logu; (5) fill przyjął check z niezgodną kolejnością i zapisał S13 jako fail (poprawione wierszem rerun). Następny plan odbioru ma te kolejności w szablonie.
owner: Sofia (szablon planu odbioru, przygotowanie następnych odbiorów) i Smithy (fp-acceptance: skan raw powinien pomijać ścieżki użytkownika, fill nie powinien przyjmować failujących check bez ostrzeżenia)
status: open
Update (2026-11-15 (auto), [ticket 8.19], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): warunek dla następnego planu odbioru (kroki S1 i S2): pilot odłożony, a mysz bez ruchu przez cały przebieg obu kontroli (żyroskop pilota w ręku i klawisze pilota spoza mapy `input.json`, np. głośność, są wejściem z drugiego źródła: DW-267). Od ticketu 8.19 kontrole to nazywają: problem „another input source moved the cursor … keep the remote and the mouse at rest” w kroku 4 `check-osk-netflix.ps1` oraz klucz klasy `device` (`in step <n> … device x<n>`, „keys outside the product's key map come from a device, not the product”) w kroku 11 `check-netflix-dpad.ps1` są w S1 i S2 warunkiem odbioru (urządzenie w ręku), nie porażką produktu; odbiór powtarza przebieg z odłożonym pilotem i myszą w spoczynku.

### DW-269: Klawisze OSK mają kształt elipsy, a użytkownik chce poziomej capsule (maksymalnie zaokrąglone rogi).
origin: odbiór epiki osk na UM760 (sesja Acceptance, 2026-11-14), werdykt użytkownika "not accepted", ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.App/Platform/Window/ (rysowanie klawiszy OSK, OskWindowSurface i okolice); DESIGN `osk-key`
source_spec: epic-osk (DESIGN osk-key, decyzje 8.4, 8.5)
severity: low
reason: Użytkownik: kształt przycisków OSK nie powinien być elipsą, tylko poziomą capsule (zaokrąglone rogi na maksa). Dotyczy wyglądu klawiszy, nie funkcji.
owner: ux (Sally)
status: open
Update (2026-11-15, ticket 8.14): przyczyna to przeniesienie `9999px` z CSS do XAML dosłownie: WPF przycina zbyt duży promień osobno w każdej osi (połowa szerokości w X, połowa wysokości w Y), więc wychodzi elipsa. Słownik `OskResources.xaml` trzyma teraz `OskKeyRadius` = 28 (`OskKeyHeight / 2`, wynik reguły CSS dla `{rounded.full}`), `focus-pill` i klawisz źródłowy dziedziczą go przez `BasedOn`. Test `OskKeyShapeTests` mierzy wyrenderowany kształt klawiszy na prawdziwym oknie (litery, „Usuń”, „123”/„abc”, „Spacja”, „Gotowe”, wariant, klawisz z fokusem) i padał na elipsie; test słownika sprawdza regułę zamiast surowej wartości. Status zostaje `open` do oceny wyglądu w odbiorze na UM760.
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `ux (Sally)` (był: Sally (UX: DESIGN osk-key) i bmad-build); Sally: EXPERIENCE albo DESIGN; zapis właściciela przy zamknięciu epic-osk, bez edycji UX.

### DW-270: Nowe części rejestratora klawiszy strony (8.19) nie mają testu JS w repo: nazwa klawisza nazwanego, listy `msKeyTimes` i `msKeyCodes`, kod 0 dla `other`.
origin: niezależny przegląd ticketu 8.19 (sesja Review 8.19, 2026-11-15 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: tools/check-netflix-dpad/helpers.ps1 (`Install-Recorder`, `Get-PageFacts`); web/page/drivers/netflix/check-recorder.test.ts
source_spec: epic-osk, ticket 8.19 (Boundaries: `web/page` bez zmian), R7 (prywatność)
severity: low
reason: `check-recorder.test.ts` czyta wyrażenie z `helpers.ps1`, ale sprawdza tylko nazwy nawigacji, `Space` i `q` → `other`; nie naciska klawisza nazwanego (`AudioVolumeUp`, `F5`), nie czyta `msKeyTimes`, `msKeyCodes`, `keyTimes`, `keyCodes` ani wspólnego przesunięcia list przy 500. Ticket 8.19 nie mógł zmienić `web/page`, więc dowodem są tymczasowe sondy jsdom (budowa i przegląd, usunięte) i żywy przebieg E2E z `inject-foreign-input.ps1 -Mode volume-keys`. Pomyłka w regule nazw albo zgubiony warunek `n==='other'?0:` (kod wpisanej litery w rekordzie `page-keys`) nie wywróci żadnego testu. Przegląd zawęził regułę (wielka litera na początku; `Dead`, `Process`, `Compose` → `other`); zostaje ligatura układu zaczynająca się wielką literą (np. `Ch`), która wyszłaby jako `k`. Do zrobienia przy najbliższym wpisie, który może zmienić `web/page`: przypadki w `check-recorder.test.ts` dla `AudioVolumeUp`, `F5`, `Unidentified`, `q`, `ą`, `1`, `Dead`, `Process`, `ch` (nazwa, kod, czas), długości trzech list po 501 klawiszach i `keyTimes`/`keyCodes` za licznikiem `msKeydown`; rozważyć listę dozwolonych nazw UI Events zamiast reguły znaków.
owner: epic-deploy-resilience
status: done 2026-11-27
resolution: 2026-11-27 (auto), Dev 11.18, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): `web/page/drivers/netflix/check-recorder.test.ts` ma 7 nowych przypadków: nazwa klawisza nazwanego (`AudioVolumeUp`, `F5`, `Unidentified`) z `msKeyCodes`; `q`, `ą`, `1`, `Dead`, `Process`, `Compose`, `ch` jako `other` z kodem 0 mimo `keyCode` zdarzenia; `Ch` jako znana luka (nazwane `Ch`, bez listy dozwolonych nazw UI Events: decyzja 3 planu 11.18, bo zmiana rejestratora zmienia kontrolę na żywo); `msKeyTimes` z `Date.now` (bez `Shift` i `Alt`); trzy listy po 500 przesuwane razem po 501 klawiszach; fakty `keys`, `keyTimes`, `keyCodes` po `msKeydown = 0`. `npm test` w `web/`: 53 pliki, 2069 testów, 0 błędów; `npm run typecheck` kod 0. Po usunięciu `n==='other'?0:` w `tools/check-netflix-dpad/helpers.ps1` padają 3 przypadki; zmiana cofnięta, `git diff` tego pliku pusty.
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-deploy-resilience` (był: bmad-build (najbliższy wpis zmieniający `web/page`)); odporność, kontrole `tools/check-*` i testy bez Win32 przy okazji kolejnej zmiany; przegląd kontroli OSK i Netflixa.

### DW-271: Krok 4 `check-osk-netflix.ps1`: ruch kursora z innego źródła między ruchem kontroli a pierwszym odczytem, po którym kursor stoi, liczy się jako próba w spoczynku i może dać `mismatch` z dawnym brzmieniem.
origin: niezależny przegląd ticketu 8.19 (sesja Review 8.19, 2026-11-15 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: tools/check-osk-netflix.ps1 (`Measure-CenterLanding`, `Measure-EdgeLanding`); tools/MediaStation.Checks.psm1 (`Resolve-CursorLanding`)
source_spec: epic-osk, ticket 8.19 (decyzja 3: stały rozjazd wymaga ≥ 2 prób w spoczynku), DW-267
severity: low
reason: `drift` mierzy tylko 80 ms między dwoma odczytami po ruchu; `off` pochodzi z pierwszego odczytu. Krótki ruch z ręki w 80 ms czekania `Move-CursorTo` (albo po pchnięciach krawędzi), po którym kursor stoi, daje próbę `drift 0` z dużym `off`; dwie takie próby z trzech dają `mismatch` i problem „the injected coordinates and GetCursorPos disagree”, czyli pomyłkę, którą 8.19 usuwa. Rzadkie (dwa ruchy trafione w to samo okno), a każda próba powtarza ruch, więc prawdziwy rozjazd powtarza ten sam `off`. Przy dryfie 1 px między odczytami (szum czujnika) próba nie jest w spoczynku, więc stały rozjazd z szumem daje `moving` (decyzja 2 planu, świadomie). Propozycja: `mismatch` tylko, gdy `off` prób w spoczynku zgadzają się co do piksela progu (rozjazd jest deterministyczny), inaczej `moving`; albo odczyt przed ruchem i wspólny dryf z trzech odczytów. Rejestr przypadków w `tools/check-run-entries.ps1` (`landing-*`, `loop-*`).
owner: epic-deploy-resilience
status: done 2026-11-26
resolution: poprawione: `Resolve-CursorLanding` (`tools/MediaStation.Checks.psm1`) daje `mismatch` tylko przy co najmniej dwóch próbach w spoczynku, których `off` różnią się najwyżej o próg; inaczej `moving`. Przypadki `-SelfTest` `dw271-*` w `tools/check-run-entries.ps1` (stały rozjazd 4, 4, 4 to `mismatch`; 4 i 9 przy progu 3 to `moving`) [ticket 11.17, 2026-11-26 (auto)]
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-deploy-resilience` (był: bmad-build); odporność, kontrole `tools/check-*` i testy bez Win32 przy okazji kolejnej zmiany; przegląd kontroli OSK i Netflixa.
Update 2026-11-26 (auto), budowa 11.17 [ticket 11.17], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte.

### DW-272: `check-netflix-dpad.ps1`: problemy klawiszy strony poza `Assert-PageSilent` (kroki 8, 14 i 16) nie mają rozbicia ani pochodzenia klawiszy z 8.19.
origin: niezależny przegląd ticketu 8.19 (sesja Review 8.19, 2026-11-15 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: tools/check-netflix-dpad/steps-08-10-keys-cursor-mouse.ps1:36 (`raw keys`), steps-14-watch-keys.ps1:503 (`watch-keys`), steps-16-17-home-restart.ps1:92 (problemy `the page saw keydown x<n>` bez `Get-KeysBreakdown` i `Get-PageKeyOrigins`)
source_spec: epic-osk, ticket 8.19 (zakres: krok 11), DW-267
severity: low
reason: 8.19 dał krok, właściciela foreground i klasę (`product`, `device`, `text`) tylko problemom `Assert-PageSilent` (`before-search`, `before-fresh-search` w kroku 11, kroki 5-7). Pozostałe miejsca, które liczą keydown strony, nadal podają samą liczbę, więc klawisz głośności z ręki w kroku 8 albo 16 da niewyjaśniony licznik, jak w DW-267. Do zrobienia: wspólny pomocnik, który dopisuje rozbicie i pochodzenie, albo `Assert-PageSilent` w tych miejscach.
owner: epic-deploy-resilience
status: done 2026-11-26
resolution: poprawione: problemy `the page saw keydown x<n>` kroków 8, 14 i 16 przechodzą przez `Get-PageKeysProblem` (`tools/check-netflix-dpad/helpers.ps1`): rozbicie klawiszy, krok i właściciel pierwszego planu każdego klawisza, klasa `product`, `device` albo `text` i rekord `page-keys`; ten sam tekst w obu kontrolach. Przypadki `-SelfTest` `dw272-*` w `tools/check-dpad-title-steps.ps1` [ticket 11.17, 2026-11-26 (auto)]
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-deploy-resilience` (był: bmad-build); odporność, kontrole `tools/check-*` i testy bez Win32 przy okazji kolejnej zmiany; przegląd kontroli OSK i Netflixa.
Update 2026-11-26 (auto), budowa 11.17 [ticket 11.17], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte.

### DW-273: Bramka rogów OSK (8.18) wyłącza się po cichu: przy porażce pomiaru regionu i przy regionie w innej skali niż okno klik w rogu znów trafia do strony, a log tego nie odróżnia od DW-265.
origin: niezależny przegląd ticketu 8.18 (sesja Review 8.18, 2026-11-15 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.App/Platform/Input/PointerInput.cs (`HitClipWindow`, ścieżki `null`); src/MediaStation.Core/Input/InputPolicy.cs (`OnPointer`, reguła prostokąta przy `LandsOnWindow` `null`)
source_spec: epic-osk, ticket 8.18 (decyzja 5: bez nowego wpisu logu), AD-8 „Narożniki”, AD-14
severity: low
reason: `HitClipWindow` zwraca `null`, gdy `GetWindowRect`, `CreateRectRgn` albo `GetRgnBox` zawiodą, przy wyjątku, a od przeglądu także wtedy, gdy oba boki ramki regionu różnią się od prostokąta (App jest `SYSTEM_AWARE`, region w DPI okna; po zmianie skali w trakcie sesji, DW-11). Wtedy obowiązuje reguła prostokąta sprzed 8.18 i klik w zaokrąglonym rogu znów zamyka OSK przez `textFocusLost`, bez śladu w logu. Wybór `null` zamiast przeskalowania punktu jest zachowawczy: nie wiadomo bez pomiaru przy dwóch skalach, czy system przy wirtualizacji DPI skaluje region razem z oknem (wtedy przeskalowanie byłoby poprawne) czy nie (wtedy kliki z prawej i u dołu idą do strony tak czy inaczej). Do zrobienia: pomiar na UM760 po zmianie skali (klik w róg i w klawisz z prawej, log `oskClosed`); zgłoszenie stanu „ochrona rogów wyłączona” raz na przejście, jak `inputHubError {clipCursor}`, jeśli AD-14 na to pozwala (Winston).
owner: architecture (Winston)
status: open
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `architecture (Winston)` (był: Winston (AD-14: czy zgłaszać przejście w stan nieznany) i bmad-build (pomiar przy zmianie skali, ewentualne przeskalowan); Winston: rozstrzygnięcie w AD-8, AD-9, AD-13 albo AD-14; zapis właściciela przy zamknięciu epic-osk, bez edycji architektury.

### DW-274: Kółko, ruch i samo zwolnienie przycisku w zaokrąglonym rogu OSK nadal trafiają do strony pod klawiaturą.
origin: niezależny przegląd ticketu 8.18 (sesja Review 8.18, 2026-11-15 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.Core/Input/PointerStroke.cs (`PointerLanding.StrokeFor`: region tylko dla wciśnięcia); src/MediaStation.Core/Input/InputPolicy.cs (`OnPointer`)
source_spec: epic-osk, ticket 8.18, AD-8 („Wskaźnik nigdy nie jest połykany”, „Narożniki”)
severity: low (unverified)
reason: 8.18 połyka tylko klik (wciśnięcie i jego zwolnienie). Ruch kursora i kółko w rogu poza regionem idą do Edge (AD-8: wskaźnik poza kliknięciem nie jest połykany), a zwolnienie wciśnięcia, które zaczęło się w oknie i skończyło w rogu, przechodzi jako samo `mouseup` do strony. Nie sprawdzono, czy hover, kółko albo samo `mouseup` na stronie Netflixa zdejmują fokus z pola (wtedy OSK zamyka się z `textFocusLost` jak w DW-265). Do zrobienia: podkrok `check-osk-netflix.ps1` z kółkiem w rogu (pole i OSK zostają); jeśli strona traci fokus, decyzja Winstona w AD-8.
owner: architecture (Winston)
status: open
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `architecture (Winston)` (był: Winston (AD-8) i bmad-build (podkrok kontroli)); Winston: rozstrzygnięcie w AD-8, AD-9, AD-13 albo AD-14; zapis właściciela przy zamknięciu epic-osk, bez edycji architektury.

### DW-275: Krok 4.6 `check-osk-netflix.ps1` nie biegł na kodzie bez poprawki, więc nie ma dowodu, że wykrywa klik w rogu, który dociera do strony.
origin: niezależny przegląd ticketu 8.18 (sesja Review 8.18, 2026-11-15 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: tools/check-osk-netflix.ps1 krok 4.6 (`Install-ClickRecorder`, `Get-ClickCount`, `Move-CursorIntoCorner`)
source_spec: epic-osk, ticket 8.18 (kryterium 4)
severity: low
reason: Test okna `OskWindowCornerClickTests` padał na `952ac5e`, ale żywy krok 4.6 biegł tylko na buildzie z poprawką. Rejestrator liczy `pointerdown`, `mousedown` i `click` w nasłuchu `window` głównego dokumentu, więc klik w ramce iframe albo zatrzymany wcześniejszym nasłuchem byłby niewidoczny; pole OSK i fokus sprawdzają inne asercje kroku, a od przeglądu także brak `oskPointerApplied` z `typed`, `deleted` albo `close`. Do zrobienia: jeden przebieg kroku 4.6 na publikacji `952ac5e` (albo z bramką bez `LandsOnWindow`) z czerwonym wynikiem zapisanym w planie, przy najbliższym przebiegu E2E epiki.
owner: epic-deploy-resilience
status: done 2026-11-26
resolution: poprawione fixture'em, przebieg na kodzie bez poprawki odrzucony: decyzja kroku 4.6 to czysta `Get-CornerClickProblems` (`tools/check-osk-netflix.ps1`); czerwony fixture (klik policzony przez stronę, brak rejestratora, zamknięcie, klawisz wpisany) dowodzi, że wykrywa klik w rogu docierający do strony. Przebieg na starym kodzie nie jest osiągalny: od 8.22 róg zaczepu leży w zaokrąglonym regionie, więc klik w rogu prostokąta poza regionem nie dociera do strony także na starym kodzie, a bramkę na prawdziwym oknie pokrywa `OskWindowCornerClickTests`. Przypadki `-SelfTest` `dw275-*` w `tools/check-run-entries.ps1` [ticket 11.17, 2026-11-26 (auto)]
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-deploy-resilience` (był: fp-e2e (przebieg na kodzie bez poprawki)); odporność, kontrole `tools/check-*` i testy bez Win32 przy okazji kolejnej zmiany; przegląd kontroli OSK i Netflixa.
Update 2026-11-26 (auto), budowa 11.17 [ticket 11.17], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte.

### DW-276: Krok 7 `check-osk-netflix.ps1` nie mierzy zamknięcia OSK z poruszanym kursorem, przywrócenia kursora po ponownym otwarciu ani podglądu między zamknięciem a próbką po 2,5 s.
origin: niezależny przegląd ticketu 8.15 (sesja Review 8.15, 2026-11-15 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: tools/check-osk-netflix.ps1 krok 7 (rundy `done` i `back`, `preview-control`, `Find-CardPointUnder`, `Get-GalleryCardRects`)
source_spec: epic-osk, ticket 8.15 (AC3, decyzje 5 i 6 planu), AD-8
severity: medium
reason: Krok 7 stawia kursor `Move-CursorTo` i zamyka OSK klawiszem przy nieruchomym kursorze, więc odsunięcie biegnie zawsze poza hookiem myszy; ścieżka poprawiona w przeglądzie (odsunięcie i przywrócenie odłożone z callbacku `WH_MOUSE_LL` na timer wątku Input, DW-263) i zamknięcie przy żyroskopie w ruchu nie mają pomiaru na żywo. Do tego: (1) po ponownym otwarciu w rundzie `back` kontrola od razu przestawia kursor, więc nie zapisuje, czy przywrócenie zadziałało (`cursor-restored` z dryfem ≤ 1 px od `cursor-before-done`); (2) próbka negatywna po 2,5 s jest krótsza niż kontrola pozytywna (3 s), a jedna próbka nie widzi podglądu, który zaczął się i zgasł, ani wejścia hovera w kartę w czasie wyścigu z decyzji 6 (próbkowanie co ~100 ms albo rejestrator `pointerover` kart od zamknięcia do +3 s); (3) runda `done` nie sprawdza fokusu na „Gotowe” przed `ok`; (4) punkt CSS kursora poza `0..innerWidth/innerHeight` daje `inCard` false bez pomiaru; (5) `cursorFlags` 0 po „Gotowe” i 1 po Back nie są wyjaśnione ani asertowane (czy odsunięcie pokazuje kursor w rogu); (6) kontrola nie asertuje, że kursor stoi w rogu monitora +2 px, a jej własny parking to róg okna przeglądarki. Przegląd nie zmieniał kontroli, bo nie mógł jej uruchomić na żywo.
owner: epic-deploy-resilience
status: done 2026-11-26
resolution: poprawione w części pomiaru, krok 7 nie jest wyłączany: kontrola pozytywna `preview-control` zatrzaskuje hover i podgląd po wszystkich próbkach (`Get-PreviewControlProblems`; modal podglądu zasłania kartę, więc ostatnia próbka sama nie ma hover, czerwień z 11.16); próbka po zamknięciu to seria co 100 ms do 3 s (`Measure-AfterCloseSamples`, `Get-AfterCloseSampleProblems`: podgląd albo hover w którejkolwiek próbce to problem, punkt CSS poza widokiem strony to „not measured”, pole `inView` w `Get-CssPointFacts`). Odrzucone z powodem: zamknięcie z poruszanym kursorem i przywrócenie kursora po ponownym otwarciu (od 8.23 produkt ani nie odsuwa, ani nie przywraca kursora; ruch kursora przy zamkniętej OSK zgodnie budzi stronę, więc nie ma reguły do zmierzenia), punkt 3 (`Wait-OskClosed -Reason done` już dowodzi, że zamknęło „Gotowe”), punkt 5 (`handleZero` jest asertowane, `cursorFlags` tylko zapisywane), punkt 6 (parkowania w rogu monitora nie ma od 8.23). Przypadki `-SelfTest` `dw276-*` w `tools/check-run-entries.ps1` (przebieg z 11.16 przechodzi) [ticket 11.17, 2026-11-26 (auto)]
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-deploy-resilience` (był: bmad-build (kontrola) i fp-e2e (przebieg z rundą z drganiem `Move-CursorBy` od chwili przed zamknięciem do 1 s po nim)); odporność, kontrole `tools/check-*` i testy bez Win32 przy okazji kolejnej zmiany; przegląd kontroli OSK i Netflixa. Przywrócenia kursora już nie ma (8.23); zostaje część o próbce kontroli.
Update 2026-11-26 (auto), budowa 11.17 [ticket 11.17], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte; krok 7 na żywo w etapie E2E.

### DW-277: Przywrócenie kursora wymaga, żeby stał ±1 px od punktu odsunięcia, a stan odsunięcia nie wygasa; przy pilocie z żyroskopem w spoczynku żadna z tych granic nie była mierzona.
origin: niezależny przegląd ticketu 8.15 (sesja Review 8.15, 2026-11-15 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.App/Platform/Input/ClipCursorGate.cs (`RestoreTolerancePx`, `_parkedAt`, `_cameFrom`, `RestoreCursor`)
source_spec: epic-osk, ticket 8.15 (decyzja 5 planu, R5)
severity: low (unverified)
reason: Jeśli żyroskop pilota dryfuje w spoczynku o więcej niż 1 px, przywrócenie prawie nigdy nie zadziała i `ClipCursor` przy ponownym otwarciu przyciągnie kursor z rogu monitora do rogu prostokąta okna, poza zaokrąglony region (8.18), czego decyzja 5 miała uniknąć. W drugą stronę: stan odsunięcia trwa do następnego `osk`, więc kursor odłożony godziny później ±1 px od rogu zostałby przeniesiony. Przegląd dodał tylko warunek, że zapamiętane miejsce musi leżeć w nowym prostokącie okna. Granica tolerancji i ewentualne wygasanie stanu wymagają pomiaru drgań żyroskopu na UM760.
owner: bmad-build (pomiar dryfu żyroskopu przy odbiorze, ewentualna tolerancja albo okno czasowe)
status: done 2026-11-24
Update (2026-11-15 (auto), [ticket 8.20], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): odroczenie przywrócenia w hooku nie zależy już od samego `_parkedAt`: wymaga, żeby punkt zdarzenia stał ±1 px od punktu odsunięcia i żeby miejsce powrotu leżało w nowym prostokącie okna, i trwa najwyżej 100 ms (`RestoreDeferralLimitMs`), po czym bramka zapomina przywrócenie bez ruchu kursora i zakłada clip. Tolerancja ±1 px i wygasanie `_parkedAt` między zamknięciem a otwarciem dalej czekają na pomiar dryfu żyroskopu na UM760. `status: open`.
Update (2026-11-15 (auto), [ticket 8.23], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): nieaktualne: przywrócenie kursora, punkt odsunięcia (`_parkedAt`, `_cameFrom`, `RestoreTolerancePx`) i odroczenie clipu zniknęły razem z odsunięciem, więc nie ma już granicy ±1 px ani dryfu żyroskopu, który by je rozstrzygał. Clip zaczepia wtedy, gdy punkt (`pt` zdarzenia w hooku, `GetCursorPos` poza nim) leży w zwężonym prostokącie, i nic nie przesuwa kursora.
resolution: nieaktualne: przywrócenie kursora i punkt odsunięcia zniknęły w 8.23, więc nie ma granicy ±1 px
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte; nieaktualne: przywrócenie kursora i punkt odsunięcia zniknęły w 8.23, więc nie ma granicy ±1 px.

### DW-278: Czas przytrzymania myszy w OSK liczy się od obsłużenia komunikatu na wątku okna, nie od chwili wejścia, więc zajęty wątek może zamienić szybki klik w długi klik.
origin: niezależny przegląd ticketu 8.16 (sesja Review 8.16, 2026-11-15 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.App/Platform/Window/WindowOskPort.cs (`OnPointer`, `_panel.Pointer(pointer, _nowMs())`), src/MediaStation.App/Shell/OskWindow.xaml.cs (`RaisePointer` pomija `MouseEventArgs.Timestamp`)
source_spec: epic-osk, ticket 8.16 (AD-8 „Przytrzymanie w `osk`”, Design Notes planu)
severity: low (unverified)
reason: Down i Up dostają czas `Environment.TickCount64` w chwili obsłużenia, a nie `MouseEventArgs.Timestamp`. Gdy wątek okna (to `app.Dispatcher`) stoi dłużej niż `longPressMs` między Down a Up, zwolnienie wygląda na spóźnione i staje się długim klikiem: `a` otwiera rząd zamiast wpisać literę, „Gotowe” nie zamyka. Zdanie z Design Notes, że wynik „nie zależy od drgań `DispatcherTimer`”, jest prawdziwe tylko przy zerowym opóźnieniu kolejki; AD-8 „Ryzyka przyjęte” mówi o spowolnieniu serii, nie o zamianie kliku. Poprawka: nieść `Timestamp` w `OskPointerEvent` (rozwinięty do skali `TickCount64`) i podawać go jako `nowMs`. Na E2E 8.16 nie zaobserwowano.
owner: architecture (Winston)
status: open
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `architecture (Winston)` (był: bmad-build (zmiana w panelu OSK), Winston (zdanie w AD-8 „Ryzyka przyjęte”, jeśli zostaje)); Winston: rozstrzygnięcie w AD-8, AD-9, AD-13 albo AD-14; zapis właściciela przy zamknięciu epic-osk, bez edycji architektury.

### DW-279: Seria kasowania z przytrzymania nie zna długości pola ani zaległości ujścia: po opróżnieniu pola wysyła dalej Backspace, a przy celu `foreground` trafia on do aplikacji natywnej.
origin: niezależny przegląd ticketu 8.16 (sesja Review 8.16, 2026-11-15 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.App/Shell/OskPanelController.cs (`Tick`), src/MediaStation.App/Shell/OskPanelModel.cs (OK `repeat`), src/MediaStation.App/Platform/Window/WindowOskPort.cs (`Perform`, `Delete`), src/MediaStation.App/Hosts/Browser/BrowserHost.TextSink.cs (`DeleteBackwardAsync` bez czekania)
source_spec: epic-osk, ticket 8.16 (AD-8 „Ryzyka przyjęte”)
severity: low (unverified)
reason: AD-8 przyjmuje, że zgubione zwolnienie kasuje do `MaxRepeatHoldMs` („w praktyce całe pole”). Nie omawia dwóch skutków: (1) przy celu `foreground` każdy krok to `VK_BACK` przez `SendInput`, a w aplikacji natywnej Backspace po pustym polu może znaczyć „wstecz” albo „poziom wyżej”, więc zablokowane przytrzymanie może nawigować w aplikacji; (2) seria myszy nie czeka na zakończenie poprzedniego kasowania (CDP), więc przy wolnym rendererze Netflixa kasowania mogą zostać zastosowane po zwolnieniu. Kontrola 8.16 dostała górną granicę liczby kasowań (`$MaxHoldDeletions`), ale nie mierzy chwili zaraz po zwolnieniu. Do rozważenia: krótsza granica serii kasowania niż 60 s, koniec serii przy zmianie okna `foreground`, najwyżej jedno kasowanie w locie.
owner: architecture (Winston)
status: open
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `architecture (Winston)` (był: Winston (czy to ryzyko przyjęte), bmad-build (granica serii albo przeciwciśnienie)); Winston: rozstrzygnięcie w AD-8, AD-9, AD-13 albo AD-14; zapis właściciela przy zamknięciu epic-osk, bez edycji architektury.

### DW-280: Kontrola na żywo 8.16 nie trzyma OK na „Gotowe”, nie wyprowadza kursora z okna w trakcie serii i nie robi przytrzymania krótszego od progu.
origin: niezależny przegląd ticketu 8.16 (sesja Review 8.16, 2026-11-15 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: tools/check-osk-netflix.ps1 (kroki 4.7 i 4c)
source_spec: epic-osk, ticket 8.16 (AC 3, macierz planu: koniec serii myszy przy `Leave`)
severity: low (unverified)
reason: AC 3 mówi „mysz albo OK trzymane ponad próg na Gotowe”, a na żywo biegnie tylko mysz (4.7b); OK na „Gotowe” pokrywają testy modelu i polityki. Koniec serii przy `MouseLeave` ma test zachowania okna (`OskWindowHitTestTests`, przegląd 8.16) i testy kontrolera, ale żaden krok na żywo nie wyprowadza kursora z okna w trakcie serii (przy `ClipCursor` wyjście jest możliwe tylko przez zaokrąglone rogi). Żaden krok nie trzyma przycisku krócej od progu, a dłużej od `repeatIntervalMs`, co wykryłoby zamienione progi na żywo (w kodzie broni tego teraz wiązanie argumentów po nazwie w `CompositionRoot` i test źródła). Kroki wymagają chodzenia fokusem i geometrii, których przegląd nie mógł uruchomić.
owner: epic-deploy-resilience
status: done 2026-11-26
resolution: poprawione: nowe podkroki `tools/check-osk-netflix.ps1`: 4.7d OK trzymane `longPressMs` + 300 ms na „Gotowe” (`ok-hold-done`, `Get-DoneHoldProblems`, wspólne z 4.7b), 4.7e przycisk na „Usuń” w serii, zaczep zdjęty i kursor poza oknem w trakcie serii (`cursor-series-exit`, `Get-SeriesExitProblems`: najwyżej jedno usunięcie po wyjściu, żadne po puszczeniu poza oknem, strona bez kliku, zaczep wraca), 4.7f przycisk na „Usuń” `(repeatIntervalMs + longPressMs) / 2` ms (`cursor-hold-short`, `Get-ShortHoldProblems`: jedno usunięcie, bez wpisu `hold`). Przypadki `-SelfTest` `dw280-*` w `tools/check-run-entries.ps1`. Jeśli 4.7e wyjdzie czerwony na żywo przy zielonych testach okna (`OskWindowHitTestTests`), E2E zapisuje to jako nowy wpis produktu [ticket 11.17, 2026-11-26 (auto)]
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-deploy-resilience` (był: bmad-build (kontrola) i fp-e2e (przebieg)); odporność, kontrole `tools/check-*` i testy bez Win32 przy okazji kolejnej zmiany; przegląd kontroli OSK i Netflixa.
Update 2026-11-26 (auto), budowa 11.17 [ticket 11.17], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte; podkroki na żywo w etapie E2E.
Update 2026-11-26 (auto), Dev 11.17 (próba 2) [ticket 11.17], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): E2E próba 1: 4.7e wyszedł czerwony na żywo przy zielonych testach okna, jak przewidziano; to produkt, wpis DW-339 (seria nie kończy się przy wyjściu kursora ani przy puszczeniu poza oknem). Kontrola nazywa go jako `KNOWN RED (DW-339)`; reszta 4.7e (seria biegnie, każdy znak to wpis, brak kliku strony, zaczep wraca) zostaje problemem; 4.7d i 4.7f bez zmian.

### DW-281: `OnPageTextFocus` i `ForgetTextFocusOfEndedApps` odrzucają stany listą zakazanych (`NotRunning`, `Stopping`, `Failed`), bez `Unavailable`, więc aplikacja `web` w `Unavailable` przyjęłaby fakt pola tekstowego.
origin: niezależny przegląd ticketu 8.17 (sesja Review 8.17, 2026-11-15 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.Core/Orchestrator/Orchestrator.TextFocus.cs (linie 32 i 79)
source_spec: epic-osk, ticket 8.17 (AD-10 „Typ bez hosta”, macierz planu: fakty hostów w `Unavailable` ignorowane)
severity: low (nieosiągalne dziś)
reason: Plan 8.17 twierdzi, że handlery same ignorują `Unavailable`, bo działają na jawnie wymienionych stanach; tekstowy handler działa odwrotnie (lista zakazanych). Dziś nieosiągalne: `HostSelection.For(Web)` zawsze daje `Browser`, więc `web` nigdy nie wchodzi w `Unavailable`. Gdy typ `web` dostanie wariant bez hosta albo zbiór przestanie pochodzić z `For`, dopisać `Unavailable` do obu warunków (albo zamienić je na listę dozwolonych `Starting`/`Foreground`/`Background`) z testem.
owner: epic-deploy-resilience
status: done 2026-11-26
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-deploy-resilience` (był: bmad-build); odporność, kontrole `tools/check-*` i testy bez Win32 przy okazji kolejnej zmiany; przegląd kontroli OSK i Netflixa.
resolution: budowa 11.16 [ticket 11.16, 2026-11-26 (auto)]: oba warunki (`OnPageTextFocus`, `ForgetTextFocusOfEndedApps`) używają jednej listy dozwolonych `Orchestrator.RemembersTextFocus` (`Starting`, `Foreground`, `Background`), więc `Unavailable` i każdy stan dodany później jest domyślnie odrzucany. Testy: `OrchestratorTextFocusTests` (`web` w `Unavailable` przez `StartedWithHosts` bez hosta `Web`; lista po `Enum.GetValues<AppLifecycleState>()`). Dziś nieosiągalne w produkcie, więc dowodem jest test.
Update 2026-11-26 (auto), budowa 11.16 [ticket 11.16], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte.

### DW-282: Wiązanie zbioru typów z hostem w `CompositionRoot` (ten sam `MEDIASTATION_DEV_HARNESS` dla Orchestratora i `BuildHosts`) pilnuje tylko test tekstu źródła.
origin: niezależny przegląd ticketu 8.17 (sesja Review 8.17, 2026-11-15 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.App/CompositionRoot.cs (`harnessValue`, `new CoreOrchestrator(..., HostSelection.HostedTypes(harnessValue))`), tests/MediaStation.Core.Tests/CompositionRootStartupOrderTests.cs
source_spec: epic-osk, ticket 8.17 (AD-10 „Skąd Orchestrator wie”)
severity: low
reason: Zgubienie argumentu (domyślne `null` = każdy typ ma host) przy refaktoryzacji wraca do błędu 8.17 (`Starting → Failed`, `warn startWithoutHost`, 45 s `Stopping`), a test regexu na źródle może tego nie złapać. Dziś wiązanie potwierdził E2E 8.17 na opublikowanym produkcie, ale żadna kontrola na żywo go nie powtarza. Do rozważenia: mała fabryka `CompositionRoot.CreateOrchestrator(config, time, lookup, harnessValue)` z testem zachowania (`LaunchApp("moonlight-pc")` → `Unavailable` dla `null`, `Starting` dla `"1"`), albo krok `unavailable` w `tools/check-smoke.ps1`. AD-10 zapisuje tę lukę świadomie.
owner: epic-moonlight-native
status: done 2026-11-29
resolution: `HostSelectionTests.The_production_orchestrator_starts_a_tile_of_every_hosted_type` sprawdza zachowanie (kafelek każdego typu startuje), nie tekst źródła, a `harnessValue` nie istnieje od 10.3 (Update Dev 10.12)
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-moonlight-native` (był: bmad-build (fabryka i test) albo Winston (czy luka zostaje przyjęta)); foreground `TextSink`, OSK w Plexie i UI Moonlighta, test Notatnika (DW-301: jeden właściciel, R5-A4) i kafelek bez hosta.
Update 2026-11-25 (auto), Dev 10.12, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): `harnessValue` nie istnieje od 10.3, a `HostSelectionTests.The_production_orchestrator_starts_a_tile_of_every_hosted_type` sprawdza zachowanie (kafelek każdego typu startuje), nie tekst źródła. Do zamknięcia przez Sofię.
Update 2026-11-29 (auto), Sofia, zamknięcie epic-moonlight-native, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte; `HostSelectionTests.The_production_orchestrator_starts_a_tile_of_every_hosted_type` sprawdza zachowanie (kafelek każdego typu startuje), nie tekst źródła, a `harnessValue` nie istnieje od 10.3 (Update Dev 10.12).

### DW-283: EXPERIENCE (State Patterns → Unavailable) mówi, że `RestartApp` w `Unavailable` to „nowa próba → Unavailable”, a AD-10, że „nic się nie zmienia”; budowa 8.17 idzie za AD-10.
origin: niezależny przegląd ticketu 8.17 (sesja Review 8.17, 2026-11-15 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: _bmad-output/initiative-mediastation-mvp/ (EXPERIENCE.md, State Patterns → Unavailable; architektura AD-10)
source_spec: epic-osk, ticket 8.17 (Design Notes planu)
severity: low
reason: Obserwowalny stan jest ten sam (`unavailable`), ale EXPERIENCE sugeruje nowy krok (snapshot, wpis w logu), którego kod nie daje. Plan odbioru UM760 albo przyszły ticket zbudowany z EXPERIENCE może oczekiwać nowej próby. Wyrównać brzmienie EXPERIENCE z AD-10.
owner: ux (Sally)
status: open
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `ux (Sally)` (był: Sally (EXPERIENCE)); Sally: EXPERIENCE albo DESIGN; zapis właściciela przy zamknięciu epic-osk, bez edycji UX.

### DW-284: Wciśnięcie, które przychodzi, zanim okno OSK stanie się widoczne, nie ma ważnego prostokąta i przechodzi do strony.
origin: plan ticketu 8.20 (sesja Plan 8.20, 2026-11-15 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.App/Platform/Window/WindowOskPort.cs (`OnShow` w kolejce Dispatchera), src/MediaStation.App/Platform/Input/ClipCursorGate.cs (`state.IsValid`), AD-8 „Ważny prostokąt”
source_spec: epic-osk, ticket 8.20 (decyzja 5 planu), AD-8
severity: low (unverified)
reason: Wiersz `osk` z `clipHwnd` jest już w routingu, ale okno jeszcze nie jest pokazane (`WindowOskPort.OnShow` czeka w kolejce wątku UI), więc `GetWindowRect` daje okno niewidoczne i prostokąt jest nieważny: bez clipu i bez prostokąta bramki kliku wciśnięcie przechodzi do strony (AD-8 „Ważny prostokąt”: bez ważnego, zmierzonego prostokąta nic nie jest połykane). Luka trwa milisekundy i jest starsza niż 8.15 i 8.20; ticket 8.20 jej nie zmienia, bo to zmiana reguły AD-8, nie bramki. To ten sam scenariusz „pierwszy klik po ponownym otwarciu” co w 8.20, tylko z oknem jeszcze niewidocznym w chwili zdarzenia: poprawka 8.20 (prostokąt bramki w odroczeniu) działa dopiero od zmierzenia okna jako ważnego, więc AC1 tego ticketu nie domyka tego wariantu. Wciśnięcie w tej chwili zdejmuje fokus z pola i zamyka OSK z `textFocusLost` (DW-227), ale tylko jeśli ktoś kliknie w ciągu kilku ms od otwarcia. Nie zaobserwowane.
owner: architecture (Winston)
status: open
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `architecture (Winston)` (był: Winston (AD-8: czy wiersz `osk` bez widocznego okna ma połykać wciśnięcia), potem bmad-build); Winston: rozstrzygnięcie w AD-8, AD-9, AD-13 albo AD-14; zapis właściciela przy zamknięciu epic-osk, bez edycji architektury. `reason` odwołuje się do odroczenia 8.20, które 8.23 usunęło; pytanie o wiersz `osk` bez widocznego okna zostaje u Winstona.

### DW-285: Back pilota przy otwartej klawiaturze w Netflixie zamyka klawiaturę i dodatkowo cofa do ekranu głównego MediaStation (`oskClosed` `reason=exit`, `ShowShell`), zamiast zostać w Netflixie.
origin: odbiór epic-osk runda 2 na UM760, wiersz B11 (2026-11-15, HEAD 776bb05), uwaga użytkownika, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: obserwacja z odbioru; log `%LOCALAPPDATA%\MediaStation\logs\mediastation-2026-11-15.jsonl`, 10:55:08.451Z–10:55:08.470Z (bez diagnozy przyczyny)
source_spec: epic-osk, Done when 2 i 4 (zamykanie Backiem), R-zamykanie; plan `epic-osk-um760-acceptance-2.md` wiersz B11
severity: medium (unverified: użytkownik nie powtórzył wady w kolejnej próbie, 2026-11-15)
reason: Użytkownik, otwierając klawiaturę z wyszukiwarki Netflixa (ekran główny) i naciskając Back na swoim pilocie (G20S Pro), dostał zamknięcie klawiatury i powrót do MediaStation Home zamiast pozostania w Netflixie z samą zamkniętą klawiaturą. Słowa użytkownika: „Back nie tylko zamyka klawiaturę odpaloną na głównym ekranie neflixa (wyszykiwarka) - w dodatku cofa on MediaStation, przez co cofamy się do MediaStation Home, zamiast pozostać w Netflixie tylko z wyłączoną klawiaturą.” W logu od 10:55:08.451Z: `appStateChanged` netflix foreground→background `cause=Action`, `oskClosed` `reason=exit` (showId 6), `windowCommand` `ShowShell` `completed`, `foregroundChanged` `owner=shell`; w trybie `osk` wpis `action` nie powstaje (AD-13), więc log nie nazywa naciśniętego klawisza. W B13 (ten sam build, ta sama sesja) Back wstrzyknięty przez agenta (`source=keyboard`) zamknął klawiaturę z `reason=back` i Netflix został na wierzchu; wada zaobserwowana tylko z Backiem pilota użytkownika. Użytkownik (po części 2): „Nie udało mi się powtórzyć przed chwilą zgłoszonego błędu, gdzie Back na klawiature zamykał klawiaturę ORAZ cofał ekran do home MediaStation. Nie wiem co powodowało, że ten przycisk tak działał przy poprzedniej próbie.” Przyczyna i klawisz (Back czy Home) nie są ustalone; log z 10:55:08Z (`reason=exit`) nie nazywa klawisza. Odbiór: B11 niezaliczony, zapisany jako zaobserwowany.
owner: bmad-build (ticket z wiersza B11), Winston (jeśli rozstrzygnięcie dotyczy mapowania klawisza Back pilota w AD-13)
status: done 2026-11-24
Update (2026-11-15 (auto), [ticket 8.21], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): przyczyna z logu i kodu. Wiersz 20867 `mediastation-2026-11-15.jsonl` to jedna Action `{"kind":"home","phase":"press","source":"remote"}` o 10:55:08.450Z, w trybie `osk`, bez wcześniejszego `oskActionApplied` z `close` ani `staleShowId`; zaraz po niej idą `appStateChanged cause=Action`, `oskClosed reason=exit` i `ShowShell`. Kod daje `home` i `remote` tylko z pary VK 0xAC + Consumer 0x0223 do 50 ms z flagą `injected` (`InputPolicy.ResolveSource`); żadna droga nie zamienia 0xA6 ani 0x0224 w `home`. Zdanie „w trybie `osk` wpis `action` nie powstaje” jest nieprawdziwe dla Home i `Keyboard` (AD-13 zostawia je w logu), a zdanie „log nie nazywa klawisza” było błędne: log nazwał Action `home`. Hipotezy (b) dwie Action z jednego naciśnięcia i (c) wyścig `source=remote` odpadają; zostaje (a): pilot wysłał AC Home. Nie wiadomo, czy użytkownik nacisnął Home, czy przycisk Back pilota wysłał Home. Produkt zrobił to, co R6 każe zrobić przy Home. Zachowanie Back i Home nie zmienia się (kryterium 3 ticketu 8.21). Zbudowane: `oskClosed` ma pole `action` (`back`, `home`, `keyboard`, `done`; brak przy `textFocusLost` i wyjściu bez Home), test `InputHubOskBackTests` na prawdziwym `InputHub` (przez szwy), `InputPolicy` z `input.json` i `Orchestrator` dla każdego kodu `back` i `home` (0xA6, 0xAC, 0x1B, 0x24, pad `b`, `gamepadHome`), a `tools/check-osk-netflix.ps1` sprawdza `action` i brak `ShowShell` po Back. Punkt następnego odbioru na UM760: Back pilota przy otwartej klawiaturze kilka razy; oczekiwane `oskClosed` `back`/`back`. Każde `action=home` ze `source=remote` w trakcie próby Back to sprzęt (przycisk wysyła AC Home) albo pomyłka przycisku; rozstrzyga to użytkownik. Wpis zostaje `open` do odbioru.
resolution: zbudowane i zweryfikowane w E2E 8.21: przyczyną była Action `home` z pilota, produkt zachował się według R6; `oskClosed` ma pole `action`; epika przyjęta przez użytkownika 2026-11-23; odbiór rundy 3 przerwany przez użytkownika, części bez pokazu to ryzyko przyjęte przez niego
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte; zbudowane i zweryfikowane w E2E 8.21: przyczyną była Action `home` z pilota, produkt zachował się według R6; `oskClosed` ma pole `action`; epika przyjęta przez użytkownika 2026-11-23; odbiór rundy 3 przerwany przez użytkownika, części bez pokazu to ryzyko przyjęte przez niego.

### DW-286: Przycisk Klawiatura (F2) działa tylko jako zamykanie; użytkownik chce, żeby otwierał i zamykał klawiaturę zawsze, także bez fokusu na polu tekstowym.
origin: odbiór epic-osk runda 2 na UM760, wiersz B14 (2026-11-15, HEAD 776bb05), uwaga użytkownika po części 2, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: obserwacja z odbioru; kontrakt R8 epiki (F2 bez pola: `oskIgnored` `reason=noTextFocus`), EXPERIENCE (przycisk Klawiatura), AD-13
source_spec: epic-osk R8, Done when 6; plan `epic-osk-um760-acceptance-2.md` wiersz B14
severity: medium (zmiana wymagania, nie regresja: B14 przeszedł skrypt zgodnie z dotychczasowym kontraktem)
reason: Skrypt B14 zaliczył zgodnie z kontraktem R8 (F2 bez pola nic nie otwiera: `oskIgnored` `noTextFocus` x1; F2 przy otwartej klawiaturze zamyka: `oskClosed` `reason=keyboard` x1). Użytkownik uważa to za wadę, dosłownie: „Przycisk klawiatura powinien otwierać klawiaturę bez względu na to, czy jesteśmy focusem na polu tekstowym - on powinien ją otwierać i zamykać zawsze w każdej sytuacji. Aktualnie widzę że służy tylko do zamykania.” Wiersz B14 zapisany z `user: fail` obok zielonego skryptu. Decyzja o zmianie R8 (co robi przycisk bez pola: otwiera klawiaturę nad czym?) należy do Sofii i Sally.
owner: Sofia (zmiana wymagania R8), Sally (EXPERIENCE), potem bmad-build
status: done 2026-11-24
Update 2026-11-15 (auto), Sally, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): EXPERIENCE zapisane (Interaction Primitives → OSK → „Klawiatura bez pola”, State Patterns, Back, Handoff; DESIGN `osk-hint`; decyzje w `description` wpisu 25). Klawiatura otwiera i zamyka OSK zawsze, także nad stroną bez pola i nad ekranem głównym. Bez pola tekst nie trafia nigdzie, a panel pokazuje wskazówkę. Pole, które pojawi się przy otwartej OSK, OSK przejmuje bez zamykania, a na Netflixie `search` Klawiatura oddaje fokus polu wyszukiwania. `textFocusLost` (DW-227) zamyka tylko OSK z polem. Dalej Winston (AD-8 wiersz `Keyboard`, AD-7, AD-9), potem budowa 8.25.
Update 2026-11-15 (auto), Amelia, [ticket 8.25], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zbudowane według AD-8 „Klawiatura bez pola” i AD-9 „Wskazówka bez pola” (Winston): `Keyboard` otwiera OSK zawsze (`oskOpened field=false` bez pola, bez `oskIgnored`), zamyka ją zawsze, a nad ekranem głównym snapshot niesie `shellOsk`. Bez pola znaki idą tylko do panelu (żadnego `TextSink`, bez `textInsertDropped`), późne pole daje `SetOskTarget` i `oskFieldGained`, a DW-227 zamyka tylko OSK z polem. Bez zmiany `web/page` (DW-299). B14 do sprawdzenia w następnym odbiorze UM760 (EXPERIENCE: F2 na `browse`, `search` i ekranie głównym, wskazówka widoczna, ring i kafelek wracają).
resolution: zbudowane w 8.25 (R8, AD-8 „Klawiatura bez pola”); epika przyjęta przez użytkownika 2026-11-23; odbiór rundy 3 przerwany przez użytkownika, części bez pokazu to ryzyko przyjęte przez niego
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte; zbudowane w 8.25 (R8, AD-8 „Klawiatura bez pola”); epika przyjęta przez użytkownika 2026-11-23; odbiór rundy 3 przerwany przez użytkownika, części bez pokazu to ryzyko przyjęte przez niego.

### DW-287: Przy otwieraniu klawiatury kursor skacze w okno klawiatury (nad miniaturkę wyników, która zaczyna grać); użytkownik chce, żeby kursor w ogóle nie zmieniał położenia, a odsunięcie w lewy górny róg po zamknięciu ocenia jako obejście.
origin: odbiór epic-osk runda 2 na UM760, część 2 (po wierszach B12 i B13) i B16–B22 (2026-11-15, HEAD 776bb05), uwaga użytkownika, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: obserwacja z odbioru; AD-8 (kursor w oknie klawiatury, clip, odsunięcie po zamknięciu), wpisy 8.15 i 8.20, DW-263, DW-277; zrzuty `%TEMP%\ms-accept\b12-open.png` (miniaturka z podglądem w prawym górnym rogu okna klawiatury) poza repo
source_spec: epic-osk R5 i R14, plan wiersze B16–B22
severity: medium (zmiana wymagania co do kursora; nie regresja kontraktu 8.15)
reason: Użytkownik (dosłownie): „kiedy otwieram klawiaturę klikając ok na polu wyszukiwania netflix, kursor przechodzi w miejsce górnego prawego rogu ramki klawiatury co umieszcza go nad jedną z miniaturek Netflix w wynikach wyszukiwania co uruchamia autoodtwarzanie tej miniaturki. Uważam, że kursor nie powinien w ogóle zmieniać swojego położenia podczas otwierania klawiatury. Najlepiej jakby on cały czas był w miejscu, gdzie został pozostawiony. Po zamknięciu klawiatury kursor przenosi się w górny lewy róg ekranu i nie powoduje żadnego autoodtwarzania, ale to ma feeling bardziej workaroundu, a nie docelowego rozwiązania.” Na zrzucie `b12-open.png` zaraz po otwarciu klawiatury widać miniaturkę z podglądem pod prawym górnym rogiem okna klawiatury. To jest sprzeczne z decyzją (auto) planu 8.15 (kursor odsuwany po zamknięciu i wracający w okno po otwarciu, DW-263/DW-277), którą D1 użytkownik wcześniej zostawił bez uchylenia; teraz zgłasza zastrzeżenie. Wiersze B16–B22 jeszcze nie przeszły w tej rundzie.
owner: Sofia (zmiana wymagania R5/R14), Winston (AD-8), Sally (EXPERIENCE), potem bmad-build
status: done 2026-11-24
Update (2026-11-15 (auto), [ticket 8.23], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): zbudowane według AD-8 „Kursor stoi tam, gdzie go zostawiono” (Winston): otwarcie OSK nie przesuwa kursora, bo clip zaczepia dopiero z punktem kursora w zwężonym prostokącie okna, a bramka kliku to prostokąt okna także przed zaczepem (klik poza oknem połykany, R5, R6). Podgląd pod kursorem nie startuje, bo strona nie dostaje najechania od ukrytego kursora ani przy otwartej klawiaturze (drugi arkusz `:not(:root) { pointer-events: none !important; }`). Punkt odbioru UM760: kursor nad miniaturką wyników przy otwarciu klawiatury zostaje na miejscu, miniaturka nie gra, a pierwszy ruch myszy pokazuje kursor i najechanie. Status zostaje `open` do odbioru epiki.
resolution: zbudowane w 8.23 (R14, AD-8 „Kursor stoi tam, gdzie go zostawiono”); epika przyjęta przez użytkownika 2026-11-23; odbiór rundy 3 przerwany przez użytkownika, części bez pokazu to ryzyko przyjęte przez niego
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte; zbudowane w 8.23 (R14, AD-8 „Kursor stoi tam, gdzie go zostawiono”); epika przyjęta przez użytkownika 2026-11-23; odbiór rundy 3 przerwany przez użytkownika, części bez pokazu to ryzyko przyjęte przez niego.

### DW-288: Kursor w dolnych rogach okna klawiatury (poza zaokrąglonym regionem) uruchamia podgląd miniaturki Netflixa pod oknem, choć klik w rogu jest połykany.
origin: odbiór epic-osk runda 2 na UM760, wiersz B23 (2026-11-15, HEAD 776bb05), uwaga użytkownika, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: obserwacja z odbioru; AD-8 „Narożniki” (połykanie kliku w rogu poza regionem, plan 8.18, DW-265, DW-273), DW-263
source_spec: epic-osk, plan `epic-osk-um760-acceptance-2.md` wiersz B23
severity: medium (działanie niepożądane wg użytkownika; klik w rogu działa zgodnie z kontraktem)
reason: Użytkownik ustawił kursor żyroskopu w czterech rogach okna klawiatury i naciskał OK. Klik w rogach nie robił nic (pageClicks 0, klawiatura zostawała), ale w dolnych rogach pod oknem leżały miniaturki Netflixa, a samo najechanie kursorem na rogu uruchamiało odtwarzanie podglądu miniaturki. Słowa użytkownika: „na dolnych rogach okna klawiatury, pod którymi były miniaturki netflix, kursor powodował rozpoczęcie odtwarzania miniaturki. To działanie niepożądane. Kliknięcia w tych miejscach nie powodowały żadnej akcji.” Rogi leżą poza zaokrąglonym regionem okna, więc ruch kursora trafia do strony; połykany jest tylko klik. Bez diagnozy.
owner: Winston (AD-8 Narożniki), Sally (EXPERIENCE), potem bmad-build
status: done 2026-11-24
Update 2026-11-15 (auto), budowa 8.22 [ticket 8.22], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): przyczyna z kodu: clip to cały prostokąt okna (`GetWindowRect`), a okno ma region `CreateRoundRectRgn`, więc kursor w rogu prostokąta stoi nad stroną pod oknem (8.18 połykało tylko klik). Mechanizm: `ClipCursor` dostaje prostokąt okna zwężony z każdej strony o wcięcie narożnika `d` (najmniejsze `d`, przy którym cztery narożne piksele zwężonego prostokąta leżą w prawdziwym regionie: `ClipCornerInset`, `PointerInput.CornerInsetOf`; na UM760 przy 200% `d` = 13 px, pomiar ok. 8 µs). `Current` i `ClickGate` zostają prostokątem okna, reguła „Narożniki” (AD-8) zostaje siatką; wcięcie `0` bez regionu, przy innej skali, regionie spóźnionym albo błędzie GDI. Test okna (`OskWindowCornerHoverTests`): każdy piksel obwodu clipu ma pod sobą okno OSK (`WindowFromPoint`), także przy otwartym rzędzie wariantów; pada na stanie bez zmiany (336 pikseli), a mutacja `CornerInset = 0` go zwraca. Punkt odbioru na UM760 (B23): kursor żyroskopu w czterech rogach okna nad miniaturkami Netflixa, 3 s, bez podglądu miniaturki; kursor stoi 13 px od rogu prostokąta okna, nie w nim. Status zostaje `open` do odbioru.
resolution: zbudowane w 8.22 (region zaokrąglony i podgląd w rogach); epika przyjęta przez użytkownika 2026-11-23; odbiór rundy 3 przerwany przez użytkownika, części bez pokazu to ryzyko przyjęte przez niego
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte; zbudowane w 8.22 (region zaokrąglony i podgląd w rogach); epika przyjęta przez użytkownika 2026-11-23; odbiór rundy 3 przerwany przez użytkownika, części bez pokazu to ryzyko przyjęte przez niego.

### DW-289: Home przy otwartej klawiaturze (`oskClosed` `reason=exit`) nie odsuwa kursora do lewego górnego rogu; kursor zostaje w oknie klawiatury, choć „Gotowe” i Back odsuwają.
origin: odbiór epic-osk runda 2 na UM760, wiersz B32 (2026-11-15, HEAD 776bb05), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: obserwacja z odbioru; AD-8 / 8.15 (odsunięcie kursora po zamknięciu), 8.9 (Home zamyka klawiaturę), DW-263, R10, `tools/check-osk-netflix.ps1` krok 6
source_spec: epic-osk, plan `epic-osk-um760-acceptance-2.md` wiersz B32 (warunek: po trzecim Home kursor ≤ 8 px od lewego górnego rogu)
severity: medium
reason: Trzy rundy Home wstrzykniętego (OK na kafelku Netflix i otwarcie klawiatury między nimi): `oskClosed` `reason=exit` x3, `windowCommand` `ShowShell` `completed` x3, `foregroundChanged` `owner=shell` x6, `owner=app` netflix x3, `oskOpened` x3, `appLaunch` 0, `oskWindowActivated` 0, czyli sam przebieg Home jest poprawny. Pomiar `osk-clip.ps1 -Expect parked` po trzecim Home: kursor 3372,1611 (wewnątrz okna klawiatury 224,1388-3616,2052), nie w rogu; to samo położenie w dwóch niezależnych przebiegach i po 1, 3 i 5 s od Home; clip zwolniony (0,0,3840,2160). Ten sam pomiar po „Gotowe” (B17) i Back (B20) dał kursor 2,2. Bez diagnozy przyczyny.
owner: bmad-build (ticket z wiersza B32), Winston (jeśli Home ma inne zasady odsunięcia niż Gotowe i Back)
status: done 2026-11-24
Update (2026-11-15 (auto), [ticket 8.23], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): rozstrzygnięte przez zmianę zasady: kursor nie jest odsuwany po żadnym zamknięciu (Gotowe, Back ani Home), więc Home zachowuje się jak pozostałe. Dowód zamiast kodu to rekordy `cursor-still-home-<i>` z kroku 6 `tools/check-osk-netflix.ps1` (`drift` 0 po każdym Home); wynik z E2E zapisuje plan wpisu 8.23, a wpis 8.24 nie wymaga zmiany kodu.
resolution: rozstrzygnięte w 8.23 zmianą zasady (kursor nie jest odsuwany po żadnym zamknięciu); epika przyjęta przez użytkownika 2026-11-23; odbiór rundy 3 przerwany przez użytkownika, części bez pokazu to ryzyko przyjęte przez niego
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte; rozstrzygnięte w 8.23 zmianą zasady (kursor nie jest odsuwany po żadnym zamknięciu); epika przyjęta przez użytkownika 2026-11-23; odbiór rundy 3 przerwany przez użytkownika, części bez pokazu to ryzyko przyjęte przez niego.

### DW-290: Back nie ma okna zlewania, które Home ma (`HomeCoalesceMs` 250): dwa szybkie key-down/key-up 0xA6 zamkną klawiaturę, a drugi Back w trybie `app` + `web` pójdzie do strony, która może wyjść do ekranu głównego MediaStation (`ExitBackToHome`).
origin: ticket 8.21 (DW-285), decyzja 4 planu, 2026-11-15 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.Core/Input/InputPolicy.cs` (`HomeCoalesceMs`, `OnKey`), AD-8 (Back w `osk`, reguła o Back), `src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs` (`OnOskCloseRequested`)
source_spec: epic-osk, ticket 8.21 (DW-285); AD-8
severity: low (unverified)
reason: Obserwacja z budowy 8.21, nie zmierzona na żywo. Home ma okno zlewania `HomeCoalesceMs`, a Back go nie ma: drugie naciśnięcie 0xA6 po zamknięciu klawiatury przez pierwsze trafia w `app` + `web` do strony, a strona może na Back wyjść do shella (`ExitBackToHome`). Objaw byłby podobny do B11 (DW-285), ale z innym logiem: `oskClosed reason=back`, potem `PageBackAnswered` albo `TimerElapsed`, a nie `reason=exit` z `action=home`. W B11 tego nie było. Punkt odbioru, gdy Winston zdecyduje o sprawdzeniu: dwa szybkie Back (dwa naciśnięcia 0xA6 w kilkaset ms) przy otwartej klawiaturze nad Netflixem; objaw to `oskClosed reason=back action=back`, a zaraz potem `appStateChanged` netflix foreground→background albo `ShowShell`. Do rozstrzygnięcia: czy Back po zamknięciu klawiatury ma mieć okno zlewania jak Home. Bez zmiany w 8.21 (zmiana reguły AD-8 o Back należy do Winstona).
owner: architecture (Winston)
status: open
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `architecture (Winston)` (był: Winston (AD-8: okno zlewania dla Back), potem bmad-build); Winston: rozstrzygnięcie w AD-8, AD-9, AD-13 albo AD-14; zapis właściciela przy zamknięciu epic-osk, bez edycji architektury.

### DW-291: Skan „bez shella po Back” (`Get-ShellAfterOskClose`) nie patrzy na `foregroundChanged owner=shell`, więc shell, który wyszedł na wierzch bez `ShowShell` i bez `appStateChanged`, przejdzie kontrolę.
origin: niezależny przegląd ticketu 8.21 (Review 8.21), 2026-11-15 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/MediaStation.Checks.psm1` (`Get-ShellAfterOskClose`), `tools/check-osk-netflix.ps1` (`Assert-NoShellAfterBack`), `tools/check-netflix-dpad/steps-11-search.ps1` (`Close-OskByBack`)
source_spec: epic-osk, ticket 8.21 (DW-285), AC5
severity: low (unverified)
reason: Soczewka adversarial. Skan liczy tylko `windowCommand ShowShell` i `appStateChanged` foreground>background aplikacji. Back, który obsłużyłaby strona albo Edge (zamknięcie albo zminimalizowanie okna), mógłby dać na wierzchu shell z samym `foregroundChanged owner=shell`. Nie dodane w przeglądzie, bo nie da się sprawdzić bez żywego przebiegu, czy `foregroundChanged owner=shell` nie pojawia się w zwykłym przebiegu kontroli po Back (fałszywa czerwień bramki). Do zrobienia: odczyt logów E2E 8.21 (`mediastation-2026-11-15.jsonl`, pid 38836 i 6320) pod kątem `foregroundChanged` w pokazach zamkniętych przez Back, potem trzeci licznik w `Get-ShellAfterOskClose` z przypadkiem w `tools/check-run-entries.ps1`.
owner: epic-deploy-resilience
status: done 2026-11-26
resolution: poprawione: `Get-ShellAfterOskClose` (moduł) liczy też `foregroundChanged` z `owner=shell` w zakresie skanu (`shellForeground`), a `Close-OskByBack` i `Assert-NoShellAfterBack` zgłaszają problem przy `shellForeground` większym od 0. Dowód, że to nie daje fałszywej czerwieni: logi aplikacji z przebiegów linii bazowej (`%LOCALAPPDATA%\MediaStation\logs`): kontrola D-pada z 2026-11-23 (5 zamknięć Backiem), kontrole OSK z 2026-11-23 (2 przebiegi) i z 2026-11-26 (5 przebiegów, w tym zielony z 11.15), po 9 zamknięć Backiem w przebiegu; w każdym `shellForeground` 0. Przypadki `-SelfTest` `dw291-*` w `tools/check-run-entries.ps1` [ticket 11.17, 2026-11-26 (auto)]
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-deploy-resilience` (był: bmad-build (kontrole)); odporność, kontrole `tools/check-*` i testy bez Win32 przy okazji kolejnej zmiany; przegląd kontroli OSK i Netflixa.
Update 2026-11-26 (auto), budowa 11.17 [ticket 11.17], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte.

### DW-292: `oskClosed action=back` nie zawsze znaczy klawisz Back: `WindowOskPort` prosi o zamknięcie `OskCloseKey.Back` sam, gdy pokazanie albo ukrycie okna klawiatury się nie uda.
origin: niezależny przegląd ticketu 8.21 (Review 8.21), 2026-11-15 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs` (`OskCloseAction.Back`, `OnOskCloseRequested`), `WindowOskPort`; AD-8, AD-16
source_spec: epic-osk, ticket 8.21 (DW-285)
severity: low
reason: Soczewka adversarial. Dokumentacja `OskCloseAction.Back` mówi o tym wprost, a `reason=back` miał to samo znaczenie przed 8.21. Dla odbioru UM760 (punkt z DW-285: „oczekiwane `oskClosed back/back`”) samozamknięcie portu po błędzie liczyłoby się jak udany Back; kontrola `check-osk-netflix.ps1` sprawdza też ukrycie okna i `pageOskDelivered`, więc tam to widać, ale sam wpis `oskClosed` tego nie rozróżnia. Rozróżnienie (np. osobne `action` dla zamknięcia przez port) zmienia kontrakt `OskCloseRequested` (AD-16), więc należy do Winstona.
owner: architecture (Winston)
status: open
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `architecture (Winston)` (był: Winston (AD-8, AD-16), potem bmad-build); Winston: rozstrzygnięcie w AD-8, AD-9, AD-13 albo AD-14; zapis właściciela przy zamknięciu epic-osk, bez edycji architektury.

### DW-293: Okno „bez shella po Back” w kontrolach to 1,5 s od zauważenia zamknięcia; najdłuższa droga do `ShowShell` po Back (termin odpowiedzi strony 500 ms, potem wykonawca z ponowieniem i `ForegroundSettleMs` do 2000) może być dłuższa.
origin: niezależny przegląd ticketu 8.21 (Review 8.21), 2026-11-15 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/check-osk-netflix.ps1` (`Assert-NoShellAfterBack`), `tools/check-netflix-dpad/steps-11-search.ps1` (`Close-OskByBack`), `tools/MediaStation.Checks.psm1` (`Get-ShellAfterOskClose -WindowMs`)
source_spec: epic-osk, ticket 8.21, AC5 (1,5 s)
severity: low (unverified)
reason: Soczewki adversarial i edge-case. AC5 planu 8.21 ustala 1,5 s, więc przegląd okna nie wydłużył (każdy Back kosztowałby więcej, a w `check-osk-netflix.ps1` jest ich około dziesięciu). `ShowShell` zalogowany później niż 1,5 s po zamknięciu nie zaczerwieni kontroli. Do rozstrzygnięcia: budżet równy terminowi strony plus najdłuższej drodze wykonawcy (odczyt `settings.json`) i `Wait-For` zamiast jednego odczytu.
owner: epic-deploy-resilience
status: done 2026-11-26
resolution: poprawione: okno „bez shella po Back” to `Get-ShellAfterBackBudgetMs` (moduł): 500 ms terminu strony + `foregroundSettleMs` z `settings.json` (100–2000, inaczej 300) + 500 ms `ReconcileIntervalMs` + 200 ms zapasu, czyli 1500 ms przy domyślnych 300 ms; `Read-ForegroundSettleMs` czyta wartość z konfiguracji. Używają go oba skrypty (`Close-OskByBack`, `Assert-NoShellAfterBack`). Przypadki `-SelfTest` `dw293-*` w `tools/check-run-entries.ps1` (300, 2000, 100, brak i wartość spoza zakresu) [ticket 11.17, 2026-11-26 (auto)]
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-deploy-resilience` (był: bmad-build (kontrole)); odporność, kontrole `tools/check-*` i testy bez Win32 przy okazji kolejnej zmiany; przegląd kontroli OSK i Netflixa.
Update 2026-11-26 (auto), budowa 11.17 [ticket 11.17], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte.

### DW-294: Rachunek porażek `ClipCursorGate` po 8.23: `_failing` zostaje `true` po udanym pomiarze bez zaczepu, a `FailApply` nie zapisuje wyniku `ClipCursor(NULL)`.
origin: niezależny przegląd ticketu 8.23 (Review 8.23), 2026-11-15 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Platform/Input/ClipCursorGate.cs` (`Apply`, gałąź bez zaczepu; `FailApply`, `ReportOnce`)
source_spec: epic-osk, ticket 8.23 (DW-287), AD-8 („raz na przejście w porażkę”)
severity: low
reason: Soczewki edge-case i adversarial. (1) `GetWindowRect` zawodzi (raport, `_failing = true`), potem przychodzi ważny pomiar z kursorem poza oknem: gałąź bez zaczepu wraca bez zerowania `_failing`, więc następna porażka pomiaru albo `ClipCursor` nie da wpisu. Przed 8.23 ważny pomiar zawsze zakładał clip i zerował flagę. Samo zerowanie w tej gałęzi nie wystarczy: po porażce `ClipCursor` kursor wchodzący i wychodzący z okna dawałby wpis przy każdym wejściu, więc poprawka to osobne flagi porażki pomiaru i porażki `ClipCursor`. (2) `FailApply` woła `_apply(null)` i pomija wynik (bez `_releasePending`), a przy trwałej porażce każde zdarzenie myszy w oknie ponawia `ClipCursor` w callbacku hooka; to zachowanie sprzed 8.23 (kod `FailApply` bez zmian). Skutek tylko w logu i w kosztach callbacku, bez ruchu kursora. Nie poprawione w przeglądzie, bo zmiana `src/` wymaga powtórki E2E dla gałęzi, której żywa kontrola nie wywołuje.
owner: epic-deploy-resilience
status: done 2026-11-26
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-deploy-resilience` (był: bmad-build); odporność, kontrole `tools/check-*` i testy bez Win32 przy okazji kolejnej zmiany; przegląd kontroli OSK i Netflixa.
resolution: budowa 11.15 [ticket 11.15, 2026-11-26 (auto)]: `_failing` rozdzielone na `_measureFailing` (zerowane przy każdym udanym pomiarze) i `_applyFailing` (zerowane przy udanym `ClipCursor(rect)` i końcu odcinka); `FailApply` zapisuje wynik `ClipCursor(NULL)` (porażka → `_releasePending`), a raport `clipCursor` niesie `released` i kod pierwszej porażki wywołania. Testy: `ClipCursorGateTests`, `PointerInputTests`, `LogActionSinkTests`.
Update 2026-11-26 (auto), budowa 11.15 [ticket 11.15], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte.

### DW-295: W `osk` z kursorem poza oknem klawiatury (teraz zwykły stan po otwarciu) kółko myszy idzie do strony i przewija wyniki pod klawiaturą.
origin: niezależny przegląd ticketu 8.23 (Review 8.23), 2026-11-15 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.Core/Input/InputPolicy.cs` (`OnPointer`, bramka kliku), `src/MediaStation.App/Platform/Input/ClipCursorGate.cs` (`ClickGate`), AD-8
source_spec: epic-osk, ticket 8.23 (DW-287), AD-8 („Bramka kliku bez zaczepu”), R5, R6
severity: low (unverified)
reason: Soczewka adversarial. Przed 8.23 kursor był przy otwarciu w oknie klawiatury (clip od razu, potem przywrócenie 8.20), więc kółko trafiało w okno. Teraz kursor zostaje poza oknem, bramka kliku połyka tylko wciśnięcie i zwolnienie, a kółko przechodzi; przy arkuszu `pointer-events` cel to `html`, więc przewija się dokument pod klawiaturą. Na żywo nie mierzone (kontrole nie kręcą kółkiem w `osk`). Plan 8.23 zabrania zmiany `InputPolicy.OnPointer`, więc decyzja, czy bramka połyka też kółko poza oknem, należy do Winstona. Punkt odbioru UM760: kółko przy otwartej klawiaturze z kursorem nad wynikami.
owner: architecture (Winston)
status: open
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `architecture (Winston)` (był: Winston (AD-8: kółko poza oknem w `osk`), potem bmad-build); Winston: rozstrzygnięcie w AD-8, AD-9, AD-13 albo AD-14; zapis właściciela przy zamknięciu epic-osk, bez edycji architektury.

### DW-296: Po zamknięciu klawiatury drugi zaufany `mousemove` z inną pozycją budzi oba arkusze, także drganie żyroskopu o 1 px; najechanie i podgląd karty pod kursorem mogą wtedy ruszyć bez zamiaru użytkownika.
origin: niezależny przegląd ticketu 8.23 (Review 8.23), 2026-11-15 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `web/page/runtime/idle-cursor.ts` (`osk(false)`, `moved`, `wake`), AD-8 („Kursor stoi tam, gdzie go zostawiono”), R14
source_spec: epic-osk, ticket 8.23 (DW-287), R14
severity: low (unverified)
reason: Soczewka adversarial. E2E 8.23 dowiodło braku podglądu tylko z myszą w spoczynku (A9, DW-268); ruch pilota `source=remote` jest na liście gałęzi bez przebiegu na żywo. Każda zmiana `screenX/screenY` budzi kursor, więc drżenie żyroskopu G20S przy naciśnięciu Back mogłoby od razu zdjąć arkusz najechania nad kartą, która leżała pod klawiaturą. Do rozstrzygnięcia (Winston, Sally): próg przesunięcia do obudzenia po zamknięciu albo trzymanie arkusza, dopóki kursor nie wyjdzie z dawnego prostokąta klawiatury. Punkt odbioru UM760: zamknięcie Back z pilotem w ręce nad kartą wyników.
owner: architecture (Winston)
status: open
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `architecture (Winston)` (był: odbiór epiki na UM760 (pilot z żyroskopem), potem Winston i Sally); Winston: rozstrzygnięcie w AD-8, AD-9, AD-13 albo AD-14; zapis właściciela przy zamknięciu epic-osk, bez edycji architektury.

### DW-297: EXPERIENCE → Pointer i A22 mówią wciąż „kursor ograniczony do okna OSK (`ClipCursor`)” bez warunku, a po 8.23 clip zaczepia dopiero z kursorem w oknie, kursor nie jest przesuwany, a pierwszy klik albo kółko po bezruchu tylko budzi kursor.
origin: niezależny przegląd ticketu 8.23 (Review 8.23), 2026-11-15 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `_bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md` (Pointer, wiersz „Pointer w OSK”, A22); AD-8 („Ryzyka przyjęte”: „EXPERIENCE → Pointer, Sally”)
source_spec: epic-osk, ticket 8.23 (DW-287), AD-8
severity: low
reason: Soczewka adversarial. AD-8 samo odsyła widoczną zmianę dla myszy do EXPERIENCE (Sally), a plan 8.23 zabrania budowie edycji EXPERIENCE. Bez dopisku odbiór UM760 porównuje zachowanie z nieaktualnym opisem.
owner: Sally (EXPERIENCE → Pointer, A22)
status: done 2026-11-15
Update 2026-11-15 (auto), Sally, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): EXPERIENCE → Pointer, wiersz Handoff „Pointer w OSK” i A22 opisują stan po 8.23. Kursor nie jest przesuwany przy otwarciu ani zamknięciu, a clip działa od wejścia kursora do okna. Klik poza oknem jest połykany także przed wejściem. W Netflixie ukryty kursor i otwarta OSK nie najeżdżają treści. Dla myszy pierwszy klik albo kółko przy ukrytym kursorze tylko go budzi, po zamknięciu klawiatury najechanie wraca od drugiego ruchu, a podgląd pod nieruchomą myszą zwija się po 3 s. DW-295 i DW-296 są wymienione tam jako otwarte.

### DW-298: Dwie asercje `check-osk-netflix.ps1` nie sprawdzają, gdzie naprawdę stoi kursor: `cursor-band` nie pyta, czy kursor jest w pasie wcięcia, a `reopen-open-back` wymaga zaczepu bez sprawdzenia, że kursor jest w ponownie otwartym oknie.
origin: niezależny przegląd ticketu 8.23 (Review 8.23), 2026-11-15 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/check-osk-netflix.ps1` (krok 4.0 `cursor-band`; runda `back`, `reopen-open-back`)
source_spec: epic-osk, ticket 8.23, AC2
severity: low
reason: Soczewka edge-case. (1) Gdy ruch bezwzględny wyląduje poza prostokątem okna albo za pasem wcięcia, „bez zaczepu” w `cursor-band` przejdzie bez sprawdzenia reguły (fałszywa zieleń) albo da fałszywy zaczep. W E2E 8.23 kursor stał w pasie (224 przy `rect.Left` 224, wcięcie 13), więc przebieg był ważny. (2) Gdy ponownie otwarte okno ma inny prostokąt i punkt karty wypada poza nim, kontrola zgłosi „clip did not engage” mimo poprawnego produktu (fałszywa czerwień). Poprawka: `Problem`, gdy `$bandFirst` nie leży w `[rect.Left, clip.Left)`, i `Test-InRect` przed asercją zaczepu w rundzie `back`. Nie poprawione w przeglądzie, bo zmiana `tools/check-*` wymaga powtórki E2E, a obecny przebieg był ważny.
owner: epic-deploy-resilience
status: done 2026-11-26
resolution: poprawione: krok 4.0 sprawdza, że kursor naprawdę stoi w pasie wcięcia (`Test-InInsetBand`, rekord `cursor-band-position`), a `reopen-open-back` pyta o zaczep tylko, gdy kursor leży w ponownie otwartym oknie; poza nim podkrok jest N/A z powodem (kod 2), bez „clip did not engage” (`Get-ReopenClipVerdict`). Przypadki `-SelfTest` `dw298-*` w `tools/check-run-entries.ps1` [ticket 11.17, 2026-11-26 (auto)]
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-deploy-resilience` (był: bmad-build (kontrole)); odporność, kontrole `tools/check-*` i testy bez Win32 przy okazji kolejnej zmiany; przegląd kontroli OSK i Netflixa.
Update 2026-11-26 (auto), budowa 11.17 [ticket 11.17], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte.

### DW-299: Klawiatura bez pola na ekranie `search` Netflixa nie oddaje fokusu polu wyszukiwania, a zamknięcie OSK bez pola nad Netflixem idzie przez `onOskClosed` (na `search` ring na pierwszy wynik, pamięć klikniętej karty modalu ginie), bo wpis 8.25 nie zmienia `web/page`.
origin: Winston, architektura wpisu 8.25, 2026-11-15 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `web/page/runtime/runtime.ts` (`osk`), `web/page/runtime/focus.ts` (`suspend`), `web/page/runtime/driver.ts` (nowy hak `onOskOpened`), `web/page/drivers/netflix/driver.ts` (`onOskClosed`, pole wyszukiwania); AD-8 „Klawiatura bez pola” (punkt „Kierunek strony, poza 8.25”), AD-6
source_spec: epic-osk, ticket 8.25 (DW-286), R8, R6; EXPERIENCE → OSK → „Klawiatura bez pola” („Netflix, ekran wyszukiwania”, „Zamknięcie OSK bez pola”)
severity: low
reason: Sally zapisała dwie rzeczy, których nie da się zrobić bez `web/page`: (1) `Keyboard` bez pola na `search` (np. z fokusem na wynikach po „Gotowe”) oddaje fokus polu wyszukiwania z karetką na końcu; (2) zamknięcie OSK bez pola zostawia ring Netflixa dokładnie tam, gdzie był. Wpis zmieniający `web/page` uruchamia `tools/check-netflix-pause.ps1` jako bramkę regresji (decyzja epic-osk 2026-11-11), a dla 8.25 nie ma zgody użytkownika na ten przebieg (brief Build leada), więc 8.25 buduje wariant bez strony: OSK bez pola dostaje `osk{true}` i `osk{false}` jak dziś, a `onOskClosed` stawia ring z kotwic rzędu (na `browse` i w modalu zwykle ten sam element, na `search` z wynikami pierwszy wynik). EXPERIENCE dopuszcza wycięcie (1) jako stan przejściowy („Kolejność, gdyby budowa musiała ciąć zakres”); (2) na `search` i pamięć klikniętej karty to odstępstwo tego samego stanu. Kierunek (hak `onOskOpened`, runtime bez `onOskClosed` i z przywróceniem ringu po OSK, w której żadne pole nie dostało `input-active`) jest w AD-8. Punkt odbioru UM760: F2 na `search` z fokusem na wynikach i F2, potem „Gotowe” na `browse`, `search` i w modalu.
owner: initiative-headless-tests
status: open
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-netflix-player` (był: Sofia (wpis w epic-osk albo w następnej epice, po zgodzie użytkownika na przebieg `tools/check-netflix-pause.ps1`), pote); obserwacje kontroli D-pada i pauzy oraz żywe pomiary na koncie Netflixa przy pracy nad `web/page` i odtwarzaczem. Klawiatura bez pola na `search`: wpis dopiero po zgodzie użytkownika na przebieg `tools/check-netflix-pause.ps1`, bo zmienia `web/page`.
Update 2026-11-27 (auto), Sofia, inception epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): bilet 13.13; przebieg `tools/check-netflix-pause.ps1` to bramka każdego wpisu epiki, który zmienia `web/page`, więc wpis nie czeka na osobną zgodę (decyzja w Notes epiki, do uchylenia w zbiorczym odbiorze).
Update 2026-11-29 (auto), budowa 13.13, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zbudowane i pokryte testami jednostkowymi (hak `onOskOpened`, `focus.suspend(false, true)`, ring po OSK bez pola; npm test 2390, 0 porażek). Zostaje otwarte, bo wpis dotyczy zachowania w prawdziwym Edge, a żywe kontrole są wyłączone decyzją użytkownika 2026-11-29; zamknąć po żywym przebiegu `tools/check-osk-netflix.ps1` (kroki 1b `bare-ring-kept` i 5b `search-field-given`).
Update 2026-11-29 (auto), Dev 13.15 [ticket 13.15], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): To obserwacja `tools/check-osk-netflix.ps1`, kroki 1b i 5b. Sweep 13.15 tego nie sprawdza: live checks off by user decision 2026-11-29. Wpis nie ma kodu do zmiany. Nowy właściciel: zbiorczy odbiór na UM760 (zmieni go zamknięcie epiki przez Sofię). Zamyka wpis: przebieg tej kontroli, w którym kroki 1b i 5b przechodzą.
Update 2026-11-29 (auto), Sofia, zamknięcie epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-netflix-player); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-300: Zaczepiony clip kursora po `SetOskTarget` maleje wraz z oknem OSK (o rząd wskazówki, 86 px sceny), więc kursor stojący w pasie wskazówki jest przy następnym zdarzeniu ściągnięty do okna.
origin: Amelia, build wpisu 8.25, 2026-11-15 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Platform/Input/ClipCursorGate.cs` (mierzy okno przy każdym `Apply`), `WindowOskPort.OnSetTarget`, `OskWindow.Reposition`
source_spec: epic-osk, ticket 8.25 (DW-286), AD-9 „Wskazówka bez pola” („zaczepiony clip maleje z nim”), AD-8 „Kursor stoi tam, gdzie go zostawiono”
severity: low
reason: Gdy późne pole zdejmuje wskazówkę, okno OSK maleje o 86 px sceny od góry. Clip, który był zaczepiony na większym oknie, idzie za zmianą prostokąta przy następnym zdarzeniu myszy, a kursor stojący w pasie wskazówki (nad kluczami, w górnej części okna) zostaje ściągnięty do mniejszego okna. To samo dzieje się przy zamknięciu rzędu wariantów i AD-9 to przyjmuje, ale nie ma na to pomiaru ani kontroli: nic nie sprawdza, że kursor nie wskakuje na klawisz (zmiana fokusu klawisza bez ruchu ręką). Obserwacja dla odbioru: czy po późnym polu kursor stojący w pasie wskazówki nie przeskakuje na klawisz.
owner: epic-deploy-resilience
status: done 2026-11-26
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-deploy-resilience` (był: bmad-build (kontrole) albo odbiór UM760); odporność, kontrole `tools/check-*` i testy bez Win32 przy okazji kolejnej zmiany; przegląd kontroli OSK i Netflixa.
resolution: budowa 11.15 [ticket 11.15, 2026-11-26 (auto)]: odczyt (A): clip musi leżeć w oknie (AD-8), więc okno zachowuje pas wskazówki (pusty) do końca pokazu: `OskView.HintSlot`, `OskPanelController.ClearHint` zdejmuje `Hint`, ale zostawia `HintSlot`; okno liczy `slotOpen = open || Hint || HintSlot`. Wysokość i prostokąt okna po `SetOskTarget` bez zmian, clip bez zmian. Testy `OskPanelTests`, `OskWindowHintTests`; `tools/check-osk-netflix.ps1` krok 5b (`late-field-window`, `unchanged`). Zmienia zdanie AD-9 i notkę DESIGN `osk-hint` (DW-334).
Update 2026-11-26 (auto), budowa 11.15 [ticket 11.15], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte.

### DW-301: `ForegroundTextSinkNotepadTests.A_burst_of_keys_queued_without_waiting_reaches_a_real_notepad_in_order` pada na UM760 także na `master`, bez zmiany `ForegroundTextSink`.
origin: Build lead, kontrola scalenia wpisu 8.25, 2026-11-15 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tests/MediaStation.App.Tests` (`ForegroundTextSinkNotepadTests`, prawdziwy Notatnik, ok. 20 s do porażki)
source_spec: epic-osk, ticket 8.25 (kontrola scalenia `dotnet test`)
severity: low
reason: Cały `dotnet test` dał 3926 z 3930 i 1 porażkę; trzy pełne powtórzenia: 1 przebieg zielony, 2 z tą samą porażką; sam test w grupie `ForegroundTextSinkNotepadTests` na gałęzi i na `master`: po 3 przebiegi, każdy z 1 porażką i 4 sukcesami. Diff 8.25 nie dotyka `ForegroundTextSink`, a dev 8.25 miał 3930 z 3930, więc test zależy od stanu środowiska (fokus okna, wersja Notatnika), nie od zmiany. Nie blokował scalenia.
owner: epic-moonlight-native
status: done
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-moonlight-native` (był: bmad-build (stabilizacja testu) albo odbiór UM760); foreground `TextSink`, OSK w Plexie i UI Moonlighta, test Notatnika (DW-301: jeden właściciel, R5-A4) i kafelek bez hosta. Jeden właściciel (R5-A4): test pada na UM760 także na `master`, bez zmiany `ForegroundTextSink`; diagnoza przed pracą epic-moonlight-native nad `foreground` w Plexie; kategoria `LiveDesktop` poza `merge_checks` do rozstrzygnięcia przez Orchestratora.

Update 2026-11-24 (auto), Dev 10.8, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): przyczyna ustalona, to wada testu: `ForegroundHelper.Take` w `NotepadWindow.Open` nie przejmował foreground od okna `Chrome_WidgetWin_1` (Nimbalyst), 20 s i „Notepad could not be put in the foreground”, a nie kolejność znaków. Pada pierwszy test, który w procesie prosi o foreground: w grupie to `A_surrogate_pair_...` (zgodne z „1 porażka, 4 sukcesy” z 8.25; logu tamtej porażki nie ma, więc to wniosek, nie pomiar), test-przedmiot jest tam trzeci, a sam jest pierwszy (przed poprawką 29 z 31 przebiegów padło). Zła kolejność `acź`: 0 z 500 serii pomiaru (odstęp 0-40 ms, hook, obciążenie, drugi wątek `SendInput`, rozgrzewka, 3 s) i 0 z 85 przebiegów testu po poprawce; wersja Notatnika 11.2609.11.0. Poprawka (tylko test): stuknięcie Alt od drugiej próby `Take`; po niej test sam 30/30 bez obciążenia i 30/30 z obciążeniem, grupa klasy 20 przebiegów, w których test-przedmiot przeszedł 20/20, a 1 przebieg miał porażkę innego testu (foreground utracony po przejęciu, DW-310), pełne `dotnet test` 5 z 5 po 4144 testy. Status zostaje `open` do zielonego E2E 10.8 (sam test 20 z rzędu i grupa 3 razy na końcowym HEAD); wtedy Ticket lead 10.8 zamyka wpis jako `done`. Decyzja i pomiar: Notes epic-moonlight-native, wpis Dev 10.8, i `## Implementation Notes` planu 10.8.
Update 2026-11-25 (auto), Review 10.8, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): warunek ponownego otwarcia. Porażka samego testu-przedmiotu w grupie (objaw z 8.25) nie została odtworzona: przed poprawką w grupie padał tylko pierwszy test klasy, a test-przedmiot przeszedł 20/20 (M1a i M1b przed). Każda przyszła porażka testu-przedmiotu z komunikatem „does not hold the burst in order” przy aktywnej własnej karcie i bez upuszczenia przez sink otwiera ten wpis ponownie jako możliwą wadę produktu (dla 10.9), a nie wadę testu.

### DW-302: W jednym z dwóch przebiegów `tools/check-osk-netflix.ps1` strona dostała `keydown`, gdy klawiatura ekranowa przyjmowała klawisze (kroki 1b i 3); powtórka bez problemu.
origin: odbiór UM760 epic-osk runda 3, wiersz C1, 2026-11-23 (HEAD 5e46b99), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/check-osk-netflix.ps1` (kroki `1b bare` i `3 type`), granica klawiatury ekranowej i strony Netflixa (tłumienie klawiszy w trybie `osk`)
source_spec: epic-osk, Done when 1 i 2 (klawisze idą tylko do klawiatury), AD-13
severity: low
reason: Pierwszy przebieg C1 (folder `osk-netflix-evidence-20261123-190533`, exit 1): `[1b] bare: the page saw a keydown while the keyboard without a field took the keys` (po 25 akcjach panelu, 19:05:57.887) i `[3] type: the page saw a keydown while the keyboard took the keys` (po czterech literach, 19:06:06.367). Powtórka (`-191636`, exit 0, `VERDICT PASS`) bez problemu. Pozostałe pomiary w obu przebiegach zielone (dryf kursora 0, rogi, prywatność). Niestały, 1 z 2 przebiegów; porównaj z DW-126 i DW-150 (strony `keydown` w kontroli D-pada, także niestałe). Nie zdiagnozowano.
owner: epic-deploy-resilience
status: done 2026-11-26
resolution: poprawione diagnozą: kroki 1b i 3 przy `keydown` większym od 0 dają problem przez `Get-PageKeysProblem` (rozbicie klawiszy, krok i właściciel, klasa, rekord `page-keys`; `Enter-Step` kontroli OSK zapisuje `$stepStarts`). Przyczyny niestałego `keydown` nie zgaduje się w kodzie; powtórzenia biegną w E2E (dwa przebiegi pod rząd), a ich rekord `page-keys` pokaże źródło. Przypadki `-SelfTest` `dw302-*` w `tools/check-dpad-title-steps.ps1` [ticket 11.17, 2026-11-26 (auto)]
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `epic-deploy-resilience` (był: bmad-build (powtórzenia kontroli, sprawdzić tłumienie klawiszy przy szybkich wstrzyknięciach) albo odbiór UM760); odporność, kontrole `tools/check-*` i testy bez Win32 przy okazji kolejnej zmiany; przegląd kontroli OSK i Netflixa.
Update 2026-11-26 (auto), budowa 11.17 [ticket 11.17], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zamknięte jako diagnoza; źródło niestałego `keydown` pokażą przebiegi E2E.

### DW-303: Back z pilota G20S Pro dociera do aplikacji jako `source=remote`, a plany odbioru i AD-13 zakładają `source=keyboard` (tylko Home i Klawiatura jako HID `remote`).
origin: odbiór UM760 epic-osk runda 3, wiersz C13, 2026-11-23 (HEAD 5e46b99), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `epic-osk-um760-acceptance-3.md` (legenda i reguły: „Back, strzałki i OK pilota docierają jako `source=keyboard`”), architektura AD-13
source_spec: epic-osk, DW-285, AD-13
severity: low
reason: W logu z odbioru: `action` `kind=back` `phase=press` `source=remote` o 19:33:19.470, gdy użytkownik zamknął Backiem pilota panel tytułu w Netflixie (poza klawiaturą). Założenie planu, że Back pilota nie da się odróżnić od klawiatury w logu, jest więc nieprawdziwe dla zamknięcia panelu; w trybie `osk` Back nie zostawia wpisu `action`, więc przy zamknięciu klawiatury źródło dalej znane tylko z odpowiedzi użytkownika (C11, C12). Wpływ: kontrola „ręka w pilocie w trakcie wstrzyknięć” może używać `source=remote` dla Backa; plan i AD-13 do korekty.
owner: architecture (Winston)
status: open
Update 2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `architecture (Winston)` (był: bmad-architecture (AD-13) i bmad-agent-po (plany odbioru)); Winston: rozstrzygnięcie w AD-8, AD-9, AD-13 albo AD-14; zapis właściciela przy zamknięciu epic-osk, bez edycji architektury.

### DW-304: Margines 2 s między końcem czekania `MoonlightHost` na okno a terminem `Starting` nie jest sprawdzony na żywo ani testem wyścigu przegranego.
origin: Review 10.4 (bmad-review, soczewki verification-gap, adversarial, edge-case-hunter), 2026-11-24 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/check-moonlight-host.ps1` (M2, `Get-FailTimingProblems`), `tests/MediaStation.Core.Tests/MoonlightFailedStartLoopTests.cs`, `MoonlightCli.WindowTimeout`
source_spec: epic-moonlight-native, ticket 10.4 (verify: start bez odpowiedzi hosta kończy się w terminie startu)
severity: low
reason: M2 czyta prawdziwy `startingTimeout` (30 na UM760), więc czekanie to 20 s, a zapas 10 s; margines 2 s działa dopiero przy `startingTimeout` ≤ 22 i nikt go nie zmierzył na prawdziwych procesach (E2E 10.4: 20,1 s z 30). `Get-FailTimingProblems` nie ma dolnej granicy, więc powrót do stałych 20 s też przechodzi przy 30. Brak testu pętli dla przegranego wyścigu (`startingTimeout` 1–2: `TimerElapsed`, potem spóźniony `CommandFailed` jako jedyny `warn`, Zamknij bez `stoppingTimeout`). Propozycja: wariant M2 z `startingTimeout` 10 przez kopię `settings.json` jak w M3 (`starting>failed` z `CommandFailed` w [8 s, 10 s)), `-MinSeconds` w `Get-FailTimingProblems` z przypadkiem self-testu, test pętli przegranego wyścigu. Review 10.4 przesunął początek czekania na przyjście `StartApp`, więc start procesu i zatrzymanie poprzedniej sesji są już w budżecie.
owner: initiative-shell-moonlight-settings
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-moonlight-native, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-shell-moonlight-settings` (był: epic-moonlight-native); hosty Moonlight i aplikacji natywnych (`Hosts/Moonlight`, `Hosts/Native`, AudioRouter ich sesji): przy pracy nad hostami w inicjatywie hostów Moonlight i ustawień.

### DW-305: Praca `MoonlightHost` po końcu czekania na okno (diagnostyka, `KillTree`) nie ma limitu czasu ani pomiaru, a mieści się w marginesie 2 s.
origin: Review 10.4 (bmad-review, soczewki adversarial i edge-case-hunter), 2026-11-24 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs` (`TimeoutDiagnostics`), `MoonlightCli.ReadClientLogLines` (skan `%TEMP%` po `Moonlight-*.log` i czytanie całego najnowszego logu klienta)
source_spec: epic-moonlight-native, ticket 10.4
severity: low
reason: Po czekaniu host zbiera mapę rodziców procesów, listę okien, skanuje `%TEMP%` i czyta cały log klienta, potem synchronicznie zabija drzewo, zanim wyśle `CommandFailed`. Przy zapchanym `%TEMP%` albo dużym logu na wolnym dysku to może zająć ponad 2 s i przy `startingTimeout` ≤ 22 wygra `TimerElapsed` (`Failed` bez przyczyny i spóźniony `warn`). Na UM760 przy 30 s nie wystąpiło. Propozycja: czytać tylko koniec logu (np. 64 KB), limit czasu diagnostyki albo `CommandFailed` przed diagnostyką, oraz pole `diagnosticsMs` w `moonlightStartFailed`, żeby kontrola widziała zużycie marginesu.
owner: initiative-shell-moonlight-settings
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-moonlight-native, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-shell-moonlight-settings` (był: epic-moonlight-native); hosty Moonlight i aplikacji natywnych (`Hosts/Moonlight`, `Hosts/Native`, AudioRouter ich sesji): przy pracy nad hostami w inicjatywie hostów Moonlight i ustawień.

### DW-306: Home wstrzykuje Alt (`SimulateAlt`) do okna, które ma jeszcze pierwszy plan, czyli przy `moonlight` do okna strumienia, a przez Sunshine na pulpit hosta.
origin: Dev 10.5 #2 (bmad-build-auto, review `thorough`; E2E 10.5 podejście 1 na stand-inie `SDL_app`), 2026-11-24 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Platform/Window/WindowCommandExecutor.cs` (`ShowShellWindow` → `TakeForeground` → `SimulateAlt`, linia 216), `Win32WindowApi.cs:76` (`KeyInjector.TrySendKey(0x12)`)
source_spec: epic-moonlight-native, ticket 10.5 (AD-5, Home `moonlight`)
severity: low
reason: Przy Home komendy `MinimizeWindow` i `ShowShell` idą w jednej partii, a minimalizacja jest asynchroniczna i `ShowShell` na nią nie czeka, więc (przyczyna nieudowodniona, wniosek z kolejności w logu) `SetForeground(shell)` się nie udaje, a ścieżka odblokowania wysyła Alt do okna na wierzchu. W E2E 10.5 stand-in dostał 15 takich Alt w 16 cyklach (nie w cyklu 1), w logu między `action home` a `windowCommand ShowShell`. Prawdziwy klient Moonlight przekaże Alt przez Sunshine do pulpitu hosta (menu w oknie gry, „zaklejony” modyfikator), czego stand-in nie pokaże, a kontrola 10.5 tego nie ocenia: toleruje co najwyżej jeden Alt na Home. Propozycja: poczekać na `IsIconic` okna aplikacji przed `ShowShell` (jak robi to `WaitForPostedMinimize` przy powrocie) albo w `TakeForeground` pominąć Alt, gdy okno na wierzchu należy do aplikacji `AppType.Moonlight` i minimalizacja jest już wysłana. Do sprawdzenia na prawdziwym hoście strumienia w odbiorze (czy Alt dociera do gry).
owner: epic-moonlight-native
status: done 2026-11-24
resolution: 2026-11-24 (auto), Dev 10.5 #2 (ran on UM760: MEDIASTATION, F7BSI, EliteMini Series). Pierwsze rozwiązanie (Winston e4c4c39c, Dev 10.5 #3: kolejność `SetForeground` → `AttachThreadInput` → Alt) obaliło E2E 10.5 podejście 3 na `cb5e060`: `unlock=attach` 0/32, `unlock=alt` ×32 (ShowShell 15, ActivateWindow 17); prawo do foreground zależy od historii wejścia i builda Windows, więc żaden sposób odblokowania nie jest pewny. Obecne rozwiązanie wg Winstona #2 (sesja 6be93e35-9c30-4c0b-a0cd-510e2be504c5, mechanizm K1, przekazanie przez minimalizację): `MinimizeWindow` okna, które jest na pierwszym planie, to `SW_MINIMIZE` (`WindowShow.Minimize`), więc wątek okna sam oddaje foreground następnemu oknu w Z-order (shell) bez zdarzenia wejścia; każde inne okno dostaje `SW_SHOWMINNOACTIVE`. `ShowShell` zaraz po takiej minimalizacji czeka najwyżej 10 × 50 ms na `IsIconic` i zdjęcie okna z wierzchu, robi show i raise, a gdy shell jest już na wierzchu, loguje `unlock=handoff` bez `SetForeground`, `AttachThreadInput` i Alt; inaczej łańcuch `direct` → `attach` → Alt zostaje rezerwą. Wpis `windowCommand` niesie `show` (`minimize`, `minimizeNoActivate`) i `unlock` (`handoff`, `direct`, `attach`, `alt`). Pomiar K1 przed zmianą (jednorazowa sonda na stand-inie, UM760): 16 × Escape do okna na wierzchu, `SW_MINIMIZE`, stand-in `iconic` 16/16 po 1 odczycie, foreground ma okno zastępcze shella 16/16 (też po 500 ms), stand-in dostał 16 × vk 27 i nic więcej. Testy `WindowCommandExecutorTests` (`Minimize_of_the_foreground_window_uses_sw_minimize_and_logs_show_minimize`, `Show_shell_after_a_handoff_minimize_waits_then_logs_unlock_handoff_without_unlocking`, `Show_shell_after_a_minimize_that_never_lands_waits_ten_polls_then_unlocks` i pozostałe). `tools/check-moonlight-return.ps1` wymusza bramkę: G1 dokładnie `-Cycles` × vk 27 i nic więcej, G2 każde Home ma `show=minimize` i `unlock` `handoff`/`direct`/`attach` (nigdy `alt`), G3 żaden `ActivateWindow` nie ma `unlock=alt`; `Set-FrontWindow` kontroli (Alt do shella) tylko gdy shell nie jest na wierzchu. Wariant, który wygra w E2E (K1, albo K2: ruch myszy 0,0 przed Alt, `unlock=pointer`, tylko gdy K1 zawiedzie G2), potwierdzi i dopisze etap E2E; gra na UM760 z prawdziwym klientem jest w odbiorze.

### DW-307: `Moonlight.exe quit <host>` uruchamiany z `WindowStyle.Hidden` pokazuje okno Qt (`Qt6120QWindowIcon`), więc proces `quit` może zasłonić shell.
origin: E2E 10.6 podejście 1 (fp-e2e, M7) i Dev 10.6 #2 (bmad-build-auto), 2026-11-24 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs` (`StartQuit`, `ProcessStartInfo.WindowStyle = Hidden`), `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs` (`BuildQuitLaunch`), `tools/check-moonlight-host.ps1` (`Invoke-RealQuitObservation`, M7)
source_spec: epic-moonlight-native, ticket 10.6 (AD-10: `quit` z limitem 30 s)
severity: medium (okno widoczne w M7, wpływ na pierwszy plan po Zamknij nie sprawdzony na żywo, bo host `alder` nie odpowiadał)
reason: Dwa przebiegi E2E 10.6 (UM760): prawdziwy `Moonlight.exe quit mediastation-no-such-host.invalid` uruchomiony przez kontrolę (M7, `Start-Process -WindowStyle Hidden`, czyli ukryte okno przez `STARTUPINFO`, nie ścieżką produktu) ma po 3 s widoczne okno klasy `Qt6120QWindowIcon`, a proces żyje po 40 s (host nie istnieje). Wniosek dla produktu jest wnioskowaniem: przy `UseShellExecute = false` .NET nie przekazuje `WindowStyle` do `CreateProcess`, więc `StartQuit` nie ukrywa okna ani tym sposobem, a skoro Qt pokazał okno mimo ukrycia przez `STARTUPINFO`, samo `wShowWindow` w produkcie by nie wystarczyło; ścieżki produktu (`MoonlightHost.StartQuit`) żywą sesją nie obserwowano. Skutek: przy żywej sesji `quit` może pokazać okno nad shellem na czas życia procesu `quit` (host zabija go najpóźniej po limicie 30 s i przed `ProcessExited`); M1 (shell na wierzchu 2 s po Zamknij) tego na żywo nie ocenił. Propozycja: sprawdzić ścieżkę produktu w odbiorze epiki na UM760 z prawdziwym hostem (shell na wierzchu po Zamknij; okno `Qt6120QWindowIcon` procesu `quit` w czasie stopu), a gdy okno przeszkadza (mała zmiana w hoście), po `quit` oddać foreground shellowi (`ShowShell`) albo ukryć okno drzewa `quit` po jego pidzie (`ShowWindow(SW_HIDE)` w pętli po starcie), bez zabijania procesu.
Update (2026-11-25 (auto), Dev 10.13, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): oś pierwszego planu z sondy `tools/probe-moonlight-quit.ps1` na żywym kliencie (host `alder`, dowody `moonlight-quit-probe-20261125-035736`): okno Qt procesu `quit` (`Qt6120QWindowIcon`) bierze pierwszy plan po 0,26–0,30 s od startu `quit` i trzyma go do końca tego procesu: w przebiegu bez ingerencji do 4,1 s (proces `quit` kończy się sam po 4,3 s z kodem 0), po zabiciu `quit` po odpowiedzi hosta (1,2 s) wierzch jest pusty po ok. 1,4 s. Poprawka 10.13 zabija `quit` po pidzie od razu po odpowiedzi hosta w jego logu, więc okno Qt jest na wierzchu ok. 1 s zamiast ok. 4 s; wpis zostaje `open` (okno jest dalej widoczne do ok. 1 s, produkt go nie ukrywa, AD-15), bramką jest „shell na wierzchu 2 s po Zamknij” w M1 i M10.
owner: initiative-shell-moonlight-settings
Update (2026-11-25 (auto), E2E 10.13, ran on UM760): na zywo (M1 i M10, %LOCALAPPDATA%\MediaStation\logs\moonlight-host-evidence-20261125-042747) powloka byla na wierzchu 2 s po Zamknij, a proces quit ginie po odpowiedzi hosta (1446-1452 ms) zamiast zyc ok. 4 s. Okno Qt procesu quit jest dalej widoczne do ok. 1,4 s, wiec wpis zostaje open.
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-moonlight-native, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-shell-moonlight-settings` (był: epic-moonlight-native); hosty Moonlight i aplikacji natywnych (`Hosts/Moonlight`, `Hosts/Native`, AudioRouter ich sesji): przy pracy nad hostami w inicjatywie hostów Moonlight i ustawień.

### DW-308: Adopcja żywego Moonlighta po restarcie MediaStation nie obejmuje klienta bez linii `stream <host> <app>` wpisu ani klienta bez okna strumienia, więc OK uruchamia nowy `stream` obok niego, a stary proces zostaje.
origin: Dev 10.7 (bmad-build-auto), 2026-11-24 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs` (`TryAdopt`, `TryReportExisting`), `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs` (`IsStreamOf`, `AdoptionRoots`)
source_spec: epic-moonlight-native, ticket 10.7 (AD-10, AD-17)
severity: low
reason: Granica adopcji zapisana jawnie. Host adoptuje tylko proces, którego obraz to rozwiązany klient, którego linia poleceń ma `stream`, host i app wpisu jako trzy kolejne tokeny po tokenie 0 i który ma widoczne okno `SDL_app` bez właściciela w swoim drzewie. Nie jest więc adoptowany (a) strumień uruchomiony z GUI Moonlighta (brak linii `stream <host> <app>` wpisu), (b) klient po końcu sesji po stronie hosta, który żyje bez okna strumienia (log `moonlightAdoptionSkipped {reason: noStreamWindow}`), (c) klient innego pliku niż `moonlightExe` z `settings.json` albo domyślna instalacja, (d) klient, którego ścieżki obrazu albo linii poleceń WMI nie zwraca (proces z podwyższonymi uprawnieniami albo z innej sesji; `ProcessCommandLines.All` pomija takie wiersze bez wpisu w logu). Wyszukanie adopcji to jedno zapytanie WMI o wszystkie procesy (zwykle 1-2 s, bez limitu czasu) i idzie także przed każdym `Start` bez sesji, więc OK na kafelku Moonlighta czeka na nie, a wisząca WMI zużyłaby budżet `Starting`. W tych przypadkach kafelek jest `NotRunning`, a OK uruchamia nowy `stream`, więc stary proces (jeśli żyje) zostaje obok bez właściciela, dopóki nie zakończy się sam albo użytkownik go nie zamknie. Zachowanie jest świadome (adopcja cudzego klienta mogłaby przejąć sesję, której nie uruchomiliśmy), a nie błąd. Propozycja, gdy będzie potrzebna: przy `Start` zamykać proces bez okna strumienia (`quit <host>`, potem drzewo), a strumień z GUI adoptować po hoście i app z okna klienta, nie z linii poleceń.
owner: initiative-shell-moonlight-settings
status: open (2026-11-24 (auto), Sofia: zostaje otwarte bez wpisu; granica świadoma, wraca przy odbiorze, gdy pokaże klienta z GUI)
Update 2026-11-29 (auto), Sofia, zamknięcie epic-moonlight-native, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-shell-moonlight-settings` (był: epic-moonlight-native); hosty Moonlight i aplikacji natywnych (`Hosts/Moonlight`, `Hosts/Native`, AudioRouter ich sesji): przy pracy nad hostami w inicjatywie hostów Moonlight i ustawień.

### DW-309: Przy żywej sesji prawdziwego klienta Moonlight (6.2.0, host `alder`) proces `quit <host>` nie kończy się w 30 s, więc Zamknij kończy się etapem `close`, nie `quit`.
origin: E2E 10.7 podejście 2 (fp-e2e), 2026-11-24, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs` (`StopSessionWithQuitAsync`, `StartQuit`), `tools/check-moonlight-host.ps1` (M1, M10)
source_spec: epic-moonlight-native, ticket 10.6 (AD-10: `quit` z limitem 30 s); powiązane z DW-307
severity: medium (Zamknij działa, ale trwa ok. 30 s, a kontrola M1 jest czerwona na prawdziwym kliencie)
reason: Przebieg `tools/check-moonlight-host.ps1` z hostem `alder` (UM760): M1 próba 1 i 2 oraz M10 (sesja adoptowana) kończą Zamknij etapem `close`. Log MediaStation (M1 próba 2): `moonlightQuit {args: [quit, alder], pid 8308}` o 20:08:45.601, `moonlightQuitTimedOut {timeoutSeconds: 30}` o 20:09:15.615, `appStopped {stage: close}`, jedno `processExited {cause: stop}`, `notRunning`; klient i okno znikają, shell jest na wierzchu 2 s po Zamknij (`shellForeground: true`), więc okno Qt z DW-307 nie trzyma pierwszego planu. Log klienta procesu `quit` (`m1-stage-close-client.log`): host odpowiedział `Quit response ... <cancel>1</cancel>` (status 200), a proces `quit` mimo to żył do limitu. Nie jest to wada adopcji 10.7: M1 (sesja uruchomiona przez MediaStation, bez adopcji) daje to samo, a M10 po adopcji tak samo jak przed nią. Przyczyna (domysł): `Moonlight.exe quit` zostaje w pętli zdarzeń Qt po udanej odpowiedzi (jak w M7, DW-307) i nie kończy ani siebie, ani klienta `stream`. Propozycja: po `Quit response` / po wyjściu klienta `stream` nie czekać na proces `quit` albo zabić go po pidzie od razu po zniknięciu okna `SDL_app`; rozstrzygnąć w odbiorze epiki.
Update (2026-11-25 (auto), Dev 10.13, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): diagnoza na żywo (host `alder` odpowiadał o 04:56, sonda `tools/probe-moonlight-quit.ps1`, dowody `%LOCALAPPDATA%\MediaStation\logs\moonlight-quit-probe-20261125-035736`): klasa `windowGone`. Okno `SDL_app` znika 0,6–0,7 s po starcie `quit`, przed odpowiedzią hosta (1,2–1,4 s), a klient `stream` zostaje żywy z oknem Qt „Połączenie przerwane” (`Connection terminated: -1`) i nie kończy się sam w 35 s; proces `quit` kończy się sam po 4,3 s (kod 0) albo po zabiciu po pidzie w 0,2 s, a klient `stream` żyje dalej. Przyczyną nie jest więc czekanie `stream` na `quit`, tylko to, że host czekał na koniec korzenia, który po zniknięciu okna nie kończy się sam (DW-309: dotąd dopiero `WM_CLOSE` po 30 s). Poprawka 10.13 (`MoonlightHost.StopSessionWithQuitAsync`): trzy sygnały. Korzeń kończy się sam: etap `quit`, graceful, koniec czekania. Odpowiedź hosta w logu `quit` (`MoonlightCli.IsQuitAnswered`, log wybrany po czasie utworzenia): `quit` zabity po pidzie od razu (`moonlightQuitAnswered`), a czekanie na korzeń trwa dalej. Okno `SDL_app` znika w dwóch odczytach co 100 ms (`moonlightStreamWindowGone`): po `QuitSettleTimeout` (3 s) zabity klient, etap `quit`, `graceful: false`, spodziewany czas Zamknij ok. 3–4 s zamiast 30 s. Limit 30 s z `WM_CLOSE` i kill drzewa zostają zabezpieczeniem (AD-10). Statusy zmienia E2E według Verification (kontrola M1/M10 na żywo na końcowym kodzie).
owner: epic-moonlight-native, wpis 13 (2026-11-24 (auto), Sofia)
resolution: 2026-11-25 (auto), E2E 10.13, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), HEAD ec0eea2aa1471af8806f39f35960f4cb8306663f: tools/check-moonlight-host.ps1 exit 0 na prawdziwym kliencie (host alder odpowiadal o 05:27). M1: moonlightQuit 04:28:12.261, moonlightStreamWindowGone afterMs 802, moonlightQuitAnswered afterMs 1452, appStopped {graceful: false, stage: quit}, processExited 3,83 s po quit, zero moonlightQuitTimedOut, powloka na wierzchu. M10 (sesja adoptowana): sygnaly answered@1446 i windowGone@788, stage quit, powloka na wierzchu. Dowody: %LOCALAPPDATA%\MediaStation\logs\moonlight-host-evidence-20261125-042747 (measurements.jsonl, m1-closed.png, logi klienta).
status: done

### DW-310: Testy z prawdziwym Notatnikiem (`ForegroundTextSinkNotepadTests`) tracą foreground po jego przejęciu, gdy okno innej aplikacji (host agenta, Nimbalyst) odbiera go z powrotem.
origin: Dev 10.8 (diagnoza DW-301), 2026-11-24 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs` (`NotepadWindow.Open`, `The_foreground_gate_accepts_a_child_of_the_target_and_rejects_zero_and_a_closed_window`, `Step`)
source_spec: epic-moonlight-native, ticket 10.8 (DW-301)
severity: medium (kontrola scalenia `dotnet test` bywa przez to niestała, Build lead przy porażce jednego testu klasy `ForegroundTextSinkNotepadTests` ponawia jego uruchomienie tylko przy komunikacie „could not be put in the foreground”, „is not the foreground” albo „the sink dropped … foregroundMismatch”; porażki „does not hold the burst in order” nie ponawia, bo to możliwa wada kolejności, DW-301)
reason: Po poprawce `Take` (DW-301) zostaje rzadka porażka innej klasy: foreground bywa odebrany Notatnikowi po przejęciu. M1 po poprawce: 1 z 10 przebiegów grupy bez obciążenia padło na `The_foreground_gate_...` („the top-level window of Notepad is not the foreground”); w pomiarze przy odstępie 0 ms 2 z 30 serii dostały 5× `textInsertDropped foregroundMismatch` (sink nic nie wysłał, więc nie zła kolejność); przed poprawką jeden `Polish_letters_...` zgubił znak (11 oczekiwanych, 10 w kontrolce). Foreground odbiera okno `Chrome_WidgetWin_1` Nimbalyst. Test nie odróżnia tej klasy w komunikacie od zwykłej porażki. Możliwa poprawka: ponowne przejęcie foreground przed każdą serią w teście albo osobny wynik „nie dotyczy” przy utracie foreground.
owner: epic-deploy-resilience
status: done 2026-11-27
resolution: 2026-11-27 (auto), Dev 11.18, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): `ForegroundHelper.TryTake` zwraca wynik z przyczyną (`Taken`, `HeldByOtherNotepad`, `NotTaken` z `Diagnose`). Test bierze foreground ponownie przed każdym wysłaniem i przed asercją bramki (`NotepadWindow.EnsureForeground`); element, który sink upuścił (`textInsertDropped foregroundMismatch`, sink nic nie wysłał), jest wysyłany ponownie po nowym `Take`, do 3 razy (seria: po przywróceniu stanu bazowego cała seria), a po 3 próbach, gdy foreground nie wraca albo go brak po wysłaniu, test kończy się `Assert.Skip` z powodem i opisem właściciela foreground zamiast porażki (czas oczekiwania się nie zmienia: `Open` nadal czeka do 20 s, zanim pominie). Porażka kolejności serii bez upuszczenia (DW-301) i upuszczenie z innego powodu niż foreground zostają porażkami. Opt-in `MEDIASTATION_NOTEPAD_DISTURB=1` kładzie własne okno testu na foreground w stałych punktach (klucz 2 testu 56, test 117, pierwsza próba serii 144, test 440) i wymaga `textInsertDropped foregroundMismatch` w logu. `SkipWithoutDesktop` czeka do 3 s na niepusty foreground. Dowód na UM760: `dotnet test --filter ForegroundTextSinkNotepadTests` na końcowym drzewie dev bez zakłóceń 29 zaliczonych + 1 pominięty (opt-in DW-301) dwa razy, z zakłóceniami 29 + 1 trzy razy (E2E 11.18: po 3 przebiegi każdego trybu, exit 0); w części przebiegów pulpit nie miał okna na foreground (`GetForegroundWindow` = 0, sesja zablokowana) i testy z Notatnikiem pominęły się z powodem. Trzy przebiegi z rzędu obu trybów robi etap E2E. Reguła ponowienia Build leada w polu `severity` (tylko komunikaty o foreground) przestaje być potrzebna, gdy E2E potwierdzi; jej zapis w `_bmad/custom/fp-orchestrator.toml` nie został dodany.
Update 2026-11-27 (auto), Review 11.18, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): przegląd niezależny zaostrzył ścieżkę ponowienia: `Step` sądzi upuszczenie z innego powodu w każdej próbie, pomija po wysłaniu tylko wtedy, gdy klawisz nie zostawił żadnego śladu, a w trybie zakłóceń wysłanie przy oknie zakłócającym na foreground jest porażką; seria jest powtarzana tylko wtedy, gdy sink nie wysłał z niej nic (seria przerwana w środku kończy się `Assert.Skip`, bo elementu zalogowanego jako `foregroundTextSent` nie wysyła się ponownie), a nieprzywrócony stan bazowy kończy się `Assert.Skip` zamiast fałszywej porażki kolejności; okno zakłócające, które nie przejęło foreground, jest porażką (nie pominięciem); `KeyHookProbe.Marked()` nie liczy stuknięć Alt testu. Liczenie pominięć tej klasy w kontroli scalenia: DW-347.
Update 2026-11-25 (auto), Review 10.8, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): test-przedmiot nazywa teraz osobno upuszczenie przez sink (`the sink dropped … foregroundMismatch … DW-310`), zanim sprawdzi kolejność, a pomiar opt-in ma klasy `foregroundLostAfterSend` (Notatnik nie jest już foreground po serii) i `ownTabLost`. Reguła ponowienia w `severity` zawężona do komunikatów o foreground; zapisanie jej tam, gdzie Build lead czyta kontrole scalenia (`_bmad/custom/fp-orchestrator.toml`), należy do sesji, która ma ten plik (Open w handoffie Review 10.8).

### DW-311: Przejęcie foreground w `ForegroundTextSinkNotepadTests` nie ma odblokowania, gdy foreground trzyma Notatnik (osoby albo własny testu), więc wtedy wraca porażka 20 s „Notepad could not be put in the foreground”.
origin: Review 10.8 (bmad-review: Adversarial, Edge-Case Hunter, Verification Gap), 2026-11-25 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs` (`ForegroundHelper.Take`, `ShouldTapAlt`, `IsNotepadProcess`; także `ForegroundHelper.Take(foreignHwnd, …)` testu obcego okna, gdy foreground ma Notatnik testu)
source_spec: epic-moonlight-native, ticket 10.8 (DW-301)
severity: low (nie zmierzone: każda zmierzona porażka `Take` miała w foreground okno Nimbalyst; test obcego okna nie padł w żadnym z ponad 40 przebiegów grupy)
reason: Stuknięcie Alt (DW-301) jest pomijane, gdy foreground należy do procesu `Notepad`, bo granica planu 10.8 zabrania klawisza do okna Notatnika osoby, a kod nie odróżnia Notatnika osoby od własnego okna testu. Jeśli blokada foreground działa w tej chwili, `Take` czeka 20 s jak przed poprawką. Komunikat porażki (`Diagnose`) nazywa proces `Notepad`, więc przyczyna jest widoczna. Możliwa poprawka: odblokowanie bez klawisza (np. minimalizacja i przywrócenie celu) albo `Assert.Skip` z powodem „Notatnik osoby trzyma foreground”.
owner: epic-deploy-resilience
status: done 2026-11-27
resolution: 2026-11-27 (auto), Dev 11.18, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): `TryTake` odróżnia okna własne testu (`ownWindows`: uchwyt `NotepadWindow` i okna testu) od Notatnika osoby: do Notatnika osoby nie idzie Alt, cel jest raz minimalizowany i przywracany (`ShowWindowAsync`), a gdy foreground nie wraca, wynik to `HeldByOtherNotepad` i `Assert.Skip` z powodem DW-311 (test jednostkowy `A_take_that_did_not_reach_the_foreground_is_inconclusive_with_the_reason_of_the_holder`). Alt do własnego okna Notatnika testu (test obcego okna, gdy foreground ma Notatnik testu) jest dozwolony. Ta gałąź nie wystąpiła na żywo: sprawdzona przeglądem kodu i testem powodu.
Update 2026-11-27 (auto), Review 11.18, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): rozpoznanie Notatnika osoby jest teraz czystą funkcją `ForegroundHelper.IsForeignNotepad` z testem `A_notepad_window_is_someone_elses_only_when_it_is_not_one_of_the_windows_of_the_test` (6 przypadków); test powodu sprawdza tylko tekst powodu, a gałąź minimalizacji i przywrócenia nadal nie ma testu automatycznego. Diagnoza nieudanego `TryTake` podaje `altTaps` i `restored`. Alt do własnego Notatnika testu w teście obcego okna był nowym źródłem porażki (`Assert.Empty(hook.Marked())`, Alt ma znacznik aplikacji): `Marked()` pomija Alt.

### DW-312: `Win32WindowApi.SimulateAlt` woła `SendInput` poza wspólną kolejką `InputInjectionQueue`, więc nie ma jej kolejności ani odstępu 10 ms względem znaków OSK i `SendKey`.
origin: Plan i Dev 10.9 (2026-11-25 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Platform/Window/Win32WindowApi.cs` (`SimulateAlt`, `KeyInjector.TrySendKey(0x12)`), `src/MediaStation.App/Platform/Input/InputInjectionQueue.cs` (komentarz klasy)
source_spec: epic-moonlight-native, ticket 10.9 (DW-247, DW-251, DW-306)
severity: low
reason: Odblokowanie foreground (Alt) musi zajść synchronicznie na wątku WindowManagera tuż przed `SetForegroundWindow` (DW-306); asynchroniczna kolejka kazałaby ścieżce Home czekać na swoją kolej, czego 10.9 nie mierzy. Skutek: stuknięcie Alt (`SendInput` z `TrySendKey`) może trafić do systemu w odstępie poniżej 10 ms od znaku OSK albo `SendKey` z kolejki. Nie zmierzone: Alt idzie przy Home i przejęciu foreground, nie w trakcie pisania.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-moonlight-native, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `backlog po MVP` (był: epic-moonlight-native); zmiana zachowania produktu bez epiki w MVP; Program Lead przydziela ją inicjatywie albo wpisowi backlogu.

### DW-313: Kontrola `check-osk-netflix.ps1 -Target foreground` kończona przed F6 zostawia Notatnik z niezapisanym znacznikiem i usuwa plik pod nim, bez wpisu w werdykcie.
origin: Review 10.9 (2026-11-25 (auto); soczewki verification-gap, edge-case-hunter, adversarial), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/check-osk-netflix/foreground.ps1` (blok `finally`, F6)
source_spec: epic-moonlight-native, ticket 10.9 (plan, `deferred` we frontmatterze)
severity: medium (unverified)
reason: Po F3 dokument Notatnika trzyma znacznik, a zapis jest dopiero w F6. Przebieg, który kończy się wcześniej (`Stop-NotApplicable` w F4 albo F5, `throw` z `Assert-FgOwnDocument`), albo F6 bez udanego Ctrl+S, w `finally` tylko woła `CloseMainWindow` na Notatniku (z tytułem zawierającym nazwę pliku), nie czeka na jego wyjście i od razu usuwa plik tymczasowy. Brudny Notatnik pokazuje pytanie o zapis i zostaje (następny przebieg: exit 2 „Notepad is already running”) albo zachowuje niezapisaną kartę ze znacznikiem w stanie sesji; werdykt tego nie zgłasza. Poprawka: przed zamknięciem zapisać własną kartę (Ctrl+S po `Assert-FgOwnDocument`) albo ją opróżnić, po `CloseMainWindow` czekać na wyjście Notatnika, a pozostały Notatnik zgłaszać jako problem z poleceniem zamknięcia; plik usuwać dopiero po wyjściu Notatnika. Nie zaobserwowane na żywo: E2E 10.9 (próba 3) doszło do F6 i zamknęło Notatnik. Odłożone, bo zmiana `tools/check-*` wymaga ponownego E2E, a przebieg zielony; dotyczy tylko kontroli.
owner: initiative-headless-tests
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-moonlight-native, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-moonlight-native); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-314: Kroki F4 i F5 kontroli `check-osk-netflix.ps1 -Target foreground` nie sprawdzają, w co trafiły: klik F4 z ustalonych proporcji okna OSK, „Zapisz jako” w F5 to każde nowe okno Notatnika, a pola dialogu porównywane jako dwa puste napisy.
origin: Review 10.9 (2026-11-25 (auto); soczewki adversarial i edge-case-hunter), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/check-osk-netflix/foreground.ps1` (F4: `Move-FgCursorTo`, `oskPointerApplied` czekane z `[void]`; F5: wykrycie okna dialogu, `ReadAllEdits`; preflight: `throw` dla `apps.json` bez wpisu `native`)
source_spec: epic-moonlight-native, ticket 10.9
severity: low
reason: F4 liczy punkt kliknięcia litery z proporcji sceny i nie sprawdza, czy wskaźnik stanął na klawiszu znaku (inny układ, DPI albo monitor: fałszywy FAIL bez `foregroundMismatch`). F5 przyjmuje jako dialog każde okno procesu Notatnika inne niż główne (wysuwane menu, podpowiedź) i porównuje pola `Edit` przed i po, co przy oknie bez pól daje pusty PASS; poprawka: klasa `#32770` (albo oczekiwana klasa dialogu) i co najmniej jedno pole `Edit`, inaczej not applicable z klasą w dowodzie. Preflight z `throw` poza `try` daje błąd PowerShella zamiast linii `VERDICT`. Na UM760 (E2E 10.9, próba 3) F4 przeszedł z `foregroundMismatch` x1, a F5 był not applicable (klawiatura nie otworzyła się nad drugim oknem), więc gałąź „inne okno tej samej aplikacji” nie jest zmierzona na żywo; pokrywają ją testy jednostkowe i ta sama bramka `GA_ROOT` co w F4.
owner: initiative-headless-tests
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-moonlight-native, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-moonlight-native); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-315: Zawieszony `SendInput` jednej pozycji wspólnej kolejki `InputInjectionQueue` zatrzymuje wszystkie wstrzyknięcia (`SendKey` Orchestratora i znaki OSK) bez wpisu w logu aż do wyjścia.
origin: Review 10.9 (2026-11-25 (auto); soczewki adversarial i edge-case-hunter), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Platform/Input/InputInjectionQueue.cs` (`Run`)
source_spec: epic-moonlight-native, ticket 10.9 (DW-247, DW-251)
severity: low
reason: Przed 10.9 zawieszone wysyłanie znaku na wątku `foreground-text` nie blokowało `SendKey` na wątku `key-injection`; teraz oba idą jednym wątkiem (cena jednej kolejności i odstępu, DW-251), więc hak niskiego poziomu, który przytrzyma `SendInput` (Moonlight, Plex), wstrzymuje też nawigację wstrzykiwaną. System ogranicza czas haka (`LowLevelHooksTimeout`), więc zawieszenie jest ograniczone, ale log milczy aż do `inputInjectionShutdownTimedOut` przy wyjściu. Poprawka do rozważenia: pomiar czasu pozycji i jeden `warn inputInjectionItemSlow {ms}` powyżej progu (np. 500 ms), bez tekstu i klawisza (AD-13). Nie zaobserwowane.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-moonlight-native, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `backlog po MVP` (był: epic-moonlight-native); zmiana zachowania produktu bez epiki w MVP; Program Lead przydziela ją inicjatywie albo wpisowi backlogu.

### DW-316: `spike/win/AudioMute.cs` ma błędny IID `ISimpleAudioVolume` (`...9215-6F187E86F7F2`, poprawny `...9215-6DA47EF883D8`), więc wniosek spike'a „build 26300 nie odpowiada na `ISimpleAudioVolume`” jest fałszywy.
origin: Dev 10.11 #2 (2026-11-25 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `spike/win/AudioMute.cs:66` (poprawiony ten sam błąd w `tools/audio-probe/Program.cs`); wniosek powtórzony w notatkach spike'a i epic-windows-audio
source_spec: epic-moonlight-native, ticket 10.11 (E2E próba 1: 61 problemów „tło niewyciszone”)
severity: low
reason: Sonda `tools/audio-probe` skopiowała IID ze spike'a; sesja nie odpowiadała na `QueryInterface`, więc odczyt dawał `muteFlag` null, kanały `[1,1]` i `muted:false` dla każdej sesji, także tej, którą produkt wyciszył (`SetMute`, `audioSessionMuted`). Produkt nie ma wady: `CoreAudioSessionBackend.TryGetMute`/`TrySetMute` używają IID z CsWin32 i na buildzie 26300 działają (zmierzone: `TrySetMute(true)` → `TryGetMute` true → poprawiona sonda czyta `muteFlag:true`). Ścieżka zapasowa `IChannelAudioVolume` w produkcie pozostaje (zapas przy sesji bez flagi), ale na tej maszynie nie jest używana (`audioChannelFallback` 0 w logach). Do zrobienia: poprawić IID w spike'u i sprostować zdanie o buildzie 26300 tam, gdzie je powtórzono.
owner: epic-moonlight-native
status: done 2026-11-25
resolution: 2026-11-25 (auto), Winston (zamknięcie epic-moonlight-native), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): AD-5 sprostowane (punkt „Audio” i „fallback `IChannelAudioVolume`”): produkt wycisza na buildzie 26300 flagą `ISimpleAudioVolume`, a `IChannelAudioVolume` zostaje zapasem dla sesji bez tego interfejsu, nieużywanym na UM760 (`audioChannelFallback` 0 w E2E 10.11). Żadna inna reguła AD nie opierała się na tym wniosku: zapas wszedł do AD-5 ze spike'a, a jego stan (kanały = 0, odciszenie do 1.0) jest tylko definicją, bez założenia o buildzie. `tools/audio-probe` ma poprawny IID od 10.11. `spike/win/AudioMute.cs` zostaje bez zmian (decyzja (auto)): to zamrożony artefakt spike'a z 2026-10-14, którego nie buduje produkt ani żadna kontrola, a fałszywy wniosek nie ma już skutku w architekturze. Errata w notatce badawczej (`research-browser-control-for-streaming-services/digests/spike-um760.md`, claim o S9, i jej `.memlog.md`) jest poza zakresem tej sesji; zapisana w handoffie dla Orchestratora.

### DW-317: `check-audio-tiles.ps1` czeka na `audioRuleApplied` do 15 s bez progu czasu, więc przełączenie, po którym aplikacja w tle gra jeszcze kilka sekund, przechodzi jako `rule=ok`.
origin: Review 10.11 (niezależny przegląd, 2026-11-25 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/check-audio-tiles.ps1`, `Invoke-Switch` (`Wait-For -Seconds 15` na `Get-RuleProblems`; termin miksera 3 s liczy się dopiero po regule)
source_spec: epic-moonlight-native, ticket 10.11 (soczewka adversarial, ustalenie 9)
severity: low
reason: Kontrola sprawdza, że reguła przyszła i zgadza się z mikserem, a nie jak szybko po klawiszu. Wiersz pokazuje `late` tylko po 15 s. Próg (np. 2 s dla Moonlighta i Home, `pauseConfirmMs` + 2 s dla Netflixa) i zapis czasu klawisz → `audioRuleApplied` w `audio-tiles.jsonl` to nowa asercja poza zakresem planu 10.11 (macierz mówi tylko o ≤ 3 s miksera po wpisie). Do zrobienia: zapisać czas i dodać próg z przypadkami `-SelfTest`.
owner: initiative-headless-tests
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-moonlight-native, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-moonlight-native); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-318: Odczyt po zamknięciu MediaStation w `check-audio-tiles.ps1` ocenia tylko sesje istniejące w tej chwili, więc nie dowodzi, że Windows nie zapamiętał wyciszenia `msedge.exe` ani `Moonlight.exe`.
origin: Review 10.11 (niezależny przegląd, 2026-11-25 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/check-audio-tiles.ps1`, `finally` przebiegu (`Get-CloseProblems` po `CloseMainWindow`)
source_spec: epic-moonlight-native, ticket 10.11 (soczewka adversarial 11, edge-case-hunter 9)
severity: low
reason: Windows pamięta wyciszenie per ścieżka exe (zmierzone w przeglądzie: ton zabity wyciszony → następny ton tego samego exe startuje wyciszony; kopia pod inną nazwą startuje czysta). Drzewo bez sesji przy zamknięciu (zapauzowany Netflix, klient bez dźwięku) nie jest oceniane, więc zapamiętane wyciszenie prawdziwej aplikacji przeszłoby niezauważone. W E2E próba 2 po zamknięciu były 2 sesje, 0 wyciszonych. Przegląd dodał odciszenie pozostawionych wyciszonych sesji przed zamknięciem klientów (ścieżka zabitego MediaStation), ale nie sprawdzenie aplikacji bez sesji. Do zrobienia: przed `CloseMainWindow` zapewnić sesję każdego drzewa albo wiersz `info: close not applicable for <tree>: no session`.
owner: epic-deploy-resilience (2026-11-25 (auto), Winston: ticket obok story `--supervise`, Done when 2 epiki; był: epic-moonlight-native)
status: done
Update 2026-11-25 (auto), Winston (zamknięcie epic-moonlight-native), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): środek zaradczy rozstrzygnięty w AD-5, punkt „Awaria MediaStation a wyciszenie zapamiętane przez Windows”. (1) Dziennik wyciszeń `%LOCALAPPDATA%\MediaStation\audio-muted.json` (`pid`, czas startu, ścieżka exe; zapis atomowy przy zmianie reguły) tylko dla sesji, które AudioRouter sam wyciszył. (2) Sprzątanie przy starcie po oknie adopcji: odciszenie żywych procesów z dziennika spoza drzew z regułą (`audioStaleMuteCleared {pid}`) i jeden wpis `audioStaleMuteUnrecoverable {exe}` dla martwych; sesji spoza dziennika nie dotyka, bo należą do użytkownika. (3) Ostatnia szansa przy nieobsłużonym wyjątku: odciszenie drzew z regułą z budżetem 500 ms. (4) Zaakceptowane: twarde zabicie albo utrata zasilania razem z aplikacją. Stan usuwa następna aktywacja w MediaStation, a aplikacja uruchomiona wcześniej poza MediaStation startuje wyciszona; magazynu Windows nie zmieniamy. Gdzie budować: ticket epic-deploy-resilience obok story `--supervise` (Done when 2: zabicie procesu, restart z backoffem, adopcja), bo dopiero z nim sprzątanie biegnie samo po każdej awarii. Ten sam ticket poprawia lukę kontroli z tego wpisu. Jego `verify`: zabicie MediaStation z Netflixem albo Moonlightem w `Background` (wyciszonym) na UM760, po restarcie i adopcji żaden proces z dziennika nie zostaje wyciszony, a `check-audio-tiles.ps1` daje wiersz `info … no session` dla drzewa bez sesji. Wpis zamyka ten ticket. Slicing należy do Sofii.
Update 2026-11-25 (auto), Dev 11.3, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zbudowane w tickecie 11.3 (commit e868233dcef7a0e0038717510ce13f4c6796ef7b na gałęzi `ticket/11.3-dziennik-wyciszen-audio-muted-json-sprzatanie`). Dziennik `audio-muted.json`, sprzątanie po oknie adopcji, ostatnia szansa 500 ms i przełącznik testowy mają testy (`dotnet test MediaStation.slnx`: 4477 testów, 0 błędów, 1 pominięty opt-in DW-301). `tools/check-audio-tiles.ps1` działa w izolowanej instalacji, zapisuje przed `CloseMainWindow` wiersz `info: close not applicable for <tree>: no session` dla drzewa bez sesji i ma przebieg `-CrashRecovery` (K: twarde zabicie, restart i sprzątanie; D i T: ostatnia szansa przy nieobsłużonym wyjątku dispatchera i wątku). Przebiegi na żywo należą do etapu E2E (`fp-e2e`); prawdziwe `msedge.exe` i `Moonlight.exe` po awarii zostają do zbiorczego odbioru na UM760. Wątek poboczny: DW-321.

### DW-319: `NativeAppHost` i `MoonlightHost` mają kopię sesji hosta: `StopCoreAsync`, `WatchExit`, `LogAttached`, `Unregister`, klasę `Session` i rejestrację w `StartCoreAsync`.
origin: Dev 10.12 (2026-11-25 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Hosts/Native/NativeAppHost.cs`, `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs`
source_spec: epic-moonlight-native, ticket 10.12 (Boundaries & Constraints, Never)
severity: low
reason: Sweep 10.12 wydzielił tylko to, co nie dotyka stanu sesji: zamknięcie drzewa procesu (`ProcessTreeStop`), wybór korzeni (`ProcessRoots`) i start/otwarcie procesu (`SystemHostProcess`). Wspólna baza sesji to kod pod `_gate` z regułą DW-58 (`ProcessExited` najwyżej raz na proces) i z różnymi wpisami porażek startu (`nativeStartFailed` i `moonlightStartFailed`), więc zmiana jest zmianą zachowania pod współbieżnością, nie sprzątaniem. `BrowserHost.StopSessionAsync` ma ten sam wzorzec zamknięcia, ale świadomie nie używa `ProcessTreeStop` (grace 3 s, zawsze `CloseMainWindow`, zawsze zabija drzewo i dodaje `appId` do wpisu), więc włączenie go do wspólnej podstawy też zmienia zachowanie. Do zrobienia: osobny ticket z testami wyścigu stop / wyjście / start dla obu hostów.
Update 2026-11-25 (auto), Sofia (retro epic-moonlight-native), ran on MEDIASTATION (F7BSI, EliteMini Series): przeniesiony do epic-deploy-resilience, wpis 20 (parytet hostów, F1, F2) buduje wspólną bazę sesji z testami wyścigu.
Update 2026-11-27 (auto), Dev 11.20 [ticket 11.20], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zbudowano wspólną bazę `ProcessAppHost<TSession>` (`src/MediaStation.App/Hosts/ProcessAppHost.cs`) z `HostSession` i `HostTimes`/`HostWindow`/`HostEntryNames` (`HostSession.cs`, `HostTimes.cs`): sesja, rejestracja, `StopCoreAsync`, `WatchExit`, `LogAttached`, `Unregister`, adopcja, czekanie na okno od komendy z ostatnim `FindWindow`; `NativeAppHost` i `MoonlightHost` ją dziedziczą, `MoonlightHost` bez zmiany zachowania i nazw wpisów (zbiór wpisów `warn` `{nativeStartFailed, moonlightQuitFailed, processKillTimedOut}` pilnuje test źródła). Testy wyścigu stop / wyjście / start dla obu hostów: `tests/MediaStation.Core.Tests/HostSessionRaceTests.cs`. Gałąź `ticket/11.20-parytet-hostow-nativeapphost-sprawdza-zywy-proces` (commit w handoffie Dev 11.20); `dotnet test MediaStation.slnx`: 5416 testów, 0 porażek, 1 pominięty (opt-in DW-301); cztery pliki testów Moonlighta bez zmian, lista testów identyczna z baseline. Dodatkowa zmiana przy tym: `await Task.Yield()` w `RegisterForStartAsync` po zamknięciu poprzedniej sesji (kontynuacja nie blokuje wątku zegara; zachowanie hosta poza wątkiem bez zmian). Wpis zostaje otwarty: zamyka go Ticket lead po E2E `pass`.
owner: epic-deploy-resilience
status: done 2026-11-27 (ticket 11.20)

### DW-320: `Hwnd` sesji i post `AppWindowAttached` nie są pod `_gate` w `NativeAppHost` i `MoonlightHost`.
origin: `deferred` planu ticketu 10.3 (przeniesione przez Dev 10.12, 2026-11-25 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Hosts/Native/NativeAppHost.cs` (`session.Hwnd = window.Hwnd`, `_post(new AppWindowAttached(...))` po `LogAttached`), `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs` (to samo po starcie i po adopcji)
source_spec: epic-moonlight-native, plan ticketu 10.3 (`deferred`)
severity: low
reason: Okno ma szerokość milisekund, a Orchestrator ignoruje `AppWindowAttached` poza `Starting`, ale stop wywołany dokładnie między ustawieniem `Hwnd` a postem mógłby zobaczyć sesję z oknem, o którym Orchestrator jeszcze nie wie. Poprawka dotyka obu hostów i wymaga decyzji, czy ustawienie pola i post mają być jedną sekcją pod `_gate` (post pod lockiem to ryzyko zakleszczenia z pętlą Orchestratora). Zakres tego sweepu (bez zmiany zachowania) tego nie obejmuje.
owner: initiative-shell-moonlight-settings
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-moonlight-native, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-shell-moonlight-settings` (był: epic-moonlight-native); hosty Moonlight i aplikacji natywnych (`Hosts/Moonlight`, `Hosts/Native`, AudioRouter ich sesji): przy pracy nad hostami w inicjatywie hostów Moonlight i ustawień.

### DW-321: Dziennik `audio-muted.json` traci wpis procesu, gdy jego sesja znika z miksera, choć proces żyje, więc po awarii sprzątanie go nie zna.
origin: Dev 11.3 (przegląd, soczewka edge-case-hunter, 2026-11-25 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Platform/Audio/AudioRouterEngine.cs` (`MutedPids`, usuwanie nieobecnych sesji z `_assigned` w `Apply`)
source_spec: epic-deploy-resilience, ticket 11.3 (plan, `deferred`)
severity: medium (niezweryfikowane)
reason: Pidy dziennika liczą się z sesji, które AudioRouter trzyma w `_assigned`, a `Apply` usuwa z niego sesję, której nie ma już w wyliczeniu. Jeśli sesja wyciszonego procesu zniknie z miksera (proces przestał grać i zamknął sesję), a proces żyje i Windows zapamiętał wyciszenie jego exe, pid wypada z dziennika: awaria w tym stanie nie zostawia wpisu, więc następny start nie ma czego sprzątać. Do rozstrzygnięcia na żywo: (1) czy sesja Edge'a albo Moonlighta znika z miksera, gdy aplikacja w tle przestaje grać, a proces żyje; (2) czy Windows zapisuje wtedy wyciszenie per exe w chwili znikania sesji. Gdyby oba tak, wpis dziennika powinien trwać do końca procesu albo reguły, a nie do końca sesji (zmiana `MutedPids` i `AudioMuteJournal.Update`, test z sesją znikającą przy żywym procesie).
owner: epic-daily-use
status: done 2026-11-29 (ticket 14.8)
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `backlog po MVP` (był: epic-deploy-resilience); zmiana zachowania produktu bez epiki w MVP; Program Lead przydziela ją inicjatywie albo wpisowi backlogu.
Update 2026-11-29 (auto), Sofia, cięcie epic-daily-use, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): właściciel `epic-daily-use` (był: backlog po MVP); wpis 8. Decyzja użytkownika z planu „co dalej” (2026-11-29).
Update 2026-11-29 (auto), Dev 14.8, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): dziennik trzyma pid wyciszonego procesu po zniknięciu sesji do odciszenia albo końca reguły (`AudioRouterEngine`: mapa pid -> korzeń reguły dla nieobecnych wyciszonych sesji; pid odpada przy odciszeniu, końcu reguły, powrocie sesji i `UnmuteAll`/`Dispose`). Testy w `AudioRouterEngineTests.Journal.cs`; punkt żywy (prawdziwa awaria przy wyciszonym Edge albo Moonlighcie) `not-applicable`, powód `live checks off`, idzie do odbioru epiki na UM760.

### DW-322: Pozostałe kontrole `check-browserhost-*` i `check-browserhost-e2e.ps1` piszą `config\apps.json` użytkownika.
origin: Dev 11.5 (plan, 2026-11-25 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/check-browserhost-action.ps1`, `check-browserhost-reload.ps1`, `check-browserhost-reconnect.ps1`, `check-browserhost-restart.ps1`, `check-browserhost-tracer.ps1`, `check-browserhost-e2e.ps1`
source_spec: epic-deploy-resilience, ticket 11.5 (plan, `deferred`)
severity: low
reason: Ticket 11.5 przeniósł tylko `check-browserhost-adopt.ps1` do izolowanego data roota (kopia aplikacji, `install.json`, AD-17). Pozostałe kontrole `check-browserhost-*` i zestaw `check-browserhost-e2e.ps1` nadal podmieniają `%LOCALAPPDATA%\MediaStation\config\apps.json` użytkownika (kopia i przywrócenie w `finally`) i piszą profil oraz log w jego danych, więc przerwany bieg zostawia `apps.json.restore-bak`, a E2E tych kontroli nie wolno uruchamiać na maszynie z danymi użytkownika bez uwagi. Naprawa to ten sam wzór co w adopt: kopia aplikacji, `install.json`, `Write-CheckConfig`, profil i log pod katalogiem kontroli, asercje izolacji (hash `config\`, `Get-UserLogStartProblems`).
owner: initiative-headless-tests
status: open
Update 2026-11-26 (auto), Dev 11.15 [ticket 11.15], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): na polecenie Build lead etap E2E 11.15 nie uruchamia `check-browserhost-action.ps1` na żywo (nie dotyczy, DW-322); krótkie trzymanie (ok. 1,3 s, bez autorepeatu) pokrywa test jednostkowy `HookWatchdogTests`. Wpis zostaje otwarty.
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-deploy-resilience); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-323: Bieg L w `check-supervise.ps1` (krok 9) może zakończyć oczekiwanie na `snapshotPublished` dziecka, którego shell zaraz padnie.
origin: Build 11.5 #2 (E2E attempt 2, 2026-11-25 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/check-supervise.ps1`, warunek oczekiwania w okolicy linii 1576 (run L, od 11.4, `24c1d56`)
source_spec: epic-deploy-resilience, ticket 11.5 (plan, `## E2E checks`, attempt 2)
severity: low
reason: W pierwszym biegu `check-supervise.ps1 -Netflix` krok 9 (run L) padł: dziecko 1 zapisało `snapshotPublished` tuż przed awarią shella, warunek oczekiwania był spełniony od razu i kontrola nie przywróciła `index.html`. Powtórzenie przeszło (`VERDICT PASS`). Ticket 11.5 nie dotyka tego kodu ani `snapshotPublished` w `src`; przyczyna to wniosek z logów, nie odtworzony błąd. Dowód: `supervise-evidence-20261125183012`. Naprawa: warunek ma czekać na stan, który przeżywa awarię shella (nowe dziecko po restarcie), nie na sam wpis `snapshotPublished`.
owner: epic-deploy-resilience
status: done
Update 2026-11-27 (auto), Dev 11.23 [ticket 11.23], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): done in commit e8fcc478abe8db657dd90254d2c91aeb8a9b0d70. Przyczyna wg retro (Weryfikacja pkt 4) to nie rzadki wyscig kontroli, lecz semantyka logu produktu: `ShellOutbox.Drain` oddawal snapshot stronie przed jej `ready`, wiec `snapshotPublished` pojawial sie ok. 40 ms przed `navigationFailed` i warunek biegu L spelnial sie od razu (5 z 5 biegow). Produkt loguje teraz `snapshotPublished` tylko dla strony po `ready`, a bieg L i bieg W czekaja na `superviseChildReady` dziecka startujacego po przywroceniu pliku.

### DW-324: `OrchestratorLoopAdoptionWindowTests.Pause_and_close_deadlines_in_the_window_are_info_and_the_others_stay_warnings` pada sporadycznie (czeka 10 s na `pauseResolved`).
origin: Dev 11.8 (2026-11-25 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tests/MediaStation.Core.Tests/OrchestratorLoopAdoptionWindowTests.cs` (test z ticketu 11.5, `WaitFor` po `TimerElapsed` timera `pause`, l. ok. 99)
source_spec: epic-deploy-resilience, ticket 11.8 (plan, `Verification`: `dotnet test`)
severity: low
reason: Test pada w ok. 1 z 3 uruchomień samej klasy (`dotnet test --filter-class`), także na gałęzi bazowej `93221f0` bez zmian ticketu 11.8 (1 z 6 uruchomień w osobnym worktree), a w pełnym `dotnet test` raz na kilka. Pozostałe dwa testy klasy przechodzą. Nie dotyka go żaden plik ticketu 11.8. Przyczyna nie jest zbadana; podejrzenie: `TimerId` czyta komendę `ScheduleTimer` zaraz po `Post`, a `TimerElapsed` dla `pause` może przyjść przed ustawieniem stanu w pętli (wyścig testu, nie produktu). Do naprawy testem (czekanie na stan, nie na pierwszą komendę) albo do zbadania.
owner: epic-deploy-resilience
resolution: 2026-11-26 (auto), Dev 11.8 #3, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): przyczyna to wyścig testu, produkt jest poprawny. Adopcja okna (`AppWindowAttached` z `Adopted: true`) sama otwiera opuszczenie z własnym timerem `pause` (DW-189, tu `pause:2`), a `LaunchApp` je kończy (`CancelTimer`). Helper `TimerId(dispatched, "pause")` brał ostatni timer `pause` zaraz po `Post(Home)`: gdy pętla nie zdążyła jeszcze obsłużyć `Home`, był to timer 2 z już zakończonego opuszczenia, `TimerElapsed(2)` nie robił nic, a prawdziwy `pause:3` nie dostawał nigdy terminu, więc test czekał 10 s na `pauseResolved`. Pod obciążeniem pełnego przebiegu (równoległe testy) wyścig przegrywał za każdym razem na tej gałęzi; kolejność komend z diagnostyki: `ScheduleTimer:pause:2 ... SendPagePause, ScheduleTimer:pause:3`. Poprawka: `TimerIdAfter<SendPagePause>` czeka na timer `pause` zaplanowany po ostatnim `SendPagePause` (komendzie z `Home`). Dowód: sama klasa 15 z 15 przebiegów zielona (przed poprawką ok. 3 z 8 czerwonych), pełny `dotnet test` 3 z 3 zielone (4536 testów w `MediaStation.Core.Tests`). Bez zmian w `src/`.
status: closed

### DW-325: Po zastąpieniu progu 60 s gotowością awaria dziecka po ekranie głównym restartuje się co 1 s bez końca.
origin: Dev 11.11 (2026-11-26 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.Core/Supervise/SupervisorBackoff.cs (Next(childWasReady)), src/MediaStation.Core/Supervise/SupervisorRun.cs
source_spec: epic-deploy-resilience, ticket 11.11 (AD-17 „Gotowość”)
severity: low
reason: Dziecko, które zgłosiło gotowość i padło, zeruje licznik, więc kolejny start jest zawsze próbą 1 po 1000 ms. Dawniej awaria po ekranie głównym, ale przed upływem 60 s, rosła do 30 s. Dziecko, które pada tuż po ekranie głównym w pętli (np. crash w Orchestratorze po starcie), restartuje się więc co ok. 1 s bez limitu, a nie z narastającym odstępem. Decyzja, czy potrzebny jest limit restartów, dolny próg życia po gotowości albo zachowanie progu 60 s obok gotowości, należy do architektury (AD-2, AD-17). Plan 11.11 przyjął regułę z wpisu (gotowość zastępuje próg). Dotyczy też dziecka, które zostaje na ekranie błędu configu (nigdy nie jest gotowe) i pada po wielu godzinach: jego awaria jest dalej „poprzednia próba + 1”, bo życie dziecka już nic nie resetuje. Uzupełnienie (Dev 11.12, 2026-11-26 (auto)): rollback z 11.12 obejmuje tylko wersję, która nie zgłasza gotowości (AD-17 i opis wpisu definiują rollback przez brak gotowości). Wersja, która dochodzi do ekranu głównego i potem pada co sekundę, nie wraca do poprzedniej. Zmiana tej reguły zmieniłaby AD-2 i AD-17 oraz oczekiwania biegów K, W, R i A, więc DW-325 zostaje otwarty.
owner: architecture
status: open

### DW-326: AD-17 nie opisuje kanału --apply-version ani definicji gotowości jako dostarczonego snapshotu bez błędu configu.
origin: Dev 11.11 (2026-11-26 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: rchitecture-mediastation.md AD-17 (punkty „Gotowość” i „--supervise robi handoff”); src/MediaStation.App/Supervise/ApplyVersionRequestWatcher.cs, ApplyVersionMode.cs, ReadinessSignal.cs, src/MediaStation.App/Shell/ShellBridge.cs
source_spec: epic-deploy-resilience, ticket 11.11 (plan, Design Notes)
severity: low
reason: AD-17 mówi, że dziecko sygnalizuje gotowość „po pierwszym wyrenderowanym snapshotcie ekranu głównego”, i nie podaje, jak ręczne zastosowanie wersji trafia do działającego dziecka. Budowa przyjęła: (1) gotowość to pierwsze udane wysłanie do strony shella snapshotu z pustym configErrors, po komunikacie 
eady strony (bez nowej wiadomości Shell → Core, bo lista AD-16 jest zamknięta); (2) MediaStation.exe --apply-version <ścieżka> zostawia plik pply-version.request.json w staging\ data rootu, watcher w dziecku zabiera go i wysyła Event ApplyVersionRequested, Orchestrator odpowiada Commandem ApplyUpdate, a wykonawca pisze handoff-<pid supervisora>.json z nazwą wersji i kończy dziecko kodem 15 (ApplyVersion); kod 16 (ApplyVersionFailed) to odrzucenie albo brak odbiorcy w trybie CLI. Plik zamiast obiektu jądra o nazwie globalnej, bo AD-17 każe nazywać obiekty pary pid supervisora. Punkty zapisano w AD-17 jako „zbudowane” z (auto) (zasada „Zmiana AD w budowie”, pierwszy punkt), ale kierunek pliku staging\ i definicja gotowości są wyborem, który architektura powinna potwierdzić albo zmienić.
owner: architecture
status: open

### DW-327: `MediaStation.exe --apply-version` kończy się kodem 0, gdy dziecko zabrało plik żądania, nawet jeśli potem odrzuci cel.
origin: Dev 11.11 (2026-11-26 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Supervise/ApplyVersionMode.cs` (`ApplyVersionRunner.RunAsync`), `src/MediaStation.App/Supervise/ApplyUpdateExecutor.cs`
source_spec: epic-deploy-resilience, ticket 11.11 (plan, wiersz „`--apply-version`” macierzy I/O)
severity: low
reason: CLI sprawdza cel z `rejectCurrent: false` (autor może wołać exe dowolnej wersji) i uznaje usunięcie pliku `apply-version.request.json` za odbiór (`applyVersionDelivered`, kod 0). Wykonawca w dziecku sprawdza cel ostrzej (`rejectCurrent: true`, ma też `notSupervised`, `noTaskName`, błąd zapisu), więc żądanie zastosowania bieżącej wersji albo przy błędzie zapisu kończy się wpisem `applyUpdateRejected` albo `applyUpdateFailed` w logu, a autor widzi kod 0. Kod 0 znaczy „dziecko zabrało żądanie”, nie „wersja zastosowana”. Do rozstrzygnięcia przez architekturę: czy CLI ma czekać na wynik (plik wyniku albo zmianę wersji działającego supervisora) i kiedy kod 0 jest prawdziwym sukcesem.
owner: architecture
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): dopisek z retro epiki (R7, P7): `--apply-version` może zgłosić sukces także wtedy, gdy watcher startującego dziecka usunie plik żądania jako przestarzały (`ApplyVersionRequestWatcher.cs:45-50`, `ApplyVersionMode.cs:87-100`). Właściciel bez zmian.

### DW-328: Restart Windows albo wylogowanie w okresie próbnym gubi `--rollback-to`, więc zła wersja startuje z zadania bez rollbacku.
origin: Dev 11.12 (2026-11-26 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.Core/Supervise/SupervisorRun.cs`, `RollbackPolicy.cs`, `src/MediaStation.App/CompositionRoot.cs` (gałąź `StartDecision.Supervise`)
source_spec: epic-deploy-resilience, ticket 11.12 (plan, Design Notes, „Okres próbny tylko po handoffie”)
severity: low
reason: Supervisor wie, że wersja jest nowa, tylko z flagi `--rollback-to`, którą dostaje od poprzedniego supervisora przy starcie procesu. Akcja zadania ma samo `--supervise` (AD-17), więc restart Windows albo wylogowanie w okresie próbnym (od handoffu do pierwszej gotowości, sekundy do kilku minut) uruchamia supervisora z zadania bez `--rollback-to`. Zła wersja jest wtedy restartowana z backoffem bez końca i nie wraca do poprzedniej. Opcje: plik próby w data root (wersja, do której wracać, i licznik porażek, kasowany po pierwszej gotowości) albo flaga w akcji zadania, którą rollback zmienia razem z celem. Obie zmieniają AD-17.
owner: epic-daily-use
status: done
Update 2026-11-29 (auto), Sofia, cięcie epic-daily-use, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): właściciel `epic-daily-use` (był: architecture); decyzja w punkcie (3) wpisu 1 (Winston, AD-17), budowa we wpisie 3. Decyzja użytkownika z planu „co dalej” (2026-11-29).
Update 2026-11-29 (auto), Winston, wpis 14.1, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): decyzja (3) w AD-17 („Plik próby”): okres próbny trwa w `<data root>\probation.json` `{ schemaVersion: 1, version, rollbackTo, failedStarts }`; pisze go stary supervisor przed przepięciem zadania i każdy nieudany start; okres próbny ma też supervisor z samym `--supervise`, gdy plik wskazuje jego wersję; plik usuwa pierwsza gotowość, rollback i nieudany handoff, gdy zadanie wskazuje bieżącą wersję; stan nieczytelny daje `superviseProbationUnreadable` i brak okresu próbnego bez flagi; zdanie o zgubionym `--rollback-to` zastąpione regułą; buduje wpis 14.3.
Update 2026-11-29 (auto), Dev 14.3, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), commit 671ee0d8: zrobione. Okres próbny trwa w `<data root>\probation.json` `{ schemaVersion: 1, version, rollbackTo, failedStarts }` (`ProbationFile`, `ProbationStart`, port `IProbationFile`, `ProbationFileStore`, `DataPaths.Probation`): pisze go handoff przed przepięciem zadania, supervisor z flagą bez pliku swojej wersji i każdy nieudany start; supervisor z samym `--supervise` wznawia okres próbny z pliku (`superviseProbationResumed`) i robi rollback po trzecim nieudanym starcie łącznie przed restartem Windows i po nim. Plik usuwają: pierwsza gotowość, udany rollback, odrzucony plan rollbacku i nieudany handoff z zadaniem na bieżącej wersji; stan nieczytelny daje `superviseProbationUnreadable` i brak okresu próbnego bez flagi. Bez żywego przebiegu (`live checks off`): odbiór restartu Windows w okresie próbnym idzie do odbioru epiki na UM760.
Update 2026-11-29 (auto), Dev 14.14, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), commits 46cacfe9945a68b9df2842709bd6e35eb3d85bec i 3db107495f62d920972c41225bf2a90df919a3ff: koniec sesji Windows nie jest nieudanym startem (AD-17, „Koniec sesji Windows”). `SupervisorRun.RunAsync` czyta `SupervisorPorts.SessionEnd` po końcu dziecka (przed handoffem i liczeniem), w wyjątku startu i przed każdym startem; po sygnale nie ma `OnFailedStart`, rollbacku, handoffu ani restartu, a plik próby i lista odrzuconych zostają bez zmian (wpis `superviseSessionEnded`). Adapter `SessionEndSignalSource` w App łapie `SystemEvents.SessionEnding`/`SessionEnded` i ustawia poziom zamykania `0x3FF` z `SHUTDOWN_NORETRY`. Restart i wylogowanie na żywo sprawdza odbiór epiki na UM760 (kontrole na żywo wyłączone).

### DW-329: Suma `.sha256` z tego samego release'u chroni przed uszkodzeniem paczki, nie przed podmienionym release'em.
origin: Dev 11.13 (2026-11-26 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Update/Updater.cs` (`DownloadCoreAsync`), `tools/package.ps1`, `.github/workflows/release.yml`
source_spec: epic-deploy-resilience, ticket 11.13 (plan, wiersz „Zła suma” macierzy I/O), AD-17
severity: low
reason: Updater pobiera zip i plik `.sha256` z tego samego release'u i porównuje sumę zipa z sumą z pliku. To wykrywa uszkodzony albo ucięty transfer. Nie wykrywa podmiany: kto potrafi zmienić zasoby release'u (konto właściciela repo), zmieni oba pliki. Paczka nie ma podpisu, a repo jest publiczne i bez tokena (decyzja 2026-10-18). Dopóki aplikacja chodzi tylko na sprzęcie właściciela, ryzyko jest małe. Przed rozdaniem aplikacji innym trzeba podpisać paczkę (np. podpis Authenticode exe albo osobny klucz sprawdzany przez Updater) i dopisać to do AD-17.
owner: architecture
status: open

### DW-330: Updater nie cofa oferty, gdy `releases/latest` znów zwraca starszą wersję.
origin: Dev 11.13 (2026-11-26 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.Core/Orchestrator/Orchestrator.Update.cs` (`OnUpdateAvailable`), `src/MediaStation.App/Update/Updater.cs` (`CheckCoreAsync`)
source_spec: epic-deploy-resilience, ticket 11.13 (AD-17: wynik sprawdzenia to Event `UpdateAvailable` albo nic)
severity: low
reason: Wynik sprawdzenia to `UpdateAvailable{ version }` albo nic. Gdy właściciel usunie release po tym, jak Updater go zaproponował (albo `releases/latest` wróci do starszej wersji), kolejne sprawdzenie nic nie wysyła, więc oferta w snapshocie (`update.available`) zostaje. Użytkownik, który wybierze „Zainstaluj”, dostaje `UpdateDownloadFailed` z powodem `releaseChanged` i stan `failed`, bez zmiany wersji na dysku. Skutek jest bezpieczny, ale oferta wisi do restartu. Naprawa wymaga nowego Eventu (np. `UpdateWithdrawn`) albo wyniku „brak” z Updatera, czyli zmiany AD-17 i kontraktów.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `backlog po MVP` (był: epic-deploy-resilience); zmiana zachowania produktu bez epiki w MVP; Program Lead przydziela ją inicjatywie albo wpisowi backlogu.

### DW-331: Snapshot nie niesie informacji o rollbacku, więc Home nie pokazuje komunikatu „Nowa wersja <wersja> nie wystartowała, działa poprzednia.”
origin: Dev 11.14 (2026-11-26 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `web/shell/src/updateButton.ts`, `src/MediaStation.Core/Contracts` (pole `update` snapshotu), `ux-mediastation/EXPERIENCE.md` (Handoff: „Do dopisania w AD-17”)
source_spec: epic-deploy-resilience, ticket 11.14 (plan, Boundaries & Constraints → Never)
severity: low
reason: EXPERIENCE.md i DESIGN.md opisują linię po rollbacku (bez przycisku, ta sama pozycja co `update-status`), ale snapshot ma tylko `update{available, version, phase}` i nie wie, że supervisor cofnął wersję. Po rollbacku `rejected-versions.json` trzyma odrzuconą wersję, więc Updater nie oferuje jej ponownie, a Home nie mówi użytkownikowi, że aktualizacja się nie udała. Ticket 11.14 nie dodaje pola ani wiadomości (poza jego zakresem: AD-17 i kontrakty). Naprawa: pole `update.rolledBack{version}` (albo Event z logu supervisora) w AD-17, kontrakcie snapshotu i Shellu.
owner: architecture
status: open

### DW-332: Odrzucone `ApplyUpdate` pokazuje na Home ten sam komunikat co nieudane pobranie.
origin: Dev 11.14 (2026-11-26 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `web/shell/src/updateButton.ts` (`UPDATE_FAILED_STATUS`), `src/MediaStation.Core/Orchestrator/Orchestrator.Update.cs` (`OnUpdateCommandFailed`)
source_spec: epic-deploy-resilience, ticket 11.14 (plan, Design Notes: porażka `ApplyUpdate` daje `failed`)
severity: low
reason: EXPERIENCE.md ma jeden stan błędu z linią „Nie udało się pobrać aktualizacji. Wciśnij OK, żeby spróbować jeszcze raz.”. Gdy `ApplyUpdate` jest odrzucone (np. `notSupervised`, brak `install.json`, błąd zapisu pliku handoffu), pobranie się udało, a Home i tak mówi o pobieraniu, a kolejne OK pobiera paczkę od nowa i dochodzi do tego samego odrzucenia. Rozróżnienie wymaga nowego tekstu w EXPERIENCE.md i pola w snapshocie (np. `update.failure`), czyli zmiany AD-17 i kontraktów, a ticket 11.14 ich wyklucza. W produkcji supervisor zawsze jest (zadanie `--supervise`), więc odrzucenie wymaga zepsutej instalacji.
owner: architecture
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): dopisek z retro epiki (R9, P7): zainstalowany exe uruchomiony ręcznie, bez supervisora, pobiera i rozpakowuje paczkę, a `ApplyUpdate` odpowiada `notSupervised`; rozpakowany katalog zostaje (`UpdateGate.cs:18-31`, `UpdaterSetup.cs:18`; zasila DW-379). Właściciel bez zmian.

### DW-333: Hook klawiatury zdjęty przez system, gdy żaden klawisz nie jest trzymany, nie jest wykrywany przez watchdog.
origin: Dev 11.15 (2026-11-26 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Platform/Input/HookWatchdog.cs`, `src/MediaStation.App/Platform/Input/InputHub.cs` (`ReinstallHooks`)
source_spec: epic-deploy-resilience, ticket 11.15 (plan, Design Notes, „Sygnał watchdoga: ciche trzymanie”), DW-6
severity: low
reason: Watchdog z 11.15 widzi tylko ciche trzymanie: wpis klawiatury bez zdarzenia hooka dłużej niż `HookSilenceMs` (3 s). System zdejmuje hook LL, gdy callback przekroczy `LowLevelHooksTimeout`; gdy w tym czasie żaden klawisz nie jest trzymany, nic nie ciszeje i hook zostaje martwy do końca procesu (pilot bez Actions). `GetLastInputInfo` odrzucone w planie: nie wiadomo, czy system liczy wejście połknięte przez hook, a pad, HID i dotyk dawałyby fałszywe `warn` w kontrolach na żywo. Opcje: okresowy test żywotności (własne wstrzyknięcie z `InjectionMarker` i sprawdzenie, że hook je widzi, co dotyka klawiatury w trakcie pracy użytkownika) albo rejestracja ponowna co jakiś czas bez warunku. Obie zmieniają AD-8.
owner: epic-daily-use
status: done 2026-11-29 (ticket 14.6)
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `backlog po MVP` (był: epic-deploy-resilience); zmiana zachowania produktu bez epiki w MVP; Program Lead przydziela ją inicjatywie albo wpisowi backlogu.
Update 2026-11-29 (auto), Sofia, cięcie epic-daily-use, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): właściciel `epic-daily-use` (był: backlog po MVP); decyzja w punkcie (5) wpisu 1 (Winston, AD-8), budowa we wpisie 6. Decyzja użytkownika z planu „co dalej” (2026-11-29).
Update 2026-11-29 (auto), Winston, wpis 14.1, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): decyzja (5) w AD-8 („Watchdog hooka”): odświeżenie obu hooków bez warunku co `HookRefreshMs` = 10 000 ms, także przy trzymanym klawiszu, tą samą `ReinstallHooks`, bez `ResetHookState` i bez wpisu przy sukcesie; test żywotności przez `SendInput` odrzucony (może zerować licznik bezczynności systemu); buduje wpis 14.6.
Update 2026-11-29 (auto), Dev 14.6 [ticket 14.6], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zrobione drogą AD-8, decyzja (5): `HookWatchdog.Tick` rejestruje oba hooki ponownie bez warunku co `HookRefreshMs` = 10 000 ms przez `ReinstallHooks` (nowy hook przed zdjęciem starego), bez `ResetHookState` i bez wpisu logu przy sukcesie; ciche trzymanie działa jak dziś (`silentHold`). Porażka nowego hooka daje `inputHubError` raz na przejście w porażkę (raport przeniesiony z `ReinstallHooks` do watchdoga). Dowód: testy `HookWatchdogTests` z licznikiem fałszywej rejestracji; `dotnet test --filter "Category!=Desktop"` dał kod 0. Żywy hook zdjęty przez system: `not-applicable`, powód `live checks off`; sprawdza go odbiór epiki na UM760.
resolution: droga AD-8, decyzja (5): okresowe odświeżenie obu hooków co 10 s w `HookWatchdog`/`InputHub`; commity bef725ed51509ab48f9bd59a97cd393de3aaff3d (zmiana i testy) i 6e41a37776595f0313e467d902a189f1f5d8adc4 (poprawki z przeglądu: cel, który rzuca, i krok zegara wstecz).
Update 2026-11-30 (auto), Sofia, zamknięcie epic-daily-use, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): status bez zmiany (done, kod i testy 14.6). Odbiór, punkt Q6 (`tickets/epic-daily-use/epic-daily-use-um760-acceptance.md`, 2026-11-30): Home i strzałki działały od pierwszego naciśnięcia, `inputHookReregistered: 0`, ale najdłuższa przerwa bez klawisza w logu to 343 s, nie 15 min, więc cicha utrata hooka po długiej bezczynności nie była sprawdzona na żywo. Gdy wróci w codziennym użyciu, to nowy wpis DW.

### DW-334: AD-9 („okno maleje, a zaczepiony clip maleje z nim”) i notka DESIGN `osk-hint` są nieaktualne po 11.15.
origin: Dev 11.15 (2026-11-26 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `_bmad-output/architecture-mediastation/architecture-mediastation.md` (AD-9, „Wskazówka bez pola”), `_bmad-output/ux-mediastation/DESIGN.md` (`osk-hint`), `_bmad-output/ux-mediastation/EXPERIENCE.md`
source_spec: epic-deploy-resilience, ticket 11.15 (plan, Design Notes, „DW-300, odczyt (A)”), DW-300
severity: low
reason: Od 11.15 pas wskazówki zostaje w oknie OSK do końca pokazu, także po `SetOskTarget` (`OskView.HintSlot`), bo zaczepiony clip leży w oknie i nie może maleć pod kursorem. AD-9 mówi nadal, że okno maleje o rząd wskazówki i zaczepiony clip maleje z nim, a DESIGN `osk-hint` opisuje okno bez pasa po późnym polu. Ticket 11.15 nie zmienia architektury ani UX (poza jego zakresem). Naprawa: poprawić zdanie AD-9 (okno zachowuje pas, rząd wariantów otwiera się w nim bez zmiany wysokości) i notkę DESIGN; ewentualnie zdecydować, czy pusty pas ma inny wygląd.
owner: architecture (Winston), Sally
status: open

### DW-335: AD-9 („Okno produktu”) nie mówi o porcie bez okna po `oskWindowCreateFailed` ani o monitorze shella jako podstawie rozmieszczenia okna OSK.
origin: Plan 11.16 (2026-11-26 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `_bmad-output/architecture-mediastation/architecture-mediastation.md` (AD-9, „Okno produktu”; AD-2, wyjątek OSK w WPF)
source_spec: epic-deploy-resilience, ticket 11.16 (plan, Design Notes), DW-235, DW-236
severity: low
reason: Od 11.16 start App przeżywa porażkę utworzenia okna OSK: `OskWindowStartup.Create` daje wpis `oskWindowCreateFailed {stage}` i `OskHwnd` 0, a `WindowlessOskPort` zamyka każde pokazanie (`oskShowFailed`, `OskCloseRequested(showId, Back)`), więc tryb `osk` nie zostaje otwarty. Okno bierze też monitor i skalę z okna shella (`rcMonitor` dzielony przez `GetDpiForWindow / 96`, szew `ShellMonitor`), a region liczy w skali tego monitora; przy nieznanym monitorze wraca do ekranu głównego (`oskMonitorUnavailable`). AD-9 mówi o położeniu względem ekranu głównego i nie opisuje portu bez okna. Ticket 11.16 nie zmienia architektury (poza jego zakresem). Naprawa: dopisać do AD-9 oba zdania (port bez okna i monitor shella jako podstawa położenia, z regułą nieznanego monitora) oraz nowe wpisy logu do listy wpisów OSK: `oskWindowCreateFailed`, `oskWindowRegionFailed`, `oskMonitorUnavailable` i `oskWindowlessCloseFailed` (`error` portu bez okna, gdy pętla nie przyjmie `OskCloseRequested`), a od Review 11.16 także `oskWindowDiscardFailed` (`warn` ze `stage`, gdy `Close()` okna po porażce rzuci, więc okno może jeszcze istnieć). Do AD-9 („Wskaźnik”) dopisać też regułę Review 11.16: ruch z puszczonym przyciskiem czeka na koniec przebiegu wejścia, a zwolnienie w tym samym przebiegu robi z niego ruch wciśnięcia.
owner: architecture (Winston)
status: open

### DW-336: Wciśnięcie poza oknem OSK i przeciągnięcie nad klawisz ze starym `_pressed` daje klik, gdy żaden ruch z puszczonym przyciskiem nie doszedł do okna.
origin: Review 11.16 (2026-11-26 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Shell/OskPanelController.cs` (`Pointer`, gałąź `Move`, `Release`)
source_spec: epic-deploy-resilience, ticket 11.16 (plan, macierz DW-246; Review Triage Log), DW-246
severity: low
reason: Poprawka DW-246 działa tylko wtedy, gdy między utraconym zwolnieniem a następnym `Up` do okna dojdzie `Move` z puszczonym przyciskiem albo `Leave`. Ciąg: wciśnięcie na klawiszu k, wyjście bez `MouseLeave`, zwolnienie poza oknem, wciśnięcie poza oknem, przeciągnięcie nad k z wciśniętym przyciskiem, zwolnienie nad k. Każdy ruch, który okno widzi, ma przycisk wciśnięty, więc stare `_pressed = k` zostaje i `Up` nad k jest klikiem bez wciśnięcia w oknie (znak albo zamknięcie „Gotowe”). Przegląd planu i Review 11.16 oceniły ścieżkę jako mało prawdopodobną (wymaga wyjścia kursora bez `MouseLeave`). Opcje: wiązać `Up` z `Down`, które okno naprawdę widziało (czas wiadomości `Down` i `MouseEnter` po nim), albo przechwycenie myszy (`CaptureMouse` przy `Down`, `LostMouseCapture` jak `Leave`), co dotyka AD-9 („Wskaźnik”) i clipu.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `backlog po MVP` (był: epic-deploy-resilience); zmiana zachowania produktu bez epiki w MVP; Program Lead przydziela ją inicjatywie albo wpisowi backlogu.

### DW-337: Stan lewego przycisku w prawdziwym kliku i przytrzymaniu z ruchem nie jest sprawdzony ani testem, ani kontrolą na żywo.
origin: Review 11.16 (2026-11-26 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Shell/OskWindow.xaml.cs` (`RaisePointer`), `tools/check-osk-netflix.ps1` (`Invoke-MouseClick`, `Invoke-MouseHold`, kroki 4 i 4.7)
source_spec: epic-deploy-resilience, ticket 11.16 (plan, Auto Run Result, ryzyko resztkowe 3; Review Triage Log), DW-246, DW-245
severity: medium
reason: `OskPointerEvent.LeftButtonDown` pochodzi z `e.LeftButton` WPF (`GetKeyState`). Test okna w harnessie widzi tylko przycisk puszczony, a testy kontrolera i portu podają stan ręcznie. Kliki i przytrzymania `check-osk-netflix.ps1` wysyłają `LEFTDOWN` i `LEFTUP` bez ruchu między nimi, więc kroki 4, 4.6 i 4.7 nie przechodzą przez ruch z wciśniętym przyciskiem ani przez ruch w zwolnieniu (poprawka Review 11.16 w `RaisePointer`). Błędne „puszczony” w trakcie wciśnięcia gubiłoby klik z drganiem pilota-myszy i przytrzymanie z drganiem w klawiszu (DW-245), a żaden test by nie padł. Naprawa: w kroku 4 klik z ruchem 1 px między `LEFTDOWN` a `LEFTUP` oraz `LEFTUP` z ruchem w tym samym `SendInput` (asercja: znak w polu, jeden `oskPointerApplied`), a w kroku 4.7 `-WhileHeld` z ruchem 1 px przy przytrzymaniu „Usuń” (asercja: usunięte znaki jak dziś). Dotyk i pióro (promocja do myszy) na UM760 nie dotyczą: brak takiego wejścia.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `backlog po MVP` (był: epic-deploy-resilience); zmiana zachowania produktu bez epiki w MVP; Program Lead przydziela ją inicjatywie albo wpisowi backlogu.

### DW-338: Port bez okna OSK otwiera i zamyka tryb `osk` przy każdym fakcie `textFocus`, z `warn` za każdym razem i połykaniem klawiszy pilota w tej chwili.
origin: Review 11.16 (2026-11-26 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Platform/Window/WindowlessOskPort.cs`, `src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs`, `src/MediaStation.Core/Orchestrator/Orchestrator.TextFocus.cs`
source_spec: epic-deploy-resilience, ticket 11.16 (plan, Design Notes „Port bez okna zamyka każde pokazanie”; Review Triage Log), DW-235
severity: low
reason: Po `oskWindowCreateFailed` Orchestrator nadal wysyła `ShowOsk` i `SetInputRouting(Osk)` na każde pole z fokusem; port bez okna zamyka pokazanie przez posta `OskCloseRequested(showId, Back)`. Klawisze, które przyjdą przed obsługą posta, idą do `Deliver` i giną bez śladu, routing przełącza się przy każdym polu, a log dostaje `oskShowFailed` na każdy fokus (wpis wskazuje porażkę pokazania, nie przyczynę ze startu). Stan występuje tylko po rzadkiej porażce startu i nie zostawia trybu `osk` otwartego, więc nie blokuje. Opcja: flaga Orchestratora „OSK niedostępna” ze startu (`OskHwnd` 0 i port bez okna), przy której `textFocus` nie otwiera OSK; zmienia AD-9 i AD-8.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `backlog po MVP` (był: epic-deploy-resilience); zmiana zachowania produktu bez epiki w MVP; Program Lead przydziela ją inicjatywie albo wpisowi backlogu.

### DW-339: Seria „Usuń” z przytrzymanego przycisku myszy nie kończy się, gdy kursor wychodzi z okna OSK ani gdy przycisk jest puszczony poza oknem; kończy ją dopiero powrót kursora do okna.
origin: E2E 11.17, przebieg 1 (`osk-netflix-evidence-20261126-213116`, podkrok 4.7e `cursor-series-exit`), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Shell/OskWindow.xaml.cs` (`MouseLeave`, `PreviewMouseLeftButtonUp`, `RaisePointer`), `src/MediaStation.App/Shell/OskPanelController.cs` (`Pointer`, `Leave`, `Move` z `LeftButtonDown` false, `_hold`)
source_spec: epic-osk, ticket 8.16 (AD-8, „Przytrzymanie w `osk`”: koniec serii przy `Leave`), DW-280, DW-246, DW-336
severity: medium (skutek: seria kasuje całe pole bez udziału użytkownika; rzadkość: tylko po zdjęciu zaczepu w trakcie przytrzymania)
reason: Dowód z logu przebiegu (`mediastation-2026-11-26.jsonl`, 21:32:17-21:32:19): przycisk wciśnięty na „Usuń”, w trakcie serii zaczep zdjęty (`ClipCursor(0)`) i kursor przestawiony nad okno (`SetCursorPos`), po czterech interwałach przycisk puszczony poza oknem. Z czasów wynika, że okno nie dostało ani `MouseLeave`, ani `Up` (czas puszczenia z kodu kontroli, nie z logu): 15 wpisów `oskPointerApplied` `hold` `deleted` idzie co ok. 118 ms od 21:32:17.265 do 21:32:18.945, także po wyjściu (21:32:17.5) i po puszczeniu (21:32:18.07); ostatni zbiega się z powrotem kursora do okna, a pierwszy `Move` z puszczonym przyciskiem (poprawka DW-246 z 11.16) kończy `_hold`. Seria skasowała całe pole (8 znaków, 14 wpisów) i dalej kasowała pusty. Bez powrotu kursora seria idzie do `MaxRepeatHoldMs` (60 s, DW-279). Testy okna (`OskWindowHitTestTests`, `OskPointerTests`) podają `Leave` i `Move` ręcznie, więc tego nie widzą; krok 4.7e kontroli jest pierwszym pomiarem na żywo (DW-280). Zakres niepewności: wejście kontroli to `mouse_event` i `SetCursorPos`, a nie sprzętowa mysz; z zaczepem wyjście jest możliwe tylko przez zaokrąglone rogi, więc skutek dla użytkownika to rzadki przypadek (zaczep zdjęty przez obcy foreground w trakcie przytrzymania, DW-246). Opcje: `CaptureMouse` przy `Down` z `LostMouseCapture` jak `Leave` (dotyka AD-9 „Wskaźnik” i zaczepu, jak w DW-336), albo koniec serii przy zmianie okna `foreground` i przy braku wiadomości myszy dłużej niż interwał serii (DW-279).
owner: epic-netflix-player
status: done 2026-11-28
resolution: Port pyta okno o kursor przy każdym terminie przytrzymania (IOskSurface.ReadPointer()) i podaje panelowi Move przed Tick; seria kończy się przy kursorze poza oknem albo nad innym klawiszem. Dowód: testy (a) i (b) czerwone przed zmianą, zielone po (5438 testów, 0 porażek); żywy przebieg 	ools/check-osk-netflix.ps1 -StrictKnownRed na UM760 (kod 0, osk-netflix-evidence-20261128-041532): 4.7e cursor-series-exit deletesAtExit 2, deletesAfterExit 2, deletesLater 2, knownRed puste, cursor-series-exit-reengage clipRestored true. Prawdziwy pilot-mysz potwierdza zbiorczy odbiór na UM760 [ticket 13.14].
Update 2026-11-26 (auto), Dev 11.17 (próba 2), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): kontrola `tools/check-osk-netflix.ps1` nazywa ten wpis: część 4.7e o serii po wyjściu i po puszczeniu to linia `KNOWN RED (DW-339)`, rekord `known-red` i lista `knownRed` w podsumowaniu, nie porażka; `-StrictKnownRed` robi z niej problem. Pole ma 16 znaków dopełnienia, więc seria go nie opróżnia i kolejne podkroki mają oczekiwany tekst. Przypadki `-SelfTest`: `dw339-*` w `tools/check-run-entries.ps1`. Gdy produkt zostanie poprawiony, linia znika sama (zielony przebieg bez `knownRed`), a ten wpis się zamyka [ticket 11.17].
Update 2026-11-27 (auto), Orchestrator, wpisane przez Build leada epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): bez biletu w epic-deploy-resilience; wpis zostaje otwarty z `owner: epic-netflix-player`, a Sofia tnie go na bilet przy inception tej epiki. Wejście w E2E 11.17 było syntetyczne (`mouse_event`, `SetCursorPos`), więc prawdziwy pilot-mysz musi potwierdzić defekt w zbiorczym odbiorze na UM760.
Update 2026-11-27 (auto), Sofia, inception epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): bilet 13.14 (bug, wyjątek od Boundaries w Notes epiki); prawdziwy pilot-mysz potwierdza defekt i naprawę w zbiorczym odbiorze na UM760.
Update 2026-11-28 (auto), Dev 13.14 [ticket 13.14], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): poprawka w kodzie. `WindowOskPort.OnHoldElapsed` przy każdym terminie przytrzymania pyta okno o kursor (`IOskSurface.ReadPointer()`, domyślnie `null`; `OskWindow.ReadPointer()` czyta pozycję systemu przez `ReadMouse`, klawisz `null` poza oknem) i podaje panelowi wynik jako `Move` przed `Tick`. Kursor poza oknem albo nad innym klawiszem kończy przytrzymanie regułą panelu (8.16). Bez przechwycenia myszy i bez zmian w `web/page`; odczyt nie ocenia przycisku (puszczenie w oknie ma własne `Up`). Testy w `WindowOskPortTests` (kolejność z Reproduction: wyjście bez `Leave`, puszczenie bez wiadomości; ten sam klawisz; inny klawisz; szczelina; brak odczytu; wyjątek odczytu; wyjście przed progiem) i `OskWindowHitTestTests` (`ReadPointer` na prawdziwym oknie). Czerwony wynik sprzed zmiany portu: 6 z 7 nowych testów padło (po wyjściu kursora seria kasowała dalej: 10 kasowań po wyjściu zamiast 0, 13 zamiast 3 po „puszczeniu” poza oknem), po zmianie wszystkie zielone. Kontrola `tools/check-osk-netflix.ps1`: luka produktu w 4.7e to teraz problem, nie `KNOWN RED`; `-StrictKnownRed` bez znanych czerwonych kroków. `status: done` z `resolution` pisze etap E2E po zielonym 4.7e.

### DW-340: Krok 7 kontroli OSK nie próbkuje czasu od wpisu `oskClosed` do powrotu `Wait-OskClosed`; stoper próbek po zamknięciu startuje dopiero po nim.
origin: Review 11.17 (2026-11-27 (auto), przegląd niezależny bmad-review, soczewki adversarial, edge-case-hunter, verification-gap), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/check-osk-netflix.ps1` (krok 7: `Wait-OskClosed -DeferShellCheck`, `$afterWatch`, `Measure-AfterCloseSamples`)
source_spec: epic-deploy-resilience, ticket 11.17 (DW-276)
severity: low (E2E 11.17 próba 2: w 104 próbkach bez hover i podglądu; luka dotyczy tylko okna czekania na `pageOskDelivered {active: false}` i ukrycie okna, zwykle krótkiego, najwyżej 7 s)
reason: `Wait-OskClosed` czeka na `oskClosed`, `pageOskDelivered {active: false}` i ukryte okno; dopiero potem startuje stoper i pierwsza próbka. Hover albo podgląd, który pojawi się i zniknie w tym czasie, nie jest widoczny. Przegląd 11.17 poprawił tylko część bez żywego przebiegu: pierwsza przerwa liczy się od startu stopera (`review-after-close-one-late-sample-is-not-measured`), a komentarze mówią, skąd liczy się czas. Poprawka pełna: liczyć `t` od chwili wpisu `oskClosed` (albo próbkować już w czasie czekania) i sprawdzić na żywo, że krok 7 nie dostaje fałszywej czerwieni z przerwy na początku.
owner: initiative-headless-tests
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-deploy-resilience); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-341: Budżet czekania po Back (`Get-ShellAfterBackBudgetMs`) to najdłuższa droga przy bezczynnym wątku menedżera okien, nie twarda granica; miejsca wywołania nie mają testu.
origin: Review 11.17 (2026-11-27 (auto), przegląd niezależny bmad-review, soczewki edge-case-hunter, verification-gap), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/MediaStation.Checks.psm1` (`Get-ShellAfterBackBudgetMs`), `tools/check-netflix-dpad/steps-11-search.ps1` (`Close-OskByBack`), `tools/check-osk-netflix.ps1` (`Assert-NoShellAfterBack`)
source_spec: epic-deploy-resilience, ticket 11.17 (DW-291, DW-293)
severity: low (E2E 11.17 próba 2: brak `shellForeground` i `ShowShell` po Back w krokach 11 i 13c; w liniach bazowych też 0)
reason: `Win32WindowManagerPort.cs` (komentarz `ReconcileIntervalMs`) mówi, że okres sondy plus `foregroundSettleMs` to nie jest granica ogólna: `WM_TIMER` czeka na kolejkę wątku i `Drain`, a ocena jest odroczona, gdy komenda okienna nie ma wyniku. `ShowShell` albo `foregroundChanged owner=shell` po budżecie nie jest liczony. Do tego żaden przypadek `-SelfTest` nie sprawdza, że oba miejsca wywołania podają ten sam budżet jako sen i jako `-WindowMs` (przypadki `dw293-*` wołają funkcje modułu osobno). Przegląd 11.17 poprawił tylko komentarze. Poprawka: przypadki na wyciągniętych `Close-OskByBack` i `Assert-NoShellAfterBack` z atrapami (`foregroundSettleMs` 2000, `owner=shell` 2,9 s po zamknięciu) i, jeśli trzeba, skan logu dłuższy od snu.
owner: initiative-headless-tests
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-deploy-resilience); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-342: `Wait-OskSettled` zamyka każdą otwartą OSK jako „late autofocus” bez sprawdzenia, czy przed `oskOpened` był `pageTextFocus {active: true}`.
origin: Review 11.17 (2026-11-27 (auto), przegląd niezależny bmad-review, soczewki adversarial, edge-case-hunter), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/check-netflix-dpad/steps-11-search.ps1` (`Wait-OskSettled`, wołane w `Walk-RingToField` i w 13c)
source_spec: epic-deploy-resilience, ticket 11.17 (DW-238); AD-9 (OSK otwiera się na fokus pola strony)
severity: medium (fałszywa zieleń: regresja produktu, która otwiera OSK bez pola, przed 11.17 dawała czerwień strzałek w kroku 11, teraz jest notą i rekordem `late-autofocus`)
reason: Kontrola nie odróżnia późnego autofokusu Netflixa od OSK otwartej bez fokusu pola. Reguła „każde `oskOpened` ma przed sobą `pageTextFocus {active: true}` od ostatniego `oskClosed`” wymaga najpierw dowodu z logów zielonych przebiegów, że ta para zawsze występuje w krokach 1-17; przegląd 11.17 nie czytał logów aplikacji i nie zmienił tej decyzji bez żywego przebiegu. Poprawka: czysta funkcja nad wpisami logu (para `pageTextFocus`/`oskOpened`), problem przy otwarciu bez fokusu, przypadki `-SelfTest` zielony i czerwony, potem przebieg D-pad.
owner: initiative-headless-tests
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-deploy-resilience); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-343: Podkrok 4.7d i seria 4.7e kontroli OSK mają dwie niesprawdzone przesłanki: dojście do „Gotowe” i zgodność liczby kasowań z długością pola w czasie biegnącej serii.
origin: Review 11.17 (2026-11-27 (auto), przegląd niezależny bmad-review, soczewki adversarial, edge-case-hunter), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/check-osk-netflix.ps1` (4.7d `ok-hold-done-walk`; `Get-SeriesExitFindings`, warunek `$productGap.Count -eq 0`)
source_spec: epic-deploy-resilience, ticket 11.17 (DW-280, DW-339); ticket 8.16 AC 3
severity: low (E2E 11.17 próba 2: 4.7d zielony dwa razy, pole po 4.7e zgodne z oczekiwaniem; obie luki dają fałszywą zieleń tylko przy zmianie układu klawiatury albo przy kasowaniu bez wpisu)
reason: (1) Droga `up x3, left x10, down x3, right x2` ma kończyć się na „Gotowe”, ale nic tego nie sprawdza; log `oskActionApplied` nie podaje klawisza. Długie OK na innym klawiszu, który nie pisze (warstwa, shift), też przechodzi. (2) Gdy seria biegnie dalej (DW-339, `productGap` niepusty), warunek „znaków utraconych tyle, ile wpisów kasowania” nie jest sądzony, więc kasowanie bez wpisu jest wtedy niewidoczne. Poprawka wymaga żywego przebiegu: (1) fakt fokusu panelu albo krótkie OK w tym miejscu jako kontrola; (2) ponowny odczyt licznika i długości po zakończeniu serii (po powrocie kursora i jednym interwale) i porównanie wtedy.
owner: initiative-headless-tests
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-deploy-resilience); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-344: `SuperviseStartInfoTests.Kill_ends_the_process_of_the_child_and_leaves_the_processes_under_it_alive` bywa czerwony: pierwszy potomek `cmd.exe` to `conhost.exe`, który kończy się razem z powłoką.
origin: Dev 11.18, 2026-11-27 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series); jedna porażka w pełnym `dotnet test MediaStation.slnx`
location: `tests/MediaStation.App.Tests/SuperviseStartInfoTests.cs` (`FindChildOf`, linia 46: `Process.GetProcessById(grandchildId)` po `Kill`)
source_spec: epic-deploy-resilience, ticket 11.12 (AD-17, limit gotowości 120 s)
severity: low (test środowiska: raz na pełny przebieg, osobno 3 z 3 zielone; Build lead go zna jako flaky tylko z tego wpisu)
reason: Test uruchamia `cmd.exe /c ping -n 60 127.0.0.1 > nul` i bierze za „wnuka” pierwszy proces o `ParentProcessId` równym pidowi powłoki (`FindChildOf`). Przy obciążeniu (pełny przebieg obu projektów równolegle) to bywa `conhost.exe`, a nie `ping.exe`; `conhost.exe` kończy się razem z powłoką po `Kill`, więc `Process.GetProcessById` rzuca „Process with an Id of N is not running” i test pada, choć produkt działa jak ma. Poprawka (tylko test): wybierać potomka po nazwie obrazu (`ping.exe`), ponawiać wyszukiwanie do 10 s i sprawdzać, że wnuk żyje przed `Kill`.
owner: initiative-headless-tests
status: done 2026-12-05
Update 2026-12-05 (auto), Dev backlog-35, ran on ALDER (B760 Pro RS/D4, Windows 11 Home): ten sam błąd, domknięty w `DW-443` (ticket backlog-35): test wybiera `PING.EXE` po nazwie obrazu zamiast pierwszego wiersza WMI, sprawdza stan tego samego procesu przez trzymany uchwyt i sprząta swoje procesy.
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-deploy-resilience); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-345: Reguła `preconditions-could-not-run` czyta tylko tekst warunku `if` najwyższego poziomu, więc warunek wstępny zapisany inaczej znowu kończy kontrolę kodem 1.
origin: Review 11.18 (bmad-review: Adversarial, Edge-Case Hunter, Verification Gap), 2026-11-27 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/check-checks-module.ps1` (`Get-PreconditionThrows`: filtr `$inside` pomija `if` w funkcji, w `try` i w innym `if`; regex `$asksFile` na tekście warunku)
source_spec: epic-deploy-resilience, ticket 11.18 (DW-258)
severity: low (dziś żadna z sześciu kontrol listy nie ma takiego warunku; ograniczenie opisane w nagłówku reguły)
reason: Nie są widziane: test zapisany najpierw w zmiennej (`$ok = Test-Path ...; if (-not $ok) { throw }`), `if` z warunkiem pliku wewnątrz `try` najwyższego poziomu, i błąd kończący bez `throw` (`Get-Content` brakującego pliku przy `$ErrorActionPreference = 'Stop'`). Każdy z nich daje kod 1 (czytany jak FAIL), a reguła jest zielona. Możliwa poprawka: dla warunków plików pomijać tylko `if` w funkcji (nie w `try`/`if`), po sprawdzeniu, czy dzisiejsze kontrole nie dają wtedy fałszywych trafień; albo test zachowania: każdy warunek kodu 2 z nagłówka kontroli ma przypadek w jej `-SelfTest`.
owner: initiative-headless-tests
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-deploy-resilience); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-346: Przypadki `-SelfTest` warunków wstępnych (DW-258) nie sprawdzają, że kontrola kończy się przed `Wait-ForegroundLock`.
origin: Review 11.18 (bmad-review: Adversarial, Edge-Case Hunter, Verification Gap), 2026-11-27 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/check-browserhost-errors.ps1`, `-reconnect.ps1`, `-restart.ps1`, `-tracer.ps1` (`Invoke-SelfTest`), `tools/check-moonlight-return.ps1` (`Get-CouldNotRunProblems`)
source_spec: epic-deploy-resilience, ticket 11.18 (DW-258)
severity: low (dziś każdy warunek stoi przed blokadą; przesunięcie za blokadę wymaga zmiany kodu kontroli)
reason: Przypadki sprawdzają tylko kod 2 i wiersz `VERDICT could not run:`. Z `LOCALAPPDATA` w folderze tymczasowym blokada jest zawsze wolna, więc warunek przesunięty za `Wait-ForegroundLock` nadal przechodzi, a na żywo kontrola czekałaby do 240 min, zanim zgłosi brak publikacji. Możliwa poprawka: w każdym przypadku położyć w `<tmp>\MediaStation\pause-measure\foreground.lock` blokadę z żywym pidem (np. pidem testu) i sprawdzić, że dziecko kończy się od razu z powodem warunku.
owner: initiative-headless-tests
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-deploy-resilience); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-347: Kontrola scalenia `dotnet test` nie liczy pominięć `ForegroundTextSinkNotepadTests` z powodem DW-310/DW-311, więc wada, przez którą żadne przejęcie foreground się nie udaje, daje zieloną bramkę.
origin: Review 11.18 (bmad-review: Adversarial, Edge-Case Hunter, Verification Gap), 2026-11-27 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `_bmad/custom/fp-orchestrator.toml` (`merge_checks`, wpis `dotnet test`); `tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs` (`RequireForeground`, `Step`, `RunBurst`)
source_spec: epic-deploy-resilience, ticket 11.18 (DW-310, DW-311)
severity: low (przy dostępnym pulpicie E2E 11.18 dało 0 pominięć z powodu foreground; pominięcie jest widoczne w wyniku `dotnet test`, ale nikt go nie sądzi)
reason: Od 11.18 każde nieudane przejęcie foreground kończy test pominięciem z powodem, nie porażką. Wada pomocnika testu albo `Win32ForegroundTarget.IsForeground`, przez którą żadne przejęcie się nie udaje, pomija całą klasę, a `dotnet test` kończy się kodem 0. Do tego reguła ponowienia Build leada w polu `severity` DW-310 (ponowienie przy komunikatach o foreground) jest po 11.18 zbędna. Możliwa poprawka: kontrola scalenia z `--logger trx`, która przy dostępnym pulpicie daje porażkę, gdy więcej niż jeden test klasy jest pominięty z powodem DW-310/DW-311; regułę ponowienia usunąć z zapisów Build leada.
owner: initiative-headless-tests
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-deploy-resilience); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.
Update 2026-12-03 (auto), Dev 2.4, ran on ALDER (B760 Pro RS/D4): the gate `tools/run-gates.ps1` counts skipped tests from the TRX files and exits with a code other than 0 when `skipped>0`; the entry stays `open` until ticket 7 (`merge_checks` calls the gate): partial closure.

### DW-348: `SingleInstanceTests.An_abandoned_mutex_is_taken_with_a_warning` bywa czerwony w pełnym `dotnet test`, choć osobno przechodzi.
origin: Build lead epic-deploy-resilience, kontrole scalenia 11.14 (Dev 11.14, jedna porażka) i 11.18 (bieg 2 z 3 pełnych), 2026-11-27 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tests/MediaStation.App.Tests/SingleInstanceTests.cs` (`An_abandoned_mutex_is_taken_with_a_warning`), `src/MediaStation.App/SingleInstance.cs`
source_spec: epic-deploy-resilience, ticket 11.2 (R4/N3, `mutexUnavailable` i `mutexAbandoned`)
severity: low (test środowiska: raz na kilka pełnych przebiegów, porażka w 4 ms; osobno `SingleInstanceTests` 5 z 5 zielone na master `eae2eea`; ani 11.14, ani 11.18 nie dotykają `SingleInstance`)
reason: Test porzuca mutex `Local\MediaStation.SingleInstance` (albo jego testowy odpowiednik) w jednym wątku i oczekuje, że drugi właściciel weźmie go z ostrzeżeniem. W pełnym przebiegu obu projektów naraz porażka pojawia się sporadycznie; prawdopodobna przyczyna to współdzielona nazwa mutexu z innym testem lub procesem w tej samej sesji albo zależność od kolejności wątków. Przyczyny nie ustalono. Poprawka (tylko test): unikalna nazwa mutexu na test i jawne czekanie na koniec wątku porzucającego przed asercją.
owner: initiative-headless-tests
status: done 2026-12-02
Update 2026-11-28 (auto), Build lead epic-netflix-player, kontrole scalenia 13.1, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): jedna porażka w biegu 3 z 3 pełnych `dotnet test` (`SingleInstanceTests.cs:77`, `Assert.True` = False); biegi 1 i 2 zielone; gałąź 13.1 nie zmienia `src/` ani `tests/`.
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-deploy-resilience); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.
Update 2026-11-29 (auto), Epic lead epic-daily-use, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): w epice czerwony w pełnym `dotnet test --filter "Category!=Desktop"` co najmniej 4 razy (Dev 14.11 dwa razy, Dev 14.10 raz, kontrola scalenia 14.12 raz, `Assert.True() Failure` w 5 ms); ani 14.10, 14.11, ani 14.12 nie dotykają `SingleInstance`. Kontrola scalenia 14.10 miała też jeden czerwony test bez zapisanej nazwy (drugi przebieg zielony).
Update 2026-12-02 (auto), Ticket lead 2.3 (epic-bramka-i-ci), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): zamknięte. Przyczyna ustalona: nazwa mutexu w teście już była unikalna (GUID); `Thread.Join()` wraca przed końcem wątku systemu, więc mutex jeszcze nie jest porzucony, gdy test woła `TryAcquire`. Poprawka (tylko test, `eb72758`): wątek porzucający otwiera własny uchwyt wątku systemu, a test czeka na niego do 10 s przed `TryAcquire`. Dowód: `SingleInstanceTests` zielone w 5 z 5 pełnych i 5 z 5 osobnych biegów; czerwone biegi 3 i 5 to inne testy (DW-395, DW-406).

### DW-349: `check-moonlight-host.ps1` i `check-moonlight-return.ps1` piszą `config\apps.json` i `settings.json` użytkownika.
origin: Dev 11.20 (plan, 2026-11-27 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/check-moonlight-host.ps1`, `tools/check-moonlight-return.ps1`
source_spec: epic-deploy-resilience, ticket 11.20 (plan, Never)
severity: low
reason: Ticket 11.20 przeniósł do izolowanego data roota tylko `check-native-tracer.ps1` (kopia aplikacji, `install.json`, `Write-CheckConfig`, AD-17). Obie kontrole Moonlighta nadal podmieniają `%LOCALAPPDATA%\MediaStation\config\apps.json` i `settings.json` użytkownika (kopia i przywrócenie w `finally`, `moonlightExe` wskazujący klienta albo stand-in), więc przerwany bieg zostawia `apps.json.restore-bak`, a ich E2E nie wolno uruchamiać na maszynie z danymi użytkownika bez uwagi. Dlatego E2E 11.20 nie uruchamia ich na żywo; kod `MoonlightHost` po przejściu na wspólną bazę (DW-319) pokrywają niezmienione testy Moonlighta i nowe testy wyścigu. Naprawa to ten sam wzór co w 11.5 i 11.20: kopia aplikacji, `install.json`, `Write-CheckConfig` z `moonlightExe` w `settings.json` danych kontroli, log pod katalogiem kontroli, asercje izolacji (hash `config\`, `Get-UserLogStartProblems`, brak procesów spod katalogu kontroli) jak w DW-322.
owner: initiative-headless-tests
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-deploy-resilience); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-350: `check-osk-netflix/foreground.ps1` (F1) zakłada, że tytuł okna Notatnika zawiera nazwę pliku kontroli.
origin: Dev 11.20 #2 (poprawka N2 w `check-native-tracer.ps1`, 2026-11-27 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/check-osk-netflix/foreground.ps1` (krok F1, `Wait-WindowTitle ... -Seconds 8`, potem `throw` gdy tytuł nie zawiera `$fgStem`; sprzątanie `:778` szuka Notatnika po tytule)
source_spec: epic-deploy-resilience, ticket 11.20 (E2E próba 1, porażka N2)
severity: low (nie dotknięte w 11.20; nie wiadomo, czy kontrola jest dziś zielona na tym Notatniku)
reason: Notatnik z Windows 11 na UM760 zwraca tytuł `Notatnik` bez nazwy pliku (zakładka niesie nazwę), więc to samo założenie, które w 11.20 zdjęto z N2 w `check-native-tracer.ps1`, rzuca w F1 tej kontroli i zostawia okno poza sprzątaniem po tytule. W F1 tytuł chroni przed wysłaniem klawiszy do cudzego okna Notatnika, więc nie wolno go po prostu zluzować: trzeba zastąpić dowodem tożsamości okna (pid właściciela okna z `appLaunch`/`rootPid`, klasa `Notepad`) jak w `Get-NotepadWindowProblems` z 11.20, a sprzątanie robić po pidzie właściciela okna. Przed zmianą sprawdzić, czy `check-osk-netflix` przechodzi dziś w kroku F1.
owner: initiative-headless-tests
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-deploy-resilience); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-351: `check-supervise.ps1` does not list the warn entry `updateCheckFailed`, so a GitHub 403 on the update check fails the verdict.
origin: Build 11.20 (E2E #2 and the Ticket lead's repeat, 2026-11-27 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/check-supervise.ps1` (the per-run warn list of step 11 and the run A warn count)
source_spec: epic-deploy-resilience, ticket 11.20 (E2E checks, attempt 2)
severity: low
reason: When the update check gets HTTP 403 from GitHub (rate limit), the app logs the warn entry `updateCheckFailed`. The warn list of every run does not allow it, so `check-supervise.ps1` ends `VERDICT FAIL` with 20 problems that all name this entry, and run A counts it as a second warn next to `appStateChanged`. Attempt 1 passed when the check was not rate limited. A fix is to isolate the update check in the check (no network) or to allow `updateCheckFailed` with `httpStatus` 403 on the list.
owner: epic-deploy-resilience
status: done
Update 2026-11-27 (auto), Dev 11.23 [ticket 11.23], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): done in commit e8fcc478abe8db657dd90254d2c91aeb8a9b0d70. `check-supervise.ps1` lets through `warn updateCheckFailed` with `reason: httpStatus` and `status` 403 or 429 in every run (also the run A window), counts the entries in step 11 and in a REMARK, and every other updateCheckFailed still fails the verdict.

### DW-352: Podział `check-moonlight-host.ps1` (1630 linii, 71 funkcji na bazie `1c3bfaa`, przed przeniesieniem sześciu funkcji) na pliki kroków jak `check-netflix-dpad/` jest odroczony (A4).
origin: Dev 11.21 (2026-11-27 (auto), plan decyzja 4), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/check-moonlight-host.ps1`
source_spec: epic-deploy-resilience, ticket 11.21 (plan, decyzja 4; retro epic-moonlight-native, A4, W2)
severity: low
reason: Wpis 11.21 przeniósł do modułu sześć wspólnych funkcji, ale nie dzieli kontroli na pliki kroków. Podział przenosi około 1000 linii kontroli, której nie wolno uruchomić na żywo przed DW-349 (pisze `config\` użytkownika). Dowodem byłby tylko `-SelfTest`, a diff przeniesienia i diff podziału w jednym przebiegu nie dają się sprawdzić osobno. Warunek: najpierw DW-349 (izolowany data root dla `check-moonlight-host.ps1`), potem podział z przebiegiem na żywo na stand-inie przed i po. Wpis 19 (Refactor sweep) obejmuje tylko kontrole tej epiki (reguła L2), więc podział ma własny wpis rejestru.
owner: initiative-headless-tests
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-deploy-resilience); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-353: `Get-FileState` (×2) i `Get-RunMark` w kontrolach Moonlighta zostają kopiami po 11.21.
origin: Dev 11.21 (przegląd, 2026-11-27 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/check-audio-tiles.ps1:139` (`Get-FileState`, komentarz „Copy of Get-FileState of tools/check-moonlight-return.ps1”) i `:800` (`Get-RunMark`), `tools/check-moonlight-return.ps1:292` (`Get-FileState`)
source_spec: epic-deploy-resilience, ticket 11.21 (review triage, Blind Hunter)
severity: low
reason: Wpis 11.21 przenosi sześć funkcji z listy wpisu. `Get-FileState` (skrót pliku albo `absent`) ma dwie kopie, a `Get-RunMark` w `check-audio-tiles.ps1` to `Get-Mark` pod inną nazwą, z `$app` ze zmiennej skryptu. Reguła jednej kopii ich nie widzi, bo nie ma ich w `$moved`, a wpis 19 (Refactor sweep) obejmuje tylko kontrole tej epiki, nie kontrole Moonlighta. Naprawa: `Get-FileState` do modułu z przypadkiem w `check-checks-module.ps1`, `Get-RunMark` zastąpione przez `Get-Mark -App $app`.
Update 2026-11-27 (auto), Dev 11.19 [ticket 11.19], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): `Get-FileState` (kopia z `check-moonlight-return.ps1`; kopia z `check-audio-tiles.ps1` nie miała wywołań i została usunięta) i `Get-LastRule` (2 kopie) przeniesione do `tools/MediaStation.Checks.psm1` z przypadkami `file-state` i `last-rule` w `check-checks-module.ps1`; `Get-RunMark` zastąpione przez `Get-Mark -App $app` (2 wywołania). Reguła `single-source` pilnuje teraz jednej kopii każdej z tych funkcji.
owner: epic-deploy-resilience
status: done 2026-11-27 (ticket 11.19)
resolution: przeniesienie bez zmiany zachowania; `-SelfTest` `check-audio-tiles.ps1` i `check-moonlight-return.ps1` daje te same wiersze `PASS` na bazie `f18daa6` i na HEAD, w 5.1 i w pwsh 7

### DW-354: Nawigacja głównej ramki w tym samym dokumencie (hash, historia) czyści stan `ready` w `ShellOutbox`, a nic nie wysyła `ready` drugi raz.
origin: Dev 11.19 (2026-11-27 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Shell/ShellBridge.cs` (`OnNavigationStarting`)
source_spec: epic-deploy-resilience, ticket 11.4 (plan, `deferred`)
severity: low (niesprawdzone; strona shella nie używa dziś nawigacji hash ani historii)
reason: Stary `Attach` oznaczał każde `NavigationStarting`, a most z 11.4 oznacza każdą przepuszczoną nawigację głównej ramki. Nawigacja w tym samym dokumencie nie ładuje strony od nowa, więc `connectBridge` nie wyśle `ready` ponownie, a `ShellOutbox` zostaje bez `ready` do restartu. To zmiana zachowania mostu (nowy warunek na argumentach `NavigationStarting`), nie sprzątanie. Do zrobienia: nie oznaczać nawigacji w tym samym dokumencie, z testem `ShellBridgeTests` na fake `IShellView`.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `backlog po MVP` (był: epic-deploy-resilience); zmiana zachowania produktu bez epiki w MVP; Program Lead przydziela ją inicjatywie albo wpisowi backlogu.

### DW-355: Krok 7 `check-hotfix-driver.ps1` zakłada, że skrypt inicjujący runtime działa na stronie błędu `chrome-error` niedostępnego stand-inu po Restart.
origin: Dev 11.19 (2026-11-27 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/check-hotfix-driver.ps1` (krok 7)
source_spec: epic-deploy-resilience, ticket 11.9 (plan, `deferred`, ryzyko 1)
severity: medium (niesprawdzone na żywo poza E2E 11.9)
reason: Po Restart przeglądarka nie jest przechwycona (AD-13, „Bez wyścigu”), więc jej nawigacja startowa kończy się błędem i runtime działa na dokumencie błędu. Nic poza znakowanym `pageHello` w logu nie dowodzi, że skrypt inicjujący tam działa. Dowód to bieg kroku 7 na żywo; zmiana kroku (np. stand-in dostępny po Restart) zmienia kontrolę, więc to nie sprzątanie.
owner: initiative-headless-tests
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-deploy-resilience); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-356: Nowy supervisor startowany przez `Process.Start` w handoffie nie robi breakaway z joba Task Scheduler, więc może zginąć razem z instancją zadania.
origin: Dev 11.19 (2026-11-27 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Supervise/SupervisorHandoffPlatform.cs` (`StartSupervisor`)
source_spec: epic-deploy-resilience, ticket 11.11 (plan, `deferred`)
severity: medium (niesprawdzone; bieg H `check-supervise.ps1` mierzy przeżycie próbkami do 30 s po końcu starego)
reason: Nic w kodzie nie ustawia `CREATE_BREAKAWAY_FROM_JOB`. Gdy bieg H pokaże śmierć nowego supervisora, poprawka to flaga albo start przez `Run` zadania. Obie zmieniają sposób startu procesu, więc to zmiana zachowania.
owner: epic-daily-use
status: done
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `backlog po MVP` (był: epic-deploy-resilience); zmiana zachowania produktu bez epiki w MVP; Program Lead przydziela ją inicjatywie albo wpisowi backlogu.
Update 2026-11-29 (auto), Sofia, cięcie epic-daily-use, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): właściciel `epic-daily-use` (był: backlog po MVP); decyzja w punkcie (1) wpisu 1 (Winston, AD-17), budowa we wpisie 2. Decyzja użytkownika z planu „co dalej” (2026-11-29).
Update 2026-11-29 (auto), Winston, wpis 14.1, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): decyzja (1) w AD-17 („Start i obserwacja nowego supervisora”): handoff i rollback startują nowego supervisora przez `CreateProcess` z `CREATE_BREAKAWAY_FROM_JOB`, więc koniec starego supervisora i instancji zadania go nie kończy; gdy job odmawia breakaway (`ERROR_ACCESS_DENIED`), jeden zwykły start z wpisem `superviseBreakawayRefused`, a stary supervisor czeka wtedy na koniec nowego, więc instancja zadania trwa, dopóki działa nowy; pole `breakaway` we wpisie `superviseHandoff` pokazuje drogę w odbiorze na UM760; buduje wpis 14.2.
Update 2026-11-29 (auto), Dev 14.2, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), commit a64a7a50: zrobione. Handoff i rollback startują nowego supervisora przez `CreateProcess` z `CREATE_BREAKAWAY_FROM_JOB` (`SupervisorStart`, `NewSupervisorProcess`); `ERROR_ACCESS_DENIED` daje jeden zwykły start, wpis `superviseBreakawayRefused` i czekanie starego na koniec nowego (`superviseHandoffWaiting`); pole `breakaway` jest w `superviseHandoff` i `superviseRolledBack`. Dowód: testy jednostkowe i z prawdziwym `CreateProcess` (cmd.exe). Drogę breakaway i odmowę w prawdziwym jobie zadania sprawdza dopiero odbiór epiki na UM760 (kontrole na żywo wyłączone).
Update 2026-11-30 (auto), Winston, retro epic-daily-use D1, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): wynik odbioru epic-daily-use, punkt Q2 (2026-11-30): job instancji zadania odmawia breakaway (`superviseBreakawayRefused {win32Error: 5}`), więc nowy supervisor zostaje w jobie, a stary czeka na jego koniec (`superviseHandoffWaiting`); po 5 min nowy supervisor żyje. Status `done` bez zmiany. Przesłanka tytułu (koniec instancji zadania kończy jej procesy) dalej niesprawdzona; pomiar w DW-401. Reguła: AD-17, punkt „Łańcuch czekających supervisorów”.

### DW-357: Gdy nowy supervisor wystartuje i od razu zginie, zadanie zostaje przepięte na nową wersję, a stary supervisor kończy się kodem 0 bez przywrócenia.
origin: Dev 11.19 (2026-11-27 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.Core/Supervise/SupervisorRun.cs` (`TryHandoff`)
source_spec: epic-deploy-resilience, ticket 11.11 (plan, `deferred`)
severity: medium (niesprawdzone; rollback po trzech nieudanych startach z 11.12 pokrywa część przypadków)
reason: Przywrócenie przepiętego zadania jest tylko przy wyjątku z `StartSupervisor`. Śmierć nowego supervisora zaraz po starcie zostawia zadanie na nowej wersji bez nadzorcy. Poprawka wymaga nowej reguły w `TryHandoff` (obserwacja nowego procesu), czyli zmiany zachowania.
owner: epic-daily-use
status: done
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `backlog po MVP` (był: epic-deploy-resilience); zmiana zachowania produktu bez epiki w MVP; Program Lead przydziela ją inicjatywie albo wpisowi backlogu.
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): dopisek z retro epiki (R2, P7; remediacja warunkowa RW1, objaw nie zgłoszony w zbiorczym odbiorze 2026-11-29): nowa wersja, która kończy się kodem 10 przed `RunAsync` (np. nieczytelny `install.json`), nie pisze logu; stary supervisor zwrócił już 0, zadanie wskazuje nową wersję, a okres próbny istnieje tylko w nowym procesie, więc nie ma rollbacku ani supervisora (`CompositionRoot.cs:93-99`, `SupervisorRun.cs:189-191`).
Update 2026-11-29 (auto), Sofia, cięcie epic-daily-use, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): właściciel `epic-daily-use` (był: backlog po MVP); decyzja w punkcie (2) wpisu 1 (Winston, AD-17), budowa we wpisie 2. Decyzja użytkownika z planu „co dalej” (2026-11-29).
Update 2026-11-29 (auto), Winston, wpis 14.1, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): decyzja (2) w AD-17 („Start i obserwacja nowego supervisora”): stary supervisor czeka do 30 s, aż istnieje named event `Local\MediaStation.Ready.<pid nowego>`; koniec nowego przed nim (`newSupervisorExited`, także kod 10 bez logu) albo brak eventu w 30 s (`newSupervisorTimeout`, zabicie procesu nowego) cofa zadanie na bieżącą wersję i restartuje bieżącą wersję zamiast kodu 0; przejściowy błąd rollbacku zostawia okres próbny; buduje wpis 14.2.
Update 2026-11-29 (auto), Dev 14.2, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), commit a64a7a50: zrobione. Po starcie stary supervisor czeka do 30 s na event `Local\MediaStation.Ready.<pid nowego>` (krok co 250 ms, najpierw event, potem koniec procesu). Koniec nowego przed eventem (`newSupervisorExited` z `exitCode`) albo brak eventu w 30 s (`newSupervisorTimeout`, `Kill` tylko procesu nowego) cofa zadanie na bieżącą wersję i restartuje ją po backoffie zamiast kodu 0. Przejściowy błąd rollbacku (`taskRepointFailed`, `startFailed`, `newSupervisorExited`, `newSupervisorTimeout`) zostawia okres próbny z licznikiem na limicie; odrzucony plan kończy go jak dotąd. Plik próby (14.3) i reguły kodów 3/6/0 (14.4) bez zmian.

### DW-358: `ScheduledTaskAction.Repoint` woła `RegisterTaskDefinition` z `TASK_LOGON_INTERACTIVE_TOKEN` i pustym użytkownikiem, a obiekty COM poza `service` nie są zwalniane.
origin: Dev 11.19 (2026-11-27 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Platform/System/ScheduledTaskAction.cs` (`Repoint`)
source_spec: epic-deploy-resilience, ticket 11.11 (plan, `deferred`)
severity: low (zadanie z `install.ps1` ma `Interactive` i `Limited`; `Get-TaskProblems` w biegu H sprawdza typ logowania, poziom, trigger i ustawienia po handoffie)
reason: Zadanie bez logowania interaktywnego mogłoby zmienić principal przy przepięciu. Zwolnienie obiektów COM (`Marshal.ReleaseComObject`) przy jednorazowym wywołaniu nie szkodzi. Obie zmiany dotykają zachowania przepięcia, więc nie są sprzątaniem.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `backlog po MVP` (był: epic-deploy-resilience); zmiana zachowania produktu bez epiki w MVP; Program Lead przydziela ją inicjatywie albo wpisowi backlogu.

### DW-359: Założenie, że `rcMonitor` drugiego monitora leży w tej samej przestrzeni co DIP okna WPF przy `SYSTEM_AWARE`, nie jest sprawdzone na drugim monitorze.
origin: Dev 11.19 (2026-11-27 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Platform/Window/Win32MonitorLookup.cs`
source_spec: epic-deploy-resilience, ticket 11.16 (plan, `deferred`)
severity: medium (niesprawdzone; test z prawdziwym Win32 ma jeden ekran)
reason: `Win32MonitorLookup` dzieli `rcMonitor` przez `GetDpiForWindow(shell) / 96`. Drugi monitor i mieszane DPI są tylko na fake'ach. Rozstrzygnie zbiorczy odbiór UM760 z telewizorem (panel na monitorze shella, położenie i region); ewentualna poprawka zmienia położenie okna OSK.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `backlog po MVP` (był: epic-deploy-resilience); zmiana zachowania produktu bez epiki w MVP; Program Lead przydziela ją inicjatywie albo wpisowi backlogu.

### DW-360: Próbkowanie punktu pod kursorem co 100 ms (`elementFromPoint` z wyłączonymi arkuszami) w kroku 7 `check-osk-netflix.ps1` mogłoby samo wywołać hover i dać fałszywą czerwień.
origin: Dev 11.19 (2026-11-27 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/check-osk-netflix.ps1` (`Measure-AfterCloseSamples`)
source_spec: epic-deploy-resilience, ticket 11.17 (plan, `deferred`)
severity: medium (niesprawdzone)
reason: Rozstrzygnie bieg kroku 7 bez próbkowania i z nim: hover w próbce po zamknięciu bez `cardHovered` w kontrolce pozytywnej wskazałby sondę. Zmiana sondy zmienia zachowanie kontroli i wymaga przebiegu na żywo.
owner: initiative-headless-tests
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-deploy-resilience); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-361: Kopie `Get-ShellHandle` (9), `Get-Foreground` (12) i `Get-FileDigest` (1) w kontrolach poza tą epiką zostają po 11.19.
origin: Dev 11.19 (2026-11-27 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/check-browserhost-action.ps1`, `check-browserhost-errors.ps1`, `check-browserhost-reload.ps1`, `check-browserhost-restart.ps1`, `check-moonlight-host.ps1`, `check-netflix-pause.ps1`, `check-netflix-playback.ps1`, `check-netflix-screens.ps1`, `check-netflix-dpad/helpers.ps1` (`Get-ShellHandle`); do nich także `check-browserhost-adopt.ps1`, `check-native-tracer.ps1`, `check-osk-netflix/foreground.ps1` i `probe-moonlight-quit.ps1` (`Get-Foreground`); `check-moonlight-host.ps1:912` (`Get-FileDigest`). `Get-Foreground` (12): `check-browserhost-action`, `-adopt`, `-reload`, `-restart`, `check-moonlight-host`, `check-native-tracer`, `check-netflix-dpad/helpers`, `check-netflix-pause`, `-playback`, `-screens`, `check-osk-netflix/foreground` i `probe-moonlight-quit`
source_spec: epic-deploy-resilience, ticket 11.19 (plan, Boundaries, Never)
severity: low
reason: `Get-ShellHandle` ma ten sam kod co `Get-ManagedShellHandle` w module (11.19 zastąpił nim kopię w `check-browserhost-adopt.ps1`), ale 9 pozostałych kopii leży w kontrolach, które wpis 19 pomija (kontrole poza zakresem epiki i niewymienione w opisie wpisu) i które nie wolno uruchamiać na żywo (`check-browserhost-*`, DW-322). `Get-Foreground` potrzebuje własnego typu `Add-Type` (strażnik `-as [type]`) i różni się między skryptami. `Get-FileDigest` ma jedną definicję. Do zrobienia: porównać kopie jedna po drugiej, przenieść identyczne do modułu z przypadkiem w `check-checks-module.ps1`, a bieg na żywo zrobić na stand-inie po DW-322 i DW-349. Liczby z `git grep` na HEAD ticketu 11.19; plan 11.19 podawał 8 i 9 z wcześniejszego przeglądu.
owner: initiative-headless-tests
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-deploy-resilience); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-362: `check-smoke.ps1 -Publish` i `check-browserhost-e2e.ps1 -Publish` wołają `dotnet publish` bez restore projektu testów.
origin: Dev 11.22 (2026-11-27 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/check-smoke.ps1:803` (`-Publish`), `tools/check-browserhost-e2e.ps1:637` (`-Publish`)
source_spec: epic-deploy-resilience, ticket 11.22 (plan, Boundaries, Never)
severity: low
reason: `dotnet publish src/MediaStation.App` przywraca tylko App i Core, a target `BuildWeb` buduje też `tests\MediaStation.Core.Tests`. 11.22 dodał restore tego projektu do `tools/package.ps1`, ale obie kontrole wołają `dotnet publish` same. W checkoucie bez świeżego restore testów `check-smoke.ps1` kończy się `could-not-run` (`Stop-CouldNotRun`, l. 804), a `check-browserhost-e2e.ps1` dopisuje błąd do preflightu (l. 638) i `Get-Verdict` daje `fail`, więc ta druga kontrola daje FAIL z powodu środowiska, nie błędu produktu. Do zrobienia: restore projektu testów przed publish w obu kontrolach albo wywołanie `package.ps1`; bieg na żywo `check-browserhost-*` dopiero po DW-322 (nie wolno ich uruchamiać na żywo).
owner: initiative-headless-tests
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-deploy-resilience); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-363: `check-supervise.ps1 -Netflix`, krok 14 (bieg H2): `warn pauseResolved {outcome: timeout}` przy adopcji przeglądarki Netflixa czerwieni werdykt.
origin: Dev 11.23 (P1, pierwszy bieg na żywo, 2026-11-27 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/check-supervise.ps1` (krok 14, lista `$allowedH`), produkt: `Orchestrator` (pauza aplikacji przy adopcji strony)
source_spec: epic-deploy-resilience, ticket 11.23 (plan, Implementation Notes, P1)
severity: low
reason: W pierwszym biegu `check-supervise.ps1 -Netflix` na kodzie 11.23 (`supervise-evidence-20261127172553`) kroki 4, 9, 11 i 16 przeszły, a krok 14 padł jednym problemem: nowy supervisor N miał `warn pauseResolved {appId: supervise-check-netflix, cmdId: 15, outcome: timeout}` (bez `reason`), 0,5 s po `appAdopted` i 22 ms po `pageSessionReady`; `pagePauseResult {paused: true}` przyszedł 10 ms później jako `staleAnswer`. Ten sam `warn` jest w kroku 12 (bez oceny listy). Powtórka (`supervise-evidence-20261127173103`) dała `VERDICT PASS` i 0 takich wpisów, więc to wyścig czasu adopcji strony i terminu pauzy, nie skutek zmiany 11.23 (dotyka tylko shella; strona Netflixa jej nie widzi). Wcześniejsze biegi H2 z 2026-11-26 przeszły. Naprawa to decyzja produktu (czy `timeout` pauzy przy adopcji jest `warn`, jak `adoptionPending` jest `info`) albo wpis na liście `$allowedH`; wymaga zmiany w kodzie poza zakresem 11.23.
owner: initiative-headless-tests
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epic-deploy-resilience, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-deploy-resilience); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.
### DW-364: Sondy Netflixa nie sprawdzają, czy gra to samo wideo, którego zakładkę przeczytały przed nawigacją; jedyną kontrolą jest pozycja (±15 s).
origin: Review 13.1 (przegląd niezależny, 2026-11-28 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/netflix-probe-common.mjs` (`resumeFromModel`, `resumeRule`, `seekBackAndVerify`), `tools/netflix-watch-bar-probe.mjs`, `tools/netflix-watch-panel-probe.mjs` (`measure`)
source_spec: epic-netflix-player, ticket 13.1 (plan, `## Independent review`, adversarial 2, edge-case 1)
severity: medium (niesprawdzone; w 14 przebiegach pozycja zgadzała się z zakładką)
reason: `/watch/<id serialu>` może uruchomić inny odcinek niż `currentEpisode` z modelu, a dwa odcinki z zakładkami bliżej niż 15 s przejdą regułę. Wtedy seek na końcu przesuwa zakładkę innego odcinka na koncie. Do zrobienia: odczytać id grającego wideo (pole API odtwarzacza albo adres po przekierowaniu, do znalezienia na żywo) i porównać z wpisem `Episode:{"videoId":…}`; inny id = rozjazd i tylko pauza. Wymaga przebiegu na żywo, więc poza przeglądem.
owner: initiative-headless-tests
status: open
Update 2026-11-29 (auto), Dev 13.12 [ticket 13.12], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): kod gotowy offline. `playingVideoId` (reguła `$TitleIdExpression` z kontroli pauzy, sprawdzona na żywo od 12.4) czyta id sesji `watch`; `resumeFromModel` zwraca id wpisu z zakładką, `resumeRule(before, atLoadS, playingId)` daje `videoId {expected, playing, check: same|other|unknown}`, a `other` to rozjazd i `otherVideo`; `seekBackAndVerify` przy `otherVideo` tylko pauzuje. Id nieznane zostawia regułę ±15 s. Wynik JSON sond nie ma wartości id (`redactVideoId`, tylko `check`). Przypadki w `tools/netflix-probe-common.test.mjs`. Wpis zostaje otwarty: pierwszy żywy przebieg: nie dotyczy, live checks off by user decision 2026-11-29; nowy właściciel: zbiorczy odbiór na UM760 (czy `getMovieId` zgadza się z id wpisu `Episode:{...}` dla serialu z `progress-card`).
Update 2026-11-29 (auto), Dev 13.15 [ticket 13.15], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): kod 13.12 jest gotowy offline. Pierwszy żywy przebieg sondy z kontrolą id wideo zostaje: live checks off by user decision 2026-11-29. Nowy właściciel: zbiorczy odbiór na UM760 (zmieni go zamknięcie epiki przez Sofię).
Update 2026-11-29 (auto), Sofia, zamknięcie epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-netflix-player); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-365: Każdy przebieg sondy Netflixa cofa zakładkę tytułu na koncie o 2–6 s, bez limitu sumy.
origin: Review 13.1 (przegląd niezależny, 2026-11-28 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/netflix-probe-common.mjs` (`seekBackAndVerify`, cel `targetS`)
source_spec: epic-netflix-player, ticket 13.1 (plan, Implementation Notes 3–4, `## Independent review`, adversarial 4)
severity: low (znane; od 294 s do 257 s po 14 przebiegach)
reason: Odtwarzacz startuje i ląduje po `seek(targetS)` kilka sekund przed zakładką, a Netflix zapisuje punkt, w którym tytuł stanął. Kontrola końca liczy od `atLoadS`, więc dryf zawsze przechodzi. Do sprawdzenia na żywo: seek na `targetS + (targetS − atLoadS)`, żeby lądowanie trafiło w dawną zakładkę, albo zapis pierwszej zakładki poza repo i odmowa po N s dryfu. Zmiana celu seeku wymaga przebiegu na żywo.
owner: initiative-headless-tests
status: open
Update 2026-11-29 (auto), Dev 13.12 [ticket 13.12], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): bez kodu w 13.12. Zmiana celu seeku wymaga pomiaru na żywo (seek na `targetS + (targetS - atLoadS)` i odczyt zakładki), a live checks off by user decision 2026-11-29 go nie dopuszcza; nowy właściciel: zbiorczy odbiór na UM760.
Update 2026-11-29 (auto), Dev 13.15 [ticket 13.15], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): kod 13.12 jest gotowy offline. Pierwszy żywy przebieg sondy z limitem sumy cofnięcia zakładki zostaje: live checks off by user decision 2026-11-29. Nowy właściciel: zbiorczy odbiór na UM760 (zmieni go zamknięcie epiki przez Sofię).
Update 2026-11-29 (auto), Sofia, zamknięcie epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-netflix-player); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-366: Test suwaków w sondzie paska nie przeciąga: `down`, ruch z przytrzymanym przyciskiem i `up` idą w tym samym punkcie.
origin: Review 13.1 (przegląd niezależny, 2026-11-28 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/netflix-watch-bar-probe.mjs` (`sliderTest`)
source_spec: epic-netflix-player, ticket 13.1 (plan, `## Wynik pomiaru`, „Suwaki”, „Nie zmierzone” 9)
severity: low (wynik spike'a opisuje teraz dokładnie, co zmierzono)
reason: Wartość suwaka głośności i osi czasu ustawia naciśnięcie w punkcie; wariant „ruch i `up` na `body`” nie przesuwa wskaźnika. Jeśli wpisy 6–8 będą przeciągać (a nie klikać w punkt), sonda musi wysłać `down` w punkcie startu, kilka ruchów z `held` w stronę celu i `up` w celu. Wymaga przebiegu na żywo.
owner: epic-netflix-player
Update 2026-11-28 (auto), Dev 13.8 [ticket 13.8], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): AD-6 nie przeciąga. Krok suwaka głośności to jedno naciśnięcie w punkcie (najechanie, `down` z `buttons: 1`, `up`, `click`, bez ruchu między `down` a `up`), a oś czasu nie dostaje żadnego zdarzenia wskaźnika (zaufane `ArrowLeft` i `ArrowRight`). Driver nie potrzebuje przeciągania, więc test przeciągania w sondzie nie ma konsumenta; wpis zamknięty.
status: done 2026-11-28

### DW-367: Fixture `watch-episodes.html` zachowuje liczbę sezonów (11), liczbę odcinków i numer grającego odcinka, czyli ślad oglądanego serialu.
origin: Review 13.1 (przegląd niezależny, 2026-11-28 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `web/scripts/sanitize-fixture.mjs` (`MAX_PANEL_ITEMS`, numeracja pozycji), `web/page/drivers/netflix/fixtures/watch-episodes.html`, `web/page/drivers/netflix/watch-bar-fixtures.test.ts`
source_spec: epic-netflix-player, ticket 13.1 (plan, Boundaries, fixture'y; `## Independent review`, adversarial 15)
severity: low (fixture przechodzi `findForbidden`; brak tytułów, id, nazw)
reason: Reguła fixture'ów zakazuje tytułów, id, nazwy profilu i adresu, a nie struktury. Liczby sezonów i odcinków z pozycją grającego odcinka mogą wskazać serial i miejsce w historii. Do decyzji (nowa reguła sanitizera): stała liczba sezonów i odcinków w fixture'ach oraz grający odcinek na stałej pozycji; potem regeneracja fixture'a i dokładnych liczb w teście.
owner: epic-netflix-player
Update 2026-11-29 (auto), Dev 13.15 [ticket 13.15], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): reguła sanitizera (D1): lista sezonów i lista odcinków mają 5 pozycji (`PANEL_LIST_ITEMS`), bieżąca (wybrany sezon, grający odcinek) na pozycji 3 (`PANEL_LIST_CURRENT`); numery `season-pane-item-N` i `Przycisk N` bez luk. Fixture `watch-episodes.html` zregenerowany z obecnego pliku (`--screen watch --date 2026-11-27`): ma 5 sezonów, 5 odcinków i 11 pozycji `role="option"`.
status: done 2026-11-29 (ticket 13.15)
resolution: commity e03526045e6c33c94ad27e7d6048ea2dd854609c i 17892c3af279e3f5dc6f341728783d603d8830f3 (poprawki z przeglądu): `sanitizeFixture` z regułą list, przypadki macierzy w `sanitize-fixture.test.ts`, liczby i pozycje w `watch-bar-fixtures.test.ts` i `watch-panels.test.ts`; `npm run contracts`, `npm run typecheck` i `npm test` w `web/` dały kod 0 (2400 testów).

### DW-368: Testy `tools/*.test.mjs` (`node --test`) nie są w żadnej bramce scalania ani w CI.
origin: Review 13.1 (przegląd niezależny, 2026-11-28 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/netflix-probe-common.test.mjs`, `_bmad/custom/fp-orchestrator.toml` (`workflow.merge_checks`), `.github/workflows/release.yml`
source_spec: epic-netflix-player, ticket 13.1 (plan, Verification; `## Independent review`, verification-gap 6)
severity: low
reason: 13.1 dodał pierwszy plik `tools/*.test.mjs` (16 przypadków reguły DW-180, `dispatch` i `openBrowse`). Biegnie tylko ręcznie z `verify` ticketu, więc późniejsza zmiana modułu sond może go zepsuć bez czerwonej bramki. Do zrobienia: `node --test tools/` w `merge_checks` dla zmian w `tools/` (decyzja orkiestracji) albo w `run-all-check-selftests.ps1`.
owner: epic-netflix-player
Update 2026-11-29 (auto), Dev 13.12 [ticket 13.12], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): `tools/run-all-check-selftests.ps1` (merge check dla zmian w `tools/`) uruchamia teraz jeden przebieg `node --test` na plikach `tools/*.test.mjs` (bez podfolderów), z limitem czasu i wierszem `PASS|FAIL node --test <s> s`; czerwony test daje kod 1, brak `node.exe` to FAIL z powodem; linia `SELFTESTS` ma `+ node --test (<n> files)`. Przypadki `selftest-runner-node-test-pass|fail|list` w `tools/check-checks-module.ps1`. Dowód offline wystarcza, bez żywego przebiegu.
status: done 2026-11-29

### DW-369: `tools/check-netflix-dpad.ps1` krok 16 bywa czerwony przez `warn inputHookReregistered` (`silentHold`), choć gałąź nie zmienia `src/`.
origin: Build lead epic-netflix-player, budowa 13.7 i 13.8, 2026-11-28 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App` (`HookWatchdog`, `InputPolicy.ResetHookState`, DW z 11.15), `tools/check-netflix-dpad.ps1` (krok 16, ostrzeżenia z logu)
source_spec: epic-deploy-resilience, ticket 11.15 (watchdog hooka na wątku Input)
severity: low (dev 13.7: przebieg 3 z 4 z tym ostrzeżeniem, takie samo ostrzeżenie o 08:20 przed zmianami 13.7; dev 13.8: przebiegi 1 i 2 z 3 czerwone tylko przez nie; weryfikacje 13.7 i 13.8 #2 bez niego; krok 14c zawsze zielony)
reason: Watchdog widzi wpis klawiatury bez zdarzenia hooka dłużej niż 3000 ms i rejestruje hooki ponownie z jednym `warn`. Kontrola D-pada liczy każde `warn` z logu jako problem kroku 16. Przyczyny nie ustalono: możliwe, że długie przytrzymanie klawisza w kontroli albo obciążenie maszyny przez równoległe sesje (dotnet test, przeglądarka) opóźnia hook. Do rozstrzygnięcia: czy to fałszywy alarm watchdoga przy celowym przytrzymaniu w kontroli, czy prawdziwa utrata hooka; potem albo próg/wyjątek w watchdogu, albo znany czerwony krok w kontroli.
owner: initiative-headless-tests
status: open
Update 2026-11-29 (auto), Dev 13.15 [ticket 13.15], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): To obserwacja `tools/check-netflix-dpad.ps1`. Sweep 13.15 tego nie sprawdza: live checks off by user decision 2026-11-29. Wpis nie ma kodu do zmiany. Nowy właściciel: zbiorczy odbiór na UM760 (zmieni go zamknięcie epiki przez Sofię). Zamyka wpis: krok 16 bez `inputHookReregistered`.
Update 2026-11-29 (auto), Sofia, zamknięcie epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-netflix-player); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-370: Krok 14 `tools/check-netflix-dpad.ps1`: części a i b, oczekiwania paneli i dwa rzadkie przypadki strażnika nie kończą się przy przycisku następnego odcinka.
origin: Review 13.10 (przegląd niezależny, 2026-11-28 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: tools/check-netflix-dpad/steps-14-watch-keys.ps1 (części a, b, f; `Restore-WatchPosition`), steps-14-watch-panel.ps1 i steps-14-watch-levels.ps1 (oczekiwania do 5 s)
source_spec: epic-netflix-player, ticket 13.10 (plan, `## Independent review`: adversarial 5, 6, 8, 13; edge-case 3)
severity: low
reason: (1) Oczekiwania części a (do 30 s na odtwarzanie, potem do 10 s wzrostu `t`) i b (2 s pauzy) nie czytają `promptSeen`: przycisk następnego odcinka na starcie widzi dopiero pierwsza asercja, więc `leftAfterMs` może przekroczyć 5000 ms. `progress-card` we wszystkich przebiegach był na początku lub w środku odcinka, więc tego nie widziano. (2) Oczekiwania paneli i osi czasu (do 5 s) czytają strażnika między naciśnięciami. (3) Gdy pętla f albo oczekiwanie e skończy się przy `promptSeen`, a `Assert-NoWatchPrompt` nie odczyta strażnika (wyjątek CDP albo nowy dokument), krok ocenia uciętą serię: fałszywa czerwień, bez szkody dla konta. (4) `Stop-OnNextEpisode` w drodze powrotnej osi czasu rzuca znacznik przed rekordem `watch-keys-timeline-seek`, więc ten przebieg nie ma rekordu klawiszy osi czasu. (5) Po `stoppedBy` `Restore-WatchPosition` wykonuje jeszcze `Save-WatchDom` i czeka na `trustedKeyDispatched` przed wyjściem; `leftAfterMs` mierzy ten czas, a krótsza droga wyjścia to zmiana kolejności kroku. (6) Gałąź drogi powrotnej po zatrzymaniu przy panelu (`watch-keys-stopped`, `Test-NextLeft`) nie ma przypadku symulatora (deferred planu 13.10). Do zrobienia przy następnej zmianie kroku 14: `promptSeen` w warunkach a, b i paneli, znacznik wprost przy `promptSeen` bez odczytu strażnika, rekord osi czasu przed znacznikiem.
owner: initiative-headless-tests
status: open
Update 2026-11-29 (auto), Dev 13.15 [ticket 13.15], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): bez kodu w 13.15. Zmiana kroku 14 zmienia reguły żywej kontroli, a live checks off by user decision 2026-11-29; nie da się jej sprawdzić na żywo. Nowy właściciel: backlog, następna zmiana kroku 14 (zmieni go zamknięcie epiki przez Sofię).
Update 2026-11-29 (auto), Sofia, zamknięcie epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-netflix-player); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-371: R5 kroku 14 (DW-147) nie biegło na żywo, więc nie wiadomo, czy produkt stawia ring na przycisku pominięcia pokazanym przed pierwszym klawiszem.
origin: Review 13.10 (przegląd niezależny, 2026-11-28 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series); deferred planu 13.10 (medium, niezweryfikowane)
location: tools/check-netflix-dpad/steps-14-watch-levels.ps1 (`Test-WatchR5`), web/page/drivers/netflix/driver.ts (ring na przycisku)
source_spec: epic-netflix-player, ticket 13.10 (plan, `deferred`; `## Independent review`: verification-gap 6, adversarial 14)
severity: medium (unverified)
reason: Symulator i Vitest stawiają ring ręcznie (`promptRinged`, `api.focus.set`). Jeśli produkt nie stawia ringu na przycisku pokazanym przed pierwszym klawiszem, R5 na żywo zawsze kończy się `skipped: no ring on the button within 2 s` i nie sprawdza nic. W 7 żywych przebiegach 13.10 (dev `20261128-204650`, `-211838`, `-212550`; weryfikacja `-214724`, `-215424`, `-220116`, `-220816`) krok 14 nie zobaczył przycisku, więc `summary.watchKeysR5` był null. Rozstrzyga pierwszy przebieg z rekordem `watch-keys-r5`: `checked: true` zamyka wpis; `skipped` z powodem ringu to zadanie dla drivera albo zmiana warunku R5.
owner: initiative-headless-tests
status: open
Update 2026-11-29 (auto), Dev 13.15 [ticket 13.15], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): To obserwacja `tools/check-netflix-dpad.ps1`. Sweep 13.15 tego nie sprawdza: live checks off by user decision 2026-11-29. Wpis nie ma kodu do zmiany. Nowy właściciel: zbiorczy odbiór na UM760 (zmieni go zamknięcie epiki przez Sofię). Zamyka wpis: rekord `watch-keys-r5` z `checked: true`.
Update 2026-11-29 (auto), Sofia, zamknięcie epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-netflix-player); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-372: Ścieżka tytułów `msWalkStep` (DW-152): trzy przypadki brzegowe reguły po elementach.
origin: Review 13.10 (przegląd niezależny, 2026-11-28 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: tools/check-netflix-dpad/page-expressions.ps1 (`$MarkTemplate`, `msWalkStep`)
source_spec: epic-netflix-player, ticket 13.10 (plan, D3; `## Independent review`: adversarial 9, 10; edge-case 9, 10)
severity: low
reason: (1) Ten sam element z nowym `href` (slider, który zachowuje węzły i zmienia ich treść) daje 0 kroków; stara reguła porównywała `href`. (2) Krótki rząd z jednym powtórzeniem na końcu (`[1,2,3,1]`) ma okres 3 równy liczbie tytułów, więc reguła bierze go za rząd kołowy; skok o więcej niż pół okresu liczy się wtedy modulo 3. (3) Karta bez `href` liczy się w `new Set(hrefs)` jako tytuł, więc rząd kołowy z taką kartą nie jest kołowy. Kroki o jeden element są poprawne we wszystkich trzech przypadkach, a kroki 5 i 6 przeszły w 7 żywych przebiegach 13.10. Do zrobienia: przypadki Vitest w `check-title-walk.test.ts` i warunek pełnego cyklu (co najmniej `2p - 1` kart, bez `null`).
owner: initiative-headless-tests
status: open
Update 2026-11-29 (auto), Dev 13.15 [ticket 13.15], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): bez kodu w 13.15. Zmiana kroków 5-6 zmienia reguły żywej kontroli, a live checks off by user decision 2026-11-29; kroki o jeden element są poprawne. Nowy właściciel: backlog, następna zmiana kroków 5-6 (zmieni go zamknięcie epiki przez Sofię).
Update 2026-11-29 (auto), Sofia, zamknięcie epic-netflix-player, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: epic-netflix-player); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29.

### DW-373: Wykluczenie znanego czerwonego kroku kontroli D-pada działa po numerze kroku, więc wykluczony krok 14 (DW-156) ukryłby też nowe problemy `watch-keys-r5` i `watch-keys-next-late`.
origin: Review 13.10 (przegląd niezależny, 2026-11-28 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: tools/check-netflix-dpad.ps1 (`$ExcludedSteps`, `Find-StepExclusion`), tools/check-dpad-verdict.ps1
source_spec: epic-netflix-player, ticket 13.10 (plan, D6; `## Independent review`: adversarial 15)
severity: medium
reason: D6 planu 13.10 mówi, że `watch-keys-r5` i `watch-keys-next-late` to zawsze `fail`. Plany wykluczają dziś znany czerwony krok 14 opisem (krok i wpis DW), a `$ExcludedSteps` jest puste, więc kod wyjścia dalej je łapie. Wpis kroku 14 w `$ExcludedSteps` dla DW-156 ukryłby jednak wszystkie problemy kroku 14, także te dwa, które chronią konto. Do zrobienia: wykluczenie po prefiksie problemu (`watch-keys-paused-left:`) albo problemy `watch-keys-r5:` i `watch-keys-next-late:` zawsze w werdykcie, z przypadkiem w `check-dpad-verdict.ps1`.
owner: epic-netflix-player
Update 2026-11-29 (auto), Dev 13.15 [ticket 13.15], ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): wpis `$ExcludedSteps` ma opcjonalne pole `problem` (prefiks wiadomości, porównanie `Ordinal`, kształt `^[a-z0-9-]+:$`), a `watch-keys-r5:` i `watch-keys-next-late:` nigdy nie są wykluczone (D2). Wpis bez `problem` wyklucza cały krok jak dotąd. Żywa kontrola tego nie sprawdzała: live checks off by user decision 2026-11-29.
status: done 2026-11-29 (ticket 13.15)
resolution: commity e03526045e6c33c94ad27e7d6048ea2dd854609c i 17892c3af279e3f5dc6f341728783d603d8830f3 (poprawki z przeglądu): `Find-StepExclusion -Message` w `tools/check-netflix-dpad.ps1` i nowe przypadki w `tools/check-dpad-verdict.ps1` (prefiks pasuje, inny problem kroku liczony, r5 i next-late liczone, kształt listy, prefiksy ochrony konta nadal zgłaszane przez pliki kroków); `check-dpad-verdict.ps1`, `check-checks-module.ps1`, `check-run-entries.ps1` i `run-all-check-selftests.ps1` w 5.1 i pwsh 7 dały kod 0.

### DW-374: Sposób ukrycia listy sezonów albo odcinków przez Netflixa po OK na `episode-pane-back` i na sezonie nie jest zmierzony; `paneShown` zna tylko `visibility: hidden` i miejsce poza korzeniem.
origin: Review 13.7 (przegląd, 2026-11-29 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series); deferred planu 13.7 (medium, niezweryfikowane); wpis z Dev 13.15 [ticket 13.15]
location: web/page/drivers/netflix/watch-panel-kinds.ts (`visibleEpisodeList`)
source_spec: epic-netflix-player, ticket 13.7 (`tickets/epic-netflix-player/tickets/story-panele-kontrolek-z-paska-ok-otwiera-panel-odcinkow-predkosci-plan.md`, `deferred`)
severity: medium (unverified)
reason: Żywy krok 14c zmierzył tylko stan po otwarciu (`episodeShown` true, `seasonShown` false). Wybór pozycji na koncie jest zakazany (Notes epiki 2026-11-27), więc ukrycie po `episode-pane-back` zna tylko makieta Vitest. Gdyby Netflix chował listę przez `display: none`, obie listy przeszłyby test i wygrałyby odcinki (D4), a ring po przejściu do sezonów zostałby na ukrytej pozycji. Rozstrzyga zbiorczy odbiór: OK na `episode-pane-back` na koncie i odczyt, którą listę widzi test.
owner: initiative-headless-tests
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epik 10, 11 i 13 po zbiorczym odbiorze, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: zbiorczy odbiór na UM760); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29; zbiorczy odbiór 2026-11-29 zakończył się „accepted” bez osobnego raportu tego punktu, więc obserwacja zostaje otwarta.

### DW-375: Po `onOskOpened` w oknie bez aktywacji Chromium może nie dać `focusin`, więc pole nie dostanie `input-active` ani faktu `textFocus{true}`.
origin: Review 13.13 (przegląd, 2026-11-29 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series); deferred planu 13.13 (medium, niezweryfikowane); wpis z Dev 13.15 [ticket 13.15]
location: web/page/runtime/runtime.ts (obsługa OSK), web/page/runtime/text-focus.ts
source_spec: epic-netflix-player, ticket 13.13 (`tickets/epic-netflix-player/tickets/story-pageruntime-poza-odtwarzaczem-klawiatura-bez-pola-na-search-plan.md`, `deferred`)
severity: medium (unverified)
reason: Okno klawiatury nie bierze aktywacji (M2). Wcześniejszy krok 5b kontroli OSK ustawił fokus pola tak samo i dostał `oskFieldGained`, ale tylko przebieg w prawdziwym oknie Edge rozstrzyga, czy `focusin` przychodzi. Live checks off by user decision 2026-11-29, więc pozycja zostaje niezweryfikowana. Rozstrzyga zbiorczy odbiór: `tools/check-osk-netflix.ps1` kroki 1b i 5b oraz log z `input-active` na polu wyszukiwania po otwarciu klawiatury.
owner: initiative-headless-tests
status: open
Update 2026-11-29 (auto), Sofia, zamknięcie epik 10, 11 i 13 po zbiorczym odbiorze, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `initiative-headless-tests` (był: zbiorczy odbiór na UM760); kontrola, sonda albo test (`tools/check-*`, `tools/*.mjs`, `dotnet test`): przegląd i pierwszy żywy przebieg w inicjatywie testów bez pulpitu i nocnych smoke testów; live checks off by user decision 2026-11-29; zbiorczy odbiór 2026-11-29 zakończył się „accepted” bez osobnego raportu tego punktu, więc obserwacja zostaje otwarta.

### DW-376: W okresie próbnym błąd configu blokuje gotowość, więc ręczne N+1 przy złym configu daje rollback i trwały wpis w `rejected-versions.json`; Updater już nigdy nie zaoferuje N+1.
origin: retro epic-deploy-resilience (R1, P7), 2026-11-27; wpis z zamknięcia epiki, Sofia, 2026-11-29 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.Core/Supervise/SupervisorRun.cs:194-200`, `:493` (jedyny zapis listy); `src/MediaStation.App/Shell/ShellBridge.cs:194`
source_spec: epic-deploy-resilience, tickets 11.11, 11.12, 11.13 (`tickets/epic-deploy-resilience/epic-deploy-resilience-retrospective.md`, R1)
severity: medium
reason: W okresie próbnym każdy koniec bez gotowości to nieudany start, także kod 0, 3 i 6. Błąd configu (np. zły `update.repo`) blokuje gotowość. Nic nie usuwa wpisu z listy odrzuconych. Decyzja, czy błąd configu ma liczyć się jako nieudany start, należy do AD-17.
owner: epic-daily-use
status: done
Update 2026-11-29 (auto), Sofia, cięcie epic-daily-use, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): właściciel `epic-daily-use` (był: architecture (Winston, AD-17)); decyzja w punkcie (4) wpisu 1 (Winston, AD-17), budowa we wpisie 4. Decyzja użytkownika z planu „co dalej” (2026-11-29).
Update 2026-11-29 (auto), Winston, wpis 14.1, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): decyzja (4) w AD-17 („Kody wyjścia i błąd configu w okresie próbnym”): kod 3 to celowy koniec (plik próby zostaje), kod 0 zostaje nieudanym startem; błąd configu zgłasza dziecko named eventem `Local\MediaStation.ConfigBlocked.<pid supervisora>` (albo kod 6), a w okresie próbnym to od razu nieudany start z `reason: "configErrors"` na liście; wpis `configErrors` usuwa gotowość dziecka po zmianie configu, a wpis wersji jej pierwsza gotowość, więc Updater znów ją oferuje; buduje wpis 14.4.
Update 2026-11-29 (auto), Dev 14.4, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), commit fd6ca65e: zbudowane wg AD-17 (4): kod 3 w okresie próbnym to celowy koniec; błąd configu (kod 6 albo event `ConfigBlocked`) daje od razu nieudany start z `reason: "configErrors"`; każda gotowość usuwa wpis własnej wersji i wpisy `configErrors` starsze niż najnowszy zapis w `config\`; ponowne odrzucenie zastępuje wpis. Testy .NET (bez Desktop) zielone; żywy przebieg `not-applicable` (live checks off), idzie do odbioru epiki na UM760.

### DW-377: Nieudany rollback (`noExe`, `taskRepointFailed`, `startFailed`) zostawia bieżącą wersję na liście odrzuconych.
origin: retro epic-deploy-resilience (R3, P7), 2026-11-27; wpis z zamknięcia epiki, Sofia, 2026-11-29 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.Core/Supervise/SupervisorRun.cs:454`, `:467`, `:473`; luka testu `SupervisorRunProbationTests.cs:329-352`
source_spec: epic-deploy-resilience, ticket 11.12 (retro, R3)
severity: low
reason: Po nieudanym rollbacku wersja, która właśnie biegnie, jest na liście odrzuconych. Test tej ścieżki nie istnieje.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open

### DW-378: Jeden zły wpis listy odrzuconych wyłącza oferty Updatera (`rejectedUnreadable`), a następny rollback nadpisuje listę jednym wpisem i gubi wcześniejsze.
origin: retro epic-deploy-resilience (R4, P7), 2026-11-27; wpis z zamknięcia epiki, Sofia, 2026-11-29 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.Core/Supervise/SupervisorRun.cs:401-427`; `src/MediaStation.App/Update/Updater.cs:256-282`; `src/MediaStation.Core/Update/UpdateOffer.cs:54-57`
source_spec: epic-deploy-resilience, tickets 11.12, 11.13 (retro, R4)
severity: low
reason: Odczyt listy nie pomija złego wpisu. Zapis po rollbacku nie łączy nowego wpisu z poprzednimi.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open

### DW-379: Katalog wersji rozpakowany przez Updater po odrzuconym `ApplyUpdate` zostaje, więc sprzątanie po następnej aktualizacji może usunąć sprawdzoną wersję, a zostawić tę, która nigdy nie biegła.
origin: retro epic-deploy-resilience (R5, P7), 2026-11-27; wpis z zamknięcia epiki, Sofia, 2026-11-29 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.Core/Supervise/VersionCleanup.cs:43-55`; `SupervisorRun.cs:364`
source_spec: epic-deploy-resilience, tickets 11.12, 11.13, 11.14 (retro, R5); powiązane DW-332 (R9)
severity: low
reason: Sprzątanie liczy katalogi wersji, nie wersje, które biegły. Katalog z odrzuconego albo ręcznego pobrania (DW-332) wchodzi do liczby.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open

### DW-380: OK na przycisku aktualizacji w trakcie dobowego sprawdzenia (do 30 s) daje `CommandFailed busy` i stan „Nie udało się pobrać…”.
origin: retro epic-deploy-resilience (R6, P7), 2026-11-27; wpis z zamknięcia epiki, Sofia, 2026-11-29 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Update/Updater.cs:112-115` (`TryBegin` wspólne dla sprawdzenia i pobrania); `Orchestrator.Update.cs:60-63`
source_spec: epic-deploy-resilience, tickets 11.13, 11.14 (retro, R6); Done when 7 epiki („jedno OK”)
severity: low
reason: Sprawdzenie i pobranie mają jedną bramkę. W tym oknie jedno OK nie kończy się nową wersją. Test nie istnieje. Zbiorczy odbiór 2026-11-29 przyjął epikę bez osobnego raportu tego punktu (Q22).
owner: epic-daily-use
status: done 2026-11-29 (ticket 14.5)
Update 2026-11-29 (auto), Sofia, cięcie epic-daily-use, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): właściciel `epic-daily-use` (był: backlog po MVP); wpis 5. Decyzja użytkownika z planu „co dalej” (2026-11-29).
Update 2026-11-29 (auto), Dev 14.5, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): naprawione w `Updater.cs`. Pobranie ma własną bramkę i przerywa trwające sprawdzenie (token anulowania sprawdzenia, powiązany z `_disposed`); przerwane sprawdzenie nie wysyła `UpdateAvailable` (log `updateCheckCancelled`, a przy późnej odpowiedzi `updateCheckDropped`). Sprawdzenie w trakcie pobrania i drugie pobranie dalej dają `busy`. Testy: `A_download_during_a_check_cancels_the_check_and_is_staged`, `A_check_answer_after_a_download_started_posts_no_offer` (`UpdaterTests`), `An_install_during_the_daily_check_downloads_and_a_late_check_answer_does_not_change_the_offer` (`OrchestratorUpdateTests`). Żywy punkt (OK na UM760 z prawdziwym kanałem wydań): `not-applicable`, `live checks off`; idzie do odbioru epiki.

### DW-381: Workflow wydania nie uruchamia testów Updatera i handoffu z `MediaStation.App.Tests`, choć używają tylko plików tymczasowych i fake'ów.
origin: retro epic-deploy-resilience (R8, P7), 2026-11-27; wpis z zamknięcia epiki, Sofia, 2026-11-29 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `.github/workflows/release.yml:48-50`; `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs:114`
source_spec: epic-deploy-resilience, tickets 11.10, 11.13 (retro, R8)
severity: low
reason: Powód „App tests need a desktop” pochodzi sprzed tego kodu. Filtr testów App bez pulpitu (trait `Desktop`, DW-344) pozwoli uruchomić je w workflow.
owner: initiative-headless-tests
status: done
Update 2026-12-03 (auto), Epic Lead (epic-bramka-i-ci), ran on ALDER: zamknięte w tickecie 2.9, release.yml woła tools/run-gates.ps1 (bramka biegnie też testy App bez cechy Desktop).

### DW-382: `Kill()`, który rzuca dla żywego dziecka, zostawia `await exitTask` bez limitu, więc supervisor wisi bez restartu i bez rollbacku.
origin: retro epic-deploy-resilience (R10, P7), 2026-11-27; wpis z zamknięcia epiki, Sofia, 2026-11-29 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.Core/Supervise/SupervisorRun.cs:287-298`
source_spec: epic-deploy-resilience, ticket 11.12 (retro, R10)
severity: low
reason: Czekanie na koniec dziecka po `Kill()` nie ma terminu. Wyjątek z `Kill()` nie zmienia tej ścieżki.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open

### DW-383: `UpdateStaged` od razu wysyła `ApplyUpdate`, więc gdy użytkownik w trakcie pobrania (do 15 min) włączy Netflix, shell restartuje się w trakcie odtwarzania.
origin: retro epic-deploy-resilience (R11), 2026-11-27; wpis z zamknięcia epiki, Sofia, 2026-11-29 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.Core/Orchestrator/Orchestrator.Update.cs:107-116`; EXPERIENCE → Component Patterns → Przycisk aktualizacji; AD-17
source_spec: epic-deploy-resilience, tickets 11.13, 11.14 (retro, R11, pytanie projektowe)
severity: low
reason: Adopcja ratuje aplikację, ale restart shella przerywa seans. Moment zastosowania wersji to decyzja UX i architektury, nie wpisu (retro P6).
owner: ux (Sally), architecture (Winston)
status: open

### DW-384: `tools/check-supervise.ps1` ma ok. 2600 linii w jednym pliku, a jego krok 9 (bieg L) był niestabilny; nikt nie przegląda go w całości.
origin: retro epic-deploy-resilience (A1, P7), 2026-11-27; wpis z zamknięcia epiki, Sofia, 2026-11-29 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/check-supervise.ps1`; wzór podziału: `tools/check-netflix-dpad/` i DW-352 (`check-moonlight-host.ps1`)
source_spec: epic-deploy-resilience (retro, A1, L-A)
severity: low
reason: Podział na pliki kroków jak w kontroli D-pada. Zmiana żywej kontroli wymaga jej żywego przebiegu, a live checks are off by user decision 2026-11-29.
owner: initiative-headless-tests
status: open

### DW-385: Walidacja przyjmuje `stoppingTimeout` 1–600 s, a budżet Moonlighta „40 s poniżej `stoppingTimeout`” jest tylko komentarzem.
origin: retro epic-moonlight-native (F3), 2026-11-25; wpis z zamknięcia epiki, Sofia, 2026-11-29 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs:61-62`; `ConfigValidation.cs:566`, `:571`
source_spec: epic-moonlight-native, tickets 10.6, 10.13 (`tickets/epic-moonlight-native/epic-moonlight-native-retrospective.md`, F3); poza zakresem wpisu 11.20 (Notes epic-deploy-resilience, 2026-11-25)
severity: low
reason: Przy `stoppingTimeout` poniżej ok. 40 s termin `Stopping` wypada w trakcie czekania na `quit`. Kafelek idzie w `Failed`, a późne `ProcessExited` jest nieaktualne.
owner: initiative-shell-moonlight-settings
status: open

### DW-386: Brak pliku exe aplikacji `native` kończy się `error nativeCommandFailed` ze stosem i kodem `Unexpected` oraz drugim ostrzeżeniem `nativeStartFailed`, a Moonlight daje w tej sytuacji `ClientNotFound`.
origin: retro epic-moonlight-native (F4), 2026-11-25; wpis z zamknięcia epiki, Sofia, 2026-11-29 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Hosts/Native/NativeAppHost.cs:361-372`, `:519`, `:525`; `SystemHostProcess.cs:15-16`
source_spec: epic-moonlight-native, tickets 10.1, 10.4 (retro, F4)
severity: low
reason: Jedna porażka daje dwa ostrzeżenia. Wpis Moonlighta 10.4 zszedł na `info` z tego powodu, a wpis `native` nie.
owner: initiative-shell-moonlight-settings
status: open

### DW-387: `Process.Kill(entireProcessTree: true)` rzuca `AggregateException`, którego `KillTree` nie łapie, choć jego kontrakt mówi „nie rzuca”, więc Stop ucieka do `Fail` bez `ProcessExited`.
origin: retro epic-moonlight-native (F5), 2026-11-25; wpis z zamknięcia epiki, Sofia, 2026-11-29 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Hosts/SystemHostProcess.cs:87-97`; `ProcessTreeStop.cs:71`
source_spec: epic-moonlight-native, ticket 10.12 (retro, F5)
severity: low
reason: Wada pochodzi ze starego `BrowserProcess`. Od 10.12 ten kod mają trzy hosty.
owner: initiative-shell-moonlight-settings
status: open

### DW-388: Każda komenda okna czyści `_handoffFrom`, więc `MinimizeWindow` okna, które nie jest na wierzchu, kasuje przekazanie foreground z wcześniejszej minimalizacji okna na wierzchu.
origin: retro epic-moonlight-native (F6), 2026-11-25; wpis z zamknięcia epiki, Sofia, 2026-11-29 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Platform/Window/WindowCommandExecutor.cs:81-84`, `:153-156`; `src/MediaStation.Core/Orchestrator/Orchestrator.Home.cs:206-215`; AD-5
source_spec: epic-moonlight-native, ticket 10.5 wobec ścieżki DW-41 (retro, F6, A-W1)
severity: low
reason: Scenariusz: Home w trybie shell przy dwóch aplikacjach w tle i jednej wyciągniętej Alt+Tab. `ShowShell` nie czeka wtedy na przekazanie i schodzi do łańcucha aż do Alt. Retro kieruje ocenę do Winstona przy AD-5.
owner: architecture (Winston, AD-5)
status: open

### DW-389: Gdy korzeń Moonlighta już nie żyje w chwili Stop, host loguje `appStopped {graceful: true, stage: "quit"}`, choć żadnego `quit` nie wysłał.
origin: retro epic-moonlight-native (F7), 2026-11-25; wpis z zamknięcia epiki, Sofia, 2026-11-29 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs:766-769`
source_spec: epic-moonlight-native, tickets 10.6, 10.13 (retro, F7)
severity: low
reason: To mylący dowód dla asercji logu kontroli i planów odbioru, które czytają `stage`.
owner: initiative-shell-moonlight-settings
status: open

### DW-390: Walidacja przepuszcza względny `exe` aplikacji `native`, a adopcja wymaga ścieżki bezwzględnej i wtedy milczy, więc po restarcie OK uruchamia drugą instancję.
origin: retro epic-moonlight-native (F8), 2026-11-25; wpis z zamknięcia epiki, Sofia, 2026-11-29 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.Core/Config/ConfigValidation.cs:317-340` wobec `src/MediaStation.App/Hosts/Native/NativeAppHost.cs:252`
source_spec: epic-moonlight-native, tickets 10.1, 10.7 (retro, F8)
severity: low
reason: Dla Moonlighta walidacja wymaga ścieżki bezwzględnej (`ConfigValidation.cs:605`), a dla `native` nie.
owner: initiative-shell-moonlight-settings
status: open

### DW-391: `IHostProcess` nie jest `IDisposable`, więc opakowane obiekty `Process` (proces `quit`, kandydat adopcji) nie są zwalniane aż do GC.
origin: retro epic-moonlight-native (F9), 2026-11-25; wpis z zamknięcia epiki, Sofia, 2026-11-29 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Hosts/SystemHostProcess.cs:10`
source_spec: epic-moonlight-native, tickets 10.6, 10.12 (retro, F9)
severity: low
reason: Jeden uchwyt na każde Zamknij Moonlighta i na każdego kandydata adopcji zostaje do finalizacji.
owner: initiative-shell-moonlight-settings
status: open

### DW-392: Po handoffie z breakaway przeglądarki i Moonlight starego dziecka zostają w jobie instancji zadania, która kończy się razem ze starym supervisorem.
origin: Review 14.2 (2026-11-29 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Supervise/SupervisorHandoffPlatform.cs` (`StartSupervisor`); procesy hostów startowane przez dziecko
source_spec: epic-daily-use, ticket 14.2 (review, adversarial 1)
severity: low (brak drogi na UM760: job zadania odmawia breakaway, odbiór epic-daily-use Q2, 2026-11-30; była: medium (niesprawdzone))
reason: Breakaway (AD-17, DW-356) dotyczy tylko nowego supervisora. Edge i Moonlight, które ma adoptować nowe dziecko (AD-10), wystartowały w jobie instancji zadania. Gdy Task Scheduler kończy procesy joba po końcu starego supervisora (to założenie DW-356), handoff zamyka przeglądarki i Moonlight mimo adopcji. Przed 14.2 było tak samo, więc to nie regresja. Rozstrzyga odbiór epiki na UM760 (czy po `superviseHandoff {breakaway: true}` przeglądarki żyją); jeśli nie żyją, decyzja w AD-17 (breakaway także dla hostów albo czekanie starego do adopcji) należy do architektury.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open
Update 2026-11-29 (auto), sweep 14.9, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): właściciel odbiór epic-daily-use na UM760 (fp-acceptance), potem architecture (Winston) przy AD-17 (był: epic-daily-use (odbiór UM760, potem Winston przy AD-17)); sweep nie zmienia breakaway hostów, bo to zmiana zachowania; rozstrzyga odbiór, decyzję podejmuje AD-17; status open.
Update 2026-11-30 (auto), Sofia, zamknięcie epic-daily-use, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): właściciel `architecture (Winston) przy AD-17, z punktem D1 retro epic-daily-use` (był: odbiór epic-daily-use na UM760 (fp-acceptance), potem architecture (Winston) przy AD-17); status open. Wynik odbioru, punkt Q2 (`tickets/epic-daily-use/epic-daily-use-um760-acceptance.md`, 2026-11-30, droga B, `0.1.1-acc.1` → `0.1.1-acc.2`, supervisor z zadania): job instancji zadania odmawia breakaway (`superviseBreakawayRefused {win32Error: 5}`), `superviseHandoff {breakaway: false}`, stary supervisor czeka (`superviseHandoffWaiting`), więc job żyje. Edge Netflixa (rootPid 15452) i Moonlight (rootPid 15580) przeżywają handoff, a nowe dziecko je adoptuje (`appAdopted`, `appWindowAttached adopted=true`). Na UM760 błąd z tytułu nie zachodzi. Gałąź `breakaway: true` (job, który pozwala na breakaway) nie wystąpiła, więc zamknięcie hostów razem z jobem zostaje niesprawdzone. Koszt gałęzi odmowy: każda aktualizacja dokłada czekającego supervisora (DW-397, B11). Decyzja w AD-17 (Winston, punkt D1 retro): czy breakaway zostaje, skoro job zadania go odmawia, i jak skończyć łańcuch czekających supervisorów.
Update 2026-11-30 (auto), Winston, retro epic-daily-use D1, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): decyzja w AD-17, punkt „Łańcuch czekających supervisorów”. Breakaway zostaje pierwszą próbą startu, bez zmiany kodu. Po odmowie (droga każdej aktualizacji z zadania na UM760, odbiór Q2) stary supervisor czeka, a żywe aplikacje przeżyły handoff. Czy czekanie je chroni, zależy od niesprawdzonej przesłanki DW-356 (koniec procesu zadania kończy procesy joba); pomiar w DW-401. Gałąź `breakaway: true` w jobie nie ma dziś drogi: produkt startuje supervisora tylko z zadania, a job zadania na UM760 odmawia. Błąd z tytułu zachodzi tylko w jobie, który pozwala na breakaway i kończy swoje procesy z końcem instancji. Log nie odróżnia dziś `breakaway: true` w jobie od `true` poza jobem (start ręczny); pole, które je odróżni, należy do DW-401. Wpis wraca z wyższą wagą, gdy log z tym polem pokaże breakaway supervisora w jobie. Severity low (była: medium (niesprawdzone)). Właściciel `backlog po MVP` (był: architecture (Winston) przy AD-17, z punktem D1 retro epic-daily-use); status open.

### DW-393: Wpisy handoffu i rollbacku nie podają czasu do dowodu życia, więc zapasu względem `HandoffObservationTimeout` = 30 s nie widać w logu.
origin: Review 14.2 (2026-11-29 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.Core/Supervise/SupervisorRun.cs` (`ObserveAsync`, `superviseHandoff`, `superviseRolledBack`, `superviseHandoffFailed`)
source_spec: epic-daily-use, ticket 14.2 (review, adversarial 9)
severity: low
reason: Pierwszy start świeżo rozpakowanego exe (skan Defendera) może trwać długo. Pole w rodzaju `elapsedMs` pozwoliłoby odróżnić wolny start od zawieszonego. Plan 14.2 zabrania zmiany udanego handoffu poza polem `breakaway`, a nazwy pól ustala AD-17, więc pole wymaga decyzji w AD-17.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open

### DW-394: `NamedReadinessEvent` nie sprawdza `createdNew`, więc event o tej samej nazwie trzymany przez inny proces (pid użyty ponownie) dałby fałszywy dowód życia.
origin: Review 14.2 (2026-11-29 (auto)), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Supervise/SupervisorHandoffPlatform.cs` (`NamedReadinessEvent`), `src/MediaStation.App/Supervise/SuperviseMode.cs`
source_spec: epic-daily-use, ticket 14.2 (review, adversarial 14)
severity: low (rzadkie: wymaga ponownego użycia pid, gdy ktoś jeszcze trzyma event)
reason: Stary supervisor (14.2) uznaje istnienie `Local\MediaStation.Ready.<pid>` za dowód życia nowego. Jeśli pid nowego supervisora był pidem dawnego supervisora, a jego event trzyma jeszcze inny proces (np. osierocone dziecko), event istnieje, zanim nowy go utworzy. Naprawa: konstruktor z `out bool createdNew`, przy `false` wpis `warn` i `Reset()`. Poza plikami planu 14.2.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open

### DW-395: `NativeAppHostTests.A_probe_racing_a_start_gives_one_session_and_no_process_start` bywa czerwony w pełnym `dotnet test`.
origin: Epic lead epic-daily-use, kontrola scalenia 14.12, 2026-11-29 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tests/MediaStation.Core.Tests/NativeAppHostTests.cs` (`A_probe_racing_a_start_gives_one_session_and_no_process_start`)
source_spec: epic-daily-use, kontrola scalenia 14.12 (gałąź zmienia tylko `web/shell` i DESIGN.md, bez C#)
severity: low (test wyścigu: jedna porażka po 14 s w pełnym przebiegu obu projektów; ten sam kod przeszedł zielono w kontrolach scalenia 14.4, 14.6 i 14.7 oraz na `master` po 14.7, 5639 testów)
reason: Komunikat: `No CommandCompleted 1; facts: AppWindowAttached { AppId = plex, Hwnd = 7001, RootPid = 700, Adopted = True }, CommandFailed { CmdId = 1, ErrorCode = Unexpected }`. Sonda adopcji wygrała z poleceniem startu i polecenie skończyło się `Unexpected`, a test oczekuje `CommandCompleted`. Zależność od kolejności wątków albo od czasu pod obciążeniem; przyczyny nie ustalono. Poprawka (test albo kod): deterministyczne zsynchronizowanie sondy i startu w teście, albo sprawdzenie, czy `Unexpected` przy adopcji w trakcie startu to błąd kodu.
owner: epic-bramka-i-ci (ticket 2.12)
status: done 2026-12-02
Update 2026-12-02 (auto), Sofia, ran on ALDER (B760 Pro RS/D4, Windows 11 Home): wrócił w tickecie 2.3, bieg 3 z 5 pełnych `dotnet test --filter "Category!=Desktop"` (gałąź ticketu zmienia tylko `SingleInstanceTests`). Właściciel `epic-bramka-i-ci` (był: initiative-headless-tests); ticket 2.12 (tracker MED-37) stabilizuje ten test i DW-406. Przyczyna nieustalona; status zostaje open.
Update 2026-12-02 (auto), Dev 2.12 (epic-bramka-i-ci), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): zamknięte. Przyczyna ustalona: to błąd produktu, nie test. `ProcessAppHost.TryReportExisting` czytało mapę sesji dwa razy: najpierw `ReportAdoptedSession` (brak sesji), potem `lock { ContainsKey }`. Gdy sonda zarejestrowała adopcję między odczytami, start brał sesję sondy za własną albo startującą, wracał z `false` i szedł zwykłym startem; `RegisterForStartAsync` zamykał adoptowany proces, a `_startProcess` (w teście `null`) dawał `CommandFailed Unexpected`. Na żywym systemie ten sam wyścig zamyka adoptowanego Plexa albo Moonlight i startuje drugą instancję (wbrew F1). Poprawka (`424e2e0`): jeden odczyt mapy w `TryReportExisting` (klasa bazowa, więc obejmuje też `MoonlightHost` i bliźniaczy `MoonlightHostTests.A_probe_racing_a_start_gives_one_session_and_no_process_start`, czerwony w przeglądzie 2.2, bez osobnego dowodu); test wyścigu bez `Task.Delay` i bez `Stop` (asercje prawdziwe przy każdej kolejności wątków) oraz nowy test `A_probe_that_adopts_while_a_start_is_searching_gives_the_start_that_session_and_no_process_start` dla ścieżki zapasowej. Dowód: 5 z 5 pełnych `dotnet test --filter "Category!=Desktop"` kod 0 (5805 testów), `NativeAppHostTests` 5 z 5 osobnych biegów kod 0, stres 48 biegów klasy po 4 równolegle 0 porażek. Dawnej szczeliny nie da się wymusić istniejącymi seamami, więc dowodem jest czytanie diffu, nowy test i stres.

### DW-396: Pid wyciszonego procesu bez sesji wychodzi z dziennika bez odciszenia, więc następna sesja tego procesu może wrócić wyciszona.
origin: retro epic-daily-use (B4, B5, B18), 2026-11-29 (auto), Sofia, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Audio/AudioRouterEngine.cs:180-189` (`ForgetAbsentPidsWithoutMuteRule`, `PruneDead`), `:267-277` (`UnmuteAll`), `:337-351` (`ClearStaleMutes`)
source_spec: epic-daily-use, ticket 14.8 (retro, B4, B5, B18)
severity: medium (niesprawdzone: zależy od tego, czy Windows pamięta wyciszenie procesu)
reason: Gdy reguła się kończy albo następuje sprzątanie po awarii, wpis procesu bez sesji jest liczony jako odciszony (`audioStaleMuteCleared {sessions: 0}`) i wychodzi z dziennika. Jeśli Windows pamięta wyciszenie per proces, sesja, która wróci później, jest wyciszona, a nic tego już nie odciszy. Martwy proces root wychodzi z dziennika, więc `audioStaleMuteUnrecoverable` nie pojawia się dla roota (B18). 14.8 trzyma takie pidy w dzienniku, więc ta droga zdarza się teraz częściej. Test 14.8 tego przypadku nie ma. Naprawa (po pomiarze): pid zostaje jako „do odciszenia”, gdy reguła się kończy i przy sprzątaniu po awarii, i jest odciszany, gdy jego sesja wróci. To samo pytanie (2) co DW-321.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open
Update 2026-11-30 (auto), Sofia, zamknięcie epic-daily-use, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): otwarte po zamknięciu epiki; właściciel `backlog po MVP` (był: odbiór epic-daily-use na UM760 (fp-acceptance, punkt 10: pomiar, czy Windows pamięta wyciszenie procesu), potem wpis naprawczy (Sofia) w epice wskazanej przez Program Lead); status open. Odbiór, punkt Q3 (`tickets/epic-daily-use/epic-daily-use-um760-acceptance.md`, 2026-11-30): bez pomiaru. Log: `audioStaleMuteCleanup {entries 3, cleared 0, kept 3, unrecoverable 0}`; wszystkie trzy pidy zostały w dzienniku przez regułę (`audioStaleMuteKeptByRule`), więc przypadek `audioStaleMuteCleared {sessions: 0}` nie wystąpił, a pytanie (2) DW-321 (czy Windows pamięta wyciszenie procesu) zostaje bez odpowiedzi. RM3 retro czeka na ten pomiar; wpis naprawczy dopiero po pomiarze z wynikiem „tak”.

### DW-397: Brzegi supervisora po 14.2–14.4: obserwacja nowego supervisora, odmowa breakaway, budżet odczytu pliku próby, zapis atomowy bez flush i lista odrzuconych czyszczona tylko przy gotowości.
origin: retro epic-daily-use (B7, B8, B10, B11, B12, B13, B14, B17), 2026-11-29 (auto), Sofia, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.Core/Supervise/SupervisorRun.cs` (`ObserveAsync` `:1030-1052`, `:917-933`, `:513-545`, `:453-456`, `:271-287`, `:878`), `src/MediaStation.App/CompositionRoot.cs:533-546`, `src/MediaStation.Core/Supervise/AtomicFile.cs:13-18`
source_spec: epic-daily-use, tickets 14.2, 14.3, 14.4 (przegląd całości, B7, B8, B10–B14, B17)
severity: low (każdy punkt osobno; B11 i B13 rosną, gdy odbiór je potwierdzi)
reason: Osiem rzadkich brzegów, każdy poza kryteriami 14.2–14.4. B7: brak ponownego odczytu eventu przed `Kill` (event w 29,99 s zostawia sierotę). B8: gdy `Kill` rzuci, stary i tak cofa zadanie, więc działają dwa supervisory. B10: po odmowie breakaway błąd `WaitForExitAsync` daje kod 1 i nowy ginie z jobem. B11: każdy odmówiony breakaway dokłada czekającego supervisora, a sprzątanie pomija zajęte katalogi. B12: `--apply-version` w okresie próbnym przed gotowością; kod 15 liczy się jako nieudany start, a `rollbackTo` może wskazać wersję bez gotowości (droga tylko dla autora). B13: odczyt pliku próby ma budżet około 400 ms; blokada antywirusa przy logowaniu daje `Unreadable` i DW-328 wraca. B14: `AtomicFile` bez flush na dysk przed `File.Move`; po zaniku zasilania plik może być pusty. B17: lista odrzuconych jest czyszczona tylko przy gotowości, więc zmiana configu później nie przywraca oferty do restartu. Rekomendacja: jeden wpis zbiorczy, bo to jeden plik i jedna reguła AD-17; przy podjęciu Sofia tnie go na wpisy po jednym zachowaniu. B11 i B13 najpierw w odbiorze (punkty 1 i 2).
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open
Update 2026-11-30 (auto), Sofia, zamknięcie epic-daily-use, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): właściciel bez zmiany (`backlog po MVP`); status open. B11 potwierdzony w odbiorze, punkt Q2 (`tickets/epic-daily-use/epic-daily-use-um760-acceptance.md`, 2026-11-30): po jednej aktualizacji z odmową breakaway (`win32Error: 5`) biegną 2 supervisory: stary `0.1.1-acc.1` (pid 5456, z zadania) jest rodzicem nowego `0.1.1-acc.2` (pid 12528). Nowy supervisor jest w tym samym jobie zadania, więc następna aktualizacja też dostanie odmowę i doda następnego czekającego: łańcuch rośnie o jeden z każdą aktualizacją, aż do wylogowania albo restartu (wniosek z kodu, zmierzony tylko pierwszy krok). To droga każdej aktualizacji na UM760, więc B11 ma wyższą wagę niż reszta wpisu. B13 bez pomiaru (Q10 przyjęty słowem, bez testu). Decyzja w AD-17 razem z DW-392 (Winston, punkt D1 retro).
Update 2026-11-30 (auto), Winston, retro epic-daily-use D1, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): B11 rozstrzygnięty w AD-17, punkt „Łańcuch czekających supervisorów”: łańcuch zostaje, granica to koniec sesji Windows, bez limitu liczby ogniw w MVP. Dalszy krok B11 (pomiar przesłanki DW-356, potem brak czekania albo najwyżej dwa supervisory) przechodzi do DW-401, więc przy cięciu tego wpisu B11 jest już osobno. B10 zostaje tu i ma nazwę w AD-17 (punkt „Koniec czekania”: `superviseHandoffWaitFailed`, kod 1). Kierunek naprawy B10: błąd czekania nie kończy ogniwa; ogniwo sprawdza dalej koniec następcy na tym samym uchwycie (np. co 1 s), a udany koniec czekania daje wpis `superviseHandoffWaitEnded {supervisorPid, exitCode}`. Właściciel bez zmiany (`backlog po MVP`); status open.

### DW-398: `IsChromiumKiosk` pasuje do każdej klasy okna `Chrome_WidgetWin_*`, więc aplikacja exe na Electronie też dostaje `SW_SHOWNOACTIVATE`, a gałąź z nieudanym `TakeForeground` nie ma testu.
origin: retro epic-daily-use (B19), 2026-11-29 (auto), Sofia, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Windowing/WindowCommandExecutor.cs:195-196`, `src/MediaStation.App/Windowing/Win32WindowApi.cs:25-31`
source_spec: epic-daily-use, ticket 14.11 (przegląd całości, B19)
severity: low (dziś `apps.json` nie ma aplikacji na Electronie)
reason: 14.11 rozpoznaje okno kiosku Chromium po klasie `Chrome_WidgetWin_*`. Ta klasa jest też oknem Electrona, więc aplikacja exe na Electronie dostałaby `SW_SHOWNOACTIVATE` i mogłaby nie wziąć foreground. Brak testu gałęzi, w której `TakeForeground` zawodzi. Sprawdza odbiór (punkt 8); wpis dostaje wyższą wagę, gdy `apps.json` dostanie aplikację na Electronie.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open

### DW-399: Config nadpisany w miejscu plikiem ze starszą datą zapisu nie zmienia żadnego czasu, który czyta `ConfigFolderStamp`, więc wpis `configErrors` zostaje.
origin: ticket 14.15 (dev, przegląd), 2026-11-29 (auto), Dev 14.15, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.App/Supervise/VersionFolderStore.cs` (`ConfigFolderStamp`), `src/MediaStation.Core/Supervise/RejectedVersions.cs`, `src/MediaStation.Core/Supervise/SupervisorRun.cs`
source_spec: epic-daily-use, ticket 14.15 (retro B3, RM2)
severity: low (rzadki sposób naprawy; kopia jako nowy plik, przeniesienie, usunięcie i kopia oraz edycja w Notatniku działają)
reason: 14.15 liczy stempel jako maksimum z czasu zapisu folderu `config\` oraz czasu zapisu i utworzenia plików. NTFS przy nadpisaniu istniejącego pliku (także „Zamień” w Explorerze) nie zmienia czasu utworzenia, bierze czas zapisu ze źródła i nie rusza czasu folderu, więc stempel się nie zmienia. Wykryłby to tylko skrót treści `config\*.json` zapisany we wpisie `configErrors`: to zmiana `RejectedVersions`, `SupervisorRun` i formatu `rejected-versions.json` (wpis 14.14 i AD-17), poza zakresem 14.15 (decyzja 2026-11-29 (auto)). Przy okazji: komentarze `IConfigStamp` w `SupervisorRun.cs` i `ConfigChanged` w `RejectedVersions.cs` mówią jeszcze „newest write time of a file”, a stempel liczy też czas utworzenia i czas folderu; popraw je razem ze zmianą wpisu 14.14. Czas folderu rusza też `ShellWindow.OnLoaded`, gdy tworzy brakujący `config\icons` (tylko przy pierwszym uruchomieniu powłoki bez tego folderu), co mogłoby raz wyczyścić wpis bez zmiany configu: skutek to jedna próba startu więcej.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open

### DW-400: Zakładka bez kropki ma po prawej puste miejsce na kropkę, więc jest szersza niż jej napis.
origin: szybki odbiór epic-daily-use na UM760, punkt Q4 (`tickets/epic-daily-use/epic-daily-use-um760-acceptance.md`), 2026-11-30, decyzja użytkownika, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `web/shell/src` (styl `.tab`, `tab.padding` `0 68px 0 32px`), DESIGN.md (`tab.padding`, `tab-running-dot`)
source_spec: epic-daily-use, ticket 14.12 (bilet 19)
severity: low (wygląd; nie blokuje odbioru, słowa użytkownika)
reason: 14.12 dał każdej zakładce stały prawy padding 68 px, żeby kropka uruchomionej aplikacji miała odstęp 24 px od napisu i od krawędzi. Zakładka bez kropki ma ten sam padding, więc wygląda na dłuższą po prawej stronie, jakby czekała na kropkę (zrzut z odbioru: aktywna zakładka „Audio” bez kropki). Użytkownik chce, żeby zakładka bez kropki miała szerokość tylko na napis, a dodatkowe miejsce po prawej dostała tylko zakładka z kropką (np. prawy padding zależny od obecności `.tab-running-dot`). Zmiana tokenów DESIGN.md należy do UX (Sally), potem test Vitest `tabRunningDot.test.ts` dla obu wariantów.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: done 2026-11-30
Update 2026-11-30 (auto), Sofia, zamknięcie epic-daily-use, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): właściciel bez zmiany (`backlog po MVP`); status open. Wpis uchyla decyzję (auto) 14.12 (Epic lead, Sally: padding pigułki `0 68px 0 32px` dla każdej zakładki) dla zakładek bez kropki; zakładka z kropką zostaje jak w 14.12. Zapis w Notes epiki (2026-11-30). Kolejność: UX (Sally: DESIGN.md `tab.padding` i `tab-running-dot`), potem wpis kodu w `web/shell` z testem Vitest `tabRunningDot.test.ts` dla obu wariantów.
Update 2026-11-30 (auto), Sally, sesja „Sally: DW-400 zakładka bez kropki”: decyzja UX w DESIGN.md. `components.tab.padding` `0 68px 0 32px` → `0 68px 0 68px` (symetryczny, dla każdej zakładki, z kropką i bez). Napis stoi na środku pigułki, więc zakładka bez kropki nie wygląda na dłuższą po prawej. Kropka zostaje jak w 14.12 (`components.tab-running-dot.right` 28px, poza przepływem, w prawym paddingu): halo 20px ma nadal 24px do końca napisu i 24px do prawej krawędzi. Szerokość pigułki nie zmienia się, gdy kropka się pojawia albo znika. Odrzucone: prawy padding zależny od kropki (dosłowna propozycja z odbioru), bo kropka pojawia się i znika także przy widocznym ekranie głównym (EXPERIENCE.md, „Ekran główny”) i zakładki na prawo skakałyby o 36px pod fokusem. Mieszczenie na 1920×1080: każda z 3 pigułek (Video, Audio, Game) rośnie o 36px, rząd kończy się ok. 840px od lewej (było ok. 730px), granica 1808px; `components.update-status.note` mówi teraz „ok. 840px”. Zmiana kodu w następnym wpisie (`web/shell`): `web/shell/src/tokens.css` `--tab-padding-left: 32px` → `68px` (reguła `.tab` i `.tab-running-dot` bez zmian); `web/shell/src/tokens.test.ts`: test `--tab-padding-right and --tab-padding-left …` sprawdza też, że lewy i prawy padding `components.tab.padding` są równe; `web/shell/src/tabRunningDot.test.ts`: nowy test, że padding-left `.tab` = padding-right (zakładka bez kropki symetryczna), obok istniejących testów odstępów 24px i kropki poza przepływem (zakładka z kropką). Uruchom `npm run contracts`, `npm run typecheck`, `vitest run` w `web/`. Do tej zmiany kodu `vitest run` w `web/` ma 1 czerwony test: `tokens.test.ts` „--tab-padding-right and --tab-padding-left …” (`--tab-padding-left` 32px, DESIGN.md 68px), sprawdzone 2026-11-30, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Właściciel bez zmiany: `backlog po MVP`; status open.
Update 2026-11-30 (auto), Dev, sesja „Dev: DW-400 tab padding”, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): kod zrobiony, commit 59069dbccf169b2ad8000caf1a292acabd19e11d. `web/shell/src/tokens.css`: `--tab-padding-left` 32px → 68px (prawy padding zostaje 68px, kropka `right: 28px` bez zmian). `tokens.test.ts`: nowy test, że lewy i prawy padding `components.tab` są równe w DESIGN.md i w `tokens.css`. `tabRunningDot.test.ts`: nowy test symetrii (napis na środku pigułki, halo kropki 24px do końca napisu i 24px do prawej krawędzi). W `web/`: `npm run contracts`, `npm run typecheck` i `npm test` kończą się kodem 0 (60 plików, 2409 testów zielonych). Kontrola wyglądu na żywo nie była robiona (kontrole na żywo wyłączone); wygląd sprawdzi użytkownik przy następnym odbiorze na UM760.
resolution: commit 59069dbccf169b2ad8000caf1a292acabd19e11d (`--tab-padding-left` 68px, testy symetrii); część kodowa kompletna, wygląd na żywo poza zakresem (kontrole na żywo wyłączone).

### DW-401: Każdy handoff i rollback z odmową breakaway dokłada czekającego supervisora, więc łańcuch supervisorów rośnie do końca sesji Windows.
origin: Winston, retro epic-daily-use D1 (B11 z DW-397), decyzja w AD-17 2026-11-30 (auto); wynik odbioru epic-daily-use, punkt Q2 (2026-11-30); ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `src/MediaStation.Core/Supervise/SupervisorRun.cs` (`EndAfterSwitchAsync`), `src/MediaStation.App/Supervise/SupervisorHandoffPlatform.cs` (`StartSupervisor`)
source_spec: epic-daily-use, ticket 14.2; AD-17, punkt „Łańcuch czekających supervisorów”
severity: low (zmierzone: 2 supervisory po jednej aktualizacji; koszt ogniwa, czyli pamięć procesu i katalog wersji, niezmierzony; DW-397 dawał B11 wyższą wagę po odbiorze, a AD-17 przyjmuje łańcuch do końca sesji, więc waga zostaje niska)
reason: Job instancji zadania na UM760 odmawia breakaway, więc stary supervisor czeka na nowego (AD-17, „Łańcuch czekających supervisorów”). Każde przełączenie wersji od logowania (handoff i rollback) dodaje ogniwo: czekający proces i katalog jego wersji, którego sprzątanie nie usuwa. AD-17 przyjmuje łańcuch do końca sesji Windows. Krok 1 (pomiar): czy koniec procesu zadania kończy inne procesy joba (przesłanka DW-356), osobno przy zabiciu korzenia i przy jego zwykłym końcu; ile pamięci ma ogniwo. Tani dowód bez kontroli na żywo: supervisor przy starcie loguje `IsProcessInJob` i flagi swojego joba (`QueryInformationJobObject`: `KILL_ON_JOB_CLOSE`, `BREAKAWAY_OK`, `SILENT_BREAKAWAY_OK`) oraz pole `inJob` we wpisach `superviseHandoff` i `superviseRolledBack` (to pole daje też warunek powrotu DW-392). Zabicie korzenia sprawdza tylko zadanie testowe `MediaStation-Check-*` według reguł kontroli AD-17 albo odbiór z użytkownikiem (`fp-acceptance`, poza przełącznikiem `live_checks`), nigdy instalacja użytkownika bez niego, bo przy prawdziwej przesłance zamyka jego Netflixa i Moonlight. Kontrola z zadania testowego czeka na DW-402. Krok 2 (decyzja Winstona w AD-17): gdy job żyje bez korzenia, stary supervisor kończy się kodem 0 także po odmowie breakaway; łańcucha nie ma, a DW-392 znika. Gdy job ginie z korzeniem, korzeń przejmuje czekanie na następcę i działają najwyżej dwa supervisory. To protokół między wersjami: ogniwo przestaje czekać dopiero po potwierdzeniu przejęcia przez korzeń, korzeń wersji bez protokołu go nie daje, a handoff i rollback dają nowemu supervisorowi pid poprzednika, więc supervisor wie, czy jest korzeniem. W tej samej zmianie: ogniwo ustawia sobie niższy poziom zamykania (np. `0x100`), więc Windows pyta je po bieżącym supervisorze i po dziecku (AD-17, „Koniec sesji z łańcuchem”). Skutek uboczny do naprawy w tym wpisie: Updater proponuje wersję, z której katalogu działa ogniwo, a każde OK kończy się `versionDirBusy` do końca sesji (AD-17, „Updater a katalog ogniwa”); naprawa: Updater używa istniejącego katalogu (`UpdateStaged` bez pobrania) albo nie proponuje takiej wersji.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP)
status: open

### DW-402: `check-supervise.ps1` i `check-update.ps1` dzielą log na przebiegi supervisorów według kolejności wpisów i oczekują końca starego supervisora kodem 0 zaraz po `superviseHandoff`, a od 14.2 oba założenia są fałszywe.
origin: Winston, retro epic-daily-use D1, Reviewer Gate (recenzje reality i adversary, 2026-11-30 (auto)); ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: `tools/check-supervise.ps1` (`Split-SupervisorRuns`, `Get-HandoffOldRunProblems`, bieg H i X), `tools/check-update.ps1` (`Split-UpdateSupervisorRuns`), `tools/fixtures/check-supervise.fixture.jsonl`, `src/MediaStation.Core/Logging/JsonLinesLog.cs` (koperta wpisu)
source_spec: epic-daily-use, ticket 14.2; AD-17, punkt „Łańcuch czekających supervisorów” („Kontrole i odbiór”); AD-13, „Logi” (kierunek: pole `pid` w kopercie)
severity: medium (wniosek z kodu, nie uruchomione; kontrole na żywo są wyłączone, więc rozjazd jest ukryty do `live_checks = true`)
reason: Od 14.2 stary supervisor pisze `superviseHandoff` dopiero po dowodzie życia nowego, czyli po wpisie `start` nowego. Wpis trafia więc do przebiegu nowego supervisora. Supervisor z zadania testowego `MediaStation-Check-*` jest w jobie zadania, więc po odmowie breakaway stary czeka, a jego `stop` przychodzi po końcu nowego. Bieg H i X dadzą więc prawdopodobnie problemy „0 superviseHandoff entries” i „no stop entry of its own”. Fikstura ma kolejność sprzed 14.2, więc `-SelfTest` zostaje zielony. Naprawa: (1) koperta wpisu logu dostaje pole `pid` procesu, który pisze (kierunek w AD-13, „Logi”); (2) kontrole przypisują wpisy do procesu po tym polu; (3) bieg H i X przyjmują drogę odmowy (`superviseBreakawayRefused`, `superviseHandoff {breakaway: false}`, `superviseHandoffWaiting`, stary supervisor bez `stop`, dopóki żyje nowy, i N + 1 procesów `--supervise`); (4) fikstury dostają kolejność z 14.2 i obie gałęzie breakaway. Musi być zrobione przed następnym biegiem tych kontroli (bramki G2 i G3 odbioru) i przed pomiarem DW-401 z zadania testowego.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP); przed pierwszym biegiem `check-supervise.ps1` albo `check-update.ps1` po `live_checks = true`
status: open

### DW-403: `SupervisorRun.cs` ma 1166 linii i jeden przepływ start, obserwacja, handoff, rollback, okres próbny i lista odrzuconych, więc następna zmiana AD-17 trafia do klasy, której żadna sesja nie widziała w całości.
origin: retro epic-daily-use, A1 i D8 (Sofia, backlog); wpis Sofia przy zamknięciu inicjatywy, 2026-11-30 (auto); ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)
location: src/MediaStation.Core/Supervise/SupervisorRun.cs
source_spec: `tickets/epic-daily-use/epic-daily-use-retrospective.md`, A1 i D8
severity: low
reason: W epice 14 plik urósł z 542 do 1120 linii (14.2 handoff z breakaway, 14.3 plik próby, 14.4 błąd configu i lista odrzuconych, 14.9 stałe powodów), a 14.14 dodał koniec sesji Windows (1166 linii 2026-11-30). Nowe typy są już w osobnych plikach (`ProbationFile.cs`, `RejectedVersions.cs`, `RollbackPolicy.cs`, `NewSupervisorProcess.cs`, `SessionEnd.cs`). Zakres: podział `SupervisorRun` na przepływ handoffu, okres próbny i listę odrzuconych, bez zmiany zachowania. Dowód: testy `SupervisorRun*Tests` bez zmian asercji i `dotnet test --filter "Category!=Desktop"` raz. To jest refaktor, nie błąd.
owner: backlog po MVP (bez inicjatywy; Program Lead przydziela przy planowaniu po MVP); przed następną zmianą AD-17 albo `SupervisorRun`, w inicjatywie, która ją robi
status: open

### DW-404: 15 plików PowerShell w `tools/` ma własny `ClientWebSocket` do CDP, więc każda poprawka klienta CDP musi trafić do 15 miejsc, a AD-19 zabrania nowych klientów poza `tools/cdp.mjs`.
origin: Winston, architecture headless-tests (AD-19), 2026-12-02 (auto); wpis Sofia przy cięciu `initiative-headless-tests`, 2026-12-02 (auto), ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/bug23-monitor.ps1`, `tools/check-browserhost-action.ps1`, `tools/check-browserhost-adopt.ps1`, `tools/check-browserhost-cdp-reset.ps1`, `tools/check-browserhost-reconnect.ps1`, `tools/check-browserhost-reload.ps1`, `tools/check-checks-module.ps1`, `tools/check-netflix-dpad/helpers.ps1`, `tools/check-netflix-pause.ps1`, `tools/check-netflix-playback.ps1`, `tools/check-netflix-screens.ps1`, `tools/check-shell-long-title.ps1`, `tools/check-supervise.ps1`, `tools/check-update.ps1`, `tools/pause-measure.ps1`
source_spec: architecture-mediastation, AD-19; research-headless-tests-nightly-smoke, sekcja 5.2 (wspólny klient CDP)
severity: low (lista zastana: to żywe checki z własnym kodem CDP; przy wyłączonych żywych checkach nikt ich dziś nie uruchamia)
reason: Każdy z 15 plików otwiera własne połączenie `ClientWebSocket` do portu CDP. AD-19 wprowadza jeden klient (`tools/cdp.mjs`, tryby `fixture`, `account-read`, `account-manual`) i zakazuje nowych klientów. Zakres: strażnik L0 pilnuje, że lista nie rośnie; plik, który i tak zmienia inny ticket, przechodzi na klienta wspólnego; reszta zostaje na liście do czasu własnej zmiany. Pełna migracja nie jest w „Done when” inicjatywy.
owner: initiative-headless-tests (epic-kontrakt-strony-headless: strażnik listy i klient; migracja plików przy okazji zmian innych ticketów)
status: open
Update 2026-12-06 (auto), Dev 4.13 (epic-kontrakt-strony-headless), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): the L0 guard `BrowserAutomationGuardTests.No_new_ClientWebSocket_file_in_tools_outside_the_DW_404_list` (`tests/MediaStation.Core.Tests/BrowserAutomationGuardTests.cs`) keeps this list closed: a file of `tools/` (`.ps1`, `.psm1`, `.psd1`, `.cs`) with `ClientWebSocket` that is not on the list fails the gate with its name. The list can only shrink: a file that moves to the shared client may leave it, and the guard does not fail when it does. The one named exception is `tools/MediaStation.Checks.psm1` (the shared client). Files migrate when another ticket changes them; no file was migrated by 4.13. Status stays `open`, the owner does not change.

### DW-405: `MoonlightHostTests.The_answer_of_the_host_kills_quit_at_once_and_a_client_that_waited_for_it_ends_the_stop_at_the_quit_stage` bywa czerwony w pełnym `dotnet test`, bo zegar testu przesuwa się o 0,1 s.
origin: retro epic-granica-zywego-checku, P2 i A3, 2026-12-02 (auto), Sofia; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tests/MediaStation.Core.Tests/MoonlightHostTests.cs:781`
source_spec: `tickets/epic-granica-zywego-checku/epic-granica-zywego-checku-retrospective.md`, P2, A3
severity: low
reason: `Assert.All` w linii 781 oczekuje `12:00:00.0`, a dostaje `12:00:00.1`. Test padł w merge checku ticketu 1.1 (5713 z 5714) i przeszedł w merge checku ticketu 1.2 (5714 z 5714) bez zmiany tego kodu. Epika nie dotyka tego kodu; Epic Lead scalił 1.1 jako niezwiązany. Bramka z `skipped=0` i `GATE FAIL` na każdą czerwień (`epic-bramka-i-ci`) dałaby przez ten test losowy wynik. Zakres: test czeka na stan zegara testowego albo asercja bierze czas z jednego odczytu, bez zmiany kodu produktu, chyba że plan wskaże wyścig w produkcji. Dowód: pełny `dotnet test --filter "Category!=Desktop"` zielony kilka razy z rzędu bez zmiany kodu (jak ticket 3, DW-348).
owner: initiative-headless-tests (epic-bramka-i-ci: Epic Lead dopisuje ticket obok ticketu 3 (DW-348) przy dopracowaniu epiki, przed ticketem skryptu bramki)
status: done
Update 2026-12-02 (auto), Sofia, ran on ALDER (B760 Pro RS/D4, Windows 11 Home): Epic Lead dopisał ticket 2.11 w epic-bramka-i-ci (tracker MED-36), obok ticketu 2.3 (DW-348), przed ticketem 2.4 (skrypt bramki). Ticket jeszcze nie zbudowany: przyczyna nieustalona; status zostaje open.
Update 2026-12-02 (auto), Dev 2.11 (epic-bramka-i-ci), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): przyczyna ustalona, Epic Lead (auto, 2026-12-02): zamknięte; kryterium 2 spełnione z wyjątkiem innego testu (twin DW-395, folded into ticket 2.12). Przyczyna: wyścig testu, nie produkcji; `ProcessAppHost.Stop` uruchamia zatrzymanie przez `Task.Run`, a test od razu woła `AdvanceUntil`, który przesuwa zegar testowy o 0,1 s, zanim wątek z puli odczyta `quitStartedAt` (`MoonlightHost.cs:347`); każdy odczyt logu `quit` dostaje wtedy `stoppedAt + 0,1 s`. Poprawka (tylko test, `2e3024d`): test czeka na wpis `moonlightQuit` (`rig.WaitLog`) przed `AdvanceUntil`; `src/` bez zmian. Dowód: 5 z 5 pełnych `dotnet test --filter "Category!=Desktop"` z kodem 0 (5759 testów, 0 porażek); `MoonlightHostTests` osobno 4 z 5 z kodem 0, bieg 3 ma 1 porażkę w innym teście, `MoonlightHostTests.A_probe_racing_a_start_gives_one_session_and_no_process_start` ("The start did not complete.", `MoonlightHostTests.cs:1647`; bliźniak DW-395 w `MoonlightHostTests`, bez własnego wpisu DW); test DW-405 zielony we wszystkich 10 biegach.

### DW-406: `SupervisorRunTests.A_wrong_file_is_unreadable_at_once_and_three_failed_starts_give_only_the_backoff_and_no_rollback` bywa czerwony w pełnym `dotnet test`.
origin: ticket 2.3 (epic-bramka-i-ci), bieg 5 z 5 pełnych `dotnet test --filter "Category!=Desktop"`, 2026-12-02 (auto), Epic Lead i Sofia; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tests/MediaStation.Core.Tests/SupervisorRunProbationFileTests.cs:483` (`SupervisorRunTests.A_wrong_file_is_unreadable_at_once_and_three_failed_starts_give_only_the_backoff_and_no_rollback`)
source_spec: epic-bramka-i-ci, ticket 2.3 (handoff `blocked`: weryfikacja (1) niespełniona przez inne testy)
severity: low (test środowiska: 1 porażka w 5 pełnych biegach; gałąź ticketu 2.3 zmienia tylko `SingleInstanceTests`, więc to nie jej skutek)
reason: Test padł w biegu 5 z 5 pełnych biegów ticketu 2.3, w biegach 1 do 4 przeszedł. Przyczyny nie ustalono; prawdopodobnie zależność od czasu albo kolejności wątków pod obciążeniem pełnego przebiegu. Poprawka (tylko test, o ile plan nie wskaże błędu w produkcji): zsynchronizować test ze stanem supervisora zamiast z czasem. Naprawia ticket 2.12 razem z DW-395.
owner: epic-bramka-i-ci
status: done 2026-12-02
Update 2026-12-02 (auto), Dev 2.12 (epic-bramka-i-ci), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): zamknięte. Przyczyna ustalona: wyścig w pomocniku testu (lost wakeup), kod produktu jest poprawny. `CountingTimeProvider.CreateTimer` (`tests/MediaStation.Core.Tests/SupervisorRunTests.cs`) zwiększał licznik timerów przed `base.CreateTimer`; `SettleTimer` widział licznik, `AdvanceThroughFailure` wołał `Advance(30 s)` przed rejestracją timera backoffu, timer liczył się od nowego „teraz”, nikt już nie przesuwał zegara, a `WaitUntil` po 10 s dawał `timed out waiting for the supervisor`. Poprawka (tylko test, `424e2e0`): licznik rośnie dopiero po `base.CreateTimer`, więc po odczycie licznika `Advance` zawsze odpala timer; dotyczy też `AdvancePollsAsync`, `ProbationRetryTimersCreated` i `ReadinessTimersCreated`. Dowód: 5 z 5 pełnych `dotnet test --filter "Category!=Desktop"` kod 0 (5805 testów), `SupervisorRunTests` 5 z 5 osobnych biegów kod 0, stres 48 biegów klasy po 4 równolegle 0 porażek (przed poprawką plan odtworzył 2 porażki z 48).

### DW-407: Strażnik L0 cechy `Desktop` (`DesktopTraitGuardTests`, ticket 2.2) nie widzi kilku dróg do pulpitu i do pominięć poza swoim kontraktem.
origin: niezależny review ticketu 2.2, 2026-12-02 (auto), Review 2.2; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tests/MediaStation.Core.Tests/DesktopTraitGuardTests.cs` — `Analyze`, `DesktopApis`, `SkipCall`, `AnalyzeAppTests`
source_spec: `initiative-headless-tests/tickets/epic-bramka-i-ci/tickets/story-straznik-l0-klasa-testu-z-api-pulpitu-ma-ceche-desktop-plan.md`, `## Independent review`
severity: low
reason: Strażnik trzyma się kontraktu ticketu 2.2 (wykrycie API po pliku, wymóg cechy po klasie najwyższego poziomu, tylko `Assert.Skip*`, tylko `tests/MediaStation.App.Tests`). Poza nim zostają: (1) pomocnik z API z listy w osobnym pliku, `partial class` albo klasa bazowa z testami w innym pliku; (2) zagnieżdżona publiczna klasa testowa bez własnej cechy w klasie z cechą (xUnit nie dziedziczy cechy do klasy zagnieżdżonej), i odwrotnie: zagnieżdżona klasa z cechą w klasie bez niej daje fałszywe naruszenie; (3) klasa, która dziedziczy `[Fact]` i nie ma własnego; (4) pominięcia inne niż `Assert.Skip*`: `[Fact(Skip = ...)]`, `SkipWhen =`/`SkipUnless =`, `SkipException`, goły `Skip(` po `using static Xunit.Assert`; (5) `notepad` liczy się też w identyfikatorze (np. klasa z `Notepad` w nazwie), jak każe kontrakt; (6) dyrektywy preprocesora (`#if`) nie są znane lekserowi; (7) inne projekty testów (`MediaStation.Core.Tests`) nie są skanowane. Dziś żaden z tych przypadków nie występuje w repo (sprawdzone grep, brak `#if` w App.Tests). Zakres: osobny ticket, który zmienia kontrakt strażnika (AD-20), z testami w pamięci dla każdego przypadku.
owner: initiative-headless-tests (epic-bramka-i-ci: Epic Lead decyduje przy dopracowaniu epiki)
status: open
Update 2026-12-03 (auto), Dev 2.16 (epic-bramka-i-ci): lista `DesktopApis` dostała trzy API Win32 (`SystemEvents`, `RegisterPowerSettingNotification`, okno message-only) z jawną listą wyjątków `DesktopTraitExceptions` (DW-411); pomocnik `MessageOnlyWindow` z punktu (1) jest teraz znany po nazwie (plik bez klasy testowej nadal nie daje naruszenia). Pozostałe punkty (1) do (7) otwarte.
Update 2026-12-03 (auto), Winston (architektura po epic-bramka-i-ci), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): AD-20 („Cecha `Desktop`”) opisuje teraz dwie listy API strażnika (API pulpitu bez wyjątku; API obiektów Win32 z cechą albo wpisem `DesktopTraitExceptions` z powodem `(auto)`) i wskazuje ten wpis jako listę luk kontraktu. Zmiana kontraktu strażnika w punktach (1) do (7) nie wymaga nowej decyzji architektury, o ile zostają obie listy i zasada „pominięcie i `Explicit` tylko w klasie `Desktop`”. Nowa cecha `Desktop` (wzrost `desktopExcluded`) to decyzja Epic Leada w `Notes` epiki. Status i właściciel bez zmian.

### DW-408: Sonda adopcji, która kończy się po `CommandCompleted` startu, może ścigać się ze `Stop` tej samej sesji (`ProcessAppHost`).
origin: Dev 2.12 (epic-bramka-i-ci), 2026-12-02 (auto), ran on ALDER (B760 Pro RS/D4, Windows 11 Home); decyzja Ticket Leada: poza zakresem ticketu 2.12
location: `src/MediaStation.App/Hosts/ProcessAppHost.cs` (`ProbeExisting`, `TryAdopt`, `StopCoreAsync`), `tests/MediaStation.Core.Tests/NativeAppHostTests.cs` (`A_probe_racing_a_start_gives_one_session_and_no_process_start`)
source_spec: epic-bramka-i-ci, ticket 2.12 (plan, Design Notes: test wyścigu traci `Stop`)
severity: low (nieodtworzone na żywo ani w teście; wniosek z czytania planu: w teście wyścigu sonda może skończyć się dopiero po `CommandCompleted(1)`, a zakończenie sondy nie ma sygnału stanu)
reason: Po poprawce DW-395 (`424e2e0`) start czyta mapę sesji raz, ale sonda adopcji nadal może zarejestrować sesję albo zgłosić `AppWindowAttached` po `CommandCompleted` startu. Gdy w tym czasie przychodzi `Stop` tej samej aplikacji, droga sonda kontra stop nie ma kolejności ani sygnału końca sondy. Dlatego test wyścigu nie robi już `Stop` (czekanie na koniec sondy byłoby czekaniem na czas); stop adoptowanej sesji pokrywa `An_adopted_session_stops_like_a_started_one`. Możliwa poprawka: ustalić, czy sonda po adopcji sesji w trakcie `Stop` zostawia sesję w stanie `Stopping` albo ją odtwarza, dodać test z `BlockFirstImagePaths` i `Stop` w trakcie sondy, a w razie błędu zawęzić rejestrację w `TryAdopt` do sesji bez `Stopping`. Ten sam kształt (`Task.Delay(20)` i `Stop` w teście wyścigu) ma bliźniaczy `MoonlightHostTests.A_probe_racing_a_start_gives_one_session_and_no_process_start`, którego ticket 2.12 nie zmienia (reguła planu): przy poprawce zastosować do niego to samo.
owner: epic-bramka-i-ci (Epic Lead decyduje przy dopracowaniu epiki)
status: open

### DW-409: Filtr celu CDP `type -eq 'page'` bez `devtools://` widzi w Edge 158 headless dwie strony (`edge://sync-confirmation-dialog/` i `about:blank`), więc `fetch-interceptor-live` w `check-checks-module.ps1` jest czerwony.
origin: Plan 2.6 (sonda), potem Dev 2.6 (epic-bramka-i-ci), 2026-12-03 (auto), ran on ALDER (B760 Pro RS/D4, Windows 11 Home); decyzja Ticket Leada: wpis bez naprawy
location: `tools/check-checks-module.ps1` (blok `fetch-interceptor-live`, filtr `$livePages`), `tools/MediaStation.Checks.psm1` (dwa miejsca z tym samym filtrem), 13 innych `tools/check-*.ps1` i `tools/check-netflix-dpad/helpers.ps1`, `tools/*.mjs`; porównanie: `src/MediaStation.App/Hosts/Browser/CdpTargets.cs` (odrzuca tylko `devtools://`)
source_spec: epic-bramka-i-ci, ticket 2.6 (plan, Code Map: znana czerwień `fetch-interceptor-live`); powiązany DW-404 (własne klienty CDP w `tools/`)
severity: medium (bez poprawki zwykły bieg `check-checks-module.ps1` jest czerwony na każdej maszynie z Edge 158; bramka go nie dotyka, bo biegnie z `-NoDesktop`)
reason: Sonda planu 2.6 (ALDER, Edge `Edg/158.0.4370.45` z `--headless=new` na porcie 9228, świeży profil): `/json/list` ma przez cały czas dwa cele typu `page`, `edge://sync-confirmation-dialog/` i `about:blank`. Filtr `type -eq 'page' -and -not url.StartsWith('devtools://')` nigdy nie daje jednej strony, więc `Wait-For` 20 s kończy się wyjątkiem `the headless Edge of the test shows no single page within 20 s` (`fetch-interceptor-live`: "no single page target on port 9228"). To defekt filtra wobec nowej wersji Edge, nie środowiska. Ten sam filtr stoi w `tools/MediaStation.Checks.psm1` i w 13 innych skryptach, więc ta sama czerwień grozi każdemu z nich, gdy startuje Edge headless na świeżym profilu. Możliwa poprawka: jedna funkcja wyboru celu (strona z adresem `about:blank` albo pierwsza `page` spoza `edge://` i `devtools://`) w `tools/MediaStation.Checks.psm1` i w `tools/cdp.mjs` (AD-19), potem przejście skryptów; zob. DW-404. Ticket 2.6 nie naprawia filtra: przypadek `fetch-interceptor-live` jest na liście `$desktopCases` i bramka go pomija (`-NoDesktop`), zwykły bieg zostaje jak był.
owner: initiative-headless-tests (epic-kontrakt-strony-headless: wspólny klient CDP i wybór celu; Epic Lead decyduje przy dopracowaniu epiki)
status: resolved
Update 2026-12-03 (auto), Winston (architektura po epic-bramka-i-ci), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): AD-19 („CDP w PowerShell”) mówi teraz, że wybór celu `page` w narzędziach to jedna funkcja modułu i jedna w `tools/cdp.mjs`. AD-20 („`-NoDesktop`”) i ADR `tools/adr-gate-nodesktop-skips-headless-edge-cases.md` wiążą z tym wpisem powrót 7 przypadków Edge headless (nazwane w AD-20) do bramki. Do poprawki stoją na osobnej liście odroczonej (seed: `$deferredEdgeCases`) i dają `SKIP <przypadek>: deferred DW-409`. Poprawka tego wpisu w epic-kontrakt-strony-headless opróżnia tę listę; przypadki biorą wtedy `--remote-debugging-port=0` i `DevToolsActivePort`, a każdy `SKIP` przypadku Edge w bramce (brak `msedge.exe`, zajęty port) to FAIL (AD-19). Test tekstu bramki pada, gdy krok L3 jest w tabeli, a lista odroczona ma nazwę. Status i właściciel bez zmian.
Update 2026-12-06 (auto), Dev 4.7 (epic-kontrakt-strony-headless), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): zamknięte. Ticket 4.6 dał funkcję `Select-CdpPageTarget` w module i port 0 w siedmiu przypadkach Edge; ticket 4.7 (commit `1758a0eb0456ce272a31fbe497dc7c4840ed1951`) zostawia `$deferredEdgeCases = @()`, uruchamia siedem przypadków pod `-NoDesktop`, zamienia brak `msedge.exe` na `CASE FAIL`, zdejmuje powód `deferred DW-409` z `$allowedSkipReasons` i daje FAIL kroku przy `DEFERRED excluded` większym od 0. Status: `resolved`.

### DW-410: Limit joba `ci.yml` (`timeout-minutes: 60`) jest równy limitowi jednego kroku bramki (`-StepTimeoutMinutes 60`), więc zawieszony krok kończy się anulowaniem joba bez raportu bramki.
origin: niezależny review ticketu 2.8, 2026-12-03 (auto), Review 2.8; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `.github/workflows/ci.yml` (`timeout-minutes: 60`), `.github/workflows/release.yml:17` (`timeout-minutes: 60`; od ticketu 2.9 biegnie w nim cała bramka, potem pakiet i publikacja), `tools/run-gates.ps1:85` (`StepTimeoutMinutes = 60`), `tests/MediaStation.Core.Tests/CiWorkflowTests.cs` (`JobProblems`: zakres 30–120, `GateCall`: tylko `-Ref ci`)
source_spec: `initiative-headless-tests/tickets/epic-bramka-i-ci/tickets/story-github-workflows-ci-yml-bramka-przy-kazdym-pushu-i-pr-plan.md`, `## Independent review`
severity: low (dotyczy tylko zawieszonego kroku na runnerze; czas bramki na runnerze jest nieznany)
reason: GitHub kończy job po 60 min, zanim bramka sama zatrzyma krok po 60 min i wypisze `FAIL <step>` i `GATE FAIL`. Wtedy log ma tylko "job cancelled", bez nazwy kroku. Intencja 2.8 przypina `timeout-minutes: 60` i zakazuje parametrów bramki, więc review tego nie zmienia. Uzupełnienie 2026-12-03 (auto), Sofia (retro epic-bramka-i-ci, D6): ten sam limit ma job wydania w `release.yml:17`; decyzja po pierwszym biegu `ci.yml` (odbiór U1) obejmuje oba workflow. Możliwa poprawka po pierwszym biegu na GitHubie (zmierzony czas bramki): limit joba większy niż najgorszy przypadek bramki (np. 120) albo `-StepTimeoutMinutes` mniejszy od limitu joba, dozwolony w `GateCall`, z regułą w `CiWorkflowTests`, że limit joba > limit kroku.
owner: epic-bramka-i-ci (Epic Lead decyduje po pierwszym biegu `ci.yml` w odbiorze)
status: open
Update 2026-12-03 (auto), Winston (architektura po epic-bramka-i-ci), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): AD-20 („Czas bramki”, „Zmiany CI po pierwszym biegu na GitHubie”) daje regułę: skrypt ma jeden budżet całego biegu (seed: `-GateBudgetMinutes`, wartość domyślna w skrypcie); po budżecie każdy następny krok to FAIL z powodem `gate budget`, a raport i `GATE FAIL` skrypt pisze zawsze. `timeout-minutes` w `ci.yml` to budżet plus 10 min, a w `release.yml` budżet plus czas paczki i publikacji plus 10 min; testy workflowów czytają budżet ze skryptu. Do budżetu domyślny `-StepTimeoutMinutes` to najwyżej `timeout-minutes` minus 30. Workflowy dalej przekazują tylko `-Ref`, więc nic nie idzie przez parametr w `GateCall`. Wartość budżetu ustala ticket po U1, bez nowej decyzji architektury. Status i właściciel bez zmian.

### DW-411: Testy `MediaStation.App.Tests` bez cechy `Desktop`, które tworzą obiekty Win32 (okno message-only, `RegisterPowerSettingNotification`, `SystemEvents`), biegną w `ci.yml` na `windows-latest` i, od ticketu 2.9 (`94dfe47`), także w `release.yml`.
origin: niezależny review ticketu 2.8, 2026-12-03 (auto), Review 2.8; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tests/MediaStation.App.Tests/PowerNotificationsHarnessTests.cs`, `MessageOnlyWindow.cs`, `SessionEndSignalSourceTests.cs`, `SystemEventsDisplayChangeSourceTests.cs`; `.github/workflows/release.yml:50` (komentarz: testy App potrzebują pulpitu, którego runner nie obiecuje); `tools/run-gates.ps1:104` (`dotnet test MediaStation.slnx --filter "Category!=Desktop"`)
source_spec: `initiative-headless-tests/tickets/epic-bramka-i-ci/tickets/story-github-workflows-ci-yml-bramka-przy-kazdym-pushu-i-pr-plan.md`, `## Independent review`
severity: medium (ryzyko nieodtworzone: na ALDER te testy przechodzą; runner GitHuba to sesja bez interakcji)
reason: Od ticketu 2.9 (`94dfe47`) `release.yml` woła `tools/run-gates.ps1 -Ref release`, więc te klasy biegną też przy wydaniu, nie tylko w `ci.yml`; komentarz `release.yml` o testach `Desktop` zostaje prawdziwy (bramka dalej je pomija). Te cztery pliki używają API okna i zdarzeń systemu bez cechy `Desktop`. Na runnerze mogą być czerwone albo czekać do limitu, a wtedy `ci.yml` jest czerwony na każdym pushu. Plan 2.8 wymienia podobne ryzyka resztkowe (`Win32MonitorLookupTests`, self-test `check-browserhost-cdp-reset`). Sprawdza to dopiero pierwszy bieg na GitHubie (odbiór użytkownika). Możliwa poprawka po czerwonym biegu: cecha `Desktop` dla testu, który potrzebuje sesji interaktywnej (strażnik L0, ticket 2.2, AD-20), albo zapis `(auto)`, dlaczego założenie `ci.yml` różni się od komentarza `release.yml`.
owner: epic-bramka-i-ci (Epic Lead; odbiór epiki na pierwszym biegu `ci.yml`)
status: done 2026-12-03
Update 2026-12-03 (auto), Dev 2.16 (epic-bramka-i-ci), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): zamknięte. Wariant: jawna lista wyjątków strażnika L0 (`DesktopTraitExceptions` w `DesktopTraitGuardTests.cs`), bez cechy `Desktop`, bo żadna z czterech klas nie potrzebuje sesji interaktywnej (okno message-only, `SystemEvents` przez refleksję, odczyt metryk; wejście, foreground i widoczne okno dają tylko API ticketu 2.2). Strażnik zna trzy nowe API (`SystemEvents`, `RegisterPowerSettingNotification`, okno message-only: `CreateWindowEx*`, `HWND_MESSAGE`, `HwndSource`, `MessageOnlyWindow`); klasa, która ich używa, ma cechę albo wpis z powodem `(auto)`, a wpis nie zwalnia z API ticketu 2.2. Wynik co do klasy: `PowerNotificationsHarnessTests` złapana (`SystemEvents`, okno message-only), `SessionEndSignalSourceTests` i `SystemEventsDisplayChangeSourceTests` złapane (`SystemEvents`), `Win32MonitorLookupTests` niezłapana (brak API z listy) i ma wpis dla przeglądu DW-411; próba mutacji (wpis `PowerNotificationsHarnessTests` usunięty) daje czerwień z nazwą klasy. `desktopExcluded=110` (bez zmiany). Wyniku na runnerze `windows-latest` build nie sprawdza (brak pushu): sprawdza go odbiór U1; czerwień tam: nowy wpis DW i cecha `Desktop` dla tej klasy.

### DW-412: Tekst "jedyne CI projektu" w `release.yml`, `docs/release.md` i `ReleaseWorkflowTests.cs` oraz "ci.yml ... will call it" w `run-gates.ps1` są nieaktualne po `ci.yml`.
origin: niezależny review ticketu 2.8, 2026-12-03 (auto), Review 2.8; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `.github/workflows/release.yml:2`, `docs/release.md:4`, `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs:8`, `tools/run-gates.ps1:4`
source_spec: `initiative-headless-tests/tickets/epic-bramka-i-ci/tickets/story-github-workflows-ci-yml-bramka-przy-kazdym-pushu-i-pr-plan.md`, `## Independent review`
severity: low (tylko komentarze i dokumentacja; żadna asercja na nich nie polega)
reason: Ticket 2.8 ma w Never zmiany w `release.yml`, `ReleaseWorkflowTests` i `docs/release.md` (ticket 2.9) oraz w `tools/run-gates.ps1`. Poprawka: w ticket 2.9 nazwać `release.yml` workflow publikacji obok `ci.yml` (bramka, AD-20) w trzech miejscach, i zmienić zdanie w nagłówku `run-gates.ps1` na czas teraźniejszy dla `ci.yml`.
owner: epic-bramka-i-ci (ticket 2.9)
status: done
Update 2026-12-03 (auto), Epic Lead (epic-bramka-i-ci), ran on ALDER: zamknięte w tickecie 2.9 (tekst 'jedyne CI' poprawiony w release.yml i docs/release.md).

### DW-413: Na czystym runnerze `ci.yml` instaluje zależności `web/` dwa razy: `npm ci` celu `BuildWeb` w kroku `dotnet-test` bramki, potem krok `npm-ci`.
origin: niezależny review ticketu 2.8, 2026-12-03 (auto), Review 2.8; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/run-gates.ps1` (kroki 1 `dotnet-test` i 3 `npm-ci`), `src/MediaStation.App/MediaStation.App.csproj` (cel `BuildWeb`), `.github/workflows/ci.yml` (`cache: npm` trzyma tylko `~/.npm`)
source_spec: `initiative-headless-tests/tickets/epic-bramka-i-ci/tickets/story-github-workflows-ci-yml-bramka-przy-kazdym-pushu-i-pr-plan.md`, `## Independent review`
severity: low (tylko czas biegu; błąd rejestru npm w `BuildWeb` widać jako FAIL `dotnet-test`)
reason: Cache `setup-node` nie trzyma `web/node_modules`, więc oba `npm ci` biegną od zera. Możliwa poprawka: krok `npm-ci` przed `dotnet-test` w bramce (zmiana bramki, także lokalnej) albo pominięcie `npm ci` w `BuildWeb`, gdy `node_modules` jest aktualne. Decyzja po zmierzeniu czasu bramki na runnerze (DW-410).
owner: epic-bramka-i-ci (Epic Lead decyduje przy dopracowaniu epiki)
status: open
Update 2026-12-03 (auto), Winston (architektura po epic-bramka-i-ci), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): AD-20 („Jeden skrypt bramki”) mówi teraz, że kolejność kroków wybiera skrypt w granicach zależności danych (test mapy ostatni), więc `npm-ci` przed `dotnet-test` nie wymaga architektury. Status i właściciel bez zmian.

### DW-414: `MoonlightQuitLoopTests` (4 testy) mają ten sam wyścig co DW-405: `AdvanceUntil` zaraz po `CloseApp`, zanim wątek `Stop` odczyta czas startu `quit`; `An_answer_in_the_quit_log_and_a_client_that_waits_for_quit_leave_stopping_after_about_a_second` jest czerwony w pełnej bramce na `master`.
origin: retro epic-bramka-i-ci, D15 i T5, 2026-12-03 (auto), Sofia; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tests/MediaStation.Core.Tests/MoonlightQuitLoopTests.cs:38`, `:62`, `:86`, `:111` (granica `< 1.6 s` w linii 114)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/epic-bramka-i-ci-retrospective.md`, D15, T5
severity: medium (bramka na końcowym `master` jest czerwona; bez poprawki `ci.yml` bywa losowo czerwony)
reason: Bieg retro (`ced37ca`): `failed: MediaStation.Core.Tests.MoonlightQuitLoopTests.An_answer_in_the_quit_log_and_a_client_that_waits_for_quit_leave_stopping_after_about_a_second`, komunikat `stopped after 00:00:01.6000000`. Test woła `AdvanceUntil` zaraz po `CloseApp`, zanim wątek `Stop` odczyta czas startu `quit`, więc zegar testu ucieka o 0,1 s na krok. Ticket 2.11 (DW-405) naprawił tylko `MoonlightHostTests`; cztery testy `MoonlightQuitLoopTests` mają ten sam kształt i zero `WaitLog`. Zakres: każdy z czterech testów czeka na wpis `moonlightQuit` przed `AdvanceUntil` (jak `2e3024d`), bez luzowania asercji, `src/` bez zmian, chyba że plan wskaże wyścig w produkcji; plan szuka tego kształtu także w innych klasach Moonlight. Dowód: klasa 5 z 5 i pełna bramka `GATE PASS`.
owner: epic-bramka-i-ci (ticket 2.13)
status: done
Update 2026-12-03 (auto), Dev 2.13 (epic-bramka-i-ci), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): zamknięte. Przyczyna: wyścig testu, nie produkcji (ta sama co DW-405); `ProcessAppHost.Stop` zatrzymuje sesję przez `Task.Run`, a cztery testy wołały `AdvanceUntil` zaraz po `WaitForState(Stopping)`, więc zegar testu mógł przesunąć się o 0,1 s, zanim host odczytał `quitStartedAt` (`MoonlightHost.cs:347-349`). Poprawka (tylko test, commit `a5104476c11aee886d244d05e8c49df52306b6af`): `Fixture.WaitLog` na `WaitFor` i `fixture.WaitLog("moonlightQuit")` przed `AdvanceUntil` w czterech testach; asercje i `src/` bez zmian. Dowód: czerwień na `ced37ca` (bieg retro, `stopped after 00:00:01.6000000`; `src`, `tests`, `tools` identyczne z bazą `42a3b03`); jeden bieg klasy na bazie zielony (wyścig nie wystąpił); po poprawce klasa 5 z 5 z kodem 0 (4 testy w każdym biegu); pełna bramka `tools/run-gates.ps1 -Ref 2.13` jeden bieg: `GATE PASS`, `DOTNET passed=5886 failed=0 skipped=0`. Ten sam kształt w `MoonlightHostTests.cs` (21 miejsc, plik ticketu 2.15) jest w DW-420.

### DW-415: `MoonlightHostTests.A_probe_racing_a_start_gives_one_session_and_no_process_start` zależy od czasu (`Task.Delay(20)`, `Stop` po wyścigu) i bywa czerwony w pełnym biegu.
origin: retro epic-bramka-i-ci, D4 i T2, 2026-12-03 (auto), Sofia; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tests/MediaStation.Core.Tests/MoonlightHostTests.cs:1634-1661` (czerwień w linii 1647); wzór: `tests/MediaStation.Core.Tests/NativeAppHostTests.cs:699-756`
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/epic-bramka-i-ci-retrospective.md`, D4, T2; powiązane DW-395, DW-408
severity: medium (test czerwony w merge checku ticketu 2.2 i w biegu 3 z 5 ticketu 2.11: `The start did not complete.` po 15 s)
reason: Ticket 2.12 przepisał tylko wersję Native i dodał deterministyczny test z `BlockFirstImagePaths`. Poprawka produktu `424e2e0` jest we wspólnym `ProcessAppHost<TSession>`, więc Moonlight nie ma deterministycznego testu tej poprawki. Zakres: test jak w 2.12 dla Native: bez `Task.Delay`, wariant z `BlockFirstImagePaths`, bez `Stop` po wyścigu (DW-408 zostaje otwarty). Dowód: klasa `MoonlightHostTests` 5 z 5 i pełny bieg 5 z 5 z kodem 0.
owner: epic-bramka-i-ci (ticket 2.15)
status: done 2026-12-03
Update 2026-12-03 (auto), Dev 2.15 (epic-bramka-i-ci), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): zamknięte. Przyczyna czerwieni: DW-395 (wyścig produktu we wspólnym `ProcessAppHost<TSession>`, poprawka `424e2e0`); obie czerwienie z DW-415 (merge check 2.2, bieg 3 z 5 ticketu 2.11) były przed merge 2.12 (`b7e0a2c`) na `master`. Sonda planu: na `ProcessAppHost.cs` z `424e2e0^` stary test dał 1 z 24 czerwonych (`The start did not complete.`, linia 1647), na `0268d49` 0 z 24. Zostawała wada testu: czekał na czas (`Task.Delay`) i robił `Stop` po wyścigu. Poprawka (tylko test, commit `fb5417f9003415689e3256c0576c0f8ae06bcae7`): test wyścigu czeka na stan (`Rig.WaitCompleted`, szybka porażka z `CommandFailed`), bez `Task.Delay` i `Stop`; nowy test z `Rig.BlockFirstProcessListing` przypina fallback, na którym stoi poprawka `424e2e0`; jest zielony także na `ProcessAppHost.cs` z `424e2e0^` (fallback istniał przed poprawką), więc nie wykryje jej cofnięcia. `src/` bez zmian. Dowód: klasa `MoonlightHostTests` 5 z 5 z kodem 0 (98 testów w biegu); pełne `dotnet test MediaStation.slnx --filter "Category!=Desktop"` 5 z 5 z kodem 0 (5887 testów, 0 nieudanych, 0 pominiętych); stres nowego testu 3 x 8 równolegle: 0 z 24 czerwonych na gałęzi z poprawką. Na `ProcessAppHost.cs` z `424e2e0^` stres dał w tym biegu 0 z 24 (szczeliny nie da się wymusić deterministycznie, patrz plan, Design Notes). DW-408 zostaje otwarty; kształt z DW-420 (21 miejsc w `MoonlightHostTests.cs`) poza tym ticketem.

### DW-416: `ci.yml` nie zachowuje artefaktów: przy czerwonej bramce zostaje 20 linii logu na krok, a TRX i pełne logi zostają w `%TEMP%` runnera.
origin: retro epic-bramka-i-ci, D8 i A7, 2026-12-03 (auto), Sofia; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `.github/workflows/ci.yml`, `tests/MediaStation.Core.Tests/CiWorkflowTests.cs:20` (zakaz `upload-artifact`)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/epic-bramka-i-ci-retrospective.md`, D8, A7
severity: low
reason: `CiWorkflowTests` zabrania `upload-artifact` (AD-20: bez artefaktów). Czerwony bieg na runnerze daje więc tylko ogon logu kroku. Możliwa poprawka po pierwszym czerwonym biegu na GitHubie: dopuścić artefakt z TRX tylko przy porażce i zapisać to w AD-20 (Above the epic) oraz w teście. Decyzja po odbiorze U1 i U2.
owner: epic-bramka-i-ci (Epic Lead decyduje po odbiorze)
status: open
Update 2026-12-03 (auto), Winston (architektura po epic-bramka-i-ci), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): decyzja w AD-20 zapadła („Zmiany CI po pierwszym biegu na GitHubie”, „Folder `-LogDir`”): krok artefaktu ma `if: failure()`, `path: ${{ runner.temp }}/mediastation-gate/ci` (domyślny `-LogDir` bramki na runnerze przy `-Ref ci`, zmiana skryptu w tym samym tickecie), `if-no-files-found: error` i `retention-days` najwyżej 7; `actions/upload-artifact` dochodzi wtedy do listy akcji w `CiWorkflowTests`, a test dopuszcza tylko te klucze i to wyrażenie. Czy go dodać, decyduje Epic Lead po U1 i U2; ticket nie potrzebuje nowej decyzji architektury. Status i właściciel bez zmian.

### DW-417: Commit w PR uruchamia bramkę dwa razy (`push: ['**']` i `pull_request`), a `concurrency` jest zabronione.
origin: retro epic-bramka-i-ci, D9 i A7, 2026-12-03 (auto), Sofia; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `.github/workflows/ci.yml:6-10`, `tests/MediaStation.Core.Tests/CiWorkflowTests.cs:20`
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/epic-bramka-i-ci-retrospective.md`, D9, A7; plan 2.8 (linia 109); powiązany DW-413
severity: low (tylko czas i koszt biegów; bramka biegnie ok. 15 min na ALDER)
reason: Wyzwalacze `push` na wszystkich gałęziach i `pull_request` dają dwa biegi na jeden commit w PR. `CiWorkflowTests` nie dopuszcza `concurrency`. Możliwa poprawka: `concurrency` z `cancel-in-progress` albo `push` tylko dla `master` plus `pull_request`; zmiana wymaga decyzji w AD-20 i w teście. Decyzja razem z DW-413, po zmierzeniu czasu bramki na runnerze (DW-410).
owner: epic-bramka-i-ci (Epic Lead decyduje po odbiorze U1)
status: open
Update 2026-12-03 (auto), Winston (architektura po epic-bramka-i-ci), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): decyzja w AD-20 zapadła („Zmiany CI po pierwszym biegu na GitHubie”): pełny bieg bramki ma każda głowa pushu na `master` i każda głowa PR. `ci.yml` dostaje `push` tylko na `master` plus `pull_request` oraz `concurrency` z grupą `ci-${{ github.event_name == 'pull_request' && github.ref || github.sha }}` i `cancel-in-progress: true`; test workflowu dopuszcza tylko to wyrażenie. `release.yml` nigdy nie dostaje `concurrency` z anulowaniem. Kiedy ticket biegnie, decyduje Epic Lead po U1; ticket nie potrzebuje nowej decyzji architektury. Status i właściciel bez zmian.

### DW-418: Stare pliki ze starego biegu mogą wejść do liczenia bramki: czyszczenie folderów TRX i self-testów biegnie z `ErrorActionPreference = Continue`, a `Get-TrxCounts` czyta TRX rekursywnie.
origin: retro epic-bramka-i-ci, D10 i A7, 2026-12-03 (auto), Sofia; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/run-gates.ps1:197`, `:581-582`
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/epic-bramka-i-ci-retrospective.md`, D10, A7
severity: low (zablokowany plik zdarza się rzadko; na czystym runnerze nie ma starych plików)
reason: Zablokowany plik ze starego biegu zostaje po czyszczeniu i jest liczony; stary `check-netflix-pause-*.out.txt` spełnia strażnika DW-217. Możliwa poprawka: czyszczenie z `-ErrorAction Stop` (porażka kroku, gdy nie da się wyczyścić) albo świeży podfolder na bieg, z którego `Get-TrxCounts` czyta tylko ten folder.
owner: epic-bramka-i-ci (Epic Lead decyduje; epiki 3 i 4 dopiszą kroki do bramki)
status: done
Update 2026-12-03 (auto), Winston (architektura po epic-bramka-i-ci), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): AD-20 („Folder `-LogDir`”) wybiera jedną poprawkę: liczby i inwentarz pochodzą tylko z plików tego biegu; skrypt jest właścicielem całego folderu `-LogDir` i pod mutexem usuwa go na starcie, tylko folder ze swoim plikiem znacznika (seed: `.gate-logdir`); gdy nie może, bieg to `FAIL gate-logdir` i żaden krok nie biegnie. Inwentarz leży w `<LogDir>\inventory\`, a na runnerze `-LogDir` to `$env:RUNNER_TEMP\mediastation-gate\<ref>` (DW-416). Dziś skrypt tego nie robi. Ticket epic-mapa-pokrycia albo wcześniejszy robi to przed pierwszym nowym plikiem inwentarza. Status i właściciel bez zmian.
Update 2026-12-03 (auto), Dev 3.1 (epic-mapa-pokrycia), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): zamknięte. `tools/run-gates.ps1` jest właścicielem folderu `-LogDir`: `Initialize-GateLogDir` pod mutexem usuwa folder ze znacznikiem `.gate-logdir`, tworzy folder i znacznik na nowo; folder niepusty bez znacznika, plik zajęty, folder nieczytelny albo ścieżka-plik dają `FAIL gate-logdir` i żaden krok nie biegnie. Poprawka: commit `3add0b81028670137e10c3cbffb761b06fe54369`, łatki po przeglądzie `e72b39beaac44eaa2fc94976ce2a9a5cbdc0ab02`. Dowód na `e72b39b`: `run-gates.ps1 -SelfTest` w 5.1 i w pwsh 7 oba `SELFTEST PASS (29 cases)` (przypadki `logdir-stale`, `logdir-empty`, `logdir-foreign`, `logdir-locked`, `logdir-file`, `logdir-mutex`), `dotnet test --filter "Category!=Desktop"` total 5910, failed 0, skipped 0, bramka `-Ref 3.1` `GATE PASS` z `DOTNET passed=5910 failed=0 skipped=0`.
Update 2026-12-03 (auto), Review 3.1 (niezależny przegląd), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): commit `e624eb34296f7692ea883a90679f025af1926503` zmienia jedno: folder ze znacznikiem nie jest usuwany w całości; skrypt usuwa jego zawartość poza znacznikiem, a folder i znacznik zostają (powłoka z bieżącym folderem `-LogDir` i folder w stanie „delete pending” nie dają już `FAIL`). Nowy przypadek `logdir-unreadable`; self-test ma 30 przypadków. Status bez zmian (`done`). Odroczone z przeglądu: DW-421, DW-422, DW-423.

### DW-419: Lista `-NoDesktop` w `check-checks-module.ps1` jest sprawdzona tylko częściowo: przypadek `nodesktop-cases-named` sprawdza, że nazwa ma wywołanie `Report -Name`, nie że wywołanie leży w gałęzi `-not $NoDesktop`.
origin: retro epic-bramka-i-ci, D11 i A7, 2026-12-03 (auto), Sofia; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/check-checks-module.ps1:170-174`
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/epic-bramka-i-ci-retrospective.md`, D11, A7
severity: low
reason: Nowy przypadek pulpitu spoza listy pobiegnie pod `-NoDesktop` i w bramce może otworzyć okno. Możliwa poprawka: przypadek `nodesktop-cases-named` czyta AST i wymaga, żeby wywołanie `Report -Name <nazwa z listy>` leżało w gałęzi `-not $NoDesktop`.
owner: epic-bramka-i-ci (Epic Lead decyduje; powiązane z AD-20 o zakresie `-NoDesktop`, Above the epic)
status: done
Update 2026-12-03 (auto), Winston (architektura po epic-bramka-i-ci), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): decyzja o zakresie `-NoDesktop` zapadła w AD-20 i w ADR `tools/adr-gate-nodesktop-skips-headless-edge-cases.md`: przełącznik pomija przypadki pulpitu (okno, zrzut; lista `$desktopCases`), a 7 przypadków Edge headless (nazwane w AD-20) stoi na osobnej liście odroczonej do poprawki DW-409 w epic-kontrakt-strony-headless (seed: `$deferredEdgeCases`, linie `SKIP <przypadek>: deferred DW-409` i `DEFERRED excluded=<n>`). Listy dzieli pierwszy ticket, który dotyka którejkolwiek z nich, najpóźniej epic-mapa-pokrycia; test mapy czyta tylko `$desktopCases`. AD-20 wymaga, żeby każde wywołanie przypadku z obu list leżało w gałęzi, którą `-NoDesktop` omija; poprawka testu `nodesktop-cases-named` z tego wpisu wykonuje tę regułę dla obu list. Status i właściciel bez zmian.
Update 2026-12-05 (auto), Dev 3.21 (epic-mapa-pokrycia), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): zamknięte. `tools/check-checks-module.ps1` ma dwie listy. `$desktopCases` ma 8 przypadków pulpitu. `$deferredEdgeCases` ma 7 przypadków Edge headless, odroczonych do DW-409. Pod `-NoDesktop` check drukuje dwie linie końcowe: `NODESKTOP excluded=8` i `DEFERRED excluded=7`. Przypadek `nodesktop-cases-named` zastąpiły dwa przypadki. `nodesktop-cases-in-branch` uruchamia regułę AST `Get-NoDesktopBranchProblems` na własnym pliku. `nodesktop-branch-rule` uruchamia tę samą regułę na 13 krótkich źródłach z oczekiwaną liczbą problemów. Reguła wymaga trzech rzeczy. Każda lista jest literałem `@(...)` zadeklarowanym raz na najwyższym poziomie. Każda nazwa ma wywołanie `Report -Name`. Każde takie wywołanie leży w gałęzi, którą `-NoDesktop` omija (`-not $NoDesktop`, `elseif` albo `else` po `if ($NoDesktop)`). W bramce brak linii `DEFERRED` to FAIL kroku, nie 0. Linia `CHECKS` ma pole `deferred=<n>`, a `desktopExcluded` liczy tylko pulpit. Test mapy czyta `$desktopCases` z AST i wymaga pozycji `desktop:check-checks-module#<przypadek>` w obie strony. Mapa ma 8 nowych pozycji `live-only`. Przypadki Edge nie mają pozycji. Potykacz w `RunGatesScriptTests` wymaga pustej listy odroczonej, gdy krok `npm-test-edge` jest w tabeli bramki. Poprawka: commity `f81c794ad2e5eaaf6322b8c8dffc95f4e2998188` (zmiana) i `05108cbdb2f83be1e02b994c26c9553741326650` (poprawki z przeglądu). Plan: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/tickets/story-podzia-list-nodesktop-w-check-checks-module-i-pozycje-deskto-plan.md`.

### DW-420: 21 miejsc w `MoonlightHostTests.cs` ma kształt wyścigu DW-405/DW-414: `AdvanceUntil` albo `AdvanceFor` zaraz po `Stop` lub `CloseApp`, bez `WaitLog("moonlightQuit")`.
origin: ticket 2.13 (epic-bramka-i-ci), grep kształtu planu, 2026-12-03 (auto), Dev 2.13; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tests/MediaStation.Core.Tests/MoonlightHostTests.cs`, linie (druga linia każdej pary to wywołanie `Advance*`): 400-401, 459-460, 479-480, 508-509, 531-532, 584-585, 620-621, 645-646, 680-681, 705-706, 738-739, 801-802, 827-828, 846-847, 886-887, 914-915, 930-931, 953-954, 986-987, 1005-1006, 1070-1071
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/tickets/story-moonlightquitlooptests-czekaja-na-wpis-quit-wyscig-dw-405-plan.md` (Code Map, wynik `grep`); DW-405, DW-414
severity: low (poprawka `2e3024d` objęła tylko test z linii 768; 8 z 21 miejsc leży w testach z asercją czasu od `Stop`: linie 464, 488, 513, 591, 710, 810, 832-833, 896; reszta nie mierzy czasu od `Stop`)
reason: Komenda: `rg -n -U '(new CloseApp|Port\.Stop)\([^\n]*\n(\s*[^\n]*WaitForState[^\n]*\n)?\s*(await )?(fixture|rig)\.Advance(Until|For)' tests/MediaStation.Core.Tests --glob '*Moonlight*.cs'`: 4 trafienia w `MoonlightQuitLoopTests.cs` (naprawione w tym tickecie), 21 w `MoonlightHostTests.cs`, 0 w innych klasach Moonlight. Plik `MoonlightHostTests.cs` należy do ticketu 2.15, więc ticket 2.13 go nie edytuje. Zakres: miejsca z asercją czasu (lista w severity) czekają na `rig.WaitLog("moonlightQuit")` przed `AdvanceUntil` lub `AdvanceFor`, jak w `2e3024d`, bez luzowania asercji; pozostałe tylko po sprawdzeniu, że zależą od zegara. Dowód: klasa 5 z 5 i pełna bramka `GATE PASS`.
owner: epic-bramka-i-ci (ticket 2.15 zmienia ten plik; Epic Lead dołącza zakres do 2.15 albo robi osobny ticket)
status: done 2026-12-04
Update 2026-12-04 (auto), Dev backlog-32, ran on ALDER (B760 Pro RS/D4, Windows 11 Home): zamknięte tickiem backlog-32 (MED-88). Przyczyna czerwieni na CI (bieg 47373998021, commit `0775b4157f0b14b1f5088de8ee7b295b7246d2d0`): `Rig.AdvanceUntil` kończył pętlę limitem 10 s czasu zegarowego, a krok trwa około 16 ms (40 s testowych to około 6,4 s zegarowo na ALDER), więc na wolnym runnerze limit mijał przed warunkiem (`The condition did not hold`). Poprawka (tylko test, commit `29915b8313642de93a716e224de2fc07254bdb52`, `MoonlightHostTests.cs`): `Rig.AdvanceUntil(done, limit)` kończy się limitem czasu testowego (domyślnie `Rig.AdvanceLimit` 2 min, `AdvanceFor` przekazuje swój odcinek) i nie czyta zegara; nowy seam `Rig.WallClock` dla `WaitLog`, `WaitPosted`, `WaitCompleted`; siedem testów z asercją górnej granicy czasu od `Stop` czeka na `WaitLog("moonlightQuit")` (kształt DW-405). Wszystkie 22 miejsca wołają poprawiony pomocnik. Dowód: test `AdvanceFor_moves_the_fake_clock_whatever_the_speed_of_the_machine` czerwony na kodzie z samym seamem (`The condition did not hold`), zielony po poprawce; `AdvanceUntil_fails_with_an_assertion_after_its_fake_time_limit` przypina koniec pętli; klasa 127 z 127 zielona bez obciążenia i 3 razy pod 20 procesami `while ($true) { }`. Pozostałe pomocniki z tym limitem zegarowym w innych klasach: DW-434.

### DW-434: Osobne pomocniki przesuwania sztucznego zegara w innych klasach testów mają ten sam limit zegarowy co dawny `Rig.AdvanceUntil` z DW-420.
origin: ticket backlog-32 (MED-88), poza zakresem AC4, 2026-12-04 (auto), Dev backlog-32; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tests/MediaStation.Core.Tests`: `MoonlightQuitLoopTests.cs` (`Fixture.AdvanceUntil`, 20 s zegarowych, `Thread.Sleep(5)`), `MoonlightFailedStartLoopTests.cs`, `MoonlightAppModeLoopTests.cs`, `NativeAppHostTests.cs`, `NativeAppLoopTests.cs`, `BrowserHostTests.Cdp.cs`, `.DocumentReload.cs`, `.ForeignDocument.cs`, `.Reconnect.cs`, `.Smoke.cs`, `.Transport.cs`
source_spec: `_bmad-output/backlog/bug-testy-moonlighthosttests-bywaja-czerwone-na-runnerze-ci-plan.md` (Design Notes, komenda `rg`)
severity: low (żaden z tych testów nie był czerwony na CI; ten sam kształt co przyczyna DW-420, więc zapas czasu zależy od szybkości maszyny)
reason: Komenda: `rg -l -U 'deadline[^\n]*\n(?:[^\n]*\n){0,8}?[^\n]*Time\.Advance\(' tests/MediaStation.Core.Tests tests/MediaStation.App.Tests`. Każdy z tych plików ma własną pętlę z limitem `DateTime.UtcNow + <czas>` obok `Time.Advance(...)`. Ticket backlog-32 zmienia tylko wspólny `Rig` z `MoonlightHostTests` (AC4: bez zmian w innych klasach). Możliwa poprawka: limit czasu testowego (jak w `Rig.AdvanceUntil`) w każdej pętli albo jeden wspólny pomocnik zegara testowego.
owner: epic-luki-mapy
status: done 2026-12-11
Update 2026-12-11 (auto), Sofia (odświeżenie epic-luki-mapy), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): w zakresie ticketu 5.2 (MED-95), pierwszego w kolejności budowy. Status bez zmian aż do zbudowania.
Update 2026-12-11 (auto), Dev 5.2, ran on ALDER (B760 Pro RS/D4, Windows 11 Home): zamknięte tickiem 5.2 (MED-95), commit `4dbdaca5bd71701854297f4817edde5983b8d1d6`. Pomocniki przesuwania zegara w `MoonlightAppModeLoopTests`, `MoonlightQuitLoopTests` i `NativeAppHostTests` (nowy `Rig.AdvanceUntil(done, limit?)`, limit czasu sztucznego `Rig.AdvanceLimit` 1 min = 3 × najdłuższy budżet hosta natywnego 20 s) kończą się limitem czasu sztucznego przez `TestWait.AdvanceUntil`/`AdvanceUntilAsync`; `MoonlightFailedStartLoopTests` i `NativeAppLoopTests` (zegar staje przed limitem) używają `TestWait.AdvanceUntilLimit` z limitem zegara ściany 30 s. Pętle `deadline` w `BrowserHostTests.*` czekają na zegarze ściany na pracę wątków (strażnik 30 s w `TestWait`); pętle 40 kroków w `.Cdp.cs` i `.Restart.cs` czekają na sondę hosta przed krokiem zegara. Nowe testy ujemne: `TestWaitTests` i `NativeAppHostTests.AdvanceUntil_fails_with_an_assertion_after_its_fake_time_limit`. Dowód: klasy z DW-463 w 5 biegach pod 40 procesami pętli CPU (wszystkie kod 0, 1191 testów, 104-108 s); `dotnet test --filter "Category!=Desktop"` kod 0 (6387 testów); wynik bramki `tools/run-gates.ps1 -Ref 5.2` w `## Verification` planu ticketu 5.2.

### DW-421: Wytyczne Leadów nie znają `FAIL gate-logdir`: `fp-lead-core.toml` i `ticket-builds.md` nazywają `FAIL gate-mutex` jako could-not-run, a `FAIL gate-logdir` nie.
origin: ticket 3.1 (epic-mapa-pokrycia), niezależny przegląd, soczewka adversarial (2), 2026-12-03 (auto), Review 3.1; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `_bmad/custom/fp-lead-core.toml` (instrukcja bramki), `.agents/skills/fp-lead-core/references/ticket-builds.md`
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/tickets/story-bramka-jest-wascicielem-folderu-logdir-dw-418-plan.md`, `## Independent review`
severity: low (powód `FAIL gate-logdir` nazywa folder i mówi, co zrobić)
reason: `FAIL gate-logdir` to problem środowiska (obcy folder, plik zajęty), nie czerwony krok, i nie ma po nim linii `DOTNET` ani `CHECKS`. Bez wytycznej agent może wpisać fałszywy wpis DW albo zablokować merge. Na ALDER jest 17 starych folderów `<ref>-gate` bez znacznika, więc bieg z takim `-Ref` da ten FAIL (zamierzone, Design Notes planu). Możliwa poprawka: jedno zdanie w obu plikach: `FAIL gate-logdir` to could-not-run; użyj innego `-Ref` albo usuń stary folder bramki ręcznie. Brief przeglądu zabrania zmian w `fp-lead-core.toml`.
owner: epic-mapa-pokrycia (Epic Lead decyduje; zmiana w `_bmad/custom` i w skillu `fp`)
status: open

### DW-422: W Windows PowerShell 5.1 `Remove-Item -Recurse` może wejść w dowiązanie (junction, symlink) w folderze `-LogDir` i usunąć pliki celu.
origin: ticket 3.1 (epic-mapa-pokrycia), niezależny przegląd, soczewki edge-case-hunter (4) i adversarial (6), 2026-12-03 (auto), Review 3.1; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/run-gates.ps1`, `Initialize-GateLogDir`, pętla usuwania dzieci
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/tickets/story-bramka-jest-wascicielem-folderu-logdir-dw-418-plan.md`, `## Independent review`
severity: low (bramka nie tworzy dowiązań; dowiązanie musi wstawić ktoś ręcznie do folderu ze znacznikiem)
reason: Skutek byłby poza folderem bramki. Możliwa poprawka: dziecko z atrybutem `ReparsePoint` usuwać jako samo dowiązanie (`[System.IO.Directory]::Delete($path)` bez rekursji), a `-LogDir`, który sam jest dowiązaniem, odrzucać z `FAIL gate-logdir`; przypadek self-testu z junction.
owner: epic-mapa-pokrycia (Epic Lead decyduje)
status: open

### DW-423: Okno ponowień usuwania w `Initialize-GateLogDir` to około 1 s (3 próby co 500 ms); skan antywirusa świeżych plików TRX może trwać dłużej.
origin: ticket 3.1 (epic-mapa-pokrycia), niezależny przegląd, soczewka adversarial (16), 2026-12-03 (auto), Review 3.1; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/run-gates.ps1`, `Initialize-GateLogDir`
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/tickets/story-bramka-jest-wascicielem-folderu-logdir-dw-418-plan.md`, `## Independent review`
severity: low (nie zaobserwowano; wynik to `FAIL gate-logdir`, nie fałszywy `GATE PASS`)
reason: Bieg zaraz po innym biegu z tym samym `-LogDir` może dostać fałszywy `FAIL gate-logdir`. Możliwa poprawka: dłuższe okno (np. narastające przerwy do 5-10 s) w zmiennej skryptu, którą self-test może zmienić. Do zrobienia, gdy FAIL się pojawi.
owner: epic-mapa-pokrycia (Epic Lead decyduje)
status: open

### DW-424: `tools/check-update.ps1` ma stand-in tylko dla `releases/latest`, więc żaden live check nie biegnie na kanale `prerelease` (lista `releases?per_page=30`).
origin: backlog-31 (kanał aktualizacji `update.channel`), 2026-12-03 (auto), Dev backlog-31; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/check-update.ps1` (stand-in HTTP na pętli zwrotnej), `tools/samples/config/settings.json` (`update.channel`)
source_spec: `_bmad-output/backlog/story-kana-aktualizacji-release-albo-prerelease-w-settings-json-plan.md` (Design Notes, decyzje (auto) 2026-12-03); AD-17 („Kanał aktualizacji”)
severity: low
reason: Ticket backlog-31 dodał kanał `prerelease`: Updater czyta wtedy `releases?per_page=30` zamiast `releases/latest`. Skrypt `tools/check-update.ps1` jest poza granicami biletu, a live checki są wyłączone (`live_checks`), więc stand-in nadal obsługuje tylko `releases/latest` i żaden bieg A–R nie ustawia `update.channel`. Kanał `prerelease` ma dowód w testach jednostkowych i integracyjnych (`UpdateLogicTests`, `UpdaterTests`, atrapa transportu). Zakres poprawki: stand-in zwraca listę wydań pod `.../releases` (z `per_page`), a jeden bieg ustawia `"channel": "prerelease"` w `settings.json` i sprawdza `updateCheck` z `channel: "prerelease"` oraz ofertę prerelease wyższego niż bieżąca wersja.
owner: Backlog Lead
status: open

### DW-425: Test mapy `tools/test-coverage-map.ps1` nie sprawdza kodowania pliku `tools/coverage-map.json` (tylko ASCII, bez BOM), choć schemat to wymaga.
origin: 3.3 (test mapy jako ostatni krok bramki), 2026-12-04 (auto), Dev 3.3; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/test-coverage-map.ps1` (`Get-CoverageMapReport`, odczyt `ReadAllText`), `tools/coverage-map.schema.md` (zdanie o pliku JSON)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/tickets/story-tracer-test-mapy-jako-ostatni-wiersz-tabeli-krokow-bramki-plan.md` (przegląd, wiersz Triage Log)
severity: low
reason: `ReadAllText` zdejmuje BOM po cichu, więc mapa z BOM albo ze znakiem spoza ASCII przechodzi test mapy, a `JSON.parse` w Node (czytnik mapy z biletu 3.5) rzuci błąd na takim pliku. Dodanie sprawdzenia i przypadku do self-testu zmienia liczbę przypadków (plan i AC 3.3 mówią 30), więc zostaje na osobny bilet. Schemat ma przy tej regule zdanie „nie sprawdzane jeszcze”. Zakres poprawki: odczyt bajtów pliku, `FAIL map` dla BOM i dla bajtu powyżej 0x7F, dwa przypadki self-testu (BOM, znak spoza ASCII), zdanie w schemacie bez „nie sprawdzane jeszcze”.
owner: epic-mapa-pokrycia (Epic Lead decyduje; naturalny kandydat: bilet 3.5, który czyta mapę w Node)
status: done
Update 2026-12-04 (auto), Dev 3.5 (epic-mapa-pokrycia), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): zamknięte w commicie `ac412ca37627a5454fc31e676f58eaf0640e1a0a` (poprawka wzoru nazwy w `2fa88a003286f3e15305d17761219afefb01eacf`). `Get-CoverageMapReport` czyta bajty pliku mapy przed `ReadAllText`: BOM to `FAIL map: the file has a BOM`, bajt powyżej 0x7F to `FAIL map: the file is not ASCII ...`, reszta mapy jest sprawdzana dalej; dwa przypadki self-testu (`map-bom`, `map-non-ascii`; razem 76 przypadków); zdanie w `tools/coverage-map.schema.md` bez „nie sprawdzane jeszcze”.

### DW-426: Test xUnit self-testu mapy sprawdza tylko dolną granicę liczby przypadków, nie nazwy przypadków.
origin: 3.3 (test mapy jako ostatni krok bramki), 2026-12-04 (auto), Review 3.3; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs` (`MinimumCases`, test `The_self_test_of_the_map_test_exits_0_and_prints_SELFTEST_PASS`)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/tickets/story-tracer-test-mapy-jako-ostatni-wiersz-tabeli-krokow-bramki-plan.md` (`## Independent review`)
severity: low
reason: Test wymaga `SELFTEST PASS: <n> cases` z `n >= 58`. Gdy ktoś zastąpi przypadek ujemny trywialnym przypadkiem o innej nazwie, liczba zostaje i test przechodzi. AC 2 planu mówi o linii `PASS <case>` dla każdej nazwy macierzy. Lista nazw w C# powiela listę ze skryptu, więc to decyzja o koszcie utrzymania, nie poprawka przeglądu. Zakres poprawki: lista nazw przypadków w teście xUnit (albo plik z listą czytany przez skrypt i test) i asercja linii `PASS <case>` dla każdej nazwy.
owner: epic-mapa-pokrycia (Epic Lead decyduje)
status: open

### DW-427: Wynik parsowania checków w teście mapy zależy od edycji PowerShell, w której biegnie bramka.
origin: 3.3 (test mapy jako ostatni krok bramki), 2026-12-04 (auto), Review 3.3; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/test-coverage-map.ps1` (`Get-StepsDeclaration`, `Parser.ParseFile`), `tools/run-gates.ps1` (wiersz `coverage-map`, `Tool = 'shell'`)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/tickets/story-tracer-test-mapy-jako-ostatni-wiersz-tabeli-krokow-bramki-plan.md` (`## Independent review`)
severity: low
reason: Krok `coverage-map` biegnie w hoście bramki. Check ze składnią tylko z PowerShell 7 daje `FAIL <check>: the file has a syntax error` tylko w 5.1, więc ten sam commit ma inny werdykt bramki w pwsh i w 5.1. Dziś bramka biegnie w pwsh 7 (brief, merge checks), a checki biegną w obu edycjach. Zakres poprawki: zdanie w `.DESCRIPTION` i w schemacie, że werdykt kroku zależy od hosta bramki, albo bieg testu mapy w obu edycjach (dwa kroki, jak czyste checki).
owner: epic-mapa-pokrycia (Epic Lead decyduje)
status: open

### DW-428: Nic nie sprawdza, że linie `CASE SKIP` zgadzają się z `NODESKTOP excluded=<n>` i z gałęziami bez Edge i bez pwsh.
origin: 3.4 (`Write-CaseResult`), 2026-12-04 (auto), Review 3.4; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/check-checks-module.ps1` (pętla `CASE SKIP ...: -NoDesktop`, gałęzie `msedge.exe not found` i `port 9228 is busy`), `tools/check-run-entries.ps1` (gałąź `pwsh is not installed`)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/tickets/story-write-caseresult-jedna-linia-case-w-self-testach-i-czystych-plan.md` (`## Review Triage Log`)
severity: medium (przed zmianą też nic tego nie sprawdzało)
reason: Bramka czyta z `check-checks-module -NoDesktop` tylko ostatnią linię `NODESKTOP excluded=<n>`. Gdy ktoś usunie pętlę linii `CASE SKIP` albo zmieni filtr `fetch-interceptor-*`, bieg zostaje zielony, a inwentarz 3.5 gubi pominięte przypadki. Gałęzie bez Edge i bez pwsh nie mają żadnej asercji (maszyna ALDER ma oba). Nowy przypadek w `check-checks-module` zmieniłby liczby „po” z planu 3.4, a `run-gates.ps1` jest w Never tego ticketu.
owner: ticket 3.6 (liczenie pominięć): porównać liczbę linii `CASE SKIP` z `NODESKTOP excluded=<n>` i z `DEFERRED excluded=<n>`
status: done
Update 2026-12-04 (auto): zamknięty w ticketcie 3.6 (Dev 3.6, ran on ALDER). `tools/run-gates.ps1` porównuje w kroku `check-checks-module` (obie edycje) liczbę linii `CASE SKIP ...: -NoDesktop` z `NODESKTOP excluded=<n>` i liczbę linii z `deferred DW-409` z `DEFERRED excluded=<n>` (brak linii = 0); różnica to FAIL kroku (przypadki `nodesktop-count-mismatch`, `deferred-skip`). `SKIP` z innym powodem albo w innym checku (gałęzie `msedge.exe not found`, `port 9228 is busy`, `pwsh is not installed`) to FAIL kroku (`case-skip`). `WriteInventoryOfTheMap` w `CoverageMapTestScriptTests` zna `vitest`, `vitest-edge` i `node` (carry-over z 3.4). Commit: 0876f09f6e32c3be2c81012b00b1f7bde9149201 (kod bramki i testów); przegląd i poprawki dokumentacji w następnym commicie tego ticketu.

### DW-429: Self-test bramki nie ma przypadków dla części strażników inwentarza Vitest i `node --test` ani dla zakazanego pominięcia w `check-checks-module`.
origin: 3.6 (inwentarz Vitest i `node --test`, liczenie pominięć), 2026-12-04 (auto), Dev 3.6, review (Verification Gap, Blind Hunter); ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/run-gates.ps1` (`Get-VitestInventory`, `Get-NodeInventory`, `Get-RunnerRecords`, blok `$Step.Pure` w `Invoke-GateStep`, `-SelfTest`)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/tickets/story-inwentarz-vitest-i-node-test-oraz-liczenie-pominiec-kazdego-plan.md` (`## Review Triage Log`)
severity: low
reason: Macierz ticketu przypina 9 nowych przypadków i liczby `SELFTEST PASS (43 cases)` i `(86 cases)`, więc review nie dodał przypadków. Bez przypadku zostają: test Vitest ze statusem `failed` (liczba `failed=1`, rekord `FAIL`), plik testowy poza `web/`, raport JSON bez `testResults` albo nie-JSON, `<testcase>` bez `file`, `<failure>` i `<error>` w raporcie `node`, zagnieżdżone `<testsuite>`, nazwa powtórzona w raporcie (`rows=2`, PASS, FAIL i SKIP scalone), `CASE SKIP` z niedozwolonym powodem (`msedge.exe not found`) w samym `check-checks-module` i `CASE SKIP ...: -NoDesktop` w innym checku. Mutacja któregokolwiek z tych strażników nie zmienia wyniku self-testu. Prawdziwy bieg bramki (2452 nazwy Vitest przy 2453 testach, 44 testy `node`) potwierdza ścieżkę zieloną i jedną powtórzoną nazwę. Zakres poprawki: osobne przypadki w `run-gates.ps1 -SelfTest` i podniesienie `MinimumCases` w `RunGatesSelfTestTests`.
owner: epic-mapa-pokrycia (Epic Lead decyduje)
status: open

### DW-430: Prawdziwe wyjście obu reporterów (Vitest JSON, `node --test` JUnit) sprawdza tylko pełny bieg bramki, nie test automatyczny.
origin: 3.6 (inwentarz Vitest i `node --test`, liczenie pominięć), 2026-12-04 (auto), Dev 3.6, review (Verification Gap, Blind Hunter); ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/run-all-check-selftests.ps1` (argumenty `node --test`), `tools/run-gates.ps1` (wiersz `npm-test`, `Get-VitestInventory`, `Get-NodeInventory`)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/tickets/story-inwentarz-vitest-i-node-test-oraz-liczenie-pominiec-kazdego-plan.md` (`## Review Triage Log`)
severity: low
reason: Zaślepki self-testu bramki piszą raporty ręcznie w kształcie, który parser czyta. Zmiana flag reportera, nazwy pliku `node-test.junit.xml` albo wersji Node lub Vitest (pole `file`, `ancestorTitles`, `--outputFile.json`) nie zmieni zielonego self-testu i wyjdzie dopiero w pełnym biegu bramki jako `FAIL npm-test` (`no Vitest JSON report`) albo `FAIL selftests` (`no node --test report`). Błąd jest głośny, nie cichy. Zakres poprawki: test xUnit, który uruchamia `run-all-check-selftests.ps1 -ToolsDir <folder tymczasowy z jednym checkiem z [switch]$SelfTest i jednym *.test.mjs> -OutputDir <folder>` i czyta `node-test.junit.xml`, oraz przypadek bramki z zapisanym prawdziwym raportem Vitest JSON.
owner: epic-mapa-pokrycia (Epic Lead decyduje)
status: open

### DW-431: Żywa ścieżka checku bez szwu `-Io` (od 3.7: trzy checki browserhosta) nie ma biegu na fałszywych faktach dla linii `STEP` w ścieżkach `PASS`, `FAIL`, `run aborted` i `lock`.
origin: 3.7 (kroki i mapa: check-browserhost-tracer, -cdp-reset i -reconnect), 2026-12-04 (auto), Dev 3.7; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/check-browserhost-tracer.ps1`, `tools/check-browserhost-reconnect.ps1`, `tools/check-browserhost-cdp-reset.ps1` (część żywa: `Write-StepResult`, `Write-MissingSteps`)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/tickets/story-kroki-i-mapa-check-browserhost-tracer-cdp-reset-i-reconnect-plan.md` (`## Design Notes`)
severity: low
reason: Bieg na fałszywych faktach (AD-22) to tu bieg checku jako dziecka, który kończy się przed jakimkolwiek działaniem na maszynie (brak exe, brak `page\runtime.js`, brak manifestu drivera, wolny port bez MediaStation). Self-test sprawdza więc tylko ścieżkę `could not run`: jedna linia `STEP <id> COULD-NOT-RUN` na krok, przed linią `VERDICT`. Ścieżki `PASS`, `FAIL` (krok przez `$problems`), `run aborted` (krok w toku `FAIL`, reszta `COULD-NOT-RUN`) i `lock` (zajęty `foreground.lock`: `STEP <id> COULD-NOT-RUN lock` w tracer i reconnect) biegną tylko w żywym biegu, który przy wyłączonych żywych checkach (`live_checks`) nie biegnie. Przypadek `lock` w self-teście kosztowałby 60-75 s na check i edycję (`Wait-ForegroundLock` czeka co 15 s do minimum `-LockWaitMinutes 1`), a ticket dopuszcza najwyżej ok. 15 s więcej dla kroku `selftests`. Szew `-Io` jak w `check-release-package` odrzucono: przebudowa żywej ścieżki z Win32, oknem i CDP to zmiana tego, co kroki robią, bez możliwości sprawdzenia. Pilnują: ledger `Write-StepResult` (druga linia kroku rzuca), `Write-MissingSteps` po `finally`, strażnik AST z 3.22 i przegląd. Dotyczy też checków 3.8-3.19 bez szwu. Zakres poprawki: szew w checku, gdy żywe checki wrócą, albo decyzja epiki, że to wystarcza.
owner: epic-zywy-bieg-raz-na-epike (decyzja Epic Leada 2026-12-05 (auto), retro epic-mapa-pokrycia E2: poza Boundaries tej epiki; bez ticketu tutaj)
status: open
Update 2026-12-05 (auto), Dev 3.22, ran on ALDER: test mapy (tryb ścisły) sprawdza na AST, że każdy krok z $Steps ma wywołanie Write-StepResult z literalnym id, że żywy check nie przypisuje $Steps drugi raz (także w funkcji) i nie używa Set-Variable, i że check z -SelfTest liczy linie STEP przez Get-StepLineProblems (sześć checków browserhosta dostało to w przypadku steps:; check-browserhost-e2e ma $transitions zamiast lokalnego $steps). Ścieżki PASS, FAIL, run aborted i lock żywej części nadal nie mają biegu na fałszywych faktach (koszt lock, brak szwu -Io). Commity 558c91aaa9714fd2e6a49f5c8d43f6427a081328 i 5f954db7a98c89d8f9bbfeab7f9df4c7a588937b.
Update 2026-12-12 (auto), Dev 5.7, ran on ALDER (B760 Pro RS/D4, Windows 11 Home): zakres obejmuje też odroczenie D3 planu 3.8 (ścieżki `run aborted` i `lock` czterech checków browserhosta: restart, errors, action, reload), ocenione tam `medium`; ticket 5.7 zostawia je tutaj (decyzja Ticket Leada 2026-12-12 (auto), DW-455), z severity `low` jak dotąd i z właścicielem tego wpisu (`epic-zywy-bieg-raz-na-epike`). Severity zostaje `low`, bo ten ticket nie zmienia żywej ścieżki żadnego checku, a poprawka (szew `-Io` w checku) wymaga żywych checków. Powód: ta sama przyczyna (brak szwu `-Io`) i koszt przypadku `lock` (60-75 s na check i edycję bramki); część `run aborted` potrzebuje prawdziwego exe (a `action` także sieci). Ścieżka could-not-run `action` i `reload` ma od 5.7 stałe przypadki (`check-checks-module`: `browserhost-action-could-not-run`, `browserhost-reload-could-not-run`). Status i severity bez zmian.

### DW-432: Żywy bieg uruchomi pięć checków browserhosta dwa razy: osobno i jako fazy check-browserhost-e2e.
origin: 3.9 (kroki i mapa: check-browserhost-e2e i -adopt), 2026-12-04 (auto), Plan 3.9; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/check-browserhost-e2e.ps1` (`Invoke-Phase`), `tools/coverage-map.json` (pozycje `check-browserhost-e2e#...`)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/tickets/story-kroki-i-mapa-check-browserhost-e2e-i-adopt-plan.md` (`## Design Notes`)
severity: low
reason: AD-22 każe uruchomić w żywym biegu każdy check z pozycją `live-only` albo `gap` i każdy najwyżej raz. Pozycje `check-browserhost-e2e` są `live-only`, a `e2e` uruchamia `tracer`, `reconnect`, `errors`, `adopt` i `restart` jako fazy (każda do 15 min), więc te pięć checków pobiegnie dwa razy: raz osobno i raz w fazie `e2e`. Decyzja (pominąć `e2e`, pominąć pięć checków albo inna) należy do skryptu żywego biegu, nie do epiki mapy.
owner: epic-zywy-bieg-raz-na-epike (skrypt żywego biegu)
status: open

### DW-433: Problem z bloku finally w check-browserhost-action, -errors, -reload i -restart daje kod 1 przy samych liniach STEP PASS.
origin: 3.10 (kroki i mapa: check-native-tracer, -shell-long-title i -foreground-report), 2026-12-04 (auto), Plan 3.10; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/check-browserhost-action.ps1`, `tools/check-browserhost-errors.ps1`, `tools/check-browserhost-reload.ps1`, `tools/check-browserhost-restart.ps1` (`Write-StepResult` w `try`, `$problems.Add` w `finally`)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/tickets/story-kroki-i-mapa-check-native-tracer-shell-long-title-i-foregrou-plan.md` (`## Design Notes`)
severity: low
reason: te cztery checki (3.7–3.8) wypisują linie kroków w `try`, a ich `finally` dodaje problemy (`cleanup: ...`, np. hash `page\runtime.js` w `restart`). Problem sprzątania daje tam kod 1 przy samych `STEP ... PASS`, a L7 czyta tylko linie `STEP`. `adopt` (3.9) ma na to krok `10`; `tracer`, `cdp-reset`, `reconnect` i `e2e` nie dodają problemów w `finally`. Zakres poprawki: problemy z `finally` dają `FAIL` ostatniego rozpoczętego kroku (wzór `Write-RunSteps` z 3.10, linie z faktów biegu po bloku `finally`) albo krok sprzątania z nagłówka (wzór kroku `10` z 3.9). Ticket 3.10 nie zmienia tych checków.
owner: epic-zywy-bieg-raz-na-epike (decyzja Epic Leada 2026-12-05 (auto), retro epic-mapa-pokrycia E2: poza Boundaries tej epiki; bez ticketu tutaj)
status: open
Update 2026-12-05 (auto), Dev 3.22, ran on ALDER: bez testu i bez poprawki. Test ścieżki finally wymaga działającej aplikacji (action i reload nie mają -SelfTest, errors i restart mają tylko bieg could not run), a poprawka zmienia wynik kroku (problem z finally dałby FAIL kroku zamiast PASS): kryterium PASS, Boundaries epic-mapa-pokrycia. Decyzja o poprawce: Epic Lead.

### DW-435: `check-moonlight-host.ps1` rzuca wyjątek przy braku `MediaStation.exe`: kod 1 bez linii `VERDICT` i bez linii `STEP`.
origin: 3.13 (kroki i mapa: check-moonlight-host i check-moonlight-return), 2026-12-04 (auto), Plan 3.13; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/check-moonlight-host.ps1` (`throw "MediaStation.exe not found ..."` przed `Wait-ForegroundLock`)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/tickets/story-kroki-i-mapa-check-moonlight-host-i-check-moonlight-return-plan.md` (`## Design Notes`)
severity: low
reason: DW-258 zmienił ten warunek na `VERDICT could not run` i kod 2 w `check-moonlight-return` i w checkach browserhosta, a `check-moonlight-host.ps1` nie jest na liście reguły `preconditions-could-not-run`. Brak publikacji czyta się tu jako FAIL, a żywy bieg (L7) nie dostaje żadnej linii `STEP` (`no-step-line`). Poprawka: `Stop-CouldNotRun` bez powodu, check na liście reguły, przypadek dziecka; zmienia kod wyjścia, więc nie w tickecie kroków.
owner: epic-zywy-bieg-raz-na-epike (decyzja Epic Leada 2026-12-05 (auto), retro epic-mapa-pokrycia E2: poza Boundaries tej epiki; bez ticketu tutaj)
status: open
Update 2026-12-05 (auto), Dev 3.22, ran on ALDER: bez poprawki. Poprawka zmienia kod wyjścia (exit 1 na VERDICT could not run, exit 2): Boundaries epic-mapa-pokrycia. Żywy bieg czyta brak linii kroku jako could-not-run z powodem no-step-line (AD-22), więc werdykt kroku nie jest zły; kod wyjścia jest dla człowieka.

### DW-436: `check-audio-tiles.ps1` ma dwa wykluczające się tryby: żywy bieg uruchomi go dwa razy albo zostawi kroki `K`, `D`, `T` albo kroki przełączeń jako `NOT-APPLICABLE`.
origin: 3.14 (kroki i mapa: check-audio-tiles), 2026-12-04 (auto), Plan 3.14; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/check-audio-tiles.ps1` (`-CrashRecovery`), `tools/coverage-map.json` (pozycje `check-audio-tiles#K`, `#D`, `#T` z `run` `tools/check-audio-tiles.ps1 -CrashRecovery`)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/tickets/story-kroki-i-mapa-check-audio-tiles-bez-excludedsteps-plan.md` (`## Design Notes`)
severity: low
reason: AD-22 każe uruchomić każdy check najwyżej raz na bieg, ze wszystkimi krokami. Ten check ma dwa tryby: przełączenia Netflix–Moonlight (bez parametru) i trzy awarie K, D, T (`-CrashRecovery`), a każdy bieg daje kroki drugiego trybu `NOT-APPLICABLE` bez powodu. Pozycje mają więc dwie wartości `run`. Decyzja (dwa biegi tego checku, połączenie wyników albo jeden tryb na bieg) należy do skryptu żywego biegu, nie do epiki mapy; zmiana checku na jeden bieg z oboma trybami zmienia to, co check robi (Boundaries epiki).
owner: epic-zywy-bieg-raz-na-epike (skrypt żywego biegu)
status: open
Update 2026-12-06 (auto), Winston (architektura po epic-mapa-pokrycia), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): AD-22 („Jeden bieg na wywołanie”) rozstrzyga regułę: to samo wywołanie `run` biegnie najwyżej raz na bieg, a check z kilkoma trybami biegnie raz na każdy tryb z mapy; skrypt ocenia pozycję tylko z linii `STEP` wywołań z jej `run`. Dwie wartości `run` tego checku są więc zgodne z AD-22. Zostaje praca skryptu żywego biegu; status i właściciel bez zmian.

### DW-437: `check-netflix-preflight.ps1` w żywym biegu: bez `-NonInteractive` czeka na `Read-Host`, a z nim krok `sound` jest `NOT-APPLICABLE needs-person`, kod wyjścia 1.
origin: 3.15 (kroki i mapa: check-netflix-preflight, -screens i -playback), 2026-12-05 (auto), Plan 3.15; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/check-netflix-preflight.ps1` (`Invoke-Preflight`, `-NonInteractive`, `-PlaybackConfirmed`), `tools/coverage-map.json` (pozycja `check-netflix-preflight#sound`)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/tickets/story-kroki-i-mapa-check-netflix-preflight-screens-i-playback-plan.md` (`## Design Notes`)
severity: low
reason: pozycja `run` to check, jak go uruchamia osoba (pyta o odtwarzanie). Skrypt żywego biegu nie ma osoby: musi dodać `-NonInteractive`, a wtedy krok `sound` daje `NOT-APPLICABLE needs-person` i check kończy się kodem 1 (powód „operator did not confirm” zostaje, bo zmiana kodu wyjścia zmienia to, co check sprawdza). AD-22 mówi, że skrypt czyta tylko linie `STEP`, a kod wyjścia jest dla człowieka; skrypt żywego biegu musi to uwzględnić.
owner: epic-zywy-bieg-raz-na-epike (skrypt żywego biegu)
status: open

### DW-439: Pole `excluded` mapy wyklucza cały numerowany krok `check-netflix-dpad`; podkrok i prefiks problemu (DW-373) nie mają pola w mapie.
origin: 3.16 (kroki i mapa: check-netflix-dpad), 2026-12-05 (auto), Plan 3.16; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/coverage-map.json`, `tools/coverage-map.schema.md` (pole `excluded`), `tools/check-netflix-dpad/verdict.ps1` (`Get-MapExclusions`, `Find-StepExclusion`)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/tickets/story-kroki-i-mapa-check-netflix-dpad-bez-excludedsteps-i-adaptacj-plan.md` (`## Design Notes`)
severity: low
reason: do 3.16 wpis listy mógł mieć podkrok (`13e`) i pole `problem` (prefiks, 13.15). Mapa ma jedną pozycję na krok `$Steps` i `excluded` bez prefiksu, więc znany czerwony problem kroku 14 (np. DW-156) wykluczy cały krok 14 (poza `watch-keys-r5:` i `watch-keys-next-late:`, których `Find-StepExclusion` nigdy nie wyklucza). Funkcje werdyktu to obsługują, brakuje źródła; pole prefiksu to zmiana schematu (architektura)
owner: epic-zywy-bieg-raz-na-epike (wynik `excluded` żywego biegu)
status: open

### DW-438: Krok `Check that the tag is on master or a release branch` sprawdza commit `$env:GITHUB_REF`, nie commit checkoutu (`HEAD`).
origin: ticket backlog-33, niezależny review, 2026-12-05 (auto); ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `.github/workflows/release.yml`, krok `Check that the tag is on master or a release branch` (`git merge-base --is-ancestor $env:GITHUB_REF $branch`)
source_spec: `_bmad-output/backlog/story-release-yml-tag-spoza-master-i-release-zatrzymuje-workflow-plan.md` (Design Notes, `## Independent review`)
severity: low (wymaga przesunięcia tagu przez `git push -f` w czasie między pushem a checkoutem albo ponownego biegu po przesunięciu tagu)
reason: Pakiet powstaje z commitu checkoutu, a krok sprawdza commit, na który wskazuje tag w chwili kroku. Po przesunięciu tagu te commity mogą być różne. Możliwa poprawka: `git merge-base --is-ancestor HEAD $branch` albo asercja `(git rev-parse "$env:GITHUB_REF^{commit}") -eq (git rev-parse HEAD)`; symulator wtedy robi checkout commitu tagu. Plan wybrał `GITHUB_REF` świadomie (Design Notes), więc zmiana to nowa decyzja.
owner: backlog (Backlog Lead decyduje, czy robi ticket)
status: open

### DW-440: Dwa wczesne wyjścia `check-osk-netflix.ps1` nie drukują linii `STEP`: bramka `-ForegroundApp` (kod 2) i brak pliku `check-netflix-dpad` (kod 1).
origin: 3.18 (kroki i mapa: check-osk-netflix), 2026-12-05 (auto), Plan 3.18; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/check-osk-netflix.ps1` (bramka `-ForegroundApp` przed `Import-Module`; pętla dot-source `helpers.ps1`, `page-expressions.ps1`, `exit 1`)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/tickets/story-kroki-i-mapa-check-osk-netflix-plan.md` (`## Design Notes`)
severity: low
reason: bramka stoi przed importem modułu (bez `Write-StepResult`), a przeniesienie importu zmienia kolejność instrukcji checku; brak pliku pomocnika to zepsuty checkout. Oba wyjścia nie są biegiem, ale AD-22 chce linii `STEP` w każdym wyjściu żywego checku. Ten sam kształt co wyjątki przed `try` (DW-431, DW-435).
owner: epic-zywy-bieg-raz-na-epike (decyzja Epic Leada 2026-12-05 (auto), retro epic-mapa-pokrycia E2: poza Boundaries tej epiki; bez ticketu tutaj)
status: open
Update 2026-12-05 (auto), Dev 3.22, ran on ALDER: bez poprawki, z tego samego powodu co DW-435 (zmiana kodu wyjścia albo wyjścia bramki -ForegroundApp, Boundaries epic-mapa-pokrycia). Kształt bramki -ForegroundApp (steps=[]) przypina już przypadek osk-entry-<powłoka>-web-foregroundapp-gate.

### DW-441: `check-home-s10.ps1` ma trzy wartości `run` w mapie: żywy bieg uruchomi go trzy razy albo zostawi kroki jako `NOT-APPLICABLE`.
origin: 3.19 (kroki i mapa: check-home-s10), 2026-12-05 (auto), Plan 3.19; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/check-home-s10.ps1` (`-InjectHome`, `-Restore`), `tools/coverage-map.json` (pozycje `check-home-s10#*`)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/tickets/story-kroki-i-mapa-check-home-s10-needsperson-plan.md` (`## Design Notes`)
severity: low
reason: AD-22 każe uruchomić każdy check najwyżej raz na bieg. Ten check ma trzy biegi: `-InjectHome` (`s10-shell-hung`, `s10-shell-top` bez człowieka; obce cele `NOT-APPLICABLE needs-person`), bez parametru (człowiek naciska Home po każdym sygnale; bez człowieka każde naciśnięcie czeka `-PressTimeoutSeconds` i daje FAIL `no action`) i `-Restore` (4 kroki `restore-*`). Skrypt żywego biegu musi wybrać `-InjectHome` i `-Restore` i nie może uruchomić biegu bez parametru bez człowieka; bieg z człowiekiem należy do L8. Ten sam kształt co DW-436.
owner: epic-zywy-bieg-raz-na-epike (skrypt żywego biegu)
status: open
Update 2026-12-06 (auto), Winston (architektura po epic-mapa-pokrycia), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): AD-22 („Jeden bieg na wywołanie”): skrypt uruchamia `-InjectHome` i `-Restore` raz każde; wywołania, którego wszystkie pozycje mają `needsPerson` (bieg bez parametru), nie uruchamia, bo należy do L8. Zostaje praca skryptu żywego biegu; status i właściciel bez zmian.

### DW-442: Czytnik klas `Desktop` testu mapy czyta tylko nagłówek typu najwyższego poziomu: lista może różnić się od listy platformy testów.
origin: 3.20 (pozycje desktop: i bijekcja w teście mapy), 2026-12-05 (auto), Plan 3.20; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/test-coverage-map.ps1` (`Get-DesktopClassNames`, `Get-DesktopClasses`), `tools/coverage-map.json` (pozycje `desktop:`)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/tickets/story-pozycje-desktop-dla-klas-desktop-i-bijekcja-w-tescie-mapy-plan.md` (`## Design Notes`)
severity: low
reason: Czytnik ma kontrakt strażnika (DW-407): nie widzi cechy na klasie zagnieżdżonej, cechy z klasy bazowej w innym pliku, cechy przez stałą albo `nameof`, cechy na metodzie, cechy na poziomie zestawu, atrybutu w `#if` i cechy przed atrybutem z `{` albo `;` w argumencie (np. `new[] { 1 }`: nagłówek urywa się za klamrą); klasa generyczna ma w TRX nazwę z `` `n ``. Wtedy test mapy nie żąda pozycji klasy, która w L5 biegnie, albo żąda pozycji złej nazwy. Dziś żaden przypadek nie występuje: 10 klas czytnika = 10 klas `dotnet-list-desktop` (3.20). Tańsze domknięcie: test mapy porównuje listę czytnika z klasami z `<LogDir>\dotnet-list-desktop.log`, gdy log jest, albo skrypt żywego biegu daje FAIL klasie z TRX biegu `Category=Desktop` bez pozycji `desktop:`.
owner: epic-zywy-bieg-raz-na-epike (skrypt żywego biegu, L5)
status: open

### DW-444: Żaden test nie uruchamia prawdziwego -Restore check-home-s10 do końca (NoHost i koniec kroków przypięte tylko tekstem źródła i fałszywymi faktami).
origin: 3.22 (strażnik L0), 2026-12-05 (auto), Plan 3.22; ran on ALDER (B760 Pro RS/D4, Windows 11 Home); zaległość z planu 3.19 (deferred, medium)
location: `tools/check-home-s10.ps1` (`Invoke-RestoreRun`, sprawdzenie procesu `MediaStation` ok. linii 1869, wywołanie `Write-HomeSteps` ok. 1907)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/tickets/story-straznik-l0-kazdy-zywy-check-ma-steps-mapa-ma-wszystkie-pozy-plan.md` (`## Design Notes`)
severity: medium
reason: przypadek dziecka `-Restore -Targets moonlight` z atrapą `-MediaStation` i `LOCALAPPDATA` w folderze tymczasowym dochodzi do `NoHost`, ale bieg przerywa się, gdy na maszynie działa proces `MediaStation` (UM760 w bramce); zmiana nazwy pola `Skipped` pokazałaby `restore-moonlight PASS` bez hosta Moonlight. Obejście wymaga szwu w checku (jak DW-431), a ten ticket nie zmienia `check-home-s10.ps1`.
owner: epic-zywy-bieg-raz-na-epike (decyzja Epic Leada 2026-12-05 (auto), retro epic-mapa-pokrycia E2: poza Boundaries tej epiki; bez ticketu tutaj)
status: open

### DW-443: Test `SuperviseStartInfoTests.Kill_ends_the_process_of_the_child_and_leaves_the_processes_under_it_alive` brał za wnuka pierwszy wiersz WMI, czyli `conhost.exe`, który kończy się razem z powłoką.
origin: ticket backlog-35, Dev, 2026-12-05 (auto); ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tests/MediaStation.App.Tests/SuperviseStartInfoTests.cs` (`FindChildOf`, zastąpione przez `ChildrenOf` i `PickChildNamed`)
source_spec: `_bmad-output/backlog/bug-test-kill-w-supervisestartinfotests-bywa-czerwony-na-runnerze-ci-plan.md` (Design Notes); epic-deploy-resilience, ticket 11.12 (AD-17); DW-344 (ten sam błąd, zapisany 2026-11-27)
severity: low (test środowiska; ten sam commit dawał raz zieloną, raz czerwoną bramkę `release`)
reason: Pod `cmd.exe` żyją zawsze dwa procesy: `conhost.exe` i `PING.EXE`. Pierwszy wiersz WMI to `conhost.exe` (40 z 40 pomiarów na ALDER). Gdy `Kill` przychodzi, zanim `cmd.exe` uruchomi `ping`, konsola nie ma podłączonych procesów, `conhost.exe` kończy się i `Process.GetProcessById` po `Kill` rzuca wyjątek. Pomiar na ALDER: stara logika, 20 biegów bez obciążenia 0 czerwonych; pod obciążeniem 2 × liczba rdzeni logicznych (40 procesów) 2 z 20 czerwone, a w 17 z 20 biegów pierwszy odczyt widział tylko `conhost.exe`. Dowód z CI: commit `dfeb442987e05f353208b00b47f2f64f1c64f8b4`, `ci.yml` (47514805056) zielony, `release` (47517111873) czerwony, `dotnet-test` 6161 z 6162 zielonych. `Kill` w `src/` działa zgodnie z projektem (`ping` żyje po `Kill`, 10 z 10). Poprawka (tylko test): wybór `PING.EXE` po nazwie obrazu w pętli z limitem 30 s, sprawdzenie, że żyje przed `Kill`, stan tego samego procesu przez trzymany uchwyt po `Kill`, `ping -n 600`, sprzątanie procesów w `finally`; czysty wybór ma `[Theory]` z wierszami w obu kolejnościach. Lista testów z tym samym wzorcem (pierwszy wiersz WMI jako wnuk): brak. `Win32ProcessIdentityTests.cs:25` sprawdza samo dziecko `cmd.exe`, `VersionFolderStoreTests.cs:325` i `SupervisorHandoffPlatformTests.cs:286` startują `PING.EXE` wprost, bez powłoki i bez wyboru po kolejności wierszy.
owner: backlog
status: done 2026-12-05
resolution: backlog-35

### DW-445: Strażnik konfiguracji (C#) nie widzi miejsc zależnych od konfiguracji spoza swojego kontraktu.
origin: 3.24 (strażnik L0 konfiguracji), 2026-12-05 (auto), Plan 3.24; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tests/MediaStation.Core.Tests/ConfigurationPlaceGuardTests.cs`
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/tickets/story-straznik-l0-miejsca-zalezne-od-konfiguracji-z-zamknietej-lis-plan.md` (`## Design Notes`)
severity: low
reason: Strażnik czyta tylko `src/**/*.cs` i symbole z czytanych plików projektów. Nie widzi symbolu z linii poleceń (`-p:DefineConstants=` w `tools/package.ps1` albo w workflowach), z `Directory.Build.*` nad repo ani z pakietów NuGet, kodu generowanego (`obj/`, generatory źródeł), odczytu konfiguracji w czasie biegu (`AssemblyConfigurationAttribute`, `DebuggableAttribute`) ani atrybutu pochodnego od `ConditionalAttribute` w innym pliku (pomocnik w innym pliku, jak DW-407). Dyrektywa w literale wieloliniowym albo komentarzu blokowym jest widziana poprawnie (lekser), ale `#if` w nietypowej formie, której regex dyrektywy nie zna (np. znak spoza `[ \t]` przed `#`), nie. Strażnik nie czyta też `#define` i `#undef` symboli zależnych od konfiguracji (to nie jest rodzaj z AD-20), kodu C# poza `src/` (`tests/`, `tools/`). Dziś żaden przypadek nie występuje.
owner: backlog
status: open
Update 2026-12-06 (auto), Winston (architektura po epic-mapa-pokrycia), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): AD-20 („Konfiguracja”): lista rodzajów nie rośnie dla tych form; to luki kontraktu strażnika w rodzajach z listy. Miejsce takiej formy, gdy powstanie, idzie przez architekturę jak każde nowe miejsce. Status i właściciel bez zmian.
Update 2026-12-06 (auto), Sofia: epic-mapa-pokrycia jest zbudowana, więc nowy właściciel to epic-kontrakt-strony-headless, bo jej ticket 4.19 (MED-105, DW-447) zmienia `ConfigurationPlaceGuardTests.cs`. Powód wyboru: ten sam plik, epika jeszcze niezbudowana; epic-luki-mapy nie dotyka strażnika. Osobnego ticketu nie ma; Epic Lead może domknąć mały przypadek przy 4.19 i zapisać to tutaj. Status bez zmian.
Update 2026-12-11 (auto), Sofia (retro epic-kontrakt-strony-headless, E2), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): epika epic-kontrakt-strony-headless jest zbudowana, a ticket 4.19 nie zamknął tego wpisu (zgodnie z jego opisem). Nowy właściciel to epic-luki-mapy (testy L0 i luki strażników). Status bez zmian.
Update 2026-12-11 (auto), Sofia (odświeżenie epic-luki-mapy), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): luka kontraktu strażnika L0, dziś bez przypadku; to nie jest test luki mapy (Boundaries epic-luki-mapy). Właściciel → `backlog`. Status bez zmian.

### DW-446: Strażnik konfiguracji (MSBuild) widzi tylko warunki i zbiór startowy pięciu właściwości.
origin: 3.24 (strażnik L0 konfiguracji), 2026-12-05 (auto), Plan 3.24; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tests/MediaStation.Core.Tests/ConfigurationPlaceGuardTests.cs`
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/tickets/story-straznik-l0-miejsca-zalezne-od-konfiguracji-z-zamknietej-lis-plan.md` (`## Design Notes`)
severity: low
reason: Inne właściwości SDK zależne od konfiguracji (np. `DebuggerSupport`, domyślne `Publish*`) i warunki w plikach importowanych spoza `src/`, `tests/`, `tools/` i korzenia repo nie są widziane. Przekazanie `$(Configuration)` poza warunkiem (`Properties="Configuration=$(Configuration)"` i `-c $(Configuration)` w `BuildWeb`, `MediaStation.App.csproj` 88 i 91) z założenia nie jest miejscem. Inne pliki w stylu MSBuild (`.proj`, `.pubxml`, `.slnx`) nie są czytane, a wywód jest szeroki z założenia: bezwarunkowe `<DefineConstants>$(DefineConstants);X</DefineConstants>` robi z `X` symbol zależny od konfiguracji (kierunek bezpieczny, może dać hałas na liście). Dziś żaden przypadek nie występuje.
owner: backlog
status: open
Update 2026-12-06 (auto), Winston (architektura po epic-mapa-pokrycia), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): AD-20 („Konfiguracja”): lista rodzajów nie rośnie dla tych form; to luki kontraktu strażnika (warunek MSBuild na właściwości zależnej od konfiguracji). Status i właściciel bez zmian.
Update 2026-12-06 (auto), Sofia: nowy właściciel to epic-kontrakt-strony-headless z tego samego powodu co DW-445 (ticket 4.19, MED-105, zmienia `ConfigurationPlaceGuardTests.cs`). Osobnego ticketu nie ma. Status bez zmian.
Update 2026-12-11 (auto), Sofia (retro epic-kontrakt-strony-headless, E2), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): epika epic-kontrakt-strony-headless jest zbudowana, a ticket 4.19 nie zamknął tego wpisu. Nowy właściciel to epic-luki-mapy. Status bez zmian.
Update 2026-12-11 (auto), Sofia (odświeżenie epic-luki-mapy), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): luka kontraktu strażnika L0, dziś bez przypadku; to nie jest test luki mapy (Boundaries epic-luki-mapy). Właściciel → `backlog`. Status bez zmian.

### DW-447: Strażnik konfiguracji (web) nie widzi zależności od trybu Vite poza `import.meta.env` i `process.env.NODE_ENV`.
origin: 3.24 (strażnik L0 konfiguracji), 2026-12-05 (auto), Plan 3.24; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tests/MediaStation.Core.Tests/ConfigurationPlaceGuardTests.cs`, `web/shell/vite.config.ts` (`devCsp`)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/tickets/story-straznik-l0-miejsca-zalezne-od-konfiguracji-z-zamknietej-lis-plan.md` (`## Design Notes`)
severity: low
reason: Nie są widziane: `import.meta['env']`, `const { env } = import.meta`, `import.meta.hot` (tylko dev server), `apply: 'serve'|'build'` wtyczki Vite, `mode`/`command` w funkcji konfiguracji, `define` w Vite albo esbuild, podmiana `%MODE%`/`%DEV%` w HTML, `process.env['NODE_ENV']`, `const { NODE_ENV } = process.env`, inne klucze `process.env`; pliki `.html` nie są czytane (fikstury to zrzuty obcych stron). Dziś występuje jeden przypadek: wtyczka `devCsp` (`apply: 'serve'`) daje dev serverowi inny CSP niż bundle. To różnica „źródło shella” z AD-20, ale poza rodzajami z jego listy; czy rodzaje rosną, decyduje architektura (Winston).
owner: backlog
status: open
Update 2026-12-06 (auto), Winston (architektura po epic-mapa-pokrycia), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): AD-20 („Konfiguracja”) rozstrzyga część architektury: lista rodzajów rośnie o siódmy, „tryb Vite w pliku konfiguracji Vite” (`apply: 'serve'|'build'`, `command` albo `mode` w funkcji konfiguracji, `import.meta.hot`), z jednym miejscem: wtyczka `devCsp` (`apply: 'serve'`, różnica „źródło shella”). Pozostałe formy z tego wpisu (`import.meta['env']`, destrukturyzacja, `process.env['NODE_ENV']`, `define`, `%MODE%` w HTML) to luki kontraktu strażnika w rodzajach z listy. Zostaje ticket: strażnik zna siódmy rodzaj i ma wpis `devCsp` na liście `ConfigurationPlaces`; status bez zmian, właściciel do decyzji Leada (epika z wpisu jest zbudowana).
Update 2026-12-06 (auto), Sofia: nowy właściciel to epic-kontrakt-strony-headless; ticket 4.19 (MED-105) dodaje siódmy rodzaj i wpis `devCsp` (opis w Update Winstona wyżej). Powód wyboru: ticket zmienia `web/shell/vite.config.ts` w kontekście shella, a epika buduje harness L3 i bundle shella. Ticket nie zamyka luk spoza siódmego rodzaju; one zostają w tym wpisie. Status bez zmian aż do zbudowania 4.19.
Update 2026-12-06 (auto), ticket 4.19, ran on ALDER (B760 Pro RS/D4, Windows 11 Home): strażnik zna siódmy rodzaj „tryb Vite” w plikach konfiguracji Vite (lista `ConfigurationPlaces` ma wpis `devCsp`, 9 wpisów; plan `_bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/tickets/story-straznik-konfiguracji-zna-siodmy-rodzaj-tryb-vite-w-pliku-ko-plan.md`). Zostają luki kontraktu: `import.meta['env']`, destrukturyzacja `import.meta`, `process.env['NODE_ENV']` i inne klucze, `define`, `%MODE%` w HTML, `import.meta.hot` poza plikiem konfiguracji Vite, `isPreview`/`isSsrBuild` z `ConfigEnv`, plik konfiguracji o innej nazwie (`--config`; także `vite.config.<nazwa>.ts`, bo nazwa pliku musi kończyć się na `.config`), wtyczka z `apply` albo `mode` w osobnym module, który importuje plik konfiguracji, oraz formy zapisu `apply`/`hot`, których regexy nie znają: klucz w cudzysłowie (`'apply': 'serve'`), skrót `{ apply }`, przypisanie `plugin.apply = 'build'`, `import.meta?.hot` i `import.meta['hot']`. Status bez zmian.
Update 2026-12-11 (auto), Sofia (retro epic-kontrakt-strony-headless, E2), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): ticket 4.19 zrobił część (siódmy rodzaj „tryb Vite” i wpis `devCsp`); luki kontraktu strażnika z jego Update zostają. Epika epic-kontrakt-strony-headless jest zbudowana, więc nowy właściciel pozostałej części to epic-luki-mapy. Status bez zmian.
Update 2026-12-11 (auto), Sofia (odświeżenie epic-luki-mapy), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): luka kontraktu strażnika L0, dziś bez przypadku; to nie jest test luki mapy (Boundaries epic-luki-mapy). Właściciel → `backlog`. Status bez zmian.
Update 2026-12-11 (auto), Winston (architektura po epic-kontrakt-strony-headless), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): `import.meta.hot` poza plikiem konfiguracji Vite nie potrzebuje nowej reguły. To rodzaj „tryb Vite” z AD-20 („Konfiguracja”): każde takie miejsce w kodzie `web/` dostaje wpis `ConfigurationPlaces` z powodem. Dziś `web/` (poza `node_modules` i `dist`) nie ma żadnego `import.meta.hot`. Luka strażnika (szuka go tylko w plikach konfiguracji Vite) zostaje w tym wpisie; lista rodzajów nie rośnie. Status i właściciel bez zmian.

### DW-448: Linia `DOTNET-SDK version=` w raporcie bramki nie ma testu limitu 1 min, odpowiedzi z jedną linią niebędącą wersją ani prawdziwej gałęzi bez zaślepki.
origin: 3.28 (raport bramki: wersja dotnet), 2026-12-05 (auto), Epic Lead (wpis zapisany przy scaleniu; plan 3.28 tylko go proponował); ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/run-gates.ps1` (odczyt `dotnet --version`), `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs`, `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs`
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/tickets/story-raport-bramki-wersja-dotnet-plan.md` (`## Design Notes`)
severity: low
reason: self-test bramki pokrywa zaślepkę wersji i błąd odczytu (`n/a`), ale nie limit 1 min na wywołaniu `dotnet --version`, nie odpowiedź z jedną linią, która nie jest wersją, i nie prawdziwą gałąź z podstawionym programem. Linia nie wpływa na kod wyjścia, więc skutek błędu to mylący raport, nie czerwona bramka.
owner: epic-zywy-bieg-raz-na-epike albo następna epika dotykająca `tools/run-gates.ps1` (Epic Lead nie buduje osobnego ticketu)
status: open

### DW-449: `check-osk-netflix.ps1` ma trzy scenariusze (`-Target`), a pozycje mapy mają jedno `run` bez parametrów.
origin: retro epic-mapa-pokrycia, 2026-12-05 (auto), Sofia (wpis z sekcji Action items; dawniej `DW-NEW-retro-1`); ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/check-osk-netflix.ps1`, `tools/coverage-map.json` (38 pozycji `check-osk-netflix#*`)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia-retrospective.md` (G5 (b); plan 3.18:51, :214)
severity: medium
reason: Check ma trzy scenariusze (`-Target web`, `-Target foreground`, `-Target foreground -ForegroundApp moonlight`), a wszystkie 38 pozycji mapy ma `run` bez parametrów. Żywy bieg z tej wartości nie dojdzie do scenariuszy `foreground` i `foreground -ForegroundApp moonlight`. Ten sam kształt co DW-436 i DW-441. Dotyka też AD-22 („każdy check biegnie najwyżej raz na bieg, ze wszystkimi krokami”).
owner: epic-zywy-bieg-raz-na-epike
status: open
Update 2026-12-06 (auto), Winston (architektura po epic-mapa-pokrycia), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): AD-22 („Jeden bieg na wywołanie”, pole `run`): każdy scenariusz `-Target` dostaje w mapie swoją wartość `run`; pozycja kroku wspólnego dla kilku scenariuszy dostaje listę wywołań (seed: tablica tekstów w `run`, zmiana schematu i testu mapy) i ma wynik najgorszy z nich. Zostaje zmiana mapy, schematu i skryptu żywego biegu; status i właściciel bez zmian.

### DW-450: Zatrzymanie z tekstem „not applicable” po porażce produktu daje kroki `NOT-APPLICABLE` bez powodu.
origin: retro epic-mapa-pokrycia, 2026-12-05 (auto), Sofia (wpis z sekcji Action items; dawniej `DW-NEW-retro-2`); ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/check-netflix-dpad/verdict.ps1:164-166`, `tools/check-netflix-dpad/steps-01-02-start-gate.ps1:59-60`, `check-netflix-playback.ps1:398`, `check-netflix-pause.ps1:2032`, `check-netflix-screens.ps1:367`, `check-osk-netflix.ps1:1498-1499`
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia-retrospective.md` (D2; plan 3.2:183-184; AD-22 (`architecture-mediastation.md:1232`))
severity: medium
reason: Każdy zatrzymany bieg z tekstem „not applicable” (no pageHello, no cdpConnected, no cards within Ns) daje kroki `NOT-APPLICABLE` bez powodu, a moduł przyjmuje pusty powód. Regresja shella, która zatrzyma stronę przed `pageHello`, da w żywym biegu `NOT-APPLICABLE`, nie FAIL. Zachowanie jest wierne staremu kodowi wyjścia 2. Żywy bieg musi rozstrzygnąć, czy `NOT-APPLICABLE` bez powodu jest zielone; znaczenie rozstrzyga AD-22 (Winston).
owner: epic-zywy-bieg-raz-na-epike
status: open
Update 2026-12-06 (auto), Winston (architektura po epic-mapa-pokrycia), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): AD-22 („Powód obowiązkowy”) rozstrzyga znaczenie: `NOT-APPLICABLE` bez powodu nie jest zielone. Skrypt żywego biegu daje takiej pozycji `fail` (seed powodu `no-reason`); zatrzymanie po porażce produktu to `FAIL` kroku, a nie „nie dotyczy”. Zostaje praca w checkach i w module przed pierwszym biegiem z `live_run = true`; status i właściciel bez zmian.

### DW-451: Wczesne wyjścia bez linii `STEP` poza DW-435 i DW-440.
origin: retro epic-mapa-pokrycia, 2026-12-05 (auto), Sofia (wpis z sekcji Action items; dawniej `DW-NEW-retro-3`); ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/check-netflix-dpad.ps1:365`, `:368`, `:375`; `tools/check-browserhost-e2e.ps1:138-147`; `tools/check-native-tracer.ps1:455`
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia-retrospective.md` (D4; AD-22 (`:1233`))
severity: low
reason: Brak lub błąd pliku podziału i zła mapa w `check-netflix-dpad` (`exit 1`), wyjątek przed krokiem w `check-browserhost-e2e` i wyjątek na najwyższym poziomie w `check-native-tracer` kończą bieg bez linii `STEP`. AD-22 ocenia to jako `could-not-run no-step-line`, więc Done when 4 nie jest złamane. Wpis zbiera te wyjścia razem z DW-433, DW-435 i DW-440.
owner: epic-zywy-bieg-raz-na-epike
status: open

### DW-452: Szew wyniku kroku, mapowanie tekstu zatrzymania na powód i porządek po biegu żyją w checkach, nie w module.
origin: retro epic-mapa-pokrycia, 2026-12-05 (auto), Sofia (wpis z sekcji Action items; dawniej `DW-NEW-retro-4`); ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/check-*.ps1`, `tools/MediaStation.Checks.psm1`; kopie reguły: `check-audio-tiles.ps1:450-451`, `check-netflix-dpad/verdict.ps1:165-166`, `check-osk-netflix.ps1:402-403`, `check-netflix-pause.ps1:900-907`, `check-netflix-playback.ps1:170-177`, `check-netflix-screens.ps1:474-481`, `check-smoke.ps1:746-747`
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia-retrospective.md` (D3, G3 (a)-(d))
severity: medium
reason: Szew „wynik kroku” ma 6 wzorów (3.10-3.19), `Write-MissingSteps` i `Stop-CouldNotRun` są skopiowane do 8 checków, regułę „tekst zatrzymania na powód `STEP`” ma 7 kopii (tylko 3 znają „limit was seen”), przerwany krok ma dwie oceny (3.10 `COULD-NOT-RUN`, 3.11-3.14 FAIL), a porządek po biegu ma trzy wzory. AD-22 chce powodów z zamkniętej listy w module. Poprawka to wspólny wzór w module (lekcja: pierwszy ticket powtarzanego wzoru daje go w module).
owner: epic-zywy-bieg-raz-na-epike
status: open
Update 2026-12-06 (auto), Winston (architektura po epic-mapa-pokrycia), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): AD-22 („Powód obowiązkowy”): `Write-StepResult` odrzuca pusty powód przy `NOT-APPLICABLE` i `COULD-NOT-RUN`, a tekst zatrzymania mapuje na powód jedna funkcja modułu (seed: `Get-StopReason`) w miejsce 7 kopii. Zostaje praca budowy; status i właściciel bez zmian.

### DW-453: Dwa czytniki AST `$Steps` i dwie reguły `excluded` się różnią; `excluded` i `needsPerson` przechodzą przy każdym statusie.
origin: retro epic-mapa-pokrycia, 2026-12-05 (auto), Sofia (wpis z sekcji Action items; dawniej `DW-NEW-retro-5`); ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/check-dpad-verdict.ps1:181-183`, `tools/test-coverage-map.ps1:174-175`, `:193-199`, `tools/check-netflix-dpad/verdict.ps1:127`
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia-retrospective.md` (D5)
severity: low
reason: `check-dpad-verdict` czyta tylko dokładny tekst `$Steps` w EndBlock, a test mapy czyta też `[string[]]$Steps`, `$script:Steps`, begin i process. `Get-MapExclusions` przyjmuje `excluded` tylko na numerowanym kroku, a schemat i test mapy na każdym. Pola `excluded` i `needsPerson` przechodzą przy każdym statusie (także `covered` i `desktop:`). Rozstrzyga ten sam wynik, który wprowadzi pierwsze `excluded` w mapie (DW-439).
owner: epic-zywy-bieg-raz-na-epike (wynik `excluded`)
status: open

### DW-454: `run-gates.ps1`: zdublowane pomocniki, nieaktualny komentarz `Invoke-EdgeStep` i nazwy przypadków `check-dpad-verdict` z liczbami.
origin: retro epic-mapa-pokrycia, 2026-12-05 (auto), Sofia (wpis z sekcji Action items; dawniej `DW-NEW-retro-6`); ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/run-gates.ps1:305-321`, `:364-386`, `:510-524`, `:964-966`, `:1353`; `tools/check-dpad-verdict.ps1:231`, `:237`; `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs:41-53`
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia-retrospective.md` (D7, D8, D9)
severity: low
reason: (a) `Get-NoDesktopCount` robi to samo co `Get-CountLine -Name NODESKTOP`, a grupowanie PASS/FAIL/SKIP w `Get-TrxCounts` powtarza `Get-RunnerRecords`. (b) `Invoke-EdgeStep` ma komentarz „L3 dodaje tu `npm run test:edge`”, a według epiki i AD-20 L3 to wiersz tabeli. (c) Nazwy przypadków `map-list (<n> entries: ...)` i `split-files (<n> files: ...)` zawierają liczbę i listę, a nazwa przypadku to id inwentarza, więc pierwsze `excluded` w mapie zmieni nazwę. L3 zmienia `run-gates.ps1`, więc to miejsce na sprzątanie.
owner: epic-kontrakt-strony-headless (L3 zmienia `run-gates.ps1`)
status: resolved
Update 2026-12-11 (auto), Sofia (retro epic-kontrakt-strony-headless, E2), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): zamknięte. Części (a) i (c) zrobił ticket 4.15 (Refactor sweep, merge `3cd26c4`); część (b) (komentarz `Invoke-EdgeStep`) zrobił ticket 4.8 (funkcja usunięta). Status: `resolved`.

### DW-455: Odroczenia `medium` tylko w front matter planów, bez wpisu DW.
origin: retro epic-mapa-pokrycia, 2026-12-05 (auto), Sofia (wpis z sekcji Action items; dawniej `DW-NEW-retro-7`); ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: plany 3.2, 3.8, 3.11, 3.14 (`tickets/story-*-plan.md`, front matter `deferred`)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia-retrospective.md` (P8; plany 3.2:18-25, 3.8:18-40, 3.11:19-32, 3.14:18-25)
severity: medium
reason: Cztery odroczenia nie mają wpisu DW i nikt ich nie zbierze: 3.2 (brak przypadków FAIL kroków 4-6 `check-release-package`, `-Pids`, `-Since`), 3.8 (dwie ścieżki bez testu), 3.11 (żywe okablowanie sprawdzone tylko skryptem AST spoza repo), 3.14 (okablowanie bez testu). Epika luk mapy decyduje, które z nich dostają test.
owner: epic-luki-mapy
status: closed
Update 2026-12-11 (auto), Sofia (odświeżenie epic-luki-mapy), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): w zakresie ticketu 5.7 (MED-100). Status bez zmian aż do zbudowania.
Update 2026-12-12 (auto), Dev 5.7, ran on ALDER (B760 Pro RS/D4, Windows 11 Home): zamknięte, `status: closed`. Wynik: [plan 5.7](../initiative-headless-tests/tickets/epic-luki-mapy/tickets/story-odroczenia-medium-z-planow-3-2-3-8-3-11-i-3-14-test-albo-wpi-plan.md), commit testów `514e42980e750d7f968570e95b43c81f6c10144c`. Decyzje: D1 (3.2) test (9 przypadków `steps: ...` self-testu `check-release-package`, 36 przypadków razem); D2 (3.8, could-not-run `action` i `reload`) test (`check-checks-module`: `browserhost-action-could-not-run`, `browserhost-reload-could-not-run`); D3 (3.8, `run aborted` i `lock`) zostaje w DW-431 z severity `low` (ta sama przyczyna, koszt przypadku `lock`, część `run aborted` żywa); D4 (3.11) test (`step-wiring`, `step-wiring-rule`); D5 (3.14) test (`audio-tiles-wiring`, `audio-tiles-wiring-rule`). Nowych wpisów DW brak.

### DW-463: Testy z wyczekiwaniem na zegarze ściany (`BrowserHostTests.Eventually` 10 s, `HostSessionRaceTests` 10 s i inne) wydłużają się 2-3 razy pod obciążeniem CPU z równoległych części self-testu bramki.
origin: ticket 3.30 (epic-mapa-pokrycia), re-drive po czerwonej bramce scalającej `3.30-merge`, 2026-12-05 (auto), Dev 3.30 #2; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tests/MediaStation.Core.Tests/BrowserHostTests.cs:165-177` (`Eventually`, limit `Wait` 10 s), `tests/MediaStation.Core.Tests/HostSessionRaceTests.cs:238-242` (limit 10 s w `WaitStopInProgress`), `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs` (`MaxParallelParts`)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/tickets/story-bramka-krotsza-rungatesselftesttests-w-czesciach-rownolegych-plan.md` (`## Plan Change Log`, re-drive 2026-12-05); DW-420, DW-434
severity: medium (poprawka 3.30 obniża obciążenie, ale nie usuwa zegara ściany z tych testów)
reason: W bramce scalającej `3.30-merge` jeden wiersz `BrowserHostTests.Bad_page_message_is_logged_as_rejected_and_the_session_continues` padł (`Warunek nie spełnił się w czasie.`, `BrowserHostTests.cs:172`, czekanie na 2 fakty po `Start`, 15,8 s). W bramkach scalających 3.27-3.29 (szeregowy self-test) najdłuższy zwykły test trwał około 6 s; w dwóch biegach z sześcioma częściami naraz: `HostSessionRaceTests.Start_during_the_stop...` 15-16 s (bez obciążenia 5,8 s), `MoonlightHostTests` do 19 s, `BrowserHostTests` do 15,8 s. Ten sam zestaw z trzema częściami naraz (`MaxParallelParts = 3`): `HostSessionRaceTests` 9-10 s, `MoonlightHostTests` 6,2 s (jak w 3.29), czerwieni brak. Test `BrowserHostTests` nadal czeka 10 s zegara ściany (`Eventually`); jego zachowanie pod innym obciążeniem (np. druga bramka biegnąca obok) zostało nieprzebadane. Zakres: zamienić zegar ściany w `BrowserHostTests.Eventually` i w `HostSessionRaceTests` na limit czasu testowego (jak `Rig.AdvanceUntil` w DW-420) albo podnieść limit; sprawdzić, które inne klasy używają `Eventually` z limitem krótszym niż 30 s (DW-434).
owner: epic-luki-mapy
status: done 2026-12-11
Update 2026-12-11 (auto), Sofia (odświeżenie epic-luki-mapy), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): w zakresie ticketu 5.2 (MED-95), pierwszego w kolejności budowy. Status bez zmian aż do zbudowania.
Update 2026-12-11 (auto), Dev 5.2, ran on ALDER (B760 Pro RS/D4, Windows 11 Home): zamknięte tickiem 5.2 (MED-95), commit `4dbdaca5bd71701854297f4817edde5983b8d1d6`. Nowy `tests/MediaStation.Core.Tests/TestWait.cs`: jedna stała strażnika zawieszenia 30 s (`HangGuard`) i wspólne pętle; `BrowserHostTests.Eventually` i `Wait`, `Rig` z `MoonlightHostTests` i `NativeAppHostTests` oraz `HostSessionRaceTests.WaitStopInProgress` używają jej (limit zegara ściany co najmniej 30 s, test ujemny w `TestWaitTests`). Dowód: klasy z DW-463 w 5 biegach pod 40 procesami pętli CPU (wszystkie kod 0, 1191 testów, 104-108 s); `dotnet test --filter "Category!=Desktop"` kod 0 (6387 testów); wynik bramki `tools/run-gates.ps1 -Ref 5.2` w `## Verification` planu ticketu 5.2. Inne klasy z krótszym limitem zostają w `DW-479`.

### DW-464: Sprzątanie harnessu L3 w najgorszym przypadku trwa dłużej niż `hookTimeout` 60 s, a lista procesów i `taskkill` blokują pętlę zdarzeń.
origin: niezależny przegląd ticketu 4.3 (epic-kontrakt-strony-headless), 2026-12-06 (auto), Review 4.3; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `web/page/edge/harness.ts` (`shutdown`, `edgeProcessesOf`, `killTree`), `web/vitest.edge.config.ts` (`testTimeout`, `hookTimeout`)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/tickets/story-tracer-harness-l3-startuje-edge-i-podaje-fixture-przez-fetch-plan.md` (`## Independent review`, uwagi A6, A7, E8; DW-464)
severity: low
reason: Limity kroków sprzątania sumują się (`Browser.close` 10 s, wyjście 10 s, `taskkill` i wyjście 10 s, lista procesów 15 s, jedno wywołanie PowerShell do 60 s, `rmSync` z ponowieniami) do więcej niż 60 s haka `afterEach`. `edgeProcessesOf` i `killTree` to `execFileSync`, więc jedno zawieszone wywołanie zatrzymuje pętlę zdarzeń i opóźnia czasomierze. Na ALDER sprzątanie trwa poniżej 1 s, a zbłąkany proces dodaje do 7,5 s (zabicie w połowie limitu listy). Zakres: jeden budżet czasu dla `close()` poniżej `hookTimeout` i asynchroniczne `execFile` z limitem równym czasowi do terminu.
owner: backlog
status: open
Update 2026-12-11 (auto), Sofia (retro epic-kontrakt-strony-headless, E2), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): żaden ticket epiki tego nie zrobił (`harness.ts` nadal używa `execFileSync` w `edgeProcessesOf` i `killTree`). Epika jest zbudowana; nowy właściciel to epic-luki-mapy (dodaje następne testy L3). Status bez zmian.
Update 2026-12-11 (auto), Sofia (odświeżenie epic-luki-mapy), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): to praca w harnessie L3, nie test luki mapy (Boundaries epic-luki-mapy), a epika nie dodaje testów L3. Właściciel → `backlog`. Status bez zmian.

### DW-465: Ścieżki błędów harnessu L3 bez testu: wywołanie bez odpowiedzi, błąd listy procesów w sprzątaniu, `Browser.close` bez wyjścia procesu.
origin: niezależny przegląd ticketu 4.3 (epic-kontrakt-strony-headless), 2026-12-06 (auto), Review 4.3; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `web/page/edge/harness.ts` (`track`/`settle` z `callLimit`, pętla listy procesów w `shutdown`, gałąź `killTree` po `Browser.close`), `web/page/edge/harness.edge.test.ts`
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/tickets/story-tracer-harness-l3-startuje-edge-i-podaje-fixture-przez-fetch-plan.md` (`## Independent review`, uwagi VG2, VG3, VG4; DW-465)
severity: low
reason: Prawdziwy Edge odpowiada na każde wywołanie, wychodzi po `Browser.close`, a `Get-CimInstance` działa, więc testy L3 nie wchodzą w te gałęzie. Usunięcie `callLimit` z wywołania śledzonego, `catch` wokół listy procesów albo awaryjnego `killTree` nie zmieni wyniku żadnego testu. Test potrzebuje szwu w harnessie (np. opcji `listProcesses` w `EdgeLaunchOptions` albo `track`/`settle` wydzielonych do testu L4 na atrapie `cdp`). Limit `Cdp.open` ma od przeglądu test L4 w `tools/cdp.test.mjs`.
owner: backlog
status: open
Update 2026-12-11 (auto), Sofia (retro epic-kontrakt-strony-headless, E2), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): żaden ticket epiki tego nie zrobił (szew w harnessie nie powstał). Epika jest zbudowana; nowy właściciel to epic-luki-mapy. Status bez zmian.
Update 2026-12-11 (auto), Sofia (odświeżenie epic-luki-mapy), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): to praca w harnessie L3, nie test luki mapy (Boundaries epic-luki-mapy), a epika nie dodaje testów L3. Właściciel → `backlog`. Status bez zmian.

### DW-466: `MoonlightAppModeLoopTests.A_swap_of_the_qt_and_sdl_windows_leaves_the_tile_in_foreground_and_the_shell_hidden` padł raz w bramce pod obciążeniem (`TimeoutException: Timed out waiting for the second window fact`), a osobno przechodzi.
origin: ticket 4.15 (epic-kontrakt-strony-headless), 2026-12-11 (auto), Dev 4.15; ran on ALDER (B760 Pro RS/D4, Windows 11 Home). Błąd zobaczył Dev 4.17 w bramce dev (bieg 1: `GATE FAIL`, 1165 s, na `8519da9`).
location: `tests/MediaStation.Core.Tests/MoonlightAppModeLoopTests.cs:62` (test), `:134-146` (`WaitFor`, limit zegara ściany 10 s), `:149-162` (`AdvanceUntil`, limit zegara ściany 20 s, krok sztucznego zegara 100 ms i `Thread.Sleep(5)`)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/tickets/story-l3-netflix-fakty-odtwarzania-z-modelu-odtwarzacza-pageplayba-plan.md` (`## Verification`, AC 4, bieg 1; `## Review Triage Log`, uwaga blind 9); DW-434, DW-463
severity: medium (jedna czerwień bramki scalającej zatrzymuje scalenie ticketu, który nie ma związku z tym testem; test sam jest poprawny)
reason: W bramce dev 4.17 test padł raz na `Timed out waiting for the second window fact`; ten sam kod i ta sama klasa osobno (`dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~MoonlightAppModeLoopTests&Category!=Desktop"`) dały kod 0 i 3 `passed`, a drugi bieg bramki był zielony. Test czeka na zdarzenia hosta na zegarze ściany (`WaitFor` 10 s), a `AdvanceUntil` przesuwa sztuczny zegar i czeka na zegarze ściany (20 s); pod obciążeniem bramki (równoległe części self-testu i kroki Node) czas ściany rośnie 2-3 razy (DW-463), więc zapas znika. To ten sam kształt co DW-434 (osobne pomocniki przesuwania zegara w `MoonlightAppModeLoopTests.cs` i innych klasach) i DW-463. Zakres poprawki: limit w czasie testowym (jak `Rig.AdvanceUntil` z DW-420) albo wyższy limit zegara ściany; bez zmiany kodu produktu. Ten wpis nie zmienia żadnego kodu.
owner: epic-luki-mapy
status: done 2026-12-11
Update 2026-12-11 (auto), Sofia (odświeżenie epic-luki-mapy), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): w zakresie ticketu 5.2 (MED-95), pierwszego w kolejności budowy. Status bez zmian aż do zbudowania.
Update 2026-12-11 (auto), Dev 5.2, ran on ALDER (B760 Pro RS/D4, Windows 11 Home): zamknięte tickiem 5.2 (MED-95), commit `4dbdaca5bd71701854297f4817edde5983b8d1d6`. `MoonlightAppModeLoopTests`: `Fixture.WaitFor` kończy się strażnikiem 30 s (`TestWait.Until`), `Fixture.AdvanceUntil` limitem 2 min czasu sztucznego (`MoonlightHostTests.Rig.AdvanceLimit`), nie 10 s i 20 s zegara ściany. Nazwa testu bez zmian. Dowód: klasy z DW-463 w 5 biegach pod 40 procesami pętli CPU (wszystkie kod 0, 1191 testów, 104-108 s); `dotnet test --filter "Category!=Desktop"` kod 0 (6387 testów); wynik bramki `tools/run-gates.ps1 -Ref 5.2` w `## Verification` planu ticketu 5.2.

### DW-467: `Start-FetchInterceptor` wybiera cel przez `Select-CdpPageTarget` (`about:blank` pierwsze), a nie „dokładnie jedna strona albo błąd”.
origin: retro epic-kontrakt-strony-headless, 2026-12-11 (auto), Sofia (wpis z sekcji Action items; dawniej `DW-NEW-retro-kontrakt-1`); ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/MediaStation.Checks.psm1:1228-1236`; żywe checki `tools/check-hotfix-driver.ps1`, `tools/check-smoke.ps1`, `tools/check-supervise.ps1`, `tools/check-browserhost-adopt.ps1`
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless-retrospective.md` (D2)
severity: medium
reason: Przed epiką funkcja rzucała błąd „no single page target”, gdy stron było więcej niż jedna; dziś `Select-CdpPageTarget` bierze `about:blank`, a potem pierwszą stronę spoza `edge://` (commit `815b82a`, plan 4.6:78). Gdy żywy Edge ma stronę serwisu i kartę `about:blank`, interceptor trzyma żądania złej karty. Żaden bieg tego nie sprawdził (żywe checki wyłączone). Pierwszy żywy bieg sprawdza wybór celu.
owner: epic-zywy-bieg-raz-na-epike
status: open

### DW-468: Stary filtr DW-409 (`type=page` bez `devtools://`) zostaje w siedmiu narzędziach i w `Start-CheckBrowser`, choć DW-409 ma `resolved`.
origin: retro epic-kontrakt-strony-headless, 2026-12-11 (auto), Sofia (wpis z sekcji Action items; dawniej `DW-NEW-retro-kontrakt-2`); ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/netflix-probe-common.mjs:256`, `tools/netflix-dump-screens.mjs:62`, `tools/check-browserhost-action.ps1:206`, `tools/check-browserhost-adopt.ps1:320`, `tools/check-browserhost-cdp-reset.ps1:257`, `tools/check-browserhost-reconnect.ps1:128`, `tools/check-browserhost-reload.ps1:194`, `tools/MediaStation.Checks.psm1:1169`
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless-retrospective.md` (D3)
severity: medium
reason: `tools/cdp.mjs:51` nazywa `selectPageTarget` „jedną regułą narzędzi”, a osiem miejsc ma starą regułę. Na Edge 158 stary filtr daje czerwień (DW-409). Zakres: migracja miejsc na wspólną regułę razem z migracją DW-404 (sondy pierwsze, bo zbuduje je następna epika; checki z listy DW-404).
owner: epic-nocna-sonda-dryfu (sondy); checki z migracją DW-404
status: open

### DW-469: Tryb `account-read` to lista zakazów z wykryciem po nawigacji; część poleceń CDP przechodzi, a `fetch()` bez nawigacji nie jest wykryty.
origin: retro epic-kontrakt-strony-headless, 2026-12-11 (auto), Sofia (wpis z sekcji Action items; dawniej `DW-NEW-retro-kontrakt-3`); ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/cdp.mjs:204-215`, `:258-267`
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless-retrospective.md` (D5, W4)
severity: medium
reason: Tryb blokuje tylko `Input.*`, `Page.disable`, `Target.createTarget` i `Page.navigate` spoza listy. `Runtime.evaluate`, `Runtime.callFunctionOn`, `Page.reload` i `Page.navigateToHistoryEntry` przechodzą. Naruszenie widać dopiero po nawigacji; `fetch()` z `Runtime.evaluate` nie nawiguje, więc go nie widać. Dziś tryb nie ma odbiorcy; pierwszym będzie sonda nocna. Przed pierwszym użyciem w sondzie: lista dozwolonych poleceń albo zapis w AD-19 (decyzja Winstona, pytanie W4).
owner: epic-nocna-sonda-dryfu
status: open
Update 2026-12-11 (auto), Winston (architektura po epic-kontrakt-strony-headless, W4), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): AD-19 rozstrzyga pytanie W4: `account-read` dostaje listę dozwolonych poleceń w `tools/cdp.mjs` (seed: `Page.enable`, `Page.navigate` na adresy z listy, `Page.captureScreenshot`, `DOM.getDocument`, `DOM.getOuterHTML`, `DOMSnapshot.captureSnapshot`, `Browser.getVersion`, `Browser.close`); `Runtime.evaluate`, `Runtime.callFunctionOn`, `Page.reload` i `Page.navigateToHistoryEntry` są poza listą. Wykrycie nawigacji po fakcie zostaje jako druga linia. Część architektury jest zamknięta; zostaje kod i test L4 przed pierwszym użyciem w sondzie albo w pomiarze ekranów. Status i właściciel bez zmian.

### DW-470: `fetch-interceptor-live-lets-another-origin-through`: górna granica `otherMs -lt 1000` na zegarze ściany w każdym biegu bramki.
origin: retro epic-kontrakt-strony-headless, 2026-12-11 (auto), Sofia (wpis z sekcji Action items; dawniej `DW-NEW-retro-kontrakt-4`); ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/check-checks-module.ps1:404-405`
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless-retrospective.md` (D6)
severity: low
reason: Logika jest sprzed epiki, ale ticket 4.7 wstawił ją do każdego biegu bramki, w obu edycjach PowerShella, także na runnerze GitHub. Wolny NXDOMAIN albo obciążenie da przypadkową czerwień (rodzina DW-463). Zakres: czekanie na zdarzenie albo szerszy limit.
owner: epic-luki-mapy
status: done 2026-12-11
Update 2026-12-11 (auto), Sofia (odświeżenie epic-luki-mapy), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): w zakresie ticketu 5.2 (MED-95), pierwszego w kolejności budowy. Status bez zmian aż do zbudowania.
Update 2026-12-11 (auto), Dev 5.2, ran on ALDER (B760 Pro RS/D4, Windows 11 Home): zamknięte tickiem 5.2 (MED-95), commit `4dbdaca5bd71701854297f4817edde5983b8d1d6`. Przypadek `fetch-interceptor-live-lets-another-origin-through` używa czystej reguły `Get-OtherOriginProblems` (odpowiedź nawigacji z `errorText`, brak rekordu holds innego originu) zamiast `$otherMs -lt 1000`; `otherMs` zostaje w szczegółach. Nowe przypadki czyste: `other-origin-rule-accepts-an-error-reply-and-no-record-of-the-origin` i `other-origin-rule-refuses-{a-held-request,a-continued-request,an-empty-error-text,no-answer,a-cdp-error}`. `tools/check-checks-module.ps1 -NoDesktop`: kod 0 w `powershell.exe` 5.1 i w `pwsh` 7.7.1, `CASE PASS` dla przypadku i dla nowych przypadków reguły (logi `%TEMP%\mediastation-briefs\5.2-dev-checks-ps51.log` i `5.2-dev-checks-pwsh.log`).

### DW-471: Luki skanu strażnika L0 (`BrowserAutomationGuardTests`): nie widzi części plików, poleceń i nowego klienta WebSocket po stronie Node.
origin: retro epic-kontrakt-strony-headless, 2026-12-11 (auto), Sofia (wpis z sekcji Action items; dawniej `DW-NEW-retro-kontrakt-5`); ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tests/MediaStation.Core.Tests/BrowserAutomationGuardTests.cs:437-444`, `:486`
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless-retrospective.md` (D11)
severity: low
reason: Skan importów obejmuje tylko `tools/**/*.mjs` i `web/**/*.ts` (oraz `*.csproj`, `package.json`). Nie widzi `.tsx`, `.js`, `.cjs`, `.mts`, `web/**/*.mjs`, poleceń instalacji w `.ps1`, folderów z kropką w korzeniu (`.github/workflows`) ani importu w szablonie tekstowym. Brak reguły na nowy klient WebSocket w Node (`tools/osk-overlay-probe/run.mjs` ma własny).
owner: backlog
status: open
Update 2026-12-11 (auto), Sofia (odświeżenie epic-luki-mapy), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): luka kontraktu strażnika L0, dziś bez przypadku; to nie jest test luki mapy (Boundaries epic-luki-mapy). Właściciel → `backlog`. Status bez zmian.

### DW-472: Kod L3 po sweepie 4.15: duplikaty pomocników, jedno domknięcie `launchEdge` na ok. 466 linii, czas wirtualny wstrzymany po `advancePageClock`, suity bez prefiksu `L3 <obszar>:`.
origin: retro epic-kontrakt-strony-headless, 2026-12-11 (auto), Sofia (wpis z sekcji Action items; dawniej `DW-NEW-retro-kontrakt-6`); ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `web/page/edge/harness.ts:295-761`, `web/page/edge/page-steps.ts:150-207`, `web/page/edge/netflix-detail.edge.test.ts:98`, `web/page/edge/netflix-errors.edge.test.ts:90-120`, `:174`, `web/page/edge/netflix-watch.edge.test.ts:123`, `web/page/edge/netflix-cases.ts:53-90`, `web/page/edge/netflix-playback.edge.test.ts:169`, `:247`
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless-retrospective.md` (D10, D12, A2-A4)
severity: low
reason: Duplikaty: `countClicks` 3 razy, `expectRing`, `key` i `ringWhenSet` w `netflix-errors.edge.test.ts` obok wersji w `netflix-cases.ts` (inna semantyka limitu), `newRoot` 8 razy, `start` 5 razy; odczyt `DevToolsActivePort` 3 razy, szukanie `msedge.exe` 4 razy, `screens.json` w 3 miejscach. `launchEdge` to jedno domknięcie (start procesu, plik portu, CDP, bramka `Fetch`, dzieci, binding, klawisze, fixture'y, Shell, sprzątanie). Po wyczerpaniu budżetu `advancePageClock` czas wirtualny zostaje wstrzymany, więc oczekiwania strony skończyłyby się tylko limitem CDP z mylącym komunikatem (dziś `login.html` ich nie woła). Suity odtwarzania nie mają prefiksu `L3 <obszar>:`, a jedna skanuje tekst repo.
owner: backlog
status: open
Update 2026-12-11 (auto), Sofia (odświeżenie epic-luki-mapy), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): to praca w harnessie L3, nie test luki mapy (Boundaries epic-luki-mapy), a epika nie dodaje testów L3. Właściciel → `backlog`. Status bez zmian.

### DW-473: Nie wiadomo, czy na prawdziwym serwisie pierścień może wejść na `add-to-my-list`, gdy `play-button` w modalu nie ma jeszcze szerokości.
origin: ticket 4.26, przegląd (step-04, intent-alignment), 2026-12-11 (auto); ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `web/page/runtime/focus.ts` (`isInView`, wejście pierścienia), `web/page/runtime/screen.ts:87-99`, `web/page/drivers/netflix/driver.ts:39` (`ACTIONS`)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/tickets/story-dwa-przypadki-l3-netflix-detail-sa-czerwone-na-alder-po-rest-plan.md`
severity: medium (unverified)
reason: Runtime uznaje element o szerokości 0 za niewidoczny, więc pierścień wchodzi na następną akcję i nie wraca na „Odtwórz”, gdy układ dojdzie bez zmiany DOM. W L3 dawał to arkusz fixture'u, który przychodził późno (usunięte w 4.26 w harnessie). Na serwisie OK dodałby wtedy tytuł do listy zamiast go włączyć. Rozstrzygnie obserwacja na żywym koncie (odbiór na UM760): otwarty modal i `/title/`, także na wolnym łączu, pierścień bez klawisza stoi na „Odtwórz”. Żywe checki są teraz wyłączone.
owner: odbiór użytkownika na UM760 (U6 retro epic-kontrakt-strony-headless)
status: open
Update 2026-12-11 (auto), Retro (domknięcie epic-kontrakt-strony-headless, C2), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): właściciel „Epic Lead (do przypisania)” → `epic-luki-mapy`. Obserwacja na żywym koncie należy do odbioru użytkownika na UM760 (U6 retro), dopóki żywe checki są wyłączone.
Update 2026-12-11 (auto), Sofia (odświeżenie epic-luki-mapy), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): obserwacja wymaga żywego konta, więc żaden ticket epic-luki-mapy jej nie zbuduje. Status bez zmian.

### DW-474: Test `A_closed_port_is_a_network_error` pada, gdy inny proces zajmie port przed konstruktorem testu.
origin: budowa 4.23, 2026-12-11 (auto), Ticket Lead; ran on ALDER (B760 Pro RS/D4)
location: `MediaStation.App.Tests.HttpUpdateTransportTests`
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/tickets/story-harness-l3-pokrycie-z-plikow-otwartych-i-zdjecie-metryk-po-o-plan.md` (Wynik dev)
severity: low
reason: Jeden czerwony wynik (`HttpListenerException` w konstruktorze, port zajęty) w `4.23-dev-test-4.log`; ten sam commit w bramce: 6377 passed. Test niestabilny.
owner: backlog
status: open

### DW-475: `openServiceProfile` w `tools/cdp.mjs` usuwa `__COMPAT_LAYER` z rozróżnieniem wielkości liter; reguła jest w trzech kopiach.
origin: ticket 4.25, niezależny przegląd (bmad-review: edge-case-hunter, adversarial), 2026-12-11 (auto); ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/cdp.mjs:404-405`, `web/page/edge/harness.ts:373`, `tools/check-checks-module.ps1` (`Start-HeadlessEdgeProcess`)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/tickets/story-headless-edge-w-testach-startuje-bez-compat-layer-plan.md`
severity: low
reason: `const env = { ...process.env }; delete env.__COMPAT_LAYER` nie usuwa nazwy w innej wielkości liter, a kopia zachowuje zapis nazwy (Windows ustawia ją wielkimi literami, więc dziś nie pada). Harness L3 i moduł checków mają własne kopie reguły bez względu na wielkość liter. Propozycja: jedna funkcja `envWithoutCompatLayer()` w `tools/cdp.mjs` dla `cdp.mjs` i harnessu. Ticket 4.25 wyłączył `tools/cdp.mjs` ze zmian.
owner: backlog
status: open

### DW-476: `Start-CheckBrowser` i `tools/check-shell-long-title.ps1` startują Edge z `__COMPAT_LAYER`.
origin: ticket 4.25, niezależny przegląd (bmad-review: adversarial), 2026-12-11 (auto); ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/MediaStation.Checks.psm1` (`Start-CheckBrowser`, ok. l.1158; używają go `tools/check-hotfix-driver.ps1` i `tools/check-supervise.ps1`), `tools/check-shell-long-title.ps1:277`
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/tickets/story-headless-edge-w-testach-startuje-bez-compat-layer-plan.md`
severity: medium
reason: Ticket 4.25 poprawił tylko launchery testów i bramki. Żywe checki (i `check-shell-long-title.ps1`, headless `Start-Process`) dalej przekazują zmienną, więc po włączeniu `live_checks` na ALDER z `__COMPAT_LAYER=DetectorsAppHealth` w powłoce padną z `Edge exited (code 0)`. Wpis „Known pitfalls” w `AGENTS.md` każe się usunąć po scaleniu 4.25; po jego usunięciu nic nie ostrzega przed tym przypadkiem (prośba `process:` w handoffie przeglądu 4.25).
owner: backlog
status: open

### DW-477: Rozwiązanie konfliktu 4.23 z 4.26 w `harness.edge.test.ts` nie miało przeglądu.
origin: retro epic-kontrakt-strony-headless, domknięcie (C3), 2026-12-11 (auto); ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `web/page/edge/harness.edge.test.ts` (merge `93a592a4`, merge `master` w gałąź `876ec9bf`)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless-retrospective.md`
severity: low
reason: Ticket Lead 4.23 pominął przejście review po scaleniu `master` z 4.26 (`(auto)`, `followup_review_recommended: false`). Rozwiązanie konfliktu sprawdzają tylko testy i bramka (`test:edge` 110/0/0, `GATE PASS` `4.23-m`). Plan na `master` nie notuje pominiętego review. Następny ticket, który zmienia `harness.edge.test.ts`, przegląda też tę część (strażnik opóźnionego arkusza 4.26 obok przypadków pokrycia plików 4.23).
owner: backlog
status: open
Update 2026-12-11 (auto), Sofia (odświeżenie epic-luki-mapy), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): to praca w harnessie L3, nie test luki mapy (Boundaries epic-luki-mapy), a epika nie dodaje testów L3. Właściciel → `backlog`. Status bez zmian. Przegląd robi następny ticket, który zmienia `harness.edge.test.ts`.

### DW-478: Ostatnia poprawka 4.25 (`Start-Process` w przypadkach Edge modułu) nie miała drugiego niezależnego przeglądu.
origin: retro epic-kontrakt-strony-headless, domknięcie (C4), 2026-12-11 (auto); ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/check-checks-module.ps1` (`Start-HeadlessEdgeProcess`, commit `dab7b796`)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/tickets/story-headless-edge-w-testach-startuje-bez-compat-layer-plan.md`
severity: low
reason: Niezależny przegląd 4.25 znalazł, że `ProcessStartInfo` przekazywał potok `-EdgeOnly`; poprawka przeszła na `Start-Process` i usuwa zmienną tylko na czas startu. Tę poprawkę sprawdzają bramka `4.25-review-b` i self-testy 5.1 i 7, ale nie drugi przegląd. Do sprawdzenia przy następnej zmianie tego launchera albo przy DW-475 i DW-476 (ta sama reguła `__COMPAT_LAYER`).
owner: backlog
status: open

### DW-479: Testy poza zakresem ticketu 5.2 mają limit zegara ściany 5-10 s tego samego kształtu co DW-463 (czekanie na pracę wątków lub okno).
origin: ticket 5.2 (epic-luki-mapy), zamknięcie części „sprawdzić inne klasy” z DW-463, 2026-12-11 (auto), Dev 5.2; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tests/MediaStation.App.Tests/ApplyVersionRequestWatcherTests.cs:42` (10 s), `tests/MediaStation.App.Tests/MessageOnlyWindow.cs:49`, `OskWindowHarnessTests.cs:419` i `:435` (5 s), `PowerNotificationsHarnessTests.cs:282` (5 s), `ApplyVersionModeTests.cs:82` (10 s), `SystemEventsDisplayChangeSourceTests.cs:54`, `WindowManagerProbeHarnessTests.cs:34` (5 s); `tests/MediaStation.Core.Tests/OrchestratorLoopTests.cs:2188` (10 s), `OrchestratorLoopAdoptionWindowTests.cs:21` (10 s), `SupervisorRunTests.cs:522` (`Patience`)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-luki-mapy/tickets/story-testy-z-wyczekiwaniem-na-zegarze-sciany-limit-czasu-testoweg-plan.md` (Code Map, „Poza zakresem”); DW-463
severity: low (żaden z tych testów nie był czerwony w bramce; ten sam kształt co przyczyna DW-463, więc zapas czasu zależy od szybkości maszyny)
reason: Ticket 5.2 zmienia tylko klasy z listy DW-434 i DW-463 w `MediaStation.Core.Tests` (`BrowserHostTests*`, `Moonlight*`, `NativeApp*`, `HostSessionRaceTests`). Wymienione miejsca mają własne pętle z limitem zegara ściany 5-10 s. Testy `MediaStation.App.Tests` czekają na okna systemowe; ślad `Category=Desktop` mają tylko `OskWindowHarnessTests.cs` i `WindowManagerProbeHarnessTests.cs` (nie biegną w bramce), pozostałe pliki z listy go nie mają. Możliwa poprawka: wspólna stała `TestWait.HangGuard` (30 s) dla czekania na pracę wątków, w pierwszej kolejności dla `OrchestratorLoopTests.cs:2188`, `OrchestratorLoopAdoptionWindowTests.cs:21` i `SupervisorRunTests.cs:522` (bramka je uruchamia).
owner: backlog
status: open

### DW-480: Testy `install.ps1` nie biegną na błędnych i uszkodzonych stanach instalacji.
origin: niezależny przegląd ticketu 5.5 (bmad-review), 2026-12-12 (auto); ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tests/MediaStation.Core.Tests/InstallScriptTests.cs`, `tools/install.ps1` (kroki 1, 2 i 4)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-luki-mapy/tickets/story-install-ps1-na-maym-zip-dobra-instalacja-druga-instalacja-be-plan.md`
severity: low
reason: `InstallScriptTests` sprawdza tylko dobre biegi i jedną złą zawartość `install.json` (`{"schemaVersion":2}`). Nie ma przypadku: błędu zapisu `install.json` (kod 1 i brak rekordu `Register-ScheduledTask`, reguła „przed zadaniem”), folderu wersji bez exe (kod 1), pozostałego `install.json.tmp`, uciętego JSON, względnego `-DataRoot` ani ścieżki ze spacją lub polską literą. Macierz planu 5.5 ich nie wymienia; ten sam harness może je sprawdzić (przegląd 5.5, adversarial 7, 8, 13).
owner: backlog
status: open

### DW-481: Dobry bieg `install.ps1` w teście nie sprawdza strumienia błędów.
origin: niezależny przegląd ticketu 5.5 (bmad-review), 2026-12-12 (auto); ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tests/MediaStation.Core.Tests/InstallScriptTests.cs` (`Scene.Install`, `AssertGoodInstall`)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-luki-mapy/tickets/story-install-ps1-na-maym-zip-dobra-instalacja-druga-instalacja-be-plan.md`
severity: low
reason: Test łączy stdout i stderr w jedną listę linii i nie sprawdza, że dobry bieg nie pisze linii `install:` na stderr. Ostrzeżenie albo błąd nieprzerywający przejdzie na zielono. Asercja „stderr pusty” wymaga sprawdzenia, czy Windows PowerShell 5.1 nie pisze tam rekordów CLIXML postępu przy przekierowaniu (przegląd 5.5, adversarial 12).
owner: backlog
status: open

### DW-482: Strażnik zaślepek w teście `install.ps1` nie wykrywa wywołań z nazwą modułu.
origin: niezależny przegląd ticketu 5.5 (bmad-review), 2026-12-12 (auto); ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tests/MediaStation.Core.Tests/InstallScriptTests.cs` (stała `Driver`, pętla `STUB GUARD`)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-luki-mapy/tickets/story-install-ps1-na-maym-zip-dobra-instalacja-druga-instalacja-be-plan.md`
severity: low
reason: Strażnik sprawdza pięć nazw przed biegiem `install.ps1`. Gdy skrypt zacznie wołać `ScheduledTasks\Register-ScheduledTask` albo inne polecenie zadania, zaślepka nie zadziała i test zarejestruje prawdziwe zadanie `MediaStation-InstallTest-<guid>`. Dziś `install.ps1` tak nie woła. Możliwa poprawka: po biegu sterownik kończy kodem 99, gdy moduł `ScheduledTasks` jest załadowany (najpierw sprawdzić, że `Get-Command` go nie ładuje) (przegląd 5.5, adversarial 2).
owner: backlog
status: open

### DW-483: `check-run-entries` w edycji 7 padł jednorazowo w bramce na `Start-Process` ("A device attached to the system is not functioning").
origin: ticket 5.8 (epic-luki-mapy), 2026-12-12 (auto), Dev 5.8 #2; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/check-run-entries.ps1:970` (`Start-Process -FilePath $Shell ... -PassThru -NoNewWindow -RedirectStandardOutput ... -RedirectStandardError ...`)
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-luki-mapy/tickets/story-zamkniecie-epiki-mapa-bez-luk-tej-epiki-nowe-testy-w-bramce-plan.md` (Implementation Notes)
severity: low (bramka `-Ref 5.8` padła tylko w tym kroku; bramka `-Ref 5.8b` na tym samym kodzie, bez zmiany, przeszła)
reason: Dwa biegi bramki na `95ac5f8f` i `bad9a29a`, bez `__COMPAT_LAYER`. Bieg `-Ref 5.8` (log `%TEMP%\mediastation-briefs\5.8-gate\check-run-entries-7.log`, konsola `5.8-gate-console.log`): `check-run-entries [7]` czerwony po 8,8 s, wyjątek `Start-Process` w `tools/check-run-entries.ps1:970`: „This command cannot be run due to the error: A device attached to the system is not functioning.”, po ostatnim przypadku `CASE PASS osk-steps/wiring`; edycja 5.1 tego checka przeszła. Bieg `-Ref 5.8b` (log `%TEMP%\mediastation-briefs\5.8b-gate\check-run-entries-7.log`, konsola `5.8b-gate-console.log`): `check-run-entries [7]` zielony (16,3 s), `GATE PASS`. Decyzja Ticket Leada (2026-12-12 (auto)): błąd środowiska przy starcie procesu potomnego, nie regresja kodu; checku nie zmieniono. Możliwa poprawka: powtórzyć `Start-Process` jeden raz przy tym błędzie albo uruchamiać proces potomny przez `System.Diagnostics.Process`.
owner: backlog
status: open

### DW-484: Harness L3 pod obciążeniem CPU: sprzątanie Edge pada („the Edge process did not exit”).
origin: retro epic-luki-mapy (bmad-retrospective), 2026-12-12 (auto), P2; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `web/page/edge/harness.ts:461-463`
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-luki-mapy/epic-luki-mapy-retrospective.md`
severity: low
reason: W bramce dev 5.5 padło 12 z 111 testów `vitest-edge` z komunikatem „Edge cleanup failed: the Edge process ... did not exit”, gdy dev 5.2 uruchamiał biegi obciążeniowe (40 procesów pętli CPU); krok `npm-test-edge` trwał 659,9 s. Ponowny bieg na tym samym kodzie był zielony. Ten sam kształt może się pokazać na `windows-latest`. Dowód: `5.5-dev-gate-console.log` w `%TEMP%/mediastation-briefs`.
owner: backlog
status: open

### DW-485: `TestWait.AdvanceUntil/AdvanceUntilAsync` przesuwają sztuczny zegar bez bariery terminu hosta; czekanie ujemne bez bariery dodatniej.
origin: retro epic-luki-mapy (bmad-retrospective), 2026-12-12 (auto), D4, A4; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tests/MediaStation.Core.Tests/TestWait.cs:11-12, 57-58`, `TestWaitTests.cs:36, 47, 69, 84`, `BrowserHostTests.Support.cs:22-31`
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-luki-mapy/epic-luki-mapy-retrospective.md`
severity: low
reason: Dokumentacja pomocnika mówi, że szybkość maszyny nie może dać czerwieni, a pomocnik przesuwa zegar o `FakeStep` (100 ms) co 2-5 ms także gdy host nie zarejestrował następnego terminu (bariera `HasTimerDueAt` jest tylko w `BrowserHostTests.Cdp.cs` i `.Restart.cs`). `HasTimerDueAt` nie zapomina starych terminów. `TestWaitTests` ma granice `watch.Elapsed < 2 s` i nie sprawdza, że strażnik czeka pełne `HangGuard`. Czekanie ujemne (100 ms, 150 ms, 5 s) w 5.1, 5.3 i 5.6 nie ma bariery dodatniej.
owner: backlog
status: open

### DW-486: Lint 5.7 w `check-checks-module.ps1` ma krawędzie bez pokrycia.
origin: retro epic-luki-mapy (bmad-retrospective), 2026-12-12 (auto), D6; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `tools/check-checks-module.ps1:2432, 2445-2467, 2475, 2589`, `tools/check-release-package.ps1:200, 446-453`
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-luki-mapy/epic-luki-mapy-retrospective.md`
severity: low
reason: `Invoke-NoExeChild` bez limitu czasu i zależny od kolejności linii checku; `@(Get-StepsLiteral ...)` daje 1 dla `$null`, więc strażnik „brak `$Steps`” nie działa; `Get-CommandArgText` nie czyta `-Id:'3'`; `Get-AudioTilesWiringProblems` ma stałe liczby i wzorce tekstu; self-test kroku 6 `check-release-package.ps1` ma ukryty limit 5 s i nie przypina marginesu `-5`.
owner: backlog
status: open

### DW-487: Pomocniki procesów w testach: trzy osobne sprzątania, dzieci żyją do 10 min po awarii, wyjątki poza filtrem.
origin: retro epic-luki-mapy (bmad-retrospective), 2026-12-12 (auto), A2, D5, D7; ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `BrowserHostTests.RealProcess.cs:128-156`, `SupervisorKillTests.cs:37, 130-154, 193`, `BrowserProcessLauncherTests.cs:52, 57-70`, `SupervisorStandIn.cs:35`, `LoopbackCdpServer.cs:107`
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-luki-mapy/epic-luki-mapy-retrospective.md`
severity: low
reason: Trzy osobne pomocniki zabijania i sprzątania (`KillAllAsync` bez `HangGuard` i bez `Dispose`, `EndAsync`, sprzątanie w `BrowserProcessLauncherTests`); dzieci (`ping -n 600`) żyją do 10 min po awarii hosta testów; wyjątki poza filtrem `catch` w `LoopbackCdpServer.cs:107` i `SupervisorKillTests.cs:193`; `cmd.exe` bez `CreateNoWindow` w teście bez cechy `Desktop`; drugi równoległy bieg testów psuje zbiór procesów. Część `EndAsync` i launchera bierze ticket 5.9.
owner: backlog
status: open

### DW-488: Test check-install#6 uruchamia `ProcessChildLauncher`, ale nie przypina jego użycia w `SuperviseMode.Start`.
origin: ticket 5.9 (bmad-build-auto, przegląd Verification Gap), 2026-12-12 (auto); ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `src/MediaStation.App/Supervise/SuperviseMode.cs:38-39`, `tests/MediaStation.App.Tests/SupervisorStandIn.cs:57-60`
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-luki-mapy/tickets/story-pozycje-m3-i-install-6-sprawdzaja-produkt-nie-kopie-retro-r1-plan.md`
severity: medium
reason: `SupervisorStandIn` buduje własne `SupervisorPorts` i woła `new SuperviseMode.ProcessChildLauncher(supervisorPid)`; `SuperviseMode.Start` nie biegnie w teście. Zmiana w `Start` (opakowanie launchera, np. kill-on-close job, albo inny pid) zostawia test zielony; tylko zmiana wewnątrz `ProcessChildLauncher` albo `CreateStartInfo` go czerwieni (mutacja M2 tego ticketu). `SuperviseModeSourceTests` czyta `SuperviseMode.cs` jako tekst, ale nie sprawdza pierwszego portu. Naprawa: test źródłowy, że wywołanie `new SupervisorPorts(` zaczyna się od `new ProcessChildLauncher(supervisorPid),` i że jest `var supervisorPid = Environment.ProcessId;`.
owner: backlog
status: open
### DW-NEW-5.10-1: Dwa niestabilne czerwone testy w jednej bramce (ticket 5.10, bramka 2), zielone przy powtórzeniu.
origin: ticket 5.10 (Ticket Lead, z handoffu Dev), 2026-12-12 (auto); ran on ALDER (B760 Pro RS/D4, Windows 11 Home)
location: `TestWaitTests.AdvanceUntilAsync_fails_after_its_fake_time_limit...`; `tools/check-checks-module.ps1` przypadek `[7] fetch-interceptor-live-body-file-answers`
source_spec: `_bmad-output/initiative-headless-tests/tickets/epic-luki-mapy/tickets/story-installscripttests-nie-dotyka-prawdziwych-danych-ani-zadan-r-plan.md`
severity: low
reason: Bramka 2 miała te dwa czerwone testy, niezwiązane ze zmianą (5.10 zmienia tylko `InstallScriptTests.cs` i powody w `coverage-map.json`). Oba były zielone osobno i w bramce 3 (GATE PASS). To chwiejność pod obciążeniem bramki, nie regres. Nie powtarzać bramki, żeby ją ukryć; zbadać przy następnym czerwonym.
owner: backlog
status: open