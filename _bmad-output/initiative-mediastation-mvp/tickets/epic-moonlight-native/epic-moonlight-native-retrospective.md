---
epic: epic-moonlight-native
date: 2026-11-25
verdict: accepted-with-open-items
criteria: declared
headless: true
---

# Retrospektywa: epic-moonlight-native

Retro bez nadzoru (`-H`), ran on UM760 (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), `master` `b440d3d`. Werdykt maszynowy nie jest odbiorem użytkownika. Decyzja użytkownika z 2026-11-24 mówi, że ta epika nie ma odbioru per epika. Wszystko, czego nie da się udowodnić na maszynie, jest w sekcji „Lista odbioru” i idzie do zbiorczego odbioru na końcu inicjatywy (pamięć projektu „Zbiorczy odbiór po epice 10”). Remediacja, czyli to, co trzeba zbudować przed uznaniem epiki za dostarczoną, jest osobno w „Action items → Remediacja”.

## Podsumowanie epiki

- **Epika:** `_bmad-output/initiative-mediastation-mvp/tickets/epic-moonlight-native`, CAP-10 (z CAP-5 i CAP-9). Kryteria to Done when 1–5 z pliku epiki (`E:21-27`). Sekcji Requirements nie ma, co zapisuje decyzja inception (`E:50`).
- **Wpisy:** 13 z 13 w stanie `done` (`tickets.py status`). `pending_tickets` jest puste, żaden wpis nie stoi na `built`, wszystkie mają `hitl = false`. Wpis 10.13 dodała Sofia w trakcie budowy (DW-309, `E:60`, `b32fbc0`).
- **Kolejność budowy i scalenia** (handoff Build leada, sesja `7e197266`): 10.1 `8ba451a`, 10.2 `1663f1e`, 10.3 `388f589`, 10.4 `14efc6d`, 10.5 `927f972`, 10.6 `2f5d924`, 10.7 `7923629`, 10.8 `a1d44ca`, 10.9 `c8992a5`, 10.10 `e19989f`, 10.11 `6417eb5`, 10.13 `59a29d8`, 10.12 `b440d3d`.
- **E2E:** wszystkie werdykty `pass`. Liczba podejść E2E: 10.5 miało 4, 10.9, 10.10 i 10.11 po 3, 10.3, 10.4, 10.6 i 10.7 po 2, reszta po 1.
- **Metryki** (`build_metrics.py summary` z handoffu Build leada):

  | Etap | Przebiegi | Wall | Active | Output | API-equiv. USD |
  |---|---|---|---|---|---|
  | ticket | 13 | 1046 min | 78 min | 183k | 9.93 |
  | plan | 12 | 104 min | 103 min | 610k | 53.55 |
  | dev | 17 | 656 min | 439 min | 2.1M | 81.39 |
  | e2e | 21 | 212 min | 182 min | 160k | 10.25 |
  | review | 4 | 44 min | 34 min | 284k | 23.79 |

  Limit tygodniowy wzrósł o 33 pp za 13 wpisów.

### Zakresy planów (z `baseline_revision`, od najstarszej bazy)

| Wpis | Zakres | Commity (nie-merge) | `src` +/− | `tests` +/− | `tools` +/− |
|---|---|---|---|---|---|
| 10.1 | `8e5de86..8ba451a` | 3 | 760/49 | 968/41 | 322/1 |
| 10.2 | `8ba451a..1663f1e` | 3 | 162/37 | 434/25 | 49/3 |
| 10.3 | `1663f1e..baba571` | 7 | 935/910 | 1345/1068 | 619/48 |
| 10.4 | `baba571..14efc6d` | 5 | 57/16 | 395/15 | 200/23 |
| 10.5 | `14efc6d..927f972` | 13 | 95/20 | 468/16 | 1039/161 |
| 10.6 | `927f972..2f5d924` | 5 | 198/13 | 538/17 | 505/12 |
| 10.7 | `2f5d924..7923629` | 6 | 370/30 | 762/20 | 403/4 |
| 10.8 | `7923629..a1d44ca` | 7 | 0/0 | 415/32 | 0/0 |
| 10.9 | `a1d44ca..c8992a5` | 11 | 374/226 | 787/81 | 792/62 |
| 10.10 | `c8992a5..e19989f` | 11 | 17/2 | 110/1 | 692/18 |
| 10.11 | `e19989f..6417eb5` | 9 | 0/0 | 0/0 | 1960/41 |
| 10.13 | `6417eb5..59a29d8` | 3 | 244/26 | 598/3 | 540/33 |
| 10.12 | `59a29d8..b440d3d` (do HEAD, wywnioskowany) | 3 | 334/325 | 433/110 | 0/0 |

- **Cała epika:** `8e5de86..b440d3d`, 103 commity, w tym 17 merge'y. `merges_measured` wynosi 13 z 17, więc 4 merge'e nie mają pomiaru (merge'e master do gałęzi w 10.5, 10.8 i 10.10). `src` +3222/−1330 w 46 plikach, a całe drzewo +17124/−2693 w 100 plikach (`git diff --stat`). `binary_revisions` jest 0 we wszystkich ścieżkach.
- **Ucięcie zakresu:** `4ba52ad` (Winston, zamknięcie epiki: AD-5, DW-249, DW-250, DW-316, DW-318) wszedł na `master` w trakcie tego retro. Nie należy do zakresu, ale jego decyzje są uwzględnione w liście odbioru i w Action items.

### Inwentarz dowodów

- **Dostępne:**
  - plik epiki z Notes `E:42-61`;
  - `tickets.toml` z `description` i `verify` (wpisy nie były wyciągane do plików story, więc `story_file` jest pusty);
  - 13 planów z sekcjami Review Triage Log, Verification, Auto Run Result i E2E checks;
  - folder pomiaru `spike-diagnoza-dw-301-pomiar/`;
  - `build-metrics.jsonl`;
  - rejestr `deferred-work.md` (DW-304–DW-320);
  - architektura na `b440d3d` i na `4ba52ad`;
  - poprzednie retro `epic-osk-retrospective.md` (R5);
  - handoff Build leada (sesja `7e197266`, przez `get_session_result`).
- **Brakujące albo zawężone:**
  - Logów sesji etapów (plan, dev, E2E) nie czytałem. Lekcje procesu pochodzą z planów i handoffu Build leada, nie z transkryptów.
  - Logi aplikacji z przebiegów E2E (`%LOCALAPPDATA%\MediaStation\logs\...`) są cytowane z planów i nie były ponownie otwierane.

## Ustalenia

Źródła: `E:` to plik epiki, `T:` to `tickets.toml`, `P10.x:` to plan wpisu, `ARCH:` to `architecture-mediastation.md` na `b440d3d`, `DWR:` to `deferred-work.md`.

### Przegląd diffu (`bmad-review`: adversarial, edge-case, verification-gap; `src` i `tests`)

Każde ustalenie zostało sprawdzone w kodzie przez sesję przeglądu. F1 i F2 sprawdziłem dodatkowo sam.

| Id | Waga | Miejsce | Wada i scenariusz | Granica wpisów | Dyspozycja |
|---|---|---|---|---|---|
| F1 | medium | `NativeAppHost.cs:312-345` wobec `MoonlightHost.cs:350-354` | Start `native` nie sprawdza żywego procesu tej aplikacji. Moonlight dostał takie sprawdzenie w 10.7 (`TryReportExisting`). `ProbeExisting` przy starcie jest wysyłany bez czekania (`Orchestrator.Startup.cs`), więc szybkie OK po restarcie MediaStation przy żywym Plexie uruchamia drugi Plex obok osieroconego. Aplikacja jednoinstancyjna oddaje sterowanie i kończy korzeń, a kafelek idzie w `Failed exitedBeforeWindow`. | 10.1 / 10.7 | odroczone, proponowany wpis W1 |
| F2 | medium | `NativeAppHost.cs:32` (`WindowTimeout` 20 s), `:469-478`, `:391-402` | Czekanie na okno `native` ma stałe 20 s liczone od `Process.Start` i nie ma ostatniego szukania okna. W 10.4 Moonlight dostał czekanie wyliczane z `startingTimeout` i liczone od przyjścia komendy, plus końcowe `FindWindow` (`MoonlightHost.cs:148-150`, `:433-438`). Przy restarcie zamknięcie starej sesji (do 10 s) plus 20 s sięga domyślnego terminu `Starting` 30 s, więc kafelek kończy `TimerElapsed` zamiast `WindowNotFound`. Test `NativeAppHostTests.cs:145` utrwala stałe 20 s. | 10.1 / 10.4 | odroczone, W1 |
| F3 | low | `MoonlightHost.cs:61-62`; `ConfigValidation.cs:566`, `:571` | „StopBudget 40 s poniżej `stoppingTimeout`” jest tylko komentarzem, a walidacja przyjmuje 1–600. Przy `stoppingTimeout` poniżej ok. 40 s termin `Stopping` wypada w trakcie czekania na `quit`, kafelek idzie w `Failed`, a późne `ProcessExited` jest nieaktualne. | 10.6 / 10.13 wobec konfiguracji Core | odroczone, W1 |
| F4 | low | `NativeAppHost.cs:361-372`, `:519`, `:525`; `SystemHostProcess.cs:15-16` | Brak pliku exe `native` rzuca `Win32Exception`. Kończy się wpisem `error nativeCommandFailed` ze stosem i kodem `Unexpected`, podczas gdy Moonlight daje `ClientNotFound` (10.4). Do tego `nativeStartFailed` jest `warn`, więc jedna porażka daje dwa ostrzeżenia (10.4 obniżył wpis Moonlighta do `info` z tego właśnie powodu). | 10.1 / 10.4 | odroczone, W1 |
| F5 | low | `SystemHostProcess.cs:87-97`; `ProcessTreeStop.cs:71` | `Process.Kill(entireProcessTree: true)` rzuca `AggregateException`, gdy części drzewa nie da się zabić, a `KillTree` tego nie łapie, choć jego kontrakt mówi „nie rzuca”. Stop ucieka do `Fail` i nigdy nie wysyła `ProcessExited`. Wada pochodzi ze starego `BrowserProcess`, ale 10.12 udostępnił ten kod trzem hostom. | 10.12 | odroczone, W1 |
| F6 | low | `WindowCommandExecutor.cs:81-84`, `:153-156`; `Orchestrator.Home.cs:206-215` | Każda komenda czyści `_handoffFrom`, więc `MinimizeWindow` okna, które nie jest na wierzchu, kasuje przekazanie z wcześniejszej minimalizacji okna na wierzchu. Scenariusz: Home w trybie shell przy dwóch aplikacjach w tle i jednej wyciągniętej Alt+Tab. `ShowShell` nie czeka wtedy na przekazanie i schodzi do łańcucha, aż do Alt. | 10.5 wobec ścieżki DW-41 | odroczone, Winston przy AD-5; w odbiorze pozycja 5 |
| F7 | low | `MoonlightHost.cs:766-769` | Gdy korzeń już nie żyje w chwili Stop, host loguje `appStopped {graceful: true, stage: "quit"}`, choć żadnego `quit` nie wysłał. To mylący dowód dla asercji logu 10.6, 10.13 i odbioru. | 10.6 / 10.13 | odroczone, W1 |
| F8 | low | `ConfigValidation.cs:317-340` wobec `NativeAppHost.cs:252` | Walidacja przepuszcza względny `exe` aplikacji `native`, ale adopcja wymaga ścieżki bezwzględnej i wtedy milczy. Po restarcie OK uruchamia drugą instancję. Dla Moonlighta walidacja wymaga ścieżki bezwzględnej (`:605`). | 10.1 / 10.7 | odroczone, W1 |
| F9 | low | `SystemHostProcess.cs:10` | `IHostProcess` nie jest `IDisposable`, a opakowane obiekty `Process` nigdy nie są zwalniane: jeden uchwyt na każde Zamknij Moonlighta (proces `quit`) i na kandydata adopcji, aż do finalizacji przez GC. | 10.6 / 10.12 | odroczone, W1 |
| F10 | low | `ProcessRoots.cs:5`, `:21` | `Platform.System.ProcessRoots`, z którego korzystają hosty, zależy teraz od `Platform.Audio.ProcessTreeMatcher.ToParentMap`, więc zmiana w adapterze audio może zepsuć adopcję hostów. | 10.12 / 10.11 | odroczone, przy DW-319 |

Potwierdzone w kodzie, już znane: DW-319 (kopia sesji hosta), DW-320 (`Hwnd` poza `_gate`: `NativeAppHost.cs:404-406`, `MoonlightHost.cs:456-458`, `:616-618`) i DW-308 (granica adopcji, `MoonlightHost.cs:476-518`).

**Zakres przeglądu:**
- Przeczytane w całości: `NativeAppHost.cs`, `MoonlightHost.cs` (linie 40-1103), `ProcessTreeStop.cs`, `SystemHostProcess.cs`, `ProcessRoots.cs`, `BackAction.cs`.
- Przeczytane we fragmentach: `ConfigValidation.cs`, `Orchestrator.Home.cs` i `WindowCommandExecutor.cs`.
- Reszta diffu (`MoonlightCli`, `InputInjectionQueue`, `ForegroundTextSink`, `WindowOskPort`, `CompositionRoot`, testy) przeszła tylko przez soczewki subagentów i nie była przeczytana drugi raz.
- `tools/` i zachowanie w czasie działania nie były przeglądane tą drogą (patrz widoki zbiorcze i „Weryfikacja zachowania”).

### Widoki zbiorcze

- **A1, zgodność z architekturą (spec-to-implementation):**
  - Na `b440d3d` trzy miejsca architektury nie zgadzają się z tym, co zbudowano:
    - `ARCH:539` mówi „Moonlight: `quit` z limitem 30 s, potem MediaStation sama zamyka klienta [ADOPTED]”. Zbudowane jest co innego: odpowiedź hosta albo zniknięcie okna `SDL_app` kończy `quit`, a po `QuitSettleTimeout` 3 s także klienta, z etapem `quit` i `graceful: false`. Limit 30 s z `WM_CLOSE` zostaje tylko jako rezerwa (`P10.13:116`, `:122`, `:129`).
    - `ARCH:274` mówi, że „`native` i `moonlight` nic na razie nie robią”. Od 10.2 obowiązuje polityka `back`: `home` albo klawisz VK.
    - `ARCH:502` mówi, że to, czy host bez klienta ma iść w `Unavailable`, „rozstrzyga tamta epika”. Rozstrzygnięcie zapadło w 10.4 i jest zapisane tylko w Notes epiki (`E:55`).
  - Commit `4ba52ad` uaktualnił AD-5 (K1), AD-8, AD-9 i AD-16, ale żadnego z tych trzech miejsc. Dyspozycja: rekoncyliacja, Winston (A-W1).
- **A2, mapa duplikacji, `tools/`:**
  - Nowe kontrole epiki kopiują te same pomocnicze funkcje i żadnej z nich nie ma w `tools/MediaStation.Checks.psm1`:
    - `Test-TcpPort` ×5 (`check-moonlight-host.ps1:840`, `check-audio-tiles.ps1:474`, `check-moonlight-return.ps1:620`, `probe-moonlight-quit.ps1:157`, `check-home-s10.ps1:1293`);
    - `Get-WindowClass` ×4;
    - `Read-StandInEvents` ×3 (`check-moonlight-host.ps1:952`, `check-audio-tiles.ps1:606`, `check-moonlight-return.ps1:632`);
    - `Get-UnexpectedLogProblems` ×3;
    - `Get-Since` i `Get-Mark` po kilka razy.
  - Sweep 10.12 z założenia nie dotykał `tools/` (`P10.12:43`, `:96`), a opis wpisu 12 wymienia tylko kod hostów (`T:156`).
  - Dyspozycja: odroczone, proponowany wpis W2. Lekcja L2: zakres sweepu obejmuje kontrole, które epika dodała.
- **A3, mapa duplikacji, `src/`:** po 10.12 `NativeAppHost` i `MoonlightHost` dalej kopiują `StopCoreAsync`, `WatchExit`, `LogAttached`, `Unregister`, klasę `Session`, blok rejestracji w `StartCoreAsync`, opakowania portu i stałe (DW-319). Ta kopia kosztuje konkretnie: utwardzenia z 10.4 i 10.7 weszły tylko do kopii Moonlighta i stąd biorą się F1, F2, F4 i F8. Dyspozycja: W1 (parytet hostów) przed DW-319.
- **A4, wzrost rozmiaru:**
  - **Kod produktu:** `MoonlightHost.cs` ma 1103 linie w jednym pliku i 17 parametrów konstruktora, a `BrowserHost` jest podzielony na 13 plików `partial` (najwyżej 436 linii). Pod względem odpowiedzialności to nie jest god-class: plik obejmuje jeden cykl życia sesji w czytelnych sekcjach. Naturalne szwy to adopcja (`:469-621`) i stop przez `quit` (`:729-1042`, ok. 310 linii). Dyspozycja: odroczone, low, refaktor bez zmiany zachowania (W1 albo sweep następnej epiki, która zmienia hosty).
  - **Kontrole:** `check-moonlight-host.ps1` ma 1611 linii (+1611 w epice, 71 funkcji), `check-audio-tiles.ps1` 1013, `check-moonlight-return.ps1` 948, a `check-osk-netflix.ps1` 2362 (A3 z retro epic-osk prosiło o podział na pliki kroków; 10.9 i 10.10 wydzieliły tylko `check-osk-netflix/foreground.ps1` i `moonlight-ui.ps1`). `MoonlightHostTests.cs` ma 2359 linii. Dyspozycja: W2.
- **A5, rozbieżność wzorców:** stop w trzech hostach jest teraz wspólny (`ProcessTreeStop`, 10.12), a start i adopcja dalej się różnią (F1, F2, F8). Nowa zależność warstw jest jedna: F10. Core nie odwołuje się do App (grep pusty, przegląd).
- **A6, ślady procesu w planach (źródło: plany):**
  - **Porażki E2E** wynikały głównie z wad kontroli, nie produktu. Wady kontroli: 10.3 lista dozwolonych błędów (`P10.3:305`), 10.6 blokada instancji (`P10.6:254`), 10.9 wyścig odczytu tytułu (`P10.9:237`), 10.10 kolizja `-App`/`$app` (`P10.10:288`), 10.11 błędny IID skopiowany ze spike'a (`P10.11:161`, DW-316). Prawdziwe wady produktu: 10.5 Alt do okna strumienia (DW-306) i 10.10 #3 fokus po OK na wariancie (`P10.10:109-110`).
  - **Puste zaliczenia:**
    - 10.5 #2 przeszło tylko dzięki tolerancji Alt w kontroli; Build lead to odrzucił (`P10.5:178`).
    - 10.11 #2 przeszło, choć 11 z 17 tonów startowało już wyciszonych przez pamięć Windows. Złapał to dopiero niezależny przegląd (`P10.11:368-371`), z tego wziął się DW-318.
    - Lekcja L1.
  - **Higiena zapisu:**
    - w 10.11 „Attempt 3” jest wklejone w punkt Implementation Notes (`P10.11:122-145`);
    - w 10.9 znaczniki czasu E2E nie idą po kolei (`P10.9:260`, `:276`, `:299`);
    - w 10.13 `check-audio-tiles.ps1` biegł na stand-inie, choć `alder` odpowiadał, i plan nie podaje powodu (`P10.13:240` wobec `:204`). Prawdziwy przebieg tej kontroli jest w 10.12 (`P10.12:185`).
  - Dyspozycja: akceptuj jako zapis; L1 i L3.
- **A7, test Notatnika w kontroli scalenia (dzisiejszy przebieg):**
  - `dotnet test` na `b440d3d` w tym retro dał 4245 testów: 4243 zaliczone, 1 pominięty (opt-in), 1 porażka. Padł test `ForegroundTextSinkNotepadTests.Polish_letters_a_space_and_one_erase_land_in_a_real_notepad_and_the_hook_gives_no_action` z komunikatem „the control did not reach 11 characters, it holds 10” (`ForegroundTextSinkNotepadTests.cs:587`, `:74`).
  - Trzy kolejne przebiegi samej klasy dały 24 z 24 zaliczonych (1 pominięty). Porażki nie udało się odtworzyć.
  - W tym czasie subagent przeglądu uruchamiał `dotnet test` dla `Core.Tests`; czy przebiegi się nałożyły, nie sprawdziłem.
  - Komunikat nie należy do trzech, przy których reguła z `E:59` pozwala Build leadowi powtórzyć test, i nie jest też tym, który otwiera DW-301 na nowo. Reguła nie mówi, co zrobić z tą klasą porażki, a test dalej siedzi w `merge_checks` (`fp-orchestrator.toml:8`, gołe `dotnet test`).
  - Dyspozycja: odroczone. Właściciel DW-310 (epic-deploy-resilience) i A-O1 dla Orchestratora (R5-A4 (2) z retro epic-osk, wciąż niewykonane).

### Spec wobec zbudowanego (Done when)

| Done when | Stan na maszynie | Dowód | Zostaje na odbiór |
|---|---|---|---|
| 1. Borderless bez zmiany trybu; Back do gry; Home chowa i wycisza, sesja po powrocie żyje | **spełnione**: borderless na prawdziwym kliencie, Home i powrót na stand-inie | 10.3: styl 0x96020000, 3840x2160@60 przed i po (`P10.3:297`, `:321`), 2 cykle na prawdziwym kliencie (`:325`); 10.5 podejście 4: 16/16 cykli, `show=minimize`, `unlock=handoff`, 0 Alt (`P10.5:502-507`) | Home z pada i pilota nad prawdziwym klientem, ≥10 cykli; Back trafia do gry (w 10.3 `:302` wiersz „key” to wstrzyknięte klawisze, nie Escape w grze); TV (DW-40) |
| 2. Zamknij kończy `quit`, po 30 s MediaStation zamyka klienta | **spełnione w intencji, brzmienie do rekoncyliacji**: na prawdziwym kliencie Zamknij trwa ok. 3,8 s etapem `quit`, a 30 s z `WM_CLOSE` zostaje rezerwą | 10.13 E2E: M1 3,83 s, M10 3,85 s (`P10.13:234-238`); DW-309 `done`; 10.6: rezerwa na stand-inie M5/M6 (`P10.6:266-272`) | Zamknij w trakcie gry: gra kończy się na hoście, nie zostaje (`P10.13:140`, `:225`); okno Qt procesu `quit` na wierzchu ok. 1,4 s (DW-307) |
| 3. Plex z kafelka; Back i Home do ekranu głównego | **tylko na stand-inie** (Notatnik); Plex nie jest zainstalowany na UM760 | `check-native-tracer.ps1` exit 0 (`P10.1:229`; 10.2 N2b/N2c `P10.2:193`; 10.12 `P10.12:189`) | Prawdziwy Plex HTPC: start, Back, Home, Zamknij; ryzyko launchera `exitedBeforeWindow` (`P10.1:22`); F1, F2 |
| 4. Adopcja po restarcie; po Netflix ↔ Moonlight słychać tylko pierwszy plan | **adopcja spełniona na prawdziwym kliencie; audio spełnione wg miksera** | adopcja pid 16312 przez `alder` (`P10.7:258`), powtórzona w `P10.12:188` i `P10.13:235`; `check-audio-tiles.ps1` PASS, 13 przełączeń z prawdziwym Netflixem i Moonlightem (`P10.11:132-133`, `P10.12:185`); „ok. 1 s” w praktyce ≤ 2 s (`P10.11:253`) | Słyszalność na ucho; sesja przy zmianie odcinka (`P10.11:142`); DW-308 (klient z GUI nie jest adoptowany); DW-318 (środek zaradczy do zbudowania) |
| 5. OSK nad Plexem i UI Moonlighta samym pilotem, fokus zostaje, log bez tekstu | **częściowo**: UI Moonlighta PASS, Plex na stand-inie | `check-osk-netflix.ps1 -Target foreground -ForegroundApp moonlight` PASS (`P10.10:333-345`; `E:58`): nakładka 5/5 punktów, foreground bez zmian, `ł` dochodzi do pola. Ograniczenia: adres testowy 192.0.2.10, dialog „Dodaj komputer” otwarty przez Ctrl+N z kontroli, a nie pilotem (M2a: strzałka w górę trafia w listę hostów, `P10.10:313`), małe litery (OSK nie ma Shift, `E:57`) | Plex: „pamiętniki wampirów” w wyszukiwarce; dojście do „Dodaj komputer” samym pilotem; PIN parowania; `VK_BACK` i znaki bez pola (DW-248, AD-9 „Cel `foreground` po zmianie okna” z `4ba52ad`) |

**Reinterpretacje i dodatki wobec wpisów** (`P10.x`, przyjęte jako zapis):
- 10.4 pokazuje ten sam ogólny kafelek `Failed` dla obu przyczyn (`P10.4:199`);
- 10.10 zmieniło `src/` mimo AC1 „pusty diff” (`P10.10:118`; poprawka fokusu jest prawdziwą wadą produktu);
- 10.13 dodało sondę `tools/probe-moonlight-quit.ps1` i sceny M11/M12 (`P10.13:182`);
- 10.5 czyta „bez `LaunchApp`” jako „bez `StartApp`” (`P10.5:43`).

## Weryfikacja zachowania

- **W tym retro, na UM760, `b440d3d`:**
  - `dotnet test` w całości: 4243/4245 zaliczone, 1 pominięty, 1 porażka testu Notatnika (A7);
  - 3 przebiegi `--filter ForegroundTextSinkNotepadTests`: każdy 24/24, 1 pominięty.
  - Aplikacji ani kontroli na żywo (`tools/check-*`) to retro nie uruchamiało: jedna sesja naraz steruje żywą maszyną (AGENTS.md), a żywe przebiegi na HEAD epiki są w planach.
- **Na HEAD epiki (E2E 10.12, ran on UM760, dowody w `P10.12:184-192`):** kontrole na gałęzi sweepu dały ten sam werdykt co baza `59a29d8`:
  - `check-moonlight-return.ps1 -StandIn -Cycles 2`: kod 0;
  - `check-audio-tiles.ps1` z prawdziwym Netflixem i Moonlightem: `VERDICT PASS`, 13 przełączeń;
  - `check-moonlight-host.ps1`: kod 0, M1 i M10 na prawdziwym kliencie przez `quit` poniżej 30 s;
  - `check-native-tracer.ps1` i `check-browserhost-adopt.ps1`: kod 0.
- **Nigdy nie sprawdzone na żywo w epice:**
  - prawdziwy Plex;
  - sesja gry i parowanie;
  - słyszalność;
  - Home z pada i z pilota nad prawdziwym klientem (10.5 tylko na stand-inie, `P10.5:513`);
  - `minimizeNoActivate` i łańcuch `attach`/`alt` na żywo;
  - TV i kilka monitorów (DW-40, jeden monitor 3840×2160);
  - Home S10 nad `edge`, `moonlight` i pulpitem z fizycznym Home (DW-75).

## Realizacja poprzedniego retro (epic-osk, runda 5)

| Pozycja (właściciel) | Wylądowało? | Źródło |
|---|---|---|
| R5-A1 (Sofia przy zamknięciu epic-osk) | zamknięcie się odbyło; podpunktów nie sprawdzałem po kolei | `E:46`, `E:49` (2026-11-24 (auto), Sofia, zamknięcie epic-osk); DWR DW-40 Update 2026-11-24 |
| R5-A2 (Sally, EXP) | brak dowodu, nie sprawdzono | — |
| R5-A3 (Winston: `ARCH:349`, DW-290, DW-292, DW-295) | brak dowodu, nie sprawdzono | — |
| R5-A4 (1) wpis diagnozy DW-301 przed pracą nad `foreground` | **tak**: spike 10.8, DW-301 `done`, przyczyną była wada testu (foreground trzymany przez okno hosta agenta) | `E:56`, `E:59`; DWR DW-301 `status: done`; `P10.8` |
| R5-A4 (2) kategoria `LiveDesktop` poza `merge_checks` | **nie**: kategorii nie ma w kodzie, a `merge_checks` to dalej gołe `dotnet test`; 10.8 zastąpił ją regułą powtórek Build leada | grep `LiveDesktop` w `tests`, `src`, `_bmad/custom`: pusty; `fp-orchestrator.toml:8`; `E:59`; dzisiejsza porażka (A7) |
| R5-A5 (Smithy: odmowa narzędzia nie jest stopem użytkownika, `fp-e2e`) | brak dowodu | grep w `.agents/skills/fp-e2e`, `fp-orchestrator/references/ticket.md`: nic |
| R5-A6 (1) (Smithy: bez zapasowych naciśnięć, warunek wstępny przed OK) | **tak** | `.agents/skills/fp-acceptance/references/prepare.md:34`, `run.md:35` |
| R5-A6 (2) (sprawdzenie procesów po `A close`) i (3) (pytania między wierszami) | brak dowodu | grep `msedge` w plikach `.md` `fp-acceptance`: nic |
| R5-A7 / L1 (frontmatter `deferred` wobec DW jako merge check) | brak dowodu, nie sprawdzono | — |
| A3 rundy 1, część dla sweepu tej epiki (podział `check-osk-netflix.ps1`, partiale `WindowOskPortTests`) | częściowo: wydzielone `check-osk-netflix/foreground.ps1` i `moonlight-ui.ps1`, główny plik ma dalej 2362 linie; `WindowOskPortTests` nie sprawdzano | `ls tools/check-osk-netflix/`; `wc -l` |

## Action items

### Remediacja (do zbudowania przed uznaniem epiki za dostarczoną)

**Bezwarunkowej remediacji nie ma.** Żadne Done when nie jest obalone przez dowód z maszyny, a żadne ustalenie przeglądu nie łamie ścieżki z Done when. F1 i F2 dotyczą restartu i wyścigu, nie startu Plexa z kafelka.

**Remediacja warunkowa.** Każda pozycja staje się obowiązkowa tylko wtedy, gdy zbiorczy odbiór pokaże opisany objaw. Dla każdej podaję wpis, który ją naprawia (właściciel slicingu: Sofia, nowy wpis w tej epice, bo epika nie jest zamknięta):

| Id | Objaw w odbiorze | Wpis, który naprawia |
|---|---|---|
| RM1 | Plex HTPC startuje przez launcher, którego korzeń kończy się przed oknem: kafelek `Failed nativeStartFailed exitedBeforeWindow` przy żywym oknie Plexa (`P10.1:22`) | wpis `bug` „NativeAppHost czeka na okno, dopóki żyje jakikolwiek proces drzewa, nie tylko korzeń” (`NativeAppHost.StartCoreAsync`, `WindowWait.FindWindow`; plus adopcja drzewa) |
| RM2 | Nakładka OSK nie jest nad pełnoekranowym Plexem albo Plex odbiera jej aktywację (Done when 5) | wpis „Fallback AD-9: tryb okna bez ramki z `apps.json` dla `native`” (pole wpisu i obsługa w `NativeAppHost`; `E:42`, `E:57`) |
| RM3 | Znaki albo `VK_BACK` z OSK w Plexie bez pola cofają ekran, uruchamiają skrót albo nie dochodzą (DW-248, AD-9 „Wiedza o polu… przyjęte bez zmian”) | wpis „Klawiatura nad Plexem: …” po decyzji Winstona o zmianie AD-9 (dziś przyjęte ryzyko) |
| RM4 | Home nad prawdziwym klientem daje `unlock=attach` albo `alt` zamiast `handoff`, albo Alt trafia na pulpit hosta | wpis „Wariant K2 przekazania foreground (ruch myszy przed Alt, `unlock=pointer`)” z AD-5 (`4ba52ad`: „K2 nie jest zbudowany, bo K1 przeszedł bramkę”) |
| RM5 | Zamknij w trakcie gry zostawia grę żywą na hoście albo kończy sesję przed odpowiedzią hosta | wpis „Zamknij Moonlighta: koniec `quit` dopiero po potwierdzonym anulowaniu sesji” (`MoonlightHost.StopSessionWithQuitAsync`, `QuitSettleTimeout`; `P10.13:129`) |
| RM6 | Dialog „Dodaj komputer” albo PIN parowania w UI Moonlighta nieosiągalne samym pilotem (`P10.10:313`) | wpis UX (Sally, potem build): ścieżka pilota do „Dodaj komputer” albo Action skrótu; poza zakresem, jeśli użytkownik uzna Ctrl+N za dopuszczalne |

### Odroczone, proponowane wpisy (nie blokują dostarczenia)

- **W1 (Sofia: wpis w tej epice przed zbiorczym odbiorem albo w epic-deploy-resilience; zalecane przed odbiorem z prawdziwym Plexem, bo odbiór chodzi tymi ścieżkami):** „Parytet NativeAppHost z MoonlightHost”.
  - Zakres:
    - sprawdzenie żywego procesu przed `Process.Start` (F1);
    - czekanie na okno z `startingTimeout`, liczone od komendy, z końcowym `FindWindow` (F2);
    - `ClientNotFound` dla brakującego `exe` i jeden `warn` (F4);
    - walidacja bezwzględnego `exe` (F8);
    - `KillTree` łapie `AggregateException` (F5);
    - walidacja `stoppingTimeout` ≥ StopBudget (F3);
    - `appStopped` bez `quit` dostaje `stage` zgodne z prawdą (F7);
    - zwalnianie `IHostProcess` (F9).
  - Opcjonalnie: podział `MoonlightHost.cs` na partiale (adopcja, stop).
  - Potem DW-319 (wspólna baza sesji) i F10.
- **W2 (Sofia, sweep następnej epiki, która zmienia kontrole hostów):** wspólne `Test-TcpPort`, `Get-WindowClass`, `Read-StandInEvents`, `Get-UnexpectedLogProblems`, `Get-Since`/`Get-Mark` w `MediaStation.Checks.psm1` (z `check-self-test-stubs.psd1`), podział `check-moonlight-host.ps1` na pliki kroków jak `check-netflix-dpad/` (A2, A4).

### Rekoncyliacja specyfikacji (proponowana, do zastosowania przez właściciela)

- **A-S1 (Sofia, `bmad-agent-po`):** przy zamknięciu epiki zmienić brzmienie Done when 2 tak, by odpowiadało zbudowanemu: „Zamknij kończy sesję przez `quit`: klient kończy się po odpowiedzi hosta albo po zniknięciu okna strumienia (kilka sekund), a gdy to nie nastąpi w 30 s, MediaStation sama zamyka klienta”. Dowód: `P10.13:116`, `:122`, `:129`; DW-309.
- **A-W1 (Winston):**
  - `ARCH:539` (AD-10, Moonlight) według 10.13;
  - `ARCH:274` (`back` dla `native`/`moonlight` według 10.2, `BackAction.cs`);
  - `ARCH:502` (host bez klienta: `Failed` z `ClientNotFound`/`WindowNotFound` i jednym `warn`, bez `Unavailable`; `E:55`, `P10.4:29`, `:36`, `:147`);
  - F6 (`_handoffFrom` czyszczony przez każdą komendę) do oceny przy AD-5.
  - `4ba52ad` tych miejsc nie objął.

### Rejestr i backlog (Sofia przy zamknięciu)

- Zamknąć jako zrobione albo nieaktualne:
  - DW-47 (Update Dev 10.12: „Do zamknięcia przez Sofię”);
  - DW-282 (to samo);
  - DW-266 (część startowa w 10.3 i 10.4, część „Zamykanie” w 10.6 i 10.13; ocena Sofii).
- Zamknąć jako zdublowane wpisy backlogu `story-moonlight-production-picks-sdl-window` i `bug-netflix-moonlight-start-without-host` (`E:52`; Open 3 Build leada).
- Nowy właściciel dla otwartych wpisów z właścicielem `epic-moonlight-native`: DW-40, DW-248, DW-304, DW-305, DW-307, DW-308, DW-312, DW-313, DW-314, DW-315, DW-317, DW-319, DW-320. DW-250 i DW-318 przeniósł już Winston do epic-deploy-resilience (`4ba52ad`); DW-316 i DW-249 są `done`.
- Nowe DW dla F1–F10, jeśli W1 nie powstanie od razu.

### Lekcje procesu

- **L1 (Smithy: `fp-e2e`, brief E2E w `fp-orchestrator`):** kontrola, która przechodzi przez wyjątek albo tolerancję (Alt w 10.5 #2, „sesja pierwszy raz widziana wyciszona” w 10.11 #2), zapisuje w werdykcie liczbę przypadków przepuszczonych wyjątkiem. Gdy przypadków przepuszczonych wyjątkiem jest więcej niż sprawdzonych naprawdę, werdykt nie może być `pass`. Oba przypadki złapał dopiero człowiek albo niezależny przegląd (`P10.5:178`, `P10.11:368-371`).
- **L2 (Sofia przy slicingu wpisu „Refactor sweep”):** zakres sweepu obejmuje kontrole `tools/`, które epika dodała, albo wprost je wyłącza z nowym właścicielem. 10.12 wyłączył `tools/` bez właściciela duplikacji (A2).
- **L3 (Build lead):** gdy host strumienia odpowiada, etap E2E uruchamia kontrole na prawdziwym kliencie, a każdy przebieg na stand-inie podaje powód (`P10.13:240`). Sekcje „Attempt N” idą tylko pod `## E2E checks`, w kolejności czasu.
- **A-O1 (Orchestrator):** decyzja o R5-A4 (2), czyli o kategorii `LiveDesktop` poza `merge_checks`, albo rozszerzenie reguły powtórek z `E:59` o komunikat „the control did not reach N characters” (A7). Bez tego kolejne scalenia na UM760 będą miały czerwony `dotnet test` do ręcznej oceny.

## Rekordy decyzji

Test z `acceptance-verdict.md`: decyzja trudna do odwrócenia, zaskakująca bez kontekstu, wynik prawdziwego kompromisu i nigdzie niezapisana. Poniżej dwie propozycje. Tryb bez nadzoru tylko je proponuje, więc nie zapisano żadnego pliku.

- **adr-moonlight-close-ends-on-host-answer-or-window-gone.** Kontekst: prawdziwy klient Moonlight 6.2.0 po `quit` nie kończy się sam (zostaje z oknem Qt „Połączenie przerwane”), więc Zamknij czekało zawsze 30 s (DW-309). Decyzja: odpowiedź hosta w logu `quit` kończy proces `quit`, a zniknięcie okna `SDL_app` (dwa odczyty) i 3 s `QuitSettleTimeout` kończą klienta etapem `quit`, z `graceful: false`; 30 s z `WM_CLOSE` zostaje rezerwą. Powód z planu: zabicie `quit` przed odpowiedzią hosta mogłoby zostawić grę na hoście (`P10.13:116`, `:129`; scalenie `59a29d8`). Miejsce: obok `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs`. Zatwierdzone: nie (tryb bez nadzoru). Uwaga: jeśli Winston uaktualni `ARCH:539` (A-W1), ADR jest zbędny.
- **adr-moonlight-without-client-is-failed-not-unavailable.** Kontekst: AD-10 zostawił tej epice pytanie, czy host bez klienta albo bez osiągalnego hosta strumienia ma iść w `Unavailable` (`ARCH:502`). Decyzja: `Failed` z kodem `ClientNotFound` albo `WindowNotFound`, jeden `warn` (`commandFailed`) i wyjście przez AppMenu, bez nowego stanu (`E:55`, `P10.4:29`, `:147`; scalenie `14efc6d`). Powód z planu: „bez nowego AD”, w zgodzie z AD-14; innego plan nie podaje. Zatwierdzone: nie. Uwaga: lepiej zapisać to w AD-10 (A-W1) niż osobnym ADR.

Nie przechodzą testu, bo są już zapisane w architekturze albo są odwracalne:
- K1, czyli przekazanie foreground przez `SW_MINIMIZE` (AD-5, `4ba52ad`);
- wspólna `InputInjectionQueue` (AD-9, `ARCH:460`);
- brak fallbacku AD-9 dla UI Moonlighta (odwracalne, `E:57-58`);
- `moonlightExe` w `settings.json` (10.3).

## Werdykt odbioru

**accepted-with-open-items.** Kryteria są zadeklarowane w pliku epiki (Done when 1–5). Werdykt maszynowy zapadł bez decyzji człowieka i nie jest odbiorem użytkownika.

- Wszystkie 13 wpisów są `done`, a `pending_tickets` jest puste.
- Każde Done when jest spełnione na UM760 w części, którą da się sprawdzić bez sprzętu i oprogramowania, których brak:
  - Done when 1 i 2 na prawdziwym kliencie, a Home na stand-inie;
  - Done when 4 na prawdziwym kliencie i prawdziwym Netflixie (adopcja i mikser);
  - Done when 5 dla UI Moonlighta.
- Done when 3 i część Plexa w Done when 5 mają tylko dowód zastępczy (Notatnik), bo Plex nie jest zainstalowany na UM760. Zgodnie z AGENTS.md („Acceptance and verification”) i decyzją użytkownika z 2026-11-24 idą one do zbiorczego odbioru, a nie do remediacji.
- Żadne ustalenie nie jest blokujące: F1 i F2 są `medium` i dotyczą restartu i wyścigu. Otwarte pozycje są nazwane i mają właściciela: remediacja warunkowa RM1–RM6, wpisy W1 i W2, rekoncyliacja A-S1 i A-W1, rejestr.
- Done when 2 jest spełnione w intencji. Jego literalne „po 30 s” opisuje dziś rezerwę, nie zwykłą ścieżkę (A-S1).
- Gdyby zbiorczy odbiór pokazał objaw którejś pozycji RM1–RM6, werdykt tej epiki zmienia się na `rejected` do czasu zbudowania tej pozycji.

## Lista odbioru (dla `fp-acceptance`, zbiorczy odbiór na UM760)

Decyzja użytkownika z 2026-11-24: ta epika nie ma osobnego odbioru, a te pozycje wchodzą do jednego planu odbioru na końcu inicjatywy. Przy każdej pozycji podano Done when, wpis DW i to, czego szuka asercja logu.

1. **Prawdziwy Plex (Done when 3).**
   - Instalacja Plex HTPC na UM760 i wpis `native` w `apps.json` z bezwzględnym `exe`.
   - Start z kafelka: `appWindowAttached`, bez `nativeStartFailed` (w szczególności bez `exitedBeforeWindow` przy żywym oknie, `P10.1:22`, RM1).
   - Back według polityki `back` wpisu (`home` albo klawisz VK, 10.2), Home wraca do ekranu głównego, Zamknij daje jedno `processExited`.
   - Restart MediaStation przy żywym Plexie: `adopted`, bez drugiej instancji. Pierwsze OK dopiero po końcu okna adopcji (F1).
2. **OSK nad Plexem (Done when 5, DW-248).**
   - Klawiatura nad pełnoekranowym Plexem: nakładka widoczna (RM2), fokus systemowy w Plexie (0 `oskWindowActivated`).
   - „pamiętniki wampirów” (małe litery, OSK nie ma Shift, `E:57`) samym pilotem w wyszukiwarce Plexa; grep logów dnia nie znajduje frazy.
   - Znaki i „Usuń” bez pola w Plexie (RM3); czy pole jest w osobnym oknie najwyższego poziomu (AD-9 „Nie wiadomo”, `4ba52ad`).
3. **UI Moonlighta samym pilotem (Done when 5).**
   - Dojście do „Dodaj komputer” bez Ctrl+N (M2a: strzałka w górę trafia w listę hostów, `P10.10:313`, RM6).
   - Wpisanie prawdziwego adresu hosta i PIN parowania (`P10.10:73-74`).
4. **Sesja gry i parowanie (Done when 1).**
   - Parowanie z hostem `alder`, start gry, obraz borderless bez zmiany trybu monitora.
   - Back trafia do gry jako Escape w grze, a nie na pulpit hosta.
5. **Home z pada i z pilota nad prawdziwym klientem (Done when 1, AD-5 K1).**
   - Co najmniej 10 cykli Home/OK/Back po graniu.
   - Asercja logu: `MinimizeWindow show=minimize` i `ShowShell unlock=handoff` w każdym cyklu, nigdy `alt` ani `attach`, zero Alt na pulpicie hosta. Przy objawie: RM4.
   - Powrót do tej samej sesji (to samo `hwnd`), `audioRuleApplied muted:true` po Home i `muted:false` po powrocie.
   - Home nad Netflixem z `minimizeNoActivate`.
   - Home w trybie shell przy dwóch aplikacjach w tle (F6).
   - Procedura: `T:60` (lista Winstona #2) i AD-5 „Nie zmierzone” (`4ba52ad`).
6. **Słyszalność (Done when 4, CAP-5).**
   - Na ucho, po przełączeniach Netflix ↔ Moonlight kafelkami i Home: słychać tylko aplikację na pierwszym planie.
   - Nowa sesja audio przy zmianie odcinka Netflixa (`P10.11:142`).
7. **Adopcja po restarcie (Done when 4).**
   - Pokaz: restart MediaStation przy żywym strumieniu daje `adopted`, `audioRuleApplied muted:true` i kafelek w `Background` (na maszynie już PASS, `P10.7:258`).
   - DW-308: klient uruchomiony z GUI Moonlighta nie jest adoptowany (świadoma granica, `E:60`); użytkownik ocenia, czy to wystarcza.
8. **Zamknij w trakcie gry (Done when 2).**
   - Zamknij kończy w ok. 4 s etapem `quit`, gra kończy się na hoście (sprawdzić na hoście, RM5), a shell jest na wierzchu.
   - DW-307: okno Qt procesu `quit` na wierzchu ok. 1,4 s; użytkownik ocenia, czy to dopuszczalne.
9. **TV i kilka monitorów (DW-40).**
   - Moonlight borderless na TV bez zmiany trybu.
   - Nakładka OSK nad Moonlightem i kioskiem na TV.
   - Wyłączenie i włączenie TV w trakcie sesji.
   - Drugi monitor, jeśli jest dostępny.
10. **Środek zaradczy DW-318** (AD-5 „Awaria MediaStation a wyciszenie zapamiętane przez Windows”, `4ba52ad`; do zbudowania w epic-deploy-resilience przed odbiorem).
    - Awaria MediaStation przy wyciszonym Moonlighcie albo Edge w tle, potem restart: `audioStaleMuteCleared`.
    - Edge uruchomiony poza MediaStation nie startuje wyciszony.
    - Przy twardym zabiciu: przyjęte ryzyko z AD-5.
11. **Kafelek Moonlighta bez klienta albo bez osiągalnego hosta (10.4).** Pokaz: czytelny `Failed`, jeden `warn`, Zamknij w kilka sekund.
12. **Home S10 nad `edge`, `moonlight` i pulpitem z fizycznym Home (DW-75).**

## Decyzje `(auto)` epiki (do potwierdzenia albo uchylenia przez użytkownika)

Najpierw te, które zmieniają zachowanie, przyjmują ryzyko albo przesuwają pracę.

**Notes epiki:**
- 2026-11-24, Sofia, inception: 12 wpisów, wszystkie `hitl = false`. Kontrole wymagające sprzętu, hosta albo Plexa są best-effort na stand-inie (`notepad.exe`, `SDL_app`) i idą do odbioru. Refinement pominięty (`E:50`).
- 2026-11-24, Sofia: kolejność budowy i tracer bullet (`E:51`). Bez zamykającego zestawu e2e (`E:52`). DW-249 u Winstona, DW-282 do wpisu 3, DW-266 do 4 i 6, DW-40 do 5 jako best-effort, TV do odbioru (`E:53`).
- 2026-11-24, Sofia i Plan 10.4: host bez klienta albo bez osiągalnego hosta strumienia daje `Failed` z `ClientNotFound`/`WindowNotFound` i jednym `warn`, bez nowego stanu (`E:54-55`).
- 2026-11-24, Dev 10.8: DW-301 to wada testu, nie produktu. Odstęp 10 ms zostaje. Reguła powtórek Build leada przy trzech komunikatach o foreground (`E:56`, `E:59`).
- 2026-11-24, Sofia, DW-309: Done when 2 dostaje wpis naprawczy 10.13 zamiast odbioru. DW-307 tylko w zakresie pierwszego planu. DW-308 zostaje otwarte bez wpisu (`E:60`).
- 2026-11-25, Plan i E2E 10.10: fallback AD-9 (tryb okna bez ramki) nie jest budowany, bo nakładka działa nad pełnoekranowym UI Moonlighta. Plex do odbioru. Frazy małymi literami (`E:57-58`).
- 2026-11-25, Plan i Dev 10.9: DW-250 bez zmiany portu `IForegroundTextSink`. Jedna kolejka `InputInjectionQueue`. `SimulateAlt` poza kolejką (DW-312) (`E:61`).
- 2026-11-24, Sofia, zamknięcie epic-osk: epika nie czeka na `epic-do-oceny`. Wpisy DW z epic-osk przeniesione tutaj (`E:46`, `E:49`).

**Build lead** (handoff, sesja `7e197266`):
- test Notatnika DW-301 traktowany jako niestabilny do czasu spike'a 10.8;
- 10.5: Alt przy Home do okna strumienia nie jest tolerowany w kontroli, sprawa poszła do Winstona;
- 10.7 i 10.9: przy `could-not-run` powtarzany jest tylko etap E2E; w 10.9 pierwszy plan ustawiony na Nimbalyst, gdy `GetForegroundWindow` zwracał 0;
- 10.8: konflikt w dokumentacji rozwiązany merge'em `master` w gałęzi ticketu;
- 10.10: po OK na wariancie fokus wraca na klawisz bazowy (`a9515c3`).

**Winston:**
- wpis 5: Home nie wysyła klawisza do opuszczanej aplikacji (`b504bab`); K1 przez `SW_MINIMIZE` i `unlock=handoff` z bramką G1–G3 (`e47607d`);
- zamknięcie epiki (`4ba52ad`): K2 nie jest zbudowany; DW-316 sprostowane; DW-249 przyjęte bez zmiany portu; DW-250 i DW-318 rozstrzygnięte i przeniesione do epic-deploy-resilience.

**Plany:**
- 10.1: `adopted` tylko w logu, adopcja tylko po bezwzględnej ścieżce `exe` (źródło F8);
- 10.3: ścieżka klienta to `moonlightExe` w `settings.json`;
- 10.13: odchylenia od planu, czyli `quit` ginie przy odpowiedzi hosta albo po okresie osiadania, a limit 30 s czeka jeszcze jeden odczyt (`P10.13:127-131`).

## Otwarte pytania

- Czy W1 (parytet `NativeAppHost`) ma powstać w tej epice przed zbiorczym odbiorem z prawdziwym Plexem? Retro to zaleca, ale nie blokuje. Decyzja należy do Orchestratora albo Sofii.
- Czy porażka testu Notatnika z A7 to nałożenie przebiegów (subagent przeglądu uruchamiał `Core.Tests` w tym samym czasie), czy nowa klasa niestabilności? Nie rozstrzygnięte: trzy powtórki były zielone.
- Gdzie ma być wpis remediacji, jeśli objaw RM1–RM6 pojawi się w zbiorczym odbiorze, a epika będzie już zamknięta? Retro zakłada nowy wpis w tej epice (wymaga ponownego otwarcia) albo wpis w epice odbioru.
- Kopia klucza rejestru klienta Moonlight `%TEMP%\mediastation-briefs\moonlight-registry-backup-build-lead.reg` (Open 4 Build leada) jest do usunięcia. Retro jej nie ruszało.

## Założenia

- Epika wskazana jawnie (`-H _bmad-output/initiative-mediastation-mvp/tickets/epic-moonlight-native`) i rozwiązana jako folder przez `tickets.py status <folder>`. `pending_tickets` jest puste, żaden wpis nie stoi na `built`.
- Maszyna to UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series` (polecenie z AGENTS.md uruchomione na starcie).
- Werdykt **accepted-with-open-items** wydany bez decyzji człowieka. Ocena retro: część Plexa (Done when 3 i 5) oraz część sprzętowa idą do zbiorczego odbioru zgodnie z decyzją użytkownika z 2026-11-24 i z AGENTS.md, więc nie obniżają werdyktu do `rejected`. Gdyby Orchestrator albo użytkownik uznali brak dowodu z prawdziwym Plexem za niespełnienie kryterium, werdykt byłby `rejected` do czasu odbioru.
- Zakres ostatniego planu (10.12) kończy się na HEAD `b440d3d` (wywnioskowany). `4ba52ad` jest poza zakresem i czytany tylko jako stan architektury i rejestru.
- Ustalenia F1–F10 pochodzą z sesji przeglądu (subagent z `bmad-review`), która sprawdziła je w kodzie. F1 i F2 sprawdziłem sam (`NativeAppHost.cs:32`, `:312-345`; `MoonlightHost.cs:346-356`; `Orchestrator.Startup.cs`). F3–F10 przyjąłem z raportu ze źródłami: są `low` i nie są podstawą remediacji.
- Mapa dowodów z planów pochodzi z subagenta, który przeczytał wszystkie 13 planów. Sprawdziłem u źródła: `P10.5:485-515`, `P10.13:106-131`, `P10.13:204`, `:240`, `P10.11:368-371`, `P10.1:22`, `T:60`, `ARCH:160`, `:274`, `:502` i `:539` na `b440d3d`. Jedno twierdzenie subagenta odrzuciłem: AD-5 nie jest nieaktualny, bo K1 dopisał `4ba52ad`.
- Każda pozycja w „Action items” i oba rekordy decyzji to propozycje. Poza tym dokumentem nic nie zostało zastosowane ani zapisane: żaden status, plan, wpis, plik architektury ani rejestr nie był zmieniany.
