---
title: 'Adversarial review: poprawka DW-160 (AD-1, AD-6, AD-10 „Dokument spoza aplikacji”, „Przerwa MediaStation”, Deferred)'
target: ../architecture-mediastation.md
scope: 'Niezatwierdzony diff 2026-11-09: AD-1 (`Page.navigate` tylko na `startUrl`), AD-6 (`matches` czytane przy adopcji), AD-10 („Dokument spoza aplikacji”, `frameTreeUnread`, „Przerwa MediaStation”), wiersz Deferred. Kontekst: AD-10 „Po reloadzie”, „Adopcja”, „Spóźniony null”, „Krok pause adopcji”, AD-14 „Gotowość sesji”.'
context: [src/MediaStation.App/Hosts/Browser/BrowserHost.Probe.cs, BrowserHost.Document.cs, BrowserHost.Reconnect.cs, BrowserHost.Renew.cs, BrowserHost.Session.cs, BrowserHost.Cdp.cs, BrowserHost.Launch.cs, BrowserHost.PageMessages.cs, src/MediaStation.Core/Config/DriverManifest.cs, Settings.cs, web/page/drivers/netflix/manifest.json, spike/extension/manifest.json, deferred-work.md DW-137 i DW-160, tickets/epic-netflix-stabilization wpis 3]
date: '2026-11-09'
lens: 'Przeciwnik: dwie jednostki o poziom niżej, każda zgodna z każdym AD co do litery, a mimo to niezgodne ze sobą'
---

# Adversarial review: poprawka DW-160

Maszyna: ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`). Recenzja tylko czyta: bez uruchamiania MediaStation, Edge i `tools/check-*`.

## Werdykt

**Przyjąć po dopisaniu dwóch zdań (M1, M2) przed budową wpisu 12.3.** 0 critical, 0 high, 3 medium, 3 low, do tego jedna uwaga spoza soczewki.

Reguła dobrze rozdziela przypadki w chwili decyzji: dokument spoza aplikacji nie dostaje pytania, dokument aplikacji nie dostaje nawigacji, więc budżety „jeden reload” i „jedna nawigacja” się nie nakładają, a `pause`, Stop i AppMenu dziedziczą sprawdzone zachowanie z „Po reloadzie”. Dziury są tam, gdzie poprawka odsyła do „Po reloadzie” i do reconnectu, a nie mówi, co z tego zostaje prawdą przy dokumencie spoza aplikacji. Reconnect porównuje `loaderId` z odniesieniem, którym przy adopcji jest dokument spoza aplikacji (M1). Tekst nie mówi, gdzie biegnie nawigacja względem zadania sondy, `MarkReady` i terminu setupu (M2). `matches` ma dziś dwóch możliwych właścicieli o różnej semantyce (M3). Poprawki to dopiski do AD-10 i AD-6, plus jedno słowo w AD-1. Kontrakty `v` się nie zmieniają.

## Podsumowanie

| # | Tier | Para jednostek | Dziura | Poprawka (skrót) |
| --- | --- | --- | --- | --- |
| M1 | medium | Budowa 12.3 (nawigacja adopcji) × Renew/reconnect (`RenewSession` po wybudzeniu, zerwanie CDP) | Odniesieniem jest `loaderId` dokumentu spoza aplikacji z tego samego odczytu drzewa. Renew albo zerwanie w czasie czekania kończy je bez `CdpLost`, a reconnect originu nie sprawdza, więc „ten sam `loaderId`” daje `PageSessionReady` na `edge://newtab/`, czyli dokładnie objaw 12.3, i bez `Failed`. „Bez reloadu po niej” można też odczytać jako blokadę reloadu z DW-56 na reconnekcie | Do pierwszego `hello` po nawigacji adopcji reconnect sprawdza origin tą samą funkcją i przy dokumencie spoza aplikacji wysyła jedną nawigację. „Bez reloadu po niej” wiąże tylko ścieżkę adopcji |
| M2 | medium | Budowa 12.3 × ścieżka Start (`AwaitProbeAsync`, `TryReuseAdopted`) i termin setupu adopcji | Nie wiadomo, czy nawigacja biegnie w zadaniu sondy, przed `MarkReady` i w terminie `cdpConnectTimeout`. Każdy z tych wyborów jest zgodny z tekstem. Wtedy OK na kafelku czeka do 30 s, albo wolna nawigacja daje `setupFailed` i `Failed`, albo Start bez gotowej sesji zabija adoptowany kiosk | Nawigacja biegnie jak pytanie: po `MarkReady`, poza zadaniem sondy, z jedynym terminem `cdpReconnectTimeout`. Start w tym czasie ponownie używa sesji |
| M3 | low (MVP) / medium (S12, plan C) | Funkcja dopasowania w Core × autor manifestu S12 i rozszerzenie planu C (`content_scripts.matches`) | „`*` to dowolny ciąg” to nie składnia wzorców Chromium, której używa spike rozszerzenia (`*://*.netflix.com/*`). Do tego `matches` znaczy „gdzie działa driver” (`DriverManifest`: „dla drivera”), a adopcja czyta je jako „gdzie aplikacja legalnie stoi”. Brakuje też warunku `startUrl` ∈ `matches` | Składnia wzorców Chromium, dopasowanie po składnikach URL-a, walidacja w `Parse`, `startUrl` musi pasować, `matches` obejmuje logowanie u dostawcy tożsamości |
| L1 | low | Budowa 12.3 × istniejąca ścieżka startu (`pageNavigateFailed` tylko jako ostrzeżenie) | „Błąd nawigacji” nie jest zdefiniowany: wyjątek CDP albo `errorText`. Zdanie „albo jej błąd daje `CdpLost`” czytane bez „Po reloadzie” przeczy regule „`hello` mimo błędu nie jest awarią” | Definicja błędu: oba kanały, wpis `pageNavigateFailed {trigger: adoption}`, czekanie do terminu, `hello` wygrywa |
| L2 | low | „Prevents” AD-10 i AD-14 „Gotowość sesji” × gałąź `frameTreeUnread` | Przy `frameTreeUnread` zostaje dawny błąd (reload `edge://newtab/`, `hello`, kafelek normalny). Wiersze 377 AD-10 i 519 AD-14 nadal mówią „przy adopcji po wyniku pytania” | Nazwać to ograniczenie i poprawić dwa wiersze o gotowości |
| L3 | low | Budowa 12.3 (`LogAdoptionProbed`) × plany odbioru i kontrole liczące `warn` oraz asercje `origin` | Kod loguje wynik spoza listy AD-7 jako `warn`. Format `origin` nie przesądza portu domyślnego, wielkości liter ani punycode | `info`, a `origin` w postaci przeglądarkowego `Origin` |

## M1: Renew albo zerwanie CDP w czasie czekania po nawigacji adopcji

**Jednostka A (wpis 12.3)** buduje regułę co do litery. Odczyt `Page.getFrameTree` daje URL i `loaderId` (L0, `edge://newtab/`). Odniesienie się zapisuje, bo poprawka mówi: „URL pochodzi z tego samego odczytu `Page.getFrameTree`, który daje odniesienie `loaderId`”, a „Adopcja” mówi: „zapisuje `loaderId` jako odniesienie”. Potem idzie jedna nawigacja na `startUrl` i czekanie z „Po reloadzie”.

**Jednostka B (reconnect i `RenewSession`, AD-10 „Dokument podmieniony”)** też działa co do litery. „Renew [...] kończą to czekanie bez `CdpLost`; o kolejnym zerwaniu i po Renew rozstrzyga następny reconnect.” Następny reconnect porównuje `loaderId`, a przy tym samym „nic więcej się nie dzieje. Dokument sprzed przerwy ma PageRuntime”. Nowe zdanie dodaje: „reconnect originu nie sprawdza”. W kodzie Renew jest możliwy zaraz po `MarkReady` (`RenewCore` wymaga tylko `Ready`, braku `Reconnecting` i kanału).

**Scenariusze, które tekst dopuszcza:**

1. Renew zdejmuje kanał między `MarkReady` a wysłaniem `Page.navigate`. Wysłanie pada, co jest „błędem nawigacji”, czekanie kończy `cdp.Closed` bez `CdpLost`, a reconnect czyta L0, równe odniesieniu, i daje `PageSessionReady`. Kafelek wygląda normalnie, a OK pokazuje stronę startową Edge. To objaw S30–S31, a gwarancja „`Failed` zostaje tylko na brak `hello` po nawigacji” przepada. Okno jest krótkie, ale deterministyczne w teście z fałszywym transportem, tak samo jak DW-137.
2. Nawigacja wysłana, a reconnect czyta drzewo przed jej commitem: L0, więc fałszywa gotowość. Dalej dobrze tylko wtedy, gdy nawigacja przeżyje zamknięcie gniazda CDP, które ją wysłało, i zatwierdzi się już po instalacji skryptu na nowej sesji. Tego nikt nie zmierzył. Nawigacja przerwana (`net::ERR_ABORTED`) albo zawieszona zostawia dokument spoza aplikacji z „gotową” sesją, a reconnect nie ma watchdoga `hello` („Bez watchdoga `hello` po samym reconnecie”).
3. Nawigacja zatwierdza się w luce CDP, więc dokument L1 nie ma skryptu. Reconnect widzi L1 ≠ L0, a reguła DW-56 każe zrobić jeden reload. Jednostka A może jednak zbudować „Najwyżej jedna nawigacja na adopcję i bez reloadu po niej” jako flagę sesji, którą sprawdza wspólne `ReloadReplacedDocumentAsync`, i ta lektura jest zgodna z tekstem, bo „po niej” jest czasowe, a nie zawężone do ścieżki adopcji. Wtedy reconnect pomija reload i wraca martwy pilot przy normalnym kafelku (DW-56).

**Dlaczego to dziura w tekście, a nie tylko DW-137:** DW-137 dotyczy okna między adopcją a odpowiedzią na pytanie (ok. 1–2 ms) dla dokumentu aplikacji. Tutaj odniesienie jest z założenia dokumentem bez PageRuntime, a okno obejmuje też czas sieci. Wpis 12.3 ma ocenić DW-137 („w tym DW-137, jeśli zmiana go dotyka”), więc AD musi powiedzieć, czy ścieżka spoza aplikacji go zamyka.

**Poprawka (AD-10, „Dokument spoza aplikacji”, w miejsce zdania „Tylko adopcja: [...] reconnect originu nie sprawdza”):**

> Reconnect originu nie sprawdza, z jednym wyjątkiem: do pierwszego przyjętego `hello` po nawigacji adopcji `loaderId` dokumentu spoza aplikacji nie dowodzi PageRuntime, więc reconnect po Renew albo zerwaniu przepuszcza swój odczyt `Page.getFrameTree` przez tę samą funkcję dopasowania i przy dokumencie spoza aplikacji wysyła jedną nawigację na `startUrl` zamiast `PageSessionReady`, a dalej działa „Po reloadzie”. Dokument aplikacji z innym `loaderId` dostaje reload z DW-56 jak przy każdym reconnekcie, bo „bez reloadu po niej” dotyczy tylko ścieżki adopcji.

Do tego w AD-1 (lista `Page.navigate`): „przy starcie, przy adopcji dokumentu spoza aplikacji i przy reconnekcie przed `hello` z tej nawigacji”. Dla dokumentu aplikacji DW-137 zostaje otwarty.

## M2: Gdzie biegnie nawigacja względem zadania sondy, `MarkReady` i terminu setupu

**Jednostka A (wpis 12.3)** ma trzy wybory zgodne z tekstem. Poprawka mówi tylko „sprawdzany przed pytaniem” i „Dalej działa punkt »Po reloadzie«”. Zdanie „Pytanie wstrzymuje tylko `PageSessionReady`: akcje, Home, reconnect i Stop na nie nie czekają” i „Zbudowane: [...] poza zadaniem sondy” dotyczą pytania, nie nawigacji.

- (a) Nawigacja w `AdoptCdpAsync`, w tym samym `try` co odczyt drzewa, więc pod tokenem `cdpConnectTimeout` (15 s, liczonym od łączenia). Odpowiedź `Page.navigate` przychodzi dopiero po commicie (komentarz w `BrowserHost.Cdp.cs`: „nie liczy się do terminu CDP”). Wolna sieć daje `OperationCanceledException`, potem `setupFailed`, `CdpLost` i `Failed` przed terminem `cdpReconnectTimeout` z AD-10. To dwa terminy dla jednej nawigacji.
- (b) Nawigacja w zadaniu sondy, z czekaniem na `hello`, albo `MarkReady` dopiero po `hello`. To naturalny sposób, żeby zamknąć M1, bo Renew przed gotowością daje `notReady`.
- (c) Nawigacja po `MarkReady`, w osobnym zadaniu, jak pytanie.

**Jednostka B (Start)** czeka na zadanie sondy (`StartCoreAsync`: `AwaitProbeAsync`) i ponownie używa sesji tylko wtedy, gdy jest `Ready` i ma kanał (`TryReuseAdopted`). W przeciwnym razie idzie zwykły start, który zdejmuje poprzednią sesję i ją zatrzymuje (`StopSessionAsync(previous)`).

**Skutki:** przy (b) OK na kafelku w pierwszych sekundach po restarcie czeka do `cdpReconnectTimeout` (30 s), czyli tyle, ile `StartingTimeout` (30 s), więc timeout `Starting` w Orchestratorze ściga się z `CdpLost`. Gdy sesja nie jest `Ready` po końcu sondy, Start zamyka adoptowany kiosk i uruchamia nowy, a to pierwszy punkt „Prevents” AD-10 („zabijanie żywej przeglądarki po restarcie”). Przy (c) OK w czasie nawigacji wynosi okno, które przez chwilę pokazuje `edge://newtab/` albo ładującą się stronę. Kryterium 1 wpisu 12.3 mówi „strona przeglądarki nie jest pokazana”, więc szybkie OK w odbiorze to oznaczy jako błąd, chyba że AD to nazwie.

**Poprawka (AD-10, „Dokument spoza aplikacji”, po zdaniu o „Po reloadzie”):**

> Nawigacja adopcji biegnie jak pytanie: po gotowości sesji i obserwacji kanału, poza zadaniem sondy, a jej odpowiedź nie liczy się do terminu setupu (`cdpConnectTimeout`), tylko do `cdpReconnectTimeout` od wysłania („Po reloadzie”). Start, akcje, Home, Renew i Stop na nią nie czekają. Start w tym czasie ponownie używa adoptowanej sesji, więc okno może na chwilę pokazać dokument spoza aplikacji albo ładującą się stronę serwisu, a to nie jest pokazanie strony przeglądarki w rozumieniu „Prevents”.

M1 i M2 trzeba dopisać razem: M2 wybiera wariant, w którym Renew w czasie nawigacji jest możliwy, a M1 mówi, co wtedy robi reconnect.

## M3: Semantyka i właściciel `matches`

**Jednostka A (funkcja w Core, poprawka)** przyjmuje, że „`*` to dowolny ciąg, schemat i host bez rozróżniania wielkości liter”. Tekst nie mówi, czy `*` przechodzi przez granice składników URL-a, ani jaki wzorzec jest poprawny. `DriverManifest.Parse` przyjmuje dziś każdy niepusty tekst.

**Jednostka B (autor manifestu nowego serwisu, AD-6: „Nowy serwis = katalog [...] Kod hosta się nie zmienia”, oraz plan C z AD-1)** ma w repo wzór w `spike/extension/manifest.json`: `"matches": ["*://*.netflix.com/*"]`, czyli wzorce dopasowania Chromium. `DriverManifest` opisuje `Matches` jako „dla drivera”.

**Gdzie się rozjeżdżają (każde zgodne z literą AD):**

- `https://*.example.com/*` według Chromium pasuje do samej domeny `https://example.com/`. Glob „dowolny ciąg” nie pasuje, więc adopcja nawiguje z poprawnej strony aplikacji i gubi stan. Z kolei glob na całym URL-u pasuje do `https://obcy.tld/x.example.com/`, więc obca strona idzie ścieżką pytania i reloadu, a wraca błąd 12.3.
- `*://` w Chromium to tylko `http` i `https`, a w globie także `edge`, `chrome-error` i inne schematy.
- Znaczenie: driver obsługuje tylko strony serwisu, a aplikacja legalnie stoi też na logowaniu u dostawcy tożsamości na innym originie (np. Prime Video loguje przez `amazon.com`). Wąskie `matches` sprawia, że każda adopcja przerywa trwające logowanie. Szerokie `matches` uruchomi w planie C skrypt drivera na stronie logowania.
- `startUrl` spoza `matches`, przez błąd autora albo przekierowanie startu, daje nawigację przy każdej adopcji zdrowej strony aplikacji, co zatrzymuje odtwarzanie po każdej awarii i aktualizacji (AD-17).

Dla Netflixa (`https://www.netflix.com/*`, bez `*` w hoście) żadna z tych różnic dziś nie występuje, stąd tier low dla MVP.

**Poprawka (AD-6, zdanie o `matches`):**

> Wzorce `matches` mają składnię wzorców dopasowania Chromium (`content_scripts.matches`, którą przejmie plan C): `<schemat>://<host>/<ścieżka>`, schemat `https` albo `http`, `*` w hoście tylko jako początkowe `*.` (pasuje też sama domena), a w ścieżce dowolny ciąg. Dopasowanie idzie po składnikach URL-a, więc `*` nie przechodzi z hosta do ścieżki. `DriverManifest.Parse` odrzuca inny wzorzec i `startUrl`, który nie pasuje do żadnego. `matches` obejmuje każdy origin, na którym aplikacja legalnie stoi, także logowanie u dostawcy tożsamości; które ekrany obsługuje driver, mówi `recognizeScreen`, nie `matches`.

## L1: Co jest „błędem nawigacji”

`Page.navigate` zgłasza porażkę na dwa sposoby: wyjątkiem CDP albo polem `errorText` w zwykłej odpowiedzi. Przy błędzie sieci zatwierdza się wtedy strona błędu przeglądarki, która według AD-10 wysyła `hello`. Ścieżka startu traktuje `errorText` tylko jako ostrzeżenie `pageNavigateFailed`. Zdanie poprawki „brak `hello` [...] albo jej błąd daje `CdpLost`” czytane osobno każe dać `CdpLost` na błąd. Czytane z „Po reloadzie” daje `CdpLost` dopiero na końcu terminu, a `hello` mimo błędu nie jest awarią. Dwie jednostki (12.3 i kontrola `tools/check-browserhost-adopt.ps1` rozszerzona o dokument spoza aplikacji) mogą przyjąć różne lektury.

**Poprawka:**

> Błąd nawigacji adopcji to wyjątek CDP albo niepuste `errorText` w odpowiedzi `Page.navigate`. Oba dają wpis `pageNavigateFailed {trigger: adoption}` i, jak błąd reloadu, `CdpLost` dopiero na końcu terminu, a `hello` strony błędu przeglądarki kończy czekanie gotowością („`hello` potwierdza most, nie treść”).

## L2: `frameTreeUnread` i zdania o gotowości

Przy `frameTreeUnread` dokument spoza aplikacji przechodzi dawną drogą: pytanie, `null`, reload `edge://newtab/`, `hello` z PageRuntime na stronie przeglądarki (reprodukcja 12.3: `pageScreen error root=true`), kafelek normalny. Nowy punkt „Prevents” („kafelek, który po adopcji prowadzi na stronę przeglądarki”) obiecuje więcej, niż reguła daje. Osobno: AD-10 („Gotowość sesji”, wiersz 377) i AD-14 („Gotowość sesji”, wiersz 519) nadal mówią, że przy adopcji `PageSessionReady` idzie „po wyniku pytania stroną”, a przy dokumencie spoza aplikacji pytania nie ma. Orchestrator tego nie rozróżnia, ale autor testów hosta albo kontroli może oczekiwać gotowości bez `hello`.

**Poprawka:**

> Przy `frameTreeUnread` dokument spoza aplikacji przechodzi dawną drogą (pytanie, `null`, reload), więc „Prevents” tego przypadku nie obejmuje: znane ograniczenie.

W wierszach 377 i 519 trzeba dopisać: „przy adopcji po wyniku pytania stroną albo, przy dokumencie spoza aplikacji, po `hello` z nawigacji”. Alternatywa, jeśli ograniczenie ma zniknąć: origin z URL-a w pierwszym `Page.frameNavigated` głównej ramki po reloadzie adopcji, z tym samym budżetem jednej nawigacji.

## L3: Kontrakt wpisu `adoptionProbed {foreign, navigate}`

`LogAdoptionProbed` daje `warn` każdemu wynikowi spoza listy AD-7 i `noRuntime`, więc `foreign` byłby ostrzeżeniem, choć to przewidziana naprawa. Plany odbioru liczą `warn` poza dozwolonymi (por. wpisy 6 i 7 epic-netflix-stabilization). Opis `origin` („schemat, host i port”) nie mówi, czy port domyślny się pisze ani jak zapisać wielkie litery i IDN, a kontrola może asertować inną postać niż host.

**Poprawka:**

> Wpis `adoptionProbed {foreign, navigate}` ma poziom `info`, a `origin` ma postać `Origin` przeglądarki: schemat i host małymi literami, host w punycode, port tylko niedomyślny.

## Pary sprawdzone, bez dziury

- **`pause` przed nawigacją:** przy dokumencie spoza aplikacji `PageSessionReady` przychodzi tylko z `hello`, a dokument spoza aplikacji załadowany w przerwie nie ma PageRuntime, więc `pause` go nie trafia. Jedyna droga to fałszywa gotowość z M1, a i wtedy `null` daje „kolejny krok od razu” (AD-14), bez szkody.
- **Stop albo „Uruchom ponownie” z AppMenu w czasie czekania:** „Po reloadzie” wymienia Stop jako koniec czekania bez `CdpLost`. `prepareClose` na dokumencie bez PageRuntime to nieudane dostarczenie, więc `StopApp` idzie od razu (story 7.19).
- **Druga nawigacja albo pętla:** w jednej adopcji najwyżej jedna, bez reloadu po niej, a reconnect originu nie sprawdza (po M1 najwyżej jedna na reconnect i tylko przed `hello`). Przekierowanie poza `matches` albo `chrome-error://` zostaje, a jego `hello` daje gotowość. Między adopcjami ogranicza to liczba restartów `--supervise`, a powtarzaną nawigację zdrowej strony usuwa warunek `startUrl` ∈ `matches` z M3.
- **`Page.frameNavigated` w czasie nawigacji a strażnik `lateNull`:** na ścieżce spoza aplikacji nie ma pytania, więc `DecideAdoptionNull` nie bierze udziału. Commit nawigacji na kanale po `MarkInstalled` przesuwa odniesienie (`NoteNavigated`), czyli dobrze.
- **Dwa liczniki „najwyżej jeden” w adopcji:** gałęzie są rozłączne w chwili decyzji (spoza aplikacji: bez pytania, aplikacja: bez nawigacji). Styk jest tylko przez reconnect (M1, punkt 3).
- **Dopasowanie w C# a strona:** strona dziś nie czyta `matches` (konfiguracja skryptu niesie `service`, a w `web/` nikt nie używa `matches`), więc konflikt jest tylko możliwy (M3).

## Uwaga spoza soczewki (low)

Zdanie „Tylko adopcja: przy reconnekcie hook LL działa, więc Home i Back nie docierają do przeglądarki” dotyczy klawiszy pilota (`VK_BROWSER_HOME`, `VK_BROWSER_BACK`). AD-6 każe PageRuntime przepuszczać klawisze z Alt, więc Alt+Home i Alt+Left z klawiatury, o ile hook LL ich nie połyka i kiosk Edge je obsługuje (niezmierzone), mogą przenieść kiosk na `edge://newtab/` albo `about:blank` przy działającym MediaStation. Tego przypadku nie naprawia żaden reconnect ani adopcja. Wystarczy jedno zdanie w „Przerwa MediaStation”, które nazywa ten przypadek znanym ograniczeniem.
