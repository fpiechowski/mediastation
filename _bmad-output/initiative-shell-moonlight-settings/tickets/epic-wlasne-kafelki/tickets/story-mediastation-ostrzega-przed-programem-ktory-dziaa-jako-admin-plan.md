---
title: 'MediaStation ostrzega przed programem, który działa jako administrator'
type: feature
ticket: '10'
created: '2026-12-26'
status: built
baseline_revision: '2bb601f3123c7d876d2b49e9c73385f2810f3097'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
warnings: []
deferred:
  - summary: >-
      Fakt okna z sondy albo z adoptowanej sesji może przyjść po ProcessExited i przywrócić martwy proces (DW-NEW-2.10-1).
    evidence: |-
      ProbeOwnSession i ReportAdoptedSession sprawdzają HasExited i wysyłają fakt bez _gate; obserwator wyjścia działa w tym czasie.
    location: >-
      src/MediaStation.App/Hosts/ProcessAppHost.cs
    severity: medium
  - summary: >-
      Stop programu z prawami administratora mówi o końcu, choć program działa (DW-NEW-2.10-2).
    evidence: |-
      KillTree łapie Win32Exception jak koniec procesu, a StopCoreAsync zawsze wysyła ProcessExited i CommandCompleted. Wniosek z kodu.
    location: >-
      src/MediaStation.App/Hosts/ProcessAppHost.cs
    severity: medium
  - summary: >-
      Host nie widzi kopii programu, która dostaje prawa administratora po starcie (DW-NEW-2.10-3).
    evidence: |-
      Pierwszy proces uruchamia kopię z prawami i kończy się; strona kafelka nie ma wtedy ostrzeżenia. Wniosek z kodu.
    location: >-
      src/MediaStation.App/Hosts/Native/NativeAppHost.cs
    severity: medium
---

<intent-contract>

## Intent

**Traces:** E02-REQ-20, E02-REQ-22, INV-1, INV-5, INV-8

**Problem:** Home nie działa nad programem, który działa jako administrator. Użytkownik nie wie o tym ani przed wyborem programu, ani po jego uruchomieniu, więc nie wie, jak wrócić.

**Approach:** Shell zawsze pokazuje jedno zdanie nad listą programów. NativeAppHost czyta token procesu, do którego należy okno, i podaje `elevated` w `AppWindowAttached`. Orchestrator pamięta `true` w `tiles.<appId>.elevated`, a strona kafelka pokazuje wtedy ostrzeżenie, także po restarcie.

## Boundaries & Constraints

**Always:**
- INV-1, INV-5, INV-8. Reguły AD-15, AD-16, AD-24, AD-25, AD-26, AD-27 i AD-31 z `master` obowiązują bez zmian.
- `elevated` hosta ma trzy wartości. `true`: token ma prawa administratora albo Windows odmówił dostępu do procesu lub tokenu. `false`: token nie ma tych praw. `null`: każdy inny błąd; `null` niczego nie zmienia.
- W jednym uruchomieniu programu wartość hosta zmienia się tylko z `false` na `true`.
- `preferences.json` pisze tylko Store, przez `ApplyPreferenceChange`. Zapis `elevated` powstaje tylko w Orchestratorze, tylko po `ReadinessReported` i tylko przy zmianie wartości.
- Nieudany zapis `elevated` zostawia starą wartość do następnego uruchomienia programu. Nie daje komunikatu na ekranie, `settingResult` ani ponowienia.
- `setProgram` usuwa `elevated` w tym samym zapisie co nowy program.
- Wpis logu `warn programElevated` ma `appId`, a nie ma ścieżki, argumentów ani nazwy programu.
- Zdanie nad listą stoi poza przewijaną częścią i jest widoczne też przy „Szukam programów…” i przy pustej liście.
- Każdy nowy tekst jest w `pl` i `en`. `hitl` zostaje `false`. Testy .NET idą tylko z filtrem `Category!=Desktop`.

**Never:**
- `elevated` w unii `change` ani w innym komunikacie od Shella.
- Blokada albo ukrycie kafelka. Osobny tekst dla programu, który bez praw administratora nie rusza: kończy się on stanem `Failed`, jak dziś.
- Zmiana reguł adopcji procesu (DW-604, osobny bilet) i startu procesu (DW-606).
- Nowy obserwator okien dla typu `native`. Odczyt manifestu pliku `exe`.
- Programy ze Sklepu (2.7), nowe okna strony (2.8), zdanie na liście w sekcji Moonlight (UX-38, epic-hosty-moonlight).
- Zmiany w `web/page/drivers/`, `web/page/runtime/` i `src/MediaStation.App/Hosts/Browser/`.
- Live checki, sondy, start aplikacji, Edge z oknem i konto Netflix.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E02-REQ-20 | Program administratora | Start, okno, token `true` | Fakt `elevated: true`, `warn programElevated`, zapis `true`, nowe `settings`, ostrzeżenie na stronie kafelka | — |
| E02-REQ-20 | Odmowa dostępu | Błąd 5 przy otwarciu procesu albo tokenu | Jak `true` | — |
| E02-REQ-20 | Inny błąd odczytu | Np. błąd 87 (procesu już nie ma) albo wyjątek szwu | Fakt `elevated: null`; plik i ostrzeżenie bez zmian; start się udaje | Host łapie wyjątek |
| E02-REQ-20 | Adopcja | Program z zapisaną wartością działa przy starcie MediaStation | Fakt czeka na `ReadinessReported`, potem jeden zapis przy różnicy | — |
| E02-REQ-20 | Brak gotowości | `ReadinessReported` nie przyszło | Brak zapisu `elevated` | — |
| E02-REQ-20 | Drugie okno `false`, potem `true` | To samo uruchomienie | `true`, jeden wpis `programElevated` | — |
| E02-REQ-20 | Drugie okno `true`, potem `false` albo `null` | To samo uruchomienie | `true` zostaje, bez drugiego wpisu | — |
| E02-REQ-20 | Restart MediaStation | W pliku jest `elevated: true` | Ostrzeżenie na stronie kafelka, także dla wpisu z `apps.json` | — |
| E02-REQ-20 | Program bez praw | Zapisane `true`, nowy start, token `false` | Zapis usuwa pole; ostrzeżenie znika | — |
| E02-REQ-20 | `setProgram` | Zapisane `true` | Jeden zapis: nowy `program`, bez `elevated` | Nieudany zapis zostawia oba |
| E02-REQ-20 | `setProgram` na ten sam program | Zapisane `true` | `ok` bez zapisu, ostrzeżenie zostaje (UX-33) | — |
| E02-REQ-20 | Stare okno | Po `setProgram` działa stary program i daje fakt `true` | Brak zapisu `elevated`; następny `StartApp` liczy fakty znowu | — |
| E02-REQ-20 | Fakt w trakcie `setProgram` | `true` przychodzi przed wynikiem zapisu | Udany zapis kasuje fakt; po nieudanym fakt idzie do zapisu | — |
| E02-REQ-20 | `removeTile` | Zapisane `true` | Cały wpis `tiles.<appId>` znika; fakt w trakcie usuwania nie daje zapisu | — |
| E02-REQ-20 | Nieudany zapis `elevated` | Store odpowiada `CommandFailed` | Stara wartość, bez komunikatu i bez ponowienia | Następne uruchomienie próbuje znowu |
| E02-REQ-20 | Nieznany `appId` | `tiles.<nieznany>.elevated: true` w pliku | MediaStation startuje, kafelki jak bez wpisu | — |
| E02-REQ-20 | Zły typ | `tiles.kodi.elevated: "tak"` | Pole pominięte, reszta wpisu działa | `preferenceIgnored` ze ścieżką `$.tiles.kodi.elevated` |
| E02-REQ-20 | Inny typ kafelka | `tiles.netflix.elevated: true` ręcznie | `settings` ma `false`, brak ostrzeżenia | — |
| E02-REQ-20 | Lista programów | „Dodaj kafelek” i wiersz „Program”: czekanie, lista, koniec listy, pusta lista | Zdanie zawsze w tym samym miejscu nad listą | — |
| E02-REQ-22 | Języki i skale | `pl` i `en`; skala 1, 1,5 i 3 | Zrzuty listy i strony kafelka bez uciętego tekstu | — |
| INV-5 | Stary plik | `preferences.json` bez `elevated` | Te same kafelki; plik bez zapisu `elevated: false` | — |

</intent-contract>

## Code Map

**Core**
- `src/MediaStation.Core/Contracts/Messages.cs:112` -- `AppWindowAttached`. Dodaj na końcu `bool? Elevated = null`. Wzór pola opcjonalnego: `ProcessExited.ExitCode` (:126). Około 210 użyć w testach zostaje bez zmian.
- `src/MediaStation.Core/Contracts/ShellSettings.cs` -- `SettingsTile`: nowe pole `bool Elevated`, zawsze w komunikacie. Konstruktor woła `Orchestrator.Settings.cs:368` (`SettingsState`) i testy.
- `src/MediaStation.Core/Config/Preferences.cs:41` -- `TilePreference(Hidden, Title)`, metody `IsHidden` i `TitleOf`, unia `PreferenceChange` z listą `JsonDerivedType`.
- `src/MediaStation.Core/Config/PreferencesReader.cs:341-396` -- `Tiles()`: pole `hidden` to wzór dla `elevated`. Nieznany `appId` już dziś nie szkodzi.
- `src/MediaStation.Core/Config/SettingsReducer.cs` -- `ProgramPreference`, pusty tytuł (usuwa pole i nie tworzy wpisu), `TileRemovedPreference` (już usuwa cały `tiles.<id>`; bez zmian).
- `src/MediaStation.Core/Orchestrator/Orchestrator.Attach.cs` -- `OnAppWindowAttached`: miejsca, w których Orchestrator przyjmuje okno.
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs` -- `Handle()` (kroki po każdym komunikacie) i `AppState`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Preferences.cs` -- `OnReadinessReported`, `OnPreferencesChanged` (warunek `settings`).
- `src/MediaStation.Core/Orchestrator/Orchestrator.Settings.cs` -- `_settingWrites`, `Write` (dokłada `_initialPreferences`, DW-590), `IsRemoving`, `OnSettingWriteFailed`, `SettleCloses` (wzór kroku po `Handle`).
- `src/MediaStation.Core/Orchestrator/Orchestrator.Launch.cs:66-69`, `Orchestrator.Stop.cs:148-157` -- jedyne dwa miejsca `StartApp`. `Orchestrator.Failures.cs` -- `OnCommandFailed`.
- `src/MediaStation.Core/Strings/strings.pl.json`, `strings.en.json` -- słowniki.

**App**
- `src/MediaStation.App/Hosts/ProcessAppHost.cs` -- pięć miejsc z `new AppWindowAttached`: `ReportStarted`, domknięcie w `TryReportExisting`, `TryReportWindowChange` (tylko Moonlight), `ProbeOwnSession`, `ReportAdoptedSession`. `TryAdopt` ma `Action<WindowInfo, int> report`.
- `src/MediaStation.App/Hosts/Native/NativeAppHost.cs:120` i `Hosts/Moonlight/MoonlightHost.cs:331, 355, 447` -- domknięcia `report`. `Hosts/HostSession.cs` -- stan uruchomienia.
- `src/MediaStation.App/Platform/Window/WindowInfo.cs` -- `Pid` to właściciel okna. Czytaj ten proces, a nie `rootPid`.
- `src/MediaStation.App/Platform/System/Win32ProcessIdentity.cs`, `NativeMethods.txt` -- wzór uchwytu z ograniczonym prawem. Są `OpenProcess`, `CloseHandle`, `PROCESS_ACCESS_RIGHTS`, `WIN32_ERROR`; nie ma `OpenProcessToken` ani `GetTokenInformation`.
- `src/MediaStation.App/CompositionRoot.cs:726-740` -- `CreateNativeHost`: tu wchodzi szew.
- Tylko do odczytu: `Hosts/SystemHostProcess.cs`, `Platform/System/ProcessImagePaths.cs` (adopcja), `Config/PreferencesStore.cs` (jedna kolejka zapisów).

**Shell**
- `web/shell/src/SettingsScreen.tsx` -- strona kafelka (:132-209), notatka formularza (:264, wzór `pane-note pane-note--long`), `ProgramList` (:519-564, gałąź czekania i gałąź listy).
- `web/shell/src/tokens.css` -- `.pane`, `.pane-note--long`, `.update-status` (:282), `--update-status-top: 116px`, `--gutter`. `web/shell/src/bridge.ts:163-177` -- `isSettingsTile`.
- `web/shell/src/layout.ts` (`rowsOffset`) i `settingsNav.ts` -- bez zmian: zdanie stoi poza `.pane`, a notatka nie jest wierszem.

**Testy**
- `tests/MediaStation.Core.Tests/`: `NativeAppHostTests.cs` (Rig około :1000), `MoonlightHostTests.cs`, `ProgramRunTests.cs` (cała droga Shell → Store → host), `OrchestratorProgramsTests.cs` (klasa `Run` z plikiem w pamięci), `OrchestratorRemoveTileTests.cs`, `OrchestratorSettingsTests.cs:87-90`, `TilePreferencesTests.cs`, `CoreMessageContractTests.cs` (:450, :1297, :1688, :1739), `TextFieldPrivacyTests.cs:343, 355`.
- `tests/MediaStation.App.Tests/`: `Win32ProcessIdentityTests.cs` (wzór), `NativeMethods.txt:138`, csproj (dołącza pliki App po jednym).
- `web/page/edge/`: `shell-steps.ts` (`tile()`, `OUTSIDE`), `shell-programs.edge.test.ts` (`CUT`, asercja `.pane-note` równa `[loading]`, nazwy zrzutów).

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Contracts/Messages.cs`, `ShellSettings.cs` -- dodaj `AppWindowAttached.Elevated` i `SettingsTile.Elevated` (też w `ToString()`) -- fakt hosta i pole strony kafelka.
- [x] `src/MediaStation.Core/Config/Preferences.cs`, `PreferencesReader.cs`, `SettingsReducer.cs` -- dodaj `TilePreference.Elevated`, `IsElevated(appId)`, wewnętrzną zmianę `TileElevatedPreference(AppId, Elevated)` i jej zapis; `ProgramPreference` usuwa też `tiles.<id>.elevated` -- jeden zapis, bez wpisu `false` w pliku.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Elevated.cs` (nowy), `Orchestrator.cs`, `Orchestrator.Attach.cs`, `Orchestrator.Preferences.cs`, `Orchestrator.Settings.cs`, `Orchestrator.Launch.cs`, `Orchestrator.Stop.cs`, `Orchestrator.Failures.cs` -- zbuduj reguły z Design Notes „Orchestrator” -- pamięć, gotowość, stare okno, cichy błąd.
- [x] `src/MediaStation.Core/Strings/strings.pl.json`, `strings.en.json` -- dodaj dwa teksty z tabeli w Design Notes -- E02-REQ-22.
- [x] `src/MediaStation.App/Platform/System/ProcessElevation.cs` (nowy), `NativeMethods.txt` -- odczyt `TokenElevation` według Design Notes „Odczyt tokenu” -- trzy wartości.
- [x] `src/MediaStation.App/Hosts/HostSession.cs`, `ProcessAppHost.cs`, `Native/NativeAppHost.cs`, `Moonlight/MoonlightHost.cs`, `CompositionRoot.cs` -- twórz `AppWindowAttached` w jednym miejscu bazy, dodaj szew `Func<int, bool?>` do NativeAppHost i wpis `programElevated` -- E02-REQ-20; Moonlight zawsze daje `null`.
- [x] `web/shell/src/bridge.ts`, `SettingsScreen.tsx`, `tokens.css` -- wymagaj `elevated` typu `boolean`; narysuj zdanie nad listą i ostrzeżenie na stronie kafelka -- AD-26, UX-22.
- [x] `tests/MediaStation.App.Tests/ProcessElevationTests.cs` (nowy), `NativeMethods.txt`, csproj -- własny proces daje tę samą wartość co `WindowsPrincipal.IsInRole(Administrator)`; pid, którego nie ma, daje `null`; błąd 5 daje `true`, a inny kod `null` w czystej funkcji mapowania -- odczyt bez podnoszenia praw.
- [x] `tests/MediaStation.Core.Tests/NativeAppHostTests.cs`, `MoonlightHostTests.cs` -- wiersze macierzy o hoście: start, adopcja, powtórzony raport, oba kierunki, wyjątek szwu, pid okna różny od `rootPid`, jeden wpis logu z samym `appId` -- E02-REQ-20.
- [x] `tests/MediaStation.Core.Tests/OrchestratorElevatedTests.cs` (nowy), `TilePreferencesTests.cs`, `OrchestratorRemoveTileTests.cs`, `ProgramRunTests.cs` -- wiersze macierzy o zapisie; w `ProgramRunTests` cała droga: fakt, plik, restart, `settings`, `setProgram` -- E02-REQ-20, INV-1, INV-5.
- [x] `tests/MediaStation.Core.Tests/CoreMessageContractTests.cs`, `OrchestratorSettingsTests.cs`, `TextFieldPrivacyTests.cs`, `ShellSettingsBridgeTests.cs` -- nowe pola kontraktu; `changeSetting` z `setTileElevated` jest odrzucony -- granica Shella.
- [x] `web/shell/src/bridge.test.ts`, `focus.test.ts`, `settingsNav.test.ts`, `SettingsScreen.test.tsx` -- nowe pole w danych testów; zdanie w obu listach i w czekaniu; ostrzeżenie tylko przy `true` -- E02-REQ-20.
- [x] `web/page/edge/shell-steps.ts`, `shell-programs.edge.test.ts` -- dodaj `elevated` do `tile()`, `.page-status` do `OUTSIDE` i `CUT`; sprawdź, że zdanie nie rusza się przy przewijaniu i nie zachodzi na `.pane` ani `.settings-status`; zrób zrzuty -- E02-REQ-22.
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- oznacz `[zbudowane, ticket 2.10, <data> (auto)]` w tabeli AD-24, w AD-26 „Program administratora (UX-22)” i w AD-31 -- część UX-38 zostaje do zbudowania w epic-hosty-moonlight.

**Acceptance Criteria:**
- E02-REQ-20-A: WHILE lista programów jest otwarta z „Dodaj kafelek” albo z wiersza „Program”, Shell shall pokazywać zdanie nad listą w tym samym miejscu, także po przewinięciu do końca.
- E02-REQ-20-B: WHEN program uruchomi się z prawami administratora, strona jego kafelka shall pokazać ostrzeżenie pod ostatnim wierszem bez ponownego otwarcia ustawień.
- E02-REQ-20-C: WHEN MediaStation uruchomi się ponownie z zapisanym `elevated: true`, strona kafelka shall pokazać ostrzeżenie bez uruchomienia programu.
- E02-REQ-20-D: WHEN Shell wyśle zmianę z `elevated`, MediaStation shall jej nie zastosować.
- E02-REQ-22-A: Oba teksty shall być po polsku i po angielsku, bez uciętego tekstu, przy skali 1, 1,5 i 3.
- INV-1-A: WHEN zapis `elevated` się uda, Shell shall dostać nowe `settings` bez restartu MediaStation.
- INV-8-A: Foldery `web/page/drivers/`, `web/page/runtime/` i `src/MediaStation.App/Hosts/Browser/` shall nie mieć zmian względem bazy.

## Implementation Notes

2026-12-26, etap dev, ALDER. Zbudowane według planu. Decyzje i różnice:

- **Host:** `ProcessAppHost` tworzy fakt okna w jednej metodzie `PostWindow`. Odczyt tokenu idzie poza blokadą sesji; zmiana wartości, wpis `programElevated` i wysłanie faktu idą w jednej sekcji pod blokadą. Wyjątek szwu daje `null` i wpis `info elevationReadFailed` z `appId` i nazwą typu wyjątku (bez ścieżki i nazwy programu).
- **Orchestrator:** jedna flaga `IgnoresElevated` obsługuje dwa przypadki: okno programu sprzed `setProgram` i brak ponowienia po nieudanym zapisie `elevated`. Zdejmuje ją każdy `StartApp` i stan `NotRunning` albo `Unavailable`.
- **Token:** `ProcessElevation.Read` podaje `pid` właściciela okna. `FromOpenError` mapuje błąd 5 na `true`, a inny kod na `null`.
- **Testy:** przypadki `removeTile` są w `OrchestratorElevatedTests`, więc `OrchestratorRemoveTileTests` nie ma zmian. `MoonlightHostTests` nie ma zmian: równość rekordów z domyślnym `Elevated = null` już sprawdza, że Moonlight daje `null`. `ProgramRunTests` ma teraz klasę pomocniczą `Instance`, bo nowy test uruchamia MediaStation dwa razy.
- **Edge:** nowy przypadek `pl` i `en` sprawdza, że zdanie nad listą nie zachodzi na linię „Nie udało się zapisać” na trzech skalach.
- **Dokumentacja:** repo nie ma dokumentacji użytkownika o programach. Radę z AD-31 („nie dodawaj”) daje zdanie nad listą.

## Plan Change Log

## Review Triage Log

### 2026-12-26 — Review pass
- verdicts: 22 findings — high 0, medium 6, low 9, false 7, maybe-false 0
- findings:
  - Blind Hunter:
  - `[false]` `[reject]` Ostrzeżenie jest nieosiągalne dla zwykłego programu administratora. — Bilet mówi, że program, który bez praw nie ruszy, kończy się stanem `Failed`. Droga do ostrzeżenia zostaje: właściciel okna, którego tokenu Windows nie da otworzyć, daje `true`. Punkt żywy dla UM760 nazywa teraz właściwy rodzaj programu.
  - `[low]` `[patch]` Program, który podnosi prawa po pierwszym oknie, nie jest wykryty, a AD-26 mówi „zostaje więc oznaczony”. — Naprawa: AD-26 mówi teraz, że typ `native` widzi następne okno tylko przy ponownym raporcie. Obserwator okien jest poza planem (Never).
  - `[low]` `[reject]` MediaStation z prawami administratora (albo z wyłączonym UAC) daje `true` dla każdego programu. — Manifest ma `asInvoker`, zadanie autostartu ma `RunLevel Limited`, a AD-26 zakłada konto bez praw. To konfiguracja nieobsługiwana; naprawa dodaje gałąź.
  - `[low]` `[reject]` Nieudany zapis z poprzedniego uruchomienia może wyciszyć nowe. — Wymaga błędu zapisu i ponownego startu tego kafelka w czasie jednego zapisu (milisekundy). Następne uruchomienie poprawia wartość; naprawa wymaga numeru uruchomienia na każdy zapis.
  - `[medium]` `[defer]` Fakt z sondy może przyjść po `ProcessExited` i przywrócić martwy proces. — Prawda, ale ta droga sprawdzała `HasExited` i szukała okna bez `_gate` już przed 2.10; odczyt tokenu dodaje mniej niż milisekundę. DW-NEW-2.10-1.
  - `[false]` `[reject]` „Odczyt poza blokadą” nie jest prawdą na każdej drodze. — Komentarz i plan mówią o blokadzie sesji. Pod `_gate` idzie tylko Moonlight, a jego `ReadElevated` to metoda bazy bez wywołań Win32.
  - `[low]` `[patch]` Dwie drogi raportu (start żywego procesu, adoptowana sesja) nie mają testu z wartością. — Dodany `A_start_that_finds_a_live_program_reports_elevated_of_it` (obie drogi).
  - `[medium]` `[patch]` Prawdziwy odczyt Win32 nigdy nie daje `true` w teście. — Dodany `The_system_process_reads_as_administrator` (pid 4).
  - `[low]` `[reject]` Wynik `null` nie zostawia śladu w logu. — Naprawa zmienia sygnaturę szwu, żeby przenieść kod błędu; brak wpisu `programElevated` wystarcza do pierwszej diagnozy.
  - `[false]` `[reject]` Zapis planu jest niepełny i niespójny. — Nie nazywa wady kodu; Finalize uzupełnia `Auto Run Result`, zadania i bramkę.
  - `[false]` `[reject]` `.page-status` w `CUT` nie może się zapalić. — To strażnik na przyszły styl z szerokością albo `overflow`; dziś ryzyko pokrywają `OUTSIDE` i `OVER_SENTENCE`. Na liście programów może stać tylko „Zapisano” albo „Nie udało się zapisać” (`setProgram` nie zamyka programu).
  - Edge Case Hunter:
  - `[medium]` `[defer]` Proces kończy się albo Stop działa w czasie odczytu tokenu, a fakt okna idzie po `ProcessExited`. — Ta sama przyczyna co piąte znalezisko Blind Hunter. DW-NEW-2.10-1.
  - `[low]` `[reject]` MediaStation z prawami administratora daje fałszywe ostrzeżenie. — Ta sama przyczyna i powód co trzecie znalezisko Blind Hunter.
  - `[low]` `[reject]` Spóźniony błąd zapisu z poprzedniego uruchomienia kasuje fakt nowego. — Ta sama przyczyna i powód co czwarte znalezisko Blind Hunter.
  - Verification Gap:
  - `[medium]` `[patch]` Fakt sprzed gotowości może zginąć, a test przejdzie. — Test `An_adoption_waits_for_the_readiness_and_writes_once_on_a_difference` sprawdza zapis zaraz po `ReadinessReported`.
  - `[low]` `[patch]` Powtórzony fakt z tym samym oknem nie jest sprawdzony w Orchestratorze. — Dodany `A_repeated_fact_of_the_same_window_can_raise_the_value`.
  - `[medium]` `[patch]` „Odmowa znaczy `true`” jest sprawdzona tylko na funkcji pomocniczej. — Ta sama naprawa co ósme znalezisko Blind Hunter.
  - Intent Alignment:
  - `[medium]` `[patch]` Testy używają szwu, a nie prawdziwego procesu z prawami; adopcja może pominąć taki proces. — Odczyt prawdziwego procesu sprawdza test pid 4. Adopcji ten bilet nie zmienia (Design Notes, „Przyjęte granice”, DW-604).
  - `[low]` `[patch]` Nikt nie obserwuje następnych okien `native`. — Ta sama naprawa co drugie znalezisko Blind Hunter.
  - `[false]` `[reject]` `StartApp` może zdjąć flagę starego okna, gdy stary proces żyje. — Żywa adoptowana sesja daje stan `Background`, a tam `LaunchApp` nie wysyła `StartApp`; obserwator wyjścia usuwa sesję przed `NotRunning`.
  - `[false]` `[reject]` Testy nie sprawdzają ostrości, a L3 nie ma kafelka z `apps.json`. — Zrzuty przy skali 3 są ostre. Shell rysuje ostrzeżenie tylko z `page.elevated`, a dane kafelka z `apps.json` sprawdza `A_tile_of_apps_json_is_warned_too`.
  - `[false]` `[reject]` Znacznik AD-31 obejmuje dokumentację, której nie ma. — Znacznik mówi wprost, że radę daje zdanie nad listą.

## Design Notes

Wszystkie decyzje: 2026-12-26 (auto), Plan 2.10. Maszyna: ALDER (płyta B760 Pro RS/D4, model B760 Pro RS/D4, Windows 11 Home). Baza biletu: `b826312594c4abbec355564e601d311474d56ba9`.

**Teksty** (EXPERIENCE, „Dodawanie kafelka” i „Voice and Tone”)

| Klucz | pl | en |
| --- | --- | --- |
| `settings.programs.adminNote` | Nie dodawaj programu, który działa jako administrator. Home nad nim nie działa. | Do not add an app that runs as administrator. Home does not work over it. |
| `settings.tile.adminNote` | Ten program działa jako administrator, więc Home nad nim nie działa. Żeby wrócić, zamknij program. | This app runs as administrator, so Home does not work over it. To go back, close the app. |

**Odczyt tokenu.** `OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION)`, potem `OpenProcessToken(TOKEN_QUERY)`, potem `GetTokenInformation(TokenElevation)`. Błąd 5 (`ERROR_ACCESS_DENIED`) w którymkolwiek z dwóch otwarć daje `true`, każdy inny błąd `null`. Pomiar tylko do odczytu na ALDER, z PowerShell bez praw administratora: własny proces dał `false`; odmowa 5 wystąpiła przy otwarciu procesu i, dla innych procesów, przy otwarciu tokenu; pid, którego nie ma, dał błąd 87. Dlatego oba otwarcia mapują odmowę tak samo.

**Host**
- Baza ma jedną metodę, która tworzy fakt okna. Baza daje `Elevated = null`, a NativeAppHost ją nadpisuje. Pięć powtórzonych miejsc konsoliduje się tu, bo inaczej każde musiałoby znać regułę.
- Sesja pamięta wartość: `session.Elevated = session.Elevated == true ? true : odczyt ?? session.Elevated`. Fakt niesie wartość sesji. Dwa raporty mogą biec naraz (sonda i start), więc zmiana wartości i decyzja o wpisie logu idą w jednej sekcji pod blokadą; sam odczyt Win32 idzie poza nią.
- `warn programElevated {appId}` powstaje raz na sesję, gdy wartość pierwszy raz staje się `true`.
- „Kolejne okno” host widzi w dzisiejszych miejscach raportu: start, adopcja, ponowna sonda i powtórzony raport. Zmianę okna w trakcie pracy raportuje dziś tylko Moonlight (AD-15), więc ten bilet nie dodaje obserwatora.

**Orchestrator**
- Stan aplikacji dostaje oczekujący fakt (`bool?`) i flagę „działa program sprzed zmiany”. Fakt zapisuje się tylko tam, gdzie Orchestrator przyjmuje okno, tylko dla typu `native`, tylko dla wartości innej niż `null` i tylko bez tej flagi.
- Jeden krok po każdym `Handle` (jak `SettleCloses`) uzgadnia fakt z `_preferences`. Działa po `ReadinessReported`, bez błędów konfiguracji i poza usuwaniem kafelka. Gdy biegnie zapis `elevated` albo programu tego kafelka, fakt czeka. Równa wartość kasuje fakt; inna daje jeden `ApplyPreferenceChange` i też go kasuje. Zapis niesie `_initialPreferences`, jak `Write`.
- Zapisy `elevated` mają własną korelację po `cmdId`, bez `changeId`. `CommandFailed` tylko usuwa korelację, więc pętla zapisów nie powstaje.
- Udany zapis `ProgramPreference` kasuje fakt i, gdy program ma uruchomienie (stan inny niż `NotRunning` i `Unavailable`), ustawia flagę. Flagę zdejmuje każdy `StartApp`, a krok po `Handle` zdejmuje ją w stanie `NotRunning` (stan ustawia kilka miejsc, więc nie powtarzaj tego w każdym).
- `OnPreferencesChanged` wysyła `settings` także wtedy, gdy zmieniło się `elevated` kafelka. Snapshot ekranu głównego nie jest do tego potrzebny.
- `SettingsTile.Elevated` jest `true` tylko dla typu `native` z zapisaną wartością.

**Shell**
- Zdanie nad listą to element `.page-status` (DESIGN `page-status`): góra 116 px, od lewego marginesu, typ `body`, kolor `text-2`. Stoi obok `.pane`, więc geometria i przewijanie listy zostają bez zmian. Nie używa klasy `.pane-note`, bo testy Edge czekają na nią jako na tekst „Szukam programów…”. Jego szerokość kończy się przed `.settings-status` („Zapisano”), które stoi na tej samej wysokości po prawej.
- Ostrzeżenie to `<li class="pane-note pane-note--long">` po ostatnim wierszu strony kafelka. Nie jest celem fokusu.

**Przyjęte granice**
- Adopcja procesu, którego Windows nie pozwala otworzyć, zwykle nie zachodzi już dziś: ścieżka procesu jest wtedy pusta. Zapisana wartość trzyma ostrzeżenie do następnego startu z kafelka: ten start uruchamia nową kopię i jej odczyt `false` kasuje pole. Adopcję zmienia tylko bilet DW-604.
- `exe` zmienione ręcznie w `apps.json` zostawia starą wartość do następnego uruchomienia programu.
- Odpowiedź sondy o starym programie może przyjść tuż po `setProgram` w stanie `NotRunning` i zostać przyjęta jako nowe uruchomienie. Okno trwa milisekundy, a następny start poprawia wartość.
- Program, którego launcher prosi o prawa i kończy się przed oknem, kończy start stanem `Failed` jak dziś, a pole się nie zmienia.

## Verification

**Commands:**
- `dotnet build MediaStation.slnx` -- expected: kod 0, bez nowych ostrzeżeń.
- `dotnet test --filter "Category!=Desktop"` -- expected: 0 błędów; całe wyjście w `%TEMP%\mediastation-briefs\2.10-dev-test-<k>.log`.
- W `web/`, po kolei: `npm ci`, `npm run contracts`, `npm run build:shell`, `npm run typecheck`, `npm test`, `npm run test:edge` -- expected: kod 0 w każdym kroku.
- `git diff --stat b826312594c4abbec355564e601d311474d56ba9 -- web/page/drivers web/page/runtime src/MediaStation.App/Hosts/Browser` -- expected: puste wyjście.
- `tools/run-gates.ps1 -Ref 2.10`, w tle, z limitem co najmniej 60 min -- expected: ostatnia linia `GATE PASS`.

**Manual checks (if no CLI):**
- Obejrzyj zrzuty z `npm run test:edge` w `artifacts/l3-settings/`: `<pl|en>-programs-loading-<1|1.5|3>.png`, `<pl|en>-programs-<1|1.5|3>.png`, `<pl|en>-programs-end-<1|1.5|3>.png`, `<pl|en>-program-choice-<1|1.5|3>.png` i nowy `<pl|en>-program-elevated-<1|1.5|3>.png`. Zdanie i ostrzeżenie są całe, ostre i nie zachodzą na inny element.

**Live (not-applicable: live checks off):**
- `not-applicable`, `live checks off`: na UM760 uruchom z kafelka program, którego pierwszy proces żyje, a okno należy do jego procesu potomnego z prawami administratora (program z manifestem `requireAdministrator` nie ruszy, a program, który po prośbie o prawa kończy pierwszy proces, daje `Failed` bez ostrzeżenia: DW-NEW-2.10-3); strona kafelka pokazuje ostrzeżenie, a log ma `warn programElevated` z `appId`.
- `not-applicable`, `live checks off`: naciśnij Home nad tym programem; Home nie działa, a zamknięcie programu wraca do MediaStation.
- `not-applicable`, `live checks off`: uruchom ponownie MediaStation; ostrzeżenie zostaje.
- `not-applicable`, `live checks off`: uruchom ten sam program bez praw administratora; ostrzeżenie znika.

Te cztery punkty są best-effort w akceptacji epiki na UM760.

**Zapis (2026-12-26, ALDER):**
- `git merge-base --is-ancestor b826312594c4abbec355564e601d311474d56ba9 HEAD` -- kod 0, commit `2bb601f3`.
- Przebieg 1 (niezacommitowany kod na `2bb601f3`), pod mutexem bramki, log `%TEMP%\mediastation-briefs\2.10-dev-test-1.log`:
  - `dotnet build MediaStation.slnx` -- kod 0.
  - `dotnet test --filter "Category!=Desktop"` -- kod 2, 3 czerwone z 7441: `OrchestratorElevatedTests.A_restart_of_the_tile_reads_the_new_program_again` (błąd w nowym teście), `CompositionRootStartupOrderTests.The_availability_port_is_built_from_the_search_of_the_hosts_and_wired_to_the_router` (stary wzorzec tekstu źródła), `HostSessionRaceTests.The_warn_entries_of_the_hosts_keep_their_names_and_the_two_start_failures_stay_apart` (lista nazw bez `programElevated`).
  - `npm ci`, `npm run contracts`, `npm run build:shell`, `npm run typecheck`, `npm test` (2742) -- kod 0.
  - `npm run test:edge` -- kod 1, 2 czerwone z 169: `shell-programs.edge.test.ts` „keeps the sentence over the list clear of the line of a failed save” w `pl` i `en` (nowy test wysyłał nieistniejący kod błędu).
- Przebieg 2, commit `9cc65a63`, pod mutexem bramki, log `%TEMP%\mediastation-briefs\2.10-dev-test-2.log`: `dotnet build MediaStation.slnx` -- kod 0 (tylko stare `NU1903`); `dotnet test --filter "Category!=Desktop"` -- kod 0, 7441/7441; `npm ci` -- kod 0; `npm run contracts` -- kod 0; `npm run build:shell` -- kod 0; `npm run typecheck` -- kod 0; `npm test` -- kod 0, 2742/2742; `npm run test:edge` -- kod 0, 169/169.
- `git diff --stat b826312594c4abbec355564e601d311474d56ba9 -- web/page/drivers web/page/runtime src/MediaStation.App/Hosts/Browser` -- kod 0, puste wyjście, commit `9cc65a63`.
- Zrzuty z przebiegu 2 obejrzane (`pl-programs-1`, `pl-programs-end-3`, `pl-program-choice-1.5`, `en-programs-loading-1.5`, `pl-program-elevated-1`, `en-program-elevated-3`): zdanie i ostrzeżenie są całe, ostre i nie zachodzą na inny element.
- Przebieg 3 (po łatkach z przeglądu), commit `2ffc8d3b`, pod mutexem bramki, log `%TEMP%\mediastation-briefs\2.10-dev-test-3.log`: `dotnet build MediaStation.slnx` -- kod 0; `dotnet test --filter "Category!=Desktop"` -- kod 0, 7445/7445; `npm ci`, `npm run contracts`, `npm run build:shell`, `npm run typecheck` -- kod 0; `npm test` -- kod 0, 2742/2742; `npm run test:edge` -- kod 0, 169/169.
- `tools/run-gates.ps1 -Ref 2.10` -- kod 0, `GATE PASS`, commit `2ffc8d3b`, log `%TEMP%\mediastation-briefs\2.10-dev-gate-1.log` (`CHECKS runs=14 failed=0 desktopExcluded=20 deferred=0`, `MAP covered=33 live-only=263 gap=0`). Ostatnia linia `GATE PASS`, czas kroków 2240 s.

## Auto Run Result

Status: built

Etap dev biletu 2.10, 2026-12-26, ran on ALDER (płyta B760 Pro RS/D4, model B760 Pro RS/D4, Windows 11 Home).

**Zmiana:** NativeAppHost czyta token procesu, do którego należy okno, i podaje `elevated` w `AppWindowAttached`. Orchestrator trzyma wartość w `tiles.<appId>.elevated`, a strona kafelka `native` pokazuje wtedy ostrzeżenie, także po restarcie. Nad listą programów stoi zawsze jedno zdanie o programie administratora.

**Pliki:**
- `src/MediaStation.App/Platform/System/ProcessElevation.cs` (nowy), `NativeMethods.txt` -- odczyt `TokenElevation`.
- `src/MediaStation.App/Hosts/ProcessAppHost.cs`, `HostSession.cs`, `Native/NativeAppHost.cs`, `Moonlight/MoonlightHost.cs`, `CompositionRoot.cs` -- jedno miejsce faktu okna, szew odczytu, `programElevated`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Elevated.cs` (nowy) i pliki `Orchestrator.*` -- zapis, gotowość, stare okno, cichy błąd.
- `src/MediaStation.Core/Config/*`, `Contracts/*`, `Strings/*` -- pole w pliku, w kontrakcie i dwa teksty.
- `web/shell/src/SettingsScreen.tsx`, `bridge.ts`, `tokens.css` -- zdanie nad listą i ostrzeżenie.
- `tests/MediaStation.Core.Tests/*`, `tests/MediaStation.App.Tests/*`, `web/shell/src/*.test.*`, `web/page/edge/*` -- testy i zrzuty.
- `architecture-mediastation.md` -- znaczniki `[zbudowane, ticket 2.10]` i granica wykrywania w AD-26; `deferred-work.md` -- DW-NEW-2.10-1.

**Przegląd (thorough, 4 soczewki, 22 znaleziska):**
- Łatki: 5 wpisów (medium 2: test zapisu zaraz po gotowości; test odczytu procesu System. Low 3: test powtórzonego faktu z tym samym oknem; test startu żywego programu; zdanie w AD-26 o następnym oknie).
- Odłożone: 1 (medium), DW-NEW-2.10-1: fakt z sondy po `ProcessExited`.
- Odrzucone, z powodem (pełne wiersze w Review Triage Log): ostrzeżenie „nieosiągalne” (bilet: taki start kończy się `Failed`); MediaStation z prawami administratora (nieobsługiwana konfiguracja, 2×); spóźniony błąd zapisu z poprzedniego uruchomienia (okno milisekund, 2×); odczyt pod `_gate` (tylko Moonlight, bez Win32); brak logu dla `null` (zmiana sygnatury szwu); zapis planu (Finalize go uzupełnia); `.page-status` w `CUT` (strażnik na przyszły styl); flaga starego okna (stan nieosiągalny); ostrość i `apps.json` w L3 (pokryte); znacznik AD-31 (mówi, co daje radę).

**Kolejny przegląd:** zalecany (dwie łatki medium). Niesprawdzone ryzyko: żaden test nie uruchamia z kafelka prawdziwego programu z prawami administratora. Nie wiadomo więc, czy Windows pozwala hostowi adoptować taki proces i czy jego okno daje odczyt `true`.

**Weryfikacja:** komendy, kody wyjścia i commity są w `## Verification`, „Zapis”. Ostatnia bramka: `GATE PASS` na `2ffc8d3b`. Zrzuty: `artifacts/l3-settings/<pl|en>-programs-loading-<1|1.5|3>.png`, `<pl|en>-programs-<skala>.png`, `<pl|en>-programs-end-<skala>.png`, `<pl|en>-program-choice-<skala>.png`, `<pl|en>-program-elevated-<skala>.png`. Punkty żywe: `not-applicable`, `live checks off`.

**Pozostałe ryzyka:** punkt UM760 z listy Live wymaga programu, który sam prosi o prawa po starcie; DW-NEW-2.10-1; program, który podnosi prawa po pierwszym oknie, jest wykryty dopiero przy następnym raporcie okna (AD-26).

## Independent review

2026-12-26 (auto), `bmad-review`, ran on ALDER (płyta B760 Pro RS/D4, model B760 Pro RS/D4, Windows 11 Home). Zakres: `b826312594c4abbec355564e601d311474d56ba9..f9059564`, bez tego planu. Soczewki: adversarial, edge-case-hunter (z planem jako `claims`), verification-gap. Structure i prose są tylko dla dokumentów.

**Wynik:** 30 znalezisk: 16 `patch`, 3 `defer` (dwa wpisy DW), 11 `reject`. Łatki są w commicie `3f98a1ed`.

**Obszar `also_consider`:**
- Pomiar tylko do odczytu na ALDER, z procesu bez praw administratora: 8 procesów sesji odmówiło otwarcia (błąd 5). Żaden z nich nie miał ścieżki `exe` w WMI, więc host ich nie adoptuje. To procesy systemu. Programu z prawami na tym samym koncie nie było, więc ten przypadek zostaje niezmierzony.
- Droga, która może dać `true`: proces uruchomiony z kafelka żyje, a okno należy do jego procesu potomnego z prawami. Wniosek jest z kodu. Sprawdza ją punkt żywy akceptacji na UM760.

**Triage:**

- Adversarial:
  - `[patch]` 1. Adopcja nie znajduje programu z prawami, bo WMI nie podaje ścieżki. — Kod zostaje: BUG-02 ticketu 2.11 wybiera brak adopcji procesu, którego nie da się odczytać. AD-26 ma teraz punkt „Granice wykrywania”.
  - `[reject]` 2. Obserwator wyjścia nie działa dla adoptowanego procesu z prawami. — Stan nieosiągalny: taki proces nie jest adoptowany (punkt 1), a ticket 2.11 to utrzymuje.
  - `[defer]` 3. Program uruchamia kopię z prawami i kończy pierwszy proces: brak ostrzeżenia. — DW-NEW-2.10-3.
  - `[reject]` 4. Błąd 740 (`ERROR_ELEVATION_REQUIRED`) nie daje osobnego powodu. — Bilet: taki start kończy się stanem `Failed` jak dziś, bez osobnego tekstu. Wpis błędu ma wyjątek z kodem.
  - `[defer]` 5. Stop programu z prawami mówi o końcu, choć program działa. — DW-NEW-2.10-2. Kod jest starszy niż 2.10.
  - `[reject]` 6. `TokenElevation` to nie poziom integralności. — AD-26 wybiera `TokenElevation`. MediaStation z prawami i wyłączony UAC to konfiguracje nieobsługiwane, a program `uiAccess` to rzadkie narzędzie dostępności.
  - `[patch]` 7. Spóźniony błąd zapisu ucisza następne uruchomienie. — Wcześniejszy triage odrzucił to jako „milisekundy”. Zablokowany plik daje błąd dopiero po co najmniej 400 ms (`MoveTries`, `MovePause`). Zapis należy teraz do swojego uruchomienia (`ElevatedRun`). Test `A_write_of_the_last_run_that_fails_late_does_not_silence_the_new_run` był czerwony bez poprawki.
  - `[reject]` 8. Po restarcie MediaStation adoptowany proces może dać `false` i skasować `true`. — Macierz planu mówi „jeden zapis przy różnicy” także dla adopcji. Wymaga dwóch okien o różnych prawach w jednym drzewie i procesu, który Windows pozwala otworzyć.
  - `[reject]` 9. Zmiana z `false` na `true` prawie nie ma wyzwalacza. — AD-26 już to mówi. Obserwator okien `native` jest poza biletem (Never).
  - `[reject]` 10. Fakt może dopisać `tiles.<id>` kafelka, który ktoś usunął ręcznie z pliku. — Wymaga ręcznej zmiany pliku w trakcie zapisu. Wpis nieznanego `appId` nie szkodzi (test `An_entry_of_an_unknown_tile_does_no_harm`), a identyfikator jest losowy.
  - `[reject]` 11. Log nie mówi, skąd jest wartość, ani nie zapisuje `null`. — Wymaga nowego typu wyniku szwu. Do akceptacji wystarcza `programElevated` i pole w `preferences.json`.
  - `[patch]` 12. Żaden test nie używa prawdziwego programu z prawami. — Test bez osoby nie podniesie praw. Punkt żywy planu mówi teraz, jaki program da się tak sprawdzić, a jaki da `Failed`.
  - `[patch]` 13. Komentarz `PostWindow` nie mówi o `_gate`. — Komentarz poprawiony.
  - `[patch]` 14. Nieaktualny `cref` w `NativeAppHost`. — Poprawiony.
- Edge-Case Hunter:
  - `[reject]` 1. Wyłączony UAC albo MediaStation z prawami daje fałszywe ostrzeżenia. — Jak adversarial 6.
  - `[reject]` 2. Program `uiAccess` czyta się jako `false`. — Jak adversarial 6.
  - `[patch]` 3. Program z prawami, który już działa, nie jest adoptowany. — Jak adversarial 1.
  - `[reject]` 4. `WaitForExitAsync` rzuca wyjątek dla adoptowanego procesu z prawami. — Jak adversarial 2.
  - `[defer]` 5. Program pokazuje zwykłe okno, uruchamia kopię z prawami i kończy pierwszy proces. — DW-NEW-2.10-3.
  - `[patch]` 6. Błąd zapisu uruchomienia A przychodzi w uruchomieniu B. — Jak adversarial 7.
  - `[reject]` 7. `setProgram` w czasie, gdy sonda szuka starego `exe`. — Granica przyjęta w planie. Sonda idzie tylko przy starcie MediaStation i po odkryciu kafelka, a następny start poprawia wartość.
  - `[patch]` 8. Plan mówi, że zapisana wartość trzyma ostrzeżenie, a następny start może ją skasować. — Plan i AD-26 mówią teraz „do następnego startu z kafelka”.
  - `[patch]` 9. Uzasadnienie „milisekundy” w triage jest błędne. — Jak adversarial 7.
  - `[patch]` 10. Na liście programów może stać też „Nie udało się zamknąć aplikacji …”. — Bez poprawki długa nazwa zachodzi na zdanie w `pl` (test Edge był czerwony). `.settings-status` obok zdania ma teraz najwyżej 820 px i skraca koniec tekstu.
- Verification Gap:
  - `[patch]` 1. Adopcja i odczyt są sprawdzone tylko na zaślepkach. — Jak adversarial 12.
  - `[patch]` 2. Brak testu faktu, którego Orchestrator nie przyjmuje. — Testy `A_fact_of_another_process_changes_nothing`, `A_fact_after_a_failed_start_changes_nothing`, `A_fact_during_the_stop_changes_nothing`.
  - `[patch]` 3. Reguła starego okna nie ma testu w stanach `Starting` i po limicie czasu. — Test `The_first_window_of_the_old_program_after_the_change_does_not_set_the_value`.
  - `[patch]` 4. Brak testu dwóch raportów naraz z różnym odczytem. — Test `A_slow_report_that_read_false_does_not_take_back_the_value_of_a_faster_one`.
  - `[patch]` 5. Brak testu faktu przy nieudanym usunięciu kafelka. — Test `A_fact_during_a_failed_removal_of_the_tile_is_written`.
  - `[patch]` 6. Ostrzeżenie kafelka z `apps.json` nie ma testu w Shell. — Asercja dla `plex` w `SettingsScreen.test.tsx`.

**Weryfikacja (ALDER):**
- Czerwone przed poprawką: `A_write_of_the_last_run_that_fails_late_does_not_silence_the_new_run` (oba przypadki; log `2.10-review-focused-red.log`) i `shell-programs.edge.test.ts` „keeps the sentence over the list clear of the line of a failed close with a long name, in pl” (log `2.10-review-edge-without.log`; przypadek `en` przechodzi też bez reguły). Pierwsza wersja testu Edge była czerwona z błędu w samym teście. Pozostałe nowe testy bronią reguł, które już działały, więc od razu były zielone.
- `verify` biletu, commit `3f98a1ed`, pod mutexem bramki, log `%TEMP%\mediastation-briefs\2.10-review-test-1.log`: `dotnet build MediaStation.slnx` -- kod 0; `dotnet test --filter "Category!=Desktop"` -- kod 0, 7455/7455; `npm ci`, `npm run contracts`, `npm run build:shell`, `npm run typecheck` -- kod 0; `npm test` -- kod 0, 2742/2742; `npm run test:edge` -- kod 0, 171/171.
- Self-test bramki, commit `3f98a1ed`: Windows PowerShell 5.1 i pwsh 7 -- kod 0, `SELFTEST PASS (55 cases)` w obu.
- `tools/run-gates.ps1 -Ref 2.10`, commit `3f98a1ed`, log `%TEMP%\mediastation-briefs\2.10-review-gate-1.log` -- kod 0, `GATE PASS` (`DOTNET passed=7455 failed=0 skipped=0 desktopExcluded=110`, `CHECKS runs=14 failed=0 desktopExcluded=20 deferred=0`, `MAP covered=33 live-only=263 gap=0`). Ostatnia linia `GATE PASS`, czas kroków 2241 s.
- `git diff --stat b826312594c4abbec355564e601d311474d56ba9 -- web/page/drivers web/page/runtime src/MediaStation.App/Hosts/Browser` -- puste wyjście.
- Nowe zrzuty: `artifacts/l3-settings/<pl|en>-programs-close-failed-<1|1.5|3>.png`; obejrzany `pl` przy skali 1: zdanie jest całe, a linia błędu skraca się na końcu.
- Punkty żywe: `not-applicable`, `live checks off`.
- Po bramce zmienił się tylko ten plan.
