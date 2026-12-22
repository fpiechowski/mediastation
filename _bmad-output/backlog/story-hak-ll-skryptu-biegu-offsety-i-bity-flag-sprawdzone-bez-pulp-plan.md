---
title: 'Hak LL skryptu biegu: offsety i bity flag sprawdzone bez pulpitu, wstrzyknięcie `SendInput` i `SetCursorPos` w przypadku pulpitu'
type: feature
ticket: '43'
created: '2026-12-22'
status: built
baseline_revision: '4fa49f3115a561cbc80ce710d59e64f4d7e38855'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred:
  - id: DW-NEW-backlog-43-1
    severity: medium
    summary: 'SetCursorPos bez flagi: przypadek input-hook-setcursorpos-injected zatrzymuje cały żywy bieg w L5, linie info/CASE zależą od czasu'
---

<intent-contract>

## Intent

**Traces:** REQ-01, REQ-02, REQ-03, REQ-04, REQ-05, REQ-06 (ticket backlog-43, MED-156, `covers: []`; źródło DW-515; AD-21 „bezczynność, przypadki pulpitu tylko w żywym biegu”, AD-22 „L5”)

**Problem:** Hak LL skryptu biegu (`MediaStationLiveRun.InputHook` w `tools/live-run/idle.ps1`) czyta `flags` z offsetów 8 i 12 jako liczb w kodzie, a `ConvertTo-LiveRunInputEvent` czyta bity `0x10` i `0x01`. Żaden test nie porównuje ich z Win32 i żaden przypadek nie startuje haka. Zły offset albo bit daje fałszywe `user-returned` albo żywy bieg przy użytkowniku.

**Approach:** Hak dostaje dwie stałe offsetów; self-test skryptu biegu porównuje je z `Marshal.OffsetOf` własnych definicji `KBDLLHOOKSTRUCT` i `MSLLHOOKSTRUCT` (wyrocznia w self-teście), a bity z `LLKHF_INJECTED` i `LLMHF_INJECTED` przez wynik `ConvertTo-LiveRunInputEvent`. `check-checks-module.ps1` dostaje dwa przypadki pulpitu na liście `$desktopCases` (hak przez `New-LiveRunInputHookWatch`, wstrzyknięcie przez `SendInput` i `SetCursorPos`) i jeden przypadek bez pulpitu, który kompiluje typ wstrzykiwania; mapa dostaje dwie pozycje.

## Boundaries & Constraints

**Always:**
- `Get-IdleVerdict`, progi bezczynności i wynik `user-returned` zostają bez zmiany (`tools/MediaStation.Checks.psm1` bez zmiany; `Get-LiveRunInputVerdict`, `Invoke-LiveRunIdleDecision` bez zmiany).
- Hak czyta `flags` z tych samych offsetów co dziś (8 i 12); zmienia się tylko to, że offset jest nazwaną stałą, którą test czyta.
- Kod C# jest w składni C# 5 (Windows PowerShell 5.1 kompiluje go `Add-Type`; L5 uruchamia `check-checks-module.ps1 -DesktopOnly` w 5.1).
- Wyrocznia (definicje struktur Win32 i wartości `LLKHF_INJECTED = 0x10`, `LLMHF_INJECTED = 0x01`) jest w self-teście, nie w kodzie haka.
- Liczba przypadków `SELFTEST PASS: <n> cases` nie jest mniejsza niż na bazie `4fa49f31`.
- Reguły AST listy pulpitu (`nodesktop-cases-in-branch`, `nodesktop-branch-rule`, `desktop-only-own-source-mutations`, reguła zmiennych `Invoke-DesktopCases`) zostają zielone bez zmiany reguł.
- Pozycje mapy: osobny blok nowych wierszy, żaden istniejący wiersz `tools/coverage-map.json` się nie zmienia (scalenie z backlog-41 i backlog-46).

**Never:**
- Żaden przypadek pulpitu w tej sesji: `check-checks-module.ps1` tylko z `-NoDesktop`; `tools/live-run.ps1` tylko z `-SelfTest`; żaden `tools/check-*.ps1` bez `-SelfTest`; żaden test `Category=Desktop`; żadna aplikacja ani Edge z oknem. Przełącznik `live_run` zostaje `false`.
- Żadnego wywołania `Start()` haka, `SendInput` ani `SetCursorPos` poza `Invoke-DesktopCases`.
- Żadnej nowej mutacji `-BreakRule` (decyzja D3): nowe dziecko self-testu wydłuża bramkę, a backlog-45 (krótszy self-test skryptu biegu) idzie po tym tickecie.
- Żadnej reguły dla checków z kursorem, gdy `SetCursorPos` nie ma flagi wstrzyknięcia (Boundaries ticketu; ticket naprawczy po pierwszym żywym biegu).
- Żadnej zmiany w `tools/MediaStation.Checks.psm1`, `tools/coverage-map.schema.md`, `tools/run-gates.ps1`, `tools/live-run/{start,report,plan,l5}.ps1`, `src/`, `tests/`, AD-21/AD-22, `.agents/**`, `AGENTS.md`, `_bmad/custom/*`. Plików równoległych buildów nie dotykać: `tools/check-browserhost-cdp-reset.ps1` (backlog-46), `tools/check-netflix-dpad.ps1` (backlog-41, backlog-48).
- Diff mały: ticket 7.7 też zmienia `tools/live-run.ps1`. Żadnych porządków poza zakresem.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| REQ-01 | offsety zgodne | skompilowany typ haka i typ wyroczni | `KeyboardFlagsOffset` = `OffsetOf(KBDLLHOOKSTRUCT, flags)` = 8, `MouseFlagsOffset` = `OffsetOf(MSLLHOOKSTRUCT, flags)` = 12; źródło haka czyta `flags` tylko przez te stałe; `CASE PASS input-hook-flags-offsets-match-win32` | wyjątek kompilacji: `CASE FAIL` z tekstem wyjątku |
| REQ-01 | offset zmieniony | tymczasowa zmiana `KeyboardFlagsOffset = 12` | `CASE FAIL input-hook-flags-offsets-match-win32`, szczegół nazywa strukturę, offset haka i offset Win32 | zmiana nie idzie do commitu |
| REQ-02 | bity zgodne | `keyboard` z `LLKHF_INJECTED`; `keyboard` z `0xFFFFFFFF -bxor LLKHF_INJECTED`; to samo dla `mouse` i `LLMHF_INJECTED` | `Injected` `$true` dla samego bitu, `$false` dla wszystkich innych bitów; `CASE PASS input-event-injected-bits-match-win32` | — |
| REQ-02 | bit zmieniony | tymczasowa zmiana bitu klawiatury `0x10` → `0x01` w `ConvertTo-LiveRunInputEvent` | `CASE FAIL input-event-injected-bits-match-win32`, szczegół nazywa rodzaj, flagi i wynik | zmiana nie idzie do commitu |
| REQ-03 | `SendInput` (L5, `-DesktopOnly`) | hak przez `New-LiveRunInputHookWatch`; F24 w dół i w górę, ruch myszy +4/-4 (Implementation Notes 4) | `CASE PASS input-hook-sendinput-injected` tylko gdy `Stop` zwraca ≥ 1 zdarzenie `keyboard` i ≥ 1 `mouse`, wszystkie z `Injected = $true`, bez `overflow` | hak nie startuje albo brak zdarzenia: `CASE FAIL` ze szczegółem (liczby, flagi hex, wynik `SendInput`); `Stop` w `finally` |
| REQ-04 | `SetCursorPos` z flagą (L5) | kursor o 1 px; po ostatniej linii `CASE` kursor wraca na miejsce sprzed pierwszego przypadku (Independent review) | linia `info: SetCursorPos mouse events=<n> injected=<k>`, potem `CASE PASS input-hook-setcursorpos-injected` | — |
| REQ-04 | `SetCursorPos` bez flagi | jak wyżej, zdarzenie bez `LLMHF_INJECTED` | `CASE FAIL input-hook-setcursorpos-injected`, szczegół `injected=<k> of <n>` z flagami (w żywym biegu hak biegu może wcześniej zatrzymać wywołanie L5 jako `user-returned`, D6) | — |
| REQ-04 | brak zdarzenia haka | żadne zdarzenie `mouse` w 2000 ms | `CASE FAIL input-hook-setcursorpos-injected`, szczegół `no hook event for SetCursorPos in 2000 ms` | kursor wraca na miejsce |
| REQ-03, REQ-04 | `-NoDesktop` | bramka, ta sesja | `CASE SKIP input-hook-sendinput-injected: -NoDesktop`, `CASE SKIP input-hook-setcursorpos-injected: -NoDesktop`, `NODESKTOP excluded=10`; `CASE PASS input-injector-type-compiles` w 7 i 5.1 | — |
| REQ-05 | mapa | `tools/coverage-map.json` z dwoma pozycjami `desktop:check-checks-module#input-hook-*` | `tools/test-coverage-map.ps1`: `MAPTEST PASS`; `git diff` mapy bez linii usuniętych | — |

</intent-contract>

## Code Map

- `tools/live-run/idle.ps1` -- hak: `OnKeyboard` `:273-278` (`Marshal.ReadInt32(lParam, 8)`), `OnMouse` `:280-285` (`ReadInt32(lParam, 12)`); klasa `InputHook` `:209`; stałe dopisać obok `:211-214`. `ConvertTo-LiveRunInputEvent` `:45-57` (bity `0x10`, `0x01`) bez zmiany kodu. `Get-LiveRunInputHookType` `:367-371` i `New-LiveRunInputHookWatch` `:373-400` bez zmiany: przypadek pulpitu używa ich jak bieg. Nagłówek `:21-23` i komentarz `:188` mówią „no test runs it … DW-515”: do aktualizacji. `:1` wymaga dot-source (`InvocationName -eq '.'`).
- `tools/live-run.ps1` -- `Invoke-ProcessCases` (`:989`, tylko bez `-BreakRule`): przypadek `input-hook-type-compiles` `:1458-1468`; nowy przypadek offsetów zaraz po nim, przez `Add-IdleCase` (`:1583`, wyjątek ciała to `CASE FAIL`). `Invoke-IdleRuleCases` (`:1669`): przypadek `input-event-flags` `:1685-1697`; nowy przypadek bitów zaraz po nim. Pomoc: `:44` („The hook has no test that runs without a desktop (DW-515)”), `:82` (opis `-SelfTest`); komentarz `:1458-1459`. `ValidateSet`, `Invoke-BreakRuleCases` (`:4043`) bez zmiany.
- `tools/check-checks-module.ps1` -- `$desktopCases` `:250-253` (8 nazw; `test-coverage-map.ps1` czyta listę z AST); `Invoke-DesktopCases` `:690-743` (reguła zmiennych `Get-DesktopFunctionVariableProblems` `:454`: tylko parametry, przypisania, `$_`, `$PSItem`, `$PID`, `$null`, `$true`, `$false`; `$PSScriptRoot` nie); gałąź `-DesktopOnly` `:776-795` (woła tylko `Invoke-DesktopCases`, ostatnia instrukcja `exit`); główne wywołanie `:2241`; `Report` (PASS bez szczegółu, `Get-CaseFieldProblems` w module); linie `NODESKTOP excluded` `:4649`, `DESKTOPONLY cases` `:792` liczą listę same. Pomoc: `:138`, `:189-191`, `:198`, `:209`, `:222` (liczba 8, lista nazw, „a WinForms window and a screenshot”).
- `tools/coverage-map.json` -- pozycje `desktop:check-checks-module#*` `:1762-1809`; nowy blok wstawić po `:1761` (koniec pozycji `desktop:MediaStation.App.Tests.WindowManagerProbeHarnessTests`), przed `:1762`, wzór pól z `:1762-1767` (`status` `live-only`, `reason`, `run` `tools/check-checks-module.ps1 -DesktopOnly`).
- `tools/test-coverage-map.ps1` -- bijekcja `$desktopCases` ↔ pozycje `desktop:<check>#<case>` (`:1231-1245`) jest ogólna: bez zmiany kodu (decyzja D7), tylko bieg.
- `tools/live-run/l5.ps1`, `tools/live-run/start.ps1` -- tylko do odczytu: wywołanie L5 `l5-cases` biegnie pod hakiem biegu (`-InputWatch`, `Peek` co 250 ms, `start.ps1:252-265`); prawdziwe wejście zatrzymuje drzewo procesu.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-515 `:5490-5501`: dopisać jedną linię `Update` po `:5501`; `status: open` i `owner` bez zmiany.

## Tasks & Acceptance

**Execution:**
- [x] `tools/live-run.ps1` -- najpierw przypadki (przed zmianą `idle.ps1`); jeden bieg `-SelfTest`: przypadek offsetów czerwony (brak stałej, wyjątek w `Add-IdleCase` → `CASE FAIL`), przypadek bitów zielony (bity są dziś dobre) -- dowód, że przypadek offsetów czyta stałe haka.
  - `Invoke-ProcessCases`, po `input-hook-type-compiles`: `Add-IdleCase 'input-hook-flags-offsets-match-win32'`. Kompiluje typ wyroczni (np. `MediaStationLiveRunSelfTest.Win32HookLayout`: `[StructLayout(LayoutKind.Sequential)]` `KBDLLHOOKSTRUCT { uint vkCode; uint scanCode; uint flags; uint time; UIntPtr dwExtraInfo; }`, `POINT { int x; int y; }`, `MSLLHOOKSTRUCT { POINT pt; uint mouseData; uint flags; uint time; UIntPtr dwExtraInfo; }`), raz na proces. Asercje: `[MediaStationLiveRun.InputHook]::KeyboardFlagsOffset` = `[Marshal]::OffsetOf([KBDLLHOOKSTRUCT], 'flags').ToInt32()`; to samo dla myszy; `$script:LiveRunHookSource` ma `Marshal.ReadInt32(lParam, KeyboardFlagsOffset)` i `Marshal.ReadInt32(lParam, MouseFlagsOffset)` i dokładnie dwa wywołania `ReadInt32(`. Szczegół porażki nazywa strukturę i oba offsety.
  - `Invoke-IdleRuleCases`, po `input-event-flags`: `Add-IdleCase 'input-event-injected-bits-match-win32'` z `$llkhfInjected = 0x10`, `$llmhfInjected = 0x01` (komentarz: dokumentacja Microsoft `KBDLLHOOKSTRUCT`, `MSLLHOOKSTRUCT`). Asercje z macierzy REQ-02 (sam bit → `$true`, wszystkie inne bity `[uint32]` → `$false`, oba rodzaje).
- [x] `tools/live-run/idle.ps1` -- w `InputHook`: `public const int KeyboardFlagsOffset = 8;` i `public const int MouseFlagsOffset = 12;` (komentarz: pole `flags` `KBDLLHOOKSTRUCT` i `MSLLHOOKSTRUCT`, sprawdza je self-test); `OnKeyboard` i `OnMouse` czytają przez te stałe. Nagłówek `:21-23` i komentarz `:188`: self-test porównuje offsety i bity z Win32; przypadki pulpitu `check-checks-module.ps1` (`-DesktopOnly`, L5) startują hak; pomiar na pulpicie zostaje w DW-515 -- REQ-01.
- [x] `tools/live-run.ps1` -- pomoc `:44`, `:82` i komentarz `:1458-1459` tym samym tekstem co nagłówek `idle.ps1`; nazwy dwóch nowych przypadków -- REQ-01, REQ-02.
- [x] `tools/check-checks-module.ps1` -- REQ-03, REQ-04:
  - top level, przed gałęzią `-DesktopOnly` (po `$edgeHeadlessCases`): `. (Join-Path $PSScriptRoot 'live-run\idle.ps1')` (D4) i funkcja `Get-InputInjectorType` (Add-Type raz na proces, typ np. `MediaStationChecksSelfTest.InputInjector`, C# 5: `SendInput` z `INPUT` i unią `MOUSEINPUT`/`KEYBDINPUT`, `cbSize = Marshal.SizeOf(typeof(INPUT))`; metody wysyłania klawisza w dół i w górę, ruchu względnego myszy, `SetCursorPos`, `GetCursorPos`; właściwość z rozmiarem `INPUT`).
  - `$desktopCases`: dopisać `'input-hook-sendinput-injected', 'input-hook-setcursorpos-injected'` na końcu listy (przecinek po `'save-evidence-window-gone'`).
  - `Invoke-DesktopCases`, na końcu (po `save-evidence-window-gone`; `setcursorpos` ostatni, D6): dwie sesje haka przez `New-LiveRunInputHookWatch` (`Start`/`Peek`/`Stop` z kluczem); po wstrzyknięciu czekać na zdarzenia przez `Peek` co 50 ms, najwyżej 2000 ms; `Stop` w `finally`; wyjątek startu albo odczytu haka daje `CASE FAIL` obu przypadków z tekstem wyjątku, nie koniec przypadków pulpitu. Sesja 1: F24 (`0x87`) w dół i w górę, ruch myszy +1 i -1 → reguła REQ-03. Sesja 2: `GetCursorPos`, `SetCursorPos` na x-1 (x+1 przy x = 0), po `Stop` `SetCursorPos` z powrotem; `Write-Host 'info: SetCursorPos mouse events=<n> injected=<k>'`; reguła REQ-04. Zmienne ciała tylko lokalne (reguła zmiennych).
  - przypadek bez pulpitu `input-injector-type-compiles` w bloku głównym (biegnie z `-NoDesktop`, nie z `-DesktopOnly`, nie w gałęzi pomijanej przez `-NoDesktop`): `Get-InputInjectorType` ma metody; rozmiar `INPUT` = 40 przy `[IntPtr]::Size -eq 8`, 28 przy 4; `New-LiveRunInputHookWatch` i `Get-LiveRunInputHookType` są dostępne (dot-source działa). Nie woła `SendInput`, `SetCursorPos` ani `Start()`.
  - pomoc: `:138`, `:189-191`, `:198`, `:209`, `:222`: 10 przypadków pulpitu, nowe nazwy, „the input hook with SendInput and SetCursorPos”; opis `input-injector-type-compiles`.
- [x] `tools/coverage-map.json` -- po `:1761` blok dwóch pozycji `desktop:check-checks-module#input-hook-sendinput-injected` i `#input-hook-setcursorpos-injected`, `live-only`, `run` `tools/check-checks-module.ps1 -DesktopOnly`, `reason` (np. „the real low-level hook of the live run (New-LiveRunInputHookWatch) sees keys and mouse moves from SendInput as injected; no test without the desktop does this” i „… measures whether a cursor move by SetCursorPos has LLMHF_INJECTED (DW-515) …”); każda pozycja kończy się `},` -- REQ-05.
- [x] mutacja (po commicie kodu, bez commitu mutacji): w `idle.ps1` `KeyboardFlagsOffset = 12` i bit klawiatury `0x10` → `0x01` w `ConvertTo-LiveRunInputEvent`; jeden bieg `pwsh -SelfTest`; potem `git checkout -- tools/live-run/idle.ps1`, `git status --short` pusty -- REQ-01, REQ-02 (D3).
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-515, nowa linia po `:5501`: `Update 2026-12-22 (auto), Dev (ticket backlog-43), ran on <maszyna>: część kodu zrobiona (<commit>; plan <ścieżka planu>): przypadki self-testu bez pulpitu `input-hook-flags-offsets-match-win32` i `input-event-injected-bits-match-win32`; przypadki pulpitu `input-hook-sendinput-injected` i `input-hook-setcursorpos-injected` (L5, `-DesktopOnly`). Zostaje: pomiar zdarzenia sprzętowego człowieka (`Injected = $false`) i flagi `SetCursorPos` w pierwszym żywym biegu (L5) albo w odbiorze na UM760; gdy `SetCursorPos` nie ma flagi, hak biegu zatrzymuje wywołanie L5 jako `user-returned` (pierwsze realne zdarzenie `mouse`). Status open.` -- REQ-06.
- [x] plan -- dowody komend (tabela w `## Verification`), liczba przypadków przed i po, decyzje (auto) w Implementation Notes; teksty poza ticketem pod `Open` handoffu (D8).

**Acceptance Criteria:**
- REQ-01: WHEN `tools/live-run.ps1 -SelfTest` biegnie w PowerShell 7 albo w Windows PowerShell 5.1, the self-test shall dać `CASE PASS input-hook-flags-offsets-match-win32` i `SELFTEST PASS`.
- REQ-01: WHEN offset `flags` haka różni się od `Marshal.OffsetOf` struktury Win32, the self-test shall dać `CASE FAIL input-hook-flags-offsets-match-win32` z nazwą struktury i obu offsetów, i exit 1.
- REQ-02: WHEN bit wstrzyknięcia `ConvertTo-LiveRunInputEvent` różni się od `LLKHF_INJECTED` albo `LLMHF_INJECTED`, the self-test shall dać `CASE FAIL input-event-injected-bits-match-win32` i exit 1.
- REQ-03: WHEN L5 uruchamia `check-checks-module.ps1 -DesktopOnly`, the script shall wydrukować dokładnie jedną linię `CASE PASS|FAIL input-hook-sendinput-injected`, a `PASS` tylko gdy `Stop` haka zwraca dla klawisza i myszy z `SendInput` tylko zdarzenia z `Injected = $true`.
- REQ-04: WHEN przypadek przesuwa kursor przez `SetCursorPos`, the script shall wydrukować linię `info:` z liczbą zdarzeń i liczbą zdarzeń z flagą, i linię `CASE` przypadku `input-hook-setcursorpos-injected`, której wynik albo szczegół nazywa zmierzoną wartość.
- REQ-04: IF hak nie widzi zdarzenia `mouse` w 2000 ms, THEN the script shall dać `CASE FAIL input-hook-setcursorpos-injected` z tekstem `no hook event`.
- REQ-03, REQ-04: WHEN `check-checks-module.ps1 -NoDesktop` biegnie w 7 albo w 5.1, the script shall dać `All module cases passed.`, `NODESKTOP excluded=10`, `CASE SKIP` obu nowych przypadków i `CASE PASS input-injector-type-compiles`, bez okna i bez wstrzyknięcia.
- REQ-05: WHEN `tools/test-coverage-map.ps1` biegnie, the map test shall dać `MAPTEST PASS`, a `git diff 4fa49f31 -- tools/coverage-map.json` shall mieć tylko linie dodane.
- REQ-06: WHEN ticket się kończy, `deferred-work.md` shall mieć dla DW-515 nową linię `Update` z backlog-43, nazwami czterech przypadków i tym, co zostaje; `status: open` bez zmiany.

## Implementation Notes

Maszyna: ALDER (`B760 Pro RS/D4`, Windows 11 Home; polecenie z AGENTS.md dało `ALDER`, `B760 Pro RS/D4`, `B760 Pro RS/D4`), 2026-12-22. Baza `4fa49f3115a561cbc80ce710d59e64f4d7e38855` jest przodkiem HEAD (`git merge-base --is-ancestor` kod 0).

Pliki dotknięte: `tools/live-run/idle.ps1` (stałe `KeyboardFlagsOffset` = 8 i `MouseFlagsOffset` = 12 w `InputHook`, `OnKeyboard` i `OnMouse` czytają przez nie; nagłówek i komentarze), `tools/live-run.ps1` (przypadki `input-hook-flags-offsets-match-win32` w `Invoke-ProcessCases` i `input-event-injected-bits-match-win32` w `Invoke-IdleRuleCases`, funkcja `Get-Win32HookLayoutType` (wyrocznia), pomoc), `tools/check-checks-module.ps1` (dot-source `live-run\idle.ps1` na top level, `Get-InputInjectorType`, dwa przypadki pulpitu na końcu `Invoke-DesktopCases`, przypadek `input-injector-type-compiles`, lista `$desktopCases` = 10 nazw, pomoc), `tools/coverage-map.json` (dwie pozycje `desktop:check-checks-module#input-hook-*`, tylko wiersze dodane), `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (jedna linia `Update` w DW-515). Nie dodano żadnego wpisu DW (`DW-NEW-backlog-43-<k>`: brak) i żadnej pozycji `deferred`.

Decyzje własne (2026-12-22 (auto)):
1. **Kolejność czerwony-zielony.** Przypadki dodano przed zmianą `idle.ps1`. Bieg „czerwony” (log 1) poszedł na `idle.ps1` z bazy (`git checkout HEAD -- tools/live-run/idle.ps1` po zapisaniu kopii zmienionego pliku, po biegu kopia wróciła): `CASE FAIL input-hook-flags-offsets-match-win32` (hak nie ma stałych) i `CASE PASS input-event-injected-bits-match-win32` (bity są dziś dobre). Liczba przypadków bazy: 241 - 2 = 239 (wyliczona z biegu 1, bez osobnego biegu na bazie).
2. **Czerwień spoza kodu w biegu 1.** `CASE FAIL l5-dotnet-real-command-runs-under-mtp` (`no build: ... has no bin\Debug\*\MediaStation.*.Tests.dll; build the test projects first`): świeży worktree nie ma buildu projektów testów. Znana przyczyna (plan backlog-39, wiersz 1 tabeli dowodów, i `epic-zywy-bieg-raz-na-epike-alder-acceptance.md`, P3), więc bez nowego wpisu DW. Przyczynę usunięto przez `dotnet build MediaStation.slnx` (kod 0), potem biegi zielone.
3. **Mapa bez `-InventoryDir` ma 58 problemów** (`no inventory for runner dotnet|selftest|vitest-edge`, 17 + 16 + 25): świeży worktree nie ma inwentarza bramy. To zachowanie opisane w skrypcie, nie błąd kodu (ten sam wynik w backlog-46). Zielony bieg: `-InventoryDir %TEMP%\mediastation-briefs\backlog-41-gate\inventory` (inwentarz bramy backlog-41, `GATE PASS`): `MAPTEST PASS`, `live-only=254` (252 + 2 nowe).
4. **Ruch myszy ±4 px, nie ±1** w przypadku `SendInput` (zadanie planu mówiło +1/-1): względny ruch o 1 jednostkę może przy przyspieszeniu wskaźnika dać 0 px i brak zdarzenia. Każdy przypadek pulpitu ma własną sesję haka i własne `try/catch`: wyjątek jednej sesji daje `CASE FAIL` tylko tej sesji (plan mówił „obu przypadków”; osobno jest ściślej i daje więcej informacji).
5. **Dot-source `idle.ps1` na top level** (D4) zadziałał bez parametru `-IdleScript`: reguły AST przeszły bez zmian reguł (`nodesktop-cases-in-branch`, `nodesktop-branch-rule`, `desktop-only-own-source-mutations`, `desktop-cases-function-variables`, odmowy `-DesktopOnly`) w 7 i 5.1.
6. **Poprawki po przeglądzie** (commit `39eb69bd`): przypadek offsetów szuka całego wywołania każdego handlera (`Record("keyboard", (uint)Marshal.ReadInt32(lParam, KeyboardFlagsOffset))` i to samo dla myszy), więc zamiana stałych daje czerwień; pierwszy przypadek pulpitu nie ustawia już kursora przez `SetCursorPos` (kursor wraca tylko po drugim przypadku, po `Stop`), żeby `SetCursorPos` bez flagi nie zakończył wywołania L5 przed linią `CASE` pierwszego przypadku; `input-injector-type-compiles` łapie wyjątek kompilacji jako problem; komentarz o F24 jest ostrożniejszy.
7. **Teksty poza ticketem (do `Open` handoffu):** nic z `fp-lead-core`, AD-21/AD-22 ani `AGENTS.md` nie zostało zmienione. Pytanie D8 planu zostaje do Process Leada (`.agents/skills/fp-lead-core/references/live-run.md:29`) i Winstona (`architecture-mediastation.md:1340`): `user-returned` Lead ponawia do 3 razy na jednym `sha`; gdy `SetCursorPos` nie ma flagi, każde ponowienie wywołania L5 `l5-cases` da znów `user-returned`.

## Plan Change Log

## Review Triage Log

### 2026-12-22 — Review pass
- verdicts: 31 findings — high 0, medium 4, low 17, false 10, maybe-false 0
- lenses: blind-hunter (13 rows), edge-case-hunter (6), verification-gap (6), intent-alignment (6); `<total>` = 31
- findings:
  - `[false]` `[reject]` blind: `New-LiveRunInputHookWatch` stands outside the `try`, so a hook that does not compile stops all desktop cases — `New-LiveRunInputHookWatch` only builds a hashtable of script blocks and calls nothing; the type compiles inside `Start`, which is in the `try` of each case.
  - `[false]` `[reject]` blind: nothing shows that one watch runs two sessions — `Stop` sets `thread = null` before `Join`, and `Start` only refuses when `thread != null`; the live run starts and stops the hook once per invocation the same way (`start.ps1`).
  - `[medium]` `[patch]` blind: the `SetCursorPos` case can be stopped by the flag it measures before its `CASE` line — the hook of the live run stops L5 at the first real `mouse` event; for the second case that is the designed measurement (D6), but the cursor restore of the first case used `SetCursorPos` before its `Report`. Patch: the first case no longer calls `SetCursorPos` (commit `39eb69bd`). Grouped with edge E2.
  - `[low]` `[reject]` blind: the two new cases have no `-BreakRule` mutation — plan D3 excludes it on purpose (every key adds a full child self-test to every gate run; backlog-45 shortens it); the ticket Verify asks for one mutation run, done and logged (log 8). Optional follow-up under `Open`.
  - `[medium]` `[patch]` blind: the offsets case passes when the two constants are swapped between the handlers — the case looked for the two call texts, not for which handler holds which. Patch: the case looks for the whole `Record("keyboard", ...)` and `Record("mouse", ...)` calls (commit `39eb69bd`). Grouped with intent C.
  - `[false]` `[reject]` blind: the bits case treats every other bit as not injected, also `0x02` (lower integrity) — plan matrix REQ-02 asks for exactly this (`0xFFFFFFFF -bxor` the Win32 bit gives `$false`), and `input-event-flags` already holds `mouse 0x10 -> $false`; Windows sets `0x02` together with the main bit.
  - `[low]` `[reject]` blind: the wait stops at 2 + 2 events, the pass needs 1 + 1 — at most 2000 ms of waiting when one kind gives one event; no wrong result, and a different threshold would add a branch.
  - `[low]` `[reject]` blind: a relative move of +4 px at a screen edge can be clipped — the move back (-4 px) still gives an event, the case needs one; a direction choice needs screen metrics (more code than the risk).
  - `[low]` `[patch]` blind: the F24 comment is too strong — softened in commit `39eb69bd` ("a key that a keyboard rarely has; a tool that remaps keys may react").
  - `[low]` `[reject]` blind: `run-gates.ps1:710` (a fake `NODESKTOP excluded=8`) and `tools/adr-gate-nodesktop-skips-headless-edge-cases.md` still say 8 — the fake only has to match its own fixture (`run-gates -SelfTest` is green in 7 and 5.1), and the ADR is a dated decision record that is not part of this ticket.
  - `[false]` `[reject]` blind: `input-injector-type-compiles` has no map item — items are for `desktop:` and test inventory; the case runs in every `-NoDesktop` run, and `test-coverage-map.ps1` gives `MAPTEST PASS`.
  - `[low]` `[reject]` blind: the DW-515 update gives no commit hash — it names the branch and the plan; the hash does not exist before the commit, and the Backlog Lead numbers and merges.
  - `[false]` `[reject]` blind: the dot-source at the top of `check-checks-module.ps1` may affect the refusals of `-DesktopOnly` — dot-sourcing loads functions and two variables only (no module, no window); `desktop-only-refuses-*` and `edge-only-refuses-nodesktop` are `CASE PASS` in 7 and 5.1.
  - `[false]` `[reject]` edge: `Stop` runs in `finally` after a failed `Start` — `Start` is before the inner `try`, so `Stop` runs only after a successful `Start`.
  - `[medium]` `[patch]` edge: the cursor restore by `SetCursorPos` of the first case runs before its `CASE` line — same root cause as the third row of blind; patched in commit `39eb69bd`.
  - `[low]` `[patch]` edge: `input-injector-type-compiles` has no `catch`, so a compile error ends the run with no `CASE FAIL` — patched: the exception is a problem of the case (commit `39eb69bd`).
  - `[low]` `[reject]` edge: the `SetCursorPos` target (x-1 or x+1) can be clamped at a gap between monitors and give no event — rare; the case would then be `CASE FAIL no hook event`, a visible red, not a false pass.
  - `[low]` `[reject]` edge: a person who moves the mouse in the 2000 ms window gives a non-injected event — the live run starts only on an idle machine (AD-21), and the detail names the flags.
  - `[low]` `[reject]` edge: `Stop` can time out in `Join(3000)` and the old thread then clears shared hook handles — existing hook code, not changed by this ticket; a 3 s stall of a thread that got `WM_QUIT` is not expected.
  - `[low]` `[reject]` verification-gap: the pass or fail rule of the two desktop cases is inline and no case feeds it fake events — real gap, but the cases are live-only by the ticket and the rule is a few comparisons; a pure evaluator with a case is more code than the risk. Optional follow-up under `Open`.
  - `[low]` `[reject]` verification-gap: a passing `SetCursorPos` case prints no value in its `CASE` line — plan D5: `Write-CaseResult` takes no detail on PASS (the module is out of scope), so the line `info: SetCursorPos mouse events=<n> injected=<k>` carries the value and the case name says "injected".
  - `[low]` `[reject]` verification-gap: REQ-01 and REQ-02 "a mutation gives red" is not automated — same as the `-BreakRule` row of blind (plan D3).
  - `[false]` `[reject]` verification-gap (other): the bit `0x02` — same as the bits row of blind.
  - `[low]` `[reject]` verification-gap (other): `run-gates.ps1:710` and the ADR count — same as the row of blind.
  - `[false]` `[reject]` verification-gap (other): `New-LiveRunInputHookWatch` outside the `try` — same as the first row of blind.
  - `[low]` `[reject]` intent A: the `CASE` line does not name the measured value on PASS — same as the verification-gap row on `Write-CaseResult` (plan D5).
  - `[low]` `[reject]` intent B: an unset `SetCursorPos` flag is a `CASE FAIL`, not only a measurement — plan D5; REQ-04 names the measured value, the Boundaries leave out only the rule for checks with a cursor; a red `desktop:` item is how the Lead learns that it needs the repair ticket.
  - `[medium]` `[patch]` intent C: the offsets are checked through constants and the source text, so a change that bypasses them is found only by the text — the swap case is patched (commit `39eb69bd`); the constants and the source check are the plan's mechanism (D1).
  - `[low]` `[reject]` intent D: no `-BreakRule` rule names for the new cases — same as the `-BreakRule` row of blind (plan D3).
  - `[false]` `[reject]` intent E: the desktop cases are exercised only in a live run — by the ticket (REQ-03, REQ-04, Verify: `not-applicable`, `live checks off`).
  - `[false]` `[reject]` intent F: scope extras (`input-injector-type-compiles`, the dot-source, the text edits) — they are in the plan's Tasks (REQ-03, REQ-04) and in the file list of the brief.

## Design Notes

Maszyna planu: ALDER (`B760 Pro RS/D4`, model `B760 Pro RS/D4`, Windows 11 Home), 2026-12-22.

1. **Wyrocznia poza kodem haka (2026-12-22 (auto)).** Struktury Win32 są w typie self-testu, nie w haku: test porównuje dwie niezależne definicje. Kontrola tekstu źródła (dwa `ReadInt32` przez stałe) zamyka drogę „stała dobra, liczba w `ReadInt32` zła”. `UIntPtr dwExtraInfo` nie zmienia offsetu `flags` (pola przed nim mają 4 bajty), więc wynik jest ten sam w 32 i 64 bitach.
2. **Bity przez zachowanie (2026-12-22 (auto)).** Przypadek bitów woła `ConvertTo-LiveRunInputEvent` (powierzchnia, której używa bieg) z wartością Win32 i z jej dopełnieniem do 32 bitów. Kod funkcji się nie zmienia. `input-event-flags` zostaje (liczby z ręki, inne kombinacje).
3. **Mutacja raz, bez `-BreakRule` (2026-12-22 (auto)).** Każdy klucz `-BreakRule` to dziecko pełnego self-testu w każdym biegu bramki (`Invoke-BreakRuleCases`); backlog-45 skraca ten czas. Dowód „mutacja daje czerwień” (Verify ticketu) to jeden bieg dev z tymczasową zmianą obu wartości, zapisany w planie z logiem; zmiana nie idzie do commitu. Przypadek offsetów biegnie w `Invoke-ProcessCases` (rodzic), bo kompiluje dwa typy; przypadek bitów jest czysty i biegnie w `Invoke-IdleRuleCases`.
4. **Dot-source `idle.ps1` w `check-checks-module.ps1` (2026-12-22 (auto)).** Na top level, raz, przed gałęzią `-DesktopOnly`: funkcje są wtedy widoczne w `Invoke-DesktopCases` bez nowego parametru (reguła zmiennych czyta zmienne, nie funkcje; reguły wywołań `Invoke-DesktopCases` zostają). Plik definiuje tylko funkcje i dwie zmienne `$script:LiveRunHook*`; `Add-Type` haka biegnie dopiero w `Get-LiveRunInputHookType`. `$script:LiveRunBrokenRule` jest tam `$null` (porównania `-ceq` dają `$false`, bez `Set-StrictMode`). Jeśli dot-source łamie regułę AST (np. `module-calls-exported`), dev wybiera parametr `-IdleScript` obu wywołań i zapisuje to w Implementation Notes.
5. **Wynik linii `CASE` (2026-12-22 (auto)).** `PASS` nie ma szczegółu (`Get-CaseFieldProblems`). Dlatego nazwa `input-hook-setcursorpos-injected` mówi zmierzoną wartość przy `PASS`, a szczegół `FAIL` mówi `injected=<k> of <n>` albo `no hook event`; linia `info:` przed nią mówi liczby w obu wynikach. Brak flagi to `FAIL`: checki z kursorem skończyłyby się wtedy `user-returned`, a czerwona pozycja `desktop:` daje Leadowi ticket naprawczy (Boundaries ticketu).
6. **L5 biegnie pod hakiem biegu.** Wywołanie `l5-cases` ma `-InputWatch` (`start.ps1:252-265`). Zdarzenia z `SendInput` mają flagę, więc bieg ich nie zatrzymuje. Jeśli `SetCursorPos` nie ma flagi, bieg zatrzyma drzewo procesu i da `user-returned` (pierwsze realne zdarzenie `mouse` w zdarzeniu `idleVerdict`), zanim przypadek wydrukuje swoją linię: to jest wtedy pomiar. Dlatego `setcursorpos` jest ostatnim przypadkiem `Invoke-DesktopCases`: wszystkie inne linie `CASE` są już wydrukowane. Osoba może uruchomić `pwsh -NoProfile -File tools/check-checks-module.ps1 -DesktopOnly` ręcznie (odbiór na UM760) i zobaczyć linię `info:`.
7. **`test-coverage-map.ps1` bez zmiany kodu (2026-12-22 (auto)).** Bijekcja listy pulpitu i pozycji mapy jest ogólna; nowe nazwy sprawdza istniejący kod. Plik jest na liście ticketu jako komenda Verify.
8. **Teksty poza ticketem (do `Open`; sprawdzone grepem 2026-12-22).** Architektura (`architecture-mediastation.md:1261`, AD-21) i `fp-lead-core` nie nazywają DW-515 ani „hak bez testu”: nie są nieaktualne po tym tickecie. Jedno pytanie do Process Leada (`.agents/skills/fp-lead-core/references/live-run.md:29`) i Winstona (`architecture-mediastation.md:1340`): `user-returned` Lead ponawia do 3 razy na jednym `sha`. Gdy `SetCursorPos` nie ma flagi (D6), każde ponowienie da znów `user-returned` w wywołaniu L5 `l5-cases`; czytanie tego przypadku (pierwsze realne zdarzenie `mouse` w L5 przy każdej próbie) należy do nich. Ticket tych tekstów nie zmienia.

## Verification

Bieżąca maszyna: zapisać wynik `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"` (plan: ALDER). Pełne wyjście każdej komendy do `%TEMP%\mediastation-briefs\backlog-43-dev-test-<k>.log`; w planie: komenda, kod wyjścia, commit, ścieżka logu, nazwy czerwonych przypadków. Nie startować biegu, gdy trwa prawdziwa brama (`run-gates.ps1` bez `-SelfTest`): czekać.

**Commands:**
- `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` na bazie `4fa49f31` -- expected: `SELFTEST PASS: <n> cases`; `<n>` to liczba bazowa.
- `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` z nowymi przypadkami przed zmianą `idle.ps1` -- expected: exit 1, `CASE FAIL input-hook-flags-offsets-match-win32` (brak stałej), `CASE PASS input-event-injected-bits-match-win32`.
- `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` -- expected: `SELFTEST PASS: <m> cases`, `<m>` ≥ `<n>` + 2.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest` (Windows PowerShell 5.1) -- expected: `SELFTEST PASS: <m> cases`.
- mutacja (Tasks): `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` -- expected: exit 1, `CASE FAIL input-hook-flags-offsets-match-win32` i `CASE FAIL input-event-injected-bits-match-win32` z asercją w szczególe; po `git checkout -- tools/live-run/idle.ps1` `git status --short` pusty.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- expected: `All module cases passed.`, `NODESKTOP excluded=10`, `DEFERRED excluded=0`, `CASE SKIP input-hook-sendinput-injected: -NoDesktop`, `CASE SKIP input-hook-setcursorpos-injected: -NoDesktop`, `CASE PASS input-injector-type-compiles`, `CASE PASS nodesktop-cases-in-branch`, `CASE PASS nodesktop-branch-rule`, `CASE PASS desktop-only-own-source-mutations`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` -- expected: jak wyżej (kompilacja C# 5).
- `pwsh -NoProfile -File tools/test-coverage-map.ps1` -- expected: `MAPTEST PASS`, exit 0.
- `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` -- expected: exit 0 w obu.
- `git diff --numstat 4fa49f31 -- tools/coverage-map.json` -- expected: kolumna usuniętych `0`.
- `git diff 4fa49f31 -- tools/MediaStation.Checks.psm1 tools/coverage-map.schema.md tools/run-gates.ps1 tools/test-coverage-map.ps1 tools/live-run/start.ps1 tools/live-run/report.ps1 tools/live-run/plan.ps1 tools/live-run/l5.ps1 src tests .agents AGENTS.md _bmad/custom` -- expected: pusty.
- `dotnet test --filter "Category!=Desktop"` -- nie biegnie: zmiana nie dotyka `src/` ani `tests/`.
- `tools/run-gates.ps1 -Ref backlog-43` -- gate not run: lead queues it.

**Live (not-applicable: live checks off):**
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -DesktopOnly` (L5 żywego biegu albo osoba na UM760): `CASE PASS input-hook-sendinput-injected`; linia `info: SetCursorPos mouse events=<n> injected=<k>` i linia `CASE` `input-hook-setcursorpos-injected` -- `not-applicable`, powód `live checks off`.
- Pierwszy żywy bieg `tools/live-run.ps1 -Trigger backlog -Scope backlog` z `live_run = true`: pozycje `desktop:check-checks-module#input-hook-*` mają wynik z linii `CASE`, albo wywołanie L5 kończy się `user-returned` z pierwszym realnym zdarzeniem `mouse` (D6) -- `not-applicable`, powód `live checks off`.
- Zdarzenie sprzętowe człowieka (klawisz, mysz) daje w haku `Injected = $false` -- `not-applicable`, powód `live checks off` (DW-515, pierwszy żywy bieg albo odbiór na UM760).

**Dowody (dev, ALDER, 2026-12-22; logi w `%TEMP%\mediastation-briefs\`):**

| # | Polecenie | Kod | Commit | Wynik | Log |
|---|-----------|-----|--------|-------|-----|
| 1 | `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` z nowymi przypadkami i `idle.ps1` z bazy (bieg czerwony) | 1 | `f779e2b4` + zmiany robocze | 241 przypadków, 2 czerwone: `CASE FAIL input-hook-flags-offsets-match-win32` (hak nie ma stałych) i `CASE FAIL l5-dotnet-real-command-runs-under-mtp` (brak buildu, znana przyczyna); `CASE PASS input-event-injected-bits-match-win32`; liczba bazowa 239 | `backlog-43-dev-test-1.log` |
| 2 | `dotnet build MediaStation.slnx` | 0 | `f779e2b4` + zmiany robocze | `0 Error(s)` | `backlog-43-dev-build-1.log` |
| 3 | `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` | 0 | `f779e2b4` + zmiany robocze | `SELFTEST PASS: 241 cases` | `backlog-43-dev-test-2.log` |
| 4 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest` | 0 | `f779e2b4` + zmiany robocze | `SELFTEST PASS: 241 cases` | `backlog-43-dev-test-3.log` |
| 5 | `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` | 0 | `f779e2b4` + zmiany robocze | `All module cases passed.`, `NODESKTOP excluded=10`, `DEFERRED excluded=0`, `CASE SKIP` obu nowych, `CASE PASS input-injector-type-compiles` | `backlog-43-dev-test-4.log` |
| 6 | to samo w Windows PowerShell 5.1 | 0 | `f779e2b4` + zmiany robocze | jak wyżej | `backlog-43-dev-test-5.log` |
| 7 | `pwsh -NoProfile -File tools/test-coverage-map.ps1` (bez `-InventoryDir`) | 1 | `f779e2b4` + zmiany robocze | `MAPTEST FAIL: 58 problems`, wszystkie `no inventory for runner dotnet|selftest|vitest-edge` (brak inwentarza bramy w świeżym worktree; nie kod) | `backlog-43-dev-test-6.log` |
| 8 | `pwsh -NoProfile -File tools/test-coverage-map.ps1 -InventoryDir ...\backlog-41-gate\inventory` | 0 | `f779e2b4` + zmiany robocze | `MAP covered=33 live-only=254 gap=0`, `MAPTEST PASS` | `backlog-43-dev-test-7.log` |
| 9 | commit kodu | | `2d13bb36` | | |
| 10 | mutacja (D3): `KeyboardFlagsOffset = 12` i bit klawiatury `0x10 -> 0x01` w `idle.ps1`; `pwsh ... live-run.ps1 -SelfTest`; po biegu `git checkout -- tools/live-run/idle.ps1` | 1 | `2d13bb36` + mutacja | 241 przypadków, 6 czerwonych: `input-hook-flags-offsets-match-win32` (`KBDLLHOOKSTRUCT: the hook reads flags at offset [12] (KeyboardFlagsOffset), Win32 has offset 8`), `input-event-injected-bits-match-win32` (`keyboard flags 0x10 (the Win32 bit) gave injected [False], expected True; keyboard flags 0xFFFFFFEF ... gave injected [True], expected False`), a do tego istniejące `input-event-flags`, `input-verdict-real-and-injected`, `idle-run-injected-input-during-item`, `pipeline-injected-input-during-item`; po przywróceniu `git status --short` pokazuje tylko plik planu | `backlog-43-dev-test-8.log` |
| 11 | `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` | 0 | `2d13bb36` | `SELFTEST PASS (55 cases)` | `backlog-43-dev-test-9.log` |
| 12 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` | 0 | `2d13bb36` | `SELFTEST PASS (55 cases)` | `backlog-43-dev-test-10.log` |
| 13 | commit poprawek z przeglądu | | `39eb69bd` | | |
| 14 | `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` | 0 | `39eb69bd` | `SELFTEST PASS: 241 cases` (`<m>` = 241 ≥ 239 + 2) | `backlog-43-dev-test-11.log` |
| 15 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest` | 0 | `39eb69bd` | `SELFTEST PASS: 241 cases` | `backlog-43-dev-test-12.log` |
| 16 | `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` | 0 | `39eb69bd` | `All module cases passed.`, `NODESKTOP excluded=10`, `DEFERRED excluded=0`, `CASE PASS input-injector-type-compiles` | `backlog-43-dev-test-13.log` |
| 17 | to samo w Windows PowerShell 5.1 | 0 | `39eb69bd` | jak wyżej | `backlog-43-dev-test-14.log` |
| 18 | `pwsh -NoProfile -File tools/test-coverage-map.ps1 -InventoryDir ...\backlog-41-gate\inventory` | 0 | `39eb69bd` | `MAPTEST PASS`, `live-only=254` | `backlog-43-dev-test-15.log` |
| 19 | `git diff --numstat 4fa49f31 -- tools/coverage-map.json` | 0 | `39eb69bd` | `12 0` (żaden wiersz usunięty) | |
| 20 | `git diff 4fa49f31 -- tools/MediaStation.Checks.psm1 tools/coverage-map.schema.md tools/run-gates.ps1 tools/test-coverage-map.ps1 tools/live-run/{start,report,plan,l5}.ps1 src tests .agents AGENTS.md _bmad/custom` | 0 | `39eb69bd` | pusty | |

Nie biegły: `dotnet test --filter "Category!=Desktop"` (zmiana nie dotyka `src/` ani `tests/`); `tools/run-gates.ps1 -Ref backlog-43`: gate not run: lead queues it; przypadki pulpitu i punkty żywe: `not-applicable`, powód `live checks off`. Przed każdym biegiem sprawdzono, że nie trwa prawdziwa brama (`run-gates.ps1` bez `-SelfTest`): sesja czekała do 17:15 na bramy backlog-41 i `7.5-review`.

## Auto Run Result

Status: built

Etap dev (bmad-build-auto, route `full`, review `thorough`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), 2026-12-22, baza `4fa49f3115a561cbc80ce710d59e64f4d7e38855`.

**Zmiana.** Hak LL ma stałe `KeyboardFlagsOffset` = 8 i `MouseFlagsOffset` = 12 i czyta `flags` tylko przez nie. Self-test skryptu biegu porównuje je z `Marshal.OffsetOf` osobnej definicji `KBDLLHOOKSTRUCT` i `MSLLHOOKSTRUCT` (przypadek `input-hook-flags-offsets-match-win32`) i porównuje bity `ConvertTo-LiveRunInputEvent` z `LLKHF_INJECTED` = 0x10 i `LLMHF_INJECTED` = 0x01 (przypadek `input-event-injected-bits-match-win32`). `check-checks-module.ps1` ma dwa przypadki pulpitu `input-hook-sendinput-injected` i `input-hook-setcursorpos-injected` (L5, `-DesktopOnly`; hak przez `New-LiveRunInputHookWatch`) i przypadek bez pulpitu `input-injector-type-compiles`. Mapa ma dwie pozycje `desktop:check-checks-module#input-hook-*`. DW-515 ma linię `Update`.

**Pliki:**
- `tools/live-run/idle.ps1` — stałe offsetów w `InputHook`, nagłówek i komentarze.
- `tools/live-run.ps1` — dwa przypadki self-testu, wyrocznia `Get-Win32HookLayoutType`, pomoc.
- `tools/check-checks-module.ps1` — dot-source `idle.ps1`, `Get-InputInjectorType`, dwa przypadki pulpitu, `input-injector-type-compiles`, `$desktopCases` = 10 nazw, pomoc.
- `tools/coverage-map.json` — dwie pozycje (tylko wiersze dodane).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` — linia `Update` DW-515 (`status: open`).
- ten plan.

**Commity:** `2d13bb36` (kod), `39eb69bd` (poprawki z przeglądu), commit planu na końcu (SHA w handoffie).

**Przegląd (4 soczewki, 31 ustaleń):** high 0, medium 4, low 17, false 10, maybe-false 0. Łatki: 4 wpisy (2 medium: zamiana stałych między handlerami; `SetCursorPos` pierwszego przypadku przed linią `CASE`; 2 low: wyjątek kompilacji w `input-injector-type-compiles`; komentarz o F24). Odroczone: 0 (brak wpisu DW, `deferred: []`). Odrzucone (reject) 25 ustaleń, każde z powodem w `## Review Triage Log`; najważniejsze: brak reguł `-BreakRule` dla nowych przypadków (plan D3), wartość pomiaru `SetCursorPos` tylko w linii `info:` przy PASS (plan D5), brak czystego ewaluatora reguł przypadków pulpitu.

**Follow-up review recommended: true.** Powód: dwa wpisy `medium` dostały łatki, a łatki dotykają przypadków pulpitu, których build nie uruchamia (kursor po pierwszym przypadku zostaje o kilka pikseli od miejsca startu; `SetCursorPos` drugiego przypadku nie ma w buildzie żadnego dowodu). Łatki patched: medium 2, low 2, high 0.

**Weryfikacja:** tabela dowodów w `## Verification` (20 wierszy, logi `backlog-43-dev-test-1..15.log`, `backlog-43-dev-build-1.log`). Na `39eb69bd`: `live-run.ps1 -SelfTest` w 7 i 5.1 `SELFTEST PASS: 241 cases` (baza 239, +2); `check-checks-module.ps1 -NoDesktop` w 7 i 5.1 `All module cases passed.`, `NODESKTOP excluded=10`; `test-coverage-map.ps1 -InventoryDir` `MAPTEST PASS`; `run-gates.ps1 -SelfTest` w 7 i 5.1 `SELFTEST PASS (55 cases)` na `2d13bb36`. Mutacja offsetu i bitu (D3): 6 czerwonych przypadków, w tym oba nowe na swoich asercjach; kod przywrócony. Brama nie biegła: gate not run: lead queues it. Przypadki pulpitu i punkty żywe: `not-applicable`, powód `live checks off`.

**Ryzyka resztkowe:** (1) przypadki pulpitu `input-hook-*` nie biegły nigdzie; pierwszy pomiar to pierwszy żywy bieg (L5) albo odbiór na UM760 (DW-515); (2) gdy `SetCursorPos` nie ma flagi, hak biegu zatrzyma wywołanie L5 jako `user-returned`, zanim drugi przypadek wydrukuje linię `CASE` (D6); (3) polecenie `test-coverage-map.ps1` z briefu jest zielone tylko z `-InventoryDir` inwentarza bramy.

## Independent review

Sesja `Review backlog-43` (bmad-review, pełny przegląd: adversarial, edge-case-hunter, verification-gap), ran on ALDER (`B760 Pro RS/D4`, model `B760 Pro RS/D4`, Windows 11 Home), 2026-12-22, diff `4fa49f31..39eb69bd`. Przegląd nie ufał sekcji przeglądu wyżej.

**Sprawdzone wprost (brief, punkty a–d):** (a) kolejność: `sendinput` przed `setcursorpos`, `setcursorpos` ostatni w `Invoke-DesktopCases`; każdy przypadek ma własny `Start`, `Stop` w `finally`, wyjątek daje `CASE FAIL exception: ...`; brak zdarzenia daje `CASE FAIL no hook event for SetCursorPos in 2000 ms`. (b) `KBDLLHOOKSTRUCT.flags` = 8, `MSLLHOOKSTRUCT.flags` = 12 (x86 i x64), `LLKHF_INJECTED` = 0x10, `LLMHF_INJECTED` = 0x01: zgodne z winuser.h (trzy soczewki niezależnie; dowód x86 niżej). Bity `LOWER_IL_INJECTED` (0x02) Windows ustawia tylko razem z bitem głównym. (c) `Get-IdleVerdict` (`tools/MediaStation.Checks.psm1`) bez diffu; w `idle.ps1` zmienione tylko nagłówek, komentarze, dwie stałe i dwa argumenty `ReadInt32`; `ConvertTo-LiveRunInputEvent`, `Get-LiveRunInputVerdict`, `New-LiveRunDuringItemData` (`user-returned`) i progi bez zmiany. (d) `tools/coverage-map.json`: jeden hunk, `12 0`.

**Triage (24 ustalenia: patch 9, defer 1 grupa z 4 ustaleń, reject 11):**

- `[medium]` `[patch]` verification-gap 1 = adversarial 8: reguły PASS/FAIL obu przypadków pulpitu były wpisane w ciało pulpitu i nie biegły nigdzie. Decyzja 2026-12-22 (auto): zmienia odrzucenie z przeglądu w buildzie (Review Triage Log). Łatka: czyste funkcje `Get-InputHookSendInputVerdict` i `Get-InputHookSetCursorVerdict`, użyte przez oba przypadki; nowy przypadek bez pulpitu `input-hook-case-verdicts` (biegnie też z `-NoDesktop`): 7 wierszy `SendInput` i 6 wierszy `SetCursorPos` (zdarzenie realne, brak rodzaju, brak zdarzeń, `overflow`, mieszane, linia `info:`).
- `[low]` `[patch]` edge-case 5: przypadek `SetCursorPos` nie sprawdzał zdarzenia `overflow`. Łatka: `overflow` daje `FAIL` w `Get-InputHookSetCursorVerdict`.
- `[medium]` `[patch]` adversarial 2: commit `39eb69bd` i Implementation Notes 6 mówią „cursor restore after the CASE line”, a kod przywracał kursor w `finally` przed `Report`. Łatka: przywrócenie po ostatniej linii `CASE`.
- `[low]` `[patch]` adversarial 7 = edge-case 3: pierwszy przypadek nie przywracał kursora (względne ruchy ±4 z przyspieszeniem wskaźnika). Łatka: `GetCursor` przed pierwszym przypadkiem; po ostatniej linii `CASE` kursor wraca do tej pozycji (bez `SetCursorPos` przed linią `CASE` pierwszego przypadku).
- `[low]` `[patch]` edge-case 2: `SetCursor` przywracający kursor zwraca `$false` bez wyjątku i nic tego nie mówiło. Łatka: linia `info: the cursor could not go back to <x>,<y>` przy `$false` albo wyjątku.
- `[low]` `[patch]` adversarial 6: przy wyjątku brakowało linii `info:` (REQ-04). Łatka: `info: SetCursorPos mouse events=unknown injected=unknown` w `catch`.
- `[low]` `[patch]` edge-case 7: komentarz `idle.ps1` „Only the desktop cases of check-checks-module.ps1 run it” był nieprawdziwy (żywy bieg startuje hak). Łatka: tekst komentarza; komentarz w `Invoke-DesktopCases` mówi teraz, że stop L5 daje `could-not-run` każdej pozycji wywołania.
- `[low]` `[patch]` adversarial 13: macierz I/O mówiła „ruch myszy +1/-1”, kod robi ±4 (Implementation Notes 4). Łatka: wiersz REQ-03 macierzy.
- `[low]` `[patch]` adversarial 14: linia `Update` DW-515 nie miała SHA. Łatka: commity `2d13bb36`, `39eb69bd` i commit tej poprawki.
- `[medium]` `[defer]` adversarial 1 i 3, edge-case 1, verification-gap 2 → `DW-NEW-backlog-43-1`: gdy `SetCursorPos` nie ma flagi, wywołanie L5 kończy się `user-returned`, każda pozycja `desktop:check-checks-module#*` dostaje `could-not-run` i bieg staje przed L7 przy każdym ponowieniu; linie `info:`/`CASE` tego przypadku zależą od czasu (50 ms przypadku wobec 250 ms `Peek`). Bez przypadku bieg stanąłby i tak na `check-netflix-dpad` (kroki 08-10, 11, 15 wołają `SetCursorPos`), tylko później. Naprawa zmienia AD-21 albo `references/live-run.md`: poza ticketem (D6, D8).
- `[low]` `[reject]` adversarial 4: „brak zdarzenia” to `FAIL`, choć jest bezpieczny — REQ-04 ticketu wymaga `CASE FAIL ... no hook event`; czerwona pozycja to sygnał dla Leada (D5).
- `[low]` `[reject]` adversarial 5: wyjątek wcześniejszego przypadku pulpitu zatrzymuje nowe przypadki — istniejąca struktura `Invoke-DesktopCases`; wynik to widoczne `FAILED: the desktop cases stopped: ...`, nie fałszywy `PASS`.
- `[low]` `[reject]` adversarial 9 = edge-case 8: wyrocznia to druga ręczna definicja, nie nagłówki Windows — zamierzone (D1); wartości potwierdzone przez trzy soczewki; gałąź x86 sprawdzona w tym przeglądzie (dowód niżej).
- `[low]` `[reject]` adversarial 10: kontrola tekstu źródła łamie się na nieszkodliwej edycji (komentarz z `ReadInt32(`) — ścisłość zamierzona (D1); fałszywa czerwień jest widoczna i tania w poprawce.
- `[low]` `[reject]` adversarial 11: test bitów wymaga, aby samo 0x02 było realne — to obecna polityka `ConvertTo-LiveRunInputEvent` (Must not change); zmiana polityki ma zmienić test świadomie.
- `[low]` `[reject]` adversarial 12: `input-injector-type-compiles` nie sprawdza kolejności pól unii — rozmiar 40/28 łapie złe wyrównanie; zły układ daje w L5 `FAIL` z `SendInput accepted [...]`, nie fałszywy `PASS`.
- `[low]` `[reject]` adversarial 13 (druga część): próg przerwania czekania 2+2 wobec reguły 1+1 — czekanie na wszystkie 4 zdarzenia jest zamierzone, reguła PASS jest minimalna; koszt to najwyżej 2000 ms.
- `[low]` `[reject]` edge-case 4: wątek starej sesji haka po przekroczeniu 5 s `Start` — kod haka sprzed ticketu (`idle.ps1:322-358`, bez zmian); skutek to `FAIL` drugiego przypadku, nie fałszywy `PASS`.
- `[low]` `[reject]` edge-case 6: dot-source `idle.ps1` bez `try` — plik jest w repo; błąd zatrzymuje skrypt głośno (czerwień bramki), nie daje fałszywego wyniku.
- `[false]` `[reject]` verification-gap (b): „wyrocznia porównuje kod sam ze sobą” — nie: bity są literałami w przypadku, offsety z `Marshal.OffsetOf` osobnego typu.
- `[false]` `[reject]` adversarial (c), (d): bez ustaleń, sprawdzone wyżej.

**Dowody (ALDER, 2026-12-22; logi w `%TEMP%\mediastation-briefs\`):**

Każdy bieg na `06c5c42c` + łatki przeglądu (drzewo robocze, potem ten commit), ok. 19:03–19:27, po końcu bramy backlog-46 (sprawdzone `Win32_Process`). Maszyna spała 19:00–22:56; biegi 1–7 skończyły się przed uśpieniem (znaczniki czasu logów), więc żaden nie był powtarzany.

| # | Polecenie | Kod | Wynik | Log |
|---|-----------|-----|-------|-----|
| 1 | `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` | 0 | `All module cases passed.`, `NODESKTOP excluded=10`, `DEFERRED excluded=0`, `CASE SKIP` obu przypadków pulpitu, `CASE PASS input-injector-type-compiles`, `CASE PASS input-hook-case-verdicts` | `backlog-43-review-test-1.log` |
| 2 | to samo w `powershell -NoProfile -ExecutionPolicy Bypass` (5.1) | 0 | jak wyżej | `backlog-43-review-test-2.log` |
| 3 | `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` | 0 | `SELFTEST PASS: 241 cases` | `backlog-43-review-test-3.log` |
| 4 | to samo w Windows PowerShell 5.1 | 0 | `SELFTEST PASS: 241 cases` | `backlog-43-review-test-4.log` |
| 5 | `pwsh -NoProfile -File tools/test-coverage-map.ps1 -InventoryDir %TEMP%\mediastation-briefs\backlog-41-gate\inventory` | 0 | `MAP covered=33 live-only=254 gap=0`, `MAPTEST PASS` | `backlog-43-review-test-5.log` |
| 6 | skrypt przeglądu `x86-layout.ps1` w 32-bitowym `SysWOW64\...\powershell.exe` (kompiluje `InputInjector`, wyrocznię i hak; bez wejścia, bez `Start`) | 1 | `IntPtr.Size=4`, `InputSize=28 expected=28`, `KBDLLHOOKSTRUCT.flags=8 hook=8`, `MSLLHOOKSTRUCT.flags=12 hook=12`; kod 1 to błąd dodatkowej linii rozmiarów w samym skrypcie (`Marshal.SizeOf` wybrał przeciążenie `object`), nie w kodzie ticketu | `backlog-43-review-test-6.log` |
| 7 | to samo w 64-bitowym `pwsh` | 1 | `IntPtr.Size=8`, `InputSize=40 expected=40`, offsety 8 i 12 jak w haku; kod 1 jak w wierszu 6 | `backlog-43-review-test-7.log` |
| 8 | `git diff --numstat 4fa49f31 -- tools/coverage-map.json` | 0 | `12 0` (plik bez zmian w tym przeglądzie) | |

Czerwonych przypadków: 0. `run-gates.ps1 -SelfTest` nie biegł: łatki nie dotykają linii, które czyta bramka (`NODESKTOP excluded`, `DEFERRED excluded`, lista `$desktopCases` bez zmian).

Nie biegły: `tools/run-gates.ps1 -Ref backlog-43`: gate not run: lead queues it; `dotnet test --filter "Category!=Desktop"` (zmiana nie dotyka `src/` ani `tests/`); `check-checks-module.ps1 -DesktopOnly` i punkty żywe: `not-applicable`, powód `live checks off`. `live_run` zostaje `false`.