---
epic: epic-netflix-dpad
date: 2026-11-08
verdict: accepted-with-open-items
criteria: declared
headless: true
---

# Retrospektywa: epic-netflix-dpad

Maszyna: **UM760** (host `MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`; komenda z AGENTS.md, 2026-11-08). `tickets.py`, git, `git_evidence.py`, build, testy, samotesty narzędzi i odczyt folderów dowodów uruchomione tu.

To jest werdykt maszynowy retrospektywy, nie odbiór użytkownika. Odbiór całej epiki na UM760 prowadzi `fp-acceptance`, a epikę zamyka Sofia dopiero po „accepted” użytkownika (AGENTS.md). Epika **nie** jest zaakceptowana: odbiór z 2026-11-06/07 przerwał użytkownik po S8, bez werdyktu, a nowy odbiór jeszcze się nie odbył.

Dokument jest czwartą wersją retrospektywy tej epiki:
- wersja 1 (2026-11-05, wpisy 7.1–7.25, `11ff866`): **rejected**; remediacja to wpisy 7.26–7.32;
- wersja 2 (2026-11-06, wpisy 7.26–7.32, `be69c4f`): **accepted-with-open-items**; F1–F9, N1–N6, A1–A17;
- wersja 3 (2026-11-08, wpisy 7.33–7.36, `beeb6b6`): **accepted-with-open-items**; R1–R10, P1–P6, A18–A27;
- wersja 4 (ta, 2026-11-08): wpisy naprawcze 7.37–7.39 z pozycji A18–A21 wersji 3, zbudowane przez Build leada `fp-orchestrator`. Zakres zawężony do tego, co zmieniło się od `beeb6b6`; treść wersji 1–3 jest w historii gita, a tu tylko stan jej otwartych ustaleń.

## Epic summary

- **Epika:** `epic-netflix-dpad` (id 7, R8 inicjatywy), folder `_bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/`.
- **Tickety:** 39, wszystkie `status: done`, `state: done` (`tickets.py status`, 2026-11-08, `counts: total 39, done 39`). Żaden nie stoi na `built`. `pending_tickets`: pusta lista.
- **`hitl = true`:** nadal tylko 7.33 (wyjątek użytkownika z 2026-11-07); 7.37–7.39 mają `hitl = false`.
- **Skąd wpisy 7.37–7.39:** Notes epiki, Decision 2026-11-08 (auto), Sofia (`ed6be2c`): 37 = A18, 38 = A19 (DW-149), 39 = A20 + A21 (DW-113, DW-153), wszystkie przed kolejnym odbiorem; R1–R18 i Done when bez zmian.

| Ref | Tytuł (skrót) | Baseline planu | Zakres (merge^1 → merge) | Commity bez merge'a | Pliki (bez planu i rejestru) |
|---|---|---|---|---|---|
| 7.37 | Samotesty modułu kontroli zielone i w `merge_checks` | `ed6be2c` | `ed6be2c..0dbdf85` | 1 (`8f57630`) | `tools/check-checks-module.ps1` (+87 / −8), `tools/check-run-entries.ps1` (+7 / −3), nowy `tools/check-self-test-stubs.psd1` (+10), `fp-orchestrator.toml` (+1) |
| 7.38 | Test smoke bez `/watch` deterministyczny (DW-149) | `ed6be2c` | `3ffc0ca..e935140` | 2 (`1c71cfc`, `9179d4d`) | `BrowserHostTests.Smoke.cs` (+85 / −27), `.Support.cs` (+4), `.Cdp.cs` (1 linia), `SmokeFlowTests.cs` (+4 / −1) |
| 7.39 | Krok 17 przy bramce profili, rejestrator z `m` i `r` | `3ffc0ca` | `b11b63f..48495da` | 1 (`1f03f83`) | nowy `tools/check-dpad-login-step.ps1` (+265), `steps-16-17-home-restart.ps1` (+62 / −14), `check-dpad-verdict.ps1` (+25 / −2), `check-dpad-title-steps.ps1` (+23 / −8), `check-netflix-dpad.ps1` (+16 / −11), `helpers.ps1` (+14 / −6), `check-recorder.test.ts` (+50 / −18), `.psd1` (+1), `fp-orchestrator.toml` (1 linia) |

**Zakresy.** Plany 7.37 i 7.38 mają ten sam `baseline_revision` (`ed6be2c`): budowa równoległa w worktree, jak 7.35 i 7.36 w wersji 3. Retro bierze więc zakres każdego wpisu z jego merge'a do `master` (`<merge>^1..<merge>`), tak jak wersja 3. `git_evidence.py` dla każdego: 1 merge, `merges_measured` 1, `binary_revisions` 0, kod 0.

**Praca na `master` poza zakresami wpisów** (`beeb6b6..HEAD`, 11 commitów): wpisy 37–39 i A22 (`ed6be2c`: `tickets.toml`, Notes epiki, `epic-osk/epic-osk.md`), statusy wpisów po merge'u (`3ffc0ca`, `b11b63f`, `55f5244`; `55f5244` dopisał też DW-156 i DW-157).

**Inwentarz dowodów.**
- Dostępne: plik epiki (Notes z 2026-11-08), 3 plany (7.37 i 7.39 z Review Triage Log i Auto Run Result; 7.38 dodatkowo z „Independent review”, bo miał `followup_review_recommended: true`), story file 7.38, wpisy 7.37 i 7.39 w `tickets.toml`, rejestr DW (DW-113, DW-140, DW-149, DW-153 zaktualizowane; DW-155…DW-157 nowe), foldery dowodów kontroli D-pada w `%LOCALAPPDATA%\MediaStation\` (108 folderów; retro czytała `measurements.jsonl` pięciu z nich, zob. S4).
- `git_evidence.py` dla 3 zakresów: kod 0.
- Poprzednia retro: wersja 3 tego pliku (`beeb6b6`).
- Brak: logów sesji poza planami i handoffami; plik odtworzenia 7.38 (`%TEMP%\mediastation-7.38-repro\ReproDw149.cs`) nie jest w repo, a retro go nie uruchamiała. Lekcje procesowe opierają się na planach.

## Findings

### Stan ustaleń wersji 3

| Ustalenie v3 | Stan po 7.37–7.39 | Dowód |
|---|---|---|
| R6 samotesty modułu czerwone | **rozwiązane** | 7.37 (`0dbdf85`): oba kod 0 w 5.1 i 7; czwarta pozycja `merge_checks`; w tej retro oba zielone (Behavior verification) |
| R7 DW-149 niestabilna bramka | **rozwiązane** | 7.38 (`e935140`), DW-149 `done 2026-11-08`; zob. S2 |
| R8 krok 17 przy bramce profili (DW-113) | **rozwiązane w kontroli, gałąź niewidziana na żywo** | 7.39 (`48495da`), DW-113 `done`; zob. S3 |
| R3: DW-153 rejestrator | **rozwiązane** | 7.39, DW-153 `done`; DW-126, DW-150 nadal `open` (zgodnie z wpisem) |
| R5 nieaktualne „Edge na 9222” w epic-osk | **rozwiązane** | A22 w `ed6be2c` (Constraints i Correction w `epic-osk.md`); AGENTS.md:33 mówi już o `cdpPort` kafelka |
| R1 bug 23 poza produktem | bez zmian | odbiór (A23, punkty 1–3) |
| R2 krok 14 / DW-148 | bez zmian; nowy kontekst DW-156 | zob. S4 |
| R3 DW-151, DW-152, DW-154 | bez zmian, otwarte | odbiór (A23, punkt 6) |
| R4, R9, R10 | bez zmian (zamknięte / zaakceptowane) | — |
| N2, N3, N5, N6 (wersja 2) | bez zmian, otwarte | A23, punkt 10 |

### Nowe ustalenia (wpisy 7.37–7.39)

**S1 — Strażnik modułu kontroli wrócił i ma bramkę scalenia.** `[pozytyw; low reszta]`
- Źródła: plan 7.37 (Implementation Notes, Review Triage Log, Auto Run Result); `_bmad/custom/fp-orchestrator.toml:11`; DW-140 (Update 2026-11-08).
- Droga 1 z retro: zaślepki samotestów w jednej liście (`tools/check-self-test-stubs.psd1`), nazwana lista funkcji zatrzymania (`Stop-CouldNotRun`, `Stop-NotStarted`) z nowym strażnikiem `stop-functions` (każda definicja ma `exit`/`throw` na najwyższym poziomie ciała). Przypadki negatywne w obu powłokach dają kod 1. Strażnik zadziałał od razu przy następnym wpisie: 7.39 dodało samotest z zaślepkami i wpisało go do listy (plan 7.39, `check-checks-module.ps1` 44 PASS).
- Ryzyka resztkowe zapisane w planie: lista wyłącza nazwy, nie treść; funkcja zatrzymania wołana bez definicji przechodzi `lock-callers` (skrypty mają `$ErrorActionPreference = 'Stop'`).
- DW-140 zostaje `open`: reguła w AGENTS.md (A13) nadal nie wylądowała (AGENTS.md:43 nadal „step 5 … DW-96”, brak zdania o imporcie `MediaStation.Checks.psm1`).
- Dyspozycja: **accept**. P2 z wersji 3 (strażnik bez bramki gnije) ma teraz bramkę; lekcja zamknięta dla `tools/`.

**S2 — DW-149 to wyścig w teście; dowód przyczyny pochodzi z jednej sesji.** `[medium → rozwiązane]`
- Źródła: plan 7.38 (Implementation Notes, Verification, Independent review); DW-149 `resolution`; DW-155.
- Sesja buildu odtworzyła porażkę pod 24 burnerami CPU na kodzie sprzed zmiany (29/30 procesów, instrumentowana kopia 30/30, zawsze `screenPostedBeforeAdvance=False`), po zmianie 0/30 i 0/200. Test wstrzymuje odpowiedź `Page.navigate`, czeka na `hello` i `error` w kanale runnera i dopiero wtedy zwalnia start, więc kolejność wynika z kanału, nie z czasu. Produkt bez zmian.
- Przegląd niezależny nie odtworzył kontroli: ta sama kopia sprzed zmiany dała 0/10 przy 24 i 48 burnerach (plan 7.38, Independent review, „Kontrola nie rozróżnia”). Przyczyna stoi więc na pomiarze jednej sesji i na argumencie z kolejności w kanale. Przegląd zamknął za to ryzyko `Both_orders` mutacjami automatu.
- Zmiana ścieżki: test hosta sprawdza teraz `error` przed potwierdzeniem startu, a nie w fazie `Navigating`; tę drugą kolejność pokrywają testy automatu (`SmokeFlowTests.Phases.cs:79`, `:202`). Zapisane w komentarzu testu i w DW-149.
- DW-155 (low, nowy): ta sama klasa wyścigu w dwóch innych testach smoke z `AdvanceTo`, dziś bez skutku; pełne domknięcie wymaga punktu zaczepienia w `SmokeRunner` (kod produktu).
- W 7.37, 7.38 (serie po 5 pełnych przebiegów w buildzie i w przeglądzie niezależnym, każdy kod 0), 7.39 i w tej retro `dotnet test` był zielony.
- Dyspozycja: **accept**; DW-155 **defer** (owner jak w rejestrze: wpis, który doda asercję na ekran z OK).

**S3 — Krok 17 obsługuje bramkę profili; nowe drogi stoją na samoteście, ale mają sygnał.** `[medium → rozwiązane]`
- Źródła: plan 7.39 (Implementation Notes, Design Notes, Review Triage Log, Auto Run Result, `deferred`); DW-113, DW-153 (Update 2026-11-08); diff `b11b63f..48495da` w `steps-16-17-home-restart.ps1`.
- Plan najpierw odczytał 4 dowody: po wyczyszczeniu ciasteczek dwa dokumenty, drugi z `pageScreen profiles` 2,2–8 s później, czyli Netflix sam przywrócił sesję (wniosek z logu). Krok ma teraz cztery drogi (`error`, `profiles-then-error`, `gap`, `other`); `gap` daje `loginGap` liczony jak `noGate` (kod 2 bez problemów), `other` to problem bez przerwania, `limit` to nie dotyczy. Droga trafia do `login-path` i `summary.results.loginPath` (A25 zastosowane).
- Na żywo (UM760, publish z worktree): 5 przebiegów, każdy z drogą `error`, bez `run aborted`; przebiegi 3–5 kod 0, przebieg 2 kod 1 tylko przez krok 14 (S4). Drogi `profiles-then-error` i `gap` oraz rozbicie z `m`/`r` nie zaszły na żywo; dowodem są `tools/check-dpad-login-step.ps1` (13 przypadków, mutacje `$before` czerwone) i `check-recorder.test.ts`.
- Granica z odbiorem: kryterium S3 planu odbioru (`epic-netflix-dpad-um760-acceptance.md:84`) zna tylko `noGate` i `promptGaps`, a przebieg z `gap` da kod 2 z `loginGap` (DW-157, low). Plan odbioru należy do `fp-acceptance`, więc to pozycja listy odbioru (A23, punkt 4).
- Ryzyko resztkowe z planu: przy bramce, która trwale wraca po wyczyszczeniu, każdy taki przebieg da `gap` i krok nie sprawdzi ringu logowania; sygnałem jest `login-path`.
- Dyspozycja: **accept**; DW-157 **fix** w przygotowaniu odbioru (A23).

**S4 — DW-156: z pięciu „wystąpień” na obecnych asercjach jest jedno, przy obciążeniu innej sesji.** `[medium, open]`
- Źródła: DW-156; plan 7.39 (`deferred`, Implementation Notes przebieg 2); `measurements.jsonl` folderów `netflix-dpad-evidence-20261031-223856`, `-20261031-233446`, `-20261106-013906`, `-20261106-015734`, `-20261108-081957` (rekordy `watch-keys-paused` i `summary`, odczyt tej retro); `tools/check-netflix-dpad/steps-14-watch-keys.ps1:195-200`.
- DW-156 podaje „ten sam tekst” w pięciu przebiegach od 2026-10-31. Odczyt rekordów pokazuje trzy różne rzeczy:
  - `20261031-223856`, `-233446`: inna, starsza asercja (`expected 358.72234 within 2.5 s`: powrót do `t0`, okno symetryczne). Strzałka w lewo przewinęła o 11,9 s i 19,3 s od punktu po prawej, więc zadziałała; przy obecnych granicach (`landed − 21` … `landed − 9.5`, bo przewinięcie trafia na klatkę kluczową) oba odczyty mieszczą się w zakresie.
  - `20261106-013906`, `-015734`: kaskada bugu 7.34 (pierwsze OK nie pauzuje, `trustedKeyDispatched x0`, `paused=False`), 20 problemów kroku 14; `paused-left` to skutek, naprawiony w 7.34.
  - `20261108-081957`: jedyny objaw na obecnym kodzie: `paused=True`, `keydown` 2 → 3 (strzałka dotarła do strony), a `t` po strzałce w lewo jest dokładnie tym samym `3294.209` co po strzałce w prawo, czyli odtwarzacz nie przewinął. Przyczyna nieznana.
- Częstość: od przebiegów 7.34 (`20261107-213130`) do `20261108-083549` 21 folderów dowodów ma rekord `watch-keys-paused`; w 20 z nich `summary` nie ma żadnego problemu `[14]`, w jednym tylko ten (`-081957`); w żadnym nie zaszła gałąź „nie dotyczy” kroku 14. Ten jeden przebieg szedł równolegle z sesją Build 7.38 (plan 7.39: „równolegle biegł Build 7.38 (obciążenie CPU)”; plan 7.38, Verification: przebiegi `dotnet test` 2–5 obok żywej kontroli innej sesji), więc wpływu obciążenia nie da się wykluczyć.
- Ocena decyzji Orchestratora (auto, 2026-11-08: bez osobnego wpisu przed odbiorem): **ustalenia ją wzmacniają**. Na obecnych asercjach to 1/21 i jedna obserwacja pod obciążeniem; wpis budowy nie miałby czego odtworzyć. Nie jest to pozycja naprawcza.
- Doprecyzowanie, nie sprzeciw: `$ExcludedSteps` (`tools/check-netflix-dpad.ps1:210`) wyłącza cały krok, a krok 14 to bramka R5 (OK pauzuje i wznawia, strzałki, trzymana strzałka), czyli dokładnie to, co naprawiło 7.34. Wyłączenie kroku 14 w skrypcie ukryłoby w S3 każdą regresję R5. Zalecenie dla planu odbioru: wykluczenie w planie (nie w `$ExcludedSteps`) tylko problemu `[14] watch-keys-paused-left` z nazwą DW-156; przebieg z kodem 1, którego jedynym liczonym problemem jest ten wpis, jest „znany, DW-156”, a każdy inny problem kroku 14 to porażka S3 (A23, punkt 4). Przy 1/21 trzy kolejne czyste przebiegi są prawdopodobne, więc to zabezpieczenie, nie obejście.
- Dyspozycja: **defer** do odbioru; uzgodnienie treści DW-156 (A29).

**S5 — Granice wpisów rozłączne; jedna zależność pilnowana bramką.** `[pozytyw]`
- 7.37 × 7.38 (równolegle z `ed6be2c`): zbiory plików rozłączne (`tools/` + TOML vs `tests/`; `git_evidence.py`).
- 7.37 × 7.39 (`after = [37]`): 7.39 dopisało swój samotest do listy 7.37 (`check-self-test-stubs.psd1`, 1 linia), a czwarta pozycja `merge_checks` 7.37 przeszła przy merge'u 7.39 (plan 7.39: `check-checks-module.ps1` 44 PASS, `check-run-entries.ps1` 24 PASS w 5.1 i 7). Pozycja 3 `merge_checks` rozszerzona o nowy samotest w tym samym wpisie.
- 7.38 × reszta: tylko `tests/`; `HeldCount` w `FakeTransport` tylko czyta (`ConcurrentQueue`), pozostałe wywołania `ReleaseHeld` sprawdził przegląd niezależny.
- Produkt (`src/`, `web/page/runtime`, `web/page/drivers/netflix/*.ts` poza testem) bez zmian w całym `beeb6b6..HEAD` (`git diff --stat`).

**S6 — Rozmiar: `check-netflix-dpad.ps1` blisko limitu.** `[low]`
- Źródło: `tools/check-netflix-dpad.ps1` 559 linii na `HEAD` (wersja 3: 554 wg planu 7.39, Code Map); limit 600 pilnuje `split-files` w `tools/check-dpad-verdict.ps1`. Wpis 7.39 umieścił logikę w pliku kroku (`steps-16-17-home-restart.ps1`, 141 linii), więc wzorzec działa; zapas skryptu głównego to 41 linii.
- Dyspozycja: **accept**; następne zmiany werdyktu albo pomocy idą do plików kroków albo modułu.

### Diff-scope review (zawężony)

`bmad-review` nie był uruchomiony przez retro na diffie `beeb6b6..HEAD`. Każdy wpis ma własne przeglądy: 7.37 przegląd budowy (19 zgłoszeń, 0 medium), 7.38 przegląd budowy (17, 6 medium) i niezależny `bmad-review` (24 → 19 pozycji, 13 łatek, 1 defer: DW-155), 7.39 przegląd budowy (26, 3 medium, 2 defer: DW-156, DW-157). Retro przejrzała ręcznie diff 7.39 w `check-netflix-dpad.ps1`, `helpers.ps1` i `steps-16-17-home-restart.ps1` oraz granice z S5. Nieprzejrzane: ciało `tools/check-dpad-login-step.ps1` i `tools/check-checks-module.ps1` poza wynikami ich przebiegów, zmiany testów C# 7.38 poza opisem w planie. Niesprawdzone, nie czyste.

### Lekcje procesowe

**P7 — Wpis DW, który liczy powtórzenia po tekście problemu, myli różne usterki.** DW-156 policzyło pięć wystąpień „tego samego tekstu”, a rekordy pokazują starszą asercję, kaskadę naprawionego bugu i jedno prawdziwe wystąpienie (S4). Waga `medium` i „5 wystąpień od 2026-10-31” trafiły do decyzji Orchestratora. Liczenie częstości powinno brać tylko przebiegi na obecnej asercji (od commita, który ją ustalił) i patrzeć na pozostałe problemy tego kroku w tym samym przebiegu (A29).

**P8 — Żywa kontrola z asercjami czasu biegła obok sesji z dużym obciążeniem CPU.** AGENTS.md pozwala obok żywej maszyny tylko sesjom planowania i dokumentów, a Build 7.38 robił serie pełnych `dotnet test` (i w sesji buildu odtworzenie pod 24 burnerami), gdy Build 7.39 prowadził żywe przebiegi (plany 7.38 i 7.39). Przegląd niezależny 7.38 pilnował tego (burnery dopiero po końcu żywej kontroli, plan 7.38:154), sesja buildu tego nie zapisała. Jedyne wystąpienie DW-156 na obecnym kodzie wypadło właśnie wtedy. Build lead nie powinien puszczać obciążającej CPU sesji ticketu obok żywej kontroli, a dowód żywy powinien zapisywać, co biegło obok (A28).

**P3 (z wersji 3) — w praktyce zastosowane.** 7.39 dało krokowi 17 sygnał drogi (`login-path`), a 7.38 komunikat porażki, który mówi, co przebieg obsłużył; oba cytują A25. Rzadkie gałęzie nadal stoją na samotestach (S3), ale następne wystąpienie będzie widoczne w dowodzie.

**P5 (z wersji 3) — bramki omijane decyzją.** W 7.37–7.39 żadna bramka nie była omijana: `dotnet test` zielony w każdym wpisie (żadnego wyjątku DW-149), krok 17 bez wykluczenia. Jedyne odstępstwo od `verify` to decyzja 7.39 (auto), że „3 kolejne przebiegi” to przebiegi 3–5, bo przebieg 2 padł w kroku 14 poza zakresem wpisu; jawna i źródłowa.

## Behavior verification

Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), 2026-11-08, na `HEAD` `55f5244`, drzewo czyste przed przebiegiem (logi `%LOCALAPPDATA%\MediaStation\retro-verify\20261108v4-*.log`):
- `dotnet build MediaStation.slnx -c Release`: kod 0. `dotnet test --solution MediaStation.slnx -c Release --no-build`: **2 711 / 2 711**, 0 pominiętych, kod 0 (bez wyjątku DW-149).
- `web/`: `npm run contracts` 0, `npm run typecheck` 0, `npx vitest run`: 45 plików, **1 735 / 1 735**, kod 0 (wersja 3: 1 731; +4 z `check-recorder.test.ts`). `npm ci` pominięte: lockfile bez zmian w `beeb6b6..HEAD`.
- Samotesty narzędzi, każdy w Windows PowerShell 5.1 i w pwsh 7:

| Skrypt | Wynik (5.1 / 7) | PASS | Uwagi |
|---|---|---|---|
| `tools/check-dpad-verdict.ps1` | 0 / 0 | 57 | 7.39: przypadki `loginGap` |
| `tools/check-watch-keys-prompt.ps1` | 0 / 0 | 7 | bez zmian |
| `tools/check-dpad-title-steps.ps1` | 0 / 0 | 12 | 7.39: `keys-modifiers-repeat` |
| `tools/check-dpad-login-step.ps1` | 0 / 0 | 13 | nowy (7.39) |
| `tools/check-checks-module.ps1` | 0 / 0 | 44 | wersja 3: kod 1 (R6) |
| `tools/check-run-entries.ps1` | 0 / 0 | 24 | wersja 3: kod 1 (R6) |
| `tools/bug23-monitor.ps1 -SelfTest` | 0 (5.1) | — | bez zmian |

- `git status` po przebiegu: zmieniony tylko ten plik (wygenerowane typy, `bin/`, `obj/` i logi są ignorowane).

Dowody żywe z planów (zebrane przez sesje ticketów na UM760, nie powtarzane przez retro):
- 7.39, publish z worktree: `check-netflix-dpad.ps1` `netflix-dpad-evidence-20261108-081501` kod 0, `-081957` kod 1 (tylko `[14] watch-keys-paused-left`, DW-156), `-082456`, `-083052`, `-083549` kod 0; w każdym `login-path` = `error`.
- 7.37 i 7.38: bez żywych kontroli (tylko `tools/` samotesty i `tests/`).

Nieuruchomione przez retro, z powodem:
- Żywe kontrole Netflixa (prawdziwe konto, jedna sesja na żywej maszynie, AGENTS.md). Po żywych przebiegach 7.39 zmieniły się tylko samotest kroku 17 i pomoc skryptu (łatki przeglądu 7.39), a 7.38 dotknęło tylko `tests/`, więc ścieżka `check-netflix-dpad.ps1` na `HEAD` jest ta sama co w przebiegach 7.39.
- Drogi `profiles-then-error` i `gap` kroku 17, rozbicie z `m`/`r`: stanu nie da się wywołać bez nadzoru; samotesty wyżej.
- Odcinek w czołówce (DW-148), przerysowanie rzędu (DW-154), ekrany przerywające, TV, uśpienie, dźwięk, fizyczny pilot: tylko odbiór użytkownika.

## Previous-retro follow-through

### Z wersji 3 tej retro (Action items A13, A18–A27)

| Pozycja (owner) | Wylądowała? | Dowód |
|---|---|---|
| A18 Samotesty modułu zielone i w `merge_checks` (Sofia → Build lead) | tak | 7.37, `8f57630`, merge `0dbdf85`; `fp-orchestrator.toml:11`; w tej retro oba kod 0 w 5.1 i 7 |
| A19 Test smoke bez `/watch` nie pada pod obciążeniem (Sofia → Build lead) | tak | 7.38, `1c71cfc`, `9179d4d`, merge `e935140`; DW-149 `done 2026-11-08` |
| A20 Krok 17 przy bramce profili (Sofia → Build lead) | tak (gałąź tylko w samoteście) | 7.39, `1f03f83`, merge `48495da`; DW-113 `done`; `tools/check-dpad-login-step.ps1` |
| A21 Rejestrator z modyfikatorami i `repeat` (Sofia → Build lead) | tak | 7.39 (to samo); DW-153 `done`; `check-recorder.test.ts` |
| A13 AGENTS.md: przykład DW-96 (DW-127), reguła modułu (DW-140), zdanie o porcie (`bmad-project-context`) | częściowo | zdanie o porcie już mówi o `cdpPort` kafelka (AGENTS.md:33); AGENTS.md:43 nadal „step 5 … DW-96”; reguły importu modułu brak; DW-127, DW-140 `open` |
| A22 `epic-osk.md` Constraints: port (Sofia) | tak | `ed6be2c`: Constraints i Correction 2026-11-08 (auto) |
| A23 Lista odbioru (użytkownik; `fp-acceptance`) | jeszcze nie (odbiór się nie odbył) | brak nowego planu `new-pass`; lista przeniesiona niżej z poprawkami |
| A24 Przegląd budowy z AD i decyzjami innych epik jako `claims` (Orchestrator / Smithy) | nie | `.agents/skills/fp-orchestrator/` bez zmian w `beeb6b6..HEAD`; `build-lead.md:49` daje przeglądowi niezależnemu tylko plan jako `claims` |
| A25 Sygnał w logu dla naprawy rzadkiego stanu (Sofia) | tak, w wpisach | opis 7.39 cytuje A25 (`login-path`); 7.38 komunikat porażki (A25 w intencji planu) |
| A26 Porządki użytkownika (ślady ETL, `apps.json` na ALDER, `%TEMP%\ms-ctrl`) | nie | `%LOCALAPPDATA%\MediaStation\bug23\` nadal istnieje (sprawdzone 2026-11-08); reszty retro nie sprawdza (ALDER, decyzja użytkownika) |
| A27 Trzy propozycje ADR (użytkownik) | nie | brak plików `adr-*` poza dwoma w `src/MediaStation.App/Hosts/Browser/` |

## Action items

Wszystkie to propozycje; nic nie zostało zastosowane.

### Pozycje naprawcze (do budowy)

**Brak nowych.** A18–A21 wylądowały (7.37–7.39). DW-156 nie jest pozycją naprawczą (S4: 1/21 na obecnej asercji, jedno wystąpienie pod obciążeniem, nic do odtworzenia); decyzja Orchestratora z 2026-11-08 (auto) zostaje. DW-155 to ryzyko w testach bez obserwowanej porażki (defer).

### Uzgodnienia specyfikacji i kontekstu agenta (bez budowy)

| ID | Pozycja | Źródło | Owner |
|---|---|---|---|
| A13 | AGENTS.md: przykład znanego czerwonego kroku na aktualny (DW-127); reguła, że nowe `tools/*.ps1` importują `MediaStation.Checks.psm1`, a zaślepki samotestów idą do `tools/check-self-test-stubs.psd1` (DW-140; zamyka DW-140). Zdanie o porcie już nieaktualne jako punkt (S1, tabela v3). | DW-127, DW-140 | `bmad-project-context` |
| A29 | DW-156: dopisać `Update`, że na obecnej asercji (od 7.34) objaw był 1 z 21 przebiegów (`20261108-081957`, przy obciążeniu Build 7.38), a cztery starsze foldery to inna asercja (2026-10-31) i kaskada bugu 7.34 (2026-11-06); `t` po strzałce w lewo równy `t` po prawej, `keydown` dotarł. | S4, P7 | Sofia (rejestr DW) |

### Lista odbioru (do nowego planu `fp-acceptance`)

| ID | Pozycja |
|---|---|
| A23 | (1) **P0:** ekran (TV albo monitor) wprost na HDMI UM760; P0.5 zapisuje ekran i połączenie (port UM760, hub, przejściówka); P0.4 sprawdza, że `apps.json` UM760 ma `netflix` na 9224 i że 9224 jest wolny (Nimbalyst na 9222 zostaje). (2) **Obejście 7.33:** S6 (pierwszy start z kafelka po zimnym starcie), S38 (start na TV bez czarnego ekranu i szumu, DW-59) i prawdziwe wybudzenie; objaw przy połączeniu wprost otwiera 7.33 na nowo (wtedy DW-145), przez hub to znany wynik. (3) **DW-144, decyzja produktowa:** czy ekran użytkownika musi zostać na hubie; jeśli tak, Sofia robi z tego story, jeśli nie, zamyka. (4) **S3:** 3 kolejne przebiegi kontroli D-pada, każdy z kodem 0 albo kodem 2 wyłącznie z `noGate`, `promptGaps` lub `loginGap` (DW-157: kryterium S3 z `epic-netflix-dpad-um760-acceptance.md:84` dostaje `loginGap`); krok 17 liczony bez wyłączenia (DW-113 zamknięte w 7.39), a `login-path` każdego przebiegu zapisany w dowodzie, bo `profiles-then-error` albo `gap` będzie pierwszym żywym dowodem tych dróg; krok 14 może dać „nie dotyczy” z powodem (DW-147), co nie jest porażką; **DW-156** wykluczony w planie z nazwą (decyzja Orchestratora 2026-11-08 (auto)), ale tylko problem `[14] watch-keys-paused-left`, nie cały krok 14 i nie przez `$ExcludedSteps`: przebieg z kodem 1, którego jedynym liczonym problemem jest ten, zapisuje się jako znany (DW-156) i nie przerywa serii, każdy inny problem kroku 14 to regresja R5 i porażka S3 (S4); S3 biegnie bez innej sesji obciążającej CPU (P8). (5) **DW-148 w czołówce agendy (S16):** pauza w czołówce, OK na „Pomiń czołówkę”, potem strzałki; przesuwa prawdziwe konto, więc za zgodą użytkownika; brak przewinięcia to wpis dla Sofii. (6) **Ring po przerysowaniu strony (DW-154, DW-151) i rzędy kołowe (N6):** w S10 użytkownik patrzy, czy ring kiedykolwiek znika na dłużej albo skacze do innego rzędu; produkt tego nie loguje, więc to obserwacja. (7) **Pole wyszukiwania (7.35, R4):** późny autofokus Netflixa na świeżym `/search` zostaje, pierwsza strzałka go zdejmuje (AD-6, epic-osk R1). (8) **S4:** `netflix-playback` z kartą serialu z postępem (użytkownik ogląda chwilę odcinka przed S4, Notes 2026-11-07); `moonlight-return` nie dotyczy bez hosta. (9) **Decyzje (auto) remediacji do potwierdzenia:** metryka po tytule w krokach 5–6 (Sofia, 2026-11-07); OK po odzyskaniu ringu bez kliku (7.35, 2026-11-08); usunięcie okna pola (Review 7.35, 2026-11-08); port 9224 (Sofia, 2026-11-07); merge 7.34 przy DW-149 i wykluczenie kroku 17 w 7.35 (Build lead); S4 i S7 bez wpisów (Sofia, 2026-11-07); wpisy 37–39 przed odbiorem i połączenie A20 z A21 (Sofia, 2026-11-08); lista zaślepek w jednym pliku zamiast znacznika (7.37, 2026-11-08); test DW-149 sprawdza `error` przed potwierdzeniem startu (7.38, 2026-11-08); w kroku 17 inny ekran to problem bez przerwania i `isTrusted` zostaje jako licznik (7.39, 2026-11-08); „3 kolejne przebiegi” 7.39 jako przebiegi 3–5 (7.39, 2026-11-08); DW-156 bez wpisu przed odbiorem (Orchestrator, 2026-11-08); plus dwie decyzje z wersji 2 (`profileGate`, bramka PO wpisu 3). (10) **Reszta listy z wersji 2, nieuruchomiona:** S9–S42, w tym DW-130…DW-134 (S33, S34, S17), DW-135 i DW-136 (S25, trasa D-padem do `/watch`), Done when 3 i 5 na TV, DW-40, DW-51, DW-123. |

### Proces i porządki

| ID | Pozycja | Źródło | Owner |
|---|---|---|---|
| A24 | (z wersji 3, nie wylądowało) Przegląd budowy dostaje jako `claims` decyzje architektury (AD) i innych epik, które dotyczą zmienianych plików. | P1 v3, R4 v3 | Orchestrator (`fp-orchestrator`) / Smithy |
| A28 | Build lead nie puszcza sesji ticketu obciążającej CPU (serie pełnych `dotnet test`, odtworzenia pod obciążeniem) obok sesji, która prowadzi żywą kontrolę; dowód żywego przebiegu zapisuje, co biegło obok. Miejsce: `fp-orchestrator`, `references/build-lead.md` (reguła jednej sesji na żywej maszynie). | P8, S4 | Orchestrator / Smithy |
| A26 | (z wersji 3) Porządki użytkownika: ślady ETL 7.33 (`%LOCALAPPDATA%\MediaStation\bug23\`), `apps.json` na ALDER (9222), worktree `%TEMP%\ms-ctrl`. | R9 v3, R5 v3 | użytkownik |
| A27 | (z wersji 3) Decision records: trzy propozycje niżej. | 7.27, 7.28, 7.35 | użytkownik zatwierdza; zapis `bmad-retrospective` interaktywnie |

## Decision records

Sprawdzone decyzje z planów 7.37–7.39 testem „trudna do odwrócenia, zaskakująca bez kontekstu, wynik kompromisu, nigdzie jeszcze nie zapisana”. Istniejące ADR: `src/MediaStation.App/Hosts/Browser/adr-browserhost-strips-compat-layer-from-browser-env.md`, `adr-browserhost-profile-lock-and-port-preflight.md`.

Nie przechodzą: lista zaślepek w `.psd1` zamiast znacznika w pliku (7.37; odwracalna, opisana w nagłówku pliku i w planie); wstrzymanie `Page.navigate` w teście DW-149 (7.38; tylko test); `loginGap` jako trzecie źródło kodu 2 (7.39; wynika z decyzji epiki 2026-11-05, odwracalne w kontroli); `isTrusted` jako licznik pod nazwą właściwości (7.39; odwracalne).

Propozycje (headless: nie zapisano żadnego pliku; bez zmian od wersji 3):
1. **`adr-focus-engine-recovers-ring-by-card-identity-after-redraw.md`** (obok `web/page/runtime/`; plan 7.35, `0f9b82a`, `6d4c08c`).
2. **`adr-netflix-driver-treats-non-chrome-watch-buttons-as-overlay.md`** (plan 7.28, `cddb27d`).
3. **`adr-focus-engine-places-ring-by-measured-carousel-travel.md`** (plan 7.27, `3ed546f`).

Treść propozycji jest w wersji 3 (`beeb6b6`), sekcja Decision records.

## Acceptance verdict

**accepted-with-open-items** (werdykt maszynowy, kryteria `declared`: Requirements R1–R18 i Done when 1–5 z pliku epiki). To nie jest odbiór: epika czeka na nowy odbiór użytkownika na UM760.

- Wszystkie 39 wpisów skończone; `pending_tickets` puste.
- 7.37–7.39 nie zmieniły wymagań ani produktu (Notes epiki 2026-11-08; `git diff beeb6b6..HEAD` bez `src/` i kodu `web/page`), a zamknęły trzy otwarte ustalenia wersji 3 o narzędziach i testach: R6 (S1), R7 (S2), R8 i DW-153 (S3). Bramka scalenia i S3 dają teraz wiarygodny wynik: `dotnet test` zielony w każdym przebiegu od 7.37, kontrola D-pada bez przerwania w kroku 17 w 5 z 5 żywych przebiegów 7.39.
- Spełnione według dowodów (bez zmian od wersji 3): R11 i Done when 2 (S1 odbioru), Done when 3 w kontroli (S2 odbioru), R1 w zakresie `netflix-screens` (S4 odbioru), R2 i R5 na żywo w kontroli D-pada (7.35, 7.39: kod 0 na końcowym kodzie).
- **Otwarte, śledzone (nie blokujące wymagań):** DW-156 (medium, 1/21, S4), DW-157 (do planu odbioru), DW-155 (testy), DW-148 (możliwa usterka R5, niezweryfikowana), DW-144…DW-147, DW-150…DW-152, DW-154, oraz z wersji 2 N2, N3, N5, N6 i DW-136…DW-142 (DW-140 częściowo: A13).
- **Niewykazane do odbioru:** Done when 5 (cały wieczór na TV), Done when 3 okiem użytkownika, R18 na prawdziwych ekranach, R5 przy przycisku czołówki (DW-148), obejście 7.33 przy połączeniu wprost (S6, S38, wybudzenie), drogi `profiles-*` kroku 17 na żywo.

Decyzja człowieka nadpisuje ten werdykt. Odbiór użytkownika nie ma werdyktu; tylko jego „accepted” pozwala Sofii zamknąć epikę.

## Open questions

- Czy ekran użytkownika musi zostać podłączony przez hub USB-C (DW-144)? (bez zmian od wersji 3)
- Czy puścić w odbiorze scenariusz DW-148, który przesuwa prawdziwe konto? (bez zmian)
- Czy plan odbioru przyjmie wykluczenie DW-156 na poziomie problemu (zalecenie S4), czy całego kroku 14, jak brzmi decyzja Orchestratora? Ten wybór zmienia, czy S3 dalej bramkuje R5.
- Czy trzy propozycje ADR (A27) mają być zapisane? (bez zmian)

## Assumptions

- Epika z wywołania `-H epic-netflix-dpad` (folder `_bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad`), `tickets.py status <folder>`. Istniejący plik retro (wersja 3, `beeb6b6`) załadowany i uzgodniony z bieżącymi dowodami; zakres zawężony do `beeb6b6..HEAD` zgodnie ze zleceniem Orchestratora, a ustalenia wersji 3 streszczone w tabeli stanu.
- `pending_tickets` puste; żaden wpis nie stoi na `built`.
- Zakresy 7.37–7.39 wzięte z ich merge'y (`<merge>^1..<merge>`), bo 7.37 i 7.38 mają wspólny baseline (`ed6be2c`); commity poza merge'ami uznane za pracę poza wpisami.
- Werdykt **accepted-with-open-items** wydany bez decyzji człowieka: brak niespełnionego wymagania wykazanego w dowodach; DW-156 uznany za nieblokujący (1/21 na obecnej asercji, R5 poza tym zielone w 20 z 21 przebiegów od 7.34).
- Brak nowych pozycji naprawczych (auto, 2026-11-08): decyzja Orchestratora o DW-156 utrzymana; doprecyzowanie wykluczenia (problem, nie krok) jako punkt listy odbioru A23 (4), nie jako wpis.
- A29 (uzgodnienie DW-156) i A28 (proces) to propozycje retro (auto, 2026-11-08); A13, A24, A26, A27 przeniesione z wersji 3 bez zmiany ownera.
- Częstość DW-156 policzona z folderów dowodów o nazwie od `20261107-213000` (przebiegi 7.34 i późniejsze, na asercji kroku 14 z 7.34) z rekordem `watch-keys-paused`: 21, problemy `[14]` odczytane z rekordu `summary` każdego.
- Żywe kontrole Netflixa nieuruchomione przez retro; użyte dowody z planu 7.39 i folderów dowodów.
- `bmad-review` nieuruchomiony na diffie `beeb6b6..HEAD`; zawężenie opisane w „Diff-scope review”.
- Faza dyskusji zespołu pominięta (tryb headless). Żaden plik ADR nie został zapisany.
