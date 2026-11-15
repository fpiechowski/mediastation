---
id: 25
type: story
title: "Przycisk Klawiatura otwiera i zamyka klawiaturę zawsze, także bez fokusu w polu tekstowym"
parent: epic-osk
covers: ["R8", "R6"]
after: [24]
assignee: ""
refined: true
hitl: false
risk: low
---

# Przycisk Klawiatura otwiera i zamyka klawiaturę zawsze, także bez fokusu w polu tekstowym

## Description

Przycisk Klawiatura (F2) ma otwierać klawiaturę i zamykać ją zawsze, także gdy żadne pole tekstowe nie ma fokusu. Dziś bez pola nic nie otwiera (`oskIgnored` `noTextFocus`) i działa tylko jako zamykanie. Zmienia to R8 i Done when 6 epiki.

## Acceptance Criteria

1. **Klawiatura bez pola otwiera się z przycisku**
   **Given** Given aplikacja `web` (np. Netflix) na pierwszym planie bez zgłoszonego `textFocus`
   **When** When Action `Keyboard` (F2, przycisk pilota)
   **Then** Then klawiatura otwiera się w trybie `osk` (`oskOpened`), bez `oskIgnored` (R8 po zmianie)
2. **Przycisk zamyka otwartą klawiaturę**
   **Given** Given klawiatura otwarta, z polem albo bez
   **When** When Action `Keyboard`
   **Then** Then klawiatura zamyka się (`reason=keyboard`) (R8, R6)
3. **Klawiatura otwarta bez pola nie znika sama i nie wycieka**
   **Given** Given klawiatura otwarta przyciskiem bez pola
   **When** When użytkownik naciska klawisze, a `textFocus` nie występuje
   **Then** Then klawiatura nie zamyka się przez `textFocusLost` (DW-227), a wpisane znaki zachowują się tak, jak zapisze EXPERIENCE (Sally); nie trafiają do innego okna ani do logów, Intents i view-modelu (R7)
4. **Tabela AD-8 i testy odpowiadają nowemu R8**
   **Given** Given testy bramki `Keyboard` z 8.3
   **When** When biegną po zmianie
   **Then** Then każdy wiersz (`web`, `moonlight`, `native`, `shell`, `osk`, z `textFocus` i bez) ma test zgodny z nowym brzmieniem R8, a Back, Home, „Gotowe” i D-pad działają po staremu

## Boundaries

- Must not change: otwarcie z `textFocus` (OK na polu, autofokus) i zamknięcie Back, Home, „Gotowe” (R1, R6).
- Must not change: okno OSK się nie aktywuje; wpisany tekst nie występuje w logach, Intents i view-modelu (R7, AD-13).
- Nie rozstrzygaj tu EXPERIENCE ani AD-8: zachowanie bez pola (dokąd trafia tekst, wygląd) zapisuje Sally, wiersz tabeli routingu Winston; wpis czeka na obu (`unknown`).

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md, R8, R6
- deferred-work.md, DW-286, DW-227, DW-17
- tickets/epic-osk/epic-osk-um760-acceptance-2.md, B14
- ux-mediastation/EXPERIENCE.md, Interaction Primitives → OSK (przycisk Klawiatura), Component Patterns → OSK
- architecture-mediastation/architecture-mediastation.md, AD-7 (`textFocus`), AD-8 (tabela routingu), AD-9, AD-13

## Notes

- Decision (2026-11-15 (auto), Sofia, ran on UM760 MEDIASTATION / F7BSI / EliteMini Series): R8 i Done when 6 epiki przepisane według słów użytkownika; „zawsze” znaczy „w każdej sytuacji”, także w `shell` (Sally rozstrzyga, czy `shell` bez pola ma sens w MVP).
- Note: R8 w `shell` mówił „w MVP nigdy” (brak `textFocus` Shella); nowy R8 ten przypadek zmienia, więc wpis może dotknąć AD-7 i AD-8 dla `shell`.
- Note: nowe DW z budowy idą od DW-290.
- Decision (2026-11-15 (auto), Sally, ran on UM760 MEDIASTATION / F7BSI / EliteMini Series): EXPERIENCE zapisane (Interaction Primitives → OSK → „Klawiatura bez pola”; DESIGN `osk-hint`), pełna lista w `description` wpisu 25 w `tickets.toml`. W skrócie: Klawiatura otwiera i zamyka OSK zawsze, także w `shell`; bez pola tekst nie trafia nigdzie, a panel pokazuje wskazówkę; pole, które pojawi się przy otwartej OSK, OSK przejmuje bez zamykania; na Netflixie `search` Klawiatura oddaje fokus polu wyszukiwania; `textFocusLost` (DW-227) zamyka tylko OSK z polem; zamknięcie OSK bez pola zostawia fokus na miejscu. `unknown` zostaje dla Winstona.
- Decision (2026-11-15 (auto), Winston, ran on UM760 MEDIASTATION / F7BSI / EliteMini Series): rozstrzygnięte w AD-8 „Klawiatura bez pola” (wiersz `Keyboard` tabeli routingu ze znacznikiem `[kierunek 8.25]`), AD-9 „Wskazówka bez pola” i AD-16, pełna lista w `description` wpisu 25 w `tickets.toml`; `unknown` zdjęte. W skrócie: `Keyboard` otwiera OSK zawsze; OSK bez pola ma `target` `none` i nie woła żadnego `TextSink`; późne `textFocus{true}` daje `SetOskTarget` na `web(appId)` bez zamykania; DW-227 zamyka tylko OSK z polem; na ekranie głównym snapshot niesie `shellOsk`, a Shell chowa fokus i zamyka AppMenu. Budowa NIE dotyka `web/page` (kontrola pauzy nie biegnie dla 8.25 bez nowej zgody), więc pole wyszukiwania na `search` i dokładny powrót ringu po OSK bez pola nad Netflixem przechodzą do DW-299 (kierunek strony w AD-8). Zmienia się Core, App (port i panel WPF) i `web/shell`.
