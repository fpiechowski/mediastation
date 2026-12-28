---
title: 'Przypięta gra stoi na zakładce Game i startuje jednym OK'
type: feature
ticket: '9'
created: '2026-12-28'
status: built
baseline_revision: '277e468210617dc310c993292571dfc637e4e292'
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
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/mockups/key-moonlight-game.html
warnings: []
deferred:
  - summary: |-
      Puste stany widoku „Gra z Moonlight” mówią o przyciskach, których widok nie ma („Sprawdź ponownie”, „Otwórz Moonlight”).
    evidence: |-
      `GameList` bierze teksty ekranu komputera bez jego przycisków; lista pojawia się sama po rundzie odpytań.
    location: |-
      web/shell/src/SettingsScreen.tsx (GameList)
    severity: low
  - summary: |-
      Tabela komunikatów AD-26 nie ma pola `launchGame.appId`.
    evidence: |-
      Kontrakt i Core mają opcjonalne `appId`; wiersz tabeli w architekturze nadal go nie wymienia.
    location: |-
      _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-26)
    severity: low
  - summary: |-
      DW-NEW-3.9-1: kafelki aplikacji MVP pokazują polskie teksty stanów także przy języku `en`.
    evidence: |-
      `tileStatus` i `MENU_ITEMS` mają teksty na sztywno po polsku; stan sprzed tego biletu.
    location: |-
      web/shell/src/tileView.ts, web/shell/src/focus.ts (MENU_ITEMS)
    severity: medium
  - summary: |-
      DW-NEW-3.9-2: kafelek gry w tle nie pokazuje „Zamykam…”, gdy trwa „Zakończ grę”.
    evidence: |-
      W `PinnedState` wiersz `Background` stoi przed wierszem końca gry, jak w tabeli planu.
    location: |-
      src/MediaStation.Core/Orchestrator/Orchestrator.PinnedGames.cs (PinnedState)
    severity: medium
  - summary: |-
      DW-NEW-3.9-3: gra odpięta w trakcie startu działa dalej bez żadnego kafelka, gdy jej komputer jest ukryty.
    evidence: |-
      `OnUnpinGame` nie anuluje startu, a `DisconnectUnpinned` działa tylko w `Background`.
    location: |-
      src/MediaStation.Core/Orchestrator/Orchestrator.PinnedGames.cs (OnUnpinGame, DisconnectUnpinned)
    severity: medium
  - summary: |-
      DW-NEW-3.9-4: test okładek z 3.11 czyta log, zanim adapter go zapisze.
    evidence: |-
      `ReadGamesAsync` wysyła odpowiedź przed wpisami logu, a `Read` w teście czeka tylko na odpowiedź.
    location: |-
      tests/MediaStation.Core.Tests/MoonlightCatalogGamesTests.cs (Read)
    severity: low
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
- [x] `src/MediaStation.Core/Config/Preferences.cs`, `PreferencesReader.cs`, `SettingsReducer.cs` -- dodaj `PinnedGame(Id, HostId, GameId, Title)`, listę `PinnedGames`, odczyt i zmianę `PinnedGamePreference` z kolejnością zakładki; `Remove` usuwa też wpis z `pinnedGames`; `OwnWebsitePreference` dostaje kolejność zakładki -- zapis przypięcia i DW-619
- [x] `src/MediaStation.Core/Contracts/ShellSnapshot.cs`, `ShellSettings.cs`, `ShellMoonlight.cs`, `GameMessages.cs` -- dodaj pola i wartości z „Kontrakt” w Design Notes -- jedno źródło typów dla Shell
- [x] `src/MediaStation.Core/Config/TileLayout.cs`, `ShellSnapshotFactory.cs` -- ustaw przypięte gry po komputerach i daj je w pierwszym snapshocie -- bez mignięcia przy starcie
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.PinnedGames.cs` (nowy) -- umieść tu `OnPinGame`, `OnUnpinGame`, stan kafelka, kafelek snapshotu, wiersz ustawień i rozłączenie po odpięciu -- jedno miejsce reguł przypiętej gry
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.cs`, `Orchestrator.Moonlight.cs`, `Orchestrator.Settings.cs`, `Orchestrator.Preferences.cs`, `Orchestrator.TextField.cs` -- podłącz trzeci rodzaj kafelka: `Tiles()`, ukrycie, kolejność, nazwa, `pinnedAppId` gier, warunek i adresaci rundy; `OnAddWebsite` zapisuje kolejność -- E03-REQ-17, E03-REQ-18
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.MoonlightSession.cs` -- zapamiętaj kafelek startu, użyj go w `Finish` i `ReturnIdOf`, uogólnij `HideAfterSession` na kafelek gry, dodaj gry widocznych przypięć do `GamesToAdopt`, weź tytuł z przypięcia, gdy lista go nie ma -- powrót i adopcja
- [x] `src/MediaStation.Core/Strings/strings.pl.json`, `strings.en.json` -- dodaj teksty z „Teksty” w Design Notes -- E03-REQ-23
- [x] `tests/MediaStation.Core.Tests/PinnedGamesPreferencesTests.cs`, `OrchestratorPinnedGameTests.cs` (nowe), `ShellSnapshotFactoryTests.cs`, `ShellSnapshotContractTests.cs`, `CoreMessageContractTests.cs`, `OrchestratorAddWebsiteTests.cs` -- pokryj każdy wiersz matrycy po stronie Core, `otherGameTitle` (inna gra, ta sama, brak gry, `lost`, druga przypięta gra), powrót fokusu, adopcję przy ukrytym komputerze i jawne `null` -- dowód Core
- [x] `web/shell/src/bridge.ts`, `bridge.test.ts` -- sprawdzaj nowe pola -- granica kontraktu
- [x] `web/shell/src/pinnedGame.ts` (nowy), `focus.ts`, `AppMenu.tsx`, `Placeholder.tsx`, `Tile.tsx`, `tileView.ts`, `tokens.css` -- pozycje menu z tabeli, OK według stanu, prośby i dialogi ekranu głównego, linia błędu, układ `pinned-tile` -- E03-REQ-18
- [x] `web/shell/src/computerNav.ts`, `ComputerScreen.tsx`, `SessionBar.tsx` -- menu okładki pod długim OK i podpowiedź w pustym `session-slot` przy siatce -- E03-REQ-17
- [x] `web/shell/src/settingsNav.ts`, `SettingsScreen.tsx` -- wiersz „Gra z Moonlight”, widoki `gameComputers` i `games`, wiersz „Odepnij” na stronie kafelka, tekst ukrycia gry -- E03-REQ-17
- [x] `web/shell/src/pinnedGame.test.ts` (nowy), `focus.test.ts`, `computerNav.test.ts`, `settingsNav.test.ts`, `tileView.test.ts`, `Tile.test.tsx` -- pokryj wiersze matrycy po stronie Shell -- dowód reduktorów
- [x] `web/page/edge/shell-pinned-games.edge.test.ts` (nowy) -- przypadki L3 z listy AC, w `pl` i `en` -- dowód ekranu
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- dopisz `[zbudowane, ticket 3.9, <data> (auto)]` przy zbudowanych punktach AD-24, AD-26, AD-29 i AD-30; nie zmieniaj reguł -- ślad w AD
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- zamknij wpis DW-619 z krótkim dowodem, w formie innych zamkniętych wpisów -- wpis należy do 3.9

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

Etap dev na ALDER (`B760 Pro RS/D4`), 2026-12-28. Decyzje są `(auto)`.

- Core publikuje kafelki przypiętych gier w jednym miejscu: na końcu kroku porównuje je z ostatnio wysłanymi (`_publishedPins`). Zmiana sesji, okładki albo działającej gry nie wymaga osobnego wywołania.
- Kafelek bez komputera w katalogu (`hostMissing`, `moonlightMissing`) ma `pinnedGame.computer = checking`.
- Ekran główny trzyma pierwszą prośbę o start do jej wyniku. Drugie OK przed wynikiem nie zmienia `requestId`, więc wynik pierwszego startu liczy się.
- Teksty stanów przypiętej gry są w słownikach `pl` i `en`. Kafelki aplikacji MVP nadal mają polskie teksty w kodzie Shella; ten bilet ich nie zmienia.
- Nowy klucz `settings.add.moonlightGame` daje w `en` „Game from Moonlight”; wiersz strony kafelka używa tego samego tekstu.
- Odstępstwo od listy plików w Tasks: testy Orchestratora są w `OrchestratorGameSessionTests.Pinned.cs` (klasa częściowa, wspólny harness sesji), nie w `OrchestratorPinnedGameTests.cs`. Kafelek z `ShellSnapshotFactory` sprawdza `ShellSnapshotFactoryTests.cs` (dodane po review). `TileLayout.cs` nie wymagał zmiany.
- Dwa teksty nie mają wzoru w UX: „Uruchom ponownie” / „Start again” z menu przypiętej gry oraz „Dodaj komputer w sekcji Moonlight.”.

## Plan Change Log

## Review Triage Log

### 2026-12-28 — Review pass

Cztery soczewki na ALDER. Pierwsze uruchomienie zatrzymał limit użycia; wszystkie cztery wznowiono i dokończyły. Numery: BH = blind hunter, IA = intent alignment, VG = verification gap, EC = edge case hunter.

- verdicts: 51 findings — high 0, medium 20, low 23, false 8, maybe-false 0
- findings:
  - `[low]` `[reject]` BH1 „Zakończ i uruchom nową” kończy grę dla przypiętej gry, której nie ma na liście — użytkownik potwierdza koniec w dialogu, a intencja każe startować z tytułem z przypięcia; „poprawka” dałaby opcję bez skutku. Zachowanie ma teraz test.
  - `[medium]` `[patch]` BH2 OK na widoku gier przypina grę, której przestarzały Moonlight nie pokazuje — `gamesStep` nie sprawdzał `outdated`.
  - `[medium]` `[patch]` BH3 nowa pierwsza gra albo komputer przejmuje fokus bez blokady 500 ms — `gameId`/`gameHost` `null` znaczyło „pierwszy”; teraz fokus zostaje przy tej samej pozycji.
  - `[medium]` `[patch]` BH4 start w trakcie „Rozłącz” traci odpowiedź — Shell trzymał prośbę o rozłączenie, a Core przyjmuje taki start.
  - `[false]` `[reject]` BH5 nieudany zapis z menu nie pokazuje nic — tak każe AD-26 („Miejsce wyniku”) i Design Notes.
  - `[false]` `[reject]` BH6 linia błędu zostaje po ustaniu przyczyny — Design Notes: linia stoi do następnego OK na kafelku.
  - `[medium]` `[patch]` BH7 spóźniony dialog konfliktu: dwa fokusy i dialog dla niedostępnego kafelka — nagłówek i zakładki rysowały fokus pod dialogiem, a `followHome` nie zamykał dialogu `unavailable`.
  - `[low]` `[patch]` BH8 Home przy ukrytym komputerze nie wskazuje przypiętej gry dla gry z ekranu albo adoptowanej — AD-26 każe wskazać kafelek komputera albo przypiętej gry.
  - `[low]` `[defer]` BH9 puste stany w „Gra z Moonlight” mówią o przyciskach, których widok nie ma — lista pojawia się sama po rundzie, nowe teksty wymagają UX.
  - `[low]` `[reject]` BH10 brak sprawdzenia układu nowych widoków ustawień w L3 — E03-REQ-23 mówi o kafelku i menu; widoki mają teraz testy renderu.
  - `[low]` `[patch]` BH11 testy omijają ścieżki błędów z tej listy — testy dodane razem z poprawkami.
  - `[false]` `[reject]` BH12 plan ma `in-review` i `ready-for-dev` naraz — stan w trakcie kroku; finalizacja go wyrównuje.
  - `[medium]` `[patch]` IA1 dialog otwarty po czasie daje dwa fokusy — ta sama przyczyna co BH7.
  - `[false]` `[reject]` IA2 Shell porównuje gry w `homeDialogChoice` — wybiera tylko `appId` powrotu; stan i `gameEnded` liczy Core, a Core i tak sprawdza `appId`.
  - `[low]` `[defer]` IA3 tabela komunikatów AD-26 nie ma `launchGame.appId` — zmiana architektury, do decyzji Leada (w handoffie pod Open).
  - `[false]` `[reject]` IA4 `addWebsite` zapisuje kolejność zakładki — to zaplanowane DW-619.
  - `[low]` `[reject]` IA5 L3 nie przechodzi od OK do Intentu — Intenty pokrywają testy reduktorów, `bridge` i `App`.
  - `[medium]` `[patch]` IA6 widoki „Gra z Moonlight” prawie bez testów renderu — dodane (razem z VG16–VG18).
  - `[low]` `[patch]` IA7 brak asercji dla okładki, która się nie wczytała — asercja w teście Edge.
  - `[false]` `[reject]` IA8 nieudany zapis z menu nie pokazuje nic — jak BH5.
  - `[false]` `[reject]` IA9 drugi `pinGame` w trakcie zapisu dostaje sam odpowiedź — tak każe wiersz matrycy.
  - `[low]` `[patch]` IA10 fixture testu Edge ma tytuł spoza wzoru `TEST-GAME-<n>` — zmieniony.
  - `[medium]` `[patch]` VG1 pierwszy snapshot (`ShellSnapshotFactory`) bez testu z przypięciem — test dodany, notatka w Implementation Notes poprawiona.
  - `[medium]` `[patch]` VG2 kolejność zakładki nowej strony nie jest sprawdzana — asercja na dokładne identyfikatory.
  - `[low]` `[patch]` VG3 brak testu: odpięcie innej gry nie rozłącza — test dodany.
  - `[low]` `[patch]` VG4 brak testu: ukrycie kafelka przy czekającym starcie — test dodany.
  - `[low]` `[patch]` VG5 brak testu: start w trakcie ukrywania — test dodany.
  - `[low]` `[patch]` VG6 brak testu: odpięcie w trakcie ukrywania — test dodany.
  - `[medium]` `[patch]` VG7 brak testu `FromAppId` z kafelka — test dodany.
  - `[low]` `[patch]` VG8 brak testu powrotu do okna z kafelka — test dodany.
  - `[low]` `[patch]` VG9 brak testu `stopping` — test dodany.
  - `[low]` `[patch]` VG10 brak testu ponownego pytania wszystkich komputerów — test dodany.
  - `[low]` `[patch]` VG11 brak testu adopcji gry spoza listy — test dodany.
  - `[low]` `[patch]` VG12 brak testu „Zakończ i uruchom nową” dla gry spoza listy — test dodany.
  - `[low]` `[patch]` VG13 brak testu `pinnedAppId` ukrytego kafelka — asercja dodana.
  - `[medium]` `[patch]` VG14 zegar w `App.tsx` dla `applySnapshot` bez testu — test w `App.test.tsx`.
  - `[medium]` `[patch]` VG15 linia błędu pod kafelkiem nie jest renderowana w teście — test w `Placeholder.test.tsx`.
  - `[medium]` `[patch]` VG16 powód nieaktywnego wiersza bez testu renderu — test dodany.
  - `[medium]` `[patch]` VG17 strona kafelka przypiętej gry bez testu renderu — test dodany.
  - `[medium]` `[patch]` VG18 listy komputerów i gier bez testu renderu — test dodany.
  - `[low]` `[patch]` VG19 klik na grze bez testu — test dodany.
  - `[medium]` `[patch]` EC1 OK po samoczynnym zamknięciu dialogu uruchamia grę — `applyPinnedOk` nie czytał `blockedUntil`.
  - `[medium]` `[patch]` EC2 start w trakcie rozłączenia traci odpowiedź — jak BH4.
  - `[low]` `[patch]` EC3 ukrycie komputera i przypięcia tego samego klienta gubi pierwsze — drugi zapis idzie od razu.
  - `[medium]` `[patch]` EC4 koniec gry na innym komputerze zostawia klienta odpiętej gry — warunek dotyczy tylko końca na komputerze tej gry.
  - `[low]` `[patch]` EC5 zatwierdzenie nazwy po zniknięciu przypięcia rzuca wyjątek — `TryGetValue`.
  - `[medium]` `[patch]` EC6 dialog konfliktu nad otwartym menu okładki — menu się zamyka.
  - `[medium]` `[patch]` EC7 dwa fokusy pod spóźnionym dialogiem — jak BH7.
  - `[medium]` `[patch]` EC8 OK przy przestarzałym Moonlight przypina niewidoczną grę — jak BH2.
  - `[false]` `[reject]` EC9 nieczytelny magazyn Moonlight daje `hostMissing` — komputera nie ma w katalogu, więc spec każe ten powód.
  - `[low]` `[patch]` EC10 adopcja gry z pustym tytułem na liście bierze pusty tytuł zamiast tytułu z przypięcia — `StartTitle`.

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

**Uruchomione w etapie dev (ALDER, 2026-12-28).** Każda komenda biegła na HEAD `277e4682` ze zmianami jeszcze niezacommitowanymi. Logi: `%TEMP%\mediastation-briefs\3.9-dev-<nazwa>.log`.

| Log | Komenda | Kod | Wynik |
|---|---|---|---|
| — | `git merge-base --is-ancestor 3c4789d6 HEAD` | 0 | baza jest przodkiem |
| — | `dotnet build src/MediaStation.Core -p:SkipWebBuild=true` | 0 | 0 ostrzeżeń |
| — | `dotnet build tests/MediaStation.Core.Tests -p:SkipWebBuild=true` | 1, potem 0 | błąd kompilacji testu, poprawiony |
| `contracts-1`, `contracts-2` | `npm run contracts` | 0 | |
| `typecheck-1` | `npm run typecheck` | 2, potem 0 | błędy typów, poprawione |
| — | `npx vitest run shell/src` i pojedynczy plik (bez mutexu, odstępstwo od briefu) | 0 | 804 i 40 zielonych |
| `test-1` | `npm test` | 1 | 7 czerwonych z 3080 (lista niżej) |
| `test-2`, `test-3` | `npm run typecheck && npm test` | 2 | błędy typów, testy nie ruszyły |
| `test-4` | `npm run typecheck && npm test` | 0 | 3145 zielonych |
| `test-5` | `dotnet test` `OrchestratorGameSessionTests` | 2 | 3 czerwone |
| `test-6` | jak `test-5` | 0 | 166 zielonych |
| `test-7` | `dotnet test tests/MediaStation.Core.Tests --filter "Category!=Desktop"` | 2 | 16 czerwonych |
| `test-8` | jak `test-7` | 1 | błąd kompilacji testu |
| `test-9` | jak `test-7` | 0 | 8473 zielonych |
| `test-10` | jak `test-5` | 0 | 167 zielonych |
| `test-11` | `npm run build:shell && npx vitest run --config vitest.edge.config.ts page/edge/shell-pinned-games` | 1 | 4 czerwone |
| `test-12`, `test-13` | sam krok `vitest` z `test-11` | 1 | po 2 czerwone |
| `test-14` | sam krok `vitest` z `test-11` | 0 | 4 zielone, 62 zrzuty w `artifacts/l3-pinned/` |
| `test-15` | `dotnet test --filter "Category!=Desktop"` | 0 | 9252 zielonych |
| `test-16` | jak `test-5`, po 3 nowych testach | 0 | 170 zielonych |
| `test-17` | `npm run contracts; if ...` | 1 | zła składnia dla `cmd`, testy nie ruszyły |
| `test-18` | `npm run contracts && npm run typecheck && npm test` | 0 | 3145 zielonych |
| `test-19` | `npm run build:shell && npm run test:edge` | 0 | 212 zielonych, w tym 4 z `shell-pinned-games` |
| — | `git diff --stat 277e4682 -- src/MediaStation.App` | 0 | brak zmian |
| `test-20` | `dotnet test tests/MediaStation.Core.Tests` (`OrchestratorGameSessionTests`, `ShellSnapshotFactoryTests`, `OrchestratorAddWebsiteTests`), po review | 2 | 1 czerwony z 236 |
| `test-21` | jak `test-20` | 0 | 236 zielonych |
| `test-22` | `npm run contracts && npm run typecheck && npm test`, po review | 0 | 3160 zielonych |
| `test-23` | `npm run build:shell && npm run test:edge`, po review | 1 | 1 czerwony z 212 (przyczyna poza kodem) |
| `test-24` | `npm run test:edge`, jedno powtórzenie | 0 | 212 zielonych |
| `test-25` | `dotnet test --filter "Category!=Desktop"`, po review | 0 | 9269 zielonych |

Czerwone testy po kolei. Wszystkie wynikały ze zmian tego biletu (kod, test albo stary oczekiwany kontrakt) i są zielone w późniejszym przebiegu.

- `test-1`: `ComputerScreen` „keeps the empty place of the bar without a session”; `Placeholder` „draws the same HTML for each tab, but for the text of an empty tab”; `SettingsScreen` „offers "Windows app" and "Website" on the subpage of a new tile, with one focus”; `bridge` „accepts a snapshot with a known unavailableReason or null…” i „takes a computer or null…”; `focus` „snapshot z shellOsk zamyka menu i nie rusza reszty fokusu…”; `settingsNav` „the subpage of a new tile starts on "Windows app"…”.
- `test-5`: `A_new_name_shows_at_once_and_an_empty_one_gives_the_clean_title_of_the_game`, `A_pin_writes_once_and_the_tile_then_stands_last_on_the_Game_tab`, `Without_the_computer_or_without_Moonlight_the_tile_says_why`.
- `test-7`: `CoreMessageContractTests.The_messages_of_the_screen_of_a_computer_have_their_envelopes`; `MoonlightHomeRegressionTests.The_home_screen_of_a_home_without_computers_is_the_same_as_before`; `OrchestratorAddWebsiteTests.A_new_page_is_written_and_then_known_to_the_hosts_and_the_screens`, `.The_name_of_the_user_is_kept_and_a_taken_id_is_drawn_again`; `OrchestratorSettingsTests.Every_app_type_has_a_settings_kind`, `.No_setting_change_ends_a_process_or_changes_a_window`; `PreferencesStoreTests.The_home_screen_after_the_migration_is_the_one_from_before_the_change`; `ShellSnapshotContractTests` (`Content_title_is_followed_by_the_unavailable_reason_and_round_trips`, `Envelope_wraps_snapshot`, `Missing_icon_serializes_as_explicit_null_and_round_trips`, `Placeholder_screen_serializes_apps_and_focus_request`, `Schema_describes_apps_and_focus_request`, `The_computer_of_a_tile_has_its_session_or_an_explicit_null`, `Unavailable_reason_serializes_as_camel_case_and_round_trips` ×2); `TilePreferencesTests.Without_a_hidden_tile_the_first_snapshot_is_the_one_from_before_the_change`.
- `test-20`: `A_replace_starts_a_pinned_game_that_left_the_list` — test nie potwierdzał najpierw konfliktu; poprawiony.
- `test-23`: `harness.edge.test.ts` „says alive for a real Edge whose socket the client closes with a call in flight” — log: `Edge cleanup failed: the Edge process 42512 did not exit; socket code 1000; … alive`. Przyczyna poza kodem biletu: proces Edge nie wyszedł w limicie pod obciążeniem (istniejący wpis DW-484). Jedno powtórzenie (`test-24`) jest zielone.
- `test-11`: 4 przypadki `shell-pinned-games.edge.test.ts` (stany kafelka i menu okładki, `pl` i `en`); `test-12` i `test-13`: 2 przypadki menu okładki, `pl` i `en`.

### Merge of master 2026-12-28

Sesja dev #2 na ALDER (`B760 Pro RS/D4`). Commit merge: `97908a40` (rodzice: `7a84de24` z tej gałęzi i `69101098` z `master`, już z 3.11). Baza `3c4789d6` jest przodkiem HEAD (kod 0).

**Konflikty** (lista: `%TEMP%\mediastation-briefs\3.9-dev-2-conflicts.txt`). Kod scalił się bez konfliktów.

- `architecture-mediastation.md`: jeden blok z dwiema liniami. Linia „Brak Moonlight” jest z gałęzi (znacznik 3.9), a linia „Argument hosta” z `master` (znacznik 3.11).
- `deferred-work.md`: zostały obie strony. Najpierw stoją DW-675 – DW-678 z `master` bez zmian, potem DW-NEW-3.9-1 – 3. Statusy nie kolidują: `master` zamknął DW-637 i DW-638, a gałąź DW-619. Porównanie wpis po wpisie z obiema stronami: 672 wpisy, 0 różnic.

Przed commitem merge: `git diff --name-only --diff-filter=U` był pusty, `git diff --check` dał kod 0, a `git grep` nie znalazł znaczników konfliktu.

**Przegląd:** nie biegł. Oba pliki z konfliktem leżą w `_bmad-output/`.

**Komendy.** Pełne wyjście: `%TEMP%\mediastation-briefs\3.9-dev-2-<nazwa>.log`. Przebiegi biegły pod mutexem bramki.

| Log | Commit | Komenda | Kod | Wynik |
|---|---|---|---|---|
| `test-1` | `97908a40` | `dotnet test --filter "Category!=Desktop"` | 2 | 1 czerwony z 9354 |
| `contracts` | `97908a40` | `npm run contracts` | 0 | |
| `typecheck` | `97908a40` | `npm run typecheck` | 0 | |
| `test-2` | `97908a40` | `npm test` | 0 | 3173 zielone |
| `build-shell` | `97908a40` | `npm run build:shell` | 0 | |
| `test-3` | `97908a40` | `npm run test:edge` | 0 | 212 zielonych |
| `test-4` | `61f18d1e` | `dotnet test --filter "Category!=Desktop"`, jedno powtórzenie | 0 | 9354 zielone |

`npm ci` nie biegł, bo lockfile się nie zmienił. `git diff master HEAD -- src/MediaStation.App` jest pusty. Pełny gate nie biegł (biegnie przy scaleniu). Punkty żywe: `not-applicable`, `live checks off`.

**Czerwony test w `test-1`:** `MoonlightCatalogGamesTests.A_content_that_is_no_cover_is_not_written_and_the_known_cover_stays(content: "page")`. To wyścig z 3.11, nie skutek scalenia: adapter wysyła odpowiedź przed wpisem `moonlightCoversMissing`, a test czyta log zaraz po odpowiedzi. Kod i test są takie same jak na `master`. Wpis DW-NEW-3.9-4 (commit `61f18d1e`, tylko `deferred-work.md`); powtórzenie jest zielone.

## Auto Run Result

Status: built

Etap dev na ALDER (`B760 Pro RS/D4`), 2026-12-28. Ran `bmad-build-auto` (route `full`, review `thorough`).

**Zrobione:** przypięte gry z Moonlight stoją na zakładce Game jako kafelki `game-…`. Użytkownik przypina je z menu okładki albo z „Dodaj kafelek”, „Gra z Moonlight”. Jedno OK startuje grę albo wraca do okna. Menu kafelka ma „Rozłącz”, „Zakończ grę”, „Uruchom ponownie” i „Odepnij” według stanu. Nazwa, ukrycie, kolejność i odpięcie działają od razu. DW-619 jest zamknięty.

**Pliki:**
- Core `Config/`: `preferences.json` z `pinnedGames`, kolejność zakładki, pierwszy snapshot (`PinnedGameTile.cs`).
- Core `Orchestrator/`: nowy `Orchestrator.PinnedGames.cs` (przypięcie, odpięcie, stan kafelka); zmiany w sesji gry, ustawieniach i klawiaturze.
- Core `Contracts/`, `Strings/`: nowe pola i teksty `pl` i `en`.
- Shell: nowy `pinnedGame.ts`; zmiany w `focus.ts`, `settingsNav.ts`, ekranach i stylach.
- Testy xUnit, vitest i L3 (`shell-pinned-games.edge.test.ts`); znaczniki w architekturze i wpisy w `deferred-work.md`.
- `src/MediaStation.App` bez zmian.

**Review (4 soczewki):** 51 uwag. 38 poprawek (w tym testy), 2 odłożone, 11 odrzuconych z powodem w „Review Triage Log”. Poprawione uwagi: high 0, medium 20, low 18 (część uwag to ten sam błąd).

- Poprawki w kodzie: OK na widoku gier przy przestarzałym Moonlight; fokus na listach bez blokady; start w trakcie rozłączenia; dialog po czasie i dwa fokusy; OK po zamknięciu dialogu; dialog nad menu okładki; Home przy ukrytym komputerze; dwa ukrycia jednego klienta; koniec gry na innym komputerze przy odpięciu; wyjątek przy zatwierdzeniu nazwy; pusty tytuł przy adopcji.
- Odłożone: teksty pustych stanów w „Gra z Moonlight” (low); `launchGame.appId` w tabeli AD-26 (low). Osobno, poza review: DW-NEW-3.9-1 (kafelki MVP po polsku w `en`, medium, `backlog`).
- Odrzucone: BH1, BH5, BH6, BH10, BH12, IA2, IA4, IA5, IA8, IA9, EC9 — powody w logu.

**Follow-up review:** zalecane (`true`). Poprawiono więcej niż jedną uwagę `medium`. Ryzyko: reguły fokusu i blokady 500 ms w Shellu przy spóźnionych odpowiedziach oraz wyścigi ukrycia, odpięcia i końca gry w Core. Poprawki po review mają testy, ale nie miały drugiego przeglądu.

**Weryfikacja:** tabela w `## Verification`. Ostatnie przebiegi są zielone: .NET 9269, vitest 3160, Edge 212. Pełny gate nie biegł (biegnie przy scaleniu). Punkty żywe: `not-applicable`, `live checks off`.

**Ryzyka, które zostają:**
- Nic nie biegło na prawdziwym Moonlight ani na UM760; to akceptacja epiki.
- 3.11 biegnie równolegle i może dotykać tych samych plików; scala je Epic Lead.
- „Uruchom ponownie” i „Dodaj komputer w sekcji Moonlight.” nie mają wzoru w UX.

## Independent review

Etap review na ALDER (`B760 Pro RS/D4`), 2026-12-28. Przegląd `bmad-review` diffu `3c4789d6..a7c859a6` bez pliku planu. Trzy soczewki: adversarial (A), edge-case-hunter (E), verification-gap (V). Soczewki redakcyjne pominięte: treść to kod. Decyzje są `(auto)`.

41 uwag: 30 `patch`, 2 `defer`, 9 `reject`. Uwagi o tej samej przyczynie stoją w jednym wierszu.

| Uwaga | Waga | Decyzja | Treść i powód |
|---|---|---|---|
| A1, E1, E2 | medium | patch | Kafelek albo dialog znika pod fokusem, a OK na innym rodzaju kafelka nie czeka 500 ms. Blokada działa teraz na całym ekranie głównym, także dla kliku. |
| A2, E3 | medium | patch | `focusRequest` zamyka menu albo dialog i przenosi fokus bez blokady. Blokada działa, gdy było otwarte menu albo dialog, i gdy cel to przypięta gra. Zwykły `focusRequest` kafelka MVP działa bez zmian. |
| A3, E4, V13 | medium | patch | „Rozłącz” albo „Zakończ grę” w trakcie startu nadpisuje prośbę, więc konflikt albo „komputer wyłączony” ginie. |
| A7, E8 | medium | patch | Odpięcie w trakcie „Zakończ grę”, które się nie uda, zostawia klienta. Core rozłącza go po nieudanym końcu. |
| A8, E11 | medium | patch | Przypięcie pokazane ponownie przy ukrytych komputerach ma stary stan do 20 s. Nowy komputer w zbiorze zaczyna rundę. |
| A9 | medium | patch | Home z gry nie stawia fokusu na kafelku z `fromAppId` (AD-26). Dotyczy tylko kafelka komputera i przypiętej gry. |
| E5 | low | patch | Błąd po „Wróć do działającej gry” stoi pod złym kafelkiem. |
| E6 | low | patch | Dialog konfliktu dla kafelka, którego już nie ma. Prośba znika z kafelkiem. |
| E12, E13 | low | patch | Konflikt i `otherGameTitle` nie znają nazwy przypiętej gry spoza listy. |
| E14 | low | patch | Przypięcie gry z `gameId` ≤ 0 zapisuje wpis, który odczyt odrzuca. |
| V1–V11 | low | patch | Brak testów dla reguł z tego biletu. Testy dodane. |
| V12 | low | patch | Nazwa testu długiego OK na okładce mówiła starą regułę. |
| A4 | medium | defer | DW-NEW-3.9-2. Kolejność stanów jest w tabeli planu, a zmiana dotyka też kafelka komputera i menu. |
| A6 | medium | defer | DW-NEW-3.9-3. Matryca każe „zero `StopApp`” przy odpięciu w trakcie startu, więc potrzebna jest decyzja. |
| A5 | — | reject | Nieudany zapis z menu nie daje linii. Tak każe AD-26 („Miejsce wyniku”). |
| A10 | — | reject | Linia błędu stoi do następnego OK. Tak każą Design Notes. |
| A11 | — | reject | Spóźnione „komputer wyłączony” otwiera ekran komputera. Design Notes wyłączają tylko przypadek innego otwartego ekranu, a OK czeka 500 ms. |
| A12 | low | reject | Odpięcie nie odpowiada na czekające ukrycie. Tak działa też `OnRemoveTile`, a skutek wymaga nieudanego zapisu. |
| A13, E7, E9 | low | reject | Okno jednego zapisu pliku. Shell nie daje wtedy „Przypnij”, a start przy odpięciu ma w matrycy ten sam wynik. |
| E10 | — | reject | `hostMissing` przy nieczytelnym magazynie: komputera nie ma w katalogu, więc plan każe ten powód. |
| E15 | low | reject | Komputer znika z katalogu przy grze na pierwszym planie. Magazynu nikt wtedy nie czyta. |

**Weryfikacja (ALDER, 2026-12-28).** Logi: `%TEMP%\mediastation-briefs\3.9-review-test-<k>.log`.

| k | Commit | Komenda | Kod | Wynik |
|---|---|---|---|---|
| 1 | przed `a63c9674` | `npm run typecheck`, `npx vitest run shell/src` | 0 | 897 zielonych |
| 2 | przed `a63c9674` | `dotnet test` `OrchestratorGameSessionTests` | 0 | 192 zielone |
| 3 | `a63c9674` | `npm run contracts`, `npm run typecheck`, `npm test` | 0 | 3173 zielone |
| 4 | `a63c9674` | `npm run build:shell`, `npm run test:edge` | 1 | 4 czerwone z 212 |
| 5 | `a63c9674` | `dotnet test --filter "Category!=Desktop"` | 0 | 9279 zielonych |
| 6 | `e5227e73` | jak 3 | 0 | 3173 zielone |
| 7 | `e5227e73` | jak 4 | 0 | 212 zielonych |

Czerwone testy w przebiegu 4, wszystkie z poprawek tego przeglądu:

- `shell-settings.edge.test.ts` „draws the row of an own website tile in pl / en with its kind and one icon (ticket 2.1)”: blokada trzymała OK także po ruchu strzałką. Poprawiony kod: ruch fokusu przez użytkownika kończy blokadę.
- `shell-pinned-games.edge.test.ts` „shows each state of a pinned tile and its menu in pl / en at the three scales”: test naciskał OK od razu po `focusRequest` na przypiętą grę. Nowa reguła każe czekać 500 ms, więc test czeka.

`e5227e73` zmienia tylko `web/`, więc przebieg 5 obowiązuje dalej. `src/MediaStation.App` bez zmian. Pełny gate nie biegł (biegnie przy scaleniu). Punkty żywe: `not-applicable`, `live checks off`.
