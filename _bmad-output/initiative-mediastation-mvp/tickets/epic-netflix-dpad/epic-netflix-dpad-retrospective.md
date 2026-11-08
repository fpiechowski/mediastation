---
epic: epic-netflix-dpad
date: 2026-11-08
verdict: accepted-with-open-items
criteria: declared
headless: true
---

# Retrospektywa: epic-netflix-dpad

Maszyna: **UM760** (host `MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`; komenda z AGENTS.md, 2026-11-08). `tickets.py`, git, `git_evidence.py`, build, testy i samotesty narzędzi uruchomione tu.

To jest werdykt maszynowy retrospektywy, nie odbiór użytkownika. Odbiór całej epiki na UM760 prowadzi `fp-acceptance`, a epikę zamyka Sofia dopiero po „accepted” użytkownika (AGENTS.md). Epika **nie** jest zaakceptowana: odbiór z 2026-11-06/07 przerwał użytkownik po S8, bez werdyktu.

Dokument jest trzecią wersją retrospektywy tej epiki:
- wersja 1 (2026-11-05, wpisy 7.1–7.25, commit `11ff866`): **rejected** (F1, R2 niewykazane na żywo); remediacja to wpisy 7.26–7.32;
- wersja 2 (2026-11-06, wpisy 7.26–7.32, commit `be69c4f`): **accepted-with-open-items**; ustalenia F1–F9 i N1–N6 oraz pozycje A1–A17 są w historii tego pliku;
- wersja 3 (ta, 2026-11-08): remediacja po przerwanym odbiorze, wpisy 7.33–7.36, zbudowane przez Build leada `fp-orchestrator` (pętla `bmad-loop` usunięta w `46f543c`).

## Epic summary

- **Epika:** `epic-netflix-dpad` (id 7, CAP-8), folder `_bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/`.
- **Tickety:** 36, wszystkie `status: done`, `state: done` (`tickets.py status`, 2026-11-08). Żaden nie stoi na `built`. `pending_tickets`: pusta lista.
- **`hitl = true`:** tylko 7.33, wyjątek za zgodą użytkownika (Notes epiki, Decision 2026-11-07); zbudowany z użytkownikiem interaktywnym `bmad-build`.
- **Przyczyna remediacji:** odbiór na UM760 (`epic-netflix-dpad-um760-acceptance.md`, Wyniki; `695bcdc`, `45d9f1c`, `ae6c472`): P0 pass z odstępstwem (port 9222 zajęty przez Nimbalyst, kafelek przeniesiony na 9224), S1 pass po powtórce, S2 pass, S3 fail 2/2 (krok 14, potem kroki 5, 6, 11, 14), S4 7/9 z dwoma „nie dotyczy”, S5–S6 i S8 pass, S7 nie dotyczy; przy S9 objaw bugu 23 (ekran gaśnie z szumem), przerwanie. Wpisy 7.33–7.36: Notes epiki, Decision 2026-11-07 (auto), Sofia (`2451b8b`).

| Ref | Tytuł (skrót) | Zakres (merge^1 → merge) | Commity bez merge'a | Pliki (bez planów i rejestru) |
|---|---|---|---|---|
| 7.33 | Bug 23: ekran gaśnie z szumem (Source conflict, HDCP przez hub USB-C) | `2a5a1dc..5a31cf5` | 10 (`17470d1` … `64d8c18`) | `tools/bug23-monitor.ps1` (+2 142 / −17) |
| 7.34 | Krok 14 kontroli D-pada a przycisk pominięcia czołówki | `9a1bd96..7496acc` | 2 (`67778f7`, `f31b9a4`) | 8: kroki 14 i strażnik w `tools/check-netflix-dpad/`, nowy `tools/check-watch-keys-prompt.ps1`, `check-watch-prompt.test.ts`, `web/vitest.config.ts`, `fp-orchestrator.toml` |
| 7.35 | Kontrola D-pada 3 razy z rzędu: kroki 5, 6, 11, 13a | `b906bf2..252131e` | 2 (`0f9b82a`, `6d4c08c`) | 14: `focus.ts` (+82 / −21), `driver.ts` (+47 / −35), `raw-keys.ts`, kroki 5, 6 i 11, nowy `tools/check-dpad-title-steps.ps1`, 4 pliki testów (+833) |
| 7.36 | Domyślny port CDP Netflixa 9224 | `b7ca4a5..c45ed1f` | 1 (`d39ce29`) | 7: przykładowy `apps.json`, 4 skrypty `tools/check-*`, `ConfigValidationTests.cs`, AGENTS.md (1 zdanie) |

**Zakresy.** Plany 7.35 i 7.36 mają ten sam `baseline_revision` (`b906bf2`), bo Build lead budował je równolegle w worktree. Reguła skilla (zakres od baseline'u do następnego baseline'u) dałaby 7.35 pusty zakres, więc retro bierze zakres każdego wpisu z jego merge'a do `master` (`<merge>^1..<merge>`). `git_evidence.py` dla każdego: 1 merge, `merges_measured` 1 (pełny pomiar), `binary_revisions` 0. Plik ticketu 7.33, DW-144 i DW-145 dopisała Sofia po merge'u (`c527410`), poza zakresem wpisu.

**Praca na `master` między wersją 2 a 3, poza zakresami wpisów** (`7db84ba..HEAD`, 44 commity): plan odbioru i wyniki (`9955068`, `60cf7d7`, `695bcdc`, `45d9f1c`, `ae6c472`), wpisy 33–36 (`2451b8b`), skill `fp-orchestrator` i jego zmiany (`c9561da`, `a49cd2b`, `a3ea0b0`, `9b34492`, `2a5a1dc`), usunięcie `bmad-loop` (`46f543c`), reguły sesji i języka w AGENTS.md (`f292e7f`, `0fc22e3`, `b7ca4a5`), research ryzyka regulaminowego (`9a1bd96`), epic-osk (`310310c`), statusy wpisów (`0ed2f5a`, `b906bf2`, `2cae75a`, `21ea7e1`).

**Inwentarz dowodów.**
- Plik epiki (Notes z 2026-11-07), 4 plany (każdy z Verification i Auto Run Result; 7.34 i 7.35 z sekcją „Independent review”, 7.35 z „Weryfikacja przed scaleniem”), story files 7.33 i 7.34, wpisy 7.35 i 7.36 w `tickets.toml`, plan odbioru z wynikami P0–S8, rejestr DW-144…DW-154: dostępne.
- `git_evidence.py` dla 4 zakresów: kod 0.
- Poprzednia retro: wersja 2 tego pliku (`be69c4f`).
- Brak: logów sesji poza planami i handoffami (Build lead, sesje ticketów, sesje Review); śladów ETL 7.33 retro nie czyta (ok. 14 GB w `%LOCALAPPDATA%\MediaStation\bug23\`, czytnik TraceEvent poza repo). Lekcje procesowe opierają się więc na planach, nie na przebiegu sesji.

## Findings

### Stan otwartych ustaleń wersji 2

- **F1 (R2 na żywo) — korekta.** Wersja 2 uznała F1 za rozwiązane na podstawie kodu 0 kontroli D-pada w przebiegach 7.27–7.31. Odbiór pokazał, że ten dowód zależał od stanu konta: S3 był czerwony 2/2 (plan odbioru, S3 i S3 rerun 1), z czego krok 14 to usterka kontroli przy odcinku w czołówce (plan 7.34, Implementation Notes), kroki 5–6 to usterka kontroli przy podmianie elementów rzędu (DW-128) i jedna usterka produktu: ring znikał po przerysowaniu strony (plan 7.35, Design Notes, `-20261106-222235`). Po 7.34 i 7.35 kod wyjścia znów jest bramką (zob. R2, R3). Lekcja: P6.
- **N1 (DW-128) — rozwiązane.** Decyzja Sofii 2026-11-07 (auto): kroki 5 i 6 liczą ruch po tytule (`href`). 7.35: DW-128 `done 2026-11-08`; na żywo w 6 z 7 przebiegów Netflix podmienił elementy rzędu, a pomiar po tytule był zielony (plan 7.35, Auto Run Result). Uwaga: A11 wersji 2 przypisywało tę decyzję „Sofia + użytkownik”; zapadła jako (auto), więc idzie do potwierdzenia przy odbiorze (A23, punkt 9).
- **N2 (DW-135), N5 (DW-130…DW-134), N6 (`followTwin`)** — bez zmian, otwarte do odbioru (S9–S42 nie ruszyły). Przechodzą do A23.
- **N3 (DW-143)** — otwarte, odroczone do sweepu epic-osk; pomiar pauzy nadal niezainstalowany (AGENTS.md).
- **N4 (DW-126, DW-129).** DW-129 `done 2026-11-08` (zob. R3); DW-126 otwarty, 1/99 przebiegów; nowy DW-150 (krok 11, `keydown x24`, 1/99).
- **P5 (port 9222)** — rozwiązane przez 7.36 (zob. R5).
- **F8 (rozmiar) — korekta pomiaru.** Wersja 2 podała `driver.ts` 673 linie; `git show 7db84ba:web/page/drivers/netflix/driver.ts | wc -l` daje 744. Na `HEAD` 756 (+12 z 7.35). Największy plik produktu; bez nowej oceny „god class”, bo przyrost w tej remediacji jest mały.

### Nowe ustalenia (remediacja 7.33–7.36)

**R1 — Bug 23 leży poza MediaStation; obejście po stronie połączenia ekranu.** `[high → poza produktem]`
- Źródła: plan 7.33, „Wynik” i „Ograniczenia dowodu”; Notes epiki, Resolved 2026-11-07; DW-144, DW-145; `5a31cf5`.
- Zanik zaczyna się przy włączeniu HDCP przez CDM PlayReady w Edge, także w samym Edge bez MediaStation (próba 2, wariant B). Monitor szedł HDMI przez hub USB-C (DP Alt Mode), nie DisplayPort, jak zakładał ticket (`Source conflict:`). Wprost na HDMI UM760: zimny start i wybudzenie bez objawu (próby 5 i 6). Kod produktu bez zmian.
- Siła dowodu: 6 prób zamiast ≥ 15 + ≥ 15 (decyzje użytkownika w Decisions planu), bez kontroli A-B-A; wariant „zimny start, objaw na profilach, nie wraca” nieodtworzony (DW-145). „Poza MediaStation” jest dobrze podparte (próba 2), „przyczyną jest hub” to korelacja.
- Dyspozycja: **accept** jako wynik wpisu. Sprawdzenie obejścia (S6, S38, wybudzenie) i decyzja DW-144 idą do odbioru (A23, punkty 1–3).

**R2 — Krok 14 kontroli D-pada: przycisk pominięcia czołówki. Naprawione w kontroli; gałąź „nie dotyczy” nie zaszła na żywo.** `[medium]`
- Źródła: plan 7.34 (Implementation Notes, Auto Run Result, Independent review); DW-146, DW-147, DW-148.
- Przyczyna w kontroli, nie w produkcie: w S3 `progress-card` był odcinkiem w czołówce, gdzie produkt zgodnie z R5 stawia ring na `player-skip-intro`. Strażnik strony zatrzymuje klik w przyciski `PROMPTS`, a pokazany przycisk daje krokowi „nie dotyczy” z powodem. 8 przebiegów na żywo z 0 problemów `[14]`, ale wszystkie z `progress-card` w środku odcinka (`prompts: []`), więc ścieżka `catch` stoi tylko na `tools/check-watch-keys-prompt.ps1` (7 przypadków) i `check-watch-prompt.test.ts` (9).
- DW-148 (medium, niezweryfikowane): po kliku OK w `player-skip-intro` przy pauzie odtwarzacz stał, a strzałki nie przewijały (S3, przebieg 2). Strażnik kontroli już tego nie pokaże; to może być usterka R5 w produkcie albo zachowanie Netflixa.
- Dyspozycja: **accept** (naprawa); DW-148 **defer** do odbioru, w czołówce agendy (A23, punkt 5); DW-146, DW-147 **defer**.

**R3 — Kroki 5, 6, 11 i 13a. Rozstrzygnięte; jedna usterka produktu naprawiona, sprawdzona tylko testami.** `[medium]`
- Źródła: plan 7.35 (Design Notes, Auto Run Result, Independent review, Weryfikacja przed scaleniem); DW-128, DW-129 `done`; DW-150…DW-154 `open`.
- Kontrola: ruch ringu po tytule, okno braku ringu `$RingGapMs` 1250 ms, rejestrator klawiszy z rozbiciem. Produkt: `FocusRow.identity` i `FocusEngine.recover` (`focus.ts`), `identity: href` i `recover` w `onTick` i `onAction` (`driver.ts:559-564`, `:659-668`); OK po odzyskaniu tylko przywraca ring, bez kliku.
- Na żywo na końcowym kodzie (`6d4c08c`): `-032930`, `-033742`, `-034746` kod 0, `-034228` kod 1 tylko przez krok 17 (DW-113), wykluczony z werdyktu decyzją Build leada (plan 7.35, „Weryfikacja przed scaleniem”). Kroki 5, 6, 11, 13a bez problemów w 11 przebiegach wpisu.
- Odzyskanie ringu po przerysowaniu nie zaszło na żywo ani razu (2/92 przed wpisem), a produkt go nie loguje (DW-154), więc dowodem są tylko testy jsdom. Rząd odzyskania i marszu tytułów jest pozycyjny (DW-151); deduplikacja tytułów (DW-152); rejestrator bez modyfikatorów i `repeat` (DW-153).
- Dyspozycja: **accept**; DW-151, DW-152, DW-154 **defer** (odbiór, A23 punkt 6); DW-153 **fix now** (A21), bo bez niego następne wystąpienie DW-126 albo DW-150 nie wskaże przyczyny.

**R4 — Przegląd niezależny 7.35 cofnął zmianę produktu sprzeczną z AD-6 i epic-osk R1.** `[high, naprawione przed merge'em]`
- Źródło: plan 7.35, Independent review, P1. Budowa dodała 5-sekundowe okno, w którym driver zdejmuje fokus z pola na świeżym `/search` (DW-129). To przeczy AD-6 („`focusin` po pierwszym `screen` to prawdziwe `true`”) i decyzji epic-osk R1 (DW-109: autofokus otwiera OSK bez OK). Przegląd budowy przyjął fałszywą tezę „OSK otwiera się po OK” (Review Triage Log 7.35). Okno usunięte, krok 11h przyjmuje późny autofokus (`lateAutofocus`).
- Dyspozycja: **accept** (naprawione). Lekcja: P1.

**R5 — Port CDP 9224. Rozwiązane w repo; dwa nieaktualne zdania poza wpisem.** `[low]`
- Źródła: plan 7.36 (Implementation Notes, Auto Run Result, frontmatter `deferred`); AGENTS.md:33.
- `rg 9222` w `src tools web` zostawia tylko uzasadnione wyjątki; `check-browserhost-reconnect.ps1` z domyślnym portem exit 0 przy Nimbalyst na 9222 (`browserhost-reconnect-evidence-20261107-224512`); `Sample_config_files_are_valid` pilnuje 9224.
- Nieaktualne: `epic-osk/epic-osk.md` Constraints („Edge na 9222”) i P0.4 starego planu odbioru („port 9222 wolny”). Zdanie AGENTS.md o porcie straciło powód (9222 trzyma klient agenta). Config zainstalowany na ALDER niesprawdzony.
- Dyspozycja: **accept**; uzgodnienia w A13 i A22; P0.4 do nowego planu odbioru (A23, punkt 1).

**R6 — Samotesty modułu kontroli są czerwone na `master`.** `[medium]`
- Źródło: ta retro, `HEAD` `21ea7e1`, Windows PowerShell 5.1 i pwsh 7 (logi `%LOCALAPPDATA%\MediaStation\retro-verify\20261108-check-*.log`). W wersji 2 oba były zielone (39/39, 24/24).
  - `tools/check-checks-module.ps1`: kod 1, 2 problemy. `single-source`: funkcje modułu zdefiniowane poza nim, `check-dpad-title-steps.ps1:75,77` (`Note`, `Add-Jsonl`) i `check-watch-keys-prompt.ps1:116-181` (`Note`, `Add-Jsonl`, `Wait-For`, `Get-RunEntries`, `Send-Key`, `Save-Evidence`). `lock-callers`: `bug23-monitor.ps1:1583` zatrzymuje się na powodzie przez `Stop-NotStarted`, którego strażnik nie zna.
  - `tools/check-run-entries.ps1`: kod 1, `single-source`: `Get-RunEntries` zdefiniowane w `check-watch-keys-prompt.ps1`.
- Pliki weszły w 7.33 (`17470d1`), 7.34 (`67778f7`) i 7.35 (`0f9b82a`). W samotestach to zaślepki, a w `bug23-monitor.ps1` poprawne zatrzymanie inną funkcją, więc to nie błąd w działaniu, tylko strażnik, którego nikt nie uruchomił: `merge_checks` w `_bmad/custom/fp-orchestrator.toml:7-11` nie wymieniają ani `check-checks-module.ps1`, ani `check-run-entries.ps1`, a reguły z DW-140 nie ma w AGENTS.md (A13 wersji 2 nie wylądowało).
- Dyspozycja: **fix now** (A18). Lekcja: P2.

**R7 — Bramka scalenia `dotnet test` jest niestabilna (DW-149).** `[medium]`
- Źródła: DW-149; plan 7.34, Independent review („`dotnet test`: czerwony, 1 z 2711 w 3 z 4 pełnych przebiegów”).
- `BrowserHostTests.Smoke_without_watch_fails_at_the_navigation_deadline_and_closes_the_browser` pada pod obciążeniem pełnego przebiegu (`navigationTimeout` zamiast `errorScreen`), sam przechodzi. 7.34 scalono przy czerwonej bramce decyzją Build leada (C# gałęzi taki sam jak `master`). W 7.35, 7.36 i w tej retro (2 711 / 2 711) nie wystąpił.
- Dyspozycja: **fix now** (A19): bramka, którą trzeba omijać decyzją, przestaje odróżniać regresję od szumu.

**R8 — Krok 17 kontroli D-pada przerywa przebieg przy bramce profili (DW-113).** `[medium]`
- Źródła: DW-113 (aktualizacja 2026-11-08); plan 7.35, Auto Run Result (`-025419`) i „Weryfikacja przed scaleniem” (`-034228`).
- Po `Network.clearBrowserCookies` Netflix czasem pokazuje bramkę profili zamiast logowania, więc `[17] run aborted: login: no pageScreen error within 25 s`. 4 wystąpienia (`20261101-115628`, `-072538`, `20261108-025419`, `-034228`), z tego 2 z 11 przebiegów 7.35. Build lead wykluczył krok 17 z werdyktu 7.35 w planie; S3 kolejnego odbioru wymaga 3 przebiegów z kodem 0, więc ten szum trafi też do odbioru.
- Dyspozycja: **fix now** (A20).

**R9 — Narzędzie diagnostyczne 7.33 w repo.** `[low]`
- Źródło: plan 7.33, Auto Run Result. `tools/bug23-monitor.ps1` (2 125 linii, ASCII, samotest 97 asercji; w tej retro: `PASS: bug23-monitor self-test`). Wersja po `5c4f8ee` i `64d8c18` nie biegła na żywo (`-Install` z `/setowner`, agent z kontrolą `id`); próby 1–6 szły na kopii sprzed poprawek. Rozstrzygający odczyt ETL robił czytnik poza repo.
- Dyspozycja: **accept**: narzędzie zostaje na wypadek ponownego otwarcia 7.33 (DW-145). Ślady ETL (ok. 14 GB) usuwa użytkownik (A26).

**R10 — Granice kodu remediacji są rozłączne.** `[pozytyw]`
- 7.35 × 7.28: `onAction` obsługuje `watch` przed gałęzią `recover` (`driver.ts:525-557` przed `:559-564`), a `onTick` na `watch` kończy się przed `followTwin`/`recover` (`return` po `syncOverlay`).
- 7.35 × 7.27: `followTwin` stawia ring przez `focus.set(twin, carouselRows(document))`, więc `recover` zna kartę po bliźniaku (Independent review 7.35, P2).
- 7.35 × 7.36 (równolegle z `b906bf2`): zbiory plików rozłączne (`git_evidence.py`); 7.35 ma je w Never.
- 7.34 × 7.35: 7.35 budowane na merge'u 7.34; krok 14 zielony w przebiegach 7.35.
- 7.33 i 7.36 × AD-1: bez zmian kodu produktu poza testem i przykładowym configiem; 9224 w zakresie AD-11 (9220–9239).

### Diff-scope review (zawężony)

`bmad-review` nie był uruchomiony przez retro na całym diffie remediacji. Każdy wpis ma własne przeglądy: 7.33 dwa (29 i 40 uwag, 0 high), 7.34 przegląd budowy (29) i niezależny `bmad-review` (33, 10 medium), 7.35 przegląd budowy (32) i niezależny (33, 1 high: R4), 7.36 jeden (20, 0 medium). Retro przejrzała ręcznie diff produktu 7.35 (`driver.ts`, `raw-keys.ts`) i granice z R10. Nieprzejrzane: `focus.ts` `recoverOnce`/`identityIndex` poza testami (pokrywa przegląd niezależny 7.35), cały `bug23-monitor.ps1` poza wynikami samotestu, oraz granice z wersji 2 (7.28 × 7.12, 7.32 × 7.5/7.3, 7.12 × 7.19, 7.16 × 7.17). Niesprawdzone, nie czyste.

### Lekcje procesowe

**P1 — Przegląd niezależny łapie to, czego nie widzi przegląd budowy.** 7.35: high R4 (sprzeczność z AD-6 i decyzją innej epiki), przyjęta przez przegląd budowy na fałszywej tezie. 7.34: medium E1/E14 (klik w ukryty przycisk dawał „nie dotyczy” zamiast problemu). Obie sesje miały `followup_review_recommended: true`, więc po `2a5a1dc` przegląd i tak by biegł. Brakuje tego, by przegląd budowy dostawał jako `claims` decyzje architektury i innych epik dotyczące zmienianych plików (A24).

**P2 — Strażnik bez bramki gnije.** R6: samotesty modułu z 7.30 powstały, żeby kopie funkcji nie wróciły, a trzy wpisy z rzędu dodały je w nowych skryptach, bo nic ich nie uruchamia przy scaleniu. Wersja 2 przewidziała to (A13, DW-140), pozycja nie wylądowała.

**P3 — Naprawy rzadkich stanów na żywo nie mają sygnału.** Gałąź „nie dotyczy” kroku 14 (7.34), odzyskanie ringu po przerysowaniu (7.35) i wcześniej reguła nakładki (7.28) stoją wyłącznie na testach, bo stanu nie da się wywołać bez nadzoru; DW-154 mówi wprost, że nawet przyszłe wystąpienie na żywo nie będzie widoczne w logu. Odbiór może je zobaczyć tylko okiem użytkownika (A25).

**P4 — Założenie o sprzęcie w tickecie było błędne.** 7.33 szukał przyczyny przy „DELL po DisplayPort”; połączenie szło przez hub USB-C. Plan odbioru zapisał w P0.5 tylko „monitor Dell”. Notes epiki (2026-11-07) już każą zapisać ekran i jego połączenie w P0.5 kolejnego odbioru; to działa tylko, jeśli nowy plan odbioru to wymaga (A23, punkt 1).

**P5 — Budowa w worktree i Build lead.** 4 wpisy, każdy z jednym merge'em i planem z dowodami na UM760; żywe przebiegi szły po kolei (jedna sesja na żywej maszynie, AGENTS.md). Dwa odstępstwa od `verify` zapisane jako decyzje (auto) Build leada: merge 7.34 przy DW-149 i wykluczenie kroku 17 w 7.35. Oba są jawne i źródłowe, ale oba to bramki omijane decyzją (R7, R8).

**P6 — Werdykt maszynowy o żywej kontroli zależy od stanu konta.** Wersja 2 uznała R2 za wykazane na przebiegach z jednym stanem konta (`progress-card` w środku odcinka, rząd 0 bez przerysowania); odbiór trafił na inny stan i dał 2/2 czerwone. Dowód żywy powinien podawać stan konta, w którym go zebrano, a retro nie powinna traktować go jak dowodu ogólnego (dotyczy też tej wersji: 11 przebiegów 7.35 i 8 przebiegów 7.34 miało ten sam stan `progress-card`).

## Behavior verification

Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), 2026-11-08, na `HEAD` `21ea7e1`, drzewo czyste przed i po:
- `dotnet build MediaStation.slnx -c Release`: kod 0. `dotnet test --solution MediaStation.slnx -c Release --no-build`: **2 711 / 2 711**, 0 pominiętych, kod 0 (DW-149 nie wystąpił).
- `web/`: `npm run contracts` 0, `npm run typecheck` 0, `npx vitest run`: 45 plików, **1 731 / 1 731**, kod 0 (wersja 2: 41 plików, 1 687). `npm ci` pominięte: `web/package.json` i `web/package-lock.json` bez zmian w `7db84ba..HEAD`.
- Samotesty narzędzi, Windows PowerShell 5.1 i pwsh 7:

| Skrypt | Wynik | Uwagi |
|---|---|---|
| `tools/check-dpad-verdict.ps1` | kod 0, „All verdict cases passed” | oba |
| `tools/check-watch-keys-prompt.ps1` | kod 0, 7 przypadków | oba (7.34) |
| `tools/check-dpad-title-steps.ps1` | kod 0, 11 przypadków | oba (7.35) |
| `tools/bug23-monitor.ps1 -SelfTest` | kod 0 | 5.1 (7.33) |
| `tools/check-checks-module.ps1` | **kod 1**, 2 problemy | oba; R6 |
| `tools/check-run-entries.ps1` | **kod 1**, 1 problem | oba; R6 |

Dowody żywe z planów (zebrane przez sesje ticketów i Build leada na UM760, nie powtarzane przez retro):
- 7.35 na końcowym kodzie `6d4c08c`: `check-netflix-dpad.ps1` `-032930`, `-033742`, `-034746` kod 0, `-034228` kod 1 tylko przez krok 17 (DW-113).
- 7.34: 8 przebiegów z 0 problemów `[14]` (`20261107-212156` … `-222706`), wszystkie kod 1 przez krok 5 (DW-128, przed 7.35).
- 7.36: `check-browserhost-reconnect.ps1` exit 0 z `cdpConnected` na 9224 przy Nimbalyst na 9222.
- 7.33: 6 prób z użytkownikiem (tabela prób w planie), objaw tylko przez hub.
- Odbiór 2026-11-06 (build `73a5ef2`, po 7.32): S1 `check-smoke.ps1` pass po powtórce, S2 `check-netflix-pause.ps1` pass, S4 7 z 9 kontroli exit 0. To zamyka punkt (3) A12 wersji 2 (smoke i pauza po 7.32).

Nieuruchomione przez retro, z powodem:
- Żywe kontrole Netflixa (prawdziwe konto, jedna sesja na żywej maszynie naraz, AGENTS.md). Kod po ostatnich żywych przebiegach 7.35 zmienił tylko 7.36 (domyślne porty skryptów, przykładowy config, AGENTS.md), więc ścieżka `check-netflix-dpad.ps1` na `HEAD` jest ta sama co na `6d4c08c`.
- Odcinek w czołówce (DW-148), przerysowanie rzędu (DW-154), ekrany przerywające, TV, uśpienie, dźwięk, fizyczny pilot: tylko odbiór użytkownika.

## Previous-retro follow-through

### Z wersji 2 tej retro (Action items A5, A8, A11–A17)

| Pozycja (owner) | Wylądowała? | Dowód |
|---|---|---|
| A5 Odbiór na UM760 przez `fp-acceptance` (użytkownik) | częściowo | plan `9955068`, wyniki P0–S8 (`695bcdc`), przerwanie po S8 (`ae6c472`); brak werdyktu |
| A8 Skalibrować `max_tokens_per_story` (autor loopa) | nie dotyczy | `bmad-loop` usunięty (`46f543c`); budowa idzie przez `fp-orchestrator` |
| A11 Rozstrzygnąć metrykę kroków 5–6 na rzędzie kołowym (Sofia + użytkownik) | tak, jako (auto) | Notes wpisu 7.35 (decyzja Sofii 2026-11-07 (auto)), DW-128 `done 2026-11-08`; potwierdzenie użytkownika: A23, punkt 9 |
| A12 Lista dla `fp-acceptance` (użytkownik; Sofia) | częściowo | plan odbioru zawiera punkty (1)–(6) (S4, S10, S25, S33, S34 i in.); wykonane: (3) S1 i S2 pass po 7.32; (4) S4 7 z 9, DW-142 nadal `open`; (5) częstość DW-126 i DW-129 z 7.35; reszta po S8 nie ruszyła |
| A13 AGENTS.md: przykład DW-96 (DW-127), reguła modułu (DW-140) (`bmad-project-context` / Sofia) | nie | AGENTS.md:43 nadal „step 5 … DW-96”; DW-127 i DW-140 `open`; skutek: R6 |
| A14 `Wait-ForegroundLock` w sześciu kontrolach i drobne DW (Sofia → dev loop) | nie | DW-137, 138, 139, 141, 143 `open`; zgodnie z planem: sweep epic-osk |
| A15 Dwie propozycje ADR (użytkownik) | nie | brak plików `adr-*` w `web/page/drivers/netflix/` i `web/page/runtime/`; propozycje przeniesione niżej |
| A16 Ręczne retro po remediacji (autor loopa / Orchestrator) | tak, w innej formie | `bmad-loop` usunięty; tę retro zlecił Orchestrator krokiem 3 `fp-orchestrator` |
| A17 Usunąć katalog worktree 7.30 (użytkownik) | tak | `.bmad-loop/` nie istnieje (sprawdzone 2026-11-08) |

### Z `epic-browserhost`

A7 (zapisywać koniec zakresu): nie dotyczy po usunięciu `bmad-loop`; zakresy remediacji wyznaczają merge'e wpisów do `master` (Epic summary).

## Action items

Wszystkie to propozycje; nic nie zostało zastosowane. Pozycje naprawcze wracają do Sofii jako nowe wpisy; lista odbioru zasila nowy plan `fp-acceptance` (`new-pass`); uzgodnienia idą do właścicieli plików.

### Pozycje naprawcze (do budowy, do Sofii jako nowe wpisy)

| ID | Proponowany tytuł wpisu | Źródło | Waga | Owner |
|---|---|---|---|---|
| A18 | Samotesty modułu kontroli (`check-checks-module.ps1`, `check-run-entries.ps1`) znów przechodzą na `master` i biegną przy każdym scaleniu zmiany w `tools/` | R6; DW-140 | medium | Sofia → Build lead |
| A19 | Test `Smoke_without_watch_fails_at_the_navigation_deadline_and_closes_the_browser` nie pada pod obciążeniem pełnego `dotnet test` | R7; DW-149 | medium | Sofia → Build lead |
| A20 | Krok 17 kontroli D-pada nie przerywa przebiegu, gdy po wyczyszczeniu ciasteczek Netflix pokaże bramkę profili zamiast logowania | R8; DW-113 | medium | Sofia → Build lead |
| A21 | Rejestrator klawiszy kontroli D-pada zapisuje modyfikatory i `repeat`, żeby następne DW-126 albo DW-150 wskazało przyczynę | R3; DW-153 | low | Sofia → Build lead |

Uwagi do pozycji:
- A18: dwie drogi i obie są do decyzji wpisu: strażnik pomija zaślepki w samotestach (np. znacznik albo lista samotestów) i zna `Stop-NotStarted`, albo samotesty biorą funkcje z modułu; plus wpis w `merge_checks` (`_bmad/custom/fp-orchestrator.toml`) przy zmianie `tools/*.ps1`. Kryterium: oba samotesty kod 0 w 5.1 i 7.
- A20 i A21 dotykają tej samej kontroli i są małe; Sofia może je połączyć w jeden wpis. A20 nie może zmienić tego, co krok 17 dowodzi (logowanie po wyczyszczeniu ciasteczek), tylko obsłużyć bramkę profili jak stan, a nie jak awarię.
- Wszystkie cztery to narzędzia i testy, nie wymagania R1–R18; żadna nie blokuje kolejnego odbioru, ale A19 i A20 decydują, czy S3 i bramka scalenia dadzą wiarygodny wynik.

### Uzgodnienia specyfikacji i kontekstu agenta (bez budowy)

| ID | Pozycja | Źródło | Owner |
|---|---|---|---|
| A13 | AGENTS.md: przykład znanego czerwonego kroku na aktualny (DW-127); reguła, że nowe `tools/*.ps1` importują `MediaStation.Checks.psm1` (DW-140); zdanie o porcie Edge z powodem: 9222 trzyma klient agenta (7.36, `deferred`). | DW-127, DW-140, R5 | `bmad-project-context` |
| A22 | `epic-osk/epic-osk.md` Constraints: „Edge na 9222” → port kafelka `netflix` z `apps.json`. | R5; plan 7.36, Ryzyka resztkowe | Sofia |

### Lista odbioru (do nowego planu `fp-acceptance`)

| ID | Pozycja |
|---|---|
| A23 | (1) **P0:** ekran (TV albo monitor) wprost na HDMI UM760; P0.5 zapisuje ekran i połączenie (port UM760, hub, przejściówka); P0.4 sprawdza, że `apps.json` UM760 ma `netflix` na 9224 i że 9224 jest wolny (Nimbalyst na 9222 zostaje). (2) **Obejście 7.33:** S6 (pierwszy start z kafelka po zimnym starcie), S38 (start na TV bez czarnego ekranu i szumu, DW-59) i prawdziwe wybudzenie; objaw przy połączeniu wprost otwiera 7.33 na nowo (wtedy DW-145), przez hub to znany wynik. (3) **DW-144, decyzja produktowa:** czy ekran użytkownika musi zostać na hubie; jeśli tak, Sofia robi z tego story, jeśli nie, zamyka. (4) **S3:** 3 przebiegi kontroli D-pada z kodem 0; krok 17 przy DW-113 wykluczony jawnie, dopóki A20 nie jest zbudowane; krok 14 może dać „nie dotyczy” z powodem (DW-147), co nie jest porażką. (5) **DW-148 w czołówce agendy (S16):** pauza w czołówce, OK na „Pomiń czołówkę”, potem strzałki; przesuwa prawdziwe konto, więc za zgodą użytkownika; brak przewinięcia to wpis dla Sofii. (6) **Ring po przerysowaniu strony (DW-154, DW-151) i rzędy kołowe (N6):** w S10 użytkownik patrzy, czy ring kiedykolwiek znika na dłużej albo skacze do innego rzędu; produkt tego nie loguje, więc to obserwacja. (7) **Pole wyszukiwania (7.35, R4):** późny autofokus Netflixa na świeżym `/search` zostaje, pierwsza strzałka go zdejmuje (AD-6, epic-osk R1). (8) **S4:** `netflix-playback` z kartą serialu z postępem (użytkownik ogląda chwilę odcinka przed S4, Notes 2026-11-07); `moonlight-return` nie dotyczy bez hosta. (9) **Decyzje (auto) remediacji do potwierdzenia:** metryka po tytule w krokach 5–6 (Sofia, 2026-11-07); OK po odzyskaniu ringu bez kliku (7.35, 2026-11-08); usunięcie okna pola (Review 7.35, 2026-11-08); port 9224 (Sofia, 2026-11-07); merge 7.34 przy DW-149 i wykluczenie kroku 17 w 7.35 (Build lead); S4 i S7 bez wpisów (Sofia, 2026-11-07); plus dwie decyzje z wersji 2 (`profileGate`, bramka PO wpisu 3). (10) **Reszta listy z wersji 2, nieuruchomiona:** S9–S42, w tym DW-130…DW-134 (S33, S34, S17), DW-135 i DW-136 (S25, trasa D-padem do `/watch`), Done when 3 i 5 na TV, DW-40, DW-51, DW-123. |

### Proces i porządki

| ID | Pozycja | Źródło | Owner |
|---|---|---|---|
| A24 | Przegląd budowy dostaje jako `claims` decyzje architektury (AD) i innych epik, które dotyczą zmienianych plików, żeby soczewka intent-alignment widziała sprzeczności typu R4. | P1, R4 | Orchestrator (`fp-orchestrator`) / Smithy |
| A25 | Wpis, który naprawia rzadki stan na żywo, ma w `verify` sygnał w logu, po którym następne wystąpienie będzie widoczne, albo mówi, dlaczego go nie ma (wzór: DW-154). | P3 | Sofia |
| A26 | Porządki użytkownika: usunąć ślady ETL 7.33 (ok. 14 GB, `%LOCALAPPDATA%\MediaStation\bug23\`), gdy nie będą potrzebne; sprawdzić `apps.json` na ALDER (kafelek `netflix` na 9222, 7.36 `deferred`); zdecydować o worktree `%TEMP%\ms-ctrl` (`d456f83`, odłączony HEAD z 2026-10-23, nie z tego runu). | R9, R5 | użytkownik |
| A27 | Decision records: zob. sekcja niżej (trzy propozycje). | 7.27, 7.28, 7.35 | użytkownik zatwierdza; zapis `bmad-retrospective` interaktywnie |

## Decision records

Sprawdzone decyzje z planów 7.33–7.36 testem „trudna do odwrócenia, zaskakująca bez kontekstu, wynik kompromisu, nigdzie jeszcze nie zapisana”. Istniejące ADR: `src/MediaStation.App/Hosts/Browser/adr-browserhost-strips-compat-layer-from-browser-env.md`, `adr-browserhost-profile-lock-and-port-preflight.md`.

Nie przechodzą: wynik 7.33 (to ustalenie o sprzęcie, nie decyzja w kodzie; zapisane w Notes epiki i DW-144/145); strażnik i „nie dotyczy” kroku 14 w 7.34 (odwracalne, w kontroli, pilnowane samotestem); metryka po tytule w 7.35 (decyzja w Notes wpisu, odwracalna w kontroli); zostawienie późnego autofokusu w 7.35 (już w AD-6 i epic-osk R1); port 9224 w 7.36 (config w zakresie AD-11).

Propozycje (headless: nie zapisano żadnego pliku):
1. **`adr-focus-engine-recovers-ring-by-card-identity-after-redraw.md`** (obok `web/page/runtime/`). Plan 7.35, commity `0f9b82a`, `6d4c08c`. Kontekst: Netflix czasem przerysowuje całą stronę nowymi elementami z tymi samymi `href` (`-20261106-222235`), a ring wypadał z DOM i wracał na pierwszą kartę pierwszego rzędu. Decyzja: rząd może podać `identity`; silnik pamięta tożsamość i indeks rzędu ringu i po wypadnięciu elementu stawia ring na jedynej karcie tej tożsamości w tym rzędzie, w spoczynku; OK, które tylko odzyskało ring, nie klika. Dlaczego: Design Notes i Independent review planu 7.35 (OK nie kliknie karty, której użytkownik nie widział z ringiem); koszt: rząd pozycyjny (DW-151) i brak logu (DW-154).
2. **`adr-netflix-driver-treats-non-chrome-watch-buttons-as-overlay.md`** (z wersji 2, bez zmian; plan 7.28, `cddb27d`).
3. **`adr-focus-engine-places-ring-by-measured-carousel-travel.md`** (z wersji 2, bez zmian; plan 7.27, `3ed546f`).

## Acceptance verdict

**accepted-with-open-items** (werdykt maszynowy, kryteria `declared`: Requirements R1–R18 i Done when 1–5 z pliku epiki). To nie jest odbiór: epika czeka na nowy odbiór użytkownika na UM760.

- Wszystkie 36 wpisów skończone; `pending_tickets` puste.
- Remediacja nie zmieniła wymagań (Notes epiki, 2026-11-07) i zamknęła to, co przerwało odbiór albo go zakłócało: bug 23 ma przyczynę poza MediaStation i obejście (R1), kontrola D-pada znów jest bramką R2 i R5 na żywo (R2, R3: kod 0 na końcowym kodzie, kroki 5, 6, 11, 13a, 14 bez problemów), jedna usterka produktu (ring po przerysowaniu) naprawiona w silniku (R3), kafelek nie koliduje z klientem agenta (R5).
- Spełnione według dowodów z odbioru po 7.32: R11 i Done when 2 (S1 pass), Done when 3 w kontroli (S2 pass); R1 na prawdziwej stronie w zakresie `netflix-screens` (S4).
- Na `HEAD`: .NET 2 711 / 2 711, Vitest 1 731 / 1 731, kontrakty i typecheck zielone, samotesty kontroli D-pada zielone.
- **Otwarte, śledzone (nie blokujące wymagań):** R6 (samotesty modułu czerwone), R7 (DW-149), R8 (DW-113), DW-148 (możliwa usterka R5, niezweryfikowana), DW-144…DW-147, DW-150…DW-154, oraz z wersji 2 N2, N3, N5, N6 i DW-136…DW-142. R6, R7 i R8 dotyczą narzędzi i testów, nie produktu, więc nie zmieniają werdyktu, ale idą do budowy (A18–A21).
- **Niewykazane do odbioru:** Done when 5 (cały wieczór na TV), Done when 3 okiem użytkownika, R18 na prawdziwych ekranach, R5 przy przycisku czołówki (DW-148), obejście 7.33 przy połączeniu wprost (S6, S38, wybudzenie).

Decyzja człowieka nadpisuje ten werdykt. Odbiór użytkownika nie ma werdyktu; tylko jego „accepted” pozwala Sofii zamknąć epikę.

## Open questions

- Czy ekran użytkownika musi zostać podłączony przez hub USB-C (DW-144: story z łagodzeniem po wybudzeniu albo zamknięcie)?
- Czy puścić w odbiorze scenariusz DW-148 (pauza w czołówce, OK na przycisku pominięcia), który przesuwa prawdziwe konto?
- Czy A20 i A21 mają być jednym wpisem i czy A18–A21 budować przed kolejnym odbiorem, czy obok niego (A19 i A20 wpływają na wiarygodność S3)?
- Czy trzy propozycje ADR (A27) mają być zapisane?

## Assumptions

- Epika z wywołania `-H _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad`, `tickets.py status <folder>`. Istniejący plik retro (wersja 2) załadowany i uzgodniony z bieżącymi dowodami; jego treść jest w historii gita (`be69c4f`), więc ta wersja streszcza F1–F9 i N1–N6, zamiast je powtarzać.
- `pending_tickets` puste; żaden wpis nie stoi na `built`.
- Zakresy wpisów 7.33–7.36 wzięte z ich merge'y (`<merge>^1..<merge>`), a nie z kolejnych baseline'ów, bo 7.35 i 7.36 mają wspólny baseline i były budowane równolegle; commity na `master` poza tymi merge'ami uznane za pracę poza wpisami.
- Werdykt **accepted-with-open-items** wydany bez decyzji człowieka: brak niespełnionego wymagania wykazanego w dowodach; R6, R7, R8 uznane za nieblokujące, bo dotyczą narzędzi i testów; DW-148 uznany za nieblokujący, bo niezweryfikowany i sprawdzany w odbiorze.
- Pozycje A18–A21 jako naprawcze (do budowy), A13 i A22 jako uzgodnienia, A23 jako lista odbioru, A24–A27 jako proces i porządki: podział i wagi to propozycje retro (auto, 2026-11-08), bez zgody użytkownika.
- Żywe kontrole Netflixa nieuruchomione przez retro; użyte dowody z planów 7.33–7.36 i z odbioru 2026-11-06.
- `bmad-review` nieuruchomiony na całym diffie remediacji; zawężenie opisane w „Diff-scope review”.
- Faza dyskusji zespołu pominięta (tryb headless). Żaden plik ADR nie został zapisany.
- Weryfikacje offline na `HEAD` zmieniły tylko pliki ignorowane przez git (wygenerowane typy, `bin/`, `obj/`, logi w `%LOCALAPPDATA%\MediaStation\retro-verify\20261108-*`); `git status` czysty po przebiegu.
