---
title: 'Ekran zmieniony bez mutacji `childList` jest rozpoznany na nowo'
type: 'feature'
ticket: '12'
created: '2026-11-13'
status: 'built'
baseline_revision: 'ffb10d4ae9cd096f75606f2d6f618a4839946f15'
route: 'oneshot'
route_source: 'auto'
risk: 'low'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** Sprawdzenie ekranu budzi tylko obserwator `childList` + `subtree` w `web/page/runtime/screen.ts`; `onTick` drivera Netflixa nie woła `recognizeScreen`. Sama zmiana adresu, klasy albo tekstu w miejscu zostawia hostowi stary ekran, a `error` nie przechodzi w `limit` (DW-84, R13).

**Approach:** Tick runtime (`TICK_MS`) w `watchScreens` woła to samo sprawdzenie ekranu co mutacja, dla każdego drivera, a nie tylko tego z `onTick`. Obserwator zostaje bez `attributes` i `characterData` (AD-6), komunikaty AD-7 i reguła wysyłki `screen` (tylko przy zmianie pary `name` + `root`) bez zmian.

</intent-contract>

## Implementation Notes

Oneshot: zmiana to jeden timer w `screen.ts` (kilkanaście linii) plus testy i opis w AD-6, więc plan nie ma osobnych zadań.

Maszyna: UM760 (MEDIASTATION, płyta F7BSI, model EliteMini Series), potwierdzone poleceniem z AGENTS.md 2026-11-13. Branch `ticket/8.12-ekran-zmieniony-bez-mutacji-childlist-jest`, baza `ffb10d4`.

Decyzje (2026-11-13 (auto)):
- Zegar ekranu to jeden `setInterval(TICK_MS)` w `watchScreens` (wszystkie usługi z driverem), który najpierw woła `check()`, potem `driver.onTick`. Kolejność: `onTick` Netflixa czyta `reported`, więc ma widzieć ekran już rozpoznany w tym ticku.
- Tick woła `check()` wprost, bez `schedule()`: sam jest timerem, a dedup pary `name` + `root` w `report` gwarantuje brak drugiego `screen`.
- Nierozpoznany ekran: tick nie przesuwa terminu `UNRECOGNIZED_AFTER_MS` (`check` już go nie przesuwa, gdy `deadlineTimer` stoi).
- Koszt: `recognizeScreen` to kilka `querySelector`; `pageText(body)` tylko na `/watch` bez `video`. Co 250 ms jest to pomijalne wobec `onTick` drivera, który i tak biegnie co 250 ms.
- AD-6 (linie „Reguła przycisków na `watch`” i „PageRuntime obserwuje `document`”) poprawiam sam według reguły „Zmiana AD w budowie” (wyjątek rozstrzygnięty tickiem, opis kodu), ze znacznikiem `[ticket 8.12]`, plus wpis `event` w `.memlog.md`.
- Bramki regresji (brief, decyzja 2 i 3): `check-netflix-dpad` jest nie dotyczy z powodu DW-226/DW-228 (OSK od 8.3), `check-netflix-pause` biegła raz, na kodzie z `cba9e10`.

## Review Triage Log

### 2026-11-13 — Review pass
- verdicts: 18 findings — high 0, medium 0, low 11, false 7, maybe-false 0
- findings:
  - `[low]` `[patch]` blind: DW-84 twierdzi, że bez poprawki padają wszystkie nowe testy tika, a testy „brak drugiego `screen`” przechodzą też bez niej — zdanie w DW-84 zawężone do testów przejść ekranu (4 + 4), testy braku drugiego `screen` opisane jako strażnik reguły wysyłki.
  - `[low]` `[patch]` blind i edge: `check()` w tiku bez `try`, więc wyjątek z `send` albo `after` pomija `onTick` tego tiku — `try { check() } finally { tickDriver() }` w `screen.ts` i test „wyjątek z wysyłki `screen` w tiku nie odbiera onTick tego tiku”. Wyjątek nie jest połykany, bo tak samo wychodzi ze ścieżki mutacji.
  - `[low]` `[patch]` blind: test „wyszukiwarka OSK pracuje na ekranie search” nie dotyka OSK — tytuł zmieniony na „ekran search, na którym pracuje OSK: …”.
  - `[low]` `[patch]` blind: AD-6, opis `playbackInfo` („driver bez niej nie ma obserwatora ani timera”) po zmianie myli, bo tik ekranu biegnie w każdej usłudze z driverem — doprecyzowane do obserwatora `playback` i jego timera, z odsyłaczem do tiku.
  - `[false]` `[reject]` blind: DW-84 `done`, choć bramka D-pada czerwona, a plan bez wyniku — DW-84 `done` obejmuje kod i Vitest, prawdziwy `limit` zostaje w DW-86; wynik bramki jest w „Auto Run Result”, a krok 11 to nie dotyczy z powodu DW-226 i DW-228.
  - `[false]` `[reject]` blind: plan niepełny, `ticket: '12'` jak z epiki 12 — `ticket` to `id` wpisu z `tickets.py find` (id 12, ref 8.12), jak wymaga „Ticket resolution”; wyniki są w „Auto Run Result”.
  - `[false]` `[reject]` blind: brak testu, że tik nie przesuwa terminu nierozpoznanego ekranu — „nierozpoznany ekran: cisza do terminu” sprawdza brak `error` w 10 099 ms i `error` w 10 100 ms przy tikach co 250 ms, a „kolejne null nie przesuwają terminu” kolejne `null` z mutacjami; przesunięcie przez tik złamałoby oba.
  - `[low]` `[reject]` blind: koszt tiku, interwał bez `clearInterval`, brak osłony dla ukrytego okna — `pageText` czyta `nodeValue` bez układu, poprzedni interwał `onTick` też nigdy nie był zatrzymywany, a ukryte okno spowalnia timery samo; brak nazwanej szkody, a poprawka dodałaby `dispose` i gałęzie.
  - `[low]` `[reject]` blind: kruche liczby w testach (`SCREEN_CHECK_MS - 40`, `getTimerCount() === 1`, 4 wywołania) i `playback.test.ts` zależny od tiku ekranu — liczby wynikają z faz zegara opisanych w komentarzach, a test playbacku zachowuje sens (brak własnego timera obserwatora `playback`).
  - `[low]` `[reject]` blind: `window.MutationObserver` podmieniony na poziomie modułu i słuchacze `start()` niezdjęte — ten sam wzorzec mają `focus-rerender.test.ts` i `text-focus.test.ts`, a vitest izoluje pliki; nic z tego nie psuje następnego testu pliku.
  - `[false]` `[reject]` blind: brak testów dla `limit` w innym języku, tiku przed `hello` i wyścigu z bfcache — `screens.test.ts` pokrywa `ENGLISH_LIMIT`, `hello` idzie przed `watchScreens` w `start()`, a `screen` rusza tylko przy zmianie pary, więc po `pageshow` tik z tą samą parą nic nie wysyła, a `resend` robi swoje.
  - `[low]` `[reject]` blind: miks języków w nagłówku `screen.ts`, zdanie AD-6 „więc `error` może przejść w `limit`” bez uzasadnienia — nowe komentarze są po angielsku według `languages.toml`, a „więc” wynika z poprzedniego członu zdania (tik nie przesuwa terminu, ekran jest sprawdzany na nowo).
  - `[false]` `[reject]` blind: DW-86 nie przejmuje obowiązku z DW-84 — DW-86 ma `Update 2026-11-11` z odbiorem epic-osk razem z DW-84, a DW-84 w nowym `Update` wskazuje DW-86.
  - `[low]` `[reject]` blind: DW-228 i DW-229 słabo uzasadnione, DW-229 bez właściciela — przyczyna DW-228 jest w logu (`oskOpened`, `SendOskAction`), DW-229 ma wynik identyczny na `ffb10d4`; właściciela backlogu przydziela Sofia.
  - `[low]` `[carried]` edge: `check()` w tiku bez osłony (to samo co wiersz 2) — poprawione patchem z wiersza 2.
  - `[low]` `[reject]` edge: interwał bez zatrzymania, tik dla każdego drivera (to samo co wiersz „koszt tiku”).
  - `[false]` `[reject]` edge: tik tuż po odmrożeniu z bfcache może wysłać `screen` przed `hello` — timery stoją w bfcache, `hello` idzie przy starcie, a po `pageshow` ostatnia para nie zmienia się bez zmiany strony; `send` i tak kolejkuje za `hello` przy braku bindingu.
  - `[false]` `[reject]` edge: `send` i `after` bez osłony wbrew AD-6 „wyjątek połyka” — AD-6 wymienia `recognizeScreen`, `onScreen` i `onTick` jako połykane i takie zostają; `send` i `after` rzucały dalej także w ścieżce mutacji.
- intent-alignment: raport opisowy, bez findings. Rozbieżność powierzchni: oczekiwania żyją u hosta (`pageScreen`) i w prawdziwym `limit`, a Vitest sięga do wiadomości `screen` strony z prawdziwym runtime i driverem w jsdom (adres, klasa, tekst w miejscu); host i prawdziwy `limit` zostają w odbiorze na UM760 (DW-86). Bramka D-pada: patrz „Auto Run Result”.
- verification-gap: bez findings.

## Verification

**Commands:** (wyniki w „Auto Run Result”)
- `npm test` w `web/` -- expected: zielone, w tym nowe testy ekranu bez `childList`
- `npm run contracts`, `npm run typecheck` w `web/`
- `dotnet test`
- `tools/check-netflix-dpad.ps1`, potem raz `tools/check-netflix-pause.ps1` -- expected: kod 0 albo „nie dotyczy” z powodem

## Auto Run Result

**Zmiana.** `watchScreens` (`web/page/runtime/screen.ts`) ma tik runtime co `TICK_MS` (250 ms) dla każdego drivera. Tik woła `check()` (to samo sprawdzenie, co po mutacji: `recognizeScreen`, wysyłka `screen` tylko przy zmianie pary `name` + `root`, `onScreen`, `after`), a potem `driver.onTick` (w `finally`, osłonięty). Obserwator zostaje `childList` + `subtree`, termin nierozpoznanego ekranu nie jest przesuwany, AD-7 bez zmian.

**Pliki.**
- `web/page/runtime/screen.ts` — tik runtime z `check()` przed `onTick`.
- `web/page/runtime/screen.test.ts` — testy tika dostosowane (liczniki timerów i wywołań) i nowy blok „tik runtime: ekran bez mutacji childList” (7 testów).
- `web/page/runtime/playback.test.ts` — licznik timerów (tik ekranu).
- `web/page/drivers/netflix/screen-without-childlist.test.ts` — nowy: prawdziwy runtime, driver Netflixa i `MutationObserver` jsdom; sam adres (`/browse` → `/search`), sama klasa (`browse` → `error`), sam tekst w miejscu (`error` → `limit`), brak drugiego `screen`, każdy z 0 mutacji `childList`.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` i `.memlog.md` — AD-6 poprawione sam, `[ticket 8.12]` (auto).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` — DW-84 `done 2026-11-13`, `Update` w DW-226, nowe DW-228 i DW-229.

**Przegląd.** 18 findings: 4 patche (low) plus 1 carried, 13 odrzuconych z powodem w logu; 0 odroczonych. Poprawki: `try/finally` w tiku, tytuł testu, zdanie w DW-84, opis `playbackInfo` w AD-6. `followup_review_recommended: false` (żaden `high`, żaden `medium`).

**Weryfikacja** (UM760: MEDIASTATION, F7BSI, EliteMini Series; commity `cba9e10`, `7db254b`).
- `npm ci`, `npm run contracts`: 0. `npm run typecheck`: 0. `npm test`: 52 plików, 1970 testów zielone (baza przed zmianą: 51 plików, 1958).
- Nowe testy przejść ekranu padają na `screen.ts` z `ffb10d4` (13 padających w obu plikach, w tym 5 starych testów liczących timery i wywołania, które dostosowałem).
- `dotnet test`: 3087 zielonych, 0 błędów (przed patchami przeglądu, które nie dotykają C#).
- `tools/check-netflix-pause.ps1` (jeden przebieg, kod z `cba9e10`): kod 0, VERDICT PASS (`netflix-pause-evidence-20261113-202244`). Obserwacja DW-165 (`restore`) nie wróciła: „sought True, 0 s from the start”.
- `tools/check-netflix-dpad.ps1` (kod z `cba9e10`, publikacja Release z tej gałęzi): kod 1, `netflix-dpad-evidence-20261113-201438`. Kroki 1-10 bez problemu (m.in. 5 i 6 liczą po tytułach, `held 3100 ms` bez zgubionych akcji). Krok 11 przerwany: po OK na ikonie wyszukiwania pole dostało fokus, Orchestrator otworzył OSK (`oskOpened reason textFocus`, `inputRouting mode osk`), a strzałki poszły do `SendOskAction` (port tylko-log do 8.4), więc `pageActionDelivered` x0 i `run aborted`; kroki 12-17 nie biegły. **Nie dotyczy** jako bramka regresji tego wpisu: przyczyną jest 8.3 (DW-226 punkt 1: do scalenia 8.4 nie uruchamiać tej kontroli z tego mastera) i brak obsługi OSK w kontroli (nowe DW-228), a nie rozpoznanie ekranu. Kod 1 zostaje jawny, bez wyłączania kroku z kodu wyjścia. Obserwacje DW-126 (krok 13a), DW-146, DW-147 i DW-156 (krok 14) nie miały okazji wrócić, bo kroki 12-17 nie biegły; DW-150, DW-151, DW-152 i DW-154 nie wróciły w krokach 1-10.
- `tools/check-netflix-screens.ps1` (poza listą bramek wpisu, jako żywy dowód tika): kod 1 z identycznym wynikiem na bundlu strony z `ffb10d4` (`netflix-screens-evidence-20261113-202018`) i na bundlu z tej gałęzi (`netflix-screens-evidence-20261113-201736`): krok 4 `title-closing: nothing to click` (brak `previewModal-closebtn` na `/title/<jbv>`), pozostałe kroki (modal, wyszukiwanie, `watch`, `error` na `/watch/1`, `error` na nieznanym adresie, wylogowanie) zgodne z oczekiwaniem. Nowe DW-229. To nie skutek tika.
- Po patchach przeglądu (`7db254b`, ścieżka `try/finally` na wyjątek) żywych kontroli nie powtarzałem: zmiana nie dotyka ścieżki bez wyjątku, a kontrola pauzy miała biec raz.
- Samotesty `tools/` nie dotyczą: `tools/` bez zmian.

**Ryzyka resztkowe.** Prawdziwy `limit` zostaje obserwacją odbioru na UM760 (DW-86). Bramka `check-netflix-dpad` nie da kodu 0, dopóki kontrola nie obsłuży OSK (DW-228; wpis 8.4 albo sweep 8.11). Tik zaczyna odliczanie terminu nierozpoznanego ekranu o co najwyżej 250 ms wcześniej niż obserwator.
