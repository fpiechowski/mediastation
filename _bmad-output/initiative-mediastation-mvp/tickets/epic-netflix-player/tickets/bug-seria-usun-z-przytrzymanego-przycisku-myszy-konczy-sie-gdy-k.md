---
id: 14
type: bug
title: "Seria Usuń z przytrzymanego przycisku myszy kończy się, gdy kursor wychodzi z okna OSK albo przycisk jest puszczony poza oknem (DW-339)"
parent: epic-netflix-player
covers: [CAP-9]
after: []
refined: true
hitl: false
risk: medium
severity: P2
---

# Seria Usuń z przytrzymanego przycisku myszy kończy się, gdy kursor wychodzi z okna OSK albo przycisk jest puszczony poza oknem (DW-339)

## Description

Przytrzymany przycisk myszy na „Usuń” daje serię kasowania (AD-8, „Przytrzymanie w `osk`”, ticket 8.16). Seria trwa dalej, gdy kursor wyjdzie z okna OSK i gdy przycisk zostanie puszczony poza oknem. Kończy ją dopiero powrót kursora do okna, a bez powrotu idzie do 60 s (DW-279). Seria może więc skasować całe pole bez udziału użytkownika. Seria ma się kończyć przy wyjściu kursora z okna i przy puszczeniu przycisku poza oknem. Skutek jest rzadki: z zaczepem kursor wychodzi z okna tylko przez zaokrąglone rogi albo po zdjęciu zaczepu przez obcy foreground w trakcie przytrzymania (DW-246).

## Reproduction

Przebieg E2E 11.17, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), dowód `osk-netflix-evidence-20261126-213116`, podkrok 4.7e `cursor-series-exit` kontroli `tools/check-osk-netflix.ps1`; log `mediastation-2026-11-26.jsonl`, 21:32:17–21:32:19.

1. OSK otwarta nad polem wyszukiwania Netflixa, pole ma tekst.
2. Lewy przycisk myszy wciśnięty na „Usuń”; seria startuje.
3. W trakcie serii zaczep zdjęty (`ClipCursor(0)`) i kursor przestawiony tuż nad okno (`SetCursorPos`), poza okno OSK.
4. Po czterech interwałach serii przycisk puszczony poza oknem.

Wynik: 15 wpisów `oskPointerApplied` `hold` `deleted` co ok. 118 ms od 21:32:17.265 do 21:32:18.945, także po wyjściu kursora (21:32:17.5) i po puszczeniu (21:32:18.07). Ostatni wpis zbiega się z powrotem kursora do okna. Seria skasowała całe pole (8 znaków) i kasowała dalej pusty. Oczekiwane: seria kończy się przy wyjściu kursora (21:32:17.5), najpóźniej jeden interwał później.

Wejście kontroli to `mouse_event` i `SetCursorPos`, nie sprzętowa mysz. Kontrola nazywa ten objaw linią `KNOWN RED (DW-339)`; `-StrictKnownRed` robi z niej problem.

## Cause Hypothesis

Okno OSK nie dostaje ani `MouseLeave`, ani zwolnienia przycisku, gdy kursor wychodzi z okna z przyciskiem wciśniętym, a przycisk jest puszczony poza nim. Okno nie ma przechwycenia myszy na czas przytrzymania, więc wiadomości myszy poza oknem trafiają gdzie indziej. Serię kończy dopiero pierwszy ruch nad oknem z puszczonym przyciskiem (poprawka DW-246 z 11.16). Testy okna podają `Leave` i ruch ręcznie, więc tej kolejności zdarzeń nie widzą (DW-280).

## Acceptance Criteria

1. **Wyjście kursora kończy serię** (CAP-9; AD-8, „Przytrzymanie w `osk`”)
   **Given** seria „Usuń” z przytrzymanego przycisku myszy i zaczep zdjęty
   **When** kursor wychodzi z okna OSK z przyciskiem wciąż wciśniętym
   **Then** seria kończy się najpóźniej jeden interwał serii po wyjściu, a pole traci najwyżej jeden znak po wyjściu
2. **Puszczenie poza oknem kończy serię** (CAP-9)
   **Given** seria „Usuń” i kursor poza oknem OSK
   **When** przycisk jest puszczony poza oknem, a kursor nie wraca do okna
   **Then** seria nie trwa dalej (żadnego `oskPointerApplied` `hold` `deleted` po puszczeniu), także bez powrotu kursora i bez czekania na 60 s
3. **Przytrzymanie w oknie działa jak dotąd** (ticket 8.16)
   **Given** kursor w oknie OSK przez cały czas
   **When** przycisk jest przytrzymany na „Usuń”, a potem puszczony w oknie
   **Then** seria startuje po tym samym opóźnieniu, idzie w tym samym interwale i kończy się przy puszczeniu, jak przed zmianą
4. **Testy pokrywają defekt**
   **Given** `dotnet test` na bieżącej maszynie
   **When** biegnie
   **Then** test z kolejnością zdarzeń z Reproduction (wciśnięcie, wyjście bez `MouseLeave`, puszczenie bez zwolnienia w oknie) pada na dzisiejszym kodzie i przechodzi po zmianie; testy przytrzymania z 8.16, 11.16 (DW-246) i 11.17 przechodzą
5. **Kontrola na żywo nie ma już linii znanego czerwonego kroku**
   **Given** `tools/check-osk-netflix.ps1` z `-StrictKnownRed` na bieżącej maszynie, według zasad konta epiki
   **When** biegnie
   **Then** kończy się kodem 0, podkrok 4.7e nie ma linii `KNOWN RED (DW-339)` ani rekordu `known-red`, a `tools/run-all-check-selftests.ps1` w 5.1 i 7 przechodzi z przypadkami `dw339-*` dopasowanymi do zielonego wyniku
6. **Albo: zmiana nie jest potrzebna, z dowodem**
   **Given** Reproduction
   **When** biegnie na obecnym kodzie
   **Then** seria już kończy się przy wyjściu i przy puszczeniu, albo raport był błędny (np. skutek samego wejścia syntetycznego), z dowodem w Notes; to zastępuje kryteria 1–5, a linia `KNOWN RED (DW-339)` znika z kontroli z tym powodem

## Boundaries

- Must not change: okno OSK się nie aktywuje (zero `oskWindowActivated`) i nie zabiera fokusu stronie (AD-9).
- Must not change: zaczep kursora od wejścia do okna i połykanie kliku poza oknem w `osk` (AD-8, EXPERIENCE „Pointer”).
- Must not change: `web/page`; kontrola pauzy nie biegnie, bo wpis jej nie dotyczy.
- Sposób końca serii wybiera budowa.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-player/epic-netflix-player.md, Notes 2026-11-27 (wyjątek od Boundaries)
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-8 („Przytrzymanie w `osk`”), AD-9 („Wskaźnik”)
- ux — _bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md, Interaction Primitives → Pointer, OSK
- ledger — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-339, DW-246, DW-279, DW-280

## Notes

- Decision (2026-11-27 (auto), Sofia, inception, ran on UM760): kryteria zatwierdzone w trybie auto; risk `medium`, bo seria kasuje tekst użytkownika, ale skutek jest rzadki; severity P2, bo obejściem jest powrót kursora do okna.
- Prawdziwy pilot-mysz potwierdza defekt i naprawę w zbiorczym odbiorze na UM760, bo wejście 11.17 było syntetyczne.
- Ścieżki kodu z rejestru: `src/MediaStation.App/Shell/OskWindow.xaml.cs` (`MouseLeave`, `PreviewMouseLeftButtonUp`, `RaisePointer`), `src/MediaStation.App/Shell/OskPanelController.cs` (`Pointer`, `Leave`, `Move`, `_hold`).
