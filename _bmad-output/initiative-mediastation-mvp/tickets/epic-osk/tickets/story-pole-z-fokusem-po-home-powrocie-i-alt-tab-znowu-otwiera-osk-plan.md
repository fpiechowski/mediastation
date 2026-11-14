---
title: 'Pole z fokusem po Home, powrocie i Alt+Tab znowu otwiera OSK'
type: 'feature'
ticket: '9'
created: '2026-11-14'
status: built
baseline_revision: 'ab90181fcbb707dace82f6c0e7c1a44b9aee51c7'
route: 'full'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/tickets/epic-osk/tickets/story-pole-z-fokusem-po-home-powrocie-i-alt-tab-znowu-otwiera-osk.md'
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md'
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
  - '{project-root}/AGENTS.md'
warnings: ['oversized']
deferred: []
---

<intent-contract>

## Intent

**Problem:** (DW-110, DW-254) Orchestrator zapomina fakt `textFocus` przy każdym wyjściu aplikacji z `Foreground` i ignoruje fakt zgłoszony w `Starting` albo `Background`, a strona po Home, powrocie i przełączeniu z zewnątrz faktu nie ponawia (AD-7, utrata aktywacji okna nie jest faktem). Pole z fokusem po powrocie jest więc nieznane hostowi: `Keyboard` daje `noTextFocus`. (DW-109) Kolejność `focusin` względem pierwszego `screen` na świeżym `/search?q=` ma pokrycie tylko w testach.

**Approach:** Kierunek jest zapisany w AD-7 („Kierunek DW-110”, Winston, 2026-11-14 (auto)): Orchestrator pamięta ostatni fakt każdej aplikacji `web` także w `Starting` i `Background`, bez komend; kasują go `PageSessionReady` i `NotRunning`, `Starting`, `Stopping`, `Failed`, a wyjście z `Foreground` już nie. Fakt zapamiętany poza `Foreground` ustawia przy wejściu w `Foreground` tylko `HasTextFocus` (bramka `Keyboard`) i OSK nie otwiera; otwiera ją tylko fakt `true` zgłoszony w `Foreground` (DW-109). Strona zostaje bez zmian. Plan mierzy na żywo `focusout`/`focusin` przy Home, powrocie i obcym oknie, a `tools/check-osk-netflix.ps1` dostaje krok 6d.

## Boundaries & Constraints

**Always:**
- Reguła z AD-7 („Kierunek DW-110”, „Utrata aktywacji okna nie jest faktem”) i AD-8 („Utrata pola”, „Bramka Keyboard”) jest wiążąca; kod ma być z nią zgodny. Fakt ignorowany (`ignored: true`) tylko dla nieznanego `appId`, aplikacji innego typu niż `web` i stanu `NotRunning`, `Stopping`, `Failed`.
- `true` otwiera OSK tylko w `Foreground`, w trybie `app`, przy zamkniętej OSK (jak dziś); `false` zamyka OSK tylko w `Foreground`, w trybie `osk`, dla celu tej aplikacji. Fakt w `Starting` i `Background` zmienia samą pamięć: bez komend, snapshotu i Actions.
- `PageSessionReady` aplikacji kasuje jej pamięć w każdym stanie; po nim liczy się fakt nowego dokumentu (`hello` poprzedza pierwszy `textFocus`).
- Zamknięcie OSK przy wyjściu (`osk{false}` → `onOskClosed` → `blur()` pola, późne `false`) dalej kasuje pamięć: `false` z `Background` jest przyjmowany, więc pole zdjęte przez OSK nie wraca jako „z fokusem”.
- Komentarze, nazwy, logi i testy w kodzie po angielsku; artefakty BMad po polsku. Brak tekstu i klawisza w logach, Events i komendach (AD-9, AD-13).
- Zmiany AD i rejestru robi budowa sama według reguły „Zmiana AD w budowie”, ze znacznikiem `[ticket 8.9, 2026-11-14 (auto)]` i wpisem `event` w `.memlog.md`.

**Never:**
- Nie zmieniać `web/page` poza testami i komentarzem: strona nie ponawia faktu po aktywacji (AD-7), więc żadnego nowego komunikatu `page → host`. Nie zmieniać listy CDP z AD-1.
- Nie zamykać OSK przy `PageSessionReady` ani nie otwierać jej z faktu zapamiętanego poza `Foreground`.
- Żadnych operacji zasilania ani ekranu; Alt+Tab i przełączanie tylko między oknami produktu a pulpitem (`SetForegroundWindow`), bez wpisywania w okna użytkownika.
- Nie ruszać `hitl` (zostaje `false`); nie scalać, nie pushować, nie tagować.

## I/O & Edge-Case Matrix

| Scenariusz | Wejście / stan | Oczekiwany wynik | Obsługa błędów |
|---|---|---|---|
| Home z polem, powrót kafelkiem | `Foreground` + `true`, OSK zamknięta, Home, `LaunchApp` | `HasTextFocus` `true` po powrocie, brak `ShowOsk`; `Keyboard` otwiera OSK (`oskOpened`, powód `keyboard`) | Brak |
| Pole zgłoszone w `Background` | `Background`, `true` | zapamiętane, `ignored: false`, bez komend i snapshotu; po powrocie `Keyboard` otwiera OSK | Brak |
| Pole zgłoszone w `Starting` | `Starting`, `true` | zapamiętane, `ignored: false`; po `Foreground` `HasTextFocus` `true`, OSK się nie otwiera | Brak |
| `false` w `Background` | pamięć `true`, `false` | pamięć skasowana, `ignored: false`; po powrocie `Keyboard` → `noTextFocus` | Brak |
| Home przy otwartej OSK | OSK nad polem, Home | `HideOsk`, `osk{false}`, późne `false` w `Background` kasuje pamięć | `Keyboard` po powrocie: `noTextFocus` (pole zdjęte) |
| Przełączenie z zewnątrz | `Foreground` + pole, `ForegroundChanged` na shell/inne okno zarządzane | pamięć zostaje po zejściu z `Foreground`; po powrocie `Keyboard` otwiera OSK | Brak |
| Awaria, zatrzymanie | `CdpLost`, `ProcessExited`, `PageVersionRejected`, `Stopping` → `NotRunning`, `Failed` | pamięć skasowana; fakt w tych stanach `ignored: true` | Brak |
| Nowy dokument | `PageSessionReady` aplikacji (każdy stan) | pamięć skasowana; fakt nowego dokumentu liczy się | Brak |
| Nieznany `appId`, aplikacja innego typu niż `web` | `Reported(...)` | `ignored: true`, bez zmiany pamięci | Brak |
| Autofokus po pierwszym `screen` (DW-109) / przed nim | Vitest, usługa z driverem | po `screen`: jedno `true` i OSK otwiera; przed: `blur` z `onScreen`, nic nie idzie | Brak |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Orchestrator/Orchestrator.TextFocus.cs` -- pamięć `_textFocusApp` (jedna aplikacja, tylko `Foreground`), `OnPageTextFocus`, `ForgetTextFocusOutsideForeground`, `ForgetTextFocusOfSession`, `HasTextFocus`: tu cała zmiana Core.
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs:243` -- wołanie `ForgetTextFocusOutsideForeground()` na końcu każdego `Handle` (po polityce foreground).
- `src/MediaStation.Core/Orchestrator/Orchestrator.Leave.cs:151` -- `OnPageSessionReady` woła `ForgetTextFocusOfSession`; zostaje.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs:79` -- `OnKeyboardInApp`: bramka `Keyboard` czyta `HasTextFocus`; bez zmian.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Launch.cs:44`, `Orchestrator.Stop.cs:57,105,121`, `Orchestrator.Failures.cs:114` -- wejścia w `Starting`, `Stopping`, `NotRunning`, `Failed`; `Starting` jest osiągalny tylko z `NotRunning` i `Failed`, gdzie pamięć jest już skasowana.
- `web/page/runtime/text-focus.ts`, `web/page/drivers/netflix/text-focus.test.ts` (l. 179-212), `web/page/runtime/runtime.test.ts` (l. 845-1020), `web/page/runtime/text-focus.test.ts` -- strona i jej testy; kolejność `focusin` względem pierwszego `screen` już tu jest (DW-109), do sprawdzenia i uzupełnienia.
- `tests/MediaStation.Core.Tests/OrchestratorTextFocusTests.cs` -- testy starej reguły (wyjście kasuje, `Background` ignorowany): do przepisania. Możliwe skutki w `OrchestratorOskTests.cs`, `OrchestratorOskClosingTests.cs`, `OrchestratorOskPageTests.cs`, `OrchestratorLoopTests.cs`.
- `tools/check-osk-netflix.ps1` (kroki 6, 6b, 6c l. 764-929; `Get-OskState`, `Open-OskByDpad`, `Wait-OskClosed`, `Set-Front`, `Invoke-PageEvaluate`, `Get-KeyCode`) -- do rozszerzenia o krok 6d i rejestrator zdarzeń fokusu. Klawisz `keyboard` to F2 (`0x71`) w `input.json`.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` (AD-7, l. 290-301), `.memlog.md`, `deferred-work.md` (DW-109, 110, 250, 254) -- aktualizacje po budowie.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.TextFocus.cs` -- pamięć jako zbiór `appId` aplikacji `web`; `OnPageTextFocus` przyjmuje fakt w `Starting`, `Foreground`, `Background`; ignoruje nieznany `appId`, typ inny niż `web` i `NotRunning`, `Stopping`, `Failed`; otwarcie i zamknięcie OSK tylko w `Foreground`; sweep na końcu `Handle` kasuje pamięć aplikacji w `NotRunning`, `Stopping`, `Failed`; `ForgetTextFocusOfSession` kasuje bez względu na stan; aktualne komentarze -- AD-7 „Kierunek DW-110”.
- [x] `tests/MediaStation.Core.Tests/OrchestratorTextFocusTests.cs` (i skutki w sąsiednich) -- przepisać testy starej reguły i dodać macierz: pamięć przeżywa Home, powrót kafelkiem, przełączenie z zewnątrz i wznowienie; `Keyboard` po powrocie otwiera OSK, a sam powrót jej nie otwiera; fakt w `Starting` i `Background` bez komend i snapshotu; `false` w `Background` kasuje; Home przy otwartej OSK i późne `false` → `noTextFocus`; awarie i zatrzymanie kasują i ignorują; `PageSessionReady` w `Background` kasuje; nieznany `appId` i `native` ignorowane.
- [x] `web/page/runtime/text-focus.test.ts`, `web/page/drivers/netflix/text-focus.test.ts` -- sprawdzić pokrycie obu porządków `focusin` względem pierwszego `screen` (DW-109), dopisać brakujące; dopisać test: powrót aktywacji okna po Home nic nie ponawia, a pole zostaje znane tylko z faktu wysłanego wcześniej (strona nie ponawia, AD-7).
- [x] `tools/check-osk-netflix.ps1` -- rejestrator zdarzeń fokusu strony (`focusin`, `focusout`, `focus`, `blur` okna i `document.hasFocus()`, bez wartości pola) i krok 6d: Home z polem, pole z fokusem poza `Foreground` (jeśli `blur()` z `onOskClosed` je zdjął, kontrola ustawia je przez CDP), powrót kafelkiem i przełączeniem z zewnątrz, klawisz `keyboard` otwiera OSK, zero `oskWindowActivated`, pomiar do dowodów; rejestrator także w kroku 6c (obce okno).
- [x] `architecture-mediastation.md`, `.memlog.md`, `deferred-work.md` -- AD-7 „Kierunek DW-110” jako zbudowany `[ticket 8.9]` z zastąpieniem zdań wymienionych w AD; wpis `event`; DW-109, DW-110, DW-250 (część 1), DW-254 z `Update`.

**Acceptance Criteria:**
- Given aplikacja `web` w `Foreground` z faktem `true` i zamkniętą OSK, when Home i powrót (kafelek albo przełączenie z zewnątrz), then `HasTextFocus` jest `true`, powrót OSK nie otwiera, a `Keyboard` otwiera ją z `oskOpened` (powód `keyboard`).
- Given aplikacja `web` w `Background`, when strona zgłasza `true`, then pamięć ma fakt, wynik to `ignored: false`, bez komend, snapshotu i Actions.
- Given awaria albo zatrzymanie aplikacji, when stan wchodzi w `Failed`, `Stopping` albo `NotRunning`, then pamięć jest skasowana, a fakt w tych stanach to `ignored: true`.
- Given Vitest, when `focusin` przychodzi przed i po pierwszym `screen`, then OSK-owy fakt idzie raz po `screen` (DW-109).
- Given produkt na UM760 z Netfliksem startowanym z wyborem profilu, when kontrola doprowadza do pola z fokusem poza `Foreground` i wraca z Home, then `Keyboard` otwiera OSK, a `oskWindowActivated` ma zero wpisów.
- `dotnet test`, w `web/` `npm run contracts`, `npm run typecheck`, `npm test` przechodzą; `tools/check-netflix-dpad.ps1` (kroki 1-17) i `tools/check-netflix-pause.ps1` (z krokiem 9b wyłączonym jako DW-230) dają kod 0 albo „nie dotyczy” z przyczyny spoza kodu.

## Implementation Notes

Maszyna: ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), 2026-11-14, gałąź `ticket/8.9-pole-z-fokusem-po-home-powrocie-i-alt-tab-znowu`.

**Zmiana.** Core: `Orchestrator.TextFocus.cs` trzyma zbiór `_textFocusApps` zamiast jednej aplikacji. `OnPageTextFocus` ignoruje tylko nieznany `appId`, typ inny niż `web` i stany `NotRunning`, `Stopping`, `Failed`; w `Starting` i `Background` zapamiętuje fakt bez komend i snapshotu; OSK otwiera lub zamyka tylko w `Foreground`. Sweep na końcu `Handle` (`ForgetTextFocusOfEndedApps`) kasuje pamięć aplikacji w stanach ignorujących; `PageSessionReady` i wejście w `Starting` (`Launch`, restart w `OnStopped`) kasują ją bezpośrednio. Strona (`web/page`) bez zmian poza testami. Skorygowany komentarz logu w `OrchestratorLoop.cs`.

**Testy.** `OrchestratorTextFocusTests` przepisane na nową regułę (pamięć przeżywa Home, powrót kafelkiem, przełączenie z zewnątrz i wznowienie; `Keyboard` po powrocie otwiera OSK z powodem `keyboard`, sam powrót nie; fakt w `Starting` i `Background` bez komend; `false` w `Background` kasuje; Home przy otwartej OSK i późne `false` dają `noTextFocus`; awarie, zatrzymanie i `Stopping` -> `NotRunning` kasują i ignorują; `PageSessionReady` kasuje; `native` i nieznany `appId` ignorowane); jeden test w `OrchestratorOskTests` dostosowany. Vitest: `text-focus.test.ts` (runtime) i `drivers/netflix/text-focus.test.ts` dopisują oba porządki `focusin` względem pierwszego `screen` (DW-109) i brak ponowienia faktu po powrocie aktywacji okna (AD-7).

**Pomiar Chromium (krok 6c i 6d `tools/check-osk-netflix.ps1`, Edge w `--kiosk`).** Utrata aktywacji okna (Home, obce okno): `blur` i `focusout` pola, pole zostaje `activeElement`, `document.hasFocus()` `false`. Powrót aktywacji: `focus` okna, potem `focus` i `focusin` pola z `hasFocus() true`. Zwykłe `focus()` pola w oknie bez aktywacji nie wywołuje zdarzeń do chwili aktywacji; kontrola tworzy więc pole z fokusem w `Background` przez `Emulation.setFocusEmulationEnabled` na własnym połączeniu CDP (nie produkt, lista CDP z AD-1 bez zmian). Home przy otwartej OSK: `blur` pola i `false` w `Background`.

**Weryfikacja (UM760).**
- `dotnet test`: 3491 z 3491 zielonych (cały zestaw, bez otwartego Notatnika; przebieg końcowy po poprawkach z przeglądu).
- `web/`: `npm run contracts`, `npm run typecheck`, `npm test` (52 pliki, 1982 testy) zielone.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`, potem `tools/check-osk-netflix.ps1`: kod 0 (dowody w `logs\osk-netflix-evidence-20261114-073106`): krok 6d, runda `home-open` (Home przy otwartej OSK, F2 po powrocie: `oskIgnored noTextFocus`), rundy `home-field-tile` i `home-field-foreign` (pole z fokusem w `Background`, `true` zapamiętane, powrót niczego nie otwiera, F2 otwiera OSK z powodem `keyboard`), zero `oskWindowActivated` w całym przebiegu. Pierwszy przebieg (bez emulacji fokusu) dał kod 2 z krokiem 6d „nie dotyczy” z powodem: zwykłe `focus()` w `Background` nie daje zdarzeń; przy powrocie przełączeniem z zewnątrz `focusin` dochodził jednak w `Background` i F2 otwierało OSK.
- `tools/check-netflix-dpad.ps1` (kroki 1-17): pierwszy przebieg kod 1 wyłącznie na kroku 14 (`watch-keys-held`: 2 skoki zamiast co najmniej 3 w serii przytrzymanej strzałki na odtwarzaczu Netflixa; zmiana nie dotyka `web/page` ani odtwarzacza), drugi przebieg bez zmian w kodzie: kod 0, `VERDICT PASS` (`netflix-dpad-evidence-20261114-073939`). Krok 14f traktuję jako niestabilny pomiar tempa odtwarzacza, bez nowego wpisu w rejestrze.
- `tools/check-netflix-pause.ps1`: pierwszy przebieg kod 1 w kroku 8e (`page-error-hidden`: brak wideo 20 s po powrocie) i w `restore` (DW-165: pozycja odcinka na koncie po przebiegu wymaga sprawdzenia, przed przebiegiem 83.04 s), czyli poza krokiem 9b i bez związku z pamięcią `textFocus`; drugi przebieg bez zmian w kodzie: kod 0, `VERDICT PASS` (`netflix-pause-evidence-20261114-075025`, krok 9b w werdykcie). Ryzyko: po pierwszym przebiegu pozycja tytułu na prawdziwym koncie Netflix mogła zostać przesunięta (DW-165).
- `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1` w 5.1 i pwsh 7: kod 0.

## Plan Change Log

## Review Triage Log

### 2026-11-14 — Review pass
- verdicts: 20 findings — high 0, medium 0, low 15, false 5, maybe-false 0 (patche: 5 wierszy low; pozostałe odrzucone z uzasadnieniem)
- findings:
  - `[low]` `[patch]` blind-hunter: komentarz mówi, że `Starting` jest osiągalny tylko z `NotRunning` i `Failed`, a restart wchodzi w `Starting` ze `Stopping` w jednym kroku (`Orchestrator.Stop.cs`) — komentarz poprawiony, jawne `ForgetTextFocusOfSession` zostaje.
  - `[low]` `[reject]` blind-hunter: kasowanie pamięci w trzech miejscach zamiast jednego — AD-7 opisuje dokładnie te dwa miejsca (koniec `Handle`, wejście w `Starting`); jawne wywołania są zbędne tylko dziś, a chronią przed nową drogą do `Starting`; zmiana wymagałaby jednego setera stanu w całym Core.
  - `[low]` `[reject]` blind-hunter: krok 6d wylicza `$expectOpen` z faktów strony, więc `true` w `Foreground`, które nie otworzyło OSK, przeszłoby jako „zapamiętane” — otwarcie OSK z `true` w `Foreground` pokrywają testy Core, a kroki 2, 6b i 7 tej samej kontroli; 6d mierzy bramkę `Keyboard`, a nie DW-109.
  - `[low]` `[reject]` blind-hunter: tekst `VERDICT PASS` i brak Alt+Tab — rundy bez zapamiętanego pola to kod 2, gdy żadna nie doszła; Alt+Tab zastępuje pulpit (`GetShellWindow`) i `SetForegroundWindow`, jak od 8.8 (plan 8.8, „Alt+Tab nie był mierzony osobno”); poprawka dotyczyłaby planu.
  - `[low]` `[reject]` blind-hunter: pole z fokusem poza `Foreground` powstaje przez `Emulation.setFocusEmulationEnabled`, a w `$send` brak dopasowania `id` — to technika kontroli (nie produktu, AD-1 bez zmian), bez `Runtime.enable` na tym połączeniu nie przychodzą zdarzenia, a błąd daje `$false` i zwykłe `focus()`.
  - `[false]` `[reject]` blind-hunter: pełny `dotnet test` po ostatniej zmianie nie był uruchomiony — uruchomiony: 3491 z 3491 zielone (po dopisaniu testu nowej sesji w tle jeszcze raz przed końcem).
  - `[low]` `[patch]` blind-hunter: kroki 14f dpad i 8e pauzy czerwone raz bez wpisu w rejestrze — DW-255 (8e) i `Update` w DW-156 (14f), z dowodami przebiegów.
  - `[low]` `[patch]` blind-hunter: `Update` w DW-110/DW-254 mówią „zbudowane/zamknięte”, a `status: open` — DW-254 `done` z `resolution`, DW-110 zostaje `open` z powodem (granica reconnect, TV w odbiorze).
  - `[false]` `[reject]` blind-hunter: plik planu w stanie roboczym (checkboxy, status, puste logi) — to sprawa tego przejścia i kroku Finalize; poprawka byłaby edycją planu.
  - `[low]` `[patch]` blind-hunter: dwa nowe testy Vitest mają polskie tytuły — przetłumaczone na angielski.
  - `[low]` `[reject]` blind-hunter: luka pamięci przy utraconym późnym `false` po Home przy otwartej OSK i przy zdjęciu pola w `Background` — pole zdjęte w oknie bez aktywacji wykrywa `reconcile` przy `focus` okna; utrata `false` przez CDP to `PageSessionReady`, który kasuje pamięć; skutek to OSK nad stroną bez pola, którą AD-8 dopuszcza.
  - `[false]` `[reject]` blind-hunter: konsumenci pola `ignored` w innych kontrolach — sprawdzone: `steps-11-search.ps1` wymaga `ignored: false` w `Foreground`, dpad przeszedł kodem 0.
  - `[low]` `[reject]` edge-case-hunter: `true` starego dokumentu po restarcie w `Starting` zostałoby zapamiętane — poprzedni proces już nie żyje (`CdpLost`, `ProcessExited`), a `PageSessionReady` nowego dokumentu kasuje pamięć przed pierwszym faktem; skutek bezpieczny.
  - `[low]` `[reject]` edge-case-hunter: zapamiętane `true` po utraconym `false` pozwala `Keyboard` otworzyć OSK bez pola — jak wyżej (`reconcile`, `PageSessionReady`).
  - `[low]` `[reject]` edge-case-hunter: rejestrator kontroli ma limit 400 zdarzeń z `shift()` — każdy dokument zaczyna od nowej tablicy, a runda 6d zapisuje kilka zdarzeń.
  - `[low]` `[patch]` edge-case-hunter: to samo co pierwszy wiersz blind-hunter (komentarz `Starting`).
  - `[false]` `[reject]` verification-gap: brak luk — brak wiersza do zamknięcia.
  - `[false]` `[reject]` intent-alignment: czytanie R-B (strona ponawia fakt) i R-C (sam powrót otwiera OSK) nie jest zbudowane — AD-7 („Kierunek DW-110”, Winston, 2026-11-14 (auto)) wybrał pamięć hosta, a ticket dopuszcza obie drogi („np.”); `Keyboard` otwiera, a `true` w `Foreground` otwiera jak dotąd.
  - `[low]` `[reject]` intent-alignment: kontrola ustawia pole poza `Foreground` emulacją fokusu, a „pole trzymane w Foreground przez Home” ma tylko Core — w produkcie `osk{false}` zdejmuje pole przy Home (zmierzone w kroku 6d `home-open`), więc ten stan nie powstaje naturalnie; poprawka byłaby zmianą założeń planu.
  - `[low]` `[reject]` intent-alignment: granica reconnect (`PageSessionReady` kasuje pamięć) — zapisana w AD-7 i DW-110 jako przyjęta.

## Design Notes

Pamięć jest zbiorem `appId`, a nie jednym polem, bo fakt zapamiętany w `Background` należy do innej aplikacji niż ta w `Foreground`. Sweep po każdym kroku czyści tylko stany, w których fakt jest ignorowany (`NotRunning`, `Stopping`, `Failed`); wejście w `Starting` jest osiągalne wyłącznie z nich, więc samo jest „kasujące” zgodnie z AD-7, a fakt zgłoszony już w `Starting` przeżywa sweep.

Home przy otwartej OSK: `osk{false}` woła `onOskClosed`, które zdejmuje pole (`blur()`), więc późne `false` z okna bez aktywacji idzie jako fakt `Background` i kasuje pamięć. Pole „z fokusem poza `Foreground`” powstaje więc naturalnie z faktu `true` zgłoszonego w `Starting` lub `Background` (późny autofokus, DW-110); kontrola odtwarza je przez `focus()` w CDP.

## Verification

**Commands:**
- `dotnet test` (bez otwartego Notatnika) -- expected: wszystkie zielone.
- w `web/`: `npm run contracts`, `npm run typecheck`, `npm test` -- expected: kod 0.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`, potem `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` -- expected: kod 0, w dowodach `focusout`/`focusin` dla Home, powrotu i obcego okna.
- `tools/check-netflix-dpad.ps1` (kroki 1-17) i raz `tools/check-netflix-pause.ps1` -- expected: kod 0, krok 9b kontroli pauzy poza werdyktem (DW-230).
- `tools/check-checks-module.ps1`, `tools/check-run-entries.ps1` w 5.1 i pwsh 7 -- expected: kod 0.

**Manual checks (if no CLI):**
- Pomiar `focusout`/`focusin` Chromium przy Home, powrocie i obcym oknie zapisany w planie; obserwacje DW-126, 146, 147, 150-152, 154, 156 i 165 odnotowane.

## Auto Run Result

Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series), 2026-11-14. Status: built.

**Zmiana.** Orchestrator pamięta ostatni fakt `textFocus` każdej aplikacji `web` także w `Starting` i `Background` (zbiór `_textFocusApps`); wyjście z `Foreground` go nie kasuje, kasują go `PageSessionReady` i stany `NotRunning`, `Stopping`, `Failed` (oraz wejście w `Starting`). Fakt poza `Foreground` ustawia tylko bramkę `Keyboard`; OSK otwiera `Keyboard` albo `true` zgłoszone w `Foreground` (DW-109). `false` z `Background` kasuje pamięć, więc pole zdjęte przez `osk{false}` przy Home nie wraca jako „z fokusem”. Strona bez zmian (tylko testy). Kontrola `tools/check-osk-netflix.ps1` ma krok 6d i rejestrator zdarzeń fokusu (także w 6c).

**Pliki.** `Orchestrator.TextFocus.cs`, `Orchestrator.cs`, `Orchestrator.Launch.cs`, `Orchestrator.Stop.cs` (pamięć i kasowanie), `OrchestratorLoop.cs` (komentarz), `OrchestratorTextFocusTests.cs`, `OrchestratorOskTests.cs`, dwa pliki `text-focus.test.ts`, `tools/check-osk-netflix.ps1`, AD-7 z `.memlog.md`, `deferred-work.md` (DW-109, DW-110, DW-156, DW-250, DW-254 z `Update`/zamknięciem; nowe DW-255).

**Przegląd.** 20 wierszy: 5 patchy (komentarz `Starting`, tytuły testów po angielsku, DW-255 i `Update` DW-156, statusy DW-254 i DW-110), reszta odrzucona z powodem w Review Triage Log. DW-250: część (1) dotyczy aplikacji `foreground`, które nie zgłaszają faktu pola, więc zostaje w odbiorze epiki na UM760 razem z częścią (2) (decyzja (auto)).

**Odstępstwa od briefu.** Kontrola pauzy i kontrola D-pada biegły po dwa razy (pierwsze przebiegi czerwone na krokach 8e/`restore` i 14f, powtórki zielone bez zmiany kodu); bramka mówiła „raz”, DW-166 mówi, że każdy przebieg pauzy może cofnąć pozycję tytułu na koncie o kilka sekund. Krok 9b pauzy (DW-230) przeszedł w przebiegu końcowym, więc nie był wyłączany z werdyktu.

**Follow-up review:** `followup_review_recommended: false` (żaden patch nie był `high`, patche `low`).

**Ryzyka.** Granica reconnect (AD-7, DW-110). Pole poza `Foreground` na żywo powstaje przez emulację fokusu na połączeniu CDP kontroli (nie produktu); pomiar na TV w odbiorze epiki.