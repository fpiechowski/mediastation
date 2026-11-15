---
id: 23
type: story
title: "Otwarcie klawiatury nie przesuwa kursora, a zamknięcie nie odsuwa go w róg, bez uruchamiania podglądu pod kursorem"
parent: epic-osk
covers: ["R14", "R5"]
after: [22]
assignee: ""
refined: true
hitl: false
risk: medium
---

# Otwarcie klawiatury nie przesuwa kursora, a zamknięcie nie odsuwa go w róg, bez uruchamiania podglądu pod kursorem

## Description

Użytkownik chce, żeby otwarcie klawiatury nie przesuwało kursora (dziś trafia on w okno klawiatury, często nad miniaturkę wyników, która zaczyna grać) i żeby zamknięcie nie odsuwało go w lewy górny róg (to dla niego obejście, nie rozwiązanie). Ma zostać zachowane: pod kursorem nie startuje podgląd miniaturki Netflixa (R14). Mechanizm tłumienia podglądu rozstrzyga architektura.

## Acceptance Criteria

1. **Otwarcie nie rusza kursora**
   **Given** Given klawiatura jest zamknięta, a kursor stoi w dowolnym punkcie ekranu, także nad miniaturką wyników
   **When** When klawiatura otwiera się (OK na polu, `Keyboard`, `textFocus`)
   **Then** Then położenie kursora tuż po otwarciu jest równe położeniu tuż przed (0 px) (R14)
2. **Zamknięcie nie rusza kursora**
   **Given** Given klawiatura otwarta, kursor w dowolnym miejscu
   **When** When zamyka się (Gotowe, Back, `Keyboard`, `textFocusLost`, Home)
   **Then** Then kursor jest tam, gdzie był tuż przed zamknięciem; nie jest odsuwany w róg (R14; wpis 24 dostaje tę regułę)
3. **Pod kursorem nie startuje podgląd**
   **Given** Given kursor nad miniaturką wyników w chwili otwarcia, w trakcie `osk` i po zamknięciu
   **When** When klawiatura się otwiera, jest otwarta i się zamyka
   **Then** Then strona pod kursorem nie dostaje najechania, które uruchamia podgląd (mechanizm wg decyzji Winstona, zapisanej w `description`); po ruchu fizyczną myszą lub żyroskopem po zamknięciu strona reaguje normalnie (R14)
4. **Reguły innych wpisów zostają albo są zmienione jawnie**
   **Given** Given testy bramki kliku 8.18 (róg poza regionem, klik poza clipem), przytrzymania myszy 8.16, pierwszego kliku po otwarciu 8.20 i przywrócenia 8.15
   **When** When biegną po zmianie
   **Then** Then przechodzą, a każda zmiana asercji wynikająca z decyzji Winstona jest wypisana w planie z powodem (A14 retro); klik poza oknem w `osk` dalej nie zamyka klawiatury (R5, R6)
5. **Testy i kontrola pokrywają zmianę**
   **Given** Given `dotnet test`, `tools/check-osk-netflix.ps1` i `tools/check-netflix-dpad.ps1` na bieżącej maszynie
   **When** When biegną
   **Then** Then test na prawdziwych `PointerInput`, `ClipCursorGate` i `InputPolicy` pada na HEAD sprzed wpisu i przechodzi po zmianie, a kontrole przechodzą z kodem 0 po dostosowaniu kroków 4 i 6

## Boundaries

- Must not change: klik poza oknem OSK w `osk` nie zamyka klawiatury ani nie dociera do strony (8.18, 8.20); fizyczna mysz zawsze działa; ruch kursora nigdy w callbacku hooka.
- Must not change: okno OSK się nie aktywuje (zero `oskWindowActivated`); fokus zostaje w polu (R1, R4).
- Nie rozstrzygaj tu architektury ani EXPERIENCE: decyzję o R5 i Done when 3 (clip w oknie) oraz o mechanizmie tłumienia podglądu podejmuje Winston, a Sally dopisuje EXPERIENCE (Pointer), jeśli zmienia się zachowanie widoczne dla użytkownika.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md, R14, R5
- deferred-work.md, DW-287, DW-263, DW-277
- tickets/epic-osk/epic-osk-um760-acceptance-2.md, część 2, B16–B22
- architecture-mediastation/architecture-mediastation.md, AD-8 (kursor w oknie, clip, odsunięcie po zamknięciu), AD-9 („Wskaźnik”), AD-6
- ux-mediastation/EXPERIENCE.md, Interaction Primitives → Pointer, Wejście (kursor ukryty)
- tickets/epic-osk/tickets/story-po-zamknieciu-osk-kursor-nie-uruchamia-podgladu-pod-soba.md (8.15)

## Notes

- Decision (2026-11-15 (auto), Sofia, ran on UM760 MEDIASTATION / F7BSI / EliteMini Series): zastrzeżenie użytkownika (DW-287) przyjęte jako zmiana wymagania R14; R5 i Done when 3 („kursor nie wychodzi poza okno OSK”) są z nim w napięciu i zostają w epice do decyzji Winstona; zapis w Notes epiki.
- Unknown: Winston (AD-8, AD-9, AD-6), potem Sally tylko jeśli EXPERIENCE (Pointer) się zmienia. Build lead deleguje Winstona przed budową (`fp-orchestrator`, „On a `blocked` handoff”), jego decyzja `(auto)` trafia do `description`, a `unknown` jest zdejmowane z wpisu.
- Note: DW-277 (odroczenie bez końca) i DW-263 (odsuwanie) mogą po tej zmianie stać się nieaktualne; budowa wpisuje to w `Update` rejestru, bez zamykania ich z góry.
- Decision (2026-11-15 (auto), Sofia): niezależny przegląd w osobnej sesji przed scaleniem, bo wpis zmienia wspólny stan 8.15, 8.18 i 8.20 (A14 retro).
- Note: nowe DW z budowy idą od DW-290.
- Decision (2026-11-15 (auto), Winston, ran on UM760 MEDIASTATION / F7BSI / EliteMini Series): rozstrzygnięte w AD-8 „Kursor stoi tam, gdzie go zostawiono” (odnośniki w AD-6 „Kursor” i AD-9 „Wskaźnik”) i w `description` wpisu 23 w `tickets.toml`; `unknown` zdjęte. W skrócie: produkt nie rusza kursora (bez `SetCursorPos`, odsunięcia i przywrócenia), clip zaczepia dopiero, gdy kursor wejdzie do zwężonego prostokąta okna, bramka kliku działa też przed zaczepem, a podgląd tłumi PageRuntime arkuszem `pointer-events` przy ukrytym kursorze i w `osk`. Zmienia się `web/page/runtime`, więc kontrola pauzy biegnie raz (krok 9b wyłączony, DW-230). Wpis 24 kończy się bez zmiany kodu.
