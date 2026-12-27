---
title: 'Self-test interceptora pada w pwsh 7 z kolorami, bo porównanie tekstu błędu nie usuwa kodów ANSI'
type: bugfix
ticket: '63'
created: '2026-12-26'
status: done
baseline_revision: '95a89dd6ab22e1b901b388aa9f0c8ad896629cb2'
route: 'full'
route_source: 'pinned'
risk: 'low'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred:
  - summary: >-
      Opis porażki przypadku `missing-module` drukuje wyjście procesu potomnego z surowymi kodami ANSI.
    evidence: |-
      `tools/check-checks-module.ps1`, przypadek `missing-module`: `$missingWrong.Add(... output [$($missingOut -join ' | ')])` bierze wyjście bez `Remove-AnsiCode`. Tak było na Base 1a5f6e48. Widać to tylko, gdy przypadek pada w powłoce z kolorami; porównanie nie zależy od tego tekstu.
    location: >-
      tools/check-checks-module.ps1 (missing-module)
    severity: low
---

<intent-contract>

## Intent

**Traces:** BUG-01, BUG-02, BUG-03, BUG-04, BUG-05, BUG-06, BUG-07, BUG-08 (ticket backlog-63, MED-224)

**Problem:** `tools/check-checks-module.ps1` szuka powodu odmowy w tekście błędu procesu potomnego. Przed porównaniem usuwa białe znaki i `|`, ale nie kody ANSI. Bez `NO_COLOR` pwsh 7 wstawia kody w miejscu zawinięcia wiersza, więc przypadek `fetch-interceptor-refuses-the-new-tab-without-the-switch` jest czerwony i bramka scalenia też.

**Approach:** Jedna funkcja self-testu usuwa kody ANSI. Druga funkcja porównuje tekst błędu z powodem i używa pierwszej. Przypadki `fetch-interceptor-*` i `missing-module` używają tych funkcji. Nowy przypadek sprawdza porównanie na tekście zapisanym w teście.

## Boundaries & Constraints

**Always:**
- Nazwy istniejących przypadków i powody, których szukają (`why`), zostają bez zmian.
- Skrypt działa w pwsh 7 i w Windows PowerShell 5.1.
- Zmienia się tylko `tools/check-checks-module.ps1`, ten plan i, pod warunkiem z zadania 6, `deferred-work.md`.
- Wszystkie biegi testów mają mutex `Local\MediaStation.Gate` (blok z briefu). Bramki 3.5 i 3.2 mają pierwszeństwo.

**Never:**
- Bez `NO_COLOR` w `tools/run-gates.ps1`, w module i w procesie potomnym. To ukryłoby błąd.
- Bez zmian w `Start-FetchInterceptor`, w skrypcie interceptora i w przypadku 9a `check-browserhost-adopt.ps1`.
- Bez zmian w `src/`, `tests/`, `web/`, w architekturze, w skillach `fp-*` i w `AGENTS.md`.
- Bez drugiego wpisu DW o kodach ANSI. Bez żywych checków. Bez pełnej bramki.

## I/O & Edge-Case Matrix

Wiersze to dane nowego przypadku `child-error-text-rule`. „Powód” to `(0pagesoutsideedge://`, jeśli wiersz nie mówi inaczej.

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| BUG-01, BUG-03 | Kolory w powodzie | Tekst pwsh 7 z kodami ANSI, zawinięty między `(0 pages` i `outside edge://` | `$true` | Na starej logice `$false`: czerwona asercja (BUG-04) |
| BUG-03, BUG-06 | Kolory w ścieżce | Tekst z kodami, zawinięty w spacji ścieżki `C:\Users\Jan Nowak\MediaStation.Checks.psm1`; powód to ta ścieżka ze spacją | `$true` | Na starej logice `$false`: czerwona asercja (BUG-04) |
| BUG-01 | Bez kolorów | Ten sam zawinięty tekst bez kodów | `$true` | No error expected |
| BUG-05 | Kolory, inna liczba stron | Kolorowy zawinięty tekst z `(2 pages` | `$false` | No error expected |
| BUG-05 | Bez kolorów, inna liczba stron | Tekst bez kodów z `(2 pages` | `$false` | No error expected |

</intent-contract>

## Code Map

Numery linii są z Base `1a5f6e48`.

- `tools/check-checks-module.ps1:439` i `:465` -- `Report` i `Get-HostText`: wspólne funkcje na górze skryptu. Nowe funkcje stoją zaraz po `Get-HostText`.
- `:3848-3852` -- `fetch-interceptor-missing-body-file-throws-at-once`: czyta komunikat wyjątku tego samego procesu.
- `:3897-3916` -- `Invoke-ListInterceptor`: linia 3906 bierze `$_.Exception.Message`, a ten tekst zawiera stderr procesu potomnego. Czytają go wszystkie przypadki z linii 3917-3949 (`-like` i `why`). To jest miejsce dla BUG-02.
- `:3934-3949` -- `$newTabRows` i pętla `fetch-interceptor-$name`. Linia 3947 ma stare porównanie `($run.Thrown -replace '[\s|]', '').Contains($row.why)`. Klucze i `why` są tylko do odczytu.
- `:4356-4360` -- `missing-module`: to samo porównanie dla ścieżki modułu.
- `:128-135` i `:179-180` -- pomoc skryptu: opis przypadków interceptora i `missing-module`.
- `tools/MediaStation.Checks.psm1:1615` -- `Start-FetchInterceptor`, tylko do odczytu: jego błąd kończy się pełnym stderr procesu potomnego.
- Plik ma w repo LF, a w drzewie roboczym CRLF. Po każdej edycji uruchom `git diff --stat` i sprawdź, że zmieniły się tylko Twoje linie.
- Nazwa nowego przypadku nie jest potrzebna w `tools/coverage-map.json` ani w `tests/`: inne pliki nie wymieniają zwykłych przypadków tego skryptu.

## Tasks & Acceptance

**Execution:**
- [x] 1. `tools/check-checks-module.ps1` -- Dodaj po `Get-HostText` funkcje `Remove-AnsiCode` i `Test-ChildErrorText` ze starą logiką: `Remove-AnsiCode` oddaje tekst bez zmian. Dodaj przypadek `child-error-text-rule` z pięcioma wierszami macierzy, przed komentarzem `# Ticket 6.9 (DW-467): Start-FetchInterceptor takes the one page`. `Detail` podaje `misjudged: <wiersze>`. -- Porównanie ma być funkcją, aby stara logika dała czerwoną asercję (BUG-03, BUG-04).
- [x] 2. `tools/check-checks-module.ps1` -- Zmień wywołania: `Invoke-ListInterceptor` i linia 3851 biorą komunikat przez `Remove-AnsiCode`; pętla `$newTabRows` i `missing-module` porównują przez `Test-ChildErrorText`. Popraw komentarze w tych miejscach. -- Jedno miejsce usuwa kody (BUG-02, BUG-06).
- [x] 3. `tools/check-checks-module.ps1` (czerwony bieg) -- Uruchom self-test w pwsh 7 bez `NO_COLOR` na kodzie z zadań 1 i 2. Zapisz w planie nazwy czerwonych przypadków i komunikaty asercji. -- Dowód dla BUG-04.
- [x] 4. `tools/check-checks-module.ps1` -- Wstaw w `Remove-AnsiCode` usuwanie `\x1b\[[0-9;]*m`. Dopisz do pomocy skryptu (po opisie `-IncludeNewTab`) jedno zdanie o `child-error-text-rule`. Commit po ścieżce. -- Naprawa (BUG-01, BUG-05).
- [x] 5. `tools/check-checks-module.ps1` (trzy zielone biegi) -- Uruchom polecenia z `## Verification` na zacommitowanym kodzie. Zapisz w planie polecenie, commit, kod wyjścia, liczbę PASS i FAIL, wynik `Test-Path Env:NO_COLOR` i ścieżkę logu. -- BUG-07.
- [x] 6. `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- Po zielonych biegach szukaj wpisu w `master` poleceniem z `## Verification`. **Brak wpisu:** nie zmieniaj pliku i zapisz w planie „BUG-08: left to the Backlog Lead at the merge”. **Wpis jest:** scal `master` do gałęzi, ustaw `owner` na backlog-63, zamknij wpis z datą, dowodem i odnośnikiem do backlog-63; gdy merge zmienił pliki w `tools/`, powtórz trzy biegi. -- BUG-08.

**Acceptance Criteria:**
- BUG-02: WHEN przypadek `fetch-interceptor-*` porównuje tekst błędu, the self-test shall czytać tekst po `Remove-AnsiCode`; wyrażenie z `\x1b` jest w skrypcie tylko raz.
- BUG-04: WHEN `Remove-AnsiCode` oddaje tekst bez zmian, the self-test shall dać `CASE FAIL child-error-text-rule` z `misjudged: colour codes in the reason | colour codes in a path`.
- BUG-06: WHEN `missing-module` czyta wyjście procesu potomnego, the self-test shall porównać ścieżkę przez `Test-ChildErrorText`.
- BUG-07: WHEN `check-checks-module.ps1 -NoDesktop` biegnie w pwsh 7 z `NO_COLOR=1`, w pwsh 7 bez tej zmiennej i w Windows PowerShell 5.1, the self-test shall skończyć się kodem 0 i 486 liniami `CASE PASS` w każdym biegu (485 na Base i jeden nowy przypadek).
- BUG-08: WHEN wpis DW o kodach ANSI jest w `master` na końcu budowy, the implementer shall zamknąć go z datą, dowodem i odnośnikiem do backlog-63.

## Implementation Notes

- Etap dev, 2026-12-26, ran on ALDER (`B760 Pro RS/D4`, Windows 11 Home), odczytane ponownie poleceniem z `AGENTS.md`.
- Pliki: `tools/check-checks-module.ps1` (`Remove-AnsiCode`, `Test-ChildErrorText`, przypadek `child-error-text-rule`, wywołania w `Invoke-ListInterceptor`, w `fetch-interceptor-missing-body-file-throws-at-once`, w pętli `$newTabRows` i w `missing-module`, jedno zdanie pomocy). Edycje zrobił skrypt, który zachowuje CRLF.
- Czerwony bieg (BUG-04, zadanie 3): `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` na `95a89dd6` z niezacommitowanymi zadaniami 1 i 2 (stara logika), `Test-Path Env:NO_COLOR` = `False`, 2026-12-26 22:19:44-22:22:00, kod 1, 484 PASS, 2 FAIL, 10 SKIP. Log: `%TEMP%\mediastation-briefs\backlog-63-dev-test-1.log`.
  - `CASE FAIL child-error-text-rule` -- `misjudged: colour codes in the reason | colour codes in a path`
  - `CASE FAIL fetch-interceptor-refuses-the-new-tab-without-the-switch` -- `thrown 'Start-FetchInterceptor: not ready within 15 s on port 53556 (ready True, exited True): ...'`; kody ANSI stoją między `(0 pages` i `outside edge:// and devtools://)`.
- Przed tym biegiem mutex `Local\MediaStation.Gate` trzymała bramka `3.5-merge`; bieg czekał na jej koniec.
- BUG-08: wpis jest w `master` jako `DW-616` (3.5 scalone w trakcie budowy). Scalenie `master` `6b6ecde8` do gałęzi (commit `6914ed6e`, bez konfliktów) nie zmieniło żadnego pliku w `tools/`, więc trzy biegi nie były powtarzane. Wpis ma `owner` backlog-63, `status: closed` i `resolution:`. Nowego wpisu DW nie ma.

## Plan Change Log

## Review Triage Log

### 2026-12-26 — Review pass
- verdicts: 12 findings — high 0, medium 0, low 6, false 6, maybe-false 0
- findings (blind-hunter 7, edge-case-hunter 0, verification-gap 0, intent-alignment 5):
  - `[false]` `[reject]` blind-hunter: porównania `-like '*no single page target*'` widzą surowy zawinięty tekst -- fraza stoi na początku komunikatu (`MediaStation.Checks.psm1:1662`), więc zaczyna wiersz widoku błędu (log 1, linia 341) i zawinięcie jej nie dzieli; te porównania nie są zmienione w tym tickecie, a kody ANSI są już usunięte.
  - `[low]` `[reject]` blind-hunter: żaden stały przypadek nie chroni miejsc wywołania -- prawda dla `missing-module`; w `fetch-interceptor-*` są dwie warstwy (`Invoke-ListInterceptor` i `Test-ChildErrorText`). Wada wróci tylko po przyszłej edycji, a naprawa to nowa reguła AST. BUG-03 żąda przypadku na tekście zapisanym w teście i ten przypadek jest.
  - `[low]` `[patch]` blind-hunter: `resolution:` w `DW-616` przypisuje czerwony bieg commitowi `ec4f6764` -- prawda: czerwony bieg był na `95a89dd6` z niezacommitowanymi zmianami. Poprawione: oba dowody stoją osobno.
  - `[low]` `[patch]` blind-hunter: `resolution:` w `DW-616` nie mówi o `missing-module` i o porównaniach `-like` -- poprawione jednym zdaniem.
  - `[low]` `[defer]` blind-hunter: opis porażki `missing-module` drukuje surowe kody ANSI -- prawda, ale tekst opisu jest taki sam jak na Base i nie jest porównaniem; dopisane do `deferred`.
  - `[low]` `[reject]` blind-hunter: `Test-ChildErrorText` przyjmuje pusty powód -- każde dzisiejsze wywołanie ma niepusty `why` albo ścieżkę; trafi w to tylko przyszły wiersz bez `why`, a naprawa to nowy warunek i nowy wiersz.
  - `[false]` `[reject]` blind-hunter: `Remove-AnsiCode` przy `missing-body-file` nic nie robi -- prawda, że wyjątek powstaje w procesie wywołującego, ale nie ma złego skutku: BUG-02 i zadanie 2 żądają jednego miejsca dla każdego przypadku `fetch-interceptor-*`.
  - `[low]` `[reject]` intent-alignment: nowy przypadek sprawdza funkcje, nie miejsca wywołania -- ta sama treść co druga uwaga blind-huntera; ten sam powód.
  - `[false]` `[reject]` intent-alignment: czerwony bieg był na niezacommitowanym kodzie -- `## Verification` ticketu żąda porównania przez funkcję ze starą logiką i tak było; log 1 i plan mają nazwy i komunikaty.
  - `[false]` `[reject]` intent-alignment: zielone biegi są tylko zapisami, bramka nie biegła -- logi 2-4 istnieją, a brief zostawia bramkę Backlog Leadowi; brak wady w kodzie.
  - `[false]` `[reject]` intent-alignment: inne odczyty wyjścia procesów potomnych bez zmian -- porównują linie `Write-Host` (`VERDICT`, `FAILED:`, `CASE`) albo stdout, nie widok błędu; wszystkie są zielone w biegu bez `NO_COLOR`.
  - `[false]` `[reject]` intent-alignment: przypadek `missing-body-file` też czyści tekst -- zgodne z literą BUG-02, brak złego skutku.

## Design Notes

**Kształt funkcji.** Próba tego kodu na danych z macierzy (ALDER, pwsh 7.7.1 i Windows PowerShell 5.1.26100, z `NO_COLOR=1` i bez): stara logika myli dokładnie dwa wiersze z kolorami, nowa nie myli żadnego.

```powershell
function Remove-AnsiCode {
    param([string]$Text)
    return ($Text -replace '\x1b\[[0-9;]*m', '')
}
function Test-ChildErrorText {
    param([string]$Text, [string]$Reason)
    return ((Remove-AnsiCode -Text $Text) -replace '[\s|]', '').Contains(($Reason -replace '[\s|]', ''))
}
```

Funkcja usuwa białe znaki i `|` także z powodu, bo `missing-module` podaje ścieżkę. Dla `why` to nic nie zmienia. Wzorzec obejmuje tylko kody kolorów (SGR): w surowym stderr pwsh 7 po ich usunięciu nie zostaje żaden znak ESC (sonda poniżej).

**Dane przypadku.** Miejsce zawinięcia w prawdziwym stderr, z `$esc = [string][char]27`:

```powershell
$cut = "$esc[0m`r`n$esc[36;1m$esc[31;1m$esc[31;1m$esc[36;1m$esc[31;1m$esc[36;1m     | $esc[31;1m"
```

Gotowe pięć wierszy jest w `%TEMP%\mediastation-briefs\backlog-63-work\draft.ps1`. Nazwy wierszy: `colour codes in the reason`, `colour codes in a path`, `no colour codes`, `colour codes, another count`, `no colour codes, another count`.

**BUG-06, przegląd.** Skrypt czyta wyjście procesu potomnego w tych miejscach (odczyt kodu i sonda `backlog-63-work\probe-missing.ps1`, log `probe-missing.log`):

| Miejsce | Co porównuje | Decyzja |
|---|---|---|
| `missing-module` | ścieżkę w błędzie pwsh 7; bez `NO_COLOR` 34 kody ESC | zmiana: dziś przechodzi, bo ścieżka bez spacji nie jest zawinięta; ze spacją w `%TEMP%` może paść |
| `Get-OwnChildRun`, `-EdgeOnly` (3 biegi), `Invoke-SelfTestRunner`, `home-s10-inject-refusal`, `Invoke-NoExeChild` | całe linie z `Write-Host` procesu potomnego | bez zmian: to nie jest tekst błędu; sonda odmów i `-List` ma 0 kodów ESC, a wszystkie te przypadki są zielone w biegu bez `NO_COLOR` |
| `*-holds-no-caller-pipe` | stdout `starter done` | bez zmian: to nie jest tekst błędu |
| `run-cleanup-exit`, `run-cleanup-throw` | kod wyjścia i plik znacznika | bez zmian: wyjście jest pominięte |

**Stan na Base.** Istnieją dwa biegi na `master` `acdff6fc` (pwsh 7.7.1, 2026-12-26, ALDER, nie z tej sesji): bez `NO_COLOR` 484 PASS i jeden FAIL, `fetch-interceptor-refuses-the-new-tab-without-the-switch` (`%TEMP%\mediastation-briefs\hosty-ccm-master-bash.log`); z `NO_COLOR` 485 PASS (`hosty-ccm-master-nocolor.log`).

**Wpis DW.** 2026-12-26 wpis DW-616 (przed numeracją: wpis 4 biletu 3.5) jest tylko na gałęzi 3.5 (`174e0cfa`), nie w `master` `1a5f6e48`.

## Verification

Maszyna planu: ALDER (`B760 Pro RS/D4`, Windows 11 Home), odczytana poleceniem z `AGENTS.md`. Dev odczytuje maszynę ponownie i zapisuje wynik.

Każdy bieg jest w tle, w bloku mutexa z briefu, a całe wyjście idzie do `%TEMP%\mediastation-briefs\backlog-63-dev-test-<k>.log`. Skrypt startowy najpierw ustawia lub usuwa `NO_COLOR`, potem zapisuje `Test-Path Env:NO_COLOR` w logu, a potem startuje check. Narzędzie PowerShell agenta ma `NO_COLOR=1`, więc w biegu „bez” usuń zmienną: `Remove-Item Env:NO_COLOR -ErrorAction SilentlyContinue`.

**Commands:**
- Czerwony bieg (po zadaniach 1 i 2), bez `NO_COLOR`: `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- expected: kod 1; `CASE FAIL child-error-text-rule` (wymagany) i `CASE FAIL fetch-interceptor-refuses-the-new-tab-without-the-switch` (zależy od miejsca zawinięcia, na Base czerwony); inne przypadki zielone
- Zielony bieg 1, `NO_COLOR=1`: `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- expected: `All module cases passed.`, kod 0, 486 PASS, 0 FAIL
- Zielony bieg 2, bez `NO_COLOR` (`Test-Path` = `False`): to samo polecenie -- expected: jak wyżej
- Zielony bieg 3, zapisz wartość `NO_COLOR`: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` -- expected: jak wyżej
- `git grep -n -F "\x1b" -- tools/check-checks-module.ps1` -- expected: jedna linia, w `Remove-AnsiCode`
- `git grep -n -F "[\s|]" -- tools/check-checks-module.ps1` -- expected: tylko w `Test-ChildErrorText`
- `git show master:_bmad-output/initiative-mediastation-mvp/deferred-work.md | grep -n "z kartą nowej strony pada w pwsh 7 z kolorami"` -- expected: linia z wpisem albo brak; wynik wybiera gałąź zadania 6
- `git diff --stat 1a5f6e48691b5088005e94e0ab4afc9ff5730677` -- expected: tylko `tools/check-checks-module.ps1`, plan i, pod warunkiem z zadania 6, `deferred-work.md`
- `tools/run-all-check-selftests.ps1` -- nie biegnie: ticket nie zmienia innego pliku w `tools/`
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` -- gate not run: lead queues it

**Wyniki etapu dev** (2026-12-26, ran on ALDER; każdy bieg w bloku mutexa, przez `%TEMP%\mediastation-briefs\backlog-63-work\run-test.ps1`; logi `%TEMP%\mediastation-briefs\backlog-63-dev-test-<k>.log`):

| k | Polecenie | `Test-Path Env:NO_COLOR` | Commit | Czas | Kod | PASS / FAIL / SKIP |
|---|---|---|---|---|---|---|
| 1 | `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` (czerwony) | `False` | `95a89dd6` + zadania 1 i 2 | 22:19:44-22:22:00 | 1 | 484 / 2 / 10 |
| 2 | `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` | `True` (`1`) | `ec4f6764` | 22:30:49-22:33:01 | 0 | 486 / 0 / 10 |
| 3 | `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` | `False` | `ec4f6764` | 22:33:05-22:35:16 | 0 | 486 / 0 / 10 |
| 4 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` | `True` (`1`) | `ec4f6764` | 23:13:46-23:16:59 | 0 | 486 / 0 / 10 |

- `git grep -n -F "\x1b" -- tools/check-checks-module.ps1` (`ec4f6764`, kod 0): jedna linia, `:475`, w `Remove-AnsiCode`.
- `git grep -n -F "[\s|]" -- tools/check-checks-module.ps1` (`ec4f6764`, kod 0): jedna linia, `:481`, w `Test-ChildErrorText`.
- `git show master:_bmad-output/initiative-mediastation-mvp/deferred-work.md | grep -n "z kartą nowej strony pada w pwsh 7 z kolorami"` (`master` `408e0b49`, 22:45, kod 0): linia 6627, `DW-616`.
- `git diff --stat 1a5f6e48691b5088005e94e0ab4afc9ff5730677` (przed scaleniem `master`): tylko `tools/check-checks-module.ps1` i plan.
- `npm run contracts` i `dotnet build` nie biegły: self-test ich nie potrzebował.
- Gate not run: lead queues it. `run-gates.ps1 -SelfTest` nie był potrzebny (brama bez zmian). `run-all-check-selftests.ps1` nie biegł (ticket nie zmienia innego pliku w `tools/`).
- Po przeglądzie (poprawka tylko w `deferred-work.md`, kod bez zmian, więc biegi testów nie były powtarzane), 23:20, `HEAD` `6383d396`: oba polecenia `git grep -n -F` (kod 0, po jednej linii, `:475` i `:481`), `git show master:...deferred-work.md | grep -n ...` (`master` `6b6ecde8`, kod 0, linia 6627), `git diff --stat ec4f6764 HEAD -- tools` (kod 0, pusto), `git diff --stat 6b6ecde8 HEAD` (kod 0: tylko `check-checks-module.ps1`, plan i `deferred-work.md`).

**Live (not-applicable: live checks off):**
- Brak punktów żywych. Zmiana dotyczy tylko self-testu.

## Auto Run Result

Status: built

Etap dev, 2026-12-26, ran on ALDER (`B760 Pro RS/D4`, Windows 11 Home). `bmad-build-auto` jest wycofywany na rzecz `bmad-agent-dev` (Amelia) w trybie auto.

**Zmiana.** `check-checks-module.ps1` usuwa kody ANSI w jednej funkcji i dopiero potem porównuje tekst błędu procesu potomnego. Stały przypadek `child-error-text-rule` sprawdza to porównanie na tekście zapisanym w teście.

**Pliki.**
- `tools/check-checks-module.ps1` -- `Remove-AnsiCode`, `Test-ChildErrorText`, przypadek `child-error-text-rule`, wywołania w `fetch-interceptor-*` i `missing-module`, jedno zdanie pomocy.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- `DW-616` zamknięty, `owner` backlog-63. Nowego wpisu DW nie ma.
- ten plan.

**Commity.** `ec4f6764` (naprawa), `6914ed6e` (merge `master` `6b6ecde8`), `ea98d3bf`, `6383d396` i commit z tym wynikiem.

**Przegląd** (`thorough`: blind-hunter, edge-case-hunter, verification-gap, intent-alignment). 12 uwag: 0 high, 0 medium, 6 low, 6 false.
- Poprawione (2 low): `resolution:` w `DW-616` podaje oba dowody osobno i wymienia `missing-module`.
- Odłożone (1 low): opis porażki `missing-module` drukuje surowe kody ANSI (`deferred` w tym planie; low, bez wpisu DW).
- Odrzucone (3 low): brak stałego przypadku dla miejsc wywołania (dwie uwagi; naprawa to nowa reguła AST); `Test-ChildErrorText` przyjmuje pusty powód (dziś żadne wywołanie go nie podaje; naprawa to nowy warunek).
- Odrzucone (6 false): powody stoją w `## Review Triage Log`.

**Przegląd niezależny:** `followup_review_recommended: false`. Poprawki: 0 high, 0 medium, 2 low. Plan nie ma sekcji ryzyk, a każde zmienione zachowanie biegnie w self-teście.

**Weryfikacja.** Czerwony bieg na starej logice: kod 1, czerwone `child-error-text-rule` i `fetch-interceptor-refuses-the-new-tab-without-the-switch`. Na `ec4f6764` `check-checks-module.ps1 -NoDesktop` ma 486 PASS i 0 FAIL w pwsh 7 z `NO_COLOR=1`, w pwsh 7 bez tej zmiennej i w Windows PowerShell 5.1. Pełne polecenia: `## Verification`. Gate not run: lead queues it. Punkty żywe: brak (`live checks off`).

**Ryzyka, które zostają.**
- Pełna bramka bez `NO_COLOR` nie biegła w tej budowie. Uruchamia ją Backlog Lead przed scaleniem.
- W `missing-module` przyszła edycja może przywrócić porównanie bez usuwania kodów, a przy `NO_COLOR=1` żaden przypadek tego nie pokaże.
