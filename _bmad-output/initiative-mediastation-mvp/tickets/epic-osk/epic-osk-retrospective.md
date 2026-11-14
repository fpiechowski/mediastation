---
epic: epic-osk
date: 2026-11-14
verdict: rejected
criteria: declared
headless: true
---

# Retrospektywa: epic-osk

Retro bez nadzoru (`bmad-retrospective -H`), 2026-11-14, ran on UM760 (MEDIASTATION / F7BSI / EliteMini Series), `master` `efc2264`. Werdykt maszynowy nie jest odbiorem użytkownika: epikę zamyka dopiero „accepted” użytkownika po odbiorze na UM760 (`fp-acceptance`), a zamknięcie robi Sofia.

Skróty: **E** = `epic-osk.md`, **T** = `tickets/tickets.toml`, **P8.x** = plan wpisu 8.x w `tickets/`, **DW** = `../../deferred-work.md`, **ARCH** = `../../architecture-mediastation/architecture-mediastation.md`, **ML** = `../../architecture-mediastation/.memlog.md`, **STR** = `../epic-netflix-stabilization/epic-netflix-stabilization-retrospective.md`.

## Podsumowanie epiki

**Epika:** `epic-osk` (CAP-9, klawiatura ekranowa), folder `_bmad-output/initiative-mediastation-mvp/tickets/epic-osk`. `tickets.py status`: 12/12 `done`, `pending_tickets` puste, żaden wpis nie stoi na `built`.

| Ref | Wpis | Stan | Scalenie | Zakres planu (od `baseline_revision`) |
|---|---|---|---|---|
| 8.2 | Podział `InputHub` i `InputPolicy` | done | `7fc65b0` | `5dee169..c1297d8` |
| 8.1 | Spike: nakładka OSK nad Edge `--kiosk`, technika panelu | done | `fe8455e` | `c1297d8..33a04c2` |
| 8.3 | `ShowOsk`/`HideOsk`, tryb `osk`, bramka `Keyboard` | done | `6d82a07` | `33a04c2..ffb10d4` |
| 8.12 | Ekran bez mutacji `childList` | done | `74fda65` | `ffb10d4..51f7c84` |
| 8.4 | Tracer: OSK nad wyszukiwarką Netflixa | done | `9de32d3` | `51f7c84..0f869d6` |
| 8.5 | Pełny panel: „Usuń”, „Spacja”, „123”, warianty | done | `6b7693f` | `0f869d6..2ef74c1` |
| 8.6 | Kursor w OSK: clip, fokus pod kursorem | done | `181a30c` | `2ef74c1..ff0d7d0` |
| 8.7 | `TextSink` `foreground` (`SendInput` Unicode) | done | `108411d` | `ff0d7d0..ae6fe40` |
| 8.8 | Zamknięcie przy każdym wyjściu, `osk` po nowym dokumencie | done | `a8707cc` | `ae6fe40..ab90181` |
| 8.9 | Pole z fokusem po Home, powrocie, Alt+Tab | done | `0e68b31` | `ab90181..a890b09` |
| 8.10 | Utracony key-up nie zamraża klawisza | done | `a1ef314` | `a890b09..cf5ab30` |
| 8.11 | Refactor sweep | done | `c1c2292` | `cf5ab30..efc2264` (koniec wywnioskowany: HEAD, ostatni commit epiki `efc2264`) |

Kolejność baz według historii: 8.2, 8.1, 8.3, 8.12, 8.4, 8.5 … 8.11 (8.2 zaczęło się przed 8.1). Każdy wpis budowano w worktree i scalano; zakresy z planów pokrywają też commity dokumentów między scaleniami (replany Sofii `51f7c84`, AD Winstona `0f869d6`, `5a7f7d2` routing budów).

**Inwentarz dowodów.**
- Dostępne: plik epiki, 12 plików wpisów i 12 planów (każdy z `baseline_revision`, Verification, Review Triage Log, a 8.1, 8.4, 8.6, 8.7, 8.8, 8.11 z niezależnym przeglądem), `git_evidence.py` dla 12 zakresów i całości `5dee169..efc2264` (59 commitów, 12 scaleń, wszystkie 12 zmierzone: `merges_measured` = `merge_count`; 189 ścieżek, +26 948 / −3 357, w tym `_bmad-output/`), rejestr DW, architektura z `.memlog.md`, poprzednie retro (`STR`), foldery dowodów kontroli w `%LOCALAPPDATA%\MediaStation\logs\` (poza repo).
- Brak: zapisów sesji Nimbalyst (rozmów budów i przeglądów). Analiza lekcji procesu opiera się więc tylko na planach, rejestrze i commitach; czego sesje próbowały i porzuciły, nie sprawdzono.
- Analizy pomocnicze zrobili subagenci tej sesji (widoki zbiorcze, zgodność ze specem, decyzje `(auto)` i poprzednie retro, przegląd diffu `bmad-review`); ustalenia, na których stoją action items, sprawdziłem u źródła (sekcja „Założenia”).

## Ustalenia

Dyspozycje: **teraz** (wraca do budowy przed odbiorem), **odbiór** (punkt odbioru na UM760), **odroczyć** (z właścicielem), **przyjąć** (odstępstwo zapisane, kolejne retro go nie zgłasza).

### Zmiana architektury

- **F1. Core bez Win32 i bez App.** Brak P/Invoke, WPF i `using MediaStation.App` w `src/MediaStation.Core`; granicę trzyma `src/MediaStation.Core/BannedSymbols.txt:1-4`. Core zna okno OSK tylko jako `long` (`OskTarget.Hwnd`, `clipHwnd` w `Orchestrator.Osk.cs`). Referencje projektów bez zmian. *Przyjąć.*
- **F2. Wyjątek AD-2 (panel OSK w WPF) jest zapisany i przestrzegany.** `ARCH:119`, reguły okna `ARCH:407-417`; jedyne `#pragma warning disable RS0030` przy `oskWindow.Show()` w `CompositionRoot.cs:277-279`. Uwaga z `E:120` (AD-2 mówiło „wszystkie punkty”, a M5 nie przeszedł) jest nieaktualna: obecne brzmienie `ARCH:119` podaje tylko powód z kliku. *Przyjąć.*
- **F3. Nowy cykl przestrzeni nazw w App: `Platform.Window` ↔ `Shell`.** `src/MediaStation.App/Platform/Window/WindowOskPort.cs:5` używa `MediaStation.App.Shell` (model panelu), a `src/MediaStation.App/Shell/OskWindow.xaml.cs:11` używa `MediaStation.App.Platform.Window` (`IOskSurface`); oba kierunki z 8.4 (`5d21dd5`). Architektura nie ma reguły warstw w App, więc to nie naruszenie; nie śledzi tego żaden DW. *Odroczyć:* przenieść `IOskSurface` do `Shell` w następnym sweepie `Shell/Osk`.
- **F4. Architektura mówi „nie ma osobnego projektu testów App”** (`ARCH:714`), a `tests/MediaStation.App.Tests` istnieje od `0bf5035` (2026-10-28) i ta epika go rozbudowała (harness okna OSK, Notatnik). *Odroczyć:* Winston przy następnej zmianie architektury.

### Mapa duplikacji

- **F5. Deklaracje Win32 w kontrolach.** `tools/check-osk-netflix.ps1:115-139` ma własny `Add-Type` z 23 deklaracjami, w tym wszystkie 9 z `tools/MediaStation.Checks.psm1:25-34`; opakowanie per-monitor DPI jest w trzech miejscach (`check-osk-netflix.ps1:511-520`, `MediaStation.Checks.psm1:219-236`, `check-moonlight-return.ps1:133-143`). 8.4 i 8.6. Pokrewne DW-140 i DW-213 (open) nie wymieniają `Add-Type`. *Odroczyć* do sweepu narzędzi.
- **F6. Funkcje zakończenia kontroli skopiowane** (`check-osk-netflix.ps1:178-197` z `check-netflix-dpad.ps1:251-380`). Wymaga tego reguła `stop-functions` (`tools/check-checks-module.ps1:241`), co 8.11 rozważył (`P8.11:164`). *Przyjąć.*
- **F7. Ścieżki D-pada w kontroli pinują układ panelu** (`check-osk-netflix.ps1:103-104`, krok 4b `:767-800`; układ `OskPanelModel.cs:122-123`); zmiana układu w 8.5 wymusiła ręczną poprawkę. *Przyjąć* (żywa kontrola ma pinować układ).
- **F8. Fake'i testowe.** `IOskSurface` ma 8 implementacji (4 „rzucające” w `tests/MediaStation.Core.Tests/WindowOskPortTests.cs:315,653,674,864`), `IWindowApi` 6. *Odroczyć* (jeden konfigurowalny fake przy podziale pliku, F10).
- **F9. Drobne powtórzenia bez skutku:** `GetForegroundWindow` + `GA_ROOT` w trzech plikach (`Win32ForegroundTarget.cs:13-44` z 8.7, `Win32ForegroundWindow.cs:17-23`, `Win32WindowApi.cs:81,122`); mapowanie „nieudane uzbrojenie long → `Press`” w `InputPolicy.cs:245-250` i `GamepadPolicy.cs:150-155` (reguła jest już w jednym miejscu, `InputHolds.cs:79-116`, DW-223 done). *Przyjąć.*

### Rozmiar i wzrost

- **F10. `tools/check-osk-netflix.ps1`: 1266 linii w jednym pliku**, 12 kroków w jednym `try` (krok 6d ok. 145 linii); rosła w 8.4 (+635), 8.5, 8.6, 8.8, 8.9 (+230). `check-netflix-dpad` jest podzielona na `tools/check-netflix-dpad/steps-*.ps1`. Sweep 8.11 jej nie dzielił; brak DW. Podobnie `WindowOskPortTests.cs` (1126 linii, 50 testów i 9 fake'ów w jednym pliku, wbrew konwencji partiali `BrowserHostTests.*.cs`). *Odroczyć* do sweepu następnej epiki, która zmienia OSK (epic-moonlight-native).
- **F11. Legalnie duże:** `WindowOskPort.cs` (600, jedna rola portu), `InputPolicy.cs` (565) i `InputHub.cs` (517) po podziale 8.2, `OskPanelModel.cs` (395, czysty model bez WPF), `driver.ts` (822 po wydzieleniu `watch-panel-controller.ts`, DW-212 done). *Przyjąć.*

### Rozbieżności wzorców

- **F12. Nowe komentarze po polsku mimo `languages.toml` i lekcji A7.** Nowe (nie przeniesione) linie: `src/MediaStation.App/Platform/Input/InputHubRoutingPort.cs:76,92`, `InputHub.cs:323` (8.6), `IWindowApi.cs:18-19` (8.4), `web/page/runtime/screen.ts:4-5,15` (8.12), `GamepadPoller.cs:114` (8.11), `TeardownSequence.cs:8` (8.7). Przeglądy i tak łatały polskie komentarze (`P8.3:127`, `P8.6:114`, `P8.8:162`, `P8.10:132`). *Odroczyć* (poprawka przy następnej edycji pliku); lekcja procesu w L3.
- **F13. Logowanie spójne** (`ILog`, nazwy camelCase z prefiksem `osk*`, `textInsert*`), drobne odstępstwa: literał `"browser"` w `MissingWebTextSink.cs:26,36`, wspólna nazwa `textInsertDropped` dla obu ujść (`ForegroundTextSink.cs:228`, `BrowserHost.TextSink.cs:165`). *Przyjąć.*

### Zgodność specyfikacji z wykonaniem

Stan R1–R13 i Done when 1–8 w sekcji „Werdykt odbioru”. Rozbieżności:

- **F14. Done when 5 / R7: żywa asercja prywatności sprawdza log procesu i dowody, nie snapshot ani view-model.** `tools/check-osk-netflix.ps1:1226-1233` szuka znacznika i polskiej litery w logu przebiegu i w `measurements.jsonl`; słowa „snapshot” w skrypcie nie ma, a `verify` 8.4 wymagał „ani w snapshocie” (T:85). Strukturalnie tekst nie wchodzi do Core: `CoreMessageContractTests.Osk_records_have_no_text_property_besides_the_target_app_id`, `OrchestratorOskTests.Osk_trace_has_no_text_property…`, `OrchestratorLoopTests.Osk_decisions_and_commands_reach_the_log_without_text`, `ForegroundTextSinkTests.No_log_entry_holds_the_typed_text_or_the_key`, więc snapshot i view-model (oba z Core) nie mają skąd go wziąć. *Odbiór* (Done when 5 i tak wymaga sesji na UM760); luka kontroli *odroczona* (A4).
- **F15. R6 „zamknięcie aplikacji docelowej”: `CloseApp`/`RestartApp` nad aplikacją z otwartą OSK są ignorowane** (decyzja (auto) 8.8, `P8.8:118`, test `Closing_the_target_app_while_the_keyboard_is_open_is_ignored_and_the_keyboard_stays_open`). `CloseApp` przyjmuje tylko aplikację w `Background`/`Failed` (`Orchestrator.Stop.cs:33`), więc z OSK nad aplikacją w `Foreground` nie da się go wywołać z menu; zamknięcie celu to w praktyce `ProcessExited`, `CdpLost`, `PageVersionRejected`, które zamykają OSK z `HideOsk` pierwszym. *Przyjąć*; na liście decyzji do odbioru.
- **F16. Zachowanie dodane w sweepie: limit 200 ms w `OskWindowExecutor.Show` zamyka OSK, gdy okno pokaże się po 200–625 ms** (`P8.11:217`, `P8.11:223`, DW-257 open). Sweep miał nie zmieniać zachowania; zostało to nazwane i przyjęte (auto) z obserwacją w odbiorze. W dzisiejszym przebiegu okno było widoczne po 5 ms (krok 2). *Odbiór* (DW-257).
- **F17. Brak trybu `-LocalPage` w `check-osk-netflix`** (`P8.4:113` pkt 5): dowód zastępczy przy „nie dotyczy” z powodu bramki profilu nie istnieje. W tej epice nie był potrzebny, bo od 8.4 każdy przebieg zmierzył prawdziwe pole. *Przyjąć*.
- **F18. Przeinterpretowania między wpisami, wszystkie zapisane jako decyzje:** DW-227 (8.3 ignorował `textFocus{false}`, 8.8 nim zamyka; Winston `ARCH:372`); R10 „pole znowu znane” jako pamięć hosta, nie ponowienie faktu przez stronę (Winston, `ARCH:297`, `ML:271`); utrata aktywacji okna nie jest faktem, Alt+Tab nie zamyka OSK (wariant b, `ARCH:296`, `ML:274`); 8.10: zmiana `mode` kończy `repeat` i `long`, trzymany klawisz daje nowe naciśnięcie po 60 s, trzy asercje testów zmienione mimo „bez zmian” w `verify` (`P8.10:104-138`, T:119). *Przyjąć*; na liście decyzji.
- **F19. Weryfikacja na produkcie, a nie na ścieżce produktu:** „hook ich nie łapie” (Done when 7) sprawdza hook procesu testu z prawdziwym `InputPolicy`, nie `InputHub` produktu (`P8.7:160`); pole poza `Foreground` w 6d tworzy sama kontrola przez emulację fokusu na własnym połączeniu CDP (`P8.9:103`). *Przyjąć*; oba na liście odbioru.

### Przegląd diffu (bmad-review)

`bmad-review` (soczewki adversarial, edge-case-hunter, verification-gap) na `git diff 5dee169..efc2264 -- src tests web tools`, z wagą na granicach wpisów. Zakres przeczytany w całości: `WindowOskPort.cs`, `Orchestrator.Osk.cs`, `Orchestrator.TextFocus.cs`, `PointerInput.cs`, `ForegroundTextSink.cs`, `KeyInjector.cs`, `BrowserHost.TextSink.cs`, `OskWindowExecutor.cs`, `web/page/runtime/text-focus.ts` i cały diff `src` (7,8 tys. linii) oraz `web` przez soczewki. **Nie sprawdzone przeglądem:** `tools/check-osk-netflix.ps1` i reszta `tools/check-*`, `tools/osk-overlay-probe/`, `RawInputReader.cs`, `GamepadPoller.cs`, `DevicePathCache.cs`, `OskWindow.xaml`, `OskResources.xaml`, `web/page/drivers/netflix/*` i `web/page/runtime/screen.ts` (ostatnie dwa pokrywa zielony Vitest i dzisiejszy PASS D-pada). Ograniczenia epiki (lista CDP AD-1, znacznik `dwExtraInfo` AD-8, WindowManager AD-15, Core bez Win32, brak znaku w żadnym wpisie logu) są dotrzymane: `BrowserHost.TextSink.cs:14`, `KeyInjector.cs:24-30,56-65`, `InputPolicy.cs:201,367`.

- **F25. Wpisany D-padem tekst da się odtworzyć z logu aplikacji (major, blokuje odbiór).** W trybie `osk` każda Action trafia do logu jako `action {kind, phase, source}` (`src/MediaStation.Core/Input/OrchestratorActionSink.cs:11-18` przez `LogActionSink`, sprzed epiki), a panel dopisuje `oskActionApplied {showId, kind, phase, focusChanged, typed, deleted, close}` (`src/MediaStation.App/Platform/Window/WindowOskPort.cs:427-436`, 8.4 `5d21dd5`, `deleted` z 8.5). Każde pokazanie zaczyna z fokusem na `q` (`OskPanelModel.cs:161-168`), a ruch fokusu jest deterministyczny, więc ciąg `kind` od `oskOpened` z `typed:true` wskazuje każdy wpisany klawisz. **Sprawdzone na dzisiejszym logu** (`%LOCALAPPDATA%\MediaStation\logs\mediastation-2026-11-14.jsonl`, 11:16:11–11:16:14): `down, down, ok(typed)`, `up, up, ok(typed)` … odtwarza znacznik kroku 3 litera po literze. Komentarz w `WindowOskPort.cs:426` mówi, że wpis nie podaje klawisza, bo „the focus position and the character would spell the typed text out”, ale sekwencja `kind` robi to samo. Test `tests/MediaStation.Core.Tests/WindowOskPortTests.cs:574-592` sprawdza tylko brak jednoznakowych napisów, a asercja kontroli (`check-osk-netflix.ps1:1228-1233`) szuka znacznika jako napisu, więc obie przechodzą. Wpisy wskaźnika (`oskPointerApplied`, `WindowOskPort.cs:472-479`) nie mają pozycji ani klawisza: ta droga nie przecieka. Przeczy to wynikowi epiki („bez wycieku wpisanego tekstu”, `E:22`) i ograniczeniu „tekst z OSK nigdy nie jest logowany” (`E:43`, `ARCH:573`, spec Constraints „Prywatność”) w jego zamierzonym sensie; dowody kontroli i fragmenty logów trafiają do publicznego repo, a odbiór (pozycja 3 i 12 listy) każe wpisać prawdziwe wyszukiwanie i być może PIN. Nie śledzone w DW. *Teraz:* remediacja R1.
- **F26. Pad steruje naraz OSK i aplikacją `native`/`moonlight` (major).** `GamepadPolicy.cs:205-212`: w trybie `osk` pad daje Actions, ale XInput jest tylko odpytywany i niczego nie połyka, a wiersz `osk` tabeli AD-8 zakłada „połykane → OSK” (`ARCH:352`). OSK otwiera się nad `native`/`moonlight` od 8.3 (`Orchestrator.Osk.cs:88-89`). Skutek: Y na padzie nad Plexem albo Moonlightem i D-pad przesuwa jednocześnie fokus OSK i menu aplikacji (albo zdalnego hosta). Nad Netflixem (`web`) nie dotyczy, bo Netflix w Edge nie obsługuje pada w tej ścieżce. Weryfikacja nad Plexem i UI Moonlighta należy do epic-moonlight-native (Boundaries `E:70`). Nie śledzone. *Odroczyć* do epic-moonlight-native (nowy DW, Winston: AD-8 dla pada w `osk`); punkt odbioru: Klawiatura nad Moonlightem pilotem, nie padem.
- **F27. Przytrzymanie OK ≥ 600 ms na klawiszu bez wariantów nic nie robi.** `InputPolicy.cs:444-445` uzbraja `long` dla każdego OK w `osk`, po `long` zwolnienie nie daje `press` (`InputPolicy.cs:266-270`), a `OskPanelModel.cs:186` na `long` otwiera tylko warianty. To jest zapisane zachowanie 8.5 (macierz I/O `P8.5:68`, test `OskPanelTests.Long_ok_on_a_key_without_variants_types_nothing_and_opens_nothing`), ale EXPERIENCE nie mówi, co robi long OK poza literą z wariantami (EXPERIENCE `:185`). Skutek: przytrzymane „Usuń”, „Gotowe” albo litera bez wariantów nie działa, co wygląda jak zgubione naciśnięcie. Przesłanka DW-241 („przytrzymanie Usuń kasuje jeden znak”) jest błędna dla przytrzymań ≥ 600 ms. *Odbiór* (decyzja UX użytkownika; poprawka przesłanki DW-241 przez Sofię).
- **F28. Drobne ustalenia przeglądu, wszystkie *odroczyć* (do sweepu następnej epiki zmieniającej OSK, nowe DW przez Sofię):**
  - granica 8.8/8.9: po `PageSessionReady` OSK zostaje otwarta, a fakt `textFocus` zapomniany (`Orchestrator.Leave.cs:151,160-166`), strona nie wyśle go drugi raz (`text-focus.ts:56-60`); po zerwaniu CDP `Keyboard` daje `noTextFocus`, choć kursor stoi w polu;
  - klik w zaokrąglonym rogu okna OSK trafia w okno pod spodem: bramka używa `GetWindowRect` (`PointerInput.cs:245`, `InputPolicy.cs:385-387`), okno ma region `CreateRoundRectRgn` (`OskWindowChrome.cs:82-83`);
  - wynik `Hide` ignorowany (`Win32WindowManagerPort.cs:327`): odrzucone `SW_HIDE` zostawiłoby topmost okno, które Core uważa za zamknięte (pokazanie ma `OskShowFailed`, schowanie nie);
  - `SyncMode` porównuje tylko `InputMode`, nie `epoch` (`InputHolds.cs:189-194`): osk→app→osk między zdarzeniami przenosi `repeat`/`long`;
  - cel `web` wpisuje bez sprawdzenia okna na wierzchu (`WindowOskPort.cs:528-531`): po Alt+Tab klik w widoczną OSK pisze w ukrytą stronę;
  - pole usunięte z DOM może zostawić `textFocus:true` (`text-focus.ts:94-123`), do potwierdzenia, czy Chromium wysyła `focusout`;
  - zamknięcie rzędu wariantów (okno maleje o 86 px) może przesunąć fokus pod kursor (`OskPanelController.cs:106-109`; pokrewne DW-240, DW-245);
  - Enter z fizycznej klawiatury przy otwartej OSK wpisuje klawisz z fokusem (Enter → OK w `input.json`), zgodnie z AD-8, ale nienazwane;
  - rekordy z tekstem (`OskStep` `OskPanelModel.cs:62`, `Item` `ForegroundTextSink.cs:231`, `OskDelivery`) mają generowane `ToString()` z tekstem; dziś nikt go nie loguje;
  - luka testów prywatności: `LogOskPortTests.cs:79-99` sprawdza listę pól na dublerze `LogOskPort`, którego nie ma w `src` (`CompositionRootStartupOrderTests.cs:90`), nie na prawdziwym porcie (wchodzi do R1).
- Już śledzone, zgłoszone także przez przegląd: DW-249 (znaki w kolejce po `HideOsk`), DW-257/DW-231 (200 ms), DW-236 (rozmieszczenie z ekranu głównego), DW-250 (cel `foreground`), DW-244 (sonda foreground w `PointerInput` bez testu).

### Proces i rejestr

- **F20. Bramka pauzy nie biegła w 8.8, choć 8.8 zmienił `web/page/runtime/text-focus.ts`** (`git diff a8707cc^1 a8707cc -- web/page`: +39/−5 w `text-focus.ts`); `E:104` każe uruchamiać pauzę przy zmianie `web/page`, a `E:104` wymienia 8.8 tylko pośrednio („wpisy, które zmieniają `web/page`”). Skutek dziś żaden: pauza biegła zielono w 8.9 i w 8.11 (`netflix-pause-evidence-20261114-090607`, krok 9b zielony) na kodzie strony równym HEAD (późniejsze `ff6ef00` zmienia tylko `watch-panel.test.ts`). *Lekcja L2.*
- **F21. Incydent Notatnika (8.7).** Pierwszy rig testu wpisywał w przywróconą kartę Notatnika użytkownika (635 znaków), przy każdym przebiegu, a porównanie z baseline to maskowało (`P8.7:191`); Implementation Notes mówiły o „pierwszych przebiegach” (`P8.7:116`). Naprawa `ca0b926`: własny pusty plik w `%TEMP%\MediaStation.App.Tests\`, nowe okno z nazwą pliku w tytule, `AssertOwnDocumentIsActive` przed klawiszem, zamknięcie tylko własnej karty i okna, przy karcie w oknie użytkownika zamyka tylko ją i pada (`tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs:486-534`). Ryzyko szczątkowe: test biegnie w każdym `dotnet test` (merge check) i za każdym razem otwiera Notatnik, który przywraca sesję użytkownika; test „burst” sprawdza kartę raz przed 5 klawiszami (`:152-157`). *Odbiór* (pytanie do użytkownika o treść Notatnika), *odroczyć* opt-in tego testu (A3).
- **F22. Dryf rejestru.** `status: open` mimo Update „zamknięte/zrobione”: DW-222, DW-226, DW-228, DW-17. DW-230 nie ma właściciela ani Update o zielonym 9b w 8.9 i 8.11. Właściciel „następna epika” bez nazwy: DW-225, 241, 246, 249, 251, 252 oraz DW-137, 180, 186, 211, 213, 214; DW-249 i DW-252 czekają na decyzję Winstona do AD-9. DW-234, 235, 236, 238 mają właściciela „epic-osk”, która się kończy, i nie dostały Update. Obserwacje bramek DW-126, 146, 147, 150–152, 154, 156, 165 mają właściciela „epic-osk”. *Sofia przy zamknięciu epiki* (A2).
- **F23. Dryf frontmattera `deferred` wrócił (lekcja DW-218 z poprzedniego retro).** `deferred: []` mimo DW z planu lub jego przeglądu: `P8.12:18` (DW-228, 229), `P8.4:24` (DW-230–238), `P8.6:22` (DW-242–246), `P8.8:22` (DW-252–254), `P8.9:22` (DW-255); w 8.11 lukę złapał dopiero przegląd (`P8.11:244`). *Lekcja L1.*
- **F24. Niezależny przegląd zadziałał.** Przegląd 8.7 znalazł incydent Notatnika, przegląd 8.11 nazwał zmianę zachowania 200 ms (F16) i poprawił mapowanie `MSLLHOOKSTRUCT`, przegląd 8.8 odstępstwo `CloseApp`. *Przyjąć* jako potwierdzoną praktykę (lekcja A6 z poprzedniego retro).

## Weryfikacja zachowania

Na UM760 (MEDIASTATION / F7BSI / EliteMini Series), `master` `efc2264`, `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` (kod 0, 0 ostrzeżeń, 2026-11-14 12:14). Zakres według decyzji Orchestratora z briefu: raz każda kontrola, bez kontroli pauzy, bez operacji zasilania i ekranu, bez wpisywania w okna użytkownika.

| Kontrola | Wynik | Dowody |
|---|---|---|
| `tools/check-osk-netflix.ps1` | **kod 0, PASS**, wszystkie kroki 1–8 z 4b, 6b, 6c, 6d (trzy rundy 6d zmierzone, żadna „nie dotyczy”) | `%LOCALAPPDATA%\MediaStation\logs\osk-netflix-evidence-20261114-111546` |
| `tools/check-netflix-dpad.ps1` | **kod 0, PASS**, kroki 1–17; krok 15 „nie dotyczy” tylko z braku przełącznika `-EpisodePrompts` (domyślny przebieg) | `%LOCALAPPDATA%\MediaStation\logs\netflix-dpad-evidence-20261114-111917` |
| `dotnet test` | 3559/3559 (App.Tests, w tym 5 testów z Notatnikiem, i Core.Tests); Notatnik nie działał przed i po przebiegu | — |
| `web/`: `npm run contracts`, `typecheck`, `npm test` | kod 0; 52 pliki, 1983 testy | — |

Co zaobserwowano w `check-osk-netflix` (z logu przebiegu): okno OSK utworzone przy starcie i ukryte; po OK na ikonie wyszukiwania pokazane przez WindowManager (kolejka 0 ms, widoczne po 5 ms); M1 we wszystkich 5 punktach okno pod kursorem to okno klawiatury; M2 foreground bez zmiany, `hasFocus` i fokus pola `true`, 0 ringów; M3 litery w `/search?q=` po 5–16 ms; kursor zatrzymany na krawędzi, klik wpisuje i kasuje, klik poza oknem połknięty; słowo przez „123”, „Usuń”, „Spacja” i long OK; Home ×3 zamyka, OK na polu otwiera znowu; nowy dokument dostał ponownie `osk{active:true}`; obce okno na wierzchu nic nie zmieniło; pole zapamiętane poza `Foreground` otworzyło OSK dopiero przyciskiem Klawiatura; „Gotowe” i Back zamknęły z ringiem na wynikach; zero `oskWindowActivated`; znacznik i polska litera nieobecne w logu i dowodach. Jedyny wpis warn/error: `appIconMissing ×1` (rzutka kafelka testowego, bez związku z OSK).

W `check-netflix-dpad` żadna z obserwacji DW-126, 146, 147, 150–152, 154, 156, 165 nie wróciła (brak wpisów warn w podsumowaniu przebiegu).

Nie sprawdzono na żywo w tym retro (świadomie): kontrola pauzy (decyzja Orchestratora; DW-166 konto, DW-230 niestały 9b; ostatni przebieg zielony z 8.11, `netflix-pause-evidence-20261114-090607`, na kodzie strony równym HEAD), Klawiatura nad `moonlight`/`native`, fizyczna mysz, żyroskop i pilot HID, monitor o innej skali, TV. To idzie do listy odbioru.

## Realizacja poprzedniego retro

Poprzednie retro: `STR` (epic-netflix-stabilization), Action items w dwóch rundach (`STR:298-305`, `STR:107-111`); przy zamknięciu Sofia wykonała A3, A4, B1, resztę przekazała Orchestratorowi (`epic-netflix-stabilization.md:91-95`).

| Pozycja (właściciel) | Wylądowało? | Źródło |
|---|---|---|
| A1: brief i `verify` bez operacji zasilania i ekranu (Orchestrator, Build lead) | częściowo: w epice tak, w skillu brak | Constraint `E:54`, plany `P8.4:45`, `P8.5:51` i in.; `.agents/skills/fp-orchestrator/references/build-lead.md` bez reguły |
| A2/B2: `-SelfTest` pauzy i home-s10 w `merge_checks` (Orchestrator, Smithy) | tak (przed epiką) | `be24b4a`, `_bmad/custom/fp-orchestrator.toml:12`; zaostrzone w 8.11 (`c323fc8`) |
| A3: Vitest dla ekranu bez `childList` (Sofia) | tak | R13 `E:38`, 8.12, `web/page/drivers/netflix/screen-without-childlist.test.ts`; DW-84 done |
| A4, B1: rejestr (Sofia) | tak | `epic-netflix-stabilization.md:93` |
| A5: reguła „Zmiana AD w budowie” (Orchestrator, Winston) | tak | `ARCH:715-717`, `ML:245`; stosowana w 8.1–8.10 (`ML:260-287`) |
| A6: niezależny przegląd przy `risk = high` (Orchestrator) | tak w epice (`E:105`, przeglądy 8.1, 8.4, 8.6, 8.7, 8.8, 8.11), nie w skillu | `build-lead.md:37,43` uruchamia przegląd tylko przy `followup_review_recommended` |
| A7: nowe komentarze po angielsku (Build lead) | częściowo | Constraint `E:55`; nowe polskie komentarze nadal powstają (F12) |
| A8/A13: przykład czerwonego kroku w `AGENTS.md` (Orchestrator, Smithy) | nie | `AGENTS.md:43` nadal „step 5 …, DW-96” |
| A8/A24: przegląd z AD jako `claims` | nie | `build-lead.md:45`: `claims` to tylko plan |
| A8/A28: reguła CPU obok żywej kontroli | brak dowodu | grep „CPU” w `fp-orchestrator` bez trafień |
| A26: porządki użytkownika; A27: propozycje ADR (użytkownik) | brak dowodu rozstrzygnięcia | w repo nadal tylko dwa `adr-*.md` z 2026-10-30 |
| B3: łatki z Review z krótkim ponownym sprawdzeniem (Orchestrator) | nie w skillu, w praktyce tak w 8.11 | `build-lead.md:54`; `P8.11:215` |
| B4: DW-176 i DW-188 do Winstona | tak (przed epiką) | `ML:240-243`, `ML:259` |
| R2-P1 / DW-218: frontmatter `deferred` przy każdym DW | nie, dryf wrócił | F23 |

## Action items

### Remediacja przed odbiorem

Jedna pozycja. Wszystko inne (obie żywe kontrole kod 0, testy zielone, luki sprzętowe) idzie do odbioru albo jest odroczone.

- **R1 (Sofia: wpis remediacji w epic-osk; budowa sama poprawia AD-13 według „Zmiany AD w budowie”, bo to wpis logu; Winston tylko, gdy wybór zmienia regułę logu wejścia poza `osk`): log aplikacji nie pozwala odtworzyć tekstu wpisanego w OSK (F25).** W trybie `osk` ani `action`, ani `oskActionApplied` nie niosą ciągu `kind` klawiszy D-pada i OK, z którego da się odczytać wpisane klawisze (np. brak wpisu `action` dla Actions przekazanych do panelu i `oskActionApplied` bez `kind`, albo jeden wpis podsumowania przy schowaniu z liczbą znaków bez kolejności). Diagnostyka zachowuje to, czego dziś używają kontrole i przeglądy (`showId`, `typed`, `deleted`, `close`, `focusChanged`, czasy). Weryfikacja: test, który z prawdziwym `WindowOskPort` i `LogActionSink` wpisuje słowo wieloznakowe D-padem i sprawdza, że z wpisów logu nie da się go odtworzyć (zastępuje słabe asercje `WindowOskPortTests.cs:574-592` i `LogOskPortTests.cs:79-99`), oraz krok 8 `check-osk-netflix.ps1`, który odtwarza ciąg klawiszy z logu przebiegu i wymaga, by nie dawał znacznika; potem raz `check-osk-netflix.ps1` i `check-netflix-dpad.ps1` z kodem 0 (kontrole D-pada i inne mogą czytać `action` poza `osk`: sprawdzić, czy któraś opiera się na `action` w `osk`).

### Odroczone (właściciel, proponowane, nie zastosowane)

- **A1 (Sofia, przy zamknięciu epiki):** poprawić rejestr z F22: `status` DW-17, 222, 226, 228; właściciel i Update DW-230 (zielony 9b w 8.9 i 8.11); nazwana epika zamiast „następna epika” dla DW-225, 241, 246, 249, 251, 252, 137, 180, 186, 211, 213, 214; nowy właściciel DW-234, 235, 236, 238 i obserwacji bramek DW-126, 146, 147, 150–152, 154, 156, 165; DW-249 i DW-252 do Winstona (AD-9); nowe DW dla F26 (pad w `osk` nad `native`/`moonlight`, właściciel epic-moonlight-native i Winston dla AD-8) i dla każdej pozycji F28 (właściciel: sweep następnej epiki zmieniającej OSK); poprawiona przesłanka DW-241 (F27).
- **A2 (Winston):** `ARCH:714` „nie ma osobnego projektu testów App” uaktualnić (F4); przy DW-249/DW-252 rozstrzygnąć AD-9.
- **A3 (sweep następnej epiki zmieniającej OSK, epic-moonlight-native):** test Notatnika (F21) jako opt-in (kategoria wykluczona z domyślnego `dotnet test` i z `merge_checks`, uruchamiana jawnie, gdy Notatnik użytkownika jest zamknięty) albo z twardym `Skip`, gdy Notatnik działa przed startem; podział `check-osk-netflix.ps1` na pliki kroków jak `check-netflix-dpad/` (F10) i `WindowOskPortTests.cs` na partiale z jednym konfigurowalnym fake'iem (F8); `IOskSurface` do `Shell` (F3); wspólny `Add-Type` i `Invoke-PerMonitor` w `MediaStation.Checks.psm1` (F5); polskie komentarze z F12 przy edycji plików.
- **A4 (ta sama budowa co A3):** asercja prywatności w `check-osk-netflix.ps1` obejmuje też snapshot i view-model, jeśli host je zrzuca (F14).

### Lekcje procesu

- **L1 (Smithy, `fp-orchestrator` / Build lead):** sprawdzenie frontmattera `deferred` planu wobec DW utworzonych w budowie jako merge check, nie tylko w przeglądzie (F23, drugi raz po DW-218).
- **L2 (Sofia przy slicingu, Build lead przy scaleniu):** bramka pauzy wynika z diffu (`git diff --stat -- web/page` niepuste), a nie z listy wpisów w Notes (F20).
- **L3 (Build lead):** nowe polskie komentarze łapie linter albo merge check (grep znaków diakrytycznych w dodanych liniach `src/`, `web/`, `tests/`), bo sama reguła w Constraints (A7 poprzedniego retro) nie wystarczyła (F12).
- **L4 (Orchestrator):** pozycje poprzedniego retro przypisane skillowi (A1, A6, A8, B3) nadal nie są w `fp-orchestrator`; ich zastosowanie to decyzja Orchestratora albo zlecenie dla Smithy'ego.

## Rekordy decyzji

Test z `acceptance-verdict.md` (trudne do odwrócenia, zaskakujące bez kontekstu, wynik prawdziwego kompromisu, nigdzie niezapisane jako ADR) spełniają dwie decyzje. Tryb bez nadzoru tylko je proponuje; żaden plik nie został zapisany.

- **adr-osk-panel-is-wpf-not-webview2** — panel OSK rysuje WPF zamiast WebView2, bo WebView2 w oknie `WS_EX_NOACTIVATE` aktywuje nakładkę przy kliku (spike 8.1, ran on UM760; `P8.1`, commit `4204ac7`, DW-221, `ARCH:119`). Miejsce: obok `src/MediaStation.App/Shell/OskWindow.xaml.cs`. Zatwierdzone: nie (headless). Uwaga: decyzja jest już opisana w AD-2 jako wyjątek, więc ADR może być zbędny.
- **adr-osk-text-bypasses-the-orchestrator** — znaki z OSK idą z okna prosto do `TextSink` (CDP `Input.insertText` dla `web`, `SendInput` Unicode ze znacznikiem dla `foreground`), z pominięciem kolejki Orchestratora, Intents i logów (AD-9, AD-13; `P8.4`, `P8.7`, commity `9de32d3`, `108411d`). Miejsce: obok `src/MediaStation.App/Platform/Input/ForegroundTextSink.cs`. Zatwierdzone: nie (headless). Powód z planów: prywatność (R7) i opóźnienie znaku; dwie drogi zamiast jednej przez `SendInput` z decyzji `E:83` (2026-10-18).

Pozostałe decyzje `(auto)` epiki są zapisane w AD albo w Notes i nie przechodzą testu (odwracalne albo bez kompromisu); są w sekcji „Otwarte pytania” jako lista decyzji do odbioru.

## Werdykt odbioru

**rejected** (kryteria zadeklarowane w pliku epiki; werdykt maszynowy wydany bez decyzji człowieka, nie odbiór użytkownika).

Powód jedyny: F25 stoi nierozwiązane. Tekst wpisany D-padem da się odtworzyć z logu aplikacji, co przeczy wynikowi epiki „bez wycieku wpisanego tekstu” (`E:22`) i ograniczeniu „tekst z OSK nigdy nie jest logowany” (`E:43`), choć literalne Done when 5 przechodzi. Po remediacji R1 i jej weryfikacji epika spełnia kryteria na bieżącej maszynie z pozycjami otwartymi poniżej (accepted-with-open-items). Decyzja człowieka (Orchestrator lub użytkownik) może werdykt uchylić, np. uznając F25 za odroczone.

Wszystkie 12 wpisów `done`. Kryteria Done when na bieżącej maszynie:

| Done when | Stan | Dowód | Zostaje na odbiór |
|---|---|---|---|
| 1. OSK na `textFocus`, bez kradzieży fokusu | spełnione | dziś M1, M2, 0 `oskWindowActivated` (`osk-netflix-evidence-20261114-111546`); `OrchestratorOskTests` | TV (DW-109) |
| 2. Znak od razu, wyniki się aktualizują; long OK daje wariant | spełnione | dziś M3 i krok 4b; `BrowserHostTests.Osk`, `OskPanelTests` | — |
| 3. Jeden fokus, kursor nie wychodzi poza okno | spełnione dla wstrzykniętego ruchu | dziś krok 4; `ClipCursorGateTests`, `PointerLandingTests` | mysz fizyczna, żyroskop, inna skala (DW-11, DW-245) |
| 4. Back zamyka rząd wariantów, potem OSK; Home zamyka OSK | spełnione; Back w rzędzie wariantów tylko testem | dziś kroki 5, 6, 7; `OskPanelTests` | Back w rzędzie wariantów pilotem |
| 5. Tekst nie w logach, Intents, view-modelu | literalnie spełnione (żaden napis z tekstem w logu i dowodach; strukturalnie testami, F14), ale tekst odtwarzalny z ciągu Actions w logu (F25) | dziś krok 8; testy kontraktu z F14; log `mediastation-2026-11-14.jsonl` 11:16:11–14 | po R1: sesja wyszukiwania na UM760 i grep logów dnia |
| 6. `Keyboard` według AD-8, w `shell` nic | spełnione testami; żywo tylko otwarcie nad `web` | `OrchestratorOskTests` (`Keyboard_over_native_app…`, `Keyboard_over_moonlight_app…`, `Keyboard_in_shell_mode_is_ignored…`); dziś 6d | `moonlight`/`native` (DW-248) |
| 7. `foreground` przez `SendInput` Unicode ze znacznikiem, hook nie łapie; Notatnik testu | spełnione | dziś 5 testów `ForegroundTextSinkNotepadTests` w 3559/3559 | Klawiatura nad Moonlight (DW-248, DW-247) |
| 8. Vitest dla `childList`; bramki D-pada i pauzy kod 0 | spełnione | Vitest 1983/1983; D-pad dziś kod 0; pauza kod 0 w 8.11 (`netflix-pause-evidence-20261114-090607`) na kodzie strony równym HEAD | DW-230 (krok 9b niestały) |

R1–R13: R1, R2, R3, R4, R7, R9, R11, R12, R13 spełnione z dowodem; R5, R6, R8, R10 spełnione na bieżącej maszynie z częściami przeniesionymi do odbioru (inna skala DPI, fizyczny Alt+Tab i UAC, `moonlight`/`native`, TV i reconnect). R7 (i wynik epiki) jest niespełnione w zamierzonym sensie do czasu R1 (F25). Pozostałe otwarte pozycje są śledzone w DW z właścicielem albo na liście odbioru i nie blokują; ustalenia przeglądu F26–F28 są odroczone albo idą do odbioru.

## Otwarte pytania

### Lista odbioru na UM760 (dla `fp-acceptance`)

1. J3 na TV pilotem: wyszukiwanie w Netflixie, litery D-padem, long OK na polski wariant, „Usuń”, „Spacja”, „123”, „Gotowe”, Back, Home (Done when 1–4; DW-109, DW-111: zamknięcie zaraz po ostatniej literze i ring na starej karcie).
2. Na żywo na produkcie M1–M4 i M6 (DW-222) — dziś PASS na bieżącej maszynie, w odbiorze na TV jako pokaz.
3. Prywatność (Done when 5): po sesji wyszukiwania z tekstem użytkownika grep logów dnia (i snapshotu, jeśli jest zrzucany) — tekst nie występuje.
4. Klawiatura nad prawdziwym `moonlight` z włączonym hostem `alder`: Unicode, polskie znaki i `VK_BACK` w Moonlight/SDL, szybkie klikanie (DW-248, DW-247; R8, Done when 6–7).
5. Po zimnym starcie: brak `oskShowFailed` / `notVisible`, `visibleMs` poniżej 100 (limit 200 ms, DW-257).
6. Monitor o skali innej niż systemowa, jeśli dostępny (DW-11; ryzyko przyjęte, App `SYSTEM_AWARE`).
7. Zwolnienie clipu kursora, gdy obce okno przejmie pierwszy plan przy otwartej OSK, i powrót clipu z aplikacją (DW-243).
8. Mysz fizyczna i żyroskop pilota w OSK: fokus pod kursorem, klik, drżenie (DW-245), brak długiego kliku na warianty (DW-242), brak powtarzania „Usuń” (DW-241); przytrzymanie OK ≥ 600 ms na „Usuń”, „Gotowe” albo literze bez wariantów nic nie robi (F27) — decyzja UX użytkownika: zostawić czy traktować jak OK.
8a. Klawiatura nad Moonlightem albo aplikacją `native` tylko pilotem; z padem D-pad steruje naraz OSK i aplikacją (F26, odroczone do epic-moonlight-native).
9. Pad XInput, pilot HID (Home, Back) i `ClipCursor` w `osk` po podziale `InputHub` (`P8.2:170`; DW-256 `OnRawInput` bez testu, DW-244 DPI ≠ 96).
10. Home pilotem nad obcym oknem (`edge`, `moonlight`, pulpit) (DW-187).
11. Fizyczny Alt+Tab i UAC przy otwartej OSK: OSK zostaje, po powrocie otwiera ją Klawiatura albo OK (decyzja wariant b, `ARCH:296`); aplikacja `foreground` z innym oknem najwyższego poziomu (DW-250).
12. Prawdziwy ekran `limit` (DW-86), profil z PIN-em jako wejście tekstowe (DW-88), inny profil tylko za zgodą użytkownika (DW-87).
13. **DW-230: krok 9b `check-netflix-pause.ps1` jest znanym niestałym czerwonym krokiem** (czerwony 3 razy w 8.4 i z `master` `51f7c84`, zielony w 8.9 i 8.11); w odbiorze wyłączony z werdyktu pauzy z nazwą kroku i wpisu. Właściciel: do przypisania przez Sofię przy zamknięciu (dziś „nieprzypisany”, F22); DW-255 (krok 8e) tak samo.
14. Konto Netflix: w 8.4 i 8.9 kontrola pauzy biegła wielokrotnie, pozycja jednego tytułu mogła się przesunąć (83,04 s przed przebiegiem 8.11); wcześniejsza decyzja użytkownika dla takich przesunięć to „zostaw” (DW-168).
15. **Pytanie do użytkownika: czy treść Notatnika jest nienaruszona?** Test 8.7 przed naprawą `ca0b926` wpisał 635 znaków w przywróconą kartę Notatnika użytkownika (F21); użytkownik został powiadomiony.

### Decyzje `(auto)` epiki do potwierdzenia albo uchylenia przez użytkownika

Najpierw te, które zmieniają zachowanie, przyjmują ryzyko albo wypychają pracę:

- 2026-11-06, Sofia: OSK otwiera każde `textFocus{true}` aplikacji `web`, także autofokus na świeżym `/search?q=` bez OK (`E:91`).
- 2026-11-13, Sofia i Winston: `textFocus{false}` celu zamyka OSK jak „Gotowe”; reload bez pola zostawia OSK otwartą do Back albo „Gotowe” (`E:117`, `ARCH:372`, `ARCH:377`).
- 2026-11-14, Winston: utrata aktywacji okna (Home, Alt+Tab, UAC) nie jest faktem; Alt+Tab na obce okno nie zamyka OSK, po powrocie OSK sama się nie otwiera (`ARCH:296`, `ML:274`).
- 2026-11-14, Winston: fakt pola pamiętany w `Starting` i `Background`, po powrocie OSK otwiera tylko świeże `true` w `Foreground` albo Klawiatura (`ARCH:297`, `ML:271`).
- 2026-11-14, Winston i build 8.10: zmiana `mode` kończy `repeat` i `long`; key-down po 60 s trzymania to nowe naciśnięcie; trzy asercje testów zmienione mimo „bez zmian” w `verify` (`ML:272`, `P8.10:104-138`, T:119).
- 2026-11-14, build 8.8: `CloseApp`/`RestartApp` nad aplikacją z otwartą OSK ignorowane (`P8.8:118`; F15).
- 2026-11-14, sweep 8.11: limit widoczności okna 200 ms zamyka OSK pokazaną po 200–625 ms (`P8.11:217`, DW-257; F16).
- 2026-11-13, build 8.4: okno nieprzezroczyste, bez cienia z mockupu, stała wysokość (`P8.4:164`); 2026-11-14, build 8.5: rząd wariantów w kolumnach klawisza, okno rośnie w górę o 86 px (`P8.5:146`).
- 2026-11-14, build 8.7: `info foregroundTextSent` na każdy klawisz zdradza długość i rytm wpisywania (R7; `P8.7:114`, `P8.7:213`).
- 2026-11-13/14, Sofia i build 8.6: monitor o skali innej niż systemowa niezmierzony, ryzyko przyjęte w DW-11 (`E:116`, `P8.6:112`, `ARCH:127`).
- 2026-11-14, Build lead: Klawiatura nad `moonlight` „nie dotyczy”, bo host `alder` był wyłączony (T:84; DW-248).
- 2026-11-14, Build lead: krok 9b pauzy wyłączony jako znany czerwony krok DW-230 od 8.4 (T:47, `P8.4:238`).
- 2026-11-13, Build lead: 8.12 scalone przy czerwonym kroku 11 kontroli D-pada (DW-226), naprawionym w 8.4 (T:131).
- 2026-11-13, Review 8.1: `verify` spike'a spełniony stroną lokalną z powodu bramki „Kto ogląda?”, pomiar prawdziwego pola przeniesiony do 8.4 (T:11, `P8.1:201`).
- 2026-11-14, Build lead / plan 8.11: zamknięta lista sweepu; odrzucone z nowym właścicielem DW-137, 180, 186, 211, 213, 214, 225 (część), 241, 246, 249, 251, 252; DW-167 zamknięte jako niepodjęte (`P8.11:149-179`).
- 2026-11-11, Sofia: DW-198 i DW-219 do nowej epiki 13 `epic-netflix-player` (`E:109`).
- 2026-11-06 i 2026-11-11, Sofia: bez osobnej story e2e; DW-111, część DW-40, DW-86, 87, 88, DW-187 do odbioru (`E:95`, `E:99`, `E:111`); DW-6 (reset przy ponownej rejestracji hooka) zostaje otwarty (`E:97`).

Pozostałe decyzje `(auto)`: inception i replany Sofii (`E:82-123`), bramka Winstona przed 8.5–8.10 (`ML:266-278`, w tym Backspace na liście AD-1 `ARCH:92-94`), wyjątek AD-2 (`ARCH:119`, `ML:252-257`), „Zmiany AD w budowie” 8.1–8.10 (`ML:260-287`), decyzje budów w Implementation Notes planów (`P8.2:92-122`, `P8.3:147-154`, `P8.4:113-119`, `P8.6:111-114`, `P8.8:119-143`, `P8.9:167`, `P8.11:236`).

### Pytania, których retro nie rozstrzyga

- Czy test Notatnika ma zostać w domyślnym `dotnet test` (A3) — dotyczy maszyny użytkownika, na której biegną merge checki.
- Sprzątanie: pusty folder `mediastation_worktrees\frozen-smoke` zablokowany przez proces (z handoffu Build leada); jeden test `App.Tests` raz czerwony i nieodtwarzalny w przeglądzie 8.8 — dziś 3559/3559, bez powtórki.

## Założenia

- Epika wskazana jawnie (`-H _bmad-output/initiative-mediastation-mvp/tickets/epic-osk`), rozwiązana jako folder przez `tickets.py status <folder>`; `pending_tickets` puste, żaden wpis nie jest `built`.
- Werdykt maszynowy **rejected** wydany bez decyzji człowieka, z jednego powodu (F25); nie jest odbiorem użytkownika. Uznanie F25 za blokujące to ocena retro: literalne Done when 5 przechodzi, ale wynik epiki (`E:22`) i ograniczenie `E:43` mówią o braku wycieku tekstu, a log odtwarza go mechanicznie. Gdyby Orchestrator albo użytkownik uznali F25 za odroczone, werdykt to accepted-with-open-items.
- F25 sprawdzone u źródła: `OrchestratorActionSink.cs:11-18`, `WindowOskPort.cs:425-436` i `:472-479`, `OskPanelModel.cs:175-192`, oraz na dzisiejszym logu przebiegu (`mediastation-2026-11-14.jsonl`, 11:16:11–14: ciąg `action`/`oskActionApplied` odtwarza znacznik kroku 3). Odtworzonego tekstu nie zapisano nigdzie poza tym stwierdzeniem. F26 (`GamepadPolicy.cs:200-212`) i F27 (`InputPolicy.cs:440-445`, `:262-270`, `OskPanelModel.cs:186`, `OskPanelTests.cs:533`, `P8.5:68`) sprawdzone u źródła; F28 przyjęte z raportu przeglądu ze źródłami, bez remediacji.
- Zakres żywych przebiegów i brak kontroli pauzy wynikają z decyzji Orchestratora z 2026-11-14 (auto) w briefie, nie z wyboru retro; Done when 8 dla pauzy oparte na przebiegu z 8.11.
- Zakres planu 8.11 kończy się na HEAD `efc2264` (wywnioskowany, ostatni commit epiki).
- Ustalenia subagentów sprawdzone u źródła przed użyciem w action items: F14 (`check-osk-netflix.ps1:1225-1236`, brak „snapshot”), F15 (`P8.8:118`, `:234`), F20 (`git diff a8707cc^1 a8707cc -- web/page`, czasy commitów `be48045`/`ff6ef00` wobec folderu dowodów pauzy w UTC), F22 (`status: open` DW-222, 226, 228, 230 w DW), F2 (`ARCH:119`), F4 (`ARCH:714`), F21 (`ForegroundTextSinkNotepadTests.cs:486-534`). Pozostałe ustalenia F3, F5–F13 przyjęte z raportu widoków zbiorczych ze źródłami; nie są podstawą remediacji.
- Każda pozycja „Action items” i oba rekordy decyzji są propozycjami; nic nie zostało zastosowane ani zapisane poza tym dokumentem.
