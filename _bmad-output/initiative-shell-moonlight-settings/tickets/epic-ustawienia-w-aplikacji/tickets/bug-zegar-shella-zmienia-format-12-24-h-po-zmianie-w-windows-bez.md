---
id: 9
type: bug
title: "Zegar Shella zmienia format 12/24 h po zmianie w Windows bez restartu"
parent: epic-ustawienia-w-aplikacji
covers: [E01-REQ-13]
okrs: [OKR-1]
invariants: [INV-1, INV-8]
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - src/MediaStation.App/Platform/System/WindowsClockFormat.cs
  - src/MediaStation.App/Platform/System/SystemEventsRegionSource.cs
  - tests/MediaStation.App.Tests/WindowsClockFormatTests.cs
after: [8]
refined: true
hitl: false
risk: low
severity: P2
tracker_id: "MED-203"
remote: "nimbalyst://MED-203"
tracker_status: in-progress
---

# Zegar Shella zmienia format 12/24 h po zmianie w Windows bez restartu

## Description

Użytkownik zmienia w Windows format godziny, gdy MediaStation działa. Zegar Shella zostaje w starym formacie do restartu MediaStation, a log nie ma błędu. Zegar musi przejść na nowy format bez restartu.

## Reproduction

1. Uruchom MediaStation przy formacie godziny 24 h w Windows.
2. Zmień w Windows format godziny na 12 h.
3. Popatrz na zegar Shella.

Oczekiwane: zegar pokazuje format 12 h bez restartu. Faktyczne: zegar pokazuje dalej 24 h.

Dowód (2026-12-25, ALDER, review 1.5, 1.7 i 1.8, M1): sonda na .NET 11.0.1. W zwykłym wątku `ClearCachedData()` daje nową kulturę. W operacji Dispatchera WPF zostaje ten sam obiekt. Nikt nie powtórzył sondy na .NET 10 i nikt nie zmienił prawdziwego ustawienia Windows. Test z BUG-03 to reprodukcja na .NET aplikacji.

## Cause Hypothesis

`WindowsClockFormat` czyta krótki wzór czasu z kultury bieżącego wątku. Sygnał zmiany przychodzi w wątku UI, a WPF ustawia w operacjach Dispatchera jawną kulturę wątku. `ClearCachedData()` nie zmienia tego obiektu. `Orchestrator` dostaje stary format i pomija go jako brak zmiany. Obecny test `Reread` działa w wątku bez jawnej kultury, więc nie widzi wady.

## Acceptance Criteria

- **BUG-01 — Bez restartu (E01-REQ-13):** WHEN format godziny w Windows się zmieni, MediaStation shall pokazać zegar Shella w nowym formacie bez restartu.
- **BUG-02 — Kultura wątku:** WHILE wątek ma jawnie ustawioną kulturę, MediaStation shall czytać format godziny, który ma teraz Windows.
- **BUG-03 — Test regresji:** WHEN testy działają, test z jawnie ustawioną kulturą wątku shall dawać czerwoną asercję bez poprawki i zieloną z poprawką.
- **BUG-04 — Start:** WHEN MediaStation startuje, MediaStation shall pokazać zegar w tym samym formacie, który daje odczyt po zmianie.
- **BUG-05 — Niezależność od języka:** MediaStation shall nadal brać format 12/24 h z Windows, niezależnie od języka MediaStation.

## Invariants & Boundaries

- Binding invariants: `INV-1` (działa od razu), `INV-8`
- Must not change: reguła z `WindowsClockFormat.Of` (litery `H` i `h` we wzorze); wartości `h24` i `h12` w `settings.clock`; wyjątek z obsługi sygnału nie dociera do wątku UI (AD-4).
- Testy nie zmieniają ustawień regionalnych Windows i nie otwierają okna.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| BUG-02, BUG-03 | wątek testu ma jawną kulturę (kopię) z krótkim wzorem czasu przeciwnym do formatu Windows; `WindowsClockFormat.Reread()` | format Windows, nie format kultury wątku; na starej logice czerwona asercja | test w `MediaStation.App.Tests`; oczekiwaną wartość test czyta z Windows niezależnie od kodu produkcyjnego |
| BUG-01, BUG-02 | ten sam odczyt w operacji Dispatchera na wątku STA, jak w produkcji | format Windows | test bez okna, bez traitu `Desktop` |
| BUG-04 | odczyt przy starcie przy tej samej jawnej kulturze wątku | ten sam format co `Reread()` | test w `MediaStation.App.Tests` |
| BUG-05 | wzory `H`, `h`, cytowane i puste | wyniki bez zmian | obecne testy `WindowsClockFormat.Of` |

Verify: testy .NET bez `Desktop` przechodzą. Plan zapisuje nazwy czerwonych testów i ich komunikaty asercji z bazy. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: zmiana formatu godziny w Windows przy działającym MediaStation w akceptacji epiki (krok U6).

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-ustawienia-w-aplikacji/epic-ustawienia-w-aplikacji.md, sekcja Requirements (E01-REQ-13)
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-26 „Język”)
- story — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-ustawienia-w-aplikacji/tickets/story-uzytkownik-zmienia-jezyk-i-start-z-windows-w-sekcji-ogolne.md („E01-REQ-13 — Zegar”)

## Notes

- Ryzyko `low`: skutkiem jest tylko zły format zegara, a restart go naprawia.
- Decision (2026-12-25 (auto), Sofia): review planu 1.8 odrzuciło tę obawę zdaniem, że żaden kod nie ustawia kultury wątku. To zdanie jest błędne, bo robi to WPF.
