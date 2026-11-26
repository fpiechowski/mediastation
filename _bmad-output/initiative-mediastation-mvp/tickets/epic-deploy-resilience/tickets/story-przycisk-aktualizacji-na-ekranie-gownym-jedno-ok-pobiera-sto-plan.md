---
title: 'Przycisk aktualizacji na ekranie głównym: jedno OK pobiera, stosuje wersję i kończy na ekranie głównym nowej wersji'
type: 'feature'
ticket: '14'
created: '2026-11-26'
status: 'built'
baseline_revision: '4e2e26c5378d9ad037651dd15588656e04b37bc0'
route: 'full'
route_source: 'pinned'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad/custom/languages.toml'
warnings: ['oversized']
deferred:
  - summary: >-
      Odrzucone `ApplyUpdate` pokazuje na Home ten sam komunikat co nieudane pobranie, a kolejne OK pobiera paczkę od nowa.
    evidence: |-
      `OnUpdateCommandFailed` daje `failed` dla porażki pobrania i apply, a EXPERIENCE.md ma jeden tekst błędu („Nie udało się pobrać aktualizacji…”). Rozróżnienie wymaga nowego tekstu i pola snapshotu, czego intent-contract (Never) zabrania. W produkcji supervisor jest zawsze, więc odrzucenie wymaga zepsutej instalacji. Wpis DW-332.
    location: >-
      web/shell/src/updateButton.ts, src/MediaStation.Core/Orchestrator/Orchestrator.Update.cs
    severity: low
---

<intent-contract>

## Intent

**Problem:** Done when 7 epiki (AD-17) nie ma drogi dla użytkownika. Snapshot niesie `update`, a Core przyjmuje Intent `InstallUpdate` (11.13), ale Shell nie pokazuje przycisku. Po `UpdateStaged` Orchestrator nie wysyła `ApplyUpdate`, więc faza `applying` nie ma wyjścia i nowa wersja nigdy nie startuje.

**Approach:** Orchestrator wysyła `ApplyUpdate(path)` w ramieniu `UpdateStaged`, a porażka tej komendy daje `failed`. Shell rysuje przycisk w nagłówku Home tylko przy `update.available`. Model fokusu dostaje strefę `update`: przycisk osiąga się Górą z rzędu zakładek, a OK wysyła `installUpdate`. `tools/check-update.ps1` przechodzi tę drogę na żywo: przebieg A pod supervisorem, z klawiszami przez `InputHub` i z handoffem do N+1.

## Boundaries & Constraints

**Always:**
- Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series), ustalona komendą z AGENTS.md 2026-11-26 w etapie plan. Każdy etap ustala ją ponownie i zapisuje w planie. Wpis 14 ma `hitl = false` (bez zmiany).
- Fokus nigdy nie ląduje na przycisku sam. Pojawienie się przycisku, zmiana fazy i nowy snapshot nie zmieniają strefy fokusu. Tylko akcja Góra z rzędu zakładek przenosi fokus na przycisk (EXPERIENCE.md, Model fokusu).
- Przycisk to jedyny fokusowalny element nagłówka. Dół → rząd zakładek (aktywna zakładka). Lewo, Prawo, Back i Home nic nie robią. OK `press` w `idle` i `failed` daje Intent `installUpdate` z payloadem `{}`. W `downloading` i `applying` OK jest ignorowane. `long` nic nie robi.
- Gdy `update.available` spada na `false`, a fokus jest na przycisku, fokus przechodzi na rząd zakładek. `focusRequest` z nowym `seq` działa jak dziś (kafelek), więc start N+1 ma fokus jak przy zimnym starcie.
- Wygląd i teksty dokładnie wg DESIGN.md (`update-button`, `update-button-*`, `update-status`, tabela stanów) i EXPERIENCE.md (Voice and Tone): `idle` `download` „Zaktualizuj”; `downloading` `progress_activity` „Pobieram aktualizację…”; `applying` `progress_activity` „Uruchamiam nową wersję…”; `failed` `error` „Zaktualizuj”. Linia statusu: „Nowa wersja <wersja>” (`idle`, `downloading`, `applying`) albo „Nie udało się pobrać aktualizacji. Wciśnij OK, żeby spróbować jeszcze raz.” (`failed`). `<wersja>` to `update.version` (semver bez „v”). Ikony statyczne, bez koloru błędu.
- Nagłówek Home należy do epic-home-screen. Ta zmiana wypełnia tylko istniejący `header__update-slot` i dokłada linię statusu. Bez przycisku nagłówek wygląda jak dotąd.
- Element przycisku nie jest `<button>` ani elementem z `tabindex`: fokus jest w reduktorze, a fokus DOM nie może trafić na przycisk.
- Zła suma sha256: stan `failed`, brak katalogu N+1, N pracuje dalej (decyzja z briefu ticketu).
- Orchestrator: w `downloading` z wersją pobrania `UpdateStaged` daje `applying` i jedną komendę `ApplyUpdate(NextCmdId(), staged.Path)`. `CommandFailed` tej komendy w `applying` daje `failed` (oferta zostaje, OK ponawia pobranie). `CommandCompleted` tej komendy nic nie zmienia (proces kończy się kodem 15).
- Typy TS tylko z generatora (`npm run contracts`). Teksty w kodzie, komentarzach, logach i `docs/` po angielsku, plan po polsku. Teksty UI po polsku, w miejscu komponentu (konwencja `focus.ts`, `Placeholder.tsx`).
- `tools/*.ps1` działa w Windows PowerShell 5.1 i pwsh 7. Nowe funkcje kontroli nie mają nazw z listy `$moved` (`tools/check-checks-module.ps1:91`). Nowe testy z plikami mają własny katalog tymczasowy.
- Bezpieczeństwo maszyny (kontrola i każdy etap): nigdy `%LOCALAPPDATA%\Programs\MediaStation`; tylko własne zadanie `MediaStation-Check-<unikat>` (handoff przepina tylko je); zabijać tylko procesy pod `<tmp>`; bez zapisu `config/` użytkownika; bez certyfikatów i polityk; GitHub tylko `GET` publicznego `releases/latest`.

**Never:**
- Komunikat po rollbacku na Home (snapshot nie ma pola, EXPERIENCE.md mówi „Do dopisania w AD-17”): DW-331.
- Zmiana układu nagłówka, pasm, zakładek albo kafelków; zmiana `Updater.cs`, `ApplyUpdateExecutor.cs` i handoffu supervisora; nowy `ErrorCode`, nowe pole snapshotu, nowa wiadomość Shell → Core.
- Wysłanie `installUpdate` w kontroli przez CDP (droga na żywo to klawisz przez `InputHub`).
- Start kontroli przez `Start-ScheduledTask` (zadanie nie przekazuje `MEDIASTATION_UPDATE_API`, AD-17 „Odrzucone”).
- Push, tagi, GitHub Release; zmiana `MediaStation.Checks.psm1`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Bez oferty | `update {false, null, idle}` | brak przycisku i linii statusu; nagłówek jak dziś | Góra z zakładek nic nie robi |
| Oferta | `{true, "1.4.0", idle}`, fokus na kafelku | przycisk `download` „Zaktualizuj”, linia „Nowa wersja 1.4.0”; fokus zostaje na kafelku | — |
| Dojście | strefa `tabs`, oferta | Góra → strefa `update`, przycisk z `focus-pill` | bez oferty: stan bez zmian |
| Wyjście | strefa `update` | Dół → `tabs` (aktywna zakładka); Lewo, Prawo, Back, Home: stan bez zmian, bez Intentu | — |
| OK | strefa `update`, faza `idle` albo `failed`, `press` | Intent `{type: installUpdate}` | `downloading`, `applying`, `long`: bez Intentu |
| Oferta znika | strefa `update`, snapshot z `available: false` | strefa `tabs` | — |
| OSK shella | `shellOsk: true` | przycisk bez wyglądu fokusu (jak kafelki) | — |
| Faza | `downloading` / `applying` / `failed` | ikona, etykieta i linia z tabeli DESIGN.md | — |
| Staged | `downloading` wersji v, `UpdateStaged{v, path}` | `applying` i `ApplyUpdate{cmdId, path}` | inna wersja albo faza: bez zmian, bez komendy |
| Apply pada | `applying`, `CommandFailed` tej komendy | `failed`, oferta zostaje, `updateState` z `detail: updateApplyRejected` | inny `cmdId`: bez zmian |
| Ponowienie | `failed` po porażce apply, `InstallUpdate` | `downloading` i nowy `DownloadUpdate` | — |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Orchestrator/Orchestrator.Update.cs` -- `OnUpdateStaged` (l.105-114) dostaje komendę `ApplyUpdate(NextCmdId(), staged.Path)` i zapisuje `_applyCmdId`; `OnDownloadFailed` (l.117-126) obsługuje też `_applyCmdId` w `applying` (nazwa np. `OnUpdateCommandFailed`); popraw doc-komentarze o „ticket 11.14” (l.25, l.102). `OnApplyVersionRequested` (l.27) bez zmian.
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs:191-192` -- pola `_update`, `_downloadCmdId`; dopisz `_applyCmdId`. `Orchestrator.Failures.cs:18-23` -- woła ramię porażki aktualizacji.
- `src/MediaStation.App/Supervise/ApplyUpdateExecutor.cs` -- tylko do odczytu: odrzuca bez supervisora (`notSupervised`) i bez `taskName`, pisze `staging\handoff-<pid>.json`, loguje `applyUpdate {cmdId, version}`, kończy kodem 15. `src/MediaStation.App/CompositionRoot.cs:444-482` -- wpięcie `Updater` i wykonawcy, bez zmian.
- `tests/MediaStation.Core.Tests/OrchestratorUpdateTests.cs` -- istniejące testy przejść; `Staged_in_downloading_goes_to_applying...` (l.146) oczekuje dziś pustej listy komend: popraw na `ApplyUpdate`. Wzór `UpdateTrace` w l.160.
- `web/shell/src/focus.ts` -- `FocusState.zone` (l.22-38) dostaje `'update'`; `applyAction(state, apps, action)` (l.129-171) dostaje czwarty parametr `update` (domyślnie stała „brak oferty”); Góra w `tabs` (l.308-311), Dół (l.312-316), OK; `applySnapshot` (l.107-109) przenosi `update` → `tabs` przy `available: false`; `FocusIntent` (l.112-115) staje się unią z `{ type: 'installUpdate' }`.
- `web/shell/src/App.tsx:16-33` -- `updateRef` obok `appsRef`; wysyłka Intentu wg typu (dziś l.29 zawsze `{ appId }`); `update` i fokus przycisku do `Placeholder` (l.42).
- `web/shell/src/bridge.ts:118-129` -- `IntentPayloads` dostaje `installUpdate: InstallUpdate` (typ z `web/contracts/generated/install-update.ts` po `npm run contracts`). `isSnapshot` (l.66-90) bez zmian.
- `web/shell/src/Placeholder.tsx:25-72` -- `<Header />` (l.38) dostaje `update` i `focused` (`!shellOsk && focus.zone === 'update'`). `web/shell/src/Header.tsx:38-56` -- przycisk w `header__update-slot` (l.51-54) i linia `update-status`; doc-komentarz l.33-36 („bez fokusu”) do poprawy.
- `web/shell/src/tokens.css` -- `.header__update-slot` (l.221-227), `.clock` (l.229), wzór pigułki `.appmenu__item` (l.550-561) i `focus-pill` `.appmenu__item--focus` / `.tab--focused` (l.568-571, l.263), `.material-symbols` (l.294). `web/shell/src/tokens.test.ts` -- tabela par token ↔ CSS: nowa zmienna CSS z tokenem = nowa para.
- Testy web: `focus.test.ts` (helpery l.31-63; l.185 przypina dziś „Góra w tabs nic nie robi”: zmień na przypadek bez oferty), `Header.test.tsx:16-19` (przypina brak `<button` i tekstu „focus”: zachowaj dla braku oferty), `Placeholder.test.tsx:55-83`, `bridge.test.ts`. Vitest w środowisku `node`, `renderToStaticMarkup`, bez @testing-library.
- `_bmad-output/initiative-mediastation-mvp/ux-mediastation/mockups/key-home-update.html` -- ilustracja przycisku i linii statusu (tylko odczyt).
- `tools/check-update.ps1` -- `Start-CheckedApp` (l.570-584: env `MEDIASTATION_UPDATE_API` i `WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS` wokół `Start-Process`), `Invoke-Run` (l.610-628), `Close-CheckedApp` (l.586-595), `Get-ShellPage` / `Invoke-ShellEvaluate` (l.526-561, CDP `Runtime.evaluate`), `Send-InstallUpdate` (l.563-566), `Get-UpdateRunProblems` (l.105-209, dozwolone poziomy l.202-207), `Get-UpdateRequestProblems` (l.223), `Get-InstallTreeProblems` (l.238), przebiegi A (l.712-727), B (l.730-745), C (l.748-758), R, S, D, G, `finally` Z (l.832-857), `-SelfTest` (l.288-416, liczby wycinków l.309). Fixture `tools/fixtures/check-update.fixture.jsonl` (A=7000, B=7100, C=7200, R=7300, D=7400).
- `tools/check-supervise.ps1` -- wzory do skopiowania pod nowymi nazwami: `Close-ShellWindow` (l.1608), `Wait-SupervisorEnded` (l.1617), część supervisora z `Get-HandoffOldRunProblems` (l.747-806), `Get-NewSupervisorProblems` (l.842), start pod supervisorem z env (przebieg X, l.2501-2505). Pliku nie zmieniaj.
- `tools/MediaStation.Checks.psm1` -- tylko re-use: `Find-SupervisorPair -Folder` (l.849), `Get-TaskFacts` / `Get-TaskProblems` (l.871, l.892), `Send-ShellTileKey -App -Vk` (l.702: `Set-Front` + `keybd_event`; Enter 0x0D → `ok`, Góra 0x26 → `up`, Dół 0x28 → `down` z `config\input.json`), `Save-Evidence -Shot` (l.212: `CopyFromScreen` całego ekranu), `Stop-ProcessesUnder`, `Get-RunEntries`, `Wait-For`.
- `src/MediaStation.App/Supervise/SuperviseMode.cs:60-69`, `SupervisorHandoffPlatform.cs:87-101` -- `UseShellExecute=false`: env z `Start-Process` dociera do dziecka N, nowego supervisora i dziecka N+1 (te same `MEDIASTATION_UPDATE_API` i port CDP).
- `docs/release.md` -- sekcja „The Updater” (11.13): dopisz przycisk, jedno OK i `ApplyUpdate`.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md:791` (AD-17, zdanie „`UpdateStaged` dołoży to samo ramię ticket 14”) i `architecture-mediastation/.memlog.md` -- znacznik budowy wg reguły „Zmiana AD w budowie” (wykonanie zapisanego kierunku).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- ostatni numer DW-330; wolne od DW-331.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Update.cs`, `Orchestrator.cs`, `Orchestrator.Failures.cs` -- `ApplyUpdate` w ramieniu `UpdateStaged`, `_applyCmdId`, porażka apply → `failed` (wiersze „Staged”, „Apply pada”, „Ponowienie” matrycy) -- AD-17: po `UpdateStaged` Orchestrator wysyła `ApplyUpdate`.
- [x] `tests/MediaStation.Core.Tests/OrchestratorUpdateTests.cs` -- `InstallUpdate` → `DownloadUpdate` → `UpdateStaged` → dokładnie jedna `ApplyUpdate` ze ścieżką ze `UpdateStaged`; `CommandFailed{UpdateApplyRejected}` tego `cmdId` → `failed` bez drugiej `ApplyUpdate`; `CommandFailed` pobrania → `failed` bez `ApplyUpdate`; obcy `cmdId` i `CommandCompleted` → bez zmian; ponowienie z `failed` po porażce apply; `UpdateTrace` każdego przejścia -- macierz w testach.
- [x] `web/shell/src/updateButton.ts` (nowy) + `updateButton.test.ts` -- czysta funkcja `updateButtonView(update)` → `null` albo `{ icon, label, status }` wg tabeli DESIGN.md; test każdej fazy i `available: false` -- teksty w jednym miejscu.
- [x] `web/shell/src/focus.ts`, `focus.test.ts` -- strefa `update` i reguły z Always i matrycy; testy: oferta nie przenosi fokusu (żaden snapshot, także z `focusRequest` bez nowego `seq`), Góra z `tabs` z ofertą i bez, Dół, Lewo/Prawo/Back/Home, OK w każdej fazie i `long`, zniknięcie oferty przy fokusie na przycisku, nowy `focusRequest` przy fokusie na przycisku -- model fokusu epic-home-screen z jednym nowym celem.
- [x] `web/shell/src/bridge.ts`, `App.tsx`, `bridge.test.ts` -- `installUpdate` w `IntentPayloads`, wysyłka `{}`; test: `sendIntent('installUpdate', {})` daje kopertę `{v: 1, type: 'installUpdate', payload: {}}` -- Intent do Core.
- [x] `web/shell/src/Header.tsx`, `Placeholder.tsx`, `Header.test.tsx`, `Placeholder.test.tsx` -- przycisk (`update-button`, `update-button--<faza>`, `update-button--focused`, ikona `material-symbols`) i linia `update-status` tylko przy ofercie; testy markupu: brak oferty → markup nagłówka bez przycisku i linii (dotychczasowe asercje zostają), oferta → przycisk bez `--focused` i z jednym `tile--focused`, strefa `update` → `--focused`, `failed` → ikona `error` i tekst błędu, `shellOsk` → bez `--focused` -- widok z `verify`.
- [x] `web/shell/src/tokens.css`, `tokens.test.ts` -- style `update-button` (48 px, padding 0 24px 0 20px, `rounded.full`, `surface-2`, `text`, `typography.button`, ikona 24 px, odstęp 10 px, `spacing.5` do zegara), `focus-pill` dla `--focused`, `update-status` (`typography.body`, `text-2`, top 116 px, do prawej na `spacing.gutter`, jedna linia); pary tokenów dla nowych zmiennych -- DESIGN.md.
- [x] `tools/check-update.ps1` -- przebiegi A, B, C wg Design Notes „Kontrola”, nowe czyste funkcje oceny, help (lista przebiegów, gałęzie bez żywego przebiegu), `-SelfTest` z nowymi przypadkami; usuń `Send-InstallUpdate`, gdy nic go nie woła -- kontrola z `verify`, bez nowej kontroli.
- [x] `tools/fixtures/check-update.fixture.jsonl` -- przebieg A pod supervisorem (pidy S 7000, dziecko N 7001, S' 7002, dziecko N+1 7003), B z ponowieniem, wyniki sondy widoku (Design Notes) -- dane self-testu.
- [x] `docs/release.md` -- sekcja „The Updater”: przycisk tylko przy ofercie, Góra z zakładek i OK, `ApplyUpdate` po `UpdateStaged`, porażka apply = `failed`, przebiegi A–C kontroli -- dokumentacja po angielsku.
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`, `.memlog.md` -- AD-17 l.791: zdanie „`UpdateStaged` dołoży to samo ramię ticket 14” zastąpione znacznikiem `[zbudowane, ticket 11.14, 2026-MM-DD (auto)]` (data dnia etapu dev) z opisem ramienia (`ApplyUpdate{cmdId, path}` po `UpdateStaged`, porażka → `failed`); wpis `event` w `.memlog.md`; osobny commit `docs` z `[ticket 11.14]` -- reguła „Zmiana AD w budowie”.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-331 (`owner: architecture`, severity low): snapshot nie niesie informacji o rollbacku (`update.rolledBack{version}`), więc komunikatu „Nowa wersja <wersja> nie wystartowała, działa poprzednia.” z EXPERIENCE.md nie ma na Home (EXPERIENCE.md, Handoff: „Do dopisania w AD-17”).

**Acceptance Criteria:**
- Given wersja N zainstalowana z `-DataRoot <tmp>\data` i zadaniem kontroli, serwer kontroli z N+1 i para supervisor–dziecko N startowana `Start-Process … --supervise`, when na Home pojawia się przycisk, then sonda widoku pokazuje przycisk „Zaktualizuj” z linią „Nowa wersja <N+1>” bez `update-button--focused` i z jednym `tile--focused`, a zrzut ekranu shella z przyciskiem jest w dowodach i w planie.
- Given ten sam przebieg, when kontrola wysyła klawisze Góra, Góra i Enter do shella na pierwszym planie (Actions z `InputHub`), then dziecko N loguje `updateState` z przyczyną `InstallUpdate`, potem `UpdateStaged`, `applyUpdate {version: N+1}` i `stop {exitCode: 15}`; supervisor loguje `superviseHandoff {fromVersion: N, toVersion: N+1, rollbackTo: N}`; zadanie kontroli wskazuje `<root>\<N+1>\MediaStation.exe --supervise`; nowe dziecko ma wpis `start` z `version` N+1, `readySignaled`, snapshot z `update.available: false`, a sonda widoku nie widzi przycisku.
- Given serwer z `.sha256` o złym hashu i uruchomiona N, when kontrola dochodzi do przycisku i wciska OK, then snapshot ma `phase: failed`, sonda widoku pokazuje ikonę `error` i „Nie udało się pobrać aktualizacji. Wciśnij OK, żeby spróbować jeszcze raz.”, brak `<root>\<N+1>\` i `.partial-*`, a drugi OK daje ponowne `downloading` i znów `failed`, przy żywym procesie N.
- Given serwer z wersją N, when N pracuje na Home, then snapshot ma `available: false`, a sonda widoku nie widzi przycisku ani linii statusu.

## Implementation Notes

- 2026-11-26, Dev 11.14, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series; polecenie z AGENTS.md). `baseline_revision` z etapu plan zostaje (`4e2e26c`, master z 11.1–11.13).
- **Orchestrator** (`Orchestrator.Update.cs`, `Orchestrator.cs`, `Orchestrator.Failures.cs`): `OnUpdateStaged` wysyła `ApplyUpdate(NextCmdId(), staged.Path)` i zapisuje `_applyCmdId`; `OnDownloadFailed` stało się `OnUpdateCommandFailed` (w `downloading` liczy `_downloadCmdId`, w `applying` `_applyCmdId`, oba zerowane przy porażce); `OnInstallUpdate` zeruje `_applyCmdId`. `CommandCompleted` apply nie ma ramienia (bez zmian). Doc-komentarze o „ticket 11.14” poprawione. Zmiany w `Updater.cs`, `ApplyUpdateExecutor.cs` i supervisorze: brak.
- **Testy Core** (`OrchestratorUpdateTests.cs`): poprawiony test `Staged_in_downloading…` (jedna `ApplyUpdate` ze ścieżką z `UpdateStaged`, obca wersja i faza bez komendy), cztery nowe (drugi `UpdateStaged` bez drugiej komendy; `CommandFailed{UpdateApplyRejected}` → `failed` z `detail: updateApplyRejected`, obcy i spóźniony `cmdId` bez zmian, ponowienie daje nowy `DownloadUpdate`; `CommandCompleted` apply bez zmian i porażka pobrania bez `ApplyUpdate`; spóźniona porażka po `failed`).
- **Shell, model fokusu** (`focus.ts`): strefa `update`; `applyAction` ma czwarty parametr `update` (domyślnie `NO_UPDATE` z `updateButton.ts`); Góra z `tabs` przy ofercie → `update`, bez oferty bez zmian; w `update` Dół → `tabs`, OK `press` w `idle`/`failed` → `{type: 'installUpdate'}`, reszta bez zmian; `reconcileUpdate` w `applySnapshot` przenosi `update` → `tabs` przy `available: false`. Oferta, faza i snapshot nie ruszają strefy (testy). `FocusIntent` jest unią.
- **Shell, widok**: `updateButton.ts` (czysta funkcja `updateButtonView` i teksty z DESIGN.md), `Header.tsx` (przycisk jako `<span class="update-button …">` w `header__update-slot`, nie `<button>`; linia `<p class="update-status">` pod nim), `Placeholder.tsx` (`update`, `focused = !shellOsk && zone === 'update'`), `App.tsx` (`updateRef`, wysyłka `installUpdate` z `{}`), `bridge.ts` (`installUpdate: InstallUpdate`), `tokens.css` i `tokens.test.ts` (zmienne `--button-*`, `--update-button-*`, `--update-status-top` z parą w teście tokenów).
- **Kontrola** `tools/check-update.ps1`: przebieg A pod supervisorem (`Start-Process … --supervise`, zadanie kontroli zarejestrowane i nieuruchamiane), klawisze Góra, Góra, Enter przez `Send-ShellTileKey` (InputHub), sonda widoku przez CDP (`Get-ShellView`, tylko odczyt DOM), zrzuty `A-offer`, `A-focused`, `A-after`, `B-failed`, `C-no-button`; B z klawiszami i ponowieniem (dwa cykle); C z sondą `hidden`. Nowe czyste funkcje: `Split-UpdateSupervisorRuns`, `Get-OneOkRunProblems`, `Get-ShellViewProblems`, `Get-FailedUpdateStatus`; `Get-UpdateRunProblems` dla B ma dwa cykle, `Get-UpdateRequestProblems` dostaje `-Next` (User-Agent dziecka N+1). Usunięte: `Send-InstallUpdate`. Fixture przepisany (A: pidy 7000/7001/7002/7003, B z ponowieniem). `-SelfTest`: 83 przypadki w 5.1 i pwsh 7.
- **Dokumentacja**: `docs/release.md` (sekcja „The Updater”), AD-17 w architekturze (znacznik „zbudowane, ticket 11.14”) i wpis w `.memlog.md`, DW-331 w `deferred-work.md`.
- **Decyzje (auto), 2026-11-26:** (1) element przycisku to `<span>`, nie `<div>` ani `<button>` (poprawny zagnieżdżony HTML w `header__update-slot`, fokus tylko w reduktorze). (2) Linia statusu jest dzieckiem `<header>` z `position: absolute` (`top: calc(116px − bar-top)`), więc pas nagłówka i inne pasma się nie przesuwają. (3) `Get-FailedUpdateStatus` składa polski tekst z `[regex]::Unescape`, żeby Windows PowerShell 5.1 czytał plik tak samo jak pwsh (plik jest ASCII).
- **Weryfikacja (UM760, 2026-11-26):** `dotnet test` (całość): 5260 testów, 1 porażka `SingleInstanceTests.An_abandoned_mutex_is_taken_with_a_warning` (`SingleInstanceTests.cs:77`, `Assert.True(taken)`), poza listą testów pulpitowych; gałąź nie dotyka `SingleInstance` ani `MediaStation.App`. Ten test przeszedł 3 razy osobno i cały `MediaStation.App.Tests` (301 testów) 2 razy bez porażki, więc to rozbieg przy równoległym obciążeniu, nie skutek zmiany; zapisane do dalszych powtórzeń przez Ticket leada (3 pełne przebiegi przed scaleniem). `ForegroundTextSinkNotepadTests` i `OskWindowCornerHoverTests` nie padły. W `web/`: `npm ci`, `npm run contracts`, `npm run typecheck`, `npm test` (53 pliki, 2061 testów) exit 0; `install-update.ts` powstał w `web/contracts/generated`. `check-update.ps1 -SelfTest` w 5.1 i pwsh 7: SELFTEST PASS, 83 przypadki. `check-checks-module.ps1` i `check-run-entries.ps1` w 5.1 i pwsh 7: exit 0. Żywa kontrola `check-update.ps1` należy do etapu E2E.

## Plan Change Log

## Review Triage Log

### 2026-11-26 — Review pass
- verdicts: 23 findings — high 0, medium 2, low 18, false 3, maybe-false 0
- findings:
  - `[low]` `[reject]` Blind 1: splitter `Split-UpdateSupervisorRuns` zakłada, że `superviseHandoff` i `stop` starego supervisora są w logu przed `start` nowego — to samo założenie ma `Split-SupervisorRuns` z `check-supervise.ps1` (komentarz z 11.11: stary supervisor loguje oba wpisy w milisekundach po starcie procesu, a nowy potrzebuje znacznie dłużej do własnego `start`); E2E 11.11 go potwierdził. Naprawa (odporny splitter) to nowa gałąź logiki bez zaobserwowanego błędu.
  - `[low]` `[patch]` Blind 2: `docs/release.md` pisze, że odrzucone `ApplyUpdate` nie zostawia katalogu wersji, a `UpdateStaged` już go rozpakował — poprawiono zdanie (katalog zostaje do następnego pobrania, tekst linii jak przy porażce pobrania, DW-332).
  - `[low]` `[defer]` Blind 3: odrzucone `ApplyUpdate` daje linię „Nie udało się pobrać aktualizacji…” — prawda, ale rozróżnienie wymaga nowego tekstu i pola snapshotu, które intent-contract (Never) wyklucza; DW-332 (owner: architecture) i wpis `deferred`.
  - `[low]` `[reject]` Blind 4: brak wyjścia z `applying`, gdy proces nie kończy się po `ApplyUpdate` — projekt z 11.11/11.13 (wykonawca kończy proces kodem 15, plan 11.14 każe nie zmieniać `CommandCompleted`); niepowodzenie wymaga zablokowanego zamknięcia procesu, a watchdog to nowy timer i stan, więcej niż bezpośrednia poprawka.
  - `[low]` `[patch]` Blind 5: komunikat kontroli mówił „co najmniej 6 (A 3, B 3, C 1, R 1)”, a suma to 8 — bramka jest teraz `-lt 8` z tym samym tekstem.
  - `[low]` `[patch]` Blind 6: `-Next` dopuszcza `MediaStation/N+1` w każdym żądaniu, ale nic nie wymaga takiego żądania — dodano wymóg co najmniej jednego żądania z User-Agent N+1 (dowód, że nowe dziecko chodziło).
  - `[false]` `[reject]` Blind 7: „martwa nazwa `supervisorChildExited`” — obie nazwy istnieją w logu supervisora: `supervisorChildExited` to awaria (warn, z `attempt`), `superviseChildExited` to zamierzony koniec; pętla nowego supervisora wyklucza awarię, a normalny koniec jest dozwolony.
  - `[false]` `[reject]` Blind 8: „`mutexAbandoned` u dziecka N+1 ukrywa błąd” — dozwolone zgodnie z Design Notes planu („`mutexAbandoned` tylko u dziecka N+1”) i z `$AllowedX` w `check-supervise.ps1`: N kończy się kodem 15 bez zwolnienia mutexu, więc ostrzeżenie jest oczekiwane.
  - `[low]` `[patch]` Blind 9: wstęp sekcji „The Updater” mówił, że przycisk i przełączenie to dopiero ticket 11.14 — przepisany na stan zbudowany.
  - `[low]` `[patch]` Blind 10: nowe komentarze i nazwy testów po polsku — AGENTS.md (od 2026-11-07) każe pisać komentarze i nazwy testów po angielsku; przetłumaczone w nowych plikach i w nowych blokach (zostały teksty UI po polsku i istniejące komentarze).
  - `[low]` `[reject]` Blind 11: brak komunikatu po rollbacku (DW-331) — wyłączony przez intent-contract (Never), zapisany w DW-331 już w tym tickecie.
  - `[false]` `[reject]` Blind 12: „`.update-status` zależy od kodu spoza diffu” — `.header` ma `position: absolute` (tokens.css l.172-180), a `--bar-top` jest w `:root`; test tokenów pilnuje obu wartości.
  - `[low]` `[patch]` Edge 1 (bramka żądań `releases/latest`): ten sam wiersz co Blind 5, ta sama poprawka.
  - `[low]` `[patch]` Edge 2: sonda `hidden` przechodzi na pustej stronie — sonda liczy teraz `.tile`, a `hidden` wymaga co najmniej jednego kafelka; dwa przypadki self-testu (widok i strona bez kafelków).
  - `[low]` `[patch]` Edge 3 (zdanie o braku katalogu po odrzuconym `ApplyUpdate` w docs): ten sam wiersz co Blind 2, ta sama poprawka.
  - `[low]` `[defer]` Edge 4 (jeden komunikat dla porażki pobrania i apply): ten sam wiersz co Blind 3, DW-332.
  - `[low]` `[reject]` Edge 5 (`applying` bez wyjścia, gdy proces nie kończy się): ten sam wiersz co Blind 4, to samo uzasadnienie.
  - `[low]` `[reject]` Edge 6 (kolejność wpisów splittera): ten sam wiersz co Blind 1, to samo uzasadnienie.
  - `[medium]` `[patch]` Gap 1: wiązanie `updateRef` → `applyAction` i wysyłka `installUpdate` w `App.tsx` bez testu (wszystkie testy podają `update` same) — wysyłka wyjęta do `sendFocusIntent` w `bridge.ts` z testem (`installUpdate` → `{}`, reszta → `{appId}`); `updateRef` przechodzi na żywo w przebiegu A (Góra, Góra, Enter) i w B.
  - `[low]` `[reject]` Gap, inne: zerowanie `_applyCmdId` w `OnInstallUpdate` jest nieosiągalne z wartością różną od 0 — zabezpieczenie na kolejne ścieżki wejścia do `Downloading`, usunięcie nic nie poprawia.
  - `[medium]` `[patch]` Intent 1 (`App.tsx` poza zasięgiem testów): ten sam wiersz co Gap 1, ta sama poprawka.
  - `[low]` `[reject]` Intent 2: zdarzenia `UpdateStaged` i `CommandFailed` w testach Orchestratora są wstrzykiwane ręcznie — tak działają wszystkie testy `OrchestratorUpdateTests` i wpis `verify` („na fake'ach”); łańcuch Updater → Orchestrator pokrywa przebieg A kontroli na żywo.
  - `[low]` `[defer]` Intent 3 (komunikat błędu dla apply): ten sam wiersz co Blind 3, DW-332.

## Design Notes

Decyzje planu (2026-11-26 (auto), etap plan, ran on UM760):
- **Porażka `ApplyUpdate` daje `failed`.** EXPERIENCE.md ma jeden stan błędu z linią „Nie udało się pobrać aktualizacji…”; nowego tekstu ani pola nie ma. OK z `failed` ponawia pełne pobranie (Updater zastępuje istniejący katalog wersji, 11.13). Bez tego ramienia `applying` nie miałby wyjścia po odrzuceniu.
- **Element bez `<button>`.** Fokus to stan reduktora, a natywny fokus DOM nie może trafić na przycisk. To samo robią kafelki.
- **`applyAction` dostaje `update` czwartym parametrem z wartością domyślną** „brak oferty”, więc istniejące wywołania testów się nie zmieniają.
- **Kontrola, przebieg A pod supervisorem.** `ApplyUpdateExecutor` odrzuca proces bez supervisora (`notSupervised`), więc dawny przebieg A (exe bez `--supervise`) dałby teraz błąd. A startuje `Start-Process <root>\<N>\MediaStation.exe --supervise` z tymi samymi zmiennymi co dziś (dziedziczą je dziecko, nowy supervisor i dziecko N+1). Zadanie kontroli jest zarejestrowane (`install.ps1 -TaskName`), ale nie jest uruchamiane; handoff przepina tylko je. Asercji `LastTaskResult` nie ma.

Kontrola `tools/check-update.ps1` (zmiany; kroki 0–3, R, S, D, G i Z bez zmian w logice):
- **Sonda widoku** (nowa, CDP `Runtime.evaluate` przez istniejące `Invoke-ShellEvaluate`): JSON `{ button, buttonFocused, icon, label, status, tilesFocused }` z DOM shella (`.update-button`, `.update-button--focused`, `.update-status`, `.tile--focused`). Ocena: czysta funkcja `Get-ShellViewProblems -View -Expect hidden|offer|focused|failed -Version`.
- **Klawisze:** `Send-ShellTileKey -App <dziecko> -Vk 0x26` dwa razy (kafelek → zakładki → przycisk), sonda `focused`, potem `-Vk 0x0D`. Bez CDP `postMessage`.
- **Zrzuty:** `Save-Evidence -Shot` po `Set-Front` shella: `A-offer.png` (przycisk, fokus na kafelku), `A-focused.png`, `A-after.png` (N+1 bez przycisku), `B-failed.png`, `C-no-button.png`. Ścieżki zrzutów idą do `steps.jsonl` i do planu (E2E).
- **A (jedno OK):** start S, `Find-SupervisorPair -Folder <root>\<N>` do 60 s, czekanie na snapshot dziecka `true|N+1|idle`, sonda `offer`, zrzut, klawisze, czekanie do 120 s na `stop {exitCode: 15}` dziecka, do 30 s na koniec S, do 60 s na parę pod `<root>\<N+1>`, potem na `snapshotPublished` i `readySignaled` nowego dziecka, sonda `hidden`, zrzut. Ocena czystą funkcją `Get-OneOkRunProblems -Supervisor -OldChild -NewSupervisor -NewChild -Current -Next -Api -NotBefore` (wpisy z `Get-RunEntries` każdego pidu): S `start` z `[--supervise]` wersji N, `superviseHandoffRequested`, `superviseTaskRepointed` (exe N+1), `superviseHandoff {fromVersion N, toVersion N+1, rollbackTo N}`, `stop {exitCode: 0}`, bez `supervisorChildExited`; dziecko N: wersja N, `updateApiOverride`, `updateAvailable {N+1}`, przyczyny `updateState` `UpdateAvailable`, `InstallUpdate`, `UpdateStaged` w tej kolejności, fazy `idle → downloading → applying`, `applyUpdate {version N+1}`, `stop {exitCode: 15}`, bez `applyUpdateRejected` i `commandFailed`; S' `start` z `[--supervise, --rollback-to, N]` wersji N+1; dziecko N+1: `start` z `version` N+1 (źródło wersji, decyzja Winstona w opisie wpisu), `readySignaled`, każdy snapshot z `available: false`. Do tego `Get-TaskProblems` na exe i katalogu N+1, `ProductVersion` `<root>\<N+1>\MediaStation.exe` = N+1, `Get-InstallTreeProblems` bez `.partial-*`. Dozwolone poziomy: `appIconMissing` wszędzie, `mutexAbandoned` tylko u dziecka N+1. Koniec: `CloseMainWindow` dziecka N+1, czekanie na koniec S', potem `Stop-ProcessesUnder <tmp>`; potem usunięcie `<root>\<N+1>`, jak dziś.
- **B (zła suma):** jak dziś exe bez supervisora (porażka jest przed `ApplyUpdate`), ale Intent idzie klawiszami z sondą `focused`, potem sonda `failed` i zrzut, potem drugi Enter (fokus zostaje na przycisku) i czekanie na drugie `downloading` i drugie `failed`; proces żyje 10 s po drugim `failed`. Asercje B z 11.13 zostają, sekwencja faz ma dwa cykle. Licznik S (`-ge`) bez zmian.
- **C (ta sama wersja):** do asercji 11.13 dochodzi sonda `hidden` i zrzut.
- **`-SelfTest`:** fixture (nowe A, B) czysty = 0 problemów; mutacje po jednym problemie: brak `applyUpdate`, dziecko `stop 0` zamiast 15, `applyUpdateRejected` w dziecku N, S' bez `--rollback-to`, dziecko N+1 z wersją N, snapshot N+1 z `available: true`, brak `superviseHandoff`, przyczyny `updateState` w złej kolejności, B z jednym cyklem; sonda: `buttonFocused` przy `offer` (fokus przechwycony), przycisk przy `hidden`, zły tekst przy `failed`, brak `tile--focused`.
- Gałęzie bez żywego przebiegu (tylko testy jednostkowe): OK w `downloading`/`applying` (okno trwa ułamek sekundy), porażka `ApplyUpdate` (wymaga zepsutej instalacji), zniknięcie oferty przy fokusie na przycisku, `shellOsk` z ofertą. Pilot fizyczny (dongle) i prawdziwy GitHub Release: zbiorczy odbiór na UM760.

## Verification

**Commands:**
- `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"` -- expected: maszyna zapisana w Implementation Notes.
- `dotnet test` -- expected: 0 błędów; porażki tylko w `ForegroundTextSinkNotepadTests` albo `OskWindowCornerHoverTests` (pulpit, gałąź ich nie dotyka) zapisane z nazwą i liczbą powtórzeń.
- W `web/`: `npm ci` (worktree nie ma `node_modules`), `npm run contracts`, `npm run typecheck`, `npm test` -- expected: każde exit 0; `install-update.ts` powstaje w `web/contracts/generated`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-update.ps1 -SelfTest` i `pwsh -NoProfile -File tools/check-update.ps1 -SelfTest` -- expected: `SELFTEST PASS`, exit 0.
- Merge checks (zmiana `tools/*.ps1`): `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1` w Windows PowerShell 5.1 i pwsh 7 -- expected: każde exit 0.
- `git status --short` -- expected: brak `web/contracts/`, `node_modules/`, `artifacts/` i plików tymczasowych.

**E2E (fp-e2e stage):**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-update.ps1` -- expected: `VERDICT PASS`, exit 0 (kroki 0–3, A, B, C, R, S, D, Z); zrzuty `A-offer.png`, `A-focused.png`, `A-after.png`, `B-failed.png`, `C-no-button.png` w `<LogsDir>\update-evidence-<stamp>`; w planie: ścieżki zrzutów, opis `A-offer.png` (przycisk w nagłówku, fokus na kafelku), `version` z wpisu `start` dziecka N+1 i akcja zadania po handoffie.
- `pwsh -NoProfile -File tools/check-update.ps1 -GitHub` -- expected: `VERDICT PASS`, exit 0, `REMARK` przebiegu G w planie.
- Po przebiegach: brak zadań `MediaStation-Check-*`, brak procesów `MediaStation.exe`, brak `%LOCALAPPDATA%\Programs\MediaStation`, hash `config/` użytkownika bez zmian (asercje kroku Z).
- Nie dotyczy na żywo: pilot fizyczny i prawdziwy GitHub Release `v<semver>` (zbiorczy odbiór UM760); gałęzie z Design Notes „bez żywego przebiegu”.

## Auto Run Result

- 2026-11-26, Plan 11.14, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): `bmad-build-auto` z `11.14 full. Halt after planning.`; plan przeszedł bramkę READY FOR DEVELOPMENT, status `ready-for-dev`. Route `full` (pinned). Ryzyko `high` (z wpisu; badanie nie dało powodu do zmiany). `hitl = false` we wpisie (bez zmiany). Kodu nie zmieniono.
- Decyzje (auto) 2026-11-26: porażka `ApplyUpdate` daje `failed` z istniejącym tekstem błędu, a OK ponawia pobranie; element przycisku bez `<button>` i `tabindex` (fokus tylko w reduktorze); `applyAction` z czwartym parametrem `update` i wartością domyślną; przebieg A kontroli startuje parę `--supervise` przez `Start-Process` (zadanie kontroli zarejestrowane, nie uruchamiane, przepina je handoff), bo wykonawca odrzuca proces bez supervisora; B i C zostają bez supervisora, z klawiszami i sondą widoku; `installUpdate` przez CDP znika z kontroli.
- Nowy wpis rejestru do dopisania w etapie dev: DW-331 (`owner: architecture`, komunikat po rollbacku bez pola w snapshocie).
- Nie dotyczy na żywo: pilot fizyczny, prawdziwy GitHub Release `v<semver>` (zbiorczy odbiór UM760), gałęzie z Design Notes „bez żywego przebiegu”.

### Etap dev i przegląd (2026-11-26)

- 2026-11-26, Dev 11.14, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): `bmad-build-auto` z `11.14 full`; plan `ready-for-dev` → `in-progress` → `in-review` → `built`.
- **Zmiana:** Orchestrator wysyła `ApplyUpdate(path)` po `UpdateStaged`, a porażka tej komendy w `applying` daje `failed` (`_applyCmdId`, `OnUpdateCommandFailed`). Shell rysuje przycisk aktualizacji i linię statusu w nagłówku Home tylko przy `update.available`; model fokusu ma strefę `update` (Góra z zakładek przy ofercie, Dół wraca, OK w `idle` i `failed` wysyła `installUpdate`, oferta ani faza nie przenoszą fokusu, zniknięcie oferty zwraca fokus na zakładki). `tools/check-update.ps1` przechodzi drogę na żywo: A pod supervisorem z klawiszami Góra, Góra, Enter przez InputHub, sonda widoku przez CDP, zrzuty, ocena całego handoffu; B z ponowieniem po błędzie; C z sondą braku przycisku.
- **Pliki:** `src/MediaStation.Core/Orchestrator/Orchestrator.Update.cs`, `Orchestrator.cs`, `Orchestrator.Failures.cs` (ramię apply); `tests/MediaStation.Core.Tests/OrchestratorUpdateTests.cs` (testy przejść); `web/shell/src/updateButton.ts` (+ test), `focus.ts` (+ test), `Header.tsx`, `Placeholder.tsx`, `App.tsx`, `bridge.ts` (`installUpdate`, `sendFocusIntent`), `tokens.css`, `tokens.test.ts` i testy `Header`, `Placeholder`, `bridge`; `tools/check-update.ps1` i `tools/fixtures/check-update.fixture.jsonl` (kontrola i self-test, 84 przypadki); `docs/release.md`; AD-17 w architekturze i `.memlog.md` (znacznik „zbudowane”); `deferred-work.md` (DW-331, DW-332).
- **Przegląd (thorough, 4 soczewki):** 23 ustalenia — high 0, medium 2, low 18, false 3. Poprawki (patch): wysyłka Intentu wyjęta do `sendFocusIntent` z testem (2 wiersze medium, jeden korzeń), bramka żądań 8 i wymóg żądania User-Agent N+1, sonda `hidden` wymaga kafelka, dwa zdania w docs, komentarze i nazwy testów po angielsku. Odroczone: komunikat błędu po odrzuconym `ApplyUpdate` (DW-332). Odrzucone z powodem w dzienniku: kolejność wpisów splittera (to samo założenie co w 11.11), brak wyjścia z `applying` bez końca procesu (projekt 11.11/11.13), brak komunikatu po rollbacku (DW-331, wyłączony przez Never), zerowanie `_applyCmdId` (zabezpieczenie), ręcznie wstrzykiwane zdarzenia w testach Orchestratora (wzorzec testów); trzy `false`: nazwa `supervisorChildExited`, `mutexAbandoned` u dziecka N+1 (decyzja planu), pozycjonowanie `.update-status`.
- **Zalecenie przeglądu niezależnego:** `followup_review_recommended: false` (patch: medium 1 wpis, high 0; dwa wiersze medium to jeden korzeń).
- **Weryfikacja (UM760):** po poprawkach `npm run typecheck` i `npm test` w `web/`: 53 pliki, 2062 testy, exit 0; `check-update.ps1 -SelfTest` w 5.1 i pwsh 7: 84 przypadki PASS; `check-checks-module.ps1` i `check-run-entries.ps1` w 5.1 i pwsh 7: exit 0. Wcześniej `dotnet test` (po zmianach C#, które nie zmieniły się po przeglądzie): 5260 testów, 1 porażka w `SingleInstanceTests.An_abandoned_mutex_is_taken_with_a_warning` (poza listą testów pulpitowych, kod `SingleInstance` nietknięty; 3 przebiegi osobno i 2 przebiegi całego `MediaStation.App.Tests` bez porażki — rozbieg przy równoległym obciążeniu); testy Core 22/22 w `OrchestratorUpdateTests`. Żywa kontrola `check-update.ps1` (A, B, C, R, S, D, Z) i zrzuty to etap E2E (osobna sesja).
- **Ryzyka resztkowe:** przebieg A kontroli nie był jeszcze uruchomiony na żywo (self-test sprawdza ocenę, nie aplikację): klawisze przez `keybd_event` i okno shella na pierwszym planie, ścieżka handoffu z `Start-Process --supervise` i wymóg żądania User-Agent N+1 wyjdą dopiero w E2E. Przy odrzuconym `ApplyUpdate` zostaje rozpakowany katalog wersji, a Home mówi o pobieraniu (DW-332).
- **Do zbiorczego odbioru UM760 (Open):** pilot fizyczny (dongle) z przyciskiem: Góra z zakładek, OK, wygląd fokusu z kanapy; prawdziwy GitHub Release `v<semver>` (Done when 7), czyli pełna droga na prawdziwym wydaniu; wygląd przycisku i linii statusu na ekranie TV (jedna linia, 48 px, bez nachodzenia na zakładki).
- **Decyzje (auto), 2026-11-26:** element przycisku to `<span>`; linia statusu jest dzieckiem `<header>` z `position: absolute`; `sendFocusIntent` w `bridge.ts` zamiast rozgałęzienia w `App.tsx`; polski tekst błędu w skrypcie kontroli składany z `[regex]::Unescape` (5.1 czyta plik ASCII); DW-332 dla komunikatu po odrzuconym apply.

## E2E checks

- Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series). HEAD: `dff8f8d38b757e19b9a540ccbb79dfad4183baf8`. Czas: 2026-11-26, 15:40–15:45. Przed startem: brak procesów `MediaStation*`, brak zadań `MediaStation-*`, brak `%LOCALAPPDATA%\Programs\MediaStation`.
- Dowody: `C:\Users\Użytkownik\AppData\Local\MediaStation\logs\update-evidence-20261126154014` (przebieg pełny) i `...\update-evidence-20261126154230` (przebieg `-GitHub`). Folder zawiera `A-offer.png`, `A-focused.png`, `A-after.png`, `B-failed.png`, `C-no-button.png`, `run-{A,B,C,R,D}.jsonl`, `steps.jsonl`, `requests.jsonl`. Dowody są poza repozytorium (nieśledzone).

| Scenariusz | Polecenie / akcja | Wynik | Dowód |
|---|---|---|---|
| Kroki 0–3: paczki, instalacja z `-DataRoot`, serwer kontroli | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-update.ps1` | pass (exit 0) | `steps.jsonl`; wersje `0.0.0-check.20261126154014` → `0.0.1-check.20261126154014` |
| A: jedno OK pod supervisorem (Góra, Góra, Enter przez `keybd_event` do shella na pierwszym planie) | ten sam przebieg | pass | supervisor 11000 → S' 19740, dziecko N+1 17916; `run-A.jsonl`; `A-offer.png`, `A-focused.png`, `A-after.png` |
| A: oferta bez fokusu na przycisku | sonda widoku, `A-offer.png` obejrzany | pass | Przycisk „Zaktualizuj” z ikoną pobierania w nagłówku, linia „Nowa wersja 0.0.1-check.20261126154014”, fokus (biała ramka) na kafelku „Update check”, przycisk bez fokusu |
| A: handoff | log dziecka N i supervisora | pass | `updateState` (InstallUpdate), `UpdateStaged`, `applyUpdate`, `stop exitCode 15`, `superviseHandoff`; dziecko N+1 ma `start` z `version` `0.0.1-check.20261126154014`; zadanie kontroli wskazuje `...\install\0.0.1-check.20261126154014\MediaStation.exe` po handoffie |
| A: ekran po aktualizacji | `A-after.png` obejrzany | pass | Home bez przycisku i bez linii statusu, fokus na kafelku |
| B: zła suma, ponowienie | OK, OK | pass | `updateChecksumMismatch`, `phase: failed`, brak `<root>\<N+1>\` i `.partial-*`, drugi OK daje ponowne `downloading` i `failed`, N żyje; `B-failed.png`: ikona `error` (biały przycisk), tekst „Nie udało się pobrać aktualizacji. Wciśnij OK, żeby spróbować jeszcze raz.” |
| C: ta sama wersja | sonda widoku | pass | `available: false`, brak przycisku i linii; `C-no-button.png` |
| R: wersja odrzucona; D: brak sieci | przebiegi R i D | pass | brak oferty i przycisku; `run-R.jsonl`, `run-D.jsonl` |
| S: żądania serwera | asercja `requests.jsonl` | pass | własny User-Agent, brak `Authorization`, żądanie User-Agent N+1 obecne, bramka żądań ≥ 8 spełniona |
| Z: sprzątanie | asercje kroku Z | pass | brak zadań `MediaStation-Check-*`, brak procesów `MediaStation.exe`, brak `%LOCALAPPDATA%\Programs\MediaStation`, hash `config/` bez zmian; potwierdzone ręcznie po przebiegu |
| G: publiczne API | `pwsh -NoProfile -File tools/check-update.ps1 -GitHub` (tylko `GET` `releases/latest`) | pass (exit 0) | `REMARK: run G (the public API of fpiechowski/mediastation): updateCheckNoRelease null`, czyli repozytorium nie ma jeszcze wydania |

- Ryzyka z dev: klawisze przez `keybd_event`, handoff z `--supervise`, żądanie User-Agent N+1 i bramka żądań ≥ 8 wyszły na żywo i przeszły.
- Nie wystąpiło na żywo: exe bez `install.json` (uruchomiłoby się na danych użytkownika, AD-17); prawdziwy GitHub Release `v<semver>` (zbiorczy odbiór UM760); odrzucone `ApplyUpdate` przy działającym supervisorze (DW-332); rollback po nieudanym starcie N+1 (DW-331); pilot fizyczny.
- Nic nie zmieniono w kodzie produktu, testach ani skryptach.

E2E verdict: pass
