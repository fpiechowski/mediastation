---
title: 'Adopcja kiosku na dokumencie spoza aplikacji wraca na startUrl (AD-10, DW-160)'
type: 'bugfix'
ticket: '3'
created: '2026-11-09'
status: 'built'
baseline_revision: 'd86b9b39550ad6bcc53924663fbc94e5e0c86dda'
route: 'full'
route_source: 'auto'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: ['{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md']
warnings: ['oversized']
deferred:
  - summary: >-
      DW-137 keeps `owner: epic-netflix-stabilization, wpis 3` although 12.3 assessed it and left it open, so after 12.3 closes the entry has no owner.
    evidence: |-
      deferred-work.md DW-137: the 12.3 Update says the owner after 12.3 is Sofia's call, but the owner field still names this ticket. Pre-existing ownership set by Sofia at the close of epic-netflix-dpad; the decision belongs to the Build lead / Sofia, not to this build.
    location: >-
      _bmad-output/initiative-mediastation-mvp/deferred-work.md (DW-137)
    severity: low
---

<intent-contract>

## Intent

**Problem:** Adopcja rozróżnia tylko dokument z PageRuntime i bez niego, więc kiosk, który w przerwie MediaStation przeszedł na `edge://newtab/` (Home z pilota), dostaje cichy reload i zostaje stroną przeglądarki; OK na kafelku pokazuje MSN zamiast Netflixa (odbiór epiki 7, S29–S31).

**Approach:** Reguła AD-10 „Adopcja” → „Dokument spoza aplikacji”: czysta funkcja w Core dopasowuje URL głównej ramki z `Page.getFrameTree` do wzorców `matches` manifestu (schemat i host, bez ścieżki); dokument spoza aplikacji zamiast pytania dostaje jeden `Page.navigate` na `startUrl` i czekanie na `hello` jak po reloadzie DW-56; to samo sprawdzenie robią reconnect i Renew do pierwszego `hello`; `DriverManifest.Parse` waliduje wzorce i `startUrl` (AD-6).

## Boundaries & Constraints

**Always:** tylko metody CDP z AD-1 (`Page.navigate` wyłącznie na `startUrl`), bez `Runtime.enable`; nawigacja biegnie po `MarkReady`, poza zadaniem sondy (termin `cdpConnectTimeout` jej nie obejmuje); jedyny termin to `cdpReconnectTimeout` od wysłania `Page.navigate`; `CdpLost` dopiero na końcu terminu (brak `hello` albo błąd nawigacji); najwyżej jedna nawigacja na adopcję i na każdy reconnect/Renew w oknie przed pierwszym `hello`; `origin` w logu bez ścieżki i query; Start, akcje, Home, reconnect i Stop nie czekają na nawigację; nazwy logów i kod po angielsku, komentarze w stylu otoczenia.

**Never:** zmiana zwykłej adopcji `/watch` (pytanie, `noRuntime` → reload, `lateNull`, `frameTreeUnread`); porównywanie URL-i dokumentów zamiast `loaderId` (DW-56); powrót historią, samo `Failed`; wyłączanie Home/Back Edge, okno domyślnej przeglądarki, `--supervise`; zmiany w `web/`; zmiany konta Netflix poza tym, co robią istniejące kontrole.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Nowa karta | adopcja, `frame.url` = `edge://newtab/` | `adoptionProbed {foreign, navigate, origin: "edge:"}` (Info), bez `Runtime.evaluate` i `Page.reload`, jeden `Page.navigate {url: startUrl}`, `pageNavigated {appId, trigger: adoption}`; `PageSessionReady` dopiero z `hello` | — |
| about:blank / MSN | `about:blank`, `https://ntp.msn.com/edge/ntp?x=1` | jak wyżej, `origin` `about:` / `https://ntp.msn.com` | — |
| Brak `hello` | po nawigacji strona milczy | `cdpLost {reason: helloTimeout, trigger: adoption}` i jeden `CdpLost` dokładnie na `cdpReconnectTimeout` od wysłania | Stop, wyjście, zerwanie, Renew kończą czekanie bez `CdpLost` |
| Błąd nawigacji | wyjątek CDP albo niepuste `errorText` | `pageNavigateFailed {appId, trigger: adoption, reason}` (Warn), `CdpLost {reason: navigateFailed}` dopiero na końcu terminu; `hello` mimo błędu → gotowość, bez `CdpLost` | — |
| Reconnect/Renew przed `hello` | flaga „foreign” w sesji, nowe drzewo na obcym originie | `cdpDocumentForeign {appId, trigger, origin}`, jedna nawigacja z `trigger: adoption`, dalej jak wyżej | drzewo na originie aplikacji → zwykłe DW-56 (`loaderId`) |
| Po `hello` | flaga zdjęta | reconnect nie sprawdza originu | — |
| Dokument aplikacji | `https://www.netflix.com/watch/1`, z PageRuntime lub bez | bez zmian (pytanie; `noRuntime` → reload), zero `pageNavigated` | — |
| `frameTreeUnread` / brak `url` | odczyt drzewa zawiódł albo bez `frame.url` | origin nieznany → ścieżka pytania jak dotąd | — |
| Zły manifest | wzorzec spoza składni, `startUrl` poza wzorcami | `DriverManifest.Parse` → `Rejected` z powodem (start i adopcja: `pageAssetInvalid`) | — |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Config/DriverManifest.cs` -- `Parse`; dodać walidację każdego wzorca i `startUrl` vs wzorce; manifest dostaje metodę `IsAppDocument(string? url)` → `bool?` (`null` = URL nieznany/nieparsowalny).
- `src/MediaStation.Core/Config/MatchPattern.cs` (nowy, obok) -- czyste funkcje: `TryParse`/walidacja wzorca Chromium (`*`|`http`|`https` `://` `*`|`*.host`|`host` `/` ścieżka; bez portu, bez `<all_urls>`), `Matches(pattern, Uri)` (schemat `*` = http/https, `*.x` = x i subdomeny, ścieżka i port ignorowane), `LogOrigin(url)` (`scheme://host[:port]` dla http(s), `scheme:` dla reszty).
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Probe.cs` -- `AdoptCdpAsync`: weź `assets.Manifest`, odczyt drzewa daje też `frame.url`; po `MarkReady`+`WatchCdp`: obcy → `session.MarkForeign(manifest)`, log `adoptionProbed {foreign, navigate, origin}` (4 pola), fire-and-forget nawigacji; inaczej `ProbeAdoptedDocumentAsync` bez zmian. `LogAdoptionProbed` zna `foreign` (Info).
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Document.cs` -- `ReadFrameLoaderIdAsync` → odczyt `(loaderId, url?)`; `ReloadReplacedDocumentAsync` uogólnić na wspólne czekanie na `hello` z wariantem nawigacji (`Page.navigate {url}`; `errorText`/wyjątek → `pageNavigateFailed`, sukces → `pageNavigated`; `cdpLost.reason` `navigateFailed`|`helloTimeout`). Reload bez zmian w zachowaniu i logach.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Reconnect.cs` -- `TryReconnectOnceAsync`: przy fladze foreign sprawdź origin przed `CheckDocument`; wynik próby rozróżnia Same/Replaced/Foreign; `ReconnectAsync` dla Foreign loguje `cdpDocumentForeign` i nawiguje z `trigger: adoption`.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Session.cs` -- stan `ForeignManifest` (pod `_gate`): ustawiany przy adopcji obcego dokumentu, zdejmowany w `NoteHello` (bieżący kanał, skrypt zainstalowany).
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Connect`/`Cdp.cs` -- start (`ConnectCdpAsync`) bez zmian.
- `BrowserHost.Renew.cs` -- bez zmian (Renew idzie przez `ReconnectAsync`).
- `tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs` -- `FakeTransport.FrameTreeResult`/`FrameUrl` do podania URL; reużyć `Adopt`, `AdoptWithHeldQuestion`, `AssertLostExactlyAtTheDeadline`, `StepToAttempt`, `NavigateAndSettle`, `HelloPayload`.
- `tests/MediaStation.Core.Tests/BrowserHostTests.AdoptionProbe.cs` -- wzór testów adopcji; `AssertAdoptionProbed` sprawdza 3 pola (foreign ma 4).
- `tests/MediaStation.Core.Tests/BrowserHostTests.PageMessages.cs:226-273` -- testy `Parse` i `Shipped_driver_manifests_parse_under_their_folder_name`.
- `tools/check-browserhost-adopt.ps1` -- żywa kontrola; kroki 3 i 6 mają liczyć `pageNavigated` osobno (0); nowy krok z dokumentem spoza aplikacji.
- `tools/samples/page/drivers/browserhost-sample/manifest.json`, `web/page/drivers/netflix/manifest.json` -- muszą przejść nową walidację (dziś przechodzą).

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Config/MatchPattern.cs`, `DriverManifest.cs` -- wzorce, dopasowanie, origin do logu, walidacja w `Parse` (powody po polsku jak obecne) -- AD-6, kryterium 5.
- [x] `tests/MediaStation.Core.Tests/MatchPatternTests.cs` (nowy) + `BrowserHostTests.PageMessages.cs` -- dopasowania (ścieżka bez znaczenia, `*.`, schemat `*`, port, wielkość liter hosta, `edge://newtab/`, `about:blank`, `https://ntp.msn.com/...`, `chrome-error://`, pusty/zły URL → `null`), `LogOrigin`, odrzucenia `Parse` (zły wzorzec, port, `<all_urls>`, brak ścieżki, `startUrl` poza wzorcami) -- kryterium 5, 7.
- [x] `BrowserHost.Session.cs`, `BrowserHost.Document.cs`, `BrowserHost.Probe.cs`, `BrowserHost.Reconnect.cs` -- reguła z Code Map -- kryteria 1–4, 6.
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests.ForeignDocument.cs` (nowy, testy `ForeignDocument_*`) -- wiersze macierzy: `edge://newtab/` i `about:blank` (test pada na kodzie bazowym), MSN, brak `hello` dokładnie na terminie, `errorText` i wyjątek CDP (`hello` mimo błędu bez `CdpLost`), reconnect i Renew przed `hello` (obcy → jedna nawigacja; aplikacja → DW-56), po `hello` bez sprawdzania originu, Start/akcja/Stop nie czekają, Orchestrator dostaje `pause` po `hello`, dokument aplikacji bez `pageNavigated` -- kryteria 1–4, 6, 7.
- [x] `tools/check-browserhost-adopt.ps1` -- kroki 3 i 6: zero `pageNavigated {trigger: adoption}` i `adoptionProbed.result` ≠ `foreign`; nowy krok 7 po kroku 6: Edge na wierzchu, zabicie MediaStation, `VK_BROWSER_HOME` (0xAC) do okna Edge, czekanie ≤ 10 s, aż `/json/list` pokaże URL poza originem `startUrl`; inaczej narzędzie samo ustawia `about:blank` (`location.href`) i to zapisuje; czwarty start: `adoptionProbed {foreign, navigate, origin}`, jeden `pageNavigated {adoption}`, zero `pageReloaded`, `pageHello` → `pageSessionReady` → `pauseResolved {cmdId}`, bez `cdpLost`; OK → Edge na wierzchu, `/json/list` na originie `startUrl`, strzałka → `pageActionDelivered`; zrzuty `after-foreign-adoption.png`, `after-foreign-adoption-ok.png`; ostrzeżenia w przebiegu = porażka; opis `.DESCRIPTION` i komunikat PASS -- kryteria 1, 3, 6, 7.
- [x] `_bmad-output/.../architecture-mediastation.md` -- tylko gdy budowa doprecyzuje AD-6/AD-10 (np. brak portu we wzorcach, wpis `cdpDocumentForeign`); `deferred-work.md` -- `Update` DW-137 z oceną.

**Acceptance Criteria:**
- Given kiosk adoptowany na `edge://newtab/` lub `about:blank`, when MediaStation startuje, then log ma `adoptionProbed {foreign, navigate, origin}`, jeden `pageNavigated {trigger: adoption}` i po `hello` `pageSessionReady`, a OK na kafelku pokazuje stronę z originu `startUrl` (`/json/list`), nigdy stronę przeglądarki.
- Given ta sama adopcja bez `hello` albo z błędem nawigacji, when mija `cdpReconnectTimeout` od wysłania, then jeden `CdpLost` (kafelek `Failed`, „Uruchom ponownie” w menu).
- Given adopcja grającego `/watch` (z PageRuntime albo bez), when MediaStation adoptuje, then wynik jak w S29/S32: `adoptionProbed` ≠ `foreign`, ≤ 1 `pageReloaded {adoption}`, 0 `pageNavigated {adoption}`.
- Given manifest z wzorcem spoza składni albo `startUrl` poza wzorcami, when host go czyta, then start i adopcja kończą się `pageAssetInvalid` z powodem.

## Implementation Notes

- Zbudowane zgodnie z Design Notes: `MatchPattern` (Core, czyste funkcje `Validate`, `Matches`, `TryParseUrl`, `LogOrigin`), `DriverManifest.IsAppDocument` → `bool?`, walidacja w `Parse`; w hoście `ReadFrameTreeAsync` → `(loaderId, url?)`, wspólny `SendAndAwaitHelloAsync` (reload bez zmian w zachowaniu i logach), `NavigateForeignDocumentAsync`, stan sesji `ForeignManifest` (ustawiany przed `MarkReady`/`WatchCdp`, zdejmowany tylko w `NoteHello`), `ReconnectDocument { Same, Replaced, Foreign }` w `TryReconnectOnceAsync`.
- Decyzja (2026-11-09 (auto)): pytanie otwarte z Notes o `matches` Netflixa: zostaje `["https://www.netflix.com/*"]`. Powód: driver rozpoznaje ekrany tylko po ścieżce na `www.netflix.com`, fixture'y i testy webu znają tylko ten host, a żywy przebieg kroku 7 na świeżym profilu kontroli wylądował po `/browse` na stronie logowania Netflixa na originie `https://www.netflix.com` (`/json/list` po OK, zrzut `after-foreign-adoption-ok.png`). Logowanie u innego dostawcy tożsamości nie wystąpiło.
- Decyzja (2026-11-09 (auto)): `pageNavigateFailed` adopcji ma pola `{appId, trigger, reason}` (`reason` = `errorText` albo komunikat wyjątku CDP), jak `pageReloadFailed`; `pageNavigated` ma tylko `{appId, trigger}`, bez URL-a. Ta sama nazwa wpisu przy starcie ma dalej `{appId, url, errorText}` (bez zmian).
- Decyzja (2026-11-09 (auto)): drzewo bez `url` albo z `url`, który nie jest bezwzględnym adresem, przy reconnekcie z flagą foreign idzie ścieżką DW-56 (origin nieznany), jak przy adopcji ścieżką pytania.
- Obserwacja z żywego przebiegu (UM760, Edge 157.0.4341.42): dla strony nowej karty Edge `/json/list` podaje `edge://newtab/`, a `Page.getFrameTree` i `location.href` dokument `https://ntp.msn.com/…`, więc log adopcji ma `origin: https://ntp.msn.com`. Kontrola zbiera obie wartości (`/json/list` i `location.href` przez własne połączenie CDP) i akceptuje dowolny zaobserwowany obcy origin. Pierwsze dwa przebiegi kontroli padły tylko na tej asercji narzędzia (produkt zalogował poprawny wpis), poprawka w kontroli.
- Architektura (AD-10, „Dokument spoza aplikacji”) doprecyzowana z budowy: zawężenie składni wzorców (schemat `*`/`http`/`https`, bez portu, ścieżka wymagana, bez `<all_urls>`, port adresu się nie liczy) i wpis `cdpDocumentForeign {appId, trigger, origin}`; `.memlog.md` ma wpis zdarzenia. DW-137: `Update` z oceną, wpis zostaje otwarty (12.3 nie zmienia ścieżki pytania dokumentu aplikacji), właściciela po 12.3 ustala Sofia.
- `Shipped_driver_manifests_parse_under_their_folder_name` czyta też `tools/samples/page/drivers` (manifest `browserhost-sample` przechodzi nową walidację).

## Plan Change Log

## Review Triage Log

### 2026-11-09 — Review pass
- verdicts: 30 findings — high 0, medium 2, low 15, false 13, maybe-false 0
- findings:
  - `[low]` `[reject]` blind-hunter: `MatchPattern.Validate` przyjmuje host `*` (`https://*/*`), co uczyniłoby każdy origin dokumentem aplikacji — to składnia Chromium, którą AD-10 przyjmuje; żaden manifest w repo jej nie używa (`Shipped_driver_manifests_*`), a kolejne zawężenie wymagałoby decyzji architektury, nie bezpośredniej poprawki.
  - `[medium]` `[patch]` blind-hunter: brak testu reconnectu przed `hello` na drzewie bez `url` przy fladze foreign — wspólna przyczyna z wierszem verification-gap; dodana teoria testów (patrz niżej).
  - `[low]` `[reject]` blind-hunter: brak testów trwałości flagi (dwa zerwania, `hello` na starym kanale, `errorText` na ścieżce reconnectu) — `hello` ze starego kanału odcina `OnCdpEvent` (`IsCurrent`) przed `NoteHello`; dwa zerwania i błąd nawigacji idą tymi samymi metodami co pokryte przypadki (`TryReconnectOnceAsync`, `NavigateForeignDocumentAsync`); mało prawdopodobne w użyciu, dopisanie testów wykracza poza bezpośrednią poprawkę.
  - `[low]` `[patch]` blind-hunter: AD-10 „Dalej” nie opisuje `reason` w `pageNavigateFailed` ani `cdpLost.reason: navigateFailed` — dopisane w AD-10.
  - `[low]` `[patch]` blind-hunter: `pageNavigateFailed` ma dwa schematy (start `{appId, url, errorText}`, adopcja `{appId, trigger, reason}`) — różnica zapisana w AD-10 tym samym punktem.
  - `[low]` `[patch]` blind-hunter: nowe i przepisane komentarze po polsku wbrew AGENTS.md (kod i komentarze po angielsku od 2026-11-07) — przetłumaczone tylko komentarze napisane lub przepisane w tym diffie.
  - `[false]` `[reject]` blind-hunter: `Foreign` z `Manifest == null` trafia do `default:` i zgłasza gotowość — `TryReconnectOnceAsync` tworzy `Foreign` tylko z niepustym manifestem (`session.ForeignManifest is { } manifest`), stan nieosiągalny.
  - `[low]` `[reject]` blind-hunter: `MatchPattern` — opis „nothing throws” a `ArgumentNullException`, ponowna walidacja przy każdym `Matches`, mylący komunikat dla IPv6 — kosmetyka; koszt pomijalny (jeden wzorzec, raz na adopcję/reconnect).
  - `[low]` `[reject]` blind-hunter: niespójna normalizacja IDN (`IdnHost` vs host wzorca) i `Get-UrlOrigin` duplikuje `LogOrigin` — wzorzec Unicode zawodzi głośno w `Parse` (`startUrl` nie pasuje), serwisy z repo mają hosty ASCII; mało prawdopodobne.
  - `[low]` `[patch]` blind-hunter: krok 7 kontroli dodaje do `$foreignOrigins` także origin `startUrl`, a strażnik porównuje podciąg (`-like`) — filtr originów różnych od `$startOrigin` i dokładne porównanie.
  - `[false]` `[reject]` blind-hunter: `pauseResolved {staleAnswer}` niewyjaśnione — AD-10 („Zbudowane”, story 7.32) opisuje ten sam wynik przy adopcji: termin `pauseConfirmMs` mija przed gotowością (`sessionPending`), więc `pause` po `hello` to `staleAnswer`; spodziewane.
  - `[low]` `[defer]` blind-hunter: DW-137 ma `owner` wskazujący na kończący się 12.3 — ustalenie właściciela należy do Sofii; zapisane w `deferred` i w handoffie pod `Open`.
  - `[false]` `[reject]` blind-hunter: reconnect używa manifestu z chwili adopcji wbrew AD-13 — reconnect zawsze używał zasobów sesji z chwili startu/adopcji (`Session.InitScript` z `driverVersion` z manifestu); AD-13 dotyczy odczytu przy starcie i adopcji, które to robią.
  - `[low]` `[reject]` blind-hunter: krok 7 zgłasza problem środowiska (strona nie opuszcza originu) jako FAIL zamiast exit 2 — tak samo działa istniejący krok 6 (`no new document within 30s` → FAIL); spójne z kontrolą, mało prawdopodobne.
  - `[low]` `[reject]` edge-case-hunter: reconnect na tym samym dokumencie aplikacji przed jego `hello` zostawia flagę, więc późniejszy reconnect nawiguje „aplikację” na `startUrl` — nawigacja zachodzi tylko, gdy URL jest poza `matches`, czyli gdy na ekranie i tak nie ma aplikacji; dla strony aplikacji reconnect idzie DW-56. Skutek łagodny, mało prawdopodobny.
  - `[low]` `[reject]` edge-case-hunter: `hello` z dokumentu z PageRuntime spoza originu (NTP, który sam nawiguje) zdejmuje flagę i daje gotowość — AD-10 przyjmuje pierwsze przyjęte `hello` jako koniec okna; wyścig samonawigacji NTP z `Page.navigate` nie wystąpił w żywym przebiegu, a strażnik z ponownym odczytem drzewa to nowe zachowanie spoza AD.
  - `[low]` `[reject]` edge-case-hunter: wzorzec z hostem IDN Unicode nigdy nie pasuje — jak wiersz IDN wyżej: zawodzi głośno w `Parse`.
  - `[low]` `[reject]` edge-case-hunter: `VK_BROWSER_HOME` może otworzyć drugą kartę i `Get-PageTarget` rzuci — w kiosku Home nawiguje tę samą kartę (żywy przebieg: jeden cel, `edge://newtab/`); mało prawdopodobne.
  - `[false]` `[reject]` edge-case-hunter: `hello` ze strony błędu `chrome-error://` po nieudanej nawigacji daje gotowość — AD-10 („Dalej”, „Po reloadzie”) mówi wprost, że gotowość przychodzi także ze strony błędu sieci, a utrata sieci jest poza MVP.
  - `[medium]` `[patch]` verification-gap: brak testu reconnectu/Renew przed `hello` na drzewie bez użytecznego `url` po adopcji obcego dokumentu — dodana teoria `Dropped`/`Renewed` × warianty `url` z asercją DW-56 (reload, `cdpDocumentReplaced`, bez `cdpDocumentForeign` i `Page.navigate`).
  - `[false]` `[reject]` intent-alignment: test `edge://newtab/` karmi URL, którego produkt na tym Edge nie dostaje (drzewo daje `ntp.msn.com`) — kryterium 7 wymaga obu wejść; MSN jest w tej samej teorii i w żywym kroku 7.
  - `[false]` `[reject]` intent-alignment: „OK pokazuje Netflixa” sprawdzane po originie, bez „Kontynuuj oglądanie” — Notes wpisu przenoszą żywe S29–S31 na profilu `netflix` do odbioru epiki na UM760; kryterium 7 wymaga originu na nowym przebiegu.
  - `[false]` `[reject]` intent-alignment: kryterium 6 na grającym `/watch` tylko w testach — kryterium 7 ogranicza żywą kontrolę kryterium 6 do jej dotychczasowych przebiegów; reszta w odbiorze.
  - `[false]` `[reject]` intent-alignment: okno przed zatwierdzeniem nawigacji pokazuje stary dokument — AD-10 („Gdzie biegnie”) nazywa to stanem przejściowym, a kryterium 1 mówi „po pierwszym przyjętym `hello`”.
  - `[low]` `[reject]` intent-alignment: składnia wzorców węższa niż Chromium (port, `file`, `<all_urls>`) — decyzja `(auto)` zapisana w AD-10 i w handoffie do ewentualnego odwrócenia; dla serwisu streamingowego te formy nie mają zastosowania.
  - `[false]` `[reject]` intent-alignment: dodatkowe pola logu (`reason`, `cdpDocumentForeign`) — decyzje `(auto)` zapisane w planie i w AD-10; nie zmieniają wymaganych pól.
  - `[false]` `[reject]` intent-alignment: kryterium 4 tylko w testach — kryterium 7 przypisuje kryterium 4 testowi.
  - `[false]` `[reject]` intent-alignment: restart z menu sprawdzony przez `J4Pump`, nie przez UI — to ta sama ścieżka Orchestratora co menu; `errorText` i wyjątek kończą się tym samym `CdpLost`.
  - `[false]` `[reject]` intent-alignment: pytanie otwarte rozstrzygnięte na niezalogowanym profilu — Notes każą sprawdzić „fixture'y i żywą sesję”; zalogowana bramka profili jest na tym samym hoście `www.netflix.com` (driver i `/browse`), konto nie mogło być użyte poza istniejącymi kontrolami.
  - `[false]` `[reject]` intent-alignment: wyzwalacz w kroku 7 syntetyczny, ścieżka `about:blank` niewykonana na żywo — `about:blank` pokrywają testy jednostkowe; żywy klawisz Home odtwarza S30 wierniej niż zapasowa ścieżka.

## Design Notes

- Wynik próby reconnectu: `enum ReconnectDocument { Same, Replaced, Foreign }` zamiast `bool DocumentReplaced`; `Foreign` tylko przy fladze sesji i znanym obcym URL-u.
- Wspólny rdzeń czekania: `SendAndAwaitHelloAsync(session, cdp, trigger, Func<CancellationToken, Task<string?>> send)` — `send` zwraca `null` przy sukcesie albo powód błędu; reload i nawigacja różnią się tylko wysyłką i nazwami wpisów.
- Flaga foreign zostaje przy Renew/zerwaniu (nie zeruje jej `TryAttach`), znika tylko z przyjętym `hello`.
- Pytanie otwarte z Notes (`matches` Netflixa): rozstrzygnięcie zapisuje budowa w Implementation Notes z datą i `(auto)`, na podstawie kodu drivera (rozpoznaje ekrany tylko po ścieżce na `www.netflix.com`), fixture'ów i żywego przebiegu (URL strony logowania świeżego profilu kontroli).

## Verification

Maszyna (2026-11-09): `MEDIASTATION`, `F7BSI`, `EliteMini Series` → ran on UM760. Przed przebiegiem: brak osieroconego kiosku Edge profilu `netflix` na porcie 9224 (`/json/list` nie odpowiada, jedyny korzeń Edge to `--no-startup-window`), MediaStation nie działa.

**Commands:**
- `dotnet test` -- expected: wszystkie testy zielone (merge check 1).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1`, `... tools/check-run-entries.ps1`, `pwsh -NoProfile -File tools/check-checks-module.ps1`, `pwsh -NoProfile -File tools/check-run-entries.ps1` -- expected: exit 0 każde (merge check 4).
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`, potem `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-adopt.ps1` -- expected: exit 0, dowody w `logs\browserhost-adopt-evidence-<ts>` (zrzuty z kroków 3–7).

**Evidence (2026-11-09, ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`; przed przebiegiem MediaStation nie działał, porty 9224 i 9237 wolne, `foreground.lock` brak):**
- `dotnet test`: 2867/2867 zielone (Core + App). Nowe: `ForeignDocument_*` 30, `MatchPatternTests` 71, nowe przypadki `Bad_manifest_is_rejected` i `Manifest_start_url_inside_a_subdomain_pattern_is_accepted`.
- Test pada na defekcie: mutacja wyłączająca gałąź foreign w `AdoptCdpAsync` (zachowanie bazowe) → 3/3 `ForeignDocument_new_tab_or_blank_*` (`edge://newtab/`, `about:blank`, MSN) czerwone; mutacja wyłączająca sprawdzenie originu w `TryReconnectOnceAsync` → 4 testy `ForeignDocument_reconnect_before_hello_*` czerwone; mutacja bez zdjęcia flagi w `NoteHello` → 2 testy `ForeignDocument_after_hello_*` czerwone. Kod przywrócony, pełny przebieg zielony.
- `check-checks-module.ps1` i `check-run-entries.ps1`: exit 0 w `powershell` i w `pwsh` (4 przebiegi).
- `tools/check-browserhost-adopt.ps1` (publish Release z tego drzewa): PASS, exit 0, `logs\browserhost-adopt-evidence-20261109-180758`. Kroki 3 i 6: `adoptionProbed {unhandled, ready}` i `{noRuntime, reload}`, 0 × `pageNavigated {adoption}`, jeden `pageReloaded {adoption}` w kroku 6. Krok 7: VK_BROWSER_HOME przy Edge na wierzchu przeniósł kiosk na `edge://newtab/` (dokument `https://ntp.msn.com`), czwarty start: `probeExisting {adopted}`, `adoptionProbed {foreign, navigate, origin: https://ntp.msn.com}`, jeden `pageNavigated {adoption}`, 0 × `pageReloaded`, `pageHello` → `pageSessionReady` → `pauseResolved {cmdId: 20, staleAnswer}`, bez `cdpLost` i bez ostrzeżeń; shell na wierzchu, Edge zminimalizowany; OK → Edge na wierzchu, `/json/list` na `https://www.netflix.com`, strzałka → `pageActionDelivered`. Zrzuty `after-foreign-adoption.png`, `after-foreign-adoption-ok.png` (strona logowania Netflixa świeżego profilu kontroli, nie MSN). Wcześniejsze przebiegi `-180436` i `-180627` padły tylko na asercji originu w narzędziu (patrz Implementation Notes).
- Dodatkowo `tools/check-browserhost-e2e.ps1 -Phases adopt` (sterownik testowy `browserhost-sample`, example.com): faza `adopt` exit 0, pass, krok 7 z `origin: https://ntp.msn.com` i powrotem na `https://example.com`; werdykt zestawu `PARTIAL` (exit 1) tylko dlatego, że wybrano jedną fazę. `logs\browserhost-e2e-20261109-180934`. Edge 157.0.4341.42 we wszystkich przebiegach (wpisy `browserVersion`).
- Nie dotyczy tego przebiegu: żywe powtórzenie S29–S31 na prawdziwym profilu `netflix` z pilotem (check beyond the criteria z Notes wpisu) należy do odbioru epiki na UM760; konto Netflix nie było używane (profil `browserhost-check`, niezalogowany).

**Evidence after review patches (2026-11-09, ran on UM760):** `dotnet test` 2873/2873 (6 nowych testów `ForeignDocument_reconnect_before_hello_on_a_tree_without_a_usable_url_takes_the_dw56_path`); `check-checks-module.ps1` i `check-run-entries.ps1` exit 0 w `powershell` 5.1 i `pwsh` 7; publish Release i `tools/check-browserhost-adopt.ps1`: PASS, exit 0, `logs\browserhost-adopt-evidence-20261109-182326` (krok 7: Home → `edge:`/`https://ntp.msn.com`, `adoptionProbed {foreign, navigate, origin: https://ntp.msn.com}`, jeden `pageNavigated {adoption}`, 0 × `pageReloaded`, `pageHello` → `pageSessionReady` → `pauseResolved {cmdId: 20, staleAnswer}`; OK → `/json/list` na `https://www.netflix.com`, strzałka → `pageActionDelivered`). Przed przebiegiem: MediaStation nie działał, port 9224 zamknięty (brak osieroconego kiosku `netflix`).

## Auto Run Result

- **Status:** built (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`).
- **Zmiana:** reguła AD-10 „Dokument spoza aplikacji”: adopcja dokumentu, którego URL głównej ramki nie pasuje schematem i hostem do `matches`, zamiast pytania i reloadu dostaje jedną `Page.navigate` na `startUrl` i czekanie na `hello` (`CdpLost` na końcu `cdpReconnectTimeout`); log `adoptionProbed {foreign, navigate, origin}`, `pageNavigated`/`pageNavigateFailed {trigger: adoption}`; reconnect i Renew przed pierwszym `hello` sprawdzają origin przed `loaderId` (`cdpDocumentForeign`); `DriverManifest.Parse` waliduje wzorce i `startUrl` (AD-6); zwykła adopcja bez zmian.
- **Pliki:**
  - `src/MediaStation.Core/Config/MatchPattern.cs` — nowe czyste funkcje: walidacja wzorca, dopasowanie schematu i hosta, origin do logu.
  - `src/MediaStation.Core/Config/DriverManifest.cs` — walidacja `matches` i `startUrl` w `Parse`, `IsAppDocument`.
  - `src/MediaStation.App/Hosts/Browser/BrowserHost.Probe.cs` — gałąź dokumentu spoza aplikacji w `AdoptCdpAsync`, log `foreign`.
  - `src/MediaStation.App/Hosts/Browser/BrowserHost.Document.cs` — odczyt `url` z drzewa, wspólne `SendAndAwaitHelloAsync`, `NavigateForeignDocumentAsync`.
  - `src/MediaStation.App/Hosts/Browser/BrowserHost.Reconnect.cs` — `ReconnectDocument { Same, Replaced, Foreign }`, `cdpDocumentForeign`.
  - `src/MediaStation.App/Hosts/Browser/BrowserHost.Session.cs` — stan `ForeignManifest` do pierwszego `hello`.
  - `tests/MediaStation.Core.Tests/BrowserHostTests.ForeignDocument.cs`, `MatchPatternTests.cs`, `BrowserHostTests.PageMessages.cs`, `BrowserHostTests.Support.cs` — testy reguły, wzorców i manifestu.
  - `tools/check-browserhost-adopt.ps1` — `pageNavigated` liczone osobno w krokach 3 i 6, nowy krok 7 z dokumentem spoza aplikacji.
  - `architecture-mediastation.md` (AD-10, „Dokument spoza aplikacji”: zawężenie składni `matches`, `cdpDocumentForeign`, pola `pageNavigateFailed` i `cdpLost.reason`), `.memlog.md`, `deferred-work.md` (Update DW-137).
- **Review (thorough, 4 soczewki, 30 uwag):** patch 5 wierszy w 4 wpisach (medium 1 wpis: test reconnectu na drzewie bez `url`; low 3 wpisy: pola logu w AD-10, komentarze po angielsku, filtr originów w kroku 7); defer 1 (właściciel DW-137, low); odrzucone 24 z powodami w Review Triage Log (13 false, 11 low).
- **Follow-up review:** `false` — poprawiono jeden wpis medium (tylko test) i trzy low, bez high.
- **Weryfikacja:** patrz Evidence wyżej (dotnet test, samotesty, żywa kontrola PASS dwukrotnie: `-180758` przed recenzją, `-182326` po niej).
- **Ryzyka resztkowe:** żywe powtórzenie S29–S31 na zalogowanym profilu `netflix` z pilotem (odcinek przez „Kontynuuj oglądanie”) należy do odbioru epiki na UM760; składnia wzorców węższa niż pełna Chromium (decyzja auto w AD-10); flaga foreign może przetrwać reconnect na dokumencie aplikacji przed jego `hello` (skutek tylko dla stron spoza `matches`); DW-137 otwarty bez nowego właściciela.
