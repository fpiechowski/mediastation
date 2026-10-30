---
title: 'BrowserHost i jego testy są podzielone na pliki tematyczne bez zmiany zachowania'
type: 'refactor'
ticket: '2'
created: '2026-10-30'
status: done
baseline_revision: 'cefed127eb1106e9c003c2fbc746419cd773509d'
route: 'full'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter','edge-case-hunter','verification-gap','intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: ['oversized']
deferred:
  - summary: >-
      Żaden komentarz pod Hosts/Browser nie podaje kolejności blokad host → sesja, a dwa pola `_gate` leżą teraz w osobnych plikach.
    evidence: |-
      `BrowserHost.Session.cs` mówi o `_gate` sesji, a `BrowserHost.Stop.cs` w „Flaga pod `_gate`” o `_gate` hosta. Oba pola i ta sama nazwa były przed podziałem, ale podział rozdziela je na pliki. Story zabrania zmiany tej kolejności, a plan zmian treści komentarzy, więc dopisanie reguły to osobna praca, najlepiej przed rozszerzeniem tego kodu w epic-netflix-dpad.
    location: >-
      src/MediaStation.App/Hosts/Browser/BrowserHost.Stop.cs (StopCoreAsync, WatchExit)
    severity: low
---

<intent-contract>

## Intent

**Problem:** `BrowserHost.cs` ma 1752 linie, a `BrowserHostTests.cs` 4059, i każda story epiki 6 dokładała do nich 100–500 linii. Epic-netflix-dpad ma rozszerzać ten sam kod, a ta story jest jej warunkiem wejścia.

**Approach:** Czysty refactor: klasy `BrowserHost` i `BrowserHostTests` stają się `partial` (precedens: `Orchestrator.*.cs`), a ich członkowie przechodzą bez zmian treści do plików tematycznych. Nazwy testów, także w pełni kwalifikowane, zostają te same.

## Boundaries & Constraints

**Always:** Treść każdego przenoszonego członka zostaje co do znaku; zmieniają się tylko deklaracje klas, usingi i namespace w nowych plikach. Żaden plik kodu hosta nie przekracza 600 linii, a żaden plik testów 1000.

**Never:** Zmiana reguł AD-1 i listy zakazanych metod CDP, jednego `ProcessExited` na proces (DW-3), kolejności blokad host → sesja z 6.8, usuwania `__COMPAT_LAYER` ze środowiska Edge. Zmiana Command, Event, `ErrorCode`, schematu, klucza logu, czegokolwiek w `web/`, `tools/` i `src/MediaStation.Core/`. DW-56, DW-58, nowe funkcje, poprawki znalezione przy okazji, skrypty smoke. Zmiana testów poza przeniesieniem, w tym nowe klasy testowe zmieniające pełną nazwę testu.

</intent-contract>

## Code Map

Numery linii dotyczą `baseline_revision`.

- `src/MediaStation.App/Hosts/Browser/BrowserHost.cs` -- dzielony; `internal sealed partial class BrowserHost : IAppHostPort`.
- `tests/MediaStation.Core.Tests/BrowserHostTests.cs` -- dzielony; `public partial class BrowserHostTests`.
- `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj:59` -- link `Compile Include` do `BrowserHost.cs`; każdy nowy plik hosta potrzebuje takiego wpisu (`Link="App\BrowserHost.<Temat>.cs"`), bo testy nie mają referencji do App (architektura, „Testy kodu App”). Pliki testów łapie glob SDK.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Stop.cs` -- wzorzec: usingi, namespace, `public sealed partial class Orchestrator`.
- `tests/MediaStation.Core.Tests/BrowserHostTests.cs:3480-3512` -- strażnicy czytają `*.cs` z `src`, więc działają także po podziale; nic ich nie wskazuje po nazwie pliku.
- Projekt App ma `ImplicitUsings` i `TreatWarningsAsErrors`; `BrowserHost.cs` mimo to wypisuje usingi jawnie, więc nowe pliki robią tak samo, tylko z tymi potrzebnymi.

### Mapa kodu hosta

| Plik w `Hosts/Browser/` | Członkowie (linie bazowe) |
|---|---|
| `BrowserHost.cs` | `IBrowserProcess`, `IBrowserProcessLauncher`, doc klasy, `Src`, `RuntimeFileName`, `LastVersionFileName`, pola instancji, konstruktor, `Start`, `Stop`, `Probe`, `Renew` (1–274), `Fail` (1563–1567) |
| `BrowserHost.Launch.cs` | `WindowTimeout`, `PollInterval`; `StartCoreAsync`, `PageAssets`, `LoadPageAssets` (276–434); `LogBrowserVersion` (935–963); `WaitForWindowAsync` (1347–1374); `FailStart` (1524–1561) |
| `BrowserHost.Cdp.cs` | `ConnectCdpAsync`, `InstallAsync`, `ConfirmVersionAsync`, `VersionUnconfirmed` (787–933); `CreateCdp` (965–971); `CdpFailed` (1317–1345) |
| `BrowserHost.PageMessages.cs` | `OnCdpEvent`, `IsMainFrame`, `RefreshBindingAsync`, `OnBindingCalled`, `RejectPageMessage`, `RejectPageVersion` (1184–1315) |
| `BrowserHost.Reconnect.cs` | `ClosedTrigger`, `ReconnectBackoff`; `WatchCdp`, `OnCdpClosed`, `ReconnectAsync`, `TryReconnectOnceAsync`, `ConnectSafelyAsync` (973–1182) |
| `BrowserHost.Probe.cs` | `AwaitProbeAsync`, `TryReuseAdopted`, `ProbeCoreAsync`, `HasSession`, `AdoptCdpAsync`, `AdoptedCdpFailed` (436–715) |
| `BrowserHost.Renew.cs` | `RenewTrigger`; `RenewCore`, `LogRenew` (717–785) |
| `BrowserHost.Stop.cs` | `GracefulCloseTimeout`, `KillExitTimeout`; `WatchExit`, `StopCoreAsync`, `StopSessionAsync`, `Unregister` (1376–1522) |
| `BrowserHost.Session.cs` | zagnieżdżona `Session` (1569–1751) |

### Mapa testów

Pliki `tests/MediaStation.Core.Tests/BrowserHostTests.<Temat>.cs`. Sekcje `// ── … ──` idą za testami; w nowym pliku wolno je zachować. Doc-komentarze i atrybuty idą razem z testem.

| Plik | Zawartość (linie bazowe albo nazwy testów) |
|---|---|
| `BrowserHostTests.cs` | usingi, doc klasy, stałe (1–55); pomocnicze używane przez kilka tematów: `HelloV2`, `NeverBackScheduleMs`, `OtherTarget`, `Drop`, `StepToAttempt`, `AssertSetupFailed`, `AssertStoppedDuringStart`, `InstallSetup`, `HelloPayload`, `MainFrameNavigated`, `OrphanAttached`, `Adopt`, `FreshTransports`, `FailLive`, `StartFailure`, `Eventually`, `RepoRoot` |
| `BrowserHostTests.Support.cs` | `Harness`, `J4Pump`, `FakeLauncher`, `FakeProcess`, `FakeTransport` (3550–koniec) |
| `BrowserHostTests.Launch.cs` | sekcja BrowserLaunch (57–121); `Happy_path_*`, `Missing_browser_*`, `Missing_page_asset_*`, `Invalid_manifest_*`, `Launcher_exit_*`, `No_window_*`, `Stop_during_window_wait_*`, `Launcher_returning_no_process_*`, `Unknown_app_*`, `Blank_runtime_*`; z 6.4: `Changed_version_*`, `Same_version_*`, `Unknown_version_*`, `Cdp_unavailable_carries_unknown_version_*`, `Version_change_*`, `Held_profile_or_port_*`, `Restart_checks_profile_*` |
| `BrowserHostTests.Cdp.cs` | sekcje CdpTargets, CdpSession (122–216); `Cdp_that_never_answers_*`, `Connector_returning_no_transport_*`, `Process_exit_while_connecting_*`, `Error_reply_during_setup_*`, `Send_on_a_closed_socket_*`, `Stop_during_cdp_connect_*`, `Connector_on_an_unused_loopback_port_*`, `Navigate_error_text_*`, `Slow_navigation_reply_*`, `Setup_reply_missing_at_the_deadline_*`, `Stop_while_a_setup_reply_*`, `Process_exit_during_cdp_setup_*`, `Cdp_deadline_counts_from_launch_*`; z 6.4: `Get_version_*`, `Chrome_product_*`, `Unparsable_product_*`; sekcja Granice AD-1 (3477–3512) |
| `BrowserHostTests.PageMessages.cs` | sekcja Page protocol i manifest (217–331); `Hello_from_the_page_*`, `Bad_page_message_*`, `Other_major_version_twice_*`, `Page_version_rejected_while_foreground_*`, `Binding_is_re_added_*`, `Failed_binding_refresh_*`, `Each_main_frame_navigation_*`, `Binding_refresh_cut_*` |
| `BrowserHostTests.Reconnect.cs` | `Closed_cdp_socket_*`; sekcja 6.3 (1412–2113) bez wyjątków wymienionych w innych wierszach; `ServeOneWebSocketEchoAsync` |
| `BrowserHostTests.Probe.cs` | `Probe_and_renew_without_any_process_*`; sekcja 6.5 od `Probe_adopts_*` do `Start_after_an_adopted_session_lost_*` (2135–2582); sekcja spóźnionych faktów (2831–2957) |
| `BrowserHostTests.Renew.cs` | sekcja 6.5 od `Second_renew_*` do końca (2583–2830) bez `Stale_traffic_*`, z `AssertRenewsAgain`, `AssertRenewSkipped` |
| `BrowserHostTests.Stop.cs` | `Stop_closes_cdp_*`, `Stop_without_a_session_*`, `Process_exit_not_caused_by_stop_*`, `Stop_kills_the_tree_*`, `Stop_waits_for_the_root_*`, `Stop_gives_up_*`; sekcja DW-3 (3225–3354) bez `Stop_of_a_new_session_*` |
| `BrowserHostTests.Session.cs` | życie sesji: `Second_start_closes_the_previous_session_*`, `Other_major_version_after_stop_*`, `Other_major_version_from_a_replaced_session_*`, `Stale_session_traffic_*`, `Stale_traffic_from_the_channel_replaced_by_renew_*`, `Stop_of_a_new_session_after_a_reported_exit_*` |
| `BrowserHostTests.Restart.cs` | sekcje J4 (2958–3224) i DW-4 (3355–3476) bez pomocniczych z wiersza `BrowserHostTests.cs` |

Metoda `ServeOneWebSocketEchoAsync` ma jednego użytkownika, więc idzie do Reconnect, a nie do `BrowserHostTests.cs`.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost*.cs` -- rozdzielić według mapy kodu hosta, usingi tylko potrzebne -- temat ma własny plik.
- [x] `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj` -- dodać link dla każdego nowego pliku hosta -- testy kompilują źródła App przez linki.
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests*.cs` -- rozdzielić według mapy testów, bez zmiany treści i nazw -- te same tematy co w kodzie.
- [x] Plan, `## Implementation Notes` -- zapisać liczby linii plików i wynik poleceń offline z `## Verification` -- dowód kryteriów 1, 3 i 4.

Rozdział wykonać mechanicznie, skryptem w katalogu tymczasowym albo blokami linii, a nie przepisywaniem. Żywe smoke'i uruchamia sesja nadrzędna przy weryfikacji; implementujący ich nie uruchamia.

**Acceptance Criteria:**
- Given lista testów z sekcji „Spis testów”, when `dotnet test --list-tests` działa po podziale, then lista `BrowserHostTests` jest identyczna (223 przypadki), wszystkie przechodzą, a porównanie linii nie pokazuje zmienionej asercji.
- Given drzewo po podziale, when działają `dotnet build MediaStation.slnx -c Release`, `dotnet test MediaStation.slnx -c Release` i `npm test` w `web/`, then build ma 0 ostrzeżeń, testy solution przechodzą (1684 przed podziałem, 0 pominiętych) i `npm test` przechodzi (182).
- Given opublikowany build Release na bieżącej maszynie, when działają smoke'i tracer, reconnect, errors, adopt, restart i `tools/check-browserhost-e2e.ps1 -SelfTest`, then każdy kończy się kodem 0, a restart loguje `stopping>starting:ProcessExited` w P2 i P5.
- Given kod po podziale, when ktoś szuka reconnectu, probe i adopcji albo sesji, then znajduje je w plikach nazwanych od tematu, testy mają te same tematy, żaden plik hosta nie ma ponad 600 linii, a żaden plik testów ponad 1000.
- Given diff od `baseline_revision`, when ktoś porównuje go z punktem wyjścia, then `web/`, `tools/` i `src/MediaStation.Core/` są bez zmian, a posortowane linie starych i nowych plików różnią się tylko usingami, deklaracjami klas, namespace, nawiasami i pustymi liniami; żaden Command, Event, `ErrorCode`, schemat ani klucz logu się nie zmienia.

## Implementation Notes

Maszyna: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), ustalona poleceniem z `AGENTS.md`.

**Sposób podziału.** Skrypt w katalogu tymczasowym bierze linie z `git show <baseline_revision>:<plik>` i składa z nich pliki bez przepisywania: host według zakresów z mapy, a testy według członków (blok od doc-komentarza i atrybutu do końca), przypisanych po nazwie z mapy. Pliki mają CRLF bez BOM, jak oryginały.

**Decyzje, których mapa nie rozstrzyga.**
- Nagłówki sekcji zostają, po jednym, bo kryterium 5 nie dopuszcza usunięcia linii komentarza. `// ── BrowserHost ──` i `// ── Story 6.4 ──` są w Launch, `// ── Story 6.3 ──` w Reconnect, oba nagłówki 6.5 w Probe, J4 i DW-4 w Restart, DW-3 w Stop, Granice AD-1 w Cdp, a Pomocnicze w `BrowserHostTests.cs`. Sekcja może więc zawierać mniej testów, niż sugeruje jej nagłówek.
- `Second_renew_*` trafia do Renew: jego `[Fact]` leży w linii 2582, czyli na granicy zakresów Probe i Renew, a mapa wskazuje go z nazwy.

**Usingi.** Lista dla każdego pliku wynika z nazw typów w tym pliku. Sprawdziły ją dwa tymczasowe projekty spoza repo z `IDE0005` jako ostrzeżeniem: host bez `ImplicitUsings` (0 błędów, 0 `IDE0005` w `BrowserHost*.cs`) i testy z `ImplicitUsings` jak w projekcie (0 błędów, 0 `IDE0005` w `BrowserHostTests*.cs`). Host trzeba sprawdzać bez `ImplicitUsings`, bo inaczej `IDE0005` zgłasza jawne `using System;`, które plan każe zachować. `BrowserHost.cs` i `BrowserHostTests.cs` też straciły usingi, których już nie potrzebują.

**Liczby linii (kryterium 4).**

| Plik hosta | Linie | Plik testów | Linie |
|---|---:|---|---:|
| `BrowserHost.cs` | 259 | `BrowserHostTests.cs` | 171 |
| `BrowserHost.Launch.cs` | 286 | `BrowserHostTests.Support.cs` | 525 |
| `BrowserHost.Cdp.cs` | 199 | `BrowserHostTests.Launch.cs` | 478 |
| `BrowserHost.PageMessages.cs` | 144 | `BrowserHostTests.Cdp.cs` | 478 |
| `BrowserHost.Reconnect.cs` | 235 | `BrowserHostTests.PageMessages.cs` | 276 |
| `BrowserHost.Probe.cs` | 295 | `BrowserHostTests.Reconnect.cs` | 609 |
| `BrowserHost.Renew.cs` | 85 | `BrowserHostTests.Probe.cs` | 558 |
| `BrowserHost.Stop.cs` | 151 | `BrowserHostTests.Renew.cs` | 248 |
| `BrowserHost.Session.cs` | 192 | `BrowserHostTests.Stop.cs` | 186 |
| | | `BrowserHostTests.Session.cs` | 179 |
| | | `BrowserHostTests.Restart.cs` | 436 |

**Wyniki poleceń offline.**
- `dotnet build MediaStation.slnx -c Release` -- kod 0, 0 ostrzeżeń, 0 błędów.
- `dotnet test MediaStation.slnx -c Release --no-build` -- kod 0, suma 1684, powodzenie 1684, niepowodzenia 0, pominięte 0.
- `dotnet test ... MediaStation.Core.Tests.csproj -c Release --no-build --list-tests` -- 223 przypadki `BrowserHostTests`, jako zbiór z powtórzeniami identyczne ze „Spisem testów”.
- `npm test` w `web/` -- kod 0, 182 przechodzi, 14 plików.
- `git diff --stat <baseline_revision> -- web tools src/MediaStation.Core` -- pusto; `git status` też nic tam nie pokazuje.
- Posortowane linie, host: ubyła tylko `internal sealed class BrowserHost : IAppHostPort`; przybyły deklaracje `partial`, `namespace`, usingi, `{`, `}` i puste linie. Niestrukturalnych różnic: 0.
- Posortowane linie, testy: ubyła tylko `public class BrowserHostTests`; przybyły deklaracje `partial`, `namespace`, usingi, `{`, `}` i puste linie. Niestrukturalnych różnic: 0.
- Liczby linii -- host najwyżej 295 (limit 600), testy najwyżej 609 (limit 1000).

**Nieuruchomione.** Żywe smoke'i (publish, tracer, reconnect, errors, adopt, restart, `check-browserhost-e2e.ps1 -SelfTest`) zgodnie z planem uruchamia sesja nadrzędna, więc kryterium 3 nie ma jeszcze dowodu.

**Weryfikacja końcowa, sesja nadrzędna, UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`).** Ten akapit zastępuje wcześniejsze „Nieuruchomione”. Build z commita `81b4e1233c2cc5043fc53009c1d042b8f8ce1157`, po poprawkach z przeglądu; log aplikacji potwierdza `version: 1.0.0+81b4e1233c2cc5043fc53009c1d042b8f8ce1157`.

| Polecenie | Wynik |
|---|---|
| `dotnet build MediaStation.slnx -c Release` | 0 ostrzeżeń, 0 błędów |
| `dotnet test MediaStation.slnx -c Release --no-build` | 1684 przechodzi, 0 niepowodzeń, 0 pominiętych |
| `--list-tests`, `BrowserHostTests` | 223 przypadki, `diff` ze spisem pusty |
| `npm test` w `web/` | 182 przechodzi, 14 plików |
| `git diff --stat <baseline_revision> -- web tools src/MediaStation.Core` | pusto |
| Posortowane linie, host i testy | 0 różnic niestrukturalnych |
| Porównanie akapitów (bloki między pustymi liniami) wobec `baseline_revision`, przed poprawkami z przeglądu | różnice tylko na brzegach plików, przy usingach i deklaracjach klas; po poprawkach go nie powtórzono, a same przeniesienia sprawdza porównanie linii |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0 |
| `tools/check-browserhost-tracer.ps1` | kod 0, `browserhost-tracer-evidence-20261030-212813` |
| `tools/check-browserhost-reconnect.ps1` | kod 0, `browserhost-reconnect-evidence-20261030-212831` |
| `tools/check-browserhost-errors.ps1` | kod 0, `browserhost-errors-evidence-20261030-212911` |
| `tools/check-browserhost-adopt.ps1` | kod 0, `browserhost-adopt-evidence-20261030-213014` |
| `tools/check-browserhost-restart.ps1` | kod 0, `browserhost-restart-evidence-20261030-213032`; P2 i P5 logują `stopping>starting:ProcessExited` |
| `tools/check-browserhost-e2e.ps1 -SelfTest` | kod 0, każda z 25 mutacji psuje dokładnie swój wiersz |

Katalogi dowodów leżą w `%LOCALAPPDATA%\MediaStation\logs`. Smoke'i uruchomiono przez `powershell` (Windows PowerShell), jak każe nagłówek każdego skryptu. `foreground.lock` nie istniał przed żadnym z nich ani po ostatnim, a zadanie `MediaStation-PauseMeasure` było w stanie `Ready`, z następnym startem o 23:28; smoke'i skończyły się o 22:31.

Wcześniejszy przebieg z kopii roboczej dał ten sam wynik, poza jednym nieudanym przebiegiem reconnect (`browserhost-reconnect-evidence-20261030-211410`). Uruchomiono go przez `pwsh`, który sam zamienia `ts` z JSON-a na datę, więc `[DateTimeOffset]::Parse` rzucił wyjątek. To błąd uruchomienia, a nie podziału: przez `powershell` ten sam build przeszedł. Skryptów story nie zmienia.

Kryterium story o „jedynym pominiętym teście” jest nieaktualne: w `tests/` nie ma `Skip` ani `Assert.Skip`, a przed podziałem i po nim pominiętych jest 0. Nowych pominięć nie ma.

## Plan Change Log

Po przeglądzie przeniesiono członków wbrew mapom z `## Code Map`; mapy nie są przepisane, a stan końcowy opisuje ten wpis:
- `Wake_renews_the_adopted_session_*` z Probe do testów Renew, `Starting_window_attached_after_home_*` z Probe do testów Launch.
- `Restart_handled_before_the_watchers_exit_*` ze Stop do testów Restart (nagłówek DW-3 zostaje w Stop), a `FailLive` z `BrowserHostTests.cs` do testów Restart.
- Nagłówek `// ── Pomocnicze` nad `HelloV2`, więc obejmuje wszystkie pomocnicze.
- `Unregister` z `BrowserHost.Stop.cs` do `BrowserHost.Launch.cs`, nad `FailStart`.
- `deferred-work.md`: `location` otwartego DW-56 wskazuje `BrowserHost.Reconnect.cs`.

Po tych przeniesieniach sesja implementująca uruchomiła tylko `BrowserHostTests` (223 przeszły), `--list-tests` (identyczne ze „Spisem testów”) i porównanie posortowanych linii (0 niestrukturalnych różnic). Wyniki build, solution i `npm test` w Implementation Notes pochodzą sprzed tych przeniesień; pełną weryfikację wykonuje sesja nadrzędna.

## Review Triage Log

### 2026-10-30 — Review pass
- verdicts: 26 findings — high 0, medium 0, low 19, false 7, maybe-false 0
- findings:
  - `[false]` `[reject]` Blind: kryterium smoke'ów bez dowodu w planie — dowód istnieje: pełny przebieg z kodem 0 na `81b4e12`, zapisany w Implementation Notes.
  - `[low]` `[reject]` Blind: dwie numeracje kryteriów w planie — naprawa to edycja planu tego builda; na kod nie wpływa.
  - `[low]` `[reject]` Blind: „co do znaku” niedowiedzione przez posortowane linie — naprawa to edycja planu. Porównanie akapitów dało różnice tylko na brzegach plików, a sam reviewer też nie znalazł dryfu.
  - `[low]` `[patch]` Blind: otwarty DW-56 wskazuje `BrowserHost.cs` — poprawiona ścieżka na `BrowserHost.Reconnect.cs`; zamknięte wpisy bez zmian.
  - `[low]` `[patch]` Blind: dwa testy w Probe poza tematem — `Wake_renews_*` przeniesiony do Renew, `Starting_window_attached_*` do Launch.
  - `[low]` `[patch]` Blind: temat Restart rozrzucony — `Restart_handled_*` przeniesiony do Restart. `Restart_checks_profile_*` zostaje w Launch, bo sprawdza preflight.
  - `[low]` `[patch]` Blind: `FailLive` wśród pomocniczych kilku tematów — przeniesiony do Restart, gdzie są wszystkie wywołania.
  - `[low]` `[patch]` Blind: `Unregister` w Stop, a wywołania w Launch — przeniesiony do Launch, nad `FailStart`.
  - `[low]` `[patch]` Blind: nagłówki sekcji nie opisują plików — `// ── Pomocnicze` przeniesiony nad wszystkie pomocnicze. Tekst nagłówka 6.5 w Probe i brak nagłówków w Renew i Session są kosmetyczne, więc zostają.
  - `[low]` `[defer]` Blind: kolejność blokad nieopisana, dwa `_gate` w osobnych plikach — brak komentarza i nazwy są sprzed story, a plan zabrania zmian treści; wpis w `deferred`.
  - `[false]` `[reject]` Blind: notatka o inicjalizacji pól statycznych pomija testy — zależne pola (`RuntimePath`, `ManifestPath`, `ProfileDir`, `LastVersionPath`) są w jednym pliku, `BrowserHostTests.cs`, więc kolejność jest określona, a naprawa to i tak edycja planu.
  - `[low]` `[reject]` Blind: brak strażnika limitów linii — story wyklucza nowe funkcje; limity są spełnione (najwięcej 295 i 609).
  - `[low]` `[reject]` Blind: linki w csproj ręczne, zamiast globu — jawne linki to konwencja „Testy kodu App”, a licznik 23 ma datę 2026-10-26. Rzadki koszt, a zmiana odchodziłaby od konwencji.
  - `[false]` `[reject]` Blind: warunek smoke'ów za wąski wobec zadania pomiaru — do kolizji nie doszło: lock nieobecny, zadanie `Ready`, start o 23:28, smoke'i skończone o 22:31.
  - `[low]` `[reject]` Edge: wyjątek z `_launcher.Start` zostawia sesję bez procesu — realne (`Process.Start` może rzucić), ale kod przeniesiony co do znaku, rzadkie, kolejny Start to naprawia, a poprawka to nowa gałąź, której story zabrania.
  - `[low]` `[reject]` Edge: Stop w trakcie zamykania poprzedniej sesji i start po nim — sprzed story, wąskie okno, `WaitForWindowAsync` i tak zabija drzewo i daje `stoppedDuringStart`; poprawka to nowy guard.
  - `[low]` `[reject]` Edge: wyjście zastąpionego procesu przed `MarkStopping` — sprzed story, mikroskopijne okno przy Start bez Stop; poprawka to nowy guard.
  - `[low]` `[reject]` Edge: Stop między odpowiedzią `Page.navigate` a `MarkReady` — sprzed story, wąskie okno, poprawka to nowy guard.
  - `[false]` `[reject]` Intent: wymaganie 2 bez dowodu (kody wyjścia, `-SelfTest`, powtórka, tożsamość buildu) — wszystko jest w Implementation Notes; log potwierdza wersję `81b4e12`, a powtórkę tłumaczy przebieg przez `pwsh`.
  - `[false]` `[reject]` Intent: klauzula o pominiętym teście — w `tests/` nie ma `Skip`, jest 0 pominiętych przed i po, więc nowego pominięcia nie ma; plan zapisuje nieaktualną przesłankę, a pliku ticketu nie wolno zmieniać.
  - `[low]` `[reject]` Intent: `Restart` i `Support` bez pliku hosta — każdy temat hosta ma test o tej samej nazwie; dodatkowe pliki tego nie psują.
  - `[low]` `[reject]` Intent: `Start`, `Stop`, `Probe`, `Renew` w głównym pliku — to powierzchnia portu z AD-4, która tylko zleca pracę; ciała są w plikach tematów.
  - `[low]` `[reject]` Intent: „sesja” znaczy co innego w kodzie i testach — `Session` jest prywatna, więc testy obejmują jej gwarancje; decyzja opisana w Design Notes.
  - `[low]` `[patch]` Intent: testy idą za sekcją pochodzenia — ta sama przyczyna co dwa wiersze Blind o tematach testów; naprawione tymi samymi przeniesieniami.
  - `[false]` `[reject]` Intent: motywacja „God-class” wymagałaby wydzielenia typów — ticket mówi „czysty refactor” i podział na pliki, a precedensem jest partial `Orchestrator`.
  - `[false]` `[reject]` Intent: granice AD-1, DW-3 i blokad tylko wywnioskowane z tekstu — potwierdzają je też strażnicy AD-1, 1684 testy i żywe smoke'i, w tym adopcja i restart.

## Design Notes

Partial zamiast nowych klas testowych: kryterium 1 każe zachować nazwy, a `BrowserHostTests.X` i `BrowserHostLaunchTests.X` to różne pełne nazwy i inny filtr `dotnet test`. Pole `static readonly` przeniesione do innej części partial ma nieokreśloną kolejność inicjalizacji względem innych plików, ale te stałe nie zależą od siebie (`ReconnectBackoff`, `WindowTimeout` i pozostałe), więc to bezpieczne. `Session` nie ma testów bezpośrednich, bo jest prywatna, więc jej plik testów zbiera testy jej gwarancji: bieżący kanał i jednorazowe flagi. `WatchExit` leży w Stop, bo DW-3 to wyścig watchera ze Stopem. Sekcja Page protocol trafia do PageMessages, a `Page_config_parameter_matches_the_bundle_entry` zostaje w sekcji BrowserLaunch, bo sprawdza `BuildInitScript`.

## Verification

Maszyna: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), ustalona poleceniem z `AGENTS.md`.

**Commands (offline):**
- `dotnet build MediaStation.slnx -c Release` -- expected: 0 ostrzeżeń, 0 błędów.
- `dotnet test MediaStation.slnx -c Release --no-build` -- expected: 1684 łącznie, 0 niepowodzeń, 0 pominiętych.
- `dotnet test tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj -c Release --no-build --list-tests` -- expected: po filtrze `BrowserHostTests` i sortowaniu identyczne ze „Spisem testów”.
- `npm test` w `web/` -- expected: 182 przechodzi.
- `git diff --stat <baseline_revision> -- web tools src/MediaStation.Core` -- expected: pusto.
- Posortowane linie `git show <baseline_revision>:<plik>` wobec sklejenia nowych plików, osobno dla hosta i testów -- expected: różnice tylko strukturalne, opisane w kryterium 5.
- `wc -l` na `BrowserHost*.cs` i `BrowserHostTests*.cs` -- expected: ≤ 600 i ≤ 1000.

**Commands (live, sesja nadrzędna):** przed każdym sprawdzić, że `%LOCALAPPDATA%\MediaStation\pause-measure\foreground.lock` nie istnieje albo wskazuje martwy `pid`.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` -- expected: kod 0.
- `tools/check-browserhost-tracer.ps1`, `-reconnect.ps1`, `-errors.ps1`, `-adopt.ps1`, `-restart.ps1` -- expected: kod 0; restart loguje `stopping>starting:ProcessExited` w P2 i P5.
- `tools/check-browserhost-e2e.ps1 -SelfTest` -- expected: kod 0.

Na tej maszynie jest Edge i ekran. Smoke, którego nie da się uruchomić, dostaje „nie dotyczy” z powodem; pełne sprawdzenie zostaje w odbiorze epiki.

### Spis testów

Stan przed podziałem: `dotnet test --list-tests` na `cefed12`, 223 przypadki `BrowserHostTests`, posortowane, bez prefiksu `MediaStation.Core.Tests.BrowserHostTests.`. Całe solution: 1684 testy, 0 pominiętych (kryterium story mówi o jednym pominiętym teście sprzed story, ale w `tests/` nie ma dziś `Skip` ani `Assert.Skip`, więc oczekiwane jest 0).

```text
Adopted_cdp_cut_by_stop_or_process_exit_posts_no_cdp_lost(stop: False)
Adopted_cdp_cut_by_stop_or_process_exit_posts_no_cdp_lost(stop: True)
Adopted_cdp_that_never_answers_is_cdp_lost_exactly_at_the_connect_deadline
Adopted_root_without_the_app_debugging_port_is_cdp_lost_and_stop_still_kills_its_tree(port: 92220)
Adopted_root_without_the_app_debugging_port_is_cdp_lost_and_stop_still_kills_its_tree(port: 9223)
Adopted_root_without_the_app_debugging_port_is_cdp_lost_and_stop_still_kills_its_tree(port: null)
Adopted_session_drop_without_recovery_is_cdp_lost_at_30_seconds
Adopted_session_reconnects_after_a_drop_to_the_same_endpoint
Adopted_setup_error_is_cdp_unavailable_and_cdp_lost
Adoption_after_a_wake_is_background_without_activation
Adoption_after_another_app_was_launched_mutes_and_minimizes_without_showing_the_shell
After_cdp_lost_stop_still_stops_the_live_tree
Arguments_are_exactly_the_ad1_list_in_order
Bad_manifest_is_rejected(json: "junk", reasonPart: "JSON")
Bad_manifest_is_rejected(json: "{ \"service\": \"netflix\", \"matches\": [\"https://a.exa"···, reasonPart: "driverVersion")
Bad_manifest_is_rejected(json: "{ \"service\": \"netflix\", \"matches\": [\"https://a.exa"···, reasonPart: "https")
Bad_manifest_is_rejected(json: "{ \"service\": \"netflix\", \"matches\": [\"https://a.exa"···, reasonPart: "https")
Bad_manifest_is_rejected(json: "{ \"service\": \"netflix\", \"matches\": [\"https://a.exa"···, reasonPart: "nieznane pole")
Bad_manifest_is_rejected(json: "{ \"service\": \"netflix\", \"matches\": [], \"startUrl\":"···, reasonPart: "nie może być puste")
Bad_manifest_is_rejected(json: "{ \"service\": \"netflix\", \"startUrl\": \"https://a.exa"···, reasonPart: "matches")
Bad_manifest_is_rejected(json: "{ \"service\": \"prime\", \"matches\": [\"https://a.examp"···, reasonPart: "różni się")
Bad_page_message_is_logged_as_rejected_and_the_session_continues(binding: "__msBridge", payload: "junk", reason: "unparsable")
Bad_page_message_is_logged_as_rejected_and_the_session_continues(binding: "__msBridge", payload: "{\"type\":\"hello\",\"id\":null,\"payload\":{\"service\":\"ne"···, reason: "envelope")
Bad_page_message_is_logged_as_rejected_and_the_session_continues(binding: "__msBridge", payload: "{\"v\":1,\"type\":\"hello\",\"id\":\"7\",\"payload\":{\"service"···, reason: "id")
Bad_page_message_is_logged_as_rejected_and_the_session_continues(binding: "__msBridge", payload: "{\"v\":1,\"type\":\"playback\",\"id\":null,\"payload\":{}}", reason: "type")
Bad_page_message_is_logged_as_rejected_and_the_session_continues(binding: "__other", payload: "{\"v\":1,\"type\":\"hello\",\"id\":null,\"payload\":{\"servic"···, reason: "binding")
Bad_page_messages_are_rejected_with_a_reason(json: "   ", reason: "unparsable")
Bad_page_messages_are_rejected_with_a_reason(json: "", reason: "unparsable")
Bad_page_messages_are_rejected_with_a_reason(json: "[1]", reason: "unparsable")
Bad_page_messages_are_rejected_with_a_reason(json: "junk", reason: "unparsable")
Bad_page_messages_are_rejected_with_a_reason(json: "{ \"type\": \"hello\", \"id\": null, \"payload\": { \"servi"···, reason: "envelope")
Bad_page_messages_are_rejected_with_a_reason(json: "{ \"v\": 1, \"id\": null, \"payload\": null }", reason: "envelope")
Bad_page_messages_are_rejected_with_a_reason(json: "{ \"v\": 1, \"type\": 3, \"id\": null, \"payload\": null }", reason: "envelope")
Bad_page_messages_are_rejected_with_a_reason(json: "{ \"v\": 1, \"type\": \"\", \"id\": null, \"payload\": null "···, reason: "envelope")
Bad_page_messages_are_rejected_with_a_reason(json: "{ \"v\": 1, \"type\": \"hello\", \"id\": 7, \"payload\": { \""···, reason: "envelope")
Bad_page_messages_are_rejected_with_a_reason(json: "{ \"v\": 1, \"type\": \"hello\", \"id\": \"7\", \"payload\": \""···, reason: "id")
Bad_page_messages_are_rejected_with_a_reason(json: "{ \"v\": 1, \"type\": \"hello\", \"id\": \"7\", \"payload\": {"···, reason: "id")
Bad_page_messages_are_rejected_with_a_reason(json: "{ \"v\": 1, \"type\": \"hello\", \"id\": \"\", \"payload\": { "···, reason: "envelope")
Bad_page_messages_are_rejected_with_a_reason(json: "{ \"v\": 1, \"type\": \"hello\", \"id\": null }", reason: "envelope")
Bad_page_messages_are_rejected_with_a_reason(json: "{ \"v\": 1, \"type\": \"hello\", \"id\": null, \"payload\": "···, reason: "payload")
Bad_page_messages_are_rejected_with_a_reason(json: "{ \"v\": 1, \"type\": \"hello\", \"id\": null, \"payload\": "···, reason: "payload")
Bad_page_messages_are_rejected_with_a_reason(json: "{ \"v\": 1, \"type\": \"hello\", \"id\": null, \"payload\": "···, reason: "payload")
Bad_page_messages_are_rejected_with_a_reason(json: "{ \"v\": 1, \"type\": \"hello\", \"payload\": { \"service\":"···, reason: "envelope")
Bad_page_messages_are_rejected_with_a_reason(json: "{ \"v\": 1, \"type\": \"screen\", \"id\": \"x\" }", reason: "envelope")
Bad_page_messages_are_rejected_with_a_reason(json: "{ \"v\": 1, \"type\": \"screen\", \"id\": null, \"payload\":"···, reason: "type")
Bad_page_messages_are_rejected_with_a_reason(json: "{ \"v\": 1.5, \"type\": \"hello\", \"id\": null, \"payload\""···, reason: "envelope")
Bad_page_messages_are_rejected_with_a_reason(json: "{ \"v\": \"1\", \"type\": \"hello\", \"id\": null, \"payload\""···, reason: "envelope")
Bad_page_messages_are_rejected_with_a_reason(json: "{ \"v\": null, \"type\": \"hello\", \"id\": null, \"payload"···, reason: "envelope")
Binding_is_re_added_only_after_main_frame_navigation
Binding_refresh_cut_by_a_closing_socket_is_silent
Blank_runtime_is_invalid_and_fails_naming_the_file_without_launching
Cdp_deadline_counts_from_launch_including_the_window_search
Cdp_lost_while_foreground_fails_the_tile_and_shows_the_shell
Cdp_that_never_answers_fails_with_cdp_unavailable_after_the_deadline_and_keeps_the_process
Cdp_unavailable_carries_unknown_version_when_the_exe_version_is_unreadable
Changed_version_is_logged_before_app_launch_and_confirmed_by_get_version
Chrome_product_is_confirmed_like_edge
Closed_cdp_socket_logs_cdp_closed_with_the_reconnect_timeout_and_posts_nothing_yet
Connector_on_an_unused_loopback_port_returns_null_when_cancelled
Connector_returning_no_transport_is_cdp_unavailable
Drop_with_quick_recovery_reinstalls_on_the_same_target_without_navigate
Drop_without_recovery_posts_cdp_lost_exactly_at_the_reconnect_timeout
Each_main_frame_navigation_re_adds_only_the_binding_and_never_the_script
Error_reply_during_setup_is_cdp_unavailable_with_setup_failed
Failed_binding_refresh_is_only_a_warning
Failing_command_line_scan_logs_probe_failed_then_probe_existing_failed_and_posts_nothing
Faulting_reconnect_seam_is_a_failed_attempt_and_ends_in_cdp_lost
Forbidden_cdp_literal_is_absent_from_app_sources(literal: "--remote-allow-origins")
Forbidden_cdp_literal_is_absent_from_app_sources(literal: "\"--enable-automation")
Forbidden_cdp_literal_is_absent_from_app_sources(literal: "\"--remote-debugging-address")
Forbidden_cdp_literal_is_absent_from_app_sources(literal: "\"Runtime.evaluate\"")
Get_version_error_reply_is_unconfirmed_and_the_start_completes
Get_version_mismatch_is_a_warning_and_the_start_completes
Get_version_reply_missing_at_the_deadline_is_cdp_unavailable_with_setup_failed
Happy_path_launches_with_exact_args_attaches_then_completes_after_cdp_setup
Held_profile_or_port_fails_without_launching_and_a_later_start_works(profileHeld: False, portHeld: True, expected: PortInUse)
Held_profile_or_port_fails_without_launching_and_a_later_start_works(profileHeld: True, portHeld: False, expected: ProfileInUse)
Held_profile_or_port_fails_without_launching_and_a_later_start_works(profileHeld: True, portHeld: True, expected: ProfileInUse)
Hello_envelope_v1_is_parsed
Hello_from_the_page_is_logged_with_webdriver
Home_during_the_outage_shows_the_shell_and_cdp_lost_from_the_host_fails_the_tile
Init_script_carries_null_driver_version
Init_script_keeps_a_trailing_semicolon_or_comment_verbatim(file: "(() => {})(); // x")
Init_script_keeps_a_trailing_semicolon_or_comment_verbatim(file: "(() => {})();")
Init_script_keeps_a_trailing_semicolon_or_comment_verbatim(file: "(() => {})()\n// x")
Init_script_wraps_the_bundle_verbatim_in_a_function_taking_the_json_config
Invalid_manifest_fails_naming_the_file_without_launching
J4_close_after_a_failed_restart_kills_the_tree_and_launches_nothing
J4_restart_from_failed_kills_the_old_tree_and_brings_a_new_root_to_the_foreground(failure: "cdpLost")
J4_restart_from_failed_kills_the_old_tree_and_brings_a_new_root_to_the_foreground(failure: "pageVersionRejected")
J4_restart_refused_by_a_held_profile_fails_again_without_a_new_launch
J4_restarted_app_that_fails_again_hides_behind_the_shell_with_focus_on_its_tile
J4_restarted_process_that_dies_fails_the_tile_without_another_launch(when: "afterWindow")
J4_restarted_process_that_dies_fails_the_tile_without_another_launch(when: "beforeWindow")
J4_three_failed_restarts_never_escalate_and_a_fourth_reaches_the_foreground
Late_transport_after_process_exit_is_disposed_and_posts_nothing_more
Late_transport_after_the_deadline_is_disposed_without_a_second_cdp_lost
Launcher_exit_before_a_window_fails_and_kills_the_tree
Launcher_returning_no_process_fails_with_process_start_failed
List_uri_is_loopback_http
Main_frame_navigation_during_reconnect_setup_re_adds_the_binding_on_the_new_session
Manifest_is_parsed
Missing_browser_fails_without_launching
Missing_page_asset_fails_naming_the_file_without_launching(missing: "manifest")
Missing_page_asset_fails_naming_the_file_without_launching(missing: "runtime")
Missing_page_asset_on_adoption_is_cdp_lost_without_connecting(missing: "manifest")
Missing_page_asset_on_adoption_is_cdp_lost_without_connecting(missing: "runtime")
Navigate_error_text_is_a_warning_with_the_safe_url_and_the_start_still_completes
Next_backoff_counts_from_the_start_of_a_slow_attempt
No_playwright_package_in_any_project_or_web_package
No_window_within_20_seconds_fails_and_kills_the_tree
Non_loopback_or_other_port_websocket_is_rejected(url: "not a url")
Non_loopback_or_other_port_websocket_is_rejected(url: "ws://0.0.0.0:9222/devtools/page/P")
Non_loopback_or_other_port_websocket_is_rejected(url: "ws://127.0.0.1:9223/devtools/page/P")
Non_loopback_or_other_port_websocket_is_rejected(url: "ws://192.168.1.5:9222/devtools/page/P")
Non_loopback_or_other_port_websocket_is_rejected(url: "ws://localhost:9222/devtools/page/P")
Non_loopback_or_other_port_websocket_is_rejected(url: "ws://user@127.0.0.1:9222/devtools/page/P")
Non_loopback_or_other_port_websocket_is_rejected(url: "wss://127.0.0.1:9222/devtools/page/P")
Other_integer_major_version_is_rejected_as_version_with_the_value(json: "{ \"v\": -3, \"type\": \"hello\", \"id\": null, \"payload\":"···, version: -3)
Other_integer_major_version_is_rejected_as_version_with_the_value(json: "{ \"v\": 0, \"type\": \"\", \"id\": 5 }", version: 0)
Other_integer_major_version_is_rejected_as_version_with_the_value(json: "{ \"v\": 2 }", version: 2)
Other_integer_major_version_is_rejected_as_version_with_the_value(json: "{ \"v\": 2, \"type\": \"hello\", \"id\": null, \"payload\": "···, version: 2)
Other_major_version_after_stop_posts_nothing
Other_major_version_from_a_replaced_session_posts_nothing_and_the_new_session_still_posts_once
Other_major_version_twice_logs_twice_and_posts_page_version_rejected_once
Page_config_parameter_matches_the_bundle_entry
Page_envelope_record_carries_every_field
Page_version_rejected_while_foreground_fails_the_tile_and_home_still_shows_the_shell
Probe_adoption_on_the_orchestrator_is_background_with_mute_minimize_and_shell
Probe_adopts_the_live_root_without_a_launch_and_installs_only_binding_page_enable_and_script
Probe_and_renew_without_any_process_are_silent
Probe_of_an_unknown_app_logs_unknown_app
Probe_stands_down_when_the_app_already_has_a_session
Probe_takes_the_first_root_that_has_a_window
Probe_without_an_adoptable_root_is_silent_and_never_retried(scenario: "helperOnly", outcome: "notRunning")
Probe_without_an_adoptable_root_is_silent_and_never_retried(scenario: "none", outcome: "notRunning")
Probe_without_an_adoptable_root_is_silent_and_never_retried(scenario: "otherProfile", outcome: "notRunning")
Probe_without_an_adoptable_root_is_silent_and_never_retried(scenario: "rootGone", outcome: "notRunning")
Probe_without_an_adoptable_root_is_silent_and_never_retried(scenario: "rootWithoutWindow", outcome: "noWindow")
Probe_without_an_adoptable_root_is_silent_and_never_retried(scenario: "siblingProfile", outcome: "notRunning")
Process_exit_during_cdp_setup_reports_exit_first_then_abandons_cdp_without_warning
Process_exit_during_reconnect_ends_the_loop_without_cdp_lost
Process_exit_not_caused_by_stop_reports_process_exited
Process_exit_while_connecting_reports_exit_first_then_abandons_cdp_without_warning
Reconnect_on_an_unused_loopback_port_returns_null
Reconnect_opens_the_same_target_path_on_a_real_loopback_socket
Reconnect_rejects_an_endpoint_outside_the_app_loopback_port(url: "ws://0.0.0.0:9222/devtools/page/X")
Reconnect_rejects_an_endpoint_outside_the_app_loopback_port(url: "ws://127.0.0.1:9333/devtools/page/X")
Reconnect_rejects_an_endpoint_outside_the_app_loopback_port(url: "ws://192.168.1.10:9222/devtools/page/X")
Reconnect_rejects_an_endpoint_outside_the_app_loopback_port(url: "ws://localhost:9222/devtools/page/X")
Reconnect_rejects_an_endpoint_outside_the_app_loopback_port(url: "wss://127.0.0.1:9222/devtools/page/X")
Renew_after_a_recovered_drop_renews_again
Renew_after_cdp_lost_has_no_channel_and_after_stop_no_session
Renew_during_a_reconnect_is_skipped_and_starts_no_second_loop
Renew_of_a_started_session_reconnects_with_the_renew_trigger
Renew_reconnects_the_adopted_session_to_its_endpoint_on_the_reconnect_schedule
Renew_that_never_reconnects_is_cdp_lost_exactly_at_the_reconnect_timeout
Renew_while_the_start_is_in_progress_is_not_ready
Restart_checks_profile_and_port_only_after_the_old_root_has_exited
Restart_handled_before_the_watchers_exit_reaches_the_orchestrator_brings_a_new_root_to_the_foreground
Same_version_logs_only_browser_version_before_app_launch(lastVersion: "156.0.4314", exeVersion: "156.0.4314.0")
Same_version_logs_only_browser_version_before_app_launch(lastVersion: "156.0.4314.0", exeVersion: "156.0.4314")
Same_version_logs_only_browser_version_before_app_launch(lastVersion: "156.0.4314.050", exeVersion: "156.0.4314.50")
Same_version_logs_only_browser_version_before_app_launch(lastVersion: "156.0.4314.50", exeVersion: "156.0.4314.50")
Same_version_logs_only_browser_version_before_app_launch(lastVersion: "156.0.4314.50\r\n", exeVersion: "156.0.4314.50")
Second_renew_after_a_successful_renew_renews_again
Second_start_closes_the_previous_session_silently_and_reports_its_own_window
Send_on_a_closed_socket_during_setup_is_cdp_unavailable_with_setup_failed
Session_correlates_replies_by_increasing_id_and_turns_error_into_exception
Session_delivers_events_and_signals_close
Session_refuses_runtime_enable_before_sending_anything
Setup_failure_on_reconnect_disposes_the_transport_and_keeps_trying(failMethod: "Page.addScriptToEvaluateOnNewDocument")
Setup_failure_on_reconnect_disposes_the_transport_and_keeps_trying(failMethod: "Page.enable")
Setup_failure_on_reconnect_disposes_the_transport_and_keeps_trying(failMethod: "Runtime.addBinding")
Setup_reply_held_on_a_reconnected_transport_is_bounded_by_the_deadline
Setup_reply_missing_at_the_deadline_is_cdp_unavailable_with_setup_failed
Shipped_driver_manifests_parse_under_their_folder_name
Slow_navigation_reply_does_not_count_against_the_cdp_deadline
Socket_closing_during_setup_keeps_the_cdp_unavailable_path_without_reconnect
Stale_session_traffic_after_replacement_is_ignored
Stale_traffic_from_the_channel_replaced_by_renew_is_ignored
Start_after_an_adopted_session_lost_cdp_stops_the_orphan_and_launches_instead_of_reusing
Start_after_an_adoption_without_cdp_stops_the_orphan_and_launches_as_before
Start_during_the_probe_on_the_orchestrator_gives_one_foreground_with_the_adopted_window
Start_during_the_probe_waits_for_it_and_reuses_the_adopted_session_without_a_launch
Starting_window_attached_after_home_gets_compensation_not_foreground
Stop_after_the_watcher_reported_the_exit_posts_only_completion
Stop_between_reconnect_attempts_ends_the_loop_with_only_the_stop_results
Stop_closes_cdp_window_and_tree_then_reports_exit_and_completion
Stop_during_cdp_connect_fails_the_start_without_cdp_unavailable
Stop_during_reconnect_cancels_it_and_a_late_transport_is_disposed
Stop_during_the_watchers_exit_post_completes_only_after_that_exit
Stop_during_window_wait_fails_the_start_and_kills_the_tree
Stop_gives_up_waiting_for_the_root_after_5_seconds
Stop_kills_the_tree_when_the_window_ignores_close_for_3_seconds
Stop_of_a_new_session_after_a_reported_exit_reports_its_exit_again
Stop_of_an_adopted_session_closes_the_window_kills_the_tree_and_reports_exit
Stop_waits_for_the_root_to_exit_after_killing_the_tree
Stop_while_a_reconnected_transport_holds_its_setup_reply_leaves_no_live_channel
Stop_while_a_setup_reply_is_outstanding_fails_the_start_as_stopped
Stop_without_a_session_still_reports_exit_and_completion
Target_is_the_first_loopback_page_that_is_not_devtools
Target_outside_the_app_loopback_port_is_never_reconnected_and_ends_in_cdp_lost
Two_successive_drops_both_recover_on_the_same_endpoint
Unknown_app_fails_without_launching
Unknown_version_is_logged_as_unknown_without_a_change_entry_and_the_start_continues(lastVersion: "  \r\n", exeVersion: "156.0.4314.50", expectedVersion: "156.0.4314.50", expectedPrevious: "unknown")
Unknown_version_is_logged_as_unknown_without_a_change_entry_and_the_start_continues(lastVersion: "", exeVersion: "156.0.4314.50", expectedVersion: "156.0.4314.50", expectedPrevious: "unknown")
Unknown_version_is_logged_as_unknown_without_a_change_entry_and_the_start_continues(lastVersion: "155.0.4283.45", exeVersion: null, expectedVersion: "unknown", expectedPrevious: "155.0.4283.45")
Unknown_version_is_logged_as_unknown_without_a_change_entry_and_the_start_continues(lastVersion: "garbage", exeVersion: "156.0.4314.50", expectedVersion: "156.0.4314.50", expectedPrevious: "unknown")
Unknown_version_is_logged_as_unknown_without_a_change_entry_and_the_start_continues(lastVersion: null, exeVersion: "156.0.4314.50", expectedVersion: "156.0.4314.50", expectedPrevious: "unknown")
Unknown_version_is_logged_as_unknown_without_a_change_entry_and_the_start_continues(lastVersion: null, exeVersion: null, expectedVersion: "unknown", expectedPrevious: "unknown")
Unparsable_product_is_unconfirmed_and_the_start_completes(result: "{\"product\":\"Edg/garbage\"}")
Unparsable_product_is_unconfirmed_and_the_start_completes(result: "{\"product\":\"Edge\"}")
Unparsable_product_is_unconfirmed_and_the_start_completes(result: "{\"product\":null}")
Unparsable_product_is_unconfirmed_and_the_start_completes(result: "{}")
Unusable_list_gives_no_target(json: "")
Unusable_list_gives_no_target(json: "[ { \"type\": \"page\", \"url\": \"about:blank\" } ]")
Unusable_list_gives_no_target(json: "[]")
Unusable_list_gives_no_target(json: "junk")
Unusable_list_gives_no_target(json: "{}")
Version_change_is_logged_before_launch_even_when_cdp_then_never_answers
Wake_renews_the_adopted_session_and_a_later_cdp_lost_fails_the_tile
Window_after_the_orchestrators_start_timeout_is_hidden_and_restart_relaunches
```

## Auto Run Result

Status: built

**Zmiana.** `BrowserHost` i `BrowserHostTests` są klasami `partial`, a ich członkowie leżą bez zmian treści w plikach tematycznych. Nazwy testów, także pełne, zostały te same.

**Pliki.**
- `src/MediaStation.App/Hosts/Browser/BrowserHost.cs` -- powierzchnia portu, pola i konstruktor.
- `BrowserHost.Launch.cs`, `.Cdp.cs`, `.PageMessages.cs`, `.Reconnect.cs`, `.Probe.cs`, `.Renew.cs`, `.Stop.cs`, `.Session.cs` -- po jednym temacie, najwięcej 295 linii.
- `tests/MediaStation.Core.Tests/BrowserHostTests.cs` -- doc klasy, stałe i pomocnicze kilku tematów.
- `BrowserHostTests.Support.cs` -- harness i fake'i.
- `BrowserHostTests.Launch.cs`, `.Cdp.cs`, `.PageMessages.cs`, `.Reconnect.cs`, `.Probe.cs`, `.Renew.cs`, `.Stop.cs`, `.Session.cs`, `.Restart.cs` -- testy według tematów, najwięcej 609 linii.
- `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj` -- 8 linków do nowych plików hosta.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- ścieżka w otwartym DW-56.

**Przegląd (thorough, 4 soczewki, 26 uwag).** Poprawki: 7 wierszy, wszystkie `low`. Odroczone: 1, kolejność blokad nieopisana w komentarzu. Odrzucone: 18, każda z powodem w Review Triage Log.

**Rekomendacja kolejnego przeglądu:** nie. Poprawione 0 `high` i 0 `medium`.

**Weryfikacja.** Na UM760, z commita `81b4e12`: build Release z 0 ostrzeżeń, 1684 testy bez pominiętych, lista 223 przypadków identyczna ze spisem, `npm test` 182, smoke'i tracer, reconnect, errors, adopt, restart i `-SelfTest` z kodem 0, a restart loguje `stopping>starting:ProcessExited` w P2 i P5. Szczegóły w Implementation Notes.

**Ryzyka.**
- Cztery uwagi o wąskich wyścigach w `StartCoreAsync` i `ConnectCdpAsync` są sprzed story, a kod przeniesiono bez zmian, więc nadal tam są. Odrzucono je jako `low`.
- Tabele w Code Map opisują układ sprzed poprawek z przeglądu; aktualny układ podaje Plan Change Log.
- Żywe smoke'i nie obejmują zalogowanego Netflixa z odtwarzaniem; to sprawdza odbiór całej epiki na UM760.
