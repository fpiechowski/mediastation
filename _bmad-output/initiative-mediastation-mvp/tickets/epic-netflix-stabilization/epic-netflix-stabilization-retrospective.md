---
epic: epic-netflix-stabilization
date: 2026-11-11
verdict: accepted-with-open-items
criteria: declared
headless: true
---

# Retrospektywa: epic-netflix-stabilization

Dokument ma dwie rundy. **Runda 2** (2026-11-11, remediacja 12.11–12.14, `master` `d3f4d6e`) jest na górze i jest obowiązującym stanem: jej werdykt jest werdyktem z frontmattera. **Runda 1** (2026-11-10, wpisy 12.1–12.10, `6b291b9`, commit `09d06fc`) zostaje niżej bez zmian treści jako zapis, z którego wyszła remediacja N1–N4; tam, gdzie runda 2 ją poprawia, wygrywa runda 2.

# Runda 2: remediacja 12.11–12.14 (2026-11-11)

Maszyna: **UM760** (host `MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`; komenda z AGENTS.md, 2026-11-11). Tu uruchomione: `tickets.py status`, git, `git_evidence.py` (4 zakresy rundy), `bmad-review` (adversarial, edge-case, verification-gap) na diffie `985c2cc..d3f4d6e`, testy jednostkowe w kopii `git archive` (`dotnet test` z filtrem Audio*, BrowserHost*, Orchestrator*, CoreMessageContract, SmokeFlow, CommandRouter: 1758/1758 po dołożeniu `web/package.json`; `vitest` `watch-panel.test.ts` 53/53; `check-netflix-pause.ps1 -SelfTest` 217 przypadków w PS 5.1 i 7, kod 0) i jeden żywy `tools/check-smoke.ps1 -Publish` na `d3f4d6e`. Kontroli pauzy, utraty urządzenia ani operacji zasilania/ekranu nie uruchamiano (decyzja Orchestratora 2026-11-11 (auto), DW-166).

## R2 Epic summary

14 wpisów, wszystkie `status done`, `state done` (`tickets.py status`, 2026-11-11); `pending_tickets` puste, żaden wpis na `built`. Baseline rundy `985c2cc` (Sofia dopisała 12.11–12.14 z N1–N4 retro rundy 1), koniec `d3f4d6e` (HEAD, ostatni commit rundy). 15 commitów, 4 merge'e (4 zmierzone), 40 plików kodu poza `_bmad-output`, +2178/−239. Kolejność budowy: 12.12 → 12.14 → 12.11 → 12.13.

| Ref | Pozycja retro 1 | Zakres planu | Commity | Kod +/− | Merge / done | Niezależny przegląd |
|---|---|---|---|---|---|---|
| 12.12 (risk high) | N2 (+ F2.19, DW-189) | `985c2cc..f677bf6` | 5 | +948/−117 | `f70c374` / `f677bf6` | tak (`c87165a`) |
| 12.14 | N4 (+ F2.18) | `f677bf6..7863107` | 3 | +410/−21 | `876f3d0` / `7863107` | nie |
| 12.11 | N1 (F2.1, F2.2) | `7863107..4cef1d0` | 3 | +439/−60 | `bcc3165` / `4cef1d0` | nie |
| 12.13 | N3 (F2.4) | `4cef1d0..d3f4d6e` (do HEAD) | 4 | +381/−41 | `7624a79` / `d3f4d6e` | tak (`aa60eda`) |

Nietypowe commity: `723c405` (doc na `master` w trakcie budowy 12.12, poszerza zakres o DW-189); `c87165a` i `aa60eda` to kod napisany przez sesje Review, nie przez budowę; żadna z nich nie miała ponownego przeglądu po swoich łatkach.

Inwentarz: plik epiki (Notes z `985c2cc`, `7863107`, `d3f4d6e`), 4 pliki bug i 4 plany, `deferred-work.md` (DW-188–DW-197), foldery dowodów rundy (`browserhost-adopt-evidence-20261110-193120`, `-232726`; `browserhost-restart-evidence-20261110-193209`, `-232816`; `netflix-dpad-evidence-20261111-012606`; `browserhost-tracer-evidence-20261111-033043`; `smoke-evidence-20261111-082414` z tej sesji). Brak: logów sesji agentów (lekcje procesu tylko z planów i commitów).

## R2 Findings

### Domknięcie N1–N4 (sprawdzone w kodzie i testach na `d3f4d6e`)

| Pozycja | Stan | Kod | Testy, które padną przy regresji |
|---|---|---|---|
| **N1** (12.11) | **zamknięta** | Każdy sweep z utratą urządzenia porzuca backend z samego HRESULT (`AudioRouterEngine.cs:269`, sprawdzone w źródle); znaczniki logu per (klucz sesji, `msg`) i per utrata (`:35-36`, `:271`, `:288-289`); kolejność skanu w pomocniku bez COM `AudioManagerCache.Scan` (`AudioManagerCache.cs:53-104`), `CoreAudioSessionBackend.cs:67-77` deleguje. | `AudioRouterEngineTests`: `Invalidation_after_a_skipped_entry_…`, `Invalidation_after_a_failed_entry_…`, `Second_loss_of_a_session_that_stayed_enumerated_…`; `AudioManagerCacheTests`: `Scan_where_every_device_throws_rethrows_…`, `Scan_where_one_device_throws_renews_only_its_manager…`; mutacje z planu (`EndScan` za `throw` 2 czerwone, bez `Failed(id)` 3). Żywa utrata urządzenia: nie dotyczy (decyzja Sofii); tracer `-033043` kod 0, ale `sessions: 0`. |
| **N2** (12.12) | **zamknięta** poza Back (DW-192, świadomie do odbioru) | Flaga `AdoptionPending` ustawiana przy adopcji (`Orchestrator.Attach.cs:120`), czyszczona na `PageSessionReady`, Stop, Failed; host loguje `adoptionPending` na info dla zamknięcia, restartu, klawiszy i pauzy (`BrowserHost.Transport.cs:23-26`, `:218-222`, `:252-258`, `:288-305`); pola poleceń `[JsonRequired]` bez wartości domyślnej (zamyka też F2.19). | `ForeignDocument_close_or_restart_while_waiting_for_hello_…_as_info`, `…_key_while_waiting_for_hello_…`, `…_back_and_home_while_waiting_for_hello_…`, `AppDocument_close_while_the_dw56_reload_waits_…`, 10 testów `OrchestratorAdoptionPendingTests`, testy kontraktu `…_without_adoption_pending_is_rejected`, `Page_command_flags_have_no_default_value`. Żywe adopt i restart kod 0 (`-232726`, `-232816`), ale okno na lokalnym `startUrl` trwa milisekundy. |
| **N3** (12.13) | **zamknięta** z małym dryfem (R2-F3, R2-F6) | Długość z pełną precyzją i tolerancja 0,5 s (`check-netflix-pause.ps1:132`, `:317-337`, `:1865`); id odcinka jako drugi klucz (`:339-353`, `:630-656`); inny odcinek ma własną drogę powrotu (`kept`/`restore`/`unknown`), nigdy pozycji z kroku 2 (`:362-375`, `:480-510`, `:2386-2407`); awaryjny powrót w `finally` tylko przy `restore` (`:2491`). | Przypadki samotestu `title (12.13): 2580.6 s … 2581.9 s are another title` (stare zaokrąglenie i ±1 s dają `same`), `2149.0/2150.0`, `other title start`, `open title length`; kopia z zachowaniem baseline: 7 z 217 czerwonych. Żywy przebieg: nie dotyczy (DW-166), pierwszy w S2. |
| **N4** (12.14) | **zamknięta** w Vitest; żywa ścieżka tylko w J5 | Panel, który driver zamyka, jest poza ringiem, dopóki jest w DOM (`driver.ts:490`); `failedClose` (`:502-505`); jedna powtórka zdarzeń opuszczenia tylko przy widocznej stronie (`:728-734`); termin `panelDismiss` 5000 ms widocznej strony (`:85`, `:509-521`; zamyka też F2.18). | blok `describe('a panel Netflix does not close (ticket 12.14)')`: AC1–AC5, ↓ po nieudanym zamknięciu, ukryta strona zatrzymuje zegar; 8 z 11 nowych testów czerwonych na bazowym driverze. Żywy D-pad `-012606` kod 0 pokrywa tylko udane zamknięcie (AC5), sprzed łatek przeglądu w budowie. |

**DW-192** to dokładnie to, co robi kod: Back w oknie czekania host odrzuca na info (`pageBackDropped {reason: adoptionPending}`), ale nie wysyła zdarzenia, więc Orchestrator czeka swój termin (`Orchestrator.Home.cs:73-77`, `BackPolicy.PageAnswerTimeout`) i loguje `warn backTimeout` (`OrchestratorLoop.cs:353`). Komentarz w `Orchestrator.Home.cs:73` mówi to wprost. Zgodnie z decyzją Orchestratora (2026-11-11 (auto)) to nie jest remediacja: znane ostrzeżenie dla S29–S31.

### Przegląd diffu rundy (`bmad-review`)

Nic nie blokuje odbioru. Ograniczenia epiki czyste: brak `Runtime.enable` i `SW_HIDE`, brak logiki Netflixa w C# („netflix” tylko jako appId w testach), brak nowych typów komunikatów strony; nowe pola poleceń Core są `[JsonRequired]` z testami odrzucenia (AD-16); fixture'y bez zmian. `SmokeFlow` wysyła `AdoptionPending: false` wszędzie, co jest poprawne, bo smoke uruchamia własny kafelek i nie adoptuje.

Do rejestru (defer, Sofia przy zamknięciu; żadne nie jest remediacją):
- **R2-F1 (should-fix, verification-gap; potwierdzone)** `check-netflix-pause.ps1:2316-2321`: reguła „zachowaj pierwszą próbkę, która gra” siedzi w `$playingNow` w przebiegu żywym, a żaden przypadek `-SelfTest` jej nie uruchamia (wszystkie podają ręcznie zbudowane `-FirstPlaying`). Dziś kod jest poprawny; regresja (usunięcie strażnika `$null -eq $firstPlaying.probe` albo zapis przed `$fits`) dałaby `kept` dla odcinka, który poszedł dalej na koncie, bez problemu w werdykcie. Poprawka: pomocnik `Update-FirstPlaying` z przypadkiem samotestu. Łączy się z A2 rundy 1 (samotest kontroli pauzy nadal nie jest w merge checks).
- **R2-F2 (minor; potwierdzone)** `AudioRouterEngine.cs:269`: sesja, która rzuca `DEVICE_INVALIDATED` także na świeżym enumeratorze, przebudowuje backend co sweep (ok. 1 s) z jednym wpisem info; świadome, przypięte testem `Ongoing_loss_…_drops_the_backend_once_per_sweep`. Kandydat na limit albo `warn` po K sweepach.
- **R2-F3 (minor; potwierdzone)** `check-netflix-pause.ps1:362-372`: `kept` porównuje z pierwszą grającą próbką; odtwarzanie przed nią i do pauzy przechodzi bez przywrócenia do `$RestoreToleranceSeconds` = 5 s. Ograniczone; to treść DW-197, sprawdzana w S2.
- **R2-F4 (minor; logika potwierdzona)** `driver.ts:502-505`, `:733`: zaraz po jedynej powtórce zdarzeń opuszczenia panel wciąż w DOM liczy się jako nieudane zamknięcie bez okresu łaski (Netflix potrzebuje ok. 1,2 s, `CLOSE_MS`); ↓ w tym oknie ringuje znikający panel. Przypięte testem „↓ right after the repeat takes the panel back”.
- **R2-F5 (minor; niesprawdzone na żywo)** `driver.ts:490`: panel, który driver poprosił o zamknięcie, a który naprawdę zostaje (np. pod fizycznym kursorem), jest ignorowany bez terminu; strzałki i OK sterują wideo pod nim do ↓.
- **R2-F6 (minor; potwierdzone)** `check-netflix-pause.ps1:339-351`: równe id i nieznana długość po którejś stronie daje `same` i seek na pozycję z kroku 2; jeśli `getMovieId` zwraca id serialu, inny odcinek bez odczytu długości zostałby przesunięty. Wąskie.
- **R2-F7 (minor)** `BrowserHost.Transport.cs:25`: `noSession` w zbiorze „strona nieosiągnięta”, choć adoptowana aplikacja zawsze ma sesję; utracona sesja w oknie idzie na info. Do tego zamiana prawdziwego wyniku (`noChannel`/`noRuntime`/`sendFailed`) na `adoptionPending` gubi diagnostykę (`:221`, `:255`, `:299`, `:359`).
- **R2-F8 (minor)** `Orchestrator.cs:362-369`: `AdoptionPending` nie wygasa sama; ścieżka hosta kończąca się `cdpReconnectFailed` (`BrowserHost.Document.cs:182`, poziom error) zostawia flagę, więc późniejsze odrzucenia idą na info. To DW-190.
- **R2-F9 (minor)** `OrchestratorLoop.cs:196`, `:227`: poziom wybierany porównaniem napisu `reason`, nie flagą jak `AppFailed`; zamknięcie zwolnione przez `OnLiveFailure("cdpLost")` w oknie loguje `warn`.
- **R2-F10 (minor; niesprawdzone)** `Orchestrator.Attach.cs:47-77`: kafelek uruchomiony przed `AppWindowAttached` sondy nie dostaje flagi, więc odrzucenia w oknie znów idą na `warn`. Zależy od ścieżki uruchomienia hosta, której przegląd nie czytał; do obserwacji w S29–S31.
- **R2-F11 (minor)** `check-netflix-pause.ps1:491-493`: próbka po pauzie w drodze powrotu innego odcinka nie jest sprawdzana pod `onWatch`/`view`.
- **R2-F12 (minor, dokumentacja; potwierdzone)** `Orchestrator.cs:365`, `BrowserHost.cs:158-159`, `OrchestratorAdoptionPendingTests.cs:9-12`: komentarze mówią, że flaga idzie tylko w `SendPageAction` i `SendPagePrepareClose`; idzie też w `SendPageBack` i `SendPagePause` (DW-189).
- **R2-F13 (drobne)** `watch-panel.test.ts:22-23` przepisuje stałe czasu zamiast je importować; przypadek samotestu `title id` zgłasza problem bez `node` w PATH (`check-netflix-pause.ps1:982-984`; na świeżym klonie UM760 `-SelfTest` może dać kod różny od 0 z powodu środowiska); odstępy w `:1448`, `:2300`; `AudioManagerCache.cs:72` trzyma `item(index)` poza strażnikiem urządzenia (jak stary kod, nie nowe).

### Proces rundy

- **R2-P1** Metadane planów znów się rozjeżdżają (F4.4 rundy 1): frontmatter `deferred` w 12.12 wymienia tylko DW-189 (już done), bez DW-190–DW-192; w 12.13 `deferred: []` przy DW-196/DW-197; jedno odroczenie 12.14 (`medium (unverified)`) bez wpisu DW.
- **R2-P2** Łatki kodu z sesji Review (`c87165a`, `aa60eda`) bez ponownego przeglądu; w obu planach zapisane.
- **R2-P3** 12.11 i 12.14 bez niezależnego przeglądu (risk medium, zgodne z dzisiejszą praktyką; A6 rundy 1 dotyczyło risk high, który 12.12 miał).
- **R2-P4** Żywy D-pad 12.14 (`-012606`) był sprzed łatek przeglądu w budowie i nie został powtórzony; łatki są pokryte przez Vitest.
- **R2-P5** Konto Netflix: runda nie zmieniła wyboru na koncie ani pozycji poza tym, co robi smoke tej sesji (ok. 1 s na pierwszej karcie na przebieg).
- **R2-P6** Poprawka obserwacji F4.7 rundy 1: port 9222 trzyma sam Nimbalyst (2026-11-11: pid 9068, `Nimbalyst.exe`); pid 1752 z 2026-11-10 to najpewniej wcześniejsza instancja Nimbalysta. Nie jest to osierocony kiosk; `netflix` używa 9224.
- **R2-P7** Język: nowe komentarze rundy po angielsku; dwa istniejące polskie komentarze dostały angielskie zdanie (`OrchestratorLoop.cs:179`, `BrowserHostTests.Support.cs:262`): mieszane, zgodnie z regułą „istniejący tekst się nie przepisuje”. Accept.

## R2 Behavior verification

- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-smoke.ps1 -Publish` na `master` `d3f4d6e`, UM760, 2026-11-11 08:24–08:25Z: **kod 0, `VERDICT PASS`**, dowód `%LOCALAPPDATA%\MediaStation\logs\smoke-evidence-20261111-082414`, exe sha256 `A485793FE59BF595903B02A0AF688F36AEE0DB37086197D777ED152D5E226FBD`. Uzasadnienie przebiegu: 12.12 zmieniło komendy `action`/`pause`/`back`/`prepareClose` (`AppCommands.cs`) i `SmokeFlow.cs`, a żaden plan rundy nie uruchomił smoke. Kroki: złe argumenty kod 2; `smoke-check-absent` i `moonlight-pc` kod 8; przy żywej instancji (pid 5408) kod 3 i 2; przebieg żywy 1: kod 0, 23,7 s, `profileGate: shown`, `keySystem com.microsoft.playready.recommendation.3000`, `maxHeight 1080`; przebieg żywy 2: kod 0, 17,7 s, `profileGate: skipped`. Brak `warn`/`error` w logu MediaStation (asercja kontroli). Przed: `foreground.lock` brak, 9224 wolny, brak procesu MediaStation; po: brak procesu MediaStation i kiosku Edge z profilu MediaStation.
- Testy jednostkowe i samotesty uruchomione w tej rundzie: patrz nagłówek rundy 2. Pełne `dotnet test` z planów: 3016/3016 (12.11, 12.13); web 1958 (12.14).
- Nieuruchamiane: kontrola pauzy (DW-166), utrata urządzenia, żywa adopcja na profilu `netflix`, panel w zminimalizowanym kiosku. Te ścieżki mają tylko symulator/Vitest; pierwszy żywy dowód da odbiór (S2, S29–S31, S42, J5/W8).

## R2 Previous-retro follow-through

Poprzednie retro to runda 1 tego pliku (Action items niżej). Retro epiki 7 rozliczone w rundzie 1; zmiany od tamtej chwili w A8.

| Pozycja rundy 1 | Właściciel | Wylądowała? | Źródło |
|---|---|---|---|
| N1 AudioRouter: porzucenie z HRESULT, dedupe (sesja, msg), test kolejności skanu | Sofia → build | Tak | 12.11, `58bcedd`; tabela wyżej |
| N2 zamknięcie/restart/klawisze w oknie `hello` na info | Sofia → build | Tak (bez Back: DW-192) | 12.12, `70dd1f2`, `c87165a` |
| N3 krok 9c2: długość bez zaokrąglenia, drugi klucz, pozycja innego odcinka | Sofia → build | Tak (bez żywego przebiegu) | 12.13, `2f9fd66`, `aa60eda` |
| N4 panel po nieudanym zamknięciu poza ringiem, Back przechodzi; termin `panelDismiss` | Sofia → build | Tak (bez żywej ścieżki nieudanego zamknięcia) | 12.14, `301d958` |
| A1 brief bez operacji zasilania/ekranu | Orchestrator, Build lead | Częściowo | w planach rundy (12.12 l.40, 12.14 l.41, 12.11 l.54); nie w `build-lead.md` |
| A2 `-SelfTest` pauzy i home-s10 w merge checks | Orchestrator / Smithy | Nie | `_bmad/custom/fp-orchestrator.toml` bez zmian; 12.13 uruchomił samotest ręcznie |
| A3 rekoncyliacja Done when 3 | Sofia przy zamknięciu | Nie (jeszcze) | zamknięcie się nie odbyło |
| A4 rejestr i plany (DW-137, odroczenia 12.8, F2.7–F2.20) | Sofia przy zamknięciu | Nie (jeszcze); F2.18, F2.19 zamknięte przez 12.14 i 12.12 | dryf metadanych wrócił (R2-P1) |
| A5 jedna reguła zmian AD w budowach | Orchestrator, Winston | Nie | runda nie edytowała architektury, zmianę AD skierowała do Winstona (DW-188) |
| A6 niezależny przegląd dla risk high | Orchestrator | Tak w praktyce | 12.12 (Notes wpisu l.74); nie zapisane w `build-lead.md` |
| A7 nowe komentarze po angielsku | Build lead | Tak | R2-P7 |
| A8 niewylądowane A13/A24/A28 retro epiki 7 | Orchestrator / Smithy | Nie | `git diff 985c2cc d3f4d6e -- _bmad .agents AGENTS.md` pusty |

## R2 Action items

### Remediacja przed odbiorem

**Brak.** Próg rundy 2 jest wysoki (epika miała już jedną rundę): wraca do budowy tylko to, co prawdopodobnie obleje scenariusz odbioru albo zaszkodzi kontu. Żadne ustalenie R2-F1–R2-F13 go nie spełnia: N1–N4 są zamknięte, R2-F1 to luka ochrony przed regresją przy poprawnym dziś kodzie, R2-F3 jest ograniczone do 5 s i sprawdzane w S2 (DW-197), a DW-192 jest decyzją Orchestratora do planu odbioru.

### Do rejestru i procesu (proponowane; właściciel w nawiasie)

- **B1 (Sofia przy zamknięciu)** R2-F1–R2-F13 do rejestru jako DW albo Update istniejących (R2-F3 → DW-197, R2-F8 → DW-190, R2-F1 razem z A2); poprawić frontmatter `deferred` 12.12 i 12.13, dać DW odroczeniu 12.14 (R2-P1).
- **B2 (Orchestrator / Smithy)** A2 nadal otwarte i teraz pilniejsze: `check-netflix-pause.ps1` urósł o +381/−41 w 12.13 i jego jedyna ochrona to samotest uruchamiany ręcznie. Dopisać do `merge_checks` `-SelfTest` w PS 5.1 i 7 dla `check-netflix-pause.ps1` i `check-home-s10.ps1`; przy tym przypadek `title id` ma być „nie dotyczy” bez `node` (R2-F13).
- **B3 (Orchestrator)** Łatki kodu z sesji Review dostają krótkie ponowne sprawdzenie (jedna soczewka na diff łatki) przed merge (R2-P2).
- **B4 (Winston, przy zamknięciu)** DW-188 (`adoptionPending` w AD-14/AD-7) razem z DW-176 z rundy 1.
- Pozostałe lekcje rundy 1 (A1, A3–A6, A8) bez zmian, z właścicielami jak niżej.

## R2 Decision records

Headless: tylko propozycje, żaden plik nie został napisany.

1. **Kontrola pauzy przy innym odcinku w kroku 9c2: id odcinka jako klucz, długość z pełną precyzją jako zapas, i własna droga powrotu (`kept`/`restore`/`unknown`) zamiast pozycji z kroku 2**; plan 12.13 (l.82-87, przegląd l.91), commity `2f9fd66`, `aa60eda`; miejsce: obok `tools/check-netflix-pause.ps1`. Zastępuje propozycję 3 rundy 1 (DW-183). Powód z planu: karta postępu serialu prowadzi do serialu, a Netflix sam wybiera odcinek; pomiar i przywrócenie zamiast pauzy przed odtworzeniem, bo pauza przed pierwszą klatką nie daje długości ani pozycji. Zatwierdzone: nie (headless).
2. **Model nieudanego zamknięcia panelu: panel, o którego zamknięcie driver prosił, jest poza ringiem, dopóki jest w DOM, z jedną powtórką zdarzeń opuszczenia i terminem `panelDismiss` liczonym w czasie widocznej strony**; plan 12.14 (l.105, l.107), commit `301d958`; miejsce: obok `web/page/drivers/netflix/driver.ts`, razem z propozycją 1 rundy 1 (niezaufane zdarzenia DOM). Powód z planu: zminimalizowany kiosk dławi rAF i przejścia, więc zegar ścienny daje fałszywe terminy. Zatwierdzone: nie (headless).
3. Sygnał `AdoptionPending` w poleceniach (12.12) nie jest proponowany jako ADR: należy do poprawki AD-14/AD-7 (DW-188).

## R2 Acceptance verdict

**accepted-with-open-items** (werdykt maszynowy, kryteria `declared`: R1–R6 i Done when 1–5 pliku epiki; 14/14 wpisów skończonych, `pending_tickets` puste).

- Spełnione w dowodach: R1 smoke na końcowym kodzie (`smoke-evidence-20261111-082414`, dwa kolejne przebiegi żywe kod 0, bramka profilu pokazana), R1 nazwa ekranu i kroku, R3 `/watch` z adresu, R6 zbudowane z żywym D-padem; remediacja N1–N4 zamknięta w kodzie i testach (R4, R2 hosta, R1 kontroli pauzy, R6 panelu).
- Otwarte, z właścicielem w odbiorze: drugi przebieg kontroli pauzy na końcowym kodzie i pierwszy żywy przebieg drogi powrotu innego odcinka (S2; DW-166, DW-196, DW-197); R2 na zalogowanym profilu `netflix` ze znanym `warn backTimeout` przy Back (S29–S31, DW-192); R4 w wieczornym logu i wyciszenie prawdziwej sesji po utracie urządzenia (S42, DW-195); panel w zminimalizowanym kiosku i W4 (J5/W8, DW-181); Vitest dla pozycji po wybudzeniu i dla R5 bez mutacji (A3, S27, S9, DW-84).
- Done when 5 to odbiór użytkownika na UM760: ten werdykt go nie zastępuje. Tylko „accepted” użytkownika pozwala Sofii zamknąć epikę.

## R2 Lista odbioru (dla `fp-acceptance`, UM760; zastępuje listę z rundy 1)

- **S1** smoke: bramka profilu `shown` i `skipped` (oba stany były w obu przebiegach smoke retro).
- **S2** drugi przebieg `check-netflix-pause.ps1` na końcowym kodzie (Done when 1). Zanotować pozycję na ekranie przed i po; odczytać rekord `browse-title` (`chosenLength`, `openLength`, `byId`, `sameId`, `other`) i drogę powrotu innego odcinka (`kept`/`restore`/`unknown`) dla DW-196 i DW-197 (Notes epiki z `d3f4d6e`). Na `limit` (drugi ekran planu): nie dotyczy, nie porażka.
- **S9** z oknem logu od wejścia w pole do wyników (DW-158, DW-84); obserwacja `pageScreen` na prawdziwym `limit`, gdy wystąpi.
- **S27** z zanotowaniem pozycji na ekranie przed OK.
- **S29–S31** na zalogowanym profilu `netflix` z pilotem: po adopcji kiosku na stronie nowej karty OK na kafelku daje stronę startową Netflixa, odcinek wraca przez „Kontynuuj oglądanie”. Zamknięcie, restart, klawisz, Home i pauza w oknie przed `hello` dają `info … adoptionPending`. **Znane ostrzeżenie (DW-192)**: Back w tym oknie daje `warn backTimeout` i Home po terminie; dozwolone w planie, użytkownik może to uchylić. Do obserwacji R2-F10 (kafelek uruchomiony przed sondą). Plus restart z menu po adopcji bez `hello` (12.7).
- **S42** wieczór bez `warn` poza dozwolonymi; znikający hub USB daje `info audioSessionInvalidated`, a po nim reguła wycisza prawdziwą sesję na nowym backendzie (pierwszy żywy dowód N1); odczytać inne HRESULT-y w `audioSessionFailed` (DW-195). Nie używać `SC_MONITORPOWER` (Modern Standby).
- **J5** („Napisy do oryginału”: ↓ panel, ↓ do polskich napisów, OK, Back, oglądanie dalej) z W6 i **W8**: Home przy otwartym panelu, powrót — brak ringu na panelu, OK wznawia, Back działa jak poza panelem (pierwszy żywy dowód N4); Alt+Tab przy otwartym panelu. Krok 3 to pierwszy żywy wybór niezaufanym kliknięciem (W4, DW-181). Do oceny: biała ramka Netflixa obok ringu (DW-177), ↓ przy schowanych kontrolkach na tytule bez przycisku pominięcia (DW-178), ↓ zaraz po Back (R2-F4: ring może mignąć).
- **Decyzje do użytkownika**: DW-161 (OK na `browse` bez kart nic nie robi); konto do 4,5 s dalej po kontroli pauzy (12.2) i do 5 s dla innego odcinka (12.13, R2-F3); DW-192 jako dozwolone ostrzeżenie.
- **Gdy wystąpią** (brak okazji = nie dotyczy): następny odcinek w tym samym dokumencie (DW-171), błąd odtwarzania, `limit`, koniec odcinka (DW-172, DW-100, DW-101, DW-86), pozostałe profile i PIN (DW-87, DW-88), ekrany przerywające na `watch` (DW-130–DW-134), TV zamiast monitora (DW-40).
- **Reguły planu odbioru**: DW-157 (`loginGap` w S3), DW-158 (okna logu i `fill`).
- **Porządki i zatwierdzenia użytkownika**: A26 retro epiki 7 (`%LOCALAPPDATA%\MediaStation\bug23`, `%TEMP%\ms-ctrl`, `apps.json` na ALDER); propozycje ADR: trzy z retro epiki 7 (A27), propozycje 1–2 rundy 1 i 1–2 rundy 2 (propozycja 3 rundy 1 zastąpiona propozycją 1 rundy 2).

## R2 Decyzje `(auto)` rundy

- Sofia 2026-11-10 (`985c2cc`): cztery wpisy 12.11–12.14 z N1–N4; 12.12 risk high z obowiązkowym niezależnym przeglądem i sygnałem niesionym w poleceniu; 12.11 bez żywej utraty urządzenia (nie dotyczy); 12.14 mechanizm wybiera budowa; 12.13 kryteria i verify z N3, bez żywego przebiegu pauzy.
- Budowa 12.12 2026-11-10: flaga obejmuje każdą adopcję `web` do `PageSessionReady`, nie tylko dokument obcy; `reason` zastąpiony przez `adoptionPending`; pola bez wartości domyślnej, także `CloseResolved.AppFailed` (F2.19).
- Build lead 2026-11-11 (`723c405`): zakres 12.12 poszerzony o Home i Back (DW-189).
- Budowa 12.14 2026-11-11: panel poza ringiem bez terminu, jedna powtórka, Back przechodzi; termin `panelDismiss` 5000 ms widocznej strony; nasłuch `visibilitychange`.
- Budowa 12.11 2026-11-11: porzucenie backendu w każdym sweepie z utratą; znaczniki per (klucz, msg) i per utrata; `AudioManagerCache.Scan` bez COM; AD-5 bez zmian.
- Budowa 12.13 2026-11-11 i przegląd: id odcinka jako klucz, długość z pełną precyzją i tolerancja 0,5 s; pomiar i droga powrotu (`kept`/`restore`/`unknown`) zamiast pauzy przed odtworzeniem; awaryjny powrót w `finally` tylko przy `restore`.
- Orchestrator 2026-11-11: DW-192 do planu odbioru, nie remediacja; najwyżej jeden smoke, bez kontroli pauzy.
- To retro 2026-11-11: jeden `check-smoke.ps1 -Publish` uruchomiony (12.12 dotknęło komend smoke); zero remediacji; R2-F1–R2-F13 do rejestru.

## R2 Open questions

- Czy DW-192 zostaje dozwolonym ostrzeżeniem po odbiorze, czy idzie do kolejnej epiki: użytkownik w S29–S31.
- Czy `getMovieId()` sesji `watch…` zwraca id odcinka, czy serialu (R2-F6): rozstrzygnie rekord `browse-title` w S2.
- Czy B2 (samotest pauzy w merge checks) idzie przed `epic-osk`, która znów zmienia driver i może dotknąć kontroli: Orchestrator.

## R2 Assumptions

- Epika z wywołania (`-H` z folderem) → `status <folder>`: 14 wierszy, `pending_tickets` puste. Istniejący plik retro wczytany i uzgodniony z bieżącymi dowodami; runda 1 zostaje jako zapis, runda 2 ustala stan.
- Zakres 12.13 do HEAD `d3f4d6e` (wywnioskowany; ostatni commit rundy).
- Jeden przebieg smoke uznany za potrzebny do werdyktu, bo 12.12 zmieniło komendy, których używa `SmokeFlow`, a żaden plan rundy smoke nie uruchomił (decyzja tej sesji, w ramach zgody Orchestratora).
- Próg remediacji rundy 2: tylko to, co prawdopodobnie obleje scenariusz odbioru albo zaszkodzi kontu; R2-F1 i R2-F3 ocenione poniżej progu (R2-F1: poprawny dziś kod; R2-F3: ograniczone 5 s i sprawdzane w S2).
- Testy jednostkowe uruchomione w kopii `git archive`, żeby nie ruszać `bin/` repo w czasie smoke; jeden fałszywy czerwony z brakującego `web/package.json` w kopii, po dołożeniu zielony.
- Ustalenia R2-F5, R2-F7, R2-F9, R2-F10, R2-F11, R2-F13 to raporty soczewek bez ponownego odczytu źródła tutaj; idą do rejestru, żaden action item na nich nie stoi. R2-F1, R2-F2, R2-F3, R2-F6, R2-F12, N1 i DW-192 potwierdzone w źródle na `d3f4d6e`.
- Werdykt maszynowy bez decyzji człowieka; odbiór użytkownika go nadpisuje.

---

# Runda 1: wpisy 12.1–12.10 (2026-11-10)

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
