---
title: 'Przypięta gra stoi na zakładce Game i startuje jednym OK'
type: feature
ticket: '9'
created: '2026-12-28'
status: ready-for-dev
baseline_revision: ''
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/mockups/key-moonlight-game.html
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Traces:** E03-REQ-17, E03-REQ-18, E03-REQ-23, OKR-1, OKR-2, INV-1, INV-5

**Problem:** Do ulubionej gry prowadzi droga przez ekran komputera. Nie ma kafelka gry, menu okładki ani wiersza „Gra z Moonlight” w „Dodaj kafelek”.

**Approach:** Core zapisuje przypięte gry w `preferences.json` i składa z nich kafelki `game-…` ze stanem liczonym z sesji i katalogu. Shell rysuje kafelek, menu i dialogi, a start, rozłączenie i koniec gry idą przez gotowe Intents z 3.6 i 3.7.

## Boundaries & Constraints

**Always:**
- INV-1: przypięcie, odpięcie, nazwa, ukrycie i kolejność działają od razu, bez restartu.
- INV-5: aktualizacja nie zmienia kafelków, które użytkownik już ma, ani logowania do Netflixa.
- Obowiązują AD-24, AD-25, AD-26, AD-29 i AD-30.
- Stan kafelka i `gameEnded` liczy Core. Shell nie porównuje gier.
- Kafelek pojawia się i znika dopiero po `PreferencesChanged`.
- Odpięcie i ukrycie nigdy nie wysyłają `quit`. `quit` wysyła tylko potwierdzone „Zakończ grę” i „Zakończ i uruchom nową”.
- Identyfikator `game-<8 hex>` jest losowy. Odpięcie nie usuwa pliku okładki.
- Klucz klienta, adresy, nazwy komputerów i tytuły gier nie trafiają do logu, do `ToString()` ani do fixture'ów. Log ma tylko `appId`, `hostId` i `gameId`. Testy używają nazw `TEST-PC-<n>` i `TEST-GAME-<n>`.
- Pole bez wartości ma w kontrakcie jawne `null`. Nowe teksty pochodzą ze słowników `pl` i `en`.
- Fokus, który ruszył się bez działania użytkownika, blokuje OK i klik na 500 ms (`BLOCK_MS`).

**Never:**
- Czytnik prawdziwej listy gier i właściwy argument hosta w `stream` i `quit`: 3.11 (powstaje równolegle). Nie zmieniaj `SetSessionTarget`, `StartEnding` ani `src/MediaStation.App/Hosts/`.
- Zmiana `apps.json`, `input.json`, `settings.json` i danych Moonlight.
- Zmiana zachowania ani tekstów kafelków MVP, kafelka komputera i paska sesji.
- Dialog przy odpięciu, zmiana zakładki przypiętej gry, sprzątanie `data\images`.
- Wymuszenie nazwy albo okładki z sieci na ekranie głównym: kafelek używa tego, co ma katalog.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E03-REQ-17 | Przypięcie | `pinGame{ hostId, gameId }` | Jeden zapis; potem kafelek `game-<8 hex>` na końcu zakładki Game, `settingResult.args.appId` | Zapis się nie udał: `preferencesWriteFailed`, bez kafelka |
| E03-REQ-17 | Gra jest już przypięta | drugi `pinGame` tej samej gry, także w trakcie zapisu | `ok` z `appId` tego samego kafelka, najwyżej jeden zapis | Nieznany komputer albo gra bez nazwy: `unknownTile` |
| E03-REQ-17 | Zły wpis w pliku | zły `id`, `hostId`, `gameId`, pusty `title`, powtórzony `id` albo gra | wpis pominięty, reszta zostaje | `warn preferenceIgnored` ze ścieżką, bez wartości |
| E03-REQ-17 | Odpięcie w tle | `unpinGame`, sesja tej gry w `Background` | kafelek znika w kroku `PreferencesChanged`; w tym samym kroku `StopApp`, zero `QuitGame` | Zapis się nie udał: kafelek i sesja bez zmian |
| E03-REQ-17 | Odpięcie poza tłem | gra działa tylko na komputerze, startuje albo stoi | kafelek znika, zero `StopApp` i `QuitGame` | nieznany `appId`: `unknownTile` |
| E03-REQ-17 | Ukrycie w tle | `setTileHidden` po dialogu | klient zamknięty bez `quit`, potem zapis | klient się nie zamknął: `appCloseFailed`, kafelek zostaje |
| E03-REQ-18 | Nie działa, sprawdzam albo stan gry nieznany | OK | `launchGame`, bez chipa przed OK | wynik `computerOff` lub `computerUnpaired`: ekran komputera z komunikatem |
| E03-REQ-18 | Działa na komputerze | OK / menu | „W grze”; powrót do gry / „Zakończ grę”, „Odepnij” | `endFailed`: linia pod kafelkiem |
| E03-REQ-18 | W tle | OK / menu | powrót do okna / „Rozłącz”, „Zakończ grę”, „Odepnij” | `appCloseFailed`: linia pod kafelkiem |
| E03-REQ-18 | W tle z `gameEnded` | OK / menu | nowy start / „Rozłącz”, „Odepnij” | — |
| E03-REQ-18 | `Failed` po `startFailed` albo `lost` | OK / menu | oba otwierają „Uruchom ponownie” (fokus), „Odepnij” | stan trwa do `StartApp` następnej gry |
| E03-REQ-18 | Komputer wyłączony albo niesparowany | OK / menu | ekran komputera, zero `launchGame` / „Odepnij” | — |
| E03-REQ-18 | Brak Moonlight; brak komputera w katalogu | OK / menu | nic / „Odepnij”; powód `moonlightMissing` albo `hostMissing` | przy obu brakach powód `moonlightMissing` |
| E03-REQ-18 | Inna gra działa | wynik `conflict` | dialog „Wróć do działającej gry” (fokus), „Zakończ i uruchom nową”, „Anuluj” | `Failed` i `lastOutcome` bez zmian po „Anuluj” |
| E03-REQ-18 | Gry nie ma już na liście komputera | OK, komputer włączony | `stream` z tytułem z przypięcia | gra nie ruszy: `Failed` na kafelku |
| E03-REQ-18 | Lista menu zmienia się pod fokusem | „Zakończ grę” znika przez `gameEnded` | fokus na „Rozłącz”, OK zablokowane 500 ms | nigdy nie uruchamia innej pozycji |
| E03-REQ-18 | Komputery ukryte | widoczna przypięta gra z komputera 1 z 2, 40 s | rundy w 0, 20 i 40 s pytają tylko komputer 1 | po ukryciu gry zero pytań i `CancelTimer` |

</intent-contract>

## Code Map

Core (`src/MediaStation.Core/`):
- `Config/Preferences.cs` -- rekord, `Equals`, `GetHashCode`, `ToString` i unia `PreferenceChange`. Nowe pole musi być w każdym z tych miejsc.
- `Config/PreferencesReader.cs` -- wzór: `OwnApps`, `RemovedProfiles`, regex `ProgramId`. Wpis do `ignored` ma tylko ścieżkę.
- `Config/SettingsReducer.cs` -- `Remove` (użyj dla odpięcia), `Move` (dopisanie na koniec `order`; wydziel wspólną funkcję), `RemoveFromOrder`.
- `Config/TileLayout.cs`, `Config/ShellSnapshotFactory.cs` -- kolejność domyślna i pierwszy snapshot. Fabryka i Orchestrator muszą dać ten sam kafelek.
- `Orchestrator/Orchestrator.Moonlight.cs` -- `Tiles()`, `TileSnapshot`, `record Tile`, `ComputersShow`, `PlanRound`, `TakeMoonlight`, `RunningOf`, `Computer.ShownGames()` (pamięć podręczna po `Known.Games`).
- `Orchestrator/Orchestrator.MoonlightSession.cs` -- `OnLaunchGame`, `Resume`, `StartGame`, `StartableGame`, `Finish` (jedyny `FocusRequest` sesji), `ReturnIdOf`, `GamesToAdopt`, `HideAfterSession`, `_hideAfterSession`, `SettleGame`, `OtherGameName`, `RememberOwnGame`, `CloseSession`.
- `Orchestrator/Orchestrator.MoonlightEnd.cs` -- `OnEndGame`, `OnDisconnectGame`: gotowe, bez zmian.
- `Orchestrator/Orchestrator.Settings.cs` -- `OnChangeSetting`, `OnSetTileHidden`, `OnRemoveTile` (wzór zastąpienia prośby w toku), `OnAddProgram` (losowanie id), `OnSetTileCategory` (kolejność z nowym kafelkiem na końcu), `OnAddWebsite` (DW-619), `IsRemoving`, `SettingsTileOf`.
- `Orchestrator/Orchestrator.Preferences.cs` -- `OnPreferencesChanged`: `newId`, `titlesChanged` patrzy dziś tylko na `_apps`, `LostOwnChange`.
- `Orchestrator/Orchestrator.TextField.cs` -- `OnOpenTextField`, `IsCurrentValue` i `TitleOf` szukają kafelka tylko w `_appsById`.
- `Contracts/ShellSnapshot.cs`, `ShellSettings.cs`, `ShellMoonlight.cs`, `GameMessages.cs`; `Strings/strings.pl.json`, `strings.en.json`.

App: `OrchestratorLoop.LogStateChanges` pisze stan z `AppId`, więc kafelek `game-…` loguje się sam i bez tytułu. `ShellMessageGate` przyjmuje już `changeSetting` i `launchGame`. Kod App nie zmienia się.

Shell (`web/shell/src/`):
- `focus.ts` -- `MENU_ITEMS`, `reconcileMenu` (zamyka menu poza `background` i `failed`), `applyAction`, `applyMenuAction`, `applyClick`, `applyGameResult` (dziś tylko dla ekranu komputera), `viewOf`, `atComputer` (numery `g<n>`).
- `computerNav.ts` -- `GameDialog`, `DIALOG_OPTIONS`, `computerAction` (długie OK nic nie robi), `launch`, `openComputer`, `showState`, `bodyOf`.
- `ComputerScreen.tsx` -- `GameQuestion`, `Cover`. `SessionBar.tsx` -- puste miejsce `session-slot`. `AppMenu.tsx`, `Tile.tsx`, `Placeholder.tsx`, `tileView.ts` (`computerStatus`, `UNAVAILABLE_LINES`).
- `settingsNav.ts` -- `KIND_ROWS`, `pageRows`, `send`, `removeTile`, `applySettingResult` (wynik `picker`), `moonlightArrived`, `settingsArrived`. Wynik zmiany przy zamkniętych ustawieniach nie daje linii (AD-26).
- `SettingsScreen.tsx`, `bridge.ts` (strażniki kontraktu), `tokens.css`.

## Tasks & Acceptance

**Execution:**
- [ ] `src/MediaStation.Core/Config/Preferences.cs`, `PreferencesReader.cs`, `SettingsReducer.cs` -- dodaj `PinnedGame(Id, HostId, GameId, Title)`, listę `PinnedGames`, odczyt i zmianę `PinnedGamePreference` z kolejnością zakładki; `Remove` usuwa też wpis z `pinnedGames`; `OwnWebsitePreference` dostaje kolejność zakładki -- zapis przypięcia i DW-619
- [ ] `src/MediaStation.Core/Contracts/ShellSnapshot.cs`, `ShellSettings.cs`, `ShellMoonlight.cs`, `GameMessages.cs` -- dodaj pola i wartości z „Kontrakt” w Design Notes -- jedno źródło typów dla Shell
- [ ] `src/MediaStation.Core/Config/TileLayout.cs`, `ShellSnapshotFactory.cs` -- ustaw przypięte gry po komputerach i daj je w pierwszym snapshocie -- bez mignięcia przy starcie
- [ ] `src/MediaStation.Core/Orchestrator/Orchestrator.PinnedGames.cs` (nowy) -- umieść tu `OnPinGame`, `OnUnpinGame`, stan kafelka, kafelek snapshotu, wiersz ustawień i rozłączenie po odpięciu -- jedno miejsce reguł przypiętej gry
- [ ] `src/MediaStation.Core/Orchestrator/Orchestrator.cs`, `Orchestrator.Moonlight.cs`, `Orchestrator.Settings.cs`, `Orchestrator.Preferences.cs`, `Orchestrator.TextField.cs` -- podłącz trzeci rodzaj kafelka: `Tiles()`, ukrycie, kolejność, nazwa, `pinnedAppId` gier, warunek i adresaci rundy; `OnAddWebsite` zapisuje kolejność -- E03-REQ-17, E03-REQ-18
- [ ] `src/MediaStation.Core/Orchestrator/Orchestrator.MoonlightSession.cs` -- zapamiętaj kafelek startu, użyj go w `Finish` i `ReturnIdOf`, uogólnij `HideAfterSession` na kafelek gry, dodaj gry widocznych przypięć do `GamesToAdopt`, weź tytuł z przypięcia, gdy lista go nie ma -- powrót i adopcja
- [ ] `src/MediaStation.Core/Strings/strings.pl.json`, `strings.en.json` -- dodaj teksty z „Teksty” w Design Notes -- E03-REQ-23
- [ ] `tests/MediaStation.Core.Tests/PinnedGamesPreferencesTests.cs`, `OrchestratorPinnedGameTests.cs` (nowe), `ShellSnapshotFactoryTests.cs`, `ShellSnapshotContractTests.cs`, `CoreMessageContractTests.cs`, `OrchestratorAddWebsiteTests.cs` -- pokryj każdy wiersz matrycy po stronie Core, `otherGameTitle` (inna gra, ta sama, brak gry, `lost`, druga przypięta gra), powrót fokusu, adopcję przy ukrytym komputerze i jawne `null` -- dowód Core
- [ ] `web/shell/src/bridge.ts`, `bridge.test.ts` -- sprawdzaj nowe pola -- granica kontraktu
- [ ] `web/shell/src/pinnedGame.ts` (nowy), `focus.ts`, `AppMenu.tsx`, `Placeholder.tsx`, `Tile.tsx`, `tileView.ts`, `tokens.css` -- pozycje menu z tabeli, OK według stanu, prośby i dialogi ekranu głównego, linia błędu, układ `pinned-tile` -- E03-REQ-18
- [ ] `web/shell/src/computerNav.ts`, `ComputerScreen.tsx`, `SessionBar.tsx` -- menu okładki pod długim OK i podpowiedź w pustym `session-slot` przy siatce -- E03-REQ-17
- [ ] `web/shell/src/settingsNav.ts`, `SettingsScreen.tsx` -- wiersz „Gra z Moonlight”, widoki `gameComputers` i `games`, wiersz „Odepnij” na stronie kafelka, tekst ukrycia gry -- E03-REQ-17
- [ ] `web/shell/src/pinnedGame.test.ts` (nowy), `focus.test.ts`, `computerNav.test.ts`, `settingsNav.test.ts`, `tileView.test.ts`, `Tile.test.tsx` -- pokryj wiersze matrycy po stronie Shell -- dowód reduktorów
- [ ] `web/page/edge/shell-pinned-games.edge.test.ts` (nowy) -- przypadki L3 z listy AC, w `pl` i `en` -- dowód ekranu
- [ ] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- dopisz `[zbudowane, ticket 3.9, <data> (auto)]` przy zbudowanych punktach AD-24, AD-26, AD-29 i AD-30; nie zmieniaj reguł -- ślad w AD
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- zamknij wpis DW-619 z krótkim dowodem, w formie innych zamkniętych wpisów -- wpis należy do 3.9

**Acceptance Criteria:**
- E03-REQ-17: WHEN użytkownik przytrzyma OK na okładce, ekran komputera shall pokazać menu „Uruchom” (fokus) i „Przypnij do zakładki Game”, a dla przypiętej gry „Odepnij”.
- E03-REQ-17: WHEN użytkownik wybierze „Przypnij do zakładki Game”, snapshot shall mieć kafelek `game-<8 hex>` jako ostatni na zakładce Game, z zapisaną kolejnością i bez niej; komputer dodany później shall stanąć za nim.
- E03-REQ-17: WHEN MediaStation wystartuje ponownie z tym samym `preferences.json`, pierwszy snapshot shall mieć ten sam kafelek w tym samym miejscu.
- E03-REQ-17: WHEN użytkownik wybierze „Dodaj kafelek”, „Gra z Moonlight”, komputer i grę, MediaStation shall wysłać `pinGame` i pokazać stronę nowego kafelka z linią „Zapisano”.
- E03-REQ-17: IF brakuje Moonlight albo lista komputerów jest pusta, THEN wiersz „Gra z Moonlight” shall być nieaktywny, mieć powód w podpisie i nie reagować na OK ani klik.
- E03-REQ-17: Strona kafelka przypiętej gry shall mieć kolejno „Pokazuj na ekranie głównym”, „Nazwa”, „Zmień kolejność” i „Odepnij”.
- E03-REQ-17: WHEN użytkownik zmieni nazwę przypiętej gry, snapshot shall mieć nową nazwę; WHEN nazwa jest pusta, snapshot shall mieć oczyszczony tytuł gry.
- E03-REQ-18: WHEN użytkownik kliknie poza menu kafelka albo okładki, Shell shall zamknąć menu bez Intentu, a fokus shall zostać na tym elemencie.
- E03-REQ-18: WHEN użytkownik wybierze „Zakończ grę” z menu, Shell shall pokazać dialog z fokusem na „Anuluj” i wysłać `endGame` dopiero po potwierdzeniu.
- E03-REQ-18: WHEN gra uruchomiona z kafelka skończy się na pierwszym planie, `focusRequest` shall mieć cel `game-…` bez `gameId`, a gra uruchomiona z ekranu komputera shall wracać jak dziś.
- E03-REQ-18: Snapshot shall nieść okładkę w `icon` z hostem `images`, a bez pliku `null`.
- E03-REQ-18: WHILE `icon` to `null` albo obraz się nie wczytał, kafelek shall pokazać tytuł na gradiencie.
- E03-REQ-18: Snapshot shall mieć `otherGameTitle` równe `lastOutcome.otherGameTitle` na kafelku tej gry i jawne `null` na każdym innym kafelku.
- E03-REQ-18: WHILE kafelek ma `failed`, linia shall mówić „Na tym komputerze działa <gra>.” przy nazwie w `otherGameTitle`, a przy `null` tekst z MVP; chip, OK i menu shall być takie same.
- E03-REQ-18: WHEN Orchestrator startuje z ukrytym komputerem i widoczną przypiętą grą z niego, `ProbeExisting` sesji shall mieć tę grę, a adoptowany klient shall dać kafelek w `background`.
- E03-REQ-23: Kafelek i menu shall mieć układ `pinned-tile` i `appmenu` bez obciętego chipa i bez wyjścia poza ekran przy skali 1, 1,5 i 3, w `pl` i `en`.
- E03-REQ-17: WHILE ekran komputera pokazuje siatkę bez paska sesji, w miejscu paska shall stać podpowiedź o przypinaniu, a siatka shall się nie przesuwać.
- E03-REQ-18: WHILE menu albo dialog kafelka jest otwarty, ekran shall mieć jeden fokus, a przy `shellOsk` żadnego.
- INV-1: WHEN zapis przypięcia, odpięcia, nazwy albo ukrycia się uda, snapshot tego samego kroku shall mieć zmianę bez restartu MediaStation.
- INV-5: WHILE `pinnedGames` jest puste, snapshot shall mieć te same kafelki w tej samej kolejności co przed biletem.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

Decyzje niżej są `(auto)`, 2026-12-28, plan na ALDER.

**Kontrakt:**

```text
AppSnapshot      + otherGameTitle: string | null
                 + pinnedGame: { hostId, gameId, computer: ComputerState, running: bool, gameEnded: bool } | null
UnavailableReason + hostMissing
SettingsTileKind  + pinnedGame
SettingChange     + pinGame{ hostId, gameId }, unpinGame{ appId }
ShellGame         + pinnedAppId: string | null      (także dla ukrytego kafelka)
LaunchGame        + appId?: string                  (kafelek startu; inny niż przypięcie tej gry liczy się jak brak)
```

`computer` zostaje `null` na kafelku gry, bo w Shell znaczy „to kafelek komputera”.

**Stan kafelka** liczy jedna funkcja; pierwszy pasujący wiersz wygrywa:

| Fakt | `state` |
|---|---|
| komputera nie ma, a Moonlight jest | `unavailable`, `hostMissing` |
| prośba o start tej gry albo sesja tej gry w `Starting` | `starting` |
| sesja tej gry w `Foreground` albo żywa w `Background` | `foreground`, `background` |
| Moonlight nie ma | `unavailable`, `moonlightMissing` |
| koniec tej gry trwa albo jej sesja jest w `Stopping` z wyboru użytkownika | `stopping` |
| `lastOutcome` tej gry to `startFailed` albo `lost` | `failed` |
| inaczej | `notRunning`; `running` z `RunningOf` |

- `failed` ma pierwszeństwo przed wyłączonym komputerem: po `lost` komputer często nie odpowiada, a UX każe pokazać Failed. „Uruchom ponownie” daje wtedy `computerOff` i ekran komputera.
- W `starting`, `stopping` i przy wyłączonym komputerze menu ma tylko „Odepnij”. „W grze” nie ma linii, bo tytuł gry stoi już na kafelku.
- „Sprawdzam” wygląda jak „Nie działa”: start i tak pyta komputer.

**Odpięcie** używa `TileRemovedPreference` bez profilu, więc `IsRemoving` już blokuje inne zmiany. Rozłączenie idzie w kroku `PreferencesChanged`, przez `RememberOwnGame` i `CloseSession`, tylko dla żywej sesji tej gry w `Background` i bez trwającego końca gry. Odpięcie zastępuje ukrycie, które czeka.

**Koniec zakładki (DW-619):** `pinGame` i `addWebsite` zapisują kolejność zakładki z nowym kafelkiem na końcu, jak `setTileCategory`. Bez tego kafelek dodany później stałby przed komputerami.

**Tytuł:** `pinnedGames.title` to surowy tytuł z listy, bo `stream` go potrzebuje. Kafelek pokazuje `CleanTitle`, a gdy nic nie zostaje, surowy tytuł. Gdy gry nie ma już na liście, start używa tytułu z przypięcia. Wtedy użytkownik widzi Failed, a nie OK bez skutku.

**Runda:** na zakładce Game z choć jednym widocznym komputerem runda pyta wszystkie komputery, jak dziś. Bez widocznego komputera pyta tylko komputery widocznych przypięć, które są w katalogu.

**Shell:**
- Pozycja menu ma nazwę (`restart`, `disconnect`, `endGame`, `unpin`, `start`, `pin`), a nie indeks. Gdy pozycja z fokusem zniknie, fokus idzie na „Rozłącz”, a bez niej na pierwszą, z blokadą 500 ms. Kafelki MVP mają te same dwie pozycje i teksty.
- Ekran główny ma jeden stan prośby: `requestId`, kafelek, dialog i błąd. Dialog to istniejący `GameQuestion`. Wynik, który przyszedł po otwarciu innego ekranu, nie otwiera dialogu ani ekranu komputera.
- Linia błędu (`endFailed` albo `appCloseFailed`) zastępuje linię kafelka do następnego OK na nim. Teksty: `computer.endFailed`, `settings.closeFailed`.
- `unknownGame`, `busy` i `cancelled` nie mają tekstu, jak na ekranie komputera (DW-672).
- Widok `games` wysyła `viewChanged{ view: computer, hostId }`, więc Core czyta gry istniejącą drogą. Znane gry widać od razu; bez nich stoi tekst z `bodyOf`. OK na grze z `pinnedAppId` otwiera stronę jej kafelka, a podpis mówi „Jest już na ekranie głównym” albo „Ma już ukryty kafelek”.
- Nieudany zapis z menu okładki albo kafelka nie daje linii (AD-26, „Miejsce wyniku”); przyczyna jest w logu.

**Teksty** (`pl` · `en`): „Uruchom” · “Start”; „Przypnij do zakładki Game” · “Pin to the Game tab”; „Odepnij” · “Unpin”; „Uruchom ponownie” · “Start again”; „Nie ma tego komputera w Moonlight” · “This computer is not in Moonlight”; „Przytrzymaj OK na grze, żeby ją przypiąć na zakładce Game.” · “Hold OK on a game to pin it to the Game tab.”; „Dodaj komputer w sekcji Moonlight.” · “Add a computer in the Moonlight section.” Dwa teksty nie mają wzoru w UX: „Start again” i powód bez komputerów. Bez Moonlight powodem jest `moonlight.missing`. „Rozłącz”, „Zakończ grę” i „Gra z Moonlight” są już w słowniku.

## Verification

Testy uruchamiaj w tle, pod mutexem z briefu, z pełnym wyjściem do pliku.

**Commands:**
- `dotnet test --filter "Category!=Desktop"` -- expected: kod 0, zero czerwonych testów
- w `web/`: `npm ci` (gdy trzeba), `npm run contracts`, `npm run typecheck`, `npm test` -- expected: kod 0
- w `web/`: `npm run build:shell`, `npm run test:edge` -- expected: kod 0, także `shell-pinned-games.edge.test.ts` w `pl` i `en`, przy skali 1, 1,5 i 3
- `git diff --stat <baseline_revision> HEAD -- src/MediaStation.App` -- expected: brak zmian

Pełny gate biegnie dopiero przy scaleniu biletu.

**Live (not-applicable: live checks off):**
- E03-REQ-17, UM760 (Done when 3 epiki): autor przypina grę z okładki i uruchamia ją z zakładki Game jednym OK -- not-applicable, powód `live checks off`
- E03-REQ-17, UM760: „Odepnij” dla gry w tle; gra działa dalej na komputerze -- not-applicable, powód `live checks off`
- E03-REQ-23, UM760: kafelek z prawdziwą okładką jest ostry na telewizorze -- not-applicable, powód `live checks off`

## Auto Run Result

Status: ready-for-dev

- Etap planu na ALDER (`B760 Pro RS/D4`), na bazie `3c4789d6704aa9db47a147a1e267368273832da9`.
- Investigation objęła kod Core i Shell, AD-24, AD-26, AD-29, AD-30, UX i plany 3.2, 3.7 i 3.8. To odczyt kodu. Żaden build ani test nie był uruchomiony, a kod się nie zmienił.
