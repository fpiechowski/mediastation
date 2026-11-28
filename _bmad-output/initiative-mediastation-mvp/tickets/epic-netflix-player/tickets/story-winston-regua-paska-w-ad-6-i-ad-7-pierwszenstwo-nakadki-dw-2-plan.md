---
title: 'Winston: reguła paska w AD-6 i AD-7, pierwszeństwo nakładki (DW-219) i lista zaufanych klawiszy AD-1 po pomiarze'
type: 'chore'
ticket: '3'
created: '2026-11-28'
status: 'ready-for-dev'
baseline_revision: '0bc21f2ee0c8a970793442bf2855f55464ddeea8'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: ['{project-root}/_bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-player/tickets/spike-pomiar-paska-kontrolek-na-zywym-odtwarzaczu-niezaufany-klik-plan.md', '{project-root}/_bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md']
warnings: ['oversized']
deferred: []
---

<intent-contract>

## Intent

**Problem:** EXPERIENCE ma od wpisu 13.2 reguły paska kontrolek (W1–W11), ale architektura ich nie ma. AD-6 nie mówi, jak driver mówi z paskiem i jak trzyma go na ekranie. AD-6 nadal ma zdanie „przycisk pominięcia przed nakładką, jak od story 7.14” (DW-219), sprzeczne z W6. AD-7 nie nazywa wartości `actionResult` dla paska. Wpisy 13.5–13.9 i 13.13 potrzebują tych decyzji przed kodem (warunek wstępny 2 z EXPERIENCE, „Kierunek docelowy”).

**Approach:** Etap dev to sesja Winstona (`bmad-agent-architect`, `bmad-architecture` w trybie aktualizacji, headless). Winston zmienia tylko `architecture-mediastation/` według tego planu: reguła paska w AD-6, łańcuch pierwszeństwa W6, wartości `actionResult` w AD-7, zdanie o liście AD-1 i decyzja DW-154. Wpis nie zmienia kodu produktu.

## Boundaries & Constraints

**Always:**
- Maszyna: UM760 (`MEDIASTATION`, F7BSI, EliteMini Series), sprawdzona poleceniem z AGENTS.md w planowaniu 2026-11-28. Sesja Winstona sprawdza maszynę jeszcze raz i zapisuje wynik.
- Etap dev to NIE `bmad-build-auto` (decyzja Build leada 2026-11-28 (auto), Notes epiki 2026-11-27). Winston pracuje w worktree tego wpisu, commituje po ścieżkach, po angielsku, bez push. Zmiana idzie do repo przez merge Build leada.
- Diff zmienia tylko `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/` (główny plik, `.memlog.md`, gdy skill go pisze) i ten plan. Plik `build-metrics.jsonl` epiki należy do Ticket leada i nie liczy się do tego diffu.
- Każde nowe albo zmienione zdanie architektury ma datę `2026-11-28` (albo datę sesji Winstona), `(auto)`, `ticket 13.3` i odnośnik do planu 13.1 (`tickets/epic-netflix-player/tickets/spike-pomiar-paska-kontrolek-na-zywym-odtwarzaczu-niezaufany-klik-plan.md`, `## Wynik pomiaru`), w stylu istniejących znaczników (`[ticket 12.9, zapis 2026-11-11 (auto), DW-176]`).
- Reguły opisują stan docelowy. Gdy kod jeszcze go nie ma, zdanie mówi, który wpis go buduje (13.5: kolejność nakładki, 13.6–13.9: pasek, 13.13: fakt DW-154), jak znaczniki „Stan zbudowany” w AD-1.
- Zachowaj CRLF (`architecture-mediastation.md` ma CRLF). Frontmatter `updated:` na datę sesji. Proza po polsku według ASD-STE100 (`_bmad/custom/languages.toml`).
- Każda decyzja, która nie wynika z pomiaru wprost, idzie do `## Implementation Notes` z powodem i `(auto)`.

**Never:**
- Nie zmieniaj kodu (`web/`, `src/`, `tools/`, `tests/`), EXPERIENCE, DESIGN, pliku epiki, `tickets.toml` ani `deferred-work.md`. EXPERIENCE zmienia się tylko w przypadku z punktu 4 wpisu, a pomiar 13.1 go wyklucza (Design Notes), więc tu nie zmienia się wcale.
- Nie dodawaj zaufanego klawisza ani metody CDP. Nie zmieniaj części OSK listy AD-1.
- Bez żywego przebiegu, bez aplikacji MediaStation i bez Netflixa. Etap E2E: nie dotyczy (wpis bez kodu i bez żywego przebiegu, Notes epiki 2026-11-27).
- Nie przepisuj AD, których wpis nie dotyczy. Nie usuwaj historii: zdanie zastąpione dostaje nowe brzmienie z datą, a powód zmiany jest w znaczniku.

</intent-contract>

## Code Map

Architektura (`_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`, 944 linie, bardzo długie linie; czytaj po zakresach):
- l. 82–111 AD-1, punkt „`Input.dispatchKeyEvent` tylko z zamkniętej listy” (l. 92–109), część „klawisze strony” (l. 93). Tu zdanie o pomiarze 13.1.
- l. 197 AD-6, opis `DriverApi` i zamkniętej listy `PageActionTarget` (`none`, `ring`, `card`, `header`, `field`, `modalAction`, `modalContent`, `tile`, `screenAction`, `player`, `prompt`, `overlay`, `panel`, `other`) ze zdaniem „Nowa wartość listy wymaga wydania Core”.
- l. 216 AD-6 „Reguła `watch`”: dziś „`down` otwiera panel dźwięku i napisów”. Według W1 ↓ pokazuje pasek.
- l. 217 AD-6 „Reguła przycisków na `watch`”: dziś „dół otwiera panel także przy widocznym przycisku”. Według W1 ↓ pokazuje pasek także przy przycisku pominięcia.
- l. 218 AD-6 „Panel dźwięku i napisów na `watch`”: wzór reguły paska (selektory i stan należą do drivera, tylko niezaufane zdarzenia myszy i wskaźnika). Tu stoi zdanie DW-219: „przycisk pominięcia przed nakładką, jak od story 7.14; EXPERIENCE W6 podaje łańcuch nakładka, panel, przycisk”. Tu też `actionResult` panelu (`panel`, `ring`, `none`).
- l. 235 AD-7 „Handler `action`”: lista `PageActionTarget`, `actionResult { target }`. l. 246 wiersz tabeli `action` (Event `PageActionAnswered` czyta tylko `--smoke`). l. 253–258 fakty page → host (`hello`, `screen`, `playback`, `textFocus`, `media`, `trustedKey`): miejsce na fakt DW-154, jeśli Winston wybierze nowy fakt.
- l. 638 AD-13 „Hotfix drivera”: hotfix nie zmienia kontraktów; nowy rodzaj celu w hotfixie to `other`.
- l. 747– AD-16: kontrakty to rekordy w Core, typy TS są generowane.

Kod (tylko do odczytu, dla zgodności zdań ze stanem kodu):
- `web/page/drivers/netflix/driver.ts:548-575` `onAction` gałąź `watch`: `panelAction` przed `syncPrompt`, a `syncOverlay` dopiero przy `prompt === null` (przycisk przed nakładką). `:700-706` `onTick`: `syncPanel`, potem `syncPrompt`, potem `syncOverlay`. Zmianę kolejności buduje 13.5.
- `src/MediaStation.Core/Contracts/PageMessages.cs:477` `enum PageActionTarget`; `:527` `PageActionResult`. `src/MediaStation.Core/Smoke/SmokeFlow.cs:491` czyta cele.
- `web/page/runtime/focus.ts:69` `recover(rows)`, `:226` `recoverOnce`: odzyskanie ringu po przerysowaniu (DW-154). Wołają je driver (`driver.ts:598` w `onAction`, `:710` w `onTick`) i `move` silnika (`focus.ts:312`).

Wejście:
- Plan 13.1 `## Wynik pomiaru` (l. 120–186): tabela kontrolek, suwaki, panele, czas chowania, punkt (6) „tylko klawiatura”.
- EXPERIENCE `Interaction Primitives` → Odtwarzacz Netflixa (`watch`), l. 200–249 (tabela kontekstów, W1–W11, tabela W10); Handoff l. 449–451 („Otwarte do wpisu 13.3”).
- `deferred-work.md` DW-154 (l. 1570), DW-219 (l. 2290).

## Tasks & Acceptance

**Execution:**
- [ ] `architecture-mediastation/architecture-mediastation.md`, AD-6 -- nowy punkt „**Pasek kontrolek na `watch`**” obok „Panel dźwięku i napisów na `watch`” (Design Notes, D1–D3): selektory i stan paska należą do drivera; driver mówi z paskiem tylko niezaufanymi zdarzeniami myszy i wskaźnika przez `DriverApi.document`; jak pokazuje pasek, trzyma go i pozwala mu się schować (W11); jak OK klika każdą kontrolkę z ringiem z tabeli W10; jak otwiera panel głośności bez wyciszenia; jak zmienia głośność i wybiera pozycję odcinka; ←/→ na osi czasu to zaufane klawisze części strony AD-1 -- punkt 1 wpisu.
- [ ] ten sam plik, AD-6 -- łańcuch pierwszeństwa W6 w kodzie: nakładka przerywająca > panel > pasek > przycisk pominięcia > oglądanie, w miejsce zdania „przycisk pominięcia przed nakładką, jak od story 7.14” w l. 218; zdanie mówi, że dzisiejszy kod ma jeszcze kolejność ze story 7.14, a 13.5 ją zmienia (DW-219); zgodne zdania o `down` w l. 216 i l. 217 (↓ pokazuje pasek, W1; buduje 13.6) -- punkt 2 wpisu.
- [ ] ten sam plik, AD-7 (l. 235) i AD-6 (l. 197) -- wartości `actionResult` dla każdego klawisza na pasku i w nowych panelach (D4). Nowy rodzaj celu w `PageActionTarget` tylko, gdy `panel`, `ring`, `player`, `none` nie wystarczą; wtedy zdanie o wydaniu Core i o zastępstwie `other` w hotfixie (AD-13, AD-16) -- punkt 3 wpisu.
- [ ] ten sam plik, AD-1 (l. 93) -- zdanie: lista klawiszy strony (`Space`, `ArrowLeft`, `ArrowRight`) się nie zmienia, bo pomiar 13.1 (punkt 6) nie znalazł kontrolki, która przyjmuje tylko klawiaturę; `control-fullscreen-enter` nie reaguje na nic i zostaje bez ringu (W10) -- punkt 4 wpisu.
- [ ] ten sam plik, AD-7 -- decyzja DW-154 dla wpisu 13.13 (D5): nowy fakt mostu albo pole istniejącego, z nazwą, kształtem, poziomem logu `info` hosta i bez treści strony (AD-13) -- punkt 5 wpisu.
- [ ] ten sam plik, frontmatter -- `updated:` na datę sesji.
- [ ] ten plan, `## Implementation Notes` -- maszyna, każda decyzja (auto) Winstona z powodem, wynik poleceń z Verification; potem `## Auto Run Result` z dowodami i commitem, status planu `built`.

**Acceptance Criteria:**
- Given diff gałęzi względem `baseline_revision`, when pierwsze polecenie Verification, then wynik jest pusty: zmiana jest tylko w `architecture-mediastation/` i w tym planie; EXPERIENCE bez zmian.
- Given nowa architektura, when czytasz AD-6, then jest punkt o pasku z regułą D1–D3 (driver, niezaufane zdarzenia myszy i wskaźnika, trzymanie i chowanie paska, sposób kliknięcia każdej kontrolki z ringiem z W10, panel głośności bez wyciszenia, pozycja odcinka), a łańcuch pierwszeństwa brzmi jak W6: nakładka przerywająca > panel > pasek > przycisk pominięcia > oglądanie.
- Given nowa architektura, when szukasz „przycisk pominięcia przed nakładką”, then nie ma tego zdania jako reguły; jest tylko informacja, że kod do wpisu 13.5 ma starą kolejność.
- Given nowa architektura, when czytasz AD-7, then każdy klawisz na pasku i w panelach odcinków, prędkości i głośności ma nazwaną wartość `actionResult`, a lista `PageActionTarget` jest bez zmian albo ma nową wartość z powodem, uwagą o wydaniu Core i zastępstwem `other` w hotfixie.
- Given nowa architektura, when czytasz AD-1, then lista klawiszy strony jest bez zmian i ma zdanie, że pomiar 13.1 jej nie wymaga.
- Given nowa architektura, when szukasz DW-154, then AD-7 ma decyzję: fakt albo pole, nazwa, kształt, log `info`, właściciel budowy 13.13.
- Given każde zmienione zdanie, when czytasz jego znacznik, then ma datę, `(auto)` i odnośnik do planu 13.1.
- Given EXPERIENCE W1–W11 i tabela kontekstów, when czytasz zmienione AD-6 i AD-7, then żadne zdanie architektury im nie przeczy (sprawdza też etap weryfikacji `bmad-architecture` w trybie walidacji).

## Design Notes

Fakty z pomiaru 13.1, na których stoją decyzje. Rekomendacje (R) są punktem startu; Winston decyduje i zapisuje powód.

**D1. Pokazanie i trzymanie paska.** Schowany pasek nie ma w DOM żadnego `control-*`, `controls-*` ani `timeline*`. Pasek wraca po niezaufanym `pointermove` i `mousemove` na `[data-uia="player"]`. Netflix chowa go ok. 2,5 s po ostatnim zdarzeniu (2561–2887 ms). Ruch co ≤1 s trzyma go dowolnie długo. Zdarzenia opuszczenia nie chowają go wcześniej. Ten sam punkt drugi raz nie budził paska, a punkt przesunięty o kilka pikseli budził za każdym razem. R: driver pokazuje pasek zdarzeniami ruchu, a w `onTick` (250 ms) wysyła ruch z przesuniętym punktem co ≤1 s, dopóki od ostatniego klawisza na pasku nie minie 5 s (W11) albo dopóki panel jest otwarty. Potem driver przestaje wysyłać ruch, Netflix chowa pasek, a ring schodzi z nim (W7: ring nigdy na niewidocznej kontrolce). Niezaufane zdarzenia nie pokazują kursora (AD-6, punkt „Kursor”, ticket 12.9). Pasek pokazany przez Netflixa sam nie ma ringu (W1).

**D2. OK na kontrolkach z ringiem (W10).** Niezaufany `click()` działa na play, pauzie, odcinkach, dźwięku i napisach, prędkości i na 5 pozycjach prędkości. R: OK to `click()`. Otwarte pytania z Handoff EXPERIENCE (l. 451) i planu 13.2:
- **`control-next`**: nie zmierzony (Never: inny odcinek na koncie), ma `onClick`. R: `click()` jak inne przyciski; sprawdza go Vitest na fixture'ze `watch-bar.html`, a nie żywy przebieg.
- **Głośność bez wyciszenia**: `click()` na `control-volume-*` przełącza wyciszenie I otwiera panel. `hover` (`pointerover` … `mousemove`) otwiera ten sam panel bez zmiany głośności. R: OK otwiera panel sekwencją najechania, bez `click()`. Panel zamyka `leave` na korzeniu albo na przycisku, więc driver musi pilnować, żeby jego własne zdarzenia ruchu (D1) nie zamknęły panelu.
- **Pozycje odcinków**: mają tylko `onPointerDown` (bez `onClick`), nie były klikane (Never). R: OK to sekwencja wskaźnika z `pointerdown` na pozycji; sprawdza ją Vitest, a nie żywy przebieg.

**D3. Suwak głośności i oś czasu.** Suwak `scrubber` (`role="slider"`, pionowy, 0 u dołu) przyjmuje sekwencję wskaźnika; wartość = pozycja naciśnięcia w osi (25% → 0,207, 75% → 0,796). Przeciągnięcia z przesunięciem nie zmierzono (DW-366). R: ↑/↓ dają sekwencję naciśnięcia w punkcie osi, który odpowiada wartości obecnej ±10 % (W3), w granicach 0–100 %. Oś czasu: ←/→ to zaufane `ArrowLeft`/`ArrowRight` z części strony AD-1 (W11), jak przy oglądaniu; skok naciśnięciem w punkt osi nie jest akcją pilota (W11), więc driver nie wysyła wskaźnika na `timeline-bar`.

**D4. `actionResult`.** Dziś: `panel` (otwarcie panelu, OK na pozycji), `ring`/`none` (ruch w panelu), `player` (klawisz do odtwarzacza), `prompt`, `overlay`. Winston nazywa wartość dla: ↓ pokazuje pasek z ringiem; ←/→/↑/↓ po pasku (ruch, stop na końcu); OK na play/pauzie i na następnym odcinku; OK na kontrolce z panelem; ←/→ na osi czasu; ↑/↓ na suwaku głośności; OK na pozycji odcinka i prędkości. R: istniejąca lista wystarcza (`ring` przy pokazaniu i ruchu, `none` przy stopie, `player` przy play/pauzie, następnym odcinku i osi czasu, `panel` przy otwarciu panelu, wyborze pozycji i kroku głośności). Powód: nowa wartość wymaga wydania Core i zmiany `SmokeFlow`, a `--smoke` rozróżnia pasek po ekranie i kolejności. Jeśli Winston wybierze nową wartość (np. `bar`), zapisuje powód, zmianę `PageMessages.cs` jako pracę wpisu 13.6 i zastępstwo `other` w hotfixie.

**D5. DW-154.** `FocusEngine.recover` odzyskuje ring po przerysowaniu wiersza i nie zostawia śladu. `console.info` odpada (`Assert-PageSilent` liczy wpisy `[MediaStation]`). Odzyskanie biegnie też w `onTick`, a nie tylko w odpowiedzi na `action`, więc pole w `actionResult` nie obejmuje przypadku z tiku. R: nowy fakt page → host bez odpowiedzi (np. `ringRecovered {}` bez treści strony, najwyżej rodzaj rzędu z zamkniętej listy), który host loguje na `info` bez Eventu, jak `pageActionResult`; rekord w Core (AD-16), więc nie w hotfixie (AD-13). Winston decyduje: fakt albo pole, nazwa, pola, kto wysyła (PageRuntime, nie driver).

**AD-1 (punkt 4 wpisu).** Pomiar 13.1, punkt (6): żadna kontrolka nie przyjmuje tylko klawiatury; `control-fullscreen-enter` nie reaguje na `click()`, wskaźnik ani `Enter`, więc dla drivera „nie działa”. UX nie prosi o poprawkę (W2, W10). Wynik: lista bez zmian, EXPERIENCE bez zmian.

## Verification

**Commands:**
- `git diff --stat 0bc21f2ee0c8a970793442bf2855f55464ddeea8 -- . ':(exclude)_bmad-output/initiative-mediastation-mvp/architecture-mediastation' ':(exclude)_bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-player/tickets/story-winston-regua-paska-w-ad-6-i-ad-7-pierwszenstwo-nakadki-dw-2-plan.md' ':(exclude)_bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-player/build-metrics.jsonl'` -- expected: pusty wynik.
- `git diff --stat 0bc21f2ee0c8a970793442bf2855f55464ddeea8 -- _bmad-output/initiative-mediastation-mvp/architecture-mediastation` -- expected: główny plik (i ewentualnie `.memlog.md`), liczba zmienionych linii dużo mniejsza niż 944.
- `uv run python -c "import sys;b=open(sys.argv[1],'rb').read();print(b.count(b'\r\n'),b.count(b'\n'))" <plik architektury>` -- expected: obie liczby równe (CRLF).
- `git grep -n "przycisk pominięcia przed nakładką" -- _bmad-output/initiative-mediastation-mvp/architecture-mediastation` -- expected: brak dopasowania albo tylko zdanie o stanie kodu przed 13.5.
- `git diff 0bc21f2ee0c8a970793442bf2855f55464ddeea8 -- _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md | grep "^+" | grep -c "13.3"` -- expected: ≥ 5 (każdy punkt wpisu ma znacznik).

**Manual checks:**
- Każde AC z listy wyżej: Winston wpisuje w Implementation Notes linię architektury i wynik.
- Sprawdzenie z `verify` wpisu: `bmad-architecture` w trybie walidacji bez sprzeczności z EXPERIENCE. Uruchamia je etap weryfikacji Ticket leada po etapie Winstona.

**E2E (fp-e2e stage):**
- Nie dotyczy: wpis bez kodu produktu i bez żywego przebiegu, więc bez aplikacji, maszyny na żywo i Netflixa (Notes epiki 2026-11-27, decyzja Build leada 2026-11-28 (auto)).

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Auto Run Result

2026-11-28, Plan 13.3, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). `bmad-build-auto` (trasa `full`, `pinned`) zatrzymał się po planowaniu ze statusem `ready-for-dev`. Plan przeszedł bramkę READY FOR DEVELOPMENT. Etap dev to sesja Winstona (`bmad-agent-architect`, `bmad-architecture` w trybie aktualizacji), nie `bmad-build-auto`. Ostrzeżenie `oversized`: plan ma więcej niż 1600 tokenów, bo niesie fakty pomiaru 13.1 i otwarte pytania 13.2 dla Winstona.
