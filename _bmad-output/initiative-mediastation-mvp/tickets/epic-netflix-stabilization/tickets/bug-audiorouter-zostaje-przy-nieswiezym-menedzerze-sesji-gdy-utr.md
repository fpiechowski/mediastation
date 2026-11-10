---
id: 11
type: bug
title: "AudioRouter zostaje przy nieświeżym menedżerze sesji, gdy utrata urządzenia nie trafi do logu"
parent: epic-netflix-stabilization
covers: [R4]
after: []
refined: true
hitl: false
risk: medium
severity: P3
---

# AudioRouter zostaje przy nieświeżym menedżerze sesji, gdy utrata urządzenia nie trafi do logu

## Description

Od 12.6 utrata urządzenia sesji audio (`AUDCLNT_E_DEVICE_INVALIDATED`, `0x88890004`) daje `info audioSessionInvalidated` i porzucenie backendu, żeby następny skan zaczął od świeżych menedżerów. Porzucenie zależy jednak od tego, czy wpis trafił do logu, a log jest deduplikowany jednym zbiorem na sesję, wspólnym dla wszystkich rodzajów wpisów. Sesja, która miała już jakiś wpis, albo drugi reset tego samego urządzenia nie dają ani wpisu, ani porzucenia, więc reguła audio (AD-5) działa dalej na nieświeżym menedżerze. Każda utrata urządzenia ma dać wpis i porzucenie backendu, a kolejność skanu backendu ma test.

## Reproduction

1. `master` `6b291b9`, test AudioRouter z fałszywą sesją.
2. Sesja dostaje najpierw `audioSessionSkipped` albo `audioSessionFailed`, potem jej wywołanie rzuca `0x88890004`; albo ta sama sesja rzuca `0x88890004` drugi raz po resecie urządzenia, które zostaje aktywne.
3. Actual (retro F2.1, odczyt źródła): brak `audioSessionInvalidated`, brak porzucenia backendu; kolejny skan używa tego samego menedżera.
4. Expected: `info audioSessionInvalidated` przy każdej utracie i porzucenie backendu po skanie.
5. Osobno (F2.2): pętla skanu `CoreAudioSessionBackend` nie ma testu; przesunięcie zwolnienia menedżerów za ponowny rzut albo usunięcie oznaczenia nieudanego urządzenia przywraca DW-174 przy zielonym `dotnet test`.

## Cause Hypothesis

Decyzja o porzuceniu backendu jest wynikiem funkcji, która zwraca „zapisano wpis”, a nie „to była utrata urządzenia”; zbiór deduplikacji jest kluczowany samą sesją, więc pierwszy wpis dowolnego rodzaju blokuje wszystkie następne. Pętla skanu leży w klasie z COM, której projekt testów nie linkuje (linkuje tylko pamięć podręczną menedżerów).

## Acceptance Criteria

1. **Każda utrata urządzenia porzuca backend**
   **Given** sesja pod regułą audio, która wcześniej dostała dowolny wpis albo już raz straciła urządzenie
   **When** jej wywołanie rzuca `0x88890004`
   **Then** po skanie backend jest porzucony, a następny skan aktywuje menedżery od nowa
2. **Wpis przy każdej utracie, bez zalewu**
   **Given** ta sama sesja
   **When** traci urządzenie drugi raz albo po innym wpisie
   **Then** log ma `info audioSessionInvalidated` z powodem przy każdej utracie, bez `warn`; `audioSessionSkipped` i `audioSessionFailed` dla tej samej sesji pojawiają się raz, jak dziś
3. **Inny błąd bez zmian**
   **Given** sesja, której wywołanie rzuca inny wyjątek
   **When** AudioRouter ją obsługuje
   **Then** log ma `warn audioSessionFailed` jak dziś i backend nie jest porzucany z tego powodu
4. **Kolejność skanu backendu ma test**
   **Given** skan, w którym wszystkie urządzenia rzucają
   **When** skan się kończy
   **Then** wyjątek idzie dalej, menedżery są zwolnione, a kolejny skan aktywuje je od nowa; test działa bez COM
5. **Tests cover the condition found and fixed**
   **Given** the test suite
   **When** it runs
   **Then** a test that fails on `6b291b9` and passes on the fix covers each reproduction above, and `dotnet test` is green
6. **Or: no change is needed, with proof**
   **Given** the reproduction
   **When** it is run on the current code
   **Then** the backend is already dropped in both cases, with the test recorded in Notes — this supersedes 1–5

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-stabilization/epic-netflix-stabilization.md, Requirements R4
- retro — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-stabilization/epic-netflix-stabilization-retrospective.md, F2.1, F2.2, Action items N1
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-5
- ledger — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-174
- plan — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-stabilization/tickets/bug-audiorouter-loguje-audiosessionfailed-z-comexception-0x88890-plan.md

## Notes

- Decision (2026-11-10 (auto), Sofia): bez żywego przebiegu. Utraty urządzenia nie da się wywołać bez nadzoru (12.6: `SC_MONITORPOWER` usypia UM760, `Disable-PnpDevice` wymaga admina); dowodem są testy, a żywy wieczór daje S42 odbioru.
- Retro wskazuje miejsca w kodzie: `AudioRouterEngine.cs` (`ReportOnce`, zbiór `_reported`, `_dropBackendAfterSweep`), `CoreAudioSessionBackend.cs` (`EndScan`, `Failed(id)`), `MediaStation.Core.Tests.csproj` (link `AudioManagerCache.cs`).
