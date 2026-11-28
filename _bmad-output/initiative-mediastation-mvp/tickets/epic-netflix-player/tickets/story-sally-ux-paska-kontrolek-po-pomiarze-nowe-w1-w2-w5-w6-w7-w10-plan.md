---
title: 'Sally: UX paska kontrolek po pomiarze — nowe W1, W2, W5, W6, W7, W10, wiersz tabeli, J5, czas chowania paska i mock paska z ringiem'
type: 'chore'
ticket: '2'
created: '2026-11-28'
status: 'ready-for-dev'
baseline_revision: 'f220056878e437ae2a8b941d17b6cf8e3a755c1b'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: ['{project-root}/_bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-player/tickets/spike-pomiar-paska-kontrolek-na-zywym-odtwarzaczu-niezaufany-klik-plan.md']
warnings: ['oversized']
deferred: []
---

<intent-contract>

## Intent

**Problem:** EXPERIENCE.md ma dla `watch` reguły W1–W10 bez paska kontrolek. Sekcja „Kierunek docelowy” opisuje pasek tylko jako kierunek, a jej warunek wstępny 3 (refinement UX) jest otwarty. Wpisy 3–9 potrzebują ostatecznych reguł paska, opartych na pomiarze 13.1.

**Approach:** Sally (`bmad-agent-ux-designer`, `bmad-ux` w trybie aktualizacji) zmienia EXPERIENCE.md według `## Wynik pomiaru` planu 13.1, dodaje wariant ringu w DESIGN.md tylko wtedy, gdy jest potrzebny, i robi mock `mockups/key-netflix-watch-bar.html`. Wpis nie zmienia kodu produktu.

## Boundaries & Constraints

**Always:**
- Machine: UM760 (`MEDIASTATION`, F7BSI, EliteMini Series), zidentyfikowana 2026-11-28 w planowaniu.
- Etap dev to NIE `bmad-build-auto`: to sesja Sally w worktree tego wpisu (decyzja epiki, Notes 2026-11-27). Zmiana idzie do repo przez merge Build leada.
- Diff zmienia tylko `_bmad-output/initiative-mediastation-mvp/ux-mediastation/` (EXPERIENCE.md, DESIGN.md jeśli trzeba, nowy mock) oraz ten plan.
- Każda nowa albo zmieniona reguła ma datę `2026-11-28` (albo datę sesji Sally) i `(auto)`.
- Zachowaj CRLF (EXPERIENCE.md, DESIGN.md i mocki mają CRLF). Commity po ścieżkach, po angielsku, bez push.
- Proza po polsku według ASD-STE100 (`_bmad/custom/languages.toml`).

**Never:**
- Nie zmieniaj kodu (`web/`, `src/`, `tools/`), architektury, pliku epiki, `tickets.toml` ani `deferred-work.md`.
- Nie dodawaj zaufanych klawiszy: lista AD-1 (`Space`, `ArrowLeft`, `ArrowRight`) zostaje (W2). Pomiar nie znalazł kontrolki „tylko klawiatura”, więc wpis nie prosi wpisu 3 o poprawkę AD-1.
- Bez żywego przebiegu i bez Netflixa: wpis dokumentu. Etap E2E: nie dotyczy (wpis bez kodu i bez żywego przebiegu).
- Nie usuwaj sekcji „Kierunek docelowy”: zostaje jako historia z odnośnikiem do nowych reguł.

</intent-contract>

## Code Map

- `_bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md` -- reguły do zmiany: tabela kontekstów `watch` (linie 199–205), W1–W10 (207–218), tabela Back (222–225), wiersz „Panel dźwięku i napisów otwarty” w Powierzchniach (175), Model fokusu na `/watch` (184), J5 (332–343), Deferred o prędkości (372–373), „Kierunek docelowy” (375–387), Accessibility Floor (268). W3, W4, W8, W9 zostają.
- `_bmad-output/initiative-mediastation-mvp/ux-mediastation/DESIGN.md` -- `focus-ring-injected` (139), `focus-ring-injected-inset` (147), notatki (468–469). Nowy wariant tylko wtedy, gdy ring na przycisku 44×44 albo na osi czasu go wymaga (np. inny kontrast na tle obrazu).
- `_bmad-output/initiative-mediastation-mvp/ux-mediastation/mockups/key-netflix-search-osk.html` -- wzór mocka (CRLF, bez `<script>`); nowy mock w tym samym stylu.
- Plan 13.1 `## Wynik pomiaru` (linie 120–186) -- jedyne wejście pomiarowe.

## Tasks & Acceptance

**Execution:**
- [ ] `_bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md` -- nowe W1, W2, W5, W6, W7, W10; wiersz „Pasek kontrolek widoczny” w tabeli kontekstów i w tabeli Back; J5 kroki 2 i 5; czas chowania paska bez klawisza; `repeat` na osi czasu; lista kontrolek z ringiem i bez ringu (każda kontrolka z tabeli 13.1, z powodem przy „bez ringu”); wpis Deferred o prędkości przeniesiony do reguł paska; „Kierunek docelowy” z odnośnikiem; spójne miejsca z Code Map (Powierzchnie, Model fokusu, Accessibility Floor) -- warunek wstępny 3.
- [ ] `_bmad-output/initiative-mediastation-mvp/ux-mediastation/DESIGN.md` -- wariant ringu paska, jeśli potrzebny; inaczej bez zmian i powód w Implementation Notes -- ring W9 na pasku.
- [ ] `_bmad-output/initiative-mediastation-mvp/ux-mediastation/mockups/key-netflix-watch-bar.html` (nowy) -- pasek Netflixa z ringiem na kontrolce i otwarty panel z ringiem na pozycji; odnośnik z EXPERIENCE -- ilustracja dla wpisów 6–8.
- [ ] ten plan, `## Implementation Notes` -- decyzje (auto) Sally, maszyna, wynik weryfikacji.

**Acceptance Criteria:**
- Given diff wpisu względem `baseline_revision`, when `git diff --stat`, then zmienione są tylko pliki w `ux-mediastation/` i ten plan, a liczba zmienionych linii EXPERIENCE.md i DESIGN.md jest mniejsza niż liczba linii pliku (CRLF zachowany).
- Given nowa EXPERIENCE.md, when czytasz Interaction Primitives → „Odtwarzacz Netflixa (`watch`)”, then W1, W2, W5, W6, W7, W10, wiersz „Pasek kontrolek widoczny” (tabela kontekstów i tabela Back), czas chowania paska i `repeat` osi czasu są tam, każde z datą i `(auto)`, a J5 kroki 2 i 5 prowadzą przez pasek.
- Given tabela kontrolek paska z planu 13.1 (13 wierszy: `control-nav-back`, `control-flag`, `control-play-pause-play`, `control-play-pause-pause`, `control-back10`, `control-forward10`, `control-volume-*`, `control-next`, `control-episodes`, `control-audio-subtitle`, `control-speed`, `control-fullscreen-enter`, oś czasu), when szukasz każdej w EXPERIENCE, then każda ma ring albo „bez ringu” z powodem.
- Given W6 w nowej EXPERIENCE, when czytasz łańcuch, then brzmi: nakładka przerywająca > panel > pasek > przycisk pominięcia > oglądanie.
- Given mock, when otwierasz go w Edge headless (polecenie w Verification), then stderr nie ma linii `CONSOLE` z błędem ani błędu ładowania zasobu.

## Design Notes

Fakty z pomiaru 13.1, które reguły muszą uwzględnić (Sally decyduje brzmienie):
- Schowany pasek nie ma w DOM żadnego `control-*` ani osi czasu. Pasek wraca po ruchu wskaźnika na `player` i chowa się ok. 2,5 s po ostatnim zdarzeniu (2561–2887 ms, przy grze i pauzie). Ruch co ≤1 s trzyma go dowolnie długo. Zdarzenia opuszczenia nie chowają go wcześniej. Czas chowania paska z ringiem bez klawisza to decyzja Sally; jeśli nie ma lepszego powodu, rekomendacja to 5 s (więcej niż 2,5 s Netflixa, bo pilot jest wolniejszy niż mysz).
- Niezaufany `click()` działa na: play, pauza, −10 s (−10 do −14 s), +10 s (+7 do +9,5 s), odcinki, dźwięk i napisy, prędkość, zgłoś problem i na 5 pozycjach prędkości.
- Głośność: `click()` na `control-volume-*` przełącza wyciszenie I otwiera panel. Najechanie otwiera panel bez zmiany głośności. Reguła OK na głośności musi więc mówić, czy OK otwiera panel bez wyciszenia (rekomendacja) i co robią ↑/↓ w pionowym suwaku (wartość = pozycja naciśnięcia; krok to decyzja Sally).
- Oś czasu: naciśnięcie w punkcie osi ustawia pozycję. ←/→ na osi czasu to zaufane klawisze AD-1, więc ±10 s działa jak przy oglądaniu; `repeat` (przytrzymanie) to decyzja Sally.
- `control-fullscreen-enter` nie reaguje na nic (pełny ekran wymaga gestu): bez ringu. `control-nav-back` wychodzi z `watch` i ma własny klawisz Back: rekomendacja bez ringu. `control-flag`: „Kierunek docelowy” daje „bez ringu”.
- `control-next` i pozycje panelu odcinków nie były klikane (inny odcinek na koncie). Pozycje odcinków mają tylko `onPointerDown`. Reguła UX może dać im ring; sposób kliknięcia należy do wpisu 3 (Winston), a sprawdza go Vitest.
- Żadna kontrolka nie przyjmuje tylko klawiatury.

## Verification

**Commands:**
- `git diff --stat f220056878e437ae2a8b941d17b6cf8e3a755c1b -- . ':!_bmad-output/initiative-mediastation-mvp/ux-mediastation' ':!_bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-player/tickets/story-sally-ux-paska-kontrolek-po-pomiarze-nowe-w1-w2-w5-w6-w7-w10-plan.md'` -- expected: pusty wynik.
- `git diff --stat f220056878e437ae2a8b941d17b6cf8e3a755c1b -- _bmad-output/initiative-mediastation-mvp/ux-mediastation` -- expected: EXPERIENCE.md i DESIGN.md bez zmiany całego pliku; nowy mock.
- `grep -c $'\r$'` i `wc -l` na EXPERIENCE.md, DESIGN.md i mocku -- expected: obie liczby równe (CRLF).
- `"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe" --headless=new --disable-gpu --user-data-dir=%TEMP%\ms-mock-check --enable-logging=stderr --v=0 --dump-dom file:///<ścieżka mocka>` -- expected: DOM na stdout, w stderr brak `CONSOLE` z błędem i brak `ERR_FILE_NOT_FOUND`. Katalog `--user-data-dir` tymczasowy, nigdy `profiles\`.

**Manual checks:**
- Lista z trzeciego AC: każda z 13 kontrolek ma w EXPERIENCE ring albo „bez ringu” z powodem.
- Sprawdzenie z `verify` wpisu: `bmad-review` (soczewki prose i structure) na diffie bez znalezisk do poprawy. Uruchamia je Ticket lead jako etap review po etapie Sally.

**E2E (fp-e2e stage):**
- Nie dotyczy: wpis bez kodu produktu i bez żywego przebiegu (decyzja epiki, Notes 2026-11-27).

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Auto Run Result

2026-11-28, Plan 13.2, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). `bmad-build-auto` (trasa `full`, `pinned`) zatrzymał się po planowaniu ze statusem `ready-for-dev`. Plan przeszedł bramkę READY FOR DEVELOPMENT. Etap dev to sesja Sally (`bmad-agent-ux-designer`, `bmad-ux` w trybie aktualizacji), nie `bmad-build-auto`. Ostrzeżenie `oversized`: plan ma więcej niż 1600 tokenów, bo niesie fakty pomiaru 13.1 dla Sally.
