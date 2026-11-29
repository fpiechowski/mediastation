---
title: 'Ponowne wejście do przeglądarki pokazuje pasek zadań Windows'
type: bugfix
ticket: '11'
created: '2026-11-29'
status: built
baseline_revision: '000f054955a6a43623117c0ea1233334f47daac2'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: [oversized]
deferred:
  - summary: >-
      SW_SHOWNOACTIVATE może nie przywrócić zminimalizowanego okna kiosku Edge albo przywrócić je do normalnego, nie pełnoekranowego prostokąta.
    evidence: |-
      Windows dokumentuje SW_SHOWNOACTIVATE jako pokazanie okna w ostatnim rozmiarze i położeniu, bez aktywacji. Zachowanie wobec zminimalizowanego okna Chromium w trybie --kiosk nie jest zmierzone, bo kontrole na żywo są wyłączone. Rozstrzygnie to ponowne wejście do Netflixa z Home na UM760 (odbiór epiki): pasek zadań niewidoczny i okno na cały monitor. Gdy okno zostaje iconic, wykonawca kończy CommandFailed(Unexpected) po 10 x 50 ms (pokryte testem).
    location: >-
      src/MediaStation.App/Platform/Window/Win32WindowApi.cs:40
    severity: medium (unverified)
  - summary: >-
      Gdy zaległa minimalizacja nie wylądowała w 10 x 50 ms, Activate nie widzi okna jako iconic i nie wysyła przywrócenia; późna minimalizacja schowa okno po foreground i raise.
    evidence: |-
      Zachowanie sprzed zmiany: WaitForPostedMinimize ma ograniczony czas, a test Activate_after_a_minimize_that_never_lands_waits_a_bounded_time_and_takes_the_foreground je opisuje. Ta zmiana go nie wprowadza ani nie pogarsza.
    location: >-
      src/MediaStation.App/Platform/Window/WindowCommandExecutor.cs:WaitForPostedMinimize
    severity: low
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

- 2026-11-29 (auto), Dev 14.11, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): zmiana według planu, bez odstępstw. `WindowShow.RestoreNoActivate` (`IWindowApi.cs`), mapowanie na `SW_SHOWNOACTIVATE` (`Win32WindowApi.cs`). `Activate` czyta `IsChromiumKiosk` raz przed przywróceniem (`bool? kiosk`) i używa tego wyniku także dla `RaiseAsync`; okno nie iconic czyta go po foreground jak dotąd (kolejność `foreground`, `isChromium`, `raise`).
- Testy: `FakeWindowApi` zapisuje pary `(hwnd, show)` (`ShowsByWindow`) i traktuje `RestoreNoActivate` jak `Restore`. Trzy istniejące testy dostały nowe listy dla kiosku. Nowe: `Activate_iconic_non_chromium_window_restores_with_activation_and_does_not_raise`, `Kiosk_re_entry_after_home_sends_the_same_commands_as_the_first_entry_and_no_activating_show`, `The_win32_adapter_restores_the_kiosk_window_without_activation_and_other_windows_with_it` (`OskWindowSourceTests.cs`, tekst źródła jak test mapowania `HideOsk`).
- Niespodzianka: minimalizacja jest postowana, więc `MinimizeWindow` nie wywołuje `IsIconic`. Okno staje się iconic w fake dopiero przy odczycie w `WaitForPostedMinimize`. Test sekwencji nie sprawdza iconic zaraz po `MinimizeWindow`.
- Test sekwencji na kodzie bazowym (`WindowCommandExecutor.cs` z `000f0549`, enum i mapowanie zostawione) pada: indeks 0, oczekiwane `isChromium`, jest `show:Restore`.

## Plan Change Log

## Review Triage Log

### 2026-11-29 — Review pass
- verdicts: 18 findings — high 0, medium 1, low 9, false 4, maybe-false 4
- findings:
  - `[maybe-false]` `[defer]` (blind) SW_SHOWNOACTIVATE przywraca okno do ostatniego rozmiaru, a nie do stanu zmaksymalizowanego — Design Notes planu: Chromium zdejmuje maksymalizację przed pełnym ekranem, więc rozmiar ostatni to cały monitor; nie zmierzone, rozstrzygnie odbiór na UM760; wpis w `deferred` (medium, unverified).
  - `[low]` `[patch]` (blind) komentarz klasy twierdzi, że żaden krok nie aktywuje okna z tła, a krok foreground je aktywuje — komentarz przeredagowany: przywrócenie nie aktywuje, foreground bierze łańcuch odblokowania.
  - `[low]` `[reject]` (blind) brak rezerwy i testów, gdy foreground padnie po przywróceniu bez aktywacji — wiersz „Foreground odrzucony” daje `CommandFailed(ForegroundDenied)` jak dziś i Orchestrator decyduje dalej. Testy odrzuconego show i okna, które nie wraca, biegną z domyślnym kioskiem i oknem iconic, więc idą ścieżką `RestoreNoActivate`. Rezerwa to nowa gałąź poza intencją.
  - `[low]` `[patch]` (blind) nazwa i komentarze testu sekwencji nie pasują do treści — nazwa zostaje (to sformułowanie planu), komentarz „Home” zyskał dowód: asercja `(100, MinimizeNoActivate)` przed czyszczeniem listy.
  - `[low]` `[reject]` (blind) `bool? kiosk` rozprasza jedną decyzję na dwa miejsca — plan nakazuje jeden odczyt przed przywróceniem i ten sam wynik dla raise; brak nazwanej szkody.
  - `[low]` `[reject]` (blind) mieszanie języków w komentarzach — AGENTS.md: istniejący tekst nie jest przepisywany przy małej zmianie.
  - `[maybe-false]` `[defer]` (edge) SW_SHOWNOACTIVATE może zostawić okno iconic i ponowne wejście kończy się `Unexpected` bez rezerwy — ten sam wpis `deferred`; ścieżka błędu pokryta testem `Restore_that_never_clears_is_unexpected_and_skips_foreground`.
  - `[maybe-false]` `[defer]` (edge) okno zmaksymalizowane przed minimalizacją wraca do normalnego prostokąta — ten sam korzeń co pierwsza uwaga blind, ten sam wpis `deferred`.
  - `[low]` `[reject]` (edge) rezerwa przez ponowną minimalizację, gdy foreground padnie po przywróceniu — jak trzeci wiersz: nowa gałąź, spekulacja.
  - `[low]` `[reject]` (edge) `IsChromiumKiosk` pasuje do każdego `Chrome_WidgetWin_*` (Electron, CEF) — zachowanie sprzed zmiany (raise już tak działał); takie okno i tak dostaje foreground, brak szkody.
  - `[low]` `[defer]` (edge) zaległa minimalizacja po limicie czekania — zachowanie sprzed zmiany; wpis w `deferred` (low).
  - `[false]` (edge) brak testów kiosku z odrzuconym show i oknem, które nie wraca — `Show_refused_by_the_system_is_unexpected_and_logged` i `Restore_that_never_clears_is_unexpected_and_skips_foreground` mają okno iconic i kiosk domyślnie, więc dotykają `RestoreNoActivate`.
  - `[low]` `[reject]` (edge) claim „inne okna zostają przy SW_RESTORE” pomija okna Electron — jak dziesiąty wiersz, zachowanie sprzed zmiany.
  - `[medium]` `[patch]` (verification-gap) brak testu mapowania `RestoreNoActivate` na `SW_SHOWNOACTIVATE`; zmiana mapowania zostawia testy zielone — dodany test źródła `The_win32_adapter_restores_the_kiosk_window_without_activation_and_other_windows_with_it` obok testu mapowania `HideOsk`, commit 92d86c08.
  - `[false]` `[reject]` (intent) testy sprawdzają kolejność komend na fałszywym API, nie geometrię i pasek zadań — granica weryfikacji z biletu: kontrole na żywo wyłączone, punkt `not-applicable`, odbiór epiki na UM760. To opis, nie defekt.
  - `[maybe-false]` `[defer]` (intent) mechanizm (SW_RESTORE z tła odsłania pasek) i działanie SW_SHOWNOACTIVATE nie są pokazane testem ani logiem — ten sam wpis `deferred`; wynika z odczytu kodu i dokumentacji Win32 (Design Notes planu).
  - `[false]` `[reject]` (intent) zmiana dotyka tylko wykonawcy komend, nie BrowserHosta ani geometrii okna (czytania R2 i R3) — plan zapisał to jako decyzję 2026-11-29 (auto) w Design Notes; zakres z intencji planu, nie błąd.
  - `[false]` `[reject]` (intent) kryterium 4 (brak reprodukcji) bez rozstrzygnięcia — wymaga reprodukcji na żywo, wyłączonej; odbiór epiki.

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

### Dev (2026-11-29, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series))

Status: built. Commit z kodem i testami: `92d86c08635d4090bb3bf01305e1f639a28bdfbb`.

**Zmiana:** okno kiosku Chromium wraca z minimalizacji przez `SW_SHOWNOACTIVATE` (`WindowShow.RestoreNoActivate`) zamiast `SW_RESTORE`. Dalsze kroki jak przy pierwszym wejściu: foreground łańcuchem odblokowania, potem `RaiseAsync`. Inne okna (Moonlight, native) zostają przy `SW_RESTORE`.

**Pliki:**
- `src/MediaStation.App/Platform/Window/IWindowApi.cs` -- nowa wartość `RestoreNoActivate` z komentarzem.
- `src/MediaStation.App/Platform/Window/Win32WindowApi.cs` -- mapowanie na `SW_SHOWNOACTIVATE`.
- `src/MediaStation.App/Platform/Window/WindowCommandExecutor.cs` -- `Activate`: jeden odczyt `IsChromiumKiosk` przed przywróceniem, ten sam wynik dla `RaiseAsync`; komentarz klasy.
- `tests/MediaStation.Core.Tests/WindowCommandExecutorTests.cs` -- fake z `ShowsByWindow`, trzy testy ze zmienionymi listami, test okna innego niż kiosk, test sekwencji pierwsze wejście → Home → ponowne wejście.
- `tests/MediaStation.Core.Tests/OskWindowSourceTests.cs` -- test mapowania Win32.

**Przegląd (thorough, cztery soczewki):** 18 uwag, 18 wierszy w `## Review Triage Log`. Naprawione (patch): 3 (medium 1, low 2). Odroczone: 2 wpisy w `deferred` (medium unverified: zachowanie `SW_SHOWNOACTIVATE` na prawdziwym oknie kiosku, z pięcioma wierszami; low: zaległa minimalizacja, zachowanie sprzed zmiany). Odrzucone: 6 low i 4 false, powody w dzienniku.

**Follow-up review recommended:** `false`. Pierwszy przebieg: patche high 0, medium 1 (próg to high albo dwa medium).

**Weryfikacja:** komendy, kody wyjścia i commity w `## Verification`, tabela „Record”. Punkty na żywo: `not-applicable`, powód `live checks off`.

**Ryzyka resztkowe:** mechanizm (SW_RESTORE z tła odsłania pasek) wynika z odczytu kodu i dokumentacji, nie z pomiaru. Kontrole na żywo są wyłączone. Czy `SW_SHOWNOACTIVATE` przywraca okno kiosku na cały monitor bez paska zadań, rozstrzygnie odbiór epiki na UM760. Gdy pasek nadal się pojawia, to nowy wpis (druga możliwa przyczyna: geometria okna przed foreground, opisana w Design Notes).

### Record (Dev 14.11, 2026-11-29, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series))

| Komenda | Kod wyjścia | Commit |
|---|---|---|
| nowy test sekwencji na `WindowCommandExecutor.cs` z `000f0549` (enum i mapowanie zostawione): `dotnet test --project tests/MediaStation.Core.Tests --configuration Release --filter "FullyQualifiedName~Kiosk_re_entry"` | 2: pada na indeksie 0, oczekiwane `isChromium`, jest `show:Restore` | baza `000f0549` + kod testu |
| `dotnet build MediaStation.slnx --configuration Release` | 0, 0 błędów, ostrzeżenia `CS8602` z `OrchestratorLoopTests.cs`, spoza zmiany | `92d86c08` |
| `dotnet test MediaStation.slnx --configuration Release --no-build --filter "Category!=Desktop"`, przebieg pierwszy, przed patchami przeglądu | 2: 5382 zielone, 1 czerwony w `MediaStation.App.Tests` | drzewo przed `92d86c08` |
| to samo, przebieg drugi (ta sama zawartość kodu) | 0: 5383 zielone | drzewo przed `92d86c08` |
| to samo po patchach przeglądu (testy i komentarz) | 2: 5383 zielone, 1 czerwony `SingleInstanceTests.An_abandoned_mutex_is_taken_with_a_warning` (DW-348, znany flake); osobno 3 razy zielony | `92d86c08` |
| `dotnet test --project tests/MediaStation.Core.Tests --configuration Release --filter "Category!=Desktop&(FullyQualifiedName~WindowCommandExecutorTests\|FullyQualifiedName~OskWindowSourceTests)"` | 0: 86 zielonych | `92d86c08` |
| `git diff --check -- src tests` | 0 | `92d86c08` |
| `file` na 5 zmienionych plikach | wszystkie z `CRLF` | `92d86c08` |

DW-348: test i jego kod nie są w diffie (`git diff 000f0549 -- tests/MediaStation.App.Tests` pusty). Pełny przebieg przeszedł raz bez czerwonego i padł dwa razy na tym jednym teście; osobno przeszedł 3 razy. Wpis DW-348 w `deferred-work.md` opisuje to samo. Werdykt: flake, bez drugiego przebiegu.

Audyt macierzy I/O (każdy wiersz ma test, który biegł i przeszedł): „Pierwsze wejście” i „Ponowne wejście” -- `Kiosk_re_entry_after_home_sends_the_same_commands_as_the_first_entry_and_no_activating_show`; „Okno inne niż kiosk, iconic” -- `Activate_iconic_non_chromium_window_restores_with_activation_and_does_not_raise`; „Przywrócenie odrzucone” -- `Show_refused_by_the_system_is_unexpected_and_logged`; „Okno nie wraca” -- `Restore_that_never_clears_is_unexpected_and_skips_foreground`; „Foreground odrzucony” -- istniejące testy `ForegroundDenied` w `WindowCommandExecutorTests`.
