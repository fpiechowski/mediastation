---
id: 16
type: story
title: "Długi klik myszy otwiera warianty, a przytrzymane „Usuń” kasuje powtarzalnie"
parent: epic-osk
covers: [R15, R3, R5, R7]
after: [15]
refined: true
hitl: false
risk: medium
---

# Długi klik myszy otwiera warianty, a przytrzymane „Usuń” kasuje powtarzalnie

## Description

Na odbiorze UM760 (S27) użytkownik wybrał zmianę dwóch zachowań zapisanych w 8.5 i 8.6: z myszy albo żyroskopu nie da się otworzyć rzędu wariantów (DW-242), a przytrzymane „Usuń” kasuje tylko jeden znak (DW-241). Po zmianie długi klik działa jak long OK, a przytrzymane „Usuń” kasuje powtarzalnie, z OK i z kliku (R15). Przytrzymanie na „Gotowe” i literze bez wariantów dalej nic nie robi (S27 (d), F27).

## Requirements

Verify: testy modelu panelu i `dotnet test` pokrywają długi klik i powtarzanie „Usuń”; na bieżącej maszynie rozszerzony `tools/check-osk-netflix.ps1` pokazuje oba na polu Netflixa.

1. **Długi klik otwiera warianty** (R15, R3)
   **Given** otwarta OSK, kursor na klawiszu z wariantami (a c e l n o s z)
   **When** użytkownik trzyma przycisk myszy co najmniej tyle, ile wynosi próg long OK, i puszcza
   **Then** otwiera się rząd wariantów tej litery z fokusem na pierwszym wariancie, bez litery bazowej w polu; krótki klik dalej wpisuje literę, a klik na wariancie go wpisuje i zamyka rząd
2. **Przytrzymane „Usuń” kasuje powtarzalnie** (R15)
   **Given** pole z kilkoma znakami i fokus albo kursor na „Usuń”
   **When** użytkownik trzyma OK pilota albo przycisk myszy
   **Then** jeden znak znika od razu, a kolejne w tempie siatki powtarzania AD-8, aż do puszczenia; puszczenie, zamknięcie OSK, zmiana trybu i utracony key-up (siatka z wpisu 10) kończą kasowanie
3. **Reszta przytrzymań bez zmian** (R15)
   **Given** otwarta OSK
   **When** użytkownik przytrzymuje OK albo przycisk myszy na „Gotowe”, na literze bez wariantów albo na „Spacja” i „123”
   **Then** nic się nie dzieje, jak w S26; long OK na literze z wariantami działa jak w 8.5
4. **Log nie zdradza więcej niż dziś** (R7)
   **Given** przebieg z długim klikiem i powtarzanym kasowaniem
   **When** czyta się log aplikacji
   **Then** wpisy trybu `osk` mają tylko pola z listy 8.13 (`showId`, `typed`, `deleted`, `close`, `focusChanged`, czasy), a krok 8 `tools/check-osk-netflix.ps1` daje zera
5. **Testy i kontrola**
   **Given** `dotnet test` i `tools/check-osk-netflix.ps1` na bieżącej maszynie
   **When** biegną
   **Then** testy padają na dzisiejszym kodzie dla 1 i 2 i przechodzą po zmianie; kontrola: przytrzymany klik na `a` otwiera rząd, przytrzymane „Usuń” skraca `/search?q=` o więcej niż jeden znak, zero `oskWindowActivated`; nie dotyczy pola Netflixa tylko z przyczyn spoza kodu wymienionych we wpisie 4

## Boundaries

- Must not change: drżenie żyroskopu nie cofa fokusu (DW-245, S27 (a) „dobrze”); fokus pod kursorem tylko przy rzeczywistym ruchu (8.6).
- Must not change: jeden termin `long` w `InputHolds` (DW-223, wpis 10) i siatka `MaxRepeatHoldMs`.
- Must not change: zero tekstu w logach, Intents i Events (Constraints epiki).

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md, R15, R3, R5, R7
- ux — _bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md, Interaction Primitives → OSK, Pointer
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-8 (timing, siatka powtarzania, `long`), AD-9 („Wskaźnik”)
- ledger — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-241, DW-242, DW-264
- acceptance — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk-um760-acceptance.md, S26, S27

## Notes

- Decision (2026-11-15 (auto), Sofia): S27 (c) „zmienić” i (d) „zostawić nic” kolidują na „Usuń”; wygrywa (c), bo dotyczy właśnie „Usuń”, a (d) zostaje dla „Gotowe” i liter bez wariantów. Do uchylenia w następnym odbiorze.
- Decision (2026-11-15 (auto), Sofia): `after` na 15, bo oba zmieniają ścieżkę wskaźnika w oknie OSK; jeden tor.
- Decision (2026-11-15 (auto), Sofia): EXPERIENCE (Interaction Primitives → OSK) opisuje long OK, a nie długi klik ani powtarzanie „Usuń”; wpis nie czeka na Sally, bo źródłem R15 jest wybór użytkownika z S27. Budowa nie zmienia UX, tylko zapisuje w planie rozbieżność; dopisanie do EXPERIENCE zleca Orchestrator (Open w Notes epiki).
