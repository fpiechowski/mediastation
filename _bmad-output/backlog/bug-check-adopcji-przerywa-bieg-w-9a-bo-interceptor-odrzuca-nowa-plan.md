---
title: 'Check adopcji przerywa bieg w 9a, bo interceptor odrzuca nową kartę Edge'
type: bugfix
ticket: '62'
created: '2026-12-26'
status: built
baseline_revision: '8737048c89f0c1710ca2be0d4d17de051e439d24'
route: 'full'
route_source: 'pinned'
risk: 'low'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment', 'adversarial']
review_loop_iteration: 0
followup_review_recommended: true
context: []
warnings: []
deferred:
  - summary: >-
      DW-NEW-backlog-62-1: Nie wiadomo, czy interceptor 9a utrzyma na żywym Edge przechwytywanie żądania po nawigacji z edge://newtab/ na stronę startową.
    evidence: |-
      Próba w headless Edge 159 (Independent review, 2026-12-26) potwierdziła przechwytywanie po nawigacji z edge://newtab/. Zostaje Edge z oknem i adopcja przez MediaStation: krok 9 w żywym biegu (STEP 9 PASS, jedno przytrzymane żądanie w fetch-holds-9a.jsonl).
    location: >-
      tools/check-browserhost-adopt.ps1 (przypadek 9a)
    severity: low
  - summary: >-
      Architektura mówi nadal, że Start-FetchInterceptor odrzuca edge://newtab/, że -IncludeNewTab potrzebuje tylko check adopcji w Select-PageTargets i że DW-595 jest otwarty.
    evidence: |-
      architecture-mediastation.md, linie 1155, 1156 i 1158 na Base tego ticketu; ticket wyklucza zmianę architektury.
    location: >-
      _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md:1155
    severity: low
---

<intent-contract>

## Intent

**Problem:** Przypadek 9a `tools/check-browserhost-adopt.ps1` przenosi przeglądarkę na `edge://newtab/` i startuje tam interceptor. Interceptor nie liczy żadnej strony `edge://`, więc kończy się błędem `no single page target`, a krok 9 jest czerwony (DW-595).

**Approach:** `Start-FetchInterceptor` dostaje przełącznik `-IncludeNewTab` i podaje go skryptowi potomnemu. Tylko przypadek 9a go używa. Ticket zamyka DW-595.

## Boundaries & Constraints

**Always:**
- Bez przełącznika interceptor wybiera cel przez `Select-SinglePageTarget`, jak przed zmianą.
- Każdy błąd wyboru celu ma w tekście `no single page target`.
- Nowe przypadki działają w Windows PowerShell 5.1 i w pwsh 7, bez Edge i bez okna.
- Końce linii zostają: `tools/*.ps1` i `*.psm1` CRLF bez BOM w drzewie roboczym, `deferred-work.md` LF.

**Never:**
- Zmiana `Select-SinglePageTarget`, `Select-PageTargets`, `Select-CdpPageTarget`, kroków, linii `STEP` i kolejności działań w 9a.
- Start interceptora przed przejściem na nową kartę (odrzucone w tickecie).
- Własny filtr celu `page` w skrypcie potomnym: regułę ma moduł.
- Zmiana `tools/bug23-monitor.ps1` (DW-596), `src/`, `tests/`, `web/`, `tools/coverage-map.json`, architektury, `AGENTS.md`, skilli `fp-*`, `_bmad/custom`.
- Żywy check, aplikacja, Edge z oknem, konto Netflix, pełna bramka.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| BUG-01 | Nowa karta | `-IncludeNewTab`; lista: `edge://newtab/` | interceptor łączy się z tą stroną | — |
| BUG-01 | Zwykła strona z przełącznikiem | `-IncludeNewTab`; lista: jedna strona `https://` | interceptor łączy się z tą stroną | — |
| BUG-02 | Bez przełącznika | lista: `edge://newtab/` | brak połączenia | błąd `no single page target` |
| BUG-03 | Dwie strony | `-IncludeNewTab`; lista: `edge://newtab/` i strona `https://` | brak połączenia | błąd `no single page target` |
| BUG-04 | Inny adres `edge://` | `-IncludeNewTab`; lista: `edge://settings/` | brak połączenia | błąd `no single page target` |
| BUG-05 | Przypadek 9a | wywołanie `Start-HoldingInterceptor` w 9a | `Start-FetchInterceptor` dostaje `-IncludeNewTab` | — |
| BUG-06 | Przypadki 9b, 9c, 9e | wywołania `Start-HoldingInterceptor` | `Start-FetchInterceptor` bez przełącznika | — |

</intent-contract>

## Code Map

Linie na Base `0a1fa56ebc287d0d4752fe9d1acbe4c460196bde`.

- `tools/MediaStation.Checks.psm1:1615-1750` -- `Start-FetchInterceptor`. Miejsca zmiany: komentarz `:1617-1619`, `param` funkcji `:1626`, `param` skryptu potomnego `:1639` (here-string `@'…'@`), wybór celu `:1651`, argumenty procesu `:1735`. Pętla `:1647-1652` czyta listę co 200 ms. Tekst z `:1653` (`no single page target on port …`) otacza każdy powód.
- `tools/MediaStation.Checks.psm1:1498-1509` -- `Select-PageTargets -IncludeNewTab`: do użycia, bez zmian. Zwraca listę, więc wołający sam sprawdza liczbę stron. Funkcja jest już eksportowana.
- `tools/check-browserhost-adopt.ps1:552-559` -- `Start-HoldingInterceptor`, jedyna droga kroku 9 do interceptora. Wywołania: 9a `:1482`, 9b `:1491`, 9c `:1500`, 9e `:1533`.
- `tools/check-browserhost-adopt.ps1:756-1003` -- `Invoke-SelfTest`: `Assert-Case`, miejsce na nowy przypadek przed komentarzem `# AD-22: this script as a child` `:971`. Opis `.SYNOPSIS` i `.PARAMETER SelfTest` `:133`.
- `tools/check-checks-module.ps1:3892-3926` -- `Invoke-ListInterceptor` (atrapa `/json/list`, `-TargetWaitSeconds 1`) i przypadki `fetch-interceptor-*`. Wzór asercji połączenia: `fetch-interceptor-takes-the-one-page` (błąd ma `ConnectAsync`, bo port WebSocketu jest zamknięty). Wzór odmowy: `fetch-interceptor-refuses-no-page`. Opis w pomocy `:128-132`.
- Pozostali wołający `Start-FetchInterceptor`, bez zmian: `check-browserhost-adopt.ps1:1422` (krok 8), `check-hotfix-driver.ps1:554`, `check-supervise.ps1:2770`, `check-checks-module.ps1:793`, `:838` i `:3848`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:6425` -- wpis DW-595.

## Tasks & Acceptance

**Execution:**
- [x] `tools/check-checks-module.ps1` -- dodaj `[switch]$IncludeNewTab` do `Invoke-ListInterceptor` (przekaż go do `Start-FetchInterceptor`) i pięć przypadków z Design Notes; dopisz je do pomocy `:128-132` -- BUG-01 do BUG-04, BUG-07
- [x] `tools/check-browserhost-adopt.ps1` -- dodaj do `Invoke-SelfTest` przypadek z Design Notes; dopisz go do `.PARAMETER SelfTest` -- BUG-05, BUG-06, BUG-07
- [x] ten plan -- uruchom nowe przypadki na niezmienionym module i niezmienionym 9a; zapisz polecenie, kod wyjścia, nazwy i komunikaty czerwonych przypadków -- dowód BUG-07
- [x] `tools/MediaStation.Checks.psm1` -- dodaj `[switch]$IncludeNewTab` do `Start-FetchInterceptor` i do skryptu potomnego; podaj go w argumentach procesu tylko wtedy, gdy jest ustawiony; z przełącznikiem wybierz jedyną stronę z `Select-PageTargets -IncludeNewTab`, a inna liczba stron to błąd; popraw komentarz funkcji -- BUG-01 do BUG-04
- [x] `tools/check-browserhost-adopt.ps1` -- dodaj `[switch]$IncludeNewTab` do `Start-HoldingInterceptor` i przekaż go (`-IncludeNewTab:$IncludeNewTab`); podaj go tylko w 9a -- BUG-05, BUG-06
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- w DW-595 ustaw `status: closed` i dodaj na końcu wpisu linię `resolution: <data> (auto), Dev backlog-62, ran on <maszyna>:` z dowodem, commitem kodu i odnośnikiem do backlog-62 -- BUG-08
- [x] ten plan -- zapisz zielone biegi z `## Verification`: polecenie, kod wyjścia, commit, maszyna -- dowód

**Acceptance Criteria:**
- BUG-01: WHEN interceptor startuje z `-IncludeNewTab` i lista ma jedną stronę `edge://newtab/`, the interceptor shall połączyć się z tą stroną.
- BUG-02: WHEN interceptor startuje bez `-IncludeNewTab` i lista ma tylko `edge://newtab/`, the interceptor shall zakończyć się błędem `no single page target`.
- BUG-03: IF lista ma nową kartę i drugą stronę, a interceptor startuje z `-IncludeNewTab`, THEN the interceptor shall zakończyć się błędem `no single page target`.
- BUG-04: IF lista ma tylko inną stronę `edge://`, a interceptor startuje z `-IncludeNewTab`, THEN the interceptor shall zakończyć się błędem `no single page target`.
- BUG-05: WHEN przypadek 9a startuje interceptor, the check shall podać `-IncludeNewTab`.
- BUG-06: WHEN inny przypadek albo check startuje interceptor, the check shall startować go bez `-IncludeNewTab`.
- BUG-07: WHEN self-testy biegną w Windows PowerShell 5.1 i w pwsh 7, the self-testy shall obejmować BUG-01 do BUG-05, a przypadki dla BUG-01 i BUG-05 shall być czerwone na starej logice.
- BUG-08: WHEN ticket się kończy, the wpis DW-595 shall mieć `status: closed` z datą, dowodem i odnośnikiem do backlog-62.

## Implementation Notes

Dev backlog-62, 2026-12-26, ran on ALDER (`B760 Pro RS/D4`, Windows 11 Home).

- Kolejność: najpierw nowe przypadki, bieg czerwony na niezmienionym module i niezmienionym 9a, potem zmiana. Kod w commicie `bc39501e522100c2d198035ad4e3ac17a6c6bd51`.
- Pliki: `tools/MediaStation.Checks.psm1`, `tools/check-browserhost-adopt.ps1`, `tools/check-checks-module.ps1`, `tools/check-self-test-stubs.psd1`.
- Zaskoczenie: przypadek BUG-05 z Design Notes (atrapy `Start-FetchInterceptor` i `Note`) daje czerwone `single-source` i `browserhost-copies` w `check-checks-module.ps1` (pierwszy czerwony bieg).

## Plan Change Log

- 2026-12-26 (auto), Dev backlog-62: Design Notes, decyzja 2. Zmienione: bez atrapy `Note` (moduł `Note` tylko pisze na konsolę, bo check nie ustawia `NoteFile`; `6>$null` ucina te linie), a atrapa `Start-FetchInterceptor` ma wpis w `tools/check-self-test-stubs.psd1` (mechanizm story 7.37). Powód: reguły `single-source` i `browserhost-copies`. Zostaje: przypadek biegnie przez prawdziwe wywołania z AST i przez prawdziwy `Start-HoldingInterceptor`, oczekiwany wynik `9a=True 9b=False 9c=False 9e=False`.

## Review Triage Log

### 2026-12-26 — Review pass
- verdicts: 20 findings — high 0, medium 1, low 14, false 3, maybe-false 2
- findings:
  - `[low]` `[patch]` (blind 1) DW-595 ma jeszcze `status: open` — prawda w chwili przeglądu; wpis zamyka się po commicie kodu.
  - `[low]` `[reject]` (blind 2) Plan nie ma dowodów ani odstępstw — uwaga tylko o planie tego biegu; dowody i odstępstwa są w Implementation Notes, Plan Change Log i Verification.
  - `[low]` `[reject]` (blind 3) Wpis w `check-self-test-stubs.psd1` dotyczy całego pliku — to przyjęty mechanizm repo (cztery inne pliki), a alias ukryłby atrapę przed regułą.
  - `[low]` `[patch]` (blind 4) Przypadki odmowy nie sprawdzają powodu — dodać oczekiwany powód do wierszy.
  - `[low]` `[reject]` (blind 5) Brak przypadku „nowa karta i okno sync” przez interceptor — skrypt potomny nie ma własnego filtra, a tę listę sprawdza `select-page-targets-sync-dialog-and-new-tab`.
  - `[maybe-false]` `[defer]` (blind 6) Nic nie pokazuje, że przechwytywanie działa z prawdziwej nowej karty — rozstrzygnie krok 9 w żywym biegu; DW-NEW-backlog-62-1.
  - `[low]` `[reject]` (blind 7) Bezpośrednie `Start-FetchInterceptor -IncludeNewTab` poza `Start-HoldingInterceptor` nie zaczerwieni self-testu — dziś takiego wywołania nie ma (`git grep`), a naprawa to druga reguła AST.
  - `[low]` `[patch]` (blind 8) Komunikat „with edge://newtab/ (N pages)” czyta się jak brak nowej karty — przeformułować.
  - `[low]` `[defer]` (blind 9) Architektura (linie 1155, 1156, 1158) opisuje stan sprzed zmiany — ticket wyklucza architekturę; do `Open`.
  - `[low]` `[patch]` (blind 10) Opis 9a w pomocy checku nie mówi o nowej karcie w interceptorze — dopisać. Komentarz `Select-PageTargets` zostaje, bo plan zabrania zmian tej funkcji.
  - `[low]` `[patch]` (edge 1) DW-595 otwarty — jak blind 1.
  - `[medium]` `[patch]` (verification-gap 1) Żaden przypadek nie sprawdza, że z `-IncludeNewTab` interceptor czyta listę ponownie po złej liczbie stron — dodać przypadek.
  - `[maybe-false]` `[defer]` (intent 1) Krok 9 na żywym Edge niepokazany — jak blind 6.
  - `[low]` `[reject]` (intent 2) BUG-06 w self-teście obejmuje tylko 9b, 9c, 9e — jak blind 7.
  - `[false]` `[reject]` (intent 3) BUG-05 sprawdzony w dwóch połowach — zmiana nazwy przełącznika w funkcji czerwieni `fetch-interceptor-new-tab-takes-the-new-tab`, a zła nazwa w wywołaniu daje `9a=False`.
  - `[low]` `[patch]` (intent 4) Przypadki odmowy są luźne — jak blind 4.
  - `[false]` `[reject]` (intent 5) `check-self-test-stubs.psd1` poza listą plików — wymaga go reguła `single-source`; bez szkody.
  - `[false]` `[reject]` (intent 6) `6>$null` zamiast atrapy `Note` mogłoby pisać do pliku notatek — `Set-CheckContext` w tym checku nie ustawia `NoteFile`.
  - `[low]` `[reject]` (intent 7) Dowód BUG-07 niezapisany w planie — uwaga tylko o planie; zapis w Verification.
  - `[low]` `[patch]` (intent 8) DW-595 otwarty — jak blind 1.

## Design Notes

**Decyzje (2026-12-26 (auto), Plan backlog-62):**

1. **Wybór w skrypcie potomnym.** `Select-SinglePageTarget` nie może się zmienić, więc gałąź z przełącznikiem liczy strony sama. Powód błędu idzie do `$why`, więc pętla czeka dalej jak teraz:

   ```powershell
   try {
       if ($IncludeNewTab) {
           $pages = @(Select-PageTargets -Targets $targets -IncludeNewTab)
           if ($pages.Count -ne 1) { throw "no single page target with edge://newtab/ ($($pages.Count) pages)" }
           $page = $pages[0]
       }
       else { $page = Select-SinglePageTarget -Targets $targets }
   }
   catch { … }
   ```

2. **BUG-05 przez prawdziwe wywołania.** Przypadek `step 9: only the interceptor of 9a takes the new tab page` bierze z AST pliku (`$PSCommandPath`) każde wywołanie `Start-HoldingInterceptor`. Uruchamia je z atrapą `Start-FetchInterceptor`, która zapisuje `<Name>=<przełącznik>`, i z pustą atrapą `Note`. Oczekiwany wynik: `9a=True 9b=False 9c=False 9e=False`. Atrapy i zmienne (`$evidenceDir`, `$tmp`, `$slowOrigin`, `$CdpPort`, `$delay9e`) żyją w bloku `& { … }`. Po bloku ustaw `$script:interceptor = $null`.
3. **BUG-06 poza krokiem 9** sprawdza polecenie `git grep` z `## Verification`. Nowa reguła AST nie jest potrzebna: ticket jej nie żąda, a zmiana ma być mała.

**Przypadki w `check-checks-module.ps1`:**

| Przypadek | Wiersz | Na starej logice |
|---|---|---|
| `fetch-interceptor-new-tab-takes-the-new-tab` | BUG-01 | czerwony: `no single page target among 1 targets (0 pages …)` |
| `fetch-interceptor-new-tab-takes-one-service-page` | BUG-01 | zielony |
| `fetch-interceptor-refuses-the-new-tab-without-the-switch` | BUG-02 | zielony |
| `fetch-interceptor-new-tab-refuses-two-pages` | BUG-03 | czerwony: `ConnectAsync`, bo stara logika bierze stronę `https://` |
| `fetch-interceptor-new-tab-refuses-another-edge-page` | BUG-04 | zielony |

`Start-FetchInterceptor` jest prostą funkcją (bez `[CmdletBinding()]`), więc stary kod po cichu pomija nieznany `-IncludeNewTab`. Dlatego czerwień na starej logice jest asercją, a nie błędem wiązania parametru. Z tego samego powodu literówka w nazwie przełącznika nie da błędu: chroni przed nią przypadek dla BUG-05.

**Próba planu** (ALDER, kopie w `%TEMP%`, worktree bez zmian, 2026-12-26): stary moduł daje `no single page target` dla `edge://newtab/` z przełącznikiem i bez niego. Moduł z tą zmianą daje wynik z macierzy we wszystkich wierszach BUG-01 do BUG-04, w 5.1 i w pwsh 7. Moduł, który przyjmuje przełącznik, ale nie podaje go skryptowi potomnemu, jest czerwony w BUG-01 (próba w 5.1 i 7). Przypadek dla BUG-05 jest czerwony na starym checku i zielony na nowym, w obu edycjach.

## Verification

Maszyna planu: ALDER (`B760 Pro RS/D4`, Windows 11 Home), odczytana poleceniem z `AGENTS.md`. Dev odczytuje maszynę ponownie i zapisuje wynik.

**Commands:**
- Przygotowanie `node --test`: `npm ci`, potem `npm run contracts` w `web/` -- expected: kod 0; `git status --short` bez nowych plików
- Czerwony bieg, tylko nowe przypadki, moduł i 9a bez zmian: `pwsh -NoProfile -File tools/check-browserhost-adopt.ps1 -SelfTest` i `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- expected: kod 1 w obu; czerwone tylko `step 9: only the interceptor of 9a takes the new tab page`, `fetch-interceptor-new-tab-takes-the-new-tab` i `fetch-interceptor-new-tab-refuses-two-pages`

Po zmianie, w tej kolejności:
- `pwsh -NoProfile -File tools/check-browserhost-adopt.ps1 -SelfTest` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-adopt.ps1 -SelfTest` -- expected: `All self-test cases passed.`, kod 0, 85 przypadków (84 przed zmianą)
- `pwsh -NoProfile -File tools/run-all-check-selftests.ps1`, w tle, limit 45 min -- expected: `SELFTESTS PASS`, kod 0 (biegnie w obu edycjach)
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop`, w tle -- expected: `All module cases passed.`, kod 0 w obu
- `git grep -n "IncludeNewTab" -- tools` -- expected: poza modułem i `check-checks-module.ps1` tylko `check-browserhost-adopt.ps1`: `Get-PageTarget`, `Start-HoldingInterceptor`, przypadek 9a i self-test
- `git diff --stat 0a1fa56ebc287d0d4752fe9d1acbe4c460196bde` -- expected: tylko pliki z zadań i pliki ticketu; liczba linii zgodna ze zmianą
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` -- gate not run: lead queues it

**Live (not-applicable: live checks off):**
- `tools/check-browserhost-adopt.ps1`, krok 9: `STEP 9 PASS`; w 9a interceptor startuje na `edge://newtab/`, a `fetch-holds-9a.jsonl` ma jedno przytrzymane żądanie strony startowej. Dowód da pierwszy żywy bieg.

**Ryzyko:** self-testy nie sprawdzają, czy sesja CDP interceptora przeżyje na żywym Edge nawigację z `edge://newtab/` na stronę startową. To pokaże tylko krok 9 w żywym biegu.

### Zapis biegów etapu dev (2026-12-26, ran on ALDER, `B760 Pro RS/D4`, Windows 11 Home)

Każdy blok biegł w tle pod mutexem `Local\MediaStation.Gate`. Skrypty i logi: `%TEMP%\mediastation-briefs\backlog-62-work\`.

**Przygotowanie** (HEAD `8737048c89f0c1710ca2be0d4d17de051e439d24`): `npm run contracts` w `web/`, kod 0; `dotnet build MediaStation.slnx`, kod 0.

**Czerwony bieg** (HEAD `8737048c`, w drzewie tylko nowe przypadki, moduł i 9a bez zmian):

| Polecenie | Kod |
|---|---|
| `pwsh -NoProfile -File tools/check-browserhost-adopt.ps1 -SelfTest` | 1 |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-adopt.ps1 -SelfTest` | 1 |
| `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` | 1 |

Czerwone przypadki i komunikaty:

- `step 9: only the interceptor of 9a takes the new tab page`: `got [9a=False 9b=False 9c=False 9e=False]` (84 przypadki PASS, 1 FAIL; powtórzone w obu edycjach po zmianie atrap).
- `fetch-interceptor-new-tab-takes-the-new-tab`: `no single page target on port 63301: Select-SinglePageTarget: no single page target among 1 targets (0 pages outside edge:// and devtools://)`.
- `fetch-interceptor-new-tab-refuses-two-pages`: interceptor wziął stronę `https://` i padł na `ConnectAsync` (`Unable to connect to the remote server`).
- `single-source` i `browserhost-copies`: skutek pierwszej wersji atrap (Plan Change Log), nie starej logiki.

**Zielony bieg** (HEAD `bc39501e522100c2d198035ad4e3ac17a6c6bd51`, kod przed poprawkami z przeglądu):

| Polecenie | Kod | Wynik |
|---|---|---|
| `pwsh -NoProfile -File tools/check-browserhost-adopt.ps1 -SelfTest` | 0 | 85 PASS |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-adopt.ps1 -SelfTest` | 0 | 85 PASS |
| `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` | 0 | `SELFTESTS PASS: 29 checks x 2 editions + node --test (10 files), 1128.2 s (0 failed runs)` |
| `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` | 0 | `All module cases passed.` |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` | 0 | `All module cases passed.` |

**Po poprawkach z przeglądu, próba 1** (HEAD `c20df1363ebb633e59c190fe2074251efaf86a03`): żadne polecenie nie pobiegło. Mutex był zajęty przez 60 min (16:22:50 do 17:22:50) przez bramki i weryfikacje innych biegów; blok skończył się kodem 3 z `gate mutex busy`. Przypadek `fetch-interceptor-new-tab-waits-for-the-list-to-settle`, nowe asercje powodu i nowy komunikat błędu nie są uruchomione ani razu.

`git grep -n "IncludeNewTab" -- tools` (przed commitem `bc39501e`): kod 0; poza modułem i `check-checks-module.ps1` tylko `check-browserhost-adopt.ps1` (`Get-PageTarget`, `Start-HoldingInterceptor`, self-test, przypadek 9a).

**Zielony bieg po poprawkach z przeglądu** (próba 2 etapu dev, 2026-12-26, ran on ALDER, `B760 Pro RS/D4`, Windows 11 Home; HEAD `f3c9ddfaa19b3b9734a639a0c877c737ad80b593`, kod jak w `c20df1363ebb633e59c190fe2074251efaf86a03`, bo `f3c9ddfa` zmienia tylko plan i `deferred-work.md`; mutex wzięty za pierwszym startem, 17:49:01 do 18:12:58):

| Polecenie | Kod | Wynik |
|---|---|---|
| `pwsh -NoProfile -File tools/check-browserhost-adopt.ps1 -SelfTest` | 0 | 85 PASS, 0 FAIL |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-adopt.ps1 -SelfTest` | 0 | 85 PASS, 0 FAIL |
| `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` | 0 | `SELFTESTS PASS: 29 checks x 2 editions + node --test (10 files), 1129.0 s (0 failed runs)` |
| `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` | 0 | 485 PASS, 0 FAIL |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` | 0 | 485 PASS, 0 FAIL |

Logi: `%TEMP%\mediastation-briefs\backlog-62-work\green2-<adopt-pwsh|adopt-ps51|all-selftests|module-pwsh|module-ps51>.log`, podsumowanie `green2-summary.txt`. Czerwonych przypadków nie ma.

Na tym samym kodzie: `git grep -n "IncludeNewTab" -- tools`, kod 0, poza modułem i `check-checks-module.ps1` tylko `check-browserhost-adopt.ps1`; `git diff --stat 0a1fa56ebc287d0d4752fe9d1acbe4c460196bde`, kod 0, tylko pliki z zadań, `check-self-test-stubs.psd1` (Plan Change Log) i plik planu.

Pełna bramka: gate not run: lead queues it.

### Merge of master 2026-12-26

Etap dev, próba 3 (merge), ran on ALDER (`B760 Pro RS/D4`, Windows 11 Home).

Commit merge: `cf754ba205b1ee5c67be826c1dae6f6030cc5c66` (rodzice: gałąź `6fcdf6f574d2286a0c0945281720ddd9643b7baf`, `master` `cfcce70bf675802290963422fad9fde909d52c49`).

**Konflikt.** Jeden plik: `_bmad-output/initiative-mediastation-mvp/deferred-work.md`. Obie strony dopisały wpisy na końcu pliku. Rozwiązanie zachowuje wszystkie wpisy: najpierw DW-610 i DW-611 z `master` bez zmian, potem `DW-NEW-backlog-62-1` z gałęzi (numer dalej tymczasowy). DW-595 pozostaje zamknięty.

**Przegląd.** Nie biegł, bo konflikt był tylko pod `_bmad-output/`.

**Testy.** Długich self-testów nie powtórzono (decyzja Backlog Leada, 2026-12-26): merge nie przyniósł z `master` zmian w `tools/`. Poza `_bmad-output/` merge przyniósł tylko `.agents/skills/fp-ticket-lead/SKILL.md` i pięć plików w `tests/MediaStation.App.Tests/`; na tym etapie nie biegł dla nich żaden test.

| Polecenie | Commit (HEAD) | Kod | Wynik |
|---|---|---|---|
| `git merge-base --is-ancestor 0a1fa56ebc287d0d4752fe9d1acbe4c460196bde HEAD` | `6fcdf6f5` | 0 | baza jest przodkiem |
| `git merge --no-edit master` | `6fcdf6f5` | 1 | jeden konflikt (wyżej) |
| `git diff --name-only --diff-filter=U` | `6fcdf6f5`, po `git add` | 0 | brak wyjścia |
| `git diff --check` | `6fcdf6f5`, po `git add` | 0 | brak wyjścia |
| `git grep -n -E "^(<<<<<<<\|=======\|>>>>>>>)( \|$)" -- <deferred-work.md>` | `6fcdf6f5`, po `git add` | 1 | brak trafień |
| `git commit --no-edit` | `6fcdf6f5` | 0 | commit merge `cf754ba2` |
| `git diff HEAD^1 HEAD -- tools` | `cf754ba2` | 0 | brak wyjścia |

Pełna bramka: gate not run: lead queues it.

## Earlier dev attempt 1

Etap dev, próba 1, 2026-12-26, ran on ALDER. Wynik próby: `blocked`, powód `gate mutex busy: patch verification not run`. Kod i poprawki z przeglądu były zacommitowane (`bc39501e`, `d1933e36`, `c20df136`, `f3c9ddfa`). Mutex `Local\MediaStation.Gate` był zajęty 60 min, więc na `c20df136` nie pobiegło żadne polecenie. Ticket Lead zdecydował o drugim biegu i o powrocie planu do `in-review` (2026-12-26 (auto)).

## Auto Run Result

Status: built

Etap dev, 2026-12-26, ran on ALDER (`B760 Pro RS/D4`, Windows 11 Home).

**Zmiana.** `Start-FetchInterceptor` ma przełącznik `-IncludeNewTab` i podaje go skryptowi potomnemu. Z przełącznikiem skrypt wybiera jedyną stronę z `Select-PageTargets -IncludeNewTab`. Przełącznik podaje tylko przypadek 9a. DW-595 jest zamknięty. Commity: `bc39501e` (zmiana i testy), `d1933e36` (triage przeglądu), `c20df136` (poprawki z przeglądu).

**Pliki.**
- `tools/MediaStation.Checks.psm1`: przełącznik i wybór celu.
- `tools/check-browserhost-adopt.ps1`: `Start-HoldingInterceptor -IncludeNewTab`, przypadek 9a, przypadek self-testu, pomoc 9a.
- `tools/check-checks-module.ps1`: sześć przypadków `fetch-interceptor-*` i pomoc.
- `tools/check-self-test-stubs.psd1`: wpis dla atrapy `Start-FetchInterceptor`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: DW-595 zamknięty, nowy DW-NEW-backlog-62-1.

**Przegląd** (próba 1; 20 uwag z czterech soczewek; wiersze w Review Triage Log).
- Poprawione: 1 `medium` (przypadek z listą, która ustala się później, z `-IncludeNewTab`) i 4 `low` (powód w przypadkach odmowy, komunikat błędu, pomoc 9a, zamknięcie DW-595).
- Odłożone: DW-NEW-backlog-62-1 (`medium (unverified)`) i nieaktualna architektura (`low`).
- Odrzucone:
  - blind 2: uwaga tylko o planie; dowody i odstępstwa są w planie.
  - blind 3: wpis atrap dla całego pliku to przyjęty mechanizm repo, a alias ukryłby atrapę przed regułą.
  - blind 5: skrypt potomny nie ma własnego filtra; tę listę sprawdza `select-page-targets-sync-dialog-and-new-tab`.
  - blind 7 i intent 2: dziś nie ma bezpośredniego wywołania z `-IncludeNewTab` poza `Start-HoldingInterceptor`; naprawa to druga reguła AST.
  - intent 3 (`false`): obie połowy BUG-05 mają czerwony przypadek.
  - intent 5 (`false`): wpisu w `check-self-test-stubs.psd1` wymaga reguła `single-source`.
  - intent 6 (`false`): `Set-CheckContext` w tym checku nie ustawia `NoteFile`.
  - intent 7: uwaga tylko o planie; dowód BUG-07 jest w Verification.

**Follow-up review: `true`.** Liczba poprawek daje `false` (high 0, medium 1, low 4). Reguła z 2026-12-25 daje `true`: żaden test, self-test ani symulator nie uruchamia przechwytywania `Start-FetchInterceptor -IncludeNewTab` po nawigacji z `edge://newtab/` na stronę startową. Na żywym Edge sesja CDP może tego nie utrzymać, wtedy krok 9 będzie czerwony.

**Weryfikacja.** Pięć poleceń na kodzie `c20df136`: wszystkie kod 0 (tabela pod `## Verification`). Punkt żywy: `not-applicable`, `live checks off`. Pełna bramka: gate not run: lead queues it.

**Ryzyka.** Zachowanie z akapitu „Follow-up review” (DW-NEW-backlog-62-1). Architektura opisuje stan sprzed zmiany (`architecture-mediastation.md`, linie 1155, 1156, 1158).

## Independent review

Etap review (`bmad-review`, pełny przegląd, bez wybranych soczewek), 2026-12-26, ran on ALDER (`B760 Pro RS/D4`, Windows 11 Home). Base `0a1fa56ebc287d0d4752fe9d1acbe4c460196bde` jest przodkiem HEAD (kod 0). Przegląd objął diff gałęzi do `ca2781eb` bez pliku planu. Plan był `claims` tylko dla soczewki edge-case-hunter. Soczewki: adversarial (14 uwag), edge-case-hunter (4), verification-gap (1), razem 19. Soczewki `structure` i `prose` nie biegły, bo treść to diff kodu.

**Próba ryzyka (`also_consider`).** Skrypt poza repo (`%TEMP%\mediastation-briefs\backlog-62-work\probe-newtab.ps1`) uruchomił prawdziwy `Start-FetchInterceptor` na headless Edge 159.0.4402.78 (`--headless=new`, profil tymczasowy, bez konta). Kolejność: `edge://newtab/`, interceptor, potem nawigacja na stronę startową.

| Bieg | Adres celu w `/json/list` | Bez przełącznika | Z `-IncludeNewTab` |
|---|---|---|---|
| pwsh 7.7.1, nr 1 | `https://ntp.msn.com/edge/ntp…` | gotowy | jedno żądanie przytrzymane 1013 ms, `fulfilled` |
| pwsh 7.7.1, nr 2 | `edge://newtab/` | odmowa `no single page target` | jedno żądanie przytrzymane 1022 ms, `fulfilled` |
| pwsh 7.7.1, bez sieci | `chrome-search://local-ntp/local-ntp.html` | gotowy | jedno żądanie przytrzymane 1022 ms, `fulfilled` |
| Windows PowerShell 5.1 | `edge://newtab/` | odmowa `no single page target` | jedno żądanie przytrzymane 1017 ms, `fulfilled` |

W każdym biegu proces interceptora żył po nawigacji, a lista miała też `edge://sync-confirmation-dialog/`, którego interceptor nie liczył. Wniosek: sesja CDP przeżywa nawigację z `edge://newtab/`. Próba nie obejmuje Edge z oknem ani adopcji przez MediaStation. To pokaże krok 9 w żywym biegu.

**Triage.** Uwagi o tej samej przyczynie są w jednym wierszu.

| # | Uwaga | Decyzja | Uzasadnienie / poprawka |
|---|---|---|---|
| 1 | `fetch-interceptor-new-tab-waits-for-the-list-to-settle` musi odczytać listę dwa razy w 1 s; na obciążonej maszynie da fałszywą czerwień (adv 11, edge 4) | patch (`low`) | `Invoke-ListInterceptor -TargetWaitSeconds`; 5 s w obu przypadkach, w których lista się ustala. Przypadki odmowy zostają przy 1 s. Commit `b648a767`. |
| 2 | Nic nie sprawdza przechwytywania po nawigacji z `edge://newtab/`; istnieje harness headless (adv 1, adv 2, edge 2, verification-gap 1) | defer (`low`) | Zachowanie potwierdza próba powyżej. Wynik jest w DW-NEW-backlog-62-1; waga z `medium (unverified)` na `low`. Stałego przypadku nie ma: adres celu zależy od sieci i chwili, więc bramka zależałaby od `ntp.msn.com`. |
| 3 | Architektura (linie 1155, 1156, 1158) opisuje stan sprzed zmiany (adv 4) | defer (`low`) | Poza ticketem; jest w `deferred` i idzie do `Open`. |
| 4 | DW-595 zamknięty bez dowodu na żywo (adv 3) | reject | Wpis mówi wprost, że żywy krok 9 jest `not-applicable`, i wskazuje DW-NEW-backlog-62-1. Zgłoszony błąd (odmowa celu) nie występuje w próbie. |
| 5 | Gdy interceptor padnie w trakcie kroku 9, check nie podaje tej przyczyny (adv 8, edge 1) | reject | Stan sprzed zmiany, wspólny dla 9a–9e. Krok i tak jest czerwony (`fetch: the held documents are […]`), a próba nie potwierdza takiego padnięcia. |
| 6 | Nowa karta może zmienić origin po odczycie `$origins9a` (edge 3) | reject | Stan sprzed zmiany. `Wait-ForeignOrigins` czeka na 2 s stałych adresów i zapisuje adres z listy i adres dokumentu. Ticket zabrania zmiany kolejności w 9a. |
| 7 | Reguła „jedna strona” jest drugi raz w skrypcie potomnym (adv 5) | reject | Ticket zabrania zmiany `Select-SinglePageTarget`. Filtr ma moduł; skrypt tylko liczy, a pilnują go przypadki `fetch-interceptor-new-tab-*`. |
| 8 | Komunikat odmowy nie podaje liczby wszystkich celów, a błąd odczytu listy wygląda jak 0 stron (adv 6) | reject | Połknięty błąd odczytu to stan sprzed zmiany. Komunikat podaje port i liczbę stron. |
| 9 | Przełącznik zna tylko dokładny `edge://newtab/` (adv 7) | reject | Reguła `Select-PageTargets`, której ticket nie zmienia. Próba: Edge 159 podaje ten adres albo adres spoza `edge://`, a oba przechodzą. |
| 10 | `Note` i plik gotowości nie podają wybranego celu (adv 9) | reject | Jedno przytrzymane żądanie w `fetch-holds-9a.jsonl` dowodzi właściwego celu. |
| 11 | Przypadki „takes” nie sprawdzają, którą stronę wziął interceptor; brak wiersza z oknem sync (adv 10) | reject | Lista ma w nich jedną stronę, więc zła nie istnieje. Okno sync sprawdza tabela `select-page-targets-*`, a próba miała je na prawdziwej liście. |
| 12 | Self-test nie widzi bezpośredniego `Start-FetchInterceptor` z kroku 8 (adv 12) | reject | `git grep`: linia 1444 i inni wołający nie mają przełącznika. Ticket nie żąda reguły AST. |
| 13 | Self-test uruchamia tekst wywołań z ręczną listą zmiennych (adv 13) | reject | Przypadek sprawdza tylko nazwę i przełącznik. Odczyt samego AST nie sprawdziłby przekazania przez `Start-HoldingInterceptor`. |
| 14 | Wpis atrapy obejmuje cały plik checku (adv 14) | reject | Mechanizm repo, taki sam dla innych plików w `check-self-test-stubs.psd1`. |

**Weryfikacja** (ALDER, kod `b648a767`, HEAD `c267342d`, w tle pod mutexem `Local\MediaStation.Gate`; logi `%TEMP%\mediastation-briefs\backlog-62-work\review-*.log`):

| Polecenie | Kod | Wynik |
|---|---|---|
| `pwsh -NoProfile -File tools/check-browserhost-adopt.ps1 -SelfTest` | 0 | 85 PASS, 0 FAIL |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-adopt.ps1 -SelfTest` | 0 | 85 PASS, 0 FAIL |
| `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` | 0 | `SELFTESTS PASS: 29 checks x 2 editions + node --test (10 files), 1120.8 s (0 failed runs)` |
| `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` | 0 | 485 PASS, 0 FAIL |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` | 0 | 485 PASS, 0 FAIL |

Pełna bramka: gate not run: lead queues it. Punkt żywy (krok 9): `not-applicable`, `live checks off`.
