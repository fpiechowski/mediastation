---
title: 'Adversarial review: aktualizacja spine po epice 12 (AD-6, AD-7, AD-10, AD-13, AD-14, Consistency Conventions)'
target: ../architecture-mediastation.md
scope: 'Niezatwierdzony diff 2026-11-11 (HEAD be24b4a): AD-14 „Okno adopcji (`adoptionPending`)” z Lukami DW-190, DW-191, DW-192, DW-216; AD-14 „Wejście w `Failed`” (DW-175); AD-6/AD-7: cel `panel`, hak `onPause`, panel dźwięku i napisów, `focus.set(el, rows?, ring?)`, kursor bez zdarzeń niezaufanych; AD-13: hotfix bez zmiany kontraktów, `other`, cele OK smoke dla `unexpectedScreen`/`errorScreen`; Consistency Conventions „Zmiana AD w budowie” (A5).'
context: [src/MediaStation.Core/Contracts/AppCommands.cs, src/MediaStation.Core/Orchestrator/Orchestrator.Attach.cs, Orchestrator.Leave.cs, Orchestrator.Stop.cs, Orchestrator.Failures.cs, Orchestrator.Launch.cs, Orchestrator.Home.cs, src/MediaStation.App/Orchestrator/OrchestratorLoop.cs, src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs, BrowserHost.Probe.cs, BrowserHost.Launch.cs, src/MediaStation.Core/Smoke/SmokeFlow.cs, web/page/runtime/runtime.ts, focus.ts, idle-cursor.ts, raw-keys.ts, web/page/drivers/netflix/driver.ts, tools/check-smoke.ps1, tools/check-browserhost-restart.ps1, deferred-work.md DW-175 DW-176 DW-188 DW-189 DW-190 DW-191 DW-192 DW-207 DW-216, .agents/skills/fp-orchestrator/references/build-lead.md, architecture .memlog.md]
date: '2026-11-11'
lens: 'Przeciwnik: dwie jednostki o poziom niżej, każda zgodna z każdym AD co do litery, a mimo to niezgodne ze sobą (kształty danych, dwóch właścicieli, dwie ścieżki zmiany stanu)'
---

# Adversarial review: aktualizacja spine po epice 12

Maszyna: ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), HEAD `be24b4a`, diff niezatwierdzony. Recenzja tylko czyta: bez uruchamiania MediaStation, Edge, `tools/check-*` i bez konta Netflixa.

## Werdykt

**Przyjąć po domknięciu H1 i H2 w tekście AD-14 przed budową epic-deploy-resilience; medium domknąć przed epiką, która je trafia (kolumna „Kto trafi”).** 0 critical, 2 high, 7 medium, 11 low.

Opis kodu 12.12 jest wierny: flaga w `AppState`, cztery komendy z wymaganym polem, poziom hosta tylko z komendy, pętla po `reason`, `appFailed` przed `adoptionPending` (sprawdzone w `Orchestrator.Stop.cs`, `BrowserHost.Transport.cs`, `OrchestratorLoop.cs`). Dziury są w trzech miejscach. Po pierwsze „Luki” DW-190 i DW-191 zostawiają budowie kształt sygnału i semantykę terminu, a to są kontrakty między hostem i Orchestratorem, które budują dwa różne tickety tej samej epiki (H1, H2). Po drugie reguła A5 nie mówi, co robi budowa wykonująca kierunek już zapisany w AD, kiedy budowa się zatrzymuje i jak poprawka w gałęzi współżyje z sesją architektury na `master` (M2–M4). Po trzecie kilka nowych reguł wylicza przypadki zamiast nazwać regułę (cztery komendy, `other` tylko dla celów, źródło hotfixu), więc następna epika obejdzie je zgodnie z literą (M1, M6).

## Podsumowanie

| # | Tier | Para jednostek | Dziura | Kto trafi | Poprawka (skrót) |
| --- | --- | --- | --- | --- | --- |
| H1 | high | BrowserHost (sygnał DW-191) × `Orchestrator.OnAppWindowAttached` (i MoonlightHost) | Kształt sygnału „wybiera budowa”; „gotowość” znaczy w AD-10 `MarkReady`, a w AD-14 `PageSessionReady`; „flaga należy do sesji” obok „należy do Orchestratora”; Orchestrator ignoruje drugi `AppWindowAttached`, więc sygnał w faktach `TryReuseAdopted` przepada | epic-deploy-resilience, epic-moonlight-native | Wymagane `adopted: bool` w `AppWindowAttached`, flaga przy pierwszym stosowanym fakcie także w `Starting`, „gotowość” = `PageSessionReady`, porządek fakt sondy → `PageSessionReady` jako reguła hosta |
| H2 | high | Orchestrator (termin DW-190) × Orchestrator (flaga DW-191) i pętla | Termin tylko „przy `OnAdopt`”, a DW-191 ustawia flagę bez `OnAdopt`; „wzorem `windowResultTimeout`” to termin restartowany każdą komendą; brak anulowania i reguły dla spóźnionego upływu | epic-deploy-resilience | Termin przy każdym ustawieniu flagi, stały, anulowany każdym zdjęciem, upływ przy zdjętej fladze bez skutku, nazwa i wartość w AD |
| M1 | medium | `SendPageOsk` epic-osk (i `TextSink`) × host i AD-14 „Komendy” | Reguła wylicza cztery komendy; AD-9 każe wysłać `osk{active:true}` właśnie przy `PageSessionReady`; `Input.insertText` omija Orchestrator | epic-osk | Reguła dla każdego `SendPage*` z testem kontraktu, osobne zdanie o `TextSink` |
| M2 | medium | Budowa DW-192 × reguła A5 i AD-7 „Back” | Kierunek DW-192 odwraca „decyzja wynika **tylko** z `backResult` albo z timeoutu”, a A5 kieruje odwrócenie do architektury; przykład A5 „DW-175” wskazuje rzecz już rozstrzygniętą | epic-deploy-resilience | Poprawić zdanie AD-7 teraz; w A5: wykonanie zapisanego kierunku to poprawka budowy |
| M3 | medium | Budowa, która trafia w „przez architekturę” × Build lead | A5 mówi „budowa zapisuje DW i AD nie zmienia”, nie mówi, czy kod buduje dalej (sprzeczny z AD), czy kończy `blocked` | każda | Kod łamiący AD → `blocked`; AD tylko niepełne → DW bez blokady |
| M4 | medium | Poprawka AD w gałęzi ticketu × sesja architektury na `master` | Obie edytują `architecture-mediastation.md` i `.memlog.md`; konflikt scalenia to u Build leada `merge --abort` i re-drive całej budowy | każda epika z poprawką A5 | Zakaz równoległej edycji tego samego AD, `merge=union` dla `.memlog.md`, konflikt tylko w dokumentach bez re-drive'u |
| M5 | medium | Pętla (DW-175) × epic-moonlight-native (zwykłe wyjście Moonlighta/Plexa) | „`warn` przy każdej przyczynie”, a założenie, że wyjście z UI aplikacji to decyzja stanu, jest tylko w `.memlog.md` | epic-moonlight-native | Zapisać w AD-14 i AD-10: zwykłe wyjście nie prowadzi do `Failed`, decyzja przez architekturę |
| M6 | medium | Autor hotfixu (bundle z `master`) × zainstalowany Core | „Muszą być znane zainstalowanemu Core” bez mechanizmu; bundle to jeden plik z PageRuntime, więc „hotfix drivera” podmienia też runtime | epic-deploy-resilience (Done when 3) | Hotfix z tagu zainstalowanej wersji, porównanie zamkniętych list z kontraktami paczki |
| M7 | medium | Budowa DW-191 („flaga należy do sesji”) × reconnect/Renew z reloadem DW-56 | Ten sam stan hosta (czekanie na `hello` po reloadzie) daje `info` po adopcji i `warn` po reconnekcie; zasada „sesji, nie drogi wejścia” zaprasza do rozszerzenia okna | epic-deploy-resilience | Nazwać zakres okna wprost |
| L1–L11 | low | różne | sekcja „Low” | | |

## H1: Sygnał DW-191 — kształt, „gotowość” i właściciel

**Jednostka A: BrowserHost, ticket DW-191 w epic-deploy-resilience.** Czyta AD-14, „Luki”: „flaga należy do sesji, a nie do drogi wejścia. Start, który przejmuje sesję adopcji przed jej gotowością (`startReusedAdopted`), też ustawia flagę. Sygnał daje host w fakcie startu, bo Orchestrator nie widzi sesji (AD-4); kształt sygnału wybiera budowa.” Fakty startu na ścieżce `startReusedAdopted` to w kodzie drugi `AppWindowAttached` i `CommandCompleted` (`BrowserHost.Probe.cs`, `TryReuseAdopted`). Budowa dokłada pole do jednego z nich.

**Jednostka B: `Orchestrator.OnAppWindowAttached`.** Stosuje pierwszy `AppWindowAttached`, a każdy późniejszy poza `Starting` ignoruje (`Orchestrator.Attach.cs`: `if (app.State != AppLifecycleState.Starting) return OrchestratorResult.None;`; komentarz `TryReuseAdopted`: „Orchestrator stosuje pierwszy z dwóch `AppWindowAttached` i ignoruje drugi”). Pierwszy fakt na ścieżce DW-191 to fakt sondy (`ProbeCoreAsync`, przed `AdoptCdpAsync`), obsłużony w `Starting` jako okno startu. Sygnał w drugim fakcie albo w `CommandCompleted` (który tylko zdejmuje korelację startu) nic nie zmienia. Obie jednostki są zgodne z literą, a flaga dalej nie powstaje.

**Druga para w tym samym zdaniu: „gotowość”.** AD-10, „Dokument spoza aplikacji”, „Gdzie biegnie”: „po gotowości sesji (`MarkReady`) [...] Start w tym czasie ponownie używa adoptowanej sesji”. `TryReuseAdopted` wymaga `Ready: true`, czyli `MarkReady`. Budowa, która bierze „gotowość” z AD-10, czyta warunek DW-191 („przed jej gotowością (`startReusedAdopted`)”) jako niemożliwy: przejęcie zawsze następuje po `MarkReady`, więc sygnału nie wysyła wcale. Budowa, która bierze „gotowość” z AD-14 (`PageSessionReady`), wysyła go zawsze, gdy pytanie adopcji jeszcze trwa.

**Trzecia para: dwóch właścicieli.** AD-14 „Stan”: „flaga `AdoptionPending` aplikacji należy do Orchestratora (AD-3)”, „Host”: „Poziom host bierze tylko z komendy (AD-4)”. DW-191: „flaga należy do sesji”. Budowa, która przyjmie drugie zdanie, trzyma flagę w `BrowserHost.Session` (`Adopted && !helloSeen`) i liczy z niej poziom sama, co da dwa źródła poziomu dla tej samej komendy (pole komendy i stan sesji), a przy rozjeździe (`OnStop` zdjęło flagę, sesja jeszcze bez `hello`) dwa różne poziomy dla jednego `pagePrepareCloseDropped`.

**Czwarta para, ukryta: porządek.** Dziś fakt sondy idzie przed instalacją CDP, więc w kolejce FIFO wyprzedza każdy `PageSessionReady` tej sesji (`ProbeCoreAsync`: `_post(new AppWindowAttached(...))`, potem `AdoptCdpAsync`). Spine tego nie mówi. Budowa DW-191, która przesunie fakt okna za `MarkReady`, żeby dołożyć do niego sygnał, odwraca porządek: `PageSessionReady` przyjdzie w `NotRunning` (bez skutku), a `OnAdopt` ustawi flagę po gotowości, na zawsze (albo do terminu H2). Każde późniejsze zgubienie strony idzie wtedy na `info`, czyli dokładnie skutek, którego „Granica” zabrania.

**Tier:** high. Kontrakt hosta i Orchestratora zostaje do wyboru dwóm budowom (host i Core to zwykle osobne kroki planu albo osobne tickety), a trzy z czterech odczytów zostawiają DW-191 niezałatane albo psują „Granicę”. MoonlightHost (epic-moonlight-native) też wysyła `AppWindowAttached` z sondy (AD-10, „albo żyje proces Moonlighta”), więc kształt ustala też jego kontrakt.

**Poprawione brzmienie (AD-14, „Luki”, zamiast punktu DW-191):**

> **Start w trakcie sondy (DW-191):** flaga opisuje sesję (adoptowana, bez `PageSessionReady`), a nie drogę wejścia, ale jej właścicielem zostaje Orchestrator (AD-3), a host nie liczy z niej poziomu (AD-4). Sygnałem jest wymagane pole `adopted: bool` w `AppWindowAttached` (AD-16): `true` w każdym fakcie ścieżki sondy (`ProbeExisting`, także powtórzonym przez `TryReuseAdopted`), `false` po starcie procesu; MoonlightHost i NativeAppHost ustawiają je tak samo. Orchestrator ustawia flagę dla `web` przy pierwszym stosowanym fakcie z `adopted: true`, w `NotRunning` (`OnAdopt`) i w `Starting` (okno startu, także z kompensacją), a drugi fakt ignoruje jak dotąd. „Gotowość” w tym punkcie to `PageSessionReady`, nie `MarkReady` (AD-10). Fakt sondy host wysyła przed instalacją CDP, więc wyprzedza każdy `PageSessionReady` tej sesji; ten porządek jest regułą hosta pilnowaną testem.

Do tego w AD-10, „Gdzie biegnie”: „po gotowości sesji (`MarkReady`)” → „po instalacji sesji (`MarkReady`)”, żeby słowo „gotowość” zostało tylko dla `PageSessionReady`.

## H2: Termin okna DW-190 — kiedy rusza, czy się przesuwa, co go kasuje

**Jednostka A: Orchestrator, ticket DW-190.** AD-14, „Luki”: „Orchestrator planuje przy `OnAdopt` termin (`TimerElapsed`), wzorem `windowResultTimeout` z DW-49 (AD-15), nie krótszy niż `cdpConnectTimeout` + `cdpReconnectTimeout`. Jego upływ zdejmuje flagę z wpisem na `warn`”. Termin powstaje w `OnAdopt` i nigdzie indziej.

**Jednostka B: Orchestrator, ticket DW-191.** Ustawia flagę w `Starting`, bez `OnAdopt` (H1). Zgodnie z literą obu punktów flaga z DW-191 nie ma terminu, więc wraca dokładnie dziura DW-190: adopcja, której pytanie albo czekanie na `hello` kończy się błędem programu bez `PageSessionReady` i bez `CdpLost`, trzyma `info` do końca instancji.

**Druga para: „wzorem `windowResultTimeout`”.** AD-15 opisuje ten wzór tak: „nowa komenda okienna go restartuje, a brak czekającej oceny anuluje”. Budowa, która bierze wzór dosłownie, restartuje termin okna przy każdej komendzie strony (`SendPage*` w oknie), więc użytkownik, który naciska klawisze, nigdy nie kończy okna. Druga budowa robi termin stały od `OnAdopt`. Obie zgodne z tekstem.

**Trzecia para: spóźniony upływ.** Tekst nie mówi, że `PageSessionReady`, decyzja o stopie i `EnterFailed` anulują termin. Budowa bez `CancelTimer` daje po każdej zdrowej adopcji, 40 s później (domyślnie 10 + 30 s), `warn` „host nie zgłosił gotowości”, choć zgłosił. AD-14 „Prevents” wymienia „timery bez właściciela”, a reguła o upływie przy zdjętej fladze milczy. Do tego „Wartość i nazwę wpisu wybiera budowa” (DW-190), więc kontrole i plan odbioru nie mogą się odnieść do wpisu, zanim budowa skończy.

**Czwarta uwaga: dolna granica.** Najdłuższa zwykła ścieżka hosta do werdyktu to połączenie (`cdpConnectTimeout`), reload albo nawigacja z czekaniem na `hello` (`cdpReconnectTimeout`), a zerwanie w tym czekaniu „kończy to czekanie bez `CdpLost`; [...] rozstrzyga następny reconnect” (AD-10, „Po reloadzie”), czyli kolejny `cdpReconnectTimeout`. Termin równy dolnej granicy daje fałszywy `warn` na ścieżce z jednym reconnectem w oknie.

**Tier:** high. Dwie luki tej samej epiki, dwie budowy, a złożenie zgodne z literą odtwarza skutek, który DW-190 ma usunąć (późniejsza prawdziwa utrata strony bez `warn`).

**Poprawione brzmienie (AD-14, „Luki”, punkt DW-190):**

> **Termin okna (DW-190):** każde ustawienie flagi (`OnAdopt`, sygnał DW-191) planuje jeden termin `TimerElapsed` od tej chwili. Termin jest stały: komendy w oknie go nie przesuwają (inaczej niż `windowResultTimeout`, AD-15). Każde zdjęcie flagi (`PageSessionReady`, decyzja o stopie, `EnterFailed`) wysyła `CancelTimer`, a upływ przy fladze już zdjętej nic nie daje. Wartość: `cdpConnectTimeout` + 2 × `cdpReconnectTimeout` (jeden reconnect w czasie czekania na `hello` po reloadzie albo nawigacji). Upływ zdejmuje flagę z wpisem pętli `adoptionWindowExpired {appId}` na `warn`.

## M1: Piąta komenda strony bez pola

**Jednostka A: epic-osk, `SendPageOsk`.** AD-9: „Bez Commandu `SendPageOsk` [...] epic-osk musi wysłać `osk{active:true}` jeszcze raz przy `PageSessionReady`, dopóki OSK jest otwarta.” AD-14, „Komendy”: „`SendPageAction`, `SendPageBack`, `SendPagePause` i `SendPagePrepareClose` mają wymagane pole `adoptionPending`”. `SendPageOsk` nie jest na liście, więc budowa epic-osk zgodnie z literą tworzy rekord bez pola, a host loguje jego odrzucenie jak chce (dziś każdy inny wynik niż `handled` to `warn`). Druga budowa doda pole „dla spójności” i własną regułę hosta. Komenda idzie dokładnie na granicy okna (przy `PageSessionReady`), a `textFocus` może przyjść bindingiem z adoptowanego dokumentu przed wynikiem pytania (AD-7: bufor do pojawienia się bindingu), więc OSK otwarta w oknie nie jest wykluczona.

**Jednostka B: `TextSink` `web(appId)`.** AD-9: „OSK wysyła znaki bezpośrednio do `TextSink` [...] To jedyny kanał, który omija kolejkę Orchestratora”. `Input.insertText` w oknie nie może nieść flagi, bo nie przechodzi przez Orchestrator, a host „bierze poziom tylko z komendy”. Tekst AD-14 nie mówi, że to `warn` z założenia.

**Tier:** medium. Pole jest wymagane tylko dla wymienionych rekordów; nic w kontrakcie nie pilnuje następnego `SendPage*`.

**Poprawione brzmienie (AD-14, „Komendy”):**

> **Komendy:** każda komenda Orchestratora, którą host dostarcza stronie transportem AD-7 (`SendPage*`: dziś `SendPageAction`, `SendPageBack`, `SendPagePause`, `SendPagePrepareClose`, a w epic-osk `SendPageOsk`), ma wymagane pole `adoptionPending` (schemat AD-16, w C# bez wartości domyślnej), a host loguje jej nieudane dostarczenie według punktu „Host”. Test kontraktu w Core sprawdza to pole w każdym rekordzie `SendPage*` z `MessageTypes.All`. [...] `TextSink` (`Input.insertText`, AD-9) omija Orchestrator, więc jego odrzucenie w oknie zostaje `warn`.

## M2: A5 a kierunki już zapisane w AD (DW-192, DW-175)

**Jednostka A: budowa DW-192.** AD-7, „Back”, „Kierunek”: „nieudane dostarczenie da Event `PageBackDropped(appId, cmdId, reason)`, jak `pause`, a Orchestrator z czekającym `cmdId` od razu `CancelTimer` i sekwencję Home”. Ta sama AD-7, kilka wierszy wyżej, bez zmiany w diffie: „Back w aplikacji webowej: decyzja wynika **tylko** z `backResult` albo z timeoutu 500 ms”, a w „Back”: „Wyjątek drivera daje wynik `error` bez `backResult`, a wyjście daje termin.”

**Jednostka B: ta sama budowa czytająca A5.** „Przez architekturę [...] idzie: zmiana, która odwraca albo usuwa regułę AD [...]; sprzeczność z innym AD”. Wykonanie kierunku DW-192 odwraca zdanie „tylko z `backResult` albo z timeoutu”, więc budowa zgodna z A5 zapisuje DW z `owner: architecture` i nie buduje (albo buduje i zostawia sprzeczny tekst). Inna budowa uzna, że „Kierunek” to już decyzja architektury, i poprawi AD sama. To samo dla DW-175: przykład A5 „(np. poziom logu awarii, DW-175)” wskazuje rzecz, którą ten diff rozstrzygnął, więc budowa „Wejścia w `Failed`” może odczytać, że każda jej poprawka tego AD (usunięcie „Do tej budowy wpis jest `info`”) wraca do Winstona.

**Tier:** medium. Koszt to sesja Winstona bez potrzeby albo `blocked` w środku epiki, a przy złym odczycie sprzeczny tekst AD-7 po scaleniu.

**Poprawione brzmienie:**

- AD-7: „Back w aplikacji webowej: decyzja wynika tylko z `backResult`, z terminu 500 ms albo, po budowie DW-192, z `PageBackDropped`.” oraz w „Back”: „Wyjątek drivera daje wynik `error` bez `backResult`; do budowy DW-192 wyjście daje termin, po niej `PageBackDropped {reason: error}`.”
- A5, pierwszy punkt, dopisek: „Budowa, która wykonuje kierunek zapisany w AD (`Kierunek`, `Luki`, „do zbudowania”), poprawia AD sama, także gdy kierunek zastępuje dawną regułę: usuwa znacznik „do zbudowania” i zdania „Do tej budowy…”, bo decyzję podjęła już architektura.”
- A5, przykład: „(np. poziom logu awarii przed decyzją DW-175 z 2026-11-11)”.

## M3: „Przez architekturę” — budować dalej czy stanąć?

**Jednostka A: budowa X.** A5: „Przez architekturę (osobna sesja Winstona; budowa zapisuje DW z `owner: architecture` i AD nie zmienia)”. Budowa zapisuje DW i buduje kod, którego wymaga ticket, także gdy ten kod łamie AD (precedens 12.9: kod `panel` i `onPause` bez AD, DW-176).

**Jednostka B: budowa Y.** Ten sam tekst czyta jako „nie wolno budować wbrew AD” i kończy `blocked` (precedens 12.10 przy DW-175: „niepodjęte”). Build lead dostaje raz kod sprzeczny z AD na `master`, raz blokadę; przegląd ticketu, który „czyta poprawkę AD jak kod”, w pierwszym przypadku zgłasza niezgodność z AD jako błąd.

**Tier:** medium.

**Poprawione brzmienie (A5, drugi punkt, dopisek):** „Budowa, której kod musiałby złamać AD, kończy `blocked` z pytaniem pod `Open` i kodu nie scala (Build lead deleguje Winstona, `fp-orchestrator`). Budowa, której kod AD nie łamie, a AD tylko go nie opisuje, zapisuje DW z `owner: architecture` i kończy bez blokady.”

## M4: Poprawka AD w gałęzi a sesja architektury na `master`

**Jednostka A: budowa ticketu.** A5: „Poprawka idzie w gałęzi ticketu i w tym samym commicie co kod [...], a do `.memlog.md` trafia wpis `event`”.

**Jednostka B: sesja architektury (Winston) albo zamknięcie epiki (Sofia) na `master`.** AGENTS.md: „Planning and document sessions may run beside them.” Ta sama sesja, co ta recenzja, edytuje AD-14 i `.memlog.md` w głównym checkoutcie. `.memlog.md` jest dopisywany na końcu przez obie strony, a `.gitattributes` nie istnieje, więc scalenie gałęzi z wpisem `event` po wpisach Winstona to konflikt tekstowy. Build lead: „A merge conflict: `git merge --abort`, and re-drive from the new `master`”, czyli pełna ponowna budowa ticketu z powodu dwóch wierszy dokumentu. Przy tym samym akapicie AD (np. punkt „Luki”, który budowa DW-192 skraca, a Winston rozszerza o DW-190) konflikt jest też semantyczny.

**Tier:** medium. Koszt to re-drive (godziny i, przy live checkach, dodatkowy przebieg na prawdziwym koncie), a nie zły produkt.

**Poprawione brzmienie (A5, trzeci punkt, nowy):** „Sesja architektury w trakcie budowy epiki nie edytuje AD, które otwarta gałąź tej epiki już poprawiła; Build lead podaje te AD w briefie. `.memlog.md` scala się przez `merge=union` (`.gitattributes`). Konflikt scalenia wyłącznie w plikach `architecture-*/` to nie powód re-drive'u: budowa robi rebase poprawki na nowy `master` i przegląd czyta ją ponownie.” Zmiana `fp-orchestrator` (reguła konfliktu) i `.gitattributes` to pozycja pod `Open` handoffu, bo spine ich nie zmienia.

## M5: „`warn` przy każdej przyczynie” a zwykłe wyjście Moonlighta i Plexa

**Jednostka A: pętla, budowa DW-175 (epic-deploy-resilience).** AD-14, „Wejście w `Failed`”: „wpis pętli `appStateChanged` z `to: failed` jest `warn` przy każdej przyczynie (`cause`)”, „Zamknięcie Edge przez użytkownika w kiosku też kończy się `ProcessExited` i `Failed`, więc też daje `warn`”.

**Jednostka B: epic-moonlight-native.** Użytkownik kończy stream w UI Moonlighta albo zamyka Plexa: `ProcessExited` w `Foreground`, więc według AD-10 („Do `Failed` prowadzą [...] zakończenie procesu”) `Failed` i `warn` w każdym zwykłym wieczorze. Budowa tej epiki ma dwa odczyty zgodne z literą: wyjątek poziomu dla `moonlight` i `native` w pętli (przeczy „przy każdej przyczynie”) albo nowe przejście `ProcessExited` → `NotRunning` (odwraca regułę AD-10, więc według A5 idzie przez architekturę). Założenie, które to rozstrzyga („aplikacja, którą użytkownik zamyka z jej własnego UI (np. Moonlight), to decyzja AD-10 o stanie w epic-moonlight-native, nie wyjątek poziomu”), jest tylko w `.memlog.md`, którego budowy nie czytają. Kolejność epik nie jest ustalona (`after: []` w obu), więc obie budowy mogą przyjść w dowolnej kolejności.

**Tier:** medium.

**Poprawione brzmienie (AD-14, „Wejście w `Failed`”, dopisek):** „Zwykłe wyjście, które nie jest awarią (np. użytkownik kończy Moonlight albo Plex w ich UI), nie prowadzi do `Failed` i nie dostaje wyjątku poziomu w pętli: jego stan (np. `NotRunning` z nową przyczyną) wybiera epic-moonlight-native przez architekturę (AD-10). Do tej decyzji takie wyjście daje `Failed` i `warn`.”

## M6: Hotfix z `master` a zainstalowany Core

**Jednostka A: autor hotfixu (epic-deploy-resilience, Done when 3).** AD-13: „Hotfix = podmiana pliku w `page/` bieżącej wersji [...] poprawka musi trafić też do repo”. Naturalne źródło pliku to build z `master`. AD-6: „Do strony trafia jeden plik IIFE [...]: wspólny PageRuntime [...] + jeden ServiceDriver”, więc „hotfix drivera” podmienia też PageRuntime (`page\runtime.js`).

**Jednostka B: zainstalowany Core wersji N−1.** AD-13: „komunikaty, pola i wartości zamkniętych list, które wysyła strona, muszą być znane zainstalowanemu Core, bo inaczej host je odrzuca”. Bundle z `master` niesie wszystko, co weszło od wydania N−1: cel `panel`, a przy wydaniu sprzed 12.1 cały komunikat `actionResult`. Każde OK daje wtedy `pageMessageRejected` na `warn`, choć autor dotrzymał reguły „nowy cel jako `other`” dla swojej jednej poprawki. Reguła nie ma sprawdzenia: `hello` niesie `driverVersion`, ale Core go z niczym nie porównuje.

**Tier:** medium.

**Poprawione brzmienie (AD-13, „Hotfix drivera”, dopisek):** „Hotfix buduje się z tagu zainstalowanej wersji (`v<semver>`) z jedną poprawką, nigdy z `master`, bo bundle niesie też PageRuntime. Narzędzie hotfixu porównuje zamknięte listy, które wysyła bundle, ze schematami kontraktów z paczki zainstalowanej wersji i odmawia przy różnicy.”

## M7: Zakres okna — adopcja czy każde czekanie na `hello`

**Jednostka A: host przy adopcji.** AD-10, „Wynik”: `null` daje reload, „a dalej działa punkt „Po reloadzie””. AD-14: „Okno obejmuje więc każdą adopcję `web` do gotowości: pytanie stroną, reload po `null` i nawigację”. W tym oknie `noRuntime` to `info`.

**Jednostka B: host przy reconnekcie i `RenewSession` (wybudzenie).** AD-10, „Inny `loaderId`: jeden `Page.reload` [...] Po reloadzie: BrowserHost czeka na `hello` najwyżej `cdpReconnectTimeout`”. Ten sam stan hosta i ten sam mechanizm, ale flagi nie ma, więc Home zaraz po wybudzeniu daje `warn pagePauseDropped {noRuntime}`. Budowa DW-191, która bierze dosłownie „flaga należy do sesji, a nie do drogi wejścia”, ma podstawę, żeby objąć oknem także ten przypadek (fakt hosta „czekam na `hello`”), a druga budowa zostawi go jak jest. Obie zgodne z tekstem, a plan odbioru nie wie, który `warn` po wybudzeniu jest dozwolony.

**Tier:** medium.

**Poprawione brzmienie (AD-14, „Okno adopcji”, „Stan”, dopisek):** „Okno to tylko adopcja i start, który przejmuje jej sesję (DW-191). Czekanie na `hello` po reloadzie DW-56 przy reconnekcie i po `RenewSession` zostaje poza oknem i daje `warn`, bo dokument podmieniony w przerwie CDP jest anomalią z własnym śladem (`pageReloaded`).” Jeśli architektura woli szerszy zakres, to zamiast tego: host zgłasza Event `PageSessionPending(appId)` przy każdym reloadzie i nawigacji bez `hello`, Orchestrator ustawia flagę z tego faktu, a `PageSessionReady` ją zdejmuje (jedna reguła dla adopcji, DW-191 i reconnectu).

## Low

- **L1. Czas teraźniejszy niezbudowanego DW-175.** AD-10: „Każde wejście w `Failed` ma w logu `warn`”; AD-14, „Ślad” `closeResolved`: „awaria ma już własny wpis: `appStateChanged` do `failed` na `warn`”. Ten sam AD-14: „Do tej budowy wpis jest `info`, a nagła śmierć procesu nie ma żadnego `warn`.” Kontrola pisana w innej epice przed epic-deploy-resilience, która sprawdza `warn` przy `Failed` na podstawie AD-10, jest czerwona na dzisiejszym kodzie. Poprawka: w obu zdaniach „(po budowie DW-175, epic-deploy-resilience)”.
- **L2. Spóźniony `PageBackDropped`.** Kierunek DW-192 mówi tylko o „czekającym `cmdId`”. `sendFailed` może przyjść po terminie 500 ms albo po Home w czekaniu. Jedna budowa da `backResolved {dropped}` na `warn` (drugi wpis po `backTimeout`), druga `staleAnswer`. Poprawka: „`PageBackDropped` bez czekającego `cmdId` to `backResolved {outcome: staleAnswer, reason}` na `info`, bez komend, jak `PageBackAnswered`.”
- **L3. `handled:true` bez zmiany `screen`.** AD-6: „`watch` z otwartym panelem [...] zamyka panel i daje `true` bez `history.back()`”, a ekran zostaje `watch`. AD-13 (smoke): „Po `true` ekran musi się zmienić i ustać 1 s, najwyżej 5 s (`backDidNotLeave`)”. Smoke nie otwiera panelu (tylko OK), więc dziś to uśpione, ale następna kontrola Back na `watch` zbuduje jeden z dwóch niezgodnych niezmienników. Poprawka w AD-7: „`handled:true` nie znaczy zmiany `screen` (panel na `watch`); `backDidNotLeave` smoke zakłada brak panelu.”
- **L4. Polityka wyjątków haków.** AD-6 `onPause`: wyjątek do konsoli jako `[MediaStation] onPause: <name>`; AD-7 `action`: „Tylko usługa bez drivera loguje na stronie [...], więc Netflix nie zostawia tego wiersza”; `onTick` połyka, `onAction` i `onBack` rzucają (`error`). Następny hak (np. w epic-osk) ma trzy precedensy. Do tego „`pauseResult` wychodzi zawsze” (AD-6) obok „Wyjątek `<video>` daje `error` bez odpowiedzi” (AD-7, tabela). Poprawka: jedno zdanie o wyjątkach haków w AD-6 (który hak rzuca, który połyka, czy Netflix może mieć wiersz `[MediaStation]`) i w `onPause` „wyjątek drivera nie odbiera odpowiedzi” zamiast „wychodzi zawsze”.
- **L5. Wariant ringu nie jest trwały.** `set(el, rows?, ring?)` ma wariant, `move` i `recover` go nie mają i rysują `outset` (`focus.ts`: `place` woła `set(element)`). AD-6: „Ring chodzi po kolumnach w wariancie `inset`.” Drugi autor drivera użyje `move` na rzędach panelu i dostanie przycięty ring, a przerysowany panel po `recover` też. Poprawka: „Wariant należy do wywołania `set`; `move` i `recover` rysują `outset`, więc driver, który chce `inset`, stawia ring sam przez `set`.”
- **L6. Niezaufane zdarzenia klawiatury.** AD-6: kursor liczy „tylko zdarzenia zaufane”, panel: „driver mówi wyłącznie niezaufanymi zdarzeniami DOM”, a połykanie klawiszy w capture nie patrzy na `isTrusted` (`raw-keys.ts`). Driver, który zamknie dialog niezaufanym `keydown Escape`, zostanie połknięty przez własny runtime. Poprawka: „Driver nie wysyła niezaufanych zdarzeń klawiatury: runtime je połyka jak zaufane; zdarzenia myszy i wskaźnika przechodzą.”
- **L7. Dwa kształty wpisu po DW-216.** „wpis hosta pod flagą niesie prawdziwy wynik dostarczenia w polu `result`”. Bez flagi wynik jest w `reason`. Kontrole z dozwolonym `reason` (np. `check-netflix-pause.ps1`, `pagePrepareCloseDropped {sendFailed}`) muszą znać oba kształty, a druga budowa doda `result` zawsze. Poprawka: „Każdy wpis `*Dropped` ma `result`; `reason` to `adoptionPending` pod flagą, a bez niej równe `result`.”
- **L8. Dwie klasyfikacje wyników dostarczenia.** AD-10, „Wynik”: „Błąd CDP, `exceptionDetails`, wartość spoza listy i brak kanału nie są dowodem” (jedna grupa). AD-14, „Host”: `noChannel` to „brak strony”, a `exception` i `unexpected` to „odpowiedź żywej strony”. Budowa DW-216 może rozszerzyć „brak strony” o `exception` z odwołaniem do AD-10. Poprawka: jedna tabela wyników w AD-7 z kolumnami „dowód braku PageRuntime (reload)”, „brak strony (okno: `info`)”, „odpowiedź strony (`warn`)”.
- **L9. `other` tylko dla celów.** AD-13 każe hotfixowi znać wszystkie zamknięte listy, a zastępczą wartość podaje tylko dla `PageActionTarget`. Dla nowego ekranu Netflixa jeden autor zwróci `null` (po 10 s `error`, Back na Home), drugi najbliższą nazwę (`browse`, inne `root`). Poprawka: „`screen`: `null` i fallback 10 s; `playback`: `null` z `playbackInfo`.”
- **L10. Wyjście z `Failed` a timeout `Stopping`.** „Wyjście z `Failed` przez AppMenu nie daje `warn`” obok „Timeout `Stopping` w czekaniu to `Failed`” i „każde wejście w `Failed` [...] `warn`”. Zamknięcie z `Failed`, którego stop nie kończy się w terminie, wchodzi w `Failed` ponownie. Poprawka: „[...] nie daje `warn`, o ile stop się kończy; timeout `Stopping` to nowe wejście w `Failed` z `warn`.”
- **L11. Lista kontroli do przeglądu przy DW-175.** Dozwolone `warn` są w ok. 17 skryptach `tools/check-*`, różnie (po `msg`, czasem po `data`), a AD podaje „np. `check-browserhost-restart.ps1`, krok P7”. Kontrole innych epik pisane przed DW-175 (np. Moonlight) dostaną ten `warn` bez wpisu. Poprawka: „Budowa DW-175 przegląda każdą kontrolę, której scenariusz kończy się `Failed`, i dopuszcza `appStateChanged` tylko z `to: failed`; kontrola pisana później robi to sama.”

## Sprawdzone, bez dziury

- `appFailed` ma pierwszeństwo i wyklucza `adoptionPending` w obu jednostkach (`Orchestrator.Stop.cs`: `!appFailed && app.AdoptionPending`; host sprawdza `AppFailed` przed flagą), a `EnterFailed` i tak zdejmuje flagę.
- Na dzisiejszej ścieżce sondy fakt okna wyprzedza `PageSessionReady` w kolejce (H1 dotyczy tylko zmiany tego porządku).
- „Schemat AD-16” dla komend jest prawdziwy: `SendPage*` są w `MessageTypes.All`, więc mają eksportowane schematy (`web/contracts/schema/send-page-*.schema.json`).
- Cele OK smoke dla `unexpectedScreen` i `errorScreen` (AD-13) zgadzają się z `SmokeFlow` (bez OK na `search` i `error`) i z `Get-LastScreenTargets -PreviousVisit` w `check-smoke.ps1`.
- `onPause` przed `pause.pause()` z odpowiedzią także po wyjątku drivera zgadza się z `runtime.ts`; kursor ignoruje `isTrusted: false` (`idle-cursor.ts`).
- `SmokeFlow` ignoruje nieznane Eventy, więc `PageBackDropped` z DW-192 nie zmienia jego przebiegu (smoke dalej kończy się `backTimeout`).
