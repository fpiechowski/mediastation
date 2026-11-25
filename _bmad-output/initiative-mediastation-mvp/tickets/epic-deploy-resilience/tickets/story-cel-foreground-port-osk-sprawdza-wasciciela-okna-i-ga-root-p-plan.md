---
title: 'Cel foreground: port OSK sprawdza właściciela okna i GA_ROOT przed każdym znakiem, a pierwsze odrzucenie zamyka OSK z powodem targetLost (DW-250)'
type: 'feature'
ticket: 7
created: '2026-11-25'
status: 'ready-for-dev'
baseline_revision: '7f78cda42fd9b753884f86d9dcd4cd29c5ecd08b'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: ''
review_source: ''
lenses_ran: []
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
- [ ] `src/MediaStation.Core/Contracts/OskCommands.cs` -- dopisać `TargetLost` na końcu `OskCloseKey` z komentarzem (port OSK: cel `foreground` stracił okno, AD-9) -- nowa wartość kontraktu.
- [ ] `src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs` -- `OskReasons.TargetLost`; `OnOskCloseRequested` mapuje `TargetLost` → `CloseOsk(OskReasons.TargetLost, restoreRouting: true)` bez `action`; komentarze `OskCloseAction`/`OskTrace.Action` wymieniają `targetLost` obok `textFocusLost` -- AD-9 „Zamknięcie”.
- [ ] `src/MediaStation.App/Platform/Window/WindowOskPort.cs` -- delegat `isForeground`; w gałęzi `Foreground` `Type` i `Delete`: po `TargetChanged` sprawdzić `GA_ROOT` (wyjątek = obce), przy odrzuceniu log `oskTextDropped` z odpowiednim powodem i jedno `OskCloseRequested(showId, TargetLost)` na pokazanie (pole np. `_targetLostShowId` na wątku okna); stałe powodów `targetChanged`/`targetNotForeground` w jednym miejscu; doc komentarze klasy i parametru -- AD-9 „Sprawdzenie w porcie”.
- [ ] `src/MediaStation.App/CompositionRoot.cs` -- `isForeground: Win32ForegroundTarget.IsForeground` -- produkt używa sprawdzenia.
- [ ] `tests/MediaStation.Core.Tests/WindowOskPortTests.cs` -- `Rig` z opcjonalnym `isForeground`; testy wierszy macierzy portu (obce okno: brak wołań sinka, `warn` z kluczami `showId`,`reason`, dokładnie jeden post na pokazanie przy dwóch znakach i „Usuń”; zmiana właściciela też postuje raz i nie pyta `isForeground`; rzucający `isForeground`; nowe pokazanie postuje znów; cel na wierzchu bez posta; `web`, `none`, `noSink` bez posta i bez pytania delegata; klik myszy i przytrzymanie „Usuń” idą tą samą bramką); istniejące testy 10.9 dostają asercję posta.
- [ ] `tests/MediaStation.Core.Tests/CoreMessageContractTests.cs` -- `InlineData(OskCloseKey.TargetLost, "targetLost")`, schemat `osk-close-requested` z `["back","done","targetLost"]`.
- [ ] `tests/MediaStation.Core.Tests/OrchestratorOskTests.cs` -- `TargetLost` nad `native` i `moonlight` w `Foreground`: komendy dokładnie `[HideOsk(showId), SetInputRouting(App, typ, pointer)]`, bez `SendPageOsk`, trace `Closed`/`targetLost`/`Action` null; aplikacja już nie `Foreground` → routing `shell`; nieaktualny `showId` i zamknięta OSK → `Ignored staleShowId`; pin `"targetLost"`.
- [ ] `tests/MediaStation.Core.Tests/OrchestratorLoopTests.cs` -- wpis `oskClosed` z `reason: targetLost` bez klucza `action`.
- [ ] `tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs` (w tej klasie, bo `KeyHookProbe`, `SinkOnQueue` i `ForegroundHelper` są w niej prywatne) -- test z prawdziwym Notatnikiem: prawdziwy `WindowOskPort` (fałszywa powierzchnia i widoczność, prawdziwe `Win32ForegroundTarget.OwnerOf`/`IsForeground`, prawdziwy `ForegroundTextSink` na `SinkOnQueue`), `ShowOsk(foreground(notepad.Hwnd))`, potem obce okno WPF przejmuje pierwszy plan, OK na `q`: pole obcego okna puste, tekst Notatnika = baseline, hook bez zdarzeń z markerem, log ma `warn oskTextDropped targetNotForeground`, brak `foregroundTextSent`, `Posted` = `[OskCloseRequested(showId, TargetLost)]`; drugi OK nie dodaje posta. Kontrola pozytywna w tym samym teście albo osobnym: Notatnik na wierzchu, OK typuje `q`, brak posta (sprzątanie jak w istniejących testach).
- [ ] `tools/check-osk-netflix/foreground.ps1` i opis w `tools/check-osk-netflix.ps1` -- F4: zamiast `foregroundMismatch` wymagać w 4 s jednego `oskTextDropped` `targetNotForeground` i `oskClosed` `reason=targetLost` bez `action`, OSK zamknięta, obce okno 0 znaków, `foregroundTextSent` 0, dokument bez zmian; F5 (gdy mierzalny): to samo, a „klawiatura zostaje otwarta” zamienić na „zamknięta z `targetLost`”, zamknięcie przez `Close-FgOsk` tylko gdy dalej otwarta; `end`: `oskTextDropped` dozwolone tylko jako `targetNotForeground` w liczbie zmierzonej w F4+F5, `targetChanged` 0, lista dozwolonych `warn` dostaje `oskTextDropped targetNotForeground` (`foregroundMismatch` zostaje tolerowany, wyścig sinka); tytuły kroków; żaden krok ani przypadek N/A nie znika.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-250: `status: done 2026-11-25` z `resolution` (część 2 zbudowana w 11.7, część 1 przyjęta przez Winstona; otwarte dla odbioru: Plex/okno strumienia Moonlighta) i linia `Update ... Dev 11.7, ran on <maszyna>`.
- [ ] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- w AD-8 „Ślad w logu”, AD-9 „Cel `foreground` po zmianie okna” i AD-16 zamienić „do zbudowania” na „zbudowane [ticket 11.7, data]”, bez zmiany treści decyzji.

**Acceptance Criteria:**
- Given cel `foreground` nad Notatnikiem i obce okno na wierzchu po pokazaniu OSK, when pierwszy znak z D-pada albo kliku, then OSK znika, log aplikacji ma `warn oskTextDropped {reason: targetNotForeground}` i `info oskClosed {reason: targetLost}` bez `action`, obce okno ma 0 znaków, a dokument Notatnika się nie zmienia.
- Given OSK nad Notatnikiem na wierzchu, when znaki, wariant i „Usuń” (F3, F3v, F3p), then dokument ma dokładnie wpisany tekst, a log nie ma `oskTextDropped` ani `targetLost` (brak fałszywych zamknięć).
- Given gałąź `-Target foreground` kontroli, when uruchomiona po zmianie, then wszystkie kroki F1–F6 i `end` istnieją jak przed zmianą (żaden przypadek nie zniknął), a jej kod wyjścia 0 albo 2 tylko z powodem N/A zapisanym w dowodach.
- Given `dotnet test` na gałęzi, when przebieg, then 0 błędów, a schemat `web/contracts/schema/osk-close-requested.schema.json` po eksporcie ma `targetLost` w `OskCloseKey`.

## Implementation Notes

## Plan Change Log

## Review Triage Log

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

