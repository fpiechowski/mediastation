---
epic: epic-netflix-dpad
date: 2026-11-05
verdict: rejected
criteria: declared
headless: true
---

# Retrospektywa: epic-netflix-dpad

Maszyna: **UM760** (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`; `tickets.py`, git, `git_evidence.py`, testy i typecheck uruchomione tu).

To jest werdykt maszynowy retrospektywy, nie odbiór użytkownika. Odbiór całej epiki na UM760 prowadzi `fp-acceptance`, a epikę zamyka Sofia dopiero po „accepted” użytkownika (AGENTS.md).

## Epic summary

- **Epika:** `epic-netflix-dpad` (id 7, CAP-8), folder `_bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/`.
- **Tickety:** 25, wszystkie `status: done`, `state: done` (`tickets.py status`). Żaden nie stoi na `built`. `pending_tickets`: pusta lista. Żaden wpis nie ma `hitl = true`.
- **Run pętli:** `20261030-192216-3b4d` (2026-10-30 – 2026-11-05).

| Ref | Tytuł (skrót) | Zakres (baseline → koniec) | Commity bez merge'a |
|---|---|---|---|
| 7.1 | Start pomiaru pauzy | `075b893..cefed12` | 1 |
| 7.2 | Podział BrowserHost na pliki | `cefed12..59684f0` | 2 (w tym `.codex/` w `.gitignore`) |
| 7.3 | Most po podmianie dokumentu (DW-56) | `59684f0..a52d76e` | 1 |
| 7.4 | Transport bez `Runtime.enable` | `a52d76e..b0b0b20` | 2 (w tym limit sesji 90 → 240) |
| 7.5 | Harness bez `web` (DW-58) | `b0b0b20..643b71f` | 2 |
| 7.6 | Action → strona | `643b71f..f59c2a9` | 1 |
| 7.7 | Tracer D-pad na `/browse` | `f59c2a9..2ccaead` | 1 |
| 7.8 | Rozpoznanie ekranów | `2ccaead..cc08d34` | 1 |
| 7.9 | Silnik fokusu | `cc08d34..718f47f` | 1 |
| 7.10 | Nagłówek, wyszukiwanie, wyniki | `718f47f..363b072` | 1 |
| 7.11 | Profil bez wyboru, `limit`, `error` | `363b072..e523083` | 1 |
| 7.12 | Back jak na TV | `e523083..cc8f832` | 1 |
| 7.13 | Klawisze na `/watch` | `cc8f832..fa02bc6` | 1 |
| 7.14 | Pominięcie czołówki, następny odcinek | `fa02bc6..60e23fb` | 1 |
| 7.15 | Fakty `playback` | `60e23fb..897718c` | 1 |
| 7.16 | Pierwszy plan (DW-60, DW-61) | `897718c..49cf19d` | 1 |
| 7.17 | Pauza przy każdym opuszczeniu | `49cf19d..460e880` | 1 |
| 7.18 | `page-error` → reload | `460e880..76a9d18` | 1 |
| 7.19 | `prepareClose` | `76a9d18..046b943` | 1 |
| 7.20 | `textFocus` i `osk` | `046b943..5472029` | 1 |
| 7.21 | Tytuł w kafelku w tle | `5472029..ce1d4ac` | 1 |
| 7.22 | Tryb `--smoke` | `ce1d4ac..89329eb` | 5 (w tym 3 commity decyzji 7.23 i AGENTS.md) |
| 7.23 | `--smoke netflix` | `89329eb..ea50279` | 1 |
| 7.24 | Wynik pomiaru pauzy | `ea50279..0fab374` | 1 |
| 7.25 | Refactor sweep | `0fab374..debfcd8` (koniec wywnioskowany: `HEAD`) | 1 |

Kolejność baseline'ów zgadza się z kolejnością wierszy; każdy baseline to merge poprzedniego wpisu, więc zakresy są rozłączne. Cały zakres `075b893..debfcd8`: 57 commitów, 25 merge'y, `merges_measured` 25 (pełny pomiar), 250 ścieżek; w `src/` i `web/page/` 112 plików, +20 180 / −2 226. Trzy commity decyzji 7.23 leżą w zakresie 7.22, bo powstały między próbami 7.23 na `master`.

**Inwentarz dowodów.**
- Plik epiki, 25 planów (każdy z Verification, Auto Run Result i zapisem review), 2 pliki story (7.2, 7.3), `tickets.toml`: dostępne.
- `git_evidence.py` dla 25 zakresów i całości: wyniki w scratchpadzie sesji, kod 0.
- Journal i logi pętli `.bmad-loop/runs/20261030-192216-3b4d/` (`journal.jsonl`, `ATTENTION`): dostępne, użyte do lekcji procesowych.
- Rejestr `deferred-work.md` (DW-64 … DW-125 powstały lub zmieniły się w tej epice): dostępny.
- Poprzednia retro: `epic-browserhost/epic-browserhost-retrospective.md`: dostępna.
- Brak: dowodów żywych kontroli D-pada po 7.20 (ostatni przebieg `check-netflix-dpad.ps1` to `netflix-dpad-evidence-20261101-120708`); retro nie uruchamiała kontroli na prawdziwym koncie Netflixa (zob. Behavior verification).

## Findings

### Spec-to-implementation reconciliation

**F1 — R2 nie jest wykazane na żywo: kontrola D-pada oblewa kroki 5–7 od wpisu 14 do końca epiki.** `[high]`
- Źródła: plan 7.14 (`story-na-watch-ok-pomija-…-plan.md:161,185-186`: kod 1, krok 5, `right-8` idx −1, `onScreen false`); plan 7.20 (`story-strona-zgasza-textfocus-…-plan.md:297,355`: ta sama lista problemów `right-settled`, `left-1`, `left-4`, `left-7`, `held arrow`, 3× `modal-closed` w przebiegach `063307`…`120708`); `deferred-work.md` DW-94 (`high`, open) i DW-96 (`high`, open); plan 7.25 (`story-refactor-sweep-plan.md:64,316`: odrzucone jako „needs a new entry”).
- R2 wymaga ruchu fokusu po rzędach, także przy trzymanej strzałce, i fokusu nie wychodzącego poza modal; to dokładnie kroki 5–7. Na rzędzie `progress-card` (kontynuuj oglądanie) ring wychodzi poza ekran. Przyczyna nie jest ustalona (DW-94 podejrzewa `sideways` w `web/page/runtime/focus.ts` albo stan konta). Po 7.20 `focus.ts` i driver się nie zmieniły (`git diff --stat 5472029..HEAD -- web/page/runtime/focus.ts web/page/drivers/netflix/` puste), więc ten stan opisuje kod końcowy.
- Skutek uboczny (DW-96): przez wpisy 7.14–7.20 kod wyjścia kontroli nie mógł pokazać regresji; wpisy porównywały ręcznie listy problemów.
- Dyspozycja: **fix now** (nowy wpis przed epic-osk). Lekcja: znany czerwony krok żywej kontroli trzeba jawnie wyłączyć z werdyktu z odsyłaczem do DW, żeby kod wyjścia dalej był bramką regresji.

**F2 — DW-93: na `/watch` nie ma drogi z pilota przez ekrany przerywające („Czy nadal oglądasz?”, koniec serialu).** `[medium]`
- Źródło: `deferred-work.md` DW-93 (open); odrzucone w sweepie jako zmiana zachowania (plan 7.25:64).
- Done when 5 mówi „cały wieczór … D-padem bez trybu myszy”; „Czy nadal oglądasz?” pojawia się właśnie wieczorem. Dyspozycja: **defer** do decyzji użytkownika przed odbiorem (w zakresie Done when 5 albo poza nim).

**F3 — DW-72: AD-10 („Adopcja”) opisuje pytanie stroną i jeden `Page.reload` na `null`, a żaden wpis tego nie zbudował.** `[medium]`
- Źródło: DW-72 (open), `architecture-mediastation.md:85` (reguła reloadu przy adopcji).
- Spine opisuje zachowanie, którego kod nie ma. Dyspozycja: **defer**; rekoncyliacja: nowy wpis albo zawężenie AD-10 (Winston).

**F4 — DW-118: kafelek po wyjściu z `/watch` na `/browse` z podglądem mówi „W tle · <tytuł>, wstrzymane”, choć nic nie jest wstrzymane.** `[medium]`, styk 7.17 × 7.21
- Sprawdzone w kodzie przez retro: `Orchestrator.Leave.cs:104` kasuje tytuł tylko przy `Position is null`, a `pause.ts:101` zwraca pozycję podglądu, gdy jakiekolwiek `<video>` istnieje. Wniosek z kodu, niewywołany na żywo.
- To defekt na granicy dwóch ticketów, którego żadna sesja nie widziała w całości. Dyspozycja: **defer** do decyzji użytkownika przy odbiorze (poprawka wymaga nowego sygnału `screen` → Orchestrator, poza AD-7).

**F5 — Żywe dowody odesłane do odbioru.** `[medium]`
- R5: przycisk „Pomiń czołówkę” bez dowodu na żywo (DW-95, DW-97).
- R1: prawdziwy ekran `limit` niezmierzony (DW-86); zmierzony 1 z 4 profili (DW-87).
- R11: krok `profile` syntetycznym OK przeszedł na żywo raz (`smoke-evidence-20261105-185028`, run 1); w serii końcowej `190840` oba przebiegi `profileGate: skipped` (plan 7.23, Auto Run Result). Decyzja użytkownika z 2026-11-05 w Notes epiki to dopuszcza.
- R12: pauza 240 i 252 min trzymała (plan 7.24), ale pod koniec odcinka i z włączonym ekranem (DW-123).
- DW-89: bramka profili po restarcie przestała się rysować, przyczyna nieznana.
- Dyspozycja: **defer** do `fp-acceptance` (lista w A5).

**F6 — Plik epiki ma nieaktualne „Open question”.** `[low]`
- Notes: „pauza wielogodzinna” i „czy kopia profilu odtwarza Netflixa w runnerze wpisu 1”. Obie rozstrzygnął 7.24 (wynik zgodny z AD-5, pełny przebieg 2026-10-30 22:28 – 2026-10-31 06:45 UTC), a plan 7.24 (Ryzyka) zapisuje, że workflow nie pozwolił mu edytować pliku epiki.
- Dyspozycja: **spec reconciliation** (Sofia).

### Architecture delta

**F7 — Ograniczenia architektury trzymały się przez całą epikę (pozytyw).**
- Każdy literał metody CDP w `src/` (`Page.enable`, `navigate`, `addScriptToEvaluateOnNewDocument`, `reload`, `getFrameTree`, `Runtime.addBinding`, `evaluate`, `Input.dispatchKeyEvent`, `Browser.getVersion`) jest na liście AD-1 albo w jej poprawkach z tej epiki (`architecture-mediastation.md:83-87`). `Runtime.enable` występuje tylko w strażniku `CdpSession.ForbiddenMethods` (`CdpSession.cs:40`) i w komentarzach.
- Driver nie używa `window.__*` (grep po `web/page/drivers` bez trafień poza testami); w C# nie ma logiki Netflixa (jedyne trafienie: komentarz o ścieżkach w `BrowserLaunch.cs:29`).
- Decyzje tej epiki (transport `Runtime.evaluate`, cichy reload z DW-56, zamknięta lista `TrustedKeys`, `reloadPaused`, trzymanie pauzy `holdsPause`, `media`/EME, `profileGate`) są zapisane w spine'ie (AD-1, AD-5, AD-7, AD-10, AD-13).
- Dyspozycja: accept.

### God-class / size growth

**F8 — Kod produktu się rozłożył; skrypty kontroli urosły.** `[medium]`
- Produkt: 7.2 rozdzielił `BrowserHost.cs` (−1 467 net) i `BrowserHostTests.cs` (−3 879 net) na pliki tematyczne; największy plik w `Hosts/Browser` ma dziś 382 linie (`CdpSession.cs`). Orchestrator Core to 18 plików częściowych, razem 2 309 linii. Największy nowy plik Core: `Smoke/SmokeFlow.cs` (740 linii, +740 w epice), driver `web/page/drivers/netflix/driver.ts` 562 linie. Uzasadniony rozmiar; accept.
- Skrypty: `tools/check-netflix-dpad.ps1` 2 942 linie (+2 942 net), `tools/pause-measure.ps1` 1 918, `tools/check-netflix-pause.ps1` 1 878, `tools/check-home-s10.ps1` 1 832. `check-netflix-dpad.ps1` to dziś jeden skrypt z kilkunastoma krokami i ręcznym werdyktem (F1). Dyspozycja: **defer**, razem z F9.

### Duplication map

**F9 — Wspólny moduł skryptów kontroli nie powstał (A3 poprzedniej retro), a duplikacja urosła.** `[medium]`
- `tools/` nie ma żadnego `*.psm1`. Liczba plików z własną definicją: `Note` 19, `Wait-For` 18, `Get-RunEntries` 17, `Add-Jsonl` 14, `Send-Key` 12, `Set-Front` 12, `Stop-Profile` 12, `Save-Evidence` 9, `Wait-ForegroundLock` 7 (`grep "^function <nazwa>" tools/*.ps1`).
- Koszt jest już widoczny: 7.25 naprawiał 8 kopii `Get-RunEntries` (DW-92) i dodał `tools/check-run-entries.ps1` tylko po to, żeby testować kopie; DW-76 i DW-120 to ta sama luka DPI w kilku kopiach `Save-Evidence`.
- Dyspozycja: **defer** → story (powtórzenie A3).

### Diff-scope review (zawężony)

`bmad-review` nie był uruchomiony na całym diffie (ok. 20 tys. linii w `src/` i `web/page/`, plus ok. 15 tys. w `tools/`). Każdy z 25 planów ma własny zapis review w sesji (lensy blind-hunter, edge-case-hunter, verification-gap, intent-alignment) z Review Triage Log. Retro przejrzała ręcznie granice między ticketami:
- 7.17 × 7.21 (pauza a tytuł kafelka): potwierdza DW-118 (F4).
- 7.3 / 7.4 / 7.6 / 7.13 × AD-1 (zamknięta lista CDP): czysto (F7).
- 7.8–7.14 × AD-6 (driver tylko przez API PageRuntime): czysto (F7).
- Granice nieprzejrzane: 7.12 × 7.19 (Back na `root` a `prepareClose`), 7.16 × 7.17 (raport pierwszego planu a pauza przy przełączeniu z zewnątrz), 7.18 × 7.3 (reload `page-error` a cichy reload z DW-56; częściowo opisane w DW-69, done). Niesprawdzone, nie czyste.

### Lekcje procesowe (journal i logi runu `20261030-192216-3b4d`)

**P1 — Limit tokenów na story nic nie mówi.** 24 zdarzenia `token-budget-exceeded`, przekroczony przy każdym wpisie, od 2,06 mln (7.3) do 11,5 mln (7.17) ważonych tokenów przy limicie 2 mln (`journal.jsonl`, `ATTENTION`). Ostrzeżenie, którego nie da się odróżnić od normy, nie ostrzega.

**P2 — Limit sesji 90 min zabijał sesje.** `dev session timeout` przy 7.1, 7.3, 7.4, 7.5 (`ATTENTION`, 2026-10-30 20:52 – 2026-10-31 07:38), z `rollback-auto` po każdym. Po `b0b0b20` („raise bmad-loop session_timeout_min 90 to 240”) żadnego timeoutu. Zapisane w AGENTS.md („Resuming a `bmad-loop` run”). Zamknięte.

**P3 — 7.23 kosztował trzy eskalacje i jedno zaparkowanie.** Zaparkowanie na limicie tygodniowym (`Enter to confirm · Esc to cancel`), luka intencji przy pominiętej bramce profilu, dwa razy `check-smoke.ps1` kod 1 (`journal.jsonl`, `story-escalated` ×4). Rozwiązało to dopiero zdanie użytkownika z 2026-11-05 w Notes epiki. Lekcja: ticket, który zależy od stanu konta poza kontrolą (bramka profilu), potrzebuje z góry wyniku „stan nieodtwarzalny”.

**P4 — `review-skipped` przy 17 wpisach.** Osobna sesja review nie ruszyła (`review-not-recommended` ×17), ale każdy plan ma review z sesji dev. Nie jest to luka dowodowa, tylko zapis do odczytania przy kolejnej zmianie progu.

**P5 — Główne repo po epice nie przechodzi gołego `npm test`.** W tej retro `npx vitest run` w głównym checkoutcie padł na brak `jsdom` (stary `node_modules` po zmianie lockfile w 7.25), a `npm run typecheck` dał kod 2 bez `npm run contracts` (typy generowane nie są w repo). Po `npm ci` i `npm run contracts` oba przeszły. `[low]`

## Behavior verification

Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), 2026-11-05, na `HEAD` `debfcd8`:
- `dotnet test` (Debug): 2 687 / 2 687, 0 pominiętych, kod 0.
- `web`: `npm ci` kod 0; `npm run contracts` kod 0; `npm run typecheck` kod 0; `npx vitest run`: 39 plików, 1 536 / 1 536, kod 0. `git status` czysty po przebiegu.

Nieuruchomione przez retro, z powodem:
- Żywe kontrole Netflixa (`check-smoke.ps1`, `check-netflix-dpad.ps1`, `check-netflix-pause.ps1`) chodzą na prawdziwym koncie i zajmują ekran planu; retro bez nadzoru ich nie uruchamiała. Najświeższe dowody: `check-smoke.ps1 -Publish` kod 0, VERDICT PASS (`smoke-evidence-20261105-190840`, plan 7.23) na kodzie, do którego 7.24 dodał tylko dokumenty, a 7.25 komentarze w `src/` i zmiany w `tools/`; `check-netflix-dpad.ps1` kod 1 z krokami 5–7 (`netflix-dpad-evidence-20261101-120708`, plan 7.20) na kodzie fokusu bez późniejszych zmian.
- TV, uśpienie, dźwięk, fizyczny pilot: tylko odbiór użytkownika.

## Previous-retro follow-through

Źródło: `epic-browserhost/epic-browserhost-retrospective.md`, Action items.

| Pozycja (owner) | Wylądowała? | Dowód |
|---|---|---|
| A1 Zamknąć DW-52, 53, 54, 55, 57 (i DW-39) (Sofia) | tak | `deferred-work.md`: wszystkie `status: done 2026-10-30` |
| A2 Rozdzielić `BrowserHost.cs` i `BrowserHostTests.cs` przed tą epiką (Sofia → dev loop) | tak | wpis 7.2, `cefed12..59684f0`; `BrowserHost.cs` −1 467, `BrowserHostTests.cs` −3 879 net |
| A3 Wspólny moduł skryptów smoke (Sofia → dev loop) | nie | brak `tools/*.psm1`; duplikacja urosła (F9) |
| A4 Rozstrzygnąć DW-56 w AD-1/AD-10 (Winston) | tak | `architecture-mediastation.md:85,379` (decyzja 2026-10-30), wpis 7.3, DW-56 `done 2026-10-31` |
| A5 Odbiór epiki 6 na UM760 przez `fp-acceptance` (użytkownik) | tak | `tickets.py status`: `epic-browserhost` `status: done` |
| A6 Chronić commity ticketów przed cudzymi plikami (autor loopa) | tak | `ea35207` (`scm.isolation = "worktree"`), reguła w AGENTS.md |
| A7 Zapisywać koniec zakresu w planie albo journalu (narzędzia loopa) | brak dowodu | plany nadal mają tylko `baseline_revision`; zakresy tej retro dało się odtworzyć, bo każdy baseline to merge poprzedniego wpisu |
| Lekcja P2: długi run poza powłoką z limitem | tak | AGENTS.md, „Resuming a `bmad-loop` run” (commit w zakresie 7.22) |

## Action items

Wszystkie to propozycje; nic nie zostało zastosowane.

| ID | Typ | Pozycja | Źródło | Owner |
|---|---|---|---|---|
| A1 | Remediation (nowy wpis, przed epic-osk) | Naprawić ruch ringu na rzędzie `progress-card`, trzymaną strzałkę i zamykanie modalu tak, żeby `check-netflix-dpad.ps1` przeszedł kroki 5–7 (DW-94), i przywrócić kodowi wyjścia rolę bramki regresji (DW-96). | F1 | Sofia → dev loop |
| A2 | Decyzja zakresu | Rozstrzygnąć z użytkownikiem, czy ekrany przerywające na `/watch` (DW-93) należą do Done when 5; jeśli tak, wpis razem z A1. | F2 | Sofia + użytkownik |
| A3 | Spec reconciliation | AD-10 „Adopcja” a brak implementacji (DW-72): nowy wpis albo zawężenie tekstu AD-10. | F3 | Winston (`bmad-architecture`) → Sofia |
| A4 | Spec reconciliation | Zamknąć w Notes epiki dwa „Open question” rozstrzygnięte przez 7.24 i potwierdzić decyzję o `profileGate` z 2026-11-05. | F6, F5 | Sofia (`bmad-agent-po`) |
| A5 | Odbiór (użytkownik) | `fp-acceptance` na UM760 dla całej epiki, z punktami: kroki 5–7 D-pada po A1; Done when 5 na TV (z DW-40, DW-59, bug 23); DW-51; krok `profile` smoke przy pokazanej bramce i DW-89; „Pomiń czołówkę” (DW-95, DW-97); prawdziwe `limit`/`error` (DW-86) i inne profile (DW-87); pauza kilku godzin w środku odcinka przy wygaszonym TV (DW-123); DW-70, DW-73, DW-103–DW-106, DW-111; decyzja o DW-118. | F1–F5 | użytkownik |
| A6 | Remediation (story) | Wspólny moduł PowerShell dla skryptów `tools/check-*` (`Note`, `Wait-For`, `Get-RunEntries`, `Add-Jsonl`, `Send-Key`, `Set-Front`, `Stop-Profile`, `Save-Evidence`, `Wait-ForegroundLock`) i rozbicie `check-netflix-dpad.ps1` na kroki. Powtórzenie A3 z epiki 6. | F8, F9 | Sofia → dev loop |
| A7 | Proces | Znany czerwony krok żywej kontroli wyłączać jawnie z werdyktu (nazwany krok + DW), zamiast ręcznie porównywać listy problemów w każdym wpisie. | F1, DW-96 | `bmad-project-context` / Sofia |
| A8 | Proces | Skalibrować `limits.max_tokens_per_story` do realnego zużycia albo wyłączyć ostrzeżenie (przekroczone przy 24 z 25 wpisów). | P1 | autor loopa |
| A9 | Proces | Tickety zależne od stanu zewnętrznego konta piszą z góry, co jest wynikiem, gdy stanu nie da się odtworzyć. | P3 | Sofia (slicing) |
| A10 | Proces | Dopisać do AGENTS.md, że testy `web` w głównym checkoutcie wymagają `npm ci` po zmianie lockfile i `npm run contracts` przed `typecheck`. | P5 | `bmad-project-context` |

## Decision records

Sprawdzone decyzje z planów (transport `Runtime.evaluate` bez `Runtime.enable` w 7.4, cichy reload z DW-56 w 7.3, zamknięta lista `TrustedKeys` w 7.13, trzymanie pauzy `holdsPause` w 7.17, `reloadPaused` w 7.18, łatka EME i komunikat `media` w 7.23, smoke bez kroku `profile` w 7.23). Każda jest trudna do odwrócenia i wynika z kompromisu, ale każda jest już zapisana w spine'ie (AD-1:84-87, AD-5:139, AD-7, AD-10:379, AD-13:469-476), z planem i powodem. Żadna nie przechodzi testu „nic jej jeszcze nie zapisuje”. Nie proponuję rekordów; żaden plik nie został zapisany.

## Acceptance verdict

**rejected** (werdykt maszynowy, kryteria `declared`: Requirements R1–R17 i Done when 1–5 z pliku epiki).

- Wszystkie 25 wpisów skończone; `pending_tickets` puste, więc werdykt nie wynika z niedokończonej pracy.
- Spełnione w dowodach: R3, R4, R6, R7, R8, R9, R10, R13, R15, R16, R17 (testy jednostkowe i kontrole żywe w planach 7.3–7.21); R11 i Done when 2 (`check-smoke.ps1 -Publish` PASS na UM760, z krokiem `profile` na żywo raz); R12 i Done when 4 (240 i 252 min pauzy, bez change'u do architektury); Done when 1 (Vitest 1 536 / 1 536 na fixture'ach).
- **Niespełnione: R2.** Własna żywa kontrola epiki dla ruchu fokusu po rzędach, trzymanej strzałki i modalu oblewa kroki 5–7 na końcowym kodzie fokusu, a DW-94 i DW-96 (`high`) są otwarte i sweep odesłał je do nowego wpisu (F1). To otwarty, blokujący finding dla rdzenia CAP-8 i dla Done when 5.
- Częściowo wykazane, z odesłaniem do odbioru: R1 (prawdziwy `limit`), R5 (czołówka), R14 (DW-118), Done when 3 i 5 (TV, ucho, uśpienie).

Decyzja człowieka nadpisuje ten werdykt. Jeśli użytkownik przy odbiorze na UM760 uzna, że kroki 5–7 przechodzą na jego koncie (DW-94 wskazuje możliwy wpływ stanu konta) albo że A1 wolno odroczyć, werdykt może przejść w `accepted-with-open-items`. Bez takiej decyzji epika jest **nieodebrana**.

## Open questions

- Czy porażka kroków 5–7 wynika z silnika fokusu, czy ze stanu konta (rząd 0 zmienił się ze `standard-card` w `progress-card` po 22 s gry, DW-94)? Od tego zależy, czy A1 to zmiana w `focus.ts`, czy w kontroli.
- Czy „Czy nadal oglądasz?” (DW-93) jest częścią „całego wieczoru” z Done when 5?
- Czy DW-118 (tytuł przy podglądzie) jest do przyjęcia w MVP, czy wymaga sygnału `screen` → Orchestrator (zmiana AD-7)?
- Czy `profileGate: skipped` jako zaliczony smoke (decyzja z 2026-11-05) zostaje — Sofia ma to potwierdzić przy odbiorze.

## Assumptions

- Epika z wywołania `-H epic-netflix-dpad`, dopasowana po `slug` w `tickets.py status`; folder z `epic_file` dla `find 7.1`.
- `pending_tickets` puste; żaden wpis nie stoi na `built`.
- Koniec ostatniego zakresu (7.25) wywnioskowany jako `HEAD` `debfcd8`; po nim nie ma commitów.
- Werdykt **rejected** wydany bez decyzji człowieka, na podstawie F1 (R2 niewykazane na żywo, DW-94 i DW-96 `high` otwarte).
- Żywe kontrole Netflixa nieuruchomione przez retro (prawdziwe konto, bez nadzoru); użyte dowody z planów 7.20 i 7.23, przy kodzie bez późniejszych zmian w odpowiednich ścieżkach.
- `bmad-review` nieuruchomiony na całym diffie; zawężenie opisane w „Diff-scope review”.
- Faza dyskusji zespołu pominięta (tryb headless).
- Wszystkie action items A1–A10 i brak rekordów decyzji to propozycje bez zgody użytkownika.
- `npm ci` i `npm run contracts` w głównym checkoutcie zmieniły tylko pliki ignorowane przez git (`node_modules`, typy generowane).
