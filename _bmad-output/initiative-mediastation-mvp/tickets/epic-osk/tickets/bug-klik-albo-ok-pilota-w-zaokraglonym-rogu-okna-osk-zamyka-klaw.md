---
id: 18
type: bug
title: "Klik albo OK pilota w zaokrąglonym rogu okna OSK zamyka klawiaturę"
parent: epic-osk
covers: [R5, R6, R4]
after: [19]
assignee: ""
refined: true
hitl: false
risk: high
severity: P2
---

# Klik albo OK pilota w zaokrąglonym rogu okna OSK zamyka klawiaturę

## Description

Na odbiorze UM760 (S27, uwaga 1) użytkownik przesunął kursor żyroskopu maksymalnie w górę i w prawo i wcisnął OK pilota: klawiatura się zamknęła, a kursor został nad miniaturką Netflixa. To samo stało się w S24 przy próbie kliku poza oknem. Klik poza OSK ma być połknięty, a klik w oknie ma zostać w OSK (R5), więc żadne naciśnięcie, gdy kursor jest w ramach clipu, nie może zdjąć fokusu z pola ani zamknąć klawiatury (R6, R4).

## Reproduction

Ran on UM760 (MEDIASTATION / F7BSI / EliteMini Series), build `1.0.0+4f2d5be`, odbiór 2026-11-14, pilot G20S Pro z żyroskopem (OK działa w trybie myszy jak lewy przycisk).

1. Otwórz OSK nad wyszukiwarką Netflixa (OK na polu).
2. Kursorem żyroskopu wejdź maksymalnie w górę i w prawo (kursor zatrzymuje się w prawym górnym rogu clipu).
3. Wciśnij OK pilota.

Faktycznie (log 22:30:21.374Z): `pageTextFocus active=false`, `oskClosed reason=textFocusLost`, `showId` 16, bez `oskActionApplied` ani `oskPointerApplied` w tej chwili (ostatni `oskActionApplied` 22:30:13.834Z). Oczekiwane: OSK zostaje otwarta, pole z fokusem, nic nie trafia do strony. Nie powtórzone poza odbiorem.

## Cause Hypothesis

Clip kursora to cały prostokąt okna OSK (`GetWindowRect`), a samo okno ma zaokrąglony region (promień panelu `rounded.tile`, przeliczony na skalę sceny i DPI). Punkt w rogu prostokąta leży w clipie, ale poza regionem okna, więc hook nie połyka kliku (połyka tylko poza clipem), a system kieruje go do okna pod spodem, czyli do Edge. Klik w stronę zdejmuje fokus z pola, strona wysyła `textFocus{false}`, a Orchestrator zamyka OSK z `textFocusLost` (decyzja DW-227). Panel nie dostaje kliku, więc nie ma wpisu wskaźnika. Druga możliwa droga: driver Netflixa zdejmuje fokus z pola, gdy ring nie stoi na polu.

## Acceptance Criteria

1. **Klik w ramach clipu nie trafia do strony** (R5, R6)
   **Given** otwarta OSK nad polem Netflixa
   **When** kursor stoi w dowolnym punkcie clipu, także w każdym z czterech rogów, i przychodzi klik myszy albo OK pilota w trybie myszy
   **Then** OSK zostaje otwarta, pole ma fokus, strona nie dostaje kliku, a log nie ma `textFocus{false}` ani `oskClosed`
2. **Klik na klawiszu dalej działa, klik poza clipem dalej połknięty** (R5)
   **Given** otwarta OSK
   **When** klik trafia w klawisz albo naprawdę poza clipem
   **Then** klawisz zatwierdza się jak w 8.6, a klik poza clipem jest połknięty (DW-220)
3. **Jeden fokus zostaje** (R4)
   **Given** kryterium 1
   **When** po kliku w róg użytkownik pisze dalej D-padem
   **Then** litery trafiają do pola, a ramka fokusu jest tylko na klawiszu OSK
4. **Testy i kontrola pokrywają defekt**
   **Given** `dotnet test` i `tools/check-osk-netflix.ps1` na bieżącej maszynie
   **When** biegną
   **Then** test na szwie hook → `PointerStroke` → `OnPointer` i okna OSK z klikiem w każdym rogu pada na dzisiejszym kodzie i przechodzi po zmianie; kontrola stawia kursor w każdym rogu clipu, klika `SendInput` i wymaga otwartej OSK, braku `textFocus{false}` i zera `oskWindowActivated`; nie dotyczy pola Netflixa tylko z przyczyn spoza kodu wymienionych we wpisie 4
5. **Albo: zmiana niepotrzebna, z dowodem**
   **Given** reprodukcja z kursorem w rogu clipu
   **When** biegnie na obecnym kodzie
   **Then** OSK zostaje otwarta, a przyczyna zamknięcia z odbioru jest inna i nazwana w Notes z dowodem; wtedy 1–4 nie obowiązują, a nowa przyczyna wraca do Sofii

## Boundaries

- Must not change: wskaźnik nigdy nie jest połykany poza klikiem poza OSK w trybie `osk` (AD-8); poza trybem `osk` wskaźnik bez zmian.
- Must not change: `textFocus{false}` celu przy otwartej OSK zamyka ją jak „Gotowe” (DW-227, AD-8); wpis zmienia tylko to, że klik w ramach clipu nie powoduje utraty fokusu.
- Must not change: okno OSK się nie aktywuje (`WS_EX_NOACTIVATE`, zero `oskWindowActivated`).

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md, R4, R5, R6
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-8 (`clipHwnd`, połykanie kliku), AD-9 („Wskaźnik”, „Panel OSK w WPF”)
- ledger — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-220, DW-227, DW-265
- acceptance — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk-um760-acceptance.md, S24, S27
- logs — `%LOCALAPPDATA%\MediaStation\logs\mediastation-2026-11-14.jsonl` 22:29:40–22:30:47Z na UM760 (poza repo)

## Notes

- Decision (2026-11-15 (auto), Sofia): ryzyko `high`: zamknięcie OSK w trakcie wpisywania i klik w obcą stronę pod klawiaturą; dotyczy każdej sesji z żyroskopem. Severity P2: obejściem jest D-pad.
- Decision (2026-11-15 (auto), Sofia): niezależny przegląd w osobnej sesji przed scaleniem (lekcja A6). Poza kryteriami przegląd sprawdza, że żadna inna droga kliku z OSK nie dociera do strony: krawędź okna przy skali 200%, chwila między pokazaniem okna a ustawieniem clipu oraz pokazanie rzędu wariantów, które zmienia wysokość okna.
- Decision (2026-11-15 (auto), Sofia): `after` na 19, bo bramki `check-osk-netflix.ps1` i `check-netflix-dpad.ps1` mają być wiarygodne przed tym wpisem.
- Note: wpis 15 (kursor po zamknięciu) idzie po tym wpisie, bo oba zmieniają drogę wskaźnika w oknie OSK.
