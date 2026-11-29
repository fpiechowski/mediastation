---
epic: epic-netflix-player
date: 2026-11-29
verdict: accepted-with-open-items
criteria: declared
headless: true
---

# Retrospektywa: epic-netflix-player

Stan: zakończone (Phase 1, 2, 4, 5; Phase 3 pominięta w trybie bez nadzoru). Ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series; komenda z AGENTS.md). HEAD retro: `1994aa27` (po scaleniu 13.15 `2163ea57` doszedł tylko commit `chore(bmad)` poza epiką).

Werdykt maszynowy nie jest odbiorem użytkownika. Decyzja użytkownika z 2026-11-24: bez odbioru per epika, jeden zbiorczy plan odbioru dla epik 10, 11 i 13. Tutaj `accepted-with-open-items` znaczy „gotowa do zbiorczego odbioru”, nie „odebrana”. Epika nie jest zamknięta. Zamyka ją Sofia po „accepted” użytkownika.

Skróty źródeł: `P13.n:L` to plan wpisu 13.n, linia L (`tickets/<plik>-plan.md`); `DW-n` to wpis rejestru `deferred-work.md`; `BM` to `build-metrics.jsonl` tej epiki (`build_metrics.py summary`); `BL` to handoff Build leada z 2026-11-29 (brief tej sesji).

## Podsumowanie epiki

**Wpisy (kolejność budowy z `tickets.py status`):** 13.1, 13.2, 13.3, 13.4, 13.11, 13.14, 13.5, 13.6, 13.7, 13.8, 13.9, 13.10, 13.12, 13.13, 13.15. Wszystkie 15 mają `status: done`, `state: done`. `pending_tickets` jest puste. Żaden wpis nie stoi na `built`. Każdy wpis ma `hitl = false`.

**Dwa okresy dowodów.**
- Do 2026-11-29 09:29: wpisy 13.1–13.11 i 13.14 miały żywe bramki (`tools/check-netflix-dpad.ps1`, `tools/check-netflix-pause.ps1`, `--smoke netflix`, OSK) i trzy pełne `dotnet test` przed scaleniem (BL).
- Od 2026-11-29 (decyzje użytkownika `1d7213f0`, `e84185c4`, `c1c444ea`): etap weryfikacji i żywe kontrole są wyłączone (`verification_stage`, `live_checks` w `_bmad/custom/fp-lead-core.toml`). Wpisy 13.12, 13.13 i 13.15 scaliły się na dowodach z testów jednostkowych i integracyjnych, budowania i samotestów. Dev 13.13 uruchomił żywe kontrole raz przed korektą i usunął ich wyniki z planu (`P13.13:189-196`, `68e21de1`).

**Zakresy (z `baseline_revision` planów; każdy wpis to jedna gałąź `ticket/13.n-…` scalona do mastera):**

| Wpis | Baseline | Scalenie | Commity gałęzi |
|---|---|---|---|
| 13.1 | `423e6d3` | `a18311e` | 7 |
| 13.2 | `f220056` | `0bc21f2` | 7 |
| 13.3 | `0bc21f2` | `addec06` | 6 |
| 13.4 | `addec06` | `aefd181` | 6 |
| 13.11 | `aefd181` | `c94a92e` | 6 |
| 13.14 | `c94a92e` | `e9998d2` | 5 |
| 13.5 | `e9998d2` | `ffce0cc` | 5 |
| 13.6 | `ffce0cc` | `46f6b58` | 5 |
| 13.7 | `46f6b58` | `46b9670` | 5 |
| 13.8 | `46b9670` | `505ed31` | 7 |
| 13.9 | `8b3f1a5` | `36e0682` | 5 |
| 13.10 | `36e0682` | `dab7d6c` | 6 |
| 13.13 | `81bb559` | `7d8fa72` | 8 |
| 13.12 | `1d7213f` | `31d658e` | 4 (+ merge mastera) |
| 13.15 | `31d658e` | `2163ea5` | 5 (+ merge mastera) |

Każda gałąź startuje na czubku mastera z chwili startu (pierwszy commit gałęzi ma rodzica równego baseline). Cały zakres epiki to `423e6d3..2163ea5`: 118 commitów, 18 scaleń, 15 zmierzonych (`git_evidence.py`; 3 niezmierzone to merge mastera do gałęzi 13.1, 13.12, 13.15). W zakresie są też commity spoza epiki (`.agents/skills`, `_bmad/`, `fp`), więc widoki niżej liczą tylko `web/`, `src/`, `tests/` i `tools/`.

**Inwentarz dowodów.**
- Dostępne: plik epiki (Done when 1–9, ostateczny z 13.4), `tickets.toml`, 15 planów, plik buga 13.14, rejestr `deferred-work.md`, `build-metrics.jsonl` (17 linii, 15 wpisów; 13.1 i 13.8 zmierzone dwa razy, `summary` bierze ostatnią linię), historia git, retro epic-deploy-resilience.
- Brak: logi sesji Nimbalyst (Ticket lead, Plan, Dev, Verification, Review). Analiza lekcji procesu stoi więc na metrykach, commitach i BL. Przyczyny przestojów (L-B) i worktree na starym commicie (L-D) znam tylko z BL.
- Plany bez `story_file`: wszystkie wpisy poza 13.14 budowały się z `tickets.toml` (Notes epiki 2026-11-27).

## Ustalenia

Dyspozycje: **fix** (do zbudowania), **defer** (z właścicielem), **accept** (przyjęte odchylenie, kolejne retro go nie zgłasza).

### A. Widoki zbiorcze

**A1. Rozmiar plików (god-class).** Ranking `files` z `git_evidence.py`, potem odczyt obecnej długości.
- `web/page/drivers/netflix/driver.ts`: 822 → 885 linii. Epika dodała do drivera ponad 1000 linii logiki `watch`, ale w osobnych modułach: `watch-bar-controller.ts` (335, nowy), `watch-panel-controller.ts` (357), `watch-panel-kinds.ts` (103), `watch-dom.ts` (97), `watch-volume.ts` (27). `onAction` na `watch` to jeden łańcuch W6 (`driver.ts:585-623`). To dobry wzorzec. **accept.**
- `tools/check-netflix-pause.ps1`: 2621 → 3060 linii (+439 w 13.11 i 13.9). `tools/check-osk-netflix.ps1`: 2705 → 2808. `tools/check-watch-keys-prompt.ps1` (symulator kroku 14): 467 → 1242. Kontrola D-pada ma limit 600 linii na plik kroku i podział na `tools/check-netflix-dpad/steps-14-*.ps1` (DW-370, `P13.10`), ale kontrola pauzy go nie ma. **defer** (Sofia, wpis w backlogu: podział `check-netflix-pause.ps1` na pliki kroków jak w D-padzie, gdy żywe kontrole wrócą; zmiana żywej kontroli bez żywego przebiegu to ryzyko z lekcji epik 10–11).
- `tools/check-netflix-dpad.ps1`: 599 linii przy limicie 600 (`P13.15:97`). Następna zmiana nie zmieści się bez przeniesienia kodu do pliku kroku. **defer** (ten sam wpis co wyżej).

**A2. Delta architektury.** Nowe zależności: `watch-bar-controller.ts` nie importuje `driver.ts` (klawisze odtwarzacza idą parametrem, `P13.8` D2), `watch-panel-controller.ts` importuje tylko `watch-dom`. Kontrakt Core dostał pole `repeat` w `PageAction`/`SendPageAction` (13.6, `src/MediaStation.Core/Contracts`, `P13.6` D6) i fakt `ringRecovered` (13.13, `PageMessages.cs`, `BrowserHost.PageMessages.cs`). Cykli i naruszeń warstw nie znalazłem (zakres: importy zmienionych plików `web/page`; bez narzędzia grafu zależności).
- **A2a. `repeat` i `ringRecovered` przychodzą tylko z wydaniem Core.** Hotfix drivera buduje się z tagu zainstalowanej wersji, a zainstalowany Core odrzuca nieznany typ (AD-13, `P13.6` D6, AD-7 l. 265). Zbiorczy odbiór na buildzie bez nowego Core nie pokaże trzymanego klawisza na osi czasu ani faktu `pageRingRecovered`. **defer** (Winston: zdanie w AD-17 albo w notatce wydania; użytkownik: tag `v<semver>` przed odbiorem albo odbiór z builda z mastera; patrz Lista odbioru, warunek wstępny 1).

**A3. Mapa duplikacji.**
- 13.12 zastąpił cztery ręczne klienty CDP w sondach jednym `Cdp` w `tools/netflix-probe-common.mjs` (`netflix-dump-screens.mjs` −131 linii, `P13.12:207`). Reszta DW-213 (kopie `Stop-CouldNotRun`, powrót pozycji, selektory paneli, klient `osk-overlay-probe`) jest poza epiką. **defer** (backlog, Update DW-213 2026-11-29).
- Każdy plan 13.5–13.10 powtarza listę znanych czerwonych kroków (D3, D9, D8, D5, D8, D6). AGENTS.md wymaga nazwy kroku i wpisu DW w planie, więc to nie defekt. Od 13.15 lista wykluczeń w kodzie zna prefiks problemu (DW-373). **accept.**

**A4. Rozbieżność wzorców.** Komentarze w `driver.ts` są po polsku i po angielsku (np. `driver.ts:571`, `:584` po polsku; `:588`, `:592` po angielsku). `languages.toml` każe pisać kod i komentarze po angielsku; AGENTS.md mówi, że istniejącego tekstu się nie przepisuje. Nowe komentarze epiki są po angielsku. **accept.**

**A5. Uzgodnienie specyfikacji z implementacją (Done when 1–9).**

| Punkt | Wpis | Dowód automatyczny | Dowód żywy (do 09:29) | Stan |
|---|---|---|---|---|
| 1 Pasek i ruch | 13.6, 13.8, 13.9 | Vitest `watch-bar.test.ts`, `watch-bar-memory.test.ts`, `watch-timeline.test.ts` | krok 14c w weryfikacji 13.6–13.9 pass | spełniony w kodzie; pilot w odbiorze |
| 2 OK i panele | 13.7, 13.8 | `watch-panels.test.ts`, `watch-panel.test.ts` | 14c: `watch-keys-speed-open`, `-speed-hold` (`P13.7:251-273`) | spełniony; ukrycie listy po `episode-pane-back` niezmierzone (DW-374) |
| 3 Back | 13.6, 13.7 | jw. | 14c pass | spełniony |
| 4 Pierwszeństwo | 13.5, 13.7 | `watch-interrupt.test.ts`; `panelAction` zamyka panel przy nakładce (`watch-panel-controller.ts:295-301`), `syncPanel` też (`:328-334`) | nakładki i przycisku naraz nie widział żaden przebieg (DW-134) | spełniony w kodzie; obserwacja w odbiorze |
| 5 Głośność | 13.8 | `watch-volume.test.ts`; AD-1 bez zmian (13.3) | weryfikacja 13.8 #2 pass | spełniony |
| 6 Chowanie i `repeat` | 13.6, 13.8 | Vitest, `dotnet test` kontraktu | 14c | spełniony w kodzie; dostawa wymaga wydania Core (A2a) |
| 7 Wyjście, J5, pamięć | 13.9 | `watch-bar-memory.test.ts` | J5 w 14c, krok 5b pauzy (`P13.9` D4, D5) pass | spełniony |
| 8 Weryfikacja zintegrowana | wszystkie | w tym retro: `dotnet test --filter "Category!=Desktop"` 5360/5360; `npm run contracts`, `typecheck` kod 0; Vitest 59 plików, 2400/2400 | żywe bramki zielone ostatni raz na `dab7d6c` (13.10); po 13.13 (zmiana `web/page/runtime`) i 13.15 nie biegły | **otwarty**: not-applicable, live checks off by user decision 2026-11-29 |
| 9 Rejestr | 13.15 | skrypt AC `P13.15:158`, `:177`; mój odczyt rejestru: każdy otwarty wpis z `owner: epic-netflix-player` ma `Update 2026-11-29 (auto)` z powodem i nowym właścicielem | — | spełniony; linie `owner:` zmienia zamknięcie przez Sofię |

- **A5a. Punkt 8 nie ma żywego dowodu dla stanu końcowego.** 13.13 zmienił `web/page/runtime/{focus,text-focus,screen,runtime}.ts`, czyli kod każdego ekranu, nie tylko `watch` (`P13.13:207`). 13.15 zmienił logikę werdyktu kontroli D-pada (`Find-StepExclusion -Message`). Żadna żywa bramka nie biegła na `7d8fa72` ani później. **defer** (pierwszy punkt zbiorczego odbioru: żywe bramki na HEAD mastera, zanim użytkownik weźmie pilota).
- **A5b. `covers`.** Epika ma `covers: [CAP-8, CAP-9]` (wpisy 13.13, 13.14), a `[[epic]]` w `tickets.toml` inicjatywy ma tylko CAP-8 (Notes epiki 2026-11-27, ostatnia decyzja). **fix** (Sofia przy zamknięciu: dopisać CAP-9).
- **A5c. AD-7, zdanie o `ringRecovered`.** AD-7 (`architecture-mediastation.md:265`) mówi: „raz na każde udane odzyskanie”. Kod wysyła fakt tylko z `action` albo `tick` (`web/page/runtime/runtime.ts:81-84`); `focus.ts:103` woła `onRecovered` po każdym `recover`, a runtime odrzuca inne momenty. Dopisek „[zbudowane, ticket 13.13] Moment poza `action` i `tick` … nie daje faktu (D4)” stoi na końcu tego samego punktu, więc pierwsze zdanie jest szersze niż kod. **fix** (Winston: jedno zdanie AD-7 w brzmieniu kodu).

### B. Przegląd diffu (soczewki: adversarial, edge-case, verification-gap)

Zakres zawężony i zapisany: `bmad-review` nie biegł na całym diffie epiki. Każdy wpis kodu miał już przegląd w etapie dev (`bmad-build-auto`, 4 soczewki), a 13.1, 13.2 i 13.10 dodatkowo niezależny przegląd. Ten retro przejrzał inline tylko granice między wpisami, których żadna sesja nie widziała z obu stron.

- **B1. 13.5 ↔ 13.6 ↔ 13.7 (łańcuch W6).** `onAction` na `watch`: `panelAction` przed `syncOverlay` (`driver.ts:590-607`). Przy panelu i nakładce `panelAction` zamyka panel i zwraca `null`, więc klawisz idzie dalej do nakładki (`watch-panel-controller.ts:298-301`); `syncPanel` robi to samo w tiku (`:331-334`); nakładka woła `dropBar` (`driver.ts:598`). Sprawdzone i czyste.
- **B2. 13.7 ↔ 13.9 (W8).** `onPause` woła kolejno `giveUpOpening`, `closeOpenPanels`, `dropPanelRing`, `dropBar` (`driver.ts:805-811`), a `syncPanel` zamyka panel narysowany po wyjściu (`panelDismiss`, `:331`). Sprawdzone i czyste.
- **B3. 13.13 ↔ `watch`.** `onOskOpened` działa tylko na `search` (`driver.ts:825-832`). D3 planu 13.13 zostawia driverowi zdjęcie ringu w zawieszeniu. Sprawdzone i czyste.
- **B4. Luka weryfikacji 13.13 (verification-gap).** Poprawka kontroli `1c8bc467` („check-osk-netflix takes the oskFieldGained count before F2…”, 09:21) powstała z żywego przebiegu dev przed korektą (09:29). Plan usunął wyniki tego przebiegu (`68e21de1`), więc plan nie mówi, co ten przebieg zobaczył, a poprawka jest na masterze. **accept** z lekcją L-F.
- **B5. 13.12 `verify`.** `verify` wpisu podaje `node --test tools/`, które w Node 24 (`v24.20.0`) nie działa; bramka używa listy plików (`P13.12:223`). **accept**; lekcja dla Sofii w L-F.

### C. Lekcje procesu

**L-A. Koszt etapu weryfikacji a to, co złapał.** Dane `BM` (15 wpisów):

| Etap | Biegi | Wall | Aktywnie | USD (API-equiv.) | 5h pp | Tydz. pp |
|---|---|---|---|---|---|---|
| plan | 15 | 104 min | 103 min | 50,04 | +28 | +2 |
| dev | 16 | 940 min | 884 min | 97,27 | +263 | +21 |
| verification | 12 | 363 min | 215 min | 7,23 | +22 | +3 |
| review | 3 | 573 min | 80 min | 24,23 | +4 | +4 |

Co złapał etap weryfikacji w 12 biegach: 11 × `pass`, 1 × `could-not-run` (13.8 #1: odrzucone wywołanie narzędzia zatrzymało sesję, `P13.8:227-250`), 0 × `fail`. Żadnej poprawki kodu z weryfikacji. Jedyne nowe fakty: krok 9b kontroli pauzy znowu czerwony w weryfikacji 13.10 (DW-230 wrócił, `81bb5591`) i żywy dowód DW-339 dla 13.14 (`016839f8`). Wszystkie poprawki kodu przyszły z dev (żywy przebieg raz w dev, np. `1c8bc467`) i z przeglądu (`5da0bc30` 13.1, `530ba189` 13.10; DW-364…DW-373 z przeglądów). Wniosek: weryfikacja powtarzała dowody dev za 215 min aktywnej pracy i ok. 6 % tygodniowego przyrostu epiki (+3 z +33 pp), a ryzyko, które zostało (pierwszy żywy przebieg zmienionej kontroli), łapał dev. Decyzja użytkownika z 2026-11-29 (etap wyłączony) ma w tych danych oparcie. Ale bez żywych kontroli w dev nie ma też dowodu, który łapał błędy (patrz A5a, B4).

**L-B. Przestoje Leadów (handoff do bezczynnej sesji).** Różnica wall − aktywnie w `BM`: przegląd 13.10 520 min wall przy 38 min aktywnie (2026-11-28 22:29 → 2026-11-29 07:10); weryfikacja 13.7 156 min przy 13 min (13:12 → 15:49 UTC; żywe kontrole dopiero 15:22–15:50 UTC, `P13.7:255`); cały wpis 13.10: 663 min wall przy ok. 194 min aktywnie w etapach. Suma etapów aktywnie: ok. 1287 min; suma wall wpisów: 2006 min. Ok. 700 min to czekanie, głównie dwa przypadki wyżej. BL podaje przyczynę: handoff nie budził bezczynnego Leada 2026-11-29. Logów sesji nie ma, więc retro potwierdza przestój, a nie przyczynę.

**L-C. Dwie budowy naraz.** 13.13 (plan 07:37, dev 07:44–09:06 UTC) i 13.12 (plan 08:30, dev 08:37–09:28 UTC) biegły równolegle (`BM`), a dev 13.13 w tym czasie prowadził żywe kontrole (B4). AGENTS.md („Sessions”): „ticket builds and live checks run one after another”. Szkody nie widać (13.12 nie uruchomił nic żywego, `P13.12:42`), ale równoległe obciążenie to jedna z hipotez DW-369.

**L-D. Worktree na starym commicie.** BL: Nimbalyst tworzył worktree na `37c4012` (scalenie 11.22) zamiast na czubku mastera. W historii tej epiki każda gałąź startuje na czubku mastera z chwili startu (tabela zakresów), więc Epic Lead to poprawiał. Koszt jest poza drzewem (brak logów). Przyczyna (sprawdzona po pierwszym commicie retro): Nimbalyst robi worktree z `origin/master` (ustawienie projektu „Default base branch”), a `origin/master` stoi na `37c4012`, bo lokalnego mastera nikt nie wypchnął od 2026-11-27 (`git log -1 origin/master`). AGENTS.md („Sessions”, 2026-11-29) każe teraz przestawić worktree na `master` skryptem `tools/ensure-worktree-base.ps1` przed pierwszym etapem.

**L-E. Pełny `dotnet test` przy wyłączonych żywych kontrolach.** 13.13 (`P13.13:214`) i 13.15 (`P13.15:171`) uruchomiły pełny `dotnet test` (5470 testów, także `Category=Desktop`, które otwierają okna i biorą pierwszy plan) między 09:29 a 12:02. Reguła `--filter "Category!=Desktop"` weszła w `c1c444ea` (12:02). **accept** (naprawione).

**L-F. Zmiana reguły w trakcie wpisu.** 13.13 przełączył się z żywych dowodów na offline w połowie dev i usunął zapis żywego przebiegu (B4). Lepszy wzorzec: zostawić zapis jako „obserwacja, nie dowód” z HEAD i czasem. Do tego `verify` 13.12 podał polecenie, które nie działa w Node 24 (B5).

**L-G. Wielkość epiki.** 15 wpisów z jawną decyzją i powodem (Notes 2026-11-27), bez budżetu limitu. Wynik: +33 pp tygodniowego limitu na 15 wpisów, +35 pp w całym przedziale (`BM`). Mniej niż +62 pp epic-deploy-resilience (21 wpisów).

## Weryfikacja zachowania

Retro nie uruchomiło aplikacji, Edge ani żadnej żywej kontroli: live checks off by user decision 2026-11-29. Zachowanie runtime nie było ćwiczone end to end w tym retro.

Uruchomione na UM760, HEAD `1994aa27` (kod epiki = `2163ea57`):
- `dotnet test --filter "Category!=Desktop" --nologo`: kod 0; 5360 testów, 5360 zaliczonych, 0 porażek.
- `web/`: `npm run contracts` kod 0, `npm run typecheck` kod 0, `npx vitest run` 59 plików, 2400/2400. Pierwszy bieg `contracts` padł, bo biegł równolegle z `dotnet test` (blokada plików builda); powtórka sama, bez zmian, dała 0.

Ostatnie żywe dowody (z planów, nie z tego retro): weryfikacja 13.10, `b25ba02b` (2026-11-28 22:29), na `dab7d6c`.

## Realizacja działań z poprzedniego retro (epic-deploy-resilience, 2026-11-27)

| Pozycja (właściciel) | Wylądowała? | Dowód |
|---|---|---|
| RM1 `package.ps1` restore testów (Sofia) | tak | `37c4012c` (11.22) |
| RM2 `snapshotPublished` po `ready`, bieg L (Sofia) | tak | `54339098` (11.23), DW-323 i DW-351 `done` (`d3b8fa8d`) |
| RW3 seria „Usuń” z pilota-myszy (DW-339) | tak, w kodzie | 13.14 `e9998d2`, żywy 4.7e w weryfikacji (`016839f8`); prawdziwy pilot-mysz w odbiorze |
| P1 dev uruchamia nową kontrolę raz na żywo (Orchestrator, Smithy) | tak, potem wyłączone | plany 13.8 D7, 13.9 D7; `e84185c4` (2026-11-29) zdjął ten obowiązek |
| P2 krok bez sprawdzonego obiektu = `could-not-run` (Smithy, `fp-e2e`) | brak dowodu | `fp-verification/SKILL.md:30` zna `could-not-run` tylko dla przeszkody z zewnątrz |
| P3 fixture `-SelfTest` z prawdziwego logu (Sofia) | brak dowodu | — |
| P4 wpis na DW-344, DW-348, DW-347 (Sofia) | częściowo | DW-344: trait `Desktop` i filtr (`c1c444ea`); DW-348 dalej `open` (ostatni Update 2026-11-28); trzy pełne `dotnet test` przed scaleniem do 09:29 (BL) |
| P5 LF w `deferred-work.md` (Orchestrator) | nie | `git ls-files --eol`: `i/mixed w/mixed`; `P13.15:99` (mieszane końce) |
| P6 sesja rekoncyliacji architektury (Winston) | brak dowodu | w zakresie są tylko zmiany architektury z wpisów 13.3 i 13.13 i commity kodu |
| P7 właściciele wpisów przy zamknięciu epic-deploy-resilience (Sofia) | jeszcze nie | epika nie jest zamknięta (czeka na zbiorczy odbiór) |
| P8 ponad 12 wpisów: podział albo decyzja z budżetem (Sofia) | częściowo | decyzja z powodem (Notes 2026-11-27), bez budżetu limitu (L-G) |
| P9 powrót do planu dopisuje sekcję na końcu (Smithy) | tak, w praktyce | `P13.8`: `### Attempt 1`, `### Attempt 2`; `P13.13:201` Update |

## Action items

Wszystkie pozycje są propozycjami. Retro nie zmienia wpisów, rejestru, architektury ani skilli.

### Remediacja przed zbiorczym odbiorem

Kod nie ma pozycji, która blokuje odbiór. Dwie pozycje dokumentów:
- **R1 (Sofia, przy zamknięciu epiki):** `[[epic]]` w `tickets.toml` inicjatywy: `covers` z CAP-9 (A5b). Linie `owner:` 20 otwartych wpisów rejestru według ich `Update 2026-11-29` (zbiorczy odbiór na UM760 albo backlog). DW-374 i DW-375 już mają właściciela.
- **R2 (Winston):** AD-7: pierwsze zdanie o `ringRecovered` w brzmieniu kodu, „raz na każde udane odzyskanie w `action` albo w tiku” (A5c). AD-13/AD-17: zdanie, że `repeat` i `ringRecovered` przychodzą tylko z wydaniem Core, nie z hotfixem drivera (A2a). Do tej samej sesji: P6 z poprzedniego retro i dwie propozycje z „Rekordy decyzji” (może jako punkty AD-6, nie osobne ADR).

### Backlog (Sofia, nowe wpisy, `hitl = false`)

- **B-1:** podział `tools/check-netflix-pause.ps1` (3060 linii) na pliki kroków i miejsce w `tools/check-netflix-dpad.ps1` (599/600) (A1). Dopiero z żywym przebiegiem.
- **B-2:** DW-370 i DW-372 (zmiany kroków 14 i 5–6 kontroli D-pada) oraz reszta DW-213. Już mają `Update` z właścicielem „backlog”.

### Poprawki skilli i procesu

- **K1 (Smithy, `fp-lead-core` `references/sessions.md`, `fp-epic-lead`):** Lead po `spawn_session` ustawia sobie budzik (`schedule_wakeup`) i po przebudzeniu czyta `get_session_status` delegata, zamiast czekać tylko na handoff. Dowód: L-B (520 min i 156 min wall przy 38 i 13 min aktywnie).
- **K2 (Smithy, `fp-epic-lead`, `fp-ticket-lead`; w toku):** przestawić worktree na `master` przed pierwszym etapem. Inna sesja już to robi: `tools/ensure-worktree-base.ps1` i zmiany w `fp-epic-lead`, `fp-ticket-lead`, `fp-lead-core` `references/sessions.md` i AGENTS.md są w drzewie głównym bez commitu (stan 2026-11-29, po `df06e0b5`). Do sprawdzenia przy commicie tej zmiany: czy skrypt przerywa pracę, gdy worktree ma już własne commity (retro skryptu nie czytało). Push mastera do `origin` (decyzja Program Leada) usuwa też samą przyczynę. Dowód: L-D.
- **K3 (Smithy, `fp-epic-lead`):** wpisy jeden po drugim, albo jawna reguła: równolegle tylko wpis bez żywej pracy, gdy drugi nie trzyma maszyny. Dowód: L-C.
- **K4 (Program Lead decyduje, użytkownik zatwierdza):** gdy żywe kontrole wrócą, nie przywracać osobnego etapu weryfikacji. Zostawić jeden żywy przebieg nowej albo zmienionej kontroli w dev i jeden bieg żywych bramek na HEAD mastera po partii scaleń (np. przed odbiorem). Dowód: L-A.
- **K5 (Smithy, `bmad-build-auto` / `fp-ticket-lead`):** przy zmianie reguły dowodów w trakcie wpisu plan zostawia zapis wcześniejszego przebiegu jako „obserwacja, nie dowód” z HEAD i czasem. Dowód: L-F, B4.
- **K6 (Sofia, przy pisaniu `verify`):** polecenie w `verify` musi działać na bieżącej maszynie (Node 24: `node --test` z listą plików, nie z folderem). Dowód: B5.
- **K7 (z poprzedniego retro, dalej otwarte):** P2, P3, P5, P6, P4 (DW-348). Właściciele jak w tamtym retro.

## Rekordy decyzji

Test z `acceptance-verdict.md`. Tryb bez nadzoru tylko proponuje; żaden plik nie powstał.

- **adr-unknown-shown-button-on-watch-is-an-interrupting-overlay.** Kontekst: struktur ekranów „Czy nadal oglądasz?” i końca serialu nikt nie zmierzył. Decyzja (13.5 D1, 2026-11-28 (auto)): każdy obcy pokazany przycisk w `WATCH_VIEW` obok przycisku pominięcia to nakładka; ring i OK należą do niego, przycisk pominięcia nie dostaje kliku. Powód z planu (`P13.5:147`): bez nowego pomiaru driver nie odróżni obcego przycisku od prawdziwej nakładki, a W6 wybiera błąd bezpieczniejszy; przy dawnej kolejności 7.14 pierwsze OK pomija czołówkę albo uruchamia inny odcinek na koncie, a przy W6 klika tylko widoczny przycisk z ringiem. Kod: `11daa91e`, scalenie `ffce0cc`; komentarz `driver.ts:7`. Miejsce: `web/page/drivers/netflix/`. Zatwierdzone: nie (headless). Uwaga: AD-6 „Pierwszeństwo (W6)” nie mówi, co jest nakładką; lepiej punkt AD-6 (R2).
- **adr-watch-bar-memory-keyed-by-series-or-video-id.** Kontekst: W1 każe pamiętać ostatnią kontrolkę „przy tytule”. Decyzja (13.9 D2, 2026-11-28 (auto)): klucz to `seriesId ?? videoId`, nie tekst tytułu, więc następny odcinek serialu zachowuje pamięć, a inny tytuł ją czyści. Powód z planu: tekst tytułu to treść strony (AD-13), a id jest stały. Kod: `ca1ebf8e`, scalenie `36e0682`. Miejsce: `web/page/drivers/netflix/watch-bar-controller.ts`. Zatwierdzone: nie. Uwaga: AD-6 l. 221 mówi tylko „pamięć ostatniej kontrolki przy tytule”.

Nie przechodzą testu, bo są już zapisane w architekturze albo są odwracalne: ruch wskaźnika trzyma pasek, OK = `click()`, panele przez najechanie (AD-6, 13.3); `repeat` wymagane w C# (AD-7, 13.6 D6); `ringRecovered` jako osobny fakt (AD-7, 13.3 D5); reguła list sanitizera 5/3 (13.15 D1, odwracalna); wykluczenie po prefiksie (13.15 D2, odwracalne); W11 5 s (EXPERIENCE, 13.2).

## Werdykt odbioru

**accepted-with-open-items.** Kryteria są zadeklarowane (Done when 1–9 w pliku epiki, ostateczne z 13.4). Werdykt maszynowy zapadł bez decyzji człowieka. Nie jest odbiorem użytkownika i nie zamyka epiki.

- Wszystkie 15 wpisów są `done`, `pending_tickets` jest puste.
- Done when 1–7 i 9 są spełnione w kodzie i testach (A5). 1–7 miały żywe dowody do `dab7d6c`.
- Done when 8 jest otwarty dla stanu końcowego: żywe bramki nie biegły po 13.13 i 13.15 (A5a), z powodu decyzji użytkownika z 2026-11-29. To nie jest porażka kryterium, tylko brak dowodu, który nazywam.
- Otwarte pozycje mają właściciela: Lista odbioru niżej, R1, R2, B-1, B-2, K1–K7.
- Gdy pierwszy bieg żywych bramek na HEAD w odbiorze da nowy czerwony krok poza znanymi (DW-156 prefiks `watch-keys-paused-left:`, DW-369, DW-255, DW-230), werdykt zmienia się na `rejected` do czasu poprawki.

## Lista odbioru (dla `fp-acceptance`, zbiorczy plan epik 10, 11 i 13 na UM760)

Warunki wstępne:
1. Build z HEAD mastera (Core z polem `repeat` i faktem `ringRecovered`), nie hotfix drivera na zainstalowanej wersji (A2a). Tag `v<semver>` to decyzja użytkownika.
2. Odbiór jest poza przełącznikiem `live_checks`, ale żywe kontrole w nim uruchamia tylko sesja odbioru, za zgodą użytkownika.
3. Kafelek kontroli i kopia profilu jak w Notes epiki 2026-11-27; następnego odcinka i pozycji paneli nie klika agent.

Pozycje:
1. **Żywe bramki na HEAD (Done when 8, A5a).** `tools/check-netflix-dpad.ps1`, `tools/check-netflix-pause.ps1`, `--smoke netflix`, `tools/check-osk-netflix.ps1`. Znane czerwone: krok 14 `watch-keys-paused-left` (DW-156, teraz po prefiksie, DW-373), `[16] inputHookReregistered` (DW-369), krok 8e (DW-255), krok 9b (DW-230). `watch-keys-r5:` i `watch-keys-next-late:` nigdy nie są wykluczone (DW-373).
2. **Prawdziwy pilot na `watch` (Done when 1–7).** ↓: pasek z ringiem na play/pauzie albo na pamiętanej kontrolce; ←/→ po rzędzie bez zawijania; ↑/↓ między osią a rzędem; OK otwiera panele odcinków i prędkości (najechanie) oraz dźwięku i napisów (`click()`); Back: panel → przycisk → schowany pasek → `history.back`; pasek chowa się po 5 s, ring najpóźniej po 6 s; panel trzyma pasek; trzymana strzałka na osi bez przyspieszenia (`repeat`); suwak głośności ±10 %, tylko głośność odtwarzacza; wyjście z aplikacji przy pasku albo panelu → pauza bez paska i ringu, OK wznawia (W8); J5 przez pasek; pamięć kontrolki: następny odcinek zachowuje, inny tytuł i przeładowanie czyszczą.
3. **DW-374:** OK na `episode-pane-back` i na sezonie w panelu odcinków; która lista jest widoczna i czy ring stoi na widocznej pozycji. Wybór pozycji na koncie robi użytkownik.
4. **DW-219 / DW-134:** nakładka przerywająca i przycisk pominięcia naraz: ring i OK na nakładce. „Nie dotyczy”, gdy nie wystąpią.
5. **DW-371:** R5 z prawdziwym przyciskiem pominięcia (czołówka): rekord `watch-keys-r5` z `checked: true`.
6. **DW-339:** seria „Usuń” w OSK z prawdziwego pilota-myszy: koniec po wyjściu kursora z okna i po puszczeniu przycisku poza oknem.
7. **DW-299 / DW-375:** OSK bez pola na `search` daje fokus polu wyszukiwania; `input-active` i `textFocus{true}` w logu; kroki 1b i 5b `check-osk-netflix.ps1`.
8. **Pierwsze żywe przebiegi narzędzi 13.12 i 13.15:** `tools/probe-slow-netflix.mjs` z `check-smoke` (DW-186); krok 4 `check-netflix-screens.ps1` (DW-229); sondy paska i panelu na wspólnym kliencie CDP z kontrolą id wideo (DW-213, DW-364: czy `getMovieId` zgadza się z wpisem `Episode`); dryf zakładki (DW-365); wykluczenie po prefiksie w werdykcie D-pada (DW-373).
9. **Pomiary na koncie (tylko za zgodą użytkownika):** DW-86 (prawdziwy `limit`, dwa inne strumienie), DW-87 (inny profil), DW-88 (profil z PIN-em).
10. **Obserwacje powtarzające się:** DW-230 (9b), DW-369 (krok 16), DW-255 (8e, 3 kolejne przebiegi), `foregroundDenied` (okno spoza aplikacji bierze pierwszy plan w kroku 13 kontroli D-pada; przebieg dev 13.10 `-211838`, powtórka PASS, `P13.10:142`, `:147`), DW-126, DW-150 (zabłąkane klawisze), DW-151 (`pageRingRecovered` w logu po przerysowaniu wiersza), DW-156, DW-165. Flaki testów jednostkowych DW-344 i DW-348 (właściciel epic-deploy-resilience) poza pilotem.

## Decyzje `(auto)` epiki (do potwierdzenia albo uchylenia przez użytkownika)

- 13.1: bramka profilu kopii sondy idzie przez kafelek 1, jak `check-netflix-pause` (`9882b128`).
- 13.2 (Sally): W11, pasek chowa się po 5 s bez klawisza.
- 13.3 (Winston): AD-6 i AD-7 (pasek, W6, `repeat` w `action`, fakt `ringRecovered`); AD-1 bez zmian.
- 13.4 (Sofia): ostateczny Done when z 9 punktów; przypisanie DW-364…DW-368 (Notes epiki 2026-11-28).
- 13.5 D1: obcy pokazany przycisk na `watch` to nakładka.
- 13.11: krok 9b kontroli pauzy nazywa przyczynę (`c94a92e`).
- Plany 13.6–13.10: D1–D9 (zakres OK, Back w panelu, `CHROME`, lista odcinków, oś czasu, jedna droga klawiszy, krok suwaka, klucz pamięci, strażnik R5, przechadzka po elementach); żywy przebieg w dev (13.8 D7, 13.9 D7).
- 13.13 D1–D5: `onOskOpened` po `osk(true)`, pamięć „pole w odcinku” w `text-focus.ts`, przywrócenie bez `set`, fakt tylko z `action` i `tick`, `dropOsk` jak `osk{false}`.
- 13.15 D1–D3: lista sanitizera 5/3, wykluczenie po prefiksie, DW-370 i DW-372 bez kodu.
- Ticket lead 13.13 (2026-11-29 (auto)): etap weryfikacji wyłączony w trakcie wpisu (`62e7332a`).

## Otwarte pytania

1. Czy przed zbiorczym odbiorem ma być tag `v<semver>` (wydanie Core z `repeat` i `ringRecovered`), czy odbiór biegnie na buildzie z mastera? Decyzja użytkownika (A2a).
2. Czy po zbiorczym odbiorze wracają żywe kontrole, a jeśli tak, czy w kształcie K4 (dev raz + bieg na HEAD po partii), czy z etapem weryfikacji?
3. Przyczyna przestojów L-B: bez logów sesji retro jej nie potwierdza. Czy Nimbalyst zachował logi sesji przeglądu 13.10 i weryfikacji 13.7?

## Założenia

- Epika z argumentu `-H _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-player` (folder; `tickets.py status <folder>` kod 0).
- `pending_tickets` puste; żaden wymuszony `rejected`.
- Werdykt `accepted-with-open-items` bez decyzji człowieka; znaczy „gotowa do zbiorczego odbioru”.
- Poprzednie retro: epic-deploy-resilience (poprzednia epika w kolejności `epics`: … 11, 13).
- Zakresy: od baseline planu do scalenia wpisu (gałęzie worktree), nie od baseline do następnego baseline, bo każdy wpis to jedna gałąź z jednym scaleniem; zakres całej epiki `423e6d3..2163ea5` z commitami spoza epiki odfiltrowanymi po ścieżkach.
- `bmad-review` nie biegł na całym diffie; inline tylko granice wpisów (B). Subagentów nie użyto.
- Przestoje (L-B), worktree na `37c4012` (L-D) i przyczyna z BL: źródło to handoff Build leada, nie drzewo.
- Każda pozycja Action items i Rekordy decyzji to propozycja bez zatwierdzenia.
- Retro nie uruchomiło żadnej żywej kontroli ani aplikacji (live checks off by user decision 2026-11-29).
