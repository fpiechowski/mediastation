---
id: 20
type: bug
title: "Pierwszy klik po ponownym otwarciu OSK przechodzi do strony, gdy odroczone przywrócenie kursora zostawia clip pusty"
parent: epic-osk
covers: [R5, R6]
after: [15, 18]
assignee: ""
refined: true
hitl: false
risk: high
severity: P2
---

# Pierwszy klik po ponownym otwarciu OSK przechodzi do strony, gdy odroczone przywrócenie kursora zostawia clip pusty

## Description

Retro rundy 3 (R3-F17, remediacja R3-R1, `04f967f`): po zamknięciu OSK pilotem kursor jest odsunięty (`_parkedAt`), a po ponownym otwarciu pierwszy klik może przejść do strony pod klawiaturą i zamknąć ją (`textFocusLost`), czyli objaw DW-265, który 8.18 usunęło i który użytkownik odrzucił w S27. Klik poza oknem OSK w `osk` ma być połykany, a klik w oknie ma zostać w OSK (R5), więc nic nie może zdjąć fokusu z pola ani zamknąć klawiatury (R6, R4). To regresja łatki przeglądu 8.15 (`0718870`) wobec bramki kliku 8.18, nie nowa funkcja.

## Reproduction

Ścieżkę przeczytano w kodzie na `b77f978` (retro, bez żywego przebiegu).

1. OSK otwarta nad polem Netflixa; Back albo „Gotowe” z pilota zamyka OSK, a synchronizacja poza hookiem odsuwa kursor do (2,2).
2. OSK otwiera się znowu (`Keyboard` albo `textFocus`); synchronizacja routingu mierzy okno, które jeszcze się nie pokazało (`WindowOskPort.OnShow` biegnie z kolejki portu na wątku okna), więc clip i przywrócenie kursora czekają na następne zdarzenie.
3. Pierwszym zdarzeniem myszy jest wciśnięcie lewego przycisku (OK pilota w trybie myszy żyroskopu, albo mysz w spoczynku).

Ścieżka: `ClipCursorGate.Apply(..., inPointerHook: true)` zastaje `Current == null`, woła `Defer()` i zwraca `Unchanged` bez `ClipCursor` (`ClipCursorGate.cs:191-196`); hook podaje polityce `_pointer.Clip`, czyli `_clipGate.Current` = `null` (`PointerInput.cs:93`, `InputHub.cs:381-383`); `outsideClip` wymaga `clip is { } rectangle` (`InputPolicy.cs:390-392`), więc wciśnięcie dostaje `PassDecision`, a reguła regionu 8.18 (`LandsOnWindow == false`) nie działa. Klik przechodzi do strony w (2,2), `mousedown` zdejmuje fokus z pola, a `textFocusLost` zamyka OSK. Luka trwa do timera `CursorSyncTimerId` (ok. 10–16 ms od pierwszego zdarzenia myszy); `Keyboard` z pilota jako HID nie woła `SyncClip`. Odroczenie nie sprawdza, czy przywrócenie nastąpi (`_parkedAt` nie wygasa, DW-277). Test `ClipCursorGateTests.cs:993` sprawdza tylko, że `Current` jest `null` po odroczeniu, a krok 7 `check-osk-netflix.ps1` zamyka OSK i nie klika od razu po ponownym otwarciu. Pewność: ścieżka od hooka do decyzji potwierdzona; że okno jest jeszcze niewidoczne i że pierwszym zdarzeniem jest wciśnięcie, prawdopodobne, nie zmierzone.

## Acceptance Criteria

1. **Pierwsze wciśnięcie po odroczonym przywróceniu jest oceniane bramką kliku** (R5, R6)
   **Given** kursor odsunięty po zamknięciu OSK i nowy wiersz `osk`, w którym przywrócenie i clip są odroczone z callbacku hooka
   **When** pierwszym zdarzeniem w hooku jest `WM_LBUTTONDOWN` w punkcie odsunięcia, poza oknem OSK
   **Then** decyzja to `Swallow`, a zwolnienie tego przycisku jest połknięte; do strony nie dociera ani wciśnięcie, ani zwolnienie
2. **Wciśnięcie w oknie zostaje w OSK** (R5)
   **Given** ten sam stan
   **When** wciśnięcie ląduje w regionie okna OSK
   **Then** przechodzi do panelu jak w 8.6 i 8.18
3. **Odroczenie tylko wtedy, gdy przywrócenie naprawdę nastąpi** (R5)
   **Given** `ClipCursorGate` w callbacku hooka
   **When** nie ma okna, które da się zmierzyć, albo przywrócenie nie nastąpi
   **Then** odroczenie nie zostaje bez końca (nie wystarcza `_parkedAt`, DW-277); a gdy nastąpi, kursor nigdy nie jest ruszany w callbacku hooka, a przywrócenie jest przed `ClipCursor` (8.15 bez zmian)
4. **Reguły innych wpisów na wspólnym stanie dalej działają** (A14 retro)
   **Given** nowa gałąź odroczenia
   **When** biegną testy bramki kliku 8.18 (róg poza regionem, klik poza clipem), przytrzymania myszy 8.16 i przywrócenia 8.15
   **Then** wszystkie przechodzą, a test z kryterium 1 pada na `b77f978`
5. **Testy i kontrola pokrywają defekt**
   **Given** `dotnet test` i `tools/check-osk-netflix.ps1` na bieżącej maszynie
   **When** biegną
   **Then** test na prawdziwych `PointerInput` i `ClipCursorGate` (nie na atrapach) pada na dzisiejszym kodzie i przechodzi po zmianie; krok 7 kontroli po każdej rundzie otwiera OSK znowu i od razu, bez ruchu, klika w punkcie odsunięcia, i wymaga otwartej OSK, `pageClicks 0` i braku `textFocusLost`; potem `check-osk-netflix.ps1` i `check-netflix-dpad.ps1` raz, obie z kodem 0

## Boundaries

- Must not change: ruch kursora nigdy w callbacku hooka; przywrócenie przed `ClipCursor` (8.15).
- Must not change: wskaźnik nigdy nie jest połykany poza klikiem poza OSK w `osk`; poza `osk` bez zmian (AD-8).
- Must not change: `textFocus{false}` celu przy otwartej OSK zamyka ją jak „Gotowe” (DW-227); okno OSK się nie aktywuje (zero `oskWindowActivated`).
- Must not change: `web/page`; kontrola pauzy nie biegnie.
- Sposób (np. polityka dostaje zmierzony prostokąt odroczonego clipu zamiast `null`, albo odroczenie dotyczy tylko ruchu, a wciśnięcie zakłada clip od razu) wybiera budowa.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md, R4, R5, R6
- retro — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk-retrospective.md, R3-F17, R3-R1, A14
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-8 (klik poza oknem OSK w `osk` jest połykany), AD-9 („Wskaźnik”)
- ledger — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-265, DW-276, DW-277
- acceptance — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk-um760-acceptance.md, S27

## Notes

- Decision (2026-11-15 (auto), Sofia, ran on UM760 MEDIASTATION / F7BSI / EliteMini Series): R3-F17 nie jest odroczone (DW), bo to objaw DW-265 odrzucony przez użytkownika w S27; idzie do remediacji przed odbiorem.
- Decision (2026-11-15 (auto), Sofia): ryzyko `high`, severity P2: zamknięcie OSK w trakcie wpisywania i klik w obcą stronę; obejściem jest D-pad albo odczekanie ok. 16 ms po otwarciu.
- Decision (2026-11-15 (auto), Sofia): niezależny przegląd w osobnej sesji przed scaleniem (lekcja A6); przegląd sprawdza też, czy inne gałęzie odroczenia (DW-276, DW-277) nie zostawiają tej samej luki.
- Decision (2026-11-15 (auto), Sofia): `after` na 15 i 18, bo wpis zmienia wspólny stan odroczenia 8.15 wobec bramki 8.18. Budowa sama poprawia AD-8 według „Zmiany AD w budowie”, bo to wykonanie zapisanej reguły „klik poza oknem OSK w `osk` jest połykany”.
- Note: A14 retro (łatka przeglądu z nową gałęzią na wspólnym stanie dostaje test reguł innych wpisów) to kryterium 4 tego wpisu; procesowo należy do Smithy'ego (`fp-orchestrator` `references/ticket.md`).
- Note: kontrola pauzy nie biegnie, bo `web/page` bez zmian. Nowe DW z budowy idą od DW-284.
