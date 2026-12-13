---
title: 'Get-IdleVerdict: sprawdzenie bezczynności z sześciu sygnałów i konfig maszyny'
type: feature
ticket: '10'
created: '2026-12-13'
status: ready-for-dev
baseline_revision: 'bc16408b203c7b69123c96557f0e9fb3ec5f2215'
route: full
route_source: pinned
risk: high
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: []
deferred: []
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
- [ ] `tools/MediaStation.Checks.psm1` -- typ `IdleNative`, `Read-IdleMachineConfig`, `Get-IdleFacts`, `Get-IdleVerdict`, eksport, komentarze -- AD-21, Done when 2.
- [ ] `tools/live-run.config.json` -- klucz `machines` z sekcjami `ALDER` i `MEDIASTATION` (Design Notes); `extraArguments` i `schemaVersion` bez zmian -- config maszyny.
- [ ] `tools/check-checks-module.ps1` -- `$moved`, nagłówek, przypadki (nazwy wiążące, dev może dopisać więcej): `idle-verdict-<wiersz>` dla każdego wiersza tabeli w skrypcie: `all-idle`, `input-below-threshold-busy`, `input-at-threshold-idle`, `input-unreadable-busy`, `input-threshold-parameter`, `notification-5-idle`, `notification-6-idle`, `notification-2-busy`, `notification-3-busy`, `notification-4-busy`, `notification-7-busy`, `notification-1-locked`, `notification-unknown-busy`, `notification-unreadable-busy`, `xinput-no-pad-idle`, `xinput-same-packet-idle`, `xinput-packet-changed-busy`, `xinput-pad-connected-in-window-busy`, `xinput-slot-unreadable-busy`, `xinput-unreadable-busy`, `xinput-three-slots-busy`, `display-required-off-idle`, `display-required-on-busy`, `display-required-unreadable-busy`, `process-none-idle`, `process-listed-busy`, `process-unlisted-idle`, `process-unreadable-busy`, `process-stream-host-no-session-idle`, `process-stream-host-session-busy`, `process-stream-host-session-unreadable-busy`, `process-no-stream-host-session-unreadable-idle`, `process-config-busy`, `lock-free-idle`, `lock-dead-idle`, `lock-held-busy`, `lock-own-busy`, `lock-unreadable-busy`, `lock-skipped-between-items`, `no-config-busy`, `locked-beats-busy`, `reasons-order`, `fields`; oraz `idle-config-real-file`, `idle-config-rules`, `idle-facts-reader` -- verify (1), (2).
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- nowy wpis `### DW-NEW-6.10-1: Wykrycie sesji streamu po punktach UDP Sunshine bez pomiaru z aktywną sesją` (severity medium, owner `epic-zywy-bieg-raz-na-epike`, dowód: pomiar planu bez sesji; sprawdzić w pierwszym żywym biegu albo w odbiorze, że w czasie sesji Moonlight `sunshine` ma punkt UDP na 47998-48000, a po niej nie ma). Ten sam placeholder na początku `summary` pozycji w `deferred` planu -- ryzyko resztkowe.
- [ ] Mutacje m1-m8 z Verification (bez commitu, w tymczasowym worktree albo z cofnięciem; `git diff --stat -- tools` puste na końcu) -- verify (3).
- [ ] Bramka raz po wszystkich commitach (`tools/run-gates.ps1 -Ref 6.10`, w tle, limit ≥ 45 min) -- verify (4).
- [ ] Plan -- Implementation Notes: commity, liczba linii `CASE` przed i po, pomiar `display-required` z `idle-facts-reader` (wartości z ALDER), mutacje, logi, czerwone testy -- verify (1)-(4).

**Acceptance Criteria:**
- Given drzewo po zmianach, when `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i ta sama komenda w `powershell` 5.1, then exit 0, `CASE PASS` dla każdej nazwy z Tasks oraz dla `import`, `single-source`, `module-calls-exported`, `nodesktop-cases-in-branch`; `NODESKTOP excluded=8`; liczba linii `CASE` = baza z biegu na `bc16408b` + liczba nowych przypadków (6.9 zapisało 282).
- Given drzewo po zmianach, when `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` i w 5.1, then `SELFTEST PASS` (w tym `extra-arguments-real-config-row-for-preflight`): nowy klucz configu nie zmienia planu biegu.
- Given ALDER bez uprawnień administratora, when przypadek `idle-facts-reader`, then `DisplayRequired` jest `bool` (nie `$null`) i Implementation Notes zapisują jego wartość, `NotificationState` i `InputIdleS` (pomiar z opisu wpisu).
- Given mutacja m1-m8 z Verification, when moduł w pwsh 7, then exit 1 i czerwone dokładnie przypadki, które mówi ta mutacja.
- Given gałąź po zmianach, when `git diff --stat bc16408b -- tools/live-run.ps1 tools/live-run tools/run-gates.ps1 tools/run-all-check-selftests.ps1 tools/coverage-map.json tools/coverage-map.schema.md AGENTS.md _bmad/custom _bmad-output/initiative-mediastation-mvp/architecture-mediastation`, then puste; `git diff bc16408b -- tools/live-run.config.json` nie zmienia linii `schemaVersion` ani `extraArguments`.
- Given gałąź po zmianach, when bramka raz, then ostatnia linia `GATE PASS`, `DOTNET ... failed=0`, `MAP covered=<a> live-only=<b> gap=0` z `covered` ≥ 33.

## Implementation Notes

## Plan Change Log

## Review Triage Log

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

`Get-IdleFacts` zwraca: `InputIdleS` (`int`, sekundy), `NotificationState` (`int`), `XInput` (4 listy `int`, próbka co `-XInputIntervalMs` przez `-XInputWindowS`; `-1` dla `ERROR_DEVICE_NOT_CONNECTED` 1167, `$null` slotu dla innego kodu), `DisplayRequired` (`bool`), `Processes` (`string[]` z `Get-Process`), `StreamSession` (`bool`, `$null` bez hosta w configu), `LockState` (`string`). Każdy odczyt w osobnym `try`; błąd daje `$null` pola.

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

## Auto Run Result

Etap planu (bmad-build-auto, trasa `full`, `Halt after planning.`), ran on ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`), 2026-12-13, baza `bc16408b` (`git merge-base --is-ancestor`: exit 0). Status w front matter. Plan spełnia standard Ready for Development. Brak testów w tym etapie (plan nie zmienia kodu); pomiar odczytu `CallNtPowerInformation` i `SHQueryUserNotificationState` bez admina w Code Map. Decyzje (auto) w Design Notes.
