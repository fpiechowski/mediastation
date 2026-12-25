---
title: 'Użytkownik zmienia język i start z Windows w sekcji Ogólne'
type: feature
ticket: '8'
created: '2026-12-24'
status: built
baseline_revision: 'd149ef6a6645f767f7e00eff8e5a81fd8f5a81a0'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/mockups/key-wizard.html
warnings: []
deferred:
  - summary: >-
      DW-NEW-1.8-1: ponowne uruchomienie tools/install.ps1 włącza wyłączony start z Windows.
    evidence: |-
      Skrypt rejestruje zadanie MediaStation od nowa (Register-ScheduledTask -Force) z włączonym wyzwalaczem „at logon”. Wpis DW-NEW-1.8-1 w deferred-work.md.
    location: >-
      tools/install.ps1:157
    severity: medium
---

<intent-contract>

## Intent

**Traces:** E01-REQ-11, E01-REQ-13, E01-REQ-18, OKR-1, INV-1, INV-2, INV-8

**Problem:** Użytkownik nie może zmienić pilotem języka ani startu z Windows. Klawiatura ekranowa ma napisy tylko po polsku, a zegar zawsze ma 24 godziny.

**Approach:** Sekcja Ogólne dostaje wiersz „Język” z dialogiem i przełącznik „Uruchamiaj razem z Windows”. Język idzie do `preferences.json`, do Shella i do klawiatury ekranowej. Start z Windows to tylko stan wyzwalacza zadania `MediaStation`, czytany z zadania po każdej zmianie.

## Boundaries & Constraints

**Always:**
- INV-1: zmiana działa od razu, bez restartu MediaStation i bez widoku pulpitu.
- INV-2: dialog wyboru, przełącznik i wiersz nieaktywny to komponenty, których kreator użyje bez zmian. Nie znają one ekranu ustawień.
- INV-8: każda funkcja działa samym pilotem: strzałki, OK, Wstecz, Home.
- E01-REQ-11: jedyną wartością startu z Windows jest `Enabled` wyzwalacza „at logon” zadania. Nie ma jej w `preferences.json` ani w innym pliku.
- E01-REQ-11: „Zapisano” jest tylko wtedy, gdy stan odczytany z zadania po zmianie jest równy prośbie.
- E01-REQ-18: jedno przyjęte `changeSetting` daje dokładnie jeden `settingResult`.
- E01-REQ-13: teksty zmieniają się dopiero po komunikacie `settings`, a nie w chwili wyboru.
- Zmiana wyzwalacza zostawia akcję zadania, `--supervise`, konto i pozostałe ustawienia zadania bez zmian.
- Core nie czyta plików, kultury Windows ani harmonogramu. Robi to App.
- Każdy nowy tekst jest w `strings.pl.json` i `strings.en.json`.
- Testy zadania używają tylko sztucznej usługi harmonogramu. Testy .NET biegną z filtrem `Category!=Desktop` i nie pokazują okna.

**Never:**
- Teksty starych ekranów: powitanie, stan kafelka, przycisk aktualizacji i ekran błędu konfiguracji (epic-wersja-angielska).
- Instalator, `tools/install.ps1`, `--register`, `--launch` i kreator.
- Pilot, wersja, Moonlight w ustawieniach i pole `siteAddress`.
- Zamykanie menu aplikacji myszą, teksty Windows po angielsku i DW-594 (Initiative Lead).
- Odczyt prawdziwego zadania `MediaStation` w teście albo jego zmiana. Tworzenie zadania, gdy go nie ma.
- Drugi zapis, który cofa pierwszy. Wartość startu z Windows zapamiętana obok zadania.
- Live check, aplikacja, Edge z oknem, Moonlight i konto Netflix.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E01-REQ-11, INV-8 | Sekcja Ogólne | OK na „Ogólne” | Wiersze: „Język”, „Imię w powitaniu”, „Uruchamiaj razem z Windows”. Góra i Dół idą po jednym i stają na krańcach. Wiersz jest zapamiętany do zamknięcia ustawień | brak |
| E01-REQ-11 | Dialog języka | OK (`press`) na „Język” | Opcje „Jak w Windows (<język Windows>)”, „Polski”, „English”. Fokus stoi na obecnym wyborze, który ma znak `check` | Wstecz zamyka bez zmiany. Home zamyka ustawienia |
| E01-REQ-13, INV-1, OKR-1 | Wybór języka | OK na „English” | `changeSetting{setLanguage, en}`, jeden zapis, `SetLanguage{en}`, `settings{language: en}`, `settingResult{ok: true}`. Ustawienia zostają otwarte, teksty i „Saved” są po angielsku | brak |
| E01-REQ-11 | Ten sam język | OK na obecnym wyborze | Dialog się zamyka, bez Intentu | `setLanguage` z obecną wartością w Core, bez trwającego zapisu języka: `ok: true` bez zapisu |
| E01-REQ-13 | Wybór bez zmiany tekstów | `auto` na polskim Windows, potem „Polski” | Zapis i nowe `settings` z wyborem `pl`. Bez `SetLanguage` | brak |
| E01-REQ-13 | `auto` | Windows `pl-PL`; Windows `en-US`; Windows `de-DE` | `pl`; `en`; `en`. Nawias pokazuje język, którego użyje `auto` | Brak nazwy kultury: `en` |
| E01-REQ-18 | Nieudany zapis języka | `PreferencesWriteFailed` | `settingResult{ok: false}`, stara wartość, stare teksty, „Nie udało się zapisać. Spróbuj jeszcze raz.” | Następny wybór robi nowy zapis |
| E01-REQ-18 | Zmiana trwa | OK na wierszu, którego zmiana czeka na wynik | Wiersz pokazuje wartość, która czeka. OK nic nie robi | brak |
| E01-REQ-13 | Klawiatura ekranowa | Start; `SetLanguage{en}` | Napisy w języku ze startu. Potem „Done”, „Delete”, „Space” i wskazówka po angielsku. Litery, układ i rozmiar bez zmian | Ekran błędu konfiguracji: bez `SetLanguage`, napisy polskie |
| E01-REQ-13 | Zegar | Wzór czasu `HH:mm`, `H:mm`, `HH 'h' mm`; `h:mm tt` | 24 godziny: „21:05”; 12 godzin: „9:05 PM”. Tak samo w `pl` i `en` | Wzór bez `H` i bez `h`, brak `settings`: 24 godziny |
| E01-REQ-13 | Północ i południe w 12 h | 00:05 i 12:05 | „12:05 AM” i „12:05 PM” | brak |
| E01-REQ-13, INV-1 | Zmiana formatu w Windows | Sygnał zmiany ustawień regionalnych | Nowe `settings` z nowym formatem, zegar zmienia się bez restartu | Ten sam format: bez `settings` |
| E01-REQ-11 | Stan przed odczytem | `settings` przed pierwszym `AutostartRead` | Wiersz bez wartości, OK nic nie robi | brak |
| E01-REQ-11, INV-1 | Wyłączenie | OK na przełączniku „Włączone” | `SetAutostart{false}`, wyzwalacz ma `Enabled = false`, odczyt, `settings`, `settingResult{ok: true}`, „Wyłączone”, „Zapisano” | brak |
| E01-REQ-11 | Włączenie | OK na przełączniku „Wyłączone” | Jak wyżej, z `Enabled = true` | brak |
| E01-REQ-11 | Zadanie ma już tę wartość | `SetAutostart{true}` przy włączonym wyzwalaczu | Bez zapisu zadania, odczyt i `ok: true` | brak |
| E01-REQ-11 | Kilka wyzwalaczy „at logon” | Jeden włączony, jeden wyłączony | Stan „Włączone”. Zmiana ustawia każdy z nich. Wyzwalacz innego typu się nie zmienia | brak |
| E01-REQ-11 | Brak zadania | Brak `install.json`; brak zadania; zadanie bez wyzwalacza „at logon”; całe zadanie wyłączone | „Wyłączone” i powód w drugiej linii. Wiersz nieaktywny bierze fokus, OK nic nie robi | Zadanie zniknęło po starcie: `settingResult{ok: false}`, powód, bez „Zapisano” |
| E01-REQ-11 | Zadania nie da się odczytać | Wyjątek usługi przy odczycie | „Nieznane” i powód, wiersz nieaktywny | brak |
| E01-REQ-11, E01-REQ-18 | Zadania nie da się zmienić | Odmowa dostępu albo odczyt po zmianie różny od prośby | Stan z zadania i powód, `settingResult{ok: false}`, błąd w nagłówku, bez „Zapisano” | Wiersz jest aktywny. Udana próba usuwa powód |
| E01-REQ-11 | Przepięcie przy aktualizacji | `Repoint` przy `Enabled = false` i przy `Enabled = true` | Nowa akcja, wyzwalacz bez zmian | Zadanie z inną liczbą akcji: wyjątek, bez zapisu |
| E01-REQ-18 | Ustawienia zamknięte | Home w czasie zmiany, potem wynik | Bez linii, także po ponownym otwarciu. Wartość jest z pliku albo z zadania | brak |
| E01-REQ-11, INV-8 | Klik | Lewy klik na wierszu i na opcji dialogu | To samo co OK | Klik poza dialogiem: nic |

</intent-contract>

## Code Map

**Core**
- `src/MediaStation.Core/Contracts/ShellSettings.cs` -- `ShellSettings(Rev, Language, Tiles, UserName)` z własnym `ToString()`; unia `SettingChange`; `SettingErrorCode`. `SettingsLanguage` to język po rozstrzygnięciu.
- `src/MediaStation.Core/Config/Preferences.cs`, `SettingsReducer.cs` -- `UiLanguage {Auto, Pl, En}`; unia `PreferenceChange`; `Initialize` pokazuje, jak zapisać język w JSON. `PreferencesReader.cs` już czyta `language`.
- `src/MediaStation.Core/Config/LanguageRule.cs` -- reguła `auto` jest gotowa od 1.5. Nie zmieniaj jej.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Settings.cs` -- `OnChangeSetting`, `Write`, `Answer`, `OnSettingWriteFailed`, `SettingsState()`. `OnSetTileOrder` to wzór reguły „ta sama wartość, żaden zapis nie trwa”.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Preferences.cs` -- `languageChanged` porównuje dziś tylko język po rozstrzygnięciu.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Startup.cs` -- `OnOrchestratorStarted` zwraca `Settings`, a przy błędach konfiguracji kończy wcześniej.
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs`, `Orchestrator.Stop.cs`, `Orchestrator.Failures.cs` -- konstruktor z `windowsLanguage`, `Handle`, `OnCommandCompleted`, łańcuch `OnCommandFailed`.
- `src/MediaStation.Core/Contracts/Messages.cs` (`ErrorCode`), `MessageTypes.cs` (rejestr `All`), `OskCommands.cs` (wzór: `FocusOskDone`), `src/MediaStation.Core/Ports/Ports.cs` (`IOskPort`).
- `src/MediaStation.Core/Strings/strings.pl.json`, `strings.en.json` -- czyta je dziś tylko `web/scripts/strings.mjs`, który pilnuje tych samych kluczy i parametrów. Nie ma ich jeszcze w zasobach `MediaStation.Core.csproj`.

**App**
- `src/MediaStation.App/Platform/System/ScheduledTaskAction.cs` -- `Repoint` czyta definicję, zmienia jedną akcję i zapisuje z `TaskUpdate` oraz `TaskLogonInteractiveToken`. Wyzwalacz zostaje. Test tego nie sprawdza, bo nie ma miejsca na sztuczną usługę. Wołają go `SupervisorHandoffPlatform.RepointTask` i rollback w `SupervisorRun`.
- `src/MediaStation.App/Orchestrator/CommandRouter.cs` -- opcjonalne porty w konstruktorze; komenda bez portu to `commandWithoutPort`.
- `src/MediaStation.App/CompositionRoot.cs` -- `_install?.TaskName`, budowa portów, `TeardownSequence`. `src/MediaStation.App/Hosts/HostSelection.cs` -- przekazuje `CurrentUICulture.Name`.
- `src/MediaStation.App/Config/PreferencesStore.cs` -- wzór portu z jedną kolejką, własnym wątkiem i końcem do 5 s.
- `src/MediaStation.App/Platform/Window/SystemEventsDisplayChangeSource.cs`, `IDisplayChangeSource.cs` -- wzór źródła zdarzeń z `SystemEvents` i jego testu.
- `src/MediaStation.App/Shell/OskWindow.xaml` (wskazówka), `OskWindow.xaml.cs` (`KeyVisual.LabelOf`: „Usuń”, „Spacja”, „Gotowe”; napis powstaje raz, z klawiszem) i `src/MediaStation.App/Platform/Window/WindowOskPort.cs` (FIFO, wzór: `FocusDoneItem`), `WindowlessOskPort.cs`.
- Bez zmian: `src/MediaStation.App/Shell/OskPanelModel.cs`. Model nie zna napisów klawiszy specjalnych.

**Shell**
- `web/shell/src/settingsNav.ts` -- `dialog` jest dziś tylko dla ukrycia kafelka; sekcja `general` ma jeden wiersz bez stanu; `send()`, `pending`, `waitingHidden`, `closeSettings`, `SettingsTarget`.
- `web/shell/src/SettingsScreen.tsx`, `SettingRow.tsx`, `Dialog.tsx`, `Switch.tsx`, `layout.ts`, `tokens.css` -- wiersz imienia ma dziś indeks 0, a będzie miał 1. `SettingRow` nie ma stanu nieaktywnego.
- `web/shell/src/headerInfo.ts` -- `formatClock(date)` zawsze daje 24 godziny. Używają go `Header.tsx` i `SettingsScreen.tsx`.
- `web/shell/src/bridge.ts` -- `isSettings`, `LANGUAGES`, `ERROR_CODES` (spis każdego kodu). `App.tsx`, `Placeholder.tsx` -- droga wartości do `Header`.

**Testy, które się zmieniają**
- `tests/MediaStation.Core.Tests/PolishLiteralGuardTests.cs` -- `Allowed` ma dwa teksty klawiatury. Test jest czerwony także przy zbędnym wyjątku.
- `tests/MediaStation.Core.Tests/OskWindowSourceTests.cs` -- sprawdza dziś tekst wskazówki w XAML.
- `tests/MediaStation.Core.Tests/CoreMessageContractTests.cs`, `CommandRouterTests.cs`, `LogOskPort.cs`; `web/page/edge/shell-settings.edge.test.ts` (kształt `settings`, etykiety sekcji Ogólne, droga pilotem do imienia: jeden Dół więcej).
- Bez zmian zostają: `tests/fixtures/osk-panel-before-1.7.json` i `tests/fixtures/home-before-1.5/`.

## Tasks & Acceptance

**Execution:**

*A. Dowód sprzed zmiany*
- [x] `src/MediaStation.App/Platform/System/ScheduledTaskAction.cs`, `tests/MediaStation.App.Tests/ScheduledTaskActionTests.cs` (nowy) -- dodaj wewnętrzne wejście ze sztuczną usługą, bez zmiany reguły `Repoint`; test przepięcia przy wyłączonym i włączonym wyzwalaczu, z trybem zapisu i kontem -- wiersz „Przepięcie”.

*B. Kontrakty i słowniki*
- [x] `src/MediaStation.Core/Strings/strings.pl.json`, `strings.en.json` -- teksty z Design Notes.
- [x] `src/MediaStation.Core/MediaStation.Core.csproj`, `src/MediaStation.Core/Strings/UiStrings.cs` (nowy) -- oba słowniki jako zasób osadzony; odczyt po języku i kluczu; stałe tylko dla kluczy, których używa C# -- AD-26 „Teksty”.
- [x] `src/MediaStation.Core/Contracts/ShellSettings.cs`, `Messages.cs`, `OskCommands.cs`, `AutostartMessages.cs` (nowy), `MessageTypes.cs` -- kształty z Design Notes -- AD-25, AD-26.
- [x] `tests/MediaStation.Core.Tests/UiStringsTests.cs` (nowy), `CoreMessageContractTests.cs` -- każda stała ma tekst w obu językach; koperty; każdy rekord w rejestrze -- L0.

*C. Core*
- [x] `src/MediaStation.Core/Config/Preferences.cs`, `SettingsReducer.cs` -- zmiana języka rusza tylko pole `language` -- AD-24.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Autostart.cs` (nowy), `Orchestrator.cs`, `Orchestrator.Settings.cs`, `Orchestrator.Preferences.cs`, `Orchestrator.Startup.cs`, `Orchestrator.Stop.cs`, `Orchestrator.Failures.cs` -- język, start z Windows i format zegara według Design Notes -- E01-REQ-11, E01-REQ-13, E01-REQ-18.
- [x] `tests/MediaStation.Core.Tests/OrchestratorGeneralSettingsTests.cs` (nowy), `SettingsOnDiskTests.cs` -- każdy wiersz matrycy, który dotyczy Orchestratora i zapisu; nieznane pola zostają w pliku -- L0.

*D. App*
- [x] `src/MediaStation.App/Platform/System/ScheduledTaskTrigger.cs` (nowy) -- odczyt i zmiana wyzwalaczy typu 9 przez tę samą usługę COM co `ScheduledTaskAction`; wspólne otwarcie usługi w jednym miejscu -- AD-32.
- [x] `src/MediaStation.Core/Ports/Ports.cs`, `src/MediaStation.App/Platform/System/AutostartPort.cs` (nowy) -- `IAutostartPort`: jedna kolejka i jeden wątek; odczyt przed i po zmianie; wyjątek nie wychodzi z portu -- AD-4.
- [x] `src/MediaStation.App/Platform/System/WindowsClockFormat.cs`, `SystemEventsRegionSource.cs` (nowe) -- czysta reguła ze wzoru czasu; źródło z `UserPreferenceChanged` kategorii `Locale`, które przed odczytem czyści pamięć kultury -- E01-REQ-13.
- [x] `src/MediaStation.App/Orchestrator/CommandRouter.cs`, `src/MediaStation.App/Hosts/HostSelection.cs`, `src/MediaStation.App/CompositionRoot.cs` -- droga trzech nowych komend, format na starcie, źródło i port w `TeardownSequence`.
- [x] `src/MediaStation.App/Platform/Window/WindowOskPort.cs`, `WindowlessOskPort.cs`, `src/MediaStation.App/Shell/OskWindow.xaml`, `OskWindow.xaml.cs`, `tests/MediaStation.Core.Tests/LogOskPort.cs` -- `SetLanguage` w FIFO okna; napisy i wskazówka z `UiStrings`, zmieniane w miejscu -- AD-9.
- [x] `tests/MediaStation.App.Tests/ScheduledTaskTriggerTests.cs`, `AutostartPortTests.cs`, `WindowsClockFormatTests.cs`, `SystemEventsRegionSourceTests.cs` (nowe), `MediaStation.App.Tests.csproj` -- wiersze matrycy o zadaniu i zegarze, na sztucznej usłudze; linki do nowych plików App -- L1.
- [x] `tests/MediaStation.Core.Tests/WindowOskPortTests.cs`, `CommandRouterTests.cs`, `OskWindowSourceTests.cs`, `PolishLiteralGuardTests.cs`, `tests/MediaStation.App.Tests/OskPanelImageTests.cs` -- kolejność w FIFO; brak wyjątków dla tekstów klawiatury; obraz panelu po angielsku.

*E. Shell*
- [x] `web/shell/src/settingsNav.ts`, `focus.ts` -- trzy wiersze sekcji Ogólne; dialog o dwóch rodzajach; wartości, które czekają; cele kliku -- E01-REQ-11, E01-REQ-18.
- [x] `web/shell/src/Dialog.tsx`, `SettingRow.tsx`, `SettingsScreen.tsx`, `tokens.css` -- wspólna rama dialogu i lista opcji z `check`; wiersz nieaktywny według `setting-row-disabled`; nowe wiersze; indeks wiersza imienia -- DESIGN, INV-2.
- [x] `web/shell/src/headerInfo.ts`, `Header.tsx`, `Placeholder.tsx`, `App.tsx`, `bridge.ts` -- zegar z formatem; strażnicy nowych pól -- E01-REQ-13.
- [x] `web/shell/src/settingsNav.test.ts`, `focus.test.ts`, `SettingsScreen.test.tsx`, `headerInfo.test.ts`, `Header.test.tsx`, `bridge.test.ts` -- wiersze matrycy, które dotyczą Shella, w obu językach.
- [x] `web/page/edge/shell-settings.edge.test.ts` -- nowy kształt `settings`; strony `general`, `language` i `autostart-missing` w teście zrzutów; przypadki z kryteriów niżej -- L3.

*F. Dokumenty*
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`, `.memlog.md` -- znaczniki i poprawki z Design Notes; wpis `event` -- „Zmiana AD w budowie”.

**Acceptance Criteria:**
- E01-REQ-11, E01-REQ-13, INV-8: WHEN test L3 przejdzie samymi Actions z pilota do opcji „English” i dostanie `settings` po angielsku, Shell shall pokazać tytuł, sekcje i wiersze po angielsku, z otwartymi ustawieniami i fokusem na wierszu „Language”.
- E01-REQ-13: WHEN test L3 da `settings` z formatem 12 godzin w języku `pl`, Shell shall pokazać zegar z „AM” albo „PM” na ekranie głównym i w ustawieniach, bez elementu poza ekranem.
- E01-REQ-11, OKR-1, INV-1: WHEN zmiana języka albo startu z Windows się uda, MediaStation shall pokazać nową wartość w tym samym procesie, bez komendy końca procesu i bez zmiany okna na wierzchu.
- E01-REQ-11: WHEN MediaStation wystartuje bez błędów konfiguracji, MediaStation shall odczytać stan zadania raz i wysłać go w `settings`.
- E01-REQ-11: WHERE MediaStation działa bez `install.json`, MediaStation shall nie wywołać usługi harmonogramu.
- E01-REQ-11: IF usługa harmonogramu nie odpowiada, THEN ekran główny, ustawienia i język shall działać dalej.
- E01-REQ-13: WHEN biegnie `dotnet test` z filtrem `Category!=Desktop`, test shall zapisać `artifacts/osk-panel/name-row-en-1x.png` z napisami „Delete”, „Space” i „Done”, z których żaden nie wychodzi poza swój klawisz.
- E01-REQ-11, E01-REQ-13: WHEN biegnie `npm run test:edge`, test shall zapisać zrzuty nowych stron w `pl` i `en` przy `deviceScaleFactor` 1, 1,5 i 3.

## Implementation Notes

Etap dev na ALDER (płyta `B760 Pro RS/D4`), 2026-12-25.

- Napisy C#: `UiStrings` czyta oba słowniki jako zasób osadzony. Element `EmbeddedResource` ma `WithCulture="false"`: bez tego MSBuild bierze `strings.pl.json` za zasób satelicki kultury `pl`.
- Komendy ze startu (`SetLanguage`, `ReadAutostart`) mają `cmdId` 0: żadna odpowiedź nie jest do nich dopasowana, więc numery pozostałych komend się nie zmieniają.
- Testy pętli i routera dostają `SilentAutostartPort`: bez portu start dawałby `commandWithoutPort`.
- `SystemEventsRegionSourceTests` wywołuje zdarzenie `SystemEvents` przez refleksję (`WM_SETTINGCHANGE`, `intl`). Test nie otwiera okna; `DesktopTraitGuardTests` ma dla niego wyjątek z datą.
- Tekst PL powodu `taskUnavailable` jest krótszy niż w pierwszej wersji Design Notes (bez „w Windows”): pełny nie mieścił się w drugiej linii przy 1280×720 (test L3 2026-12-25). Wysokość wiersza z DESIGN zostaje (2026-12-25, auto).
- Audyt matrycy dodał dwie asercje w `OrchestratorGeneralSettingsTests`: zmiana nie daje innych komend, a udana próba usuwa powód.
- Plik architektury ma w drzewie roboczym LF (`git ls-files --eol`: `i/lf w/-text`), więc skrypt, który zakłada CRLF, psuje tam cały plik.

Weryfikacja etapu dev na ALDER, kod z commitu `36400173` (2026-12-25, auto):

| Komenda | Wynik | Wyjście |
| --- | --- | --- |
| `git merge-base --is-ancestor c76c73c5 HEAD` | kod 0 | brak |
| `dotnet build MediaStation.slnx` | kod 0, 18 ostrzeżeń, żadne z nowych plików ani linii | `1.8-dev-build.log` |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` | kod 0, 6866/6866 | `1.8-dev-test-12.log` |
| `npm run contracts`, `typecheck`, `build:shell` (w `web/`) | kod 0 | `1.8-dev-test-9.log`, `1.8-dev-test-10.log` |
| `npm test` | kod 0, 2619/2619 | `1.8-dev-test-10.log` |
| `npm run test:edge` | kod 0, 143/143 | `1.8-dev-test-11.log` |
| `git diff --exit-code c76c73c5 -- <fixtury i tools/install.ps1>` | kod 0 | brak |

Logi leżą w `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/`. Czerwone po drodze, wszystkie naprawione: testy Core po zmianie numerów komend (logi 2 i 3), `A_missing_task_is_the_exception_of_the_scheduler` (log 5: błąd przygotowania testu), powód PL ucięty w wierszu (log 8), asercja odstępu bez skali ekranu (log 10).

Zrzuty `general`, `language`, `autostart-missing` i `artifacts/osk-panel/name-row-en-1x.png` obejrzane: kolejność wierszy, `check` przy obecnym wyborze, jeden fokus, powód w drugiej linii, bez uciętych tekstów. Audyt matrycy: każdy wiersz ma test, który przeszedł.

## Plan Change Log

## Review Triage Log

### 2026-12-25 — Review pass
- verdicts: 29 findings — high 0, medium 8, low 17, false 4, maybe-false 0
- findings:
  - `[low]` `[reject]` blind: stan startu z Windows czytany tylko na starcie i po zmianie; po błędzie odczytu wiersz jest nieaktywny do restartu — prawda, ale rzadkie (usługa harmonogramu właśnie uruchomiła aplikację), a naprawa to nowy Intent i nowa komenda.
  - `[medium]` `[defer]` blind: tools/install.ps1 włącza wyłączony wyzwalacz — ticket wyklucza instalator (Notes: instalator i kreator później); DW-NEW-1.8-1.
  - `[low]` `[patch]` blind: usługa harmonogramu bez limitu czasu, a nazwa testu obiecuje więcej, niż test sprawdza — test dostał nazwę `..._holds_the_port_and_not_the_caller` i asercje dla drugiej komendy; limitu czasu nie dodano (zawieszenie COM jest rzadkie, limit to drugi wątek).
  - `[low]` `[reject]` blind: „Spróbuj jeszcze raz” obok nieaktywnego wiersza — tylko gdy zadanie zniknie w czasie działania; powód stoi w wierszu; nowy tekst to nowy stan.
  - `[low]` `[patch]` blind: `Reread` może czytać wartość z pamięci, a format nie ma testu — część o pamięci obalona (żaden kod nie ustawia kultury wątku; nowy test `Reread`); komentarz klasy źródła mówił o złym wątku i jest poprawiony.
  - `[low]` `[reject]` blind: zmiana formatu między odczytem na starcie a subskrypcją ginie — okno to sekundy startu; naprawa dodaje strażnika stanu, którego nie pokazano.
  - `[low]` `[reject]` blind: port może nie odpowiedzieć po wyjątku i mało loguje — nie ma ścieżki, która rzuca po `ReadState` i `Set` (oba łapią wyjątki); log `autostartRead` pokazuje stan.
  - `[low]` `[reject]` blind: brak próby na prawdziwym harmonogramie — fakty o `GetTask` z ALDER są w planie; `Repoint` rejestruje tak samo w produkcji; prawdziwe zadanie sprawdzi akceptacja epiki na UM760.
  - `[low]` `[patch]` blind: architektura mówi o 4 wyjątkach strażnika Desktop, a jest 5 — poprawione; część o „SystemEvents” obalona: to nazwa komponentu, do którego należy `AutostartPort`.
  - `[false]` `[reject]` blind: zegar 12 h nie idzie za wzorem Windows poza 12/24 — ticket prosi o „format 12 albo 24 godzin”, a plan ustala `h:mm AM/PM`.
  - `[low]` `[reject]` edge: brak limitu czasu harmonogramu — jak wyżej (rzadkie, drugi wątek).
  - `[low]` `[reject]` edge: przejściowy błąd odczytu na starcie zostawia wiersz nieaktywny — jak pierwsza pozycja.
  - `[low]` `[reject]` edge: zmiana formatu przed subskrypcją — jak pozycja blind.
  - `[medium]` `[patch]` gap: `HostSelection` może zgubić format zegara bez czerwonego testu — test w `HostSelectionTests`.
  - `[medium]` `[patch]` gap: nic nie sprawdza startu źródła regionu — test okablowania w `CompositionRootStartupOrderTests`.
  - `[medium]` `[patch]` gap: żaden test nie biegnie ścieżką `Reread` — test w `WindowsClockFormatTests`.
  - `[medium]` `[patch]` gap: drugi wybór języka w czasie zapisu bez testu — test w `OrchestratorGeneralSettingsTests`.
  - `[medium]` `[patch]` gap: żaden test nie klika nowych wierszy ani opcji — przypadek L3 z kliknięciami.
  - `[low]` `[reject]` intent: nieaktualny stan startu z Windows — jak pierwsza pozycja.
  - `[false]` `[reject]` intent: w czasie zmiany wiersz pokazuje wartość z prośby — tak chce wiersz matrycy „Zmiana trwa”.
  - `[low]` `[reject]` intent: harmonogram, który nie odpowiada — jak pozycja o limicie czasu.
  - `[false]` `[reject]` intent: po odmowie „prawdziwy stan” zamiast „poprzedniej wartości” — E01-REQ-11 i matryca wymagają stanu z zadania („Nieznane” przy błędzie odczytu).
  - `[medium]` `[defer]` intent: instalacja włącza start z Windows — DW-NEW-1.8-1.
  - `[false]` `[reject]` intent: ekran błędu konfiguracji bez `SetLanguage` — tak mówi matryca; teksty tego ekranu są po polsku do epic-wersja-angielska.
  - `[low]` `[reject]` intent: prawdziwe zadanie bez testu — jak pozycja blind; live `not-applicable`.
  - `[medium]` `[patch]` intent: `Current()` i `Reread()` bez testu — test `Reread` (razem z pozycją gap).
  - `[low]` `[reject]` intent: brak testu od Shella do klawiatury w jednym biegu — poziomy testów repo nie mają takiego zestawu.
  - `[low]` `[reject]` intent: port i Orchestrator nie są połączone w jednym teście — łączą je te same typy kontraktu, obie strony mają testy.
  - `[low]` `[patch]` intent: okablowanie sprawdzone tylko tekstem źródła — test źródła regionu (razem z pozycją gap); tekst źródła to sposób repo na okablowanie.

## Design Notes

Wszystkie decyzje niżej: 2026-12-24 (auto), etap planu.

**Kształty.**

```text
settings      { rev, language: pl | en, languageChoice: auto | pl | en, windowsLanguage: pl | en, clock: h24 | h12,
                autostart: { enabled: bool | null, problem: null | taskUnavailable | unreadable | changeRefused }, tiles, userName }
change        setLanguage { language: auto | pl | en }    setAutostart { enabled }
Command       SetLanguage { cmdId, language: pl | en }    ReadAutostart { cmdId }    SetAutostart { cmdId, enabled }
Event         AutostartRead { cmdId, enabled, problem }    ClockFormatChanged { clock }
ErrorCode     AutostartFailed        SettingErrorCode     autostartFailed
```

`language` zostaje językiem po rozstrzygnięciu, więc istniejący kod Shella się nie zmienia. `windowsLanguage` to wynik reguły `auto`, czyli nazwa w nawiasie. `enabled: null` z `problem: null` znaczy „jeszcze nie odczytano”.

**Język.**
- `settings` idzie, gdy zmienia się wybór, także bez zmiany języka po rozstrzygnięciu. `SetLanguage` idzie tylko po zmianie języka po rozstrzygnięciu i raz na starcie bez błędów konfiguracji.
- Snapshot się nie zmienia. Ekran główny bierze język zakładek, pustej zakładki i przycisku ustawień z `settings`.
- Zapis innego pola nie wysyła `SetLanguage`.

**Napisy klawiatury należą do tego ticketu.** Mówi to E01-REQ-13 ticketu („i klawiatura ekranowa”), jego Verification („OSK dostaje `SetLanguage`”) i tabela w AD-25. Opis epic-wersja-angielska też wymienia klawiaturę: tam będzie już zrobiona. Komunikat bez zmiany napisów nie dałby użytkownikowi niczego.

**`UiStrings`.** To jeden mały odczyt zasobu z `JsonDocument`, bez parametrów i bez liczby mnogiej, bo klawiatura ich nie używa. Brak klucza to wyjątek w teście, a nie pusty napis. Plik `.isl` i pola `ConfigError` zostają `[do zbudowania]`.

**Start z Windows.**
- Na starcie bez błędów konfiguracji Orchestrator wysyła `ReadAutostart`. Potem czyta stan tylko po zmianie. Zmiana w Harmonogramie zadań w czasie działania pokaże się po następnym starcie albo po następnej zmianie.
- Port zawsze najpierw wysyła `AutostartRead`, a potem jeden wynik: `CommandCompleted`, gdy odczyt jest równy prośbie, albo `CommandFailed{AutostartFailed}`. Dlatego `settings` z prawdziwym stanem wyprzedza `settingResult`. `ReadAutostart` nie ma wyniku poza `AutostartRead`.
- Orchestrator trzyma mapę `cmdId` → `changeId`, osobną od zapisów preferencji. Nie porównuje wartości sam: „ta sama wartość” rozstrzyga port z zadania, bo zadanie mogło się zmienić.
- `taskUnavailable`: brak nazwy zadania, `FileNotFoundException` albo HRESULT `0x80070002`, brak wyzwalacza typu 9, wyłączone całe zadanie. Przy wyłączonym całym zadaniu wyzwalacz nie działa, więc prawdziwy stan to „Wyłączone”. MediaStation nie włącza całego zadania, bo AD-32 pozwala zmieniać tylko wyzwalacz.
- `unreadable`: każdy inny wyjątek odczytu. `changeRefused`: zadanie jest czytelne, ale zapis dał wyjątek albo odczyt po zapisie jest inny.
- Zapis używa tych samych stałych co `Repoint`: aktualizacja i token interaktywny. Port nie woła usługi z wątku Orchestratora ani UI.
- Log: `info autostartRead {enabled, problem}` i `warn autostartChangeFailed {requested, problem}` z wyjątkiem.
- Shell pokazuje `autostartFailed` tym samym tekstem co nieudany zapis. Powód stoi w wierszu.

**Zegar.**
- Reguła patrzy na `ShortTimePattern` bieżącej kultury poza cudzysłowami. `H` daje `h24`, samo `h` daje `h12`. Cudzysłowy są ważne: wzór `HH 'h' mm` ma literę `h` jako tekst.
- Format 24 godzin zostaje jak dziś: `HH:mm`, także dla wzoru `H:mm`. Format 12 godzin to `h:mm AM` albo `h:mm PM` w obu językach.
- Konstruktor Orchestratora dostaje format obok `windowsLanguage`. Później przychodzi `ClockFormatChanged`. Przy tym samym formacie i przy błędach konfiguracji Orchestrator tylko zapamiętuje wartość.

**Shell.**
- `dialog` ma dwa rodzaje: `hide` z obecnymi przyciskami i `language` z opcją. Rama, tytuł i ruch po liście są wspólne, bo trzeci dialog wyboru dojdzie z kafelkami.
- `generalRow` zaczyna od `language` i wraca tam po zamknięciu ustawień.
- `SettingRow` dostaje `disabled` i `reason`. Etykieta ma `text-3`, nie ma strzałki, a powód stoi w drugiej linii (`setting-row-disabled`). Przy `changeRefused` wiersz jest aktywny i ma powód.
- W trakcie zmiany OK na wierszu nic nie robi, jak dziś na przełączniku kafelka.
- Znak `check` jest w lokalnym foncie Material Symbols, więc nowy plik fontu nie jest potrzebny.

**Teksty.** Etykiety i wartości EN są z makiety `key-wizard.html`, ekran 2. Powody i „Nieznane” są nowe, bo EXPERIENCE ich nie ma.

| Klucz | PL | EN |
| --- | --- | --- |
| `settings.general.language` | Język | Language |
| `settings.general.autostart` | Uruchamiaj razem z Windows | Start with Windows |
| `settings.language.auto` | Jak w Windows ({language}) | Same as Windows ({language}) |
| `settings.language.windowsPl` | polski | Polish |
| `settings.language.windowsEn` | angielski | English |
| `settings.language.pl` | Polski | Polski |
| `settings.language.en` | English | English |
| `settings.switch.unknown` | Nieznane | Unknown |
| `settings.autostart.taskUnavailable` | Zadania startowego nie ma albo jest wyłączone. Zainstaluj MediaStation ponownie. | The startup task in Windows is missing or turned off. Install MediaStation again. |
| `settings.autostart.unreadable` | Nie udało się odczytać zadania startowego z Windows. | The startup task could not be read from Windows. |
| `settings.autostart.changeRefused` | Windows nie pozwala zmienić zadania startowego. | Windows does not allow a change of the startup task. |
| `osk.delete` | Usuń | Delete |
| `osk.space` | Spacja | Space |
| `osk.done` | Gotowe | Done |
| `osk.noField` | Tu nie ma pola do pisania. Gotowe zamyka klawiaturę. | There is no text field here. Done closes the keyboard. |

**Architektura.** Znacznik: `[zbudowane, ticket 1.8, <data> (auto)]`.
- AD-25: wiersze „język” i „start z Windows”. AD-26: pola `settings`, `setLanguage`, `setAutostart`, zasób dla C# i zegar. AD-32 „Start z Windows”: tylko część ustawień i handoffu; instalator i kreator zostają `[do zbudowania]`. Nagłówki AD zachowują znacznik `[do zbudowania]`.
- Stare AD: AD-9 (napisy klawiatury z języka), AD-16 (nowe rekordy), AD-17 (przepięcie zostawia wyzwalacz, z testem).

**Fakty z ALDER (odczyt, 2026-12-24).** Zadania `MediaStation` nie ma, a `GetTask` daje `FileNotFoundException` z HRESULT `0x80070002`. Bieżąca kultura to `pl-PL` ze wzorem `HH:mm`. Język interfejsu to `en-US`, więc `auto` daje tu `en`.

**Ryzyka.**
- `dynamic` nie widzi prywatnych klas z innego zestawu. Klasy sztucznej usługi muszą być publiczne albo leżeć w zestawie z linkiem do pliku App.
- Kolekcje harmonogramu liczą od 1.
- Pliki mają CRLF w katalogu roboczym: po każdej zmianie sprawdź `git diff --stat`.
- `tests/fixtures/osk-panel-before-1.7.json` musi zostać bez zmian. Zmiana tego pliku znaczy, że ruszono model panelu.

## Verification

Plan powstał na ALDER (płyta `B760 Pro RS/D4`), na commicie `c76c73c5`. Etap planu nie uruchomił testów ani budowy.

**Commands:**
- `git merge-base --is-ancestor c76c73c5 HEAD` -- expected: kod 0.
- `dotnet build MediaStation.slnx` -- expected: kod 0, bez nowych ostrzeżeń.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- expected: kod 0. Całe wyjście zapisz do `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/1.8-dev-test-<k>.log`, a ścieżkę i każdy czerwony test wpisz do planu.
- w `web/`: `npm run contracts`, `npm run typecheck`, `npm test`, `npm run build:shell`, `npm run test:edge` -- expected: kod 0 dla każdej komendy; nowe zrzuty w `artifacts/l3-settings/`.
- `git diff --exit-code c76c73c5 -- tests/fixtures/home-before-1.5 tests/fixtures/osk-panel-before-1.7.json tests/fixtures/config-v0.3.0 tools/install.ps1` -- expected: kod 0.
- `tools/run-gates.ps1 -Ref 1.8` -- expected: ostatnia linia `GATE PASS`. Uruchom raz, po ostatniej zmianie kodu, w tle, z limitem co najmniej 60 min.

Komendy z testami trzymają mutex bramki `Local\MediaStation.Gate` od początku do końca. `tools/run-gates.ps1` bierze go sam, więc nie uruchamiaj jej w środku tego bloku.

**Manual checks (if no CLI):**
- Otwórz zrzuty `general`, `language` i `autostart-missing` w obu językach i porównaj z ekranem 2 makiety `key-wizard.html` i z DESIGN: kolejność wierszy, `check` przy obecnym wyborze, jeden fokus, powód w drugiej linii, brak uciętych tekstów.
- Otwórz `artifacts/osk-panel/name-row-en-1x.png`: napisy angielskie, układ jak w `name-row-1x.png`.

**Live (not-applicable: live checks off):**
- Zmiana języka pilotem w działającej aplikacji: Shell i klawiatura zmieniają język, log nie ma końca procesu ani nowego startu -- `not-applicable`, powód `live checks off`; best-effort w akceptacji epiki na UM760.
- Wyłączenie startu z Windows na prawdziwym zadaniu i restart Windows: MediaStation nie startuje, a po włączeniu startuje -- `not-applicable`, powód `live checks off`; best-effort w akceptacji epiki na UM760.
- Aktualizacja przy wyłączonym wyzwalaczu: wyzwalacz dalej wyłączony -- `not-applicable`, powód `live checks off`; best-effort w akceptacji epiki na UM760.
- Zmiana formatu godziny w ustawieniach Windows: zegar zmienia się bez restartu -- `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: built

Etap dev, ran on ALDER (płyta `B760 Pro RS/D4`, Windows 11 Home), 2026-12-25.

**Zmiana.** Sekcja Ogólne ma wiersze „Język”, „Imię w powitaniu” i „Uruchamiaj razem z Windows”. Język idzie do `preferences.json`, do Shella i do klawiatury ekranowej. Start z Windows to stan wyzwalacza „at logon” zadania `MediaStation`, czytany z zadania na starcie i po każdej zmianie. Zegar bierze format 12 albo 24 godzin z Windows i zmienia się bez restartu.

**Pliki.**
- `src/MediaStation.Core`: kontrakty `settings`, `setLanguage`, `setAutostart`, `SetLanguage`, `ReadAutostart`, `SetAutostart`, `AutostartRead`, `ClockFormatChanged`; Orchestrator (język, start z Windows, zegar); `UiStrings` i nowe teksty w obu słownikach.
- `src/MediaStation.App`: `AutostartPort`, `ScheduledTaskTrigger`, `WindowsClockFormat`, `SystemEventsRegionSource`; wspólne otwarcie harmonogramu w `ScheduledTaskAction`; napisy klawiatury z języka; okablowanie.
- `web/shell`: trzy wiersze sekcji, dialog języka, wiersz nieaktywny z powodem, zegar 12 h, strażnicy nowych pól; `web/page/edge/shell-settings.edge.test.ts`: nowe strony i przypadki.
- Testy .NET w `tests/`; architektura i `.memlog.md`: znaczniki `[zbudowane, ticket 1.8]`; `deferred-work.md`: DW-NEW-1.8-1.

**Decyzje etapu (auto).** Komendy ze startu mają `cmdId` 0. Tekst PL powodu `taskUnavailable` skrócony o „w Windows”, żeby mieścił się w wierszu. Sekcja Ogólne dostała odstęp 12 px między wierszami.

**Przegląd.** 29 znalezisk: medium 8, low 17, false 4. Wpisy i powody są w `## Review Triage Log`.
- Poprawione (tylko testy, komentarz i architektura): medium 5 (format zegara przez `HostSelection`, start źródła regionu, `Reread`, drugi wybór języka, kliknięcia w L3), low 3 (nazwa i asercje testu portu, komentarz źródła regionu, liczba wyjątków strażnika).
- Odłożone: DW-NEW-1.8-1 (`tools/install.ps1` włącza wyłączony wyzwalacz), właściciel `backlog`.
- Odrzucone: brak limitu czasu harmonogramu; stan czytany tylko na starcie i po zmianie; „Spróbuj jeszcze raz” przy znikniętym zadaniu; zmiana formatu w sekundach startu; logowanie portu; brak próby na prawdziwym harmonogramie; brak testów od Shella do klawiatury i portu z Orchestratorem (low); wzór zegara poza 12/24, wartość w czasie zmiany, „prawdziwy stan” po odmowie, klawiatura na ekranie błędu (false).

**Dalszy przegląd:** `followup_review_recommended: false`. Poprawki po przeglądzie dodały tylko testy i opisy, bez zmiany kodu produkcyjnego, więc nie ma nazwanego ryzyka do sprawdzenia.

**Weryfikacja, kod z commitu `2323f003`.**
- `tools/run-gates.ps1 -Ref 1.8`: `GATE PASS` (.NET 6870/6870 bez `Desktop`, vitest, L3 144/144, self-testy, `coverage-map`). Wyjście: `1.8-dev-gate.log`. Kod wyjścia 0, ostatnia linia `GATE PASS`, czas kroków 2165 s (suma linii `PASS <krok>` w logu).
- Przed bramką: `dotnet build MediaStation.slnx` kod 0 (18 ostrzeżeń, żadne z nowych linii); `npm run contracts`, `typecheck`, `npm test` (2619/2619), `build:shell`, `test:edge` (144/144) kod 0 (`1.8-dev-test-14.log`); `git diff --exit-code c76c73c5 -- <fixtury i tools/install.ps1>` kod 0.
- `dotnet test` po przeglądzie: log `1.8-dev-test-13.log` miał czerwony nowy test `Reread_drops_the_pattern_that_the_process_keeps` (domyślna kultura jest tylko do odczytu); test zmieniony, `1.8-dev-test-15.log` 393/393.
- Logi: `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/`. Zrzuty nowych stron i `name-row-en-1x.png` obejrzane.

**Ryzyka i sprawy poza ticketem.**
- Prawdziwe zadanie harmonogramu, restart Windows i zmiana formatu godziny nie były sprawdzone: live `not-applicable`, powód `live checks off`; best-effort w akceptacji epiki na UM760.
- Opis epic-wersja-angielska wymienia napisy klawiatury, które zrobił ten ticket.
- Teksty powodów, „Nieznane” i zegar „9:05 PM” nie mają wzoru w EXPERIENCE.
