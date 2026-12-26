---
id: 11
type: bug
title: "Kafelek programu przejmuje i zamyka cudzy proces z tym samym plikiem exe"
parent: epic-wlasne-kafelki
covers: [E02-REQ-13, E02-REQ-16]
invariants: [INV-5, INV-7, INV-8]
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-mediastation-mvp/deferred-work.md
  - src/MediaStation.App/Hosts/Native/NativeAppHost.cs
  - src/MediaStation.App/Hosts/ProcessAppHost.cs
  - tests/MediaStation.Core.Tests/NativeAppHostTests.cs
after: [6]
refined: true
hitl: false
risk: high
severity: P1
tracker_id: "MED-217"
remote: "nimbalyst://MED-217"
tracker_status: in-progress
---

# Kafelek programu przejmuje i zamyka cudzy proces z tym samym plikiem exe

## Description

NativeAppHost przejmuje działający proces po samej ścieżce `exe` (przy sprawdzeniu po starcie MediaStation i przed uruchomieniem programu). Kafelek może więc przejąć okno innego kafelka, przeglądarkę, klienta Moonlight albo pulpit Windows. Zamknięcie, ukrycie albo usunięcie takiego kafelka kończy całe drzewo przejętego procesu (DW-604). MediaStation shall przejmować tylko proces, który jest tym samym programem z tymi samymi argumentami i nie należy do nikogo innego.

## Reproduction

1. Na `HEAD` uruchom `dotnet test tests/MediaStation.Core.Tests --filter "FullyQualifiedName~NativeAppHostTests"`.
2. Wpis testowy ma `args` `--fullscreen --tv`. Zaślepka procesu 700 ma tylko ścieżkę `exe`, bez argumentów. Test `Probe_adopts_the_root_of_a_live_process_with_the_same_exe_path` przechodzi i dostaje `AppWindowAttached` z `Adopted: true`.
3. `An_adopted_session_stops_like_a_started_one` pokazuje, że Stop zamyka potem ten proces.
4. Oczekiwane: proces z innymi argumentami nie jest przejęty, a Stop go nie zamyka.

Wynik na ALDER (2026-12-26): 59 testów `NativeAppHostTests` przeszło. Nikt nie odtworzył błędu na żywych programach.

## Cause Hypothesis

`NativeAppHost.MatchingRoots` porównuje tylko ścieżkę obrazu procesu. Źródło listy procesów (`ProcessImagePaths`) nie daje hostowi linii poleceń. `ProcessAppHost` nie pyta, czyj jest kandydat.

## Acceptance Criteria

- **BUG-01 — Argumenty:** WHEN NativeAppHost szuka działającego procesu (probe albo start), NativeAppHost shall przejąć proces tylko wtedy, gdy ma tę samą ścieżkę `exe` i tę samą listę argumentów co wpis. Argumenty z linii poleceń procesu dzieli ta sama reguła co Windows. Porównanie jest dokładne i zachowuje kolejność.
- **BUG-02 — Nieznane argumenty:** IF NativeAppHost nie może odczytać linii poleceń kandydata, THEN NativeAppHost shall nie przejmować tego procesu.
- **BUG-03 — Inne hosty:** NativeAppHost shall nie przejmować procesu Edge z profilem MediaStation ani, gdy rejestr ma wpis `moonlight`, procesu klienta Moonlight.
- **BUG-04 — MediaStation i pulpit:** NativeAppHost shall nie przejmować procesu MediaStation, żadnego jego przodka ani procesu powłoki pulpitu Windows.
- **BUG-05 — Bez przejęcia:** WHEN żaden kandydat nie spełnia BUG-01 do BUG-04, NativeAppHost shall uruchomić program jak dotąd przy starcie i shall milczeć przy probe.
- **BUG-06 — Przejęcie, które zostaje:** WHEN działający proces programu spełnia BUG-01 do BUG-04, NativeAppHost shall przejąć go jak dotąd, także po restarcie MediaStation i dla wpisu z `apps.json`.
- **BUG-07 — Testy regresji:** WHEN biegnie zestaw testów, nowe testy shall padać asercją bez poprawki i przechodzić z poprawką. Przypadki minimum: inne argumenty, brak argumentów po jednej stronie, `explorer.exe` jako pulpit, `msedge.exe` z profilem MediaStation, klient Moonlight, te same argumenty ze spacją i cudzysłowem.

Weryfikacja:

- Testy czerwone: zaślepka w bazie daje hostowi listę procesów z linią poleceń i niczego z nią nie porównuje. Dla reguły pulpitu i przodków zaślepka w bazie daje hostowi szew, który wskazuje te procesy, i go nie używa. Plan zapisuje nazwy czerwonych testów i komunikaty asercji.
- Test na prawdziwym procesie bez okna: proces uruchomiony tak, jak startuje go host, z argumentami ze spacją, cudzysłowem i ukośnikiem na końcu, daje po odczycie linii poleceń z systemu tę samą listę argumentów co wpis.
- Żywe punkty: `not-applicable`, powód `live checks off`. Sprawdzenie na UM760 należy do akceptacji epiki.

## Invariants & Boundaries

- Binding invariants: `INV-5`, `INV-7`, `INV-8`
- Must not change: kolejność przełączania aplikacji, zamykanie procesu uruchomionego przez MediaStation, adopcja w BrowserHost i MoonlightHost.
- Poza zakresem: DW-605 (limit czasu listy programów) i DW-606 (surowy tekst argumentów i folder startowy skrótu). Zostają w backlogu.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-wlasne-kafelki/epic-wlasne-kafelki.md, `E02-REQ-13`, `E02-REQ-16`
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-10 („Adopcja sierot przy starcie”) i AD-31
- deferred work — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-604

## Notes

- Decision (2026-12-26 (auto), Epic Lead): naprawa DW-604 wchodzi do tej epiki, przed akceptacją na UM760.
- Decision (2026-12-26 (auto), Sofia): BUG-02 i BUG-04 wybierają bezpieczną stronę. Gorszy wynik to druga instancja programu albo stan `Failed`, a nie zamknięty cudzy proces.
- Decision (2026-12-26 (auto), Dev 2.11, potwierdzona w niezależnym przeglądzie): host pomija także przodków powłoki pulpitu, choć BUG-04 wymienia tylko samą powłokę. Stop kończy całe drzewo procesu, więc zamknąłby też pulpit. Gdy Windows użyje ponownie pid zmarłego rodzica pulpitu, host może nie przejąć własnego programu; to bezpieczna strona.
- Assumption: programy z `apps.json` nie zmieniają własnej linii poleceń po starcie. Program, który to robi, nie zostanie przejęty po restarcie MediaStation.
- Ticket 10 zmienia te same pliki hosta. Ten ticket buduj po jego merge albo scal `master` do swojej gałęzi przed merge.
- Sprawdzenie ponad kryteria (ryzyko high): test na prawdziwym procesie z punktu „Weryfikacja”.
- Ticket dopisuje `[zbudowane, ticket 2.11, <data> (auto)]` przy zbudowanej regule i poprawia AD-10 i AD-31 (decyzja epiki z 2026-12-24).
