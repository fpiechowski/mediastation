---
title: 'Winston: AD-17 (handoff, okres próbny po restarcie Windows, błąd configu) i AD-8 (hook zdjęty bez trzymanego klawisza, okno-duch zawieszonego shella)'
type: 'chore'
ticket: '1'
created: '2026-11-29'
status: ready-for-dev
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
- [ ] `architecture-mediastation/architecture-mediastation.md`, AD-17 handoff (l. 817) -- decyzje (1) DW-356 i (2) DW-357: sposób startu nowego supervisora, który przeżywa koniec starego i instancji zadania; reguła `TryHandoff` przy nowym supervisorze, który ginie zaraz po starcie (czas obserwacji, dowód życia, cofnięcie zadania, restart bieżącej wersji zamiast kodu 0), także przy kodzie 10 przed `RunAsync` bez logu -- buduje 14.2.
- [ ] ten sam plik, AD-17 „Gotowość” (l. 818) -- decyzja (3) DW-328: gdzie trwa okres próbny przy akcji zadania z samym `--supervise` i co przy nieczytelnym stanie próby; reguła w miejsce zdania DW-328 -- buduje 14.3. Decyzja (4) DW-376: czy kod 6, 3 albo 0 w okresie próbnym to nieudany start i kiedy wpis listy odrzuconych znika -- buduje 14.4.
- [ ] ten sam plik, AD-8 (l. 373) -- decyzja (5) DW-333: jak watchdog wykrywa hook zdjęty bez trzymanego klawisza (bez `GetLastInputInfo`, odrzuconego w 11.15) -- buduje 14.6.
- [ ] ten sam plik, AD-8 i AD-15 (gdy trzeba) -- decyzja (6) DW-31: Home przy duchu `dwm` (klasa `Ghost`) nad zawieszonym shellem, po zważeniu przyczyn (a) i (b) z planu S10; jedna z opcji wpisu albo inna droga z AD-8 -- buduje 14.10.
- [ ] ten sam plik, frontmatter -- `updated:` na datę sesji.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- po jednej linii `Update <data> (auto), Winston, wpis 14.1, ran on <maszyna>: <decyzja>; buduje wpis <ref>.` pod DW-31, DW-328, DW-333, DW-356, DW-357 i DW-376, CRLF.
- [ ] `architecture-mediastation/architecture-mediastation.md` -- `bmad-architecture` w trybie walidacji na zmienionym pliku: bez sprzeczności z EXPERIENCE i z innymi AD; każdą znalezioną sprzeczność usuń przed handoffem.
- [ ] `tickets/epic-daily-use/tickets/story-winston-ad-17-handoff-okres-probny-po-restarcie-windows-bad-plan.md` (ten plan) -- `## Implementation Notes` (maszyna, każda decyzja `(auto)` z powodem i odrzuconymi opcjami), `## Verification` z dowodem każdego punktu `verify`, potem `## Auto Run Result` z commitem; status planu `built`.

**Acceptance Criteria:**
- Given gałąź wpisu po sesji Winstona, when uruchomisz `git diff --stat 34eeec280fb1bb5e5788779e5d1f07d92f8a0f4a -- . ':!_bmad-output/initiative-mediastation-mvp/tickets/epic-daily-use/'` (bez tego planu i `build-metrics.jsonl` epiki, który należy do Ticket leada), then lista ma tylko pliki w `architecture-mediastation/` i `deferred-work.md`, a liczba linii `deferred-work.md` to kilka, nie cały plik.
- Given zmieniona architektura, when przeczytasz AD-17 i AD-8 (AD-15), then każdy z punktów (1)–(6) ma regułę z datą, `(auto)`, numerem DW i wpisem, który ją buduje, a zdania „Restart Windows w okresie próbnym gubi `--rollback-to` (DW-328)” już nie ma.
- Given zmieniony rejestr, when przeczytasz DW-31, DW-328, DW-333, DW-356, DW-357 i DW-376, then każdy ma nową linię `Update` z decyzją, a `status` każdego jest bez zmiany.
- Given walidacja `bmad-architecture`, when sprawdzi zmieniony plik, then raport nie ma sprzeczności z EXPERIENCE ani z innymi AD, a jego wynik jest w `## Verification`.

## Implementation Notes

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

## Auto Run Result

Status: ready-for-dev (halt po planowaniu, `14.1 full. Halt after planning.`). Plan napisał `bmad-build-auto` 2026-11-29, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), na bazie `34eeec280fb1bb5e5788779e5d1f07d92f8a0f4a`. Następny etap: sesja Winstona (nie `bmad-build-auto`), jak mówi `## Intent`.
