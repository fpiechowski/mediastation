---
id: 8
type: bug
title: "Po awarii następny start odcisza proces, którego sesja zniknęła z miksera przy żywym procesie (DW-321)"
parent: epic-daily-use
covers: [CAP-5]
after: []
refined: true
hitl: false
risk: medium
---

# Po awarii następny start odcisza proces, którego sesja zniknęła z miksera przy żywym procesie (DW-321)

## Description

DW-321 (severity medium). `AudioRouterEngine.MutedPids` (`src/MediaStation.App/Platform/Audio/AudioRouterEngine.cs:175`) liczy pidy dziennika `audio-muted.json` z `_assigned`, a `Apply` (`:412-415`) usuwa z `_assigned` sesję, której nie ma w wyliczeniu. Gdy sesja wyciszonego procesu zniknie z miksera, a proces żyje, pid wypada z dziennika i awaria w tym stanie nie zostawia wpisu do sprzątania. AD-5 („dziennik wyciszeń”) mówi, że wpis dziennika znika przy odciszeniu, a kod usuwa go już przy końcu sesji, więc to bug kodu, nie zmiana AD. Wpis dziennika trwa do odciszenia albo końca reguły (AD-5). Wpis procesu, który już nie żyje, zostaje do sprzątania przy następnym starcie, bo `ClearStaleMutes` daje wtedy `audioStaleMuteUnrecoverable {exe}`, sygnał, że Windows pamięta wyciszenie per exe. Czy Windows zapamiętuje wyciszenie per exe w chwili znikania sesji, nie jest zmierzone na żywo; poprawka jest bezpieczna w obu przypadkach, bo sprzątanie odcisza tylko żywe procesy spoza reguł.

## Requirements

Verify: Na bieżącej maszynie `dotnet test --filter "Category!=Desktop"` przechodzi. Test `AudioRouterEngineTests.A_session_that_ends_while_muted_leaves_the_journal_at_the_next_scan` (`AudioRouterEngineTests.Journal.cs:129`) jest zastąpiony testem, że sesja znikająca przy żywym procesie zostawia pid w dzienniku; nowe testy (fałszywe `FakeBackend`, `FakeJournalStore`, `FakeIdentities`): pid wypada z dziennika przy odciszeniu i przy końcu reguły, a pid procesu, który zakończył się wyciszony, zostaje do sprzątania; `ClearStaleMutes` po symulowanej awarii odcisza taki żywy proces. Każdy nowy test pada na kodzie przed poprawką. Prawdziwa awaria przy wyciszonym Edge albo Moonlighcie: `not-applicable`, powód `live checks off`. DW-321 dostaje `status: done`.

1. **Wpis dziennika trwa po końcu sesji**
   **Given** MediaStation wyciszyła sesję procesu w tle i zapisała go w `audio-muted.json`
   **When** sesja tego procesu znika z miksera, a proces żyje
   **Then** pid zostaje w dzienniku (AD-5: wpis znika przy odciszeniu)
2. **Wpis znika przy odciszeniu albo końcu reguły**
   **Given** wpis z kryterium 1
   **When** MediaStation odcisza proces albo reguła, która go wyciszyła, się kończy
   **Then** pid znika z dziennika przy następnym zapisie
3. **Sprzątanie po awarii odcisza taki proces**
   **Given** awaria MediaStation w stanie z kryterium 1
   **When** następny start uruchamia `ClearStaleMutes` po oknie adopcji
   **Then** żywy proces spoza reguł z tym samym czasem startu jest odciszony, a proces, który nie żyje, daje `audioStaleMuteUnrecoverable {exe}` jak dziś
4. **Testy**
   **Given** `FakeBackend`, `FakeJournalStore` i `FakeIdentities`
   **When** działa `dotnet test --filter "Category!=Desktop"`
   **Then** test `A_session_that_ends_while_muted_leaves_the_journal_at_the_next_scan` jest zastąpiony testem kryterium 1, są przypadki kryteriów 2 i 3, a przypadki 1 i 3 padają na kodzie przed poprawką

Żywy przebieg tej ścieżki ma w planie `not-applicable` z powodem `live checks off` i idzie do odbioru epiki na UM760.

## Boundaries

- Must not change: zapis dziennika idzie przy zmianie reguły, nie przy skanie co 1 s, i niesie tylko `pid`, czas startu i ścieżkę exe (AD-5).
- Must not change: sprzątanie nie odcisza procesu, którym rządzi reguła.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-daily-use/epic-daily-use.md
- ../../src/MediaStation.App/Platform/Audio/AudioRouterEngine.cs (`MutedPids`, `Apply`, `ClearStaleMutes`)
- ../../src/MediaStation.App/Platform/Audio/AudioMuteJournal.cs
- architecture-mediastation/architecture-mediastation.md, AD-5 („dziennik wyciszeń”)
- deferred-work.md, DW-321

## Notes

- Decision: pełne kryteria napisane przy cięciu epic-daily-use (2026-11-29 (auto), Sofia, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)), bo bug wymaga ich przed startem.
