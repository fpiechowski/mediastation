---
title: 'OSK w Plexie i UI Moonlighta: przycisk Klawiatura i wpisywanie samym pilotem'
type: 'feature'
ticket: '10'
created: '2026-11-25'
status: 'in-progress'
baseline_revision: 'c8992a5c46d5ea178fdc6ef3139820d062cbcd56'
route: 'full'
route_source: 'pinned'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: ['oversized']
deferred: []
---

<intent-contract>

## Intent

**Problem:** Pytanie otwarte epiki (spec, Open Questions „OSK w aplikacjach natywnych”; DW-248) nie ma dowodu: czy nakładka OSK działa nad pełnoekranową aplikacją natywną i czy znaki `SendInput` Unicode (z polskimi) oraz `VK_BACK` docierają do pola Plexa i UI Moonlighta. Dotąd jedynym dowodem jest Notatnik, a kontrola na żywo `-Target foreground` nie pisze frazy z `verify` ani nie zna UI Moonlighta.

**Approach:** Routing `Keyboard` w `app` + `native`/`moonlight` (`ShowOsk{ foreground(hwnd) }`, bez `hwnd` `none`) istnieje od 8.25, a pomiar planu pokazał, że nakładka i znaki działają nad pełnoekranowym UI Moonlighta, więc produkt zostaje bez zmian, a fallback AD-9 (okno bez ramki z `apps.json`) nie jest budowany. Wpis dokłada test domykający w Core, ścieżki D-pada w fiksturze sprawdzanej przez model panelu produktu, scenariusz Notatnika z frazą „pamiętniki wampirów” i nowy scenariusz `-App moonlight` kontroli `tools/check-osk-netflix.ps1 -Target foreground` (adres hosta w oknie „Dodaj komputer” prawdziwego klienta bez sesji, pomiar nakładki nad pełnym ekranem), a wynik zapisuje w Notes epiki, w spec i w DW-248.

## Boundaries & Constraints

**Always:** Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series; komenda z AGENTS.md, 2026-11-25, Plan 10.10). Plex nie jest zainstalowany (stwierdził to Build lead 2026-11-25), więc jego część biegnie na stand-inie (Notatnik na własnym pliku), a Plex na UM760 i parowanie są w odbiorze epiki (Done when 5). Kontrola pisze tylko do własnego pliku Notatnika i do pola „Dodaj komputer” klienta Moonlight uruchomionego przez produkt z kafelka `native` (bez `stream`). Nie paruje, nie zatwierdza dialogu i nie dodaje hosta. Lista hostów klienta po przebiegu jest taka jak przed nim; gdy się zmieni, kontrola ją przywraca i zgłasza problem. Log aplikacji, pliki JSONL dowodów i wyjście kontroli nie zawierają wpisywanego tekstu: porównania zapisują tylko długość i zgodność (AD-9, AD-13). Tekst piszemy małymi literami, bo OSK nie ma Shift (EXPERIENCE → OSK: QWERTY, „Usuń”, „Spacja”, „123”, „Gotowe”, warianty PL). Adres to `192.0.2.10` (TEST-NET-1, RFC 5737: nieosiągalny z założenia). Zapisy w Notes, spec i DW po polsku, z datą i `(auto)`, z „ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)”. Nowe DW od DW-316 (sprawdzić rejestr). Kod, komentarze i wyjście skryptów po angielsku.

**Never:** Zmiana `src/` (routing, port, sink, host): pomiar planu nie wykazał wady, a każdą zmianę produktu robi dopiero Dev #2 po porażce E2E. Budowa fallbacku AD-9 (tryb okna bez ramki, pole w `apps.json`, obsługa w `NativeAppHost`), skoro nakładka działa nad pełnym ekranem; `wScan` dla `VK_BACK` (DW-248 Update), skoro `VK_BACK` z `wScan` 0 kasuje w polu Qt. Zmiana AD-8 i AD-9 (wynik idzie do Notes i spec, reguła fallbacku zostaje). OSK w sesji streamu i kafelek `moonlight` ze strumieniem (Non-goals; host `alder` wyłączony). Zmiana ustawień klienta Moonlight (`uidisplaymode` i inne). Klawisz do okna osoby: Moonlight albo MediaStation działające przed startem kontroli dają exit 2, nie `taskkill`. Zmiana przebiegu `-Target web`, funkcji sceny web (`Get-PanelPoints`, `Assert-M1`) ani `merge_checks`; poprawki DW-313 i DW-314 (zostają `open`). Kopiowanie bloków z `foreground.ps1` lub `check-native-tracer.ps1` zamiast wspólnych helperów. `hitl = true`; zmiana statusu wpisu 10 w `tickets.toml` (Ticket lead).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Klawiatura nad oknem natywnym | `app` + `native` albo `moonlight`, `hwnd` znany | `ShowOsk{ foreground(hwnd) }`, routing `osk`; drugie `Keyboard`: `HideOsk` tego `showId` i routing `app` z typem aplikacji; potem żadnego `SendOskAction` | brak |
| Bez okna | `hwnd` 0 albo nieznany | `ShowOsk{ none }`, `oskOpened field=false` | brak |
| Fraza w Notatniku | OSK nad Notatnikiem, ścieżka `fg-phrase-walk` | dokument = znacznik F3 + „ pamiętniki wampirów”; `foregroundTextSent` +20 | dokument inny: FAIL z długością i zgodnością |
| Adres w UI Moonlighta | dialog „Dodaj komputer”, ścieżka `ml-address-walk` | wartość pola (UIA) = `192.0.2.10`; `foregroundTextSent` +10 | inna wartość: FAIL z odnośnikiem DW-248 (litery) |
| Polski znak i „Usuń” w Qt | dalsze ścieżki `ml-address-polish-walk`, `ml-address-polish-delete-walk` | `192.0.2.10ł`, potem `192.0.2.10`; +1 `type`, +1 `erase` | `ł` nie doszło albo „Usuń” nie skasowało: osobne FAIL dla znaku i dla kasowania (DW-248) |
| Nakładka nad pełnym ekranem | okno klienta = prostokąt monitora, bez `WS_CAPTION` | 5 z 5 punktów OSK trafia w okno OSK, punkt 20 px nad nią w Moonlighta, foreground bez zmian | okno klienta nie jest pełnoekranowe: krok nakładki not applicable z wartością `uidisplaymode` |
| Dialog się nie otworzył | Ctrl+N bez pola `Edit` z fokusem w 5 s | kroki M3-M5 nie biegną | not applicable z powodem w dowodzie, exit 2 |
| Lista hostów zmieniona | odcisk (`size`, zbiór `uuid`, zbiór `manualaddress`) inny po przebiegu | przywrócenie kopii `reg import`, FAIL „host list changed” | kopia `.reg` tylko w `%TEMP%`, usuwana w `finally` |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs:116-124` (`OnKeyboardInApp`), `:133-149` (`OpenOsk`), `:181-184` (zamknięcie `Keyboard`) -- zachowanie z `verify` już jest; bez zmian.
- `tests/MediaStation.Core.Tests/OrchestratorOskTests.cs:143-195` -- istniejące testy `Keyboard` nad `native`/`moonlight` z `hwnd` i bez (`Foreground(orchestrator, Plex, hwnd)`, `StartedWith(WebAndMoonlight())`, `NativeWithOsk` :66, `AssertRouting`); `:255-259` zamknięcie nad `native`. Tu dochodzi test domykający.
- `tests/MediaStation.Core.Tests/WindowOskPortTests.cs:420` (`A_deletion_and_a_foreground_character_queued_before_a_hide_write_nothing`) -- część „po `HideOsk` nic nie trafia do aplikacji” po stronie portu, bez zmian; `:796-845` (`ReplayWalks` czyta `tools/fixtures/osk-replay-walks.json`, `:829` `Assert.Equal(13, ...)`, test `The_walks_of_the_powershell_replay_port_give_the_same_text_in_the_panel_model` puszcza ścieżki przez model panelu produktu).
- `tools/fixtures/osk-replay-walks.json` -- 13 ścieżek `{name, walk, expect}`; słowa ścieżki: `up down left right ok long-ok repeat-*`. Panel startuje na warstwie liter z fokusem na `q` przy każdym pokazaniu (`OskPanelController.Show` → `_model.Reset()`, `src/MediaStation.App/Shell/OskPanelController.cs:114-119`). Układ i warianty: `Get-OskReplayText` (`tools/MediaStation.Checks.psm1:338-463`): litery `qwertyuiop`/`asdfghjkl`/`zxcvbnm`+Usuń/warstwa, Spacja, Gotowe; symbole `1234567890`/`@._-`/Usuń/warstwa, Spacja, Gotowe; klawisz warstwy przenosi fokus na pierwszy klawisz ostatniego rzędu; warianty `e→ę`, `o→ó`, `l→ł` (long OK, potem OK).
- `tools/check-run-entries.ps1:235-262` -- przypadki fikstury przez `Get-OskReplayText`; `:254` `Report ... 'replay-fixture-cases' -Expect '13'`.
- `tools/check-osk-netflix.ps1` -- `param` :155-164 (`[ValidateSet('web','foreground')]$Target`), typ `OskCheck.Native` :199-230 (`WindowFromPoint`, `GetWindowRect`, `GetAncestor`, `GetWindowLong`), `$GA_ROOT` :233, `Stop-CouldNotRun` :265 (exit 2), `Stop-NotApplicable` :267-272, `Problem` :274, `Enter-Step` :280, dispatch :290-293 (dot-source `check-osk-netflix\foreground.ps1`, `exit (Invoke-ForegroundScenario)`) przed preflightem web. Wzór hit-testu nakładki: `Get-PanelPoints`/`Assert-M1` :579-611 (pięć punktów 0.5/0.5, 0.1/0.15, 0.9/0.15, 0.1/0.85, 0.9/0.85 i punkt 20 px nad panelem) -- tylko wzór, bez zmian (scena web).
- `tools/check-osk-netflix/foreground.ps1` -- `$FgMarker` :11, `$FgPolish` :13, typ `OskForeground.Win` :17-108, helpery `Get-Foreground` :112, `Get-FgKeyCode` :119, `Get-FgCount` :130, `Get-FgOskOpen` :135, `Get-FgDocument` :137, `Assert-FgOwnDocument` :144, `Assert-FgDocument` :150, `Press-FgKey` :160, `Invoke-FgWalk` :171, `Invoke-FgPerMonitor` :181, `Get-FgOskRect` :202, `Send-FgChord` :206, `Open-FgOsk` :218, `Close-FgOsk` :236, `Wait-FgForeground` :258; `Invoke-ForegroundScenario` :285: preflight :307-327 (lock, `.restore-bak`, MediaStation/Notatnik już działa → exit 2, `id` z wpisu `native` sampla, `input.json`, `$fgVks`), tymczasowy `apps.json` :336-342, F1 :344-368 (OSK hwnd z `oskWindowCreated` :351), F2 :370-374, F3 :376-416 (ścieżki ręczne, licznik `foregroundTextSent` = 6), F4-F6 :418-575, sprawdzenia końcowe :577-598 (wyciek znacznika i `ą` w logu i JSONL, `oskWindowActivated`, `inputInjectionShutdownTimedOut`, `oskTextDropped` = 0, brak nieoczekiwanych `warn`/`error`), werdykt :600-647, `finally` :605-619.
- `tools/MediaStation.Checks.psm1` -- `Get-MoonlightClientPath` :640 (`moonlightExe` z `settings.json` albo `%ProgramFiles%\Moonlight Game Streaming\Moonlight.exe`), `Wait-For` :83, `Get-RunEntriesSince` :712, `Send-ShellTileKey` :694, `Send-AppMenuKey` :704, `Save-Evidence` :212, `Wait-ForegroundLock` :313; eksport :723. Nowych eksportów ten plan nie wymaga; gdyby doszły, `$moved` w `tools/check-checks-module.ps1:72` i przypadek `Report`.
- `tools/check-native-tracer.ps1` -- kształt kafelka `native` (`{type, id, category, title, icon, exe, args}`, :161) i zapis/przywrócenie `apps.json` (:164-167, :313-315); bez zmian.
- `src/MediaStation.Core/Config/AppIdRule.cs:12` (id kebab-case) i `ConfigValidation.cs` (ścieżka `exe` tylko co do kształtu) -- wpis `native` z `Moonlight.exe` przechodzi walidację. `NativeAppHost` (`src/MediaStation.App/Hosts/Native/NativeAppHost.cs`) bierze okno drzewa procesu (`WindowTreePicker`, `windowClass: null`), `Stop` = `WM_CLOSE`, po 5 s zabicie drzewa.
- Fakty klienta Moonlight 6.2.0 na UM760 (pomiar planu 2026-11-25, sondy w `%TEMP%\plan1010probe\`): okno UI `Qt6120QWindowIcon`, styl `0x96080000` (`WS_POPUP`, bez `WS_CAPTION`), prostokąt 0,0-3840,2160 = monitor, bo `HKCU\Software\Moonlight Game Streaming Project\Moonlight` `uidisplaymode` = 2 (pełny ekran); Ctrl+N (`StandardKey.New`) otwiera dialog „Dodaj komputer” (UIA: `Window` `NavigableDialog` w tym samym oknie najwyższego poziomu, przyciski `OK` i `Anuluj`, `Edit` `TextField_QMLTYPE_*` z `HasKeyboardFocus` i `ValuePattern`); przyciski paska narzędzi nie mają nazw UIA; Esc zamyka dialog, `CloseMainWindow` kończy klienta; lista hostów: klucz `...\Moonlight\hosts` (`size` = 1, podklucze `1..n` z wartościami `uuid`, `manualaddress`, `srvcert`). W `input.json` sampla Esc to `back` źródła `keyboard`, więc kontrola nie zamyka dialogu klawiszem Esc.
- `_bmad-output/initiative-mediastation-mvp/spec-mediastation/spec-mediastation.md:200` (Open Questions, „OSK w aplikacjach natywnych”); `.../tickets/epic-moonlight-native/epic-moonlight-native.md` (Notes, pierwszy punkt to to pytanie); `.../deferred-work.md:2568` (DW-248), `:2591` (DW-250); ostatni numer DW-315.

## Tasks & Acceptance

**Execution:**
- [ ] `tests/MediaStation.Core.Tests/OrchestratorOskTests.cs` -- teoria `Keyboard_opens_and_closes_the_keyboard_over_a_native_or_moonlight_window_and_nothing_follows_the_hide` (`native` przez `Plex`, `moonlight` przez `StartedWith(WebAndMoonlight())`): `Keyboard` → `ShowOsk{ foreground(hwnd) }`; drugie `Keyboard` → `HideOsk` z tym `showId` i routing `app` z typem aplikacji; następne `Ok` i `Down` (`press`) nie dają `SendOskAction` -- domyka `verify` na poziomie Orchestratora obok istniejących testów :143-195 i portu :420.
- [ ] `tools/fixtures/osk-replay-walks.json`, `tests/MediaStation.Core.Tests/WindowOskPortTests.cs:829`, `tools/check-run-entries.ps1:254` -- cztery nowe ścieżki: `fg-phrase-walk` (expect „ pamiętniki wampirów”: Spacja, potem fraza, z panelu świeżego), `ml-address-walk` (`192.0.2.10`, przez „123”), `ml-address-polish-walk` (ta sama ścieżka i dalej: powrót na litery, `l` long OK, OK → `192.0.2.10ł`), `ml-address-polish-delete-walk` (poprzednia i dalej „Usuń” → `192.0.2.10`); liczba 13 → 17 w obu miejscach; w `check-run-entries.ps1` przypadek, że każda ścieżka `ml-` zaczyna się od słów poprzedniej -- jedna lista dla repliki PowerShell i modelu panelu produktu, więc błędna ścieżka pada w `dotnet test` i w `check-run-entries.ps1`, nie dopiero na żywo.
- [ ] `tools/check-osk-netflix/foreground.ps1` -- krok F3p po F3: F2 zamyka OSK (`oskClosed reason=keyboard`), F2 otwiera ją znowu (`oskOpened field=true`, świeży panel), ścieżka `fg-phrase-walk` czytana z fikstury po nazwie; dokument = `$FgMarker` + „ pamiętniki wampirów”, `foregroundTextSent` +20, `textInsertDropped` +0, foreground Notatnika bez zmian; F4-F6 porównują z dokumentem po F3p; sprawdzenie wycieku końcowego obejmuje też `pamiętniki`, `ę`, `ó` (dosłownie i jako `ę`, `ó`); funkcja czytająca ścieżkę fikstury po nazwie (`Get-FgFixtureWalk`) w tym pliku, bez kopii `Steps` z `check-run-entries.ps1`.
- [ ] `tools/check-osk-netflix.ps1` -- parametr `[ValidateSet('notepad','moonlight')][string]$App = 'notepad'`; `-App moonlight` przy `-Target web` → exit 2 „-App applies to -Target foreground only”; przy `-Target foreground -App moonlight` dot-source `foreground.ps1` (helpery) i `check-osk-netflix\moonlight-ui.ps1`, `exit (Invoke-MoonlightUiScenario)`; Synopsis, `.DESCRIPTION` i opis parametru (bez sekwencji ucieczki z backtickiem, por. Review Triage Log 10.9).
- [ ] `tools/check-osk-netflix/moonlight-ui.ps1` (nowy) -- `Invoke-MoonlightUiScenario` na helperach `foreground.ps1` i modułu (UIA przez `UIAutomationClient`/`UIAutomationTypes`). Preflight (exit 2 „could not run”): lock, osierocony `.restore-bak`, działa MediaStation, działa `Moonlight.exe`, brak klienta (`Get-MoonlightClientPath`); kopia `reg export` klucza `hosts` do `%TEMP%\mediastation-osk-moonlight-hosts-<id>.reg` i odcisk (`size`, zbiory `uuid` i `manualaddress`); odczyt `uidisplaymode` do dowodu. Tymczasowy `apps.json` z jednym kafelkiem `{type:'native', id:'moonlight-ui', category:'game', title:'Moonlight', icon: ikona wpisu `native` sampla, exe: ścieżka klienta}` z kopią i przywróceniem jak F-scenariusz. Kroki: M1 OK na kafelku, `appWindowAttached` (klasa `Qt*QWindowIcon`), foreground = to okno w 10 s, geometria per-monitor (prostokąt okna = prostokąt jego monitora i brak `WS_CAPTION` → `fullScreen`), zrzut; M2a (informacyjny, nie bramkuje) jedna strzałka w górę i zapis, czy fokus UIA stoi na przycisku `NavigableToolButton`; M2 Ctrl+N (`Send-FgChord`) i w 5 s `Edit` z `HasKeyboardFocus` i pustą wartością, inaczej not applicable; M3 `Open-FgOsk` (`field=true`, `targetKind foreground`), hit-test per-monitor pięciu punktów okna OSK (te same ułamki co `Get-PanelPoints`) → korzeń `GA_ROOT` = okno OSK, punkt 20 px nad OSK → okno klienta, `IsWindowVisible`, foreground bez zmian, zrzut (gdy nie `fullScreen`: hit-test i tak, ale wynik „nad pełnym ekranem” not applicable z `uidisplaymode`); M4 `ml-address-walk`, wartość pola = adres, `foregroundTextSent` +10; M5 reszta `ml-address-polish-walk` (+1, wartość z `ł`) i reszta `ml-address-polish-delete-walk` (+1, wartość = adres), osobne komunikaty dla znaku i kasowania z odnośnikiem DW-248; po M3-M5 foreground i `HasKeyboardFocus` pola bez zmian, `textInsertDropped` +0; M6 F2 zamyka OSK, pole ma fokus, wartość bez zmian; M7 UIA Invoke przycisku `Anuluj`/`Cancel` dialogu (wynik `dialogCancelled` do dowodu, porażka Invoke nie jest FAIL), potem Home i Zamknij z AppMenu jak F6 → `notRunning`, proces klienta zniknął (`graceful` do dowodu), odcisk listy hostów równy wstępnemu (inaczej `reg import` kopii i FAIL). Sprawdzenia końcowe jak w F-scenariuszu, plus wyciek `192.0.2.10` i `ł` (`ł`). `finally`: tylko procesy uruchomione w przebiegu (MediaStation; klient o `rootPid` z `appWindowAttached`: `CloseMainWindow`, 8 s, potem `Stop-Process`), przywrócenie `apps.json`, przywrócenie hostów przy zmianie odcisku, usunięcie kopii `.reg`. Werdykty i kody wyjścia jak F-scenariusz (PASS 0, FAIL 1, not applicable 2).
- [ ] `_bmad-output/initiative-mediastation-mvp/tickets/epic-moonlight-native/epic-moonlight-native.md` -- Notes: „Decision (2026-11-25 (auto), Plan 10.10, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series))”: odpowiedź na pytanie otwarte dla UI Moonlighta (nakładka topmost NOACTIVATE nad pełnoekranowym oknem klienta: hit-test 5/5, foreground bez zmian, piksel nakładki; `SendInput` Unicode z polskimi i `VK_BACK` z `wScan` 0 w polu „Dodaj komputer”; potwierdza krok M3-M5 kontroli w E2E), fallback AD-9 nie budowany i dlaczego, Plex niezainstalowany → Plex w odbiorze (Done when 5), fraza małymi literami (brak Shift), dialog otwierany Ctrl+N (Eliza ustawia pole przed OSK, EXPERIENCE → OSK), dotarcie do dialogu samym pilotem w odbiorze (wynik M2a w E2E).
- [ ] `_bmad-output/initiative-mediastation-mvp/spec-mediastation/spec-mediastation.md:200` -- punkt Open Questions dostaje „Rozstrzygnięte dla UI Moonlighta (2026-11-25 (auto), story 10.10, ran on UM760 …)” z tym samym wynikiem; Plex zostaje do odbioru epiki na UM760.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-248 Update: UI Moonlighta (Qt 6) przyjmuje `VK_PACKET` z polskimi znakami i `VK_BACK` z `wScan` 0 (pomiar planu; kontrola `-App moonlight` M4-M5), poprawka `wScan` niepotrzebna dla Qt; status `open` do Plexa w odbiorze (Done when 5). DW-250 Update: dialog QML klienta jest w tym samym oknie najwyższego poziomu, więc bramka `GA_ROOT` go przepuszcza; część (1) bez zmian, `open`.

**Acceptance Criteria:**
- Given gałąź na UM760, when biegnie `dotnet test` (całe rozwiązanie), then przechodzą wszystkie testy poza opt-in `Dw301_burst_measurement_opt_in`, w tym nowa teoria `OrchestratorOskTests` i 17 przypadków parytetu ścieżek w `WindowOskPortTests`, a `git diff c8992a5 --stat -- src/ web/` jest pusty.
- Given fikstura ścieżek, when biegnie `tools/check-run-entries.ps1` w Windows PowerShell 5.1 i `pwsh`, then każda nowa ścieżka daje dokładnie swój tekst, a ścieżki `ml-` są swoimi przedłużeniami (exit 0).
- Given opublikowana aplikacja i `tools/check-osk-netflix.ps1 -Target foreground` na UM760, when biegną F1-F6 z F3p, then dokument własnego pliku Notatnika zawiera znacznik i „ pamiętniki wampirów” wpisane samym pilotem, F3p ma `foregroundTextSent` = 20, log ma zero `oskWindowActivated` i zero tekstu, a kontrola kończy się exit 0 (F5 not applicable tylko z powodem systemowym, jak w 10.9).
- Given opublikowana aplikacja, klient Moonlight bez sesji i `tools/check-osk-netflix.ps1 -Target foreground -App moonlight` na UM760, when biegną M1-M7, then pole „Dodaj komputer” ma po M4 `192.0.2.10`, po M5 `192.0.2.10ł`, a potem `192.0.2.10` (`foregroundTextSent` 10, 1 i 1), foreground i fokus klawiatury zostają w kliencie, okno OSK jest pod 5 z 5 punktów nad pełnoekranowym oknem klienta, lista hostów jest bez zmian, log nie zawiera adresu ani `ł`, a kontrola kończy się exit 0.
- Given gałąź, when czyta się Notes epiki, Open Questions spec i DW-248, then każdy z nich podaje wynik dla UI Moonlighta (nakładka nad pełnym ekranem, znaki i kasowanie), powód braku fallbacku i to, że Plex zostaje w odbiorze, z datą, `(auto)` i maszyną.

## Implementation Notes

2026-11-25 (auto), Dev 10.10, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Bez zmian w `src/` i `web/` (`git diff c8992a5 --stat -- src/ web/` puste).

- `tests/MediaStation.Core.Tests/OrchestratorOskTests.cs`: teoria `Keyboard_opens_and_closes_the_keyboard_over_a_native_or_moonlight_window_and_nothing_follows_the_hide` (`plex` jako `native` i `moonlight-pc`): `ShowOsk{foreground(hwnd)}` i routing `osk`; drugie `Keyboard` daje `HideOsk` tego samego `showId` i routing `app` z typem aplikacji; potem `Ok` i `Down` nie dają `SendOskAction`.
- `tools/fixtures/osk-replay-walks.json`: cztery ścieżki (`fg-phrase-walk`, `ml-address-walk`, `ml-address-polish-walk`, `ml-address-polish-delete-walk`) wygenerowane przeszukaniem wszerz na kopii automatu `Get-OskReplayText` (jednorazowy skrypt w `%TEMP%`, poza repo), potem sprawdzone przez oba odbiorniki fikstury: `WindowOskPortTests` (17 przypadków przez model panelu produktu) i `tools/check-run-entries.ps1` (17 przypadków przez `Get-OskReplayText`). Liczba 13 → 17 w obu. W `check-run-entries.ps1` dochodzą `fg-phrase-text` i `fg-phrase-length` (fraza = 20 znaków z punktów kodowych), `ml-walks-count` i `ml-walk-extends-*` (każda ścieżka `ml-` zaczyna się od słów poprzedniej); ta sama zależność jest w `WindowOskPortTests` (`The_replay_fixture_pins_the_phrase_and_the_address_and_chains_the_moonlight_walks`).
- `tools/check-osk-netflix/foreground.ps1`: `Get-FgFixtureWalk` (ścieżka po nazwie z fikstury, bez kopii `Steps`), krok F3p (F2 zamyka i otwiera klawiaturę, ścieżka `fg-phrase-walk`, dokument = znacznik + fraza, `foregroundTextSent` +20, `textInsertDropped` +0), F4 porównuje z dokumentem po F3p, końcowe sprawdzenie wycieku obejmuje `pamietniki` z `i` (z punktów kodowych), `wampir` oraz polskie `e` i `o`, dosłownie i jako zapis `\u0119`/`\u00f3`.
- `tools/check-osk-netflix.ps1`: `-App notepad|moonlight` (`-App moonlight` przy `-Target web` to exit 2 przed uruchomieniem czegokolwiek), dot-source `moonlight-ui.ps1`, Synopsis, Description i przykład.
- `tools/check-osk-netflix/moonlight-ui.ps1` (nowy): `Invoke-MoonlightUiScenario` M1-M7 jak w planie: preflight, kopia `reg export` i odcisk listy hostów, tymczasowy `apps.json` z jednym kafelkiem `native`, UI Automation dla pola (fokusowany `Edit`, `ValuePattern`), geometria per-monitor (`OskMoonlight.Win.Measure`), hit-test nakładki ułamkami z `Get-PanelPoints`, anulowanie dialogu przez `InvokePattern`, Home i Zamknij produktu, końcowe sprawdzenie wycieku, `finally` dotykający tylko procesów tego przebiegu i `Restore-MlHosts` (kasuje klucz `hosts` i importuje kopię, dopiero gdy klient zniknął). Liczniki: M4 +10, M5 +1 znak i +1 „Usuń”. Gałęzie not applicable (brak pola dialogu) idą przez `Stop-NotApplicable`; okno niepełnoekranowe zapisuje powód i nie jest porażką.
- Notes epiki, Open Questions spec oraz DW-248 i DW-250 dostały wpisy (pomiar planu; potwierdzenie na żywo to etap E2E). Dev nie potrzebował nowych numerów DW (następny wolny: DW-316).
- Nie uruchomione tutaj, zgodnie z planem: aplikacja, `tools/check-osk-netflix.ps1` na żywo (oba scenariusze), `dotnet publish`.

## Plan Change Log

## Review Triage Log

### 2026-11-25 (auto) — Review pass (Dev 10.10, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series))
- verdicts: 27 findings — high 0, medium 8, low 10, false 8, maybe-false 1
- findings:
  - `[medium]` `[patch]` (blind) fraza fikstury z literówką (`pamętniki`, 19 znaków) — prawda: generator wpisał `pam` + `ę`, bez `i`; poprawione: ścieżka wygenerowana na nowo dla ` pami`+`ę`+`tniki wampir`+`ó`+`w` (20 znaków), przypięta testem `The_replay_fixture_pins_the_phrase_and_the_address_and_chains_the_moonlight_walks` i przypadkami `fg-phrase-text` i `fg-phrase-length` w `check-run-entries.ps1`
  - `[medium]` `[patch]` (blind) słowo wycieku F3p zbudowane z tej samej literówki — ta sama przyczyna; `$FgPhraseWord` to teraz `pami`+`ę`+`tniki`
  - `[false]` `[reject]` (blind) gołe `ę` i `ó` w skanie wycieku mogą dać fałszywą porażkę przy innym polskim tekście w logu — log scenariusza F nie ma polskiego tekstu (skan F3 szuka `ą` tak samo i był zielony w E2E 10.9), plan wymienia te skany; trafienie byłoby prawdziwym wyciekiem albo ustaleniem etapu E2E
  - `[low]` `[patch]` (blind) rejestry podają wyniki jak fakt przed E2E — tekst planu mówi, że to pomiar planu; punkt spec mówi teraz „pomiar planu, potwierdzany w E2E kontrolą ... -App moonlight”
  - `[false]` `[reject]` (blind) nakładkę zmierzono oknem zastępczym — Design Notes planu to mówią, okno ma style produktu, a M3 powtarza pomiar oknem produktu w E2E; intencja niczego tu nie wyklucza
  - `[false]` `[reject]` (blind) plan wewnętrznie niespójny (Auto Run Result, puste logi, lista zadań) — poprawka to edycja planu tego buildu, a Finalize te sekcje wypełnia
  - `[low]` `[patch]` (blind) łańcuch ścieżek `ml-` sprawdza tylko PowerShell — dodane sprawdzenie w Core (`StartsWith` każdej ścieżki `ml-`) w tym samym teście co przypięcie frazy
  - `[false]` `[reject]` (blind) nowy test Keyboard jest cienki (inne zamknięcia, `PointerPolicy`, `targetChanged`) — plan wskazuje dokładnie ten test (verify: po `HideOsk` nic nie trafia do aplikacji); Back, Home i `targetChanged` mają własne testy w tym pliku i w 10.9
  - `[low]` `[reject]` (blind) `-App` obsłużone częściowo (`-App notepad -Target web` przechodzi, brak testu exit 2) — exit 2 jest w Verification planu i został uruchomiony; test wymagałby uruchomienia procesu bez zysku
  - `[medium]` `[patch]` (blind) przywracanie listy hostów kruche (`reg import` scala, podklucz dodany w przebiegu zostaje; import przed wyjściem klienta) — `Restore-MlHosts` kasuje klucz `hosts` i importuje kopię, tylko w `finally` po zatrzymaniu klienta (usuwa też klucz, którego wcześniej nie było); odcisk zostaje taki, jak definiuje plan
  - `[low]` `[reject]` (blind) odpytywanie UIA po drzewie 3840x2160 jest drogie — kilka odpytań na krok w kontroli trwającej minuty; brak wskazanej szkody
  - `[medium]` `[patch]` (edge) fraza 19 znaków zamiast 20 — ta sama przyczyna co pierwszy wiersz
  - `[medium]` `[patch]` (edge) słowo wycieku `pamętniki` — ta sama przyczyna co pierwszy wiersz
  - `[medium]` `[patch]` (edge) `reg import` nie usuwa dodanych podkluczy — ta sama przyczyna co wiersz o liście hostów z soczewki blind; poprawione przez `Restore-MlHosts`
  - `[low]` `[patch]` (edge) przerwany przebieg przy braku klucza `hosts` przed startem zostawia go — ta sama przyczyna; `Restore-MlHosts` usuwa klucz, gdy nie było kopii, w `finally`
  - `[low]` `[patch]` (edge) przywracanie, gdy klient jeszcze działa — ta sama przyczyna; przywracanie przeniesione do `finally` po zatrzymaniu klienta
  - `[low]` `[patch]` (edge) wyjątek UIA w `Get-MlEdit` przerywa przebieg — `Get-MlEdit` łapie go i zwraca `$null`
  - `[maybe-false]` `[reject]` (edge) klient zapisujący hosty wykryte przez mDNS daje fałszywe „host list changed” — gdyby prawdziwe, byłoby low (porażka, którą etap E2E pokaże z licznikami, odcisk wyznacza plan); rozstrzygnie przebieg z wykrywalnym hostem online (na UM760 `alder` jest wyłączony)
  - `[medium]` `[patch]` (gap) nic nie przypina frazy F3p do tekstu ticketu — dodane sprawdzenie w Core i przypadki `fg-phrase-text` oraz `fg-phrase-length`; ta sama przyczyna co pierwszy wiersz
  - `[low]` `[reject]` (gap, inne) logika `moonlight-ui.ps1` na żywo nie ma taniego testu — soczewka sama się zgadza; jej testem jest etap E2E
  - `[low]` `[reject]` (intent) sformułowanie „rozstrzygnięte” opiera się na nakładce zastępczej, potwierdzenie produktu jest w E2E — patrz czwarty wiersz; zapis podaje teraz pomiar planu i kontrolę E2E
  - `[false]` `[reject]` (intent) nowy test jest na poziomie Orchestratora i powtarza zachowanie z 8.25 — zadanie planu prosi właśnie o ten test domykający, część portu to `WindowOskPortTests:420`
  - `[low]` `[reject]` (intent) powierzchnia Moonlighta to samo pole „Dodaj komputer” (bez listy hostów i PIN, dialog przez Ctrl+N, ścieżka pilotem tylko informacyjnie) — tak rozstrzyga plan (Design Notes: Ctrl+N, M2a informacja); parowanie PIN jest w odbiorze epiki
  - `[false]` `[reject]` (intent) stand-in Notatnik nie ma pola wyszukiwania — plan wybrał własny plik Notatnika (scenariusz 10.9), ticket mówi „stand-in notepad.exe”
  - `[medium]` `[patch]` (intent) wierność frazy: 19 znaków, literówka — ta sama przyczyna co pierwszy wiersz
  - `[false]` `[reject]` (intent) asercje logu biegną tylko w kontroli na żywo — tak jest w planie: uruchamia je etap E2E (Verification, `E2E (fp-e2e stage)`)
  - `[false]` `[reject]` (intent) fallback AD-9 nie jest zbudowany — wg planu i pomiaru (Never: bez fallbacku, gdy nakładka działa); Dev #2 buduje go dopiero po porażce E2E

## Design Notes

Pomiar planu (UM760, 2026-11-25, sondy PowerShell w `%TEMP%\plan1010probe\`, klient Moonlight 6.2.0 z `uidisplaymode` 2, poza MediaStation):
- Nakładka: okno WinForms z `WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW` i `SetWindowPos(HWND_TOPMOST, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW)`, czyli style okna OSK produktu (`OskWindowChrome.cs`, `Win32WindowApi.cs:59-71`), nad oknem klienta 3840×2160: `WindowFromPoint` 5/5 na nakładce, punkt nad nią na kliencie, foreground bez zmian, piksel środka nakładki w jej kolorze (rysowana, nie tylko trafiana).
- Znaki: `SendInput` jak `KeyInjector` (`KEYEVENTF_UNICODE`, `wVk` 0; `VK_BACK` z `wScan` 0) do pola dialogu po Ctrl+N: `192.0.2.10` zgodne, `ł` zgodne, `VK_BACK` skasował `ł`, dziewięć znaków `ąćęłńóśźż` zgodne, foreground bez zmian; lista hostów 1 → 1.

Stąd brak zmian produktu: E2E powtarza oba pomiary oknem i sinkiem produktu (M3-M5). Gdyby M3 padł nad pełnym ekranem, rozwiązaniem jest fallback AD-9 (tryb okna bez ramki z `apps.json`) budowany przez Dev #2; gdyby padło kasowanie, `wScan` z `MapVirtualKey(VK_BACK)` (DW-248 Update).

Dlaczego Ctrl+N, a nie D-pad do przycisku „Dodaj komputer”: przyciski paska nie mają nazw UIA, a kontrola nie może zgadywać, który to; Ctrl+N to skrót aplikacji, przechodzi przez hook w trybie `app` jak Ctrl+S w F6, a EXPERIENCE każe Elizie ustawić pole przed otwarciem OSK. M2a tylko zapisuje, czy strzałka w górę daje fokus paska, dla odbioru.

## Verification

**Commands:**
- `dotnet build MediaStation.slnx` -- expected: 0 błędów, 0 nowych ostrzeżeń.
- `dotnet test` -- expected: wszystkie przechodzą poza pominiętym `Dw301_burst_measurement_opt_in`; porażka `ForegroundTextSinkNotepadTests` z komunikatem „could not be put in the foreground”, „is not the foreground” albo „the sink dropped … foregroundMismatch” (DW-310) jest ponawiana tym samym filtrem i zapisywana; „does not hold the burst in order” blokuje (DW-301); każdy inny padający test blokuje (nazwa i 3 powtórzenia).
- `dotnet test tests/MediaStation.Core.Tests --filter "FullyQualifiedName~OrchestratorOskTests|FullyQualifiedName~WindowOskPortTests"` -- expected: zielone, liczba niezerowa, w tym 17 przypadków `The_walks_of_the_powershell_replay_port_give_the_same_text_in_the_panel_model`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1`, to samo z `tools/check-run-entries.ps1`, oraz `pwsh -NoProfile -File` obu -- expected: każdy exit 0 (merge_checks dla `tools/`).
- `pwsh -NoProfile -Command "$e=$null; [void][System.Management.Automation.Language.Parser]::ParseFile('tools/check-osk-netflix/moonlight-ui.ps1',[ref]$null,[ref]$e); $e.Count"` i to samo dla `tools/check-osk-netflix.ps1`, `tools/check-osk-netflix/foreground.ps1`, w `pwsh` i w Windows PowerShell 5.1 -- expected: `0`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1 -Target web -App moonlight` -- expected: exit 2 z komunikatem o `-App` (bez uruchamiania czegokolwiek).
- `git diff c8992a5c46d5ea178fdc6ef3139820d062cbcd56 --stat -- src/ web/` -- expected: puste.

**E2E (fp-e2e stage):**
- Na końcowym HEAD, UM760: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` -- exit 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1 -Target foreground` -- exit 0, `VERDICT PASS`; w `## E2E checks` wynik F1-F6 i F3p z folderu dowodów (zgodność dokumentu bez treści, `foregroundTextSent` F3p = 20, brak frazy i znacznika w logu i JSONL, `oskWindowActivated` 0). F5 not applicable tylko z powodem systemowym.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1 -Target foreground -App moonlight` -- exit 0, `VERDICT PASS`; w `## E2E checks`: `fullScreen` i `uidisplaymode` z M1, wynik M2a (czy strzałka daje fokus paska), hit-test M3 (5/5 i punkt nad OSK), wartości pola po M4 i M5 (zgodność i długość), liczniki `foregroundTextSent` 10/1/1, `dialogCancelled`, `graceful` zamknięcia, odcisk listy hostów przed i po, brak adresu i `ł` w logu i JSONL, zrzuty M1 i M3 obejrzane. Gdy M2a pokaże, że strzałka nie daje fokusu paska, E2E zapisuje to jako informację dla odbioru (nie porażka).
- Grupa `dotnet test tests/MediaStation.App.Tests --filter "FullyQualifiedName~ForegroundTextSinkNotepadTests"` 3 razy -- werdykt `pass` przy 3/3; porażka z komunikatem DW-310 ponawiana i zapisywana, „does not hold the burst in order” to `fail`.
- Nie występuje na żywo i jest zapisane jawnie: Plex (niezainstalowany; Done when 5), kafelek `moonlight` ze strumieniem i OSK w sesji (Non-goals, host wyłączony), gałąź `none` bez `hwnd` (testy jednostkowe).

## Auto Run Result

Status: ready-for-dev (Plan 10.10, 2026-11-25 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)). Route `full` (pinned), risk `high` (z wpisu; pomiar nie dał powodu, by go obniżyć ani podnieść). Zatrzymanie po planowaniu na prośbę wywołania (`Halt after planning.`).

Decyzje planu (auto): (1) bez zmian `src/`: routing `Keyboard` nad `native`/`moonlight` jest od 8.25, a pomiar planu nad pełnoekranowym UI Moonlighta pokazał działającą nakładkę oraz znaki Unicode (z polskimi) i `VK_BACK` w polu Qt; (2) fallback AD-9 (tryb okna bez ramki z `apps.json`) i `wScan` dla `VK_BACK` nie są budowane, a E2E powtarza pomiar oknem i sinkiem produktu; (3) stand-iny: Notatnik na własnym pliku z frazą „pamiętniki wampirów” (małe litery, OSK nie ma Shift) i klient Moonlight bez sesji jako kafelek `native`, dialog „Dodaj komputer” otwierany Ctrl+N, adres `192.0.2.10` (TEST-NET-1), dialog anulowany, lista hostów pilnowana odciskiem i kopią `.reg` w `%TEMP%`; (4) ścieżki D-pada w fiksturze `tools/fixtures/osk-replay-walks.json`, którą sprawdza replika PowerShell i model panelu produktu; (5) rozszerzenie `tools/check-osk-netflix.ps1 -Target foreground` o `-App moonlight` (nowy `check-osk-netflix/moonlight-ui.ps1` na helperach `foreground.ps1`), bez zmian sceny web; (6) wynik w Notes epiki, w Open Questions spec i w DW-248/DW-250 (Update), bez zmiany AD; Plex i parowanie zostają w odbiorze (Done when 5).

Sondy planu (PowerShell, poza MediaStation, w `%TEMP%\plan1010probe\`) uruchomiły klienta Moonlight trzy razy i za każdym razem go zamknęły; lista hostów została bez zmian (1 → 1), a ustawienia klienta nie były zmieniane.

### Dev 10.10 (2026-11-25 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series))

Status: built. Route `full` (pinned), review `thorough` (pinned), cztery soczewki: blind-hunter, edge-case-hunter, verification-gap, intent-alignment.

- Zmiana: test Orchestratora (`Keyboard` nad `native`/`moonlight` z `hwnd`, `HideOsk`, nic po ukryciu), 4 ścieżki fikstury D-pada (13 → 17 przypadków w `WindowOskPortTests` i `check-run-entries.ps1`), krok F3p w `check-osk-netflix.ps1 -Target foreground`, nowy scenariusz `-App moonlight` (`check-osk-netflix/moonlight-ui.ps1`, M1-M7), wpisy w Notes epiki, spec (Open Questions) i DW-248/DW-250. `src/` i `web/` bez zmian.
- Przegląd: 27 uwag (high 0, medium 8, low 10, false 8, maybe-false 1). Zastosowane łatki (6 wpisów): fraza fikstury z literówką `pamętniki` (pomyłka generatora, 19 znaków zamiast 20; ścieżka wygenerowana na nowo i przypięta testami), przywracanie listy hostów przez `Restore-MlHosts` po zatrzymaniu klienta, wyjątek UIA w `Get-MlEdit`, sformułowanie w spec (pomiar planu, potwierdzany w E2E), sprawdzenie łańcucha ścieżek `ml-` w Core. Odrzucone: wszystkie pozostałe wiersze, każdy z powodem w Review Triage Log (m.in. gołe `ę`/`ó` w skanie wycieku, okno zastępcze nakładki, cienki test Keyboard, mDNS jako maybe-false). Odroczone: brak.
- Weryfikacja na UM760: `dotnet build MediaStation.slnx` 0 błędów, 0 ostrzeżeń; `dotnet test` całe rozwiązanie 4193 zielone, 1 pominięty (`Dw301_burst_measurement_opt_in`), 0 porażek; filtr `OrchestratorOskTests|WindowOskPortTests` 179 zielonych (w tym nowa teoria i 17 przypadków parytetu); `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1` exit 0 w Windows PowerShell 5.1 i `pwsh`; parse (`Parser.ParseFile`) `moonlight-ui.ps1`, `check-osk-netflix.ps1`, `foreground.ps1` = 0 błędów w obu powłokach; `check-osk-netflix.ps1 -Target web -App moonlight` exit 2 z komunikatem o `-App`; `git diff c8992a5 --stat -- src/ web/` puste. Aplikacja i kontrole na żywo nie biegły (etap E2E).
- Follow-up review recommended: `false` (żadna łatka nie była high; medium z jednej przyczyny, objęte testami i ponownie zweryfikowane).
- Ryzyka resztkowe dla E2E: (1) M2 zakłada, że Ctrl+N otwiera dialog z pustym polem po jednej strzałce w górę z M2a; (2) odcisk listy hostów może zareagować na hosty wykryte przez mDNS (maybe-false); (3) F5 not applicable tylko z powodem systemowym, jak w 10.9; (4) skan wycieku `ę`/`ó` zakłada brak polskich liter w logu aplikacji (jak skan `ą` z 10.9); (5) Plex nie jest zainstalowany: jego część zostaje w odbiorze epiki (Done when 5).

## E2E checks

Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series). HEAD: 95397c4bb8052c633465162957e1c481edce4279. Data: 2026-11-25. Drzewo czyste, żaden proces MediaStation/Moonlight/Notepad nie działał. `git diff c8992a5 --stat -- src/ web/` puste.

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| Publikacja aplikacji z HEAD | `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` | pass (exit 0) | `src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\` |
| F1-F6 z F3p (Notatnik) | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1 -Target foreground` | fail (exit 1 po 0,7 s, nic nie uruchomiono) | wyjście niżej |
| M1-M7 (UI Moonlighta) | `pwsh -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1 -Target foreground -App moonlight` | fail (ten sam błąd przed startem) | wyjście niżej |
| `ForegroundTextSinkNotepadTests` x3 | nie uruchomiono (E2E zatrzymane na porażce kontroli) | could-not-run | - |

### Fail: `check-osk-netflix.ps1` nie startuje w żadnym trybie
- Oczekiwane: F1-F6/F3p oraz M1-M7 biegną, `VERDICT PASS`, exit 0.
- Zaobserwowane (Windows PowerShell 5.1 i pwsh), linia 266:
  `The variable cannot be validated because the value  is not a valid value for the App variable.`
  `At ...\tools\check-osk-netflix.ps1:266 char:1 / $script:app = $null / ValidateSetFailure`
- Przyczyna (domysł, bardzo prawdopodobny): nowy parametr `[ValidateSet('notepad','moonlight')][string]$App` (linia 177) zderza się z istniejącymi zmiennymi `$script:app = $null` i `$app = $null` (linie 266-267; obiekt procesu aplikacji, używany dalej jako `$app.Id`, `-App $app`): nazwy zmiennych w PowerShellu nie rozróżniają wielkości liter, więc przypisanie `$null` do zmiennej z ValidateSet pada. Poprawka dla Dev #2: inna nazwa parametru (np. `-Scenario`) albo zmiana nazwy zmiennej procesu w pliku i w `foreground.ps1`/`moonlight-ui.ps1`; potem powtórzyć obie kontrole. `check-run-entries.ps1` tego nie wykrywa (nie wykonuje skryptu), a parse AST też nie.
- Nie wykonano żadnej akcji na żywo: Notatnik, klient Moonlight i `apps.json` nietknięte, lista hostów bez zmian.

Nie wystąpiło na żywo (jawnie): F1-F6, F3p, M1-M7, pomiar nakładki nad pełnym ekranem, liczniki `foregroundTextSent`, adres w polu, asercje logu (kontrola nie wystartowała); Plex (niezainstalowany; Done when 5); gałąź `none` (testy jednostkowe).

E2E verdict: fail
