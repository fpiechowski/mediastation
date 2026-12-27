---
title: 'Ekran komputera pokazuje gry z okładkami'
type: feature
ticket: '4'
created: '2026-12-27'
status: built
baseline_revision: '4ec0afca8d43210b1d917ec1742de6551b0616bf'
route: full
route_source: pinned
risk: medium
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: true
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/mockups/key-moonlight-game.html
warnings: []
deferred: ['DW-NEW-3.4-1', 'DW-NEW-3.4-2', 'DW-NEW-3.4-3']
---

<intent-contract>

## Intent

**Traces:** E03-REQ-02, E03-REQ-07, E03-REQ-08, E03-REQ-09, E03-REQ-04, E03-REQ-23, OKR-2, INV-1, INV-4, INV-8

**Problem:** OK na kafelku komputera nic nie robi. Użytkownik wybiera grę w oknie Moonlight, którego pilot nie prowadzi dobrze.

**Approach:** OK na kafelku otwiera ekran komputera z siatką okładek. Nowy komunikat `moonlight` niesie komputery, ich stan i gry. Port katalogu czyta gry i zapisuje okładki w `data\images\`. Ekran wchodzi do drogi odczytu z biletu 3.2. Produkcja nie ma jeszcze czytnika gier, więc całość działa na sztucznym katalogu.

## Boundaries & Constraints

**Always:**
- INV-1, INV-4 i INV-8. Obowiązują AD-4, AD-14, AD-16, AD-24, AD-25, AD-26, AD-29 i AD-30.
- Czas i korelacja należą do Core. Shell dostaje jeden zegar do reguły 500 ms jako parametr.
- Pole z obrazkiem to `ImageRef` albo jawne `null`. Na dysku stoi sama nazwa pliku. App nie usuwa pliku z `data\images\`.
- Nazwa komputera, tytuł gry, adres i klucz nie trafiają do logu, do `ToString()` ani do fixture'ów. Testy mają zmyślone nazwy `TEST-PC-<n>`.
- W plikach wspólnych z biletem 2.7 są tylko dopisane linie: `Orchestrator.Preferences`, `.Programs`, `.Settings`, Core `Config`, `ProgramMessages`, `AvailabilityPort`, `HostSession`, `ProcessAppHost`, `Hosts/Native/*`, `Hosts/Programs/*`, `Platform/Window`, `CompositionRoot`. Bilet 2.7 scala się pierwszy, a konflikt rozwiązuje 3.4.
- Teksty pochodzą ze słowników `pl` i `en`.

**Never:**
- Start gry, pasek sesji, pole działającej gry w `moonlight` i `gameResult`: 3.6. Rozłączenie i koniec gry: 3.7.
- Sekcja Moonlight, `refreshHosts` bez `hostId`, odczyt magazynu po powrocie przez Home, brak Moonlight i stary Moonlight: 3.8.
- Przypięcie, menu okładki i podpowiedź o przypinaniu: 3.9.
- Czytnik magazynu: 3.10. Czytnik `list --csv` i prawdziwe okładki: 3.11. Reguła jednego klienta: 3.12.
- Zmiana w `Hosts/Moonlight/`, `apps.json`, `input.json`, `settings.json` i w danych Moonlight.
- Druga kopia kodu zapisu obrazka, timer w Shell, który pyta komputery, i zmiana architektury poza dopiskiem o zbudowaniu.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E03-REQ-07 | Otwarcie i powrót | OK na `host-…`, potem Wstecz | `viewChanged{computer, hostId}`; powrót na ten kafelek i `viewChanged{home, game}` | Komputera nie ma w `moonlight`: OK nic nie robi |
| E03-REQ-07 | Siatka | gra ukryta, gra bez okładki, tytuł ze znakiem U+200B | ukrytej nie ma; tytuł na gradiencie; tytuł bez tego znaku | Pusty tytuł po czyszczeniu: pusta nazwa, gra zostaje |
| E03-REQ-07 | Gra znika z listy | fokus na tej grze | fokus na sąsiedniej okładce; OK i klik nic nie robią przez 500 ms | Lista jest pusta: tekst pustej listy |
| E03-REQ-04 | Lista zapamiętana | otwarcie, odczyt trwa | siatka od razu i „Odświeżam listę…” | Odczyt nieudany: siatka zostaje, błąd stoi w linii |
| E03-REQ-08 | Pierwszy odczyt | brak zapamiętanych gier | „Czytam listę gier…”, bez fokusu; potem siatka z fokusem na pierwszej okładce | Błąd: „Nie udało się wczytać gier” i dwa przyciski |
| E03-REQ-08 | Wpis `114514` | odczyt daje ten wpis | `listDenied`; wpisu nie ma na ekranie ani w pamięci | Zapamiętane gry zostają |
| E03-REQ-08 | Pusta lista | odczyt `ok` z zerem gier | tekst pustej listy; Wstecz i Home działają | — |
| E03-REQ-08 | Wyłączony, niesparowany | stan `off` albo `unpaired` przy otwarciu | komunikat stanu i jego przyciski, także gdy są zapamiętane gry | — |
| E03-REQ-08 | Komputer odpowie | komunikat `off`, potem `on` | siatka z fokusem na pierwszej okładce, OK pominięte 500 ms | Brak gier: najpierw „Czytam listę gier…” |
| E03-REQ-08 | Komputer przestaje odpowiadać | otwarta siatka, potem `off` | zmienia się tylko linia; siatka i fokus zostają | — |
| E03-REQ-08 | „Sprawdź ponownie” | brak zapytania; zapytanie w toku; dwa razy pod rząd | pytanie tylko do tego komputera; drugiego nie ma; „Sprawdzam…”, przyciski zostają | Nieznany `hostId` albo niewidoczny ekran: `IgnoredIntent` |
| E03-REQ-02 | Runda na ekranie komputera | sztuczny czas | rundy w 0, 20 i 40 s; „Sprawdź ponownie” ich nie przesuwa | Wyjście, aplikacja na wierzchu i wygaszenie: brak rundy |
| E03-REQ-09 | „Otwórz Moonlight” | kafelek całej aplikacji ukryty | start tego wpisu; Home i koniec okna wracają na ekran komputera | Stan `Failed`: restart wpisu. `Stopping`: `IgnoredIntent` |
| E03-REQ-09 | Home bez tego okna | ekran komputera na wierzchu | ekran główny, fokus na kafelku komputera | Nowy `focusRequest` innej aplikacji też zamyka ekran |
| E03-REQ-04 | Drugi odczyt tej samej listy | te same okładki; potem bez jednej gry | zero plików dodanych i usuniętych | Zapis nieudany: okładka `null` |
| E03-REQ-07 | Okładka bez pliku | brak pliku przy starcie; plik znika później | `null`; potem tytuł na gradiencie i jedno żądanie na adres | Obrazek bez hosta albo z nieznanym hostem: Shell odrzuca komunikat |

</intent-contract>

## Code Map

**Core**
- `src/MediaStation.Core/Orchestrator/Orchestrator.Moonlight.cs` -- warunek `ComputersShow`, `OnViewChanged`, `PlanMoonlight` (ostatnia część każdego kroku), `PlanRound`, klasa `Computer` (`Known`, `AskCmdId`, `Checking`, `Settled`, `Project()`). Tu wchodzą gry i `refreshHosts`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs` -- `Handle` (ok. linii 323) i `OrchestratorResult`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Launch.cs` -- `OnLaunchApp`: kontrola ukrycia stoi przed resztą. Resztę wydziel do wspólnej metody. `Orchestrator.Stop.cs`, `OnStop(appId, restart: true)` -- wyjście z `Failed`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Home.cs` -- `OnAction` dodaje Home do `Actions`; `LeaveByBack` tworzy Action `home`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Failures.cs` -- `EnterNotRunning` i `EnterFailed` dają `FocusRequest(app.AppId)` przy końcu z pierwszego planu. Bez zmian.
- `src/MediaStation.Core/Contracts/` -- `Action.cs`, `MoonlightMessages.cs`, `MessageTypes.cs`, `Envelope.cs`, `ContractJson.cs` (`ExportSchemas`), `ImageRef.cs`; wzór komunikatu: `ProgramMessages.cs`.
- `src/MediaStation.Core/Moonlight/MoonlightComputer.cs` -- `MoonlightGame(Id, Title)` i `MoonlightComputer`. `src/MediaStation.Core/Ports/Ports.cs:237` -- `IMoonlightCatalog`.
- `src/MediaStation.Core/Strings/strings.pl.json`, `strings.en.json` -- użyj ponownie `tile.chip.computerOff`, `tile.chip.unpaired`, `tile.line.checking`, `tile.line.computerOn`, `tile.line.unpaired`.

**App**
- `src/MediaStation.App/Hosts/Catalog/MoonlightCatalog.cs` -- `Read` i `AskOneAsync` dają jedną odpowiedź w `finally`; `Remember`, `Same`, `_gate`, `_closing`, `_time`. `MoonlightCatalogFile.cs` -- pamięć, `schemaVersion` 1. `IMoonlightStoreReader.cs` -- wzór wymiennego czytnika.
- `src/MediaStation.App/Hosts/Programs/ProgramImages.cs` (`Save`) i `ProgramRules.IconFile` (nazwa = SHA-256 treści) -- użyj, nie zmieniaj.
- `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs:541-549` (publikacja), `CommandRouter.cs:218-225`; `src/MediaStation.App/Shell/ShellOutbox.cs`, `ShellBridge.cs:203` (odpowiedź na `ready`), `ShellMessageGate.cs`.
- `src/MediaStation.App/CompositionRoot.cs:311-314` (pamięć przed pierwszym snapshotem), `:405-411` (pętla), `:553` (katalog). `DataPaths.Images`.

**Shell i testy**
- `web/shell/src/focus.ts` -- `applyAction` (gałąź `ok`, komentarz „ticket 3.4”), `applyFocusRequest`, `applySnapshot`, `viewOf`, `applyClick`. `settingsNav.ts` -- wzór czystego reducera. `App.tsx` -- `connectBridge` i efekt `viewChanged`. `bridge.ts` -- strażniki i `IntentPayloads`.
- `web/shell/src/useImage.ts` i `tileView.ts` (`imageUrl`) -- adres i pamięć nieudanych adresów; bez zmian. `layout.ts`, `tokens.css` (`.page-status`, `--apps-top`), `Placeholder.tsx`, `Header.tsx`.
- `web/page/edge/shell-steps.ts` (`open` z `images`), `shell-programs.edge.test.ts` (PNG w teście, host `images`, CSP), `shell-computers.edge.test.ts` (test mówi dziś, że OK nic nie wysyła: zmień).
- `tests/MediaStation.Core.Tests/` -- `OrchestratorMoonlightTests`, `MoonlightCatalogTests`, `MoonlightPrivacyTests`, `CoreMessageContractTests`, `CommandRouterTests`, `ShellMessageGateTests`, `ShellOutboxTests`, `ShellSettingsBridgeTests`, `OrchestratorLoopTests`, `CompositionRootStartupOrderTests`, `OrchestratorTestSupport`.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Moonlight/MoonlightComputer.cs` -- dodaj do `MoonlightGame` pola `Hidden = false` i `Cover = null` (sama nazwa pliku) -- stara pamięć dalej się czyta.
- [x] `src/MediaStation.Core/Moonlight/MoonlightGameList.cs` (nowy) -- czyste reguły: stała id `114514`, odrzucenie wpisu i znak odmowy, usunięcie powtórzonych id, czyszczenie tytułu (kategorie Cf, Cc, Zl, Zp, potem `Trim`) -- jedno miejsce dla odczytu, ekranu i kafelka.
- [x] `src/MediaStation.Core/Contracts/MoonlightMessages.cs`, `Action.cs`, nowy `ShellMoonlight.cs`, `MessageTypes.cs`, `Envelope.cs`, `ContractJson.cs` -- dodaj kontrakty z Design Notes, ich eksport i zastrzeżoną nazwę `moonlight` -- AD-16.
- [x] `src/MediaStation.Core/Ports/Ports.cs` -- dodaj `IMoonlightCatalog.ReadGames(ReadMoonlightGames)` -- Core nie zna sposobu odczytu.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Moonlight.cs`, `Orchestrator.cs` -- rozszerz warunek o widok `computer`; dodaj odczyt gier, `refreshHosts` i projekcję `moonlight` -- reguły w Design Notes.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Launch.cs`, `Orchestrator.Home.cs` -- dodaj `openMoonlight` i `fromAppId` -- AD-26, „Home i powrót do miejsca startu”.
- [x] `src/MediaStation.App/Hosts/Catalog/IMoonlightGamesReader.cs` i `MoonlightCovers.cs` (nowe), `MoonlightCatalog.cs`, `MoonlightCatalogFile.cs` -- odczyt gier z terminem 30 s, zapis okładek przez `ProgramImages.Save`, scalenie z pamięcią, wpisy logu.
- [x] `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs`, `CommandRouter.cs`, `Shell/ShellOutbox.cs`, `ShellBridge.cs`, `ShellMessageGate.cs`, `CompositionRoot.cs` -- droga komend, Intentów i `moonlight`; czytnik gier w produkcji to `null`.
- [x] `src/MediaStation.Core/Strings/strings.pl.json`, `strings.en.json` -- dodaj teksty z Design Notes.
- [x] `web/shell/src/computerNav.ts` (nowy), `focus.ts`, `bridge.ts`, `App.tsx` -- reducer ekranu, strażnik `moonlight`, Intenty i `viewChanged` z `hostId`.
- [x] `web/shell/src/ComputerScreen.tsx` (nowy), `layout.ts`, `tokens.css` -- nagłówek, linia stanu, siatka i komunikaty według DESIGN `cover-tile`, `cover-grid`, `page-status`.
- [x] `tests/MediaStation.Core.Tests/OrchestratorMoonlightTests.cs` -- uruchom testy drogi odczytu dla obu widoków (`[Theory]`) -- ten sam dowód co dla zakładki Game.
- [x] `tests/MediaStation.Core.Tests/OrchestratorComputerScreenTests.cs`, `MoonlightGameListTests.cs`, `MoonlightCatalogGamesTests.cs` (nowe) -- wiersze matrycy dla Core i App; testy App na folderze tymczasowym.
- [x] `tests/MediaStation.Core.Tests/` -- uzupełnij testy kontraktów, prywatności, bramki, routera, pętli, outboxa, mostu i startu wymienione w Code Map.
- [x] `web/shell/src/computerNav.test.ts`, `ComputerScreen.test.tsx` (nowe), `focus.test.ts`, `bridge.test.ts`, `App.test.tsx`, `layout.test.ts` -- wiersze matrycy dla Shell.
- [x] `web/page/edge/shell-computer-screen.edge.test.ts` (nowy), `shell-computers.edge.test.ts` -- L3 w `pl` i `en`, w trzech skalach, z CSP; zrzuty w `artifacts/l3-computer-screen/`.
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- dopisz `[zbudowane, ticket 3.4, <data> (auto)]` przy zbudowanych punktach AD-26, AD-29 i AD-30, z nazwą części, która zostaje dla 3.6, 3.8 i 3.9.

**Acceptance Criteria:**
- E03-REQ-07: WHEN użytkownik naciśnie OK na kafelku komputera, the system shall pokazać ekran z nazwą tego komputera.
- E03-REQ-07: WHEN użytkownik naciśnie Wstecz na tym ekranie, the system shall pokazać zakładkę Game z fokusem na kafelku tego komputera.
- E03-REQ-07: WHEN ekran komputera się otworzy, the system shall poprosić katalog o gry tylko tego komputera i tylko raz.
- E03-REQ-07: WHILE ekran pokazuje siatkę, the system shall trzymać kolejność gier z katalogu.
- E03-REQ-02: WHILE ekran komputera jest widoczny, the system shall pytać komputery w tym samym rytmie co na zakładce Game.
- E03-REQ-02: WHEN użytkownik przejdzie z zakładki Game na ekran komputera przed upływem 20 s, the system shall zachować termin następnej rundy.
- E03-REQ-08: WHILE lista gier jest w stanie błędu albo odmowy bez zapamiętanych gier, the system shall pokazywać [Spróbuj ponownie] z fokusem i [Otwórz Moonlight].
- E03-REQ-08: WHEN użytkownik wybierze [Spróbuj ponownie], the system shall przeczytać gry jeszcze raz.
- E03-REQ-09: IF kafelek całej aplikacji jest ukryty, THEN the system shall zostawić go ukrytym po starcie okna Moonlight.
- E03-REQ-04: WHEN katalog zapisze nowe pliki okładek, the system shall dodać do logu jeden wpis z ich liczbą i średnim rozmiarem w bajtach.
- E03-REQ-04: IF wszystkie okładki są już na dysku, THEN the system shall nie dodać tego wpisu.
- E03-REQ-23: WHILE Shell pracuje w skali 1, 1,5 albo 3, the system shall rysować okładkę 600×800 bez powiększania jej pikseli.
- E03-REQ-23: WHILE język to `pl` albo `en`, the system shall pokazywać teksty ekranu bez obcięcia; tylko nazwa gry i tytuł na gradiencie mają wielokropek.
- INV-4: IF gier nie da się przeczytać, THEN the system shall dać na tym ekranie drogę do okna Moonlight.
- INV-1: WHEN katalog poda nową listę gier, the system shall pokazać ją bez restartu.
- INV-8: IF katalog nie zna żadnego komputera, THEN the system shall nie wysłać `moonlight` i zostawić ekran główny bez zmian.
- OKR-2: WHEN użytkownik otworzy ekran komputera z zapamiętaną listą, the system shall pokazać siatkę bez okna Moonlight.

## Implementation Notes

- note 6: Ekran komputera z 3.4 nie ma pola działającej gry w `moonlight`. OK na okładce nic nie robi. Miejsce paska sesji (96 px na `tabs-top`) jest puste. Bilet 3.6 dodaje te trzy rzeczy.
- note 8: `refreshHosts` z 3.4 ma wymagane `hostId`. Bilet 3.8 robi z niego pole opcjonalne.
- note 11: Czytnik gier implementuje `IMoonlightGamesReader`. Produkcja dostaje dziś `null`. Pomiar rozmiaru prawdziwych okładek należy do 3.11.

Implementacja (2026-12-27, ALDER):

- Shell: stan ekranu i reguły stoją w `web/shell/src/computerNav.ts`. `FocusState` trzyma ostatni `moonlight`, otwarty ekran (`computer`) i ostatnio wybraną grę każdego komputera (`lastGames`).
- (auto) Otwarcie ekranu stawia fokus na ostatnio wybranej grze (EXPERIENCE, „Fokus startowy”). Przejście z komunikatu w siatkę stawia go na pierwszej okładce (EXPERIENCE, „Otwarty ekran komputera…”).
- (auto) Gdy fokusowana gra znika, fokus idzie na okładkę, która stoi teraz na jej miejscu, a za końcem listy na ostatnią.
- (auto) Okno siatki zaczyna się 24 px nad `apps-top`, więc ring pierwszego wiersza jest cały, a pas paska sesji zostaje pusty. Siatka przesuwa się najmniej, jak trzeba, żeby wiersz z fokusem i nazwą mieścił się w title-safe.
- (auto) `fromAppId` ma też Home w trybie klawiatury ekranowej (`Orchestrator.Osk.cs`).
- Niespodzianka: oba projekty testów linkują pliki App pojedynczo, więc `IMoonlightGamesReader.cs` i `MoonlightCovers.cs` są dopisane w obu `.csproj`.
- Funkcja `png` z L3 listy programów przeszła do `web/page/edge/shell-steps.ts`; nowy test L3 jej używa.
- Komentarze w `shell-computers.edge.test.ts` mówią teraz, że OK nic nie wysyła tylko bez komunikatu `moonlight`.
- AD-30: ten bilet nie buduje żadnego punktu tej decyzji, więc nie ma w niej dopisku.
- (auto) Po przeglądzie: okładka, której pobranie padło albo nie zdążyło, zostaje taka, jak w pamięci. Odpowiedź z `null` z czytnika (gra bez okładki) i nieudany zapis pliku dalej dają `null`.

## Plan Change Log

## Review Triage Log

### 2026-12-27 — Review pass
- verdicts: 33 findings — high 0, medium 8, low 24, false 0, maybe-false 1
- findings:
  - `[medium]` `[patch]` Blind: okładka, która nie przyszła w kolejnym odczycie, kasuje zapamiętaną — potwierdzone w `MoonlightCatalog.ReadGamesAsync`; `KeepGames` bierze teraz znaną okładkę dla gry, której pobranie padło albo minął termin; nieudany zapis pliku dalej daje `null` (matryca E03-REQ-04).
  - `[low]` `[reject]` Blind: odczyt idzie do komputera, który był `off`, zanim odpowie — Design Notes wybierają odczyt od razu przy `checking`; ekran pokazuje wtedy komunikat stanu, więc użytkownik tego nie widzi, a poprawka to nowy warunek.
  - `[low]` `[reject]` Blind: nieudany start z „Otwórz Moonlight” nie daje tekstu — UX nie ma takiego stanu (ryzyko zapisane w Design Notes); ponowny OK startuje okno jeszcze raz.
  - `[low]` `[reject]` Blind: Home w czasie startu Moonlight zamyka ekran komputera — H-10: Home, który nie opuszcza aplikacji, ma `fromAppId = null` i jest zwykłym Home.
  - `[low]` `[reject]` Blind: po parowaniu i Home ekran dalej mówi „Niesparowany” — odczyt magazynu po powrocie przez Home należy do 3.8 (`Never` w intencji).
  - `[low]` `[reject]` Blind: siatka z błędem i pusta lista nie mają „Spróbuj ponownie” — EXPERIENCE, „Błąd odczytu”: z zapamiętaną listą błąd stoi tylko w linii; pusta lista ma sam tekst.
  - `[low]` `[reject]` Blind: ponowne otwarcie w czasie odczytu daje drugi odczyt — Design Notes: znak czeka na koniec odczytu; nowe otwarcie prosi o gry raz, a lista jest ta sama.
  - `[maybe-false]` `[reject]` Blind: wszystkie okładki ładują się naraz — rozstrzygnąłby pomiar pamięci na prawdziwej bibliotece (3.11, UM760); Chromium nie rastruje obrazów poza ekranem, więc nawet gdy to prawda, waga jest niska.
  - `[low]` `[reject]` Blind: tytuł z samych niewidocznych znaków daje pustą kartę — matryca E03-REQ-07: „pusta nazwa, gra zostaje”.
  - `[low]` `[patch]` Blind: dopisek w architekturze jest niejasny i brakuje go w wierszu `moonlight` — poprawiona kolejność słów i dodany znacznik w wierszu tabeli; nazwy pól komunikatu nie wchodzą do architektury (poza zakresem dopisku).
  - `[medium]` `[patch]` Edge: jak pierwsze znalezisko o okładkach — ta sama poprawka.
  - `[low]` `[reject]` Edge: odczyt idzie przy `checking` do wyłączonego komputera — jak drugie znalezisko.
  - `[low]` `[reject]` Edge: „Otwórz Moonlight” przy wpisie `Unavailable` nic nie robi i nie loguje — brak Moonlight należy do 3.8 (`Never`); kafelek tego wpisu zachowuje się dziś tak samo.
  - `[low]` `[reject]` Edge: z zapamiętanej siatki nie ma drogi do okna Moonlight po błędzie — EXPERIENCE, „Błąd odczytu”, mówi: siatka zostaje, błąd w linii; kryterium INV-4 dotyczy ekranu bez gier.
  - `[medium]` `[patch]` Gap: wysłanie `moonlight` po `ready` przez most nie ma testu — dodany `The_computers_that_change_after_ready_are_sent`.
  - `[medium]` `[patch]` Gap: zegar 500 ms w `App.tsx` nie ma testu — dodany test w `App.test.tsx`.
  - `[medium]` `[patch]` Gap: ponowne otwarcie ekranu nie ma testu drugiego odczytu — rozszerzony `The_screen_reads_the_games_of_its_computer_once`.
  - `[medium]` `[patch]` Gap: okładka, która nigdy nie wraca, nie ma testu terminu — dodany `A_cover_that_never_comes_ends_at_the_limit_of_the_read`.
  - `[low]` `[patch]` Gap: brak testu pustego komunikatu po ostatnim komputerze — dodany `The_last_computer_that_leaves_gives_an_empty_message`.
  - `[low]` `[patch]` Gap: zmiana kolejności listy nie sprawdza pozycji w siatce — dopisane asercje `gameIndex` i strzałki.
  - `[low]` `[patch]` Gap: długie OK na przycisku nie ma testu — dodany przypadek `long` i `repeat`.
  - `[low]` `[patch]` Gap: start nie sprawdza `ToComputer(Paths.Images)` — dopisana asercja w teście źródła `CompositionRoot`.
  - `[low]` `[patch]` Gap: działająca gra z pustym tytułem nie ma testu kafelka — test stał się `[Theory]` z tym przypadkiem.
  - `[low]` `[patch]` Gap: `OpenMoonlight` nie ma wiersza w teście decyzji, które kończą czekanie — dodany do `NewDecisions`.
  - `[medium]` `[patch]` Gap (inne): jak pierwsze znalezisko o okładkach — ta sama poprawka.
  - `[low]` `[reject]` Intent: żaden test nie łączy hosta i Shella — poziomy testów AD-18; droga w działającej aplikacji stoi w punktach żywych planu.
  - `[low]` `[reject]` Intent: `NoReader` bez znanych gier daje „Nie udało się wczytać gier” — tak mówią Design Notes; bez czytnika magazynu (3.10) produkcja nie ma komputera, na którym to widać.
  - `[low]` `[reject]` Intent: odczyt wyłączonego komputera przy „Sprawdź ponownie” — jak drugie znalezisko.
  - `[low]` `[reject]` Intent: nazwa komputera ma wielokropek — nazwa dłuższa niż pasek jest mało prawdopodobna (nazwy hostów Windows do 15 znaków), a wielokropek to łagodne obcięcie; inny układ to zmiana projektu.
  - `[low]` `[reject]` Intent: brak drogi do Moonlight z zapamiętanej siatki — jak czwarte znalezisko Edge.
  - `[low]` `[reject]` Intent: w `CompositionRoot.cs` zmienione są istniejące linie — plan dopuszcza linie, do których wchodzi nowy argument.
  - `[medium]` `[patch]` Intent: termin albo błąd okładki kasuje znaną okładkę — jak pierwsze znalezisko o okładkach.
  - `[low]` `[reject]` Intent: Home w czasie startu zamyka ekran — jak czwarte znalezisko Blind.

## Design Notes

Decyzje niżej mają datę 2026-12-27 i znak `(auto)`. Plan powstał na maszynie ALDER (`B760 Pro RS/D4`).

**Kontrakty.**

```
moonlight     { rev, moonlightAppId: string|null, computers: [
                { hostId, name, state: checking|on|off|unpaired,
                  listState: none|reading|ready|failed|listDenied,
                  games: [{ gameId, title, cover: ImageRef|null }] }] }
viewChanged   { view: home|settings|computer, tab?, hostId? }
refreshHosts  { hostId }          openMoonlight {}
action        { …, fromAppId: string|null }
ReadMoonlightGames(cmdId, hostId) -> dokładnie jeden
MoonlightGamesRead(cmdId, hostId, status: ok|failed|denied|noReader, games)
```

- `moonlight` niesie cały stan. Outbox trzyma tylko ostatni. Kolejność wysyłki: snapshot, `settings`, `moonlight`, a potem reszta. Ta sama trójka idzie po `ready`.
- Core składa `moonlight` na końcu `PlanMoonlight` i publikuje go tylko po zmianie treści. Przed pierwszym komputerem nie publikuje nic.
- Core pomija w nim ukryte gry i czyści tytuły. W pamięci zostają surowy tytuł i ukryte gry: `stream` potrzebuje dokładnej nazwy, a ukryta gra też może działać. Kafelek komputera używa tej samej funkcji czyszczenia.
- `fromAppId` to aplikacja, którą Home albo wyjście Wstecz zdjęło z `Foreground`. W każdym innym razie, także przy `Starting`, to `null`.

**Kiedy Core czyta gry.** Komputer ma znak „gry do odczytu”. Ustawia go: `viewChanged` z nowym `hostId`; przejście widocznego komputera z `off` albo `unpaired` na `on`; `refreshHosts`, gdy `listState` to `failed` albo `listDenied`. Core wysyła odczyt, gdy warunek jest spełniony, komputer jest sparowany i nie jest `off`, a inny odczyt jego gier nie trwa. Przy `checking` wysyła go od razu. Gdy odczyt trwa, znak czeka na jego koniec. Wynik z obcym `cmdId` nic nie zmienia. `noReader` daje `ready`, gdy gry są znane, a inaczej `failed`.

**`refreshHosts`.** Core ustawia `Checking`. Gdy `AskCmdId` to 0, pyta tylko ten komputer. `_roundStartedAt` i timer rundy się nie zmieniają. „Spróbuj ponownie” używa tego samego Intentu: AD-29 nie nazywa osobnego, a osobny powtórzyłby tę samą drogę.

**`openMoonlight`.** Core bierze jedyny wpis z `MoonlightAppMode` i omija tylko kontrolę ukrycia. Dla `Failed` woła `OnStop(restart: true)`. Osobne `ProbeExisting` nie jest potrzebne, bo `StartApp` w `MoonlightHost` przejmuje żywego klienta.

**Odczyt w App.** `IMoonlightGamesReader` zwraca wiersze: id, surowy tytuł, znak ukrycia i funkcję, która daje bajty okładki. Adapter kończy odczyt po 30 s (`WaitAsync` ze wstrzykniętym zegarem) i odpowiada w `finally`. Błąd jednej okładki daje jej `null`, a nie błąd listy.
- `MoonlightCovers` sprawdza, czy plik o nazwie z `ProgramRules.IconFile` już jest, a potem woła `ProgramImages.Save`. Liczy tylko nowe pliki. `ProgramImages` się nie zmienia, więc 2.7 nie ma tu konfliktu.
- Log: `info moonlightCoversSaved{ appId, count, averageBytes }` i `warn moonlightGamesReadFailed{ appId, reason }`. `reason` to `timeout` albo nazwa typu wyjątku.
- Nazwa okładki idzie do Core tylko wtedy, gdy jest samą nazwą pliku i plik istnieje. Sprawdzenie działa po zapisie, przy starcie i przy odczycie magazynu. Pamięć zachowuje nazwę, więc plik, który wróci, znów działa.
- Odczyt magazynu nie kasuje okładek. Niepusta lista gier z magazynu wygrywa i bierze okładki z pamięci po id. Pusta zostawia zapamiętane gry. Wpis `114514` nie wchodzi też z magazynu.
- Zmiana pamięci i wysłanie faktu dzieją się pod `_gate`, więc stary fakt nie wyprzedzi nowego.

**Reducer ekranu.** `FocusState.computer` to `null` albo stan ekranu: `hostId`, ciało, fokus (`gameId` albo przycisk), termin blokady OK i znak „ten ekran otworzył Moonlight”.
- Ciało to siatka albo komunikat. Otwarta siatka nie zmienia się w komunikat stanu. Wyjątkiem jest pusta lista.
- Bez gier `none` i `reading` dają „Czytam listę gier…”, chyba że stan to `off` albo `unpaired`.
- Komunikat stanu zostaje, gdy stan to `checking`. „Czytam listę gier…” i błąd listy ustępują komunikatowi `off` albo `unpaired`.
- Ruch fokusu, którego nie zrobił użytkownik, blokuje OK i klik na 500 ms. `App.tsx` podaje `performance.now()`.
- Shell pamięta ostatnio wybraną grę każdego komputera do przeładowania strony.
- Strzałki stają na brzegach siatki. W dół z pełnego rzędu na krótszy prowadzi na ostatnią okładkę. OK i długie OK na okładce nic nie robią.
- Home z `fromAppId` równym `moonlightAppId` i nowy `focusRequest` na ten wpis zostawiają ekran, gdy ten ekran otworzył Moonlight. Każdy inny Home i `focusRequest` go zamyka.
- Gdy komputer zniknie z `moonlight`, Shell wraca na zakładkę Game.
- Shell nie woła `forgetFailedImages` po `moonlight`. Inaczej prosiłby drugi raz o ten sam adres.

**Linia pod nazwą.** Z siatką obowiązuje pierwszy pasujący wiersz:

| Warunek | Tekst |
| --- | --- |
| `listState` to `reading` i komputer nie jest `off` ani `unpaired` | Odświeżam listę… |
| `checking` | Sprawdzam… |
| `off` / `unpaired` | Wyłączony / Niesparowany |
| `failed` / `listDenied` | Nie udało się wczytać gier / tekst braku zgody |
| inaczej | Włączony · gry i aplikacje: N |

Przy komunikacie linia mówi „Sprawdzam…” albo stan komputera.

**Komunikaty.** EXPERIENCE ma pierwszeństwo przed makietą. Pierwsze zdanie jest nagłówkiem, a reszta tekstem pod nim.

| Ciało | Tekst `pl` / `en` | Przyciski, pierwszy ma fokus |
| --- | --- | --- |
| `off` | Ten komputer nie odpowiada. Włącz go i sprawdź ponownie. / This computer is not answering. Turn it on and check again. | [Sprawdź ponownie / Check again] [Otwórz Moonlight / Open Moonlight] |
| `unpaired` | Sparuj w oknie Moonlight. W Moonlight wybierz ten komputer. Moonlight pokaże PIN. Wpisz PIN na tamtym komputerze. / Pair it in the Moonlight window. Choose this computer in Moonlight. Moonlight shows a PIN. Type the PIN on that computer. | [Otwórz Moonlight] |
| pierwszy odczyt | EXPERIENCE, „Lista gier” | brak fokusu |
| błąd | Nie udało się wczytać gier / Could not load the games | [Spróbuj ponownie / Try again] [Otwórz Moonlight] |
| brak zgody | EXPERIENCE, „Brak zgody na listę gier” | jak przy błędzie |
| pusta | Ten komputer nie udostępnia żadnej gry. Dodaj ją na tamtym komputerze, w Sunshine albo Vibepollo. / This computer shares no games. Add one on that computer, in Sunshine or Vibepollo. | brak fokusu |

**Układ.** Nazwa stoi na `bar-top`, linia na 116 px, siatka od `apps-top`: 6 kolumn 240×320, odstęp 48 i 40 px. Pas 96 px na `tabs-top` jest pusty i zarezerwowany. Nowa funkcja w `layout.ts` przesuwa siatkę tak, że wiersz z fokusem mieści się z nazwą w title-safe.

**Ryzyka.**
- Prawdziwe okładki i czas `list` sprawdzą dopiero 3.11 i odbiór na UM760.
- Okno Moonlight z ukrytym kafelkiem po Home działa w tle bez kafelka. Użytkownik wraca do niego przez „Otwórz Moonlight”.
- Nieudany start okna Moonlight nie daje tekstu na ekranie komputera, bo UX go nie ma. Ponowne „Otwórz Moonlight” startuje okno jeszcze raz.
- Scalenie z 2.7 dotyka `CompositionRoot.cs`.

## Verification

Etap planu nie uruchomił żadnego testu ani budowania. Etap dev zapisuje cały output każdego pełnego przebiegu testów do `%TEMP%\mediastation-briefs\3.4-dev-test-<k>.log` i podaje w planie ścieżkę, kod wyjścia, commit i nazwy czerwonych testów.

**Commands:**
- `dotnet build MediaStation.slnx` -- expected: kod 0, bez nowych ostrzeżeń.
- `dotnet test --filter "Category!=Desktop"` -- expected: kod 0.
- W `web/`, w tej kolejności: `npm ci` (gdy brak `node_modules`), `npm run contracts`, `npm run typecheck`, `npm run build:shell`, `npm test`, `npm run test:edge` -- expected: kod 0; 30 lub więcej zrzutów w `artifacts/l3-computer-screen/` (`<język>-<ciało>-<skala>.png`; ciała: `grid`, `loading`, `off`, `failed`, `denied`).
- `git diff --stat 0cff1566e137da99bf398d616bb818444f0d2d64 -- src/MediaStation.App/Hosts/Moonlight src/MediaStation.App/Hosts/Programs src/MediaStation.App/Hosts/Native config` -- expected: pusty wynik.
- `git diff --numstat 0cff1566e137da99bf398d616bb818444f0d2d64 -- src/MediaStation.App/CompositionRoot.cs` -- expected: usunięte są tylko linie, do których wchodzi nowy argument.
- `tools/run-gates.ps1 -Ref 3.4` w tle, limit co najmniej 60 min, bez `NO_COLOR` -- expected: ostatnia linia `GATE PASS`.

**Live (not-applicable: live checks off):**
- Na UM760 otwórz ekran prawdziwego komputera i porównaj kolejność i ukryte gry z oknem Moonlight (po 3.10 i 3.11).
- Na UM760 odczytaj z logu `moonlightCoversSaved` liczbę i średni rozmiar okładek. Średnia ponad 2 MB zwraca decyzję „Bez sprzątania data\images” do Initiative Leada.
- Na UM760 wybierz „Otwórz Moonlight”, naciśnij Home, wejdź jeszcze raz i zamknij okno. Oba razy ma wrócić ekran komputera.
- Na UM760 wyłącz komputer przy otwartej siatce, a potem włącz go i wybierz „Sprawdź ponownie”.

**Wyniki (2026-12-27, ALDER):**

Logi stoją w `%TEMP%\mediastation-briefs\`. `<k>` to numer przebiegu, a plik kroku to `3.4-dev-test-<k>-<krok>.log`. Kroki: `build` = `dotnet build MediaStation.slnx`, `dotnet` = `dotnet test --filter "Category!=Desktop"`, `contracts`, `typecheck`, `shell` = `npm run build:shell`, `vitest` = `npm test`, `edge` = `npm run test:edge`. `npm ci` zrobiono przed etapem (brief).

| Przebieg | Commit | Kody wyjścia |
| --- | --- | --- |
| 1 (`3.4-dev-test-1.log`) | `4ec0afca` z drzewem roboczym | `dotnet test`: błąd budowania (brak linków plików w `MediaStation.App.Tests.csproj`), żaden test nie biegł |
| 2 | `4ec0afca` z drzewem roboczym | build 1, dotnet 2 (16 z 7928), contracts 0, typecheck 2, shell 2, vitest 0 (2843), edge 1 (36 ze 176) |
| 4 | `4ec0afca` z drzewem roboczym | build 0, dotnet 2 (1 z 7937), contracts 0, typecheck 0, shell 0, vitest 0, edge 1 (1 ze 176) |
| 6 | `aa317922` | build 0, dotnet 2 (1 z 7943), contracts 0, typecheck 0, shell 0, vitest 0 (2846), edge 0 (176) |
| 7 (`dotnet`) | `aa317922` i poprawka testu, potem commit `d782ae0a` | dotnet 0 (7943 z 7943) |

Przebiegi 3 i 5 zatrzymano, zanim dostały mutex, więc nie mają wyników.

Czerwone testy:
- 2, `dotnet`: `CompositionRootStartupOrderTests.The_loop_publishes_the_settings_and_their_results_through_the_bridge`, `…The_memory_of_the_computers_is_loaded_before_the_first_snapshot_and_given_to_the_catalog`, `CoreMessageContractTests.Action_envelope_serializes_exactly_and_round_trips`, `…Export_schemas_covers_shell_snapshot_registered_records_and_config_files_only`, `…Hide_osk_and_send_osk_action_envelopes_round_trip`, `…Registry_names_are_unique_camel_case_and_do_not_collide_with_bridge_types`, `OrchestratorActionTests.Home_from_foreground_keeps_commands_snapshot_and_forwards_action`, `…Home_from_web_foreground_works_as_before_and_is_not_a_page_action`, `…Mode_returns_to_shell_after_home`, `OrchestratorBackPolicyTests.The_home_action_of_a_back_exit_keeps_the_source_and_timestamp_of_the_press` (3 przypadki), `OrchestratorBackTests.Home_while_waiting_runs_the_sequence_once_and_cancels_the_deadline_and_a_late_answer_does_nothing`, `OrchestratorLoopTests.Shell_actions_are_published_and_app_mode_actions_are_not`, `OrchestratorOskTests.Home_in_osk_over_web_app_hides_first_then_leaves_the_app_with_one_routing`, `ShellMessageGateTests.Bad_view_changed_payload_is_rejected`. Przyczyny: nowe pole `fromAppId`, nowe rekordy i argumenty oraz brama, która przyjmowała widok `computer` bez `hostId` (poprawiona).
- 2, `edge`: 36 testów w `harness.edge.test.ts` i w plikach `shell-*.edge.test.ts`, bo `web/shell/dist` nie powstał po nieudanym `typecheck`. Pełne nazwy: `3.4-dev-test-2-edge.log`.
- 4, `dotnet`: `InstallScriptTests.An_install_without_DataRoot_writes_install_json_without_dataRoot_and_the_folders_in_the_default_data_root` (`pwsh`). Test porównuje prawdziwy `%LOCALAPPDATA%\MediaStation`, a profil `netflix` miał zapisy z 13:50–13:58, spoza tej sesji. Zielony w przebiegach 6 i 7 i w bramce.
- 4, `edge`: `shell-computer-screen.edge.test.ts`, „shows each body of the screen in en…” (zły tekst angielski w teście; poprawiony).
- 6, `dotnet`: `OrchestratorComputerScreenTests.The_last_computer_that_leaves_gives_an_empty_message` (nowy test z przeglądu nie wywołał nowego odczytu magazynu; poprawiony w `d782ae0a`).

Zrzuty: 48 w `artifacts/l3-computer-screen/` (ciała `grid`, `grid-end`, `loading`, `off`, `failed`, `denied`, `unpaired`, `empty`; `pl` i `en`; skale 1, 1,5 i 3).

Sprawdzenia `git diff` na `d782ae0a`: pierwsze daje pusty wynik (kod 0); drugie daje `4 3`, a usunięte linie to tylko te, do których wchodzi nowy argument.

Bramka `tools/run-gates.ps1 -Ref 3.4` na `d782ae0a`: kod 0, `GATE PASS`. Log: `3.4-dev-gate.log`, kroki w `3.4-gate\`. Suma czasów kroków z logu: 2703 s. Na `HEAD` po przeglądzie i scaleniu `master` pełna bramka nie biegła: biegnie ją Epic Lead przed scaleniem (polecenie z 2026-12-27).
- `DOTNET passed=7943 failed=0 skipped=0 desktopExcluded=110`
- `RUNNER dotnet passed=4723 failed=0 skipped=0`, `vitest passed=2845`, `vitest-edge passed=176`, `node passed=394`, `selftest passed=5576`, `check passed=2064 skipped=20`; każde `failed=0`

Punkty żywe (cztery z listy wyżej): `not-applicable`, powód `live checks off`.

### Merge of master 2026-12-27

Ran on ALDER (`B760 Pro RS/D4`, Windows 11 Home).

Commit scalenia: `d24709ea` (rodzice: gałąź `bcde4f0e`, `master` `ba01ba17`). Baza `0cff1566` jest przodkiem `HEAD`.

**Konflikty** (jeden plik; lista w `%TEMP%\mediastation-briefs\3.4-dev-2-conflicts.txt`):
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: obie strony dopisały wpisy na końcu pliku. Zostały obie. Najpierw stoją wpisy `master` (DW-626 do DW-634) bez zmian, potem wpisy gałęzi `DW-NEW-3.4-1` do `DW-NEW-3.4-3`. Ostatnia linia `status: open` była wspólna, więc teraz ma ją każdy z dwóch bloków.

Pozostałe pliki wspólne scaliły się same: `CompositionRoot.cs`, dwa pliki `.csproj`, `CompositionRootStartupOrderTests.cs`, `MoonlightCatalogTests.cs`, `MoonlightPrivacyTests.cs`, `OrchestratorLoopTests.cs` i architektura. Ich kod różni się od `master` tylko zmianami 3.4. Kod 2.7 zostaje, a linie `TestWait` z `master` zostają. `git diff --stat ba01ba17 d24709ea` dla `Hosts/Moonlight`, `Hosts/Programs`, `Hosts/Native` i `config` daje pusty wynik. `git diff --numstat` dla `CompositionRoot.cs` daje `4 3`.

**Przegląd:** nie biegł `bmad-review`, bo lista konfliktów ma tylko plik z `_bmad-output/`. Nie ma więc tras znalezisk.

**Komendy**, wszystkie na `d24709ea`. Cały output: `%TEMP%\mediastation-briefs\3.4-dev-2-test-1.log`, kroki w `3.4-dev-2-test-1-<krok>.log`.

| Komenda | Kod | Wynik |
| --- | --- | --- |
| `dotnet build MediaStation.slnx` | 0 | 0 błędów; 19 ostrzeżeń, ten sam zestaw co przed scaleniem (`3.4-review-test-3-build.log`) |
| `dotnet test --filter "Category!=Desktop"` | 0 | 8072 z 8072, 0 pominiętych |
| `npm run contracts` | 0 | |
| `npm run typecheck` | 0 | |
| `npm run build:shell` | 0 | |
| `npm test` | 0 | 2847 z 2847 |
| `npm run test:edge` | 0 | 176 z 176 |

Czerwone testy: żadne. `npm ci` nie biegł, bo scalenie nie zmienia lockfile. Pełnej bramki (`tools/run-gates.ps1`) nie uruchomiono: biegnie ją Epic Lead przed scaleniem.

Punkty żywe: `not-applicable`, powód `live checks off`.

### Merge of master 2026-12-27 (2)

Ran on ALDER (`B760 Pro RS/D4`, Windows 11 Home).

Commit scalenia: `0695ea7e` (rodzice: gałąź `6b686b59`, `master` `dc0e7b91`). Baza `0cff1566` jest przodkiem `HEAD`. Commit poprawek z przeglądu: `bcadc93a`.

**Konflikty** (pięć plików; lista w `%TEMP%\mediastation-briefs\3.4-dev-3-conflicts.txt`). Obie strony zostały: kod `master` (4.4) bez zmian, a 3.4 dodaje swoje części.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: najpierw stoi DW-635 z `master` bez zmian, potem wpisy gałęzi `DW-NEW-3.4-1` do `DW-NEW-3.4-3`. Linia `status: open` była wspólna, więc teraz ma ją każdy z dwóch bloków.
- `src/MediaStation.App/Shell/ShellMessageGate.cs`: komentarz klasy z `master` (`configRecovery`) z dodanymi `refreshHosts` i `openMoonlight`.
- `tests/MediaStation.Core.Tests/CoreMessageContractTests.cs`: lista nazw z `master` (`configRecovery`, `repairConfig`, `requestRestart`) z dodanymi `refreshHosts`, `openMoonlight`, `readMoonlightGames` i `moonlightGamesRead`, w kolejności `MessageTypes.All`.
- `web/shell/src/App.tsx`: oba importy; obsługa akcji z `master` (ekran błędu konfiguracji) z `performance.now()` z 3.4 w `applyAction`.
- `web/shell/src/bridge.ts`: `refreshHosts`, `openMoonlight` i `configRecovery` w `IntentPayloads`.

`git diff --name-only --diff-filter=U`, `git diff --check` i szukanie znaczników konfliktu w tych plikach nic nie wydrukowały. Linie `TestWait` z `master` zostały. `git diff --numstat master 0695ea7e` dla `CompositionRoot.cs` daje `4 3`, a `Hosts/Moonlight`, `Hosts/Programs`, `Hosts/Native` i `config` nie różnią się od `master`.

**Przegląd** (`bmad-review`, soczewki Adversarial i Edge-Case Hunter na `git show --remerge-diff 0695ea7e`; to nie jest niezależny przegląd). Edge-Case Hunter: zero znalezisk. Adversarial: dziesięć znalezisk.

| # | Znalezisko | Trasa |
| --- | --- | --- |
| 1 | Snapshot w `computerNav.test.ts` nie ma `configRecovery`, które 4.4 czyni wymaganym; `typecheck` by nie przeszedł | patch |
| 2 | `DW-NEW-3.4-1` mówi, że brakuje decyzji UX, a `master` przyniósł UX-49 | patch: nowy opis wpisu |
| 3 | Ticket 3.8 nie ma kryterium z UX-49 | defer: `DW-NEW-3.4-1` (właściciel 3.8) |
| 4 | Plan nie ma zapisu tego scalenia | patch: ta sekcja |
| 5 | Żaden test nie łączy ekranu błędu konfiguracji z ekranem komputera | patch: nowy przypadek w `App.test.tsx` |
| 6 | Snapshot `configError` nie zamyka ekranu komputera w stanie fokusu | reject: `_configErrors` ustawia tylko konstruktor `Orchestrator`, więc ekran błędu nie pojawia się w trakcie pracy |
| 7 | `App.tsx` trzyma cztery refy z jednego snapshotu | reject: jedno wywołanie ustawia wszystkie cztery; porządki w kodzie `master` są poza scaleniem |
| 8 | Komentarz `CommandRouter` nie wymienia `ReadMoonlightGames` | patch |
| 9 | Lista nazw w teście kontraktu stoi w jednej linii i łatwo daje konflikt | reject: to forma z `master`; jej podział zmienia linie `master` i daje nowy konflikt |
| 10 | Komentarz `ShellMessageGate` wymienia Intenty w jednej linii | reject: jak 9 |

Nowych wpisów DW nie ma.

**Drugie scalenie w tym przebiegu:** w czasie testów `master` doszedł do `3a73d68e` (dwa commity dokumentów `epic-instalator`). Commit `bec79d91` scalił je bez konfliktów. Poza `_bmad-output/` nic się nie różni od `bcadc93a`, więc testy niżej obowiązują i nie biegły drugi raz.

**Komendy**, wszystkie na `bcadc93a` z czystym drzewem. Cały output: `%TEMP%\mediastation-briefs\3.4-dev-3-test-1.log`, kroki w `3.4-dev-3-test-1-<krok>.log`.

| Komenda | Kod | Wynik |
| --- | --- | --- |
| `dotnet build MediaStation.slnx` | 0 | 0 błędów, 19 ostrzeżeń |
| `dotnet test --filter "Category!=Desktop"` | 0 | 8163 z 8163, 0 pominiętych |
| `npm run contracts` | 0 | |
| `npm run typecheck` | 0 | |
| `npm run build:shell` | 0 | |
| `npm test` | 0 | 2870 z 2870 |
| `npm run test:edge` | 0 | 178 z 178 |

Czerwone testy: żadne. `npm ci` nie biegł, bo scalenie nie zmienia lockfile. Pełnej bramki (`tools/run-gates.ps1`) nie uruchomiono: biegnie ją Epic Lead przed scaleniem.

Punkty żywe: `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: built

Zrobione (ran on ALDER, `B760 Pro RS/D4`): OK na kafelku komputera otwiera ekran komputera z siatką okładek albo z komunikatem stanu. Komunikat `moonlight` niesie komputery, ich stan i gry. Port katalogu czyta gry i zapisuje okładki w `data\images\`. „Sprawdź ponownie”, „Spróbuj ponownie” i „Otwórz Moonlight” działają, a Home z okna Moonlight wraca na ekran. Produkcja nie ma jeszcze czytnika gier (3.11).

Pliki:
- `src/MediaStation.Core/`: `Moonlight/MoonlightGameList.cs` i `Contracts/ShellMoonlight.cs` (nowe: reguły listy, komunikat); `Orchestrator/` (odczyt gier, `refreshHosts`, `openMoonlight`, `fromAppId`); `Contracts/`, `Ports/`, `Strings/`.
- `src/MediaStation.App/`: `Hosts/Catalog/IMoonlightGamesReader.cs` i `MoonlightCovers.cs` (nowe), `MoonlightCatalog.cs` (odczyt gier i okładek); `Shell/` i `Orchestrator/` (droga komunikatów); `CompositionRoot.cs` (nowe argumenty).
- `web/shell/src/`: `computerNav.ts` i `ComputerScreen.tsx` (nowe: reducer i widok), `focus.ts`, `bridge.ts`, `App.tsx`, `layout.ts`, `tokens.css`.
- Testy: `tests/MediaStation.Core.Tests/`, testy Vitest i `web/page/edge/shell-computer-screen.edge.test.ts` (nowy, L3).
- Architektura: dopiski `[zbudowane, ticket 3.4, …]`.

Przegląd (`thorough`, 4 soczewki, 33 znaleziska):
- Poprawione, medium (5 wpisów): kolejny odczyt nie kasuje znanej okładki, której pobranie padło; testy wysyłki po `ready`, zegara 500 ms, ponownego odczytu i okładki bez końca.
- Poprawione, low (7 wpisów): dopisek w architekturze i testy: pusty komunikat, kolejność siatki, długie OK, `ToComputer(Paths.Images)`, pusty tytuł działającej gry, `openMoonlight` w czekaniu.
- Odłożone: nic.
- Odrzucone (18), z powodami w Review Triage Log: zachowanie z UX, matrycy albo Design Notes (błąd w linii bez przycisków, pusta nazwa, odczyt przy `checking`, czekający znak odczytu, `noReader`, brak tekstu o nieudanym starcie, zwykły Home w czasie startu), zakres 3.8 (brak Moonlight, odczyt po powrocie przez Home), mało prawdopodobne (długa nazwa komputera), niesprawdzalne tutaj (pamięć okładek), poziomy testów AD-18 i linie z nowym argumentem w `CompositionRoot.cs`.

Ponowny przegląd: zalecany (`followup_review_recommended: true`), bo przegląd dał 5 poprawek medium. Niesprawdzone zachowanie: zamknięcie MediaStation w trakcie pobierania okładek (pamięć ma wtedy zachować znane okładki) nie ma testu, a poprawek z przeglądu nie widziała żadna soczewka.

Ryzyka, które zostają:
- W produkcji nie ma czytnika gier (3.11) ani czytnika magazynu (3.10), więc ekran działa dziś tylko na sztucznym katalogu.
- Rozmiar okładek nie jest zmierzony; próg 2 MB sprawdza 3.11 albo UM760.
- Nieudany start okna Moonlight nie daje tekstu na ekranie (UX go nie ma).
- Po parowaniu ekran mówi „Niesparowany” do końca okna Moonlight (odczyt po Home należy do 3.8).

## Independent review

2026-12-27, ran on ALDER (`B760 Pro RS/D4`). `bmad-review` na diffie `0cff1566..fc7dfb74`, bez tego planu w diffie. Soczewki: Adversarial (13 znalezisk), Edge-Case Hunter (8), Verification Gap (6). Plan jako `claims` dostała tylko Edge-Case Hunter. Soczewek Structure i Prose nie uruchomiono, bo diff to kod.

### Triage

Razem 27 znalezisk. Te same znaleziska z kilku soczewek stoją w jednym wierszu.

**Patch:**
- `[medium]` Edge ×2, Adversarial: ekran otwarty przy `off`, a potem „Sprawdź ponownie”: Core czytał gry wyłączonego komputera od razu, a po odpowiedzi drugi raz. Stary test łączył komendy obu kroków, więc tego nie widział. `PlanGames` czeka teraz, gdy ostatnia odpowiedź komputera to jej brak (`Answered == false`). Zmienia to zdanie Design Notes „Przy `checking` wysyła go od razu”: obowiązuje ono dla komputera, który nie był `off` (auto).
- `[medium]` Adversarial, Edge, Gap (`also_consider`): zamknięcie MediaStation w trakcie pobierania okładek. Adapter kończył pętlę i zapisywał pamięć po `Dispose`, a czytnik, który po anulowaniu zwraca `null`, kasował znaną okładkę. Zamknięcie przerywa teraz odczyt i pamięć zostaje bez zmian. Po terminie 30 s puste zakończenie liczy się jak okładka niepobrana. Testy: `The_end_of_MediaStation_during_a_download_leaves_the_memory_as_it_was`, `A_known_cover_stays_when_the_limit_of_the_read_ends_its_download`.
- `[medium]` Gap: znak ukrytej gry w adapterze i w pamięci nie miał testu. Dodany `A_game_that_Moonlight_hides_keeps_its_mark_in_the_answer_and_in_the_memory`.
- `[low]` Gap: restart nieudanego wpisu z ukrytym kafelkiem nie miał testu. Dodany `Open_Moonlight_restarts_a_failed_client_whose_tile_stays_hidden`.
- `[low]` Gap: powrót z okna Moonlight po zmianie komunikatu w siatkę nie miał testu. Dodany przypadek w `computerNav.test.ts`.

**Defer** (`_bmad-output/initiative-mediastation-mvp/deferred-work.md`):
- `[medium]` Adversarial, Edge, Gap (`also_consider`): nieudany start okna Moonlight nie daje tekstu, a `Unavailable` nie daje wpisu w logu: DW-NEW-3.4-1, właściciel 3.8. Potrzebna decyzja UX.
- `[medium]` Adversarial ×2, Edge ×2: wolna okładka zatrzymuje listę i następne okładki: DW-NEW-3.4-2, właściciel 3.11.
- `[low]` Adversarial ×2: format i rozmiar okładki oraz koszt dużej siatki: DW-NEW-3.4-3, właściciel 3.11.

**Reject:**
- `[low]` Adversarial, Edge, Gap: nieudany zapis nowego obrazka kasuje znaną okładkę. Matryca (E03-REQ-04) mówi wprost: „Zapis nieudany: okładka `null`”. Ten sam obrazek nie wymaga zapisu, więc dotyczy to tylko zmienionej okładki, a następny odczyt zapisuje ją jeszcze raz.
- `[low]` Adversarial: Home w czasie startu Moonlight zamyka ekran komputera. Okna jeszcze nie ma, a plan (`fromAppId`) daje wtedy `null`; reguła UX dotyczy Home z okna.
- `[low]` Adversarial, Edge: niesparowany komputer bez gier pokazuje „Czytam listę gier…” do pierwszej odpowiedzi. Trwa to najwyżej jedno pytanie (do 5 s), potem stoi komunikat parowania; poprawka to nowe pole kontraktu.
- `[low]` Adversarial: wspólny zbiór nieudanych adresów w `useImage`. Tak wybierają Design Notes; lista programów daje najwyżej jedno dodatkowe żądanie.
- `[low]` Adversarial: `ShellComputer.Equals` porównuje listy gier w każdym kroku. `ShownGames()` zwraca te same obiekty, a porównanie rekordu zaczyna się od referencji, więc koszt jest pomijalny.

### Weryfikacja

Ran on ALDER. Logi stoją w `%TEMP%\mediastation-briefs\`. Poprawki są w `de3ed747`, a wpisy DW w `4cf52c5d`.

| Przebieg | Commit | Wynik |
| --- | --- | --- |
| Self-test bramki, `3.4-review-selftest-powershell.log` i `3.4-review-selftest-pwsh.log` | `fc7dfb74` (w trakcie biegu w drzewie doszły poprawki, bez zmian w `tools/`) | kod 0, `SELFTEST PASS (55 cases)` w obu powłokach |
| 1, wybrane testy, `3.4-review-test-1.log` | `fc7dfb74` z poprawkami | `dotnet test`: kod 1, błąd budowania CS2012, żaden test nie biegł (drugie budowanie tej samej sesji trzymało DLL); vitest `computerNav` 46 z 46 |
| 2, wybrane testy, `3.4-review-test-2.log` | `fc7dfb74` z poprawkami | 136 z 136; kod 8, bo filtr nie wybrał żadnego testu w `MediaStation.App.Tests`; vitest `computerNav` 46 z 46 |
| 3, pełny, `3.4-review-test-3-<krok>.log` | `4cf52c5d` | każdy krok kod 0: `build`; `dotnet` 7949 z 7949, 0 pominiętych; `contracts`; `typecheck`; `shell`; `vitest` 2847 z 2847; `edge` 176 z 176 |

Czerwone testy: żadne.

Sprawdzenia `git diff` z sekcji Verification na `4cf52c5d`: pierwsze daje pusty wynik, drugie `4 3`. Zrzuty L3: 48 w `artifacts/l3-computer-screen/`.

full gate not run: Epic Lead runs it at the merge (polecenie Epic Leada z 2026-12-27, 17:44; zastępuje merge check 2). `master` nie jest scalony do gałęzi: robi to osobna próba. Nowe czekania w testach idą przez `TestWait.HangGuard`, który jest już na tej gałęzi.

Punkty żywe: `not-applicable`, powód `live checks off`.
