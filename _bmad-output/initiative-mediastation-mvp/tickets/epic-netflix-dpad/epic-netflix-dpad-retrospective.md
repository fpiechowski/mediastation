---
epic: epic-netflix-dpad
date: 2026-11-06
verdict: accepted-with-open-items
criteria: declared
headless: true
---

# Retrospektywa: epic-netflix-dpad

Maszyna: **UM760** (host `MediaStation`, płyta `F7BSI`, model `EliteMini Series`; `tickets.py`, git, `git_evidence.py`, testy, typecheck i samotesty narzędzi uruchomione tu, 2026-11-06).

To jest werdykt maszynowy retrospektywy, nie odbiór użytkownika. Odbiór całej epiki na UM760 prowadzi `fp-acceptance`, a epikę zamyka Sofia dopiero po „accepted” użytkownika (AGENTS.md).

Dokument jest drugą wersją retrospektywy tej epiki. Pierwsza (2026-11-05, 25 wpisów) wydała werdykt **rejected** z powodu F1 (R2 niewykazane na żywo). Wpisy 7.26–7.32 powstały jako remediacja tej wersji; ta wersja uzgadnia jej ustalenia z dowodami po budowie (run `20261105-222716-139f`). Auto-retro tego runa pominęło się z powodem `already-done` (`journal.jsonl`, `retro-auto-skipped`), bo plik retro już istniał, więc retro dla nowych wpisów wykonano ręcznie (`bmad-retrospective -H`).

## Epic summary

- **Epika:** `epic-netflix-dpad` (id 7, CAP-8), folder `_bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/`.
- **Tickety:** 32, wszystkie `status: done`, `state: done` (`tickets.py status`). Żaden nie stoi na `built`. `pending_tickets`: pusta lista. Żaden wpis nie ma `hitl = true`.
- **Runy pętli:** `20261030-192216-3b4d` (7.1–7.25, 2026-10-30 – 2026-11-05) i `20261105-222716-139f` (7.26–7.32, 2026-11-05 22:27 – 2026-11-06 08:04). Drugi: 7 done, 0 deferred, 0 escalated, każdy wpis `dev×1`, review osobną sesją przy 7.26, 7.30, 7.31; 45,9 mln ważonych tokenów.
- Wpisy 7.1–7.25: bez zmian względem pierwszej wersji (tabela zakresów w historii tego pliku, commit `11ff866`).

| Ref | Tytuł (skrót) | Zakres (baseline → koniec) | Commity bez merge'a |
|---|---|---|---|
| 7.26 | Kod wyjścia D-pada jako bramka regresji (DW-96) | `f1713d3..e0b4395` | 1 (`984f40a`) |
| 7.27 | Ring na rzędzie `progress-card` (DW-94) | `e0b4395..9584fc1` | 1 (`3ed546f`) |
| 7.28 | Ekrany przerywające na `/watch` (R18, DW-93) | `9584fc1..c495ce1` | 1 (`cddb27d`) |
| 7.29 | Kafelek po wyjściu z `/watch` (DW-118) | `c495ce1..c6c9ad1` | 1 (`9bf3418`) |
| 7.32 | Adopcja pyta stronę (AD-10, DW-72) | `c6c9ad1..5a3e673` | 1 (`b233069`) |
| 7.30 | Wspólny moduł PS dla `tools/check-*` | `5a3e673..f2e8176` | 1 (`371c4ce`) |
| 7.31 | Rozbicie `check-netflix-dpad.ps1` | `f2e8176..7db84ba` (koniec wywnioskowany: `HEAD`) | 1 (`c91aaf8`) |

Kolejność budowy to kolejność baseline'ów (7.32 przed 7.30 i 7.31, zgodnie z `after`); każdy baseline to merge poprzedniego wpisu, więc zakresy są rozłączne. `git_evidence.py` dla każdego zakresu: 2 commity, 1 merge, `merges_measured` 1 (pełny pomiar). Cały zakres `f1713d3..7db84ba`: 74 ścieżki; `src/` 7 plików (+160 / −11), `web/page/` 14 (+2 068 / −45), `tests/` 7 (+431 / −12), `tools/` 35 (+4 772 / −4 111), `_bmad-output/` 9 (+2 256 / −12). Sześć commitów między `debfcd8` (koniec 7.25) a `f1713d3` (retro, AGENTS.md, AD-10, wpisy 26–32, delegate) leży poza zakresami wpisów; to praca na `master` między runami.

**Inwentarz dowodów.**
- Plik epiki (z Notes zaktualizowanym po pierwszej retro), 7 nowych planów (każdy z Verification, Auto Run Result i Review Triage Log), `tickets.toml`: dostępne. Story files: brak dla 7.26–7.32 (wpisy nie były pulled).
- `git_evidence.py` dla 7 zakresów: kod 0.
- Journal i `ATTENTION` runu `20261105-222716-139f` (`.bmad-loop/runs/`): dostępne.
- Rejestr `deferred-work.md`: DW-126…DW-143 powstały w tym runie; DW-72, 76, 92, 93, 94, 96, 118, 120 zamknięte (`status: done`).
- Poprzednia retro (`epic-browserhost`): dostępna.
- Brak: żywych kontroli Netflixa uruchomionych przez tę retro (zob. Behavior verification); logi sesji dev/review poza journalem i planami.

## Findings

### Stan ustaleń pierwszej wersji (F1–F9)

**F1 — R2 niewykazane na żywo (kroki 5–7 D-pada oblewały). Rozwiązane.**
- Źródła: DW-94 `done 2026-11-06`, DW-96 `done 2026-11-05`; plan 7.27 (Design Notes: diagnoza w silniku, nie w kontroli; Auto Run Result; Verification evidence); plan 7.26 (Verification evidence).
- 7.26: kod wyjścia kontroli jest znów bramką. Jedna lista `$ExcludedSteps`, `Enter-Step` przypisuje problem do kroku, wykluczony krok z problemem nie psuje kodu wyjścia (żywe `-BreakStep 5` → exit 0 z linią `excluded 5 carousel (DW-94)`), a `-BreakStep 8` → exit 1. Na żywo osiem przebiegów 7.26.
- 7.27: przyczyną był silnik, nie kontrola: `sideways` zakładał, że każdy klik przesuwa rząd o 7 kart, a Netflix na krótkim rzędzie przesuwa tylko do końca. Rzędy zgłaszają `travel`, silnik stawia ring wg miejsca, gdzie karty się zatrzymają; kołowy rząd 8 tytułów wymaga `followTwin`. `$ExcludedSteps` jest puste, kroki 5–7 liczą się; żywa kontrola exit 0 (`netflix-dpad-evidence-20261106-011155`), potem exit 0 w 7.28 (`020928`), 7.30 (`045323`), 7.31 (`054558`, `060540`, `062934`).
- Zastrzeżenie: patrz N1 (DW-128). Kontrola mierzy rząd 0 (długi, `standard-card`), a na rzędzie `progress-card` dowód żywy pochodzi z kopii scratch kontroli (`010158`), gdzie ring jest poprawny, ale metryka kontroli zgłasza 6 fałszywych problemów.
- Dyspozycja: **accept** (naprawione), z N1 jako otwartym.

**F2 — DW-93, ekrany przerywające na `/watch`. Zbudowane, żywo niezmierzone.** `[medium]`
- Źródła: plan 7.28 (Design Notes, Verification, Auto Run Result); DW-93 `done 2026-11-06`; DW-130…DW-134 `open`.
- Reguła jest ogólna (każdy pokazany przycisk w `WATCH_VIEW`, który nie jest chromem odtwarzacza, to nakładka), bo DOM obu ekranów nikt nie zmierzył. Fixture'y są ręczne i tak oznaczone. Żywe sondowanie złapało regresję (`timeline-knob` brany za nakładkę; pierwszy żywy przebieg: 20 problemów w kroku 14), poprawioną przed końcem; końcowy przebieg `020928` exit 0, krok 14 liczy się, 0 ringów podczas gry.
- „Czy nadal oglądasz?” i ekran po ostatnim odcinku nie dają się wywołać bez nadzoru na prawdziwym koncie (plan 7.28, Verification). Dyspozycja: **defer** do odbioru (DW-130…134).

**F3 — DW-72, AD-10 „Adopcja”. Rozwiązane.**
- Źródła: plan 7.32 (Auto Run Result, Verification); DW-72 `done 2026-11-06`; `architecture-mediastation.md:390` (AD-10 „Zbudowane”); `tests/MediaStation.Core.Tests/BrowserHostTests.AdoptionProbe.cs` (24 przypadki).
- Po adopcji host pyta stronę kopertą `probe` przez istniejące `DeliverAsync` (tylko kanał adopcji, poza zadaniem sondy). `noRuntime` daje jeden `Page.reload`, odpowiedź z listy AD-7 daje gotowość, pozostałe przypadki gotowość bez reloadu. Test strażnika literału `Runtime.evaluate` zielony. Żywe `check-browserhost-adopt.ps1`: exit 0 (`040038`, potem `050936`).
- Otwarte: DW-137 (low): Renew lub zerwanie CDP w oknie pytania zostawia dokument bez PageRuntime nieprzeładowany; okno zwykle 1–2 ms.
- Dyspozycja: **accept**; DW-137 **defer**.

**F4 — DW-118, kafelek „wstrzymane”, gdy nic nie jest wstrzymane. Rozwiązane na trasie, którą zmierzono.** `[medium]`
- Źródła: plan 7.29; DW-118 `done 2026-11-06`; `web/page/runtime/pause.ts`; AD-7 (wiersz `pause`).
- `pause()` poza adresem odtwarzania w usłudze z `holdsPause` odpowiada `position: null`, więc Orchestrator zapomina tytuł istniejącą ścieżką; bez nowego sygnału `screen`, bez zmiany C# poza komentarzami. Żywe `check-netflix-pause.ps1`: exit 0, `browseTitleRan: true` (`025242`, `031629`); przebieg-mutant ze starym `pause.ts` exit 1 z dokładnie tym problemem (`025843`).
- Otwarte: patrz N2 (DW-135, medium) i DW-136 (low, wyścig Home w ciągu ok. 1 s od Back).
- Dyspozycja: **accept** z N2 jako otwartym.

**F5 — Żywe dowody odesłane do odbioru. Bez zmian, lista powiększona (A12).**

**F6 — Nieaktualne „Open question” w pliku epiki. Rozwiązane.** Notes (`epic-netflix-dpad.md:105-111`): „Resolved (2026-11-05, wpis 24)”, decyzja o `profileGate` potwierdzona przez użytkownika po retro, decyzja o opisywaniu stanu konta z góry (A9).

**F7 — Ograniczenia architektury trzymają (pozytyw). Potwierdzone na `HEAD`.** Lista metod CDP w `src/` bez zmian względem pierwszej wersji (`Page.navigate`, `Page.enable`, `Page.addScriptToEvaluateOnNewDocument`, `Page.reload`, `Page.getFrameTree`, `Page.frameNavigated`, `Runtime.addBinding`, `Runtime.bindingCalled`, `Runtime.evaluate`, `Input.dispatchKeyEvent`, `Browser.getVersion`); `Runtime.enable` tylko w `CdpSession.ForbiddenMethods` (`CdpSession.cs:40`) i komentarzach. Pytanie adopcji z 7.32 idzie istniejącym `Runtime.evaluate`; test strażnika zielony (2711/2711). Driver bez `window.__*` (0 trafień w `web/page/drivers` poza testami).

**F8 — Rozmiar skryptów kontroli. Rozwiązane.** `tools/check-netflix-dpad.ps1` spadł z 3 038 linii do 545 (punkt wejścia) plus `tools/check-netflix-dpad/` (10 plików: `helpers.ps1` 427, `page-expressions.ps1` 325, osiem plików kroków 93–335 linii). Równoważność: harness na `git show f2e8176:tools/check-netflix-dpad.ps1` daje „0 differences” w 5.1 i 7; trzy żywe przebiegi mają identyczne nagłówki kroków i 183 identyczne rekordy `stage` w tej samej kolejności (plan 7.31). Największy plik produktu: `driver.ts` 673 linie (562 w pierwszej wersji; +111 z 7.27 i 7.28).

**F9 — Wspólny moduł skryptów kontroli. Rozwiązane (A3 epiki 6, A6 tej epiki).** `tools/MediaStation.Checks.psm1` (306 linii) zawiera dziewięć dawnych kopii (`Note`, `Wait-For`, `Get-RunEntries`, `Add-Jsonl`, `Send-Key`, `Set-Front`, `Stop-Profile`, `Save-Evidence`, `Wait-ForegroundLock`) oraz `Get-ForegroundLockState` i `Test-LockOwnerAlive`; 19 skryptów go importuje. `grep "^function (Note|…)" tools/*.ps1`: bez trafień (plan 7.30). DW-76, DW-92 i DW-120 zamknięte z dowodem na żywo (zrzuty 3840×2160). Otwarte: DW-138, 139, 141 (low), DW-142 (żywe przebiegi 11 kontroli po scaleniu reguł), DW-143 (N3).

### Nowe ustalenia

**N1 — Metryka kroków 5–6 kontroli D-pada nie rozumie rzędu kołowego (DW-128).** `[medium]`
- Źródła: DW-128 (open); plan 7.27 (Residual risks; Verification evidence, `20261106-010158`).
- Netflix re-bazuje rząd 8 tytułów o jeden cykl; odległość w DOM i tożsamość elementu dają −8. Gdy konto znów ustawi taki rząd jako pierwszy z przyciskiem w prawo (jak 2026-11-01), kroki 5–6 dadzą exit 1 przy poprawnym ringu. Zmiana na odległość po `href` zmienia to, co kontrola dowodzi, więc plan 7.27 zostawił ją do decyzji.
- Dyspozycja: **defer**, wymaga decyzji (A11).

**N2 — `playbackInfo` zwraca `null` na `/watch` załadowanym z adresu (DW-135).** `[medium]`
- Źródła: DW-135 (open); plan 7.29 (Residual risks).
- Na `/watch` otwartym przez `location.assign` brak faktów `playback` i `media`, więc tytuł na kafelku się nie pojawia; na `/watch` wejściu przez `history.pushState` w dokumencie `/browse` klucz pasuje i fakty idą. Nie zmierzono, którą trasą idzie użytkownik D-padem (przycisk `play-button` w modalu, klik karty). Krok 3 kontroli czytający kafelek jest przez to uśpiony; trasę przez D-pad niesie 9c2 jako licznik-odczyt.
- Dyspozycja: **defer** do odbioru; jeśli trasa D-padem trafia w ten brak, osobny wpis (A12).

**N3 — Sześć kontroli zajmujących pierwszy plan nie czeka na `foreground.lock` (DW-143).** `[medium]`
- Źródła: DW-143 (open): `check-browserhost-errors/-reconnect/-restart/-tracer`, `check-home-s10`, `check-moonlight-return` (0 wywołań `Wait-ForegroundLock` przy `5a3e673` i po 7.30).
- Przed odroczeniem: pomiar pauzy jest niezainstalowany od 2026-11-05 (7.24), więc wada jest uśpiona. Przed ponownym zainstalowaniem pomiaru trzeba ją zamknąć.
- Dyspozycja: **defer** (sweep epic-osk, zgodnie z Notes epiki, linia 111) (A14).

**N4 — Rzadkie zakłócenia żywej kontroli, bez powtórzenia.** `[low]`
- DW-126: w 1 z 66 przebiegów krok 13a: „the page saw keydown x1” (`netflix-dpad-evidence-20261105-221850`); trzy kolejne przebiegi tego samego kodu bez problemu. Bramka z 7.26 zamieniła nowy problem w exit 1, o co chodziło.
- DW-129: krok 11, pole wyszukiwania z fokusem 3 s po pierwszym `pageScreen` (`20261106-003242` i starszy `20261031-174157`); 7.27 tej ścieżki nie dotyka.
- Dyspozycja: **defer**; częstość rozstrzygnie kolejne przebiegi na UM760.

**N5 — Reguła nakładki na `/watch` opiera się na niezmierzonym DOM (DW-130…DW-134).** `[medium]`
- Źródła: plan 7.28 (Design Notes: „Why chrome is excluded rather than overlays selected”); DW-130…DW-134.
- Fałszywy pozytyw podczas zwykłego odtwarzania zmieniłby OK z pauzy w klik (DW-131); `timeline-knob` był takim przypadkiem i został uchwycony na żywo. Inne stany (reklamy, powiadomienia) niezmierzone. Rozstrzyga odbiór: cały wieczór bez ringa na odtwarzaczu poza ekranem przerywającym.
- Dyspozycja: **defer** do odbioru (A12).

**N6 — `followTwin` nie przeszedł przeglądu soczewkami.** `[low]`
- Źródło: plan 7.27, Auto Run Result: „followTwin came after the review pass … the lenses never saw it”. Pokrywają go Vitest (`focus-progress-row.test.ts`, 619 linii) i żywy przebieg na krótkim rzędzie. Granica z 7.28 w tym samym `driver.ts` jest rozłączna: na `watch` `onTick` woła `syncPrompt`/`soleTargets`/`syncOverlay`, poza nim `followTwin` tylko bez modalu (`driver.ts:651-655`).
- Dyspozycja: **accept**, z odnotowaniem w A12.

### Diff-scope review (zawężony)

`bmad-review` nie był uruchomiony na całym diffie (ok. 2 300 linii w `src/`, `web/page/` i `tests/` oraz ok. 4 800 w `tools/`). Każdy z 7 planów ma własny zapis review (thorough: blind-hunter, edge-case-hunter, verification-gap, intent-alignment): 7.26 36 ustaleń (0 high, 3 medium), 7.27 26 (0 high, 4 medium), 7.28 26 (0 high, 0 medium, 6 maybe-false odroczonych do odbioru), 7.29 26 (0 high, 0 medium), 7.32 32 (0 high, 0 medium), 7.30 46 (0 high, 8 medium), 7.31 30 (0 high, 1 medium). Retro przejrzała ręcznie granice między ticketami:
- 7.27 × 7.28 (`onTick`, `onAction` w jednym `driver.ts`): rozłączne (N6).
- 7.29 × 7.17/7.21 (pauza a tytuł): naprawione, resztka DW-136 (wyścig), N2.
- 7.30 × 7.31 (`Enter-Step`, moduł a rozbicie): równoważność 0 różnic; `check-dpad-verdict.ps1` pilnuje listy plików, ids 1..17 i zakazu `return`/`exit` w plikach kroków.
- 7.32 × AD-1 (lista CDP): czysto (F7).
- Granice nieprzejrzane: 7.28 × 7.12 (Back na `watch` przy nakładce; plan mówi, że Back zostaje Backiem `watch`), 7.32 × 7.5/7.3 (adopcja a dev harness, cichy reload z DW-56, testowane w `BrowserHostTests.AdoptionProbe.cs`), 7.12 × 7.19 i 7.16 × 7.17 z pierwszej wersji nadal nieprzejrzane. Niesprawdzone, nie czyste.

### Lekcje procesowe (journal i `ATTENTION` runu `20261105-222716-139f`)

**P1 — Limit tokenów na story nadal nic nie mówi.** `token-budget-exceeded` przy wszystkich siedmiu wpisach (od 3,16 mln przy 7.26 do 7,45 mln przy 7.30 ważonych, limit 2 mln), a ostrzeżenie `max_tokens_per_session` (4 mln) padło sześć razy (7.27, 7.29, 7.32, 7.30 dev i review, 7.31). `policy.toml`: `max_tokens_per_story = 2000000` bez zmiany od pierwszej retro (A8).

**P2 — Brak eskalacji i ponowień.** 7 z 7 wpisów `dev×1`; żadnego timeoutu sesji przy `session_timeout_min = 240`; wybór „nowy run zamiast `resume`” zadziałał, bo stary run stoi na `epic-boundary` z werdyktem rejected.

**P3 — Auto-retro pomija epikę, która ma już plik retro.** `retro-auto-skipped`, `reason: already-done`. Po odrzuconej retro i wpisach remediacyjnych retro dla nowych wpisów trzeba uruchomić ręcznie; run sam nie odświeży werdyktu, który go wstrzymuje.

**P4 — Zdegradowane zamknięcie worktree 7.30.** `worktree-teardown-degraded` (`Permission denied` przy `git worktree remove`; rmtree+prune; katalog `.bmad-loop/runs/20261105-222716-139f/worktrees/7.30` nadal istnieje, jest zignorowany przez git i nie figuruje w `git worktree list`). Nie dotykane przez retro.

**P5 — Żywe kontrole kolidują z innymi aplikacjami użytkownika.** `check-smoke.ps1` w 7.30: exit 2, „CDP port 9222 is already listening” (`Nimbalyst.exe`); `check-browserhost-*` uciekło na port 9230. Smoke więc nie ma żywego przebiegu po 7.24 (R11, Done when 2).

## Behavior verification

Ran on UM760 (`MediaStation`, `F7BSI`, `EliteMini Series`), 2026-11-06, na `HEAD` `7db84ba`, drzewo czyste:
- `dotnet build MediaStation.slnx -c Release`: kod 0. `dotnet test --solution MediaStation.slnx -c Release --no-build`: **2 711 / 2 711**, 0 pominiętych, 0 niepowodzeń, kod 0 (pierwsza wersja: 2 687).
- `web/`: `npm run contracts` kod 0; `npm run typecheck` kod 0; `npx vitest run`: 41 plików, **1 687 / 1 687**, kod 0 (pierwsza wersja: 39 plików, 1 536). `npm ci` pominięte: `web/package.json` i `web/package-lock.json` bez zmian w `f1713d3..HEAD` (`git diff --stat` puste).
- Samotesty narzędzi, Windows PowerShell 5.1 i pwsh 7, wszystkie kod 0:

| Skrypt | PASS | FAIL |
|---|---|---|
| `tools/check-dpad-verdict.ps1` | 53 / 53 | 0 |
| `tools/check-checks-module.ps1` | 39 / 39 | 0 |
| `tools/check-run-entries.ps1` | 24 / 24 | 0 |

- Ograniczenia architektury: zob. F7.

Dowody żywe z planów (zebrane przez sesje orkiestrujące tego runu na UM760, nie powtarzane przez retro): `check-netflix-dpad.ps1` exit 0 na kodzie końcowym po 7.31 (`netflix-dpad-evidence-20261106-062934`); `-BreakStep 8` exit 1 (`061050`); `-BreakStep 5` exit 0 przy kroku wykluczonym (`232940`, 7.26, jeszcze przed opróżnieniem listy); `check-netflix-pause.ps1` exit 0 z `browseTitleRan: true` (`031629`) i mutant exit 1 (`025843`); `check-browserhost-adopt.ps1` exit 0 (`040038`, `050936`); `check-browserhost-tracer.ps1` exit 0 (`050846`); `check-home-s10.ps1 -InjectHome -Targets shell-hung` exit 0.

Nieuruchomione przez retro, z powodem:
- Żywe kontrole Netflixa chodzą na prawdziwym koncie i zajmują ekran planu; retro bez nadzoru ich nie uruchamiała. Kod produktu zmieniony po ostatnich żywych przebiegach `check-netflix-pause.ps1` i `check-smoke.ps1`: 7.32 (`BrowserHost.Probe.cs`, `.Session.cs`, `.PageMessages.cs`, `.Transport.cs`). Ścieżka adopcji nie jest ścieżką tych kontroli (startują świeży proces), ale ich żywy przebieg po 7.32 nie istnieje (A12).
- Ekrany „Czy nadal oglądasz?” i koniec serialu: nie do wywołania bez nadzoru (plan 7.28).
- TV, uśpienie, dźwięk, fizyczny pilot: tylko odbiór użytkownika.

## Previous-retro follow-through

### Z `epic-browserhost` (Action items)

| Pozycja (owner) | Wylądowała? | Dowód |
|---|---|---|
| A3 Wspólny moduł skryptów smoke (Sofia → dev loop) | **tak** (w pierwszej wersji: nie) | `tools/MediaStation.Checks.psm1`, wpis 7.30, `check-checks-module.ps1` 39 PASS |
| A1, A2, A4, A5, A6, lekcja P2 | tak, bez zmian | zob. pierwsza wersja (`11ff866`) |
| A7 Zapisywać koniec zakresu w planie albo journalu (narzędzia loopa) | brak dowodu | plany nadal mają tylko `baseline_revision`; zakresy dało się odtworzyć, bo każdy baseline to merge poprzedniego wpisu |

### Z pierwszej wersji tej retro (A1–A10)

| Pozycja (owner) | Wylądowała? | Dowód |
|---|---|---|
| A1 Ring `progress-card`, kroki 5–7, kod wyjścia jako bramka (Sofia → dev loop) | tak | wpisy 7.26 i 7.27, DW-94 i DW-96 `done`; zastrzeżenie N1 |
| A2 Rozstrzygnąć DW-93 (Sofia + użytkownik) | tak | wpis 7.28, R18 w pliku epiki (decyzja użytkownika 2026-11-05), DW-93 `done` |
| A3 AD-10 a brak implementacji (Winston → Sofia) | tak | wpis 7.32, DW-72 `done`, `architecture-mediastation.md:390` |
| A4 Zamknąć „Open question”, potwierdzić `profileGate` (Sofia) | tak | `epic-netflix-dpad.md:105-107` |
| A5 Odbiór na UM760 przez `fp-acceptance` (użytkownik) | nie jeszcze | brak `epic-netflix-dpad-um760-acceptance.md`; poza zakresem tego runu |
| A6 Wspólny moduł PS i rozbicie `check-netflix-dpad.ps1` (Sofia → dev loop) | tak | wpisy 7.30 i 7.31 (F8, F9) |
| A7 Jawne wyłączanie znanego czerwonego kroku (`bmad-project-context` / Sofia) | tak | commit `83bca08` (AGENTS.md); mechanizm w skrypcie: `$ExcludedSteps`; przykład w AGENTS.md jest nieaktualny: DW-127 (open) |
| A8 Skalibrować `max_tokens_per_story` (autor loopa) | nie | `policy.toml:23` bez zmiany; 7 z 7 wpisów przekroczyło limit (P1) |
| A9 Tickety zależne od stanu konta opisują wynik „stan nieodtwarzalny” (Sofia) | tak | `epic-netflix-dpad.md:109` (decyzja 2026-11-05); 7.28 zapisuje „not applicable” dla ekranów, których nie da się wywołać, bez eskalacji |
| A10 AGENTS.md: `npm ci` i kolejność `contracts` przed `typecheck` | tak | AGENTS.md, sekcja „Web tests” (`83bca08`) |

## Action items

Wszystkie to propozycje; nic nie zostało zastosowane. A1–A10 z pierwszej wersji mają stan w tabeli wyżej; pozostają otwarte tylko A5, A8 i część A7.

| ID | Typ | Pozycja | Źródło | Owner |
|---|---|---|---|---|
| A5 | Odbiór (użytkownik) | `fp-acceptance` na UM760 dla całej epiki (lista w A12). | F2, F5, N2, N5 | użytkownik |
| A8 | Proces | Skalibrować `limits.max_tokens_per_story` (i rozważyć `max_tokens_per_session`) do realnego zużycia albo wyłączyć ostrzeżenie: przekroczone przy 31 z 32 wpisów (24 z 25 + 7 z 7). | P1 | autor loopa |
| A11 | Decyzja | Rozstrzygnąć, jak kroki 5–6 mierzą ruch ringa na rzędzie kołowym (odległość po `href`, DW-128), bo to zmienia, co kontrola dowodzi. | N1 | Sofia + użytkownik |
| A12 | Odbiór (lista dla `fp-acceptance`) | Poza listą z pierwszej wersji (A5): (1) „Czy nadal oglądasz?” i koniec serialu na żywo, ring na głównej akcji, brak ringa na odtwarzaczu przez cały wieczór, OK pauzuje po zniknięciu nakładki (DW-130…DW-134); (2) trasa D-padem do `/watch` i z powrotem: tytuł na kafelku znika po Back → Home (DW-135, DW-136); (3) żywe `check-smoke.ps1` i `check-netflix-pause.ps1` po 7.32 (port 9222 wolny od innych aplikacji); (4) po jednym żywym przebiegu kontroli, których reguły scalił 7.30 (DW-142); (5) częstość DW-126 i DW-129; (6) `followTwin` na rzędzie kołowym przy fizycznym pilocie (N6). Jeśli (2) pokaże brak tytułu, osobny wpis dla DW-135. | N2, N5, N6, F2, F4 | użytkownik; Sofia (ewentualny wpis) |
| A13 | Spec reconciliation (agent context) | AGENTS.md: zaktualizować przykład „step 5 … DW-96” (DW-127) i dopisać regułę, że nowe `tools/*.ps1` importują `MediaStation.Checks.psm1`, a zmiana w `tools/` uruchamia `check-checks-module.ps1` i `check-run-entries.ps1` (DW-140). | F9, DW-127, DW-140 | `bmad-project-context` / Sofia |
| A14 | Remediation (sweep epic-osk) | `Wait-ForegroundLock` w sześciu kontrolach (DW-143) przed ponownym zainstalowaniem pomiaru pauzy; razem z drobnymi DW-137, DW-138, DW-139, DW-141. | N3 | Sofia → dev loop |
| A15 | Decision records | Zob. sekcja niżej: dwie propozycje ADR (7.27 i 7.28). | 7.27, 7.28 | użytkownik zatwierdza; zapis `bmad-retrospective` interaktywnie |
| A16 | Proces | Po odrzuconej retro i wpisach remediacyjnych uruchamiać retro dla nowych wpisów ręcznie (`bmad-retrospective -H <epic>`), bo auto-retro pomija epikę z istniejącym plikiem (`already-done`) i werdykt wstrzymujący run się nie odświeża. | P3 | autor loopa / Orchestrator |
| A17 | Porządek | Usunąć pozostały katalog `.bmad-loop/runs/20261105-222716-139f/worktrees/7.30` (zdegradowane zamknięcie) po zamknięciu runu; git go ignoruje, `git worktree list` go nie wymienia. | P4 | użytkownik |

## Decision records

Sprawdzone decyzje z planów 7.26–7.32 pod kątem testu „trudna do odwrócenia, zaskakująca bez kontekstu, wynik kompromisu, nigdzie jeszcze nie zapisana”. Istniejące ADR: `src/MediaStation.App/Hosts/Browser/adr-browserhost-strips-compat-layer-from-browser-env.md` i `adr-browserhost-profile-lock-and-port-preflight.md`.

Nie przechodzą testu (już zapisane albo odwracalne): pytanie adopcji w 7.32 (AD-10, `architecture-mediastation.md:390`); reguła pozycji `pause()` w 7.29 (AD-7, wiersz `pause`); lista wykluczeń kroków i `Enter-Step` w 7.26 (skrypt i `check-dpad-verdict.ps1`); reguły scalania kopii i DPI-aware `Save-Evidence` w 7.30 oraz bajt-w-bajt rozbicie w 7.31 (odwracalne, pilnowane testem równoważności).

Propozycje (headless: nie zapisano żadnego pliku):
1. **`adr-netflix-driver-treats-non-chrome-watch-buttons-as-overlay.md`** (obok `web/page/drivers/netflix/`). Plan 7.28, commit `cddb27d`. Kontekst: DOM ekranów „Czy nadal oglądasz?” i końca serialu nie został zmierzony, a sanitizer jest listą dozwolonych. Decyzja: nakładką jest każdy pokazany przycisk w `WATCH_VIEW`, który nie jest chromem odtwarzacza. Dlaczego: Design Notes planu 7.28 („Why chrome is excluded rather than overlays selected”); koszt to ryzyko fałszywego pozytywu zamieniającego OK z pauzy w klik (DW-131), pilnowane krokiem 14 kontroli.
2. **`adr-focus-engine-places-ring-by-measured-carousel-travel.md`** (obok `web/page/runtime/`). Plan 7.27, commit `3ed546f`. Kontekst: Netflix przesuwa krótki rząd tylko do końca, a rząd 8 tytułów jest kołowy i re-bazuje po animacji. Decyzja: rzędy zgłaszają `travel` (0 = spoczynek, `null` = nieznany), silnik stawia ring wg miejsca zatrzymania, a driver `followTwin` przenosi ring na kartę o tym samym `href`. Dlaczego: Design Notes planu 7.27 (diagnoza z sond na żywo); wiedza o Netflixie zostaje w driverze (AD-6).

## Acceptance verdict

**accepted-with-open-items** (werdykt maszynowy, kryteria `declared`: Requirements R1–R18 i Done when 1–5 z pliku epiki).

- Wszystkie 32 wpisy skończone; `pending_tickets` puste.
- **Blokujący finding pierwszej wersji (F1, R2) zamknięty:** `$ExcludedSteps` puste, kroki 5–7 liczą się, żywa kontrola exit 0 na kodzie końcowym po każdym wpisie od 7.27 do 7.31 (F1), a kod wyjścia jest bramką regresji (7.26: `-BreakStep 8` exit 1, nowy problem w kroku 13 dał exit 1 w `221850`). Vitest 1 687 / 1 687, .NET 2 711 / 2 711, samotesty narzędzi w obu edycjach PowerShella zielone na `HEAD`.
- Spełnione dodatkowo względem pierwszej wersji: R18 w kodzie (7.28), R14 / DW-118 na zmierzonej trasie (7.29), AD-10 zbudowane (7.32), wspólny moduł skryptów (7.30) i podział `check-netflix-dpad.ps1` (7.31).
- Nadal spełnione z pierwszej wersji: R3, R4, R6–R10, R13, R15–R17; R11 i Done when 2 (`check-smoke.ps1 -Publish` PASS, `smoke-evidence-20261105-190840`, na kodzie sprzed 7.32; zob. P5); R12 i Done when 4; Done when 1.
- **Otwarte, śledzone (nie blokujące):** N1 (DW-128), N2 (DW-135), N3 (DW-143), N4 (DW-126, DW-129), N5 (DW-130…DW-134), N6, oraz odroczone drobne DW-136…DW-142. Do odbioru na UM760: R1 (prawdziwy `limit`), R5 (czołówka), nakładki na `/watch`, trasa D-padem z kafelkiem, Done when 3 i 5 (TV, ucho, uśpienie) i lista A12.

Decyzja człowieka nadpisuje ten werdykt. Werdykt nie jest odbiorem: run `20261105-222716-139f` stoi na `epic-boundary` do zamknięcia epiki przez Sofię po „accepted” użytkownika.

## Open questions

- Czy kroki 5–6 mają mierzyć ruch po `href` na rzędzie kołowym (DW-128), mimo że zmienia to, co kontrola dowodzi?
- Czy trasa D-padem do `/watch` (przycisk `play-button` w modalu, klik karty) trafia w brak faktów z DW-135, czy w trasę `pushState`, na której tytuł działa?
- Czy dwie propozycje ADR (A15) mają być zapisane?
- Czy DW-143 zamykać przed ponownym zainstalowaniem pomiaru pauzy (A14), czy dopiero w sweepie epic-osk?

## Assumptions

- Epika z wywołania `-H epic-netflix-dpad`, dopasowana po `slug` w `tickets.py status`; folder z `epic_file`. Istniejący plik retro załadowany i uzgodniony z bieżącymi dowodami (wersja z 2026-11-05 jest w historii gita, commit `11ff866`).
- `pending_tickets` puste; żaden wpis nie stoi na `built`.
- Koniec ostatniego zakresu (7.31) wywnioskowany jako `HEAD` `7db84ba`; po nim nie ma commitów. Sześć commitów między `debfcd8` i `f1713d3` uznane za poza zakresami wpisów.
- Werdykt **accepted-with-open-items** wydany bez decyzji człowieka, na podstawie zamknięcia F1 i braku otwartego blokującego findingu; N1, N2, N3 uznane za nieblokujące, bo dotyczą rzędu, trasy lub stanu (pomiar pauzy niezainstalowany), których bieżąca kontrola ani wymagania epiki nie wykazują jako niespełnione.
- Żywe kontrole Netflixa nieuruchomione przez retro (prawdziwe konto, bez nadzoru); użyte dowody z planów 7.26–7.32 z 2026-11-06, przy kodzie produktu zmienionym po nich tylko w 7.32 (zob. Behavior verification).
- `bmad-review` nieuruchomiony na całym diffie; zawężenie opisane w „Diff-scope review”.
- Faza dyskusji zespołu pominięta (tryb headless).
- Wszystkie action items i propozycje ADR to propozycje bez zgody użytkownika; żaden plik ADR nie został zapisany.
- Weryfikacje offline na `HEAD` zmieniły tylko pliki ignorowane przez git (wygenerowane typy, logi w `%LOCALAPPDATA%\MediaStation\retro-verify\`); `git status` czysty po przebiegu.
