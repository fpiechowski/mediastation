---
epic: epic-daily-use
date: 2026-11-29
verdict: accepted-with-open-items
criteria: declared
headless: true
---

# Retrospektywa: epic-daily-use

Stan: Phase 1, 2, 4 i 5 zrobione; Phase 3 pominięta (tryb headless). Ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series; komenda z AGENTS.md). HEAD retro: `f3861360` (scalenie 14.9, ostatni commit epiki).

Werdykt maszynowy nie jest odbiorem użytkownika. `accepted-with-open-items` znaczy „gotowa do odbioru użytkownika na UM760”. Epika nie jest zamknięta. Zamyka ją Sofia po „accepted” użytkownika.

Skróty źródeł: `P14.n:L` to plan wpisu 14.n, linia L (`tickets/<plik>-plan.md`); `DW-n` to wpis `deferred-work.md`; `BM` to `build-metrics.jsonl` tej epiki (`build_metrics.py summary`); `EL` to stan Epic leada (`%TEMP%\mediastation-briefs\epic-daily-use-state.md`) i brief tej sesji (`epic-daily-use-retro.md`); `RV` to handoff sesji „Review: epic-daily-use” (`d4b50982-d69d-4b84-8654-b5b60e06f4f1`), przegląd diffu całej epiki uruchomiony przez to retro.

## Podsumowanie epiki

**Wpisy (kolejność z `tickets.py status`):** 14.1, 14.2, 14.3, 14.4, 14.5, 14.8, 14.10, 14.6, 14.13, 14.11, 14.7, 14.12, 14.9. Wszystkie 13 mają `status: done` i `state: done`. `pending_tickets` jest puste. Żaden wpis nie stoi na `built`. Każdy wpis ma `hitl = false`.

**Kolejność scaleń (inna niż kolejność tabel, bo dwa Ticket leady biegły naraz, EL):** 14.8 `ecbf2618`, 14.5 `3d73a6f9`, 14.1 `43bda907`, 14.13 `000f0549`, 14.11 `e1bf57df`, 14.2 `978fe1a8`, 14.10 `aad4f372`, 14.3 `20f35d8d`, 14.6 `15ca3404`, 14.4 `047e3a1e`, 14.7 `b2262015`, 14.12 `e0d48e53`, 14.9 `f3861360`.

**Zakresy.** Każdy wpis to jedna gałąź `ticket/14.n-…` z jednym scaleniem, więc zakres wpisu to `<scalenie>^1..<scalenie>^2` (gałąź), a jego diff to `git diff <scalenie>^1 <scalenie>`. Zakres „od baseline do następnego baseline” nie działa tu: 14.1 i 14.8 mają tę samą bazę `34eeec28`, bo biegły naraz.

| Wpis | Baseline planu | Scalenie | Commity gałęzi | Pliki / +linie / −linie |
|---|---|---|---|---|
| 14.8 | `34eeec28` | `ecbf2618` | 8 | 5 / 342 / 4 |
| 14.5 | `ecbf2618` | `3d73a6f9` | 5 | 6 / 392 / 59 |
| 14.1 | `34eeec28` | `43bda907` | 5 | 9 / 754 / 8 |
| 14.13 | `3d73a6f9` | `000f0549` | 8 | 8 / 386 / 29 |
| 14.11 | `000f0549` | `e1bf57df` | 5 | 7 / 261 / 6 |
| 14.2 | `43bda907` | `978fe1a8` | 7 | 15 / 1793 / 133 |
| 14.10 | `e1bf57df` | `aad4f372` | 6 | 13 / 463 / 5 |
| 14.3 | `978fe1a8` | `20f35d8d` | 5 | 16 / 1756 / 23 |
| 14.6 | `aad4f372` | `15ca3404` | 6 | 6 / 540 / 34 |
| 14.4 | `20f35d8d` | `047e3a1e` | 7 | 23 / 1431 / 55 |
| 14.7 | `15ca3404` | `b2262015` | 5 | 16 / 1227 / 0 |
| 14.12 | `480279e7` (próba 1: `047e3a1e`) | `e0d48e53` | 8 | 6 / 298 / 12 |
| 14.9 | `7f5fa171` | `f3861360` | 4 | 6 / 176 / 10 |

Cały zakres epiki: `34eeec28..f3861360`, 95 commitów, 13 scaleń, 13 zmierzonych (`git_evidence.py`), 95 plików, +9802 / −351. Na pierwszej linii mastera są też 3 commity Epic leada bez gałęzi: `4836e3e3` (decyzja 14.6), `fdc09933` (decyzja 14.12), `8524a56e` (DW-395 i DW-348).

**Inwentarz dowodów.**
- Dostępne: plik epiki (Done when 1–8, Boundaries, „Must not change”), `tickets.toml`, 13 planów, 10 plików bugów, rejestr `deferred-work.md`, `build-metrics.jsonl` (14 linii, 13 wpisów; 14.12 ma dwie: próba `blocked` i próba udana), briefy etapów i logi kontroli scalenia w `%TEMP%\mediastation-briefs\14.*`, stan Epic leada, historia git, retro epic-netflix-player.
- Brak: logi sesji Nimbalyst (Ticket lead, Plan, Dev). Lekcje procesu stoją więc na planach, metrykach, commitach i EL. Pierwszy przebieg kontroli scalenia 14.10 nie ma logu (EL).
- Wpisy 1, 7 i 9 (story) budowały się z `tickets.toml`; pozostałe z plików bugów (Notes epiki).

## Ustalenia

Dyspozycje: **fix** (do zbudowania), **defer** (z właścicielem), **accept** (przyjęte odchylenie; kolejne retro go nie zgłasza).

### A. Widoki zbiorcze

**A1. Rozmiar plików (god-class).** Ranking `files` z `git_evidence.py`, potem odczyt obecnej długości.
- `src/MediaStation.Core/Supervise/SupervisorRun.cs`: 542 → 1120 linii (+625 / −120). Trzy wpisy dopisały do niego po kawałku: 14.2 (handoff z breakaway, obserwacja nowego supervisora), 14.3 (plik próby, wznowienie okresu próbnego), 14.4 (błąd configu, czyszczenie listy odrzuconych), oraz 14.9 (stałe powodów). Żadna sesja nie widziała całości. Nowe typy poszły do osobnych plików (`ProbationFile.cs` 135, `RejectedVersions.cs` 180, `RollbackPolicy.cs` 120, `NewSupervisorProcess.cs` 281), ale przepływ (start, obserwacja, handoff, rollback, próba, odrzucenie) został w jednej klasie. To kandydat do podziału, nie błąd: zachowanie pokrywają testy `SupervisorRun*Tests` (809 + 416 + 398 + 207 nowych linii). **defer** (Sofia, wpis w backlogu: podział `SupervisorRun` na przepływ handoffu, okres próbny i listę odrzuconych, bez zmiany zachowania; przed następną zmianą AD-17).
- Inne pliki kodu rosną mało: `DisplayChangeReporter.cs` 116 (nowy), `Win32DisplayLayoutReader.cs` 107 (nowy), `Updater.cs`, `HookWatchdog.cs`, `AudioRouterEngine.cs` w normie. **accept.**

**A2. Architektura (zależności).** Nowe porty idą przez istniejący wzór Core-port / App-adapter: `IProbationFile` → `ProbationFileStore`, `IConfigStamp` → `ConfigFolderStamp`, `IWindowGhosting` → `Win32WindowGhosting`, `IDisplayChangeSource` → `SystemEventsDisplayChangeSource` (P14.3, P14.4, P14.10, P14.7, sekcje Auto Run Result). Decyzja startu (`StartDecision.DisablesWindowGhosting`) jest w Core, jak inne decyzje CLI. Nie widzę nowego cyklu ani zależności Core → App. Zakres sprawdzenia: lista plików i opisy planów, bez narzędzia grafu zależności (projekt go nie ma). **accept.**

**A3. Mapa duplikacji.**
- Napisy powodów porażki przełączenia były w dwóch miejscach (`SupervisorRun` tworzy, `RollbackPolicy.IsTransientFailure` porównuje). 14.9 dał im stałe (`aa9b4c9d`). **accept** (naprawione w epice).
- Wspólne pliki dwóch wpisów: `NativeMethods.txt` (14.2 i 14.10 dopisały nazwy API, konflikt rozwiązany sumą wierszy), `CompositionRoot.cs` (14.3, 14.4 i 14.7, różne linie, scalenie bez konfliktu), `SupervisorRun.cs` (14.2 → 14.3 → 14.4 w łańcuchu `after`). Wynik zgodności całego `SupervisorRun` z AD-17 jest w sekcji B. **accept** (po teście na `master`: build 0, 5454 zielonych po 14.10, EL).

**A4. Rozjazd ze wzorcem.**
- **A4a. Polskie komentarze w kodzie.** `_bmad/custom/languages.toml` daje kodowi i komentarzom angielski. W dodanych liniach diffu epiki (`src`, `tests`, `web`, `tools`) jest 16 linii z polskimi znakami. 14 z nich to 14.13: `src/MediaStation.Core/Orchestrator/Orchestrator.Startup.cs:89-95` (dopisek do `<summary>` `OnSystemResumed`) i `tests/MediaStation.Core.Tests/OrchestratorStartupTests.cs:99-100`, `:150-151` i dalsze. Oba pliki miały polskie doc-komentarze już przed 14.13 (na `3d73a6f9`: 19 linii w `Orchestrator.Startup.cs`, 12 w `OrchestratorStartupTests.cs`), a 14.13 dopisał tekst do istniejących polskich bloków. AGENTS.md („Languages”) mówi: istniejącego tekstu się nie przepisuje, język pliku zmienia się przy edycji tylko, gdy zmiana jest mała. Dopisek w języku bloku jest z tą regułą zgodny. Pozostałe 2 linie (`DisplayLayout.cs`, `Win32DisplayLayoutReader.cs`) to cytaty nazwy sekcji AD-8 („Przestrzeń współrzędnych”) w angielskim komentarzu, nie proza. Plan 14.9 odrzucił tłumaczenie komentarzy `AudioRouterEngine` i `InputHub` z tego samego powodu (`P14.9:103`). Epika nie dodała polskiego komentarza w pliku, który był po angielsku. **accept.**
- **A4b. Nowe wpisy logu bez nazwy w architekturze.** Architektura nazywa wpisy logu supervisora i hooka (np. `superviseProbationEnded`, `superviseChildConfigBlocked`, `inputHookReregistered`). Epika dodała wpisy, których AD nie nazywa: `superviseProbationResumed` (14.3, D6; EL), `displayChanged` i `oskRepositioned` (14.7; `displayChanged` jest w Done when 4 epiki, nie w AD), `updateCheckCancelled` i `updateCheckDropped` (14.5). Odbiór na UM760 czyta `displayChanged` jako dowód pokrycia ekranu, więc nazwa i pola powinny być w AD. **defer** (Winston, rekoncyliacja: AD-17 `superviseProbationResumed`, `updateCheckCancelled`, `updateCheckDropped`; AD-9/AD-15 `displayChanged` z polami `seq`, `monitor`, `shellDpi`, `shell`, `foreground`, `shellCovers`, `foregroundCovers` i `oskRepositioned`).
- **A4c. Każdy plan ma ostrzeżenie `oversized`.** 13 z 13 planów ma `warnings: [oversized]` (frontmatter). Plany 14.2, 14.3, 14.4 mają 32–37 KB. Ostrzeżenie nie zmienia już niczego, bo jest zawsze. **defer** (Smithy, `bmad-build-auto`: próg albo struktura planu dla wpisów z dużą macierzą I/O; albo jawna decyzja, że `oversized` w tym projekcie jest normą).

**A5. Zgodność ze specem (Done when epiki).**
- **Done when 1 (aktualizacja, AD-17):** spełniony w kodzie i testach. 14.2: breakaway, czekanie na event gotowości, cofnięcie przy `newSupervisorExited`/`newSupervisorTimeout` (P14.2, Auto Run Result; DW-356, DW-357 `done`). 14.3: plik próby, wznowienie po restarcie (DW-328 `done`). 14.4: błąd configu bez trwałego odrzucenia (DW-376 `done`). **A5a. Dowód „pada przed poprawką” w 14.2, 14.3 i 14.4 to błąd kompilacji testów na bazie** (P14.3:195 „CS0246 … nie istnieją na bazie”, P14.2 Auto Run Result „kompilacja bazy pada”, P14.4:145 „brak `IConfigStamp`…”). Taki dowód pokazuje, że testy wymagają nowych typów, a nie że stara logika dawała zły wynik. Done when 1 mówi „każdy pada na kodzie przed poprawką”: litera jest spełniona, sens tylko częściowo. 14.5, 14.8, 14.13 mają dowód z asercji (exit 2 z nazwami czerwonych testów). **accept** dla tej epiki (prawdziwą drogę i tak sprawdza odbiór na UM760); lekcja K4.
- **Done when 2 (przycisk aktualizacji):** spełniony, 14.5, dowód z asercji (P14.5:115).
- **Done when 3 (Home):** spełniony w kodzie i testach: DW-31 przez `DisableProcessWindowsGhosting` (14.10), bilet 24 przez `ShowShell` przy wybudzeniu (14.13), DW-333 przez odświeżenie hooków co 10 s (14.6). `tools/check-home-s10.ps1 -SelfTest` nie był potrzebny: epika nie zmieniła `tools/` (`git diff --stat 34eeec28 f3861360 -- tools` pusty). Odchylenie 14.6 od `verify` (udane odświeżenie bez wpisu logu, AD-8 wygrywa) jest zapisane w `description` (`4836e3e3`). **accept.**
- **Done when 4 (okno):** spełniony w testach: 14.11 (`SW_SHOWNOACTIVATE` dla okna kiosku), 14.7 (OSK przelicza położenie, wpis `displayChanged`). Mechanizm 14.11 pochodzi z odczytu kodu i dokumentacji, nie z pomiaru (P14.11, „Ryzyka resztkowe”). Odbiór na UM760.
- **Done when 5 (audio):** spełniony dla przypadku z testu, 14.8, fałszywy backend sesji (8 testów pada przed poprawką, P14.8:81). Nie jest spełniony, gdy sesja nadal nie wróciła w chwili sprzątania po awarii: wpis wychodzi z dziennika bez odciszenia (B5). Czy to szkodzi, zależy od tego, czy Windows pamięta wyciszenie procesu (pytanie (2) DW-321). Pomiar w odbiorze (punkt 10), potem RM3.
- **Done when 6 (kropka):** spełniony, 14.12, Vitest (`tabRunningDot.test.ts`, 2407 testów zielonych). Wymagał zmiany tokenów DESIGN.md przez Sally w worktree wpisu (`4407fc13`; decyzja `fdc09933`). Pigułka jest szersza o 36 px (P14.12, „Ryzyka”).
- **Done when 7 (weryfikacja zintegrowana):** spełniony co do wyniku (`master` po 14.9: 5639 zielonych, `P14.9:122`), z odchyleniami od „raz”: kontrola scalenia 14.10 biegła dwa razy (pierwszy przebieg bez logu, 1 czerwony bez nazwy; EL), Dev 14.11 trzy pełne przebiegi (DW-348 dwa razy; EL), Dev 14.13 dwa pełne przebiegi i cztery przebiegi biblioteki App po jednym czerwonym bez nazwy (P14.13, „Ryzyka”). Każdy żywy punkt w planach ma `not-applicable` z powodem `live checks off`. **accept** (przyczyna to flaki DW-348 i DW-395, właściciel `initiative-headless-tests`); lekcja K3.
- **Done when 8 (rejestr):** spełniony. 8 wpisów z właścicielem epiki ma `status: done` (DW-31, DW-321, DW-328, DW-333, DW-356, DW-357, DW-376, DW-380). DW-40 i DW-392 mają `Update 2026-11-29 (auto), sweep 14.9` i nowego właściciela „odbiór epic-daily-use na UM760 (fp-acceptance)” (`aa9b4c9d`).
- **„Must not change”:** udany handoff, rollback po 3 startach, adopcja żywych aplikacji i kolejność mute → minimize są w macierzach planów 14.2–14.4 jako „bez zmian” i mają testy regresji (P14.4, Auto Run Result „Udany handoff, rollback po 3 nieudanych startach z innym powodem i adopcja żywych aplikacji bez zmian”). Przegląd całości nie znalazł zmiany tych reguł w kodzie (sekcja B). Jedno ryzyko jest otwarte: przy breakaway żywe aplikacje starego dziecka mogą zginąć z jobem instancji (B6, DW-392); kod adopcji jest bez zmian, ale nie ma czego adoptować.
- **A5b. Rejestr `done` na samych testach.** DW-31, DW-328, DW-333, DW-356, DW-357 i DW-376 mają `status: done`, choć ich przyczyna była obserwacją na żywo, a epika miała wyłączone kontrole na żywo. Każdy z nich ma w planie ryzyko „sprawdza odbiór na UM760”. **accept** (reguła AGENTS.md: nie parkować wpisu dla UM760); odbiór niżej pokrywa każdy z nich, a czerwony wynik w odbiorze otwiera nowy wpis.

### B. Przegląd diffu (bmad-review, soczewki adversarial, edge-case, verification-gap)

Źródło: RV. Zakres: kod `src/`, `tests/`, `web/`, `tools/` w `34eeec28..f3861360` (72 pliki, +6739 / −327; `tools/` bez zmian), bez `_bmad-output/**`. Każda soczewka w osobnym podagencie sesji Review. Bez testów i przebiegów na żywo. Wynik: 0 blocking, 6 should-fix (B1–B6), 15 nitów (B7–B21). Ustalenia B1, B3 i B5 sprawdziłem ponownie w kodzie (`git grep SessionEnding` w `src/` pusty; `VersionFolderStore.cs:146-163` czyta tylko `GetLastWriteTimeUtc`; `AudioRouterEngine.cs:337-351` liczy wpis bez sesji jako `cleared`).

**Szwy biletów w `SupervisorRun.cs` (14.2, 14.3, 14.4):** zgodne z AD-17. Handoff pisze plik próby przed przepięciem zadania (`:878`); rollback z przyczyną przejściową pisze plik z licznikiem na limicie (`:782`); odrzucenie planu usuwa plik (`:778`); kod 3 nie jest nieudanym startem (`:276`); `configErrors` z eventu albo kodu 6 (`:281`); `ClearRejected` przed sprzątaniem (`:453-462`). `superviseProbationResumed` zgadza się z regułą „Odczyt” AD-17 (`SupervisorRun.cs:496-502`, `ProbationFile.cs:129-130`); AD-17 go tylko nie nazywa (A4b).

**Should-fix**
- **B1. Restart Windows w okresie próbnym liczy się jako nieudany start** (adversarial, PLAUSIBLE). `SupervisorRun.cs:276-287`, `:583-592`; w `src/` nie ma obsługi `SessionEnding` ani `WM_QUERYENDSESSION`. Koniec dziecka bez gotowości przy restarcie albo wylogowaniu 14.3 zapisuje w `probation.json` jako nieudany start. Scenariusz: wersja B ma 2 nieudane starty, Eliza restartuje Windows w czasie startu 3: licznik 3, rollback i odrzucenie B w czasie zamykania sesji. To osłabia cel DW-328 (Done when 1). Wynik zależy od kolejności, w jakiej Windows kończy dziecko i supervisora. **fix** (RM1).
- **B2. `Reject` nadpisuje nieczytelną listę odrzuconych** (adversarial). `SupervisorRun.cs:822-828` wobec osłony w `:685-689`. Kod sprzed epiki (`34eeec28:493`); to DW-378, który 14.4 już odroczył (P14.4 `deferred` 1). **defer** (DW-378, właściciel bez zmiany).
- **B3. `ConfigFolderStamp` czyta tylko mtime** (adversarial nit + edge-case should-fix). `src/MediaStation.App/Supervise/VersionFolderStore.cs:146-163`. Plik configu skopiowany z Explorera albo z pendrive'a zachowuje starszy `LastWriteTime`, więc wpis `configErrors` nie znika po prawdziwej naprawie: DW-376 wraca. **fix** (RM2).
- **B4. Koniec reguły nie odcisza pidu bez sesji** (adversarial, PLAUSIBLE). `AudioRouterEngine.cs:180-189`, `:267-277`. `ForgetAbsentPidsWithoutMuteRule` i `UnmuteAll` usuwają pid bez sesji z dziennika bez odciszenia. Gdy Windows pamięta wyciszenie per proces, następna sesja wraca wyciszona. To ten sam przypadek co P14.8 `deferred` (pytanie (2) DW-321). **defer** (RM3: pomiar w odbiorze, potem wpis naprawczy).
- **B5. `ClearStaleMutes` liczy wpis bez sesji jako odciszony** (adversarial; kod z 11.3 `e868233d`). `AudioRouterEngine.cs:337-351`: przy sprzątaniu po awarii wpis żywego procesu bez sesji daje `audioStaleMuteCleared {sessions: 0}` i wychodzi z dziennika. 14.8 trzyma takie pidy w dzienniku, więc ta droga zdarza się teraz częściej. Done when 5 („następny start odcisza każdy proces… także gdy jego sesja zniknęła”) działa więc tylko wtedy, gdy sesja wróciła przed sprzątaniem. Test 14.8 tego przypadku nie ma. **defer** (RM3, razem z B4 i B18).
- **B6. Handoff z breakaway a żywe aplikacje** (adversarial, PLAUSIBLE; kod 11.11). `SupervisorHandoffPlatform.cs:88-101`, `SupervisorRun.cs:917-922`: breakaway ma tylko nowy supervisor; Edge i Moonlight starego dziecka zostają w jobie instancji. Jeśli przesłanka DW-356 jest prawdziwa (koniec instancji kończy job), każdy handoff kończy żywe aplikacje, a to łamie „Must not change: adopcja żywych aplikacji po restarcie”. To DW-392. **defer** (DW-392, odbiór punkt 1; czerwony wynik zmienia werdykt).

**Nity**
- B7 `SupervisorRun.cs:1030-1052` (`ObserveAsync`): brak ponownego odczytu eventu przed `Kill`; event w 29,99 s zostawia sierotę (14.2 Review uznał okno za mikrosekundy). B8 `:1041-1051`: gdy `Kill` rzuci, stary i tak cofa zadanie, więc działają dwa supervisory. B10 `:929-933`: po odmowie breakaway błąd `WaitForExitAsync` daje kod 1 i nowy ginie z jobem. B11 `:917-933`: każdy odmówiony breakaway dokłada czekającego supervisora, a sprzątanie pomija zajęte katalogi. B13 `:513-545`: odczyt pliku próby ma budżet około 400 ms; blokada antywirusa przy logowaniu daje `Unreadable` i DW-328 wraca. B14 `AtomicFile.cs:13-18`: brak flush na dysk przed `File.Move`; po zaniku zasilania plik może być pusty. **defer** (RM4: jeden wpis rejestru „brzegi supervisora po 14.2–14.4”, backlog; B11 i B13 też w odbiorze, punkty 1 i 2).
- B9 `SupervisorRun.cs:981`, `:1054`: anulowanie w czasie obserwacji pomija `RestoreTask` i `DeleteProbation`; produkcja daje `CancellationToken.None`. **accept.**
- B12 `SupervisorRun.cs:271-287`, `:878`, `CompositionRoot.cs:533-546`: `--apply-version` w okresie próbnym przed gotowością; kod 15 liczy się jako nieudany start, a `rollbackTo` może wskazać wersję bez gotowości. Droga tylko dla autora (ręczne N+1). **defer** (RM4).
- B15 `HookWatchdog.cs:34`, `:103`: po cichej utracie hooka do 10 s bez Home; odświeżenie co 10 s stawia hooki MediaStation przed hookiem Moonlighta. **defer** (odbiór punkt 6: Home w ciągu 10 s po przerwie; klawisze w strumieniu Moonlight).
- B16 `DisplayChangeReporter.cs:55-73`: odczyt układu zaraz po `DisplaySettingsChanged`, bez debounce; `displayChanged` może pokazać stan sprzed zmiany rozmiaru okien, a odbiór czyta ten wpis. Ten sam przypadek co P14.7 `deferred`. **defer** (odbiór punkt 9: wpis porównany z ekranem; D1 Winston przy nazwie wpisu).
- B17 `SupervisorRun.cs:453-456`: lista czyszczona tylko przy gotowości; zmiana configu później nie przywraca oferty do restartu. **defer** (RM4).
- B18 `AudioRouterEngine.cs:180-189` z `PruneDead`: martwy proces root wychodzi z dziennika, więc `audioStaleMuteUnrecoverable` nie pojawi się dla roota. **defer** (RM3).
- B19 `WindowCommandExecutor.cs:195-196`, `Win32WindowApi.cs:25-31`: `IsChromiumKiosk` pasuje do każdej klasy `Chrome_WidgetWin_*`, więc aplikacja exe na Electronie też dostaje `SW_SHOWNOACTIVATE`; brak testu gałęzi z nieudanym `TakeForeground`. **defer** (RM4 osobna linia; dziś `apps.json` nie ma takiej aplikacji, sprawdza odbiór punkt 8).
- B20 (verification-gap) `WindowOskPort.cs:416-423` → `OskWindow.xaml.cs:107`: prawdziwe `OskWindow.Reposition` po zmianie monitora i DPI sprawdzają tylko testy `Category=Desktop` (`OskWindowPlacementTests.cs:19`), które teraz nie biegną. Regresja tego kroku nie zawiedzie żadnego testu. **defer** (odbiór punkt 9; gdy testy Desktop wrócą, przypadek Desktop „Reposition po zmianie monitora i skali”).
- B21 AD-17 nie nazywa `superviseProbationResumed` (A4b). **defer** (D1).
- Język (zadanie 1 RV): zgodny z A4a. Jedyny całkiem nowy polski tekst to `<summary>` nowego testu `OrchestratorStartupTests.cs:99-100` w pliku z polskimi komentarzami. Polskich tekstów logów nie ma. **accept.**

### C. Lekcje procesu

Źródła: EL, BM, plany. Logów sesji brak, więc przyczyny znam tylko z EL.

- **C1. Dwa Ticket leady naraz.** Przy wyłączonych kontrolach na żywo Epic lead budował dwa wpisy naraz, gdy ich pliki się nie pokrywały (decyzja `(auto)`, EL). Zysk: 13 wpisów w jednym dniu (BM: span 13:22–18:37 UTC). Koszt: konflikty add/add w `build-metrics.jsonl` przy prawie każdym scaleniu i jeden konflikt kodu (`NativeMethods.txt`, 14.2 i 14.10). `fp-epic-lead/SKILL.md:24` dalej mówi „start the next only after the last is merged: one session at a time drives the live machine”. Decyzja (auto) jest więc odchyleniem od skilla. Retro epic-netflix-player (K3) proponowało tę samą regułę. **defer** (Smithy, `fp-epic-lead`: przy `live_checks = false` do dwóch Ticket leadów naraz, gdy ich Code Map się nie pokrywa; przy `live_checks = true` jeden).
- **C2. Konflikty `build-metrics.jsonl`.** Każda gałąź dopisuje linię do tego samego pliku w folderze epiki, więc scalenie daje add/add (EL: 14.1, 14.13 i dalej). Epic lead rozwiązał je sumą wierszy bez re-drive. **defer** (Smithy, `fp-ticket-lead`/`fp-epic-lead`: Ticket lead pisze linię metryk do pliku w briefs folder, a Epic lead dopisuje ją w głównym checkoucie po scaleniu; albo `.gitattributes merge=union` dla tego pliku).
- **C3. Flaki w pełnym `dotnet test`.** DW-348 co najmniej 4 razy w epice (DW-348 `Update` Epic leada), nowy DW-395 (14.12, gałąź bez C#). Przez to kontrola 14.10 biegła dwa razy, Dev 14.11 trzy razy. Reguła „raz” z `merge_checks` zadziałała w 14.12: czerwony flak został wpisem DW, gałąź scalona. Ale pierwszy przebieg 14.10 nie zapisał wyjścia, więc nazwy czerwonego testu nie było. **defer** (Smithy, `fp-lead-core.toml` `merge_checks` i `fp-ticket-lead`: wyjście każdej kontroli scalenia zawsze do pliku logu, z nazwami czerwonych testów; DW-348 i DW-395 do `initiative-headless-tests`).
- **C4. Niezależny przegląd 14.2 znalazł prawdziwy błąd.** Przegląd w dev 14.2 odroczył `ReadyEventExists` przy odmowie dostępu jako „medium (unverified)”. Niezależny przegląd go załatał (`ade64528`): żywy nowy supervisor ginąłby po 30 s. Dał też DW-392, DW-393, DW-394. Koszt: 142 min aktywnie (BM, etap `review`), najdłuższy etap epiki. **accept**; lekcja: wpis o ryzyku `high` w ścieżce bez kontroli na żywo dostaje niezależny przegląd, jak 14.2.
- **C5. Limit 5 h.** Około 17:00–18:00 limit zatrzymał sesje; wznowione po resecie (EL). BM: dev +169 pp limitu 5 h w sumie, plan +36 pp. **accept** (to skutek C1: dwie budowy naraz zużywają limit szybciej); lekcja w C1: budżet limitu przy dwóch budowach naraz.
- **C6. Sesje nie znały swojego sessionId.** Sesje Ticket leadów i etapów często nie znały swojego `sessionId` (EL). `fp-lead-core/references/sessions.md:16` mówi, jak go znaleźć (`list_recent_sessions` ze znakiem `[CURRENT]`), ale tylko dla Leada, który pisze brief. **defer** (Smithy, `fp-lead-core` `references/sessions.md`: każdy brief daje delegatowi zdanie „twój sessionId: `list_recent_sessions` z tytułem, wiersz `[CURRENT]`”).
- **C7. Zmiana DESIGN.md w worktree wpisu.** 14.12 zablokował się na planie (próba 1, `blocked`: „poprawka wymaga zmiany tokenów DESIGN”). Sally zmieniła tokeny w worktree wpisu (`4407fc13`), wzór 14.1 i 13.2. To działa, ale dokument UX zmienia się przez scalenie wpisu, a inne sesje go czytają. W tej epice nikt inny go nie czytał. **accept**; Initiative Lead ma o tym wiedzieć (Open).
- **C8. Render skilla `[WinError 5]`.** Plany 14.10 i 14.6 trafiły na `[WinError 5]` przy rename i użyły `tools/render-skill-retry.py` (P14.10, P14.6, Auto Run Result). Reguła AGENTS.md zadziałała. **accept.**

## Weryfikacja zachowania

Nie uruchomiłem aplikacji ani żadnej kontroli na żywo: kontrole na żywo są wyłączone (`live_checks = false`, decyzja użytkownika 2026-11-29). Retro nie uruchomiło też testów: dowody są w planach i logach scalenia (`master` po 14.9: `dotnet test --filter "Category!=Desktop"` 5639 zielonych, `P14.9:122`). Zachowanie na prawdziwym sprzęcie (TV na HDMI, pilot, restart Windows, wybudzenie, prawdziwy job zadania przy handoffie) nie było sprawdzone w żadnym wpisie. Sprawdza je odbiór użytkownika na UM760 (lista niżej).

## Realizacja działań z poprzedniego retro (epic-netflix-player, 2026-11-29)

| Pozycja (właściciel) | Wylądowała? | Dowód |
|---|---|---|
| R1 `covers` CAP-9 epiki 13 i właściciele 20 wpisów rejestru (Sofia) | tak | `tickets.toml` inicjatywy: `epic-netflix-player` `covers = ["CAP-8", "CAP-9"]`; epiki 10/11/13 zamknięte (`a904e2ae`) |
| R2 AD-7 brzmienie `ringRecovered`, AD-13/AD-17 zdanie o wydaniu Core (Winston) | brak dowodu | jedyna zmiana architektury w zakresie to `6ccfd248` (AD-17, AD-8 dla 14.1) |
| B-1 podział `check-netflix-pause.ps1` (Sofia) | nie dotyczy jeszcze | warunek: żywe kontrole wrócą; epika nie zmieniła `tools/` |
| B-2 DW-370, DW-372, DW-213 (backlog) | brak dowodu | poza zakresem tej epiki |
| K1 budzik Leada po `spawn_session` (Smithy) | tak | `fp-lead-core/references/sessions.md:27` („Watchdog”, `schedule_wakeup`) |
| K2 worktree na `master` przed pierwszym etapem (Smithy) | tak | `tools/ensure-worktree-base.ps1`; AGENTS.md „Sessions” (2026-11-29) |
| K3 jeden wpis naraz albo jawna reguła równoległości (Smithy) | nie | `fp-epic-lead/SKILL.md:24` bez zmiany; ta epika biegła po dwa naraz z decyzji (auto) (C1) |
| K4 kształt żywych kontroli po powrocie (Program Lead) | brak dowodu | żywe kontrole dalej wyłączone |
| K5 zapis wcześniejszego przebiegu jako „obserwacja, nie dowód” (Smithy) | brak dowodu | brak takiego zdania w `bmad-build-auto` i `fp-ticket-lead` |
| K6 polecenie w `verify` działa na bieżącej maszynie (Sofia) | brak dowodu | epika nie miała `node --test` w `verify` |
| K7 P2, P3, P5, P6, P4 (DW-348) | częściowo | P5: `deferred-work.md` ma teraz CRLF w całości (`git ls-files --eol`: `i/crlf w/crlf`); P4: DW-348 dalej `open`, właściciel `initiative-headless-tests`; P2, P3, P6: brak dowodu |

## Action items

Wszystkie pozycje są propozycjami. Retro nie zmienia wpisów, rejestru, architektury, UX ani skilli.

### (1) Remediacja dla budowy tej epiki (nowe wpisy, które dopisze Sofia, `bmad-agent-po`, `hitl = false`)

Decyzja (2026-11-29 (auto), Retro): RM1 i RM2 to wpisy do zbudowania przed odbiorem na UM760, bo osłabiają Done when 1 (DW-328, DW-376), a odbiór punkty 2 i 3 je sprawdza. RM3 czeka na pomiar w odbiorze. RM4 to backlog.

- **RM1 (B1, `bug`, risk medium, epika `epic-daily-use`):** koniec sesji Windows (restart, wylogowanie) w okresie próbnym nie liczy się jako nieudany start. Supervisor wykrywa koniec sesji (`SystemEvents.SessionEnding` albo `WM_QUERYENDSESSION` na ukrytym oknie) i wtedy nie woła `OnFailedStart` ani `TryRollbackAsync` i nie restartuje dziecka. `verify`: test, w którym dziecko kończy się w czasie końca sesji, a licznik w pliku próby zostaje bez zmian; test „pada przed poprawką” z asercji (D6); `dotnet test --filter "Category!=Desktop"` raz. Gdy sposób wykrycia wymaga decyzji AD-17, przed planem Winston (tak jak 14.1).
- **RM2 (B3, `bug`, risk low):** `ConfigFolderStamp` uznaje zmianę configu także dla pliku skopiowanego ze starszym mtime: `max(LastWriteTimeUtc, CreationTimeUtc)` pliku albo skrót treści `config\*.json` we wpisie `configErrors`. `verify`: test z plikiem o starym `LastWriteTime` i nowym `CreationTime` czyści wpis; reszta testów `RejectedVersions` i `SupervisorRunConfigErrorsTests` zielona.
- **RM3 (B4, B5, B18; Sofia: nowy wpis rejestru, właściciel odbiór epic-daily-use na UM760, potem wpis naprawczy):** pid wyciszonego procesu bez sesji nie wychodzi z dziennika bez odciszenia: zostaje jako „do odciszenia”, gdy reguła się kończy, i przy sprzątaniu po awarii, i jest odciszany, gdy jego sesja wróci. Naprawa ma sens, gdy pomiar w odbiorze (punkt 10) pokaże, że Windows pamięta wyciszenie procesu.
- **RM4 (B7, B8, B10–B14, B17, B19; Sofia: wpisy rejestru, backlog po MVP):** brzegi supervisora po 14.2–14.4 (sprawdzenie eventu przed `Kill`, `Kill` rzuca, błąd czekania po odmowie breakaway, łańcuch czekających supervisorów, `--apply-version` w okresie próbnym, budżet odczytu pliku próby, flush przed `File.Move`, czyszczenie listy tylko przy gotowości) oraz `IsChromiumKiosk` dla aplikacji exe na Electronie. B11 i B13 najpierw w odbiorze (punkty 1 i 2): gdy breakaway jest odmówiony albo plik próby jest nieczytelny po restarcie, wpis dostaje wyższą wagę.
- Bez nowego wpisu: B2 to DW-378, B6 to DW-392 (oba mają właściciela).

### (2) Punkty do odbioru użytkownika na UM760 (`fp-acceptance`, Initiative Lead)

Warunek wstępny: odbiór biegnie na produkcie z kodem tej epiki. Pierwsza aktualizacja z wersji starszej niż 14.2 idzie jeszcze starą drogą handoffu (P14.2, „Ryzyka”; AD-17 ryzyko przyjęte). Tag `v<semver>` to decyzja użytkownika.

1. **Handoff z prawdziwym jobem zadania (DW-356, DW-357, DW-392, Done when 1):** aktualizacja przyciskiem; w logu wpis handoffu z `breakaway: true` (albo `superviseBreakawayRefused` i `superviseHandoffWaiting`); po handoffie żywy supervisor nowej wersji. DW-392 i B6: aktualizacja przy żywym Edge (Netflix w tle) i żywym Moonlight; oba przeżywają handoff i nowe dziecko je adoptuje. Przy odmowie breakaway: liczba procesów supervisora po dwóch aktualizacjach (B11).
2. **Restart Windows i wylogowanie w okresie próbnym (DW-328, B1, B13; stan po RM1, 14.14):** po restarcie `superviseProbationResumed`, a po trzecim nieudanym starcie łącznie rollback. Restart w czasie startu nowej wersji daje w logu `superviseSessionEnded` i nie dodaje nieudanego startu (`failedStarts` w `probation.json` bez zmiany, bez rollbacku). Brak `superviseProbationUnreadable` przy logowaniu.
3. **Błąd configu w okresie próbnym (DW-376, B3; stan po RM2, 14.15):** `superviseChildConfigBlocked`, a po poprawie configu ta wersja nie zostaje odrzucona na stałe (`configChanged`), także dla pliku configu skopiowanego z innego komputera albo z pendrive'a ze starszą datą zapisu. Poza zakresem odbioru: plik nadpisany w miejscu plikiem ze starszą datą zapisu (DW-399).
4. **Przycisk aktualizacji w trakcie dobowego sprawdzenia (DW-380):** jedno OK daje pobranie i nową wersję; w logu `updateCheckCancelled`.
5. **Home przy zawieszonym shellu (DW-31):** brak ducha `dwm` nad shellem, Home z pilota przywraca ekran główny, nie otwiera przeglądarki.
6. **Hook zdjęty przez system bez trzymanego klawisza (DW-333, B15):** Home i strzałki działają po długiej przerwie bez klawisza; brak wpisu przy udanym odświeżeniu (AD-8). Okno ślepe trwa do 10 s. Klawisze pilota w strumieniu Moonlight działają jak przed epiką (odświeżenie stawia hooki MediaStation przed hookiem Moonlighta).
7. **Wybudzenie z obcym oknem Edge (bilet 24, 14.13):** po wybudzeniu ekran główny na wierzchu. Kolejność wybudzenie → obce okno i źródło obcego okna są nieznane (P14.13 `deferred`, medium unverified): zapisać procesy Edge w cyklach uśpienia.
8. **Ponowne wejście do przeglądarki (bilet 18, 14.11):** po Home i ponownym wejściu do Netflixa pasek zadań niewidoczny i okno kiosku na cały monitor (`SW_SHOWNOACTIVATE`; P14.11 `deferred`, medium unverified).
9. **TV off/on i zmiana rozdzielczości (DW-40, 14.7, B16, B20):** otwarta OSK na monitorze shella i cała na ekranie (prawdziwe `OskWindow.Reposition` nie ma testu, który teraz biegnie); ostatni wpis `displayChanged` serii (`shellCovers`, `foregroundCovers`) porównany z tym, co widać na ekranie, bo wpis może być sprzed zmiany rozmiaru okien; kiosk i shell pokrywają ekran (P14.7 `deferred`: seria zdarzeń bez wygładzania).
10. **Audio po awarii (DW-321, 14.8, B4, B5):** sesja znika z miksera przy żywym procesie; po awarii następny start odcisza proces. Pytanie (2) DW-321: czy Windows pamięta wyciszenie procesu, gdy jego sesja wraca później (P14.8 `deferred`). Wynik decyduje o RM3.
11. **Kropka zakładki (bilet 19, 14.12):** wygląd na TV z nowym paddingiem pigułki (`0 68px 0 32px`; pigułka szersza o 36 px).

### (3) Zmiany w dokumentach ponad epiką

- **D1 (Winston, `bmad-architecture`, rekoncyliacja A4b):** AD-17: wpisy `superviseProbationResumed` (14.3 D6), `updateCheckCancelled`, `updateCheckDropped` (14.5). AD-9/AD-15: wpis `displayChanged` z polami i `oskRepositioned` (14.7). Do tej samej sesji: R2 z retro epic-netflix-player (brak dowodu) i wynik DW-392 z odbioru.
- **D2 (Smithy, `bmad-toolsmith`, `fp-epic-lead`, C1):** reguła równoległości Ticket leadów zależna od `live_checks`.
- **D3 (Smithy, `fp-epic-lead`/`fp-ticket-lead`, C2):** metryki bez konfliktu add/add przy scaleniu.
- **D4 (Smithy, `fp-lead-core.toml` `merge_checks` i `fp-ticket-lead`, C3):** wyjście każdej kontroli scalenia i każdego pełnego `dotnet test` w dev do pliku logu z nazwami czerwonych testów.
- **D5 (Smithy, `fp-lead-core` `references/sessions.md`, C6):** delegat wie, jak znaleźć swój `sessionId`.
- **D6 (Sofia, `bmad-agent-po`, przy pisaniu `verify`; A5a):** „pada przed poprawką” znaczy czerwoną asercję na starej logice, nie błąd kompilacji; gdy test wymaga nowego typu, `verify` każe wstawić na bazie minimalną atrapę albo test zachowania przez istniejący interfejs.
- **D7 (Smithy, `bmad-build-auto`, A4c):** ostrzeżenie `oversized`, które jest w każdym planie.
- **D8 (Sofia, backlog, A1):** podział `SupervisorRun.cs` przed następną zmianą AD-17.
- **D9 (Program Lead / użytkownik, C1, C5):** budżet limitu 5 h przy dwóch budowach naraz.

## Remediacja po retro (2026-11-29)

Źródło: brief Epic leada z 2026-11-29 22:57 i `git log` (SHA sprawdzone). Ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series).

- **14.14 (RM1, B1), scalenie `7afaaeec`.** Winston dopisał w AD-17 punkt „Koniec sesji Windows” (`f58144bb`). `SupervisorRun` czyta port `SupervisorPorts.SessionEnd`. Po sygnale pisze `superviseSessionEnded`. Wtedy nie liczy nieudanego startu, nie robi rollbacku i nie zmienia pliku próby. Adapter `SessionEndSignalSource` ustawia `SetProcessShutdownParameters(0x3FF, SHUTDOWN_NORETRY)`. Dowód „pada przed poprawką”: na bazie czerwone asercje w 10 z 167 testów (z asercji, nie z kompilacji, jak chce D6).
- **14.15 (RM2, B3), scalenie `5cb87978`.** Stempel configu to najpóźniejszy z trzech czasów: zapisu pliku, utworzenia pliku i zapisu folderu `config\`. Przed poprawką dwa testy były czerwone na asercji. Nowy wpis DW-399: plik nadpisany w miejscu plikiem ze starszą datą zapisu dalej nie jest wykrywany.
- **Wpisy rejestru:** Sofia dopisała remediację w `743d22f5`: DW-396 (RM3: pid bez sesji wychodzi z dziennika bez odciszenia), DW-397 (RM4: brzegi supervisora po 14.2–14.4), DW-398 (RM4: `IsChromiumKiosk` dla aplikacji Electron).
- **Weryfikacja zintegrowana:** na `master` `7afaaeec` `dotnet test --filter "Category!=Desktop"` daje 5667 zielonych, exit 0. Każdy żywy punkt to `not-applicable` z powodem `live checks off`.
- **Skutek dla retro:** B1 i B3 są naprawione w kodzie. Punkty 2 i 3 listy odbioru opisują teraz stan po RM1 i RM2. D1 (Winston) ma już punkt „Koniec sesji Windows” w AD-17; reszta D1 bez zmiany. Werdykt bez zmiany: `accepted-with-open-items`.

## Rekordy decyzji

Test z `acceptance-verdict.md`. Tryb headless tylko proponuje; żaden plik nie powstał.

- **adr-handoff-starts-new-supervisor-outside-the-task-job.** Kontekst: nowy supervisor startowany przez `Process.Start` zostawał w jobie Task Scheduler i ginął z końcem instancji zadania (DW-356). Decyzja (14.1 punkt (1), Winston, 2026-11-29 (auto); kod 14.2 `a64a7a50`, scalenie `978fe1a8`): `CreateProcess` z `CREATE_BREAKAWAY_FROM_JOB`; przy odmowie (kod 5) jeden zwykły start, a stary supervisor czeka na koniec nowego i kończy się jego kodem. Powód z planu 14.1: Microsoft nie dokumentuje, czy job Task Scheduler pozwala na breakaway; odrzucone `Run` zadania (jedna instancja, brak `--rollback-to`, brak obserwacji). Miejsce: AD-17 już to zapisuje („Start poza jobem zadania (DW-356)”, architektura l. 827), więc **nie przechodzi testu** (jest już zapisane).
- **adr-probation-state-survives-in-a-file.** Decyzja (14.1 punkt (2), 14.3): okres próbny trwa w `<data root>\probation.json`. AD-17 „Plik próby” już to zapisuje. **Nie przechodzi testu.**
- **adr-windows-ghosting-disabled-for-the-main-process.** Decyzja (14.1 punkt (6), 14.10): `DisableProcessWindowsGhosting` przed pierwszym oknem. AD-8 decyzja (6) już to zapisuje. **Nie przechodzi testu.**
- **adr-download-pre-empts-the-daily-update-check.** Kontekst: DW-380. Decyzja (Plan 14.5, 2026-11-29 (auto)): pobranie ma własną bramkę i anuluje trwające sprawdzenie, a przerwane sprawdzenie nie wysyła `UpdateAvailable`. Odwracalna, zamknięta w `Updater.cs`, zgodna z EXPERIENCE „jedno OK”. **Nie przechodzi testu** (odwracalna, bez trudnego kompromisu).

Inne decyzje planów (14.6 brak wpisu przy udanym odświeżeniu: AD-8; 14.12 tokeny: DESIGN.md; 14.13 jedno `ShowShell` przy wybudzeniu: AD-10) są zapisane w architekturze, w UX albo w `description` wpisu. Żaden rekord nie jest proponowany do zapisu.

## Werdykt odbioru

**accepted-with-open-items.** Kryteria są zadeklarowane (Done when 1–8 w pliku epiki). Werdykt maszynowy zapadł bez decyzji człowieka. Nie jest odbiorem użytkownika i nie zamyka epiki.

- Wszystkie 13 wpisów są `done`, `pending_tickets` jest puste.
- Done when 1–8 są spełnione w kodzie, testach i rejestrze (A5). Dowód „pada przed poprawką” w 14.2–14.4 to błąd kompilacji (A5a); to luka dowodu, nie porażka kryterium.
- Żaden wpis nie sprawdził zachowania na prawdziwym sprzęcie (live checks off). To nie jest porażka kryterium: Done when 7 kieruje prawdziwe użycie do odbioru na UM760.
- Otwarte pozycje mają właściciela: lista odbioru (2), D1–D9 i pozycje z sekcji B.
- Przegląd całości: 0 ustaleń blocking; should-fix B1 i B3 są naprawione przez remediację przed odbiorem (RM1 = 14.14, RM2 = 14.15; sekcja „Remediacja po retro”), B2, B4–B6 mają właściciela (DW-378, DW-396, DW-392).
- Po remediacji werdykt zostaje `accepted-with-open-items`: wszystkie 15 wpisów są `done`, a na `master` `7afaaeec` `dotnet test --filter "Category!=Desktop"` daje 5667 zielonych.
- Gdy odbiór na UM760 da czerwony wynik w punkcie 1–3 listy odbioru (handoff, okres próbny, błąd configu), werdykt zmienia się na `rejected` do czasu poprawki: te ścieżki zostawiają Elizę bez supervisora albo bez drogi powrotu. To samo, gdy żywy Edge albo Moonlight ginie przy handoffie (punkt 1, B6): to łamie „Must not change” epiki.

## Decyzje `(auto)` epiki (do potwierdzenia albo uchylenia przez użytkownika)

- Notes epiki (Sofia, cięcie): DW-380 w zakresie, DW-383 poza; bilety 18 i 19 w zakresie; 13 wpisów w jednej epice; sweep na końcu bez zestawu end-to-end; bez tracer bulleta.
- 14.1 (Winston): AD-17 punkty (1)–(4) i AD-8 punkty (5)–(6) (`6ccfd248`).
- Epic lead: dwa Ticket leady naraz przy wyłączonych kontrolach na żywo (C1); konflikty `build-metrics.jsonl` i `NativeMethods.txt` sumą wierszy, bez re-drive; Winston bez zmiany zakresu 14.2/3/4/6/10, więc bez przeglądu Sofii.
- 14.6: AD-8 wygrywa z `verify` wpisu (udane odświeżenie bez wpisu logu; `4836e3e3`).
- 14.12: zmiana tokenów DESIGN.md przez Sally w worktree wpisu (`4407fc13`, `fdc09933`).
- 14.9: DW-40 i DW-392 zostają `open` z właścicielem odbioru (`aa9b4c9d`).
- Plany 14.2–14.13: interpretacje w Design Notes (np. 14.3 D2–D10, 14.5 mechanizm bramki, 14.10 test portu jako dowód).

## Otwarte pytania

1. Czy odbiór biegnie z wydania (tag `v<semver>`, decyzja użytkownika), czy z buildu z `master`? Handoff 14.2 działa tylko od wersji, która już ma kod 14.2, więc pełny test handoffu wymaga dwóch wersji z tym kodem.
2. Czy reguła „dwa Ticket leady naraz przy `live_checks = false`” ma wejść do `fp-epic-lead` (D2), czy wrócić do „jeden naraz”?
3. Przyczyna pierwszego czerwonego testu bez nazwy w 14.10 (kontrola scalenia) i 14.13 (dev): bez logu nie wiadomo, czy to DW-348, DW-395, czy nowy flak.

## Założenia

- Epika z argumentu `-H _bmad-output/initiative-mediastation-mvp/tickets/epic-daily-use` (folder; `tickets.py status <folder>` kod 0).
- `pending_tickets` puste; żaden wymuszony `rejected`.
- Werdykt `accepted-with-open-items` bez decyzji człowieka; znaczy „gotowa do odbioru na UM760”.
- Poprzednie retro: epic-netflix-player (epika 13, poprzednia w kolejności `epics` przed 14).
- Zakresy: gałąź każdego wpisu (`<scalenie>^1..<scalenie>^2`), nie od baseline do następnego baseline, bo dwa wpisy biegły naraz (wspólna baza `34eeec28` dla 14.1 i 14.8).
- Fakty procesu (C1, C3, C5, C6) pochodzą z EL, nie z logów sesji.
- `bmad-review` biegł w osobnej sesji Nimbalyst (RV), nie w subagencie (preferencja użytkownika: praca równoległa jako sesje Nimbalyst).
- Każda pozycja Action items i Rekordy decyzji to propozycja bez zatwierdzenia.
- Ustalenia RV bez znaku [S] są raportami soczewek, nie faktami. Akcje RM1 i RM2 stoją tylko na ustaleniach sprawdzonych ponownie w kodzie (B1, B3).
- Podział na remediację przed odbiorem (RM1, RM2), pomiar w odbiorze (RM3) i backlog (RM4) to decyzja tego retro (2026-11-29 (auto)); Epic lead może ją zmienić.
- Retro nie uruchomiło żadnej kontroli na żywo, aplikacji ani testów (live checks off, decyzja użytkownika 2026-11-29).
