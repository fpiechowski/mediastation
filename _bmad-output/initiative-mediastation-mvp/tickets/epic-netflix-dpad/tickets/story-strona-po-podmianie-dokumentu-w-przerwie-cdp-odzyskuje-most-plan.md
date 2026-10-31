---
title: 'Strona, której dokument podmienił się w przerwie CDP, odzyskuje most albo kafelek przechodzi w Failed'
type: 'feature'
ticket: '3'
created: '2026-10-31'
status: done
baseline_revision: '59684f0ea5e590a9756b29f8c8714bf90b224d9b'
route: 'full'
route_source: 'auto'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter','edge-case-hunter','verification-gap','intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: ['oversized']
deferred:
  - summary: >-
      Cichy reload na `/watch` w `Background` wznawia odcinek w ukrytym oknie, cofa go o ok. 30 s, a żaden krok nie zatrzymuje go po reloadzie.
    evidence: |-
      Sonda z kryterium 6 (UM760, Edge 156.0.4314.50, okno zminimalizowane, pauza `video.pause()`, jeden tytuł, dwa ważne przebiegi): `paused: false` po 5 s, pozycja rośnie do 60 s przy `visibilityState: hidden`, a po reloadzie jest o 30,3 s wcześniej niż przed nim. R7 i AD-5 każą zastać odcinek na pauzie. Krok `pause` z wpisu 17 działa przy opuszczaniu aplikacji, więc po wybudzeniu z podmienionym dokumentem odcinek gra do powrotu, a kafelek pokazuje „W tle · wstrzymane”. Notes story mówią, że wynik nie zmienia zachowania w tej story; decyzja należy do wpisu 17 albo odbioru epiki.
    location: >-
      src/MediaStation.App/Hosts/Browser/BrowserHost.Document.cs (ReloadReplacedDocumentAsync)
    severity: medium
  - summary: >-
      `Stale_session_traffic_after_replacement_is_ignored` czasem pada pod obciążeniem, przez wyścig zegara testu z rejestracją `Task.Delay`.
    evidence: |-
      Sprzed tej story: na `baseline_revision` 4 porażki na 736 uruchomień, na kodzie story 1 na 960, przy 16 procesach naraz (UM760). Pada w `StepToAttempt` zaraz po `Eventually(() => stale.Disposed)`: pętla mogła już policzyć przerwę, ale nie zarejestrowała `Task.Delay`, a zegar testu w tym czasie idzie naprzód, więc timer wypada później. Ten sam układ ma `Setup_failure_on_reconnect_disposes_the_transport_and_keeps_trying`. Jeden przebieg `dotnet test` na tej story dał 1 porażkę, której nazwy nie zapisano; kolejne 5 przebiegów przeszło, więc jej związek z tym testem jest prawdopodobny, ale niepotwierdzony.
    location: >-
      tests/MediaStation.Core.Tests/BrowserHostTests.Session.cs:104
    severity: low
  - summary: >-
      Krok `pause` z wpisu 17 na wybudzeniu idzie „po odnowieniu sesji”, a przy podmienionym dokumencie odnowienie kończy się przed reloadem, o którym host nie wysyła żadnego faktu.
    evidence: |-
      `tickets.toml`, wpis 17: przy wybudzeniu `pause` idzie po odnowieniu sesji. `ReconnectAsync` loguje `cdpReconnected`, a dopiero potem `cdpDocumentReplaced` i `Page.reload`; story zabrania nowego Event, więc Orchestrator nie wie o reloadzie ani o `hello`. Taki `pause` może trafić w dokument bez PageRuntime albo w dokument, który zaraz zniknie, a wtedy zmierzone wznowienie po reloadzie zostaje. Wpis 17 jeszcze nie istnieje w kodzie, więc to prognoza. Jego `references` i `verify` nie mówią o tej kolejności, a DW-67 opisuje krok `pause` tylko jako działający przy opuszczaniu aplikacji. Wpis 17 musi rozstrzygnąć tę kolejność.
    location: >-
      tickets/epic-netflix-dpad/tickets/tickets.toml (wpis 17); src/MediaStation.App/Hosts/Browser/BrowserHost.Reconnect.cs (ReconnectAsync)
    severity: medium
  - summary: >-
      Odbiór epic-netflix-dpad ma sprawdzić na żywo to, co w story 7.3 pokrywają tylko testy jednostkowe albo czego pomiar nie objął.
    evidence: |-
      Do planu odbioru: reguła audio przy reloadzie w `Background` (sonda miała `--mute-audio`), reload w `Foreground`, reset TCP z podmianą dokumentu, `reloadFailed` na prawdziwej odpowiedzi CDP oraz brak reloadu przy adopcji (faza `adopt` w e2e nie sprawdza `pageReloaded`). Dotąd stały tylko w planie story, a `fp-acceptance` buduje scenariusze z pliku epiki, retrospektywy i otwartych wpisów rejestru, które odsyłają do odbioru.
    location: >-
      tickets/epic-netflix-dpad/epic-netflix-dpad.md (Notes, odbiór)
    severity: low
  - summary: >-
      Dokumentacja `CdpLost` mówi o nieudanym reconnecie, a fakt idzie też po udanym reconnecie bez `hello`.
    evidence: |-
      `Messages.cs:81-84` mówi, że połączenie nie wróciło i że fakt idzie po nieudanym reconnecie. `ReloadReplacedDocumentAsync` zgłasza `CdpLost` po udanym reconnecie, gdy po reloadzie nie ma `hello`. Intent story zabrania zmian w `src/MediaStation.Core`, więc komentarz czeka na najbliższą zmianę tego pliku.
    location: >-
      src/MediaStation.Core/Contracts/Messages.cs:81-84
    severity: low
---

<intent-contract>

## Intent

**Problem:** Dokument załadowany w przerwie CDP nie ma PageRuntime, bo skrypt ginie z sesją, a host po reconnekcie raportuje taką stronę jako zdrową (DW-56). Pilot trafiałby w stronę bez mostu.

**Approach:** Po zainstalowaniu bindingu i skryptu na nowej sesji host czyta `Page.getFrameTree` i porównuje `loaderId` głównej ramki z odniesieniem. Inny dokument dostaje jeden `Page.reload`, a brak `hello` w `cdpReconnectTimeout` kończy się jednym `CdpLost`, czyli `Failed` i J4.

## Boundaries & Constraints

**Always:** Kolejność na reconnekcie: `Runtime.addBinding`, `Page.enable`, `Page.addScriptToEvaluateOnNewDocument`, `Page.getFrameTree`, ewentualnie `Page.reload`. Odniesienie to `loaderId` dokumentu, o którym wiadomo, że ma skrypt, a nie URL. Host nie patrzy na stan kafelka, więc `Background` działa tak samo. Wpis w logu nie zawiera URL-a.

**Never:** `Runtime.enable`, `Runtime.evaluate` w `src`, `Page.reload` bez dowodu, reload przy adopcji albo przy nieznanym odniesieniu, watchdog `hello` po samym reconnecie. Zmiany w Orchestratorze (`src/MediaStation.Core`), w sekwencji `InstallAsync` i w `web/`. Nowe Command, Event, `ErrorCode` albo pole schematu. Dokument podmieniony, gdy MediaStation nie działa, transport host → page, DW-55.

## I/O & Edge-Case Matrix

| Scenariusz | Stan | Oczekiwane zachowanie |
|---|---|---|
| Ten sam dokument, też po `pushState` | drzewo = odniesienie, inny `url` | Bez `Page.reload` i bez czekania na `hello`; cisza także po 60 s |
| Inny dokument, `cdpClosed` i `renewSession` | drzewo ≠ odniesienie | `cdpReconnected`, `cdpDocumentReplaced`, jeden `Page.reload`, `pageReloaded`; `hello` kończy czekanie, bez `CdpLost` |
| Nawigacja na nowej sesji przed odpowiedzią na rejestrację skryptu | zdarzenie `L2`, drzewo `L2` | Odniesienie stoi, więc reload: ten dokument nie ma skryptu |
| Nawigacja po instalacji, przed odpowiedzią drzewa | zdarzenie `L2`, drzewo `L2` | Bez reloadu: dokument ma skrypt |
| Brak `hello` po reloadzie | zegar | Jeden `CdpLost` dokładnie po 30 s od reloadu, `cdpLost {reason: helloTimeout}`, kanał zdjęty i zamknięty |
| `Page.reload` zwraca błąd | odpowiedź z `error` | `pageReloadFailed {reason}`, czekanie trwa dalej, jeden `CdpLost` po terminie, `cdpLost {reason: reloadFailed}` |
| Odpowiedź na `Page.reload` nie przychodzi | wstrzymana | `CdpLost` po terminie |
| Stop, wyjście procesu, zerwanie, Renew w czasie czekania | zdarzenie | Koniec czekania bez `CdpLost`; zerwanie i Renew rozstrzyga następny reconnect, który znów widzi inny dokument i wysyła swój jeden reload |
| Zerwanie po reloadzie, przed `frameNavigated` | odniesienie stoi | Następny reconnect widzi inny `loaderId` i ponawia reload |
| Koperta z innym major `v` w czasie czekania | `PageVersionRejected` poszło | Koniec czekania bez `CdpLost` |
| Błąd albo odpowiedź bez `loaderId` przy odczycie drzewa na reconnekcie | `error` albo zły kształt | Nieudana próba: transport zwolniony, pętla idzie dalej do terminu |
| Adopcja | świeża sesja | Instalacja, odczyt drzewa, zapis odniesienia, bez reloadu |
| Błąd albo zły kształt odczytu drzewa przy adopcji | `error` | Wpis `frameTreeUnread` (Warn), sesja gotowa bez odniesienia, bez `CdpLost` |
| Pierwszy reconnect bez znanego dokumentu | odniesienie `null` | Zapis z drzewa, bez reloadu; kolejny reconnect porównuje |

</intent-contract>

## Code Map

Maszyna: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), ustalona poleceniem z `AGENTS.md`.

- `src/MediaStation.App/Hosts/Browser/BrowserHost.Reconnect.cs:79-155` -- `ReconnectAsync`: pętla, `Reconnecting`, wpis `cdpReconnected`, `WatchCdp`.
- `BrowserHost.Reconnect.cs:161-221` -- `TryReconnectOnceAsync`: po `InstallAsync` dochodzi odczyt drzewa w tym samym `try`; `CdpException` i anulowanie to już nieudana próba.
- `BrowserHost.PageMessages.cs:16-38,67-143` -- `OnCdpEvent` (`Page.frameNavigated`), `OnBindingCalled` (`hello`), `RejectPageVersion`. `IsCurrent` jest już sprawdzone.
- `BrowserHost.Session.cs` -- stan sesji pod `_gate`, wzorzec metod `TryAttach`, `Detach`, `IsCurrent`.
- `BrowserHost.Cdp.cs:49-55` -- start: `InstallAsync`, potem `Page.navigate`. `:105` `InstallAsync` zostaje bez zmian.
- `BrowserHost.Probe.cs:224-255` -- `AdoptCdpAsync`. `:43-45` `TryReuseAdopted` wymaga `HasChannel`: po `CdpLost` kanał musi być zdjęty, inaczej J4 adoptowanej sesji użyłby strony bez mostu zamiast restartu.
- `CdpSession.cs:156-215` -- odpowiedzi i zdarzenia idą jedną pętlą odbioru, a kontynuacje `SendAsync` biegną asynchronicznie. `Closed` kończy się przed odrzuceniem oczekujących odpowiedzi.
- `BrowserHost.Stop.cs:15-52,110-115` -- Stop i `WatchExit` ustawiają `Stopping` i anulują `StopToken`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Failures.cs:76-86` -- `CdpLost` → `Failed`; tylko do czytania.
- `tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs:411-524` -- `FakeTransport`: `FailMethod`, `HoldMethod`, `Push`, `PushBinding`. `:231-307` `J4Pump`.
- `tests/MediaStation.Core.Tests/BrowserHostTests.cs:44-46,112,116` -- `StartSetup`, `InstallSetup`, `MainFrameNavigated` (bez `loaderId`).
- Dosłowne listy metod do zmiany: `BrowserHostTests.Reconnect.cs:53,65,114-131,307-311,411`, `.Renew.cs:60,90,122`, `.Probe.cs:42,73,352,421`, `.Session.cs:117,148`.
- `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj:59-67` -- każdy nowy plik hosta potrzebuje linku.
- `tools/check-browserhost-adopt.ps1` -- wzorzec nowego smoke'a: wstrzyknięcie wybudzenia, `RenewSession`, `Get-RunEntries`, dowody. `tools/check-browserhost-e2e.ps1:692-694` -- kopia instalacji i sterownik `browserhost-sample`. `tools/check-browserhost-cdp-reset.ps1` -- krótkie połączenie CDP z `Runtime.evaluate`; narzędzie, nie produkt.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/probes/dw56-frame-tree-probe.mjs` -- wzorzec sondy Node.
- `tools/pause-measure.ps1:159-181,206-218,446-455,603-610,702-712` -- wyrażenia ekranu i `/watch`, flagi z `--mute-audio`, kopia profilu bez cache, minimalizacja, wyjście przez `/browse`.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost.Session.cs` -- dodać pod `_gate`: odniesienie `loaderId`, flagę „skrypt zarejestrowany na bieżącym kanale” (zerowaną w `TryAttach`), `MarkInstalled(cdp)`, `NoteNavigated(cdp, loaderId)` (działa tylko dla bieżącego kanału z flagą), `CheckDocument(loaderId)` (przy `null` zapisuje i zwraca `false`, inaczej zwraca „inny”), `ExpectHello()` i `PageAnswered()` -- stan i atomowość w jednym miejscu.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost.Document.cs` (nowy, partial) -- odczyt `frameTree.frame.loaderId` (brak albo pusty daje `CdpException`), wyciągnięcie `loaderId` ze zdarzenia oraz `ReloadReplacedDocumentAsync(session, cdp, trigger)` według Design Notes -- temat dostaje własny plik.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost.Reconnect.cs` -- po `InstallAsync` `MarkInstalled` i odczyt drzewa; po sprawdzeniu `IsCurrent` `CheckDocument`. Próba zwraca kanał i informację o podmianie. Po `cdpReconnected` i `WatchCdp` przy podmianie wpis `cdpDocumentReplaced {appId, trigger}` i `await ReloadReplacedDocumentAsync`. Komentarz „tylko trzy wywołania” zaktualizować.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs` -- `frameNavigated` głównej ramki woła `NoteNavigated` przed odświeżeniem bindingu; `hello` po wpisie `pageHello` i `RejectPageVersion` po wpisie wołają `PageAnswered` -- koniec czekania.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost.Cdp.cs` -- `MarkInstalled` po `InstallAsync` przy starcie -- nawigacja startowa ustawia odniesienie.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost.Probe.cs` -- po `InstallAsync` `MarkInstalled` i odczyt drzewa; `CdpException` daje `frameTreeUnread` i dalej gotową sesję, anulowanie idzie dotychczasową ścieżką `setupFailed`; wynik `CheckDocument` jest ignorowany -- AC5. Zaktualizować komentarze.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost.cs` -- akapit „Story 7.3” w doc klasy.
- [x] `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj` -- link do `BrowserHost.Document.cs`.
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs`, `BrowserHostTests.cs` -- `FakeTransport.FrameLoaderId` (domyślnie `L1`) i odpowiedź na `Page.getFrameTree` z `frameTree.frame.{id,loaderId,url}`; `FrameTreeResult` do złego kształtu; `ReconnectSetup = [.. InstallSetup, "Page.getFrameTree"]`; pomocnik zdarzenia z `loaderId`.
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests.{Reconnect,Renew,Probe,Session}.cs` -- dosłowne listy metod na reconnekcie i adopcji dostają odczyt drzewa -- zmiana zamierzona, reguła „exactly” jest nieaktualna; nazwy testów bez zmian.
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests.DocumentReload.cs` (nowy, partial) -- po teście na każdy wiersz macierzy, drop i Renew przez `Theory`; Failed i J4 na `J4Pump` w `Foreground` i `Background`; adoptowana sesja po `CdpLost` z reloadu restartuje się przez J4 bez `startReusedAdopted`; `Renew` po tym `CdpLost` daje `noCdp`; kolejność `getFrameTree` po rejestracji skryptu; żaden scenariusz nie wysyła `Runtime.enable`.
- [x] `tools/check-browserhost-reload.ps1` (nowy) -- żywy smoke według Design Notes -- wymaganie z Notes story.
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/probes/dw56-netflix-reload-probe.mjs` (nowy) -- sonda kryterium 6 według Design Notes.
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- w AD-1 „po reconnecie i przy adopcji także `Page.getFrameTree`”, w AD-10 usunąć „do zbudowania”; `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-56 `status: done 2026-10-31`, w konwencji zamkniętych wpisów.
- [x] Mutacje -- dla każdej gałęzi z listy w Verification zmienić kod, uruchomić `BrowserHostTests.DocumentReload`, zapisać oblany test w Implementation Notes, przywrócić kod i potwierdzić `git diff`.

**Acceptance Criteria:**
- Given przerwa CDP bez nowego dokumentu, także po `pushState`, when reconnect się udaje, then na nowej sesji nie ma `Page.reload`, stan aplikacji się nie zmienia, a na żywym Edge `performance.timeOrigin` zostaje ten sam.
- Given główna ramka załadowała nowy dokument w przerwie, when reconnect się udaje, then idzie dokładnie jeden `Page.reload` bez UI, także w `Background`, nowy dokument wysyła `hello`, `pageHello.webdriver` jest `false`, a `Runtime.enable` nie pada.
- Given host wysłał reload, when `hello` nie przychodzi w `cdpReconnectTimeout` albo `Page.reload` zwraca błąd, then log podaje przyczynę, idzie jeden `CdpLost` dokładnie po terminie liczonym od reloadu, kafelek jest `Failed`, a J4 przywraca aplikację.
- Given host czeka na `hello`, when przychodzi Stop, wyjście procesu, zerwanie albo Renew, then nie ma `CdpLost` z tego czekania, a błąd odczytu drzewa to nieudana próba reconnectu.
- Given adopcja albo pierwsze odnowienie bez znanego dokumentu, when sesja jest gotowa, then host zapisuje odniesienie bez porównania i reloadu.
- Given Netflix na `/watch`, zalogowany profil, UM760, okno zminimalizowane i pauza z sondy, when sonda robi `Page.reload`, then plan zapisuje, czy odcinek wznawia się bez OK i czy pozycja zostaje; bez sesji Netflixa albo przy `limit` kryterium dostaje „nie dotyczy” z powodem.

## Implementation Notes

Maszyna: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), odczyt poleceniem z `AGENTS.md` 2026-10-31. Weryfikacja offline tej sesji jest w sekcji niżej; żywe przebiegi należą do sesji nadrzędnej i nie zostały tu uruchomione.

**Odstępstwa od szkicu.** Po `Detach` i `cdp.Dispose()` doszło `if (session.Stopping) return;`, jak w `OnCdpClosed`: Stop, który wszedł między warunek a `Detach`, dostaje jeszcze ten kanał, a `CdpLost` nie może iść za nim. `FakeProcess.ExitedUnseen` to nowy seam testowy (proces martwy, watcher jeszcze nie widział), bo bez niego klauzula `session.Process` nie ma własnego testu. `Setup_failure_on_reconnect_disposes_the_transport_and_keeps_trying` dostał wiersz `Page.getFrameTree`; dosłowne `Length == 4` w `Renew.cs:102` też musiało się zmienić, choć nie było na liście Code Map. Sonda klika pierwszy profil jak `tools/pause-measure.ps1`, a `notApplicable: profile-gate` daje dopiero, gdy ekran profili zostaje.

**Mutacje** (`*BrowserHostTests.Document_*`, 18 przebiegów, wszystkie oblane; `git diff` i hash `BrowserHost.Document.cs` po przywróceniu identyczne jak przed). Warunek końca czekania jest celowo nadmiarowy, więc K4 wymaga zdjęcia kilku warstw naraz; poniżej dokładnie, co zmieniono.

| Mutacja | Zmiana | Oblany test (przykład) |
|---|---|---|
| Porównanie zawsze „inny” (K1) | `CheckDocument` zwraca `true` | `Document_same_after_push_state_is_not_reloaded_and_nothing_waits_for_hello` |
| Porównanie zawsze „ten sam” (K2) | `CheckDocument` zwraca `false` | `Document_replaced_gets_one_reload_and_hello_ends_the_wait` |
| Drugi `Page.reload` (K2) | druga wysyłka zaraz po pierwszej | `Document_tree_is_read_after_the_install_on_the_new_session` |
| `NoteNavigated` bez `MarkInstalled` (K2) | bez warunku `_scriptInstalled` | `Document_committed_before_the_script_registration_reply_is_reloaded` |
| Odczyt drzewa przed `InstallAsync` (K2) | zamiana kolejności | `Document_tree_is_read_after_the_install_on_the_new_session` |
| Czekanie bez terminu (K3) | CTS bez czasu | `Document_reload_without_hello_is_one_cdp_lost_exactly_after_the_timeout_from_the_reload` |
| `CdpLost` od razu przy błędzie reloadu (K3) | `_post` w `catch` | `Document_reload_error_logs_the_reason_and_waits_to_the_deadline` |
| Bez `Detach` przed `CdpLost` (K3) | bez `Detach`; drugi przebieg także bez `Dispose` | `Document_reload_without_hello_is_one_cdp_lost_exactly_after_the_timeout_from_the_reload`; bez `Dispose` też `Document_cdp_lost_of_an_adopted_session_leaves_no_channel_for_a_reusing_start` |
| `CdpLost` mimo Stopu (K4) | warunek tylko `hello` i proces, bez `Stopping` po `Detach` | `Document_stop_during_the_wait_ends_it_without_cdp_lost` |
| Mimo wyjścia procesu (K4) | bez klauzuli `session.Process`; drugi przebieg: warunek tylko `hello` i bez `Stopping` po `Detach` | `Document_deadline_after_the_process_died_but_before_the_watcher_saw_it_is_no_cdp_lost` |
| Mimo zamkniętego kanału (K4) | bez `Closed` i `!deadline` w warunku, wynik `Detach` ignorowany | `Document_outage_during_the_wait_is_settled_by_the_next_reconnect_with_its_own_reload` |
| Błąd odczytu drzewa jako sukces (K4) | `catch (CdpException)` daje `L1` | `Document_unread_frame_tree_on_reconnect_is_a_failed_attempt_and_the_loop_goes_on` |
| `PageAnswered` usunięte z `hello` (K2) | bez wywołania | `Document_replaced_gets_one_reload_and_hello_ends_the_wait` |
| `PageAnswered` usunięte z `RejectPageVersion` (spoza listy) | bez wywołania | `Document_page_version_rejection_during_the_wait_ends_it_without_cdp_lost` |
| Reload przy `null` (K5) | `CheckDocument` przy `null` zwraca `true` | `Document_first_reconnect_without_a_known_document_saves_it_and_the_next_one_compares` |
| Reload przy adopcji (K5) | `ReloadReplacedDocumentAsync` po `CheckDocument` w adopcji | `Document_adoption_saves_the_reference_without_a_reload_and_a_later_reconnect_compares` |

Pierwsza wersja mutacji „mimo Stopu” i „mimo wyjścia” (sam warunek) przeżyła albo oblewała tylko test `ExitedUnseen`, bo `Stopping` po `Detach` i `Detach` w `OnCdpClosed` to kolejne warstwy tej samej ochrony. Sam `Document_process_exit_during_the_wait_ends_it_without_cdp_lost` nie oblał żadnej mutacji tej gałęzi; prawdopodobnie `OnCdpClosed` zdejmuje przy prawdziwym wyjściu kanał przed czekaniem, czego ten przebieg nie potwierdził osobno.

**Offline (UM760, 2026-10-31).** `dotnet build MediaStation.slnx -c Release`: 0 ostrzeżeń, 0 błędów. `dotnet test MediaStation.slnx -c Release --no-build`: 1723 przechodzi, 0 pominiętych. `npm test` w `web/`: 182 przechodzi. `git diff --stat 59684f0 -- web src/MediaStation.Core`: pusto. Największe pliki: `BrowserHost.Probe.cs` 317 wierszy, `BrowserHostTests.DocumentReload.cs` 735. `ParseFile` (pwsh i Windows PowerShell) i `node --check` bez błędów; czyste funkcje sondy i wyrażenia strony sprawdzone osobno poza Netflixem.

**Offline po poprawkach z przeglądu (UM760, 2026-10-31).** Ten akapit zastępuje liczby z poprzedniego. Build: 0 ostrzeżeń, 0 błędów. `dotnet test MediaStation.slnx -c Release --no-build`: pierwszy przebieg 1732 z 1733 (nazwa oblanego testu niezapisana), kolejny 1733 z 1733, potem 4 przebiegi samych testów Core bez porażki, 0 pominiętych. Wyjaśnienie niestabilności jest w `deferred`. `npm test`: 182. `git diff --stat <baseline_revision> -- web src/MediaStation.Core`: pusto. Największy plik testów: `BrowserHostTests.DocumentReload.cs`, 838 wierszy.

**Mutacje nowych testów, sesja nadrzędna, na kopii poza repo; każda oblała właściwy test.**

| Mutacja | Oblany test |
|---|---|
| Adopcja bez `MarkInstalled` | `Document_adopted_channel_navigation_moves_the_reference` |
| `NoteNavigated` nad warunkiem głównej ramki | `Document_child_frame_navigation_does_not_move_the_reference` |
| Odrzucony komunikat strony kończy czekanie | `Document_bad_envelope_during_the_wait_does_not_end_it` (5 przypadków) |
| `catch` reloadu bez filtra zamkniętego kanału | `Document_channel_closing_with_the_reload_reply_held_is_settled_by_the_next_reconnect` (2 przypadki) |

**Żywe, sesja nadrzędna, UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), Edge 156.0.4314.50, 2026-10-31.** Ten akapit zastępuje wcześniejsze „nie uruchomione”. `foreground.lock` nie istniał przed żadnym przebiegiem, a `MediaStation-PauseMeasure` trzymał wariant `product`. Dowody leżą w `%LOCALAPPDATA%\MediaStation\logs`.

| Polecenie | Wynik |
|---|---|
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0 |
| `tools/check-browserhost-reload.ps1` | kod 0, `browserhost-reload-evidence-20261031-012503`, screenshoty `same-document`, `replaced-document`, `missing-hello`, `j4-restored` |
| `tools/check-browserhost-e2e.ps1 -SelfTest` | kod 0, każda z 25 mutacji psuje dokładnie swój wiersz |
| `tools/check-browserhost-e2e.ps1` | kod 0, `browserhost-e2e-20261031-013733`, 5 faz, 11 wierszy pass, izolacja ok |
| `dw56-netflix-reload-probe.mjs` | kod 0, trzy przebiegi, wynik niżej |

Smoke na końcowym kodzie:
- **Krok 1, ten sam dokument:** `timeOrigin` bez zmian, ścieżka `/` → `/dw56-spa-route`, `pageReloaded` 0, `cdpDocumentReplaced` 0, `pageHello` 1 → 1, `cdpLost` 0.
- **Krok 2, inny dokument, pierwsze podejście:** `cdpDocumentReplaced {trigger: renewSession}`, `pageReloaded` 1, `navType: reload`, nowy `pageHello {webdriver: false}`, stan przed reloadem `background`, `cdpLost` 0, a screenshot pokazuje shell i kafelek „W tle · wstrzymane”.
- **Krok 3, brak `hello`:** `cdpLost {reason: helloTimeout, trigger: renewSession}` raz, 30,011 s po `pageReloaded`, `cdpLostHandled` `failed` raz, `pageHello` 2 → 2.
- **J4:** dwa OK (AppMenu, „Uruchom ponownie”), `failed>stopping`, `stopping>starting`, `starting>foreground`, nowy `pageHello {webdriver: false}`.

**Poprawka smoke'a po pierwszym przebiegu.** Pierwszy przebieg dał kod 2 (`browserhost-reload-evidence-20261031-010258`): trzy razy bez `cdpDocumentReplaced`. Log pokazał `pageHello` ok. 1,5 s po `cdpReconnected`, czyli commit po rejestracji skryptu. Wybudzenie chowa okno, a timer strony z punktu 2 smoke'a w Design Notes jest wtedy dławiony. Host zachował się poprawnie: dokument załadowany po rejestracji sam wysłał `hello`, bez reloadu. Teraz połączenie CDP jest otwarte przed wybudzeniem i zaraz po nim wysyła `location.href`, bez timera. Ten fragment Design Notes opisuje pierwszą wersję.

**Kryterium 6: pomiar Netfliksa.** Kopia zalogowanego profilu, flagi AD-1 z `--kiosk` i `--mute-audio`, okno zminimalizowane `SW_SHOWMINNOACTIVE`, pauza `video.pause()`, jeden tytuł, `visibilityState: hidden`, ekran `watch`, `readyState: 4`.

| Przebieg | Sonda | Przed reloadem | Pierwsza próbka po reloadzie | Po 60 s | Wznowienie bez OK | Pozycja |
|---|---|---|---:|---:|---|---|
| 1 | przed poprawkami z przeglądu | `paused: true`, 105,43 s | 105,39 s | 160,50 s | tak | nie liczy się: ta wersja nie wymagała odtwarzania przed pauzą |
| 2 | końcowa, ≥ 30 s odtwarzania | `paused: true`, 185,49 s | 155,17 s | 210,28 s | tak | cofnięta o 30,32 s |
| 3 | końcowa, ≥ 30 s odtwarzania | `paused: true`, 232,94 s | 202,63 s | 257,74 s | tak | cofnięta o 30,31 s |

- **Czy odcinek wznawia się bez OK: tak**, we wszystkich trzech przebiegach, także w ukrytym oknie.
- **Czy pozycja zostaje: nie dokładnie.** W obu ważnych przebiegach wraca o 30,3 s, czyli o czas odtwarzania na tej stronie, do pozycji, od której strona zaczęła. Wniosek, że to ostatnia zakładka zapisana przez Netflixa, jest hipotezą. Dłuższego odtwarzania przed reloadem nie mierzono, więc nie wiadomo, czy strata może być większa niż 30 s.
- `positionKept` sondy ma tolerancję 30 s, więc daje `false` przy 30,3 s; progu nie dostrajano do wyniku.

Wynik przeczy założeniu „w `hidden` Netflix nie startuje odtwarzania” dla reloadu, więc zdanie o braku pomiaru w AD-10 zastąpiono tym wynikiem. Zgodnie z Notes story zachowanie się nie zmienia, a ocena należy do odbioru epiki. Częstotliwość nawigacji przy wybudzeniu i powtórka ścieżką produktu też należą do odbioru.

**Do handoffu.**
- Reload w `Background` wznawia odcinek w ukrytym oknie i cofa go o ok. 30 s. Kafelek pokazuje wtedy „W tle · wstrzymane”, a R7 i AD-5 każą zastać odcinek na pauzie. Krok `pause` z wpisu 17 działa przy opuszczaniu aplikacji, nie po reloadzie. Wpis w `deferred`.
- Błąd `Page.reload` czeka do terminu, więc kafelek przechodzi w `Failed` po 30 s, a nie od razu. `hello`, które mimo błędu przyjdzie, nie daje awarii, choć tekst kryterium 3 można czytać ściślej (Design Notes).
- Adopcja czyta `Page.getFrameTree`, więc w AD-1 przybyło „przy adopcji”, choć Boundaries mówią o reconnekcie. Lista metod się nie zmieniła, a wymaga tego kryterium 5.
- Pomiar działał z `--mute-audio`, więc reguły audio nie sprawdza. Ścieżki produktu też nie, bo to czyste Edge bez PageRuntime.
- Tylko testy jednostkowe mają: reset TCP z podmianą dokumentu (`check-browserhost-cdp-reset.ps1` wymaga UAC), `reloadFailed` i reload w `Foreground` (smoke zawsze budzi do `Background`).

## Plan Change Log

## Review Triage Log

### 2026-10-31 — Review pass
- verdicts: 49 findings — high 0, medium 7, low 38, false 4, maybe-false 0
- findings:
  - `[medium]` `[patch]` Blind: `waitPlayed` nie wymaga ruchu pozycji — potwierdzone i ważne: przebieg 1 dawał fałszywe „pozycja zostaje”. `waitPlayed` liczy teraz odtwarzanie od pierwszej pozycji; pomiar powtórzony.
  - `[low]` `[patch]` Blind: sonda nie sprawdza warunków wstępnych — dodane `notApplicable: precondition-not-met`.
  - `[low]` `[patch]` Blind: brak wideo po reloadzie czytany jako „nie wznowił” — wyniki `null` i powód z ostatniego ekranu.
  - `[low]` `[patch]` Blind: kontrola zajętego profilu przepuszcza `NaN` — liczy się tylko dokładne 0.
  - `[low]` `[reject]` Blind: sonda nie trzyma `foreground.lock` — wariant `product` trzyma pauzę do ok. 02:28 UTC, a przebiegi skończyły się przed 01:50 UTC, więc do kolizji nie doszło; narzędzie jest krótkie, a blokada to nowa logika.
  - `[low]` `[reject]` Blind: CDP sondy bez limitu czasu — rzadkie w narzędziu uruchamianym ręcznie, a limit to nowy mechanizm; żaden przebieg się nie zawiesił.
  - `[low]` `[reject]` Blind: `hello` nie jest związane z reloadem — wymaga nadmiarowego reloadu z wąskiego okna i potem milczącego dokumentu ze skryptem; naprawa to nowy stan.
  - `[low]` `[reject]` Blind: gałąź `null` w `CheckDocument` zapisuje nieznany dokument — to wprost kryterium 5, a przypadek jest rzadki.
  - `[low]` `[patch]` Blind: brak testu iframe z `loaderId` i zdarzenia bez `loaderId` — dodane testy `Document_child_frame_*` i `Document_navigation_without_a_loader_id_*`.
  - `[low]` `[patch]` Blind: smoke nie sprawdza stanu i braku UI — dodane porównanie `appStateChanged` i shell na pierwszym planie.
  - `[low]` `[patch]` Blind: żywe luki poza handoffem — `helloTimeout` i J4 dostały krok 3 smoke'a; reszta jest w „Do handoffu”.
  - `[low]` `[reject]` Blind: wynik o wznowieniu bez drogi odbioru — naprawa to edycja planu tej budowy; skutki są w Auto Run Result.
  - `[low]` `[patch]` Blind: AD-1 i AD-10 rozjechane z kodem — tekst poprawiony, także po pomiarze pozycji.
  - `[low]` `[reject]` Blind: sprzeczności planu i rejestru — naprawa to edycja planu; linia `decision` DW-56 to datowana historia.
  - `[low]` `[reject]` Edge: zerwanie po `frameNavigated` z reloadu, przed `hello` — dokument ma skrypt, więc most działa; AD-10 zakazuje watchdoga po samym reconnecie.
  - `[low]` `[reject]` Edge: `hello` przed commitem nadmiarowego reloadu — ta sama uwaga co wiersz Blind o `hello`.
  - `[low]` `[reject]` Edge: stara pętla uzbraja czekanie po nowej — wymaga zastoju ponad 250 ms między dwoma wierszami; naprawa to dodatkowy warunek.
  - `[low]` `[reject]` Edge: Start w czasie czekania używa adoptowanej sesji — kafelek i tak przejdzie w `Failed`, a J4 działa; wąskie okno.
  - `[low]` `[reject]` Edge: CDP sondy bez limitu czasu — jak wiersz Blind.
  - `[low]` `[patch]` Edge: warunki wstępne sondy — ta sama poprawka `precondition-not-met`.
  - `[low]` `[patch]` Edge: skok do zakładki liczony jako ruch — ruch tylko między sąsiednimi próbkami z `readyState >= 2` i `paused: false`.
  - `[medium]` `[patch]` Edge: `waitPlayed` przy zakładce ponad 30 s — ta sama poprawka co pierwszy wiersz.
  - `[low]` `[reject]` Edge: port 9432 zajęty przez inną przeglądarkę — port spoza AD-11, narzędzie ręczne.
  - `[low]` `[reject]` Edge: błąd `spawn` zostawia kopię profilu — zdarzenie rzadkie, Edge jest sprawdzany na wejściu, a naprawa to nowa obsługa błędu.
  - `[low]` `[patch]` Edge: czekanie na blokadę po kontrolach w smoke'u — `Wait-ForegroundLock` idzie pierwsze.
  - `[low]` `[patch]` Edge: asercja `timeOrigin` nie może oblać — zastąpiona `navType: reload`.
  - `[low]` `[patch]` Edge: kryterium 6 po reloadzie bez wideo — ta sama poprawka co wiersz Blind.
  - `[medium]` `[patch]` Gap: `MarkInstalled` przy adopcji bez testu — dodany `Document_adopted_channel_navigation_moves_the_reference`; mutacja go oblewa.
  - `[medium]` `[patch]` Gap: nawigacja iframe a odniesienie — dodany `Document_child_frame_navigation_does_not_move_the_reference`; mutacja go oblewa.
  - `[medium]` `[patch]` Gap: odrzucony komunikat w czasie czekania — dodany `Document_bad_envelope_during_the_wait_does_not_end_it`; mutacja oblewa 5 przypadków.
  - `[low]` `[patch]` Gap: zamknięcie kanału przy wstrzymanej odpowiedzi na reload — dodany test z `Dropped` i `Renewed`; mutacja oblewa 2 przypadki.
  - `[low]` `[patch]` Gap, inne: `timeOrigin` nie dowodzi reloadu — ta sama poprawka `navType`.
  - `[low]` `[patch]` Gap, inne: komentarz `BrowserHostTests.cs:44` — poprawiony.
  - `[low]` `[reject]` Intent: odtwarzanie bez przerwy wynika tylko z braku reloadu — story przenosi ścieżkę produktu do odbioru epiki.
  - `[low]` `[reject]` Intent: żywe zerwanie gniazda tylko w testach — reset wymaga UAC, a oba wyzwalacze idą tą samą pętlą.
  - `[low]` `[reject]` Intent: gałąź „ten sam dokument” bez wpisu w logu — smoke rozróżnia ją przez `timeOrigin`, a testy przez odniesienie; nowy wpis niczego by nie zmienił.
  - `[low]` `[reject]` Intent: żywy reload tylko w `Background` — zapisane w „Do handoffu”; `Foreground` sprawdza odbiór epiki.
  - `[false]` `[reject]` Intent: `webdriver` tylko z fixture'u — żywy smoke asertuje `pageHello.webdriver: false` po reloadzie.
  - `[false]` `[reject]` Intent: „most działa” to tylko `hello` — AD-10 mówi wprost, że `hello` potwierdza most, a transport host → page jest poza zakresem.
  - `[low]` `[reject]` Intent: podmiana w smoke'u jest wymuszona — innej drogi bez UAC nie ma.
  - `[medium]` `[patch]` Intent: kryterium 3 nigdy nie szło na żywo — krok 3 smoke'a: `helloTimeout` po 30,011 s, `Failed`, J4.
  - `[low]` `[reject]` Intent: `hello` po błędzie reloadu kasuje awarię — świadoma decyzja z Design Notes, zapisana w handoffie.
  - `[low]` `[reject]` Intent: mutacje K4 wielowarstwowe — warstwy to celowa ochrona, a tabela zapisuje, co zdjęto.
  - `[low]` `[reject]` Intent: wstrzymany odczyt drzewa przy adopcji daje `Failed` — ten sam termin co wstrzymany setup; rzadkie.
  - `[false]` `[reject]` Intent: `_ = CheckDocument` przy adopcji to porównanie — przy `null` tylko zapisuje, a wynik jest odrzucany, więc reloadu nie ma.
  - `[low]` `[reject]` Intent: AD-1 przeredagowane mimo „must not change” — lista metod ta sama, a wymaga tego kryterium 5; zapisane w handoffie.
  - `[medium]` `[defer]` Intent: reload w `Background` a R7 — Notes story każą nie zmieniać zachowania; wpis w `deferred`.
  - `[false]` `[reject]` Intent: DW-56 zamknięte mimo DW-55 — dowód po resecie gniazda należy do osobnego, otwartego DW-55.
  - `[low]` `[reject]` Intent: AD-10 przepisane, choć wynik miał iść do planu — zdanie „nie zmierzono” było nieaktualne, a wynik i tak idzie do planu i handoffu.

### 2026-10-31 — Review pass
- verdicts: 42 findings — high 0, medium 5, low 34, false 3, maybe-false 0
- findings:
  - `[medium]` `[defer]` Blind: wpis 17 nie wie o DW-67, a DW-67 źle opisuje wpis 17 — potwierdzone: wpis 17 wysyła `pause` po odnowieniu sesji, a reload idzie później i bez faktu dla Orchestratora. Notes story zakazują zmiany zachowania, a rejestru i ticketów ta sesja nie zapisuje; nowa pozycja w `deferred`.
  - `[low]` `[defer]` Blind: pozycje „Do handoffu” bez drogi do planu odbioru — potwierdzone w `fp-acceptance/references/prepare.md:13-15`; nowa pozycja w `deferred` odsyła je do odbioru, bo pliku epiki ta sesja nie zapisuje.
  - `[low]` `[patch]` Blind: AD-5 brzmi bezwzględnie — dopisane zdanie o wyjątku z AD-10 i o ocenie przy odbiorze.
  - `[low]` `[reject]` Blind: cofnięcie o 30,3 s to dolna granica, a `positionKept` ma margines 0,3 s — potwierdzone, bo pierwsza próbka jest co najmniej 5 s po reloadzie. Odpowiedź na kryterium 6 („pozycja nie zostaje”) się nie zmienia, a naprawa to gęstsze próbki i nowy pomiar; zapisane w ryzykach.
  - `[low]` `[reject]` Blind: pomiar bez pliku z próbkami — kryterium 6 wymaga wyniku w planie, tamtych próbek zapis i tak nie odzyska, a to nowa logika narzędzia ręcznego.
  - `[low]` `[reject]` Blind: kod 0 przy błędach pomiaru — powód jest w JSON-ie, który czyta osoba zapisująca wynik, kodu nic nie konsumuje, a naprawa to nowa gałąź.
  - `[low]` `[patch]` Blind: AD-10 a zawieszony odczyt przy adopcji — kod i test bez zmian, zgodnie z wierszem o `Failed` niżej; AD-10 dostało zdanie o ścieżce `setupFailed`.
  - `[low]` `[reject]` Blind: zamknięcie kanału w czasie odczytu przy adopcji — potwierdzone: fałszywy Warn i `cdpConnected`, a po nich `cdpClosed` i pętla, która kończy się poprawnie. Okno jest wąskie, a naprawa to dodatkowy warunek.
  - `[low]` `[patch]` Blind: DW-68 zaniża ekspozycję — `StepToAttempt` czeka teraz na timer pętli, więc wyścig znika u źródła; rejestr bez zmian.
  - `[low]` `[reject]` Blind: smoke wstrzykuje Enter bez kontroli pierwszego planu — blokada jest sprawdzana na starcie, okno kolizji to około minuty smoke'a, a naprawa to nowa logika.
  - `[low]` `[patch]` Blind: kopia profilu zostaje bez sygnału — `profileCopyLeft` podaje ścieżkę, a kod wyjścia to 1. Limit czasu sprzątania odrzucony, jak CDP bez limitu w poprzednim przeglądzie.
  - `[low]` `[defer]` Blind: kontrakt `CdpLost` w Core — potwierdzone w `Messages.cs:81-84`; `<intent-contract>` zabrania zmian w `src/MediaStation.Core`; nowa pozycja w `deferred`.
  - `[low]` `[reject]` Blind: sprzeczności w planie — carried: naprawa to edycja planu tej budowy.
  - `[low]` `[patch]` Edge: kontrola `restore-bak` przed czekaniem na blokadę — `Copy-Item -Force` nadpisałby jedyną kopię `apps.json`; kontrola przeniesiona za `Wait-ForegroundLock`.
  - `[low]` `[patch]` Edge: wyścig zegara w `DocumentReload.cs:594-598` — ta sama poprawka `StepToAttempt`.
  - `[low]` `[reject]` Edge: `readyState < 2` we wszystkich próbkach daje `resumedWithoutOk: false` — potwierdzone, ale `positionAfter: null` i próbki są w wyniku, żaden przebieg tak się nie skończył, a naprawa to kolejna gałąź.
  - `[low]` `[reject]` Edge: skok pozycji do przodu po pierwszej próbce — rzadkie: sonda nie steruje odtwarzaczem po `play`, a przebiegi 2 i 3 pasują do 30 s odtwarzania; naprawa to nowa logika.
  - `[low]` `[reject]` Edge: przebieg przez północ UTC — potwierdzone, ale to fałszywy FAIL tylko na przełomie doby, ponowne uruchomienie go rozstrzyga, a naprawa to dodatkowa logika.
  - `[low]` `[reject]` Edge: `frameTreeUnread` przy zamkniętym kanale — ten sam przypadek co wiersz Blind o zamknięciu kanału.
  - `[medium]` `[patch]` Gap: brak testu reloadu, który zatwierdza dokument bez `hello` — dodane `NavigateAndSettle(next, "L3")`; mutacja `NoteNavigated` kończąca czekanie oblewa oba przypadki tego testu i nic poza nimi.
  - `[medium]` `[patch]` Gap: nowa Theory ma wyścig z DW-68 — poprawka `StepToAttempt` i `TimerRecordingTime`; 16 procesów: `Stale_session_*` 0 porażek na 960, `Document_*` 0 porażek w 64 przebiegach po 48 testów.
  - `[low]` `[reject]` Gap, inne: nazwa `Probe_adopts_..._installs_only_...` — plan świadomie zostawia nazwy, a asercja ma pełną listę metod.
  - `[low]` `[reject]` Intent: odtwarzanie bez przerwy wynika tylko z braku reloadu — carried: story przenosi ścieżkę produktu do odbioru epiki.
  - `[low]` `[reject]` Intent: stan aplikacji w smoke'u mierzony tylko po wybudzeniu — wybudzenie samo pokazuje shell, więc inny pomiar na żywo nie istnieje bez UAC; testy jednostkowe sprawdzają brak nowych faktów.
  - `[false]` `[reject]` Intent: „most działa” to tylko `hello` — carried: AD-10 mówi wprost, że `hello` potwierdza most, a transport host → page jest poza zakresem.
  - `[low]` `[reject]` Intent: żywy reload tylko w `Background` — carried: `Foreground` sprawdza odbiór epiki.
  - `[low]` `[reject]` Intent: przerwa i podmiana w smoke'u są syntetyczne — carried: reset wymaga UAC, a oba wyzwalacze idą tą samą pętlą.
  - `[low]` `[defer]` Intent: `reloadFailed` tylko na fake'u — potwierdzone; ta sama nowa pozycja w `deferred` co pozycje „Do handoffu”.
  - `[false]` `[reject]` Intent: J4 bez fizycznego pilota — `AGENTS.md` przypisuje fizyczne wejście odbiorowi całej epiki na UM760, więc to nie jest luka tej story.
  - `[low]` `[reject]` Intent: `Document_process_exit_*` nie oblał żadnej mutacji — carried: warstwy to celowa ochrona, a plan zapisuje, co zdjęto.
  - `[low]` `[defer]` Intent: brak reloadu przy adopcji bez żywego dowodu — potwierdzone: `pageReloaded` jest tylko w `check-browserhost-reload.ps1`, a e2e przypina wiersze mutacjami; ta sama nowa pozycja w `deferred`.
  - `[low]` `[reject]` Intent: wstrzymany odczyt drzewa przy adopcji daje `Failed` — carried: ten sam termin co wstrzymany setup; rzadkie.
  - `[false]` `[reject]` Intent: przeniesienie „odtwarzanie nie jest przerwane” do odbioru to wniosek planu — Notes story same definiują sprawdzenie tego ryzyka: żywy smoke, w którym `pushState` i reconnect nie dają `Page.reload`, a ten przechodzi.
  - `[low]` `[reject]` Intent: mutacje K4 zdejmują kilka warstw naraz — carried: warstwy to celowa ochrona, a tabela zapisuje, co zdjęto.
  - `[low]` `[reject]` Intent: DW-67 mówi „ok. 30 s” bez zastrzeżenia, a `positionKept` ma margines 0,3 s — ta sama sprawa co wiersz Blind; rejestru ta sesja nie zapisuje, zastrzeżenie jest w ryzykach.
  - `[low]` `[reject]` Intent: AD-1 i AD-10 zmienione razem z kodem — carried: lista metod ta sama, wymaga tego kryterium 5, a wynik idzie do planu i handoffu.
  - `[medium]` `[defer]` Intent: reload w `Background` a R7 i reguła audio — carried: Notes story każą nie zmieniać zachowania; pozycja już jest w `deferred`, więc nie dochodzi druga.
  - `[medium]` `[defer]` Intent: „żaden krok nie zatrzymuje go” w DW-67 to prognoza, bo wpis 17 ma `pause` po odnowieniu sesji — ta sama nowa pozycja w `deferred` co pierwszy wiersz tego przeglądu.
  - `[low]` `[reject]` Intent: wynik bez drogi do użytkownika — carried: naprawa to edycja planu; DW-67 jest otwarty i odsyła do odbioru, a Notes epiki wymieniają wynik kryterium 6.
  - `[low]` `[reject]` Intent: zerwanie po `frameNavigated` z reloadu, przed `hello` — carried: dokument ma skrypt, a AD-10 zakazuje watchdoga po samym reconnecie.
  - `[low]` `[reject]` Intent: dowolne `hello` kończy czekanie — carried: wymaga nadmiarowego reloadu z wąskiego okna i potem milczącego dokumentu ze skryptem.
  - `[low]` `[reject]` Intent: `null` po adopcji albo nieodczytanym drzewie nie wykrywa podmiany — carried: to wprost kryterium 5, a przypadek jest rzadki.

## Design Notes

**Odniesienie.** Znaczy „ostatni dokument, o którym wiadomo, że ma skrypt”. `frameNavigated` przesuwa je tylko na bieżącym kanale po `MarkInstalled`, bo dokument zatwierdzony przed rejestracją skryptu nie ma PageRuntime. Odczyt drzewa go nie przesuwa, poza zapisem przy `null`, więc po wykryciu podmiany odniesienie stoi aż do `frameNavigated` z reloadu. Dzięki temu nieudana próba albo zerwanie przed reloadem nie zamienia dokumentu bez skryptu w „znany”. Przez kilka milisekund po odpowiedzi na rejestrację i przy nawigacji między odpowiedzią drzewa a porównaniem może paść nadmiarowy reload. To świadomie bezpieczny kierunek: świeżo nawigowana strona nic nie odtwarza.

**Czekanie po reloadzie.** Termin liczy się od tuż przed wysłaniem reloadu, a `hello` jest uzbrojone wcześniej, bo może wyprzedzić odpowiedź.

```csharp
var hello = session.ExpectHello();
using var deadline = new CancellationTokenSource(_cdpReconnectTimeout, _time);
using var linked = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token, session.StopToken);
var reason = "helloTimeout";
// Page.reload z linked.Token: sukces → `pageReloaded`; CdpException przy żywym kanale → reason = "reloadFailed", `pageReloadFailed {reason: ex.Message}`.
// Potem Task.WhenAny(hello, cdp.Closed).WaitAsync(linked.Token); CdpException na zamkniętym kanale i anulowanie rozstrzyga warunek niżej.
if (hello.IsCompleted || cdp.Closed.IsCompleted || session.Stopping || session.StopToken.IsCancellationRequested
    || !deadline.IsCancellationRequested || session.Process is not { HasExited: false }) return;
if (!session.Detach(cdp)) return;   // ktoś inny zabrał kanał: bez CdpLost
cdp.Dispose();                      // jak po CdpLost z pętli: brak kanału, TryReuseAdopted odpada, Renew daje noCdp
// `cdpLost` (Warn) {appId, timeoutSeconds, reason, trigger}, potem _post(new CdpLost(appId)).
```

Całość w `try` z `catch (Exception) when (ex is not OutOfMemoryException)` i wpisem `cdpReconnectFailed`, jak w `ReconnectAsync`. `Reconnecting` jest już `false`, więc Renew w czasie czekania działa normalnie.

**Błąd `Page.reload` czeka do terminu.** Kryterium 3 mówi „dokładnie po terminie” dla obu przyczyn, a AD-10 nie podaje innego czasu. Jedna ścieżka jest też prostsza, a `hello`, które mimo błędu przyjdzie, nie daje fałszywej awarii. Koszt: przy rzadkim błędzie kafelek przechodzi w `Failed` po 30 s, a nie od razu. Decyzja do pokazania w handoffie.

**Adopcja i błąd odczytu.** AD-10 nazywa błąd nieudaną próbą tylko na reconnekcie. Adopcja nie ma pętli, a odniesienie służy tylko następnemu porównaniu, więc błąd odczytu nie ma prawa zamienić zdrowej przejętej strony w `Failed`. Zostaje przypadek „pierwsze odnowienie bez znanego dokumentu”.

**Smoke `tools/check-browserhost-reload.ps1`.** Windows PowerShell, jak pozostałe `check-browserhost-*`. Nie wymaga podniesienia uprawnień, bo przerwę daje `RenewSession` po syntetycznym wybudzeniu, a nie reset TCP. Kopia publikacji w `%TEMP%` z `browserhost-sample`, kafelek `browserhost-check`, port 9237, `apps.json` przywracany w `finally`, profil testowy usuwany; nigdy `netflix`. Przed startem sprawdza `foreground.lock` i czeka na jego zwolnienie albo martwy `pid`.
1. Start, `pageHello`. Osobnym krótkim połączeniem CDP `Runtime.evaluate`: odczyt `timeOrigin`, potem `history.pushState`. Wybudzenie, `cdpReconnected {trigger: renewSession}`. Asercje: zero `pageReloaded` i `cdpDocumentReplaced`, ten sam `timeOrigin`, zmieniony `location.pathname`, liczba `pageHello` bez zmian, po 5 s bez `cdpLost`.
2. Odczekać okno deduplikacji wybudzenia. `Runtime.evaluate` z `setTimeout(() => location.href = <ta sama strona z ?swap=1>, 100)` i od razu wybudzenie, żeby commit wpadł w 250 ms przed pierwszą próbą. Asercje: `cdpDocumentReplaced`, jeden `pageReloaded`, nowy `pageHello {webdriver: false}`, inny `timeOrigin`, bez `cdpLost`. Stan przed reloadem to `Background`, bo wybudzenie pokazuje shell. Commit poza oknem nie daje `cdpDocumentReplaced`, więc taki przebieg jest ponawiany do 3 razy; trzy chybione to wynik „nierozstrzygnięty”, kod 2, nie PASS.
Screenshot po każdym kroku, `measurements.jsonl` w `logs\browserhost-reload-evidence-<ts>`. Kod 0 = PASS.

**Sonda `dw56-netflix-reload-probe.mjs`.** Styl sondy DW-56. Port spoza AD-11, flagi AD-1 z `--kiosk` i `--mute-audio`, kopia `profiles\netflix` bez katalogów cache w katalogu tymczasowym. Odmawia, gdy `foreground.lock` żyje albo profil jest zajęty. `/browse`, `/watch/<id>` jak w `tools/pause-measure.ps1`, odtwarzanie do ≥ 30 s. Rozpoznanie braku sesji, profili albo `limit` daje `notApplicable` z powodem. Potem `video.pause()`, minimalizacja `ShowWindow(SW_SHOWMINNOACTIVE)` przez potomny `powershell`, próbka przed reloadem, `Page.reload`, próbki co 5 s przez 60 s: `paused`, `currentTime`, `readyState`, `visibilityState`, ekran. Wynik JSON na stdout: `resumedWithoutOk`, `positionBefore`, `positionAfter`, `positionKept` (różnica ≤ 30 s). Na końcu `/browse`, zamknięcie drzewa, usunięcie kopii. Bez `Runtime.enable`, a w wyniku bez `/watch/<id>`, adresu e-mail i nazw profili.

## Verification

**Offline (sesja implementująca):**
- `dotnet build MediaStation.slnx -c Release` -- 0 ostrzeżeń, 0 błędów.
- `dotnet test MediaStation.slnx -c Release --no-build` -- wszystko przechodzi, 0 pominiętych, więcej niż 1684.
- `npm test` w `web/` -- 182 przechodzi; `git diff --stat <baseline_revision> -- web src/MediaStation.Core` -- pusto.
- `wc -l` na `BrowserHost*.cs` i `BrowserHostTests*.cs` -- ≤ 600 i ≤ 1000.
- Parsowanie obu nowych skryptów: `[System.Management.Automation.Language.Parser]::ParseFile` i `node --check` -- bez błędów.

**Mutacje (każda ma oblać test w `BrowserHostTests.DocumentReload`):** porównanie zawsze „inny” (K1); porównanie zawsze „ten sam” (K2); drugi `Page.reload` (K2); `NoteNavigated` bez warunku `MarkInstalled` (K2); odczyt drzewa przed `InstallAsync` (K2); czekanie bez terminu (K3); `CdpLost` natychmiast przy błędzie reloadu (K3); bez `Detach` przed `CdpLost` (K3); `CdpLost` mimo Stopu (K4); mimo wyjścia procesu (K4); mimo zamkniętego kanału (K4); błąd odczytu drzewa jako sukces (K4); `PageAnswered` usunięte z `hello` (K2); reload przy `null` (K5); reload przy adopcji (K5).

**Żywe (sesja nadrzędna, UM760, po sprawdzeniu `foreground.lock`):**
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` -- kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-reload.ps1` -- kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-e2e.ps1` -- kod 0; `-SelfTest` -- kod 0.
- `node _bmad-output/initiative-mediastation-mvp/architecture-mediastation/probes/dw56-netflix-reload-probe.mjs` -- wynik zapisany w planie albo „nie dotyczy” z powodem.

Reset TCP (`check-browserhost-cdp-reset.ps1`) wymaga UAC, którego przebieg bez nadzoru nie potwierdzi, więc zerwanie gniazda z podmianą pokrywają testy jednostkowe, a żywy przebieg idzie przez `RenewSession`. Oba wyzwalacze używają tej samej pętli.

## Auto Run Result

Status: built

**Zmiana.** Po reconnekcie host czyta `Page.getFrameTree` po rejestracji skryptu i porównuje `loaderId` z ostatnim dokumentem, o którym wiadomo, że ma skrypt. Ten sam dokument nie jest ruszany. Inny dostaje jeden `Page.reload`, a brak `hello` w `cdpReconnectTimeout` od reloadu daje jeden `CdpLost`, czyli `Failed` i J4. Adopcja i pierwszy reconnect bez znanego dokumentu tylko zapisują odniesienie.

**Pliki.**
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Document.cs` -- nowy: odczyt `loaderId`, reload i czekanie na `hello`.
- `BrowserHost.Session.cs` -- odniesienie, flaga skryptu na kanale, czekanie na odpowiedź strony.
- `BrowserHost.Reconnect.cs`, `.Probe.cs`, `.Cdp.cs`, `.PageMessages.cs`, `BrowserHost.cs` -- podpięcie detekcji i doc klasy.
- `tests/MediaStation.Core.Tests/BrowserHostTests.DocumentReload.cs` -- nowy: testy macierzy, J4 na prawdziwym Orchestratorze; w tym przeglądzie nawigacja bez `hello` przed terminem.
- `BrowserHostTests.Support.cs`, `BrowserHostTests.cs` -- fake `getFrameTree`; w tym przeglądzie `TimerRecordingTime`, a `StepToAttempt` czeka na timer pętli.
- `BrowserHostTests.{Reconnect,Renew,Probe,Session}.cs`, `MediaStation.Core.Tests.csproj` -- listy metod, link.
- `tools/check-browserhost-reload.ps1` -- nowy żywy smoke; w tym przeglądzie kontrola `restore-bak` po czekaniu na blokadę.
- `architecture-mediastation/probes/dw56-netflix-reload-probe.mjs` -- nowa sonda kryterium 6; w tym przeglądzie ścieżka pozostawionej kopii i kod 1.
- `architecture-mediastation.md` -- AD-1, AD-10; w tym przeglądzie odesłanie w AD-5 i zawieszony odczyt przy adopcji w AD-10.
- `deferred-work.md` -- zamknięcie DW-56 oraz DW-67 i DW-68 dopisane przez orkiestratora; ta sesja ich nie zmieniała.

**Ten przegląd (follow-up, thorough, 4 soczewki, 42 uwagi).** Wiersz po wierszu w Review Triage Log.

Poprawki, 8 wierszy w 6 grupach:
- `medium`: test reloadu, który zatwierdza dokument bez `hello`.
- `medium`: wyścig zegara w `StepToAttempt`, 3 wiersze.
- `low`: odesłanie w AD-5, zawieszony odczyt w AD-10, ścieżka kopii profilu w sondzie, kolejność kontroli `restore-bak`.

Odroczone, 3 nowe pozycje w `deferred`:
- kolejność `pause` z wpisu 17 względem reloadu (`medium`);
- żywe luki do odbioru epiki (`low`);
- dokumentacja `CdpLost` w Core (`low`).

Reload w `Background` a R7 (`medium`, carried) już tam jest jako DW-67.

Odrzucone, 27 wierszy:
- **Sonda i smoke, rzadkie albo bez konsumenta, a naprawa to nowa logika:** cofnięcie jako dolna granica (2 wiersze), pomiar bez pliku z próbkami, kod 0 przy błędach pomiaru, `readyState < 2` we wszystkich próbkach, skok pozycji do przodu, przebieg przez północ UTC, Enter bez kontroli pierwszego planu.
- **Wąskie okno, wynik poprawny:** zamknięcie kanału przy odczycie w adopcji (2 wiersze).
- **Decyzja planu:** nazwa testu `Probe_adopts_...`.
- **Brak innego pomiaru bez UAC:** stan aplikacji mierzony po wybudzeniu.
- **`false`:** J4 bez fizycznego pilota należy do odbioru (`AGENTS.md`); kryterium 1 ma sprawdzenie określone w Notes story.
- **Carried z poprzedniego przeglądu, kod bez zmian (13 wierszy):** sprzeczności w planie, odtwarzanie bez przerwy, „most działa” (`false`), żywy reload tylko w `Background`, syntetyczna przerwa, `Document_process_exit_*`, wstrzymany odczyt przy adopcji, mutacje K4, AD-1 i AD-10 zmienione z kodem, wynik bez drogi do użytkownika, zerwanie przed `hello`, dowolne `hello`, `null` po adopcji.

**Pierwszy przegląd (49 uwag).** Poprawki: 21 wierszy w 15 grupach, 5 `medium` i 10 `low`. Odroczone: 1 z przeglądu, a do `deferred` doszedł też niestabilny test sprzed story. Odrzucone: 27, z powodami w Review Triage Log.

**Rekomendacja kolejnego przeglądu: nie.** To przejście follow-up, a poprawiono 0 `high`, 2 `medium` i 4 `low`, więc praca jest zbieżna.

**Weryfikacja po poprawkach tego przeglądu, UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), Edge 156.0.4314.50, 2026-10-31.** `foreground.lock` nie istniał przed żadnym żywym przebiegiem, a `MediaStation-PauseMeasure` trzymał wariant `product`.

| Polecenie | Wynik |
|---|---|
| `dotnet build MediaStation.slnx -c Release` | 0 ostrzeżeń, 0 błędów |
| `dotnet test MediaStation.slnx -c Release --no-build` | 1733 z 1733 w obu przebiegach, 0 pominiętych |
| `npm test` w `web/` | 182 przechodzi |
| `git diff --stat 59684f0ea5e590a9756b29f8c8714bf90b224d9b -- web src/MediaStation.Core` | pusto |
| Największe pliki | `BrowserHost.Probe.cs` 317 wierszy, `BrowserHostTests.DocumentReload.cs` 841 |
| `ParseFile` smoke'a (pwsh i Windows PowerShell), `node --check` sondy | bez błędów |
| Mutacja: `NoteNavigated` kończy czekanie na `hello` | oblewa 2 przypadki `Document_reload_without_hello_*`, tylko je; po przywróceniu `git diff -- src` pusto, `Document_*` 48 z 48 |
| 16 procesów naraz: `Stale_session_traffic_after_replacement_is_ignored` | 0 porażek na 960 (wcześniej 4 na 736 na baseline i 1 na 960 na story) |
| 16 procesów naraz: `Document_*` | 0 porażek w 64 przebiegach po 48 testów |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0 |
| `tools/check-browserhost-reload.ps1` | kod 0, `browserhost-reload-evidence-20261031-021758` |
| `tools/check-browserhost-e2e.ps1 -SelfTest` | kod 0, 25 mutacji |
| `tools/check-browserhost-e2e.ps1` | kod 0, `browserhost-e2e-20261031-021903`, 5 faz, 11 wierszy pass, izolacja ok |

Smoke, wpisy z logu:
- **Ten sam dokument:** `timeOrigin` bez zmian, ścieżka `/` → `/dw56-spa-route`, `pageReloaded` 0, `cdpDocumentReplaced` 0, `pageHello` 1 → 1, `cdpLost` 0.
- **Inny dokument:** `cdpDocumentReplaced {trigger: renewSession}`, `pageReloaded` 1, `navType: reload`, nowy `pageHello {webdriver: false}`, stan przed reloadem `background`, `cdpLost` 0.
- **Brak `hello`:** `cdpLost {reason: helloTimeout}` raz, 29,998 s po wpisie `pageReloaded`, `cdpLostHandled` `failed` raz.
- **J4:** dwa OK, `failed>stopping`, `stopping>starting`, `starting>foreground`, nowy `pageHello {webdriver: false}`.

Screenshoty w `%LOCALAPPDATA%\MediaStation\logs\browserhost-reload-evidence-20261031-021758`: `same-document.png`, `replaced-document.png`, `missing-hello.png`, `j4-restored.png`. Obejrzane: `replaced-document` (shell, kafelek „W tle · wstrzymane”) i `j4-restored` (strona na pierwszym planie).

Sondy Netfliksa ten przegląd nie uruchomił ponownie. Zmieniła się tylko ścieżka po nieudanym usunięciu kopii, której zwykły przebieg nie wywoła, a o 02:28 UTC runner pauzy miał wrócić na pierwszy plan. Wynik kryterium 6 w Implementation Notes pochodzi z poprzedniego przebiegu tej samej logiki pomiaru.

**Wynik kryterium 6, do odbioru epiki.** Po cichym reloadzie w zminimalizowanym oknie odcinek wznawia się bez OK, a pozycja cofa się o co najmniej ok. 30 s (2 ważne przebiegi, jeden tytuł). Bramka „PO przed `done`” jest zastąpiona zgodnie z Notes epiki: wynik idzie do handoffu.

**Ryzyka.**
- W `Background` odcinek po reloadzie gra w ukrytym oknie, kafelek mówi „W tle · wstrzymane”, a R7 każe zastać go na pauzie. Odtwarzanie zajmuje też ekran planu i przesuwa zakładkę Netflixa. Reguły audio pomiar nie sprawdził, bo sonda miała `--mute-audio`.
- Cofnięcie o 30,3 s to dolna granica: pierwsza próbka jest co najmniej 5 s po reloadzie, a odcinek już wtedy gra, więc prawdziwa strata może być o kilka sekund większa. DW-67 i AD-10 mówią „ok. 30 s”. `positionKept: false` ma margines 0,3 s, więc późniejsza próbka dałaby `true` przy tym samym cofnięciu. Strata przy dłuższym odtwarzaniu przed reloadem nie jest zmierzona.
- Wpis 17 może wysłać `pause` przed reloadem, a wtedy wznowienie zostaje (nowa pozycja w `deferred`).
- Wyścig z DW-68 usunięty w `StepToAttempt`, a wpis w rejestrze jest otwarty, bo jego status należy do orkiestratora. Wynik 0 na 960 sam tego nie dowodzi przy tak rzadkiej porażce; dowodem jest kolejność: zegar rusza dopiero po rejestracji timera.
- Błąd `Page.reload` daje `Failed` po 30 s, a `hello` mimo błędu nie daje awarii.
- Tylko testy jednostkowe mają: reset TCP z podmianą dokumentu, `reloadFailed`, reload w `Foreground` i brak reloadu przy adopcji.
- Poza zakresem tej story: `j4-restored.png` pokazuje dymek tłumaczenia Edge na wielojęzycznej stronie przykładowej, a w `src/MediaStation.App/Hosts/Browser` nie ma `Translate` ani `disable-features`. Nie sprawdzano, czy dymek pojawia się na stronach aplikacji.

