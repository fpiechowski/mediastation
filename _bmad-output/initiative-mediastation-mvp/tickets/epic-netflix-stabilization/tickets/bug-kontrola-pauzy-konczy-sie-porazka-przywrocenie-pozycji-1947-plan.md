---
title: 'Kontrola pauzy przywraca pozycję konta także po seeku na klatkę kluczową (9c2)'
type: 'bugfix'
ticket: '2'
created: '2026-11-09'
status: 'built'
baseline_revision: 'e731234c487f6ede713b2caf03d3658f4530e3db'
route: 'oneshot'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: true
context:
  - '{project-root}/AGENTS.md'
warnings: []
deferred:
  - summary: >-
      Chybienie seeka z S2 (cel 1948,32 s, lądowanie 0,41 s) jest niewyjaśnione; droga powrotna seekuje wtedy jeszcze dwa razy w ten sam cel bez dowodu, że to trafia (DW-165).
    evidence: |-
      Nie wróciło w 9 przebiegach 2026-11-09 i nie pasuje do odstępu klatek ~6,4 s. Rozstrzygnie przebieg z takim chybieniem i próbkami czasu po każdym seeku.
    location: >-
      tools/check-netflix-pause.ps1 (Get-RestoreNext, Restore-Position)
    severity: medium (unverified)
  - summary: >-
      Każdy przebieg może cofać pozycję tytułu na koncie o ~5–6 s, bo „pozycja sprzed przebiegu” to punkt wznowienia Netflixa, nie zapis na koncie (DW-166).
    evidence: |-
      Przywrócenie 3284,625 s (-144410, restore 0 s), a start kolejnych przebiegów ~3279 s (-144941), ~3274 s (-145506), 3268,62 s (-150400) i 3268,62 s (-151321).
    location: >-
      tools/check-netflix-pause.ps1 (start z kroku 2, krok 9, 9c2)
    severity: medium
  - summary: >-
      tools/check-netflix-playback.ps1 ma tę samą jednorazową drogę powrotną co kontrola pauzy przed 12.2 (DW-167).
    evidence: |-
      Rekord restore z jednym seekiem i odczytem; nie otwiera tytułu w dokumencie /browse, więc dziś powinien trafiać jak krok 9.
    location: >-
      tools/check-netflix-playback.ps1:~500
    severity: low
  - summary: >-
      Dwa tytuły na prawdziwym koncie mają inną pozycję niż przed budową 12.2; decyzja należy do użytkownika (DW-168).
    evidence: |-
      Tytuł ~2149 s: ~18 s → ~6,04 s (przebiegi na kodzie bazowym i diagnostyczne), nie przywrócony, bo zniknął z kart postępu. Tytuł ~8309 s: 3284,625 s → ~3268,6 s (po naprawie błędnego tymczasowego nadpisania i dryfie z DW-166). Przebieg -143626 krótko odtworzył 11 tytułów.
    location: >-
      konto Netflix, profil kafelka netflix
    severity: low
---

<intent-contract>

## Intent

**Problem:** `tools/check-netflix-pause.ps1` kończy się kodem 1, bo `Restore-Position` w kroku 9c2 (tytuł otwarty `history.pushState` w dokumencie `/browse`) seekuje odtwarzacz Netflixa, a ten ląduje na klatce kluczowej do ~6,5 s przed celem i tam stoi; odczyt przez 10 s nie wchodzi w tolerancję 5 s, kontrola zgłasza `restore`, a przez to `browseTitleRan` jest `false` (warunek `$problems.Count -eq $browseProblemsMark`). Każdy taki przebieg cofa też pozycję odcinka na prawdziwym koncie o kilka sekund.

**Approach:** `Restore-Position` po seeku, który wylądował przed celem w zasięgu dogonienia, puszcza odcinek do celu i zatrzymuje go (`video.play()`/`video.pause()` sondy); w innym chybieniu seekuje jeszcze raz (najwyżej 3 próby). Decyzja o następnym kroku to czysta funkcja z samotestem. Problem `restore` podaje pozycję sprzed przebiegu, pozycję po przywróceniu, krok i numer karty postępu odcinka (bez tytułu i id).

</intent-contract>

## Tasks & Acceptance

**Execution:**
- [x] `tools/check-netflix-pause.ps1` -- czysta `Get-RestoreNext` (`done` / `seekAhead` / `seek` / `stop`; dogonienie odtwarzaniem zastąpione drugim seekiem za pozycję, decyzja (auto) w Implementation Notes), `Restore-Position` z próbami (nad `Invoke-SelfTest`), rekord `restore` z `stage`, `card`, `duration`, `start`, `at`, `offset`, `attempts`, `ahead`; `Get-RestoreProblems` z obiema pozycjami, krokiem, kartą i długością tytułu; nagłówek kroków 9 i 9c2; samotesty decyzji, treści problemu i pętli na symulowanym odtwarzaczu.
- [x] Usunąć tymczasową diagnostykę `DIAG` i nadpisania `MS122_*` z budowy.

**Acceptance Criteria:**
- Given zalogowany Netflix na UM760, when `tools/check-netflix-pause.ps1` biegnie dwa razy po kolei, then oba przebiegi dają kod 0, `browseTitleRan: true` i brak problemu `restore` (AC1).
- Given pozycja odcinka przed przebiegiem, when kontrola kończy przebieg, then rekordy `restore` w `measurements.jsonl` mają `at` w tolerancji od `start`, a przy większej różnicy problem nazywa obie pozycje, krok i kartę (AC2).
- Given `-SelfTest` w PS 5.1 i pwsh 7, when biegnie, then kod 0, a nowe przypadki padają na kodzie z `baseline_revision` (AC3).

## Implementation Notes

**Route oneshot:** jedna zmiana w jednym skrypcie kontroli, bez kodu produktu.

**Maszyna:** ran on UM760 (`MEDIASTATION` / `F7BSI` / `EliteMini Series`), 2026-11-09, worktree `nightly-wave`, gałąź `ticket/12.2-kontrola-pauzy-konczy-sie-porazka-przywrocenie`. Przed przebiegami: brak procesu MediaStation i brak Edge z `--remote-debugging-port` (żaden osierocony kiosk nie trzymał 9224 ani 9235).

**Diagnoza:**
- `browseTitleRan false` (S2, `netflix-pause-evidence-20261108-110358`, rekord `browse-title`): wszystkie pola kroku 9c2 `true`, `gaps []`; `ran` jest `false` tylko przez problem `restore` dodany w tym kroku (`$problems.Count -eq $browseProblemsMark`). Wspólnej przyczyny z 12.1 na `/browse` nie ma — Assumption epiki obalona dla wpisu 2.
- Ujemna pozycja: na kodzie `e731234` reprodukcja w pierwszym przebiegu (`netflix-pause-evidence-20261109-140535`, `restore: -5.71 s`). Diagnostyka (`%TEMP%/ms-12.2/diag1.log`, `diag2.log`): w 9c2 jedna sesja odtwarzacza (`watch`) i jeden `<video>` w widoku odtwarzacza, więc sonda czyta właściwy element; seek do 12,459 s i do 6,417 s ląduje oba razy na 6,042 s i stoi (próbki co ~110 ms: stara wartość, potem od razu lądowanie). W kroku 9 (dokument z `location.assign`) seek trafia dokładnie (14,5 → 12,459 s).
- Seek ląduje na ostatniej klatce kluczowej strumienia ≤ celu, w obu dokumentach. Start z kroku 2 to punkt wznowienia Netflixa, więc klatka strumienia z `location.assign`, i krok 9 trafia w niego dokładnie; tytuł otwarty w dokumencie `/browse` dostaje strumień z innymi klatkami (odstęp ~6,4 s), więc cel wypada między nimi. Cel spoza klatek (18,0 s) ląduje krótko też w kroku 9 (16,88 s). S2 (1948,32 → 0,41 s) do tego nie pasuje i zostaje niewyjaśnione (DW-165).
- Skutek dla konta: tytuł karty 3 cofał się z przebiegu na przebieg (~18 s → ~12,9 s → 6,4 s → 6,04 s); drugi przebieg diagnostyczny przeszedł (kod 0) tylko dlatego, że cel stał już na klatce kluczowej.

**Zmiana (`tools/check-netflix-pause.ps1`, `tools/check-self-test-stubs.psd1`):**
- `Get-RestoreNext` (czysta): `done` w tolerancji 5 s; `seekAhead` przy lądowaniu krótszym o 5–20 s (raz: seek do pozycji + 4,5 s, na następną klatkę); `seek` do pozycji przy innym chybieniu albo braku czasu; `stop` po 3 seekach.
- `Restore-Position -Stage` (przeniesiona nad `Invoke-SelfTest`): pętla seeków wg `Get-RestoreNext`; lądowanie = czas w tolerancji albo czas, który ruszył od wartości sprzed seeka i stanął (zamiast zawsze 10 s czekania); `sought` od nowa przy każdej próbie; `offset` liczony także po wyjątku. Rekord `restore` w `measurements.jsonl`: `sought` i `offset` na wierzchu jak dotąd, a pod `step` `stage`, `card`, `duration`, `start`, `at`, `offset`, `attempts`, `ahead`.
- `Get-RestoreProblems`: krok (`way back`, `browse title`, `finally`), miejsce tytułu wśród kart postępu i jego długość (kolejność kart zmienia się między przebiegami), pozycja po przywróceniu („with no position read”, gdy żadnej), pozycja sprzed przebiegu i różnica (AC2).
- Nagłówek: kroki 9 i 9c2.
- Samotest: 18 nowych przypadków (decyzja z granicami 5 s i 20 s, treść problemu, 4 przebiegi `Restore-Position` na symulowanym odtwarzaczu z klatkami z 9c2), 161 razem; stuby `Note`, `Add-Jsonl`, `Wait-For` wpisane do `check-self-test-stubs.psd1`.

**Decyzja (2026-11-09 (auto)):** zamiast dogonienia odtwarzaniem z Approach w intent-contract — drugi seek za pozycję. Pomiar: `video.play()` sondy po krótkim lądowaniu nie ruszył czasu ani w kroku 9 (strona ukryta), ani w 9c2 (po powrocie z kafelka strona trzyma pauzę do OK, co sprawdza krok 4), oba razy −1,12 s po 11 s czekania (`%TEMP%/ms-12.2/repair.log`). Seek za pozycję nie walczy z produktem i daje `at` w tolerancji. Konto może skończyć do 4,5 s za pozycją sprzed przebiegu zamiast do 6,5 s przed nią.

**Konto (prawdziwe, AC2; DW-168):**
- Tytuł A (długość ~2149 s, karta 3 w pierwszych przebiegach): ~18 s przed pierwszym przebiegiem, ~6,04 s po przebiegach na kodzie bazowym i diagnostycznych (`run1`, `diag1`, `diag2`) — ta sama wada co w S2. Potem nie było go wśród kart postępu na `/browse` (lista urosła z 4 do 11 kart), więc nie został przywrócony.
- Tytuł B (długość ~8309 s): błąd budowy w przebiegu naprawczym — tymczasowe nadpisanie celu na 18 s (pomyślane dla A) trafiło w B, bo kolejność kart się zmieniła: 3284,625 s → 16,88 s. Naprawione przebiegiem z tymczasowym seekiem B na 3284,625 s przed krokami 3–9 (`netflix-pause-evidence-20261109-144410`, PASS, `restore` 0 s w kroku 9 i 9c2; zapis na koncie przez zamknięcie z `/watch` w 9b). Po drodze: przebieg z samym seekiem w `finally` (`-143834`) nie zapisał pozycji na koncie, a przebieg na B od ~11 s (`-143932`) dał 16 problemów w krokach 5–8 i przerwanie w 8c — stan konta (początek filmu), nie ta zmiana.
- Przebieg wyboru (`-143626`, kod 2) krótko odtworzył 11 tytułów od ich punktu wznowienia i je wstrzymał (jak kontrola robi z tytułami nieużytecznymi).
- Po budowie B stoi na ~3268,6 s: start kolejnych przebiegów malał o ~5,6 s mimo dokładnego przywrócenia (DW-166), ostatnie dwa bez zmiany.
- Wszystkie tymczasowe nadpisania (`MS122_*`) i diagnostyka usunięte; nie ma ich w commicie.

**Mutacja (AC3):** `%TEMP%/ms-12.2/mutant`: `Get-RestoreNext` = jeden seek (`done`/`stop`) i `Get-RestoreProblems` z `e731234` → `SELFTEST FAIL: 6 of 153` (przed przypadkami pętli). `%TEMP%/ms-12.2/mutant2`: cel drugiego seeka zawsze = pozycja → `restore run: a key frame short, then the next one past the position` czerwony z dokładnie sygnaturą 9c2 (3 seeki, 6,04 s, −6,42 s, problem `restore (browse title)`).

## Plan Change Log

- 2026-11-09 (przegląd niezależny): Approach w intent-contract mówi o dogonieniu odtwarzaniem (`video.play()`/`video.pause()`); kod robi drugi seek 4,5 s za pozycję, raz, przy lądowaniu 5–10 s krótszym (po przeglądzie: było 5–20 s), nigdy jako ostatni seek. Podstawa: decyzja (auto) w Implementation Notes i `## Independent review`.

## Review Triage Log

### 2026-11-09 — Review pass
- verdicts: 31 findings — high 0, medium 7, low 18, false 4, maybe-false 2
- findings:
  - `[maybe-false]` `[defer]` (blind 1) Chybienie S2 o ~1948 s niewyjaśnione, a `seek` w ten sam cel jest niesprawdzony — rozstrzygnie przebieg z takim chybieniem; DW-165.
  - `[false]` `[reject]` (blind 2) Lądowanie uznane przed końcem seeka, gdy `currentTime` chwilowo pokazuje cel — próbki co ~110 ms w `diag2.log` pokazują starą wartość, potem od razu lądowanie, bez chwilowego celu; `at` czytane po pauzie.
  - `[low]` `[reject]` (blind 3) Po nieudanym `seekAhead` kolejny `seek` czeka pełne 10 s — tylko w przebiegu, który i tak kończy się problemem; poprawka to nowa gałąź.
  - `[low]` `[patch]` (blind 4) Pusta pozycja w problemie przy `at` null — „with no position read”; przypadek `restore run: a failed seek…`.
  - `[low]` `[patch]` (blind 5) Przypadek „next key frame past the position” miał lądowanie przed pozycją — `At` 12,9.
  - `[low]` `[patch]` (blind 6) Brak przypadków granicznych — dodane 5 s (`done`), 20 s (`seekAhead`), 20,1 s (`seek`), daleko po `seekAhead` (`seek`) i 4 przebiegi pętli.
  - `[low]` `[patch]` (blind 7) Rekord `restore` zmienił kształt — `sought` i `offset` znowu na wierzchu, szczegóły pod `step`; nikt w repo nie czyta tych rekordów (grep).
  - `[medium]` `[patch]` (blind 8) Numer karty nie identyfikuje tytułu po przebiegu — rekord i problem mają też długość tytułu (`duration`, bez nazwy).
  - `[low]` `[patch]` (blind 9) Nagłówek 9c2 bez drogi powrotnej — dopisane zdanie.
  - `[low]` `[reject]` (blind 10) Zadania planu nieaktualne — poprawka to edycja planu; zadania odhaczone przy finalizacji.
  - `[low]` `[reject]` (blind 11) Brak wyników weryfikacji w planie — poprawka to edycja planu; wyniki w Auto Run Result.
  - `[medium]` `[defer]` (blind 12) Zmiany pozycji na prawdziwym koncie bez punktu dla użytkownika — DW-168 i `Open` w handoffie.
  - `[false]` `[reject]` (edge 1) Chwilowa wartość przez dwie próbki — jak blind 2.
  - `[low]` `[patch]` (edge 2) Pusta pozycja przy nieudanym pierwszym seeku — jak blind 4.
  - `[false]` `[reject]` (edge 3) „failed at X” z wcześniejszego lądowania — X to miejsce, w którym odtwarzacz stoi po nieudanym seeku, więc pozycja jest prawdziwa.
  - `[low]` `[patch]` (edge 4) Wyjątek w pętli pomijał `offset` — liczony po `try/catch`.
  - `[low]` `[patch]` (edge 5) `sought` z poprzedniej próby po wyjątku — `sought = $false` przed każdym seekiem.
  - `[low]` `[reject]` (edge 6) Approach mówi o dogonieniu, kod robi drugi seek — poprawka to edycja planu; decyzja (auto) zapisana.
  - `[false]` `[reject]` (edge 7) Czytelnik pola `caughtUp` — pole nigdy nie trafiło do kodu ani rekordu.
  - `[low]` `[patch]` (edge 8) Zmiana kształtu rekordu — jak blind 7.
  - `[medium]` `[patch]` (verification-gap) Pętla `Restore-Position` bez testu — przeniesiona nad `Invoke-SelfTest`; 4 przypadki `restore run` na symulowanym odtwarzaczu (stuby wpisane w `check-self-test-stubs.psd1`); mutacja celu drugiego seeka daje czerwony przypadek z sygnaturą 9c2.
  - `[low]` `[reject]` (verification-gap, inne) Zadania i Approach planu nieaktualne — jak edge 6.
  - `[maybe-false]` `[defer]` (intent 1) Główny przypadek biletu (−1947,91 s) bez dowodu — jak blind 1, DW-165.
  - `[low]` `[reject]` (intent 2) `seekAhead` nie pomoże przy odstępie klatek > ~9,5 s — wtedy kontrola zgłasza problem z obiema pozycjami (AC2); taki odstęp nie wystąpił.
  - `[medium]` `[defer]` (intent 3) AC2 mierzy `currentTime`, nie pozycję na koncie — zmierzony dryf ~5,6 s na przebieg, DW-166.
  - `[medium]` `[defer]` (intent 4) Twierdzenie „pozycja się nie przesuwa” niepotwierdzone — pomiar je obalił; to samo co intent 3, DW-166; zdanie usunięte z notatek.
  - `[medium]` `[patch]` (intent 5) Identyfikator tytułu niestabilny między przebiegami — jak blind 8.
  - `[low]` `[reject]` (intent 6) Dowody AC1 nie w planie — edycja planu; w Auto Run Result.
  - `[medium]` `[patch]` (intent 7) AC3 testuje tylko czystą funkcję — jak verification-gap.
  - `[low]` `[reject]` (intent 8) Plan a kod — jak edge 6.
  - `[low]` `[defer]` (intent 9) `check-netflix-playback.ps1` ma tę samą jednorazową drogę powrotną — przed tą zmianą, poza literą biletu; DW-167.

## Verification

**Commands:**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1 -SelfTest` i `pwsh -NoProfile -File tools/check-netflix-pause.ps1 -SelfTest` -- expected: exit 0.
- `tools/check-checks-module.ps1`, `tools/check-run-entries.ps1` w PS 5.1 i pwsh 7 -- expected: exit 0 (merge check 4).
- `dotnet test` -- expected: 0 failed (merge check 1; merge check 2 i 3 nie dotyczą: bez zmian w `web/` i w plikach kontroli D-pada).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1` dwa razy po kolei na publish Release -- expected: exit 0 oba, `browseTitleRan` true.

## Auto Run Result

**Status:** built (2026-11-09, ran on UM760: MEDIASTATION / F7BSI / EliteMini Series).

**Zmiana.** `browseTitleRan false` z S2 to skutek problemu `restore` w kroku 9c2, nie wspólna przyczyna z 12.1 na `/browse` (AC4 nie wybrane: czerwień wraca na kodzie po 12.1). Ujemna pozycja: seek Netflixa ląduje na ostatniej klatce kluczowej ≤ celu, a tytuł otwarty w dokumencie `/browse` ma inne klatki niż start z kroku 2, więc droga powrotna z jednym seekiem stawała do ~6,5 s przed startem i cofała konto. Naprawa w kontroli: pętla do 3 seeków z drugim seekiem 4,5 s za pozycję przy lądowaniu 5–20 s krótszym, problem `restore` z obiema pozycjami, krokiem, kartą i długością tytułu.

**Pliki:**
- `tools/check-netflix-pause.ps1` -- `Get-RestoreNext`, `Restore-Position` z pętlą seeków (nad samotestem), `Get-RestoreProblems`, rekord `restore`, `$chosenVisited`/`$chosenDuration`, nagłówek, 18 nowych przypadków samotestu.
- `tools/check-self-test-stubs.psd1` -- stuby `Note`, `Add-Jsonl`, `Wait-For` samotestu kontroli pauzy.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-165 do DW-168.

**Przegląd (thorough: blind-hunter, edge-case-hunter, verification-gap, intent-alignment):** 31 uwag — 7 medium, 18 low, 4 false, 2 maybe-false. Poprawione: 2 grupy medium (długość tytułu w rekordzie i problemie; test pętli na symulowanym odtwarzaczu) i 8 low (pusta pozycja, dane przypadku, przypadki graniczne, kształt rekordu, nagłówek 9c2, `offset` po wyjątku, `sought` na próbę). Odłożone: DW-165 (S2), DW-166 (dryf wznowienia), DW-167 (`check-netflix-playback.ps1`), DW-168 (konto). Odrzucone z powodami w Review Triage Log (edycje planu, 10 s czekania w przebiegu, który i tak ma problem, odstęp klatek > 9,5 s, cztery `false`).

**Decyzje (auto):**
- 2026-11-09 (auto): AC4 nie wybrane — przebieg na `e731234` (po 12.1) dał `restore: -5.71 s`, a diagnostyka pokazała przyczynę w drodze powrotnej kontroli.
- 2026-11-09 (auto): drugi seek za pozycję zamiast dogonienia odtwarzaniem (pomiar w Implementation Notes).
- 2026-11-09 (auto): tytuł w problemie i rekordzie to miejsce wśród kart postępu i długość, bez nazwy i id.

**Follow-up review:** `true` — w tym przejściu poprawiono 2 wpisy medium. Niesprawdzone ryzyko: ścieżka `seekAhead` (lądowanie 5–20 s przed pozycją) przeszła tylko na symulowanym odtwarzaczu; w przebiegach po naprawie strumień 9c2 miał klatkę na starcie (1 seek), a wymuszony przebieg (`-150400`) zatrzymał się wcześniej na spinnerze `/watch` w kroku 8.

**Weryfikacja (końcowy kod, UM760):**
- Samotest kontroli: `SELFTEST PASS: 161 cases` w PS 5.1 i pwsh 7.
- Merge check 4: `check-checks-module.ps1`, `check-run-entries.ps1` w PS 5.1 i pwsh 7 — kod 0 (4×), po dopisaniu stubów do `check-self-test-stubs.psd1`.
- Merge check 1: `dotnet test` 2758/2758 na kodzie końcowym. Merge check 2 i 3 nie dotyczą.
- AC1: dwa przebiegi po kolei na publish Release (`netflix-pause-evidence-20261109-144941`, `-145506`): kod 0, `VERDICT PASS`, `browseTitleRan: true`, `restore` 0 s w kroku 9 i 9c2. Po łatkach przeglądu jeszcze raz (`-151321`): kod 0, `browseTitleRan: true`, rekordy `restore` z `stage`, `card 1`, `duration 8309`, `at` 3268,63 przy `start` 3268,62.
- AC2: `restore` w tolerancji w każdym przebiegu na kodzie po naprawie; treść problemu na żywo (`-150400`, seek bez odtwarzacza): `restore (finally): title 1 of the progress cards: the seek failed …, it was at 3268.62 s before the run` (przed dopisaniem długości i „with no position read”).
- AC3: mutacje w `%TEMP%/ms-12.2/mutant` i `mutant2` (Implementation Notes).
- Kontrola D-pada nie biegła (bez zmian w jej plikach), więc DW-156 nie dotyczy tej budowy.

**Ryzyka rezydualne:** S2 (−1948 s) niewyjaśnione (DW-165); dryf punktu wznowienia ~5,6 s na przebieg (DW-166); ścieżka `seekAhead` bez żywego przebiegu; dwa tytuły na koncie w innej pozycji niż przed budową (DW-168, decyzja użytkownika).

## Independent review

**Przegląd:** 2026-11-09, sesja „Review 12.2” (`bmad-review`, pełny: adversarial, edge-case-hunter, verification-gap; structure i prose pominięte, bo rdzeń zmiany to kod), na diffie `e731234...118dfa4`, z planem jako `claims` dla edge-case. Ran on UM760 (`MEDIASTATION` / `F7BSI` / `EliteMini Series`), worktree `nightly-wave`. Sekcji przeglądu budowy (Review Triage Log, Auto Run Result) nie brano za dowód.

**Triage (E = edge-case-hunter, A = adversarial, V = verification-gap; 30 uwag):**
- `[patch]` A1 — gałąź tolerancji w warunku lądowania brała czas sprzed seeka, gdy ten był już w tolerancji (np. w 9c2 tytuł wznowiony blisko pozycji), więc seek lądujący potem ~6,4 s krócej przechodził jako `done`. Teraz lądowanie wymaga czasu, który ruszył od wartości sprzed seeka (bez odczytu sprzed seeka: sama tolerancja). Przypadek `restore run: a late landing is read after it lands…` (odtwarzacz z opóźnieniem 2 odczytów); mutacja m1 (warunek z budowy) go czerwieni.
- `[patch]` E4, A2 (częściowo) — po pauzie czas czytany jeszcze raz po `$RestoreSettleMs` (500 ms), żeby wartość pokazana przed lądowaniem nie została wzięta za nie. Odrzucona reszta A2 (flaga `seeking` w sondzie, kilka równych próbek): sonda jest wspólna dla wszystkich kroków, a próbki z `diag2.log` nie pokazują stanów pośrednich; kolejny seek i tak wyłapuje złe `at`.
- `[patch]` E1 — `seekAhead` nigdy jako ostatni (trzeci) seek, więc ostatni seek zawsze celuje w pozycję i droga powrotna nie kończy się seekiem za pozycję. Przypadek `restore next: the last seek is never past the position`; mutacja m2 czerwona.
- `[patch]` E12, A5 — granica `seekAhead` 20 s → 10 s (zmierzone 6,42 s krócej plus zapas); dłuższe chybienia seekują na pozycję zamiast przesuwać konto o 4,5 s dalej. Komentarz i nagłówek kroku 9 mówią, co zmierzono. Przypadki graniczne 10 s / 10,1 s; mutacja m5 (20 s) czerwona. Decyzja 2026-11-09 (auto).
- `[patch]` E3, E9, A3 — rekord `restore` ma `tries` (cel, czas przed seekiem, lądowanie każdego seeka), a linia `restore (...)` w logu je wypisuje.
- `[patch]` E10, A4 (częściowo) — chybienie naprawione kolejnym seekiem nie daje problemu; DW-165 mówi teraz, że ślad jest w `tries`/`attempts`. Odrzucona reszta A4 (osobna klasa problemu): naprawione chybienie nie zostawia konta w złym miejscu, a problem zawala przebieg.
- `[patch]` E6, A8 — wyjątek po udanym seeku zostawiał w `at` lądowanie poprzedniego seeka; `catch` czyta czas jeszcze raz. Przypadek `restore run: a throw after a seek reads the time again`; mutacja m4 czerwona.
- `[patch]` E7, V2 — problem przy `at` null i udanym seeku drukował `( s)`; teraz `(offset unknown)`. Przypadki `restore: a seek with no position read after it` i `restore run: no time read after the seeks is a problem`; mutacja m3 czerwona.
- `[patch]` A13 — „title N of the progress cards of step 2” (kolejność kart zmienia się po restarcie).
- `[patch]` A9, V1 — symulowany odtwarzacz ma opóźnienie (`-Lag`), brak czasu (`-NoTime`) i wyjątek pauzy (`-PauseThrowsAfter`); dodany przebieg S2 (`1948.32 → 0.41`, 3 seeki, problem z `-1947.91 s`).
- `[patch]` A10, V3 — komentarz „the next one 6.4 s later” przeczył danym (seek do 12,459 s wylądował na 6,042 s, więc następnej klatki przed 12,459 s nie ma; jej miejsca nie zmierzono). Poprawiony; dodany przypadek z następną klatką 4,6 s za pozycją (`stop` z problemem, ostatni seek na pozycję).
- `[patch]` A12 — Approach w intent-contract a kod: wpis w Plan Change Log.
- `[patch]` E11 — twierdzenie „konto do 4,5 s za pozycją” obowiązuje w zmierzonym modelu (lądowanie na klatce ≤ celu); `done` przyjmuje do 5 s; po E1 lądowanie > 5 s za pozycją zostaje tylko, gdy model zawiedzie i ostatni seek na pozycję też nie trafi, i wtedy jest problemem.
- `[patch]` E13, A14 — AC3 spełnione mutacjami, nie przebiegiem przypadków na `e731234` (tam `Restore-Position` nie ma `-Stage` i stoi pod samotestem, więc przypadki `restore run` padają błędem, nie asercją). Mutacje tego przeglądu: m1–m5 w `%TEMP%/ms-12.2-review`, każda `SELFTEST FAIL: 1 of 167/168` na swoim przypadku.
- `[defer]` E8 — 9c2 nie sprawdza, że `/watch/<karta>` gra ten sam odcinek co krok 2; przed 12.2 tak samo; DW-169.
- `[defer]` A11 — AC2 mierzy `currentTime`, nie zapis na koncie; to DW-166 (bez nowego wpisu).
- `[defer]` A6 — zamierzone zostawienie konta do 4,5 s za pozycją to decyzja (auto) budowy; do listy decyzji (auto) w handoffie odbioru (Open dla Build leada). Odrzucona część: cel `Start + min(4,5, odstęp − 0,1)`, bo odstępu klatek nie znamy przed seekiem.
- `[reject]` E2 — model „najbliższa klatka”: lądowanie do 5 s za pozycją mieści się w tolerancji, dalsze daje kolejny seek na pozycję (E1), a gdy ten zawiedzie, problem.
- `[reject]` E5 — pełne 10 s czekania, gdy seek ląduje na tej samej klatce: tylko w przebiegu, który i tak kończy się problemem.
- `[reject]` A7 — trzeci seek na pozycję po `seekAhead` na tę samą klatkę jest tani i daje ostatni cel = pozycja; nieudany seek po przeskoku za pozycję jest problemem (zgłoszony).
- Inne nakładające się (E3/A3, E6/A8, E12/A5, E13/A14, A10/V3) liczone raz wyżej.

**Weryfikacja (kod po łatkach, UM760):**
- Samotest: `SELFTEST PASS: 168 cases` w PS 5.1 i pwsh 7 (było 161).
- Merge check 4: `check-checks-module.ps1`, `check-run-entries.ps1` w PS 5.1 i pwsh 7 — kod 0 (4×). Merge check 1: `dotnet test` 2758/2758. Merge check 2 i 3 nie dotyczą (bez zmian w `web/` i w plikach kontroli D-pada).
- `verify` (wpis 2): łatki zmieniają drogę powrotną na żywo, więc dwa przebiegi po kolei na publish Release (bez wymuszania `seekAhead`, bez nadpisań pozycji): `netflix-pause-evidence-20261109-172750` — kod 0, `VERDICT PASS`, `browseTitleRan: true`, `problems []`, `restore` 0 s w kroku 9 i 9c2 (1 seek, `tries` `1804.84 → 1804.84`; tytuł karty 1, ~3169 s); `netflix-pause-evidence-20261109-173333` — kod 0, `VERDICT PASS`, `browseTitleRan: true`, `problems []`, `restore` 0 s w kroku 9 i 9c2 (1 seek, `1802.51 → 1802.51`). Start drugiego przebiegu 2,33 s przed przywróceniem pierwszego (1804,84 → 1802,51 s) mimo dokładnego trafienia: dryf punktu wznowienia z DW-166, tym razem na tytule ~3169 s.
- Ścieżka `seekAhead` dalej bez żywego przebiegu (strumień 9c2 miał klatkę na starcie); brief zabrania jej wymuszania.
