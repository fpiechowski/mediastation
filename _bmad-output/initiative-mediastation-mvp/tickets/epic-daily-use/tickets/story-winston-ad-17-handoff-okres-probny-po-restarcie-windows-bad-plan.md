---
title: 'Winston: AD-17 (handoff, okres próbny po restarcie Windows, błąd configu) i AD-8 (hook zdjęty bez trzymanego klawisza, okno-duch zawieszonego shella)'
type: 'chore'
ticket: '1'
created: '2026-11-29'
status: built
baseline_revision: '34eeec280fb1bb5e5788779e5d1f07d92f8a0f4a'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: ['{project-root}/_bmad-output/initiative-mediastation-mvp/tickets/epic-input/tickets/bug-check-home-s10-home-przy-zawieszonym-shellu-i-cel-edge-nie-d-plan.md', '{project-root}/_bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md']
warnings: ['oversized']
deferred: []
---

<intent-contract>

## Intent

**Problem:** Wpisy kodu 14.2, 14.3, 14.4, 14.6 i 14.10 czekają na sześć decyzji architektury: handoff, który przeżywa koniec starego supervisora (DW-356), nowy supervisor, który ginie zaraz po starcie (DW-357), okres próbny po restarcie Windows (DW-328), koniec dziecka z kodem 6, 3 albo 0 w okresie próbnym (DW-376), hook zdjęty bez trzymanego klawisza (DW-333) i Home przy oknie-duchu `dwm` (DW-31). AD-17 ma dziś zdanie „Restart Windows w okresie próbnym gubi `--rollback-to` (DW-328)” zamiast reguły.

**Approach:** Etap dev to NIE `bmad-build-auto`. To sesja Winstona (`bmad-agent-architect`, `bmad-architecture` w trybie aktualizacji, headless) w worktree tego wpisu (wzór: 13.3). Winston decyduje punkty (1)–(6) wpisu, zapisuje je w AD-17 i AD-8 (AD-15, gdy trzeba), dopisuje linie `Update` w rejestrze, sprawdza wynik w trybie walidacji, pisze `## Verification` w tym planie i ustawia plan na `built`. Wpis nie zmienia kodu produktu.

## Boundaries & Constraints

**Always:**
- Maszyna planowania: UM760 (`MEDIASTATION`, F7BSI, EliteMini Series), 2026-11-29. Sesja Winstona sprawdza maszynę jeszcze raz poleceniem z AGENTS.md i zapisuje wynik w `## Implementation Notes`.
- Każda decyzja ma datę sesji, `(auto)`, numer DW i nazwę wpisu, który ją buduje: (1) i (2) wpis 14.2, (3) wpis 14.3, (4) wpis 14.4, (5) wpis 14.6, (6) wpis 14.10. Styl znaczników jak w AD-17 (`[decyzja 2026-11-29 (auto), Winston, wpis 14.1, DW-356; buduje 14.2]`).
- Reguły opisują stan docelowy. Zdanie o obecnym kodzie, który jeszcze go nie ma, mówi, który wpis go zmienia.
- Zdanie „Restart Windows w okresie próbnym gubi `--rollback-to` (DW-328)” w AD-17 („Gotowość”) dostaje w miejsce siebie regułę z punktu (3). Zdanie o DW-325 zostaje.
- Zachowaj zachowania z „Must not change” epiki: handoff przy udanym starcie nowej wersji, rollback po 3 nieudanych startach, adopcja żywych aplikacji po restarcie, kolejność mute → minimize przy Home (AD-5).
- Zachowaj CRLF w `architecture-mediastation.md` i `deferred-work.md`: `git diff --stat` pokazuje tylko zmienione linie. Frontmatter architektury `updated:` na datę sesji. Proza po polsku według ASD-STE100.
- Gdy decyzja zmienia zakres wpisu kodu (jego description, verify albo plik liścia), Winston pisze to pod `Open` w handoffie; Epic Lead uruchamia Sofię do przeglądu wpisu.
- Commity po ścieżkach, po angielsku, bez push, nigdy `git add -A`.

**Never:**
- Nie zmieniaj kodu (`src/`, `web/`, `tools/`, `tests/`), EXPERIENCE, DESIGN, pliku epiki, `tickets.toml` ani plików liści. W `deferred-work.md` tylko nowe linie `Update`; bez zmiany `status`, `owner` i innych pól (`status: done` daje wpis kodu).
- Bez `dotnet test`, bez buildów, bez żywego przebiegu, bez aplikacji, Edge i konta Netflix (live checks off). Bez etapu verification (stage off).
- Nie przepisuj AD, których wpis nie dotyczy. Nie usuwaj historii poza zdaniem DW-328, które reguła zastępuje.

</intent-contract>

## Code Map

Architektura (`_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`, 969 linii CRLF, bardzo długie linie; czytaj po zakresach):
- l. 808–842 AD-17. l. 817 handoff (`SupervisorHandoff.Plan`, start nowego supervisora, `startFailed` cofa zadanie): miejsce na (1) i (2). l. 818 „Gotowość” i okres próbny (`RollbackPolicy`, nieudany start „także 0, 2, 3, 6 i 10”, `rejected-versions.json`, zdanie DW-328 na końcu): miejsce na (3) i (4). l. 821–841 data root i `install.json` (plik próby w data root musi być zgodny z tym punktem).
- l. 353–471 AD-8; l. 373 watchdog hooka (DW-6, ciche trzymanie): miejsce na (5) i na część (6) o hooku. l. 561 AD-10 watchdog (spójność). l. 753–771 AD-15 (tożsamość okien, właściciel foreground): miejsce na część (6) o bramce foreground.

Kod (tylko do odczytu, żeby zdania zgadzały się z kodem):
- `src/MediaStation.App/Supervise/SupervisorHandoffPlatform.cs:76` `StartSupervisor`: `Process.Start` bez `CREATE_BREAKAWAY_FROM_JOB` (DW-356).
- `src/MediaStation.Core/Supervise/SupervisorRun.cs:189` gałąź kodu 15 i `:512` `TryHandoff` (DW-357); `:341` `superviseProbationEnded`; `:401–504` lista odrzuconych (`ReadRejected`, `Reject`).
- `src/MediaStation.Core/Supervise/RollbackPolicy.cs:26`, `SupervisorBackoff.cs:20–28` (kody 0, 2, 3, 6, 10 kończą przebieg celowo), `src/MediaStation.Core/Cli/ExitCode.cs`, `CliArgs.cs:94` `--rollback-to`, `src/MediaStation.App/CompositionRoot.cs:135` (DW-328, DW-376).
- `src/MediaStation.App/Platform/Input/HookWatchdog.cs`, `InputHub.cs:27,53,262` (`ReinstallHooks`), `src/MediaStation.Core/Input/InputPolicy.cs:108` `HookSilenceMs`, `src/MediaStation.Core/Input/InjectionMarker.cs` (DW-333).
- `src/MediaStation.Core/Input/ManagedWindows.cs:111–132` `ManagedForegroundProbe.IsManaged` (hwnd i pid; DW-31, przyczyna b).

Wejście: `deferred-work.md` DW-31 (l. 307), DW-328 (l. 3620), DW-333 (l. 3668), DW-356 (l. 3903), DW-357 (l. 3914), DW-376 (l. 4115); plan S10 z `context` (diagnoza DW-31, przyczyny a i b); retro `tickets/epic-deploy-resilience/epic-deploy-resilience-retrospective.md`, R1 i R2.

## Tasks & Acceptance

**Execution:**
- [x] `architecture-mediastation/architecture-mediastation.md`, AD-17 handoff (l. 817) -- decyzje (1) DW-356 i (2) DW-357: sposób startu nowego supervisora, który przeżywa koniec starego i instancji zadania; reguła `TryHandoff` przy nowym supervisorze, który ginie zaraz po starcie (czas obserwacji, dowód życia, cofnięcie zadania, restart bieżącej wersji zamiast kodu 0), także przy kodzie 10 przed `RunAsync` bez logu -- buduje 14.2.
- [x] ten sam plik, AD-17 „Gotowość” (l. 818) -- decyzja (3) DW-328: gdzie trwa okres próbny przy akcji zadania z samym `--supervise` i co przy nieczytelnym stanie próby; reguła w miejsce zdania DW-328 -- buduje 14.3. Decyzja (4) DW-376: czy kod 6, 3 albo 0 w okresie próbnym to nieudany start i kiedy wpis listy odrzuconych znika -- buduje 14.4.
- [x] ten sam plik, AD-8 (l. 373) -- decyzja (5) DW-333: jak watchdog wykrywa hook zdjęty bez trzymanego klawisza (bez `GetLastInputInfo`, odrzuconego w 11.15) -- buduje 14.6.
- [x] ten sam plik, AD-8 i AD-15 (gdy trzeba) -- decyzja (6) DW-31: Home przy duchu `dwm` (klasa `Ghost`) nad zawieszonym shellem, po zważeniu przyczyn (a) i (b) z planu S10; jedna z opcji wpisu albo inna droga z AD-8 -- buduje 14.10.
- [x] ten sam plik, frontmatter -- `updated:` na datę sesji.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- po jednej linii `Update <data> (auto), Winston, wpis 14.1, ran on <maszyna>: <decyzja>; buduje wpis <ref>.` pod DW-31, DW-328, DW-333, DW-356, DW-357 i DW-376, CRLF.
- [x] `architecture-mediastation/architecture-mediastation.md` -- `bmad-architecture` w trybie walidacji na zmienionym pliku: bez sprzeczności z EXPERIENCE i z innymi AD; każdą znalezioną sprzeczność usuń przed handoffem.
- [x] `tickets/epic-daily-use/tickets/story-winston-ad-17-handoff-okres-probny-po-restarcie-windows-bad-plan.md` (ten plan) -- `## Implementation Notes` (maszyna, każda decyzja `(auto)` z powodem i odrzuconymi opcjami), `## Verification` z dowodem każdego punktu `verify`, potem `## Auto Run Result` z commitem; status planu `built`.

**Acceptance Criteria:**
- Given gałąź wpisu po sesji Winstona, when uruchomisz `git diff --stat 34eeec280fb1bb5e5788779e5d1f07d92f8a0f4a -- . ':!_bmad-output/initiative-mediastation-mvp/tickets/epic-daily-use/'` (bez tego planu i `build-metrics.jsonl` epiki, który należy do Ticket leada), then lista ma tylko pliki w `architecture-mediastation/` i `deferred-work.md`, a liczba linii `deferred-work.md` to kilka, nie cały plik.
- Given zmieniona architektura, when przeczytasz AD-17 i AD-8 (AD-15), then każdy z punktów (1)–(6) ma regułę z datą, `(auto)`, numerem DW i wpisem, który ją buduje, a zdania „Restart Windows w okresie próbnym gubi `--rollback-to` (DW-328)” już nie ma.
- Given zmieniony rejestr, when przeczytasz DW-31, DW-328, DW-333, DW-356, DW-357 i DW-376, then każdy ma nową linię `Update` z decyzją, a `status` każdego jest bez zmiany.
- Given walidacja `bmad-architecture`, when sprawdzi zmieniony plik, then raport nie ma sprzeczności z EXPERIENCE ani z innymi AD, a jego wynik jest w `## Verification`.

## Implementation Notes

Sesja Winstona (`bmad-agent-architect`, `bmad-architecture`: aktualizacja, potem walidacja, headless), 2026-11-29. Maszyna: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), sprawdzona poleceniem z AGENTS.md. Baza `34eeec28` jest przodkiem HEAD (exit 0).

Fakty Win32 sprawdzone na learn.microsoft.com: hook LL zdjęty po `LowLevelHooksTimeout` znika po cichu i aplikacja nie może tego wykryć (`LowLevelKeyboardProc`); `DisableProcessWindowsGhosting` wyłącza ducha dla procesu do jego końca; `CREATE_BREAKAWAY_FROM_JOB` bez joba nie ma skutku, a w jobie bez `JOB_OBJECT_LIMIT_BREAKAWAY_OK` daje `ERROR_ACCESS_DENIED`. Z kodu: `install.ps1` rejestruje zadanie bez limitu czasu i z `MultipleInstances IgnoreNew`; `App.xaml` ma `ShutdownMode=OnMainWindowClose`; dziecko trybu głównego nie zwraca kodu 6 (błąd configu to ekran błędu bez gotowości, `ShellBridge.cs:198`).

Decyzje (każda 2026-11-29 (auto), Winston, ze znacznikiem w spine):
- (1) DW-356, AD-17 „Start i obserwacja nowego supervisora”, buduje 14.2: `CreateProcess` z `CREATE_BREAKAWAY_FROM_JOB`. Przy odmowie breakaway jeden zwykły start (`superviseBreakawayRefused {win32Error}`), a stary supervisor czeka na koniec nowego i kończy się jego kodem (`superviseHandoffWaiting`), więc instancja zadania trwa. Pole `breakaway` we wpisach handoffu i rollbacku. Powód: Microsoft nie dokumentuje, czy job Task Scheduler pozwala na breakaway. Odrzucone: `Run` zadania (jedna instancja, brak `--rollback-to`, brak obserwacji), porzucenie handoffu przy odmowie.
- (2) DW-357, ten sam punkt, buduje 14.2: dowód życia to named event `Local\MediaStation.Ready.<pid nowego>` w 30 s. Porażka: `newSupervisorExited` (także kod 10 bez logu) albo `newSupervisorTimeout` (zabicie tylko procesu nowego), cofnięcie zadania, restart bieżącej wersji zamiast kodu 0. Przejściowy błąd rollbacku zostawia okres próbny i plik z licznikiem na limicie; okres próbny kończy tylko odrzucenie planu. Odrzucone: sam czas życia procesu, czekanie na gotowość dziecka nowej wersji.
- (3) DW-328, AD-17 „Plik próby”, buduje 14.3: `<data root>\probation.json` `{ schemaVersion: 1, version, rollbackTo, failedStarts }`. Plik tworzą handoff (przed przepięciem zadania) i supervisor z flagą bez pliku; rollback go nie pisze. Usunięcie: pierwsza gotowość, udany rollback, odrzucony plan rollbacku, nieudany handoff przy zadaniu na bieżącej wersji. Stan nieczytelny (po 3 próbach): `superviseProbationUnreadable`, bez okresu próbnego, chyba że daje go flaga. Zdanie o DW-328 zastąpione regułą, zdanie o DW-325 zostało. Odrzucone: flaga w akcji zadania, zgadywanie wersji powrotu.
- (4) DW-376, AD-17 „Kody wyjścia i błąd configu w okresie próbnym”, buduje 14.4: kod 3 to celowy koniec (plik zostaje); kod 0 zostaje nieudanym startem; kod 6 i nowy event `Local\MediaStation.ConfigBlocked.<pid supervisora>` to nieudany start z `reason: "configErrors"`. Wpis `configErrors` usuwa każda gotowość, gdy config zmienił się po `rejectedAt`; wpis wersji usuwa jej pierwsza gotowość; Updater znów oferuje wersję usuniętą z listy. Wyjątek od ekranu błędu konfiguracji (AD-11) w okresie próbnym zapisany w AD-17. Odrzucone: kod 0 jako celowy koniec, błąd configu bez zmiany listy, usunięcie wpisu przy `--apply-version`.
- (5) DW-333, AD-8 „Watchdog hooka”, buduje 14.6: odświeżenie obu hooków bez warunku co `HookRefreshMs` = 10 000 ms (`ReinstallHooks`, bez `ResetHookState`, bez wpisu przy sukcesie; porażka: `inputHubError` raz na przejście). Ciche trzymanie bez zmian. Odrzucone: test żywotności przez `SendInput` (licznik bezczynności, UIPI, klawisz do okna na wierzchu), wykrycie zastoju wątku, `GetLastInputInfo`.
- (6) DW-31, AD-8 „Zawieszony shell bez okna-ducha” i AD-15, buduje 14.10: `DisableProcessWindowsGhosting` przed pierwszym oknem procesu trybu głównego; bramka bez zmian. Skutek na Windows 11 nie jest zmierzony: sprawdza go odbiór na UM760. Odrzucone: duch jako okno zarządzane, `uiAccess`, `IsHungAppWindow`. Duch nad zawieszonym oknem innego procesu to znana luka w „Otwarte pytania”, a nie wyjątek od reguły Home.

Poprawka spójności w zakresie (5): zdanie AD-8 „InputHub rejestruje hook raz i nie ma watchdoga” było nieaktualne od 11.15 i dostało w miejsce siebie odsyłacz do punktu „Watchdog hooka”.

Reviewer Gate (headless): `lint_spine.py` (tylko `placeholder` low dla notacji pól logu, 53 wobec 50 na bazie) i trzy niezależne recenzje: `reviews/review-rubric-14.1.md`, `reviews/review-adversary-14.1.md`, `reviews/review-reality-14.1.md`. Poprawki z nich są w spine i w memlogu (wpisy „Reviewer Gate”). Walidacja: `reviews/validate-14.1.md`, 8 sprzeczności (0 wysokich), wszystkie usunięte, rozstrzygnięcie w tym raporcie.

## Plan Change Log

## Review Triage Log

## Verification

Wpis nie ma kodu, więc nie ma `dotnet test`, buildu ani self-testu (decyzja Epic Leada 2026-11-29 (auto)). Etap verification: nie dotyczy (stage off; wpis bez kodu). Winston wpisuje tu dowód każdego punktu `verify`.

**Commands:**
- `git diff --stat 34eeec280fb1bb5e5788779e5d1f07d92f8a0f4a -- . ':!_bmad-output/initiative-mediastation-mvp/tickets/epic-daily-use/'` (bez tego planu i `build-metrics.jsonl` epiki, który należy do Ticket leada) -- expected: tylko `architecture-mediastation/` i `deferred-work.md`, po kilka do kilkudziesięciu linii.
- `git diff 34eeec280fb1bb5e5788779e5d1f07d92f8a0f4a -- _bmad-output/initiative-mediastation-mvp/deferred-work.md` -- expected: tylko dodane linie `Update` pod sześcioma DW.
- `grep -n "Restart Windows w okresie próbnym gubi" _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- expected: brak wyniku (exit 1).

**Manual checks (if no CLI):**
- AD-17 i AD-8 (AD-15): sześć decyzji ze znacznikami (data, `(auto)`, DW, wpis budujący).
- Raport walidacji `bmad-architecture`: bez sprzeczności z EXPERIENCE i z innymi AD.

**Live (not-applicable: live checks off):**
- Restart Windows albo wylogowanie w okresie próbnym, handoff z prawdziwego zadania `MediaStation`, Home z pilota przy zawieszonym shellu na UM760: `not-applicable`, powód `live checks off`; idą do odbioru epiki na UM760.

**Dowody (2026-11-29, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), commit `6ccfd248`):**

| Punkt `verify` / kryterium | Wynik | Dowód |
| --- | --- | --- |
| Diff zmienia tylko `architecture-mediastation/` i `deferred-work.md` (linie `Update`) | pass | `git diff --stat 34eeec28 -- . ':(exclude)_bmad-output/initiative-mediastation-mvp/tickets/epic-daily-use/'` przed commitem: `.memlog.md` +11, `architecture-mediastation.md` +45/−8 (8 zmienionych linii, 37 nowych), `deferred-work.md` +6; nowe pliki tylko w `architecture-mediastation/reviews/` (4 raporty). Krótka forma `:!` nie działa w PowerShell (git: „Unimplemented pathspec magic”), więc użyta forma długa `:(exclude)`. CRLF zachowany: diff nie pokazuje całego pliku. |
| `deferred-work.md`: tylko nowe linie `Update`, statusy bez zmian | pass | `git diff 34eeec28 -- …/deferred-work.md`: 0 usuniętych, 6 dodanych linii, każda zaczyna się od `Update 2026-11-29 (auto), Winston, wpis 14.1`. Pola `status` DW-31, DW-328, DW-333, DW-356, DW-357, DW-376: `open` (bez zmiany). |
| Zdanie „Restart Windows w okresie próbnym gubi `--rollback-to` (DW-328)” zastąpione regułą | pass | `git grep -n "Restart Windows w okresie próbnym gubi" -- …/architecture-mediastation.md`: brak wyniku, exit 1. W tym miejscu „Gotowość” ma zdanie o pliku próby, a zdanie o DW-325 zostało. |
| AD-17: decyzje (1)–(4); AD-8 (i AD-15): (5) i (6), każda z datą, `(auto)`, DW i wpisem budującym | pass | Znaczniki w spine: `[decyzja 2026-11-29 (auto), Winston, wpis 14.1, DW-356, DW-357; buduje 14.2]`, `…, DW-328; buduje 14.3]`, `…, DW-376; buduje 14.4]`, `… DW-333; buduje 14.6]`, `…, DW-31; buduje 14.10]` (każdy 1 raz); AD-15 `[2026-11-29 (auto), wpis 14.1, DW-31]`. |
| Walidacja `bmad-architecture` bez sprzeczności z EXPERIENCE i z innymi AD | pass (po poprawkach) | `reviews/validate-14.1.md`: pierwszy przebieg 8 sprzeczności (0 wysokich, 2 średnie, 6 niskich); wszystkie usunięte w spine, rozstrzygnięcie S1–S8 w tym raporcie. Lint po poprawkach: tylko `placeholder` low (notacja pól logu). Reguła Home z AD-8 i EXPERIENCE („zawsze ratuje”) bez zmian. |
| Każdy z DW-328, DW-333, DW-356, DW-357, DW-376 i DW-31 ma `Update` z decyzją; `status: done` daje wpis kodu | pass | Jedna linia `Update` pod każdym z sześciu DW, z decyzją i wpisem budującym (14.2, 14.2, 14.3, 14.4, 14.6, 14.10). |
| Zachowania „Must not change” epiki | pass | Recenzja rubryki (`reviews/review-rubric-14.1.md`): udany handoff, rollback po 3 nieudanych startach, adopcja żywych aplikacji i mute → minimize (AD-5) bez zmian. |
| Etap verification | not-applicable | Stage off i wpis bez kodu (decyzja Epic Leada 2026-11-29 (auto)). |
| `dotnet test`, build, self-test | not-applicable | Wpis bez kodu produktu; nie uruchamiane. |
| Żywe punkty (restart Windows w okresie próbnym, handoff z zadania `MediaStation`, Home przy zawieszonym shellu) | not-applicable | Powód `live checks off`; idą do odbioru epiki na UM760, razem z pomiarem `breakaway` w logu i skutkiem `DisableProcessWindowsGhosting` na Windows 11. |

## Auto Run Result

Status: ready-for-dev (halt po planowaniu, `14.1 full. Halt after planning.`). Plan napisał `bmad-build-auto` 2026-11-29, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), na bazie `34eeec280fb1bb5e5788779e5d1f07d92f8a0f4a`. Następny etap: sesja Winstona (nie `bmad-build-auto`), jak mówi `## Intent`.

Status: built (etap dev, sesja Winstona, 2026-11-29 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)). Commit `6ccfd248` (spine, memlog, 4 raporty recenzji, 6 linii `Update` w rejestrze); ten plan w osobnym commicie po ścieżce. Bez push. Decyzje zmieniają zakres wpisów 14.2, 14.4, 14.6 i 14.10 (handoff Winstona, `Open`).
