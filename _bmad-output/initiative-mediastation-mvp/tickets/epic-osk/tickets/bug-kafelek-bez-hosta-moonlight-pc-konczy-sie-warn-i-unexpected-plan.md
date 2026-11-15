---
title: "Kafelek bez hosta (`moonlight-pc`) kończy się `warn` i `unexpected`, a „Zamknij” wisi 45 s w „Zamykanie”"
ticket: 17
status: blocked
blocked_at: "2026-11-15"
blocked_reason: "intent gap: kryterium 1 wymaga stanu kafelka 'niedostępna w tej wersji', rozróżnialnego od awarii; EXPERIENCE (State Patterns), DESIGN (Stany kafelka) i AD-10 (stany cyklu życia) go nie mają. Pytanie dla Sally (stan, chip, linia, AppMenu) i Winstona (AD-10: nowy AppLifecycleState albo powód w Failed; AD-14 'Wejście w Failed', DW-175)."
---

## Auto Run Result

Status: `blocked` (etap planu, `bmad-build-auto 8.17 full`, halt po planowaniu). Ran on UM760 (MEDIASTATION / F7BSI / EliteMini Series), 2026-11-15, gałąź `ticket/8.17-kafelek-bez-hosta-moonlight-pc-konczy-sie-warn-i-unexpected`, HEAD `fc0a346de332a91ac88261fd18a118af1e90bad8`. Kodu nie zmieniono.

**Powód.** Kryterium 1 każe kafelkowi bez hosta „od razu pokazać stan, który mówi, że aplikacja jest niedostępna w tej wersji, z powodem rozróżnialnym od awarii”. Takiego stanu nie ma:
- `EXPERIENCE.md` → State Patterns → „Kafelek — cykl życia”: tylko NotRunning, Starting, Foreground, Background, Stopping, Failed; Component Patterns → Tile i AppMenu opisują OK i menu tylko dla tych stanów.
- `DESIGN.md` → „Stany kafelka: chip + linia stanu” (jedyne źródło copy, EXPERIENCE → Voice and Tone, decyzja R6): Failed to `error` „Nie odpowiada” / „Coś się zacięło. Wciśnij OK”, czyli właśnie awaria. NotRunning nie ma chipa ani linii, więc nic nie mówi.
- AD-10: stany `NotRunning → Starting → Foreground ⇄ Background → Stopping → NotRunning` plus `Failed`; `AppLifecycleState` (`src/MediaStation.Core/Contracts/ShellSnapshot.cs:13-21`) i `AppSnapshot` nie niosą powodu. AD-14 „Wejście w `Failed`” (DW-175, do zbudowania w epic-deploy-resilience) robi z każdego wejścia w `Failed` wpis `warn`, więc droga „`Failed` z nowym powodem” przeczy kryterium 1 („bez `warn`”), gdy tylko DW-175 zostanie zbudowane.

Każda droga, która spełnia kryterium 1, wymaga nowego stanu albo nowego chipa i linii kafelka (oraz zachowania OK i AppMenu na nim), czyli stanu spoza EXPERIENCE i DESIGN. Notes wpisu (Decision 2026-11-15 (auto), Sofia) każą wtedy skończyć `blocked` z pytaniem dla Sally albo Winstona. Odrzucone, bo nie spełniają kryterium 1: zostawić `Failed` z nowym `ErrorCode` (chip dalej mówi „Nie odpowiada”); wrócić od razu do `NotRunning` (kafelek nic nie pokazuje); ukryć kafelek (Open question wpisu; poza EXPERIENCE i sprzeczne z kryterium 5, które wciska OK na kafelku).

**Pytania (Open).**
1. Sally: jak kafelek typu bez hosta (`moonlight` bez dev harnessu, `native`) pokazuje niedostępność: osobny stan czy wariant `Failed`; chip (ikona, tekst) i linia stanu; co robi OK na nim (nic, ponowna próba, AppMenu) i czy AppMenu ma na nim „Zamknij” i „Uruchom ponownie”; czy kafelek w ogóle jest na ekranie głównym przed epic-moonlight-native.
2. Winston: czy to nowa wartość `AppLifecycleState` (np. `Unavailable`) z przejściami w AD-10 i w kontrakcie snapshotu (AD-16, typy TS `web/shell`), czy powód w `Failed` w snapshocie; i czy wejście w ten stan jest wyjątkiem od AD-14 „Wejście w `Failed`” (DW-175).

**Co budowa zrobi po odpowiedziach (ustalone w tym planie, do ponownej budowy).**
- `src/MediaStation.App/Hosts/MissingHostPort.cs:36-62`: `Start` i `Stop` logują `warn startWithoutHost`/`stopWithoutHost` i wysyłają `CommandFailed{Unexpected}`. Nowa wartość `ErrorCode` (np. `HostMissing`, `src/MediaStation.Core/Contracts/Messages.cs:201-229`, AD-4; DW-36 to proponuje) i wpis `info` robi budowa sama według „Zmiany AD w budowie” (nowa wartość zamkniętej listy, wpis logu, wyjątek, który rozstrzyga kryterium 1 wpisu).
- `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs:271-279`: każdy `CommandFailed` daje `warn commandFailed`; dla nowego kodu bez `warn`.
- „Zamknij” 45 s: `Orchestrator.Stop.cs:21-70` (`OnStop` wysyła `StopApp` i `ScheduleTimeout(_stopTimers, …, _stoppingTimeout)`), a `Orchestrator.Failures.cs:18-28` (`OnCommandFailed`) celowo zostawia `Stopping` po nieudanym stopie do `ProcessExited` albo terminu (`Settings.StoppingTimeout` = 45, `src/MediaStation.Core/Config/Settings.cs:17`). Brak hosta to brak procesu, więc stop bez hosta może kończyć się od razu (`CommandCompleted` z adaptera albo nowy kod rozpoznany w `OnCommandFailed` → `OnStopped`), bez zmiany ścieżki prawdziwego hosta (kryterium 3).
- `src/MediaStation.App/Hosts/HostSelection.cs:32-37`: `moonlight` bez harnessu i `native` → `HostChoice.Missing`; dev harness bez zmian (Boundaries).
- Testy: `tests/MediaStation.Core.Tests/MissingHostPortTests.cs` (dziś asercje `Warn` i `Unexpected`), `OrchestratorLoopTests.cs:945-990` (mapa hostów z `MissingHostPort`, `startWithoutHost`), `HostSelectionTests.cs`; widok kafelka `web/shell/src/tileView.ts:52` (+ `tileView.test.ts`, `Tile.test.tsx`). `web/shell` to nie `web/page`, więc kontrola pauzy nie jest potrzebna.
- Plan ponownej budowy ma mieć `followup_review_recommended: true` (ścieżka zamknięcia, decyzja Build leada) oraz E2E: `check-osk-netflix.ps1` i `check-netflix-dpad.ps1` raz, kod 0 (kroki 1–17), i kryterium 5 bez działającego hosta `alder`, bez zmiany konfiguracji kafelka ALDER.
