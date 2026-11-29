---
title: 'Ponowne wejście do przeglądarki pokazuje pasek zadań Windows'
type: bugfix
ticket: '11'
created: '2026-11-29'
status: ready-for-dev
baseline_revision: '000f054955a6a43623117c0ea1233334f47daac2'
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: [oversized]
deferred: []
---

<intent-contract>

## Intent

**Problem:** Pierwsze wejście do aplikacji `web` daje okno kiosku Edge na cały ekran bez paska zadań. Ponowne wejście po Home pokazuje pasek zadań. Jedyna różnica w komendach okna to krok przywrócenia w `WindowCommandExecutor.Activate`: okno zminimalizowane dostaje `SW_RESTORE` przez `ShowWindowAsync`, przed `TakeForeground` i `RaiseAsync`.

**Approach:** `SW_RESTORE` to komenda, która aktywuje okno. Wykonuje ją wątek Edge, a Edge nie ma wtedy prawa do pierwszego planu (pierwszy plan ma shell MediaStation). Windows odmawia aktywacji i miga przyciskiem Edge na pasku zadań, a miganie odsłania pasek. Przy pierwszym wejściu żadna komenda nie aktywuje okna z tła. Poprawka: okno kiosku Chromium wraca z minimalizacji bez aktywacji (`SW_SHOWNOACTIVATE`), a dalsze kroki są te same co przy pierwszym wejściu: foreground łańcuchem odblokowania, potem `RaiseAsync`. Inne okna (Moonlight, native) zostają przy `SW_RESTORE`.

## Boundaries & Constraints

**Always:** Kolejność AD-5 bez zmian: opuszczenie `pause` → `mute` → `minimize`, aktywacja przywrócenie → foreground → `unmute`. Nigdy `SW_HIDE` dla przeglądarki. `RaiseAsync` tylko po udanym foreground i tylko dla kiosku Chromium. Wykonawca nie rzuca (AD-4). Win32 tylko w `Win32WindowApi` (AD-15). CRLF w każdym zmienianym pliku.

**Never:** Bez zmian w Orchestratorze (`Orchestrator.Launch.cs`, `Orchestrator.Attach.cs`, `Orchestrator.Leave.cs`), w kolejności Home, w `ShowShellWindow` i w BrowserHost (BrowserHost nie ma kodu przy przywróceniu okna). Bez globalnego `TOPMOST`, bez zmiany flag Edge (`--kiosk`). Bez zmian w plikach wpisu 14.2 (`src/MediaStation.Core/Supervise/`, `src/MediaStation.App/Supervise/`). Bez nowego pola w logu `windowCommand` (kontrakt logu AD-5 zostaje). Bez zmian AD-1, AD-9, AD-15.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Pierwsze wejście | `ActivateWindow` okna kiosku, okno nie jest iconic | `foreground` → `isChromium` → `raise`, bez komendy show | brak |
| Ponowne wejście | `MinimizeWindow` (`minimizeNoActivate`), potem `ActivateWindow` tego samego okna kiosku | `isChromium` → `show:RestoreNoActivate` → `foreground` → `raise`; żadne `show:Restore` ani `show:Show` nie trafia do okna kiosku | brak |
| Okno inne niż kiosk, iconic | `ActivateWindow` okna z `IsChromiumKiosk = false` | `isChromium` → `show:Restore` → `foreground`, bez `raise` | brak |
| Przywrócenie odrzucone | `ShowAsync` zwraca `false` | `CommandFailed(Unexpected)`, bez foreground i raise | wpis `windowCommand` z `result=Unexpected` |
| Okno nie wraca | okno zostaje iconic po 10 × 50 ms | `CommandFailed(Unexpected)`, bez foreground | jak dziś |
| Foreground odrzucony | łańcuch `direct` → `attach` → `alt` bez sukcesu | `CommandFailed(ForegroundDenied)`, bez `raise` | jak dziś |

</intent-contract>

## Code Map

- `src/MediaStation.App/Platform/Window/WindowCommandExecutor.cs:179-218` -- `Activate`: `WaitForPostedMinimize`, przywrócenie z pollingiem `IsIconic` (`RestorePolls`, `RestorePollInterval`), `TakeForeground`, `RaiseAsync` dla `IsChromiumKiosk`. Tu jest poprawka. `TakeForeground`, `Minimize`, `ShowShellWindow` i `Report` bez zmian.
- `src/MediaStation.App/Platform/Window/IWindowApi.cs:6-28` -- enum `WindowShow`; nowa wartość obok `Restore`, z komentarzem (mapowanie na `SW_SHOWNOACTIVATE`, tylko okno kiosku Chromium przy powrocie).
- `src/MediaStation.App/Platform/Window/Win32WindowApi.cs:33-48` -- `ShowAsync`: `switch` rzuca na nieznanej wartości, więc nowa wartość musi dostać mapowanie `SHOW_WINDOW_CMD.SW_SHOWNOACTIVATE`.
- `tests/MediaStation.Core.Tests/WindowCommandExecutorTests.cs` -- `FakeWindowApi` (linie 10-161): `ChromiumKiosk` domyślnie `true`, `ShowAsync` zdejmuje iconic tylko dla `Restore` (linia 111), `Shows` bez `hwnd`. Testy z `show:Restore` w oczekiwanej liście (linie 372, 402, 415) mają dziś okno kiosku.
- Tylko do odczytu: `Orchestrator.Attach.cs:70-74` (pierwsze wejście: `ActivateWindow`), `Orchestrator.Launch.cs:75-83` (`OnResume`: `ActivateWindow`), `Orchestrator.Leave.cs:46` (`MinimizeWindow` po `pause`). Inne implementacje `IWindowApi` (`MoonlightHostTests`, `NativeAppHostTests`, `OskWindowExecutorTests`, `OskWindowHarnessTests`) nie zależą od enumu i zostają.

## Tasks & Acceptance

**Execution:**
- [ ] `src/MediaStation.App/Platform/Window/IWindowApi.cs` -- dodać `WindowShow.RestoreNoActivate` z komentarzem -- przywrócenie bez aktywacji.
- [ ] `src/MediaStation.App/Platform/Window/Win32WindowApi.cs` -- zmapować `RestoreNoActivate` na `SW_SHOWNOACTIVATE` -- bez tego `ShowAsync` rzuca.
- [ ] `src/MediaStation.App/Platform/Window/WindowCommandExecutor.cs` -- w `Activate` dla okna iconic odczytać `IsChromiumKiosk` raz, przed przywróceniem; kiosk dostaje `RestoreNoActivate`, inne okno `Restore`; ten sam wynik decyduje o `RaiseAsync` po foreground (bez drugiego odczytu). Okno nie iconic: kolejność jak dziś. Zaktualizować komentarz klasy i metody -- jedna droga bez aktywacji z tła.
- [ ] `tests/MediaStation.Core.Tests/WindowCommandExecutorTests.cs` -- (1) w `FakeWindowApi` `RestoreNoActivate` zdejmuje iconic tak jak `Restore`, a fake zapisuje też pary `(hwnd, show)`; (2) nowy test sekwencji pierwsze wejście → Home → ponowne wejście na jednym egzemplarzu wykonawcy: `ActivateWindow(100)` na oknie nie iconic, `ShowShell` z foreground przestawionym na shell 200, `MinimizeWindow(100)` (`minimizeNoActivate`), `ActivateWindow(100)`; test sprawdza, że komendy ponownego wejścia po kroku przywrócenia (`foreground`, `raise`, bez odczytów `isChromium`) są te same co przy pierwszym wejściu i że żadne `Restore` ani `Show` nie trafia do okna 100; (3) testy z linii 372, 402 i 415 dostają nowe oczekiwane listy dla kiosku, a test z `ChromiumKiosk = false` sprawdza `show:Restore` i brak `raise`; (4) wiersze macierzy „Przywrócenie odrzucone” i „Okno nie wraca” dla kiosku -- dowód kryteriów 1-3 biletu.

**Acceptance Criteria:**
- Given okno kiosku Chromium po pierwszym wejściu i po Home, when Orchestrator wysyła `ActivateWindow` tego okna, then wykonawca nie wysyła do niego komendy show, która aktywuje okno (`Restore`, `Show`), a po przywróceniu komendy okna są te same co przy pierwszym wejściu: `foreground`, potem `raise` (odczyty `isChromium` się nie liczą; kryteria 1 i 2 biletu).
- Given kod z `baseline_revision`, when biegnie nowy test sekwencji, then test pada na `show:Restore`; na kodzie z poprawką przechodzi (kryterium 3 biletu).
- Given okno Moonlight albo native (nie kiosk Chromium) zminimalizowane, when przychodzi `ActivateWindow`, then wykonawca wysyła `Restore` jak przed poprawką, a `raise` nie biegnie.
- Given cała solucja, when biegnie `dotnet test --filter "Category!=Desktop"`, then wszystkie testy przechodzą (znany flake DW-348 porównać z `master`, zanim padnie werdykt).

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

- Decision (2026-11-29 (auto), Plan 14.11, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): przyczyna z odczytu kodu i dokumentacji Win32, bez pomiaru, bo kontrole na żywo są wyłączone. `SW_RESTORE` i `SW_SHOWNORMAL` aktywują okno; `SW_SHOWNOACTIVATE` przywraca okno zminimalizowane do ostatniego rozmiaru i położenia bez aktywacji. Okno kiosku Chromium nie jest zmaksymalizowane (Chromium zdejmuje maksymalizację przed pełnym ekranem), więc jego normalne położenie to cały monitor i oba przywrócenia dają ten sam prostokąt, co AD-1 zmierzył dla `SW_RESTORE`.
- Decision (2026-11-29 (auto), Plan 14.11): AD-1 i AD-5 mówią „restore”; `SW_SHOWNOACTIVATE` też przywraca okno z minimalizacji, więc reguła się nie zmienia. Zdanie AD-1 o `SW_RESTORE` to zapis pomiaru spike'a 6.1, nie reguła. Brak zmiany architektury; nazwę komendy w tekście AD-1 może dopisać Winston przy następnej zmianie.
- Decision (2026-11-29 (auto), Plan 14.11): bez czekania na geometrię okna przed foreground (nowa metoda `IWindowApi` z `GetWindowRect` i monitorem). Druga możliwa przyczyna, aktywacja okna przed pełnym prostokątem, nie ma dowodu, a pomiar DPI przy oknie innego procesu to większe ryzyko. Gdy odbiór na UM760 pokaże pasek zadań po tej poprawce, to nowy wpis z tą drogą.
- Golden sequence (fake): pierwsze wejście `["foreground", "isChromium", "raise"]`; ponowne wejście `["isChromium", "show:RestoreNoActivate", "foreground", "raise"]`.

## Verification

Maszyna: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), sprawdzona przy planowaniu 2026-11-29.

**Commands:**
- `dotnet build MediaStation.slnx --configuration Release` -- expected: exit 0, bez nowych ostrzeżeń.
- `dotnet test MediaStation.slnx --configuration Release --filter "Category!=Desktop"` -- expected: exit 0, nowy test sekwencji w `WindowCommandExecutorTests` przechodzi.
- `git diff --check` i `git diff --stat` -- expected: bez błędów białych znaków; CRLF zachowany (diff nie obejmuje całych plików).
- Zapis każdej komendy: komenda, kod wyjścia, commit.

**Live (not-applicable: live checks off):**
- Kryterium 4 biletu: reprodukcja na UM760 (Netflix z Home, Home, ponowne wejście, pasek zadań po ustabilizowaniu okna) -- `not-applicable`, powód `live checks off`; idzie do odbioru epiki na UM760.
- Kryterium 3 biletu, część na ekranie: ten sam obszar pokrycia ekranu i brak paska zadań przy obu aktywacjach -- `not-applicable`, powód `live checks off`; odbiór epiki na UM760.

## Auto Run Result

Status: ready-for-dev (halt after planning). Plan 14.11, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), 2026-11-29, baza `000f054955a6a43623117c0ea1233334f47daac2`. Bez zmian kodu w tym etapie.
