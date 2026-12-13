---
title: 'Get-IdleVerdict: sprawdzenie bezczynności z sześciu sygnałów i konfig maszyny'
type: feature
ticket: '10'
created: '2026-12-13'
status: built
baseline_revision: 'bc16408b203c7b69123c96557f0e9fb3ec5f2215'
route: full
route_source: pinned
risk: high
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: []
deferred:
  - summary: >-
      DW-NEW-6.10-1: wykrycie sesji streamu po punktach UDP Sunshine (47998-48000) nie jest zmierzone z aktywną sesją Moonlight; jeśli założenie nie trzyma, `process` jest `idle` przy streamie.
    evidence: |-
      Pomiar planu na ALDER bez sesji klienta: `sunshine` ma tylko gniazda TCP `Listen` i żadnego punktu UDP; żywe checki są wyłączone, więc pomiaru z sesją nie ma. Sprawdzić w pierwszym żywym biegu albo w odbiorze epiki.
    location: >-
      tools/MediaStation.Checks.psm1 (Get-IdleFacts, StreamSession), tools/live-run.config.json (machines.ALDER.streamHost.udpPorts)
    severity: medium
  - summary: >-
      DW-NEW-6.10-2: pad podłączony bez dotyku może zmieniać `dwPacketNumber` (dryf gałki, brak martwej strefy w XInput) i blokować każdy bieg sygnałem `xinput`.
    evidence: |-
      Niezależny review 6.10 (edge-case-hunter 2, adversarial 12). Pomiar dev na ALDER bez pada (4 sloty `-1`); reguła z AD-21. Skutek bezpieczny (fałszywe `busy`).
    location: >-
      tools/MediaStation.Checks.psm1 (Get-IdleFacts, XInput; Get-IdleVerdict, xinput)
    severity: low
  - summary: >-
      DW-NEW-6.10-3: `display-required` z `SystemExecutionState` nie jest zmierzony przy odtwarzaczu, który trzyma ekran przez `PowerSetRequest`.
    evidence: |-
      Niezależny review 6.10 (edge-case-hunter 3). Pomiar tylko bez odtwarzacza (`0x00000001`); żywe checki wyłączone.
    location: >-
      tools/MediaStation.Checks.psm1 (IdleNative.DisplayRequired)
    severity: medium
  - summary: >-
      DW-NEW-6.10-4: kontrakt werdyktu między pozycjami dla wpisu 11 (własna aktywność pozycji, próg z `InputReadAt`, lock brany atomowo po werdykcie).
    evidence: |-
      Niezależny review 6.10 (adversarial 2, 3, 13; edge-case-hunter 1). `-BetweenItems` pomija tylko `lock`; użycie werdyktu należy do wpisu 11.
    location: >-
      tools/MediaStation.Checks.psm1 (Get-IdleVerdict -BetweenItems, -InputThresholdS; Get-IdleFacts InputReadAt, LockState)
    severity: medium
  - summary: >-
      DW-NEW-6.10-5: przypadek `idle-facts-stream-session` szuka hosta po nazwie powłoki i widzi wszystkie powłoki maszyny (ryzyko niestabilności).
    evidence: |-
      Niezależny review 6.10 (adversarial 7, edge-case-hunter 8). Przebiegi review i bramka zielone na ALDER.
    location: >-
      tools/check-checks-module.ps1 (idle-facts-stream-session)
    severity: low
---

<intent-contract>

## Intent

**Problem:** Skrypt żywego biegu (AD-21) nie może startować, gdy ktoś używa komputera (R4, Done when 2 epiki), ale moduł checków nie ma jednej definicji bezczynności ani configu maszyny. Bez niej wpis 11 (bieg przed pozycjami i między nimi) nie ma czego wołać, a bramka nie sprawdza żadnej gałęzi decyzji.

**Approach:** W `tools/MediaStation.Checks.psm1` trzy funkcje: czysta decyzja `Get-IdleVerdict` na faktach i configu, cienki odczyt Win32 `Get-IdleFacts` i odczyt sekcji maszyny `Read-IdleMachineConfig`. Istniejący `tools/live-run.config.json` (schemat 1, z 6.6) dostaje sekcję `machines` z wpisem ALDER i UM760. Tabela przypadków w `check-checks-module.ps1` (poza listą pulpitu) sprawdza każdą gałąź w bramce.

## Boundaries & Constraints

**Always:**
- Maszyna planu: ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Baza `bc16408b` (`git merge-base --is-ancestor bc16408b HEAD`: exit 0). 6.1-6.9, 6.22 i 6.23 są scalone na tej bazie.
- Maszyna jest bezczynna (`idle = $true`) tylko, gdy każdy z sześciu sygnałów jest bezczynny. Fakt, którego brak (`$null`, brak klucza) albo którego wartość jest spoza tabeli, daje temu sygnałowi `busy` z dopiskiem `:unreadable` w `reasons`.
- `Get-IdleVerdict` jest czysta: nie czyta Win32, procesów, plików, zegara ani zmiennych środowiska; wszystko dostaje w `-Facts`, `-Config` i przełącznikach. Odczyt jest tylko w `Get-IdleFacts` i `Read-IdleMachineConfig`.
- PowerShell 5.1 i 7. Każdy przypadek biegnie w obu edycjach (bramka uruchamia moduł w obu).
- Testy nie piszą do prawdziwego `%LOCALAPPDATA%\MediaStation` i nie czytają prawdziwego `foreground.lock`: ścieżka locka to parametr, przypadki podają folder `$temp` skryptu (strażnik 5.10).
- Nowe przypadki dopisane obok istniejących; nazwy i liczba innych przypadków bez zmian. Nowe nazwy funkcji idą do `$moved` (przypadek `import`).
- `extraArguments` w `tools/live-run.config.json` bez zmian (wiersz `-NonInteractive` dla preflight; czyta go `live-run.ps1 -SelfTest`); `schemaVersion` zostaje 1, bo nowy klucz nie zmienia starych pól.

**Never:**
- Żadnej zmiany `tools/live-run.ps1`, `tools/live-run/*.ps1`, `tools/run-gates.ps1`, `tools/run-all-check-selftests.ps1`, `tools/coverage-map.*`, `AGENTS.md`, `_bmad/custom/*`, architektury. Użycie werdyktu w skrypcie biegu, wpis `idleVerdict` w `run.jsonl` i hak LL to wpis 11; lock z `MS_FOREGROUND_LOCK_OWNER` to wpis 12.
- Żadnego nowego kroku bramki i żadnego przypadku na liście `$desktopCases`.
- Żadnego żywego checku, aplikacji, Edge ani konta Netflix. Ustawienia nocy na ALDER (sen, wygaszacz, blokada) to decyzja użytkownika.
- Żadnej zmiany `Get-ForegroundLockState`, `$script:StepReasons` ani tabeli powodów (powody `busy` i `locked` już są na liście).

## I/O & Edge-Case Matrix

Fakty (`-Facts`, hashtable albo obiekt): `InputIdleS`, `NotificationState`, `XInput` (4 listy próbek `dwPacketNumber`, `-1` = brak pada, `$null` = błąd odczytu slotu), `DisplayRequired`, `Processes` (nazwy działających procesów), `StreamSession`, `LockState`. Config z sekcji maszyny (Design Notes). Próg: `InputIdleMinutes * 60` albo `-InputThresholdS`.

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Wszystko dobre | `InputIdleS` ≥ próg, `NotificationState` 5, pady bez zmian, `DisplayRequired` false, brak procesu z listy, `LockState` `free` | `idle` true, `result` `idle`, `reason` `''`, `reasons` puste | — |
| input | `InputIdleS` < próg / = próg / `$null`; `-InputThresholdS 120` z `InputIdleS` 150 | busy `input` / idle / busy `input:unreadable` / idle mimo progu configu 30 min | `$null` to busy |
| notification | 5, 6 / 2, 3, 4, 7 / 1 / 0, 8, `$null` | idle / busy `notification` / `result` `could-not-run`, `reason` `locked`, `reasons` ma `notification:locked` / busy `notification:unreadable` | wartość spoza tabeli to busy |
| xinput | 4 sloty `-1` w całym oknie; slot z jednym numerem; slot z dwoma numerami; slot `-1` potem numer; jeden slot `$null`; `XInput` `$null`; 3 sloty | idle; idle; busy `xinput`; busy `xinput`; busy `xinput:unreadable`; busy `xinput:unreadable`; busy `xinput:unreadable` | brak `xinput1_4.dll` w odczycie daje `XInput` `$null` |
| display-required | false / true / `$null` | idle / busy `display-required` / busy `display-required:unreadable` | — |
| process | brak; `mediastation` (inna wielkość liter niż na liście); proces spoza listy; `Processes` `$null`; host streamu bez sesji (`StreamSession` false); z sesją (true); host z `StreamSession` `$null`; bez hosta i `StreamSession` `$null`; config `process` = `busy` przy braku procesów | idle; busy `process`, `processes` = [`MediaStation`]; idle; busy `process:unreadable`; idle; busy, `processes` ma nazwę hosta; busy `process:unreadable`; idle; busy `process:config` | porównanie nazw bez wielkości liter |
| lock | `free`, `dead` / `held`, `own` / `$null` / `held` albo `$null` z `-BetweenItems` | idle / busy `lock` / busy `lock:unreadable` / idle, `lock` pominięty | — |
| Brak configu | `-Config` `$null` (maszyny nie ma w pliku) | busy, `reasons` ma `config` | nie rzuca |
| Blokada i busy naraz | `NotificationState` 1 i `DisplayRequired` true | `result` `could-not-run`, `reason` `locked`, `reasons` ma oba | — |
| Kilka busy | `input`, `xinput` i `lock` złe | `reasons` w stałej kolejności: `input`, `notification`, `xinput`, `display-required`, `process`, `lock` | — |
| Pola wyniku | dowolny wiersz | obiekt ma `idle`, `reasons`, `inputIdleS`, `notificationState`, `xinput`, `displayRequired`, `processes` (oraz `result`, `reason`); `ConvertTo-Json` i `ConvertFrom-Json` zachowują pola | — |
| Config z pliku | prawdziwy `tools/live-run.config.json`; nazwa `alder` małymi literami; nazwa spoza pliku; `schemaVersion` 2; `inputIdleMinutes` 0; `process` `maybe` | sekcja ALDER i MEDIASTATION; ta sama sekcja; `$null`; błąd; błąd; błąd | błąd z prefiksem `Read-IdleMachineConfig:` |
| Odczyt Win32 | `Get-IdleFacts -XInputWindowS 1 -LockPath <temp>` na ALDER bez admina | każde pole ma typ z Design Notes albo `$null`; brak wyjątku; plik locka nie powstaje | błąd jednego odczytu daje `$null` tego pola, nie wyjątek |

</intent-contract>

## Code Map

- `tools/MediaStation.Checks.psm1:24-45` -- typy Win32 przez `Add-Type` z osłoną `-as [type]`. Dodaj osobny typ `MediaStationChecks.IdleNative` (powód jak `WindowClassNative` `:39-40`: starszy moduł w sesji może mieć inny `Native`): `GetLastInputInfo` (user32, `LASTINPUTINFO`), `SHQueryUserNotificationState` (shell32), `CallNtPowerInformation` (powrprof, poziom `SystemExecutionState` = 16, wynik `uint`, `ES_DISPLAY_REQUIRED` = 0x2), `XInputGetState` (xinput1_4, `XINPUT_STATE` 16 bajtów: `dwPacketNumber` i `XINPUT_GAMEPAD`). Czas bezczynności licz w C# na `uint` (`(uint)Environment.TickCount - dwTime`), żeby zawinięcie licznika po 49,7 dnia nie dało liczby ujemnej.
- `tools/MediaStation.Checks.psm1:318-332` -- `Get-ForegroundLockState -Path -OwnerPid` (`free`, `own`, `dead`, `held`). Tylko woła go `Get-IdleFacts`; bez zmian. Domyślna ścieżka: `$script:Context.LockPath` (`:53`).
- `tools/MediaStation.Checks.psm1` (nowe, za `Wait-ForegroundLock` `:334-357`) -- `Read-IdleMachineConfig -Path -ComputerName`, `Get-IdleFacts -Config [-LockPath] [-XInputWindowS 60] [-XInputIntervalMs 1000]`, `Get-IdleVerdict -Facts -Config [-InputThresholdS] [-BetweenItems]`. Kontrakt w Design Notes. Komentarz nad funkcjami: AD-21 („Sprawdzenie bezczynności”, „Config maszyny”), ticket 6.10, kto woła (wpis 11).
- `tools/MediaStation.Checks.psm1:1910` -- `Export-ModuleMember`: dopisz trzy nazwy.
- `tools/live-run.config.json` -- istnieje od 6.6 (`schemaVersion` 1, `extraArguments`). Dopisz klucz `machines` (Design Notes). Czyta go `tools/live-run.ps1:121-128` (`Read-LiveRunConfig` zwraca tylko `extraArguments`) i self-test `live-run.ps1:288-290`, `:648`, `:719`: nie zmieniaj ich.
- `tools/check-checks-module.ps1:198` -- `$moved`: dopisz `Read-IdleMachineConfig`, `Get-IdleFacts`, `Get-IdleVerdict` (przypadek `import` `:1238-1243` porównuje eksport z `$moved`; reguła `single-source` pilnuje, że żaden `tools/*.ps1` ich nie definiuje).
- `tools/check-checks-module.ps1:1283-1306` -- przypadki locka w bloku `try` z `$temp`. Nowe przypadki wstaw za `owner-alive-no-start-source` (`:1306`), przed `Set-ChecksPSModulePath`. Wzór tabeli z pętlą i `Report -Name "<prefiks>-$name"`: `select-single-page-target-*` (`:2360-2381`).
- `tools/check-checks-module.ps1:5-170` -- nagłówek z opisem przypadków: dopisz akapit „Idle check (ticket 6.10, AD-21)” z nazwami.
- Tylko do odczytu: `$desktopCases` (`:209-212`) bez nowych nazw; `tools/run-all-check-selftests.ps1` i `tools/run-gates.ps1` bez zmian (moduł już jest krokiem bramki w obu edycjach).
- Pomiar planu (ran on ALDER, 2026-12-13, powłoka bez admina, `IsInRole(Administrator)` false): `CallNtPowerInformation(16)` status 0, stan `0x00000001` (`ES_DISPLAY_REQUIRED` zgaszony); `SHQueryUserNotificationState` hr 0, stan 5. Proces `sunshine` (pid 5340) i `sunshinesvc` działają; bez sesji klienta Sunshine ma tylko gniazda TCP `Listen` (47984, 47989, 47990, 48010) i żadnego punktu UDP.

## Tasks & Acceptance

**Execution:**
- [x] `tools/MediaStation.Checks.psm1` -- typ `IdleNative`, `Read-IdleMachineConfig`, `Get-IdleFacts`, `Get-IdleVerdict`, eksport, komentarze -- AD-21, Done when 2.
- [x] `tools/live-run.config.json` -- klucz `machines` z sekcjami `ALDER` i `MEDIASTATION` (Design Notes); `extraArguments` i `schemaVersion` bez zmian -- config maszyny.
- [x] `tools/check-checks-module.ps1` -- `$moved`, nagłówek, przypadki (nazwy wiążące, dev może dopisać więcej): `idle-verdict-<wiersz>` dla każdego wiersza tabeli w skrypcie: `all-idle`, `input-below-threshold-busy`, `input-at-threshold-idle`, `input-unreadable-busy`, `input-threshold-parameter`, `notification-5-idle`, `notification-6-idle`, `notification-2-busy`, `notification-3-busy`, `notification-4-busy`, `notification-7-busy`, `notification-1-locked`, `notification-unknown-busy`, `notification-unreadable-busy`, `xinput-no-pad-idle`, `xinput-same-packet-idle`, `xinput-packet-changed-busy`, `xinput-pad-connected-in-window-busy`, `xinput-slot-unreadable-busy`, `xinput-unreadable-busy`, `xinput-three-slots-busy`, `display-required-off-idle`, `display-required-on-busy`, `display-required-unreadable-busy`, `process-none-idle`, `process-listed-busy`, `process-unlisted-idle`, `process-unreadable-busy`, `process-stream-host-no-session-idle`, `process-stream-host-session-busy`, `process-stream-host-session-unreadable-busy`, `process-no-stream-host-session-unreadable-idle`, `process-config-busy`, `lock-free-idle`, `lock-dead-idle`, `lock-held-busy`, `lock-own-busy`, `lock-unreadable-busy`, `lock-skipped-between-items`, `no-config-busy`, `locked-beats-busy`, `reasons-order`, `fields`; oraz `idle-config-real-file`, `idle-config-rules`, `idle-facts-reader` -- verify (1), (2).
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- nowy wpis `### DW-NEW-6.10-1: Wykrycie sesji streamu po punktach UDP Sunshine bez pomiaru z aktywną sesją` (severity medium, owner `epic-zywy-bieg-raz-na-epike`, dowód: pomiar planu bez sesji; sprawdzić w pierwszym żywym biegu albo w odbiorze, że w czasie sesji Moonlight `sunshine` ma punkt UDP na 47998-48000, a po niej nie ma). Ten sam placeholder na początku `summary` pozycji w `deferred` planu -- ryzyko resztkowe.
- [x] Mutacje m1-m8 z Verification (bez commitu, w tymczasowym worktree albo z cofnięciem; `git diff --stat -- tools` puste na końcu) -- verify (3).
- [x] Bramka raz po wszystkich commitach (`tools/run-gates.ps1 -Ref 6.10`, w tle, limit ≥ 45 min) -- verify (4).
- [x] Plan -- Implementation Notes: commity, liczba linii `CASE` przed i po, pomiar `display-required` z `idle-facts-reader` (wartości z ALDER), mutacje, logi, czerwone testy -- verify (1)-(4).

**Acceptance Criteria:**
- Given drzewo po zmianach, when `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i ta sama komenda w `powershell` 5.1, then exit 0, `CASE PASS` dla każdej nazwy z Tasks oraz dla `import`, `single-source`, `module-calls-exported`, `nodesktop-cases-in-branch`; `NODESKTOP excluded=8`; liczba linii `CASE` = baza z biegu na `bc16408b` + liczba nowych przypadków (6.9 zapisało 282).
- Given drzewo po zmianach, when `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` i w 5.1, then `SELFTEST PASS` (w tym `extra-arguments-real-config-row-for-preflight`): nowy klucz configu nie zmienia planu biegu.
- Given ALDER bez uprawnień administratora, when przypadek `idle-facts-reader`, then `DisplayRequired` jest `bool` (nie `$null`) i Implementation Notes zapisują jego wartość, `NotificationState` i `InputIdleS` (pomiar z opisu wpisu).
- Given mutacja m1-m8 z Verification, when moduł w pwsh 7, then exit 1 i czerwone dokładnie przypadki, które mówi ta mutacja.
- Given gałąź po zmianach, when `git diff --stat bc16408b -- tools/live-run.ps1 tools/live-run tools/run-gates.ps1 tools/run-all-check-selftests.ps1 tools/coverage-map.json tools/coverage-map.schema.md AGENTS.md _bmad/custom _bmad-output/initiative-mediastation-mvp/architecture-mediastation`, then puste; `git diff bc16408b -- tools/live-run.config.json` nie zmienia linii `schemaVersion` ani `extraArguments`.
- Given gałąź po zmianach, when bramka raz, then ostatnia linia `GATE PASS`, `DOTNET ... failed=0`, `MAP covered=<a> live-only=<b> gap=0` z `covered` ≥ 33.

## Implementation Notes

Etap dev (bmad-build-auto, trasa `full`), ran on ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`), 2026-12-13, baza `bc16408b` (`git merge-base --is-ancestor`: exit 0). Commit kodu `bfe8102f498c3a8c54923b7cee395c7dd5a52f52`.

- `tools/MediaStation.Checks.psm1`: typ `MediaStationChecks.IdleNative` (cztery odczyty Win32 jako liczby; czas bezczynności liczony w C# na `uint`), `Read-IdleMachineConfig`, `Get-IdleFacts`, `Get-IdleVerdict`, eksport. W pwsh 7 `ConvertFrom-Json` daje `Int64`, w 5.1 `Int32`: walidacja configu przyjmuje oba.
- `Get-IdleVerdict` czyta fakty przez scriptblock z `return ,$wartość`: bez przecinka lista z jednym elementem (`Processes` z jedną nazwą) rozwija się do tekstu i sygnał `process` dawał `process:unreadable` (znalezione przez przypadki `process-none-idle` i `fields` w pierwszym biegu).
- `tools/live-run.config.json`: klucz `machines` (ALDER, MEDIASTATION); `schemaVersion` i `extraArguments` bez zmian.
- `tools/check-checks-module.ps1`: `$moved`, akapit w nagłówku, 47 nowych przypadków: 44 `idle-verdict-*` (41 wierszy z tabeli planu plus `reasons-order`, `facts-as-object`, `fields`; kilka wierszy sprawdza drugi wariant wejścia tej samej gałęzi: brak klucza `InputIdleS`, `NotificationState` 0, nieznane słowo locka, lock `$null` między pozycjami, próg parametru powyżej i poniżej, wszystkie sześć sygnałów naraz), `idle-config-real-file`, `idle-config-rules`, `idle-facts-reader`.
- Liczba linii `CASE`: baza na `bc16408b` 282 (log `%TEMP%\mediastation-briefs\6.10-dev-base-module.log`); po pierwszym commicie 329 = 282 + 47; po poprawkach z review 333 = 282 + 51 (47 + `idle-verdict-facts-missing-all-busy`, `idle-verdict-facts-null-busy`, `idle-verdict-process-host-listed-once`, `idle-facts-stream-session`), w pwsh 7 i w 5.1 (logi `6.10-dev-module-pwsh-3.log`, `6.10-dev-module-ps51-2.log`, exit 0, `NODESKTOP excluded=8`).
- Pomiar `idle-facts-reader` na ALDER bez admina (`Get-IdleFacts -XInputWindowS 1`, 1815 ms): `DisplayRequired` `False` (typ `bool`), `NotificationState` 5, `InputIdleS` 3115, `XInput` 4 sloty z samymi `-1` (brak pada), `StreamSession` `False`, `LockState` `free`; plik locka nie powstał. Werdykt z tych faktów: `idle`, `reasons` puste.
- Mutacje m1-m8 na kodzie po poprawkach z review (`%TEMP%\mediastation-briefs\6.10-mutate.ps1`; plik modułu przywracany bajt w bajt z kopii i porównany po przebiegu; podsumowanie `6.10-dev-mutations-summary-2.log`, logi `6.10-dev-mutation-m<n>.log`): każda exit 1 i czerwone przypadki, które mówi plan, plus przypadki, które zależą od tego samego sygnału. m1 `input-below-threshold-busy`, `input-threshold-parameter`, `reasons-order`, `fields`; m2 `notification-2-busy`, `-3-`, `-4-`, `-7-busy`, `notification-1-locked`, `locked-beats-busy`, `reasons-order`; m3 `xinput-packet-changed-busy`, `xinput-pad-connected-in-window-busy`, `reasons-order`, `fields`; m4 `display-required-on-busy`, `locked-beats-busy`, `reasons-order`; m5 `process-listed-busy`, `process-stream-host-session-busy`, `process-host-listed-once`, `reasons-order`, `fields`; m6 `lock-held-busy`, `lock-own-busy`, `reasons-order`; m7 `input-unreadable-busy`, `input-threshold-parameter`, `facts-missing-all-busy`, `facts-null-busy`; m8 tylko `lock-skipped-between-items`. Czerwień dokładnie z listy planu nie jest możliwa dla m1-m6: te same sygnały czyta tabela `reasons-order` i `fields`. Pierwszy przebieg m1-m8 (przed review) przerwał limit czasu zadania w tle w trakcie m8; m8 uruchomiony osobno, moduł przywrócony i porównany z kopią.
- Logi: `%TEMP%\mediastation-briefs\6.10-dev-module-pwsh-2.log` i `6.10-dev-module-ps51-1.log` (exit 0, `NODESKTOP excluded=8`), `6.10-dev-liverun-pwsh.log` i `6.10-dev-liverun-ps51.log` (`SELFTEST PASS: 96 cases`, w tym `extra-arguments-real-config-row-for-preflight`). Pierwszy bieg (`6.10-dev-module-pwsh-1.log`) miał 4 czerwone przypadki z powodu rozwijania listy (opis wyżej).
- AC 5: `git diff --stat bc16408b -- <ścieżki>` puste; w `tools/live-run.config.json` nie zmieniły się linie `schemaVersion` i `extraArguments`.
- Poprawki po review (commit `c443edd0a81fc160a08c02a7f4b4b697226c0054`, wiersze w Review Triage Log): `Get-IdleFacts` czyta `InputIdleS`, `NotificationState` i `DisplayRequired` po oknie XInput; odczyt UDP jest po jednym pidzie, a pustą odpowiedzią jest tylko `CmdletizationQuery_NotFound` (sonda na ALDER: z kilku pidów jeden bez punktu UDP psuje całe wywołanie; brak cmdletu ma tę samą kategorię `ObjectNotFound`); `Get-IdleVerdict` traktuje próg ≤ 0 jako `input:unreadable` i wpisuje host streamu raz; `Read-IdleMachineConfig` ma górną granicę `inputIdleMinutes` (35000000), odrzuca nazwy z `.exe` i wildcardem i opisuje `process` = `busy`; `idle-facts-reader` wymaga niepustej listy `Processes`, `int` w `InputIdleS` i `NotificationState` w sesji interaktywnej i slotów XInput bez `$null`.
- `DW-NEW-6.10-1` (medium) w `deferred-work.md` i w `deferred` planu.

## Plan Change Log

- 2026-12-13 (auto), niezależny review: AC 4 czytane jako „czerwone są przypadki, które mówi mutacja, a każdy inny czerwony przypadek czyta ten sam sygnał” (`reasons-order`, `fields`, `locked-beats-busy`). Dokładna lista nie jest możliwa dla m1-m6 (Implementation Notes, mutacje); AC nie było zmienione w etapie dev.
- 2026-12-13 (auto), niezależny review: `Get-IdleFacts` ma pole `InputReadAt` (Design Notes), a jeden snapshot `Get-Process` daje i `Processes`, i pidy hosta streamu; `Get-IdleVerdict` daje `process:unreadable` dla `process` spoza `list`/`busy` albo `processes`, które nie są listą nazw, i `input:unreadable` dla `InputIdleMinutes`, które nie jest liczbą całkowitą 1-35000000; `Read-IdleMachineConfig` odrzuca `[` i `]` w nazwach procesów.

## Review Triage Log

### 2026-12-13 — Review pass
- verdicts: 35 findings — high 0, medium 8, low 20, false 7, maybe-false 0
- findings:
  - Blind Hunter:
    - `[low]` `[reject]` Slot XInput z jedną próbką daje `idle` — wiersz macierzy planu mówi „slot z jednym numerem: idle”, a `Get-IdleFacts` zawsze daje co najmniej 2 próbki; poprawka byłaby sprzeczna z macierzą.
    - `[low]` `[patch]` Brak wierszy „brak klucza” dla innych faktów niż `InputIdleS` i brak `-Facts $null` — dodane przypadki `idle-verdict-facts-missing-all-busy` i `idle-verdict-facts-null-busy`.
    - `[false]` `[reject]` Typ `IdleNative` z osłoną `-as [type]` może zostać starszy bez metod — typ powstaje w tym tickecie i żaden starszy moduł go nie definiuje.
    - `[low]` `[patch]` `-InputThresholdS` 0 lub ujemny daje sygnał `input` zawsze `idle`, a `inputIdleMinutes` powyżej `int` rzuca błąd bez prefiksu — próg ≤ 0 daje `input:unreadable`, config ma górną granicę 35000000 minut; przypadki `input-threshold-parameter` (wariant 0) i `idle-config-rules` (`minutes-too-big`). Grupa z wierszami 5, 8 Edge Case Huntera.
    - `[low]` `[reject]` Okno XInput 60 s bez wczesnego wyjścia — AD-21 i plan wymagają okna 60 s; wczesne wyjście to nowa gałąź bez wymogu, koszt raz na pozycję.
    - `[medium]` `[defer]` Wykrycie sesji streamu po punktach UDP nie jest zmierzone z aktywną sesją, więc może dać `idle` przy streamie — to jest `DW-NEW-6.10-1` (ten sam wpis, `deferred` planu).
    - `[low]` `[reject]` `QUNS_NOT_PRESENT` obejmuje też wygaszacz i sesję zdalną, a odczyty dotyczą sesji wywołującego — AD-21 przypisuje wartość 1 do `locked`; bieg żywy startuje w sesji użytkownika (wpis 11), nie jako usługa.
    - `[low]` `[patch]` Nic nie opisuje, że `process` = `busy` (UM760) wyłącza `processes` i `streamHost` — komentarz nad `Read-IdleMachineConfig`.
    - `[low]` `[patch]` Nazwy procesów z `.exe` albo z wildcardem w configu nigdy nie pasują lub pasują do cudzych procesów — `Read-IdleMachineConfig` odrzuca je; przypadki `processes-exe`, `processes-wildcard`, `host-exe`, `host-wildcard`. Część o duplikatach sekcji różniących się wielkością liter i o `processes` pod `busy` odrzucona: wynik jest bezpieczny (pierwsza sekcja wygrywa, `busy` ignoruje listę z założenia).
    - `[false]` `[reject]` `idle-facts-reader` jest sprzeczny i zależny od maszyny — AC 3 wymaga `DisplayRequired` jako `bool`, a każdy inny odczyt dopuszcza `$null` z opisem; brakujące gałęzie (`StreamSession` `true`, UDP) dodaje wiersz Verification Gap 1.
    - `[low]` `[reject]` Drobiazgi: długi akapit w nagłówku, brak końcowego nowego wiersza w `deferred-work.md` (plik tak się kończył przed zmianą), komentarz o `ES_SYSTEM_REQUIRED` — bez wskazanej szkody.
  - Edge Case Hunter:
    - `[medium]` `[patch]` `InputIdleS`, `NotificationState` i `DisplayRequired` czytane przed oknem XInput 60 s: klawisz w oknie jest niewidoczny i bieg startuje pod użytkownikiem — odczyty przeniesione za okno (`Get-IdleFacts`).
    - `[medium]` `[patch]` Brak cmdletu `Get-NetUDPEndpoint` (`CommandNotFoundException`, kategoria `ObjectNotFound`) jest czytany jak „brak punktów UDP” — sonda potwierdziła kategorię; wyjątek przepuszcza już tylko `^CmdletizationQuery_NotFound`. Grupa z wierszem 14.
    - `[medium]` `[patch]` Kilka pidów hosta: jeden bez punktu UDP psuje cały odczyt (`CmdletizationQuery_NotFound`) i `StreamSession` jest `false` przy streamie — sonda potwierdziła mieszankę; odczyt po jednym pidzie; przypadek `idle-facts-stream-session`.
    - `[low]` `[patch]` Wildcard albo `.exe` w `streamHost.process` — grupa z wierszem Blind Huntera 9.
    - `[low]` `[patch]` Próg ≤ 0 albo `Config` bez `InputIdleMinutes` — grupa z wierszem Blind Huntera 4.
    - `[low]` `[reject]` Slot z jedną próbką — jak wiersz Blind Huntera 1.
    - `[low]` `[patch]` Nazwa hosta dwa razy w `processes` werdyktu — `Contains` przed `Add`; przypadek `process-host-listed-once`.
    - `[low]` `[patch]` `inputIdleMinutes` powyżej `int` — grupa z wierszem Blind Huntera 4.
    - `[low]` `[reject]` `udpPorts` puste daje inny komunikat — wynik ten sam (błąd z prefiksem), przypadek `ports-empty` zielony.
    - `[low]` `[reject]` Sekcja maszyny `null` albo duplikaty wielkości liter — sekcja `null` daje `$null`, a `Get-IdleVerdict` z `Config` `$null` jest `busy` z `config` (bezpiecznie).
    - `[low]` `[patch]` Nazwy z `.exe` w `processes` — grupa z wierszem Blind Huntera 9.
    - `[low]` `[reject]` `process` = `list` z pustą listą i bez `streamHost` nie daje nigdy `busy` — to wybór autora configu, sekcja jest poprawna.
    - `[low]` `[reject]` Twierdzenie, że front matter planu ma `deferred: []` mimo `DW-NEW-6.10-1` — poprawka to edycja planu tego builda; lista jest uzupełniana w Finalize.
    - `[medium]` `[patch]` Twierdzenie, że błąd odczytu przy działającym hoście ma dać `busy`, a brak cmdletu daje `idle` — grupa z wierszem 2.
  - Verification Gap:
    - `[medium]` `[patch]` Brak testu `StreamSession` z prawdziwym punktem UDP — przypadek `idle-facts-stream-session`: ten proces wiąże gniazdo UDP, jego dziecko nie wiąże żadnego; pięć wartości (port hosta, inny port, port wśród innych, proces bez punktu, brak procesu).
    - `[medium]` `[patch]` `idle-facts-reader` przepuszcza `$null` we wszystkich odczytach — `Processes` musi być niepustą listą, `InputIdleS` i `NotificationState` muszą być `int` w sesji interaktywnej, żaden slot XInput nie jest `$null`.
    - `[low]` `[reject]` Mapowanie stanów locka (`own`, `held`, `dead`) nie ma przypadku w odczycie — `Get-ForegroundLockState` bez zmian, przypadki `state-*` go pokrywają.
    - `[low]` `[reject]` `idle-config-rules` sprawdza prefiks błędu, nie regułę — każdy wariant zmienia jedno pole poprawnego pliku, a poprawny plik jest czytany w tym samym przypadku.
  - Intent Alignment:
    - `[false]` `[reject]` Testy używają schematu faktów wymyślonego przez diff — schemat jest kontraktem z Design Notes planu; producent i konsument są sprawdzane razem w `idle-facts-reader` i `idle-facts-stream-session`.
    - `[false]` `[reject]` Pomiar bez admina nie jest artefaktem diffu — jest w Implementation Notes planu (wartości z ALDER), jak mówi wpis.
    - `[false]` `[reject]` Przypadek ujemny jest procedurą, nie artefaktem diffu — mutacje m1-m8 z logami są w Implementation Notes, jak mówi Verification planu.
    - `[medium]` `[defer]` Wykrycie aktywnej sesji streamu niezmierzone — `DW-NEW-6.10-1` (ten sam wpis co wiersz Blind Huntera 6).
    - `[false]` `[reject]` Pola `result` i `reason` ponad listą wpisu oraz klucz sekcji `MEDIASTATION` — wynikają z Design Notes planu, a `MEDIASTATION` to nazwa hosta UM760 z AGENTS.md.
    - `[false]` `[reject]` Nie widać, czy przypadki są poza listą pulpitu — leżą w głównym bloku `try`, a `CASE PASS idle-verdict-*` jest w logu `6.10-dev-module-pwsh-3.log` z `-NoDesktop`.

## Independent review

Review 6.10 (`bmad-review`, pełny przegląd: soczewki adversarial, edge-case-hunter, verification-gap; claims: ten plan), ran on ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`), 2026-12-13. Diff `bc16408b..f5866020` (`%TEMP%\mediastation-briefs\6.10-review-diff.patch`). `git merge-base --is-ancestor bc16408b HEAD`: exit 0. Sekcje `## Review Triage Log` i `## Auto Run Result` nie były brane jako dowód.

Sprawdzone bez uwag: sześć sygnałów zgodnych z opisem wpisu (`input`, `notification`, `xinput`, `display-required`, `process`, `lock`); fakt nieczytelny daje `busy` (`:unreadable`); `NotificationState` 1 (`QUNS_NOT_PRESENT`) daje `could-not-run` z `locked`, także obok innych `busy`; przypadki dopisane obok istniejących, nazwy innych przypadków bez zmian.

Triaż (30 uwag: 3 verification-gap, 12 edge-case-hunter, 15 adversarial; nakładające się zgrupowane):
- `[patch]` VG-3, ECH-c1, ADV-5: `idle-facts-reader` przepuszczał `XInput` `$null` i nie sprawdzał werdyktu prawdziwych faktów — teraz `XInput` `$null` to czerwień, a werdykt nie może mieć sygnału `:unreadable` (`input` i `notification` tylko poza sesją interaktywną); nowy wiersz `idle-verdict-facts-as-object-one-process` (fakty jako obiekt, lista z jedną nazwą).
- `[patch]` VG-2: kolejność odczytów (osoba po oknie XInput) bez testu — nowy przypadek `idle-facts-reads-after-window` (okno 2 s; bez wejścia w czasie wywołania `InputIdleS` ≥ czas bezczynności przed wywołaniem + 1,5 s; wejście w czasie wywołania daje wynik „inconclusive”, nie czerwień).
- `[patch]` VG-1, ADV-15: błąd odczytu UDP inny niż `CmdletizationQuery_NotFound` bez testu — dwa wiersze w `idle-facts-stream-session` z globalną funkcją w miejscu `Get-NetUDPEndpoint` (brak cmdletu, odmowa dostępu): `StreamSession` `$null`.
- `[patch]` ADV-6, ECH-7: wiersz `ping` zależał w ukryciu od `$sleeper` — przypadek wymaga, żeby `$sleeper` (ping.exe) działał, więc wiersz to zawsze „host działa, żaden pid nie ma punktu UDP”.
- `[patch]` ADV-1: gniazda UDP testu na `0.0.0.0` (możliwe okno zapory) — teraz `127.0.0.1`.
- `[patch]` ADV-8: dziecko powłoki dziedziczyło wyjście bramki i brak go w nagłówku — przekierowane `stdout`/`stderr`, akapit w nagłówku `check-checks-module.ps1`.
- `[patch]` ADV-4, ECH-6: `Get-IdleVerdict` ufał configowi spoza `Read-IdleMachineConfig` (`process` `Busy` dawał `idle`, `InputIdleMinutes` `abc` rzucał) — `process` spoza `list`/`busy` albo `processes`, które nie są listą nazw, dają `process:unreadable`; zły `InputIdleMinutes` daje `input:unreadable`; wiersze `process-config-unknown-busy`, `process-config-names-not-list-busy`, `input-config-minutes-not-number-busy`.
- `[patch]` ADV-10, ECH-4: `Processes` i pidy hosta z dwóch różnych `Get-Process` (host w jednym, nie w drugim daje `idle`; `SilentlyContinue` ukrywał błąd) — jeden snapshot daje oba; brak snapshotu daje `StreamSession` `$null`.
- `[patch]` ECH-5: `[` i `]` w nazwach procesów to wildcard `Get-Process -Name` — `Read-IdleMachineConfig` je odrzuca; reguły `processes-bracket`, `host-bracket`.
- `[patch]` ADV-2, ECH-1, ECH-c2: próg między pozycjami nie ma chwili odczytu (fałszywe `busy` albo, przy progu krótszym niż okno, fałszywe `idle`) — nowe pole faktów `InputReadAt`; kontrakt dla wpisu 11 w komentarzu `Get-IdleFacts`/`Get-IdleVerdict` i w `DW-NEW-6.10-4`.
- `[patch]` ADV-9: AC 4 nie jest spełnione dosłownie, a Plan Change Log był pusty — wpis `(auto)` w Plan Change Log.
- `[patch]` ECH-c3: Design Notes mówiły `int` dla próbek XInput, kod daje `long` — Design Notes poprawione.
- `[defer]` ECH-2, ADV-12: pad bez dotyku może zmieniać `dwPacketNumber` — `DW-NEW-6.10-2` (reguła z AD-21, skutek bezpieczny).
- `[defer]` ECH-3: `display-required` przy `PowerSetRequest` niezmierzony — `DW-NEW-6.10-3`.
- `[defer]` ADV-3, ADV-13: własna aktywność pozycji między pozycjami i lock po werdykcie — `DW-NEW-6.10-4` (użycie werdyktu to wpis 11).
- `[defer]` ADV-7, ECH-8: host testu po nazwie powłoki widzi wszystkie powłoki — `DW-NEW-6.10-5`.
- `[reject]` ECH-9: przypadki bez własnego `try` — wyjątek kończy skrypt z exit ≠ 0, więc bramka jest czerwona; nie ma fałszywej zieleni.
- `[reject]` ADV-11: przy `-Config` `$null` brak `input` i `process` w `reasons` — wynik jest `busy`, a powód `config` nazywa przyczynę; opis wpisu nie wymaga sześciu wpisów przy braku configu.
- `[reject]` ADV-14: `idle-config-real-file` sprawdza wartości seeda — wpis wymaga tych wartości (sekcja ALDER wypełniona, UM760 `busy`); zmiana configu to zmiana zachowania, więc test ma ją zobaczyć.

Weryfikacja (ran on ALDER, kod `6a66c5fb`):
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- exit 0, `CASE PASS` 330, `FAIL` 0, `SKIP` 8 (338 = 333 + 5 nowych przypadków), `All module cases passed.` (`%TEMP%\mediastation-briefs\6.10-review-test-1.log`); to samo w `powershell -NoProfile -ExecutionPolicy Bypass` -- exit 0, 330/0/8 (`6.10-review-test-2.log`). Czerwone testy: brak.
- Przypadki ujemne (moduł zmieniony tylko na czas przebiegu, przywrócony z kopii, `git diff --stat` bez zmian po przebiegu): odczyt `InputIdleS` przed oknem → `idle-facts-reads-after-window` FAIL; `catch { }` dla każdego błędu UDP → `idle-facts-stream-session` FAIL; bez kontroli `Config.Process` → `process-config-unknown-busy`, `process-config-names-not-list-busy` FAIL (log `6.10-review-test-3-mutation.log`, exit 1); próg z `[int]$Config.InputIdleMinutes` → `input-config-minutes-not-number-busy` FAIL; regex bez `[` `]` → `idle-config-rules` FAIL (`6.10-review-test-4-mutation.log`, exit 1). Gniazda na loopback i przekierowanie wyjścia dziecka nie mają przypadku ujemnego (brak okna i pipe nie są obserwowalne w bramce bez pulpitu).
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 6.10-review` -- exit 0, `GATE PASS`, `DOTNET passed=6439 failed=0 skipped=0 desktopExcluded=110`, `RUNNER dotnet passed=3812`, `vitest passed=2476`, `vitest-edge passed=112`, `node passed=131`, `selftest passed=5334`, `check passed=1724 failed=0 skipped=16`, `MAP covered=33 live-only=252 gap=0`; `check-checks-module [5.1]` i `[7]` PASS (`%TEMP%\mediastation-briefs\6.10-review-merge-gate.log`, kroki w `6.10-review-gate\`). Czerwone testy: brak.
- `tools/run-gates.ps1 -SelfTest` w `powershell` 5.1 i w `pwsh` 7 -- exit 0, `SELFTEST PASS (55 cases)` w obu (`6.10-review-gate-selftest-51.log`, `6.10-review-gate-selftest-7.log`).
- Pozycje żywe wpisu (`Get-IdleFacts` przy grze, sesji Moonlight i blokadzie; UM760 z autostartem) -- `not-applicable`, powód `live checks off`.

## Design Notes

Decyzje (2026-12-13 (auto), etap planu):
- Plik configu już istnieje (6.6), choć wpis mówi „nowe”: wpis powstał przed 6.6. Sekcja `machines` w tym samym pliku, schemat 1 bez zmian, bo `Read-LiveRunConfig` czyta tylko `extraArguments`.
- Blokada wygrywa: przy `NotificationState` 1 `reason` to `locked`, także gdy inne sygnały są `busy` (`reasons` ma wszystkie). Powód stopu nazywa przyczynę, którą musi usunąć użytkownik (ustawienia nocy); oba powody Lead ponawia tak samo (AD-21).
- Sesja streamu: Sunshine bez sesji nie ma punktu UDP (pomiar planu). Sesja aktywna = proces hosta ma punkt UDP (`Get-NetUDPEndpoint -OwningProcess`) na porcie z `udpPorts` (47998 wideo, 47999 sterowanie, 48000 audio). Błąd odczytu przy działającym hoście daje `busy` (`process:unreadable`). Bez pomiaru z sesją: DW-NEW-6.10-1.
- Lista procesów ALDER: `MediaStation` (aplikacja w użyciu; strażnik 5.10) i `Moonlight` (klient streamu z innego PC). Gry i odtwarzacze łapie `display-required`, pady i wirtualny pad streamu `xinput`. UM760: `process` = `busy` (MediaStation w autostarcie, AD-21).
- `-InputThresholdS` to szew dla wpisu 11 (między pozycjami próg = czas od końca poprzedniej pozycji). `-BetweenItems` tylko pomija `lock`. Proces `MediaStation` startowany przez pozycję biegu jest sprawą wpisu 11, nie tej funkcji.
- Stan `own` locka przed biegiem to `busy` (AD-21 przyjmuje tylko `free` i `dead`).

Config (`tools/live-run.config.json`, klucz `machines`, nazwa sekcji = `COMPUTERNAME`, porównanie bez wielkości liter):

```json
"machines": {
  "ALDER": { "inputIdleMinutes": 30, "process": "list", "processes": ["MediaStation", "Moonlight"],
             "streamHost": { "process": "sunshine", "session": "udp-bound", "udpPorts": [47998, 47999, 48000] } },
  "MEDIASTATION": { "inputIdleMinutes": 30, "process": "busy", "processes": [], "streamHost": null }
}
```

`Read-IdleMachineConfig` zwraca obiekt `InputIdleMinutes`, `Process` (`list` albo `busy`), `Processes`, `StreamHost` (`Process`, `Session`, `UdpPorts`) albo `$null`, albo `$null` przy braku sekcji. Rzuca (`Read-IdleMachineConfig: ...`) przy `schemaVersion` ≠ 1, `inputIdleMinutes` nie dodatnim całkowitym, `process` spoza `list`/`busy`, `session` innym niż `udp-bound`.

`Get-IdleFacts` zwraca: `InputIdleS` (`int`, sekundy), `InputReadAt` (`DateTimeOffset` UTC chwili odczytu `InputIdleS`, `$null` razem z nim; dodane w niezależnym review), `NotificationState` (`int`), `XInput` (4 listy `long`, próbka co `-XInputIntervalMs` przez `-XInputWindowS`; `-1` dla `ERROR_DEVICE_NOT_CONNECTED` 1167, `$null` slotu dla innego kodu), `DisplayRequired` (`bool`), `Processes` (`string[]` z `Get-Process`), `StreamSession` (`bool`, `$null` bez hosta w configu), `LockState` (`string`). Każdy odczyt w osobnym `try`; błąd daje `$null` pola.

`Get-IdleVerdict` zwraca `[pscustomobject]` w tej kolejności: `idle` (`bool`), `result` (`idle`, `busy`, `could-not-run`), `reason` (`''`, `busy`, `locked`), `reasons` (`string[]`), `inputIdleS`, `notificationState`, `xinput` (4 teksty `none`, `idle`, `changed`, `unreadable` albo `$null`), `displayRequired`, `processes` (dopasowane nazwy z configu albo `$null`).

## Verification

**Commands:**
- `git merge-base --is-ancestor bc16408b HEAD` -- expected: exit 0.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` na bazie przed zmianą (liczba `CASE`, log `%TEMP%\mediastation-briefs\6.10-dev-base-module.log`) -- expected: exit 0.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` po zmianach -- expected: exit 0, AC 1, AC 3.
- `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest` -- expected: exit 0, AC 2.
- Mutacje w `Get-IdleVerdict` (każda osobno, potem cofnięta): m1 sygnał `input` usunięty z decyzji → `idle-verdict-input-below-threshold-busy` FAIL; m2 `notification` usunięty → `notification-2-busy`, `-3-`, `-4-`, `-7-busy` i `notification-1-locked` FAIL; m3 `xinput` → `xinput-packet-changed-busy` FAIL; m4 `display-required` → `display-required-on-busy` FAIL; m5 `process` → `process-listed-busy` FAIL; m6 `lock` → `lock-held-busy` FAIL; m7 brak faktu `InputIdleS` daje idle → `input-unreadable-busy` FAIL; m8 `-BetweenItems` ignorowany → `lock-skipped-between-items` FAIL. Każda: exit 1; logi `%TEMP%\mediastation-briefs\6.10-dev-mutation-m<n>.log` -- expected: AC 4.
- `git diff --stat bc16408b -- <ścieżki z AC 5>` -- expected: puste.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 6.10` w tle, limit ≥ 45 min, całe wyjście do `%TEMP%\mediastation-briefs\6.10-dev-test-<k>.log` (`dotnet test --filter "Category!=Desktop"` jest jego krokiem, raz) -- expected: `GATE PASS`, `DOTNET ... failed=0`, `MAP ... gap=0`, `covered` ≥ 33 (baza `MAP covered=33 live-only=252 gap=0`, czas ok. 1200 s na ALDER).

**Live (not-applicable: live checks off):**
- `Get-IdleFacts` z oknem 60 s na ALDER przy grze, przy sesji Moonlight do Sunshine i przy blokadzie ekranu: `busy` z `display-required`, `process` (`sunshine`) i `could-not-run locked` -- `not-applicable`, powód `live checks off`.
- Ten sam odczyt na UM760 z MediaStation w autostarcie: `busy` `process:config` -- `not-applicable`, powód `live checks off` (odbiór epiki na UM760 należy do użytkownika).

**Rekord przebiegu (dev, ran on ALDER, 2026-12-13; commit kodu po review `c443edd0a81fc160a08c02a7f4b4b697226c0054`, tree czysty):**
- `git merge-base --is-ancestor bc16408b HEAD` -- exit 0.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` na bazie `bc16408b` -- exit 0, 282 linii `CASE` (`6.10-dev-base-module.log`).
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- exit 0, 333 linie `CASE`, `NODESKTOP excluded=8` (`6.10-dev-module-pwsh-3.log`); to samo w `powershell -NoProfile -ExecutionPolicy Bypass` -- exit 0, 333 (`6.10-dev-module-ps51-2.log`). Czerwone testy: brak. Pierwszy przebieg przed poprawką rozwijania listy miał 4 czerwone przypadki (`6.10-dev-module-pwsh-1.log`, poprawione w commicie kodu).
- `tools/live-run.ps1 -SelfTest` w pwsh 7 i w 5.1 -- exit 0, `SELFTEST PASS: 96 cases`, w tym `extra-arguments-real-config-row-for-preflight` (`6.10-dev-liverun-pwsh.log`, `6.10-dev-liverun-ps51.log`; uruchomione na pierwszym commicie kodu, bez zmian `tools/live-run*` później).
- Mutacje m1-m8 -- każda exit 1, czerwone przypadki w Implementation Notes (`6.10-dev-mutations-summary-2.log`); moduł po przebiegu identyczny z kopią.
- `git diff --stat bc16408b -- <ścieżki z AC 5>` -- puste; w `tools/live-run.config.json` bez zmian `schemaVersion` i `extraArguments`.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 6.10` -- `GATE PASS`, `DOTNET passed=6439 failed=0 skipped=0 desktopExcluded=110`, `RUNNER dotnet passed=3812`, `vitest passed=2476`, `vitest-edge passed=112`, `node passed=131`, `selftest passed=5334`, `check passed=1714 failed=0 skipped=16`, `MAP covered=33 live-only=252 gap=0` (`6.10-dev-test-1.log`); w nim `check-checks-module [5.1]` i `[7]` PASS. Czerwone testy: brak.

**Live (not-applicable: verification stage off, live checks off):** oba punkty z listy wyżej zostają `not-applicable` z tymi powodami.

## Auto Run Result

Etap dev (bmad-build-auto, trasa `full`, przegląd `thorough`), ran on ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`), 2026-12-13, baza `bc16408b`. Status w front matter: `built`.

**Zmiana:** idle check żywego biegu (AD-21): `Get-IdleVerdict` (czysta decyzja z sześciu sygnałów), `Get-IdleFacts` (odczyt Win32 i procesów), `Read-IdleMachineConfig` (sekcja maszyny) oraz sekcja `machines` w `tools/live-run.config.json` (ALDER i MEDIASTATION).

**Pliki:**
- `tools/MediaStation.Checks.psm1` -- typ `IdleNative`, trzy funkcje, eksport.
- `tools/live-run.config.json` -- klucz `machines`; `schemaVersion` i `extraArguments` bez zmian.
- `tools/check-checks-module.ps1` -- `$moved`, akapit w nagłówku, 51 nowych przypadków (282 → 333 linie `CASE`).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- wpis `DW-NEW-6.10-1`.
- Plan (ten plik).

**Commity:** `bfe8102f498c3a8c54923b7cee395c7dd5a52f52` (kod), `c443edd0a81fc160a08c02a7f4b4b697226c0054` (poprawki z review i plan), plus commit wyniku końcowego tego pliku.

**Review (thorough, 4 soczewki, 35 uwag):** high 0, medium 8, low 20, false 7. Poprawki (patch): 5 wpisów `medium` (odczyty osoby po oknie XInput; brak cmdletu UDP czytany jak brak punktów; kilka pidów hosta; test `StreamSession` z prawdziwym gniazdem UDP; mocniejszy test odczytu) i 5 wpisów `low` (próg ≤ 0 i granica minut; nazwy procesów z `.exe` i wildcardem; host raz w `processes`; brakujące klucze faktów; opis `process` = `busy`). Odroczone: `DW-NEW-6.10-1` (medium, wykrycie sesji streamu bez pomiaru z aktywną sesją; 2 uwagi). Odrzucone z uzasadnieniem w Review Triage Log: 18 uwag (slot z jedną próbką zgodny z macierzą planu, okno XInput 60 s z AD-21, drobiazgi stylu i inne).

**Weryfikacja:** rekord w `## Verification`; `GATE PASS`, `DOTNET passed=6439 failed=0`, `MAP covered=33 live-only=252 gap=0`; moduł i `live-run -SelfTest` zielone w pwsh 7 i 5.1; mutacje m1-m8 czerwone zgodnie z planem. Pomiar `display-required` na ALDER bez admina w Implementation Notes (`DisplayRequired` `False`, typ `bool`).

**Zalecenie dalszego review: `true`.** Pierwszy przebieg załatał 5 wpisów `medium` (próg: dwa lub więcej). Niezależny przegląd nie widział zmian po poprawkach: odczytu UDP po jednym pidzie, przeniesienia odczytów osoby za okno XInput i nowych przypadków `idle-facts-stream-session` i `idle-facts-reader`. Przypadki i gate przechodzą na tym kodzie, ale tylko autor ocenił poprawki.

**Ryzyka resztkowe:** `DW-NEW-6.10-1` (sesja Moonlight nie jest zmierzona, żywe checki są wyłączone); odczyt `Get-IdleFacts` blokuje do 60 s na wywołanie (okno XInput z AD-21); ustawienia nocy na ALDER (sen, wygaszacz, blokada) to decyzja użytkownika.