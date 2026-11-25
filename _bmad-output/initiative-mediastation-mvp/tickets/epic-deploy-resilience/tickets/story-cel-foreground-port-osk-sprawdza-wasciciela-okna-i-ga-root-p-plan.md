---
title: 'Cel foreground: port OSK sprawdza właściciela okna i GA_ROOT przed każdym znakiem, a pierwsze odrzucenie zamyka OSK z powodem targetLost (DW-250)'
type: 'feature'
ticket: 7
created: '2026-11-25'
status: 'done'
baseline_revision: '7f78cda42fd9b753884f86d9dcd4cd29c5ecd08b'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: [oversized]
deferred: []
---

Maszyna planu: UM760 (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), sprawdzone poleceniem z AGENTS.md 2026-11-25.

<intent-contract>

## Intent

**Problem:** Gdy nad celem `foreground(hwnd)` (Notatnik, UI Moonlighta, Plex) inne okno przejmie pierwszy plan, port OSK dalej woła sink, a każdy znak ginie jako `textInsertDropped foregroundMismatch` widoczny tylko w logu, przy otwartej OSK (DW-250, część 2).

**Approach:** Decyzja Winstona AD-9 „Cel `foreground` po zmianie okna” (2026-11-25) jak napisana: port przed każdym znakiem i „Usuń” celu `foreground` sprawdza właściciela uchwytu (10.9) i `GA_ROOT` okna na pierwszym planie; pierwsze odrzucenie w pokazaniu wysyła `OskCloseRequested{showId, key: targetLost}`, a Orchestrator zamyka OSK jak „Gotowe” z `oskClosed {reason: targetLost}` bez `action`.

## Boundaries & Constraints

**Always:**
- Kolejność sprawdzeń w porcie: najpierw `IsUnusable` (jak dziś `oskActionDropped closed`), potem właściciel (`targetChanged`), potem `GA_ROOT` (`targetNotForeground`). Oba sprawdzenia na wątku okna, tą samą funkcją co sink (`Win32ForegroundTarget.IsForeground`), wstrzykniętą delegatem obok `windowOwner`.
- Każdy odrzucony znak i „Usuń” daje jeden `warn oskTextDropped {showId, reason}` (klucze dokładnie `showId`, `reason`), bez treści; `OskCloseRequested{targetLost}` najwyżej raz na `showId`.
- `OskCloseKey.TargetLost` na końcu enumu (JSON `targetLost`); `OskReasons.TargetLost = "targetLost"`; `OskTrace.Action` `null`.
- Zamknięcie przez tę samą ścieżkę `CloseOsk(..., restoreRouting: true)` co „Gotowe”: `[HideOsk, SetInputRouting]` z powrotem na aplikację (`app`, gdy jest `Foreground`, inaczej `shell`).
- Sink (`ForegroundTextSink`) i jego `foregroundMismatch` bez zmian.
- Notatnik w testach i kontrolach tylko na własnym pliku testu; na UM760 nie instalować do `%LOCALAPPDATA%\Programs\MediaStation`, nie pisać `config/` użytkownika poza tym, co istniejąca kontrola już robi i przywraca.

**Never:**
- Ponowne ustalenie celu z `AppWindowAttached`, osobny sygnał w panelu, zmiana kształtu `IForegroundTextSink` albo `showId` w pozycjach sinka (DW-249, odrzucone przez Winstona).
- Część (1) DW-250 (wiedza o polu w `foreground`, UIA).
- Zamykanie OSK przy `noSink` (cel `foreground` bez `Hwnd`), przy celu `web` i `none`: te ścieżki bez zmian.
- Zmiany w `web/` (tylko wygenerowane typy z `npm run contracts`, poza git), w `web/page`, w panelu (`OskPanelModel` nigdy nie zwraca `TargetLost`).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Cel na wierzchu | `foreground(h)`, ten sam właściciel, `IsForeground(h)` true | sink `TypeText`/`EraseBackward`, brak `oskTextDropped`, brak posta | — |
| Obce okno na wierzchu | `IsForeground(h)` false | sink nie wołany; `warn oskTextDropped {showId, targetNotForeground}`; jeden post `OskCloseRequested(showId, TargetLost)` | — |
| Drugi znak i „Usuń” po odrzuceniu (przed `HideOsk`) | to samo pokazanie | po jednym `warn` każdy, żadnego drugiego posta | — |
| Zmiana właściciela | `windowOwner(h)` inny/0/rzuca | `targetChanged` (jak dziś) + jeden post `TargetLost`; `IsForeground` nie jest pytane | wyjątek delegata = odrzucenie |
| `IsForeground` rzuca | delegat rzuca | traktowane jak `targetNotForeground` (bezpieczny kierunek) | wyjątek nie opuszcza portu |
| Nowe pokazanie | `HideOsk` 1, `ShowOsk` 2, znów obce okno | pokazanie 2 może wysłać własne `TargetLost` | — |
| Orchestrator, bieżący `showId` | `OskCloseRequested(cur, TargetLost)` nad `native`/`moonlight` `Foreground` | `[HideOsk, SetInputRouting(app)]`, bez `SendPageOsk`; trace `Closed`, reason `targetLost`, `Action` null | — |
| Orchestrator, nieaktualny | inny `showId` albo zamknięta OSK | `oskIgnored staleShowId`, brak komend | — |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Contracts/OskCommands.cs` -- `OskCloseKey { Back, Done }` (dopisać `TargetLost` na końcu), `OskCloseRequested`; doc komentarze enumu.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs` -- `OskReasons` (dodać `TargetLost`), `OnOskCloseRequested` (dziś ternary Back/Done: zamienić na `switch` z trzema gałęziami), `CloseOsk` (wołać z `action: null`), `IgnoredOsk`.
- `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs:252-275` -- `LogOsk` pisze `action` tylko gdy nie-null; nic do zmiany, tylko test.
- `src/MediaStation.App/Platform/Window/WindowOskPort.cs` -- konstruktor (nowy opcjonalny `Func<long,bool>? isForeground` po `windowOwner`), `Type`/`Delete` (gałąź `Foreground`), `TargetChanged`, `DropTargetChanged`, `OnShow`/`OnSetTarget` (reset stanu „zamknięcie wysłane” na pokazanie), `_post`. Bez delegata port nie sprawdza `GA_ROOT` (istniejące testy bez zmian zachowania).
- `src/MediaStation.App/Platform/Input/Win32ForegroundTarget.cs` -- `IsForeground`, `OwnerOf`: reużyć, nie zmieniać.
- `src/MediaStation.App/CompositionRoot.cs:372-392` -- przekazać `isForeground: Win32ForegroundTarget.IsForeground` obok `windowOwner:`.
- `tests/MediaStation.Core.Tests/WindowOskPortTests.cs:160-205` (`Rig`, dziś `Rig(Func<long,long>? windowOwner)`), `:1591-1720` (testy DW-250 10.9; dwa z nich liczą 2× `targetChanged` w jednym pokazaniu, co zostaje prawdą, ale trzeba dopisać asercje posta).
- `tests/MediaStation.Core.Tests/CoreMessageContractTests.cs:149-151, 205` -- round-trip `key` i `AssertNamedEnum(..., ["back","done"])`.
- `tests/MediaStation.Core.Tests/OrchestratorOskTests.cs:577-635`, `OrchestratorOskClosingTests.cs:132-141`, `OrchestratorLoopTests.cs:1440-1510` -- wzorce testów zamknięcia, pin stringów powodów i `action`.
- `tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs` -- wzorzec: `NotepadWindow.Open()` (własny plik), `KeyHookProbe`, `SinkOnQueue`, obce okno WPF z `TextBox` i `ForegroundHelper.Take` (`:476-537`), `SkipWithoutDesktop`, `[Collection("ForegroundHarness")]`. `MediaStation.App.Tests.csproj` linkuje już `WindowOskPort.cs`, `OskPanelController.cs`, `OskPanelModel.cs`, `IOskWindowVisibility.cs`.
- `tools/check-osk-netflix/foreground.ps1:516-573` (F4), `:575-652` (F5), `:684-711` (`end`) i opis kroków w `tools/check-osk-netflix.ps1:140-152` -- dziś F4/F5 wymagają `textInsertDropped foregroundMismatch` i otwartej OSK, a `end` zera `oskTextDropped`; po zmianie port łapie to pierwszy, więc oczekiwania się zmieniają. `Get-FgOskOpen` (`:151`) liczy `oskOpened` vs `oskClosed`. `moonlight-ui.ps1` nie ma kroku obcego okna: bez zmian.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:2600-2614` (DW-250), architektura AD-8 „Ślad w logu”, AD-9 „Cel `foreground` po zmianie okna”, AD-16 „Rekordy klawiatury ekranowej”: znaczniki „do zbudowania”.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Contracts/OskCommands.cs` -- dopisać `TargetLost` na końcu `OskCloseKey` z komentarzem (port OSK: cel `foreground` stracił okno, AD-9) -- nowa wartość kontraktu.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs` -- `OskReasons.TargetLost`; `OnOskCloseRequested` mapuje `TargetLost` → `CloseOsk(OskReasons.TargetLost, restoreRouting: true)` bez `action`; komentarze `OskCloseAction`/`OskTrace.Action` wymieniają `targetLost` obok `textFocusLost` -- AD-9 „Zamknięcie”.
- [x] `src/MediaStation.App/Platform/Window/WindowOskPort.cs` -- delegat `isForeground`; w gałęzi `Foreground` `Type` i `Delete`: po `TargetChanged` sprawdzić `GA_ROOT` (wyjątek = obce), przy odrzuceniu log `oskTextDropped` z odpowiednim powodem i jedno `OskCloseRequested(showId, TargetLost)` na pokazanie (pole np. `_targetLostShowId` na wątku okna); stałe powodów `targetChanged`/`targetNotForeground` w jednym miejscu; doc komentarze klasy i parametru -- AD-9 „Sprawdzenie w porcie”.
- [x] `src/MediaStation.App/CompositionRoot.cs` -- `isForeground: Win32ForegroundTarget.IsForeground` -- produkt używa sprawdzenia.
- [x] `tests/MediaStation.Core.Tests/WindowOskPortTests.cs` -- `Rig` z opcjonalnym `isForeground`; testy wierszy macierzy portu (obce okno: brak wołań sinka, `warn` z kluczami `showId`,`reason`, dokładnie jeden post na pokazanie przy dwóch znakach i „Usuń”; zmiana właściciela też postuje raz i nie pyta `isForeground`; rzucający `isForeground`; nowe pokazanie postuje znów; cel na wierzchu bez posta; `web`, `none`, `noSink` bez posta i bez pytania delegata; klik myszy i przytrzymanie „Usuń” idą tą samą bramką); istniejące testy 10.9 dostają asercję posta.
- [x] `tests/MediaStation.Core.Tests/CoreMessageContractTests.cs` -- `InlineData(OskCloseKey.TargetLost, "targetLost")`, schemat `osk-close-requested` z `["back","done","targetLost"]`.
- [x] `tests/MediaStation.Core.Tests/OrchestratorOskTests.cs` -- `TargetLost` nad `native` i `moonlight` w `Foreground`: komendy dokładnie `[HideOsk(showId), SetInputRouting(App, typ, pointer)]`, bez `SendPageOsk`, trace `Closed`/`targetLost`/`Action` null; aplikacja już nie `Foreground` → routing `shell`; nieaktualny `showId` i zamknięta OSK → `Ignored staleShowId`; pin `"targetLost"`.
- [x] `tests/MediaStation.Core.Tests/OrchestratorLoopTests.cs` -- wpis `oskClosed` z `reason: targetLost` bez klucza `action`.
- [x] `tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs` (w tej klasie, bo `KeyHookProbe`, `SinkOnQueue` i `ForegroundHelper` są w niej prywatne) -- test z prawdziwym Notatnikiem: prawdziwy `WindowOskPort` (fałszywa powierzchnia i widoczność, prawdziwe `Win32ForegroundTarget.OwnerOf`/`IsForeground`, prawdziwy `ForegroundTextSink` na `SinkOnQueue`), `ShowOsk(foreground(notepad.Hwnd))`, potem obce okno WPF przejmuje pierwszy plan, OK na `q`: pole obcego okna puste, tekst Notatnika = baseline, hook bez zdarzeń z markerem, log ma `warn oskTextDropped targetNotForeground`, brak `foregroundTextSent`, `Posted` = `[OskCloseRequested(showId, TargetLost)]`; drugi OK nie dodaje posta. Kontrola pozytywna w tym samym teście albo osobnym: Notatnik na wierzchu, OK typuje `q`, brak posta (sprzątanie jak w istniejących testach).
- [x] `tools/check-osk-netflix/foreground.ps1` i opis w `tools/check-osk-netflix.ps1` -- F4: zamiast `foregroundMismatch` wymagać w 4 s jednego `oskTextDropped` `targetNotForeground` i `oskClosed` `reason=targetLost` bez `action`, OSK zamknięta, obce okno 0 znaków, `foregroundTextSent` 0, dokument bez zmian; F5 (gdy mierzalny): to samo, a „klawiatura zostaje otwarta” zamienić na „zamknięta z `targetLost`”, zamknięcie przez `Close-FgOsk` tylko gdy dalej otwarta; `end`: `oskTextDropped` dozwolone tylko jako `targetNotForeground` w liczbie zmierzonej w F4+F5, `targetChanged` 0, lista dozwolonych `warn` dostaje `oskTextDropped targetNotForeground` (`foregroundMismatch` zostaje tolerowany, wyścig sinka); tytuły kroków; żaden krok ani przypadek N/A nie znika.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-250: `status: done 2026-11-25` z `resolution` (część 2 zbudowana w 11.7, część 1 przyjęta przez Winstona; otwarte dla odbioru: Plex/okno strumienia Moonlighta) i linia `Update ... Dev 11.7, ran on <maszyna>`.
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- w AD-8 „Ślad w logu”, AD-9 „Cel `foreground` po zmianie okna” i AD-16 zamienić „do zbudowania” na „zbudowane [ticket 11.7, data]”, bez zmiany treści decyzji.

**Acceptance Criteria:**
- Given cel `foreground` nad Notatnikiem i obce okno na wierzchu po pokazaniu OSK, when pierwszy znak z D-pada albo kliku, then OSK znika, log aplikacji ma `warn oskTextDropped {reason: targetNotForeground}` i `info oskClosed {reason: targetLost}` bez `action`, obce okno ma 0 znaków, a dokument Notatnika się nie zmienia.
- Given OSK nad Notatnikiem na wierzchu, when znaki, wariant i „Usuń” (F3, F3v, F3p), then dokument ma dokładnie wpisany tekst, a log nie ma `oskTextDropped` ani `targetLost` (brak fałszywych zamknięć).
- Given gałąź `-Target foreground` kontroli, when uruchomiona po zmianie, then wszystkie kroki F1–F6 i `end` istnieją jak przed zmianą (żaden przypadek nie zniknął), a jej kod wyjścia 0 albo 2 tylko z powodem N/A zapisanym w dowodach.
- Given `dotnet test` na gałęzi, when przebieg, then 0 błędów, a schemat `web/contracts/schema/osk-close-requested.schema.json` po eksporcie ma `targetLost` w `OskCloseKey`.

## Implementation Notes

Dev 11.7, 2026-11-25, maszyna UM760 (MEDIASTATION, F7BSI, EliteMini Series; `baseline_revision` zostaje z planu, `7f78cda`, więc diff obejmuje też commit planu `978a4d3`).

- `OskCommands.cs`: `OskCloseKey.TargetLost` na końcu enumu (JSON `targetLost`), komentarze.
- `Orchestrator.Osk.cs`: `OskReasons.TargetLost`; `OnOskCloseRequested` jako `switch` (`Back`, `TargetLost` bez `action`, reszta `Done`); komentarz `OskTrace.Action` wymienia `targetLost`. `CloseOsk(..., restoreRouting: true)` bez zmian, więc `[HideOsk, SetInputRouting]`; `PageOsk` daje `SendPageOsk` tylko dla celu `web`.
- `WindowOskPort.cs`: parametr `isForeground` (po `windowOwner`), bramka `TargetAccepts(showId, hwnd)` w `Type` i `Delete` zamiast `TargetChanged`+`DropTargetChanged`: kolejność `IsUnusable` (jak dotąd, przed bramką), właściciel (`targetChanged`, `IsForeground` nie jest pytane), `GA_ROOT` (`targetNotForeground`, wyjątek delegata = odrzucenie); jedno `DropText` (klucze `showId`, `reason`) i `_targetLostShowId` (jedno `OskCloseRequested{TargetLost}` na `showId`; następne pokazanie ma inny `showId`, więc stan sam się zeruje, bez resetu w `OnShow`/`OnSetTarget`). Klik myszy i przytrzymanie „Usuń” idą przez `Perform`, więc tą samą bramką. Bez delegata port nie pyta (istniejące testy bez zmiany).
- `CompositionRoot.cs`: `isForeground: Win32ForegroundTarget.IsForeground` obok `windowOwner:`.
- Testy: `WindowOskPortTests` (8 nowych testów wierszy macierzy, `Rig` z `isForeground`, asercje posta w istniejących testach 10.9), `OrchestratorOskTests` (`targetLost` nad `native` i `moonlight`, nieaktualny `showId`, zamknięta OSK, pin stringu), `CoreMessageContractTests` (round-trip i schemat), `OrchestratorLoopTests` (wpis `oskClosed` `targetLost` bez klucza `action`), `ForegroundTextSinkNotepadTests` (prawdziwy `WindowOskPort` z prawdziwym `Win32ForegroundTarget` i `ForegroundTextSink` nad prawdziwym Notatnikiem: obce okno WPF na wierzchu, dwa OK: pole obce puste, Notatnik bez zmian, hook bez zdarzeń, brak `foregroundTextSent`, dwa `oskTextDropped targetNotForeground`, dokładnie jeden `OskCloseRequested{TargetLost}`; kontrola pozytywna w osobnym teście: Notatnik na wierzchu, `q` wpisane, brak posta).
- `tools/check-osk-netflix/foreground.ps1` i opis w `tools/check-osk-netflix.ps1`: F4 i F5 oczekują jednego `oskTextDropped targetNotForeground`, jednego `oskClosed reason=targetLost` bez pola `action` i zamkniętej OSK (zamiast `foregroundMismatch` i otwartej); F5 zamyka OSK przez `Close-FgOsk` tylko gdy dalej otwarta; `end` dopuszcza `oskTextDropped` wyłącznie jako `targetNotForeground` w liczbie zmierzonej w F4+F5 (`$script:FgMeasuredDrops`), `targetChanged` zostaje 0, lista dozwolonych `warn` dostaje `oskTextDropped targetNotForeground`; żaden krok ani przypadek N/A nie zniknął. Nowe pomocniki: `Get-FgDropCount`, `Get-FgTargetLostClosed`, `Get-FgActionCount`.
- Dokumenty: DW-250 `done` z `resolution` i `Update`; architektura AD-8, AD-9, AD-16: „do zbudowania” zamienione na „zbudowane [ticket 11.7]”, wpis `event` w `.memlog.md` architektury.
- Odchylenie od planu: test Orchestratora „aplikacja już nie `Foreground` → routing `shell`” pominięty: `CloseOskAfterExit` zamyka OSK w tym samym kroku, w którym aplikacja opuszcza `Foreground`, więc `targetLost` przy otwartej OSK nad aplikacją poza `Foreground` nie jest osiągalny (`RouteBeforeOsk` zostaje pokryty istniejącymi testami zamknięcia).
- Pliki `src/` zapisane w CRLF jak reszta kopii roboczej (test `OskWindowSourceTests` porównuje `\r\n`).

### Dev 11.7 #2 (2026-11-25, maszyna UM760: MEDIASTATION, F7BSI, EliteMini Series; powtórka po `## E2E checks`, próba 1, `fail` w F6)

**Przyczyna (zbadana, nie zgadnięta).** To błąd kontroli `tools/check-osk-netflix/foreground.ps1`, nie produktu; hipotezy E2E („`targetLost` zamyka OSK w F4” i „Notatnik bez fokusu przy `Ctrl+S`”) nie potwierdziły się. Ustalenia z logu aplikacji z biegów E2E (`%LOCALAPPDATA%\MediaStation\logs\mediastation-2026-11-25.jsonl`, 13:45 UTC nieudany bieg, 13:47 UTC bieg bazowy `7f78cda`), z własnych biegów powtórki (F6 `False` odtworzone) i z tymczasowego zrzutu okien procesu Notatnika (klasa, tytuł, okno na wierzchu, usunięty po badaniu):

- F5 szuka „drugiego okna Notatnika” jako pierwszego okna procesu Notatnika, które jest na wierzchu i nie jest oknem dokumentu. Pakietowy (WinUI) Notatnik ma wiele ukrytych okien najwyższego poziomu `Microsoft.UI.Content.PopupWindowSiteBridge` („Host okna podręcznego”), a po `Ctrl+Shift+S` jedno z nich na chwilę wchodzi na wierzch, zanim otworzy się prawdziwe okno `#32770 „Zapisz jako”` (w zrzucie: popup `1246960` po 0,2 s, dialog `2230036` po ~1 s; w logu E2E dwa kolejne `foregroundChanged owner=foreign`: `127665592`, potem `67764684`).
- Kontrola brała popup za `$dialog` i do niego słała `WM_CLOSE`. Prawdziwy dialog „Zapisz jako” zostawał otwarty (zrzut „po `WM_CLOSE`” i „przed `Ctrl+S`” w F6: `#32770 Zapisz jako vis=True`), więc `Ctrl+S` z F6 trafiał w modalny dialog i plik się nie zapisywał (`F6: the file holds the document: False`, 6 s czekania).
- Dlaczego dopiero teraz: w bazie F5 zaczynało się ~0,5-0,8 s później, bo przed nim `Close-FgOsk` (klawisz + `Start-Sleep 500`) zamykał jeszcze otwartą klawiaturę, a popup nie wyprzedzał wtedy dialogu. W 11.7 klawiatura zamyka się już w F4 (`targetLost`), więc F5 startuje od razu po powrocie Notatnika i wyścig wychodzi na jaw. Sprawdzone: ten sam bieg z `Start-Sleep 700` po `Ctrl+Shift+S` przechodzi (F6 `True`), bez niego pada (F6 `False`), a okno z `$dialog` w zrzucie jest wtedy popupem. Wyścig tkwił w kontroli od 10.10 (kod F5 bez zmian), 11.7 tylko zmieniła jego czas.
- Produkt: `oskClosed targetLost` i powrót routingu na `app` są poprawne (`[HideOsk, SetInputRouting]`, `inputRouting mode=app`, brak `oskWindowActivated`); nic z tego, co użytkownik widzi, się nie psuje, więc **AD-9 bez zmian** (2026-11-25 (auto), Dev #2: przyczyną jest wybór okna przez kontrolę, nie zamknięcie OSK przez port).

**Poprawka (tylko `tools/`, `src/` bez zmian).**
- `tools/MediaStation.Checks.psm1`: nowa `Test-PopupHostClass` (klasa `Microsoft.UI.Content.PopupWindowSiteBridge*`), wyeksportowana.
- `tools/check-osk-netflix/foreground.ps1`: F5 pomija okna tej klasy przy szukaniu drugiego okna (okno na wierzchu i nowe okna najwyższego poziomu); nowy pomocnik `Get-FgExtraWindows` (okna procesu poza dokumentem i popupami); po zamknięciu dialogu F5 czeka, aż nie zostanie żadne takie okno, a pozostałe zamyka `WM_CLOSE`; jeśli któreś zostaje, jest to `Problem` F5 (zamiast niejasnej porażki F6). Żaden krok ani przypadek N/A nie zniknął.
- `tools/check-checks-module.ps1`: przypadek `popup-host-class` (popup z sufiksem i bez: tak; `#32770`, `Notepad`, pusta nazwa, nazwa z cudzym prefiksem: nie) i wpis w liście przeniesionych funkcji i w opisie.
- Regresja: przypadek samotestu `popup-host-class` (PASS na 5.1 i 7) plus sam F5/F6 kontroli, który teraz łapie pozostawiony dialog jako własny `Problem` F5.

**Weryfikacja (UM760).** `tools/check-osk-netflix.ps1 -Target foreground` na HEAD z poprawką, dwa biegi pod rząd: F1-F4, F6 i `end` PASS (F6 `the file holds the document: True`, `notRunning True, window gone True, Notepad gone True`), F4 `oskTextDropped targetNotForeground` x1 i `oskClosed targetLost` x1 bez `action`, F5 N/A jak w 10.10 (`managed=false`), exit 0 oba razy (dowody `logs\osk-foreground-evidence-20261125-135837` i `-140027`). Pozostałe punkty niżej w `## Auto Run Result`.

## Plan Change Log

## Review Triage Log

### 2026-11-25 — Review pass
- verdicts: 27 findings — high 0, medium 3, low 17, false 7, maybe-false 0 (routes: 9 rows patch in 7 entries, 18 rows reject; the three `medium` rows share one root cause)
- findings:
  - Blind Hunter (10):
    - `[medium]` `[patch]` `isForeground` jest opcjonalny, a żaden test nie sprawdza, że `CompositionRoot` go przekazuje (też verification-gap) — realne: pominięcie argumentu wyłącza DW-250 w produkcie przy zielonych testach; poprawka: `Assert.Contains("isForeground: Win32ForegroundTarget.IsForeground", ...)` obok asercji `windowOwner:` w `CompositionRootStartupOrderTests`.
    - `[false]` `[reject]` `_targetLostShowId` nie jest zerowany przy zmianie celu w tym samym pokazaniu — `SetOskTarget` zmienia cel tylko z `none` na `web(appId)` (AD-8, 8.25), więc cel `foreground` nie dostaje nowego celu w tym samym `showId`; stan klucza `showId` zeruje się z następnym pokazaniem.
    - `[low]` `[reject]` wyjątek `isForeground` loguje się jako zwykłe `targetNotForeground` — wiersz macierzy z intencji wprost mówi „traktowane jak `targetNotForeground` (bezpieczny kierunek)”, a osobny powód to nowa wartość listy zamkniętej AD-9 poza zakresem ticketu; skutek mało prawdopodobny (delegat to `GetAncestor` bez wyjątków).
    - `[false]` `[reject]` `PortOnNotepad` na puli wątków może wykonać dwa `Ok` równolegle — `Enqueue`/`Drain` portu serializuje pracę przez `_scheduled`, więc `_targetLostShowId` nie jest ścigany (potwierdza lens verification-gap).
    - `[low]` `[reject]` `switch` w `OnOskCloseRequested` mapuje nieznany klucz na `Done` — to zachowanie sprzed zmiany (trójnik: wszystko poza `Back` było `Done`), a enum ma teraz trzy wartości, wszystkie obsłużone; nieznana wartość jest nieosiągalna.
    - `[low]` `[reject]` plan nieaktualny, brak dowodów weryfikacji — poprawka to edycja planu tej budowy, a `## Auto Run Result` jest zapisywany w Finalize.
    - `[low]` `[patch]` wpis `.memlog.md` mówi „bez zmiany treści decyzji”, a dopisał powód do listy porażek TextSink — poprawione brzmienie wpisu.
    - `[low]` `[reject]` DW-250 `done` z otwartymi punktami odbioru — format wpisu i `resolution` z planu (zadanie prescribuje `done` z listą otwartych dla odbioru); odbiór zbiorczy ma własne wpisy (DW-248).
    - `[low]` `[patch]` test `Web_none_and_a_foreground_without_a_handle…` ma słabe asercje dla `none` i `web` — dopisane: brak `oskTextDropped` w obu i brak wywołań sinków dla `none`.
    - `[low]` `[reject]` stałe powodów w połowie scentralizowane, dublowane atrapy — kosmetyka bez nazwanej szkody; atrapy w `App.Tests` istnieją, bo test linkuje `WindowOskPort` a nie `Core.Tests`.
  - Edge Case Hunter (8):
    - `[low]` `[reject]` chwilowa zmiana foreground zamyka OSK na stałe — to decyzja Winstona (AD-9: „zamyka już pierwsze odrzucenie, a nie powtórne”), intencja wyklucza łagodniejszą regułę.
    - `[false]` `[reject]` jedyne żądanie `TargetLost` może zginąć i `_targetLostShowId` zostaje — żądanie idzie `loop.Post` w procesie, Orchestrator zamyka bieżące pokazanie albo ignoruje nieaktualne, a każdy kolejny `showId` jest nowym kluczem.
    - `[low]` `[reject]` wyjątek `isForeground` jako `targetNotForeground` bez osobnego wpisu — jak w Blind Hunter 3.
    - `[low]` `[reject]` nieznany klucz jako `Done` — jak w Blind Hunter 5.
    - `[low]` `[patch]` komentarz `OskTrace.Action` nie mówi, że `targetLost` (prośba portu) nie ma `action` — dopisane.
    - `[low]` `[patch]` komentarz `OskCloseAction` bez zdania o `targetLost` i `textFocusLost` (zadanie planu) — dopisane.
    - `[false]` `[reject]` brak testu „aplikacja poza `Foreground` → routing `shell`” — nieosiągalne: `CloseOskAfterExit` zamyka OSK w tym samym kroku, w którym aplikacja opuszcza `Foreground`; odchylenie zapisane w Implementation Notes.
    - `[low]` `[patch]` AD-8 w „Ślad w logu” wymienia przypadki bez `action`, a nie `targetLost` — dopisane.
  - Verification Gap (2):
    - `[medium]` `[patch]` wiązanie `isForeground` w `CompositionRoot` bez testu — ten sam korzeń co pierwszy wiersz Blind Huntera, jedna poprawka.
    - `[low]` `[patch]` tekst `VERDICT PASS` w `foreground.ps1` nadal mówi `foregroundMismatch` — zmieniony na `targetLost`.
  - Intent Alignment (7, opisowe):
    - `[low]` `[reject]` test z Notatnikiem wysyła OK, nie klik myszy, a „OSK zamknięta” to tylko `Posted()` — klik i `Perform` pokrywa test jednostkowy z atrapami, a pełną ścieżkę od kliku do `oskClosed` ma F4 (E2E, `fp-e2e`), zgodnie z planem.
    - `[low]` `[reject]` brak testu łączącego port z Orchestratorem — połączenie to `loop.Post`, oba końce mają testy, a całość F4/F5 na żywo.
    - `[medium→patch]` wiązanie w `CompositionRoot` bez testu — ten sam korzeń co wyżej (Blind Hunter 1).
    - `[false]` `[reject]` typy TS poza diffem — generowane poza gitem, zweryfikowane `npm run contracts`, `typecheck`, `npm test` (0).
    - `[false]` `[reject]` routing poza `Foreground` — jak Edge Case 7.
    - `[low]` `[reject]` `targetChanged` tylko w testach jednostkowych — zapisane w planie i AD-9 („Nie wiadomo”).
    - `[false]` `[reject]` Plex i Moonlight bez dowodu, plik planu nieaktualny — best-effort i odbiór zbiorczy z intencji; plan zapisuje Finalize.

### 2026-11-25 — Review pass (Dev 11.7 #2, powtórka po porażce F6 E2E; diff od `baseline_revision` bez `_bmad-output`, cztery soczewki)
- verdicts: 29 findings — high 0, medium 0, low 21, false 8, maybe-false 0 (routes: 0 patch, 29 reject; 13 wierszy `carried` z przeglądu 1 powyżej)
- findings:
  - Blind Hunter (13):
    - `[false]` `[reject]` `carried` `PortOnNotepad` na puli wątków bez szeregowania — `Enqueue`/`Drain` portu serializuje pracę (`_scheduled`), jak w wierszu z przeglądu 1.
    - `[low]` `[reject]` test obcego okna polega na `Thread.Sleep(300)` i może przejść „pusto” — test czeka na dodatni sygnał (jeden `Posted()` `TargetLost`, dwa wpisy `oskTextDropped`), a nieobecność tekstu sprawdza po nim; zmiana na kolejkę sygnałów to większa przebudowa testu bez nazwanej szkody.
    - `[low]` `[reject]` `carried` pierwsze odrzucenie zamyka klawiaturę na stałe (chwilowa zmiana okna, wyjątek delegata) — decyzja Winstona AD-9 („zamyka już pierwsze odrzucenie”), intencja wyklucza łagodniejszą regułę.
    - `[low]` `[reject]` `carried` wyjątek `isForeground` logowany jak zwykłe `targetNotForeground` — wiersz macierzy intencji; osobny powód to nowa wartość listy zamkniętej AD-9.
    - `[low]` `[reject]` kolejne odrzucone znaki do `HideOsk` logują `warn` każdy — to wymóg macierzy (wiersz 3: „po jednym `warn` każdy”); okno do `HideOsk` to jedna rundka w procesie.
    - `[low]` `[reject]` `carried` `switch` w `OnOskCloseRequested` mapuje nieznany klucz na `Done` — zachowanie sprzed zmiany, wszystkie trzy wartości obsłużone.
    - `[low]` `[reject]` użytkownik nie widzi, czemu klawiatura zniknęła, a routing wraca na aplikację bez okna na wierzchu — AD-9 odrzuca osobny sygnał w panelu, a `[HideOsk, SetInputRouting(app)]` jest wymogiem intencji.
    - `[false]` `[reject]` `$script:FgMeasuredDrops` ustawiane tylko w F4 — przypisanie stoi zaraz po `Enter-Step F4`, przed gałęzią N/A; bieg kończący się przed F4 nie dociera do `end` (`Stop-NotApplicable`).
    - `[low]` `[reject]` przy nieudanym oczekiwaniu na odrzucenie padają dwa `Problem` za jedną przyczynę — kosmetyka wyniku, brak szkody.
    - `[low]` `[reject]` sprzątanie F5 zamyka `WM_CLOSE` każde dodatkowe okno procesu Notatnika bez sprawdzania klasy — to okna Notatnika uruchomionego przez kontrolę (kontrola kończy się kodem 2, gdy Notatnik już działa, więc nie ma kart osoby), a celem jest właśnie usunięcie pozostawionego dialogu przed `Ctrl+S`.
    - `[low]` `[reject]` `carried` asercja tekstu źródłowego zamiast zachowania dla wiązania `isForeground` — wzorzec repo dla `windowOwner:`; żywa kontrola F4/F5 i tak wykryje brak argumentu.
    - `[low]` `[reject]` drobne niespójności (`noSink` jako literał, kolejność stałych, powtórzona asercja, komentarze z historią „E2E attempt”) — kosmetyka; komentarze z numerem próby E2E to konwencja plików `tools/` (np. 10.9, próba 2).
    - `[false]` `[reject]` dokumenty i typy TS poza diffem — artefakty BMad są poza tym diffem z założenia, a typy generuje `npm run contracts` poza git (zweryfikowane w przeglądzie 1: `contracts`, `typecheck`, `npm test` 0, `web/` bez zmian).
  - Edge Case Hunter (5):
    - `[low]` `[reject]` `carried` chwilowa zmiana okna zamyka klawiaturę na pokazanie — decyzja Winstona, jak wyżej.
    - `[low]` `[reject]` przytrzymanie „Usuń” loguje `warn` przy każdym powtórzeniu do `HideOsk` — powtórzenie co kilkadziesiąt ms, rundka `OskCloseRequested`→`HideOsk` trwa milisekundy w procesie; wymóg macierzy to jeden `warn` na odrzucony znak.
    - `[low]` `[reject]` `carried` wyjątek delegata `isForeground` jako `targetNotForeground` — jak wyżej.
    - `[false]` `[reject]` `carried` zgubione żądanie `TargetLost` zostawia zatrzask — żądanie idzie `loop.Post` w procesie, a kolejne pokazanie ma nowy `showId`.
    - `[low]` `[reject]` `TargetLost` od innego nadawcy albo dla celu `web` zamknie `web` bez `SendPageOsk` — port nie wysyła go dla `web` (wiersz macierzy), panel nigdy go nie zwraca; brak nazwanego nadawcy, a straż to nowa gałąź bez szkody.
  - Verification Gap (4):
    - `[low]` `[reject]` wiązanie `isForeground` w `CompositionRoot` tylko asercją tekstu źródłowego — soczewka sama przyjmuje wzorzec repo (`windowOwner:`), a mocniejszy test wymaga szwu w `CompositionRoot`; żywe F4/F5 są weryfikacją prawdziwą. Wiersz z przeglądu 1 (brak jakiegokolwiek testu) został załatwiony asercją.
    - `[false]` `[reject]` `carried` `PortOnNotepad` na `ThreadPool` — jak w Blind Hunter 1.
    - `[false]` `[reject]` w teście kontrolnym `Show` i `Ok` mogą się wyprzedzić — kolejka portu zachowuje kolejność dostarczenia, a `Show` przed `Ok` w jednym wątku testu jest kolejkowane w tej kolejności.
    - `[low]` `[reject]` oba testy się pomijają bez pulpitu — to wzorzec `SkipWithoutDesktop`, a logikę gałęzi pokrywa `WindowOskPortTests`.
  - Intent Alignment (7, opisowe):
    - `[low]` `[reject]` `carried` test z Notatnikiem na powierzchni portu, nie całego łańcucha — łańcuch od kliku do `oskClosed` to F4 w E2E, jak w przeglądzie 1.
    - `[low]` `[reject]` `carried` testy Orchestratora startują od ręcznego `OskCloseRequested` — oba końce mają testy, połączenie to `loop.Post`.
    - `[false]` `[reject]` `carried` typy TS poza diffem — jak wyżej.
    - `[low]` `[reject]` F4/F5 nie mierzą już `foregroundMismatch` sinka — wyścig sinka po sprawdzeniu w porcie nie da się wywołać na żywo, a „kontrola nie traci przypadków” (krok i przypadek N/A zostają, oczekiwanie zmienia się razem z zachowaniem produktu, jak planowano).
    - `[low]` `[reject]` `carried` `targetChanged` tylko w testach jednostkowych — zapisane w planie i AD-9.
    - `[low]` `[reject]` `Test-PopupHostClass` i sprzątanie F5 poza tekstem intencji — to poprawka z briefu Dev #2 (przyczyna porażki F6), w `tools/`, zapisana w `### Dev 11.7 #2`.
    - `[false]` `[reject]` dokumenty z `references` poza diffem — diff z założenia bez `_bmad-output`; DW-250 i AD-8/9/16 były edytowane w Dev #1 (`built`).

## Design Notes

Port nie zna odpowiedzi Orchestratora, więc „pierwsze odrzucenie” to stan portu kluczowany `showId`, nie licznik w Orchestratorze: Orchestrator i tak ignoruje drugi `OskCloseRequested` jako `staleShowId`, ale wpis `oskIgnored` przy każdym znaku byłby szumem, a weryfikacja wymaga „drugi znak nie wysyła drugiego”. Znaki po odrzuceniu, zanim `HideOsk` dotrze, dalej są odrzucane i logowane (każdy to utrata, AD-9). Gałąź `targetChanged` nie wystąpi na żywo z Notatnikiem (żywe okno trzyma właściciela; AD-9 „Nie wiadomo”), więc pokrywają ją tylko testy jednostkowe; `targetNotForeground` jest żywa (F4, test z Notatnikiem). F5 (Zapisz jako) w E2E 10.10 był N/A (`managed=false`, Keyboard przechodzi do dialogu), więc może zostać N/A; wtedy gałąź „inne okno tego samego procesu” ma tylko testy jednostkowe.

## Verification

**Commands:**
- `dotnet test MediaStation.slnx` -- 0 błędów; nowe testy portu, Orchestratora, pętli, kontraktu i Notatnika przechodzą (Notatnik pomija się tylko bez pulpitu, `SkipWithoutDesktop`).
- W `web/`: `npm run contracts`, potem `npm run typecheck`, potem `npm test` -- każde z kodem 0; `npm ci` tylko gdy zmienił się `package-lock.json` (nie powinien).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1`, `... tools/check-run-entries.ps1`, `pwsh -NoProfile -File tools/check-checks-module.ps1`, `pwsh -NoProfile -File tools/check-run-entries.ps1` -- każde exit 0 (gałąź zmienia `tools/*.ps1`).
- Parser PowerShell 5.1 i 7 (`[System.Management.Automation.Language.Parser]::ParseFile`) na `tools/check-osk-netflix.ps1` i `tools/check-osk-netflix/foreground.ps1` -- 0 błędów składni.
- `git diff --stat 7f78cda42fd9b753884f86d9dcd4cd29c5ecd08b -- web/` -- puste (żadnego pliku w `web/` w git).

**E2E (fp-e2e stage):**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1 -Target foreground` (wzorzec istniejącej kontroli: kopia opublikowanej aplikacji w `%TEMP%`, kafelek `native` z Notatnikiem na pliku kontroli, `apps.json` przywracany w `finally`) -- exit 0; F4 z `oskTextDropped targetNotForeground` ×1, `oskClosed reason=targetLost` bez `action`, obce okno 0 znaków; F3/F3v/F3p bez `oskTextDropped`; F5 albo zmierzony tak samo, albo N/A z powodem; dowody w `logs\osk-foreground-evidence-<ts>`. Kod 2 tylko z zapisanym powodem N/A.
- Regresja celu `web`: `tools/check-osk-netflix.ps1` (domyślne `-Target web`) -- exit 0 albo N/A z powodem (`limit`, logowanie); cel `web` nie ma nowego sprawdzenia, więc wynik ma być jak na master.
- Best-effort: `tools/check-osk-netflix.ps1 -Target foreground -ForegroundApp moonlight` (UI klienta Moonlight, bez strumienia) -- exit 0, `oskTextDropped` 0; brak klienta = N/A z powodem.
- Nie wystąpią na żywo (zapisać jawnie w werdykcie): `targetChanged` (tylko testy jednostkowe), wyjątek `IsForeground`, okno logowania Plexa i okno strumienia Moonlighta (Plex niezainstalowany, host `alder` zwykle wyłączony) -- do zbiorczego odbioru na UM760 (DW-248).

## Auto Run Result

Status: ready-for-dev (plan, `Halt after planning.`), 2026-11-25, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Route `full` (pinned), risk `medium` (z wpisu; badanie go nie podniosło). Ticket z drzewa: `tickets.py find initiative-mediastation-mvp 11.7` (w worktree brak `core.active_initiative`, więc folder podany jawnie). Najważniejsze ustalenie badania: kroki F4 i F5 `tools/check-osk-netflix.ps1 -Target foreground` dziś wymagają `foregroundMismatch` i otwartej OSK, a `end` zera `oskTextDropped`; po zmianie port łapie obce okno pierwszy i zamyka OSK, więc kontrola zmienia oczekiwania bez utraty kroków (zadanie w planie). Plan przekracza 1600 tokenów (`oversized`).

### Dev 11.7 (2026-11-25, ran on UM760: MEDIASTATION, F7BSI, EliteMini Series)

Status: built. Trasa `full`, przegląd `thorough` (pinned): cztery soczewki (`blind-hunter`, `edge-case-hunter`, `verification-gap`, `intent-alignment`), jedna runda, bez pętli.

**Zbudowane.** Port OSK (`WindowOskPort`) przed każdym znakiem i „Usuń” celu `foreground(hwnd)` sprawdza właściciela uchwytu (`targetChanged`) i `GA_ROOT` okna na pierwszym planie (`targetNotForeground`, `Win32ForegroundTarget.IsForeground` wstrzyknięte jako `isForeground`). Odrzucenie to jeden `warn oskTextDropped {showId, reason}` i, pierwsze w pokazaniu, `OskCloseRequested{showId, TargetLost}`; Orchestrator zamyka OSK jak „Gotowe” (`[HideOsk, SetInputRouting]`, bez `SendPageOsk`, `oskClosed {reason: targetLost}` bez `action`). Klik myszy i przytrzymanie „Usuń” idą tą samą bramką (`Perform`). Sink bez zmian.

**Pliki.**
- `src/MediaStation.Core/Contracts/OskCommands.cs` — `OskCloseKey.TargetLost` na końcu.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs` — `OskReasons.TargetLost`, `switch` w `OnOskCloseRequested`, komentarze.
- `src/MediaStation.App/Platform/Window/WindowOskPort.cs` — `isForeground`, `TargetAccepts`, `_targetLostShowId`.
- `src/MediaStation.App/CompositionRoot.cs` — `isForeground: Win32ForegroundTarget.IsForeground`.
- `tests/MediaStation.Core.Tests/` — `WindowOskPortTests` (8 nowych, asercje posta w istniejących 10.9), `OrchestratorOskTests`, `OrchestratorLoopTests`, `CoreMessageContractTests`, `CompositionRootStartupOrderTests` (wiązanie `isForeground`).
- `tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs` — dwa testy z prawdziwym Notatnikiem i prawdziwym portem (obce okno na wierzchu; kontrola pozytywna).
- `tools/check-osk-netflix/foreground.ps1`, `tools/check-osk-netflix.ps1` — F4, F5 i `end` oczekują `targetNotForeground` ×1 i `oskClosed targetLost` bez `action`, żaden krok nie zniknął.
- `_bmad-output/.../deferred-work.md` (DW-250 `done`), `architecture-mediastation.md` i `.memlog.md` (AD-8, AD-9, AD-16: „zbudowane [ticket 11.7]”).

**Przegląd.** 27 wierszy: patch 9 wierszy w 7 wpisach (wiązanie `isForeground` w `CompositionRoot` pod testem źródła; asercje testu `web`/`none`/`noSink`; komentarze `OskTrace.Action` i `OskCloseAction`; zdanie o `targetLost` w AD-8; brzmienie wpisu `.memlog.md`; tekst `VERDICT PASS` kontroli), deferred 0, odrzucone 18 z uzasadnieniem w `## Review Triage Log` (m.in. łagodniejsza reguła zamykania: decyzja Winstona; osobny powód dla wyjątku `isForeground`: wiersz macierzy z intencji; nieosiągalny routing `shell`). Patch `high` 0, `medium` 1 (jedna przyczyna, trzy wiersze).

**Follow-up review recommended:** `false` (patched: high 0, medium 1).

**Weryfikacja (UM760, po poprawkach przeglądu).**
- `dotnet test MediaStation.slnx`: 4544 testów, 0 błędów, 1 pominięty (opt-in DW-301); nowe testy portu, Orchestratora, pętli, kontraktu i dwa z prawdziwym Notatnikiem przechodzą (nie pominięte).
- `web/`: `npm run contracts` 0, `npm run typecheck` 0, `npm test` 0 (52 pliki, 2015 testów); schemat `osk-close-requested` ma `targetLost`; `package-lock.json` bez zmian, więc bez `npm ci`; `git diff --stat 7f78cda… -- web/` puste.
- `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1`: exit 0 na Windows PowerShell 5.1 i pwsh 7; parser 5.1 i 7 na `check-osk-netflix.ps1` i `foreground.ps1`: 0 błędów.
- Nie uruchomiono: żywych kontroli (`check-osk-netflix.ps1 -Target foreground`, `-Target web`, `-ForegroundApp moonlight`): należą do etapu E2E (`fp-e2e`).

**Ryzyka resztkowe.** `targetChanged` na żywo nie wystąpi (tylko testy jednostkowe); F5 może zostać N/A (`managed=false`, jak w 10.10); Plex i okno strumienia Moonlighta do zbiorczego odbioru na UM760 (DW-248). Odchylenie od planu: brak testu Orchestratora „aplikacja poza `Foreground` → routing `shell`” (nieosiągalny przez `CloseOskAfterExit`).

### Dev 11.7 #2 (2026-11-25, ran on UM760: MEDIASTATION, F7BSI, EliteMini Series)

Status: built. Trasa `full`, przegląd `thorough` (pinned): cztery soczewki, jedna runda, bez pętli. Powód powtórki: `## E2E checks` próba 1, `fail` w F6.

**Przyczyna i poprawka.** Opisane w `### Dev 11.7 #2` pod `## Implementation Notes`. W skrócie: F5 kontroli brało za „drugie okno Notatnika” ukryty popup `Microsoft.UI.Content.PopupWindowSiteBridge`, który na chwilę wchodzi na wierzch przed prawdziwym oknem „Zapisz jako”; `WM_CLOSE` szło w popup, dialog zostawał otwarty i `Ctrl+S` z F6 trafiał w niego. Błąd był w kontroli od 10.10, a 11.7 tylko skróciła czas przed F5 (OSK zamyka się już w F4). Produkt i AD-9 bez zmian; `src/` bez zmian w tej powtórce.

**Pliki (Dev #2).**
- `tools/MediaStation.Checks.psm1` — `Test-PopupHostClass` (wyeksportowana).
- `tools/check-osk-netflix/foreground.ps1` — F5 pomija popupy przy szukaniu drugiego okna; `Get-FgExtraWindows`; po zamknięciu dialogu czekanie na brak okien poza dokumentem, pozostałe zamykane, a nieusunięte to `Problem` F5.
- `tools/check-checks-module.ps1` — przypadek `popup-host-class`, wpis na liście przeniesionych funkcji i w opisie.

**Przegląd.** 29 wierszy: patch 0, deferred 0, odrzucone 29 z uzasadnieniem w `## Review Triage Log` (high 0, medium 0, low 21, false 8; 13 wierszy `carried`). **Follow-up review recommended:** `false` (patched: high 0, medium 0).

**Weryfikacja (UM760, po poprawce).**
- `dotnet test MediaStation.slnx`: 4544 testów, 0 błędów, 1 pominięty (opt-in DW-301); w tym dwa testy z prawdziwym Notatnikiem (nie pominięte).
- `web/`: bez zmian względem `7f78cda` (`git diff --stat 7f78cda… -- web/` puste, kontrakty bez zmian w tej powtórce), więc `npm run contracts`/`typecheck`/`npm test` nie były uruchamiane ponownie (zielone w Dev #1: 0, 0, 0).
- `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1`: exit 0 na Windows PowerShell 5.1 i pwsh 7 (przypadek `popup-host-class` PASS na obu); parser 5.1 i 7 na `check-osk-netflix.ps1`, `foreground.ps1`, `MediaStation.Checks.psm1`, `check-checks-module.ps1`: 0 błędów.
- Żywa kontrola `tools/check-osk-netflix.ps1 -Target foreground` (HEAD d665851 plus ta poprawka, opublikowana aplikacja z E2E, bo `src/` bez zmian): odtworzenie porażki przed poprawką (F6 `False`, trzykrotnie, w tym ze zrzutem okien: `$dialog` = popup, dialog „Zapisz jako” otwarty), z poprawką dwa biegi pod rząd exit 0, F6 `True`, F4 `oskTextDropped targetNotForeground` x1 i `oskClosed targetLost` x1 bez `action`, F5 N/A (`managed=false`, jak w 10.10). To nie zastępuje etapu E2E: `-Target web` i `-ForegroundApp moonlight` nie były uruchamiane, a E2E na końcowym HEAD powtarza Ticket lead.

**Ryzyka resztkowe.** Bez zmian względem Dev #1 (`targetChanged` tylko w testach jednostkowych, F5 N/A, Plex i okno strumienia Moonlighta do zbiorczego odbioru UM760, DW-248). Kontrola F5 zależy od klasy popupu pakietowego Notatnika (`Microsoft.UI.Content.PopupWindowSiteBridge`): inna wersja Notatnika z innym hostem popupów dałaby ten sam wyścig, ale nowy `Problem` F5 (pozostawione okno) nazwie przyczynę zamiast porażki F6.

## E2E checks

Maszyna: UM760 (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), 2026-11-25 ok. 13:41-13:48. HEAD: `0fb7361749332230e51c0ad20cb158de232adbb1`. Publish Release z HEAD (`dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, exit 0). Żadnych zmian w `src/` ani `tools/check-*`.

| Scenariusz | Polecenie / działanie | Wynik | Dowód |
|---|---|---|---|
| Żywa ścieżka OSK nad Notatnikiem, F1-F4, `end` | `tools/check-osk-netflix.ps1 -Target foreground` (bieg 1 i powtórka) | pass dla F1-F4 i `end`, bieg jako całość exit 1 | F3 `foregroundTextSent` x6, F3v x16, F3p x20 (dokument 40 znaków), `textInsertDropped` x0, brak `oskTextDropped` w F3/F3v/F3p; F4: obce okno 0 znaków, `oskTextDropped targetNotForeground` x1, `oskClosed reason=targetLost` x1 bez `action`, `foregroundTextSent` x0, dokument bez zmian; `end`: `oskTextDropped` x1 (targetNotForeground, zmierzone w F4+F5: 1), `targetChanged` x0, `oskWindowActivated` x0; dowody `logs\osk-foreground-evidence-20261125-134146` i `-20261125-134351`, zrzuty `f4-foreign.png` |
| F5 (inne okno Notatnika, Zapisz jako) | to samo | not-applicable | klawiatura nie otwiera się nad drugim oknem (`foregroundGate managed=false`, AD-8), jak w 10.10; gałąź „inne okno tego samego procesu” tylko w testach jednostkowych |
| F6 (Ctrl+S zapisuje plik kontroli, Zamknij) | to samo | **fail** | patrz niżej |
| Regresja celu `web` | `check-osk-netflix.ps1` (domyślny `-Target web`) | not run | bieg zatrzymany po porażce F6 (decyzja Ticket leada po naprawie); do powtórzenia w następnej próbie |
| Moonlight UI (best-effort) | `-ForegroundApp moonlight` | not run | j.w. |
| `targetChanged`, wyjątek `IsForeground`, okno logowania Plexa, okno strumienia Moonlighta | — | nie wystąpiło na żywo | `targetChanged` x0 na żywo, tylko testy jednostkowe; Plex niezainstalowany, host `alder` nie sprawdzany; do zbiorczego odbioru UM760 (DW-248) |

### Porażka F6

- Oczekiwano: po F4/F5 `Ctrl+S` zapisuje dokument do pliku kontroli (`F6: the file holds the document: True`), kontrola exit 0 lub 2 tylko z N/A.
- Zaobserwowano (oba biegi, powtarzalnie): `F6: the file holds the document: False` / `PROBLEM: F6: Ctrl+S did not save the document to the file of the check`, `VERDICT FAIL (1 problems)`, exit 1. Reszta F6 przeszła (`notRunning True, window gone True, Notepad gone True`).
- Baza: ta sama kontrola ze starym skryptem na `7f78cda` (tymczasowy worktree, własny publish) dała `F6: the file holds the document: True`, `VERDICT PASS`, exit 0, z F5 N/A tak samo. Czyli regres wprowadzony przez 11.7, nie stan zastany.
- Przypuszczenie (do sprawdzenia przez build): różnica to zamknięcie OSK z `targetLost` w F4 zamiast pozostawienia jej otwartej do `Close-FgOsk` w F5/F6, albo zmiana kroków F4/F5 w `foreground.ps1` (np. po `targetLost` Notatnik nie ma fokusu przy `Ctrl+S` mimo `Wait-FgForeground`, albo fokus został w obcym oknie/oknie dialogowym). Przyczyny nie badano.

E2E verdict: fail
### Attempt 2

Maszyna: UM760 (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), 2026-11-25 15:09-15:17 (czas lokalny; logi w UTC 14:09-14:17). HEAD: `776a8e861f42cf0e48a90fcd30d8acf325618904`. Publish Release z tego HEAD (`dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, exit 0). Żadnych zmian w `src/` ani `tools/check-*`; drzewo czyste przed biegiem.

| Scenariusz | Polecenie / działanie | Wynik | Dowód |
|---|---|---|---|
| Żywa ścieżka OSK nad Notatnikiem, F1-F4, F6, `end` | `tools/check-osk-netflix.ps1 -Target foreground` | pass (exit 0, `VERDICT PASS`) | F3 `foregroundTextSent` x6, F3v x16, F3p x20 (dokument 40 znaków), `textInsertDropped` x0, brak `oskTextDropped` w F3/F3v/F3p (brak fałszywych zamknięć); F4: obce okno 0 znaków, `oskTextDropped targetNotForeground` x1, `oskClosed reason=targetLost` x1 bez `action`, `foregroundTextSent` x0; **F6 `the file holds the document: True`**, `notRunning True, window gone True, Notepad gone True`; `end`: `oskWindowActivated` x0, `inputInjectionShutdownTimedOut` x0, `oskTextDropped` x1 (targetNotForeground, zmierzone w F4+F5: 1), `targetChanged` x0; dowody `logs\osk-foreground-evidence-20261125-140940`, zrzut `f4-foreign.png` obejrzany: obce okno WPF puste, Notatnik bez zmian (40 znaków), OSK nie widać |
| F5 (inne okno Notatnika, Zapisz jako) | to samo | not-applicable | klawiatura nie otwiera się nad drugim oknem (`foregroundGate managed=false`, AD-8), jak w 10.10 i w próbie 1; F5 nie zostawił okna (F6 przeszedł, więc poprawka 776a8e8 działa); gałąź „inne okno tego samego procesu” tylko w testach jednostkowych |
| Regresja celu `web` | `tools/check-osk-netflix.ps1` (domyślny `-Target web`) | pass (exit 0, `VERDICT PASS`, bez N/A) | dowody `logs\osk-netflix-evidence-20261125-141134`; w logu `warn`: tylko `appIconMissing` x1 |
| Moonlight UI (best-effort) | `tools/check-osk-netflix.ps1 -Target foreground -ForegroundApp moonlight` | pass (exit 0, `VERDICT PASS`) | klient Moonlight (UI, bez strumienia): M3 5 z 5 punktów to okno klawiatury, M5 adres, litera polska i „Usuń” (`foregroundTextSent` x1 / x1), M7 klient zamknięty, lista hostów bez zmian; `end`: `oskWindowActivated` x0, `oskTextDropped` x0, `targetChanged` x0; dowody `logs\osk-foreground-evidence-20261125-141603` |
| Sondowanie hosta Moonlight `alder` (100.125.156.59) | ping i TCP 47989/47984/47990 o 15:09 i 15:16 | host odpowiada | ping OK; porty Sunshine otwarte o 15:16 (7 min po starcie; druga sonda ok. 10 min po pierwszej nie była potrzebna, bo kontrola na UI klienta przeszła bez stand-inów); strumień nie był uruchamiany (poza zakresem istniejących kontroli) |

Gałęzie, które nie wystąpiły na żywo (zapisane jawnie):
- `targetChanged` (właściciel uchwytu zmieniony): x0 na żywo, żywe okno trzyma właściciela (AD-9 „Nie wiadomo”); tylko testy jednostkowe.
- Wyjątek `Win32ForegroundTarget.IsForeground`: nie da się wywołać na żywo (`GetAncestor` bez wyjątków); tylko test jednostkowy.
- Okno logowania Plexa: Plex niezainstalowany na tej maszynie.
- Okno strumienia Moonlighta: host `alder` odpowiadał, ale istniejące kontrole nie uruchamiają strumienia (ruszenie go to sesja gry na prawdziwym hoście); do zbiorczego odbioru UM760.
- F5 na żywo (drugie okno Notatnika): N/A jak wyżej (`managed=false`).

Do zbiorczego odbioru użytkownika na UM760 (DW-248): okno logowania Plexa i okno strumienia Moonlighta jako cel `foreground`, po `targetLost` na żywo.

E2E verdict: pass