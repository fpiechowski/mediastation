---
title: 'Sally: UX paska kontrolek po pomiarze — nowe W1, W2, W5, W6, W7, W10, wiersz tabeli, J5, czas chowania paska i mock paska z ringiem'
type: 'chore'
ticket: '2'
created: '2026-11-28'
status: built
baseline_revision: 'f220056878e437ae2a8b941d17b6cf8e3a755c1b'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: ''
review_source: ''
lenses_ran: ['structure', 'prose']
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
- [x] `_bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md` -- nowe W1, W2, W5, W6, W7, W10; wiersz „Pasek kontrolek widoczny” w tabeli kontekstów i w tabeli Back; J5 kroki 2 i 5; czas chowania paska bez klawisza; `repeat` na osi czasu; lista kontrolek z ringiem i bez ringu (każda kontrolka z tabeli 13.1, z powodem przy „bez ringu”); wpis Deferred o prędkości przeniesiony do reguł paska; „Kierunek docelowy” z odnośnikiem; spójne miejsca z Code Map (Powierzchnie, Model fokusu, Accessibility Floor) -- warunek wstępny 3.
- [x] `_bmad-output/initiative-mediastation-mvp/ux-mediastation/DESIGN.md` -- wariant ringu paska, jeśli potrzebny; inaczej bez zmian i powód w Implementation Notes -- ring W9 na pasku.
- [x] `_bmad-output/initiative-mediastation-mvp/ux-mediastation/mockups/key-netflix-watch-bar.html` (nowy) -- pasek Netflixa z ringiem na kontrolce i otwarty panel z ringiem na pozycji; odnośnik z EXPERIENCE -- ilustracja dla wpisów 6–8.
- [x] ten plan, `## Implementation Notes` -- decyzje (auto) Sally, maszyna, wynik weryfikacji.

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

2026-11-28, Sally 13.2 (`bmad-agent-ux-designer`, `bmad-ux` w trybie aktualizacji, headless), ran on UM760 (`MEDIASTATION`, F7BSI, EliteMini Series; sprawdzone poleceniem z AGENTS.md na początku sesji). Wejście: `## Wynik pomiaru` planu 13.1. Bez Netflixa i bez żywej maszyny.

Decyzje (auto), wszystkie w EXPERIENCE.md z datą 2026-11-28 i `(auto)`, a w memlogu `ux-mediastation/.memlog.md`:
1. Kontrolki z ringiem: oś czasu (poziom górny) i rząd play/pauza, głośność, następny odcinek, odcinki, dźwięk i napisy, prędkość. Bez ringu: `control-nav-back` (to samo daje Back), `control-flag` (zgłoszenie problemu poza pilotem, zostaje w Deferred), `control-fullscreen-enter` (nie reaguje, kiosk zawsze na pełnym ekranie), `control-back10` i `control-forward10` (ta sama akcja to ←/→ przy oglądaniu i na osi czasu; rząd ma mniej kroków). Tabela 12 wierszy w W10 pokrywa 13 wierszy tabeli 13.1 (play i pauza w jednym wierszu, oba `data-uia`).
2. Pomiar nie znalazł kontrolki tylko z klawiaturą, więc nie ma prośby o poprawkę AD-1 dla 13.3 (W2).
3. Czas chowania paska z ringiem: 5 s bez klawisza (rekomendacja planu; Netflix 2,5 s, pilot wolniejszy niż mysz). Przy otwartym panelu brak licznika (W11).
4. Oś czasu: ←/→ ±10 s zaufanymi klawiszami AD-1, `repeat` powtarza krok przy każdym zdarzeniu, bez przyspieszenia; w rzędzie `repeat` nic nie robi. ←/→ na osi czasu: W11; OK na osi czasu pauzuje i wznawia: W1.
5. Głośność: OK otwiera panel bez zmiany wyciszenia; ↑/↓ krok 10 %, przytrzymanie (`repeat`) powtarza krok, bez wyciszenia z pilota (W3).
6. Pamięć ostatniej kontrolki: dopóki strona pokazuje ten tytuł; nowy tytuł i przeładowanie ją czyszczą (W1).
7. W6: nakładka > panel > pasek > przycisk pominięcia > oglądanie.
8. Nowe W11 (czas chowania i oś czasu) zamiast dopisywania do W10.
9. DESIGN.md bez zmian: ring na przyciskach 44×44 i na osi czasu to `focus-ring-injected` (biały pas i ciemny pas, na każdym tle obrazu jeden z nich ma kontrast ≥ 3:1 wobec tła), a w przewijanej liście panelu `focus-ring-injected-inset`. Nowy wariant nie jest potrzebny.
10. „Kierunek docelowy” zostaje jako historia z akapitem, który odsyła do W1–W11. Wiersz Deferred o pasku usunięty, wiersz o prędkości zmieniony: prędkość weszła do W3 i W10, zgłoszenie problemu zostaje.

Otwarte do 13.3 (Winston), zapisane w EXPERIENCE.md → Handoff do architektury: jak driver otwiera panel głośności bez `click()` (niezaufany `click()` przełącza wyciszenie) i jak wybiera pozycję odcinka (tylko `onPointerDown`).

Weryfikacja (UM760, 2026-11-28):
- Zakres: `git diff --stat f220056 -- . ':(exclude)…ux-mediastation' ':(exclude)<ten plan>'` pusty. W `ux-mediastation/`: EXPERIENCE.md 86 linii zmienionych (57+/29−) z 496, `.memlog.md` +5, nowy mock 148 linii. DESIGN.md bez zmian.
- CRLF: EXPERIENCE.md 496 linii i 496 znaków CR; mock 148 i 148; ten plan CRLF.
- Mock w Edge headless (`--headless=new --disable-gpu --user-data-dir=%TEMP%\ms-mock-check-132`, katalog usunięty po przebiegu, lokalny plik): `--dump-dom` dał 10 714 bajtów DOM, w stderr brak `CONSOLE` i brak `ERR_FILE_NOT_FOUND`. Przebiegi `--screenshot` i drugi `--dump-dom` po poprawce notatki pokazały tylko wpisy `CONSOLE` wbudowanego rozszerzenia Edge (`chrome-extension://ndcpkimcihhghdcddljkfmmjccdmcmof`, `[ProtocolLaunch]`) i `runtime.lastError: The browser is shutting down` przy zamykaniu, bez źródła w mocku. Zrzut 1920×2164 obejrzany: pasek z ringiem na dźwięku i napisach, panel z ringiem inset na pozycji „Polski”.
- Ręcznie: 13 kontrolek z tabeli 13.1 ma w W10 ring albo „bez ringu” z powodem. W6 brzmi według AC.
- `bmad-review` (prose, structure) na diffie: nie uruchomione tutaj; uruchamia je Ticket lead jako etap review (Verification → Manual checks).
- E2E: nie dotyczy (wpis bez kodu produktu i bez żywego przebiegu, decyzja epiki, Notes 2026-11-27).

## Plan Change Log

## Review Triage Log

## Auto Run Result

2026-11-28, Plan 13.2, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). `bmad-build-auto` (trasa `full`, `pinned`) zatrzymał się po planowaniu ze statusem `ready-for-dev`. Plan przeszedł bramkę READY FOR DEVELOPMENT. Etap dev to sesja Sally (`bmad-agent-ux-designer`, `bmad-ux` w trybie aktualizacji), nie `bmad-build-auto`. Ostrzeżenie `oversized`: plan ma więcej niż 1600 tokenów, bo niesie fakty pomiaru 13.1 dla Sally.

2026-11-28, Sally 13.2 (dev), ran on UM760. EXPERIENCE.md: nowe W1, W2, W5, W6, W7, W10, nowe W11 (czas chowania 5 s, `repeat` osi czasu), wiersz „Pasek kontrolek widoczny” w tabeli kontekstów i w tabeli Back, J5 kroki 2 i 5, tabela 13 kontrolek z ringiem albo bez ringu z powodem, Deferred o prędkości przeniesiony, „Kierunek docelowy” jako historia. Nowy mock `mockups/key-netflix-watch-bar.html` (Edge headless bez błędów konsoli strony). DESIGN.md bez zmian (powód w Implementation Notes, 9). Commit `8f99213`. Bez prośby o poprawkę AD-1. Status planu: `built`; następny etap: review (`bmad-review`, prose i structure).

## Verification checks

Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series; sprawdzone poleceniem z AGENTS.md). HEAD: `cfe3476213f960ac987b4e225a8977b7a8df9a5c`. Czas: 2026-11-28 02:00. Wpis dokumentu: sprawdzenie przez czytanie diffu i przebieg mocka w Edge headless.

| Punkt verify / AC | Polecenie lub czynność | Wynik | Dowód |
|---|---|---|---|
| Diff tylko w `ux-mediastation/` i plan | `git diff --stat f220056 -- . ':(exclude)<ux-mediastation>' ':(exclude)<plan>'` | pass | Wynik pusty, kod wyjścia 0. W `ux-mediastation/`: EXPERIENCE.md 86 linii zmienionych z 496, `.memlog.md` +5, nowy mock 148 linii; DESIGN.md bez zmian. |
| CRLF zachowany | Liczba bajtów CR i LF w czterech plikach | pass | EXPERIENCE.md 496/496, DESIGN.md 547/547, mock 148/148, plan 126/126. Diff nie zmienia całego pliku (EXPERIENCE.md: 86 z 496 linii). |
| Reguły W1, W2, W5, W6, W7, W10, wiersz „Pasek kontrolek widoczny” (tabela kontekstów i tabela Back), J5, czas chowania, `repeat` osi czasu, każde z datą i `(auto)` | Czytanie EXPERIENCE.md: W1 (l. 210), W2 (214), W5 (220), W6 (221), W7 (222), W10 (226), W11 (244, czas chowania 5 s i `repeat`), wiersze l. 175, 204, 251, J5 kroki 2 i 5 (l. 364, 367) | pass | Każda z tych reguł ma w linii `2026-11-28` i `(auto)`. W9 (zmieniona, l. 225) ma tylko starsze `(auto)`; W9 nie jest na liście `verify`, uwaga niżej. |
| Każda kontrolka z tabeli 13.1 ma ring albo „bez ringu” z powodem | Czytanie tabeli W10 (12 wierszy) | pass | Wstecz, zgłoś problem, −10 s, +10 s, pełny ekran: „bez ringu” z powodem. Oś czasu, play/pauza (oba `data-uia`), głośność, następny, odcinki, dźwięk i napisy, prędkość: ring. Razem 13 kontrolek. |
| W6 brzmi: nakładka > panel > pasek > przycisk pominięcia > oglądanie | Czytanie l. 221 | pass | „Nakładka przerywająca > panel > pasek > przycisk pominięcia > zwykłe oglądanie”. |
| Mock otwiera się w Edge headless bez błędów konsoli | `msedge --headless=new --disable-gpu --user-data-dir=%TEMP%\ms-verify-132 --enable-logging=stderr --v=0 --dump-dom <file:// mocka>` | pass | Kod wyjścia 0, DOM 10 713 bajtów, w stderr brak `ERR_*`. Jedyna linia `CONSOLE`: `[ProtocolLaunch]` z `chrome-extension://ndcpkimcihhghdcddljkfmmjccdmcmof` (rozszerzenie Edge, nie mock). Mock bez `<script>`. Katalog tymczasowy usunięty. |
| `bmad-review` (prose, structure) bez znalezisk | Nie uruchomione w tym etapie | not-applicable | Plan (Verification → Manual checks) przypisuje to sprawdzenie etapowi review Ticket leada, po etapie weryfikacji. Ten etap nie daje wyniku tego sprawdzenia; wynik: `## Independent review`. |
| Żywa maszyna i Netflix | Bez uruchomienia | not-applicable | Wpis dokumentu bez kodu produktu i bez żywego przebiegu (decyzja epiki, Notes 2026-11-27). Konta Netflix nie dotknięto. |

Uwaga (nie błąd): W9 w l. 225 zmieniono (ring na pasku, oś czasu), a linia nie ma daty `2026-11-28`; `(auto)` w niej dotyczy DW-177 z 2026-11-11. Zmiana jest opisana w memlogu i w planie, a `verify` nie wymaga daty przy W9.

Verification verdict: pass

## Independent review

2026-11-28, Review 13.2 (`bmad-review`, soczewki structure i prose; prose po structure), ran on UM760 (`MEDIASTATION`, F7BSI). Treść: diff gałęzi względem `f220056` (merge base z `master`), klasa docs. Soczewka structure dała 12 wierszy (10 zmian, 2 PRESERVE), soczewka prose 23 wiersze i 2 drobne uwagi. Każde znalezisko ma decyzję (auto). Patche zmieniają tylko brzmienie i układ, bez zmiany reguł. Nic nie jest odroczone.

Structure:
- S1 zdanie o stanie drivera na końcu wstępu: **patch**, osobny akapit „Stan drivera” na początku bloku `watch`.
- S2 W11 łączy czas chowania z osią czasu: **reject**. Tytuł W11 nazywa oba tematy, a W11 cytują tabela kontekstów, W5, W7 i W10; przeniesienie zmieniłoby te odnośniki.
- S3 zakres W3 po treści, panel dźwięku i napisów bez podpunktu: **patch**, zdanie o zakresie na początku i podpunkt „Dźwięk i napisy”.
- S4 J5 kroki 2 i 5 z kilkoma czynnościami: **reject**. Każdy krok to jeden cel Elizy, a odbiory cytują numery kroków (J5.2).
- S5 pytania do Winstona w środku wiersza Handoff: **patch**, „Otwarte do wpisu 13.3” na końcu komórki.
- S6 kolumna W10 „OK / powód”: **patch**, nagłówek „OK (z ringiem) / powód (bez ringu)”.
- S7, S8 PRESERVE: bez zmiany.
- S9 W2 i W3 → Głośność o głośności TV: **reject**. W2 podaje powód zakazu ↑/↓, W3 opisuje panel; każda reguła ma być czytelna sama.
- S10 Notes 5 i 7 łączą decyzje z pytaniem i decyzją o strukturze: **patch**, pytania do 13.3 w osobnym akapicie, W11 jako osobny punkt 8.
- S11 drugi akapit Auto Run Result powtarza Implementation Notes: **reject**. To zapis etapu Sally; review nie przepisuje zapisów innych etapów.
- S12 Weryfikacja i Verification checks z tymi samymi liczbami: **reject**. Każdy etap zapisuje własne dowody (lens sam to przyznaje).

Prose:
- P1 zdanie o datach W1–W11 fałszywe dla W11, bez W3 i W9: **patch**.
- P2 zdania bez czasownika („←/→ nic.”): **patch** w W3 i w Notes 4; w Notes 5 „przytrzymanie powtarza krok”.
- P3 „ring na jego przycisk”, „odtwarzanie bez zmiany”: **patch** (tabela kontekstów, tabela Back, W5).
- P4 szyk „kontrolkę bez ringu ring przeskakuje”: **patch**, „ring pomija”.
- P5 „bez niej”: **patch** w W1 i w notatce (1) mocka.
- P6 „Następny odcinek uruchamia następny odcinek”: **patch**, „Przycisk „Następny odcinek””.
- P7 „pasek osi” w W9: **patch**, „całą oś”.
- P8 „wiersz pod nim”, „bierze”, „trzyma pasek”: częściowy **patch** („↓ daje mu ring”, „liczy czas chowania od nowa”); „wiersz pod …” zostaje, bo W5 i W7 używają go od 2026-11-09.
- P9 długie zdanie w W11: **patch**, dwa zdania.
- P10 szyk „Warunek wstępny 3 zamknął wpis 13.2”: **patch**.
- P11 nazwy wpisów („wpis 3”, „wpisach 6–8”, „ten wpis”, „plan spike'a 1”): **patch** w EXPERIENCE.md na 13.3, 13.6–13.8, 13.2, „plan wpisu 13.1”.
- P12 J5 krok 6 „przy następnej zmianie”: **patch**.
- P13 J5 krok 2, liczba naciśnięć →: **patch** w innej formie. J5 to film, a W1 mówi, że ring pomija kontrolki, których Netflix nie pokazuje przy filmie, więc lista „przez głośność, następny odcinek i odcinki” nie pasowała do filmu. Nowe brzmienie odsyła do W1, bez liczby naciśnięć, bo zestaw kontrolek przy filmie zależy od tego, co pokazuje Netflix.
- P14 wiersz osi czasu w W10 odsyła OK do W11: **patch**, „←/→ ±10 s (W11); OK pauzuje i wznawia (W1)”; to samo w Notes 4.
- P15 „Głośnością podstawową zostaje TV”: **patch**.
- P16 wstęp W10 bez czasownika: **patch**.
- P17, P18 memlog bez polskich znaków, „wysłanie Never”, „lewo/prawo”: **patch**, pięć linii z diakrytykami, ←/→ i ↑/↓.
- P19 literówka „erify” (w pliku znak sterujący 0x0B): **patch**.
- P20 „Mała liczba zmienionych linii.”: **patch**.
- P21 „sposób otwarcia” bez dopełnienia: **patch** w nowym akapicie „Otwarte do 13.3”.
- P22 strona bierna w wierszu `bmad-review`: **patch**, z odnośnikiem do tej sekcji.
- P23 komentarze mocka po polsku: **reject**. Mock to artefakt UX (BMad, polski), jak wzór `key-netflix-search-osk.html`. Sprzeczny komentarz osi czasu („ring na poziomie górnym (tu bez ringu)”): **patch**.
- Drobne: W6 „przestaje trzymać pasek”: **patch**, „nie pokazuje już paska”; Notes 8 (teraz 9) „≥ 3:1”: **patch**, „kontrast ≥ 3:1 wobec tła”.

Weryfikacja patchy: CRLF zachowany w EXPERIENCE.md, `.memlog.md`, mocku i planie; mock w Edge headless bez błędów konsoli strony; diff tylko w `ux-mediastation/` i w planie. Wynik `verify` (`bmad-review` bez znalezisk do poprawy): pass, bo każde znalezisko do poprawy ma patch, a reszta ma powód odrzucenia.
