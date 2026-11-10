---
epic: epic-netflix-stabilization
date: 2026-11-10
verdict: accepted-with-open-items
criteria: declared
headless: true
---

# Retrospektywa: epic-netflix-stabilization

Maszyna: **UM760** (host `MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`; komenda z AGENTS.md, 2026-11-10). Tu uruchomione: `tickets.py status`, git, `git_evidence.py` (10 zakresów), `bmad-review` (soczewki adversarial, edge-case, verification-gap) na diffie epiki, odczyt folderów dowodów w `%LOCALAPPDATA%\MediaStation\logs` i jeden żywy `tools/check-smoke.ps1 -Publish` na `master` `6b291b9`. Tryb headless: bez rozmowy zespołu (faza 3), werdykt z samych dowodów, założenia w sekcji Assumptions.

## Epic summary

Epika: `_bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-stabilization`, 10 wpisów, wszystkie `status done`, `state done` (`tickets.py status`, 2026-11-10). `pending_tickets` puste, żaden wpis nie stoi na `built`. Baseline epiki `e10706e`, koniec `6b291b9` (HEAD, ostatni commit epiki: rejestr DW). 44 commity, 10 merge'y (10 zmierzonych), 96 plików kodu poza `_bmad-output`, +7508/−696.

| Ref | Tytuł (skrót) | Zakres planu | Commity | Kod +/− | Merge / done |
|---|---|---|---|---|---|
| 12.1 | smoke stoi na `/browse` (`navigationStuck`) | `e10706e..e731234` | 4 | +1080/−79 | `4e5f8b7` / `e731234` |
| 12.2 | kontrola pauzy: `restore` −1947,91 s | `e731234..d86b9b3` | 4 | +190/−60 | `e897b80` / `d86b9b3` |
| 12.3 | adopcja kiosku na nowej karcie | `d86b9b3..5d2710a` | 4 | +1302/−86 | `4b6b6d9` / `5d2710a` |
| 12.4 | brak faktów `playback` na `/watch` z adresu | `5d2710a..3f3d259` | 7 | +391/−86 | `bdf87ff` / `194d874` |
| 12.5 | pozycja po wybudzeniu (AC4, bez kodu) | `3f3d259..69e838f` | 4 | 0 | `a8aaec3` / `d371355` |
| 12.6 | AudioRouter `0x88890004` | `69e838f..f7cef6e` | 3 | +159/−4 | `f819b39` / `f7cef6e` |
| 12.7 | restart z `Failed` bez ostrzeżeń | `f7cef6e..0c34cda` | 3 | +410/−69 | `49bb380` / `0c34cda` |
| 12.8 | `screen search` (AC4, bez kodu) | `0c34cda..c5dd506` | 3 | 0 | `4022d19` / `c5dd506` |
| 12.9 | panel dźwięku i napisów pilotem (W1–W10) | `c5dd506..bfaa4d6` | 5 | +2603/−132 | `b6fa3de` / `3f950f7` |
| 12.10 | refactor sweep | `bfaa4d6..6b291b9` (do HEAD, wywnioskowany) | 7 | +1373/−180 | `81bc0ec` / `09fc8a9` |

Kolejność baseline'ów potwierdzona `git merge-base --is-ancestor` (każdy jest przodkiem następnego). Zakresy zawierają commity spoza swojego wpisu: `956606b` (DW-168/DW-166) i `3f3d259` (doc 12.5) w zakresie 12.4, `bfaa4d6` (doc 12.10) w zakresie 12.9, `6b291b9` (rejestr) w 12.10; przypisanie idzie po zakresie, ten nadmiar nie zmienia widoków.

Inwentarz dowodów:
- Dostępne: plik epiki, `tickets.toml`, 8 plików bug, 10 planów (każdy z `baseline_revision`), rejestr `deferred-work.md` (DW-156, DW-161–DW-187), poprzednie retro `epic-netflix-dpad-retrospective.md`, foldery dowodów żywych kontroli z 2026-11-09 i 2026-11-10 (smoke 13, pauza 19, D-pad 5, adopcja 4, restart 2, reload 1, e2e 3, tracer 1, sondy 12.1/12.4/12.5/12.6, sonda panelu 2).
- Brak: logów sesji agentów (transkrypcje Nimbalyst nie były czytane), więc lekcje procesu biorą się tylko z planów i commitów. Wygenerowane `web/contracts` są poza repo: zgodność AD-16 sprawdzona przez rekord C# i `ContractJson.cs`, nie przez co-change w git.
- Niezależne przeglądy (osobna sesja „Review”): 12.1, 12.2, 12.4, 12.9, 12.10. Bez nich: 12.3 (risk `high`), 12.5, 12.6, 12.7, 12.8 (tylko przegląd w budowie).

## Findings

Dyspozycje: **fix now** = remediacja przed odbiorem (sekcja Action items, N1–N4), **defer** = do rejestru przez Sofię, **accept** = odchylenie przyjęte, zapisane, żeby kolejne retro go nie zgłaszały. Ustalenia z soczewek oznaczone „potwierdzone” sprawdziłem w źródle na `6b291b9`; „prawdopodobne” wymagają żywych warunków.

### F1. Uzgodnienie ze specyfikacją (Requirements, Done when)

- **F1.1 R1 / Done when 1, smoke**: zielony na końcowym kodzie. `smoke-evidence-20261110-181848` (ten przebieg, `6b291b9`, exe sha256 `6A6621A3…6DFB`): kod 0, dwa kolejne przebiegi żywe z kodem 0, bramka profilu **pokazana** w przebiegu 1 i pominięta w 2. Wcześniej `smoke-evidence-20261110-132920` (kod 0, sprzed łatek A14/A15 przeglądu 12.10). Luka „bramka `shown` bez żywego dowodu” z 12.1 (plan 12.1, l.204) jest zamknięta tym przebiegiem i przebiegiem `132920`. Dyspozycja: accept.
- **F1.2 R1 / Done when 1, kontrola pauzy**: jeden przebieg z kodem 0 na końcowym kodzie kontroli (`netflix-pause-evidence-20261110-152127`, plan 12.10 l.317, `problems []`). Poprzedni przebieg (`-133137`) miał kod 1 (DW-169, wykluczony z nazwą, skutek DW-183). Drugi przebieg nie był uruchamiany (decyzja Orchestratora 2026-11-10 (auto), DW-166: ograniczyć przesuwanie pozycji na koncie); daje go S2 odbioru. Uwaga: folder `152127` skończył się o 15:26:51Z, a commit łatek `338ed5f` jest z 15:30:19Z; plan mówi „po łatkach przeglądu”, więc przebieg szedł na niescommitowanym drzewie z łatkami; sha kodu nie jest zapisany (Assumptions). Dyspozycja: defer do S2 odbioru.
- **F1.3 R1, porażka nazywa ekran i krok**: spełnione przez 12.1 (`actionResult`, `OK targets on that screen`, plan 12.1 l.109) i DW-163 (12.10). Accept.
- **F1.4 R2 / Done when 2**: testy (30 `ForeignDocument_*`, 71 `MatchPattern`) i `check-browserhost-adopt.ps1` PASS (`browserhost-adopt-evidence-20261109-180758`, `-182326`: `adoptionProbed {foreign, navigate}`, jedno `pageNavigated`). Żywa kontrola szła na niezalogowanym profilu kontroli, nie na `netflix`; `about:blank` tylko w testach. Kontrola adopcji nie była powtórzona po 12.7 i 12.10, choć oba dotknęły powiązanego kodu i skryptów (`check-browserhost-restart.ps1` zmieniony w 12.10, DW-143, bez żywego przebiegu). Dyspozycja: defer do S29–S31 odbioru.
- **F1.5 R3 / Done when 3, `/watch` z adresu**: spełnione: Vitest (18 czerwonych na baseline), `netflix-pause-evidence-20261109-184900` (20 `pagePlayback` przed 9c2; baseline `-183321` miał 0), `netflix-playback-evidence-20261109-191517`. Accept.
- **F1.6 R3 / Done when 3, pozycja po wybudzeniu**: zamknięte ścieżką AC4 (12.5) bez zmiany kodu i **bez Vitestu**, którego Done when 3 wymaga; dowód to odczyt S26–S27 i `netflix-pause-evidence-20261109-192708` (|−3,71| s ≤ 15 s). Przewinięcie 461,7 → 1225,1 s w S27 ma nieznanego sprawcę; `querySelector('video')` bierze pierwszy element (plan 12.5 l.63, l.156). Dyspozycja: defer do S27 odbioru; rekoncyliacja specyfikacji (A3).
- **F1.7 R5 / Done when 3**: zamknięte ścieżką AC4 (12.8): `pageScreen search` w S9 padło po końcu okna logu (DW-158), żywy D-pad daje `search` 163 ms po wpisaniu (`netflix-dpad-evidence-20261110-082434`). Klauzula „także bez mutacji `childList`” i Vitest dla R5 nie mają pokrycia (DW-84 otwarte; Notes epiki, decyzja Build leada 2026-11-10 (auto)). Dyspozycja: defer do S9; rekoncyliacja specyfikacji (A3).
- **F1.8 R4 / Done when 4**: kod jest (12.6 `audioSessionInvalidated` info; 12.7 `dropped` z `Failed` na info, testy 2907). Żywa ścieżka unieważnienia urządzenia nieuruchomiona (jedyne zdarzenie ekranu na UM760 to Modern Standby; `Disable-PnpDevice` wymaga admina). DW-175 (nagła śmierć procesu bez `warn`) otwarte. Szew F2.3 może dać `warn` w S29–S31. Dyspozycja: N1, N2 przed odbiorem; reszta do S42.
- **F1.9 R6**: zbudowane i sprawdzone na żywo (3× `check-netflix-dpad.ps1` kod 0: `-092133`, `-095720`, `-103335`; krok 14c: ↓ otwiera panel, W3, Back zamyka). W4 (wybór pozycji niezaufanym kliknięciem) nie był sprawdzony na żywo, bo brief zakazał zmiany wyboru na koncie (DW-181). Dyspozycja: defer do J5 odbioru.
- **F1.10 Done when 5**: odbiór użytkownika na UM760 jeszcze się nie odbył. Należy do `fp-acceptance`.
- **F1.11 Dodane zachowania spoza wymagań** (accept, zapis): OK bez ringu na `browse` bez kart nic nie robi (12.1, DW-161, do potwierdzenia przez użytkownika); `MaxOksPerScreen` 3 → 6 (12.1); kontrola pauzy może zostawić konto do 4,5 s dalej (12.2, `seekAhead`); każdy `dropped` z `Failed` na info, nie tylko `noSession` (12.7); `-InjectHome` bez `-Targets` uruchamia tylko `shell-hung` (12.10, DW-75, DW-187).

### F2. Przegląd diffu (`bmad-review`, adversarial + edge-case + verification-gap)

Nic blokującego wymagań. Ograniczenia epiki sprawdzone i czyste: brak `Runtime.enable` w każdej ścieżce (strażnik `CdpSession.cs:40`; nowe `Page.navigate` przy adopcji przypięte testami sekwencji metod, `BrowserHostTests.ForeignDocument.cs:86,297,501-523`), brak `SW_HIDE`, fixture'y `watch-audio-subtitle.html` i `player-model.fixture.ts` oczyszczone i pod strażnikiem, `actionResult` i cel `panel` z rekordem Core, schematem i testem (AD-16), brak logiki serwisu w C# (AD-6).

Do naprawy przed odbiorem (fix now):
- **F2.1 Porzucenie backendu audio zależy od deduplikacji logu** (12.6 `6585d4e`; potwierdzone). `AudioRouterEngine.cs:264`: `_dropBackendAfterSweep |= ReportOnce(...)`; `_reported` (`:417`) to jeden zbiór na klucz sesji, wspólny z `audioSessionSkipped` i `audioSessionFailed`, czyszczony tylko przy zniknięciu sesji z enumeracji (`:278`). Sesja z wcześniejszym wpisem albo drugi reset endpointu, który zostaje aktywny, nie daje ani `audioSessionInvalidated`, ani porzucenia backendu: zostaje nieświeży menedżer, czyli dokładnie przypadek z komentarza. Teza 12.6 „jeden info na sesję i utratę” nie trzyma. → N1.
- **F2.2 Kolejność skanu w `CoreAudioSessionBackend` bez testu** (12.10 `affe304`/`338ed5f` nad 12.6; szew). Projekt testów linkuje tylko `AudioManagerCache.cs` (`MediaStation.Core.Tests.csproj:48`); przesunięcie `_managers.EndScan()` za `throw` albo usunięcie `Failed(id)` (`CoreAudioSessionBackend.cs:65`, `:83-86`, `:97-103`) przywraca DW-174 bez czerwonego testu. → N1.
- **F2.3 Zamknięcie i klawisze w oknie oczekiwania na `hello` po `Page.navigate` adopcji logują `warn`** (12.3 `06309e1` × 12.7 `86934c4`; szew; potwierdzone). `Orchestrator.Stop.cs:51` ustawia `appFailed` tylko dla stanu `Failed`; w oknie do `cdpReconnectTimeout` kafelek jest `Background`/`Foreground`, więc `pagePrepareCloseDropped` / `closeResolved {dropped}` (`BrowserHost.Transport.cs:258-271`, `OrchestratorLoop.cs:221`) i `pageActionDropped {noRuntime}` idą na `warn`. Test `ForeignDocument.cs:239` sprawdza tylko zamknięcie po `Failed`. Uderza w R4 w scenariuszu S29–S31 odbioru. → N2.
- **F2.4 Krok 9c2 kontroli pauzy: dwie budowy różnie liczą długość tytułu** (12.2 `118dfa4` × 12.10 `affe304`; szew; potwierdzone). `check-netflix-pause.ps1:1557` zaokrągla `chosenDuration` do sekundy, a `:125`/`:320` porównują ±1 s: odcinki różniące się o ≤ ok. 1,5 s czytają się jako `same`, więc seek na obcy odcinek z DW-169 wraca na prawdziwym koncie. Przy `other` inny odcinek grał już do `PlayingSeconds` od punktu wznowienia Netflixa i ta pozycja zostaje na koncie jako „luka” (prawdopodobne). Kontrola pauzy biegnie w S2 odbioru na koncie użytkownika. → N3.
- **F2.5 Panel dostaje ring z powrotem 2 s po „zamknięciu”** (12.9 `9718fc7`/`d4daa0f`; prawdopodobne, logika potwierdzona). `closePanel` (`driver.ts:554-562`) wysyła tylko niezaufane zdarzenia opuszczenia i ukrywa panel na `PANEL_WAIT_MS`; gdy Netflix ich nie obsłuży albo nie dokończy usuwania (Home → `onPause` → minimalizacja, dławienie rAF), `syncPanel` (`:671-702`) po 2 s znów ringuje panel, a Back jest pochłaniany w każdym oknie 2 s. Brak testu panelu, który przeżył `panelClosing`. Uderza w W5/W8 w J5 odbioru. → N4.
- **F2.6 Samotesty `check-netflix-pause.ps1` i `check-home-s10.ps1` nie są w merge checks** (12.2, 12.10; szew). `_bmad/custom/fp-orchestrator.toml:7-12` nie uruchamia ich `-SelfTest`; zmiana granicy `seekAhead` (`Get-RestoreNext` `:285`) albo powrót celów DW-75 (`Resolve-InjectHomeTargets` `:636`) przejdzie merge na zielono. → A2 (proces).

Do rejestru (defer, Sofia przy zamknięciu albo jako nowe DW):
- **F2.7** `Test-LockOwnerAlive` przy braku obu źródeł czasu startu zwraca „wolny” (`tools/MediaStation.Checks.psm1:263-269`, 12.10 `affe304`); wcześniej „zajęty”. Zmiana zachowania w sweepie opisanym jako refactor; skutek niski, dopóki `MediaStation-PauseMeasure` nie jest zainstalowany.
- **F2.8** Zawieszone `Page.navigate` jest raportowane jako `helloTimeout`, bez `pageNavigated`/`pageNavigateFailed` (`BrowserHost.Document.cs:84-100`, `:142-145`, 12.3).
- **F2.9** Strona błędu sieci Chromium (`chrome-error://chromewebdata/`) liczy się jako obca; prawdziwy adres jest w `unreachableUrl` (`BrowserHost.Document.cs:34`, 12.3): adres `/watch/<id>` ginie.
- **F2.10** Kontrola originu działa tylko do pierwszego przyjętego `hello` (`BrowserHost.Session.cs:256`, `BrowserHost.Reconnect.cs:283`, 12.3).
- **F2.11** `Foreign` z `null` manifestem wpada w `default:` → gotowa sesja (`BrowserHost.Reconnect.cs:133`, 12.3); dziś nieosiągalne.
- **F2.12** Zamknięty enum `PageActionTarget` kontra hotfix bundla (AD-13): nowy cel daje `pageMessageRejected` na `warn` (`PageMessages.cs:242-256`, `:456-495`; 12.1 → 12.9).
- **F2.13** Tytuł `playback` może pochodzić z nieświeżej sesji odtwarzacza przy `/watch/A` → `/browse` → `/watch/B` w jednym dokumencie (`driver.ts:790-805`, 12.4); łączy się z DW-171.
- **F2.14** OK z wynikiem `none` na `/browse` liczą się do `MaxOksPerScreen = 6` (`SmokeFlow.cs:110`, `:480`, 12.1).
- **F2.15** `pageActionResult` nie jest wiązany z dostarczonym `cmdId` (`BrowserHost.PageMessages.cs`, `OnActionResult`, 12.1).
- **F2.16** Szukanie celów OK w smoke spada na ostatni `pageScreen`, gdy `-LastScreen` nie ma w logu (`check-smoke.ps1:286-288`; 12.1 × 12.10); tylko linia diagnostyczna.
- **F2.17** Powtórny seek lądujący na tej samej klatce kluczowej czeka pełne 10 s (`check-netflix-pause.ps1:365-366`, 12.2).
- **F2.18** `panelDismiss` bez terminu zamyka później panel otwarty fizyczną myszą (`driver.ts:578-581`, `:680-684`, 12.9).
- **F2.19** `SendPagePrepareClose.AppFailed` jest `[JsonRequired]`, ale ma domyślne `false` w C# (`AppCommands.cs:62`, 12.7): nowa ścieżka zamknięcia z `Failed` po cichu wróci do `warn`.
- **F2.20** Dokładne dopasowanie hosta w `MatchPattern` przy manifeście `https://www.netflix.com/*`: `netflix.com` czy host z kropką na końcu są obce (12.3).

### F3. Widoki zbiorcze

- **F3.1 Wzrost rozmiaru** (kandydaci, nie werdykt): `web/page/drivers/netflix/driver.ts` 756 → 1120 linii (+48%, 5 commitów), w tym ok. 230 linii podsystemu panelu z 12.9 (`:479-712`) w jednym module; `tools/check-netflix-pause.ps1` 2034 → 2237 linii, 76 funkcji; `steps-14-watch-keys.ps1` 341 → 508 (kod kroku na najwyższym poziomie od `:251`); nowe `tools/netflix-watch-panel-probe.mjs` (612) i `BrowserHostTests.ForeignDocument.cs` (586). Dyspozycja: defer; wydzielenie panelu z `driver.ts` do osobnego modułu to kandydat na sweep następnej epiki, która go dotknie (`epic-osk` zmienia driver).
- **F3.2 Duplikacja**: trzy ręczne klienty CDP w `tools/*.mjs`, z czego `probe-slow-netflix.mjs` (12.10) nie ma strażnika `Runtime.enable` w czasie wysyłki (tylko komentarz, `:8`) ani kontroli `foreground.lock`; `netflix-watch-panel-probe.mjs:320` kopiuje regułę blokady z inną semantyką niż `Get-ForegroundLockState` (`MediaStation.Checks.psm1:282`, bez reużycia pid i bez reguły 5 s); trzy implementacje przywracania pozycji (pauza `:341`, playback `:514` = DW-167, `steps-14` `:125`); `Stop-CouldNotRun` z różnym tekstem werdyktu w pięciu skryptach (12.10 dodał szósty, `check-home-s10.ps1:129`); selektory panelu jako literały w czterech miejscach. Dyspozycja: defer (rejestr).
- **F3.3 Delta architektury**: brak nowego kierunku importów (runtime ↔ drivers); nowy hak `ServiceDriver.onPause` (`web/page/runtime/driver.ts`, `runtime.ts:169`) i cel `panel` rozszerzają zamknięte listy AD-6/AD-7 bez zapisu w architekturze (DW-176). `Page.navigate` przy adopcji to świadoma zmiana AD-10 (`ea48081`). Wątek `AppFailed` przez Orchestrator → `SendPagePrepareClose` → `CloseResolved` (12.7) jest zapisany w AD-14 (`86934c4`). Dyspozycja: DW-176 do Winstona przy zamknięciu.
- **F3.4 Rozbieżność wzorców**: polskie komentarze w kodzie mimo `languages.toml` (`code = "English"` od 2026-11-07): nowy komentarz w `338ed5f` (`CoreAudioSessionBackend.cs`), mieszany język w `driver.ts` (nagłówek `:1-8` po polsku); `MatchPattern.cs` zwraca polskie komunikaty walidacji, zgodnie z otoczeniem (`ConfigValidation.cs:269`). Wyjątek z `onPause` połykany do `console.info`, a z `onAction` wraca jako `error` (`runtime.ts:137-171`). Dyspozycja: accept dla istniejących (AGENTS.md: istniejący tekst się nie przepisuje); nowe komentarze po angielsku (lekcja L5).

### F4. Proces

- **F4.1 Brief 12.6 uśpił UM760**: `SC_MONITORPOWER` off wszedł w Modern Standby (Kernel-Power 506 o 19:54:45Z i 20:02:07Z 2026-11-09, potem uśpienie 21:30:37Z–07:29Z), sesja agenta padła (plan 12.6 l.66, l.80). Zapisane jako Known risk w Notes epiki. Lekcja L1.
- **F4.2 Niespójność zmian architektury w budowach**: 12.1, 12.3 i 12.7 zmieniły AD (AD-6, AD-7, AD-10, AD-13, AD-14; np. `86934c4`), a 12.9 (DW-176) i 12.10 (DW-175) odmówiły, powołując się na AGENTS.md „Sessions”. Reguła z AGENTS.md dotyczy uruchamiania sesji przez delegata, nie edycji w budowie; brak jednej reguły. Lekcja L2.
- **F4.3 Niezależny przegląd nie przy każdym wpisie wysokiego ryzyka**: 12.3 (risk `high`) i 12.6–12.8 bez osobnej sesji Review; szwy F2.3 (12.3 × 12.7) i F2.1 (12.6) wyszły dopiero tutaj. Lekcja L3.
- **F4.4 Rozjazd metadanych planów**: frontmatter `deferred: []` w 12.6 (mimo DW-174) i 12.10 (mimo DW-182–DW-187); dwie odroczone rzeczy 12.8 bez wpisu DW (slug gałęzi 51 znaków; nieznana chwila słów użytkownika przy S9); DW-137 ma nieaktualnego właściciela (wpis 3, zamknięty). Dyspozycja: Sofia przy zamknięciu (A4).
- **F4.5 Żywe kontrole przesuwają pozycje na prawdziwym koncie**: 12.2 przesunął tytuł z 3284,6 s na 16,88 s (naprawione kolejnym przebiegiem, plan 12.2 l.94); dryf ok. 7 s (12.4) i ok. 11 s (sonda 12.9, DW-168). DW-166 otwarte, DW-168 zamknięte decyzją użytkownika (`956606b`).
- **F4.6 Sweep 12.10 jest netto przyrostowy** (+1373/−180, nowa sonda, nowa klasa `AudioManagerCache.cs`, test `web/shell/src/tokens.test.ts` poza zakresem Netflixa) i zmienił zachowanie w dwóch miejscach (F2.7, krok 9c2 przez DW-183). DW-117 oznaczony `done` bez podziału pliku (stwierdzone w rezolucji). Accept z zapisem.
- **F4.7 Obserwacja maszyny przed przebiegiem smoke**: port 9222 słucha z właścicielem pid 1752, którego `tasklist` i `Get-Process` nie widzą (ta sama obserwacja co w 12.10); żaden proces MediaStation ani kiosk Edge z profilu MediaStation przed i po przebiegu. Nie ruszane. Port kafelka `netflix` (9224) był wolny.

### F5. DW-156 (`[14] watch-keys-paused-left`)

Objaw nie wrócił w żadnym przebiegu epiki, w którym krok 14 się wykonał: `netflix-dpad-evidence-20261110-082434`, `-092133`, `-095720`, `-103335` (wszystkie `code 0`, `problems []`, `excluded []`, `watchKeysRan true`). W `netflix-dpad-evidence-20261109-131755` (12.1) krok 14 się nie wykonał (`code 2`, `noGate`, `watchKeysRan false`), więc ten przebieg nic nie mówi o DW-156. Łącznie z rozbiciem z retro epiki 7 (1 z 21): 1 z 25 przebiegów od 7.34. Dyspozycja: Sofia może zamknąć obserwację jako niewracającą albo zostawić `open` do odbioru (S3 nie jest w odbiorze tej epiki).

## Behavior verification

- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-smoke.ps1 -Publish` na `master` `6b291b9`, UM760, 2026-11-10 18:18–18:19Z: **kod 0, `VERDICT PASS`**, dowód `%LOCALAPPDATA%\MediaStation\logs\smoke-evidence-20261110-181848`. Publish Release przeszedł (`npm run typecheck`, `vite build`, `build-page`, `dotnet publish`). Kroki: złe argumenty kod 2; `smoke-check-absent` i `moonlight-pc` kod 8 (`unknownApp`, `notWebApp`); przy żywej instancji (pid 1712) `--smoke netflix` kod 3, `"a b"` kod 2; przebieg żywy 1: kod 0, 21,3 s, `profileGate: shown`, kroki `window,hello,profile,play,quality,pause,back,stop`, `keySystem com.microsoft.playready.recommendation.3000`, `maxHeight 1080`; przebieg żywy 2: kod 0, 18,4 s, `profileGate: skipped`. Brak `warn`/`error` w logu MediaStation (asercja kontroli). Linia `ERROR:chrome\browser\task_manager\...fallback_task_provider.cc` w wyjściu to stderr Edge, nie log MediaStation. Po przebiegu: brak procesu MediaStation i kiosku Edge. Przed przebiegiem: `foreground.lock` brak, `MediaStation-PauseMeasure` nie istnieje, 9224 wolny.
- Kontroli pauzy nie uruchamiałem (decyzja Orchestratora, DW-166). Inne żywe kontrole nie były uruchamiane w tej sesji; ich stan to ostatnie przebiegi z planów (F1.2, F1.4, F1.9).
- Nie uruchamiałem testów jednostkowych ani Vitestu w tej sesji: ostatnie liczby z planu 12.10 (po niezależnym przeglądzie): `dotnet test` 2911, web 1941, samotesty w PS 5.1 i 7 kod 0, `check-netflix-pause.ps1 -SelfTest` 186 przypadków. `-Publish` przeszedł `typecheck` na `6b291b9`.

## Previous-retro follow-through

Źródło: `tickets/epic-netflix-dpad/epic-netflix-dpad-retrospective.md`, Action items (l.150–196). Bez nowych pozycji do budowy (tamto retro, l.174).

| Pozycja (jak w pliku) | Właściciel | Wylądowała? | Źródło |
|---|---|---|---|
| A13 „AGENTS.md: przykład znanego czerwonego kroku na aktualny (DW-127); reguła, że nowe `tools/*.ps1` importują `MediaStation.Checks.psm1`…, a zaślepki… do `check-self-test-stubs.psd1` (DW-140)” | `bmad-project-context` | Nie | `AGENTS.md:43` dalej cytuje „step 5 … DW-96”; brak reguły importu modułu; DW-127 i DW-140 `open`. 12.10 dodał strażniki w `check-checks-module.ps1`, nie regułę. |
| A23 „Lista odbioru (do nowego planu `fp-acceptance`)” | użytkownik; `fp-acceptance` | Tak | przebieg 2 planu odbioru epiki 7, „accepted” użytkownika (`epic-netflix-dpad.md:121`); DW-157 przeniesione do kolejnego planu. |
| A24 „Przegląd budowy dostaje jako `claims` decyzje architektury (AD) i innych epik…” | Orchestrator / Smithy | Brak dowodu | `.agents/skills/fp-orchestrator/references/build-lead.md:49` dalej daje przeglądowi tylko plan; brak commitów w `fp-orchestrator` od `0fc22e3` (2026-11-07). |
| A26 „Porządki użytkownika: ślady ETL 7.33 (`%LOCALAPPDATA%\MediaStation\bug23\`), `apps.json` na ALDER (9222), worktree `%TEMP%\ms-ctrl`” | użytkownik | Nie | na UM760 2026-11-10: `bug23` istnieje, `%TEMP%\ms-ctrl` to nadal zarejestrowany worktree (`d456f83`); ALDER niesprawdzony. |
| A27 „Decision records: trzy propozycje” | użytkownik zatwierdza | Nie | w repo tylko dwa `adr-browserhost-*` z 2026-10-30. |
| A28 „Build lead nie puszcza sesji ticketu obciążającej CPU… obok sesji, która prowadzi żywą kontrolę…” | Orchestrator / Smithy | Częściowo | tylko w planie odbioru epiki 7 (`epic-netflix-dpad-um760-acceptance.md:173`), nie w `build-lead.md`. |
| A29 „DW-156: dopisać `Update`, że na obecnej asercji… 1 z 21 przebiegów…” | Sofia | Tak | `deferred-work.md:1500`; kolejne Update z 12.8 i 12.9 (`:1501-1503`). |

## Action items

### Remediacja przed odbiorem (nowe wpisy epiki 12 przez Sofię; proponowane, nie zastosowane)

- **N1 (R4; F2.1, F2.2; właściciel: Sofia → build)** AudioRouter: decyzja o porzuceniu backendu z samego HRESULT `AUDCLNT_E_DEVICE_INVALIDATED` (raz na sweep), niezależnie od tego, czy wpis został zapisany; deduplikacja logu per (klucz sesji, `msg`), żeby `audioSessionInvalidated` szło przy każdej utracie, a nie tylko pierwszym wpisie sesji. Do tego test kolejności skanu backendu: pętla skanu `CoreAudioSessionBackend` przeniesiona do pomocnika bez COM obok `AudioManagerCache` i testy „wszystkie urządzenia rzucają → rethrow, menedżery zwolnione, kolejny skan aktywuje od nowa”. Verify: testy czerwone na `6b291b9`, zielone po zmianie; `dotnet test`.
- **N2 (R4; F2.3; właściciel: Sofia → build)** Zamknięcie, restart i klawisze w oknie oczekiwania na `hello` po `Page.navigate` adopcji dokumentu spoza aplikacji: `pagePrepareCloseDropped`, `closeResolved {dropped}` i `pageActionDropped {noRuntime}` na poziomie info z nazwanym powodem (np. sygnał „adopcja w toku” jak `AppFailed`, albo `ForeignManifest` w hoście), zgodnie z AD-14. Verify: test hosta i Orchestratora zamknięcia z menu przed `Failed` (dziś `ForeignDocument.cs:239` sprawdza tylko po `Failed`); `check-browserhost-adopt.ps1` i `check-browserhost-restart.ps1` na żywo (oba nie biegły od 12.3 / 12.7).
- **N3 (R1; F2.4; właściciel: Sofia → build)** Kontrola pauzy, krok 9c2: długość tytułu z kroku 2 zapisana bez zaokrąglenia i porównanie z ciaśniejszą tolerancją albo drugim kluczem (id filmu z sesji odtwarzacza z 12.4); przy `other` odczyt pozycji innego odcinka przed odtworzeniem i przywrócenie jej, albo pauza zanim odcinek zagra. Verify: przypadki samotestu dla odcinków różniących się o 1–1,5 s i dla `other` z przesuniętą pozycją; `-SelfTest` w PS 5.1 i 7. Żywy przebieg pauzy tylko w S2 odbioru (DW-166).
- **N4 (R6; F2.5; właściciel: Sofia → build)** Panel dźwięku i napisów: panel, który przeżył `panelClosing` po `closePanel`, nie dostaje ringu z powrotem i nie pochłania Back (traktowany jako nieudane zamknięcie: wykluczony z `ringPanel`, jedna powtórka zdarzeń opuszczenia albo Back przechodzi dalej). Przy okazji termin dla `panelDismiss` (F2.18). Verify: test w `watch-panel.test.ts` z panelem, który nie znika po zdarzeniach opuszczenia (W5, W8); `check-netflix-dpad.ps1` na żywo.

### Lekcje procesu (proponowane; właściciel w nawiasie)

- **A1 / L1 (Orchestrator, Build lead)** Brief nie przepisuje operacji zasilania ani ekranu bez sprawdzenia ich skutku na danej maszynie; na UM760 `SC_MONITORPOWER` = Modern Standby (Known risk w Notes epiki). Reguła do `fp-orchestrator` (`build-lead.md`, sekcja briefu).
- **A2 / L4 (Orchestrator / Smithy)** Merge checks w `_bmad/custom/fp-orchestrator.toml`: gdy gałąź zmienia `tools/check-netflix-pause.ps1` albo `tools/check-home-s10.ps1`, uruchom ich `-SelfTest` w PS 5.1 i 7 (F2.6). Alternatywa: `check-checks-module.ps1` uruchamia oba jako procesy potomne.
- **A3 (Sofia, rekoncyliacja specyfikacji)** Done when 3 epiki wymaga Vitestu dla pozycji po wybudzeniu i dla `screen search` bez mutacji `childList`; 12.5 i 12.8 zamknęły te wymagania ścieżką AC4 bez testu (decyzje Build leada (auto)). Sofia zapisuje przy zamknięciu, że te dwie części Done when 3 są sprawdzane w S27 i S9 odbioru, a klauzula R5 o braku mutacji zostaje w DW-84.
- **A4 (Sofia, przy zamknięciu)** Rejestr i plany: DW-137 nowy właściciel; dwie odroczone rzeczy 12.8 jako DW albo „accept”; ustalenia F2.7–F2.20 i F3.2 jako wpisy DW (albo dopisane do istniejących: F2.13 → DW-171, F2.18 → N4); DW-156 decyzja (F5); DW-176 do Winstona.
- **A5 / L2 (Orchestrator, Winston)** Jedna reguła, czy budowa wpisu zmienia `architecture-mediastation.md`: dziś 12.1, 12.3 i 12.7 zmieniły AD, a 12.9 i 12.10 odmówiły (F4.2). Rekomendacja: budowa poprawia AD, które sama zmienia w kodzie, w tym samym commicie co kod, a nowe zamknięte listy (cele, haki) idą tak samo; tylko przebudowa reguły AD przechodzi przez Winstona.
- **A6 / L3 (Orchestrator)** Niezależny przegląd (osobna sesja „Review”) dla każdego wpisu `risk = high` i każdego wpisu, który zmienia ścieżkę zamknięcia lub adopcji BrowserHost (F4.3; 12.3 ich nie miał).
- **A7 / L5 (Build lead)** Brief budowy przypomina `languages.toml`: nowe komentarze i komunikaty logu po angielsku (F3.4).
- **A8 (Orchestrator / Smithy)** Niewylądowane pozycje retro epiki 7: A13 (AGENTS.md: przykład czerwonego kroku i reguła importu modułu; `bmad-project-context`), A24 (claims przeglądu z AD), A28 (reguła CPU w `build-lead.md`). A26 i A27 są użytkownika (handoff odbioru).

## Decision records

Test z `acceptance-verdict.md` (trudne do odwrócenia, zaskakujące bez kontekstu, wynik prawdziwego kompromisu, bez istniejącego `adr-*.md`). Decyzje zapisane już w AD architektury (AD-10 „Dokument spoza aplikacji”, AD-14 `AppFailed`, AD-13/AD-16 `actionResult`) nie są proponowane osobno. Headless: tylko propozycje, żaden plik nie został napisany.

1. **Driver steruje UI odtwarzacza Netflixa niezaufanymi zdarzeniami DOM** (`click`, `pointermove`, `pointerleave`) obok zaufanych klawiszy z AD-1; plan 12.9 (Design Notes l.156, l.166–171), commit `9718fc7`; miejsce: obok `web/page/drivers/netflix/driver.ts`. Powód z planu: Known risk `isTrusted` nie zachodzi dla otwarcia i zamknięcia (sonda `watch-panel-probe-20261110-084801`, `-085110`); W4 niepotwierdzone (DW-181). Zatwierdzone: nie (headless).
2. **Kontrola pauzy przywraca pozycję drugim seekiem 4,5 s za pozycją i może zostawić konto do 4,5 s dalej**, zamiast doganiać odtwarzaniem; plan 12.2 (Plan Change Log l.103, l.188–189), commity `118dfa4`, `34836d8`; miejsce: obok `tools/check-netflix-pause.ps1`. Powód z planu: seek na klatkę kluczową ląduje przed pozycją; odtwarzanie na koncie przesuwa ją bardziej. Zatwierdzone: nie (headless).
3. **Inny odcinek w kroku 9c2 to luka, nie problem** (DW-183); plan 12.10 (Plan Change Log l.138), commity `6b3e2e9` (decyzja Build leada) i `338ed5f` (kod); miejsce: obok `tools/check-netflix-pause.ps1`. Powód z planu: karta postępu serialu prowadzi do serialu i Netflix sam wybiera odcinek, więc czerwony wynik nie wskazuje regresji kodu. Uwaga: N3 zmienia wykrywanie tego przypadku. Zatwierdzone: nie (headless).

Trzy propozycje retro epiki 7 (A27) też nie zostały napisane; propozycje z trybu headless potrzebują decyzji użytkownika w handoffie odbioru, inaczej nikt ich nie zatwierdza.

## Acceptance verdict

**accepted-with-open-items** (werdykt maszynowy, kryteria `declared`: Requirements R1–R6 i Done when 1–5 pliku epiki). Wszystkie 10 wpisów skończonych (`pending_tickets` puste).

- Spełnione w dowodach: R1 smoke (F1.1, przebieg tej sesji na `6b291b9`), R1 nazwa ekranu i kroku (F1.3), R3 `/watch` z adresu (F1.5), R6 zbudowane z żywym D-padem (F1.9), R2 i R4 w testach i kontrolach hosta (F1.4, F1.8).
- Otwarte, z właścicielem: drugi przebieg kontroli pauzy na końcowym kodzie (S2 odbioru, decyzja Orchestratora (auto)); Vitest dla pozycji po wybudzeniu i dla R5 bez mutacji (A3, S27, S9, DW-84); R2 na zalogowanym profilu `netflix` (S29–S31); R4 w wieczornym logu (S42); W4 (J5, DW-181); remediacja N1–N4 (żadna nie łamie wymagań w zebranych dowodach, ale N2 i N4 mogą dać porażkę S29–S31, S42 i J5, a N3 dotyka konta w S2).
- Done when 5 to odbiór użytkownika na UM760: ten werdykt go nie zastępuje. Tylko „accepted” użytkownika pozwala Sofii zamknąć epikę.

## Open questions

- Czy remediacja N1–N4 idzie przed odbiorem (rekomendacja tego retro), czy część przechodzi do odbioru jako ryzyko? Decyduje Orchestrator (tryb auto); N3 dotyczy prawdziwego konta, więc odłożenie N3 oznacza S2 z ryzykiem seeku na obcy odcinek.
- Czy przyjęte zachowania z F1.11 (DW-161: OK na `browse` bez kart nic nie robi; konto do 4,5 s dalej po kontroli pauzy) zostają: użytkownik w odbiorze.
- Kto był sprawcą przewinięcia w pauzie w S27 (12.5, l.63): bez odpowiedzi z dowodów.
- Czy pid 1752 na porcie 9222 to proces systemowy, czy pozostałość: nie dało się ustalić bez uprawnień (F4.7).

## Assumptions

- Epika z wywołania (`-H` z folderem) → `status <folder>`: 10 wierszy, `pending_tickets` puste; bez offerty i potwierdzenia.
- Zakres 12.10 do HEAD `6b291b9` (wywnioskowany; ostatni commit to rejestr DW epiki).
- „Dwa kolejne przebiegi” z Done when 1 dla smoke czytane jako dwa kolejne przebiegi żywe w jednym wywołaniu `check-smoke.ps1 -Publish` (domyślne `-LiveRuns 2`), zgodnie z decyzją Orchestratora o jednym wywołaniu; plus wcześniejsze `132920`.
- Przebieg pauzy `152127` przyjęty jako przebieg na końcowym kodzie kontroli według planu 12.10 l.317, choć skończył się 3,5 min przed commitem łatek `338ed5f` (drzewo robocze z łatkami); sha nie jest zapisany.
- Werdykt maszynowy wydany bez decyzji człowieka; odbiór użytkownika go nadpisuje.
- Dyspozycje F1–F5, remediacja N1–N4, lekcje A1–A8 i trzy propozycje ADR są propozycjami tego retro (2026-11-10 (auto)); nic z nich nie zostało zastosowane w drzewie, kodzie ani rejestrze.
- Ustalenia soczewek bez dopisku „potwierdzone” (F2.8–F2.20 poza F2.11, F2.16) to raporty soczewek bez ponownego odczytu źródła; idą do rejestru (defer), więc żaden action item nie opiera się wyłącznie na nich. F2.1, F2.3, F2.4 potwierdzone w źródle na `6b291b9` przed sformułowaniem N1–N3; F2.5 potwierdzone logicznie (`driver.ts`), skutek wymaga żywych warunków.
- Logi sesji agentów nieczytane: lekcje procesu tylko z planów, commitów i rejestru.
