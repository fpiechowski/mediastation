---
epic: epic-deploy-resilience
date: 2026-11-27
verdict: accepted-with-open-items
criteria: declared
headless: true
---

# Retrospektywa: epic-deploy-resilience

Stan: zakończone (Phase 1, 2, 4, 5; Phase 3 pominięta w trybie bez nadzoru). Ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series).

## Podsumowanie epiki

- **Epika:** `epic-deploy-resilience` (CAP-12), folder `_bmad-output/initiative-mediastation-mvp/tickets/epic-deploy-resilience/`. Retro bez nadzoru (`-H`), uruchomione przez Orchestratora (sesja `d4114587`), krok 3 workflow. Ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series).
- **Wpisy:** 21 (11.1–11.21), wszystkie `status = done`, `state = done` (`tickets.py status`). `pending_tickets` jest puste. Żaden wpis nie stoi na `built`. Wszystkie `hitl = false`.
- **Kolejność budowy** (z `status`): 11.1, 11.2, 11.3, 11.4, 11.7, 11.5, 11.6, 11.8, 11.9, 11.10, 11.11, 11.12, 11.13, 11.14, 11.15, 11.16, 11.17, 11.18, 11.20, 11.21, 11.19.
- **Zakres diffu epiki:** `5e33d7c..b014768` (baseline planu 11.1 do HEAD z briefu): 182 commity, 23 merge'e (zmierzone 21 na głównej linii), 375 plików, +47 006 / −6 276. Podział: `src/` +8 686 / −1 431 (131 plików), `tests/` +15 073 / −385 (136), `tools/` +11 612 / −997 (46). Kod kontroli w `tools/` jest większy niż kod produktu.
- **Zakresy planów** (baseline do następnego baseline'u, ostatni do HEAD, wywnioskowany): 11.1 `5e33d7c..14218eb`, 11.2 `14218eb..1e6dc17`, 11.3 `1e6dc17..c459a97`, 11.4 `c459a97..7f78cda`, 11.7 `7f78cda..3c3b73d`, 11.5 `3c3b73d..e55e271`, 11.6 `e55e271..93221f0`, 11.8 `93221f0..036b804`, 11.9 `036b804..0758d54`, 11.10 `0758d54..f0b4f08`, 11.11 `f0b4f08..12d3f7e`, 11.12 `12d3f7e..237364b`, 11.13 `237364b..4e2e26c`, 11.14 `4e2e26c..71a1853`, 11.15 `71a1853..eab8af6`, 11.16 `eab8af6..8af0c8d`, 11.17 `8af0c8d..96335e3`, 11.18 `96335e3..41d4730`, 11.20 `41d4730..1c3bfaa`, 11.21 `1c3bfaa..f18daa6`, 11.19 `f18daa6..HEAD`. Baseline'y 11.17/11.18/11.20 to commity Build leada w rejestrze (`96335e3`, `41d4730`, `1c3bfaa`), więc te zakresy zawierają po jednym commicie spoza ticketu. Merge SHA każdego wpisu: handoff Build leada (sesja `0f57a176`).
- **Dowody dostępne:** plik epiki, `tickets.toml`, 21 planów (Verification, `## E2E checks`, Review Triage Log), `git_evidence.py` dla całego zakresu, `build-metrics.jsonl` (21 rekordów), handoff Build leada (`get_session_result`, sesja `0f57a176`), `deferred-work.md` (DW-321…DW-361), poprzednie retro (`epic-moonlight-native-retrospective.md`).
- **Dowody niedostępne albo zawężone:**
  - Logi sesji stage'ów (Plan, Dev, E2E) nie były czytane. Lekcje procesu opierają się na planach, commitach, metrykach i handoffie Build leada, nie na transkryptach.
  - Plany czytały trzy subagenty (po 7 planów) i oddały wyciąg ze źródłami `P11.x:<linia>`. Ustalenia, na których opiera się działanie, sprawdziłem w commitach albo w kodzie.
  - `bmad-review` biegł tylko na linii wydania (11.10–11.14, `0758d54..71a1853`, `src/`, `tools/install.ps1`, `tools/package.ps1`, `release.yml`). Pozostałe granice wpisów sprawdził tylko odczyt planów, bez lens kodu.
  - Wykres zależności (architecture delta) nie był liczony narzędziem. Widok zawężony do listy nowych modułów `Supervise/` i `Update/`.

Skróty źródeł: `P11.x:<n>` to linia planu wpisu 11.x; `E:<n>` to linia pliku epiki; `DW-<n>` to wpis `deferred-work.md`; `BL` to handoff Build leada (sesja `0f57a176`).

## Ustalenia

Każde ustalenie ma dwie dyspozycje: co zrobić z tym przypadkiem (fix now / defer / accept) i co zapobiega następnemu.

### A. Widoki zbiorcze

**A1. Kontrole na żywo urosły do rozmiaru, którego nie widzi żaden ticket.** (defer; zapobieganie: L-A)
- `tools/check-supervise.ps1` ma 2614 linii. Powstał w tej epice (11.2) i rósł w 11.4, 11.5, 11.11, 11.12, 11.19 (`git_evidence`: +2883 / −269).
- Inne duże kontrole tej epiki: `check-browserhost-adopt.ps1` 1513 linii, `check-audio-tiles.ps1` 1509, `check-update.ps1` 1246, `check-smoke.ps1` 989. Moduł `MediaStation.Checks.psm1` ma 1595 linii (+948 w epice).
- W epice `tools/` dostało +11 612 linii, `tests/` +15 073, a `src/` +8 686. Kod sprawdzający jest prawie trzy razy większy niż kod produktu.
- Krok 9 (bieg L) `check-supervise.ps1` jest od 11.5 niestabilny (DW-323), a w E2E 11.19 padł 4 z 4 razy na HEAD i na bazie (`P11.19:259`). Pliku tej wielkości nikt nie przegląda w całości.
- Dyspozycja: podział `check-supervise.ps1` na pliki kroków jak `check-netflix-dpad/` (wzór DW-352 dla `check-moonlight-host.ps1`). Proponowany nowy wpis DW, właściciel: Sofia przy następnym sweepie.

**A2. Pliki produktu: duże, ale spójne.** (accept)
- `SupervisorRun.cs` 615 linii, `ProcessAppHost.cs` 610 (nowa wspólna baza hostów z 11.20), `Updater.cs` 594. Każdy ma jedną odpowiedzialność. Orchestrator zostaje w plikach częściowych (największy `Orchestrator.cs` 462 linie; nowy `Orchestrator.Update.cs` 150).
- Nowe moduły Core: `Supervise/` (13 plików) i App `Update/` (4 pliki). Kierunek zależności jest zgodny z AD-3: Core bez `System.IO.Path` (`P11.19:59`). Wykresu zależności nie liczono narzędziem (zawężenie).

**A3. Duplikacja: sweep 11.19 i 11.21 usunął większość kopii, część zostaje.** (defer)
- 11.21: 23 kopie sześciu funkcji kontroli przeniesione do modułu (`P11.21:197`). 11.19: `VersionFolder.NormalizeRoot` zamiast 4 kopii, `AtomicFile.WriteAllText` zamiast 3, 26 definicji funkcji kontroli usuniętych (`P11.19:114-134`).
- Zostają: `Get-ShellHandle` ×9, `Get-Foreground` ×12, `Get-FileDigest` (DW-361); cztery kopie `Invoke-SelfTest` w kontrolach `browserhost` (`P11.18:114`); `Test-TcpPort` obok `Test-TcpPortListening` (różne funkcje, decyzja `P11.21:137`, accept).
- Lekcja L2 poprzedniego retro wylądowała: sweep objął `tools/` wprost (`P11.19:25`, `:36`).

**A4. Plany po wielu sesjach mają uszkodzoną strukturę.** (accept; zapobieganie: L-G)
- `P11.5:142-157`: zdanie Dev #2 jest przerwane, a w środek wklejony jest cały blok Dev #3.
- `P11.16:204-206`: w treści planu są znaczniki `</content></invoke>` z wywołania narzędzia.
- `P11.17:109`: trzecie kryterium akceptacji jest przerwane sekcją `## Implementation Notes`.
- Sekcja Tasks ma `[ ]` przy `status: done` w 11.3, 11.4, 11.6, 11.15, 11.16, 11.17.

**A5. Rekoncyliacja z Done when epiki.**

| Done when | Dowód na UM760 | Co zostaje do zbiorczego odbioru |
|---|---|---|
| 1. `install.ps1`, zadanie at logon, powrót po restarcie Windows | `check-install.ps1` PASS w E2E 11.1, 11.2, 11.11, 11.12, 11.19 i w tym retro (patrz Weryfikacja). Zadanie uruchamiane przez `Start-ScheduledTask` (`P11.1:203`). | Prawdziwy restart Windows i logowanie. |
| 2. Zabicie dziecka → restart z backoffem → Home z adopcją | `check-supervise.ps1 -Netflix` PASS w E2E 11.2 #2, 11.4 #2, 11.5 #2, 11.11 #2, 11.12. Adopcja Netflixa tylko na kopii profilu (`P11.2:300`). Krok 9 (bieg L) czerwony 4/4 w 11.19 (DW-323). | Prawdziwe konto Netflix, prawdziwy Moonlight po restarcie dziecka. Zielona kontrola (RM2). |
| 3. Hotfix drivera bez reinstalacji | `check-hotfix-driver.ps1` PASS w E2E 11.9 #2 (`P11.9:242-246`). Restart przez `keybd_event`. | Fizyczny pilot, prawdziwy Netflix po hotfixie. |
| 4. `--smoke`: kody `CdpUnavailable`, `PortInUse`, `ProfileInUse`, porażka przy różnicy `Browser.getVersion` | `check-smoke.ps1 -Publish` PASS w E2E 11.8 #2 i #3: kody 13, 14, 12 na prawdziwym exe (`P11.8:323-398`). `browserVersionMismatch` tylko w testach (`P11.8:371`). | Brak nowych pozycji. |
| 5. Tag `v<semver>` → GitHub Release z dwoma assetami, exe raportuje wersję | `check-release-package.ps1` PASS lokalnie, `--version` daje wersję z paczki (`P11.10:205-222`). Workflow nigdy nie biegł na GitHubie (`P11.10:199`). Nic nie wypchnięto (`origin/master` = `f1713d3`, BL). | Push mastera i tagu testowego: decyzja użytkownika. |
| 6. N+1 nad N → Home z adopcją Netflixa; zepsuta N+2 → sama wraca do N+1 | `check-supervise.ps1` biegi H, H2 (Netflix na kopii profilu) i X (rollback po 3 startach) PASS w 11.11 #2 i 11.12 (`P11.12:265-282`). Na stand-inie i zadaniu testowym. | Prawdziwa instalacja i zadanie `MediaStation`, prawdziwy Netflix i Moonlight po handoffie i po rollbacku. DW-328, DW-356, DW-357. |
| 7. Przycisk przy nowszym release, jedno OK → nowa wersja; brak przycisku bez release; zła suma → błąd bez podmiany | `check-update.ps1` PASS w E2E 11.13 #2/#3, 11.14, 11.19 i w tym retro. Stand-in `releases/latest` na loopbacku. GitHub zwraca 404 (repo bez release'u). | Prawdziwy release i fizyczny pilot. |

Rozbieżności specyfikacji, przyjęte jako odchylenia (accept, zapisane, żeby kolejne retro ich nie zgłaszały):
- `verify` 11.10 mówi `tools/package-release.ps1`, zbudowano `tools/package.ps1` (`P11.10:34`).
- `verify` 11.2 mówi stand-in `notepad.exe`, zbudowano `tools/sdl-app-standin` (`P11.2:205`).
- `verify` 11.6 mówi port 1, zbudowano 49151, bo Chromium blokuje port 1 (`P11.6:121`).
- `verify` 11.5: Back w oknie czekania na `hello` daje `info backTimeout` z `reason: adoptionPending`, nie brak wpisu (`P11.5:213`).
- 11.17: krok 4.7e kontroli OSK jest `KNOWN RED (DW-339)`; DW-339 ma właściciela `epic-netflix-player` (decyzja Orchestratora, `a35fc54`).

### B. Przegląd kodu: linia wydania (11.10–11.14)

`bmad-review` (lensy adversarial, edge-case-hunter, verification-gap) na `git diff 0758d54 71a1853 -- src/ tools/install.ps1 tools/package.ps1 .github/workflows/release.yml` (4949 linii, bez zawężenia), z wagą na granicach wpisów. Linie według HEAD `b014768`. R1, R2 i R6 sprawdziłem ponownie w kodzie; pozostałe są raportem przeglądu.

| Id | Waga | Granica | Ustalenie | Źródło | Dyspozycja |
|---|---|---|---|---|---|
| R1 | medium | 11.11 ↔ 11.12 ↔ 11.13 | W okresie próbnym każdy koniec bez gotowości to nieudany start, także kod 0, 3 i 6. Błąd configu (np. zły `update.repo`) blokuje gotowość. Ręczne N+1 przy błędnym configu daje więc rollback i trwały wpis w `rejected-versions.json`; nic go nie usuwa, więc Updater nigdy więcej nie zaoferuje N+1. | `SupervisorRun.cs:194-200`, `ShellBridge.cs:194`, `SupervisorRun.cs:493` (jedyny zapis listy) | defer: nowy DW, właściciel architecture (AD-17); pozycja w odbiorze 5 |
| R2 | medium | 11.11 ↔ 11.12 | Nowa wersja, która kończy się kodem 10 przed `RunAsync` (np. nieczytelny `install.json`), nie pisze logu. Stary supervisor zwrócił już 0, zadanie wskazuje nową wersję, a okres próbny istnieje tylko w nowym procesie. Brak rollbacku i brak supervisora. | `CompositionRoot.cs:93-99`, `SupervisorRun.cs:189-191` | rozszerza DW-357; remediacja warunkowa RW1 |
| R3 | low | 11.12 | Nieudany rollback (`noExe`, `taskRepointFailed`, `startFailed`) zostawia bieżącą wersję na liście odrzuconych. | `SupervisorRun.cs:454`, `:467`, `:473`; luka testu `SupervisorRunProbationTests.cs:329-352` | defer: nowy DW |
| R4 | low | 11.12 ↔ 11.13 | Jeden zły wpis listy odrzuconych: Updater nie oferuje nic (`rejectedUnreadable`), a następny rollback nadpisuje listę jednym wpisem i gubi wcześniejsze. | `SupervisorRun.cs:401-427`, `Updater.cs:256-282`, `UpdateOffer.cs:54-57` | defer: nowy DW |
| R5 | low | 11.12 ↔ 11.13/11.14 | Katalog wersji rozpakowany przez Updater po odrzuconym `ApplyUpdate` (DW-332) zostaje. Sprzątanie po następnej aktualizacji może usunąć sprawdzoną wersję, a zostawić tę, która nigdy nie biegła. | `VersionCleanup.cs:43-55`, `SupervisorRun.cs:364` | defer: nowy DW |
| R6 | low | 11.13 ↔ 11.14 | OK na przycisku w trakcie dobowego sprawdzenia (do 30 s) daje `CommandFailed busy` i stan „Nie udało się pobrać…”. Może złamać „jedno OK” z Done when 7 w tym oknie. Brak testu. | `Updater.cs:112-115` (`TryBegin` wspólne dla check i download), `Orchestrator.Update.cs:60-63` | defer: nowy DW; uwaga w odbiorze 6 |
| R7 | low | 11.11 | `--apply-version` może zgłosić sukces, gdy watcher startującego dziecka usunie plik żądania jako przestarzały. | `ApplyVersionRequestWatcher.cs:45-50`, `ApplyVersionMode.cs:87-100` | rozszerza DW-327 |
| R8 | low | 11.10 ↔ 11.13 | Workflow wydania nie uruchamia testów Updatera i handoffu (są w `App.Tests`, używają tylko plików tymczasowych i fake'ów). Powód „App tests need a desktop” pochodzi sprzed tego kodu. | `release.yml:48-50`, `ReleaseWorkflowTests.cs:114` | defer: nowy DW (filtr testów App bez pulpitu w workflow) |
| R9 | low | 11.13 ↔ 11.11 | Zainstalowany exe uruchomiony ręcznie (bez supervisora) pobiera i rozpakowuje paczkę, a `ApplyUpdate` odpowiada `notSupervised`. Rozpakowany katalog zostaje (zasila R5). | `UpdateGate.cs:18-31`, `UpdaterSetup.cs:18` | rozszerza DW-332 |
| R10 | low | 11.12 | `Kill()`, który rzuca dla żywego dziecka, zostawia `await exitTask` bez limitu: supervisor wisi bez restartu i rollbacku. | `SupervisorRun.cs:287-298` | defer: nowy DW |
| R11 | low, pytanie projektowe | 11.13 ↔ 11.14 | `UpdateStaged` od razu wysyła `ApplyUpdate`. Pobranie trwa do 15 min; jeśli użytkownik w tym czasie włączy Netflix, shell restartuje się w trakcie odtwarzania (adopcja ratuje aplikację). | `Orchestrator.Update.cs:107-116` | defer: Sally i Winston (EXPERIENCE.md); uwaga w odbiorze 6 |

Znane wpisy potwierdzone kodem: DW-328 (okres próbny tylko w argv i pamięci, `SupervisorHandoff.cs:73`), DW-325 (`SupervisorBackoff.Next(childWasReady)` zeruje licznik), DW-356, DW-357, DW-358 (`SupervisorHandoffPlatform.cs:76-81`, `ScheduledTaskAction.cs:53-60`). DW-329 jest szerszy niż konto właściciela: `release.yml:10-11` daje `contents: write` każdemu krokowi, także `npm ci`, a checkout zostawia poświadczenia i akcje są przypięte tylko tagiem major.

Nie sprawdzono: `web/shell`, kontrole `tools/check-*.ps1` w głębi, zachowanie GitHub `releases/latest` przy nowszym tagu starszej linii. Inne granice epiki (11.1–11.9, 11.15–11.21) nie miały przeglądu kodu w tym retro: tylko odczyt planów i ich przeglądów (11.16, 11.17, 11.18 miały niezależny przegląd w budowie).

### C. Lekcje procesu

**L-A. Nowa kontrola na żywo przechodzi swoje testy, a pierwszy żywy bieg pada albo nic nie sprawdza.** (fix now jako zmiana procesu; najdroższy wzorzec epiki)

Pierwszy bieg E2E padł w 13 z 21 wpisów. W 12 z nich przyczyna była w kontroli albo w teście, nie w produkcie:

| Wpis | Co padło na żywo | Założenie kontroli, którego `-SelfTest` nie sprawdził | Źródło |
|---|---|---|---|
| 11.2 | krok 8 szukał `appWindowAttached`, host przeglądarki loguje `appAdopted` | kształt wpisu innego hosta | `P11.2:300`, `fd38f30` |
| 11.2, 11.4 | asercja „bez okna dialogowego” w biegach W i L sprawdzała pusto | PowerShell przekazuje `$null` do `FindWindowExW` jako `""` | `P11.4:153`, `24c1d56` |
| 11.3 | tony nie startowały | kopia apphosta bez `.dll` i `.runtimeconfig.json` | `P11.3:282`, `bc0361d` |
| 11.5 | wolna strona `http` odrzucona przez manifest (tylko `https`) | walidacja produktu poza zasięgiem samotestu; decyzja Winstona `7fa7929` | `P11.5:350-360` |
| 11.6 | port 1 (`ERR_UNSAFE_PORT`), potem `chrome-error://` niewidoczne w `location.href` | zachowanie Chromium | `P11.6:303`, `:327`, `77ec2c2` |
| 11.7 | F6: ukryte okno popupu Notatnika brane za dialog | wyścig ukryty od 10.10, ujawniony innym czasem | `P11.7:116-121`, `776a8e8` |
| 11.8 | domyślny `-CdpPort 9243` poza zakresem 9220–9239 | walidacja configu produktu | `P11.8:344`, `6ac0a1c` |
| 11.9 | `Test-TcpPortListening` nie był eksportowany z modułu | `-SelfTest` nie wchodzi w preflight | `P11.9:225-232`, `1f0da68` |
| 11.11 | reguła „nowy supervisor nie jest dzieckiem starego” | WMI zachowuje `ParentProcessId` po końcu rodzica | `P11.11:289`, `af27aa7` |
| 11.13 | kontrola przerywała bieg 0,2 s po starcie; potem wyścig pierwszego snapshotu | nowy data root nie ma jeszcze logu; szybki stand-in | `P11.13:395-410`, `7e8c311` |
| 11.17 | seria „Usuń” (produkt, DW-339) oraz martwe filtry `close -eq $true` | `close` jest tekstem (`"done"`); dev triage błędnie odrzucił uwagę | `P11.17:289`, `:369`, `099c44a` |
| 11.20 | tytuł okna Notatnika bez nazwy pliku | tytuł Notatnika w Windows 11 | `P11.20:285`, `2cc366d` |

Wyjątek po stronie produktu: 11.4 (`snapshotPublished` nielogowany dla snapshotu wysłanego na `ready`, `P11.4:152`). Kontrole pustego dowodu złapał dopiero przegląd: 11.5 (`trust-snapshot-shape`, `P11.5:253`), 11.14 (sonda `hidden` na pustej stronie, `P11.14:153`), 11.17 (runner liczył `FAIL` przy kodzie 0 jako zielone, `P11.17:374`), 11.18 (testy pominięte przy zablokowanej sesji z exit 0, `P11.18:262`; DW-347).

Wspólna przyczyna: `-SelfTest` ocenia funkcje punktacji na fixture'ach, które napisał ten sam autor z tego samego modelu świata. Założenia o środowisku (Chromium, WMI, przekazywanie argumentów do Win32, eksport modułu, zakres walidacji configu, moment powstania logu, tytuł okna) pierwszy raz spotykają rzeczywistość w E2E. Dev 11.4 i 11.7 uruchomiły kontrolę na żywo przed E2E i znalazły błąd same (`P11.4:266`, `P11.7:275`). Brief etapu dev tego nie wymaga (`fp-orchestrator/references/ticket.md`, tabela Stages).

Koszt (`build-metrics.jsonl`): 36 biegów E2E i 33 sesje dev na 21 wpisów, czyli 15 dodatkowych E2E i 12 dodatkowych dev. Wpisy z jednym E2E kosztowały średnio 12,4 USD API-equiv., wpisy z powtórką 23,3 USD (sumy `total.cost_usd` z rekordów; korelacja, bo powtórki mają też trudniejsze wpisy).

Proponowana zmiana (Action items P1–P3).

**L-B. Testy niestabilne: dwa z trzech „flaky” były prawdziwymi wyścigami.** (defer z właścicielem)
- 11.13: niestabilne `UpdaterTests` ujawniły wyścig produktu: wynik szedł do kolejki przed sprzątaniem stagingu. Poprawione w `1f3d933` z dwoma testami regresji (`P11.13:377-379`). Build lead odmówił scalenia (BL).
- 11.8: DW-324 był wyścigiem w teście (stary timer `pause`), poprawionym w `02571d5`; DW-324 zamknięty (`P11.8:309-316`). Build lead odmówił scalenia (BL).
- Otwarte: DW-344 (`SuperviseStartInfoTests`, `conhost.exe` jako pierwszy potomek), DW-348 (`SingleInstanceTests`, porzucony mutex, raz na kilka pełnych biegów), DW-347 (bramka `dotnet test` nie liczy pominięć z powodem foreground). DW-323 i DW-351 to niestabilność kontroli `check-supervise.ps1`.
- Build lead uruchamia pełny `dotnet test` trzy razy przed każdym merge'em (BL). Każdy znany flaky test czyni ten koszt potrzebnym.
- Lekcja: niestabilny test jest najpierw podejrzeniem wyścigu produktu. Wpis DW dostaje właściciela i termin, a nie tylko etykietę „flaky”.

**L-C. CRLF w `deferred-work.md`: kierunek naprawy był odwrotny.** (fix now: jeden commit; decyzja Orchestratora)
- Na starcie epiki (`5e33d7c`) i na `origin/master` (`f1713d3`) plik miał same LF, jak 1695 innych plików repo (`git ls-files --eol`).
- `d81679f` (Dev 11.11) zapisał go z CRLF (3412 linii dodanych, 3394 usuniętych). Potem `a35fc54` (Build lead) i `6c02ac1` (11.20) wróciły do LF, a `96335e3` i `1c3bfaa` („keep CRLF”) znowu przepisały plik na CRLF. Pięć przepisań całego pliku: 18 466 linii dodanych, 18 021 usuniętych w epice (`git_evidence`).
- Dziś to jedyny plik repo z `i/crlf`. Repo nie ma `.gitattributes`, a `core.autocrlf = true`. Przy indeksie z CRLF git nie normalizuje zapisu, więc każdy delegat, którego narzędzie pisze LF, przepisuje cały plik.
- Propozycja Build leada (reguła `.gitattributes`, BL `Open`) jest dobra, ale bez przywrócenia LF utrwala przypadkowy stan. Patrz Action item P5.

**L-D. Presja tygodniowego limitu.** (zmiana procesu)
- `build_metrics.py summary`: 21 wpisów, 369,6 USD API-equiv. (stage'e: dev 191,54, plan 116,85, review 24,52, e2e 19,67, ticket 17,02). Tygodniowy limit: +57 pp w trakcie budów, co najmniej +62 pp w całym okresie 2026-11-25T06:22Z – 2026-11-27T15:03Z. Jedna epika zużyła ponad połowę tygodniowego limitu w 2,4 dnia.
- Limit 5-godzinny kilka razy zatrzymał budowę (BL). Sesja Build leada skończyła się błędem „You've hit your 5-hour limit” (wynik `get_session_result`, `errorMessage`).
- Dźwignie według dowodu: (1) L-A, bo powtórki podwajają koszt wpisu; (2) etap planu na Opus (32% kosztu; plany mają 30–104 KB, `P11.5` 104 KB); (3) rozmiar epiki: 21 wpisów zamiast typowych 8–12 (E: Notes, decyzja Sofii z 2026-11-25).

**L-E. Architektura nie nadąża za budową.** (defer do Winstona przed zbiorczym odbiorem)
- A-W1 z retro epic-moonlight-native nie wylądował: w architekturze nie ma `ClientNotFound`, `WindowNotFound` ani `QuitSettleTimeout` (`grep` w `architecture-mediastation.md`).
- Wpisy z `owner: architecture` z tej epiki: DW-325 (restart co 1 s po gotowości), DW-326 (AD-17 bez kanału `--apply-version` i definicji gotowości), DW-327, DW-328, DW-329, DW-331, DW-332, DW-334 i DW-335 (AD-9 nieaktualne po 11.15 i 11.16).
- 11.6 rozszerzył kontrolę originu na całą sesję wbrew zdaniu AD-10 „Poza tym oknem reconnect originu nie sprawdza”; plan sam mówi, że Winston może to cofnąć (`P11.6:239`).
- Zdania „do zbudowania” w AD-5, AD-10 i AD-14 mają poprawić zamykający epikę (`P11.3:202`, `P11.4:50`).

**L-F. `tools/package.ps1` pada w checkoucie bez świeżego restore projektu testów.** (fix now: RM1)
- `MediaStation.App.csproj:86` buduje `MediaStation.Core.Tests` zadaniem MSBuild w tym samym przebiegu, a `dotnet publish src/MediaStation.App` przywraca tylko App i Core.
- 11.10 dodał `YamlDotNet` do projektu testów. W checkoucie, gdzie testów nie przywrócono od tej zmiany, `package.ps1` kończy się błędem CS0246 (`YamlDotNet`), a w świeżym worktree `NETSDK1004`.
- Wystąpiło w E2E 11.21 na worktree bazy (`P11.21:203`) i w tym retro w głównym checkoucie (pierwszy bieg `check-install.ps1`: `1 package: package.ps1 exit 1`; `tests/MediaStation.Core.Tests/obj/project.assets.json` z 2026-10-20). Po `dotnet restore tests/MediaStation.Core.Tests` ten sam bieg dał PASS.
- `release.yml` tego nie ma, bo przed pakowaniem uruchamia `dotnet test` projektu testów. Ale `check-install`, `check-update`, `check-supervise` i `check-hotfix-driver` wołają `package.ps1`, więc zbiorczy odbiór na UM760 z głównego checkoutu dałby fałszywy FAIL.

**L-G. Plany rosną z każdą sesją i tracą strukturę.** (defer)
- 11.5 miał pięć sesji na jednym planie (Dev #1, Dev #2 blocked, Plan #2, Dev #3, dwa E2E) i plan 104 KB z uszkodzonym blokiem (A4). Agenci edytujący plik tej wielkości tracą miejsce wstawienia.
- Lekcja: przy re-drivie nowa sesja dopisuje sekcję na końcu (`## Attempt N`), a nie edytuje środka planu. Właściciel: Smithy (`bmad-build-auto`, `fp-e2e`).

## Weryfikacja zachowania

Ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), 2026-11-27, główny checkout na `b014768`, przed biegami czyste drzewo i brak procesu `MediaStation.exe`. Wszystkie trzy kontrole działają w data roocie i z zadaniem kontroli, więc nie dotykają konfiguracji ani instalacji użytkownika. Nie uruchamiano kontroli, które piszą `config\` użytkownika (DW-322, DW-349), ani niczego na prawdziwym koncie Netflix.

1. **`tools/check-install.ps1`, bieg 1: `VERDICT FAIL`**, `1 package: package.ps1 exit 1`. `dotnet publish` padł na `ReleaseWorkflowTests.cs(2,7): error CS0246: ... „YamlDotNet”`, bo `tests/MediaStation.Core.Tests/obj/project.assets.json` jest z 2026-10-20 (L-F). Dowód: `%LOCALAPPDATA%\MediaStation\logs\install-evidence-20261127153030`.
2. Po `dotnet restore tests/MediaStation.Core.Tests` (tylko `obj/`, poza gitem): **`check-install.ps1` bieg 2: `VERDICT PASS`**. Kroki 1–7 pass: paczka, instalacja do katalogu wersji z `install.json`, druga instalacja, bieg A (zadanie → supervisor → jedno dziecko → ekran główny), bieg B (mutex trzymany → kod 3 przekazany), bieg C (zabity supervisor nie zabija dziecka), sprzątanie. Dowód: `install-evidence-20261127153113`. Done when 1 bez restartu Windows.
3. **`tools/check-update.ps1`: `VERDICT PASS`**, biegi A, B, C, R, S, D, Z. A: przycisk na Home, klawisze Góra, Góra, OK przez InputHub, pobranie, handoff, dziecko N+1 loguje `start` z wersją N+1, bez przycisku. B: zła suma daje stan błędu, brak katalogu, ponowienie na drugim OK, stara wersja żyje. C i R: brak oferty. D: brak sieci daje `updateCheckFailed`, proces żyje. Dowód: `update-evidence-20261127153223`. Done when 7 na stand-inie.
4. **`tools/check-supervise.ps1` (bez `-Netflix`): `VERDICT FAIL (19 problems)`**, wszystkie w kroku 9 (bieg L, brak dokumentu shella). Kroki 1–8 (K: zabicie i restart, W, U, I, R, A), 10 (F), 11, 13 (H: handoff), 15 (X: rollback po 3 startach) i 16 pass. Dowód: `supervise-evidence-20261127153441`.
   - Log kontroli (`check-data-logs\mediastation-2026-11-27.jsonl`) pokazuje to samo w każdym dziecku biegu L: `snapshotPublished {rev: 1}` około 40 ms przed `navigationFailed` i `webView2StartFailed`, potem `stop {exitCode: 5}`. Na przykład pid 17664: `15:36:30.280 snapshotPublished`, `15:36:30.320 navigationFailed`.
   - Kod: `ShellOutbox.Drain` (`src/MediaStation.App/Shell/ShellOutbox.cs:101-139`) oddaje snapshot zawsze, a tylko Actions sprawdza względem `ready`. `ShellBridge.Flush` loguje więc `snapshotPublished` dla snapshotu wysłanego do strony, która jeszcze nie powiedziała `ready` (`ShellBridge.cs:166-172`). Sygnał gotowości (`_onHomeScreen`) jest poprawnie bramkowany przez `_pageReady` (`ShellBridge.cs:194`), więc rollback i handoff nie są oszukane.
   - Skutek: `snapshotPublished` nie jest wiarygodnym znacznikiem ekranu głównego, a kilkanaście kontroli czeka właśnie na niego (`P11.4:152`). Warunek oczekiwania biegu L spełnia się od razu, kontrola nie przywraca `index.html`, a supervisor dochodzi do 7 dzieci.
   - Dlaczego czerwony stale od 11.19, a rzadko w 11.5 i 11.20: przypuszczenie. W tych dzieciach pierwsza publikacja snapshotu przychodzi po `Attach` (po `updateCheck` z 11.13, `15:36:30.202`), więc jest wysyłana i logowana. Wcześniej zwykle przychodziła przed `Attach` i nic nie logowała. Nie odtworzono tego na bazie sprzed 11.13.
   - To zmienia ocenę DW-323: wpis mówi o rzadkim wyścigu kontroli („dziecko zapisało `snapshotPublished` tuż przed awarią shella”). Dziś to stały skutek semantyki logu produktu. Patrz RM2.
5. Nie wykonano: `check-supervise.ps1 -Netflix`, `check-smoke.ps1`, `check-hotfix-driver.ps1`, `check-browserhost-adopt.ps1` (wszystkie przeszły w E2E swoich wpisów i w E2E 11.19 tam, gdzie były uruchamiane). Prawdziwy restart Windows, prawdziwy release i fizyczny pilot należą do zbiorczego odbioru.

## Realizacja działań z poprzedniego retro

Poprzednie retro: `epic-moonlight-native/epic-moonlight-native-retrospective.md` (sekcja Action items, l. 188–246). Epika `epic-moonlight-native` nie jest zamknięta, więc część pozycji ma właściciela przy jej zamknięciu.

| Pozycja (właściciel) | Wylądowała? | Dowód |
|---|---|---|
| RM1–RM6, remediacja warunkowa (Sofia) | nie dotyczy | Warunkiem jest objaw w zbiorczym odbiorze, który się jeszcze nie odbył. |
| W1, parytet `NativeAppHost` (Sofia) | częściowo | 11.20 zbudował F1, F2, DW-319 i F10 (`943c56c`, `P11.20:106-121`). F3–F9 zostały bez właściciela (E: Notes, 2026-11-25, Sofia). |
| W2, wspólne funkcje kontroli hostów (Sofia) | tak, bez podziału pliku | 11.21 (`f18daa6`): sześć funkcji w module, 23 kopie usunięte (`P11.21:197`). Podział `check-moonlight-host.ps1` odroczony jako DW-352. |
| A-S1, brzmienie Done when 2 epic-moonlight-native (Sofia) | brak dowodu | Epika nie jest zamknięta; zmiany nie znaleziono. |
| A-W1, `ARCH:539`, `:274`, `:502`, F6 (Winston) | nie | W architekturze nie ma `ClientNotFound`, `WindowNotFound` ani `QuitSettleTimeout` (`grep`). Ostatnie zmiany AD-17 (`d81679f`, `bda2d9f`, `9a78afa`) to znaczniki tej epiki. |
| Rejestr: zamknąć DW-47, DW-282, DW-266 (Sofia) | nie | Wszystkie trzy mają `status: open` w `deferred-work.md`. |
| Rejestr: nowy właściciel dla DW-40, -248, -304, -305, -307, -308, -312…-315, -317, -320 (Sofia) | nie | Wszystkie mają dalej `owner: epic-moonlight-native`. DW-319 przeszedł do tej epiki i jest `done`. |
| L1, werdykt E2E liczy przypadki przepuszczone wyjątkiem (Smithy, `fp-e2e`) | nie | `fp-e2e/SKILL.md` bez zmian od `ac2d85b` (2026-11-14); reguła o liczbie przypadków nie istnieje. Ta sama klasa błędu wróciła: puste asercje w 11.2/11.4, martwe filtry w 11.17, pominięcia z exit 0 w 11.18. |
| L2, sweep obejmuje `tools/` (Sofia) | tak | Opis 11.19 i plan (`P11.19:25`, `:36`); 9 funkcji przeniesionych do modułu. |
| L3, E2E na prawdziwym kliencie, gdy host odpowiada (Build lead) | częściowo | 11.7 uruchomił UI prawdziwego Moonlighta i sondował host `alder` (`P11.7:302-310`). M2/M3 `check-moonlight-host.ps1` nie biegły, bo piszą `config\` użytkownika (DW-349, `P11.4:205`). |
| A-O1, kategoria `LiveDesktop` albo reguła powtórek (Orchestrator) | częściowo | 11.18: testy Notatnika kończą się pominięciem z powodem zamiast porażki (DW-310, DW-311 `done`). Kategorii `LiveDesktop` nie ma (`grep`). Nowa luka: DW-347 (pominięcia nie są liczone). |

## Action items

Wszystkie pozycje są propozycjami. Retro nie zmienia wpisów, rejestru, architektury ani skilli.

### Remediacja (do zbudowania, zanim epika liczy się jako dostarczona)

Obie pozycje nie obalają żadnego Done when, ale bez nich zbiorczy odbiór na UM760 nie ma wiarygodnego werdyktu z kontroli: `check-install`, `check-update`, `check-supervise` i `check-hotfix-driver` dają fałszywy FAIL w checkoucie bez restore (RM1), a `check-supervise` jest czerwony w kroku 9 przy każdym biegu (RM2). Właściciel slicingu: Sofia, nowe wpisy w tej epice (epika nie jest zamknięta), `hitl = false`.

**RM1. Proponowany wpis (`bug`, risk low): „`tools/package.ps1` przywraca projekt testów przed `dotnet publish`”.**
- Problem: `MediaStation.App.csproj:86` buduje `MediaStation.Core.Tests` w przebiegu publish, a publish przywraca tylko App i Core. Checkout bez świeżego restore testów pada (CS0246 `YamlDotNet` albo `NETSDK1004`). Dowód: L-F, `P11.21:203`, bieg 1 `check-install` w tym retro.
- Zakres: `dotnet restore` projektu testów w `package.ps1` przed publish (albo inne rozwiązanie z planu, np. `Restore` w wywołaniu MSBuild); test w `ReleaseWorkflowTests` albo `-SelfTest` kontroli pakowania; zdanie w `docs/release.md`.
- verify: na UM760 usunąć `tests/MediaStation.Core.Tests/obj/project.assets.json`, potem `check-install.ps1` daje `VERDICT PASS` bez ręcznego restore; `release.yml` bez zmiany wyniku.

**RM2. Proponowany wpis (`bug`, risk medium): „Znacznik ekranu głównego: `snapshotPublished` tylko po `ready` strony, bieg L i lista `warn` kontroli `check-supervise` (DW-323, DW-351)”.**
- Problem: `ShellOutbox.Drain` oddaje snapshot przed `ready`, więc `ShellBridge` loguje `snapshotPublished` dla shella, który zaraz pada. Bieg L kontroli `check-supervise.ps1` padł 5 z 5 razy (4 w E2E 11.19, `P11.19:259`; 1 w tym retro). Kontrole, które czekają na `snapshotPublished` jako znacznik ekranu głównego (`P11.4:152`), mogą przejść przy padniętym shellu. Do tego `updateCheckFailed` (HTTP 403 GitHuba) czerwieni werdykt (DW-351).
- Zakres: plan wybiera jedną z dróg i zapisuje decyzję: (a) produkt loguje `snapshotPublished` tylko dla strony po `ready` (snapshot przed `ready` dalej czeka w slocie, strona dostaje `Latest` na `ready`); albo (b) kontrole czekają na `shellReady`/`readySignaled`, a `snapshotPublished` zostaje logiem wysyłki. Bieg L czeka na stan, który przeżywa padnięcie shella. `check-supervise` odcina sprawdzenie aktualizacji od GitHuba (`MEDIASTATION_UPDATE_API` na loopback kontroli) albo dopuszcza `updateCheckFailed` z `httpStatus` 403. Lista kontroli czekających na `snapshotPublished` w `tools/` jest przejrzana.
- verify: `check-supervise.ps1` i `check-supervise.ps1 -Netflix` dają `VERDICT PASS` 3 z 3 razy na UM760, krok 9 w każdym; test jednostkowy: snapshot opublikowany po `Attach`, a przed `ready`, nie daje `snapshotPublished` (droga a) albo kontrola nie czyta go jako ekranu głównego (droga b); DW-323 i DW-351 `done`.

### Remediacja warunkowa (obowiązkowa tylko przy objawie w zbiorczym odbiorze)

| Id | Objaw w odbiorze | Wpis, który naprawia |
|---|---|---|
| RW1 | Po handoffie pod prawdziwym zadaniem `MediaStation` nowy supervisor ginie albo nie startuje; zadanie wskazuje nową wersję, nic nie działa (DW-356, DW-357, R2) | „Handoff: nowy supervisor poza jobem zadania, obserwacja nowego procesu i przywrócenie zadania” (`SupervisorHandoffPlatform.StartSupervisor`, `SupervisorRun.TryHandoff`) |
| RW2 | Restart Windows w okresie próbnym zostawia złą wersję bez rollbacku (DW-328), a użytkownik uzna to ryzyko za nieprzyjęte | decyzja Winstona w AD-17 (plik próby w data roocie albo flaga w akcji zadania), potem wpis budowy |
| RW3 | Seria „Usuń” z prawdziwego pilota-myszy nie kończy się po wyjściu kursora z okna OSK (DW-339) | wpis w `epic-netflix-player` (właściciel DW-339, decyzja Orchestratora `a35fc54`) |

Pozycje warunkowe RM1–RM6 z retro epic-moonlight-native obowiązują dalej w tamtej epice.

### Zmiany procesu

- **P1 (Orchestrator decyduje, Smithy wykonuje; `fp-orchestrator` `references/ticket.md`, brief etapu dev):** etap dev, zanim ustawi `built`, uruchamia każdą nową albo zmienioną kontrolę `tools/check-*.ps1` raz na żywo na bieżącej maszynie, gdy nikt inny jej nie trzyma, i zapisuje wynik w planie. Werdyktem zostaje E2E. Dowód: L-A (12 z 21 pierwszych E2E padło na założeniu kontroli), Dev 11.4 i 11.7 znalazły błąd same tą drogą (`P11.4:266`, `P11.7:275`).
- **P2 (Smithy, `fp-e2e`; przeniesione L1 z poprzedniego retro):** krok, który nie sprawdził żadnego obiektu (zero okien, zero wpisów, zero testów, filtr bez trafienia), ma werdykt `could-not-run`, nie `pass`. Werdykt podaje liczbę sprawdzonych obiektów i liczbę przepuszczonych wyjątkiem. Dowód: 11.2/11.4 `FindWindowExW`, 11.5 `trust-snapshot-shape`, 11.14 sonda `hidden`, 11.17 martwe filtry, 11.18 pominięcia z exit 0, RM2.
- **P3 (Sofia przy slicingu kontroli; konwencja w `MediaStation.Checks.psm1`):** fixture `-SelfTest` nowej kontroli pochodzi z wycinka prawdziwego logu z pierwszego żywego biegu, nie z pliku pisanego ręcznie. Dowód: 11.2 (kształt `appAdopted`), 11.13 (moment powstania logu), 11.20 (tytuł Notatnika).
- **P4 (Sofia, następny sweep albo wpis narzędziowy):** DW-344, DW-348 i DW-347 dostają wpis z `verify` „pełny `dotnet test` 5 z 5 zielony na UM760” i licznikiem pominięć w kontroli scalenia. Dziś Build lead płaci za nie trzy pełne biegi przed każdym merge'em.
- **P5 (Orchestrator decyduje, jeden commit w głównym checkoucie):** przywrócić LF w `deferred-work.md` (`git add --renormalize` po regule w `.gitattributes`, np. `* text=auto`), jak w pozostałych 1695 plikach. Potem przestać robić commity „keep CRLF”. Dowód: L-C.
- **P6 (Orchestrator uruchamia Winstona przed zbiorczym odbiorem):** jedna sesja rekoncyliacji architektury: A-W1 z poprzedniego retro; DW-325, DW-326, DW-327, DW-328, DW-329, DW-331, DW-332, DW-334, DW-335; AD-10 po DW-205 (`P11.6:239`); zdania „do zbudowania” w AD-5, AD-10, AD-14 (`P11.3:202`, `P11.4:50`); R1 (błąd configu w okresie próbnym) i R11 (moment zastosowania wersji, z Sally).
- **P7 (Sofia, przy zamknięciu epiki):**
  - właściciele dla 34 otwartych wpisów z `owner: epic-deploy-resilience`: DW-114, -115, -116, -175, -244, -321, -322, -323, -330, -333, -336, -337, -338, -340…-352, -354…-361 (BL `Open`; 11.19 uznał nowe za zmiany zachowania, `P11.19:188-203`);
  - DW-114, DW-115, DW-116 i DW-175 zbudował 11.4, ale mają dalej `status: open`: plan zostawił zmianę statusu Ticket leadowi po E2E pass (`P11.4:115`), a ten jej nie zrobił. Do zamknięcia jako `done` z commitem `7f78cda`. DW-244 zostaje otwarty tylko z punktem (3) (11.15);
  - nowe wpisy DW dla R1, R3, R4, R5, R6, R8, R10 i A1 (podział `check-supervise.ps1`);
  - dopiski do DW-327 (R7), DW-332 (R9), DW-357 (R2), DW-323 (nowa przyczyna z Weryfikacji, punkt 4).
- **P8 (Sofia przy inception, Orchestrator przy planie zużycia):** epika ponad 12 wpisów dostaje podział na dwie epiki albo jawną decyzję z powodem i budżetem tygodniowego limitu. Dowód: L-D (+62 pp tygodniowego limitu na jedną epikę).
- **P9 (Smithy, `bmad-build-auto` i `fp-e2e`):** sesja, która wraca do planu (re-drive, kolejna próba E2E), dopisuje sekcję na końcu, a nie edytuje środka. Dowód: A4, L-G.

## Rekordy decyzji

Test z `acceptance-verdict.md`: trudna do odwrócenia, zaskakująca bez kontekstu, wynik prawdziwego kompromisu i nigdzie niezapisana. Tryb bez nadzoru tylko proponuje; żaden plik nie powstał.

- **adr-supervisor-readiness-is-first-snapshot-after-page-ready.** Kontekst: 11.2 restartował dziecko z backoffem zerowanym po 60 s życia. Decyzja (11.11): gotowość dziecka to pierwszy snapshot bez błędu configu dostarczony stronie po `ready`; gotowość zastępuje próg 60 s i jest podstawą okresu próbnego 11.12. Powód z planu: handoff i rollback potrzebują jednego sygnału „ekran główny działa” (`P11.11:157`, `:206-207`; scalenie `12d3f7e`). Koszt przyjęty: DW-325 (restart co 1 s po gotowości). Miejsce: `src/MediaStation.Core/Supervise/`. Zatwierdzone: nie (headless). Uwaga: lepiej zapisać w AD-17 (DW-326, P6).
- **adr-apply-version-through-a-request-file-in-staging.** Kontekst: `--apply-version` musi przekazać działającemu dziecku żądanie zastosowania wersji. Decyzja (11.11): plik `staging\apply-version.request.json` zabierany przez watcher dziecka; CLI kończy się 0 po zabraniu pliku (`P11.11:42-46`, `:205`; scalenie `12d3f7e`). Powodu wyboru zamiast kanału IPC plan nie podaje. Ryzyka: DW-327, R7. Miejsce: `src/MediaStation.App/Supervise/`. Zatwierdzone: nie. Uwaga: AD-17 tego kanału nie opisuje (DW-326).
- **adr-scheduled-task-repoint-through-late-bound-com.** Kontekst: handoff i rollback przepinają akcję zadania „at logon” na inny katalog wersji. Decyzja (11.11): `Schedule.Service` przez `dynamic` (późne wiązanie COM), nie CsWin32 i nie `schtasks` (`P11.11:155`; scalenie `12d3f7e`). Powodu plan nie rozwija poza samym wyborem. Ryzyko: DW-358 (`TASK_LOGON_INTERACTIVE_TOKEN` z pustym użytkownikiem, obiekty COM bez zwolnienia). Miejsce: obok `ScheduledTaskAction.cs`. Zatwierdzone: nie.

Nie przechodzą testu, bo są już zapisane w architekturze albo są odwracalne: data root i `install.json` (AD-17, `d582b88`); `startUrl` tylko https i wolna strona przez CDP kontroli (`7fa7929`); tag z sufiksem daje prerelease, workflow tylko z Core.Tests (odwracalne; R8); `HookSilenceMs = 3000` (odwracalne, `P11.15:177`); `KNOWN RED` w kontrolach (zasada AGENTS.md).

## Werdykt odbioru

**accepted-with-open-items.** Kryteria są zadeklarowane w pliku epiki (Done when 1–7). Werdykt maszynowy zapadł bez decyzji człowieka i nie jest odbiorem użytkownika. Decyzja użytkownika z 2026-11-24: bez odbioru per epika, jeden zbiorczy odbiór po wszystkich epikach.

- Wszystkie 21 wpisów są `done`, `pending_tickets` jest puste.
- Każde Done when jest spełnione na UM760 w części, którą da się sprawdzić bez restartu Windows, prawdziwego release'u, prawdziwego konta Netflix, Moonlighta z hostem, Plexa i fizycznego pilota (tabela A5). W tym retro ponownie: Done when 1 (`check-install` PASS), 7 (`check-update` PASS), 2 i 6 na stand-inie (`check-supervise` kroki K, A, H, X pass).
- Otwarte pozycje są nazwane i mają właściciela: RM1 i RM2 (remediacja), RW1–RW3 (warunkowa), R1–R11 i P1–P9.
- Epika liczy się jako dostarczona dopiero po scaleniu RM1 i RM2. Żadna z nich nie zmienia zachowania z Done when, ale bez nich zbiorczy odbiór nie ma zielonej bramki kontroli.
- Gdyby zbiorczy odbiór pokazał objaw RW1 albo RW2 (albo RW3 w `epic-netflix-player`), werdykt tej epiki zmienia się na `rejected` do czasu zbudowania tej pozycji.

## Lista odbioru (dla `fp-acceptance`, zbiorczy odbiór na UM760)

Warunki wstępne: RM1 i RM2 scalone; sesja interaktywna na koncie użytkownika (mutex `Local\` jest per sesja, `P11.1:203`); asercje ekranu głównego czytają `readySignaled` albo `shellReady`, nie sam `snapshotPublished` (RM2). Przy każdej pozycji podano Done when, wpis i asercję logu.

1. **Restart Windows i zadanie „at logon” (Done when 1, 11.1).** Instalacja `tools/install.ps1` z paczki release'u, restart Windows, logowanie. Asercja: `start` supervisora z `args: ["--supervise"]` i wersją katalogu, `superviseChildStarted`, `start` dziecka, `readySignaled`; Home bez dotyku. Zadanie `MediaStation`: jeden wyzwalacz at logon, akcja `<wersja>\MediaStation.exe --supervise`, bez limitu czasu.
2. **Zabicie dziecka przy prawdziwym Netflixie i Moonlighcie (Done when 2, 11.2, 11.5, 11.6).** `taskkill` dziecka w trakcie odtwarzania na prawdziwym koncie. Asercja: `supervisorChildExited`, restart po 1 s, `appAdopted` kafelka Netflixa (ten sam `rootPid`, brak `appLaunch`), Moonlight `adopted`; pierwsze OK dopiero po końcu okna adopcji. Strona spoza aplikacji (nowa karta, błąd sieci po odłączeniu sieci): `adoptionProbed {foreign, target: unreachableUrl|startUrl}`, bez zawieszonego `Page.navigate`; Renew po wybudzeniu na obcej stronie wraca na `startUrl`.
3. **Hotfix drivera fizycznym pilotem (Done when 3, 11.9).** Podmiana pliku w `page/` bieżącej wersji, „Uruchom ponownie” z AppMenu pilotem. Asercja: ten sam katalog wersji i pid supervisora, `pageHello` z nową `driverVersion`; Netflix działa po hotfixie.
4. **Tag testowy i GitHub Release (Done when 5, 11.10). Decyzja użytkownika: publikuje release.** Najpierw push mastera (`origin/master` jest na `f1713d3`). Push `v0.0.0-test.1`: prerelease z dwoma assetami (zip i `.sha256`), `MediaStation.exe --version` z paczki = `0.0.0-test.1`; potem `gh release delete v0.0.0-test.1 --cleanup-tag --yes`. Uwaga DW-329: suma z tego samego release'u nie chroni przed podmianą; `contents: write` dla każdego kroku workflow (przegląd B).
5. **Ręczne N+1 nad N i zepsuta N+2 na prawdziwej instalacji (Done when 6, 11.11, 11.12).** Instalacja `%LOCALAPPDATA%\Programs\MediaStation`, zadanie `MediaStation`.
   - N+1 nad N: `superviseHandoff {fromVersion, toVersion, rollbackTo}`, Home nowej wersji, `appAdopted` zalogowanego Netflixa, Moonlight `adopted`.
   - Przeżycie handoffu pod prawdziwym zadaniem (DW-356, DW-357, R2): nowy supervisor żyje co najmniej 5 min po końcu starego, `LastTaskResult` 0, akcja zadania wskazuje N+1. Objaw: RW1.
   - Logowanie po handoffie: zadanie startuje N+1.
   - Zepsuta N+2: 3 nieudane starty, `superviseRollback`, `superviseRolledBack`, N+2 w `rejected-versions.json`, Home N+1 z adopcją. Przed próbą config bez błędów (R1).
   - DW-328: restart Windows w okresie próbnym (sekundy do minut po handoffie) gubi rollback. Użytkownik ocenia, czy przyjmuje to ryzyko. Objaw albo brak zgody: RW2.
6. **Przycisk aktualizacji z prawdziwym release'em i fizycznym pilotem (Done when 7, 11.13, 11.14).** Nowszy release (nie prerelease): przycisk „Zaktualizuj” na Home, fokus z rzędu zakładek klawiszem Góra, jedno OK: `updateDownload`, `updateStaged`, `applyUpdate`, Home nowej wersji bez przycisku. Bez nowszego release'u: `updateCheckNoUpdate`, brak przycisku. Zła suma: na żywo tylko na stand-inie (PASS w tym retro). Wygląd na TV: jedna linia, bez nachodzenia na zakładki. Uwagi: nie naciskać OK w trakcie dobowego sprawdzenia (R6); zastosowanie wersji w trakcie odtwarzania, gdy pobranie skończy się później (R11) – użytkownik ocenia; DW-330, DW-331, DW-332 (komunikaty na Home).
7. **Środek zaradczy DW-318 (11.3).** Awaria MediaStation przy wyciszonym Moonlighcie albo Edge w tle, potem restart: `audioStaleMuteCleanup` i `audioStaleMuteCleared`; mikser Windows nie pokazuje wyciszonego `msedge.exe` ani `Moonlight.exe`. Edge uruchomiony poza MediaStation nie startuje wyciszony. Twarde zabicie: przyjęte ryzyko AD-5. DW-321: sesja, która znika z miksera przy żywym procesie, wypada z dziennika.
8. **DW-307 i DW-308 (z epic-moonlight-native).** DW-307: okno Qt procesu `quit` na wierzchu około 1,4 s po Zamknij; użytkownik ocenia. DW-308: klient uruchomiony z GUI Moonlighta nie jest adoptowany po restarcie; użytkownik ocenia, czy granica wystarcza.
9. **Kontrole, które piszą config użytkownika (DW-322, DW-349).** `check-browserhost-action`, `-reload`, `-reconnect`, `-restart`, `-tracer`, `check-browserhost-e2e`, `check-moonlight-host`, `check-moonlight-return` podmieniają `%LOCALAPPDATA%\MediaStation\config\apps.json` (i `settings.json`) użytkownika. Użytkownik decyduje: albo uruchamia je z kopią zapasową `config\`, albo wyłącza z odbioru do czasu izolacji (wpisy mają właściciela w tej epice, P7). M2/M3 `check-moonlight-host` z hostem `alder` (11.4: dokładnie 2 `warn`) należą do tej decyzji.
10. **DW-339 prawdziwym pilotem-myszą (11.17).** Przytrzymanie „Usuń”, wyjście kursora z okna OSK, puszczenie poza oknem. Asercja: brak `oskPointerApplied {hold, deleted: true}` po wyjściu kursora. Dziś znany czerwony (`KNOWN RED`). Objaw: RW3 w `epic-netflix-player`.
11. **Hook wejścia (11.15).** Blokada sesji przy trzymanym klawiszu, fizyczny pilot z typematic repeat, skala ekranu ≠ 96 DPI. Asercja: dokładnie jeden `warn inputHookReregistered {reason: silentHold}` 3–4 s po key-down, następny key-down daje `press`. DW-333: hook zdjęty bez trzymanego klawisza nie jest wykrywany.
12. **Okno OSK na TV i przy mieszanym DPI (11.16).** Panel na monitorze shella, `GetWindowRgnBox` równy rozmiarowi okna w skali tego monitora (DW-359). Klik pilota-myszy z drganiem przy puszczeniu daje znak (DW-337).
13. **Cel `foreground` OSK (11.7, DW-248).** Okno logowania Plexa i okno strumienia Moonlighta: `oskTextDropped {reason: targetNotForeground}` i `oskClosed {reason: targetLost}` bez `action`.
14. **Prawdziwy Plex HTPC (11.20; RM1 z epic-moonlight-native).** Start z kafelka bez `nativeStartFailed exitedBeforeWindow`; restart MediaStation przy żywym Plexie i szybkie OK: `adopted`, jedna instancja.
15. **Pozycje z listy odbioru epic-moonlight-native** (`epic-moonlight-native-retrospective.md`, sekcja „Lista odbioru”, pozycje 1–12), w tym:
    - słyszalność (CAP-5): na ucho, po przełączeniach Netflix ↔ Moonlight kafelkami i Home słychać tylko aplikację na pierwszym planie; nowa sesja audio przy zmianie odcinka Netflixa;
    - Plex: OSK nad pełnoekranowym Plexem (RM2 tamtej epiki), „pamiętniki wampirów” pilotem w wyszukiwarce Plexa, znaki i „Usuń” bez pola (RM3 tamtej epiki);
    - Home z pada nad prawdziwym klientem (10 cykli, `unlock=handoff`), Zamknij w trakcie gry, TV i kilka monitorów (DW-40), kafelek Moonlighta bez klienta, Home S10 z fizycznym Home (DW-75).

## Decyzje `(auto)` epiki (do potwierdzenia albo uchylenia przez użytkownika)

Pełna lista: handoff Build leada (sesja `0f57a176`, `Open`, „Decyzje `(auto)` z tej budowy”) i Notes pliku epiki (2026-11-25). Najważniejsze, bo zmieniają zachowanie albo przyjmują ryzyko:
- Winston `d582b88`: data root `%LOCALAPPDATA%\MediaStation`, nadpisanie tylko przez `install.json`, mutex globalny. Winston `7fa7929`: `startUrl` tylko https.
- 11.2: backoff 1–30 s, zerowanie po 60 s; trwała awaria restartuje się bez końca (`P11.2:209`, `:270`).
- 11.6: kontrola originu reconnectu na całą sesję, wbrew zdaniu AD-10 (`P11.6:239`).
- 11.11: gotowość zastępuje próg 60 s (DW-325); handoff bez `CREATE_BREAKAWAY_FROM_JOB` (DW-356); `--apply-version` przez plik żądania; przepięcie zadania przez COM.
- 11.12: okres próbny tylko z `--rollback-to` (DW-328); każdy koniec bez gotowości w okresie próbnym to porażka startu (R1).
- 11.15: `HookSilenceMs = 3000`; klawisz bez typematic trzymany ponad 3 s daje fałszywe trafienie (`P11.15:178`).
- 11.17: DW-339 jako `KNOWN RED`, właściciel `epic-netflix-player` (Orchestrator); DW-225 odrzucony.
- 11.20: werdykt `pass` mimo czerwonego `check-supervise` na 403 GitHuba (`P11.20:313-317`).
- Orchestrator: wpis 5 czeka na 10.7; `check-smoke -SelfTest` poza kontrolami scalenia; jeden runner wszystkich `-SelfTest` (11.18).

## Otwarte pytania

1. RM2: droga (a) zmiana logu produktu czy (b) zmiana znacznika w kontrolach. Retro zaleca (a), bo `snapshotPublished` przed `ready` wprowadza w błąd każdą kontrolę i każdy odczyt logu, a strona i tak dostaje `Latest` na `ready`. Decyduje plan wpisu.
2. Przyczyna stałego czerwonego biegu L od 11.19 (czas pierwszej publikacji po `updateCheck` z 11.13) to przypuszczenie. Nie odtworzono biegu na bazie sprzed 11.13.
3. DW-356: czy Task Scheduler kończy proces potomny, gdy akcja zadania kończy się kodem 0. Bieg H mierzy przeżycie tylko przez 30 s (`P11.11:314`). Rozstrzyga pozycja 5 listy odbioru.
4. P5 (LF w `deferred-work.md`) dotyka pliku, który czyta i pisze wiele sesji. Moment commitu wybiera Orchestrator, gdy żadna sesja nie pisze rejestru.
5. Tag `v<semver>` i push mastera należą do użytkownika (AGENTS.md, „Decisions”). Do tego czasu Done when 5 nie ma dowodu z GitHuba.

## Założenia

- Epika rozwiązana z argumentu: folder `_bmad-output/initiative-mediastation-mvp/tickets/epic-deploy-resilience`, `tickets.py status <folder>` bez błędu, 21 wierszy.
- `pending_tickets` jest puste; brak wpisów na `built`. Werdykt nie jest wymuszony przez niedokończone wpisy.
- Werdykt `accepted-with-open-items` zapadł bez decyzji człowieka. Odbiór użytkownika jest zbiorczy po wszystkich epikach (decyzja z 2026-11-24).
- Zakres ostatniego planu (11.19) kończy się na HEAD `b014768` z briefu; po nim nie ma commitów.
- Plany czytały subagenty; wnioski, na których stoją RM1, RM2, R1, R2, R6 i L-C, sprawdziłem w kodzie, w logu kontroli albo w git.
- `dotnet restore tests/MediaStation.Core.Tests` w głównym checkoucie zmienił tylko `obj/` (poza gitem). Biegi kontroli w tym retro zostawiły dowody w `%LOCALAPPDATA%\MediaStation\logs\*-evidence-20261127*` i nie zmieniły `config\` użytkownika (asercje kontroli).
- Wszystkie pozycje remediacji, zmiany procesu P1–P9, nowe wpisy DW i trzy rekordy decyzji są propozycjami. Retro nie zapisało żadnego ADR, nie zmieniło wpisu, rejestru, architektury ani statusu.
- Lista odbioru łączy pozycje wskazane w briefie Orchestratora (restart Windows, tag, handoff pod prawdziwym zadaniem, DW-307/308/318/328/329, DW-322/349, DW-339, słyszalność i Plex z epic-moonlight-native) z pozycjami `Open` Build leada.
