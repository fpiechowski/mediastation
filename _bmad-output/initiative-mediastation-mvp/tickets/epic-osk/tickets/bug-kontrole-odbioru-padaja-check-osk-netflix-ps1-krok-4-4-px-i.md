---
id: 19
type: bug
title: "Kontrole odbioru padają: `check-osk-netflix.ps1` krok 4 (4 px) i `check-netflix-dpad.ps1` krok 11 (klawisze w stronie)"
parent: epic-osk
covers: [R5, R13]
after: [13]
assignee: ""
refined: true
hitl: false
risk: medium
severity: P2
---

# Kontrole odbioru padają: `check-osk-netflix.ps1` krok 4 (4 px) i `check-netflix-dpad.ps1` krok 11 (klawisze w stronie)

## Description

Na odbiorze UM760 dwie bramki regresji epiki padły na tym samym kodzie, który przeszedł E2E 8.13: `tools/check-osk-netflix.ps1` tylko w kroku 4 (S1), `tools/check-netflix-dpad.ps1` w kroku 11, a nie w znanym kroku 13 (S2). Każdy kolejny wpis tej epiki używa obu kontroli jako bramki, więc ten wpis idzie pierwszy: ustala, czy to błąd produktu, czy kontroli, i naprawia go albo opisuje z dowodem (DW-267).

## Reproduction

Ran on UM760 (MEDIASTATION / F7BSI / EliteMini Series), `master` `4f2d5be` (kod produktu `2531aac`), 2026-11-14, przy zamkniętym produkcie, bez dotykania pilota według planu (użytkownik miał w ręku pilota z żyroskopem i mysz).

1. `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1`: exit 1, jeden problem: `cursor: an absolute move to the center of the window landed 4 px away; the injected coordinates and GetCursorPos disagree` (próg 3 px); reszta kroków 1–8 zielona, krok 8 zera (`osk-netflix-evidence-20261114-201812`).
2. `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1`: exit 1, `before-search: the page saw keydown x8 [other x8; isTrusted 8; field 0; repeat 0; modifiers none]` i to samo w `before-fresh-search`; krok 13 zielony (`netflix-dpad-evidence-20261114-202156`).

Oczekiwane: obie kontrole kod 0, jak w E2E 8.13.

## Cause Hypothesis

Krok 4: ruch idzie przez `mouse_event` z normalizacją 0–65535 w wątku per-monitor; błąd zaokrąglenia przy 3840 px to najwyżej ok. 1 px, a pomyłka przestrzeni logicznej i fizycznej dałaby pół ekranu, więc 4 px wskazuje raczej ruch kursora z innego źródła w ciągu 80 ms czekania (żyroskop pilota albo mysz w ręku) albo zmianę okna lub clipu między pomiarem a ruchem.

Krok 11: `before-search` sprawdza licznik keydown strony przed pracą z OSK, więc 8 klawiszy doszło w krokach 3–10 na `/browse`, a `before-fresh-search` widzi ten sam licznik tego samego dokumentu. Strzałki dla aplikacji `web` hook połyka w każdym trybie, więc do strony mogły dojść tylko, gdy foreground nie był rozpoznany jako zarządzany (hook ich nie połyka nad obcym oknem), albo z innego źródła niż hook (zaufane klawisze CDP kroku 8, klawisze z pilota użytkownika). Rozbicie `page-keys` w `measurements.jsonl` przebiegu powie, które klawisze i kiedy.

## Acceptance Criteria

1. **Przyczyna kroku 4 jest ustalona** (R5)
   **Given** produkt i `tools/check-osk-netflix.ps1` z `master` na bieżącej maszynie
   **When** kontrola biegnie co najmniej trzy razy bez dotykania pilota i myszy, a raz z ruchem kursora z innego źródła w kroku 4, jeśli da się go wywołać
   **Then** plan ma przesunięcie kroku 4 każdego przebiegu i przyczynę 4 px; przyczyna w produkcie (clip, okno) ma poprawkę z testem, który na niej pada, a przyczyna w kontroli ma poprawkę, która dalej wykrywa prawdziwy rozjazd przestrzeni współrzędnych (samotest z danymi syntetycznymi)
2. **Przyczyna kroku 11 jest ustalona** (R13, Done when 8)
   **Given** `tools/check-netflix-dpad.ps1` z `master` na bieżącej maszynie
   **When** kontrola biegnie co najmniej trzy razy bez dotykania pilota
   **Then** plan ma rozbicie klawiszy, które doszły do strony (rodzaj, krok, w którym doszły, owner foreground w tej chwili); klawisze przepuszczone przez produkt mają poprawkę z testem, który na niej pada; klawisze z kontroli albo z urządzenia użytkownika mają poprawkę kontroli, która je odróżnia, i problem kroku 11 nazywa krok, w którym doszły
3. **Albo: brak powtórzenia, z dowodem**
   **Given** trzy przebiegi każdej kontroli bez problemu
   **When** porażka z odbioru się nie powtarza
   **Then** DW-267 dostaje `Update` z wynikami przebiegów i najbardziej prawdopodobną przyczyną (np. ruch żyroskopu, klawisze pilota w ręku użytkownika), a następny plan odbioru dostaje warunek dla S1 i S2 (pilot odłożony, mysz bez ruchu); kod się nie zmienia
4. **Bramki zielone na końcu**
   **Given** zmiana tego wpisu (albo jej brak według 3)
   **When** biegną raz `tools/check-osk-netflix.ps1` i `tools/check-netflix-dpad.ps1`
   **Then** obie kończą się kodem 0, z krokiem 13 jako znanym niestałym krokiem tylko z nazwą i wpisem DW-262; „nie dotyczy” tylko z przyczyn spoza kodu wymienionych we wpisie 4

## Boundaries

- Must not change: próg kroku 4 nie rośnie bez dowodu, że rozjazd jest szumem pomiaru; kontrola dalej łapie rozjazd przestrzeni współrzędnych (DW-11, AD-9 „Pomiar [ticket 8.1]”).
- Must not change: połykanie strzałek dla `web` w każdym trybie (AD-8) i asercje kroków 12–17.
- Must not change: krok 13 (DW-262) zostaje obserwacją; ten wpis go nie naprawia.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md, R1, R5, Done when 3, 8
- acceptance — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk-um760-acceptance.md, S1, S2
- ledger — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-222, DW-226, DW-262, DW-267
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-8 (połykanie strzałek), AD-9 („Pomiar [ticket 8.1]”)
- logs — `osk-netflix-evidence-20261114-201812`, `netflix-dpad-evidence-20261114-202156` i `%TEMP%\ms-accept\s1-osk.log`, `s2-dpad.log` na UM760 (poza repo)

## Notes

- Decision (2026-11-15 (auto), Sofia): wpis pierwszy w kolejności remediacji, bo obie kontrole są bramkami wpisów 15, 16, 18 i sweepu; bez nich każda budowa kończy się porażką albo „nie dotyczy”.
- Decision (2026-11-15 (auto), Sofia): ryzyko `medium`: przyczyną może być produkt (klawisze w stronie poza trybem `osk`), a kontrola bez wiarygodnej bramki nie złapie regresji. Kontrola pauzy nie biegnie (DW-166).
- Note: dowody S1 i S2 są na UM760 poza repo; na innej maszynie wpis opiera się na nowych przebiegach, a plan to nazywa.
