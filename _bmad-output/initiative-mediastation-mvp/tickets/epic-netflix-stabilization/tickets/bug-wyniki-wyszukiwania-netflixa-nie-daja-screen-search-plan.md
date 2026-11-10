---
title: 'Wyniki wyszukiwania a `screen search`: odczyt S9–S11 w szerszym oknie i żywy krok 11 kontroli D-pada (AC4)'
type: 'bugfix'
ticket: '8'
created: '2026-11-10'
status: 'built'
baseline_revision: '0c34cdae19305c654545aa27ad9ff837296382c8'
route: 'oneshot'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/AGENTS.md'
warnings: []
deferred:
  - summary: >-
      Gałąź worktree `ticket/12.8-wyniki-wyszukiwania-netflixa-nie-daja-screen-search` ma 51 znaków slugu, ponad limit 50 z AGENTS.md (cięcie na granicy słowa dałoby `…-nie-daja-screen`).
    evidence: |-
      Slug tytułu ma 51 znaków; nazwę nadał Build lead przy starcie sesji, ta budowa jej nie zmienia, a zmiana nazwy przed scaleniem należy do Build leada.
    location: >-
      gałąź worktree rusty-mesa
    severity: low
  - summary: >-
      Nie wiadomo, kiedy padły słowa użytkownika z wiersza S9 („wszedł na stronę z wynikami”); gdyby dotyczyły chwili 17:43:58–17:44:01Z, strona mogła nie zgłosić `search` przy wynikach na ekranie.
    evidence: |-
      Log nie ma śladu wyników w oknie S9, a ta sama ścieżka w tym samym dokumencie i buildzie dała `search` 1,28 s po OK (na żywo 163 ms), więc to mało prawdopodobne. Rozstrzygnie zapis sesji odbioru epiki 7 z czasem tych słów (nie znaleziono go) albo powtórzenie S9 w odbiorze tej epiki z oknem logu od wejścia w pole do wyników.
    location: >-
      tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md, S9
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Problem:** W odbiorze epiki 7 (S9, UM760, `8a33bf6`) okno logu 17:41:01Z–17:44:50Z nie ma `pageScreen search`, choć użytkownik mówi, że był na wynikach wyszukiwania; jeśli strona nie zgłasza `search`, reguła Back i wejście `epic-osk` (J3) dostają zły ekran.

**Approach:** Najpierw rozstrzygnąć przyczynę na logu S9–S11 w szerszym oknie i jednym żywym przebiegu `tools/check-netflix-dpad.ps1` (krok 11: `/search` z wynikami → `pageScreen search`). Gdy log pokazuje, że S9 nie dotarło do wyników w swoim oknie, a te same wyniki dały `search`, kod się nie zmienia (AC4, zastępuje AC1–AC3), a dowód idzie do Implementation Notes; DW-84 i DW-158 dostają `Update`, obserwacje D-pada z Notes epiki dostają `Update` z przebiegu.

</intent-contract>

## Implementation Notes

- Ran on UM760 (`MEDIASTATION` / `F7BSI` / `EliteMini Series`), 2026-11-10, worktree `rusty-mesa`, gałąź `ticket/12.8-wyniki-wyszukiwania-netflixa-nie-daja-screen-search`.
- Dlaczego oneshot: odczyt logu S9–S11 (niżej) pokazuje, że S9 nie dotarło do wyników w swoim oknie, a wyniki z tej samej próby dały `pageScreen search` dwa razy w tym samym dokumencie; zmiana to dowód, żywy przebieg i wpisy rejestru, bez kodu produktu (szacunek poniżej 100 linii, same dokumenty).
- Rozpoznanie dziś: `web/page/runtime/screen.ts` budzi `recognizeScreen` mutacją `childList`+`subtree` (okno 100 ms) i przy starcie; `web/page/drivers/netflix/driver.ts` `recognizeScreen` daje `search` przy `/search` + `MEMBER_PAGE` bez modalu; duplikaty tej samej pary `name`+`root` tłumi `report`.

### Odczyt logu S9–S11 (dowód AC4)

**Log** `%LOCALAPPDATA%\MediaStation\logs\mediastation-2026-11-08.jsonl`, `appId: netflix`, jeden dokument od `pageHello` 17:40:58,809Z (do 17:47:02Z bez kolejnego `pageHello`):

| Czas (Z) | Zdarzenie |
|---|---|
| 17:41:01–17:43:54 | w oknie S9 tylko `browse`, `modal` (17:43:26, 17:43:42), `watch` (17:43:27, odcinek z karty) i `browse` (17:43:54); żadnego `pageTextFocus` ani `search` |
| 17:43:54,149 | `pageScreen browse` (Back z modalu) |
| 17:43:56–57,8 | ↑ ×3, → ×5 (nagłówek, pole) |
| 17:43:58,383 | OK → `pageTextFocus active=true` 17:43:58,394 (pole) |
| 17:44:00,728 | `foregroundChanged owner foreign` (pid 7388, trzy okna 65876, 66868, 65926), `pageTextFocus active=false` 17:44:00,735 (blur okna) |
| 17:44:00,846 | `foregroundChanged owner shell` (pid 2240, okno shella MediaStation) |
| 17:44:01,153 | `appStateChanged foreground→background cause TimerElapsed`, `pagePauseResult`, `MinimizeWindow` |
| 17:44:02,8–17:45:43 | znów te same trzy okna pid 7388, potem obce okno pid 14092 (17:44:03,3) do 17:45:43,8 (pid 7388, potem shell); Netflix w tle |
| **17:44:50,157** | **koniec okna S9** |
| 17:45:45,761 | OK na kafelku → `foreground` (`LaunchApp`); `pageTextFocus active=true` (pole odzyskało fokus) |
| 17:45:46–17:46:07 | ←/→, OK 17:46:04,2 (`active=true`), ↓, ↑, →×2, OK 17:46:07,150 (`active=true`) |
| **17:46:08,431** | **`pageScreen search`** (1,28 s po OK w polu; chwili wpisania log nie ma, litery nie są akcjami, więc „przy wpisywaniu” to wniosek) |
| 17:46:24,023 / 17:46:34,247 | `modal` (karta z wyników) / `watch` |
| 17:46:57,9 / 17:47:01,2 / 17:47:02,2 | S11: Back ×3 `handled`: `modal` 17:46:58,07, **`search` 17:47:01,911**, `browse` 17:47:02,871 |

Wnioski (auto, 2026-11-10):
1. W oknie S9 log nie ma śladu wyników: pole dostało fokus o 17:43:58,4, a 2,3 s później pierwszy plan przeszedł na obce okno, zaraz potem na shell, i o 17:44:01 Netflix poszedł w tło (`TimerElapsed` po przejściu na shell), gdzie został do 17:45:45 — po końcu okna S9. Te same trzy okna pid 7388 przed shellem i przed oknem pid 14092 wyglądają jak przełącznik okien (Alt+Tab); procesów 7388 i 14092 już nie ma (start systemu 2026-11-08 17:35Z), więc nazwy nie da się ustalić. Gdyby wyniki pojawiły się w 17:43:58–17:44:01, obserwator by się obudził: ta sama ścieżka (wpisanie w polu na `browse`) w tym samym dokumencie i buildzie dała `search` 1,28 s po OK, a żywy przebieg (niżej) 163 ms po `insertText`; tymczasem ani 104 s w tle, ani 22 s po powrocie (z nawigacją po nagłówku) nie dały `search`. Wpisanie zapytania i wyniki to 17:46:04–17:46:08, czyli próba z S9 dokończona po powrocie na kafelek, przed znacznikiem S11 (plan odbioru, S11: „użytkownik wykonał próbę przed znacznikiem”).
   Granica: słowa użytkownika „wszedł na stronę z wynikami” w wierszu S9 nie mają czasu, a zapisu sesji odbioru nie znaleziono; log ma w całym dniu jedną serię prób wyszukiwania (`pageTextFocus` 17:43:58–17:47:02, `search` tylko 17:46:08 i 17:47:01).
2. Te wyniki dały `pageScreen search` (17:46:08,431), a powrót z okna tytułu na wyniki w S11 drugi raz (17:47:01,911); oba w dokumencie z 17:40:58, więc przejście `browse` → `/search?q=` w jednym dokumencie budzi rozpoznanie na prawdziwym Netfliksie. Sekwencja `search` → `modal` → `watch` → `modal` → `search` → `browse` nie ma powtórzonego zgłoszenia tego samego ekranu.
3. Hipoteza DW-84 (zmiana bez mutacji `childList`) nie wystąpiła dla wyników: `recognizeScreen` daje `search` z samego adresu `/search` i `MEMBER_PAGE`, więc wystarcza jakakolwiek mutacja `childList` po zmianie adresu; w zmierzonych przejściach taka była (najpewniej karty wyników rysowane po adresie, czego osobno nie zmierzono). Od `8a33bf6` (build S9) do `0c34cda` (żywy przebieg) `web/page/runtime/screen.ts` się nie zmienił, a w `driver.ts` zmieniły się `onAction`, `pageRows` i fakty `playback`, nie `recognizeScreen` ani `SEARCH_PATH` (`git diff 8a33bf6 -- …`), więc log S9 i żywy przebieg mówią o tym samym rozpoznaniu. Porażka S9 to tylko okno logu (DW-158). AC1–AC3 zastąpione, kod bez zmian, bez nowego testu (nie ma defektu, na którym test mógłby paść).

### Żywy przebieg kontroli D-pada (dowód AC4, `verify`)

- Środowisko przed przebiegiem: brak procesu MediaStation, brak Edge z `--remote-debugging-port` (9224 i 9238 wolne, bez osieroconego kiosku profilu `netflix`), `foreground.lock` nie istnieje, zadanie `MediaStation-PauseMeasure` niezarejestrowane. Po przebiegu to samo (0 procesów MediaStation, 0 Edge z portem, brak blokady). Konfiguracji kafelka `netflix` nie ruszano.
- Publish Release z gałęzi (= `0c34cda`, bez zmian kodu): `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` exit 0, `publish\page\runtime.js` 2026-11-10 09:24 lokalnie.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` raz, bez `-EpisodePrompts`: exit 0, `VERDICT PASS`, `summary` `code 0`, `problems []`, `excluded []`, `noGate`/`loginGap` puste; dowody `%LOCALAPPDATA%\MediaStation\logs\netflix-dpad-evidence-20261110-082434`, 08:24:35–08:29:16Z; maszyna z przebiegu: `MEDIASTATION` / `F7BSI` / `EliteMini Series`.
- Krok 11 (asercja `no pageScreen search within 8 s` istnieje od `5d50080`, 2026-10-31, czyli była też w `8a33bf6`: zielony krok 11 pokazuje dzisiejsze rozpoznanie na ścieżce wpisania, a o S9 rozstrzyga odczyt logu wyżej): `insertText` jednej litery 08:26:16,397Z, `pageScreen search` 08:26:16,560Z (163 ms); `typed` (08:26:16,92Z) `results: true`, `pageScreenSearch: true`, `onSearch: true`, 48 kart w `gallery`; `fresh-search` (nowy dokument `/search`) też z `pageScreen search` (warunek kroku), pole bez fokusu, pierwsza strzałka w dół stawia ring.
- Log aplikacji (`mediastation-2026-11-10.jsonl`, `appId: netflix-dpad-check`): `pageScreen search` 08:26:16,560Z (po `browse` 08:26:09,294Z, w tym samym dokumencie), 08:26:22,676Z (Back z modalu), 08:26:28,425Z (świeży dokument), 08:27:16,709Z i 08:27:19,274Z (krok 13, Back z wyszukiwania). Kolejne zgłoszenia mają zawsze inny ekran pomiędzy; brak powtórzonego zgłoszenia tej samej pary w ciągu (AC2 bez zmian, kod nietknięty).
- `warn` w przebiegu: `appIconMissing` ×2 (kafelek kontroli bez ikony), `backTimeout` + `pauseResolved timeout` 08:28:04,9Z (krok 13, Back z zajętej strony, `backDeadlineExitMs` 515), `trustedKeyRejected notAllowed` 08:28:26,9Z (krok 14g, wywołanie `__msBridge` jak obca strona); wszystkie wywołane przez kontrolę z założenia.
- Obserwacje D-pada z Notes epiki (wpisy `Update 2026-11-10 (auto), budowa 12.8` w `deferred-work.md`): DW-156 nie wrócił (krok 14 bez `[14] watch-keys-paused-left`, więc wykluczenie nie było potrzebne); DW-126, DW-150 bez `saw keydown` (`final: keydown 0`); DW-146, DW-147: przycisk następnego odcinka w kroku 14 się nie pokazał (19 × `watch-keys-dom`, `prompts []`); DW-151, DW-154 bez rekordu `ring-gap`; DW-152 bez `moved N titles`.
- DW-84: `Update` z obaleniem hipotezy dla wyników; otwarta reszta (sama klasa albo tekst, `error` → `limit`), właściciel „odbiór epic-netflix-stabilization na UM760 (prawdziwy ekran `limit`, DW-86)”, bo wpis 8 się zamyka (auto, 2026-11-10). DW-158: `Update` z potwierdzeniem dla S9.
- Pozycje tytułów: kontrola odtwarza tylko `progress-card` z historii (kroki 13d i 14), jak w każdym przebiegu; nic poza tym (DW-168).

**Werdykt AC4 (auto, 2026-11-10):** S9 nie dotarło do wyników w swoim oknie logu, a ta sama próba dała `pageScreen search` dwa razy w tym samym dokumencie (17:46:08Z, 17:47:01Z); żywy krok 11 daje `search` przy przejściu z `browse` i w świeżym dokumencie. AC1–AC3 zastąpione; kod produktu bez zmian, bez nowego testu.

**Kontrole scalenia:** 1 `dotnet test`: exit 0, 2907 passed, 0 failed; 2 (`web/`) nie dotyczy, bo gałąź nie zmienia `web/`, ale `npm ci`, `npm run contracts`, `npm run typecheck`, `npm test` biegły do publish: exit 0, 47 plików / 1790 testów; 3 i 4 nie dotyczą (bez zmian w `tools/`).

## Plan Change Log

## Review Triage Log

### 2026-11-10 — Review pass
- verdicts: 22 findings — high 0, medium 4, low 13, false 4, maybe-false 1
- findings:
  - `[low]` `[defer]` (blind 1) Slug gałęzi ma 51 znaków, ponad 50 z AGENTS.md — prawda, ale nazwę nadał Build lead przy starcie; zmiana nazwy przed scaleniem należy do niego; w `deferred` i w handoffie (Open).
  - `[low]` `[patch]` (blind 2) Przyczyna przejścia Netflixa w tło w S9 niewyjaśniona (pid 7388, 14092) — log: te same trzy okna pid 7388 przed shellem (pid 2240) i przed oknem pid 14092, jak przełącznik okien, a `TimerElapsed` po przejściu na shell to zwykła reguła produktu; procesów już nie ma (start systemu 2026-11-08 17:35Z). Dopisane w tabeli i wniosku 1; nazwy procesów nie da się ustalić.
  - `[low]` `[patch]` (blind 3) Tabela nie obejmuje 17:41:01–17:43:54 okna S9 — dopisany wiersz: tylko `browse`, `modal`, `watch`, bez `pageTextFocus` i `search`; we wniosku 1 granica: jedna seria prób w całym dniu.
  - `[low]` `[patch]` (blind 4) „Wyniki to nowe karty, czyli mutacja `childList`” nieprecyzyjne — `recognizeScreen` daje `search` z adresu i `MEMBER_PAGE`; przepisane we wniosku 3 i w DW-84: wystarcza mutacja po zmianie adresu, karty jako wyzwalacz to wniosek.
  - `[medium]` `[patch]` (blind 5) R5 epiki („także bez mutacji `childList`”) zamknięte tylko częściowo, bez decyzji `(auto)` w epice — prawda: kod bez zmian, reszta DW-84 przeniesiona do odbioru. Decyzja zapisana w Auto Run Result planu i w DW-84; wpis do Notes epiki zostawiony Build leadowi (brief zabrania zmian epiki), w handoffie (Open).
  - `[medium]` `[patch]` (blind 6) Brak notatki dla `fp-acceptance` o S9 i DW-84 — ta sama przyczyna co blind 5; w handoffie (Open): okno logu S9 od wejścia w pole, `pageScreen` na prawdziwym `limit`.
  - `[low]` `[patch]` (blind 7) Verification obiecuje wykluczenie problemu, którego skrypt nie umie (`$ExcludedSteps` puste, tylko całe kroki) — przepisane: gdyby DW-156 wrócił, plan wyłącza tylko ten nazwany problem (brief, Notes epiki); nie wrócił.
  - `[false]` `[reject]` (blind 8) `lenses_ran` przy pustym Triage Log — stan przejściowy step-04: log pisze się po raporcie soczewek, teraz jest wypełniony.
  - `[low]` `[patch]` (blind 9) Dowód miesza buildy `8a33bf6` i `0c34cda` bez mostu — sprawdzone `git diff 8a33bf6`: `screen.ts` bez commitów, w `driver.ts` zmiany w `onAction`, `pageRows`, `playback`, nie w `recognizeScreen` ani `SEARCH_PATH`; dopisane we wniosku 3.
  - `[low]` `[patch]` (blind 10) DW-84: nieaktualne `screen.ts:69` i brak wzmianki, że `onTick` nie rozpoznaje ekranu — obie prawdziwe (obserwator w 85–88; `onTick` drivera 729–738 bez `recognizeScreen`); `location` poprawione, reszta otwarta nazywa `onTick`.
  - `[false]` `[reject]` (blind 11) Ticket i wpis `tickets.toml` bez wyniku — step-01 zabrania budowie pisać do pliku ticketu; „Notes” AC4 to Implementation Notes planu (jak w 12.5).
  - `[low]` `[patch]` (edge 1) Reszta DW-84 zgubiła „sam adres (`pushState`) bez mutacji” — prawda; przywrócone w Update DW-84.
  - `[low]` `[patch]` (edge 2) Karty jako zmierzony wyzwalacz — ta sama przyczyna co blind 4; ta sama łatka.
  - `[low]` `[patch]` (edge 3) „1,28 s, przy wpisywaniu” to wniosek, chwila wpisania nie jest w logu (pole miało też fokus 17:46:04,2–05,26) — prawda; w tabeli nazwane wnioskiem, a opóźnienie rozpoznania na tej ścieżce zmierzone na żywo (163 ms od `insertText` do `search`).
  - `[low]` `[patch]` (edge 4) Tabela pomija `foregroundChanged owner shell` 17:44:00,846 — prawda; dopisany wiersz, wniosek 1 mówi o shellu przed tłem.
  - `[low]` `[patch]` (edge 5) Verification każe szukać `pageScreenSearch` w rekordzie `fresh-search`, który go nie ma — prawda (`steps-11-search.ps1:324`, bramka to wyjątek z :319); Verification przepisane.
  - `[medium]` `[patch]` (intent 1) Dowód w logu, nie w kodzie; klauzula R5 „także gdy” zostaje otwarta — ta sama przyczyna co blind 5 (częściowe zamknięcie R5 bez zapisu w epice); AC4 wprost zastępuje AC1–AC3; ta sama łatka (plan, DW-84, Open).
  - `[medium]` `[patch]` (intent 2) Done when 3 epiki (Vitest dla R5) a AC4 ticketu — ta sama przyczyna co blind 5; Open dla Build leada.
  - `[low]` `[patch]` (intent 3) Krok 11 był zielony już przed ticketem i nie biegnie ścieżką bez mutacji — prawda (asercja od `5d50080`, przodek `8a33bf6`); dopisane, że krok 11 pokazuje dzisiejsze rozpoznanie, a o S9 rozstrzyga odczyt logu.
  - `[maybe-false]` `[defer]` (intent 4) „Tylko przez okno logu” opiera się na tym, do której próby odnoszą się słowa użytkownika — zapisu sesji odbioru nie znaleziono; rozstrzygnie zapis z czasem słów albo powtórzenie S9 z oknem od wejścia w pole; gdyby prawda, `medium`; w `deferred` (unverified), granica dopisana we wniosku 1.
  - `[false]` `[reject]` (intent 5) Zapis w planie zamiast w ticketcie i Notes epiki — ticket: grupa z blind 11; epika: grupa z blind 5.
  - `[false]` `[reject]` (intent 6) AC2 tylko z obserwacji, bez testu — AC4 zastępuje AC1–AC3, a kod się nie zmienił, więc sekwencje `pageScreen` są z definicji te same co dziś; obserwacja w logu to potwierdza.

## Verification

**Commands:**
- `cd web && npm ci && npm run contracts && npm run typecheck && npm test` -- expected: exit 0 (bez zmian kodu; potrzebne do publish).
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` -- expected: exit 0, `publish\page\runtime.js` obecny.
- `dotnet test` -- expected: 0 failed (kontrola scalenia 1).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` (raz, bez `-EpisodePrompts`) -- expected: kod 0 albo 2 wyłącznie z `noGate`/`promptGaps`/`loginGap`; w kroku 11e `typed` z `pageScreenSearch: true` w `measurements.jsonl`, `fresh-search` bez wyjątku `no pageScreen search within 20 s` (ten rekord nie ma pola `pageScreenSearch`), i `pageScreen search` w logu przebiegu (`appId: netflix-dpad-check`). `$ExcludedSteps` jest puste i wyklucza tylko całe kroki, więc gdyby wrócił znany problem `[14] watch-keys-paused-left` (DW-156), plan wyłączyłby z werdyktu tylko ten jeden problem, nazwany tutaj z DW-156 (brief, Notes epiki), a każdy inny problem kroku 14 liczyłby się dalej.

**Evidence (ran on UM760, 2026-11-10):**
- `web/`: `npm ci` exit 0, `npm run contracts` exit 0, `npm run typecheck` exit 0, `npm test` exit 0, 47 plików / 1790 testów.
- `dotnet publish … -c Release -r win-x64 --self-contained` exit 0.
- `dotnet test` exit 0: 2907 passed, 0 failed, 0 skipped.
- `tools/check-netflix-dpad.ps1` exit 0, `VERDICT PASS`, `problems []`, `excluded []` (`netflix-dpad-evidence-20261110-082434`); krok 11 i log: Implementation Notes, „Żywy przebieg kontroli D-pada”. Przebieg uruchamia opublikowaną aplikację i Edge z oknem (smoke prawdziwego procesu); zrzuty wyników poza repo (pokazują tytuły): `ring-search-icon.png`, `ring-search-field.png`, `ring-results.png`, `osk-closed-results.png` w tym folderze, 17 zrzutów łącznie. Kryteria są logowe, bez wizualnych.

**Po łatkach przeglądu:** łatki zmieniły tylko `.md` (plan i `deferred-work.md`, `git diff --stat`), więc polecenia Verification mają te same wejścia i ich wyniki wyżej obowiązują; żywej kontroli nie powtarzano (konto Netflix, jeden przebieg wystarcza `verify`).

**Manual checks (if no CLI):**
- Przed przebiegiem i po nim: brak procesu MediaStation, brak osieroconego Edge profilu `netflix` na 9224 i na 9238, `foreground.lock` wolny. Obserwacje DW-126, DW-146, DW-147, DW-150, DW-151, DW-152, DW-154, DW-156 z dowodu przebiegu wpisane jako `Update` w `deferred-work.md`.

## Auto Run Result

**Status:** built (2026-11-10, ran on UM760: `MEDIASTATION` / `F7BSI` / `EliteMini Series`), ścieżka AC4: bez zmiany kodu, z dowodem.

**Wynik.** S9 nie dotarło do wyników w swoim oknie logu: pole dostało fokus o 17:43:58Z, 2,3 s później pierwszy plan przeszedł przez przełącznik okien na shell i Netflix poszedł w tło do 17:45:45Z, po końcu okna (17:44:50Z). Po powrocie ta sama próba dała `pageScreen search` 17:46:08,431Z, a Back z okna tytułu w S11 drugi raz 17:47:01,911Z, w tym samym dokumencie i buildzie. Żywy przebieg `tools/check-netflix-dpad.ps1` (exit 0, `VERDICT PASS`, `problems []`, `excluded []`, `netflix-dpad-evidence-20261110-082434`): krok 11 `typed` z `pageScreenSearch: true` (163 ms od `insertText`), świeży dokument `/search` też `search`. Przyczyna porażki S9: okno logu (DW-158), nie brak mutacji (DW-84). Rozpoznanie (`screen.ts`, `recognizeScreen`) bez zmian od `8a33bf6`.

**Pliki:**
- `_bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-stabilization/tickets/bug-wyniki-wyszukiwania-netflixa-nie-daja-screen-search-plan.md` (nowy) -- plan z odczytem logu S9–S11, żywym przebiegiem i triażem.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- `Update 2026-11-10 (auto), budowa 12.8` w DW-84 (obalone dla wyników; reszta otwarta, nowy właściciel, `location`), DW-158 (potwierdzenie dla S9) i obserwacjach D-pada DW-126, DW-146, DW-147, DW-150, DW-151, DW-152, DW-154, DW-156.
- Poza repo: dowody `%LOCALAPPDATA%\MediaStation\logs\netflix-dpad-evidence-20261110-082434` (z 17 zrzutami).

**Przegląd (thorough: blind-hunter, edge-case-hunter, verification-gap, intent-alignment):** 22 uwagi — high 0, medium 4, low 13, false 4, maybe-false 1. Łatki (wszystkie w dokumentach): jedna grupa medium (blind 5, blind 6, intent 1, intent 2: częściowe zamknięcie R5 zapisane w planie i DW-84, wpis do Notes epiki i notatka dla `fp-acceptance` zostawione Build leadowi), low: przełącznik okien i shell w tabeli (blind 2, edge 4), okno 17:41–17:43:54 (blind 3), rozpoznanie z adresu zamiast „karty” (blind 4, edge 2), mechanizm wykluczenia DW-156 (blind 7), most buildów (blind 9), `location` i `onTick` w DW-84 (blind 10), „sam adres” w reszcie DW-84 (edge 1), wpisanie jako wniosek i 163 ms (edge 3), pole `fresh-search` (edge 5), krok 11 sprzed ticketu (intent 3). Odłożone: 2 (blind 1: slug gałęzi 51 znaków; intent 4: czas słów użytkownika w S9, `medium (unverified)`). Odrzucone: blind 8 (stan przejściowy step-04), blind 11 i intent 5 (budowa nie pisze do pliku ticketu; epika w grupie blind 5), intent 6 (AC4 zastępuje AC2, kod bez zmian). Soczewka verification-gap: brak luk.

**Follow-up review:** `false` — poprawiona jedna grupa medium (< 2), żadnego high; łatki nie dotykają kodu.

**Decyzje (auto, 2026-11-10):** ścieżka AC4 bez zmiany kodu i bez nowego testu (nie ma defektu, na którym test mógłby paść); oneshot; jeden przebieg kontroli D-pada bez `-EpisodePrompts`; DW-84 zostaje `open` z resztą (sam adres, klasa, tekst bez mutacji; `error` → `limit`) i właścicielem „odbiór epic-netflix-stabilization na UM760 (prawdziwy ekran `limit`, DW-86)”; R5 epiki zamknięte dla wyników wyszukiwania, a klauzula „także bez mutacji `childList`” i Vitest z Done when 3 dla R5 bez pokrycia kodem — zapis w Notes epiki zostawiony Build leadowi.

**Weryfikacja:** `web/` `npm ci`, `npm run contracts`, `npm run typecheck`, `npm test` exit 0 (47 plików / 1790 testów); `dotnet publish` Release exit 0; `dotnet test` exit 0 (2907/2907); `tools/check-netflix-dpad.ps1` exit 0, `VERDICT PASS`. Kontrole scalenia 3 i 4 nie dotyczą (bez zmian w `tools/`). Maszyna przed i po przebiegu bez MediaStation i bez Edge z portem debugowania, `foreground.lock` wolny.

**Ryzyka rezydualne:** zmiana ekranu bez mutacji `childList` (sam adres, klasa, tekst; `error` → `limit`) dalej nie budzi rozpoznania (DW-84, do odbioru); czas słów użytkownika w S9 nieustalony (deferred); `warn` z przebiegu (`backTimeout`, `pauseResolved timeout`, `trustedKeyRejected`) to kroki kontroli z założenia.
