---
title: 'Transport host → strona bez Runtime.enable'
type: 'feature'
ticket: '4'
created: '2026-10-31'
status: done
baseline_revision: 'a52d76e6dc4a429c164c211ffa139846ac96df5f'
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
      Pytania stroną przy adopcji i jednego `Page.reload` na `null` (AD-10 „Adopcja”) nie buduje żaden wpis epiki.
    evidence: |-
      Sonda rozstrzygnęła regułę 6 na Netfliksie (`handled`, `null`, nawigacja bez `null`), więc wiersz Deferred o dokumencie przy adopcji zniknął, a AD-10 i AD-1 opisują zachowanie, którego kod jeszcze nie ma. Do tego czasu zostaje dzisiejsze ryzyko: okno to czas restartu, ratunek to AppMenu. Dowód o nawigacji jest wąski: po 3 próby na nawigację, bez zapisu, który dokument odpowiedział, tylko `/browse` i okno widoczne, a kosztowny przypadek to `/watch` w `Background`, gdzie reload wznawia odcinek. Budowa tego pytania ma to sprawdzić.
    location: >-
      architecture-mediastation.md AD-10 (Adopcja); wskazanie: wpis 17 albo nowy wpis przed nim, bo wpis 6 dostarcza tylko `action`, a sweep (wpis 25) nie zmienia zachowania
    severity: medium
  - summary: >-
      Odbiór epic-netflix-dpad ma sprawdzić na żywo to, czego spike transportu nie zmierzył, a co memlog odsyła do odbioru.
    evidence: |-
      `fp-acceptance` buduje scenariusze z pliku epiki, retrospektywy i otwartych wpisów rejestru, które odsyłają do odbioru (DW-70), a te pytania są tylko w `.memlog.md`, więc do odbioru by nie trafiły. Do planu odbioru: pierwszy komunikat na nietkniętą stronę po długim ukryciu (sonda najpierw czytała stan strony), godziny w `Background` z usypianiem kart i zamrażaniem strony (pomiar kończy się na 6 min 15 s) oraz intensywne dławienie timerów, które nie wystąpiło.
    location: >-
      tickets/epic-netflix-dpad/epic-netflix-dpad.md (Notes, odbiór); architecture-mediastation/.memlog.md, wpisy `(question)` z 2026-10-31
    severity: low
  - summary: >-
      `pause` w czasie ładowania `/watch` dostaje `paused:true`, a nic nie pauzuje wideo, które pojawi się później.
    evidence: |-
      AD-7: bez `<video>` strona odpowiada `paused:true, position:null`, a AD-14 wtedy zamyka potwierdzenie, więc Home tuż po OK na karcie kończy sekwencję przed powstaniem odtwarzacza. Reload w ukrytym oknie wznowił odcinek (AD-10, „Wyjątek od AD-5”), a `video.play()` działa w `hidden`, ale start zwykłej nawigacji na `/watch` w `hidden` nie jest zmierzony. Jeśli wideo wystartuje, odcinek gra wyciszony w `Background` i zajmuje ekran planu, wbrew R7. Rozstrzyga sprawdzenie: Home w trakcie ładowania `/watch`, potem odczyt `video.paused` po pojawieniu się odtwarzacza. To samo dotyczy przejściowej adopcji z AD-10: `pause` dostaje `null`, a sekwencja idzie dalej.
    location: >-
      architecture-mediastation.md AD-7 (wiersz `pause`), AD-14; wpis 17
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Problem:** AD-1 nie ma metody dla komunikatów host → strona, a `deliver` PageRuntime nie ma transportu, więc wpis 6 i cały tor D-pada nie mają ścieżki. Nie ma też kształtu ani terminu potwierdzenia `pause` (AD-7, AD-14).

**Approach:** Sonda Node na prawdziwym Netflixie i na lokalnej stronie w tej samej przeglądarce mierzy `Runtime.evaluate` bez `Runtime.enable` przy oknie widocznym i zminimalizowanym oraz trzy sposoby dojścia do `deliver` bez nowego globala. Wynik trafia do AD-1, AD-7, AD-10, AD-14 i Deferred. Maszyna planowania: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`).

## Boundaries & Constraints

**Always:** Sonda bierze flagi AD-1 z `--kiosk`, port spoza AD-11 i spoza portu runnera (9433), kopię `profiles\netflix` bez cache w katalogu tymczasowym oraz `--mute-audio` na Netflixie (noc, a wyciszona karta to surowszy przypadek dla throttlingu). Odmawia kodem 2, gdy `foreground.lock` żyje albo działa MediaStation. Minimalizacja to `SW_SHOWMINNOACTIVE`. Przed zamknięciem przechodzi na `/browse`. Binding nazywa się jak w produkcie: `__msBridge`. Wynik JSON nie ma `/watch/<id>`, adresu e-mail, nazw profili ani tytułów, a błędy mają zamazane URL-e. Kopia profilu znika na końcu, a porażka usunięcia podaje ścieżkę w wyniku.

**Never:** `Runtime.enable`, także jako kontrola pozytywna. `SW_HIDE`. Praca na `profiles\netflix`. Zmiany w `src/`, `web/`, `tests/`, `tools/` i w plikach ticketów: spike nie buduje transportu (wpis 6), a strażnik literału zawęża wpis 6. Oznaczanie ticketu jako `done`.

## I/O & Edge-Case Matrix

Każdy wiersz jest asercją w polu `checks` wyniku sondy; `--local` działa jak test (kod 1, gdy asercja kandydata T1 pada).

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Ping widoczny | T1, T2, T3, okno widoczne, 30 prób | Każda próba `handled`, RTT min, mediana, max; `visibilityState=visible`, `webdriver=false` | Porażka T2 lub T3 to wynik kandydata, nie sondy |
| Ping zminimalizowany | Jak wyżej, `IsIconic=true` | Jak wyżej, `visibilityState=hidden` | Jak wyżej |
| Bez nowego globala | Skrypt startowy zapisuje `getOwnPropertyNames(window)` na początku i na końcu; lokalnie dokument ze skryptem i bez niego | Różnica skryptu `[]`; lokalnie różnica dokumentów to tylko `__msBridge` | Inna różnica pada |
| `pause` w grającym wideo | 5 przebiegów na stan, T1 | `video.paused=true` synchronicznie, pozycja stoi przez 2 s; `evaluateMs`, `replyMs`, `pausedEventMs` | Brak odpowiedzi w 10 s to przebieg `timedOut` |
| `pause` bez wideo | `/browse` lub strona bez `<video>` | Odpowiedź `paused:true, position:null` | Brak |
| Długo ukryte | ≥ 6 min grania w zminimalizowanym, `pause`; potem ≥ 6 min pauzy, ping i `action` (Netflix; `--local`: po 1 min) | Pauza i ping działają mimo throttlingu timerów, `webdriver=false` | Jak wyżej |
| Reconnect, ten sam dokument | Zamknięcie WebSocketu, nowe połączenie, `Runtime.addBinding` | T1 `handled`, odpowiedź przez binding dochodzi; zapis, czy T2 i T3 przeżyły | Porażka T1 pada |
| Dokument bez PageRuntime | Sesja bez skryptu robi `Page.reload`, potem nowa sesja jak adopcja | T1 zwraca `null`; po instalacji i `Page.reload` jest `hello` i `handled` | Inny wynik pada |
| Zajęty wątek strony | `--local`, pętla 2 s na stronie | RTT ≥ czas pętli: `evaluate` czeka, więc host nie może na nim czekać | Brak |
| `evaluate` w nawigacji | Wysłany tuż po `Page.navigate`, 10 prób | Zapis wyniku: `handled`, błąd CDP albo `null`; `null` pada, bo dałby fałszywy reload przy adopcji | Błąd CDP to dozwolony wynik |
| Brak sesji Netflixa | Logowanie, `limit`, brak odtwarzania | `notApplicable` z powodem, kod 0, powtórka idzie do wpisu 7 | Tryb `--local` nadal daje dowód mechanizmu |

</intent-contract>

## Code Map

- `web/page/runtime/bridge.ts:111` -- kontrakt `deliver(json): DeliverResult`; `reply` idzie przez binding. Tylko do odczytu.
- `web/page/runtime/main.ts`, `web/page/runtime/runtime.ts` -- bundle IIFE bez globala, główny świat, tylko główna ramka. Tylko do odczytu.
- `src/MediaStation.App/Hosts/Browser/BrowserLaunch.cs:205` -- `BuildInitScript`, owijka bundla. Tylko do odczytu.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Cdp.cs:110` i `src/MediaStation.Core/Contracts/PageMessages.cs:16` -- `Runtime.addBinding`, nazwa `__msBridge`; binding ponawiany po nawigacji głównej ramki.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/probes/dw56-netflix-reload-probe.mjs` -- wzorzec do skopiowania: `Cdp`, `FACTS`, `screenOf`, kopia profilu, odmowy, okno przez PowerShell, `waitPlayed`, sprzątanie. Pomiar trwa do ok. 07:30 czasu lokalnego 2026-10-31, potem runner bierze blokadę.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/probes/dw56-frame-tree-probe.mjs` -- wzorzec lokalnego serwera HTTP i bindingu.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- AD-1 linia 83, AD-5 linia 132, AD-7 linie 168–191, AD-10 linie 295–296, AD-14 linia 396, Deferred linie 572–573.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/.memlog.md` -- dopisywany log decyzji; wzór: wpisy `(event)` i `(decision)` z 2026-10-30.

## Tasks & Acceptance

**Execution:**
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/probes/transport-probe.mjs` (nowy) -- sonda według Design Notes -- pomiar i powtarzalny test mechanizmu.
- [x] Przebiegi -- najpierw `--local`, potem Netflix; każdy zapisać do `probes/transport-results-local.json` i `probes/transport-results-netflix.json` -- dowód w repo, sprawdzony pod kątem prywatności.
- [x] `architecture-mediastation.md` -- poprawki według „Reguły decyzji” w Design Notes, każda z datą i odesłaniem do sondy -- wynik spike'a.
- [x] `.memlog.md` architektury -- dopisać `(event)` przebiegu z maszyną i wersją Edge oraz `(decision)` każdej rozstrzygniętej pozycji.
- [x] Ten plan -- dopisać w Implementation Notes tabelę pomiarów obu stanów okna, wyniki kandydatów, wersję Edge, identyfikację maszyny i wybrany termin.

**Acceptance Criteria:**
- Given UM760 z sesją Netflixa i bez żywej blokady, when działa sonda, then `transport-results-netflix.json` ma pomiary obu stanów okna z `visibilityState`, `webdriver=false` i RTT, a Implementation Notes je cytują. Bez sesji albo przy `limit` plan nazywa powód, opiera wynik na `transport-results-local.json`, a powtórka na Netflixie przechodzi do wpisu 7.
- Given wynik sondy, when czytelnik otwiera AD-1, then `Runtime.evaluate` jest na zamkniętej liście z warunkami użycia, a `Runtime.enable` zostaje zakazane.
- Given wynik sondy, when czytelnik otwiera AD-7 i AD-14, then AD-7 nazywa transport i punkt wejścia oraz `pauseResult`, a AD-14 podaje termin potwierdzenia w ms, wyprowadzony regułą z pomiaru, i skutek każdego wyniku.
- Given sekcja Deferred, when czytelnik ją otwiera, then wiersza „Transport host → page” nie ma, a o wierszu o dokumencie przy adopcji rozstrzyga reguła z Design Notes z zapisanym dowodem.
- Given żaden kandydat nie przechodzi, when spike się kończy, then plan to nazywa, AD-1, AD-7 i AD-14 mówią, że transport jest nierozstrzygnięty, a zmiana jest skierowana do `bmad-architecture`.
- Given diff od `baseline_revision`, when czytelnik go przegląda, then nie ma zmian w `src/`, `web/`, `tests/`, `tools/` ani w plikach ticketów, a pliki wyników nie mają `/watch/<cyfry>`, `@` ani tytułów.

## Implementation Notes

**Maszyna i wersje.** Ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`. Edge 156.0.4314.50, Node 24.20.0. Sonda: port 9434, flagi AD-1 z `--kiosk`, na Netfliksie także `--mute-audio` i kopia `profiles\netflix` bez cache. Runner pauzy był wtedy w fazie `hold`, ze swoim oknem zminimalizowanym, a `foreground.lock` nie istniał przy żadnym sprawdzeniu sondy.

**Wynik.** Wygrywa T1. Na Netfliksie wszystkie wiersze macierzy poza kandydatem T2 przechodzą, sesja była ważna, więc `notApplicable` nie występuje. Termin `pauseConfirmMs` = 500 ms. Wiersz Deferred o adopcji znika. Dowód: `probes/transport-results-netflix.json` (kod 0, 05:06–05:22, 15:50 min) i `probes/transport-results-local.json` (kod 0, 05:02–05:06, 3:36 min), oba z bloba sondy `eb4af51`.

**Pomiary na Netfliksie, `/watch`, 30 prób na kandydata, min / mediana / max w ms:**

| Stan okna | Kandydat | `handled` | Odpowiedź przez binding | `evaluate` RTT | `replyMs` |
| --- | --- | --- | --- | --- | --- |
| widoczne: `visible`, `IsIconic=false`, `webdriver=false` | T1 | 30/30 | 30/30 | 0,57 / 1,35 / 2,45 | 0,50 / 1,23 / 2,35 |
| widoczne | T2 | 30/30 | 30/30 | 0,85 / 1,00 / 1,41 | 0,75 / 0,90 / 1,30 |
| widoczne | T3 | 30/30 | 30/30 | 0,84 / 1,10 / 3,02 | 0,75 / 1,00 / 2,81 |
| zminimalizowane: `hidden`, `IsIconic=true`, `webdriver=false` | T1 | 30/30 | 30/30 | 0,67 / 1,24 / 2,90 | 0,58 / 1,12 / 2,76 |
| zminimalizowane | T2 | 30/30 | 30/30 | 0,68 / 1,14 / 2,90 | 0,60 / 0,99 / 2,82 |
| zminimalizowane | T3 | 30/30 | 30/30 | 0,86 / 1,09 / 2,71 | 0,77 / 0,99 / 2,61 |

Lokalnie te same wiersze: 30/30 u każdego kandydata, maksimum RTT 7,64 ms i `replyMs` 7,53 ms (T2, okno widoczne); u T1 maksimum RTT 1,65 ms.

**`pause` w grającym wideo, T1, od–do w ms:**

| Przebieg | Stan | Przeszło | `evaluateMs` | `replyMs` | `pausedEventMs` |
| --- | --- | --- | --- | --- | --- |
| Netflix | widoczne | 5/5 | 0,85–2,31 | 0,75–2,22 | 1,3–3,4 |
| Netflix | zminimalizowane, w tym długo ukryte | 6/6 | 0,76–1,04 | 0,67–0,96 | 1,1–2,3 |
| lokalnie | widoczne | 5/5 | 0,56–1,36 | 0,48–1,16 | 0,1–0,7 |
| lokalnie | zminimalizowane, w tym długo ukryte | 6/6 | 0,62–1,14 | 0,55–0,99 | 0,1–0,3 |

Żaden przebieg nie miał `timedOut`. Każdy dał `paused=true` synchronicznie, a pozycja stała przez 2 s. Wznowienie w `hidden` przez `video.play()` działało na Netfliksie bez wyciągania okna (`resumedViaForeground=false` we wszystkich przebiegach).

**Pozostałe wiersze:**

| Wiersz | Netflix | Lokalnie |
| --- | --- | --- |
| Bez nowego globala | różnica skryptu `[]` w 15 `hello` w chwili decyzji i w 16. przy zejściu na `/browse` | różnica skryptu `[]` w 15 `hello`; dokument ze skryptem ma tylko `__msBridge` więcej |
| `pause` bez wideo | `/browse` miał `<video>` (`browseHadVideo=true`), więc próba na `/browse/my-list`: `paused:true, position:null`, `replyMs` 0,99 | strona `/plain`: to samo, `replyMs` 1,20 |
| Długo ukryte | 375 s grania (pozycja +375,02 s), `pause` z `replyMs` 0,71 ms, 375 s pauzy, ping T1, T2, T3 po 5/5 i `action` `handled` (`replyMs` 1,36), `webdriver=false` | 60 s + 60 s, wynik ten sam, `pause` 0,66 ms, `action` 1,70 ms |
| Reconnect, ten sam dokument | T1 5/5 z odpowiedzią; T2 5/5 wyjątków; T3 5/5 tylko z zapamiętanym `contextId`; nowa sesja nie poznała `contextId`; brak drugiego `hello`; dokument `hidden` | to samo |
| Dokument bez PageRuntime | T1 `null`, po `Page.reload` `hello` i `handled`, `webdriver=false` (`/browse`) | to samo (`/plain`) |
| Zajęty wątek strony | nie dotyczy (tylko `--local`) | pętla 2000 ms, RTT 2001,04 ms, `handled` |
| `evaluate` w nawigacji | 10 nawigacji, 30 prób, zawsze `handled`, `null` 0, błąd CDP 0 (`/browse`, okno widoczne) | 10 nawigacji, 20 prób, to samo |
| Natywne `dispatchEvent`, `CustomEvent` | oba natywne na `/watch` | oba natywne |

**Kandydaci.** T1 przechodzi. T2 odpada: po ponownym `Runtime.addBinding` wywołanie `window.__msBridge.deliver` rzuca wyjątek w 5 z 5 prób. T3 formalnie przechodzi regułę, bo `contextId` zapamiętany z poprzedniej sesji działa, ale przegrywa z T1 kolejnością z reguły 1, a przy adopcji nie miałby adresu.

**Termin.** Największy `replyMs` serii na Netfliksie z zapisanym `replyMs` to 2,82 ms (ping T2, zminimalizowane); same odpowiedzi `pause` najwyżej 2,22 ms. 3 × 2,82 ms = 8,46 ms, więc najmniejsza wartość z szeregu to 500 ms. Lokalnie: 7,53 ms, 22,59 ms, ten sam termin. Bez `replyMs`, więc poza maksimum: pingi w nawigacji, odpowiedź po reloadzie w `documentWithoutRuntime` i seria T2 po reconnekcie.

**Ograniczenia pomiaru:**

- Dławienie timerów było zwykłe, ok. 1 s na timer: łańcuch sześciu timerów po 100 ms trwał 5,96 s po 6 min 15 s grania i 5,94 s po 6 min 15 s pauzy. Intensywne dławienie do 1 min nie wystąpiło, choć warunek ≥ 6 min z macierzy jest spełniony. T1 i odpowiedź przez obecny binding nie używają timerów, ale ponowienia bindingu w nowym dokumencie tak: to pytanie jest w memlogu.
- Jeden tytuł i jedno konto. Wszystkie czasy dotyczą bezczynnego wątku strony. Długie zadanie na stronie przesuwa odpowiedź (wiersz „Zajęty wątek”), a wtedy działa `TimerElapsed`.
- Billboard na `/browse` miał `<video>`, więc wiersz `pause` bez wideo mierzy `/browse/my-list`.
- `dispatchEvent` i `CustomEvent` sprawdzono raz, na `/watch`. Strona, która je podmieni po starcie, dałaby `null`, czyli przy adopcji fałszywy reload. Netflix dziś tego nie robi.
- Reconnect mierzono tylko przy oknie zminimalizowanym i zapauzowanym wideo.
- `evaluate` w nawigacji mierzono tylko na `/browse` i przy oknie widocznym, po 3 próby na nawigację (lokalnie po 2), bez zapisu, który dokument odpowiedział. `/watch` i `Background` są niezmierzone, a reguła 6 opiera na tym wierszu reload przy adopcji; AD-10 to nazywa.
- Koperta `type: probe` z AD-7 nie była mierzona: sonda pytała pingiem z handlerem (`handled`). Wynik `unhandled` wynika z `deliver` w `bridge.ts`, a kod pytania przy adopcji ma to sprawdzić.
- T3 dzielił sesję z T1 i T2, więc jego `Runtime.addBinding` z `executionContextName` nie był badany osobno. Nie zmienia to wyboru.

**Odstępstwo od planu.** Plan podaje port runnera 9433, a `tools/pause-measure.ps1` używa 9340. Sonda bierze 9434, poza oboma i poza AD-11. Dodany mechanizm spoza planu: przejęcie `foreground.lock` w trakcie przebiegu kończy pomiar jako `notApplicable`, żeby sonda nie walczyła z runnerem o okno; nie zadziałało. Dopiski w architekturze ponad reguły decyzji: koperta `probe` jako pytanie przy adopcji, `id` unikatowe między uruchomieniami MediaStation (dokument przeżywa restart, a `deliver` pamięta ostatnie 64 `id`), natychmiastowy kolejny krok przy wyniku dostarczenia innym niż `handled` oraz kolejność `pause` przy adopcji: wysyła go wpis 17, od razu, dopóki pytania nie ma, a potem po rozstrzygnięciu albo po `pauseConfirmMs` (DW-67, DW-69). Bez nich wpis budujący kod musiałby to rozstrzygać sam.

**Handoff.** Wpis 6 buduje transport i zawęża strażnika literału `"Runtime.evaluate"` w `tests/MediaStation.Core.Tests/BrowserHostTests.Cdp.cs:466`. Wpis 7 nie musi powtarzać Netflixa, bo sesja była ważna. Pytanie stroną przy adopcji nie ma właściciela: frontmatter `deferred`. Ticket nie jest oznaczony jako `done`.

## Plan Change Log

- 2026-10-31, próba 2 (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`). Próba 1 skończyła się limitem sesji, a pętla cofnęła zmiany w plikach śledzonych. Stan na starcie próby 2: `transport-probe.mjs` jest w drzewie bez zmian; poprawek `architecture-mediastation.md` i `.memlog.md` w drzewie nie ma, leżą w `refs/attempt-preserve-dirty/20261030-192216-3b4d-a52d76e6-1` i są niezweryfikowane. `transport-results-netflix.json` z 04:22 pochodzi ze starszej wersji sondy (plik sondy zmieniony o 04:39), więc nie jest dowodem. Implementation Notes opisują próbę 1, dopóki nie zostaną uzgodnione z wynikami próby 2.
- 2026-10-31, próba 2, przebiegi. Sonda (blob `eb4af5111e2bff057daefeeb390d456e706ae6ce`) przeszła świeżo: `--local` 05:02–05:06, kod 0, i Netflix 05:06–05:22, kod 0, oba zapisane do `probes/transport-results-{local,netflix}.json`. Nie powtarzać ich, chyba że zmieni się kod sondy: przebieg na Netfliksie trwa 16 min, a limit sesji jest bliski. Do zrobienia zostaje: poprawki `architecture-mediastation.md` i `.memlog.md` według Reguł decyzji, z tekstem z referencji próby 1 jako punktem wyjścia (`git show <ref>:<ścieżka>`; HEAD to `baseline_revision`), ale każda liczba i każde twierdzenie muszą zgadzać się z obecnymi plikami wyników; oraz uzgodnienie Implementation Notes z tymi plikami (np. `browseHadVideo` jest teraz `true`, największy `replyMs` na Netfliksie to 2,82 ms, sama odpowiedź `pause` 2,22 ms, lokalnie największy `replyMs` 7,53 ms).
- 2026-10-31, próba 2, koniec. `architecture-mediastation.md` i `.memlog.md` wzięte z referencji próby 1 i uzgodnione z obecnymi plikami wyników; Implementation Notes przepisane z tych plików. Sondy nie zmieniano ani nie uruchamiano ponownie (blob nadal `eb4af51`). Z tekstu próby 1 wypadły: „dwa pełne przebiegi” (nie ma ich w plikach wyników) i zakres terminu 100–2000 (nie wynika z pomiaru). Dodany wiersz `probe` w tabeli komunikatów AD-7, bo akapit „Transport” już tę kopertę opisywał.
- 2026-10-31, po przeglądzie. Termin nazywa się `pauseConfirmMs`, bo każdy `*Timeout` w `Settings.cs` to pełne sekundy, i wraca zakres 100–2000 jak `foregroundSettleMs`, teraz na liście `settings.json`. AD-10 dostał termin pytania przy adopcji i właściciela `pause` (wpis 17). Dopisane granice dowodów w AD-1, AD-7, AD-10, AD-14 i dwa `(question)` w memlogu. Sonda i pliki wyników bez zmian.
- 2026-10-31, przegląd uzupełniający (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`). AD-10 mówi teraz, że pytanie i `pause` mają jeden termin `pauseConfirmMs`, a `mute` i `minimize` przy `null` idą przed reloadem. Dopisane granice dowodów w AD-1, AD-7, AD-10, AD-14; w memlogu poprawiony właściciel pytania, okna nakładania i lista AD oraz `(question)` o Chrome. Dwie nowe pozycje `deferred`, istniejąca bez zmian. Sonda (blob `eb4af51`) i pliki wyników bez zmian.

## Review Triage Log

### 2026-10-31 — Review pass
- verdicts: 47 findings — high 0, medium 8, low 33, false 6, maybe-false 0
- findings:
  - `[medium]` `[patch]` Blind: pytanie przy adopcji nie ma właściciela — potwierdzone w `tickets.toml`: wpis 6 tylko `action`, wpis 25 bez zmiany zachowania, wpis 17 buduje `pause` adopcji. AD-10 mówi teraz, że do czasu zbudowania pytania `pause` adopcji idzie od razu i wysyła je wpis 17; pozycja `deferred` wskazuje wpis 17 albo nowy wpis.
  - `[medium]` `[patch]` Blind: wiersz Deferred usunięty na słabszym dowodzie, a memlog pomija granice pomiaru — linia decyzji w memlogu ma teraz granice, a dowód pozycji `deferred` nazywa `/watch` w `Background`.
  - `[low]` `[patch]` Blind: wiersz nawigacji nie pokazuje tego, co sugeruje — potwierdzone w wynikach (2–3 próby na nawigację, bez dokumentu odpowiedzi). AD-7 i AD-10 podają te granice; sondy nie zmieniono.
  - `[low]` `[patch]` Blind: „wszystkich przebiegów” pomija wiersze bez odpowiedzi — AD-14 i memlog mówią o seriach z zapisanym `replyMs` i nazywają wyłączenia.
  - `[medium]` `[patch]` Blind: pytanie przy adopcji nie ma terminu — AD-10 ogranicza je do `pauseConfirmMs` i opisuje skutek spóźnionego `null`.
  - `[medium]` `[patch]` Blind: ustawienie terminu nie jest określone — potwierdzone w `Settings.cs`: `*Timeout` to sekundy. Nazwa to teraz `pauseConfirmMs`, z wartością domyślną i zakresem na liście `settings.json`.
  - `[low]` `[reject]` Blind: wyniki dostarczenia określone tylko dla `pause` — `back` i `prepareClose` kończą się swoim terminem, więc skutek to krótkie opóźnienie; reguły dla każdego typu wykraczają poza bezpośrednią korektę, a dotyczą rzadkiego dokumentu bez PageRuntime.
  - `[low]` `[reject]` Blind: koperty `probe` nie wysłano w sondzie — prawda, ale `web/page/runtime/bridge.test.ts:229-233` pokrywa `unhandled` na prawdziwym bridge'u, a AD-7 nazywa różnicę.
  - `[low]` `[reject]` Blind: nikt nie sprawdza transportu na prawdziwym bundlu — stub jest decyzją planu, a wpis 6 ma żywą kontrolę `action`; poszerzenie jego `verify` to edycja pliku ticketu, zakazana planem. Zapisane w ryzykach.
  - `[low]` `[patch]` Blind: długie `Background` niezmierzone — dodany `(question)` w memlogu.
  - `[low]` `[patch]` Blind: zdanie dowodowe AD-1 zawyża próbę — potwierdzone w wynikach; AD-1 podaje dokładny skład próby.
  - `[low]` `[patch]` Blind: `video.play()` w `hidden` zawęża twierdzenie AD-1 — dodany `(question)` w memlogu.
  - `[low]` `[reject]` Blind: lokalne `pause` prawie nie gra — potwierdzone (pozycja rośnie o ok. 1,5 ms między przebiegami), ale dowodem dla terminu jest Netflix; poprawa wymaga zmiany sondy i nowego przebiegu, a przypadek dotyczy tylko trybu zapasowego.
  - `[low]` `[reject]` Blind: `pass: true` kandydata T3 myli — wygrał T1, a Implementation Notes wyjaśniają zapamiętany `contextId`.
  - `[low]` `[reject]` Blind: wyniki bez hasha sondy — blob jest w Plan Change Log i memlogu; zmiana sondy oznaczałaby nowe przebiegi bez wpływu na decyzje.
  - `[low]` `[patch]` Blind: wpis 24 nie zna okien nakładania z pomiarem pauzy — `(event)` w memlogu podaje te okna.
  - `[low]` `[reject]` Blind: fragment listenera AD-7 bez strażnika `detail` — strona musiałaby znać nazwę zdarzenia, a błąd zostaje na stronie; strażnik to sprawa implementacji wpisu 6.
  - `[low]` `[reject]` Blind: nieaktualne zdania w planie — poprawka to edycja planu tego builda, a część leży w `<intent-contract>`; rozbieżności są opisane w „Odstępstwo od planu”.
  - `[medium]` `[patch]` Edge: pytanie przy adopcji bez terminu — ten sam wpis co brak terminu wyżej; AD-10 ma termin `pauseConfirmMs`. Spóźniony `null` nadal daje reload, bo to dowód braku PageRuntime.
  - `[medium]` `[patch]` Edge: `pauseConfirmTimeout` łamie konwencję `Settings.cs` — ten sam wpis co ustawienie terminu; zmiana nazwy na `pauseConfirmMs` w spine, memlogu i planie.
  - `[low]` `[patch]` Edge: reconnect zmierzony tylko w `hidden` i pauzie — potwierdzone w obu plikach wyników; AD-7 to nazywa.
  - `[low]` `[patch]` Edge: odpowiedzi w nawigacji nie wskazują dokumentu — ten sam wpis co wiersz nawigacji; granica zapisana w spine, sondy nie zmieniono.
  - `[low]` `[reject]` Edge: kilka `<video>` na stronie — stub sondy nie jest produktem, a `/watch` ma jedno wideo; o celu zdecyduje driver.
  - `[low]` `[reject]` Edge: T3 mógłby wygrać dzięki zapamiętanemu `contextId` — hipotetyczne, bo T1 przechodzi i wygrywa z kolejności.
  - `[low]` `[reject]` Edge: reload niezatwierdzony po 300 ms — dałby głośną porażkę T1 z kodem 1, a nie wystąpił w żadnym przebiegu.
  - `[low]` `[reject]` Edge: niepoprawny komunikat przez `__msBridge` zabija sondę — strona nie zna tej nazwy, nie wystąpiło, a sonda jest jednorazowa.
  - `[low]` `[reject]` Edge: SIGINT i SIGBREAK bez sprzątania — wymaga nowych handlerów w jednorazowej sondzie; `taskkill /F` i tak ich nie uruchomi, a kopia profilu zostaje tylko lokalnie.
  - `[low]` `[reject]` Edge: zamknięcie sesji bez terminu w sprzątaniu — nie wystąpiło w przebiegach; to nowa gałąź w jednorazowej sondzie.
  - `[low]` `[reject]` Edge: nieudany start PowerShella w `finally` — sonda i tak zależy od PowerShella od pierwszych odmów, więc scenariusz się nie zdarzy.
  - `[low]` `[reject]` Edge: niepoprawny `pid` w blokadzie — runner zapisuje liczbowy `pid`, więc scenariusz nie występuje.
  - `[low]` `[reject]` Edge: runner bierze blokadę w trakcie pingów — runner trzyma pauzę do ok. 07:30, a skutek byłby głośny (kod 1).
  - `[low]` `[reject]` Edge: port zajęty przez usługę bez HTTP — kończy się kodem 1 po 60 s zamiast kodem 2, bez szkody dla wyniku.
  - `[false]` `[reject]` Edge: końcowy dokument umyka kontroli globali — wyniki mają `helloCount` 16 i pustą listę `nonEmptyDiffs`, więc 16. `hello` też jest sprawdzone, a plan to podaje.
  - `[low]` `[patch]` Edge: 2,82 ms to nie globalne maksimum — ten sam wpis co „wszystkich przebiegów”; AD-14 nazywa wyłączenia.
  - `[low]` `[patch]` Verification: `replyMs` po reloadzie nie wchodzi do maksimum — ten sam wpis; wynik 500 ms zmieniłby się dopiero powyżej ok. 166 ms, a AD-14 nazywa wyłączenie.
  - `[low]` `[reject]` Intent: `deliver` to stub, nie bundle — Design Notes tak to ustalają, a ticket rozstrzyga mechanizm; wpis 6 buduje produkt. Zapisane w ryzykach.
  - `[low]` `[reject]` Intent: `pause-no-video` dowodzi dostarczenia, nie kształtu — kształt to decyzja AD-7, a budują go wpisy strony.
  - `[false]` `[reject]` Intent: brak nowego globala na Netfliksie to tylko różnica skryptu — AD-7 i Implementation Notes mówią dokładnie to, więc nic nie jest ukryte.
  - `[low]` `[reject]` Intent: T1 dzielił sesję z T2 i T3 — wyrażenie T1 ich nie używa, a poprawka to edycja planu albo nowy przebieg.
  - `[low]` `[reject]` Intent: wysłano `ping`, nie `probe` — ten sam wniosek co wyżej: `bridge.test.ts:229-233` pokrywa `unhandled`.
  - `[medium]` `[patch]` Intent: reguła adopcji działa w `Background`, a dowód to `/browse` — ten sam wpis co słabszy dowód; granice w AD-10, memlogu i `deferred`.
  - `[medium]` `[patch]` Intent: ryzyko adopcji zniknęło z Deferred i nie ma właściciela — ten sam wpis co brak właściciela; usunięcie wiersza wynika z reguły 6, a AD-10 i `deferred` nazywają ryzyko i wpis 17.
  - `[low]` `[reject]` Intent: spine zmienia więcej niż AD-1, AD-7, AD-14 — AD-5 i AD-10 wynikają z reguł 4 i 6, a dodatki są opisane w „Odstępstwo od planu”.
  - `[false]` `[reject]` Intent: 500 ms to tylko dolny stopień szeregu — tak właśnie brzmi reguła 4, a AD-14 podaje wyprowadzenie i warunek bezczynnego wątku.
  - `[false]` `[reject]` Intent: AD-14 to sama specyfikacja — ticket jest spike'iem, a plan zakazuje zmian w `src/`.
  - `[false]` `[reject]` Intent: inne środowisko niż produkt (`--mute-audio`, sam Edge) — reguła planu tego wymaga, a AD-1 i Implementation Notes to nazywają.
  - `[false]` `[reject]` Intent: strażnik testu nadal zakazuje literału — w `src` nie ma literału, więc test jest poprawny, a zawężenie należy do `verify` wpisu 6.

### 2026-10-31 — Review pass
- verdicts: 36 findings — high 0, medium 2, low 30, false 3, maybe-false 1
- findings:
  - `[low]` `[patch]` Blind: memlog wskazuje złego właściciela pytania przy adopcji — potwierdzone: `.memlog.md` miał „entry 6 or sweep”, a `deferred` i DW-72 wskazują wpis 17 albo nowy wpis. Linia memlogu poprawiona.
  - `[low]` `[defer]` Blind: pytania odesłane do odbioru tam nie trafią — potwierdzone: `fp-acceptance` czyta plik epiki, retro i otwarte wpisy rejestru (DW-70), a te pytania są tylko w memlogu. Dodana pozycja `deferred`; pliki ticketów są poza zakresem tego planu.
  - `[low]` `[patch]` Blind: wpis 24 nie odtworzy nakładania z pomiarem pauzy — potwierdzone: próba 1 nie ma zapisanego początku, a brak wzmianki o tym samym koncie. `(event)` w memlogu to podaje. Brak memlogu w `references` wpisu 24 wymagałby edycji pliku ticketu, więc jest w ryzykach.
  - `[maybe-false]` `[defer]` Blind: `paused:true` bez `<video>` może być fałszywym sukcesem przy ładowaniu `/watch` — AD-7 i AD-14 tak działają i nic nie pauzuje później, ale start zwykłej nawigacji w `hidden` nie jest zmierzony. Rozstrzyga Home w trakcie ładowania i odczyt `video.paused`; pozycja `deferred`, medium (unverified).
  - `[low]` `[patch]` Blind: liczby z długiego ukrycia pochodzą ze strony już wybudzonej przez sondę — potwierdzone w `transport-probe.mjs:692-704` i `:712-718`: `readState`, `timerDelay` i `isMoving` idą przed `pause` i pingami. AD-1 i AD-14 to nazywają.
  - `[low]` `[patch]` Blind: zajęty wątek bez zakresu, a późny `pause` tylko stwierdzony — potwierdzone: `busyThread` woła tylko `measureLocal` i wysyła `ping`. AD-7 podaje zakres lokalny, a AD-14 nazywa wniosek.
  - `[low]` `[patch]` Blind: wiersz nawigacji ukrywa czekanie — potwierdzone: pętla w `transport-probe.mjs:775-780` nie ma przerw, wyniki mają po 3 próby na nawigację, a `evaluateMs` nie jest zapisany. AD-7 to nazywa i podaje skutek dla `pause`.
  - `[low]` `[reject]` Blind: oczekiwanie przy adopcji bez właściciela i kontraktu — AD-14 już czyni każdy timeout `TimerElapsed` Orchestratora, a nazwanie Eventu to projekt wpisu z DW-72 i rozstrzygnięcie DW-69; to więcej niż bezpośrednia korekta.
  - `[low]` `[reject]` Blind: jeden `null` daje reload bez potwierdzenia — fałszywy `null` wymaga podmiany `dispatchEvent` lub `CustomEvent`, której na `/watch` nie ma, AD-7 nazywa tę granicę, a drugie pytanie to nowa gałąź.
  - `[low]` `[patch]` Blind: „Chrome niezmierzony” bez punktu powrotu — potwierdzone: `BrowserLaunch.cs:141` obsługuje Chrome, a żaden `(question)` tego nie niósł. Dodany `(question)` w memlogu.
  - `[low]` `[reject]` Blind: `pauseResult.position` bez odbiorcy i bez znaczenia na `/browse` — kształt ustala reguła 3 planu, a nieużywane pole nikomu nie szkodzi; o billboardzie decyduje driver.
  - `[medium]` `[patch]` Edge: przy `null` z pytania nie wiadomo, gdzie są `mute` i `minimize`, gdy `pause` czeka na `hello` — potwierdzone: naturalne czytanie AD-10 daje dźwięk w `Background` do `cdpReconnectTimeout`, bo reload wznawia odcinek. AD-10 mówi teraz, że przy `null` idą od razu, przed reloadem. Wspólna przyczyna z wierszem niżej.
  - `[low]` `[patch]` Edge: pytanie i `pause` razem zużywają 2 × `pauseConfirmMs`, wbrew AD-5 — potwierdzone odczytem AD-5 i AD-10. Ta sama poprawka: jeden termin liczony od pytania.
  - `[low]` `[reject]` Edge: pytanie zwraca `version` po aktualizacji — wymaga zmiany majora koperty i aktualizacji przy żywej przeglądarce; poprawka to nowa gałąź dla rzadkiego przypadku.
  - `[low]` `[reject]` Edge: `null` poza pytaniem przy adopcji, np. reconnect bez `loaderId` — wymaga nieudanego odczytu przy adopcji i podmiany dokumentu; skutek ma ratunek AppMenu, a reguła to nowa gałąź.
  - `[low]` `[reject]` Edge: kilka `<video>` przy `pause` w AD-7 — `/watch` ma jedno wideo, a o celu decyduje driver wpisów strony; brak strony, która to pokazuje.
  - `[low]` `[reject]` Edge: nieudany `spawn` po sprawdzeniu `existsSync` — ta sama ścieżka Edge działała we wszystkich przebiegach, a handler to nowa gałąź w jednorazowej sondzie.
  - `[low]` `[reject]` Edge: niepoprawny komunikat przez `__msBridge` zabija sondę — carried: `transport-probe.mjs:277-280` bez zmian; strona nie zna tej nazwy, nie wystąpiło.
  - `[low]` `[reject]` Edge: zamknięcie sesji bez terminu w sprzątaniu — carried: `transport-probe.mjs:320-326` i `:1080` bez zmian; nie wystąpiło.
  - `[low]` `[reject]` Edge: `send` po zamkniętym gnieździe czeka pełny termin — dotyczy tylko utraconego gniazda, kończy się głośną porażką i nie wystąpiło; to strażnik stanu, którego nie pokazano.
  - `[low]` `[reject]` Edge: `first ??=` gubi pierwszy `null` w nawigacji — prawda w `transport-probe.mjs:777`, ale `outcomes` i `nullOutcomes` liczą `null` poprawnie, nic nie czyta `first`, `null` nie wystąpił, a zmiana sondy unieważnia blob wyników.
  - `[low]` `[reject]` Edge: wynik `ensurePlaying` przed pingiem ukrytym jest odrzucony — wiersz macierzy nie wymaga grania przy pingu, a granie w ukryciu pokrywają `pause` i długo ukryte; poprawka wymaga nowego przebiegu.
  - `[low]` `[reject]` Edge: `limit` po `waitPlayed` daje kod 1 zamiast `notApplicable` — nie wystąpiło, a porażka jest głośna i czyta ją człowiek; nowa gałąź w jednorazowej sondzie.
  - `[low]` `[reject]` Edge: nawigacja bez zapisu stanu okna — ta sama komenda dawała oczekiwany `IsIconic` w pozostałych wierszach, a zapis wymaga zmiany sondy i nowego przebiegu.
  - `[low]` `[reject]` Edge: `scrub` na sformatowanym JSON-ie psuje plik — tylko po wykrytym wycieku, który daje kod 1; nie wystąpił w żadnym przebiegu.
  - `[low]` `[reject]` Edge: niepoprawny `pid` w blokadzie — carried: `transport-probe.mjs:446-452` bez zmian; runner zapisuje liczbowy `pid`.
  - `[low]` `[reject]` Intent: `deliver` to stub, nie bundle — carried: Design Notes tak to ustalają, a ticket rozstrzyga mechanizm; wpis 6 buduje produkt.
  - `[low]` `[patch]` Intent: reguła adopcji a kolejność pomiaru — `/browse` i okno widoczne są już nazwane (carried), nowe jest to, że sesja sondy instalowała się przed nawigacją, a adopcja może pytać przy nawigacji już trwającej. AD-10 to nazywa. `healthyHandled` z tej samej sesji nie zmienia wniosku, bo wiersz reconnect też przeszedł.
  - `[low]` `[reject]` Intent: wysłano `ping`, nie `probe` — carried: `web/page/runtime/bridge.test.ts:229-233` pokrywa `unhandled`, a AD-7 nazywa różnicę.
  - `[medium]` `[patch]` Intent: ryzyko adopcji zniknęło z Deferred i nie ma właściciela — carried: usunięcie wynika z reguły 6, a AD-10 i `deferred` nazywają ryzyko; bez ponownej poprawki. Właściciel w memlogu poprawiony w pierwszym wierszu tego przeglądu.
  - `[low]` `[patch]` Intent: spine zmienia więcej niż reguły decyzji — zakres carried, ale końcowy `(event)` w memlogu pomijał AD-11 i dodatki spoza reguł: potwierdzone, `pauseConfirmMs` jest na liście `settings.json` w AD-11. `(event)` poprawiony.
  - `[false]` `[reject]` Intent: brak nowego globala to różnica nazw na `window` — carried: AD-7 i Implementation Notes mówią dokładnie to. To, że kontrola nie rozdziela kandydatów, niczego nie zmienia, bo wygrał T1.
  - `[low]` `[reject]` Intent: wiersze długiego ukrycia przechodzą przy każdym dławieniu — prawda, ale memlog i AD-1 nazywają brak intensywnego dławienia; warunek ≥ 6 min z macierzy jest spełniony.
  - `[false]` `[reject]` Intent: 500 ms to dolny stopień szeregu — carried: tak brzmi reguła 4, a AD-14 podaje wyprowadzenie.
  - `[low]` `[reject]` Intent: diff nie cytuje S6 i S8 — prawda, ale ticket podaje je jako tło, a granice (bez `userGesture`, 6 min 15 s wobec 30 min) są nazwane; brak wskazanej szkody.
  - `[false]` `[reject]` Intent: nie widać dowodu z planu, a edycje usuwają `## Auto Run Result` — plan ma tabele obu stanów okna, a ten przegląd zapisuje sekcję na nowo, z dowodem gałęzi „brak sesji”.

## Design Notes

**Kandydaci.** Skrypt startowy sondy ma funkcję `deliver` jak `bridge.ts` (koperta `{v,type,id,payload}`, duplikaty `id`, wynik `handled|unhandled|duplicate|error`), z handlerami `pause` i `action`, a odpowiedź idzie przez binding z ponowieniami co 50 ms. To stub w sondzie, nie bundle: `web/` zostaje nietknięte. Każdy kandydat prowadzi do tego samego `deliver`:

- **T1, zdarzenie:** `window.addEventListener('__msDeliver', …)` w domknięciu ustawia `e.detail.result = deliver(e.detail.json)`. Skrypt startowy biegnie przed skryptami strony, więc strona nie podsłucha nazwy przez łatkę `addEventListener`. Wyrażenie:
  ```js
  (()=>{const d={json:<JSON string literal>,result:null};window.dispatchEvent(new CustomEvent('__msDeliver',{detail:d}));return d.result;})()
  ```
  Bez listenera wynik to `null`, więc to samo wyrażenie odróżnia dokument bez PageRuntime. Sonda zapisuje też, czy `dispatchEvent` i `CustomEvent` są natywne na stronie (`toString` z `[native code]`).
- **T2, właściwość bindingu:** niewyliczalne `window.__msBridge.deliver`, ustawiane po pojawieniu się bindingu. Pytanie: czy przeżywa ponowny `Runtime.addBinding`.
- **T3, izolowany świat:** drugi skrypt z `worldName`, `Runtime.addBinding` z `executionContextName`, `contextId` z `Runtime.bindingCalled`. Pytanie: czy po reconnekcie host ma `contextId`, skoro bez `Runtime.enable` nie widzi kontekstów.

Parametry `Runtime.evaluate`: `expression`, `returnByValue: true`, `silent: true`; bez `userGesture`, bez `includeCommandLineAPI`. Lokalna strona: `<video>` z `canvas.captureStream()`, bez pliku multimedialnego. Czasy `evaluateMs` i `replyMs` mierzy host od wysłania, a `pausedEventMs` strona przez `performance.now()`.

**Reguły decyzji (bez pytań do użytkownika):**

1. **Wybór.** Przechodzi kandydat bez ani jednej porażki w obu stanach, po reconnekcie, z pustą różnicą globali i `webdriver=false`. Spośród przechodzących wygrywa T1, potem T2, potem T3: T1 nie wymaga przenoszenia PageRuntime ani stanu `contextId`. Gdy żaden nie przechodzi, patrz ostatnie kryterium akceptacji.
2. **AD-1.** Dopisać `Runtime.evaluate` z warunkami: tylko transport komunikatów AD-7, jedno wyrażenie, jeden plik hosta. Dopisać dowód sondy obok akapitu o `Page.reload`.
3. **AD-7.** Akapit „Transport” z mechanizmem zwycięzcy i regułą: wartość `evaluate` to tylko wynik dostarczenia (`null` = brak PageRuntime, trafia do logu), a odpowiedzi biznesowe idą bindingiem. Wiersz tabeli `pause` dostaje odpowiedź `pauseResult { paused: bool, position: float|null }`. Bez `<video>` strona odpowiada `paused:true, position:null`. `resume` nie ma odpowiedzi.
4. **AD-14 i AD-5.** Termin to najmniejsza z wartości 500, 1000, 2000 ms, która jest ≥ 3 × największy `replyMs` wszystkich przebiegów na Netflixie (bez sesji: lokalnych, z dopiskiem, że wpis 7 powtarza). Dopisać nazwany termin przy „potwierdzenie `pause`”. Skutek: `mute` i `minimize` idą po pierwszym z `pauseResult`, błędu albo `null` z transportu, `TimerElapsed`; `paused:false` i termin dają wpis w logu, nigdy blokadę Home. W AD-5 jedno zdanie z odesłaniem do AD-14. Gdy 3 × max > 2000 ms: plan to nazywa, a zmiana idzie do `bmad-architecture`.
5. **Deferred, transport.** Usunąć wiersz.
6. **Deferred, adopcja (linia 572).** Gdy na Netflixie (bez sesji: lokalnie, z dopiskiem) zdrowy dokument daje `handled`, dokument bez PageRuntime `null`, a `evaluate` w nawigacji nigdy nie daje `null`: usunąć wiersz, a w AD-10 „Adopcja” dopisać pytanie stroną po instalacji i jeden `Page.reload` wyłącznie na `null`; błąd CDP nie jest dowodem. Rozszerzyć warunek `Page.reload` w AD-1 o ten dowód. Żaden wpis epiki tego nie buduje, więc dodać pozycję do frontmatter `deferred:` tego planu (severity medium, wskazanie: wpis 6 albo sweep). Inaczej wiersz zostaje, z dopisanym powodem z pomiaru.

**Kolejność fazy Netflix:** najpierw `/browse` (profil, `pause` bez wideo), potem `/watch` i oba stany, długo ukryte, reconnect, a na końcu dokument bez PageRuntime na `/browse`, bo przeładowanie nie gra tam odcinka.

## Verification

**Commands:**
- `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"` -- expected: wynik zapisany w planie.
- `node _bmad-output/initiative-mediastation-mvp/architecture-mediastation/probes/transport-probe.mjs --local` -- expected: kod 0 i wszystkie `checks` T1 przechodzą.
- `node _bmad-output/initiative-mediastation-mvp/architecture-mediastation/probes/transport-probe.mjs` -- wykonać przy braku `foreground.lock` albo martwym `pid`; trwa ok. 25 min; expected: kod 0, a wynik albo `notApplicable` z powodem.
- `git diff --stat <baseline_revision> -- src web tests tools` -- expected: pusty.

**Manual checks (if no CLI):**
- Pliki `transport-results-*.json`: szukanie `/watch/[0-9]`, `@` i tytułu nic nie znajduje.

## Auto Run Result

Status: built. Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), Edge 156.0.4314.50. To wynik przeglądu uzupełniającego, po pierwszym przeglądzie tej samej zmiany.

**Summary.** Spike rozstrzygnął transport: wygrywa T1, zdarzenie `__msDeliver` wysyłane jednym `Runtime.evaluate` bez `Runtime.enable` i bez nowego globala. `pauseConfirmMs` domyślnie wynosi 500 ms, a oba wiersze Deferred są usunięte. Kod produktu się nie zmienił; transport buduje wpis 6. Ten przegląd sprawdził nową regułę AD-10, wskazaną przez pierwszy przegląd, i ją uściślił: pytanie i `pause` mają jeden termin, a `mute` i `minimize` przy `null` idą przed reloadem.

**Files changed:**
- `architecture-mediastation/architecture-mediastation.md` -- AD-1, AD-5, AD-7, AD-10, AD-14, lista `settings.json` w AD-11, Deferred.
- `architecture-mediastation/.memlog.md` -- zdarzenie przebiegu, decyzje i pytania otwarte.
- `architecture-mediastation/probes/transport-probe.mjs` -- sonda (blob `eb4af5111e2bff057daefeeb390d456e706ae6ce`), bez zmian w tym przeglądzie.
- `architecture-mediastation/probes/transport-results-local.json` -- wynik `--local`, bez zmian w tym przeglądzie.
- `architecture-mediastation/probes/transport-results-netflix.json` -- wynik na Netfliksie, bez zmian w tym przeglądzie.
- `deferred-work.md` -- wpis DW-72 dopisany przez orkiestrator; zatwierdzony bez zmian, bo drzewo musi być czyste.
- `tickets/epic-netflix-dpad/tickets/spike-transport-host-strona-bez-runtime-enable-plan.md` -- ten plan.

**Review findings.** 36 zgłoszeń: 2 medium, 30 low, 3 false, 1 maybe-false; lens verification-gap nie zgłosił nic.

- Poprawione: 9 wpisów po grupowaniu (1 medium, 8 low), wszystkie w spine i memlogu:
  - `mute` i `minimize` przy pytaniu na adopcji, wspólny termin (medium, 2 wiersze);
  - właściciel pytania w memlogu;
  - okna nakładania z pomiarem pauzy;
  - strona już wybudzona przez sondę;
  - zakres zajętego wątku i późny `pause`;
  - czekanie `evaluate` w nawigacji;
  - Chrome jako `(question)`;
  - kolejność instalacji i nawigacji przy adopcji;
  - lista AD w końcowym `(event)`.
- Odroczone: 2 nowe pozycje `deferred` (odbiór, low; `pause` w czasie ładowania `/watch`, medium unverified). Istniejąca pozycja i DW-72 bez zmian.
- Bez ponownej poprawki: 1 wiersz carried z pierwszego przeglądu (ryzyko adopcji w Deferred).

Odrzucone, 23 zgłoszenia, z powodem w skrócie:
- Oczekiwanie przy adopcji bez kontraktu: AD-14 daje regułę timera, a Event należy do DW-72 i DW-69.
- Jeden `null` bez potwierdzenia: podmiana `dispatchEvent` nie występuje na `/watch`, a AD-7 nazywa tę granicę.
- `position` bez odbiorcy: reguła 3 planu, bez szkody.
- `version` po aktualizacji i `null` poza pytaniem przy adopcji: rzadkie przypadki, a poprawka to nowa gałąź.
- Kilka `<video>`: decyzja drivera, bez strony, która to pokazuje.
- W jednorazowej sondzie; nie wystąpiło, a poprawka wymaga nowego kodu albo przebiegu:
  - nieudany `spawn`;
  - `send` po zamknięciu gniazda;
  - `first ??=`;
  - wynik `ensurePlaying` przed pingiem;
  - `limit` w trakcie pomiaru;
  - stan okna w nawigacji;
  - `scrub` na sformatowanym JSON-ie.
- Carried z pierwszego przeglądu:
  - niepoprawny komunikat przez `__msBridge`;
  - zamknięcie sesji bez terminu;
  - niepoprawny `pid`;
  - stub zamiast bundla;
  - `ping` zamiast `probe`;
  - nazwy na `window`;
  - 500 ms jako dolny stopień.
- Dławienie: brak intensywnego jest już nazwany.
- S6 i S8 niecytowane: tło ticketu, bez wskazanej szkody.
- Brak dowodu z planu i usunięty `## Auto Run Result`: plan ma tabele, a sekcja jest zapisana na nowo.

**Follow-up review: nie.** To przegląd uzupełniający i nie poprawił nic o wadze high: 0 high, 1 medium, 8 low.

**Verification:**
- Identyfikacja maszyny: `MEDIASTATION`, `F7BSI`, `EliteMini Series`.
- `transport-probe.mjs --local`: kod 0 trzy razy, zwycięzca T1, termin 500 ms, jedyna porażka to `reconnect:T2`, czyli wynik kandydata.
  - 05:02–05:06: wynik zapisany w repo.
  - Ok. 05:38–05:42: wynik poza repo.
  - 06:02–06:06, po poprawkach tego przeglądu: `C:\Users\Użytkownik\AppData\Local\Temp\claude\C--Users-U-ytkownik-mediastation--bmad-loop-runs-20261030-192216-3b4d-worktrees-7-4\04119203-37be-42c0-99b5-7f7e5a59baec\scratchpad\transport-local-followup.json`. Największy `replyMs` wyniósł tu 12,29 ms, więc 3 × to 36,87 ms i termin się nie zmienia.
- `transport-probe.mjs` (Netflix): kod 0 raz, 05:06–05:22, sesja ważna, bez `notApplicable`. Nie powtórzony: poprawki objęły tylko dokumenty, blob sondy jest ten sam (`git hash-object`), a Plan Change Log każe powtarzać go tylko po zmianie kodu sondy.
- Gałąź „brak sesji”: pusty `LOCALAPPDATA`, `notApplicable: no-netflix-profile`, kod 0 (próba 2). Gałęzie `no-session` i `limit` nie wykonały się, bo sesja była ważna; sprawdzone czytaniem kodu.
- `git diff --stat <baseline_revision> -- src web tests tools`: pusty. Pod `tickets/` zmienił się tylko ten plan.
- Pliki wyników: 0 trafień `/watch/<cyfry>` i `@`. Po tytułach i nazwach profili przeczytane w całości przez implementację; pliki od tamtej pory bez zmian.
- Bez kryteriów wizualnych, więc bez zrzutów ekranu. Sprzęt: wszystko na UM760, nic niedostępnego. Telewizora ta próba nie dotyczy.

**Residual risks:**
- Sonda używa stuba, nie bundla PageRuntime. `verify` wpisu 6 sprawdza `action` w obu stanach okna, ale nie powtarza różnicy globali, `webdriver=false`, odpowiedzi po reconnekcie ani `null` bez skryptu.
- Pytanie przy adopcji nie jest zbudowane i nie ma wpisu; DW-72 wskazuje wpis 17 albo nowy wpis. Do tego czasu zostaje dzisiejsze ryzyko.
- `evaluate` w nawigacji zmierzono tylko na `/browse` przy oknie widocznym, po 3 próby na nawigację, bez czasów i bez zapisu dokumentu.
- Zmierzone do 6 min 15 s w ukryciu, na stronie już czytanej przez sondę, bez intensywnego dławienia, usypiania kart i zamrażania strony. Zmierzono tylko Edge.
- `pause` w czasie ładowania `/watch` może nie zatrzymać wideo, które pojawi się później: nierozstrzygnięte, pozycja `deferred`.
- Wpis 24 nie ma memlogu w `references`, a okna nakładania z pomiarem pauzy są tylko tam. Pliki ticketów są poza zakresem tego planu.

