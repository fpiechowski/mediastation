---
title: 'Review: aktualizacja spine MediaStation MVP 2026-11-11 po epice 12 (rubric; DW-188, DW-176, DW-175, lekcja A5)'
target: ../architecture-mediastation.md
driver: ../../deferred-work.md (DW-175, DW-176, DW-188; zależne DW-190, DW-191, DW-192, DW-207, DW-216); ../../tickets/epic-netflix-stabilization/epic-netflix-stabilization-retrospective.md (A5/L2, F4.2)
date: 2026-11-11
machine: 'UM760 (host MEDIASTATION, board F7BSI, model EliteMini Series)'
lenses: [rubric-walker]
scope: 'niezatwierdzony git diff spine: AD-6 (DriverApi, `panel`, `onPause`, kursor, `inset`, reguły Back/`watch`/przycisków, nowy punkt panelu), AD-7 (`action`, tabela `pause`, Back z „Kierunkiem” DW-192, `prepareClose`), AD-10 (wejście w `Failed`, krok `pause` adopcji), AD-13 (hotfix, smoke), AD-14 (Kontrakt, „Ślad” `pauseResolved` i `closeResolved`, termin `prepareClose`, „Okno adopcji”, „Wejście w `Failed`”), Consistency Conventions („Zmiana AD w budowie”)'
---

# Review: aktualizacja spine'u 2026-11-11 (epika 12)

Maszyna: review powstał na **UM760** (`MEDIASTATION` / `F7BSI` / `EliteMini Series`). Tylko odczyt: bez uruchamiania aplikacji, Edge, `tools/check-*` i bez konta Netflix. Jedyny zapisany plik to ten review.

**Werdykt: przyjąć po poprawkach.** Brak findings critical; 1 high, 4 medium, 8 low.

Opis kodu 12.9, 12.12 i 12.14 zgadza się z kodem co do joty. Sprawdziłem: wymagane `adoptionPending` w czterech komendach (`AppCommands.cs:42,52,62,75-79`), cykl życia flagi (`Orchestrator.Attach.cs:120`, `Orchestrator.Leave.cs:156,164`, `Orchestrator.Stop.cs:53-55`, `Orchestrator.Failures.cs:115`), zbiór „brak strony” i poziomy hosta (`BrowserHost.Transport.cs:23-26,218-227,252-263,288-307,351-366`), pętlę (`OrchestratorLoop.cs:196,227`), `PageActionTarget.Panel` (`PageMessages.cs:494-495`), `onPause` (`driver.ts:52`, `runtime.ts:167-174`), `set(el, rows?, ring?)` (`focus.ts:56`), kursor (`idle-cursor.ts:29-47`) oraz regułę panelu i Back w driverze Netflixa. DW-188 i DW-176 są pokryte w całości.

Słabe miejsca są w kierunkach „do zbudowania” i w regule A5:

- **H1.** Wybrany kierunek DW-192 (Event przy nieudanym `back`) nie usuwa objawu, który odbiór zmierzył na żywo. W S29d dostarczenie nie padło, tylko czekało na nawigację. Ta sama luka dotyczy terminów `pause` i `prepareClose` w oknie adopcji.
- **M1.** Decyzja DW-175 wyciekła w czasie teraźniejszym do AD-10 i do „Śladu” AD-14.
- **M2.** Kierunki odwracają dzisiejsze reguły, ale ich nie nazywają, a według nowej reguły A5 odwrócenie reguły idzie przez architekturę. Budowa nie może ich więc wykonać bez pytania.
- **M3.** Reguła A5 jest niejednoznaczna: „plan” spełnia warunek sam, brakuje pierwszeństwa list i nie wiadomo, czy budowa się blokuje, czy odkłada.
- **M4.** Zasada hotfixu z DW-207 nie ma mechanizmu, który by ją egzekwował.

## Podsumowanie findings

| # | Severity | Miejsce | Finding | Fix (skrót) |
| --- | --- | --- | --- | --- |
| H1 | high | AD-7 „Back” → „Kierunek [DW-192]” (l. 246); AD-14 „Luki” → „Back (DW-192)” (l. 548) | Event `PageBackDropped` nie zmienia ścieżki S29d: `back` czekał na nawigację i doszedł (`staleAnswer`), więc po budowie dalej będzie `warn backTimeout`. Terminy `pause` i `prepareClose` w oknie mają ten sam problem | Dopisać do „Okna adopcji” punkt „Termin w oknie” (flaga w `PendingBack`/`PendingLeave`/`PendingClose`, `timeout` z `reason: adoptionPending` na `info`) albo jawnie uznać te `warn` za trwałe i usunąć „Do tej budowy” |
| M1 | medium | AD-10 l. 370 „Każde wejście w `Failed` ma w logu `warn`”; AD-14 l. 540 „awaria ma już własny wpis: `appStateChanged` do `failed` na `warn`”; l. 551 | Stan po DW-175 opisany jak dzisiejszy, choć kod daje `info` (`OrchestratorLoop.cs:168`) | Oznaczyć „do zbudowania (DW-175); dziś `info`” w obu miejscach i w uzasadnieniu DW-216 |
| M2 | medium | Kierunki DW-192, DW-175, DW-190 × Consistency Conventions l. 640 („zmiana, która odwraca albo usuwa regułę AD” idzie przez architekturę) | Budowa kierunku musi odwrócić l. 242, l. 246 i l. 533, ale reguła A5 jej tego zabrania, a kierunek nie wymienia zdań do zamiany | W A5: „budowa decyzji »do zbudowania« przenosi ją do opisu kodu”; w każdym kierunku wymienić zastępowane zdania |
| M3 | medium | Consistency Conventions l. 639–640 | „ticket albo jego plan” vs „którego ticket nie rozstrzyga”; brak pierwszeństwa list; brak decyzji blokada czy DW | Doprecyzować źródło rozstrzygnięcia, dodać „przy obu listach wygrywa architektura” i „kod łamiący AD → `Status: blocked`” |
| M4 | medium | AD-13 „Hotfix nie zmienia kontraktów” (l. 484) | „muszą być znane zainstalowanemu Core” bez sposobu, by autor hotfixu poznał kontrakt zainstalowanej wersji | Hotfix budować z tagu zainstalowanej wersji, więc nowa wartość się nie skompiluje |
| L1 | low | AD-14 „Wejście w `Failed`” (l. 552) „np. `tools/check-browserhost-restart.ps1`, krok P7” | `Failed` celowo wywołują co najmniej cztery kontrole, a w `check-browserhost-restart` także P1, P2 i P4 | Wymienić kontrole i sposób dopuszczenia (`msg=appStateChanged` z `data.to=failed`) |
| L2 | low | AD-6 „Panel…” (l. 180) „`ring` albo `none` przy ruchu w panelu (oba potwierdzone na żywo w J5)” | J5 potwierdził `ring` i `panel`, a `none` nie | „(`ring` i `panel` potwierdzone na żywo w J5.2)” |
| L3 | low | AD-6 „Reguła Back” (l. 177) | Pominięty wyjątek nakładki: przy nakładce Back zamyka panel i wychodzi | Dopisać „(z nakładką Back zamyka panel i wychodzi jak dotąd, W6)” |
| L4 | low | AD-13 smoke (l. 506) „[ticket 12.10, DW-139, DW-163]” | DW-139 dotyczy zrzutu ekranu (DPI), a nie celów OK; brakuje przypadku bez wcześniejszej wizyty | Usunąć DW-139 i dopisać „a bez wizyty przed nią żadnych” |
| L5 | low | AD-14 „Ślad” `closeResolved` (l. 540) „[poprawka …: dotąd nawias wymieniał też `processExited`, który jest `info`]” | Opis poprawki przeinacza stary tekst; stary nawias zostaje w komentarzach kodu | Przeformułować i dopisać komentarze do DW-217 albo do budowy DW-175 |
| L6 | low | AD-14 „Luki” DW-190 (l. 549) × DW-191 (l. 550) | Termin okna „przy `OnAdopt`” nie obejmuje flagi ustawionej przez start z DW-191; nie wiadomo, co anuluje termin | „termin planuje każde ustawienie flagi; zdjęcie flagi go anuluje” |
| L7 | low | Consistency Conventions l. 641 × AGENTS.md „Sessions” | Reguła żyje tylko w spine'ie, a AGENTS.md (nadrzędny i niezmieniony) był podstawą odmów 12.9 i 12.10 | Upewnić się, że handoff ma w `Open` odsyłacz dla AGENTS.md albo `build-lead.md` |
| L8 | low | AD-7 „Back” (l. 246) „Host loguje `pageBackDelivered` albo `pageBackDropped {reason}` (…) na `warn`” | Zdanie czyta się tak, jakby `pageBackDelivered` też był `warn` | „`pageBackDelivered` (`info`) albo `pageBackDropped {reason}` (…) na `warn`” |

## High

### H1. Kierunek DW-192 nie obejmuje zmierzonego przypadku; terminy w oknie adopcji zostają `warn`

**Miejsce.** AD-7 „Back”, „**Kierunek [decyzja 2026-11-11 (auto), DW-192, …]:** nieudane dostarczenie da Event `PageBackDropped(appId, cmdId, reason)` … `backTimeout` zostaje `warn`, bo strona przyjęła i nie odpowiedziała. Do tej budowy Back w oknie adopcji daje `warn backTimeout`” (l. 246). AD-14 „Luki” → „**Back (DW-192):** … do tej budowy `warn backTimeout` w oknie zostaje” (l. 548). Uzasadnienie odrzucenia w `.memlog.md` i w Update DW-192 (`deferred-work.md:1892`): „dałoby `info` także stronie, która przyjęła i nie odpowiedziała”.

**Dowód.**
- Na żywo (S29d): `epic-netflix-stabilization-um760-acceptance.md:207` i `deferred-work.md:1890`. Back o 13:03:30,88Z, `warn backTimeout` o 31,39Z, `pageNavigated` o 31,76Z, `pageHello` o 31,82Z, a po `hello` `backResolved staleAnswer`. Nie było żadnego `pageBackDropped`, więc host nie zgłosił odrzucenia: `Runtime.evaluate` czekał na nawigację na `startUrl` i dostarczył `back` do nowego dokumentu, który odpowiedział po terminie.
- Spine sam to opisuje w AD-7 l. 200: „`evaluate` czeka przez większość nawigacji … `pause` wysłany w nawigacji może skończyć się terminem z AD-14”.
- Kod: host loguje dopiero po zakończeniu `evaluate` (`BrowserHost.Transport.cs:210-228`), a termin Back to `ExitBackToHome(…, BackOutcome.Timeout)` (`Orchestrator.Timers.cs:43-46`) i `warn backTimeout` (`OrchestratorLoop.cs:349-357`). Event przy nieudanym dostarczeniu nie zmienia więc niczego, gdy dostarczenie nie jest nieudane, a tylko spóźnione.
- Ten sam mechanizm dotyczy Home w oknie: `pause` czekające na nawigację daje `PauseOutcome.Timeout` po `pauseConfirmMs` (`Orchestrator.Leave.cs:135`), czyli `warn pauseResolved` (`OrchestratorLoop.cs:197`). Dotyczy też zamknięcia w oknie: `closeResolved {timeout}` po 3 s (`Orchestrator.Close.cs:74`, `OrchestratorLoop.cs:228`), a okno trwało 2,4–3,9 s (S29c/S29d). „Okno adopcji” zamienia na `info` tylko wyniki „brak strony”, więc oczekiwanie planu odbioru („Zamknięcie, restart, klawisz, Home i pauza w oknie przed `hello` dają `info … adoptionPending`”, retro l. 135) nie wynika z reguły.
- Argument odrzucenia nie trzyma się w obrębie okna. Strona, która przyjęła i nie odpowiedziała, to w oknie typowy przypadek (nawigacja). Strona, która naprawdę nie przyjdzie, i tak daje `warn cdpLost` i `Failed` („Granica”, l. 546), a po DW-190 także `warn` z upływu terminu okna.

**Skutek.** Budowa DW-192 w epic-deploy-resilience zrobi Event, a S29d dalej da `warn backTimeout`. Zdanie „Do tej budowy …” obiecuje koniec tego wyjątku R4, którego nie będzie. Kolejny odbiór znów wpisze `backTimeout` do dozwolonych, tym razem bez znanego DW.

**Fix.** Wybrać jedną z dwóch dróg i zapisać ją w „Oknie adopcji”:

1. **Rozszerzyć regułę (zalecane).** Dopisać punkt „**Termin w oknie:** `PendingBack`, `PendingLeave` i `PendingClose` pamiętają `adoptionPending` swojej komendy. Termin czekania z flagą daje `backResolved {outcome: timeout, reason: adoptionPending}`, `pauseResolved {outcome: timeout, reason: adoptionPending}` i `closeResolved {outcome: timeout, reason: adoptionPending}` na `info`, a bez flagi `warn` jak dziś. Granica: strona, która nie przyjdzie, daje `warn cdpLost` (AD-10) i `warn` z terminu okna (DW-190)”. Event `PageBackDropped` może zostać, bo skraca wyjście przy prawdziwym odrzuceniu. Poprawić też Update DW-192 i wpis w `.memlog.md` z uzasadnieniem odrzucenia.
2. **Uznać `warn` za trwałe.** Wtedy napisać wprost: „Termin w oknie (`backTimeout`, `pauseResolved {timeout}`, `closeResolved {timeout}`) zostaje `warn` także po budowie DW-192, bo dostarczenie w nawigacji czeka (AD-7, „Kiedy działa”); plany odbioru dopuszczają je w oknie przed `hello`”. Usunąć „Do tej budowy …” z l. 246 i l. 548.

## Medium

### M1. Stan po DW-175 opisany jak dzisiejszy w AD-10 i w „Śladzie” AD-14

**Miejsce.** AD-10 l. 370: „Każde wejście w `Failed` ma w logu `warn` (AD-14, „Wejście w `Failed`”)”. AD-14 „Ślad” `closeResolved` l. 540: „awaria ma już własny wpis: `appStateChanged` do `failed` na `warn` („Wejście w `Failed`” niżej)”. AD-14 „Luki” → „Diagnostyka (DW-216)” l. 551: „śmierć procesu ma własny `warn` („Wejście w `Failed`”)”.

**Dowód.** `OrchestratorLoop.cs:168` loguje `appStateChanged` zawsze przez `_log.Info`. DW-175 ma `status: open` z właścicielem epic-deploy-resilience (`deferred-work.md:1725-1727`). Sam punkt „Wejście w `Failed`” (l. 552) poprawnie mówi „do zbudowania … Do tej budowy wpis jest `info`”, ale dwa inne AD podają to jako fakt bez znacznika.

**Skutek.** Rubryka wymaga oddzielenia „do zbudowania” od tego, co kod robi dziś. Agent `fp-acceptance` albo przegląd wpisu, który czyta AD-10, zbuduje asercję `appStateChanged … failed` na `warn` przed budową DW-175 albo uzna dzisiejszy kod za sprzeczny z AD-10. Uzasadnienie wyjątku `appFailed` z 12.7 (l. 540) i uzasadnienie DW-216 (`noSession` w zbiorze) opierają się dziś na wpisie, którego nie ma, i to jest właśnie objaw DW-175.

**Fix.**
- l. 370: „Każde wejście w `Failed` będzie miało w logu `warn` (AD-14, „Wejście w `Failed`”, do zbudowania w epic-deploy-resilience; dziś `appStateChanged` jest `info`)”.
- l. 540: „…a awaria ma własny wpis: przy utracie strony `cdpLost` albo `pageMessageRejected` na `warn`, a po budowie DW-175 także `appStateChanged` do `failed` na `warn`”.
- l. 551: „…a śmierć procesu ma własny `warn` po budowie DW-175 (ta sama epika, budowana przed DW-216)”.

### M2. Kierunki „do zbudowania” odwracają dzisiejsze zdania, których nie nazywają, a reguła A5 kieruje odwrócenia do architektury

**Miejsce.** Consistency Conventions l. 640: „**Przez architekturę** … idzie: zmiana, która odwraca albo usuwa regułę AD …”. Kierunki: DW-192 (l. 246, l. 548), DW-175 (l. 552), DW-190 (l. 549).

**Dowód.**
- Budowa DW-192 musi zmienić AD-7 l. 242 („decyzja wynika **tylko** z `backResult` albo z timeoutu 500 ms”), l. 246 („bez Eventu, bufora i ponawiania: nieudane dostarczenie nie skraca terminu”), l. 247 (lista wyników i Eventów Back) i AD-14 l. 533 („Inaczej niż przy Back, gdzie nieudane dostarczenie nie skraca terminu…”). To odwrócenie reguły w rozumieniu l. 640.
- Kierunek nie mówi też o `SmokeFlow`. Ten czyta `PageBackAnswered` i ma własny termin `backTimeout` (`SmokeFlow.cs:281`, `:615`), a `PagePrepareCloseDropped` już obsługuje (`:662`). Nowy Event `PageBackDropped` wymaga decyzji, czy smoke kończy się od razu.
- DW-190 dodaje czwarty sposób zdjęcia flagi do zamkniętego wyliczenia „Zdejmują ją: …” (l. 542).

**Skutek.** Budowa w epic-deploy-resilience, która stosuje regułę A5 dosłownie, uzna zmianę l. 242 i l. 533 za odwrócenie reguły i odeśle DW do Winstona. Może też zostawić zdania sprzeczne z kodem, czyli dokładnie rozjazd F4.2, który A5 ma usunąć.

**Fix.**
- W pierwszym punkcie reguły (l. 639) dopisać: „Budowa decyzji architektury oznaczonej „do zbudowania” przenosi ją do opisu kodu: usuwa znacznik i zdania „Do tej budowy…” i zastępuje zdania, które decyzja wymienia; to nie jest odwrócenie reguły w rozumieniu drugiego punktu”.
- W każdym kierunku wymienić zastępowane zdania, np. w DW-192: „budowa zastępuje „tylko z `backResult` albo z timeoutu” (l. 242), „bez Eventu … nie skraca terminu” (l. 246) i kontrast w AD-14 „Kontrakt”, a `SmokeFlow` na `PageBackDropped` kończy się porażką `backDropped` (albo: czeka na swój termin)”.

### M3. Reguła A5 jest niejednoznaczna: kto rozstrzyga, która lista wygrywa i co robi budowa z kodem

**Miejsce.** Consistency Conventions l. 639: „…a zmianę rozstrzyga ticket albo jego plan…”. L. 640: „…wybór, którego ticket nie rozstrzyga, a który zmienia kontrole albo odbiór innych wpisów (np. poziom logu awarii, DW-175)”, „budowa zapisuje DW z `owner: architecture` i AD nie zmienia”.

**Dowód i skutek.**
- (a) Plan pisze sama budowa (`bmad-build-auto`), więc warunek „rozstrzyga … jego plan” jest zawsze spełniony. Drugi punkt mówi tylko o tickecie. Wybór poziomu logu zapisany w planie da się więc zakwalifikować do obu list.
- (b) Brak pierwszeństwa. Przykład z samej reguły, `adoptionPending` z 12.12, jest „nowym wyjątkiem” z pierwszej listy, ale zmienił też R4 odbioru innych wierszy (S29, S31b), czyli pasuje do ostatniej pozycji drugiej listy.
- (c) Reguła nie mówi, co budowa robi z kodem, gdy jej zmiana należy do drugiej listy. Precedens 12.9 (DW-176, `deferred-work.md:1733`) zbudował i scalił kod sprzeczny z zamkniętymi listami AD-6 i AD-7, a zostawił tylko DW. To jest rozjazd z F4.2. `fp-orchestrator` ma na to inną ścieżkę: `references/build-lead.md:66`, „When it touches the architecture, a Winston (`bmad-agent-architect`) delegate decides it” przy handoffie `blocked`. Sesja budująca nie wie, którą wybrać.

**Fix.** Zamienić na:
- „…a zmianę rozstrzyga ticket: jego `description`, `verify` albo zapisana w nim decyzja `(auto)` Build leada lub Winstona; plan budowy rozstrzyga tylko wynik pomiaru”.
- „Zmiana, która pasuje do obu list, idzie przez architekturę”.
- „Gdy kod ticketu wymaga zmiany z drugiej listy, budowa nie scala kodu sprzecznego z AD: kończy `Status: blocked` z pytaniem w `Open`, a Build lead daje je Winstonowi (`fp-orchestrator`, „On a blocked handoff”). Decyzja zapisana w `description` wpisu pozwala ponownej budowie poprawić AD według pierwszego punktu. DW z `owner: architecture` budowa zapisuje tylko wtedy, gdy kod mieści się w obecnym AD, a jego tekst jest jedynie niepełny”.

### M4. Zasada hotfixu (DW-207) nie ma mechanizmu, który by ją egzekwował

**Miejsce.** AD-13 „**Hotfix nie zmienia kontraktów (AD-16)** … komunikaty, pola i wartości zamkniętych list, które wysyła strona, muszą być znane zainstalowanemu Core … Nowy rodzaj celu `actionResult` idzie w hotfixie jako `other`” (l. 484).

**Dowód.**
- Lista żyje w Core (`PageMessages.cs:456-499`), a driver bierze typ z wygenerowanego `page-action-result` (`driver.ts:3`, `:32`). Bundle zbudowany z `master`, gdzie Core ma już nową wartość, skompiluje się bez błędu.
- Zainstalowany host odrzuci taką wartość jako `pageMessageRejected {reason: payload}` na `warn` (AD-7 l. 197) przy każdym OK.
- Reguła mówi, co ma być prawdą, ale nie mówi, jak autor hotfixu ma poznać kontrakt zainstalowanej wersji. Sama zasada „Hotfix = podmiana pliku w `page/` bieżącej wersji” nie wskazuje, z jakiego źródła hotfix się buduje.

**Fix.** Dopisać: „Hotfix buduje się z tagu zainstalowanej wersji (`v<semver>` z wpisu `start {version}`), z poprawką drivera na wierzchu. Wtedy `npm run contracts` daje kontrakt zainstalowanego Core, a nowa wartość zamkniętej listy się nie kompiluje. Procedurę hotfixu w epic-deploy-resilience (Done when 3) zapisuje ta epika”. Poza tym zostawić rozstrzygnięcie bez zmian (`other` do wydania, odrzucony tolerancyjny host). Zasada jest zgodna z Prevents AD-13 („wymóg pełnego wydania przy poprawce drivera”), bo hotfix dalej jest możliwy.

## Low

### L1. Lista kontroli, które celowo wywołują `Failed`, jest za krótka

**Miejsce.** AD-14 „Wejście w `Failed`” (l. 552): „kontrole, które celowo wywołują `Failed` (np. `tools/check-browserhost-restart.ps1`, krok P7) … dopisują ten wpis do dozwolonych”.

**Dowód.** W `check-browserhost-restart.ps1` `Failed` wywołują też P1, P2 i P4 (`PageVersionRejected`, nagłówek l. 15–33), a filtr `warn` obejmuje cały przebieg (l. 529–533). Poza nim `Failed` celowo wywołują: `check-browserhost-reload.ps1` (J4, l. 448; dozwolone l. 274), `check-browserhost-reconnect.ps1` (`$allowedWarnings`, l. 80) i `check-browserhost-e2e.ps1` (R-restart, l. 40, l. 280).

**Fix.** Wymienić te cztery kontrole i plany odbioru, a sposób dopuszczenia zapisać jako `msg=appStateChanged` tylko z `data.to=failed`, żeby inne `appStateChanged` dalej nie mogły być `warn`.

### L2. „oba potwierdzone na żywo w J5”

**Miejsce.** AD-6 „Panel dźwięku i napisów na `watch`” (l. 180).

**Dowód.** J5.2 (`…-um760-acceptance.md:192`, uwagi l. 148) potwierdził `ring` po ↓ i `panel` po OK. `none` na żywo nie wystąpiło. Do tego OK w otwartym panelu bez ringu na pozycji daje `ring` (`web/page/drivers/netflix/driver.ts:676`), a `none` daje drugie ↓ w trakcie otwierania (`:651`) i ↓ przy kontrolkach bez przycisku (`:658`).

**Fix.** „…a `ring` albo `none` przy ruchu w panelu (`ring` i `panel` potwierdzone na żywo w J5.2)”.

### L3. Reguła Back na `watch` pomija nakładkę

**Miejsce.** AD-6 „Reguła Back” (l. 177): „`watch` z otwartym panelem dźwięku i napisów zamyka panel i daje `true` bez `history.back()`”.

**Dowód.** `driver.ts:1079-1086`: przy widocznej nakładce Back zamyka panel i wychodzi przez `history.back()` (W6). Punkt panelu podaje tylko ogólne pierwszeństwo.

**Fix.** Dopisać „(przy nakładce Back zamyka panel i wychodzi jak dotąd, W6)”.

### L4. Smoke: zły odsyłacz DW i brakujący przypadek

**Miejsce.** AD-13 (l. 506): „…podaje cele OK wizyty przed `lastScreen`, a bez `lastScreen` w logu żadnych [ticket 12.10, DW-139, DW-163]”.

**Dowód.** DW-139 dotyczy zrzutu ekranu przy DPI 200% (`deferred-work.md:1334`), a nie celów OK. `check-smoke.ps1:295` nie podaje celów także wtedy, gdy przed ostatnim ekranem nie było wizyty.

**Fix.** „…a bez `lastScreen` w logu albo bez wizyty przed nim żadnych [ticket 12.10, DW-163]”.

### L5. Opis poprawki nawiasu w „Śladzie” i stary nawias w kodzie

**Miejsce.** AD-14 l. 540: „[poprawka 2026-11-11 (auto), DW-175: dotąd nawias wymieniał też `processExited`, który jest `info`]”.

**Dowód.** Stary tekst rozdzielał wpisy średnikiem: „`cdpLost` albo `pageMessageRejected` na `warn`; `processExited` i `appStateChanged` do `failed`”. Nie twierdził więc, że `processExited` jest `warn`. Ten sam nawias stoi dalej w komentarzach kodu: `BrowserHost.Transport.cs:290-291` i `OrchestratorLoop.cs:210-211`.

**Fix.** „[poprawka …, DW-175: dotąd nawias liczył `processExited` i `appStateChanged` (oba `info`) jako własny wpis awarii]”. Oba komentarze dopisać do DW-217 albo do budowy DW-175.

### L6. Kierunki DW-190 i DW-191 nie mówią o sobie nawzajem

**Miejsce.** AD-14 „Luki”: „Orchestrator planuje przy `OnAdopt` termin” (l. 549) i „Start, który przejmuje sesję adopcji … też ustawia flagę” (l. 550).

**Dowód i skutek.** Flaga ustawiona przez start z DW-191 nie ma terminu z DW-190, więc wraca luka DW-190 na tej drodze. Nie wiadomo też, czy `PageSessionReady`, stop i `EnterFailed` anulują termin, a bez tego spóźniony `TimerElapsed` zostawi fałszywy wpis `warn` o upływie okna.

**Fix.** „Termin planuje każde ustawienie flagi (`OnAdopt` i start z DW-191), a każde jej zdjęcie go anuluje (`CancelTimer`)”.

### L7. Reguła A5 jest tylko w spine'ie

**Miejsce.** Consistency Conventions l. 641: „Reguła AGENTS.md „Sessions” … nie jest powodem odmowy”.

**Dowód.** Odmowy 12.9 i 12.10 powoływały się na AGENTS.md (`deferred-work.md:1723`, `:1733`; numery z 2026-11-11, rejestr jest równolegle edytowany). AGENTS.md jest nadrzędny wobec spine'u i się nie zmienił. `.memlog.md` mówi, że zmiany AGENTS.md i `fp-orchestrator` idą do `Open` handoffu.

**Fix.** Sprawdzić, że handoff tej sesji ma w `Open` jedno zdanie dla Orchestratora, np. w AGENTS.md („Agent tooling (BMad)”) albo w `fp-orchestrator/references/build-lead.md`: „Zmianę AD w budowie regulują Consistency Conventions architektury („Zmiana AD w budowie”)”. Bez tego kolejna budowa może znów odmówić. Spine nie może tu nadpisać AGENTS.md.

### L8. Poziom `pageBackDelivered`

**Miejsce.** AD-7 „Back” (l. 246): „Host loguje `pageBackDelivered` albo `pageBackDropped {reason}` (…) na `warn`”.

**Dowód.** `BrowserHost.Transport.cs:216` loguje `pageBackDelivered` przez `Info`.

**Fix.** „Host loguje `pageBackDelivered` (`info`) albo `pageBackDropped {reason}` (…) na `warn`”.

## Pokrycie wpisów DW

| Wpis | Pokrycie | Uwagi |
| --- | --- | --- |
| DW-188 | pełne | Wszystkie cztery komendy, flaga (ustawianie i trzy zdjęcia, „każda gotowa sesja”), host, pętla, stała `PageDropReasons.AdoptionPending`, pierwszeństwo `appFailed`, granica AD-10. Zgodne z kodem |
| DW-176 | pełne | `panel` w AD-6 i AD-7, `onPause` w AD-6 i w tabeli AD-7, `ring` po ↓ w panelu. Kanał niezaufany, AD-1 bez zmian, potwierdzone w J5.2. Drobiazg: L2 |
| DW-175 | rozstrzygnięte, do zbudowania | Decyzja z uzasadnieniem i odrzuconymi wariantami. Wyciek w czasie teraźniejszym: M1; lista kontroli: L1 |
| DW-189 | (done) zgodne | Wyjątek `pauseResolved` (l. 535) i host pauzy i Back opisane jak w kodzie |
| DW-190 | kierunek | Termin od `OnAdopt`, upływ na `warn`, dolna granica wartości. Interakcja z DW-191: L6 |
| DW-191 | kierunek | Flaga sesji, sygnał w fakcie hosta (AD-4). L6 |
| DW-192 | kierunek nie usuwa objawu | H1; zdania do zamiany: M2 |
| DW-207 | zasada | `other` do wydania, odrzucony tolerancyjny host. Brak mechanizmu: M4 |
| DW-216 | kierunek | Wszystkie trzy części: `noSession` zostaje, prawdziwy wynik w `result`, `closeResolved {dropped, cdpLost}` zostaje `warn`, porównanie ze stałą jako kontrakt. Zależność od DW-175: M1 |
| A5 / F4.2 | reguła | Operacyjna w głównej części, ale niejednoznaczna: M3, M2; powiązanie z AGENTS.md: L7 |

## Sprawdzone i zgodne (bez findings)

- AD-6 `DriverApi.focus.set(el | null, rows?, ring?)` = `focus.ts:56` (domyślnie `outset`, `inset` z tokenem `focus-ring-injected-inset`, test zgodności w `focus.test.ts`).
- AD-6 `onPause` przed zatrzymaniem wideo, wyjątek tylko jako `console.info('[MediaStation] onPause: <name>')`, `pauseResult` zawsze = `runtime.ts:167-174`.
- AD-6 kursor: zdarzenia `isTrusted: false` nie budzą kursora (`idle-cursor.ts:29-47`, także `mousemove` przed punktem odniesienia).
- AD-6 reguły `watch` i przycisków: `up` nic nie robi, `down` otwiera panel także przy widocznym przycisku, bo panel idzie przed `syncPrompt` (`driver.ts:63`, `:909-910`). Punkt panelu: zdarzenia `pointermove`/`mousemove` i `pointerout`/`pointerleave`/`mouseout`/`mouseleave` (`:86-87`), jedna powtórka na widocznej stronie (`:730-734`), powrót do panelu tylko przez `down` (`:642-648`), `onPause` zamyka panel (`:1110-1116`).
- AD-7 `action`: `pageActionDropped` na `warn`, a w oknie na `info` (`BrowserHost.Transport.cs:354-366`). `prepareClose`: `appFailed` przed `adoptionPending` (`:288-302`). „Host bierze poziom wyłącznie z komendy” = komentarze i kod hosta.
- AD-14 sygnatury `SendPagePause` (l. 533) i `SendPagePrepareClose` (l. 537) oraz kolejność „odczyt przed `Stopping`” = `Orchestrator.Stop.cs:51-57`.
- AD-14 „Wejście w `Failed`”: przyczyny i stany = `Orchestrator.Failures.cs:36-95`, `Orchestrator.Timers.cs:48-65`. `processExited` hosta na `info` z `exitCode` = `BrowserHost.Stop.cs:41-45`. Wpisy `warn` przyczyn: `cdpLost` (`BrowserHost.Document.cs:173`, `BrowserHost.Reconnect.cs:173`), `pageMessageRejected` (`BrowserHost.PageMessages.cs:313`, `:326`), `commandFailed` (`OrchestratorLoop.cs:250`).
- AD-14 „Okno adopcji” → „Komendy”: wymagane pole w schemacie (`web/contracts/schema/send-page-*.schema.json`) i testach kontraktu (`CoreMessageContractTests.cs:615-627`).
- AD-13 hotfix nie przeczy Prevents AD-13 ani regule tagu `v<semver>` z AGENTS.md (wydanie dalej należy do użytkownika).
- Pozostałe wzmianki w spine'ie (`SendPageAction`/`SendPageBack` w AD-8 l. 326, `processExited` w smoke l. 505, `backTimeout` smoke l. 504) nie przeczą zmianom.
