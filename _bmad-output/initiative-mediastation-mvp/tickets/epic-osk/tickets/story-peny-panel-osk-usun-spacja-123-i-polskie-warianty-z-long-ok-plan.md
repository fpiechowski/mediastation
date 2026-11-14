---
title: 'Pełny panel OSK: „Usuń”, „Spacja”, „123” i polskie warianty z long OK'
type: 'feature'
ticket: '5'
created: '2026-11-14'
status: built
baseline_revision: '0f869d63802eeef98d1ff50e617278360d6319c6'
route: 'full'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/tickets/epic-osk/tickets/story-peny-panel-osk-usun-spacja-123-i-polskie-warianty-z-long-ok.md'
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md'
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/ux-mediastation/DESIGN.md'
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/ux-mediastation/mockups/key-netflix-search-osk.html'
  - '{project-root}/AGENTS.md'
warnings: ['oversized']
deferred:
  - summary: >-
      Przytrzymanie OK na „Usuń” kasuje jeden znak, bo model bierze OK tylko w fazie `press`.
    evidence: |-
      `OskPanelModel.Apply` nie ma gałęzi `Ok` + `Repeat`; EXPERIENCE i wpis 8.5 nie przewidują powtarzania, więc to decyzja UX. Zapisane jako DW-241.
    location: >-
      src/MediaStation.App/Shell/OskPanelModel.cs (Apply)
    severity: low
---

<intent-contract>

## Intent

**Problem:** Panel OSK z 8.4 ma tylko litery QWERTY i „Gotowe”: nie ma „Usuń”, „Spacji”, warstwy „123”, znaczników wariantów ani rzędu wariantów, więc nie da się wpisać polskiego znaku ani poprawić pomyłki. Host nie ma też wysyłki Backspace (AD-1, część OSK listy, już w architekturze `0f869d6`).

**Approach:** Model panelu dostaje warstwy (litery, „123”), klucze „Usuń”, „Spacja”, przełącznik warstwy i rząd wariantów jako swój stan; okno WPF rysuje je ze słownika tokenów, bez okien potomnych (AD-9). Port wysyła „Usuń” przez nowe `IWebTextSink.DeleteBackward(appId)` (para `rawKeyDown`+`keyUp` VK 8, osobna część listy w `BrowserHost.TrustedKeys.cs`), a „Spację” i warianty przez istniejące `InsertText`. Kontrola `tools/check-osk-netflix.ps1` wpisuje słowo z cyfrą, spacją i polskim znakiem przez long OK i „Usuń”.

## Boundaries & Constraints

**Always:**
- `description` i `verify` wpisu 8.5 wiążą. AD-1 (część OSK listy), AD-9 „Panel OSK w WPF” i AD-16 budują dokładnie według architektury.
- Backspace: dwie rozłączne części listy w `BrowserHost.TrustedKeys.cs` (strona: `Space`, `ArrowLeft`, `ArrowRight`; OSK: `Backspace`); wysyła wyłącznie `DeleteBackward` wołane z kodu okna OSK (`WindowOskPort`); para `rawKeyDown`+`keyUp`, VK 8, bez `text` i `commands`, `modifiers: 0`, obie połówki startują synchronicznie bez `await` pomiędzy; brak sesji, kanału lub błąd wysyłki to `warn textInsertDropped {appId, reason}` bez treści; `trustedKey` z `Backspace` daje `trustedKeyRejected {notAllowed}`.
- „Usuń” woła `DeleteBackward` tylko dla Action przyjętej przez panel (bieżący `showId`, świeża, przed `HideOsk`) i celu `web`; cel `foreground` nie woła go wcale (to wpis 8.7).
- Rząd wariantów i warstwa „123” to stan modelu panelu; okno nie dostaje `Popup`, okien potomnych ani `Button`; kolory i wymiary tylko ze słownika `OskResources.xaml`; widoczność okna tylko przez WindowManager.
- Back w rzędzie wariantów zamyka rząd bez Eventu i stawia fokus na klawiszu bazowym; Back bez rzędu to `OskCloseRequested{back}`. Long OK na klawiszu bez wariantów nic nie wstawia; long OK na literze z wariantami nie wstawia litery bazowej.
- Tekst i znaki nie trafiają do logów, Intents, Events, snapshotu ani view-modelu (AD-9, AD-13); log `oskActionApplied` mówi tylko, co zrobił panel.
- Nowe komentarze po angielsku; nowe DW od DW-239; brak operacji zasilania i ekranu; `hitl = false`.

**Never:**
- Wspólna funkcja wysyłki z `OnTrustedKey`, `DispatchTrustedKeyAsync` albo `DropTrustedKey`; wywołanie `.DeleteBackward(` poza `Platform/Window/*Osk*` i `Shell/Osk*`.
- Cel `foreground` („Usuń” = VK_BACK, `SendInput`) i fokus pod kursorem oraz klik w panelu (8.6, 8.7); `Runtime.enable`; merge, push, tag; kontrola pauzy (DW-166); zmiana innych epik.
- Przebudowa reguły AD albo kod wbrew AD: `Status: blocked` z pytaniem pod `Open`.

## I/O & Edge-Case Matrix

| Scenariusz | Wejście / stan | Oczekiwane | Błąd |
|---|---|---|---|
| Usuń | OK `press` na „Usuń”, cel `web`, bieżący `showId` | jedno `DeleteBackward(appId)`; kolejność `InsertText`, `DeleteBackward`, `InsertText` zachowana | brak sesji/kanału/błąd CDP → `warn textInsertDropped` bez treści |
| Usuń, `foreground` | OK na „Usuń”, cel `foreground` | nic nie wysłane, `warn oskTextDropped` (`noSink`) | — |
| Usuń, nieświeża | inny `showId`, starsza niż próg, po `HideOsk` | nic nie wysłane | wpis `oskActionDropped` |
| Spacja | OK na „Spacja” | `InsertText(" ")` | jak litera |
| „123” | OK na „123” / „abc” | warstwa przełączona, fokus na kluczu przełącznika nowej warstwy | — |
| Wariant | long OK na a c e l n o s z (warstwa liter) | rząd wariantów otwarty, nic nie wstawione, fokus na pierwszym wariancie; OK wstawia wariant i zamyka rząd (fokus na kluczu bazowym) | — |
| Bez wariantów | long OK na innym klawiszu, w „123”, w rzędzie wariantów | nic | — |
| Back w rzędzie | Back `press` przy otwartym rzędzie | rząd zamknięty, bez wstawiania i bez `OskCloseRequested`, fokus na kluczu bazowym | — |
| Back bez rzędu | Back `press` | `OskCloseRequested{showId, back}` | — |
| Strona prosi o Backspace | `trustedKey` z `Backspace` | `trustedKeyRejected {notAllowed}`, bez CDP | — |

</intent-contract>

## Code Map

- `src/MediaStation.App/Shell/OskPanelModel.cs` -- układ i fokus; dziś `Rows` statyczne (litery + „Gotowe”), `OskKey(Kind, Text, Row, Column, CenterX)`, `OskStep(FocusChanged, Text, Close)`, `Apply` (strzałki, OK `press`, Back). Rozszerzyć o warstwy, nowe rodzaje klawiszy, rząd wariantów, `Delete` w kroku. Linkowane do Core.Tests.
- `src/MediaStation.App/Shell/OskPanelController.cs` -- `Show/Hide/Deliver` z regułami `showId` i świeżości; wystawić widok (`OskView`) dla okna.
- `src/MediaStation.App/Platform/Window/WindowOskPort.cs` -- `IOskSurface.Present(OskKey)` → `Present(OskView)`; `OnDeliver` rozszerzyć o `Delete` (`web` → `IWebTextSink.DeleteBackward`, `foreground` → `warn oskTextDropped noSink`); `Type` zostaje dla znaków i spacji.
- `src/MediaStation.Core/Ports/Ports.cs:74` -- `IWebTextSink` (+ `DeleteBackward`); implementacje: `BrowserHost` (`BrowserHost.TextSink.cs`), `Hosts/MissingWebTextSink.cs`, fake'i w `WindowOskPortTests.cs` (`FakeSink`, `ThrowingSink`).
- `src/MediaStation.App/Hosts/Browser/BrowserHost.TrustedKeys.cs` -- `TrustedKeys` (część strony) zostaje; dodać `OskKeys` (`Backspace`: `new("Backspace","Backspace",8,null)`) i użyć builderów `KeyDownParameters`/`KeyUpParameters`; literał `Input.dispatchKeyEvent` zostaje tylko tu (`DispatchKeyMethod`).
- `src/MediaStation.App/Hosts/Browser/BrowserHost.TextSink.cs` -- `InsertText` jako wzór (sesja, kanał, `DropText`, synchroniczny start wysyłki); tu `DeleteBackward`.
- `src/MediaStation.App/Shell/OskWindow.xaml(.cs)`, `OskResources.xaml`, `OskPlacement.cs` -- okno: stały Viewbox + `Panel` o stałej wysokości 332; dochodzą: warstwa „123”, klucze „Usuń”/„Spacja”/„123”, znacznik wariantów (kropka 7×7 w rogu `text-3`, mockup), rząd wariantów nad rzędami (Canvas, separator `line`), wzrost okna o wysokość rzędu przy otwarciu (86 = 56 + 12 + 2 + 16), ikony backspace/space_bar (mockup, 24-viewBox) obok `check`. Nowe tokeny: `text-2`, `text-3`, `line`.
- `tests/MediaStation.Core.Tests/{OskPanelTests,OskWindowSourceTests,WindowOskPortTests,BrowserHostTests.Osk,BrowserHostTests.Cdp,BrowserHostTests.TrustedKeys}.cs` -- istniejące testy do dostosowania (`OskPanelModel.Rows`, `Focusable = false` ×3, `FakeSink`, test literału `dispatchKeyEvent`, test listy klawiszy); `MediaStation.Core.Tests.csproj` linkuje pliki App.
- `tools/check-osk-netflix.ps1` -- krok 7 chodzi do „Gotowe” `down,down,down,ok` (po zmianie układu klawisz 4. rzędu ma „123” z lewej): `down×3, right×2, ok`; nowy krok 4b ze słowem; `Send-Key -HoldMs` (long 600 ms z `input.json`) z `tools/MediaStation.Checks.psm1`. `tools/check-netflix-dpad/steps-11-search.ps1` używa tylko `down`+`ok` (a) i Back: bez zmian.
- Dokumenty: `architecture-mediastation.md` (AD-1 część OSK „[do zbudowania we wpisie 8.5]” → stan zbudowany; AD-9) i `.memlog.md`, `deferred-work.md` (DW-239+).

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Ports/Ports.cs`, `Hosts/MissingWebTextSink.cs`, `Hosts/Browser/BrowserHost.TrustedKeys.cs`, `BrowserHost.TextSink.cs` -- `IWebTextSink.DeleteBackward(appId)`; `OskKeys` z `Backspace`; implementacja w hoście (rawKeyDown+keyUp synchronicznie, `warn` bez treści) i w `MissingWebTextSink` -- AD-1.
- [x] `src/MediaStation.App/Shell/OskPanelModel.cs`, `OskPanelController.cs` -- warstwy liter i „123”, klucze Delete/Space/Layer, `OskVariants` (a→ą, c→ć, e→ę, l→ł, n→ń, o→ó, s→ś, z→ź ż), long OK otwiera rząd, OK wstawia wariant, Back w rzędzie, nawigacja w rzędzie, `OskView` -- AD-9, EXPERIENCE OSK 2–5.
- [x] `src/MediaStation.App/Platform/Window/WindowOskPort.cs` -- `Present(OskView)`, `Delete` do sinku tylko dla `web`, log `oskActionApplied` z `deleted` -- AD-1, AD-9.
- [x] `src/MediaStation.App/Shell/OskWindow.xaml(.cs)`, `OskResources.xaml` -- rysowanie warstw, klawiszy specjalnych, znaczników, rzędu wariantów i wzrostu okna; tokeny `text-2`, `text-3`, `line` -- AD-9, DESIGN.
- [ ] testy w `tests/MediaStation.Core.Tests` (i dopasowanie istniejących) -- inwentarz, „123”, rząd wariantów dla każdej litery, Back w rzędzie/bez rzędu, long OK bez wariantów, powtórka ścieżek kontroli; rozłączność list, `trustedKey Backspace`, test źródeł `.DeleteBackward(`, port (`web` raz, `foreground` wcale, `showId`/próg/`HideOsk`), kolejność `InsertText`/`DeleteBackward`/`InsertText` z fałszywym CDP, spacja przez `Input.insertText`, brak okien potomnych w oknie, tokeny z DESIGN.
- [x] `tools/check-osk-netflix.ps1` -- krok 4b: słowo `zqzq1 ą` przez „123”, „Usuń”, „Spacja” i long OK, zapytanie `/search?q=` po każdym kroku; „Gotowe” w kroku 7 po nowej ścieżce; brak polskiego znaku w logach.
- [x] `architecture-mediastation.md` + `.memlog.md`, `deferred-work.md` -- AD-1 stan zbudowany `[ticket 8.5]`, AD-9 układ, nowe DW od DW-239.

**Acceptance Criteria:**
- Given `dotnet test` (Core.Tests i App.Tests), then zielone, w tym Backspace przez `Input.dispatchKeyEvent` i spacja przez `Input.insertText`, a test okna dalej nie znajduje okien potomnych.
- Given produkt z wybranym profilem Netflixa na UM760, when `tools/check-osk-netflix.ps1`, then kod 0: słowo z cyfrą, spacją i polskim znakiem przez „123”, „Usuń”, „Spacja” i long OK daje oczekiwane `/search?q=`, zero `oskWindowActivated`, tekst-znacznik nie występuje w logach.
- Given gałąź 8.5, when `tools/check-netflix-dpad.ps1`, then kod 0 na krokach 1–17 (nie dotyczy tylko z przyczyny spoza kodu).

## Implementation Notes

Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series), 2026-11-14 (auto).

- Zbudowane wedlug planu: `IWebTextSink.DeleteBackward` + `BrowserHost.OskKeys`, model panelu z warstwami i rzedem wariantow (`OskView`), port (`Delete`, `deleted` w `oskActionApplied`), okno WPF (tokeny `text-2`, `text-3`, `line`, ikony, znacznik, wzrost okna o 86), krok 4b kontroli, AD-1/AD-9, `.memlog.md`, DW-239 i DW-240.
- Odchylenie (auto): `OskStep.FocusChanged` znaczy "zmienil sie klawisz z fokusem", wiec obejmuje tez zmiane warstwy i rzedu (kazda przenosi fokus); osobnej flagi nie ma. Back w rzedzie zwraca krok z `FocusChanged` bez `Close`.
- Odchylenie kontroli: "Usun" to prawdziwy `keydown Backspace` w polu (AD-1), wiec krok 4b oczekuje dokladnie jednego keydown (Backspace, w polu) i potem zeruje rejestrator, zamiast wymagac ciszy strony po 4b.
- Dowody: `dotnet build MediaStation.slnx -c Release` 0 ostrzezen; `dotnet test` Core.Tests 3268 zielonych, App.Tests 24 zielone; `tools/check-osk-netflix.ps1` kod 0 (dowody `osk-netflix-evidence-20261114-012615`, zrzuty `osk-symbols.png`, `osk-variants.png`, `osk-word.png`; slowo z cyfra, spacja i polskim znakiem daje oczekiwane `/search?q=` po kazdym kroku, zero `oskWindowActivated`, ani znacznik, ani polski znak nie wystepuja w logu); `tools/check-netflix-dpad.ps1` kod 0 (`netflix-dpad-evidence-20261114-012752`).
- `web/` bez zmian; `npm run contracts` i `npm run typecheck` zakonczone sukcesem.

## Plan Change Log

## Review Triage Log

### 2026-11-14 — Review pass
- verdicts: 18 findings — high 0, medium 0, low 18, false 0, maybe-false 0
- findings (Blind Hunter):
  - `[low]` `[reject]` `DeleteBackward` na wspólnym `IWebTextSink` zamiast wąskiego interfejsu, AD-1 pilowany testem źródeł — kształt (`IWebTextSink.DeleteBackward(appId)`, test źródeł `.DeleteBackward(`) jest wprost w AD-1 (`0f869d6`); wąski interfejs to zmiana AD, a ona idzie przez Winstona.
  - `[low]` `[reject]` kolejność `Input.insertText` względem `Input.dispatchKeyEvent` gwarantowana tylko przy wysyłce — AD-9 definiuje kolejność jako kolejność wysyłek, test z fałszywym CDP ją pilnuje, a żywa kontrola 4b (litera, „Usuń”, spacja, wariant) dała oczekiwane `/search?q=` po każdym kroku; pilot nie wysyła klawiszy szybciej niż co kilkadziesiąt ms; naprawa to czekanie na odpowiedzi, czyli nowa gałąź w ścieżce wpisywania.
  - `[low]` `[defer]` przytrzymanie OK na „Usuń” kasuje jeden znak (brak `repeat`) — brak w wymaganiach i w EXPERIENCE; decyzja UX; DW-241. (Ta sama przyczyna: Edge Case Hunter 2.)
  - `[low]` `[reject]` półwysłana para Backspace zostawia klawisz wciśnięty — `CdpSession.SendAsync` jest `async`, błędy wracają w zadaniu, a `_sendGate` szereguje obie połówki; jedyna droga do rozjazdu to zerwany socket między nimi, a wtedy strona i tak ginie, więc stan klawisza nie ma znaczenia; kompensujący `keyUp` to dodatkowa gałąź bez nazwanej szkody. (Ta sama przyczyna: Edge Case Hunter 1.)
  - `[low]` `[reject]` log `textInsertDropped` dla „Usuń” nie odróżnia operacji, brak `ThrowIfNull` w `MissingWebTextSink` — AD-1 wprost nakazuje `warn textInsertDropped {appId, reason}` „jak przy znaku”; `MissingWebTextSink.InsertText` też nie ma `ThrowIfNull` (stan sprzed zmiany).
  - `[low]` `[reject]` duplikacja geometrii (kod, XAML, testy, skrypt), `DoneWalk` dwa razy, kontrola nie sprawdza fokusu — szerokości kodu i XAML pilnuje test tokenów, ścieżki kontroli testy modelu; powtórzenie ścieżki w dwóch testach to koszt czytelności, nie wada; skrypt czyta skutek (`typed`/`deleted` i `/search?q=`), co jest właściwym dowodem.
  - `[low]` `[reject]` `OskView` porównywany po referencji listy wariantów — używa tego tylko jeden test, produkcja nie porównuje widoków; ta sama instancja `_variants` jest zamierzona.
  - `[low]` `[reject]` `Dictionary<OskKey, KeyVisual>` rośnie o klawisze wariantów — klucz ma wartość (`CenterX`), więc różnych wariantów jest co najwyżej 9; ograniczone, a `ShowVariants` odbudowuje tylko dzieci kanwy.
  - `[low]` `[reject]` wysokość okna zmienia się w trakcie `Present`, bez testu — kolejność pokazania i zmiany rozmiaru nie daje wady mierzalnej (zrzut `osk-variants.png` zgodny z mockupem, zero `oskWindowActivated`); kosmetyka jednej klatki, a WPF-owej kolejności nie da się sprawdzić w teście bez pulpitu.
  - `[low]` `[reject]` model zakłada, że long OK nie daje też `press`, test nazwany zbyt szeroko — kontrakt `long` zamiast `press` należy do `InputPolicy` (AD-8); skutek na żywo sprawdza krok 4b (po long OK i OK w polu jest tylko wariant, bez litery bazowej); nazwa testu dotyczy `repeat`/`long` w modelu.
  - `[low]` `[reject]` stałe `Task.Delay(50)` w negatywnych oczekiwaniach — ten sam wzorzec stoi w testach hosta od 8.4; nie wykazano fałszywego zielonego.
  - `[low]` `[reject]` brak warstwy Shift i wielkich liter — inwentarz EXPERIENCE (OSK 2) i wpis 8.5 ich nie mają, a wyszukiwarka Netflixa nie rozróżnia wielkości; `foreground` (8.7) może to osobno rozstrzygnąć.
  - `[low]` `[reject]` w rzędzie wariantów strzałki góra/dół nic nie robią, a tabela `OskVariants` bez testu zgodności — EXPERIENCE zamyka rząd Backiem, a wybór wariantu OK; test pokrywa `HasVariants` dla a c e l n o s z i resztę bez.
  - `[low]` `[patch]` strażnik polskiego znaku w dowodach sprawdzał tylko znak, nie `ą` — dopisane `ą` i `Ą` także dla `measurements.jsonl` (jedna linia w `tools/check-osk-netflix.ps1`, parsowanie w Windows PowerShell 5.1 i pwsh bez błędów; poprawka zastosowana bezpośrednio, bo to jedna linia skryptu, a nie wznawiałem sesji implementującej). Druga część („10 × left wolno”) odrzucona: każdy `left` na krawędzi też daje wpis `oskActionApplied`.
- findings (Edge Case Hunter):
  - `[low]` `[reject]` półwysłana para Backspace — jak wyżej (Blind Hunter 4).
  - `[low]` `[defer]` brak `repeat` na „Usuń” — jak wyżej, DW-241.
  - `[low]` `[reject]` test źródeł `.DeleteBackward(` pomija grupę metod, `nameof` i wywołanie rozbite na linie — AD-1 opisuje dokładnie ten test (wywołanie `.DeleteBackward(`); dodatkowo interfejs dostają tylko `WindowOskPort` i hosty (konstruktor `WindowOskPort` bierze `IWebTextSink`), a strona nie ma żadnej drogi do metody.
  - `[low]` `[reject]` `WithoutComments` wycina `//` w literałach napisów — ta sama funkcja i wzorzec w `OskWindowSourceTests.Code` z 8.4; ukrycie wywołania wymagałoby napisu z `//` w tej samej linii co wywołanie.
- findings (Verification Gap Reviewer): brak.
- Intent Alignment Auditor: opisowy, bez findings; wskazał rozbieżności powierzchni: klawisz bez elementu nazwanego `osk-variants-row` (nazwa komponentu DESIGN, bez wpływu na zachowanie), okno WPF sprawdzane tylko testami źródeł i tokenów oraz żywą kontrolą, a dowód zamiany długiego OK na wpis jest w kontroli 4b (nie w teście jednostkowym `InputPolicy`).

## Design Notes

- Układ (auto, 2026-11-14): litery: `qwertyuiop` / `asdfghjkl` / `zxcvbnm` + „Usuń” (200) / „123” (200), „Spacja” (904), „Gotowe” (260), jak mockup. „123”: `1234567890` / `@ . _ -` / „Usuń” / „abc”, „Spacja”, „Gotowe”; 4 rzędy jak litery, więc okno ma tę samą wysokość. Klawisz przełącznika jest w tym samym miejscu (4. rząd, kolumna 0), więc fokus po przełączeniu zostaje pod kciukiem.
- Rząd wariantów (auto): klawisze wariantów stoją w kolumnach klawisza źródłowego (`CenterX` źródła, kolejny o jeden krok), jak mockup; okno rośnie w górę o 86 px sceny, więc panel nie skacze w dół, a granica okna zawsze równa się widocznemu panelowi (ClipCursor 8.6). Klawisz źródłowy ma kolor `line`, fokus na pierwszym wariancie.
- Ikony „Usuń” i „Spacja” z mockupu (kontur 24-viewBox, styl Material Symbols Rounded); „check” zostaje Material.
- Ścieżki kontroli (z fokusu `q`, `zqzq` wpisane): `1`: `down×3, ok` (123) `up×3, ok`; z powrotem `down×3, ok`; `z`: `up, ok`; „Usuń”: `right×7, ok`; „Spacja”: `down, left, ok`; `ą`: `left, up, up, long ok, ok`. Test modelu odtwarza je, więc skrypt nie zgaduje.

## Verification

**Commands:**
- `dotnet build MediaStation.slnx -c Release` -- expected: 0 błędów, 0 ostrzeżeń
- `dotnet test --project tests/MediaStation.Core.Tests` oraz `dotnet test --project tests/MediaStation.App.Tests` -- expected: zielone
- `cd web; npm run contracts; npm run typecheck` -- expected: sukces (zmian w `web/` brak)
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` -- expected: kod 0
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` -- expected: kod 0, kroki 1–17

**Manual checks (if no CLI):**
- Zrzut panelu z rzędem wariantów i z warstwą „123” w dowodach kontroli.
- „Nie dotyczy” tylko z przyczyn spoza kodu (bramka „Kto ogląda?”, `limit`, blokada foreground, brak sesji Netflixa).

## Auto Run Result

Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series), 2026-11-14 (auto).

**Zmiana.** Pełny panel OSK według AD-1 (część OSK listy) i AD-9: warstwa „123” (`1234567890`, `@ . _ -`, „Usuń”, „abc”), klucze „Usuń” i „Spacja”, znacznik wariantów (kropka `text-3`) i rząd wariantów jako stan `OskPanelModel` (long OK otwiera rząd bez litery bazowej, OK wstawia wariant i zamyka rząd, Back w rzędzie zamyka go bez Eventu z fokusem na kluczu bazowym, Back bez rzędu to `OskCloseRequested{back}`). Okno WPF rysuje to z nowych tokenów (`text-2`, `text-3`, `line`), a przy otwartym rzędzie rośnie w górę o 86 px sceny. „Usuń” to `IWebTextSink.DeleteBackward(appId)`: para `rawKeyDown`+`keyUp` VK 8 z osobnej części listy (`BrowserHost.OskKeys`), wołana tylko z `WindowOskPort` dla celu `web`; „Spacja” i warianty idą przez `InsertText`. Kontrola `tools/check-osk-netflix.ps1` ma krok 4b (słowo `zqzq1 ą` przez „123”, „Usuń”, „Spacja” i long OK, `/search?q=` po każdym kroku) i nową ścieżkę do „Gotowe”. AD-1 i AD-9 oraz `.memlog.md` zaktualizowane ze znacznikiem `[ticket 8.5]`; nowe DW-239, DW-240, DW-241.

**Pliki.** `Ports.cs`, `BrowserHost.TextSink.cs`, `BrowserHost.TrustedKeys.cs`, `MissingWebTextSink.cs` (host i port tekstu); `OskPanelModel.cs`, `OskPanelController.cs`, `WindowOskPort.cs` (model i port); `OskWindow.xaml(.cs)`, `OskResources.xaml` (okno); testy `OskPanelTests`, `WindowOskPortTests`, `BrowserHostTests.Osk/TrustedKeys`, `OskWindowSourceTests`; `tools/check-osk-netflix.ps1`; `architecture-mediastation.md`, `.memlog.md`, `deferred-work.md`.

**Przegląd.** 18 findings (wszystkie `low`): 1 patch (strażnik polskiego znaku w dowodach także w postaci `ą`), 2 defer (DW-241, brak `repeat` na „Usuń”; ta sama przyczyna), 15 odrzuconych z powodem w logu (m.in. kształt `IWebTextSink` i test źródeł wprost z AD-1, kolejność CDP, półwysłana para klawisza, brak Shift, duplikacja geometrii). Verification Gap: brak findings. Intent Alignment: opisowy.

**Weryfikacja (UM760).** `dotnet build MediaStation.slnx -c Release` 0 ostrzeżeń, 0 błędów; `dotnet test` Core.Tests 3268/3268 i App.Tests 24/24 (uruchomione przez Build auto po budowie; po poprawce przeglądu `OskWindowSourceTests` 32/32); `npm run contracts` i `npm run typecheck` zielone (brak zmian w `web/`). Żywe: `tools/check-osk-netflix.ps1` kod 0 (`osk-netflix-evidence-20261114-012615`; M1–M4, M6, krok 4b z oczekiwanym `/search?q=` po każdym kroku, zero `oskWindowActivated`, ani znacznik, ani polski znak nie występują w logu; zrzuty `osk-symbols.png`, `osk-variants.png`, `osk-word.png`); `tools/check-netflix-dpad.ps1` kod 0 na krokach 1–17 (`netflix-dpad-evidence-20261114-012752`, bez problemów). Po poprawce przeglądu (jedna linia skryptu) tylko parsowanie skryptu (Windows PowerShell 5.1 i pwsh, 0 błędów); żywego przebiegu nie powtarzano. `tools/check-netflix-pause.ps1` nie biegła (poza `verify` wpisu, DW-166; krok 9b i tak jest wyłączony z werdyktu przez DW-230).

**Ryzyka.** Okno rośnie i maleje przy rzędzie wariantów, więc `ClipCursor` i trafianie kursorem z 8.6 muszą to uwzględnić (DW-240). Token `osk-variants-row.background` w DESIGN.md nie ma odpowiednika w mockupie (DW-239). Brak powtarzania „Usuń” (DW-241). „Usuń” w polu Netflixa to prawdziwy `keydown` Backspace (AD-1), więc kontrola 4b oczekuje dokładnie jednego `keydown` po tym kroku. „Usuń” przy celu `foreground` zostaje do 8.7.

**Zalecenie przeglądu uzupełniającego:** `false`. Patchów: 1 `low`; zero `high` i `medium`.
