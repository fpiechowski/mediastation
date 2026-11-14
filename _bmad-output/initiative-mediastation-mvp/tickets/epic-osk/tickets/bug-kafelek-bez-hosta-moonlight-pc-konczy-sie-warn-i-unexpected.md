---
id: 17
type: bug
title: "Kafelek bez hosta (`moonlight-pc`) kończy się `warn` i `unexpected`, a „Zamknij” wisi 45 s w „Zamykanie”"
parent: epic-osk
covers: [R16, R6]
after: [13]
assignee: ""
refined: true
hitl: false
risk: medium
severity: P2
---

# Kafelek bez hosta (`moonlight-pc`) kończy się `warn` i `unexpected`, a „Zamknij” wisi 45 s w „Zamykanie”

## Description

Na odbiorze UM760 (S30) użytkownik wcisnął OK na kafelku PC (`moonlight-pc`, host `alder`): kafelek pokazał błąd, a „Zamknij” zostawił plakietkę „Zamykanie” na ok. 45 s. Host `alder` odpowiadał (S29), więc to nie środowisko. Produkt nie ma jeszcze hosta aplikacji typu `moonlight` (buduje go epic-moonlight-native; dziś dostaje go tylko dev harness), więc kafelek nie mógł wystartować; to jest zakres innej epiki. Błędem tej epiki jest to, jak produkt pokazuje ten przewidziany stan: jak awarię, z `warn` i `commandFailed unexpected` (DW-36), co zbiło asercje ciszy logu odbioru (S32, S33), i z „Zamykanie” wiszącym do limitu. Po zmianie kafelek bez hosta od razu mówi, że aplikacja jest niedostępna, „Zamknij” kończy się od razu, a log nie ma `warn` ani `commandFailed` z tej próby.

## Reproduction

Ran on UM760 (MEDIASTATION / F7BSI / EliteMini Series), build `1.0.0+4f2d5be`, odbiór 2026-11-14, `apps.json` z kafelkiem `moonlight-pc` (`type moonlight`, host `alder`), bez `MEDIASTATION_DEV_HARNESS`.

1. Ekran główny, OK na kafelku PC.
2. Po błędzie na kafelku: menu kafelka, „Zamknij”.

Log `mediastation-2026-11-14.jsonl`: 22:50:50.863Z `appStateChanged` `moonlight-pc` `notRunning→starting` (`LaunchApp`), `warn startWithoutHost`, `warn commandFailed errorCode=unexpected`, `starting→failed`; 22:50:54.463Z `failed→stopping` (`RestartApp`), `warn stopWithoutHost`, `commandFailed unexpected`; 22:51:39.468Z `stopping→failed` (`TimerElapsed`, ok. 45 s). Oczekiwane: nazwany stan „niedostępna” bez `warn`, „Zamknij” bez czekania.

## Cause Hypothesis

`HostSelection` daje typowi `moonlight` prawdziwy adapter tylko z dev harnessem, a każdemu innemu typowi bez hosta `MissingHostPort`. Ten adapter loguje `warn` i odpowiada `CommandFailed{ unexpected }`, bo w zamkniętej liście `ErrorCode` (AD-4) nie ma wartości na przewidziany brak hosta (DW-36). Orchestrator celowo zostawia aplikację w `Stopping` po nieudanym zatrzymaniu i zdejmuje ją dopiero po `stoppingTimeout` (45 s z ustawień), więc nieudane „zatrzymanie” aplikacji, której nigdy nie było, czeka cały limit.

## Acceptance Criteria

1. **Start bez hosta daje nazwany stan, nie awarię** (R16)
   **Given** kafelek typu, dla którego produkt nie ma hosta (`moonlight` bez harnessu, `native`)
   **When** użytkownik wciska OK na kafelku
   **Then** kafelek od razu pokazuje stan, który mówi, że aplikacja jest niedostępna w tej wersji, z powodem rozróżnialnym od awarii, a log ma jeden wpis z tym powodem na poziomie, który nie jest `warn` ani `error`, i żadnego `commandFailed unexpected`
2. **„Zamknij” i restart nie wiszą** (R16, R6)
   **Given** kafelek w stanie z kryterium 1
   **When** użytkownik wybiera „Zamknij” albo restart
   **Then** kafelek wraca do stanu spoczynku albo stanu z kryterium 1 w jednym kroku pętli, bez „Zamykanie” do `stoppingTimeout`
3. **Prawdziwa awaria bez zmian**
   **Given** host jest, a start albo zatrzymanie pada (`CommandFailed` z hosta)
   **When** to się dzieje
   **Then** stany, `warn` i limit `stoppingTimeout` są jak przed zmianą
4. **Testy pokrywają brak hosta**
   **Given** `dotnet test`
   **When** biegną testy z `MissingHostPort` dla `moonlight` i `native` oraz testy awarii prawdziwego hosta
   **Then** testy kryteriów 1 i 2 padają na dzisiejszym kodzie i przechodzą po zmianie, a testy kryterium 3 przechodzą bez zmian
5. **Żywo na bieżącej maszynie**
   **Given** produkt z kafelkiem `moonlight-pc`, bez dev harnessu
   **When** OK na kafelku, potem „Zamknij”
   **Then** log od znacznika nie ma `warn`, `error` ani `commandFailed`, a „Zamykanie” nie trwa dłużej niż krok pętli; zrzut kafelka w planie; nie wymaga działającego hosta `alder`
6. **Albo: zmiana niepotrzebna, z dowodem**
   **Given** reprodukcja
   **When** biegnie na obecnym kodzie
   **Then** kafelek zachowuje się jak w 1 i 2, z dowodem w Notes; wtedy 1–5 nie obowiązują

## Boundaries

- Must not change: dev harness (`MEDIASTATION_DEV_HARNESS=1`) i ścieżki BrowserHost.
- Must not change: Klawiatura nad `moonlight` i `native` według tabeli AD-8 (R8); otwiera OSK z celem `foreground`, gdy aplikacja działa.
- Must not change: prawdziwy host `moonlight` i weryfikacja Unicode nad klientem Moonlight należą do epic-moonlight-native (DW-247, DW-248).

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md, R16, R6, R8, Done when 6, 7, 10
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-4 (`ErrorCode`, `CommandFailed`), AD-14 (poziomy logu), Consistency Conventions („Zmiana AD w budowie”)
- ux — _bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md, State Patterns (stany kafelka)
- ledger — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-36, DW-247, DW-248, DW-266
- acceptance — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk-um760-acceptance.md, S29, S30, S32, S33
- logs — `%LOCALAPPDATA%\MediaStation\logs\mediastation-2026-11-14.jsonl` 22:50:50–22:51:39Z na UM760 (poza repo)

## Notes

- Decision (2026-11-15 (auto), Sofia): diagnoza „dlaczego Moonlight nie działał”: produkt nie ma hosta typu `moonlight` poza dev harnessem; to zakres epic-moonlight-native (DW-36 tam przypisany), nie środowisko i nie host `alder`. Ten wpis naprawia tylko to, jak produkt pokazuje brak hosta; Done when 6–7 w części `moonlight` zostaje z testów i E2E 8.7, a DW-247 i DW-248 przechodzą do epic-moonlight-native.
- Decision (2026-11-15 (auto), Sofia): sposób rozróżnienia (np. nowa wartość `ErrorCode`) wybiera budowa; nową wartość zamkniętej listy i wpis logu robi sama według „Zmiany AD w budowie” (nowa wartość zamkniętej listy, wpis logu). Gdy budowa uzna, że potrzeba zmiany reguły poziomów AD-14 albo stanu kafelka spoza EXPERIENCE, kończy się `blocked` z pytaniem dla Winstona albo Sally.
- Decision (2026-11-15 (auto), Sofia): ryzyko `medium`: zmiana dotyka ścieżki zatrzymania Orchestratora, wspólnej dla wszystkich aplikacji. Severity P2: kafelek bez hosta i tak nie działa, a obejściem jest nie wciskać go.
- Open question: czy kafelek typu bez hosta w ogóle powinien być na ekranie głównym przed epic-moonlight-native; rozstrzyga budowa w granicach EXPERIENCE, a wybór poza nią idzie do Sally.
- Note: Build lead scala ten wpis osobno od toru 18 → 15, bo oba mogą dotykać pętli Orchestratora (Notes epiki, 2026-11-15).
