---
title: 'Hak LL skryptu biegu: offsety i bity flag sprawdzone bez pulpitu, wstrzyknięcie `SendInput` i `SetCursorPos` w przypadku pulpitu'
type: feature
ticket: '43'
created: '2026-12-22'
status: ready-for-dev
baseline_revision: '4fa49f3115a561cbc80ce710d59e64f4d7e38855'
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred: []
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
| REQ-03 | `SendInput` (L5, `-DesktopOnly`) | hak przez `New-LiveRunInputHookWatch`; F24 w dół i w górę, ruch myszy +1/-1 | `CASE PASS input-hook-sendinput-injected` tylko gdy `Stop` zwraca ≥ 1 zdarzenie `keyboard` i ≥ 1 `mouse`, wszystkie z `Injected = $true`, bez `overflow` | hak nie startuje albo brak zdarzenia: `CASE FAIL` ze szczegółem (liczby, flagi hex, wynik `SendInput`); `Stop` w `finally` |
| REQ-04 | `SetCursorPos` z flagą (L5) | kursor o 1 px i z powrotem | linia `info: SetCursorPos mouse events=<n> injected=<k>`, potem `CASE PASS input-hook-setcursorpos-injected` | — |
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
- [ ] `tools/live-run.ps1` -- najpierw przypadki (przed zmianą `idle.ps1`); jeden bieg `-SelfTest`: przypadek offsetów czerwony (brak stałej, wyjątek w `Add-IdleCase` → `CASE FAIL`), przypadek bitów zielony (bity są dziś dobre) -- dowód, że przypadek offsetów czyta stałe haka.
  - `Invoke-ProcessCases`, po `input-hook-type-compiles`: `Add-IdleCase 'input-hook-flags-offsets-match-win32'`. Kompiluje typ wyroczni (np. `MediaStationLiveRunSelfTest.Win32HookLayout`: `[StructLayout(LayoutKind.Sequential)]` `KBDLLHOOKSTRUCT { uint vkCode; uint scanCode; uint flags; uint time; UIntPtr dwExtraInfo; }`, `POINT { int x; int y; }`, `MSLLHOOKSTRUCT { POINT pt; uint mouseData; uint flags; uint time; UIntPtr dwExtraInfo; }`), raz na proces. Asercje: `[MediaStationLiveRun.InputHook]::KeyboardFlagsOffset` = `[Marshal]::OffsetOf([KBDLLHOOKSTRUCT], 'flags').ToInt32()`; to samo dla myszy; `$script:LiveRunHookSource` ma `Marshal.ReadInt32(lParam, KeyboardFlagsOffset)` i `Marshal.ReadInt32(lParam, MouseFlagsOffset)` i dokładnie dwa wywołania `ReadInt32(`. Szczegół porażki nazywa strukturę i oba offsety.
  - `Invoke-IdleRuleCases`, po `input-event-flags`: `Add-IdleCase 'input-event-injected-bits-match-win32'` z `$llkhfInjected = 0x10`, `$llmhfInjected = 0x01` (komentarz: dokumentacja Microsoft `KBDLLHOOKSTRUCT`, `MSLLHOOKSTRUCT`). Asercje z macierzy REQ-02 (sam bit → `$true`, wszystkie inne bity `[uint32]` → `$false`, oba rodzaje).
- [ ] `tools/live-run/idle.ps1` -- w `InputHook`: `public const int KeyboardFlagsOffset = 8;` i `public const int MouseFlagsOffset = 12;` (komentarz: pole `flags` `KBDLLHOOKSTRUCT` i `MSLLHOOKSTRUCT`, sprawdza je self-test); `OnKeyboard` i `OnMouse` czytają przez te stałe. Nagłówek `:21-23` i komentarz `:188`: self-test porównuje offsety i bity z Win32; przypadki pulpitu `check-checks-module.ps1` (`-DesktopOnly`, L5) startują hak; pomiar na pulpicie zostaje w DW-515 -- REQ-01.
- [ ] `tools/live-run.ps1` -- pomoc `:44`, `:82` i komentarz `:1458-1459` tym samym tekstem co nagłówek `idle.ps1`; nazwy dwóch nowych przypadków -- REQ-01, REQ-02.
- [ ] `tools/check-checks-module.ps1` -- REQ-03, REQ-04:
  - top level, przed gałęzią `-DesktopOnly` (po `$edgeHeadlessCases`): `. (Join-Path $PSScriptRoot 'live-run\idle.ps1')` (D4) i funkcja `Get-InputInjectorType` (Add-Type raz na proces, typ np. `MediaStationChecksSelfTest.InputInjector`, C# 5: `SendInput` z `INPUT` i unią `MOUSEINPUT`/`KEYBDINPUT`, `cbSize = Marshal.SizeOf(typeof(INPUT))`; metody wysyłania klawisza w dół i w górę, ruchu względnego myszy, `SetCursorPos`, `GetCursorPos`; właściwość z rozmiarem `INPUT`).
  - `$desktopCases`: dopisać `'input-hook-sendinput-injected', 'input-hook-setcursorpos-injected'` na końcu listy (przecinek po `'save-evidence-window-gone'`).
  - `Invoke-DesktopCases`, na końcu (po `save-evidence-window-gone`; `setcursorpos` ostatni, D6): dwie sesje haka przez `New-LiveRunInputHookWatch` (`Start`/`Peek`/`Stop` z kluczem); po wstrzyknięciu czekać na zdarzenia przez `Peek` co 50 ms, najwyżej 2000 ms; `Stop` w `finally`; wyjątek startu albo odczytu haka daje `CASE FAIL` obu przypadków z tekstem wyjątku, nie koniec przypadków pulpitu. Sesja 1: F24 (`0x87`) w dół i w górę, ruch myszy +1 i -1 → reguła REQ-03. Sesja 2: `GetCursorPos`, `SetCursorPos` na x-1 (x+1 przy x = 0), po `Stop` `SetCursorPos` z powrotem; `Write-Host 'info: SetCursorPos mouse events=<n> injected=<k>'`; reguła REQ-04. Zmienne ciała tylko lokalne (reguła zmiennych).
  - przypadek bez pulpitu `input-injector-type-compiles` w bloku głównym (biegnie z `-NoDesktop`, nie z `-DesktopOnly`, nie w gałęzi pomijanej przez `-NoDesktop`): `Get-InputInjectorType` ma metody; rozmiar `INPUT` = 40 przy `[IntPtr]::Size -eq 8`, 28 przy 4; `New-LiveRunInputHookWatch` i `Get-LiveRunInputHookType` są dostępne (dot-source działa). Nie woła `SendInput`, `SetCursorPos` ani `Start()`.
  - pomoc: `:138`, `:189-191`, `:198`, `:209`, `:222`: 10 przypadków pulpitu, nowe nazwy, „the input hook with SendInput and SetCursorPos”; opis `input-injector-type-compiles`.
- [ ] `tools/coverage-map.json` -- po `:1761` blok dwóch pozycji `desktop:check-checks-module#input-hook-sendinput-injected` i `#input-hook-setcursorpos-injected`, `live-only`, `run` `tools/check-checks-module.ps1 -DesktopOnly`, `reason` (np. „the real low-level hook of the live run (New-LiveRunInputHookWatch) sees keys and mouse moves from SendInput as injected; no test without the desktop does this” i „… measures whether a cursor move by SetCursorPos has LLMHF_INJECTED (DW-515) …”); każda pozycja kończy się `},` -- REQ-05.
- [ ] mutacja (po commicie kodu, bez commitu mutacji): w `idle.ps1` `KeyboardFlagsOffset = 12` i bit klawiatury `0x10` → `0x01` w `ConvertTo-LiveRunInputEvent`; jeden bieg `pwsh -SelfTest`; potem `git checkout -- tools/live-run/idle.ps1`, `git status --short` pusty -- REQ-01, REQ-02 (D3).
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-515, nowa linia po `:5501`: `Update 2026-12-22 (auto), Dev (ticket backlog-43), ran on <maszyna>: część kodu zrobiona (<commit>; plan <ścieżka planu>): przypadki self-testu bez pulpitu `input-hook-flags-offsets-match-win32` i `input-event-injected-bits-match-win32`; przypadki pulpitu `input-hook-sendinput-injected` i `input-hook-setcursorpos-injected` (L5, `-DesktopOnly`). Zostaje: pomiar zdarzenia sprzętowego człowieka (`Injected = $false`) i flagi `SetCursorPos` w pierwszym żywym biegu (L5) albo w odbiorze na UM760; gdy `SetCursorPos` nie ma flagi, hak biegu zatrzymuje wywołanie L5 jako `user-returned` (pierwsze realne zdarzenie `mouse`). Status open.` -- REQ-06.
- [ ] plan -- dowody komend (tabela w `## Verification`), liczba przypadków przed i po, decyzje (auto) w Implementation Notes; teksty poza ticketem pod `Open` handoffu (D8).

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

## Plan Change Log

## Review Triage Log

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

## Auto Run Result

Status: ready-for-dev

Etap planu (bmad-build-auto, route `full`, Halt after planning), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), 2026-12-22, baza `4fa49f3115a561cbc80ce710d59e64f4d7e38855`. Żaden test nie biegł w tym etapie (trwała prawdziwa brama backlog-41; plan nie wymaga biegu). Brama: gate not run: lead queues it. Fakty drzewa sprawdzone na bazie: offsety `idle.ps1:276`, `:283`; bity `idle.ps1:53-54`; `$desktopCases` `check-checks-module.ps1:250-253` (8 nazw); L5 `live-run.ps1:52-58` (`-DesktopOnly` w 5.1, wynik z linii `CASE`); wywołania L5 pod hakiem biegu (`start.ps1:252-265`); bijekcja mapy ogólna (`test-coverage-map.ps1:1231-1245`).