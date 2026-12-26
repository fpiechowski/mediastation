---
title: 'Check adopcji przerywa bieg w 9a, bo interceptor odrzuca nową kartę Edge'
type: bugfix
ticket: '62'
created: '2026-12-26'
status: in-progress
baseline_revision: '8737048c89f0c1710ca2be0d4d17de051e439d24'
route: 'full'
route_source: 'pinned'
risk: 'low'
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred: []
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
- [ ] `tools/check-checks-module.ps1` -- dodaj `[switch]$IncludeNewTab` do `Invoke-ListInterceptor` (przekaż go do `Start-FetchInterceptor`) i pięć przypadków z Design Notes; dopisz je do pomocy `:128-132` -- BUG-01 do BUG-04, BUG-07
- [ ] `tools/check-browserhost-adopt.ps1` -- dodaj do `Invoke-SelfTest` przypadek z Design Notes; dopisz go do `.PARAMETER SelfTest` -- BUG-05, BUG-06, BUG-07
- [ ] ten plan -- uruchom nowe przypadki na niezmienionym module i niezmienionym 9a; zapisz polecenie, kod wyjścia, nazwy i komunikaty czerwonych przypadków -- dowód BUG-07
- [ ] `tools/MediaStation.Checks.psm1` -- dodaj `[switch]$IncludeNewTab` do `Start-FetchInterceptor` i do skryptu potomnego; podaj go w argumentach procesu tylko wtedy, gdy jest ustawiony; z przełącznikiem wybierz jedyną stronę z `Select-PageTargets -IncludeNewTab`, a inna liczba stron to błąd; popraw komentarz funkcji -- BUG-01 do BUG-04
- [ ] `tools/check-browserhost-adopt.ps1` -- dodaj `[switch]$IncludeNewTab` do `Start-HoldingInterceptor` i przekaż go (`-IncludeNewTab:$IncludeNewTab`); podaj go tylko w 9a -- BUG-05, BUG-06
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- w DW-595 ustaw `status: closed` i dodaj na końcu wpisu linię `resolution: <data> (auto), Dev backlog-62, ran on <maszyna>:` z dowodem, commitem kodu i odnośnikiem do backlog-62 -- BUG-08
- [ ] ten plan -- zapisz zielone biegi z `## Verification`: polecenie, kod wyjścia, commit, maszyna -- dowód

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

## Plan Change Log

## Review Triage Log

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

## Auto Run Result

Status: ready-for-dev

Etap planu zakończony (`Halt after planning`), 2026-12-26, ran on ALDER (`B760 Pro RS/D4`, Windows 11 Home). Kod bez zmian. Fakty z ticketu sprawdzone na Base `0a1fa56ebc287d0d4752fe9d1acbe4c460196bde`: przyczyna się potwierdza. `tools/check-browserhost-adopt.ps1 -SelfTest` przed zmianą: kod 0, 84 przypadki, w 5.1 i w pwsh 7. Pełna bramka: gate not run: lead queues it.
