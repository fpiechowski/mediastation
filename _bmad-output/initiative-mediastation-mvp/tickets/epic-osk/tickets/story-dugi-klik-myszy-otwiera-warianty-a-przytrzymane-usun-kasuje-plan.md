---
title: "Długi klik myszy otwiera warianty, a przytrzymane „Usuń” kasuje powtarzalnie"
ticket: 16
status: blocked
blocked_at: "2026-11-15"
blocked_reason: "AD-8/AD-9 decision needed (Winston): held OK on Usun needs InputHub to emit repeat for OK in osk, which AD-8 forbids (repeat only for arrows; OK never); mouse hold timing in the panel vs 'InputHub owns timing' and 'panel confirms on release' (AD-8, AD-9); DW-264 owner waits on Winston"
---

## Auto Run Result

Etap planu (2026-11-15), `bmad-build-auto` z trasą `full`, z zatrzymaniem po planie. Zakończony statusem `blocked` przed napisaniem planu. Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series; sprawdzone komendą z AGENTS.md). Gałąź `ticket/8.16-dugi-klik-myszy-otwiera-warianty-a-przytrzymane-usun-kasuje`, HEAD `4490d0c`, drzewo czyste. Kod niezmieniony, nic nie biegło na żywo.

**Blokada: ticket wymaga zmiany reguł AD-8 i AD-9, a ani ticket, ani epika nie zapisują decyzji Winstona.** DW-264 ma `owner: Sofia (nowe wpisy do epiki) po decyzji Sally (UX) i Winstona (AD-9)`, a Notes ticketu zwalniają z czekania tylko na Sally. Reguła „Zmiana AD w budowie” (Consistency Conventions) mówi, że zmiana pasująca do obu punktów idzie przez architekturę. Brief tej sesji mówi: jeśli potrzebne są reguły AD-8, to `blocked` dla Winstona.

1. **Przytrzymane OK pilota na „Usuń” (wymaganie 2).** AD-8: „`repeat` dostają wyłącznie strzałki; OK, Back, Home i Keyboard nigdy”. Dalej: OK w `osk` dostaje `press` dopiero na key-up przed progiem, a po progu samo `long` i już nic. Kod robi to samo: `InputHolds.IsRepeatable` przyjmuje tylko strzałki, `InputPolicy.OnKey` przy key-up po `long` nie daje żadnej Action, a `OskPanelModel.Apply` bierze OK tylko jako `press` i `long`. Panel (App, wątek okna) nie zna fokusu polityki ani chwili puszczenia OK po `long`. Kasowania aż do puszczenia nie da się więc zrobić bez nowej emisji w InputHub, który według AD-8 jest właścicielem timingu.
   - Propozycja dla Winstona: OK w `osk` po `long` dostaje `repeat` co `timing.repeatIntervalMs` (120 ms w `tools/samples/config/input.json`), aż do key-up. Używa tej samej siatki `InputHolds`, więc `SyncMode` i `MaxRepeatHoldMs` kończą ją bez emisji, a jeden termin `long` się nie zmienia. Panel na „Usuń” kasuje jeden znak przy `long` i jeden przy każdym `repeat`; na pozostałych klawiszach `repeat` nic nie robi. Krótkie OK działa jak dziś: jeden znak na key-up.
   - Skutek: „jeden znak znika od razu” znaczy dla OK „w chwili rozpoznania przytrzymania” (`longPressMs`, 600 ms), a nie na key-down, bo AD-8 każe dawać OK w `osk` `press` dopiero na key-up. Odczyt „na key-down” odwracałby tę regułę.
2. **Mysz: długi klik i przytrzymane „Usuń” (wymagania 1 i 2).** AD-9 „Wskaźnik” i AD-8 „Zwolnienie przycisku”: „Panel zatwierdza klawisz na zwolnieniu przycisku”. AD-8: „InputHub jest właścicielem timingu (repeat, long-press)”. Długi klik, który otwiera rząd po progu, i kasowanie w trakcie trzymania wymagają zegara przytrzymania w panelu (`OskPanelController` na wątku okna; DW-242 nazywa to „kontroler dostaje zegar przytrzymania”), z progami `timing.longPressMs` i `timing.repeatIntervalMs` z `input.json`, oraz akcji przed zwolnieniem przycisku.
   - Pytanie: czy panel może mieć ten zegar dla własnych komunikatów myszy (wyjątek od „InputHub jest właścicielem timingu”)?
   - Pytanie: czy długi klik i przytrzymane „Usuń” mogą działać w progu, przed zwolnieniem (wyjątek od „zatwierdza na zwolnieniu”; „Gotowe” i klik bez przytrzymania bez zmian)?
   - Pytanie: czy pierwszy znak przy myszy ma znikać w progu, jak przy OK (spójne z punktem 1), czy na wciśnięciu przycisku?

**Ustalenia na następną budowę (kod na `4490d0c`):**
- `src/MediaStation.App/Shell/OskPanelModel.cs`: `Apply` (OK `press`, `long`), `Click`, `Press`, `OpenVariants`; `OskKey.HasVariants`.
- `src/MediaStation.App/Shell/OskPanelController.cs`: `Pointer` (Down zapamiętuje klawisz, Up na tym samym klawiszu to `Click`; baza pozycji po `Show`).
- `src/MediaStation.App/Shell/OskWindow.xaml.cs`: `RaisePointer` (`PreviewMouseMove`, `PreviewMouseLeftButtonDown`, `PreviewMouseLeftButtonUp`).
- `src/MediaStation.App/Platform/Window/WindowOskPort.cs`: `OnPointer`, `OnDeliver` i `Perform`. Wpisy `oskPointerApplied` i `oskActionApplied` mają tylko `showId`, `event`, `focusChanged`, `typed`, `deleted` i `close` (R7, lista 8.13).
- `src/MediaStation.Core/Input/InputHolds.cs`: `IsRepeatable`, `NewHeldKey`, `TryArmLong`, `CollectRepeats`, `SyncMode`.
- `src/MediaStation.Core/Input/InputPolicy.cs`: `OnKey`, `OnTimer` i `RequiresLongPress`.
- `web/` nie jest potrzebny: zmiana obejmuje panel, InputHub i kontrolę, więc kontrola pauzy nie biegnie (DW-166, DW-230).
- A6: zmiana dotyka ścieżki wejścia okna OSK (komunikaty myszy panelu) i polityki wejścia (InputHub). Nie dotyka zamykania okna ani ruchu kursora w callbacku hooka (8.15). Niezależny przegląd jest wskazany ze względu na nową maszynę stanów przytrzymania na wątku okna.
