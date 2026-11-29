---
epic: epic-moonlight-native, epic-deploy-resilience, epic-netflix-player
type: acceptance-plan
machine: UM760
base_head: 02b08683
created: 2026-11-29
status: executed
mode: quick
verdict: accepted
---

# Zbiorczy odbiór epik 10, 11 i 13 na UM760: plan

Jeden odbiór trzech epik inicjatywy `initiative-mediastation-mvp`: `epic-moonlight-native` (10), `epic-deploy-resilience` (11) i `epic-netflix-player` (13). Decyzja użytkownika z 2026-11-24: te epiki nie mają odbioru per epika. Wszystkie wpisy są `done`. Żadna epika nie jest odebrana ani zamknięta.

Plan przygotowano 2026-11-29 w trybie PREPARE, bez nadzoru. Nic nie biegło na żywo: bez aplikacji, bez Edge, bez konta Netflix. Maszyna przygotowania: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, czyli UM760. `base_head` to `02b08683` (czyste drzewo). Kod epik kończy się na `2163ea57`; późniejsze commity to tylko dokumenty i skille.

Nazwa pliku: `fp-acceptance` każe pisać plan jednej epiki jako `<folder epiki>/epic-<slug>-um760-acceptance.md`. Ten plan obejmuje trzy foldery, więc leży w `tickets/` pod nazwą z briefu.

**Kolejność przebiegu.** Najpierw bramki (G), bez użytkownika. Potem epika 13 (N), epika 10 (M) i na końcu epika 11 (D). Epika 11 jest ostatnia, bo instaluje produkt, zmienia zadanie Task Scheduler i restartuje Windows.

## Co odbieramy

- **Epika 13, odtwarzacz Netflixa pilotem.** Pilot dochodzi do każdej kontrolki odtwarzacza i jej panelu. ↓ pokazuje pasek z ringiem. OK otwiera panel. Back cofa krok po kroku. Nakładka „Czy nadal oglądasz?” ma pierwszeństwo przed przyciskiem pominięcia. Przed epiką ↓ otwierało od razu panel dźwięku i napisów.
- **Epika 10, Moonlight i aplikacje natywne.** Moonlight i Plex startują z kafelka i wracają na ekran główny. Sesja gry przeżywa Home i restart MediaStation. Słychać tylko aplikację na pierwszym planie. Klawiatura ekranowa działa nad UI Moonlighta i nad Plexem.
- **Epika 11, wdrożenie i odporność.** MediaStation instaluje się skryptem i startuje po zalogowaniu. Po awarii wraca sama i przejmuje żywe aplikacje. Hotfix drivera nie wymaga reinstalacji. Nowa wersja przychodzi z GitHub Releases jednym OK na Home. Zepsuta wersja sama wraca do poprzedniej.
- **Dlaczego teraz.** To ostatnie epiki MVP. Po odbiorze Sofia zamyka epiki, a inicjatywa może się zamknąć. Bez odbioru projekt nie ma dowodu z prawdziwym pilotem, prawdziwym Plexem, restartem Windows i prawdziwym release'em.
- **Poza zakresem.** HDR i tryby obrazu, D-pad w Plexie, OSK w sesji strumienia, autologowanie, polityka Windows Update.
- **Co znaczy „accepted”.** Projekt przyjmuje te funkcje jako MVP. Otwarte wpisy DW zostają w backlogu z nowym właścicielem.

## Pokaz

Segmenty w kolejności przebiegu. W trybie `auto` agent mówi i steruje. Użytkownik naciska tylko to, co dowodzi urządzenia (pilot, pad, mysz pilota).

1. **Bramki na HEAD (G1–G5).** Agent uruchamia żywe kontrole Netflixa i OSK sam. Użytkownik nie musi patrzeć. Wynik: lista czerwonych kroków; tylko znane czerwone są dozwolone.
2. **Pasek kontrolek odtwarzacza (N1–N9).** Użytkownik pilotem: ↓, ←/→, ↑/↓, OK na panelach, Back, trzymana strzałka na osi, suwak głośności, wyjście i powrót. Pytanie na końcu: „Czy pilot doszedł do każdej kontrolki i panelu?”.
3. **Nakładki i przycisk pominięcia (N10–N11).** Tylko gdy Netflix je pokaże. Pytanie: „Czy ring stał na nakładce albo na przycisku pominięcia?”.
4. **Klawiatura: seria „Usuń” myszą pilota (N12).** Użytkownik przytrzymuje „Usuń” i wyjeżdża kursorem z okna.
5. **Pomiary na koncie (N13–N15).** Tylko za zgodą użytkownika, każdy osobno.
6. **Moonlight: gra, Home, Zamknij (M1–M8).** Użytkownik gra, naciska Home z pada i z pilota, wraca, zamyka. Pytania: „Czy gra żyła po powrocie?”, „Czy słychać było tylko aplikację na pierwszym planie?”.
7. **Plex z kafelka i klawiatura nad Plexem (M9–M12).** Tylko gdy Plex HTPC jest zainstalowany.
8. **UI Moonlighta samym pilotem (M13), kafelek bez hosta (M14), TV (M15), Home S10 (M16).**
9. **Instalacja i restart Windows (D1–D6).** Agent instaluje, użytkownik restartuje i loguje się. Pytanie: „Czy ekran główny był bez dotyku?”.
10. **Awaria i powrót (D7–D8), hotfix drivera (D9).** Agent zabija proces dziecka. Użytkownik pilotem wybiera „Uruchom ponownie”.
11. **Nowa wersja i rollback (D10–D12).** Agent stosuje N+1, potem zepsutą N+2.
12. **Release i przycisk aktualizacji (D13–D14).** Tylko po decyzji użytkownika o tagu.
13. **Hook i DPI (D15–D16), sprzątanie (Z1).**

## Źródła

- Pliki epik (Done when, Notes): `epic-moonlight-native/epic-moonlight-native.md` (DW 1–5), `epic-deploy-resilience/epic-deploy-resilience.md` (DW 1–7), `epic-netflix-player/epic-netflix-player.md` (DW 1–9, ostateczny z 13.4).
- Retro: `epic-moonlight-native-retrospective.md` („Lista odbioru” 1–12, RM1–RM6), `epic-deploy-resilience-retrospective.md` („Lista odbioru” 1–15, RW1–RW3), `epic-netflix-player-retrospective.md` („Lista odbioru”, warunki 1–3, pozycje 1–10).
- Rejestr: `_bmad-output/initiative-mediastation-mvp/deferred-work.md`, otwarte wpisy z `owner` tych epik albo `owner: zbiorczy odbiór na UM760`.
- Kontrole: `tools/check-*.ps1`; procedura hotfixu `docs/driver-hotfix.md`; paczka `docs/release.md`.
- Inwentarz logu: `A inventory` nie zna przebiegu na `2163ea5`. Asercje stoją na najnowszym zalogowanym buildzie `8c0a83f` (Dev 13.13, 2026-11-29). Wpisy spoza tego przebiegu są wzięte z kodu (Uwagi, „Niesprawdzone wpisy”).
- Wzór tonu: `epic-osk/epic-osk-um760-acceptance-3.md`.

## Legenda

- `A` = `uv run .claude/skills/fp-acceptance/scripts/acceptance.py`
- `PS` = `powershell -NoProfile -ExecutionPolicy Bypass -File`
- `LOGS` = `--logs "%LOCALAPPDATA%\MediaStation\logs\mediastation-*.jsonl"`
- `F` = `--forbid-level warn,error`
- `EXE` = `src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe`
- `<HEAD7>` = krótki HEAD z P0.2. `<moon>` = id kafelka Moonlighta (`moonlight-pc`), `<plex>` = id kafelka Plexa z `apps.json`.
- Okno asercji: `--since "row:<wiersz>" --plan <ten plan>` albo `A mark` tuż przed krokiem.
- Kod 0 kontroli to pass. „Znany czerwony” to krok z wpisem DW w kolumnie Assertion: kontrola może skończyć się kodem 1, gdy każdy problem przebiegu należy do znanych czerwonych tego wiersza. Każdy inny problem to fail.

## Przygotowanie

| # | Krok | Oczekiwane |
|---|---|---|
| P0.1 | `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"` | `MEDIASTATION`, `F7BSI`, `EliteMini Series`: UM760. Inna maszyna: stop, pytanie do użytkownika. |
| P0.2 | `git status --porcelain`, `git rev-parse --short HEAD` na `master`. | Czyste drzewo. HEAD zapisany jako `<HEAD7>` (`02b08683` albo nowszy master). |
| P0.3 | `dotnet restore tests/MediaStation.Core.Tests`, potem `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` (DW-362: publish buduje projekt testów). | Kod 0. `EXE` ma datę z dzisiaj. |
| P0.4 | `dotnet test --filter "Category!=Desktop"` raz. W `web/`: `npm ci`, `npm run contracts`, `npm run typecheck`, `npx vitest run`. | Kod 0 wszędzie. |
| P0.5 | Samotesty: `PS tools/check-netflix-dpad.ps1 -SelfTest`, `PS tools/check-netflix-pause.ps1 -SelfTest`, `PS tools/check-smoke.ps1 -SelfTest`, `PS tools/check-osk-netflix.ps1 -SelfTest`, `PS tools/check-supervise.ps1 -SelfTest`, `PS tools/check-dpad-verdict.ps1`. | Kod 0 każdy. |
| P0.6 | Kopia `%LOCALAPPDATA%\MediaStation\config\` do folderu poza data rootem (DW-322, DW-349: `check-moonlight-host` i `check-moonlight-return` piszą `apps.json` i `settings.json` użytkownika). | Kopia istnieje. Z1 ją przywraca. |
| P0.7 | Sprzęt i oprogramowanie: pilot G20S Pro z myszą, pad, TV (jeśli jest), klient Moonlight 6.2 z `moonlightExe` w `settings.json`, host `alder` włączony i sparowany, Plex HTPC z wpisem `native` i bezwzględnym `exe` w `apps.json`. | Lista: co jest, czego nie ma. Wiersz bez sprzętu ma wynik `not-applicable` z powodem. |
| P0.8 | Brak `MediaStation.exe` i `msedge.exe` z `profiles\netflix` w procesach. Zadanie `MediaStation-PauseMeasure` niezarejestrowane. | Pusto. |
| P0.9 | `A say "Zaczynamy odbiór." --voice "pl-PL"`, `A overlay start --lang pl`. | Głos słychać. Nakładka jest na ekranie. |
| P0.10 | Decyzje użytkownika przed D13–D14: push mastera (`origin/master` stoi na `37c4012`), tag testowy, prawdziwy nowszy release. | Odpowiedź zapisana. Bez zgody D13 i D14 są `not-applicable: decyzja użytkownika`. |

## Scenariusze

Wiersze G to blok „pierwszy bieg żywych bramek na HEAD”. Żywe kontrole są wyłączone od 2026-11-29 (`live_checks` w `_bmad/custom/fp-lead-core.toml`). Odbiór jest poza tym przełącznikiem, ale kontrole uruchamia tylko ta sesja i tylko za zgodą użytkownika na start odbioru. Nowy czerwony krok poza znanymi w G1–G4 zmienia werdykt epiki 13 na `rejected` (retro epiki 13, „Werdykt odbioru”).

| # | Scenariusz | Actor | Oczekiwane | Assertion | Kind | Done when |
|---|---|---|---|---|---|---|
| G1 | Bramka D-pada Netflixa na HEAD | agent | Kontrola przechodzi albo czerwone są tylko znane kroki. | `PS tools/check-netflix-dpad.ps1`. Pass: kod 0, albo każdy problem to krok 14 z prefiksem `watch-keys-paused-left:` (DW-156, wykluczenie po prefiksie DW-373) albo krok 16 `inputHookReregistered` (DW-369). `watch-keys-r5:` i `watch-keys-next-late:` nigdy nie są wykluczone. Zapisz rekord `watch-keys-r5` (`checked`, DW-371) jako pomiar. | pass/fail z pomiarem | E13:1–4, 7, 8 |
| G2 | Bramka pauzy Netflixa na HEAD | agent | Pauza, powrót i zamknięcie z `/watch` działają. | `PS tools/check-netflix-pause.ps1`. Pass: kod 0, albo czerwone tylko krok 8e `page-error-hidden` (DW-255) i krok 9b `closeReady` (DW-230). Zapisz przyczynę 9b z rekordu `close-watch`. | pass/fail z pomiarem | E13:7, 8 |
| G3 | Smoke Netflixa i kody wyjścia | agent | `--smoke netflix` daje kod 0 na kopii profilu; trzy błędy startu mają osobne kody. | `PS tools/check-smoke.ps1`. Pass: kod 0 (kroki 1–5, w tym `CdpUnavailable`, `PortInUse`, `ProfileInUse`, kod 3 przy drugiej instancji, 2 przebiegi na żywo). Zapisz, czy biegła sonda `probe-slow-netflix.mjs` (DW-186). | pass/fail | E13:8, E11:4 |
| G4 | Klawiatura nad Netflixem na HEAD | agent | OSK nad polem i bez pola na `search`; pole dostaje fokus. | `PS tools/check-osk-netflix.ps1`. Pass: `VERDICT PASS` (linie `KNOWN RED` z DW dozwolone). Kroki 1b i 5b: `A check --since "row:G4" --plan <plan> LOGS --expect "msg=oskFieldGained:>=1" --expect "msg=pageTextFocus,data.active=true:>=1"` (DW-299, DW-375). | pass/fail | E13:8, E10:5 |
| G5 | Krok 4 kontroli ekranów Netflixa | agent | Zapis, co krok 4 `title-closing` widzi dziś. | `PS tools/check-netflix-screens.ps1`. Wynik kroku 4 (DW-229) zapisany. Werdykt całej kontroli tylko zapisany. | pomiar | E13:8 |
| N0 | Start produktu z HEAD | agent | MediaStation startuje z builda P0.3, ekran główny gotowy. | `A launch EXE --ready "msg=snapshotPublished" LOGS`, `A focus --pid <pid>`, potem `A check --since "row:N0" --plan <plan> LOGS --expect "msg=start,data.version~=<HEAD7>:1" --expect "msg=shellReady:>=1" F --allow "msg=appIconMissing"` | pass/fail | E13:8 |
| N1 | Tytuł z „Kontynuuj oglądanie” | user-hardware | Użytkownik pilotem: kafelek Netflix, profil, karta z rzędu „Kontynuuj oglądanie”, OK. Odtwarzacz gra. | `A wait --since <mark> LOGS --for "msg=pageScreen,data.name=watch" --keys "OK"` | pass/fail | E13:1 |
| N2 | ↓ pokazuje pasek z ringiem | user-hardware | Pasek kontrolek z ringiem na play/pauzie albo na ostatnio użytej kontrolce. | `A wait --since <mark> LOGS --for "msg=action,data.source=remote,data.kind=down" --keys "↓"` | pass/fail | E13:1 |
| N3 | Ruch po pasku | observation | ←/→ po rzędzie bez zawijania. ↑/↓ między osią czasu a rzędem. Bez ringu: wstecz, zgłoś problem, −10 s, +10 s, pełny ekran. | Użytkownik ocenia. Dowód: `A check --since "row:N2" --plan <plan> LOGS --expect "msg=action,data.source=remote:>=4"` | obserwacja | E13:1 |
| N4 | OK i panele, Back krok po kroku | observation | OK otwiera panele odcinków i prędkości (najechanie) oraz dźwięku i napisów (klik). Back: panel → przycisk → schowany pasek → poprzednia strona. Agent nie wybiera pozycji paneli. | Użytkownik ocenia. Dowód: `--expect "msg=action,data.source=remote,data.kind=back:>=3"` w oknie wiersza. | obserwacja | E13:2, 3 |
| N5 | Suwak głośności | observation | ↑/↓ na suwaku zmienia tylko głośność odtwarzacza o 10 %. ←/→ i OK nic nie robią. Poza paskiem ↑/↓ głośności nie zmieniają. Głośność Windows bez zmian. | Użytkownik ocenia (słuch i suwak Windows). | obserwacja | E13:5 |
| N6 | Chowanie paska | observation | Bez klawisza pasek znika po 5 s, ring najpóźniej po 6 s. Przy otwartym panelu pasek zostaje. | Użytkownik ocenia (zegar agenta na nakładce). | obserwacja | E13:6 |
| N7 | Trzymana strzałka na osi czasu | user-hardware | Pozycja przesuwa się równo, bez przyspieszenia. W rzędzie przycisków trzymanie nic nie robi. | `A wait --since <mark> LOGS --for "msg=pageActionDelivered,data.repeat=true:>=3" --keys "→ (trzymaj)"`. Wymaga Core z polem `repeat` (build z P0.3, nie hotfix). | pass/fail | E13:6 |
| N8 | Wyjście, powrót, J5, pamięć kontrolki | observation | Home przy pasku albo panelu, potem powrót: pauza bez paska, panelu i ringu; OK wznawia. J5 przez pasek. Następny odcinek zachowuje pamięć kontrolki; inny tytuł i przeładowanie ją czyszczą (następny odcinek wybiera tylko użytkownik). | Użytkownik ocenia. Dowód: `--expect "msg=action,data.source=remote,data.kind=home:>=1" --expect "msg=pagePauseResult:>=1"` w oknie wiersza. | obserwacja | E13:7 |
| N9 | Lista sezonów i odcinków (DW-374) | observation | OK na „wstecz” panelu odcinków i na sezonie: widać jedną listę, ring stoi na widocznej pozycji. | Użytkownik ocenia i wybiera pozycje sam. | obserwacja | E13:2 |
| N10 | Nakładka i przycisk pominięcia naraz (DW-219, DW-134) | observation | Ring i OK należą do nakładki. Gdy obie nie wystąpią: `not-applicable`. | Użytkownik ocenia. | obserwacja | E13:4 |
| N11 | Prawdziwy przycisk pominięcia czołówki (DW-371) | observation | Przycisk pokazany przed pierwszym klawiszem dostaje ring. Rekord `watch-keys-r5` z G1 ma `checked: true` albo wiersz jest `not-applicable`. | Użytkownik ocenia; G1 daje rekord. | obserwacja | E13:4 |
| N12 | Seria „Usuń” myszą pilota (DW-339) | user-hardware | Użytkownik otwiera OSK, przytrzymuje „Usuń” myszą pilota, wyjeżdża kursorem z okna, puszcza poza oknem. Kasowanie kończy się przy wyjściu kursora. | `A wait --since <mark> LOGS --for "msg=oskPointerApplied,data.deleted=true:>=1"`; potem okno od puszczenia: `A check --since <mark-po-wyjściu> LOGS --allow-empty --expect "msg=oskPointerApplied,data.deleted=true:0"` | pass/fail | E13 (CAP-9) |
| N13 | Prawdziwy ekran `limit` (DW-86) | observation | Tylko za zgodą użytkownika: dwa inne strumienie konta, potrzeba trzeciego. Zapis ekranu i `pageScreen`. | Użytkownik decyduje i ocenia. Bez zgody: `not-applicable: brak zgody`. | pomiar | E13 (rejestr) |
| N14 | Inny profil konta (DW-87) | observation | Tylko za zgodą: zmienia ostatnio używany profil konta. Zapis `pageScreen` po wyborze. | Jak N13. | pomiar | E13 (rejestr) |
| N15 | Profil z PIN-em (DW-88) | observation | Tylko za zgodą i gdy konto ma taki profil. Zapis, co robi OK pod nakładką PIN. | Jak N13. | pomiar | E13 (rejestr) |
| M1 | Audio przez kafelki, kontrola | agent | Przełączenia Netflix ↔ Moonlight wyciszają tło. | `PS tools/check-audio-tiles.ps1`. Pass: `VERDICT PASS`. | pass/fail | E10:4 |
| M2 | Moonlight host, kontrola z prawdziwym klientem | agent | Zamknij przez `quit` poniżej 30 s; M2/M3 z hostem `alder`. | Tylko po P0.6. `PS tools/check-moonlight-host.ps1`. Pass: kod 0; M1 i M10 przez `quit` poniżej 30 s; w M2/M3 dokładnie 2 `warn` (`commandFailed` i `appStateChanged` do `failed`, DW-175). | pass/fail | E10:2 |
| M3 | Gra z kafelka, borderless | user-hardware | Użytkownik: kafelek Moonlighta, OK. Gra na pełnym ekranie, tryb monitora bez zmiany. | `A wait --since <mark> LOGS --for "msg=appWindowAttached,data.appId=<moon>,data.class=SDL_app"` | pass/fail | E10:1 |
| M4 | Back trafia do gry | observation | Back z pilota działa w grze jak Escape, nie na pulpicie hosta. | Użytkownik ocenia na ekranie i na hoście. | obserwacja | E10:1 |
| M5 | Home z pada i pilota, 10 cykli | user-hardware | Home, OK na kafelku, gra. 10 razy, z pada i z pilota. Ta sama sesja po każdym powrocie. | `A wait --since <mark> LOGS --for "msg=windowCommand,data.type=ShowShell,data.unlock=handoff:>=10"`; potem `A check --since <mark> LOGS --expect "msg=windowCommand,data.type=MinimizeWindow,data.show=minimize:>=10" --expect "msg=windowCommand,data.unlock=alt:0" --expect "msg=windowCommand,data.unlock=attach:0" --expect "msg=audioRuleApplied,data.muted=true:>=10"`. Objaw `alt` albo `attach`: RM4. | pass/fail | E10:1 |
| M6 | Słyszalność Netflix ↔ Moonlight | observation | Po przełączeniach kafelkami i Home słychać tylko aplikację na pierwszym planie. Nowy odcinek Netflixa też jest cichy w tle. | Użytkownik ocenia słuchem. | obserwacja | E10:4 |
| M7 | Adopcja Moonlighta po restarcie MediaStation | agent | Agent zamyka MediaStation przy żywej grze i startuje ją znowu. Gra żyje, kafelek w tle, dźwięk gry wyciszony. Pierwsze OK dopiero po końcu okna adopcji. | `A close --pid <pid>`, `A launch EXE --ready "msg=snapshotPublished" LOGS`, potem `A check --since <mark> LOGS --expect "msg=appWindowAttached,data.appId=<moon>,data.adopted=true:1" --expect "msg=audioRuleApplied,data.muted=true:>=1"`. DW-308 (klient z GUI nie jest adoptowany): użytkownik ocenia w Uwagach. | pass/fail | E10:4 |
| M8 | Zamknij w trakcie gry | user-hardware | Użytkownik: AppMenu kafelka, „Zamknij”. Po około 4 s shell na wierzchu. Gra kończy się na hoście (RM5). Okno Qt `quit` na około 1,4 s (DW-307): użytkownik ocenia. | `A wait --since <mark> LOGS --for "msg=appStopped,data.stage=quit"`; potem `A check --since <mark> LOGS --expect "msg=moonlightQuitTimedOut:0"` | pass/fail | E10:2 |
| M9 | Plex z kafelka, Back, Home, Zamknij | user-hardware | Plex startuje. Back działa według polityki `back`. Home wraca na ekran główny. Zamknij daje jedno wyjście procesu. Bez Plexa: `not-applicable`. | `A wait --since <mark> LOGS --for "msg=appWindowAttached,data.appId=<plex>"`; potem `A check --since <mark> LOGS --expect "msg=nativeStartFailed:0" --expect "msg=processExited,data.appId=<plex>:1"`. Objaw `exitedBeforeWindow` przy żywym oknie: RM1. | pass/fail | E10:3 |
| M10 | Adopcja Plexa po restarcie | agent | Restart MediaStation przy żywym Plexie, szybkie OK: jedna instancja Plexa. | `A close`, `A launch EXE ...`, potem `A check --since <mark> LOGS --expect "msg=appWindowAttached,data.appId=<plex>,data.adopted=true:1" --expect "msg=appLaunch,data.appId=<plex>:0"` | pass/fail | E10:3 |
| M11 | OSK nad Plexem | user-hardware | Klawiatura nad pełnoekranowym Plexem (RM2). Użytkownik wpisuje pilotem „pamiętniki wampirów” w wyszukiwarce. Fokus zostaje w Plexie. Log bez frazy. | `A wait --since <mark> LOGS --for "msg=oskActionApplied:>=19"`; potem `Select-String -Path "$env:LOCALAPPDATA\MediaStation\logs\mediastation-*.jsonl" -Pattern 'pamiętniki','wampir'` daje 0 trafień. | pass/fail | E10:5 |
| M12 | OSK bez pola w Plexie (DW-248) | observation | Znaki i „Usuń” bez pola nie cofają ekranu i nie uruchamiają skrótu (RM3). W oknie logowania Plexa OSK się zamyka. | Użytkownik ocenia. Dowód: `--expect "msg=oskClosed,data.reason=targetLost"` w oknie wiersza, gdy okno logowania wystąpi. | obserwacja | E10:5 |
| M13 | UI Moonlighta samym pilotem | observation | Użytkownik dochodzi do „Dodaj komputer” bez Ctrl+N (RM6). Wpisuje adres hosta i PIN parowania przez OSK. | Użytkownik ocenia. | obserwacja | E10:5 |
| M14 | Kafelek Moonlighta bez osiągalnego hosta | user-hardware | Użytkownik wyłącza host `alder`, potem OK na kafelku. Kafelek pokazuje błąd. Zamknij kończy w kilka sekund. | `A wait --since <mark> LOGS --for "msg=appStateChanged,data.appId=<moon>,data.to=failed"`; potem `A check --since <mark> LOGS --expect "msg=commandFailed,data.appId=<moon>:1" F --allow "msg=commandFailed" --allow "msg=appStateChanged,data.to=failed"` | pass/fail | E10 (AD-10) |
| M15 | TV i drugi ekran (DW-40) | observation | Moonlight borderless na TV bez zmiany trybu. OSK nad Moonlightem i kioskiem na TV. TV wyłączony i włączony w trakcie sesji. Bez TV: `not-applicable`. | Użytkownik ocenia. | obserwacja | E10:1, 5 |
| M16 | Home S10 z fizycznym Home (DW-75) | user-hardware | Home z pilota nad `edge`, `moonlight` i pulpitem daje ekran główny. | `PS tools/check-home-s10.ps1` (kontrola sama prowadzi użytkownika). Pass: kod 0. | pass/fail | E10:1 |
| D1 | Instalacja w izolacji, kontrola | agent | Paczka, instalacja do katalogu wersji, zadanie, supervisor. Bez ręcznego restore (RM1). | `PS tools/check-install.ps1`. Pass: `VERDICT PASS`. | pass/fail | E11:1 |
| D2 | Aktualizacja w izolacji, kontrola | agent | Przycisk, pobranie, handoff, zła suma, brak sieci. | `PS tools/check-update.ps1`. Pass: `VERDICT PASS`. | pass/fail | E11:7 |
| D3 | Supervisor w izolacji, kontrola | agent | Restart, handoff, rollback, bieg L zielony (RM2). | `PS tools/check-supervise.ps1`, potem `PS tools/check-supervise.ps1 -Netflix`. Pass: `VERDICT PASS` w obu; w `-Netflix` znany czerwony krok 14 bieg H2 `pauseResolved {outcome: timeout}` (DW-363). | pass/fail | E11:2, 6 |
| D4 | Hotfix w izolacji, kontrola | agent | Podmiana drivera i „Uruchom ponownie”. | `PS tools/check-hotfix-driver.ps1`. Pass: kod 0. | pass/fail | E11:3 |
| D5 | Prawdziwa instalacja N | agent | Agent buduje paczkę N i instaluje ją do `%LOCALAPPDATA%\Programs\MediaStation`. Zadanie `MediaStation` ma jeden wyzwalacz „at logon” i akcję `<N>\MediaStation.exe --supervise`. | `PS tools/package.ps1 -Version 0.9.1 -OutDir $env:TEMP\acc`, `PS tools/install.ps1 -Package <zip 0.9.1>`; potem `Get-ScheduledTask MediaStation` (jeden trigger, akcja z `--supervise`, bez limitu czasu). | pass/fail | E11:1 |
| D6 | Restart Windows | user-hardware | Użytkownik restartuje Windows i loguje się. Ekran główny bez dotyku. | `A wait --since <mark przed restartem> LOGS --timeout 600 --for "msg=start,data.version~=0.9.1" --for "msg=superviseChildStarted" --for "msg=readySignaled"`; `data.args` wpisu `start` supervisora zawiera `--supervise` | pass/fail | E11:1 |
| D7 | Zabicie dziecka przy Netflixie i Moonlighcie | agent | Netflix gra, Moonlight w tle. Agent zabija proces dziecka. Supervisor startuje nowe dziecko po około 1 s. Netflix i Moonlight są przejęte, bez nowego startu. | `taskkill /PID <dziecko> /F`; potem `A check --since <mark> LOGS --expect "msg=supervisorChildExited:1" --expect "msg=appAdopted:>=1" --expect "msg=appWindowAttached,data.appId=<moon>,data.adopted=true:1" --expect "msg=appLaunch:0"` | pass/fail | E11:2 |
| D8 | Wyciszenie po awarii (DW-318) | agent | Po D7 aplikacje nie zostają wyciszone przez pamięć Windows. Mikser nie pokazuje wyciszonego `msedge.exe` ani `Moonlight.exe`. | `A check --since "row:D7" --plan <plan> LOGS --expect "msg=audioStaleMuteCleanup:>=1" --expect "msg=audioStaleMuteCleared:>=1"`; mikser: zrzut `A screenshot`. | pass/fail | E11:2 |
| D9 | Hotfix drivera pilotem | user-hardware | Agent podnosi `driverVersion` w `manifest.json` drivera Netflixa w `<N>\page\` (kroki 5–7 `docs/driver-hotfix.md`, tylko manifest). Użytkownik: Home, długie OK na kafelku Netflix, „Uruchom ponownie”. Ten sam katalog wersji i supervisor. | `A wait --since <mark> LOGS --for "msg=pageHello,data.driverVersion~=hotfix.1"`; potem `A check --since <mark> LOGS --expect "msg=superviseChildStarted:0"`. Rollback hotfixu: krok 11 procedury. | pass/fail | E11:3 |
| D10 | Ręczne N+1 nad N | agent | Agent rozpakowuje paczkę 0.9.2 do `<InstallRoot>\0.9.2\` i stosuje ją. Ekran główny nowej wersji. Netflix i Moonlight przejęte. Nowy supervisor żyje 5 min. Zadanie wskazuje 0.9.2. | `<N>\MediaStation.exe --apply-version <InstallRoot>\0.9.2`; `A check --since <mark> LOGS --expect "msg=superviseHandoff:1" --expect "msg=start,data.version~=0.9.2:>=1" --expect "msg=appAdopted:>=1"`; po 5 min: proces supervisora 0.9.2 żyje, `Get-ScheduledTaskInfo MediaStation` ma `LastTaskResult` 0, akcja wskazuje 0.9.2 (DW-356, DW-357; objaw: RW1). Wylogowanie i logowanie: start 0.9.2. | pass/fail | E11:6 |
| D11 | Zepsuta N+2 wraca sama | agent | Agent stosuje 0.9.3 bez `index.html` shella (jak bieg X `check-supervise`). Po 3 nieudanych startach wraca 0.9.2 z przejęciem. Config bez błędów przed próbą (R1). | `A check --since <mark> LOGS --expect "msg=superviseRollback:1" --expect "msg=superviseRolledBack:1" --expect "msg=start,data.version~=0.9.2:>=1"`; `rejected-versions.json` zawiera 0.9.3. | pass/fail | E11:6 |
| D12 | Restart w okresie próbnym (DW-328) | observation | Restart Windows tuż po handoffie gubi rollback. Użytkownik ocenia, czy przyjmuje to ryzyko. Brak zgody: RW2. | Użytkownik decyduje. | obserwacja | E11:6 |
| D13 | Tag testowy i GitHub Release | agent | Tylko po decyzji P0.10. Prerelease z dwoma assetami; exe z paczki raportuje wersję z tagu. Potem release usunięty. | `git push origin master`, `git tag v0.0.0-test.1`, `git push origin v0.0.0-test.1`; `gh release view v0.0.0-test.1` (zip i `.sha256`); exe z zipa: `--version` = `0.0.0-test.1`; `gh release delete v0.0.0-test.1 --cleanup-tag --yes`. | pass/fail | E11:5 |
| D14 | Przycisk aktualizacji z prawdziwym release'em | user-hardware | Tylko po decyzji P0.10: nowszy release (nie prerelease). Przycisk na Home. Użytkownik: ↑ z rzędu zakładek, OK. Nowa wersja na ekranie głównym, bez przycisku. Bez nowszego release'u przycisku nie ma. Nie naciskać OK w trakcie dobowego sprawdzenia (R6). | `A wait --since <mark> LOGS --timeout 900 --for "msg=updateDownload" --for "msg=updateStaged" --for "msg=applyUpdate"`; potem `A check --since <mark> LOGS --expect "msg=superviseHandoff:1"`. Bez release'u: `--expect "msg=updateCheckNoUpdate:>=1"`. | pass/fail | E11:7 |
| D15 | Hook przy trzymanym klawiszu (11.15) | user-hardware | Użytkownik trzyma klawisz pilota i blokuje sesję (Win+L), potem odblokowuje. Hook wraca, następny klawisz działa. | `A wait --since <mark> LOGS --for "msg=inputHookReregistered,data.reason=silentHold:1" --for "msg=action,data.source=remote"` | pass/fail | E11 (DW-333) |
| D16 | Okno OSK przy innym DPI i na TV (DW-359, DW-337) | observation | Panel OSK na monitorze shella, w skali tego monitora. Klik myszą pilota z drganiem daje znak. Bez drugiego ekranu: `not-applicable`. | Użytkownik ocenia. | obserwacja | E11 (rejestr) |
| Z1 | Sprzątanie | agent | Po `A close`: brak `MediaStation.exe` i `msedge.exe` z `profiles\netflix`. Config z P0.6 przywrócony. Prawdziwa instalacja i zadanie zostają albo są usunięte według decyzji użytkownika. | `Get-CimInstance Win32_Process` dla obu nazw: 0 procesów; porównanie `config\` z kopią P0.6. | pass/fail | — |

## Uwagi

- **Funkcje pokazane tylko wstrzykniętym wejściem.** Brak: wiersze pilota, pada i myszy pilota są `user-hardware` albo `observation`. Wiersze `agent` prowadzą kontrole, start i zamknięcie.
- **Przed każdym OK nad Netflixem** agent sprawdza `pageScreen` ekranu, na który OK ma działać. Niespełniony warunek zatrzymuje wiersz. Następnego odcinka i pozycji paneli nie wybiera agent (Notes epiki 13, 2026-11-27).
- **Pytania** tylko przy zamkniętej klawiaturze i w stanie neutralnym, zwykłym tekstem.
- **Niesprawdzone wpisy logu** (z kodu, nie z logu builda `8c0a83f`): `appStopped` (`data.stage`), `appWindowAttached` `data.adopted`, `superviseHandoff`, `superviseRollback`, `superviseRolledBack`, `superviseChildStarted`, `supervisorChildExited`, `readySignaled`, `updateDownload`, `updateStaged`, `applyUpdate`, `updateCheckNoUpdate`, `audioStaleMuteCleared`, `appAdopted`, `nativeStartFailed`, `commandFailed` (obecny w buildzie `34df77d`), `pageRingRecovered`. Pierwszy wiersz, który ich używa, sprawdza pole w logu; złe pole to błąd planu, nie fail produktu.
- **`repeat` i `ringRecovered`** przychodzą tylko z wydaniem Core, nie z hotfixem drivera (retro 13, A2a). Ten plan biegnie na buildzie z HEAD, więc oba są w buildzie.
- **DW-308.** Klient uruchomiony z GUI Moonlighta nie jest przejmowany po restarcie. Użytkownik ocenia przy M7, czy ta granica wystarcza.
- **Obserwacje bramek** (zapis bez werdyktu): DW-126 i DW-150 (zabłąkane klawisze), DW-151 (`pageRingRecovered` po przerysowaniu), DW-165, DW-364 i DW-365 (sondy), `foregroundDenied` w kroku 13 D-pada.
- **Remediacja warunkowa.** Objaw z kolumny Assertion (RM1–RM6 epiki 10, RW1–RW3 epiki 11) zmienia werdykt tej epiki na `rejected` do czasu wpisu naprawczego.
- **Decyzje `(auto)` do uchylenia** (jedna linia każda):
  - E10 (Sofia, 2026-11-24): fallback AD-9 (okno bez ramki) nie jest budowany, bo nakładka działa nad pełnoekranowym UI Moonlighta.
  - E10 (Plan 10.4): host bez klienta albo hosta daje `Failed` z jednym `warn`, bez nowego stanu.
  - E10 (Sofia, DW-309): Zamknij kończy się po odpowiedzi hosta albo zniknięciu okna, 30 s to tylko rezerwa.
  - E10 (Sofia): DW-308 zostaje otwarte bez wpisu, jako świadoma granica.
  - E10 (Dev 10.9): jedna kolejka wstrzyknięć `InputInjectionQueue`; `SimulateAlt` poza nią (DW-312).
  - E10 (Winston, AD-5): wariant K2 przekazania foreground nie jest zbudowany.
  - E11 (Winston `d582b88`): data root `%LOCALAPPDATA%\MediaStation`, mutex globalny; `startUrl` tylko https.
  - E11 (11.2): backoff 1–30 s; trwała awaria restartuje się bez końca.
  - E11 (11.11): gotowość dziecka zastępuje próg 60 s; handoff bez breakaway z joba (DW-356).
  - E11 (11.12): okres próbny tylko z `--rollback-to`; restart w nim gubi rollback (DW-328).
  - E11 (11.15): cisza hooka 3 s; klawisz bez typematic trzymany ponad 3 s daje fałszywe trafienie.
  - E11 (Sofia): F3–F9 z retro epiki 10 bez właściciela.
  - E11 (11.20): werdykt `pass` mimo czerwonego `check-supervise` na HTTP 403 GitHuba.
  - E13 (Sally, 13.2): pasek chowa się po 5 s bez klawisza.
  - E13 (Winston, 13.3): AD-1 bez zmian; `repeat` w `action`; fakt `ringRecovered`.
  - E13 (13.5 D1): obcy pokazany przycisk na `watch` to nakładka przerywająca.
  - E13 (13.9 D2): pamięć kontrolki ma klucz `seriesId ?? videoId`.
  - E13 (Sofia, 2026-11-27): bramki D-pada i pauzy biegną bez osobnej zgody na kontrolę pauzy (DW-299).
  - E13 (Ticket lead 13.13): etap weryfikacji wyłączony w trakcie wpisu.

## Kryterium odbioru

- **Muszą przejść:** G1–G4 (z nazwanymi znanymi czerwonymi), N0, N1, N2, N7, N12, M1–M3, M5, M7, M8, D1–D11, Z1.
- **Mogą być `not-applicable` z powodem:** M9–M12 (bez Plexa), M15 i D16 (bez TV albo drugiego ekranu), N10, N11 (Netflix nie pokazał), N13–N15 (bez zgody), D13 i D14 (bez decyzji o tagu i release'ie), M14 (host nie do wyłączenia).
- **Obserwacje:** N3–N6, N8–N11, M4, M6, M12, M13, M15, D12, D16. Decyduje słowo użytkownika.
- **Decyzje, nie porażki:** D12 (ryzyko DW-328), M8 (okno DW-307), M7 (granica DW-308), M13 (Ctrl+N dopuszczalne albo nie, RM6).
- **Werdykt per epika.** Każda epika dostaje osobne „accepted” albo „not accepted”: 13 z wierszy G i N, 10 z wierszy M (i G4), 11 z wierszy D (i G3).
- „Accepted” epiki znaczy: Sofia może ją zamknąć, a jej otwarte wpisy DW dostają nowego właściciela.

## Wyniki

| # | Result | Evidence |
|---|---|---|
| P0 | | |
| G1 | | |
| G2 | | |
| G3 | | |
| G4 | | |
| G5 | | |
| N0 | | |
| N1 | | |
| N2 | | |
| N3 | | |
| N4 | | |
| N5 | | |
| N6 | | |
| N7 | | |
| N8 | | |
| N9 | | |
| N10 | | |
| N11 | | |
| N12 | | |
| N13 | | |
| N14 | | |
| N15 | | |
| M1 | | |
| M2 | | |
| M3 | | |
| M4 | | |
| M5 | | |
| M6 | | |
| M7 | | |
| M8 | | |
| M9 | | |
| M10 | | |
| M11 | | |
| M12 | | |
| M13 | | |
| M14 | | |
| M15 | | |
| M16 | | |
| D1 | | |
| D2 | | |
| D3 | | |
| D4 | | |
| D5 | | |
| D6 | | |
| D7 | | |
| D8 | | |
| D9 | | |
| D10 | | |
| D11 | | |
| D12 | | |
| D13 | | |
| D14 | | |
| D15 | | |
| D16 | | |
| Z1 | | |

## Szybki odbiór, 2026-11-29, HEAD `cc7685e9`, UM760

Użytkownik wybrał tryb szybki (2026-11-29). Użytkownik sam uruchamia aplikację i sam klika. Agent niczego nie pokazuje, nie naciska i nie uruchamia na żywo. Werdyktem jest raport użytkownika. Plan interaktywny wyżej zostaje bez zmian jako źródło szczegółów (wiersze G, N, M, D). Build: `dotnet restore tests/MediaStation.Core.Tests`, potem `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, kod 0, `MediaStation.exe` z 2026-11-29 13:01, HEAD `cc7685e9` (kod epik = `2163ea57`). Start: `src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe`.

| # | Funkcja | Jak ma działać | Jak sprawdzić | Done when |
|---|---|---|---|---|
| Q1 | Żywe bramki na HEAD (opcjonalne, ok. 1 h) | Kontrole kończą się kodem 0 albo czerwone są tylko znane kroki: krok 14 `watch-keys-paused-left:` (DW-156), krok 16 `inputHookReregistered` (DW-369), krok 8e (DW-255), krok 9b (DW-230). | Bez uruchomionej MediaStation, po kolei: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1`, to samo z `check-netflix-pause.ps1`, `check-smoke.ps1`, `check-osk-netflix.ps1`. Podaj kod wyjścia i linie problemów każdej. | E13:8, E11:4 |
| Q2 | Pasek kontrolek odtwarzacza | ↓ na grającym odcinku pokazuje pasek z ringiem na play/pauzie. ←/→ przesuwają ring po przyciskach, bez zawijania. ↑/↓ przenoszą ring między osią czasu a przyciskami. Wstecz, zgłoś problem, −10 s, +10 s i pełny ekran nie mają ringu. | Netflix z kafelka, karta z „Kontynuuj oglądanie”, OK. Pilotem: ↓, potem ←/→ do końca rzędu w obie strony, potem ↑ i ↓. | E13:1 |
| Q3 | Panele i Back | OK otwiera panel kontrolki: odcinki, prędkość, dźwięk i napisy. Back zamyka panel i stawia ring na przycisku. Następny Back chowa pasek. Dopiero trzeci Back wychodzi z odtwarzacza. | Na pasku OK na każdym z tych przycisków. W panelu ↑/↓. Potem Back, Back, Back. Pozycji z panelu odcinków nie wybieraj, chyba że chcesz zmienić odcinek. | E13:2, 3 |
| Q4 | Głośność | Na suwaku głośności ↑/↓ zmienia głośność odtwarzacza o 10 %. ←/→ i OK nic nie robią. Poza paskiem ↑/↓ nie zmieniają głośności. Głośność Windows bez zmian. | Ring na ikonie głośności, OK albo ↑, potem ↑/↓ kilka razy. Schowaj pasek i naciśnij ↑/↓. | E13:5 |
| Q5 | Chowanie paska i trzymana strzałka | Bez klawisza pasek i ring znikają po ok. 5 s. Przy otwartym panelu pasek zostaje. Trzymana → na osi czasu przewija równo, bez przyspieszenia. Trzymana strzałka w rzędzie przycisków nic nie robi. | Pokaż pasek, odczekaj 6 s. Otwórz panel, odczekaj 6 s. Ring na osi czasu, trzymaj → 3 s. | E13:6 |
| Q6 | Wyjście, powrót i pamięć kontrolki | Home przy pasku albo panelu, potem powrót na kafelek: film na pauzie, bez paska i ringu. OK wznawia. Następne ↓ stawia ring na ostatnio użytej kontrolce. Inny tytuł albo przeładowanie strony czyści tę pamięć. | Ring np. na napisach, Home, OK na kafelku Netflixa, OK, ↓. Potem inny tytuł i ↓. | E13:7 |
| Q7 | Panel odcinków, nakładki, pominięcie czołówki | W panelu odcinków po OK na „wstecz” albo na sezonie widać jedną listę z ringiem na widocznej pozycji (DW-374). Gdy Netflix pokaże „Czy nadal oglądasz?” i przycisk pominięcia naraz, ring i OK są na nakładce (DW-219). Przycisk „Pomiń czołówkę” pokazany przed pierwszym klawiszem dostaje ring (DW-371). | Panel odcinków, OK na sezonie i na „wstecz”. Nakładki i czołówki: tylko gdy wystąpią same; inaczej napisz „nie wystąpiło”. | E13:2, 4 |
| Q8 | Klawiatura ekranowa nad Netflixem | Seria „Usuń” z przytrzymanego przycisku myszy pilota kończy się, gdy kursor wyjdzie z okna klawiatury albo gdy puścisz przycisk poza oknem (DW-339). Przycisk Klawiatura na wyszukiwaniu bez pola daje fokus polu wyszukiwania (DW-299). | Na wyszukiwaniu Netflixa przycisk Klawiatura, wpisz kilka liter. Myszą pilota przytrzymaj „Usuń”, wyjedź z okna, puść. | E13 (CAP-9) |
| Q9 | Pomiary na koncie (tylko jeśli chcesz) | DW-86: ekran limitu przy trzecim strumieniu. DW-87: inny profil konta. DW-88: profil z PIN-em. | Każdy osobno, jeśli się zgadzasz. Napisz, co pokazał ekran. Bez zgody: „pomijam”. | rejestr E13 |
| Q10 | Gra przez Moonlight | Kafelek Moonlighta startuje grę na pełnym ekranie, bez zmiany trybu monitora. Back z pilota działa w grze jak Escape. | Host `alder` włączony. OK na kafelku Moonlighta, w grze Back. | E10:1 |
| Q11 | Home w trakcie gry i dźwięk | Home z pada i z pilota chowa grę i pokazuje ekran główny. OK na kafelku wraca do tej samej sesji. Na Home gra jest wyciszona. Po przełączeniu Netflix ↔ Moonlight kafelkami słychać tylko aplikację na pierwszym planie. Na pulpicie hosta nie ma Alt. | 10 razy: Home, OK na kafelku (raz pad, raz pilot). Potem Netflix i Moonlight na zmianę z kafelków. | E10:1, 4 |
| Q12 | Restart MediaStation przy grze | Po zamknięciu i ponownym starcie MediaStation gra żyje, kafelek jest w tle, gra jest wyciszona. OK wraca do tej samej gry. Klient uruchomiony z GUI Moonlighta nie jest przejmowany (DW-308): oceń, czy to wystarcza. | Przy grze w tle zamknij MediaStation (`taskkill /IM MediaStation.exe`), uruchom znowu, OK na kafelku. | E10:4 |
| Q13 | Zamknij w trakcie gry | AppMenu kafelka, „Zamknij”: po ok. 4 s ekran główny. Gra kończy się na hoście. Okno Qt może mignąć na ok. 1,4 s (DW-307): oceń, czy to dopuszczalne. | Długie OK na kafelku Moonlighta, „Zamknij”. Sprawdź host `alder`. | E10:2 |
| Q14 | Plex z kafelka | Plex startuje z kafelka. Back i Home wracają na ekran główny. „Zamknij” kończy Plexa. Restart MediaStation przy żywym Plexie i szybkie OK nie dają drugiego Plexa. | Wymaga Plex HTPC i wpisu w `apps.json`. Bez Plexa napisz „brak Plexa”. | E10:3 |
| Q15 | Klawiatura nad Plexem i UI Moonlighta | Klawiatura jest widoczna nad pełnoekranowym Plexem. Fraza „pamiętniki wampirów” wpisana samym pilotem trafia do wyszukiwarki Plexa. W UI Moonlighta dojdziesz pilotem do „Dodaj komputer” i wpiszesz adres i PIN. Fokus zostaje w aplikacji. | Plex: wyszukiwarka, przycisk Klawiatura, wpisz frazę. Moonlight: UI klienta, dojdź do „Dodaj komputer” bez klawiatury komputera. | E10:5 |
| Q16 | Kafelek Moonlighta bez hosta | Przy wyłączonym hoście kafelek pokazuje czytelny błąd. „Zamknij” kończy go w kilka sekund. | Wyłącz `alder`, OK na kafelku Moonlighta, potem „Zamknij”. | E10 (AD-10) |
| Q17 | TV i drugi ekran (jeśli jest) | Moonlight na TV bez zmiany trybu. Klawiatura nad Moonlightem i ekranem głównym na TV, w skali tego ekranu. Wyłączenie i włączenie TV w trakcie sesji nie psuje obrazu. | Tylko z TV. Bez TV napisz „brak TV”. | E10:1, 5; DW-40, DW-359 |
| Q18 | Instalacja i start po zalogowaniu | Skrypt instaluje wersję do katalogu wersji i rejestruje zadanie „MediaStation” at logon. Po restarcie Windows i zalogowaniu ekran główny pojawia się sam. | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/package.ps1 -Version 0.9.1 -OutDir $env:TEMP\acc`, potem `powershell -NoProfile -ExecutionPolicy Bypass -File tools/install.ps1 -Package <zip z poprzedniego kroku>`. Restart Windows, zaloguj się, nic nie dotykaj. | E11:1 |
| Q19 | Powrót po awarii | Zabicie procesu dziecka: po ok. 1 s wraca ekran główny. Netflix i Moonlight w tle są przejęte, bez nowego startu. W mikserze Windows nic nie zostaje wyciszone na stałe (DW-318). | Zainstalowana wersja, Netflix gra, Moonlight w tle. `taskkill /F /PID <pid dziecka>` (dziecko to `MediaStation.exe` bez `--supervise` w linii poleceń). Sprawdź mikser. | E11:2 |
| Q20 | Hotfix drivera | Zmieniony plik drivera w `page\` zainstalowanej wersji działa po „Uruchom ponownie” z AppMenu, bez reinstalacji. | Według `docs/driver-hotfix.md`, kroki 5–9: zmień tylko `driverVersion` w `page\drivers\netflix\manifest.json` na `0.9.1-hotfix.1`. Pilotem: Home, długie OK na kafelku Netflix, „Uruchom ponownie”. W logu `pageHello` ma nowe `driverVersion`. | E11:3 |
| Q21 | Nowa wersja ręcznie i rollback | N+1 nad N: ekran główny nowej wersji, Netflix przejęty; po 5 min nowy supervisor żyje, zadanie wskazuje nową wersję. Zepsuta N+2: po 3 nieudanych startach sama wraca N+1. Restart Windows tuż po zmianie wersji gubi rollback (DW-328): oceń, czy przyjmujesz to ryzyko. | Paczka 0.9.2 rozpakowana do `%LOCALAPPDATA%\Programs\MediaStation\0.9.2`, potem `<katalog 0.9.1>\MediaStation.exe --apply-version %LOCALAPPDATA%\Programs\MediaStation\0.9.2`. Dla N+2: paczka 0.9.3 bez `index.html` shella, tak samo. | E11:6 |
| Q22 | Release i przycisk aktualizacji (twoja decyzja) | Tag `v<semver>` daje GitHub Release z zipem i `.sha256`. Przy nowszym release na ekranie głównym jest przycisk „Zaktualizuj”. Jedno OK kończy się nową wersją, bez przycisku. Bez nowszego release przycisku nie ma. | Tylko jeśli chcesz opublikować release: push mastera, tag (`v0.0.0-test.1` sprawdza sam workflow; przycisk wymaga wersji bez sufiksu). Na Home ↑ z rzędu zakładek, OK. Bez decyzji napisz „pomijam”. | E11:5, 7 |

Kryterium szybkiego odbioru: każda epika dostaje osobny werdykt użytkownika. Epika 13 z punktów Q1–Q9, epika 10 z Q10–Q17, epika 11 z Q18–Q22. Punkt bez sprzętu, bez zgody albo bez decyzji to `n/a` z powodem, nie porażka. Porażka punktu daje nowy wpis w `deferred-work.md` i wpis naprawczy. „Accepted” pozwala Sofii zamknąć epikę.

| # | Result | Evidence |
|---|---|---|
| Q1 | accepted (2026-11-29, HEAD cc7685e9) user: przeklikał aplikację na szybko i akceptuje dostarczone; punkt bez osobnego raportu | user: "Wiesz co, przeklikałem aplikację na szybko i ja akceptuję to, co jest dostarczone." |
| Q2 | accepted (2026-11-29, HEAD cc7685e9) user: przeklikał aplikację na szybko i akceptuje dostarczone; punkt bez osobnego raportu | user: "Wiesz co, przeklikałem aplikację na szybko i ja akceptuję to, co jest dostarczone." |
| Q3 | accepted (2026-11-29, HEAD cc7685e9) user: przeklikał aplikację na szybko i akceptuje dostarczone; punkt bez osobnego raportu | user: "Wiesz co, przeklikałem aplikację na szybko i ja akceptuję to, co jest dostarczone." |
| Q4 | accepted (2026-11-29, HEAD cc7685e9) user: przeklikał aplikację na szybko i akceptuje dostarczone; punkt bez osobnego raportu | user: "Wiesz co, przeklikałem aplikację na szybko i ja akceptuję to, co jest dostarczone." |
| Q5 | accepted (2026-11-29, HEAD cc7685e9) user: przeklikał aplikację na szybko i akceptuje dostarczone; punkt bez osobnego raportu | user: "Wiesz co, przeklikałem aplikację na szybko i ja akceptuję to, co jest dostarczone." |
| Q6 | accepted (2026-11-29, HEAD cc7685e9) user: przeklikał aplikację na szybko i akceptuje dostarczone; punkt bez osobnego raportu | user: "Wiesz co, przeklikałem aplikację na szybko i ja akceptuję to, co jest dostarczone." |
| Q7 | accepted (2026-11-29, HEAD cc7685e9) user: przeklikał aplikację na szybko i akceptuje dostarczone; punkt bez osobnego raportu | user: "Wiesz co, przeklikałem aplikację na szybko i ja akceptuję to, co jest dostarczone." |
| Q8 | accepted (2026-11-29, HEAD cc7685e9) user: przeklikał aplikację na szybko i akceptuje dostarczone; punkt bez osobnego raportu | user: "Wiesz co, przeklikałem aplikację na szybko i ja akceptuję to, co jest dostarczone." |
| Q9 | accepted (2026-11-29, HEAD cc7685e9) user: przeklikał aplikację na szybko i akceptuje dostarczone; punkt bez osobnego raportu | user: "Wiesz co, przeklikałem aplikację na szybko i ja akceptuję to, co jest dostarczone." |
| Q10 | accepted (2026-11-29, HEAD cc7685e9) user: przeklikał aplikację na szybko i akceptuje dostarczone; punkt bez osobnego raportu | user: "Wiesz co, przeklikałem aplikację na szybko i ja akceptuję to, co jest dostarczone." |
| Q11 | accepted (2026-11-29, HEAD cc7685e9) user: przeklikał aplikację na szybko i akceptuje dostarczone; punkt bez osobnego raportu | user: "Wiesz co, przeklikałem aplikację na szybko i ja akceptuję to, co jest dostarczone." |
| Q12 | accepted (2026-11-29, HEAD cc7685e9) user: przeklikał aplikację na szybko i akceptuje dostarczone; punkt bez osobnego raportu | user: "Wiesz co, przeklikałem aplikację na szybko i ja akceptuję to, co jest dostarczone." |
| Q13 | accepted (2026-11-29, HEAD cc7685e9) user: przeklikał aplikację na szybko i akceptuje dostarczone; punkt bez osobnego raportu | user: "Wiesz co, przeklikałem aplikację na szybko i ja akceptuję to, co jest dostarczone." |
| Q14 | accepted (2026-11-29, HEAD cc7685e9) user: przeklikał aplikację na szybko i akceptuje dostarczone; punkt bez osobnego raportu | user: "Wiesz co, przeklikałem aplikację na szybko i ja akceptuję to, co jest dostarczone." |
| Q15 | accepted (2026-11-29, HEAD cc7685e9) user: przeklikał aplikację na szybko i akceptuje dostarczone; punkt bez osobnego raportu | user: "Wiesz co, przeklikałem aplikację na szybko i ja akceptuję to, co jest dostarczone." |
| Q16 | accepted (2026-11-29, HEAD cc7685e9) user: przeklikał aplikację na szybko i akceptuje dostarczone; punkt bez osobnego raportu | user: "Wiesz co, przeklikałem aplikację na szybko i ja akceptuję to, co jest dostarczone." |
| Q17 | accepted (2026-11-29, HEAD cc7685e9) user: przeklikał aplikację na szybko i akceptuje dostarczone; punkt bez osobnego raportu | user: "Wiesz co, przeklikałem aplikację na szybko i ja akceptuję to, co jest dostarczone." |
| Q18 | accepted (2026-11-29, HEAD cc7685e9) user: przeklikał aplikację na szybko i akceptuje dostarczone; punkt bez osobnego raportu | user: "Wiesz co, przeklikałem aplikację na szybko i ja akceptuję to, co jest dostarczone." |
| Q19 | accepted (2026-11-29, HEAD cc7685e9) user: przeklikał aplikację na szybko i akceptuje dostarczone; punkt bez osobnego raportu | user: "Wiesz co, przeklikałem aplikację na szybko i ja akceptuję to, co jest dostarczone." |
| Q20 | accepted (2026-11-29, HEAD cc7685e9) user: przeklikał aplikację na szybko i akceptuje dostarczone; punkt bez osobnego raportu | user: "Wiesz co, przeklikałem aplikację na szybko i ja akceptuję to, co jest dostarczone." |
| Q21 | accepted (2026-11-29, HEAD cc7685e9) user: przeklikał aplikację na szybko i akceptuje dostarczone; punkt bez osobnego raportu | user: "Wiesz co, przeklikałem aplikację na szybko i ja akceptuję to, co jest dostarczone." |
| Q22 | accepted (2026-11-29, HEAD cc7685e9) user: przeklikał aplikację na szybko i akceptuje dostarczone; punkt bez osobnego raportu | user: "Wiesz co, przeklikałem aplikację na szybko i ja akceptuję to, co jest dostarczone." |

Werdykt użytkownika (2026-11-29, HEAD `cc7685e9`, UM760): **accepted** dla epic-moonlight-native, epic-deploy-resilience i epic-netflix-player. Słowa użytkownika: „Wiesz co, przeklikałem aplikację na szybko i ja akceptuję to, co jest dostarczone.”
