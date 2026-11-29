---
id: 10
type: bug
title: "Home działa przy zawieszonym shellu i oknie-duchu dwm"
parent: epic-daily-use
covers: [CAP-3, CAP-4]
after: [1]
assignee: ""
refined: true
hitl: false
risk: medium
severity: P2
---

# Home działa przy zawieszonym shellu i oknie-duchu dwm

## Description

Gdy shell nie odpowiada dłużej niż ok. 5 s, Windows zasłania go oknem-duchem `dwm` (klasa `Ghost`, proces `dwm.exe`). Wtedy Home (`VK_BROWSER_HOME`, 0xAC) nie daje Action `home`, przechodzi do Windows i otwiera przeglądarkę domyślną zamiast ekranu głównego (DW-31). Po poprawce Home przy zawieszonym shellu daje Action `home` i nie przechodzi do Windows, a Orchestrator przywraca ekran główny jak przy zwykłym Home. To spełnia Done when 3 inicjatywy („Home zawsze przywraca ekran główny, także przy zawieszonym UI”).

## Reproduction

1. Uruchom MediaStation z `MEDIASTATION_DEBUG_HANG_UI` (pierwszy przebieg `tools/check-home-s10.ps1`), tak żeby wątek UI shella nie odpowiadał.
2. Poczekaj, aż nad shellem pojawi się okno-duch `dwm`.
3. Wciśnij Home z klawiatury albo wstrzyknij `VK_BROWSER_HOME`.
4. Actual (przebiegi 1 i 2 z 2026-10-25, sonda na UM760): brak `keyEnter` i `action` w logu, Windows otwiera przeglądarkę domyślną.
5. Expected: `action {kind: home}` w logu, żadne nowe okno Edge ani Chrome, ekran główny na wierzchu, gdy shell znów odpowiada.

## Cause Hypothesis

Hook LL jest na własnym wątku `input` (`src/MediaStation.App/Platform/Input/InputHub.cs:107-111`), więc zawieszony UI nie opóźnia callbacku. Są dwie przyczyny i obie mogą działać razem. (a) Hook nie dostaje klawiszy, gdy duch procesu `dwm` ma foreground: plan S10 (diagnoza) nie ma `keyEnter` przy `MS_INPUT_TRACE=1` (`TracingInputTarget` pisze `keyEnter` przed bramką), a przebiegi 1 i 2 z fizycznym pilotem nie mają wpisu `foregroundGate`; możliwe UIPI wobec procesu `dwm`. (b) Gdy hook dostaje klawisz, bramka foreground uznaje ducha za obce okno: `ManagedForegroundProbe.IsManaged` (`src/MediaStation.Core/Input/ManagedWindows.cs:111-143`) zna tylko hwnd i pid okien zarządzanych, a `InputPolicy` (`src/MediaStation.Core/Input/InputPolicy.cs:247`) połyka klawisz nad obcym oknem tylko dla Home z pilota (`source == Remote`, `:509-534`). Kod nie wykrywa zawieszonego okna (`IsHungAppWindow` nie występuje w `src`). Drogę wybiera decyzja (6) wpisu 1 (AD-8, AD-15), np. `DisableProcessWindowsGhosting` przy starcie (duch nie powstaje, foreground zostaje na oknie shella, więc działa (a) i (b)) albo duch jako okno zarządzane w bramce (działa tylko (b)).

## Acceptance Criteria

1. **Zawieszony shell nie oddaje Home do Windows**
   **Given** okno shella nie odpowiada dłużej niż próg ducha Windows (ok. 5 s)
   **When** przychodzi Home z dowolnego źródła (pilot, klawiatura, wstrzyknięcie bez znacznika `InjectionMarker`)
   **Then** według drogi z decyzji (6) wpisu 1 klawisz trafia do hooka i bramki jako klawisz nad oknem zarządzanym, jest połknięty i daje Action `home`
   **And** okno spoza MediaStation, także duch nad oknem spoza MediaStation, zostaje obcym oknem jak dziś
2. **Home przywraca ekran główny bez czekania na zawieszony wątek**
   **Given** Action `home` z kryterium 1 w trybie `shell` albo `app`
   **When** Orchestrator ją obsługuje
   **Then** komendy są takie jak przy zwykłym Home (`MinimizeWindow` aplikacji, `ShowShell`), a wykonawca okien nie blokuje się na zawieszonym oknie (asynchroniczne `ShowWindowAsync` i `SetWindowPos`, `Win32WindowApi.cs:12-13`)
3. **Testy pokrywają ducha**
   **Given** testy .NET bez prawdziwych okien
   **When** działa `dotnet test --filter "Category!=Desktop"`
   **Then** testy pokazują drogę z decyzji (6): dla bramki `ForegroundGateTests` z fałszywym źródłem okien (klasa okna, proces, „nie odpowiada”) i test `InputHubOskBackTests` (`InputHub.DeliverKeyboardHook`), że Home nad zawieszonym shellem daje `action home` i nie wychodzi do Windows; dla `DisableProcessWindowsGhosting` test przez port platformy z fałszywą implementacją, że start procesu shella woła to wyłączenie przed pierwszym oknem; każdy nowy test pada na kodzie przed poprawką
4. **Kontrola S10 zna nowe zachowanie**
   **Given** `tools/check-home-s10.ps1` liczy dziś ducha jako „nie mierzy produktu”
   **When** wpis zmienia regułę oceny tej kontroli
   **Then** `tools/check-home-s10.ps1 -SelfTest` w Windows PowerShell 5.1 i w pwsh 7 kończy się kodem 0 z przypadkiem „duch nad zawieszonym shellem, Home daje `action home`”; bez zmiany kontroli to kryterium nie dotyczy, z powodem w planie

5. **Albo: przyczyna poza produktem, z dowodem**
   **Given** plan ustali z kodu, dokumentacji Windows i logów S10, że żadna droga z decyzji (6) nie daje klawisza produktowi przy duchu (np. UIPI blokuje każdy hook procesu bez `uiAccess`)
   **When** wpis kończy się bez zmiany kodu
   **Then** plan ma dowód, DW-31 dostaje `Update` z dowodem i właścicielem dla odbioru na UM760, a to kryterium zastępuje 1–4

## Boundaries

- Must not change: Home z pilota nad obcym oknem spoza MediaStation działa jak dziś (połknięty, `ShowShell`).
- Must not change: klawisze inne niż Home nad obcym oknem (spoza MediaStation) idą do tego okna jak dziś.
- Must not change: wstrzyknięcia ze znacznikiem `InjectionMarker` są pomijane przez politykę jak dziś.

## References

- epic — _bmad-output/initiative-mediastation-mvp/tickets/epic-daily-use/epic-daily-use.md, Done when 3
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-8 (bramka foreground), AD-15 (tożsamość okien), decyzja (6) wpisu 1
- ledger — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-31
- source — _bmad-output/initiative-mediastation-mvp/tickets/epic-input/tickets/bug-check-home-s10-home-przy-zawieszonym-shellu-i-cel-edge-nie-d-plan.md
- check — tools/check-home-s10.ps1

## Notes

- Decision: pełne kryteria napisane przy cięciu epic-daily-use (2026-11-29 (auto), Sofia, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)); bilet był szkieletem z `refined: false`. Podstawa: DW-31, plan S10 i odczyt kodu (bramka foreground, wątek hooka).
- Decision: decyzja rejestru z 2026-10-28 („Verify with physical remote first”) nie blokuje wpisu: użytkownik 2026-11-29 wziął DW-31 i ten bilet do zakresu epiki przy wyłączonych kontrolach na żywo (wykonanie 2026-11-29 (auto), Sofia). Poprawka dla klawiatury i wstrzyknięcia jest bezpieczna także dla pilota; fizyczny pilot przy zawieszonym shellu sprawdza użytkownik w odbiorze epiki na UM760, a żywy przebieg S10 w planie ma `not-applicable` z powodem `live checks off`.
- Decision: przeniesiony z `_bmad-output/backlog/` (tam bilet 10) do epic-daily-use jako wpis 10 (2026-11-29 (auto), Sofia, cięcie epiki, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)); powód w Notes epiki.
