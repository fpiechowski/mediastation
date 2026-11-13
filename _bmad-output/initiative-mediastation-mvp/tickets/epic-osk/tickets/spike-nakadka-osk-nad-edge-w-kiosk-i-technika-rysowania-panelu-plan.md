---
title: 'Spike 8.1: nakładka OSK nad Edge w --kiosk i technika rysowania panelu'
type: 'chore'
ticket: '1'
created: '2026-11-13'
status: built
baseline_revision: 'c1297d8e885e9d052ac4abc64eccee168e3c8cfb'
route: 'oneshot'
route_source: 'auto'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: ['{project-root}/_bmad-output/initiative-mediastation-mvp/ux-mediastation/DESIGN.md']
warnings: ['oversized']
deferred: ['DW-220', 'DW-221', 'DW-222', 'DW-225']
---

<intent-contract>

## Intent

**Problem:** AD-9 zakłada okno OSK topmost z `WS_EX_NOACTIVATE` nad Edge w `--kiosk`, ale nikt nie zmierzył, czy jest widoczne nad kioskiem (także po Home i powrocie), nie zabiera fokusu polu, przyjmuje kursor bez aktywacji i czy `GetWindowRect` i punkt hooka myszy są w jednej przestrzeni; nie wybrano też techniki panelu (WPF albo WebView2). Od tego zależą wpisy 4–7 (DW-40, DW-11, R11).

**Approach:** Prototyp poza produktem (`tools/osk-overlay-probe/`): exe WPF z oknem nakładki w dwóch technikach i runner Node, który stawia Edge z flagami AD-1 + `--kiosk` na porcie 9224, mierzy punkty dla obu technik na stronie lokalnej i na wyszukiwarce Netflixa, zapisuje wyniki JSON i zrzuty. Wynik (droga, technika, pomiary) trafia do AD-9 tego samego commitu.

**Re-drive (2026-11-13 (auto), decyzja Orchestratora):** pierwsza próba (`47ea3471ff7110889de384ded651504fa567adb8`, gałąź `ticket/8.1-nakladka-osk-nad-edge-w-kiosk-i-technika-rysowania`) zmierzyła wszystko i zatrzymała się na DW-221 (technika WPF kontra AD-2). Winston rozstrzygnął DW-221 wariantem (a) w `4204ac73b41584c776d8c05c6b35171c7e8c16d1` (wyjątek AD-2, punkt AD-9 „Panel OSK w WPF”). Ta budowa przenosi pracę z `47ea347` na `master` `c1297d8` bez nowego pomiaru (pomiary z UM760 zostają dowodem), w AD-9 „Pomiar [ticket 8.1]” zastępuje „czeka na architekturę” odsyłaczem do „Panel OSK w WPF” (dopisek według „Zmiana AD w budowie”, bez zmiany reguł Winstona), zamyka DW-221 i zapisuje w planie wybraną drogę (nakładka) i technikę (WPF). Konflikty scalenia rozstrzyga tekst `master` (Winston, DW-223, DW-224).

## Boundaries & Constraints

**Always:** Ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), jeden monitor, skala 200% (3840×2160 fizycznie). Edge: `--user-data-dir=<temp> --remote-debugging-port=9224 --no-first-run --no-default-browser-check --autoplay-policy=no-user-gesture-required --kiosk about:blank`, bez `__COMPAT_LAYER` w env. Przed startem odmowa (kod 2, nie dotyczy), gdy działa `MediaStation.exe`, port 9224 odpowiada CDP, `profiles\netflix` jest zajęty albo `foreground.lock` jest trzymany. Netflix tylko na kopii profilu (robocopy jak `tools/netflix-dump-screens.mjs`) i tylko: `/search?q=a`, fokus pola, `Input.insertText` liter `b`, `c`; bez odtwarzania, wyboru profilu i ustawień. Bramka „Kto ogląda?”, logowanie albo brak pola = Netflix nie dotyczy z powodem, pomiar pola zostaje na stronie lokalnej, powtórka idzie do wpisu 8.4. Sprzątanie w `finally`: `ClipCursor(NULL)`, zamknięcie nakładki, `CloseMainWindow` własnego Edge, usunięcie kopii profilu. Komentarze i wyjście skryptów po angielsku. W dowodach w repo bez danych konta, nazw profili i adresów poza ścieżką `/search` i `q`.

**Never:** Zmiany w `src/`, `web/`, `tests/`, solucji; `Runtime.enable`; łączenie się z 9222 i zabijanie cudzych procesów Edge/Nimbalyst; operacje zasilania i ekranu (`SC_MONITORPOWER`, uśpienie); zrzuty Netflixa w repo (zostają w `%LOCALAPPDATA%\MediaStation\logs\osk-overlay-probe-<stamp>\`). Gdy nakładka nie przejdzie (żadna technika nie spełni M1–M4 i M6): nie zmieniać AD-9, zapisać pomiary w planie i zakończyć `blocked` z pytaniem o fallback (Winston, re-slice 4–7).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Lokalnie, każda technika | strona `input` z autofokusem, `replaceState('?q=')` na `input` | M1–M6 zapisane w `osk-overlay-results-local.json` | krok, który rzuca, ma `error` w wyniku, runner idzie dalej i kończy kodem 1 |
| Netflix dostępny | kopia profilu otwiera `/search?q=a` z polem `FIELD` w fokusie | M1–M4, M6 na prawdziwym polu, `/search?q=ab` | brak pola w 30 s → Netflix `notApplicable` z powodem |
| Netflix niedostępny | bramka profilu, logowanie, profil zajęty | `notApplicable` z powodem, kod 0 dla części lokalnej | bez klikania w bramkę |
| Warunek wejścia | MediaStation działa / 9224 zajęty / lock | odmowa, kod 2, nic nie startuje | — |

</intent-contract>

## Code Map

- `tools/hook-probe/hook-probe.csproj`, `Program.cs` -- wzorzec osobnego exe poza solucją (net10.0-windows, `TreatWarningsAsErrors`); P/Invoke ręcznie (`DllImport`), CsWin32 zbędny.
- `tools/netflix-dump-screens.mjs:19-30,108-173,290-360` -- do skopiowania: ścieżka `EDGE`, `copyProfile` (robocopy z `EXCLUDED_DIRS`), `profileHeld`, `lockHolder`, klasa `Cdp`, `pageTarget`, warunki wejścia, start Edge bez `__COMPAT_LAYER`.
- `src/MediaStation.App/Platform/Window/Win32WindowApi.cs:59-90` -- technika foreground: `SimulateAlt` (SendInput VK 0x12) + `SetForegroundWindow`, zapasowo `AttachThreadInput`.
- `web/page/drivers/netflix/driver.ts:32` -- `FIELD = 'input[data-uia="navigation+actions+search+input"]'`.
- `src/MediaStation.App/MediaStation.App.csproj` -- App to WPF bez manifestu DPI (DW-11: `SYSTEM_AWARE`); prototyp ma tak samo, żeby M5 mierzył tryb App.
- `ux-mediastation/DESIGN.md` -- tokeny panelu: `surface #1E2024`, `surface-2 #26292E`, `text #FFFFFF`, `text-3 #9AA0A6`, `focus #FFFFFF`, `focus-ink #0F1012`, `rounded.tile 22px`, `rounded.full`, `gutter 112px`, `title-safe-y 54px`, `osk-panel`, `osk-key`, `focus-pill`, typografia `tab` (Roboto Flex).
- `architecture-mediastation.md:345-363` (AD-9), `.memlog.md`, `probes/` -- miejsce poprawki, wpisu `event` i wyników (wzór `transport-results-*.json`).
- `deferred-work.md:94` (DW-11), `:378` (DW-40) -- dopisać `Update` z wynikiem.

## Tasks & Acceptance

**Execution:**
- [x] `tools/osk-overlay-probe/osk-overlay-probe.csproj` -- WPF + `UseWindowsForms` (zrzut ekranu), `Microsoft.Web.WebView2` 1.0.4258.31, bez manifestu DPI -- prototyp w trybie DPI App.
- [x] `tools/osk-overlay-probe/*.cs` -- okno nakładki `--technique wpf|webview2`: u dołu ekranu (szer. ekranu − 2×gutter, dół ≥ title-safe-y), `WS_EX_NOACTIVATE|WS_EX_TOPMOST|WS_EX_TOOLWINDOW`, `ShowActivated=false`, `WM_MOUSEACTIVATE` → `MA_NOACTIVATE`, licznik `WM_ACTIVATE`/`WM_SETFOCUS`/`WM_NCACTIVATE`; panel 3 rzędy QWERTY z tokenami, hover = `focus-pill`, klik loguje klawisz (WebView2: `postMessage`); hook `WH_MOUSE_LL` loguje `pt`. Protokół: komendy JSON w liniach stdin (`show`, `hide`, `state`, `move x y`, `click x y`, `clip`, `unclip`, `fg hwnd`, `minimize hwnd`, `restore hwnd`, `standin show|hide`, `shot path`, `quit`), odpowiedź JSON w linii stdout; `SendInput` na wątku tła, hook na wątku UI. `state` daje: foreground (`GA_ROOT`, pid), `WindowFromPoint` środka i 4 punktów wewnątrz, `GetWindowRect`, `GetDpiForWindow`, świadomość DPI, `GetCursorPos`, `GetClipCursor`, ostatnie `pt` hooka, liczniki aktywacji i zdarzeń panelu, czasy show→pierwsze rysowanie, pamięć procesu i procesów potomnych -- jedno źródło pomiaru Win32.
- [x] `tools/osk-overlay-probe/run.mjs` (+ `local-page.html`) -- warunki wejścia, Edge kiosk, serwer 127.0.0.1 ze stroną lokalną; dla każdej techniki i scenariusza (lokalny, Netflix) kroki M1–M6 (Design Notes); wynik JSON do `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/probes/osk-overlay-results-{local,netflix}.json`, zrzuty lokalne do `.../probes/osk-overlay-shots/`; kod 0 = wszystkie kroki zmierzone, 1 = błąd kroku, 2 = nie mógł ruszyć -- runner powtarzalny jako kontrola.
- [x] uruchomienie na bieżącej maszynie i wypełnienie Implementation Notes tabelą M1–M6 × technika × scenariusz; wybór drogi i techniki regułą z Design Notes.
- [x] `architecture-mediastation.md` AD-9 -- punkt `Pomiar [ticket 8.1] (2026-11-13 (auto))`: droga = nakładka, technika, liczby, ścieżki prototypu i wyników; fallback zostaje bez zmian; `.memlog.md` wpis `event`; `deferred-work.md` `Update` w DW-40 i DW-11; nowe odroczenia jako DW-220+.

**Acceptance Criteria:**
- Given UM760 bez działającego MediaStation, when `node tools/osk-overlay-probe/run.mjs` kończy się, then kod to 0 i oba pliki wyników mają dla `wpf` i `webview2` wartość albo jawne `notApplicable` z powodem dla każdego z M1–M6.
- Given wyniki, when plan jest gotowy, then Implementation Notes mają tabelę pomiarów, nazwę drogi i techniki z regułą wyboru, a ten sam commit zmienia AD-9 i `.memlog.md`.
- Given dowolne zakończenie runnera, when sprawdzę procesy i kursor, then nie ma Edge z `--remote-debugging-port=9224`, procesu prototypu ani clipu kursora (`GetClipCursor` = cały ekran).

## Implementation Notes

Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), 2026-11-13, HEAD `3cd0a1f` + zmiany tego wpisu. Jeden ekran 3840×2160 przy 200% (`GetDpiForSystem` = `GetDpiForWindow` = 192), Edge 157.0.4341.46 w `--kiosk` z flagami AD-1 na porcie 9224. Prototyp w trybie DPI App: bez manifestu, `GetProcessDpiAwareness` = 1 (`SYSTEM_AWARE`), wątek UI też 1.

Przebieg dowodowy: `node tools/osk-overlay-probe/run.mjs` → kod 0, `errors` puste w obu plikach. Dwa wcześniejsze przebiegi tego samego dnia skończyły się kodem 1 na błędach samego prototypu (zła flaga `CaptureBlt` w zrzucie; ścieżka z `Ż` zniekształcona przez stronę kodową konsoli), poprawionych przed przebiegiem dowodowym. Wyniki: `architecture-mediastation/probes/osk-overlay-results-local.json` i `osk-overlay-results-netflix.json`; zrzuty `probes/osk-overlay-shots/local-{wpf,webview2}-{m1,m6a,m6b}.png` (panel nad kioskiem przed i po Home i powrocie, obie techniki; obejrzane). Logi prototypu poza repo: `%LOCALAPPDATA%\MediaStation\logs\osk-overlay-probe-20261113-144034\`.

**Netflix: nie dotyczy.** Kopia `profiles\netflix` na `/search?q=a` pokazała bramkę „Kto ogląda?”; runner jej nie klika (Boundaries), więc M1–M6 obu technik w `osk-overlay-results-netflix.json` mają `notApplicable` z tym powodem. Pomiar pola szedł na stronie lokalnej (`local-page.html`, pole `input#q`, `replaceState('?q=')` na `input`) w tym samym Edge w `--kiosk`; powtórka na prawdziwym polu Netflixa idzie do wpisu 8.4 (DW-222).

**Pomiary (scenariusz lokalny; Netflix: nie dotyczy, bramka profilu):**

| Punkt | WPF | WebView2 |
|---|---|---|
| M1 widoczność | **tak**: 5/5 punktów `WindowFromPoint` → `GA_ROOT` = nakładka (klasa `HwndWrapper[...]`); zrzut `local-wpf-m1.png` | **tak**: 5/5, trafienie w `Chrome_RenderWidgetHostHWND` (proces `msedgewebview2`), `GA_ROOT` = nakładka; zrzut `local-webview2-m1.png` |
| M1 czasy `show`→rysowanie | zimne 41,2 ms; ciepłe 5,3 / 4,0 / 3,1 / 5,6 / 4,1 ms (mediana 4,1, max 5,6); start procesu 237 ms | zimne 46,5 ms; ciepłe 11,9 / 20,5 / 23,5 / 20,1 / 23,8 ms (mediana 20,5, max 23,8); start z inicjalizacją WebView2 2413 ms |
| M1 pamięć (prywatna / working set, z procesami potomnymi) | 140,6 / 116,1 MB, 0 procesów potomnych | 343,9 / 422,3 MB, 6 procesów `msedgewebview2` |
| M2 fokus | **tak** w 5/5 migawkach (przed i po `show`, po kursorze, M6a, M6b): foreground root = Edge, `hasFocus` = true, `activeElement` = pole, `WM_ACTIVATE`/`WM_NCACTIVATE`/`WM_SETFOCUS` nakładki = 0 | **nie**: przed i po `show` tak; po klikach `WM_ACTIVATE` (aktywne) 1, `WM_SETFOCUS` 1, `GotFocus` kontrolera 1, po M6 `WM_SETFOCUS` 2, `GotFocus` 3. Foreground root = Edge, `hasFocus` i `activeElement` przez cały czas bez zmian |
| M3 `insertText` | **tak**: `b` → wartość kończy się `b`, `?q=b`, 4 ms | **tak**: `?q=b`, 3 ms |
| M4 kursor | **tak**: 5 ruchów → 8 hoverów (`focus-pill`), 3 kliki → `q g m` zalogowane, 3× `WM_MOUSEACTIVATE` z odpowiedzią `MA_NOACTIVATE`, M2 bez zmian, M3 ponownie `?q=bc` | **nie**: 8 hoverów, kliki `q g m` zalogowane, M3 ponownie `?q=bc`, ale M2 po klikach nie (aktywacja jak wyżej); `WM_MOUSEACTIVATE` do nakładki 0, bo dostaje go okno Chromium |
| M5 DPI | rogi `GetWindowRect` (224,1524) i (3615,2051): `GetCursorPos` = `pt` hooka = cel, ±0 px; `clip` = `GetWindowRect` i trzyma się po ruchach; ruch poza clip → kursor w prostokącie, ale `pt` hooka = punkt docelowy spoza prostokąta (3/3); `unclip` → cały ekran | to samo co WPF (to samo okno i proces) |
| M6(a) zdjęcie, Home, powrót, `show` | **tak**: stand-in na pierwszym planie, Edge zminimalizowany (`SW_SHOWMINNOACTIVE`) i przywrócony (`SW_RESTORE`, Alt + `SetForegroundWindow`), po `show` M1 5/5 i M2 tak; zrzut `local-wpf-m6a.png` | **nie**: M1 5/5 (zrzut `local-webview2-m6a.png`), M2 nie tylko przez liczniki aktywacji (foreground Edge, `hasFocus`, pole tak) |
| M6(b) nakładka widoczna przez cały czas | **tak**: M1 5/5, M2 tak; zrzut `local-wpf-m6b.png` | **tak** dla M1 5/5 (zrzut `local-webview2-m6b.png`); M2 jak w (a) |

**Wybór regułą z Design Notes (2026-11-13 (auto)):** droga = **nakładka**, bo WPF spełnia M1–M4 i M6(a). Technika: WebView2 odpada (M2, M4, M6(a) przez aktywację okna nakładki), więc reguła wybiera **WPF**; ciepłe `show`→rysowanie WebView2 (mediana 20,5 ms, poniżej 300 ms) nie decyduje, bo technika odpada wcześniej. M5 (rozbieżny `pt` hooka przy clipie) to ustalenie dla wpisu 8.6, nie porażka drogi (DW-220). Tę samą regułę liczy runner w polu `selection` obu plików wyników.

**Konflikt z AD-2, do architektury.** AD-2 mówi „WPF jest wyłącznie pustym hostem okna dla WebView2, a UI powstaje w HTML/TS”, a panel OSK w WPF to UI w WPF. Wynik pomiaru zapisuje budowa, ale zmiana sprzeczna z innym AD idzie przez Winstona (Consistency Conventions, „Zmiana AD w budowie”). Dlatego AD-9 dostaje pomiar, drogę i technikę z reguły z zaznaczeniem, że wybór techniki czeka na decyzję architektury przed startem wpisu 8.4; AD-2 bez zmian. Opcje dla Winstona (DW-221): wyjątek w AD-2 dla panelu OSK w WPF albo pomiar WebView2 hostowanego przez `CoreWebView2CompositionController` (bez okna potomnego Chromium; host przekazuje mysz, więc `WM_MOUSEACTIVATE` trafia do nakładki). Tego wariantu ten wpis nie mierzył. Droga się nie zmienia, więc wpisy 4–7 nie idą do re-slice.

**Ustalenia dla budowy (wpisy 8.4–8.7):**
- Panel WPF bez fokusu klawiatury: klawisze to `Border` z `Focusable=false` i `MouseLeftButtonDown`, bez `Button`; okno `ShowActivated=false`, `WS_EX_NOACTIVATE|WS_EX_TOPMOST|WS_EX_TOOLWINDOW`, `WM_MOUSEACTIVATE` → `MA_NOACTIVATE`, `SetWindowPos(HWND_TOPMOST, SWP_NOACTIVATE)` przy każdym pokazaniu. Narożniki `rounded.tile` z regionu okna (`CreateRoundRectRgn`), bo okno jest nieprzezroczyste (WebView2 nie rysuje w oknie z `AllowsTransparency`).
- Roboto Flex: WPF nie ładuje woff2 z `web/shell` (`@fontsource-variable/roboto-flex`) i nie obsługuje osi `opsz`; w prototypie panel WPF rysował Segoe UI. Wpis 8.4 dołącza statyczny TTF Roboto Flex albo przyjmuje inny krój (DW-221).
- WebView2 w oknie z `WS_EX_NOACTIVATE`: klik aktywuje okno nakładki w jego wątku (Chromium ustawia fokus na swoim oknie potomnym). W produkcie to wątek UI shella, a po Home aktywacja wraca do nakładki (`WM_SETFOCUS` 2 po M6).
- `pt` z `WH_MOUSE_LL` przy aktywnym `ClipCursor` niesie punkt docelowy wstrzykniętego ruchu, nie punkt po clipie; `GetCursorPos` jest w prostokącie. InputHub nie może brać `pt` hooka za pozycję kursora w trybie `osk` bez przycięcia do prostokąta albo odczytu `GetCursorPos` (DW-220; ruch fizycznej myszy nie był mierzony).
- Przestrzeń współrzędnych: przy `SYSTEM_AWARE` i jednym monitorze o skali systemowej `GetWindowRect`, `pt` hooka, `GetCursorPos` i absolutny `SendInput` są w tych samych pikselach fizycznych. Monitor o innej skali: nie dotyczy (jeden monitor), zostaje w DW-11 dla wpisu 8.6.
- Home i powrót przy nakładce widocznej przez cały czas (M6b) nie zdejmują jej z wierzchu: okno topmost zostaje nad przywróconym kioskiem bez ponownego `show`.

**Sprzątanie (AC 3):** po przebiegu `Get-CimInstance … remote-debugging-port=9224` → 0 procesów, procesów `osk-overlay-probe` 0, `osk-overlay-probe.exe --unclip` → `GetClipCursor` = (0,0,3840,2160) = cały ekran; Edge zamknięty przez `CloseMainWindow`, kopia profilu usunięta (`cleanup` w obu plikach wyników).

**Weryfikacja:** `dotnet build tools/osk-overlay-probe/osk-overlay-probe.csproj -c Release` → 0 ostrzeżeń, 0 błędów; `node --check tools/osk-overlay-probe/run.mjs`; `node tools/osk-overlay-probe/run.mjs` → kod 0; komenda z sekcji Verification → pusto. `npm ci` w `web/` worktree tylko po to, żeby panel WebView2 miał woff2 Roboto Flex (bez zmian w repo).

### Re-drive 2026-11-13 (auto), ran on UM760

Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`; polecenie z AGENTS.md „Current machine”), worktree `fierce-lynx`, gałąź `ticket/8.1-nakladka-osk-nad-edge-w-kiosk-i-technika-rysowania-2` od `master` `c1297d8e885e9d052ac4abc64eccee168e3c8cfb`.

**Route `oneshot` (auto):** pomiar, prototyp i wyniki są gotowe w `47ea347`; ta budowa zmienia kilka zdań w AD-9, w planie i w rejestrze (poniżej 100 linii), więc bez subagenta kodującego.

**Wynik spike'a:** droga = **nakładka** (topmost, `WS_EX_NOACTIVATE`, `MA_NOACTIVATE`); technika panelu = **WPF**, przyjęta przez architekturę: AD-2, „Wyjątek: panel OSK w WPF”, i AD-9, punkt „Panel OSK w WPF [decyzja 2026-11-13 (auto), DW-221]” (Winston, `4204ac73b41584c776d8c05c6b35171c7e8c16d1`, wariant (a); wariant (b) `CoreWebView2CompositionController` odrzucony bez pomiaru). Wpisy 8.4–8.7 nie idą do re-slice. Konflikt z AD-2 opisany wyżej jest tym samym zamknięty (DW-221 `done 2026-11-13`).

**Kroki:**
- `git cherry-pick --no-commit 47ea347`: AD-9 i `.memlog.md` scaliły się same, `deferred-work.md` miał konflikt na końcu pliku: DW-220–DW-222 stoją przed DW-223 i DW-224 z `master`, tekst `master` bez zmian (`git diff HEAD` tego pliku: same dodatki).
- AD-9, „Pomiar [ticket 8.1]”: zdania „decyzja czeka na architekturę” i „przed startem wpisu 8.4 Winston wybiera…” zastąpione odsyłaczem do punktu „Panel OSK w WPF” i wyjątku AD-2; reguły Winstona bez zmian. `.memlog.md`: nowy wpis `event` re-drive na końcu (wpis z `47ea347` zostaje, bo memlog jest dziennikiem).
- `deferred-work.md`: DW-221 `status: done 2026-11-13` z `Update` odsyłającym do `4204ac7`; DW-220 i DW-222 zostają otwarte (wpisy 8.6 i 8.4).
- Plan: `created` 2026-11-13 (dzień pierwszego pomiaru i Plan Change Log z `47ea347`), data punktu AD-9 w Tasks 2026-11-13, `blocked_at` i `blocked_reason` usunięte, bo ticket nie jest już zablokowany.

**Weryfikacja re-drive (UM760):** `git diff --cached 47ea347 -- tools _bmad-output/.../probes` pusty, więc prototyp, wyniki i zrzuty są bajt w bajt z pierwszej próby. `dotnet build tools/osk-overlay-probe/osk-overlay-probe.csproj -c Release` → 0 ostrzeżeń, 0 błędów; `node --check tools/osk-overlay-probe/run.mjs` → 0; merge check `dotnet test` → 3016 passed, 0 failed, 0 skipped (Core 1m 08s, App 4 s); grep „czeka na architekturę|Winston wybiera” w architekturze → pusto. Inne merge checks nie dotyczą: gałąź nie zmienia `web/`, `tools/*.ps1`, `tools/*.psm1` ani `tools/check-*`.

**Audyt macierzy I/O:**
- „Lokalnie, każda technika”: przebieg dowodowy z `47ea347` (kod 0, `osk-overlay-results-local.json`, `errors` puste); bez powtórki, bo brief zabrania nowego pomiaru.
- „Netflix niedostępny”: ten sam przebieg, `osk-overlay-results-netflix.json` ma `notApplicable` z powodem (bramka profilu).
- „Netflix dostępny”: nie dotyczy, bramka profilu na kopii `profiles\netflix`; `verify` ticketu dopuszcza pomiar na stronie lokalnej, a powtórka idzie do wpisu 8.4 (DW-222).
- „Warunek wejścia”: sprawdzone teraz bez Edge i bez Netflixa. Atrapa HTTP na `127.0.0.1:9224` odpowiadająca na `/json/version` (skrypt w `%TEMP%`, poza repo), potem `node tools/osk-overlay-probe/run.mjs` → kod 2, `{"refused": true, "notApplicable": "port 9224 already answers CDP"}`; po przebiegu 0 procesów Edge z `remote-debugging-port=9224` i 0 procesów `osk-overlay-probe`. Pozostałe gałęzie odmowy (`foreground.lock`, `MediaStation`, zajęty profil; `run.mjs:598-606`) sprawdzone tylko czytaniem kodu, bo wymuszenie ich wymagałoby zapisu cudzego locka albo udawania procesu MediaStation.

## Plan Change Log

- 2026-11-13 (auto): protokół prototypu ma dwie komendy spoza listy: `find pid` (okno kiosku własnego Edge: największe widoczne `Chrome_WidgetWin_*` tego procesu) i `hit x y` (`GA_ROOT` pod punktem). `hit` strzeże ruchów i klików M4: kursor rusza się tylko nad nakładką, więc nic nie trafia w stronę (Netflix).
- 2026-11-13 (auto): WebView2 jako `CoreWebView2Controller` wprost w HWND nakładki, bez kontrolki WPF `WebView2` (`HwndHost`): kontroler powstaje przy ukrytym oknie, a obsługa fokusu WPF nie bierze udziału w pomiarze.
- 2026-11-13 (auto): zajęty `profiles\netflix` daje odmowę (kod 2) według Boundaries (Always); wiersz macierzy „profil zajęty → notApplicable” przegrał z regułą ostrzejszą. Brak `profiles\netflix` albo flaga `--skip-netflix` dają `notApplicable`.
- 2026-11-13 (auto): liczniki aktywacji narastają od startu procesu prototypu, więc M2 w M6 WebView2 nie przechodzi także przez aktywację z M4; foreground, `hasFocus` i pole są zapisane osobno w każdej migawce.
- 2026-11-13 (auto): zrzuty lokalne zmniejszone do 1920×1080 (mniej bajtów w repo). Kursor parkuje w (0,0) przed każdym `hide`, żeby przy zdjętej nakładce nie stał nad treścią strony.
- 2026-11-13 (auto): AD-9 zapisuje technikę z reguły jako oczekującą na Winstona zamiast jako przyjętą, bo WPF przeczy AD-2 (patrz wyżej).
- 2026-11-13 (auto), re-drive: Winston przyjął WPF (`4204ac7`, DW-221 wariant (a)), więc AD-9 „Pomiar [ticket 8.1]” odsyła do punktu „Panel OSK w WPF” zamiast czekać na decyzję; `created` poprawione z 2026-11-11 na 2026-11-13, route `oneshot` dla samej poprawki dokumentów. KEEP: pomiary, tabela M1–M6 i prototyp z `47ea347` bez zmian.

## Review Triage Log

### 2026-11-13 — Review pass
- verdicts: 47 findings — high 0, medium 0, low 37, false 10, maybe-false 0
- findings:
  - `[low]` `[reject]` (blind-hunter) „Auto Run Result” nadal mówi `blocked` — fix to edycja planu tej budowy; sekcję i tak przepisuje Finalize (próba 1 oznaczona jako zastąpiona).
  - `[false]` `[reject]` (blind-hunter) `lenses_ran` i pusty Triage Log przeczą zdaniu „step-04 nie uruchomiony” — to zdanie dotyczy próby 1; ten przegląd się odbył, a log wypełnia ten wpis.
  - `[low]` `[reject]` (blind-hunter) akapit „Konflikt z AD-2” i punkt o Roboto Flex w Implementation Notes są sprzed decyzji Winstona — fix to edycja planu; Implementation Notes są dopisywane, a sekcja „Re-drive” zamyka oba.
  - `[low]` `[patch]` (blind-hunter) AD-9, DW-221 i DW-222 mówią „Panel WPF przeszedł wszystkie punkty”, a `selection.verdict.wpf.points.M5` = false — poprawione na „wszystkie punkty reguły wyboru (M1–M4 i M6; M5 to DW-220)” w AD-9, DW-221 i DW-222.
  - `[false]` `[reject]` (blind-hunter) liczniki kumulatywne, więc „po Home aktywacja wraca do nakładki” jest nieuzasadnione — wniosek opiera się na przyroście `WM_SETFOCUS` z 1 do 2 w trakcie M6, czyli na nowym zdarzeniu w tym kroku, a nie na sumie.
  - `[low]` `[patch]` (blind-hunter) czasy pokazania WPF (drugi `CompositionTarget.Rendering`, `OverlayWindow.cs:283-291`) i WebView2 (podwójne `requestAnimationFrame` i `postMessage`, `panel.html:94`) to różne miary, a AD-9 stawia je obok siebie — AD-9 dostał zastrzeżenie, że czasy nie są wprost porównywalne; wybór techniki od nich nie zależał.
  - `[false]` `[reject]` (blind-hunter) pamięć WPF zawyżona przez bitmapę zrzutu — obie bitmapy w `Program.cs:455,462` są w `using`, więc pamięć natywna GDI+ jest zwolniona przed `state`; obie techniki robią ten sam zrzut.
  - `[low]` `[reject]` (blind-hunter) `run.mjs` nie sprawdza `ready.hook` — w przebiegu dowodowym `pt` hooka = cel w rogach (±0 px), więc hook działał; strażnik to nowa gałąź w narzędziu spike'a uruchamianym rzadko.
  - `[low]` `[reject]` (blind-hunter) `lockHolder()` nie stosuje reguł wolnego locka z AGENTS.md (pid reuse, nieczytelny > 5 s) — odmawia częściej, nigdy rzadziej (strona bezpieczna); pomiar pauzy nie jest zaplanowany od 7.24; fix to nowa logika.
  - `[low]` `[reject]` (blind-hunter) parkowanie kursora w (0,0) omija strażnika `hit` w scenariuszu Netflix — sam ruch bez kliku w róg ekranu, decyzja zapisana w Plan Change Log z `47ea347`; scenariusz Netflix nie dotyczył; zdanie do poprawy jest w planie.
  - `[low]` `[reject]` (blind-hunter) `select()` liczy `notApplicable` Netflixa jako zaliczenie — plan i AD-9 mówią wprost, że Netflix nie dotyczy, a werdykt pochodzi z lokalnego scenariusza; fix wymaga zmiany runnera i nowego przebiegu (zakazany).
  - `[false]` `[reject]` (blind-hunter) M6(b) WebView2: `m2.pass` false przy `pass` true — Design Notes definiują M6(b) jako „bez ponownego `show` → M1”, więc `pass = bM1.pass` jest zgodne z planem.
  - `[false]` `[reject]` (blind-hunter) font docelowy niezmierzony, nic tego nie śledzi po zamknięciu DW-221 — AD-9 „Font i ikony” (`4204ac7`) wymaga, by okno logowało wczytaną rodzinę, a kontrola OSK wymagała Roboto Flex (wpis 8.4).
  - `[low]` `[reject]` (blind-hunter) `_hookPt` czytane bez synchronizacji — rozdarty odczyt dwóch intów jest teoretyczny, wszystkie odczyty dowodowe ±0 px; `lock` to nowy strażnik w prototypie.
  - `[low]` `[reject]` (blind-hunter) polecenie `git diff --cached 47ea347 -- tools _bmad-output/.../probes` nie da się powtórzyć — fix to edycja planu; Auto Run Result niżej podaje pełne polecenie po commicie.
  - `[low]` `[reject]` (blind-hunter) niespójne nazwy (`ticket: '1'`, „wpis 6” obok „8.6”) — `ticket` to `id` wpisu z szablonu; reszta to edycja planu i wyników.
  - `[low]` `[reject]` (blind-hunter) punkt AD-9 „Pomiar” za długi — styl; brief zabrania zmian w AD-9 poza odsyłaczem; to nie jest prosta poprawka.
  - `[low]` `[reject]` (blind-hunter) „tekst `master` (Winston, DW-223, DW-224)” przypisuje DW-223/224 Winstonowi — zdanie w `<intent-contract>` planu; fix to edycja planu.
  - `[low]` `[reject]` (edge-case-hunter) `run.mjs:175-196` odpowiedzi dopasowywane po kolejności, spóźniona odpowiedź przesuwa wyniki — przebieg dowodowy ma puste `errors`, więc timeoutów nie było; strażnik to nowa logika narzędzia.
  - `[low]` `[reject]` (edge-case-hunter) `run.mjs:192` EPIPE po awarii prototypu omija sprzątanie — awaria nie wystąpiła; narzędzie spike'a, strażnik dodaje gałąź.
  - `[low]` `[reject]` (edge-case-hunter) `run.mjs:137-146` timeout `ready` osieroca prototyp — jak wyżej.
  - `[low]` `[reject]` (edge-case-hunter) `run.mjs:658-660` sprzątanie liczy pozostałe prototypy, ale ich nie zabija — liczba > 0 daje kod 1 (`run.mjs:723`), więc nie jest cicha; w dowodzie 0.
  - `[low]` `[reject]` (edge-case-hunter) `run.mjs:434-453` M6 przechodzi bez sprawdzenia flag podróży Home — w wynikach `standinForeground`, `edgeMinimized`, `edgeRestored` = true dla (a) i (b) obu technik; zmiana runnera bez nowego przebiegu.
  - `[low]` `[reject]` (edge-case-hunter) `run.mjs:403-412` wyjątek między `clip` a `unclip` — `errors` puste; strażnik `finally` dla stanu niewykazanego.
  - `[low]` `[reject]` (edge-case-hunter) `run.mjs:399-410` hook niezainstalowany daje stare `pt` — duplikat ustalenia o `ready.hook`; dowód ±0 px w rogach.
  - `[low]` `[reject]` (edge-case-hunter) `run.mjs:516-528` `painted:false` nie oblewa M1, `warmMaxMs` może być -Infinity — w dowodzie wszystkie czasy liczbowe (WPF mediana 4,1, WebView2 20,5); strażnik dla stanu niewykazanego.
  - `[low]` `[reject]` (edge-case-hunter) `run.mjs:591` `warmMedianMs` null przy obu zaliczonych wybiera WebView2 — nie zaszło (zaliczył tylko WPF); zmiana reguły wymaga nowego przebiegu.
  - `[low]` `[reject]` (edge-case-hunter) `run.mjs:588-593` droga bez techniki bez powodu — nie zaszło; reguła wyboru zapisana w planie.
  - `[low]` `[reject]` (edge-case-hunter) `run.mjs:508` PARK omija `hit` — duplikat ustalenia blind-hunter o (0,0).
  - `[low]` `[reject]` (edge-case-hunter) `run.mjs:346-354` M3 może przejść po 3 s — zmierzone 3–4 ms; strażnik dla stanu niewykazanego.
  - `[low]` `[reject]` (edge-case-hunter) `run.mjs:247-262` reguły locka — duplikat ustalenia o `lockHolder()`.
  - `[low]` `[reject]` (edge-case-hunter) `run.mjs:629-669` SIGINT w trakcie sprzątania — przerwanie ręczne narzędzia spike'a; strażnik dodaje stan.
  - `[low]` `[reject]` (edge-case-hunter) `Program.cs:428-436` proces potomny kończy się między odczytami — w dowodzie pamięć 6 procesów odczytana bez błędu; zawężenie `catch` to nowy strażnik.
  - `[low]` `[reject]` (edge-case-hunter) `OverlayWindow.cs:258-292` podwójna subskrypcja `Rendering` — wymaga `show` po timeoucie 5 s, którego w dowodzie nie było.
  - `[low]` `[reject]` (edge-case-hunter) AC „po dowolnym zakończeniu runnera brak resztek” jest za szerokie dla awarii — dowód sprzątania dotyczy przebiegu dowodowego (AC 3 w Implementation Notes); narzędzie nie jest częścią produktu; poprawka zdania to edycja planu.
  - `[low]` `[reject]` (verification-gap, other) Auto Run Result nadal `blocked` — duplikat pierwszego ustalenia blind-hunter.
  - `[low]` `[reject]` (verification-gap, other) starsze akapity Implementation Notes bez odsyłacza — duplikat ustalenia blind-hunter.
  - `[low]` `[reject]` (verification-gap, other) `lockHolder()` ostrzejszy niż AGENTS.md — duplikat; odmawia częściej.
  - `[false]` `[reject]` (intent-alignment) pole Netflixa zastąpione stroną lokalną przy bramce profilu, a nie przy braku logowania — sondy nie wybierają profilu (bezpieczeństwo konta), więc pole jest tak samo nieosiągalne; Orchestrator 2026-11-13 (auto) przyjął pomiary `47ea347` jako dowód, a powtórka idzie do 8.4 zgodnie z `verify` (DW-222); zgłoszone w handoffie.
  - `[false]` `[reject]` (intent-alignment) Home symulowany stand-inem, M6(b) to nie ścieżka produktu — ticket każe zbudować prototyp poza produktem; M6(b) to informacja dodatkowa, a wpis 8.4 powtarza M1, M2, M4 i M6 na oknie produktu (AD-9).
  - `[false]` `[reject]` (intent-alignment) tylko `SendInput`, bez fizycznej myszy — zapisane w DW-220; fizyczne wejście sprawdza odbiór epiki na UM760 (AGENTS.md).
  - `[low]` `[reject]` (intent-alignment) M2 wlicza liczniki aktywacji, co nie pasuje do podziału punktów w tickecie — wybór i tak wynika z M4; zmiana etykiety wymaga przebudowy wyników.
  - `[low]` `[patch]` (intent-alignment) AD-9 „wszystkie punkty” kontra M5 = false — ta sama przyczyna co ustalenie blind-hunter; ta sama poprawka.
  - `[low]` `[reject]` (intent-alignment) panel WPF rysował Segoe UI, więc techniki porównano bez wspólnej typografii — zapisane w planie i w DW-221; AD-9 „Font i ikony” wymaga sprawdzenia Roboto Flex w 8.4.
  - `[false]` `[reject]` (intent-alignment) decyzja o technice leży poza diffem — punkty „Panel OSK w WPF” (linia 357) i wyjątek AD-2 (linia 102) są w drzewie tej gałęzi z `master`, więc odsyłacz działa.
  - `[low]` `[reject]` (intent-alignment) nieaktualne fragmenty planu (Auto Run Result, „Konflikt z AD-2”, „wpis 6”) — duplikaty; fix to edycja planu.
  - `[false]` `[reject]` (intent-alignment) re-drive nie powtarza pomiarów — brief Orchestratora (2026-11-13 (auto)) zabrania nowego pomiaru; dowodem jest przebieg z `47ea347`.

## Independent review

Sesja „Review 8.1”, 2026-11-13 (auto), ran on UM760 (`MEDIASTATION`, płyta `F7BSI`, `EliteMini Series`; polecenie z AGENTS.md). `bmad-review`, pełny przegląd diffu `master...HEAD` (`b33efc9` na bazie `c1297d8`), soczewki: adversarial, edge-case-hunter (claims = ten plan), verification-gap, każda bez wglądu w Review Triage Log wyżej. Treść: diff kodu z dokumentami; soczewki edytorskie nie dotyczą. 34 ustalenia: 14 adversarial, 16 edge-case-hunter, 4 verification-gap.

Odpowiedzi na `also_consider`:
- **`verify` przy zalogowanej kopii z bramką profilu:** spełniony (decyzja 2026-11-13 (auto), Review 8.1). Pole Netflixa było nieosiągalne w regułach sond (bramki profilu nie klikamy), więc to ten sam przypadek co „bez zalogowanego Netflixa”: pomiar na lokalnej stronie z `input` w tym samym Edge w `--kiosk`, plan to nazywa (Design Notes, Auto Run Result), powtórka idzie do 8.4 (DW-222). Pomiary każdego punktu dla obu technik, droga i technika są w planie, a poprawka AD-9 jest w tym samym commicie co plan.
- **AD-9 „Pomiar [ticket 8.1]” i DW-220–DW-222 kontra `probes/osk-overlay-results-*.json`:** liczby się zgadzają (5/5 `rootIsOverlay`, rogi ±0 px, `M5.outside` 3/3, WPF 0 aktywacji i `mouseActivate` 3, WebView2 `WM_ACTIVATE` 1 / `WM_SETFOCUS` 1, start 2413 ms, 343,9 MB). Za mocne były: „po Home aktywacja wraca do nakładki” (dane: `activated` zostaje 1, tylko `setFocus` 1→2), przyczyna `WM_MOUSEACTIVATE` jako fakt (to wniosek), utrzymanie foreground po Home (runner sam woła `fg`), koszty WPF bez zastrzeżenia o Segoe UI. Poprawione niżej. Reguł Winstona z `4204ac7` (wyjątek AD-2, „Panel OSK w WPF”) poprawki nie zmieniają.
- **DW-223/DW-224 z `master`:** zachowane bez zmian (`git diff master HEAD -- deferred-work.md` nie usuwa żadnej linii).
- **Okno w osobnym procesie, Netflix, `pt` przy clipie, inna skala:** ryzyka zostają w 8.4, 8.6 i DW-11; poprawki niżej doprecyzowują, co dokładnie ma zmierzyć 8.4 i co jest niemierzalne na UM760.

Triaż (format: `[decyzja]` (soczewka) ustalenie — powód):
- `[patch]` (adversarial, verification-gap) DW-220 opiera się na przesłance „`pt` hooka daje fokus”, którą AD-9 „Wskaźnik” z `4204ac7` wyklucza, i wskazuje `InputHub.cs` — przepisane `location` i `reason`: bramka połykania kliku `InputPolicy.OnPointer` z `pt` z `PointerInput.cs`, ostrzeżenie, że przycięcie `pt` w `PointerInput` wyłączy bramkę, testy na szwie dla 8.6.
- `[patch]` (adversarial) nieaktualna `location` DW-220 po scaleniu 8.2 — w tej samej poprawce.
- `[patch]` (verification-gap, edge-case-hunter, adversarial) „po Home aktywacja wraca do nakładki” mocniej niż dane, przyczyna `WM_MOUSEACTIVATE` niezmierzona — AD-9 „Pomiar” i DW-221 `reason`: ponowny `WM_SETFOCUS` bez nowego `WM_ACTIVATE` między M4 a M6(a), przyczyna jako wniosek, liczniki narastające.
- `[defer]` (verification-gap) narastające liczniki: M6(a) WebView2 dziedziczy porażkę z M4 — technika i tak odpada na M4; poprawka runnera w DW-225 (1).
- `[patch]` (verification-gap) WPF mierzony z Segoe UI, koszty bez TTF Roboto Flex — zastrzeżenie w AD-9 „Pomiar”.
- `[patch]` (verification-gap) styl okna nie jest zapisany w wynikach — AD-9 „Pomiar”: styl wynika z kodu `OverlayWindow.cs`; zapis w runnerze: DW-225 (2). Tekst „Zmierzone w 8.1” w regule Winstona bez zmian (reguła „Zmiana AD w budowie”).
- `[patch]` (adversarial) foreground po Home narzuca runner (`fg`, Alt + `SetForegroundWindow`) — AD-9 „Pomiar” i Update DW-40: M6 sprawdza liczniki nakładki i fokus pola; utrzymanie foreground na ścieżce produktu w 8.4 (DW-222).
- `[patch]` (edge-case-hunter) „≤ 4 ms” to czas od odpowiedzi `Input.insertText` — doprecyzowane w AD-9.
- `[patch]` (adversarial) pamięć 141 / 344 MB to procesy sondy z oknem zastępczym — AD-9: podział 139 MB + 205 MB w 6 procesach `msedgewebview2`, koszt w App niezmierzony.
- `[patch]` (adversarial) prototyp pokazuje okno przez `Show()`/`Hide()` i synchroniczne `SetWindowPos`, a hover bierze z `MouseEnter`, wbrew regułom „Panel OSK w WPF”, choć jest „referencją zachowania” — zastrzeżenie w AD-9 „Pomiar”, ścieżka produktu i jej czasy w 8.4. (edge-case-hunter: hover z `MouseEnter` — ta sama poprawka.)
- `[patch]` (adversarial) n = 1 przebieg dowodowy — zapisane w AD-9; Home co najmniej 3 razy w przebiegu 8.4 w DW-222.
- `[patch]` (adversarial, edge-case-hunter) `selection` w pliku Netflixa to werdykt lokalny, „nie dotyczy” liczone jako zaliczenie — AD-9 i DW-222; runner: DW-225 (3).
- `[patch]` (adversarial) DW-222 wymienia tylko M2/M3, choć tytuł mówi M1–M4, M6 — `reason` wymienia M1–M4 i M6 na oknie produktu; `verify` wpisu 4 tego nie wymaga: Open w handoffie.
- `[patch]` (adversarial) DW-222 `severity: low` bez warunku zamknięcia — `medium`; zamyka go tylko pomiar na prawdziwym polu, kolejne „nie dotyczy” przenosi go do odbioru UM760.
- `[patch]` (adversarial) DW-11: inna skala niemierzalna na UM760 (jeden ekran) — Update DW-11 mówi to wprost i daje 8.6 dwie drogi.
- `[defer]` (adversarial, edge-case-hunter) decyzja „verify spełniony stroną lokalną” leży tylko w planie, nie w `description` wpisu 1 ani w Notes epiki — zapisana wyżej z datą (auto); przeniesienie do `tickets.toml` należy do Build leada (Open w handoffie).
- `[defer]` (adversarial) `description` wpisu 1 mówi „panel w WPF przechodzi wszystkie punkty”, a M5 = false — tekst ticketu prowadzi Build lead (Open w handoffie).
- `[defer]` (adversarial) kopia zalogowanego profilu w `%TEMP%` także dla scenariusza lokalnego, zostaje po twardym przerwaniu — DW-225 (7); po przebiegu dowodowym `cleanup.profileCopyRemoved: true`, a w `%TEMP%` nie ma katalogów `osk-overlay-probe-*` (sprawdzone 2026-11-13).
- `[defer]` (edge-case-hunter) `Cdp.send` bez limitu czasu — DW-225 (4).
- `[defer]` (edge-case-hunter) przesunięcie odpowiedzi prototypu po timeoucie — DW-225 (4).
- `[defer]` (edge-case-hunter) `EPIPE` na stdin prototypu — DW-225 (4).
- `[defer]` (edge-case-hunter) osierocony prototyp po timeoucie `ready` — DW-225 (4).
- `[defer]` (edge-case-hunter) `unclip` M5 poza `finally` — DW-225 (4); w dowodzie `cleanup.clip.unclipped: true`.
- `[defer]` (edge-case-hunter) `cleanup()` rzucający w `finally` — DW-225 (4).
- `[defer]` (edge-case-hunter) zapis wyników do `probes/` po wczesnej porażce albo z `--skip-netflix` nadpisuje dowód — DW-225 (5).
- `[defer]` (edge-case-hunter) M4 może przejść z pominiętymi ruchami — DW-225 (6); w dowodzie żaden ruch ani klik nie ma `skipped: true`.
- `[defer]` (edge-case-hunter) M2 nie liczy `webViewGotFocus` — DW-225 (6); WebView2 i tak odpada, a WPF nie ma WebView2.
- `[reject]` (edge-case-hunter) LL hook zdjęty po `LowLevelHooksTimeout` daje stary `pt` — dowód M5 ma rogi ±0 px i trzy różne cele `outside` równe `pt`, czego stary `pt` by nie dał; brak kosztu do odroczenia.
- `[reject]` (edge-case-hunter) `OnWebMessage` rzuca przy zniekształconej wiadomości — wiadomości wysyła tylko własny `panel.html`, a `errors` przebiegu są puste; WebView2 odpadł i nie trafia do produktu.
- `[reject]` (edge-case-hunter) `Descendants` liczy procesy z ponownie użytym PID rodzica — w dowodzie 6 dzieci to `msedgewebview2` środowiska sondy; technika i tak odpada na M4, a liczba nie wpływa na wybór.

Sprawdzone bez ustalenia (verification-gap): prototyp nie wpływa na `dotnet test` — projekt nie jest w `MediaStation.slnx`, a jedyny test skanujący `tools/**/*.csproj` (brak Playwright) przechodzi.

Łatki zmieniają tylko tekst (AD-9 „Pomiar”, DW-11, DW-40, DW-220, DW-221, DW-222, nowy DW-225, ten plan). Prototyp i wyniki są bez zmian, więc stary pomiar dalej jest dowodem i nowy przebieg na żywej maszynie nie był potrzebny.

Weryfikacja po łatkach (UM760):
- `git diff HEAD -- tools _bmad-output/initiative-mediastation-mvp/architecture-mediastation/probes` → pusto.
- `dotnet build tools/osk-overlay-probe/osk-overlay-probe.csproj -c Release` → 0 ostrzeżeń, 0 błędów.
- `node --check tools/osk-overlay-probe/run.mjs` → 0.
- `git grep -n "czeka na architekturę\|Winston wybiera"` w architekturze → pusto.
- Merge check `dotnet test` → 3016 passed, 0 failed, 0 skipped. Inne merge checks nie dotyczą: gałąź nie zmienia `web/` ani `tools/*.ps1`.
- `git diff master HEAD -- deferred-work.md` → same dodania; DW-223 i DW-224 jak na `master`.

## Design Notes

Pomiary (każdy dla obu technik; M3 i M6 też na Netflixie):
- **M1 widoczność:** po `show` `WindowFromPoint` 5 punktów → `GA_ROOT` = nakładka; zrzut.
- **M2 fokus:** przed/po `show` i po każdym kroku: foreground root = Edge, `document.hasFocus()` = true, `document.activeElement === pole` (porównanie w stronie, bez tekstu pola), liczniki aktywacji nakładki = 0.
- **M3 `insertText`:** przy widocznej nakładce `Input.insertText('b')` → wartość pola kończy się `b`, `q` w `location.search` = oczekiwane (Netflix: `/search?q=ab` w ≤ 3 s).
- **M4 kursor:** 5 ruchów `SendInput` i 3 kliki w klawisze → panel zalogował hover i klik, M2 bez zmian, potem M3 jeszcze raz.
- **M5 DPI:** ruch do `(left,top)` i `(right−1,bottom−1)` z `GetWindowRect` → `pt` hooka i `GetCursorPos` równe celowi (±1 px); `clip` = `ClipCursor(rect)`, ruch poza → kursor i `pt` w prostokącie, `GetClipCursor` = rect; `unclip`. Inna skala niż systemowa: nie dotyczy (jeden monitor), zostaje w DW-11 dla wpisu 6.
- **M6 Home i powrót:** (a) `hide` → `standin show` (pełnoekranowe zwykłe okno prototypu na wierzchu) + `minimize` Edge → `restore` + `fg` Edge, `standin hide` → `show` → M1, M2; (b) to samo z nakładką widoczną cały czas, bez ponownego `show` → M1.

Reguła wyboru (auto): droga = nakładka, gdy co najmniej jedna technika spełnia M1–M4 i M6(a); M5 rozbieżny to ustalenie dla wpisu 6, nie porażka drogi. Technika: odpada każda z niespełnionym punktem; gdy obie przechodzą, WebView2 (tokeny i Roboto Flex z `web/shell`, AD-2: UI w WebView2), chyba że jego ciepłe `show`→rysowanie > 300 ms — wtedy WPF.

## Verification

**Commands:**
- `dotnet build tools/osk-overlay-probe/osk-overlay-probe.csproj -c Release` -- expected: 0 ostrzeżeń, 0 błędów.
- `node tools/osk-overlay-probe/run.mjs` -- expected: kod 0, oba pliki wyników zapisane.
- `powershell -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='msedge.exe'\" | ? CommandLine -match 'remote-debugging-port=9224'"` -- expected: pusto po przebiegu.
- Re-drive (bez nowego pomiaru, więc bez `run.mjs`): `dotnet build tools/osk-overlay-probe/osk-overlay-probe.csproj -c Release` -- expected: 0 ostrzeżeń, 0 błędów; `node --check tools/osk-overlay-probe/run.mjs` -- expected: kod 0; merge check `dotnet test` (`_bmad/custom/fp-orchestrator.toml`; gałąź nie zmienia `web/` ani `tools/*.ps1`, więc inne checki nie dotyczą) -- expected: 0 failed; `git grep -n "czeka na architekturę\|Winston wybiera" -- _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- expected: pusto.

**Manual checks (if no CLI):**
- Zrzuty `probes/osk-overlay-shots/*.png`: panel nakładki widoczny nad kioskiem przed i po Home/powrocie, dla obu technik.

## Auto Run Result

### Re-drive (2026-11-13 (auto), ran on UM760 MEDIASTATION / F7BSI / EliteMini Series)

Status: built. Zastępuje wynik próby 1 niżej.

**Zmiana:** praca spike'a z `47ea347` przeniesiona na gałąź `ticket/8.1-nakladka-osk-nad-edge-w-kiosk-i-technika-rysowania-2` (baza `master` `c1297d8`) bez nowego pomiaru. Droga = **nakładka**, technika panelu = **WPF**, przyjęta przez architekturę (`4204ac7`, AD-2 „Wyjątek: panel OSK w WPF”, AD-9 „Panel OSK w WPF”). AD-9 „Pomiar [ticket 8.1]” odsyła do tej decyzji zamiast na nią czekać, a DW-221 jest zamknięte.

**Pliki:**
- `tools/osk-overlay-probe/*`: prototyp (exe WPF i runner Node), bez zmian względem `47ea347`.
- `architecture-mediastation/probes/osk-overlay-results-{local,netflix}.json`, `probes/osk-overlay-shots/*.png`: wyniki i zrzuty z UM760, bez zmian.
- `architecture-mediastation.md`: punkt AD-9 „Pomiar [ticket 8.1]” z odsyłaczem do „Panel OSK w WPF” i dwiema poprawkami z przeglądu (M5 poza „wszystkimi punktami”, różne miary czasu pokazania).
- `.memlog.md`: wpis `event` z `47ea347` i wpis `event` re-drive.
- `deferred-work.md`: Update w DW-11 i DW-40, nowe DW-220 i DW-222 (otwarte), DW-221 `done 2026-11-13` z Update; DW-223 i DW-224 z `master` bez zmian.
- Plan: daty, route, decyzja, sekcja re-drive, weryfikacja i Triage Log.

**Przegląd (thorough, 4 soczewki):** 47 ustaleń, 0 high i 0 medium, 37 low, 10 false.
- Łatki (2 wpisy low): „wszystkie punkty” → „wszystkie punkty reguły wyboru (M1–M4 i M6; M5 to DW-220)” w AD-9, DW-221 i DW-222; zastrzeżenie w AD-9, że czasy pokazania WPF i WebView2 to różne miary.
- Odroczonych 0.
- Odrzucone low: strażniki runnera spike'a dla stanów, których nie było w dowodzie (`errors` puste, flagi podróży Home true, `pt` ±0 px); `lockHolder()` ostrzejszy niż AGENTS.md (odmawia częściej); edycje planu tej budowy.
- Odrzucone false: dziesięć ustaleń, każde z obaleniem w Triage Log.
- `followup_review_recommended: false`: nie było łatki `high` ani dwóch `medium`.

**Weryfikacja:**
- `git diff 47ea347 HEAD -- tools/osk-overlay-probe _bmad-output/initiative-mediastation-mvp/architecture-mediastation/probes` → pusto.
- `dotnet build tools/osk-overlay-probe/osk-overlay-probe.csproj -c Release` → 0 ostrzeżeń, 0 błędów.
- `node --check tools/osk-overlay-probe/run.mjs` → 0.
- Merge check `dotnet test` → 3016 passed, 0 failed, 0 skipped, przed łatkami i po nich (`--no-build`, bo łatki zmieniły tylko dokumenty). Inne merge checks nie dotyczą: gałąź nie zmienia `web/` ani `tools/*.ps1`.
- `git grep "czeka na architekturę|Winston wybiera"` w architekturze → pusto.
- Odmowa runnera przy zajętym porcie 9224 (atrapa CDP) → kod 2, bez Edge i bez prototypu.

**Ryzyka rezydualne:**
- Pole Netflixa nie było mierzone (bramka profilu, DW-222 → 8.4).
- `pt` hooka przy `ClipCursor` (DW-220 → 8.6).
- Monitor o innej skali (DW-11 → 8.6).
- Spike mierzył okno w osobnym procesie, a 8.4 powtarza M1, M2, M4 i M6 na oknie produktu (AD-9).
- Niezależny przegląd (`risk` high) zostaje dla osobnej sesji Review.

### Próba 1 (`47ea347`)

Status: blocked (2026-11-13 (auto), ran on UM760 MEDIASTATION / F7BSI / EliteMini Series).
Blocking condition: droga = nakładka zmierzona i zapisana w AD-9 (punkt „Pomiar [ticket 8.1]”); technika panelu z reguły planu (WPF) przeczy AD-2 („WPF jest wyłącznie pustym hostem okna dla WebView2”), a sprzeczność z innym AD idzie przez architekturę (Consistency Conventions, „Zmiana AD w budowie”). Pytanie do Winstona (DW-221): wyjątek AD-2 dla panelu OSK w WPF (z TTF Roboto Flex) albo pomiar WebView2 przez `CoreWebView2CompositionController` tym samym runnerem. Potrzebne przed startem wpisu 8.4; wpisy 4–7 nie idą do re-slice, bo droga się nie zmienia.
Weryfikacja: `dotnet build tools/osk-overlay-probe/osk-overlay-probe.csproj -c Release` 0 ostrzeżeń / 0 błędów; `node tools/osk-overlay-probe/run.mjs` kod 0; po przebiegu brak Edge na 9224 i procesu prototypu, clip zwolniony. Wewnętrzny przegląd step-04 nie uruchomiony: halt przed przeglądem, bo wynik czeka na decyzję architektury; niezależny przegląd (`risk` high) zostaje dla sesji Review po decyzji.
