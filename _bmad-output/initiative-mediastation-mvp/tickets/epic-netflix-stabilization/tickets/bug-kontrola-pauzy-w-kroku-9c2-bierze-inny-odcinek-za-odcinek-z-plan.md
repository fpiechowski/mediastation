---
title: 'Kontrola pauzy w kroku 9c2 bierze inny odcinek za odcinek z kroku 2'
type: 'bugfix'
ticket: '13'
created: '2026-11-11'
status: done
baseline_revision: '4cef1d043439f30af4cbd4864f3b888f46940bf6'
route: 'full'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: true
context: []
warnings: ['oversized']
deferred:
  - summary: >-
      Tolerancja długości 0,5 s w kroku 9c2 kontroli pauzy opiera się na jednym pomiarze tego samego strumienia, więc ten sam odcinek z długością dalej niż 0,5 s wyszedłby jako inny. (DW-196)
    evidence: |-
      Wpis rejestru `deferred-work.md` DW-196 z tej budowy; dopisany do frontmattera przy zamknięciu epiki (retro A4, R2-P1, DW-218), Sofia 2026-11-11 (auto).
    location: >-
      tools/check-netflix-pause.ps1 (`$TitleLengthToleranceSeconds`, `Get-TitleLengthMatch`, `Get-TitleMatch`)
    severity: low (unverified)
  - summary: >-
      Pierwsza pozycja obcego odcinka w kroku 9c2 kontroli pauzy jest punktem wznowienia Netflixa tylko z założenia: start od ~0 w tolerancji, `First` z sondy po oczekiwaniach i skok do przodu nie są zmierzone. (DW-197)
    evidence: |-
      Wpis rejestru `deferred-work.md` DW-197 z tej budowy; dopisany do frontmattera przy zamknięciu epiki (retro A4, R2-P1, DW-218), Sofia 2026-11-11 (auto).
    location: >-
      tools/check-netflix-pause.ps1 (`Get-OtherTitleWayBack`, `Get-OtherTitleStart`, `$playingNow`/`$firstPlaying` w 9c2)
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Problem:** Krok 9c2 `tools/check-netflix-pause.ps1` zapisuje długość odcinka z kroku 2 zaokrągloną do sekundy (l.1557) i porównuje ją z tolerancją ±1 s (l.125, l.321), więc odcinki różniące się o 1–1,5 s wychodzą jako `same` i dostają seek na pozycję konta z kroku 2. Przy `other` obcy odcinek już grał od punktu wznowienia Netflixa, a kontrola tylko go pauzuje: nie mierzy, ile zagrał, i nie przywraca jego pozycji (potwierdzone w logu 133137, niżej).

**Approach:** Jedna reguła rozpoznania odcinka: id odcinka z sesji `watch…` odtwarzacza (reguła 12.4), a bez id długość w pełnej precyzji z tolerancją 0,5 s. Przy `other` kontrola pauzuje odcinek od razu, mierzy jego przesunięcie od pierwszej pozycji odczytanej w czasie odtwarzania i przy przesunięciu ponad tolerancję drogi powrotnej przywraca ją `Restore-Position`; luka nazywa, co zrobiono.

## Boundaries & Constraints

**Always:** Inny odcinek dalej daje lukę (`browseTitleRan` false, kod wyjścia bez zmian, DW-183) i nigdy seeka na pozycję z kroku 2. Id i tytuły wyłącznie w zmiennych i w `Add-Secret`; do `measurements.jsonl`, `Note` i problemów tylko liczby, stany i miejsce karty. Komentarze, komunikaty i nazwy po angielsku; nagłówek `.DESCRIPTION` (9c2) zgodny z nową regułą. `-SelfTest` kod 0 w Windows PowerShell 5.1 i pwsh 7.

**Never:** Żywy przebieg `tools/check-netflix-pause.ps1`, sondy na koncie ani `check-netflix-playback.ps1` (decyzja Sofii i Orchestratora, DW-166). Zmiany w produkcie (`web/`, `src/`). Zmiany kroków pauzy, Home, zamknięcia i przywracania w krokach 9 i `finally` poza przekazaniem długości do rekordu. Naprawa DW-166 (punkt wznowienia a pozycja zapisana na koncie).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Kryt. 1, długości | krok 2 2580,6 s, 9c2 2581,9 s (też 2149,0/2150,0 i 2580,4/2579,0), bez id | `other`, luka z kartą i obiema długościami, bez seeka na pozycję z kroku 2 | — |
| Kryt. 1, id | id różne, długości równe | `other` | — |
| Kryt. 2 | ten sam id, albo bez id długości ≤ 0,5 s od siebie (2149,416/2149,416; 2149,9/2149,416) | `same`, przywrócenie jak dziś | — |
| Kryt. 2, nieznane | brak długości, 0, NaN, ∞ po którejś stronie i brak id | `unknown`, jak dziś | — |
| Kryt. 3, szybka pauza | inny odcinek: pierwsza pozycja 39,54 s, po pauzie 39,64 s | bez seeka, luka: zagrał od 39,54 s do 39,64 s i stoi w tolerancji | — |
| Kryt. 3, długie granie | pierwsza 39,54 s, po pauzie 47,2 s | `Restore-Position` na 39,54 s z etapem `browse title, another title` i długością obcego odcinka; luka: pozycja wróciła na `at` | chybione → problem `restore` z Get-RestoreProblems |
| Kryt. 3, brak pozycji | zagrał, pierwsza pozycja nieodczytana | bez seeka | problem: inny odcinek zagrał bez odczytanej pozycji, konto do sprawdzenia |

</intent-contract>

## Code Map

- `tools/check-netflix-pause.ps1:113-125` -- stałe; `$TitleLengthToleranceSeconds` 1 → 0,5 i komentarz (długość w pełnej precyzji).
- `:309-339` -- `Get-TitleLengthMatch` (zostaje jako część długości), `Test-BrowseTitleSeek` (bez zmian zachowania), `Get-TitleLengthGap` (zaokrąglenie obu długości do 0,01 w tekście; nowy parametr z opisem drogi powrotnej obcego odcinka).
- `:341-388` -- `Restore-Position`: nowy opcjonalny `-Duration` (domyślnie `$chosenDuration`) do rekordu; reszta bez zmian. Rekord `duration` zaokrąglony do 0,01.
- `:407-420` -- `Get-BrowseTitleGaps`: luka `other` z opisem drogi powrotnej z `$Step`.
- `:505-565` -- `Invoke-SelfTest`: `$restoreRun` (symulowany odtwarzacz, zaślepki `Note`, `Add-Jsonl`, `Add-Problems`, `Get-Probe`, `Wait-For`, `Invoke-PageEvaluate`) — wzór dla nowego `$otherRun`; przypadki 9c2 w l.669-697.
- `:1131-1145` -- `$ProbeExpression` (bez zmian: same liczby i booleany), `$SeekTemplate` (wzór dostępu do sesji `watch…`). Nowe `$TitleIdExpression` obok: id jak w `tools/check-netflix-playback.ps1:357-368` (`getMovieId()` sesji zaczynających się od `watch`, liczba → string, dwa różne → null), zwraca JSON z samym id albo null.
- `:1542-1558` -- krok 2: `$chosenDuration = [math]::Round(...)` → `ConvertTo-TitleLength`; po wyborze odczyt `$chosenId` i `Add-Secret`.
- `:1984-2070` -- 9c2: `$playingNow` zapamiętuje próbkę, która go spełniła (pierwsza pozycja grania); po otwarciu odczyt `$openId` i `Add-Secret`; `Get-TitleMatch` zamiast `Get-TitleLengthMatch`; gałąź `else` przy `other` woła `Invoke-OtherTitleWayBack` z `$startPosition`/`$startLength` ustawionymi na czas jej trwania (fallback `finally`), potem `$script:restored = $step9Restored`.
- `:2150-2152` -- `finally`: `Restore-Position ... -Duration` z `$startLength`, gdy ustawione.
- `tools/check-self-test-stubs.psd1` -- dopisać nazwę modułu tylko, jeśli nowa zaślepka samotestu definiuje funkcję `MediaStation.Checks.psm1` spoza `Note`, `Add-Jsonl`, `Wait-For`.

## Tasks & Acceptance

**Execution:**
- [x] `tools/check-netflix-pause.ps1` -- czyste funkcje nad `Invoke-SelfTest`: `ConvertTo-TitleLength -Value` (`[double]` bez zaokrąglenia albo `$null` dla nie-liczby, ≤0, NaN, ∞); `Get-TitleMatch -ProbedId -ChosenId -Probed -Chosen` (oba id niepuste → równość decyduje; inaczej `Get-TitleLengthMatch`); `Get-OtherTitleWayBack -First -Now` (`kept` przy |Now−First| ≤ `$RestoreToleranceSeconds`, `restore` powyżej, `unknown` przy braku którejś); `Invoke-OtherTitleWayBack -First -Length` (pauza, `$RestoreSettleMs`, odczyt `t`, decyzja, przy `restore` `Restore-Position -Start First -Stage 'browse title, another title' -Duration Length`, przy `unknown` problem; zwraca rekord `{ first, now, wayBack, restore }` z liczbami zaokrąglonymi do 0,01 i wpisuje go do `$Step` 9c2) -- jedna reguła rozpoznania i mierzalne kryterium 3.
- [x] `tools/check-netflix-pause.ps1` -- krok 2 i 9c2 według Code Map; `Get-TitleLengthGap`/`Get-BrowseTitleGaps` dopisują do luki `other` drogę powrotną (`it played from <first> s to <now> s and stays there` / `its position went back to <at> s` / `its way back missed, see the restore problem` / `no position read`), bez tytułu i id; `.DESCRIPTION` 9c2 i komentarze l.124, l.310-313, l.326, l.2016-2017 zgodne -- kryteria 1–3.
- [x] `tools/check-netflix-pause.ps1` (`Invoke-SelfTest`) -- przypadki z macierzy: kryt. 1 (trzy pary długości przez `ConvertTo-TitleLength` po stronie kroku 2, id różne), kryt. 2 (ten sam id przy długościach 0,3 s od siebie, długości w tolerancji, `unknown`, jedno id brakujące → długość), kryt. 3 (`Get-OtherTitleWayBack` trzy wyniki; `$otherRun` na symulowanym odtwarzaczu: szybka pauza bez seeka i bez problemu, długie granie z powrotem w tolerancji `First` i bez problemu, chybiony powrót z problemem; treść luki dla każdej drogi). Przestawić istniejące: `exactly the tolerance` na 0,5 s, `more than 1 s off` na „more than 0.5 s off”; przypadek DW-183 przez `Get-TitleMatch` -- kryt. 4.
- [x] Czerwień na kodzie bazowym (kryt. 4): kopia nowego skryptu w `%TEMP%` z zachowaniem bazowym w nowych funkcjach (`ConvertTo-TitleLength` = `[math]::Round`, tolerancja 1, `Get-TitleMatch` ignoruje id, `Get-OtherTitleWayBack` zwraca `none`, `Invoke-OtherTitleWayBack` tylko pauzuje) i `-SelfTest`; zapisać nazwy czerwonych przypadków w Verification. `6b291b9` i `4cef1d0` mają ten sam plik (`git diff --stat` puste).

**Acceptance Criteria:**
- Given log `netflix-pause-evidence-20261110-133137` (karta 2: krok 2 2150 s, 9c2 2003,29 s), when czyta się go z logiem aplikacji tego przebiegu, then plan zapisuje, czy inny odcinek zagrał i ile (zrobione niżej).
- Given `-SelfTest` na nowym kodzie w PS 5.1 i pwsh 7, when biegnie, then kod 0 i wszystkie przypadki zielone; na kopii z zachowaniem bazowym nowe przypadki kryteriów 1–3 są czerwone.
- Given zmieniony `tools/*.ps1`, when biegną `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1` w PS 5.1 i pwsh 7 oraz `dotnet test`, then każdy kod 0.

## Implementation Notes

**Maszyna:** ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), 2026-11-11.

**Dowód skutku z logu 133137 (przed zmianą kodu, decyzja Sofii):** `measurements.jsonl`: krok 2 wybrał kartę 2 (`roomSeconds` 2144, powrót w kroku 9 na 5 s, `duration` 2150), 9c2: `spa true`, `length other`, `restore null`. Log aplikacji `mediastation-2026-11-10.jsonl`: 13:36:39.543 `pageScreen watch`, 13:36:40.627 `pagePlayback playing position 39.542 duration 2003.29` (inny odcinek serialu), 13:36:40.727 `paused position 39.542`, 13:36:42.675 `/browse`. Inny odcinek więc zagrał od punktu wznowienia i nikt go nie przywrócił, ale zagrał ok. 0,1 s, nie do `PlayingSeconds` (retro F2.4 „prawdopodobne”: potwierdzone, że gra, obalone, że długo; `Wait-For` kończy się przy pierwszym grającym odczycie). Przesunięcie nie ma górnej granicy w kodzie (pauza przychodzi po kolejnych odczytach, wolna maszyna albo ścieżka `location.assign`), więc kryterium 3 wymaga zmiany kodu: pomiaru i przywrócenia.

**Decyzje (2026-11-11 (auto), budowa 12.13):**
- Klucz: id odcinka sesji `watch…` (reguła 12.4, jak `check-netflix-playback.ps1`), bez id długość. Powód: id rozróżnia odcinki o tej samej długości; długość zostaje, bo API sesji jest nieudokumentowane.
- Długość bez zaokrąglenia, tolerancja 0,5 s: ten sam strumień daje tę samą długość (12.10: 1008,71 s w obu krokach przebiegu `-152127`), a połowa najmniejszej różnicy z kryterium 1 zostawia zapas na klatkę.
- „Pozycja przed otwarciem” obcego odcinka = pierwsza pozycja odczytana w czasie jego grania (punkt wznowienia Netflixa, ta sama definicja co start kroku 2); różnica wznowienia i zapisu na koncie to DW-166, poza zakresem. Przy przesunięciu w tolerancji drogi powrotnej (5 s) bez seeka, bo seek ląduje na klatce kluczowej ≤ celu i mógłby przesunąć bardziej niż samo granie; ponad tolerancję `Restore-Position`.
- Chybione przywrócenie obcego odcinka albo brak jego pozycji to problem (konto do sprawdzenia), jak chybione przywrócenie tego samego odcinka; sama luka `other` dalej nie zmienia kodu wyjścia (DW-183).
- 2026-11-11 (auto), przy budowie: gdy żaden odczyt w oczekiwaniach `$playingNow` nie spełnił warunku, a `$played` jest prawdą tylko z `$openProbe` (grający na /watch), pierwszą pozycją obcego odcinka jest `$openProbe.t`; bez niego `First` = `$null` i problem z kryt. 3. Powód: to też odczyt w czasie grania, a bez niego kontrola zgłaszałaby problem przy odczytanej pozycji.
- 2026-11-11 (auto), przy budowie: do `measurements.jsonl` idzie tylko boolean `byId` (oba id odczytane) i rekord `other` (`first`, `now`, `wayBack`, `restore`); id zostają w `$chosenId`/`$openId` i w `Add-Secret`. Po przywróceniu obcego odcinka 2 s przerwy jak po drodze powrotnej kroku 9.

## Plan Change Log

- 2026-11-11 (auto), niezależny przegląd 12.13: poprawki w `tools/check-netflix-pause.ps1` opisane pod `## Independent review` (fallback `finally` dopiero po decyzji `restore`, `Get-OpenTitleLength`, cofnięcie > 5 s → `unknown`, etap `finally, another title`, `sameId`, test wyrażenia id w node); bez zmiany intencji i granic.

## Review Triage Log

### 2026-11-11 — Review pass
- verdicts: 24 findings — high 0, medium 4, low 7, false 12, maybe-false 1
- findings:
  - `[medium]` `[patch]` (blind 1) Równe id wygrywają nad sprzecznymi długościami; id serialu zamiast odcinka dałoby seek obcego odcinka na pozycję kroku 2 — poprawione: równe id przy znanych długościach poza tolerancją → `other`; przypadek „2 s apart” oczekuje `other`, nowy „length missing → same”.
  - `[low]` `[reject]` (blind 2) Luka nie mówi, czy rozstrzygnęło id, a przy równych długościach brzmi sprzecznie — rzadki przypadek (różne odcinki o tej samej długości), poprawka to nowy parametr luki; `byId` jest w rekordzie `browse-title`.
  - `[low]` `[reject]` (blind 3) Pusta długość w tekstach problemów przy `$openLength` null — nieosiągalne w praktyce: `$playingNow` wymaga `d > 0`, a `$openProbe` jest czytany zaraz po nim; poprawka to nowe gałęzie tekstu.
  - `[false]` `[reject]` (blind 4) „it was at X s before the run” dla obcego odcinka myli — X to punkt wznowienia, czyli ta sama definicja pozycji sprzed przebiegu co start kroku 2 (decyzja w Implementation Notes, DW-166).
  - `[low]` `[patch]` (blind 5) Komentarze „with no id on either side” niezgodne z kodem — poprawione na „without an episode id on both sides” (`.DESCRIPTION`, stała, `Get-TitleLengthMatch`).
  - `[false]` `[reject]` (blind 6) Id czytane raz, z logu nie wynika, która strona go nie dała — krok 2 ma `Note` „episode id read”, a 9c2 `byId`; brak id to zaprojektowany powrót do długości.
  - `[medium]` `[patch]` (blind 7) Klej 9c2 (`$otherFirst`, `$startPosition`/`$startLength`, `finally`) bez testów — grupa z verification-gap 1 i intent 1; poprawione: czysta `Get-OtherTitleStart` z trzema przypadkami i przypadek `$otherRun`, że żaden seek nie trafia w `$accountStart`.
  - `[low]` `[reject]` (blind 8) `$TitleIdExpression` to kopia z `check-netflix-playback.ps1` — wzorzec wyrażeń na skrypt (jak `$SeekTemplate` w czterech plikach); przeniesienie do modułu to refaktor poza zmianą (por. DW-167).
  - `[false]` `[reject]` (blind 9) Tolerancja 0,5 s z jednego pomiaru, brak danych do kalibracji — rekord `browse-title` zapisuje `openLength` i `chosenLength` w pełnej precyzji; fałszywe `other` daje tylko lukę, konto zostaje (droga obcego odcinka).
  - `[low]` `[patch]` (blind 10) `.DESCRIPTION` kroku 2 nie wspomina odczytu id — dopisane zdanie (sekret, tylko w zmiennej); część o teście sekretów `false`: istniejący skan końca przebiegu sprawdza każdy sekret w `measurements.jsonl`.
  - `[medium]` `[patch]` (edge 1) Pierwsza próbka grania przy ~0 przed punktem wznowienia daje `restore` na ~0 i kasuje pozycję konta — reguła kroku 2 („start near 0 … not read yet”) i DW-168 (start 0,13 s przy pozycji ~11 s); poprawione: pierwsza < 5 s przy przesunięciu ponad tolerancję → `unknown` (bez seeka, problem), w tolerancji `kept`; dwa przypadki.
  - `[false]` `[reject]` (edge 2) `firstPlaying.probe` z `t` null pomija zapas — `$playingNow` wymaga `readyState ≥ 3` i `paused false`, a element `video` ma wtedy liczbowe `currentTime`; dziś `Get-OtherTitleStart` i tak sprawdza `t`.
  - `[low]` `[reject]` (edge 3) Pusta długość w tekstach — jak blind 3.
  - `[maybe-false]` `[reject]` (edge 4) `getMovieId()` = NaN albo 0 po obu stronach daje `same` — niezmierzone; po poprawce blind 1 równe id dają `same` tylko przy zgodnych długościach, więc skutek spada do `low`; rozstrzygnąłby pomiar wartości `getMovieId()` przed znanym tytułem.
  - `[low]` `[patch]` (edge 5) Komentarze „either side” — jak blind 5.
  - `[medium]` `[patch]` (verification-gap 1) Wybór startu obcego odcinka i `finally` bez testu — jak blind 7.
  - `[false]` `[reject]` (intent 1) Testy nie wykonują przebiegu głównego — po poprawce blind 7 wybór startu jest czystą funkcją z testami; reszta przebiegu żywego zakazana (DW-166), żywą ścieżkę daje S2.
  - `[false]` `[reject]` (intent 2) Nowe przypadki na `6b291b9` padają na braku poleceń — kopia z zachowaniem bazowym (Verification) daje czerwień na asercjach, nie na braku funkcji.
  - `[false]` `[reject]` (intent 3) Przykład z ticketu 2580,4/2581,8 nie reprodukuje defektu — prawda o tekście ticketu (stary kod daje `other`), nie wada diffu; testy używają par, które defekt pokazują.
  - `[false]` `[reject]` (intent 4) „Pozycja przed otwarciem” = pierwsza próbka grania, tolerancja 5 s, brak gałęzi „nie zagrał” — decyzja (auto) w Implementation Notes; pozycja zapisana na koncie to DW-166.
  - `[false]` `[reject]` (intent 5) Brak potwierdzenia z logu 133137 — jest w Implementation Notes (przed zmianą kodu).
  - `[false]` `[reject]` (intent 6) `duration` w rekordach kroku 9 i `finally` z dwoma miejscami po przecinku — zachowanie przywracania bez zmian, zmienia się tylko precyzja liczby (długość nie jest już zaokrąglana).
  - `[false]` `[reject]` (intent 7) Kod wyjścia zmienia się dla chybionego powrotu obcego odcinka i braku pozycji — sama luka `other` dalej nie zmienia kodu (DW-183); nowe problemy to inny warunek (konto do sprawdzenia), decyzja (auto).
  - `[false]` `[reject]` (intent 8) „Jedna reguła” a dwa klucze — jedna funkcja `Get-TitleMatch` w 9c2 i jedna definicja długości w obu krokach; po poprawce id tylko zaostrza wynik.

## Verification

**Commands:**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1 -SelfTest` i `pwsh -NoProfile -File tools/check-netflix-pause.ps1 -SelfTest` -- expected: kod 0, wszystkie przypadki zielone.
- Ta sama komenda na kopii z zachowaniem bazowym -- expected: kod ≠ 0, czerwone nowe przypadki kryteriów 1–3.
- `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1` w PS 5.1 i pwsh 7 -- expected: kod 0.
- `dotnet test` (merge check 1) -- expected: kod 0.

**Manual checks (if no CLI):**
- Żywy przebieg pauzy: nie dotyczy w tej budowie (decyzja Sofii 2026-11-10 (auto), DW-166); żywą ścieżkę daje S2 odbioru na UM760.

**Wyniki (ran on UM760, `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-11):**
- Po przeglądzie (2026-11-11): ten sam id przy znanych długościach poza tolerancją daje `other`; pierwsza pozycja obcego odcinka poniżej 5 s przy przesunięciu ponad tolerancję daje `unknown` (bez seeka, problem „no position it can go back to”); wybór pierwszej pozycji w czystej `Get-OtherTitleStart`. `-SelfTest`: PS 5.1 i pwsh 7 `SELFTEST PASS: 211 cases`, kod 0; kopia bazowa w PS 5.1 `SELFTEST FAIL: 18 of 211`, kod 1 (doszły czerwone: `the same episode id with a length missing is the same title`, `a first position near 0 with a long play is no seek and a problem`, `a first position near 0 within the tolerance is kept`, `the way back never seeks to the position of step 2`; `the same episode id decides over lengths 2 s apart` zastąpiony przez `the same episode id with lengths 2 s apart is another title`, zielony na bazie). Poniżej wyniki sprzed przeglądu.
- `-SelfTest` na nowym kodzie: Windows PowerShell 5.1 `SELFTEST PASS: 204 cases`, kod 0; pwsh 7 `SELFTEST PASS: 204 cases`, kod 0 (przed zmianą 186 przypadków).
- Kopia z zachowaniem bazowym (`%TEMP%\ms1213-red\check-netflix-pause.ps1` z `MediaStation.Checks.psm1` obok; `ConvertTo-TitleLength` = `[math]::Round`, tolerancja 1, `Get-TitleLengthMatch` z ciałem bazowym, `Get-TitleMatch` bez id, `Get-OtherTitleWayBack` = `none`, `Invoke-OtherTitleWayBack` tylko pauzuje; luka parsuje długości bez zaokrąglenia jak dawniej): w PS 5.1 i pwsh 7 `SELFTEST FAIL: 15 of 204`, kod 1. Czerwone: `title length: more than 0.5 s off is another title`; kryt. 1: `title (12.13): 2580.6 s in step 2 and 2581.9 s in 9c2 are another title`, `... 2149.0 s in step 2 and 2150.0 s ...`, `... 2580.4 s in step 2 and 2579.0 s ...`, `title (12.13): another episode id with the same length is another title`; kryt. 2: `title (12.13): the same episode id decides over lengths 2 s apart`, `title length (12.13): the length keeps its full precision, and no number is none`; kryt. 3: `other title way back (12.13): the three answers`, `other title run (12.13): a quick pause is no seek and no problem, and the gap says it stays`, `... a long play goes back to its first position with its own length`, `... a missed way back is the restore problem, and the gap points to it`, `... played with no first position is no seek and a problem`, `... no position after the pause is no seek and a problem`, `browse title (12.13): the gap of another title names its way back, and only one gap`, `browse title (12.13): another title by its id with no length still names its way back`. Zielone na bazie (oczekiwane, zachowanie bez zmian): przypadki kryt. 2 `same` przy tym samym id 0,3 s, długości w tolerancji, `unknown`, jedno id brakujące.
- `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1`: PS 5.1 i pwsh 7, każdy kod 0 (`tools/check-self-test-stubs.psd1` bez zmian: zaślepki `$otherRun` to `Note`, `Add-Jsonl`, `Wait-For` z modułu oraz `Add-Problems`, `Get-Probe`, `Invoke-PageEvaluate` skryptu).
- `dotnet test`: 3016 zielonych, 0 czerwonych, kod 0.

## Auto Run Result

Status: built (ran on UM760, 2026-11-11).

**Zmiana.** Krok 9c2 `tools/check-netflix-pause.ps1` rozpoznaje odcinek jedną funkcją `Get-TitleMatch`: różne id odcinka z sesji `watch…` (reguła 12.4) → inny; bez id po obu stronach długość w pełnej precyzji (krok 2 już nie zaokrągla, `ConvertTo-TitleLength`) z tolerancją 0,5 s; równe id dają ten sam odcinek tylko przy zgodnych albo nieznanych długościach. Inny odcinek nie dostaje seeka na pozycję z kroku 2: `Invoke-OtherTitleWayBack` pauzuje go od razu, mierzy przesunięcie od pierwszej pozycji grania (`Get-OtherTitleStart`) i w tolerancji 5 s zostawia go (`kept`), ponad nią przywraca `Restore-Position` (`restore`); pierwsza pozycja poniżej 5 s przy dużym przesunięciu albo brak pozycji → bez seeka, problem „konto do sprawdzenia”. Luka `other` (bez wpływu na kod wyjścia, DW-183) nazywa drogę powrotną. `finally` przywraca obcy odcinek na jego pozycję z jego długością.

**Pliki.**
- `tools/check-netflix-pause.ps1` — reguła rozpoznania, droga powrotna obcego odcinka, `$TitleIdExpression`/`Get-TitleId` (id jako sekret), `.DESCRIPTION` kroków 2 i 9c2, 25 nowych/zmienionych przypadków `-SelfTest` (211 razem).
- ten plan.

**Przegląd (thorough, 4 soczewki).** 24 uwagi: poprawione 3 grupy `medium` (równe id a sprzeczne długości; start ~0 przed punktem wznowienia; klej 9c2 bez testu) i 2 `low` (brzmienie komentarzy, opis kroku 2). Odłożone: brak. Odrzucone z powodami w Review Triage Log: 4 `low` (rzadkie, poprawka wymaga nowych gałęzi albo refaktoru), 12 `false`, 1 `maybe-false` (NaN/0 z `getMovieId()`, po poprawce skutek `low`).

**followup_review_recommended: true** — poprawione 3 wpisy `medium` (0 `high`, 3 `medium`, 2 `low`). Nazwane ryzyko: żywa ścieżka 9c2 dla innego odcinka (odczyt id w krokach 2 i 9c2, `$firstPlaying`, `Invoke-OtherTitleWayBack` z `Restore-Position`, fallback `finally`) biegła tylko na symulowanym odtwarzaczu; pierwszy żywy dowód daje S2 odbioru.

**Weryfikacja.** `-SelfTest` PS 5.1 i pwsh 7: `SELFTEST PASS: 211 cases`, kod 0. Kopia z zachowaniem bazowym (= `6b291b9`/`4cef1d0` dla tego pliku): `SELFTEST FAIL: 18 of 211`, kod 1, w obu powłokach. `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1` PS 5.1 i pwsh 7: kod 0. `dotnet test`: 3016/3016, kod 0 (przed poprawkami przeglądu; poprawki dotknęły tylko `tools/check-netflix-pause.ps1`). Kontrole scalenia 2 i 3 nie dotyczą (bez zmian `web/` i kontroli D-pada). Żywy przebieg pauzy: nie dotyczy (decyzja Sofii i Orchestratora, DW-166).

**Ryzyka.** (1) „Pozycja przed otwarciem” to punkt wznowienia Netflixa, nie pozycja zapisana na koncie (DW-166, otwarte); dotyczy obcego odcinka tak samo jak tytułu z kroku 2. (2) API sesji odtwarzacza nieudokumentowane: bez id kontrola wraca do długości. (3) Tolerancja 0,5 s oparta na jednym pomiarze tego samego strumienia (12.10); fałszywe `other` daje lukę, nie szkodę na koncie.

## Independent review

**Przebieg.** 2026-11-11 (auto), `bmad-review`, pełny przegląd bez wyboru soczewek: diff `tools/check-netflix-pause.ps1` (`4cef1d0..2f9fd66`), klasa `code`, soczewki adversarial (12 uwag), edge-case-hunter (11, z planem i opisem commita jako `claims`) i verification-gap (3); structure i prose nie dotyczą kodu. Maszyna: ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`). Bez żywych przebiegów na koncie Netflix (brief, DW-166): ani kontroli pauzy, ani sond, ani `check-netflix-playback.ps1`. Oznaczenia: A = adversarial, E = edge-case-hunter, V = verification-gap.

**Triage.**
- `[patch]` A2, E1, E2, E10, V3 — fallback `finally` dla obcego odcinka był ustawiany przed decyzją, także przy pierwszej pozycji < 5 s i przy `kept`/`unknown`, więc Ctrl+C albo przerwanie w czasie pauzy lub `$RestoreSettleMs` seekowało go na ~0 (kasuje pozycję konta) albo na klatkę kluczową. Poprawione: `Invoke-OtherTitleWayBack` ustawia `$startPosition`, `$startLength` i nowe `$startOther` dopiero przy `restore`, tuż przed `Restore-Position`; wywołujący czyści je po 2 s przerwy jak dotąd.
- `[patch]` A3, E3, E11 — gdy oczekiwania widziały granie, a jedna sonda po nich zawiodła (`$openProbe` null albo bez `d`), długość była pusta, bez id wychodziło `unknown`, a `Test-BrowseTitleSeek` seekował obcy odcinek na pozycję z kroku 2 (szkoda z DW-169). Odrzucenie „blind 3”/„edge 3” w Review Triage Log jako nieosiągalnego było więc błędne: kod sam przewiduje nieudaną sondę (trzecia część `$played`). Poprawione: czysta `Get-OpenTitleLength` (sonda po oczekiwaniach na /watch z widokiem odtwarzacza, inaczej `d` pierwszej grającej próbki, która ma długość z warunku `$playingNow`).
- `[patch]` A8 (część o długości) — długość nie jest brana z sondy poza /watch albo bez widoku odtwarzacza (podgląd /browse); w `Get-OpenTitleLength`. Część o sondzie po pauzie `[reject]`: między grającą próbką a odczytem po pauzie nic nie nawiguje.
- `[patch]` A6, E4 — cofnięcie od pierwszej pozycji o więcej niż tolerancja dawało `restore`, czyli seek do przodu na `First`; granie nie cofa, więc to seek Netflixa po pierwszej próbce, a `First` nie jest miejscem, w którym Netflix zostawił odcinek. Poprawione: `Get-OtherTitleWayBack` daje wtedy `unknown` (bez seeka, problem „needs checking”). Skok do przodu ponad tolerancję w krótkim oknie (granie czy seek Netflixa) bez żywego pomiaru nierozstrzygalny: DW-197.
- `[patch]` A7 — `finally` przy obcym odcinku bez długości brało `$chosenDuration` (długość odcinka z kroku 2) i etap `finally`; teraz `$startOther` wybiera `-Duration $startLength` zawsze i etap `finally, another title`.
- `[patch]` E7 — teksty problemów przy pustej długości (`another title,  s long`, `Get-RestoreProblems` `,  s long`) mówią `of unknown length`.
- `[patch]` A10 (część) — rekord `browse-title` ma boolean `sameId` (przy id po obu stronach: czy równe; bez id `null`), więc przebieg odróżnia „inne id” od „to samo id, długości poza tolerancją”; id nie trafiają do zapisu. Kalibracja tolerancji 0,5 s: DW-196.
- `[patch]` V2, A11 (część) — `$TitleIdExpression` i `Get-TitleId` nie były uruchamiane przez żaden test. Wyrażenie i funkcja przeniesione nad `Invoke-SelfTest` (bez zmiany treści), a przypadek samotestu uruchamia je w node na zaślepce odtwarzacza (wzór `tools/pause-measure.ps1`): liczba, tekst obok sesji podglądu, tylko podgląd, dwie sesje `watch…` z jednym i z dwoma tytułami, puste id i sesja bez `getMovieId`, wyjątek, brak API. Brak node to czerwony przypadek.
- `[patch]` V1, A11 (część) — klej 9c2: decyzja o fallbacku jest teraz w testowanej funkcji (`$otherRun` zapisuje fallback przy każdej pauzie i każdym seeku), długość w `Get-OpenTitleLength`. Reszta `[reject]`: linie ciała głównego (krok 2 `ConvertTo-TitleLength`, kolejność gałęzi 9c2, `$firstPlaying` w `Wait-For`) biegną tylko na żywo, a żywy przebieg jest w tej budowie zakazany (DW-166); pierwszy dowód daje S2 odbioru; przypadki kryt. 1 używają `ConvertTo-TitleLength` tak jak krok 2.
- `[defer]` A1 → DW-197 — pierwsza pozycja < 5 s w tolerancji daje `kept`; jeśli Netflix zaczyna od ~0 przed seekiem do punktu wznowienia (DW-168), pauza i wyjście mogą zapisać ~0,4 s. Zamiana na `unknown` czyniłaby czerwonym przebieg, w którym Netflix wybrał nowy odcinek od 0, więc rozstrzyga żywy pomiar.
- `[defer]` A4 → DW-197 — `First` z `$openProbe`, gdy żadna próbka w oczekiwaniach nie spełniła warunku (decyzja (auto) budowy), może być dalej niż punkt wznowienia; skala zależy od tego, czy czas płynie bez `readyState ≥ 3`, czego nie zmierzono.
- `[defer]` E8, A10 (część) → DW-196 — tolerancja 0,5 s z jednego pomiaru (12.10); fałszywe `other` wyłącza pokrycie 9c2 (luka, kod wyjścia bez zmian), szkody na koncie nie ma.
- `[reject]` A5, E5 — wynik pauzy nie jest sprawdzany: tak samo w kroku 9 i w 9c2 przed zmianą; `Restore-Position` sam pauzuje przed seekiem, a przy `kept` `Go-Browse` zaraz opuszcza /watch; granice planu („Never”: zmiany kroków pauzy).
- `[reject]` A9 — okno między pierwszą grającą próbką a decyzją bez pauzy w `finally`: stan sprzed zmiany (to samo dla tego samego odcinka), okno to kilka wywołań CDP; zmiana `finally` poza przekazaniem długości jest poza granicami planu.
- `[reject]` A12 — `$SeekTemplate` z `ids[0]` przy braku sesji `watch…`: stan od 12.2, wspólny z krokiem 9 i `pause-measure.ps1`, poza granicami („Never”: zmiany przywracania); seek innej sesji pokazuje się jako chybione lądowanie, czyli problem `restore`.
- `[reject]` E6 — `kept` zostawia do 5 s dalej: decyzja (auto) budowy, ta sama tolerancja co `done` drogi powrotnej kroku 9 (`Get-RestoreNext`); luka podaje obie pozycje.
- `[reject]` E9 — `unknown` dalej seekuje na pozycję z kroku 2: tak każe macierz („Kryt. 2, nieznane … jak dziś”); po poprawce A3 tylko, gdy żadna sonda nie dała długości, a odcinek nie ma id po obu stronach; „Always” planu dotyczy rozpoznanego innego odcinka.

**Weryfikacja (ran on UM760, 2026-11-11).**
- `-SelfTest`: Windows PowerShell 5.1 `SELFTEST PASS: 217 cases`, kod 0; pwsh 7 `SELFTEST PASS: 217 cases`, kod 0 (przed przeglądem 211; 6 nowych przypadków `(12.13, review)`, przypadek „the three answers” zmieniony: 39,54/34,0 → `unknown`, doszło 39,54/34,6 → `kept`).
- Czerwień bez poprawek: kopia `%TEMP%\ms1213-review-red\check-netflix-pause.ps1` (z `MediaStation.Checks.psm1` obok) z cofniętymi poprawkami: bez reguły cofnięcia, fallback ustawiany przed pauzą jak w `2f9fd66`, `Get-OpenTitleLength` = `$openProbe.d`, teksty `s long` bez gałęzi pustej długości, wyrażenie id bez warunku prefiksu `watch`. PS 5.1 i pwsh 7: `SELFTEST FAIL: 7 of 217`, kod 1; czerwone: `other title way back (12.13): the three answers` (39,54/34 → `restore`), `finally gets no fallback while the way back decides, nor for kept or unknown`, `finally falls back to the first position with its own length only during the seeks of restore`, `back from the first position beyond the tolerance is no seek and a problem`, `with no length the problems say of unknown length`, `open title length (12.13, review): the probe on /watch, else the first sample that played` (w tym `a failed probe gives unknown`), `title id (12.13, review): the watch session rule of ticket 12.4, run under node` (podgląd dał `999`).
- `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1`: PS 5.1 i pwsh 7, każdy kod 0; `tools/check-self-test-stubs.psd1` bez zmian (nowe zaślepki to `Invoke-PageEvaluate` skryptu, jak w `$otherRun`).
- Bez własnego przypadku (linie ciała głównego, żywa ścieżka): A7 (`$startOther`, etap `finally, another title`) i `sameId`; sprawdzone czytaniem kodu; samotest parsuje cały skrypt, więc łapie tylko błąd składni.
- `dotnet test`: 3016 zielonych, 0 czerwonych, kod 0 (bez zmian w `src/`; kontrola scalenia 1).
- Żywy przebieg pauzy: nie dotyczy (brief przeglądu, DW-166); żywą ścieżkę obcego odcinka daje S2 odbioru, a DW-196 i DW-197 mówią, co tam odczytać.

**Rejestr.** DW-169 i DW-183: `Update 2026-11-11 (auto), przegląd 12.13`; nowe DW-196 (tolerancja długości) i DW-197 (pierwsza pozycja obcego odcinka), oba `owner: odbiór epic-netflix-stabilization (S2)`.
